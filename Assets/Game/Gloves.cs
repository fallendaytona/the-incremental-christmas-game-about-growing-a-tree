using UnityEngine;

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
        const int Red = 0xB3262E, Rubber = 0x2C2E36, Cream = 0xE7D9B8, Gold = 0xD9A441, Green = 0x1F5A3A;

        /// <summary>The wrist. Things held in the hand are parented to it.</summary>
        public readonly Transform Root;

        readonly int side;
        readonly Transform skin;
        readonly Transform[] knuckles = new Transform[5], tips = new Transform[5];
        static readonly float[] Along = { -0.037f, -0.0125f, 0.0125f, 0.036f }, Long = { 0.95f, 1.07f, 1, 0.84f };

        Spring3 at;
        Quaternion turn = Quaternion.identity, shownTurn = Quaternion.identity;
        Vector3 spin, shownAt, shownVelocity;
        Spring index, fingers, thumb, spread, squash;
        float grip;
        bool held;

        static Mesh palmMesh, knuckleMesh, tipMesh;

        public Vector3 At { get { return shownAt; } }
        public Quaternion Turn { get { return shownTurn; } }

        /// <summary>Side is 1 for the right hand and -1 for the left.</summary>
        public Glove(Transform parent, int side)
        {
            this.side = side;
            if (palmMesh == null) Meshes();
            Root = Kit.Group(side > 0 ? "Right glove" : "Left glove", parent);
            skin = Kit.Make("Palm", palmMesh, Root);
            for (int i = 0; i < 5; i++)
            {
                bool isThumb = i == 4;
                float size = isThumb ? 1.12f : Long[i];
                knuckles[i] = Kit.Make("Finger", knuckleMesh, skin, isThumb ? new Vector3(-0.04f, -0.008f, 0.03f) : new Vector3(Along[i], 0, 0.094f - Mathf.Abs(i - 1.2f) * 0.004f));
                knuckles[i].localScale = new Vector3(isThumb ? 1.12f : 1, isThumb ? 1.12f : 1, size);
                tips[i] = Kit.Make("Finger tip", tipMesh, knuckles[i], new Vector3(0, 0, 0.042f));
            }
        }

        static void Meshes()
        {
            Paint wool = Paint.Wool(Red).Scaled(3), rubber = Paint.Plain(Rubber, 0.55f), knit = Paint.Wool(Cream).Scaled(3), thread = Paint.Plain(Cream, 0.2f);
            var m = new MeshBuilder();
            m.Box(new Vector3(0, 0.002f, 0.048f), new Vector3(0.102f, 0.046f, 0.108f), wool, 0.021f);
            m.Box(new Vector3(0, -0.013f, 0.05f), new Vector3(0.1f, 0.034f, 0.105f), rubber, 0.016f);
            // The ball of the thumb and four padded knuckles.
            m.Ball(new Vector3(-0.034f, -0.012f, 0.034f), new Vector3(0.023f, 0.021f, 0.036f), rubber, 2, 0, 1, Quaternion.Euler(0, -20, 0));
            for (int i = 0; i < 4; i++) m.Ball(new Vector3(Along[i], 0.012f, 0.089f), new Vector3(0.0125f, 0.0145f, 0.018f), Paint.Plain(Rubber, 0.4f), 2);
            // Three rows of stitches on the back.
            for (int row = -1; row <= 1; row++)
                for (int k = 0; k < 5; k++)
                {
                    float x = row * 0.0245f * (0.55f + k * 0.1f), z = 0.03f + k * 0.0095f;
                    if (row == 0 && k < 4) continue;
                    m.Tube(new[] { new Vector3(x, 0.0245f, z), new Vector3(x * 1.05f, 0.0262f, z + 0.003f), new Vector3(x * 1.1f, 0.0245f, z + 0.006f) }, 0.0014f, 0.0014f, thread, 5, 2);
                }
            // Company badge: a gold disc with a small tree.
            m.Cylinder(new Vector3(0, 0.0235f, 0.045f), 0.0165f, 0.0155f, 0.0055f, Paint.Enamel(Gold), 20);
            m.Cylinder(new Vector3(0, 0.0275f, 0.045f), 0.0125f, 0.0125f, 0.0022f, Paint.Plain(Cream, 0.5f), 20);
            for (int k = 0; k < 3; k++)
            {
                float w = 0.0085f - k * 0.002f, z = 0.0375f + k * 0.0048f;
                m.Slab(new Vector3(0, 0.0302f, 0), new[] { new Vector2(-w, z), new Vector2(0, z + 0.0075f), new Vector2(w, z) }, 0.002f, Paint.Plain(Green, 0.5f), 0, Quaternion.Euler(90, 0, 0));
            }
            // Ribbed knitted cuff.
            var ribs = new Vector2[17];
            for (int i = 0; i < ribs.Length; i++) ribs[i] = new Vector2(i == 0 || i == ribs.Length - 1 ? 0.028f : 0.0435f + (i % 2 == 0 ? 0.0042f : 0) - i * 0.0002f, i * 0.0048f);
            m.Lathe(new Vector3(0, 0, 0.012f), ribs, knit, 26, Quaternion.Euler(-90, 0, 0));
            palmMesh = m.Build("Glove palm");

            m = new MeshBuilder();
            m.Tube(new[] { Vector3.zero, new Vector3(0, 0, 0.022f), new Vector3(0, 0, 0.043f) }, 0.0158f, 0.0152f, wool, 12, 2);
            m.Ball(new Vector3(0, -0.0065f, 0.024f), new Vector3(0.0122f, 0.0115f, 0.019f), rubber, 2);
            knuckleMesh = m.Build("Glove finger");

            m = new MeshBuilder();
            m.Tube(new[] { Vector3.zero, new Vector3(0, 0, 0.01f), new Vector3(0, 0, 0.018f) }, 0.0152f, 0.0148f, wool, 12, 2);
            // Dipped in rubber, with a rolled edge.
            m.Lathe(new Vector3(0, 0, 0.014f), new[] { new Vector2(0.0145f, -0.002f), new Vector2(0.0166f, -0.001f), new Vector2(0.0172f, 0.0015f), new Vector2(0.0163f, 0.004f) }, rubber, 14, Quaternion.Euler(90, 0, 0));
            m.Tube(new[] { new Vector3(0, 0, 0.016f), new Vector3(0, 0, 0.026f), new Vector3(0, 0, 0.036f) }, 0.0158f, 0.0142f, rubber, 12, 2);
            tipMesh = m.Build("Glove finger tip");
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
                float c = i == 0 ? index.Value : fingers.Value + (i - 2) * 0.03f;
                knuckles[i].localRotation = Quaternion.Euler(c * 78, (i - 1.5f) * (3 + spread.Value * 9), 0);
                tips[i].localRotation = Quaternion.Euler(c * 98 + 4, 0, 0);
            }
            float t = thumb.Value;
            knuckles[4].localRotation = Quaternion.Euler(12 + t * 34, -52 + t * 46 - spread.Value * 10, 25);
            tips[4].localRotation = Quaternion.Euler(Mathf.Max(-14, t * 62), t * 12, 0);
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
    }

    /// <summary>The company work clothes: padded sleeves, coat, trousers and boots.</summary>
    public static class Clothes
    {
        const int Coat = 0x35497E, Dark = 0x23252C, Cream = 0xE7D9B8, Orange = 0xD9772B, Gold = 0xD9A441, Brown = 0x6A4630;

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

        static Mesh Sleeve(bool fore)
        {
            Paint cloth = Paint.Plain(Coat, 0.32f);
            var m = new MeshBuilder();
            if (fore)
            {
                Padded(m, 0.06f, 0.05f, Forearm - 0.02f, 4, 0.0075f, cloth);
                // Reflective band with a thin orange edge.
                m.Cylinder(new Vector3(0, 0, 0.1f), 0.0665f, 0.0655f, 0.026f, Paint.Light(0xD8DCE6, 0.16f), 22, AlongZ, 0.003f);
                m.Cylinder(new Vector3(0, 0, 0.094f), 0.0645f, 0.0645f, 0.038f, Paint.Plain(Orange, 0.3f), 22, AlongZ, 0.003f);
                m.Lathe(new Vector3(0, 0, Forearm - 0.045f), new[] { new Vector2(0.05f, 0), new Vector2(0.061f, 0.004f), new Vector2(0.063f, 0.014f), new Vector2(0.06f, 0.03f), new Vector2(0.05f, 0.034f), new Vector2(0.046f, 0.02f) }, Paint.Plain(Dark, 0.3f), 22, AlongZ);
            }
            else
            {
                Padded(m, 0.076f, 0.062f, UpperArm, 4, 0.0095f, cloth);
                // The shoulder, seen when the head turns to the side.
                m.Ball(new Vector3(0, 0, -0.005f), new Vector3(0.088f, 0.088f, 0.085f), cloth, 3);
            }
            return m.Build(fore ? "Lower sleeve" : "Upper sleeve");
        }

        public static Limb Arm(Transform parent)
        {
            return new Limb(Kit.Make("Upper arm", Sleeve(false), parent), Kit.Make("Forearm", Sleeve(true), parent), UpperArm, Forearm);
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
        public static Mesh Boot()
        {
            Paint leather = Paint.Plain(Brown, 0.5f), rubber = Paint.Plain(Dark, 0.45f);
            var m = new MeshBuilder();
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
            return m.Build("Boot");
        }

        /// <summary>The padded coat, standing on the hips at the origin. The neck is 0.62 above.</summary>
        public static Mesh Torso()
        {
            Paint cloth = Paint.Plain(Coat, 0.32f);
            var p = new Vector2[23];
            for (int i = 0; i < p.Length; i++)
            {
                float t = i / 22f;
                p[i] = new Vector2((0.17f + 0.045f * Mathf.Sin(t * 2.7f)) * Mathf.Sqrt(Mathf.Clamp01((1 - t) * 4)) + (i % 4 == 2 ? 0.012f : i % 4 == 0 ? -0.006f : 0.006f), t * 0.58f - 0.06f);
            }
            p[0].x = 0.02f;
            p[p.Length - 1].x = 0;
            var m = new MeshBuilder();
            m.Lathe(Vector3.zero, p, cloth, 28);
            m.Cylinder(new Vector3(0, 0.02f, 0), 0.212f, 0.212f, 0.045f, Paint.Plain(Dark, 0.4f), 28, null, 0.01f);
            m.Box(new Vector3(0, 0.043f, 0.212f), new Vector3(0.07f, 0.055f, 0.02f), Paint.Enamel(Gold), 0.006f);
            for (int i = 0; i < 9; i++) m.Box(new Vector3(0, 0.1f + i * 0.036f, 0.218f - i * i * 0.0006f), new Vector3(0.017f, 0.022f, 0.012f), Paint.Steel(), 0.003f);
            return m.Build("Coat");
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
