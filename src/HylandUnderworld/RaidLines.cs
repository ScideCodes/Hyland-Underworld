using System.Collections.Generic;

namespace HylandUnderworld
{
    /// <summary>Police raid lines (>= 3 variants each; Lines.Pick fixes one per run).</summary>
    internal static class RaidLines
    {
        internal static void AddTo(Dictionary<string, string[]> t)
        {
            // {0} = property name, {1} = cost
            t["RAID.tip"] = new[] {
                "A friend at the precinct just whispered. Uniforms are heading for {0}, a couple of hours out. Move the goods or eat it.",
                "Heard it from a man who still has a badge: {0} gets kicked in tonight. You've got a window, not much of one.",
                "Warrants are signed for {0}. Don't ask how I know. Clear the shelves or kiss them goodbye." };
            t["RAID.moved"] = new[] {
                "Done. A van, two guys who don't talk, ${1:N0}. {0} will be empty by the time the boots arrive.",
                "The stash is rolling out of {0} as we speak. ${1:N0} well spent.",
                "Cleared out {0}. ${1:N0} for the movers, nothing for the law." };
            t["RAID.short"] = new[] {
                "You can't cover the movers, ${1:N0}. {0} stays as it is. Pray.",
                "No cash, no van. {0} is on its own tonight.",
                "Movers want ${1:N0} up front and your pockets are light. {0} is going to take the hit." };
            // {0} = units seized, {1} = property name, {2} = fine
            t["RAID.hit"] = new[] {
                "They hit {1}. {0} units walked out in evidence bags and they left a ${2:N0} fine. Cops love paperwork.",
                "Raid at {1}. {0} units gone, ${2:N0} on the bill. They were polite about it, which is worse.",
                "Badges at {1} at dawn: {0} units seized, ${2:N0} fined. Somebody talked, or somebody got careless." };
            t["RAID.hit.home"] = new[] {
                "They kicked the door at {1} with you inside. {0} units seized, and now they know your face. Run.",
                "You were standing in {1} when it went down. {0} units gone and the whole block heard it. Get out of there.",
                "Raid at {1}, and you in the middle of it. {0} units taken. This one is going in the file in ink." };
            t["RAID.empty"] = new[] {
                "They tore {1} apart and found nothing. Dust and disappointment. They'll be back angrier.",
                "Raid at {1}: empty shelves, empty hands. Whoever moved the goods earned the money.",
                "{1} came up dry. The law left with a grudge and nothing else." };
        }
    }
}
