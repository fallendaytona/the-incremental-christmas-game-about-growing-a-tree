using System;
using NUnit.Framework;
using Snowstar.Core;

public class PacingTests
{
    [TestCase(0.8f, 0, false)]
    [TestCase(0.8f, 1, false)]
    [TestCase(0.8f, 2, false)]
    [TestCase(1f, 0, false)]
    [TestCase(0.8f, 0, true)]
    [TestCase(0.8f, 1, true)]
    public void BotReachesTheStarInTwoToFourHours(float effort, int slot, bool charge)
    {
        var bot = new Bot(new Game(new GameState()), effort, slot, charge);
        bot.Run(5 * 3600);
        GameState s = bot.G.S;
        TestContext.WriteLine("won {0} after {1:F2} h, {2} replants, longest wait {3:F0} s", s.Won, s.PlaySeconds / 3600, s.Replants, bot.LongestWait);
        Assert.IsTrue(s.Won);
        Assert.That(s.PlaySeconds / 3600, Is.InRange(2, 4));
        Assert.That(s.Replants, Is.InRange(4, 6));
        Assert.Less(bot.LongestWait, 300);
    }

    [Test]
    public void EveryRingCanGrowABallThatOpensTheNext()
    {
        for (int ring = 0; ring < Tuning.RingCap.Length; ring++)
        {
            // Largest prop of the ring must be catchable at or below the ring's cap.
            Assert.LessOrEqual(Game.RequiredDiameter(LargestTier(ring)), Tuning.RingCap[ring], "ring " + ring);
            if (ring > 0) Assert.LessOrEqual(Game.RequiredDiameter(SmallestTier(ring)), Tuning.RingCap[ring - 1], "ring " + ring);
        }
    }

    /// <summary>One long break in every run must not win or replace a replant cycle.</summary>
    [Test]
    public void ALongBreakIsAHelpAndNotAShortcut()
    {
        var game = new Game(new GameState());
        var bot = new Bot(game);
        int run = -1;
        double breakAt = 0;
        while (!game.S.Won && game.S.PlaySeconds < 5 * 3600)
        {
            if (game.S.Replants != run) { run = game.S.Replants; breakAt = game.S.PlaySeconds + 600; }
            if (breakAt > 0 && game.S.PlaySeconds >= breakAt)
            {
                breakAt = 0;
                int seedsBefore = game.SeedsOnReplant;
                game.ApplyOffline(24 * 3600);
                Assert.IsFalse(game.S.Won);
                double gained = Tuning.SeedBonus * (game.SeedsOnReplant - seedsBefore);
                Assert.Less(gained, 0.8 * game.SeedMultiplier, "break in run " + run + " was worth a whole cycle");
            }
            bot.Tick();
        }
        Assert.IsTrue(game.S.Won);
        Assert.Greater(game.S.PlaySeconds, 1.5 * 3600);
    }

    static int LargestTier(int ring) { int t = 0; foreach (Prop p in new Game(new GameState()).Props) if (p.Ring == ring) t = Math.Max(t, p.Tier); return t; }
    static int SmallestTier(int ring) { int t = 99; foreach (Prop p in new Game(new GameState()).Props) if (p.Ring == ring) t = Math.Min(t, p.Tier); return t; }
}
