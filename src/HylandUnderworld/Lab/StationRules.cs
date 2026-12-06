using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.UI.Stations;

namespace HylandUnderworld
{
    /// <summary>
    /// The Lab machines are working chemistry-station clones. This gives each its own identity:
    /// a per-machine colour on the placed model, and a recipe list that only shows that machine's drug
    /// (vanilla chemistry stations hide the mod recipes).
    /// </summary>
    internal static class StationRules
    {
        private static Dictionary<string, (string drug, Color tint)> _map;
        private static Dictionary<string, (string drug, Color tint)> Map
            => _map ??= LabContent.MachineList().ToDictionary(m => m.id, m => (m.drug, m.tint));

        private static readonly HashSet<int> Tinted = new HashSet<int>();
        private static float _next;

        internal static void ResetRuntime() { Tinted.Clear(); Override.Clear(); _next = 0f; }

        private static readonly Dictionary<int, string> Override = new Dictionary<int, string>();
        internal static string IdOf(ChemistryStation s)
        {
            try { if (s != null && Override.TryGetValue(s.GetInstanceID(), out var o)) return o; return s?.ItemInstance?.ID; } catch { return null; }
        }

        /// <summary>Debug: treat the nearest placed chemistry station as mod machine <paramref name="id"/> ("vanilla" clears), re-tint, open its UI.</summary>
        internal static void Debug(string id)
        {
            var me = Il2CppScheduleOne.PlayerScripts.Player.Local.transform.position;
            ChemistryStation best = null; float bd = float.MaxValue;
            foreach (var st in UnityEngine.Object.FindObjectsOfType<ChemistryStation>())
            { float d = Vector3.Distance(me, st.transform.position); if (d < bd) { bd = d; best = st; } }
            if (best == null) { Log.Msg("Lab debug: no chemistry station in the world"); return; }
            if (id == "vanilla") Override.Remove(best.GetInstanceID()); else Override[best.GetInstanceID()] = id.StartsWith("hyland:") ? id : "hyland:" + id;
            Tinted.Remove(best.GetInstanceID()); _next = 0f; Poll();
            Log.Msg($"Lab debug: station {bd:F1} m away now '{IdOf(best)}'");
            var ui = Il2CppScheduleOne.DevUtilities.Singleton<ChemistryStationInterface>.Instance;
            if (ui != null) ui.Open(best); else Log.Msg("Lab debug: no ChemistryStationInterface");
        }

        /// <summary>Every few seconds: colour newly placed mod machines (the game spawns the donor prefab).</summary>
        internal static void Poll()
        {
            if (!Core.WorldLoaded || Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 3f;
            try
            {
                foreach (var st in UnityEngine.Object.FindObjectsOfType<ChemistryStation>())
                {
                    if (st == null || Tinted.Contains(st.GetInstanceID())) continue;
                    string id = IdOf(st); if (id == null) continue;
                    Tinted.Add(st.GetInstanceID());
                    if (!Map.TryGetValue(id, out var m)) continue;
                    int n = 0;
                    foreach (var r in st.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || r.GetIl2CppType().Name.Contains("Particle")) continue;
                        if (r.bounds.size.magnitude > 3.5f) { Log.Msg($"Lab: tint skips large renderer '{r.name}' ({r.bounds.size.magnitude:F1} m)"); continue; }
                        foreach (var mat in r.materials)
                        {
                            if (mat == null || mat.renderQueue >= 2450) continue; // skip transparent/glass
                            foreach (var prop in new[] { "_BaseColor", "_Tint", "_Color" })
                                if (LabArt.IsColorProperty(mat, prop)) { mat.SetColor(prop, Color.Lerp(mat.GetColor(prop), m.tint, 0.45f)); n++; break; }
                        }
                    }
                    Log.Msg($"Lab: tinted {id} ({n} materials)");
                }
            }
            catch (Exception e) { Log.Err("StationRules.Poll", e); }
        }

        /// <summary>Hide recipe entries that don't belong on this station.</summary>
        internal static void Filter(ChemistryStationInterface ui, ChemistryStation st)
        {
            try
            {
                if (ui == null) return;
                st ??= ui.ChemistryStation;
                string id = IdOf(st);
                bool mine = id != null && Map.TryGetValue(id, out _);
                string drug = mine ? Map[id].drug : null;
                var entries = ui.recipeEntries; if (entries == null) return;
                int shown = 0;
                for (int i = 0; i < entries.Count; i++)
                {
                    var e = entries[i]; if (e == null || e.Recipe == null) continue;
                    string rid = e.Recipe.RecipeID ?? "";
                    bool modRecipe = rid.StartsWith("hyland:");
                    bool show = mine ? rid == "hyland:" + drug && LabContent.IsUnlocked(drug) : !modRecipe;
                    if (e.gameObject.activeSelf != show) e.gameObject.SetActive(show);
                    if (show) shown++;
                }
                Log.Msg($"Lab: station {id ?? "?"} shows {shown} recipe(s)");
            }
            catch (Exception e) { Log.Err("StationRules.Filter", e); }
        }
    }

    [HarmonyPatch(typeof(ChemistryStationInterface), nameof(ChemistryStationInterface.Open))]
    internal static class ChemOpenPatch { private static void Postfix(ChemistryStationInterface __instance, ChemistryStation station) => StationRules.Filter(__instance, station); }

    [HarmonyPatch(typeof(ChemistryStationInterface), nameof(ChemistryStationInterface.SortRecipes))]
    internal static class ChemSortPatch { private static void Postfix(ChemistryStationInterface __instance) => StationRules.Filter(__instance, null); }
}
