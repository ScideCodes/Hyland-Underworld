using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.Economy;
using S1API.Console;
using UnityEngine;
using GamePlayer = Il2CppScheduleOne.PlayerScripts.Player;

namespace HylandUnderworld
{
    /// <summary>
    /// Feature 6: Expanded Overdose & Co-op Revive + Customer NPC Overdoses.
    /// - Stacked uppers (crack + pcp) also climb DrugNeeds OverdoseRisk.
    /// - In co-op, lethal collapse enters a 18s Downed window where a teammate can revive via Narcan / command / proximity;
    ///   in solo (or when timer expires), flows straight into stock death/hospital.
    /// - Selling lethal/high-risk custom mixes to NPCs can cause customer overdoses (+Case File, relationship hit, medical alert).
    /// </summary>
    internal static class Overdose
    {
        internal static bool PlayerDowned { get; private set; }
        internal static float DownedLeft { get; private set; }
        private sealed class Down { internal string Token; internal float Until; }
        private static readonly Dictionary<string, Down> DownPlayers = new();
        private static string _downToken = "";
        private static float _nextReport;
        private static bool _applyingRevive;
        private static bool _reportedLocalDown, _reportedStates;
        private static readonly HashSet<string> RevivedTokens = new();

        internal static void Init()
        {
            Net.On("od.down", (from, payload) =>
            {
                if (!Net.IsHost || !Net.Coop || !Core.WorldLoaded) return;
                var f = payload.Split('|');
                if (f.Length != 3 || !float.TryParse(f[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float left)) return;
                // PlayerCode is the Steam ID in a real lobby. Never let a peer report another player's collapse.
                if (f[0] != from.ToString() || !Places.Players().Any(p => p.PlayerCode == f[0])) return;
                AcceptDown(f[0], f[1], left);
            });
            Net.On("od.states", (from, payload) =>
            {
                if (!JobsRaidsSync.FromHost(from)) return;
                DownPlayers.Clear(); // The host sends a complete current roster, including an empty clear.
                foreach (var line in payload.Split('\n'))
                {
                    var f = line.Split('|');
                    if (f.Length == 3 && float.TryParse(f[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float left)) AcceptDown(f[0], f[1], left);
                }
            });
            Net.On("od.revive", (from, payload) =>
            {
                if (!Net.IsHost || !Net.Coop || !Core.WorldLoaded) return;
                var f = payload.Split('|');
                if (f.Length == 3 && f[0] == from.ToString()) TryReviveOther(f[0], f[1], f[2]);
            });
            Net.On("od.revived", (from, payload) =>
            {
                if (!JobsRaidsSync.FromHost(from)) return;
                var f = payload.Split('|');
                if (f.Length != 2) return;
                DownPlayers.Remove(f[0]);
                if (GamePlayer.Local?.PlayerCode == f[0] && PlayerDowned && _downToken == f[1]) RevivePlayer();
            });
        }

        private static void AcceptDown(string code, string token, float left)
        {
            if (left <= 0f)
            {
                if (Guid.TryParseExact(token, "N", out _)) RevivedTokens.Add(token);
                if (!DownPlayers.TryGetValue(code, out var current) || current.Token == token) DownPlayers.Remove(code);
                return;
            }
            if (!Guid.TryParseExact(token, "N", out _)) return;
            if (RevivedTokens.Contains(token)) return;
            DownPlayers[code] = new Down { Token = token, Until = Time.realtimeSinceStartup + Mathf.Clamp(left, 0f, 18f) };
        }

        private static string NearbyDown()
        {
            var local = GamePlayer.Local; if (local == null) return null;
            return Places.Players().Where(p => p != local && DownPlayers.TryGetValue(p.PlayerCode, out var d) && d.Until > Time.realtimeSinceStartup && Vector3.Distance(local.transform.position, p.transform.position) <= 4.5f)
                .OrderBy(p => Vector3.Distance(local.transform.position, p.transform.position)).FirstOrDefault()?.PlayerCode;
        }

        private static bool TryReviveOther(string rescuerCode, string targetCode, string token)
        {
            var rescuer = Places.Players().FirstOrDefault(p => p.PlayerCode == rescuerCode);
            var target = Places.Players().FirstOrDefault(p => p.PlayerCode == targetCode);
            if (rescuer == null || target == null || rescuer == target || !DownPlayers.TryGetValue(targetCode, out var down) || down.Token != token || down.Until <= Time.realtimeSinceStartup || Vector3.Distance(rescuer.transform.position, target.transform.position) > 4.5f) return false;
            DownPlayers.Remove(targetCode);
            RevivedTokens.Add(token);
            if (target.IsLocalPlayer && PlayerDowned && _downToken == token) RevivePlayer();
            Net.Send("od.revived", targetCode + "|" + token);
            Log.Msg($"Overdose: host validated Narcan revive {rescuerCode} -> {targetCode} token={token}");
            return true;
        }

        // Called only after an actual Narcan item was used (the consumable's own sequence removes one item).
        internal static void OnNarcanUsed()
        {
            if (_applyingRevive) return;
            if (PlayerDowned) { ClearLocalDown(); Log.Msg("Overdose: Narcan ended local downed window"); return; }
            string code = NearbyDown();
            if (code == null || !DownPlayers.TryGetValue(code, out var down)) return;
            string rescuer = GamePlayer.Local?.PlayerCode;
            if (Net.IsHost) TryReviveOther(rescuer, code, down.Token);
            else Net.Send("od.revive", rescuer + "|" + code + "|" + down.Token);
        }

        private static void ClearLocalDown()
        {
            string code = GamePlayer.Local?.PlayerCode;
            if (!string.IsNullOrEmpty(_downToken)) RevivedTokens.Add(_downToken);
            if (!string.IsNullOrEmpty(code))
            {
                DownPlayers.Remove(code);
                if (Net.Coop && !Net.IsHost && (PlayerDowned || _reportedLocalDown))
                    Net.Send("od.down", code + "|" + _downToken + "|0.00");
            }
            PlayerDowned = false; DownedLeft = 0f; _downToken = ""; _reportedLocalDown = false;
            if (Net.Coop && Net.IsHost) SendStates();
        }

        private static void SendStates()
        {
            bool active = DownPlayers.Count > 0;
            if (active || _reportedStates)
                Net.Send("od.states", string.Join("\n", DownPlayers.Select(p => p.Key + "|" + p.Value.Token + "|" + Mathf.Max(0f, p.Value.Until - Time.realtimeSinceStartup).ToString("F2", System.Globalization.CultureInfo.InvariantCulture))));
            _reportedStates = active;
        }

        internal static void ResetRuntime() { PlayerDowned = false; DownedLeft = 0f; _downToken = ""; DownPlayers.Clear(); RevivedTokens.Clear(); _nextReport = 0f; _applyingRevive = false; _reportedLocalDown = false; _reportedStates = false; }

        internal static void Tick()
        {
            if (!Core.WorldLoaded) { ResetRuntime(); return; }
            if (GamePlayer.Local?.Health?.IsAlive == false)
            {
                if (PlayerDowned || _reportedLocalDown) ClearLocalDown();
                return;
            }
            if (Net.Coop && Time.realtimeSinceStartup >= _nextReport)
            {
                _nextReport = Time.realtimeSinceStartup + 1f;
                string code = GamePlayer.Local?.PlayerCode;
                if (PlayerDowned && string.IsNullOrEmpty(_downToken)) _downToken = Guid.NewGuid().ToString("N");
                foreach (var key in DownPlayers.Where(p => p.Value.Until <= Time.realtimeSinceStartup || !Places.Players().Any(player => player.PlayerCode == p.Key)).Select(p=>p.Key).ToArray()) DownPlayers.Remove(key);
                if (!string.IsNullOrEmpty(code) && PlayerDowned)
                {
                    if (Net.IsHost) AcceptDown(code, _downToken, DownedLeft);
                    else Net.Send("od.down", code + "|" + _downToken + "|" + DownedLeft.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
                    _reportedLocalDown = true;
                }
                if (Net.IsHost) SendStates();
            }
            float dt = Time.deltaTime;
            if (dt <= 0f || dt > 0.5f) dt = 0.016f;

            if (PlayerDowned)
            {
                DownedLeft -= dt;
                DrugNeeds.SetDownedOverlay(Mathf.Clamp01(1f - DownedLeft / 18f), $"OVERDOSED — REVIVE WINDOW {Mathf.CeilToInt(Mathf.Max(0, DownedLeft))}S");
                if (DownedLeft <= 0f)
                {
                    ClearLocalDown();
                    Log.Msg("Overdose: revive window expired -> hospital flow");
                    DrugNeeds.ForceDeathNow("overdose (unrevived)");
                }
            }
        }

        internal static bool HandlePlayerCollapse(string reason)
        {
            if (PlayerDowned) return true;
            if (Net.Coop && Places.Players().Count() > 1)
            {
                PlayerDowned = true;
                DownedLeft = 18f;
                FeatureUtil.Text($"ALERT: Teammate collapsed from {reason}! Revive with Narcan or hu_od revive within 18s.");
                FeatureUtil.Notify("Player Overdosed", "Wait for teammate Narcan/revive (18s).");
                Log.Msg($"Overdose: co-op downed state started ({reason}, 18s window)");
                return true;
            }
            return false; // Solo falls straight through to DrugNeeds stock death/hospital flow
        }

        internal static void RevivePlayer()
        {
            ClearLocalDown();
            _applyingRevive = true;
            try { DrugNeeds.ApplyConsumable("narcan"); }
            finally { _applyingRevive = false; }
            Log.Msg("Overdose: player revived from OD collapse");
        }

        internal static void OnCustomerDeal(Customer c)
        {
            if (!Net.IsHost || c?.NPC == null) return;
            // Risk rises with customer addiction + hard difficulty + toxic/lethal mixes
            float risk = (c.CurrentAddiction * 0.08f + (ModSettings.NeedsDifficulty == 2 ? 0.04f : 0.015f)) * ModSettings.DifficultyScale;
            var prod = c.CurrentContract?.ProductList?.entries?.Count > 0
                ? Il2CppScheduleOne.Registry.GetItem(c.CurrentContract.ProductList.entries[0].ProductID)?.TryCast<Il2CppScheduleOne.Product.ProductDefinition>()
                : null;
            bool custom = prod != null && LabDemand.DrugOf(prod.ID) != null;
            bool toxic = prod?.Properties?.ToArray().Any(p => p != null && (p.Name.Contains("Lethal",StringComparison.OrdinalIgnoreCase) || p.Name.Contains("Toxic",StringComparison.OrdinalIgnoreCase))) == true;
            if(!custom && !toxic) return;
            if (prod?.Properties != null)
                for (int i = 0; i < prod.Properties.Count; i++)
                {
                    string pn = prod.Properties[i]?.Name ?? "";
                    if (pn.IndexOf("Lethal", StringComparison.OrdinalIgnoreCase) >= 0 || pn.IndexOf("Toxic", StringComparison.OrdinalIgnoreCase) >= 0)
                        risk += 0.22f;
                }
            if (Variants.Rng("OD.cust." + StoryState.GetInt("SE_Clock") + c.NPC.ID).NextDouble() < risk)
                TriggerCustomerOd(c);
        }

        internal static void TriggerCustomerOd(Customer c)
        {
            if (!Net.IsHost || c?.NPC == null) return;
            string cname = GameNpcs.FullName(c.NPC);
            StoryState.SetInt("OD_NpcCount", StoryState.GetInt("OD_NpcCount") + 1);
            CaseFileSystem.Add(8, "customer OD " + cname);
            FeatureUtil.Notify("Customer Overdose", $"{cname} rushed to ER after your batch! Case File +8.");
            FeatureUtil.Text($"Emergency dispatch logged: {cname} overdosed on street product. Heat just spiked (+8 Case File).");
            Log.Msg($"Overdose: NPC customer '{c.NPC.ID}' ({cname}) overdosed -> CaseFile +8 (total ODs={StoryState.GetInt("OD_NpcCount")})");
        }

        internal static void Command(List<string> args)
        {
            string a = args != null && args.Count > 0 ? args[0].ToLowerInvariant() : "status";
            switch (a)
            {
                case "player":
                    DrugNeeds.DebugCmd(new List<string> { "od" });
                    break;
                case "upper":
                    DrugFx.Start("crack", 90f); DrugFx.Start("pcp", 90f); DrugFx.Start("crack", 90f);
                    DrugNeeds.AddUpperOverdosePressure(0.95f);
                    break;
                case "collapse":
                    PlayerDowned = true; DownedLeft = 18f;
                    Log.Msg("Overdose: forced 18s downed state for test");
                    break;
                case "revive":
                    if (!PlayerDowned && NearbyDown() != null)
                    {
                        if (FeatureTransactions.Take("hyland:narcan", 1)) OnNarcanUsed();
                        else FeatureUtil.Notify("Need Narcan", "Bring Narcan Spray within 4.5m of your teammate.");
                    }
                    else RevivePlayer();
                    break;
                case "npc":
                    Customer cust = args != null && args.Count > 1
                        ? Customer.UnlockedCustomers.ToArray().FirstOrDefault(x => x?.NPC?.ID == args[1])
                        : Customer.UnlockedCustomers.ToArray().FirstOrDefault();
                    if (cust != null) TriggerCustomerOd(cust);
                    else Log.Msg("Overdose: no unlocked customer for npc test");
                    break;
                case "clear":
                    ResetRuntime();
                    DrugNeeds.DebugCmd(new List<string> { "clear" });
                    break;
            }
            Log.Msg($"Overdose: downed={PlayerDowned} left={DownedLeft:F1}s risk={DrugNeeds.OverdoseRisk:F2} npcODs={StoryState.GetInt("OD_NpcCount")}");
        }
    }

    public sealed class HuOdCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_od";
        public override string CommandDescription => "Overdose & revive: hu_od [status|player|upper|collapse|revive|npc|clear]";
        public override string ExampleUsage => "hu_od npc";
        public override void ExecuteCommand(List<string> args)
        {
            try { Overdose.Command(args); }
            catch (Exception e) { Log.Err("hu_od", e); }
        }
    }
}
