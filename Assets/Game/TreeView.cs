using System.Collections.Generic;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>The star tree with its lights and ornaments, and the North Star above it.</summary>
    public class TreeView : MonoBehaviour
    {
        /// <summary>Metres on screen per metre of official tree height. Marketing rounds up.</summary>
        const float TreeScale = 0.3f;
        public static readonly Vector3 StarPosition = new Vector3(0, (float)Tuning.StarHeight * TreeScale + 15, 0);

        /// <summary>Moments of the ending in seconds: the tree starts to climb, touches the star, and its light reaches the ground.</summary>
        public const float ClimbAt = 1.3f, TouchAt = 3.6f, LandAt = 6.4f;

        const int MaxLayers = 25, MostHung = 72, HungPerOrnament = 6;
        const float StarSize = 9;

        /// <summary>One ring of branches with the piece of trunk above it. Layers stand on each other, so the whole tree can bend.</summary>
        class Layer
        {
            public Transform Node, Ring, Trunk;
            public MeshFilter Needles, Lights;
            public Material Glow;
            public int Fine = -1;
            public float Seed, Wide, Aim, Bright, Radius, Up;
            public bool Shown, Passed, Broken;
            public Spring Height, Puff, TiltX, TiltZ, Twist;
        }

        /// <summary>An ornament on its thread.</summary>
        class Hung
        {
            public Transform Thing;
            public int Type;
            public float Share, Angle, Flight, Size;
            public bool Flying, Loose, Landed;
            public Vector3 At, From, Speed;
            public Spring X, Z;
        }

        Game game;
        Transform root, foot, twig;
        readonly Layer[] layers = new Layer[MaxLayers];
        readonly List<Hung> hung = new List<Hung>();
        Mesh[][] rings;
        Mesh[] strings, ornaments;
        Vector3[][] bulbs;
        Color[][] bulbColours;
        Sprites halos;
        readonly Light[] shine = new Light[4];
        Light wave;
        float time, top, waveAge = -1, waveSpeed, waveStrength, fallAge = -1, fallFrom, fallTime, finale = -1, jingleIn, grownUp;
        int counted;
        Vector3 fallWay;
        bool cut;
        Spring twigUp, tip;

        /// <summary>Height of the crown on screen in metres.</summary>
        public float Top { get { return top; } }

        /// <summary>Height on screen in metres for an official height.</summary>
        public static float Shown(double height) { return 1.2f + Mathf.Min((float)height, (float)Tuning.StarHeight) * TreeScale; }

        /// <summary>Tall trees stay slim, so the crown does not cover the village.</summary>
        static float Width(float h) { return 1.3f * Mathf.Pow(h, 0.72f); }

        /// <summary>How many layers a tree has. A growing tree adds them at the top, like a real one.</summary>
        static float LayersAt(float h) { return Mathf.Min(MaxLayers - 1, 4.5f * Mathf.Pow(h, 0.27f)); }

        /// <summary>Foot of layer i as a share of the height. They get closer towards the top.</summary>
        static float FootOf(float i, float n) { return 0.1f + 0.86f * (1 - Mathf.Pow(1 - Mathf.Clamp01(i / n), 1.3f)); }

        /// <summary>Radius of the crown at some height above the ground, 0 below it.</summary>
        public static float Crown(float h, float y)
        {
            float share = y / h;
            return share < 0.08f || h < 2.5f ? 0 : 0.34f * Width(h) * Mathf.Max(0, 1 - 0.92f * (share - 0.1f) / 0.86f);
        }

        // ---- Building ----

        public void Build()
        {
            root = Kit.Group("Star tree", transform);
            rings = new Mesh[3][];
            strings = new Mesh[3];
            bulbs = new Vector3[3][];
            bulbColours = new Color[3][];
            int[] boughs = { 13, 19, 30 }, lights = { 9, 14, 20 };
            for (int fine = 0; fine < 3; fine++)
            {
                rings[fine] = new[] { Boughs(boughs[fine], fine, 0), Boughs(boughs[fine], fine, 1) };
                strings[fine] = Lights(lights[fine], fine);
            }
            Mesh trunk = Trunk(), bare = Foot();
            foot = Kit.Make("Foot", bare, root);
            for (int i = 0; i < MaxLayers; i++)
            {
                Transform node = Kit.Group("Layer", root);
                var l = new Layer { Node = node, Seed = i * 3.7f, Wide = 0.94f + 0.12f * Mathf.PerlinNoise(i * 0.77f, 4), Glow = new Material(Kit.Surface) };
                l.Trunk = Kit.Make("Trunk", trunk, node);
                l.Ring = Kit.Make("Branches", null, node);
                l.Needles = l.Ring.GetComponent<MeshFilter>();
                Transform chain = Kit.Make("Lights", null, l.Ring, default, l.Glow);
                l.Lights = chain.GetComponent<MeshFilter>();
                layers[i] = l;
            }
            // It stands on the ice of the basin.
            twig = Kit.Make("Twig", Twig(), root, Vector3.up * 0.12f);
            halos = new Sprites("Tree halos", transform, Kit.Glow, 960);
            ornaments = new Mesh[GameState.OrnamentCount];
            for (int i = 0; i < ornaments.Length; i++) ornaments[i] = OrnamentModel((Ornament)i);
            for (int i = 0; i < shine.Length; i++) shine[i] = Lamp("Tree light", new Color(1, 0.72f, 0.42f));
            // The last one lights the crown from below. It points up, so the ground stays dark.
            Light under = shine[shine.Length - 1];
            under.type = LightType.Spot;
            under.spotAngle = 155;
            under.innerSpotAngle = 90;
            under.transform.rotation = Quaternion.LookRotation(Vector3.up);
            wave = Lamp("Wave of light", new Color(1, 0.7f, 0.35f));
            BuildStar();
        }

        Light Lamp(string label, Color colour)
        {
            var l = Kit.Group(label, transform).gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = colour;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        /// <summary>A ring of drooping, snowy branches in two rows around a dark heart. It fits a cylinder with radius 1 and height 1.</summary>
        static Mesh Boughs(int count, int fine, int variant)
        {
            var m = new MeshBuilder();
            var random = new System.Random(fine * 10 + variant);
            m.Lathe(Vector3.zero, new[] { new Vector2(0, 0.1f), new Vector2(0.5f, 0.07f), new Vector2(0.56f, 0.12f), new Vector2(0.36f, 0.36f), new Vector2(0.14f, 0.72f), new Vector2(0.02f, 0.98f) }, Paint.Needles(0x123021), 14);
            int[] greens = variant == 0 ? new[] { 0x2C6A48, 0x235A3E, 0x357552 } : new[] { 0x265F43, 0x30704D, 0x215239 };
            for (int row = 2; row >= 0; row--)
                for (int k = 0; k < count; k++)
                {
                    float a = (k + row * 0.5f + 0.22f * ((float)random.NextDouble() - 0.5f)) * Mathf.PI * 2 / count;
                    float reach = (1 - 0.2f * row) * (0.9f + 0.17f * (float)random.NextDouble());
                    Bough(m, random, a, reach, row * 0.13f + 0.05f * (float)random.NextDouble(), 1.75f * Mathf.PI / count, fine == 2 ? 10 : 8 - fine, greens[random.Next(3)]);
                }
            return m.Build("Branches");
        }

        /// <summary>One branch: a drooping frond with a ragged edge, a dark underside and a cushion of snow.</summary>
        static void Bough(MeshBuilder m, System.Random random, float angle, float reach, float lift, float half, int steps, int green)
        {
            Vector3 way = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)), side = new Vector3(-way.z, 0, way.x);
            Paint top = Paint.Needles(green).Frosted(0.12f), under = Paint.Needles(0x27573E), snow = Paint.Snow();
            int n = steps * 2;
            var spine = new Vector3[n + 1];
            var left = new Vector3[n + 1];
            var right = new Vector3[n + 1];
            for (int j = 0; j <= n; j++)
            {
                float q = j / (float)n, r = Mathf.Lerp(0.1f, reach, q);
                float taper = q < 0.55f ? Mathf.Lerp(0.45f, 1, q / 0.55f) : Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((q - 0.55f) / 0.45f, 2)));
                float y = lift * (1 - 0.7f * q) + 0.8f * Mathf.Pow(1 - q, 1.5f) - 0.1f * q + 0.07f * Mathf.Pow(q, 5);
                // Every second point sticks out further and ahead: the tips of the side twigs.
                bool twigs = j % 2 == 1;
                float wide = half * r * taper * (twigs ? 1.3f : 0.5f), ahead = twigs ? 0.085f * reach : -0.012f, drop = wide * (twigs ? 0.5f : 0.2f) + 0.012f;
                spine[j] = way * r + Vector3.up * y;
                left[j] = way * (r + ahead) + side * wide + Vector3.up * (y - drop + 0.02f * ((float)random.NextDouble() - 0.5f));
                right[j] = way * (r + ahead) - side * wide + Vector3.up * (y - drop + 0.02f * ((float)random.NextDouble() - 0.5f));
            }
            Vector3 thick = Vector3.down * 0.035f;
            for (int j = 0; j < n; j++)
            {
                Sheet(m, spine[j], left[j], left[j + 1], spine[j + 1], top, 1);
                Sheet(m, spine[j], right[j], right[j + 1], spine[j + 1], top, 1);
                Sheet(m, spine[j] + thick, left[j], left[j + 1], spine[j + 1] + thick, under, -1);
                Sheet(m, spine[j] + thick, right[j], right[j + 1], spine[j + 1] + thick, under, -1);
            }
            m.Smooth(0.5f);
            // The wood shows from below.
            var wood = new Vector3[5];
            for (int j = 0; j < 5; j++) wood[j] = spine[j * (n - 2) / 4] + Vector3.down * 0.04f;
            m.Tube(wood, 0.016f, 0.004f, Paint.Bark(0x6B4A32), 5, 2);
            // Snow lies on the outer half of most branches, in cushions of different length.
            if (random.NextDouble() < 0.38) return;
            int from = n * 2 / 5 + random.Next(0, 3), to = n - random.Next(0, 2);
            float fat = 0.8f + 0.5f * (float)random.NextDouble();
            for (int j = from; j < to; j++)
            {
                Vector3 a = Cushion(j), b = Cushion(j + 1);
                Sheet(m, a, Edge(1, j), Edge(1, j + 1), b, snow, 1);
                Sheet(m, a, Edge(-1, j), Edge(-1, j + 1), b, snow, 1);
            }
            m.Smooth(-1);

            Vector3 Cushion(int j) { return spine[j] + Vector3.up * (0.05f * fat * Bulge(j) + 0.002f); }
            Vector3 Edge(float s, int j)
            {
                float wide = half * reach * 0.36f * fat * Bulge(j);
                return spine[j] + side * (s * wide) + Vector3.down * (wide * 0.22f + 0.004f);
            }
            float Bulge(int j) { return Mathf.Sqrt(Mathf.Sin(Mathf.PI * Mathf.Clamp01((j - from + 0.05f) / (to - from + 0.1f)))) * (j % 2 == 0 ? 1.1f : 0.85f); }
        }

        /// <summary>A quad that faces up or down, whichever way round its corners are.</summary>
        static void Sheet(MeshBuilder m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Paint paint, float up)
        {
            float y = Vector3.Cross(b - a, c - a).y + Vector3.Cross(c - a, d - a).y;
            if (y * up >= 0) m.Quad(a, b, c, d, paint); else m.Quad(d, c, b, a, paint);
        }

        static readonly int[] BulbPaints = { 0xFFC46B, 0xFF6A4D, 0xFFC46B, 0x6FD98F, 0xFFC46B, 0x6AB6FF };

        /// <summary>A wire that hangs from branch tip to branch tip, with a bulb at every dip and tip.</summary>
        Mesh Lights(int count, int fine)
        {
            var m = new MeshBuilder();
            var wire = new Vector3[count * 2 + 1];
            // The first half hangs from the tips, the second half lies further up on the branches.
            bulbs[fine] = new Vector3[count * 2];
            bulbColours[fine] = new Color[count * 2];
            for (int i = 0; i <= count * 2; i++)
            {
                float a = i * Mathf.PI / count, r = i % 2 == 0 ? 0.93f : 0.86f;
                wire[i] = new Vector3(Mathf.Cos(a) * r, i % 2 == 0 ? 0.0f : -0.1f, Mathf.Sin(a) * r);
            }
            m.Tube(wire, 0.005f, 0.005f, Paint.Plain(0x1A2A20), 4, 2);
            float size = fine == 0 ? 0.034f : fine == 1 ? 0.027f : 0.022f;
            for (int i = 0; i < count * 2; i++)
            {
                int paint = BulbPaints[i % BulbPaints.Length];
                float a = (i + 0.4f) * Mathf.PI * 2 / count;
                Vector3 at = i < count ? wire[i * 2 + (i % 2)] + Vector3.down * size : new Vector3(Mathf.Cos(a) * 0.67f, 0.2f + 0.05f * (i % 2), Mathf.Sin(a) * 0.67f);
                m.Cylinder(at + Vector3.up * size * 0.3f, size * 0.5f, size * 0.5f, size, Paint.Plain(0x1A2A20), 6);
                m.Ball(at - Vector3.up * size * 0.6f, new Vector3(size, size * 1.1f, size), Paint.Light(paint, 4.5f), fine == 0 ? 1 : 2);
                bulbs[fine][i] = at - Vector3.up * size * 0.6f;
                bulbColours[fine][i] = new Color((paint >> 16 & 255) / 255f, (paint >> 8 & 255) / 255f, (paint & 255) / 255f, 1);
            }
            return m.Build("Lights");
        }

        static Mesh Trunk()
        {
            return new MeshBuilder().Lathe(Vector3.zero, new[] { new Vector2(0.98f, -0.06f), new Vector2(1.03f, 0.1f), new Vector2(0.95f, 0.35f), new Vector2(0.97f, 0.6f), new Vector2(0.86f, 0.9f), new Vector2(0.84f, 1.06f) }, Paint.Bark(), 14).Build("Trunk");
        }

        /// <summary>The bottom of the trunk with its roots and a collar of snow.</summary>
        static Mesh Foot()
        {
            var m = new MeshBuilder();
            const int sides = 24;
            float[] heights = { -0.03f, 0.03f, 0.09f, 0.18f, 0.35f, 0.6f, 1.04f }, wide = { 1.5f, 1.4f, 1.22f, 1.1f, 1.02f, 0.99f, 0.98f };
            for (int i = 0; i < heights.Length - 1; i++)
                for (int k = 0; k < sides; k++) m.Quad(At(i, k), At(i + 1, k), At(i + 1, k + 1), At(i, k + 1), Paint.Bark().Frosted(0.5f));
            m.Smooth();
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f;
                m.Ball(new Vector3(Mathf.Cos(a) * 1.35f, 0, Mathf.Sin(a) * 1.35f), new Vector3(0.42f, 0.025f + 0.012f * (i % 3), 0.42f), Paint.Snow(), 2, 0.1f);
            }
            return m.Build("Foot");

            Vector3 At(int i, int k)
            {
                float a = k * Mathf.PI * 2 / sides, bulge = 1 + 0.16f * Mathf.Cos(a * 5 + 1) * (1 - Mathf.Clamp01(heights[i] * 3));
                return new Vector3(Mathf.Cos(a) * wide[i] * bulge, heights[i], Mathf.Sin(a) * wide[i] * bulge);
            }
        }

        /// <summary>What every run starts with: a crooked twig, tied to a stick, with one light. 1 unit tall.</summary>
        static Mesh Twig()
        {
            var m = new MeshBuilder();
            Paint bark = Paint.Bark(0x6B4A32);
            Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
            m.Tube(new[] { V(0, -0.05f, 0), V(0.03f, 0.25f, 0.01f), V(-0.035f, 0.55f, 0), V(0.05f, 0.82f, 0.02f), V(0.13f, 0.97f, 0.03f) }, 0.022f, 0.007f, bark, 8, 5);
            m.Tube(new[] { V(0.085f, -0.05f, -0.03f), V(0.03f, 0.62f, -0.03f) }, 0.014f, 0.012f, Paint.Wood(0x9A6A42), 8, 1);
            for (int i = 0; i < 3; i++) m.Lathe(V(0.032f, 0.36f + i * 0.012f, -0.012f), new[] { new Vector2(0.034f, 0), new Vector2(0.04f, 0.006f), new Vector2(0.034f, 0.012f) }, Paint.Wool(0xB3262E), 12, Quaternion.Euler(8, 0, 6));
            var random = new System.Random(4);
            Vector3[] from = { V(0.03f, 0.3f, 0.01f), V(-0.02f, 0.46f, 0), V(-0.03f, 0.58f, 0), V(0.0f, 0.68f, 0.01f), V(0.05f, 0.8f, 0.02f), V(0.13f, 0.96f, 0.03f) };
            float[] turn = { 20, 150, 265, 60, 205, 330 }, size = { 0.3f, 0.34f, 0.26f, 0.27f, 0.2f, 0.13f };
            for (int i = 0; i < from.Length; i++)
            {
                Vector3 way = Quaternion.Euler(0, turn[i], 0) * Vector3.forward, end = from[i] + way * size[i] + Vector3.up * size[i] * 0.05f, middle = from[i] + way * size[i] * 0.5f + Vector3.up * size[i] * 0.22f;
                m.Tube(new[] { from[i], middle, end }, 0.009f, 0.004f, bark, 6, 4);
                // A few brave needles.
                for (int k = 0; k < 9; k++)
                {
                    float q = 0.3f + k * 0.08f;
                    Vector3 at = Vector3.Lerp(Vector3.Lerp(from[i], middle, q), Vector3.Lerp(middle, end, q), q);
                    float s = 0.055f * (0.6f + 0.6f * (float)random.NextDouble());
                    Quaternion q2 = Quaternion.LookRotation(way) * Quaternion.Euler(-8, k % 2 == 0 ? 48 : -48, 0);
                    m.Ball(at + q2 * V(0, 0, s * 0.8f), V(s * 0.17f, s * 0.1f, s), Paint.Needles(k % 3 == 0 ? 0x2F6B4A : 0x27573D).Frosted(0.5f), 1, 0, 1, q2);
                }
                if (i % 2 == 0) m.Ball(middle + Vector3.up * 0.016f, V(0.04f, 0.018f, 0.028f), Paint.Snow(), 2, 0.12f, 2.5f, Quaternion.LookRotation(way));
            }
            Vector3 last = V(0.13f, 0.96f, 0.03f) + Quaternion.Euler(0, 330, 0) * Vector3.forward * 0.13f;
            m.Tube(new[] { last, last + Vector3.down * 0.05f }, 0.003f, 0.003f, Paint.Plain(0x1A2A20), 5, 1).Ball(last + Vector3.down * 0.07f, V(0.02f, 0.027f, 0.02f), Paint.Light(0xFF5A46, 5), 2);
            m.Ball(V(0.02f, -0.01f, 0), V(0.24f, 0.075f, 0.21f), Paint.Snow(), 3, 0.14f);
            return m.Build("Twig");
        }

        /// <summary>Hangs from its origin and is about 1 tall.</summary>
        static Mesh OrnamentModel(Ornament type)
        {
            var m = new MeshBuilder();
            Paint gold = Paint.Steel(0xE0A83E), cream = Paint.Plain(0xF5EFE2, 0.5f), red = Paint.Plain(0xC3202B, 0.75f);
            Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
            m.Tube(new[] { V(0, 0.02f, 0), V(0.035f, -0.03f, 0), V(0, -0.09f, 0), V(-0.035f, -0.03f, 0), V(0, 0.02f, 0) }, 0.012f, 0.012f, gold, 6, 3);
            switch (type)
            {
                case Ornament.Bauble:
                    m.Cylinder(V(0, -0.2f, 0), 0.1f, 0.08f, 0.12f, gold, 14).Ball(V(0, -0.58f, 0), 0.42f, Paint.Light(0xD8202E, 0.55f), 4);
                    m.Lathe(V(0, -0.66f, 0), new[] { new Vector2(0.41f, 0), new Vector2(0.435f, 0.02f), new Vector2(0.44f, 0.08f), new Vector2(0.435f, 0.14f), new Vector2(0.41f, 0.16f) }, gold, 30);
                    for (int i = 0; i < 8; i++) m.Ball(V(0, -0.58f, 0) + Quaternion.Euler(0, i * 45, 0) * V(0, 0, 0.43f), V(0.05f, 0.05f, 0.03f), Paint.Light(0xFFE2A0, 2), 2, 0, 1, Quaternion.Euler(0, i * 45, 0));
                    break;
                case Ornament.Tinsel:
                    for (int i = 0; i < 46; i++)
                    {
                        // A swag of glittering strips on a hanging loop.
                        float a = i * Mathf.PI * 2 / 23;
                        Vector3 at = V(Mathf.Sin(a) * 0.3f, -0.5f + Mathf.Cos(a) * 0.38f, 0);
                        m.Box(at, V(0.02f, 0.3f, 0.05f), i % 3 == 0 ? Paint.Light(0xFFC45A, 1.6f) : Paint.Steel(i % 2 == 0 ? 0xE8B84C : 0xF1D68A), 0.006f, Quaternion.Euler(i * 47, i * 31, i * 73));
                    }
                    break;
                case Ornament.CandyCane:
                    Vector3[] cane = { V(0.12f, -1, 0), V(0.12f, -0.8f, 0), V(0.12f, -0.6f, 0), V(0.12f, -0.4f, 0), V(0.1f, -0.22f, 0), V(0, -0.11f, 0), V(-0.13f, -0.13f, 0), V(-0.21f, -0.24f, 0), V(-0.22f, -0.36f, 0) };
                    for (int i = 0; i < cane.Length - 1; i++)
                    {
                        Vector3 half = (cane[i] + cane[i + 1]) / 2;
                        m.Tube(new[] { cane[i], half }, 0.072f, 0.072f, red, 12, 1).Tube(new[] { half, cane[i + 1] }, 0.07f, 0.07f, cream, 12, 1);
                    }
                    Bow(m, V(0.12f, -0.52f, -0.06f), 0.22f, Paint.Plain(0x1F6B43, 0.6f));
                    break;
                case Ornament.Bell:
                    m.Lathe(V(0, -0.86f, 0), new[] { new Vector2(0.3f, 0.04f), new Vector2(0.42f, 0), new Vector2(0.43f, 0.05f), new Vector2(0.34f, 0.16f), new Vector2(0.27f, 0.36f), new Vector2(0.22f, 0.56f), new Vector2(0.12f, 0.68f), new Vector2(0, 0.71f) }, gold, 28);
                    m.Lathe(V(0, -0.86f, 0), new[] { new Vector2(0, 0.5f), new Vector2(0.2f, 0.4f), new Vector2(0.3f, 0.04f) }, Paint.Steel(0x9A6A22), 28, Quaternion.identity);
                    m.Ball(V(0, -0.9f, 0), 0.11f, Paint.Light(0xFFD27A, 1.2f), 3);
                    Bow(m, V(0, -0.17f, -0.1f), 0.3f, red);
                    break;
                case Ornament.Icicle:
                    for (int i = 0; i < 9; i++)
                    {
                        float r = 0.17f * (1 - i / 9f) + 0.012f;
                        m.Ball(V(Mathf.Cos(i * 1.3f) * r * 0.22f, -0.14f - i * 0.1f, Mathf.Sin(i * 1.3f) * r * 0.22f), V(r, 0.1f, r), IceWalls.Ice(0xB7E2FA, 0.5f), 2);
                    }
                    break;
                case Ornament.Gingerbread:
                    Paint cake = Paint.Plaster(0xA8642F), icing = Paint.Plain(0xFFF6EA, 0.6f);
                    m.Ball(V(0, -0.27f, 0), V(0.2f, 0.19f, 0.075f), cake, 3).Ball(V(0, -0.62f, 0), V(0.2f, 0.25f, 0.075f), cake, 3);
                    foreach (int s in new[] { -1, 1 })
                    {
                        m.Ball(V(s * 0.23f, -0.52f, 0), V(0.17f, 0.085f, 0.07f), cake, 3, 0, 1, Quaternion.Euler(0, 0, s * 18));
                        m.Ball(V(s * 0.12f, -0.87f, 0), V(0.1f, 0.17f, 0.07f), cake, 3, 0, 1, Quaternion.Euler(0, 0, s * 14));
                        foreach (int z in new[] { -1, 1 })
                        {
                            m.Ball(V(s * 0.07f, -0.24f, z * 0.066f), 0.025f, Paint.Plain(0x2A1A14, 0.6f), 2).Ball(V(0, -0.56f - s * 0.06f, z * 0.074f), 0.03f, red, 2);
                            m.Tube(new[] { V(s * 0.27f, -0.46f, z * 0.05f), V(s * 0.3f, -0.51f, z * 0.06f), V(s * 0.28f, -0.57f, z * 0.05f) }, 0.014f, 0.014f, icing, 6, 3);
                            m.Tube(new[] { V(s * 0.05f, -0.93f, z * 0.05f), V(s * 0.12f, -0.95f, z * 0.06f), V(s * 0.19f, -0.91f, z * 0.05f) }, 0.014f, 0.014f, icing, 6, 3);
                        }
                    }
                    foreach (int z in new[] { -1, 1 }) m.Tube(new[] { V(-0.08f, -0.31f, z * 0.066f), V(0, -0.35f, z * 0.07f), V(0.08f, -0.31f, z * 0.066f) }, 0.013f, 0.013f, icing, 6, 4);
                    break;
                case Ornament.PaperFlake:
                    for (int i = 0; i < 6; i++)
                    {
                        Quaternion q = Quaternion.Euler(0, 0, i * 60);
                        Paint paper = Paint.Light(0xDDEBFF, 0.35f);
                        m.Box(V(0, -0.54f, 0) + q * V(0, 0.22f, 0), V(0.055f, 0.44f, 0.03f), paper, 0.008f, q);
                        foreach (int s in new[] { -1, 1 })
                        {
                            m.Box(V(0, -0.54f, 0) + q * V(s * 0.075f, 0.3f, 0), V(0.04f, 0.2f, 0.028f), paper, 0.008f, q * Quaternion.Euler(0, 0, s * -52));
                            m.Box(V(0, -0.54f, 0) + q * V(s * 0.05f, 0.17f, 0), V(0.036f, 0.14f, 0.028f), paper, 0.008f, q * Quaternion.Euler(0, 0, s * -52));
                        }
                    }
                    m.Cylinder(V(0, -0.54f, 0.03f), 0.075f, 0.075f, 0.06f, gold, 6, Quaternion.Euler(-90, 0, 0));
                    break;
                default:
                    // A candle in a small brass lantern, so nobody has to call the fire brigade.
                    m.Lathe(V(0, -0.34f, 0), new[] { new Vector2(0.27f, 0), new Vector2(0.3f, 0.03f), new Vector2(0.2f, 0.12f), new Vector2(0.07f, 0.22f), new Vector2(0, 0.24f) }, gold, 8).Cylinder(V(0, -0.98f, 0), 0.27f, 0.25f, 0.08f, gold, 8);
                    for (int i = 0; i < 4; i++) m.Tube(new[] { Quaternion.Euler(0, i * 90, 0) * V(0.23f, -0.92f, 0), Quaternion.Euler(0, i * 90, 0) * V(0.24f, -0.32f, 0) }, 0.018f, 0.018f, gold, 6, 1);
                    m.Cylinder(V(0, -0.92f, 0), 0.11f, 0.1f, 0.3f, Paint.Light(0xFFDCA8, 0.7f), 14);
                    m.Lathe(V(0, -0.62f, 0), new[] { new Vector2(0, 0), new Vector2(0.05f, 0.05f), new Vector2(0.045f, 0.1f), new Vector2(0.015f, 0.18f), new Vector2(0, 0.21f) }, Paint.Light(0xFFB04A, 7), 10);
                    break;
            }
            return m.Build(type.ToString());
        }

        static void Bow(MeshBuilder m, Vector3 at, float size, Paint paint)
        {
            foreach (int s in new[] { -1, 1 })
            {
                m.Tube(new[] { at, at + new Vector3(s * size * 0.55f, size * 0.42f, 0), at + new Vector3(s * size, size * 0.1f, 0), at + new Vector3(s * size * 0.55f, -size * 0.12f, 0), at }, size * 0.13f, size * 0.13f, paint, 8, 4);
                m.Tube(new[] { at, at + new Vector3(s * size * 0.3f, -size * 0.5f, 0), at + new Vector3(s * size * 0.5f, -size, 0) }, size * 0.12f, size * 0.09f, paint, 8, 4);
            }
            m.Ball(at + Vector3.back * size * 0.08f, size * 0.2f, paint, 2);
        }

        // ---- Events ----

        bool Touches { get { return game.S.Won && game.Height >= Tuning.StarHeight; } }

        /// <summary>The height the tree should have now. A finished tree stretches those last metres to the star.</summary>
        float Goal() { return Touches && (finale < 0 || finale > ClimbAt) ? StarPosition.y - 4.5f : Shown(game.Height); }

        /// <summary>Jumps to the state of a new or loaded game.</summary>
        public void Bind(Game g)
        {
            game = g;
            waveAge = fallAge = finale = -1;
            g.Deposited += _ => { if (finale < 0) StartWave(1.2f); };
            g.Won += () => { finale = 0; waveAge = -1; starKick.Velocity = 1; };
            Stand(Goal());
            foreach (Hung h in hung) Destroy(h.Thing.gameObject);
            hung.Clear();
            counted = 0;
            Hang(false);
            starKick = new Spring();
        }

        /// <summary>Every layer at rest at this height.</summary>
        void Stand(float h)
        {
            top = h;
            foreach (Layer l in layers)
            {
                l.Aim = h;
                l.Height = new Spring { Value = h };
                l.Puff = l.TiltX = l.TiltZ = l.Twist = new Spring();
                l.Broken = false;
                l.Passed = true;
                l.Bright = 0;
            }
            tip = new Spring { Value = h };
            twigUp = new Spring { Value = 1 };
            cut = true;
        }

        void StartWave(float delay)
        {
            waveAge = -delay;
            float before = top, after = Goal();
            waveStrength = Mathf.Clamp(0.45f + 3 * (after / Mathf.Max(1, before) - 1), 0.45f, 1.3f);
            waveSpeed = 1 / (0.75f + 0.12f * Mathf.Pow(after, 0.45f));
            foreach (Layer l in layers) l.Passed = false;
        }

        /// <summary>The player has just replanted: the old tree goes, the twig comes.</summary>
        public void Replanted()
        {
            waveAge = finale = -1;
            fallAge = 0;
            fallFrom = top;
            fallTime = 1.15f + Mathf.Min(0.75f, top / 160);
            // Away from the player.
            fallWay = -new Vector3(game.S.PlayerX, 0, game.S.PlayerZ).normalized;
            counted = 0;
            foreach (Hung h in hung) { h.Loose = true; h.Landed = false; h.Speed = Vector3.zero; h.Flying = false; }
            Sound.PlayAt("Wood", Vector3.up * 3, 1, 0.45f, 20);
            Sound.PlayAt("Servo", Vector3.up * 3, 0.5f, 0.4f, 20);
        }

        /// <summary>The player has just chosen an ornament: new ones fly in from the hands.</summary>
        public void RefreshBaubles() { Hang(true); }

        void Hang(bool fly)
        {
            var have = new int[ornaments.Length];
            foreach (Hung h in hung) if (!h.Loose) have[h.Type]++;
            int added = 0;
            for (int type = 0; type < ornaments.Length; type++)
                for (int k = have[type]; k < game.S.Ornaments[type] * HungPerOrnament && hung.Count < MostHung; k++, added++)
                {
                    var h = new Hung { Type = type, Thing = Kit.Make("Ornament", ornaments[type], transform), Share = Mathf.Repeat(0.09f + counted * 0.618f, 1), Angle = counted * 2.399f };
                    counted++;
                    if (fly)
                    {
                        // Out of the player's hands, one after the other.
                        var hands = new Vector3(game.S.PlayerX, 1.25f, game.S.PlayerZ);
                        h.From = h.At = hands + (new Vector3(game.S.BallX, 0, game.S.BallZ) - new Vector3(hands.x, 0, hands.z)).normalized * 0.5f;
                        h.Flying = true;
                        h.Flight = -0.25f - added * 0.17f;
                        h.Thing.localScale = Vector3.zero;
                    }
                    hung.Add(h);
                }
        }

        // ---- Every frame ----

        public void Tick(Frame f)
        {
            float dt = f.Dt;
            time += dt;
            if (finale >= 0) TickFinale(dt);
            if (fallAge >= 0) TickFall(dt);
            // -1 means no wave; a new one starts at a delay shorter than that.
            if (waveAge != -1) waveAge += dt;
            float front = waveAge <= 0 ? -1 : waveAge * waveSpeed * 1.25f;
            if (front > 1.6f) waveAge = -1;
            float goal = fallAge >= 0 ? fallFrom : Goal();
            bool growing = waveAge != -1;

            // Wind comes in gusts; big trees are slower and stiffer.
            float slow = 1 / (1 + goal * 0.012f), gust = 0.35f + 0.9f * Mathf.PerlinNoise(time * 0.13f, 7), lean = (0.6f + 2.2f * slow) * gust;
            Quaternion turn = Quaternion.identity;
            float curve = 0;
            Vector3 axis = Vector3.Cross(Vector3.up, fallWay);
            if (fallAge >= 0)
            {
                float a = FallAngle(out curve);
                turn = Quaternion.AngleAxis(a, axis);
            }

            tip.To(growing && front < 1 ? tip.Value : goal, 1.1f, 0.35f, dt);
            // The twig turns into a tree in one go, so the two never stand side by side for long.
            if (cut) grownUp = tip.Value > 2.4f ? 1 : 0;
            grownUp = Mathf.MoveTowards(grownUp, tip.Value > 2.4f ? 1 : 0, dt * 1.8f);
            float leaves = Kit.OutBack(grownUp, 1.2f);
            TickTwig(goal, dt, leaves);
            Vector3 at = Vector3.zero;
            float before = 0;
            top = tip.Value;
            float wide0 = Mathf.Min(0.045f * Width(top), 2);
            foot.gameObject.SetActive(leaves > 0.02f && !layers[0].Broken);
            float crouch = finale >= 0 && finale < ClimbAt ? 1 - 0.045f * Kit.Smooth(finale / ClimbAt) : 1;
            for (int i = 0; i < MaxLayers; i++)
            {
                Layer l = layers[i];
                float n = LayersAt(l.Aim), share = i / n;
                if (!growing || front >= share)
                {
                    l.Aim = goal;
                    if (growing && !l.Passed) Pass(l, i);
                }
                l.Passed |= !growing;
                float h = l.Height.To(l.Aim, Mathf.Lerp(0.8f, 1.9f, slow), 0.3f, dt) * crouch;
                n = LayersAt(h);
                float grown = Mathf.Clamp01(n - i) * leaves;
                bool show = grown > 0.02f && !l.Broken;
                if (l.Shown != show || cut) { l.Shown = show; l.Node.gameObject.SetActive(show); }
                float low = FootOf(i, n), y = h * low, space = h * (FootOf(i + 1, n) - low);
                at += turn * Vector3.up * (y - before);
                before = y;
                float phase = time * (0.5f + 1.1f * slow) - i * 0.33f, wx = Mathf.Sin(phase), wz = Mathf.Sin(phase * 0.73f + 2);
                turn = turn * Quaternion.Euler(lean * wx / n, 0, lean * (0.7f + wz) / n);
                if (curve != 0) turn = Quaternion.AngleAxis(curve / n, axis) * turn;
                if (!show) continue;

                float puff = l.Puff.To(0, Mathf.Lerp(1.3f, 3, slow), 0.22f, dt), wobble = 1.6f * slow + 0.5f;
                float radius = 0.34f * Width(h) * (1 - 0.92f * (low - 0.1f) / 0.86f) * l.Wide * grown * (1 + puff);
                float high = Mathf.Min(space * 2.5f, Mathf.Max(space, h * 1.01f - y));
                l.Radius = radius;
                l.Up = high;
                l.Node.SetLocalPositionAndRotation(at, turn);
                l.Ring.localRotation = Quaternion.Euler(l.TiltX.To(wobble * gust * Mathf.Sin(phase * 1.7f + l.Seed), 1.2f + 2 * slow, 0.16f, dt), i * 137.5f + l.Twist.To(0, 1 + 1.5f * slow, 0.16f, dt), l.TiltZ.To(wobble * gust * Mathf.Cos(phase * 1.3f + l.Seed), 1.2f + 2 * slow, 0.16f, dt));
                l.Ring.localScale = new Vector3(radius, high * (1 - puff * 0.6f), radius);
                float thick = Mathf.Lerp(wide0, 0.05f * wide0 + 0.01f, y / Mathf.Max(1, top)) * Mathf.Min(1, grown * 2);
                l.Trunk.localScale = new Vector3(thick, space, thick);
                if (i == 0)
                {
                    foot.localRotation = l.Node.localRotation;
                    foot.localScale = new Vector3(wide0, y, wide0);
                }
                int fine = radius < 1.5f ? 0 : radius < 7 ? 1 : 2;
                if (l.Fine != fine)
                {
                    l.Fine = fine;
                    l.Needles.sharedMesh = rings[fine][i % 2];
                    l.Lights.sharedMesh = strings[fine];
                }
                Shine(l, i, share, front, f.Eye, dt);
            }
            cut = false;
            halos.Show();
            Illuminate(f, front);
            TickHung(f);
            TickStar(f);
        }

        void Pass(Layer l, int i)
        {
            l.Passed = true;
            l.Puff.Velocity += 1.5f * waveStrength;
            l.Twist.Velocity += (i % 2 == 0 ? 90 : -90) * waveStrength * (0.6f + 0.4f * Random.value);
            l.TiltX.Velocity += Random.Range(-70f, 70f) * waveStrength;
            l.TiltZ.Velocity += Random.Range(-70f, 70f) * waveStrength;
            // The jolt shakes snow and glitter out of the branches.
            Vector3 middle = l.Node.position;
            for (int k = 0; k < 7; k++)
            {
                Vector3 way = Quaternion.Euler(0, k * 51 + Random.Range(0, 50f), 0) * Vector3.forward, rim = middle + way * l.Radius * 0.9f;
                Effects.Snow.Spawn(rim, way * (0.4f + l.Radius * 0.12f) + Vector3.down * 0.4f, 0.1f + l.Radius * 0.22f, Random.Range(0.9f, 1.6f), Effects.Powder(0.4f));
                if (k % 2 == 0) Effects.Throw(Bit.Snow, rim, way * (0.5f + l.Radius * 0.1f), 0.03f + l.Radius * 0.028f, 1.4f + l.Radius * 0.03f);
                for (int s = 0; s < 3; s++)
                    Effects.Sparks.Spawn(rim + Random.insideUnitSphere * l.Radius * 0.3f, way * (0.6f + l.Radius * 0.25f) + Vector3.up * (0.6f + l.Radius * 0.15f), 0.06f + l.Radius * 0.05f, Random.Range(0.5f, 1.2f), new Color(1, 0.75f, 0.4f, 0.8f));
            }
            Sound.PlayAt("Bell", middle, 0.3f * waveStrength, 0.95f + 0.05f * i, 4 + l.Radius, 0.07f);
        }

        /// <summary>Bulbs of one layer: slow waves of twinkling, plus the wave of light after a deposit.</summary>
        void Shine(Layer l, int i, float share, float front, Vector3 eye, float dt)
        {
            float target = 0;
            if (front > 0) target = 1.7f * waveStrength * Mathf.Exp(-Mathf.Pow((share - front) * 5, 2));
            if (finale > TouchAt) target = Mathf.Max(target, 2.2f * Mathf.Exp(-Mathf.Pow((share - 1 + (finale - TouchAt) / (LandAt - TouchAt - 0.4f)) * 5, 2)));
            float dim = finale >= 0 && finale < ClimbAt ? 1 - 0.75f * Kit.Smooth(finale / ClimbAt) : fallAge >= 0 ? Mathf.Clamp01(1.4f - fallAge * 1.6f) * (0.5f + 0.5f * Mathf.PerlinNoise(fallAge * 8, i)) : 1;
            l.Bright = Mathf.Lerp(l.Bright, target, Kit.Damp(target > l.Bright ? 14 : 3.5f, dt));
            float calm = 0.8f + 0.2f * Mathf.Sin(time * 1.3f - i * 0.55f);
            l.Glow.SetFloat("_GlowScale", (calm + l.Bright) * dim);
            Vector3[] spots = bulbs[l.Fine];
            Matrix4x4 m = l.Ring.localToWorldMatrix;
            float size = Mathf.Max(0.1f, l.Radius * (l.Fine == 0 ? 0.16f : l.Fine == 1 ? 0.12f : 0.1f)), least = Vector3.Distance(l.Node.position, eye) * 0.0045f;
            size = Mathf.Max(size, least) * (1 + l.Bright * 0.35f);
            for (int k = 0; k < spots.Length; k++)
            {
                Color c = bulbColours[l.Fine][k];
                // Waves run diagonally up the tree; no bulb ever goes quite dark.
                float twinkle = 0.62f + 0.38f * Mathf.Sin(time * 1.6f - i * 0.5f + k * 1.9f);
                c.a = Mathf.Clamp01((0.3f * twinkle + 0.22f * l.Bright) * dim);
                if (l.Bright > 0.2f) c = Color.Lerp(c, new Color(1, 0.8f, 0.5f, c.a), l.Bright * 0.35f);
                halos.Add(m.MultiplyPoint3x4(spots[k]), size, c);
            }
        }

        /// <summary>Real light: the tree is lit warmly on the side the player sees, and the wave carries its own lamp.</summary>
        void Illuminate(Frame f, float front)
        {
            Vector3 way = f.Eye;
            way.y = 0;
            way = way.sqrMagnitude > 0.01f ? way.normalized : Vector3.back;
            float dim = fallAge >= 0 ? Mathf.Clamp01(1 - fallAge * 1.5f) : finale >= 0 && finale < ClimbAt ? 1 - 0.6f * Kit.Smooth(finale / ClimbAt) : 1;
            for (int i = 0; i < shine.Length; i++)
            {
                bool under = i == shine.Length - 1;
                float share = under ? 0.035f : 0.22f + i * 0.27f, r = 0.34f * Width(top) * (1.15f - share * 0.7f), range = 1.5f + r * 3.4f;
                Vector3 side = under ? way * 0.35f : Quaternion.Euler(0, (i - 1) * 38, 0) * way;
                shine[i].transform.position = side * r * 1.5f + Vector3.up * top * share;
                shine[i].range = range;
                shine[i].intensity = range * range * 0.075f * dim;
                shine[i].enabled = dim > 0.01f;
            }
            float down = finale > TouchAt && finale < LandAt + 0.3f ? 1 - (finale - TouchAt) / (LandAt - TouchAt - 0.4f) : -1, share2 = down > -0.5f ? down : front;
            bool on = share2 > 0 && share2 < 1.1f;
            wave.enabled = on;
            if (!on) return;
            float reach = 2 + 0.34f * Width(top) * 4;
            wave.transform.position = Vector3.up * top * Mathf.Lerp(0.05f, 1, share2) + way * 0.34f * Width(top) * (1.3f - share2 * 0.9f);
            wave.range = reach;
            wave.intensity = reach * reach * 0.2f * (down > -0.5f ? 1.2f : waveStrength) * Mathf.Sin(Mathf.Clamp01(share2 / 1.1f) * Mathf.PI);
        }

        void TickTwig(float goal, float dt, float leaves)
        {
            bool show = grownUp < 0.6f && fallAge < 0;
            if (twig.gameObject.activeSelf != show) twig.gameObject.SetActive(show);
            if (!show) return;
            float up = twigUp.To(1, 1.6f, 0.25f, dt), size = tip.Value * Mathf.Max(0.001f, up) * (1 - grownUp);
            // It trembles in every gust.
            twig.localRotation = Quaternion.Euler(3 * Mathf.Sin(time * 2.1f) + 1.2f * Mathf.Sin(time * 5.3f) + tip.Velocity * 3, 0, 4 * Mathf.Sin(time * 1.7f + 1));
            twig.localScale = new Vector3(size * (2 - up) * 0.95f, size, size * (2 - up) * 0.95f);
            if (leaves < 0.5f) halos.Add(twig.TransformPoint(new Vector3(0.065f, 0.89f, 0.14f)), 0.34f, new Color(1, 0.3f, 0.2f, 0.45f));
        }

        // ---- Ornaments ----

        void TickHung(Frame f)
        {
            float dt = f.Dt;
            for (int i = hung.Count - 1; i >= 0; i--)
            {
                Hung h = hung[i];
                if (h.Loose) { if (Drop(h, dt)) { Destroy(h.Thing.gameObject); hung.RemoveAt(i); } continue; }
                if (dt <= 0 && h.Size > 0) continue;
                float n = LayersAt(top);
                Layer l = layers[Mathf.Clamp(Mathf.FloorToInt((0.04f + h.Share * 0.8f) * n), 0, MaxLayers - 2)];
                Vector3 hook = l.Shown ? l.Ring.TransformPoint(new Vector3(Mathf.Cos(h.Angle) * 0.95f, -0.055f, Mathf.Sin(h.Angle) * 0.95f)) : new Vector3(0, top * 0.5f, 0);
                float size = Mathf.Max(0.05f, Mathf.Min(0.062f * Width(top), 0.34f * l.Radius + 0.05f)) * (0.85f + 0.3f * Mathf.Repeat(h.Share * 7, 1));
                h.Size = size;
                Vector3 before = h.At;
                if (h.Flying)
                {
                    if (Arrive(h, hook, size, dt)) continue;
                }
                else h.At = before == Vector3.zero || cut ? hook : Vector3.Lerp(before, hook, Kit.Damp(16, dt));
                // It hangs, so it lags behind the branch and swings on.
                Vector3 pull = before == Vector3.zero || dt <= 0 ? Vector3.zero : (h.At - before) / dt / Mathf.Max(0.2f, size);
                float beat = Mathf.Clamp(1.1f / Mathf.Sqrt(size), 0.45f, 2.6f);
                float gust = 5 * Mathf.PerlinNoise(time * 0.4f, h.Angle);
                float x = h.X.To(Mathf.Clamp(-pull.z * 12, -50, 50) + gust * Mathf.Sin(time * 1.3f + h.Angle), beat, 0.09f, dt), z = h.Z.To(Mathf.Clamp(pull.x * 12, -50, 50) + gust * Mathf.Cos(time * 1.1f + h.Angle), beat, 0.09f, dt);
                h.Thing.SetPositionAndRotation(h.At, Quaternion.Euler(x, 0, z) * Quaternion.Euler(0, 90 - h.Angle * Mathf.Rad2Deg + x * 0.6f, 0));
                h.Thing.localScale = Vector3.one * size;
            }
        }

        /// <summary>The flight from the player's hands to the branch. True while it is still on the way.</summary>
        bool Arrive(Hung h, Vector3 hook, float size, float dt)
        {
            float was = h.Flight;
            h.Flight += dt;
            if (h.Flight < 0) return true;
            float far = Vector3.Distance(h.From, hook), seconds = 0.95f + Mathf.Min(0.9f, far * 0.012f), u = h.Flight / seconds;
            if (was < 0) Sound.PlayAt("Pop", h.From, 0.4f, 1.3f, 3);
            if (u < 1)
            {
                float e = Kit.Smooth(Mathf.Pow(u, 0.85f));
                Vector3 round = Quaternion.AngleAxis(e * 300 + h.Angle * 57, Vector3.up) * Vector3.forward * (Mathf.Sin(e * Mathf.PI) * (0.5f + far * 0.06f));
                h.At = Vector3.Lerp(h.From, hook, e) + Vector3.up * (0.8f + far * 0.22f) * Mathf.Sin(e * Mathf.PI) + round;
                float grow = Mathf.Lerp(Mathf.Min(size, 0.3f), size, e) * Kit.OutBack(u * 5);
                h.Thing.SetPositionAndRotation(h.At, Quaternion.Euler(25 * Mathf.Sin(u * 20), u * 720 + h.Angle * 50, 25 * Mathf.Cos(u * 17)));
                h.Thing.localScale = Vector3.one * grow;
                int trail = Mathf.Max(1, Mathf.RoundToInt(dt * 90));
                for (int k = 0; k < trail; k++) Effects.Sparks.Spawn(h.At + Vector3.down * grow * 0.5f + Random.insideUnitSphere * grow * 0.35f, Random.insideUnitSphere * 0.4f, 0.05f + grow * 0.22f, Random.Range(0.35f, 0.8f), new Color(1, 0.76f, 0.4f, 0.75f));
                return true;
            }
            h.Flying = false;
            h.At = hook;
            h.X.Velocity = Random.Range(260f, 420f) * (Random.value < 0.5f ? -1 : 1);
            h.Z.Velocity = Random.Range(160f, 320f) * (Random.value < 0.5f ? -1 : 1);
            Effects.Sparks.Burst(14, hook, size * 0.3f, Vector3.zero, 1 + size * 2, 0.06f + size * 0.22f, 0.7f, new Color(1, 0.8f, 0.45f, 0.9f));
            Effects.Snow.Burst(4, hook, size * 0.4f, Vector3.down * 0.4f, 0.5f + size * 0.3f, 0.1f + size * 0.6f, 0.9f, Effects.Powder(0.4f));
            Sound.PlayAt("Bell", hook, 0.6f, 1 + 0.5f * h.Share, 6, 0.05f);
            return false;
        }

        /// <summary>Falls off the dying tree and bounces. True once it is gone.</summary>
        bool Drop(Hung h, float dt)
        {
            if (fallAge >= 0 && fallAge < 0.35f + h.Share * 0.5f) { h.At += Random.insideUnitSphere * h.Size * 0.02f; h.Thing.position = h.At; return false; }
            if (h.Speed == Vector3.zero) h.Speed = fallWay * Random.Range(1f, 5f) + Random.insideUnitSphere * 2.5f + Vector3.up * 2;
            h.Speed.y -= 16 * dt;
            h.At += h.Speed * dt;
            h.Thing.position = h.At;
            h.Thing.Rotate(new Vector3(310, 170, 90) * dt * (h.Landed ? 0.4f : 1), Space.World);
            if (h.At.y < h.Size * 0.6f && h.Speed.y < 0)
            {
                if (!h.Landed) { h.Size *= 0.999f; Sound.PlayAt("Bell", h.At, 0.3f, 1.3f, 4, 0.06f); }
                h.Landed = true;
                h.At.y = h.Size * 0.6f;
                h.Speed = new Vector3(h.Speed.x * 0.6f, -h.Speed.y * 0.42f, h.Speed.z * 0.6f);
                Effects.Snow.Burst(2, h.At, h.Size * 0.3f, Vector3.up, 0.8f, 0.1f + h.Size * 0.6f, 0.7f, Effects.Powder(0.4f));
            }
            if (!h.Landed) return false;
            float s = h.Thing.localScale.x - dt * h.Size * 0.9f;
            h.Thing.localScale = Vector3.one * Mathf.Max(0, s);
            return s <= 0;
        }

        // ---- Replanting ----

        /// <summary>Creaks over a little, hangs there, then goes. The curve lets the top lag behind and whip down last.</summary>
        float FallAngle(out float curve)
        {
            float t = fallAge;
            if (t < 0.95f)
            {
                curve = 5 * Mathf.Sin(t / 0.95f * Mathf.PI * 0.5f);
                return -3.5f * Mathf.Sin(Mathf.Clamp01(t / 0.45f) * Mathf.PI) + 5 * Kit.Smooth((t - 0.4f) / 0.5f) + 0.5f * Mathf.Sin(t * 45) * (1 - t);
            }
            float u = Mathf.Clamp01((t - 0.95f) / fallTime);
            curve = Mathf.Lerp(5, -26, Kit.Smooth(u * 2.2f)) * (1 - Kit.In((u - 0.4f) / 0.6f));
            return Mathf.Lerp(5, 89, Mathf.Pow(u, 2.3f));
        }

        void TickFall(float dt)
        {
            float before = fallAge;
            fallAge += dt;
            float land = 0.95f + fallTime;
            jingleIn -= dt;
            if (fallAge < land && jingleIn < 0)
            {
                jingleIn = 0.28f;
                Sound.PlayAt("Wood", Vector3.up * 2, 0.8f, 0.5f + fallAge * 0.12f, 12, 0.1f);
            }
            // Snow slides off while it goes.
            foreach (Layer l in layers)
            {
                if (!l.Shown || l.Broken) continue;
                if (Random.value < dt * 9) Effects.Snow.Burst(2, l.Node.position, l.Radius * 0.7f, Vector3.down, 0.5f + l.Radius * 0.1f, 0.15f + l.Radius * 0.3f, 1.2f, Effects.Powder(0.4f));
                bool down = fallAge > land || fallAge > 1.4f && l.Node.position.y < l.Radius * 0.75f;
                if (down) Break(l);
            }
            if (before < land && fallAge >= land)
            {
                Vector3 middle = fallWay * fallFrom * 0.45f;
                Effects.Jolt(fallWay * Mathf.Min(fallFrom, 25), 14);
                Sound.PlayAt("Slam", middle, 1, 0.5f, 30);
                Sound.PlayAt("Burst", middle, 1, 0.6f, 30);
            }
            if (fallAge < land + 0.75f) return;
            // The next one. Same procedure as every quarter.
            fallAge = -1;
            Stand(Goal());
            twigUp = new Spring { Value = 0, Velocity = 5 };
            Effects.Snow.Burst(9, Vector3.up * 0.2f, 0.4f, Vector3.up, 1.3f, 0.5f, 0.9f, Effects.Powder(0.6f));
            Effects.Scatter(Bit.Snow, 8, Vector3.up * 0.2f, 0.3f, Vector3.up * 2.6f, 1.4f, 0.09f, 1);
            Effects.Sparks.Burst(12, Vector3.up, 0.4f, Vector3.up, 1, 0.08f, 1, new Color(1, 0.75f, 0.4f, 0.8f));
            Sound.PlayAt("Pop", Vector3.up, 0.9f, 1.3f, 8);
            Sound.PlayAt("Bell", Vector3.up, 0.6f, 1.5f, 8);
            Hang(false);
        }

        /// <summary>A layer hits the ground and goes up in snow and needles.</summary>
        void Break(Layer l)
        {
            l.Broken = true;
            Vector3 at = l.Node.position;
            float r = l.Radius;
            at.y = Mathf.Max(0.2f, Mathf.Min(at.y, r * 0.5f));
            Effects.Snow.Burst(9, at, r * 0.8f, Vector3.up * (0.8f + r * 0.12f), 1 + r * 0.5f, 0.4f + r * 0.75f, 1.6f, Effects.Powder(0.55f));
            Effects.Mist.Burst(4, at, r * 0.8f, Vector3.up * 0.4f, 0.5f + r * 0.35f, 1 + r * 1.3f, 2.8f, Effects.Powder(0.3f));
            Effects.Scatter(Bit.Needles, 9, at, r * 0.7f, Vector3.up * (2.5f + r * 0.35f), 2 + r * 0.4f, 0.12f + r * 0.13f, 1.7f);
            Effects.Scatter(Bit.Snow, 6, at, r * 0.7f, Vector3.up * (2.5f + r * 0.3f), 2 + r * 0.35f, 0.06f + r * 0.08f, 1.7f);
            Effects.Scatter(Bit.Splinter, 3, at, r * 0.4f, Vector3.up * 4, 3, 0.2f + r * 0.13f, 1.7f);
            Effects.Jolt(at, 1 + r * 0.6f);
            Sound.PlayAt("Burst", at, 0.6f, 1.1f - Mathf.Min(0.5f, r * 0.03f), 6 + r, 0.08f);
        }

        // ---- The ending ----

        void TickFinale(float dt)
        {
            float before = finale;
            finale += dt;
            if (before < ClimbAt && finale >= ClimbAt)
            {
                StartWave(0);
                waveStrength = 1.3f;
                // The light reaches the top as the tip touches the star.
                waveSpeed = 0.8f / (TouchAt - ClimbAt - 0.35f);
            }
            if (before < TouchAt && finale >= TouchAt) starKick.Velocity += 5.5f;
            if (before < 10.3f && finale >= 10.3f) starKick.Velocity += 6;
            if (finale > 20) finale = -1;
        }

        // ---- The star ----

        Transform star, rays;
        Mesh starMesh;
        Sprites halo;
        Spring starKick;
        readonly Vector3[] starPoints = new Vector3[30];
        readonly Color[] starColours = new Color[30];

        /// <summary>The star has no fog and no lighting of the engine: it has to be seen from the far end of the village.</summary>
        void BuildStar()
        {
            var bright = new Material(Kit.Soft) { mainTexture = Texture2D.whiteTexture };
            bright.SetColor("_Tint", new Color(2.3f, 2.3f, 2.3f, 1));
            Vector2[] rim = Models.Star5(1, 0.44f);
            var uvs = new Vector2[30];
            var triangles = new int[30];
            for (int i = 0; i < 10; i++)
            {
                starPoints[i * 3] = new Vector3(0, 0, -0.42f);
                starPoints[i * 3 + 1] = rim[i];
                starPoints[i * 3 + 2] = rim[(i + 1) % 10];
            }
            for (int i = 0; i < 30; i++) { uvs[i] = Vector2.one * 0.5f; triangles[i] = i; starColours[i] = Color.white; }
            starMesh = new Mesh { name = "Star", vertices = starPoints, uv = uvs, colors = starColours, triangles = triangles };
            starMesh.RecalculateNormals();
            star = Kit.Make("North Star", starMesh, transform, StarPosition, bright);

            // Rays: long soft triangles around the star, bright at the root.
            var points = new List<Vector3>();
            var rayUvs = new List<Vector2>();
            var colours = new List<Color>();
            var index = new List<int>();
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI / 7 + 0.13f * Mathf.Sin(i * 5), length = i % 2 == 0 ? 5.6f + Mathf.Sin(i * 3) : 3.4f + Mathf.Sin(i * 7) * 0.6f, half = i % 2 == 0 ? 0.075f : 0.12f;
                Vector3 way = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0), side = new Vector3(way.y, -way.x, 0);
                int n = points.Count;
                points.Add(way * 0.3f - side * half * 0.6f); points.Add(way * 0.3f + side * half * 0.6f); points.Add(way * length + side * half * 2.4f); points.Add(way * length - side * half * 2.4f);
                rayUvs.Add(new Vector2(0, 0.5f)); rayUvs.Add(new Vector2(1, 0.5f)); rayUvs.Add(new Vector2(1, 1)); rayUvs.Add(new Vector2(0, 1));
                for (int k = 0; k < 4; k++) colours.Add(new Color(1, 0.72f, 0.36f, i % 2 == 0 ? 0.3f : 0.2f));
                index.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            var mesh = new Mesh { name = "Rays" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, rayUvs);
            mesh.SetColors(colours);
            mesh.SetTriangles(index, 0);
            mesh.RecalculateNormals();
            rays = Kit.Make("Rays", mesh, transform, StarPosition, new Material(Kit.Glow));
            halo = new Sprites("Star halo", transform, Kit.Glow, 4);
        }

        void TickStar(Frame f)
        {
            float kick = starKick.To(0, 0.9f, 0.28f, f.Dt), breath = 1 + 0.025f * Mathf.Sin(time * 0.9f), lit = finale > TouchAt ? Mathf.Clamp01((finale - TouchAt) * 2) : Touches ? 0.6f : 0;
            float size = StarSize * breath * (1 + 0.5f * kick);
            // It has one face, which always looks at the viewer while it rocks and slowly turns.
            Quaternion face = Quaternion.LookRotation(StarPosition - f.Eye);
            Quaternion rock = Quaternion.Euler(9 * Mathf.Sin(time * 0.5f), 24 * Mathf.Sin(time * 0.62f), 6 * Mathf.Sin(time * 0.37f));
            star.rotation = face * rock;
            star.localScale = Vector3.one * size;
            var sun = new Vector3(-0.45f, 0.7f, -0.55f);
            for (int i = 0; i < 10; i++)
            {
                Vector3 normal = rock * Vector3.Cross(starPoints[i * 3 + 1] - starPoints[i * 3], starPoints[i * 3 + 2] - starPoints[i * 3]).normalized;
                float light = 0.5f + 0.6f * Mathf.Clamp01(Vector3.Dot(normal, sun));
                Color c = new Color(1, 0.7f + 0.12f * light, 0.3f + 0.25f * light) * light * (1 + 0.35f * lit);
                c.a = 1;
                starColours[i * 3] = c * 1.25f;
                starColours[i * 3 + 1] = starColours[i * 3 + 2] = c;
                starColours[i * 3].a = 1;
            }
            starMesh.colors = starColours;
            // Always at least a small light in the sky, also from the outer wall.
            rays.rotation = face * Quaternion.Euler(0, 0, -time * (2.2f + 5 * lit));
            float far = Vector3.Distance(StarPosition, f.Eye), spread = Mathf.Max(size, far * 0.028f);
            rays.localScale = Vector3.one * spread * (1 + 0.9f * lit + 0.4f * Mathf.Max(0, kick));
            // From close by a wide halo would only be fog.
            float wide = Mathf.Lerp(0.35f, 1, (far - 60) / 200);
            halo.Add(StarPosition, spread * 11 * wide * (1 + 0.3f * lit), new Color(1, 0.55f, 0.2f, (0.11f + 0.07f * lit) * wide));
            halo.Add(StarPosition, spread * 4.6f * Mathf.Sqrt(wide) * (1 + 0.3f * lit), new Color(1, 0.7f, 0.35f, 0.24f + 0.12f * lit));
            halo.Show();
        }
    }
}
