using System;
using System.Collections.Generic;
using UnityEngine;
using Snowstar.Core;
using Random = UnityEngine.Random;

namespace Snowstar
{
    /// <summary>
    /// Seasonal gnome workers. Decoration: they never block anything and never change the rules.
    /// This part hires them, keeps them out of each other's way and owns the things they share.
    /// </summary>
    public class Gnomes : MonoBehaviour
    {
        /// <summary>Seconds until a meeting starts again from the top, and the speed of a conga line.</summary>
        public const float MeetingRound = 12.5f, CongaPace = 0.95f;

        const int Most = 28;
        const float Seen = 120, Detailed = 34, Coarse = 48, CongaRadius = 6.3f, Hearing = 30;

        /// <summary>Who is hired in which order; the first ones show the most.</summary>
        static readonly GnomeJob[] Roster =
        {
            GnomeJob.Roller, GnomeJob.Sweeper, GnomeJob.Porter, GnomeJob.Boss, GnomeJob.Napper, GnomeJob.Roller, GnomeJob.Speaker, GnomeJob.Sceptic,
            GnomeJob.LadderFront, GnomeJob.LadderBack, GnomeJob.Warmer, GnomeJob.Warmer, GnomeJob.Roller, GnomeJob.Sweeper, GnomeJob.Porter, GnomeJob.Napper,
            GnomeJob.LadderFront, GnomeJob.LadderBack, GnomeJob.Boss, GnomeJob.Roller, GnomeJob.Warmer, GnomeJob.Sweeper, GnomeJob.Porter, GnomeJob.Roller,
            GnomeJob.Warmer, GnomeJob.Boss, GnomeJob.Sweeper, GnomeJob.Roller
        };

        /// <summary>Something loose that falls, bounces once or twice and disappears in the snow.</summary>
        class Loose { public Transform Thing; public Vector3 Speed, Spin; public float Left; public Vector3 Size, Thin; }

        /// <summary>Furniture of the yard. The ball flattens it too, and it gets up again.</summary>
        class Stand { public Transform Thing; public Vector2 At; public float Radius, FlatFor; public Spring Size, Height; public Func<bool> Wanted; }

        class Crate
        {
            public Transform Root;
            public readonly Transform[] Panels = new Transform[5];
            public Gnome Hire;
            public Vector2 At;
            public float Y, Speed, Wait, Knock, Yaw;
            public int Knocks;
            public bool Busy, Landed;
            public Spring Squash, TiltX, TiltZ;
        }

        /// <summary>The frame being shown.</summary>
        public Frame Now { get; private set; }
        public Vector2 BallSpeed { get { return new Vector2(game.VelocityX, game.VelocityZ); } }
        public Vector3 Ball3 { get { return Now.BallCentre; } }
        /// <summary>Where the meeting at the flip chart has got to, in seconds.</summary>
        public float Meeting { get; private set; }
        public float CongaLeft { get; private set; }
        public float CongaBeat { get; private set; }
        /// <summary>The line waits until most have found their place, then sets off.</summary>
        public float CongaSpeed { get { return CongaPace * Kit.Smooth(congaAge - 2.2f); } }

        Game game;
        readonly List<Gnome> crew = new List<Gnome>();
        readonly float[] owed = new float[Most];
        int hired, frame;
        readonly Queue<int> coming = new Queue<int>();
        float nextCrate, voices, congaAngle, congaAge, flip;
        int topSheet;
        readonly List<Crate> crates = new List<Crate>();
        readonly List<Loose> loose = new List<Loose>();
        readonly List<Stand> stands = new List<Stand>();
        readonly List<int> solid = new List<int>(), yardProps = new List<int>();
        readonly List<Brazier> fires = new List<Brazier>();
        readonly Vector2[] puddles = new Vector2[3];
        Transform easel;
        readonly Transform[] sheets = new Transform[2], supplies = new Transform[2];
        ParticleSystem snow, mist;

        // ---- Setting up ----

        /// <summary>The scene in which the first gnomes arrive. The app shows View while Arriving is true, and may end it early.</summary>
        public bool Arriving { get; private set; }
        public Pose View { get; private set; } = Pose.identity;
        public float ViewFov { get; private set; } = 50;
        public void StartArrival() { }
        public void EndArrival() { }

        /// <summary>A gnome says a line. The app shows it as a bubble above the head.</summary>
        public event Action<Transform, string> Spoke;

        public void Build()
        {
            snow = Kit.Particles("Gnome snow", transform, Kit.Soft, 700, 0.6f, 1.2f);
            mist = Kit.Particles("Gnome breath", transform, Kit.Soft, 120, 0, 1.5f);
            // Everything is made behind the title screen, so that hiring never makes the game stumble.
            GnomeParts.Warm();
            while (crew.Count < Most) Recruit();
        }

        public void Bind(Game g)
        {
            game = g;
            if (easel == null) Furnish();
            foreach (Loose l in loose) End(l);
            loose.Clear();
            foreach (Crate c in crates) { c.Busy = false; c.Hire = null; c.Root.gameObject.SetActive(false); }
            coming.Clear();
            snow.Clear(); mist.Clear();
            CongaLeft = Meeting = flip = nextCrate = 0;
            foreach (Gnome n in crew) n.Hide();
            hired = Wanted;
            Array.Clear(owed, 0, Most);
            Now = new Frame { Ball = new Vector2(g.S.BallX, g.S.BallZ), Player = new Vector2(g.S.PlayerX, g.S.PlayerZ), Diameter = g.S.BallDiameter };
            for (int i = 0; i < hired; i++) crew[i].StartWorking(Station(i), Random.Range(0, 360));
            foreach (Stand s in stands) { s.FlatFor = 0; s.Size.Value = s.Wanted() ? 1 : 0; s.Height.Value = 1; s.Size.Velocity = s.Height.Velocity = 0; Place(s, 0); }

            g.Deposited += _ => Celebrate();
            g.MilestoneReached += _ => StartConga(14);
            g.Won += () => StartConga(26);
            g.Absorbed += i => { if (g.Props[i].Size > 2) Shock(new Vector2(g.Props[i].X, g.Props[i].Z), g.Props[i].Size * 5); };
            g.Blocked += i => { if (g.S.BallDiameter > 1.5f) Shock(new Vector2(g.Props[i].X, g.Props[i].Z), g.S.BallDiameter * 4); };
        }

        int Wanted { get { int level = game.Level(Upgrade.Gnomes); return level == 0 ? 0 : Mathf.Min(Most, Mathf.RoundToInt(1 + level * 1.35f)); } }

        /// <summary>Builds the next gnome of the roster. The same one looks the same in every game.</summary>
        void Recruit()
        {
            int n = crew.Count;
            var random = new System.Random(n * 7919 + 11);
            Func<float, float, float> between = (a, b) => a + (b - a) * (float)random.NextDouble();
            GnomeJob job = Roster[n];
            var look = new GnomeBody.Traits
            {
                Size = between(0.86f, 1.12f), Girth = between(0.9f, 1.14f), Stride = between(0.85f, 1.15f), Pace = between(0.86f, 1.15f), Nerve = between(0, 1),
                Coat = n % 5, Vest = random.Next(4) == 0 ? 1 : 0, Hat = (n * 5 + n / 6) % 6, Beard = (n * 2 + n / 5) % 5, BeardShape = (n + n / 3) % 3,
                Boots = random.Next(4), Skin = random.Next(3),
                // 1 glasses, 2 headset, 3 hard hat, 4 tie.
                Extra = job == GnomeJob.Boss ? 4 : job == GnomeJob.LadderFront || job == GnomeJob.LadderBack ? 3 : job == GnomeJob.Speaker ? 2 : job == GnomeJob.Sceptic ? 1 : random.Next(4)
            };
            // A tie needs a beard that does not hide it.
            if (look.Extra == 4) look.BeardShape = 1;
            int same = 0;
            for (int k = 0; k < n; k++) if (Roster[k] == job) same++;
            var gnome = new Gnome(this, new GnomeBody(transform, look, n + 1), job, n + 1) { Post = same };
            crew.Add(gnome);
            // Pairs stand next to each other in the roster.
            if (job == GnomeJob.LadderBack || job == GnomeJob.Sceptic) { gnome.Mate = crew[n - 1]; crew[n - 1].Mate = gnome; }
        }

        void Furnish()
        {
            for (int i = 0; i < game.Props.Length; i++)
            {
                if (new Vector2(game.Props[i].X, game.Props[i].Z).magnitude > 24) continue;
                yardProps.Add(i);
                if (game.Props[i].Size > 0.6f) solid.Add(i);
            }
            foreach (Brazier b in game.Braziers) if (new Vector2(b.X, b.Z).magnitude < Tuning.RingOuter[0]) fires.Add(b);

            easel = Kit.Make("Flip chart", GnomeParts.Easel(), transform);
            for (int i = 0; i < 2; i++)
            {
                Transform hinge = Kit.Group("Sheet", easel, new Vector3(0, 1.375f, -0.012f));
                sheets[i] = hinge;
                Kit.Make("Paper", GnomeParts.Sheet(i), hinge);
            }
            Add(easel, Near(208, 9.5f, 1.5f), 0.55f, 0, () => hired > 6);
            for (int i = 0; i < 2; i++)
            {
                int n = i;
                supplies[i] = Kit.Make("Supplies", GnomeParts.Supplies(), transform);
                Add(supplies[i], Near(i == 0 ? 152 : 20, 10.5f, 1.3f), 0.62f, i == 0 ? 25 : -30, () => hired > (n == 0 ? 4 : 15));
            }
            for (int i = 0; i < 3; i++)
            {
                puddles[i] = Near(i * 118 + 172, 7.2f, 0.75f);
                Transform p = Kit.Make("Frozen puddle", GnomeParts.Puddle(), transform, new Vector3(puddles[i].x, 0, puddles[i].y));
                p.localScale = new Vector3(0.75f, 1, 0.6f);
                p.localRotation = Quaternion.Euler(0, i * 70, 0);
                p.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            void Add(Transform t, Vector2 at, float radius, float turn, Func<bool> wanted)
            {
                t.localPosition = new Vector3(at.x, 0, at.y);
                // The open side looks away from the tree, towards the yard.
                t.localRotation = Quaternion.Euler(0, Mathf.Atan2(at.x, at.y) * Mathf.Rad2Deg + turn, 0);
                stands.Add(new Stand { Thing = t, At = at, Radius = radius, Wanted = wanted });
            }
        }

        // ---- What gnomes ask ----

        public bool IsHired(Gnome g) { int i = crew.IndexOf(g); return i >= 0 && i < hired && !coming.Contains(i); }
        public Vector2 EaselAt { get { return stands[0].At; } }
        /// <summary>A direction as seen from the flip chart: y is towards the audience.</summary>
        public Vector2 EaselWay(Vector2 v) { Vector3 w = easel.localRotation * new Vector3(v.x, 0, v.y); return new Vector2(w.x, w.z); }
        public Vector2 FireAt(int post) { Brazier b = fires[post % fires.Count]; return new Vector2(b.X, b.Z); }

        /// <summary>A place in front of a stack of supplies.</summary>
        public Vector2 CratesAt(int post, float ahead)
        {
            Transform t = supplies[post % 2];
            Vector3 p = t.localPosition + t.localRotation * new Vector3(0.05f, 0, ahead);
            return new Vector2(p.x, p.z);
        }

        public Vector2 CongaPlace(float place)
        {
            float a = congaAngle - place * 0.6f / CongaRadius;
            var way = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
            // The line bulges outwards around the ball and the player.
            float r = Mathf.Max(Around(Now.Ball, Mathf.Sqrt(Now.Diameter * 0.5f) + 0.55f), Around(Now.Player, 0.95f));
            return way * r;

            float Around(Vector2 centre, float room)
            {
                float far = centre.magnitude, outer = far + room - CongaRadius;
                if (outer < 0 || outer > room * 2) return CongaRadius;
                float aside = (way * far - centre).magnitude;
                return CongaRadius + outer * Kit.Smooth(2 - aside / room);
            }
        }

        public Gnome Colleague(Gnome self)
        {
            for (int k = 0; k < 8 && hired > 1; k++)
            {
                Gnome g = crew[Random.Range(0, hired)];
                if (g != self && !g.Gone && g.Job != self.Job && IsHired(g)) return g;
            }
            return null;
        }

        /// <summary>The snow around the braziers has melted; its edge is a small ridge.</summary>
        public float Floor(Vector2 at)
        {
            foreach (Brazier b in fires)
            {
                float r = new Vector2(at.x - b.X, at.y - b.Z).magnitude / b.Radius;
                if (r < 1.15f) return r < 0.8f ? 0.02f : 0.16f * Mathf.Clamp01(1 - Mathf.Abs(r - 0.98f) / 0.13f);
            }
            return 0;
        }

        public bool OnIce(Vector2 at)
        {
            foreach (Vector2 p in puddles) if ((at - p).sqrMagnitude < 0.22f) return true;
            return false;
        }

        bool IsFree(Vector2 at, float room)
        {
            foreach (int i in yardProps)
            {
                Prop p = game.Props[i];
                float gap = p.Size * 0.5f + room;
                if ((at - new Vector2(p.X, p.Z)).sqrMagnitude < gap * gap) return false;
            }
            foreach (Brazier b in fires) if ((at - new Vector2(b.X, b.Z)).magnitude < b.Radius + 0.2f + room) return false;
            foreach (Stand s in stands) if ((at - s.At).magnitude < s.Radius + 0.4f + room) return false;
            return true;
        }

        /// <summary>A place without anything on it, in the part of the yard where the gnome already is.</summary>
        public Vector2 FreeSpot(Vector2 near, float from, float to) { return FreeSpot(from, to, Mathf.Atan2(near.x, near.y) * Mathf.Rad2Deg, 42); }

        /// <summary>Where a gnome with this job is found when a game is loaded.</summary>
        Vector2 Station(int i)
        {
            Gnome g = crew[i];
            switch (g.Job)
            {
                case GnomeJob.Speaker: return EaselAt + EaselWay(new Vector2(0.9f, 0.9f));
                case GnomeJob.Sceptic: return EaselAt + EaselWay(new Vector2(-0.3f, 1.7f));
                case GnomeJob.Napper: return CratesAt(g.Post, 1.2f);
                case GnomeJob.Warmer: return FireAt(g.Post) + new Vector2(Mathf.Sin(i * 2.1f), Mathf.Cos(i * 2.1f)) * 1.9f;
                case GnomeJob.LadderBack: return FreeSpot(g.Mate.At, 6, 13);
                default: return FreeSpot(5.5f, 14, 180 + i * 137.5f, 30);
            }
        }

        Vector2 FreeSpot(float from, float to, float angle, float spread)
        {
            Vector2 at = Vector2.zero;
            for (int k = 0; k < 40; k++)
            {
                float a = (angle + Random.Range(-spread, spread)) * Mathf.Deg2Rad;
                at = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * Random.Range(from, to);
                if ((at - Now.Player).magnitude > 1.8f && (at - Now.Ball).magnitude > Now.Diameter * 0.5f + 1 && IsFree(at, 0.35f)) break;
            }
            return at;
        }

        /// <summary>The free place closest to a wish, the same in every game.</summary>
        Vector2 Near(float angle, float radius, float room)
        {
            for (int k = 0; k < 400; k++)
            {
                float a = (angle + Mathf.Sin(k * 2.4f) * k * 0.25f) * Mathf.Deg2Rad, r = radius + Mathf.Cos(k * 2.4f) * k * 0.012f;
                var at = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r;
                // Not on the avenues, where the ball rolls most.
                if (Mathf.Min(Mathf.Abs(at.x), Mathf.Abs(at.y)) > 1.9f && IsFree(at, room)) return at;
            }
            float b = angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(b), Mathf.Cos(b)) * radius;
        }

        /// <summary>Bends the way around the basin, big things, the ball, the player and other gnomes.</summary>
        public Vector2 Steer(Gnome self, Vector2 want, Vector2 goal)
        {
            float speed = want.magnitude, far = (goal - self.At).magnitude;
            if (speed < 0.01f) return want;
            Vector2 at = self.At, way = want / speed, turn = Vector2.zero;
            Around(Vector2.zero, Tuning.BasinRadius + 0.3f, 0.9f);
            foreach (int i in solid) if (game.Props[i].Present) Around(new Vector2(game.Props[i].X, game.Props[i].Z), game.Props[i].Size * 0.45f, 0.6f);
            foreach (Brazier b in fires) Around(new Vector2(b.X, b.Z), 0.75f, 0.6f);
            foreach (Stand s in stands) if (s.Size.Value > 0.5f) Around(s.At, s.Radius, 0.6f);
            Around(Now.Ball, Mathf.Sqrt(Now.Diameter * 0.5f) + 0.2f, 0.9f);
            if (Now.Playing) Around(Now.Player, 0.45f, 0.9f);
            for (int i = 0; i < hired; i++) if (crew[i] != self && !crew[i].Gone && !self.IsWith(crew[i]) && !crew[i].IsWith(self)) Around(crew[i].At, 0.22f, 0.5f);
            return (way + turn).normalized * speed;

            void Around(Vector2 centre, float radius, float notice)
            {
                Vector2 off = at - centre;
                float d = off.magnitude, gap = d - radius - 0.2f;
                // Things behind the goal do not matter.
                if (gap > notice || gap > far || d < 0.001f) return;
                Vector2 away = off / d;
                float towards = -Vector2.Dot(way, away);
                if (towards < 0) return;
                var side = new Vector2(away.y, -away.x);
                if (Vector2.Dot(way, side) < 0) side = -side;
                float near = 1 - Mathf.Clamp01(gap / notice);
                turn += side * (near * towards * 1.7f) + away * (near * towards);
            }
        }

        /// <summary>Gently pushes a gnome out of things it must not stand in.</summary>
        public Vector2 KeepApart(Gnome self, Vector2 at, float dt)
        {
            float share = Kit.Damp(12, dt);
            Push(Vector2.zero, Tuning.BasinRadius + 0.45f, 1);
            foreach (int i in solid) if (game.Props[i].Present) Push(new Vector2(game.Props[i].X, game.Props[i].Z), game.Props[i].Size * 0.42f + 0.16f, 1);
            foreach (Brazier b in fires) Push(new Vector2(b.X, b.Z), 0.95f, 1);
            // The player walks through a crowd that steps aside.
            if (Now.Playing) Push(Now.Player, 0.8f, 1);
            if (Now.Diameter < 0.8f || BallSpeed.magnitude < 0.6f) Push(Now.Ball, Mathf.Sqrt(Now.Diameter * 0.5f) + 0.25f, 1);
            for (int i = 0; i < hired; i++) if (crew[i] != self && !crew[i].Gone && !self.IsWith(crew[i]) && !crew[i].IsWith(self))
            {
                Push(crew[i].At, 0.44f, 0.5f);
                Vector3 ball = crew[i].Rolling;
                if (ball.z > 0) Push(new Vector2(ball.x, ball.y), ball.z + 0.24f, 1);
            }
            return at;

            void Push(Vector2 centre, float radius, float part)
            {
                Vector2 off = at - centre;
                float d = off.magnitude;
                if (d < radius && d > 0.001f) at += off / d * ((radius - d) * part * share);
            }
        }

        public void Puff(int count, Vector3 at, float radius, Vector3 push, float spread, float size, float life)
        {
            if ((at - Now.Eye).sqrMagnitude < 2500) snow.Burst(count, at, radius, push, spread, size, life, new Color(0.88f, 0.93f, 1, 0.55f));
        }

        public void Mist(Vector3 at, Vector3 speed)
        {
            if ((at - Now.Eye).sqrMagnitude < 200) mist.Burst(3, at, 0.02f, speed, 0.08f, 0.13f, 1.3f, new Color(0.8f, 0.88f, 1, 0.16f));
        }

        /// <summary>A quiet sound, dropped when the gnome is far away or the others are already noisy.</summary>
        public void Say(string sound, Vector3 at, float loud, float pitch, float reach)
        {
            if ((at - Now.Eye).magnitude > Mathf.Min(reach, Hearing) || voices < 1) return;
            voices--;
            Sound.PlayAt(sound, at, loud, pitch, 2.5f, 0.07f);
        }

        /// <summary>Lets go of a thing for good. It is switched off once it has gone. Thin is the axis that ends up vertical, if only one will do.</summary>
        public void Toss(Transform thing, Vector3 speed, float seconds, Vector3 thin = default)
        {
            thing.SetParent(transform, true);
            loose.Add(new Loose { Thing = thing, Speed = speed, Spin = Random.insideUnitSphere * 260, Left = seconds, Size = thing.localScale, Thin = thin });
        }

        // ---- Events ----

        void Celebrate()
        {
            if (CongaLeft > 0) return;
            for (int i = 0; i < hired; i++)
            {
                if (crew[i].Gone) continue;
                Gnome friend = null;
                if (i % 2 == 0 && i + 1 < hired && Random.value < 0.55f)
                    for (int k = i + 1; k < hired; k += 2)
                        if (!crew[k].Gone && (crew[k].At - crew[i].At).magnitude < 3.2f) { friend = crew[k]; break; }
                crew[i].Cheer(friend);
                if (friend != null) friend.Cheer(crew[i]);
            }
        }

        void StartConga(float seconds)
        {
            CongaLeft = Mathf.Max(CongaLeft, seconds);
            congaAge = 0;
            var line = new List<Gnome>();
            for (int i = 0; i < hired; i++) if (!crew[i].Gone) line.Add(crew[i]);
            // The middle of the line forms in front of the player.
            congaAngle = Mathf.Atan2(Now.Player.x, Now.Player.y) + line.Count * 0.3f / CongaRadius;
            // Everyone joins where they already are, more or less.
            line.Sort((a, b) => Behind(a).CompareTo(Behind(b)));
            for (int i = 0; i < line.Count; i++) line[i].JoinConga(i);

            // The circle is cut opposite the middle of the line, so that nobody has to run all the way round.
            float Behind(Gnome g) { return Mathf.Repeat(congaAngle - line.Count * 0.3f / CongaRadius - Mathf.Atan2(g.At.x, g.At.y) + Mathf.PI, Mathf.PI * 2); }
        }

        /// <summary>A heavy blow lifts everyone nearby off their feet.</summary>
        void Shock(Vector2 at, float reach)
        {
            for (int i = 0; i < hired; i++)
            {
                float gap = (crew[i].At - at).magnitude;
                if (!crew[i].Gone && gap < reach) crew[i].Startle(1 - gap / reach);
            }
        }

        // ---- Every frame ----

        public void Tick(Frame f)
        {
            Now = f;
            float dt = f.Dt;
            if (dt <= 0) return;
            frame++;
            voices = Mathf.Min(4, voices + dt * 7);
            if (CongaLeft > 0) CongaLeft -= dt;
            congaAge += dt;
            congaAngle += CongaSpeed / CongaRadius * dt;
            CongaBeat += dt * 2.5f;

            Staff();
            foreach (Crate c in crates) if (c.Busy) Deliver(c, dt);
            for (int i = 0; i < crew.Count; i++)
            {
                Gnome g = crew[i];
                if (g.Gone) continue;
                float far = (g.Body.Root.position - f.Eye).magnitude;
                bool seen = far < Seen;
                if (g.Body.Root.gameObject.activeSelf != seen) g.Body.Root.gameObject.SetActive(seen);
                if (!seen) continue;
                g.Body.SetNear(far < Detailed);
                owed[i] += dt;
                // Far away a third of the frames is enough.
                if (far > Coarse && (frame + i) % 3 != 0) continue;
                g.Tick(Mathf.Min(owed[i], 0.1f));
                owed[i] = 0;
            }
            foreach (Stand s in stands) Place(s, dt);
            Chart(dt);
            for (int i = loose.Count - 1; i >= 0; i--) if (!Fall(loose[i], dt)) { End(loose[i]); loose.RemoveAt(i); }
        }

        /// <summary>Compares the crew with the contract. New ones are delivered one crate after the other.</summary>
        void Staff()
        {
            int want = Wanted;
            while (hired < want) { crew[hired].Hide(); owed[hired] = 0; coming.Enqueue(hired++); }
            if (hired > want)
            {
                coming.Clear();
                foreach (Crate c in crates) if (c.Busy && !c.Hire.Gone) c.Busy = false;
                for (int i = want; i < hired; i++) if (!crew[i].Gone) crew[i].Leave();
                hired = want;
            }
            nextCrate -= Now.Dt;
            if (coming.Count == 0 || nextCrate > 0) return;
            Crate free = null;
            foreach (Crate c in crates) if (!c.Busy && !c.Root.gameObject.activeSelf) free = c;
            if (free == null)
            {
                if (crates.Count >= 4) return;
                free = NewCrate();
            }
            nextCrate = 0.75f;
            Gnome hire = crew[coming.Dequeue()];
            float angle = Mathf.Atan2(Now.Player.x, Now.Player.y) * Mathf.Rad2Deg;
            free.Hire = hire;
            free.At = FreeSpot(6, 10.5f, angle, 32);
            free.Yaw = Random.Range(0, 360);
            free.Y = Random.Range(13, 17); free.Speed = 4;
            free.Busy = true; free.Landed = false;
            free.Knocks = Random.Range(2, 4); free.Wait = 0.35f;
            free.Squash = new Spring { Value = 1 };
            free.TiltX = new Spring { Value = Random.Range(-14, 14) }; free.TiltZ = new Spring { Value = Random.Range(-14, 14) };
            for (int i = 0; i < 5; i++) SetPanel(free, i);
            free.Root.gameObject.SetActive(true);
        }

        Crate NewCrate()
        {
            var c = new Crate { Root = Kit.Group("Hiring crate", transform) };
            for (int i = 0; i < 5; i++) c.Panels[i] = Kit.Make("Panel", GnomeParts.CratePanel(i), c.Root);
            crates.Add(c);
            return c;
        }

        static void SetPanel(Crate c, int i)
        {
            Transform p = c.Panels[i];
            p.gameObject.SetActive(true);
            p.SetParent(c.Root, false);
            Quaternion q = Quaternion.Euler(0, i * 90, 0);
            p.localPosition = i < 4 ? q * new Vector3(0, 0, 0.43f) : new Vector3(0, 0.97f, 0.44f);
            p.localRotation = i < 4 ? q : Quaternion.Euler(-90, 0, 0);
            p.localScale = Vector3.one;
        }

        /// <summary>A crate falls from the sky, something inside knocks, and the walls fly off.</summary>
        void Deliver(Crate c, float dt)
        {
            if (!c.Landed)
            {
                c.Speed += 16 * dt;
                c.Y -= c.Speed * dt;
                if (c.Y <= 0)
                {
                    c.Y = c.Speed = 0; c.Landed = true;
                    c.Squash.Velocity = -7; c.TiltX.Velocity = Random.Range(-160, 160); c.TiltZ.Velocity = Random.Range(-160, 160);
                    var at = new Vector3(c.At.x, 0.1f, c.At.y);
                    Say("Slam", at, 0.35f, 1.3f, Hearing);
                    for (int i = 0; i < 18; i++)
                    {
                        Vector3 way = Quaternion.Euler(0, i * 20, 0) * Vector3.forward;
                        Puff(2, at + way * 0.5f, 0.08f, way * 2.6f + Vector3.up * 0.8f, 0.5f, 0.34f, 0.9f);
                    }
                    Shock(c.At, 3.5f);
                }
            }
            else
            {
                c.Speed += 16 * dt;
                c.Y = Mathf.Max(0, c.Y - c.Speed * dt);
                c.Wait -= dt;
                if (c.Wait < 0)
                {
                    if (c.Knocks-- > 0)
                    {
                        // Let me out.
                        c.Wait = Random.Range(0.22f, 0.4f);
                        c.TiltX.Velocity += Random.Range(190, 330) * (Random.value < 0.5f ? -1 : 1);
                        c.TiltZ.Velocity += Random.Range(190, 330) * (Random.value < 0.5f ? -1 : 1);
                        c.Squash.Velocity += 4;
                        c.Speed = -1.5f;
                        Say("Wood", new Vector3(c.At.x, 0.5f, c.At.y), 0.22f, 1.1f, Hearing);
                    }
                    else { Burst(c); return; }
                }
            }
            float s = c.Squash.To(c.Knocks < 0 ? 0.8f : 1, 4, 0.25f, dt);
            c.Root.localPosition = new Vector3(c.At.x, c.Y, c.At.y);
            c.Root.localRotation = Quaternion.Euler(c.TiltX.To(0, 3.5f, c.Landed ? 0.22f : 0.05f, dt), c.Yaw, c.TiltZ.To(0, 3.5f, c.Landed ? 0.22f : 0.05f, dt));
            c.Root.localScale = new Vector3(2 - s, s, 2 - s) * (c.Landed ? 1 : 0.98f);
        }

        void Burst(Crate c)
        {
            c.Busy = false;
            var at = new Vector3(c.At.x, 0.4f, c.At.y);
            for (int i = 0; i < 5; i++)
            {
                Vector3 way = i < 4 ? c.Panels[i].forward * Random.Range(2.2f, 3.4f) + Vector3.up * Random.Range(1.4f, 2.4f) : Vector3.up * 5 + Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward * 2.3f;
                Toss(c.Panels[i], way, Random.Range(1.6f, 2.3f), Vector3.forward);
                // Walls fall outwards, the lid tumbles.
                loose[loose.Count - 1].Spin = i < 4 ? c.Panels[i].right * Random.Range(150, 260) : Random.insideUnitSphere * 420;
            }
            c.Root.gameObject.SetActive(false);
            Puff(22, at, 0.4f, Vector3.up * 1.4f, 2, 0.32f, 0.9f);
            Say("Wood", at, 0.35f, 0.8f, Hearing);
            Say("Burst", at, 0.12f, 1.3f, Hearing);
            Vector2 to = Now.Player - c.At;
            c.Hire.PopOut(c.At, Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg);
        }

        static bool Fall(Loose l, float dt)
        {
            l.Left -= dt;
            l.Speed += Vector3.down * 11 * dt;
            Vector3 p = l.Thing.position + l.Speed * dt;
            if (p.y < 0.05f)
            {
                p.y = 0.05f;
                l.Speed = new Vector3(l.Speed.x * 0.45f, l.Speed.y < -1 ? -l.Speed.y * 0.32f : 0, l.Speed.z * 0.45f);
                l.Spin *= 0.4f;
            }
            l.Thing.position = p;
            l.Thing.Rotate(l.Spin * dt, Space.World);
            // On the ground things settle onto the nearest flat side.
            if (p.y < 0.07f)
            {
                Vector3 up = l.Thin == Vector3.zero ? Flattest(l.Thing) : l.Thing.TransformDirection(l.Thin);
                if (up.y < 0) up = -up;
                l.Thing.rotation = Quaternion.Slerp(l.Thing.rotation, Quaternion.FromToRotation(up, Vector3.up) * l.Thing.rotation, Kit.Damp(9, dt));
            }
            if (l.Left < 0.35f) l.Thing.localScale = l.Size * Kit.Smooth(l.Left / 0.35f);
            return l.Left > 0;
        }

        /// <summary>The axis of a thing that points up the most.</summary>
        static Vector3 Flattest(Transform t)
        {
            Vector3 best = t.up;
            float most = -1;
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = i == 0 ? t.right : i == 1 ? t.up : t.forward;
                if (Mathf.Abs(a.y) <= most) continue;
                most = Mathf.Abs(a.y);
                best = a.y < 0 ? -a : a;
            }
            return best;
        }

        static void End(Loose l)
        {
            l.Thing.gameObject.SetActive(false);
            l.Thing.localScale = l.Size;
        }

        void Place(Stand s, float dt)
        {
            bool covered = (s.At - Now.Ball).magnitude < Mathf.Sqrt(Now.Diameter * 0.6f) + s.Radius * 0.6f && Now.Diameter > 0.8f;
            if (covered && s.FlatFor <= 0 && s.Size.Value > 0.5f)
            {
                var at = new Vector3(s.At.x, 0.2f, s.At.y);
                Puff(14, at, 0.4f, Vector3.up, 1.6f, 0.3f, 0.8f);
                Say("Wood", at, 0.3f, 0.7f, Hearing);
            }
            if (covered) s.FlatFor = 1.6f;
            else if (s.FlatFor > 0)
            {
                s.FlatFor -= dt;
                if (s.FlatFor <= 0) Say("Spring", new Vector3(s.At.x, 0.4f, s.At.y), 0.16f, 0.9f, 20);
            }
            bool flat = s.FlatFor > 0;
            float size = Mathf.Max(0, s.Size.To(s.Wanted() ? 1 : 0, 2.6f, 0.45f, dt)), h = Mathf.Max(0.04f, s.Height.To(flat ? 0.05f : 1, flat ? 9 : 2.6f, flat ? 1 : 0.24f, dt));
            bool shown = size > 0.01f;
            if (s.Thing.gameObject.activeSelf != shown) s.Thing.gameObject.SetActive(shown);
            float wide = 1 + (1 - Mathf.Min(1, h)) * 0.25f;
            s.Thing.localScale = new Vector3(wide, h, wide) * size;
        }

        /// <summary>One sheet of the flip chart goes over the top in each round of the meeting.</summary>
        void Chart(float dt)
        {
            float before = Meeting;
            Meeting += dt;
            float beat = Meeting % MeetingRound;
            if (beat > 10.7f && before % MeetingRound <= 10.7f && hired > 6) Say("Paper", easel.position + Vector3.up, 0.2f, 0.9f, 20);
            if (beat < before % MeetingRound) { topSheet = 1 - topSheet; flip = 0; }
            flip = Kit.Smooth(Kit.Part(beat, 10.7f, 11.5f));
            float flutter = 1 + Mathf.Sin(Meeting * 3.1f);
            sheets[topSheet].localRotation = Quaternion.Euler(-7 - flutter - flip * 168, 0, 0);
            sheets[topSheet].localPosition = new Vector3(0, 1.375f + flip * 0.045f, 0.042f - flip * 0.11f);
            sheets[1 - topSheet].localRotation = Quaternion.Euler(-7, 0, 0);
            sheets[1 - topSheet].localPosition = new Vector3(0, 1.375f, 0.014f);
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        // ---- For the demo ----

        public Transform DebugRoot(int i) { return crew[i].Body.Root; }
        public void DebugStand(int i, Vector2 at, float yaw) { crew[i].DebugWait(at, yaw); }
        public void DebugWalk(int i, Vector2 from, Vector2 to, float pace) { crew[i].DebugWalk(from, to, pace); }
        public Vector3 DebugCrate() { return new Vector3(crates[0].At.x, 0, crates[0].At.y); }
        public void DebugConga() { StartConga(12); }
#endif
    }
}
