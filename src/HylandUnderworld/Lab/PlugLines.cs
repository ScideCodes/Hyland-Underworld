using System.Collections.Generic;

namespace HylandUnderworld
{
    internal static class PlugLines
    {
        internal static void AddTo(Dictionary<string, string[]> t)
        {
            t["PLUG.dutch.intro"] = new[] {
                "You'll need a plug for the new stuff. Dutch works {0} at night, seven till three. Wholesale, no questions, limited stock.",
                "Meet Dutch. Night shift at {0}. He moves weight cheap, but only so much a night.",
                "Dutch sells to people like you. {0}, after dark. Don't haggle, he hates it." };
            t["PLUG.mouse.intro"] = new[] {
                "There's a runner called Mouse. Orders go through me, I'll text you the menu at noon. Pick up at the drop, cheapest in town.",
                "Mouse does dead drops. I'll pass you the menu around noon. Collect within a day or it's gone.",
                "New option: Mouse. You order through me, Mouse leaves it somewhere. Cheap, but drops get watched sometimes." };
            t["PLUG.sable.intro"] = new[] {
                "Word got around that you cook something rare. A woman called Sable wants to supply you. Daytime, {0}. Expensive, top quality.",
                "Sable, high-end plug. Days at {0}. Only deals in what you already know how to make.",
                "You're on Sable's list now. She does business by daylight at {0}. Bring real money." };
            t["PLUG.formula.act"] = new[] { "Good news. A cook I know will teach you {0}. Ingredients are at Oscar's, and you'll need the right machine.", "I got you a recipe: {0}. Check Oscar's for the gear.", "{0}. Somebody owed me, now you can make it. Buy the inputs and the machine at Oscar's." };
            t["PLUG.formula.bought"] = new[] { "Sable's notes are good. You can cook {0} now.", "{0} formula bought. Gear and inputs are at Oscar's.", "You own the {0} recipe now." };
            t["PLUG.sable.formula"] = new[] { "Guard it with your life.", "Don't share it.", "Worth every cent." };
            t["PLUG.dutch.head"] = new[] { "What you need? Stock's what's on the table.", "Quick. What are you buying?", "Tonight's got this. Take it or leave it." };
            t["PLUG.sable.head"] = new[] { "Only the best. What will it be?", "Quality costs. Choose.", "I don't do small talk. What do you need?" };
            t["PLUG.sable.nothing"] = new[] { "Come back when you know how to cook something worth my time.", "Nothing for you yet.", "Learn a recipe first. Then we talk." };
            t["PLUG.dutch.sold"] = new[] { "Pleasure.", "Don't flash it around.", "Next." };
            t["PLUG.sable.sold"] = new[] { "Enjoy.", "Discretion, please.", "A pleasure doing business." };
            t["PLUG.dutch.out"] = new[] { "That's all I've got tonight. Come back tomorrow.", "Sold out. Tomorrow.", "No more tonight. Too much heat." };
            t["PLUG.mouse.menu"] = new[] { "Mouse's menu today. Pick one and I'll set up the drop.", "Here's what Mouse has. Order and I'll tell you where.", "Mouse can drop one of these today." };
            t["PLUG.mouse.ordered"] = new[] { "Paid. Mouse will be at {0} with your package. You've got a day.", "Drop's at {0}. Mouse waits there. Don't take all day.", "Order's in. Collect at {0} within a day." };
            t["PLUG.mouse.head"] = new[] { "Psst. Your package.", "Over here. This is yours.", "Took you long enough. Here." };
            t["PLUG.mouse.bye"] = new[] { "Never saw me.", "Bye.", "Gone." };
            t["PLUG.mouse.watched"] = new[] { "That drop was watched. Somebody took pictures. Be careful.", "Cops had eyes on the drop. You got the goods, they got your face.", "The drop was burned. Expect a little heat." };
            t["PLUG.mouse.expired"] = new[] { "You never picked up. Mouse kept the package.", "Drop expired. Mouse is gone, and so is your money.", "Too slow. The package is gone." };
        }
    }
}
