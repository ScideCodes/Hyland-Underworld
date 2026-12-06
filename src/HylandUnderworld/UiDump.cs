using System;
using System.IO;
using System.Linq;
using System.Text;
using Il2CppTMPro;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>Debug: dumps a UI hierarchy (components, rects, colours, fonts) to UserData\HylandUnderworld\menu_dump.txt.</summary>
    internal static class UiDump
    {
        internal static void Run(string rootName)
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var f in Resources.FindObjectsOfTypeAll<TMP_FontAsset>()) sb.AppendLine("FONT " + f.name);
                foreach (var f in Resources.FindObjectsOfTypeAll<Font>()) sb.AppendLine("UNITYFONT " + f.name);
                foreach (var l in Resources.FindObjectsOfTypeAll<Light>()) sb.AppendLine($"LIGHT {l.name} type={l.type} int={l.intensity} col={l.color} active={l.gameObject.activeInHierarchy} pos={l.transform.position}");
                sb.AppendLine($"AMBIENT mode={RenderSettings.ambientMode} col={RenderSettings.ambientLight} sky={RenderSettings.ambientSkyColor}");
                foreach (var c in Resources.FindObjectsOfTypeAll<Canvas>()) if (c.isRootCanvas) sb.AppendLine($"CANVAS {c.name} mode={c.renderMode} order={c.sortingOrder} cam={(c.worldCamera != null ? c.worldCamera.name : "-")} scale={c.scaleFactor}");
                foreach (var s in Resources.FindObjectsOfTypeAll<CanvasScaler>()) sb.AppendLine($"SCALER {s.name} mode={s.uiScaleMode} ref={s.referenceResolution} match={s.matchWidthOrHeight}");
                foreach (var root in UnityEngine.Object.FindObjectsOfType<Transform>().Where(t => t.parent == null && (t.name == rootName || t.name.StartsWith("@")))) Walk(root, 0, 7, sb);
                File.WriteAllText(Path.Combine(MelonEnvironment.UserDataDirectory, "HylandUnderworld", "menu_dump.txt"), sb.ToString());
                Log.Msg("UI dump written");
            }
            catch (Exception e) { Log.Err("UiDump", e); }
        }

        internal static void RunSub(Transform t, int depth, string file)
        {
            try
            {
                var sb = new StringBuilder();
                Walk(t, 0, depth, sb);
                File.WriteAllText(Path.Combine(MelonEnvironment.UserDataDirectory, "HylandUnderworld", file), sb.ToString());
                Log.Msg("UI sub-dump written: " + file);
            }
            catch (Exception e) { Log.Err("UiDump.RunSub", e); }
        }

        private static void Walk(Transform t, int d, int max, StringBuilder sb)
        {
            var comps = string.Join(",", t.GetComponents<Component>().Select(c => c == null ? "null" : c.GetIl2CppType().Name));
            var rt = t.GetComponent<RectTransform>();
            string r = rt == null ? "" : $" a={rt.anchorMin}/{rt.anchorMax} piv={rt.pivot} pos={rt.anchoredPosition} size={rt.sizeDelta} rect={rt.rect.width:0}x{rt.rect.height:0}";
            string x = "";
            var img = t.GetComponent<Image>(); if (img != null) x += $" IMG col={img.color} spr={(img.sprite != null ? img.sprite.name : "-")} en={img.enabled}";
            var tmp = t.GetComponent<TMP_Text>(); if (tmp != null) x += $" TMP '{(tmp.text ?? "").Replace("\n", " ")}' font={tmp.font?.name} sz={tmp.fontSize} col={tmp.color} en={tmp.enabled}";
            var b = t.GetComponent<Button>(); if (b != null) x += $" BTN trans={b.transition} colors={b.colors.normalColor}/{b.colors.highlightedColor}";
            sb.AppendLine($"{new string(' ', d * 2)}{t.name} [{(t.gameObject.activeSelf ? "on" : "off")}] ({comps}){r}{x}");
            if (d >= max) return;
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), d + 1, max, sb);
        }
    }
}
