using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ChristmasTree.Core;
using Choice = ChristmasTree.Core.Look;

namespace ChristmasTree
{
    public enum GnomeJob { Roller, Sweeper, Boss, Porter, Napper, LadderFront, LadderBack, Speaker, Sceptic, Warmer }

    /// <summary>
    /// The mind of one gnome. Everything it does is an act: an iterator that sets the pose each frame.
    /// Acts can wait for other acts. A stronger act (being flattened) replaces a weaker one (sweeping).
    /// </summary>
    public partial class Gnome
    {
        const int Working = 0, Cheering = 1, Fleeing = 2, Down = 3, Leaving = 4, OnStage = 5;

        public readonly GnomeBody Body;
        public readonly GnomeJob Job;
        /// <summary>The other half of a pair, or null.</summary>
        public Gnome Mate;
        /// <summary>Which brazier, easel or stack of crates belongs to this gnome.</summary>
        public int Post;
        public bool Gone { get; private set; }
        public readonly string Name;
        /// <summary>Pitch of the voice: small gnomes squeak.</summary>
        public readonly float Voice;
        /// <summary>Every fourth one has a throat like a gravel path.</summary>
        public bool Hoarse { get { return seed % 4 == 1; } }
        /// <summary>The model in the wardrobe, on a stage without a yard around it.</summary>
        public readonly bool Alone;
        /// <summary>Gone in a puff of snow, but not for long.</summary>
        public bool Vanished { get; private set; }
        /// <summary>Number of the doused fire this gnome is about to light again, or -1.</summary>
        public int Tending { get; private set; } = -1;
        public bool Acting { get { return rank == OnStage; } }
        public bool Chatty { get { return Listens && greet <= 0 && Tending < 0; } }
        /// <summary>Can go on with a conversation.</summary>
        public bool Listens { get { return !Gone && rank == Working && !asleep && !Vanished; } }
        /// <summary>Hands empty and nothing under way that would be a pity to leave.</summary>
        public bool IsFree { get { return Chatty && !handsFull && !engrossed && !ladderOut && !atPost && Job != GnomeJob.LadderBack && Body.Grounded && yard.Partner(this) == null; } }
        public bool CanTend { get { return !Gone && rank == Working && !asleep && !Vanished && Tending < 0 && !ladderOut && Job != GnomeJob.LadderBack && Body.Grounded; } }

        readonly Gnomes yard;
        readonly float seed;
        readonly Stack<IEnumerator> acts = new Stack<IEnumerator>();

        int rank;
        float dt, clock, greet, greetAgain, fright, shiver, breathIn, late, bumpedFor, hopIn;
        bool handsFull, asleep, engrossed, atPost, waving, onIce;
        Vector2 want, goal;
        Vector2? face;
        float turnRate, hurt;
        Action carry, after;
        // How often the player kicked and bumped into this one lately, and what shows of it.
        int kicks, nudges;
        float kickCalm, nudgeCalm, nudgeWait, glare, curious, ducking, starIn;
        // For the behaviours from the wardrobe.
        float tripIn, tree, treeAgain, spun;

        // What a porter, a roller and a ladder team carry.
        Transform snowball, ladder, bubble;
        Vector3 snowballAt;
        float snowballSize;
        Transform[] gifts;
        readonly Spring3[] giftAt = new Spring3[3];
        Spring giftSize;
        float giftsDown;
        Vector3 giftFoot;
        bool ladderOut;

        public Gnome(Gnomes yard, GnomeBody body, GnomeJob job, float seed, string name, float voice, bool alone = false)
        {
            this.yard = yard; this.seed = seed;
            Body = body; Job = job; Name = name; Voice = voice; Alone = alone;
            if (!alone)
            {
                body.Ground = body.Flight.Ground = yard.Floor;
                body.Flight.Collide = r => yard.Collide(r, this);
            }
            body.Bumped = (at, speed) =>
            {
                yard.Puff(Mathf.RoundToInt(3 + speed * 2.5f), at + Vector3.up * 0.05f, 0.12f, Vector3.up * speed * 0.25f, 0.4f + speed * 0.25f, 0.2f, 0.7f);
                yard.Say("Thud", at, Mathf.Clamp01(speed * 0.07f), 1.7f - speed * 0.07f, 26);
                hurt = 0.35f;
                // Each bounce takes some of the spring out.
                if (body.Flight.Bounce > 0.45f) yard.Say("Spring", at, Mathf.Clamp01(speed * 0.05f), 1.6f - body.Flight.Bounce * 0.7f, 26);
                body.Flight.Bounce *= 0.8f;
            };
            body.Stepped = (at, hard) =>
            {
                if (hard > 0.6f) yard.Puff(3, at + Vector3.up * 0.04f, 0.04f, new Vector3(0, 0.7f, 0), 0.35f, 0.1f, 0.4f);
                if (yard.Antics != Ninja) yard.Say("Step", at, 0.05f + hard * 0.08f, 1.5f, 9);
            };
            body.Landed = speed =>
            {
                yard.Puff(Mathf.RoundToInt(3 + speed * 2), Foot, 0.12f, Vector3.up * 0.5f, 0.3f + speed * 0.3f, 0.16f, 0.5f);
                yard.Say("Step", Foot, 0.1f + speed * 0.05f, 0.9f, 16);
            };
        }

        public Vector2 At { get { return Body.At; } }
        // On the stage the audience is somewhere else.
        Vector3 Eye { get { return Alone ? yard.StageEye : yard.Now.Eye; } }
        Vector2 PlayerAt { get { return Alone ? new Vector2(yard.StageEye.x, yard.StageEye.z) : yard.Now.Player; } }
        Vector3 Foot { get { return new Vector3(Body.At.x, 0.05f, Body.At.y); } }
        Vector3 Nose { get { return Body.Head.TransformPoint(0, 0.07f, 0.24f); } }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector3 Up(Vector2 p, float y) { return new Vector3(p.x, y, p.y); }
        float Wave(float speed, float shift = 0) { return Mathf.Sin(clock * speed + shift + seed * 3); }
        static float Chance { get { return UnityEngine.Random.value; } }
        static float Between(float a, float b) { return UnityEngine.Random.Range(a, b); }

        /// <summary>The snowball this gnome is rolling, as a circle that others keep out of. Radius 0 means none.</summary>
        public Vector3 Rolling { get { return snowball != null && snowball.gameObject.activeSelf ? new Vector3(snowballAt.x, snowballAt.z, snowballSize) : Vector3.zero; } }

        // ---- Orders from outside ----

        /// <summary>Already hired when the game was loaded: starts somewhere sensible, without any show.</summary>
        public void StartWorking(Vector2 at, float yaw)
        {
            Reset(at, yaw);
            Do(Begin(Between(0, 1.2f)), Working);
        }

        IEnumerator Begin(float pause) { yield return Idle(pause); yield return Work(); }

        public void Reset(Vector2 at, float yaw)
        {
            acts.Clear();
            Forget();
            rank = Working;
            Gone = false;
            greet = greetAgain = fright = shiver = late = bumpedFor = hopIn = hurt = 0;
            kicks = nudges = 0;
            kickCalm = nudgeCalm = nudgeWait = glare = curious = ducking = tree = treeAgain = spun = 0;
            tripIn = Between(3, 9);
            Vanished = false;
            clock = seed * 5;
            want = Vector2.zero;
            asleep = atPost = dancing = inLine = false;
            hugging = null;
            Body.Snap(at, yaw);
            Body.Root.gameObject.SetActive(true);
        }

        /// <summary>Puts away everything at once, for a reset.</summary>
        void Forget()
        {
            carry = after = null;
            Tending = -1;
            Body.Hold(null, null);
            Body.SetBroom(false);
            handsFull = engrossed = atPost = ladderOut = false;
            if (snowball != null) snowball.gameObject.SetActive(false);
            if (ladder != null) ladder.gameObject.SetActive(false);
            if (bubble != null) bubble.gameObject.SetActive(false);
            if (gifts != null) foreach (Transform t in gifts) t.gameObject.SetActive(false);
        }

        public void PopOut(Vector2 at, float yaw) { Reset(at, yaw); Do(Arrive(), Down); }
        public void Leave() { if (rank < Leaving) Do(GoAway(), Leaving); }
        public void Hide() { acts.Clear(); Forget(); Gone = true; Vanished = false; Body.WearHat(); Body.Root.gameObject.SetActive(false); }

        /// <summary>Something heavy came down nearby.</summary>
        public void Startle(float force)
        {
            if (rank >= Down || asleep || !Body.Grounded) return;
            fright = Between(0.7f, 1.1f);
            Body.Jump(Between(1, 1.4f) * (1 + force));
        }

        public void Cheer(Gnome friend)
        {
            if (rank != Working) return;
            asleep = false;
            // Those with their arms full hop on the spot and keep hold.
            if (snowballSize > 0 && snowball != null && snowball.gameObject.activeSelf || ladderOut || Job == GnomeJob.LadderBack || giftSize.Value > 0.5f) { fright = 0.3f; Body.Jump(Between(1.6f, 2.2f)); return; }
            Do(friend != null ? Hug(friend) : Rejoice(), Cheering);
        }

        /// <summary>Something fast ran into this gnome. The gripe is what it will have to say about that.</summary>
        public void Struck(Vector3 speed, Topic gripe = null) { if (rank < Down && !Vanished) Do(Tumble(speed, gripe ?? GnomeLines.Hit, false), Down); }

        /// <summary>The player's boot. A gnome that is still in the air can be kept up.</summary>
        public void Booted(Vector3 way)
        {
            if (rank > Down || Vanished) return;
            if (kicks < 9) kicks++;
            kickCalm = 60;
            bool again = Body.Thrown && !Body.Flight.Still;
            if (!again) { Do(Tumble(way * 6.6f + Vector3.up * 5.6f, kicks > 1 ? GnomeLines.KickedAgain : GnomeLines.Kicked, true), Down); return; }
            Body.Flight.Speed = way * 6.2f + Vector3.up * 5.4f;
            Body.Flight.Bounce = 0.7f;
            yard.Say("GnomeKick", Nose, 0.5f, Voice, 24);
        }

        /// <summary>The player walked into this one. Polite the first time.</summary>
        public void Nudged()
        {
            if (rank >= Down || asleep || Vanished || nudgeWait > 0) return;
            nudgeWait = 4;
            nudges = Mathf.Min(3, nudges + 1);
            nudgeCalm = 25;
            greet = 0;
            greetAgain = Mathf.Max(greetAgain, 9);
            glare = 1.9f;
            yard.Speak(this, Mood, null, true);
            Body.Kick(V(-50, 0, 40 * (Chance - 0.5f)), V(-60, 0, 0), 0.7f);
            if (nudges > 2 && Body.Grounded) Body.Jump(1.3f);
        }

        Topic Mood { get { return nudges < 2 ? GnomeLines.Bumped : nudges == 2 ? GnomeLines.BumpedAgain : GnomeLines.BumpedEnough; } }

        /// <summary>The player has crouched down to have a look.</summary>
        public void Meet() { curious = 2.6f; greet = 0; greetAgain = 14; }

        /// <summary>The player sailed over this one's hat.</summary>
        public void Vaulted()
        {
            ducking = 0.75f;
            greet = 0;
            greetAgain = 14;
            Body.Kick(V(120, 0, 0), V(120, 0, 0), -3);
            yard.Speak(this, GnomeLines.Jumped, null, true);
        }

        public void Tend(int fire) { Do(Relight(fire), Working); Tending = fire; }

        public void JoinConga(int place) { if (rank < Fleeing) Do(Conga(place), Cheering); }

        void Do(IEnumerator act, int strength)
        {
            LetGo();
            acts.Clear();
            acts.Push(act);
            rank = strength;
            asleep = dancing = inLine = Vanished = false;
            hugging = null;
            if (strength >= Down) greet = fright = 0;
        }

        /// <summary>Drops whatever is being carried; it falls where it is.</summary>
        void LetGo()
        {
            if (snowball != null && snowball.gameObject.activeSelf)
            {
                yard.Puff(12, snowball.position, snowballSize * 0.6f, Vector3.up, 0.9f, 0.2f, 0.7f);
                snowball.gameObject.SetActive(false);
            }
            if (gifts != null)
                for (int i = 0; i < 3; i++)
                    if (gifts[i].gameObject.activeSelf)
                        yard.Toss(gifts[i], new Vector3(Between(-1, 1), 1.8f + i * 0.8f, Between(-1, 1)) + Up(Body.Velocity, 0) * 0.6f, 1.6f);
            if (ladder != null && ladder.gameObject.activeSelf) yard.Toss(ladder, new Vector3(Between(-0.5f, 0.5f), 1.6f, Between(-0.5f, 0.5f)), 1.8f, Vector3.right);
            if (bubble != null) bubble.gameObject.SetActive(false);
            giftSize = default;
            Tending = -1;
            Body.Hold(null, null);
            Body.SetBroom(false);
            carry = after = null;
            handsFull = engrossed = atPost = ladderOut = false;
        }

        // ---- Every frame ----

        public void Tick(float step)
        {
            dt = step;
            clock += dt;
            Body.Target = Body.Rest(clock);
            Body.Gaze = new Vector2(Mathf.Round(Wave(0.7f) * 1.4f) * 22, Mathf.Round(Wave(0.43f, 2)) * 6);
            want = Vector2.zero;
            face = null;
            engrossed = false;

            Reflexes();
            Act();
            if (Gone) return;
            if (carry != null) carry();
            Manners();
            Flair();
            Move();
            Body.Tick(dt);
            if (after != null) after();

            breathIn -= dt;
            if (breathIn < 0)
            {
                breathIn = Between(2.2f, 4);
                if ((Nose - Eye).sqrMagnitude < 90) yard.Mist(Nose, Up(Body.Heading, 0.25f) * 0.35f);
            }
        }

        void Act()
        {
            // A few steps at most: an act that ends at once must not hang the game.
            for (int i = 0; i < 12; i++)
            {
                if (acts.Count == 0)
                {
                    LetGo();
                    rank = Working;
                    acts.Push(Work());
                }
                IEnumerator act = acts.Peek();
                // An act may end by starting a different one.
                if (!act.MoveNext()) { if (acts.Count > 0 && acts.Peek() == act) acts.Pop(); continue; }
                var next = act.Current as IEnumerator;
                if (next == null) return;
                acts.Push(next);
            }
        }

        void Reflexes()
        {
            if (rank >= Down || Vanished) return;
            Jostle();
            if (rank >= Down) return;
            float size = yard.Now.Diameter;
            Vector2 off = At - yard.Now.Ball;
            float gap = off.magnitude, speed = yard.BallSpeed.magnitude;
            if (size < 0.8f)
            {
                // Too small to flatten anyone: hop over it.
                if (gap < size * 0.5f + 0.3f && speed > 1 && Body.Grounded) { fright = 0.6f; Body.Jump(2.7f); }
                return;
            }
            // How far from its lowest point the ball is still low enough to hit a gnome.
            if (gap < Mathf.Sqrt(size * 0.42f) + 0.15f && speed > 0.6f)
            {
                Vector2 way = yard.BallSpeed / speed;
                float aside = Mathf.Abs(off.x * way.y - off.y * way.x), ahead = Vector2.Dot(off, way);
                if (ahead < -0.2f) return;
                // Slow or heavy and right on top: rolled out. Everything else sends the gnome flying.
                bool rolled = speed < 1.6f || size > 2.2f && aside < size * 0.16f;
                if (!rolled) Struck(Up(way, 0) * Mathf.Min(9, speed * 1.2f) + Up(off / Mathf.Max(gap, 0.01f), 0) * 1.4f + Vector3.up * Mathf.Min(5.5f, 2.2f + speed * 0.35f), GnomeLines.RunOver);
                else if (gap < Mathf.Sqrt(size * 0.42f)) Do(Flattened(), Down);
                return;
            }
            if (rank < Fleeing && Danger(1.25f + Body.Look.Nerve * 0.5f))
            {
                late += dt;
                // Some notice later than others.
                if (late > (1 - Body.Look.Nerve) * 0.45f) { late = 0; Do(Body.Look.Nerve < 0.16f ? Freeze() : Panic(), Fleeing); }
            }
            else late = 0;
        }

        /// <summary>The player barges through: a stumble, or at a run a proper fall. Fires on patrol are let past.</summary>
        void Jostle()
        {
            bumpedFor -= dt;
            hopIn -= dt;
            Vector2 off = At - PlayerAt, v = yard.PlayerSpeed;
            float gap = off.magnitude, pace = v.magnitude;
            if (bumpedFor < 0 && yard.Now.Lift < 0.4f && gap < 0.9f && gap > 0.01f && pace > 1.5f && Vector2.Dot(off / gap, v / pace) > 0.35f)
            {
                bumpedFor = 2;
                if (pace > 6) { nudges = Mathf.Min(3, nudges + 1); nudgeCalm = 25; Struck(Up(v * 0.55f + off / gap * 1.5f, 2.4f), Mood); return; }
                Nudged();
                Do(Stumble(off / gap * 2.4f + v * 0.35f), Fleeing);
                return;
            }
            if (rank != Working || Tending >= 0 || Job == GnomeJob.Warmer || asleep) return;
            Vector2 way = yard.GiveWay(At);
            if (way == Vector2.zero) return;
            Body.At += way * 1.9f * dt;
            if (hopIn < 0 && Body.Grounded) { hopIn = 2.5f; fright = 0.6f; Body.Jump(1.5f); }
        }

        /// <summary>The ball will roll over this spot within some seconds.</summary>
        bool Danger(float seconds)
        {
            float speed = yard.BallSpeed.magnitude, reach = Mathf.Sqrt(yard.Now.Diameter * 0.5f) + 0.55f;
            if (speed < 1.4f) return false;
            Vector2 way = yard.BallSpeed / speed, off = At - yard.Now.Ball;
            float ahead = Vector2.Dot(off, way), aside = Mathf.Abs(off.x * way.y - off.y * way.x);
            return ahead > -0.3f && ahead < reach + speed * seconds && aside < reach;
        }

        /// <summary>Looking at the player, saluting, waving, shivering and being startled, on top of whatever is going on.</summary>
        void Manners()
        {
            Vector3 eye = Eye;
            float gap = (At - PlayerAt).magnitude;
            greetAgain -= dt;
            nudgeWait -= dt;
            if ((nudgeCalm -= dt) < 0 && nudges > 0) { nudges--; nudgeCalm = 25; }
            if ((kickCalm -= dt) < 0) kicks = 0;
            bool polite = rank == Working && !asleep && yard.Now.Playing;
            if (polite && !engrossed && gap < 7 && (gap < 3.8f || Wave(0.55f) > -0.1f))
            {
                Body.Target.Head = Body.TurnTo(eye) + V(0, 0, Wave(1.3f) * 5);
                Body.Target.Brow += 0.008f;
            }
            if (polite && gap < 4.6f && greetAgain < 0 && Body.Grounded)
            {
                greet = waving ? 1.7f : 1.35f;
                greetAgain = Between(14, 30);
                waving = Chance < 0.5f;
                yard.Speak(this, waving ? GnomeLines.Hello : GnomeLines.Salute);
            }
            if (greet > 0)
            {
                greet -= dt;
                Body.Target.Head = Body.TurnTo(eye);
                Body.Target.Brow = 0.014f;
                Body.Target.Lid = 1.15f;
                if (handsFull) Body.Target.Head.x += Mathf.Sin(greet * 9) * 14;
                else if (waving) Body.Target.Right = V(0.27f + Mathf.Sin(greet * 15) * 0.1f, 0.52f, 0.1f);
                else
                {
                    // Up, a quiver of dedication, and off again with a snap.
                    Body.Target.Right = greet > 0.22f ? V(0.125f, 0.45f + Mathf.Sin(greet * 60) * 0.003f, 0.15f) : V(0.3f, 0.4f, 0.24f);
                    Body.Target.Lean.x -= 5;
                    Body.Target.Hip.y += 0.012f;
                    if (Body.Velocity.magnitude < 0.2f) Body.Target.Left = V(-0.2f, -0.01f, 0);
                }
            }
            Feelings(polite, gap);
            if (fright > 0)
            {
                fright -= dt;
                Body.Target.Lid = 1.4f;
                Body.Target.Brow = 0.022f;
                if (!handsFull) { Body.Target.Left = V(-0.36f, 0.36f + Wave(30) * 0.05f, 0.05f); Body.Target.Right = V(0.36f, 0.36f - Wave(30) * 0.05f, 0.05f); }
            }
        }

        /// <summary>What the last minutes with the player have left behind, and the company of others.</summary>
        void Feelings(bool polite, float gap)
        {
            Gnome partner = yard.Partner(this);
            if (partner != null && polite)
            {
                Body.Target.Head = Body.TurnTo(partner.Body.Head.position);
                if (!engrossed && !ladderOut && Job != GnomeJob.LadderBack) { want = Vector2.zero; face = partner.At; }
                if (yard.Speaks(this))
                {
                    // Makes a point with one hand, or with the head if there is no hand to spare.
                    float beat = Mathf.Sin(clock * 9);
                    Body.Target.Head.x += beat * 6;
                    Body.Target.Brow = 0.012f;
                    if (!handsFull) { Body.Target.Right = V(0.2f, 0.3f + beat * 0.05f, 0.24f); Body.Target.Left = V(-0.2f, 0.05f, 0.06f); }
                }
                else Body.Target.Head.z += 9;
            }
            if (glare > 0)
            {
                glare -= dt;
                Look(Eye);
                Body.Target.BrowTilt = -10 * nudges;
                Body.Target.Brow = -0.005f;
                Body.Target.Lid = 0.75f;
                if (!handsFull)
                {
                    if (nudges > 2) { Body.Target.Right = V(0.26f, 0.44f + Mathf.Sin(clock * 24) * 0.05f, 0.18f); Body.Target.Lean.x += 7; }
                    else { Body.Target.Left = V(-0.21f, 0.05f, 0.03f); Body.Target.Right = V(0.21f, 0.05f, 0.03f); }
                }
                return;
            }
            if (curious > 0)
            {
                curious -= dt;
                Look(Eye);
                if (!handsFull) { face = PlayerAt; want = Vector2.zero; Body.Target.Left = V(-0.21f, 0.05f, 0.03f); Body.Target.Right = V(0.21f, 0.05f, 0.03f); }
                Body.Target.Lean.x += 13 * Kit.Smooth(curious * 2);
                Body.Target.Head.z += Mathf.Sin(curious * 4) * 13;
                Body.Target.Brow = 0.016f;
                return;
            }
            if (ducking > 0)
            {
                ducking -= dt;
                Body.Target.Hip.y -= 0.08f;
                Body.Target.Lean.x += 14;
                Body.Target.Stiff = 1.8f;
                Body.Target.Lid = 0;
                if (!handsFull) { Body.Target.Left = V(-0.12f, 0.52f, 0.05f); Body.Target.Right = V(0.12f, 0.52f, 0.05f); }
                return;
            }
            // Has learned something about that boot.
            if (polite && kicks > 1 && gap < 2.4f && !handsFull)
            {
                float s = Mathf.Sin(clock * 50);
                Look(Eye);
                Body.Target.Lean += V(-12, s * 3, 0);
                Body.Target.Hip.y -= 0.04f;
                Body.Target.Left = V(-0.05f, 0.4f + s * 0.006f, 0.24f); Body.Target.Right = V(0.09f, 0.33f - s * 0.006f, 0.27f);
                Body.Target.Lid = 1.3f; Body.Target.BrowTilt = 22;
                greetAgain = 5;
            }
        }

        void Move()
        {
            Vector2 speed = want == Vector2.zero ? Vector2.zero : Alone ? want : yard.Steer(this, want, goal);
            Body.Velocity = Vector2.Lerp(Body.Velocity, speed, Kit.Damp(Body.Grounded ? 8 : 1.5f, dt));
            Body.At += Body.Velocity * dt;
            if (rank < Down) Body.At = yard.KeepApart(this, Body.At, dt);
            float to = Body.Yaw;
            if (face.HasValue && (face.Value - At).sqrMagnitude > 0.0004f) { Vector2 d = face.Value - At; to = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg; }
            else if (Body.Velocity.magnitude > 0.18f) to = Mathf.Atan2(Body.Velocity.x, Body.Velocity.y) * Mathf.Rad2Deg;
            float turn = Mathf.DeltaAngle(Body.Yaw, to) * Kit.Damp(rank == Fleeing ? 11 : 6.5f, dt);
            Body.Yaw += turn;
            // Leans into bends, and the head gets there first.
            turnRate = Mathf.Lerp(turnRate, dt > 0 ? turn / dt : 0, Kit.Damp(8, dt));
            Body.Target.Lean.z -= Mathf.Clamp(turnRate * 0.05f, -12, 12) * Mathf.Clamp01(Body.Velocity.magnitude);
            if (rank < Down) Body.Target.Head.y += Mathf.Clamp(turnRate * 0.12f, -30, 30);
        }

        // ---- Building blocks ----

        /// <summary>Holds a pose for some seconds. The pose gets the share of time that has passed.</summary>
        IEnumerator For(float seconds, Action<float> pose)
        {
            for (float t = 0; t < seconds; t += dt)
            {
                if (pose != null) pose(t / seconds);
                yield return null;
            }
        }

        IEnumerator Go(Func<Vector2> to, float pace, float near = 0.18f)
        {
            // Ninjas do not walk anywhere. They arrive.
            if (yard.Antics == Ninja && rank == Working && !handsFull && !Alone && Tending < 0) yield return Sneak(to);
            float most = 4 + (to() - At).magnitude / pace * 2;
            for (float t = 0; t < most; t += dt)
            {
                Vector2 way = to() - At;
                float left = way.magnitude;
                if (left < near) break;
                goal = to();
                want = way / left * pace * Body.Look.Pace * Mathf.Clamp01(left * 2 + 0.3f);
                bool ice = yard.OnIce(At);
                if (ice && !onIce && !handsFull && rank == Working && Chance < 0.7f) { onIce = true; yield return Slip(); }
                onIce = ice;
                yield return null;
            }
        }

        IEnumerator Go(Vector2 to, float pace, float near = 0.18f) { return Go(() => to, pace, near); }

        IEnumerator Idle(float seconds)
        {
            bool cold = Chance < 0.45f;
            return For(seconds, t =>
            {
                if (!cold) return;
                // Shivers come in waves.
                float s = Mathf.Clamp01(Mathf.Sin(t * Mathf.PI * 3) * 1.6f);
                Hugging(s);
            });
        }

        void Hugging(float s)
        {
            float shake = Mathf.Sin(clock * 62) * s;
            Body.Target.Left = Vector3.Lerp(Body.Target.Left, V(0.05f, 0.14f, 0.23f), s);
            Body.Target.Right = Vector3.Lerp(Body.Target.Right, V(-0.05f, 0.17f, 0.25f), s);
            Body.Target.Lean += V(9 * s, shake * 5, shake * 1.5f);
            Body.Target.Hip += V(shake * 0.006f, -0.02f * s, 0);
            Body.Target.Head += V(8 * s, -shake * 6, 0);
            Body.Target.Lid = Mathf.Lerp(Body.Target.Lid, 0.55f, s);
            Body.Target.BrowTilt += 14 * s;
        }

        void Look(Vector3 at) { Body.Target.Head = Body.TurnTo(at); }

        Transform Thing(ref Transform t, Mesh mesh)
        {
            if (t == null) t = Kit.Make(mesh.name, mesh, Body.Root.parent);
            t.gameObject.SetActive(true);
            return t;
        }

        /// <summary>A place near the hands, for reaching at something in the world.</summary>
        Vector3 Reach(Vector3 point) { return Body.Trunk.InverseTransformPoint(point); }

        // ---- Work ----

        IEnumerator Work()
        {
            while (true)
            {
                switch (Job)
                {
                    case GnomeJob.Roller: yield return Roll(); break;
                    case GnomeJob.Sweeper: yield return Sweep(); break;
                    case GnomeJob.Boss: yield return Inspect(); break;
                    case GnomeJob.Porter: yield return Haul(); break;
                    case GnomeJob.Napper: yield return Nap(); break;
                    case GnomeJob.LadderFront: yield return Lead(); break;
                    case GnomeJob.LadderBack: yield return Follow(); break;
                    case GnomeJob.Speaker: yield return Meet(true); break;
                    case GnomeJob.Sceptic: yield return Meet(false); break;
                    default: yield return Warm(); break;
                }
                yield return null;
                if (yard.Antics != 0 && Chance < 0.7f) { LetGo(); yield return Antic(yard.Antics); }
            }
        }

        /// <summary>Packs a snowball, rolls it to the basin and heaves it over the rim.</summary>
        IEnumerator Roll()
        {
            yield return Go(yard.FreeSpot(At, 7.5f, 12.5f), 0.95f);
            Thing(ref snowball, GnomeParts.Snowball());
            snowballSize = 0.03f;
            Vector3 lump = Up(At + Body.Heading * 0.36f, 0);
            float pat = 0;
            snowball.localScale = Vector3.zero;
            yield return For(1.7f, t =>
            {
                engrossed = true;
                float beat = clock * 11, l = Mathf.Max(0, Mathf.Sin(beat)), r = Mathf.Max(0, -Mathf.Sin(beat));
                snowballSize = Mathf.Lerp(0.03f, 0.14f, Kit.Out(t));
                snowballAt = lump + Vector3.up * snowballSize * 0.85f;
                snowball.position = snowballAt;
                snowball.localScale = Vector3.one * snowballSize;
                Body.Target.Lean = V(46, (l - r) * 9, 0);
                Body.Target.Hip = V(0, -0.055f, -0.07f);
                Body.Target.Head = V(-14, 0, 0);
                Body.Target.Left = Reach(snowballAt + Body.Root.right * -0.13f + Vector3.up * (0.02f + l * 0.14f));
                Body.Target.Right = Reach(snowballAt + Body.Root.right * 0.13f + Vector3.up * (0.02f + r * 0.14f));
                if (Mathf.Floor(beat / Mathf.PI) != pat) { pat = Mathf.Floor(beat / Mathf.PI); yard.Puff(3, snowballAt, 0.08f, Vector3.up * 0.7f, 0.5f, 0.1f, 0.5f); yard.Say("Step", snowballAt, 0.1f, 1.7f, 12); }
            });

            handsFull = true;
            carry = () =>
            {
                engrossed = true;
                float push = Wave(3) * 0.5f + 0.5f, s = snowballSize;
                Body.Target.Swing = 0.25f;
                Body.Target.Lean += V(20 + s * 22 + push * 4, 0, 0);
                Body.Target.Hip += V(0, -0.02f, -0.03f);
                Body.Target.Head = V(-16, Wave(0.8f) * 10, 0);
                Body.Target.Left = Reach(snowballAt - Body.Root.forward * s * 0.72f - Body.Root.right * s * 0.55f + Vector3.up * s * 0.42f);
                Body.Target.Right = Reach(snowballAt - Body.Root.forward * s * 0.72f + Body.Root.right * s * 0.55f + Vector3.up * s * 0.42f);
                Body.Target.BrowTilt = -14;
                Body.Target.Lid = 0.7f;
            };
            after = () =>
            {
                float moved = Body.Velocity.magnitude * dt;
                snowballSize = Mathf.Min(0.31f, snowballSize + moved * 0.034f);
                Vector3 to = Up(At + Body.Heading * (snowballSize + 0.2f), snowballSize * 0.92f), step = to - snowballAt;
                snowballAt = Vector3.Lerp(snowballAt, to, Kit.Damp(16, dt));
                step.y = 0;
                if (moved > 1e-5f) snowball.rotation = Quaternion.AngleAxis(moved / snowballSize * Mathf.Rad2Deg, Body.Root.right) * snowball.rotation;
                snowball.position = snowballAt;
                snowball.localScale = Vector3.one * snowballSize;
            };
            // Between the four lamps on the rim, and everyone at a place of their own.
            float angle = Mathf.Atan2(At.x, At.y) * Mathf.Rad2Deg;
            angle = Mathf.Floor(angle / 90) * 90 + Mathf.Lerp(20, 70, Mathf.Repeat(seed * 0.618f, 1));
            Vector2 way = new Vector2(Mathf.Sin(angle * Mathf.Deg2Rad), Mathf.Cos(angle * Mathf.Deg2Rad));
            yield return Go(way * (Tuning.BasinRadius + 1.35f), 0.72f, 0.25f);
            yield return Go(() => way * (Tuning.BasinRadius + 0.5f + snowballSize * 2), 0.6f, 0.12f);

            Action hold = carry;
            carry = after = null;
            Vector3 start = snowballAt, rim = Up(way * (Tuning.BasinRadius + 0.05f), 0.5f + snowballSize * 0.9f), end = Up(way * (Tuning.BasinRadius - 0.75f), 0.1f);
            // Down for a run-up ...
            yield return For(0.42f, t =>
            {
                face = Vector2.zero; engrossed = true;
                hold();
                Body.Target.Hip = V(0, -0.075f * Kit.Smooth(t * 2), -0.05f);
                Body.Target.Scale = V(1.08f, 0.86f, 1.08f);
                Body.Target.Lid = 0.2f;
            });
            yard.Say("Wood", start, 0.1f, 1.6f, 14);
            // ... up onto the rim ...
            yield return For(0.5f, t =>
            {
                face = Vector2.zero; engrossed = true;
                want = -way * 0.75f; goal = way * (Tuning.BasinRadius + 0.55f);
                float k = Kit.Smooth(t);
                snowballAt = Vector3.Lerp(start, rim, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.12f;
                Shove(t);
            });
            // ... where it thinks about it ...
            yield return For(Between(0.6f, 1), t =>
            {
                face = Vector2.zero; engrossed = true;
                snowballAt = rim + Up(way, 0) * Mathf.Sin(t * 13) * 0.035f * (1 - t) + Vector3.up * Mathf.Abs(Mathf.Sin(t * 13)) * -0.01f;
                snowball.rotation = Quaternion.AngleAxis(Mathf.Cos(t * 13) * 40 * dt, Body.Root.right) * snowball.rotation;
                Shove(1);
                Body.Target.Hip.x += Mathf.Sin(clock * 40) * 0.006f;
            });
            // ... and in.
            yield return For(0.42f, t =>
            {
                engrossed = true;
                Vector3 p = Vector3.Lerp(rim, end, t);
                p.y = Mathf.Lerp(rim.y, end.y, t * t) + Mathf.Sin(t * Mathf.PI) * 0.1f;
                snowballAt = p;
                snowball.position = p;
                snowball.Rotate(Body.Root.right, 320 * dt, Space.World);
                Body.Target.Left = V(-0.13f, 0.4f, 0.32f);
                Body.Target.Right = V(0.13f, 0.4f, 0.32f);
                Body.Target.Lean = V(24, 0, 0);
                Body.Target.Hip.y = 0.03f;
            });
            snowball.gameObject.SetActive(false);
            yard.Puff(20, end, snowballSize * 0.6f, Vector3.up * 2.6f - Up(way, 0) * 0.4f, 1.2f, 0.24f, 0.9f);
            yard.Puff(8, end, 0.3f, Vector3.up * 0.5f, 0.8f, 0.6f, 0.9f);
            yard.Say("Thud", end, 0.22f, 1.5f, 20);
            handsFull = false;
            snowballSize = 0;
            // Dusts off the mittens, very pleased.
            yield return For(1.5f, t =>
            {
                float clap = Mathf.Abs(Mathf.Sin(clock * 9));
                Body.Target.Left = V(-0.035f - clap * 0.06f, 0.2f + Mathf.Sin(clock * 9) * 0.04f, 0.27f);
                Body.Target.Right = V(0.035f + clap * 0.06f, 0.2f - Mathf.Sin(clock * 9) * 0.04f, 0.27f);
                Body.Target.Head = V(Mathf.Sin(t * 12) * 9, 0, 8);
                Body.Target.Lid = 0.6f;
                Body.Target.Brow = 0.01f;
            });
            if (Chance < 0.6f) { Body.Jump(1.7f); yield return For(0.5f, t => Arms(0.5f)); }

            void Shove(float t)
            {
                snowball.position = snowballAt;
                Body.Target.Left = Reach(snowballAt + Up(way, 0) * snowballSize * 0.8f - Body.Root.right * snowballSize * 0.6f - Vector3.up * snowballSize * 0.35f);
                Body.Target.Right = Reach(snowballAt + Up(way, 0) * snowballSize * 0.8f + Body.Root.right * snowballSize * 0.6f - Vector3.up * snowballSize * 0.35f);
                Body.Target.Lean = V(16, Mathf.Sin(clock * 21) * 3 * t, 0);
                Body.Target.Hip = V(0, 0.035f * t, 0.02f);
                Body.Target.Scale = V(0.94f, 1.1f, 0.94f);
                Body.Target.Head = V(-22, 0, 0);
                Body.Target.Lid = 0.25f;
                Body.Target.BrowTilt = -22;
            }
        }

        /// <summary>Arms in the air, 0 to 1.</summary>
        void Arms(float up)
        {
            Body.Target.Left = Vector3.Lerp(V(-0.34f, 0.22f, 0.05f), V(-0.2f, 0.6f, 0.05f), up);
            Body.Target.Right = Vector3.Lerp(V(0.34f, 0.22f, 0.05f), V(0.2f, 0.6f, 0.05f), up);
        }

        IEnumerator Sweep()
        {
            Body.SetBroom(true);
            handsFull = true;
            carry = Shoulder;
            yield return Go(yard.FreeSpot(At, 5.5f, 15), 0.9f);
            for (int round = UnityEngine.Random.Range(2, 4); round > 0; round--)
            {
                yield return Strokes(Between(5, 8), 1);
                // A rest on the broom.
                carry = null;
                yield return For(Between(1.6f, 3), t =>
                {
                    Body.Target.Right = V(0.02f, 0.37f, 0.23f);
                    Body.Target.Left = V(-0.01f, 0.27f, 0.255f);
                    Body.Target.Lean = V(13, Wave(0.7f) * 10, 6);
                    Body.Target.Head = V(-4, Wave(0.9f) * 35, -10);
                    Body.Target.Hip = V(0.035f, -0.015f, 0);
                    Body.Target.Lid = 0.6f;
                });
            }

            void Shoulder()
            {
                Body.Target.Swing = 0.3f;
                Body.Target.Right = V(0.1f, 0.24f, 0.2f);
                Body.Target.Left = V(-0.1f, 0.1f, 0.25f);
            }
        }

        /// <summary>Broom strokes while creeping forward. Haste above 1 is for when somebody is watching.</summary>
        IEnumerator Strokes(float seconds, float haste)
        {
            Body.SetBroom(true);
            handsFull = true;
            carry = null;
            float beat = 0, last = 0;
            Vector2 way = Body.Heading;
            for (float t = 0; t < seconds; t += dt)
            {
                engrossed = haste <= 1;
                beat += dt * 4.4f * haste;
                // Slow back, quick forth.
                float s = Mathf.Sin(beat + 0.45f * Mathf.Sin(beat)), push = Mathf.Cos(beat);
                Vector3 end = V(-0.05f + s * 0.3f, -0.2f + Mathf.Max(0, -push) * 0.09f, 0.4f), grip = V(0.04f - s * 0.06f, 0.27f, 0.15f);
                Body.Target.Right = grip;
                Body.Target.Left = Vector3.Lerp(grip, end, 0.3f);
                Body.Target.Lean = V(15 + 5 * haste, s * 24, -s * 7);
                Body.Target.Head = V(6, -s * 18, 0);
                Body.Target.Hip = V(-s * 0.035f, -0.025f, -0.02f);
                Body.Target.Swing = 0;
                Body.Target.Stiff = 1 + haste * 0.3f;
                want = (way * 0.17f + new Vector2(way.y, -way.x) * Mathf.Sin(clock * 0.5f) * 0.1f) * Mathf.Max(0, push) * haste;
                goal = At + way * 3;
                face = At + way;
                float side = Mathf.Sign(s);
                if (side != last && Mathf.Abs(s) < 0.6f)
                {
                    last = side;
                    Vector3 dust = Body.Root.TransformPoint(V(0, 0.05f, 0.42f));
                    yard.Puff(5, dust, 0.1f, Body.Root.right * side * 1.4f + Vector3.up * 0.7f, 0.4f, 0.17f, 0.7f);
                    yard.Say("Hover", dust, 0.08f, 0.7f, 12);
                }
                yield return null;
            }
        }

        /// <summary>Walks up to colleagues and writes things down about them.</summary>
        IEnumerator Inspect()
        {
            Body.Hold(GnomeParts.Clipboard(), GnomeParts.Pencil());
            handsFull = true;
            carry = () =>
            {
                Body.Target.Left = V(-0.1f, 0.13f, 0.21f);
                Body.Target.Swing = 0.4f;
                Body.HoldLeft = Quaternion.Euler(-32, 22, 8);
                Body.HoldRight = Quaternion.Euler(28, 0, 24);
            };
            Gnome whom = yard.Colleague(this);
            if (whom == null) { yield return Go(yard.FreeSpot(At, 5.5f, 12), 0.75f); }
            else
            {
                float side = Between(0, 360) * Mathf.Deg2Rad;
                Vector2 beside = new Vector2(Mathf.Sin(side), Mathf.Cos(side)) * 1.15f;
                yield return Go(() => whom.At + beside, 0.9f, 0.3f);
            }
            float mood = Chance;
            // Watch, note, watch, verdict.
            for (int i = 0; i < 3; i++)
            {
                yield return For(Between(0.9f, 1.6f), t =>
                {
                    Watch();
                    Body.Target.BrowTilt = mood < 0.6f ? -16 : 6;
                    Body.Target.Head.z += 9;
                    // A boot that taps with impatience.
                    Body.Target.Hip.y += Mathf.Abs(Mathf.Sin(clock * 7)) * 0.006f;
                });
                yield return For(Between(1.1f, 1.7f), t =>
                {
                    engrossed = true;
                    if (whom != null) face = whom.At;
                    float line = Mathf.Repeat(t * 3, 1);
                    Body.Target.Left = V(-0.06f, 0.17f, 0.22f);
                    Body.Target.Right = V(-0.065f + line * 0.09f, 0.215f + Mathf.Sin(clock * 38) * 0.007f, 0.235f);
                    Body.Target.Head = V(27, -8 + line * 8, 6);
                    Body.Gaze = new Vector2(-6, 40);
                    Body.Target.Lid = 0.75f;
                });
                yard.Say("Paper", Nose, 0.06f, 1.5f, 9);
            }
            yield return For(1.3f, t =>
            {
                Watch();
                if (mood < 0.6f) { Body.Target.Head.y += Mathf.Sin(t * 20) * 24 * (1 - t * 0.5f); Body.Target.BrowTilt = -20; }
                else { Body.Target.Head.x += Mathf.Sin(t * 16) * 14; Body.Target.Brow = 0.014f; }
                Body.Target.Right = V(0.2f, 0.34f + Mathf.Sin(t * 16) * 0.03f, 0.2f);
            });

            void Watch()
            {
                if (whom == null) return;
                engrossed = true;
                face = whom.At;
                Look(Up(whom.At, 0.55f));
            }
        }

        /// <summary>Carries a tower of gifts to a better place, and then to a better one.</summary>
        IEnumerator Haul()
        {
            if (gifts == null)
            {
                gifts = new Transform[3];
                for (int i = 0; i < 3; i++) { gifts[i] = Kit.Make("Gift", GnomeParts.Gift(i), Body.Root.parent); gifts[i].gameObject.SetActive(false); }
            }
            yield return Go(yard.FreeSpot(At, 6, 14), 1);
            foreach (Transform t in gifts) t.gameObject.SetActive(true);
            giftSize = default;
            giftsDown = 1;
            giftFoot = Up(At + Body.Heading * 0.44f, 0);
            for (int i = 0; i < 3; i++) giftAt[i] = new Spring3 { Value = giftFoot + Vector3.up * i * 0.15f };
            handsFull = true;
            carry = CarryGifts;
            after = StackGifts;
            yard.Puff(8, giftFoot, 0.15f, Vector3.up, 0.5f, 0.2f, 0.6f);
            yield return For(0.7f, t => engrossed = true);
            while (true)
            {
                yield return For(0.55f, t => { engrossed = true; giftsDown = 1; });
                yield return For(0.5f, t => { engrossed = true; giftsDown = 1 - Kit.Smooth(t); });
                giftsDown = 0;
                yard.Say("Paper", giftFoot, 0.08f, 0.8f, 12);
                yield return Go(yard.FreeSpot(At, 6, 15), 0.72f);
                yield return For(0.7f, t => { engrossed = true; giftsDown = Kit.Smooth(t); });
                giftsDown = 1;
                yard.Say("Wood", giftFoot, 0.09f, 1.4f, 12);
                // Steps back, looks at it, is not convinced.
                float tilt = Chance < 0.5f ? 13 : -13;
                Action hold = carry;
                carry = null;
                if (yard.Antics == Dancer) yield return Dance(4.8f);
                if (yard.Antics == Dramatic) yield return Declaim(false);
                yield return For(Between(2, 3.2f), t =>
                {
                    face = new Vector2(giftFoot.x, giftFoot.z);
                    engrossed = t < 0.6f;
                    Look(giftFoot + Vector3.up * 0.3f);
                    Body.Target.Head.z = tilt * Mathf.Sign(Mathf.Sin(t * 7));
                    Body.Target.Right = V(0.1f, 0.3f + Mathf.Sin(clock * 9) * 0.015f, 0.21f);
                    Body.Target.Left = V(0.03f, 0.11f, 0.24f);
                    Body.Target.BrowTilt = 10;
                });
                carry = hold;
            }
        }

        void CarryGifts()
        {
            float d = giftsDown, stagger = Wave(1.9f) * Mathf.Clamp01(Body.Velocity.magnitude * 1.5f);
            Body.Target.Swing = 0.1f;
            Body.Target.Lean = V(Mathf.Lerp(-13, 21, d), stagger * 5, stagger * 8);
            Body.Target.Hip += V(stagger * 0.03f, -0.105f * d - 0.01f, Mathf.Lerp(0.02f, -0.09f, d));
            // Peeks past the tower.
            Body.Target.Head = Vector3.Lerp(V(6, -20 * Mathf.Sign(Wave(0.4f)), -16 * Mathf.Sign(Wave(0.4f))), V(6, 0, 0), d);
            float y = Mathf.Lerp(0.06f, -0.03f, d), z = Mathf.Lerp(0.25f, 0.31f, d);
            Body.Target.Left = V(-0.14f, y, z);
            Body.Target.Right = V(0.14f, y, z);
        }

        void StackGifts()
        {
            float s = giftSize.To(1, 3, 0.4f, dt), size = Body.Look.Size * 0.9f;
            if (giftsDown < 1)
            {
                Vector3 held = (Body.Hand(0) + Body.Hand(1)) * 0.5f + Up(Body.Heading, 0) * Mathf.Lerp(0.13f, 0.19f, giftsDown) + Vector3.down * 0.05f;
                giftFoot = Vector3.Lerp(held, new Vector3(held.x, 0, held.z), Kit.Smooth((giftsDown - 0.5f) * 2));
                giftFoot.y = Mathf.Max(0, giftFoot.y);
            }
            Vector3 below = giftFoot;
            Quaternion turn = Quaternion.Euler(0, Body.Yaw, 0);
            for (int i = 0; i < 3; i++)
            {
                // Each box chases the one below it, so the tower whips.
                Vector3 at = i == 0 && giftsDown < 1 ? below : giftAt[i].To(below, 4.6f - i * 1.1f, 0.13f, dt);
                Vector3 slip = Vector3.ClampMagnitude(new Vector3(at.x - below.x, 0, at.z - below.z), 0.1f);
                at = new Vector3(below.x + slip.x, below.y, below.z + slip.z);
                giftAt[i].Value = at;
                Quaternion lean = Quaternion.FromToRotation(Vector3.up, Vector3.up + slip * 1.8f) * turn * Quaternion.Euler(0, i * 9 - 8, 0);
                gifts[i].SetPositionAndRotation(at, lean);
                gifts[i].localScale = Vector3.one * Mathf.Max(0.01f, s * size);
                below = at + lean * Vector3.up * (i == 0 ? 0.2f : 0.17f) * s * size;
            }
        }

        // ---- Two gnomes, one ladder ----

        bool HasMate { get { return Mate != null && !Mate.Gone && Mate.rank == Working && yard.IsHired(Mate); } }

        Vector3 ShoulderPoint { get { return Body.Trunk.TransformPoint(0.19f, 0.345f, 0.03f); } }

        void BearLadder()
        {
            Body.Target.Right = V(0.2f, 0.42f, 0.13f);
            Body.Target.Lean.z += 5;
            Body.Target.Head.z += 9;
            Body.Target.Swing = 0.6f;
        }

        IEnumerator Lead()
        {
            if (!HasMate) { yield return Sweep(); yield break; }
            yield return Go(yard.FreeSpot(At, 6, 13), 0.9f);
            atPost = true;
            for (float t = 0; t < 14 && !(HasMate && Mate.atPost); t += dt)
            {
                Look(Up(Mate.At, 0.6f));
                Body.Target.Left = V(-0.17f, 0.06f, 0.1f);
                Body.Target.Hip.y += Mathf.Abs(Mathf.Sin(clock * 6)) * 0.008f;
                yield return null;
            }
            if (!(HasMate && Mate.atPost)) yield break;
            Thing(ref ladder, GnomeParts.Ladder());
            ladder.localScale = Vector3.one;
            ladderOut = handsFull = true;
            var grow = new Spring();
            var bounce = new Spring();
            carry = BearLadder;
            after = () =>
            {
                if (!HasMate || !Mate.atPost) { ladderOut = false; return; }
                Vector3 a = ShoulderPoint, b = Mate.ShoulderPoint, way = a - b;
                float dip = bounce.To((a.y + b.y) * 0.5f, 2.4f, 0.18f, dt) - (a.y + b.y) * 0.5f;
                ladder.SetPositionAndRotation((a + b) * 0.5f + Vector3.up * (0.03f + Mathf.Clamp(dip, -0.05f, 0.08f)), Quaternion.LookRotation(way));
                ladder.localScale = Vector3.one * Mathf.Max(0.02f, grow.To(1, 2.8f, 0.45f, dt));
            };
            bounce.Value = 0.6f;
            for (int leg = 0; leg < 5 && ladderOut; leg++)
            {
                Vector2 to = yard.FreeSpot(At, 6, 14);
                float left = 12;
                while (ladderOut && (to - At).magnitude > 0.4f && left > 0)
                {
                    left -= dt;
                    goal = to;
                    want = (to - At).normalized * 0.8f;
                    yield return null;
                }
                if (!ladderOut) break;
                // Stops without telling anyone.
                Mate.nudged = 0.22f;
                yield return For(0.3f, null);
                if (!ladderOut) break;
                yard.Say("Wood", ShoulderPoint, 0.14f, 1.1f, 18);
                if (Chance < 0.5f) yard.Speak(Mate, GnomeLines.Ladder, this);
                Body.Kick(V(220, 60, 0), V(-260, 0, 0), 1);
                Body.Velocity += Body.Heading * 1.5f;
                fright = 0.35f;
                yield return For(0.5f, t => { Body.Target.Lean = V(20, 0, 0); });
                yield return For(1.9f, t =>
                {
                    // Looks round and shakes a fist.
                    engrossed = true;
                    Look(Up(Mate.At, 0.65f));
                    Body.Target.Lean.y -= 26;
                    Body.Target.BrowTilt = -24;
                    Body.Target.Left = V(-0.27f, 0.45f + Mathf.Sin(clock * 24) * 0.05f, -0.02f);
                    Body.Target.Hip.y += Mathf.Abs(Mathf.Sin(clock * 12)) * 0.012f;
                });
            }
            LetGo();
            yield return Idle(1);
        }

        float nudged;

        IEnumerator Follow()
        {
            if (!HasMate) { yield return Sweep(); yield break; }
            yield return Go(() => Mate.At - Mate.Body.Heading * 1.72f, 1.05f, 0.35f);
            for (float t = 0; t < 12 && HasMate; t += dt)
            {
                atPost = HasMate && Mate.atPost;
                if (Mate.ladderOut) break;
                face = Mate.At;
                yield return null;
            }
            handsFull = true;
            bool shrugged = false;
            float shrug = 0;
            while (HasMate && Mate.ladderOut)
            {
                atPost = true;
                Vector2 line = Mate.At - At;
                float gap = line.magnitude;
                Vector2 to = Mate.At - line / Mathf.Max(gap, 0.01f) * 1.72f;
                BearLadder();
                if (nudged > 0) { nudged -= dt; want = line / gap * 1.5f; shrugged = false; }
                else if (Mathf.Abs(gap - 1.72f) > 0.12f)
                {
                    goal = to;
                    want = (to - At).normalized * Mathf.Clamp(Mathf.Abs(gap - 1.72f) * 5, 0.3f, 1.5f);
                }
                else if (Mate.Body.Velocity.magnitude < 0.1f && !shrugged) { shrugged = true; shrug = 1.4f; }
                face = Mate.At;
                if (shrug > 0)
                {
                    shrug -= dt;
                    Body.Target.Left = V(-0.33f, 0.2f, 0.16f);
                    Body.Target.Hip.y += 0.012f;
                    Body.Target.Head.z = 17;
                    Body.Target.Brow = 0.02f;
                }
                yield return null;
            }
            atPost = false;
            yield return Idle(0.8f);
        }

        // ---- The flip chart ----

        /// <summary>A meeting that never ends. Both sides read their part from the clock of the easel.</summary>
        IEnumerator Meet(bool speaks)
        {
            if (!HasMate && !speaks) { yield return Sweep(); yield break; }
            Vector2 easel = yard.EaselAt, spot = easel + yard.EaselWay(speaks ? new Vector2(0.78f, 0.42f) : new Vector2(-0.3f, 1.3f));
            yield return Go(spot, 0.95f, 0.12f);
            if (speaks) Body.Hold(GnomeParts.Pointer(), null);
            for (float t = 0; t < 40; t += dt)
            {
                engrossed = true;
                float beat = yard.Meeting % Gnomes.MeetingRound, quick = clock * 1.0f;
                bool paired = HasMate;
                Vector3 chart = Up(easel, 0.8f), other = paired ? Up(Mate.At, 0.65f) : chart;
                if ((spot - At).magnitude > 0.15f) { want = (spot - At) * 2; goal = spot; }
                face = speaks ? easel + yard.EaselWay(new Vector2(0.1f, 1.9f)) : easel;
                Body.HoldLeft = Quaternion.Slerp(Body.HoldLeft, Quaternion.FromToRotation(Vector3.up, V(-0.35f, 0.8f, 0.4f)), Kit.Damp(9, dt));
                if (beat < 4.5f)
                {
                    if (speaks)
                    {
                        // Up the line with the pointer, with a tap for each bar.
                        float tap = Mathf.Abs(Mathf.Sin(beat * 4)), rise = beat / 4.5f;
                        Body.Target.Left = V(-0.27f, 0.2f + rise * 0.18f, 0.03f + tap * 0.05f);
                        Body.HoldLeft = Quaternion.Slerp(Body.HoldLeft, Quaternion.FromToRotation(Vector3.up, V(-1, 0.1f + rise * 0.8f, -0.25f + tap * 0.3f)), Kit.Damp(16, dt));
                        Body.Target.Right = V(0.3f, 0.24f + Mathf.Sin(quick * 5) * 0.07f, 0.17f);
                        Body.Target.Lean = V(-4, -14 + Mathf.Sin(quick * 2.5f) * 7, 4);
                        Look(beat % 1.6f < 0.8f ? chart : other);
                        Body.Target.Brow = 0.014f;
                    }
                    else { Folded(); Look(beat % 2 < 1.1f ? chart : other); Body.Target.Head.z += 8; Body.Target.BrowTilt = -10; }
                }
                else if (beat < 8)
                {
                    if (speaks)
                    {
                        Look(other);
                        Body.Target.Left = V(-0.22f, 0.02f, 0.1f);
                        Body.Target.Right = V(0.2f, 0.06f, 0.06f);
                        Body.Target.Head.y += Mathf.Sin(quick * 11) * 13;
                        Body.Target.BrowTilt = -14;
                    }
                    else
                    {
                        // Everything about this is wrong.
                        float a = Mathf.Sin(quick * 7.5f), b = Mathf.Sin(quick * 5.3f + 1);
                        Body.Target.Left = V(-0.24f - a * 0.05f, 0.27f + a * 0.12f, 0.2f);
                        Body.Target.Right = V(0.24f + b * 0.05f, 0.27f + b * 0.12f, 0.2f);
                        Body.Target.Lean = V(9 + a * 5, b * 12, 0);
                        Look(beat % 1.4f < 0.7f ? other : chart);
                        Body.Target.Head.x += a * 7;
                        Body.Target.BrowTilt = -18;
                    }
                }
                else if (beat < 10.5f && paired)
                {
                    // Both at once, louder each time.
                    face = Mate.At;
                    Look(other);
                    float a = Mathf.Sin(beat * 13 + (speaks ? 0 : 2));
                    Body.Target.Lean = V(17 + a * 6, 0, 0);
                    Body.Target.Left = V(-0.25f, 0.3f + a * 0.13f, 0.17f);
                    Body.Target.Right = V(0.25f, 0.3f - a * 0.13f, 0.17f);
                    Body.Target.BrowTilt = -27;
                    Body.Target.Lid = 1.25f;
                    float turn = Mathf.Repeat(beat * 1.3f + (speaks ? 0 : 0.5f), 1);
                    if (turn < 0.1f) Body.Jump(1.15f);
                }
                else
                {
                    // The page turns. Silence.
                    Look(chart);
                    if (speaks && beat < 11.6f) { Body.Target.Right = V(-0.1f, 0.5f, 0.2f); Body.Target.Lean.y = -28; }
                    else if (speaks) { Body.Target.Head.z = 12; Body.Target.Brow = 0.018f; }
                    else { Body.Target.Right = V(0.08f, 0.33f + Mathf.Sin(quick * 8) * 0.012f, 0.2f); Body.Target.Left = V(0.02f, 0.13f, 0.24f); Body.Target.Head.z = -13; }
                }
                yield return null;
            }
        }

        void Folded()
        {
            Body.Target.Left = V(0.06f, 0.15f, 0.24f);
            Body.Target.Right = V(-0.06f, 0.19f, 0.25f);
            Body.Target.Lean.x -= 5;
        }

        // ---- Breaks ----

        /// <summary>Warms the front, warms the back, has a coffee.</summary>
        IEnumerator Warm()
        {
            int which = yard.FireOf(Post);
            float angle = seed * 2.1f;
            var stand = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * 1.22f;
            Vector2 fire = Vector2.zero;
            yield return Go(() => yard.FireAt(which) + stand, 0.9f, 0.14f);
            if (yard.FireOut(which) > 0)
            {
                // Out. Stares at it, shivers and hopes for somebody else.
                yard.Speak(this, GnomeLines.FireOut);
                yield return For(Between(4, 7), t => { Stay(); Hugging(Mathf.Clamp01(Mathf.Sin(t * 12) * 1.5f + 0.7f)); });
                yield break;
            }
            yield return For(Between(4, 6), t =>
            {
                Stay();
                float rub = Mathf.Clamp01(Mathf.Sin(t * 14) * 2), s = Mathf.Sin(clock * 17) * 0.03f;
                Body.Target.Left = Vector3.Lerp(V(-0.11f, 0.29f + Wave(1.7f) * 0.02f, 0.31f), V(-0.025f, 0.2f + s, 0.27f), rub);
                Body.Target.Right = Vector3.Lerp(V(0.11f, 0.29f - Wave(1.7f) * 0.02f, 0.31f), V(0.025f, 0.2f - s, 0.27f), rub);
                Body.Target.Lean = V(8, 0, Wave(2.4f) * 5);
                Body.Target.Hip.x = Wave(2.4f, 1.6f) * 0.03f;
                Body.Target.Lid = 0.75f;
            });
            // The other side, with a wiggle.
            yield return For(Between(3.5f, 5), t =>
            {
                Stay();
                face = At * 2 - fire;
                engrossed = t > 0.25f;
                float w = Mathf.Sin(clock * 6);
                Body.Target.Lean = V(27, w * 9, w * 4);
                Body.Target.Hip = V(w * 0.045f, -0.02f, -0.045f);
                Body.Target.Head = V(-26, -w * 8, 0);
                Body.Target.Left = V(-0.2f, 0.02f, -0.05f);
                Body.Target.Right = V(0.2f, 0.02f, -0.05f);
                Body.Target.Lid = 0.12f;
                Body.Target.Brow = 0.02f;
            });
            Body.Hold(null, GnomeParts.Mug());
            handsFull = true;
            for (int sip = 0; sip < 3; sip++)
            {
                yield return For(Between(1.2f, 2.2f), t =>
                {
                    Stay();
                    Body.HoldRight = Quaternion.Euler(0, 40, 0);
                    Body.Target.Right = V(0.08f, 0.17f, 0.23f);
                    Body.Target.Left = V(-0.02f, 0.14f, 0.24f);
                    if (Chance < dt * 5) yard.Mist(Body.Hand(1) + Vector3.up * 0.1f, Vector3.up * 0.35f);
                });
                yield return For(1.1f, t =>
                {
                    Stay();
                    float up = Kit.Smooth(t * 4) * Kit.Smooth((1 - t) * 4);
                    Body.HoldRight = Quaternion.Euler(-52 * up, 40, 0);
                    Body.Target.Right = Vector3.Lerp(V(0.08f, 0.17f, 0.23f), V(0.045f, 0.35f, 0.25f), up);
                    Body.Target.Left = Vector3.Lerp(V(-0.02f, 0.14f, 0.24f), V(-0.04f, 0.33f, 0.24f), up);
                    Body.Target.Head = V(-20 * up, 0, 0);
                    Body.Target.Lid = 1 - up;
                });
                // Aaah.
                yard.Mist(Nose, Up(Body.Heading, 0.3f) * 0.6f);
                Body.Kick(V(-60, 0, 0), V(0, 0, 0), -0.8f);
            }
            Body.Hold(null, null);
            handsFull = false;
            yield return Idle(1.5f);

            // Beside the fire, wherever it goes.
            void Stay()
            {
                fire = yard.FireAt(which);
                face = fire;
                Vector2 way = fire + stand - At;
                if (way.magnitude > 0.3f) { want = way * 2.5f; goal = fire + stand; }
            }
        }

        /// <summary>Asleep against the crates until somebody comes, and then very busy.</summary>
        IEnumerator Nap()
        {
            Vector2 seat = yard.CratesAt(Post, 0.5f), front = yard.CratesAt(Post, 0.95f), away = yard.CratesAt(Post, 3);
            yield return Go(front, 0.8f, 0.12f);
            yield return For(0.5f, t => face = away);
            // Is anyone looking?
            yield return For(1.2f, t => { face = away; engrossed = true; Body.Target.Head = V(0, Mathf.Sin(t * 6.3f) * 65, 0); Body.Target.Lid = 1.2f; });
            asleep = true;
            Vector2 stand = At;
            float drop = Chance;
            yield return For(0.75f, t => { Body.At = Vector2.Lerp(stand, seat, Kit.Smooth(t * 1.3f)); Slump(Kit.Smooth(t * 1.4f), 0); });
            yard.Puff(6, Foot, 0.2f, Vector3.up * 0.5f, 0.5f, 0.2f, 0.6f);
            float bubbleAt = 0, seen = 0, breath = 0;
            Thing(ref bubble, GnomeParts.Bubble());
            bubble.SetParent(Body.Head, false);
            bubble.localPosition = V(0.02f, 0.045f, 0.195f);
            bubble.localRotation = Quaternion.Euler(20, 12, 0);
            while (seen < 0.35f)
            {
                breath += dt * 1.5f;
                float air = 0.5f - 0.5f * Mathf.Cos(breath);
                bubbleAt = Mathf.Lerp(bubbleAt, air, Kit.Damp(6, dt));
                bubble.localScale = Vector3.one * (0.008f + bubbleAt * 0.05f);
                Slump(1, air);
                float gap = (PlayerAt - At).magnitude;
                Vector2 look = new Vector2(Mathf.Sin(yard.Now.Yaw * Mathf.Deg2Rad), Mathf.Cos(yard.Now.Yaw * Mathf.Deg2Rad));
                bool caught = yard.Now.Playing && (gap < 4.5f || gap < 11 && Vector2.Dot((At - PlayerAt) / gap, look) > 0.985f && breath > 6);
                seen = caught ? seen + dt : 0;
                yield return null;
            }
            // Caught.
            bubble.gameObject.SetActive(false);
            yard.Say("Pop", Nose, 0.16f, 1.5f, 16);
            yard.Speak(this, GnomeLines.Caught, null, true);
            greetAgain = 14;
            yield return For(0.3f, t => { Slump(1, 0); Body.Target.Lid = 1.4f; Body.Target.Head = V(-6, 0, 0); Body.Target.Brow = 0.026f; });
            asleep = false;
            Body.Jump(2.6f);
            Body.Velocity = Body.Heading * 1.1f;
            yard.Say("Spring", Foot, 0.12f, 1.4f, 16);
            fright = 0.45f;
            yield return For(0.55f, null);
            float calm = 0;
            while (calm < 4)
            {
                yield return Strokes(1.3f, 2.3f);
                bool gone = (PlayerAt - At).magnitude > 10;
                calm = gone ? calm + 1.3f : 0;
                // Whistles at the sky, and checks whether it worked.
                yield return For(gone ? 0.6f : 0.45f, t => { Look(Eye); Body.Target.Lid = 1.3f; Body.Target.Right = V(0.05f, 0.27f, 0.2f); Body.Target.Left = V(-0.03f, 0.16f, 0.24f); });
            }
            Body.SetBroom(false);
            handsFull = false;

            void Slump(float s, float air)
            {
                face = away;
                engrossed = true;
                Body.Target.Loose = s > 0.15f;
                Body.Target.FootLeft = V(-0.13f, 0.035f + 0.05f * (1 - s), 0.32f * s + 0.05f);
                Body.Target.FootRight = V(0.11f, 0.035f, 0.36f * s + 0.05f);
                Body.Target.Hip = V(0, -0.115f * s, -0.03f * s);
                Body.Target.Lean = V(-20 * s - air * 4, 0, 5 * s);
                Body.Target.Head = V(24 * s - air * 9, 8 * drop, (drop < 0.5f ? 16 : -16) * s);
                Body.Target.Left = Vector3.Lerp(Body.Target.Left, V(-0.09f, 0.07f + air * 0.015f, 0.22f), s);
                Body.Target.Right = Vector3.Lerp(Body.Target.Right, V(0.09f, 0.09f + air * 0.015f, 0.225f), s);
                Body.Target.Scale = V(1 + air * 0.045f, 1 + air * 0.02f, 1 + air * 0.045f);
                Body.Target.Lid = 1 - s;
            }
        }

        // ---- Mishaps ----

        /// <summary>Pushed aside: a few hasty steps with the arms going round.</summary>
        IEnumerator Stumble(Vector2 shove)
        {
            Body.Velocity = shove;
            Body.Kick(V(-70, 0, 60 * (Chance - 0.5f)), V(-90, 0, 0), 0.8f);
            if (yard.Antics == Clumsy) { yield return Topple(Up(shove, 1.6f), Vector3.Cross(Vector3.up, Up(shove, 0)) * 2.4f); yield break; }
            if (yard.Antics == Dramatic) { yield return Faint(); yield break; }
            // Behind you.
            if (yard.Antics == Ninja) { yield return Vanish(PlayerAt - new Vector2(Mathf.Sin(yard.Now.Yaw * Mathf.Deg2Rad), Mathf.Cos(yard.Now.Yaw * Mathf.Deg2Rad)) * 1.5f, 0); yield break; }
            yield return For(0.65f, t =>
            {
                want = shove * (1 - t); goal = At + shove;
                face = PlayerAt;
                float a = clock * 22;
                Body.Target.Swing = 0;
                Body.Target.Lean = V(-14 * (1 - t), Mathf.Sin(a * 0.5f) * 10, Mathf.Sin(a * 0.6f) * 12 * (1 - t));
                Body.Target.Left = V(-0.34f, 0.3f + Mathf.Sin(a) * 0.17f, Mathf.Cos(a) * 0.15f);
                Body.Target.Right = V(0.34f, 0.3f - Mathf.Sin(a) * 0.17f, -Mathf.Cos(a) * 0.15f);
                Body.Target.Lid = 1.4f; Body.Target.Brow = 0.024f;
                if (yard.Antics == Dancer) { face = null; Body.Yaw += 1100 * (1 - t) * dt; Arms(0.8f); }
            });
            yield return For(0.7f, t => { face = PlayerAt; Look(Eye); Body.Target.BrowTilt = -18; Body.Target.Brow = -0.006f; Body.Target.Left = V(-0.2f, 0.06f, 0.05f); Body.Target.Right = V(0.2f, 0.06f, 0.05f); });
        }

        /// <summary>Head over heels through the air. What hangs on the body follows gravity, not the plan.</summary>
        IEnumerator Tumble(Vector3 speed, Topic gripe, bool kicked)
        {
            Vector3 across = Vector3.Cross(Vector3.up, speed).normalized;
            Body.Throw(speed, across * (3 + speed.magnitude * Between(0.7f, 1.2f)) + UnityEngine.Random.insideUnitSphere * (kicked ? 1.6f : 3.5f));
            Body.Flight.Bounce = kicked ? 0.72f : 0.42f;
            Body.LoseHat(speed * (kicked ? 0.3f : 0.45f) + Vector3.up * Between(2, 3.4f) + UnityEngine.Random.insideUnitSphere);
            yard.Puff(kicked ? 18 : 8, Body.Flight.Centre, 0.2f, Vector3.up * 0.6f, 1.4f, 0.2f, 0.6f);
            yard.Say(kicked ? "GnomeKick" : "GnomeHit", Nose, kicked ? 0.55f : 0.4f, Voice * (kicked ? 1 : 1.25f), 20);
            // Folded around the boot for a moment.
            if (kicked) Body.Kick(V(-420, 0, 0), V(260, 0, 0), -4);
            yard.Witnessed(this);
            float under = 0, flown = 0, trail = 0;
            bool shouted = !kicked;
            while (!Body.Flight.Still)
            {
                flown += dt;
                Limp();
                if (!shouted && flown > 0.22f) { shouted = true; if (!yard.Speak(this, GnomeLines.Flying, null, true)) yard.Say("GnomeFly", Nose, 0.45f, Voice, 30); }
                if (kicked && (trail -= dt) < 0 && Body.Flight.Speed.sqrMagnitude > 12) { trail = 0.035f; yard.Puff(2, Body.Flight.Centre, 0.09f, Body.Flight.Speed * 0.12f, 0.25f, 0.17f, 0.7f); }
                // A big ball that catches up wins.
                bool caught = (At - yard.Now.Ball).magnitude < Mathf.Sqrt(yard.Now.Diameter * 0.42f) * 0.8f && Body.Flight.Centre.y < 0.6f && yard.Now.Diameter > 1.6f;
                under = caught ? under + dt : 0;
                if (under > 0.25f) { Body.Settle(); yield return Flattened(); yield break; }
                yield return null;
            }
            yield return Rise(kicked ? Between(1.1f, 1.5f) : Between(0.5f, 1.2f), kicked);
            yield return Shake(0.6f);
            rank = Fleeing;
            yield return FetchHat(kicked ? 1.9f : 1);
            if (kicked) yield return Confront(gripe);
            else yield return Complain(gripe);
        }

        /// <summary>Stars that go round the head, three of them.</summary>
        void Dizzy()
        {
            if ((starIn -= dt) > 0) return;
            starIn = 0.05f;
            for (int i = 0; i < 3; i++)
            {
                float a = clock * 5.5f + i * Mathf.PI * 2 / 3;
                yard.Star(Body.Head.position + V(Mathf.Cos(a) * 0.24f, 0.27f + Mathf.Sin(a * 2) * 0.02f, Mathf.Sin(a) * 0.24f), Vector3.up * 0.1f);
            }
        }

        /// <summary>Marches back to whoever did that, steam and all, and has a word with the kneecaps.</summary>
        IEnumerator Confront(Topic gripe)
        {
            float steam = 0;
            for (float t = 0; t < 5 && (PlayerAt - At).magnitude > 1.85f && (PlayerAt - At).magnitude < 13; t += dt)
            {
                want = (PlayerAt - At).normalized * 2.5f;
                goal = PlayerAt;
                Stomp();
                yield return null;
            }
            // Out of reach, but not out of earshot.
            if ((PlayerAt - At).magnitude > 4) { yield return Complain(gripe); yield break; }
            yard.Speak(this, gripe, null, true);
            float next = 0.2f;
            yield return For(2.3f, t =>
            {
                face = PlayerAt;
                Look(Eye);
                Steam();
                // Up on the toes with every word, and a finger that goes with it.
                float jab = Mathf.Abs(Mathf.Sin(clock * 8.5f));
                Body.Target.Stiff = 1.5f;
                Body.Target.Hip = V(0, jab * 0.03f, 0.02f);
                Body.Target.Lean = V(4 + jab * 9, Mathf.Sin(clock * 4) * 8, 0);
                Body.Target.Right = V(0.13f, 0.38f + jab * 0.07f, 0.2f + jab * 0.13f);
                Body.Target.Left = V(-0.23f, 0.05f, 0);
                Body.Target.BrowTilt = -26; Body.Target.Brow = -0.008f;
                Body.Target.Lid = 0.85f;
                if (t > next && Body.Grounded) { next += 0.42f; Body.Jump(1.25f); }
            });
            // Snow on the boots. That will teach them.
            bool swung = false;
            yield return For(0.75f, t =>
            {
                face = PlayerAt;
                Look(Eye);
                float swing = t < 0.45f ? -Kit.Smooth(t / 0.45f) : Mathf.Lerp(-1, 1.1f, Kit.Out((t - 0.45f) / 0.22f));
                Body.Target.Stiff = 2.4f;
                Body.Target.Loose = true;
                Body.Target.FootLeft = V(-0.08f, 0.03f, 0.05f);
                Body.Target.FootRight = V(0.09f, 0.08f + Mathf.Abs(swing) * 0.08f, 0.05f + swing * 0.28f);
                Body.Target.Lean = V(-swing * 12, swing * 14, 5);
                Body.Target.Left = V(-0.34f, 0.3f, swing * 0.15f); Body.Target.Right = V(0.34f, 0.26f, -swing * 0.2f);
                Body.Target.BrowTilt = -26;
                if (t < 0.52f || swung) return;
                swung = true;
                yard.Puff(16, Foot + Up(Body.Heading, 0.3f) * 0.35f, 0.08f, Up(Body.Heading, 0.75f) * 2.6f, 0.6f, 0.16f, 0.7f);
                yard.Say("Step", Foot, 0.4f, 1.2f, 16);
            });
            // Off with a straight back.
            Vector2 away = At + (At - PlayerAt).normalized * 4;
            for (float t = 0; t < 1.5f; t += dt) { want = (away - At).normalized * 1.7f; goal = away; Stomp(); Body.Target.Head = V(-12, 0, 0); yield return null; }

            void Stomp()
            {
                Steam();
                float beat = Mathf.Sin(clock * 12);
                Body.Target.Swing = 0.3f;
                Body.Target.Stiff = 1.5f;
                Body.Target.Lean = V(16, 0, beat * 7);
                Body.Target.Hip.y += Mathf.Abs(beat) * 0.016f;
                Body.Target.Left = V(-0.27f, 0.0f, 0.05f); Body.Target.Right = V(0.27f, 0.0f, 0.05f);
                if (!Alone) Look(Eye);
                Body.Target.BrowTilt = -28; Body.Target.Brow = -0.01f; Body.Target.Lid = 0.7f;
            }
            void Steam()
            {
                if ((steam -= dt) > 0) return;
                steam = 0.13f;
                foreach (int x in new[] { -1, 1 }) yard.Mist(Body.Head.TransformPoint(x * 0.17f, 0.1f, 0), Body.Head.TransformDirection(x * 1.1f, 0.5f, 0));
            }
        }

        /// <summary>The pose of a body in flight.</summary>
        void Limp()
        {
            hurt -= dt;
            // Down as the body feels it.
            Vector3 down = Quaternion.Inverse(Body.Root.rotation) * Vector3.down;
            float whirl = Mathf.Clamp01(Body.Flight.Spin.magnitude / 9), a = clock * 19;
            Body.Target.Stiff = 0.75f;
            Body.Target.Loose = true;
            Body.Target.Hip = Body.Target.Lean = Vector3.zero;
            Body.Target.Lie = 0;
            Body.Target.Left = V(-0.15f, 0.27f, 0) + (V(-0.75f, Mathf.Sin(a) * whirl, Mathf.Cos(a) * whirl) + down * 0.9f).normalized * 0.3f;
            Body.Target.Right = V(0.15f, 0.27f, 0) + (V(0.75f, Mathf.Cos(a) * whirl, Mathf.Sin(a) * whirl) + down * 0.9f).normalized * 0.3f;
            Body.Target.FootLeft = V(-0.11f - whirl * 0.05f, 0.05f, 0.04f) + V(down.x * 0.05f, 0, down.z * 0.12f + Mathf.Sin(a * 0.8f) * 0.07f * whirl);
            Body.Target.FootRight = V(0.11f + whirl * 0.05f, 0.05f, 0.04f) + V(down.x * 0.05f, 0, down.z * 0.12f - Mathf.Sin(a * 0.8f) * 0.07f * whirl);
            Body.Target.Head = V(down.z * 38, 0, -down.x * 28);
            Body.Target.Lid = hurt > 0 ? 0 : 1.45f;
            Body.Target.Brow = 0.024f; Body.Target.BrowTilt = 20;
        }

        /// <summary>From wherever the body has come to rest back onto the boots.</summary>
        IEnumerator Rise(float daze, bool stars = false)
        {
            GnomeBody.Landing how = Body.Settle();
            if (how == GnomeBody.Landing.Feet)
            {
                // Did not expect that either.
                yield return For(0.5f, t => { Body.Target.Lean = V(0, 0, Mathf.Sin(t * 16) * 14 * (1 - t)); Arms(0.6f); Body.Target.Lid = 1.4f; });
                yield break;
            }
            if (how == GnomeBody.Landing.Front)
            {
                yield return For(daze, t =>
                {
                    if (stars) Dizzy();
                    Body.Target.Loose = true;
                    Body.Target.Lie = 90;
                    float twitch = Mathf.Sin(clock * 22) * Mathf.Clamp01(1 - t * 2.5f) * 0.05f;
                    Body.Target.FootLeft = V(-0.15f, 0.05f + twitch, -0.02f); Body.Target.FootRight = V(0.15f, 0.05f - twitch, 0);
                    Body.Target.Left = V(-0.4f, 0.36f, 0.05f); Body.Target.Right = V(0.36f, 0.5f, 0.05f);
                    // A face full of snow comes up and looks about.
                    float up = Kit.Smooth(t * 3 - 1.4f);
                    Body.Target.Head = V(12 - 62 * up, Mathf.Sin(t * 9) * 40 * up, 0);
                    Body.Target.Lid = up > 0.5f ? 1.2f : 0;
                });
                yield return For(0.26f, t => { Body.Target.Loose = true; Body.Target.Lie = 78; Body.Target.Hip = V(0, 0.02f, -0.06f); Body.Target.Head = V(-30, 0, 0); Body.Target.Left = V(-0.16f, 0.3f, 0.27f); Body.Target.Right = V(0.16f, 0.3f, 0.27f); });
            }
            else
            {
                Vector2 lying = At, sitting = At - Body.Heading * (0.3f * Body.Look.Size);
                // Sits up with the world still turning.
                yield return For(0.4f + daze, t =>
                {
                    if (stars) Dizzy();
                    float s = Kit.Smooth(t * (0.4f + daze) / 0.4f), round = clock * 7;
                    Body.At = Vector2.Lerp(lying, sitting, s);
                    Body.Target.Loose = true;
                    Body.Target.Lie = -90 * (1 - s);
                    Body.Target.Stiff = 1.2f;
                    Body.Target.FootLeft = V(-0.14f, 0.05f, 0.34f); Body.Target.FootRight = V(0.13f, 0.05f, 0.36f);
                    Body.Target.Hip = V(0, -0.115f * s, -0.03f);
                    Body.Target.Lean = V(-6 + Mathf.Cos(round) * 7, 0, Mathf.Sin(round) * 9);
                    Body.Target.Head = V(Mathf.Cos(round) * 14, 0, Mathf.Sin(round) * 20);
                    Body.Target.Left = V(-0.26f, 0.0f, -0.02f); Body.Target.Right = V(0.26f, 0.0f, -0.02f);
                    Body.Gaze = new Vector2(Mathf.Sin(round) * 26, Mathf.Cos(round) * 16);
                    Body.Target.Lid = 0.65f;
                });
            }
            Body.Jump(2);
            while (!Body.Grounded) { Body.Target.Stiff = 1.5f; Body.Target.Lie = 0; Arms(0.25f); yield return null; }
        }

        /// <summary>A fist, a finger and a formal objection.</summary>
        IEnumerator Complain(Topic gripe)
        {
            yard.Speak(this, gripe, null, true);
            yield return For(1.5f, t =>
            {
                face = PlayerAt;
                Look(Eye);
                float shake = Mathf.Sin(clock * 24) * Mathf.Clamp01((1 - t) * 3);
                Body.Target.Right = V(0.24f, 0.44f + shake * 0.05f, 0.2f);
                Body.Target.Left = V(-0.2f, 0.06f, 0.05f);
                Body.Target.Lean = V(8, 0, shake * 2);
                Body.Target.BrowTilt = -24; Body.Target.Brow = -0.008f;
                Body.Target.Lid = 0.9f;
                if (t > 0.3f && t < 0.35f && Body.Grounded) Body.Jump(1.1f);
            });
        }

        /// <summary>Somebody put out the fire. Blowing does not help, a torch does, rather suddenly.</summary>
        IEnumerator Relight(int fire)
        {
            Vector2 from = (At - yard.FireAt(fire)).normalized;
            Body.Hold(null, GnomeParts.Torch());
            handsFull = true;
            yield return For(0.5f, t => { face = yard.FireAt(fire); Body.Target.Lid = 1.4f; Body.Target.Brow = 0.02f; Torch(0); });
            yield return Go(() => yard.FireAt(fire) + from * 1.3f, 2.3f, 0.2f);
            if (yard.FireOut(fire) <= 0) yield break;
            yard.Speak(this, GnomeLines.FireOut);
            yield return For(1.3f, t => { By(); Torch(0); Body.Target.Head = V(10, Mathf.Sin(t * 8) * 16, 0); Body.Target.BrowTilt = -16; });
            int tries = 0;
            while (yard.FireOut(fire) > 1.6f)
            {
                if (tries++ % 2 == 0)
                    // Blows until the cheeks hurt.
                    yield return For(1.5f, t =>
                    {
                        By();
                        float blow = Kit.Smooth(t * 3) * Kit.Smooth((1 - t) * 6), draw = Kit.Part(t, 0, 0.3f) * (1 - Kit.Part(t, 0.3f, 0.45f));
                        Torch(0);
                        Body.Target.Lean = V(-12 * draw + 30 * blow, 0, 0);
                        Body.Target.Scale = V(1 + draw * 0.14f, 1 - draw * 0.05f, 1 + draw * 0.14f);
                        Body.Target.Head = V(-10, 0, 0);
                        Body.Target.Lid = blow > 0.5f ? 0.1f : 1;
                        if (t > 0.35f && t < 0.8f && Chance < dt * 24) { yard.Mist(Nose, Up(Body.Heading, 0.1f) * 2.2f); if (Chance < 0.3f) yard.Spark(Bowl(), 2); }
                    });
                else
                {
                    // Pokes about in the ashes: sparks, and nothing.
                    bool hopped = false, struck = false;
                    yield return For(1.1f, t =>
                    {
                        By();
                        // The bowl was not designed with gnomes in mind.
                        Torch(Kit.Smooth(t * 4) * Kit.Smooth((1 - t) * 4));
                        if (t > 0.3f && !hopped) { hopped = true; Body.Jump(2.1f); }
                        if (t > 0.45f && !struck) { struck = true; yard.Spark(Bowl(), 7); yard.Say("Click", Bowl(), 0.2f, 0.8f, 18); }
                    });
                    yield return For(Between(0.8f, 1.5f), t =>
                    {
                        By();
                        Torch(0);
                        // Scratches where the hat ends.
                        Body.Target.Left = V(-0.1f + Mathf.Sin(clock * 20) * 0.02f, 0.5f, 0.07f);
                        Body.Target.Head = V(6, 0, 14);
                        Body.Target.Lid = 0.7f;
                    });
                }
            }
            bool leapt = false;
            while (yard.FireOut(fire) > 0) { By(); Torch(1); if (!leapt && yard.FireOut(fire) < 0.22f) { leapt = true; Body.Jump(2.3f); } Body.Target.Lid = 0.15f; Body.Target.Head = V(-6, 38, 0); yield return null; }
            // That worked better than expected.
            Vector2 back = -Body.Heading;
            yard.Spark(Bowl(), 24);
            yard.Say("Burst", Bowl(), 0.3f, 0.8f, 26);
            Do(Tumble(Up(back * 2.6f, 3), GnomeLines.Hit, false), Down);

            void By()
            {
                Vector2 to = yard.FireAt(fire), spot = to + from * 1.3f, way = spot - At;
                face = to;
                engrossed = true;
                if (way.magnitude > 0.25f) { want = way * 2.5f; goal = spot; }
            }
            Vector3 Bowl() { return Up(yard.FireAt(fire) + from * 0.35f, 1.3f); }
            void Torch(float reach)
            {
                Body.HoldRight = Quaternion.Euler(20 + reach * 22, 0, 0);
                Body.Target.Right = Vector3.Lerp(V(0.24f, 0.2f, 0.14f), V(0.1f, 0.6f, 0.22f), reach);
                Body.Target.Hip.y += reach * 0.03f;
                Body.Target.Lean.x += reach * 8;
                Body.Target.Head.x -= reach * 26;
                if (Chance < dt * 7) yard.Spark(Body.Hand(1) + Vector3.up * 0.25f, 1);
            }
        }

        /// <summary>Boots run on the spot, fly up, and the rest follows.</summary>
        IEnumerator Slip()
        {
            rank = Down;
            Vector2 way = Body.Velocity;
            float spin = Between(17, 22);
            yard.Say("Ice", Foot, 0.12f, 1.4f, 14);
            yield return For(Between(0.55f, 0.9f), t =>
            {
                float a = clock * spin;
                Slide(way);
                Body.Target.Loose = true;
                Body.Target.FootLeft = V(-0.09f, 0.03f + Mathf.Max(0, Mathf.Cos(a)) * 0.09f, Mathf.Sin(a) * 0.19f + 0.05f);
                Body.Target.FootRight = V(0.09f, 0.03f + Mathf.Max(0, -Mathf.Cos(a)) * 0.09f, -Mathf.Sin(a) * 0.19f + 0.05f);
                Body.Target.Stiff = 1.7f;
                Body.Target.Lean = V(Mathf.Sin(clock * 13) * 17, Mathf.Sin(clock * 9) * 16, Mathf.Sin(clock * 11) * 13);
                Body.Target.Left = V(-0.36f, 0.3f + Mathf.Sin(clock * 24) * 0.18f, 0.02f);
                Body.Target.Right = V(0.36f, 0.3f - Mathf.Sin(clock * 24) * 0.18f, 0.02f);
                Body.Target.Lid = 1.4f; Body.Target.Brow = 0.025f;
            });
            Body.Jump(2.1f);
            while (!Body.Grounded)
            {
                Slide(way);
                Body.Target.Stiff = 1.5f;
                Body.Target.Lie = -78;
                Body.Target.Hip.y = -0.02f;
                Body.Target.FootLeft = V(-0.12f, 0.12f, 0.26f);
                Body.Target.FootRight = V(0.12f, 0.17f, 0.3f);
                Arms(0.8f);
                Body.Target.Lid = 1.4f;
                yield return null;
            }
            yard.Puff(14, Foot - Up(Body.Heading, 0) * 0.4f, 0.3f, Vector3.up * 1.2f, 1, 0.26f, 0.8f);
            yard.Witnessed(this);
            yard.Say("Thud", Foot, 0.2f, 1.5f, 18);
            bool lostHat = Chance < 0.5f;
            if (lostHat) Body.LoseHat(-Up(Body.Heading, 0) * 1.7f + Vector3.up * 1.6f);
            yield return For(Between(0.9f, 1.5f), t =>
            {
                Slide(way * (1 - t) * 0.5f);
                Body.Target.Lie = -86;
                Body.Target.Loose = true;
                float twitch = Mathf.Sin(clock * 20) * Mathf.Clamp01(1 - t * 2) * 0.05f;
                Body.Target.FootLeft = V(-0.15f, 0.06f + twitch, 0.1f);
                Body.Target.FootRight = V(0.15f, 0.06f - twitch, 0.14f);
                Body.Target.Left = V(-0.42f, 0.32f, -0.04f); Body.Target.Right = V(0.42f, 0.32f, -0.04f);
                Body.Gaze = new Vector2(Mathf.Sin(clock * 7) * 26, Mathf.Cos(clock * 7) * 16);
                Body.Target.Lid = t < 0.5f ? 1.2f : 0.7f;
            });
            yield return GetUp();
            yard.Speak(this, GnomeLines.Hit, null, true);
            if (lostHat) yield return FetchHat();
            // Looks round whether anyone saw it, and rubs the sore spot.
            yield return For(1.1f, t =>
            {
                Body.Target.Head = V(0, Mathf.Sin(t * 7) * 60, 0);
                Body.Target.Right = V(0.13f, -0.02f + Mathf.Sin(clock * 13) * 0.03f, -0.2f);
                Body.Target.Lean = V(9, 0, 0);
            });
            rank = Working;

            void Slide(Vector2 v) { Body.At += v * dt * 0.6f; }
        }

        IEnumerator GetUp()
        {
            yield return For(0.28f, t => { Body.Target.Lie = -92; Body.Target.Loose = true; Body.Target.FootLeft = V(-0.1f, 0.2f, 0.1f); Body.Target.FootRight = V(0.1f, 0.2f, 0.1f); Body.Target.Head = V(30, 0, 0); Arms(1); });
            Body.Jump(2);
            while (!Body.Grounded) { Body.Target.Stiff = 1.5f; Arms(0.2f); yield return null; }
            yield return Shake(0.55f);
        }

        /// <summary>Like a wet dog.</summary>
        IEnumerator Shake(float seconds)
        {
            float next = 0;
            yield return For(seconds, t =>
            {
                float s = Mathf.Sin(clock * 46) * (1 - t * 0.7f);
                Body.Target.Stiff = 3;
                Body.Target.Lean = V(8, s * 34, s * 7);
                Body.Target.Head = V(5, -s * 46, s * 12);
                Body.Target.Left = V(-0.3f, 0.06f + s * 0.04f, 0.04f);
                Body.Target.Right = V(0.3f, 0.06f - s * 0.04f, 0.04f);
                Body.Target.Lid = 0;
                next -= dt;
                if (next < 0) { next = 0.07f; yard.Puff(4, Body.Trunk.TransformPoint(0, 0.25f, 0), 0.2f, Vector3.up * 0.7f, 1.7f, 0.12f, 0.6f); }
            });
        }

        /// <summary>Haste above 1 is for those with something to say to somebody.</summary>
        IEnumerator FetchHat(float haste = 1)
        {
            if (Body.Hat != GnomeBody.HatState.Lost) yield break;
            // Pats the bald head first.
            yield return For(0.75f / haste, t =>
            {
                float p = Mathf.Abs(Mathf.Sin(t * 10)) * 0.05f;
                Body.Target.Left = V(-0.06f, 0.55f + p, 0.05f);
                Body.Target.Right = V(0.06f, 0.6f - p, 0.03f);
                Body.Target.Lid = 1.3f; Body.Target.Brow = 0.02f;
            });
            yield return Go(() => new Vector2(Body.HatPlace.x, Body.HatPlace.z), 1.35f * haste, 0.42f);
            yield return For(0.4f, t =>
            {
                face = new Vector2(Body.HatPlace.x, Body.HatPlace.z);
                Body.Target.Lean = V(48, 0, 0); Body.Target.Hip = V(0, -0.06f, -0.07f);
                Body.Target.Left = Reach(Body.HatPlace); Body.Target.Right = Reach(Body.HatPlace);
            });
            Body.ReturnHat();
            yield return For(0.7f, t =>
            {
                bool on = Body.Hat == GnomeBody.HatState.On;
                Body.Target.Lean = V(on ? 5 : -6, 0, 0);
                Body.Target.Left = V(-0.15f, on ? 0.5f : 0.6f, 0.06f); Body.Target.Right = V(0.15f, on ? 0.5f : 0.6f, 0.06f);
                Body.Target.Head = V(on ? 6 : -20, 0, 0);
                Body.Target.Lid = on ? 0.2f : 1.2f;
            });
        }

        /// <summary>Rolled out like dough, peeled off the snow, blown up again.</summary>
        IEnumerator Flattened()
        {
            Vector2 v = yard.BallSpeed;
            // Falls away from the ball and ends up face up.
            if (v.sqrMagnitude > 0.5f) Body.Yaw = Mathf.Atan2(-v.x, -v.y) * Mathf.Rad2Deg + Between(-25, 25);
            Body.Velocity = Vector2.zero;
            Body.LoseHat(new Vector3(-v.y, 0, v.x).normalized * Between(-2.4f, 2.4f) + Vector3.up * Between(3, 4.4f) + Up(v, 0) * 0.12f);
            yard.Say("Thud", Foot, 0.3f, 1.3f, 26);
            yard.Puff(10, Foot, 0.3f, Vector3.up * 0.8f, 1.4f, 0.25f, 0.7f);
            float lying = 0, wait = Between(0.8f, 1.5f), kick = Between(0.45f, 0.7f);
            while (lying < wait)
            {
                bool under = (At - yard.Now.Ball).magnitude < Mathf.Sqrt(yard.Now.Diameter * 0.6f) + 0.8f;
                lying = under ? 0 : lying + dt;
                Pancake(5, -90);
                // One boot is still alive.
                float twitch = Mathf.Clamp01(Mathf.Sin(Kit.Part(lying / wait, kick, 1) * Mathf.PI)) * Mathf.Sin(clock * 34);
                Body.Target.FootRight += V(twitch * 0.05f, 0.03f * twitch, 0);
                Body.Target.Lid = lying > wait * 0.5f ? 1.35f : 0;
                Body.Gaze = new Vector2(Mathf.Sin(clock * 6) * 28, 0);
                yield return null;
            }
            // The head comes off first.
            yield return For(0.4f, t =>
            {
                Pancake(1.6f, -90 + 14 * Kit.Smooth(t));
                Body.Target.Head = V(38, 0, Mathf.Sin(t * 20) * 8);
                Body.Target.Lid = 1.3f;
            });
            yard.Say("Ice", Foot, 0.2f, 1.5f, 18);
            yard.Puff(12, Foot - Up(Body.Heading, 0) * 0.4f, 0.4f, Vector3.up * 0.9f, 0.6f, 0.2f, 0.7f);
            yield return For(0.6f, t => { Pancake(0.72f, 9); Body.Target.Scale.y = 1.45f; Body.Target.Head = V(20 * (1 - t), 0, 0); Body.Target.Lid = 1.4f; });
            // Stands there like a poster.
            float yaw = Body.Yaw;
            yield return For(Between(0.7f, 1), t =>
            {
                float s = Mathf.Sin(t * 19) * (1 - t);
                Pancake(1.6f, s * 15);
                Body.Yaw = yaw + Mathf.Sin(t * 9) * 42;
                Body.Target.Lean.z = -s * 11;
                Body.Target.Head = V(0, 0, s * 20);
                Body.Target.Lid = 1.35f;
                Body.Gaze = new Vector2(Mathf.Sin(t * 12) * 28, 0);
            });
            // Draws breath ...
            yield return For(0.2f, t => { Pancake(1.6f, -6); Body.Target.Scale = V(1.3f, 0.78f, 0.07f); Body.Target.Lid = 0; });
            // ... and boing.
            yard.Say("Spring", Foot, 0.3f, 1.15f, 26);
            yard.Puff(16, Foot + Vector3.up * 0.4f, 0.25f, Vector3.up * 0.5f, 2.2f, 0.2f, 0.7f);
            Body.Target.Loose = false;
            Body.Jump(3);
            while (!Body.Grounded) { Arms(1); Body.Target.Lid = 1.4f; Body.Target.Brow = 0.03f; yield return null; }
            yield return For(0.25f, t => { Body.Target.Hip.y = -0.04f; Arms(0); });
            yield return Shake(0.75f);
            rank = Fleeing;
            yield return FetchHat();
            yield return Complain(GnomeLines.RunOver);
        }

        void Pancake(float stiff, float tilt)
        {
            Body.Target.Stiff = stiff;
            Body.Target.Scale = V(1.28f, 1.2f, 0.07f);
            Body.Target.Lie = tilt;
            Body.Target.Lean = Body.Target.Hip = Vector3.zero;
            Body.Target.Head = V(0, 0, 9);
            Body.Target.Loose = true;
            Body.Target.FootLeft = V(-0.2f, 0.01f, 0);
            Body.Target.FootRight = V(0.19f, 0.03f, 0);
            Body.Target.Left = V(-0.46f, 0.4f, 0);
            Body.Target.Right = V(0.45f, 0.34f, 0);
        }

        IEnumerator Panic()
        {
            if (yard.Antics == Ninja)
            {
                Vector2 roll = yard.BallSpeed.normalized, aside = new Vector2(roll.y, -roll.x) * (Vector2.Dot(At - yard.Now.Ball, new Vector2(roll.y, -roll.x)) < 0 ? -1 : 1);
                yield return Vanish(At + aside * (Mathf.Sqrt(yard.Now.Diameter * 0.5f) + 1.6f), 0);
                yield break;
            }
            // Would rather be flattened than miss that entrance.
            if (yard.Antics == Dramatic && Chance < 0.5f) { yield return Faint(); yield break; }
            Body.Jump(1.6f);
            fright = 0.3f;
            yard.Say("Pop", Nose, 0.12f, 1.7f, 20);
            yield return For(0.2f, t => { face = yard.Now.Ball; Look(yard.Ball3); });
            Vector2 off = At - yard.Now.Ball, way = yard.BallSpeed.normalized, across = new Vector2(way.y, -way.x);
            float side = Vector2.Dot(off, across) < 0 ? -1 : 1, pace = Between(2.7f, 3.4f), run = 0;
            // The silly ones run straight on.
            float straight = Body.Look.Nerve < 0.35f ? 1.3f : 0.35f;
            while (run < 0.8f || Danger(1.5f) && run < 5)
            {
                run += dt;
                want = (across * side + way * straight).normalized * pace;
                goal = At + want * 2;
                float a = clock * 21;
                Body.Target.Swing = 0;
                Body.Target.Left = V(-0.2f + Mathf.Sin(a) * 0.12f, 0.55f + Mathf.Cos(a) * 0.06f, 0.05f + Mathf.Cos(a) * 0.12f);
                Body.Target.Right = V(0.2f + Mathf.Sin(a + 1) * 0.12f, 0.55f - Mathf.Cos(a) * 0.06f, 0.05f - Mathf.Cos(a) * 0.12f);
                Body.Target.Lean = V(10, 0, Mathf.Sin(a * 0.5f) * 6);
                Body.Target.Head = run % 0.9f < 0.4f ? Body.TurnTo(yard.Ball3) : V(-14, 0, 0);
                Body.Target.Lid = 1.4f; Body.Target.Brow = 0.024f; Body.Target.BrowTilt = 20;
                // Even in mortal danger there is time for a turn.
                if (yard.Antics == Dancer) { Body.Yaw += 900 * dt; Arms(1); }
                yield return null;
            }
            if (yard.Antics == Clumsy && Chance < 0.6f) { yield return Trip(); yield break; }
            // Out of breath.
            yield return For(Between(1.3f, 2), t =>
            {
                float puff = Mathf.Sin(clock * 11);
                face = yard.Now.Ball;
                Body.Target.Lean = V(33 + puff * 5, 0, 0);
                Body.Target.Hip = V(0, -0.045f, -0.06f);
                Body.Target.Head = V(-24, 0, 0);
                Body.Target.Left = V(-0.13f, -0.035f, 0.15f); Body.Target.Right = V(0.13f, -0.035f, 0.15f);
                Body.Target.Scale = V(1 + puff * 0.03f, 1, 1 + puff * 0.03f);
                Body.Target.Lid = 0.6f;
                if (Chance < dt * 4) yard.Mist(Nose, Up(Body.Heading, 0.2f) * 0.5f);
            });
        }

        /// <summary>Knows what is coming and cannot move.</summary>
        IEnumerator Freeze()
        {
            for (float t = 0; t < 0.6f || Danger(2) && t < 4; t += dt)
            {
                float s = Mathf.Sin(clock * 55);
                face = yard.Now.Ball;
                Look(yard.Ball3);
                Body.Target.Lean = V(-9, s * 4, 0);
                Body.Target.Left = V(-0.06f, 0.31f + s * 0.008f, 0.24f);
                Body.Target.Right = V(0.06f, 0.31f - s * 0.008f, 0.24f);
                Body.Target.Lid = 1.45f; Body.Target.Brow = 0.028f; Body.Target.BrowTilt = 24;
                Body.Target.Scale = V(0.93f, 1.07f, 0.93f);
                yield return null;
            }
            // Still here. A sigh that goes down to the boots.
            yield return For(1.4f, t => { Body.Target.Hip.y = -0.05f; Body.Target.Lean = V(16, 0, 0); Body.Target.Head = V(20, 0, 0); Body.Target.Lid = 0.2f; });
        }

        // ---- Behaviours from the wardrobe ----

        /// <summary>The choices after "professional".</summary>
        const int Dancer = 1, Clumsy = 2, Dramatic = 3, Ninja = 4;

        /// <summary>Leaves everything and shows off for a while.</summary>
        public void Perform()
        {
            Do(Antic(yard.Antics), Working);
            greet = 0;
            greetAgain = Mathf.Max(greetAgain, 11);
        }

        IEnumerator Antic(int kind)
        {
            switch (kind)
            {
                case Dancer: return Dance(Between(6, 8));
                case Clumsy: return Chance < 0.5f ? Trip() : LeanOnNothing();
                case Dramatic: return Chance < 0.55f ? Faint() : Declaim(true);
                case Ninja: return Chance < 0.5f ? Kata() : Vanish(Hideout(), 0.5f);
                default: return Idle(1);
            }
        }

        /// <summary>The behaviour as it shows while working and walking, on top of everything else.</summary>
        void Flair()
        {
            int kind = yard.Antics;
            treeAgain -= dt;
            if (kind == 0 || rank != Working || asleep || Alone || Vanished) return;
            float speed = Body.Velocity.magnitude;
            bool free = !handsFull && !engrossed && greet <= 0 && fright <= 0 && glare <= 0 && curious <= 0 && ducking <= 0 && yard.Partner(this) == null;
            if (kind == Dancer) Groove(free, speed);
            else if (kind == Clumsy)
            {
                // Two left feet, and neither knows about the other.
                float loose = Mathf.Clamp01(speed * 1.4f);
                Body.Target.Lean += V(Wave(3.7f) * 9, Wave(2.9f, 1) * 9, Wave(5.3f) * 11) * loose;
                Body.Target.Head += V(Wave(4.9f) * 8, 0, -Wave(5.3f) * 13) * loose;
                want = Quaternion.Euler(0, 0, Wave(1.7f) * 26) * want;
                if (free) { Body.Target.Left += V(-0.08f, 0.1f + Wave(6.1f) * 0.08f, 0) * loose; Body.Target.Right += V(0.08f, 0.1f - Wave(6.1f, 2) * 0.08f, 0) * loose; }
                if (speed < 0.35f || !Body.Grounded || Tending >= 0 || (tripIn -= dt) > 0) return;
                tripIn = Between(5, 13);
                // With a colleague on the other end of the ladder it stays at nearly.
                if (ladderOut || Job == GnomeJob.LadderBack || handsFull && Chance < 0.5f) { Body.Kick(V(330, 90, 170), V(-240, 0, 0), 1.4f); fright = 0.45f; yard.Say("GnomeKick", Nose, 0.3f, Voice, 14); }
                else Do(Trip(), Working);
            }
            else if (kind == Dramatic)
            {
                // Every errand is an entrance.
                float grand = Mathf.Sin(clock * 0.9f + seed);
                Body.Target.Lean.x -= 7;
                Body.Target.Head.x -= 11;
                Body.Target.Head.z += grand * 9;
                Body.Target.Hip.y += speed > 0.2f ? 0.014f : 0;
                Body.Target.BrowTilt = 20;
                Body.Target.Lid = Mathf.Min(Body.Target.Lid, 0.62f);
                if (!free) return;
                Body.Target.Swing *= 0.3f;
                if (grand > 0) { Body.Target.Right = V(0.07f, 0.49f, 0.16f); Body.Target.Left = V(-0.36f, 0.2f + grand * 0.06f, -0.08f); }
                else { Body.Target.Left = V(-0.34f, 0.42f - grand * 0.05f, 0.18f); Body.Target.Right = V(0.01f, 0.2f, 0.23f); }
                want *= 0.85f;
            }
            else
            {
                Body.Target.Hip.y -= free ? 0.065f : 0.03f;
                Body.Target.Lid = Mathf.Min(Body.Target.Lid, 0.55f);
                Body.Target.Stiff = Mathf.Max(Body.Target.Stiff, 1.3f);
                if (!free) { Body.Target.Head.y += Mathf.Round(Wave(1.9f)) * 24; return; }
                if (tree <= 0 && treeAgain < 0 && Watched(6.5f)) { tree = Between(1.8f, 3); treeAgain = Between(12, 24); }
                if (tree > 0) { BeATree(); return; }
                if (speed > 1.5f)
                {
                    // Arms behind, nose ahead.
                    Body.Target.Swing = 0;
                    Body.Target.Lean.x += 30;
                    Body.Target.Head.x -= 26;
                    Body.Target.Left = V(-0.25f, 0.2f, -0.26f); Body.Target.Right = V(0.25f, 0.2f, -0.26f);
                    return;
                }
                Body.Target.Swing = 0.2f;
                Body.Target.Lean += V(17, 0, 0);
                Body.Target.Head += V(-14, Mathf.Round(Wave(2.3f) * 1.3f) * 45, 0);
                Body.Target.Left = V(-0.07f, 0.24f, 0.3f); Body.Target.Right = V(0.11f, 0.32f, 0.2f);
            }
        }

        /// <summary>The player is close and looks straight at this one.</summary>
        bool Watched(float reach)
        {
            Vector2 way = At - PlayerAt;
            return yard.Now.Playing && way.magnitude < reach && Mathf.Abs(Mathf.DeltaAngle(yard.Now.Yaw, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg)) < 9;
        }

        /// <summary>Nobody here but us pines.</summary>
        void BeATree()
        {
            tree -= dt;
            want = Vector2.zero;
            face = PlayerAt;
            float wind = Wave(2.2f);
            Body.Target.Stiff = 1.6f;
            Body.Target.Hip = V(wind * 0.012f, 0.02f, 0);
            Body.Target.Lean = V(0, 0, wind * 5);
            Body.Target.Head = V(-4, 0, wind * 4);
            Body.Target.Left = V(-0.36f, 0.5f + wind * 0.02f, 0); Body.Target.Right = V(0.36f, 0.42f - wind * 0.02f, 0);
            Body.Target.Swing = 0;
            // One eye checks whether it works.
            Body.Target.Lid = tree % 1.1f < 0.35f ? 1.1f : 0;
            greetAgain = Mathf.Max(greetAgain, 6);
        }

        /// <summary>Everything on the beat: steps, hips, and now and then a turn.</summary>
        void Groove(bool free, float speed)
        {
            float beat = yard.CongaBeat, sway = Mathf.Sin(beat * Mathf.PI), bob = Mathf.Abs(sway);
            Body.Target.Head.z += sway * 11;
            if (!free) { Body.Target.Hip.x += sway * 0.024f; Body.Target.Hip.y -= bob * 0.014f; Body.Target.Lean.z -= sway * 5; return; }
            Body.Target.Hip += V(sway * 0.05f, bob * 0.03f - 0.03f, 0);
            Body.Target.Lean += V(4, sway * 16, -sway * 10);
            Body.Target.Swing = 0;
            Body.Target.Lid = 0.7f; Body.Target.Brow = 0.014f;
            Body.Target.Left = V(-0.25f, 0.2f + sway * 0.13f, 0.17f); Body.Target.Right = V(0.25f, 0.2f - sway * 0.13f, 0.17f);
            if (speed < 0.2f) return;
            want *= 0.6f + bob * 0.85f;
            float bar = Mathf.Floor((beat + seed * 2) / 8);
            if (bar != spun && Mathf.Repeat(beat, 1) < 0.2f) { spun = bar; Body.Jump(1.2f); }
            if (Mathf.Repeat(beat + seed * 2, 8) < 1) { Body.Yaw += 2.5f * 360 * dt; Arms(0.5f); }
        }

        /// <summary>A routine that everybody knows. The beat belongs to the yard, so whoever dances does the same step.</summary>
        IEnumerator Dance(float seconds)
        {
            if (Chance < 0.35f) yard.Speak(this, GnomeLines.Dancer);
            float last = 0;
            for (float t = 0; t < seconds; t += dt)
            {
                float beat = yard.CongaBeat, part = Mathf.Repeat(beat, 8), sway = Mathf.Sin(beat * Mathf.PI), bob = Mathf.Abs(sway);
                int step = (int)Mathf.Repeat(Mathf.Floor(beat / 8), 5);
                bool hit = Mathf.Floor(beat) != last;
                last = Mathf.Floor(beat);
                engrossed = true;
                face = PlayerAt;
                Look(Eye);
                Body.Target.Head.z += sway * 10;
                Body.Target.Stiff = 1.5f;
                Body.Target.Lid = 0.75f; Body.Target.Brow = 0.016f;
                Body.Target.Hip = V(sway * 0.055f, bob * 0.03f - 0.035f, 0);
                Body.Target.Lean = V(3, 0, -sway * 10);
                if (hit && Body.Grounded) yard.Say("Step", Foot, 0.12f, 0.8f, 14);
                switch (step)
                {
                    case 0:
                        // Up to the star, down to the budget.
                        bool up = Mathf.Floor(beat) % 2 == 0;
                        Body.Target.Right = up ? V(0.27f, 0.6f, 0.1f) : V(-0.13f, 0.0f, 0.24f);
                        Body.Target.Left = V(-0.21f, 0.05f, 0.02f);
                        Body.Target.Lean = V(up ? -6 : 14, up ? 16 : -18, -sway * 6);
                        if (up) Body.Target.Head = V(-22, 24, 0);
                        break;
                    case 1:
                        // The twist, close to the ground.
                        float low = Mathf.Sin(part / 8 * Mathf.PI) * 0.07f;
                        Body.Target.Hip = V(0, -0.03f - low, 0);
                        Body.Target.Lean = V(6, sway * 36, 0);
                        Body.Target.Head.y -= sway * 30;
                        Body.Target.Left = V(-0.2f, 0.2f, 0.18f + sway * 0.1f); Body.Target.Right = V(0.2f, 0.2f, 0.18f - sway * 0.1f);
                        break;
                    case 2:
                        // Down on the heels, arms folded, legs out.
                        bool left = Mathf.Floor(beat) % 2 == 0;
                        float kick = Mathf.Sin(Mathf.Repeat(beat, 1) * Mathf.PI);
                        Folded();
                        Body.Target.Loose = true;
                        Body.Target.Hip = V(0, -0.115f + kick * 0.03f, -0.04f);
                        Body.Target.Lean = V(-7, 0, left ? 6 : -6);
                        Body.Target.FootLeft = left ? V(-0.12f, 0.07f + kick * 0.06f, 0.12f + kick * 0.26f) : V(-0.09f, 0.03f, 0.02f);
                        Body.Target.FootRight = left ? V(0.09f, 0.03f, 0.02f) : V(0.12f, 0.07f + kick * 0.06f, 0.12f + kick * 0.26f);
                        Body.Target.Stiff = 2;
                        break;
                    case 3:
                        // The machine that will replace us all. It stops at every half beat.
                        float tick = Mathf.Floor(beat * 2) / 2, swing = Mathf.Sin(tick * Mathf.PI * 0.5f);
                        Body.Target.Stiff = 2.8f;
                        Body.Target.Hip = V(0, -0.02f, 0);
                        Body.Target.Lean = V(0, swing * 38, 0);
                        Body.Target.Head = V(0, -swing * 38, 0);
                        Body.Target.Left = V(-0.3f, swing > 0 ? 0.46f : 0.1f, 0.13f); Body.Target.Right = V(0.3f, swing > 0 ? 0.1f : 0.46f, 0.13f);
                        Body.Target.Lid = 1.2f;
                        break;
                    default:
                        // Arms in a wave, then once around, up and done.
                        float wave = beat * Mathf.PI * 0.5f;
                        Body.Target.Left = V(-0.34f, 0.32f + Mathf.Sin(wave) * 0.14f, 0.07f); Body.Target.Right = V(0.34f, 0.32f + Mathf.Sin(wave - 1.6f) * 0.14f, 0.07f);
                        if (part > 5.6f && part < 7) { face = null; Body.Yaw += 360 / 1.4f * 2.5f * dt; Arms(0.9f); Body.Target.Head = Vector3.zero; }
                        if (part >= 7) Arms(1);
                        if (hit && part >= 7) Body.Jump(2.3f);
                        break;
                }
                yield return null;
            }
            yield return For(0.7f, t => { face = PlayerAt; Body.Target.Lean = V(34 * Mathf.Sin(t * Mathf.PI), 0, 0); Body.Target.Right = V(-0.02f, 0.12f, 0.24f); Body.Target.Left = V(-0.3f, 0.2f, -0.12f); });
        }

        /// <summary>One boot stays, the rest of the gnome had other plans.</summary>
        IEnumerator Trip()
        {
            Vector2 way = Body.Heading;
            float side = Chance < 0.5f ? -1 : 1;
            yard.Say("GnomeKick", Nose, 0.35f, Voice, 18);
            Body.Kick(V(170, 0, 0), V(-120, 0, 0), 0.6f);
            yield return For(0.5f, t =>
            {
                if (!Alone) { want = way * (1.7f - t * 0.6f); goal = At + way * 2; }
                float a = clock * 25;
                Body.Target.Swing = 0;
                Body.Target.Stiff = 1.5f;
                Body.Target.Lean = V(14 + 34 * t, 0, side * Mathf.Sin(t * 9) * 16);
                Body.Target.Left = V(-0.34f, 0.32f + Mathf.Sin(a) * 0.17f, 0.08f + Mathf.Cos(a) * 0.15f); Body.Target.Right = V(0.34f, 0.32f - Mathf.Sin(a) * 0.17f, 0.08f - Mathf.Cos(a) * 0.15f);
                Body.Target.Lid = 1.45f; Body.Target.Brow = 0.026f;
            });
            yield return Topple(Up(way * (Alone ? 0.25f : Between(1.5f, 2.3f)), 1.9f), Vector3.Cross(Vector3.up, Up(way, 0)) * Between(5, 7) + Vector3.up * side);
        }

        /// <summary>Rests an elbow on a wall that has never been there.</summary>
        IEnumerator LeanOnNothing()
        {
            Vector2 right = new Vector2(Body.Heading.y, -Body.Heading.x);
            yield return For(1.9f, t =>
            {
                float s = Kit.Smooth(t * 4), more = Kit.Smooth((t - 0.6f) * 2.5f);
                face = At + Body.Heading;
                Body.Target.Lean = V(-3, 0, -15 * s - 13 * more);
                Body.Target.Hip = V(0.03f * s, -0.01f, 0);
                Body.Target.Head = V(-10, 22, 14 * s);
                Body.Target.Right = V(0.38f, 0.36f, 0.02f);
                Body.Target.Left = V(-0.19f, 0.05f, 0.05f);
                Body.Target.Lid = 0.5f; Body.Target.Brow = 0.012f;
            });
            yield return For(0.4f, t =>
            {
                float a = clock * 27;
                Body.Target.Stiff = 1.6f;
                Body.Target.Lean = V(0, 0, -34);
                Body.Target.Left = V(-0.34f, 0.36f + Mathf.Sin(a) * 0.17f, Mathf.Cos(a) * 0.14f); Body.Target.Right = V(0.34f, 0.36f - Mathf.Sin(a) * 0.17f, -Mathf.Cos(a) * 0.14f);
                Body.Target.Lid = 1.45f; Body.Target.Brow = 0.028f;
            });
            yield return Topple(Up(right * (Alone ? 0.3f : 1.1f), 1.5f), -Up(Body.Heading, 0) * 5);
        }

        /// <summary>Goes down, gets up again and blames the ground.</summary>
        IEnumerator Topple(Vector3 speed, Vector3 spin)
        {
            int before = rank;
            rank = Mathf.Max(rank, Down);
            Body.Throw(speed, spin);
            Body.Flight.Bounce = 0.5f;
            if (!Alone && Chance < 0.6f) Body.LoseHat(speed * 0.8f + Vector3.up * Between(1.4f, 2.4f));
            yard.Say("GnomeHit", Nose, 0.35f, Voice, 18);
            yard.Witnessed(this);
            while (!Body.Flight.Still) { Limp(); yield return null; }
            yield return Rise(Between(0.4f, 0.9f), true);
            if (!Alone || Chance < 0.5f) yard.Speak(this, GnomeLines.Clumsy, null, true);
            // Looks back at whatever that was. There is nothing.
            Vector2 back = At - new Vector2(speed.x, speed.z).normalized;
            yield return For(1.2f, t =>
            {
                face = back;
                Look(Up(back, 0));
                Body.Target.Right = V(0.15f, 0.2f + Mathf.Sin(clock * 16) * 0.03f, 0.31f);
                Body.Target.Left = V(-0.21f, 0.05f, 0.02f);
                Body.Target.BrowTilt = -18;
            });
            rank = before;
            yield return FetchHat();
        }

        /// <summary>Back of the hand to the brow, a last look at the sky, and down. Then one eye, to see how it was received.</summary>
        IEnumerator Faint()
        {
            int before = rank;
            if (rank < Fleeing) rank = Fleeing;
            yard.Speak(this, GnomeLines.Dramatic, null, true);
            yield return For(1.9f, t =>
            {
                float reel = Mathf.Sin(t * 10) * t;
                // Falls across the picture, not into it.
                FaceAudience(80 * Kit.Smooth(t * 2 - 0.8f));
                Body.Target.Swing = 0;
                Body.Target.Hip = V(reel * 0.04f, 0.01f, 0);
                Body.Target.Lean = V(-6 - 12 * t, reel * 12, reel * 11);
                Body.Target.Head = V(-26, -18 * t, 12);
                Body.Target.Right = V(0.06f, 0.5f, 0.17f);
                Body.Target.Left = V(-0.38f, 0.26f + Mathf.Sin(clock * 5) * 0.04f, -0.06f);
                Body.Target.Lid = 0.35f; Body.Target.BrowTilt = 24; Body.Target.Brow = 0.014f;
            });
            Body.Jump(1.5f);
            while (!Body.Grounded)
            {
                Body.Target.Lie = -88;
                Body.Target.Stiff = 0.9f;
                Body.Target.FootLeft = V(-0.1f, 0.08f, 0.12f); Body.Target.FootRight = V(0.1f, 0.13f, 0.2f);
                Body.Target.Right = V(0.06f, 0.5f, 0.17f); Body.Target.Left = V(-0.4f, 0.4f, 0);
                Body.Target.Lid = 0;
                yield return null;
            }
            yard.Puff(16, Foot - Up(Body.Heading, 0) * 0.45f, 0.35f, Vector3.up * 1.1f, 1, 0.25f, 0.9f);
            yard.Say("Thud", Foot, 0.22f, 1.4f, 18);
            yard.Witnessed(this);
            bool dropped = false;
            yield return For(3.4f, t =>
            {
                Body.Target.Lie = -87;
                Body.Target.Loose = true;
                Body.Target.FootLeft = V(-0.13f, 0.05f, 0.08f); Body.Target.FootRight = V(0.13f, 0.05f, 0.12f);
                Body.Target.Left = V(-0.42f, 0.34f, -0.05f);
                // One arm still has something to say.
                bool reaches = t < 0.42f;
                Body.Target.Right = reaches ? V(0.12f, 0.34f + t * 0.25f, 0.33f + Mathf.Sin(clock * 24) * 0.012f) : V(0.42f, 0.36f, -0.05f);
                if (!reaches && !dropped) { dropped = true; yard.Puff(5, Body.Hand(1), 0.06f, Vector3.up * 0.7f, 0.5f, 0.14f, 0.5f); yard.Say("Step", Foot, 0.16f, 0.9f, 12); }
                bool peeks = t > 0.62f && t < 0.86f;
                Body.Target.Head = peeks ? V(48, Mathf.Sin((t - 0.62f) * 26) * 32, 0) : V(-6, 24, 0);
                Body.Target.Lid = peeks ? 0.9f : 0;
                Body.Target.BrowTilt = 18;
            });
            yield return GetUp();
            yield return Bow();
            rank = before;
        }

        /// <summary>A speech to the tree, the stars and whoever is paid to listen.</summary>
        IEnumerator Declaim(bool aloud)
        {
            if (aloud) yard.Speak(this, GnomeLines.Dramatic, null, true);
            yield return For(3.2f, t =>
            {
                engrossed = true;
                float s = Mathf.Sin(t * 11), up = Kit.Smooth(t * 5) * Kit.Smooth((1 - t) * 6);
                face = PlayerAt;
                Body.Target.Loose = true;
                Body.Target.FootLeft = V(-0.1f, 0.04f, 0.18f * up + 0.04f); Body.Target.FootRight = V(0.1f, 0.05f, 0.04f - 0.2f * up);
                Body.Target.Hip = V(0, -0.1f * up, 0);
                Body.Target.Lean = V(-9, s * 15, 0);
                Body.Target.Head = V(-26, s * 18, s * 7);
                Body.Target.Left = V(-0.24f + s * 0.1f, 0.56f, 0.24f);
                Body.Target.Right = V(-0.01f, 0.2f, 0.235f);
                Body.Target.Lid = 0.5f; Body.Target.BrowTilt = 24; Body.Target.Brow = 0.014f;
            });
            yield return Bow();
        }

        IEnumerator Bow()
        {
            return For(1.6f, t =>
            {
                float down = Mathf.Sin(Mathf.Clamp01(t * 1.25f) * Mathf.PI);
                face = PlayerAt;
                Body.Target.Lean = V(58 * down, 0, 0);
                Body.Target.Hip = V(0, -0.02f * down, -0.05f * down);
                Body.Target.Head = V(12 * down, 0, 0);
                Body.Target.Right = V(-0.03f, 0.12f, 0.24f);
                Body.Target.Left = V(-0.3f, 0.22f, -0.2f * down);
                Body.Target.Lid = 0.3f;
            });
        }

        /// <summary>A behind nobody looks for: the far side of something a few metres away.</summary>
        Vector2 Hideout()
        {
            if (Alone) return At;
            float a = Between(0, Mathf.PI * 2);
            Vector2 near = At + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 3.2f;
            Vector3 cover = yard.Cover(near, 4);
            return cover.z > 0 ? new Vector2(cover.x, cover.y) : yard.FreeSpot(At, 6, 12);
        }

        /// <summary>Gone in a puff of snow, and back somewhere else as if nothing had happened.</summary>
        IEnumerator Vanish(Vector2 to, float seal)
        {
            yield return For(0.12f + seal, t =>
            {
                Body.Target.Stiff = 1.8f;
                Body.Target.Hip.y = -0.07f;
                Body.Target.Lean = V(16, 0, 0);
                Body.Target.Head = V(10, 0, 0);
                Body.Target.Left = V(-0.02f, 0.24f, 0.25f); Body.Target.Right = V(0.02f, 0.3f, 0.25f);
                Body.Target.Lid = 0.3f; Body.Target.BrowTilt = -14;
            });
            Cloud();
            Vanished = true;
            yield return For(Between(0.6f, 0.9f), null);
            if (!Alone) Body.Move(to, Mathf.Atan2(PlayerAt.x - to.x, PlayerAt.y - to.y) * Mathf.Rad2Deg);
            Cloud();
            Vanished = false;
            Body.Force(V(1.2f, 0.6f, 1.2f), 0);
            if (Chance < 0.5f) yard.Speak(this, GnomeLines.Ninja);
            // Down on one fist, then up as if this were the usual way to come in.
            yield return For(1.1f, t =>
            {
                float low = 1 - Kit.Smooth((t - 0.45f) * 3);
                Body.Target.Stiff = 1.6f;
                Body.Target.Loose = low > 0.5f;
                Body.Target.FootLeft = V(-0.15f, 0.04f, 0.13f); Body.Target.FootRight = V(0.14f, 0.05f, -0.16f);
                Body.Target.Hip = V(0, -0.1f * low, 0);
                Body.Target.Lean = V(30 * low, -10 * low, 0);
                Body.Target.Head = V(-28 * low, Mathf.Sin(t * 14) * 40 * (1 - low), 0);
                Body.Target.Right = Vector3.Lerp(V(0.2f, 0.05f, 0.05f), V(0.12f, -0.16f, 0.26f), low); Body.Target.Left = Vector3.Lerp(V(-0.2f, 0.05f, 0.05f), V(-0.3f, 0.32f, -0.16f), low);
                Body.Target.Lid = 0.6f; Body.Target.BrowTilt = -14;
            });

            void Cloud()
            {
                yard.Puff(34, Foot + Vector3.up * 0.4f, 0.32f, Vector3.up * 0.5f, 1.1f, 0.42f, 0.9f);
                yard.Say("Pop", Foot, 0.24f, 0.65f, 18);
            }
        }

        /// <summary>From cover to cover, as fast as short legs go, with a look round each corner.</summary>
        IEnumerator Sneak(Func<Vector2> to)
        {
            for (int hop = 0; hop < 5; hop++)
            {
                Vector2 way = to() - At;
                if (way.magnitude < 3) yield break;
                Vector2 spot = At + way.normalized * 2.4f;
                Vector3 cover = yard.Cover(At + way.normalized * Mathf.Min(3.6f, way.magnitude - 1), 2.6f);
                if (cover.z > 0 && (to() - new Vector2(cover.x, cover.y)).magnitude < way.magnitude - 1) spot = new Vector2(cover.x, cover.y);
                for (float t = 0; t < 2 && (spot - At).magnitude > 0.25f; t += dt) { goal = spot; want = (spot - At).normalized * 3.1f; yield return null; }
                float first = Chance < 0.5f ? 1 : -1;
                yield return For(Between(0.7f, 1.4f), t =>
                {
                    if (tree > 0) return;
                    engrossed = true;
                    face = At * 2 - PlayerAt;
                    Body.Target.Hip.y = -0.05f;
                    Body.Target.Lean = V(-7, first * Mathf.Sin(t * 6.3f) * 22, 0);
                    Body.Target.Head = V(2, first * Mathf.Sin(t * 6.3f) * 70, 0);
                    Body.Target.Left = V(-0.27f, 0.14f, -0.1f); Body.Target.Right = V(0.27f, 0.14f, -0.1f);
                    Body.Target.Lid = 1.1f;
                });
            }
        }

        /// <summary>Learned from a calendar in the break room.</summary>
        IEnumerator Kata()
        {
            float yaw = Body.Yaw;
            yield return For(0.55f, t => { Stance(); Body.Target.Left = V(-0.06f, 0.3f, 0.32f); Body.Target.Right = V(0.13f, 0.18f, 0.12f); });
            for (int i = 0; i < 4; i++)
            {
                bool left = i % 2 == 0;
                bool struck = false;
                yield return For(0.27f, t =>
                {
                    Stance();
                    if (!struck) { struck = true; yard.Say("Hover", Nose, 0.2f, 1.3f + i * 0.08f, 14); yard.Say("GnomeKick", Nose, 0.22f, Voice * 1.15f, 14); }
                    float reach = Kit.Out(t * 2.4f);
                    Vector3 fist = V(0, 0.3f, 0.2f + reach * 0.16f), rest = V(0.17f, 0.15f, 0.08f);
                    Body.Target.Left = left ? fist : V(-rest.x, rest.y, rest.z);
                    Body.Target.Right = left ? rest : fist;
                    Body.Target.Lean = V(10, left ? 26 : -26, 0);
                    Body.Target.Head.y = left ? -26 : 26;
                });
            }
            // The kick, which goes higher in the calendar.
            yield return For(0.5f, t =>
            {
                float up = Mathf.Sin(Mathf.Clamp01(t * 1.3f) * Mathf.PI);
                Stance();
                Body.Target.Loose = true;
                Body.Target.FootLeft = V(-0.05f, 0.03f, 0); Body.Target.FootRight = V(0.09f, 0.05f + up * 0.34f, 0.05f + up * 0.33f);
                Body.Target.Lean = V(-26 * up, -14, 0);
                Body.Target.Hip.y = -0.01f;
                Body.Target.Left = V(-0.3f, 0.32f, 0.12f); Body.Target.Right = V(0.3f, 0.12f, -0.12f);
            });
            Body.Jump(2.7f);
            yard.Say("Hover", Nose, 0.25f, 0.9f, 16);
            while (!Body.Grounded) { Body.Yaw += 760 * dt; Arms(0.35f); Body.Target.FootLeft = V(-0.12f, 0.16f, 0.12f); Body.Target.FootRight = V(0.12f, 0.1f, 0.22f); Body.Target.Lid = 0.4f; yield return null; }
            yield return For(0.5f, t => { Stance(); face = PlayerAt; Body.Target.Hip.y = -0.1f; Body.Target.Left = V(-0.3f, 0.42f, 0.05f); Body.Target.Right = V(0.06f, 0.26f, 0.32f); });
            yield return For(0.8f, t => { face = PlayerAt; Body.Target.Left = V(-0.015f, 0.24f, 0.24f); Body.Target.Right = V(0.015f, 0.24f, 0.24f); Body.Target.Lean = V(34 * Mathf.Sin(t * Mathf.PI), 0, 0); Body.Target.Lid = 0; });

            void Stance()
            {
                engrossed = true;
                Body.Target.Stiff = 2.4f;
                Body.Target.Hip = V(0, -0.075f, 0);
                Body.Target.Lean = V(10, 0, 0);
                Body.Target.Head = V(-6, 0, 0);
                Body.Target.Swing = 0;
                Body.Target.Lid = 0.55f; Body.Target.BrowTilt = -20;
            }
        }

        // ---- The model in the wardrobe ----

        public void Present() { Reset(Vector2.zero, 180); Do(Catwalk(null), OnStage); }

        /// <summary>Something has changed: shows that first.</summary>
        public void Show(Choice what)
        {
            // Whatever was going on is over, also in the air.
            if (Body.Thrown || Vanished || Mathf.Abs(Body.Target.Lie) > 10) Reset(Vector2.zero, 180);
            Do(Catwalk(what), OnStage);
        }

        IEnumerator Catwalk(Choice? what)
        {
            yard.Puff(what == null ? 26 : 14, Foot + Vector3.up * 0.4f, 0.28f, Vector3.up * 0.7f, 1, 0.3f, 0.8f);
            yard.Say("Pop", Foot, 0.2f, 1, 20);
            if (what == null) { Body.Force(V(1.25f, 0.4f, 1.25f), 0); Body.Jump(2.4f); while (!Body.Grounded) { Arms(1); yield return null; } }
            else Body.Kick(Vector3.zero, Vector3.zero, 2.6f);
            for (Choice show = what ?? Choice.GnomeClothes; ; show = (Choice)UnityEngine.Random.Range((int)Choice.GnomeClothes, (int)Choice.GnomeAntics + 1))
            {
                switch (show)
                {
                    case Choice.GnomeClothes: yield return ShowClothes(); break;
                    case Choice.GnomeHats: yield return ShowHat(); break;
                    case Choice.GnomeBeards: yield return ShowBeard(); break;
                    case Choice.GnomeVoices: yield return ShowVoice(); break;
                    default: yield return Antic(yard.Behaviour); break;
                }
                yield return Turntable(Between(3, 4.5f));
            }
        }

        /// <summary>Back to the mark, and slowly from side to side.</summary>
        IEnumerator Turntable(float seconds)
        {
            return For(seconds, t =>
            {
                if (At.magnitude > 0.05f) { want = -At * 2.2f; goal = Vector2.zero; }
                FaceAudience(Mathf.Sin(t * Mathf.PI * 2) * 75);
                Look(Eye);
                Body.Target.Left = V(-0.21f, 0.05f, 0.02f);
                Body.Target.Lean.z += 4;
                Body.Target.Hip.x += 0.02f;
                Body.Target.Brow = 0.01f;
            });
        }

        void FaceAudience(float turn) { Vector3 way = Quaternion.Euler(0, turn, 0) * Up(PlayerAt - At, 0); face = At + new Vector2(way.x, way.z); }

        IEnumerator ShowClothes()
        {
            // Both hands on the front, a tug, and once around with everything that swings.
            yield return For(0.8f, t => { FaceAudience(0); Look(Eye); float tug = Mathf.Abs(Mathf.Sin(t * 9)) * 0.03f; Body.Target.Left = V(-0.08f, 0.19f - tug, 0.23f); Body.Target.Right = V(0.08f, 0.19f - tug, 0.23f); Body.Target.Lean = V(-7, 0, 0); Body.Target.Brow = 0.014f; });
            Body.Jump(1.6f);
            float yaw = Body.Yaw;
            yield return For(1.15f, t => { Body.Yaw = yaw + 360 * Kit.Smooth(t); Body.Target.Left = V(-0.34f, 0.26f, 0.05f); Body.Target.Right = V(0.34f, 0.26f, 0.05f); Body.Target.Head = V(-6, 0, 0); });
            yield return For(1.3f, t => { FaceAudience(28); Look(Eye); Body.Target.Left = V(-0.21f, 0.06f, 0.02f); Body.Target.Right = V(0.21f, 0.06f, 0.02f); Body.Target.Lean = V(-9, -14, 5); Body.Target.Hip.x = 0.04f; Body.Target.Head.z += 9; Body.Target.Lid = 0.55f; Body.Target.Brow = 0.018f; });
        }

        IEnumerator ShowHat()
        {
            // Up, all the way, and back without looking.
            yield return For(0.5f, t => { FaceAudience(0); Look(Eye); Body.Target.Right = V(0.17f, 0.54f, 0.08f); Body.Target.Head.x += 10; Body.Target.Lean.x += 8; });
            Body.ThrowHat(3.4f);
            yield return For(0.62f, t => { FaceAudience(0); Arms(0.8f); Body.Target.Head = V(-26, 0, 0); });
            while (Body.Hat != GnomeBody.HatState.On) { FaceAudience(0); Body.Target.Head = V(-16, 0, 0); yield return null; }
            yield return For(1.5f, t => { FaceAudience(-34); Look(Eye); Body.Target.Right = V(0.15f, 0.5f + Mathf.Abs(Mathf.Sin(t * 9)) * 0.02f, 0.13f); Body.Target.Left = V(-0.21f, 0.05f, 0.02f); Body.Target.Head.z = 11; Body.Target.Brow = 0.02f; Body.Target.Lid = 0.7f; });
        }

        IEnumerator ShowBeard()
        {
            yield return For(1.7f, t =>
            {
                FaceAudience(Mathf.Sin(t * 5) * 30);
                Look(Eye);
                // One hand after the other, from the chin to the tip.
                float a = Mathf.Repeat(t * 2, 1), b = Mathf.Repeat(t * 2 + 0.5f, 1);
                Body.Target.Left = V(-0.06f, 0.3f - a * 0.2f, 0.27f + Mathf.Sin(a * Mathf.PI) * 0.03f); Body.Target.Right = V(0.06f, 0.3f - b * 0.2f, 0.27f + Mathf.Sin(b * Mathf.PI) * 0.03f);
                Body.Target.Head.x -= 12;
                Body.Target.Lid = 0.45f;
            });
            // As in the advertisement.
            yield return For(1.2f, t => { FaceAudience(0); float s = Mathf.Sin(t * 12) * (1 - t * 0.5f); Body.Target.Stiff = 1.6f; Body.Target.Head = V(-8, s * 62, s * 10); Body.Target.Lean = V(-6, s * 16, 0); Body.Target.Lid = 0.3f; Body.Target.Left = V(-0.21f, 0.05f, 0.02f); Body.Target.Right = V(0.21f, 0.05f, 0.02f); });
        }

        IEnumerator ShowVoice()
        {
            yield return For(0.4f, t => { FaceAudience(0); Look(Eye); Body.Target.Right = V(0.03f, 0.26f, 0.27f); Body.Target.Lean = V(-8, 0, 0); });
            yard.Speak(this, GnomeLines.Model, null, true);
            yield return For(2, t =>
            {
                FaceAudience(0);
                Look(Eye);
                float s = Mathf.Sin(clock * 7);
                Body.Target.Lean = V(-7 - s * 3, s * 5, 0);
                Body.Target.Left = V(-0.3f, 0.3f + s * 0.07f, 0.17f); Body.Target.Right = V(0.3f, 0.36f - s * 0.07f, 0.17f);
                Body.Target.Brow = 0.018f;
            });
        }

        // ---- Joy ----

        IEnumerator Rejoice()
        {
            yield return For(Between(0, 0.45f), t => Look(V(0, 3, 0)));
            bool hat = Chance < 0.45f;
            if (Chance < 0.4f) yard.Speak(this, GnomeLines.Cheer, null, true);
            if (yard.Antics == Dancer) { yield return Dance(4.8f); yield break; }
            if (yard.Antics == Dramatic) { yield return Declaim(false); yield break; }
            if (yard.Antics == Ninja && !hat) { yield return Kata(); yield break; }
            for (int hop = UnityEngine.Random.Range(2, 5); hop > 0; hop--)
            {
                yield return For(0.15f, t => { Body.Target.Hip.y = -0.07f; Body.Target.Scale = V(1.1f, 0.82f, 1.1f); Body.Target.Stiff = 1.8f; Arms(0); });
                Body.Jump(Between(2.1f, 3));
                if (hat && hop == 1) Body.ThrowHat(Between(4.6f, 5.6f));
                float spin = Chance < 0.3f ? 360 : 0;
                while (!Body.Grounded)
                {
                    Arms(1);
                    Body.Yaw += spin * dt * 2;
                    Body.Target.Head = V(-14, 0, Wave(14) * 8);
                    Body.Target.FootLeft = V(-0.15f, 0.06f, -0.06f);
                    Body.Target.FootRight = V(0.15f, 0.08f, 0.1f);
                    Body.Target.Brow = 0.018f;
                    yield return null;
                }
                yield return For(0.1f, t => { Body.Target.Hip.y = -0.05f; Arms(0.6f); });
            }
            // Under the hat with open arms.
            while (Body.Hat == GnomeBody.HatState.Thrown)
            {
                Arms(1);
                Body.Target.Head = V(-32, 0, 0);
                Body.Target.Hip.x = Mathf.Sin(clock * 9) * 0.03f;
                yield return null;
            }
            if (yard.Antics == Clumsy && Chance < 0.5f) { yield return Trip(); yield break; }
            yield return For(0.7f, t =>
            {
                Body.Target.Left = V(-0.1f, 0.3f, 0.22f); Body.Target.Right = V(0.1f + Mathf.Sin(clock * 20) * 0.05f, 0.31f, 0.22f);
                Body.Target.Head.z = 9; Body.Target.Lid = 0.4f;
            });
        }

        IEnumerator Hug(Gnome friend)
        {
            for (float t = 0; t < 2.2f && (friend.At - At).magnitude > 0.62f; t += dt)
            {
                Vector2 way = friend.At - At;
                want = way.normalized * 1.8f; goal = friend.At;
                face = friend.At;
                Body.Target.Left = V(-0.34f, 0.34f, 0.16f); Body.Target.Right = V(0.34f, 0.34f, 0.16f);
                Body.Target.Swing = 0;
                Body.Target.Lid = 1.2f; Body.Target.Brow = 0.018f;
                yield return null;
            }
            if ((friend.At - At).magnitude > 1) { yield return Rejoice(); yield break; }
            Body.Kick(V(80, 0, 0), Vector3.zero, 1.5f);
            float side = seed < friend.seed ? 1 : -1;
            hugging = friend;
            yield return For(1.9f, t =>
            {
                face = friend.At;
                Vector2 way = friend.At - At;
                if (way.magnitude > 0.42f) Body.At += way.normalized * Mathf.Min(dt * 1.5f, way.magnitude - 0.42f) * 0.5f;
                float rock = Mathf.Sin(clock * 7) * side;
                Body.Target.Left = V(-0.12f, 0.22f + side * 0.05f, 0.33f); Body.Target.Right = V(0.12f, 0.22f - side * 0.05f, 0.33f);
                Body.Target.Lean = V(9, 0, 9 * Mathf.Sin(t * 22));
                Body.Target.Hip = V(0.02f * Mathf.Sin(t * 22), Mathf.Abs(rock) * 0.012f, 0);
                Body.Target.Head = V(4, 26 * side, 12 * side);
                Body.Target.Lid = 0;
                Body.Target.Brow = 0.02f;
            });
            hugging = null;
            Body.Jump(2.2f);
            yield return For(0.6f, t => Arms(1));
        }

        Gnome hugging;
        bool dancing, inLine;
        /// <summary>Close on purpose: these two are not pushed apart.</summary>
        public bool IsWith(Gnome other) { return hugging == other || Mate == other && ladderOut || dancing && other.dancing; }

        IEnumerator Conga(int place)
        {
            yield return For(Between(0, 0.35f), t => Look(V(0, 3, 0)));
            Body.Jump(Between(2.2f, 3));
            if (Chance < 0.6f) Body.ThrowHat(Between(4.6f, 6));
            yield return For(0.75f, t => Arms(1));
            float beat = 0;
            dancing = true;
            while (yard.CongaLeft > 0)
            {
                Vector2 to = yard.CongaPlace(place), ahead = yard.CongaPlace(place - 0.6f);
                float gap = (to - At).magnitude;
                goal = to + (ahead - to).normalized * 0.6f;
                inLine = gap < (inLine ? 0.7f : 0.35f);
                want = inLine ? (ahead - to).normalized * yard.CongaSpeed + (to - At) * 1.6f : (to - At).normalized * Mathf.Clamp(gap * 1.8f, 1.1f, 3.4f);
                // Step, step, step, kick.
                float now = yard.CongaBeat % 4, sway = Mathf.Sin(yard.CongaBeat * Mathf.PI);
                Body.Target.Swing = inLine ? 0 : 1;
                Body.Target.Hip.x = sway * 0.045f;
                Body.Target.Lean = V(3, sway * 7, -sway * 10);
                Body.Target.Head = V(-6, 0, sway * 13);
                Body.Target.Brow = 0.014f;
                Body.Target.Lid = 0.7f;
                if (inLine)
                {
                    if (place == 0) { Body.Target.Left = V(-0.27f, 0.42f + sway * 0.1f, 0.12f); Body.Target.Right = V(0.27f, 0.42f - sway * 0.1f, 0.12f); }
                    else { Body.Target.Left = V(-0.13f, 0.27f, 0.32f); Body.Target.Right = V(0.13f, 0.27f, 0.32f); }
                }
                if (now < beat && inLine)
                {
                    Body.Jump(1.75f);
                    Body.Kick(V(0, 0, place % 2 == 0 ? 130 : -130), Vector3.zero, 0.5f);
                    yard.Say("Step", Foot, 0.16f, 0.8f, 20);
                }
                if (!Body.Grounded)
                {
                    bool leftLeg = Mathf.Floor(yard.CongaBeat / 4) % 2 == 0;
                    Body.Target.FootLeft = leftLeg ? V(-0.3f, 0.12f, 0.1f) : V(-0.08f, 0, 0.03f);
                    Body.Target.FootRight = leftLeg ? V(0.08f, 0, 0.03f) : V(0.3f, 0.12f, 0.1f);
                }
                beat = now;
                yield return null;
            }
            dancing = inLine = false;
            yield return Rejoice();
        }

        // ---- Coming and going ----

        IEnumerator Arrive()
        {
            Body.Force(V(1.25f, 0.35f, 1.25f), 0);
            Body.Jump(Between(4, 4.6f));
            yard.Say("Spring", Foot, 0.3f, 1.1f, 30);
            while (!Body.Grounded)
            {
                Arms(1);
                Body.Target.Head = V(-10, 0, 0);
                Body.Target.FootLeft = V(-0.17f, 0.05f, -0.05f); Body.Target.FootRight = V(0.17f, 0.09f, 0.08f);
                Body.Target.Lid = 1.3f; Body.Target.Brow = 0.02f;
                yield return null;
            }
            // Ta-da.
            yield return For(0.95f, t => { face = PlayerAt; Body.Target.Lean = V(-9, 0, 0); Arms(0.62f); Body.Target.Head = V(-4, 0, Mathf.Sin(t * 14) * 8); Body.Target.Brow = 0.018f; });
            yield return Shake(0.45f);
            // Reports for duty.
            yard.Speak(this, GnomeLines.Hello);
            waving = false;
            greetAgain = 0;
            greet = 1.3f;
            rank = Working;
            yield return For(1.35f, t => face = PlayerAt);
            greetAgain = 20;
        }

        /// <summary>The contract has ended: a wave, a jump, and down through the snow.</summary>
        IEnumerator GoAway()
        {
            yield return For(Between(0.1f, 1.2f), null);
            yield return For(0.9f, t => { Body.Target.Right = V(0.27f + Mathf.Sin(clock * 15) * 0.1f, 0.52f, 0.1f); Look(Eye); Body.Target.BrowTilt = 18; });
            yield return For(0.18f, t => { Body.Target.Hip.y = -0.07f; Body.Target.Scale = V(1.1f, 0.8f, 1.1f); Body.Target.Stiff = 1.6f; });
            Body.Jump(3);
            Body.Sinks = true;
            bool through = false;
            while (Body.Air > -1.5f)
            {
                Arms(1);
                if (Body.Air < -0.1f && !through) { through = true; yard.Puff(16, Foot, 0.2f, Vector3.up * 1.6f, 0.9f, 0.24f, 0.8f); yard.Say("Pop", Foot, 0.2f, 0.8f, 24); }
                yield return null;
            }
            Hide();
            yield return null;
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
        /// <summary>For the demo: stands in the way.</summary>
        public void DebugWait(Vector2 at, float yaw) { Reset(at, yaw); Do(Idle(20), Fleeing); }
        public void DebugWalk(Vector2 from, Vector2 to, float pace) { Reset(from, 90); Do(Go(to, pace), Working); }
#endif
    }
}
