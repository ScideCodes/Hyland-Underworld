using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.Product;
using Il2CppTMPro;
using S1API.Console;
using S1API.Money;
using S1API.PhoneApp;
using UnityEngine;
using UnityEngine.UI;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 10: Specialized Crew Hiring (Lookout, Runner, Chemist) + "Crew & Ops" Phone App
    /// (also exposes Burner Phone & Raid-Proof Safe Stash actions cleanly on the Phone).
    /// Saved via StoryState ("CREW_*"); physical NPC bodies placed near home/work spots.
    /// </summary>
    internal static class CrewHiring
    {
        internal sealed class RoleSpec
        {
            public string Key, ActorRole, Name, Desc;
            public int HireCost, Wage;
        }

        internal static readonly RoleSpec[] Specs =
        {
            new RoleSpec { Key="lookout", ActorRole="hire_lookout", Name="Lookout (Dante)", HireCost=350, Wage=120, Desc="Warns you of nearby police patrols and rival dealers." },
            new RoleSpec { Key="runner", ActorRole="hire_runner", Name="Runner (Toby)", HireCost=500, Wage=160, Desc="Sells safe-stash units every 2 hours into the host treasury; small bust risk." },
            new RoleSpec { Key="chemist", ActorRole="hire_chemist", Name="Chemist (Dr. Eli)", HireCost=650, Wage=200, Desc="Delivers one unlocked lab drug to the host every 3 hours; scorch risk if disloyal." },
        };

        internal static bool IsHired(string role) => StoryState.GetFlag($"CREW_{role}_On");
        internal static int LoyaltyOf(string role) => StoryState.GetInt($"CREW_{role}_Loy", 80);

        internal static void RestoreWorld()
        {
            if (!Net.IsHost) return;
            foreach (var s in Specs)
            {
                if (IsHired(s.Key)) PlaceNpc(s);
                else Actors.Park(s.ActorRole);
            }
        }

        private static void PlaceNpc(RoleSpec s)
        {
            var sp = Places.Pick("meet", "crew_" + s.Key);
            Actors.Place(s.ActorRole, sp.Pos, false);
            Talk.Set(s.ActorRole, $"{s.Name} checking in. Loyalty {LoyaltyOf(s.Key)}%. Wage ${s.Wage}/day.", new List<Talk.Opt>
            {
                new Talk.Opt { Text = $"Pay bonus (+$100 / +15 loyalty)", Reply = "Appreciate it, boss.", Do = () => PayBonus(s.Key) },
                new Talk.Opt { Text = "Fire crew member", Reply = "Alright, we're done.", Do = () => Fire(s.Key) }
            });
        }

        internal static void BuildGuestTalk()
        {
            if (Net.IsHost) return;
            foreach (var s in Specs.Where(s => IsHired(s.Key) && Actors.IsActive(s.ActorRole)))
                Talk.Set(s.ActorRole, $"{s.Name} checking in. Loyalty {LoyaltyOf(s.Key)}%. Wage ${s.Wage}/day.", new List<Talk.Opt>
                {
                    new Talk.Opt { Text="Pay bonus (+$100 / +15 loyalty)", Do=()=>FeatureSync.Send("crew.pay:"+s.Key) },
                    new Talk.Opt { Text="Fire crew member", Do=()=>FeatureSync.Send("crew.fire:"+s.Key) }
                });
        }

        internal static bool Hire(string role, bool free = false)
        {
            if (Net.Coop && !Net.IsHost) { FeatureSync.Send("crew.hire:" + role); return true; }
            var s = Specs.FirstOrDefault(x => x.Key == role);
            if (s == null || IsHired(s.Key)) return false;
            if (!free && FeatureTransactions.Balance < s.HireCost) { FeatureUtil.Notify("Need Cash", $"Hiring {s.Name} costs ${s.HireCost}."); return false; }
            if (!free) FeatureTransactions.ChangeCash(-s.HireCost);
            StoryState.SetFlag($"CREW_{s.Key}_On", true);
            StoryState.SetInt($"CREW_{s.Key}_Loy", 80);
            PlaceNpc(s);
            FeatureUtil.Notify("Crew Hired", $"{s.Name} on payroll (${s.Wage}/day).");
            Log.Msg($"CrewHiring: hired {s.Key} (${s.HireCost} sign-on, ${s.Wage}/d)");
            CrewOpsApp.Inst?.Refresh();
            return true;
        }

        internal static void Fire(string role)
        {
            if (Net.Coop && !Net.IsHost) { FeatureSync.Send("crew.fire:" + role); return; }
            var s = Specs.FirstOrDefault(x => x.Key == role);
            if (s == null) return;
            StoryState.SetFlag($"CREW_{s.Key}_On", false);
            Actors.Park(s.ActorRole);
            FeatureUtil.Notify("Crew Released", $"{s.Name} let go.");
            Log.Msg($"CrewHiring: fired {s.Key}");
            CrewOpsApp.Inst?.Refresh();
        }

        internal static void PayBonus(string role)
        {
            if (Net.Coop && !Net.IsHost) { FeatureSync.Send("crew.pay:" + role); return; }
            if (!IsHired(role) || FeatureTransactions.Balance < 100f) return;
            FeatureTransactions.ChangeCash(-100);
            StoryState.SetInt($"CREW_{role}_Loy", Mathf.Min(100, LoyaltyOf(role) + 15));
            FeatureUtil.Notify("Bonus Paid", $"{role} loyalty now {LoyaltyOf(role)}%.");
            Log.Msg($"CrewHiring: bonus paid to {role}, loyalty={LoyaltyOf(role)}%");
            CrewOpsApp.Inst?.Refresh();
        }

        private static int _lookoutClock = int.MinValue;
        internal static void ResetRuntime() => _lookoutClock = int.MinValue;
        internal static void LookoutPoll()
        {
            if (!Core.WorldLoaded || (!Net.IsHost && !StorySync.HaveSnap)) return;
            int clock = StoryState.GetInt("SE_Clock");
            if (!IsHired("lookout")) { _lookoutClock = int.MinValue; return; }
            if (_lookoutClock == clock) return;
            _lookoutClock = clock;
            var me = Places.PlayerPos();
            int nearCops = UnityEngine.Object.FindObjectsOfType<PoliceOfficer>()
                .Count(o => o != null && o.isActiveAndEnabled && Vector3.Distance(me, o.transform.position) < 28f);
            int nearRivals = Rivals.AllCrews().Count(c => !Rivals.IsBeaten(c.Index) && Actors.IsActive(c.Role)
                && Vector3.Distance(me, Actors.Get(c.Role).Position) < 28f);
            if (nearCops + nearRivals > 0) FeatureUtil.Notify("Lookout Alert", $"Nearby: {nearCops} patrol unit(s), {nearRivals} rival crew(s).");
        }

        internal static void OnHour()
        {
            if (!Net.IsHost || StoryState.Act < 1) return;
            int clock = StoryState.GetInt("SE_Clock");

            // Each client checks proximity locally from the mirrored hire/clock state.
            LookoutPoll();

            // 2. Runner: moves up to 2 safe-stash units hourly
            if (IsHired("runner") && Stashes.SafeUnits > 0 && clock % 2 == 0)
            {
                string item = Stashes.SafeItem;
                int sold = Mathf.Min(2, Stashes.SafeUnits);
                Stashes.ConsumeSafe(sold);
                if (Variants.Rng("CREW.run." + clock).NextDouble() < 0.08 * (120 - LoyaltyOf("runner")) / 40f)
                {
                    CaseFileSystem.Add(4, "runner caught moving " + item);
                    FeatureUtil.Notify("Runner Stopped!", $"Toby dropped {sold}x {item} dodging patrol (Case File +4).");
                    Log.Msg($"CrewHiring: runner busted moving {sold}x {item}");
                }
                else
                {
                    int earn = sold * 75;
                    try { Money.ChangeCashBalance(earn); } catch { }
                    StoryState.SetInt("CREW_RunnerEarn", StoryState.GetInt("CREW_RunnerEarn") + earn);
                    Log.Msg($"CrewHiring: runner sold {sold}x {item} for +${earn}");
                }
            }

            // 3. Chemist: auto-cooks 1 unit of an unlocked lab drug every 3 hours
            if (IsHired("chemist") && clock % 3 == 0)
            {
                var unlocked = LabContent.DrugList().Select(d => d.id).FirstOrDefault(LabContent.IsUnlocked);
                if (unlocked != null)
                {
                    bool scorch = Variants.Rng("CREW.chem." + clock).NextDouble() < (LoyaltyOf("chemist") < 50 ? 0.28 : 0.07);
                    if (scorch)
                    {
                        FeatureUtil.Notify("Chemist Botched Cook", $"Dr. Eli ruined the {unlocked} batch!");
                        Log.Msg($"CrewHiring: chemist messed up {unlocked} batch (loyalty={LoyaltyOf("chemist")}%)");
                    }
                    else
                    {
                        LabContent.Give("hyland:products/" + unlocked, 1);
                        FeatureUtil.Notify("Chemist Delivery", $"Dr. Eli delivered 1x {unlocked} to the host's bag.");
                        StoryState.SetInt("CREW_Cooked", StoryState.GetInt("CREW_Cooked") + 1);
                        Log.Msg($"CrewHiring: chemist cooked 1x {unlocked}");
                    }
                }
            }
            CrewOpsApp.Inst?.Refresh();
        }

        internal static void OnDay()
        {
            if (!Net.IsHost) return;
            foreach (var s in Specs)
            {
                if (!IsHired(s.Key)) continue;
                float cash = 0f; try { cash = Money.GetCashBalance(); } catch { }
                if (cash >= s.Wage)
                {
                    Money.ChangeCashBalance(-s.Wage);
                    StoryState.SetInt($"CREW_{s.Key}_Loy", Mathf.Min(100, LoyaltyOf(s.Key) + 3));
                    Log.Msg($"CrewHiring: paid ${s.Wage} wage to {s.Key} (loyalty={LoyaltyOf(s.Key)}%)");
                }
                else
                {
                    int loy = Mathf.Max(0, LoyaltyOf(s.Key) - 25);
                    StoryState.SetInt($"CREW_{s.Key}_Loy", loy);
                    FeatureUtil.Text($"{s.Name}: wage missed ($ {s.Wage}). Pay up or I walk (Loyalty {loy}%).");
                    Log.Warn($"CrewHiring: missed wage for {s.Key} -> loyalty={loy}%");
                    if (loy <= 20)
                    {
                        StoryState.SetFlag($"CREW_{s.Key}_On", false);
                        Actors.Park(s.ActorRole);
                        CaseFileSystem.Add(5, $"unpaid crew {s.Key} talked to cops");
                        FeatureUtil.Notify("Crew Quit & Snitched!", $"{s.Name} walked after missed pay (+5 Case File).");
                        Log.Msg($"CrewHiring: {s.Key} quit & snitched (+5 Case File)");
                    }
                }
            }
            CrewOpsApp.Inst?.Refresh();
        }

        internal static void Command(List<string> args)
        {
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "status";
            string role = args != null && args.Count > 1 ? args[1].ToLowerInvariant() : "lookout";
            switch (a)
            {
                case "open": CrewOpsApp.DebugOpen(); return;
                case "hire": Hire(role, true); break;
                case "fire": Fire(role); break;
                case "pay": PayBonus(role); break;
                case "tick": OnHour(); break;
                case "day": OnDay(); break;
                case "clear": foreach (var s in Specs) Fire(s.Key); break;
            }
            foreach (var s in Specs)
                Log.Msg($"Crew[{s.Key}]: hired={IsHired(s.Key)} loyalty={LoyaltyOf(s.Key)}% wage=${s.Wage}/d");
        }
    }

    public sealed class HuCrewCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_crew";
        public override string CommandDescription => "Crew hiring: hu_crew [status|open|hire <lookout|runner|chemist>|fire <role>|pay <role>|tick|day|clear]";
        public override string ExampleUsage => "hu_crew hire lookout";
        public override void ExecuteCommand(List<string> args)
        {
            try { CrewHiring.Command(args); }
            catch (Exception e) { Log.Err("hu_crew", e); }
        }
    }

    /// <summary>Phone app for Crew Hiring, Burner Line status/trigger, and Raid-Proof Safe Stash.</summary>
    public class CrewOpsApp : PhoneApp
    {
        internal static CrewOpsApp Inst;
        private static Sprite _icon;
        private GameObject _root;
        private Transform _content;
        private RectTransform _contentRt;

        protected override string AppName => "HU_CrewOps";
        protected override string AppTitle => "Crew & Ops";
        protected override string IconLabel => "Crew & Ops";
        protected override string IconFileName => "hu_crewops.png";
        protected override EOrientation Orientation => EOrientation.Vertical;
        protected override Sprite IconSprite => _icon ??= MakeIcon();

        protected override void OnCreated() { base.OnCreated(); Inst = this; }

        private static Sprite MakeIcon()
        {
            const int n = 256;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var bg = UiTheme.H("221C1E"); var fg = UiTheme.Amber; var acc = UiTheme.Red;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float head = Gfx.Cov(Vector2.Distance(new Vector2(px, py), new Vector2(128, 168)) - 30f);
                    float body = Gfx.Cov(Gfx.BoxDist(px, py, 74, 52, 182, 126));
                    var c = Color.Lerp(bg, fg, Mathf.Max(head, body));
                    if (py > 208) c = acc;
                    t.SetPixel(x, y, c);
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
                float W = Mathf.Max(crt.rect.width, 655f), H = Mathf.Max(crt.rect.height, 1201f), pad = 32f;
                var bg = UiTheme.NewRect("HU_Bg", container.transform); UiTheme.Stretch(bg);
                bg.gameObject.AddComponent<Image>().color = UiTheme.H("121316"); bg.SetAsFirstSibling();
                var top = UiTheme.NewRect("HU_Content", container.transform); UiTheme.Stretch(top);
                UiTheme.Img(top, "Stripe", UiTheme.Red, 0, 0, W, 4f);
                var tagT = UiTheme.Txt(top, "TagT", "OPERATIONS", UiTheme.Role.Tag, 18f, 0, 0, 170f, 28f, TextAlignmentOptions.Midline);
                var tagBg = UiTheme.Img(top, "Tag", UiTheme.Amber, pad, 30f, 160f, 28f);
                tagT.transform.SetParent(tagBg.transform, false); UiTheme.TopLeft(tagT.rectTransform, 0, 0, 160f, 28f);
                UiTheme.Txt(top, "Title", "CREW & OPS", UiTheme.Role.Title, 52f, pad, 66f, W - 2 * pad, 56f);

                float vy = 138f;
                var view = UiTheme.NewRect("HU_View", top); UiTheme.TopLeft(view, 0, vy, W, H - vy);
                var vimg = view.gameObject.AddComponent<Image>(); vimg.color = Color.white; vimg.raycastTarget = true;
                view.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                _contentRt = UiTheme.NewRect("Content", view);
                _contentRt.anchorMin = new Vector2(0, 1); _contentRt.anchorMax = new Vector2(0, 1); _contentRt.pivot = new Vector2(0, 1);
                _content = _contentRt;
                var sr = view.gameObject.AddComponent<ScrollRect>();
                sr.content = _contentRt; sr.viewport = view; sr.horizontal = false; sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 40f; sr.inertia = true;

                Refresh();
                Log.Msg("CrewOpsApp UI built");
            }
            catch (Exception e) { Log.Err("CrewOpsApp.OnCreatedUI", e); }
        }

        internal void Refresh()
        {
            if (_content == null) return;
            for (int i = _content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_content.GetChild(i).gameObject);
            float W = 655f, pad = 32f, rw = W - 2 * pad, y = 8f;

            // Section 1: Crew Hiring
            UiTheme.Img(_content, "Sec1", UiTheme.Red, pad, y + 6f, 4f, 24f);
            UiTheme.Txt(_content, "Sec1T", "SPECIALIST CREW", UiTheme.Role.Heading, 24f, pad + 14f, y, rw - 20f, 34f);
            y += 42f;
            foreach (var sp in CrewHiring.Specs)
            {
                var roleSpec = sp;
                bool hired = CrewHiring.IsHired(roleSpec.Key);
                int loy = CrewHiring.LoyaltyOf(roleSpec.Key);
                UiTheme.Img(_content, "Bg_" + roleSpec.Key, UiTheme.H("16181C"), pad, y, rw, 152f);
                UiTheme.Img(_content, "Bar_" + roleSpec.Key, hired ? UiTheme.Money : UiTheme.Edge, pad, y, 4f, 152f);
                UiTheme.Txt(_content, "N_" + roleSpec.Key, roleSpec.Name, UiTheme.Role.Body, 25f, pad + 16f, y + 10f, 350f, 32f);
                UiTheme.Txt(_content, "S_" + roleSpec.Key, hired ? $"LOYALTY {loy}% · ${roleSpec.Wage}/D" : $"HIRE ${roleSpec.HireCost} · ${roleSpec.Wage}/D", UiTheme.Role.Caption, 17f, pad + rw - 230f, y + 14f, 214f, 24f, TextAlignmentOptions.TopRight).color = hired ? UiTheme.Money : UiTheme.Amber;
                UiTheme.Txt(_content, "D_" + roleSpec.Key, roleSpec.Desc, UiTheme.Role.Muted, 17f, pad + 16f, y + 46f, rw - 32f, 44f).enableWordWrapping = true;

                if (!hired)
                    ModSettingsApp.MakeBtn(_content, "Hire_" + roleSpec.Key, $"HIRE (${roleSpec.HireCost})", UiTheme.Red, UiTheme.Red2, pad + 16f, y + 98f, 200f, 40f, () => CrewHiring.Hire(roleSpec.Key));
                else
                {
                    ModSettingsApp.MakeBtn(_content, "Pay_" + roleSpec.Key, "BONUS $100", UiTheme.H("262930"), UiTheme.Edge, pad + 16f, y + 98f, 160f, 40f, () => CrewHiring.PayBonus(roleSpec.Key));
                    ModSettingsApp.MakeBtn(_content, "Fire_" + roleSpec.Key, "FIRE", UiTheme.H("34181A"), UiTheme.Red, pad + 190f, y + 98f, 120f, 40f, () => CrewHiring.Fire(roleSpec.Key));
                }
                y += 164f;
            }

            // Section 2: Burner Phone status & cooldown
            y += 6f;
            UiTheme.Img(_content, "Sec2", UiTheme.Red, pad, y + 6f, 4f, 24f);
            UiTheme.Txt(_content, "Sec2T", "BURNER PHONE LINE", UiTheme.Role.Heading, 24f, pad + 14f, y, rw - 20f, 34f);
            y += 42f;
            int cd = BurnerPhone.CooldownRemaining;
            UiTheme.Img(_content, "BurnBg", UiTheme.H("16181C"), pad, y, rw, 118f);
            UiTheme.Txt(_content, "BurnS", cd > 0 ? $"Cooldown: {cd}h remaining" : "Status: Ready to burn (Oscar's Store $450)", UiTheme.Role.Body, 22f, pad + 16f, y + 12f, rw - 32f, 32f).color = cd > 0 ? UiTheme.Amber : UiTheme.Paper;
            UiTheme.Txt(_content, "BurnL", string.IsNullOrEmpty(BurnerPhone.LostSummary) ? "Cuts -22 Case File, drops 2-3 contacts temporarily." : $"Last dropped contacts: {BurnerPhone.LostSummary}", UiTheme.Role.Muted, 17f, pad + 16f, y + 48f, rw - 32f, 54f).enableWordWrapping = true;
            y += 130f;

            // Section 3: Raid-Proof Safe Stash
            UiTheme.Img(_content, "Sec3", UiTheme.Red, pad, y + 6f, 4f, 24f);
            UiTheme.Txt(_content, "Sec3T", "SAFE DROP STASH", UiTheme.Role.Heading, 24f, pad + 14f, y, rw - 20f, 34f);
            y += 42f;
            UiTheme.Img(_content, "StBg", UiTheme.H("16181C"), pad, y, rw, 124f);
            UiTheme.Txt(_content, "StVal", $"Stored (Raid-Immune): {Stashes.SafeUnits}x {Stashes.SafeItem}", UiTheme.Role.Body, 22f, pad + 16f, y + 14f, rw - 32f, 32f);
            ModSettingsApp.MakeBtn(_content, "StTake", "CLAIM TO BAG", UiTheme.H("262930"), UiTheme.Edge, pad + 16f, y + 66f, 200f, 42f, () => { Stashes.TakeSafe(); Refresh(); });
            ModSettingsApp.MakeBtn(_content, "StStore", "STORE HELD (UP TO 5)", UiTheme.H("262930"), UiTheme.Edge, pad + 230f, y + 66f, 330f, 42f, () =>
            {
                var item = PlayerSingleton<PlayerInventory>.Instance?.EquippedItem;
                if (item?.TryCast<ProductItemInstance>() == null) { FeatureUtil.Notify("Hold a Product", "Equip the product you want to store."); return; }
                Stashes.HideSafe(item.ID, Mathf.Min(5, item.Quantity)); Refresh();
            });
            y += 140f;

            _contentRt.sizeDelta = new Vector2(W, y + 16f);
        }

        internal static void DebugOpen()
        {
            var ph = Il2CppScheduleOne.UI.Phone.Phone.Instance; if (ph == null) return;
            ph.SetIsOpen(true);
            PhoneStyle.Schedule(1.2f, () => { if (Inst == null) return; Inst.OpenApp(); Inst.Refresh(); });
        }
    }
}
