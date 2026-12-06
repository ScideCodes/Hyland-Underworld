using System;
using System.Linq;
using S1API.Money;

namespace HylandUnderworld
{
    /// <summary>
    /// Cash goals (Act 1/3) count cash on hand going up. Money.OnBalanceChanged does not fire for every cash change,
    /// so the host also polls its own cash, and co-op guests report their cash gains to the host ("story.cash").
    /// </summary>
    internal static class CashSync
    {
        private static float _guestLast = -1f;
        internal static void ResetRuntime() => _guestLast = -1f;
        internal static void Resync() => _guestLast = Net.IsHost ? -1f : Money.GetCashBalance();

        internal static void Init()
        {
            Net.On("story.cash", OnGuestCash);
            Net.On("story.deal", (from, p) => { if (!Net.IsHost) return; if (UnityEngine.Time.realtimeSinceStartup - DealHook.LastHostDeal < 3f) return; /* host already saw it */ Log.Msg($"CashSync: guest {from} closed a deal ({p})"); Act1.OnDeal(); Act3.OnDeal(); if (!string.IsNullOrEmpty(p)) { CustomerFavs.RecordDeal(p); var c = Il2CppScheduleOne.Economy.Customer.UnlockedCustomers.ToArray().FirstOrDefault(x => x?.NPC?.ID == p); if (c != null) { TurfMapApp.OnCustomerDeal(c); Overdose.OnCustomerDeal(c); } } });
        }

        /// <summary>~1/s from Core's poll.</summary>
        internal static void Poll()
        {
            if (Net.IsHost) { Core.PollBalance(); _guestLast = -1f; return; }
            float now; try { now = Money.GetCashBalance(); } catch { return; }
            if (Cash.Suppress) { _guestLast = now; return; }
            if (_guestLast >= 0f && now > _guestLast)
            {
                int gain = (int)(now - _guestLast);
                if (gain > 0) { Net.Send("story.cash", gain.ToString()); Log.Msg($"CashSync: reported +{gain} to host"); }
            }
            _guestLast = now;
        }

        private static void OnGuestCash(ulong from, string payload)
        {
            if (!Net.IsHost || !int.TryParse(payload, out int gain) || gain <= 0 || gain > 100000) return;
            Log.Msg($"CashSync: guest {from} earned +{gain}");
            Act1.AddEarned(gain); Act3.AddEarned(gain);
        }
    }
}
