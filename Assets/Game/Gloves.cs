using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>Where a hand is and how its fingers are bent. Written for the right hand; Mirror gives the left one.
    /// Fingers point along Z, the back of the hand along Y, the thumb of the right hand sits at -X.</summary>
    public struct HandPose
    {
        public Vector3 At;
        public Quaternion Turn;
        /// <summary>0 straight, 1 a fist. The index finger can differ. A thumb below 0 sticks out.</summary>
        public float Fingers, Index, Thumb, Spread;

        public HandPose(Vector3 at, Quaternion turn, float fingers, float thumb = 0.3f, float index = -1, float spread = 0.2f)
        {
            At = at;
            Turn = turn;
            Fingers = fingers;
            Index = index < 0 ? fingers : index;
            Thumb = thumb;
            Spread = spread;
        }

        public HandPose Mirror()
        {
            HandPose p = this;
            p.At.x = -At.x;
            p.Turn = new Quaternion(Turn.x, -Turn.y, -Turn.z, Turn.w);
            return p;
        }

        /// <summary>The same pose seen from the space that contains its space.</summary>
        public HandPose Within(Vector3 at, Quaternion turn)
        {
            HandPose p = this;
            p.At = at + turn * At;
            p.Turn = turn * Turn;
            return p;
        }

        public HandPose Moved(Vector3 by)
        {
            HandPose p = this;
            p.At += by;
            return p;
        }

        public static HandPose Lerp(HandPose a, HandPose b, float t)
        {
            return new HandPose
            {
                At = Vector3.LerpUnclamped(a.At, b.At, t),
                Turn = Quaternion.SlerpUnclamped(a.Turn, b.Turn, t),
                Fingers = Mathf.Lerp(a.Fingers, b.Fingers, t),
                Index = Mathf.Lerp(a.Index, b.Index, t),
                Thumb = Mathf.Lerp(a.Thumb, b.Thumb, t),
                Spread = Mathf.Lerp(a.Spread, b.Spread, t)
            };
        }
    }

    /// <summary>One work glove with jointed fingers. It chases a pose with springs, or sticks to it exactly while it holds something.</summary>
    public class Glove
    {
        /// <summary>The wrist. Things held in the hand are parented to it.</summary>
        public readonly Transform Root;

        readonly int side;
        readonly Transform skin;
        readonly Transform[] knuckles = new Transform[5], tips = new Transform[5];
        /// <summary>What the compression gloves add to each finger: four lower parts, then four tips.</summary>
        readonly MeshFilter[] rings = new MeshFilter[8];
        /// <summary>Where the fingers start, from the index to the little one.</summary>
        public static readonly float[] Along = { -0.037f, -0.0125f, 0.0125f, 0.036f };
        static readonly float[] Long = { 0.95f, 1.07f, 1, 0.84f };

        int mittens = -1, tier = -1;
        /// <summary>The technical part on the back of the hand.</summary>
        public Gadget Tech { get; private set; }

        Spring3 at;
        Quaternion turn = Quaternion.identity, shownTurn = Quaternion.identity;
        Vector3 spin, shownAt, shownVelocity;
        Spring index, fingers, thumb, spread, squash;
        float grip;
        bool held;

        public Vector3 At { get { return shownAt; } }
        public Quaternion Turn { get { return shownTurn; } }

        /// <summary>Side is 1 for the right hand and -1 for the left.</summary>
        public Glove(Transform parent, int side)
        {
            this.side = side;
            Root = Kit.Group(side > 0 ? "Right glove" : "Left glove", parent);
            skin = Kit.Make("Palm", null, Root);
            for (int i = 0; i < 5; i++)
            {
                bool isThumb = i == 4;
                float size = isThumb ? 1.12f : Long[i];
                knuckles[i] = Kit.Make("Finger", null, skin, isThumb ? new Vector3(-0.04f, -0.008f, 0.03f) : new Vector3(Along[i], 0, 0.094f - Mathf.Abs(i - 1.2f) * 0.004f));
                knuckles[i].localScale = new Vector3(isThumb ? 1.12f : 1, isThumb ? 1.12f : 1, size);
                tips[i] = Kit.Make("Finger tip", null, knuckles[i], new Vector3(0, 0, 0.042f));
                if (isThumb) break;
                rings[i] = Kit.Make("Ring", null, knuckles[i]).GetComponent<MeshFilter>();
                rings[i + 4] = Kit.Make("Ring", null, tips[i]).GetComponent<MeshFilter>();
            }
            Dress(0, 0);
        }

        /// <summary>Puts on a pair from the wardrobe, and over it the compression gloves of a tier.</summary>
        public void Dress(int choice, int level)
        {
            Mitten m = Mittens.Get(choice);
            if (choice != mittens)
            {
                skin.GetComponent<MeshFilter>().sharedMesh = m.Palm;
                for (int i = 0; i < 5; i++)
                {
                    knuckles[i].GetComponent<MeshFilter>().sharedMesh = i == 4 ? m.Thumb : m.Claw && i != 1 ? null : m.Finger;
                    tips[i].GetComponent<MeshFilter>().sharedMesh = i == 4 ? m.ThumbTip : m.Claw && i != 1 ? null : m.Tip;
                }
            }
            if (level != tier)
            {
                if (Tech != null) { Tech.Root.gameObject.SetActive(false); Object.Destroy(Tech.Root.gameObject); }
                Tech = GearModels.Straps(level, skin);
            }
            mittens = choice;
            tier = level;
            Tech.Root.localScale = new Vector3(m.Girth, m.Girth, 1);
            for (int i = 0; i < 8; i++)
            {
                rings[i].sharedMesh = m.Claw ? null : GearModels.FingerPart(level, i >= 4);
                rings[i].transform.localScale = new Vector3(m.Thick, m.Thick, 1);
            }
        }

        /// <summary>A hand on the upper half of a steering wheel, relative to a wheel that turns around Z and faces the driver.</summary>
        public static HandPose OnWheel(int side, float radius)
        {
            float a = (side > 0 ? 38 : 142) * Mathf.Deg2Rad;
            Vector3 outwards = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            Quaternion grip = Quaternion.LookRotation(outwards * 0.62f + new Vector3(0, 0.35f, 0.6f), Vector3.back * 0.8f + outwards * 0.5f);
            return new HandPose(outwards * radius - grip * new Vector3(0, -0.034f, 0.088f), grip, 0.86f, 0.75f);
        }

        /// <summary>Appears at a pose without moving there.</summary>
        public void Snap(HandPose p)
        {
            at = new Spring3 { Value = p.At };
            turn = shownTurn = p.Turn;
            shownAt = p.At;
            spin = shownVelocity = Vector3.zero;
            index = new Spring { Value = p.Index };
            fingers = new Spring { Value = p.Fingers };
            thumb = new Spring { Value = p.Thumb };
            spread = new Spring { Value = p.Spread };
            squash = new Spring();
            grip = 0;
            held = false;
            Show();
        }

        /// <summary>A sudden push, as when the palm lands on something.</summary>
        public void Press(float strength) { squash.Velocity = Mathf.Min(14, squash.Velocity + strength); }

        /// <summary>Holding makes the hand follow the pose exactly, so that it does not slide on what it holds when the view turns.</summary>
        public void Follow(HandPose p, bool holding, float hertz, float damping, float dt)
        {
            if (dt <= 0) { if (holding) { shownAt = p.At; shownTurn = p.Turn; } Show(); return; }
            if (held && !holding)
            {
                at.Value = shownAt;
                at.Velocity = Vector3.ClampMagnitude(shownVelocity, 1.5f);
                turn = shownTurn;
                spin = Vector3.zero;
                grip = 0;
            }
            held = holding;
            grip = holding ? Mathf.MoveTowards(grip, 1, dt * 10) : 0;
            at.To(p.At, hertz, damping, dt);

            // The same spring as Kit.Spring3, on the turn that is still missing.
            Quaternion left = p.Turn * Quaternion.Inverse(turn);
            float angle;
            Vector3 axis;
            left.ToAngleAxis(out angle, out axis);
            if (angle > 180) angle -= 360;
            Vector3 error = Mathf.Abs(angle) < 0.01f ? Vector3.zero : axis * angle * Mathf.Deg2Rad;
            float w = 2 * Mathf.PI * hertz, f = 1 + 2 * dt * damping * w, k = dt * w * w;
            spin = (spin + k * error) / (f + dt * k);
            float turned = spin.magnitude * dt;
            if (turned > 1e-6f) turn = Quaternion.AngleAxis(turned * Mathf.Rad2Deg, spin) * turn;

            float share = Kit.Smooth(grip);
            Vector3 before = shownAt;
            shownAt = Vector3.Lerp(at.Value, p.At, share);
            shownTurn = Quaternion.Slerp(turn, p.Turn, share);
            shownVelocity = (shownAt - before) / dt;
            index.To(p.Index, hertz * 1.5f, 0.65f, dt);
            fingers.To(p.Fingers, hertz * 1.35f, 0.65f, dt);
            thumb.To(p.Thumb, hertz * 1.4f, 0.65f, dt);
            spread.To(p.Spread, hertz * 1.3f, 0.6f, dt);
            squash.To(0, 5.5f, 0.35f, dt);
            Show();
        }

        void Show()
        {
            Root.localPosition = shownAt;
            Root.localRotation = shownTurn;
            float s = Mathf.Clamp(squash.Value, -0.25f, 0.45f);
            skin.localScale = new Vector3(side * (1 + s * 0.3f), 1 - s * 0.6f, 1 + s * 0.12f);
            for (int i = 0; i < 4; i++)
            {
                // A claw is one piece: it points when the index finger does.
                float c = Mittens.Get(mittens).Claw ? Mathf.Min(index.Value, fingers.Value) : i == 0 ? index.Value : fingers.Value + (i - 2) * 0.03f;
                knuckles[i].localRotation = Quaternion.Euler(c * 78, (i - 1.5f) * (3 + spread.Value * 9), 0);
                tips[i].localRotation = Quaternion.Euler(c * 98 + 4, 0, 0);
            }
            float t = thumb.Value;
            knuckles[4].localRotation = Quaternion.Euler(12 + t * 34, -52 + t * 46 - spread.Value * 10, 25);
            tips[4].localRotation = Quaternion.Euler(Mathf.Max(-14, t * 62), t * 12, 0);
        }
    }

    /// <summary>The meshes of one pair from the wardrobe.</summary>
    public class Mitten
    {
        public Mesh Palm, Finger, Tip, Thumb, ThumbTip;
        /// <summary>How much wider the straps have to be to fit over the hand, and over a finger.</summary>
        public float Girth = 1, Thick = 1;
        /// <summary>All fingers together are one half of a pair of pincers.</summary>
        public bool Claw;
    }

    /// <summary>What the hands wear, in the order of Words.LookNames. Built when first worn.</summary>
    public static class Mittens
    {
        const int Red = 0xB3262E, Rubber = 0x2C2E36, Cream = 0xE7D9B8, Gold = 0xD9A441, Green = 0x1F5A3A;
        const int Company = 0, Grandma = 1, Oven = 2, Boxing = 3, Skeleton = 4, Candy = 5, Lobster = 6, Golden = 7;

        static readonly Mitten[] all = new Mitten[Wardrobe.Count(Look.Mittens)];
        static readonly Quaternion AlongZ = Quaternion.Euler(90, 0, 0), Back = Quaternion.Euler(-90, 0, 0);
        static readonly int[] Sides = { -1, 1 }, Yarn = { 0x7A4A8A, 0xE2A53A, 0x3A8A86, 0xD9708A };

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector2 P(float r, float y) { return new Vector2(r, y); }

        public static Mitten Get(int choice)
        {
            Mitten m = all[choice];
            if (m != null) return m;
            m = all[choice] = new Mitten
            {
                Palm = Build(choice, PalmOf), Finger = Build(choice, (b, c) => Finger(b, c, false)), Tip = Build(choice, (b, c) => Tip(b, c, false)), Claw = choice == Lobster,
                Girth = choice == Boxing ? 1.24f : choice == Oven ? 1.12f : choice == Grandma ? 1.08f : choice == Lobster ? 1.1f : 1,
                Thick = choice == Boxing ? 1.62f : choice == Oven ? 1.32f : choice == Grandma ? 1.14f : 1
            };
            bool own = choice == Lobster || choice == Boxing;
            m.Thumb = own ? Build(choice, (b, c) => Finger(b, c, true)) : m.Finger;
            m.ThumbTip = own ? Build(choice, (b, c) => Tip(b, c, true)) : m.Tip;
            return m;
        }

        static Mesh Build(int choice, System.Action<MeshBuilder, int> part)
        {
            var m = new MeshBuilder();
            part(m, choice);
            return m.Build("Mitten " + choice);
        }

        /// <summary>A knitted cuff with ribs that ends behind the wrist.</summary>
        static void Cuff(MeshBuilder m, Paint knit, float r = 0.0435f, float rib = 0.0042f, int rows = 17)
        {
            var ribs = new Vector2[rows];
            for (int i = 0; i < rows; i++) ribs[i] = P(i == 0 || i == rows - 1 ? r * 0.65f : r + (i % 2 == 0 ? rib : 0) - i * 0.0002f, i * 0.0048f);
            m.Lathe(V(0, 0, 0.012f), ribs, knit, 26, Back);
        }

        static void Ring(MeshBuilder m, float at, float r, float wide, Paint paint) { m.Lathe(V(0, 0, at), new[] { P(r * 0.8f, 0), P(r * 0.97f, 0), P(r, wide * 0.25f), P(r, wide * 0.75f), P(r * 0.97f, wide), P(r * 0.8f, wide) }, paint, 14, AlongZ); }

        static void Badge(MeshBuilder m)
        {
            // Company badge: a gold disc with a small tree.
            m.Cylinder(V(0, 0.0235f, 0.045f), 0.0165f, 0.0155f, 0.0055f, Paint.Enamel(Gold), 20);
            m.Cylinder(V(0, 0.0275f, 0.045f), 0.0125f, 0.0125f, 0.0022f, Paint.Plain(Cream, 0.5f), 20);
            for (int k = 0; k < 3; k++)
            {
                float w = 0.0085f - k * 0.002f, z = 0.0375f + k * 0.0048f;
                m.Slab(V(0, 0.0302f, 0), new[] { P(-w, z), P(0, z + 0.0075f), P(w, z) }, 0.002f, Paint.Plain(Green, 0.5f), 0, AlongZ);
            }
        }

        static void PalmOf(MeshBuilder m, int choice)
        {
            Paint rubber = Paint.Plain(Rubber, 0.55f), wool = Paint.Wool(Red).Scaled(3);
            float[] along = Glove.Along;
            switch (choice)
            {
                case Grandma:
                    // Thick rows in whatever wool was left over.
                    for (int i = 0; i < 4; i++) m.Box(V(0, 0, 0.007f + i * 0.0265f), V(0.108f, 0.051f, 0.031f), Paint.Wool(Yarn[i]).Scaled(4), 0.0145f);
                    for (int i = 0; i < 4; i++)
                        for (int k = 0; k < 6; k++)
                            foreach (int s in Sides) m.Tube(new[] { V(-0.036f + k * 0.0145f + s * 0.005f, 0.0255f, 0f + i * 0.0265f), V(-0.036f + k * 0.0145f, 0.027f, 0.012f + i * 0.0265f) }, 0.003f, 0.003f, Paint.Wool(Yarn[(i + 1) % 4]).Scaled(6), 5, 1);
                    m.Ball(V(-0.034f, -0.012f, 0.034f), V(0.025f, 0.023f, 0.037f), Paint.Wool(Yarn[1]).Scaled(4), 2, 0, 1, Quaternion.Euler(0, -20, 0));
                    Cuff(m, Paint.Wool(Yarn[2]).Scaled(3), 0.047f, 0.006f, 15);
                    // Pompoms on a string, and one end that will undo everything.
                    m.Tube(new[] { V(0.012f, 0.05f, -0.022f), V(0.026f, 0.057f, -0.006f), V(0.034f, 0.047f, 0.012f) }, 0.002f, 0.002f, Paint.Wool(Cream).Scaled(5), 6, 4).Ball(V(0.036f, 0.044f, 0.02f), 0.0155f, Paint.Wool(0xF4EFE4).Scaled(6), 3, 0.16f, 9);
                    m.Tube(new[] { V(-0.012f, 0.05f, -0.022f), V(-0.022f, 0.055f, -0.01f), V(-0.024f, 0.046f, 0.004f) }, 0.002f, 0.002f, Paint.Wool(Cream).Scaled(5), 6, 4).Ball(V(-0.024f, 0.042f, 0.011f), 0.0135f, Paint.Wool(Yarn[3]).Scaled(6), 3, 0.16f, 9);
                    m.Tube(new[] { V(0.046f, 0, -0.045f), V(0.066f, -0.01f, -0.035f), V(0.058f, -0.03f, -0.028f), V(0.07f, -0.05f, -0.036f), V(0.06f, -0.07f, -0.03f) }, 0.0018f, 0.0018f, Paint.Wool(Yarn[2]).Scaled(5), 5, 5);
                    break;
                case Oven:
                    Paint quilt = Paint.Plain(0x7FB4D2, 0.12f), piping = Paint.Plain(0xE27A34, 0.25f), pad = Paint.Steel(0xAEB6C4);
                    m.Box(V(0, 0.002f, 0.05f), V(0.113f, 0.056f, 0.116f), quilt, 0.026f).Box(V(0, -0.0165f, 0.052f), V(0.106f, 0.034f, 0.108f), pad, 0.016f);
                    for (int i = -2; i <= 2; i++) foreach (int s in Sides) m.Tube(new[] { V(i * 0.022f - s * 0.018f, 0.0288f, 0.012f), V(i * 0.022f + s * 0.002f, 0.0312f, 0.05f), V(i * 0.022f + s * 0.018f, 0.0288f, 0.088f) }, 0.0017f, 0.0017f, Paint.Plain(0x4A7E9E, 0.1f), 5, 3);
                    for (int i = -1; i <= 1; i++) for (int k = 0; k < 2; k++) m.Ball(V(i * 0.022f, 0.0305f, 0.032f + k * 0.036f), V(0.0042f, 0.002f, 0.0042f), Paint.Plain(0xF4EFE4, 0.3f), 1);
                    // It has met an oven before.
                    m.Ball(V(0.029f, 0.026f, 0.079f), V(0.016f, 0.0055f, 0.013f), Paint.Plain(0x4A3222, 0.1f), 2, 0.2f, 6).Ball(V(0.03f, 0.0285f, 0.08f), V(0.008f, 0.0045f, 0.007f), Paint.Plain(0x1C1614, 0.1f), 2, 0.2f, 6);
                    m.Ball(V(-0.036f, -0.01f, 0.034f), V(0.028f, 0.025f, 0.038f), quilt, 2, 0, 1, Quaternion.Euler(0, -20, 0));
                    m.Lathe(V(0, 0, 0.014f), new[] { P(0.04f, 0), P(0.052f, 0.006f), P(0.055f, 0.04f), P(0.062f, 0.075f), P(0.055f, 0.078f), P(0.045f, 0.06f) }, quilt, 28, Back);
                    Ring(m, -0.068f, 0.0655f, 0.012f, piping);
                    m.Tube(new[] { V(0.05f, 0.036f, -0.05f), V(0.064f, 0.06f, -0.06f), V(0.076f, 0.05f, -0.048f), V(0.054f, 0.032f, -0.046f) }, 0.0034f, 0.0034f, piping, 6, 5);
                    break;
                case Boxing:
                    Paint leather = Paint.Plain(0xB81C28, 0.78f), white = Paint.Plain(0xF1EDE4, 0.45f);
                    m.Ball(V(0, -0.006f, 0.054f), V(0.069f, 0.044f, 0.074f), leather, 4);
                    m.Ball(V(-0.036f, -0.01f, 0.036f), V(0.034f, 0.029f, 0.044f), leather, 3, 0, 1, Quaternion.Euler(0, -20, 0));
                    m.Lathe(V(0, -0.002f, 0.008f), new[] { P(0.045f, 0), P(0.054f, 0.004f), P(0.056f, 0.02f), P(0.057f, 0.062f), P(0.053f, 0.07f), P(0.04f, 0.066f) }, white, 28, Back);
                    foreach (float z in new[] { -0.004f, -0.06f }) Ring(m, z, 0.0585f, 0.0075f, Paint.Plain(Gold, 0.6f));
                    for (int i = 0; i < 4; i++) foreach (int s in Sides) m.Tube(new[] { V(-s * 0.012f, 0.0535f, -0.049f + i * 0.012f), V(0, 0.057f, -0.043f + i * 0.012f), V(s * 0.012f, 0.0535f, -0.037f + i * 0.012f) }, 0.0022f, 0.0022f, Paint.Plain(Rubber, 0.4f), 5, 3);
                    foreach (int s in Sides) m.Tube(new[] { V(0, 0.056f, 0f), V(s * 0.016f, 0.062f, 0.006f), V(s * 0.019f, 0.05f, 0.017f), V(s * 0.003f, 0.054f, 0.003f) }, 0.0022f, 0.0022f, Paint.Plain(Rubber, 0.4f), 5, 4);
                    m.Slab(V(0, 0.0385f, 0.058f), Models.Star5(0.0165f, 0.0075f), 0.004f, Paint.Enamel(Gold), 0.001f, AlongZ);
                    break;
                case Skeleton:
                    Paint black = Paint.Wool(0x17181E).Scaled(3), bone = Paint.Light(0xE9E2C4, 0.42f);
                    m.Box(V(0, 0.001f, 0.048f), V(0.1f, 0.044f, 0.108f), black, 0.02f).Ball(V(-0.034f, -0.012f, 0.034f), V(0.023f, 0.021f, 0.036f), black, 2, 0, 1, Quaternion.Euler(0, -20, 0));
                    for (int i = 0; i < 4; i++) m.Tube(new[] { V(along[i] * 0.6f, 0.0215f, 0.026f), V(along[i] * 0.82f, 0.0235f, 0.055f), V(along[i], 0.0195f, 0.087f) }, 0.0045f, 0.0045f, bone, 8, 4).Ball(V(along[i], 0.0185f, 0.0875f), V(0.0075f, 0.0065f, 0.0065f), bone, 2).Ball(V(along[i] * 0.6f, 0.0215f, 0.0265f), V(0.0068f, 0.006f, 0.0062f), bone, 2);
                    m.Tube(new[] { V(-0.022f, 0.0165f, 0.02f), V(-0.04f, 0.012f, 0.032f) }, 0.0045f, 0.0045f, bone, 8, 2);
                    for (int i = 0; i < 6; i++) m.Ball(V(-0.018f + i % 3 * 0.018f, 0.0225f - i / 3 * 0.001f, 0.0135f - i / 3 * 0.0115f), V(0.008f, 0.0062f, 0.0058f), bone, 2);
                    Cuff(m, black, 0.0435f, 0.002f);
                    foreach (int s in Sides) m.Tube(new[] { V(s * 0.013f, 0.0425f, -0.006f), V(s * 0.0145f, 0.0445f, -0.035f), V(s * 0.013f, 0.0425f, -0.061f) }, 0.0062f, 0.0062f, bone, 8, 4).Ball(V(s * 0.013f, 0.0425f, -0.006f), 0.0085f, bone, 2);
                    break;
                case Candy:
                    for (int i = 0; i < 6; i++) m.Box(V(0, 0.001f, 0.001f + i * 0.0188f), V(0.104f - (i == 0 ? 0.008f : 0), 0.047f, 0.0215f), Paint.Plain(i % 2 == 0 ? 0xC8202E : 0xF7F1E8, 0.88f), 0.0085f, Quaternion.Euler(0, 14, 0));
                    m.Ball(V(-0.034f, -0.012f, 0.034f), V(0.024f, 0.022f, 0.036f), Paint.Plain(0xF7F1E8, 0.88f), 2, 0, 1, Quaternion.Euler(0, -20, 0));
                    for (int i = 0; i < 7; i++) Ring(m, -0.064f + i * 0.0108f, 0.0465f, 0.0112f, Paint.Plain(i % 2 == 0 ? 0xF7F1E8 : 0xC8202E, 0.88f));
                    // A green bow that has never been untied.
                    Paint bow = Paint.Plain(0x2C8A52, 0.6f);
                    Ring(m, -0.028f, 0.0495f, 0.013f, bow);
                    foreach (int s in Sides) m.Ball(V(s * 0.018f, 0.0555f, -0.021f), V(0.0175f, 0.0085f, 0.011f), bow, 3, 0, 1, Quaternion.Euler(0, 0, s * 18)).Box(V(s * 0.013f, 0.0525f, -0.003f), V(0.0095f, 0.003f, 0.028f), bow, 0.001f, Quaternion.Euler(6, s * 24, 0));
                    m.Ball(V(0, 0.0545f, -0.0215f), V(0.0065f, 0.0065f, 0.0075f), bow, 2);
                    break;
                case Lobster:
                    Paint shell = Paint.Plain(0xD2421E, 0.72f), dark = Paint.Plain(0x9A2A14, 0.6f), belly = Paint.Plain(0xF0B48A, 0.5f);
                    m.Ball(V(0, 0.002f, 0.046f), V(0.06f, 0.036f, 0.066f), shell, 4, 0.03f, 4).Ball(V(0, -0.01f, 0.048f), V(0.054f, 0.031f, 0.06f), belly, 3);
                    for (int i = 0; i < 11; i++) m.Ball(V(0.042f * Mathf.Sin(i * 2.4f) * Mathf.Sqrt(i / 11f + 0.1f), 0.0345f - i * 0.0011f, 0.046f + 0.044f * Mathf.Cos(i * 2.4f) * Mathf.Sqrt(i / 11f + 0.1f)), 0.0046f + i % 3 * 0.0009f, dark, 1);
                    // Overlapping plates down the wrist.
                    for (int i = 0; i < 4; i++) m.Lathe(V(0, 0, -0.062f + i * 0.0175f), new[] { P(0.036f, 0), P(0.0535f - i * 0.0012f, 0.001f), P(0.0545f - i * 0.0012f, 0.005f), P(0.0465f, 0.02f), P(0.036f, 0.022f) }, i % 2 == 0 ? shell : Paint.Plain(0xE05A2C, 0.72f), 26, AlongZ);
                    foreach (int s in Sides) m.Lathe(V(s * 0.052f, 0.004f, 0.02f), new[] { P(0.0085f, 0), P(0.005f, 0.011f), P(0, 0.018f) }, dark, 10, Quaternion.Euler(-20, 0, s * -80));
                    break;
                case Golden:
                    Paint gold = Paint.Steel(0xF2C14A), old = Paint.Steel(0xA87A24), ermine = Paint.Wool(0xF4F1EA).Scaled(4);
                    m.Box(V(0, 0.001f, 0.048f), V(0.102f, 0.045f, 0.108f), gold, 0.02f).Ball(V(-0.034f, -0.012f, 0.034f), V(0.023f, 0.021f, 0.036f), gold, 3, 0, 1, Quaternion.Euler(0, -20, 0));
                    for (int i = 0; i < 4; i++) m.Ball(V(along[i], 0.012f, 0.089f), V(0.0128f, 0.0148f, 0.0175f), gold, 3);
                    m.Lathe(V(0, 0.021f, 0.046f), new[] { P(0.019f, 0), P(0.024f, 0.001f), P(0.0245f, 0.004f), P(0.019f, 0.005f), P(0, 0.003f) }, old, 28);
                    // Two hands that shake on it, and a ruby for the lawyer.
                    foreach (int s in Sides) { m.Tube(new[] { V(s * 0.0165f, 0.0268f, 0.041f), V(s * 0.0055f, 0.0278f, 0.0465f) }, 0.0045f, 0.0055f, gold, 10, 2); for (int k = 0; k < 3; k++) m.Tube(new[] { V(s * 0.003f, 0.0295f, 0.0435f + k * 0.0034f), V(s * -0.005f, 0.0295f, 0.0445f + k * 0.0034f) }, 0.0016f, 0.0014f, gold, 6, 1); }
                    m.Ball(V(0, 0.0245f, 0.0775f), V(0.0075f, 0.0065f, 0.0055f), Paint.Plain(0xC8143C, 0.97f), 1);
                    foreach (int s in Sides) m.Tube(new[] { V(s * 0.045f, 0.0215f, 0.012f), V(s * 0.032f, 0.0245f, 0.03f), V(s * 0.04f, 0.0225f, 0.05f), V(s * 0.03f, 0.0245f, 0.07f) }, 0.0018f, 0.0018f, old, 6, 5);
                    for (int ring = 0; ring < 3; ring++) for (int k = 0; k < 13; k++) m.Ball(Quaternion.Euler(0, 0, k * 27.7f + ring * 14) * V(0, 0.0435f, 0) + V(0, 0, -0.05f + ring * 0.018f), V(0.0135f, 0.0135f, 0.0135f), (k + ring) % 5 == 0 ? Paint.Wool(0x1E1E24).Scaled(4) : ermine, 2, 0.12f, 6);
                    break;
                default:
                    Paint thread = Paint.Plain(Cream, 0.2f);
                    m.Box(V(0, 0.002f, 0.048f), V(0.102f, 0.046f, 0.108f), wool, 0.021f);
                    m.Box(V(0, -0.013f, 0.05f), V(0.1f, 0.034f, 0.105f), rubber, 0.016f);
                    // The ball of the thumb and four padded knuckles.
                    m.Ball(V(-0.034f, -0.012f, 0.034f), V(0.023f, 0.021f, 0.036f), rubber, 2, 0, 1, Quaternion.Euler(0, -20, 0));
                    for (int i = 0; i < 4; i++) m.Ball(V(along[i], 0.012f, 0.089f), V(0.0125f, 0.0145f, 0.018f), Paint.Plain(Rubber, 0.4f), 2);
                    // Three rows of stitches on the back.
                    for (int row = -1; row <= 1; row++)
                        for (int k = 0; k < 5; k++)
                        {
                            float x = row * 0.0245f * (0.55f + k * 0.1f), z = 0.03f + k * 0.0095f;
                            if (row == 0 && k < 4) continue;
                            m.Tube(new[] { V(x, 0.0245f, z), V(x * 1.05f, 0.0262f, z + 0.003f), V(x * 1.1f, 0.0245f, z + 0.006f) }, 0.0014f, 0.0014f, thread, 5, 2);
                        }
                    Badge(m);
                    Cuff(m, Paint.Wool(Cream).Scaled(3));
                    break;
            }
        }

        /// <summary>The lower half of a finger, 0.042 long.</summary>
        static void Finger(MeshBuilder m, int choice, bool thumb)
        {
            Vector3[] line = { Vector3.zero, V(0, 0, 0.022f), V(0, 0, 0.043f) };
            switch (choice)
            {
                case Grandma:
                    m.Tube(line, 0.017f, 0.0165f, Paint.Wool(Yarn[0]).Scaled(4), 12, 2);
                    for (int i = 0; i < 2; i++) Ring(m, 0.008f + i * 0.018f, 0.019f, 0.011f, Paint.Wool(Yarn[1 + i]).Scaled(4));
                    break;
                case Oven:
                    m.Tube(line, 0.0205f, 0.0205f, Paint.Plain(0x7FB4D2, 0.12f), 14, 2).Ball(V(0, -0.0075f, 0.022f), V(0.016f, 0.0145f, 0.026f), Paint.Steel(0xAEB6C4), 2);
                    break;
                case Boxing: m.Ball(V(0, -0.001f, 0.02f), thumb ? V(0.0245f, 0.0235f, 0.034f) : V(0.026f, 0.0275f, 0.034f), Paint.Plain(0xB81C28, 0.78f), 3); break;
                case Skeleton:
                    m.Tube(line, 0.0152f, 0.0147f, Paint.Wool(0x17181E).Scaled(3), 12, 2);
                    Bone(m, 0.005f, 0.036f);
                    break;
                case Candy: for (int i = 0; i < 4; i++) m.Ball(V(0, 0, 0.002f + i * 0.0125f), V(0.0162f, 0.0162f, 0.0105f), Paint.Plain(i % 2 == 0 ? 0xC8202E : 0xF7F1E8, 0.88f), 2, 0, 1, Quaternion.Euler(18, 0, 0)); break;
                case Lobster:
                    // Hangs on the middle finger, so the wide half sits a little to the side.
                    if (thumb) { Pincer(m, 0.0f, 0.4f, true); break; }
                    Pincer(m, 0.0f, 0.4f, false);
                    // Rubber bands: rules are rules.
                    var band = new Vector3[25];
                    for (int i = 0; i < 25; i++) { float a = i * Mathf.PI / 12; band[i] = V(0.018f + 0.0455f * Mathf.Cos(a), 0.0265f * Mathf.Sin(a), 0.014f); }
                    foreach (float z in new[] { 0, 0.005f }) m.At(V(0, 0, z)).Tube(band, 0.0036f, 0.0036f, Paint.Plain(0x3F8FD6, 0.5f), 8, 1);
                    m.At();
                    break;
                case Golden:
                    m.Tube(line, 0.0153f, 0.0147f, Paint.Steel(0xF2C14A), 16, 2);
                    Ring(m, 0.018f, 0.0172f, 0.008f, Paint.Steel(0xA87A24));
                    break;
                default:
                    m.Tube(line, 0.0158f, 0.0152f, Paint.Wool(Red).Scaled(3), 12, 2);
                    m.Ball(V(0, -0.0065f, 0.024f), V(0.0122f, 0.0115f, 0.019f), Paint.Plain(Rubber, 0.55f), 2);
                    break;
            }
        }

        /// <summary>
        /// A part of one half of the pincers, from 0 at the hand to 1 at the point; the joint is at 0.4. The big half is bent towards the thumb and the thumb towards it.
        /// The lower part begins at the hand, the upper one at the joint, 0.042 further on.
        /// </summary>
        static void Pincer(MeshBuilder m, float from, float to, bool thumb)
        {
            Paint shell = Paint.Plain(0xD2421E, 0.72f), dark = Paint.Plain(0x7A2010, 0.7f), tooth = Paint.Plain(0xF6E3CC, 0.6f), belly = Paint.Plain(0xF0B48A, 0.5f);
            const int steps = 14;
            float back = from > 0 ? 0.042f : 0;
            for (int i = 0; i <= steps; i++)
            {
                float t = Mathf.Lerp(from, to, i / (float)steps);
                Vector3 at = Middle(t) - V(0, 0, back);
                float w = Wide(t);
                m.Ball(at, V(w, w * 0.56f, 0.0125f), t > 0.88f ? dark : shell, 3);
                if (!thumb && t < 0.85f) m.Ball(at + V(0, -w * 0.12f, 0), V(w * 0.86f, w * 0.48f, 0.0115f), belly, 2);
                // Teeth on the inside, where the other half comes.
                if (i % 2 == 1 && t > 0.3f && t < 0.86f) m.Ball(at + V((thumb ? 1 : -1) * w * 0.97f, 0, 0), V(0.0055f, 0.0055f, 0.005f) * (1.25f - 0.5f * t), tooth, 1);
                if (i % 4 == 2) m.Ball(at + V((thumb ? -0.3f : 0.35f) * w, w * 0.5f, 0), 0.0042f, dark, 1);
            }

            Vector3 Middle(float t) { return thumb ? V(0.002f + 0.024f * t * t, 0, 0.108f * t) : V(0.0125f + 0.021f * Mathf.Sin(t * 2.6f) - 0.047f * t * t, 0, 0.128f * t); }
            float Wide(float t) { return thumb ? Mathf.Lerp(0.0205f, 0.004f, t * t) + 0.004f * Mathf.Sin(t * 3) : 0.044f * Mathf.Sqrt(Mathf.Max(0.004f, 1 - Mathf.Pow(t, 2.2f))) + 0.002f; }
        }

        static void Bone(MeshBuilder m, float from, float to)
        {
            Paint bone = Paint.Light(0xE9E2C4, 0.42f);
            m.Tube(new[] { V(0, 0.0128f, from), V(0, 0.0138f, (from + to) / 2), V(0, 0.0128f, to) }, 0.0046f, 0.0046f, bone, 8, 3);
            foreach (float z in new[] { from, to }) foreach (int s in Sides) m.Ball(V(s * 0.0032f, 0.013f, z), V(0.0052f, 0.0052f, 0.005f), bone, 2);
        }

        /// <summary>The upper half of a finger with its end, 0.05 long.</summary>
        static void Tip(MeshBuilder m, int choice, bool thumb)
        {
            Vector3[] line = { Vector3.zero, V(0, 0, 0.018f), V(0, 0, 0.034f) };
            switch (choice)
            {
                case Grandma:
                    m.Tube(line, 0.0165f, 0.0155f, Paint.Wool(Yarn[3]).Scaled(4), 12, 2);
                    Ring(m, 0.006f, 0.0185f, 0.011f, Paint.Wool(Yarn[1]).Scaled(4));
                    break;
                case Oven:
                    m.Tube(line, 0.0205f, 0.0185f, Paint.Plain(0x7FB4D2, 0.12f), 14, 2).Ball(V(0, -0.0065f, 0.022f), V(0.0165f, 0.0145f, 0.026f), Paint.Steel(0xAEB6C4), 2);
                    break;
                case Boxing: m.Ball(V(0, -0.001f, 0.014f), thumb ? V(0.024f, 0.023f, 0.03f) : V(0.0275f, 0.029f, 0.031f), Paint.Plain(0xB81C28, 0.78f), 3); break;
                case Skeleton:
                    m.Tube(line, 0.0147f, 0.0135f, Paint.Wool(0x17181E).Scaled(3), 12, 2);
                    Bone(m, 0.004f, 0.026f);
                    m.Ball(V(0, 0.0105f, 0.038f), V(0.0058f, 0.0055f, 0.0075f), Paint.Light(0xE9E2C4, 0.42f), 2);
                    break;
                case Candy:
                    for (int i = 0; i < 3; i++) m.Ball(V(0, 0, 0.006f + i * 0.0125f), V(0.016f, 0.016f, 0.0115f), Paint.Plain(i % 2 == 0 ? 0xC8202E : 0xF7F1E8, 0.88f), 2, 0, 1, Quaternion.Euler(18, 0, 0));
                    m.Ball(V(0, 0, 0.038f), V(0.0135f, 0.0135f, 0.0115f), Paint.Plain(0xF7F1E8, 0.88f), 2);
                    break;
                case Lobster:
                    Pincer(m, 0.4f, 1, thumb);
                    break;
                case Golden:
                    m.Tube(line, 0.0147f, 0.0138f, Paint.Steel(0xF2C14A), 16, 2);
                    m.Ball(V(0, 0.0095f, 0.034f), V(0.0085f, 0.0062f, 0.0105f), Paint.Steel(0xF9E3A0), 2);
                    break;
                default:
                    Paint rubber = Paint.Plain(Rubber, 0.55f);
                    m.Tube(new[] { Vector3.zero, V(0, 0, 0.01f), V(0, 0, 0.018f) }, 0.0152f, 0.0148f, Paint.Wool(Red).Scaled(3), 12, 2);
                    // Dipped in rubber, with a rolled edge.
                    m.Lathe(V(0, 0, 0.014f), new[] { P(0.0145f, -0.002f), P(0.0166f, -0.001f), P(0.0172f, 0.0015f), P(0.0163f, 0.004f) }, rubber, 14, AlongZ);
                    m.Tube(new[] { V(0, 0, 0.016f), V(0, 0, 0.026f), V(0, 0, 0.036f) }, 0.0158f, 0.0142f, rubber, 12, 2);
                    break;
            }
        }
    }

    /// <summary>An arm or a leg: two segments that bend at a joint to connect two points.</summary>
    public class Limb
    {
        readonly Transform upper, lower;
        readonly float a, b;

        public Limb(Transform upper, Transform lower, float a, float b)
        {
            this.upper = upper; this.lower = lower; this.a = a; this.b = b;
        }

        /// <summary>Pole is the direction in which the joint bends out. Points further apart than the limb is long stretch it.</summary>
        public void Reach(Vector3 from, Vector3 to, Vector3 pole)
        {
            Vector3 way = to - from;
            float distance = Mathf.Max(0.02f, way.magnitude), stretch = Mathf.Max(1, distance / ((a + b) * 0.995f));
            way /= distance;
            float la = a * stretch, lb = b * stretch;
            float along = Mathf.Clamp((la * la - lb * lb + distance * distance) / (2 * distance), -la, la);
            Vector3 bend = Vector3.ProjectOnPlane(pole, way).normalized;
            Vector3 joint = from + way * along + bend * Mathf.Sqrt(Mathf.Max(0, la * la - along * along));
            Place(upper, from, joint, bend, stretch);
            Place(lower, joint, to, bend, stretch);
        }

        static void Place(Transform t, Vector3 from, Vector3 to, Vector3 up, float stretch)
        {
            t.localPosition = from;
            t.localRotation = Quaternion.LookRotation(to - from, up);
            t.localScale = new Vector3(1, 1, stretch);
        }

        public void Dress(Mesh above, Mesh below)
        {
            upper.GetComponent<MeshFilter>().sharedMesh = above;
            lower.GetComponent<MeshFilter>().sharedMesh = below;
        }
    }

    /// <summary>The company work clothes: padded sleeves, coat, trousers and boots.</summary>
    public static class Clothes
    {
        const int Coat = 0x35497E, Dark = 0x23252C, Cream = 0xE7D9B8, Orange = 0xD9772B, Gold = 0xD9A441, Brown = 0x6A4630, Red = 0xB3262E;

        public const float UpperArm = 0.29f, Forearm = 0.29f, Thigh = 0.42f, Shin = 0.42f;

        static readonly Quaternion AlongZ = Quaternion.Euler(90, 0, 0);

        /// <summary>Quilted tube along Z with a number of padded rings.</summary>
        static void Padded(MeshBuilder m, float from, float to, float length, int rings, float puff, Paint paint, float start = 0)
        {
            var p = new Vector2[rings * 4 + 2];
            p[0] = new Vector2(0, -from * 0.45f);
            for (int i = 0; i < rings; i++)
                for (int k = 0; k < 4; k++)
                {
                    float t = (i + k / 4f) / rings;
                    p[1 + i * 4 + k] = new Vector2(Mathf.Lerp(from, to, t) + (k == 0 ? -0.4f : k == 2 ? 1 : 0.72f) * puff, t * length);
                }
            p[p.Length - 1] = new Vector2(to * 0.6f, length);
            m.Lathe(new Vector3(0, 0, start), p, paint, 22, AlongZ);
        }

        static readonly Mesh[,] sleeves = new Mesh[Wardrobe.Count(Look.Sleeves), 2];
        static readonly int[] Bulbs = { 0xFF5A3C, 0xFFC24A, 0x5FD08A, 0x63B8FF };

        /// <summary>One of the sleeves in the wardrobe, above or below the elbow.</summary>
        public static Mesh Sleeve(int choice, bool fore)
        {
            Mesh done = sleeves[choice, fore ? 1 : 0];
            if (done != null) return done;
            var m = new MeshBuilder();
            float from = fore ? 0.06f : 0.076f, to = fore ? 0.05f : 0.062f, length = fore ? Forearm - 0.02f : UpperArm;
            Paint shoulder;
            switch (choice)
            {
                case 1: shoulder = Jumper(m, from, to, length, fore); break;
                case 2: shoulder = Lumberjack(m, from, to, length, fore); break;
                case 3: shoulder = Shirt(m, from, to, length, fore); break;
                case 4: shoulder = Lights(m, from, to, length, fore); break;
                case 5: shoulder = Santa(m, from, to, length, fore); break;
                default: shoulder = Coated(m, from, to, length, fore); break;
            }
            // The shoulder, seen when the head turns to the side.
            if (!fore) m.Ball(new Vector3(0, 0, -0.005f), new Vector3(0.088f, 0.088f, 0.085f), shoulder, 3);
            return sleeves[choice, fore ? 1 : 0] = m.Build(fore ? "Lower sleeve" : "Upper sleeve");
        }

        /// <summary>A band around the sleeve, some way along it and a little wider than the cloth.</summary>
        static void Band(MeshBuilder m, float at, float radius, float wide, Paint paint, float edge = 0.003f) { m.Cylinder(new Vector3(0, 0, at), radius, radius, wide, paint, 24, AlongZ, edge); }

        static Vector3 Around(float degrees, float radius, float along) { return Quaternion.Euler(0, 0, degrees) * new Vector3(0, radius, 0) + new Vector3(0, 0, along); }

        static Paint Coated(MeshBuilder m, float from, float to, float length, bool fore)
        {
            Paint cloth = Paint.Plain(Coat, 0.32f);
            Padded(m, from, to, length, 4, fore ? 0.0075f : 0.0095f, cloth);
            if (!fore) return cloth;
            // Reflective band with a thin orange edge.
            Band(m, 0.1f, 0.066f, 0.026f, Paint.Light(0xD8DCE6, 0.16f));
            Band(m, 0.094f, 0.0645f, 0.038f, Paint.Plain(Orange, 0.3f));
            m.Lathe(new Vector3(0, 0, Forearm - 0.045f), new[] { new Vector2(0.05f, 0), new Vector2(0.061f, 0.004f), new Vector2(0.063f, 0.014f), new Vector2(0.06f, 0.03f), new Vector2(0.05f, 0.034f), new Vector2(0.046f, 0.02f) }, Paint.Plain(Dark, 0.3f), 22, AlongZ);
            return cloth;
        }

        /// <summary>Knitted by somebody with strong feelings about reindeer.</summary>
        static Paint Jumper(MeshBuilder m, float from, float to, float length, bool fore)
        {
            int[] yarn = { 0xC2333C, 0xE7D9B8, 0x2F7A55, 0xE7D9B8, 0xC2333C, 0xE2A53A };
            const int rows = 6;
            for (int i = 0; i < rows; i++)
            {
                float t = (i + 0.5f) / rows, r = Mathf.Lerp(from, to, t) + 0.006f, wide = length / rows;
                Paint knit = Paint.Wool(yarn[i]).Scaled(3);
                m.Lathe(new Vector3(0, 0, i * wide), new[] { new Vector2(r * 0.6f, -0.002f), new Vector2(r * 0.95f, 0), new Vector2(r + 0.003f, wide * 0.25f), new Vector2(r + 0.003f, wide * 0.75f), new Vector2(r * 0.95f, wide), new Vector2(r * 0.6f, wide + 0.002f) }, knit, 24, AlongZ);
                Paint thread = Paint.Plain(yarn[(i + 2) % 6], 0.1f);
                // Trees in one row, zigzags in the next, all of them a little off.
                for (int k = 0; k < 9; k++)
                {
                    float a = k * 40;
                    Quaternion q = Quaternion.Euler(0, 0, a);
                    if (i % 3 == 1) for (int w = 0; w < 3; w++) m.Box(Around(a, r + 0.0045f, (i + 0.25f + w * 0.2f) * wide), new Vector3(0.026f - w * 0.008f, 0.004f, wide * 0.19f), Paint.Plain(0x2F7A55, 0.1f), 0.001f, q);
                    else foreach (int s in new[] { -1, 1 }) m.Box(Around(a + s * 10, r + 0.0045f, (i + 0.5f) * wide), new Vector3(0.0055f, 0.004f, wide * 0.62f), thread, 0.001f, q * Quaternion.Euler(0, s * 38, 0));
                }
            }
            for (int k = 0; k < 4; k++) m.Ball(Around(k * 90 + 25, from * 0.95f + 0.013f, length * 0.42f), 0.014f, Paint.Wool(k % 2 == 0 ? 0xE2A53A : 0xE7D9B8).Scaled(6), 2, 0.12f, 9);
            if (fore)
            {
                for (int i = 0; i < 4; i++) Band(m, Forearm - 0.055f + i * 0.0125f, 0.06f, 0.0105f, Paint.Wool(i % 2 == 0 ? 0xE2A53A : 0xC2333C).Scaled(4), 0.005f);
                // Tinsel, because it was not enough.
                for (int k = 0; k < 40; k++) m.Tube(new[] { Around(k * 27, 0.06f, 0.088f + k % 3 * 0.004f), Around(k * 27 + 8, 0.079f, 0.092f + (k * 7 % 5 - 2) * 0.006f) }, 0.0026f, 0.0012f, Paint.Steel(k % 3 == 0 ? 0xE05A5A : 0xE0B050), 4, 1);
            }
            return Paint.Wool(0xC2333C).Scaled(3);
        }

        /// <summary>Checked flannel with the cuff rolled up, ready for a tree that must not be cut.</summary>
        static Paint Lumberjack(MeshBuilder m, float from, float to, float length, bool fore)
        {
            Paint red = Paint.Wool(0xA8242C).Scaled(2);
            Padded(m, from, to, length, 2, 0.004f, red);
            for (int i = 0; i < 3; i++)
            {
                float t = 0.17f + i * 0.32f;
                Band(m, t * length - 0.014f, Mathf.Lerp(from, to, t) + 0.0052f, 0.03f, Paint.Wool(0x1E1E24).Scaled(2));
                Band(m, t * length + 0.026f, Mathf.Lerp(from, to, t) + 0.0045f, 0.004f, Paint.Wool(0xE7D9B8).Scaled(2), 0.001f);
            }
            for (int k = 0; k < 5; k++)
            {
                float a = k * 72 + 20;
                m.Tube(new[] { Around(a, from + 0.0012f, 0.004f), Around(a, (from + to) / 2 + 0.0026f, length / 2), Around(a, to + 0.0012f, length - 0.004f) }, 0.0065f, 0.0065f, Paint.Wool(0x1E1E24).Scaled(2), 6, 4);
                m.Tube(new[] { Around(a + 13, from + 0.0032f, 0.004f), Around(a + 13, (from + to) / 2 + 0.0046f, length / 2), Around(a + 13, to + 0.0032f, length - 0.004f) }, 0.0022f, 0.0022f, Paint.Wool(0xE7D9B8).Scaled(2), 5, 4);
            }
            if (fore)
            {
                m.Lathe(new Vector3(0, 0, Forearm - 0.088f), new[] { new Vector2(0.05f, 0), new Vector2(0.066f, 0.002f), new Vector2(0.07f, 0.012f), new Vector2(0.069f, 0.046f), new Vector2(0.063f, 0.055f), new Vector2(0.05f, 0.05f) }, Paint.Wool(0xB9B2A6).Scaled(3), 24, AlongZ);
                for (int k = 0; k < 16; k++) m.Box(Around(k * 22.5f, 0.0698f, Forearm - 0.036f), new Vector3(0.007f, 0.002f, 0.0025f), Paint.Plain(0xA8242C), 0, Quaternion.Euler(0, 0, k * 22.5f));
                m.Cylinder(Around(18, 0.069f, Forearm - 0.06f), 0.0085f, 0.008f, 0.004f, Paint.Plain(0x5A3A22, 0.7f), 14, Quaternion.Euler(0, 0, 18));
            }
            // An elbow patch, worn out from leaning on things.
            else m.Ball(new Vector3(0, 0.03f, UpperArm - 0.02f), new Vector3(0.042f, 0.04f, 0.05f), Paint.Plain(0x7A4A2B, 0.4f), 2);
            return red;
        }

        /// <summary>White cotton, a gold cufflink, a watch that says it is late, and a stain that says why.</summary>
        static Paint Shirt(MeshBuilder m, float from, float to, float length, bool fore)
        {
            Paint cotton = Paint.Plain(0xE9EEF6, 0.35f);
            var folds = new Vector2[14];
            for (int i = 0; i < 14; i++) { float t = i / 13f; folds[i] = new Vector2(Mathf.Lerp(from, to, t) * (i == 0 || i == 13 ? 0.8f : 0.97f) + 0.0032f * Mathf.Sin(i * 2.1f), t * length); }
            m.Lathe(default, folds, cotton, 26, AlongZ);
            for (int k = 0; k < 14; k++)
            {
                float a = k * 25.7f;
                m.Tube(new[] { Around(a, from * 0.97f + 0.0008f, 0.02f), Around(a, (from + to) / 2 * 0.97f + 0.0016f, length / 2), Around(a, to * 0.97f + 0.0012f, length - 0.02f) }, 0.0013f, 0.0013f, Paint.Plain(0x7F9CC8, 0.3f), 4, 5);
            }
            if (!fore) return cotton;
            m.Lathe(new Vector3(0, 0, Forearm - 0.075f), new[] { new Vector2(0.048f, 0), new Vector2(0.0605f, 0.001f), new Vector2(0.062f, 0.006f), new Vector2(0.063f, 0.05f), new Vector2(0.059f, 0.053f), new Vector2(0.05f, 0.05f) }, Paint.Plain(0xF4F7FC, 0.5f), 26, AlongZ);
            m.Cylinder(Around(38, 0.061f, Forearm - 0.05f), 0.0095f, 0.008f, 0.006f, Paint.Steel(0xE0B050), 16, Quaternion.Euler(0, 0, 38)).Ball(Around(38, 0.0675f, Forearm - 0.05f), 0.0045f, Paint.Plain(Red, 0.9f), 1);
            Band(m, 0.135f, 0.0605f, 0.02f, Paint.Plain(0x3A2A20, 0.5f));
            foreach (float a in new[] { -14f, 166f })
            {
                Quaternion q = Quaternion.Euler(0, 0, a);
                m.Cylinder(Around(a, 0.058f, 0.145f), 0.021f, 0.019f, 0.009f, Paint.Steel(0xE0B050), 24, q).Cylinder(Around(a, 0.0665f, 0.145f), 0.0165f, 0.0165f, 0.0015f, Paint.Light(0xF7F4EA, 0.4f), 24, q, 0);
                m.Box(Around(a, 0.0685f, 0.15f), new Vector3(0.002f, 0.001f, 0.011f), Paint.Plain(Dark), 0, q).Box(Around(a - 3, 0.0685f, 0.144f), new Vector3(0.008f, 0.001f, 0.002f), Paint.Plain(Red), 0, q);
            }
            for (int i = 0; i < 4; i++) m.Ball(Around(-62 + i * 11, 0.0535f, 0.07f + i * 11 % 4 * 0.008f), new Vector3(0.011f - i * 0.002f, 0.0035f, 0.012f - i * 0.002f), Paint.Plain(0x6A4326, 0.3f), 2, 0, 1, Quaternion.Euler(0, 0, -62 + i * 11));
            return cotton;
        }

        /// <summary>A green jumper with the lights from the office tree, still on.</summary>
        static Paint Lights(MeshBuilder m, float from, float to, float length, bool fore)
        {
            Paint wool = Paint.Wool(0x1F4A38).Scaled(3);
            Padded(m, from, to, length, 7, 0.0045f, wool);
            const int turns = 3, steps = 12;
            var wire = new Vector3[turns * steps + 1];
            for (int i = 0; i < wire.Length; i++)
            {
                float t = i / (float)(wire.Length - 1);
                wire[i] = Around(i * 360f / steps + (fore ? 0 : 40), Mathf.Lerp(from, to, t) + 0.0075f, 0.012f + t * (length - 0.03f));
            }
            m.Tube(wire, 0.0028f, 0.0028f, Paint.Plain(0x14301F, 0.6f), 6, 2);
            for (int i = 2; i < wire.Length - 1; i += 3)
            {
                Vector3 out_ = new Vector3(wire[i].x, wire[i].y, 0).normalized;
                Quaternion q = Quaternion.LookRotation(Vector3.forward, out_) * Quaternion.Euler(i * 37 % 50 - 25, 0, i * 53 % 50 - 25);
                m.Cylinder(wire[i], 0.0048f, 0.0048f, 0.007f, Paint.Plain(0x14301F, 0.6f), 10, q);
                m.Ball(wire[i] + q * new Vector3(0, 0.0145f, 0), new Vector3(0.0068f, 0.0105f, 0.0068f), Paint.Light(Bulbs[i / 3 % 4], 3.2f), 2, 0, 1, q);
            }
            if (fore) for (int i = 0; i < 3; i++) Band(m, Forearm - 0.05f + i * 0.014f, 0.0605f, 0.012f, Paint.Wool(0xE7D9B8).Scaled(4), 0.005f);
            return wool;
        }

        /// <summary>Red velvet and white fur. The price tag is still on, because it goes back on Monday.</summary>
        static Paint Santa(MeshBuilder m, float from, float to, float length, bool fore)
        {
            Paint velvet = Paint.Plain(0xB81E28, 0.22f), fur = Paint.Wool(0xF4F1EA).Scaled(4);
            Padded(m, from, to, length, 2, 0.007f, velvet);
            if (!fore)
            {
                Band(m, 0.115f, 0.079f, 0.012f, Paint.Steel(0xE0B050));
                return velvet;
            }
            for (int ring = 0; ring < 3; ring++)
                for (int k = 0; k < 14; k++) m.Ball(Around(k * 25.7f + ring * 13, 0.0575f, Forearm - 0.072f + ring * 0.02f), new Vector3(0.0165f, 0.0165f, 0.0155f), fur, 2, 0.14f, 6);
            m.Tube(new[] { Around(-30, 0.066f, 0.19f), Around(-34, 0.083f, 0.165f), Around(-32, 0.077f, 0.142f) }, 0.0014f, 0.0014f, Paint.Plain(Cream), 5, 4);
            foreach (float a in new[] { -32f }) m.Box(Around(a, 0.0735f, 0.108f), new Vector3(0.036f, 0.0022f, 0.058f), Paint.Plain(0xF2D25A, 0.3f), 0.0008f, Quaternion.Euler(0, 0, a) * Quaternion.Euler(-6, 9, 0)).Box(Around(a, 0.0755f, 0.108f), new Vector3(0.023f, 0.0022f, 0.006f), Paint.Plain(Red), 0, Quaternion.Euler(0, 0, a) * Quaternion.Euler(-6, 9 + 28, 0)).Box(Around(a, 0.0755f, 0.094f), new Vector3(0.024f, 0.0018f, 0.004f), Paint.Plain(Dark), 0, Quaternion.Euler(0, 0, a) * Quaternion.Euler(-6, 9, 0));
            return velvet;
        }

        public static Limb Arm(Transform parent)
        {
            return new Limb(Kit.Make("Upper arm", Sleeve(0, false), parent), Kit.Make("Forearm", Sleeve(0, true), parent), UpperArm, Forearm);
        }

        public static Limb Leg(Transform parent)
        {
            Paint cloth = Paint.Wool(0x3A3D49).Scaled(2);
            var thigh = new MeshBuilder();
            Padded(thigh, 0.092f, 0.07f, Thigh, 2, 0.004f, cloth);
            thigh.Ball(new Vector3(0, 0.03f, Thigh - 0.02f), new Vector3(0.058f, 0.05f, 0.075f), Paint.Plain(Dark, 0.4f), 3);
            var shin = new MeshBuilder();
            Padded(shin, 0.072f, 0.062f, Shin, 2, 0.005f, cloth);
            return new Limb(Kit.Make("Thigh", thigh.Build("Thigh"), parent), Kit.Make("Shin", shin.Build("Shin"), parent), Thigh, Shin);
        }

        /// <summary>A boot with its ankle at the origin, sole 0.1 below it and toes along Z.</summary>
        public static void Boot(MeshBuilder m)
        {
            Paint leather = Paint.Plain(Brown, 0.5f), rubber = Paint.Plain(Dark, 0.45f);
            m.Lathe(new Vector3(0, -0.06f, -0.01f), new[] { new Vector2(0.03f, 0), new Vector2(0.062f, 0.02f), new Vector2(0.064f, 0.08f), new Vector2(0.07f, 0.16f), new Vector2(0.066f, 0.175f), new Vector2(0.05f, 0.17f) }, leather, 22);
            m.Ball(new Vector3(0, -0.045f, 0.08f), new Vector3(0.056f, 0.046f, 0.105f), leather, 3);
            m.Ball(new Vector3(0, -0.052f, 0.135f), new Vector3(0.058f, 0.046f, 0.062f), Paint.Plain(Orange, 0.5f), 3);
            // Fur collar.
            m.Lathe(new Vector3(0, 0.085f, -0.01f), new[] { new Vector2(0.055f, 0), new Vector2(0.083f, 0.008f), new Vector2(0.09f, 0.028f), new Vector2(0.082f, 0.05f), new Vector2(0.055f, 0.055f) }, Paint.Wool(Cream).Scaled(4), 22);
            m.Box(new Vector3(0, -0.09f, 0.06f), new Vector3(0.118f, 0.03f, 0.275f), rubber, 0.013f);
            for (int i = 0; i < 6; i++) m.Box(new Vector3(0, -0.106f, -0.055f + i * 0.046f), new Vector3(0.112f, 0.018f, 0.026f), rubber, 0.005f);
            for (int i = 0; i < 4; i++)
            {
                float y = 0.052f - i * 0.022f, z = 0.052f + i * 0.02f;
                m.Tube(new[] { new Vector3(-0.026f, y, z - 0.008f), new Vector3(0, y + 0.01f, z + 0.005f), new Vector3(0.026f, y, z - 0.008f) }, 0.0042f, 0.0042f, Paint.Plain(Cream, 0.2f), 6, 3);
            }
            // The company badge, on the sole as well: visible with every kick.
            m.Cylinder(new Vector3(0, -0.115f, 0.075f), 0.032f, 0.032f, 0.008f, Paint.Enamel(Gold), 20);
        }

        static readonly Mesh[] torsos = new Mesh[Wardrobe.Count(Look.Sleeves)];

        /// <summary>The coat that belongs to the sleeves, standing on the hips at the origin. The neck is 0.62 above.</summary>
        public static Mesh Torso(int choice)
        {
            if (torsos[choice] != null) return torsos[choice];
            Paint cloth = new[] { Paint.Plain(Coat, 0.32f), Paint.Wool(0xC2333C).Scaled(3), Paint.Plaid(0xA8242C).Scaled(2), Paint.Plain(0xE9EEF6, 0.35f), Paint.Wool(0x1F4A38).Scaled(3), Paint.Plain(0xB81E28, 0.22f) }[choice];
            var p = new Vector2[23];
            for (int i = 0; i < p.Length; i++)
            {
                float t = i / 22f;
                p[i] = new Vector2((0.17f + 0.045f * Mathf.Sin(t * 2.7f)) * Mathf.Sqrt(Mathf.Clamp01((1 - t) * 4)) + (i % 4 == 2 ? 0.012f : i % 4 == 0 ? -0.006f : 0.006f) * (choice == 0 ? 1 : 0.4f), t * 0.58f - 0.06f);
            }
            p[0].x = 0.02f;
            p[p.Length - 1].x = 0;
            var m = new MeshBuilder();
            m.Lathe(Vector3.zero, p, cloth, 28);
            m.Cylinder(new Vector3(0, 0.02f, 0), 0.212f, 0.212f, 0.045f, Paint.Plain(Dark, 0.4f), 28, null, 0.01f);
            m.Box(new Vector3(0, 0.043f, 0.212f), new Vector3(0.07f, 0.055f, 0.02f), Paint.Enamel(Gold), 0.006f);
            for (int i = 0; i < 9; i++)
            {
                Vector3 at = new Vector3(0, 0.1f + i * 0.036f, 0.218f - i * i * 0.0006f);
                // A zip, buttons, a tie, lights or fur.
                if (choice == 0) m.Box(at, new Vector3(0.017f, 0.022f, 0.012f), Paint.Steel(), 0.003f);
                else if (choice == 3) m.Box(at, new Vector3(0.05f - i * 0.003f, 0.038f, 0.012f), Paint.Plain(i % 2 == 0 ? 0xB3262E : 0x2A3A63, 0.4f), 0.003f);
                else if (choice == 4) m.Ball(at + new Vector3(0.05f * Mathf.Sin(i * 2), 0, 0), 0.011f, Paint.Light(Bulbs[i % 4], 3), 2);
                else if (choice == 5) m.Ball(at, new Vector3(0.034f, 0.027f, 0.022f), Paint.Wool(0xF4F1EA).Scaled(4), 2, 0.14f, 6);
                else if (choice == 1) m.Box(at, new Vector3(0.3f - i * 0.012f, 0.012f, 0.012f), Paint.Wool(i % 2 == 0 ? 0xE7D9B8 : 0x2F7A55).Scaled(3), 0.004f);
                else if (i % 2 == 0) m.Cylinder(at, 0.012f, 0.011f, 0.008f, Paint.Plain(0x5A3A22, 0.7f), 14, Quaternion.Euler(90, 0, 0));
            }
            return torsos[choice] = m.Build("Coat");
        }

        /// <summary>Head and bobble hat. Only their shadow is ever seen.</summary>
        public static Mesh Head()
        {
            var m = new MeshBuilder();
            m.Ball(Vector3.zero, new Vector3(0.1f, 0.13f, 0.11f), Paint.Plain(Cream), 2);
            m.Ball(new Vector3(0, 0.07f, 0), new Vector3(0.125f, 0.11f, 0.13f), Paint.Wool(Orange), 2);
            m.Ball(new Vector3(0, 0.2f, 0), 0.05f, Paint.Wool(Cream), 2);
            return m.Build("Head");
        }
    }
}
