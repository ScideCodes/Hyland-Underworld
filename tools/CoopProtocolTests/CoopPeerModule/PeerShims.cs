using System;
using System.Collections.Generic;
using System.Linq;

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class HarmonyPatch : Attribute
    {
        public HarmonyPatch(Type t, string name) { }
    }
}

namespace UnityEngine
{
    public struct Vector3
    {
        public float x, y, z;
        public static readonly Vector3 zero = new Vector3(0f, 0f, 0f);
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static float Distance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dy = a.y - b.y, dz = a.z - b.z;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
    }

    public struct Color { public float r, g, b, a; public static readonly Color black = new(0,0,0,1); public static readonly Color white = new(1,1,1,1); public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; } }
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } }
    public static class Time { public static float realtimeSinceStartup; public static float deltaTime = .016f; }
    public static class Mathf { public static float Max(float a, float b) => Math.Max(a, b); public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b); public static float Clamp01(float v)=>Clamp(v,0,1); public static int CeilToInt(float v)=>(int)Math.Ceiling(v); }
    public class GameObject { }
    public static class Object { public static T FindObjectOfType<T>() where T : class => null; }
}

namespace Il2CppSystem
{
    public class Object { public Il2CppType GetIl2CppType() => new Il2CppType(); }
    public class Il2CppType { public string FullName => "Stub"; }
    public class Action<T>
    {
        private readonly System.Action<T> _a;
        public Action(System.Action<T> a) { _a = a; }
        public static implicit operator Action<T>(System.Action<T> a) => new Action<T>(a);
        public static Action<T> operator +(Action<T> a, Action<T> b) => b ?? a;
        public static Action<T> operator -(Action<T> a, Action<T> b) => a;
    }
}

namespace Il2CppFishNet
{
    public static class InstanceFinder { public static bool IsClientOnly => !HylandUnderworld.Net.IsHost; }
}

namespace Il2CppSteamworks
{
    public struct CSteamID { public ulong m_SteamID; }
    public static class SteamUser { public static CSteamID GetSteamID() => new CSteamID { m_SteamID = HylandUnderworld.Net.Me }; }
    public static class SteamMatchmaking { public static CSteamID GetLobbyOwner(CSteamID id) => new CSteamID { m_SteamID = HylandUnderworld.Net.HostId }; public static bool SendLobbyChatMsg() => true; }
}

namespace Il2CppScheduleOne
{
    using Il2CppScheduleOne.ItemFramework;
    public static class Registry
    {
        public static readonly Dictionary<string, ItemDefinition> Items = new Dictionary<string, ItemDefinition>(StringComparer.OrdinalIgnoreCase);
        public static ItemDefinition GetItem(string id) => id != null && Items.TryGetValue(id, out var d) ? d : null;
    }
}

namespace Il2CppScheduleOne.Networking
{
    using Il2CppSteamworks;
    public class Lobby { public Il2CppSystem.Object _lobbyService; }
    public class SteamLobbyService : Il2CppSystem.Object
    {
        public CSteamID _lobbySteamID;
        public bool IsInLobby, IsHost;
        public int PlayerCount;
        public void SendMessage(string s) { }
        public void add_OnLobbyMessage(Il2CppSystem.Action<string> a) { }
        public void remove_OnLobbyMessage(Il2CppSystem.Action<string> a) { }
        public void Initialize() { }
        public Il2CppSystem.Action<string> OnLobbyMessage = null;
    }
    public static class LobbyExt { public static T TryCast<T>(this Il2CppSystem.Object o) where T : Il2CppSystem.Object => o as T; }
}

namespace Il2CppScheduleOne.ItemFramework
{
    public class ItemData
    {
        public string ID; public int Quantity; public string Quality = "Heavenly";
        public string GetJson(bool _ = false) => $"{ID}|{Quantity}|{Quality}";
    }
    public class ItemInstance
    {
        public string ID; public int Quantity; public string Quality = "Heavenly";
        public ItemInstance GetCopy(int qty) => new ItemInstance { ID = ID, Quantity = qty, Quality = Quality };
        public ItemData GetItemData() => new ItemData { ID = ID, Quantity = Quantity, Quality = Quality };
        public bool CanStackWith(ItemInstance o, bool _) => o != null && o.ID == ID && o.Quality == Quality;
    }
    public class ItemDefinition
    {
        public string ID; public int StackLimit = 20;
        public T TryCast<T>() where T:class => this as T;
        public ItemInstance GetDefaultInstance(int qty = 1) => new ItemInstance { ID = ID, Quantity = qty };
    }
    public class ItemSlot
    {
        public ItemInstance ItemInstance;
        public int Quantity => ItemInstance?.Quantity ?? 0;
        public bool IsAddLocked, IsLocked;
        public int GetCapacityForItem(ItemInstance item, bool _) => 20;
    }
}

namespace Il2CppScheduleOne.Product
{
    public class ProductDefinition : Il2CppScheduleOne.ItemFramework.ItemDefinition
    { public List<Property> Properties=new(); public class Property { public string Name; } }
}

namespace Il2CppScheduleOne.Persistence
{
    using Il2CppScheduleOne.ItemFramework;
    public static class ItemDeserializer
    {
        public static ItemInstance LoadItem(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var f = json.Split('|');
            if (f.Length < 2 || !int.TryParse(f[1], out int q)) return null;
            return new ItemInstance { ID = f[0], Quantity = q, Quality = f.Length > 2 ? f[2] : "Heavenly" };
        }
    }
}

namespace Il2CppScheduleOne.DevUtilities
{
    public class PlayerSingleton<T> where T : class { public static T Instance { get; set; } }
}

namespace Il2CppScheduleOne.PlayerScripts
{
    using Il2CppScheduleOne.ItemFramework;
    public class Player { public static Player Local; public string PlayerCode; public bool IsLocalPlayer => this==Local; public HealthState Health=new(); public UnityEngine.Transform transform = new UnityEngine.Transform(); }
    public class HealthState { public bool IsAlive = true; }
    public class PlayerInventory
    {
        public int BagCapacitySlots = 8;
        public readonly List<ItemSlot> Slots = new List<ItemSlot>();
        public ItemSlot[] GetAllInventorySlots()
        {
            while (Slots.Count < BagCapacitySlots) Slots.Add(new ItemSlot());
            return Slots.Take(BagCapacitySlots).ToArray();
        }
        public uint GetAmountOfItem(string id) => (uint)Slots.Where(s => s?.ItemInstance?.ID == id).Sum(s => s.Quantity);
        public void RemoveAmountOfItem(string id, uint qty)
        {
            int left = (int)qty;
            foreach (var s in Slots)
            {
                if (s?.ItemInstance?.ID != id || left <= 0) continue;
                int take = Math.Min(left, s.Quantity);
                s.ItemInstance.Quantity -= take; left -= take;
                if (s.ItemInstance.Quantity <= 0) s.ItemInstance = null;
            }
        }
        public bool CanItemFitInInventory(ItemInstance item, int qty)
        {
            if (item == null || qty <= 0) return false;
            int left = qty;
            foreach (var s in GetAllInventorySlots())
            {
                if (s.IsLocked || s.IsAddLocked) continue;
                if (s.ItemInstance == null) left -= item.Quantity > 0 ? 20 : 0;
                else if (s.ItemInstance.CanStackWith(item, false)) left -= Math.Max(0, 20 - s.Quantity);
                if (left <= 0) return true;
            }
            return false;
        }
        public void AddItemToInventory(ItemInstance item)
        {
            if (item == null) return;
            foreach (var s in GetAllInventorySlots())
                if (s.ItemInstance != null && s.ItemInstance.CanStackWith(item, false) && s.Quantity + item.Quantity <= 20) { s.ItemInstance.Quantity += item.Quantity; return; }
            foreach (var s in GetAllInventorySlots())
                if (s.ItemInstance == null) { s.ItemInstance = item; return; }
        }
    }
}

namespace UnityEngine { public class Transform { public Vector3 position; } }

namespace Il2CppScheduleOne.Economy
{
    public class Customer
    {
        public NpcRef NPC;
        public static List<Customer> UnlockedCustomers = new List<Customer>();
        public static List<Customer> LockedCustomers = new List<Customer>();
        public class NpcRef { public string ID; }
        public float CurrentAddiction;
        public Contract CurrentContract;
        public class Contract { public Products ProductList; }
        public class Products { public List<ProductEntry> entries=new(); }
        public class ProductEntry { public string ProductID; }
    }
}

namespace S1API.Saveables
{
    [AttributeUsage(AttributeTargets.Field)] public sealed class SaveableFieldAttribute : Attribute { public SaveableFieldAttribute(string n) { } }
    public abstract class Saveable { protected virtual void OnCreated() { } }
}
namespace S1API.Internal.Abstraction { }
namespace S1API.Console { public abstract class BaseConsoleCommand { public abstract string CommandWord { get; } public abstract string CommandDescription { get; } public abstract string ExampleUsage { get; } public abstract void ExecuteCommand(List<string> args); } }
namespace S1API.Money { public static class Money { public static float Balance; public static float GetCashBalance() => Balance; public static void ChangeCashBalance(float delta) => Balance += delta; } }
namespace S1API.GameTime { public static class TimeManager { public static int ElapsedDays = 1; public static int CurrentTime = 1200; } }
namespace S1API.Messaging
{
    public class Response { public string Label, Text; public Action OnTriggered; }
}
namespace S1API.Entities
{
    using UnityEngine;
    public class NPCMovement
    {
        public readonly List<Vector3> Destinations = new List<Vector3>();
        public int WarpCount, DestCount;
        public void Warp(Vector3 p) { WarpCount++; }
        public void SetDestination(Vector3 p) { DestCount++; Destinations.Add(p); }
    }
    public class NPC
    {
        protected readonly List<S1API.Messaging.Response> Responses = new();
        public List<S1API.Messaging.Response> TestResponses => Responses;
        public string ID, FirstName = "", LastName = "";
        public string FullName => $"{FirstName} {LastName}".Trim();
        public Vector3 Position;
        public NPCMovement Movement = new NPCMovement();
    }
    public class NPCPrefabBuilder
    {
        public void WithIdentity(string a, string b, string c) { }
        public void WithAppearanceDefaults(Action<App> a) { }
        public void WithSpawnPosition(UnityEngine.Vector3 p) { }
        public class App
        {
            public float Gender, Height, Weight; public UnityEngine.Color32 SkinColor; public string HairPath; public UnityEngine.Color HairColor;
            public void WithFaceLayer(object a, object b) { }
            public void WithBodyLayer(object a, object b) { }
            public void WithAccessoryLayer(object a, object b) { }
        }
    }
}
namespace S1API.Entities.Appearances.AccessoryFields { public static class Chest { public const string CollarJacket = ""; } public static class Feet { public const string Sneakers = ""; public const string DressShoes = ""; } }
namespace S1API.Entities.Appearances.BodyLayerFields { public static class Shirts { public const string TShirt = ""; public const string Buttonup = ""; } public static class Pants { public const string CargoPants = ""; public const string Jeans = ""; } }
namespace S1API.Entities.Appearances.CustomizationFields { public static class HairStyle { } }
namespace S1API.Entities.Appearances.FaceLayerFields { public static class Face { public const string Agitated = ""; public const string Neutral = ""; } public static class FacialHair { public const string Stubble = ""; } }

namespace HylandUnderworld
{
    using S1API.Entities;
    using S1API.Messaging;
    using UnityEngine;

    public abstract class HuActor : NPC
    {
        protected virtual void ConfigurePrefab(NPCPrefabBuilder b) { }
        protected virtual void OnCreated() { }
        protected void ClearConversationCategories() { }
    }

    public sealed class VinceNpc : NPC { }

    internal static class Log
    {
        public static readonly List<string> Lines = new List<string>();
        public static void Msg(string s) => Lines.Add(s);
        public static void Warn(string s) => Lines.Add("WARN: " + s);
        public static void Err(string w, Exception e) => Lines.Add($"ERR({w}): {e.GetType().Name}: {e.Message}");
    }

    internal static class Core
    {
        public static bool WorldLoaded = false;
        public static void PollBalance() { }
    }

    internal static class Cash
    {
        public static bool Suppress = false;
        public static float Balance { get => S1API.Money.Money.Balance; set => S1API.Money.Money.Balance = value; }
        public static void Change(int delta) => Balance += delta;
    }

    internal static class Run { public static int Seed = 4242; }

    internal static class Variants
    {
        public static Random Rng(string key)
        {
            unchecked
            {
                int h = Run.Seed;
                foreach (char c in key ?? "") h = h * 31 + c;
                return new Random(h);
            }
        }
        public static T Pick<T>(string key, T[] arr) => arr[Rng(key).Next(arr.Length)];
    }

    internal static class Roll
    {
        public static bool? Forced = null;
        public static bool Win(Random r, double p) => Forced ?? (r.NextDouble() < p);
    }

    internal static class Lines
    {
        public static string Pick(string key, params object[] args) => args != null && args.Length > 0 ? $"{key}:{string.Join("|", args)}" : key;
    }

    internal static class Places
    {
        public class Spot { public string Id, Name; public Vector3 Pos; }
        public static Spot Pick(string kind, string key, Func<Spot, bool> avoid = null) => new Spot { Id = $"{kind}_{key}", Name = $"{kind} spot", Pos = new Vector3(10, 0, 10) };
        public static Spot Find(string id) => new Spot { Id = id, Name = id, Pos = new Vector3(15, 0, 15) };
        public static readonly List<Il2CppScheduleOne.PlayerScripts.Player> TestPlayers=new();
        public static IEnumerable<Il2CppScheduleOne.PlayerScripts.Player> Players() => TestPlayers;
        public static Vector3 PlayerPos() => Vector3.zero;
    }

    internal static class Actors
    {
        public static readonly Vector3 Holding = new Vector3(0, 1, 0);
        public static readonly string[] Roles = { "vince", "crew1", "crew2", "crew3", "ben1", "ben2", "det", "stranger", "contact", "plug_dutch", "plug_sable", "plug_mouse", "hire_lookout", "hire_runner", "hire_chemist", "rival_0", "rival_1", "rival_2" };
        public static readonly Dictionary<string, NPC> Bodies = Roles.ToDictionary(r => r, r => new NPC { ID = "hu_" + r, FirstName = r, LastName = "Npc" });
        public static readonly HashSet<string> Active = new HashSet<string>();
        public static int PlaceCalls, ParkCalls;
        public static bool Ready = true, Restored = true;
        public static NPC Get(string r) => Bodies.TryGetValue(r, out var n) ? n : null;
        public static NPC Vince => Get("vince");
        public static bool IsActive(string r) => Active.Contains(r);
        public static void Place(string r, Vector3 pos, bool _ = false, Vector3? __ = null) { PlaceCalls++; Active.Add(r); Bodies[r].Position = pos; Bodies[r].Movement.Warp(pos); }
        public static void Park(string r) { ParkCalls++; Active.Remove(r); if (Bodies.ContainsKey(r)) Bodies[r].Position = Holding; }
        public static void Rename(string r, string f, string l) { if (Bodies.TryGetValue(r, out var n)) { n.FirstName = f; n.LastName = l; } }
        public static void RefreshIdle() { }
        public static void RefreshSoon() { }
        public static void OnBodyCreated(NPC _) { }
    }

    internal static class Talk
    {
        public sealed class Opt { public string Text, Reply; public Action Do; }
        public static bool AnyInProgress = false;
        public static readonly Dictionary<string, List<Opt>> Built = new Dictionary<string, List<Opt>>();
        public static readonly Dictionary<string, string> Heads = new Dictionary<string, string>();
        public static readonly Dictionary<string, string> Containers = new Dictionary<string, string>();
        private static int _v;
        public static string ContainerOf(string r) => Containers.TryGetValue(r, out var c) ? c : null;
        public static List<Opt> OptionsOf(string r) => Built.TryGetValue(r, out var l) ? l : new List<Opt>();
        public static bool Set(string r, string head, List<Opt> opts) { Heads[r] = head; Built[r] = opts; Containers[r] = r + "_" + (++_v); return true; }
        public static void Idle(string r, string head) { Heads[r] = head; Built[r] = new List<Opt>(); }
        public static void Choose(string r, int idx)
        {
            if (Built.TryGetValue(r, out var l) && idx >= 0 && idx < l.Count) l[idx].Do?.Invoke();
        }
    }

    internal static class Contact
    {
        public sealed class MsgRecord { public string Msg; public float Delay; public Response[] Buttons; }
        public static readonly List<MsgRecord> ReceivedTexts = new List<MsgRecord>();
        public static readonly List<string> RemotePhones = new List<string>();
        public static string VinceName = "Vince Marlow";
        public static bool HasPending => !string.IsNullOrEmpty(StoryState.GetString("Pend_Who"));
        public static NPC Get() => new NPC { FirstName = "Vince", LastName = "Marlow" };
        public static void ResetSync() { }
        public static void RestorePhoneResponses() { }
        public static void RestorePending() { }
        public static string Sig() => $"{StoryState.Act}:{Act1.Beat}:{Act2.Beat}:{Act3.Beat}:{Act4.Beat}:{Act5.Beat}:{Act6.Beat}:{Act2.Mode}:{Act3.Mode}:{Act4.Mode}:{Act5.Mode}";
        public static string PhoneSig() => StorySync.TalkSig();
        public static void RemotePhone(string l, string s) => RemotePhones.Add($"{l}|{s}");
        public static void Text(string msg, Response[] rs = null, float d = 0f) { StorySync.SendText(msg, d, rs); TextLocal(msg, rs, d); }
        public static void TextLocal(string msg, Response[] rs = null, float d = 0f) => ReceivedTexts.Add(new MsgRecord { Msg = msg, Delay = d, Buttons = rs });
    }

    internal static class CaseFileSystem
    {
        public static readonly List<(int delta, string reason)> Log = new List<(int, string)>();
        public static void Add(int delta, string reason)
        {
            if (Net.Coop && !Net.IsHost) { StorySync.SendCase(delta, reason); return; }
            Log.Add((delta, reason));
            StoryState.CaseFile += delta;
        }
    }

    internal static class LabContent
    {
        public static bool Gated = true;
        public static readonly HashSet<string> Unlocked = new HashSet<string>();
        public static readonly Dictionary<string, int> InventoryItems = new Dictionary<string, int>();
        public static (string id, string name, float price)[] DrugList() => new[] { ("molly", "Molly", 90f), ("ketamine", "Ketamine", 110f), ("tar", "Black Tar", 140f) };
        public static (string id, string name, float price)[] IngredientList() => new[] { ("solvent_naphtha", "Solvent Naphtha", 19f), ("narcan", "Narcan Spray", 26f), ("herbal_tea", "Herbal Tea", 15f) };
        public static bool IsUnlocked(string id) => StoryState.GetFlag("LAB_" + id);
        public static void Unlock(string id, bool unlocked = true)
        {
            StoryState.SetFlag("LAB_" + id, unlocked);
            if (IsUnlocked(id)) Unlocked.Add(id); else Unlocked.Remove(id);
        }
        public static void Give(string id, int qty)
        {
            InventoryItems[id] = (InventoryItems.TryGetValue(id, out int cur) ? cur : 0) + qty;
            var inv = Il2CppScheduleOne.DevUtilities.PlayerSingleton<Il2CppScheduleOne.PlayerScripts.PlayerInventory>.Instance;
            if (inv != null) inv.AddItemToInventory(new Il2CppScheduleOne.ItemFramework.ItemInstance { ID = id, Quantity = qty });
        }
    }
    internal static class Consumables { public const string Ns = "hyland"; public static (string id, string name, float price)[] List() => new[] { ("coffee", "Black Coffee", 6f), ("herbal_tea", "Chamomile Tea", 8f) }; }

    internal static class GameNpcs
    {
        public static Il2CppScheduleOne.Economy.Customer.NpcRef Find(string id) => new() { ID=id };
        public static string FullName(Il2CppScheduleOne.Economy.Customer.NpcRef npc) => npc?.ID ?? "unknown";
    }
    internal static class GameChoice
    {
        public sealed class Entry { public string Id, Text; public Func<bool> Visible; public Action Chosen; public bool GuestLocalAction; }
        public static readonly List<Entry> Entries = new();
        public static readonly List<string> Removed = new();
        public static void Remove(string id) { Removed.Add(id); Entries.RemoveAll(e=>e.Id==id); }
        public static void Add(string id,string text,Func<bool> visible,Action chosen,bool guestLocalAction=false)
        { Entries.RemoveAll(e=>e.Id==id && e.Text==text); Entries.Add(new(){Id=id,Text=text,Visible=visible,Chosen=chosen,GuestLocalAction=guestLocalAction}); }
        public static bool RemoteChosen(string id,string text)
        { var e=Entries.FirstOrDefault(e=>e.Id==id && e.Text==text); if(e==null || e.GuestLocalAction || !e.Visible()) return false; e.Chosen(); return true; }
    }
    internal static class SideEvents { public static void BuildGuestTalk() { } }
    internal static class EndingCard { public static readonly List<(string, string)> Shown = new List<(string, string)>(); public static void Show(string a, string b) => Shown.Add((a, b)); }
    internal static class DealHook { public static float LastHostDeal = -99f; }
    internal static class CustomerFavs { public static void RecordDeal(string id) { } }
    internal sealed class TurfMapApp { public static TurfMapApp Inst = null; public int Refreshes; public static void OnCustomerDeal(object _) { } public void Refresh() { Refreshes++; } }
    internal static class MapPins { public static void RefreshNow() { } }
    internal static class DrugNeeds
    {
        public static float OverdoseRisk = 0;
        public static bool IsBlackoutActive => false;
        public static void ForceDeathNow(string reason) { Il2CppScheduleOne.PlayerScripts.Player.Local.Health.IsAlive=false; }
        public static void ApplyConsumable(string id) { if(id=="narcan") Overdose.OnNarcanUsed(); }
        public static void SetDownedOverlay(float alpha,string text) { }
        public static void DebugCmd(List<string> args) { }
        public static void AddUpperOverdosePressure(float delta) { }
    }
    internal static class DrugFx { public static void Start(string id,float seconds) { } public static int DrugDoseCount(string id)=>0; }
    internal static class ModSettings { public static int NeedsDifficulty=1; public static float DifficultyScale=1; }
    internal static class LabDemand { public static string DrugOf(string id)=>null; }
    internal static class Jobs
    {
        public static bool Busy = false;
        public static string NetStep = "";
        public static readonly List<string> CompletedClientQuests = new List<string>();
        public static void CompleteClientQuest(string id) => CompletedClientQuests.Add(id);
    }
    internal static class Raids { public static readonly List<bool> Answers = new List<bool>(); public static void Answer(bool move) => Answers.Add(move); public static void Schedule(int hours,bool targeted,bool ignored) { } }

    internal static class Act1Quest { public static bool NeedSync; }
    internal static class Act2Quest { public static bool NeedSync; }
    internal static class Act3Quest { public static bool NeedSync; }
    internal static class Act4Quest { public static bool NeedSync; }
    internal static class Act5Quest { public static bool NeedSync; }
    internal static class Act6Quest { public static bool NeedSync; }
    internal static class Act1
    {
        public static int Beat => StoryState.GetInt("Act1Beat");
        public static int ClientQuests, EarnedFromGuests, Deals;
        public static void ClientTick(bool _ = false) => ClientQuests++;
        public static void AddEarned(int g) => EarnedFromGuests += g;
        public static void OnDeal() => Deals++;
    }
    internal static class Act2
    {
        public static string RatId => StoryState.GetString("Pend_Rat");
        public static int Beat => StoryState.GetInt("A2_Beat");
        public static int Mode => StoryState.GetInt("A2_Mode");
        public static int RatDownCalls;
        public static void ClientTick(bool _ = false) { }
        public static void RestoreWorld() { }
        public static void OnGuestRatDown(string id) => RatDownCalls++;
    }
    internal static class Act3
    {
        public static int Beat => StoryState.GetInt("A3_Beat");
        public static int Mode => StoryState.GetInt("A3_Mode");
        public static readonly HashSet<string> DownRoles = new HashSet<string>();
        public static int EarnedFromGuests, Deals;
        public static void ClientTick(bool _ = false) { }
        public static void AddEarned(int g) => EarnedFromGuests += g;
        public static void OnDeal() => Deals++;
        public static void OnGuestActorDown(string r) => DownRoles.Add(r);
    }
    internal static class Act4 { public static int Beat => StoryState.GetInt("A4_Beat"); public static int Mode => StoryState.GetInt("A4_Mode"); public static void ClientTick(bool _ = false) { } }
    internal static class Act5 { public static int Beat => StoryState.GetInt("A5_Beat"); public static int Mode => StoryState.GetInt("A5_Mode"); public static readonly List<string> DownRoles = new List<string>(); public static void ClientTick(bool _ = false) { } public static void OnGuestActorDown(string r) => DownRoles.Add(r); }
    internal static class Act6 { public static int Beat => StoryState.GetInt("A6_Beat"); public static void ClientTick(bool _ = false) { } }

    internal static class FeatureUtil { public static readonly List<string> Notifications = new List<string>(); public static void Notify(string a, string b) => Notifications.Add(a + ":" + b); public static void CustomerText(string id,string name,string text) => Notifications.Add(id+":"+text); public static void Text(string text) => Notifications.Add(text); }
    internal sealed class CrewOpsApp { public static CrewOpsApp Inst = null; public int Refreshes; public void Refresh() { Refreshes++; } }
    internal static class CrewHiring
    {
        public sealed class Spec { public string Key, ActorRole; public int HireCost; }
        public static readonly Spec[] Specs = { new Spec { Key = "runner", ActorRole = "hire_runner", HireCost = 400 } };
        public static readonly HashSet<string> Hired = new HashSet<string>();
        public static int BonusCalls;
        public static bool IsHired(string k) => Hired.Contains(k) || StoryState.GetFlag("CREW_" + k);
        public static int LoyaltyOf(string k) => 1;
        public static void BuildGuestTalk() { }
        public static void Hire(string k) { FeatureTransactions.ChangeCash(-400); Hired.Add(k); StoryState.SetFlag("CREW_" + k, true); }
        public static void Fire(string k) { Hired.Remove(k); StoryState.SetFlag("CREW_" + k, false); }
        public static void PayBonus(string k) { if (IsHired(k)) { FeatureTransactions.ChangeCash(-100); BonusCalls++; } }
    }
    internal static class BurnerPhone { public const string ItemId = "hyland:burner_phone"; public static bool NextOk = true; public static bool ExecuteUse() => NextOk; }
    internal static class Stashes
    {
        public static readonly List<string> SafeDropBatches = new List<string>();
        public static int SafeUnits => SafeDropBatches.Sum(s => int.TryParse(s.Split('|').ElementAtOrDefault(1), out int q) ? q : 0);
        public static void Loot(string _) { FeatureTransactions.ChangeCash(350); FeatureTransactions.Give("molly", 2); }
        public static void HideSafe(string id, int qty)
        {
            var resolved = FeatureTransactions.ResolveId(id);
            var snap = FeatureTransactions.Snapshot(resolved, qty);
            if (snap != null && FeatureTransactions.Take(resolved, qty)) SafeDropBatches.AddRange(snap);
        }
        public static void TakeSafe()
        {
            if (SafeDropBatches.Count == 0) return;
            FeatureTransactions.GiveSerialized(SafeDropBatches.ToList());
            SafeDropBatches.Clear();
        }
    }
    internal static class Raves
    {
        public static (string id, int qty)? FindSale(string id) => ("hyland:products/molly", 2);
        public static void TrySellClubDrug(string id)
        {
            var r = FeatureTransactions.ReservedSale();
            if (r.HasValue && FeatureTransactions.Take(r.Value.id, r.Value.qty))
                FeatureTransactions.ChangeCash(380);
        }
    }
}
