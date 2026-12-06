using System;

namespace HylandUnderworld
{
    /// <summary>
    /// Host-authoritative co-op router for all new gameplay features ("feat.act" channel).
    /// Guests mirror StoryState via StorySync snapshots and forward player actions to the host here.
    /// </summary>
    internal static class FeatureSync
    {
        internal static void Init()
        {
            FeatureTransactions.Init();
        }

        internal static void Send(string action)
        {
            if (Net.Coop && !Net.IsHost)
            {
                FeatureTransactions.Send(action);
            }
        }

    }
}
