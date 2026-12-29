using System;

namespace ChristmasTree.Core
{
    /// <summary>A simple greedy player. The pacing tests use it to check that the game can be finished in time.</summary>
    public class Bot
    {
        const float Dt = 0.05f;

        public readonly Game G;
        readonly float effort;
        readonly int ornamentSlot;
        readonly bool charge;
        public double LongestWait { get; private set; }
        public int LongestWaitHeight { get; private set; }

        double lastEvent, lastCollected, lastGrowth;
        float checkX, checkZ;
        double nextCheck, avoidUntil;
        int avoid = -1, target = -1;
        double nextThink;
        bool goHome;
        double homeSince;
        public int Shuttles { get; private set; }

        /// <param name="effort">Share of full speed the bot steers with.</param>
        /// <param name="ornamentSlot">Which of the three offers it always takes.</param>
        /// <param name="charge">Charges whenever it has stamina.</param>
        public Bot(Game game, float effort = 0.8f, int ornamentSlot = 0, bool charge = false)
        {
            G = game;
            this.effort = effort;
            this.ornamentSlot = ornamentSlot;
            this.charge = charge;
            G.MilestoneReached += _ => Mark();
            G.Deposited += _ => StartTrip();
        }

        void StartTrip()
        {
            goHome = false;
            target = -1;
            lastCollected = 0;
            lastGrowth = G.S.PlaySeconds;
        }

        void Mark()
        {
            double wait = G.S.PlaySeconds - lastEvent;
            if (wait > LongestWait) { LongestWait = wait; LongestWaitHeight = (int)G.Height; }
            lastEvent = G.S.PlaySeconds;
        }

        public void Run(double untilSeconds)
        {
            while (!G.S.Won && G.S.PlaySeconds < untilSeconds) Tick();
            Mark();
        }

        public void Tick()
        {
            while (G.S.Pending.Count > 0) G.ChooseOrnament(ornamentSlot);
            Shop();
            if (WantsReplant()) { G.Replant(); Mark(); StartTrip(); }
            Steer();
        }

        void Shop()
        {
            while (true)
            {
                int best = -1;
                for (int i = 0; i < GameState.UpgradeCount; i++)
                    if (!G.IsMaxed((Upgrade)i) && G.IsUnlocked((Upgrade)i) && (best < 0 || G.Cost((Upgrade)i) < G.Cost((Upgrade)best))) best = i;
                if (best < 0 || !G.Buy((Upgrade)best)) return;
                Mark();
            }
        }

        /// <summary>Replants once it would at least double the multiplier and progress has slowed.</summary>
        bool WantsReplant()
        {
            if (!G.CanReplant || G.Height > Tuning.StarHeight * 0.7) return false;
            double after = 1 + Tuning.SeedBonus * (G.S.Seeds + G.SeedsOnReplant);
            return after >= 1.8 * G.SeedMultiplier;
        }

        void Steer()
        {
            GameState s = G.S;
            double now = s.PlaySeconds;
            if (now >= nextThink || (target >= 0 && !G.Props[target].Present))
            {
                nextThink = now + 0.5;
                Think();
            }
            if (now >= nextCheck)
            {
                // Not moving: something is in the way, so pick another target for a while.
                float mx = s.BallX - checkX, mz = s.BallZ - checkZ;
                if (mx * mx + mz * mz < 0.25f * s.BallDiameter) { avoid = target; avoidUntil = now + 8; target = -1; }
                checkX = s.BallX; checkZ = s.BallZ; nextCheck = now + 1.5;
            }
            float tx = 0f, tz = 0f;
            if (goHome || target < 0)
            {
                // Join the nearest avenue, then follow it home.
                bool alongX = Math.Abs(s.BallX) > Math.Abs(s.BallZ);
                float off = alongX ? s.BallZ : s.BallX, along = alongX ? s.BallX : s.BallZ;
                if (Math.Abs(off) > 1f + s.BallDiameter * 0.3f && Math.Abs(along) > 8f)
                {
                    float next = along * 0.8f;
                    tx = alongX ? next : 0f; tz = alongX ? 0f : next;
                }
            }
            else { tx = G.Props[target].X; tz = G.Props[target].Z; }
            float dx = tx - s.BallX, dz = tz - s.BallZ;
            float d = (float)Math.Sqrt(dx * dx + dz * dz) + 1e-4f;
            bool rested = G.Charging || G.Stamina > G.MaxStamina * 0.95f;
            if (!G.Pushing)
            {
                // Rolls a new ball away from the tree, or takes hold of the one that is there.
                float lookX = s.HasBall ? s.BallX - s.PlayerX : s.PlayerX, lookZ = s.HasBall ? s.BallZ - s.PlayerZ : s.PlayerZ;
                float l = (float)Math.Sqrt(lookX * lookX + lookZ * lookZ) + 1e-4f;
                lookX /= l; lookZ /= l;
                // Something stands there: turns until there is room.
                for (int i = 1; i < 12 && !s.HasBall && !G.CanMake(lookX, lookZ); i++) { float x = lookX; lookX = 0.866f * x + 0.5f * lookZ; lookZ = 0.866f * lookZ - 0.5f * x; }
                G.Drive(Dt, 0f, 0f, lookX, lookZ, now >= nextGrip, false);
                if (now >= nextGrip + 4) nextGrip = now + 0.2;
                return;
            }
            nextGrip = now;
            Dodge(ref dx, ref dz, d);
            double turn = Math.Atan2(dx, dz) - Math.Atan2(G.HeadingX, G.HeadingZ);
            turn = Math.Atan2(Math.Sin(turn), Math.Cos(turn));
            float side = (float)Math.Max(-1, Math.Min(1, turn * 4)), ahead = Math.Abs(turn) < 1.2 ? effort : 0f;
            G.Drive(Dt, ahead, side, G.HeadingX, G.HeadingZ, true, charge && rested && G.Stamina > Dt);
            if (!s.HasBall) nextGrip = now + 0.2;
        }

        double nextGrip;

        bool Hot(float x, float z, float margin)
        {
            foreach (Brazier b in G.Braziers)
                if (b.Burning && (x - b.X) * (x - b.X) + (z - b.Z) * (z - b.Z) < (b.Radius * 0.7f + margin) * (b.Radius * 0.7f + margin)) return true;
            return false;
        }

        /// <summary>Goes around a fire that is in the way.</summary>
        void Dodge(ref float dx, ref float dz, float d)
        {
            GameState s = G.S;
            float ux = dx / d, uz = dz / d;
            foreach (Brazier b in G.Braziers)
            {
                float fx = b.X - s.BallX, fz = b.Z - s.BallZ, along = fx * ux + fz * uz, across = fx * uz - fz * ux;
                float room = s.BallDiameter * 0.5f + b.Radius * 0.75f;
                if (!b.Burning || along < 0f || along > Math.Min(d, room * 3f) || Math.Abs(across) > room) continue;
                float shift = across > 0 ? -1f : 1f;
                dx = ux + uz * shift; dz = uz - ux * shift;
                return;
            }
        }

        void Think()
        {
            GameState s = G.S;
            float speed = G.Speed * effort, best = 0f;
            int open = G.OpenRing;
            target = -1;
            for (int i = 0; i < G.Props.Length; i++)
            {
                Prop p = G.Props[i];
                if (!p.Present || p.Ring > open || !G.CanAbsorb(i)) continue;
                if (i == avoid && s.PlaySeconds < avoidUntil) continue;
                if (Hot(p.X, p.Z, s.BallDiameter * 0.3f)) continue;
                if (s.BallDiameter >= G.Cap * 0.98f) continue;
                float dx = p.X - s.BallX, dz = p.Z - s.BallZ;
                float time = (float)Math.Sqrt(dx * dx + dz * dz) / speed + 0.3f;
                float value = p.Size * p.Size * p.Size / time;
                if (value > best) { best = value; target = i; }
            }
            // Keep growing until the ball is full for this ring or has stopped growing.
            double collected = Math.Pow(s.BallDiameter, 3) - Math.Pow(G.StartDiameter, 3);
            if (collected > lastCollected * 1.1) { lastCollected = collected; lastGrowth = s.PlaySeconds; }
            bool stalled = s.PlaySeconds - lastGrowth > 12;
            if (target < 0 || stalled || s.BallDiameter >= G.Cap * 0.95f)
            {
                if (!goHome) homeSince = s.PlaySeconds;
                goHome = true;
            }
            // Lost behind something: use the shuttle, as a player would.
            if (goHome && s.HasBall && s.PlaySeconds - homeSince > 45)
            {
                homeSince = s.PlaySeconds;
                Shuttles++;
                G.Shuttle();
            }
        }
    }
}
