using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    /// <summary>Models that only appear in the scenes with the gnomes. Each is built when its scene is shown for the first time.</summary>
    public static class GnomeStageProps
    {
        static readonly Dictionary<string, Mesh> made = new Dictionary<string, Mesh>();

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector2 P(float r, float y) { return new Vector2(r, y); }
        static Quaternion R(float x, float y, float z) { return Quaternion.Euler(x, y, z); }

        static Mesh Once(string name, Action<MeshBuilder> draw)
        {
            Mesh mesh;
            if (made.TryGetValue(name, out mesh)) return mesh;
            var m = new MeshBuilder();
            draw(m);
            return made[name] = m.Build(name);
        }

        /// <summary>A crate to stand on, 1 m wide and high, foot at the origin.</summary>
        public static Mesh Box()
        {
            return Once("Podium", m =>
            {
                Paint plank = Paint.Wood(0xA9753F).Scaled(1.6f).Frosted(0.35f), batten = Paint.Wood(0x6A4630).Scaled(1.6f);
                for (int side = 0; side < 4; side++)
                {
                    Quaternion q = R(0, side * 90, 0);
                    for (int k = 0; k < 4; k++) m.Box(q * V(0, 0.13f + k * 0.247f, 0.455f), V(0.92f, 0.235f, 0.04f), plank, 0.014f, q);
                    m.Box(q * V(0.45f, 0.5f, 0.45f), V(0.12f, 1, 0.12f), batten, 0.02f, q);
                    m.Box(q * V(0, 0.5f, 0.485f), V(0.09f, 1.12f, 0.03f), batten, 0.01f, q * R(0, 0, side % 2 == 0 ? 42 : -42));
                    foreach (float y in new[] { 0.06f, 0.94f }) m.Box(q * V(0, y, 0.485f), V(0.9f, 0.11f, 0.035f), batten, 0.012f, q);
                }
                for (int k = 0; k < 4; k++) m.Box(V(-0.36f + k * 0.24f, 0.985f, 0), V(0.228f, 0.04f, 0.98f), plank, 0.014f);
                m.Ball(Vector3.zero, V(0.7f, 0.07f, 0.7f), Paint.Snow(), 3, 0.1f);
            });
        }

        /// <summary>A clipboard to be read: 0.3 m wide, 0.4 m tall, paper towards -Z, middle at the origin.</summary>
        public static Mesh Report()
        {
            return Once("Report", m =>
            {
                Paint paper = Paint.Plain(0xF7F4EA);
                paper.Glow = 0.22f;
                m.Box(V(0, 0, 0.012f), V(0.32f, 0.44f, 0.018f), Paint.Wood(0x8A5A34).Scaled(2), 0.007f).Box(V(0, -0.012f, -0.001f), V(0.285f, 0.385f, 0.006f), paper, 0.002f);
                m.Box(V(0, 0.196f, -0.008f), V(0.13f, 0.034f, 0.022f), Paint.Steel(), 0.008f);
                m.Tube(new[] { V(-0.05f, 0.21f, -0.012f), V(0, 0.236f, -0.012f), V(0.05f, 0.21f, -0.012f) }, 0.007f, 0.007f, Paint.Steel(), 8, 4);
            });
        }

        /// <summary>A box for a tick, 1 wide.</summary>
        public static Mesh Tickbox()
        {
            return Once("Tick box", m =>
            {
                for (int i = 0; i < 4; i++) m.Box(R(0, 0, i * 90) * V(0, 0.46f, 0), V(1, 0.08f, 0.03f), Paint.Plain(0x2A2D38), 0, R(0, 0, i * 90));
            });
        }

        /// <summary>One stroke of a felt pen from the origin along +X, 1 long.</summary>
        public static Mesh Stroke() { return Once("Stroke", m => m.Tube(new[] { V(0, 0, 0), V(0.5f, 0.02f, 0), V(1, 0, 0) }, 0.075f, 0.05f, Paint.Plain(0xC8262F, 0.5f), 8, 4)); }

        public static Mesh Whistle()
        {
            return Once("Whistle", m =>
            {
                Paint brass = Paint.Steel(0xE3B04A);
                m.Cylinder(V(-0.016f, 0, 0.05f), 0.026f, 0.026f, 0.032f, brass, 18, R(0, 0, -90));
                m.Box(V(0, 0.015f, 0.09f), V(0.026f, 0.02f, 0.07f), brass, 0.005f);
                m.Tube(new[] { V(0, -0.02f, 0.03f), V(0.02f, -0.1f, 0), V(0.01f, -0.18f, 0.02f) }, 0.004f, 0.004f, Paint.Plain(0xC8262F), 6, 5);
            });
        }

        /// <summary>The highest honour the company gives, two sizes too big. The rim sits at the origin; it is worn on top of a head.</summary>
        public static Mesh GoldenHelmet()
        {
            return Once("Golden helmet", m =>
            {
                Paint gold = Paint.Steel(0xFFC23A), red = Paint.Wool(0xC8262F).Scaled(2);
                gold.Smooth = 0.86f;
                gold.Glow = 0.12f;
                m.Lathe(Vector3.zero, new[] { P(0.17f, 0.004f), P(0.208f, -0.012f), P(0.216f, 0.002f), P(0.19f, 0.018f), P(0.188f, 0.07f), P(0.174f, 0.13f), P(0.135f, 0.185f), P(0.07f, 0.215f), P(0, 0.222f) }, gold, 36);
                m.Lathe(Vector3.zero, new[] { P(0, 0.205f), P(0.12f, 0.17f), P(0.165f, 0.1f), P(0.17f, 0.004f) }, Paint.Plain(0x2A1F18), 30);
                m.Ball(V(0, -0.002f, 0.15f), V(0.135f, 0.014f, 0.11f), gold, 3);
                m.Lathe(Vector3.zero, new[] { P(0.189f, 0.024f), P(0.198f, 0.028f), P(0.197f, 0.05f), P(0.188f, 0.054f) }, red, 36);
                // Comb, star and three plumes.
                for (int i = 0; i < 9; i++) { float a = (i - 4) * 17 * Mathf.Deg2Rad; m.Ball(V(0, Mathf.Cos(a) * 0.215f, Mathf.Sin(a) * 0.2f), V(0.02f, 0.028f, 0.034f), gold, 2); }
                m.Slab(V(0, 0.105f, 0.185f), Models.Star5(0.062f, 0.028f), 0.024f, Paint.Light(0xFFE9A8, 1.6f), 0.006f, R(-16, 0, 0));
                foreach (int x in new[] { -1, 0, 1 }) m.Tube(new[] { V(x * 0.012f, 0.215f, -0.04f), V(x * 0.05f, 0.35f, -0.07f), V(x * 0.11f, 0.4f, -0.17f), V(x * 0.12f, 0.33f, -0.25f) }, 0.018f, 0.034f, red, 12, 5);
                foreach (int x in new[] { -1, 1 }) m.Tube(new[] { V(x * 0.19f, 0, 0), V(x * 0.17f, -0.1f, 0.04f), V(x * 0.15f, -0.16f, 0.06f) }, 0.009f, 0.007f, Paint.Plain(0x3A2417), 8, 4);
            });
        }

        public static Mesh Cushion()
        {
            return Once("Cushion", m =>
            {
                Paint velvet = Paint.Wool(0x8E1F33).Scaled(1.5f), gold = Paint.Steel(0xE3B04A);
                m.Ball(V(0, 0.07f, 0), V(0.27f, 0.075f, 0.27f), velvet, 4, 0.05f, 2);
                for (int i = 0; i < 4; i++)
                {
                    Quaternion q = R(0, i * 90 + 45, 0);
                    m.Ball(q * V(0, 0.065f, 0.27f), V(0.07f, 0.045f, 0.09f), velvet, 3, 0, 1, q);
                    m.Ball(q * V(0, 0.06f, 0.36f), 0.02f, gold, 2).Tube(new[] { q * V(0, 0.055f, 0.365f), q * V(0, 0.01f, 0.4f) }, 0.012f, 0.022f, gold, 8, 3);
                }
            });
        }

        /// <summary>A marching drum that hangs in front of the belly. The skin is at the origin.</summary>
        public static Mesh Drum()
        {
            return Once("Drum", m =>
            {
                Paint gold = Paint.Steel(0xE3B04A);
                m.Lathe(V(0, -0.22f, 0), new[] { P(0, 0), P(0.17f, 0.004f), P(0.172f, 0.2f), P(0, 0.215f) }, Paint.Enamel(0xB3262E), 28);
                m.Cylinder(V(0, -0.015f, 0), 0.165f, 0.165f, 0.018f, Paint.Plain(0xF1ECE2), 28);
                foreach (float y in new[] { -0.215f, -0.02f }) m.Lathe(V(0, y, 0), new[] { P(0.168f, -0.014f), P(0.186f, -0.012f), P(0.186f, 0.012f), P(0.168f, 0.014f) }, gold, 28);
                for (int i = 0; i < 12; i++) { Vector3 a = R(0, i * 30, 0) * V(0, i % 2 == 0 ? -0.03f : -0.205f, 0.178f), b = R(0, i * 30 + 30, 0) * V(0, i % 2 == 0 ? -0.205f : -0.03f, 0.178f); m.Tube(new[] { a, b }, 0.006f, 0.006f, Paint.Plain(0xF1ECE2), 6, 1); }
            });
        }

        public static Mesh Drumstick() { return Once("Drumstick", m => m.Cylinder(V(0, -0.05f, 0), 0.009f, 0.007f, 0.24f, Paint.Plain(0xD8B98A), 8).Ball(V(0, 0.2f, 0), 0.015f, Paint.Plain(0xD8B98A), 2)); }

        /// <summary>A demand on a stick: the point is at the origin, the board from 1.02 to 1.5 m, its front towards +Z.</summary>
        public static Mesh Picket()
        {
            return Once("Picket", m =>
            {
                m.Box(V(0, 0.72f, -0.012f), V(0.045f, 1.36f, 0.035f), Paint.Wood(0x9A6B3C).Scaled(2), 0.01f);
                Paint board = Paint.Plain(0xF1E9D2);
                board.Glow = 0.1f;
                m.Box(V(0, 1.26f, 0.018f), V(0.78f, 0.48f, 0.024f), board, 0.009f);
                m.Box(V(0, 1.26f, -0.002f), V(0.74f, 0.44f, 0.02f), Paint.Wood(0xB98A52).Scaled(2), 0.006f);
                foreach (int x in new[] { -1, 1 }) m.Ball(V(x * 0.03f, 1.44f, 0.031f), V(0.012f, 0.012f, 0.006f), Paint.Steel(), 1);
                m.Box(V(0, 1.505f, 0.01f), V(0.76f, 0.025f, 0.05f), Paint.Snow(), 0.012f);
            });
        }

        /// <summary>An oil drum with a fire in it. The coals are at 0.72 m.</summary>
        public static Mesh Barrel()
        {
            return Once("Fire barrel", m =>
            {
                Paint rust = Paint.Enamel(0x7A3B22), dark = Paint.Steel(0x3A3D46);
                m.Lathe(Vector3.zero, new[] { P(0, 0.01f), P(0.29f, 0.01f), P(0.305f, 0.03f), P(0.3f, 0.06f), P(0.3f, 0.26f), P(0.318f, 0.28f), P(0.3f, 0.3f), P(0.3f, 0.52f), P(0.318f, 0.54f), P(0.3f, 0.56f), P(0.3f, 0.78f), P(0.318f, 0.8f), P(0.3f, 0.82f), P(0.275f, 0.8f), P(0.27f, 0.68f), P(0, 0.66f) }, rust, 32);
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < 9; i++)
                    {
                        Quaternion q = R(0, i * 40 + row * 20, 0);
                        float y = 0.17f + row * 0.26f;
                        m.Ball(q * V(0, y, 0.297f), V(0.036f, 0.036f, 0.012f), Paint.Light(0xFF6A1C, 3.2f), 2, 0, 1, q);
                        m.Lathe(q * V(0, y, 0.299f), new[] { P(0.046f, 0), P(0.044f, 0.006f), P(0.034f, 0) }, dark, 12, q * R(90, 0, 0));
                    }
                var random = new System.Random(5);
                for (int i = 0; i < 13; i++) { float a = i * 2.4f, r = 0.24f * Mathf.Sqrt(i / 13f); m.Ball(V(Mathf.Cos(a) * r, 0.69f + 0.05f * (float)random.NextDouble(), Mathf.Sin(a) * r), V(0.075f, 0.055f, 0.065f), Paint.Light(i % 3 == 0 ? 0xC23A0C : 0xFF6A1F, i % 3 == 0 ? 1.5f : 3.5f), 1, 0.2f); }
                foreach (int s in new[] { -1, 1 }) m.Tube(new[] { V(s * 0.05f, 0.7f, 0), V(s * 0.2f, 0.9f, s * 0.1f), V(s * 0.27f, 1.0f, s * 0.13f) }, 0.035f, 0.028f, Paint.Bark(0x4A3222), 8, 3);
                m.Ball(Vector3.zero, V(0.5f, 0.05f, 0.5f), Paint.Snow(), 3, 0.12f);
            });
        }

        /// <summary>Lentils, mostly. Stands on its foot, 0.3 m wide.</summary>
        public static Mesh Pot()
        {
            return Once("Soup pot", m =>
            {
                Paint iron = Paint.Enamel(0xC8472B), rim = Paint.Steel(0x3A3D46);
                m.Lathe(Vector3.zero, new[] { P(0, 0), P(0.12f, 0), P(0.158f, 0.025f), P(0.172f, 0.08f), P(0.17f, 0.17f), P(0.178f, 0.182f), P(0.172f, 0.192f), P(0.155f, 0.186f), P(0.152f, 0.155f), P(0, 0.153f) }, iron, 32);
                m.Lathe(V(0, 0.15f, 0), new[] { P(0, 0.012f), P(0.1f, 0.012f), P(0.153f, 0.006f) }, Paint.Plain(0xE08A2A, 0.85f), 28);
                m.Ball(V(0.05f, 0.163f, 0.04f), V(0.026f, 0.012f, 0.026f), Paint.Plain(0xF26A1B, 0.6f), 2).Ball(V(-0.06f, 0.163f, -0.02f), V(0.03f, 0.012f, 0.022f), Paint.Plain(0xE8D79A, 0.5f), 2).Ball(V(0.01f, 0.163f, -0.075f), V(0.022f, 0.011f, 0.022f), Paint.Plain(0x4E8A3A, 0.5f), 2);
                foreach (int s in new[] { -1, 1 }) m.Tube(new[] { V(s * 0.165f, 0.14f, -0.05f), V(s * 0.225f, 0.15f, -0.035f), V(s * 0.225f, 0.15f, 0.035f), V(s * 0.165f, 0.14f, 0.05f) }, 0.012f, 0.012f, rim, 8, 4);
            });
        }

        public static Mesh PotLid()
        {
            return Once("Pot lid", m =>
            {
                m.Lathe(Vector3.zero, new[] { P(0.165f, -0.004f), P(0.184f, 0), P(0.182f, 0.012f), P(0.12f, 0.036f), P(0.03f, 0.046f), P(0, 0.046f) }, Paint.Enamel(0xC8472B), 30);
                m.Lathe(V(0, 0.044f, 0), new[] { P(0.014f, 0), P(0.012f, 0.016f), P(0.028f, 0.026f), P(0.026f, 0.044f), P(0, 0.05f) }, Paint.Steel(0x3A3D46), 16);
            });
        }

        /// <summary>One snowflake, large enough to be blamed. Radius 1 in X and Y.</summary>
        public static Mesh Snowflake()
        {
            return Once("Snowflake", m =>
            {
                Paint ice = Paint.Light(0xDDF0FF, 0.9f);
                for (int i = 0; i < 6; i++)
                {
                    Quaternion q = R(0, 0, i * 60);
                    m.Tube(new[] { Vector3.zero, q * V(0, 1, 0) }, 0.06f, 0.035f, ice, 7, 1);
                    foreach (float y in new[] { 0.42f, 0.68f })
                        foreach (int s in new[] { -1, 1 }) m.Tube(new[] { q * V(0, y, 0), q * V(s * (1 - y) * 0.62f, y + 0.24f, 0) }, 0.042f, 0.024f, ice, 6, 1);
                }
                m.Ball(Vector3.zero, V(0.14f, 0.14f, 0.07f), ice, 2);
            });
        }

        /// <summary>A star at last. Someone has already had a bite of it.</summary>
        public static Mesh Biscuit()
        {
            return Once("Star biscuit", m =>
            {
                Vector2[] rim = Models.Star5(0.15f, 0.078f), icing = Models.Star5(0.122f, 0.06f);
                rim[2] = P(0.092f, 0.04f);
                icing[2] = P(0.07f, 0.03f);
                Paint white = Paint.Plain(0xFFF3D8, 0.7f);
                white.Glow = 0.18f;
                m.Slab(Vector3.zero, rim, 0.036f, Paint.Plaster(0xC98B45).Scaled(6), 0.012f);
                foreach (int z in new[] { -1, 1 }) m.Slab(V(0, 0, z * 0.017f), icing, 0.012f, white, 0.004f);
                int[] sweet = { 0xD23B3B, 0x3E9A55, 0xF2C416, 0x3565B5 };
                for (int i = 0; i < 12; i++) foreach (int z in new[] { -1, 1 }) m.Ball(R(0, 0, i * 137.5f) * V(0, 0.02f + 0.006f * i, z * 0.025f), 0.0075f, Paint.Plain(sweet[i % 4], 0.7f), 1);
            });
        }

        /// <summary>Knitted with love and without a pattern. The cuff is at the origin, the tip along +Y, the thumb towards +X.</summary>
        public static Mesh Mitten()
        {
            return Once("Knitted mitten", m =>
            {
                Paint blue = Paint.Wool(0x4FA3C7).Scaled(3), yellow = Paint.Wool(0xE8B838).Scaled(3), cream = Paint.Wool(0xF3E8D2).Scaled(3);
                // Fat ribs, no two alike; the knitter ran out of blue twice.
                const int rows = 13;
                for (int k = 0; k < rows; k++)
                {
                    float t = k / (float)(rows - 1), wide = Mathf.Lerp(0.043f, 0.058f, t * 3) * Mathf.Sqrt(Mathf.Max(0.16f, 1 - Mathf.Pow(Mathf.Max(0, t - 0.66f) / 0.38f, 2))) * (1 + 0.07f * Mathf.Sin(k * 2.7f)), lean = 0.007f * Mathf.Sin(k * 1.3f), y = 0.032f + t * 0.13f;
                    Paint yarn = k == 4 || k == 5 || k == 10 ? yellow : blue;
                    m.Ball(V(lean, y, 0), V(wide, 0.0088f, wide * 0.56f), yarn, 3, 0.05f, 7, R(0, 0, Mathf.Sin(k * 1.9f) * 5));
                    // Stitches lie across the rib like small slanting grains. One was dropped.
                    int n = Mathf.RoundToInt(wide * 300);
                    for (int i = 0; i < n; i++)
                    {
                        if (k == 7 && i == 2) continue;
                        float a = (i + k % 2 * 0.5f) * Mathf.PI * 2 / n;
                        m.Ball(V(Mathf.Cos(a) * wide + lean, y, Mathf.Sin(a) * wide * 0.56f), V(0.0062f, 0.0088f, 0.0045f), yarn, 1, 0, 1, R(0, 90 - a * Mathf.Rad2Deg, i % 2 == 0 ? 32 : -32));
                    }
                }
                m.Ball(V(0.004f, 0.165f, 0), V(0.026f, 0.013f, 0.015f), blue, 2, 0.1f, 6);
                for (int i = 0; i < 14; i++) { float a = i * Mathf.PI / 7; m.Ball(V(Mathf.Cos(a) * 0.053f, 0.012f + 0.004f * Mathf.Sin(i * 2.2f), Mathf.Sin(a) * 0.032f), V(0.011f, 0.024f, 0.011f), cream, 1); }
                for (int k = 0; k < 6; k++) m.Ball(V(0.046f + k * 0.0115f, 0.062f + k * 0.012f, 0), V(0.024f - k * 0.0015f, 0.0125f, 0.02f), k == 4 ? yellow : blue, 2, 0.1f, 6, R(0, 0, -44));
                // A patch, and the end of the yarn, which nobody dares to pull.
                m.Box(V(-0.018f, 0.085f, -0.0305f), V(0.034f, 0.034f, 0.006f), Paint.Plaid(0xC8262F).Scaled(3), 0.003f, R(0, 0, 14));
                m.Tube(new[] { V(-0.05f, 0.01f, 0), V(-0.075f, -0.03f, 0.01f), V(-0.05f, -0.065f, -0.005f), V(-0.085f, -0.1f, 0.006f), V(-0.07f, -0.135f, 0) }, 0.0045f, 0.0035f, blue, 6, 6);
            });
        }

        /// <summary>The tripod with the company camera. The lens looks along +Z from 1.1 m.</summary>
        public static Mesh Tripod()
        {
            return Once("Tripod", m =>
            {
                Paint wood = Paint.Wood(0x8A5A34).Scaled(2), black = Paint.Plain(0x23252C, 0.5f), brass = Paint.Steel(0xE3B04A);
                for (int i = 0; i < 3; i++) m.Tube(new[] { R(0, i * 120 + 60, 0) * V(0, 0, 0.42f), V(0, 0.96f, 0) + R(0, i * 120 + 60, 0) * V(0, 0, 0.04f) }, 0.02f, 0.024f, wood, 8, 1);
                m.Cylinder(V(0, 0.93f, 0), 0.075f, 0.06f, 0.05f, brass, 18);
                m.Box(V(0, 1.12f, -0.02f), V(0.3f, 0.26f, 0.2f), Paint.Wood(0x5A3520).Scaled(2), 0.018f);
                m.Lathe(V(0, 1.12f, 0.08f), new[] { P(0.1f, 0), P(0.085f, 0.02f), P(0.095f, 0.04f), P(0.075f, 0.06f), P(0.085f, 0.08f), P(0.06f, 0.1f) }, black, 24, R(90, 0, 0));
                m.Lathe(V(0, 1.12f, 0.17f), new[] { P(0.03f, 0), P(0.06f, 0), P(0.062f, 0.07f), P(0.05f, 0.075f), P(0.046f, 0.02f), P(0, 0.015f) }, brass, 24, R(90, 0, 0));
                m.Ball(V(0, 1.12f, 0.19f), V(0.044f, 0.044f, 0.016f), Paint.Plain(0x1B2A4A, 0.95f), 3);
                // The flash.
                m.Tube(new[] { V(0.17f, 1.16f, 0), V(0.2f, 1.32f, 0) }, 0.01f, 0.01f, brass, 8, 1);
                m.Lathe(V(0.2f, 1.36f, 0.0f), new[] { P(0.012f, 0), P(0.05f, 0.018f), P(0.09f, 0.055f), P(0.086f, 0.058f), P(0.045f, 0.026f), P(0, 0.012f) }, brass, 24, R(90, 0, 0));
                m.Ball(V(0.2f, 1.36f, 0.035f), 0.022f, Paint.Light(0xFFF1D0, 1.2f), 2);
                m.Ball(V(0, 0, 0), V(0.5f, 0.03f, 0.5f), Paint.Snow(), 2, 0.1f);
            });
        }

        /// <summary>White border of a photograph around a picture of 1.6 by 0.9 m, seen from -Z.</summary>
        public static Mesh Border()
        {
            return Once("Photograph", m =>
            {
                Paint card = Paint.Plain(0xF6F1E6, 0.35f);
                // Deep enough that the picture does not fade into its own back.
                m.Box(V(0, -0.1f, 0.075f), V(1.74f, 1.25f, 0.012f), card, 0.004f);
                foreach (int s in new[] { -1, 1 }) m.Box(V(s * 0.84f, -0.1f, 0.03f), V(0.08f, 1.27f, 0.08f), card, 0.003f);
                m.Box(V(0, 0.492f, 0.03f), V(1.76f, 0.085f, 0.08f), card, 0.003f).Box(V(0, -0.592f, 0.03f), V(1.76f, 0.285f, 0.08f), card, 0.003f);
            });
        }

        /// <summary>The notice board in the office, 6 m wide, with a few older notices.</summary>
        public static Mesh NoticeBoard()
        {
            return Once("Notice board", m =>
            {
                m.Box(V(0, 0, 0.06f), V(6, 4, 0.08f), Paint.Plaster(0x8A5B36).Scaled(3), 0.02f);
                m.Box(V(-1.35f, 0.45f, 0.012f), V(0.7f, 0.9f, 0.006f), Paint.Plain(0xE9DDB0), 0.002f, R(0, 0, 6)).Box(V(1.32f, 0.62f, 0.012f), V(0.6f, 0.6f, 0.006f), Paint.Plain(0xBFD8C8), 0.002f, R(0, 0, -8));
                m.Box(V(1.4f, -0.5f, 0.012f), V(0.72f, 0.9f, 0.006f), Paint.Plain(0xE7DCC8), 0.002f, R(0, 0, 4)).Box(V(-1.3f, -0.62f, 0.012f), V(0.6f, 0.62f, 0.006f), Paint.Plain(0xE3B8A8), 0.002f, R(0, 0, -5));
                m.Ball(V(-1.33f, 0.82f, -0.01f), 0.03f, Paint.Plain(0x3565B5, 0.8f), 2).Ball(V(1.33f, 0.85f, -0.01f), 0.03f, Paint.Plain(0xE8B51E, 0.8f), 2);
            });
        }

        public static Mesh Pin() { return Once("Drawing pin", m => m.Lathe(Vector3.zero, new[] { P(0.012f, 0), P(0.016f, 0.03f), P(0.042f, 0.042f), P(0.044f, 0.054f), P(0.03f, 0.064f), P(0, 0.066f) }, Paint.Plain(0xD2262F, 0.85f), 22, R(-90, 0, 0))); }
    }
}
