using System;
using System.Collections.Generic;

namespace ChristmasTree.Core
{
    [Serializable]
    public class OrnamentChoice
    {
        public int A, B, C;
        public int this[int i] { get { return i == 0 ? A : i == 1 ? B : C; } }
    }

    /// <summary>A snowball that was left lying while another was rolled.</summary>
    [Serializable]
    public class SnowBall { public float X, Z, Diameter; }

    /// <summary>Everything that is saved.</summary>
    [Serializable]
    public class GameState
    {
        public const int CurrentVersion = 5;
        public static readonly int UpgradeCount = Enum.GetValues(typeof(Upgrade)).Length;
        public static readonly int OrnamentCount = Enum.GetValues(typeof(Ornament)).Length;
        public static readonly int AchievementCount = Enum.GetValues(typeof(Achievement)).Length;

        public int Version = CurrentVersion;
        public long SavedAtUtcTicks;

        // This run
        public double Water, Cheer, BestDeposit;
        public int[] Upgrades = new int[UpgradeCount];
        public int[] Ornaments = new int[OrnamentCount];
        public int Milestones;
        /// <summary>What is worn, by Look, and the highest tier of each upgrade that has had its showing.</summary>
        public int[] Worn = new int[Wardrobe.Unlock.Length];
        public int[] TierSeen = new int[UpgradeCount];
        public List<OrnamentChoice> Pending = new List<OrnamentChoice>();
        /// <summary>False after a delivery, until the player rolls a new ball.</summary>
        public bool HasBall;
        public float BallDiameter = Tuning.BaseStartDiameter, BallX, BallZ = -6f;
        /// <summary>The other balls. The fields above are the one last touched.</summary>
        public List<SnowBall> Resting = new List<SnowBall>();
        public float PlayerX, PlayerZ = -7.4f;

        // Kept when replanting
        public int Seeds;
        public bool Won;
        /// <summary>The party after winning has been seen to its end or skipped.</summary>
        public bool EndingSeen;
        public int HintsSeen;
        /// <summary>The gnomes have been introduced.</summary>
        public bool GnomesMet;
        public bool[] Achievements = new bool[AchievementCount];

        // Statistics
        public double PlaySeconds, TotalCheer, BestHeight, WonAtSeconds;
        public int Replants, PropsAbsorbed;
        public float BiggestBall;

        /// <summary>Repairs values a damaged or edited file could hold. Returns false when the save is unusable.</summary>
        public bool Sanitise()
        {
            if (Version < 1 || Version > CurrentVersion) return false;
            if (Upgrades == null || Upgrades.Length < 7 || Upgrades.Length > UpgradeCount) return false;
            // Older saves know fewer upgrades.
            Array.Resize(ref Upgrades, UpgradeCount);
            if (Ornaments == null || Ornaments.Length != OrnamentCount) return false;
            if (Version == 1) { PlayerX = BallX; PlayerZ = BallZ; }
            // There was always a ball before version 3.
            if (Version < 3) { HasBall = true; GnomesMet = Upgrades[(int)Upgrade.Gnomes] > 0 || Replants > 0; }
            // The curve became flatter; the tree stays as tall as it was.
            if (Version < 4) Water = Tuning.WaterFor(Tuning.HeightScale * Math.Pow(Finite(Water), 0.28));
            if (Version < 5) EndingSeen = Won;
            Version = CurrentVersion;
            if (Worn == null || Worn.Length != Wardrobe.Unlock.Length) Worn = new int[Wardrobe.Unlock.Length];
            for (int i = 0; i < Worn.Length; i++) Worn[i] = Clamp(Worn[i], 0, Wardrobe.Unlock[i].Length - 1);
            // Resized for the same reason: an added upgrade must not bring every seen showing back.
            Array.Resize(ref TierSeen, UpgradeCount);
            // Resized, not replaced: saves made before an achievement was added keep theirs.
            Array.Resize(ref Achievements, AchievementCount);
            if (Pending == null) Pending = new List<OrnamentChoice>();
            Pending.RemoveAll(c => c == null || !Valid(c.A) || !Valid(c.B) || !Valid(c.C));
            for (int i = 0; i < UpgradeCount; i++) Upgrades[i] = Clamp(Upgrades[i], 0, Tuning.UpgradeMax[i]);
            for (int i = 0; i < OrnamentCount; i++) Ornaments[i] = Clamp(Ornaments[i], 0, Tuning.MilestoneHeights.Length);
            Milestones = Clamp(Milestones, 0, Tuning.MilestoneHeights.Length);
            Seeds = Math.Max(0, Seeds);
            HintsSeen = Clamp(HintsSeen, 0, 9);
            Replants = Math.Max(0, Replants);
            PropsAbsorbed = Math.Max(0, PropsAbsorbed);
            Water = Finite(Water); Cheer = Finite(Cheer); BestDeposit = Finite(BestDeposit);
            PlaySeconds = Finite(PlaySeconds); TotalCheer = Finite(TotalCheer);
            BestHeight = Finite(BestHeight); WonAtSeconds = Finite(WonAtSeconds);
            float max = Tuning.RingCap[Tuning.RingCap.Length - 1];
            // The comparison is false for NaN, so NaN resets too.
            if (!(BallDiameter >= Tuning.BaseStartDiameter && BallDiameter <= max * 1.5f)) BallDiameter = Tuning.BaseStartDiameter;
            if (!(Math.Abs(BallX) < 1000f && Math.Abs(BallZ) < 1000f)) { BallX = 0f; BallZ = -6f; }
            if (!(Math.Abs(PlayerX) < 1000f && Math.Abs(PlayerZ) < 1000f)) { PlayerX = BallX; PlayerZ = BallZ; }
            if (Resting == null) Resting = new List<SnowBall>();
            Resting.RemoveAll(b => b == null || !(b.Diameter >= Tuning.BaseStartDiameter && b.Diameter <= max * 1.5f) || !(Math.Abs(b.X) < 1000f && Math.Abs(b.Z) < 1000f));
            if (Resting.Count > Tuning.MaxBalls - 1) Resting.RemoveRange(Tuning.MaxBalls - 1, Resting.Count - (Tuning.MaxBalls - 1));
            return true;
        }

        static bool Valid(int ornament) { return ornament >= 0 && ornament < OrnamentCount; }
        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
        static double Finite(double v) { return double.IsNaN(v) || double.IsInfinity(v) || v < 0 ? 0 : v; }
    }
}
