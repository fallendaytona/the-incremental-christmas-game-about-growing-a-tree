using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using ChristmasTree.Core;

/// <summary>Long random play and damaged saves: things that must hold whatever the player does.</summary>
public class PlayTests
{
    const float Dt = 0.02f;

    static double Cube(double v) { return v * v * v; }
    static double FromTree(float x, float z) { return Math.Sqrt((double)x * x + (double)z * z); }

    /// <summary>A game with the first areas open, the ball on the south avenue and the player behind it.</summary>
    static Game Village(int openRing, float diameter = 0.5f, Action<GameState> setup = null)
    {
        var s = new GameState { HasBall = true, BallDiameter = diameter, BallX = 0, BallZ = -9 - diameter * 0.5f };
        s.PlayerX = 0; s.PlayerZ = s.BallZ - diameter * 0.5f - 0.6f;
        s.Milestones = openRing == 0 ? 0 : Array.IndexOf(Tuning.MilestoneOpensRing, openRing) + 1;
        if (s.Milestones > 0) s.BestHeight = Tuning.MilestoneHeights[s.Milestones - 1];
        s.Water = Tuning.WaterFor(s.BestHeight) * 1.0001;
        if (setup != null) setup(s);
        return new Game(s);
    }

    /// <summary>Somebody with no plan: rolls, steers, strolls, rolls new balls, and now and then heads for the tree.</summary>
    class Wanderer
    {
        public readonly Game G;
        readonly System.Random random;
        float forward, side, lookX, lookZ = 1;
        bool push, fast;
        int mode, left;

        public Wanderer(Game g, int seed) { G = g; random = new System.Random(seed); }

        public void Tick()
        {
            GameState s = G.S;
            if (left-- <= 0)
            {
                left = random.Next(5, 200);
                mode = random.Next(4);
                forward = random.Next(6) == 0 ? -1 : (float)random.NextDouble() * 0.5f + 0.5f;
                side = random.Next(3) == 0 ? 0 : (float)random.NextDouble() * 2 - 1;
                push = random.Next(5) > 0; fast = random.Next(3) == 0;
                double a = random.NextDouble() * Math.PI * 2;
                lookX = (float)Math.Cos(a); lookZ = (float)Math.Sin(a);
            }
            float x = lookX, z = lookZ;
            if (s.HasBall && mode > 0) { x = s.BallX - s.PlayerX; z = s.BallZ - s.PlayerZ; }
            float d = (float)FromTree(x, z);
            if (d < 1e-3f) { x = 0; z = 1; d = 1; }
            float turn = side;
            if (G.Pushing && mode == 3)
            {
                // Steer home. Right of the heading is (z, -x).
                float right = -s.BallX * G.HeadingZ + s.BallZ * G.HeadingX;
                turn = Math.Max(-1, Math.Min(1, right));
            }
            G.Drive(Dt, forward, turn, x / d, z / d, push || mode == 3, fast);
        }

        /// <summary>Buys, chooses, calls the shuttle and replants at random. Returns true after replanting.</summary>
        public bool Office()
        {
            if (random.Next(150) == 0) G.Buy((Upgrade)random.Next(GameState.UpgradeCount));
            if (random.Next(300) == 0) G.ChooseOrnament(random.Next(3));
            if (random.Next(2500) == 0) G.Shuttle();
            if (random.Next(60) == 0) G.Jump();
            if (random.Next(40) == 0) G.Kick(lookX, lookZ);
            if (random.Next(200) == 0) G.Crouching = !G.Crouching;
            return random.Next(5000) == 0 && G.Replant();
        }
    }

    /// <summary>Names the first thing that is where or what it must not be.</summary>
    static string Wrong(Game g)
    {
        GameState s = g.S;
        foreach (double v in new[] { s.BallX, s.BallZ, s.BallDiameter, s.PlayerX, s.PlayerZ, g.VelocityX, g.VelocityZ, g.HeadingX, g.HeadingZ, s.Cheer, s.Water, g.Stamina })
            if (double.IsNaN(v) || double.IsInfinity(v)) return "not a number";
        if (s.Cheer < 0) return "debt of " + s.Cheer;
        if (g.Stamina < 0 || g.Stamina > g.MaxStamina + 1e-4f) return "stamina " + g.Stamina;
        double wall = Tuning.RingOuter[g.OpenRing], player = FromTree(s.PlayerX, s.PlayerZ), ball = FromTree(s.BallX, s.BallZ), radius = s.BallDiameter * 0.5;
        if (player > wall - Tuning.PlayerRadius + 0.02) return "player in the ice wall at " + player;
        if (player < Tuning.BasinRadius + Tuning.PlayerRadius - 0.02) return "player in the basin at " + player;
        if (!s.HasBall) return null;
        // The snow of one step may stick out a little until the next.
        if (ball + radius > wall + 0.03 && radius * 2 < wall - Tuning.BasinRadius) return "ball " + s.BallDiameter + " in the ice wall at " + ball;
        if (ball - radius < Tuning.BasinRadius - Tuning.RimBite - 0.03) return "ball " + s.BallDiameter + " in the basin at " + ball;
        return null;
    }

    static string WrongProp(Game g)
    {
        foreach (Prop p in g.Props)
        {
            if (!p.Present) continue;
            double r = FromTree(p.X, p.Z), inner = p.Ring == 0 ? Tuning.BasinRadius : Tuning.RingOuter[p.Ring - 1];
            if (!(r + p.Size * 0.5 <= Tuning.RingOuter[p.Ring] + 0.01 && r - p.Size * 0.5 >= inner - 0.01)) return "tier " + p.Tier + " left ring " + p.Ring + ": " + r;
            if (p.Size > Tuning.ShoveMax && (p.X != p.HomeX || p.Z != p.HomeZ)) return "building of tier " + p.Tier + " moved";
        }
        return null;
    }

    // ---- Random play ----

    // All worlds at once, for the same reason as in PacingTests.
    readonly Dictionary<int, Task> worlds = new Dictionary<int, Task>();

    [OneTimeSetUp]
    public void PlayAll() { for (int i = 0; i < 10; i++) { int seed = i; worlds[i] = Task.Run(() => PlayAtRandom(seed / 2, seed % 2 == 1)); } }

    [Test]
    public void NothingARandomPlayerDoesBreaksTheWorld([Range(0, 4)] int ring, [Values] bool equipped) { worlds[ring * 2 + (equipped ? 1 : 0)].GetAwaiter().GetResult(); }

    static void PlayAtRandom(int ring, bool equipped)
    {
        int seed = ring * 2 + (equipped ? 1 : 0), step = 0;
        bool swapped = false;
        var luck = new System.Random(seed);
        Game g = Village(ring, equipped ? Tuning.RingCap[ring] * 0.6f : 0.5f, s =>
        {
            s.Cheer = equipped ? 1e9 : 100;
            s.BestDeposit = 50;
            if (!equipped) return;
            for (int i = 0; i < GameState.UpgradeCount; i++) s.Upgrades[i] = luck.Next(Tuning.UpgradeMax[i] + 1);
            for (int i = 0; i < GameState.OrnamentCount; i++) s.Ornaments[i] = luck.Next(3);
        });
        double grown = 0;
        g.Made += () => Assert.IsTrue(g.S.HasBall, "made without a ball, step " + step);
        g.Deposited += v => Assert.IsFalse(g.S.HasBall, "sold and still there, step " + step);
        g.Parked += b => swapped = true;
        g.Taken += b => swapped = true;
        g.Absorbed += i => grown += Cube(g.Props[i].Size);
        double merged = 0;
        g.Merged += b => merged += Math.Max(0, Cube(b.Diameter) - Cube(g.StartDiameter));
        g.PropReturned += i => Assert.IsTrue(g.Props[i].X == g.Props[i].HomeX && g.Props[i].Z == g.Props[i].HomeZ, "came back somewhere else");
        var player = new Wanderer(g, seed);
        for (; step < 12000; step++)
        {
            GameState s = g.S;
            bool had = s.HasBall;
            float d = s.BallDiameter, x = s.BallX, z = s.BallZ;
            double water = s.Water;
            grown = merged = 0;
            swapped = false;
            player.Tick();
            string at = "step " + step + ": ";
            Assert.GreaterOrEqual(s.Water, water, at + "the tree shrank");
            Assert.LessOrEqual((s.HasBall ? 1 : 0) + s.Resting.Count, Tuning.MaxBalls, at + "too many balls");
            foreach (SnowBall b in s.Resting) Assert.IsTrue(b.Diameter > 0 && !float.IsNaN(b.X + b.Z + b.Diameter), at + "a resting ball went wrong");
            if (had && s.HasBall && !swapped)
            {
                double cap = g.Cap;
                Assert.LessOrEqual(s.BallDiameter, Math.Max(d, cap) + 1e-3, at + "grew past the cap");
                // Snow comes from the ground that was covered, props and smaller balls, never from nowhere.
                double most = g.RollGain * s.BallDiameter * s.BallDiameter * FromTree(s.BallX - x, s.BallZ - z) + g.Density * grown + merged;
                Assert.LessOrEqual(Cube(s.BallDiameter) - Cube(d), most + 1e-5 * Math.Max(1, Cube(d)), at + "snow from nowhere");
            }
            Assert.IsNull(Wrong(g), at);
            if (step % 50 == 0) Assert.IsNull(WrongProp(g), at);
            player.Office();
            Assert.IsNull(Wrong(g), at + "after the paperwork");
        }
    }

    // ---- Damaged saves ----

    [Test]
    public void MangledSavesNeverBreakTheGame()
    {
        var random = new System.Random(5);
        string folder = Path.Combine(Path.GetTempPath(), "christmastree-mangled-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            GameState full = Village(2, 6, s => { s.Cheer = 1e6; s.Upgrades[0] = 5; s.Pending.Add(new OrnamentChoice { A = 1, B = 2, C = 3 }); }).S;
            string good = UnityEngine.JsonUtility.ToJson(full);
            string[] odd = { "-1", "1e400", "null", "NaN", "\"\"", "[]", "{}", "99999999999", "-0.0001" };
            for (int k = 0; k < 300; k++)
            {
                string file = Path.Combine(folder, k + ".json");
                string bad = good;
                for (int n = random.Next(1, 4); n > 0; n--)
                {
                    int at = random.Next(bad.Length);
                    if (k % 3 == 0) bad = bad.Substring(0, at) + (char)random.Next(32, 126) + bad.Substring(Math.Min(bad.Length, at + 1));
                    else if (k % 3 == 1) bad = bad.Substring(0, Math.Max(1, at));
                    else
                    {
                        // One value becomes something a program would not have written.
                        int from = bad.IndexOf(':', at) + 1;
                        if (from == 0) continue;
                        int to = bad.IndexOfAny(new[] { ',', '}' }, from);
                        bad = bad.Substring(0, from) + odd[random.Next(odd.Length)] + bad.Substring(to);
                    }
                }
                File.WriteAllText(file, bad);
                GameState loaded;
                new SaveFile(file).Load(out loaded);
                if (loaded == null) continue;
                var g = new Game(loaded);
                g.ApplyOffline(SaveFile.SecondsAway(loaded, DateTime.UtcNow));
                var player = new Wanderer(g, k);
                for (int i = 0; i < 60; i++) { player.Tick(); player.Office(); }
                Assert.IsNull(Wrong(g), "save " + bad);
            }
        }
        finally { Directory.Delete(folder, true); }
    }
}
