using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using S1API.GameTime;
using UnityEngine;

namespace HylandUnderworld
{
    public static class PeerDriver
    {
        private static Action<string> _busSend;
        private static bool _rejectNextSend;
        private static int _lastJobChoice = -1;

        public static void Configure(ulong me, ulong hostId, bool isHost, bool inCoop, Action<string> busSend)
        {
            _busSend = busSend;
            _lastJobChoice = -1;
            Core.WorldLoaded = false;
            Actors.Ready = true;
            Actors.Restored = true;
            Actors.Active.Clear();
            Actors.PlaceCalls = 0;
            Actors.ParkCalls = 0;
            foreach (var r in Actors.Roles)
            {
                var n = Actors.Bodies[r];
                n.Position = Actors.Holding;
                n.Movement.WarpCount = 0;
                n.Movement.DestCount = 0;
                n.Movement.Destinations.Clear();
            }
            Talk.AnyInProgress = false;
            Talk.Built.Clear();
            Talk.Heads.Clear();
            Talk.Containers.Clear();

            Run.Seed = 4242;
            Roll.Forced = null;
            Cash.Suppress = false;
            Cash.Balance = 0f;
            DealHook.LastHostDeal = -99f;
            TimeManager.ElapsedDays = 1;
            TimeManager.CurrentTime = 1200;

            Net.ResetRuntime();
            StorySync.Reset();
            CashSync.ResetRuntime();
            JobsRaidsSync.Reset();
            FeatureTransactions.ResetRuntime();
            PlugNpcs.ResetRuntime();

            LabContent.Gated = true;
            LabContent.Unlocked.Clear();
            LabContent.InventoryItems.Clear();
            Stashes.SafeDropBatches.Clear();
            CrewHiring.Hired.Clear();
            CrewHiring.BonusCalls = 0;
            BurnerPhone.NextOk = true;
            Contact.ReceivedTexts.Clear();
            Contact.RemotePhones.Clear();
            CaseFileSystem.Log.Clear();
            FeatureUtil.Notifications.Clear();
            GameChoice.Entries.Clear();
            Jobs.Busy = false;
            Jobs.NetStep = "";
            Jobs.CompletedClientQuests.Clear();
            Raids.Answers.Clear();
            Act1.ClientQuests = 0;
            Act1.EarnedFromGuests = 0;
            Act1.Deals = 0;
            Act2.RatDownCalls = 0;
            Act3.DownRoles.Clear();
            Act3.EarnedFromGuests = 0;
            Act3.Deals = 0;
            Act5.DownRoles.Clear();
            Log.Lines.Clear();
            UnityEngine.Time.realtimeSinceStartup = 10f;

            var inv = new PlayerInventory();
            PlayerSingleton<PlayerInventory>.Instance = inv;
            Registry.Items.Clear();
            foreach (var d in LabContent.DrugList()) Registry.Items["hyland:products/" + d.id] = new ItemDefinition { ID = "hyland:products/" + d.id };
            foreach (var g in LabContent.IngredientList()) Registry.Items["hyland:" + g.id] = new ItemDefinition { ID = "hyland:" + g.id };
            foreach (var c in Consumables.List()) Registry.Items[Consumables.Ns + ":" + c.id] = new ItemDefinition { ID = Consumables.Ns + ":" + c.id };
            Registry.Items[BurnerPhone.ItemId] = new ItemDefinition { ID = BurnerPhone.ItemId };

            Net.TestMe = () => me;
            Net.TestHostId = () => hostId;
            Net.TestIsHost = () => isHost;
            Net.TestCoop = () => inCoop;
            Net.TestSend = w => {
                if (_rejectNextSend) { _rejectNextSend=false; Net.NativeSendResult(false); return; }
                _busSend?.Invoke(w);
            };

            StorySync.Init();
            CashSync.Init();
            JobsRaidsSync.Init();
            FeatureTransactions.Init();
            Overdose.ResetRuntime(); Overdose.Init(); FeatureContacts.ResetRuntime();
            Places.TestPlayers.Clear();
            foreach(var code in new[]{hostId,me,76561198000000002UL,76561198000000003UL}.Distinct()) Places.TestPlayers.Add(new Player{PlayerCode=code.ToString()});
            Player.Local=Places.TestPlayers.First(p=>p.PlayerCode==me.ToString());
            PlugNpcs.Init();
            StoryState.ResetRuntime();
            StorySync.Dirty = false;
        }

        public static void SetWorldLoaded(bool loaded)
        {
            Core.WorldLoaded = loaded;
            if (loaded) StorySync.OnWorldLoaded();
        }
        public static void OdCommand(string command) => Overdose.Command(new List<string>{command});
        public static void OdTick(float delta) { Time.deltaTime=delta; Time.realtimeSinceStartup+=delta; Overdose.Tick(); }
        public static bool OdDown() => Overdose.PlayerDowned;
        public static string OdToken() => (string)typeof(Overdose).GetField("_downToken",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).GetValue(null);
        public static int OdCount() => ((System.Collections.IDictionary)typeof(Overdose).GetField("DownPlayers",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).GetValue(null)).Count;
        public static void OdNarcan() => Overdose.OnNarcanUsed();
        public static void OdSend(string channel,string payload) => Net.Send(channel,payload);
        public static void OdDistance(float metres) { foreach(var p in Places.TestPlayers) p.transform.position=new Vector3(p.IsLocalPlayer?0:metres,0,0); }
        public static void ContactSetup()
        {
            Il2CppScheduleOne.Economy.Customer.UnlockedCustomers.Clear(); Il2CppScheduleOne.Economy.Customer.LockedCustomers.Clear();
            Il2CppScheduleOne.Economy.Customer.UnlockedCustomers.Add(new(){NPC=new(){ID="audit_contact"}});
        }
        public static void ContactLock() => FeatureContacts.Lock(Il2CppScheduleOne.Economy.Customer.UnlockedCustomers.Single());
        public static void ContactRegain()
        { var c=Il2CppScheduleOne.Economy.Customer.LockedCustomers.Single(); Il2CppScheduleOne.Economy.Customer.LockedCustomers.Remove(c); Il2CppScheduleOne.Economy.Customer.UnlockedCustomers.Add(c); FeatureContacts.Poll(); }
        public static bool ContactIsLocked() => Il2CppScheduleOne.Economy.Customer.LockedCustomers.Any(c=>c.NPC.ID=="audit_contact");
        public static void FeatureUiProbe() { TurfMapApp.Inst=new(); CrewOpsApp.Inst=new(); }
        public static (int turf,int ops) FeatureRefreshCounts() => (TurfMapApp.Inst.Refreshes,CrewOpsApp.Inst.Refreshes);
        public static void FeatureUiChange()
        { StoryState.SetInt("TURF_Northtown",77); StoryState.SetInt("STASH_SafeUnits",2); StoryState.SetString("STASH_SafeItem","molly"); StoryState.SetInt("BURN_ReadyAt",24); }

        public static void SetActorsReady(bool ready) => Actors.Ready = ready;
        public static void SetTime(int day, int hour) { TimeManager.ElapsedDays = day; TimeManager.CurrentTime = hour * 100; }
        public static void SetSeed(int seed) => Run.Seed = seed;
        public static void AdvanceClock(float seconds) => UnityEngine.Time.realtimeSinceStartup += seconds;
        public static float GetClock() => UnityEngine.Time.realtimeSinceStartup;
        public static int PendingSends() => Net.PendingSends;
        public static void TransportTick() => Net.Tick();
        public static void RejectNextSend() => _rejectNextSend=true;
        public static void RepeatLoadBoundary()
        {
            if (Net.ResetForLoad(Core.WorldLoaded)) StorySync.Reset();
            Core.WorldLoaded=false;
        }
        public static void ReceiveWire(string wire) => Net.ReceiveTestWire(wire);

        public static void Tick()
        {
            Net.Tick();
            StorySync.Tick();
            CashSync.Poll();
            JobsRaidsSync.Tick();
            FeatureTransactions.Tick();
            FeatureContacts.Poll();
            PlugNpcs.Poll();
        }

        // State helpers
        public static void SetStory(int act, int cf, string[] flags, (string k, int v)[] ints, (string k, string v)[] strs)
        {
            StoryState.Act = act;
            StoryState.CaseFile = cf;
            foreach (var f in flags ?? Array.Empty<string>()) StoryState.SetFlag(f, true);
            foreach (var i in ints ?? Array.Empty<(string, int)>()) StoryState.SetInt(i.k, i.v);
            foreach (var s in strs ?? Array.Empty<(string, string)>()) StoryState.SetString(s.k, s.v);
            StorySync.Dirty = true;
        }

        public static void AttemptGuestMutations()
        {
            StoryState.Act = 99;
            StoryState.CaseFile = 99;
            StoryState.SetFlag("ILLEGAL_GUEST_FLAG", true);
            StoryState.SetInt("ILLEGAL_INT", 777);
            StoryState.SetString("ILLEGAL_STR", "bad");
            StoryState.RemovePrefix("A");
        }

        public static (int act, int cf, bool haveSnap, bool guestFlag, int a1Beat, string testStr, int unlockedCount) GetStateSummary()
            => (StoryState.Act, StoryState.CaseFile, StorySync.HaveSnap, StoryState.GetFlag("ILLEGAL_GUEST_FLAG"), StoryState.GetInt("A1_Beat"), StoryState.GetString("UNICODE_TEST") ?? "", LabContent.Unlocked.Count);

        public static string GetString(string key) => StoryState.GetString(key) ?? "";
        public static int GetInt(string key) => StoryState.GetInt(key);
        public static bool GetFlag(string key) => StoryState.GetFlag(key);
        public static void SendHostText(string msg) => Contact.Text(msg);
        public static void ForceSendHello() => Net.Send("story.hello", "");
        public static int GetReceivedTextCount() => Contact.ReceivedTexts.Count;
        public static string[] GetReceivedTexts() => Contact.ReceivedTexts.Select(m => m.Msg).ToArray();
        public static string[] GetLogs() => Log.Lines.ToArray();
        public static string[] GetNotifications() => FeatureUtil.Notifications.ToArray();

        // Actors & ActorDown
        public static void HostPlaceActor(string role, float x, float y, float z) => Actors.Place(role, new Vector3(x, y, z));
        public static void HostParkActor(string role) => Actors.Park(role);
        public static void HostMoveActor(string role, float x, float y, float z) { if (Actors.Get(role) != null) Actors.Get(role).Position = new Vector3(x, y, z); }
        public static bool IsActorActive(string role) => Actors.IsActive(role);
        public static (int warps, int dests, float x, float y, float z) GetActorStats(string role)
        {
            var n = Actors.Get(role);
            return (n.Movement.WarpCount, n.Movement.DestCount, n.Position.x, n.Position.y, n.Position.z);
        }
        public static void GuestSendActorDown(string id) => StorySync.SendActorDown(id);
        public static (int ratDown, int a3Count, int a5Count) GetHostActorDownCounts() => (Act2.RatDownCalls, Act3.DownRoles.Count, Act5.DownRoles.Count);

        // Jobs & Raids
        public static void HostStartJob(string step, string head, params string[] opts)
        {
            _lastJobChoice = -1;
            Jobs.Busy = true;
            Jobs.NetStep = step;
            var list = opts.Select((text, idx) => new Talk.Opt { Text = text, Reply = "ok:" + text, Do = () => _lastJobChoice = idx }).ToList();
            Talk.Set("contact", head, list);
            JobsRaidsSync.JobTalk(head, list);
        }
        public static void SetGuestJobStep(bool busy, string step) { Jobs.Busy = busy; Jobs.NetStep = step; }
        public static int GetHostJobChoice() => _lastJobChoice;
        public static string[] GetContactOptions() => Talk.OptionsOf("contact").Select(o => o.Text).ToArray();
        public static bool GuestChooseJob(int idx) => JobsRaidsSync.RouteChoice("contact", idx);
        public static void HostSendJobFinished(string id) => JobsRaidsSync.JobFinished(id);
        public static string[] GetCompletedClientQuests() => Jobs.CompletedClientQuests.ToArray();

        public static void HostStartRaid(int due, string prop, string tip)
        {
            StoryState.SetInt("RAID_Due", due);
            StoryState.SetString("RAID_Prop", prop);
            StoryState.SetFlag("RAID_Tip", true);
            StoryState.SetFlag("RAID_Ans", false);
            StorySync.Dirty = true;
            JobsRaidsSync.RaidTip(tip);
        }
        public static bool GuestTriggerTextButton(string label)
        {
            for (int i = Contact.ReceivedTexts.Count - 1; i >= 0; i--)
            {
                var btns = Contact.ReceivedTexts[i].Buttons;
                if (btns == null) continue;
                var match = btns.FirstOrDefault(b => b.Label == label);
                if (match != null) { match.OnTriggered?.Invoke(); return true; }
            }
            return false;
        }
        public static bool[] GetRaidAnswers() => Raids.Answers.ToArray();

        // Cash & Deals
        public static void SetCash(float amount) => Cash.Balance = amount;
        public static float GetCash() => Cash.Balance;
        public static void SetCashSuppress(bool s) => Cash.Suppress = s;
        public static void CashResync() => CashSync.Resync();
        public static void SetHostDealNow() => DealHook.LastHostDeal = UnityEngine.Time.realtimeSinceStartup;
        public static void GuestSendDeal(string customerId) => Net.Send("story.deal", customerId);
        public static (int earned, int deals) GetEarned() => (Act1.EarnedFromGuests, Act1.Deals);

        // Inventory & Plugs & Features
        public static void GiveBagItem(string id, int qty, string quality = "Heavenly")
            => PlayerSingleton<PlayerInventory>.Instance.AddItemToInventory(new ItemInstance { ID = id, Quantity = qty, Quality = quality });
        public static int CountBagItem(string id) => (int)PlayerSingleton<PlayerInventory>.Instance.GetAmountOfItem(id);
        public static int CountBagQuality(string id, string quality)
            => PlayerSingleton<PlayerInventory>.Instance.GetAllInventorySlots().Where(s => s.ItemInstance != null && s.ItemInstance.ID == id && s.ItemInstance.Quality == quality).Sum(s => s.Quantity);
        public static void ClearBag() => PlayerSingleton<PlayerInventory>.Instance.Slots.Clear();
        public static void SetBagCapacity(int slots) => PlayerSingleton<PlayerInventory>.Instance.BagCapacitySlots = slots;

        public static void PlugOnHour() => PlugNpcs.OnHour();
        public static void PlugPoll() => PlugNpcs.Poll();
        public static string[] GetPlugOptions(string role) => Talk.OptionsOf(role).Select(o => o.Text).ToArray();
        public static bool GuestBuyPlugOption(string role, int idx) => PlugNpcs.RouteChoice(role, idx);
        public static bool GuestOrderMouse(string label) => PlugNpcs.RoutePhone(label);
        public static string[] GetMouseMenuButtons()
            => Contact.ReceivedTexts.Where(m => m.Buttons != null).SelectMany(m => m.Buttons).Select(b => b.Label).Where(l => l != null && l.StartsWith("Mouse: ")).ToArray();
        public static bool IsLabUnlocked(string id) => LabContent.IsUnlocked(id);
        public static int GetCaseFileLogCount() => CaseFileSystem.Log.Count;

        public static void GuestSendFeature(string action) => FeatureTransactions.Send(action);
        public static void ConfigureSnitch(string id)
        {
            StoryState.SetString("SNITCH_Id",id); StoryState.SetFlag("SNITCH_Done",false); StoryState.SetInt("SNITCH_Clues",1);
            Snitch.HookDialogue(); StorySync.Dirty=true;
        }
        public static int VisibleSnitchChoices() => GameChoice.Entries.Count(e=>e.Id==Snitch.SnitchId && e.Visible());
        public static void ResolveSnitch(string action) => Snitch.Handle(action);
        private static int _rivalChoices;
        public static void ConfigureRival(bool defeated)
        {
            StoryState.SetInt("SE_Clock",10); StoryState.SetFlag("RIV_0_Spawned",true);
            StoryState.SetString("V_RIV.0.name","Test Rivals"); StoryState.SetInt("RIV_0_DownUntil",defeated?100:0);
            Actors.Place("rival_0",new Vector3(3,0,3));
            Talk.Set("rival_0","Host menu",new List<Talk.Opt> { new(){Text="Scare",Do=()=>_rivalChoices++}, new(){Text="Fight"}, new(){Text="Report"} });
            StorySync.Dirty=true;
        }
        public static int RivalOptionCount() => Talk.OptionsOf("rival_0").Count;
        public static int RivalChoiceCount() => _rivalChoices;
        public static void PickRival() => StorySync.RequestChoose("rival_0",0,StorySync.TalkSig());
        public static bool IsCrewHired(string key) => CrewHiring.IsHired(key);
        public static int GetCrewBonusCalls() => CrewHiring.BonusCalls;
        public static void SetBurnerResult(bool ok) => BurnerPhone.NextOk = ok;
        public static int GetSafeUnits() => Stashes.SafeUnits;
        public static void SpoofFromHostMessage(string wire) => Net.ReceiveTestWire(wire);
        public static int GetFtxLedgerCount(ulong from) => StoryState.AllStrings().Count(p => p.Key.StartsWith($"FTX_{from}_"));

        public static void RunTransportSelfTest() => Net.DebugVerify();
        public static bool RecipeAvailable(string id) => LabContent.Unlocked.Contains(id);
        public static void SetLabUnlocked(string id, bool value) => LabContent.Unlock(id, value);
        public static void RunGuestPhoneWrapperCheck()
        {
            var guest = (VinceNpc)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(VinceNpc));
            if (guest.TestResponses != null) throw new Exception("Fixture did not reproduce uninitialized guest wrapper");
            NpcMessaging.Ensure(guest);
            int calls = 0;
            var reply = new S1API.Messaging.Response { Label = "Mouse: Molly", OnTriggered = () => calls++ };
            guest.TestResponses.Add(reply);
            NpcMessaging.Ensure(guest);
            if (guest.TestResponses.Count != 1) throw new Exception("Reinitialization discarded reply callbacks");
            guest.TestResponses[0].OnTriggered();
            if (calls != 1) throw new Exception("Repaired reply callback did not run exactly once");
            var host = new VinceNpc();
            var existing = host.TestResponses;
            host.TestResponses.Add(reply);
            NpcMessaging.Ensure(host);
            if (!ReferenceEquals(existing, host.TestResponses) || host.TestResponses.Count != 1) throw new Exception("Normal host replies changed");
        }
        public static void RunFeatureSelfTest() => FeatureTransactions.DebugVerify();
    }
}
