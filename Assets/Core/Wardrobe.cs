namespace ChristmasTree.Core
{
    /// <summary>What can be chosen in the wardrobe. The first two are the player's own, the rest is for the gnomes.</summary>
    public enum Look { Mittens, Sleeves, GnomeClothes, GnomeHats, GnomeBeards, GnomeVoices, GnomeAntics }

    /// <summary>Cosmetics: how tall the tallest tree so far has to be for each choice. The first of every kind is always there.</summary>
    public static class Wardrobe
    {
        public static readonly int[][] Unlock =
        {
            new[] { 0, 0, 4, 7, 18, 32, 90, 250 },
            new[] { 0, 0, 7, 18, 55, 150 },
            new[] { 0, 4, 18, 32, 90, 400 },
            new[] { 0, 0, 7, 32, 55, 250 },
            new[] { 0, 0, 18, 55, 150 },
            new[] { 0, 4, 18, 90 },
            new[] { 0, 7, 32, 90, 250 },
        };

        public static int Count(Look look) { return Unlock[(int)look].Length; }
    }
}
