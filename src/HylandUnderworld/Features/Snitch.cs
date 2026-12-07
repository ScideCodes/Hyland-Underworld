using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.Economy;
using S1API.Console;
using S1API.Money;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 3: Customer snitch system (distinct from Act 2's Act2.RatId).
    /// Seeded unlocked customer starts leaking info when Case File climbs.
    /// Clues come through texts + Contacts notes; handle via Bribe ($600), Scare, or Cut Off.
    /// Ignored snitches feed Case File (+2/day) and can trigger a targeted raid. Synced in StoryState ("SNITCH_*").
    /// </summary>
    internal static class Snitch
    {
        internal static string SnitchId => StoryState.GetString("SNITCH_Id") ?? "";
        internal static bool Active => !string.IsNullOrEmpty(SnitchId) && !StoryState.GetFlag("SNITCH_Done");
        internal static string Disposition => StoryState.GetString("SNITCH_Res") ?? "active";

        private static string PickCandidate()
        {
            string rat = Act2.RatId ?? "";
            var pool = Customer.UnlockedCustomers.ToArray()
                .Select(c => c?.NPC?.ID)
                .Where(id => !string.IsNullOrEmpty(id) && id != rat)
                .ToArray();
            if (pool.Length == 0)
                pool = Customer.LockedCustomers.ToArray().Select(c => c?.NPC?.ID).Where(id => !string.IsNullOrEmpty(id) && id != rat).ToArray();
            return pool.Length > 0 ? Variants.Pick("SNITCH.who", pool) : null;
        }

        internal static void EnsureActive(bool force = false)
        {
            if (!Net.IsHost) return;
            if (!string.IsNullOrEmpty(SnitchId) && !StoryState.GetFlag("SNITCH_Done")) { HookDialogue(); return; }
            if (!force && StoryState.CaseFile < 30) return;
            string id = PickCandidate();
            if (string.IsNullOrEmpty(id)) return;
            StoryState.SetString("SNITCH_Id", id);
            StoryState.SetFlag("SNITCH_Done", false);
            StoryState.SetString("SNITCH_Res", "active");
            StoryState.SetInt("SNITCH_Clues", 0);
            HookDialogue();
            var npc = GameNpcs.Find(id);
            Log.Msg($"Snitch: seeded customer '{id}' ({GameNpcs.FullName(npc)})");
            SendClue();
        }

        internal static void SendClue()
        {
            if (!Net.IsHost || !Active) return;
            int n = StoryState.GetInt("SNITCH_Clues") + 1;
            StoryState.SetInt("SNITCH_Clues", n);
            var npc = GameNpcs.Find(SnitchId);
            string name = GameNpcs.FullName(npc);
            string clue = n switch
            {
                1 => "Weird question — who actually cooks our batches? Asking for a friend.",
                2 => "Forget I asked earlier. By the way, patrol cars have been checking this block.",
                _ => "They keep calling my phone. Stop coming around unless you want cops here."
            };
            FeatureUtil.CustomerText(SnitchId, name, clue);
            FeatureUtil.Notify("Suspicious Message", $"{name} is asking strange questions. Handle them in person.");
            Log.Msg($"Snitch: clue #{n} sent from {SnitchId} ({name})");
        }

        internal static void HookDialogue()
        {
            if (!Active) return;
            string id = SnitchId;
            GameChoice.Add(id, "Pay them to stay quiet ($600)", () => Active && SnitchId == id && StoryState.GetInt("SNITCH_Clues") >= 1, () => Handle("bribe"), guestLocalAction: true);
            GameChoice.Add(id, "Threaten the snitch", () => Active && SnitchId == id, () => Handle("scare"), guestLocalAction: true);
            GameChoice.Add(id, "Cut them off completely", () => Active && SnitchId == id, () => Handle("cutoff"), guestLocalAction: true);
        }

        internal static void Handle(string action)
        {
            if (action != "bribe" && action != "scare" && action != "cutoff") return;
            if (Net.Coop && !Net.IsHost) { FeatureSync.Send("snitch." + action + ":" + SnitchId); return; }
            if (!Net.IsHost || !Active) return;
            var npc = GameNpcs.Find(SnitchId);
            string name = GameNpcs.FullName(npc);
            switch (action)
            {
                case "bribe":
                    if (StoryState.GetInt("SNITCH_Clues") < 1) return;
                    if (FeatureTransactions.Balance < 600f) { FeatureUtil.Notify("Not Enough Cash", "Need $600 to buy silence."); return; }
                    FeatureTransactions.ChangeCash(-600);
                    StoryState.SetFlag("SNITCH_Done", true);
                    StoryState.SetString("SNITCH_Res", "bribed");
                    CaseFileSystem.Add(-3, "snitch bribed " + name);
                    FeatureUtil.CustomerText(SnitchId, name, "Cash received. I don't know anything, we never met.");
                    break;
                case "scare":
                    StoryState.SetFlag("SNITCH_Done", true);
                    StoryState.SetString("SNITCH_Res", "scared");
                    FeatureUtil.CustomerText(SnitchId, name, "Whoa, relax! I deleted every message. Just leave me out of it.");
                    break;
                case "cutoff":
                    StoryState.SetFlag("SNITCH_Done", true);
                    StoryState.SetString("SNITCH_Res", "cutoff");
                    try { var c = Customer.UnlockedCustomers.ToArray().FirstOrDefault(x => x?.NPC?.ID == SnitchId); if (c != null) FeatureContacts.Lock(c); } catch { }
                    FeatureUtil.CustomerText(SnitchId, name, "Fine, lose my number. Hope nobody comes knocking.");
                    break;
            }
            GameChoice.Remove(SnitchId);
            FeatureUtil.Notify("Snitch Handled", $"{name}: {action}.");
            Log.Msg($"Snitch: resolved {SnitchId} ({name}) via {action}");
        }

        internal static void OnDay()
        {
            if (!Net.IsHost) return;
            if (!Active && !StoryState.GetFlag("SNITCH_Done") && StoryState.CaseFile >= 30 && Roll.Win(Variants.Rng("SNITCH.day." + TimeSeed()), 0.35))
                EnsureActive(false);
            if (!Active) return;
            CaseFileSystem.Add(2, "unhandled snitch " + SnitchId);
            SendClue();
            int clues = StoryState.GetInt("SNITCH_Clues");
            if (clues >= 3 && StoryState.Act >= 2 && StoryState.GetInt("RAID_Due") == 0)
            {
                Raids.Schedule(2, true, false);
                Log.Msg("Snitch: ignored 3+ clues -> triggered targeted police raid!");
            }
        }

        private static int TimeSeed() => StoryState.GetInt("SE_Clock");

        internal static void Command(List<string> args)
        {
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "status";
            switch (a)
            {
                case "spawn": StoryState.SetFlag("SNITCH_Done", false); StoryState.SetString("SNITCH_Id", ""); EnsureActive(true); break;
                case "clue": SendClue(); break;
                case "bribe": case "scare": case "cutoff": Handle(a); break;
                case "escalate":
                    if (Active) { CaseFileSystem.Add(4, "snitch leak"); Raids.Schedule(2, true, true); }
                    break;
                case "clear":
                    if (!string.IsNullOrEmpty(SnitchId)) GameChoice.Remove(SnitchId);
                    StoryState.SetString("SNITCH_Id", ""); StoryState.SetFlag("SNITCH_Done", false); StoryState.SetString("SNITCH_Res", "none");
                    break;
            }
            Log.Msg($"Snitch: active={Active} id='{SnitchId}' clues={StoryState.GetInt("SNITCH_Clues")} res={Disposition} ratGuard='{Act2.RatId}'");
        }
    }

    public sealed class HuSnitchCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_snitch";
        public override string CommandDescription => "Customer snitch: hu_snitch [status|spawn|clue|bribe|scare|cutoff|escalate|clear]";
        public override string ExampleUsage => "hu_snitch spawn";
        public override void ExecuteCommand(List<string> args)
        {
            try { Snitch.Command(args); }
            catch (Exception e) { Log.Err("hu_snitch", e); }
        }
    }
}
