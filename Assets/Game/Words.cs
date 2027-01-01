using System;
using System.Globalization;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>Every joke in the game, next to the plain facts it must not hide.</summary>
    public static class Words
    {
        public static readonly string[] RingNames = { "Head Office", "the Break Room Gardens", "Middle Management", "the Executive Suburbs", "the Offshore Hills" };
        /// <summary>The same areas as titles, without the article.</summary>
        static readonly string[] RingTitles = { "Head Office", "Break Room Gardens", "Middle Management", "Executive Suburbs", "Offshore Hills" };

        /// <summary>The sign at the tree, then one for every further ring, in the order of RingNames.</summary>
        public static readonly string[] Signs =
        {
            "EMPLOYEE OF THE MONTH\nThe tree. Again.\nIt just stood there",
            "BREAK ROOM GARDENS\nBreaks are deducted\nfrom your breaks",
            "MIDDLE MANAGEMENT\nPlease melt in\nthe areas provided",
            "EXECUTIVE SUBURBS\nYour home is our\ngrowth potential",
            "OFFSHORE HILLS\nNothing to see here,\nsays our accountant",
        };

        // Same order as the Upgrade enum: name, effect per level.
        public static readonly string[,] Upgrades =
        {
            { "Agile Boots", "+8% speed. Now with stand-ups." },
            { "Compression Gloves", "+12% snow per object" },
            { "Company Thermos", "-10% melting. The coffee is cold too." },
            { "Creative Accounting", "+22% Jollars per sale" },
            { "Talent Grabber", "Pulls objects in from further" },
            { "Pre-Rolled Funding", "+12% starting ball size" },
            { "Seasonal Gnomes", "Earn Jollars without you. Unpaid." },
            { "Mandatory Espresso", "+25% stamina for charging" },
            { "Snow Retention Policy", "+15% snow from rolling" },
            { "Fire Safety Training", "-12% damage from fires. Mostly slides." },
            { "Power Steering Committee", "+15% steering. Agreed after nine votes." },
            { "Shuttle Loyalty Card", "The shuttle keeps 5% more snow" },
            { "Petty Cash", "Objects pay a few Jollars at once" },
            { "Just-in-Time Objects", "Objects return 8% sooner" },
            { "Zoning Exemption", "+4% ball size limit" },
            { "Gnome Management", "+20% gnome income. Adds a clipboard." },
            { "Growth Fertiliser", "The tree grows 10% faster" },
        };

        // Same order as the Look enum. As many names as there are heights in Wardrobe.Unlock.
        public static readonly string[] LookKinds = { "Mittens", "Sleeves", "Clothes", "Hats", "Beards", "Voices", "Behaviour" };
        public static readonly string[][] LookNames =
        {
            new[] { "Company Red", "Grandma's Revenge", "Oven Gloves", "Boxing Day", "Skeleton Crew", "Candy Stripes", "Lobster Claws", "Solid Gold Handshake" },
            new[] { "Company Coat", "Ugly Jumper", "Lumberjack", "Office Shirt", "Fairy Lights", "Santa, Unlicensed" },
            new[] { "Hi-Vis", "Pyjamas", "Tiny Suits", "Hawaiian Leave", "Ugly Jumpers", "Tuxedos" },
            new[] { "Pointed", "Hard Hats", "Bobble Hats", "Traffic Cones", "Top Hats", "Paper Crowns" },
            new[] { "Natural", "Braided", "Moustache Only", "Candyfloss", "Fairy Lights" },
            new[] { "Regular", "Helium", "Gravel", "Opera" },
            new[] { "Professional", "Dancers", "Clumsy", "Dramatic", "Ninjas" },
        };

        // Same order as the Ornament enum: name, effect, joke.
        public static readonly string[,] Ornaments =
        {
            { "Bauble of Record Profits", "+50% Jollars per sale", "Hollow, shiny and easy to break. Leadership relates." },
            { "Performance Tinsel", "+20% ball speed", "Adds no value on its own, but look at it move." },
            { "Candy Cane Hook", "Pulls objects in from further", "Networking, in edible form." },
            { "Bell of Constant Availability", "Doubles gnome income", "It rings on weekends too." },
            { "Icicle of Feedback", "-25% melting", "Cold, pointed and given once a year." },
            { "Gingerbread Middle Manager", "+25% snow per object", "Holds everything together. Nobody knows how." },
            { "Paper Snowflake", "Doubles snow gained by rolling", "Each one is unique. Please use the template." },
            { "Candle Burnt at Both Ends", "Objects return 30% sooner", "Our employee of the month, eleven years running." },
        };

        // Same order as the Achievement enum: name, what earns it.
        public static readonly string[,] Achievements =
        {
            { "First Invoice", "Sell a snowball." },
            { "Ten Figures and Counting", "Earn a billion Jollars in one career." },
            { "Clearing the Desk", "Absorb 100 things." },
            { "Hostile Takeover", "Absorb 5,000 things." },
            { "Upper Management", "Roll a snowball 10 m across." },
            { "Too Big to Fail", "Roll a snowball 24 m across." },
            { "Merger", "Roll one snowball over another." },
            { "Diversified Portfolio", "Have five snowballs lying about at once." },
            { "Fire Drill", "Put out a fire by rolling into it." },
            { "Outsourcing", "Hire the gnomes." },
            { "Fully Invested", "Buy every level of one piece of equipment." },
            { "Restructuring", "Replant the tree." },
            { "Serial Restructuring", "Replant the tree five times." },
            { "Target Met", "Touch the North Star." },
        };

        // One per milestone.
        public static readonly string[] Memos =
        {
            "The twig has exceeded expectations. Expectations have been raised to compensate.",
            "Congratulations on the growth. As a reward, you may now work in a larger area.",
            "The tree is taller than the CEO. He has asked us not to mention it, so please act on this memo quietly.",
            "Middle Management is now open to you. Nobody there could say what was in the way.",
            "A consultant has measured the tree. Finding: it is a tree. Invoice attached.",
            "The Executive Suburbs are now accessible. Please absorb the villas respectfully.",
            "Birds have moved into the tree. They have been offered a hot-desking arrangement.",
            "The Offshore Hills are open. They are full of pine trees and, for tax reasons, our headquarters.",
            "The tree is now visible from the competition. They have announced a bigger one, due next year.",
            "The forecast says the star is within reach. The forecast is a drawing of the star with an arrow.",
            "Almost there. Leadership is already standing where the photo will be taken.",
        };

        /// <summary>The roll after the finale. "# " is large print, "## " a heading, "- " small print, the rest a line of its own.</summary>
        public static readonly string[] Credits =
        {
            "# THE INCREMENTAL CHRISTMAS GAME ABOUT GROWING A TREE",
            "A Merrily Incorporated production",
            "No trees were consulted.",
            "## Executive Producer",
            "The Board",
            "Unavailable for comment. Available for the bonus.",
            "## Head of Snowball Operations",
            "You",
            "Rolled snow about for hours and called it a career.",
            "## Code, Models, Music, Icons and Excuses",
            "Claude, an AI",
            "Turned your hands the wrong way round in the mirror.",
            "Made boxing gloves with holes in the palms.",
            "Built fireplaces you could walk straight through.",
            "Staged a gnome drama while your camera looked elsewhere.",
            "Fixed all of the above and expected praise.",
            "Has never felt cold and lists this as a qualification.",
            "Describes the frame rate as \"unclear\".",
            "## Quality Assurance",
            "A robot that plays the whole game without enjoying it",
            "Once finished 36 seconds under two hours.",
            "Everybody's sales were cut by 2% to fix this.",
            "## Playtesting",
            "The client",
            "Found the bugs. Wrote them down. Was not paid.",
            "Is being thanked here, which is cheaper.",
            "## The Gnomes",
            "{gnomes}",
            "## Gnome Welfare",
            "No gnomes were harmed in the making of this game.",
            "Correction from Legal: several gnomes were harmed.",
            "None of them qualify.",
            "## Special Thanks",
            "Kevin, whose anonymous feedback was read out twice",
            "The North Star, for holding still",
            "The tree, Employee of the Month, every month",
            "The snow, which melted in protest",
            "The ladder, given instead of a raise",
            "## Borrowed from people with real talent",
            "- Textures: Poly Haven, CC0",
            "- Font: Barlow Condensed, SIL Open Font License 1.1. Copyright 2017 The Barlow Project Authors",
            "- Sounds: OpenGameArt, CC0. 100 CC0 SFX, 100 CC0 metal and wood SFX, UI SFX Set, Walking on snow (Corsica_S), a fire loop and storm Arwen",
            "- Gnome voices: OpenGameArt, CC0. xathien, rubberduck, fvcalderan",
            "- Tunes: Deck the Halls, Good King Wenceslas, God Rest Ye Merry Gentlemen, Jingle Bells (J. Pierpont), Shchedryk (M. Leontovych)",
            "- None of them had any part in the jokes above.",
            "## Coming next year",
            "Two stars",
            "Same budget",
            "# Thank you for your work",
            "It has been noted. It will not be rewarded.",
        };

        /// <summary>What each gnome did, in the order of GnomeLines.Names.</summary>
        public static readonly string[] GnomeCredits =
        {
            "Union representative, union of one",
            "Given the ladder. That was the whole promotion",
            "Shovelled. Reshovelled. Was reviewed on it",
            "Filed a complaint about the length of these credits",
            "Said nothing all year. Now in management",
            "Was kicked. Is counting",
            "Trust fall, catching department (absent)",
            "Trust fall, falling department",
            "Organised the strike. Settled for soup",
            "Reached for the star from the bottom of the stack",
            "Soup",
            "Lit the fires you kept putting out",
            "Lit the fires you did not put out",
            "Golden helmet. No friends",
            "Stood exactly where your snowball was going",
            "Knitted something. Will not be taking questions",
            "Emotional support, unlicensed",
            "Moustache consultant",
            "Swore fluently. Was not subtitled",
            "Has worked here since before the tree. Still on probation",
            "Professional idler. Exceeded all targets",
            "Dennis",
            "Refused to be in the group photo. Is in the group photo",
            "Dancer. Nobody asked for dancers",
            "Ninja. You have not seen this one",
            "Helium. Do not ask",
            "Cried at the finale. Billed it as overtime",
            "Hired last. Will be let go first",
        };

        public static readonly string[] Bulletins =
        {
            "Reminder: carols are a team-building exercise. Attendance is voluntary and will be recorded.",
            "The Secret Santa budget is zero. The secret is that there is no Santa.",
            "Please stop asking the snowmen for sales figures. They are melting under the pressure.",
            "Mulled wine has been replaced by a webinar about mulled wine.",
            "The gnomes asked for a raise. We gave them a ladder.",
            "Employees who bring joy to work must take it home again at the end of the day.",
            "Our carbon footprint is now a snow footprint. The problem is solved.",
            "This year's bonus is the friends you made along the way. Friends are taxable.",
            "The office fireplace is a video of a fireplace. Please stand further back, it is buffering.",
            "Peace on Earth has moved to the third quarter.",
            "Your feedback on the holiday party was anonymous, Kevin.",
            "Snow is a limited-time offer. Terms, conditions and spring apply.",
            "Several of you have asked why the snowball looks so big. You are not an elf. You are just short. A step stool can be requested in writing.",
            "Silent Night is now a policy. Please hum below 40 decibels.",
            "We have replaced the advent calendar with a roadmap. Door 1 opens in the second half of the year.",
            "The mistletoe in the lift was a compliance trap. Four of you are on a list.",
            "Santa is a contractor. Please do not promise him anything in writing.",
            "We are a family. That is why nobody gets paid at Christmas.",
            "The reindeer have unionised. Eight are at the table. The ninth is glowing with anger.",
            "A gnome was found sleeping under the tree. It has been congratulated on its commitment.",
            "The patrolling heaters are there for your comfort. If they follow you, that is called care.",
            "Do not put out the fires. If you put out a fire, you will be asked to lead the fire project.",
            "Our tree is carbon neutral, gender neutral and, in the negotiations about its water, not neutral at all.",
            "Unused holidays expire on 31 December. So do unused holidays from the future.",
            "The gingerbread house has been assessed. It lacks a second emergency exit.",
            "Congratulations to the office chair in the snow on its outdoor placement.",
            "The naughty list has moved to the cloud. The nice list was a pilot and has been discontinued.",
            "Please label your snowballs. Unlabelled snowballs belong to Legal.",
            "We listened. You wanted more recognition. Cameras have been installed.",
            "The new year's resolution is 1920 by 1080. Personal resolutions are not supported.",
            "Hot chocolate is now available as a subscription. The mug is an add-on.",
            "A wise man came from the East. He was a consultant. So were the other two.",
            "The star on the tree is aspirational. Please do not look directly at the aspiration.",
            "Lost: one mitten, red. Found: one mitten, red. The two departments are not allowed to talk.",
            "Our jingle bells now ring all the way. The part about fun was cut for time.",
            "The snow globe in reception is a scale model of your options.",
            "Wrapping paper must be used on both sides.",
            "The company sleigh has been leased back to us at a better rate for them.",
            "Pine needles on the floor are a sign of growth. Do not sweep up growth.",
            "Your chimney access card expires tonight.",
            "The choir has been restructured. It is now a solo.",
            "Please return the shopping cart. It is a vice president.",
            "Figgy pudding has failed its audit. Nobody could say what is in it, including the figs.",
            "We have measured morale. The ruler has been replaced.",
            "The nutcracker in the yard is not a colleague. Please stop including it in meetings. It agreed to everything.",
            "Joy to the world is now joy to selected markets.",
            "Employee of the month is a traffic cone. It has never left its post.",
            "The filing cabinet outside is our archive. The snow is the encryption.",
            "It has come to our attention that the ball is round. Marketing had approved a square.",
            "Candles may be lit at desks. Desks may not be lit.",
            "The holiday card is ready to sign. It has 41 pages and an arbitration clause.",
            "Anyone who sees the ghost of Christmas past should ask about the missing invoices.",
            "Please do not feed the gnomes after midnight. The canteen closes at six.",
            "Due to demand, demand has been raised.",
            "The village has given us excellent feedback. It was mostly the word 'stop'.",
            "Snowflakes: no two are alike. This has been reported as a quality problem.",
            "The bell rings when an angel gets its wings. The angel then rings back about the wings.",
            "Work-life balance has been found. It was under a snowdrift. We put it back.",
            "Today is casual Friday. It is also Tuesday. Please dress for both.",
            "Remember: there are no problems, only opportunities, and there are 212 open opportunities.",
            "Reaching for the stars is encouraged. Touching them requires a form.",
            "The intern has asked what the tree is for. The intern has been promoted out of the building.",
            "Overtime is a gift. Gifts cannot be exchanged.",
            "Our values are carved in ice, so please hurry.",
        };

        /// <summary>What a sign says next when it gets up after being run over. Three short lines at most.</summary>
        public static readonly string[] Boards =
        {
            "IT HAS COME TO OUR\nATTENTION THAT YOU\nHAVE FUN HERE",
            "THE BALL IS NOT HUGE\nYou are no elf.\nYou are just short.",
            "DAYS SINCE THE LAST\nSNOWBALL INCIDENT\n0",
            "THIS SIGN HAS BEEN\nRUN OVER BEFORE\nand still came to work",
            "SMILE\nIt is a dress code",
            "NO THROWING\nRolling is what\nwe pay you for",
            "EXIT\nin the third quarter",
            "PLEASE KNOCK\nNot me. The door.",
            "LOST AND FOUND\nMostly lost.\nMostly motivation.",
            "WARM WELCOME\nHeaters bite.\nKeep the ball away.",
            "SNOW IS PROPERTY\nof the company\nuntil it is a puddle",
            "YOU ARE HERE\nWe checked.\nTwice.",
            "FREE HUGS\nInvoice to follow",
            "WET FLOOR\nAlso the walls\nand the budget",
            "THINK OUTSIDE\nTHE BOX\nThe box is reserved",
            "OUR VISION\nis blurry but\nvery tall",
            "GNOMES AT WORK\nDo not ask at what",
            "TEAM SPIRIT\nwas last seen near\nthe mulled wine",
            "KEEP OFF THE GRASS\nIf you find any",
            "QUIET PLEASE\nThe tree is on a call",
            "EMPLOYEE PARKING\nSleds only.\nMaximum 4 minutes.",
            "NOTHING TO SEE\nPlease rate\nyour experience",
            "WE ARE HIRING\nto replace whoever\nreads this sign",
            "CAUTION\nThis sign falls over\nwhen asked nicely",
            "IN CASE OF FIRE\nblame facilities",
            "GIVE US A SIGN\nThank you.\nThis was it.",
            "STAY HYDRATED\nThe tree does.\nIt has a target.",
            "BELIEVE IN YOURSELF\nNo one else has\nthe capacity",
            "NO SNOWMEN\nbeyond this point\nThey know why",
            "MIND THE GAP\nbetween your pay\nand your title",
        };

        public static readonly string[] Hints =
        {
            "Hold {grip} on the snow to roll a snowball. {move} walks, {run} runs, {jump} jumps.",
            "Keep holding and press {forward} to push. {left} and {right} steer. It grows as it rolls, and outlined things stick to it.",
            "Snow melts, so sell it. Push the ball into the stone basin under the tree.",
            "The tree grew, and you earned Jollars. Press {order} to order equipment.",
            "The sold ball is gone. Hold {grip} on any snow to roll the next one. {Kick} kicks.",
            "Too big for now. The tag shows the ball size you need. Hold {run} to charge: it takes slightly bigger things.",
            "You can replant now, on the order sheet ({order}). You lose this tree and get Seeds for it: each one makes every sale pay 25% more, for ever.",
        };

        public const string HeatHint = "Fire! It melts the ball fast. Rolling into it puts it out, but costs up to a third of your snow.";

        /// <summary>Name of an area as a title: "the Offshore Hills" without its article.</summary>
        public static string AreaTitle(int ring) { return Lang.T(RingTitles[ring]); }

        /// <summary>One save in the list of saves.</summary>
        public static string Slot(GameState s)
        {
            string when = new DateTime(Math.Max(0, Math.Min(s.SavedAtUtcTicks, DateTime.MaxValue.Ticks)), DateTimeKind.Utc).ToLocalTime().ToString("d MMM yyyy, HH:mm", Lang.Culture);
            string text = Lang.F("{0} Jollars", Number(s.Cheer));
            if (s.Seeds > 0) text += ", " + Seeds(s.Seeds);
            if (s.Won) text += ", " + Lang.T("star reached");
            return text + "\n" + Lang.F("Worked {0}", Time(s.PlaySeconds)) + "\n" + Lang.F("Last seen {0}", when);
        }

        public static string Seeds(int n) { return string.Format(Lang.Plural(n, "{0} Seed", "{0} Seeds"), n); }

        /// <summary>What Seeds are, and how to get some now.</summary>
        public static string SeedCard(Game g)
        {
            string what = Lang.T("Each Seed makes every sale pay 25% more, for ever. Seeds are all you keep when you replant, and that is where they come from: the taller the tree you fell, the more. ");
            if (!g.CanReplant) return what + Lang.F("The first ones ripen at {0} m. Your tree: {1}.", Tuning.ReplantHeight, Metres(g.Height));
            double after = 1 + Tuning.SeedBonus * (g.S.Seeds + g.SeedsOnReplant);
            return what + Lang.F("Fell this tree now, and sales go from {0} to {1}. One more Seed at {2}.", Multiplier(g.SeedMultiplier), Multiplier(after), Metres((g.SeedsOnReplant + 1) * Tuning.ReplantHeight / 2));
        }

        public static string Memo(int milestone)
        {
            int ring = Tuning.MilestoneOpensRing[milestone];
            string fact = ring > 0 ? Lang.F("\nNew area: {0}. The ice wall is melting.", Lang.T(RingNames[ring])) : "";
            return Lang.T(Memos[milestone]) + fact;
        }

        public static string Offline(double seconds, double gain)
        {
            return Lang.F("You were away for {0}. The gnomes kept working and earned {1} Jollars.", Time(seconds), Number(gain)) + "\n\n"
                + Lang.T("Nobody asked them to. We call that culture. (Gnomes work at a quarter of their pace while you are gone, for up to 2 hours.)");
        }

        public static string Replant(Game g)
        {
            double after = 1 + Tuning.SeedBonus * (g.S.Seeds + g.SeedsOnReplant);
            return Lang.T("We propose to fell a perfectly good tree in order to grow the same tree faster. The board is thrilled.") + "\n\n"
                + Lang.T("You lose: tree height, Jollars, upgrades, ornaments and open areas.") + "\n"
                + Lang.T("You keep: your Seeds, your clothes, your achievements and your statistics.") + "\n"
                + Lang.F("You gain: {0}. From then on every sale pays {1} instead of {2}, in this tree and every later one.", Seeds(g.SeedsOnReplant), Multiplier(after), Multiplier(g.SeedMultiplier));
        }

        public static string Ending(Game g)
        {
            return Lang.T("The tree has touched the North Star. The star turned out to be warm, bright and not for sale. ")
                + Lang.T("Leadership has described this as a missed opportunity.") + "\n\n"
                + Lang.T("Thank you for your work. Next year's target is two stars.") + "\n\n" + Stats(g.S);
        }

        public static string Stats(GameState s)
        {
            string text = Lang.F("Time worked: {0}\nTrees replanted: {1}\nThings absorbed: {2}\nBiggest snowball: {3}\nTallest tree: {4}\nJollars earned: {5}",
                Time(s.PlaySeconds), s.Replants, s.PropsAbsorbed.ToString("N0", CultureInfo.InvariantCulture), Metres(s.BiggestBall), Metres(s.BestHeight), Number(s.TotalCheer));
            if (s.Won) text += "\n" + Lang.F("Star reached after: {0}", Time(s.WonAtSeconds));
            return text;
        }

        // ---- Formatting ----

        static readonly string[] Suffixes = { "", " K", " M", " B", " T", " Qa", " Qi", " Sx", " Sp", " Oc" };

        public static string Number(double v)
        {
            if (v < 10) return v.ToString("0.0", CultureInfo.InvariantCulture);
            if (v < 1000) return Math.Floor(v).ToString("0", CultureInfo.InvariantCulture);
            int i = 0;
            while (v >= 999.5 && i < Suffixes.Length - 1) { v /= 1000; i++; }
            if (v >= 1000) return v.ToString("0.00e0", CultureInfo.InvariantCulture);
            return v.ToString(v < 10 ? "0.00" : v < 100 ? "0.0" : "0", CultureInfo.InvariantCulture) + Suffixes[i];
        }

        public static string Metres(double m)
        {
            return Lang.F("{0} m", m.ToString(m < 10 ? "0.00" : m < 100 ? "0.0" : "0", CultureInfo.InvariantCulture));
        }

        public static string Multiplier(double m) { return "x" + m.ToString("0.0", CultureInfo.InvariantCulture); }

        public static string Time(double seconds)
        {
            var t = TimeSpan.FromSeconds(seconds);
            if (t.TotalHours >= 1) return Lang.F("{0} h {1} min", (int)t.TotalHours, t.Minutes);
            return t.TotalMinutes >= 1 ? Lang.F("{0} min", t.Minutes) : Lang.F("{0} s", t.Seconds);
        }
    }
}
