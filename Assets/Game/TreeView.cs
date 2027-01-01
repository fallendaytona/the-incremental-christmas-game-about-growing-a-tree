using System.Collections.Generic;
using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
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
            public bool Shown, Passed, Broken, Near;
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

        /// <summary>Something forgotten on a branch in the lowest layer. At is its place in the ring.</summary>
        class Find
        {
            public Transform Thing;
            public Vector3 At;
            public float Seed;
        }

        Game game;
        Transform root, foot, roots, twig;
        readonly Layer[] layers = new Layer[MaxLayers];
        readonly List<Hung> hung = new List<Hung>();
        Mesh[][] rings;
        /// <summary>The lowest layer of a tree one can stand under, with everything that is to be seen in there.</summary>
        Mesh lowest;
        Find[] finds;
        Mesh[] strings, ornaments;
        Vector3[][] bulbs;
        Color[][] bulbColours;
        /// <summary>Brighter bulbs, for pictures of the tree.</summary>
        public static float BulbBoost = 1;
        Sprites halos;
        readonly Light[] shine = new Light[4];
        Light wave, inside;
        float time, top, waveAge = -1, waveSpeed, waveStrength, fallAge = -1, fallFrom, fallTime, finale = -1, jingleIn, grownUp, siftIn, slideIn;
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
            lowest = Lowest();
            Mesh trunk = Trunk(), rough = Rough("Rough trunk", 8, 0.92f);
            foot = Kit.Make("Foot", Rough("Foot", 18, 0.98f), root);
            roots = Kit.Make("Roots", Roots(), root);
            for (int i = 0; i < MaxLayers; i++)
            {
                Transform node = Kit.Group("Layer", root);
                var l = new Layer { Node = node, Seed = i * 3.7f, Wide = 0.94f + 0.12f * Mathf.PerlinNoise(i * 0.77f, 4), Glow = new Material(Kit.Surface) };
                l.Trunk = Kit.Make("Trunk", i < 3 ? rough : trunk, node);
                l.Ring = Kit.Make("Branches", null, node);
                l.Needles = l.Ring.GetComponent<MeshFilter>();
                Transform chain = Kit.Make("Lights", null, l.Ring, default, l.Glow);
                l.Lights = chain.GetComponent<MeshFilter>();
                layers[i] = l;
            }
            // Its needles glow where the bulbs are, so they follow the wave of light as well.
            layers[0].Ring.GetComponent<MeshRenderer>().sharedMaterial = layers[0].Glow;
            finds = new[] { Nest(), Badge(), Ladder() };
            // It stands on the ice of the basin.
            twig = Kit.Make("Twig", Twig(), root, Vector3.up * 0.12f);
            halos = new Sprites("Tree halos", transform, Kit.Glow, 1100);
            ornaments = new Mesh[GameState.OrnamentCount];
            for (int i = 0; i < ornaments.Length; i++) ornaments[i] = OrnamentModel((Ornament)i);
            for (int i = 0; i < shine.Length; i++) shine[i] = Lamp("Tree light", new Color(1, 0.72f, 0.42f));
            // The last one lights the crown from below. It points up, so the ground stays dark.
            Light below = shine[shine.Length - 1];
            below.type = LightType.Spot;
            below.spotAngle = 155;
            below.innerSpotAngle = 90;
            below.transform.rotation = Quaternion.LookRotation(Vector3.up);
            inside = Lamp("Light in the crown", new Color(1, 0.62f, 0.3f));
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

        /// <summary>How finely a branch is worked out: pairs of twigs, needles per side of a twig seen from above and from below,
        /// how much of the twig the needles cover, and where along the branch the twigs begin.</summary>
        struct Work
        {
            public int Twigs, Over, Below;
            public float Fill, From;
            public bool Wood, Snow;
        }

        static readonly int[][] Greens = { new[] { 0x2C6A48, 0x235A3E, 0x357552, 0x3F7F4C }, new[] { 0x265F43, 0x30704D, 0x215239, 0x3A7A56 } };

        /// <summary>A ring of drooping, snowy branches in three rows around a dark heart. It fits a cylinder with radius 1 and height 1.</summary>
        static Mesh Boughs(int count, int fine, int variant)
        {
            var m = new MeshBuilder();
            var random = new System.Random(fine * 10 + variant);
            // The heart is a hollow cone: it closes the crown, but whoever looks up sees no floor.
            m.Lathe(Vector3.zero, new[] { new Vector2(0.03f, 0.86f), new Vector2(0.16f, 0.6f), new Vector2(0.34f, 0.33f), new Vector2(0.53f, 0.09f), new Vector2(0.56f, 0.12f), new Vector2(0.36f, 0.36f), new Vector2(0.14f, 0.72f), new Vector2(0.02f, 0.98f) }, Paint.Needles(0x0E2419), 12);
            var work = new Work { Twigs = 7, Over = fine == 2 ? 3 : 4, Below = fine == 1 ? 3 : 2, Fill = 1, Snow = true };
            for (int row = 2; row >= 0; row--) Row(m, random, count, row, work, Greens[variant], null);
            return m.Build("Branches " + fine);
        }

        static void Row(MeshBuilder m, System.Random random, int count, int row, Work work, int[] greens, List<Vector3> lamps)
        {
            for (int k = 0; k < count; k++)
            {
                float a = (k + row * 0.5f + 0.22f * ((float)random.NextDouble() - 0.5f)) * Mathf.PI * 2 / count;
                float reach = (1 - 0.2f * row) * (0.9f + 0.17f * (float)random.NextDouble()), lift = row * 0.13f + 0.05f * (float)random.NextDouble();
                var spine = new Vector3[13];
                for (int j = 0; j < spine.Length; j++)
                {
                    float q = j / 12f;
                    spine[j] = Out(a, Mathf.Lerp(0.05f, reach, q), Droop(q, lift));
                }
                Bough(m, random, spine, 1.9f * Mathf.PI / count * reach, work, greens[random.Next(greens.Length)], lamps);
            }
        }

        static Vector3 Out(float angle, float r, float y) { return new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r); }

        /// <summary>Height of an outer branch along its length: steep at the trunk, hanging outside, with the tip turned up.</summary>
        static float Droop(float q, float lift) { return lift * (1 - 0.7f * q) + 0.8f * Mathf.Pow(1 - q, 1.5f) - 0.1f * q + 0.07f * Mathf.Pow(q, 5); }

        static Vector3 Along(Vector3[] line, float q)
        {
            float at = Mathf.Clamp01(q) * (line.Length - 1);
            int i = Mathf.Min((int)at, line.Length - 2);
            return Vector3.Lerp(line[i], line[i + 1], at - i);
        }

        /// <summary>One branch: twigs with needles to both sides, some with a cushion of snow. Lamps are the bulbs that shine through its needles.</summary>
        static void Bough(MeshBuilder m, System.Random random, Vector3[] spine, float wide, Work work, int green, List<Vector3> lamps)
        {
            int n = spine.Length - 1;
            Vector3 way = spine[n] - spine[0];
            way.y = 0;
            way.Normalize();
            var side = new Vector3(-way.z, 0, way.x);
            Paint top = Paint.Needles(green), wood = Paint.Bark(0x3A3A2C);
            if (work.Wood)
            {
                var line = new Vector3[5];
                for (int j = 0; j < 5; j++) line[j] = Along(spine, j * 0.235f);
                m.Tube(line, 0.019f, 0.004f, wood, 6, 2);
            }
            for (int j = 0; j <= work.Twigs * 2; j++)
            {
                // The last one is the tip of the branch itself.
                bool tip = j == work.Twigs * 2;
                float q = tip ? 0.88f : work.From + (0.93f - work.From) * (j + 0.7f * (float)random.NextDouble()) / (work.Twigs * 2);
                float full = q < 0.5f ? Mathf.Lerp(0.42f, 1, q * 2) : Mathf.Sqrt(1 - Mathf.Pow((q - 0.5f) / 0.55f, 2));
                float length = wide * full * (0.85f + 0.35f * (float)random.NextDouble());
                Vector3 from = Along(spine, q), to = from + (way * (0.65f + 0.5f * q) + side * (j % 2 == 0 ? 1 : -1)).normalized * length + Vector3.down * length * (0.2f + 0.25f * (float)random.NextDouble());
                if (tip) to = spine[n] + (spine[n] - from) * 0.45f;
                float needle = tip ? wide * 0.28f : 0.14f * length + 0.036f;
                // Young needles at the end of the branch are lighter, and here and there sugar still sticks to them.
                Paint light = Paint.Needles(Mix(green, 0x5E9A58, 0.45f * q * (float)random.NextDouble())).Frosted(work.Wood ? 0 : random.Next(7) > 0 ? 0.08f : 0.4f);
                Spray(m, from, to, needle, work.Over, work.Wood ? 0.65f : 1, q > 0.4f ? light : top, 1, null);
                Spray(m, from, to, needle * (work.Fill < 1 ? 1.15f : 1), work.Below, work.Fill, Paint.Needles(Mix(0x14352A, 0x2C6350, q * (0.4f + 0.6f * (float)random.NextDouble()))), -1, lamps);
                if (!work.Wood) continue;
                Vector3 thick = Vector3.Cross(to - from, Vector3.up).normalized * 0.0022f;
                Leaf(m, from - thick + Vector3.down * 0.003f, from + thick + Vector3.down * 0.003f, to + Vector3.down * 0.003f, wood, -1);
            }
            m.Smooth(0.3f);
            // Snow lies on the outer half of most branches, in cushions of different length.
            if (!work.Snow || random.NextDouble() < 0.38) return;
            float start = 0.36f + 0.16f * (float)random.NextDouble(), end = 0.9f + 0.1f * (float)random.NextDouble(), fat = 0.8f + 0.5f * (float)random.NextDouble();
            // Seen from close by it is lumpy.
            int parts = work.Wood ? 9 : 4;
            float lumps = (float)random.NextDouble() * 50;
            for (int j = 0; j < parts; j++)
                for (int s = -1; s <= 1; s += 2)
                {
                    Sheet(m, Cushion(j, 0), Cushion(j, s), Cushion(j + 1, s), Cushion(j + 1, 0), Paint.Snow());
                    Sheet(m, Cushion(j, s), Cushion(j, s * 2), Cushion(j + 1, s * 2), Cushion(j + 1, s), Paint.Snow());
                }
            m.Smooth(-1);

            // Across is 0 in the middle, 1 on the shoulder and 2 at the edge.
            Vector3 Cushion(int j, int across)
            {
                float u = j / (float)parts, bulge = Mathf.Sqrt(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.04f, 0.96f, u))) * fat;
                if (work.Wood) bulge *= 0.3f + 1.4f * Mathf.PerlinNoise(j * 0.7f, lumps);
                float half = wide * (across % 2 == 0 ? 0.36f : work.Wood ? 0.2f : 0.27f) * bulge;
                // With steep sides it would show from below as white blades between the needles.
                float high = work.Wood ? (across == 0 ? 0.026f : Mathf.Abs(across) == 1 ? 0.02f : 0.006f) * bulge : across == 0 ? 0.05f * bulge : Mathf.Abs(across) == 1 ? 0.036f * bulge : -half * 0.25f;
                return Along(spine, Mathf.Lerp(start, end, u)) + side * (across == 0 ? 0 : Mathf.Sign(across) * half) + Vector3.up * (high + 0.002f);
            }
        }

        /// <summary>A twig: a comb of needles on both sides and one at the end, seen from above (up 1) or from below (up -1).</summary>
        static void Spray(MeshBuilder m, Vector3 from, Vector3 to, float needle, int count, float fill, Paint paint, float up, List<Vector3> lamps)
        {
            Vector3 way = (to - from).normalized, side = Vector3.Cross(way, Vector3.up).normalized;
            float wide = fill < 1 ? 0.05f : 0.14f;
            for (int i = 0; i < count; i++)
            {
                float u = i / (float)count, length = needle * (1.2f - 0.6f * u);
                Vector3 a = At(u), b = At(u + fill / count);
                Paint p = Lit(paint, a, lamps);
                for (int s = -1; s <= 1; s += 2) Leaf(m, a, b, a + (way * 0.95f + side * s).normalized * length + Vector3.down * length * 0.2f, p, up);
            }
            Leaf(m, to - side * needle * wide, to + side * needle * wide, to + way * needle * 0.75f, Lit(paint, to, lamps), up);

            Vector3 At(float u) { return Vector3.Lerp(from, to, u) + Vector3.up * (needle * u * (1 - u)); }
        }

        /// <summary>Needles let some light through. Those near a bulb glow by themselves, which costs nothing while the game runs.</summary>
        static Paint Lit(Paint p, Vector3 at, List<Vector3> lamps)
        {
            if (lamps == null) return p;
            float warm = 0;
            foreach (Vector3 l in lamps)
            {
                float near = 1 - (l - at).sqrMagnitude / 0.026f;
                if (near > 0) warm += near * near * 0.6f;
            }
            // In steps, so that neighbours can share their corners.
            warm = Mathf.Round(Mathf.Min(1, warm) * 8) / 8;
            p.Tint = Color32.Lerp(p.Tint, new Color32(0x9A, 0x92, 0x3A, 255), warm * 0.6f);
            p.Glow = 0.65f * warm;
            return p;
        }

        static int Mix(int a, int b, float t)
        {
            int mixed = 0;
            for (int bits = 0; bits < 24; bits += 8) mixed |= Mathf.RoundToInt(Mathf.Lerp(a >> bits & 255, b >> bits & 255, t)) << bits;
            return mixed;
        }

        /// <summary>A triangle that faces up or down, whichever way round its corners are.</summary>
        static void Leaf(MeshBuilder m, Vector3 a, Vector3 b, Vector3 c, Paint paint, float up)
        {
            if (Vector3.Cross(b - a, c - a).y * up >= 0) m.Triangle(a, b, c, paint); else m.Triangle(a, c, b, paint);
        }

        /// <summary>A quad that faces up, whichever way round its corners are.</summary>
        static void Sheet(MeshBuilder m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Paint paint)
        {
            float y = Vector3.Cross(b - a, c - a).y + Vector3.Cross(c - a, d - a).y;
            if (y >= 0) m.Quad(a, b, c, d, paint); else m.Quad(d, c, b, a, paint);
        }

        // ---- Inside the crown ----

        /// <summary>The bare branches inside: how many in each whorl, where they leave the trunk and how far they reach.</summary>
        static readonly int[] WhorlCount = { 6, 7, 7, 6 };
        static readonly float[] WhorlFoot = { 0.17f, 0.36f, 0.56f, 0.74f }, WhorlReach = { 0.78f, 0.62f, 0.45f, 0.28f };

        /// <summary>A point on branch k of a whorl, q from the trunk to its tip. The tips lie on the outer branches.</summary>
        static Vector3 Limb(int whorl, int k, float q)
        {
            float reach = WhorlReach[whorl], a = k * Mathf.PI * 2 / WhorlCount[whorl] + whorl * 2.4f;
            return Out(a + 0.12f * Mathf.Sin(q * 3 + k), Mathf.Lerp(0.03f, reach, q), Mathf.Lerp(WhorlFoot[whorl], Droop(reach, 0.03f), Mathf.Pow(q, 1.6f)) + 0.035f * Mathf.Sin(q * Mathf.PI));
        }

        readonly List<Vector3> inner = new List<Vector3>();

        /// <summary>The lowest layer: like the others from outside, but with fine needles, wood, lights and ice for whoever stands below.</summary>
        Mesh Lowest()
        {
            var m = new MeshBuilder();
            var random = new System.Random(5);
            // One string winds up the trunk, two more hang from branch to branch.
            var spiral = new Vector3[21];
            for (int i = 0; i < spiral.Length; i++) { float u = i / 20f; spiral[i] = Out(u * 23, Mathf.Lerp(0.175f, 0.12f, u), 0.02f + 0.7f * Mathf.Pow(u, 0.9f)); }
            var low = Garland(0, 0.55f, 3, 0.07f);
            var high = Garland(2, 0.6f, 2, 0.05f);
            foreach (Vector3[] wire in new[] { spiral, low, high })
            {
                m.Tube(wire, 0.0025f, 0.0025f, Paint.Plain(0x14201A), 3, 2);
                for (int i = 0; i < wire.Length - 1; i++) inner.Add(wire[i] + Vector3.down * 0.012f);
            }
            for (int i = 0; i < inner.Count; i++)
                m.Ball(inner[i], new Vector3(0.009f, 0.0085f, 0.009f), Paint.Light(BulbPaints[i % BulbPaints.Length], 4.5f), 1);

            // The big bulbs outside shine into the tips as well.
            var lamps = new List<Vector3>(inner);
            for (int i = 0; i < 20; i++) lamps.Add(Out((i * 2 + i % 2) * Mathf.PI / 20, 0.9f, -0.06f));

            // Only night behind the needles.
            m.Lathe(Vector3.zero, new[] { new Vector2(0.03f, 1), new Vector2(0.14f, 0.92f), new Vector2(0.34f, 0.54f), new Vector2(0.55f, 0.24f), new Vector2(0.62f, 0.16f), new Vector2(0.6f, 0.2f), new Vector2(0.34f, 0.57f), new Vector2(0.03f, 1.02f) }, Paint.Needles(0x0B1C14), 20);
            Row(m, random, 26, 2, new Work { Twigs = 7, Over = 3, Below = 5, Fill = 0.7f }, Greens[0], lamps);
            for (int row = 1; row >= 0; row--) Row(m, random, 22, row, new Work { Twigs = 10, Over = 9, Below = 11, Fill = 0.45f, Wood = true, Snow = true }, Greens[0], lamps);
            for (int whorl = 0; whorl < WhorlCount.Length; whorl++)
                for (int k = 0; k < WhorlCount[whorl]; k++)
                {
                    var spine = new Vector3[11];
                    for (int j = 0; j < spine.Length; j++) spine[j] = Limb(whorl, k, j / 10f);
                    // Thick where it grows out of the trunk, with a collar of bark.
                    m.Tube(new[] { spine[0], spine[1], spine[3], spine[6] }, 0.03f, 0.012f, Paint.Bark(0x53433A).Frosted(0.6f), 8, 3);
                    Bough(m, random, spine, 0.36f * WhorlReach[whorl] + 0.03f, new Work { Twigs = 8, Over = 3, Below = 11, Fill = 0.42f, From = whorl == 0 && k % 2 == 1 ? 0.5f : 0.24f, Wood = true }, Greens[1][random.Next(4)], lamps);
                    for (int j = 0; j < 4 - whorl; j++)
                    {
                        Vector3 at = Limb(whorl, k, 0.25f + 0.2f * j + 0.1f * (float)random.NextDouble());
                        float length = 0.02f + 0.05f * (float)random.NextDouble();
                        m.Lathe(at + Vector3.down * (length + 0.004f), new[] { new Vector2(0, 0), new Vector2(0.0018f, length * 0.5f), new Vector2(0.0045f, length) }, IceWalls.Ice(0x9CCDEB, 0.15f), 6);
                    }
                    if (k % 2 == whorl % 2 || whorl == 3) continue;
                    // Small baubles that nobody outside will ever see.
                    Vector3 hook = Limb(whorl, k, 0.72f), ball = hook + Vector3.down * 0.1f;
                    m.Tube(new[] { hook, ball + Vector3.up * 0.018f }, 0.001f, 0.001f, Paint.Plain(0xD9B36A), 3, 1);
                    m.Ball(ball, new Vector3(0.024f, 0.0175f, 0.024f), Paint.Light(k % 4 < 2 ? 0xC3202B : 0xD69A3A, 0.4f), 2).Cylinder(ball + Vector3.up * 0.016f, 0.006f, 0.005f, 0.005f, Paint.Steel(0xE0A83E), 8);
                }
            return m.Build("Lowest branches");
        }

        /// <summary>A wire laid over the branches of a whorl, hanging down between them.</summary>
        static Vector3[] Garland(int whorl, float q, int steps, float sag)
        {
            var wire = new Vector3[WhorlCount[whorl] * steps + 1];
            for (int i = 0; i < wire.Length; i++)
            {
                float u = i % steps / (float)steps;
                int k = i / steps;
                wire[i] = Vector3.Lerp(Limb(whorl, k, q), Limb(whorl, (k + 1) % WhorlCount[whorl], q), u) + Vector3.down * (sag * 4 * u * (1 - u));
            }
            return wire;
        }

        Find Nest()
        {
            var m = new MeshBuilder();
            var random = new System.Random(3);
            m.Lathe(Vector3.zero, new[] { new Vector2(0, 0), new Vector2(0.24f, 0.03f), new Vector2(0.4f, 0.14f), new Vector2(0.46f, 0.3f), new Vector2(0.4f, 0.33f), new Vector2(0.3f, 0.2f), new Vector2(0, 0.14f) }, Paint.Bark(0x6A5036), 18);
            for (int i = 0; i < 34; i++)
            {
                float a = i * 2.4f, y = 0.05f + 0.27f * (i % 7) / 6f, r = 0.3f + 0.42f * y;
                m.Tube(new[] { Out(a, r, y), Out(a + 0.45f, r + 0.05f, y + 0.03f), Out(a + 0.9f + 0.3f * (float)random.NextDouble(), r + 0.03f, y - 0.02f) }, 0.014f, 0.008f, Paint.Bark(i % 3 == 0 ? 0x8A6C48 : 0x5B4430), 4, 2);
            }
            m.Ball(new Vector3(0.1f, 0.3f, 0.05f), new Vector3(0.12f, 0.16f, 0.12f), Paint.Plain(0xBFD8D2, 0.5f), 2).Ball(new Vector3(-0.13f, 0.28f, -0.03f), new Vector3(0.12f, 0.16f, 0.12f), Paint.Plain(0xE9DFC8, 0.5f), 2, 0, 1, Quaternion.Euler(0, 0, 25));
            return Hide("Nest", m, Limb(0, 1, 0.42f), "HOT DESK\nPlease leave no\npersonal items", -0.42f, 0.95f, 0.5f);
        }

        Find Badge()
        {
            var m = new MeshBuilder();
            Paint band = Paint.Wool(0xB3262E);
            foreach (int s in new[] { -1, 1 }) m.Tube(new[] { new Vector3(0, 0.03f, 0), new Vector3(s * 0.14f, -0.15f, 0), new Vector3(s * 0.12f, -0.5f, 0), new Vector3(0, -0.78f, 0) }, 0.017f, 0.017f, band, 6, 4);
            m.Cylinder(new Vector3(0, -0.85f, 0), 0.03f, 0.03f, 0.08f, Paint.Steel(), 10);
            return Hide("Badge", m, Limb(0, 3, 0.45f), "VISITOR\nsince 1987", -1.06f, 0.62f, 0.4f);
        }

        Find Ladder()
        {
            var m = new MeshBuilder();
            Paint rail = Paint.Enamel(0xD8A02C);
            foreach (int s in new[] { -1, 1 })
            {
                m.Box(new Vector3(s * 0.26f, -0.95f, 0), new Vector3(0.06f, 2.1f, 0.09f), rail, 0.012f);
                m.Tube(new[] { new Vector3(s * 0.26f, 0.08f, 0), new Vector3(s * 0.26f, 0.2f, 0.05f), new Vector3(s * 0.26f, 0.16f, 0.16f) }, 0.02f, 0.02f, Paint.Steel(), 6, 3);
            }
            for (int i = 0; i < 7; i++) m.Tube(new[] { new Vector3(-0.26f, -0.12f - i * 0.28f, 0), new Vector3(0.26f, (i == 4 ? -0.24f : -0.12f) - i * 0.28f, 0) }, 0.022f, 0.022f, Paint.Steel(), 8, 1);
            return Hide("Ladder", m, Limb(0, 5, 0.5f), "BACK IN\n5 MINUTES", -0.86f, 0.62f, 0.36f);
        }

        /// <summary>Puts a cardboard sign on a forgotten thing and hangs it on its branch.</summary>
        Find Hide(string label, MeshBuilder m, Vector3 at, string text, float y, float wide, float high)
        {
            Paint card = Paint.Plaster(0xE8D9B8);
            m.Box(new Vector3(0, y, -0.07f), new Vector3(wide, high, 0.025f), card, 0.01f);
            if (label == "Nest") foreach (int s in new[] { -1, 1 }) m.Tube(new[] { new Vector3(s * wide * 0.4f, y + high * 0.45f, -0.07f), new Vector3(s * 0.3f, 0.12f, 0) }, 0.008f, 0.008f, Paint.Wool(0xB3262E), 5, 1);
            // Beside the branch and a little lower, so that it is not hidden from below.
            var f = new Find { Thing = Kit.Make(label, m.Build(label), transform), At = at + Vector3.Cross(at, Vector3.up).normalized * 0.055f + Vector3.down * 0.035f, Seed = at.x * 40 };
            var letters = Kit.Group("Text", f.Thing, new Vector3(0, y, -0.086f)).gameObject.AddComponent<TextMesh>();
            letters.font = Kit.Letters;
            letters.fontSize = 64;
            letters.characterSize = 0.0155f;
            letters.anchor = TextAnchor.MiddleCenter;
            letters.alignment = TextAlignment.Center;
            letters.text = Lang.T(text);
            Kit.Ink.mainTexture = Kit.Letters.material.mainTexture;
            letters.GetComponent<MeshRenderer>().sharedMaterial = Kit.Ink;
            f.Thing.gameObject.SetActive(false);
            return f;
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
            m.Tube(wire, fine == 0 ? 0.005f : 0.003f, fine == 0 ? 0.005f : 0.003f, Paint.Plain(0x1A2A20), 4, 2);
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

        /// <summary>A piece of trunk with ridges and furrows, 1 unit high. They meet at both ends, so pieces fit onto each other.</summary>
        static Mesh Rough(string label, int rows, float top)
        {
            var m = new MeshBuilder();
            for (int i = 0; i < rows; i++)
                for (int k = 0; k < BarkSides; k++)
                    m.Quad(At(i, k), At(i + 1, k), At(i + 1, k + 1), At(i, k + 1), Paint.Bark());
            Mesh mesh = m.Smooth(0.3f).Build(label);
            // Furrows are dark and ridges light, without steps in between.
            Vector3[] points = mesh.vertices;
            var colours = new Color32[points.Length];
            for (int i = 0; i < points.Length; i++)
                colours[i] = Color32.Lerp(new Color32(0x24, 0x1B, 0x15, 255), new Color32(0x70, 0x5E, 0x50, 255), (new Vector2(points[i].x, points[i].z).magnitude / Mathf.Lerp(1, top, points[i].y) - 0.85f) * 6);
            mesh.colors32 = colours;
            return mesh;

            Vector3 At(int i, int k)
            {
                float t = i / (float)rows;
                return Out(k * Mathf.PI * 2 / BarkSides, Mathf.Lerp(1, top, t) * (Ridge(k, Bend(t)) + (i > 0 && i < rows ? 0.09f * (Mathf.PerlinNoise(k % BarkSides * 0.8f, i * 0.9f) - 0.5f) : 0)), t * 1.02f - 0.01f);
            }
            float Bend(float t) { return Mathf.Sin(t * Mathf.PI * 2) * 0.35f + Mathf.Sin(t * Mathf.PI * rows * 0.5f) * 0.3f; }
        }

        const int BarkSides = 56;

        /// <summary>1 on a ridge of the bark, less in a furrow.</summary>
        static float Ridge(int k, float bend)
        {
            float a = k * Mathf.PI * 2 / BarkSides;
            return 1 - 0.15f * Mathf.Pow(1 - Mathf.Abs(Mathf.Sin(a * 6.5f + bend + 0.4f * Mathf.Sin(a * 3))), 2) + 0.02f * Mathf.Sin(a * 9 + bend * 5);
        }

        /// <summary>Where the trunk spreads into roots, with drifts of snow between them. 1 is the radius of the trunk.</summary>
        static Mesh Roots()
        {
            var m = new MeshBuilder();
            float[] heights = { -0.05f, 0.06f, 0.2f, 0.42f, 0.7f, 1.05f, 1.5f }, wide = { 1.42f, 1.3f, 1.18f, 1.09f, 1.045f, 1.015f, 0.97f };
            for (int i = 0; i < heights.Length - 1; i++)
                for (int k = 0; k < BarkSides; k++) m.Quad(At(i, k), At(i + 1, k), At(i + 1, k + 1), At(i, k + 1), Paint.Bark(0x594A3E).Frosted(0.6f));
            m.Smooth(0.3f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 0.785f + 0.2f * Mathf.Sin(i * 5), far = 1.5f + 0.1f * Mathf.Sin(i * 3);
                m.Tube(new[] { Out(a, 0.78f, 1.0f), Out(a + 0.04f, 1.03f, 0.45f), Out(a - 0.05f, 1.25f, 0.13f), Out(a + 0.08f, far, 0.02f), Out(a + 0.14f, far + 0.08f, -0.08f) }, 0.15f, 0.07f, Paint.Bark(0x594A3E).Frosted(0.5f), 8, 3);
                m.Ball(Out(a + 0.39f, 1.28f, 0.0f), new Vector3(0.36f, 0.1f + 0.03f * (i % 3), 0.33f), Paint.Snow(), 2, 0.12f);
            }
            return m.Build("Roots");

            Vector3 At(int i, int k)
            {
                float a = k * Mathf.PI * 2 / BarkSides, flare = 1 - Mathf.Clamp01(heights[i] / 0.7f);
                return Out(a, wide[i] * Ridge(k, 0) * (1 + 0.1f * flare * Mathf.Cos(a * 8)), heights[i]);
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
                    m.Cylinder(V(0, -0.2f, 0), 0.1f, 0.08f, 0.12f, gold, 14).Ball(V(0, -0.58f, 0), 0.42f, Paint.Light(0xD8202E, 0.55f), 3);
                    m.Lathe(V(0, -0.66f, 0), new[] { new Vector2(0.41f, 0), new Vector2(0.435f, 0.02f), new Vector2(0.44f, 0.08f), new Vector2(0.435f, 0.14f), new Vector2(0.41f, 0.16f) }, gold, 30);
                    for (int i = 0; i < 8; i++) m.Ball(V(0, -0.58f, 0) + Quaternion.Euler(0, i * 45, 0) * V(0, 0, 0.43f), V(0.05f, 0.05f, 0.03f), Paint.Light(0xFFE2A0, 2), 2, 0, 1, Quaternion.Euler(0, i * 45, 0));
                    break;
                case Ornament.Tinsel:
                    for (int i = 0; i < 46; i++)
                    {
                        // A swag of glittering strips on a hanging loop.
                        float a = i * Mathf.PI * 2 / 23;
                        Vector3 at = V(Mathf.Sin(a) * 0.3f, -0.5f + Mathf.Cos(a) * 0.38f, 0);
                        m.Box(at, V(0.02f, 0.3f, 0.05f), i % 3 == 0 ? Paint.Light(0xFFC45A, 1.6f) : Paint.Steel(i % 2 == 0 ? 0xE8B84C : 0xF1D68A), 0, Quaternion.Euler(i * 47, i * 31, i * 73));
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
            siftIn = 0;
            slideIn = 3;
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
            roots.gameObject.SetActive(foot.gameObject.activeSelf);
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
                    roots.localRotation = foot.localRotation;
                    // It stands on the ice of the basin.
                    roots.localPosition = roots.localRotation * Vector3.up * 0.12f;
                    roots.localScale = new Vector3(wide0, Mathf.Min(wide0, y * 0.6f), wide0);
                }
                int fine = radius < 1.5f ? 0 : radius < 7 ? 1 : 2;
                // The detailed lowest layer is only worth its price to somebody who stands near it.
                bool near = i == 0 && fine > 0 && new Vector2(f.Eye.x, f.Eye.z).magnitude < radius * (l.Near ? 14.5f : 14);
                if (l.Fine != fine || l.Near != near)
                {
                    l.Fine = fine;
                    l.Near = near;
                    l.Needles.sharedMesh = near ? lowest : rings[fine][i % 2];
                    l.Lights.sharedMesh = strings[fine];
                }
                Shine(l, i, share, front, f.Eye, dt);
            }
            cut = false;
            Illuminate(f, front);
            TickInside(f);
            halos.Show();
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
            l.Glow.SetFloat("_GlowScale", (calm + l.Bright) * dim * BulbBoost);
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
                // Under a big crown the bulbs do most of it; more would make the needles flat.
                shine[i].intensity = range * range * (under && layers[0].Fine > 0 ? 0.05f : 0.075f) * dim;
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

        /// <summary>Life inside the lowest layer: its strings of lights, the forgotten things, and snow that sifts down through the light.</summary>
        void TickInside(Frame f)
        {
            Layer l = layers[0];
            bool roomy = l.Shown && l.Near;
            inside.enabled = roomy && shine[0].enabled;
            foreach (Find d in finds) if (d.Thing.gameObject.activeSelf != roomy) d.Thing.gameObject.SetActive(roomy);
            if (!roomy) return;
            Matrix4x4 m = l.Ring.localToWorldMatrix;
            float dim = shine[0].intensity / Mathf.Max(0.001f, shine[0].range * shine[0].range * 0.075f);
            for (int k = 0; k < inner.Count; k++)
            {
                Color c = bulbColours[0][k % BulbPaints.Length];
                float twinkle = 0.7f + 0.3f * Mathf.Sin(time * 1.4f + k * 2.3f);
                c.a = Mathf.Clamp01((0.26f * twinkle + 0.2f * l.Bright) * dim);
                halos.Add(m.MultiplyPoint3x4(inner[k]), l.Radius * 0.055f * (1 + l.Bright * 0.5f), c);
            }
            Vector3 eye = f.Eye - l.Node.position;
            var flat = new Vector3(eye.x, 0, eye.z);
            // Beside the trunk on the viewer's side, so the bark and the roots of the branches stand out.
            inside.transform.position = l.Ring.TransformPoint(Vector3.up * 0.3f) + (flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.back) * l.Radius * 0.3f;
            inside.range = l.Radius * 1.5f;
            inside.intensity = l.Radius * l.Radius * (0.26f + 0.2f * l.Bright) * dim;

            foreach (Find d in finds)
            {
                Vector3 at = m.MultiplyPoint3x4(d.At);
                // Things on strings turn in the wind, but mostly show the side with the writing.
                Vector3 look = at - f.Eye;
                Quaternion face = Quaternion.LookRotation(new Vector3(look.x, look.y * 0.5f, look.z));
                d.Thing.SetPositionAndRotation(at, face * Quaternion.Euler(3 * Mathf.Sin(time * 0.9f + d.Seed), 16 * Mathf.Sin(time * 0.37f + d.Seed), 5 * Mathf.Sin(time * 1.1f + d.Seed * 2)));
                d.Thing.localScale = Vector3.one * l.Radius * 0.12f;
            }

            if (f.Dt <= 0 || !f.Playing || flat.magnitude > l.Radius || eye.y > l.Up * 0.3f) return;
            siftIn -= f.Dt;
            while (siftIn < 0)
            {
                siftIn += 0.05f;
                Vector2 off = Random.insideUnitCircle * 3.5f;
                Vector3 at = f.Eye + new Vector3(off.x, Random.Range(1.5f, 5), off.y);
                // Flakes, and now and then a speck of glitter off the ornaments.
                if (Random.value < 0.75f) Effects.Snow.Spawn(at, Vector3.down * 0.5f, Random.Range(0.02f, 0.05f), Random.Range(2.5f, 4), Effects.Powder(0.8f));
                else Effects.Sparks.Spawn(at, Vector3.down * 0.35f, Random.Range(0.03f, 0.06f), Random.Range(2f, 3.5f), new Color(1, 0.75f, 0.4f, 0.7f));
            }
            slideIn -= f.Dt;
            if (slideIn > 0) return;
            // A branch lets go of its load and springs up.
            slideIn = Random.Range(5f, 10f);
            Vector3 from = m.MultiplyPoint3x4(Limb(0, Random.Range(0, WhorlCount[0]), 0.6f));
            float size = 0.12f + l.Radius * 0.025f;
            Effects.Snow.Burst(12, from, l.Radius * 0.05f, Vector3.down * 1.5f, 0.3f + size, size, 2, Effects.Powder(0.5f));
            Effects.Scatter(Bit.Snow, 4, from, l.Radius * 0.05f, Vector3.down, 0.5f, 0.05f + size * 0.2f, 2);
            l.TiltX.Velocity += Random.Range(-6f, 6f);
            l.TiltZ.Velocity += Random.Range(-6f, 6f);
            Sound.PlayAt("Step", from, 0.25f, 0.7f, 5, 0.1f);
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
