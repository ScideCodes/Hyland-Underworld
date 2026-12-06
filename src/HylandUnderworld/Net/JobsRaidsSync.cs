using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using S1API.Messaging;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>Job dialogue/quest presentation and validated guest choices. StorySync owns J_* state and ordinary texts.</summary>
    internal static class JobsRaidsSync
    {
        private static string _serverView, _serverStep, _serverToken;
        private static string _pendingView, _appliedView, _clientToken, _clientStep, _clientContainer;
        private static string _raidBody, _raidKey, _pendingTip, _shownTip;
        private static float _nextSend;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static void Init()
        {
            Net.On("jobs.view", (from, p) => { if (FromHost(from)) _pendingView = p; });
            Net.On("jobs.finished", (from, p) => { if (FromHost(from)) Jobs.CompleteClientQuest(Net.Dec(p)); });
            Net.On("jobs.choose", ChooseJob);
            Net.On("raids.tip", (from, p) => { if (FromHost(from)) _pendingTip = p; });
            Net.On("raids.answer", ChooseRaid);
        }

        private static bool _hostWarned;
        internal static bool FromHost(ulong from)
        {
            if (!Net.Coop || Net.IsHost) return false;
            ulong host = Net.HostId;
            if (host == from) return true;
            if (host == 0) { if (!_hostWarned) { _hostWarned = true; Log.Warn("Net: lobby owner unknown, waiting before accepting host messages"); } return false; }
            if (!_hostWarned) { _hostWarned = true; Log.Warn($"Net: ignored host message from {from}, lobby owner is {host}"); }
            return false;
        }

        internal static void Reset()
        {
            _serverView = _serverStep = _serverToken = null;
            _pendingView = _appliedView = _clientToken = _clientStep = _clientContainer = null;
            _raidBody = _raidKey = _pendingTip = _shownTip = null; _nextSend = 0;
            _hostWarned = false;
        }

        internal static void JobTalk(string head, List<Talk.Opt> options)
        {
            if (!Net.IsHost) return;
            _serverStep = Jobs.NetStep; _serverToken = Guid.NewGuid().ToString("N");
            _serverView = Net.Enc(_serverStep) + "|" + _serverToken + "|" + Net.Enc(head) + "|" +
                string.Join(";", options.Select(o => Net.Enc(o.Text) + "," + (o.Reply == null ? "~" : Net.Enc(o.Reply))));
            Net.Send("jobs.view", _serverView);
        }

        internal static void JobFinished(string id)
        {
            if (Net.IsHost) Net.Send("jobs.finished", Net.Enc(id));
        }

        private static string RaidKey => StoryState.GetInt("RAID_Due").ToString(Inv) + "|" + Net.Enc(StoryState.GetString("RAID_Prop"));
        internal static void RaidTip(string body)
        {
            if (!Net.IsHost) return;
            _raidKey = RaidKey; _raidBody = body;
            Net.Send("raids.tip", _raidKey + "|" + Net.Enc(body));
        }

        internal static void AnswerRaid(bool move)
        {
            if (Net.Coop && !Net.IsHost) Net.Send("raids.answer", RaidKey + "|" + (move ? "1" : "0"));
        }

        private static void ChooseRaid(ulong from, string payload)
        {
            if (!Net.Coop || !Net.IsHost || !Core.WorldLoaded) return;
            var f = payload.Split('|');
            if (f.Length != 3 || (f[2] != "0" && f[2] != "1") || f[0] + "|" + f[1] != RaidKey) return;
            // Answer itself rejects already answered / expired raids before touching money.
            Raids.Answer(f[2] == "1");
        }

        private static void ChooseJob(ulong from, string payload)
        {
            if (!Net.Coop || !Net.IsHost || !Core.WorldLoaded || !Jobs.Busy) return;
            var f = payload.Split('|');
            if (f.Length != 2 || f[0] != _serverToken || _serverStep != Jobs.NetStep || !int.TryParse(f[1], out int idx)) return;
            if (idx < 0 || idx >= Talk.OptionsOf("contact").Count) return;
            Talk.Choose("contact", idx); // host executes its own captured action, never client-supplied code
        }

        internal static bool RouteChoice(string role, int idx)
        {
            if (!Net.Coop || Net.IsHost || role != "contact" || !Jobs.Busy) return false;
            if (_clientStep == Jobs.NetStep && _clientToken != null)
                Net.Send("jobs.choose", _clientToken + "|" + idx.ToString(Inv));
            return true; // swallow an unready/stale job choice as well
        }

        // Called by Jobs.Poll on both peers. Periodic views also serve joining clients.
        internal static void Tick()
        {
            if (!Net.Coop || !Core.WorldLoaded) return;
            if (Net.IsHost)
            {
                if (Time.realtimeSinceStartup < _nextSend) return;
                _nextSend = Time.realtimeSinceStartup + 3f;
                if (Jobs.Busy && _serverStep == Jobs.NetStep && _serverView != null) Net.Send("jobs.view", _serverView);
                if (StoryState.GetInt("RAID_Due") > 0 && StoryState.GetFlag("RAID_Tip") && !StoryState.GetFlag("RAID_Ans"))
                {
                    if (_raidKey != RaidKey || _raidBody == null) { _raidKey = RaidKey; _raidBody = Lines.Pick("RAID.tip", StoryState.GetString("RAID_Prop")); }
                    Net.Send("raids.tip", _raidKey + "|" + Net.Enc(_raidBody));
                }
                return;
            }
            if (!StorySync.HaveSnap || !Actors.Ready) return;
            if (_pendingView != null)
            {
                var f = _pendingView.Split('|');
                if (f.Length == 4 && Jobs.Busy && Net.Dec(f[0]) == Jobs.NetStep &&
                    (_appliedView != _pendingView || _clientContainer != Talk.ContainerOf("contact")))
                {
                    var options = new List<Talk.Opt>();
                    foreach (var item in f[3].Split(';'))
                    {
                        if (item.Length == 0) continue;
                        var opt = item.Split(','); if (opt.Length != 2) continue;
                        options.Add(new Talk.Opt { Text = Net.Dec(opt[0]), Reply = opt[1] == "~" ? null : Net.Dec(opt[1]), Do = () => { } });
                    }
                    if (Talk.Set("contact", Net.Dec(f[2]), options))
                    { _appliedView = _pendingView; _clientStep = Net.Dec(f[0]); _clientToken = f[1]; _clientContainer = Talk.ContainerOf("contact"); }
                }
            }
            if (_pendingTip != null && _pendingTip != _shownTip && StoryState.GetInt("RAID_Due") > 0 && !StoryState.GetFlag("RAID_Ans"))
            {
                var f = _pendingTip.Split('|');
                if (f.Length == 3 && f[0] + "|" + f[1] == RaidKey && Contact.Get() != null)
                {
                    string key = RaidKey;
                    var responses = new[] { "Move the stash", "Let them come" }.Select((label, index) =>
                    {
                        bool move = index == 0;
                        return new Response { Label = label, Text = label + ".", OnTriggered = () =>
                        { if (RaidKey == key) AnswerRaid(move); } };
                    }).ToArray();
                    Contact.TextLocal(Net.Dec(f[2]), responses); _shownTip = _pendingTip;
                }
            }
        }
    }

    // Talk's generic story transport has no job step in its signature. Route job choices with their own offer token.
    [HarmonyPatch(typeof(Talk), nameof(Talk.Choose))]
    internal static class JobsGuestChoicePatch
    {
        private static bool Prefix(string role, int idx) => !JobsRaidsSync.RouteChoice(role, idx);
    }
}
