using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace HylandUnderworld
{
    /// <summary>Plain serializable payload (Newtonsoft via S1API).</summary>
    public class StateData
    {
        public int Act;                 // 0 = story not started, 1 = Act 1 running, 2 = Act 1 done / Act 2 next
        public int CaseFile;            // 0-100
        public Dictionary<string, bool> Flags = new Dictionary<string, bool>();
        public Dictionary<string, int> Ints = new Dictionary<string, int>();
        public Dictionary<string, string> Strings = new Dictionary<string, string>(); // absent/null in old saves
    }

    /// <summary>
    /// Per-save story data. S1API discovers Saveable subclasses and calls LoadInternal/SaveInternal
    /// on the [SaveableField] fields. Static facade keeps working (in-memory) if S1API never created it.
    /// </summary>
    public class StoryState : Saveable
    {
        [SaveableField("HylandUnderworld_State")]
        private StateData _data = new StateData();

        private static StoryState _instance;
        private static StateData _fallback = new StateData();

        public StoryState() { _instance = this; }
        protected override void OnCreated() { base.OnCreated(); _instance = this; }

        private static StateData D => _instance?._data ?? _fallback;

        // Called on pre-load so switching saves never leaks the previous save's values.
        internal static void ResetRuntime()
        {
            _fallback = new StateData();
            if (_instance != null) _instance._data = new StateData();
            StorySync.Dirty = true;
        }

        /// <summary>Co-op guest: replace the whole state with the host's snapshot (never saved by the guest's own logic).</summary>
        internal static StateData Data => D;
        internal static void Replace(StateData d)
        {
            if (_instance != null) _instance._data = d; else _fallback = d;
        }

        public static int Act { get => D.Act; set { if (!Net.IsHost) return; D.Act = value; StorySync.Dirty = true; } }
        public static int CaseFile { get => D.CaseFile; set { if (!Net.IsHost) return; D.CaseFile = Math.Max(0, Math.Min(100, value)); StorySync.Dirty = true; } }

        public static bool GetFlag(string key) => D.Flags.TryGetValue(key, out var v) && v;
        public static void SetFlag(string key, bool value) { if (!Net.IsHost) return; D.Flags[key] = value; StorySync.Dirty = true; }
        public static int GetInt(string key, int def = 0) => D.Ints.TryGetValue(key, out var v) ? v : def;
        public static void SetInt(string key, int value) { if (!Net.IsHost) return; D.Ints[key] = value; StorySync.Dirty = true; }

        public static string GetString(string key, string def = null) => D.Strings != null && D.Strings.TryGetValue(key, out var v) ? v : def;
        public static void SetString(string key, string value) { if (!Net.IsHost) return; if (D.Strings == null) D.Strings = new Dictionary<string, string>(); D.Strings[key] = value; StorySync.Dirty = true; }

        public static IEnumerable<KeyValuePair<string, string>> AllStrings() => D.Strings ?? new Dictionary<string, string>();

        /// <summary>Drops every string/int whose key starts with the prefix (new run clears the previous run's picks).</summary>
        public static void RemovePrefix(string prefix)
        {
            if (!Net.IsHost) return;
            StorySync.Dirty = true;
            if (D.Strings != null) foreach (var k in D.Strings.Keys.Where(k => k.StartsWith(prefix)).ToList()) D.Strings.Remove(k);
            foreach (var k in D.Ints.Keys.Where(k => k.StartsWith(prefix)).ToList()) D.Ints.Remove(k);
            foreach (var k in D.Flags.Keys.Where(k => k.StartsWith(prefix)).ToList()) D.Flags.Remove(k);
        }

        public static bool WorkingWithVince { get => GetFlag("WorkingWithVince"); set => SetFlag("WorkingWithVince", value); }
        public static bool Act1Started { get => GetFlag("Act1Started"); set => SetFlag("Act1Started", value); }
        public static bool Act1Done { get => GetFlag("Act1Done"); set => SetFlag("Act1Done", value); }

        public static string Describe()
        {
            var flags = D.Flags.Count == 0 ? "-" : string.Join(", ", D.Flags.Select(kv => $"{kv.Key}={kv.Value}"));
            var ints = D.Ints.Count == 0 ? "-" : string.Join(", ", D.Ints.Select(kv => $"{kv.Key}={kv.Value}"));
            var strs = D.Strings == null || D.Strings.Count == 0 ? "-" : string.Join(", ", D.Strings.Select(kv => $"{kv.Key}={kv.Value}"));
            return $"Act={Act} CaseFile={CaseFile} PersistentInstance={(_instance != null)} Flags[{flags}] Ints[{ints}] Strings[{strs}]";
        }
    }
}

