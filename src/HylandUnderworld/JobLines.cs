using System.Collections.Generic;

namespace HylandUnderworld
{
    /// <summary>Side job lines (>= 3 variants each; Lines.Pick fixes one per run, avoiding the last runs' picks).</summary>
    internal static class JobLines
    {
        internal static void AddTo(Dictionary<string, string[]> t)
        {
            t["J.short"] = new[] { "You don't have the cash on you. Come back when you do.", "Short on cash? Then we're not done.", "Bring the money first." };

            // ---- The Chemist ----
            t["J.chem.vince"] = new[] {
                "There's a chemist in town, {0}. Lost his licence, kept his notebooks. He's waiting at {1}. Hear him out.",
                "{0} wants to meet you at {1}. Ex-pharma, real talent, real problems. Could be worth your while.",
                "A cook called {0} has something new. Says he'll only show it to you. {1}, today." };
            t["J.chem.head"] = new[] {
                "Nobody in Hyland can make {0}. I can, and I'll teach you. ${1:N0}, and the formula is yours.",
                "I've got a clean recipe for {0}. Cheap inputs, high margins. ${1:N0} and you never see me again.",
                "{0}. Pure, consistent, unheard of round here. My notebook for ${1:N0}." };
            t["J.chem.r.buy"] = new[] { "Smart. The notes are in the envelope.", "Pleasure. Follow the temperatures exactly.", "You won't regret it. Probably." };
            t["J.chem.r.hag"] = new[] { "Haggling? Let me think.", "You've got some nerve.", "Hm. Let's see how serious you are." };
            t["J.chem.r.no"] = new[] { "Your loss. Someone else will pay.", "Then forget you saw me.", "Fine. The offer walks with me." };
            t["J.chem.hagwin"] = new[] { "Fine, ${0:N0}. I need to leave town anyway.", "${0:N0}. You drive a hard bargain.", "All right, ${0:N0}. Don't tell anyone I folded." };
            t["J.chem.walk"] = new[] { "{0} walked. Said you insulted him. Somebody else will cook it now.", "You pushed too hard, {0} is gone. Hope it was worth it.", "{0} packed up and left town. No formula for you." };
            t["J.chem.no"] = new[] { "You passed on {0}. Your call.", "{0} is shopping the formula elsewhere now.", "Fine. {0} won't ask twice." };
            t["J.chem.done"] = new[] { "You've got the {0} formula. Get the ingredients, find a station, cook.", "{0} is yours to make now. Nobody else has it. Keep it that way.", "The chemist delivered. {0} is on your menu now." };
            t["J.chem.twist"] = new[] {
                "Problem. {0}'s old employers want him back, and they've got muscle waiting for him. Go deal with it or he talks.",
                "{0} ran from people who don't let you run. They're camped out waiting. Handle them.",
                "The people {0} used to cook for are hunting him. If they get him, they get your name too." };
            t["J.chem.saved"] = new[] { "{0}'s old crew won't bother anyone now. He sent a thank you: ${1:N0}.", "Clean work. {0} is grateful, ${1:N0} worth of grateful.", "That's the end of {0}'s problem. He paid you ${1:N0} for it." };
            t["J.chem.lost"] = new[] { "They got {0}. He talked, and your name came up.", "Too slow. {0} is gone and the cops heard a story about you.", "{0} sang for his old bosses. Expect heat." };

            // ---- Front Page ----
            t["J.rep.vince"] = new[] {
                "A reporter, {0}, has been asking about you. Waiting at {1}. Talk before it prints.",
                "{0} from the Hyland Herald wants a word. {1}. Handle it, quietly.",
                "Press. {0}. They know more than they should. Meet them at {1}." };
            t["J.rep.head"] = new[] {
                "Hyland Herald. I've got three sources and a draft about you. ${0:N0} buys a lot of fact-checking delays.",
                "My editor loves this story. Your name, your corners. Convince me it's not worth printing. ${0:N0} is convincing.",
                "I can run the piece tomorrow, or I can lose my notes. Losing notes costs ${0:N0}." };
            t["J.rep.r.pay"] = new[] { "Consider the story dead.", "Pleasure. My notes just got lost.", "Done. You were never news." };
            t["J.rep.r.feed"] = new[] { "Now that's a story. Thanks.", "A bigger fish. I like it.", "Interesting. You never told me this." };
            t["J.rep.r.threat"] = new[] { "Is that a threat? I'll quote you.", "You don't scare me.", "Careful. I write everything down." };
            t["J.rep.paid"] = new[] { "The Herald ran a story about a pothole instead. {0} kept their word.", "{0} buried the piece. Money well spent.", "No article. {0} is a professional." };
            t["J.rep.fed"] = new[] { "{0} ran a big story on the rivals. The cops are looking at them, not you.", "Front page, and not your face. {0} took the bait.", "{0}'s piece hit the rivals hard. Nice move." };
            t["J.rep.scared"] = new[] { "{0} dropped the story. Scared, quiet, gone.", "Seems {0} lost interest. Good.", "{0} left town for a while. No story." };
            t["J.rep.blowback"] = new[] { "{0}'s story on the rivals named you as the source. Both sides are angry now.", "The rival piece backfired. {0} quoted 'a local dealer'. Guess who.", "Blowback: {0} put your tip in print. The cops connected the dots." };
            t["J.rep.printed"] = new[] { "Morning paper. Front page. {0} printed it all. The cops read the paper too.", "{0} printed the story. Every cop in Hyland has your profile now.", "It ran. {0} didn't scare. Expect visitors." };

            // ---- Stolen Goods ----
            t["J.heist.hit"] = new[] {
                "Someone hit your stash, took ${0:N0} worth. Word is the thieves are holed up at {1}. Go get it back.",
                "You got robbed. ${0:N0}, gone. Thieves are bragging at {1}. Make them regret it.",
                "Bad news: your stash is ${0:N0} lighter. They're hiding at {1}. Don't let this slide." };
            t["J.heist.back"] = new[] { "You got it back, with interest: ${0:N0}. Nobody steals from you twice.", "Thieves handled, ${0:N0} recovered. That'll make the rounds.", "${0:N0} back in your pocket. Message sent." };
            t["J.heist.gone"] = new[] { "The thieves skipped town. The money's gone.", "Too late, they cleared out with your stash.", "They're gone, and so is your product. Lesson learned." };

            // ---- Copycat ----
            t["J.copy.vince"] = new[] {
                "Someone called {0} is selling junk and saying it's yours. Customers are getting sick. They're at {1}.",
                "{0} is cutting product and using your name. Find them at {1}.",
                "Your brand, someone else's garbage. {0}, at {1}. Sort it out." };
            t["J.copy.head"] = new[] {
                "Your name sells. Mine doesn't. Let me keep using it, I'll pay you ${0:N0} a day.",
                "Look, there's enough money for both of us. ${0:N0} a day and I keep my corner.",
                "Everyone wants your stuff. I just... help with supply. ${0:N0} a day for your blessing?" };
            t["J.copy.r.partner"] = new[] { "Partners. You won't regret it.", "Deal. First payment tomorrow.", "Smart business." };
            t["J.copy.r.run"] = new[] { "You want a fight? Fine!", "Big mistake.", "Come on then!" };
            t["J.copy.r.tip"] = new[] { "You wouldn't dare.", "Snitching on me? Really?", "Go ahead, nobody listens to you." };
            t["J.copy.partner"] = new[] { "You let {0} keep selling. Easy money, more eyes on your name.", "Partnered with {0}. The cut comes in daily.", "{0} is paying for your name now. Hope the quality holds." };
            t["J.copy.tip"] = new[] { "Cops picked up {0}. Some people will call that snitching.", "{0} got busted on your tip. Fewer rivals, but people talk.", "{0} is in a cell. Quiet way to win." };
            t["J.copy.won"] = new[] { "{0} is done selling in Hyland. You kept his cash: ${1:N0}.", "You ran {0} off. He left ${1:N0} behind.", "{0} won't use your name again. ${1:N0} for the trouble." };
            t["J.copy.fled"] = new[] { "{0} skipped town before you got there.", "{0} is gone. At least he's gone.", "{0} ran. Problem solved, sort of." };
            t["J.copy.cut"] = new[] { "Copycat cut came in: ${0:N0}.", "Your daily cut from the copycat: ${0:N0}.", "${0:N0}, from your new partner." };
            t["J.copy.last"] = new[] { "Last cut from the copycat: ${0:N0}. He's moving on.", "Final payment, ${0:N0}. The partnership is over.", "${0:N0}. That's the last of it." };

            // ---- Bad Debt ----
            t["J.debt.vince"] = new[] {
                "{0} owes you and thinks you forgot. They're hanging around {1}.",
                "Collect from {0}. Last seen at {1}. Don't let debts pile up.",
                "{0} has your money. Find them at {1}." };
            t["J.debt.head"] = new[] {
                "Hey, about the ${0:N0}... I can explain. Things have been tight.",
                "I know, I know. ${0:N0}. I was going to call you.",
                "Look, the ${0:N0} isn't... it's not here right now." };
            t["J.debt.r.lean"] = new[] { "Okay, okay!", "Don't do anything crazy.", "Easy!" };
            t["J.debt.r.product"] = new[] { "Here, take this, it's worth something.", "Product instead? Deal.", "I can do that." };
            t["J.debt.r.forgive"] = new[] { "Seriously? I owe you one.", "I won't forget this.", "You're a good one. I'll make it up to you." };
            t["J.debt.paid"] = new[] { "{0} found the ${1:N0} after all. Funny how that works.", "{0} paid up, ${1:N0}.", "${1:N0} from {0}. Debt cleared." };
            t["J.debt.product"] = new[] { "You took product from {0}. Worth about ${1:N0}.", "{0} paid in kind: ${1:N0} worth.", "Settled with {0} for ${1:N0} in goods." };
            t["J.debt.collected"] = new[] { "{0} learned the hard way. ${1:N0} collected.", "You got the ${1:N0} from {0}. Messy.", "{0} paid, after some convincing: ${1:N0}." };
            t["J.debt.favor"] = new[] { "{0} came through: tipped you off about a patrol route. Your file got a little thinner.", "Favour returned. {0} warned you about a stakeout.", "{0} remembered. Heads up on the cops saved you some heat." };
            t["J.debt.ran"] = new[] { "{0} ran off with your money.", "{0} skipped. You won't see that money.", "Gone. {0} and the cash." };

            // ---- The Package ----
            t["J.cour.vince"] = new[] {
                "{0} has a delivery job. Good pay, no questions. They're at {1}.",
                "Courier work from {0}. Meet at {1}. Don't open anything.",
                "{0} needs a driver they can trust. {1}." };
            t["J.cour.head"] = new[] {
                "One package, one drop, ${0:N0}. Don't open it, don't stop.",
                "Simple job. Take this across town. ${0:N0} when it arrives.",
                "I need it delivered today. ${0:N0}. Interested?" };
            t["J.cour.r.take"] = new[] { "Good. The receiver knows you're coming.", "Don't be late.", "Clock's ticking." };
            t["J.cour.r.ask"] = new[] { "...You really want to know?", "Curious type. Hm.", "That's not how this works." };
            t["J.cour.r.pass"] = new[] { "Plenty of others want the money.", "Your loss.", "Forget I asked." };
            t["J.cour.double"] = new[] { "Fine. You know what's in it now, so the price went up: ${0:N0}.", "Since you asked, it's worth more. ${0:N0}.", "Knowing costs me. ${0:N0}, and keep quiet." };
            t["J.cour.nosy"] = new[] { "{0} found another courier. Too many questions.", "{0} pulled the job. Nosy people make them nervous.", "Job's off. {0} didn't like the questions." };
            t["J.cour.pass"] = new[] { "You passed on {0}'s job.", "{0} will find another driver.", "No package for you. Fine." };
            t["J.cour.recidle"] = new[] { "You got it? Give it here.", "About time.", "Quick. Hand it over." };
            t["J.cour.sting"] = new[] { "The receiver was wearing a wire. You dumped the package and ran, but {0}'s job is on file now.", "It was a setup. Cops were watching the drop. You got away, barely.", "Sting operation. {0} was being watched. Your face is in a report." };
            t["J.cour.paid"] = new[] { "Delivered. {0} paid ${1:N0}.", "Package dropped. ${1:N0} from {0}.", "{0} is happy. ${1:N0} in your pocket." };
            t["J.cour.late"] = new[] { "You never made the drop. {0} is unhappy, and someone noticed the package.", "Missed delivery. {0} won't call again.", "{0}'s package sat too long. People noticed." };

            // ---- Skimming ----
            t["J.skim.vince"] = new[] {
                "Your numbers don't add up. {0} has been skimming. They're at {1}, acting like nothing happened.",
                "{0} is stealing from you, a little every day. Go see them at {1}.",
                "Count's short again, and it's {0}. {1}. Handle it." };
            t["J.skim.head"] = new[] {
                "Boss? I... okay. It was ${0:N0}. I was going to pay it back.",
                "You know, don't you. ${0:N0}. I needed it.",
                "Look, ${0:N0} isn't much. Everybody skims a little." };
            t["J.skim.r.example"] = new[] { "Wait, no, I can fix this!", "You're going to have to catch me!", "Don't!" };
            t["J.skim.r.dock"] = new[] { "Fair. It won't happen again.", "Okay. That's fair.", "I'll take it." };
            t["J.skim.r.slide"] = new[] { "You're the best, boss.", "I owe you.", "Thanks. Really." };
            t["J.skim.won"] = new[] { "Everyone heard what happened to {0}. Nobody skims now. You got back ${1:N0}.", "{0} learned. ${1:N0} recovered, and the crew got the message.", "Example made. {0} paid back ${1:N0}." };
            t["J.skim.docked"] = new[] { "You docked {0}'s pay, ${1:N0}. They're sulking but working.", "{0} paid ${1:N0} from their cut.", "Docked {0} ${1:N0}. Back to work." };
            t["J.skim.slide"] = new[] { "You let {0} slide. Another ${1:N0} went missing this week.", "Soft touch. {0} took another ${1:N0}.", "{0} thanks you by skimming ${1:N0} more." };
            t["J.skim.rat"] = new[] { "{0} was angry about the cut. They went to the cops.", "Bad news: {0} talked. Payback for the docked pay.", "{0} got picked up and sang. Your name came up." };
            t["J.skim.ran"] = new[] { "{0} ran before you got there.", "{0} skipped town with what they took.", "Gone. {0} won't be skimming from you again, at least." };

            // ---- The Witness ----
            t["J.wit.vince"] = new[] {
                "Someone, {0}, saw you deal and wants to testify. They're at {1}. Fix it before the hearing.",
                "{0} is talking to the DA about you. Find them at {1}.",
                "A witness: {0}. Meeting the prosecutor tomorrow. Catch them at {1}." };
            t["J.wit.head"] = new[] {
                "I know who you are. I saw everything. I'm not afraid of you.",
                "Stay back. The DA knows I'm here.",
                "I just want to do the right thing. What do you want?" };
            t["J.wit.r.pay"] = new[] { "That's... a lot of money. Fine.", "I always wanted to see the coast.", "I'll be gone by tonight." };
            t["J.wit.r.scare"] = new[] { "Okay, okay, I didn't see anything!", "You don't scare me. Much.", "Please, leave my family out of it." };
            t["J.wit.r.ignore"] = new[] { "See you in court.", "Good. Then I'll talk.", "Your choice." };
            t["J.wit.paid"] = new[] { "{0} took the money and a bus out of town. Case weakened.", "{0} is gone. No witness, no case.", "The witness, {0}, moved away. Money talks." };
            t["J.wit.scared"] = new[] { "{0} told the DA they can't remember a thing.", "{0} withdrew their statement.", "{0} won't testify. They're too scared." };
            t["J.wit.testified"] = new[] { "{0} testified. Your file just got a lot thicker.", "The hearing happened. {0} named you.", "{0} talked. Every word went in the file." };

            // ---- Hijack ----
            t["J.hij.vince"] = new[] {
                "{0} sells information. Says they know where a rival shipment sits. {1}.",
                "A tipster, {0}, has something on the rivals. Meet at {1}.",
                "{0} wants to sell you a rival's stash location. {1}." };
            t["J.hij.head"] = new[] {
                "Rival stash, lightly guarded, tonight only. ${0:N0} for the address.",
                "I know where the goods are. ${0:N0} and it's yours.",
                "Three guys, one stash, lots of cash. ${0:N0} for the location." };
            t["J.hij.r.buy"] = new[] { "Good luck. You'll need it.", "Address is in your pocket. Go now.", "Don't say where you heard it." };
            t["J.hij.r.sell"] = new[] { "Huh. Smart, actually.", "Cops pay too? Fine.", "Clever." };
            t["J.hij.r.pass"] = new[] { "Someone else will take it.", "Suit yourself.", "Your loss." };
            t["J.hij.go"] = new[] { "Stash is at {0}. Hit it hard, get out fast.", "{0}. Their goods, your pockets. Go.", "Rival stash at {0}. Make it quick." };
            t["J.hij.won"] = new[] { "Clean hit. ${0:N0} worth of their goods are yours now. They'll be looking.", "${0:N0} lifted from the rivals. Someone will want revenge.", "Hijack done: ${0:N0}. Rivals bleeding, cops curious." };
            t["J.hij.missed"] = new[] { "Too late, they moved the stash.", "The shipment is gone. Window closed.", "Missed it. They cleared out." };
            t["J.hij.sold"] = new[] { "Cops raided the rival stash on your tip. ${1:N0} from the department's informant fund.", "Rivals got busted. You got ${1:N0} and some goodwill.", "Tip sold to the police for ${1:N0}. Rivals hit hard." };
            t["J.hij.pass"] = new[] { "You passed on {0}'s tip.", "{0} sold the tip to someone else.", "No hijack. {0} moved on." };

            // ---- Cartel Tax ----
            t["J.tax.vince"] = new[] {
                "The Benzies sent a collector, {0}. Wants a cut of everything. They're at {1}.",
                "Cartel's knocking. {0} at {1}. Decide how much you want to pay for peace.",
                "{0} collects for the Benzies. They want to see you at {1}." };
            t["J.tax.head"] = new[] {
                "Business is good for you. Good business pays tax. ${0:N0}.",
                "The family takes a share on this side of town. Yours is ${0:N0}.",
                "${0:N0}, and nobody gets hurt. Simple." };
            t["J.tax.r.pay"] = new[] { "Smart. See you next season.", "Pleasure.", "Good. Very good." };
            t["J.tax.r.neg"] = new[] { "Negotiate? Let me hear it.", "Bold.", "You've got nerve." };
            t["J.tax.r.no"] = new[] { "Wrong answer.", "You'll regret this.", "We'll take it another way, then." };
            t["J.tax.paid"] = new[] { "The cartel is happy. For now.", "Tax paid. {0} won't bother you this month.", "Peace bought from {0}." };
            t["J.tax.half"] = new[] { "{0} took ${1:N0}. Half price peace.", "Negotiated: ${1:N0} to {0}.", "{0} settled for ${1:N0}." };
            t["J.tax.war"] = new[] { "You said no. Their enforcers are gathering at {0}. Hit them first.", "Benzie muscle at {0}, coming for their tax. Get there first.", "{0}. That's where their collectors are. Make them think twice." };
            t["J.tax.won"] = new[] { "The cartel's enforcers are down. {0} won't ask again soon.", "You beat the collectors. The Benzies will remember.", "Message sent to {0}: no tax." };
            t["J.tax.taken"] = new[] { "{0}'s men took it the hard way: ${1:N0} from your cash.", "You didn't pay, so they took ${1:N0}. With interest.", "The cartel collected ${1:N0} themselves." };

            // ---- The Rookie ----
            t["J.rook.vince"] = new[] {
                "Kid called {0} keeps asking for you. Wants in. At {1}.",
                "{0}, young, hungry, no record. Wants to work. {1}.",
                "There's a rookie, {0}, waiting at {1}. Could be useful. Could be trouble." };
            t["J.rook.head"] = new[] {
                "I can sell anything. Give me a corner, I'll prove it.",
                "Everybody says you're the one to work for. I'm ready.",
                "I need the money. I'll work hard, I swear." };
            t["J.rook.r.quiet"] = new[] { "I won't let you down.", "Quiet corner. Got it.", "Thanks, boss!" };
            t["J.rook.r.busy"] = new[] { "The busy one? Yes!", "Big money. Let's go.", "I'll own that corner." };
            t["J.rook.r.home"] = new[] { "Fine. Someone else will hire me.", "Your loss.", "Okay..." };
            t["J.rook.hired"] = new[] { "{0} is on a quiet corner. Small money, low risk.", "{0} starts tomorrow. Quiet spot.", "Rookie {0} hired. Keep an eye on them." };
            t["J.rook.busy"] = new[] { "{0} is on a busy corner. Good money, cops everywhere.", "{0} took the hot corner. Let's see.", "High traffic for {0}. High risk." };
            t["J.rook.home"] = new[] { "You sent {0} home.", "{0} will try someone else.", "No rookie. Fine." };
            t["J.rook.cut"] = new[] { "Cut from the corner: ${0:N0}.", "Rookie money: ${0:N0}.", "The kid brought in ${0:N0} today." };
            t["J.rook.last"] = new[] { "Last payment from the rookie: ${0:N0}. They're moving on.", "${0:N0}. The kid quit after that.", "Final cut from the rookie, ${0:N0}." };
            t["J.rook.bust"] = new[] { "The rookie got busted. They didn't keep quiet.", "Cops picked up the kid on the corner. Expect questions.", "Your rookie got arrested and talked." };

            // ---- Fight Night ----
            t["J.fight.vince"] = new[] {
                "{0} runs an underground fight ring. Bets tonight at {1}.",
                "Fight night, hosted by {0}. {1}. Bring cash.",
                "{0} has a ring going. Meet at {1} if you feel lucky." };
            t["J.fight.head"] = new[] {
                "Bets are ${0:N0}. Favourite pays small, underdog pays big. Or you could step in yourself.",
                "Tonight's card is hot. ${0:N0} a bet. Or fight, if you've got the guts.",
                "${0:N0} to play. Who's it going to be?" };
            t["J.fight.r.bet"] = new[] { "Bet's in.", "Good luck.", "Let's see." };
            t["J.fight.r.ring"] = new[] { "Ha! Gloves off, champ.", "The crowd will love this.", "Get in there." };
            t["J.fight.favwin"] = new[] { "Favourite won. You collect ${0:N0}.", "Easy money: ${0:N0}.", "Safe bet paid ${0:N0}." };
            t["J.fight.dogwin"] = new[] { "The underdog won! ${0:N0} for you.", "Huge upset. You take ${0:N0}.", "Long shot came in: ${0:N0}." };
            t["J.fight.lose"] = new[] { "Your fighter went down. ${0:N0} gone.", "Lost the bet, ${0:N0}.", "Bad pick. ${0:N0} lost." };
            t["J.fight.won"] = new[] { "You won the fight. The pot is yours: ${0:N0}.", "Knockout. ${0:N0} and a reputation.", "Champion for a night: ${0:N0}." };
            t["J.fight.noshow"] = new[] { "You never showed. {0} gave your slot away.", "No-show. {0} isn't impressed.", "{0} says you chickened out." };
        }
    }
}
