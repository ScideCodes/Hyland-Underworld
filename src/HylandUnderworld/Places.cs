using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Console;
using S1API.Entities;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>World spots used for in-person meetings. Coordinates were read in game with hu_pos (see HANDOFF.md).</summary>
    internal static class Places
    {
        internal class Spot { public string Id, Name; public Vector3 Pos; public Spot(string id, string name, float x, float y, float z) { Id = id; Name = name; Pos = new Vector3(x, y, z); } }

        // Coordinates read in game with hu_pos all (parking lot centres from the map data, ground level, on the NavMesh).
        // kind: meet = Vince's meeting spots, stash = crew hideouts (Act 3), war = street fights (Act 5), lead = task force detective (Act 4).
        internal sealed class KSpot : Spot { public string Kind; public KSpot(string kind, string id, string name, float x, float y, float z) : base(id, name, x, y, z) { Kind = kind; } }

        internal static readonly List<Spot> All = new List<Spot>
        {
            new KSpot("meet", "m_point", "the Meeting Point lot", -47.51f, 0.10f, 72.21f),
            new KSpot("meet", "m_plaza", "the Corporate Plaza lot", 61.75f, 0.10f, 79.00f),
            new KSpot("meet", "m_deal", "the Dealership lot", 42.50f, 0.00f, -12.50f),
            new KSpot("meet", "m_med", "the Medical Center lot", 119.75f, 0.05f, 60.20f),
            new KSpot("meet", "m_pizza", "the Pizzeria lot", -28.00f, -3.95f, 135.95f),
            new KSpot("stash", "s_chem", "the old chemical plant", -106.00f, -3.95f, 97.00f),
            new KSpot("stash", "s_billy", "the lot behind Billy's", -57.96f, -2.59f, -76.48f),
            new KSpot("stash", "s_constr", "the construction site", -43.53f, 0.00f, 102.98f),
            new KSpot("war", "w_west", "the west parking lot", -140.20f, -3.95f, 54.20f),
            new KSpot("war", "w_fast", "the fast food lot", -43.65f, 0.00f, 65.20f),
            new KSpot("war", "w_plaza", "the Corporate Plaza", 61.75f, 0.10f, 79.00f),
            new KSpot("lead", "l_police", "the police station lot", 15.85f, 1.92f, 27.76f),
            new KSpot("lead", "l_deal", "the Dealership lot", 42.50f, 0.00f, -12.50f),
            new KSpot("lead", "l_fast", "the fast food lot", -43.65f, 0.00f, 65.20f),
        };

        /// <summary>Seed-picked spot of a kind for a story key (stored in the save, avoids the last runs' picks).</summary>
        internal static Spot Pick(string kind, string key, Func<Spot, bool> avoid = null)
        {
            // Proximity only chooses a NEW meeting. Reloading beside an existing meeting must not move it.
            var stored=Find(Variants.Stored("P."+key));
            if (stored is KSpot saved && saved.Kind == kind) return saved;
            var spots = All.OfType<KSpot>().Where(s => s.Kind == kind).ToList();
            if (avoid != null && spots.Any(s => !avoid(s))) spots = spots.Where(s => !avoid(s)).ToList();
            return Find(Variants.Pick("P." + key, spots.Select(s => s.Id).ToArray()));
        }
        internal static Spot Find(string id) => All.FirstOrDefault(s => s.Id == id);

        // Solo keeps its original local-player path; co-op accepts any connected player.
        internal static IEnumerable<Il2CppScheduleOne.PlayerScripts.Player> Players()
        {
            if (!Net.Coop)
            {
                var local = Il2CppScheduleOne.PlayerScripts.Player.Local;
                if (local != null) yield return local;
                yield break;
            }
            var players = Il2CppScheduleOne.PlayerScripts.Player.PlayerList;
            if (players == null) yield break;
            foreach (var player in players)
                if (player != null) yield return player;
        }

        internal static bool AnyPlayerNear(Vector3 position, float distance)
        {
            if (!Net.Coop) return Vector3.Distance(PlayerPos(), position) < distance;
            foreach (var player in Players())
                if (Vector3.Distance(player.transform.position, position) < distance) return true;
            return false;
        }

        internal static Vector3 PlayerPos() { try { return Player.Local.Position; } catch { return Vector3.zero; } }

        internal static void Teleport(Vector3 p)
        {
            try { Player.Local.Position = p; Log.Msg($"teleported player to {p}"); } catch (Exception e) { Log.Err("teleport", e); }
        }

        internal static void DumpPositions()
        {
            Log.Msg("POS player " + PlayerPos());
            try
            {
                foreach (var n in GameNpcs.Registry()) Log.Msg($"POS npc {n.ID} '{GameNpcs.FullName(n)}' {n.transform.position}");
            }
            catch (Exception e) { Log.Err("DumpPositions npcs", e); }
            try
            {
                foreach (var p in UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.Map.ParkingLot>())
                    Log.Msg($"POS lot '{p.name}' {p.transform.position}");
            }
            catch (Exception e) { Log.Err("DumpPositions lots", e); }
        }
    }

    public sealed class HuPosCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_pos";
        public override string CommandDescription => "Log player position; 'all' also dumps NPC and parking lot positions.";
        public override string ExampleUsage => "hu_pos all";
        public override void ExecuteCommand(List<string> args)
        {
            try { if (args != null && args.Count > 0 && args[0] == "all") Places.DumpPositions(); else Log.Msg("POS player " + Places.PlayerPos()); }
            catch (Exception e) { Log.Err("hu_pos", e); }
        }
    }

    public sealed class HuTpCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_tp";
        public override string CommandDescription => "Teleport the player: hu_tp <spotId> | hu_tp x y z | hu_tp npc <npcId> | hu_tp vince";
        public override string ExampleUsage => "hu_tp vince";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                if (args == null || args.Count == 0) { Log.Msg("spots: " + string.Join(", ", Places.All.Select(s => s.Id + "=" + s.Name))); return; }
                if (args.Count >= 3 && float.TryParse(args[0], out var x) && float.TryParse(args[1], out var y) && float.TryParse(args[2], out var z)) { Places.Teleport(new Vector3(x, y, z)); return; }
                if (args[0] == "npc" && args.Count > 1) { var n = GameNpcs.Find(args[1]); if (n != null) Places.Teleport(n.transform.position + new Vector3(1.5f, 0.5f, 0)); else Log.Msg("npc not found"); return; }
                if (args[0] == "suspect" && args.Count > 1 && int.TryParse(args[1], out var si)) { var ids = (StoryState.GetString("A2_Order") ?? "").Split(','); var sn = si >= 1 && si <= ids.Length ? GameNpcs.Find(ids[si - 1]) : null; if (sn != null) Places.Teleport(sn.transform.position + new Vector3(1.5f, 0.5f, 0)); else Log.Msg("suspect not found"); return; }
                if (args[0] == "rat") { var rn = GameNpcs.Find(Act2.RatId); if (rn != null) Places.Teleport(rn.transform.position + new Vector3(1.5f, 0.5f, 0)); return; }
                if (args[0] == "role" && args.Count > 1) { var rb = Actors.Get(args[1]); if (rb != null) Places.Teleport(rb.Position + new Vector3(2f, 0.5f, 0)); return; }
                if (args[0] == "vince") { var v = Actors.Vince; if (v != null) Places.Teleport(v.Position + new Vector3(1.5f, 0.5f, 0)); else Log.Msg("Vince has no body"); return; }
                var s = Places.Find(args[0]); if (s != null) Places.Teleport(s.Pos); else Log.Msg("unknown spot");
            }
            catch (Exception e) { Log.Err("hu_tp", e); }
        }
    }
}



namespace HylandUnderworld
{
    public sealed class HuTalkCommand : S1API.Console.BaseConsoleCommand
    {
        public override string CommandWord => "hu_talk";
        public override string CommandDescription => "Drive in-person dialogue. hu_talk <role> [open|<n>|do <n>] | hu_talk rat <choice text> | hu_talk game <npcId> <choice text> | hu_talk suspect <1-3>";
        public override string ExampleUsage => "hu_talk vince 0";
        public override void ExecuteCommand(System.Collections.Generic.List<string> args)
        {
            try
            {
                if (args == null || args.Count == 0) { Log.Msg("roles: " + string.Join(",", Actors.Roles)); return; }
                string a0 = args[0];
                if (a0 == "game" && args.Count >= 3) { GameChoice.Drive(args[1], string.Join(" ", System.Linq.Enumerable.Skip(args, 2))); return; }
                if (a0 == "rat") { GameChoice.Drive(Act2.RatId, string.Join(" ", System.Linq.Enumerable.Skip(args, 1))); return; }
                if (a0 == "suspect")
                {
                    int i = args.Count > 1 && int.TryParse(args[1], out var k) ? k - 1 : 0;
                    var ids = (StoryState.GetString("A2_Order") ?? "").Split(',');
                    if (i >= 0 && i < ids.Length) GameChoice.Drive(ids[i], args.Count > 2 && args[2] == "open" ? "open" : "Ask about the cops");
                    return;
                }
                string role = a0 == "boss" ? "crew1" : a0;
                if (args.Count == 1 || args[1] == "open") { Talk.Drive(role, -1); return; }
                if (args[1] == "do" && args.Count > 2 && int.TryParse(args[2], out var d)) { Talk.Choose(role, d); return; }
                if (int.TryParse(args[1], out var idx)) Talk.Drive(role, idx);
            }
            catch (System.Exception e) { Log.Err("hu_talk", e); }
        }
    }

    public sealed class HuActorsCommand : S1API.Console.BaseConsoleCommand
    {
        public override string CommandWord => "hu_actors";
        public override string CommandDescription => "Log where the physical story NPCs are and the pending in-person offer.";
        public override string ExampleUsage => "hu_actors";
        public override void ExecuteCommand(System.Collections.Generic.List<string> args)
        {
            try
            {
                foreach (var r in Actors.Roles)
                {
                    var n = Actors.Get(r);
                    if (n == null) { Log.Msg($"ACTOR {r}: no body"); continue; }
                    Log.Msg($"ACTOR {r} '{n.FullName}' active={Actors.IsActive(r)} pos={Actors.Fmt(n.Position)} down={Actors.IsDown(r)} hp={n.CurrentHealth}");
                }
                Log.Msg($"PENDING who='{Contact.PendWho}' key='{StoryState.GetString("Pend_Key")}' opts='{(StoryState.GetString("Pend_Opts") ?? "").Replace('\u001e', '|').Replace('\u001f', '=')}' vinceSpot='{StoryState.GetString("VinceSpot")}'");
                foreach (var r in new[] { "vince", "crew1", "det" }) Log.Msg($"TALK {r}: container={Talk.ContainerOf(r)} options={Talk.OptionsOf(r).Count}");
                Log.Msg($"player {Actors.Fmt(Places.PlayerPos())}");
            }
            catch (System.Exception e) { Log.Err("hu_actors", e); }
        }
    }
}

namespace HylandUnderworld
{
    public sealed class HuDownCommand : S1API.Console.BaseConsoleCommand
    {
        public override string CommandWord => "hu_down";
        public override string CommandDescription => "Knock out the given story NPC roles (test helper).";
        public override string ExampleUsage => "hu_down crew1 crew2";
        public override void ExecuteCommand(System.Collections.Generic.List<string> args)
        {
            try { foreach (var r in args ?? new System.Collections.Generic.List<string>()) { var n = Actors.Get(r); if (n != null) { n.KnockOut(); Log.Msg($"hu_down {r}: down={Actors.IsDown(r)}"); } } }
            catch (System.Exception e) { Log.Err("hu_down", e); }
        }
    }
}
