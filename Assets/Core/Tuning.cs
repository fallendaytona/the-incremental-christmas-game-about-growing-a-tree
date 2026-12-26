using System;

namespace Snowstar.Core
{
    public enum Upgrade { Speed, Density, Cold, Yield, Magnet, StartSize, Gnomes, Stamina }

    public enum Ornament { Bauble, Tinsel, CandyCane, Bell, Icicle, Gingerbread, PaperFlake, Candle }

    /// <summary>Every balance number in the game. Change one, then rerun the pacing tests.</summary>
    public static class Tuning
    {
        // Ball
        public const float AbsorbRatio = 0.7f;
        public const float BaseStartDiameter = 0.5f;
        public const float BaseSpeed = 5f;
        public const float Acceleration = 4f;
        public const float BaseDensity = 0.3f;
        public const float RollGain = 0.002f;
        public const float MeltPerSecond = 0.015f;
        public const float HeatMeltFactor = 4f;
        public const float ShuttleKeeps = 0.7f;

        // Player
        public const float PlayerRadius = 0.35f;
        public const float WalkSpeed = 4.5f;
        public const float SprintFactor = 1.7f;
        public const float WalkAcceleration = 10f;
        /// <summary>Furthest gap between the player and the snow at which they can take hold.</summary>
        public const float Reach = 1.4f;
        /// <summary>Gap between the player's centre and the snow while pushing.</summary>
        public const float PushGap = 0.45f;
        /// <summary>Gap the ball keeps to a closed ice wall, so the player fits behind it.</summary>
        public const float WallGap = 0.9f;
        /// <summary>Props up to this size do not stop a walking player.</summary>
        public const float StepOver = 1f;

        // Charging
        public const float ChargeSpeed = 1.5f;
        public const float ChargeAbsorbRatio = 0.85f;
        public const float BaseStamina = 4f;
        public const float StaminaRefill = 0.6f;

        // Tree and basin
        public const double CheerPerCubicMetre = 10;
        public const float TrunkRadius = 2.2f;
        public const float BasinRadius = 3.5f;
        public const double HeightScale = 1.15;
        public const double HeightPower = 0.28;
        public const double StarHeight = 1000;

        // Props
        public const float RespawnSeconds = 45f;
        public static readonly string[] TierNames =
            { "Pebble", "Mitten", "Bucket", "Sled", "Fence", "Snowman", "Cart", "Shed", "Cottage", "Church", "Pine hill" };
        public static readonly float[] TierSize = { 0.3f, 0.45f, 0.7f, 1.1f, 1.6f, 2.4f, 3.6f, 5.5f, 8.5f, 13f, 20f };
        public const int CottageTier = 8;

        // Rings, from the tree outwards
        public static readonly float[] RingOuter = { 30f, 62f, 115f, 190f, 300f };
        public static readonly float[] RingCap = { 2.2f, 5f, 12f, 24f, 40f };
        public const float RingInnerStart = 8f;

        // Milestones
        public static readonly double[] MilestoneHeights = { 4, 9, 18, 32, 55, 90, 150, 250, 400, 600, 800 };
        /// <summary>Ring opened by each milestone, 0 when it opens none.</summary>
        public static readonly int[] MilestoneOpensRing = { 0, 1, 0, 2, 0, 3, 0, 4, 0, 0, 0 };

        // Upgrades
        public static readonly double[] UpgradeBaseCost = { 10, 12, 15, 20, 30, 40, 80, 18 };
        public static readonly double[] UpgradeGrowth = { 3.0, 2.6, 2.6, 2.3, 3.5, 3.5, 2.8, 3.2 };
        public static readonly int[] UpgradeMax = { 15, 20, 15, 40, 10, 12, 20, 10 };

        // Gnomes, offline, replanting
        public const double GnomeShare = 0.0004;
        public const double OfflineEfficiency = 0.25;
        public const double OfflineCapSeconds = 2 * 3600;
        public const double ReplantHeight = 45;
        public const double SeedPower = 1.0;
        public const double SeedBonus = 0.4;

        public static double Cost(Upgrade u, int level)
        {
            return Math.Ceiling(UpgradeBaseCost[(int)u] * Math.Pow(UpgradeGrowth[(int)u], level));
        }

        public static double Height(double water)
        {
            return HeightScale * Math.Pow(Math.Max(0, water), HeightPower);
        }

        public static double WaterFor(double height)
        {
            return Math.Pow(height / HeightScale, 1 / HeightPower);
        }

        public static int SeedsFor(double height)
        {
            return height < ReplantHeight ? 0 : (int)Math.Floor(Math.Pow(height / ReplantHeight, SeedPower) * 2);
        }
    }
}
