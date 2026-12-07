using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI.Phone;
using S1API.Console;
using UnityEngine;

namespace HylandUnderworld
{
    /// <summary>Disposable-save audit helpers. Uses only game APIs; never OS input or window focus.</summary>
    public sealed class HuAuditCommand : BaseConsoleCommand
    {
        public override string CommandWord => "hu_audit";
        public override string CommandDescription => "Audit diagnostics: state | resume | wire [count] | phone contacts/journal/home/close | inventory <item> | counter | scroll <0..1>";
        public override string ExampleUsage => "hu_audit state";
        public override void ExecuteCommand(List<string> args)
        {
            if (!Core.WorldLoaded) return;
            string op = args.Count > 0 ? args[0] : "state";
            var ph = Phone.Instance;
            if (op == "schedule")
            {
                var fixture = new GameObject("HU_DisposableScheduleLifetimeCheck");
                fixture.SetActive(false);
                var action = fixture.AddComponent<Il2CppScheduleOne.NPCs.Schedules.NPCSignal_UseATM>();
                if (action == null) throw new InvalidOperationException("Native ATM schedule fixture missing");
                UnityEngine.Object.DestroyImmediate(action);
                if (action != null) throw new InvalidOperationException("Schedule fixture was not destroyed");
                action.End();
                UnityEngine.Object.DestroyImmediate(fixture);
                Log.Msg("Audit PASS destroyed native schedule completion");
                return;
            }
            if (op == "dialogueclose")
            {
                foreach(var npc in UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.NPCs.NPC>())
                    if(npc?.DialogueHandler?.IsDialogueInProgress==true) npc.DialogueHandler.EndDialogue();
                Log.Msg("Audit closed native NPC dialogue"); return;
            }
            if (op == "reply")
            {
                var conversation=Actors.Vince?.gameObject?.GetComponent<Il2CppScheduleOne.NPCs.NPC>()?.MSGConversation;
                if(conversation==null) { Log.Warn("Audit story conversation unavailable"); return; }
                conversation.EnsureUIExists(); ph?.SetIsOpen(true);
                Il2CppScheduleOne.UI.Phone.Messages.MessagesApp.Instance?.SetOpen(true);
                Il2CppScheduleOne.UI.Phone.Messages.MessagesApp.Instance?.SetCurrentConversation(conversation);
                conversation.SetOpen(true);
                var ma = Il2CppScheduleOne.UI.Phone.Messages.MessagesApp.Instance;
                string hdrTxt = ma?.dialoguePageNameText?.text ?? "<null>";
                var sender = conversation._sender;
                Log.Msg($"Audit native story conv id='{conversation.ConversationId}' contact='{conversation.ContactName}' senderName='{sender?._name}' senderNpc='{sender?._npcId}' pageNameText='{hdrTxt}'");
                if (ma?.dialoguePage != null)
                {
                    foreach (var t in ma.dialoguePage.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                        if (!string.IsNullOrEmpty(t?.text)) Log.Msg($"  dialoguePage Text {t.name}='{t.text}'");
                    foreach (var t in ma.dialoguePage.GetComponentsInChildren<Il2CppTMPro.TMP_Text>(true))
                        if (!string.IsNullOrEmpty(t?.text)) Log.Msg($"  dialoguePage TMP {t.name}='{t.text}'");
                }
                var responses=conversation.currentResponses?.ToArray();
                Log.Msg("Audit native story replies active="+conversation.AreResponsesActive+" labels="+string.Join(" | ",responses?.Select(r=>r.label) ?? Enumerable.Empty<string>()));
                if(args.Count>1)
                {
                    string label=string.Join(" ",args.Skip(1));
                    var response=responses?.FirstOrDefault(r=>r.label==label);
                    if(response==null || !conversation.AreResponsesActive) { Log.Warn("Audit native story reply unavailable: "+label); return; }
                    conversation.ResponseChosen(response,true);
                    Log.Msg("Audit native story reply selected: "+label);
                }
                return;
            }
            if (op == "texts20" || op == "ending_reset")
            {
                if(!Net.IsHost || Il2CppScheduleOne.Persistence.LoadManager.Instance?.ActiveSaveInfo?.SaveSlotNumber!=5) return;
                if(op=="texts20")
                {
                    for(int i=1;i<=20;i++) Contact.Text("[Disposable co-op replay test] message "+i.ToString("D2"));
                    Log.Msg("Audit sent20 labelled test texts through production story transport");
                }
                else
                {
                    EndingCard.Close(); StoryState.RemovePrefix("A6_");
                    StoryState.SetString("Ending",""); StoryState.SetString("EndingCard","");
                    StoryState.Act=6; Act6.Start("disposable ending replay");
                }
                return;
            }
            if (op == "snitchmenu" || op == "snitchbribe")
            {
                if (!Net.IsHost || Il2CppScheduleOne.Persistence.LoadManager.Instance?.ActiveSaveInfo?.SaveSlotNumber != 5) return;
                var target=GameNpcs.Find(Snitch.SnitchId);
                if (target == null || !Snitch.Active) { Log.Warn("Audit snitch target unavailable"); return; }
                Places.Teleport(target.transform.position+target.transform.forward*2f);
                Snitch.HookDialogue(); GameChoice.Refresh();
                GameChoice.Drive(Snitch.SnitchId,op=="snitchmenu"?"open":"Pay them to stay quiet ($600)");
                return;
            }
            if (op == "customer") { AuditCoop.CustomerCommand(args); return; }
            if (op == "replay") { if(Net.Coop && !Net.IsHost) Net.Send("story.hello","0"); return; }
            if (op == "history")
            {
                var conversation=Actors.Vince?.gameObject?.GetComponent<Il2CppScheduleOne.NPCs.NPC>()?.MSGConversation;
                Log.Msg($"Audit native phone history messages={conversation?.MessageHistoryCount} b64={Net.Enc(conversation?.GetSaveData()?.GetJson(false))}");
                return;
            }
            if (op == "formula_twice")
            {
                if(Net.Coop && !Net.IsHost)
                {
                    PlugNpcs.RouteChoice("plug_sable",-1);
                    PhoneStyle.Schedule(.1f,()=>PlugNpcs.RouteChoice("plug_sable",-1));
                    Log.Msg("Audit two distinct guest formula requests through the real purchase route");
                }
                return;
            }
            if (op == "inventory")
            {
                var inv = PlayerSingleton<PlayerInventory>.Instance;
                foreach (string shortId in args.Skip(1))
                {
                    string id = shortId.Contains(':') ? shortId : LabContent.FullId(shortId);
                    Log.Msg($"Audit inventory {id}={inv?.GetAmountOfItem(id)} safe={Stashes.SafeUnits}x{Stashes.SafeItem}");
                }
            }
            else if (op == "wire")
            {
                Net.TraceNext(args.Count > 1 ? int.Parse(args[1]) : 32);
            }
            else if (op == "resume")
            {
                ResumeIfPaused();
                Log.Msg("Audit resumed through native PauseMenu API");
            }
            else if (op == "phone" && args.Count > 1 && args[1] == "close")
            {
                ph?.SetIsOpen(false);
                Log.Msg("Audit phone closed");
            }
            else if (op == "phone" && args.Count > 1)
            {
                ph?.RequestCloseApp(); ph?.SetIsOpen(true);
                PhoneStyle.Schedule(1.5f, () =>
                {
                    if (args[1] == "contacts")
                    {
                        Il2CppScheduleOne.UI.Phone.ContactsApp.ContactsApp.Instance?.SetOpen(true);
                        if (args.Count > 2)
                        {
                            var npc = Customer.UnlockedCustomers.ToArray().FirstOrDefault(c => c?.NPC != null)?.NPC;
                            var panel = UnityEngine.Resources.FindObjectsOfTypeAll<Il2CppScheduleOne.UI.Phone.ContactsApp.ContactsDetailPanel>().FirstOrDefault(p => p.gameObject.scene.IsValid());
                            if (npc != null && panel != null) { CustomerFavs.RecordDeal(npc.ID, 150); CustomerFavs.RecordDeal(npc.ID, 200); panel.Open(npc); }
                        }
                    }
                    else if (args[1] == "journal") JournalApp.Instance?.SetOpen(true);
                    else if (args[1] == "dealers") Il2CppScheduleOne.UI.Phone.Messages.DealerManagementApp.Instance?.SetOpen(true);
                    else if (args[1] == "deliveries") Il2CppScheduleOne.UI.Phone.Delivery.DeliveryApp.Instance?.SetOpen(true);
                    else if (args[1] == "home") ph?.RequestCloseApp();
                    Log.Msg("Audit phone opened " + args[1]);
                });
            }
            else if (op == "scroll")
            {
                float val = args.Count > 1 ? float.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                var active = Phone.ActiveApp;
                if (active != null) foreach (var sr in active.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true)) sr.verticalNormalizedPosition = Mathf.Clamp01(val);
            }
            else if(op == "homescroll")
            {
                foreach(var scroll in HomeScreen.Instance.GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true)) scroll.verticalNormalizedPosition=0f;
                Log.Msg("Audit home scrolled to bottom");
            }
            else if (op == "protect") { if (S1API.Entities.Player.Local != null) S1API.Entities.Player.Local.IsInvincible = args.Count < 2 || args[1] != "off"; Log.Msg("Audit player invulnerable=" + S1API.Entities.Player.Local?.IsInvincible); }
            else if (op == "actor" && args.Count > 1)
            {
                var npc = Actors.Get(args[1]);
                if (npc != null)
                {
                    Vector3 pos = npc.Position + npc.gameObject.transform.forward * 5f;
                    if (UnityEngine.AI.NavMesh.SamplePosition(pos, out var hit, 3f, UnityEngine.AI.NavMesh.AllAreas)) pos = hit.position;
                    Places.Teleport(pos);
                    PlayerSingleton<PlayerCamera>.Instance?.LookAt(npc.Position + Vector3.up * 1.2f, .15f);
                    Log.Msg("Audit framed actor " + args[1] + " at " + npc.Position);
                    if(args.Count>2 && float.TryParse(args[2],out float seconds)) MelonLoader.MelonCoroutines.Start(AuditCoop.Frame(npc,seconds));
                }
            }
            else if(op == "mixes") { foreach(var m in LabMixes.AllCuratedMixes) LabMixes.Test(m.parent,m.mixer,null); Log.Msg("Audit mixes evaluated="+LabMixes.AllCuratedMixes.Count); }
            else if(op == "demand") { for(int i=0;i<60;i++) { var customers=Customer.UnlockedCustomers.ToArray(); if(customers.Length>0) customers[i%customers.Length].TryGenerateContract(null); } Log.Msg("Audit generated 60 native contract attempts"); }
            else if(op == "plug") { if(args.Count>2 && args[2]=="formula") { StoryState.SetFlag("LAB_pcp",false); PlugNpcs.SimulateGuestPlugPurchase("sable",-1); } else PlugNpcs.SimulateGuestPlugPurchase(args.Count>1?args[1]:"dutch",0); }
            else if(op == "stations")
            {
                if(!Net.IsHost) return;
                var grid=UnityEngine.Object.FindObjectsOfType<Il2CppScheduleOne.Tiles.Grid>().Where(g=>g.ParentProperty!=null && g.Width>10 && g.Height>6).OrderByDescending(g=>g.ParentProperty.IsOwned).ThenByDescending(g=>g.Width*g.Height).FirstOrDefault();
                if(grid==null) { Log.Msg("Audit stations: no suitable property grid"); return; }
                if(!grid.ParentProperty.IsOwned) grid.ParentProperty.SetOwned();
                int x=2;
                var kinds=new[]{"mixingstation","chemistrystation"}.Concat(args.Contains("all") ? LabContent.MachineList().Select(m=>m.id) : Array.Empty<string>());
                foreach(var kind in kinds)
                {
                    var def=UnityEngine.Resources.FindObjectsOfTypeAll<Il2CppScheduleOne.ItemFramework.BuildableItemDefinition>().FirstOrDefault(d=>d.ID==kind);
                    if(def==null) { Log.Msg("Audit stations missing definition "+kind); continue; }
                    int index=(x-2)/6;
                    var item=NetworkSingleton<Il2CppScheduleOne.Building.BuildManager>.Instance.CreateGridItem(def.GetDefaultInstance(1),grid,new Vector2(1+(index%6)*2,1+(index/6)*3),0,Guid.NewGuid().ToString(),null);
                    Log.Msg($"Audit station created {kind} initialized={item?.Initialized} property={grid.ParentProperty.PropertyName} grid={grid.Width}x{grid.Height} pos={item?.transform.position}"); x+=6;
                }
            }
            else if(op == "safequality")
            {
                var inv=PlayerSingleton<PlayerInventory>.Instance;
                string productId=LabContent.FullId("molly");
                foreach(var slot in inv.GetAllInventorySlots().ToArray().Where(s=>s.ItemInstance?.ID==productId)) slot.ClearStoredInstance(false);
                StoryState.SetInt("STASH_SafeUnits",0); StoryState.SetString("STASH_Batches","[]");
                var item=Il2CppScheduleOne.Registry.GetItem(LabContent.FullId("molly")).GetDefaultInstance(5).TryCast<Il2CppScheduleOne.ItemFramework.QualityItemInstance>();
                item.SetQuality((Il2CppScheduleOne.ItemFramework.EQuality)4);
                inv.hotbarSlots[3].SetStoredItem(item,false);
                var expected=item.GetCopy(2).GetItemData().GetJson(false);
                Stashes.HideSafe(item.ID,2);
                string stored=StoryState.GetString("STASH_Batches","");
                if(!stored.Contains("Heavenly") || Stashes.SafeUnits!=2 || inv.GetAmountOfItem(productId)!=3) throw new InvalidOperationException("Safe drop omitted/changed quality or quantity: "+stored);
                Stashes.TakeSafe();
                int restored=inv.GetAllInventorySlots().ToArray().Where(s=>s?.ItemInstance?.ID==item.ID && s.ItemInstance.TryCast<Il2CppScheduleOne.ItemFramework.QualityItemInstance>()?.Quality==item.Quality).Sum(s=>s.Quantity);
                if(restored!=5 || Stashes.SafeUnits!=0) throw new InvalidOperationException("Safe quality roundtrip failed: "+restored);
                Log.Msg("Audit PASS safe-drop native quality roundtrip 5->3->5 " + expected);
            }
            else if(op=="war")
            {
                if(!Net.IsHost) return;
                StoryState.RemovePrefix("A5_"); StoryState.Act=5; Act5.Start("disposable audit replay");
            }
            else if (op == "safefull")
            {
                var slots=PlayerSingleton<PlayerInventory>.Instance.GetAllInventorySlots().ToArray();
                var locked=slots.Select(s=>s.IsAddLocked).ToArray();
                var units=Stashes.SafeUnits; var json=StoryState.GetString("STASH_Batches", "");
                if(units<=0) throw new InvalidOperationException("Deposit a stack before safefull");
                try
                {
                    foreach(var slot in slots) slot.SetIsAddLocked(true);
                    Stashes.TakeSafe();
                    if(Stashes.SafeUnits!=units || StoryState.GetString("STASH_Batches", "")!=json) throw new InvalidOperationException("Full bag changed safe drop");
                    Log.Msg("Audit PASS full/unavailable bag preserved safe drop quantity and native JSON");
                }
                finally { for(int i=0;i<slots.Length;i++) slots[i].SetIsAddLocked(locked[i]); }
            }
            else if(op == "reload")
            {
                var manager=Il2CppScheduleOne.Persistence.LoadManager.Instance;
                if(manager?.ActiveSaveInfo?.SaveSlotNumber!=5) throw new InvalidOperationException("Audit reload is restricted to slot 5");
                string folder=System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"HylandUnderworld");
                string next=System.IO.Path.Combine(folder,"reload-next.txt");
                if(!System.IO.File.Exists(next)) throw new InvalidOperationException("Audit reload-next.txt missing");
                System.IO.File.Copy(next,System.IO.Path.Combine(folder,"autotest.txt"),true);
                System.IO.File.SetLastWriteTime(System.IO.Path.Combine(folder,"autotest.txt"),DateTime.Now);
                Log.Msg("Audit warm reload starting through ExitToMenu(slot5)");
                manager.ExitToMenu(manager.ActiveSaveInfo,null,true);
            }
            else if (op == "held")
            {
                var eq=PlayerSingleton<PlayerInventory>.Instance?.Equippable;
                if(eq==null) return;
                Log.Msg($"Audit held equippable active={eq.gameObject.activeInHierarchy} id={eq.itemInstance?.ID} family={DrugFx.DrugOf(eq.itemInstance?.ID)}");
                foreach(var renderer in eq.GetComponentsInChildren<Renderer>(true)) Log.Msg($"Audit held renderer {renderer.name} active={renderer.gameObject.activeInHierarchy} enabled={renderer.enabled} layer={renderer.gameObject.layer}");
                foreach(var t in eq.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("HU_"))) Log.Msg($"Audit held {t.name} scale={t.lossyScale} cameraBounds={FeatureArt.LocalBounds(Camera.main.transform,t)}");
            }
            else if(op == "snapshot")
            {
                var d=StoryState.Data;
                string prefix=args.Count>1?args[1]:"persist";
                var keys=new[]{"A5_", "A4_", "V_", "RUN_", "STASH_", "CREW_", "RIV_", "TURF_", "LAB_", "MIX_", "Pend_", "BURN_", "RAVE_", "SNITCH_"};
                var payload=new {Seed=Run.Seed,d.Act, d.CaseFile, Mixes=NetworkSingleton<Il2CppScheduleOne.Product.ProductManager>.Instance.mixRecipes.ToArray().Select(r=>r?.Product?.Item?.Name??"").OrderBy(n=>n).ToArray(), Listed=Il2CppScheduleOne.Product.ProductManager.ListedProducts.ToArray().Select(p=>p.ID).OrderBy(n=>n).ToArray(), Flags=d.Flags.Where(p=>keys.Any(k=>p.Key.StartsWith(k))).OrderBy(p=>p.Key).ToDictionary(p=>p.Key,p=>p.Value), Ints=d.Ints.Where(p=>keys.Any(k=>p.Key.StartsWith(k))).OrderBy(p=>p.Key).ToDictionary(p=>p.Key,p=>p.Value), Strings=d.Strings.Where(p=>keys.Any(k=>p.Key.StartsWith(k))).OrderBy(p=>p.Key).ToDictionary(p=>p.Key,p=>p.Value), Settings=ModSettings.Summary(), Pins=string.Join("|",MapPins.Categories.Select(k=>k+":"+PlayerPrefs.GetInt("HU_Pin_"+k,1)))};
                string json=System.Text.Json.JsonSerializer.Serialize(payload);
                string path=System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory,"HylandUnderworld","audit-"+prefix+".json");
                System.IO.File.WriteAllText(path,json); Log.Msg("Audit snapshot "+prefix+": "+json);
            }
            else if (op == "assets")
            {
                foreach (var def in UnityEngine.Resources.FindObjectsOfTypeAll<Il2CppScheduleOne.ItemFramework.ItemDefinition>())
                    if ((def.ID ?? "").Contains("hyland")) Log.Msg("Audit registered " + def.ID + " icon=" + (def.Icon != null));
            }
            else if (op == "burner")
            {
                var inv = PlayerSingleton<PlayerInventory>.Instance;
                var before = inv.GetAmountOfItem(BurnerPhone.ItemId);
                bool used = BurnerPhone.UseHeld();
                Log.Msg($"Audit burner actual held use={used} quantity={before}->{inv.GetAmountOfItem(BurnerPhone.ItemId)} cooldown={BurnerPhone.CooldownRemaining}");
            }
            else if (op == "assetdonors")
            {
                foreach (var def in UnityEngine.Resources.FindObjectsOfTypeAll<Il2CppScheduleOne.ItemFramework.ItemDefinition>())
                    if ((def.ID ?? "").Contains("crate") || (def.ID ?? "").Contains("speaker") || (def.ID ?? "").Contains("box") || (def.ID ?? "").Contains("phone")) Log.Msg("Audit asset item " + def.ID);
                foreach (var mf in UnityEngine.Resources.FindObjectsOfTypeAll<MeshFilter>().Where(m => m.sharedMesh != null && (true)).Take(80)) Log.Msg($"Audit asset mesh {mf.name}={mf.sharedMesh.name}");
            }
            else if (op == "features") FeatureTransactions.DebugVerify();
            else if (op == "net") Net.DebugVerify();
            else if (op == "screen")
            {
                foreach (var root in new[] { HomeScreen.Instance?.transform, AppsCanvas.Instance?.transform })
                {
                    if (root == null) continue;
                    Log.Msg($"Audit root {root.name} scale={root.localScale} active={root.gameObject.activeInHierarchy}");
                    foreach (var t in root.GetComponentsInChildren<UnityEngine.UI.Text>(true).Where(t => t.gameObject.activeInHierarchy).Take(3))
                    {
                        Log.Msg($"Audit text {t.name} enabled={t.enabled} color={t.color} text='{t.text}'");
                        for (var p=t.transform; p!=null; p=p.parent) { Log.Msg($"Audit parent {p.name} scale={p.localScale} alpha={p.GetComponent<CanvasGroup>()?.alpha}"); if(p==root)break; }
                    }
                }
            }
            else if (op == "transaction" && args.Count > 1) FeatureTransactions.DebugAction(args[1]);
            else if (op == "counter") PhoneStyle.Debug(new[] { "phone_counter" });
            else if (op == "respawn")
            {
                var ds = UnityEngine.Object.FindObjectOfType<Il2CppScheduleOne.UI.DeathScreen>();
                if (ds != null && ds.isOpen) ds.RespawnClicked();
            }
            else if (op == "disconnect")
            {
                Il2CppScheduleOne.Persistence.LoadManager.Instance?.ExitToMenu(null, null, false);
            }
            else if (op == "state")
            {
                Log.Msg($"Audit state slot={Il2CppScheduleOne.Persistence.LoadManager.Instance?.ActiveSaveInfo?.SaveSlotNumber} host={Net.IsHost} coop={Net.Coop} seed={Run.Seed} cash={Cash.Balance} safe={Stashes.SafeUnits}x{Stashes.SafeItem} screen={Screen.width}x{Screen.height} settings={ModSettings.Summary()}");
                Log.Msg($"Audit phone open={ph?.IsOpen} horizontal={ph?.isHorizontal} app={Phone.ActiveApp?.name} appsActive={AppsCanvas.Instance?.gameObject.activeInHierarchy} appsCanvas={AppsCanvas.Instance?.canvas?.enabled}");
                foreach (var t in StoryState.AllStrings().Where(p => p.Key.StartsWith("RAVE_") || p.Key.StartsWith("STASH_") || p.Key.StartsWith("Ending"))) Log.Msg($"Audit persisted {t.Key}={t.Value}");
                DrugFx.Describe(); DrugNeeds.DebugCmd(new List<string> { "status" });
            }
            else if (op == "pause")
            {
                var menu = Il2CppScheduleOne.UI.PauseMenu.Instance;
                if (menu != null && !menu.IsPaused) menu.Pause();
                Log.Msg("Audit paused through native PauseMenu API");
            }
            else if (op == "weather")
            {
                var manager = NetworkSingleton<Il2CppScheduleOne.Weather.EnvironmentManager>.Instance;
                var volumes = manager?._activeWeatherVolumes;
                if (volumes == null || volumes.Count == 0) throw new InvalidOperationException("Weather volumes unavailable after load");
                for (int i = 0; i < volumes.Count; i++)
                    if (volumes[i] == null) throw new InvalidOperationException("Weather volume still unspawned after load");
                manager.GetCurrentWeather(out string active, out string neighbour, out float blend);
                Log.Msg($"Audit PASS weather volumes={volumes.Count} active={active} neighbour={neighbour} blend={blend}");
            }
            else if (op == "faders")
            {
                foreach (var fader in Resources.FindObjectsOfTypeAll<Il2CppScheduleOne.UI.CanvasGroupFader>())
                {
                    if (!fader.gameObject.scene.IsValid()) continue;
                    string path = fader.name;
                    for (var parent = fader.transform.parent; parent != null; parent = parent.parent) path = parent.name + "/" + path;
                    Log.Msg($"Audit fader {path} active={fader.gameObject.activeInHierarchy} cached={fader._canvasGroup != null} attached={fader.GetComponent<CanvasGroup>() != null}");
                }
            }
            else if (op == "ragdoll")
            {
                var avatar = Actors.Get("crew1")?.gameObject?.GetComponentInChildren<Il2CppScheduleOne.AvatarFramework.Avatar>(true);
                if (avatar == null || !Actors.IsActive("crew1")) throw new InvalidOperationException("Place crew1 before the ragdoll regression");
                for (int i = 0; i < 3; i++)
                {
                    avatar.EnableRagdoll();
                    if (avatar.ActiveRagdoll?.RootRigidbody == null) throw new InvalidOperationException("Ragdoll construction failed");
                    avatar.DisableRagdoll();
                }
                Log.Msg("Audit PASS ragdoll construction/release/reconstruction three times in one frame");
            }
            else if (op == "object" && args.Count > 1)
            {
                if (!int.TryParse(args[1], out int id)) throw new ArgumentException("Expected a native network object ID");
                foreach (var item in Resources.FindObjectsOfTypeAll<Il2CppFishNet.Object.NetworkObject>())
                {
                    if (item.ObjectId != id) continue;
                    string path = item.name;
                    for (var parent = item.transform.parent; parent != null; parent = parent.parent) path = parent.name + "/" + path;
                    Log.Msg($"Audit network object {id} path={path} active={item.gameObject.activeInHierarchy} prefab={item.PrefabId} nested={item.IsNested} parent={item.CurrentParentNetworkObject?.ObjectId} children={item.ChildNetworkObjects?.Count} runtimeChildren={item.RuntimeChildNetworkObjects?.Count}");
                }
            }
            else if (op == "lifecycle")
            {
                foreach (string role in Actors.Roles)
                {
                    var npc = Actors.Get(role)?.gameObject?.GetComponent<Il2CppScheduleOne.NPCs.NPC>();
                    if (npc == null) continue;
                    var b = npc.GetComponentInChildren<Il2CppScheduleOne.NPCs.Behaviour.NPCBehaviour>(true);
                    var avatar = npc.GetComponentInChildren<Il2CppScheduleOne.AvatarFramework.Avatar>(true);
                    var voice = npc.GetComponentInChildren<Il2CppScheduleOne.VoiceOver.VOEmitter>(true);
                    Log.Msg($"Lifecycle parent {role} nested={npc.NetworkObject?.IsNested} parent={npc.NetworkObject?.CurrentParentNetworkObject?.ObjectId}/{npc.NetworkObject?.CurrentParentNetworkObject?.name} transformParent={npc.transform.parent?.name} prefab={npc.NetworkObject?.PrefabId}");
                    Log.Msg($"Lifecycle {role} object={npc.NetworkObject?.ObjectId} active={npc.gameObject.activeInHierarchy} behaviour={b?.activeBehaviour?.name} stack={b?.behaviourStack?.Count} enabled={b?.enabledBehaviours?.Count} ragdoll={avatar?.Ragdolled} bodies={avatar?.GetComponentsInChildren<Rigidbody>(true).Length} voice={voice?._currentDatabase?.name}/{voice?._defaultDatabase?.name}/{voice?._defaultVODatabase?.name} conversation={npc.MSGConversation?.ConversationId}");
                }
            }
        }

        internal static void ResumeIfPaused()
        {
            var menu = Il2CppScheduleOne.UI.PauseMenu.Instance;
            if (menu?.IsPaused == true) menu.Resume();
        }
    }
}

