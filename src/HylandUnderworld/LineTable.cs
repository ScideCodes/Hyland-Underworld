using System.Collections.Generic;

namespace HylandUnderworld
{
    /// <summary>Vince's written variants (noir, terse). Placeholders {0},{1}... carry the numbers/names; every key has >= 3 variants.</summary>
    internal static class LineTable
    {
        static LineTable() { InPersonLines.AddTo(T); JobLines.AddTo(T); PlugLines.AddTo(T); RaidLines.AddTo(T); }

        internal static readonly Dictionary<string, string[]> T = new Dictionary<string, string[]>
        {
            // ---------- Act 1 ----------
            ["A1.start"] = new[] {
                "Name's Vince Marlow. I used to wear a badge, now I keep people like you out of cuffs. You've been noisy lately. {0} and I'll know you're serious.",
                "Vince Marlow. Ex-cop, current problem solver. I've been reading about you, and not in the papers. {0}. Then we talk.",
                "You don't know me. I know you. Vince Marlow, retired from the force, not from the game. Prove you're worth the trouble: {0}." },
            ["A1.beat1"] = new[] {
                "Not bad. Cash talks. Now the hard part: the cops keep a file on you and it grows when people see you deal. Keep it under {0} for {1} days. Check how you're doing, I'll be watching.",
                "That'll do. Money's the easy half. The file the cops keep on you is the hard half. Under {0}, {1} days running. I'm counting.",
                "You can earn. Good. Can you hide? Keep your Case File below {0} for {1} days and we'll see." },
            ["A1.offer"] = new[] {
                "You kept your head down. Here's the deal. Work with me: I bury your file twice as fast and keep the badges off your back. My price is ten percent of what you earn, taken every day. Or walk alone, keep every dollar, and carry the heat yourself. Choose.",
                "Two doors. Mine: ten percent of your daily take, and in return your Case File melts twice as fast. Yours: every dollar stays in your pocket, and so does every siren. Pick.",
                "Time to choose. Take my protection: ten percent of what you make each day, and the file drains at double speed. Or go solo, keep it all, and let the heat pile up at its own pace." },
            ["A1.in"] = new[] {
                "Smart. From now on I take ten percent of each day's earnings. In return, your name gets lost in paperwork.",
                "Good call. Ten percent, every day, and the paperwork on you starts going missing.",
                "Deal. My cut comes off the top every evening. Your file will shrink twice as fast." },
            ["A1.alone"] = new[] {
                "Your funeral, kid. Every dollar is yours, and so is every siren.",
                "Suit yourself. Nobody takes a cut, nobody covers for you either.",
                "Alone, then. Keep your money. Keep your problems too." },
            ["A1.end"] = new[] {
                "Heads up. Somebody in your customer list is talking to the cops. I'll have a name soon. Stay close to your phone.",
                "Word on the street: one of your customers is wearing the cops' colours. I'm digging. Keep your phone close.",
                "Something's off. A name on your list is feeding the law. Give me time." },
            ["Cut.take"] = new[] {
                "Evening tally. You cleared ${1:N0} today. My ten percent: ${0:N0}. Already taken.",
                "Ten percent of ${1:N0} is ${0:N0}. Consider it protection money.",
                "Settled up for today. ${0:N0} to me, the rest is yours." },

            // ---------- Act 2 ----------
            ["A2.start"] = new[] {
                "Remember the leak? I've got ears on it. Give me a few days. I'll send what I find.",
                "Somebody on your list is talking. I'm pulling threads. Expect scraps from me, one a day.",
                "The leak is real. I'll feed you what I learn, a piece at a time. Ask your customers about the cops too, someone will slip." },
            ["A2.cl.region"] = new[] {
                "A scrap: our rat deals out of {0}. Think about who you serve there.",
                "Word is the rat lives and works around {0}. Check your regulars there.",
                "Whoever it is, they're based in {0}. That's one clue." },
            ["A2.cl.initial"] = new[] {
                "Another scrap: the first name starts with '{0}'. That narrows it.",
                "The rat's first name starts with '{0}'. Write that down.",
                "One more thing. First initial '{0}'. Make of it what you will." },
            ["A2.cl.last"] = new[] {
                "Their last name starts with '{0}'. That's from a file, not a rumour.",
                "Surname begins with '{0}'. The paperwork was clear on that.",
                "Got a look at a record: the last name starts with '{0}'." },
            ["A2.cl.len"] = new[] {
                "Their first name is {0} letters long. Count on your fingers.",
                "Short or long? The rat's first name runs {0} letters.",
                "A clerk let it slip: first name, {0} letters." },
            ["A2.accuse"] = new[] {
                "I've got three names. One of them is wearing a wire in spirit. Pick right, or the cops get a free show.",
                "Three suspects on my desk. Only one is the rat. Guess wrong and the cops hear you shouting.",
                "Here's the shortlist. Be sure before you name anyone." },
            ["A2.right"] = new[] {
                "That's the one. Now it's your call what to do about it.",
                "Good eye. The rat's confirmed. Time to decide how to deal with it.",
                "You got it. Now handle it your way." },
            ["A2.wrong"] = new[] {
                "Wrong. You just made noise about an innocent and the cops noticed. It was {0} all along. Damage control now.",
                "Wrong name. The cops saw you swing at the wrong person. The rat was {0}. Clean this up.",
                "Not them. {0} was the rat. And now your file is thicker." },
            ["A2.deal"] = new[] {
                "{0} is the rat. Pay them ${1:N0} to shut up, scare them, or feed them fake info. Money is clean, fists are loud, lies are a gamble.",
                "Here's where it stands: {0} is feeding the cops. ${1:N0} buys silence. Fists buy fear. A lie buys time, maybe.",
                "{0}. That's your rat. You can pay ${1:N0}, rough them up, or plant a story. Your call." },
            ["A2.short"] = new[] {
                "You're short. I need ${0:N0} in cash. Come back when you've got it.",
                "Not enough cash. ${0:N0}, in hand. I'll wait.",
                "${0:N0}. Cash. You don't have it yet." },
            ["A2.pay"] = new[] {
                "Money talks. They won't say a word. Not to you, not to the cops.",
                "It's done. A quiet envelope and a quieter rat.",
                "Paid. They've suddenly forgotten your name." },
            ["A2.scare"] = new[] {
                "Find {0}. Make sure they remember it. Don't kill anyone, I'm not cleaning that up.",
                "{0} needs a lesson. Knock them out and walk away. Nothing permanent.",
                "Go see {0}. Be persuasive. Leave the body count at zero." },
            ["A2.scared"] = new[] {
                "Word is they're done talking. Messy, but it works. Remember this is how people see you now.",
                "The rat's gone quiet. So has half the street. They saw what you did.",
                "That settles it. Nobody talks. Everybody remembers." },
            ["A2.fake"] = new[] {
                "I'll plant a story with them. Let it cook for a day and we'll see if it holds.",
                "A lie, then. I'll feed it to them tonight. Check back tomorrow.",
                "Fake info, hand-delivered. Give it a day to work, or to blow up." },
            ["A2.fakebad"] = new[] {
                "Bad news. The rat smelled it and ran straight to the cops. Your file just got fatter.",
                "It blew up. The rat saw through it and took the whole thing to the police.",
                "They didn't buy it. Worse, they sold it. The cops have a new chapter on you." },
            ["A2.fakegood"] = new[] {
                "The rat swallowed it whole. Cops are chasing ghosts now.",
                "It held. The cops are digging in the wrong yard.",
                "Perfect. The rat passed it on, word for word. The law's lost." },
            ["A2.end"] = new[] {
                "One more thing. A crew from out of town, {0}, has been sniffing around Hyland Point. Keep your eyes open.",
                "Outsiders are on the way. {0}. They don't ask permission. Watch your corners.",
                "New trouble: {0} just crossed into Hyland Point. Stay sharp." },

            // ---------- Act 3 ----------
            ["A3.start"] = new[] {
                "{0} have set up on the east side. They want your corners. Show them this is your turf: {1}, and they'll see you're not folding.",
                "New crew in town: {0}. They're eyeing your corners. Stand your ground: {1}, and make some noise.",
                "{0} just rolled in, hungry. If you want to keep your turf, {1}. Nothing speaks louder." },
            ["A3.offer"] = new[] {
                "{0} are asking for a cut of every corner. Two ways out: hit their stash house and hope it sticks (cops will notice), or pay ${1:N0} tribute and keep the peace for now.",
                "{0} want a tax on your corners. Burn their stash and take your chances, or hand over ${1:N0} and keep the peace a while longer.",
                "Their message from {0}: pay or bleed. ${1:N0} tribute buys quiet. A fire at their stash house buys a fight." },
            ["A3.sab"] = new[] {
                "Good. Hit their stash and burn it. Expect them to hit back by tomorrow.",
                "Their stash goes up in smoke tonight. Then we wait for the answer. It comes tomorrow.",
                "Light it up like a flare. They'll know it was you by morning." },
            ["A3.short"] = new[] {
                "You're short. They want ${0:N0} in cash. Come back when you have it.",
                "${0:N0} in cash, that's the price. You're not there yet.",
                "Not enough on you. ${0:N0}. I'll ask again later." },
            ["A3.pay"] = new[] {
                "Tribute paid. {0} will leave your dealers alone for now. Don't mistake that for respect.",
                "The envelope's delivered. {0} are quiet. It won't last.",
                "Handled. {0} take the money and smile. Smiles like that don't mean friendship." },
            ["A3.shake"] = new[] {
                "The sabotage didn't hold. {1} shook down your dealers and took ${0:N0}. They'll be back.",
                "It fizzled. {1} came for your dealers and walked off with ${0:N0}.",
                "The fire went out too fast. {1} took ${0:N0} off your people to make a point." },
            ["A3.limp"] = new[] {
                "{0} are limping. Your dealers walked the streets untouched today.",
                "The sabotage worked. {0} spent the day licking wounds. Your people were left alone.",
                "{0} are hurt and quiet. Good day for business." },
            ["A3.quiet"] = new[] {
                "Quiet day. Your tribute bought you peace. {0} still hold their corners.",
                "Nothing happened. That's what tribute buys. {0} are still out there.",
                "A calm one. {0} kept their word, for now." },
            ["A3.end"] = new[] {
                "Bad timing. A state task force just opened a file on Hyland Point. Cops, feds, the lot. Be careful.",
                "As if that wasn't enough: a state task force is circling Hyland Point. Feds and cops, working together.",
                "Now the law gets serious. A task force, state level, has your neighbourhood on a whiteboard." },

            // ---------- Act 4 ----------
            ["A4.offer"] = new[] {
                "{0} runs the task force. Three options. Grease the courthouse and precinct contacts (${1:N0}, cuts the Case File). Break into the evidence room: {2}% it works, a failure puts a target on you. Or sit tight and hope they've got nothing.",
                "{0} is building the case. You can buy the courthouse for ${1:N0}, burn the evidence room ({2}% clean, a miss paints a target on you), or sit tight and pray.",
                "The task force answers to {0}. Pay ${1:N0} to quiet the chain. Or hit the evidence room, {2}% to pull it off. Or do nothing and hope." },
            ["A4.short"] = new[] {
                "You're short. The contacts want ${0:N0} in cash. Come back when you have it.",
                "${0:N0} in cash or no deal. You're light.",
                "The contacts don't do credit. ${0:N0}, cash, when you have it." },
            ["A4.bribe"] = new[] {
                "Money's in the right pockets. They'll go quiet for a few days.",
                "The chain's greased. Expect a quiet few days.",
                "Done. The right people just got a little richer." },
            ["A4.burnok"] = new[] {
                "The evidence room went up clean. Their case just lost its spine.",
                "In and out. The files are ash and nobody saw a thing.",
                "Clean job. The case is missing its best pages." },
            ["A4.burnfail"] = new[] {
                "It went sideways. {0} knows someone hit the room. Expect heat.",
                "Alarm tripped. {0} will want a name for this. Yours is high on the list.",
                "Botched. The room's sealed and {0} is furious." },
            ["A4.ride"] = new[] {
                "Your call. Keep your head down and your product moving.",
                "Sit tight, then. Don't give them anything new.",
                "Nothing done. Stay quiet and hope the paperwork stalls." },
            ["A4.stall50"] = new[] {
                "They have enough for checkpoints and a few arrests but not for you. Not yet.",
                "The task force has a thin file. Checkpoints, sure. A warrant, no.",
                "Close, but not close enough. They'll settle for harassing your corners." },
            ["A4.stall"] = new[] {
                "The task force stalled. No warrant, no raid. You got lucky.",
                "Nothing from the task force. No warrant. Breathe.",
                "They've got nothing yet. The judge said no." },
            ["A4.raid"] = new[] {
                "{0} raided you. Cuffs, a night in holding. Bail is ${1:N0} cash and the lawyer will bury part of the file.",
                "They came at dawn, {0} leading. You spent the night in a cell. Bail's ${1:N0}, and the lawyer will shred part of the case.",
                "{0} got the warrant. You spent the night in holding. ${1:N0} cash keeps you out, and a lawyer gets some of the file lost." },
            ["A4.shortbail"] = new[] {
                "Bail is ${0:N0} cash. You don't have it yet. I'll ask again.",
                "${0:N0} to walk out. You're short. I'll check back.",
                "No cash, no door. ${0:N0}. I'll ask again." },
            ["A4.free"] = new[] {
                "You're out. The lawyer made some of the file disappear.",
                "Free again. The lawyer lost a few pages along the way.",
                "Back on the street. Part of your file didn't make it out of court." },
            ["A4.end"] = new[] {
                "Heard something worse. {0} and the Benzies are both moving on Hyland Point. Pick a side or take them both. A war's coming.",
                "It's not over. {0} and the Benzies are lining up on Hyland Point. A war. Pick your side, or play both.",
                "The next storm: {0} versus the Benzies, and you in the middle. Think about who you stand with." },

            // ---------- Act 5 ----------
            ["A5.offer"] = new[] {
                "It's war. Benzies: bigger, older, and they own the region. {0}: hungry. Pick one and ride, or play both and hope neither finds out.{1}",
                "War. The Benzies have the guns and the history. {0} have nothing to lose. Choose your colours, or wear both.{1}",
                "Both sides are moving. The Benzies hold the region. {0} want it. Pick one, or juggle the pair.{1}" },
            ["A5.fl.tribute"] = new[] {
                "You paid {0} tribute, so they think you're theirs.",
                "{0} took your tribute and consider you family.",
                "{0} have your money, so they expect your loyalty." },
            ["A5.fl.sab"] = new[] {
                "You hit {0}'s stash, so they'd shoot you on sight.",
                "{0} remember the fire at their stash. They want a name, and it's yours.",
                "Burning {0}'s stash made you a target." },
            ["A5.fl.arrest"] = new[] {
                "Both sides know you went down with the task force. They smell weakness.",
                "The arrest is common knowledge. Both sides think you're soft.",
                "Everybody heard about the raid. Weakness is blood in the water." },
            ["A5.fl.violent"] = new[] {
                "Word got round about the rat. Some respect you for it, some cross the street.",
                "What you did to the rat is a story people tell. Not all of them smile.",
                "The rat business made you a name. Good for fear, bad for friends." },
            ["A5.fl.vince"] = new[] {
                "Everybody knows my name is tied to yours. That cuts both ways.",
                "They know you work with me. That opens some doors and closes others.",
                "Being my man earns respect from some, and a bounty from others." },
            ["A5.b"] = new[] {
                "The Benzies take you in. Their guns, your corners. It's already kicking off.",
                "The Benzies want you on the wall. It begins now.",
                "You ride with the old guard. The streets find out what that means tonight." },
            ["A5.c"] = new[] {
                "{0} shake your hand. Underdogs, but they fight dirty. It's already kicking off.",
                "{0} welcome you. Underdogs with sharp teeth. It starts now.",
                "You stand with {0}. They're hungry, and tonight it shows." },
            ["A5.both"] = new[] {
                "Two handshakes, two lies. Stay sharp, it's already kicking off.",
                "You're smiling at both sides. Try to remember which is which. It starts now.",
                "Two promises, one pair of hands. Tonight we find out if it holds." },
            ["A5.winb"] = new[] {
                "The Benzies held the docks. Your cut: ${0:N0}. {1} are done in Hyland Point.",
                "The Benzie line held. You get ${0:N0}. {1} are finished here.",
                "A Benzie victory. ${0:N0} for your trouble. {1} left town in a hurry." },
            ["A5.winc"] = new[] {
                "{1} tore through the Benzie crews. Your cut: ${0:N0}. The old guard is bleeding.",
                "{1} took the night. You're paid ${0:N0}. The Benzies are on their heels.",
                "An upset: {1} broke the Benzies. ${0:N0} lands in your hand." },
            ["A5.winboth"] = new[] {
                "You fed both sides and bled them dry. ${0:N0} in your pocket. Somebody figured out whose war that was.",
                "Both sides paid you. ${0:N0} richer. Now one of them has done the math.",
                "The double game worked. ${0:N0}, and two enemies who just worked out you're not a friend." },
            ["A5.loss"] = new[] {
                "Your side lost the night. ${0:N0} gone, and the shooting put the cops on your doorstep.",
                "A bad night. Your side folded, you're ${0:N0} lighter, and the cops heard every shot.",
                "You backed the wrong horse. ${0:N0} down, sirens up." },
            ["A5.lossboth"] = new[] {
                "They both figured out the game. Lost ${0:N0} and half your corners. The cops saw everything.",
                "Two sides, one conclusion: you lied. ${0:N0} gone, corners lost, and the cops watched it all.",
                "The double game collapsed. ${0:N0} lost. Everybody hates you now." },
            ["A5.end"] = new[] {
                "The dust is settling. Time to decide how this ends: take the whole city, cash out clean, sell everyone out, or go down. Whatever you've built, it's coming due.",
                "Smoke's clearing. There are four ways this ends: own the city, vanish clean, flip on everyone, or get caught. What you built decides it.",
                "The war's over. Now the real question: how do you want to finish? What you've done is about to be counted." },

            // ---------- Act 6 ----------
            ["A6.arrest"] = new[] {
                "They kicked in the door while I was dialling. It's over, the file is full.",
                "Too late. The file's full and the door's off its hinges.",
                "I was going to offer you a way out. The cops got there first." },
            ["A6.intro"] = new[] {
                "This is the end of the road. ",
                "Last chapter. ",
                "Everything comes down to now. " },
            ["A6.k1"] = new[] {
                "You won the war and you're sitting on a pile, the city is yours if you want it. ",
                "You beat them and you've got the cash. The city's there for the taking. ",
                "The war's yours and so is the money. Take the city if you dare. " },
            ["A6.k2"] = new[] {
                "You won the war. Get ${0:N0} together and the city is yours. ",
                "You won the war, but a crown costs ${0:N0}. Bring it. ",
                "The war was yours. Show me ${0:N0} in cash and the city follows. " },
            ["A6.c1"] = new[] {
                "I can wipe your file for ${0:N0}, you walk away clean. ",
                "For ${0:N0} I make your file vanish and you walk. ",
                "${0:N0} buys a clean slate. I can do it today. " },
            ["A6.c2"] = new[] {
                "Bring me ${0:N0} and I can wipe your file. ",
                "A clean exit costs ${0:N0}. Come back with it. ",
                "${0:N0} would erase you from the books. You're not there. " },
            ["A6.inf.a"] = new[] {
                "Or the task force would love a name like yours against the cartel. ",
                "Or you could flip. The task force wants a name like yours. ",
                "Or you talk. The task force is waiting to hear names. " },
            ["A6.inf.b"] = new[] {
                "Right now the task force would love a name like yours against the cartel. ",
                "For now there's one door open: flipping on the cartel. ",
                "Right now your only way out is a deal with the task force. " },
            ["A6.hurry"] = new[] {
                "Hurry, your file is thick and they're close.",
                "Decide fast. Your file is thick and they're at the door.",
                "Don't wait. Your file is almost full." },
            ["A6.choose"] = new[] {
                "Choose.",
                "Pick one.",
                "Make your move." },
            ["A6.noking"] = new[] {
                "You don't have what it takes to run the city. Not yet.",
                "The city needs more than you have. Not yet.",
                "Not enough. You can't run Hyland Point like this." },
            ["A6.noclean"] = new[] {
                "I need ${0:N0} in cash to make that file disappear.",
                "Cash is ${0:N0}. Not a dollar less.",
                "${0:N0} to erase the file. You don't have it." },
            ["A6.tk"] = new[] {
                "Every corner, every crew, every cop on the payroll. Hyland Point is yours, boss.",
                "You run it all now. Streets, crews, the badges that look away. Congratulations, boss.",
                "The city belongs to you. Every corner, every favour. Don't let it go to your head." },
            ["A6.tc"] = new[] {
                "Done. The file's gone, the cops forgot your name. Go enjoy a quiet life.",
                "Finished. Your file is gone and so is your name in their records. Enjoy the quiet.",
                "Clean as a whistle. Walk out and don't look back." },
            ["A6.ti"] = new[] {
                "You gave them names, dates, stash houses. The cartel's finished and so is your empire, but you're free.",
                "The cartel fell on your word. Your empire went with it. At least you're free.",
                "They took every name you gave them. You lost the business, you kept your skin." },
            ["A6.tp"] = new[] {
                "They got you. Fine paid, time served in a blink. When you get out, the file's reset, but they took a chunk of everything you had.",
                "It's over. They took you in, you paid the fine, and the file's reset. So is most of your money.",
                "Locked up, then released. The file's wiped, the bankroll isn't." },

            // ---------- world events ----------
            ["WE.crackdown"] = new[] {
                "Brass ordered a crackdown today. More patrols, more eyes. Keep your head down.",
                "Crackdown today. The streets are crawling with blue. Lie low.",
                "Word from inside: a push against dealers today. Extra cars on every corner." },
            ["WE.shortage"] = new[] {
                "Suppliers are running dry today. Expect grumbling. Nothing to do but wait it out.",
                "Supply's thin today. Customers will complain. Ride it out.",
                "Nothing's moving at the suppliers. Short day for everybody." },
            ["WE.festival"] = new[] {
                "There's a festival in town. Crowds everywhere, and every one of them has a phone. Watch who sees you.",
                "A street festival today. Thick crowds, nosy phones. Be careful who watches.",
                "Festival in Hyland Point. Great for foot traffic, bad for privacy." },
            ["WE.crash"] = new[] {
                "Market's tanked today. Street prices are soft. Don't expect fat margins.",
                "Prices dropped on the street today. Margins are thin.",
                "A soft market. Nobody's paying what they used to." },
            ["WE.quiet"] = new[] {
                "Quiet night out there. The cops took a break. Enjoy it while it lasts.",
                "Not a patrol in sight. Somebody upstairs called off the dogs for the night.",
                "A strangely calm day. The file on you gathers some dust." },
            ["WE.press"] = new[] {
                "A reporter is asking questions about Hyland Point. Your name isn't in it. Yet.",
                "Press is sniffing around the neighbourhood. Don't give them a face.",
                "Local news is running a drug story. The cops love attention. So do I, usually." },

            // ---------- side events ----------
            ["SE.short"] = new[] {
                "You couldn't cover it. Opportunity gone.",
                "No cash on you, so the offer walked away.",
                "You were short. They won't wait." },
            ["SE.bribe"] = new[] {
                "A crooked cop from the precinct wants ${0:N0} to lose some paperwork on you. Pay him or tell him to get lost.",
                "There's a badge on the take. ${0:N0} makes a page of your file vanish. Refuse and he gets nasty.",
                "A patrol sergeant is offering a favour for ${0:N0}. Crooked, but cheap." },
            ["SE.bribe.pay"] = new[] {
                "Envelope passed. A few pages of your file went missing.",
                "The sergeant pocketed ${0:N0} and made a call. Your file shrank.",
                "Paid. The paperwork is lighter." },
            ["SE.bribe.no"] = new[] {
                "You sent him away. He didn't like it. Expect extra attention.",
                "He left angry. A cop with a grudge talks.",
                "Refused. He'll remember you." },
            ["SE.patrol"] = new[] {
                "A friendly tip: there's a patrol sweep at the north end. You dodged it. Case File takes a breather.",
                "My guy at dispatch says a patrol is heading your way. You avoided them. Slight relief for your file.",
                "Word came in early about a patrol. You were somewhere else. The file stays thin." },
            ["SE.bigorder"] = new[] {
                "A customer wants a big order, ${0:N0} cash on the spot. Fast money, but somebody will notice a deal that size.",
                "Big buyer on the line. ${0:N0} for a single order. Tempting, and risky.",
                "A regular is offering ${0:N0} for a bulk deal. Lots of eyes will see it." },
            ["SE.bigorder.take"] = new[] {
                "Order filled. ${0:N0} in your pocket. A few too many people saw it.",
                "Cash received, ${0:N0}. The street talks, though.",
                "The deal went through. ${0:N0} richer and a little hotter." },
            ["SE.bigorder.pass"] = new[] {
                "You passed. The money found another hand.",
                "No deal. Safe, if boring.",
                "You let it go. Somebody else will take it." },
            ["SE.snitch"] = new[] {
                "Rumour says somebody saw you do something and is telling the cops. Squash it for ${0:N0}, or ignore it.",
                "A snitch is talking. Not much, but it adds up. ${0:N0} quiets the rumour.",
                "A whisper reached me: a snitch is spreading stories. I can shut it down for ${0:N0}." },
            ["SE.snitch.pay"] = new[] {
                "Rumour squashed. ${0:N0} well spent.",
                "I took care of the whisper. It cost ${0:N0}.",
                "The snitch has gone quiet. Pricey, but quiet." },
            ["SE.snitch.no"] = new[] {
                "You ignored it. The rumour grew legs.",
                "Left alone, the rumour spread. Your file felt it.",
                "No action. The talk got to the cops." },
            ["SE.shipment"] = new[] {
                "Lucky break: a shipment fell off a truck and ended up in your lap. Sold it quietly for ${0:N0}.",
                "A courier lost a package. Your corner found it. ${0:N0} for the lot.",
                "Pure luck. A delivery was misrouted to you. ${0:N0} when sold." },
            ["SE.lawyer"] = new[] {
                "A lawyer I know offers a retainer: ${0:N0} and he gets some heat off you. Interested?",
                "There's a defence attorney who owes me. ${0:N0} to put him on your file. Worth it.",
                "A lawyer wants ${0:N0} to look into your case. He's good at making paper vanish." },
            ["SE.lawyer.pay"] = new[] {
                "Retained. He's already filing motions. Your file thinned out.",
                "Done. The lawyer got to work on your file for ${0:N0}.",
                "Hired. A few records got misplaced already." },
            ["SE.lawyer.no"] = new[] {
                "You passed on the lawyer. Hope you don't need him later.",
                "No lawyer, then. Your file stays as it is.",
                "Declined. He took another client." },
            ["SE.mugging"] = new[] {
                "A kid on a bike just lifted ${0:N0} off you. You could chase him, or let it go.",
                "Somebody picked your pocket. ${0:N0}. He's headed east, you could catch him.",
                "A kid grabbed ${0:N0} and ran. Chase or forget it." },
            ["SE.mugging.hunt_win"] = new[] {
                "You caught him. Got every dollar back. A cop saw the chase, though.",
                "Tackled him in an alley. Money recovered. Some witnesses.",
                "Back in your hands. A small scene, a small file bump." },
            ["SE.mugging.hunt_lose"] = new[] {
                "He got away. ${0:N0} gone, and you made a scene.",
                "The kid was faster. ${0:N0} lost, attention gained.",
                "You lost him. ${0:N0} gone, plus a few curious stares." },
            ["SE.mugging.go"] = new[] {
                "You let it go. ${0:N0} gone, but quiet.",
                "Nothing you can do. ${0:N0} out of your pocket.",
                "Let him have it. ${0:N0} is cheaper than a scene." },
            ["SE.rival"] = new[] {
                "Good news: a rival dealer got busted. The cops are busy with him. Your file gets some air.",
                "A competitor went down overnight. The cops' attention is elsewhere.",
                "One less rival in the area. The task of arresting him eats up some police hours." },
            ["SE.gamble"] = new[] {
                "A card game in the back of a bar. ${0:N0} to sit in. Double it or lose it.",
                "Somebody's running a poker table and wants ${0:N0} from you. Fifty-fifty.",
                "There's a game tonight. Stake ${0:N0}. Fortune's your problem." },
            ["SE.gamble.win"] = new[] {
                "You cleaned them out. ${0:N0} profit.",
                "Lucky night. You walked away ${0:N0} up.",
                "The cards loved you. ${0:N0} won." },
            ["SE.gamble.lose"] = new[] {
                "The cards turned. ${0:N0} gone.",
                "You lost the stake, ${0:N0}. Better luck next time.",
                "A cold table. ${0:N0} lost." },
            ["SE.gamble.no"] = new[] {
                "You stayed out. Smart, or boring.",
                "No gambling. The money stays with you.",
                "You passed on the game." },
            ["SE.gift"] = new[] {
                "Somebody left an envelope with ${0:N0} at your door. No note. Don't ask.",
                "A grateful customer sent ${0:N0} through a courier. No questions.",
                "An envelope, ${0:N0}, no return address. Take it." },
            ["SE.press"] = new[] {
                "A reporter is pestering the neighbourhood about drug dealing. Some eyes turned your way. Case File up a notch.",
                "Press has been asking around. Your corners got looks. File's up.",
                "A news van parked near your turf. That's attention you didn't want." },
        };
    }
}


