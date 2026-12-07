using HarmonyLib;
using Il2CppScheduleOne.Weather;

namespace HylandUnderworld
{
    [HarmonyPatch(typeof(EnvironmentManager.__c__DisplayClass91_0), nameof(EnvironmentManager.__c__DisplayClass91_0.Method_Internal_Void_Int32_PDM_0))]
    internal static class NativeWeatherLifetime
    {
        static bool Prefix(EnvironmentManager.__c__DisplayClass91_0 __instance)
        {
            var manager = __instance.__4__this;
            if (manager == null) return false;
            var volumes = manager._activeWeatherVolumes;
            if (volumes == null || volumes.Count == 0) return false;
            // SyncList references may arrive before their networked weather volumes spawn.
            for (int i = 0; i < volumes.Count; i++) if (volumes[i] == null) return false;
            return true;
        }
    }
}
