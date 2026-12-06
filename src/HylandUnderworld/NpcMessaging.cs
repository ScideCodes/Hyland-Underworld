using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using S1API.Entities;
using S1API.Messaging;

namespace HylandUnderworld
{
    // The installed S1API fork allocates network-spawn wrappers without running their
    // constructors. Its managed Responses list is therefore null on the guest. Repair
    // our wrappers before CreateInternal restores replies or SendTextMessage uses them.
    [HarmonyPatch(typeof(NPC), "CreateInternal")]
    internal static class NpcMessaging
    {
        private static readonly FieldInfo ResponsesField = typeof(NPC).GetField("Responses", BindingFlags.Instance | BindingFlags.NonPublic);

        internal static void Ensure(NPC npc)
        {
            if (npc is not VinceNpc && npc is not HuActor) return;
            if (ResponsesField == null) throw new MissingFieldException(typeof(NPC).FullName, "Responses");
            if (ResponsesField.GetValue(npc) != null) return;
            ResponsesField.SetValue(npc, new List<Response>());
            Log.Msg("Coop: initialized managed phone replies for " + npc.GetType().Name);
        }

        private static void Prefix(NPC __instance) => Ensure(__instance);
    }
}
