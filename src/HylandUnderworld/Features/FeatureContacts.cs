using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppScheduleOne.Economy;

namespace HylandUnderworld
{
    // Feature contact loss is shared; native list mutations alone are local to one process.
    internal static class FeatureContacts
    {
        private const string Prefix = "CONTACT_Lost_";
        private static readonly HashSet<string> Applied = new();

        internal static void Lock(Customer customer)
        {
            if (!Net.IsHost || customer?.NPC == null) return;
            Customer.UnlockedCustomers.Remove(customer);
            if (!Customer.LockedCustomers.Contains(customer)) Customer.LockedCustomers.Add(customer);
            StoryState.SetFlag(Prefix + customer.NPC.ID, true);
        }

        internal static void ResetRuntime() => Applied.Clear();
        internal static void Poll()
        {
            if (!Core.WorldLoaded || (!Net.IsHost && !StorySync.HaveSnap)) return;
            var lost = StoryState.Data.Flags.Where(p=>p.Value && p.Key.StartsWith(Prefix, StringComparison.Ordinal))
                .Select(p=>p.Key.Substring(Prefix.Length)).ToHashSet();
            if (Net.IsHost)
            {
                // A native introduction can regain a contact. Publish that transition too.
                foreach (var c in Customer.UnlockedCustomers.ToArray())
                    if (c?.NPC != null && lost.Contains(c.NPC.ID)) StoryState.SetFlag(Prefix+c.NPC.ID, false);
                return;
            }
            foreach (var id in lost.Except(Applied).ToArray())
            {
                var c=Customer.UnlockedCustomers.ToArray().Concat(Customer.LockedCustomers.ToArray()).FirstOrDefault(c=>c?.NPC?.ID==id);
                if (c==null) continue; // native customer registration may still be loading
                Customer.UnlockedCustomers.Remove(c);
                if (!Customer.LockedCustomers.Contains(c)) Customer.LockedCustomers.Add(c);
                Applied.Add(id);
            }
            foreach (var id in Applied.Except(lost).ToArray())
            {
                var c=Customer.LockedCustomers.ToArray().FirstOrDefault(c=>c?.NPC?.ID==id);
                if (c!=null) { Customer.LockedCustomers.Remove(c); if (!Customer.UnlockedCustomers.Contains(c)) Customer.UnlockedCustomers.Add(c); }
                Applied.Remove(id);
            }
        }
    }
}
