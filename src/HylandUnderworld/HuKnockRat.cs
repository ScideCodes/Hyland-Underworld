
namespace HylandUnderworld
{
    /// <summary>Test hook: deal non-lethal damage to the Act 2 rat through the game's own health system, so the real knock-out detection runs.</summary>
    public sealed class HuKnockRatCommand : S1API.Console.BaseConsoleCommand
    {
        public override string CommandWord => "hu_knockrat";
        public override string CommandDescription => "Knock out the Act 2 rat via NPCHealth.TakeDamage.";
        public override string ExampleUsage => "hu_knockrat";
        public override void ExecuteCommand(System.Collections.Generic.List<string> args)
        {
            if(!Net.IsHost) { Log.Msg("Story command requires the host"); return; }
            try
            {
                var n = GameNpcs.Find(Act2.RatId);
                if (n == null) { Log.Msg("hu_knockrat: rat not found"); return; }
                n.Health.TakeDamage(1000f, false);
                Log.Msg($"hu_knockrat: {GameNpcs.FullName(n)} down={GameNpcs.IsDown(n)}");
            }
            catch (System.Exception e) { Log.Err("hu_knockrat", e); }
        }
    }
}
