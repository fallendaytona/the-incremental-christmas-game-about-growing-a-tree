using System;

namespace ChristmasTree.Core
{
    public enum Upgrade { Speed, Density, Cold, Yield, Magnet, StartSize, Gnomes, Stamina, Rolling, FireSafety, Steering, ShuttleCard, PettyCash, JustInTime, Zoning, GnomeManagement, Fertiliser }

    public enum Ornament { Bauble, Tinsel, CandyCane, Bell, Icicle, Gingerbread, PaperFlake, Candle }

    /// <summary>Saves keep them by position: only ever add at the end.</summary>
    public enum Achievement { FirstSale, Billion, Absorb100, Absorb5000, BigBall, HugeBall, Merge, FullHouse, Douse, Gnomes, Maxed, Replant, Replant5, Star }

    /// <summary>Every balance number in the game. Change one, then rerun the pacing tests.</summary>
    public static class Tuning
    {
        // Ball
        public const float AbsorbRatio = 0.7f;
        public const float BaseStartDiameter = 0.5f;
        public const float BaseSpeed = 5f;
        public const float Acceleration = 4f;
        public const float BaseDensity = 0.3f;
        /// <summary>Snow picked up per metre rolled, per square metre of ball size. Rolling is the main source, props are the boost.</summary>
        public const float RollGain = 0.011f;
        public const float MeltPerSecond = 0.015f;
        /// <summary>Extra melting beside a cottage, at the edge of a fire's warmth, and right at the flames.</summary>
        public const float CottageHeat = 3f, FireEdgeHeat = 3f, FireCoreHeat = 16f;
        /// <summary>Share of the collected snow lost by rolling into a fire. That puts the fire out for a while.</summary>
        public const float DouseLoss = 0.3f;
        public const float DousedSeconds = 40f;
        /// <summary>Size of the fire bowl that the ball can hit, per unit of heat radius.</summary>
        public const float FireBowl = 0.3f;
        /// <summary>How far the iron stand or cart under a fire reaches, as a share of the fire's radius. Nobody walks through it.</summary>
        public const float FireBody = 0.264f;
        /// <summary>How big a heater stands, as a share of its radius: a ball smaller than this cannot knock its bowl off.</summary>
        public const float FireSize = 0.55f;
        /// <summary>The room a cart needs on its way, as a share of its radius: its bar and bumper reach past the bowl.</summary>
        public const float FireSpace = 0.36f;
        public const float ShuttleKeeps = 0.7f;

        // Making and steering
        /// <summary>Seconds of holding on to roll a new ball out of the snow.</summary>
        public const float MakeSeconds = 1.1f;
        /// <summary>Snowballs that can lie around at once, and how far from all of them the player has to be to start another.</summary>
        public const int MaxBalls = 5;
        public const float NewBallGap = 3f;
        /// <summary>Degrees per second a small ball can be steered. Bigger balls turn more slowly.</summary>
        public const float TurnRate = 75f;

        // Shoving
        /// <summary>Props above this size stand firm; the others can be kicked and shoved around.</summary>
        public const float ShoveMax = 4f;
        public const float SlideFriction = 2.2f;
        public const float ShoveBounce = 0.45f;
        /// <summary>Metres per second a kick gives to something weightless, how far the boot reaches, and seconds between kicks.</summary>
        public const float KickSpeed = 13f, KickReach = 1.3f, KickSeconds = 0.4f;

        // Player
        public const float PlayerRadius = 0.35f;
        public const float WalkSpeed = 4.5f;
        public const float SprintFactor = 1.7f;
        public const float WalkAcceleration = 10f;
        /// <summary>Furthest gap between the player and the snow at which they can take hold.</summary>
        public const float Reach = 1.4f;
        /// <summary>Gap between the player's centre and the snow while pushing.</summary>
        public const float PushGap = 0.45f;
        /// <summary>Props up to this size do not stop a walking player, and up to this one not somebody who pushes a ball.</summary>
        public const float StepOver = 0.45f, ShoulderPast = 1f;
        /// <summary>Upwards speed of a jump and the pull back down. Together they clear things of about 1.2 metres.</summary>
        public const float JumpSpeed = 5f, Gravity = 12f;
        public const float CrouchFactor = 0.5f;
        /// <summary>How much faster the legs carry while they are in the air.</summary>
        public const float JumpPace = 1.15f;
        /// <summary>A slide: it needs this much more than walking speed, pushes off a little, loses speed at this rate and takes a breather.</summary>
        public const float SlideFrom = 1.2f, SlideBoost = 1.25f, SlideDrag = 1f, SlideAgain = 1.2f;
        /// <summary>The boots have to be this share of a thing's size off the ground to pass over it.</summary>
        public const float JumpClears = 0.8f;

        // Charging
        public const float ChargeSpeed = 1.5f;
        public const float ChargeAbsorbRatio = 0.85f;
        public const float BaseStamina = 4f;
        public const float StaminaRefill = 0.6f;

        // Tree and basin
        public const double CheerPerCubicMetre = 9.8;
        public const float TrunkRadius = 2.2f;
        public const float BasinRadius = 3.5f;
        /// <summary>How far a ball reaches over the rim, where it is sold. One without any value stays there.</summary>
        public const float RimBite = 0.15f;
        public const double HeightScale = 1.15;
        public const double HeightPower = 0.275;
        public const double StarHeight = 1000;

        // Props
        public const float RespawnSeconds = 45f;
        public static readonly string[] TierNames =
            { "Pebble", "Mitten", "Bucket", "Sled", "Fence", "Snowman", "Cart", "Shed", "Cottage", "Church", "Pine hill",
                "Pine cone", "Bauble", "Coffee mug", "Candy cane", "Gift", "Lantern", "Traffic cone", "Nutcracker", "Office chair", "Filing cabinet" };
        public static readonly float[] TierSize = { 0.3f, 0.45f, 0.7f, 1.1f, 1.6f, 2.4f, 3.6f, 5.5f, 8.5f, 13f, 20f,
            0.25f, 0.32f, 0.36f, 0.42f, 0.6f, 0.65f, 0.75f, 0.95f, 1.2f, 1.45f };
        public const int CottageTier = 8;

        // Rings, from the tree outwards
        public static readonly float[] RingOuter = { 30f, 62f, 115f, 190f, 300f };
        public static readonly float[] RingCap = { 2.2f, 5f, 12f, 24f, 40f };
        public const float RingInnerStart = 8f;

        // Milestones
        public static readonly double[] MilestoneHeights = { 4, 7, 18, 32, 55, 90, 150, 250, 400, 600, 800 };
        /// <summary>Ring opened by each milestone, 0 when it opens none.</summary>
        public static readonly int[] MilestoneOpensRing = { 0, 1, 0, 2, 0, 3, 0, 4, 0, 0, 0 };

        // Upgrades
        public static readonly double[] UpgradeBaseCost = { 10, 12, 15, 20, 30, 40, 80, 18, 14, 60, 400, 900, 3e3, 2e4, 2e5, 1e6, 100 };
        public static readonly double[] UpgradeGrowth = { 3.0, 2.6, 2.6, 2.3, 3.5, 3.5, 2.8, 3.2, 2.7, 2.6, 4, 5, 2.9, 4, 8, 3, 12 };
        public static readonly int[] UpgradeMax = { 15, 20, 15, 40, 10, 12, 20, 10, 15, 10, 5, 6, 15, 8, 5, 15, 4 };
        /// <summary>Tallest tree so far that puts the upgrade on the order sheet. It stays there after replanting.</summary>
        public static readonly double[] UpgradeUnlock = { 0, 0, 0, 0, 0, 0, 0, 0, 2, 4, 7, 7, 18, 32, 55, 90, 2 };
        /// <summary>Share of the best deposit paid for a prop as big as the ball, per level.</summary>
        public const double PettyCashShare = 0.004;

        // Gnomes, offline, replanting
        public const double GnomeShare = 0.0004;
        public const double OfflineEfficiency = 0.25;
        public const double OfflineCapSeconds = 2 * 3600;
        public const double ReplantHeight = 45;
        public const double SeedPower = 1.0;
        public const double SeedBonus = 0.25;

        /// <summary>Equipment gets a new look every so many levels.</summary>
        public const int LevelsPerTier = 5;
        public static int Tier(int level) { return level / LevelsPerTier; }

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
