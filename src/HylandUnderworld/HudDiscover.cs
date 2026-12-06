using System;
using System.IO;
using MelonLoader.Utils;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>Debug: dumps HUD / phone / notification hierarchies once per launch when UserData\HylandUnderworld\ui_dump.flag exists.</summary>
    internal static class HudDiscover
    {
        private static bool _done;
        private static float _at = -1f;
        internal static void Tick()
        {
            try
            {
                if (_done || !Core.WorldLoaded) return;
                if (!File.Exists(Path.Combine(MelonEnvironment.UserDataDirectory, "HylandUnderworld", "ui_dump.flag"))) { _done = true; return; }
                if (_at < 0) _at = Time.realtimeSinceStartup + 20f;
                if (Time.realtimeSinceStartup < _at) return;
                _done = true;
                UiDump.RunSub(Il2CppScheduleOne.UI.HUD.Instance.canvas.transform, 8, "hud_dump.txt");
                UiDump.RunSub(Il2CppScheduleOne.UI.Phone.AppsCanvas.Instance.transform, 13, "phone_dump.txt");
                UiDump.RunSub(Il2CppScheduleOne.UI.Phone.HomeScreen.Instance.transform, 9, "home_dump.txt");
                UiDump.RunSub(Il2CppScheduleOne.UI.NotificationsManager.Instance.NotificationPrefab.transform, 6, "notif_dump.txt");
            }
            catch (Exception e) { Log.Err("HudDiscover", e); }
        }
    }
}
