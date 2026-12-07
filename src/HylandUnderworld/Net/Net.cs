using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using HarmonyLib;
using Il2CppScheduleOne.Networking;

namespace HylandUnderworld
{
    /// <summary>
    /// Mod-to-mod messages between co-op players over the game's own Steam lobby chat (SteamLobbyService.SendMessage /
    /// OnLobbyMessage). Not in a lobby (solo) = we are the authority and nothing is sent.
    /// Wire format: "HU1|&lt;senderSteamId&gt;|&lt;channel&gt;|&lt;msgId&gt;|&lt;part&gt;/&lt;parts&gt;|&lt;payload chunk&gt;".
    /// HU2 has the same header and a bounded Deflate/base64 payload; HU1 remains accepted.
    /// The game's lobby receive path truncates complete messages at 128 characters (observed live).
    /// Bound the complete UTF-8 wire to 128 bytes, including headers; own echoes are dropped.
    /// </summary>
    internal static class Net
    {
        private const string Tag = "HU1";
        private const string CompressedTag = "HU2";
        private const int WireLimit = 128;
        private sealed class Outgoing { internal string Channel; internal string[] Wires; internal int Next; }
        private static readonly List<Outgoing> Outbox = new();
        private static float _tokens = 4f, _refillAt, _retryAt;
        private static bool _flushing, _sendingNative, _nativeAccepted;
        internal static int PendingSends => Outbox.Count;
        private static SteamLobbyService _svc;
        private static Il2CppSystem.Action<string> _receiver;
        private static ulong _me;
        private static int _nextId;
        private static string _session = Guid.NewGuid().ToString("N").Substring(0,16);
        private static int _traceRemaining;
        private static readonly Dictionary<string, Action<ulong, string>> Handlers = new Dictionary<string, Action<ulong, string>>();
        private static readonly Dictionary<string, (string[] chunks, float at)> Partial = new Dictionary<string, (string[], float)>();
        private static readonly Dictionary<string, float> Completed = new();
        internal static Func<bool> TestCoop = null;
        internal static Func<bool> TestIsHost = null;
        internal static Func<ulong> TestMe = null;
        internal static Func<ulong> TestHostId = null;
        internal static Action<string> TestSend = null;
        internal static void ReceiveTestWire(string msg) => Receive(msg);

        internal static bool ResetForLoad(bool wasWorldLoaded)
        {
            // Guest lobby traffic begins before S1API's later pre-load callback.
            // Clear when leaving a world/lobby, but preserve this load's incoming
            // fragments, queued texts and pending snapshot across repeated callbacks.
            if (!wasWorldLoaded && Coop && !IsHost)
            { Log.Msg("Net: preserving current guest lobby traffic during load"); return false; }
            ResetRuntime();
            return true;
        }

        internal static void ResetRuntime() {
            if(_svc!=null && _receiver!=null) { try { _svc.OnLobbyMessage -= _receiver; } catch { /* Previous lobby service may already be disposed. */ } }
            _svc=null; _receiver=null; _me=0; _diag=false; _nextId=0; _traceRemaining=0; Partial.Clear(); Completed.Clear(); _nextTry=0f;
            Outbox.Clear(); _tokens=4f; _refillAt=UnityEngine.Time.realtimeSinceStartup; _retryAt=0f;
            _session=Guid.NewGuid().ToString("N").Substring(0,16);
            _flushing=false; _sendingNative=false;
        }

        // Steam's send path can reject bursts without raising an exception. Keep the
        // game's lobby service, but observe its actual Steam result and retry that wire.
        internal static void NativeSendResult(bool accepted) { if (_sendingNative) _nativeAccepted &= accepted; }

        internal static void Tick()
        {
            if (_flushing) return;
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (!Coop) { Outbox.Clear(); _tokens=4f; _refillAt=now; return; }
            _tokens = Math.Min(4f, _tokens + Math.Max(0f, now - _refillAt) * 20f);
            _refillAt = now;
            if (now < _retryAt) return;
            _flushing = true;
            try
            {
                while (Outbox.Count > 0 && _tokens >= 1f)
                {
                    var message = Outbox[0];
                    string wire = message.Wires[message.Next];
                    _tokens -= 1f;
                    _nativeAccepted = true;
                    _sendingNative = true;
                    try { if (TestSend != null) TestSend(wire); else _svc.SendMessage(wire); }
                    finally { _sendingNative = false; }
                    Trace(_nativeAccepted ? "sent" : "rejected", wire);
                    if (!_nativeAccepted) { _retryAt=now+1f; _tokens=0f; break; }
                    if (++message.Next == message.Wires.Length) Outbox.RemoveAt(0);
                }
            }
            catch (Exception e) { _retryAt=now+1f; Log.Err("Net.Tick", e); }
            finally { _flushing = false; }
        }

        internal static void TraceNext(int count)
        {
            _traceRemaining = Math.Clamp(count, 0, 100);
            Log.Msg($"Net: native wire trace budget={_traceRemaining}");
        }

        private static void Trace(string direction, string wire)
        {
            if (_traceRemaining <= 0) return;
            _traceRemaining--;
            Log.Msg($"Net trace {direction} chars={wire.Length} b64={Enc(wire)}");
        }

        /// <summary>In a lobby with at least one other player.</summary>
        internal static bool Coop { get { if (TestCoop != null) return TestCoop(); TryAttach(); try { return _svc != null && _svc.IsInLobby && _svc.PlayerCount > 1; } catch { return false; } } }

        private static float _nextTry; private static bool _diag;
        /// <summary>The game builds its lobby service before the mod's Initialize hook exists, so find it on the Lobby singleton.</summary>
        private static void TryAttach()
        {
            if (_svc != null || UnityEngine.Time.realtimeSinceStartup < _nextTry) return;
            _nextTry = UnityEngine.Time.realtimeSinceStartup + 2f;
            try
            {
                var lobby = UnityEngine.Object.FindObjectOfType<Lobby>();
                var svc = lobby?._lobbyService?.TryCast<SteamLobbyService>();
                if (svc != null) Attach(svc);
                else if (!_diag) { _diag = true; Log.Msg($"Net: lobby={(lobby != null)} service={(lobby?._lobbyService == null ? "null" : lobby._lobbyService.TryCast<Il2CppSystem.Object>()?.GetIl2CppType().FullName)}"); }
            }
            catch (Exception e) { Log.Err("Net.TryAttach", e); _nextTry = UnityEngine.Time.realtimeSinceStartup + 30f; }
        }
        /// <summary>This game decides story outcomes: solo, or the lobby host.</summary>
        internal static bool IsHost
        {
            get
            {
                if (TestIsHost != null) return TestIsHost();
                // FishNet knows first: a joined guest is client-only from world load, before lobby data settles
                try { if (Il2CppFishNet.InstanceFinder.IsClientOnly) return false; } catch { }
                try { return !Coop || _svc.IsHost; } catch { return true; }
            }
        }
        internal static ulong Me => TestMe != null ? TestMe() : _me;

        // Native lobby id for unattended Steam join links; do not infer it from friend presence.
        internal static ulong LobbyId
        {
            get { TryAttach(); try { return _svc?._lobbySteamID.m_SteamID ?? 0; } catch { return 0; } }
        }

        /// <summary>Steam id of the current lobby's owner (the host), 0 if unknown. Uses the service's own lobby id:
        /// Lobby.LobbyID can still hold the guest's original solo lobby, which made every host message look foreign.</summary>
        internal static ulong HostId
        {
            get
            {
                if (TestHostId != null) return TestHostId();
                try { if (_svc == null) return 0; var id = _svc._lobbySteamID; return Il2CppSteamworks.SteamMatchmaking.GetLobbyOwner(id).m_SteamID; }
                catch { return 0; }
            }
        }

        internal static void On(string channel, Action<ulong, string> handler) => Handlers[channel] = handler;

        internal static void Send(string channel, string payload)
        {
            if (!Coop) return;
            try
            {
                payload ??= "";
                string tag = Tag;
                if (payload.Length >= 256)
                {
                    using var packed = new MemoryStream();
                    using (var zip = new DeflateStream(packed, CompressionLevel.Fastest, true))
                    { byte[] bytes=Encoding.UTF8.GetBytes(payload); zip.Write(bytes,0,bytes.Length); }
                    string compressed=Convert.ToBase64String(packed.ToArray());
                    if (compressed.Length < payload.Length) { tag=CompressedTag; payload=compressed; }
                }
                // Counters alone collide with the previous process's 60s dedup window
                // when a guest reconnects under the same Steam ID.
                string id = _session + "." + (++_nextId).ToString("x");
                ulong sender = Me;
                // Reserve the largest legal part header. The native receive limit applies to the
                // whole message, not just its payload. A byte bound also keeps Unicode below it.
                int budget = WireLimit - Encoding.UTF8.GetByteCount($"{tag}|{sender}|{channel}|{id}|255/256|");
                if (budget < 4) { Log.Warn("Net: channel header too large"); return; }
                var fragments = new List<string>();
                for (int start = 0; start < payload.Length;)
                {
                    int count = 0, bytes = 0;
                    while (start + count < payload.Length)
                    {
                        int at = start + count;
                        int width = char.IsHighSurrogate(payload[at]) && at + 1 < payload.Length && char.IsLowSurrogate(payload[at + 1]) ? 2 : 1;
                        int nextBytes = Encoding.UTF8.GetByteCount(payload.AsSpan(at, width));
                        if (bytes + nextBytes > budget) break;
                        bytes += nextBytes; count += width;
                    }
                    fragments.Add(payload.Substring(start, count)); start += count;
                }
                if (fragments.Count == 0) fragments.Add("");
                if (fragments.Count > 256) { Log.Warn("Net: payload too large"); return; }
                int parts = fragments.Count;
                var wires = new string[parts];
                for (int i = 0; i < parts; i++)
                {
                    string part = fragments[i];
                    wires[i] = $"{tag}|{sender}|{channel}|{id}|{i}/{parts}|{part}";
                }
                // Replace only unsent state refreshes. An in-flight message must finish
                // intact; transactions and phone events are never coalesced.
                if (channel == "story.snap" || channel == "story.actors")
                    Outbox.RemoveAll(m => m.Channel == channel && m.Next == 0);
                if (Outbox.Count >= 256) { Log.Warn("Net: outgoing-message limit reached"); return; }
                Outbox.Add(new Outgoing { Channel=channel, Wires=wires });
                Tick();
            }
            catch (Exception e) { Log.Err("Net.Send " + channel, e); }
        }

        internal static void Attach(SteamLobbyService svc)
        {
            if (svc == null || _svc == svc) return;
            if (_svc != null && _receiver != null) _svc.remove_OnLobbyMessage(_receiver);
            _svc = svc;
            try { _me = Il2CppSteamworks.SteamUser.GetSteamID().m_SteamID; } catch (Exception e) { Log.Err("Net.SteamID", e); }
            _receiver = new Action<string>(Receive);
            svc.add_OnLobbyMessage(_receiver);
            Log.Msg($"Net: attached to Steam lobby service (me={_me})");
        }

        private static void Receive(string msg)
        {
            try
            {
                if (msg == null || !(msg.StartsWith(Tag + "|") || msg.StartsWith(CompressedTag + "|"))) return;
                Trace("received", msg);
                var f = msg.Split('|', 6);
                ulong self = Me;
                if (f.Length < 6 || !ulong.TryParse(f[1], out var from) || from == self) return;
                var pn = f[4].Split('/');
                if (pn.Length != 2 || !int.TryParse(pn[0], out int part) || !int.TryParse(pn[1], out int parts) || parts < 1 || parts > 256 || part < 0 || part >= parts) { Log.Warn("Net: rejected invalid chunk header"); return; }
                string messageKey = f[1] + "/" + f[2] + "/" + f[3];
                float receivedAt = UnityEngine.Time.realtimeSinceStartup;
                var stale = new List<string>();
                foreach (var done in Completed) if (receivedAt - done.Value > 60f) stale.Add(done.Key);
                foreach (var done in stale) Completed.Remove(done);
                if (Completed.ContainsKey(messageKey)) return;
                string payload = f[5];
                if (parts > 1)
                {
                    float now = UnityEngine.Time.realtimeSinceStartup;
                    var expired = new List<string>();
                    foreach (var entry in Partial) if (now - entry.Value.at > 30f) expired.Add(entry.Key);
                    foreach (var old in expired) Partial.Remove(old);
                    string key = f[1] + "/" + f[2] + "/" + f[3];
                    if (!Partial.TryGetValue(key, out var pending))
                    {
                        if (Partial.Count >= 64) { Log.Warn("Net: incomplete-message limit reached"); return; }
                        Partial[key] = pending = (new string[parts], now);
                    }
                    if (pending.chunks.Length != parts) { Partial.Remove(key); Log.Warn("Net: inconsistent chunk count"); return; }
                    pending.chunks[part] = payload;
                    foreach (var b in pending.chunks) if (b == null) return;
                    Partial.Remove(key);
                    payload = string.Concat(pending.chunks);
                }
                if (f[0] == CompressedTag)
                {
                    // Bound expansion of untrusted lobby data before any channel handler.
                    using var packed = new MemoryStream(Convert.FromBase64String(payload));
                    using var zip = new DeflateStream(packed, CompressionMode.Decompress);
                    using var unpacked = new MemoryStream();
                    var buffer = new byte[4096]; int count;
                    while ((count=zip.Read(buffer,0,buffer.Length)) > 0)
                    {
                        if (unpacked.Length + count > 131072) { Log.Warn("Net: compressed payload exceeds limit"); return; }
                        unpacked.Write(buffer,0,count);
                    }
                    payload=Encoding.UTF8.GetString(unpacked.ToArray());
                }
                if (Completed.Count >= 1024) Completed.Clear();
                Completed[messageKey] = receivedAt;
                if (Handlers.TryGetValue(f[2], out var h)) h(from, payload);
                else Log.Msg($"Net: no handler for '{f[2]}'");
            }
            catch (Exception e) when (e is FormatException || e is InvalidDataException)
            { Log.Warn("Net: rejected malformed payload"); }
            catch (Exception e) { Log.Err("Net.Receive", e); }
        }

        internal static string Enc(string s) => Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? ""));
        internal static string Dec(string s) => Encoding.UTF8.GetString(Convert.FromBase64String(s ?? ""));
        internal static void DebugVerify()
        {
            int calls = 0; string got = null;
            On("audit.transport", (_, p) => { calls++; got = p; });
            string id = Guid.NewGuid().ToString("N");
            Receive($"HU1|99997|audit.transport|{id}|1/2|world");
            Receive($"HU1|99997|audit.transport|{id}|0/2|hello ");
            Receive($"HU1|99997|audit.transport|{id}|0/2|hello ");
            Receive($"HU1|99997|audit.transport|{id}|1/2|world");
            Receive("HU1|99997|audit.transport|bad|-1/999999|bad");
            Handlers.Remove("audit.transport");
            if (calls != 1 || got != "hello world") throw new InvalidOperationException("Transport assembly/dedup check failed");
            Log.Msg("Net: audit PASS out-of-order assembly, duplicate suppression, invalid header rejection");
        }
    }

    [HarmonyPatch(typeof(Il2CppSteamworks.SteamMatchmaking), nameof(Il2CppSteamworks.SteamMatchmaking.SendLobbyChatMsg))]
    internal static class NetSendResultPatch
    {
        private static void Postfix(bool __result) => Net.NativeSendResult(__result);
    }

    [HarmonyPatch(typeof(SteamLobbyService), nameof(SteamLobbyService.Initialize))]
    internal static class NetAttachPatch
    {
        private static void Postfix(SteamLobbyService __instance) { try { Net.Attach(__instance); } catch (Exception e) { Log.Err("NetAttachPatch", e); } }
    }
}
