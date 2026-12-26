using System;

namespace Snowstar.Core
{
    /// <summary>All game rules. The display layer feeds input to Step and listens to the events.</summary>
    public class Game
    {
        public readonly GameState S;
        public readonly Prop[] Props;
        public readonly Brazier[] Braziers;

        public float VelocityX, VelocityZ, WalkX, WalkZ;
        public bool InHeat { get; private set; }
        /// <summary>The player has hold of the ball.</summary>
        public bool Pushing { get; private set; }
        /// <summary>Pushing at full tilt: faster, and able to absorb bigger props.</summary>
        public bool Charging { get; private set; }
        public float Stamina { get; private set; }

        public event Action<int> Absorbed, Blocked, PropReturned, MilestoneReached;
        public event Action<double> Deposited;
        public event Action Won;

        bool basinArmed, spent;
        float freeX, freeZ;

        public Game(GameState state)
        {
            S = state;
            Layout.Build(out Props, out Braziers);
            KeepInside();
            basinArmed = !TouchesBasin();
            Stamina = MaxStamina;
            freeX = S.BallX; freeZ = S.BallZ;
            Walk(0f, 0f, 0f, false);
        }

        // ---- Derived values ----

        public double Height { get { return Tuning.Height(S.Water); } }
        public float Speed { get { return Tuning.BaseSpeed * (float)Math.Sqrt(Math.Max(S.BallDiameter, 0.5f)) * (1f + 0.08f * Level(Upgrade.Speed)) * (1f + 0.2f * Count(Ornament.Tinsel)); } }
        public float WalkingSpeed { get { return Tuning.WalkSpeed * (1f + 0.05f * Level(Upgrade.Speed)); } }
        public float MaxStamina { get { return Tuning.BaseStamina * (1f + 0.25f * Level(Upgrade.Stamina)); } }
        public float Density { get { return Tuning.BaseDensity * (1f + 0.12f * Level(Upgrade.Density)) * (1f + 0.25f * Count(Ornament.Gingerbread)); } }
        public float MeltRate { get { return Tuning.MeltPerSecond * Pow(0.9f, Level(Upgrade.Cold)) * Pow(0.75f, Count(Ornament.Icicle)); } }
        public float MagnetReach { get { return S.BallDiameter * (0.08f * Level(Upgrade.Magnet) + 0.2f * Count(Ornament.CandyCane)); } }
        public float RespawnTime { get { return Tuning.RespawnSeconds * Pow(0.7f, Count(Ornament.Candle)); } }
        public float RollGain { get { return Tuning.RollGain * (1f + Count(Ornament.PaperFlake)); } }
        public float StartDiameter { get { return StartDiameterAt(Level(Upgrade.StartSize)); } }
        public double SeedMultiplier { get { return 1 + Tuning.SeedBonus * S.Seeds; } }
        public double DepositMultiplier { get { return Tuning.CheerPerCubicMetre * Math.Pow(1.22, Level(Upgrade.Yield)) * (1 + 0.5 * Count(Ornament.Bauble)) * SeedMultiplier; } }
        public double GnomeRate { get { return S.BestDeposit * Tuning.GnomeShare * Level(Upgrade.Gnomes) * (1 + Count(Ornament.Bell)); } }

        /// <summary>What the ball would pay if deposited now.</summary>
        public double DepositValue
        {
            get { return Math.Max(0, Cube(S.BallDiameter) - Cube(StartDiameter)) * DepositMultiplier; }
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

        public bool CanReplant { get { return Height >= Tuning.ReplantHeight; } }
        public int SeedsOnReplant { get { return Tuning.SeedsFor(Height); } }

        public int Level(Upgrade u) { return S.Upgrades[(int)u]; }
        public int Count(Ornament o) { return S.Ornaments[(int)o]; }
        public bool IsMaxed(Upgrade u) { return Level(u) >= Tuning.UpgradeMax[(int)u]; }
        public double Cost(Upgrade u) { return Tuning.Cost(u, Level(u)); }
        public bool CanBuy(Upgrade u) { return !IsMaxed(u) && S.Cheer >= Cost(u); }
        public bool CanAbsorb(int prop) { return Props[prop].Size <= S.BallDiameter * (Charging ? Tuning.ChargeAbsorbRatio : Tuning.AbsorbRatio); }

        public static float RequiredDiameter(int tier) { return Tuning.TierSize[tier] / Tuning.AbsorbRatio; }

        public static int RingAt(float x, float z)
        {
            float r = (float)Math.Sqrt(x * x + z * z);
            int ring = 0;
            while (ring < Tuning.RingOuter.Length - 1 && r > Tuning.RingOuter[ring]) ring++;
            return ring;
        }

        /// <summary>Close to the ball and facing it. Look is a unit direction.</summary>
        public bool CanPush(float lookX, float lookZ)
        {
            float dx = S.BallX - S.PlayerX, dz = S.BallZ - S.PlayerZ, d = Distance(dx, dz);
            return d <= S.BallDiameter * 0.5f + Tuning.Reach && dx * lookX + dz * lookZ >= 0.5f * d;
        }

        // ---- World step ----

        /// <summary>
        /// Advances the world for a player on foot. Move is a world direction with length 0 to 1, look a unit direction.
        /// Holding push next to the ball steers the ball; otherwise the player walks and the ball rolls out.
        /// </summary>
        public void Drive(float dt, float moveX, float moveZ, float lookX, float lookZ, bool push, bool fast)
        {
            Pushing = push && (Pushing || CanPush(lookX, lookZ));
            bool moving = moveX * moveX + moveZ * moveZ > 0.01f;
            // Once empty, the key has to be released before the next charge.
            if (!fast) spent = false;
            Charging = Pushing && fast && moving && !spent;
            bool sprinting = !Pushing && fast && moving;
            if (Charging)
            {
                Stamina = Math.Max(0f, Stamina - dt);
                spent = Stamina <= 0f;
            }
            else Stamina = Math.Min(MaxStamina, Stamina + dt * Tuning.StaminaRefill);

            if (!Pushing)
            {
                Step(dt, 0f, 0f);
                Walk(dt, moveX, moveZ, sprinting);
                return;
            }
            Step(dt, moveX, moveZ);
            StandBehind(lookX, lookZ);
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
                if (Props[i].Present && Props[i].Size > Tuning.StepOver
                    && Distance(x - Props[i].X, z - Props[i].Z) < Props[i].Size * 0.5f + Tuning.PlayerRadius) return false;
            return true;
        }

        void Walk(float dt, float moveX, float moveZ, bool sprinting)
        {
            float length = Distance(moveX, moveZ);
            if (length > 1f) { moveX /= length; moveZ /= length; }
            float speed = WalkingSpeed * (sprinting ? Tuning.SprintFactor : 1f), blend = Math.Min(1f, Tuning.WalkAcceleration * dt);
            WalkX += (moveX * speed - WalkX) * blend;
            WalkZ += (moveZ * speed - WalkZ) * blend;
            S.PlayerX += WalkX * dt;
            S.PlayerZ += WalkZ * dt;
            for (int i = 0; i < Props.Length; i++)
                if (Props[i].Present && Props[i].Size > Tuning.StepOver)
                    KeepOut(Props[i].X, Props[i].Z, Props[i].Size * 0.5f);
            KeepOut(S.BallX, S.BallZ, S.BallDiameter * 0.5f);
            KeepOut(0f, 0f, Tuning.BasinRadius);
            float r = Distance(S.PlayerX, S.PlayerZ), max = Tuning.RingOuter[OpenRing] - Tuning.PlayerRadius;
            if (r > max) { S.PlayerX *= max / r; S.PlayerZ *= max / r; }
        }

        /// <summary>Moves the player out of a circle.</summary>
        void KeepOut(float x, float z, float radius)
        {
            float dx = S.PlayerX - x, dz = S.PlayerZ - z, min = radius + Tuning.PlayerRadius, d = Distance(dx, dz);
            if (d >= min) return;
            if (d < 1e-4f) { dx = 0f; dz = -1f; d = 1f; }
            S.PlayerX = x + dx / d * min;
            S.PlayerZ = z + dz / d * min;
        }

        /// <summary>Advances the ball and everything but the player. Input is a steering direction with length 0 to 1.</summary>
        public void Step(float dt, float inputX, float inputZ)
        {
            S.PlaySeconds += dt;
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
            KeepInside();
            if (Fits(S.BallX, S.BallZ)) { freeX = S.BallX; freeZ = S.BallZ; }
            else FindRoom();
            // Only real movement collects snow.
            Grow(RollGain * S.BallDiameter * S.BallDiameter * Math.Min(Distance(S.BallX - oldX, S.BallZ - oldZ), Speed * Tuning.ChargeSpeed * dt));
            Melt(dt);
            S.BiggestBall = Math.Max(S.BiggestBall, S.BallDiameter);

            if (TouchesBasin()) { if (basinArmed) Deposit(); }
            else basinArmed = true;

            double gnomes = GnomeRate * dt;
            if (gnomes > 0) Earn(gnomes);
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
                    float left = Props[i].Respawn - dt;
                    // Never return underneath the ball or the player.
                    float room = Props[i].Size * 0.5f + Tuning.PlayerRadius * 2f;
                    if (left <= 0f && (d2 < touch * touch || Distance(S.PlayerX - Props[i].X, S.PlayerZ - Props[i].Z) < room)) left = 0.01f;
                    Props[i].Respawn = left;
                    if (left <= 0f && PropReturned != null) PropReturned(i);
                    continue;
                }
                if (CanAbsorb(i))
                {
                    float reach = touch + MagnetReach;
                    if (d2 >= reach * reach) continue;
                    Props[i].Respawn = RespawnTime;
                    S.PropsAbsorbed++;
                    Grow(Density * Cube(Props[i].Size));
                    if (Absorbed != null) Absorbed(i);
                }
                else if (d2 < touch * touch)
                {
                    float d = (float)Math.Sqrt(d2);
                    float nx = d > 1e-4f ? dx / d : 1f, nz = d > 1e-4f ? dz / d : 0f;
                    S.BallX = Props[i].X + nx * touch;
                    S.BallZ = Props[i].Z + nz * touch;
                    float into = VelocityX * nx + VelocityZ * nz;
                    if (into < 0f)
                    {
                        VelocityX -= nx * into; VelocityZ -= nz * into;
                        if (Blocked != null && into < -Speed * 0.4f) Blocked(i);
                    }
                }
            }
        }

        /// <summary>Whether the ball fits here between blockers, walls and trunk.</summary>
        bool Fits(float x, float z)
        {
            float radius = S.BallDiameter * 0.5f, r = Distance(x, z), min = Tuning.TrunkRadius + radius;
            if (r < min - 0.01f || r > Math.Max(min, Tuning.RingOuter[OpenRing] - Tuning.WallGap - radius) + 0.01f) return false;
            for (int i = 0; i < Props.Length; i++)
            {
                if (!Props[i].Present || CanAbsorb(i)) continue;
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
                    if (!Fits(x, z)) continue;
                    S.BallX = freeX = x; S.BallZ = freeZ = z;
                    return;
                }
            S.BallX = freeX; S.BallZ = freeZ;
        }

        /// <summary>Keeps the ball between the trunk and the first closed ice wall.</summary>
        void KeepInside()
        {
            float r = Distance(S.BallX, S.BallZ);
            float min = Tuning.TrunkRadius + S.BallDiameter * 0.5f;
            float max = Math.Max(min, Tuning.RingOuter[OpenRing] - Tuning.WallGap - S.BallDiameter * 0.5f);
            if (r < 1e-4f) { S.BallX = 0f; S.BallZ = -min; return; }
            float to = r < min ? min : r > max ? max : r;
            if (to == r) return;
            S.BallX *= to / r;
            S.BallZ *= to / r;
        }

        void Grow(float volume)
        {
            float cap = Tuning.RingCap[RingAt(S.BallX, S.BallZ)];
            if (S.BallDiameter >= cap) return;
            S.BallDiameter = Math.Min(cap, Root(Cube(S.BallDiameter) + volume));
        }

        void Melt(float dt)
        {
            InHeat = NearHeat();
            float start = Cube(StartDiameter);
            float collected = Math.Max(0f, Cube(S.BallDiameter) - start);
            float rate = MeltRate * (InHeat ? Tuning.HeatMeltFactor : 1f);
            S.BallDiameter = Root(start + collected * (float)Math.Exp(-rate * dt));
        }

        bool NearHeat()
        {
            foreach (Brazier b in Braziers)
                if (Distance(S.BallX - b.X, S.BallZ - b.Z) < b.Radius) return true;
            for (int i = 0; i < Props.Length; i++)
                if (Props[i].Tier == Tuning.CottageTier && Props[i].Present
                    && Distance(S.BallX - Props[i].X, S.BallZ - Props[i].Z) < Props[i].Size * 0.75f + S.BallDiameter * 0.5f) return true;
            return false;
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
            basinArmed = false;
            S.BallDiameter = StartDiameter;
            S.BestDeposit = Math.Max(S.BestDeposit, gain);
            Earn(gain);
            if (Deposited != null) Deposited(gain);
        }

        void Earn(double amount)
        {
            S.Cheer += amount;
            S.TotalCheer += amount;
            S.Water += amount;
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
            // The carried ball grows with the starting size, so the collected snow keeps its value.
            S.BallDiameter = Root(Cube(S.BallDiameter) + Cube(StartDiameter) - before);
            KeepInside();
            return true;
        }

        /// <summary>Brings the ball to just outside the basin for a share of the collected snow.</summary>
        public void Shuttle()
        {
            float start = Cube(StartDiameter);
            S.BallDiameter = Root(start + Math.Max(0f, Cube(S.BallDiameter) - start) * Tuning.ShuttleKeeps);
            PlaceBesideTree();
        }

        void PlaceBesideTree()
        {
            // On the south avenue, which is free of blockers for any ball.
            S.BallX = 0f;
            S.BallZ = -(Tuning.BasinRadius + S.BallDiameter * 0.5f + 1.5f);
            freeX = S.BallX; freeZ = S.BallZ;
            VelocityX = VelocityZ = 0f;
            Pushing = Charging = false;
            StandBehind(0f, 1f);
            basinArmed = true;
        }

        public bool Replant()
        {
            if (!CanReplant) return false;
            S.Seeds += SeedsOnReplant;
            S.Replants++;
            S.Water = S.Cheer = S.BestDeposit = 0;
            Array.Clear(S.Upgrades, 0, S.Upgrades.Length);
            Array.Clear(S.Ornaments, 0, S.Ornaments.Length);
            S.Milestones = 0;
            S.Pending.Clear();
            for (int i = 0; i < Props.Length; i++) Props[i].Respawn = 0f;
            S.BallDiameter = StartDiameter;
            PlaceBesideTree();
            return true;
        }

        /// <summary>Credits gnome work done while the game was closed. Returns the Cheer earned.</summary>
        public double ApplyOffline(double secondsAway)
        {
            if (!(secondsAway > 0)) return 0;
            double gain = GnomeRate * Tuning.OfflineEfficiency * Math.Min(secondsAway, Tuning.OfflineCapSeconds);
            if (!S.Won) gain = Math.Min(gain, Tuning.WaterFor(Tuning.StarHeight * 0.999) - S.Water);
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
