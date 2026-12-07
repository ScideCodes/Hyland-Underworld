using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

internal sealed class PeerAlc : AssemblyLoadContext
{
    private readonly string _modulePath;
    public PeerAlc(string name, string modulePath) : base(name, isCollectible: true) => _modulePath = modulePath;
    protected override Assembly Load(AssemblyName assemblyName)
        => assemblyName.Name == "CoopPeerModule" ? LoadFromAssemblyPath(_modulePath) : null;
}

internal sealed class WirePacket
{
    public ulong FromPeer;
    public string Wire;
    public string Channel;
}

internal sealed class WireBus
{
    private readonly Dictionary<ulong, PeerNode> _peers = new();
    private readonly Queue<WirePacket> _queue = new();
    public readonly List<string> Trace = new();
    public Func<WirePacket, bool> DropFilter;
    public bool ReorderMultiPart;
    public bool DuplicateAll;
    // Observed SteamLobbyService receive path cuts complete wire strings at 128 characters.
    // Run ordinary peer traffic through that native limit, rather than an unlimited string bus.
    public int NativeMessageLimit = 128;
    public int LongestSentWire;
    public int LongestSentWireBytes;
    public int TruncatedMessages;
    public int NativeMessagesPerSecond = int.MaxValue;
    public int RateDroppedMessages;
    private readonly Dictionary<ulong, Queue<float>> _sentAt = new();

    public void Register(PeerNode p) => _peers[p.SteamId] = p;

    public void Enqueue(ulong fromPeer, string wire)
    {
        float now = _peers[fromPeer].GetClock();
        if (!_sentAt.TryGetValue(fromPeer, out var times)) _sentAt[fromPeer] = times = new();
        while (times.Count > 0 && now - times.Peek() >= 1f) times.Dequeue();
        if (times.Count >= NativeMessagesPerSecond) { RateDroppedMessages++; return; }
        times.Enqueue(now);
        LongestSentWire = Math.Max(LongestSentWire, wire.Length);
        LongestSentWireBytes = Math.Max(LongestSentWireBytes, System.Text.Encoding.UTF8.GetByteCount(wire));
        if (wire.Length > NativeMessageLimit)
        {
            wire = wire[..NativeMessageLimit];
            TruncatedMessages++;
        }
        var f = wire.Split('|', 6);
        string ch = f.Length >= 3 ? f[2] : "";
        var pkt = new WirePacket { FromPeer = fromPeer, Wire = wire, Channel = ch };
        if (DropFilter != null && DropFilter(pkt))
        {
            Trace.Add($"DROP [{fromPeer}] {ch}: {wire[..Math.Min(60, wire.Length)]}");
            return;
        }
        Trace.Add($"TX [{fromPeer}] {ch} ({wire.Length}B)");
        _queue.Enqueue(pkt);
    }

    public int Pump(int maxRounds = 4000)
    {
        int delivered = 0;
        for (int r = 0; r < maxRounds && (_queue.Count > 0 || _peers.Values.Any(p => p.PendingSends() > 0)); r++)
        {
            foreach (var peer in _peers.Values) { peer.AdvanceClock(0.05f); peer.TransportTick(); }
            var batch = new List<WirePacket>();
            while (_queue.Count > 0) batch.Add(_queue.Dequeue());
            if (ReorderMultiPart && batch.Count > 1) batch.Reverse();
            foreach (var pkt in batch)
            {
                // Steam lobby echoes to everyone in lobby INCLUDING sender; Net checks from == Me.
                foreach (var peer in _peers.Values)
                {
                    peer.ReceiveWire(pkt.Wire);
                    delivered++;
                    if (DuplicateAll)
                    {
                        peer.ReceiveWire(pkt.Wire);
                        delivered++;
                    }
                }
            }
        }
        return delivered;
    }

    public void DeliverRawTo(PeerNode target, string rawWire) => target.ReceiveWire(rawWire);
}

internal sealed class PeerNode : IDisposable
{
    public ulong SteamId { get; }
    public string Name { get; }
    private readonly PeerAlc _alc;
    private readonly Assembly _asm;
    private readonly Type _driver;
    private readonly WireBus _bus;

    public PeerNode(string name, ulong steamId, ulong hostId, bool isHost, bool inCoop, WireBus bus, string modulePath)
    {
        Name = name;
        SteamId = steamId;
        _bus = bus;
        _alc = new PeerAlc($"ALC_{name}_{Guid.NewGuid():N}", modulePath);
        _asm = _alc.LoadFromAssemblyPath(modulePath);
        _driver = _asm.GetType("HylandUnderworld.PeerDriver", throwOnError: true);
        bus.Register(this);
        Action<string> send = wire => bus.Enqueue(steamId, wire);
        Call("Configure", steamId, hostId, isHost, inCoop, send);
    }

    public Assembly LoadedAssembly => _asm;

    private object Call(string method, params object[] args)
    {
        var m = _driver.GetMethod(method, BindingFlags.Public | BindingFlags.Static)
            ?? throw new MissingMethodException("PeerDriver", method);
        return m.Invoke(null, args);
    }

    private T Call<T>(string method, params object[] args) => (T)Call(method, args);

    public void SetWorldLoaded(bool loaded) => Call("SetWorldLoaded", loaded);
    public void SetActorsReady(bool ready) => Call("SetActorsReady", ready);
    public void SetTime(int day, int hour) => Call("SetTime", day, hour);
    public void SetSeed(int seed) => Call("SetSeed", seed);
    public void AdvanceClock(float seconds) => Call("AdvanceClock", seconds);
    public float GetClock() => Call<float>("GetClock");
    public int PendingSends() => Call<int>("PendingSends");
    public void TransportTick() => Call("TransportTick");
    public void RejectNextSend() => Call("RejectNextSend");
    public void RepeatLoadBoundary() => Call("RepeatLoadBoundary");
    public void ReceiveWire(string wire) => Call("ReceiveWire", wire);
    public void Tick() => Call("Tick");

    public void SetStory(int act, int cf, string[] flags = null, (string k, int v)[] ints = null, (string k, string v)[] strs = null)
        => Call("SetStory", act, cf, flags, ints, strs);
    public void AttemptGuestMutations() => Call("AttemptGuestMutations");
    public (int act, int cf, bool haveSnap, bool guestFlag, int a1Beat, string testStr, int unlockedCount) GetStateSummary()
        => Call<(int, int, bool, bool, int, string, int)>("GetStateSummary");
    public string GetString(string key) => Call<string>("GetString", key);
    public int GetInt(string key) => Call<int>("GetInt", key);
    public bool GetFlag(string key) => Call<bool>("GetFlag", key);
    public void SendHostText(string msg) => Call("SendHostText", msg);
    public void ForceSendHello() => Call("ForceSendHello");
    public int GetReceivedTextCount() => Call<int>("GetReceivedTextCount");
    public string[] GetReceivedTexts() => Call<string[]>("GetReceivedTexts");
    public string[] GetLogs() => Call<string[]>("GetLogs");
    public string[] GetNotifications() => Call<string[]>("GetNotifications");

    public void HostPlaceActor(string role, float x, float y, float z) => Call("HostPlaceActor", role, x, y, z);
    public void HostParkActor(string role) => Call("HostParkActor", role);
    public void HostMoveActor(string role, float x, float y, float z) => Call("HostMoveActor", role, x, y, z);
    public bool IsActorActive(string role) => Call<bool>("IsActorActive", role);
    public (int warps, int dests, float x, float y, float z) GetActorStats(string role)
        => Call<(int, int, float, float, float)>("GetActorStats", role);
    public void GuestSendActorDown(string id) => Call("GuestSendActorDown", id);
    public (int ratDown, int a3Count, int a5Count) GetHostActorDownCounts()
        => Call<(int, int, int)>("GetHostActorDownCounts");

    public void HostStartJob(string step, string head, params string[] opts) => Call("HostStartJob", step, head, opts);
    public void SetGuestJobStep(bool busy, string step) => Call("SetGuestJobStep", busy, step);
    public int GetHostJobChoice() => Call<int>("GetHostJobChoice");
    public string[] GetContactOptions() => Call<string[]>("GetContactOptions");
    public bool GuestChooseJob(int idx) => Call<bool>("GuestChooseJob", idx);
    public void HostSendJobFinished(string id) => Call("HostSendJobFinished", id);
    public string[] GetCompletedClientQuests() => Call<string[]>("GetCompletedClientQuests");

    public void HostStartRaid(int due, string prop, string tip) => Call("HostStartRaid", due, prop, tip);
    public bool GuestTriggerTextButton(string label) => Call<bool>("GuestTriggerTextButton", label);
    public bool[] GetRaidAnswers() => Call<bool[]>("GetRaidAnswers");

    public void SetCash(float amount) => Call("SetCash", amount);
    public float GetCash() => Call<float>("GetCash");
    public void SetCashSuppress(bool s) => Call("SetCashSuppress", s);
    public void CashResync() => Call("CashResync");
    public void SetHostDealNow() => Call("SetHostDealNow");
    public void GuestSendDeal(string customerId) => Call("GuestSendDeal", customerId);
    public (int earned, int deals) GetEarned() => Call<(int, int)>("GetEarned");

    public void GiveBagItem(string id, int qty, string quality = "Heavenly") => Call("GiveBagItem", id, qty, quality);
    public int CountBagItem(string id) => Call<int>("CountBagItem", id);
    public int CountBagQuality(string id, string quality) => Call<int>("CountBagQuality", id, quality);
    public void ClearBag() => Call("ClearBag");
    public void SetBagCapacity(int slots) => Call("SetBagCapacity", slots);

    public void PlugOnHour() => Call("PlugOnHour");
    public void PlugPoll() => Call("PlugPoll");
    public string[] GetPlugOptions(string role) => Call<string[]>("GetPlugOptions", role);
    public bool GuestBuyPlugOption(string role, int idx) => Call<bool>("GuestBuyPlugOption", role, idx);
    public bool GuestOrderMouse(string label) => Call<bool>("GuestOrderMouse", label);
    public string[] GetMouseMenuButtons() => Call<string[]>("GetMouseMenuButtons");
    public bool IsLabUnlocked(string id) => Call<bool>("IsLabUnlocked", id);
    public int GetCaseFileLogCount() => Call<int>("GetCaseFileLogCount");

    public void GuestSendFeature(string action) => Call("GuestSendFeature", action);
    public void ConfigureSnitch(string id) => Call("ConfigureSnitch",id);
    public int VisibleSnitchChoices() => Call<int>("VisibleSnitchChoices");
    public void ResolveSnitch(string action) => Call("ResolveSnitch",action);
    public void ConfigureRival(bool defeated) => Call("ConfigureRival",defeated);
    public int RivalOptionCount() => Call<int>("RivalOptionCount");
    public int RivalChoiceCount() => Call<int>("RivalChoiceCount");
    public void PickRival() => Call("PickRival");
    public void OdCommand(string command) => Call("OdCommand",command);
    public void OdTick(float delta) => Call("OdTick",delta);
    public bool OdDown() => Call<bool>("OdDown");
    public string OdToken() => Call<string>("OdToken");
    public int OdCount() => Call<int>("OdCount");
    public void OdNarcan() => Call("OdNarcan");
    public void OdSend(string channel,string payload) => Call("OdSend",channel,payload);
    public void OdDistance(float metres) => Call("OdDistance",metres);
    public void ContactSetup() => Call("ContactSetup");
    public void ContactLock() => Call("ContactLock");
    public void ContactRegain() => Call("ContactRegain");
    public bool ContactIsLocked() => Call<bool>("ContactIsLocked");
    public void FeatureUiProbe() => Call("FeatureUiProbe");
    public (int turf,int ops) FeatureRefreshCounts() => Call<(int,int)>("FeatureRefreshCounts");
    public void FeatureUiChange() => Call("FeatureUiChange");
    public bool IsCrewHired(string key) => Call<bool>("IsCrewHired", key);
    public int GetCrewBonusCalls() => Call<int>("GetCrewBonusCalls");
    public void SetBurnerResult(bool ok) => Call("SetBurnerResult", ok);
    public int GetSafeUnits() => Call<int>("GetSafeUnits");
    public void SpoofFromHostMessage(string wire) => Call("SpoofFromHostMessage", wire);
    public int GetFtxLedgerCount(ulong from) => Call<int>("GetFtxLedgerCount", from);

    public void RunTransportSelfTest() => Call("RunTransportSelfTest");
    public bool RecipeAvailable(string id) => Call<bool>("RecipeAvailable", id);
    public void SetLabUnlocked(string id, bool value) => Call("SetLabUnlocked", id, value);
    public void RunGuestPhoneWrapperCheck() => Call("RunGuestPhoneWrapperCheck");
    public void RunFeatureSelfTest() => Call("RunFeatureSelfTest");

    public void Dispose() => _alc.Unload();
}

internal static class Program
{
    private const ulong HostId = 76561198000000001UL;
    private const ulong Guest1Id = 76561198000000002UL;
    private const ulong Guest2Id = 76561198000000003UL;
    private const ulong SpooferId = 76561198999999999UL;

    private static string _modulePath;
    private static int _passed;
    private static int _failed;

    private static void Assert(bool cond, string msg)
    {
        if (!cond) throw new InvalidOperationException("ASSERT FAILED: " + msg);
    }

    private static (WireBus bus, PeerNode host, PeerNode g1, PeerNode g2) MakeLobby(bool includeG2 = false)
    {
        var bus = new WireBus();
        var host = new PeerNode("Host", HostId, HostId, isHost: true, inCoop: true, bus, _modulePath);
        var g1 = new PeerNode("Guest1", Guest1Id, HostId, isHost: false, inCoop: true, bus, _modulePath);
        PeerNode g2 = includeG2 ? new PeerNode("Guest2", Guest2Id, HostId, isHost: false, inCoop: true, bus, _modulePath) : null;

        Assert(!ReferenceEquals(host.LoadedAssembly, g1.LoadedAssembly), "Host and Guest1 share static assembly context!");
        if (g2 != null) Assert(!ReferenceEquals(host.LoadedAssembly, g2.LoadedAssembly) && !ReferenceEquals(g1.LoadedAssembly, g2.LoadedAssembly), "Guest2 shares ALC!");
        return (bus, host, g1, g2);
    }

    private static void TickBoth(WireBus bus, params PeerNode[] peers)
    {
        for (int i = 0; i < 4; i++)
        {
            foreach (var p in peers)
            {
                p.AdvanceClock(2.1f);
                p.Tick();
            }
            bus.Pump();
        }
    }

    private static void RunSuite(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"[FAIL] {name}: {ex.Message}");
            if (ex.InnerException != null) Console.WriteLine($"       Inner: {ex.InnerException.Message}");
        }
    }

    public static int Main()
    {
        _modulePath = Path.Combine(AppContext.BaseDirectory, "CoopPeerModule.dll");
        if (!File.Exists(_modulePath))
            throw new FileNotFoundException("Missing CoopPeerModule.dll", _modulePath);

        RunSuite("Suite 1: Net chunking, UTF-8 surrogate boundary, out-of-order + duplicate, partial expiry, self-echo", TestSuite1_Transport);
        RunSuite("Suite 2: StorySync snapshot sync, guest write rejection, spoofer & HostId=0 guard", TestSuite2_SnapshotAndAuthority);
        RunSuite("Suite 3: Phone text pre-WorldLoaded queue, FlushTexts, late-join 20-text replay, zero duplicate seq", TestSuite3_TextsQueueAndReplay);
        RunSuite("Suite 4: Actor sync walk (<=15m) vs warp (>15m) and multi-guest actor_down dedup + stale step guard", TestSuite4_ActorsAndDown);
        RunSuite("Suite 5: JobsRaidsSync token-validated job choices, job finished, and RaidKey-validated raid answer", TestSuite5_JobsAndRaids);
        RunSuite("Suite 6: PlugNpcs multi-guest purchases (Dutch 12-unit cap, Sable formula lock, Mouse phone drop)", TestSuite6_PlugsMultiGuest);
        RunSuite("Suite 7: CashSync incremental delta reporting, Cash.Suppress ignore, story.deal 3s dedup", TestSuite7_CashAndDeals);
        RunSuite("Suite 8: FeatureTransactions escrow, JSON+quality stash, full-bag defer, 64-entry FTX replay, spoof reject", TestSuite8_FeatureTransactions);

        Console.WriteLine($"\nSummary: {_passed} passed, {_failed} failed out of {_passed + _failed} suites.");
        return _failed == 0 ? 0 : 1;
    }

    private static void TestSuite1_Transport()
    {
        var (bus, host, g1, _) = MakeLobby();
        // A bounded native send window reproduces the observed live burst loss.
        // This is a conservative test fixture, not a claim about Steam's undocumented quota.
        bus.NativeMessagesPerSecond = 32;
        host.RunTransportSelfTest();
        host.SetWorldLoaded(true);
        g1.SetWorldLoaded(true);

        // Large UTF-8 payload (>7 KB with surrogate emoji + CJK) triggering multi-part wire chunking under reordering & duplicates
        string big = new string('A', 2998) + "💊🔥🧪" + new string('B', 2998) + "漢字テスト" + new string('C', 2500);
        bus.ReorderMultiPart = true;
        bus.DuplicateAll = true;
        string unicodeFlag = string.Concat(Enumerable.Repeat("💊漢字🔥", 30));
        host.SetStory(3, 5, new[] { "A1_Done", unicodeFlag }, new[] { ("A1_Beat", 7) }, new[] { ("UNICODE_TEST", big) });
        TickBoth(bus, host, g1);

        var st = g1.GetStateSummary();
        Assert(st.haveSnap && st.act == 3 && st.cf == 5 && st.a1Beat == 7, $"Snapshot failed after chunked reorder/dup: act={st.act} cf={st.cf} snap={st.haveSnap}");
        Assert(st.testStr == big, $"Multi-byte UTF-8 payload corrupted across chunk split: len={st.testStr.Length} vs {big.Length}");
        Assert(g1.GetFlag(unicodeFlag), "Raw Unicode state key corrupted at a fragment boundary");
        Assert(bus.TruncatedMessages == 0 && bus.LongestSentWire <= 128 && bus.LongestSentWireBytes <= 128,
            $"Native lobby limit exceeded: chars={bus.LongestSentWire}, bytes={bus.LongestSentWireBytes}, truncated={bus.TruncatedMessages}");

        var random = new Random(7351);
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
        string entropy = new string(Enumerable.Range(0, 6000).Select(_ => alphabet[random.Next(alphabet.Length)]).ToArray()) + "漢字💊";
        host.SetStory(3, 6, null, null, new[] { ("UNICODE_TEST", entropy) });
        TickBoth(bus, host, g1);
        Assert(g1.GetStateSummary().testStr == entropy && g1.GetStateSummary().cf == 6,
            "High-entropy snapshot lost under native send-window limit");
        Assert(bus.RateDroppedMessages == 0, $"Transport burst exceeded bounded send window: {bus.RateDroppedMessages} lost wires");
        host.RejectNextSend();
        host.SetStory(3, 7);
        TickBoth(bus, host, g1);
        Assert(g1.GetStateSummary().cf == 7 && host.PendingSends() == 0,
            "Native false-send result lost a fragment instead of retrying it");

        // Self-echo suppression: guest receives its own sender packet and drops it silently
        int hostLogsBefore = host.GetLogs().Length;
        bus.ReorderMultiPart = false;
        bus.DuplicateAll = false;
        bus.DeliverRawTo(host, $"HU1|{HostId}|story.hello|{Guid.NewGuid():N}|0/1|");
        Assert(!host.GetLogs().Any(l => l.Contains("no handler")), "Self-echo processed unexpectedly");

        // Malformed chunk header + >30s partial expiry
        bus.DeliverRawTo(g1, $"HU1|{HostId}|story.snap|badhdr|2/2|abc");
        bus.DeliverRawTo(g1, $"HU1|{HostId}|story.snap|exp1|0/2|chunk0");
        g1.AdvanceClock(35f);
        bus.DeliverRawTo(g1, $"HU1|{HostId}|story.snap|exp1|1/2|chunk1"); // chunk0 expired -> incomplete
        Assert(g1.GetLogs().Any(l => l.Contains("rejected invalid chunk header")), "Missing invalid header log");
        Assert(g1.GetStateSummary().act == 3, "Expired partial unexpectedly altered state");

        host.Dispose(); g1.Dispose();
    }

    private static void TestSuite2_SnapshotAndAuthority()
    {
        var (bus, host, g1, _) = MakeLobby();
        host.SetWorldLoaded(true);
        g1.SetWorldLoaded(true);
        host.SetStory(2, 4, new[] { "A1_Done" }, new[] { ("A1_Beat", 4) }, new[] { ("VinceSpot", "alley_1") });
        TickBoth(bus, host, g1);

        // Guest mutations must fail completely because StoryState guards all setters with !Net.IsHost
        g1.AttemptGuestMutations();
        var gs = g1.GetStateSummary();
        Assert(gs.act == 2 && gs.cf == 4 && !gs.guestFlag && gs.a1Beat == 4 && g1.GetString("ILLEGAL_STR") == "",
            $"Guest mutated local StoryState: act={gs.act} flag={gs.guestFlag}");

        // Spoofed snapshot from non-host SteamId must be rejected cleanly
        string fakePayload = "9|99||||||";
        string encFake = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("bad"));
        _ = encFake;
        g1.SpoofFromHostMessage($"HU1|{SpooferId}|story.snap|{Guid.NewGuid():N}|0/1|{fakePayload}");
        Assert(g1.GetStateSummary().act == 2, "Spoofed non-host snapshot accepted!");
        Assert(g1.GetLogs().Any(l => l.Contains("ignored host message")), "Missing host spoof rejection log");

        // HostId == 0 ("unknown owner") must be rejected
        var unknownHostBus = new WireBus();
        using var gUnknown = new PeerNode("GUnknown", Guest1Id, 0UL, isHost: false, inCoop: true, unknownHostBus, _modulePath);
        gUnknown.SetWorldLoaded(true);
        gUnknown.SpoofFromHostMessage($"HU1|{HostId}|story.snap|{Guid.NewGuid():N}|0/1|{fakePayload}");
        Assert(!gUnknown.GetStateSummary().haveSnap, "Snapshot accepted while HostId == 0!");

        host.Dispose(); g1.Dispose();
    }

    private static void TestSuite3_TextsQueueAndReplay()
    {
        // Only Host + Guest1 initially in lobby; Guest2 will join late AFTER 23 texts have fired
        var (bus, host, g1, _) = MakeLobby(includeG2: false);
        g1.RunGuestPhoneWrapperCheck();
        host.SetWorldLoaded(true);
        // Guest1 has NOT loaded world yet -> texts from host queue in PendingTexts until WorldLoaded + ActorsReady
        g1.SetWorldLoaded(false);
        g1.SetActorsReady(false);

        for (int i = 1; i <= 23; i++)
        {
            host.SendHostText($"Ping #{i}");
        }
        bus.Pump();
        Assert(g1.GetReceivedTextCount() == 0, $"Texts fired before WorldLoaded on G1 ({g1.GetReceivedTextCount()})");
        Assert(g1.GetLogs().Any(l => l.Contains("queued text seq=")), "Missing queued text log");

        // The real guest receives messages before its later OnPreLoad callback.
        // That second loading boundary must preserve incoming data from this lobby.
        g1.RepeatLoadBoundary();
        g1.RepeatLoadBoundary();

        // Now G1 loads world -> FlushTexts delivers all 23 queued messages once
        g1.SetWorldLoaded(true);
        g1.SetActorsReady(true);
        g1.Tick();
        Assert(g1.GetReceivedTextCount() == 23, "Repeated load callback discarded the pre-world text queue");
        TickBoth(bus, host, g1);
        Assert(g1.GetReceivedTextCount() == 23, $"Expected 23 flushed texts on G1, got {g1.GetReceivedTextCount()}");

        // Now late-joining Guest2 enters the lobby AFTER those 23 texts -> triggers story.hello on WorldLoaded
        // Host caps RecentTexts replay to last 20 messages (seq 4..23)
        using var g2 = new PeerNode("Guest2", Guest2Id, HostId, isHost: false, inCoop: true, bus, _modulePath);
        g2.SetWorldLoaded(true);
        TickBoth(bus, host, g1, g2);
        int g2CountAfterJoin = g2.GetReceivedTextCount();
        Assert(g2CountAfterJoin == 20, $"Expected 20 replayed texts on late-join G2, got {g2CountAfterJoin}");
        Assert(g2.GetReceivedTexts().First() == "Ping #4" && g2.GetReceivedTexts().Last() == "Ping #23", "Wrong replay window on G2");

        // Trigger a second hello on G1 & G2 -> dedup ensures zero duplicate texts!
        g1.ForceSendHello();
        g2.ForceSendHello();
        host.SendHostText("Ping #24");
        TickBoth(bus, host, g1, g2);
        Assert(g1.GetReceivedTextCount() == 24 && g2.GetReceivedTextCount() == 21,
            $"Duplicate text leaked after replay/hello! g1={g1.GetReceivedTextCount()} g2={g2.GetReceivedTextCount()}");

        // A fresh process under the SAME Steam ID has no runtime sequence memory.
        // The host must not substitute that client's previous replay acknowledgement.
        for (int reconnect = 0; reconnect < 2; reconnect++)
        {
            using var fresh = new PeerNode("ReconnectedGuest2", Guest2Id, HostId, false, true, bus, _modulePath);
            fresh.SetWorldLoaded(false);
            host.AdvanceClock(4f);
            fresh.ForceSendHello();
            bus.Pump();
            Assert(fresh.GetReceivedTextCount() == 0, "Reconnect delivered texts before world readiness");
            fresh.SetWorldLoaded(true);
            TickBoth(bus, host, g1, fresh);
            Assert(fresh.GetReceivedTextCount() == 20,
                $"Fresh same-ID reconnect {reconnect} lost replay: {fresh.GetReceivedTextCount()} instead of 20");
            fresh.ForceSendHello();
            TickBoth(bus, host, g1, fresh);
            Assert(fresh.GetReceivedTextCount() == 20, "Reconnect hello duplicated texts");
        }

        host.Dispose(); g1.Dispose();
    }

    private static void TestSuite4_ActorsAndDown()
    {
        var (bus, host, g1, g2) = MakeLobby(includeG2: true);
        host.SetWorldLoaded(true);
        g1.SetWorldLoaded(true);
        g2.SetWorldLoaded(true);
        host.SetStory(3, 2, null, new[] { ("A3_Beat", 4), ("A3_Mode", 1) });

        // Host places crew1 at (10, 0, 10) -> initial placement >15m from Holding(0,1,0) warps guest once
        host.HostPlaceActor("crew1", 10f, 0f, 10f);
        TickBoth(bus, host, g1, g2);
        var s0 = g1.GetActorStats("crew1");
        Assert(s0.warps >= 1 && g1.IsActorActive("crew1"), "Initial guest placement failed");

        // Small host walk (<=15m: +4m on X) -> guest calls SetDestination, NOT Warp
        host.HostMoveActor("crew1", 14f, 0f, 10f);
        TickBoth(bus, host, g1, g2);
        var sWalk = g1.GetActorStats("crew1");
        Assert(sWalk.dests > s0.dests && sWalk.warps == s0.warps, $"Short move should SetDestination without Warp, got dests={sWalk.dests} warps={sWalk.warps}");

        // Large host teleport (>15m: +30m on X) -> guest calls Place/Warp
        host.HostMoveActor("crew1", 44f, 0f, 10f);
        TickBoth(bus, host, g1, g2);
        var sWarp = g1.GetActorStats("crew1");
        Assert(sWarp.warps > sWalk.warps && Math.Abs(sWarp.x - 44f) < 0.01f, $"Long move should Warp, got warps={sWarp.warps} x={sWarp.x}");

        // Actor down from G1 & G2 for the same role + stale step guard + rat down
        g1.GuestSendActorDown("role:crew1");
        g2.GuestSendActorDown("role:crew1"); // same role from second guest -> host HostDownSeen dedup ignores 2nd
        g1.GuestSendActorDown("rat:rat_1");
        bus.Pump();
        var dc1 = host.GetHostActorDownCounts();
        Assert(dc1.a3Count == 1 && dc1.a5Count == 1 && dc1.ratDown == 1, $"Expected deduped actor_down counts 1/1/1, got {dc1}");

        // Host advances beat so Guest1's stale step report must be rejected on host
        host.SetStory(3, 2, null, new[] { ("A3_Beat", 5), ("A3_Mode", 1) });
        string staleStep = "3:0:0:4:0:0:0:0:1:0:0";
        g1.SpoofFromHostMessage($"dummy"); // no-op
        bus.DeliverRawTo(host, $"HU1|{Guest1Id}|story.actor_down|{Guid.NewGuid():N}|0/1|role:crew2|{Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(staleStep))}");
        Assert(host.GetHostActorDownCounts().a3Count == 1, "Stale step actor_down accepted on host!");

        host.Dispose(); g1.Dispose(); g2.Dispose();
    }

    private static void TestSuite5_JobsAndRaids()
    {
        var (bus, host, g1, g2) = MakeLobby(includeG2: true);
        host.SetWorldLoaded(true);
        g1.SetWorldLoaded(true);
        g2.SetWorldLoaded(true);
        host.SetStory(2, 1);
        TickBoth(bus, host, g1, g2);

        // Host starts a job talk, guests sync Jobs.Busy + Jobs.NetStep
        host.HostStartJob("A2_PickRoute", "Pick tonight's route", "North Pier", "South Yard");
        g1.SetGuestJobStep(true, "A2_PickRoute");
        g2.SetGuestJobStep(true, "A2_PickRoute");
        TickBoth(bus, host, g1, g2);

        var opts = g1.GetContactOptions();
        Assert(opts.Length == 2 && opts[0] == "North Pier" && opts[1] == "South Yard", $"Guest didn't receive job choices: [{string.Join(",", opts)}]");

        // Forged wrong token ignored
        bus.DeliverRawTo(host, $"HU1|{Guest1Id}|jobs.choose|{Guid.NewGuid():N}|0/1|WRONG_TOKEN|0");
        Assert(host.GetHostJobChoice() == -1, "Forged job token executed!");

        // Real guest choice executes host's captured delegate
        Assert(g1.GuestChooseJob(1), "GuestChooseJob returned false");
        bus.Pump();
        Assert(host.GetHostJobChoice() == 1, $"Host expected choice index 1, got {host.GetHostJobChoice()}");

        // Host broadcasts job finished -> client quest completion fires on guests
        host.HostSendJobFinished("J_Pier");
        bus.Pump();
        Assert(g1.GetCompletedClientQuests().Contains("J_Pier") && g2.GetCompletedClientQuests().Contains("J_Pier"), "jobs.finished not applied on guests");

        // Raid tip -> guest answers via phone response button -> RaidKey validated on host
        host.HostStartRaid(5, "Barn", "Cops spotted near the Barn!");
        TickBoth(bus, host, g1, g2);
        Assert(g1.GuestTriggerTextButton("Move the stash"), "Guest missing raid phone button");
        bus.Pump();
        var raidAns = host.GetRaidAnswers();
        Assert(raidAns.Length == 1 && raidAns[0], $"Host did not record Raid Answer=true (count={raidAns.Length})");

        host.Dispose(); g1.Dispose(); g2.Dispose();
    }

    private static void TestSuite6_PlugsMultiGuest()
    {
        var (bus, host, g1, g2) = MakeLobby(includeG2: true);
        host.SetWorldLoaded(true);
        g1.SetWorldLoaded(true);
        g2.SetWorldLoaded(true);

        // Evening (hour 20): Host in Act 3 unlocks Dutch & Mouse & unlocks a drug so Sable also unlocks
        host.SetTime(2, 20);
        g1.SetTime(2, 20);
        g2.SetTime(2, 20);
        host.SetStory(3, 0, new[] { "PLUG_K_dutch", "PLUG_K_sable", "PLUG_K_mouse", "LAB_Act2", "LAB_Act3", "LAB_molly" }, null, new[] { ("VinceSpot", "meet_vince") });
        host.SetCash(5000f);
        g1.SetCash(1000f);
        g2.SetCash(2500f);

        TickBoth(bus, host, g1, g2); // Places Dutch on host & mirrors active actor + builds guest menu
        var dutchOpts = g1.GetPlugOptions("plug_dutch");
        Assert(dutchOpts.Length >= 4, $"Guest1 failed to build plug_dutch menu (len={dutchOpts.Length})");

        // Guest1 buys from Dutch twice (2 lots of 5 = 10 units <= 12 cap; drug item adds CaseFile on host), 3rd buy exceeds 12/day cap!
        float hostCashBefore = host.GetCash();
        int g1TotalDrugsBefore = g1.CountBagItem("hyland:products/molly") + g1.CountBagItem("hyland:products/ketamine") + g1.CountBagItem("hyland:products/tar");
        // Find first drug option (contains "5x ")
        int drugIdx = Array.FindIndex(dutchOpts, o => o.StartsWith("5x "));
        Assert(drugIdx >= 0, $"No 5x drug option on Dutch: [{string.Join(", ", dutchOpts)}]");

        Assert(g1.GuestBuyPlugOption("plug_dutch", drugIdx), "RouteChoice dutch 1 failed");
        bus.Pump();
        Assert(g1.GuestBuyPlugOption("plug_dutch", drugIdx), "RouteChoice dutch 2 failed");
        bus.Pump();
        // Wait: 10 units bought so far; 3rd buy of 5 -> 15 > 12 -> DENY:out, Guest1 pays nothing on 3rd!
        float g1CashAfterTwo = g1.GetCash();
        Assert(g1.GuestBuyPlugOption("plug_dutch", drugIdx), "RouteChoice dutch 3 failed");
        bus.Pump();
        Assert(Math.Abs(g1.GetCash() - g1CashAfterTwo) < 0.01f, $"3rd Dutch buy over 12-unit cap charged guest! before={g1CashAfterTwo} after={g1.GetCash()}");
        Assert(Math.Abs(host.GetCash() - hostCashBefore) < 0.01f, "Host wallet touched by Guest1 Dutch purchase!");
        Assert(host.GetInt("PLUG_dutch_2") == 10, $"Expected host PLUG_dutch_2=10, got {host.GetInt("PLUG_dutch_2")}");

        // Daytime (hour 13): Sable appears. First verify local cash guard blocks $2500 < formula price ($3300+); then give $6000 and buy!
        host.SetTime(2, 13);
        g1.SetTime(2, 13);
        g2.SetTime(2, 13);
        TickBoth(bus, host, g1, g2);
        var sableOpts = g2.GetPlugOptions("plug_sable");
        int formulaIdx = Array.FindIndex(sableOpts, o => o.Contains("formula"));
        Assert(formulaIdx >= 0, $"Sable missing formula option on Guest2: [{string.Join(", ", sableOpts)}]");

        Assert(g2.GuestBuyPlugOption("plug_sable", formulaIdx), "G2 formula buy failed to route");
        Assert(Math.Abs(g2.GetCash() - 2500f) < 0.01f, "Local cash guard failed when cash < formula price");
        Assert(g2.GetLogs().Any(l => l.Contains("blocked locally")), "Missing local block log");

        g2.SetCash(6000f);
        float g2CashBeforeFormula = g2.GetCash();
        string boughtFormulaText = sableOpts[formulaIdx];
        Assert(g2.GuestBuyPlugOption("plug_sable", formulaIdx), "G2 formula buy failed to route with $6000");
        bus.Pump();
        // Before G1 receives the updated snapshot/rebuilds menu, G1 ALSO tries buying that same formula -> host denies already_unlocked!
        g1.SetCash(6000f);
        int g1FormulaIdx = Array.FindIndex(g1.GetPlugOptions("plug_sable"), o => o == boughtFormulaText);
        if (g1FormulaIdx >= 0)
        {
            Assert(g1.GuestBuyPlugOption("plug_sable", g1FormulaIdx), "G1 duplicate formula route failed");
            bus.Pump();
            Assert(Math.Abs(g1.GetCash() - 6000f) < 0.01f, $"Duplicate formula buy charged G1! cash={g1.GetCash()}");
        }
        TickBoth(bus, host, g1, g2);
        Assert(g2.GetCash() < g2CashBeforeFormula, $"Guest2 was not charged for Sable formula (cash={g2.GetCash()})");
        // Verify host & both guests see both formulas unlocked (molly + newly bought one)
        int unlockedOnHost = new[] { "molly", "ketamine", "tar" }.Count(id => host.IsLabUnlocked(id));
        int unlockedOnG1 = new[] { "molly", "ketamine", "tar" }.Count(id => g1.IsLabUnlocked(id));
        Assert(unlockedOnHost == 2 && unlockedOnG1 == 2, $"Formula unlock did not sync: host={unlockedOnHost} g1={unlockedOnG1}");
        string formulaDrug = boughtFormulaText.Contains("Ketamine") ? "ketamine" : "tar";
        Assert(host.RecipeAvailable(formulaDrug) && g1.RecipeAvailable(formulaDrug) && g2.RecipeAvailable(formulaDrug),
            "Formula flag synced but actual recipe availability did not");
        host.SetLabUnlocked(formulaDrug, false);
        TickBoth(bus, host, g1, g2);
        Assert(!g1.RecipeAvailable(formulaDrug) && !g2.RecipeAvailable(formulaDrug), "Guest kept a stale unlocked recipe after host lock");
        host.SetLabUnlocked(formulaDrug, true);
        TickBoth(bus, host, g1, g2);
        Assert(g1.RecipeAvailable(formulaDrug) && g2.RecipeAvailable(formulaDrug), "Guest recipe did not recover after host re-unlock");

        // Same-day unlock changes must invalidate both the visible stock and
        // formula choice, even for a guest who did not make the purchase.
        foreach (string drug in new[] { "molly", "ketamine", "tar" }) host.SetLabUnlocked(drug, true);
        TickBoth(bus, host, g1, g2);
        Assert(!g1.GetPlugOptions("plug_sable").Any(o => o.Contains("formula")) &&
               !g2.GetPlugOptions("plug_sable").Any(o => o.Contains("formula")),
            "Same-day guest Sable menu retained an already-unlocked formula");
        host.SetLabUnlocked(formulaDrug, false);
        TickBoth(bus, host, g1, g2);
        Assert(g1.GetPlugOptions("plug_sable").Any(o => o.Contains("formula")) &&
               g2.GetPlugOptions("plug_sable").Any(o => o.Contains("formula")),
            "Same-day guest Sable menu did not regain the newly available formula");

        // Hour 12 on day 3: Mouse relays noon phone menu -> G1 orders -> G1 picks up dead drop
        host.SetTime(3, 12);
        g1.SetTime(3, 12);
        g2.SetTime(3, 12);
        host.PlugOnHour();
        TickBoth(bus, host, g1, g2);
        var mouseBtns = g1.GetMouseMenuButtons();
        Assert(mouseBtns.Length == 3, $"Expected 3 Mouse phone options on G1, got {mouseBtns.Length}");
        g1.SetCash(5000f);
        float g1BeforeMouse = g1.GetCash();
        Assert(g1.GuestOrderMouse(mouseBtns[0]), "Guest1 Mouse phone order failed");
        TickBoth(bus, host, g1, g2);
        Assert(g1.GetCash() < g1BeforeMouse, $"Guest1 not charged for Mouse phone order (cash={g1.GetCash()} vs {g1BeforeMouse})");
        Assert(!string.IsNullOrEmpty(host.GetString("PLUG_M_Drop")) && host.IsActorActive("plug_mouse"), "Host did not spawn Mouse drop");

        var dropOpts = g1.GetPlugOptions("plug_mouse");
        Assert(dropOpts.Length == 1, $"Guest1 missing plug_mouse pickup option (len={dropOpts.Length})");
        Assert(g1.GuestBuyPlugOption("plug_mouse", 0), "Guest1 Mouse drop pickup route failed");
        TickBoth(bus, host, g1, g2);
        Assert(host.GetString("PLUG_M_Drop") == "", "Mouse drop was not cleared after Guest1 pickup");
        Assert(Math.Abs(host.GetCash() - hostCashBefore) < 0.01f, "Host wallet touched during Mouse flow!");

        // Verify Guest1's inventory actually increased from Dutch (10x) + Mouse (10x)
        int g1TotalDrugsAfter = g1.CountBagItem("hyland:products/molly") + g1.CountBagItem("hyland:products/ketamine") + g1.CountBagItem("hyland:products/tar");
        Assert(g1TotalDrugsAfter >= g1TotalDrugsBefore + 20, $"Expected G1 inventory +20 drugs from Dutch+Mouse, got +{g1TotalDrugsAfter - g1TotalDrugsBefore}");

        // Verify CaseFileSystem recorded drug purchases on Host only
        Assert(host.GetCaseFileLogCount() >= 2 && g1.GetCaseFileLogCount() == 0,
            $"CaseFile attribution wrong: host={host.GetCaseFileLogCount()} g1={g1.GetCaseFileLogCount()}");

        host.Dispose(); g1.Dispose(); g2.Dispose();
    }

    private static void TestSuite7_CashAndDeals()
    {
        var (bus, host, g1, _) = MakeLobby();
        host.SetWorldLoaded(true);
        g1.SetWorldLoaded(true);
        g1.SetCash(100f);
        g1.CashResync(); // _guestLast = 100
        TickBoth(bus, host, g1);

        // Legitimate +250 gain on Guest1 -> Host credits Act1 & Act3 EarnedFromGuests
        g1.SetCash(350f);
        g1.Tick();
        bus.Pump();
        Assert(host.GetEarned().earned == 250, $"Host earned expected 250, got {host.GetEarned().earned}");

        // Cash.Suppress=true (e.g., FeatureTransactions refund / bank withdraw) must NOT trigger story.cash!
        g1.SetCashSuppress(true);
        g1.SetCash(850f);
        g1.Tick();
        bus.Pump();
        Assert(host.GetEarned().earned == 250, $"Suppressed cash change still incremented host earned: {host.GetEarned().earned}");

        // story.deal: within 3s of host deal -> ignored; after >3s -> accepted
        host.SetHostDealNow();
        g1.GuestSendDeal("cust_1");
        bus.Pump();
        Assert(host.GetEarned().deals == 0, "Guest deal within 3s of host deal was double-counted");

        host.AdvanceClock(4f);
        g1.GuestSendDeal("cust_2");
        bus.Pump();
        Assert(host.GetEarned().deals == 1, $"Guest deal after 4s not counted (deals={host.GetEarned().deals})");

        host.Dispose(); g1.Dispose();
    }

    private static void TestSuite8_FeatureTransactions()
    {
        TestOverdoseLifecycle();
        var (bus, host, g1, _) = MakeLobby();
        host.RunFeatureSelfTest();
        host.SetWorldLoaded(true);
        g1.SetWorldLoaded(true);
        host.SetCash(10000f);
        g1.SetCash(2000f);

        host.ConfigureRival(false);
        TickBoth(bus,host,g1);
        Assert(g1.RivalOptionCount()==3,"Guest rival menu missing after actor/state snapshot");
        g1.PickRival(); TickBoth(bus,host,g1);
        Assert(host.RivalChoiceCount()==1,"Guest rival choice did not reach host once");
        host.ConfigureRival(true); TickBoth(bus,host,g1);
        Assert(g1.RivalOptionCount()==0,"Defeated rival retained guest choices");
        g1.PickRival(); TickBoth(bus,host,g1);
        Assert(host.RivalChoiceCount()==1,"Stale guest rival choice executed after defeat");
        TickBoth(bus, host, g1);

        float hostCash0 = host.GetCash();

        // Actual Snitch.cs must expose the mirrored choices and charge only the
        // requesting guest through the real transaction escrow/replay machinery.
        host.ConfigureSnitch("sam_thompson");
        TickBoth(bus,host,g1);
        Assert(g1.VisibleSnitchChoices()==3,"Guest snitch choices missing/host-only");
        bus.DuplicateAll=true;
        g1.ResolveSnitch("bribe");
        TickBoth(bus,host,g1);
        bus.DuplicateAll=false;
        Assert(host.GetString("SNITCH_Res")=="bribed","Guest snitch choice was not resolved on host");
        Assert(Math.Abs(g1.GetCash()-1400f)<.01f && Math.Abs(host.GetCash()-hostCash0)<.01f,"Guest snitch bribe charged wrong wallet or twice");
        g1.SetCash(2000f);

        // 1) Guest1 hires runner ($400), pays bonus ($100), verifies shared Crew state & host wallet untouched
        g1.GuestSendFeature("crew.hire:runner");
        TickBoth(bus, host, g1);
        Assert(host.IsCrewHired("runner") && g1.IsCrewHired("runner"), "Crew hire didn't sync to host/guest");
        Assert(Math.Abs(g1.GetCash() - 1600f) < 0.01f && Math.Abs(host.GetCash() - hostCash0) < 0.01f, "Crew hire cash wrong");

        g1.GuestSendFeature("crew.pay:runner");
        TickBoth(bus, host, g1);
        Assert(host.GetCrewBonusCalls() == 1 && Math.Abs(g1.GetCash() - 1500f) < 0.01f, "Crew pay failed");

        // 2) Full-bag deferred settlement: stash.loot grants $350 + 2x molly; with 0 bag space, delivery defers cleanly until space opens!
        g1.SetBagCapacity(0);
        g1.GuestSendFeature("stash.loot:drop1");
        TickBoth(bus, host, g1);
        Assert(g1.CountBagItem("hyland:products/molly") == 0 && Math.Abs(g1.GetCash() - 1500f) < 0.01f, "Loot granted before bag had room!");

        g1.SetBagCapacity(8);
        TickBoth(bus, host, g1);
        Assert(g1.CountBagItem("hyland:products/molly") == 2 && Math.Abs(g1.GetCash() - 1850f) < 0.01f,
            $"Deferred loot did not settle when space freed: qty={g1.CountBagItem("hyland:products/molly")} cash={g1.GetCash()}");

        // 3) Quality preservation via stash.hide + stash.take
        g1.ClearBag();
        g1.GiveBagItem("hyland:products/molly", 3, "Premium");
        g1.GuestSendFeature("stash.hide:molly:3");
        TickBoth(bus, host, g1);
        Assert(host.GetSafeUnits() == 3 && g1.CountBagItem("hyland:products/molly") == 0, "stash.hide failed");

        g1.GuestSendFeature("stash.take");
        TickBoth(bus, host, g1);
        Assert(host.GetSafeUnits() == 0 && g1.CountBagQuality("hyland:products/molly", "Premium") == 3,
            $"stash.take lost quality or qty: premium={g1.CountBagQuality("hyland:products/molly", "Premium")}");

        // 4) Dropped feat.result retry -> FTX_ replay ledger stops double-execution on retry!
        bool dropFirstResult = true;
        bus.DropFilter = p =>
        {
            if (dropFirstResult && p.Channel == "feat.result") { dropFirstResult = false; return true; }
            return false;
        };
        g1.GuestSendFeature("crew.pay:runner");
        bus.Pump(); // feat.result was dropped once; host settled BonusCalls=2 and recorded FTX_
        Assert(host.GetCrewBonusCalls() == 2, "First crew.pay did not execute on host");
        Assert(Math.Abs(g1.GetCash() - 1750f) < 0.01f, $"Guest escrow should already hold $100 (expected $1750, got ${g1.GetCash()})");
        // Advance >3s so Guest1 Pending tx retries feat.act -> host replays cached FTX_ result WITHOUT running PayBonus again!
        g1.AdvanceClock(4f);
        g1.Tick();
        bus.Pump();
        Assert(host.GetCrewBonusCalls() == 2, $"Retry re-executed PayBonus! calls={host.GetCrewBonusCalls()}");
        Assert(g1.GetLogs().Any(l => l.Contains("requester settled")), "Guest retry did not settle");

        // 5) Seed mismatch & excessive cash spoof rejected + bounded 64-entry FTX_ ledger
        bus.DeliverRawTo(host, $"HU1|{Guest1Id}|feat.act|{Guid.NewGuid():N}|0/1|{Guid.NewGuid():N}|99999|{Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("crew.hire:x"))}|9000||0");
        Assert(!host.IsCrewHired("x"), "Excessive cash (>1000) or bad seed accepted");

        // Verify FTX ledger stays bounded <= 64 entries per sender
        for (int i = 0; i < 70; i++)
        {
            g1.GuestSendFeature("crew.pay:runner");
            bus.Pump();
        }
        int ftxCount = host.GetFtxLedgerCount(Guest1Id);
        Assert(ftxCount <= 64, $"FTX replay ledger unbounded: {ftxCount}");
        Assert(Math.Abs(host.GetCash() - hostCash0) < 0.01f, $"Host wallet mutated by guest feature txs: {host.GetCash()} vs {hostCash0}");

        host.Dispose(); g1.Dispose();
    }

    private static void TestOverdoseLifecycle()
    {
        var (bus,host,g1,_) = MakeLobby();
        host.SetWorldLoaded(true); g1.SetWorldLoaded(true);
        bus.Trace.Clear();
        for(int i=0;i<5;i++) { host.OdTick(.5f); g1.OdTick(.5f); bus.Pump(); }
        Assert(!bus.Trace.Any(s=>s.Contains("od.down")||s.Contains("od.states")),"Healthy peers emitted idle OD traffic");
        g1.OdCommand("collapse"); g1.OdTick(1.1f); bus.Pump();
        string token=g1.OdToken();
        Assert(host.OdCount()==1,"Host missed guest collapse");
        host.OdDistance(8); host.OdNarcan(); bus.Pump();
        Assert(g1.OdDown(),"Out-of-range Narcan revived guest");
        host.OdDistance(2); host.OdNarcan(); bus.Pump();
        Assert(!g1.OdDown() && host.OdCount()==0,"Nearby Narcan did not clear both peers");
        g1.OdSend("od.down",Guest1Id+"|"+token+"|18.00"); bus.Pump();
        Assert(host.OdCount()==0,"Replayed revived token reinserted downed player");
        g1.OdCommand("collapse"); g1.OdTick(1.1f); bus.Pump();
        token=g1.OdToken(); g1.OdNarcan(); bus.Pump();
        Assert(!g1.OdDown() && host.OdCount()==0,"Self-Narcan left host roster stale");
        g1.OdSend("od.down",Guest1Id+"|"+token+"|18.00"); bus.Pump();
        Assert(host.OdCount()==0,"Self-Narcan token replay accepted");
        g1.OdCommand("collapse"); g1.OdTick(1.1f); bus.Pump();
        for(int i=0;i<38;i++) { g1.OdTick(.5f); bus.Pump(); }
        Assert(!g1.OdDown() && host.OdCount()==0,"Expired guest window left host roster stale");
        Console.WriteLine("[PASS] OD lifecycle: healthy silence, range rejection, teammate/self Narcan, stale-token rejection, expiry clear (production Overdose.cs)");
        host.ContactSetup(); g1.ContactSetup(); host.ContactLock(); TickBoth(bus,host,g1);
        Assert(host.ContactIsLocked() && g1.ContactIsLocked(),"Feature contact loss did not mirror to guest");
        host.ContactRegain(); TickBoth(bus,host,g1);
        Assert(!host.ContactIsLocked() && !g1.ContactIsLocked(),"Regained contact stayed locked on guest");
        Console.WriteLine("[PASS] Feature contact lock/regain mirrors host snapshots (production FeatureContacts.cs)");
        g1.FeatureUiProbe(); TickBoth(bus,host,g1);
        var counts=g1.FeatureRefreshCounts(); host.FeatureUiChange(); TickBoth(bus,host,g1);
        var after=g1.FeatureRefreshCounts();
        Assert(after.turf>counts.turf && after.ops>counts.ops,"Host turf/stash/burner snapshot did not refresh open guest apps");
        Console.WriteLine("[PASS] Host turf/stash/burner snapshot refreshes guest apps (production FeatureTransactions.cs)");
        host.Dispose(); g1.Dispose();
    }
}
