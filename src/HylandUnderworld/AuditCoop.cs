using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Product;
using Il2CppScheduleOne.Product.Packaging;
using Il2CppScheduleOne.UI.Handover;
using Il2CppScheduleOne.UI.Phone;
using Il2CppScheduleOne.UI.Phone.Messages;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>Disposable-save native UI controls for observed two-client tests.</summary>
    internal static class AuditCoop
    {
        internal static IEnumerator Frame(S1API.Entities.NPC npc, float seconds)
        {
            float end=Time.realtimeSinceStartup+Math.Clamp(seconds,1f,30f), nextLog=0f;
            while (Core.WorldLoaded && npc?.gameObject != null && Time.realtimeSinceStartup < end)
            {
                PlayerSingleton<PlayerCamera>.Instance?.LookAt(npc.Position+Vector3.up*1.35f,.1f);
                if(Time.realtimeSinceStartup >= nextLog) { nextLog=Time.realtimeSinceStartup+1f; Log.Msg($"Audit camera actor={npc.ID} position={npc.Position}"); }
                yield return new WaitForSeconds(.2f);
            }
        }

        private static bool Lab(string id) => id?.StartsWith("hyland:products/") == true;
        private static string Products(Il2CppScheduleOne.Product.ProductList list) => list == null ? "-" : string.Join(",",list.entries.ToArray().Select(e=>$"{e.ProductID}x{e.Quantity}"));

        internal static void CustomerCommand(List<string> args)
        {
            if(Net.IsHost && Il2CppScheduleOne.Persistence.LoadManager.Instance?.ActiveSaveInfo?.SaveSlotNumber!=5)
            { Log.Warn("Audit customer controls require disposable slot5"); return; }
            if(!Net.IsHost && !Net.Coop) return;
            string mode=args.Count>1?args[1]:"status";
            var customers=UnityEngine.Object.FindObjectsOfType<Customer>().Where(c=>c?.NPC != null).OrderBy(c=>c.NPC.ID).ToArray();
            if(mode=="goal")
            {
                if(!Net.IsHost) return;
                string kind=args.Count>2 && args[2]=="cash"?"cash":"deals";
                StoryState.Act=1; StoryState.Act1Started=true; StoryState.Act1Done=false;
                StoryState.SetInt("Act1Beat",1); StoryState.SetInt("Act1Earned",0);
                StoryState.SetString("V_A1.kind",kind); StoryState.SetString("V_A1.cash","1500"); StoryState.SetString("V_A1.deals","12");
                CashSync.Resync(); Act1.OnWorldLoaded();
                Act1Quest.NeedSync=true;
                Log.Msg("Audit setup native-deal goal="+kind+" earned=0 (no deal/cash event synthesized)"); return;
            }
            if(mode=="offer")
            {
                if(!Net.IsHost) return;
                if(args.Count>2)
                {
                    var target=customers.FirstOrDefault(c=>c.NPC.ID==args[2] && c.CurrentContract==null);
                    if(target==null) { Log.Warn("Audit fresh offer target unavailable"); return; }
                    if(target.OfferedContractInfo!=null) target.ExpireOffer();
                    target.ForceDealOffer();
                    Log.Msg($"Audit forced native offer generation customer={target.NPC.ID} products={Products(target.OfferedContractInfo?.Products)}"); return;
                }
                foreach(var candidate in customers.Where(c=>c.CurrentContract==null && Customer.UnlockedCustomers.Contains(c)))
                {
                    var info=candidate.TryGenerateContract(null);
                    if(info?.Products?.entries == null || !info.Products.entries.ToArray().Any(e=>Lab(e.ProductID))) continue;
                    candidate.OfferContract(info);
                    Log.Msg($"Audit native customer offer customer={candidate.NPC.ID} products={Products(info.Products)} payment={info.Payment}"); return;
                }
                Log.Warn("Audit native customer offer: no eligible generated Lab contract"); return;
            }
            bool HasLab(Customer c) => (c.CurrentContract?.ProductList?.entries?.ToArray().Any(e=>Lab(e.ProductID)) ?? false) || (c.OfferedContractInfo?.Products?.entries?.ToArray().Any(e=>Lab(e.ProductID)) ?? false);
            var customer=args.Count>2?customers.FirstOrDefault(c=>c.NPC.ID==args[2]):customers.FirstOrDefault(HasLab);
            if(mode=="status")
            {
                foreach(var c in customers.Where(c=>c.CurrentContract!=null || c.OfferedContractInfo!=null))
                    Log.Msg($"Audit customer={c.NPC.ID} contract={Products(c.CurrentContract?.ProductList)} offer={Products(c.OfferedContractInfo?.Products)} completed={c.CompletedDeliveries}");
                return;
            }
            if(mode=="counter_send")
            {
                var ui=MessagesApp.Instance?.CounterofferInterface;
                if(ui?.IsOpen==true && ui.ConfirmButton?.interactable==true) { ui.ConfirmButton.onClick.Invoke(); Log.Msg("Audit native counteroffer confirm clicked"); }
                else Log.Warn("Audit counteroffer confirm unavailable");
                return;
            }
            if(customer==null) { Log.Warn("Audit customer: no Lab offer/contract available"); return; }
            if(mode=="tp") { Places.Teleport(customer.NPC.transform.position+customer.NPC.transform.forward*3f); return; }
            if(mode=="counter")
            {
                var entry=customer.OfferedContractInfo?.Products?.entries?.ToArray().FirstOrDefault();
                var product=Registry.GetItem(entry?.ProductID)?.TryCast<ProductDefinition>();
                if(product==null) { Log.Warn("Audit customer: no offered product"); return; }
                int wanted=args.Count>3 && int.TryParse(args[3],out int amount)?Math.Clamp(amount,1,10):2;
                OpenConversation(customer); customer.CounterOfferClicked();
                PhoneStyle.Schedule(1f,()=> {
                    var ui=MessagesApp.Instance?.CounterofferInterface;
                    if(ui?.IsOpen != true) { Log.Warn("Audit native counteroffer did not open"); return; }
                    ui.SetProduct(product); ui.ProductAmountInput.text=wanted.ToString(); ui.ChangeQuantity(wanted.ToString()); ui.ApplyFairPrice();
                    Log.Msg($"Audit native counteroffer prepared customer={customer.NPC.ID} product={ui.selectedProduct?.ID} quantity={ui.quantity} input={ui.ProductAmountInput.text} confirm={ui.ConfirmButton?.interactable}");
                });
            }
            else if(mode=="counter_eval" && args.Count>4)
            {
                var entry=customer.OfferedContractInfo?.Products?.entries?.ToArray().FirstOrDefault();
                var product=Registry.GetItem(entry?.ProductID)?.TryCast<ProductDefinition>();
                if(product==null) { Log.Warn("Audit native counter evaluation needs a real offer"); return; }
                bool result=customer.EvaluateCounteroffer(product,int.Parse(args[3]),float.Parse(args[4],System.Globalization.CultureInfo.InvariantCulture));
                Log.Msg($"Audit native counter evaluation customer={customer.NPC.ID} role={(Net.IsHost?"host":"guest")} result={result}");
            }
            else if(mode=="accept")
            {
                var conversation=OpenConversation(customer);
                var response=conversation.currentResponses?.ToArray().FirstOrDefault(r=>
                    (r.label??"").IndexOf("accept",StringComparison.OrdinalIgnoreCase)>=0 || (r.text??"").IndexOf("accept",StringComparison.OrdinalIgnoreCase)>=0);
                if(response==null || !conversation.AreResponsesActive) { Log.Warn("Audit native customer Accept reply unavailable; stale offer data ignored"); return; }
                conversation.ResponseChosen(response,true);
                Log.Msg("Audit native customer Accept reply selected "+customer.NPC.ID);
            }
            else if(mode=="window")
            {
                var selector=MessagesApp.Instance?.DealWindowSelector;
                var button=selector?.buttons?.ToArray().FirstOrDefault(b=>b?.Button?.interactable==true && selector.IsWindowValid(b.WindowType));
                if(selector?.IsOpen!=true || button==null) { Log.Warn("Audit delivery-window button unavailable"); return; }
                button.Clicked();
                Log.Msg("Audit native delivery-window button selected "+button.WindowType);
            }
            else if(mode=="handover")
            {
                if(customer.CurrentContract==null) { Log.Warn("Audit customer has no active contract"); return; }
                Phone.Instance.SetIsOpen(false); customer.CompleteContractDialogueChosen();
                Log.Msg("Audit native handover opened="+HandoverScreen.Instance?.IsOpen+" customer="+customer.NPC.ID);
            }
            else if(mode=="fill")
            {
                var screen=HandoverScreen.Instance; var inv=PlayerSingleton<PlayerInventory>.Instance;
                var entries=customer.CurrentContract?.ProductList?.entries?.ToArray();
                if(screen?.IsOpen!=true || entries==null || entries.Length>screen._customerSlots.Length || screen.GetHandoverItems().Count!=0) { Log.Warn("Audit handover fill unavailable"); return; }
                if(entries.Any(e=>e.Quantity<=0) || entries.GroupBy(e=>e.ProductID).Any(g=>inv.GetAmountOfItem(g.Key)<g.Sum(e=>e.Quantity))) { Log.Warn("Audit handover needs more carried product"); return; }
                var prepared=new List<Il2CppScheduleOne.ItemFramework.ItemInstance>();
                foreach(var entry in entries)
                {
                    var original=inv.GetAllInventorySlots().ToArray().FirstOrDefault(s=>s.ItemInstance?.ID==entry.ProductID && s.Quantity>=entry.Quantity)?.ItemInstance;
                    if(original==null) { Log.Warn("Audit handover requires one carried stack per entry"); return; }
                    var copy=original.GetCopy(entry.Quantity);
                    var product=copy.TryCast<ProductItemInstance>();
                    var bag=Registry.GetItem("baggie")?.TryCast<PackagingDefinition>();
                    if(product!=null && bag!=null) product.SetPackaging(bag); // Explicit disposable-test packaging setup.
                    if(screen._customerSlots[prepared.Count].GetCapacityForItem(copy,true)<entry.Quantity) { Log.Warn("Audit handover slot lacks capacity"); return; }
                    prepared.Add(copy);
                }
                for(int i=0;i<prepared.Count;i++) { inv.RemoveAmountOfItem(prepared[i].ID,(uint)prepared[i].Quantity); screen._customerSlots[i].InsertItem(prepared[i]); }
                screen.HandoverItemsChanged();
                Log.Msg("Audit native handover filled from carried inventory, test baggie packaging; done="+screen._doneButton?.interactable);
            }
            else if(mode=="submit")
            {
                var screen=HandoverScreen.Instance;
                if(screen?.IsOpen==true && screen._doneButton?.interactable==true) { screen.DoneButtonPressed(); Log.Msg("Audit native handover done clicked"); }
                else Log.Warn("Audit handover done unavailable");
            }
        }

        private static Il2CppScheduleOne.Messaging.MSGConversation OpenConversation(Customer customer)
        {
            var conversation=customer.NPC.MSGConversation;
            conversation.EnsureUIExists(); Phone.Instance.SetIsOpen(true); MessagesApp.Instance.SetOpen(true);
            MessagesApp.Instance.SetCurrentConversation(conversation); conversation.SetOpen(true);
            return conversation;
        }
    }
}
