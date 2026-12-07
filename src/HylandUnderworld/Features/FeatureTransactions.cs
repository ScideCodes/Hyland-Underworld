using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.PlayerScripts;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>Guest requests reserve requester resources. The host changes shared state, then returns unused
    /// reserves and rewards to that player. The host's local inventory is never a guest wallet.</summary>
    internal static class FeatureTransactions
    {
        private sealed class Tx
        {
            internal string Id, Action, Item, Wire;
            internal int Qty, Cash, ItemLeft, CashLeft, Credit, Seed;
            internal ulong Host, Sender;
            internal float NextSend;
            internal readonly List<ItemInstance> Reserved = new();
            internal readonly List<(string id, int qty)> Grants = new();
        }
        private static readonly Dictionary<string, Tx> Pending = new();
        private static Tx _remote;
        internal static bool IsRemote => _remote != null;
        internal static Vector3 Position => IsRemote && _remote.Sender != Net.Me ? Places.Players().FirstOrDefault(p=>p.PlayerCode==_remote.Sender.ToString())?.transform.position ?? new Vector3(100000f,100000f,100000f) : Places.PlayerPos();
        private static PlayerInventory Inventory => PlayerSingleton<PlayerInventory>.Instance;
        internal static string ResolveId(string id) => Registry.GetItem(id)?.ID ?? Registry.GetItem("hyland:" + id)?.ID ?? Registry.GetItem("hyland:products/" + id)?.ID;
        internal static float Balance => IsRemote ? _remote.CashLeft : Cash.Balance;
        internal static int Count(string id) => IsRemote ? (_remote.Item == id ? _remote.ItemLeft : 0) : (int)(Inventory?.GetAmountOfItem(id) ?? 0);
        internal static bool CanFit(string id, int qty)
        {
            if (IsRemote) return true; // requester keeps the result queued until there is bag space
            var def = Registry.GetItem(id);
            return qty > 0 && def != null && Inventory != null && Inventory.CanItemFitInInventory(def.GetDefaultInstance(qty), qty);
        }
        internal static void ChangeCash(int amount)
        {
            if (!IsRemote) { Cash.Change(amount); return; }
            if (amount < 0) { if (_remote.CashLeft < -amount) throw new InvalidOperationException("Feature cash reserve exceeded"); _remote.CashLeft += amount; }
            else _remote.Credit += amount;
        }
        internal static bool Take(string id, int qty)
        {
            if (qty <= 0 || Count(id) < qty) return false;
            if (IsRemote) _remote.ItemLeft -= qty;
            else Inventory.RemoveAmountOfItem(id, (uint)qty);
            return true;
        }
        internal static void Give(string id, int qty)
        {
            id = ResolveId(id);
            if (id == null || qty <= 0) return;
            if (IsRemote) _remote.Grants.Add((id, qty));
            else LabContent.Give(id, qty);
        }
        internal static List<string> Snapshot(string id, int qty)
        {
            var items = IsRemote ? _remote.Reserved : Inventory.GetAllInventorySlots().ToArray().Where(s => s?.ItemInstance?.ID == id).Select(s => s.ItemInstance).ToList();
            var result = new List<string>(); int left=qty;
            foreach(var item in items) { if(item.ID != id || left <= 0) continue; int n=Math.Min(left,item.Quantity); result.Add(item.GetCopy(n).GetItemData().GetJson(false)); left-=n; }
            return left == 0 ? result : null;
        }
        internal static bool CanFitSerialized(List<string> batches)
        {
            if(IsRemote) return true;
            if(Inventory==null) return false;
            var slots=Inventory.GetAllInventorySlots().ToArray().Where(s=>s!=null && !s.IsAddLocked && !s.IsLocked).ToArray();
            var virtualItems=slots.Select(s=>s.ItemInstance).ToArray();
            var used=slots.Select(s=>s.Quantity).ToArray();
            foreach(var json in batches)
            {
                var item=Il2CppScheduleOne.Persistence.ItemDeserializer.LoadItem(json); if(item==null) return false;
                int left=item.Quantity;
                for(int i=0;i<slots.Length && left>0;i++)
                {
                    if(virtualItems[i]!=null && !virtualItems[i].CanStackWith(item,false)) continue;
                    int capacity=slots[i].GetCapacityForItem(item,true);
                    if(slots[i].ItemInstance!=null && slots[i].ItemInstance.CanStackWith(item,false)) capacity+=slots[i].Quantity;
                    int take=Math.Min(left,Math.Max(0,capacity-used[i]));
                    if(take>0) { virtualItems[i] ??= item; used[i]+=take; left-=take; }
                }
                if(left>0) return false;
            }
            return true;
        }
        internal static void GiveSerialized(List<string> batches)
        {
            foreach(var json in batches) {
                if(IsRemote) _remote.Grants.Add(("@"+json,1));
                else { var item=Il2CppScheduleOne.Persistence.ItemDeserializer.LoadItem(json); if(item!=null) Inventory.AddItemToInventory(item); }
            }
        }
        internal static void Init()
        {
            Net.On("feat.act", (from,p) => Process(from,p,false));
            Net.On("feat.result", (from,p) => { if (JobsRaidsSync.FromHost(from)) ApplyResult(p); });
            Log.Msg("FeatureSync: transaction handlers registered");
        }
        internal static void Send(string action)
        {
            if (!Net.Coop || Net.IsHost || Pending.Count > 0) return;
            var tx = Reserve(action);
            if (tx == null) return;
            Pending[tx.Id] = tx; Net.Send("feat.act", tx.Wire);
            Log.Msg($"FeatureSync: reserved '{action}' req={tx.Id} cash={tx.Cash} item={tx.Item}x{tx.Qty}");
        }
        private static Tx Reserve(string action)
        {
            var tx = new Tx { Id=Guid.NewGuid().ToString("N"), Action=action, Item="", Seed=Run.Seed, Host=Net.HostId };
            int colon=action.IndexOf(':'); string verb=colon<0?action:action.Substring(0,colon), arg=colon<0?"":action.Substring(colon+1);
            if (verb == "crew.hire") { var spec=CrewHiring.Specs.FirstOrDefault(s=>s.Key==arg); if(spec==null || CrewHiring.IsHired(arg)) return null; tx.Cash=spec.HireCost; }
            else if (verb == "crew.pay") { if(!CrewHiring.IsHired(arg)) return null; tx.Cash=100; }
            else if (verb == "burner.use") { tx.Item=BurnerPhone.ItemId; tx.Qty=1; }
            else if (verb == "snitch.bribe" || verb == "snitch.scare" || verb == "snitch.cutoff")
            {
                if (!Snitch.Active || arg != Snitch.SnitchId || (verb == "snitch.bribe" && StoryState.GetInt("SNITCH_Clues") < 1)) return null;
                if (verb == "snitch.bribe") tx.Cash=600;
            }
            else if (verb == "stash.hide")
            {
                int split=arg.LastIndexOf(':'); if(split<0 || !int.TryParse(arg.Substring(split+1),out tx.Qty) || tx.Qty<=0 || tx.Qty>10000) return null;
                tx.Item=ResolveId(arg.Substring(0,split)); if(tx.Item==null) return null;
            }
            else if (verb == "rave.sell")
            {
                var sale=Raves.FindSale(arg); if(!sale.HasValue) return null;
                tx.Item=sale.Value.id; tx.Qty=sale.Value.qty; tx.Action="rave.sell:"+tx.Item;
            }
            else if (verb != "crew.fire" && verb != "stash.loot" && verb != "stash.take") return null;
            if (Cash.Balance < tx.Cash || (tx.Qty>0 && Count(tx.Item)<tx.Qty)) { FeatureUtil.Notify("Missing Supplies", "Bring enough cash or product for this action."); return null; }
            if (tx.Qty>0)
            {
                int left=tx.Qty;
                foreach(var slot in Inventory.GetAllInventorySlots())
                {
                    if(slot?.ItemInstance?.ID!=tx.Item || left<=0) continue;
                    int n=Math.Min(left,slot.Quantity); tx.Reserved.Add(slot.ItemInstance.GetCopy(n)); left-=n;
                }
                if(left>0) return null;
                Inventory.RemoveAmountOfItem(tx.Item,(uint)tx.Qty);
            }
            if(tx.Cash>0) Cash.Change(-tx.Cash);
            tx.Wire=$"{tx.Id}|{Run.Seed}|{Net.Enc(tx.Action)}|{tx.Cash}|{Net.Enc(tx.Item)}|{tx.Qty}|{Net.Enc(string.Join("\n",tx.Reserved.Select(i=>i.GetItemData().GetJson(false))))}";
            return tx;
        }
        private static void Process(ulong from,string payload,bool simulate)
        {
            if(!Core.WorldLoaded || (!simulate && (!Net.Coop || !Net.IsHost))) return;
            var f=payload.Split('|');
            if((f.Length!=6 && f.Length!=7) || !Guid.TryParseExact(f[0],"N",out _) || !int.TryParse(f[1],out int seed) || !int.TryParse(f[3],out int cash) || !int.TryParse(f[5],out int qty) || cash<0 || cash>1000 || qty<0 || qty>10000) return;
            string key=$"FTX_{from}_{f[0]}"; string previous=StoryState.GetString(key);
            if(previous?.StartsWith(f[0]+"|",StringComparison.Ordinal)==true) { Log.Msg("FeatureSync: duplicate request replayed " + f[0]); if(simulate) ApplyResult(previous); else Net.Send("feat.result",from+"|"+previous); return; }
            var tx=new Tx{Id=f[0],Action=Net.Dec(f[2]),Sender=simulate?Net.Me:from,Cash=cash,CashLeft=cash,Item=Net.Dec(f[4]),Qty=qty,ItemLeft=qty};
            if(f.Length == 7 && qty > 0) foreach(var json in Net.Dec(f[6]).Split('\n')) { var item=Il2CppScheduleOne.Persistence.ItemDeserializer.LoadItem(json); if(item==null || item.ID!=tx.Item) return; tx.Reserved.Add(item); }
            if(tx.Reserved.Count>0 && tx.Reserved.Sum(i=>i.Quantity)!=qty) return;
            if(seed==Run.Seed)
            {
                _remote=tx;
                try
                {
                    int colon=tx.Action.IndexOf(':'); string verb=colon<0?tx.Action:tx.Action.Substring(0,colon),arg=colon<0?"":tx.Action.Substring(colon+1);
                    switch(verb)
                    {
                        case "crew.hire": CrewHiring.Hire(arg); break;
                        case "crew.fire": CrewHiring.Fire(arg); break;
                        case "crew.pay": CrewHiring.PayBonus(arg); break;
                        case "snitch.bribe": case "snitch.scare": case "snitch.cutoff":
                            if (Snitch.Active && arg == Snitch.SnitchId) Snitch.Handle(verb.Substring(7));
                            break;
                        case "burner.use": if(tx.Item==BurnerPhone.ItemId && tx.ItemLeft==1 && BurnerPhone.ExecuteUse()) Take(BurnerPhone.ItemId,1); break;
                        case "stash.loot": Stashes.Loot(arg); break;
                        case "stash.take": Stashes.TakeSafe(); break;
                        case "stash.hide": int sep=arg.LastIndexOf(':'); if(sep>0 && int.TryParse(arg.Substring(sep+1),out int q)) Stashes.HideSafe(arg.Substring(0,sep),q); break;
                        case "rave.sell": Raves.TrySellClubDrug(arg); break;
                    }
                }
                finally { _remote=null; }
            }
            string result=$"{tx.Id}|{tx.CashLeft+tx.Credit}|{tx.ItemLeft}|{string.Join(",",tx.Grants.Select(g=>Net.Enc(g.id)+":"+g.qty))}";
            StoryState.SetString(key,result);
            // Keep a bounded replay ledger; retries cannot re-run an earlier accepted transaction.
            var oldKeys = StoryState.AllStrings().Where(p => p.Key.StartsWith($"FTX_{from}_") && p.Key != key).Select(p => p.Key).ToList();
            foreach (var old in oldKeys.Take(Math.Max(0, oldKeys.Count - 63))) StoryState.RemovePrefix(old);
            Log.Msg($"FeatureSync: host settled req={tx.Id} action={tx.Action} sender={from} refundCash={tx.CashLeft} credit={tx.Credit} refundItems={tx.ItemLeft} grants={tx.Grants.Count}");
            if(simulate) ApplyResult(result); else Net.Send("feat.result",from+"|"+result);
        }
        private static void ApplyResult(string payload)
        {
            var f=payload.Split('|');
            if(f.Length==5) { if(!ulong.TryParse(f[0],out ulong target) || target!=Net.Me) return; f=f.Skip(1).ToArray(); }
            if(f.Length!=4 || !Pending.TryGetValue(f[0],out var tx) || tx.Seed != Run.Seed || (tx.Host != 0 && tx.Host != Net.HostId) || !int.TryParse(f[1],out int cash) || !int.TryParse(f[2],out int refund) || cash<0 || refund<0 || refund>tx.Qty) return;
            var grants=new List<(string id,int qty)>();
            foreach(string entry in f[3].Split(','))
            {
                if(entry.Length==0) continue; var p=entry.Split(':'); if(p.Length!=2 || !int.TryParse(p[1],out int n) || n<=0) return;
                grants.Add((Net.Dec(p[0]),n));
            }
            var incoming=grants.Select(g=>g.id.StartsWith("@") ? g.id.Substring(1) : Registry.GetItem(g.id)?.GetDefaultInstance(g.qty)?.GetItemData()?.GetJson(false)).ToList();
            if(refund==tx.Qty) incoming.AddRange(tx.Reserved.Select(i=>i.GetItemData().GetJson(false)));
            if(incoming.Any(i=>i==null) || !CanFitSerialized(incoming)) { tx.Wire=null; tx.Grants.Clear(); tx.Grants.AddRange(grants); tx.Credit=cash; tx.ItemLeft=refund; return; }
            Pending.Remove(tx.Id);
            if(cash>0) Cash.Change(cash);
            if(refund==tx.Qty) foreach(var item in tx.Reserved) Inventory.AddItemToInventory(item);
            foreach(var grant in grants) { if(grant.id.StartsWith("@")) GiveSerialized(new List<string>{grant.id.Substring(1)}); else Give(grant.id,grant.qty); }
            Log.Msg($"FeatureSync: requester settled req={tx.Id} cashCredit={cash} itemRefund={refund} grants={grants.Count}");
            CrewOpsApp.Inst?.Refresh();
        }
        internal static (string id,int qty)? ReservedSale() => IsRemote && _remote.Qty>0 ? (_remote.Item,_remote.ItemLeft) : null;
        internal static bool RouteCrewChoice(string role, int index)
        {
            if (!Net.Coop || Net.IsHost || !role.StartsWith("hire_")) return false;
            string key = role.Substring(5);
            if (index == 0) Send("crew.pay:" + key);
            else if (index == 1) Send("crew.fire:" + key);
            return true;
        }
        private static string _crewSig, _opsSig;
        internal static void ResetRuntime() { _crewSig=null; _opsSig=null; _remote=null; FeatureGuestTalk.ResetRuntime(); }
        internal static void Tick()
        {
            if(!Core.WorldLoaded) return;
            if (!Net.IsHost && StorySync.HaveSnap)
            {
                FeatureGuestTalk.Tick();
                string sig = string.Join("|", CrewHiring.Specs.Select(s => s.Key + ":" + CrewHiring.IsHired(s.Key) + ":" + CrewHiring.LoyaltyOf(s.Key) + ":" + Actors.IsActive(s.ActorRole)));
                if (sig != _crewSig) { _crewSig = sig; CrewHiring.BuildGuestTalk(); CrewOpsApp.Inst?.Refresh(); }
                string opsSig = Run.Seed + "|" + string.Join("|", StoryState.Data.Ints.Where(p => p.Key.StartsWith("TURF_") || p.Key.StartsWith("RIV_") || p.Key.StartsWith("STASH_") || p.Key.StartsWith("BURN_")).OrderBy(p=>p.Key))
                    + "|" + string.Join("|", StoryState.AllStrings().Where(p => p.Key.StartsWith("TURF_") || p.Key.StartsWith("STASH_") || p.Key.StartsWith("BURN_")).OrderBy(p=>p.Key));
                if (opsSig != _opsSig) { _opsSig = opsSig; CrewOpsApp.Inst?.Refresh(); TurfMapApp.Inst?.Refresh(); MapPins.RefreshNow(); }
            }
            foreach(var tx in Pending.Values.ToArray())
            {
                if (tx.Seed != Run.Seed || (tx.Host != 0 && tx.Host != Net.HostId)) continue;
                if(tx.Wire==null) { ApplyResult($"{tx.Id}|{tx.Credit}|{tx.ItemLeft}|{string.Join(",",tx.Grants.Select(g=>Net.Enc(g.id)+":"+g.qty))}"); continue; }
                if(!Net.Coop || Net.IsHost || Time.realtimeSinceStartup<tx.NextSend) continue;
                tx.NextSend=Time.realtimeSinceStartup+3f; Net.Send("feat.act",tx.Wire);
            }
        }
        internal static void DebugVerify()
        {
            if(!Net.IsHost) return;
            float before=Cash.Balance;
            var tx=new Tx{Id=Guid.NewGuid().ToString("N"),Action="crew.pay:invalid",Cash=100,CashLeft=100,Item=""};
            Process(99998,$"{tx.Id}|{Run.Seed}|{Net.Enc(tx.Action)}|100||0",false);
            if(Cash.Balance!=before) throw new InvalidOperationException("Solo RPC changed cash");
            _remote=tx;
            try { CrewHiring.PayBonus("invalid"); if(Cash.Balance!=before || tx.CashLeft!=100) throw new InvalidOperationException("Guest context touched host cash"); }
            finally { _remote=null; }
            Log.Msg($"FeatureSync: audit PASS solo RPC rejected; invalid guest bonus kept host cash={before:F0}, reserve={tx.CashLeft}");
        }
        internal static void DebugAction(string action)
        {
            if (!Net.IsHost || Pending.Count > 0) return;
            float before = Cash.Balance;
            var tx = Reserve(action);
            if (tx == null) { Log.Msg("FeatureSync: audit action unavailable " + action); return; }
            Pending[tx.Id] = tx;
            Process(99998, tx.Wire, true);
            float settled = Cash.Balance; int units = Stashes.SafeUnits;
            Process(99998, tx.Wire, true);
            if (Cash.Balance != settled || Stashes.SafeUnits != units) throw new InvalidOperationException("Duplicate feature transaction changed cash or stash");
            Log.Msg($"FeatureSync: audit PASS transaction={action} cash={before:F0}->{settled:F0} safeUnits={units}; duplicate had no effect pending={Pending.Count}");
        }
    }
}
