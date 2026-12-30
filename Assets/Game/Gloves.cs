using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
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

        /// <summary>While something is in the hands, fingers close only until they touch it. Everything with a collider counts; nothing else in the game has one.</summary>
        public bool Careful;

        /// <summary>Makes the solid parts of a thing touchable. Flames and glass are not solid.</summary>
        public static void Touchable(Transform thing)
        {
            foreach (MeshFilter f in thing.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null && f.sharedMesh.vertexCount > 0 && f.GetComponent<MeshRenderer>().sharedMaterial == Kit.Surface && f.GetComponent<MeshCollider>() == null) f.gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
        }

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
            if (Careful) { Physics.SyncTransforms(); Back(); }
            else away = 0;
            for (int i = 0; i < 5; i++)
            {
                // A claw is one piece: it points when the index finger does.
                float c = i == 4 ? thumb.Value : Mittens.Get(mittens).Claw ? Mathf.Min(index.Value, fingers.Value) : i == 0 ? index.Value : fingers.Value + (i - 2) * 0.03f;
                Bend(i, Careful ? Closed(i, c) : c);
            }
        }

        void Bend(int i, float c)
        {
            if (i == 4)
            {
                knuckles[4].localRotation = Quaternion.Euler(12 + c * 34, -52 + c * 46 - spread.Value * 10, 25);
                tips[4].localRotation = Quaternion.Euler(Mathf.Max(-14, c * 62), c * 12, 0);
                return;
            }
            knuckles[i].localRotation = Quaternion.Euler(c * 78, (i - 1.5f) * (3 + spread.Value * 9), 0);
            tips[i].localRotation = Quaternion.Euler(c * 98 + 4, 0, 0);
        }

        // ---- Touching ----

        const float Open = -0.25f, Step = 0.08f;

        bool Touches(int i, float c)
        {
            Bend(i, c);
            Vector3 root = knuckles[i].TransformPoint(0, 0, 0.012f), joint = tips[i].position, end = tips[i].TransformPoint(0, 0, 0.026f);
            float r = 0.0105f * Mittens.Get(mittens).Thick;
            return Physics.CheckCapsule(joint, end, r) || Physics.CheckCapsule(root, joint, r);
        }

        /// <summary>How far a finger gets on its way from open to where it wants to be.</summary>
        float Closed(int i, float wanted)
        {
            float free = float.NaN;
            for (float c = Mathf.Min(Open, wanted); ; c = Mathf.Min(c + Step, wanted))
            {
                if (!Touches(i, c)) free = c;
                else if (!float.IsNaN(free))
                {
                    // Between the last free place and this one.
                    float hit = c;
                    for (int k = 0; k < 3; k++) { float middle = (free + hit) / 2; if (Touches(i, middle)) hit = middle; else free = middle; }
                    return free;
                }
                if (c >= wanted) return float.IsNaN(free) ? wanted : free;
            }
        }

        /// <summary>Whether the palm or an outstretched finger is in something: in the thing it holds, or in anything else.</summary>
        bool Stuck(bool own)
        {
            float thick = Mittens.Get(mittens).Thick;
            for (int i = 0; i < 5; i++)
            {
                Vector3 from = i == 4 ? skin.TransformPoint(0, 0, 0.02f) : skin.TransformPoint(Along[i], 0, 0.1f), to = i == 4 ? skin.TransformPoint(0, 0, 0.085f) : skin.TransformPoint(Along[i], 0.008f, 0.155f);
                int found = Physics.OverlapCapsuleNonAlloc(from, to, i == 4 ? 0.022f : 0.0105f * thick, touched);
                for (int k = 0; k < found; k++) if (touched[k].transform.IsChildOf(Root) == own) return true;
            }
            return false;
        }

        /// <summary>Moves a thing that was just put into this hand out of the palm, until it only lies against it.</summary>
        public void Fit(Transform thing)
        {
            skin.localScale = new Vector3(side, 1, 1);
            for (int k = 0; k < 14; k++)
            {
                Physics.SyncTransforms();
                if (!Stuck(true)) return;
                thing.localPosition += Vector3.down * 0.0035f;
            }
        }

        /// <summary>A hand that has got into something it does not hold itself is moved out again, backwards.</summary>
        void Back()
        {
            Vector3 at = Root.position, way = Root.up * 0.004f;
            int k = 0;
            for (; k < 16 && Stuck(false); k++) { Root.position += way; Physics.SyncTransforms(); }
            // Out at once, in again gently.
            away = Mathf.Max(k, away - 0.4f);
            Root.position = at + way * away;
            Physics.SyncTransforms();
        }

        float away;

#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
        /// <summary>For the checks: how many fingers, and whether the palm, are in something right now.</summary>
        public string DebugInside()
        {
            if (!Root.gameObject.activeInHierarchy) return "";
            Physics.SyncTransforms();
            string all = "";
            float r = 0.007f * Mittens.Get(mittens).Thick;
            for (int i = 0; i < 5; i++)
            {
                Vector3 joint = tips[i].position;
                if (Physics.CheckCapsule(joint, tips[i].TransformPoint(0, 0, 0.026f), r) || Physics.CheckCapsule(knuckles[i].TransformPoint(0, 0, 0.012f), joint, r)) all += i;
            }
            if (Physics.CheckCapsule(skin.TransformPoint(0, 0, 0.02f), skin.TransformPoint(0, 0, 0.09f), 0.012f)) all += "P";
            return all;
        }
#endif

        static readonly Collider[] touched = new Collider[16];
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
        static readonly int[] Sides = { -1, 1 }, Yarn = { 0x8F5AA0, 0xE2A53A, 0x3A8A86, 0xD9708A };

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

        /// <summary>A knitted cuff that ends well inside the sleeve.</summary>
        static void Cuff(MeshBuilder m, Paint knit, float r = 0.0435f) { Garment.Ribbed(m, -0.072f, 0.014f, r, i => knit, 26, 0.0026f, 0.009f); }

        /// <summary>A hand without its fingers: they flow out of it, and so does the ball of the thumb. The palm is a little hollow.</summary>
        static float Hand(Vector3 p)
        {
            float x = p.x / Mathf.Lerp(0.8f, 1, Mathf.InverseLerp(-0.015f, 0.065f, p.z));
            float d = Form.Block(V(x, p.y - 0.001f, p.z - 0.046f), V(0.051f, 0.0215f, 0.05f), 0.0205f);
            d = Form.Join(d, Form.Capsule(p, V(0, 0, -0.025f), V(0, 0, 0.012f), 0.036f, 0.034f), 0.02f);
            for (int i = 0; i < 4; i++) d = Form.Join(d, Form.Capsule(p, V(Glove.Along[i] * 0.85f, 0.003f, 0.055f), V(Glove.Along[i], 0, 0.094f - Mathf.Abs(i - 1.2f) * 0.004f), 0.0175f, 0.0158f), 0.006f);
            d = Form.Cut(d, 0.062f - (p - V(0.004f, -0.0785f, 0.055f)).magnitude, 0.014f);
            return Form.Join(d, Form.Capsule(p, V(-0.016f, -0.007f, 0.002f), V(-0.04f, -0.008f, 0.03f), 0.021f, 0.0177f), 0.016f);
        }

        /// <summary>Half a finger along Z, with the small folds that cloth gets at the joint.</summary>
        static float Digit(Vector3 p, float r0, float r1, float length, float joint)
        {
            float fold = Mathf.Exp(-Mathf.Pow((p.z - joint) / 0.009f, 2)) * Mathf.Cos((p.z - joint) * 1150) * 0.0007f;
            return Form.Capsule(p, Vector3.zero, V(0, 0, length), r0, r1) + fold;
        }

        static void Skin(MeshBuilder m, System.Func<Vector3, float> shape, System.Func<Vector3, Paint> paint) { m.Sculpt(V(-0.082f, -0.052f, -0.07f), V(0.075f, 0.052f, 0.13f), 0.0031f, shape, paint); }
        static void Joint(MeshBuilder m, System.Func<Vector3, float> shape, System.Func<Vector3, Paint> paint) { m.Sculpt(V(-0.029f, -0.029f, -0.029f), V(0.029f, 0.029f, 0.072f), 0.0026f, shape, paint); }

        /// <summary>0 in the seams of a diamond quilt, 1 between them.</summary>
        static float Quilt(float a, float b, float size) { return Mathf.Clamp01(3 * Mathf.Min(Mathf.Abs(Mathf.Sin((a + b) * Mathf.PI / size)), Mathf.Abs(Mathf.Sin((a - b) * Mathf.PI / size)))); }

        static void Ring(MeshBuilder m, float at, float r, float wide, Paint paint) { m.Lathe(V(0, 0, at), new[] { P(r * 0.8f, 0), P(r * 0.97f, 0), P(r, wide * 0.25f), P(r, wide * 0.75f), P(r * 0.97f, wide), P(r * 0.8f, wide) }, paint, 14, AlongZ); }

        public static void Badge(MeshBuilder m)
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
            Paint rubber = Paint.Plain(Rubber, 0.45f), wool = Paint.Knit(Red).Lengthwise();
            float[] along = Glove.Along;
            switch (choice)
            {
                case Grandma:
                    // Thick rows in whatever wool was left over, with a zigzag in the next colour.
                    Skin(m, p => Hand(p) - 0.0035f - 0.003f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin((p.z + 0.012f) / 0.0265f * Mathf.PI))), p =>
                    {
                        float row = (p.z + 0.012f) / 0.0265f, zigzag = Mathf.Abs(Mathf.Repeat(p.x / 0.0145f, 1) - 0.5f) + 0.25f;
                        int i = Mathf.FloorToInt(row);
                        return Paint.Knit(Yarn[(i + 4 + (Mathf.Abs(Mathf.Repeat(row, 1) - zigzag) < 0.13f ? 1 : 0)) % 4]).Lengthwise().Scaled(0.8f);
                    });
                    Cuff(m, Paint.Knit(Yarn[2]).Lengthwise(), 0.047f);
                    // Pompoms on a string, and one end that will undo everything.
                    m.Tube(new[] { V(0.012f, 0.05f, -0.022f), V(0.026f, 0.057f, -0.006f), V(0.034f, 0.047f, 0.012f) }, 0.002f, 0.002f, Paint.Wool(Cream).Scaled(5), 6, 4).Ball(V(0.036f, 0.044f, 0.02f), 0.0155f, Paint.Wool(0xF4EFE4).Scaled(6), 3, 0.16f, 9);
                    m.Tube(new[] { V(-0.012f, 0.05f, -0.022f), V(-0.022f, 0.055f, -0.01f), V(-0.024f, 0.046f, 0.004f) }, 0.002f, 0.002f, Paint.Wool(Cream).Scaled(5), 6, 4).Ball(V(-0.024f, 0.042f, 0.011f), 0.0135f, Paint.Wool(Yarn[3]).Scaled(6), 3, 0.16f, 9);
                    m.Tube(new[] { V(0.046f, 0, -0.045f), V(0.066f, -0.01f, -0.035f), V(0.058f, -0.03f, -0.028f), V(0.07f, -0.05f, -0.036f), V(0.06f, -0.07f, -0.03f) }, 0.0018f, 0.0018f, Paint.Wool(Yarn[2]).Scaled(5), 5, 5);
                    break;
                case Oven:
                    Paint quilt = Paint.Twill(0x7FB4D2, 0.1f), piping = Paint.Twill(0xE27A34, 0.25f), pad = Paint.Steel(0xAEB6C4);
                    Skin(m, p => Hand(p) - 0.0045f - 0.0026f * Quilt(p.x, p.z, 0.031f), p => quilt);
                    Skin(m, p => Form.Cut(Hand(p) - 0.0066f, p.y + 0.004f, 0.003f), p => pad);
                    m.Lathe(V(0, 0, 0.014f), new[] { P(0.04f, 0), P(0.052f, 0.006f), P(0.055f, 0.04f), P(0.062f, 0.075f), P(0.055f, 0.078f), P(0.045f, 0.06f) }, quilt, 28, Back);
                    Ring(m, -0.068f, 0.0655f, 0.012f, piping);
                    m.Tube(new[] { V(0.05f, 0.036f, -0.05f), V(0.064f, 0.06f, -0.06f), V(0.076f, 0.05f, -0.048f), V(0.054f, 0.032f, -0.046f) }, 0.0034f, 0.0034f, piping, 6, 5);
                    break;
                case Boxing:
                    Paint leather = Paint.Plain(0xB81C28, 0.78f), white = Paint.Plain(0xF1EDE4, 0.45f);
                    Skin(m, p => Form.Join(Form.Egg(p - V(0, -0.006f, 0.054f), V(0.069f, 0.044f, 0.074f)), Form.Capsule(p, V(-0.022f, -0.008f, 0.014f), V(-0.042f, -0.01f, 0.036f), 0.028f, 0.0265f), 0.012f)
                        + 0.0016f * Mathf.Exp(-Mathf.Pow((p.x + 0.024f - p.z * 0.2f) / 0.002f, 2)), p => leather);
                    m.Lathe(V(0, -0.002f, 0.008f), new[] { P(0.045f, 0), P(0.054f, 0.004f), P(0.056f, 0.02f), P(0.057f, 0.062f), P(0.053f, 0.07f), P(0.04f, 0.066f) }, white, 28, Back);
                    foreach (float z in new[] { -0.004f, -0.06f }) Ring(m, z, 0.0585f, 0.0075f, Paint.Plain(Gold, 0.6f));
                    for (int i = 0; i < 4; i++) foreach (int s in Sides) m.Tube(new[] { V(-s * 0.012f, 0.0535f, -0.049f + i * 0.012f), V(0, 0.057f, -0.043f + i * 0.012f), V(s * 0.012f, 0.0535f, -0.037f + i * 0.012f) }, 0.0022f, 0.0022f, Paint.Plain(Rubber, 0.4f), 5, 3);
                    foreach (int s in Sides) m.Tube(new[] { V(0, 0.056f, 0f), V(s * 0.016f, 0.062f, 0.006f), V(s * 0.019f, 0.05f, 0.017f), V(s * 0.003f, 0.054f, 0.003f) }, 0.0022f, 0.0022f, Paint.Plain(Rubber, 0.4f), 5, 4);
                    m.Slab(V(0, 0.0385f, 0.058f), Models.Star5(0.0165f, 0.0075f), 0.004f, Paint.Enamel(Gold), 0.001f, AlongZ);
                    break;
                case Skeleton:
                    Paint black = Paint.Knit(0x1C1D25).Lengthwise(), bone = Paint.Light(0xE9E2C4, 0.42f);
                    Skin(m, Hand, p => black);
                    for (int i = 0; i < 4; i++) m.Tube(new[] { V(along[i] * 0.6f, 0.0215f, 0.026f), V(along[i] * 0.82f, 0.0235f, 0.055f), V(along[i], 0.0195f, 0.087f) }, 0.0045f, 0.0045f, bone, 8, 4).Ball(V(along[i], 0.0185f, 0.0875f), V(0.0075f, 0.0065f, 0.0065f), bone, 2).Ball(V(along[i] * 0.6f, 0.0215f, 0.0265f), V(0.0068f, 0.006f, 0.0062f), bone, 2);
                    m.Tube(new[] { V(-0.022f, 0.0165f, 0.02f), V(-0.04f, 0.012f, 0.032f) }, 0.0045f, 0.0045f, bone, 8, 2);
                    for (int i = 0; i < 6; i++) m.Ball(V(-0.018f + i % 3 * 0.018f, 0.0225f - i / 3 * 0.001f, 0.0135f - i / 3 * 0.0115f), V(0.008f, 0.0062f, 0.0058f), bone, 2);
                    Cuff(m, black);
                    foreach (int s in Sides) m.Tube(new[] { V(s * 0.013f, 0.0425f, -0.006f), V(s * 0.0145f, 0.0445f, -0.035f), V(s * 0.013f, 0.0425f, -0.061f) }, 0.0062f, 0.0062f, bone, 8, 4).Ball(V(s * 0.013f, 0.0425f, -0.006f), 0.0085f, bone, 2);
                    break;
                case Candy:
                    // One twist from the wrist to the knuckles.
                    Skin(m, Hand, p => Sugar(true));
                    Skin(m, p => Stripe(Hand(p), p, 0.0376f), p => Sugar(false));
                    m.Cloth(-0.072f, 0.012f, (a, t) => (0.0455f - 0.008f * Mathf.Clamp01(1 - t * 2.2f)) * (0.95f + 0.05f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin(t * 7 * Mathf.PI)))), (k, i) => Sugar(i / 6 % 2 == 0), 40, 42);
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
                    Paint gold = Paint.Steel(0xF2C14A), old = Paint.Steel(0xA87A24), ermine = Paint.Plain(0xF4F1EA, 0.1f);
                    Skin(m, Hand, p => gold);
                    for (int i = 0; i < 4; i++) m.Ball(V(along[i], 0.012f, 0.089f), V(0.0128f, 0.0148f, 0.0175f), gold, 3);
                    m.Lathe(V(0, 0.021f, 0.046f), new[] { P(0.019f, 0), P(0.024f, 0.001f), P(0.0245f, 0.004f), P(0.019f, 0.005f), P(0, 0.003f) }, old, 28);
                    // Two hands that shake on it, and a ruby for the lawyer.
                    foreach (int s in Sides) { m.Tube(new[] { V(s * 0.0175f, 0.0275f, 0.0405f), V(s * 0.0055f, 0.0292f, 0.0465f) }, 0.0052f, 0.0062f, gold, 10, 2); for (int k = 0; k < 3; k++) m.Tube(new[] { V(s * 0.003f, 0.0335f, 0.0425f + k * 0.0038f), V(s * -0.006f, 0.034f, 0.0437f + k * 0.0038f) }, 0.0021f, 0.0019f, old, 6, 1); }
                    m.Ball(V(0, 0.0245f, 0.0775f), V(0.0075f, 0.0065f, 0.0055f), Paint.Plain(0xC8143C, 0.97f), 1);
                    foreach (int s in Sides) m.Tube(new[] { V(s * 0.045f, 0.0215f, 0.012f), V(s * 0.032f, 0.0245f, 0.03f), V(s * 0.04f, 0.0225f, 0.05f), V(s * 0.03f, 0.0245f, 0.07f) }, 0.0018f, 0.0018f, old, 6, 5);
                    Garment.Fur(m, V(0, 0, -0.07f), 0.043f, 0.066f, ermine, AlongZ, 700, 0.017f);
                    for (int k = 0; k < 12; k++) { Quaternion q = Quaternion.Euler(0, 0, k * 97); float z = -0.055f + k % 3 * 0.017f; m.Tuft(q * V(0, 0.058f, z), q * V(0, 0.071f, z - 0.013f), 0.0045f, Paint.Plain(0x16161B, 0.1f)); }
                    break;
                default:
                    Paint thread = Paint.Plain(Cream, 0.2f);
                    Skin(m, p => Hand(p) - 0.0008f, p => wool);
                    // The palm is dipped in rubber, and so is each knuckle.
                    Skin(m, p => Form.Cut(Hand(p) - 0.0026f, Mathf.Max(p.y + 0.0045f + 0.002f * Mathf.Sin(p.x * 160 + p.z * 90), -0.004f - p.z), 0.0024f), p => rubber);
                    Skin(m, p =>
                    {
                        float near = 1;
                        for (int i = 0; i < 4; i++) near = Mathf.Min(near, Form.Egg(p - V(along[i], 0.0145f, 0.0845f - Mathf.Abs(i - 1.2f) * 0.004f), V(0.0112f, 0.013f, 0.0185f)));
                        return Form.Cut(Hand(p) - 0.0044f, near, 0.0042f);
                    }, p => Paint.Plain(0x454A58, 0.4f));
                    // Three rows of stitches on the back.
                    for (int row = -1; row <= 1; row++)
                        for (int k = 0; k < 5; k++)
                        {
                            float x = row * 0.0245f * (0.55f + k * 0.1f), z = 0.03f + k * 0.0095f;
                            if (row == 0 && k < 4) continue;
                            m.Tube(new[] { V(x, 0.0245f, z), V(x * 1.05f, 0.0262f, z + 0.003f), V(x * 1.1f, 0.0245f, z + 0.006f) }, 0.0014f, 0.0014f, thread, 5, 2);
                        }
                    Badge(m);
                    Cuff(m, Paint.Knit(Cream).Lengthwise());
                    break;
            }
        }

        static float Twist(Vector3 p, float turn) { return Mathf.Atan2(p.x, p.y) / (2 * Mathf.PI) * (turn < 0.03f ? 1 : 0) + (p.z + (turn < 0.03f ? 0 : p.x * 0.45f)) / turn; }
        static float Stripe(float d, Vector3 p, float turn) { return Form.Cut(d - 0.0014f, (Mathf.Abs(Mathf.Repeat(Twist(p, turn), 1) - 0.5f) - 0.25f) * turn, 0.0022f); }
        static Paint Sugar(bool red) { return Paint.Plain(red ? 0xC8202E : 0xF7F1E8, 0.88f); }

        /// <summary>The lower half of a finger, 0.042 long.</summary>
        static void Finger(MeshBuilder m, int choice, bool thumb)
        {
            switch (choice)
            {
                case Grandma:
                    Joint(m, p => Digit(p, 0.0178f, 0.0172f, 0.043f, 0.042f) - 0.0022f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin(p.z / 0.0143f * Mathf.PI))), p => Paint.Knit(Yarn[(int)Mathf.Clamp(p.z / 0.0143f, 0, 2)]).Lengthwise());
                    break;
                case Oven:
                    Joint(m, p => Digit(p, 0.0205f, 0.0205f, 0.043f, 0.042f) - 0.0012f * Quilt(p.x, p.z, 0.031f), p => Paint.Twill(0x7FB4D2, 0.1f));
                    Joint(m, p => Form.Cut(Digit(p, 0.0205f, 0.0205f, 0.043f, 0.042f) - 0.0028f, p.y + 0.004f, 0.003f), p => Paint.Steel(0xAEB6C4));
                    break;
                case Boxing: m.Ball(V(0, -0.001f, 0.02f), thumb ? V(0.0245f, 0.0235f, 0.034f) : V(0.026f, 0.0275f, 0.034f), Paint.Plain(0xB81C28, 0.78f), 3); break;
                case Skeleton:
                    Joint(m, p => Digit(p, 0.0158f, 0.0152f, 0.043f, 0.042f), p => Paint.Knit(0x1C1D25).Lengthwise());
                    Bone(m, 0.005f, 0.036f);
                    break;
                case Candy: Joint(m, p => Form.Capsule(p, Vector3.zero, V(0, 0, 0.043f), 0.0155f, 0.015f), p => Sugar(true)); Joint(m, p => Stripe(Form.Capsule(p, Vector3.zero, V(0, 0, 0.043f), 0.0155f, 0.015f), p, 0.025f), p => Sugar(false)); break;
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
                    Joint(m, p => Form.Capsule(p, Vector3.zero, V(0, 0, 0.043f), 0.0156f, 0.015f), p => Paint.Steel(0xF2C14A));
                    Ring(m, 0.018f, 0.0172f, 0.008f, Paint.Steel(0xA87A24));
                    break;
                default:
                    Joint(m, p => Digit(p, 0.0162f, 0.0155f, 0.043f, 0.042f), p => Paint.Knit(Red).Lengthwise());
                    Joint(m, p => Form.Cut(Digit(p, 0.0162f, 0.0155f, 0.043f, 0.042f) - 0.0017f, Form.Egg(p - V(0, -0.014f, 0.023f), V(0.0165f, 0.0095f, 0.015f)), 0.0022f), p => Paint.Plain(Rubber, 0.45f));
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
            switch (choice)
            {
                case Grandma:
                    Joint(m, p => Digit(p, 0.0172f, 0.0165f, 0.034f, 0) - 0.0022f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin(p.z / 0.0143f * Mathf.PI))), p => Paint.Knit(Yarn[p.z < 0.0143f ? 3 : 1]).Lengthwise());
                    break;
                case Oven:
                    Joint(m, p => Digit(p, 0.0205f, 0.0185f, 0.034f, 0) - 0.0012f * Quilt(p.x, p.z, 0.031f), p => Paint.Twill(0x7FB4D2, 0.1f));
                    Joint(m, p => Form.Cut(Digit(p, 0.0205f, 0.0185f, 0.034f, 0) - 0.0028f, p.y + 0.004f, 0.003f), p => Paint.Steel(0xAEB6C4));
                    break;
                case Boxing: m.Ball(V(0, -0.001f, 0.014f), thumb ? V(0.024f, 0.023f, 0.03f) : V(0.0275f, 0.029f, 0.031f), Paint.Plain(0xB81C28, 0.78f), 3); break;
                case Skeleton:
                    Joint(m, p => Digit(p, 0.0152f, 0.0138f, 0.034f, 0), p => Paint.Knit(0x1C1D25).Lengthwise());
                    Bone(m, 0.004f, 0.026f);
                    m.Ball(V(0, 0.0105f, 0.038f), V(0.0058f, 0.0055f, 0.0075f), Paint.Light(0xE9E2C4, 0.42f), 2);
                    break;
                case Candy:
                    Joint(m, p => Form.Capsule(p, Vector3.zero, V(0, 0, 0.034f), 0.015f, 0.0138f), p => Sugar(true));
                    Joint(m, p => Stripe(Form.Capsule(p, Vector3.zero, V(0, 0, 0.034f), 0.015f, 0.0138f), p + V(0, 0, 0.042f), 0.025f), p => Sugar(false));
                    break;
                case Lobster:
                    Pincer(m, 0.4f, 1, thumb);
                    break;
                case Golden:
                    Joint(m, p => Form.Capsule(p, Vector3.zero, V(0, 0, 0.034f), 0.015f, 0.0142f), p => Paint.Steel(0xF2C14A));
                    m.Ball(V(0, 0.0095f, 0.034f), V(0.0085f, 0.0062f, 0.0105f), Paint.Steel(0xF9E3A0), 2);
                    break;
                default:
                    Joint(m, p => Digit(p, 0.0155f, 0.0145f, 0.034f, 0), p => Paint.Knit(Red).Lengthwise());
                    // Dipped in rubber, not quite straight, with grooves for the grip.
                    Joint(m, p => Form.Cut(Digit(p, 0.0155f, 0.0148f, 0.034f, 0) - 0.0018f + (p.y < -0.005f ? 0.0006f * Mathf.Max(0, Mathf.Sin(p.z * 1500)) : 0), 0.0115f + 0.0013f * Mathf.Sin(p.x * 260) - 0.25f * p.y - p.z, 0.0024f), p => Paint.Plain(Rubber, 0.45f));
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

        /// <summary>Rounds off an end: the share of the radius that is left, some way from it.</summary>
        static float End(float gap, float round) { float a = 1 - Mathf.Clamp01(gap / round); return Mathf.Sqrt(Mathf.Max(0, 1 - a * a)); }

        /// <summary>Cloth around half a limb of a length, with rounded ends that overlap in the joint. It hangs a little uneven and folds up where the joint bends, most on the inside.</summary>
        static Garment Tube(float from, float to, float length, bool lower, System.Func<float, float, float> extra, float loose = 1)
        {
            float low = lower ? -to * 0.75f : -from, high = lower ? length : length + to * 0.5f;
            return new Garment(low, high, (a, z) =>
            {
                float c = Mathf.Cos(a * Mathf.Deg2Rad), n = Mathf.Sin(a * Mathf.Deg2Rad), gap = (lower ? z : z - length) / from, uneven = MeshBuilder.Noise(new Vector3(n * 1.3f, c * 1.3f, z * 13 + (lower ? 3 : 9)));
                float folds = Mathf.Exp(-gap * gap * 0.8f) * (0.65f - 0.35f * c) * Mathf.Sin(z * 210 + 2.2f * uneven + n) * 0.034f * from;
                float size = Mathf.Lerp(from, to, z / length) + folds * loose + uneven * 0.03f * from * loose + extra(a, z);
                if (lower) size *= 1 - 0.2f * Kit.Smooth(Mathf.InverseLerp(length - 0.05f, length - 0.034f, z)) * (from < 0.065f ? 1 : 0);
                return size * End(z - low, lower ? to * 0.75f : from) * (lower ? 1 : End(high - z, to * 0.5f));
            });
        }

        /// <summary>Padded channels, gathered where they are stitched.</summary>
        static float Puff(float a, float z, float wide, float high)
        {
            float t = Mathf.Repeat(z / wide, 1), row = Mathf.Floor(z / wide), up = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * Mathf.PI)), 0.55f);
            return high * (up - 0.35f) + high * 0.16f * Mathf.Sin(a * Mathf.Deg2Rad * 19 + row * 2.1f) * (1 - up) + high * 0.12f * Mathf.Sin(a * Mathf.Deg2Rad * 7 + row * 4);
        }

        static readonly Mesh[,] sleeves = new Mesh[Wardrobe.Count(Look.Sleeves), 2];
        static readonly int[] Bulbs = { 0xFF5A3C, 0xFFC24A, 0x5FD08A, 0x63B8FF };

        /// <summary>One of the sleeves in the wardrobe, above or below the elbow.</summary>
        public static Mesh Sleeve(int choice, bool fore)
        {
            Mesh done = sleeves[choice, fore ? 1 : 0];
            if (done != null) return done;
            var m = new MeshBuilder();
            float from = fore ? 0.06f : 0.079f, to = fore ? 0.05f : 0.062f, length = fore ? Forearm - 0.02f : UpperArm;
            switch (choice)
            {
                case 1: Jumper(m, from, to, length, fore); break;
                case 2: Lumberjack(m, from, to, length, fore); break;
                case 3: Shirt(m, from, to, length, fore); break;
                case 4: Lights(m, from, to, length, fore); break;
                case 5: Santa(m, from, to, length, fore); break;
                default: Coated(m, from, to, length, fore); break;
            }
            return sleeves[choice, fore ? 1 : 0] = m.Build(fore ? "Lower sleeve" : "Upper sleeve");
        }

        /// <summary>A band around the sleeve, some way along it and a little wider than the cloth.</summary>
        static void Band(MeshBuilder m, float at, float radius, float wide, Paint paint, float edge = 0.003f) { m.Cylinder(new Vector3(0, 0, at), radius, radius, wide, paint, 24, AlongZ, edge); }

        static Vector3 Around(float degrees, float radius, float along) { return Quaternion.Euler(0, 0, degrees) * new Vector3(0, radius, 0) + new Vector3(0, 0, along); }

        static float ZOf(int row, int rows, float low, float high) { return Mathf.Lerp(low, high, (row + 0.5f) / rows); }

        const float Channel = 0.062f;
        static readonly Paint Shell = Paint.Twill(Coat, 0.42f), Yoke = Paint.Twill(0x2B3862, 0.3f), Knitted = Paint.Knit(Dark).Lengthwise(), Piping = Paint.Twill(Orange, 0.35f), Thread = Paint.Plain(Cream, 0.2f);

        static void Coated(MeshBuilder m, float from, float to, float length, bool fore)
        {
            Garment g = Tube(from, to, length, fore, (a, z) => Puff(a, z, Channel, fore ? 0.0085f : 0.0105f), 0.6f);
            // The rows follow the channels, so the shoulder can have its own colour.
            g.Sew(m, (k, i) => !fore && i < 10 ? Yoke : Shell, 76, fore ? 44 : 50);
            if (!fore)
            {
                g.Cord(m, 0, 0, 360, 0, 0.0042f, Piping, 114);
                // The cap is sewn from eight pieces.
                for (int k = 0; k < 8; k++) g.Stitches(m, k * 45, -0.074f, k * 45, -0.004f, Thread);
                // The company badge, embroidered at great expense.
                m.At(g.On(0, 0.031f) - g.Flat(0, 0.031f) * new Vector3(0, 0.0265f, 0.0495f), g.Flat(0, 0.031f), 1.1f);
                Mittens.Badge(m);
                m.At();
                return;
            }
            var band = new Garment(0.088f, 0.132f, (a, z) => 0.0655f + 0.0012f * Mathf.Sin(a * Mathf.Deg2Rad * 5 + z * 90) - 0.02f * (1 - End(Mathf.Min(z - 0.088f, 0.132f - z), 0.004f)));
            band.Sew(m, (k, i) => i < 3 || i > 10 ? Piping : Paint.Light(0xD8DCE6, 0.16f), 40, 14);
            foreach (float z in new[] { 0.095f, 0.125f }) for (int k = 0; k < 12; k++) band.Stitches(m, k * 30, z, k * 30 + 30, z, Thread);
            Garment.Ribbed(m, Forearm - 0.052f, Forearm - 0.008f, 0.0545f, i => Knitted, 30, 0.003f);
        }

        /// <summary>From the shoulder to the hand: r red, w cream, g green, y yellow.</summary>
        static readonly string[] FairIsle =
        {
            "rrrrrrrrrrrr", "rwrrrwrrrwrr", "rrrrrrrrrrrr", "wwwwwwwwwwww", "wwwgwwwwwgww", "wwgwgwwwgwgw", "wgwwwgwgwwwg", "gwwwwwgwwwww", "wwwwwwwwwwww", "yyyyyyyyyyyy", "rrrrrrrrrrrr",
            "rrrwrwrrwrwr", "rrrwrwrrwrwr", "rrrwrwrrwrwr", "rrrwwwwwwwrr", "rrrwwwwwwwrr", "rrrwwwwwwwrr", "wwwwrrrrrrwr", "rrwwrrrrrrrr", "rwwwrrrrrrrr", "wrwrwrrrrrrr", "rrrrrrrrrrrr",
            "yyyyyyyyyyyy", "wwwwwwwwwwww", "wwwrwwwwwrww", "wgggggwggggg", "wgggggwggggg", "wwgggwwwgggw", "wwgggwwwgggw", "wwwgwwwwwgww", "wwwywwwwwyww", "wwwwwwwwwwww", "yyyyyyyyyyyy"
        };

        static Paint Isle(int column, int row)
        {
            char c = FairIsle[(row % FairIsle.Length + FairIsle.Length) % FairIsle.Length][column % 12];
            return Paint.Knit(c == 'r' ? 0xC2333C : c == 'g' ? 0x2F7A55 : c == 'y' ? 0xE2A53A : 0xE7D9B8);
        }

        /// <summary>Knitted by somebody with strong feelings about reindeer.</summary>
        static void Jumper(MeshBuilder m, float from, float to, float length, bool fore)
        {
            Tube(from, to, length, fore, (a, z) => 0.005f).Sew(m, (k, i) => Isle(k, i + (fore ? 8 : 0)).Lengthwise(), 60, fore ? 46 : 58);
            for (int k = 0; k < 4; k++) m.Ball(Around(k * 90 + 25, from * 0.95f + 0.013f, length * 0.42f), 0.012f, Paint.Plain(k % 2 == 0 ? 0xE2A53A : 0xE7D9B8, 0.1f), 2, 0.12f, 9);
            if (!fore) return;
            Garment.Ribbed(m, Forearm - 0.062f, Forearm - 0.008f, 0.0565f, i => Paint.Knit(i / 3 % 2 == 0 ? 0xE2A53A : 0xC2333C).Lengthwise(), 28, 0.0032f);
            // Tinsel, because it was not enough.
            for (int k = 0; k < 90; k++) m.Tuft(Around(k * 27, 0.06f, 0.088f + k % 3 * 0.004f), Around(k * 27 + 8, 0.079f, 0.092f + (k * 7 % 5 - 2) * 0.006f), 0.0022f, Paint.Steel(k % 3 == 0 ? 0xE05A5A : 0xE0B050));
        }

        /// <summary>The colours of flannel, by column and row, 16 to a repeat.</summary>
        static Paint Flannel(int k, int i)
        {
            k %= 16; i %= 16;
            if (k == 11 || i == 11) return Paint.Twill(k == 11 && i == 11 ? 0xF0E2C0 : k < 5 || i < 5 ? 0x8E7F6C : 0xCFA98E, 0.08f);
            return Paint.Twill(k < 5 && i < 5 ? 0x1B1B21 : k < 5 || i < 5 ? 0x5E171D : 0xAE2630, 0.08f);
        }

        /// <summary>Checked flannel with the cuff rolled up, ready for a tree that must not be cut.</summary>
        static void Lumberjack(MeshBuilder m, float from, float to, float length, bool fore)
        {
            Garment g = Tube(from, to, length, fore, (a, z) => 0.003f, 1.35f).Sew(m, Flannel, 64, fore ? 52 : 66);
            // An elbow patch, worn out from leaning on things.
            if (!fore) { g.Patch(m, 0, UpperArm - 0.045f, 82, 0.088f, 0.0028f, Paint.Plain(0x7A4A2B, 0.4f), Thread); return; }
            // Rolled up twice. The inside is lined.
            foreach (int turn in new[] { 0, 1 })
            {
                float low = Forearm - 0.088f + turn * 0.021f, high = low + 0.036f, r = 0.066f - turn * 0.002f;
                new Garment(low, high, (a, z) => (r + 0.0016f * MeshBuilder.Noise(new Vector3(a * 0.03f, z * 40, turn * 5)) + 0.001f * Mathf.Sin(a * Mathf.Deg2Rad * 3 + turn)) * (0.9f + 0.1f * End(Mathf.Min(z - low, high - z), 0.011f))).Sew(m, (k, i) => Paint.Twill(0xB9B2A6, 0.1f), 48, 12);
            }
            m.Cylinder(Around(18, 0.0655f, Forearm - 0.06f), 0.0085f, 0.008f, 0.004f, Paint.Plain(0x5A3A22, 0.7f), 14, Quaternion.Euler(0, 0, 18));
        }

        /// <summary>White cotton, a gold cufflink, a watch that says it is late, and a stain that says why.</summary>
        static void Shirt(MeshBuilder m, float from, float to, float length, bool fore)
        {
            Paint cotton = Paint.Twill(0xE9EEF6, 0.3f), stripe = Paint.Twill(0x8FA9D6, 0.3f);
            Tube(from, to, length, fore, (a, z) => -0.001f, 1.5f).Sew(m, (k, i) => k % 5 == 0 ? stripe : cotton, 90, 40);
            if (!fore) return;
            var cuff = new Garment(Forearm - 0.076f, Forearm - 0.018f, (a, z) => 0.0615f - 0.008f * (1 - End(Mathf.Min(z - Forearm + 0.076f, Forearm - 0.018f - z), 0.005f)));
            cuff.Sew(m, (k, i) => Paint.Twill(0xF4F7FC, 0.45f), 44, 16);
            foreach (float z in new[] { Forearm - 0.07f, Forearm - 0.024f }) for (int k = 0; k < 12; k++) cuff.Stitches(m, k * 30, z, k * 30 + 30, z, Paint.Plain(0xB9C6DE, 0.3f));
            m.Cylinder(Around(38, 0.061f, Forearm - 0.05f), 0.0095f, 0.008f, 0.006f, Paint.Steel(0xE0B050), 16, Quaternion.Euler(0, 0, 38)).Ball(Around(38, 0.0675f, Forearm - 0.05f), 0.0045f, Paint.Plain(Red, 0.9f), 1);
            Band(m, 0.135f, 0.0605f, 0.02f, Paint.Plain(0x3A2A20, 0.5f));
            foreach (float a in new[] { -14f, 166f })
            {
                Quaternion q = Quaternion.Euler(0, 0, a);
                m.Cylinder(Around(a, 0.058f, 0.145f), 0.021f, 0.019f, 0.009f, Paint.Steel(0xE0B050), 24, q).Cylinder(Around(a, 0.0665f, 0.145f), 0.0165f, 0.0165f, 0.0015f, Paint.Light(0xF7F4EA, 0.4f), 24, q, 0);
                m.Box(Around(a, 0.0685f, 0.15f), new Vector3(0.002f, 0.001f, 0.011f), Paint.Plain(Dark), 0, q).Box(Around(a - 3, 0.0685f, 0.144f), new Vector3(0.008f, 0.001f, 0.002f), Paint.Plain(Red), 0, q);
            }
            for (int i = 0; i < 4; i++) m.Ball(Around(-62 + i * 11, 0.0535f, 0.07f + i * 11 % 4 * 0.008f), new Vector3(0.011f - i * 0.002f, 0.0035f, 0.012f - i * 0.002f), Paint.Plain(0x6A4326, 0.3f), 2, 0, 1, Quaternion.Euler(0, 0, -62 + i * 11));
        }

        /// <summary>A green jumper with the lights from the office tree, still on.</summary>
        static void Lights(MeshBuilder m, float from, float to, float length, bool fore)
        {
            // Cables run along the arm.
            Tube(from, to, length, fore, (a, z) => 0.0015f + 0.0028f * Mathf.Sqrt(Mathf.Abs(Mathf.Sin(a * Mathf.Deg2Rad * 6 + 0.5f * Mathf.Sin(z * 95))))).Sew(m, (k, i) => Paint.Knit(0x24573F).Lengthwise(), 84, 44);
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
            if (fore) Garment.Ribbed(m, Forearm - 0.058f, Forearm - 0.008f, 0.0575f, i => Paint.Knit(0xE7D9B8).Lengthwise(), 28, 0.0032f);
        }

        /// <summary>Red velvet and white fur. The price tag is still on, because it goes back on Monday.</summary>
        static void Santa(MeshBuilder m, float from, float to, float length, bool fore)
        {
            Paint fur = Paint.Plain(0xF4F1EA, 0.1f);
            Tube(from, to, length, fore, (a, z) => 0.004f, 1.9f).Sew(m, (k, i) => Paint.Twill(0xB81E28, 0.12f), 56, 44);
            if (!fore)
            {
                Band(m, 0.115f, 0.082f, 0.012f, Paint.Steel(0xE0B050));
                return;
            }
            Garment.Fur(m, new Vector3(0, 0, Forearm - 0.082f), 0.055f, 0.07f, fur, AlongZ, 900, 0.019f);
            m.Tube(new[] { Around(-30, 0.066f, 0.19f), Around(-34, 0.083f, 0.165f), Around(-32, 0.077f, 0.142f) }, 0.0014f, 0.0014f, Paint.Plain(Cream), 5, 4);
            foreach (float a in new[] { -32f }) m.Box(Around(a, 0.0735f, 0.108f), new Vector3(0.036f, 0.0022f, 0.058f), Paint.Plain(0xF2D25A, 0.3f), 0.0008f, Quaternion.Euler(0, 0, a) * Quaternion.Euler(-6, 9, 0)).Box(Around(a, 0.0755f, 0.108f), new Vector3(0.023f, 0.0022f, 0.006f), Paint.Plain(Red), 0, Quaternion.Euler(0, 0, a) * Quaternion.Euler(-6, 9 + 28, 0)).Box(Around(a, 0.0755f, 0.094f), new Vector3(0.024f, 0.0018f, 0.004f), Paint.Plain(Dark), 0, Quaternion.Euler(0, 0, a) * Quaternion.Euler(-6, 9, 0));
        }

        public static Limb Arm(Transform parent)
        {
            return new Limb(Kit.Make("Upper arm", Sleeve(0, false), parent), Kit.Make("Forearm", Sleeve(0, true), parent), UpperArm, Forearm);
        }

        public static Limb Leg(Transform parent)
        {
            Paint cloth = Paint.Twill(0x4A5068), dark = Paint.Twill(0x2B2E3A), thread = Paint.Plain(0xC9A36A, 0.2f);
            var thigh = new MeshBuilder();
            Garment g = Tube(0.094f, 0.074f, Thigh, false, (a, z) => 0, 1.9f).Sew(thigh, (k, i) => cloth, 48, 46);
            g.Patch(thigh, 0, Thigh - 0.035f, 104, 0.14f, 0.004f, dark, thread);
            foreach (int side in new[] { -90, 90 })
            {
                g.Cord(thigh, side, -0.05f, side, Thigh, 0.0034f, Piping, 60);
                // Cargo pockets, for things that are not in the budget.
                g.Patch(thigh, side * 0.72f, 0.2f, 62, 0.13f, 0.011f, cloth, thread).Patch(thigh, side * 0.72f, 0.146f, 68, 0.042f, 0.0165f, dark);
                Quaternion flat = g.Flat(side * 0.72f, 0.153f);
                thigh.Cylinder(g.On(side * 0.72f, 0.153f, 0.015f), 0.0068f, 0.006f, 0.0035f, Paint.Steel(0xC8A050), 14, flat);
            }
            var shin = new MeshBuilder();
            // Long enough for two winters: the rest is stacked on the boot, and the end is tucked into it.
            g = Tube(0.074f, 0.068f, Shin, true, (a, z) => 0.0085f * Mathf.Clamp01(Mathf.InverseLerp(0.15f, 0.29f, z)) * Mathf.Sin(z * 150 + 1.4f * Mathf.Sin(a * Mathf.Deg2Rad + z * 9)) - 0.027f * Kit.Smooth(Mathf.InverseLerp(0.305f, 0.35f, z)), 1.3f).Sew(shin, (k, i) => cloth, 44, 48);
            foreach (int side in new[] { -90, 90 }) g.Cord(shin, side, 0, side, Shin - 0.02f, 0.0034f, Piping, 60);
            return new Limb(Kit.Make("Thigh", thigh.Build("Thigh"), parent), Kit.Make("Shin", shin.Build("Shin"), parent), Thigh, Shin);
        }

        /// <summary>A boot with its ankle at the origin, sole 0.1 below it and toes along Z.</summary>
        public static void Boot(MeshBuilder m)
        {
            Paint rubber = Paint.Plain(Dark, 0.35f), stripe = Paint.Plain(Orange, 0.4f);
            Uppers(m, Paint.Plain(Brown, 0.5f), Paint.Plain(Orange, 0.5f), Paint.Plain(0xEFE6D2, 0.1f), Paint.Twill(Cream));
            // A sole that is narrow in the middle, with chevrons that leave a trail.
            m.Sculpt(new Vector3(-0.075f, -0.122f, -0.092f), new Vector3(0.075f, -0.066f, 0.212f), 0.0045f, p =>
            {
                float outline = Form.Join(new Vector2(p.x, p.z + 0.024f).magnitude - 0.055f, Form.Capsule(new Vector3(p.x, 0, p.z), new Vector3(0, 0, 0.02f), new Vector3(0, 0, 0.138f), 0.043f, 0.061f), 0.03f);
                float d = Form.Cut(outline, Mathf.Abs(p.y + 0.094f) - 0.02f, 0.006f), groove = Mathf.Abs(Mathf.Repeat((p.z + Mathf.Abs(p.x) * 0.5f) / 0.031f, 1) - 0.5f) * 0.031f - 0.0055f;
                return Form.Cut(d, -Mathf.Max(groove, p.y + 0.105f), 0.002f);
            }, p => p.y > -0.0885f && p.y < -0.08f ? stripe : rubber);
            // The company badge, on the sole as well: visible with every kick.
            m.Cylinder(new Vector3(0, -0.1165f, 0.075f), 0.032f, 0.032f, 0.008f, Paint.Enamel(Gold), 20);
        }

        /// <summary>Everything of a boot above its sole: shaft and foot in one piece of leather, cap, heel, laces with a bow, and fur.</summary>
        public static void Uppers(MeshBuilder m, Paint leather, Paint toe, Paint fur, Paint lace)
        {
            Vector3 low = new Vector3(-0.078f, -0.096f, -0.09f), high = new Vector3(0.078f, 0.122f, 0.205f);
            System.Func<Vector3, float> shape = p =>
            {
                float shaft = Form.Capsule(p, new Vector3(0, -0.035f, -0.012f), new Vector3(0, 0.12f, -0.012f), 0.059f, 0.068f), foot = Form.Join(Form.Capsule(p, new Vector3(0, -0.055f, -0.02f), new Vector3(0, -0.062f, 0.132f), 0.052f, 0.055f), Form.Egg(p - new Vector3(0, -0.055f, 0.125f), new Vector3(0.058f, 0.05f, 0.068f)), 0.02f);
                // It creases where the foot bends.
                float s = p.y * 0.8f - p.z, crease = Mathf.Exp(-Mathf.Pow((s + 0.045f) / 0.032f, 2)) * Mathf.Sin(s * 330 + 14 * p.x) * 0.0016f;
                return Form.Cut(Form.Cut(Form.Join(shaft, foot, 0.055f) + crease, p.y - 0.116f, 0.004f), -0.09f - p.y, 0.006f);
            };
            m.Sculpt(low, high, 0.005f, shape, p => leather);
            m.Sculpt(low, high, 0.005f, p => Form.Cut(shape(p) - 0.0028f, 0.112f + 9 * p.x * p.x - p.z - 0.25f * p.y, 0.0028f), p => toe);
            m.Sculpt(low, high, 0.005f, p => Form.Cut(shape(p) - 0.0028f, Mathf.Max(p.z + 0.038f, p.y + 0.012f - 0.4f * (p.z + 0.08f)), 0.0028f), p => toe);
            Garment.Fur(m, new Vector3(0, 0.088f, -0.012f), 0.062f, 0.056f, fur, null, 620, 0.019f);
            // Lined up to the edge, for the moments when the foot hangs down.
            m.Ball(new Vector3(0, 0.108f, -0.012f), new Vector3(0.064f, 0.022f, 0.064f), fur, 3, 0.05f, 5);
            // Five pairs of eyelets up the instep.
            var eye = new Vector3[5, 2];
            for (int i = 0; i < 5; i++)
                for (int k = 0; k < 2; k++)
                {
                    float up = i / 4f, x = (k * 2 - 1) * (0.021f + 0.003f * up);
                    eye[i, k] = Form.Meet(shape, new Vector3(x, Mathf.Lerp(0.06f, 0.1f, up), Mathf.Lerp(0.18f, 0.16f, up)), new Vector3(x, Mathf.Lerp(-0.07f, 0.066f, up), Mathf.Lerp(0.055f, -0.01f, up)));
                    m.Ball(eye[i, k], 0.0052f, Paint.Steel(0xC8A050), 1);
                }
            for (int i = 0; i < 4; i++)
                for (int k = 0; k < 2; k++)
                {
                    Vector3 a = eye[i, k], b = eye[i + 1, 1 - k], middle = (a + b) / 2, off = Form.Meet(shape, middle + new Vector3(0, 0.05f, 0.05f), middle);
                    m.Tube(new[] { a, off + new Vector3(0, 0.0016f, 0.0016f) * (1 + k), b }, 0.0028f, 0.0028f, lace, 6, 5);
                }
            Vector3 knot = (eye[4, 0] + eye[4, 1]) / 2 + new Vector3(0, 0.002f, 0.007f);
            m.Tube(new[] { eye[4, 0], knot, eye[4, 1] }, 0.0028f, 0.0028f, lace, 6, 4).Ball(knot, 0.0055f, lace, 2);
            foreach (int s in new[] { -1, 1 })
            {
                m.Tube(new[] { knot, knot + new Vector3(s * 0.02f, 0.009f, 0.009f), knot + new Vector3(s * 0.034f, -0.004f, 0.006f), knot + new Vector3(s * 0.018f, -0.009f, 0.006f), knot }, 0.0026f, 0.0026f, lace, 6, 5);
                m.Tube(new[] { knot, knot + new Vector3(s * 0.01f, -0.012f, 0.009f), knot + new Vector3(s * 0.017f, -0.034f, 0.014f) }, 0.0026f, 0.0026f, lace, 6, 4);
            }
        }

        static readonly Mesh[] torsos = new Mesh[Wardrobe.Count(Look.Sleeves)];

        /// <summary>The coat that belongs to the sleeves, standing on the hips at the origin. The neck is 0.62 above.</summary>
        public static Mesh Torso(int choice)
        {
            if (torsos[choice] != null) return torsos[choice];
            var m = new MeshBuilder();
            // Sewn lying down: Z is up, and 180 degrees is the front.
            m.At(default, Quaternion.Euler(-90, 0, 0));
            const float low = -0.06f, high = 0.53f;
            const int sides = 96, rows = 66;
            var g = new Garment(low, high, (a, z) =>
            {
                float t = (z - low) / (high - low), c = Mathf.Cos(a * Mathf.Deg2Rad), n = Mathf.Sin(a * Mathf.Deg2Rad), uneven = MeshBuilder.Noise(new Vector3(n * 2, c * 2, z * 9));
                float r = 0.172f + 0.043f * Mathf.Sin(t * 2.7f);
                r += choice == 0 ? Puff(a, z, 0.074f, 0.014f) : uneven * 0.007f + Mathf.Exp(-Mathf.Pow((z - 0.09f) / 0.05f, 2)) * 0.006f * Mathf.Sin(a * Mathf.Deg2Rad * 9 + 3 * uneven);
                return r * End(high - z, 0.17f) * (t < 0.03f ? 0.93f : 1);
            });
            Paint plain = choice == 4 ? Paint.Knit(0x24573F) : choice == 5 ? Paint.Twill(0xB81E28, 0.12f) : Shell;
            g.Sew(m, (k, i) => choice == 1 ? Isle(k % 96, i) : choice == 2 ? Flannel(k, i) : choice == 3 ? Paint.Twill(k % 4 == 0 ? 0x8FA9D6 : 0xE9EEF6, 0.3f) : choice == 0 && ZOf(i, rows, low, high) > 0.445f ? Yoke : plain, sides, rows);
            // Belt.
            new Garment(0.018f, 0.064f, (a, z) => 0.2045f - 0.012f * (1 - End(Mathf.Min(z - 0.018f, 0.064f - z), 0.006f))).Sew(m, (k, i) => Paint.Plain(0x3A2A20, 0.5f), 60, 10).Stitches(m, 0, 0.026f, 360, 0.026f, Thread).Stitches(m, 0, 0.056f, 360, 0.056f, Thread);
            m.Box(new Vector3(0, -0.2075f, 0.041f), new Vector3(0.076f, 0.012f, 0.06f), Paint.Steel(0xE0B050), 0.005f).Box(new Vector3(0, -0.2135f, 0.041f), new Vector3(0.05f, 0.008f, 0.036f), Paint.Plain(0x3A2A20, 0.5f), 0.003f).Box(new Vector3(0.008f, -0.218f, 0.041f), new Vector3(0.044f, 0.006f, 0.007f), Paint.Steel(0xE0B050), 0.002f);
            // Collar.
            if (choice == 0 || choice == 1 || choice == 4) Garment.Ribbed(m, 0.485f, 0.55f, 0.092f, i => choice == 1 ? Paint.Knit(0xC2333C) : choice == 4 ? Paint.Knit(0xE7D9B8) : Paint.Knit(Dark), 34, 0.004f);
            else if (choice == 5) { m.At(); Garment.Fur(m, new Vector3(0, 0.47f, 0), 0.1f, 0.075f, Paint.Plain(0xF4F1EA, 0.1f), null, 520, 0.022f); m.At(default, Quaternion.Euler(-90, 0, 0)); }
            if (choice == 0)
            {
                g.Cord(m, 0, 0.444f, 360, 0.444f, 0.0052f, Piping, 114);
                // The zip between two tapes, and a pull that gloves can find.
                g.Patch(m, 180, 0.28f, 13, 0.42f, 0.004f, Yoke);
                for (int i = 0; i < 62; i++) { float z = 0.082f + i * 0.0064f; m.Box(g.On(180 + (i % 2 == 0 ? 0.9f : -0.9f), z, 0.005f), new Vector3(0.0085f, 0.0045f, 0.0042f), Paint.Steel(0xC9CFD9), 0.001f, g.Flat(180, z)); }
                Quaternion hang = g.Flat(180, 0.43f);
                m.Box(g.On(180, 0.45f, 0.008f), new Vector3(0.015f, 0.008f, 0.02f), Paint.Steel(0xE0B050), 0.002f, hang).Box(g.On(180, 0.415f, 0.011f), new Vector3(0.009f, 0.004f, 0.048f), Piping, 0.0015f, hang);
            }
            else if (choice == 3)
            {
                g.Patch(m, 180, 0.265f, 19, 0.42f, 0.006f, (k, i) => Paint.Twill((k + i) % 4 < 2 ? 0xB3262E : 0x2A3A63, 0.45f));
                m.Ball(g.On(180, 0.475f, 0.004f), new Vector3(0.026f, 0.014f, 0.02f), Paint.Twill(0xB3262E, 0.45f), 3);
            }
            else if (choice == 4)
            {
                for (int i = 0; i < 6; i++) g.Cord(m, i % 2 == 0 ? 130 : 230, 0.09f + i * 0.062f, i % 2 == 0 ? 230 : 130, 0.09f + (i + 1) * 0.062f, 0.003f, Paint.Plain(0x14301F, 0.6f), 14);
                for (int i = 0; i < 24; i++) { float at = i / 4f, z = 0.09f + at * 0.062f, s = Mathf.Repeat(at, 1), a = (int)at % 2 == 0 ? Mathf.Lerp(130, 230, s) : Mathf.Lerp(230, 130, s); m.Ball(g.On(a, z, 0.011f), new Vector3(0.0085f, 0.0125f, 0.0085f), Paint.Light(Bulbs[i % 4], 3), 2, 0, 1, g.Flat(a, z)); }
            }
            else if (choice == 5) for (int i = 0; i < 420; i++)
            {
                float a = 180 + 10 * Mathf.Sin(i * 2.399f) * Mathf.Sqrt(Mathf.Repeat(i * 0.618f, 1)), z = 0.075f + 0.4f * Mathf.Repeat(i * 0.7549f, 1);
                Quaternion q = g.Flat(a, z);
                m.Tuft(g.On(a, z, -0.002f), g.On(a, z, 0.019f) + q * new Vector3(0.008f * Mathf.Sin(i), 0, -0.012f), 0.008f, Paint.Plain(0xF4F1EA, 0.1f));
            }
            else if (choice == 2) for (int i = 0; i < 6; i++) m.Cylinder(g.On(180, 0.09f + i * 0.068f, 0.001f), 0.0105f, 0.0095f, 0.005f, Paint.Plain(0x5A3A22, 0.7f), 16, g.Flat(180, 0.09f + i * 0.068f));
            if (choice == 0 || choice == 2 || choice == 3)
            {
                Paint cloth = choice == 2 ? Paint.Twill(0x7E1B23, 0.08f) : choice == 3 ? Paint.Twill(0xE9EEF6, 0.3f) : Yoke;
                foreach (int side in choice == 3 ? new[] { 1 } : new[] { -1, 1 })
                {
                    float a = 180 + side * 40;
                    g.Patch(m, a, 0.29f, 36, 0.12f, 0.009f, cloth, Thread);
                    if (choice != 3) { g.Patch(m, a, 0.342f, 39, 0.044f, 0.0145f, cloth); m.Cylinder(g.On(a, 0.33f, 0.0135f), 0.0085f, 0.0075f, 0.004f, Paint.Steel(0xE0B050), 16, g.Flat(a, 0.33f)); }
                }
                // Three pens. One of them works.
                for (int i = 0; i < 3; i++) m.Tube(new[] { g.On(214 + i * 5, 0.31f, 0.012f), g.On(214 + i * 5, 0.378f, 0.014f) }, 0.0042f, 0.0042f, Paint.Plain(new[] { Red, 0x1F5A3A, 0x2A3A63 }[i], 0.75f), 8, 1);
            }
            m.At();
            // A scarf closes the neck: from above the coat was seen to be empty. The head's shadow lies on it, so it glows very faintly.
            int[] knot = { 0x8E2A30, 0xCDBB98, 0x8A6420, 0x2A3A63, 0x8E2A30, 0x1F5A3A };
            Paint wool = Paint.Wool(knot[choice]).Scaled(4);
            wool.Glow = 0.04f;
            m.Ball(new Vector3(0, 0.515f, 0), new Vector3(0.1f, 0.055f, 0.1f), wool, 3, 0.12f, 4);
            // Wound twice, not quite level.
            for (int turn = 0; turn < 2; turn++)
            {
                var loop = new Vector3[19];
                for (int i = 0; i < loop.Length; i++)
                {
                    float a = i * Mathf.PI / 9, r = 0.088f - turn * 0.026f;
                    loop[i] = new Vector3(Mathf.Sin(a) * r, 0.53f + turn * 0.028f + 0.012f * Mathf.Sin(a + turn * 2.5f), Mathf.Cos(a) * r);
                }
                m.Tube(loop, 0.026f, 0.026f, wool, 10, 2);
            }
            // The knot, a little to one side.
            m.Ball(new Vector3(0.045f, 0.56f, 0.06f), new Vector3(0.036f, 0.028f, 0.033f), wool, 2, 0.15f, 5);
            return torsos[choice] = m.Build("Coat");
        }

        /// <summary>Head, bobble hat and shoulders. Only their shadow is ever seen.</summary>
        public static Mesh Head()
        {
            var m = new MeshBuilder();
            m.Ball(Vector3.zero, new Vector3(0.1f, 0.13f, 0.11f), Paint.Plain(Cream), 2);
            m.Ball(new Vector3(0, 0.07f, 0), new Vector3(0.125f, 0.11f, 0.13f), Paint.Wool(Orange), 2);
            m.Ball(new Vector3(0, 0.2f, 0), 0.05f, Paint.Wool(Cream), 2);
            // Neck, chest and shoulders. The coat that is seen has none, because they would be in the way of the eyes.
            m.Cylinder(new Vector3(0, -0.34f, -0.02f), 0.09f, 0.07f, 0.3f, Paint.Plain(Cream), 12);
            m.Ball(new Vector3(0, -0.46f, -0.02f), new Vector3(0.22f, 0.24f, 0.15f), Paint.Plain(Cream), 2);
            m.Tube(new[] { new Vector3(-0.25f, -0.4f, 0.02f), new Vector3(-0.1f, -0.29f, -0.02f), new Vector3(0.1f, -0.29f, -0.02f), new Vector3(0.25f, -0.4f, 0.02f) }, 0.1f, 0.1f, Paint.Plain(Cream), 10, 3);
            return m.Build("Head");
        }
    }
}
