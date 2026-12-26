using System;
using System.Globalization;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>Every joke in the game, next to the plain facts it must not hide.</summary>
    public static class Words
    {
        public static readonly string[] RingNames = { "Head Office", "the Break Room Gardens", "Middle Management", "the Executive Suburbs", "the Offshore Hills" };

        // Same order as the Upgrade enum: name, effect per level.
        /// <summary>The sign at the tree, then one for every further ring, in the order of RingNames.</summary>
        public static readonly string[] Signs =
        {
            "TREE OF THE YEAR\nTarget: 1000 m\nMorale: also a target",
            "BREAK ROOM GARDENS\nBreaks are deducted\nfrom your breaks",
            "MIDDLE MANAGEMENT\nPlease melt in\nthe areas provided",
            "EXECUTIVE SUBURBS\nYour home is our\ngrowth potential",
            "OFFSHORE HILLS\nNothing to see here,\nsays our accountant",
        };

        public static readonly string[,] Upgrades =
        {
            { "Agile Boots", "+8% speed. Now with stand-ups." },
            { "Compression Gloves", "+12% snow per object" },
            { "Company Thermos", "-10% melting. The coffee is cold too." },
            { "Creative Accounting", "+22% Cheer per deposit" },
            { "Talent Grabber", "Pulls objects in from further" },
            { "Pre-Rolled Funding", "+12% starting ball size" },
            { "Seasonal Gnomes", "Earn Cheer without you. Unpaid." },
            { "Mandatory Espresso", "+25% stamina for charging" },
        };

        // Same order as the Ornament enum: name, effect, joke.
        public static readonly string[,] Ornaments =
        {
            { "Bauble of Record Profits", "+50% Cheer per deposit", "Hollow, shiny and easy to break. Leadership relates." },
            { "Performance Tinsel", "+20% ball speed", "Adds no value on its own, but look at it move." },
            { "Candy Cane Hook", "Pulls objects in from further", "Networking, in edible form." },
            { "Bell of Constant Availability", "Doubles gnome income", "It rings on weekends too." },
            { "Icicle of Feedback", "-25% melting", "Cold, pointed and given once a year." },
            { "Gingerbread Middle Manager", "+25% snow per object", "Holds everything together. Nobody knows how." },
            { "Paper Snowflake", "Doubles snow gained by rolling", "Each one is unique. Please use the template." },
            { "Candle Burnt at Both Ends", "Objects return 30% sooner", "Our employee of the month, eleven years running." },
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
        };

        public static readonly string[] Hints =
        {
            "Walk up to the snowball, hold the left mouse button and push with WASD. Outlined things fit into it.",
            "Snow melts, so deliver it. Push the ball into the stone basin under the tree.",
            "The tree grew, and you earned Cheer. Press Tab to order equipment.",
            "Too big for now. The tag shows the ball size you need. Hold Shift to charge: it takes slightly bigger things.",
            "You can replant now, on the order sheet (Tab). You lose this tree and gain Seeds, which multiply all Cheer for good.",
        };

        public static string Memo(int milestone)
        {
            int ring = Tuning.MilestoneOpensRing[milestone];
            string fact = ring > 0 ? "\nNew area: " + RingNames[ring] + ". The ice wall is melting." : "";
            return Memos[milestone] + fact;
        }

        public static string Offline(double seconds, double gain)
        {
            return "You were away for " + Time(seconds) + ". The gnomes kept working and earned " + Number(gain) + " Cheer.\n\n"
                + "Nobody asked them to. We call that culture. (Gnomes work at a quarter of their pace while you are gone, for up to 2 hours.)";
        }

        public static string Replant(Game g)
        {
            double after = 1 + Tuning.SeedBonus * (g.S.Seeds + g.SeedsOnReplant);
            return "We propose to fell a perfectly good tree in order to grow the same tree faster. The board is thrilled.\n\n"
                + "You lose: tree height, Cheer, upgrades, ornaments and open areas.\n"
                + "You gain: " + g.SeedsOnReplant + (g.SeedsOnReplant == 1 ? " Seed" : " Seeds") + ". All Cheer is multiplied by " + Multiplier(after) + " instead of " + Multiplier(g.SeedMultiplier) + ", for good.";
        }

        public static string Ending(Game g)
        {
            return "The tree has touched the North Star. The star turned out to be warm, bright and not for sale. "
                + "Leadership has described this as a missed opportunity.\n\n"
                + "Thank you for your work. Next year's target is two stars.\n\n" + Stats(g.S);
        }

        public static string Stats(GameState s)
        {
            string text = "Time worked: " + Time(s.PlaySeconds) + "\nTrees replanted: " + s.Replants + "\nThings absorbed: " + s.PropsAbsorbed.ToString("N0", CultureInfo.InvariantCulture)
                + "\nBiggest snowball: " + Metres(s.BiggestBall) + "\nTallest tree: " + Metres(s.BestHeight) + "\nCheer earned: " + Number(s.TotalCheer);
            if (s.Won) text += "\nStar reached after: " + Time(s.WonAtSeconds);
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
            return m.ToString(m < 10 ? "0.00" : m < 100 ? "0.0" : "0", CultureInfo.InvariantCulture) + " m";
        }

        public static string Multiplier(double m) { return "x" + m.ToString("0.0", CultureInfo.InvariantCulture); }

        public static string Time(double seconds)
        {
            var t = TimeSpan.FromSeconds(seconds);
            if (t.TotalHours >= 1) return (int)t.TotalHours + " h " + t.Minutes + " min";
            return t.TotalMinutes >= 1 ? t.Minutes + " min" : t.Seconds + " s";
        }
    }
}
