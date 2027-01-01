using UnityEngine;
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ChristmasTree.Core;

public class RulesTests
{
    const float Dt = 0.02f;

    static Game NewGame(Action<GameState> setup = null)
    {
        var s = new GameState { HasBall = true };
        if (setup != null) setup(s);
        return new Game(s);
    }

    /// <summary>A state just below the given height, with the milestones below it already claimed.</summary>
    static void AtHeight(GameState s, double height)
    {
        s.Water = Tuning.WaterFor(height);
        s.Milestones = Tuning.MilestoneHeights.Count(h => h <= height);
    }

    [Test]
    public void AchievementIsToldOnceAndSurvivesReplanting()
    {
        var g = NewGame(s => { AtHeight(s, Tuning.ReplantHeight + 1); s.PropsAbsorbed = 100; });
        int told = 0;
        g.Achieved += a => { if (a == Achievement.Replant) told++; };
        Assert.IsTrue(g.Replant());
        g.Step(Dt, 0, 0);
        g.Step(Dt, 0, 0);
        Assert.AreEqual(1, told);
        Assert.IsTrue(g.S.Achievements[(int)Achievement.Absorb100], "kept through the replant");
    }

    [Test]
    public void OldSaveIsGrantedWhatItEarnedAndShortListsKeepTheirs()
    {
        var s = new GameState { Won = true, Replants = 5, Achievements = new[] { false, true } };
        Assert.IsTrue(s.Sanitise());
        Assert.AreEqual(GameState.AchievementCount, s.Achievements.Length);
        Assert.IsTrue(s.Achievements[1]);
        new Game(s);
        Assert.IsTrue(s.Achievements[(int)Achievement.Star]);
        Assert.IsTrue(s.Achievements[(int)Achievement.Replant5]);
        var back = JsonUtility.FromJson<GameState>(JsonUtility.ToJson(s));
        CollectionAssert.AreEqual(s.Achievements, back.Achievements);
    }

    [Test]
    public void MaxedBoughtJustBeforeReplantingStillCounts()
    {
        var g = NewGame(s => { AtHeight(s, Tuning.ReplantHeight + 1); s.Cheer = 1e12; s.Upgrades[(int)Upgrade.Steering] = Tuning.UpgradeMax[(int)Upgrade.Steering] - 1; });
        Assert.IsTrue(g.Buy(Upgrade.Steering));
        Assert.IsTrue(g.Replant());
        Assert.IsTrue(g.S.Achievements[(int)Achievement.Maxed]);
    }

    static void PutAtBasin(Game g) { g.S.BallX = 0; g.S.BallZ = -(Tuning.BasinRadius + g.S.BallDiameter * 0.5f - 0.1f); }
    static void PutAway(Game g) { g.S.BallX = 0; g.S.BallZ = -7f - g.S.BallDiameter; }

    static int FirstOfTier(Game g, int tier) { return Array.FindIndex(g.Props, p => p.Tier == tier); }

    // ---- Ball ----

    [Test]
    public void SmallPropIsAbsorbedAndGrowsTheBall()
    {
        Game g = NewGame();
        int i = FirstOfTier(g, 0);
        g.S.BallX = g.Props[i].X; g.S.BallZ = g.Props[i].Z;
        float before = g.S.BallDiameter;
        g.Step(Dt, 0, 0);
        Assert.IsFalse(g.Props[i].Present);
        Assert.Greater(g.S.BallDiameter, before);
        Assert.AreEqual(1, g.S.PropsAbsorbed);
    }

    [Test]
    public void BigPropBlocksAndPushesTheBallOut()
    {
        Game g = NewGame();
        int i = FirstOfTier(g, 3);
        g.S.BallX = g.Props[i].X + 0.05f; g.S.BallZ = g.Props[i].Z;
        g.Step(Dt, 0, 0);
        g.Step(Dt, 0, 0);
        Assert.IsTrue(g.Props[i].Present);
        double d = Math.Sqrt(Math.Pow(g.S.BallX - g.Props[i].X, 2) + Math.Pow(g.S.BallZ - g.Props[i].Z, 2));
        Assert.Greater(d, (g.Props[i].Size + g.S.BallDiameter) * 0.5f * 0.95f);
    }

    [Test]
    public void AbsorbedPropComesBackButNotUnderTheBall()
    {
        Game g = NewGame();
        int i = FirstOfTier(g, 0);
        g.S.BallX = g.Props[i].X; g.S.BallZ = g.Props[i].Z;
        g.Step(Dt, 0, 0);
        for (float t = 0; t < Tuning.RespawnSeconds + 5; t += Dt) g.Step(Dt, 0, 0);
        Assert.IsFalse(g.Props[i].Present, "returned under the ball");
        PutAway(g);
        g.Step(Dt, 0, 0);
        g.Step(Dt, 0, 0);
        Assert.IsTrue(g.Props[i].Present);
    }

    [Test]
    public void MeltShrinksTowardsTheStartSizeAndColdSlowsIt()
    {
        Game warm = NewGame(s => { s.BallDiameter = 1.5f; });
        Game cold = NewGame(s => { s.BallDiameter = 1.5f; s.Upgrades[(int)Upgrade.Cold] = 10; });
        foreach (Game g in new[] { warm, cold })
            foreach (int i in Enumerable.Range(0, g.Props.Length)) g.Props[i].Respawn = 1e6f;
        PutAway(warm); PutAway(cold);
        for (int n = 0; n < 500; n++) { warm.Step(Dt, 0, 0); cold.Step(Dt, 0, 0); }
        Assert.Less(warm.S.BallDiameter, 1.5f);
        Assert.Less(warm.S.BallDiameter, cold.S.BallDiameter);
        for (int n = 0; n < 200000; n++) warm.Step(0.05f, 0, 0);
        Assert.AreEqual(warm.StartDiameter, warm.S.BallDiameter, 0.01f);
    }

    [Test]
    public void RingCapStopsGrowthButNeverShrinksABall()
    {
        Game g = NewGame(s => { AtHeight(s, 40); s.BallDiameter = 14f; });
        g.S.BallX = 0; g.S.BallZ = -20f;
        float before = g.S.BallDiameter;
        g.Step(Dt, 0, -1);
        Assert.AreEqual(before, g.S.BallDiameter, 0.02f);

        Game small = NewGame(s => { s.BallDiameter = Tuning.RingCap[0] - 0.001f; s.Upgrades[(int)Upgrade.Density] = 20; });
        int i = FirstOfTier(small, 3);
        small.S.BallX = small.Props[i].X; small.S.BallZ = small.Props[i].Z;
        small.Step(Dt, 0, 0);
        Assert.LessOrEqual(small.S.BallDiameter, Tuning.RingCap[0] + 1e-4f);
    }

    [Test]
    public void ClosedIceWallHoldsTheBall()
    {
        Game g = NewGame();
        g.S.BallX = 0; g.S.BallZ = -25;
        for (int n = 0; n < 1000; n++) g.Step(Dt, 0, -1);
        Assert.LessOrEqual(Math.Sqrt(g.S.BallX * g.S.BallX + g.S.BallZ * g.S.BallZ), Tuning.RingOuter[0]);
    }

    [Test]
    public void ShuttleReturnsTheBallAndCostsCollectedSnow()
    {
        Game g = NewGame(s => { s.BallDiameter = 2f; s.BallX = 20; s.BallZ = 5; });
        double before = g.DepositValue;
        g.Shuttle();
        Assert.AreEqual(before * Tuning.ShuttleKeeps, g.DepositValue, before * 0.001);
        Assert.Less(Math.Abs(g.S.BallX) + Math.Abs(g.S.BallZ), 9f);
    }

    // ---- Deposit ----

    [Test]
    public void DepositPaysOnceAndUsesUpTheBall()
    {
        Game g = NewGame(s => { s.BallDiameter = 2f; PutAwayState(s); });
        int deposits = 0;
        g.Deposited += _ => deposits++;
        PutAtBasin(g);
        double expected = g.DepositValue;
        g.Step(Dt, 0, 0);
        Assert.AreEqual(1, deposits);
        Assert.AreEqual(expected, g.S.Cheer, expected * 0.05);
        Assert.AreEqual(g.S.Cheer, g.S.Water, 1e-9);

        for (int n = 0; n < 50; n++) g.Step(Dt, 0, 0);
        Assert.AreEqual(1, deposits, "paid again without a ball");
        Assert.IsFalse(g.S.HasBall, "the sold ball is gone");
        Assert.AreEqual(0, g.DepositValue);
    }

    static void PutAwayState(GameState s) { s.BallX = 0; s.BallZ = -15; }

    [Test]
    public void UnchangedBallPaysNothing()
    {
        Game g = NewGame();
        for (int n = 0; n < 20; n++)
        {
            g.S.BallDiameter = g.StartDiameter;
            PutAway(g); g.Step(1e-5f, 0, 0);
            g.S.BallDiameter = g.StartDiameter;
            PutAtBasin(g); g.Step(1e-5f, 0, 0);
        }
        Assert.Less(g.S.Cheer, 0.01);
    }

    [Test]
    public void BuyingStartSizeMidRollKeepsTheCollectedSnow()
    {
        Game g = NewGame(s => { s.BallDiameter = 0.55f; s.Cheer = 1e9; PutAwayState(s); });
        double before = g.DepositValue;
        Assert.IsTrue(g.Buy(Upgrade.StartSize));
        Assert.IsTrue(g.Buy(Upgrade.StartSize));
        Assert.AreEqual(before, g.DepositValue, before * 0.01);
        Assert.GreaterOrEqual(g.S.BallDiameter, g.StartDiameter);
    }

    [Test]
    public void BuyingSpendsCheerButNeverShrinksTheTree()
    {
        Game g = NewGame(s => { s.Cheer = 10; s.Water = 500; });
        double height = g.Height;
        Assert.IsTrue(g.Buy(Upgrade.Speed));
        Assert.AreEqual(0, g.S.Cheer, 1e-9);
        Assert.IsFalse(g.Buy(Upgrade.Speed));
        Assert.AreEqual(height, g.Height);
    }

    [Test]
    public void UpgradesStopAtTheirMaximum()
    {
        Game g = NewGame(s => { s.Cheer = 1e300; s.BestHeight = 1000; });
        foreach (Upgrade u in Enum.GetValues(typeof(Upgrade)))
        {
            while (g.Buy(u)) { }
            Assert.AreEqual(Tuning.UpgradeMax[(int)u], g.Level(u));
        }
    }

    // ---- Milestones, ornaments, replanting ----

    [Test]
    public void OneDepositCanCrossSeveralMilestones()
    {
        Game g = NewGame(s => { AtHeight(s, 39); s.BallDiameter = 12f; s.Milestones = 0; });
        PutAway(g); g.Step(Dt, 0, 0);
        PutAtBasin(g); g.Step(Dt, 0, 0);
        int expected = Tuning.MilestoneHeights.Count(h => h <= g.Height);
        Assert.Greater(expected, 1);
        Assert.AreEqual(expected, g.S.Milestones);
        Assert.AreEqual(expected, g.S.Pending.Count);
        while (g.ChooseOrnament(1)) { }
        Assert.AreEqual(expected, g.S.Ornaments.Sum());
    }

    [Test]
    public void OffersHaveThreeDifferentOrnamentsAndCannotBeRerolled()
    {
        Func<GameState> play = () =>
        {
            Game g = NewGame(s => { AtHeight(s, 999); s.Milestones = 0; s.Upgrades[(int)Upgrade.Gnomes] = 1; s.BestDeposit = 1; });
            g.Step(Dt, 0, 0);
            return g.S;
        };
        GameState a = play(), b = play();
        Assert.AreEqual(Tuning.MilestoneHeights.Length, a.Pending.Count);
        for (int i = 0; i < a.Pending.Count; i++)
        {
            OrnamentChoice c = a.Pending[i];
            Assert.AreEqual(3, new[] { c.A, c.B, c.C }.Distinct().Count());
            Assert.AreEqual(c.A, b.Pending[i].A);
        }
    }

    [Test]
    public void ReplantResetsTheRunAndKeepsThePermanentPart()
    {
        Game g = NewGame(s =>
        {
            AtHeight(s, 300); s.Cheer = 1e6; s.BestDeposit = 5000; s.BallDiameter = 20f; s.BallX = 150; s.BallZ = 40;
            s.Upgrades[0] = 5; s.Ornaments[2] = 3; s.Won = true; s.Seeds = 4;
            s.Pending.Add(new OrnamentChoice { A = 0, B = 1, C = 2 });
        });
        g.Props[0].Respawn = 30;
        int seeds = g.SeedsOnReplant;
        Assert.Greater(seeds, 0);
        Assert.IsTrue(g.Replant());
        Assert.AreEqual(4 + seeds, g.S.Seeds);
        Assert.AreEqual(1, g.S.Replants);
        Assert.IsTrue(g.S.Won);
        Assert.AreEqual(0, g.S.Water + g.S.Cheer + g.S.BestDeposit);
        Assert.AreEqual(0, g.S.Upgrades.Sum() + g.S.Ornaments.Sum() + g.S.Milestones + g.S.Pending.Count);
        Assert.AreEqual(0, g.OpenRing);
        Assert.AreEqual(Tuning.BaseStartDiameter, g.S.BallDiameter, 1e-4);
        Assert.IsTrue(g.Props.All(p => p.Present));
        Assert.IsFalse(g.Replant(), "too low to replant again");
        g.Step(Dt, 0, 0);
        Assert.Less(g.S.Cheer, 0.01, "old snow reached the new run");
    }

    [Test]
    public void ReachingTheStarWinsOnce()
    {
        Game g = NewGame(s =>
        {
            AtHeight(s, 999.999); s.Upgrades[(int)Upgrade.Gnomes] = 20; s.BestDeposit = Tuning.WaterFor(1000);
        });
        int wins = 0;
        g.Won += () => wins++;
        for (int n = 0; n < 200; n++) g.Step(Dt, 0, 0);
        Assert.AreEqual(1, wins, "gnome income must be able to win, once");
    }

    // ---- Offline ----

    static Game WithGnomes(double height)
    {
        return NewGame(s => { AtHeight(s, height); s.Upgrades[(int)Upgrade.Gnomes] = 10; s.BestDeposit = 1000; });
    }

    [Test]
    public void OfflineGainIsCappedAndNeverNegative()
    {
        double cap = WithGnomes(20).ApplyOffline(Tuning.OfflineCapSeconds);
        Assert.Greater(cap, 0);
        Assert.AreEqual(cap, WithGnomes(20).ApplyOffline(1e9), 1e-6);
        Assert.AreEqual(0, WithGnomes(20).ApplyOffline(-500));
        Assert.AreEqual(0, WithGnomes(20).ApplyOffline(double.NaN));
        Assert.AreEqual(0, NewGame().ApplyOffline(3600), "no gnomes, no income");
    }

    [Test]
    public void OfflineCannotWinAndNeverLowersWater()
    {
        Game g = WithGnomes(990);
        g.S.BestDeposit = 1e30;
        g.ApplyOffline(1e9);
        Assert.IsFalse(g.S.Won);
        Assert.Less(g.Height, Tuning.StarHeight);

        Game close = WithGnomes(999.9);
        double water = close.S.Water;
        close.ApplyOffline(1e9);
        Assert.AreEqual(water, close.S.Water);

        Game after = WithGnomes(1500);
        after.S.Won = true;
        water = after.S.Water;
        Assert.Greater(after.ApplyOffline(3600), 0);
        Assert.Greater(after.S.Water, water);
    }

    // ---- Snow and fire ----

    [TestCase(0.5f, 0)]
    [TestCase(0.9f, 1)]
    public void OnlyAClearlySmallerRestingBallIsTakenUp(float share, int left)
    {
        var g = new Game(new GameState { HasBall = true, BallX = 0, BallZ = -6, BallDiameter = 1.6f });
        g.S.Resting.Add(new SnowBall { X = 0, Z = -6.5f, Diameter = 1.6f * share });
        g.NoMelt = true;
        g.Step(0.001f, 0, 0);
        Assert.AreEqual(left, g.S.Resting.Count);
        Assert.AreEqual(left == 0, g.S.Achievements[(int)Achievement.Merge]);
        if (left == 0) Assert.Greater(g.S.BallDiameter, 1.6f);
    }

    [TestCase(0.9f, false)]
    [TestCase(1.2f, true)]
    public void OnlyABallAsBigAsTheHeaterKnocksItOut(float share, bool doused)
    {
        var g = new Game(new GameState { HasBall = true, Milestones = 2 });
        Brazier f = g.Braziers.First(b => b.Swing == 0);
        g.S.BallDiameter = f.Radius * Tuning.FireSize * share;
        g.S.BallX = f.X; g.S.BallZ = f.Z + 0.01f;
        bool out_ = false;
        g.Doused += _ => out_ = true;
        g.Step(0.001f, 0, 0);
        Assert.AreEqual(doused, out_);
        Assert.AreEqual(doused, g.S.Achievements[(int)Achievement.Douse]);
    }

    [Test]
    public void NoFireStandsOrDrivesInABigPropOrAnotherFire()
    {
        var g = new Game(new GameState());
        for (int i = 0; i < g.Braziers.Length; i++)
            foreach (Prop p in g.Props)
                if (p.Size > Tuning.ShoveMax) Assert.IsFalse(Layout.InLane(g.Braziers[i], p.X, p.Z, p.Size * 0.5f), "fire " + i);
        Assert.AreEqual(20, g.Braziers.Count(b => b.Swing > 0));
    }

    [Test]
    public void FertiliserGrowsTheTreeFasterButPaysNoMore()
    {
        var g = new Game(new GameState { Cheer = 1e9, BestHeight = 1000 });
        Assert.IsTrue(g.Buy(Upgrade.Fertiliser));
        double cheer = g.S.Cheer, water = g.S.Water;
        g.S.Upgrades[(int)Upgrade.Gnomes] = 1;
        g.S.BestDeposit = 1000;
        g.Step(1f, 0, 0);
        Assert.AreEqual((g.S.Cheer - cheer) * 1.1, g.S.Water - water, 1e-6);
    }

    // ---- Layout ----

    [Test]
    public void EveryPropLeavesTheAvenuesFree()
    {
        foreach (Prop p in NewGame().Props)
        {
            float toAxis = Math.Min(Math.Abs(p.X), Math.Abs(p.Z));
            float largestBlocked = p.Size / Tuning.AbsorbRatio;
            Assert.GreaterOrEqual(toAxis - p.Size * 0.5f, largestBlocked * 0.75f - 1e-3f, "tier " + p.Tier);
        }
    }

    [Test]
    public void LayoutIsTheSameEveryTime()
    {
        Game a = NewGame(), b = NewGame();
        CollectionAssert.AreEqual(a.Props, b.Props);
    }

    // ---- Save ----

    string folder;

    [SetUp] public void MakeFolder() { folder = Path.Combine(Path.GetTempPath(), "christmastree-test-" + Guid.NewGuid()); Directory.CreateDirectory(folder); }
    [TearDown] public void RemoveFolder() { Directory.Delete(folder, true); }
    string SavePath { get { return Path.Combine(folder, "save.json"); } }

    [Test]
    public void SaveRoundTripKeepsPendingChoices()
    {
        var file = new SaveFile(SavePath);
        var s = new GameState { Water = 1.23456789e14, Seeds = 7, Won = true, BallDiameter = 3.5f, HasBall = true };
        s.Upgrades[3] = 9;
        s.Pending.Add(new OrnamentChoice { A = 4, B = 5, C = 6 });
        file.Write(s, DateTime.UtcNow);
        GameState back;
        Assert.AreEqual(LoadResult.Loaded, new SaveFile(SavePath).Load(out back));
        Assert.AreEqual(s.Water, back.Water, 1);
        Assert.AreEqual(9, back.Upgrades[3]);
        Assert.AreEqual(5, back.Pending[0].B);
        Assert.AreEqual(3.5f, back.BallDiameter);
        Assert.IsTrue(back.Won && back.HasBall);
    }

    [Test]
    public void DamagedSaveFallsBackThenIsKeptAside()
    {
        var file = new SaveFile(SavePath);
        GameState back;
        Assert.AreEqual(LoadResult.None, file.Load(out back));
        file.Write(new GameState { Seeds = 1 }, DateTime.UtcNow);
        file.Write(new GameState { Seeds = 2 }, DateTime.UtcNow);
        File.WriteAllText(SavePath, "{ not json");
        Assert.AreEqual(LoadResult.FromBackup, file.Load(out back));
        Assert.AreEqual(1, back.Seeds);
        Assert.AreEqual(LoadResult.Loaded, file.Load(out back), "reported once only");

        File.WriteAllText(SavePath, "");
        File.WriteAllText(SavePath + ".bak", "garbage");
        Assert.AreEqual(LoadResult.Damaged, file.Load(out back));
        Assert.IsNull(back);
        Assert.GreaterOrEqual(Directory.GetFiles(folder, "*.damaged-*").Length, 3);
    }

    [Test]
    public void KickingTheBallOutOfTheHandsSendsItAhead()
    {
        Game g = BesideBall(0.8f);
        for (int k = 0; k < g.Props.Length; k++) g.Props[k].Respawn = 1e6f;
        g.Drive(Dt, 0, 0, 0, 1, true, false);
        Assert.IsTrue(g.Pushing);
        float z = g.S.BallZ;
        Assert.IsTrue(g.Kick(1, 0));
        for (int n = 0; n < 50; n++) g.Drive(Dt, 0, 0, 0, 1, true, false);
        Assert.IsFalse(g.Pushing, "the button has to be pressed again");
        Assert.Greater(g.S.BallZ, z + 0.8f, "along the way it was pushed");
    }

    [Test]
    public void JumpClearsAChairButNotACart()
    {
        foreach (var (tier, over) in new[] { (15, true), (6, false) })
        {
            Game g = NewGame();
            int i = FirstOfTier(g, tier), landed = 0;
            g.Landed += _ => landed++;
            for (int k = 0; k < g.Props.Length; k++) if (k != i) g.Props[k].Respawn = 1e6f;
            float half = g.Props[i].Size * 0.5f;
            g.Props[i].X = 0; g.Props[i].Z = -15;
            g.S.PlayerX = 0; g.S.PlayerZ = -15 - half - 1.2f;
            for (int n = 0; n < 10; n++) g.Drive(Dt, 1, 0, 0, 1, false, true);
            Assert.IsTrue(g.Jump());
            Assert.IsFalse(g.Jump(), "not in the air");
            float top = 0;
            for (int n = 0; n < 100; n++) { g.Drive(Dt, 1, 0, 0, 1, false, true); top = Math.Max(top, g.Lift); }
            Assert.AreEqual(1, landed);
            Assert.AreEqual(0, g.Lift);
            Assert.AreEqual(Tuning.JumpSpeed * Tuning.JumpSpeed / (2 * Tuning.Gravity), top, 0.03f);
            Assert.AreEqual(over, g.S.PlayerZ > -15 + half, "tier " + tier);
        }
    }

    [Test]
    public void NobodyWalksThroughAFire()
    {
        Game g = NewGame();
        // One that stands still and one that patrols, alight and doused.
        foreach (int i in new[] { 0, 1 })
            foreach (float out_ in new[] { 0f, 60f })
            {
                Brazier fire = g.Braziers[i];
                g.Braziers[i].Out = out_;
                g.S.PlayerX = fire.X; g.S.PlayerZ = fire.Z - 4;
                for (int step = 0; step < 100; step++)
                {
                    fire = g.Braziers[i];
                    float x = fire.X - g.S.PlayerX, z = fire.Z - g.S.PlayerZ, d = (float)Math.Sqrt(x * x + z * z);
                    g.Drive(0.02f, 1, 0, x / d, z / d, false, false);
                    fire = g.Braziers[i];
                    x = fire.X - g.S.PlayerX; z = fire.Z - g.S.PlayerZ;
                    Assert.GreaterOrEqual((float)Math.Sqrt(x * x + z * z), fire.Radius * Tuning.FireBody + Tuning.PlayerRadius - 0.01f);
                }
            }
    }

    static float Pace(Game g) { return (float)Math.Sqrt(g.WalkX * g.WalkX + g.WalkZ * g.WalkZ); }

    /// <summary>Walks or runs south along the avenue, away from everything, for some seconds.</summary>
    static void Go(Game g, float seconds, bool fast) { for (int i = 0; i < seconds * 50; i++) g.Drive(0.02f, 1, 0, 0, -1, false, fast); }

    [Test]
    public void AJumpCarriesALittleFaster()
    {
        Game g = NewGame();
        g.S.PlayerX = 0; g.S.PlayerZ = -12;
        Go(g, 1, false);
        float walking = Pace(g), top = 0;
        for (int hop = 0; hop < 3; hop++)
        {
            Assert.IsTrue(g.Jump());
            while (g.Lift > 0) { Go(g, 0.02f, false); top = Math.Max(top, Pace(g)); }
        }
        Assert.Greater(top, walking * 1.08f);
        Assert.LessOrEqual(top, walking * Tuning.JumpPace + 0.01f, "hopping does not add up");
    }

    [Test]
    public void DuckingAtARunSlides()
    {
        Game g = NewGame();
        g.S.PlayerX = 0; g.S.PlayerZ = -12;
        g.Crouching = true;
        Go(g, 1, false);
        Assert.IsFalse(g.Sliding, "not from a creep");
        g.Crouching = false;
        Go(g, 1, true);
        float running = Pace(g);
        g.Crouching = true;
        Go(g, 0.02f, false);
        Assert.IsTrue(g.Sliding);
        Assert.Greater(Pace(g), running * 1.15f);
        Go(g, 2, false);
        Assert.IsFalse(g.Sliding, "it runs out");
        Assert.AreEqual(g.WalkingSpeed * Tuning.CrouchFactor, Pace(g), 0.1f);
        g.Crouching = false;
        Go(g, 1, true);
        g.Crouching = true;
        Go(g, 0.1f, false);
        Assert.IsTrue(g.Jump());
        Go(g, 0.1f, false);
        Assert.IsFalse(g.Sliding, "a jump ends it");
        Assert.Greater(Pace(g), running * 0.9f, "and keeps the speed");
    }

    /// <summary>Stands on the south avenue and holds the grip, looking south, until a ball is finished.</summary>
    static void RollOne(Game g, float z)
    {
        g.S.PlayerX = 0; g.S.PlayerZ = z;
        g.Drive(0.02f, 0, 0, 0, -1, false, false);
        bool made = false;
        Action done = () => made = true;
        g.Made += done;
        for (int i = 0; i < 100 && !made; i++) g.Drive(0.02f, 0, 0, 0, -1, true, false);
        g.Made -= done;
        g.Drive(0.02f, 0, 0, 0, -1, false, false);
    }

    [Test]
    public void SeveralBallsLieAboutAndEachCanBeTakenUp()
    {
        Game g = NewGame(s => s.HasBall = false);
        RollOne(g, -10);
        g.S.BallDiameter = 1.2f;
        float firstZ = g.S.BallZ;
        RollOne(g, -18);
        Assert.IsTrue(g.S.HasBall);
        Assert.AreEqual(1, g.S.Resting.Count);
        Assert.AreEqual(firstZ, g.S.Resting[0].Z, 0.01f);
        Assert.Less(g.S.BallDiameter, 1, "the new one is small");

        // Back to the first one: it is taken into play and the second one rests.
        g.S.PlayerZ = firstZ + 1.4f;
        Assert.IsTrue(g.CanPush(0, -1));
        g.Drive(0.02f, 0, 0, 0, -1, true, false);
        Assert.IsTrue(g.Pushing);
        Assert.AreEqual(1.2f, g.S.BallDiameter, 0.01f);
        Assert.AreEqual(1, g.S.Resting.Count);
    }

    [Test]
    public void ANewBallNeedsAFreshPressAndRoom()
    {
        Game g = NewGame(s => s.HasBall = false);
        RollOne(g, -10);
        // Near the ball, or holding on since before, nothing new starts.
        g.S.PlayerZ = -12;
        Assert.IsFalse(g.CanMake(0, -1), "too near");
        for (int i = 0; i < 100; i++) g.Drive(0.02f, 0, 0, 0, -1, true, false);
        g.S.PlayerZ = -20;
        for (int i = 0; i < 100; i++) g.Drive(0.02f, 0, 0, 0, -1, true, false);
        Assert.IsEmpty(g.S.Resting);
        // Given up half way, the ball in play is the old one again.
        g.Drive(0.02f, 0, 0, 0, -1, false, false);
        for (int i = 0; i < 10; i++) g.Drive(0.02f, 0, 0, 0, -1, true, false);
        Assert.IsFalse(g.S.HasBall);
        g.Drive(0.02f, 0, 0, 0, -1, false, false);
        Assert.IsTrue(g.S.HasBall);
        Assert.IsEmpty(g.S.Resting);
        // Only so many.
        for (int i = 0; i < 8; i++) RollOne(g, -16 - 4 * i);
        Assert.AreEqual(Tuning.MaxBalls - 1, g.S.Resting.Count);
    }

    [Test]
    public void RestingBallsAreSolidAndAreKept()
    {
        Game g = NewGame(s => s.HasBall = false);
        RollOne(g, -10);
        RollOne(g, -18);
        SnowBall left = g.S.Resting[0];
        g.S.PlayerZ = left.Z - 3;
        for (int i = 0; i < 100; i++) g.Drive(0.02f, 1, 0, 0, 1, false, false);
        Assert.LessOrEqual(g.S.PlayerZ, left.Z - left.Diameter * 0.5f - Tuning.PlayerRadius + 0.01f);

        var saved = JsonUtility.FromJson<GameState>(JsonUtility.ToJson(g.S));
        Assert.IsTrue(saved.Sanitise());
        Assert.AreEqual(1, saved.Resting.Count);
        Assert.AreEqual(left.Z, saved.Resting[0].Z);

        float before = left.Diameter;
        g.S.Cheer = 1e9; g.S.BestHeight = 2000;
        Assert.IsTrue(g.Buy(Upgrade.StartSize));
        Assert.Greater(left.Diameter, before, "a bigger starting size is snow that is kept");
    }

    [Test]
    public void CrouchingIsSlowAndDoesNotSprint()
    {
        float[] way = new float[2];
        for (int k = 0; k < 2; k++)
        {
            Game g = NewGame();
            for (int i = 0; i < g.Props.Length; i++) g.Props[i].Respawn = 1e6f;
            g.S.PlayerX = 0; g.S.PlayerZ = -10;
            g.Crouching = k == 1;
            for (int n = 0; n < 50; n++) g.Drive(Dt, 1, 0, 0, -1, false, true);
            way[k] = -10 - g.S.PlayerZ;
        }
        Assert.Less(way[1], way[0] * 0.4f);
    }

    [Test]
    public void GnomesAndSignsStopThePlayerButNotTheBall()
    {
        Game g = BesideBall(0.5f);
        for (int i = 0; i < g.Props.Length; i++) g.Props[i].Respawn = 1e6f;
        int bumps = 0;
        g.Bumped += who => { Assert.AreEqual(7, who); bumps++; };
        g.S.PlayerX = 5; g.S.PlayerZ = -20;
        g.Bumpers.Add(new Bumper { X = 5, Z = -18, Radius = 0.3f, Height = 0.8f, Owner = 7 });
        for (int n = 0; n < 100; n++) g.Drive(Dt, 1, 0, 0, 1, false, false);
        Assert.Less(g.S.PlayerZ, -18.6f);
        Assert.Greater(bumps, 0);
        Assert.IsTrue(g.Jump());
        for (int n = 0; n < 50; n++) g.Drive(Dt, 1, 0, 0, 1, false, false);
        Assert.Greater(g.S.PlayerZ, -17.7f, "over the gnome");
        g.Bumpers.Clear();
        g.Bumpers.Add(new Bumper { X = g.S.BallX, Z = g.S.BallZ + 1.5f, Radius = 0.5f, Height = 1, Owner = 7 });
        float z = g.S.BallZ;
        for (int n = 0; n < 100; n++) g.Step(Dt, 0, 1);
        Assert.Greater(g.S.BallZ, z + 1.5f);
    }

    [Test]
    public void ANewAreaRaisesTheLimitEverywhere()
    {
        Game g = NewGame(s => { s.Milestones = 2; s.BestHeight = 7; s.Water = Tuning.WaterFor(7.1); s.HasBall = true; s.BallDiameter = 2.3f; s.BallX = 0; s.BallZ = -12; });
        for (int i = 0; i < g.Props.Length; i++) g.Props[i].Respawn = 1e6f;
        for (int i = 0; i < g.Braziers.Length; i++) g.Braziers[i].Out = 1e6f;
        g.NoMelt = true;
        Assert.AreEqual(Tuning.RingCap[1], g.Cap);
        for (int n = 0; n < 60; n++) g.Step(Dt, 0, -1);
        Assert.Greater(g.S.BallDiameter, 2.3f, "in the first area");
    }

    [Test]
    public void ClothesUnlockWithTheTreeAndSurviveReplanting()
    {
        Game g = NewGame();
        Assert.IsTrue(g.Wear(Look.Mittens, 1));
        Assert.IsFalse(g.Wear(Look.Mittens, 7));
        Assert.IsFalse(g.Wear(Look.Mittens, 99));
        g = NewGame(s => { s.Water = Tuning.WaterFor(260); s.BestHeight = 260; s.Milestones = 8; });
        Assert.IsTrue(g.Wear(Look.Mittens, 7));
        Assert.IsTrue(g.Replant());
        Assert.AreEqual(7, g.S.Worn[(int)Look.Mittens]);
        Assert.IsTrue(g.CanWear(Look.Mittens, 7));
        for (int k = 0; k < Wardrobe.Unlock.Length; k++) Assert.AreEqual(0, Wardrobe.Unlock[k][0]);
    }

    [Test]
    public void OldSavesKeepTheirHeight()
    {
        double old = Math.Pow(500 / Tuning.HeightScale, 1 / 0.28);
        var s = new GameState { Version = 3, Won = true, Water = old, Worn = null, TierSeen = null };
        Assert.IsTrue(s.Sanitise());
        Assert.AreEqual(500, Tuning.Height(s.Water), 0.01);
        Assert.IsTrue(s.EndingSeen, "whoever has won before does not win again");
        Assert.AreEqual(Wardrobe.Unlock.Length, s.Worn.Length);
        Assert.AreEqual(GameState.UpgradeCount, s.TierSeen.Length);
    }

    [Test]
    public void CottageWarmsWithoutBeingCalledAFire()
    {
        Game g = BesideBall(6);
        int cottage = FirstOfTier(g, 8);
        for (int i = 0; i < g.Braziers.Length; i++) g.Braziers[i].Out = 1e6f;
        for (int i = 0; i < g.Props.Length; i++) if (i != cottage) g.Props[i].Respawn = 1e6f;
        g.Props[cottage].X = g.S.BallX; g.Props[cottage].Z = g.S.BallZ + 3 + g.Props[cottage].Size * 0.6f;
        float before = g.S.BallDiameter;
        g.Step(0.1f, 0, 0);
        Assert.IsTrue(g.InWarmth);
        Assert.IsFalse(g.InHeat);
        Assert.Less(g.S.BallDiameter, before);
        g.Props[cottage].Respawn = 1e6f;
        g.Step(0.1f, 0, 0);
        Assert.IsFalse(g.InWarmth);
    }

    [Test]
    public void SaveInUseIsLeftAlone()
    {
        var file = new SaveFile(SavePath);
        GameState back;
        file.Write(new GameState { Seeds = 1 }, DateTime.UtcNow);
        file.Write(new GameState { Seeds = 2 }, DateTime.UtcNow);
        using (File.Open(SavePath, FileMode.Open, FileAccess.Read, FileShare.None)) Assert.Throws<IOException>(() => file.Load(out back));
        Assert.AreEqual(LoadResult.Loaded, file.Load(out back));
        Assert.AreEqual(2, back.Seeds);
    }

    [Test]
    public void SaveValuesAreRepaired()
    {
        var s = new GameState { Water = double.NaN, Cheer = -5, Seeds = -1, BallDiameter = float.NaN, BallX = float.PositiveInfinity, Milestones = 99, HintsSeen = -1, Replants = -3, PropsAbsorbed = -2 };
        s.Upgrades[0] = 5000;
        Assert.IsTrue(s.Sanitise());
        Assert.AreEqual(0, s.Water + s.Cheer + s.Seeds + s.HintsSeen + s.Replants + s.PropsAbsorbed);
        Assert.AreEqual(Tuning.UpgradeMax[0], s.Upgrades[0]);
        Assert.AreEqual(Tuning.BaseStartDiameter, s.BallDiameter);
        Assert.IsFalse(new GameState { Version = 99 }.Sanitise());
        Assert.IsFalse(new GameState { Upgrades = new int[2] }.Sanitise());
    }

    [Test]
    public void OfflineTimeIsNotCreditedTwice()
    {
        var file = new SaveFile(SavePath);
        DateTime start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), back = start.AddHours(1);
        file.Write(WithGnomes(20).S, start);
        GameState s;
        file.Load(out s);
        Assert.AreEqual(3600, SaveFile.SecondsAway(s, back), 0.01);
        Assert.AreEqual(0, SaveFile.SecondsAway(s, start.AddHours(-3)), "clock moved back");
        new Game(s).ApplyOffline(SaveFile.SecondsAway(s, back));
        file.Write(s, back);
        file.Load(out s);
        Assert.AreEqual(0, SaveFile.SecondsAway(s, back), 0.01);
    }

    [Test]
    public void BallThatGrowsBetweenTwoBlockersComesFree()
    {
        Game g = NewGame(s => AtHeight(s, 200));
        for (int i = 0; i < g.Props.Length; i++) g.Props[i].Respawn = 1e6f;
        int a = FirstOfTier(g, 10), b = a + 1;
        g.Props[a].X = 80; g.Props[a].Z = 100; g.Props[b].X = 80 + 20 + 3; g.Props[b].Z = 100;
        g.Props[a].Respawn = g.Props[b].Respawn = 0;
        g.S.BallDiameter = 2.9f; g.S.BallX = 80 + 11.5f; g.S.BallZ = 100;
        g.Step(Dt, 0, 0);
        Assert.AreEqual(100, g.S.BallZ, 0.1f, "fits between them");
        g.S.BallDiameter = 6;
        g.Step(Dt, 0, 0);
        foreach (int i in new[] { a, b })
            Assert.GreaterOrEqual(Math.Sqrt(Math.Pow(g.S.BallX - g.Props[i].X, 2) + Math.Pow(g.S.BallZ - g.Props[i].Z, 2)), 13 * 0.97);
        float z = g.S.BallZ;
        for (int i = 0; i < 100; i++) g.Step(Dt, 0, Math.Sign(z - 100));
        Assert.Greater(Math.Abs(g.S.BallZ - z), 3, "can move again");
    }

    // ---- Player ----

    /// <summary>A game with the ball on the free south avenue and the player just behind it.</summary>
    static Game BesideBall(float diameter = 0.5f, Action<GameState> setup = null)
    {
        return NewGame(s =>
        {
            s.BallDiameter = diameter; s.BallX = 0; s.BallZ = -12;
            s.PlayerX = 0; s.PlayerZ = -12 - diameter * 0.5f - 0.6f;
            if (setup != null) setup(s);
        });
    }

    static float Gap(Game g)
    {
        float x = g.S.PlayerX - g.S.BallX, z = g.S.PlayerZ - g.S.BallZ;
        return (float)Math.Sqrt(x * x + z * z) - g.S.BallDiameter * 0.5f;
    }

    static double FromTree(float x, float z) { return Math.Sqrt(x * x + z * z); }

    [Test]
    public void WalkingLeavesTheBallAlone()
    {
        Game g = BesideBall();
        for (int i = 0; i < 100; i++) g.Drive(Dt, -1, 0, 0, 1, false, false);
        Assert.Less(g.S.PlayerZ, -18);
        Assert.AreEqual(-12, g.S.BallZ, 0.001f);
        Assert.IsFalse(g.CanPush(0, 1));
        g.Drive(Dt, 1, 0, 0, 1, true, false);
        Assert.IsFalse(g.Pushing, "out of reach");
        // Side is to the right of the view.
        float x = g.S.PlayerX;
        for (int i = 0; i < 20; i++) g.Drive(Dt, 0, 1, 0, 1, false, false);
        Assert.Greater(g.S.PlayerX, x + 0.5f);
    }

    [Test]
    public void BallIsPushedAndSteeredButNeverPulled()
    {
        Game g = BesideBall();
        g.S.PlayerZ = -12 + 0.85f;
        Assert.IsTrue(g.CanPush(0, -1));
        Assert.IsFalse(g.CanPush(0, 1), "facing away");
        for (int i = 0; i < 50; i++) g.Drive(Dt, 1, 0, 0, -1, true, false);
        Assert.IsTrue(g.Pushing);
        Assert.Less(g.S.BallZ, -13);
        Assert.AreEqual(Tuning.PushGap, Gap(g), 0.001f);
        Assert.Greater(g.S.PlayerZ, g.S.BallZ, "the player stays behind the ball");

        for (int i = 0; i < 100; i++) g.Drive(Dt, 0, 0, 0, -1, true, false);
        float z = g.S.BallZ;
        for (int i = 0; i < 100; i++) g.Drive(Dt, -1, 0, 0, -1, true, false);
        Assert.AreEqual(z, g.S.BallZ, 0.01f, "walking backwards must not pull it");

        // Facing south, right is west.
        for (int i = 0; i < 25; i++) g.Drive(Dt, 1, 1, 0, -1, true, false);
        Assert.Less(g.HeadingX, -0.3f);
        Assert.Less(g.S.BallX, -0.2f);

        for (int i = 0; i < 25; i++) g.Drive(Dt, 1, 0, 0, -1, true, false);
        z = g.S.BallZ;
        for (int i = 0; i < 200; i++) g.Drive(Dt, 0, 0, 0, -1, false, false);
        Assert.IsFalse(g.Pushing);
        Assert.Less(g.S.BallZ, z - 0.1f, "momentum");
        Assert.AreEqual(0, g.VelocityZ, 0.001f);
    }

    [Test]
    public void NewBallIsMadeByHoldingOnAfterASale()
    {
        Game g = BesideBall(2f, s => s.BallZ = -8);
        g.S.PlayerZ = -9.4f;
        int sold = 0, made = 0;
        g.Deposited += _ => sold++;
        g.Made += () => made++;
        for (int i = 0; i < 300; i++) g.Drive(Dt, 1, 0, 0, 1, true, false);
        Assert.AreEqual(1, sold);
        Assert.IsFalse(g.S.HasBall || g.Pushing);
        Assert.AreEqual(0, made, "the same push must not start the next ball");
        Assert.IsFalse(g.CanMake(0, 1), "not in the basin");

        g.S.PlayerX = 0; g.S.PlayerZ = -15;
        g.Drive(Dt, 0, 0, 0, -1, false, false);
        for (int i = 0; i < 20; i++) g.Drive(Dt, 0, 0, 0, -1, true, false);
        Assert.Greater(g.Making, 0.2f);
        g.Drive(Dt, 0, 0, 0, -1, false, false);
        Assert.AreEqual(0, g.Making, "letting go starts over");
        for (int i = 0; i < 80; i++) g.Drive(Dt, 0, 0, 0, -1, true, false);
        Assert.AreEqual(1, made);
        Assert.IsTrue(g.S.HasBall && g.Pushing, "and is in the player's hands at once");
        Assert.AreEqual(g.StartDiameter, g.S.BallDiameter, 0.02f);
        Assert.Less(g.S.BallZ, -15);
    }

    [Test]
    public void RollingOnSnowMakesTheBallGrow()
    {
        Game g = BesideBall();
        for (int i = 0; i < g.Props.Length; i++) g.Props[i].Respawn = 1e6f;
        for (int i = 0; i < g.Braziers.Length; i++) g.Braziers[i].Out = 1e6f;
        for (int i = 0; i < 1500; i++) g.Drive(Dt, 1, 0.8f, 0, 1, true, false);
        Assert.Greater(g.S.BallDiameter, 0.7f);
        Assert.AreEqual(0, g.S.PropsAbsorbed);
    }

    [Test]
    public void ThingsBesideTheIceWallCanBeReached()
    {
        foreach (float size in new[] { 0.5f, 1.2f, 2.1f })
        {
            Game g = BesideBall(size);
            int i = FirstOfTier(g, 0);
            g.Props[i].X = 0; g.Props[i].Z = -(Tuning.RingOuter[0] - g.Props[i].Size * 0.6f);
            for (int n = 0; n < 1500 && g.Props[i].Present; n++) g.Step(Dt, 0, -1);
            Assert.IsFalse(g.Props[i].Present, "ball " + size);
        }
    }

    [Test]
    public void RollingIntoAFireCostsSnowAndPutsItOutForAWhile()
    {
        Game g = BesideBall(1.5f);
        int fire = 0, doused = 0;
        g.Doused += i => { Assert.AreEqual(fire, i); doused++; };
        for (int i = 0; i < g.Props.Length; i++) g.Props[i].Respawn = 1e6f;
        for (int i = 1; i < g.Braziers.Length; i++) g.Braziers[i].Out = 1e6f;
        g.S.BallX = g.Braziers[fire].X; g.S.BallZ = g.Braziers[fire].Z;
        double before = g.DepositValue;
        for (int i = 0; i < 20; i++) g.Step(Dt, 0, 0);
        Assert.AreEqual(1, doused);
        Assert.AreEqual(before * (1 - Tuning.DouseLoss), g.DepositValue, before * 0.05);
        Assert.IsFalse(g.InHeat, "a cold fire does nothing");
        g.S.BallX = 0; g.S.BallZ = -10;
        for (float t = 0; t < Tuning.DousedSeconds; t += Dt) g.Step(Dt, 0, 0);
        Assert.IsTrue(g.Braziers[fire].Burning);
    }

    [Test]
    public void SmallThingsAreKickedAndComeBackHome()
    {
        Game g = BesideBall();
        int i = FirstOfTier(g, 0);
        for (int k = 0; k < g.Props.Length; k++) if (k != i) g.Props[k].Respawn = 1e6f;
        g.Props[i].HomeX = g.Props[i].X = 0; g.Props[i].HomeZ = g.Props[i].Z = -20;
        g.S.PlayerX = 0; g.S.PlayerZ = -18;
        for (int n = 0; n < 50; n++) g.Drive(Dt, 1, 0, 0, -1, false, false);
        Assert.AreEqual(-20, g.Props[i].Z, "walking kicks nothing");
        g.S.PlayerX = 0; g.S.PlayerZ = -19;
        Assert.IsTrue(g.Kick(0, -1));
        Assert.IsFalse(g.Kick(0, -1), "the leg has to come back first");
        for (int n = 0; n < 50; n++) g.Drive(Dt, 0, 0, 0, -1, false, false);
        Assert.Less(g.Props[i].Z, -21, "kicked ahead");
        g.S.PlayerZ = -10;
        g.S.BallX = g.Props[i].X; g.S.BallZ = g.Props[i].Z;
        g.Step(Dt, 0, 0);
        Assert.IsFalse(g.Props[i].Present);
        PutAway(g);
        for (float t = 0; t < Tuning.RespawnSeconds + 1; t += Dt) g.Step(Dt, 0, 0);
        Assert.IsTrue(g.Props[i].Present);
        Assert.AreEqual(-20, g.Props[i].Z, 1e-4f);
    }

    [Test]
    public void BlockersAreShovedButBuildingsAreNot()
    {
        foreach (int tier in new[] { 3, 7 })
        {
            Game g = BesideBall(1f, s => AtHeight(s, 100));
            int i = FirstOfTier(g, tier);
            for (int k = 0; k < g.Props.Length; k++) if (k != i) g.Props[k].Respawn = 1e6f;
            g.Props[i].X = 0; g.Props[i].Z = -75;
            g.Props[i].Ring = 2;
            g.S.BallX = 0; g.S.BallZ = -65;
            for (int n = 0; n < 300; n++) { g.S.BallDiameter = 1f; g.Step(Dt, 0, -1); }
            if (tier == 3) Assert.Less(g.Props[i].Z, -75.5f);
            else Assert.AreEqual(-75, g.Props[i].Z);
            Assert.IsTrue(g.Props[i].Present);
        }
    }

    /// <summary>Everything flies around; nothing may leave its area or stop being a number.</summary>
    [Test]
    public void ShovedPropsStayInTheirArea()
    {
        Game g = NewGame();
        var random = new System.Random(3);
        for (int i = 0; i < g.Props.Length; i++)
            if (g.Props[i].Size <= Tuning.ShoveMax) { g.Props[i].SpeedX = random.Next(-30, 30); g.Props[i].SpeedZ = random.Next(-30, 30); }
        for (int n = 0; n < 300; n++) g.Step(Dt, 0, 0);
        foreach (Prop p in g.Props)
        {
            double r = FromTree(p.X, p.Z);
            Assert.IsTrue(r <= Tuning.RingOuter[p.Ring] && r >= (p.Ring == 0 ? Tuning.BasinRadius : Tuning.RingOuter[p.Ring - 1]) - 0.01, "tier " + p.Tier + " at " + r);
        }
    }

    [Test]
    public void UpgradesUnlockWithTheTreeAndStayUnlocked()
    {
        Game g = NewGame(s => s.Cheer = 1e300);
        Assert.IsTrue(g.CanBuy(Upgrade.Speed));
        Assert.IsFalse(g.Buy(Upgrade.Zoning));
        g.S.BestHeight = Tuning.UpgradeUnlock[(int)Upgrade.Zoning];
        Assert.IsTrue(g.Buy(Upgrade.Zoning), "the best height counts, not the current one");
        Assert.Greater(g.Cap, Tuning.RingCap[0]);
        foreach (int length in new[] { Tuning.UpgradeBaseCost.Length, Tuning.UpgradeGrowth.Length, Tuning.UpgradeMax.Length, Tuning.UpgradeUnlock.Length })
            Assert.AreEqual(GameState.UpgradeCount, length);
    }

    [Test]
    public void PlayerIsStoppedByBallBasinPropsAndWall()
    {
        Game g = BesideBall(2);
        for (int i = 0; i < 100; i++) g.Drive(Dt, 1, 0, 0, 1, false, false);
        Assert.GreaterOrEqual(Gap(g), Tuning.PlayerRadius - 0.01f);

        g = BesideBall(0.5f, s => s.PlayerZ = -5);
        for (int i = 0; i < 100; i++) g.Drive(Dt, 1, 0, 0, 1, false, false);
        Assert.GreaterOrEqual(FromTree(g.S.PlayerX, g.S.PlayerZ), Tuning.BasinRadius + Tuning.PlayerRadius - 0.01f);

        g = BesideBall();
        for (int i = 0; i < 2000; i++) g.Drive(Dt, 1, 0, 0, -1, false, true);
        Assert.AreEqual(Tuning.RingOuter[0] - Tuning.PlayerRadius, FromTree(g.S.PlayerX, g.S.PlayerZ), 0.05f);

        g = BesideBall(0.5f, s => AtHeight(s, 20));
        int fence = FirstOfTier(g, 4);
        g.S.PlayerX = g.Props[fence].X + 0.1f; g.S.PlayerZ = g.Props[fence].Z;
        g.Drive(Dt, 0, 0, 0, 1, false, false);
        Assert.GreaterOrEqual(Math.Abs(g.S.PlayerX - g.Props[fence].X), g.Props[fence].Size * 0.5f);
    }

    [Test]
    public void ChargingIsFasterStrongerAndLimited()
    {
        Game slow = BesideBall(1), fast = BesideBall(1);
        foreach (Game g in new[] { slow, fast })
        {
            g.S.PlayerZ = -12 + 1.1f;
            for (int i = 0; i < 100; i++) g.Drive(Dt, 1, 0, 0, -1, true, g == fast);
        }
        Assert.IsTrue(fast.Charging);
        Assert.Less(fast.S.BallZ, slow.S.BallZ - 1);
        fast.S.BallDiameter = 0.7f / 0.8f;
        int bucket = FirstOfTier(fast, 2);
        Assert.IsTrue(fast.CanAbsorb(bucket));
        slow.S.BallDiameter = fast.S.BallDiameter;
        Assert.IsFalse(slow.CanAbsorb(bucket));

        Game tired = BesideBall(1);
        int charging = 0;
        for (int i = 0; i < 1000; i++) { tired.Drive(Dt, 1, 1, 0, 1, true, true); if (tired.Charging) charging++; }
        Assert.AreEqual(Tuning.BaseStamina, charging * Dt, 0.1f, "holding the key does not start a second charge");
        for (int i = 0; i < 500; i++) tired.Drive(Dt, 0, 0, 0, 1, false, false);
        Assert.AreEqual(tired.MaxStamina, tired.Stamina, 0.001f);
    }

    /// <summary>Pushes and steers at random and lets go now and then; the player must never be inside anything.</summary>
    [Test]
    public void PushingPlayerIsNeverInsideAnything()
    {
        foreach (float size in new[] { 0.6f, 2f, 6f })
        {
            Game g = BesideBall(size, s => AtHeight(s, 100));
            var random = new System.Random(7);
            float side = 0;
            int stuck = 0;
            for (int i = 0; i < 6000; i++)
            {
                if (i % 60 == 0) side = (float)random.NextDouble() * 2 - 1;
                g.S.BallDiameter = size;
                // A sold ball is replaced by a new one further away.
                if (!g.S.HasBall) { g.S.HasBall = true; g.S.BallX = 0; g.S.BallZ = -12; g.S.PlayerX = 0; g.S.PlayerZ = -12 - size * 0.5f - 0.6f; }
                float d = Gap(g) + size * 0.5f, lx = (g.S.BallX - g.S.PlayerX) / d, lz = (g.S.BallZ - g.S.PlayerZ) / d;
                g.Drive(Dt, 1, side, lx, lz, i % 200 < 180, false);
                bool inside = FromTree(g.S.PlayerX, g.S.PlayerZ) > Tuning.RingOuter[g.OpenRing] + 0.01f || FromTree(g.S.PlayerX, g.S.PlayerZ) < Tuning.BasinRadius || Gap(g) < 0;
                foreach (Prop p in g.Props)
                    if (p.Present && p.Size > Tuning.ShoulderPast && Math.Pow(p.X - g.S.PlayerX, 2) + Math.Pow(p.Z - g.S.PlayerZ, 2) < p.Size * p.Size * 0.24f) inside = true;
                stuck = inside ? stuck + 1 : 0;
                Assert.Less(stuck, 5, "ball " + size + " step " + i);
            }
        }
    }

    [Test]
    public void PropsDoNotReturnOnTopOfThePlayer()
    {
        Game g = BesideBall(0.5f, s => AtHeight(s, 100));
        int cottage = FirstOfTier(g, 8);
        g.Props[cottage].Respawn = 0.05f;
        g.S.PlayerX = g.Props[cottage].X; g.S.PlayerZ = g.Props[cottage].Z;
        for (int i = 0; i < 20; i++) g.Drive(Dt, 0, 0, 0, 1, false, false);
        Assert.IsFalse(g.Props[cottage].Present);
        g.S.PlayerX = 0; g.S.PlayerZ = -8;
        for (int i = 0; i < 20; i++) g.Drive(Dt, 0, 0, 0, 1, false, false);
        Assert.IsTrue(g.Props[cottage].Present);
    }

    [Test]
    public void ShuttleBringsThePlayerToo()
    {
        Game g = BesideBall();
        g.S.PlayerZ = -25;
        g.Shuttle();
        Assert.IsTrue(g.CanPush(0, 1));
        Assert.IsFalse(g.Pushing);
    }

    [Test]
    public void SaveFromBeforeStaminaStillLoads()
    {
        var old = new GameState { Version = 1, Water = 5000, BallX = 0, BallZ = -20, BallDiameter = 1.5f, Upgrades = new[] { 3, 2, 1, 4, 0, 1, 2 } };
        Assert.IsTrue(old.Sanitise());
        Assert.AreEqual(4, old.Upgrades[3]);
        Assert.AreEqual(0, old.Upgrades[(int)Upgrade.Stamina]);
        Assert.AreEqual(GameState.CurrentVersion, old.Version);
        Assert.IsTrue(old.HasBall, "there was always a ball before");
        Assert.IsTrue(new Game(old).CanPush(0, 1));
    }
}
