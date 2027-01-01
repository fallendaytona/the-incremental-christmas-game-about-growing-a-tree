using System;
using System.Collections.Generic;
using System.Linq;

namespace ChristmasTree.Core
{
    /// <summary>All game rules. The display layer feeds input to Step and listens to the events.</summary>
    public class Game
    {
        public readonly GameState S;
        public readonly Prop[] Props;
        public readonly Brazier[] Braziers;

        public float VelocityX, VelocityZ, WalkX, WalkZ;
        public bool InHeat { get; private set; }
        /// <summary>An occupied cottage warms the ball a little.</summary>
        public bool InWarmth { get; private set; }
        /// <summary>How much of a new ball is rolled, 0 to 1.</summary>
        public float Making { get; private set; }
        /// <summary>Unit direction in which the ball is being pushed. The player stands on the other side.</summary>
        public float HeadingX { get; private set; }
        public float HeadingZ { get; private set; }
        /// <summary>How high the player's boots are off the ground, and how fast they rise.</summary>
        public float Lift { get; private set; }
        public float LiftSpeed { get; private set; }
        public bool Crouching;
        /// <summary>A run that was turned into a slide by ducking. It loses speed on its own and ignores the way keys.</summary>
        public bool Sliding { get; private set; }
        /// <summary>
        /// Things without rules of their own that the player bumps into: gnomes and upright signs. The display fills it anew each frame.
        /// They stop nobody but the player, and never a ball.
        /// </summary>
        public readonly List<Bumper> Bumpers = new List<Bumper>();
        /// <summary>For the development menu.</summary>
        public bool NoMelt;
        /// <summary>The player has hold of the ball.</summary>
        public bool Pushing { get; private set; }
        /// <summary>Pushing at full tilt: faster, and able to absorb bigger props.</summary>
        public bool Charging { get; private set; }
        public float Stamina { get; private set; }

        public event Action<int> Absorbed, Blocked, PropReturned, MilestoneReached;
        /// <summary>A fire was put out by rolling into it.</summary>
        public event Action<int> Doused;
        /// <summary>The ball in play rolled over this resting one and took its snow.</summary>
        public event Action<SnowBall> Merged;
        /// <summary>A prop was hit or kicked: its index and the speed it got in metres per second.</summary>
        public event Action<int, float> Shoved;
        public event Action<double> Deposited;
        public event Action Won, Made, Jumped;
        /// <summary>The ball in play was left lying and is one of the resting ones now, or one of those was taken into play.</summary>
        public event Action<SnowBall> Parked, Taken;
        /// <summary>Back on the ground, with this speed.</summary>
        public event Action<float> Landed;
        /// <summary>The player kicked in this direction. What it hit is told by Shoved; the ball and everything decorative listen here.</summary>
        public event Action<float, float> Kicked;
        /// <summary>The player ran into the bumper of this owner.</summary>
        public event Action<int> Bumped;
        /// <summary>Earned for the first time in this career.</summary>
        public event Action<Achievement> Achieved;

        bool spent, gripUsed, ducked, gripHeld;
        /// <summary>The ball that was left to roll a new one, until the new one is finished.</summary>
        SnowBall leftFor;
        float freeX, freeZ, kickIn, slideIn;

        public Game(GameState state)
        {
            S = state;
            Layout.Build(out Props, out Braziers);
            KeepInside();
            Stamina = MaxStamina;
            HeadingZ = 1f;
            MoveFires(0f);
            freeX = S.BallX; freeZ = S.BallZ;
            Walk(0f, 0f, 0f, false);
            // What an older save has already earned is granted quietly: nobody listens yet.
            CheckAchievements();
        }

        // ---- Derived values ----

        public double Height { get { return Tuning.Height(S.Water); } }
        public float Speed { get { return Tuning.BaseSpeed * (float)Math.Sqrt(Math.Max(S.BallDiameter, 0.5f)) * (1f + 0.08f * Level(Upgrade.Speed)) * (1f + 0.2f * Count(Ornament.Tinsel)); } }
        public float WalkingSpeed { get { return Tuning.WalkSpeed * (1f + 0.05f * Level(Upgrade.Speed)); } }
        public float MaxStamina { get { return Tuning.BaseStamina * (1f + 0.25f * Level(Upgrade.Stamina)); } }
        public float Density { get { return Tuning.BaseDensity * (1f + 0.12f * Level(Upgrade.Density)) * (1f + 0.25f * Count(Ornament.Gingerbread)); } }
        public float MeltRate { get { return Tuning.MeltPerSecond * Pow(0.9f, Level(Upgrade.Cold)) * Pow(0.75f, Count(Ornament.Icicle)); } }
        public float MagnetReach { get { return S.BallDiameter * (0.08f * Level(Upgrade.Magnet) + 0.2f * Count(Ornament.CandyCane)); } }
        public float RespawnTime { get { return Tuning.RespawnSeconds * Pow(0.7f, Count(Ornament.Candle)) * Pow(0.92f, Level(Upgrade.JustInTime)); } }
        public float RollGain { get { return Tuning.RollGain * (1f + 0.15f * Level(Upgrade.Rolling)) * (1f + 0.5f * Count(Ornament.PaperFlake)); } }
        public float HeatShare { get { return Pow(0.88f, Level(Upgrade.FireSafety)); } }
        /// <summary>Degrees per second.</summary>
        public float TurnRate { get { return Tuning.TurnRate / (1f + 0.02f * S.BallDiameter) * (1f + 0.15f * Level(Upgrade.Steering)); } }
        public float ShuttleKeeps { get { return Math.Min(1f, Tuning.ShuttleKeeps + 0.05f * Level(Upgrade.ShuttleCard)); } }
        public float StartDiameter { get { return StartDiameterAt(Level(Upgrade.StartSize)); } }
        public double SeedMultiplier { get { return 1 + Tuning.SeedBonus * S.Seeds; } }
        public double DepositMultiplier { get { return Tuning.CheerPerCubicMetre * Math.Pow(1.22, Level(Upgrade.Yield)) * (1 + 0.5 * Count(Ornament.Bauble)) * SeedMultiplier; } }
        public double GnomeRate { get { return S.BestDeposit * Tuning.GnomeShare * Level(Upgrade.Gnomes) * (1 + Count(Ornament.Bell)) * (1 + 0.2 * Level(Upgrade.GnomeManagement)); } }

        /// <summary>Height for the same money: the tree gets more out of every Jollar, the purse does not.</summary>
        public double TreeGrowth { get { return 1 + 0.1 * Level(Upgrade.Fertiliser); } }

        /// <summary>What the ball would pay if deposited now.</summary>
        public double DepositValue
        {
            get { return !S.HasBall ? 0 : Math.Max(0, Cube(S.BallDiameter) - Cube(StartDiameter)) * DepositMultiplier; }
        }

        public int OpenRing
        {
            get
            {
                int ring = 0;
                for (int i = 0; i < S.Milestones; i++) ring = Math.Max(ring, Tuning.MilestoneOpensRing[i]);
                return ring;
            }
        }

        /// <summary>The largest ball allowed. Every new area raises it everywhere.</summary>
        public float Cap { get { return Tuning.RingCap[OpenRing] * (1f + 0.04f * Level(Upgrade.Zoning)); } }

        /// <summary>Index of the milestone that opens the next area, or -1 when all are open.</summary>
        public int NextArea
        {
            get
            {
                for (int i = S.Milestones; i < Tuning.MilestoneOpensRing.Length; i++) if (Tuning.MilestoneOpensRing[i] > 0) return i;
                return -1;
            }
        }

        public bool CanReplant { get { return Height >= Tuning.ReplantHeight; } }
        public int SeedsOnReplant { get { return Tuning.SeedsFor(Height); } }

        /// <summary>How advanced the equipment looks.</summary>
        public int Tier(Upgrade u) { return Tuning.Tier(Level(u)); }

        public bool CanWear(Look look, int choice) { return choice >= 0 && choice < Wardrobe.Count(look) && Math.Max(S.BestHeight, Height) >= Wardrobe.Unlock[(int)look][choice]; }

        public bool Wear(Look look, int choice)
        {
            if (!CanWear(look, choice)) return false;
            S.Worn[(int)look] = choice;
            return true;
        }

        public int Level(Upgrade u) { return S.Upgrades[(int)u]; }
        public int Count(Ornament o) { return S.Ornaments[(int)o]; }
        public bool IsMaxed(Upgrade u) { return Level(u) >= Tuning.UpgradeMax[(int)u]; }
        public double Cost(Upgrade u) { return Tuning.Cost(u, Level(u)); }
        public bool IsUnlocked(Upgrade u) { return Math.Max(S.BestHeight, Height) >= Tuning.UpgradeUnlock[(int)u] || Level(u) > 0; }
        public bool CanBuy(Upgrade u) { return IsUnlocked(u) && !IsMaxed(u) && S.Cheer >= Cost(u); }
        public bool CanAbsorb(int prop) { return Props[prop].Size <= S.BallDiameter * (Charging ? Tuning.ChargeAbsorbRatio : Tuning.AbsorbRatio); }

        public static float RequiredDiameter(int tier) { return Tuning.TierSize[tier] / Tuning.AbsorbRatio; }

        /// <summary>Close to the ball and facing it. Look is a unit direction.</summary>
        public bool CanPush(float lookX, float lookZ)
        {
            return S.HasBall && Grips(S.BallX, S.BallZ, S.BallDiameter, lookX, lookZ) || CanTake && Reachable(lookX, lookZ) != null;
        }

        bool Grips(float x, float z, float diameter, float lookX, float lookZ)
        {
            float dx = x - S.PlayerX, dz = z - S.PlayerZ, d = Distance(dx, dz);
            return Lift < 0.3f && d <= diameter * 0.5f + Tuning.Reach && dx * lookX + dz * lookZ >= 0.5f * d;
        }

        /// <summary>Another ball can be taken into play once the one there is has come to rest: it would stop dead otherwise.</summary>
        bool CanTake { get { return !S.HasBall || VelocityX * VelocityX + VelocityZ * VelocityZ < 0.25f; } }

        /// <summary>The nearest resting ball within reach of the hands, or null.</summary>
        SnowBall Reachable(float lookX, float lookZ)
        {
            SnowBall best = null;
            float nearest = float.MaxValue;
            foreach (SnowBall b in S.Resting)
            {
                float gap = Distance(b.X - S.PlayerX, b.Z - S.PlayerZ) - b.Diameter * 0.5f;
                if (gap < nearest && Grips(b.X, b.Z, b.Diameter, lookX, lookZ)) { best = b; nearest = gap; }
            }
            return best;
        }

        SnowBall Park()
        {
            var b = new SnowBall { X = S.BallX, Z = S.BallZ, Diameter = S.BallDiameter };
            S.Resting.Add(b);
            S.HasBall = false;
            S.BallDiameter = StartDiameter;
            VelocityX = VelocityZ = 0f;
            Pushing = Charging = false;
            if (Parked != null) Parked(b);
            return b;
        }

        /// <summary>Makes a resting ball the one in play. The one that was in play rests now.</summary>
        void Take(SnowBall b)
        {
            if (S.HasBall) Park();
            S.Resting.Remove(b);
            S.BallX = b.X; S.BallZ = b.Z; S.BallDiameter = b.Diameter;
            S.HasBall = true;
            VelocityX = VelocityZ = 0f;
            freeX = S.BallX; freeZ = S.BallZ;
            leftFor = null;
            if (Taken != null) Taken(b);
        }

        // ---- World step ----

        /// <summary>Whether there is room for a new ball in front of the player.</summary>
        public bool CanMake(float lookX, float lookZ)
        {
            float x, z;
            NewBallSpot(lookX, lookZ, out x, out z);
            if (Lift > 0f || !Fits(x, z, StartDiameter) || Distance(x, z) <= Tuning.BasinRadius + StartDiameter * 0.5f + 0.2f) return false;
            if (!S.HasBall) return true;
            // One more: only well away from the others, so that reaching for one never starts another.
            if (S.Resting.Count >= Tuning.MaxBalls - 1 || !CanTake || Near(S.BallX, S.BallZ, S.BallDiameter)) return false;
            foreach (SnowBall b in S.Resting) if (Near(b.X, b.Z, b.Diameter)) return false;
            return true;
        }

        bool Near(float x, float z, float diameter) { return Distance(x - S.PlayerX, z - S.PlayerZ) < diameter * 0.5f + Tuning.NewBallGap; }

        /// <summary>Where the ball would lie that the player rolls now.</summary>
        public void NewBallSpot(float lookX, float lookZ, out float x, out float z)
        {
            float gap = StartDiameter * 0.5f + Tuning.PushGap;
            x = S.PlayerX + lookX * gap;
            z = S.PlayerZ + lookZ * gap;
        }

        /// <summary>
        /// Advances the world. Forward and side are -1 to 1 as seen by the player, look is a unit direction.
        /// Holding push beside the ball: forward pushes it, side steers it, and it can never be pulled.
        /// Holding push without a ball rolls a new one. Otherwise the player walks and the ball rolls out.
        /// </summary>
        public void Drive(float dt, float forward, float side, float lookX, float lookZ, bool push, bool fast)
        {
            // The push that delivered a ball must not start the next one.
            if (!push) gripUsed = false;
            kickIn -= dt;
            Fly(dt);
            bool pressed = push && !gripHeld;
            gripHeld = push;
            // Taking hold of a ball that was left lying. The one in play has to be out of reach, or it has the first claim.
            if (push && !gripUsed && !Pushing && CanTake && !(S.HasBall && Grips(S.BallX, S.BallZ, S.BallDiameter, lookX, lookZ)))
            {
                SnowBall other = Reachable(lookX, lookZ);
                if (other != null) Take(other);
            }
            // With a ball lying about already, only a fresh press starts another.
            bool making = push && !gripUsed && (!S.HasBall || pressed) && CanMake(lookX, lookZ);
            if (making && S.HasBall) leftFor = Park();
            // Given up half way: the hands go back to the ball they had.
            if (!making && leftFor != null && !S.HasBall) Take(leftFor);
            Making = making ? Making + dt / Tuning.MakeSeconds : 0f;
            if (Making >= 1f) MakeBall(lookX, lookZ);

            bool held = Pushing;
            Pushing = push && !gripUsed && (Pushing || S.HasBall && Grips(S.BallX, S.BallZ, S.BallDiameter, lookX, lookZ));
            if (Pushing && !held) Face(S.BallX - S.PlayerX, S.BallZ - S.PlayerZ);
            // Once empty, the key has to be released before the next charge.
            if (!fast) spent = false;
            Charging = Pushing && fast && forward > 0.1f && !spent;
            if (Charging)
            {
                Stamina = Math.Max(0f, Stamina - dt);
                spent = Stamina <= 0f;
            }
            else Stamina = Math.Min(MaxStamina, Stamina + dt * Tuning.StaminaRefill);

            // Ducking at a run starts a slide: on the press, never by holding on to the key.
            slideIn -= dt;
            float pace = Distance(WalkX, WalkZ);
            if (Crouching && !ducked && !Pushing && Lift <= 0f && slideIn <= 0f && pace > WalkingSpeed * Tuning.SlideFrom)
            {
                float boost = Math.Max(1f, Math.Min(Tuning.SlideBoost, WalkingSpeed * Tuning.SprintFactor * Tuning.SlideBoost / pace));
                WalkX *= boost; WalkZ *= boost;
                Sliding = true;
                slideIn = Tuning.SlideAgain;
            }
            else if (!Crouching || Pushing || Lift > 0f || pace < WalkingSpeed) Sliding = false;
            ducked = Crouching;

            if (!Pushing)
            {
                Step(dt, 0f, 0f);
                float slow = making ? 0.15f : 1f, moveX = (lookX * forward + lookZ * side) * slow, moveZ = (lookZ * forward - lookX * side) * slow;
                // In the air there is nothing to creep on, so ducking there costs no speed.
                bool creeping = Crouching && Lift <= 0f;
                if (creeping) { moveX *= Tuning.CrouchFactor; moveZ *= Tuning.CrouchFactor; }
                Walk(dt, moveX, moveZ, fast && !creeping && moveX * moveX + moveZ * moveZ > 0.01f);
                return;
            }
            // Without a push the player only shuffles around the ball.
            double turn = side * TurnRate * (forward > 0.1f ? 1f : 0.6f) * dt * Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            Face(HeadingX * cos + HeadingZ * sin, HeadingZ * cos - HeadingX * sin);
            forward = Math.Max(0f, Math.Min(1f, forward));
            Step(dt, HeadingX * forward, HeadingZ * forward);
            if (S.HasBall) StandBehind(HeadingX, HeadingZ);
            else Pushing = Charging = false;
        }

        /// <summary>Only from the ground, and not with both hands on the snow.</summary>
        public bool Jump()
        {
            if (Lift > 0f || Pushing || Making > 0f) return false;
            LiftSpeed = Tuning.JumpSpeed;
            Lift = 1e-3f;
            Sliding = false;
            if (Jumped != null) Jumped();
            return true;
        }

        void Fly(float dt)
        {
            if (Lift <= 0f) return;
            // The middle of the step, so the height does not depend on its length.
            Lift += (LiftSpeed - Tuning.Gravity * dt * 0.5f) * dt;
            LiftSpeed -= Tuning.Gravity * dt;
            if (Lift > 0f) return;
            float speed = -LiftSpeed;
            Lift = LiftSpeed = 0f;
            if (Landed != null) Landed(speed);
        }

        /// <summary>A kick at everything in front of the boots. A ball in the hands is booted out of them. Look is a unit direction.</summary>
        public bool Kick(float lookX, float lookZ)
        {
            if (kickIn > 0f || Making > 0f) return false;
            kickIn = Tuning.KickSeconds;
            if (Pushing) { lookX = HeadingX; lookZ = HeadingZ; }
            for (int i = 0; i < Props.Length; i++)
            {
                if (!Props[i].Present || Props[i].Size > Tuning.ShoveMax || !InReach(Props[i].X, Props[i].Z, Props[i].Size * 0.5f, lookX, lookZ)) continue;
                float dx = Props[i].X - S.PlayerX, dz = Props[i].Z - S.PlayerZ, d = Math.Max(1e-4f, Distance(dx, dz));
                // Mostly ahead, a little to the side it was hit from. Heavy things hardly notice.
                float x = lookX + 0.35f * dx / d, z = lookZ + 0.35f * dz / d, l = Distance(x, z), speed = Tuning.KickSpeed / (1f + 1.6f * Props[i].Size * Props[i].Size);
                Props[i].SpeedX = x / l * speed; Props[i].SpeedZ = z / l * speed;
                if (Shoved != null) Shoved(i, speed);
            }
            bool mine = S.HasBall && (Pushing || InReach(S.BallX, S.BallZ, S.BallDiameter * 0.5f, lookX, lookZ));
            if (!mine && CanTake)
            {
                SnowBall other = S.Resting.Find(b => InReach(b.X, b.Z, b.Diameter * 0.5f, lookX, lookZ));
                if (other != null) { Take(other); mine = true; }
            }
            if (mine)
            {
                float speed = Tuning.KickSpeed / (1f + S.BallDiameter * S.BallDiameter);
                VelocityX += lookX * speed; VelocityZ += lookZ * speed;
                // Whoever kicks the ball away does not go on holding it.
                if (Pushing) { Pushing = Charging = false; gripUsed = true; }
            }
            if (Kicked != null) Kicked(lookX, lookZ);
            return true;
        }

        /// <summary>Whether the boot reaches something round at this place.</summary>
        public bool InReach(float x, float z, float radius, float lookX, float lookZ)
        {
            float dx = x - S.PlayerX, dz = z - S.PlayerZ, d = Distance(dx, dz);
            return d < radius + Tuning.KickReach && dx * lookX + dz * lookZ >= 0.6f * d;
        }

        void Face(float x, float z)
        {
            float d = Distance(x, z);
            if (d < 1e-4f) return;
            HeadingX = x / d; HeadingZ = z / d;
        }

        void MakeBall(float lookX, float lookZ)
        {
            NewBallSpot(lookX, lookZ, out S.BallX, out S.BallZ);
            S.BallDiameter = StartDiameter;
            S.HasBall = true;
            VelocityX = VelocityZ = 0f;
            freeX = S.BallX; freeZ = S.BallZ;
            Making = 0f;
            leftFor = null;
            if (Made != null) Made();
        }

        /// <summary>Puts the player on the free spot around the ball that is closest to straight behind it.</summary>
        void StandBehind(float lookX, float lookZ)
        {
            float gap = S.BallDiameter * 0.5f + Tuning.PushGap;
            double behind = Math.Atan2(-lookZ, -lookX);
            for (int i = 0; i <= 36; i++)
            {
                // 0, +10, -10, +20, -20 degrees and so on.
                double a = behind + (i + 1) / 2 * (i % 2 == 0 ? -1 : 1) * Math.PI / 18;
                float x = S.BallX + (float)Math.Cos(a) * gap, z = S.BallZ + (float)Math.Sin(a) * gap;
                if (i < 36 && !IsFree(x, z)) continue;
                S.PlayerX = x; S.PlayerZ = z;
                break;
            }
            WalkX = VelocityX; WalkZ = VelocityZ;
        }

        /// <summary>Whether the player fits here, ignoring the ball.</summary>
        bool IsFree(float x, float z)
        {
            float r = Distance(x, z);
            if (r < Tuning.BasinRadius + Tuning.PlayerRadius || r > Tuning.RingOuter[OpenRing] - Tuning.PlayerRadius) return false;
            for (int i = 0; i < Props.Length; i++)
                if (Props[i].Present && Props[i].Size > Tuning.ShoulderPast
                    && Distance(x - Props[i].X, z - Props[i].Z) < Props[i].Size * 0.5f + Tuning.PlayerRadius) return false;
            foreach (Brazier b in Braziers) if (Distance(x - b.X, z - b.Z) < b.Radius * Tuning.FireBody + Tuning.PlayerRadius) return false;
            foreach (SnowBall b in S.Resting) if (Distance(x - b.X, z - b.Z) < b.Diameter * 0.5f + Tuning.PlayerRadius) return false;
            return true;
        }

        void Walk(float dt, float moveX, float moveZ, bool sprinting)
        {
            float length = Distance(moveX, moveZ);
            if (length > 1f) { moveX /= length; moveZ /= length; }
            float speed = WalkingSpeed * (sprinting ? Tuning.SprintFactor : 1f) * (Lift > 0f ? Tuning.JumpPace : 1f), blend = Math.Min(1f, Tuning.WalkAcceleration * (Lift > 0f ? 0.3f : 1f) * dt);
            if (Sliding)
            {
                float keep = (float)Math.Exp(-Tuning.SlideDrag * dt);
                WalkX *= keep; WalkZ *= keep;
            }
            else
            {
                WalkX += (moveX * speed - WalkX) * blend;
                WalkZ += (moveZ * speed - WalkZ) * blend;
            }
            S.PlayerX += WalkX * dt;
            S.PlayerZ += WalkZ * dt;
            for (int i = 0; i < Props.Length; i++)
            {
                if (!Props[i].Present) continue;
                if (Props[i].Size > Tuning.StepOver && Lift < Props[i].Size * Tuning.JumpClears) KeepOut(Props[i].X, Props[i].Z, Props[i].Size * 0.5f);
            }
            foreach (Bumper b in Bumpers) if (Lift < b.Height && KeepOut(b.X, b.Z, b.Radius) && Bumped != null) Bumped(b.Owner);
            // Alight or not, the iron stands there.
            foreach (Brazier b in Braziers) KeepOut(b.X, b.Z, b.Radius * Tuning.FireBody);
            if (S.HasBall) KeepOut(S.BallX, S.BallZ, S.BallDiameter * 0.5f);
            foreach (SnowBall b in S.Resting) KeepOut(b.X, b.Z, b.Diameter * 0.5f);
            KeepOut(0f, 0f, Tuning.BasinRadius);
            float r = Distance(S.PlayerX, S.PlayerZ), max = Tuning.RingOuter[OpenRing] - Tuning.PlayerRadius;
            if (r > max) { S.PlayerX *= max / r; S.PlayerZ *= max / r; }
        }

        /// <summary>Moves the player out of a circle. Returns whether that was needed.</summary>
        bool KeepOut(float x, float z, float radius)
        {
            float dx = S.PlayerX - x, dz = S.PlayerZ - z, min = radius + Tuning.PlayerRadius, d = Distance(dx, dz);
            if (d >= min) return false;
            if (d < 1e-4f) { dx = 0f; dz = -1f; d = 1f; }
            S.PlayerX = x + dx / d * min;
            S.PlayerZ = z + dz / d * min;
            return true;
        }

        /// <summary>Advances the ball and everything but the player. Input is a steering direction with length 0 to 1.</summary>
        public void Step(float dt, float inputX, float inputZ)
        {
            S.PlaySeconds += dt;
            MoveFires(dt);
            SlideProps(dt);
            if (S.HasBall) RollBall(dt, inputX, inputZ);
            else { InHeat = InWarmth = false; MeetProps(dt); }
            MeltResting(dt);

            double gnomes = GnomeRate * dt;
            if (gnomes > 0) Earn(gnomes);
            CheckAchievements();
        }

        /// <summary>The ones that can be read off the state. Dousing and merging are told where they happen.</summary>
        void CheckAchievements()
        {
            if (S.TotalCheer > 0) Unlock(Achievement.FirstSale);
            if (S.TotalCheer >= 1e9) Unlock(Achievement.Billion);
            if (S.PropsAbsorbed >= 100) Unlock(Achievement.Absorb100);
            if (S.PropsAbsorbed >= 5000) Unlock(Achievement.Absorb5000);
            if (S.BiggestBall >= 10f) Unlock(Achievement.BigBall);
            if (S.BiggestBall >= 24f) Unlock(Achievement.HugeBall);
            if (S.Resting.Count + (S.HasBall ? 1 : 0) >= Tuning.MaxBalls) Unlock(Achievement.FullHouse);
            if (Level(Upgrade.Gnomes) > 0) Unlock(Achievement.Gnomes);
            for (int i = 0; i < GameState.UpgradeCount; i++) if (IsMaxed((Upgrade)i)) Unlock(Achievement.Maxed);
            if (S.Replants >= 1) Unlock(Achievement.Replant);
            if (S.Replants >= 5) Unlock(Achievement.Replant5);
            if (S.Won) Unlock(Achievement.Star);
        }

        void Unlock(Achievement a)
        {
            if (S.Achievements[(int)a]) return;
            S.Achievements[(int)a] = true;
            if (Achieved != null) Achieved(a);
        }

        void RollBall(float dt, float inputX, float inputZ)
        {
            float length = (float)Math.Sqrt(inputX * inputX + inputZ * inputZ);
            if (length > 1f) { inputX /= length; inputZ /= length; }

            float blend = Math.Min(1f, Tuning.Acceleration * dt);
            float speed = Speed * (Charging ? Tuning.ChargeSpeed : 1f);
            VelocityX += (inputX * speed - VelocityX) * blend;
            VelocityZ += (inputZ * speed - VelocityZ) * blend;
            float oldX = S.BallX, oldZ = S.BallZ;
            S.BallX += VelocityX * dt;
            S.BallZ += VelocityZ * dt;

            MeetProps(dt);
            MeetResting();
            MeetFires();
            KeepInside();
            if (Fits(S.BallX, S.BallZ, S.BallDiameter)) { freeX = S.BallX; freeZ = S.BallZ; }
            else FindRoom();
            // Only real movement collects snow.
            Grow(RollGain * S.BallDiameter * S.BallDiameter * Math.Min(Distance(S.BallX - oldX, S.BallZ - oldZ), Speed * Tuning.ChargeSpeed * dt));
            if (NoMelt) InHeat = InWarmth = false;
            else Melt(dt);
            S.BiggestBall = Math.Max(S.BiggestBall, S.BallDiameter);

            if (TouchesBasin()) Deposit();
        }

        void MoveFires(float dt)
        {
            for (int i = 0; i < Braziers.Length; i++)
            {
                Braziers[i].Out = Math.Max(0f, Braziers[i].Out - dt);
                Braziers[i].MoveTo(S.PlaySeconds);
            }
            if (dt > 0f) foreach (Brazier b in Braziers) ShoveAside(b);
        }

        /// <summary>A heater goes through nothing: what is light enough to lie in its way is pushed out of it.</summary>
        void ShoveAside(Brazier f)
        {
            float body = f.Radius * Tuning.FireSpace;
            foreach (SnowBall b in S.Resting)
            {
                float dx = b.X - f.X, dz = b.Z - f.Z, min = body + b.Diameter * 0.5f, d = Distance(dx, dz);
                if (d >= min || d < 1e-4f) continue;
                b.X = f.X + dx / d * min; b.Z = f.Z + dz / d * min;
            }
            for (int i = 0; i < Props.Length; i++)
            {
                float min = body + Props[i].Size * 0.5f, dx = Props[i].X - f.X;
                if (dx > min || dx < -min || !Props[i].Present || Props[i].Size > Tuning.ShoveMax) continue;
                float dz = Props[i].Z - f.Z, d = Distance(dx, dz);
                if (d >= min || d < 1e-4f) continue;
                float nx = dx / d, nz = dz / d;
                // Once on its way it is left alone, so that it is heard only once.
                if (Props[i].SpeedX * nx + Props[i].SpeedZ * nz >= 1f) continue;
                Props[i].SpeedX = nx * 2f; Props[i].SpeedZ = nz * 2f;
                if (Shoved != null) Shoved(i, 2f);
            }
        }

        /// <summary>Kicked and shoved props slide, bump into each other and come to rest.</summary>
        void SlideProps(float dt)
        {
            for (int i = 0; i < Props.Length; i++)
            {
                if (Props[i].SpeedX == 0f && Props[i].SpeedZ == 0f) continue;
                if (!Props[i].Present) { Props[i].SpeedX = Props[i].SpeedZ = 0f; continue; }
                float keep = (float)Math.Exp(-Tuning.SlideFriction * dt);
                Props[i].SpeedX *= keep; Props[i].SpeedZ *= keep;
                if (Distance(Props[i].SpeedX, Props[i].SpeedZ) < 0.05f) { Props[i].SpeedX = Props[i].SpeedZ = 0f; continue; }
                Props[i].X += Props[i].SpeedX * dt;
                Props[i].Z += Props[i].SpeedZ * dt;
                float half = Props[i].Size * 0.5f;
                for (int k = 0; k < Props.Length; k++)
                {
                    if (k == i || !Props[k].Present) continue;
                    float dx = Props[k].X - Props[i].X, dz = Props[k].Z - Props[i].Z, touch = half + Props[k].Size * 0.5f;
                    if (dx * dx + dz * dz < touch * touch) Bump(i, k, dx, dz);
                }
                // Every prop stays in its own area: the ice walls stand on the borders.
                float r = Distance(Props[i].X, Props[i].Z), min = Props[i].Ring == 0 ? Tuning.BasinRadius + 1f : Tuning.RingOuter[Props[i].Ring - 1];
                float to = Math.Max(min + half, Math.Min(Tuning.RingOuter[Props[i].Ring] - half, r));
                if (to == r) continue;
                float nx = Props[i].X / r, nz = Props[i].Z / r, into = Props[i].SpeedX * nx + Props[i].SpeedZ * nz;
                Props[i].X = nx * to; Props[i].Z = nz * to;
                if (into * (r - to) > 0f) { Props[i].SpeedX -= nx * into * (1f + Tuning.ShoveBounce); Props[i].SpeedZ -= nz * into * (1f + Tuning.ShoveBounce); }
            }
        }

        /// <summary>Prop i slides into prop k, which lies in direction (dx, dz).</summary>
        void Bump(int i, int k, float dx, float dz)
        {
            float d = Math.Max(1e-4f, Distance(dx, dz)), nx = dx / d, nz = dz / d;
            float into = (Props[i].SpeedX - Props[k].SpeedX) * nx + (Props[i].SpeedZ - Props[k].SpeedZ) * nz;
            if (into <= 0f) return;
            float a = Cube(Props[i].Size), b = Cube(Props[k].Size);
            float share = Props[k].Size > Tuning.ShoveMax ? 0f : a / (a + b), push = into * (1f + Tuning.ShoveBounce);
            Props[i].SpeedX -= nx * push * (1f - share); Props[i].SpeedZ -= nz * push * (1f - share);
            Props[k].SpeedX += nx * push * share; Props[k].SpeedZ += nz * push * share;
            if (Shoved != null && push * share > 0.4f) Shoved(k, push * share);
        }

        void MeetProps(float dt)
        {
            for (int i = 0; i < Props.Length; i++)
            {
                float radius = S.BallDiameter * 0.5f;
                float dx = S.BallX - Props[i].X, dz = S.BallZ - Props[i].Z;
                float touch = radius + Props[i].Size * 0.5f;
                float d2 = dx * dx + dz * dz;
                if (!Props[i].Present)
                {
                    // It comes back at home, wherever it was picked up.
                    if (Props[i].X != Props[i].HomeX || Props[i].Z != Props[i].HomeZ)
                    {
                        Props[i].X = Props[i].HomeX; Props[i].Z = Props[i].HomeZ;
                        dx = S.BallX - Props[i].X; dz = S.BallZ - Props[i].Z; d2 = dx * dx + dz * dz;
                    }
                    float left = Props[i].Respawn - dt;
                    // Never return underneath the ball or the player.
                    float room = Props[i].Size * 0.5f + Tuning.PlayerRadius * 2f;
                    foreach (SnowBall b in S.Resting) if (Distance(Props[i].X - b.X, Props[i].Z - b.Z) < (Props[i].Size + b.Diameter) * 0.5f) left = Math.Max(left, 0.01f);
                    if (left <= 0f && ((S.HasBall && d2 < touch * touch) || Distance(S.PlayerX - Props[i].X, S.PlayerZ - Props[i].Z) < room)) left = 0.01f;
                    Props[i].Respawn = left;
                    if (left <= 0f && PropReturned != null) PropReturned(i);
                    continue;
                }
                if (!S.HasBall) continue;
                if (CanAbsorb(i))
                {
                    float reach = touch + MagnetReach;
                    if (d2 >= reach * reach) continue;
                    Props[i].Respawn = RespawnTime;
                    S.PropsAbsorbed++;
                    float share = Props[i].Size / S.BallDiameter;
                    Grow(Density * Cube(Props[i].Size));
                    double cash = S.BestDeposit * Tuning.PettyCashShare * Level(Upgrade.PettyCash) * share * share;
                    if (cash > 0) Earn(cash);
                    if (Absorbed != null) Absorbed(i);
                }
                else if (d2 < touch * touch)
                {
                    float d = (float)Math.Sqrt(d2);
                    float nx = d > 1e-4f ? dx / d : 1f, nz = d > 1e-4f ? dz / d : 0f;
                    S.BallX = Props[i].X + nx * touch;
                    S.BallZ = Props[i].Z + nz * touch;
                    float into = VelocityX * nx + VelocityZ * nz;
                    if (into >= 0f) continue;
                    if (Blocked != null && into < -Speed * 0.4f) Blocked(i);
                    // Snow is light: what does not fit in is shoved along slowly, buildings not at all.
                    float ball = 0.35f * Cube(S.BallDiameter), share = Props[i].Size > Tuning.ShoveMax ? 0f : ball / (ball + Cube(Props[i].Size));
                    VelocityX -= nx * into * (1f - share); VelocityZ -= nz * into * (1f - share);
                    float speed = -into * share, now = -(Props[i].SpeedX * nx + Props[i].SpeedZ * nz);
                    if (speed <= now) continue;
                    Props[i].SpeedX -= nx * (speed - now); Props[i].SpeedZ -= nz * (speed - now);
                    if (Shoved != null && speed - now > 0.4f) Shoved(i, speed);
                }
            }
        }

        /// <summary>A heater the ball is too small for stands like a wall.</summary>
        void MeetFires()
        {
            foreach (Brazier f in Braziers)
            {
                if (S.BallDiameter >= f.Radius * Tuning.FireSize) continue;
                float dx = S.BallX - f.X, dz = S.BallZ - f.Z, touch = S.BallDiameter * 0.5f + f.Radius * Tuning.FireBody, d = Distance(dx, dz);
                if (d >= touch) continue;
                float nx = d > 1e-4f ? dx / d : 1f, nz = d > 1e-4f ? dz / d : 0f;
                S.BallX = f.X + nx * touch;
                S.BallZ = f.Z + nz * touch;
                float into = VelocityX * nx + VelocityZ * nz;
                if (into < 0f) { VelocityX -= nx * into; VelocityZ -= nz * into; }
            }
        }

        /// <summary>A smaller ball is taken up, as a prop of its size would be. The others are as solid as a wall.</summary>
        void MeetResting()
        {
            for (int i = S.Resting.Count - 1; i >= 0; i--)
            {
                SnowBall b = S.Resting[i];
                float dx = S.BallX - b.X, dz = S.BallZ - b.Z, touch = (S.BallDiameter + b.Diameter) * 0.5f, d = Distance(dx, dz);
                if (d >= touch) continue;
                // At the largest size allowed its snow would be lost, so there it stays.
                if (S.BallDiameter < Cap && b.Diameter <= S.BallDiameter * (Charging ? Tuning.ChargeAbsorbRatio : Tuning.AbsorbRatio))
                {
                    // Only what was collected: a new ball's own snow is free and would be sold again and again.
                    Grow(Math.Max(0f, Cube(b.Diameter) - Cube(StartDiameter)));
                    S.Resting.RemoveAt(i);
                    if (leftFor == b) leftFor = null;
                    if (Merged != null) Merged(b);
                    Unlock(Achievement.Merge);
                    continue;
                }
                float nx = d > 1e-4f ? dx / d : 1f, nz = d > 1e-4f ? dz / d : 0f;
                S.BallX = b.X + nx * touch;
                S.BallZ = b.Z + nz * touch;
                float into = VelocityX * nx + VelocityZ * nz;
                if (into < 0f) { VelocityX -= nx * into; VelocityZ -= nz * into; }
            }
        }

        /// <summary>Whether a ball of this size fits here between blockers, walls, basin and the resting balls.</summary>
        bool Fits(float x, float z, float diameter)
        {
            foreach (SnowBall b in S.Resting)
                if (Distance(x - b.X, z - b.Z) < (diameter + b.Diameter) * 0.5f * 0.98f) return false;
            float radius = diameter * 0.5f, r = Distance(x, z), min = Tuning.BasinRadius - Tuning.RimBite + radius;
            if (r < min - 0.01f || r > Math.Max(min, Tuning.RingOuter[OpenRing] - radius) + 0.01f) return false;
            for (int i = 0; i < Props.Length; i++)
            {
                if (!Props[i].Present || Props[i].Size <= diameter * (Charging ? Tuning.ChargeAbsorbRatio : Tuning.AbsorbRatio)) continue;
                float touch = (radius + Props[i].Size * 0.5f) * 0.98f, dx = x - Props[i].X, dz = z - Props[i].Z;
                if (dx * dx + dz * dz < touch * touch) return false;
            }
            return true;
        }

        /// <summary>The ball is wedged: takes the nearest free spot, or the last one that was free.</summary>
        void FindRoom()
        {
            float step = Math.Max(0.05f, S.BallDiameter * 0.04f);
            for (int ring = 1; ring <= 25; ring++)
                for (int k = 0; k < 24; k++)
                {
                    double a = k * Math.PI / 12;
                    float x = S.BallX + (float)Math.Cos(a) * ring * step, z = S.BallZ + (float)Math.Sin(a) * ring * step;
                    if (!Fits(x, z, S.BallDiameter)) continue;
                    S.BallX = freeX = x; S.BallZ = freeZ = z;
                    return;
                }
            S.BallX = freeX; S.BallZ = freeZ;
        }

        /// <summary>Keeps the ball between the basin's rim and the first closed ice wall.</summary>
        void KeepInside()
        {
            float r = Distance(S.BallX, S.BallZ);
            float min = Tuning.BasinRadius - Tuning.RimBite + S.BallDiameter * 0.5f;
            float max = Math.Max(min, Tuning.RingOuter[OpenRing] - S.BallDiameter * 0.5f);
            if (r < 1e-4f) { S.BallX = 0f; S.BallZ = -min; return; }
            float to = r < min ? min : r > max ? max : r;
            if (to == r) return;
            S.BallX *= to / r;
            S.BallZ *= to / r;
        }

        void Grow(float volume)
        {
            if (S.BallDiameter >= Cap) return;
            S.BallDiameter = Math.Min(Cap, Root(Cube(S.BallDiameter) + volume));
        }

        void Melt(float dt)
        {
            float heat = Heat();
            float start = Cube(StartDiameter);
            float collected = Math.Max(0f, Cube(S.BallDiameter) - start);
            S.BallDiameter = Root(start + collected * (float)Math.Exp(-MeltRate * (1f + heat * HeatShare) * dt));
        }

        /// <summary>Snow left lying melts as it would in the hands, so leaving it is no way of keeping it. Fires do not reach it.</summary>
        void MeltResting(float dt)
        {
            if (NoMelt || S.Resting.Count == 0) return;
            float start = Cube(StartDiameter), keep = (float)Math.Exp(-MeltRate * dt);
            foreach (SnowBall b in S.Resting) b.Diameter = Root(start + Math.Max(0f, Cube(b.Diameter) - start) * keep);
        }

        /// <summary>Extra melting from the fires and cottages around the ball. Rolling into a fire puts it out, at a price.</summary>
        float Heat()
        {
            float heat = 0f, radius = S.BallDiameter * 0.5f;
            for (int i = 0; i < Braziers.Length; i++)
            {
                if (!Braziers[i].Burning) continue;
                float gap = Distance(S.BallX - Braziers[i].X, S.BallZ - Braziers[i].Z) - radius, reach = Braziers[i].Radius;
                if (gap >= reach) continue;
                // A small fire hardly bothers a huge ball.
                float bite = Math.Min(1f, 1.2f * reach / S.BallDiameter);
                if (gap < reach * Tuning.FireBowl && S.BallDiameter >= reach * Tuning.FireSize)
                {
                    float start = Cube(StartDiameter), collected = Math.Max(0f, Cube(S.BallDiameter) - start);
                    S.BallDiameter = Root(start + collected * (1f - Tuning.DouseLoss * bite * HeatShare));
                    Braziers[i].Out = Tuning.DousedSeconds;
                    if (Doused != null) Doused(i);
                    Unlock(Achievement.Douse);
                    continue;
                }
                float near = Math.Min(1f, 1f - (gap - reach * Tuning.FireBowl) / (reach * (1f - Tuning.FireBowl)));
                heat = Math.Max(heat, bite * (Tuning.FireEdgeHeat + (Tuning.FireCoreHeat - Tuning.FireEdgeHeat) * near));
            }
            InHeat = heat > 0f;
            InWarmth = false;
            for (int i = 0; i < Props.Length; i++)
                if (Props[i].Tier == Tuning.CottageTier && Props[i].Present
                    && Distance(S.BallX - Props[i].X, S.BallZ - Props[i].Z) < Props[i].Size * 0.75f + S.BallDiameter * 0.5f) InWarmth = true;
            return InWarmth ? Math.Max(heat, Tuning.CottageHeat) : heat;
        }

        bool TouchesBasin()
        {
            return Distance(S.BallX, S.BallZ) < Tuning.BasinRadius + S.BallDiameter * 0.5f;
        }

        // ---- Actions ----

        void Deposit()
        {
            double gain = DepositValue;
            if (gain < 0.005) return;
            S.BallDiameter = StartDiameter;
            // The snow is sold. The next ball is rolled by hand.
            S.HasBall = false;
            gripUsed = true;
            VelocityX = VelocityZ = 0f;
            S.BestDeposit = Math.Max(S.BestDeposit, gain);
            Earn(gain);
            if (Deposited != null) Deposited(gain);
        }

        void Earn(double amount)
        {
            S.Cheer += amount;
            S.TotalCheer += amount;
            S.Water += amount * TreeGrowth;
            ClaimMilestones();
            if (!S.Won && Height >= Tuning.StarHeight)
            {
                S.Won = true;
                S.WonAtSeconds = S.PlaySeconds;
                if (Won != null) Won();
            }
        }

        void ClaimMilestones()
        {
            S.BestHeight = Math.Max(S.BestHeight, Height);
            while (S.Milestones < Tuning.MilestoneHeights.Length && Height >= Tuning.MilestoneHeights[S.Milestones])
            {
                int index = S.Milestones++;
                S.Pending.Add(Offer(index));
                if (MilestoneReached != null) MilestoneReached(index);
            }
        }

        /// <summary>The offer depends only on the run and the milestone, so reloading cannot reroll it.</summary>
        OrnamentChoice Offer(int milestone)
        {
            var random = new Random(S.Replants * 1000 + milestone);
            int n = GameState.OrnamentCount;
            int a = random.Next(n), b = (a + 1 + random.Next(n - 1)) % n, c;
            do c = random.Next(n); while (c == a || c == b);
            return new OrnamentChoice { A = a, B = b, C = c };
        }

        public bool ChooseOrnament(int slot)
        {
            if (S.Pending.Count == 0 || slot < 0 || slot > 2) return false;
            S.Ornaments[S.Pending[0][slot]]++;
            S.Pending.RemoveAt(0);
            return true;
        }

        public bool Buy(Upgrade u)
        {
            if (!CanBuy(u)) return false;
            S.Cheer -= Cost(u);
            float before = Cube(StartDiameter);
            S.Upgrades[(int)u]++;
            foreach (SnowBall b in S.Resting) b.Diameter = Root(Cube(b.Diameter) + Cube(StartDiameter) - before);
            // The carried ball grows with the starting size, so the collected snow keeps its value.
            if (S.HasBall) S.BallDiameter = Root(Cube(S.BallDiameter) + Cube(StartDiameter) - before);
            else S.BallDiameter = StartDiameter;
            KeepInside();
            // Told at once: a replant from the same sheet clears the levels before the next step.
            CheckAchievements();
            return true;
        }

        /// <summary>Brings the ball to just outside the basin for a share of the collected snow.</summary>
        public void Shuttle()
        {
            if (!S.HasBall) return;
            float start = Cube(StartDiameter);
            S.BallDiameter = Root(start + Math.Max(0f, Cube(S.BallDiameter) - start) * ShuttleKeeps);
            PlaceBesideTree();
        }

        void PlaceBesideTree()
        {
            // On the south avenue, which is free of blockers for any ball.
            S.BallX = 0f;
            S.BallZ = -(Tuning.BasinRadius + S.BallDiameter * 0.5f + 1.5f);
            // Behind whatever was left there before.
            foreach (SnowBall b in S.Resting.OrderByDescending(b => b.Z))
                if (Distance(b.X, b.Z - S.BallZ) < (S.BallDiameter + b.Diameter) * 0.5f) S.BallZ = b.Z - (S.BallDiameter + b.Diameter) * 0.5f - 0.1f;
            freeX = S.BallX; freeZ = S.BallZ;
            VelocityX = VelocityZ = 0f;
            Pushing = Charging = Sliding = false;
            Lift = LiftSpeed = 0f;
            Face(0f, 1f);
            StandBehind(0f, 1f);
        }

        public bool Replant()
        {
            if (!CanReplant) return false;
            S.Seeds += SeedsOnReplant;
            S.Replants++;
            S.Water = S.Cheer = S.BestDeposit = 0;
            S.Resting.Clear();
            leftFor = null;
            Array.Clear(S.Upgrades, 0, S.Upgrades.Length);
            Array.Clear(S.Ornaments, 0, S.Ornaments.Length);
            S.Milestones = 0;
            S.Pending.Clear();
            for (int i = 0; i < Props.Length; i++)
            {
                Props[i].Respawn = Props[i].SpeedX = Props[i].SpeedZ = 0f;
                Props[i].X = Props[i].HomeX; Props[i].Z = Props[i].HomeZ;
            }
            S.BallDiameter = StartDiameter;
            PlaceBesideTree();
            S.HasBall = false;
            Stamina = MaxStamina;
            return true;
        }

        /// <summary>Credits gnome work done while the game was closed. Returns the Cheer earned.</summary>
        public double ApplyOffline(double secondsAway)
        {
            if (!(secondsAway > 0)) return 0;
            double gain = GnomeRate * Tuning.OfflineEfficiency * Math.Min(secondsAway, Tuning.OfflineCapSeconds);
            if (!S.Won) gain = Math.Min(gain, (Tuning.WaterFor(Tuning.StarHeight * 0.999) - S.Water) / TreeGrowth);
            if (!(gain > 0)) return 0;
            Earn(gain);
            return gain;
        }

        // ---- Maths ----

        static float StartDiameterAt(int level) { return Tuning.BaseStartDiameter * Pow(1.12f, level); }
        static float Cube(float v) { return v * v * v; }
        static float Root(float v) { return (float)Math.Pow(v, 1.0 / 3.0); }
        static float Pow(float a, int b) { return (float)Math.Pow(a, b); }
        static float Distance(float x, float z) { return (float)Math.Sqrt(x * x + z * z); }
    }
}
