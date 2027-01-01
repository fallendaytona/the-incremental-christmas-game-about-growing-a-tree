using System.Collections.Generic;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>What gnomes say on one occasion: the voice, and the bubbles. {0} is the name of a colleague who is really there.</summary>
    public class Topic
    {
        public readonly string Sound;
        /// <summary>Lines for every ear, and those that swear.</summary>
        public readonly string[] Clean, Rude;

        public Topic(string sound, string[] clean, params string[] rude) { Sound = sound; Clean = clean; Rude = rude; }

        public int Count { get { return Clean.Length + Rude.Length; } }
        public string this[int i] { get { return Lang.T(i < Clean.Length ? Clean[i] : Rude[i - Clean.Length]); } }
        public bool Swears(int i) { return i >= Clean.Length; }
    }

    /// <summary>Everything the gnomes say, and what they are called. The voice is made-up words, the bubble tells the truth.</summary>
    public static class GnomeLines
    {
        /// <summary>In the order in which they are hired.</summary>
        public static readonly string[] Names =
        {
            "Boris", "Gunnar", "Helga", "Dieter", "Pekka", "Olga", "Tibor", "Knut", "Greta", "Igor", "Magda", "Rolf", "Ingrid", "Otto",
            "Mirko", "Hilda", "Bjorn", "Dagmar", "Bruno", "Edna", "Lars", "Dennis", "Berta", "Anders", "Wanda", "Yuri", "Elke", "Torben"
        };

        public static bool HasName(string line) { return line.Contains("{0}"); }
        public static string Fill(string line, string name) { return line.Replace("{0}", name); }

        static string[] L(params string[] lines) { return lines; }

        // ---- The daily grind ----

        public static readonly Topic Hello = new Topic("GnomeHello",
            L("Is this the warm one?", "We were told there would be a sleigh.", "Which one of you is the intern?", "First day! And the last one I will enjoy.", "I brought my own chair.", "They said seasonal. They did not say which season.",
                "Morning, boss. {0} did it.", "You look like someone with a budget."),
            "Oh good. Management. Just what my damn day needed.", "Hands off the snow, it is still bloody drying.");

        public static readonly Topic Salute = new Topic("GnomeSalute", L("Reporting for duty!", "Yes, boss!", "All present! Except {0}!"), "At your service. Bloody hell, my back.");

        public static readonly Topic Work = new Topic("GnomeWork",
            L("Lift with your beard.", "Is this overtime or just time?", "I am passionate about crates.", "One more and I get a pebble.", "My manager is a clipboard.", "This looked smaller in the advert.", "I have a degree in ornaments.", "Nobody saw that.", "Who labelled this 'light'?",
                "Snow. Why did it have to be snow.", "{0}, you are holding it the wrong way up.", "Thirty years on snow. Still cold.", "I would die for this crew. Not today, though.", "{0} owes me a sandwich and an apology.", "Measure twice, blame {0} once."),
            "Who the hell packed this? {0}?", "Same shit, different snowflake.", "Heave, damn it! Heave!", "My knees are fucked and it is only Tuesday.", "Work smarter, {0}, you daft bastard.");

        public static readonly Topic Idle = new Topic("GnomeIdle",
            L("Look busy. Not that busy.", "Is that ball bigger than yesterday?", "I dreamt of a carpet.", "They replaced lunch with a poster of lunch.", "Do we get paid in seeds as well?", "I asked for a raise and got a ladder.", "The tree gets watered more than we do.", "Meeting about the meeting at three.", "Do not make eye contact with the snowman.",
                "{0} snores in two languages.", "I am not lazy. I am in reserve.", "If anyone asks, {0} and I were never here.", "My beard has frozen to my opinion.", "One day this will all be somebody else's."),
            "Five more minutes, then I pretend to give a shit.", "It is cold as hell. Which makes no damn sense.", "{0} is an idiot. But a bloody loyal one.");

        public static readonly Topic Cheer = new Topic("GnomeCheer",
            L("The number went up!", "Nobody clap too early!", "We did that! Mostly them!", "Growth!", "Does this mean soup?", "Hooray, more work!",
                "Drinks are on {0}!", "That is what I call a Tuesday!", "Did you see that, {0}? Did you see it?", "To the tree! And to going home!"),
            "Hell yes!", "Look at that big green bastard go!", "Fucking magnificent! Back to work.");

        public static readonly Topic FireOut = new Topic("GnomeIdle",
            L("Who put out the fire?", "That was the break room!", "Fine. I will light it. Again.", "I had marshmallows in there!",
                "{0}, was that you? Look at me, {0}.", "One job. The fire had one job.", "And the soup was nearly soup."),
            "Which bastard put out my fire?", "Oh, for fuck's sake. My socks were drying.");

        public static readonly Topic HugeBall = new Topic("GnomeIdle",
            L("That is not a ball. That is weather.", "Has anybody done a risk assessment for that?", "{0}, stand still. It hunts by movement.", "I have seen smaller mountains. With names.", "It will not fit through the door. We have no door.", "Remember {0}? I think I saw a boot in there."),
            "Holy shit. Look at the size of that thing.", "If it rolls this way, I bloody resign.");

        // ---- Mishaps ----

        /// <summary>In the air, on the way.</summary>
        public static readonly Topic Flying = new Topic("GnomeFly",
            L("I can see my house from here!", "Tell {0} I want the bunk bed!", "Not the beard! Not the beeeard!", "Catch me, {0}! {0}?"),
            "Oh shiiiiit!", "You absolute baaastard!");

        /// <summary>Back again, first time and later.</summary>
        public static readonly Topic Kicked = new Topic("GnomeHit",
            L("Did you just kick me? I am staff!", "{0}! They kicked me! You are my witness!", "Rude. And I had just found my spot.", "That was my good side!", "I have a form for this. It is very long."),
            "What the hell was that for?", "Ow! My arse was still in use!", "Kick me again and I bite your damn ankle.");

        public static readonly Topic KickedAgain = new Topic("GnomeCurse",
            L("Again? Do I look like a ball to you?", "Find a hobby! Leave my backside out of it!"),
            "Again? Are you fucking serious?", "Do that once more and {0} eats your boots, damn it!", "You kick like my grandmother! Worse, damn you!");

        /// <summary>Walked into by the player: once, twice, and once too often.</summary>
        public static readonly Topic Bumped = new Topic("GnomeIdle", L("Pardon me.", "After you, boss.", "Oh! Do excuse my existence.", "Mind the beard, please.", "No harm done. This time."));

        public static readonly Topic BumpedAgain = new Topic("GnomeHit",
            L("You again. I am standing here.", "There is a whole village to walk in.", "It is called walking around. Try it.", "Personal space! It is small, but it is mine!", "Go and bump into {0}. {0} likes it."),
            "Oi! Eyes up, damn it!");

        public static readonly Topic BumpedEnough = new Topic("GnomeCurse",
            L("I will tell {0}, and {0} knows people!", "That is it. I am growing thorns."),
            "Watch where you are bloody going!", "Piss off, I am working here!", "Fuck's sake! Am I made of glass?");

        /// <summary>Flattened by the ball.</summary>
        public static readonly Topic RunOver = new Topic("GnomeHit",
            L("My beard!", "I had right of way!", "That goes in the accident book!", "HR! Ball!", "I am taller lying down. Nobody noticed.", "I used to be three-dimensional.", "{0}, am I still round? Be honest."),
            "Who gave that thing a bloody licence?", "I felt that in places I did not know I had, damn it.", "Sixty tons of snow and not one fucking brake.");

        /// <summary>Hit by anything else.</summary>
        public static readonly Topic Hit = new Topic("GnomeHit",
            L("Not again!", "I felt that in my hat!", "Who throws furniture at colleagues?", "I am fine. Which way is up?", "Incoming! Oh. Already in.", "That had better be insured. Me, I mean.", "{0}, did you see who threw that?"),
            "Bloody hell! Hard hats, everyone!", "Son of a snowplough, that bloody hurt!", "Right in the arse. Every damn time.");

        /// <summary>The player jumped over this one.</summary>
        public static readonly Topic Jumped = new Topic("GnomeHit",
            L("I am not a hurdle!", "Six out of ten. Knees together.", "Did they just jump over me, {0}?", "Oh, very tall. Very impressive.", "Mind the hat! It adds twenty centimetres!"),
            "Show-off. Do it again and I bloody well stand up.");

        /// <summary>The player crouches in front of this one.</summary>
        public static readonly Topic Crouched = new Topic("GnomeIdle",
            L("I am no elf. You are just tall.", "Down here it is warmer. Lies travel up.", "Oh look, {0}. A big one, folded.", "This is what eye contact looks like. Enjoy it.", "Welcome to the real world. Mind your head.", "Look at you. Finally a sensible height.", "You are not short. You are just far from up."),
            "What are you staring at? Never seen a damn beard?", "Say 'cute' and I will bloody bite.", "Down on my level? About bloody time.");

        /// <summary>A colleague has gone down. The name is the one who did.</summary>
        public static readonly Topic Down = new Topic("GnomeWork",
            L("{0} is down! Who gets the chair?", "Get up, {0}. The floor is not paid.", "Walk it off, {0}!", "I felt that from here, {0}.", "Nobody stays on the ground! Except {0}, briefly.", "Nine points for {0}! Lovely landing.", "Still breathing, {0}? Good. Shift ends at six."),
            "{0}! You clumsy old bastard! You all right?", "Shit, {0}! Is the hat all right?", "Damn it, {0}, we needed that leg.");

        public static readonly Topic Ladder = new Topic("GnomeWork",
            L("{0}! Say something when you stop!", "Your end, {0}. The other your end.", "Left, {0}! Your other left!"),
            "Stop means stop, {0}, damn it!", "{0}, you brake like a bloody avalanche!");

        /// <summary>Caught asleep.</summary>
        public static readonly Topic Caught = new Topic("GnomeHit", L("I was testing the crate!", "Sleeping? I was praying for growth!", "{0} told me to guard this spot. With my back."), "Shit! I mean, good morning!");

        // ---- Behaviours from the wardrobe ----

        public static readonly Topic Dancer = new Topic("GnomeCheer",
            L("And five, six, seven, eight!", "Feel the beat, {0}! It is over here!", "My hips have their own contract.", "Safety has approved this dance. Mostly."),
            "Move your arse, {0}! From the top!");

        public static readonly Topic Clumsy = new Topic("GnomeHit",
            L("The ground started it.", "I meant to do that.", "Who put a floor here?", "Nobody saw that. Right, {0}?"),
            "Bloody boots! Both left again!", "Fuck you, gravity!");

        public static readonly Topic Dramatic = new Topic("GnomeWail",
            L("Is this a snowflake I see before me?", "Go on without me! Take {0}'s lunch!", "I die! Remember me as tall!", "Oh cruel shift, why dost thou not end?", "To shovel or not to shovel!", "Farewell, {0}! You were adequate!"),
            "Woe! Misery! And my damn boots are wet!", "Is no one going to fucking applaud?");

        public static readonly Topic Ninja = new Topic("GnomeWhisper",
            L("You see nothing.", "I was never here. Neither was {0}.", "The shadow has a beard.", "Silence is my overtime.", "Psst. {0}. That is a lamp post."),
            "Shit. They saw me.");

        /// <summary>Said by the model in the wardrobe.</summary>
        public static readonly Topic Model = new Topic("GnomeHello",
            L("Does this come in short?", "I look expensive. Finally.", "This is me now. Tell the others.", "Side view. Other side view.", "My beard and I agree: yes."),
            "Damn, I look good.", "Too much? Hell no.");

        /// <summary>All of them, for the test.</summary>
        public static readonly Topic[] All =
        {
            Hello, Salute, Work, Idle, Cheer, FireOut, HugeBall, Flying, Kicked, KickedAgain, Bumped, BumpedAgain, BumpedEnough, RunOver, Hit, Jumped, Crouched, Down, Ladder, Caught, Dancer, Clumsy, Dramatic, Ninja, Model
        };

        // ---- Two at once ----

        /// <summary>Short exchanges. The two take turns, and {0} is always the other one.</summary>
        public static readonly string[][] Talks =
        {
            L("{0}, what is our target today?", "Yes."),
            L("Did you water the tree, {0}?", "I thought it was a hat stand.", "That explains a lot."),
            L("How long have you worked here, {0}?", "Since they threatened to fire me."),
            L("{0}, is that my mitten?", "It is our mitten. We are a family."),
            L("You look tired, {0}.", "I am not tired. This is my face."),
            L("I got employee of the month!", "That is a traffic cone, {0}.", "It works harder than you."),
            L("What is in the crate, {0}?", "Another crate.", "Finally, a plan."),
            L("You and me against the snow, {0}?", "Always. You go first, though."),
            L("{0}, if I fall, you get my pickaxe.", "You have no pickaxe.", "Then nobody has to fall."),
        };

        public static readonly string[][] RudeTalks =
        {
            L("Is it me, {0}, or is it cold?", "It is winter, you numbskull.", "Bloody winter."),
            L("They want feedback, {0}.", "They can have my boot.", "I wrote 'very damn happy'."),
            L("Who stacked this shit?", "You did, {0}.", "Solid work, then."),
        };
    }
}
