using System;
using System.Collections.Generic;
using System.Linq;
using S1API.Entities;
using S1API.Entities.Appearances.AccessoryFields;
using S1API.Entities.Appearances.BodyLayerFields;
using S1API.Entities.Appearances.CustomizationFields;
using S1API.Entities.Appearances.FaceLayerFields;
using S1API.Console;
using S1API.Messaging;
using UnityEngine;

namespace HylandUnderworld
{
    public sealed class HuPlugDutch : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_plug_dutch", "Dutch", ""); PlugLook.Dutch(b); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuPlugSable : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_plug_sable", "Sable", ""); PlugLook.Sable(b); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }
    public sealed class HuPlugMouse : HuActor { protected override void ConfigurePrefab(NPCPrefabBuilder b) { b.WithIdentity("hu_plug_mouse", "Mouse", ""); PlugLook.Mouse(b); b.WithSpawnPosition(Actors.Holding); } protected override void OnCreated() { base.OnCreated(); ClearConversationCategories(); Actors.OnBodyCreated(this); } }

    internal static class PlugLook
    {
        internal static void Dutch(NPCPrefabBuilder b) => b.WithVoice("cold").WithAppearanceDefaults(a =>
        {
            a.Gender = 0f; a.Height = 1.05f; a.Weight = 0.7f; a.SkinColor = new Color32(150, 110, 85, 255);
            a.HairPath = "Avatar/Hair/peaked/Peaked"; a.HairColor = new Color(0.05f, 0.05f, 0.05f);
            a.WithFaceLayer(Face.Agitated, Color.black); a.WithFaceLayer(FacialHair.Stubble, new Color(0.1f, 0.1f, 0.1f));
            a.WithBodyLayer(Shirts.TShirt, new Color(0.12f, 0.12f, 0.12f)); a.WithBodyLayer(Pants.CargoPants, new Color(0.25f, 0.22f, 0.18f));
            a.WithAccessoryLayer(Chest.CollarJacket, new Color(0.35f, 0.08f, 0.08f)); a.WithAccessoryLayer(Feet.Sneakers, Color.black);
        });
        internal static void Sable(NPCPrefabBuilder b) => b.WithVoice("female-1").WithAppearanceDefaults(a =>
        {
            a.Gender = 0.9f; a.Height = 1.0f; a.Weight = 0.35f; a.SkinColor = new Color32(235, 205, 180, 255);
            a.HairPath = "Avatar/Hair/messybob/MessyBob"; a.HairColor = new Color(0.08f, 0.06f, 0.06f);
            a.WithFaceLayer(Face.Neutral, Color.black);
            a.WithBodyLayer(Shirts.Buttonup, new Color(0.08f, 0.08f, 0.1f)); a.WithBodyLayer(Pants.Jeans, new Color(0.08f, 0.08f, 0.1f));
            a.WithAccessoryLayer(Chest.CollarJacket, new Color(0.6f, 0.55f, 0.45f)); a.WithAccessoryLayer(Feet.DressShoes, Color.black);
        });
        internal static void Mouse(NPCPrefabBuilder b) => b.WithVoice("cold").WithAppearanceDefaults(a =>
        {
            a.Gender = 0.3f; a.Height = 0.9f; a.Weight = 0.3f; a.SkinColor = new Color32(210, 170, 140, 255);
            a.HairPath = "Avatar/Hair/longslicked/LongSlicked"; a.HairColor = new Color(0.45f, 0.3f, 0.15f);
            a.WithFaceLayer(Face.Neutral, Color.black);
            a.WithBodyLayer(Shirts.TShirt, new Color(0.3f, 0.45f, 0.3f)); a.WithBodyLayer(Pants.Jeans, new Color(0.2f, 0.25f, 0.35f));
            a.WithAccessoryLayer(Feet.Sneakers, new Color(0.8f, 0.8f, 0.8f));
        });
    }

    /// <summary>
    /// Plugs: three suppliers for the Lab drugs and precursors, each reached a different way.
    ///  Dutch  - street plug, nights (19:00-03:00) at a seeded spot, 4 rotating items a day, 12 units a day, wholesale 60%.
    ///  Sable  - upscale, daytime (10:00-18:00) at a seeded lot, only drugs you've unlocked plus rare precursors, 75%.
    ///  Mouse  - order by phone (Vince relays a menu at noon), collect at a dead drop within a day; cheapest (50%) but 15% the drop is watched.
    /// Introduced by Vince: Dutch from Act 2, Mouse from Act 3, Sable once a drug is unlocked (or Act 4).
    /// </summary>
    internal static class PlugNpcs
    {
        private sealed class Item { public string Id, Name; public float Price; public bool Drug, Supply; }

        private static int Day { get { try { return S1API.GameTime.TimeManager.ElapsedDays; } catch { return 0; } } }
        private static int Hour { get { try { return S1API.GameTime.TimeManager.CurrentTime / 100; } catch { return 12; } } }
        private static float _next;
        private static int _reqSeq;
        private static readonly Dictionary<string, int> MenuDay = new Dictionary<string, int>();
        private static readonly Dictionary<string, string> MenuState = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> GuestDrop = new Dictionary<string, string>();
        private sealed class BuyMeta { public string Plug, Kind, Key, Name; public int Qty, Cost; public bool Drug; }
        private static readonly Dictionary<string, List<BuyMeta>> RoleMeta = new Dictionary<string, List<BuyMeta>>();
        private sealed class PendingBuy { public string Role, Kind, Key, Name; public int Qty, Cost; }
        private static readonly Dictionary<string, PendingBuy> PendingBuys = new Dictionary<string, PendingBuy>();
        private static readonly HashSet<string> HandledReqs = new HashSet<string>();

        internal static void Init()
        {
            Net.On("plug.buy", OnPlugBuy);
            Net.On("plug.res", OnPlugRes);
            Log.Msg("Coop: PlugNpcs handlers registered");
        }

        internal static void ResetRuntime() { MenuDay.Clear(); MenuState.Clear(); GuestDrop.Clear(); RoleMeta.Clear(); PendingBuys.Clear(); HandledReqs.Clear(); }

        private static List<Item> Catalog()
        {
            var l = LabContent.DrugList().Select(d => new Item { Id = "hyland:products/" + d.id, Name = d.name, Price = d.price, Drug = true }).ToList();
            l.AddRange(LabContent.IngredientList().Select(g => new Item { Id = "hyland:" + g.id, Name = g.name, Price = g.price, Drug = false }));
            l.AddRange(Consumables.List().Select(c => new Item { Id = Consumables.Ns + ":" + c.id, Name = c.name, Price = c.price, Supply = true }));
            return l;
        }
        private static string DrugIdOf(Item i) => i.Id.Replace("hyland:products/", "");

        private static bool Known(string p) => StoryState.GetFlag("PLUG_K_" + p);
        private static Places.Spot SpotOf(string p) => p == "dutch"
            ? Places.Pick("war", "PLUG.dutch.spot")
            : Places.Pick("meet", "PLUG." + p + ".spot", s => s.Id == StoryState.GetString("VinceSpot"));

        // ---------- per hour: introductions, Mouse's noon menu ----------
        internal static void OnHour()
        {
            try
            {
                int act = StoryState.Act;
                // one formula per act from Vince's contacts (acts 2-6), so every run unlocks a different set
                if (act >= 2 && act <= 6 && !StoryState.GetFlag("LAB_Act" + act))
                {
                    StoryState.SetFlag("LAB_Act" + act, true);
                    var locked = LabContent.DrugList().Where(d => !LabContent.IsUnlocked(d.id)).Select(d => d.id).ToArray();
                    if (locked.Length > 0) { string id = Variants.Pick("LAB.act" + act, locked); LabBridge.Unlock(id); Contact.Text(Lines.Pick("PLUG.formula.act", LabContent.DrugList().First(d => d.id == id).name), null, 3f); }
                }
                if (act >= 2 && !Known("dutch")) Intro("dutch");
                else if (act >= 3 && !Known("mouse")) Intro("mouse");
                else if ((act >= 4 || LabContent.DrugList().Any(d => StoryState.GetFlag("LAB_" + d.id))) && !Known("sable")) Intro("sable");
                if (Known("mouse") && Hour == 12 && StoryState.GetInt("PLUG_M_Day") != Day && string.IsNullOrEmpty(StoryState.GetString("PLUG_M_Drop"))) MouseMenu();
                // an uncollected drop expires after a day
                var drop = (StoryState.GetString("PLUG_M_Drop") ?? "").Split('|');
                if (drop.Length == 4 && int.TryParse(drop[3], out int exp) && Day * 24 + Hour >= exp) { StoryState.SetString("PLUG_M_Drop", ""); Actors.Park("plug_mouse"); Contact.Text(Lines.Pick("PLUG.mouse.expired")); }
            }
            catch (Exception e) { Log.Err("PlugNpcs.OnHour", e); }
        }

        private static void Intro(string p)
        {
            StoryState.SetFlag("PLUG_K_" + p, true);
            var sp = SpotOf(p);
            Contact.Text(Lines.Pick("PLUG." + p + ".intro", sp.Name), null, 1f);
            Log.Msg($"Plugs: introduced {p} at {sp.Name}");
        }

        // ---------- in person: Dutch (night) and Sable (day) ----------
        internal static void Poll()
        {
            if (!Core.WorldLoaded || !Actors.Ready || Time.realtimeSinceStartup < _next) return;
            _next = Time.realtimeSinceStartup + 2f;
            try
            {
                if (Net.Coop && !Net.IsHost) { BuildGuestTalk(); return; }
                int h = Hour;
                Presence("dutch", "plug_dutch", Known("dutch") && (h >= 19 || h < 3));
                Presence("sable", "plug_sable", Known("sable") && h >= 10 && h < 18);
                var drop = (StoryState.GetString("PLUG_M_Drop") ?? "").Split('|');
                if (drop.Length == 4 && !Actors.IsActive("plug_mouse"))
                {
                    var sp = Places.Find(drop[2]);
                    if (sp != null) { Actors.Place("plug_mouse", sp.Pos + new Vector3(-1.5f, 0, 1f), false, sp.Pos); MouseDropTalk(drop); }
                }
            }
            catch (Exception e) { Log.Err("PlugNpcs.Poll", e); }
        }

        /// <summary>Guest: build plug menus locally from synced state + active mirrored plug actors.</summary>
        internal static void BuildGuestTalk()
        {
            try
            {
                if (Talk.AnyInProgress) return;
                GuestMenuCheck("dutch", "plug_dutch");
                GuestMenuCheck("sable", "plug_sable");
                string rawDrop = StoryState.GetString("PLUG_M_Drop") ?? "";
                if (Actors.IsActive("plug_mouse"))
                {
                    var drop = rawDrop.Split('|');
                    if (drop.Length == 4 && (!GuestDrop.TryGetValue("plug_mouse", out var prev) || prev != rawDrop || Talk.OptionsOf("plug_mouse").Count == 0))
                    {
                        GuestDrop["plug_mouse"] = rawDrop;
                        MouseDropTalk(drop);
                        Log.Msg($"Coop: guest built plug_mouse pickup menu ({drop[1]}x {drop[0]})");
                    }
                }
                else GuestDrop.Remove("plug_mouse");
            }
            catch (Exception e) { Log.Err("PlugNpcs.BuildGuestTalk", e); }
        }

        private static void GuestMenuCheck(string p, string role)
        {
            if (!Actors.IsActive(role) || !Known(p)) { MenuDay.Remove(p); MenuState.Remove(p); return; }
            string signature = MenuSignature(p);
            if (!MenuDay.TryGetValue(p, out int d) || d != Day || !MenuState.TryGetValue(p, out var previous) || previous != signature || Talk.OptionsOf(role).Count == 0)
            {
                MenuDay[p] = Day;
                MenuState[p] = signature;
                Menu(p, role);
                Log.Msg($"Coop: guest built {role} menu for day {Day} ({Talk.OptionsOf(role).Count} opts)");
            }
        }

        // Sable's stock and formula depend on the current unlocks, not just the
        // calendar day. A teammate's purchase must refresh every client's menu.
        private static string MenuSignature(string p) => Run.Seed + "|" +
            (p == "sable" ? string.Concat(LabContent.DrugList().Select(d => LabContent.IsUnlocked(d.id) ? "1" : "0")) : "");

        private static void Presence(string p, string role, bool on)
        {
            bool active = Actors.IsActive(role);
            if (on && !active) { var sp = SpotOf(p); Actors.Place(role, sp.Pos + new Vector3(-2f, 0, -1.5f), false, sp.Pos); MenuDay.Remove(p); }
            else if (!on && active) { Actors.Park(role); return; }
            string signature = MenuSignature(p);
            if (on && !Talk.AnyInProgress && (!MenuDay.TryGetValue(p, out int d) || d != Day || !MenuState.TryGetValue(p, out var previous) || previous != signature || Talk.OptionsOf(role).Count == 0))
            { MenuDay[p] = Day; MenuState[p] = signature; Menu(p, role); }
        }

        private static List<Item> Stock(string p)
        {
            var cat = Catalog();
            if (p == "sable")
            {
                var list = cat.Where(i => !i.Supply && (i.Drug ? StoryState.GetFlag("LAB_" + DrugIdOf(i)) || !LabContent.Gated : i.Price >= 40f)).OrderByDescending(i => i.Price).Take(4).ToList();
                var narcan = cat.FirstOrDefault(i => i.Id == "hyland:narcan");
                var tea = cat.FirstOrDefault(i => i.Id == "hyland:herbal_tea");
                if (narcan != null) list.Add(narcan);
                if (tea != null) list.Add(tea);
                return list;
            }
            var rng = Variants.Rng($"PLUG.{p}.day{Day}");
            var picks = cat.Where(i => !i.Supply).OrderBy(_ => rng.Next()).Take(3).ToList();
            var supplies = cat.Where(i => i.Supply).OrderBy(_ => rng.Next()).Take(2).ToList();
            picks.AddRange(supplies);
            return picks;
        }

        private static float Mult(string p) => p == "dutch" ? 0.6f : p == "sable" ? 0.75f : 0.5f;
        private static int Lot(Item i) => i.Drug ? 5 : i.Supply ? 2 : 3;
        private static int Cost(string p, Item i) => Math.Max(5, (int)Math.Round(i.Price * (i.Supply ? 1.15f : Mult(p)) * Lot(i) / 5f) * 5);

        private static void Menu(string p, string role)
        {
            var meta = new List<BuyMeta>();
            var opts = Stock(p).Select(i =>
            {
                var it = i; int cost = Cost(p, it); int qty = Lot(it);
                meta.Add(new BuyMeta { Plug = p, Kind = "item", Key = it.Id, Name = it.Name, Qty = qty, Cost = cost, Drug = it.Drug });
                return new Talk.Opt { Text = $"{qty}x {it.Name} (${cost:N0})", Do = () => Buy(p, role, it, cost), Reply = Lines.Pick("PLUG." + p + ".sold") };
            }).ToList();
            if (p == "sable")
            {
                // Sable also sells one formula a day for a drug you can't make yet
                var locked = LabContent.DrugList().Where(d => !LabContent.IsUnlocked(d.id)).ToList();
                if (locked.Count > 0)
                {
                    var f = locked[Variants.Rng("PLUG.sable.f" + Day).Next(locked.Count)];
                    int price = (int)(f.price * 30 / 100) * 100;
                    meta.Add(new BuyMeta { Plug = p, Kind = "formula", Key = f.id, Name = f.name, Qty = 1, Cost = price });
                    opts.Add(new Talk.Opt { Text = $"The {f.name} formula (${price:N0})", Reply = Lines.Pick("PLUG.sable.formula"), Do = () =>
                    {
                        if (Cash.Balance < price) { Contact.TextLocal(Lines.Pick("J.short")); return; }
                        Cash.Change(-price); LabBridge.Unlock(f.id); MenuDay.Remove("sable");
                        Contact.Text(Lines.Pick("PLUG.formula.bought", f.name), null, 2f);
                    } });
                }
            }
            if (opts.Count == 0) { RoleMeta.Remove(role); Talk.Idle(role, Lines.Pick("PLUG.sable.nothing")); return; }
            RoleMeta[role] = meta;
            Talk.Set(role, Lines.Pick("PLUG." + p + ".head"), opts);
        }

        private static void Buy(string p, string role, Item it, int cost)
        {
            if (p == "dutch")
            {
                string key = "PLUG_dutch_" + Day; int used = StoryState.GetInt(key);
                if (used + Lot(it) > 12) { Contact.Text(Lines.Pick("PLUG.dutch.out")); return; }
                StoryState.SetInt(key, used + Lot(it));
            }
            if (Cash.Balance < cost) { Contact.Text(Lines.Pick("J.short")); return; }
            Cash.Change(-cost);
            LabContent.Give(it.Id, Lot(it));
            if (it.Drug) CaseFileSystem.Add(1, "bought weight from a plug");
            Log.Msg($"Plugs: {p} sold {Lot(it)}x {it.Id} for ${cost}");
        }

        // ---------- Mouse: phone menu -> dead drop ----------
        private const string MousePrefix = "Mouse: ";

        private static void MouseMenu()
        {
            StoryState.SetInt("PLUG_M_Day", Day);
            var rng = Variants.Rng("PLUG.mouse.day" + Day);
            var items = Catalog().Where(i => i.Drug).OrderBy(_ => rng.Next()).Take(3).ToList();
            StoryState.SetString("PLUG_M_Menu", string.Join(";", items.Select(i => i.Id)));
            var rs = items.Select(i => { var r = new Response { Label = MousePrefix + i.Name, Text = $"{Lot(i) * 2}x {i.Name} for ${Cost("mouse", i) * 2:N0}." }; AttachHandler(r); return r; }).ToArray();
            Contact.Text(Lines.Pick("PLUG.mouse.menu"), rs);
        }

        /// <summary>Phone reply buttons lose callbacks on load; Contact.Attach calls this to re-bind by label.</summary>
        internal static void AttachHandler(Response r)
        {
            if (r == null || r.Label == null || !r.Label.StartsWith(MousePrefix)) return;
            string name = r.Label.Substring(MousePrefix.Length);
            r.OnTriggered = () => MouseOrder(name);
        }

        private static void MouseOrder(string name)
        {
            if (Net.Coop && !Net.IsHost) return;
            try
            {
                if (!string.IsNullOrEmpty(StoryState.GetString("PLUG_M_Drop"))) return;
                var it = Catalog().FirstOrDefault(i => i.Name == name); if (it == null) return;
                int cost = Cost("mouse", it) * 2, qty = Lot(it) * 2;
                if (Cash.Balance < cost) { Contact.Text(Lines.Pick("J.short")); return; }
                Cash.Change(-cost);
                var sp = Places.Pick("meet", "PLUG.mouse.drop" + Day, s => s.Id == StoryState.GetString("VinceSpot"));
                int expires = Day * 24 + Hour + 24;
                StoryState.SetString("PLUG_M_Drop", $"{it.Id}|{qty}|{sp.Id}|{expires}");
                Contact.Text(Lines.Pick("PLUG.mouse.ordered", sp.Name), null, 2f);
                Log.Msg($"Plugs: Mouse order {qty}x {it.Id} ${cost}, drop at {sp.Name}");
            }
            catch (Exception e) { Log.Err("PlugNpcs.MouseOrder", e); }
        }

        private static void MouseDropTalk(string[] drop)
        {
            if (drop == null || drop.Length < 2 || !int.TryParse(drop[1], out int qty)) return;
            RoleMeta["plug_mouse"] = new List<BuyMeta> { new BuyMeta { Plug = "mouse", Kind = "drop", Key = drop[0], Name = drop[0], Qty = qty, Cost = 0 } };
            Talk.Set("plug_mouse", Lines.Pick("PLUG.mouse.head"), new List<Talk.Opt>
            {
                new Talk.Opt { Text = "Pick up the package", Reply = Lines.Pick("PLUG.mouse.bye"), Do = () =>
                {
                    StoryState.SetString("PLUG_M_Drop", "");
                    if (Roll.Win(Variants.Rng("PLUG.mouse.watch" + Day), 0.15)) { CaseFileSystem.Add(4, "a watched dead drop"); Contact.Text(Lines.Pick("PLUG.mouse.watched"), null, 2f); }
                    LabContent.Give(drop[0], qty);
                    Log.Msg($"Plugs: Mouse drop collected {drop[1]}x {drop[0]}");
                    _parkMouseAt = Time.realtimeSinceStartup + 6f;
                } },
            });
        }

        // ---------- co-op guest plug routing (plug.buy -> host -> plug.res -> guest) ----------
        internal static bool RouteChoice(string role, int idx)
        {
            if (!Net.Coop || Net.IsHost) return false;
            if (role != "plug_dutch" && role != "plug_sable" && role != "plug_mouse") return false;
            RoleMeta.TryGetValue(role, out var meta);
            if(idx<0 && meta!=null) idx=meta.FindIndex(m=>m.Kind=="formula");
            if (meta == null || idx < 0 || idx >= meta.Count)
            {
                Log.Warn($"Coop: plug choice {role}[{idx}] missing guest metadata");
                return true;
            }
            SendGuestBuy(role, meta[idx]);
            return true;
        }

        internal static bool RoutePhone(string label)
        {
            if (!Net.Coop || Net.IsHost || string.IsNullOrEmpty(label) || !label.StartsWith(MousePrefix)) return false;
            string name = label.Substring(MousePrefix.Length);
            var it = Catalog().FirstOrDefault(i => i.Name == name);
            if (it == null) return true;
            SendGuestBuy("plug_mouse", new BuyMeta { Plug = "mouse", Kind = "mouse_order", Key = it.Id, Name = it.Name, Qty = Lot(it) * 2, Cost = Cost("mouse", it) * 2, Drug = it.Drug });
            return true;
        }

        private static void SendGuestBuy(string role, BuyMeta m)
        {
            if (m.Cost > 0 && Cash.Balance < m.Cost)
            {
                Contact.TextLocal(Lines.Pick("J.short"));
                Log.Msg($"Coop: plug.buy {role} blocked locally (cash={Cash.Balance:F0} < ${m.Cost})");
                return;
            }
            string reqId = $"{Net.Me}_{++_reqSeq}_{Day}";
            PendingBuys[reqId] = new PendingBuy { Role = role, Kind = m.Kind, Key = m.Key, Name = m.Name, Qty = m.Qty, Cost = m.Cost };
            string payload = $"{reqId}|{Net.Me}|{m.Plug}|{m.Kind}|{Net.Enc(m.Key)}|{m.Qty}|{m.Cost}|{Day}";
            Log.Msg($"Coop: plug.buy -> host req={reqId} role={role} kind={m.Kind} key={m.Key} qty={m.Qty} cost=${m.Cost}");
            Net.Send("plug.buy", payload);
        }

        private static void OnPlugBuy(ulong from, string p) => ProcessPlugBuy(from, p, false);
        private static void OnPlugRes(ulong from, string p) => ProcessPlugRes(from, p, false);

        private static void ProcessPlugBuy(ulong from, string p, bool localSim)
        {
            try
            {
                if (!localSim && (!Net.Coop || !Net.IsHost || !Core.WorldLoaded)) return;
                if (localSim && !Core.WorldLoaded) return;
                var f = p.Split('|');
                if (f.Length < 8 || !ulong.TryParse(f[1], out ulong target) || !int.TryParse(f[5], out int qty) || !int.TryParse(f[6], out int cost) || !int.TryParse(f[7], out int day)) return;
                string reqId = f[0], plug = f[2], kind = f[3], key = Net.Dec(f[4]);
                if (!HandledReqs.Add(reqId)) { Log.Msg($"Coop: plug.buy duplicate req={reqId} ignored"); return; }

                bool ok = false; string reason = "invalid"; int grantedQty = qty, grantedCost = cost;
                if (day != Day) reason = "day_mismatch";
                else if (kind == "item" && (plug == "dutch" || plug == "sable") && Known(plug))
                {
                    var it = Stock(plug).FirstOrDefault(i => i.Id == key);
                    if (it == null) reason = "not_in_stock";
                    else if (qty != Lot(it) || cost != Cost(plug, it)) reason = "price_qty_mismatch";
                    else if (plug == "dutch" && StoryState.GetInt("PLUG_dutch_" + Day) + qty > 12) reason = "out";
                    else
                    {
                        if (plug == "dutch") StoryState.SetInt("PLUG_dutch_" + Day, StoryState.GetInt("PLUG_dutch_" + Day) + qty);
                        if (it.Drug) CaseFileSystem.Add(1, "guest bought weight from a plug");
                        ok = true; reason = "ok";
                    }
                }
                else if (kind == "formula" && plug == "sable" && Known("sable"))
                {
                    var locked = LabContent.DrugList().Where(d => !LabContent.IsUnlocked(d.id)).ToList();
                    var fItem = locked.FirstOrDefault(d => d.id == key);
                    int price = fItem.id != null ? (int)(fItem.price * 30 / 100) * 100 : -1;
                    if (fItem.id == null) reason = "already_unlocked";
                    else if (cost != price) reason = "price_mismatch";
                    else
                    {
                        LabBridge.Unlock(fItem.id);
                        MenuDay.Remove("sable");
                        StorySync.Dirty = true;
                        ok = true; reason = "ok";
                    }
                }
                else if (kind == "mouse_order" && plug == "mouse" && Known("mouse"))
                {
                    if (!string.IsNullOrEmpty(StoryState.GetString("PLUG_M_Drop"))) reason = "drop_pending";
                    else
                    {
                        var it = Catalog().FirstOrDefault(i => i.Id == key && i.Drug);
                        if (it == null) reason = "not_in_catalog";
                        else if (qty != Lot(it) * 2 || cost != Cost("mouse", it) * 2) reason = "price_qty_mismatch";
                        else
                        {
                            var sp = Places.Pick("meet", "PLUG.mouse.drop" + Day, s => s.Id == StoryState.GetString("VinceSpot"));
                            int expires = Day * 24 + Hour + 24;
                            StoryState.SetString("PLUG_M_Drop", $"{it.Id}|{qty}|{sp.Id}|{expires}");
                            Contact.Text(Lines.Pick("PLUG.mouse.ordered", sp.Name), null, 2f);
                            ok = true; reason = "ok";
                        }
                    }
                }
                else if (kind == "drop" && plug == "mouse")
                {
                    var drop = (StoryState.GetString("PLUG_M_Drop") ?? "").Split('|');
                    if (drop.Length != 4 || drop[0] != key || !int.TryParse(drop[1], out int dQty) || dQty != qty) reason = "drop_missing";
                    else
                    {
                        StoryState.SetString("PLUG_M_Drop", "");
                        if (Roll.Win(Variants.Rng("PLUG.mouse.watch" + Day), 0.15)) { CaseFileSystem.Add(4, "a watched dead drop"); Contact.Text(Lines.Pick("PLUG.mouse.watched"), null, 2f); }
                        _parkMouseAt = Time.realtimeSinceStartup + 6f;
                        ok = true; reason = "ok"; grantedCost = 0;
                    }
                }

                Log.Msg($"Coop: plug.buy host validated from={from} req={reqId} {plug}:{kind}:{key} x{grantedQty} ${grantedCost} -> {(ok ? "OK" : "DENY:" + reason)}");
                string res = $"{reqId}|{target}|{(ok ? 1 : 0)}|{kind}|{Net.Enc(key)}|{grantedQty}|{grantedCost}|{Net.Enc(reason)}";
                if (localSim) ProcessPlugRes(0, res, true);
                else Net.Send("plug.res", res);
            }
            catch (Exception e) { Log.Err("PlugNpcs.ProcessPlugBuy", e); }
        }

        private static void ProcessPlugRes(ulong from, string p, bool localSim)
        {
            try
            {
                if (!localSim && !JobsRaidsSync.FromHost(from)) return;
                var f = p.Split('|');
                if (f.Length < 8 || !ulong.TryParse(f[1], out ulong target) || !int.TryParse(f[5], out int qty) || !int.TryParse(f[6], out int cost)) return;
                string reqId = f[0], okStr = f[2], kind = f[3], key = Net.Dec(f[4]), reason = Net.Dec(f[7]);
                if (!localSim && target != Net.Me) return;
                if (!PendingBuys.TryGetValue(reqId, out var pb)) return;
                PendingBuys.Remove(reqId);

                if (okStr == "1")
                {
                    if (cost > 0) Cash.Change(-cost);
                    if (kind == "item" || kind == "drop") LabContent.Give(key, qty);
                    else if (kind == "formula")
                    {
                        LabBridge.Unlock(key); MenuDay.Remove("sable");
                        var df = LabContent.DrugList().FirstOrDefault(d => d.id == key);
                        if (!string.IsNullOrEmpty(df.name)) Contact.TextLocal(Lines.Pick("PLUG.formula.bought", df.name), null, 2f);
                    }
                    Log.Msg($"Coop: plug.res applied req={reqId} kind={kind} key={key} qty={qty} paid=${cost} cashNow={Cash.Balance:F0}");
                }
                else
                {
                    if (reason == "out") Contact.TextLocal(Lines.Pick("PLUG.dutch.out"));
                    Log.Msg($"Coop: plug.res rejected req={reqId} kind={kind} key={key} reason={reason}");
                }
            }
            catch (Exception e) { Log.Err("PlugNpcs.ProcessPlugRes", e); }
        }

        /// <summary>Solo verification helper: build menus as guest, submit plug.buy through the host handler, and apply plug.res back to the local player.</summary>
        internal static void SimulateGuestPlugPurchase(string plug = "dutch", int idx = 0)
        {
            StoryState.SetFlag("PLUG_K_" + plug, true);
            string role = "plug_" + plug;
            if (!Actors.IsActive(role))
            {
                var sp = SpotOf(plug);
                Actors.Place(role, sp.Pos + new Vector3(-2f, 0, -1.5f), false, sp.Pos);
            }
            Menu(plug, role);
            RoleMeta.TryGetValue(role, out var meta);
            if(idx<0 && meta!=null) idx=meta.FindIndex(m=>m.Kind=="formula");
            if (meta == null || idx < 0 || idx >= meta.Count)
            {
                Log.Warn($"Coop: sim plug purchase missing option {role}[{idx}]");
                return;
            }
            var m = meta[idx];
            if (Cash.Balance < m.Cost) Cash.Change(m.Cost + 100);
            string reqId = $"sim_{++_reqSeq}_{Day}";
            PendingBuys[reqId] = new PendingBuy { Role = role, Kind = m.Kind, Key = m.Key, Name = m.Name, Qty = m.Qty, Cost = m.Cost };
            string payload = $"{reqId}|{Net.Me}|{m.Plug}|{m.Kind}|{Net.Enc(m.Key)}|{m.Qty}|{m.Cost}|{Day}";
            Log.Msg($"Coop: sim plug.buy -> host req={reqId} role={role} kind={m.Kind} key={m.Key} qty={m.Qty} cost=${m.Cost}");
            ProcessPlugBuy(99999UL, payload, true);
        }

        private static float _parkMouseAt = -1f;
        internal static void LatePoll() { if (_parkMouseAt > 0 && Time.realtimeSinceStartup >= _parkMouseAt) { _parkMouseAt = -1f; Actors.Park("plug_mouse"); } }

        internal static void Describe()
        {
            Log.Msg($"Plugs: known dutch={Known("dutch")} mouse={Known("mouse")} sable={Known("sable")} day={Day} hour={Hour} drop='{StoryState.GetString("PLUG_M_Drop")}' dutchUsed={StoryState.GetInt("PLUG_dutch_" + Day)}");
            foreach (var p in new[] { "dutch", "sable" }) Log.Msg($"Plugs: {p} at {SpotOf(p).Name}: " + string.Join(", ", Stock(p).Select(i => $"{Lot(i)}x {i.Name} ${Cost(p, i)}")));
        }

        internal static void Debug(string a)
        {
            if (a == "intro") { foreach (var p in new[] { "dutch", "mouse", "sable" }) if (!Known(p)) Intro(p); }
            else if (a == "menu") { StoryState.SetString("PLUG_M_Drop", ""); MouseMenu(); }
            else if (a.StartsWith("order:")) MouseOrder(a.Substring(6));
            MenuDay.Clear();
            Describe();
        }
    }

    public sealed class HuPlugsCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_plugs";
        public override string CommandDescription => "Plugs: hu_plugs (state) | intro | menu | order:<Name>";
        public override string ExampleUsage => "hu_plugs intro";
        public override void ExecuteCommand(List<string> args)
        {
            try { if (!Core.WorldLoaded) { Log.Msg("World not loaded."); return; } PlugNpcs.Debug(args.Count > 0 ? args[0] : ""); }
            catch (Exception e) { Log.Err("hu_plugs", e); }
        }
    }
}
