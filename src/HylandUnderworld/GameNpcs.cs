using System;
using System.Collections.Generic;
using GNpc = Il2CppScheduleOne.NPCs.NPC;
using GCustomer = Il2CppScheduleOne.Economy.Customer;

namespace HylandUnderworld
{
    /// <summary>Base-game NPC access. S1API NPC.All only lists mod-made NPCs, so Act 2 and the Case File use these.</summary>
    internal static class GameNpcs
    {
        public static List<GNpc> Customers(bool unlockedOnly)
        {
            var res = new List<GNpc>();
            try
            {
                var src = unlockedOnly ? GCustomer.UnlockedCustomers : GCustomer.LockedCustomers;
                if (src != null)
                    for (int i = 0; i < src.Count; i++)
                    {
                        var n = src[i]?.NPC;
                        if (n != null && !string.IsNullOrEmpty(n.ID)) res.Add(n);
                    }
            }
            catch (Exception e) { Log.Err("GameNpcs.Customers", e); }
            return res;
        }

        public static List<GNpc> AllCustomers()
        {
            var l = Customers(true);
            foreach (var n in Customers(false)) if (!l.Exists(x => x.ID == n.ID)) l.Add(n);
            return l;
        }

        public static List<GNpc> Registry()
        {
            var res = new List<GNpc>();
            try
            {
                var r = Il2CppScheduleOne.NPCs.NPCManager.NPCRegistry;
                if (r != null) for (int i = 0; i < r.Count; i++) if (r[i] != null) res.Add(r[i]);
            }
            catch (Exception e) { Log.Err("GameNpcs.Registry", e); }
            return res;
        }

        public static GNpc Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            try { var n = Il2CppScheduleOne.NPCs.NPCManager.GetNPC(id); if (n != null) return n; } catch { }
            return Registry().Find(n => n.ID == id);
        }

        public static string FullName(GNpc n) { try { return n.FullName; } catch { return n?.ID; } }
        public static string FirstName(GNpc n) { try { return n.FirstName; } catch { return ""; } }
        public static string LastName(GNpc n) { try { return n.LastName; } catch { return ""; } }
        public static string Region(GNpc n) { try { return n.Region.ToString(); } catch { return "?"; } }
        public static bool IsDown(GNpc n) { try { return n.Health.IsKnockedOut || n.Health.IsDead; } catch { return false; } }
    }
}

