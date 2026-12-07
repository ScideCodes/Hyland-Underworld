using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GameQuest = Il2CppScheduleOne.Quests.Quest;

namespace HylandUnderworld
{
    /// <summary>
    /// Stops duplicate story quests. S1API restores saved quests a moment after OnLoadComplete, so
    /// recovery must wait ("Ready"), adopt an existing quest instead of creating another, and after
    /// restore remove extras with our title.
    /// </summary>
    internal static class QuestGuard
    {
        private const float RestoreDelay = 3f;
        private static float _readyAt = float.MaxValue;
        private static bool _checked;

        internal static bool Ready => Time.realtimeSinceStartup >= _readyAt;

        internal static void Reset()
        {
            _readyAt = float.MaxValue;
            _checked = false;
            CreatedAt.Clear();
            Act1Quest.Current = null; Act1Quest.NeedSync = false;
            Act2Quest.Current = null; Act2Quest.NeedSync = false;
            Act3Quest.Current = null; Act3Quest.NeedSync = false;
            Act4Quest.Current = null; Act4Quest.NeedSync = false;
            Act5Quest.Current = null; Act5Quest.NeedSync = false;
            Act6Quest.Current = null; Act6Quest.NeedSync = false;
        }
        internal static void Arm() { _readyAt = Time.realtimeSinceStartup + RestoreDelay; _checked = false; }

        private static List<GameQuest> Matching(string title)
        {
            var res = new List<GameQuest>();
            try
            {
                var all = GameQuest.Quests;
                if (all == null) return res;
                for (int i = 0; i < all.Count; i++)
                {
                    var q = all[i];
                    if (q != null && q.title == title) res.Add(q);
                }
            }
            catch (Exception e) { Log.Err("QuestGuard.Matching", e); }
            return res;
        }

        internal static int Count(string title) => Matching(title).Count;

        /// <summary>Adopt an existing quest of this title (true if one exists), else false so the caller creates.</summary>
        private static readonly System.Collections.Generic.Dictionary<string, float> CreatedAt = new System.Collections.Generic.Dictionary<string, float>();

        internal static bool Adopt<T>(string title, Action<T> setCurrent) where T : S1API.Quests.Quest
        {
            // a quest created moments ago isn't visible yet (title/Current set a frame later); the same-hour
            // recovery check used to create a second copy in that window
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (CreatedAt.TryGetValue(title, out var t0) && now - t0 < 5f) return true;
            if (Count(title) == 0) { CreatedAt[title] = now; return false; }
            try
            {
                var q = S1API.Quests.QuestManager.GetQuestByName(title) as T;
                if (q != null) { setCurrent(q); Log.Msg($"QuestGuard: adopted existing '{title}'."); }
                else Log.Msg($"QuestGuard: '{title}' already exists (no wrapper yet), not creating another.");
            }
            catch (Exception e) { Log.Err("QuestGuard.Adopt", e); }
            return true;
        }

        /// <summary>Once per world load, after restore: keep one quest per title, end the rest.</summary>
        internal static void Poll()
        {
            if (!Core.WorldLoaded || !Ready) return;
            foreach (var title in new[] { "Fresh Blood", "The Rat", "Outsiders", "Task Force", "War", "Endgame" }.Concat(Jobs.AllTitles))
            {
                var list = Matching(title);
                if (!_checked || list.Count > 1) Log.Msg($"QuestGuard: {list.Count} quest(s) titled '{title}' ({(_checked ? "re-check" : "after restore")}).");
                if (list.Count > 1)
                {
                    // keep the quest our wrapper (Current) drives, else the first one
                    S1API.Quests.Quest cur = title == "Fresh Blood" ? Act1Quest.Current : title == "The Rat" ? (S1API.Quests.Quest)Act2Quest.Current : title == "Outsiders" ? (S1API.Quests.Quest)Act3Quest.Current : title == "Task Force" ? (S1API.Quests.Quest)Act4Quest.Current : title == "War" ? (S1API.Quests.Quest)Act5Quest.Current : title == "Endgame" ? Act6Quest.Current : Jobs.CurrentQuest(title);
                    var keep = GameOf(cur);
                    if (keep == null || !list.Contains(keep)) keep = list[0];
                    foreach (var q in list) if (q != keep) Remove(q, title);
                }
                if (list.Count > 1) Log.Msg($"QuestGuard: now {Count(title)} quest(s) titled '{title}'.");
            }
            _checked = true;
        }

        /// <summary>The game quest behind an S1API wrapper (found by type, member name differs between S1API versions).</summary>
        private static GameQuest GameOf(S1API.Quests.Quest w)
        {
            if (w == null) return null;
            try
            {
                const System.Reflection.BindingFlags f = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                for (var ty = w.GetType(); ty != null && ty != typeof(object); ty = ty.BaseType)
                {
                    foreach (var fi in ty.GetFields(f | System.Reflection.BindingFlags.DeclaredOnly))
                        if (typeof(GameQuest).IsAssignableFrom(fi.FieldType) && fi.GetValue(w) is Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase fieldValue) { var v = fieldValue.TryCast<GameQuest>(); if (v != null) return v; }
                    foreach (var pi in ty.GetProperties(f | System.Reflection.BindingFlags.DeclaredOnly))
                        if (pi.GetIndexParameters().Length == 0 && typeof(GameQuest).IsAssignableFrom(pi.PropertyType) && pi.GetValue(w) is Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase propertyValue) { var v = propertyValue.TryCast<GameQuest>(); if (v != null) return v; }
                }
            }
            catch (Exception e) { Log.Err("QuestGuard.GameOf", e); }
            return null;
        }

        private static void Remove(GameQuest q, string title)
        {
            try
            {
                try { q.End(); } catch { }
                try { if (q.hudUI != null) UnityEngine.Object.Destroy(q.hudUI.gameObject); } catch { }
                try { GameQuest.Quests.Remove(q); } catch { }
                try { GameQuest.ActiveQuests.Remove(q); } catch { }
                UnityEngine.Object.Destroy(q.gameObject);
                Log.Msg($"QuestGuard: removed duplicate '{title}'.");
            }
            catch (Exception e) { Log.Err("QuestGuard.Remove", e); }
        }
    }
}
