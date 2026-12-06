using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppTMPro;
using S1API.Console;
using S1API.PhoneApp;
using UnityEngine;
using UnityEngine.UI;
using Il2CppScheduleOne.UI.Phone;

namespace HylandUnderworld
{
    /// <summary>Codex of the mod's features. Found flags live in StoryState as DISC_&lt;key&gt; (saved + co-op synced, host writes); endings also in PlayerPrefs.</summary>
    internal static class Discoveries
    {
        internal sealed class Entry { public string Key, Section, Name, Desc, Hint, Icon; }

        internal static readonly string[] Sections = { "Drugs", "Recovery & Supplies", "Ingredients", "Lab machines", "Plugs", "Story characters", "Jobs", "Side events", "Raids", "Endings" };
        internal static readonly List<Entry> All = new List<Entry>();
        private static readonly HashSet<string> Local = new HashSet<string>();      // guest-only finds (never written to the synced state)
        private static readonly Queue<(string name, string icon)> Toasts = new Queue<(string, string)>();
        private static readonly Dictionary<string, string> Held = new Dictionary<string, string>(); // full item id -> key
        private const string Prefs = "HU_Endings";
        private static bool _built, _baseline;
        private static float _next, _toastAt, _openAt = -1f;

        private static void E(string sec, string key, string name, string desc, string hint, string icon = null) => All.Add(new Entry { Key = key, Section = sec, Name = name, Desc = desc, Hint = hint, Icon = icon });

        private static void Build()
        {
            if (_built) return;
            _built = true;
            foreach (var d in LabContent.DrugList()) { E("Drugs", "drug_" + d.id, d.name, LabContent.DescOf(d.id), "A product you have not made or held yet.", d.id); Held[LabContent.FullId(d.id)] = "drug_" + d.id; }
            foreach (var c in Consumables.List()) { E("Recovery & Supplies", "sup_" + c.id, c.name, c.desc, "Sold at Gas-Mart or by plugs to keep you alive on a binge.", c.id); Held[Consumables.Ns + ":" + c.id] = "sup_" + c.id; }
            foreach (var g in LabContent.IngredientList()) { E("Ingredients", "ing_" + g.id, g.name, LabContent.DescOf(g.id), "Something a chemist would keep on a shelf.", g.id); Held[LabContent.FullId(g.id)] = "ing_" + g.id; }
            foreach (var m in LabContent.MachineNames()) { E("Lab machines", "mach_" + m.id, m.name, LabContent.DescOf(m.id), "Heavy equipment for a bigger operation.", m.id); Held[LabContent.FullId(m.id)] = "mach_" + m.id; }
            E("Plugs", "plug_dutch", "Dutch", "Night-shift plug. Sells product by the lot, after dark.", "Someone who only does business when the sun is down.");
            E("Plugs", "plug_mouse", "Mouse", "Sends the menu by text at noon and leaves a drop for you.", "A contact you never meet at a table.");
            E("Plugs", "plug_sable", "Sable", "Daytime chemist. Sells formulas and ingredients.", "Someone who knows how the recipes work.");
            E("Story characters", "chr_vince", "Vince Marlow", "The cop who recruited you, or the one you turned down.", "The man who made the first call.");
            E("Story characters", "chr_rat", "The rat", "Someone in your crew was talking to the law.", "Someone in your circle is not who they seem.");
            E("Story characters", "chr_boss", "The crew boss", "The man you answer to once the racket grows.", "Someone above you wants a cut.");
            E("Story characters", "chr_det", "The task force detective", "Your Case File has a reader, and he has a badge.", "Someone is reading your file.");
            E("Story characters", "chr_ben", "The Benzies", "The rival outfit in the war for Hyland Point.", "A rival crew is moving on your turf.");
            foreach (var (id, n, d) in new[] { ("chemist", "Chemist in trouble", "A cook needs help before the wrong people find him."), ("reporter", "The reporter", "A journalist with a story about you."), ("heist", "The heist", "A score that only works if everything goes right."), ("copycat", "Copycat dealer", "Someone is selling under your name."), ("debt", "Debt collection", "Someone owes you and has stopped answering."), ("courier", "The courier", "A delivery with a delicate customer."), ("skim", "Skimming", "A runner is keeping more than their share."), ("witness", "The witness", "Someone saw too much."), ("hijack", "Hijack", "A truck, a route and a window of minutes."), ("tax", "The tax man", "Someone wants a cut for looking away."), ("rookie", "The rookie", "A new face who wants in."), ("fight", "Fight night", "A ring where debts get settled.") })
                E("Jobs", "job_" + id, n, d, "A job offer you have not taken yet.");
            foreach (var (id, n, d) in new[] { ("bribe", "Crooked cop", "A patrolman who wants to be paid."), ("patrol", "Patrol sweep", "The streets fill with cruisers for a night."), ("bigorder", "Big order", "A buyer wants far more than usual."), ("snitch", "Snitch rumour", "Word on the street says someone is talking."), ("shipment", "Windfall shipment", "A crate that was not meant for you."), ("lawyer", "The lawyer", "A fixer offers protection for a fee."), ("mugging", "Mugging", "A kid grabs something that is yours."), ("rival", "Rival busted", "A competitor gets picked up."), ("gamble", "Card game", "A table with a seat open for you."), ("gift", "A gift", "Somebody thinks they owe you."), ("press", "Press attention", "A camera crew finds you.") })
                E("Side events", "ev_" + id, n, d, "Something that can happen on the street.");
            E("Raids", "raid_1", "First raid survived", "The law kicked in the door of your stash.", "Keep the Case File high enough and they will come.");
            E("Raids", "raid_3", "Three raids survived", "They keep coming. So do you.", "It is not a one-time thing.");
            E("Raids", "raid_moved", "Moved the stash in time", "You emptied the place before the knock.", "Warning is only useful if you act on it.");
            E("Raids", "raid_tip", "Tipped off", "Someone on the inside warned you ahead of the raid.", "Friends in the right places talk.");
            E("Endings", "end_Kingpin", "Kingpin", "You won the war and kept the cash. Nobody moves product without your say.", "The loudest way to finish.");
            E("Endings", "end_Clean Exit", "Clean Exit", "You bought a clean slate and walked out as nobody.", "A quiet way to leave.");
            E("Endings", "end_Informant", "Informant", "You gave up the cartel. Your file is closed, and so is every door.", "A deal with the other side.");
            E("Endings", "end_Prison", "Prison", "The Case File hit the ceiling. The raid came at dawn.", "What happens when the file gets too thick.");
        }

        private static HashSet<string> EndPrefs() { try { return new HashSet<string>((PlayerPrefs.GetString(Prefs, "") ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries)); } catch { return new HashSet<string>(); } }

        internal static bool Found(string key)
        {
            if (StoryState.GetFlag("DISC_" + key) || Local.Contains(key)) return true;
            return key.StartsWith("end_") && EndPrefs().Contains(key.Substring(4));
        }

        internal static (int found, int total) Count(string sec) { Build(); var l = All.Where(e => e.Section == sec).ToList(); return (l.Count(e => Found(e.Key)), l.Count); }

        private static void Mark(string key, string name, string icon, bool quiet, bool prefs = true)
        {
            if (Found(key)) return;
            if (Net.IsHost) StoryState.SetFlag("DISC_" + key, true); else Local.Add(key);
            if (prefs && key.StartsWith("end_")) try { var s = EndPrefs(); s.Add(key.Substring(4)); PlayerPrefs.SetString(Prefs, string.Join("|", s)); PlayerPrefs.Save(); } catch { }
            Log.Msg($"Discovery: {key}{(quiet ? " (silent)" : "")}");
            if (!quiet) Toasts.Enqueue((name, icon));
        }

        private static void MarkE(string key, bool quiet) { var e = All.FirstOrDefault(x => x.Key == key); if (e != null) Mark(key, e.Name, e.Icon, quiet); }

        /// <summary>Hook from DrugFx.Start.</summary>
        internal static void Taken(string drug)
        {
            try
            {
                Build();
                var d = All.FirstOrDefault(x => x.Key == "drug_" + drug);
                if (d != null) Mark("took_" + drug, "Tried " + d.Name, d.Icon, false);
            }
            catch (Exception e) { Log.Err("Discoveries.Taken", e); }
        }

        private static IEnumerable<string> Csv(string key) => (StoryState.GetString(key) ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);

        private static float _loadedAt = -1f;
        internal static void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (!Core.WorldLoaded) { _baseline = false; _loadedAt = -1f; Local.Clear(); Toasts.Clear(); return; }
            if (_loadedAt < 0f) _loadedAt = now;
            try
            {
                if (_openAt > 0 && now >= _openAt) { _openAt = -1f; DiscoveriesApp.Inst?.OpenApp(); Log.Msg("debug discoveries app opened"); }
                if (Toasts.Count > 0 && now >= _toastAt)
                {
                    var (n, icon) = Toasts.Dequeue(); _toastAt = now + 4.5f;
                    var nm = Il2CppScheduleOne.UI.NotificationsManager.Instance;
                    if (nm != null) nm.SendNotification("New discovery", n, icon == null ? null : LabArt.Icon(icon), 4f, true);
                }
                if (now < _next) return;
                _next = now + 2f;
                Build();
                Scan(!_baseline);
                if (now - _loadedAt > 15f) _baseline = true; // inventory fills a few seconds after load: what exists by then is old, not new
                DiscoveriesApp.Inst?.Refresh();
            }
            catch (Exception e) { Log.Err("Discoveries.Tick", e); }
        }

        private static void Scan(bool quiet)
        {
            // items on the local player's hotbar
            try
            {
                var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance;
                if (inv != null) foreach (var s in inv.hotbarSlots) { var id = s?.ItemInstance?.ID; if (id != null && Held.TryGetValue(id, out var k)) MarkE(k, quiet); }
            }
            catch (Exception e) { Log.Err("Discoveries.Scan inventory", e); }
            foreach (var d in LabContent.DrugList()) if (StoryState.GetFlag("LAB_" + d.id)) MarkE("drug_" + d.id, quiet);
            foreach (var p in new[] { "dutch", "mouse", "sable" }) if (StoryState.GetFlag("PLUG_K_" + p)) MarkE("plug_" + p, quiet);
            if (StoryState.Act >= 1 || StoryState.Act1Started || StoryState.WorkingWithVince) MarkE("chr_vince", quiet);
            if (StoryState.GetFlag("A2_Started")) MarkE("chr_rat", quiet);
            if (StoryState.GetFlag("A3_Started")) MarkE("chr_boss", quiet);
            if (StoryState.GetFlag("A4_Started")) MarkE("chr_det", quiet);
            if (StoryState.GetFlag("A5_Started")) MarkE("chr_ben", quiet);
            foreach (var j in Csv("J_Done").Append(StoryState.GetString("J_Active") ?? "")) if (j.Length > 0) MarkE("job_" + j, quiet);
            foreach (var ev in Csv("SE_Used")) MarkE("ev_" + ev, quiet);
            int last = StoryState.GetInt("RAID_Last", -9999);
            if (!Net.IsHost) { if (last != -9999) MarkE("raid_1", quiet); }
            else if (last != -9999 && last != StoryState.GetInt("DISC_RaidLast", -9999))
            {
                StoryState.SetInt("DISC_RaidLast", last);
                int n = Math.Max(1, StoryState.GetInt("DISC_RaidN") + 1); StoryState.SetInt("DISC_RaidN", n);
                if (n >= 1) MarkE("raid_1", quiet);
                if (n >= 3) MarkE("raid_3", quiet);
                if (StoryState.GetFlag("RAID_Moved")) MarkE("raid_moved", quiet);
                if (StoryState.GetFlag("RAID_Tip")) MarkE("raid_tip", quiet);
            }
            var end = Act6.Ending;
            if (!string.IsNullOrEmpty(end)) MarkE("end_" + end, quiet);
        }

        internal static void DebugOpen()
        {
            try { Phone.Instance.SetIsOpen(true); _openAt = Time.realtimeSinceStartup + 1.8f; }
            catch (Exception e) { Log.Err("Discoveries.DebugOpen", e); }
        }

        internal static void Cmd(string arg)
        {
            Build();
            switch (arg)
            {
                case "all":
                    foreach (var e in All) Mark(e.Key, e.Name, e.Icon, true, false);
                    foreach (var d in LabContent.DrugList()) Mark("took_" + d.id, d.name, d.id, true, false);
                    Log.Msg("hu_disc: everything marked found"); break;
                case "reset":
                    StoryState.RemovePrefix("DISC_"); Local.Clear(); Toasts.Clear();
                    try { PlayerPrefs.DeleteKey(Prefs); } catch { }
                    _baseline = true; _next = 0;
                    Log.Msg("hu_disc: cleared (next scan toasts whatever already exists)"); break;
                default:
                    foreach (var s in Sections)
                    {
                        var (f, t) = Count(s);
                        Log.Msg($"hu_disc {s} {f}/{t}: " + string.Join(", ", All.Where(e => e.Section == s && Found(e.Key)).Select(e => e.Key + (e.Key.StartsWith("drug_") && Found("took_" + e.Key.Substring(5)) ? "*" : ""))));
                    }
                    Log.Msg("hu_disc: * = taken. Endings in PlayerPrefs: " + string.Join(",", EndPrefs())); break;
            }
            DiscoveriesApp.Inst?.Refresh();
        }
    }

    public sealed class HuDiscCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_disc";
        public override string CommandDescription => "Discoveries: list (default), all (mark found), reset (clear).";
        public override string ExampleUsage => "hu_disc [list|all|reset]";
        public override void ExecuteCommand(List<string> args)
        {
            try { Discoveries.Cmd(args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "list"); }
            catch (Exception e) { Log.Err("hu_disc", e); }
        }
    }

    /// <summary>S1API phone app: scrollable list of every entry, grouped by section with found/total counts.</summary>
    public class DiscoveriesApp : PhoneApp
    {
        internal static DiscoveriesApp Inst;
        private static Sprite _icon;
        private GameObject _root;
        private TMP_Text _sum;
        private RectTransform _fill;
        private sealed class Row { public Discoveries.Entry E; public Image Bar, Icon; public TMP_Text Q, Name, Desc, Tag; }
        private sealed class Head { public string Sec; public TMP_Text Count; public RectTransform Fill; }
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<Head> _heads = new List<Head>();

        protected override string AppName => "HU_Discoveries";
        protected override string AppTitle => "Discoveries";
        protected override string IconLabel => "Discoveries";
        protected override string IconFileName => "discoveries.png";
        protected override EOrientation Orientation => EOrientation.Vertical;
        protected override Sprite IconSprite => _icon ??= MakeIcon();

        protected override void OnCreated() { base.OnCreated(); Inst = this; }

        /// <summary>Red square, white magnifying glass (same flat style as the Case File folder).</summary>
        private static Sprite MakeIcon()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var red = UiTheme.Red; var white = new Color(0.93f, 0.91f, 0.86f, 1f);
            Vector2 c = new Vector2(112, 146), a = new Vector2(150, 108), b = new Vector2(196, 62);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float ring = Gfx.Cov(Mathf.Abs(Vector2.Distance(p, c) - 50f) - 8f);
                    var ab = b - a; float h = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    float handle = Gfx.Cov(Vector2.Distance(p, a + ab * h) - 11f);
                    t.SetPixel(x, y, Color.Lerp(red, white, Mathf.Max(ring, handle)));
                }
            return Gfx.Finish(t);
        }

        protected override void OnCreatedUI(GameObject container)
        {
            try
            {
                UiTheme.InitFonts(null);
                _root = container;
                var crt = container.GetComponent<RectTransform>();
                float W = Mathf.Max(crt.rect.width, 655f), H = Mathf.Max(crt.rect.height, 1201f);
                var bg = UiTheme.NewRect("HU_Bg", container.transform); UiTheme.Stretch(bg);
                bg.gameObject.AddComponent<Image>().color = UiTheme.H("121316");
                bg.SetAsFirstSibling();
                var top = UiTheme.NewRect("HU_Content", container.transform); UiTheme.Stretch(top);
                float pad = 36f;
                UiTheme.Img(top, "Stripe", UiTheme.Red, 0, 0, W, 4f);
                var tagT = UiTheme.Txt(top, "TagT", "CODEX", UiTheme.Role.Tag, 20f, 0, 0, 200f, 30f, TextAlignmentOptions.Midline);
                var tagBg = UiTheme.Img(top, "Tag", UiTheme.Amber, pad, 34f, 130f, 30f);
                tagT.transform.SetParent(tagBg.transform, false); UiTheme.TopLeft(tagT.rectTransform, 0, 0, 130f, 30f);
                UiTheme.Txt(top, "Title", "DISCOVERIES", UiTheme.Role.Title, 54f, pad, 72f, W - 2 * pad, 64f);
                _sum = UiTheme.Txt(top, "Sum", "", UiTheme.Role.Caption, 20f, pad, 140f, W - 2 * pad, 26f);
                UiTheme.Img(top, "MEdge", UiTheme.Edge, pad, 170f, W - 2 * pad, 10f);
                _fill = UiTheme.Img(top, "MFill", UiTheme.Red2, pad, 170f, 4f, 10f, UiTheme.GradientLeftToRight()).rectTransform;

                float vy = 196f;
                var view = UiTheme.NewRect("HU_View", top); UiTheme.TopLeft(view, 0, vy, W, H - vy);
                var vimg = view.gameObject.AddComponent<Image>(); vimg.color = Color.white; vimg.raycastTarget = true;
                // stencil Mask like the game's own phone lists: RectMask2D clipped every row away on the phone's world-space canvas
                view.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                var content = UiTheme.NewRect("Content", view);
                content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(0, 1); content.pivot = new Vector2(0, 1);

                Discoveries.Count("Drugs"); // builds the entry list
                float y = 8f, rowH = 112f, rw = W - 2 * pad;
                foreach (var sec in Discoveries.Sections)
                {
                    var items = Discoveries.All.Where(e => e.Section == sec).ToList();
                    if (items.Count == 0) continue;
                    UiTheme.Img(content, "SBar", UiTheme.Red, pad, y + 4f, 5f, 34f);
                    UiTheme.Txt(content, "ST", sec, UiTheme.Role.Heading, 28f, pad + 18f, y + 2f, 360f, 40f, TextAlignmentOptions.MidlineLeft);
                    var cnt = UiTheme.Txt(content, "SC", "", UiTheme.Role.Heading, 28f, pad + rw - 260f, y + 2f, 260f, 40f, TextAlignmentOptions.MidlineRight);
                    UiTheme.Img(content, "SEdge", UiTheme.Edge, pad, y + 46f, rw, 4f);
                    var sf = UiTheme.Img(content, "SFill", UiTheme.Amber, pad, y + 46f, 2f, 4f).rectTransform;
                    _heads.Add(new Head { Sec = sec, Count = cnt, Fill = sf });
                    y += 64f;
                    foreach (var e in items)
                    {
                        var r = new Row { E = e };
                        UiTheme.Img(content, "RBg", UiTheme.H("16181C"), pad, y, rw, rowH - 8f);
                        r.Bar = UiTheme.Img(content, "RBar", UiTheme.Edge, pad, y, 3f, rowH - 8f);
                        UiTheme.Img(content, "IEdge", UiTheme.Edge, pad + 18f, y + 14f, 68f, 68f);
                        UiTheme.Img(content, "IBg", UiTheme.Bg, pad + 19f, y + 15f, 66f, 66f);
                        r.Icon = UiTheme.Img(content, "Icon", Color.white, pad + 23f, y + 19f, 58f, 58f); r.Icon.preserveAspect = true;
                        r.Q = UiTheme.Txt(content, "Q", "?", UiTheme.Role.Heading, 36f, pad + 19f, y + 15f, 66f, 66f, TextAlignmentOptions.Midline);
                        r.Name = UiTheme.Txt(content, "N", "", UiTheme.Role.Body, 27f, pad + 104f, y + 6f, rw - 104f - 110f, 34f);
                        r.Desc = UiTheme.Txt(content, "D", "", UiTheme.Role.Muted, 19f, pad + 104f, y + 40f, rw - 104f - 14f, 58f);
                        r.Desc.enableWordWrapping = true; r.Desc.overflowMode = TextOverflowModes.Ellipsis;
                        r.Tag = UiTheme.Txt(content, "Tag", "TRIED", UiTheme.Role.Caption, 16f, pad + rw - 104f, y + 10f, 94f, 24f, TextAlignmentOptions.MidlineRight);
                        _rows.Add(r);
                        y += rowH;
                    }
                    y += 14f;
                }
                content.sizeDelta = new Vector2(W, y + 20f);
                var sr = view.gameObject.AddComponent<ScrollRect>();
                sr.content = content; sr.viewport = view; sr.horizontal = false; sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f; sr.inertia = true;
                _w = W - 2 * pad;
                Refresh();
                Log.Msg($"Discoveries app UI built ({_rows.Count} rows)");
            }
            catch (Exception e) { Log.Err("DiscoveriesApp.OnCreatedUI", e); }
        }

        private float _w = 580f;

        internal void Refresh()
        {
            if (_root == null || !_root.activeInHierarchy) return;
            try
            {
                int tf = 0, tt = 0;
                foreach (var h in _heads)
                {
                    var (f, t) = Discoveries.Count(h.Sec); tf += f; tt += t;
                    string extra = h.Sec == "Drugs" ? $"  ({Discoveries.All.Count(e => e.Section == "Drugs" && Discoveries.Found("took_" + e.Key.Substring(5)))} tried)" : "";
                    h.Count.text = f + "/" + t; h.Count.color = f == t ? UiTheme.Money : UiTheme.Amber;
                    h.Fill.sizeDelta = new Vector2(Mathf.Max(2f, _w * f / Mathf.Max(1, t)), 4f);
                    if (extra.Length > 0) h.Count.text = f + "/" + t + extra;
                }
                _sum.text = $"{tf} of {tt} found";
                _fill.sizeDelta = new Vector2(Mathf.Max(4f, _w * tf / Mathf.Max(1, tt)), 10f);
                foreach (var r in _rows)
                {
                    bool on = Discoveries.Found(r.E.Key);
                    r.Bar.color = on ? UiTheme.Amber : UiTheme.Edge;
                    r.Name.text = on ? r.E.Name : "???";
                    r.Name.color = on ? UiTheme.Paper : UiTheme.Muted;
                    r.Desc.text = on ? r.E.Desc : r.E.Hint;
                    r.Desc.color = on ? UiTheme.Paper.A(0.72f) : UiTheme.Muted.A(0.75f);
                    var sp = on && r.E.Icon != null ? LabArt.Icon(r.E.Icon) : null;
                    r.Icon.sprite = sp; r.Icon.enabled = sp != null;
                    r.Q.text = on ? r.E.Name.Substring(0, 1) : "?";
                    r.Q.color = on ? UiTheme.Amber : UiTheme.Muted;
                    r.Q.gameObject.SetActive(sp == null);
                    bool tried = on && r.E.Key.StartsWith("drug_") && Discoveries.Found("took_" + r.E.Key.Substring(5));
                    r.Tag.gameObject.SetActive(tried); r.Tag.color = UiTheme.Amber;
                }
            }
            catch (Exception e) { Log.Err("DiscoveriesApp.Refresh", e); }
        }
    }
}
