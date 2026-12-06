using System;
using System.Collections.Generic;
using S1API.Console;

namespace HylandUnderworld
{
    /// <summary>hu_uidump dialogue|quests|notif: writes the UI tree to UserData/HylandUnderworld/<what>_dump.txt.</summary>
    public sealed class HuUiDumpCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_uidump";
        public override string CommandDescription => "Dump a UI tree: dialogue | quests";
        public override string ExampleUsage => "hu_uidump dialogue";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                string what = args.Count > 0 ? args[0] : "dialogue";
                UnityEngine.Transform t = null;
                if (what == "dialogue") { var dc = UnityEngine.Object.FindObjectOfType<Il2CppScheduleOne.UI.DialogueCanvas>(); t = dc != null ? dc.canvas.transform : null; }
                else if (what == "quests") t = Il2CppScheduleOne.UI.HUD.Instance?.canvas.transform.Find("Quests");
                else if (what == "notif") t = Il2CppScheduleOne.UI.NotificationsManager.Instance?.EntryContainer?.parent;
                else if (what == "phone") t = Il2CppScheduleOne.UI.Phone.Phone.Instance?.transform;
                if (t == null) { Log.Msg("hu_uidump: not found " + what); return; }
                UiDump.RunSub(t, 8, what + "_dump.txt");
            }
            catch (Exception e) { Log.Err("hu_uidump", e); }
        }
    }

    /// <summary>hu_shot name: saves the game's own frame to UserData/HylandUnderworld/shots/name.png (testing without desktop screenshots).</summary>
    public sealed class HuShotCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_shot";
        public override string CommandDescription => "Save a game screenshot to UserData/HylandUnderworld/shots/<name>.png";
        public override string ExampleUsage => "hu_shot hud";
        public override void ExecuteCommand(List<string> args)
        {
            try
            {
                string dir = System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "HylandUnderworld", "shots");
                System.IO.Directory.CreateDirectory(dir);
                string path = System.IO.Path.Combine(dir, (args.Count > 0 ? args[0] : "shot") + ".png");
                UnityEngine.ScreenCapture.CaptureScreenshot(path);
                if (args.Contains("overlay")) OverlayShot(path.Replace(".png", "_overlay.png"));
                Log.Msg("shot -> " + path);
            }
            catch (Exception e) { Log.Err("hu_shot", e); }
        }

        /// <summary>The phone draws on the "Overlay" layer with its own camera, which CaptureScreenshot misses: render every enabled camera into one texture, lowest depth first.</summary>
        private static void OverlayShot(string path)
        {
            var rt = new UnityEngine.RenderTexture(UnityEngine.Screen.width, UnityEngine.Screen.height, 24);
            var list = new System.Collections.Generic.List<UnityEngine.Camera>();
            // include disabled cameras on active objects that draw the Overlay layer (the phone/viewmodel camera)
            int overlay = UnityEngine.LayerMask.NameToLayer("Overlay");
            foreach (var c in UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.Camera>())
                if (c != null && c.gameObject.activeInHierarchy && c.targetTexture == null && (c.enabled || (overlay >= 0 && (c.cullingMask & (1 << overlay)) != 0))) list.Add(c);
            list.Sort((a, b) => a.depth.CompareTo(b.depth));
            bool first = true;
            foreach (var c in list)
            {
                var prev = c.targetTexture; var flags = c.clearFlags;
                if (!first) c.clearFlags = UnityEngine.CameraClearFlags.Depth;
                c.targetTexture = rt; c.Render(); c.targetTexture = prev; c.clearFlags = flags; first = false;
                Log.Msg($"overlay shot: cam {c.name} enabled={c.enabled} depth {c.depth} mask {c.cullingMask}");
            }
            var was = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = rt;
            var tex = new UnityEngine.Texture2D(rt.width, rt.height, UnityEngine.TextureFormat.RGB24, false);
            tex.ReadPixels(new UnityEngine.Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
            UnityEngine.RenderTexture.active = was; rt.Release();
            System.IO.File.WriteAllBytes(path, UnityEngine.ImageConversion.EncodeToPNG(tex));
            Log.Msg("overlay shot -> " + path);
        }
    }
}
