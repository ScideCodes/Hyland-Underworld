using System;
using HarmonyLib;
using Il2CppScheduleOne.NPCs;
using UnityEngine;

namespace HylandUnderworld
{
    [HarmonyPatch]
    internal static class NativeNpcParentLifetime
    {
        static System.Reflection.MethodBase TargetMethod() => AccessTools.Method("S1API.Entities.NPC:InstantiateTemplateInstance")
            ?? throw new MissingMethodException("S1API NPC template instantiation");

        static void Postfix(Type npcType, GameObject __result)
        {
            if (npcType.Assembly != typeof(Core).Assembly || __result == null) return;
            var parent = __result.transform.parent;
            if (parent == null || parent.GetComponent<NPCManager>() == null) return;
            // These are independent spawned roots; NPCManager is only an organizational parent.
            __result.transform.SetParent(null, true);
            if (__result.transform.parent != null) throw new InvalidOperationException("Custom NPC root remained parented: " + npcType.Name);
            Log.Msg("NPC root detached from manager before network spawn: " + npcType.Name);
        }
    }
}
