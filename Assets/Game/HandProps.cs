using System;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>Short performances of the hands: one per upgrade, some for a good deposit and a few to pass the time.</summary>
    public enum Act { None, Boots, Tighten, Thermos, Accounting, Grabber, Snowball, Whistle, Espresso, Sticky, Extinguish, Steer, Card, Coins, Alarm, Stamp, Strike, ThumbsUp, FistPump, Clap, Brush, Rub, Warm, Wiggle }

    /// <summary>Plays the hand performances with the things they need. All positions are relative to the eyes.</summary>
    public class HandProps
    {
        const int Red = 0xB3262E, Cream = 0xE7D9B8, Orange = 0xD9772B, Gold = 0xD9A441, Teal = 0x1E6B66, Dark = 0x23252C, Green = 0x1F5A3A;

        struct Key { public float T; public HandPose Pose; }

        public Act Now { get; private set; }
        /// <summary>What the performance asks of the head: extra pitch, yaw and roll in degrees and extra field of view.</summary>
        public Vector3 Nod { get; private set; }
        public float Wide { get; private set; }
        public bool UsesLeft { get; private set; }
        public bool UsesRight { get; private set; }
        /// <summary>Trembling of hands and head, 0 to 1.</summary>
        public float Shiver { get; private set; }
        /// <summary>How far each boot (left, right) is kicked up into view.</summary>
        public readonly float[] Kick = new float[2];

        /// <summary>A puff of breath with this strength; a boot (0 left, 1 right) coming down; snow falling from a point near the eyes.</summary>
        public Action<float> Breath;
        public Action<int> Stomp;
        public Action<Vector3> Crumbs;
        /// <summary>White cloud blown out of a nozzle near the eyes.</summary>
        public Action<Vector3> Spray;

        Glove left, right;
        Transform thermos, cup, calculator, strip, bigKey, whistle, snowball;
        Transform sticky, tape, extinguisher, wheel, card, cashBox, coin, clock, form, mark, stamp, clipboard, strikes, pen;
        Transform[] things;
        float time, before, tapped, stripLength;
        Spring stripSpring, ballSquash, turning;

        static readonly float[] Seconds = { 0, 1.9f, 1.95f, 2, 2.15f, 1.7f, 2.2f, 1.8f, 2, 2.1f, 2, 2.1f, 1.7f, 2, 2, 2.1f, 2.1f, 1.15f, 1.2f, 1.25f, 1.15f, 2, 2.3f, 1.5f };

        static Quaternion Q(float pitch, float yaw, float roll) { return Quaternion.Euler(pitch, yaw, roll); }

        static Key K(float t, float x, float y, float z, Quaternion turn, float fingers, float thumb = 0.3f, float index = -1, float spread = 0.2f)
        {
            return new Key { T = t, Pose = new HandPose(new Vector3(x, y, z), turn, fingers, thumb, index, spread) };
        }

        public void Build(Transform view, Glove leftGlove, Glove rightGlove)
        {
            left = leftGlove;
            right = rightGlove;
            // Held upright in a fist: the top points to the side of the thumb.
            Quaternion upright = Q(0, 0, 90);
            thermos = Held("Thermos", Thermos(), right, new Vector3(0.02f, -0.046f, 0.08f), upright);
            cup = Held("Espresso", Espresso(), right, new Vector3(-0.034f, -0.05f, 0.1f), upright);
            cup.localScale = Vector3.one * 1.4f;
            whistle = Held("Whistle", Whistle(), right, new Vector3(-0.056f, -0.034f, 0.108f), Q(0, 0, 90));
            whistle.localScale = Vector3.one * 1.45f;
            calculator = Held("Calculator", Calculator(), left, new Vector3(0, -0.038f, 0.085f), Q(0, 0, 180));
            strip = Kit.Make("Paper strip", Strip(), calculator, new Vector3(0, 0.014f, 0.066f));
            bigKey = Kit.Make("Big key", new MeshBuilder().Box(Vector3.zero, new Vector3(0.026f, 0.014f, 0.017f), Paint.Light(0xE8662A, 0.8f), 0.004f).Build("Big key"), calculator, new Vector3(0.022f, 0.016f, -0.052f));
            snowball = Kit.Make("Tiny snowball", new MeshBuilder().Ball(Vector3.zero, 0.05f, Paint.Snow(), 4, 0.05f, 3).Build("Tiny snowball"), view);
            BuildLater(view);
            things = new[] { thermos, cup, whistle, calculator, snowball, sticky, tape, extinguisher, wheel, card, cashBox, coin, clock, form, stamp, clipboard, pen };
            Stop();
        }

        static Transform Held(string name, Mesh mesh, Glove hand, Vector3 at, Quaternion turn)
        {
            Transform t = Kit.Make(name, mesh, hand.Root, at);
            t.localRotation = turn;
            return t;
        }

        public void Start(Act act)
        {
            Stop();
            Now = act;
            time = 0;
            stripLength = tapped = 0;
            stripSpring = ballSquash = turning = new Spring();
        }

        public void Stop()
        {
            Now = Act.None;
            UsesLeft = UsesRight = false;
            Nod = Vector3.zero;
            Wide = Shiver = Kick[0] = Kick[1] = 0;
            foreach (Transform t in things) t.gameObject.SetActive(false);
        }

        /// <summary>Whether the moment lies in the part of the performance that this frame covers.</summary>
        bool At(float moment) { return before < moment && time >= moment; }

        /// <summary>Rises from 0 to 1 and falls back.</summary>
        static float Hump(float t, float from, float to) { return Mathf.Sin(Mathf.PI * Kit.Smooth(Kit.Part(t, from, to))); }

        static HandPose Sample(Key[] keys, float t)
        {
            if (t <= keys[0].T) return keys[0].Pose;
            for (int i = 1; i < keys.Length; i++)
                if (t < keys[i].T) return HandPose.Lerp(keys[i - 1].Pose, keys[i].Pose, Kit.Smooth((t - keys[i - 1].T) / (keys[i].T - keys[i - 1].T)));
            return keys[keys.Length - 1].Pose;
        }

        /// <summary>Moves on and replaces the poses of the hands that take part.</summary>
        public void Tick(float dt, ref HandPose l, ref HandPose r)
        {
            if (Now == Act.None) return;
            before = time;
            time += dt;
            float end = Seconds[(int)Now], t = time;
            if (t >= end) { Stop(); return; }
            Key[] lk = null, rk = null;
            Nod = Vector3.zero;
            Wide = Shiver = 0;
            switch (Now)
            {
                case Act.Boots: Boots(t); lk = rk = Balance; break;
                case Act.Tighten: Tighten(t, ref lk, ref rk); break;
                case Act.Thermos: Drink(t); rk = ThermosKeys; break;
                case Act.Accounting: Count(t, dt); lk = HoldKeys; rk = TapKeys; break;
                case Act.Grabber: rk = GrabKeys; Nod = new Vector3(0, 2.5f * Hump(t, 0.3f, 1.3f), 0); break;
                case Act.Snowball: Shape(t, dt); lk = CupKeys; rk = PressKeys; break;
                case Act.Whistle: Blow(t); lk = PointKeys; rk = WhistleKeys; break;
                case Act.Espresso: Shot(t); rk = EspressoKeys; break;
                case Act.Sticky: Peel(t); lk = TrayKeys; rk = PeelKeys; break;
                case Act.Extinguish: Extinguish(t); lk = NozzleKeys; rk = BottleKeys; break;
                case Act.Steer: Vote(t, dt); break;
                case Act.Card: Punch(t); lk = CardKeys; rk = PunchKeys; break;
                case Act.Coins: Pay(t); lk = CoinTrayKeys; rk = CatchKeys; break;
                case Act.Alarm: Ring(t); lk = TrayKeys; rk = SlapKeys; break;
                case Act.Stamp: Approve(t); lk = FormKeys; rk = StampKeys; break;
                case Act.Strike: Manage(t); lk = FormKeys; rk = PenKeys; break;
                case Act.Brush:
                    lk = rk = BrushKeys;
                    if (At(0.3f) || At(0.52f) || At(0.74f)) { Sound.Play("Step", 0.35f, 1.7f); left.Press(3); right.Press(3); Crumbs(new Vector3(0, -0.2f, 0.45f)); }
                    break;
                case Act.ThumbsUp: rk = ThumbKeys; if (At(0.3f)) { right.Press(3); Sound.Play("Pop", 0.35f, 0.7f); } break;
                case Act.FistPump:
                    rk = PumpKeys;
                    if (At(0.42f) || At(0.78f)) { Sound.Play("Thud", 0.3f, 1.5f); right.Press(3); }
                    Nod = new Vector3(1.6f * (Hump(t, 0.36f, 0.6f) + 0.6f * Hump(t, 0.72f, 0.95f)), 0, 0);
                    break;
                case Act.Clap:
                    lk = rk = ClapKeys;
                    if (At(0.28f) || At(0.5f) || At(0.72f)) { Sound.Play("Thud", 0.35f, 1.9f); left.Press(5); right.Press(5); Crumbs(new Vector3(0, -0.13f, 0.5f)); }
                    break;
                case Act.Rub: lk = rk = RubKeys; break;
                case Act.Warm:
                    lk = rk = WarmKeys;
                    if (At(0.55f) || At(0.95f)) Breath(1);
                    Nod = new Vector3(2.2f * Hump(t, 0.3f, 1.3f), 0, 0);
                    break;
                case Act.Wiggle: lk = rk = WiggleKeys; break;
            }
            // Eases out of and back into whatever the hands would do otherwise.
            float share = Kit.Smooth(t / 0.14f) * Kit.Smooth((end - t) / 0.24f);
            UsesLeft = lk != null || Now == Act.Steer;
            UsesRight = rk != null || Now == Act.Steer;
            if (Now == Act.Steer)
            {
                l = HandPose.Lerp(l, Glove.OnWheel(-1, 0.38f * wheel.localScale.x).Within(rimAt, rimTurn), share);
                r = HandPose.Lerp(r, Glove.OnWheel(1, 0.38f * wheel.localScale.x).Within(rimAt, rimTurn), share);
                return;
            }
            if (UsesLeft) l = HandPose.Lerp(l, Fine(Sample(lk, t), t, -1).Mirror(), share);
            if (UsesRight) r = HandPose.Lerp(r, Fine(Sample(rk, t), t, 1), share);
        }

        /// <summary>Small movements on top of the keys.</summary>
        HandPose Fine(HandPose p, float t, int side)
        {
            if (Now == Act.Rub || Now == Act.Warm && t > 1.25f)
            {
                float on = Now == Act.Rub ? Kit.Part(t, 0.2f, 0.4f) * Kit.Part(t, 1.8f, 1.6f) : Kit.Part(t, 1.3f, 1.45f) * Kit.Part(t, 2.1f, 1.95f);
                p.At += p.Turn * new Vector3(0, 0, Mathf.Sin(t * 26) * side * 0.022f * on);
            }
            if (Now == Act.Wiggle)
            {
                p.Fingers += Mathf.Sin(t * 17 + side) * 0.22f;
                p.Index += Mathf.Sin(t * 17 + side + 1.3f) * 0.25f;
            }
            if (Now == Act.Warm) p.Fingers += Mathf.Sin(t * 11 + side) * 0.06f;
            if (Now == Act.Brush) p.At += p.Turn * new Vector3(0, 0, Mathf.Sin(t * 28.5f) * side * 0.03f * Kit.Part(t, 0.15f, 0.25f) * Kit.Part(t, 0.95f, 0.8f));
            if (Now == Act.Sticky && side > 0) p.Turn *= Q(0, 0, Mathf.Sin((t - 0.8f) * 30) * 24 * Kit.Part(t, 0.8f, 0.86f) * Kit.Part(t, 1.42f, 1.34f));
            if (Now == Act.Alarm && side < 0) p.At += new Vector3(Mathf.Sin(t * 95), Mathf.Cos(t * 83), 0) * 0.004f * Ringing(t);
            if (Now == Act.Extinguish && side < 0) p.Turn *= Q(Mathf.Sin(t * 9) * 5 * Blowing(t), Mathf.Sin(t * 6.5f) * 13 * Blowing(t), 0);
            return p;
        }

        // ---- Agile Boots ----

        static readonly Key[] Balance =
        {
            K(0, 0.34f, -0.25f, 0.42f, Q(-10, 10, -10), 0.5f), K(0.4f, 0.42f, -0.17f, 0.44f, Q(-5, 35, 5), 0.1f, 0, 0.05f, 1), K(0.72f, 0.36f, -0.29f, 0.42f, Q(8, 15, -15), 0.9f, 0.8f),
            K(1.1f, 0.42f, -0.17f, 0.44f, Q(-5, 35, 5), 0.1f, 0, 0.05f, 1), K(1.45f, 0.35f, -0.29f, 0.42f, Q(8, 10, -20), 1, 0.9f), K(1.9f, 0.31f, -0.27f, 0.43f, Q(-12, -10, -25), 0.6f)
        };

        void Boots(float t)
        {
            for (int k = 0; k < 2; k++)
            {
                // Up slowly with a little shake of the toe, held for a look, then down hard.
                float s = t - (k == 0 ? 0.72f : 0);
                Kick[1 - k] = s < 0.5f ? Kit.OutBack(Kit.Part(s, 0.05f, 0.38f), 1.3f) : 1 - Kit.In(Kit.Part(s, 0.5f, 0.68f));
                if (At((k == 0 ? 0.72f : 0) + 0.68f)) Stomp(1 - k);
                if (At((k == 0 ? 0.72f : 0) + 0.12f)) Sound.Play("Spring", 0.25f, 1.5f);
            }
            Nod = new Vector3(5 * Hump(t, 0, 1.6f), 0, 1.6f * (Hump(t, 0.05f, 0.7f) - Hump(t, 0.77f, 1.42f)));
        }

        // ---- Compression Gloves ----

        static readonly Key[] ShowGlove = { K(0, 0.12f, -0.2f, 0.46f, Q(-60, 5, -25), 0.3f), K(0.3f, 0.12f, -0.15f, 0.46f, Q(-72, 5, -18), 0.12f, 0.1f, -1, 0.9f), K(0.46f, 0.125f, -0.165f, 0.455f, Q(-68, 5, -18), 0.3f, 0.2f, -1, 0.5f),
            K(0.54f, 0.115f, -0.115f, 0.47f, Q(-80, 0, -15), 0.02f, -0.3f, -1, 1.3f), K(0.7f, 0.12f, -0.14f, 0.46f, Q(-70, 5, -20), 0.35f) };
        static readonly Key[] PullGlove = { K(0, 0.12f, -0.3f, 0.42f, Q(0, -50, -40), 0.3f), K(0.3f, 0.0f, -0.205f, 0.43f, Q(-5, -78, -55), 0.75f, 0.6f), K(0.44f, 0.0f, -0.2f, 0.43f, Q(-5, -78, -55), 0.95f, 1),
            K(0.54f, 0.02f, -0.3f, 0.41f, Q(18, -70, -50), 1, 1), K(0.7f, 0.14f, -0.3f, 0.41f, Q(5, -40, -35), 0.4f) };
        static readonly Key[] Knock = { K(1.36f, 0.16f, -0.18f, 0.45f, Q(-20, -45, -60), 1, 0.9f), K(1.5f, 0.21f, -0.16f, 0.43f, Q(-20, -60, -60), 1, 1), K(1.6f, 0.1f, -0.17f, 0.47f, Q(-20, -80, -60), 1, 1), K(1.72f, 0.17f, -0.18f, 0.45f, Q(-18, -60, -55), 1, 1) };

        void Tighten(float t, ref Key[] lk, ref Key[] rk)
        {
            const float half = 0.68f;
            if (t < half * 2)
            {
                bool first = t < half;
                float s = first ? t : t - half;
                lk = Shift(first ? ShowGlove : PullGlove, first ? 0 : half);
                rk = Shift(first ? PullGlove : ShowGlove, first ? 0 : half);
                if (At((first ? 0 : half) + 0.5f)) { Sound.Play("Spring", 0.5f, first ? 1.1f : 1.3f); (first ? left : right).Press(-5); }
                Nod = new Vector3(1.5f * Hump(s, 0.42f, 0.66f), first ? -2 : 2, 0);
                return;
            }
            lk = rk = Knock;
            if (At(1.6f)) { Sound.Play("Thud", 0.6f, 1.2f); left.Press(7); right.Press(7); Crumbs(new Vector3(0, -0.15f, 0.5f)); }
        }

        // One buffer for each hand, because both can be late at the same time.
        readonly Key[] shifted = new Key[8], shiftedToo = new Key[8];

        /// <summary>The same keys, some time later.</summary>
        Key[] Shift(Key[] keys, float by)
        {
            if (by == 0) return keys;
            Key[] to = keys == ShowGlove ? shifted : shiftedToo;
            for (int i = 0; i < to.Length; i++) { to[i] = keys[Mathf.Min(i, keys.Length - 1)]; to[i].T += by; }
            return to;
        }

        // ---- Company Thermos ----

        static readonly Quaternion Cup = Q(0, -25, -90);
        static readonly Key[] ThermosKeys =
        {
            K(0, 0.24f, -0.5f, 0.34f, Cup, 0.62f, 0.5f), K(0.16f, 0.24f, -0.5f, 0.34f, Cup, 0.62f, 0.5f), K(0.45f, 0.15f, -0.17f, 0.46f, Q(-8, 0, 6) * Cup, 0.62f, 0.5f), K(0.62f, 0.14f, -0.18f, 0.45f, Q(5, 10, -4) * Cup, 0.62f, 0.5f),
            K(0.86f, 0.07f, -0.17f, 0.27f, Q(-58, 0, 0) * Cup, 0.62f, 0.5f), K(1.3f, 0.07f, -0.135f, 0.27f, Q(-84, 0, 0) * Cup, 0.62f, 0.5f), K(1.52f, 0.15f, -0.2f, 0.42f, Cup, 0.62f, 0.5f), K(1.62f, 0.15f, -0.19f, 0.42f, Cup, 0.62f, 0.5f),
            K(1.85f, 0.25f, -0.52f, 0.34f, Q(20, 0, 0) * Cup, 0.62f, 0.5f)
        };

        void Drink(float t)
        {
            thermos.gameObject.SetActive(t > 0.12f && t < 1.84f);
            if (At(0.5f)) Sound.Play("Pop", 0.5f, 1.1f);
            if (At(0.92f) || At(1.08f) || At(1.24f)) Sound.Play("Pop", 0.3f, 0.45f);
            if (At(1.5f)) Breath(1.6f);
            Nod = new Vector3(-5 * Hump(t, 0.7f, 1.5f), 0, 0);
            Shiver = 0.35f * Hump(t, 1.45f, 1.8f);
        }

        // ---- Creative Accounting ----

        static readonly Quaternion Calc = Q(-34, -22, 176);
        static readonly Key[] HoldKeys =
        {
            K(0, 0.2f, -0.55f, 0.36f, Calc, 0.35f, 0.4f), K(0.14f, 0.2f, -0.55f, 0.36f, Calc, 0.35f, 0.4f), K(0.42f, 0.1f, -0.27f, 0.48f, Calc, 0.35f, 0.4f), K(1.72f, 0.1f, -0.27f, 0.48f, Calc, 0.35f, 0.4f), K(2.1f, 0.2f, -0.6f, 0.36f, Calc, 0.35f, 0.4f)
        };
        static readonly Quaternion Poke = Q(6, -62, -20);
        static readonly Key[] TapKeys =
        {
            K(0, 0.27f, -0.28f, 0.42f, Q(-10, -20, -20), 0.8f, 0.8f, 0.2f), K(0.44f, 0.15f, -0.09f, 0.44f, Poke, 1, 0.9f, 0.15f), K(0.54f, 0.130f, -0.138f, 0.435f, Poke, 1, 0.9f, 0.2f), K(0.61f, 0.138f, -0.1f, 0.435f, Poke, 1, 0.9f, 0.12f),
            K(0.68f, 0.115f, -0.138f, 0.447f, Poke, 1, 0.9f, 0.2f), K(0.75f, 0.123f, -0.1f, 0.435f, Poke, 1, 0.9f, 0.12f), K(0.82f, 0.135f, -0.138f, 0.435f, Poke, 1, 0.9f, 0.2f), K(0.89f, 0.143f, -0.1f, 0.435f, Poke, 1, 0.9f, 0.12f),
            K(0.96f, 0.120f, -0.138f, 0.447f, Poke, 1, 0.9f, 0.2f), K(1.12f, 0.17f, -0.04f, 0.42f, Q(-12, -62, -20), 1, 0.9f, 0.05f), K(1.23f, 0.135f, -0.155f, 0.42f, Q(14, -62, -20), 1, 0.9f, 0.2f), K(1.38f, 0.135f, -0.15f, 0.42f, Q(12, -62, -20), 1, 0.9f, 0.2f),
            K(1.6f, 0.2f, -0.15f, 0.45f, Q(-10, -38, -88), 1, -0.6f), K(1.85f, 0.2f, -0.16f, 0.45f, Q(-6, -38, -88), 1, -0.6f)
        };

        void Count(float t, float dt)
        {
            calculator.gameObject.SetActive(t > 0.1f && t < 1.99f);
            for (int i = 0; i < 4; i++)
                if (At(0.54f + i * 0.14f)) { Sound.Play("Click", 0.6f, 1.2f + i * 0.12f); Sound.Play("Paper", 0.2f, 1.8f); tapped = 1; stripLength += 0.16f; left.Press(1.2f); }
            if (At(1.23f)) { Sound.Play("Bell", 0.5f, 1.5f); Sound.Play("Switch", 0.7f, 0.9f); tapped = 1; stripLength = 1.7f; left.Press(4); }
            tapped = Mathf.MoveTowards(tapped, 0, dt * 7);
            bigKey.localPosition = new Vector3(0.022f, 0.016f - 0.009f * tapped * (t > 1.1f ? 1 : 0), -0.052f);
            float length = Mathf.Max(0.02f, stripSpring.To(stripLength, 3.2f, 0.45f, dt));
            strip.localScale = new Vector3(1, 1, length);
            // The paper swings a little when it is printed.
            strip.localRotation = Q(-8 - stripSpring.Velocity * 6, Mathf.Sin(t * 7) * 3 * length, 0);
            Nod = new Vector3(3.5f * Hump(t, 0.3f, 1.8f), 0, 0);
        }

        // ---- Talent Grabber ----

        static readonly Key[] GrabKeys =
        {
            K(0, 0.26f, -0.26f, 0.36f, Q(-5, -12, -40), 0.7f), K(0.28f, 0.24f, -0.27f, 0.32f, Q(-8, -10, -55), 0.9f, 0.7f), K(0.42f, 0.22f, -0.17f, 0.46f, Q(-6, -14, -60), 1, 0.9f), K(0.95f, 0.22f, -0.18f, 0.45f, Q(-6, -16, -40), 1, 0.9f),
            K(1.25f, 0.23f, -0.19f, 0.43f, Q(-10, -12, -60), 0.8f, 0.6f), K(1.36f, 0.25f, -0.22f, 0.38f, Q(-14, -12, -50), 1, 0.8f), K(1.65f, 0.29f, -0.26f, 0.42f, Q(-12, -12, -25), 0.4f)
        };

        /// <summary>Length of the claw in metres and how far it is open during the performance.</summary>
        public void Reach(out float length, out float open, out float roll)
        {
            float t = time;
            length = 0.85f * (Kit.OutBack(Kit.Part(t, 0.38f, 0.56f), 1.2f) - Kit.Smooth(Kit.Part(t, 1.2f, 1.36f)));
            open = 0;
            for (int i = 0; i < 3; i++) open += Mathf.Sin(Mathf.PI * Kit.Part(t, 0.48f + i * 0.21f, 0.48f + (i + 1) * 0.21f));
            roll = 240 * Kit.Smooth(Kit.Part(t, 0.6f, 1.15f));
            if (At(0.38f)) Sound.Play("Spring", 0.7f, 0.9f);
            for (int i = 0; i < 3; i++) if (At(0.48f + (i + 0.93f) * 0.21f)) Sound.Play("Metal", 0.35f, 1.5f + i * 0.1f);
            if (At(1.34f)) { Sound.Play("Switch", 0.7f, 0.8f); right.Press(3); }
        }

        // ---- Pre-Rolled Funding ----

        static readonly Key[] CupKeys =
        {
            K(0, 0.22f, -0.5f, 0.38f, Q(-10, -20, 170), 0.35f, 0.2f),
            K(0.32f, 0.075f, -0.315f, 0.49f, Q(-15, -30, 172), 0.35f, 0.2f),
            K(0.62f, 0.07f, -0.295f, 0.49f, Q(-15, -30, 172), 0.5f, 0.4f),
            K(0.78f, 0.085f, -0.315f, 0.49f, Q(-15, -8, 172), 0.35f, 0.2f),
            K(0.95f, 0.08f, -0.29f, 0.49f, Q(-15, -8, 172), 0.5f, 0.4f),
            K(1.1f, 0.07f, -0.315f, 0.49f, Q(-15, -42, 172), 0.35f, 0.2f),
            K(1.25f, 0.07f, -0.29f, 0.49f, Q(-15, -42, 172), 0.5f, 0.4f),
            K(1.42f, 0.08f, -0.345f, 0.49f, Q(-15, -25, 172), 0.25f, 0f),
            K(1.5f, 0.08f, -0.28f, 0.49f, Q(-15, -25, 172), 0.15f, 0f),
            K(1.8f, 0.08f, -0.32f, 0.49f, Q(-15, -25, 172), 0.3f, 0.1f),
            K(2.2f, 0.25f, -0.45f, 0.4f, Q(-10, -20, 170), 0.4f)
        };
        static readonly Key[] PressKeys =
        {
            K(0, 0.27f, -0.28f, 0.42f, Q(-10, -20, -10), 0.3f),
            K(0.32f, 0.05f, -0.11f, 0.53f, Q(6, -55, -10), 0.3f, 0.2f),
            K(0.6f, 0.04f, -0.16f, 0.53f, Q(6, -55, -10), 0.5f, 0.5f),
            K(0.78f, 0.055f, -0.11f, 0.53f, Q(6, -85, -10), 0.3f, 0.2f),
            K(0.93f, 0.05f, -0.165f, 0.53f, Q(6, -85, -10), 0.5f, 0.5f),
            K(1.1f, 0.04f, -0.11f, 0.53f, Q(6, -35, -10), 0.3f, 0.2f),
            K(1.23f, 0.035f, -0.168f, 0.53f, Q(6, -35, -10), 0.5f, 0.5f),
            K(1.4f, 0.19f, -0.19f, 0.51f, Q(-10, -20, -40), 0.2f, 0.1f),
            K(1.95f, 0.2f, -0.14f, 0.46f, Q(-10, -36, -88), 1, -0.6f),
            K(2.2f, 0.26f, -0.2f, 0.44f, Q(-10, -20, -40), 0.6f)
        };

        void Shape(float t, float dt)
        {
            snowball.gameObject.SetActive(t > 0.1f && t < 2.12f);
            for (int i = 0; i < 3; i++)
                if (At(0.6f + i * 0.32f))
                {
                    ballSquash.Velocity -= 7;
                    Sound.Play("Step", 0.7f, 1.4f + i * 0.2f);
                    Crumbs(new Vector3(0, -0.17f, 0.46f));
                    left.Press(3); right.Press(3);
                }
            ballSquash.To(0, 5, 0.35f, dt);
            float size = 1.35f - 0.13f * (Kit.Part(t, 0.55f, 0.65f) + Kit.Part(t, 0.87f, 0.97f) + Kit.Part(t, 1.19f, 1.29f));
            // Tossed once and caught again, still resting in the left hand the whole time before.
            float toss = Kit.Part(t, 1.5f, 1.82f), rise = 4 * toss * (1 - toss) * 0.15f;
            if (At(1.5f)) Sound.Play("Spring", 0.2f, 1.8f);
            if (At(1.82f)) { Sound.Play("Pop", 0.5f, 0.9f); ballSquash.Velocity -= 6; left.Press(4); Crumbs(new Vector3(-0.03f, -0.16f, 0.46f)); }
            Vector3 palm = left.At + left.Turn * new Vector3(0, -0.07f - size * 0.012f, 0.075f);
            snowball.localPosition = palm + Vector3.up * rise;
            snowball.localRotation = Q(t * 60, t * 220 + toss * 300, 0);
            float s = Mathf.Clamp(ballSquash.Value, -0.4f, 0.4f);
            snowball.localScale = new Vector3(1 - s * 0.5f, 1 + s, 1 - s * 0.5f) * size;
            Nod = new Vector3(3 * Hump(t, 0.2f, 1.45f), 0, 0);
        }

        // ---- Seasonal Gnomes ----

        static readonly Key[] WhistleKeys =
        {
            K(0, 0.22f, -0.5f, 0.34f, Q(-20, -40, -60), 0.9f, 0.8f, 0.6f), K(0.12f, 0.22f, -0.5f, 0.34f, Q(-20, -40, -60), 0.9f, 0.8f, 0.6f), K(0.4f, 0.115f, -0.15f, 0.31f, Q(-25, -60, -60), 0.95f, 0.8f, 0.7f),
            K(0.62f, 0.11f, -0.145f, 0.3f, Q(-28, -60, -60), 1, 0.9f, 0.75f), K(1.15f, 0.11f, -0.145f, 0.3f, Q(-28, -60, -60), 1, 0.9f, 0.75f), K(1.35f, 0.15f, -0.22f, 0.36f, Q(-15, -50, -60), 0.9f, 0.8f, 0.6f), K(1.75f, 0.25f, -0.5f, 0.36f, Q(0, -30, -50), 0.7f)
        };
        static readonly Key[] PointKeys =
        {
            K(0, 0.3f, -0.27f, 0.43f, Q(-12, -10, -25), 0.4f), K(0.4f, 0.3f, -0.2f, 0.42f, Q(-40, -5, -60), 0.9f, 0.8f, 0.2f), K(0.56f, 0.24f, -0.09f, 0.54f, Q(-20, -8, -40), 1, 0.7f, 0), K(0.8f, 0.24f, -0.11f, 0.53f, Q(-14, -14, -40), 1, 0.7f, 0),
            K(0.95f, 0.26f, -0.06f, 0.55f, Q(-24, 4, -40), 1, 0.7f, 0), K(1.2f, 0.25f, -0.09f, 0.54f, Q(-18, -4, -40), 1, 0.7f, 0), K(1.75f, 0.3f, -0.27f, 0.43f, Q(-12, -10, -25), 0.4f)
        };

        void Blow(float t)
        {
            whistle.gameObject.SetActive(t > 0.1f && t < 1.74f);
            if (At(0.52f)) { Sound.Play("Bell", 0.45f, 2.4f); Breath(0.7f); }
            if (At(0.82f)) { Sound.Play("Bell", 0.6f, 2.7f); Breath(1.2f); }
            Shiver = 0.4f * (Kit.Part(t, 0.52f, 0.54f) * Kit.Part(t, 0.7f, 0.64f) + Kit.Part(t, 0.82f, 0.84f) * Kit.Part(t, 1.14f, 1.05f));
            Nod = new Vector3(-2 * Hump(t, 0.45f, 0.72f) - 3 * Hump(t, 0.76f, 1.2f), 0, 0);
        }

        // ---- Mandatory Espresso ----

        static readonly Key[] EspressoKeys =
        {
            K(0, 0.24f, -0.5f, 0.34f, Cup, 0.72f, 0.6f, 0.6f), K(0.14f, 0.24f, -0.5f, 0.34f, Cup, 0.72f, 0.6f, 0.6f), K(0.42f, 0.13f, -0.16f, 0.42f, Q(-6, 0, 5) * Cup, 0.72f, 0.6f, 0.6f, 1), K(0.6f, 0.13f, -0.175f, 0.42f, Q(6, 0, 0) * Cup, 0.72f, 0.6f, 0.6f, 1),
            K(0.78f, 0.075f, -0.15f, 0.25f, Q(-50, 0, 0) * Cup, 0.72f, 0.6f, 0.6f, 1), K(0.98f, 0.075f, -0.12f, 0.25f, Q(-100, 0, 0) * Cup, 0.72f, 0.6f, 0.6f, 1), K(1.12f, 0.16f, -0.12f, 0.42f, Q(-10, 0, 0) * Cup, 0.85f, 0.8f, 0.8f),
            K(1.2f, 0.16f, -0.11f, 0.42f, Q(-10, 0, 0) * Cup, 0.85f, 0.8f, 0.8f), K(1.34f, 0.17f, -0.34f, 0.42f, Q(5, 0, 0) * Cup, 0.85f, 0.8f, 0.8f), K(1.42f, 0.17f, -0.52f, 0.4f, Q(5, 0, 0) * Cup, 0.85f, 0.8f, 0.8f), K(1.75f, 0.2f, -0.17f, 0.42f, Q(-30, -30, -70), 1, 1)
        };

        void Shot(float t)
        {
            cup.gameObject.SetActive(t > 0.1f && t < 1.43f);
            if (At(0.86f)) Sound.Play("Pop", 0.35f, 0.5f);
            if (At(1.38f)) { Sound.Play("Wood", 0.8f, 1.2f); Breath(1.3f); }
            Shiver = Kit.Part(t, 1.05f, 1.2f) * Kit.Part(t, 1.85f, 1.45f);
            Wide = 7 * Kit.OutBack(Kit.Part(t, 1.06f, 1.24f)) * Kit.Smooth(Kit.Part(t, 1.95f, 1.5f));
            Nod = new Vector3(-7 * Hump(t, 0.66f, 1.14f) + 2 * Hump(t, 1.3f, 1.5f), 0, 0);
        }

        // ---- The later upgrades: their goods from the order sheet, in the hands ----

        /// <summary>From a model that stands on the ground and faces -Z to one that lies in the fingers of an open hand and faces out of the palm.</summary>
        static readonly Quaternion FromPalm = Quaternion.LookRotation(Vector3.up, Vector3.forward), OnPalm = Quaternion.Euler(0, 0, 180);
        static readonly Quaternion Tray = Q(-6, -20, 176), Open = Q(-40, -20, 176);

        void BuildLater(Transform view)
        {
            sticky = Goods(Upgrade.Rolling, 0.2f, left, new Vector3(0, -0.03f, 0.085f), OnPalm, Vector3.zero);
            tape = Held("Sticky tape", Tape(), right, new Vector3(0, -0.032f, 0.12f), Quaternion.identity);
            extinguisher = Goods(Upgrade.FireSafety, 0.34f, right, new Vector3(0, -0.046f, 0.08f), Q(0, 0, 90) * Q(0, 90, 0), new Vector3(0, 0.8f, 0));
            wheel = Kit.Make("Wheel", Icons.Gear(Upgrade.Steering), view);
            wheel.localScale = Vector3.one * 0.42f;
            card = Goods(Upgrade.ShuttleCard, 0.165f, left, new Vector3(0, -0.04f, 0.165f), FromPalm, new Vector3(0, 0.4f, 0));
            cashBox = Goods(Upgrade.PettyCash, 0.27f, left, new Vector3(0, -0.03f, 0.085f), OnPalm, Vector3.zero);
            coin = Kit.Make("Coin", new MeshBuilder().Cylinder(V(0, -0.0025f, 0), 0.02f, 0.02f, 0.005f, Paint.Steel(0xE0B050), 24, null, 0.0015f).Build("Coin"), view);
            clock = Goods(Upgrade.JustInTime, 0.2f, left, new Vector3(0, -0.03f, 0.085f), OnPalm, Vector3.zero);
            form = Held("Form", Form(), left, new Vector3(0, -0.034f, 0.11f), OnPalm);
            mark = Kit.Make("Approval", Mark(), form, new Vector3(0.012f, 0.0035f, -0.02f));
            mark.localRotation = Q(0, 16, 0);
            stamp = Held("Stamp", StampModel(), right, new Vector3(0, -0.046f, 0.08f), Q(0, 0, 90));
            clipboard = Goods(Upgrade.GnomeManagement, 0.25f, left, new Vector3(0, -0.034f, 0.11f), FromPalm, new Vector3(0, 0.46f, 0));
            strikes = Kit.Make("Red pen", new MeshBuilder().Box(V(0, 0, 0), V(0.42f, 0.022f, 0.006f), Paint.Plain(Red, 0.6f), 0.002f).Build("Red pen"), clipboard);
            pen = Held("Pen", Pen(), right, new Vector3(-0.012f, -0.05f, 0.135f), Q(0, 0, 90));
        }

        /// <summary>The order sheet's model in a hand. Grip is the point of the model that lies at the given place.</summary>
        static Transform Goods(Upgrade u, float size, Glove hand, Vector3 at, Quaternion turn, Vector3 grip)
        {
            Transform t = Held(u.ToString(), Icons.Gear(u), hand, at - turn * grip * size, turn);
            t.localScale = Vector3.one * size;
            return t;
        }

        static readonly Key[] TrayKeys =
        {
            K(0, 0.2f, -0.58f, 0.38f, Tray, 0.3f, 0.2f), K(0.1f, 0.2f, -0.58f, 0.38f, Tray, 0.3f, 0.2f), K(0.4f, 0.09f, -0.27f, 0.47f, Tray, 0.3f, 0.2f), K(0.5f, 0.09f, -0.285f, 0.47f, Tray, 0.3f, 0.2f), K(1.65f, 0.09f, -0.28f, 0.47f, Tray, 0.3f, 0.2f), K(2, 0.2f, -0.6f, 0.38f, Tray, 0.3f, 0.2f)
        };

        // Snow Retention Policy: the tape sticks to everything, the glove included.
        static readonly Key[] PeelKeys =
        {
            K(0, 0.27f, -0.28f, 0.42f, Q(-10, -20, -20), 0.3f), K(0.42f, 0.04f, -0.13f, 0.48f, Q(20, -50, -10), 0.2f, 0.1f), K(0.52f, 0.03f, -0.155f, 0.48f, Q(24, -50, -10), 0.5f, 0.6f), K(0.62f, 0.07f, -0.13f, 0.47f, Q(10, -45, -10), 0.6f, 0.7f),
            K(0.76f, 0.2f, -0.06f, 0.47f, Q(-35, -15, 10), 0.05f, 0, -1, 1), K(1.38f, 0.2f, -0.08f, 0.47f, Q(-30, -15, 10), 0.05f, 0, -1, 1), K(1.5f, 0.12f, -0.1f, 0.42f, Q(-60, -20, 0), 0.4f, 0.3f), K(1.6f, 0.28f, -0.12f, 0.6f, Q(10, 15, 0), 0, 0, -1, 1.2f), K(2.1f, 0.28f, -0.27f, 0.43f, Q(-12, -10, -25), 0.4f)
        };

        void Peel(float t)
        {
            sticky.gameObject.SetActive(t > 0.08f && t < 2);
            tape.gameObject.SetActive(t > 0.56f && t < 1.62f);
            float shake = Kit.Part(t, 0.8f, 0.86f) * Kit.Part(t, 1.42f, 1.34f);
            tape.localRotation = Q(28 + Mathf.Sin(t * 30 - 1.2f) * 38 * shake, Mathf.Sin(t * 30 - 0.8f) * 25 * shake, 0);
            if (At(0.52f)) { Sound.Play("Step", 0.6f, 1.5f); left.Press(3); right.Press(4); }
            if (At(0.64f)) { Sound.Play("Paper", 0.8f, 1.5f); Crumbs(new Vector3(-0.02f, -0.14f, 0.5f)); }
            for (int i = 0; i < 3; i++) if (At(0.86f + i * 0.21f)) Sound.Play("Paper", 0.35f, 1.9f);
            if (At(1.58f)) { Sound.Play("Spring", 0.4f, 1.6f); Crumbs(new Vector3(0.28f, -0.1f, 0.6f)); }
            Nod = new Vector3(2.5f * Hump(t, 0.2f, 0.8f), 3 * Hump(t, 0.7f, 1.5f), 0.8f * Mathf.Sin(t * 30) * shake);
        }

        // Fire Safety Training: pull up, aim, blow, and push against the recoil.
        static readonly Key[] BottleKeys =
        {
            K(0, 0.24f, -0.45f, 0.34f, Cup, 0.8f, 0.6f), K(0.1f, 0.24f, -0.45f, 0.34f, Cup, 0.8f, 0.6f), K(0.42f, 0.15f, -0.1f, 0.5f, Q(-6, 0, 8) * Cup, 0.8f, 0.6f), K(0.52f, 0.15f, -0.125f, 0.5f, Cup, 0.8f, 0.6f), K(0.66f, 0.15f, -0.13f, 0.44f, Q(-10, 0, 0) * Cup, 1, 1),
            K(1.3f, 0.15f, -0.12f, 0.43f, Q(-14, 0, 4) * Cup, 1, 1), K(1.42f, 0.15f, -0.13f, 0.5f, Q(4, 0, 0) * Cup, 0.75f, 0.5f), K(1.65f, 0.15f, -0.12f, 0.5f, Cup, 0.75f, 0.5f), K(2, 0.25f, -0.55f, 0.36f, Cup, 0.7f)
        };
        static readonly Key[] NozzleKeys =
        {
            K(0, 0.28f, -0.27f, 0.43f, Q(-12, -10, -25), 0.4f), K(0.42f, 0.1f, -0.2f, 0.52f, Q(-6, -6, -80), 0.85f, 0.7f), K(0.6f, 0.09f, -0.18f, 0.58f, Q(-4, 2, -80), 0.9f, 0.8f), K(0.68f, 0.09f, -0.175f, 0.53f, Q(-10, 2, -80), 0.9f, 0.8f),
            K(1.3f, 0.1f, -0.175f, 0.53f, Q(-8, 2, -80), 0.9f, 0.8f), K(1.42f, 0.09f, -0.2f, 0.6f, Q(8, 2, -80), 0.8f, 0.6f), K(2, 0.28f, -0.27f, 0.43f, Q(-12, -10, -25), 0.4f)
        };
        float sprayed;

        static float Blowing(float t) { return Kit.Part(t, 0.64f, 0.7f) * Kit.Part(t, 1.34f, 1.26f); }

        void Extinguish(float t)
        {
            extinguisher.gameObject.SetActive(t > 0.08f && t < 1.99f);
            if (At(0.5f)) Sound.Play("Metal", 0.4f, 1.2f);
            if (At(0.64f)) { Sound.Play("Burst", 0.45f, 1.5f); right.Press(4); }
            if (Blowing(t) > 0.5f)
            {
                sprayed += time - before;
                for (; sprayed > 0.03f; sprayed -= 0.03f) Spray(left.At + left.Turn * new Vector3(0, -0.02f, 0.16f));
            }
            if (At(1.36f)) Sound.Play("Pop", 0.4f, 0.7f);
            if (At(1.6f)) Spray(left.At + left.Turn * new Vector3(0, -0.02f, 0.16f));
            Shiver = 0.55f * Blowing(t);
            Nod = new Vector3(-1.5f * Hump(t, 0.6f, 1.4f), -2 * Hump(t, 0.3f, 1.6f), 0);
        }

        // Power Steering Committee: the wheel has its own opinion, and it changes.
        Vector3 rimAt;
        Quaternion rimTurn = Quaternion.identity;

        void Vote(float t, float dt)
        {
            wheel.gameObject.SetActive(t > 0.02f && t < 2.08f);
            float vote = t < 0.42f ? 0 : t < 0.78f ? -52 : t < 1.14f ? 48 : t < 1.4f ? -30 : t < 1.6f ? 18 : 0;
            foreach (float at in new[] { 0.42f, 0.78f, 1.14f, 1.4f, 1.6f }) if (At(at)) Sound.Play("Servo", 0.5f, 0.9f + at * 0.35f);
            if (At(1.72f)) { Sound.Play("Bell", 0.4f, 0.6f); left.Press(4); right.Press(4); }
            float angle = turning.To(vote, 3.2f, 0.4f, dt), up = Kit.OutBack(Kit.Part(t, 0, 0.32f), 1.2f) * (1 - Kit.In(Kit.Part(t, 1.82f, 2.08f)));
            Vector3 axis = new Vector3(0, 0.45f, -0.89f);
            rimTurn = Quaternion.AngleAxis(-angle, axis) * Quaternion.LookRotation(-axis, Vector3.up);
            rimAt = new Vector3(angle * -0.0007f, Mathf.Lerp(-0.6f, -0.2f, up), 0.5f);
            // The model's rim lies around its own tilted axis, 0.4 above its foot.
            Quaternion lies = Quaternion.AngleAxis(-angle, axis) * Quaternion.FromToRotation(Q(-62, 0, 0) * Vector3.up, axis);
            wheel.localRotation = lies;
            wheel.localPosition = rimAt - lies * new Vector3(0, 0.4f, 0) * wheel.localScale.x;
            Shiver = 0.25f * Kit.Part(t, 0.4f, 0.5f) * Kit.Part(t, 1.7f, 1.6f);
            Nod = new Vector3(0, 0, angle * 0.05f);
        }

        // Shuttle Loyalty Card: one more star.
        static readonly Key[] CardKeys =
        {
            K(0, 0.2f, -0.55f, 0.36f, Open, 0.25f, 0.6f), K(0.1f, 0.2f, -0.55f, 0.36f, Open, 0.25f, 0.6f), K(0.36f, 0.09f, -0.23f, 0.45f, Q(-50, -20, 176), 0.25f, 0.6f), K(0.48f, 0.09f, -0.25f, 0.45f, Open, 0.25f, 0.6f),
            K(1.25f, 0.09f, -0.25f, 0.45f, Open, 0.25f, 0.6f), K(1.38f, 0.08f, -0.2f, 0.4f, Q(-55, -14, 176), 0.25f, 0.6f), K(1.7f, 0.22f, -0.55f, 0.36f, Open, 0.25f, 0.6f)
        };
        static readonly Key[] PunchKeys =
        {
            K(0, 0.27f, -0.28f, 0.42f, Q(-10, -20, -20), 0.8f, 0.8f, 0.2f), K(0.55f, 0.12f, -0.08f, 0.42f, Poke, 1, 0.9f, 0.1f), K(0.66f, 0.05f, -0.115f, 0.49f, Poke, 1, 0.9f, 0.2f), K(0.76f, 0.11f, -0.08f, 0.43f, Poke, 1, 0.9f, 0.1f),
            K(0.92f, 0.15f, -0.03f, 0.4f, Q(-14, -62, -20), 1, 0.9f, 0.05f), K(1.02f, 0.045f, -0.13f, 0.5f, Q(14, -62, -20), 1, 0.9f, 0.2f), K(1.14f, 0.13f, -0.1f, 0.44f, Poke, 1, 0.9f, 0.1f), K(1.7f, 0.27f, -0.28f, 0.42f, Q(-10, -20, -20), 0.5f)
        };

        void Punch(float t)
        {
            card.gameObject.SetActive(t > 0.08f && t < 1.68f);
            // Spins in the fingers as it comes up.
            card.localRotation = FromPalm * Q(0, 360 * Kit.Out(Kit.Part(t, 0.1f, 0.5f)), 0);
            if (At(0.14f)) Sound.Play("Paper", 0.5f, 1.4f);
            if (At(0.66f)) { Sound.Play("Click", 0.7f, 1); left.Press(3); }
            if (At(1.02f)) { Sound.Play("Switch", 0.9f, 1.1f); Sound.Play("Bell", 0.45f, 1.8f); left.Press(7); right.Press(3); }
            Nod = new Vector3(2.5f * Hump(t, 0.25f, 1.3f) + 1.2f * Hump(t, 0.98f, 1.2f), -1.5f * Hump(t, 0.2f, 1.4f), 0);
        }

        // Petty Cash: rattle the box until one jumps out.
        static readonly Key[] CoinTrayKeys =
        {
            K(0, 0.2f, -0.6f, 0.38f, Tray, 0.35f, 0.4f), K(0.1f, 0.2f, -0.6f, 0.38f, Tray, 0.35f, 0.4f), K(0.36f, 0.1f, -0.29f, 0.48f, Tray, 0.35f, 0.4f), K(0.5f, 0.1f, -0.25f, 0.48f, Q(-14, -20, 170), 0.35f, 0.4f), K(0.6f, 0.1f, -0.32f, 0.48f, Tray, 0.35f, 0.4f),
            K(0.71f, 0.1f, -0.25f, 0.48f, Q(-2, -20, 184), 0.35f, 0.4f), K(0.81f, 0.1f, -0.34f, 0.48f, Tray, 0.35f, 0.4f), K(0.9f, 0.1f, -0.24f, 0.48f, Q(-14, -20, 172), 0.35f, 0.4f), K(1.05f, 0.1f, -0.29f, 0.48f, Tray, 0.35f, 0.4f), K(1.5f, 0.1f, -0.29f, 0.48f, Tray, 0.35f, 0.4f), K(1.95f, 0.2f, -0.62f, 0.38f, Tray, 0.35f, 0.4f)
        };
        static readonly Key[] CatchKeys =
        {
            K(0, 0.28f, -0.27f, 0.43f, Q(-12, -10, -25), 0.4f), K(0.9f, 0.26f, -0.24f, 0.44f, Q(-16, -14, -30), 0.3f), K(1.12f, 0.2f, -0.12f, 0.48f, Q(-10, -20, -120), 0.05f, 0, -1, 1), K(1.24f, 0.19f, -0.07f, 0.49f, Q(-10, -24, -100), 0.1f, 0.1f, -1, 1), K(1.3f, 0.19f, -0.11f, 0.48f, Q(-14, -24, -90), 1, 1),
            K(1.45f, 0.18f, -0.09f, 0.44f, Q(-30, -28, -70), 1, 1), K(1.6f, 0.18f, -0.12f, 0.44f, Q(-30, -28, -70), 1, 1), K(2, 0.28f, -0.28f, 0.42f, Q(-12, -10, -25), 0.8f)
        };

        void Pay(float t)
        {
            cashBox.gameObject.SetActive(t > 0.08f && t < 1.93f);
            if (At(0.6f) || At(0.81f)) { Sound.Play("Rattle", 0.6f, 1.5f); Sound.Play("Metal", 0.25f, 1.9f); left.Press(5); }
            if (At(0.9f)) { Sound.Play("Bell", 0.3f, 2.6f); Sound.Play("Pop", 0.3f, 1.6f); }
            if (At(1.28f)) { Sound.Play("Pop", 0.5f, 0.8f); right.Press(5); }
            float fly = Kit.Part(t, 0.9f, 1.27f);
            coin.gameObject.SetActive(fly > 0 && fly < 1);
            Vector3 from = new Vector3(-0.1f, -0.17f, 0.52f), to = right.At + right.Turn * new Vector3(0, -0.045f, 0.08f);
            coin.localPosition = Vector3.Lerp(from, to, fly) + Vector3.up * 0.75f * fly * (1 - fly);
            coin.localRotation = Q(fly * 1300, 30, 20);
            Nod = new Vector3(2 * Hump(t, 0.25f, 0.9f) - 3.5f * Hump(t, 0.88f, 1.3f), 1.5f * Hump(t, 0.95f, 1.6f), 0);
        }

        // Just-in-Time Objects: on time, and loud about it.
        static readonly Key[] SlapKeys =
        {
            K(0, 0.27f, -0.27f, 0.42f, Q(-10, -20, -20), 0.35f), K(0.85f, 0.28f, -0.22f, 0.42f, Q(-14, -24, -20), 0.3f), K(1.12f, 0.13f, 0.03f, 0.42f, Q(-34, -45, 0), 0.05f, 0, -1, 0.8f), K(1.22f, 0.01f, -0.075f, 0.42f, Q(14, -50, 0), 0.15f, 0.1f, -1, 0.6f),
            K(1.45f, 0.01f, -0.07f, 0.42f, Q(14, -50, 0), 0.25f, 0.2f), K(1.62f, 0.16f, -0.1f, 0.42f, Q(-10, -40, -20), 0.3f), K(2, 0.28f, -0.27f, 0.43f, Q(-12, -10, -25), 0.4f)
        };

        static float Ringing(float t) { return Kit.Part(t, 0.5f, 0.54f) * (t < 1.22f ? 1 : 0); }

        void Ring(float t)
        {
            clock.gameObject.SetActive(t > 0.08f && t < 1.98f);
            float on = Ringing(t);
            for (int i = 0; i < 6; i++) if (At(0.52f + i * 0.115f)) Sound.Play("Bell", 0.28f, 2.1f + i % 2 * 0.25f);
            if (At(1.22f)) { Sound.Play("Metal", 0.6f, 0.9f); Sound.Play("Thud", 0.5f, 1.4f); left.Press(8); right.Press(7); }
            // Hops in the hand while it rings.
            clock.localRotation = OnPalm * Q(0, 0, Mathf.Sin(t * 70) * 7 * on);
            clock.localPosition = new Vector3(0, -0.03f - 0.012f * Mathf.Abs(Mathf.Sin(t * 35)) * on, 0.085f);
            Shiver = 0.5f * on;
            Nod = new Vector3(-2 * Hump(t, 0.45f, 0.8f) + 2.2f * Hump(t, 1.18f, 1.5f), 0, 0);
        }

        // Zoning Exemption: approved before anybody reads it.
        static readonly Key[] FormKeys =
        {
            K(0, 0.2f, -0.55f, 0.36f, Open, 0.12f, 0.6f), K(0.1f, 0.2f, -0.55f, 0.36f, Open, 0.12f, 0.6f), K(0.38f, 0.08f, -0.26f, 0.46f, Open, 0.12f, 0.6f), K(1.4f, 0.08f, -0.26f, 0.46f, Open, 0.12f, 0.6f), K(1.52f, 0.08f, -0.2f, 0.42f, Q(-52, -14, 176), 0.12f, 0.6f), K(1.72f, 0.08f, -0.205f, 0.42f, Q(-50, -14, 176), 0.12f, 0.6f), K(2.05f, 0.2f, -0.6f, 0.36f, Open, 0.12f, 0.6f)
        };
        static readonly Key[] StampKeys =
        {
            K(0, 0.26f, -0.5f, 0.36f, Cup, 0.85f, 0.7f), K(0.1f, 0.26f, -0.5f, 0.36f, Cup, 0.85f, 0.7f), K(0.42f, 0.15f, -0.06f, 0.42f, Q(20, 0, 10) * Cup, 0.85f, 0.7f), K(0.72f, 0.13f, 0.02f, 0.38f, Q(-25, 0, 0) * Cup, 1, 1), K(0.82f, 0f, -0.115f, 0.44f, Q(-38, 0, 0) * Cup, 1, 1),
            K(0.98f, 0f, -0.117f, 0.44f, Q(-38, 0, 14) * Cup, 1, 1), K(1.16f, 0.17f, -0.05f, 0.42f, Q(-10, 0, 0) * Cup, 0.85f, 0.7f), K(1.45f, 0.24f, -0.24f, 0.42f, Cup, 0.85f, 0.7f), K(2.05f, 0.26f, -0.55f, 0.36f, Cup, 0.7f)
        };

        void Approve(float t)
        {
            form.gameObject.SetActive(t > 0.08f && t < 2.04f);
            stamp.gameObject.SetActive(t > 0.08f && t < 2.04f);
            mark.gameObject.SetActive(t > 0.84f);
            if (At(0.16f)) Sound.Play("Paper", 0.5f, 1.1f);
            if (At(0.82f)) { Sound.Play("Slam", 0.55f, 1.4f); Sound.Play("Wood", 0.7f, 0.8f); left.Press(10); right.Press(5); }
            if (At(1.55f)) Breath(0.8f);
            Nod = new Vector3(-2 * Hump(t, 0.5f, 0.8f) + 4 * Hump(t, 0.78f, 1.1f) + 1.5f * Hump(t, 1.4f, 1.8f), 0, 0);
        }

        // Gnome Management: rest and pay are the last two lines on the list. Not any more.
        static readonly Quaternion Write = Q(16, -52, -12);
        static readonly Key[] PenKeys =
        {
            K(0, 0.27f, -0.3f, 0.42f, Q(-10, -20, -20), 0.6f, 0.5f), K(0.45f, 0.12f, -0.09f, 0.42f, Write, 0.62f, 0.6f, 0.5f), K(0.62f, 0.07f, -0.12f, 0.45f, Write, 0.62f, 0.6f, 0.5f), K(0.8f, 0.07f, -0.115f, 0.45f, Write, 0.62f, 0.6f, 0.5f),
            K(0.88f, 0.03f, -0.13f, 0.47f, Write, 0.62f, 0.6f, 0.5f), K(1.02f, 0.12f, -0.12f, 0.44f, Write, 0.62f, 0.6f, 0.5f), K(1.2f, 0.17f, -0.03f, 0.42f, Q(-30, -30, -20), 0.62f, 0.6f, 0.5f), K(1.34f, 0.17f, -0.06f, 0.56f, Q(0, -14, -20), 0.62f, 0.6f, 0.5f),
            K(1.44f, 0.17f, -0.03f, 0.53f, Q(-14, -14, -20), 0.62f, 0.6f, 0.5f), K(1.54f, 0.17f, -0.06f, 0.56f, Q(2, -14, -20), 0.62f, 0.6f, 0.5f), K(2.05f, 0.27f, -0.3f, 0.42f, Q(-10, -20, -20), 0.6f)
        };

        void Manage(float t)
        {
            clipboard.gameObject.SetActive(t > 0.08f && t < 2.04f);
            pen.gameObject.SetActive(t > 0.08f && t < 2);
            float drawn = Kit.Smooth(Kit.Part(t, 0.88f, 1.02f));
            strikes.gameObject.SetActive(drawn > 0);
            strikes.localScale = new Vector3(Mathf.Max(0.01f, drawn), 1, 1);
            strikes.localPosition = new Vector3(0.04f - 0.21f * (1 - drawn), 0.33f, -0.075f);
            if (At(0.16f)) Sound.Play("Wood", 0.4f, 1.3f);
            if (At(0.62f) || At(0.72f)) { Sound.Play("Click", 0.5f, 1.3f); left.Press(2); }
            if (At(0.88f)) { Sound.Play("Paper", 0.8f, 1.8f); left.Press(3); }
            if (At(1.34f) || At(1.54f)) Sound.Play("Click", 0.6f, 0.9f);
            Nod = new Vector3(3 * Hump(t, 0.3f, 1.15f) + 1.2f * (Hump(t, 1.3f, 1.44f) + Hump(t, 1.5f, 1.64f)), 0, 0);
        }

        // ---- Celebrations and fidgets ----

        static readonly Key[] BrushKeys =
        {
            K(0, 0.18f, -0.3f, 0.44f, Q(0, -5, -40), 0.2f), K(0.2f, 0.04f, -0.2f, 0.45f, Q(-30, -8, -88), 0.1f, 0.1f, -1, 0.5f), K(0.85f, 0.04f, -0.2f, 0.45f, Q(-30, -8, -88), 0.1f, 0.1f, -1, 0.5f), K(1.15f, 0.27f, -0.27f, 0.43f, Q(-12, -10, -30), 0.35f)
        };

        static readonly Key[] ThumbKeys = { K(0f, 0.27f, -0.3f, 0.44f, Q(0, -25, -70), 0.9f, 0.6f), K(0.12f, 0.27f, -0.34f, 0.42f, Q(8, -25, -70), 1, 1), K(0.3f, 0.19f, -0.135f, 0.51f, Q(-8, -38, -92), 1, -0.7f), K(0.5f, 0.19f, -0.15f, 0.51f, Q(-4, -38, -88), 1, -0.7f), K(0.68f, 0.19f, -0.135f, 0.52f, Q(-10, -38, -94), 1, -0.7f), K(1.1f, 0.2f, -0.16f, 0.5f, Q(-6, -36, -88), 1, -0.6f) };
        static readonly Key[] PumpKeys = { K(0f, 0.26f, -0.3f, 0.45f, Q(-10, -15, -50), 0.9f, 0.9f), K(0.24f, 0.19f, -0.06f, 0.51f, Q(-65, -10, -40), 1, 1), K(0.42f, 0.2f, -0.23f, 0.45f, Q(-50, -10, -50), 1, 1), K(0.62f, 0.19f, -0.1f, 0.49f, Q(-62, -10, -40), 1, 1), K(0.78f, 0.2f, -0.23f, 0.45f, Q(-50, -10, -50), 1, 1), K(1.2f, 0.27f, -0.27f, 0.47f, Q(-20, -12, -35), 0.6f) };
        static readonly Key[] ClapKeys =
        {
            K(0f, 0.2f, -0.28f, 0.47f, Q(-20, 0, -70), 0.1f), K(0.18f, 0.15f, -0.19f, 0.49f, Q(-42, 10, -88), 0.02f, 0, -1, 0.8f), K(0.28f, 0.032f, -0.2f, 0.49f, Q(-42, -4, -90), 0.1f, 0), K(0.4f, 0.12f, -0.19f, 0.49f, Q(-42, 8, -88), 0.02f, 0, -1, 0.8f),
            K(0.5f, 0.032f, -0.2f, 0.49f, Q(-42, -4, -90), 0.1f, 0), K(0.62f, 0.12f, -0.19f, 0.49f, Q(-42, 8, -88), 0.02f, 0, -1, 0.8f), K(0.72f, 0.032f, -0.2f, 0.49f, Q(-42, -4, -90), 0.1f, 0), K(1.1f, 0.2f, -0.27f, 0.48f, Q(-20, 0, -60), 0.2f)
        };
        static readonly Key[] RubKeys = { K(0, 0.2f, -0.27f, 0.42f, Q(-15, -5, -60), 0.25f), K(0.25f, 0.034f, -0.225f, 0.42f, Q(-28, -4, -88), 0.12f, 0.1f), K(1.7f, 0.034f, -0.225f, 0.42f, Q(-28, -4, -88), 0.12f, 0.1f), K(2, 0.25f, -0.27f, 0.42f, Q(-12, -8, -40), 0.3f) };
        static readonly Key[] WarmKeys = { K(0, 0.2f, -0.27f, 0.42f, Q(-15, -5, -60), 0.25f), K(0.35f, 0.055f, -0.185f, 0.33f, Q(-52, -18, -80), 0.38f, 0.1f), K(1.15f, 0.055f, -0.18f, 0.33f, Q(-52, -18, -80), 0.38f, 0.1f), K(1.35f, 0.034f, -0.22f, 0.4f, Q(-30, -4, -88), 0.12f, 0.1f), K(2, 0.034f, -0.225f, 0.42f, Q(-28, -4, -88), 0.12f, 0.1f), K(2.3f, 0.25f, -0.27f, 0.42f, Q(-12, -8, -40), 0.3f) };
        static readonly Key[] WiggleKeys = { K(0, 0.28f, -0.27f, 0.43f, Q(-12, -10, -25), 0.4f), K(0.3f, 0.25f, -0.22f, 0.44f, Q(-30, -12, -10), 0.3f, 0, 0.3f, 1), K(1.15f, 0.25f, -0.22f, 0.44f, Q(-30, -12, -10), 0.3f, 0, 0.3f, 1), K(1.3f, 0.26f, -0.24f, 0.43f, Q(-20, -12, -20), 1, 0.9f), K(1.5f, 0.28f, -0.27f, 0.43f, Q(-12, -10, -25), 0.5f) };

        // ---- Models ----

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector2 P(float r, float y) { return new Vector2(r, y); }

        static Mesh Thermos()
        {
            var m = new MeshBuilder();
            Paint body = Paint.Enamel(Teal);
            m.Lathe(V(0, -0.1f, 0), new[] { P(0, 0), P(0.034f, 0), P(0.0375f, 0.004f), P(0.0375f, 0.13f), P(0.036f, 0.142f), P(0.027f, 0.156f), P(0.027f, 0.172f), P(0, 0.172f) }, body, 26);
            foreach (float y in new[] { -0.094f, 0.024f }) m.Cylinder(V(0, y, 0), 0.0392f, 0.0392f, 0.011f, Paint.Steel(), 26, null, 0.003f);
            m.Cylinder(V(0, -0.055f, 0), 0.0385f, 0.0385f, 0.05f, Paint.Plaid(Red).Scaled(3), 26, null, 0.001f);
            m.Lathe(V(0, 0.066f, 0), new[] { P(0.028f, 0), P(0.031f, 0.002f), P(0.031f, 0.02f), P(0.025f, 0.023f), P(0.022f, 0.012f), P(0, 0.011f) }, Paint.Steel(), 24);
            m.Tube(new[] { V(0, 0.018f, -0.037f), V(0, 0.012f, -0.062f), V(0, -0.03f, -0.066f), V(0, -0.066f, -0.058f), V(0, -0.072f, -0.037f) }, 0.006f, 0.006f, Paint.Plain(Dark), 8, 4);
            return m.Build("Thermos");
        }

        static Mesh Espresso()
        {
            var m = new MeshBuilder();
            Paint china = Paint.Plain(0xF1EADB, 0.8f);
            m.Lathe(V(0, -0.026f, 0), new[] { P(0, 0), P(0.016f, 0), P(0.018f, 0.003f), P(0.027f, 0.02f), P(0.03f, 0.05f), P(0.0285f, 0.0515f), P(0.0268f, 0.05f), P(0.024f, 0.042f), P(0, 0.042f) }, china, 24);
            m.Cylinder(V(0, 0.0145f, 0), 0.0245f, 0.0245f, 0.0025f, Paint.Plain(0x3A1E10, 0.85f), 20);
            m.Lathe(V(0, 0.002f, 0), new[] { P(0.0275f, 0), P(0.0288f, 0.001f), P(0.0294f, 0.008f), P(0.0285f, 0.009f) }, Paint.Enamel(Red), 24);
            m.Tube(new[] { V(0, 0.014f, -0.027f), V(0, 0.014f, -0.042f), V(0, 0, -0.045f), V(0, -0.012f, -0.026f) }, 0.0038f, 0.0038f, china, 7, 4);
            return m.Build("Espresso cup");
        }

        static Mesh Whistle()
        {
            var m = new MeshBuilder();
            Paint brass = Paint.Enamel(Gold);
            m.Cylinder(V(-0.012f, 0, 0), 0.0175f, 0.0175f, 0.024f, brass, 22, Q(0, 0, -90), 0.004f);
            m.Box(V(0, 0.0115f, -0.026f), V(0.022f, 0.012f, 0.042f), brass, 0.003f);
            m.Box(V(0, 0.017f, -0.015f), V(0.014f, 0.006f, 0.009f), Paint.Plain(Dark), 0.002f);
            m.Ball(V(0, 0.018f, 0.005f), 0.006f, Paint.Plain(Red, 0.6f), 2);
            m.Tube(new[] { V(0, -0.014f, 0.012f), V(0.004f, -0.05f, 0.02f), V(-0.004f, -0.1f, 0.01f), V(0, -0.15f, 0.02f) }, 0.003f, 0.003f, Paint.Wool(Red).Scaled(4), 7, 4);
            return m.Build("Whistle");
        }

        static Mesh Calculator()
        {
            var m = new MeshBuilder();
            m.Box(Vector3.zero, V(0.092f, 0.022f, 0.15f), Paint.Plain(Cream, 0.5f), 0.007f);
            m.Box(V(0, 0.008f, 0.066f), V(0.078f, 0.022f, 0.022f), Paint.Plain(Dark, 0.5f), 0.005f);
            m.Box(V(0, 0.0105f, 0.038f), V(0.074f, 0.006f, 0.024f), Paint.Plain(Dark, 0.8f), 0.002f);
            // The display shows a rising line, whatever the numbers are.
            for (int i = 0; i < 6; i++) m.Box(V(-0.028f + i * 0.0112f, 0.0137f, 0.03f + i * 0.0014f), V(0.007f, 0.0012f, 0.003f + i * 0.0028f), Paint.Light(0x7BE0A0, 1.4f), 0);
            for (int x = 0; x < 4; x++)
                for (int z = 0; z < 4; z++)
                    if (!(x >= 2 && z == 0)) m.Box(V(-0.031f + x * 0.0205f, 0.0135f, -0.054f + z * 0.0205f), V(0.015f, 0.011f, 0.014f), Paint.Plain(x == 3 ? Teal : 0x4A4D58, 0.5f), 0.0035f);
            return m.Build("Calculator");
        }

        /// <summary>A strip of tape that hangs from the palm and curls up at the end.</summary>
        static Mesh Tape()
        {
            var m = new MeshBuilder();
            Paint paint = Paint.Plain(0xD9B45B, 0.8f);
            Vector3 last = Vector3.zero;
            for (int i = 1; i <= 12; i++)
            {
                float a = i * 0.24f;
                Vector3 next = last + V(0, -Mathf.Sin(a), Mathf.Cos(a)) * 0.016f, w = Vector3.right * 0.021f, up = Vector3.Cross(next - last, Vector3.right).normalized * 0.0006f;
                m.Quad(last - w + up, next - w + up, next + w + up, last + w + up, paint);
                m.Quad(last + w - up, next + w - up, next - w - up, last - w - up, paint);
                last = next;
            }
            m.Ball(last, V(0.02f, 0.012f, 0.012f), Paint.Snow().Scaled(3), 3, 0.1f);
            return m.Build("Sticky tape");
        }

        static Mesh Form()
        {
            var m = new MeshBuilder();
            m.Box(Vector3.zero, V(0.15f, 0.003f, 0.2f), Paint.Plain(0xF4F0E4, 0.15f), 0.001f);
            m.Box(V(0, 0.002f, 0.078f), V(0.1f, 0.001f, 0.012f), Paint.Plain(Teal), 0);
            for (int i = 0; i < 7; i++) m.Box(V(-0.008f * (i % 3), 0.002f, 0.052f - i * 0.018f), V(0.115f - 0.016f * (i % 3), 0.001f, 0.004f), Paint.Plain(0x6A6F7C, 0.1f), 0);
            return m.Build("Form");
        }

        /// <summary>A red frame with a tick in it.</summary>
        static Mesh Mark()
        {
            var m = new MeshBuilder();
            Paint ink = Paint.Plain(Red, 0.3f);
            foreach (int s in new[] { -1, 1 }) m.Box(V(0, 0, s * 0.021f), V(0.088f, 0.002f, 0.005f), ink, 0).Box(V(s * 0.0415f, 0, 0), V(0.005f, 0.002f, 0.044f), ink, 0);
            m.Tube(new[] { V(-0.018f, 0, 0), V(-0.006f, 0, -0.012f), V(0.02f, 0, 0.013f) }, 0.003f, 0.003f, ink, 6, 1);
            return m.Build("Approval");
        }

        /// <summary>Held around the handle; the rubber is 0.1 below the fist.</summary>
        static Mesh StampModel()
        {
            var m = new MeshBuilder();
            m.Box(V(0, -0.085f, 0), V(0.1f, 0.026f, 0.055f), Paint.Wood(0x6A4630), 0.006f).Box(V(0, -0.1f, 0), V(0.094f, 0.008f, 0.05f), Paint.Plain(Red, 0.2f), 0.002f);
            m.Lathe(V(0, -0.074f, 0), new[] { P(0.02f, 0), P(0.013f, 0.016f), P(0.012f, 0.06f), P(0.02f, 0.1f), P(0.026f, 0.122f), P(0.018f, 0.142f), P(0, 0.147f) }, Paint.Plain(Dark, 0.7f), 26);
            return m.Build("Stamp");
        }

        /// <summary>Tip down.</summary>
        static Mesh Pen()
        {
            var m = new MeshBuilder();
            m.Lathe(V(0, -0.075f, 0), new[] { P(0, 0), P(0.0022f, 0.002f), P(0.0065f, 0.02f), P(0.0075f, 0.04f), P(0.0075f, 0.12f), P(0.006f, 0.125f), P(0, 0.125f) }, Paint.Enamel(Red), 16);
            m.Cylinder(V(0, 0.05f, 0), 0.0035f, 0.0035f, 0.01f, Paint.Steel(), 10).Box(V(0.009f, 0.025f, 0), V(0.002f, 0.04f, 0.005f), Paint.Steel(), 0.0008f);
            return m.Build("Pen");
        }

        /// <summary>Paper that curls over as it leaves the printer. It is stretched along Z.</summary>
        static Mesh Strip()
        {
            var m = new MeshBuilder();
            Paint paper = Paint.Plain(0xF4F0E4, 0.1f), ink = Paint.Plain(Dark, 0.1f);
            Vector3 last = Vector3.zero;
            for (int i = 1; i <= 14; i++)
            {
                float t = i / 14f;
                Vector3 next = V(0, 0.075f * Mathf.Sin(t * 2.1f), 0.16f * t);
                Vector3 w = Vector3.right * 0.029f, up = Vector3.Cross(next - last, Vector3.right).normalized * 0.0004f;
                m.Quad(last - w + up, next - w + up, next + w + up, last + w + up, paper);
                m.Quad(last + w - up, next + w - up, next - w - up, last - w - up, paper);
                if (i % 2 == 0)
                {
                    Vector3 a = Vector3.Lerp(last, next, 0.3f) + up * 2, b = Vector3.Lerp(last, next, 0.65f) + up * 2;
                    float x = -0.022f, x2 = 0.004f + 0.016f * Mathf.Abs(Mathf.Sin(i * 1.7f));
                    m.Quad(a + V(x, 0, 0), b + V(x, 0, 0), b + V(x2, 0, 0), a + V(x2, 0, 0), ink);
                }
                last = next;
            }
            return m.Build("Paper strip");
        }
    }

    /// <summary>The Talent Grabber: a striped telescopic arm with three jaws. It shoots out from a small launcher.</summary>
    public class Claw
    {
        const int Tubes = 4;

        readonly Transform root, head;
        readonly Transform[] tubes = new Transform[Tubes], jaws = new Transform[3];
        Vector3 target;
        float time = 9;
        bool landed;

        const float Out = 0.13f, Hold = 0.07f, Back = 0.2f;

        public bool Busy { get { return time < Out + Hold + Back; } }
        public Vector3 Target { get { return target; } }

        public Claw(Transform parent)
        {
            Paint red = Paint.Enamel(0xB3262E), cream = Paint.Enamel(0xE7D9B8), steel = Paint.Steel(), dark = Paint.Plain(0x23252C, 0.5f);
            Quaternion alongZ = Quaternion.Euler(90, 0, 0);
            var m = new MeshBuilder();
            m.Box(new Vector3(0, 0, -0.045f), new Vector3(0.05f, 0.036f, 0.1f), Paint.Enamel(0x1E6B66), 0.01f);
            m.Cylinder(new Vector3(0, 0, -0.01f), 0.022f, 0.02f, 0.022f, Paint.Enamel(0xD9A441), 18, alongZ);
            root = Kit.Make("Talent grabber", m.Build("Grabber launcher"), parent);
            for (int i = 0; i < Tubes; i++)
            {
                m = new MeshBuilder();
                float r = 0.0155f - i * 0.0026f;
                for (int k = 0; k < 6; k++) m.Cylinder(new Vector3(0, 0, k / 6f), r, r, 1 / 6f, k % 2 == 0 ? red : cream, 14, alongZ, 0);
                m.Cylinder(new Vector3(0, 0, 0.93f), r * 1.2f, r * 1.2f, 0.07f, steel, 14, alongZ, 0.001f);
                tubes[i] = Kit.Make("Tube", m.Build("Grabber tube"), root);
            }
            head = Kit.Make("Wrist", new MeshBuilder().Ball(Vector3.zero, new Vector3(0.019f, 0.019f, 0.016f), Paint.Enamel(0xD9A441), 2).Build("Grabber wrist"), root);
            m = new MeshBuilder();
            m.Tube(new[] { Vector3.zero, new Vector3(0, 0.026f, 0.018f), new Vector3(0, 0.03f, 0.045f), new Vector3(0, 0.008f, 0.07f) }, 0.0075f, 0.005f, steel, 9, 4);
            m.Ball(new Vector3(0, 0.008f, 0.07f), new Vector3(0.0085f, 0.006f, 0.0085f), dark, 2);
            Mesh jaw = m.Build("Grabber jaw");
            for (int i = 0; i < 3; i++) jaws[i] = Kit.Make("Jaw", jaw, head);
            root.gameObject.SetActive(false);
        }

        public void Reset() { time = 9; root.gameObject.SetActive(false); }

        public void Fire(Vector3 at) { target = at; time = 0; landed = false; }

        /// <summary>Moves a shot on. Returns the length to show, as a share of the way to the target.</summary>
        public float Tick(float dt, out float open)
        {
            time += dt;
            if (!landed && time >= Out) { landed = true; Sound.Play("Metal", 0.35f, 1.6f, 0.12f); }
            open = time < Out ? 1 : 1 - Kit.Out(Kit.Part(time, Out, Out + 0.05f));
            return Kit.Out(Kit.Part(time, 0, Out)) - Kit.Smooth(Kit.Part(time, Out + Hold, Out + Hold + Back));
        }

        /// <summary>Shows the arm from a point in the parent's space along the turn's Z axis.</summary>
        public void Show(Vector3 from, Quaternion turn, float length, float open, float roll, float size)
        {
            root.gameObject.SetActive(true);
            root.localPosition = from;
            root.localRotation = turn;
            root.localScale = Vector3.one * size;
            float each = Mathf.Max(0.004f, length / size / Tubes);
            for (int i = 0; i < Tubes; i++)
            {
                tubes[i].localPosition = new Vector3(0, 0, i * each);
                tubes[i].localScale = new Vector3(1, 1, each);
            }
            head.localPosition = new Vector3(0, 0, Tubes * each);
            head.localRotation = Quaternion.Euler(0, 0, roll);
            for (int i = 0; i < 3; i++) jaws[i].localRotation = Quaternion.Euler(0, 0, i * 120) * Quaternion.Euler(-48 * open, 0, 0);
        }

        public void Hide() { root.gameObject.SetActive(false); }
    }
}
