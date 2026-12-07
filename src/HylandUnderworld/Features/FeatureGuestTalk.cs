using System;
using System.Collections.Generic;
using System.Linq;

namespace HylandUnderworld
{
    /// <summary>Rebuild local feature choices from authoritative snapshots, without moving actors or spending resources.</summary>
    internal static class FeatureGuestTalk
    {
        private static string _signature;
        internal static void ResetRuntime() => _signature = null;

        internal static bool RivalAvailable(string role)
        {
            for (int i=0;i<3;i++)
                if (role == "rival_"+i)
                    return StoryState.GetFlag($"RIV_{i}_Spawned") && Actors.IsActive(role) &&
                        StoryState.GetInt($"RIV_{i}_DownUntil") <= StoryState.GetInt("SE_Clock");
            return false;
        }

        internal static void Tick()
        {
            if (Net.IsHost || !StorySync.HaveSnap || Talk.AnyInProgress) return;
            string signature = Snitch.SnitchId+":"+Snitch.Active+":"+StoryState.GetInt("SNITCH_Clues")+"|"+
                string.Join("|",Enumerable.Range(0,3).Select(i=>RivalAvailable("rival_"+i)+":"+StoryState.GetString($"V_RIV.{i}.name")));
            if (signature == _signature) return;
            _signature = signature;
            Snitch.HookDialogue();
            for (int i=0;i<3;i++)
            {
                string role="rival_"+i;
                if (!RivalAvailable(role))
                {
                    if (Talk.OptionsOf(role).Count>0) Talk.Idle(role,"We're done here.");
                    continue;
                }
                string crew=StoryState.GetString($"V_RIV.{i}.name") ?? "The rival crew";
                // Choice order matches the host's authoritative SpawnPhysical menu.
                Talk.Set(role,crew+" runs this block. You're overcharging.",new List<Talk.Opt>
                {
                    new() { Text="Back off our turf (Scare)", Reply="Alright... keep the block, we're moving." },
                    new() { Text="Drop the prices now (Fight)", Reply="Bad move." },
                    new() { Text="I'll call the cops on your stash", Reply="You rat..." }
                });
            }
        }
    }
}
