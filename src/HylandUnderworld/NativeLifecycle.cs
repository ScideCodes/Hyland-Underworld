extern alias GameReaders;
using System;
using System.Collections;
using System.Linq;
using HarmonyLib;
using Il2CppFishNet.Connection;
using Il2CppFishNet.Serializing;
using ConversationReaders = GameReaders::Il2CppFishNet.Serializing.Generated.GeneratedReaders___Internal;
using Il2CppFishNet.Transporting;
using Il2CppScheduleOne.AvatarFramework;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Messaging;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.Persistence.Datas;
using UnityEngine;

namespace HylandUnderworld
{
    // S1API creates custom conversations before Player.OnStartClient repeats native initialization.
    [HarmonyPatch(typeof(NPC), nameof(NPC.CreateAndAssignDefaultMessageConversation))]
    internal static class NativeConversationLifetime
    {
        static bool Prefix(NPC __instance)
        {
            if (__instance == null || __instance.ID?.StartsWith("hu_", StringComparison.Ordinal) != true) return true;
            var conversation = __instance.MSGConversation;
            var registry = NetworkSingleton<MessagingManager>.Instance?._senderIdConversationMap;
            if (registry == null) return true;
            // Native replication can queue conversation data before NetworkObject IDs exist.
            string id = "hu_conversation_" + __instance.ID;
            if (conversation != null && conversation._sender?._npcId == __instance.ID)
            {
                if (conversation.ConversationId != id)
                {
                    MSGConversation previous = null;
                    if (registry.TryGetValue(conversation.ConversationId, out previous) && previous == conversation) registry.Remove(conversation.ConversationId);
                    conversation.ConversationId = id;
                }
                registry[id] = conversation;
                return false;
            }
            MSGConversation registered = null;
            if (registry.TryGetValue(id, out registered) && registered != null)
            {
                if (registered._sender?._npcId != __instance.ID) throw new InvalidOperationException("Conversation identity collision: " + id);
                conversation = registered;
            }
            else if (__instance.NPCData != null) conversation = new MSGConversation(new MessageContactInfo(__instance.NPCData), id);
            else return true;
            __instance.AssignConversationMessage(conversation);
            return false;
        }
    }

    [HarmonyPatch]
    internal static class NativeConversationRebind
    {
        static System.Reflection.MethodBase TargetMethod() => AccessTools.Method(
            "S1API.Internal.Entities.NPCConversationLifecycle:RebindAfterSpawn")
            ?? throw new MissingMethodException("S1API NPC conversation lifecycle");

        static bool Prefix(NPC npc) => npc?.ID?.StartsWith("hu_", StringComparison.Ordinal) != true;
    }

    [HarmonyPatch(typeof(Il2CppScheduleOne.PlayerScripts.Player), nameof(Il2CppScheduleOne.PlayerScripts.Player.RpcLogic___SetPlayerData_Client_4023372914))]
    internal static class NativePlayerPhoneLifetime
    {
        static void Prefix(Il2CppScheduleOne.PlayerScripts.Player __instance)
        {
            if (__instance == null || !__instance.IsLocalPlayer) return;
            var registry = NetworkSingleton<MessagingManager>.Instance?._senderIdConversationMap;
            if (registry == null) return;
            // Saved phone read-state arrives before S1API spawns the custom NPC bodies.
            foreach (var npc in Resources.FindObjectsOfTypeAll<NPC>())
            {
                if (npc == null || !npc.HasNPCData || npc.NPCData == null || npc.ID?.StartsWith("hu_", StringComparison.Ordinal) != true) continue;
                string id = "hu_conversation_" + npc.ID;
                if (registry.ContainsKey(id)) continue;
                var conversation = new MSGConversation(new MessageContactInfo(npc.NPCData), id);
                registry[id] = conversation;
                Log.Msg("Conversation: prepared " + npc.ID + " before native player phone load");
            }
        }
    }

    // IL2CPP inlined RpcLogic___ReceiveMSGConversationData_2662241369 into its FishNet RpcReader,
    // so patching only RpcLogic allowed early guest replication packets to miss custom contacts.
    [HarmonyPatch(typeof(MessagingManager))]
    internal static class NativeConversationDataLifetime
    {
        internal static bool ShouldDefer(string id, bool hasEntry)
            => id?.StartsWith("hu_conversation_", StringComparison.Ordinal) == true && !hasEntry;

        static bool TryDefer(MessagingManager manager, NetworkConnection conn, string id, MSGConversationData data)
        {
            var registry = manager?._senderIdConversationMap;
            if (manager == null || !ShouldDefer(id, registry != null && registry.ContainsKey(id))) return true;
            Log.Msg("Conversation: deferred data for " + id);
            MelonLoader.MelonCoroutines.Start(WaitForContact(manager, conn, id, data));
            return false;
        }

        [HarmonyPatch(nameof(MessagingManager.RpcLogic___ReceiveMSGConversationData_2662241369))]
        [HarmonyPrefix]
        static bool DeferRpcLogicPrefix(MessagingManager __instance, NetworkConnection conn, string id, MSGConversationData data)
            => TryDefer(__instance, conn, id, data);

        [HarmonyPatch(nameof(MessagingManager.RpcReader___Target_ReceiveMSGConversationData_2662241369))]
        [HarmonyPrefix]
        static bool DeferRpcReaderPrefix(MessagingManager __instance, PooledReader PooledReader0, Channel channel)
        {
            if (__instance == null || PooledReader0 == null || !__instance.IsClientInitialized) return true;
            int startPos = PooledReader0.Position;
            string id = PooledReader0.ReadString();
            var registry = __instance._senderIdConversationMap;
            if (!ShouldDefer(id, registry != null && registry.ContainsKey(id)))
            {
                PooledReader0.Position = startPos;
                return true;
            }
            var data = ConversationReaders
                .Read___ScheduleOne_Persistence_Datas_MSGConversationDataFishNet_Serializing_Generateds(PooledReader0);
            Log.Msg("Conversation: deferred data for " + id);
            MelonLoader.MelonCoroutines.Start(WaitForContact(__instance, null, id, data));
            return false;
        }

        static IEnumerator WaitForContact(MessagingManager manager,
            NetworkConnection connection, string id, MSGConversationData data)
        {
            bool stopOnDisconnect = manager != null && manager.IsClientInitialized;
            float deadline = Time.realtimeSinceStartup + 20f;
            while (manager != null && (!stopOnDisconnect || manager.IsClientInitialized) &&
                manager._senderIdConversationMap?.ContainsKey(id) != true)
            {
                if (Time.realtimeSinceStartup >= deadline) throw new InvalidOperationException("Custom conversation never registered: " + id);
                yield return null;
            }
            if (manager != null && (!stopOnDisconnect || manager.IsClientInitialized) &&
                manager._senderIdConversationMap?.ContainsKey(id) == true)
            {
                manager.RpcLogic___ReceiveMSGConversationData_2662241369(connection, id, data);
                Log.Msg("Conversation: applied deferred data for " + id);
            }
        }
    }

    [HarmonyPatch(typeof(Il2CppScheduleOne.NPCs.Schedules.NPCAction), nameof(Il2CppScheduleOne.NPCs.Schedules.NPCAction.End))]
    internal static class NativeNpcActionLifetime
    {
        static bool Prefix(Il2CppScheduleOne.NPCs.Schedules.NPCAction __instance)
        {
            if (__instance != null) return true;
            // ATM purchase coroutines can finish after their scene-owned action is destroyed.
            Log.Msg("NPC schedule: discarded completion of destroyed action");
            return false;
        }
    }

    [HarmonyPatch(typeof(RagdollTemplate), nameof(RagdollTemplate.CreateRagdoll))]
    internal static class NativeRagdollLifetime
    {
        static void Prefix(RagdollTemplate __instance, Transform rootBone)
        {
            var npc = rootBone.GetComponentInParent<NPC>();
            var avatar = rootBone.GetComponentInParent<Il2CppScheduleOne.AvatarFramework.Avatar>();
            if (npc?.ID?.StartsWith("hu_", StringComparison.Ordinal) != true || avatar == null || avatar.ActiveRagdoll != null) return;
            var boneNames = __instance.GetComponentsInChildren<Rigidbody>(true).Select(b => b.name).ToHashSet();
            var bodies = rootBone.GetComponentsInChildren<Rigidbody>(true).Where(b => boneNames.Contains(b.name)).ToArray();
            if (bodies.Length == 0) return;
            // DisableRagdoll defers destruction; another impact can rebuild in the same frame.
            foreach (var body in bodies)
            {
                foreach (var joint in body.GetComponents<CharacterJoint>()) UnityEngine.Object.DestroyImmediate(joint);
                foreach (var force in body.GetComponents<ConstantForce>()) UnityEngine.Object.DestroyImmediate(force);
                UnityEngine.Object.DestroyImmediate(body);
            }
            Log.Msg("Ragdoll: retired pending components before rebuilding " + npc.ID);
        }
    }

    [HarmonyPatch(typeof(Il2CppScheduleOne.UI.LoadingScreen), nameof(Il2CppScheduleOne.UI.LoadingScreen.Close))]
    internal static class NativeLoadingScreenLifetime
    {
        [HarmonyPriority(Priority.First)]
        static bool Prefix(Il2CppScheduleOne.UI.LoadingScreen __instance) => __instance.IsOpen;
    }

    [HarmonyPatch(typeof(Il2CppScheduleOne.State.MonoStateMachine), nameof(Il2CppScheduleOne.State.MonoStateMachine.Remove))]
    internal static class NativeLoadingStateLifetime
    {
        static bool Prefix(Il2CppScheduleOne.State.MonoStateMachine __instance, Il2CppScheduleOne.State.IState state)
        {
            if (state?.Pointer != Il2CppScheduleOne.UI.LoadingScreen.Instance?.State?.Pointer) return true;
            // A new scene may already have removed the loading input state while icons finish.
            return __instance.Stack.Contains(state);
        }
    }
}
