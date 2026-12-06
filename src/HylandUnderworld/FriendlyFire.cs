using System;
using HarmonyLib;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>
    /// Story actors swinging melee in a crowd hit their own side; the game then made the victim retaliate,
    /// so allies (Act 3 guards, Act 5 war pairs) ended up fighting each other.
    /// Drop every hit between two story actors except crew vs Benzies, the one fight the story wants.
    /// </summary>
    [HarmonyPatch(typeof(Il2CppScheduleOne.NPCs.NPC), nameof(Il2CppScheduleOne.NPCs.NPC.RpcLogic___ReceiveImpact_427288424))]
    internal static class FriendlyFire
    {
        private static float _lastLog; private static bool _seen;

        private static bool Prefix(Il2CppScheduleOne.NPCs.NPC __instance, Il2CppScheduleOne.Combat.Impact impact)
        {
            try
            {
                if (!_seen) { _seen = true; Log.Msg("Friendly-fire guard live (first NPC impact)"); }
                if (impact == null || impact.ImpactSource == null) return true;
                string victim = RoleOf(__instance.gameObject), attacker = RoleOf(impact.ImpactSource.gameObject);
                if (victim == null || attacker == null || victim == attacker) return true;
                if (Side(victim) != Side(attacker) && IsWar(Side(victim)) && IsWar(Side(attacker))) return true;
                if (Time.realtimeSinceStartup - _lastLog > 5f) { _lastLog = Time.realtimeSinceStartup; Log.Msg($"Friendly fire blocked: {attacker} hit {victim}"); }
                return false;
            }
            catch (Exception) { return true; }
        }

        private static string Side(string role) => role.StartsWith("crew") ? "crew" : role.StartsWith("ben") ? "ben" : role;
        private static bool IsWar(string side) => side == "crew" || side == "ben";

        private static string RoleOf(GameObject go)
        {
            if (go == null) return null;
            var t = go.transform;
            foreach (var role in Actors.Roles)
            {
                var n = Actors.Get(role);
                if (n == null) continue;
                var root = n.gameObject;
                if (root != null && (root == go || t.IsChildOf(root.transform))) return role;
            }
            return null;
        }
    }
}
