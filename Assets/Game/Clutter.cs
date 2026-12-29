using UnityEngine;

namespace ChristmasTree
{
    /// <summary>Models of the small things around the tree. Same rules as in Models: they stand on the ground and fit a circle with diameter 1.</summary>
    public static class Clutter
    {
        const int Red = 0xB3262E, Green = 0x1F5A3A, Cream = 0xE7D9B8, Orange = 0xE0702A, Gold = 0xD9A441, Navy = 0x2A3A63, Black = 0x23252C, Warm = 0xFFB65C;

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector2 P(float r, float y) { return new Vector2(r, y); }
        static Quaternion R(float x, float y, float z) { return Quaternion.Euler(x, y, z); }

        public static void PineCone(MeshBuilder m)
        {
            m.Ball(V(0, 0.4f, 0), V(0.24f, 0.38f, 0.24f), Paint.Bark(0x4A3222), 3);
            for (int i = 0; i < 64; i++)
            {
                float y = 1 - (i + 0.5f) / 32, a = i * 137.5f, r = Mathf.Sqrt(Mathf.Max(0, 1 - y * y));
                Quaternion q = R(0, a, 0);
                Vector3 at = V(0, 0.4f + y * 0.36f, 0) + q * V(0, 0, r * 0.25f);
                m.Ball(at, V(0.075f, 0.022f, 0.11f), Paint.Bark(0x6E4B30).Frosted(0.8f), 1, 0, 1, q * R(-28 + 30 * y, 0, 0));
            }
            m.Tube(new[] { V(0, 0.76f, 0), V(0.03f, 0.88f, 0.02f) }, 0.03f, 0.02f, Paint.Bark(), 8);
        }

        public static void Bauble(MeshBuilder m)
        {
            m.Ball(V(0, 0.44f, 0), 0.44f, Paint.Steel(Red), 5);
            m.Lathe(V(0, 0.44f, 0), new[] { P(0.43f, -0.1f), P(0.45f, -0.09f), P(0.46f, 0.09f), P(0.43f, 0.1f) }, Paint.Steel(Gold), 48);
            for (int i = 0; i < 10; i++) m.Ball(V(0, 0.44f, 0) + R(0, i * 36, 0) * V(0, 0, 0.455f), 0.035f, Paint.Plain(Cream, 0.8f), 2);
            m.Cylinder(V(0, 0.86f, 0), 0.1f, 0.09f, 0.1f, Paint.Steel(Gold), 20);
            m.Tube(new[] { V(-0.04f, 0.95f, 0), V(-0.05f, 1.02f, 0), V(0, 1.06f, 0), V(0.05f, 1.02f, 0), V(0.04f, 0.95f, 0) }, 0.012f, 0.012f, Paint.Steel(Gold), 8);
        }

        public static void Mug(MeshBuilder m)
        {
            Paint china = Paint.Plain(Cream, 0.75f);
            m.Lathe(default, new[] { P(0, 0), P(0.3f, 0), P(0.34f, 0.03f), P(0.35f, 0.7f), P(0.36f, 0.74f), P(0.34f, 0.76f), P(0.31f, 0.72f), P(0.3f, 0.6f) }, china, 40);
            m.Cylinder(V(0, 0.6f, 0), 0.305f, 0.305f, 0.03f, Paint.Plain(0x3A1F12, 0.85f), 32);
            m.Lathe(V(0, 0.2f, 0), new[] { P(0.345f, 0), P(0.353f, 0.01f), P(0.356f, 0.3f), P(0.35f, 0.31f) }, Paint.Plain(Red, 0.7f), 40);
            m.Tube(new[] { V(0.33f, 0.62f, 0), V(0.5f, 0.6f, 0), V(0.52f, 0.38f, 0), V(0.46f, 0.2f, 0), V(0.33f, 0.16f, 0) }, 0.045f, 0.04f, china, 14);
            m.Tube(new[] { V(-0.06f, 0.64f, 0.02f), V(-0.02f, 0.86f, 0.01f), V(-0.09f, 1.02f, 0.03f) }, 0.03f, 0.004f, Paint.Light(0xDDE6F2, 0.35f), 8);
        }

        public static void CandyCane(MeshBuilder m)
        {
            // Lies in the snow, half out of it.
            m.At(V(0, 0.09f, -0.08f), R(82, 0, 8));
            for (int i = 0; i < 20; i++)
                m.Tube(new[] { Bend(i / 20f), Bend((i + 0.5f) / 20f), Bend((i + 1) / 20f) }, 0.075f, 0.075f, i % 2 == 0 ? Paint.Plain(Red, 0.8f) : Paint.Plain(0xF4EFE4, 0.8f), 16, 3);
            m.At();
            m.Ball(default, V(0.36f, 0.05f, 0.4f), Paint.Snow(), 3, 0.12f);

            Vector3 Bend(float t)
            {
                if (t < 0.62f) return V(-0.12f, -0.4f + t * 1.03f, 0);
                float a = (t - 0.62f) / 0.38f * 200 * Mathf.Deg2Rad;
                return V(0.04f - Mathf.Cos(a) * 0.16f, 0.24f + Mathf.Sin(a) * 0.16f, 0);
            }
        }

        public static void Lantern(MeshBuilder m)
        {
            Paint iron = Paint.Enamel(Black);
            m.Lathe(default, new[] { P(0, 0), P(0.28f, 0), P(0.3f, 0.03f), P(0.29f, 0.07f), P(0.22f, 0.1f), P(0, 0.1f) }, iron, 28);
            m.Cylinder(V(0, 0.1f, 0), 0.07f, 0.065f, 0.22f, Paint.Plain(Cream, 0.6f), 16);
            m.Lathe(V(0, 0.31f, 0), new[] { P(0.03f, 0), P(0.045f, 0.05f), P(0.02f, 0.13f), P(0, 0.17f) }, Paint.Light(Warm, 7), 12);
            for (int i = 0; i < 4; i++)
            {
                Quaternion q = R(0, i * 90 + 45, 0);
                m.Tube(new[] { q * V(0, 0.08f, 0.24f), q * V(0, 0.62f, 0.22f) }, 0.018f, 0.018f, iron, 8, 1);
                m.Tube(new[] { q * V(0, 0.34f, 0.23f), R(0, i * 90 + 90, 0) * V(0, 0.34f, 0.2f), R(0, i * 90 + 135, 0) * V(0, 0.34f, 0.23f) }, 0.01f, 0.01f, iron, 6);
            }
            m.Lathe(V(0, 0.6f, 0), new[] { P(0.27f, 0), P(0.29f, 0.02f), P(0.2f, 0.12f), P(0.09f, 0.2f), P(0.08f, 0.26f), P(0, 0.28f) }, Paint.Enamel(Red).Frosted(), 28);
            m.Tube(new[] { V(-0.12f, 0.78f, 0), V(-0.14f, 0.98f, 0), V(0, 1.07f, 0), V(0.14f, 0.98f, 0), V(0.12f, 0.78f, 0) }, 0.014f, 0.014f, Paint.Steel(), 8);
        }

        public static void TrafficCone(MeshBuilder m)
        {
            Paint orange = Paint.Plain(Orange, 0.45f);
            m.Box(V(0, 0.03f, 0), V(0.66f, 0.06f, 0.66f), Paint.Plain(Black, 0.35f), 0.025f);
            m.Lathe(V(0, 0.06f, 0), new[] { P(0.26f, 0), P(0.27f, 0.02f), P(0.2f, 0.28f) }, orange, 32);
            m.Lathe(V(0, 0.33f, 0), new[] { P(0.201f, 0), P(0.16f, 0.17f) }, Paint.Plain(0xF2F4F6, 0.7f), 32);
            m.Lathe(V(0, 0.49f, 0), new[] { P(0.161f, 0), P(0.13f, 0.12f) }, orange, 32);
            m.Lathe(V(0, 0.6f, 0), new[] { P(0.131f, 0), P(0.105f, 0.1f) }, Paint.Plain(0xF2F4F6, 0.7f), 32);
            m.Lathe(V(0, 0.69f, 0), new[] { P(0.106f, 0), P(0.075f, 0.13f), P(0.06f, 0.14f), P(0.05f, 0.1f) }, orange, 32);
            // Somebody in facilities has tried to be festive.
            m.Lathe(V(0, 0.74f, 0), new[] { P(0.1f, 0), P(0.14f, 0.01f), P(0.14f, 0.06f), P(0.09f, 0.08f) }, Paint.Wool(0xF1ECE2), 20);
            m.Tube(new[] { V(0, 0.79f, 0), V(0.01f, 0.92f, 0.01f), V(0.08f, 1.02f, 0.02f), V(0.18f, 0.97f, 0.02f) }, 0.095f, 0.02f, Paint.Wool(Red), 16, 5);
            m.Ball(V(0.2f, 0.95f, 0.02f), 0.042f, Paint.Wool(0xF1ECE2), 2, 0.1f, 6);
        }

        public static void Nutcracker(MeshBuilder m)
        {
            Paint skin = Paint.Plain(0xE8B08C, 0.5f), coat = Paint.Enamel(Red), white = Paint.Plain(0xF4EFE4, 0.6f), gold = Paint.Steel(Gold), black = Paint.Plain(Black, 0.6f);
            m.Lathe(default, new[] { P(0, 0), P(0.27f, 0), P(0.29f, 0.02f), P(0.29f, 0.08f), P(0.27f, 0.1f), P(0, 0.1f) }, Paint.Wood(0x3F2A1E).Frosted(0.5f), 32);
            foreach (int x in new[] { -1, 1 })
            {
                m.Lathe(V(x * 0.09f, 0.1f, 0), new[] { P(0.085f, 0), P(0.085f, 0.05f), P(0.07f, 0.09f), P(0.07f, 0.2f) }, black, 16);
                m.Lathe(V(x * 0.09f, 0.3f, 0), new[] { P(0.07f, 0), P(0.078f, 0.1f), P(0.085f, 0.18f) }, white, 16);
                m.Tube(new[] { V(x * 0.2f, 0.83f, 0), V(x * 0.27f, 0.68f, -0.02f), V(x * 0.23f, 0.5f, -0.06f) }, 0.055f, 0.05f, coat, 12);
                m.Ball(V(x * 0.225f, 0.47f, -0.065f), 0.05f, white, 2);
                m.Lathe(V(x * 0.2f, 0.85f, 0), new[] { P(0.02f, -0.02f), P(0.085f, -0.02f), P(0.08f, 0.02f), P(0, 0.05f) }, gold, 16);
                m.Ball(V(x * 0.055f, 1.05f, -0.13f), V(0.026f, 0.034f, 0.014f), white, 2).Ball(V(x * 0.055f, 1.05f, -0.143f), V(0.012f, 0.018f, 0.008f), black, 1);
            }
            m.Lathe(V(0, 0.46f, 0), new[] { P(0.15f, 0), P(0.19f, 0.03f), P(0.18f, 0.16f), P(0.2f, 0.36f), P(0.13f, 0.42f), P(0.08f, 0.44f) }, coat, 28);
            m.Lathe(V(0, 0.58f, 0), new[] { P(0.183f, 0), P(0.195f, 0.01f), P(0.195f, 0.04f), P(0.183f, 0.05f) }, black, 28);
            for (int i = 0; i < 3; i++) m.Ball(V(0, 0.68f + i * 0.065f, -0.19f), 0.018f, gold, 2);
            m.Lathe(V(0, 0.9f, 0), new[] { P(0.1f, 0), P(0.14f, 0.03f), P(0.145f, 0.2f), P(0.12f, 0.25f), P(0, 0.26f) }, skin, 28);
            m.Ball(V(0, 1.01f, -0.15f), V(0.03f, 0.04f, 0.04f), Paint.Plain(0xD98A6A, 0.5f), 2);
            // The jaw hangs open: it has just seen the figures.
            m.Box(V(0, 0.965f, -0.142f), V(0.13f, 0.022f, 0.02f), white, 0.006f).Box(V(0, 0.915f, -0.15f), V(0.12f, 0.035f, 0.035f), skin, 0.01f);
            m.Ball(V(0, 0.87f, -0.12f), V(0.1f, 0.075f, 0.05f), Paint.Wool(0xF1ECE2), 3, 0.08f, 5);
            m.Lathe(V(0, 1.13f, 0), new[] { P(0.15f, 0), P(0.155f, 0.02f), P(0.145f, 0.24f), P(0.16f, 0.26f), P(0, 0.28f) }, black, 28);
            m.Lathe(V(0, 1.16f, 0), new[] { P(0.156f, 0), P(0.162f, 0.01f), P(0.16f, 0.04f), P(0.152f, 0.05f) }, gold, 28);
            m.Tube(new[] { V(0, 1.3f, -0.15f), V(0, 1.42f, -0.17f), V(0, 1.5f, -0.13f) }, 0.035f, 0.02f, Paint.Wool(0xF1ECE2), 10);
        }

        public static void OfficeChair(MeshBuilder m)
        {
            Paint cloth = Paint.Wool(Navy).Frosted(0.8f), frame = Paint.Plain(Black, 0.45f), steel = Paint.Steel();
            for (int i = 0; i < 5; i++)
            {
                Quaternion q = R(0, i * 72 + 10, 0);
                m.Tube(new[] { V(0, 0.13f, 0), q * V(0, 0.11f, 0.2f), q * V(0, 0.08f, 0.4f) }, 0.035f, 0.025f, frame, 10);
                m.Cylinder(q * V(-0.022f, 0.04f, 0.41f), 0.04f, 0.04f, 0.044f, frame, 16, q * R(0, 0, -90));
            }
            m.Cylinder(V(0, 0.12f, 0), 0.035f, 0.035f, 0.25f, steel, 16);
            m.Box(V(0, 0.4f, 0), V(0.5f, 0.09f, 0.48f), cloth, 0.04f);
            m.Tube(new[] { V(0, 0.37f, 0.18f), V(0, 0.42f, 0.32f), V(0, 0.62f, 0.31f) }, 0.025f, 0.025f, frame, 10);
            m.At(V(0, 0.76f, 0.27f), R(8, 0, 0));
            m.Box(default, V(0.46f, 0.5f, 0.08f), cloth, 0.04f);
            m.Ball(V(0, 0.25f, 0), V(0.23f, 0.05f, 0.06f), Paint.Snow(), 3, 0.1f);
            m.At();
            foreach (int x in new[] { -1, 1 }) m.Tube(new[] { V(x * 0.24f, 0.37f, 0.06f), V(x * 0.31f, 0.45f, 0.06f), V(x * 0.31f, 0.57f, 0.05f), V(x * 0.3f, 0.59f, -0.12f) }, 0.022f, 0.03f, frame, 10);
            m.Ball(V(0, 0.45f, -0.02f), V(0.2f, 0.06f, 0.18f), Paint.Snow(), 3, 0.12f);
        }

        public static void FilingCabinet(MeshBuilder m)
        {
            Paint body = Paint.Enamel(0x5E6B62).Frosted(), front = Paint.Enamel(0x6D7A70), steel = Paint.Steel();
            m.Box(V(0, 0.62f, 0), V(0.5f, 1.2f, 0.62f), body, 0.025f);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.24f + i * 0.385f, open = i == 2 ? 0.17f : i == 0 ? 0.02f : 0;
                m.Box(V(0, y, -0.32f - open), V(0.45f, 0.35f, 0.04f), front, 0.015f);
                m.Tube(new[] { V(-0.09f, y + 0.05f, -0.34f - open), V(-0.08f, y + 0.05f, -0.385f - open), V(0.08f, y + 0.05f, -0.385f - open), V(0.09f, y + 0.05f, -0.34f - open) }, 0.012f, 0.012f, steel, 8);
                m.Box(V(0, y + 0.12f, -0.343f - open), V(0.13f, 0.05f, 0.008f), Paint.Plain(Cream), 0.003f);
                if (open < 0.1f) continue;
                foreach (int x in new[] { -1, 1 }) m.Box(V(x * 0.2f, y - 0.03f, -0.23f - open / 2), V(0.015f, 0.24f, open + 0.16f), body, 0.004f);
                for (int k = 0; k < 6; k++) m.Box(V((k % 3 - 1) * 0.02f, y + 0.05f + k % 2 * 0.03f, -0.3f - open + 0.04f + k * 0.026f), V(0.34f, 0.27f, 0.008f), Paint.Plain(k % 3 == 0 ? 0xD9B45B : 0xF1EAD8), 0.002f, R(-6 + k * 2, 0, k * 2 - 5));
            }
            m.Ball(V(0.04f, 1.23f, 0.03f), V(0.25f, 0.09f, 0.28f), Paint.Snow(), 3, 0.12f);
            m.Ball(default, V(0.36f, 0.06f, 0.42f), Paint.Snow(), 3, 0.12f);
        }
    }
}
