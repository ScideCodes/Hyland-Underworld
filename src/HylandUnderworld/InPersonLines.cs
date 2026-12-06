using System.Collections.Generic;

namespace HylandUnderworld
{
    /// <summary>Spoken and summons lines for the in-person scenes (>= 3 variants each, picked per run by Lines.Pick).</summary>
    internal static class InPersonLines
    {
        internal static void AddTo(Dictionary<string, string[]> t)
        {
            t["MEET.vince"] = new[] {
                "Not over the phone. Meet me at {0}. Come alone.",
                "I'm waiting at {0}. Walk over, we do this face to face.",
                "Phones leak. Come see me at {0}." };
            t["MEET.boss"] = new[] {
                "{1} want it from your own mouth. Their boss is waiting at {0}. Bring the cash.",
                "Go see the boss of {1} at {0}. Pay him to his face or don't bother.",
                "{1} are holding court at {0}. Walk in, pay, walk out." };
            t["MEET.stash"] = new[] {
                "{1} keep guards at {0}. Put them on the ground and their racket falls apart.",
                "Their stash is at {0}, three men on it. Go beat them down. I'll know by morning.",
                "{0}. That's where {1} keeps the goods. Go break it open." };
            t["MEET.det"] = new[] {
                "{1} is hanging around {0}. Talk to him, but watch what you say.",
                "The task force lead is parked at {0}. He wants to see you. Keep it smooth.",
                "{1} has set up at {0}. Go see him before he comes looking." };
            t["MEET.rat"] = new[] {
                "{1} is the one. Go have a word, face to face. Pay, threaten, or lie. Your call.",
                "Find {1} and settle it in person. I don't do this over a phone.",
                "{1}. Go talk to them. You know your options." };
            t["MEET.ack"] = new[] { "Right.", "Understood.", "Good. Keep it quiet.", "Let's keep it that way." };
            t["MEET.idle"] = new[] {
                "Nothing new. Keep your head down.",
                "Not now. I'll text you when it's time.",
                "Go earn. I'll call when I need you." };
            t["MEET.idle.go"] = new[] {
                "Not me you should be talking to. Go do what you came for.",
                "I told you where to go. Don't waste my time.",
                "You've got an errand. Get to it." };

            // Side events in person: the visitor speaks for themself
            t["SE.v.heads"] = new[] { "Somebody's walking up to you. Hear them out.", "Heads up, you've got a visitor coming your way.", "Someone's been asking where to find you. They found you." };
            t["SE.v.ack"] = new[] { "Fine.", "Your call.", "Noted.", "Have it your way." };
            t["SE.v.bribe"] = new[] {
                "Relax, I'm off the clock. ${0:N0} and a page of your file goes missing. Say no and I start reading it closely.",
                "Precinct's been talking about you. ${0:N0} buys a little forgetfulness. Cheap, considering.",
                "I can lose some paperwork for ${0:N0}. Or I can find more of it. Up to you." };
            t["SE.v.bigorder"] = new[] {
                "I need a lot, today. ${0:N0} cash, right now. You in?",
                "Big party, bigger order. ${0:N0} on the spot if you can deliver.",
                "Word is you're reliable. ${0:N0} for one bulk order. Interested?" };
            t["SE.v.snitch"] = new[] {
                "Somebody on the block is telling stories about you to the cops. ${0:N0} and I make sure they stop.",
                "There's a mouth running about you. ${0:N0} shuts it. Ignore it and it keeps running.",
                "A snitch is spreading your name around. Pay me ${0:N0} and the rumour dies." };
            t["SE.v.lawyer"] = new[] {
                "A friend of a friend sent me. ${0:N0} on retainer and I start making your problems disappear.",
                "I read case files for a living. Yours could use editing. ${0:N0} to start.",
                "Defence work, discreet. ${0:N0} and some of the heat goes away." };
            t["SE.v.mugging"] = new[] {
                "Hey! That kid on the bike just lifted ${0:N0} off you. He went that way, you could still catch him.",
                "You just got your pocket picked, ${0:N0}. Kid's running east. Go or let it go?",
                "Saw it all: a kid grabbed ${0:N0} from you and ran. Want to chase him?" };
            t["SE.v.gamble"] = new[] {
                "Card game in the back, tonight. ${0:N0} to sit in. Double it or lose it.",
                "We're short a player. ${0:N0} buy-in, winner takes the pot. Feeling lucky?",
                "Poker, no questions asked. ${0:N0} gets you a seat. Fifty-fifty." };

            // Act 2: suspects
            t["A2.ask.rat"] = new[] {
                "Cops? Me? I... I don't know anything. Why would I know anything?",
                "I haven't talked to anybody. Nobody! Why are you asking me that?",
                "What? No. I mean, no. I don't know what you're talking about." };
            t["A2.ask.decoy.region"] = new[] {
                "Cops? Not me. But I heard the snitch hangs around {0}.",
                "No cops here. Word is the one talking lives near {0}, though.",
                "Never. But somebody from {0} has been seen with a badge." };
            t["A2.ask.decoy.initial"] = new[] {
                "Cops? Not me. Somebody whose name starts with {0} has been acting strange, though.",
                "Never talked to one. I did hear it was someone whose name starts with {0}.",
                "Not me, man. Look for a name that starts with {0}." };
            t["A2.rat.pay"] = new[] { "Okay. Okay. I never said a word, I swear.", "Fine. Your money, my silence.", "You never saw me. We're square." };
            t["A2.rat.scare"] = new[] { "No, wait, don't! I'll stop talking, I swear!", "Please, I have a family! Back off!", "Easy, easy! I'll tell them nothing!" };
            t["A2.rat.fake"] = new[] { "Sure. Sure, I'll tell them whatever you want.", "A fake tip? Fine. I'll pass it along.", "I can do that. They trust me, that's the problem." };

            // Act 3: the crew
            t["A3.boss.head"] = new[] {
                "So you're the one making noise on our corners. {0} don't do favours. ${1:N0} and we look the other way.",
                "You've been working our streets. {0} want a tribute: ${1:N0}. Then we forget your name.",
                "Cute operation you've got. {0} take a cut of everything on this side. ${1:N0} buys you peace." };
            t["A3.boss.idle"] = new[] { "We're done talking.", "Get lost.", "Nothing more to say to you." };
            t["A3.sabdone"] = new[] {
                "The guards are down and the stash is torn open. {0} are not going to forget this.",
                "Nobody's left standing at the stash. Burn it down and walk away.",
                "That's the guards handled. Their racket is bleeding now." };

            // Act 4: the detective
            t["A4.q.head"] = new[] {
                "{0}, state task force. Your name keeps showing up in my files. Care to explain?",
                "I'm {0}. I read reports for a living, and yours are interesting. Anything you want to tell me?",
                "{0}. Task force. Let's talk about what you do all day." };
            t["A4.q.deny"] = new[] { "I don't know what you mean.", "Never heard of any of it.", "You've got the wrong person." };
            t["A4.q.lawyer"] = new[] { "Talk to my lawyer.", "I want my lawyer.", "Anything else goes through my attorney." };
            t["A4.q.help"] = new[] { "Maybe we can help each other.", "What if I told you something useful?", "I might know a few things." };
            t["A4.q.r.deny"] = new[] { "Sure you don't. We'll see.", "Funny how nobody ever does.", "Keep telling yourself that." };
            t["A4.q.r.lawyer"] = new[] { "Lawyers cost money. See you around.", "Smart, expensive, and noted.", "Fine. Say hello to your attorney for me." };
            t["A4.q.r.help"] = new[] { "Interesting. I'll remember you offered.", "Helpful. That goes in the file too.", "Careful. Friends of mine end up talking about you." };
            t["A4.q.bribed"] = new[] { "We never met. Walk on.", "Pleasure doing business. Now get lost.", "Don't make me remember your face." };
            t["A4.q.after"] = new[] { "That's all for now. We'll be watching.", "We're done here. Stay in town.", "I know where to find you." };
            t["A4.bribe.head"] = new[] {
                "{0}. I don't take meetings. Unless the meeting has an envelope in it.",
                "I'm a busy man, {0} is my name, and my lawyer says nothing about envelopes. Go on.",
                "{0}. If you came to talk about the weather, keep walking. If it's a gift, I'm listening." };

            // Act 5: war
            t["A5.war"] = new[] {
                "Shots at {0}. {1} and the Benzies are going at it. Mind the crossfire.",
                "It started at {0}. {1} against the Benzies. Watch your back out there.",
                "{0} is a war zone. {1} versus the Benzies." };
            t["A5.ambush"] = new[] {
                "You've been made. Watch your back, they're coming for you.",
                "Someone's sent people after you. Look sharp.",
                "Eyes open. You've got company on the way." };
        }
    }
}
