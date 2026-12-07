using System;
using MelonLoader;
using S1API.GameTime;
using S1API.Lifecycle;
using S1API.Money;
using HylandUnderworld;

[assembly: MelonInfo(typeof(Core), "Hyland Underworld", "0.2.0", "Scide")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace HylandUnderworld
{
    public class Core : MelonMod
    {
        internal static bool WorldLoaded;
        private static float _nextPoll;

        public override void OnInitializeMelon()
        {
            LoggerInstance.Msg("Hyland Underworld 0.2.0 loaded"); LabContent.Init(); Consumables.Init(); BurnerPhone.Init(); LabMixes.Init(); LabDemand.Init(); CustomerFavs.Init();
            StorySync.Init(); CashSync.Init(); JobsRaidsSync.Init(); FeatureSync.Init(); PlugNpcs.Init(); PoliceFix.Init(); Overdose.Init();
            try
            {
                GameLifecycle.OnPreLoad += OnPreLoad;
                GameLifecycle.OnLoadComplete += OnLoadComplete;
                GameLifecycle.OnPreSceneChange += OnPreSceneChange;
            }
            catch (Exception e) { Log.Err("init hooks", e); }
        }

        private static void OnPreLoad()
        {
            try { bool resetSync = Net.ResetForLoad(WorldLoaded); WorldLoaded = false; _nextPoll = 0f; EndingCard.Close(); HudWidgets.ResetRuntime(); HudFold.ResetRuntime(); QuestHud.ResetRuntime(); PauseStyle.ResetRuntime(); DialogueStyle.ResetRuntime(); PhoneStyle.ResetRuntime(); HudTips.ResetRuntime(); CashSync.ResetRuntime(); FeatureTransactions.ResetRuntime(); FeatureContacts.ResetRuntime(); CrewHiring.ResetRuntime(); JobsRaidsSync.Reset(); Ambush.Cancel(); Roll.Forced = null; CaseFileSystem.ClearHooks(); DealHook.Clear(); DrugConsume.Cancel(); Consumables.CancelSequence(); DrugBody.Stop(); DrugNeeds.Stop(); QuestGuard.Reset(); StoryState.ResetRuntime(); Actors.ResetRuntime(); Jobs.ResetRuntime(); StationRules.ResetRuntime(); PlugNpcs.ResetRuntime(); Raids.ResetRuntime(); MapPins.ResetRuntime(); Rivals.ResetRuntime(); Checkpoints.ResetRuntime(); Overdose.ResetRuntime(); Stashes.ResetRuntime(); Paranoia.ResetRuntime(); Raves.ResetRuntime(); DrugFx.Stop(); if (resetSync) StorySync.Reset(); PoliceFix.ResetRuntime(); VinceRoutine.ResetRuntime(); }
            catch (Exception e) { Log.Err("OnPreLoad", e); }
        }

        private static void OnPreSceneChange()
        {
            try { bool resetSync = Net.ResetForLoad(WorldLoaded); WorldLoaded = false; _nextPoll = 0f; EndingCard.Close(); HudWidgets.ResetRuntime(); HudFold.ResetRuntime(); QuestHud.ResetRuntime(); PauseStyle.ResetRuntime(); DialogueStyle.ResetRuntime(); PhoneStyle.ResetRuntime(); HudTips.ResetRuntime(); CashSync.ResetRuntime(); FeatureTransactions.ResetRuntime(); FeatureContacts.ResetRuntime(); CrewHiring.ResetRuntime(); JobsRaidsSync.Reset(); Ambush.Cancel(); Roll.Forced = null; CaseFileSystem.ClearHooks(); DealHook.Clear(); DrugConsume.Cancel(); Consumables.CancelSequence(); DrugBody.Stop(); DrugNeeds.Stop(); Overdose.ResetRuntime(); DrugFx.Stop(); Actors.ResetRuntime(); QuestGuard.Reset(); StationRules.ResetRuntime(); Stashes.ResetRuntime(); Checkpoints.ResetRuntime(); Rivals.ResetRuntime(); Jobs.ResetRuntime(); Raids.ResetRuntime(); PlugNpcs.ResetRuntime(); VinceRoutine.ResetRuntime(); if (resetSync) StorySync.Reset(); PoliceFix.ResetRuntime(); MapPins.ResetRuntime(); Paranoia.ResetRuntime(); Raves.ResetRuntime(); CaseFileSystem.ClearHooks(); DealHook.Clear(); }
            catch (Exception e) { Log.Err("OnPreSceneChange", e); }
        }

        private static void OnLoadComplete()
        {
            try
            {
                WorldLoaded = true;
                StorySync.OnWorldLoaded();
                QuestGuard.Arm(); Actors.OnWorldLoaded();
                Run.Ensure(); Cut.Resync(); // Run.Ensure is a no-op on a co-op guest
                // -= then += so repeated loads never double-subscribe.
                TimeManager.OnHourPass -= OnHour; TimeManager.OnHourPass += OnHour;
                TimeManager.OnDayPass -= OnDay; TimeManager.OnDayPass += OnDay;
                Money.OnBalanceChanged -= OnBalance; Money.OnBalanceChanged += OnBalance;
                CaseFileSystem.HookAllNpcs(); DealHook.HookAll();
                if (Net.IsHost) Act1.OnWorldLoaded(); // may start Act 1: host only
                Act3.OnWorldLoaded();
                Log.Msg($"World loaded. {StoryState.Describe()}");
                try { LabArt.OnWorldLoaded(); } catch (Exception e) { Log.Err("LabArt.OnWorldLoaded", e); }
                try { LabMixes.OnWorldLoaded(); } catch (Exception e) { Log.Err("LabMixes.OnWorldLoaded", e); }
                try { LabDemand.OnWorldLoaded(); } catch (Exception e) { Log.Err("LabDemand.OnWorldLoaded", e); }
                Autotest.OnWorldLoaded();
            }
            catch (Exception e) { Log.Err("OnLoadComplete", e); }
        }

        internal static int HourCalls;
        internal static void FireHour() => OnHour();

        private static void OnHour()
        {
            HourCalls++;
            try { if (!WorldLoaded) return; CaseFileSystem.HookAllNpcs(); DealHook.HookAll();
                // story progression is host-only; a co-op guest only mirrors the quests (ClientTick) from the synced state
                if (Net.IsHost) { Act1.OnHour(); Act2.OnHour(); Act3.OnHour(); Act4.OnHour(); Act5.OnHour(); Act6.OnHour(); SideEvents.OnHour(); Rivals.OnHour(); Raves.OnHour(); CrewHiring.OnHour(); VinceRoutine.OnHour(); }
                Jobs.OnHour(); if (Net.IsHost) PlugNpcs.OnHour(); Raids.OnHour(); }
            catch (Exception e) { Log.Err("OnHour", e); }
        }

        internal static void OnDay()
        {
            try { if (!WorldLoaded || !Net.IsHost) return; PoliceFix.RelocateDownOfficers("day-pass"); CaseFileSystem.OnDay(); Cut.OnDay(); Act1.OnDay(); Act2.OnDay(); Act3.OnDay(); Act4.OnDay(); Act5.OnDay(); WorldEvents.OnDay(); Snitch.OnDay(); CrewHiring.OnDay(); }
            catch (Exception e) { Log.Err("OnDay", e); }
        }

        internal static void PollBalance() => OnBalance();

        private static void OnBalance()
        {
            try { if (!WorldLoaded || !Net.IsHost) return; Cut.OnBalanceChanged(); Act1.OnBalanceChanged(); Act3.OnBalanceChanged(); }
            catch (Exception e) { Log.Err("OnBalance", e); }
        }

        public override void OnSceneWasInitialized(int buildIndex, string sceneName)
        {
            try
            {
                if (sceneName == "Menu" && WorldLoaded) OnPreSceneChange();
                Autotest.OnSceneInitialized(sceneName); MainMenu.OnSceneInitialized(sceneName);
            }
            catch (Exception e) { Log.Err("OnSceneWasInitialized", e); }
        }

        public override void OnUpdate()
        {
            DrugBody.BeforeAnimation();
            DrugNeeds.BeforeCamera();
            try { Autotest.MenuTick(); MainMenu.Tick(); LoadingStyle.Tick(); } catch (Exception e) { Log.Err("Autotest menu", e); }
            Net.Tick();
            if (!WorldLoaded) return;
            try { PauseStyle.Tick(); HudDiscover.Tick(); PhoneStyle.Tick(); HudWidgets.Tick(); HudTips.Tick(); QuestHud.Tick(); HudFold.Tick(); DrugConsume.Tick(); Consumables.Tick(); BurnerPhone.Tick(); DrugFx.Tick(); DrugNeeds.Tick(); Overdose.Tick(); Paranoia.Tick(); Raves.Tick(); DialogueStyle.Tick(); EndingCard.Tick(); Autotest.Tick(); StorySync.Tick(); FeatureTransactions.Tick(); Discoveries.Tick(); } catch (Exception e) { Log.Err("Autotest", e); }
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (now < _nextPoll) return;
            _nextPoll = now + 1f;
            try { QuestGuard.Poll(); Contact.PollPoints(); CashSync.Poll(); Actors.Poll(); BoardCache.Poll(); CaseFileSystem.PollWanted(); MapPins.Poll(); Checkpoints.Poll(); Stashes.Poll(); PoliceFix.Poll(); if (!Net.IsHost) { Act1.ClientTick(); Act2.ClientTick(); Act3.ClientTick(); Act4.ClientTick(); Act5.ClientTick(); Act6.ClientTick(); }
            Act1.Poll(); Act2.Poll(); Act3.Poll(); Act4.Poll(); Act5.Poll(); Act6.Poll(); Jobs.Poll(); CrewHiring.LookoutPoll(); FeatureContacts.Poll(); StationRules.Poll(); PlugNpcs.Poll(); PlugNpcs.LatePoll(); }
            catch (Exception e) { Log.Err("OnUpdate", e); }
        }

        public override void OnLateUpdate() { DrugBody.LateTick(); DrugNeeds.LateTick(); LabArt.LateHeldPose(); PhoneStyle.LateTick(); HudWidgets.LateTick(); }
    }

    internal static class Log
    {
        public static void Msg(string m) => MelonLogger.Msg("[HU] " + m);
        public static void Warn(string m) => MelonLogger.Warning("[HU] " + m);
        public static void Err(string where, Exception e) => MelonLogger.Error($"[HU] {where}: {e}");
    }
}








