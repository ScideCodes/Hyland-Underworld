using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Quests;
using S1API.Console;

namespace HylandUnderworld
{
    /// <summary>Test-only helpers (hu_dt): real mixing station mix, stock listing + contract counts, chemistry bottle, quest waypoints.</summary>
    internal static class DebugTests
    {
        static readonly Dictionary<string, int> ContractCounts = new();
        static bool _hooked; static HashSet<string> _snap;

        static void Hook()
        {
            if (_hooked) return; _hooked = true;
            try
            {
                var h = new HarmonyLib.Harmony("hu.debugtests");
                var m = AccessTools.DeclaredMethod(typeof(Customer), "TryGenerateContract", new[] { typeof(Dealer) });
                h.Patch(m, postfix: new HarmonyMethod(typeof(DebugTests), nameof(ContractPostfix)));
                Log.Msg("DT: contract counter hooked");
            }
            catch (Exception e) { Log.Err("DT.Hook", e); }
        }

        static void ContractPostfix(Customer __instance, ContractInfo __result)
        {
            try
            {
                var entries = __result?.Products?.entries; if (entries == null) return;
                for (int i = 0; i < entries.Count; i++)
                {
                    var en = entries[i]; if (en == null) continue;
                    ContractCounts[en.ProductID] = (ContractCounts.TryGetValue(en.ProductID, out var c) ? c : 0) + 1;
                    Log.Msg($"DT contract customer={__instance.gameObject.name} product={en.ProductID} qty={en.Quantity}");
                }
            }
            catch { }
        }

        static ItemInstance Make(string id, int q)
        {
            var def = Il2CppScheduleOne.Registry.GetItem(id) ?? Il2CppScheduleOne.Registry.GetItem("hyland:" + id) ?? Il2CppScheduleOne.Registry.GetItem("hyland:products/" + id);
            def ??= UnityEngine.Resources.FindObjectsOfTypeAll<ItemDefinition>().FirstOrDefault(d => d.Name.Equals(id.Replace('_',' '), StringComparison.OrdinalIgnoreCase));
            return def?.GetDefaultInstance(q);
        }

        static T Nearest<T>() where T : Component
        {
            var me = Il2CppScheduleOne.PlayerScripts.Player.Local.transform.position;
            T best = null; float bd = float.MaxValue;
            foreach (var s in UnityEngine.Object.FindObjectsOfType<T>())
            { float d = Vector3.Distance(me, s.transform.position); if (d < bd) { bd = d; best = s; } }
            return best;
        }

        internal static void Run(List<string> a)
        {
            string cmd = a.Count > 0 ? a[0] : "";
            switch (cmd)
            {
                case "hook": Hook(); break;
                case "actor":
                {
                    var role = a.Count > 1 ? a[1] : "vince";
                    var actor = Actors.Get(role);
                    var npc = actor?.gameObject.GetComponent<Il2CppScheduleOne.NPCs.NPC>();
                    if (npc?.Avatar == null) { Log.Msg("DT actor unavailable " + role); break; }
                    bool onMesh = UnityEngine.AI.NavMesh.SamplePosition(npc.transform.position, out var hit, .5f, UnityEngine.AI.NavMesh.AllAreas);
                    Log.Msg($"DT actor {role}: navSurfaceWithinHalfMetre={onMesh} playerHealth={Il2CppScheduleOne.PlayerScripts.Player.Local?.Health?.CurrentHealth}");
                    HuBodyCommand.Shot(npc.Avatar, "ft_actor_" + role);
                    break;
                }
                case "counts": Log.Msg("DT counts: " + (ContractCounts.Count == 0 ? "(none)" : string.Join(", ", ContractCounts.OrderBy(k => k.Key).Select(k => k.Key + "=" + k.Value)))); break;
                case "delist":
                    foreach (var id in a.Skip(1))
                    {
                        NetworkSingleton<ProductManager>.Instance.SetProductListed(id, false);
                        Log.Msg($"DT delisted {id}: listed={ProductManager.ListedProducts.ToArray().Any(p => p.ID == id)}");
                    }
                    break;
                case "list":
                    Hook();
                    foreach (var id in a.Skip(1))
                    {
                        var pm = NetworkSingleton<ProductManager>.Instance;
                        pm.DiscoverProduct(id); pm.SetProductListed(id, true);
                        Log.Msg($"DT listed {id}: listed={ProductManager.ListedProducts.ToArray().Any(p => p.ID == id)}");
                    }
                    Log.Msg("DT listed products: " + string.Join(", ", ProductManager.ListedProducts.ToArray().Select(p => p.ID)));
                    break;
                case "stations":
                {
                    foreach (var id in new[] { "mixingstation", "chemistrystation" })
                    {
                        var definition = Il2CppScheduleOne.Registry.GetItem(id)?.TryCast<Il2CppScheduleOne.ItemFramework.BuildableItemDefinition>();
                        Log.Msg($"DT station definition {id} built={definition?.BuiltItem?.name} prefab={definition?.BuiltItem?.NetworkObject?.PrefabId}");
                    }
                    foreach (var item in UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.EntityFramework.GridItem>(true))
                        if (item.ItemInstance?.ID == "mixingstation" || item.ItemInstance?.ID == "chemistrystation")
                            Log.Msg($"DT station instance item={item.ItemInstance.ID} object={item.NetworkObject?.ObjectId} prefab={item.NetworkObject?.PrefabId} active={item.gameObject.activeInHierarchy} mixing={item.GetComponent<MixingStation>() != null} chemistry={item.GetComponent<ChemistryStation>() != null}");
                    foreach (var s in UnityEngine.Object.FindObjectsOfType<MixingStation>())
                        Log.Msg($"DT mixing station {s.GetType().Name} '{s.name}' at {s.transform.position} product={s.ProductSlot?.ItemInstance?.ID} mixer={s.MixerSlot?.ItemInstance?.ID} out={s.OutputSlot?.ItemInstance?.ID} mixTimePerItem={s.MixTimePerItem} max={s.MaxMixQuantity}");
                    foreach (var s in UnityEngine.Object.FindObjectsOfType<ChemistryStation>())
                        Log.Msg($"DT chemistry station '{s.name}' id={s.ItemInstance?.ID} at {s.transform.position}");
                    break;
                }
                case "tpstation":
                {
                    var s = Nearest<MixingStation>(); if (s == null) { Log.Msg("DT no mixing station"); break; }
                    Places.Teleport(s.transform.position + s.transform.forward * -1.5f + Vector3.up * 0.3f); Log.Msg("DT teleported near mixing station");
                    break;
                }
                case "tpchem":
                {
                    var s = Nearest<ChemistryStation>(); if (s == null) { Log.Msg("DT no chemistry station"); break; }
                    Places.Teleport(s.transform.position + s.transform.forward * -1.5f + Vector3.up * 0.3f); Log.Msg("DT teleported near chemistry station");
                    break;
                }
                case "mix":
                {
                    if (a.Count < 3) { Log.Msg("hu_dt mix <productId> <mixerId> [qty]"); break; }
                    int q = a.Count > 3 && int.TryParse(a[3], out var qq) ? qq : 5;
                    var s = Nearest<MixingStation>(); if (s == null) { Log.Msg("DT no mixing station in world"); break; }
                    var prod = Make(a[1], q); var mixer = Make(a[2], q);
                    if (prod == null || mixer == null) { Log.Msg($"DT unknown item product={prod != null} mixer={mixer != null}"); break; }
                    s.ProductSlot.ClearStoredInstance(true); s.MixerSlot.ClearStoredInstance(true); s.OutputSlot.ClearStoredInstance(true);
                    s.ProductSlot.InsertItem(prod); s.MixerSlot.InsertItem(mixer);
                    Log.Msg($"DT slots filled: product={s.ProductSlot.ItemInstance?.ID} x{s.ProductSlot.Quantity} mixer={s.MixerSlot.ItemInstance?.ID} x{s.MixerSlot.Quantity} canStart={s.CanStartMix()}");
                    var pi = prod.TryCast<QualityItemInstance>();
                    var op = new MixOperation(prod.ID, pi != null ? pi.Quality : EQuality.Standard, mixer.ID, q);
                    s.ProductSlot.ChangeQuantity(-q); s.MixerSlot.ChangeQuantity(-q);
                    s.SendMixingOperation(op, s.MixTimePerItem * q);
                    Log.Msg($"DT mix started: {a[1]}+{a[2]} x{q} time={s.MixTimePerItem * q} op={s.CurrentMixOperation?.ProductID}");
                    break;
                }
                case "mixui":
                {
                    var s = Nearest<MixingStation>(); var ui = Singleton<Il2CppScheduleOne.UI.Stations.MixingStationInterface>.Instance;
                    if (s == null || ui == null) { Log.Msg("DT no station/interface"); break; }
                    ui.Open(s); Log.Msg("DT mixing interface opened");
                    break;
                }
                case "mixbegin":
                {
                    var ui = Singleton<Il2CppScheduleOne.UI.Stations.MixingStationInterface>.Instance;
                    Log.Msg($"DT begin button interactable={ui.BeginButton?.interactable} instr='{ui.InstructionLabel?.text}'");
                    ui.BeginButtonPressed();
                    var s = ui.Station; Log.Msg($"DT after begin: op={s?.CurrentMixOperation?.ProductID} time={s?.CurrentMixTime} done={s?.IsMixingDone}");
                    break;
                }
                case "mixclose":
                    var currentTask=Singleton<Il2CppScheduleOne.PlayerTasks.TaskManager>.Instance?.CurrentTask;
                    if(currentTask != null) currentTask.CancelTask();
                    var mixingUi=Singleton<Il2CppScheduleOne.UI.Stations.MixingStationInterface>.Instance;
                    if(mixingUi?.Station!=null) mixingUi.Close();
                    var chemUi=Singleton<Il2CppScheduleOne.UI.Stations.ChemistryStationInterface>.Instance;
                    if(chemUi?.ChemistryStation!=null) chemUi.Close();
                    Log.Msg("DT station interface closed"); break;
                case "fill":
                {
                    if (a.Count < 3) break;
                    int q = a.Count > 3 && int.TryParse(a[3], out var qq) ? qq : 5;
                    var s = Nearest<MixingStation>(); var prod = Make(a[1], q); var mixer = Make(a[2], q);
                    if (s == null || prod == null || mixer == null) { Log.Msg("DT fill failed"); break; }
                    s.ProductSlot.ClearStoredInstance(true); s.MixerSlot.ClearStoredInstance(true); s.OutputSlot.ClearStoredInstance(true);
                    s.ProductSlot.InsertItem(prod); s.MixerSlot.InsertItem(mixer);
                    Log.Msg($"DT filled {prod.ID} x{q} + {mixer.ID} x{q}");
                    break;
                }
                case "snap":
                    _snap = new HashSet<string>(NetworkSingleton<ProductManager>.Instance.AllProducts.ToArray().Select(p => p.ID)); Log.Msg($"DT snap {_snap.Count} products"); break;
                case "diff":
                {
                    var pm = NetworkSingleton<ProductManager>.Instance;
                    foreach (var p in pm.AllProducts.ToArray().Where(p => _snap == null || !_snap.Contains(p.ID)))
                    {
                        pm.DiscoverProduct(p.ID); pm.SetProductListed(p.ID, true);
                        Log.Msg($"DT new product {p.ID} '{p.Name}' props={string.Join("/", p.Properties.ToArray().Select(x => x.Name))} price={p.BasePrice} listed={ProductManager.ListedProducts.Contains(p)}");
                    }
                    break;
                }
                case "mixtime":
                {
                    var s = Nearest<MixingStation>(); if (s == null) break;
                    int m = a.Count > 1 && int.TryParse(a[1], out var mm) ? mm : 600;
                    s.OnTimePass(m);
                    Log.Msg($"DT mix state: op={s.CurrentMixOperation?.ProductID} time={s.CurrentMixTime} done={s.IsMixingDone} out={s.OutputSlot?.ItemInstance?.ID} x{s.OutputSlot?.Quantity}");
                    break;
                }
                case "mixout":
                {
                    var s = Nearest<MixingStation>(); if (s == null) break;
                    Log.Msg($"DT mix output: op={s.CurrentMixOperation?.ProductID} done={s.IsMixingDone} out={s.OutputSlot?.ItemInstance?.ID} x{s.OutputSlot?.Quantity} namingOpen={Il2CppScheduleOne.UI.NewMixScreen.Instance?.IsOpen}");
                    break;
                }
                case "mixverify":
                {
                    var item=Nearest<MixingStation>()?.OutputSlot?.ItemInstance;
                    string family=DrugFx.DrugOf(item?.ID);
                    if (item == null || a.Count < 2 || family != a[1]) throw new InvalidOperationException("Completed mix family mismatch: " + item?.ID + " -> " + family);
                    Log.Msg($"DT verified completed mix {item.ID} family={family} quantity={item.Quantity}");
                    new HuIconsCommand().ExecuteCommand(new List<string>{item.ID});
                    var inventory=PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance;
                    var slots=inventory?.GetAllInventorySlots();
                    if (slots != null && slots.Count > 3) { slots[3].ClearStoredInstance(false); slots[3].InsertItem(item.GetCopy(1)); }
                    break;
                }
                case "restoredmix":
                {
                    string id=a.Count>1?a[1]:"";
                    var product=Il2CppScheduleOne.Registry.GetItem(id)?.TryCast<ProductDefinition>();
                    bool packaging=product?.ValidPackaging?.ToArray().Any(p=>p!=null && p.ID=="baggie")==true;
                    if(product==null || DrugFx.DrugOf(id)==null || !packaging) throw new InvalidOperationException("Restored mix lost family or baggie packaging: "+id);
                    Log.Msg($"DT restored mix PASS id={id} family={DrugFx.DrugOf(id)} validBaggie={packaging} price={product.Price} effects={string.Join(",",product.Properties.ToArray().Select(p=>p.Name))}");
                    break;
                }
                case "mixfinish":
                {
                    var s = Nearest<MixingStation>(); if (s == null) break;
                    try { s.MixingDone_Networked(); } catch (Exception e) { Log.Err("DT MixingDone_Networked", e); }
                    try { s.TryCreateOutputItems(); } catch (Exception e) { Log.Err("DT TryCreateOutputItems", e); }
                    var ui = Singleton<Il2CppScheduleOne.UI.Stations.MixingStationInterface>.Instance;
                    if (s.DiscoveryBox?.currentMix != null) s.DiscoveryBox.Interacted();
                    else if (ui?.Station == s) ui.CheckForUnknownMix();
                    Log.Msg($"DT mix finish: op={s.CurrentMixOperation?.ProductID} out={s.OutputSlot?.ItemInstance?.ID} x{s.OutputSlot?.Quantity} namingOpen={Il2CppScheduleOne.UI.NewMixScreen.Instance?.IsOpen}");
                    break;
                }
                case "confirm":
                {
                    var scr = Il2CppScheduleOne.UI.NewMixScreen.Instance;
                    if (scr == null || !scr.IsOpen) { Log.Msg("DT naming screen not open"); break; }
                    Log.Msg($"DT naming text='{scr.nameInputField?.text}' interactable={scr.nameInputField?.interactable}");
                    if(a.Count>1 && scr.nameInputField?.interactable==true) scr.nameInputField.text=a[1].Replace('_',' ');
                    scr.ConfirmButtonClicked();
                    Log.Msg("DT naming confirmed");
                    break;
                }
                case "newproducts":
                {
                    foreach (var p in NetworkSingleton<ProductManager>.Instance.AllProducts.ToArray().Where(p => p.ID.Contains(":") || p.Name.Contains(" ")).Take(60))
                        Log.Msg($"DT product {p.ID} '{p.Name}' listed={ProductManager.ListedProducts.Contains(p)} props={string.Join("/", p.Properties.ToArray().Select(x => x.Name))}");
                    break;
                }
                case "chem":
                {
                    var s = Nearest<ChemistryStation>(); if (s == null) { Log.Msg("DT no chemistry station"); break; }
                    int slot = 0;
                    foreach (var id in a.Skip(1))
                    {
                        var it = Make(id, 1); if (it == null) { Log.Msg("DT unknown ingredient " + id); continue; }
                        if (slot < s.IngredientSlots.Length) { s.IngredientSlots[slot].ClearStoredInstance(true); s.IngredientSlots[slot].InsertItem(it); Log.Msg($"DT chem slot {slot} = {it.ID}"); slot++; }
                    }
                    var ui = Singleton<Il2CppScheduleOne.UI.Stations.ChemistryStationInterface>.Instance;
                    if (ui != null) { ui.Open(s); Log.Msg("DT chemistry interface opened"); }
                    break;
                }
                case "quests":
                {
                    
                    foreach (var q in Il2CppScheduleOne.Quests.Quest.Quests.ToArray())
                    {
                        if (q == null || q.State != Il2CppScheduleOne.Quests.EQuestState.Active) continue;
                        foreach (var e in q.Entries.ToArray())
                        {
                            if (e == null) continue;
                            var poi = e.PoI;
                            Log.Msg($"DT quest '{q.Title}' entry '{e.EntryTitle}' state={e.state} poi={(poi != null)} poiActive={(poi != null && poi.gameObject.activeInHierarchy)} poiPos={(poi != null ? poi.transform.position.ToString() : "-")} poiLoc={(e.PoILocation != null ? e.PoILocation.position.ToString() : "-")} autoCreate={e.AutoCreatePoI} uiSetup={(poi != null && poi.UISetup)} text='{poi?.MainText}'");
                        }
                    }
                    var cm = Singleton<Il2CppScheduleOne.UI.Compass.CompassManager>.Instance;
                    Log.Msg($"DT compass enabled={cm?.CompassEnabled} elements={cm?.elements?.Count}");
                    break;
                }
                case "phone":
                    Il2CppScheduleOne.UI.Phone.Phone.Instance.SetIsOpen(true); Log.Msg("DT phone open"); break;
                case "map":
                    Il2CppScheduleOne.UI.Phone.Phone.Instance.SetIsOpen(true);
                    Il2CppScheduleOne.UI.Phone.Map.MapApp.Instance?.SetOpen(true); Log.Msg("DT map app opened"); break;
                case "products":
                    Il2CppScheduleOne.UI.Phone.Phone.Instance.SetIsOpen(true);
                    Il2CppScheduleOne.UI.Phone.ProductManagerApp.ProductManagerApp.Instance?.SetOpen(true); Log.Msg("DT products app opened"); break;
                default: Log.Msg("hu_dt hook|list|counts|stations|tpstation|tpchem|mix|mixtime|mixout|mixfinish|confirm|newproducts|chem|quests|phone|map|products"); break;
            }
        }
    }

    public sealed class HuDtCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_dt";
        public override string CommandDescription => "Test helpers (mixing station, stock listing, chem bottle, quest POIs). hu_dt for usage.";
        public override string ExampleUsage => "hu_dt stations";
        public override void ExecuteCommand(List<string> args)
        {
            try { DebugTests.Run(args ?? new List<string>()); } catch (Exception e) { Log.Err("hu_dt", e); }
        }
    }
}

