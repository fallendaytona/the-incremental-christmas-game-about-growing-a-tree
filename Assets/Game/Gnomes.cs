using System;
using System.Collections.Generic;
using UnityEngine;
using ChristmasTree.Core;
using Random = UnityEngine.Random;

namespace ChristmasTree
{
    /// <summary>
    /// Seasonal gnome workers. Decoration: they never block anything and never change the rules.
    /// This part hires them, keeps them out of each other's way and owns the things they share.
    /// </summary>
    public partial class Gnomes : MonoBehaviour
    {
        /// <summary>Seconds until a meeting starts again from the top, and the speed of a conga line.</summary>
        public const float MeetingRound = 12.5f, CongaPace = 0.95f;

        /// <summary>How many there are, each with a name of their own.</summary>
        public const int Most = 28;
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
        /// <summary>Of the ball as it is seen, because the rules stand still during a showcase and in the wardrobe.</summary>
        public Vector2 BallSpeed { get; private set; }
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
        bool rehearsing;
        readonly Queue<int> coming = new Queue<int>();
        float nextCrate, voices, congaAngle, congaAge, flip;
        int topSheet;
        readonly List<Crate> crates = new List<Crate>();
        readonly List<Loose> loose = new List<Loose>();
        readonly List<Stand> stands = new List<Stand>();
        readonly List<int> solid = new List<int>(), yardProps = new List<int>();
        /// <summary>Numbers of the fires in the yard, those that stand still first. They move and go out, so nothing else is kept.</summary>
        readonly List<int> fires = new List<int>();
        /// <summary>Numbers of the props that were kicked or shoved hard enough to hurt.</summary>
        readonly List<int> flying = new List<int>();
        /// <summary>The line said last, by topic or list of lines.</summary>
        readonly Dictionary<object, int> lastLine = new Dictionary<object, int>();
        GnomeScene[] scenes;
        GnomeScene scene;
        float quiet, shouts, nextLine;
        Vector2 playerWas, ballWas;
        public Vector2 PlayerSpeed { get; private set; }
        readonly Vector2[] puddles = new Vector2[3];
        Transform easel;
        readonly Transform[] sheets = new Transform[2], supplies = new Transform[2];
        ParticleSystem snow, mist, sparks;

        // ---- Setting up ----

        /// <summary>Number of the last scene, the party under the finished tree. 0 is the arrival, the others belong to the tiers of the contract.</summary>
        public const int Finale = 5;

        /// <summary>The app shows View while a scene is on, and may end it early.</summary>
        public bool Acting { get { return scene.On; } }
        /// <summary>Whether a crate with a new gnome is on its way.</summary>
        public bool Delivering { get { return coming.Count > 0 || crates.Exists(c => c.Busy); } }
        public Pose View { get { return scene.View; } }
        public float ViewFov { get { return scene.Fov; } }
        /// <summary>New gnomes wait while the player is looking at something else.</summary>
        public bool Hold;
        /// <summary>Whether the camera of that scene may shake.</summary>
        public bool Shaking = true;

        public void StartScene(int number)
        {
            ClearYard();
            hired = Wanted;
            ChangeClothes(1);
            scene = scenes[number];
            scene.Start(crew.GetRange(0, Mathf.Clamp(hired, scene.Least, scene.Most)));
        }

        /// <summary>Also called when the player skips the scene: whoever was still acting is simply at work.</summary>
        public void EndScene()
        {
            // Cut short: the crate walls must not go on falling.
            if (Acting) ClearLoose();
            scene.Stop();
            for (int i = 0; i < hired; i++) if (crew[i].Gone || crew[i].Acting) crew[i].StartWorking(Station(i), Random.Range(0, 360));
            // Those who only came for the scene go home.
            for (int i = hired; i < crew.Count; i++) if (!crew[i].Gone) crew[i].Hide();
        }

        /// <summary>A gnome says a line. The app shows it as a bubble above the head.</summary>
        public event Action<Transform, string> Spoke;

        public void Build()
        {
            snow = Kit.Particles("Gnome snow", transform, Kit.Soft, 700, 0.6f, 1.2f);
            mist = Kit.Particles("Gnome breath", transform, Kit.Soft, 120, 0, 1.5f);
            sparks = Kit.Particles("Gnome sparks", transform, Kit.Glow, 120, 0.5f, 1);
            // Everything is made behind the title screen, so that hiring never makes the game stumble.
            GnomeParts.Warm();
            while (crew.Count < Most) Recruit();
            scenes = Scenes();
            scene = scenes[0];
        }

        /// <summary>
        /// Plays the arrival and some working hours at high speed, unseen and unheard, behind the title screen.
        /// Whatever a gnome does for the first time costs a few milliseconds; that must not happen in the middle of play.
        /// </summary>
        void Rehearse()
        {
            rehearsing = true;
            Now = Known(new Frame { Player = new Vector2(0, -9), Eye = new Vector3(0, 2, -9), Playing = true });
            playerWas = Now.Player;
            Frame f = Now;
            f.Dt = 0.05f;
            hired = Most;
            scene = scenes[0];
            scene.Start(crew.GetRange(0, scene.Most));
            for (int i = 0; i < 320 && Acting; i++) Tick(f);
            ClearYard();
            // The last one comes by crate.
            hired = Most - 1;
            for (int i = 0; i < hired; i++) crew[i].StartWorking(Station(i), 0);
            for (int i = 0; i < 260; i++)
            {
                if (i == 60) { crew[0].Struck(new Vector3(3, 3, 2)); crew[1].Cheer(crew[2]); crew[2].Cheer(crew[1]); crew[3].Tend(fires[0]); }
                if (i == 200) StartConga(2);
                if (i == 250) crew[5].Leave();
                Tick(f);
            }
            rehearsing = false;
        }

        public void Bind(Game g)
        {
            game = g;
            if (easel == null) { Furnish(); Rehearse(); }
            ClearYard();
            hired = Wanted;
            Now = Known(new Frame { Ball = new Vector2(g.S.BallX, g.S.BallZ), Player = new Vector2(g.S.PlayerX, g.S.PlayerZ), Diameter = g.S.BallDiameter, HasBall = g.S.HasBall });
            playerWas = Now.Player;
            PlayerSpeed = BallSpeed = Vector2.zero;
            ballWas = Now.Ball;
            for (Look k = Look.GnomeClothes; k <= Look.GnomeAntics; k++) worn[(int)k] = game.S.Worn[(int)k];
            // Without a cloud: they came to work like this.
            undressed = 0;
            dressedBefore = true;
            for (int i = 0; i < hired; i++) crew[i].StartWorking(Station(i), Random.Range(0, 360));
            foreach (Stand s in stands) { s.FlatFor = 0; s.Size.Value = s.Wanted() ? 1 : 0; s.Height.Value = 1; s.Size.Velocity = s.Height.Velocity = 0; Place(s, 0); }

            g.Kicked += Booted;
            g.Bumped += who => { if (who >= 0 && who < hired) crew[who].Nudged(); };
            g.Deposited += _ => Celebrate();
            g.MilestoneReached += _ => StartConga(14);
            g.Won += () => StartConga(26);
            g.Shoved += (i, speed) => { if (speed > 2 && flying.Count < 24 && !flying.Contains(i)) flying.Add(i); };
            g.Absorbed += i => { if (g.Props[i].Size > 2) Shock(new Vector2(g.Props[i].X, g.Props[i].Z), g.Props[i].Size * 5); };
            g.Blocked += i => { if (g.S.BallDiameter > 1.5f) Shock(new Vector2(g.Props[i].X, g.Props[i].Z), g.S.BallDiameter * 4); };
        }

        /// <summary>Nobody, nothing in the air and nothing under way.</summary>
        void ClearYard()
        {
            scene.Stop();
            ClearLoose();
            foreach (Crate c in crates) { c.Busy = false; c.Hire = null; c.Root.gameObject.SetActive(false); }
            coming.Clear();
            flying.Clear();
            snow.Clear(); mist.Clear(); sparks.Clear();
            CongaLeft = Meeting = flip = nextCrate = quiet = 0;
            nextLine = 6;
            nextShow = 8;
            crouched = jumpWait = witnessIn = 0;
            script = null;
            witness = null;
            later.Clear();
            Model(false);
            foreach (Gnome n in crew) n.Hide();
            Array.Clear(owed, 0, Most);
        }

        void ClearLoose()
        {
            foreach (Loose l in loose) End(l);
            loose.Clear();
        }

        /// <summary>Without a ball its place means nothing. A ball far away without size bothers nobody.</summary>
        static Frame Known(Frame f)
        {
            if (!f.HasBall) { f.Ball = Vector2.one * 9999; f.Diameter = 0; }
            return f;
        }

        /// <summary>The first contract brings a whole team.</summary>
        int Wanted { get { int level = rehearsing ? Most : game.Level(Upgrade.Gnomes); return level == 0 ? 0 : Mathf.Min(Most, Mathf.RoundToInt(4 + level * 1.2f)); } }

        /// <summary>From growl to squeak, evenly spread, and never close to the one hired just before.</summary>
        public static float PitchOf(int n) { return 0.7f * Mathf.Pow(1.5f / 0.7f, Mathf.Repeat(n * 0.618034f + 0.35f, 1)); }

        /// <summary>Builds the next gnome of the roster. The same one looks the same in every game.</summary>
        void Recruit()
        {
            int n = crew.Count;
            var random = new System.Random(n * 7919 + 11);
            Func<float, float, float> between = (a, b) => a + (b - a) * (float)random.NextDouble();
            GnomeJob job = Roster[n];
            var look = new GnomeBody.Traits
            {
                // The deep voices belong to the big ones.
                Size = Mathf.Lerp(1.12f, 0.86f, Mathf.InverseLerp(0.7f, 1.5f, PitchOf(n))) + between(-0.015f, 0.015f), Girth = between(0.9f, 1.14f), Stride = between(0.85f, 1.15f), Pace = between(0.86f, 1.15f), Nerve = between(0, 1),
                Coat = n % 5, Vest = random.Next(4) == 0 ? 1 : 0, Hat = (n * 5 + n / 6) % 6, Beard = (n * 2 + n / 5) % 5, BeardShape = (n + n / 3) % 3,
                Boots = random.Next(4), Skin = random.Next(3),
                // 1 glasses, 2 headset, 3 hard hat, 4 tie.
                Extra = job == GnomeJob.Boss ? 4 : job == GnomeJob.LadderFront || job == GnomeJob.LadderBack ? 3 : job == GnomeJob.Speaker ? 2 : job == GnomeJob.Sceptic ? 1 : random.Next(4)
            };
            // A tie needs a beard that does not hide it.
            if (look.Extra == 4) look.BeardShape = 1;
            int same = 0;
            for (int k = 0; k < n; k++) if (Roster[k] == job) same++;
            var gnome = new Gnome(this, new GnomeBody(transform, look, n + 1), job, n + 1, GnomeLines.Names[n], PitchOf(n)) { Post = same };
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
            for (int i = 0; i < game.Braziers.Length; i++) if (game.Braziers[i].Distance < Tuning.RingOuter[0]) fires.Add(i);
            fires.Sort((a, b) => game.Braziers[a].Swing.CompareTo(game.Braziers[b].Swing));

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
        public int FireOf(int post) { return fires[post % fires.Count]; }
        public Vector2 FireAt(int fire) { Brazier b = game.Braziers[fire]; return new Vector2(b.X, b.Z); }
        /// <summary>Seconds until a fire burns again, 0 while it burns.</summary>
        public float FireOut(int fire) { return game.Braziers[fire].Out; }

        /// <summary>The way out of the path of a patrolling fire, or zero.</summary>
        public Vector2 GiveWay(Vector2 at)
        {
            foreach (int i in fires)
            {
                Brazier b = game.Braziers[i];
                if (b.Swing == 0) continue;
                var now = new Vector2(b.X, b.Z);
                if ((at - now).sqrMagnitude > 9) continue;
                b.MoveTo(game.S.PlaySeconds + 0.7f);
                Vector2 way = new Vector2(b.X, b.Z) - now, off = at - now;
                if (Vector2.Dot(way, off) <= 0 || (at - new Vector2(b.X, b.Z)).magnitude > 1.7f) continue;
                Vector2 side = new Vector2(way.y, -way.x).normalized;
                return Vector2.Dot(side, off) < 0 ? -side : side;
            }
            return Vector2.zero;
        }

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
            foreach (int i in fires)
            {
                Brazier b = game.Braziers[i];
                if (!b.Burning) continue;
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
            foreach (int i in fires) if ((at - FireAt(i)).magnitude < 2.7f + room) return false;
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
                case GnomeJob.Warmer: return FireAt(FireOf(g.Post)) + new Vector2(Mathf.Sin(i * 2.1f), Mathf.Cos(i * 2.1f)) * 1.9f;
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
                if (Mathf.Min(Mathf.Abs(at.x), Mathf.Abs(at.y)) > 1.9f && IsFree(at, room) && !Patrolled(at)) return at;
            }
            float b = angle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(b), Mathf.Cos(b)) * radius;
        }

        /// <summary>
        /// The direction from the tree in which there is most room for a scene between two distances.
        /// Across points to the side on which the camera has a free view.
        /// </summary>
        public Vector3 Stage(float from, float to, out Vector3 across)
        {
            Vector2 best = Vector2.down, side = Vector2.right;
            float least = float.MaxValue;
            for (int k = 0; k < 96; k++)
            {
                float a = k / 2 * Mathf.PI / 24, crowd = 0;
                Vector2 way = new Vector2(Mathf.Sin(a), Mathf.Cos(a)), aside = new Vector2(way.y, -way.x) * (k % 2 * 2 - 1);
                foreach (int i in yardProps) if (game.Props[i].Present) Count(new Vector2(game.Props[i].X, game.Props[i].Z), game.Props[i].Size * 0.5f, game.Props[i].Size * game.Props[i].Size);
                foreach (int i in fires) Count(FireAt(i), 1, 20);
                foreach (Stand s in stands) Count(s.At, s.Radius, 10);
                Count(Now.Ball, Now.Diameter * 0.5f, 30);
                // The sign with the rules and the first lamp on each avenue never move.
                Count(new Vector2(3.9f, -4.6f), 1, 10);
                for (int i = 0; i < 4; i++) { float turn = i * Mathf.PI / 2, x = i % 2 == 0 ? -2.67f : 2.67f; Count(new Vector2(Mathf.Cos(turn) * x + Mathf.Sin(turn) * 9, Mathf.Cos(turn) * 9 - Mathf.Sin(turn) * x), 0.3f, 10); }
                if (crowd < least) { least = crowd; best = way; side = aside; }

                void Count(Vector2 at, float radius, float weight)
                {
                    float along = Mathf.Clamp(Vector2.Dot(at, way), from - 1, to), gap = (at - way * along).magnitude - radius;
                    crowd += weight * Mathf.Clamp01(1 - (gap - 1) / 1.8f);
                    crowd += weight * Mathf.Clamp01(1 - ((at - way * (to - 1.5f) - aside * 2).magnitude - radius - 0.6f) / 1.4f);
                }
            }
            across = new Vector3(side.x, 0, side.y);
            return new Vector3(best.x, 0, best.y);
        }

        /// <summary>Whether a fire comes past here on its round.</summary>
        bool Patrolled(Vector2 at)
        {
            foreach (int i in fires)
            {
                Brazier b = game.Braziers[i];
                float turn = Mathf.DeltaAngle(b.Angle * Mathf.Rad2Deg, Mathf.Atan2(at.y, at.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                if (b.Swing > 0 && Mathf.Abs(at.magnitude - b.Distance) < 2 && Mathf.Abs(turn) < b.Swing + 0.2f) return true;
            }
            return false;
        }

        /// <summary>Bends the way around the basin, big things, the ball, the player and other gnomes.</summary>
        public Vector2 Steer(Gnome self, Vector2 want, Vector2 goal)
        {
            float speed = want.magnitude, far = (goal - self.At).magnitude;
            if (speed < 0.01f) return want;
            Vector2 at = self.At, way = want / speed, turn = Vector2.zero;
            Around(Vector2.zero, Tuning.BasinRadius + 0.3f, 0.9f);
            foreach (int i in solid) if (game.Props[i].Present) Around(new Vector2(game.Props[i].X, game.Props[i].Z), game.Props[i].Size * 0.45f, 0.6f);
            foreach (int i in fires) Around(FireAt(i), 0.75f, 0.6f);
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
            foreach (int i in fires) Push(FireAt(i), 0.95f, 1);
            if (Now.Making > 0) Push(Now.MakingAt, 0.9f, 1);
            // Gnomes are solid. They give way, but in their own time.
            if (Now.Playing) Push(Now.Player, 0.62f, 0.12f);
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
            if (posing) { snow.Burst(count, onStage.MultiplyPoint3x4(at), radius * Small, push * Small, spread * Small, size * Small, life, new Color(0.88f, 0.93f, 1, 0.55f)); return; }
            if ((at - Now.Eye).sqrMagnitude < 2500) snow.Burst(count, at, radius, push, spread, size, life, new Color(0.88f, 0.93f, 1, 0.55f));
        }

        /// <summary>What a thrown gnome bounces off: basin, ice wall, big things, the ball and other gnomes.</summary>
        public void Collide(Rigid r, Gnome self)
        {
            const float room = 0.26f;
            Vector2 at = new Vector2(r.Centre.x, r.Centre.z);
            float wall = Tuning.RingOuter[game.OpenRing] - 0.6f;
            if (at.magnitude > wall) Hit(at.normalized * (wall + 100), 100, 0.4f);
            if (r.Centre.y < 0.8f) Hit(Vector2.zero, Tuning.BasinRadius + room, 0.4f);
            foreach (int i in solid)
            {
                Prop p = game.Props[i];
                if (p.Present && r.Centre.y < p.Size * 0.9f) Hit(new Vector2(p.X, p.Z), p.Size * 0.42f + room, 0.35f);
            }
            for (int i = 0; i < hired; i++)
            {
                Gnome g = crew[i];
                if (g == self || g.Gone || (g.At - at).sqrMagnitude > 1) continue;
                Vector3 other = g.Body.Thrown ? g.Body.Flight.Centre : new Vector3(g.At.x, 0.4f, g.At.y), off = r.Centre - other;
                float d = off.magnitude;
                if (d > 0.46f || d < 0.001f) continue;
                off /= d;
                r.Centre += off * (0.46f - d) * 0.4f;
                float into = -Vector3.Dot(r.Speed, off);
                if (into <= 0) continue;
                r.Speed += off * into * 0.8f;
                // Skittles.
                if (into > 2) g.Struck(-off * into * 0.8f);
            }
            if (Now.Playing && Now.Eye.y < 4) Hit(Now.Player, 0.25f + room, 0.2f);
            if (Now.Diameter < 0.4f) return;
            Vector3 gap = r.Centre - Ball3;
            float reach = Now.Diameter * 0.5f + room, far = gap.magnitude;
            if (far > reach || far < 0.001f) return;
            // A big ball meets a gnome from above; it is shoved ahead, not into the ground.
            Vector3 n = gap / far;
            n = new Vector3(n.x, Mathf.Max(0.12f, n.y), n.z).normalized;
            r.Centre += n * (reach - far) * 0.5f;
            float push = Vector3.Dot(new Vector3(BallSpeed.x, 0, BallSpeed.y) - r.Speed, n);
            if (push > 0) r.Speed += n * push * 1.15f;

            void Hit(Vector2 centre, float radius, float bounce)
            {
                Vector2 off = new Vector2(r.Centre.x, r.Centre.z) - centre;
                float d = off.magnitude;
                // The wall is a circle seen from the inside: its centre lies far behind it.
                if (d >= radius || d < 0.001f) return;
                off /= d;
                r.Centre += new Vector3(off.x, 0, off.y) * (radius - d);
                float into = -(r.Speed.x * off.x + r.Speed.z * off.y);
                if (into > 0) r.Speed += new Vector3(off.x, 0, off.y) * into * (1 + bounce);
            }
        }

        /// <summary>Props on the move bowl gnomes over; small ones only make them jump.</summary>
        void Skittles()
        {
            for (int k = flying.Count - 1; k >= 0; k--)
            {
                Prop p = game.Props[flying[k]];
                var speed = new Vector2(p.SpeedX, p.SpeedZ);
                if (!p.Present || speed.magnitude < 1.6f) { flying.RemoveAt(k); continue; }
                for (int i = 0; i < hired; i++)
                {
                    Vector2 off = crew[i].At - new Vector2(p.X, p.Z);
                    if (crew[i].Gone || off.magnitude > p.Size * 0.5f + 0.24f || Vector2.Dot(off, speed) <= 0) continue;
                    if (p.Size < 0.4f) crew[i].Startle(0.2f);
                    else crew[i].Struck(new Vector3(speed.x, 1.5f + speed.magnitude * 0.25f, speed.y) * Mathf.Min(1, 0.5f + p.Size * 0.4f), GnomeLines.Hit);
                }
            }
        }

        /// <summary>A doused fire is somebody's job. If that somebody is chased away, it becomes somebody else's.</summary>
        void TendFires()
        {
            foreach (int fire in fires)
            {
                float left = game.Braziers[fire].Out;
                if (left < 4 || left > Tuning.DousedSeconds - 2.5f) continue;
                Gnome best = null;
                bool tended = false;
                for (int i = 0; i < hired; i++)
                {
                    if (crew[i].Tending == fire) tended = true;
                    if (crew[i].CanTend && (best == null || Far(crew[i]) < Far(best))) best = crew[i];
                }
                if (!tended && best != null) best.Tend(fire);

                float Far(Gnome g) { return (g.At - FireAt(fire)).sqrMagnitude; }
            }
        }

        // ---- Voices ----

        /// <summary>
        /// Says a line about this if anybody can hear it. Shouts may overlap, everything else waits for its turn.
        /// The line may name a colleague: the one involved, or somebody who is near. False if it was not the moment.
        /// </summary>
        public bool Speak(Gnome who, Topic topic, Gnome about = null, bool shout = false)
        {
            if (!Heard(who, shout)) return false;
            Gnome other = about != null && about != who && !about.Gone ? about : who.Alone ? crew[Random.Range(0, Most)] : Near(who, 8, g => true);
            int n = Pick(topic, topic.Count, k => other != null || !GnomeLines.HasName(topic[k]));
            if (other == null && GnomeLines.HasName(topic[n])) return false;
            Utter(who, topic.Sound, topic[n], other, topic.Swears(n), shout);
            return true;
        }

        bool Heard(Gnome who, bool shout) { return (MouthOf(who) - Now.Eye).magnitude <= (Acting ? 60 : 15) && (shout ? shouts >= 1 : quiet <= 0); }

        /// <summary>Any of the lines that will do, but not the same twice in a row.</summary>
        int Pick(object list, int count, Func<int, bool> fits)
        {
            int last, n = Random.Range(0, count);
            if (!lastLine.TryGetValue(list, out last)) last = -1;
            for (int k = 0; k < count && (n == last || !fits(n)); k++) n = (n + 1) % count;
            return lastLine[list] = n;
        }

        /// <summary>The voice says made-up words, but the name in the line can be made out. The bubble has all of it.</summary>
        void Utter(Gnome who, string sound, string line, Gnome about, bool swears, bool shout)
        {
            if (shout) shouts--;
            int name = line.IndexOf("{0}", StringComparison.Ordinal);
            if (name >= 0) line = GnomeLines.Fill(line, Lang.T(about.Name));
            // Outside of scenes they leave the player some peace.
            quiet = (2.2f + line.Length * 0.055f) * (Acting ? 1 : 1.8f);
            // Who swears starts with that. A name comes first or last, as it does in the line.
            string said = swears ? "GnomeCurse" : who.Hoarse && (sound == "GnomeWork" || sound == "GnomeIdle") ? "GnomeGruff" : sound;
            float slow = 1 / Spoken(who.Voice);
            if (name < 0) Voice(who, said, 0);
            else if (name < 5) { Voice(who, "GnomeName" + about.Name, 0); Voice(who, said, 0.68f * slow); }
            else { Voice(who, said, 0); Voice(who, "GnomeName" + about.Name, 0.95f * slow); }
            who.Body.Talk((name < 0 ? 0.45f : 0.9f) + line.Length * 0.022f);
            if (Spoke != null && !rehearsing) Spoke(who.Alone ? mark : who.Body.Root, line);
        }

        struct Later { public Gnome Who; public string Sound; public float In; }
        readonly List<Later> later = new List<Later>();

        void Voice(Gnome who, string sound, float wait)
        {
            if (wait > 0) later.Add(new Later { Who = who, Sound = sound, In = wait });
            // The one on the wardrobe's stage is there to be heard: in the middle of the head and as loud as it goes.
            else if (who.Alone) Sound.Play(Sung(sound), 1, Spoken(who.Voice), 0.05f);
            else Play(sound, MouthOf(who), 0.5f, who.Voice, 3.5f, 0.05f);
        }

        Vector3 MouthOf(Gnome who) { return who.Alone ? mark.position + Vector3.up : who.Body.Head.position; }

        // The kinds of voices in the wardrobe.
        const int Helium = 1, Gravel = 2, Opera = 3;

        /// <summary>The pitch at which a voice comes out, depending on what the canteen put into the air.</summary>
        float Spoken(float pitch)
        {
            int kind = worn[(int)Look.GnomeVoices];
            return kind == Helium ? 1.75f * Mathf.Pow(pitch, 0.6f) : kind == Gravel ? 0.72f * Mathf.Pow(pitch, 0.6f) : pitch;
        }

        static readonly string[] Speeches = { "GnomeHello", "GnomeWork", "GnomeIdle", "GnomeCheer", "GnomeSalute", "GnomeGruff", "GnomeWhisper" }, Cries = { "GnomeHit", "GnomeFly", "GnomeWail" };

        /// <summary>What the chosen kind of voice makes of a sound. Names and curses stay what they are.</summary>
        string Sung(string sound)
        {
            int kind = worn[(int)Look.GnomeVoices];
            if (kind == Gravel && Array.IndexOf(Speeches, sound) >= 0) return "GnomeGruff";
            if (kind == Opera) return Array.IndexOf(Speeches, sound) >= 0 ? "GnomeOpera" : Array.IndexOf(Cries, sound) >= 0 ? "GnomeWail" : sound;
            return sound;
        }

        /// <summary>The nearest colleague within reach who will do.</summary>
        Gnome Near(Gnome who, float reach, Func<Gnome, bool> fits)
        {
            Gnome best = null;
            for (int i = 0; i < hired; i++)
            {
                float far = (crew[i].At - who.At).magnitude;
                if (crew[i] == who || crew[i].Gone || far > reach || !fits(crew[i]) || !IsHired(crew[i])) continue;
                reach = far; best = crew[i];
            }
            return best;
        }

        // ---- Conversations ----

        string[] script;
        Gnome talker, answerer, witness, fallen;
        int saying;
        float nextWord, witnessIn, crouched, jumpWait;

        /// <summary>Whom a gnome is having a word with, or null.</summary>
        public Gnome Partner(Gnome g) { return script == null ? null : g == talker ? answerer : g == answerer ? talker : null; }
        /// <summary>Whether it is this one's turn.</summary>
        public bool Speaks(Gnome g) { return script != null && (saying % 2 == 1) == (g == talker) && quiet > 0.7f; }

        void Converse(float dt)
        {
            if (script == null) return;
            nextWord -= dt;
            if (!talker.Listens || !answerer.Listens || (talker.At - answerer.At).magnitude > 6 || !IsHired(talker) || !IsHired(answerer)) { script = null; return; }
            if (nextWord > 0) return;
            if (saying == script.Length) { script = null; return; }
            Gnome who = saying % 2 == 0 ? talker : answerer;
            string line = script[saying];
            Utter(who, saying == 0 ? "GnomeWork" : "GnomeIdle", line, Partner(who), false, false);
            nextWord = 1.5f + line.Length * 0.04f;
            saying++;
        }

        /// <summary>Somebody went down. A colleague nearby has an opinion about it.</summary>
        public void Witnessed(Gnome who)
        {
            if (who.Alone || witnessIn > 0 || Random.value > 0.6f) return;
            witness = Near(who, 7, g => g.Chatty);
            fallen = who;
            witnessIn = 1.1f;
        }

        /// <summary>What the player does right in front of somebody: crouching down to them, or leaping over their hat.</summary>
        void Antagonise(float dt)
        {
            jumpWait -= dt;
            crouched = Now.Crouching && Now.Playing ? crouched + dt : Mathf.Min(0, crouched + dt);
            if (Acting || !Now.Playing) return;
            Gnome near = null;
            float best = crouched > 0.6f ? 2.6f : Now.Lift > 0.5f ? 0.6f : 0;
            for (int i = 0; i < hired && best > 0; i++)
            {
                Vector2 off = crew[i].At - Now.Player;
                if (!crew[i].Listens || off.magnitude > best || crouched > 0.6f && Mathf.Abs(Mathf.DeltaAngle(Now.Yaw, Mathf.Atan2(off.x, off.y) * Mathf.Rad2Deg)) > 50) continue;
                best = off.magnitude; near = crew[i];
            }
            if (near == null) return;
            if (crouched > 0.6f)
            {
                // Once each time, and not again right away.
                if (Speak(near, GnomeLines.Crouched, null, true)) { crouched = -6; near.Meet(); }
            }
            else if (jumpWait < 0) { jumpWait = 3; near.Vaulted(); }
        }

        /// <summary>Now and then somebody near the player has something to say.</summary>
        void Chat(float dt)
        {
            quiet -= dt;
            shouts = Mathf.Min(3, shouts + dt * 0.7f);
            for (int i = 0; i < later.Count; i++)
            {
                Later l = later[i];
                l.In -= dt;
                later[i] = l;
                if (l.In > 0) continue;
                if (!l.Who.Gone) Voice(l.Who, l.Sound, 0);
                later.RemoveAt(i--);
            }
            Converse(dt);
            if (witnessIn > 0 && (witnessIn -= dt) <= 0 && witness != null && witness.Chatty) Speak(witness, GnomeLines.Down, fallen, true);
            Antagonise(dt);
            nextLine -= dt;
            if (nextLine > 0 || script != null || !Now.Playing || Acting || model != null && !model.Gone) return;
            Gnome who = InView(12);
            nextLine = who == null ? 1 : Random.Range(7f, 17);
            if (who == null || quiet > 0) return;
            Gnome other = Near(who, 3.6f, g => g.Chatty);
            if (other != null && Random.value < 0.45f)
            {
                bool rude = Random.value < 0.25f;
                string[][] talks = rude ? GnomeLines.RudeTalks : GnomeLines.Talks;
                script = talks[Pick(talks, talks.Length, n => true)];
                talker = who; answerer = other; saying = 0; nextWord = 0;
                return;
            }
            if (Now.Diameter > 2.8f && (who.At - Now.Ball).magnitude < Now.Diameter + 14 && Random.value < 0.35f) { Speak(who, GnomeLines.HugeBall); return; }
            Topic own = Antics == 1 ? GnomeLines.Dancer : Antics == 3 ? GnomeLines.Dramatic : Antics == 4 ? GnomeLines.Ninja : null;
            bool busy = who.Job != GnomeJob.Warmer && who.Job != GnomeJob.Napper && Random.value < 0.6f;
            Speak(who, own != null && Random.value < 0.3f ? own : busy ? GnomeLines.Work : GnomeLines.Idle);
        }

        /// <summary>Somebody with time to spare whom the player can see.</summary>
        Gnome InView(float reach, bool free = false)
        {
            Gnome who = null;
            for (int i = 0; i < hired; i++)
            {
                Vector2 off = crew[i].At - Now.Player;
                float far = off.magnitude + Random.Range(0f, 4);
                if (!(free ? crew[i].IsFree : crew[i].Chatty) || far > reach || Mathf.Abs(Mathf.DeltaAngle(Now.Yaw, Mathf.Atan2(off.x, off.y) * Mathf.Rad2Deg)) > 55) continue;
                reach = far; who = crew[i];
            }
            return who;
        }

        // ---- Wardrobe ----

        /// <summary>What is worn, by Look, as far as it has reached the crew.</summary>
        readonly int[] worn = new int[Wardrobe.Unlock.Length];
        int undressed = Most;
        bool dressedBefore;
        float nextShow;

        /// <summary>The behaviour that was chosen, whatever is going on.</summary>
        public int Behaviour { get { return worn[(int)Look.GnomeAntics]; } }

        /// <summary>How the crew behaves: 0 professional, 1 dancers, 2 clumsy, 3 dramatic, 4 ninjas. In a scene and behind the title everybody pulls themselves together.</summary>
        public int Antics { get { return Acting || rehearsing ? 0 : Behaviour; } }

        bool PutOn(GnomeBody body) { return body.Dress(worn[(int)Look.GnomeClothes], worn[(int)Look.GnomeHats], worn[(int)Look.GnomeBeards]); }

        /// <summary>What the gnomes wear has changed in the wardrobe.</summary>
        public void Dress()
        {
            Look? changed = null;
            for (Look k = Look.GnomeClothes; k <= Look.GnomeAntics; k++)
                if (worn[(int)k] != game.S.Worn[(int)k]) { worn[(int)k] = game.S.Worn[(int)k]; changed = k; }
            if (changed == null) return;
            // The crew follows within half a second. All in one frame would be a stumble.
            undressed = 0;
            dressedBefore = false;
            script = null;
            if (model == null || model.Gone) return;
            PutOn(model.Body);
            model.Show(changed.Value);
        }

        /// <summary>The next ones have changed, in a little cloud. New clothes have to be sewn first, so each frame gives this only a few milliseconds.</summary>
        void ChangeClothes(float seconds)
        {
            for (float start = Time.realtimeSinceStartup; undressed < Most && Time.realtimeSinceStartup - start < seconds; undressed++)
            {
                Gnome g = crew[undressed];
                if (!PutOn(g.Body) || g.Gone || dressedBefore) continue;
                Puff(6, new Vector3(g.At.x, 0.4f, g.At.y), 0.25f, Vector3.up * 0.8f, 0.7f, 0.2f, 0.6f);
                g.Body.Kick(Vector3.zero, Vector3.zero, 2.2f);
            }
        }

        /// <summary>Every now and then somebody in sight cannot help it.</summary>
        void PutOnShow(float dt)
        {
            nextShow -= dt;
            if (nextShow > 0 || Antics == 0 || CongaLeft > 0 || !Now.Playing) return;
            Gnome star = InView(13, true);
            nextShow = star == null ? 1 : Random.Range(5f, 9);
            if (star == null) return;
            star.Perform();
            // Nobody dances alone.
            if (Antics == 1) for (int i = 0; i < hired; i++) if (crew[i] != star && crew[i].IsFree && (crew[i].At - star.At).magnitude < 7) crew[i].Perform();
        }

        /// <summary>The thing nearest to a place that a small person can hide behind, seen from the player. Radius 0 means there is none.</summary>
        public Vector3 Cover(Vector2 near, float reach)
        {
            Vector3 best = Vector3.zero;
            foreach (int i in solid)
            {
                Prop p = game.Props[i];
                if (p.Present && p.Size > 0.55f) Consider(new Vector2(p.X, p.Z), p.Size * 0.45f);
            }
            foreach (Stand s in stands) if (s.Size.Value > 0.8f) Consider(s.At, s.Radius);
            return best;

            void Consider(Vector2 at, float radius)
            {
                float far = (at - near).magnitude;
                if (far > reach) return;
                reach = far;
                Vector2 spot = at + (at - Now.Player).normalized * (radius + 0.42f);
                best = new Vector3(spot.x, spot.y, radius);
            }
        }

        // ---- The model in the wardrobe ----

        /// <summary>
        /// The model is played out at full size on a stage of its own and then shown small and close to the camera, where it looks the same
        /// but cannot stand inside a snowball or a wall.
        /// </summary>
        const float Small = 0.3f, StageAhead = 1.75f, StageDown = 0.5f;

        Gnome model;
        Transform stage, mark;
        readonly Light[] lights = new Light[2];
        CameraRig rig;
        Matrix4x4 onStage;
        bool posing;
        /// <summary>Where the camera would stand on the stage of the model.</summary>
        public Vector3 StageEye { get; private set; }

        /// <summary>While the wardrobe shows gnome things, one gnome stands in front of the camera as a model.</summary>
        public void Model(bool on)
        {
            if (on == (model != null && !model.Gone)) return;
            if (!on)
            {
                model.Hide();
                stage.gameObject.SetActive(false);
                later.RemoveAll(l => l.Who == model);
                return;
            }
            if (model == null)
            {
                rig = FindAnyObjectByType<CameraRig>();
                stage = Kit.Group("Catwalk", transform);
                mark = Kit.Group("Mark", transform);
                var look = new GnomeBody.Traits { Size = 1, Girth = 1.04f, Stride = 1, Pace = 1, Nerve = 0.5f, Hat = 0, Beard = 1, Extra = 0 };
                model = new Gnome(this, new GnomeBody(stage, look, 3), GnomeJob.Sweeper, 3, "Gerhard", 1, true);
                model.Body.SetNear(true);
                Kit.Make("Podium", GnomeParts.Podium(), stage);
                // A shadow of this size and place would only confuse the village.
                foreach (Renderer r in stage.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                for (int i = 0; i < 2; i++)
                {
                    lights[i] = Kit.Group("Light", stage, i == 0 ? new Vector3(0.75f, 1.15f, -1.25f) : new Vector3(-0.9f, 1.3f, 0.75f)).gameObject.AddComponent<Light>();
                    lights[i].color = i == 0 ? new Color(1, 0.86f, 0.68f) : new Color(0.55f, 0.72f, 1);
                    lights[i].intensity = i == 0 ? 0.26f : 0.34f;
                    lights[i].range = 1.6f;
                }
            }
            stage.gameObject.SetActive(true);
            PutOn(model.Body);
            model.Present();
        }

        void Pose(float dt)
        {
            if (model == null || model.Gone) return;
            // The stage is level and at the origin while the gnome moves on it. The camera looks at it along +Z.
            stage.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            stage.localScale = Vector3.one;
            Camera eye = rig.Camera;
            // In the middle of the part that the menu leaves free.
            float side = Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) * eye.aspect * StageAhead * -0.32f;
            StageEye = new Vector3(-side, StageDown, -StageAhead);
            Transform view = rig.transform;
            onStage = Matrix4x4.TRS(view.position, view.rotation, Vector3.one * Small) * Matrix4x4.Translate(new Vector3(side, -StageDown, StageAhead));
            posing = true;
            model.Tick(Mathf.Min(dt, 0.1f));
            posing = false;
            stage.SetPositionAndRotation(onStage.MultiplyPoint3x4(Vector3.zero), view.rotation);
            stage.localScale = Vector3.one * Small;
            // Bubbles are hung above the spot where a full-sized gnome would stand.
            Vector3 head = new Vector3(side + model.At.x, 0.98f - StageDown, StageAhead + model.At.y);
            mark.position = view.position + view.rotation * head - Vector3.up * 1.25f;
        }

        /// <summary>Where a model on its small stage really is.</summary>
        Vector3 Shown(Vector3 at) { return posing ? onStage.MultiplyPoint3x4(at) : at; }

        public void Spark(Vector3 at, int count) { sparks.Burst(count, at, 0.03f, Vector3.up * 1.2f, 1.4f, 0.045f, 0.5f, new Color(1, 0.6f, 0.2f, 1)); }

        /// <summary>One of the little stars that a hard landing brings with it.</summary>
        public void Star(Vector3 at, Vector3 speed)
        {
            if ((at - Now.Eye).sqrMagnitude < 400) sparks.Spawn(at, speed, 0.075f, 0.34f, new Color(1, 0.82f, 0.3f, 1));
        }

        public void Mist(Vector3 at, Vector3 speed)
        {
            if (posing) return;
            if ((at - Now.Eye).sqrMagnitude < 200) mist.Burst(3, at, 0.02f, speed, 0.08f, 0.13f, 1.3f, new Color(0.8f, 0.88f, 1, 0.16f));
        }

        /// <summary>A quiet sound, dropped when the gnome is far away or the others are already noisy.</summary>
        public void Say(string sound, Vector3 at, float loud, float pitch, float reach)
        {
            at = Shown(at);
            if ((at - Now.Eye).magnitude > Mathf.Min(reach, Hearing) || voices < 1) return;
            voices--;
            Play(sound, at, loud, pitch, 2.5f, 0.07f);
        }

        /// <summary>A sound in the yard, unless it is only the rehearsal.</summary>
        public void Play(string sound, Vector3 at, float loud, float pitch, float size, float pause = 0.03f)
        {
            if (rehearsing) return;
            if (sound.StartsWith("Gnome", StringComparison.Ordinal)) { sound = Sung(sound); pitch = Spoken(pitch); }
            Sound.PlayAt(sound, at, loud, pitch, size, pause);
        }

        /// <summary>Lets go of a thing for good. It is switched off once it has gone. Thin is the axis that ends up vertical, if only one will do.</summary>
        public void Toss(Transform thing, Vector3 speed, float seconds, Vector3 thin = default, Vector3? spin = null)
        {
            thing.SetParent(transform, true);
            loose.Add(new Loose { Thing = thing, Speed = speed, Spin = spin ?? Random.insideUnitSphere * 260, Left = seconds, Size = thing.localScale, Thin = thin });
        }

        // ---- Events ----

        void Celebrate()
        {
            if (CongaLeft > 0 || Acting) return;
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

        void Booted(float x, float z)
        {
            for (int i = 0; i < hired; i++)
                if (!crew[i].Gone && game.InReach(crew[i].At.x, crew[i].At.y, 0.25f, x, z)) crew[i].Booted(new Vector3(x, 0, z));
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
            Now = Known(f);
            float dt = f.Dt;
            if (dt <= 0) return;
            // A jump of the player is a shuttle or a load, not a run.
            Vector2 step = Now.Player - playerWas, rolled = Now.Ball - ballWas;
            playerWas = Now.Player;
            ballWas = Now.Ball;
            BallSpeed = rolled.magnitude > 3 + Now.Diameter ? Vector2.zero : rolled / dt;
            PlayerSpeed = step.magnitude > 2 || !f.Playing || f.Eye.y > 4 ? Vector2.zero : Vector2.Lerp(PlayerSpeed, step / dt, Kit.Damp(15, dt));
            frame++;
            voices = Mathf.Min(4, voices + dt * 7);
            if (CongaLeft > 0) CongaLeft -= dt;
            congaAge += dt;
            congaAngle += CongaSpeed / CongaRadius * dt;
            CongaBeat += dt * 2.5f;

            if (Acting) scene.Tick(dt);
            else { if (!Hold) Staff(); Skittles(); TendFires(); PutOnShow(dt); }
            ChangeClothes(0.003f);
            Chat(dt);
            Pose(dt);
            foreach (Crate c in crates) if (c.Busy) Deliver(c, dt);
            for (int i = 0; i < crew.Count; i++)
            {
                Gnome g = crew[i];
                if (g.Gone) continue;
                float far = (g.Body.Root.position - f.Eye).magnitude;
                bool seen = far < Seen && !g.Vanished;
                if (g.Body.Root.gameObject.activeSelf != seen) g.Body.Root.gameObject.SetActive(seen);
                if (far >= Seen) continue;
                g.Body.SetNear(far < Detailed);
                owed[i] += dt;
                // Far away a third of the frames is enough.
                if (far > Coarse && (frame + i) % 3 != 0) continue;
                g.Tick(Mathf.Min(owed[i], 0.1f));
                owed[i] = 0;
            }
            for (int i = 0; i < hired; i++)
                if (!crew[i].Gone && !crew[i].Vanished && !crew[i].Body.Thrown && !Acting && (crew[i].At - Now.Player).sqrMagnitude < 25) game.Bumpers.Add(new Bumper { X = crew[i].At.x, Z = crew[i].At.y, Radius = 0.22f, Height = 0.7f, Owner = i });
            foreach (Stand s in stands) Place(s, dt);
            Chart(dt);
            for (int i = loose.Count - 1; i >= 0; i--) if (!Fall(loose[i], dt)) { End(loose[i]); loose.RemoveAt(i); }
        }

        /// <summary>Compares the crew with the contract. New ones are delivered one crate after the other.</summary>
        void Staff()
        {
            int want = Wanted;
            // Crates are for the first hiring ever; later hires are simply at work. The rehearsal warms the crate up.
            bool byCrate = rehearsing || (hired == 0 && !game.S.GnomesMet);
            while (hired < want)
            {
                owed[hired] = 0;
                if (byCrate) { crew[hired].Hide(); coming.Enqueue(hired); }
                else crew[hired].StartWorking(Station(hired), Random.Range(0, 360));
                hired++;
            }
            if (hired > want)
            {
                coming.Clear();
                foreach (Crate c in crates) if (c.Busy) { c.Busy = false; c.Root.gameObject.SetActive(false); }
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
            // Its walls may still be flying from the last delivery.
            loose.RemoveAll(l => Array.IndexOf(free.Panels, l.Thing) >= 0);
            for (int i = 0; i < 5; i++) SetPanel(free.Panels[i], free.Root, i);
            free.Root.gameObject.SetActive(true);
        }

        Crate NewCrate()
        {
            var c = new Crate { Root = Kit.Group("Hiring crate", transform) };
            for (int i = 0; i < 5; i++) c.Panels[i] = Kit.Make("Panel", GnomeParts.CratePanel(i), c.Root);
            crates.Add(c);
            return c;
        }

        /// <summary>Puts a wall back in its place on a crate; number 4 is the lid.</summary>
        public static void SetPanel(Transform p, Transform root, int i)
        {
            p.gameObject.SetActive(true);
            p.SetParent(root, false);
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
                if (s.FlatFor <= 0) Say("Wood", new Vector3(s.At.x, 0.4f, s.At.y), 0.12f, 1.3f, 20);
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
            sheets[topSheet].localRotation = Quaternion.Euler(-7 - flutter * (1 - flip) - flip * 360, 0, 0);
            sheets[topSheet].localPosition = new Vector3(0, 1.375f + flip * 0.045f, 0.042f - flip * 0.142f);
            sheets[1 - topSheet].localRotation = Quaternion.Euler(-7, 0, 0);
            sheets[1 - topSheet].localPosition = new Vector3(0, 1.375f, 0.014f);
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
        // ---- For the demo ----

        public Transform DebugRoot(int i) { return crew[i].Body.Root; }
        public void DebugStand(int i, Vector2 at, float yaw) { crew[i].DebugWait(at, yaw); }
        public void DebugWalk(int i, Vector2 from, Vector2 to, float pace) { crew[i].DebugWalk(from, to, pace); }
        public Vector3 DebugCrate() { return new Vector3(crates[0].At.x, 0, crates[0].At.y); }
        public void DebugSay(int i) { quiet = 0; Speak(crew[i], GnomeLines.Work); }
        public void DebugSay(int i, Topic topic, Gnome about = null) { quiet = 0; Speak(crew[i], topic, about); }
        public Gnome DebugGnome(int i) { return crew[i]; }
        public void DebugTalk(int a, int b, int n) { quiet = nextWord = 0; script = GnomeLines.Talks[n]; talker = crew[a]; answerer = crew[b]; saying = 0; }
        public void DebugShow(int i) { crew[i].Perform(); }
        public void DebugQuiet() { nextShow = nextLine = 999; }
        public void DebugFly(int prop) { flying.Add(prop); }
        public void DebugConga() { StartConga(12); }
#endif
    }
}
