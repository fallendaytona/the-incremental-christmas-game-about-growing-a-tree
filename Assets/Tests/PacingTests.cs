using System.Collections.Generic;
using System.Linq;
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
            // Some buildings are too big until later areas raise the limit, but most of a ring must fit its own limit and everything the last one.
            float[] sizes = Sizes(ring).ToArray();
            Assert.Greater(sizes.Count(s => s / Tuning.AbsorbRatio <= Tuning.RingCap[ring]), sizes.Length * 0.9, "ring " + ring);
            Assert.LessOrEqual(sizes.Max() / Tuning.AbsorbRatio, Tuning.RingCap[Tuning.RingCap.Length - 1], "ring " + ring);
            if (ring > 0) Assert.LessOrEqual(Sizes(ring).Min() / Tuning.AbsorbRatio, Tuning.RingCap[ring - 1], "ring " + ring);
        }
    }

    /// <summary>One long break in every run must not win or replace a replant cycle, whether it comes early or late.</summary>
    [TestCase(600)]
    [TestCase(1200)]
    [TestCase(1800)]
    [TestCase(2400)]
    public void ALongBreakIsAHelpAndNotAShortcut(double after)
    {
        var game = new Game(new GameState());
        var bot = new Bot(game);
        int run = -1;
        double breakAt = 0;
        int paid = 0;
        while (!game.S.Won && game.S.PlaySeconds < 5 * 3600)
        {
            if (game.S.Replants != run) { run = game.S.Replants; breakAt = game.S.PlaySeconds + after; }
            if (breakAt > 0 && game.S.PlaySeconds >= breakAt)
            {
                breakAt = 0;
                int seedsBefore = game.SeedsOnReplant;
                if (game.ApplyOffline(24 * 3600) > 0) paid++;
                Assert.IsFalse(game.S.Won);
                double gained = Tuning.SeedBonus * (game.SeedsOnReplant - seedsBefore);
                Assert.Less(gained, 0.8 * game.SeedMultiplier, "break in run " + run + " was worth a whole cycle");
            }
            bot.Tick();
        }
        Assert.IsTrue(game.S.Won);
        Assert.Greater(paid, 0, "no break ever paid anything");
        Assert.Greater(game.S.PlaySeconds, 1.5 * 3600);
    }

    static IEnumerable<float> Sizes(int ring) { return new Game(new GameState()).Props.Where(p => p.Ring == ring).Select(p => p.Size); }
}
