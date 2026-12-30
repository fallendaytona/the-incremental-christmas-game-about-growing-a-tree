using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>Village models. Props stand on the ground, fit a circle with diameter 1 and are scaled to their size in metres.</summary>
    public static class Models
    {
        const int Red = 0xB3262E, DarkRed = 0x7C1B24, Green = 0x1F5A3A, Teal = 0x1E6B66, Cream = 0xE7D9B8, Orange = 0xD9772B, Gold = 0xD9A441, Navy = 0x2A3A63,
            Timber = 0x6A4630, DarkTimber = 0x3F2A1E, Black = 0x23252C, Warm = 0xFFB65C;

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector2 P(float r, float y) { return new Vector2(r, y); }
        static Quaternion R(float x, float y, float z) { return Quaternion.Euler(x, y, z); }

        public static Mesh Prop(int tier, bool coarse = false)
        {
            var m = new MeshBuilder { Coarse = coarse };
            switch (tier)
            {
                case 0: Pebble(m); break;
                case 1: Mitten(m); break;
                case 2: Bucket(m); break;
                case 3: Sled(m); break;
                case 4: Fence(m); break;
                case 5: Snowman(m); break;
                case 6: Cart(m); break;
                case 7: Shed(m); break;
                case 8: Cottage(m); break;
                case 9: Church(m); break;
                case 10: PineHill(m); break;
                case 11: Clutter.PineCone(m); break;
                case 12: Clutter.Bauble(m); break;
                case 13: Clutter.Mug(m); break;
                case 14: Clutter.CandyCane(m); break;
                case 15: Gift(m, V(0.78f, 0.62f, 0.7f), DarkRed, Gold); break;
                case 16: Clutter.Lantern(m); break;
                case 17: Clutter.TrafficCone(m); break;
                case 18: Clutter.Nutcracker(m); break;
                case 19: Clutter.OfficeChair(m); break;
                default: Clutter.FilingCabinet(m); break;
            }
            return m.Build(Tuning.TierNames[tier]);
        }

        static void Pebble(MeshBuilder m)
        {
            m.Ball(V(0, 0.22f, 0), V(0.46f, 0.3f, 0.4f), Paint.Stone().Scaled(2).Frosted(), 3, 0.16f, 1.7f);
            m.Ball(V(0.3f, 0.1f, 0.24f), V(0.16f, 0.13f, 0.14f), Paint.Stone(0x6A7080).Scaled(2).Frosted(), 2, 0.15f);
        }

        static void Mitten(MeshBuilder m)
        {
            Paint wool = Paint.Wool(Red).Scaled(2);
            m.Ball(V(0, 0.2f, 0.12f), V(0.27f, 0.17f, 0.34f), wool, 3);
            m.Ball(V(0.27f, 0.17f, 0), V(0.11f, 0.11f, 0.2f), wool, 3, 0, 1, R(0, 35, 0));
            m.Lathe(V(0, 0.19f, -0.12f), new[] { P(0.19f, 0), P(0.24f, 0.02f), P(0.26f, 0.08f), P(0.23f, 0.12f), P(0.27f, 0.17f), P(0.26f, 0.24f), P(0.2f, 0.27f), P(0.16f, 0.2f) },
                Paint.Plaid(0xF2EBDD).Scaled(1.5f), 24, R(-90, 0, 0));
            m.Ball(V(0, 0.19f, -0.2f), V(0.19f, 0.19f, 0.04f), Paint.Wool(0x3A1519), 2);
        }

        static void Bucket(MeshBuilder m)
        {
            m.Lathe(V(0, 0, 0), new[] { P(0, 0.03f), P(0.28f, 0.03f), P(0.3f, 0), P(0.32f, 0.03f), P(0.42f, 0.66f), P(0.46f, 0.68f), P(0.47f, 0.72f), P(0.43f, 0.73f), P(0.4f, 0.68f), P(0.38f, 0.55f) }, Paint.Enamel(Teal), 32);
            m.Lathe(V(0, 0.2f, 0), new[] { P(0.35f, 0), P(0.365f, 0.015f), P(0.37f, 0.03f), P(0.358f, 0.045f) }, Paint.Steel(), 32);
            m.Ball(V(0, 0.62f, 0), V(0.4f, 0.24f, 0.4f), Paint.Snow(), 3, 0.08f);
            m.Tube(new[] { V(-0.44f, 0.66f, 0), V(-0.4f, 0.82f, 0.18f), V(0, 0.92f, 0.3f), V(0.4f, 0.82f, 0.18f), V(0.44f, 0.66f, 0) }, 0.017f, 0.017f, Paint.Steel(), 8);
            m.Tube(new[] { V(-0.12f, 0.91f, 0.29f), V(0, 0.925f, 0.3f), V(0.12f, 0.91f, 0.29f) }, 0.032f, 0.032f, Paint.Wood(Timber), 10);
        }

        static void Sled(MeshBuilder m)
        {
            foreach (int x in new[] { -1, 1 })
            {
                m.Tube(new[] { V(x * 0.21f, 0.03f, -0.46f), V(x * 0.21f, 0.025f, 0), V(x * 0.21f, 0.03f, 0.3f), V(x * 0.2f, 0.13f, 0.44f), V(x * 0.18f, 0.27f, 0.42f), V(x * 0.17f, 0.31f, 0.34f) }, 0.022f, 0.02f, Paint.Enamel(Red), 10, 8);
                foreach (float z in new[] { -0.32f, 0, 0.24f }) m.Box(V(x * 0.2f, 0.12f, z), V(0.035f, 0.2f, 0.05f), Paint.Wood(DarkTimber));
            }
            for (int i = -2; i <= 2; i++) m.Box(V(i * 0.1f, 0.235f, -0.03f), V(0.088f, 0.032f, 0.82f), Paint.Wood(0x9A6A42).Frosted(0.5f), 0.01f);
            foreach (float z in new[] { -0.32f, 0.24f }) m.Box(V(0, 0.205f, z), V(0.46f, 0.03f, 0.06f), Paint.Wood(DarkTimber));
            m.At(V(0, 0.25f, -0.16f), R(0, 9, 0));
            Gift(m, V(0.32f, 0.22f, 0.28f), Green, Gold);
            m.At(V(0.06f, 0.25f, 0.13f), R(0, -20, 0));
            Gift(m, V(0.2f, 0.14f, 0.18f), Cream, Red);
            m.At();
            m.Tube(new[] { V(-0.17f, 0.31f, 0.34f), V(-0.1f, 0.16f, 0.47f), V(0.05f, 0.12f, 0.49f), V(0.17f, 0.31f, 0.34f) }, 0.01f, 0.01f, Paint.Wool(Cream), 6);
        }

        /// <summary>A wrapped present standing at the origin.</summary>
        static void Gift(MeshBuilder m, Vector3 size, int paper, int ribbon)
        {
            Paint band = Paint.Plain(ribbon, 0.6f);
            float w = size.x * 0.16f;
            m.Box(V(0, size.y / 2, 0), size, Paint.Plain(paper, 0.45f), size.y * 0.06f);
            m.Box(V(0, size.y / 2, 0), V(w, size.y * 1.02f, size.z * 1.02f), band, size.y * 0.05f);
            m.Box(V(0, size.y / 2, 0), V(size.x * 1.02f, size.y * 1.02f, w), band, size.y * 0.05f);
            foreach (int x in new[] { -1, 1 })
                m.Tube(new[] { V(0, size.y, 0), V(x * w * 1.1f, size.y + w * 1.3f, 0), V(x * w * 2.1f, size.y + w * 0.9f, 0), V(x * w * 1.4f, size.y + w * 0.15f, 0), V(0, size.y, 0) }, w * 0.32f, w * 0.32f, band, 8);
            m.Ball(V(0, size.y + w * 0.3f, 0), w * 0.45f, band, 2);
        }

        static void Fence(MeshBuilder m)
        {
            Paint wood = Paint.Wood(0x8A5E3F).Frosted();
            for (int i = -2; i <= 2; i++)
            {
                float h = 0.48f + (i & 1) * 0.03f, w = 0.062f;
                m.Slab(V(i * 0.195f, 0, 0), new[] { P(-w, -0.02f), P(-w, h - 0.05f), P(0, h + 0.03f), P(w, h - 0.05f), P(w, -0.02f) }, 0.045f, wood, 0.008f, R(0, 0, i * 1.3f - 1));
            }
            m.Box(V(0, 0.15f, 0.045f), V(0.96f, 0.065f, 0.035f), Paint.Wood(Timber).Frosted(), 0.008f, R(0, 0, 0.8f));
            m.Box(V(0, 0.36f, 0.045f), V(0.96f, 0.065f, 0.035f), Paint.Wood(Timber).Frosted(), 0.008f, R(0, 0, -0.7f));
            var wire = new Vector3[11];
            for (int i = 0; i < 11; i++)
            {
                wire[i] = V(-0.48f + i * 0.096f, 0.44f - (i % 2) * 0.05f, -0.045f);
                if (i % 2 == 1) Bulb(m, wire[i], 0.022f, i / 2);
            }
            m.Tube(wire, 0.005f, 0.005f, Paint.Plain(Black), 6, 4);
            m.Ball(V(0, 0, 0), V(0.5f, 0.07f, 0.16f), Paint.Snow(), 3, 0.12f);
        }

        static readonly int[] BulbColours = { 0xFF5A46, 0xFFC04D, 0x58E08A, 0x5AB4FF };

        static void Bulb(MeshBuilder m, Vector3 top, float size, int colour)
        {
            m.Cylinder(top - Vector3.up * size * 0.6f, size * 0.45f, size * 0.45f, size * 0.9f, Paint.Plain(Black), 8);
            m.Ball(top - Vector3.up * size * 1.5f, V(size * 0.75f, size * 1.15f, size * 0.75f), Paint.Light(BulbColours[colour % 4], 5), 2);
        }

        static void Snowman(MeshBuilder m)
        {
            Paint snow = Paint.Snow().Scaled(1.4f), coal = Paint.Stone(0x2A2B31).Scaled(3);
            m.Ball(V(0, 0.32f, 0), V(0.39f, 0.35f, 0.39f), snow, 4, 0.03f).Ball(V(0, 0.79f, 0), V(0.28f, 0.26f, 0.28f), snow, 4, 0.03f).Ball(V(0, 1.14f, 0), V(0.2f, 0.19f, 0.2f), snow, 4, 0.02f);
            m.Lathe(V(0, 1.13f, 0.18f), new[] { P(0.04f, 0), P(0.036f, 0.06f), P(0.026f, 0.13f), P(0.012f, 0.2f), P(0, 0.215f) }, Paint.Plain(Orange, 0.3f), 14, R(84, 0, 0));
            foreach (int x in new[] { -1, 1 })
            {
                m.Ball(V(x * 0.072f, 1.2f, 0.175f), V(0.026f, 0.03f, 0.018f), coal, 2);
                m.Tube(new[] { V(x * 0.055f, 1.26f, 0.175f), V(x * 0.11f, 1.245f + (x + 1) * 0.012f, 0.155f) }, 0.01f, 0.008f, Paint.Bark(), 6);
                m.Tube(new[] { V(x * 0.24f, 0.86f, 0), V(x * 0.36f, 0.94f, 0.05f), V(x * 0.47f, 1.03f + x * 0.05f, 0.08f) }, 0.022f, 0.012f, Paint.Bark(), 8);
                m.Tube(new[] { V(x * 0.42f, 0.99f, 0.07f), V(x * 0.44f, 1.08f, 0.1f) }, 0.011f, 0.007f, Paint.Bark(), 6);
            }
            for (int i = -2; i <= 2; i++) m.Ball(V(i * 0.032f, 1.065f + i * i * 0.006f, 0.184f), 0.011f, coal, 1);
            // A bowler hat, a scarf and a tie. Even the snowmen are in sales.
            m.Lathe(V(0, 1.29f, 0), new[] { P(0.15f, 0), P(0.24f, 0.0f), P(0.25f, 0.018f), P(0.235f, 0.03f), P(0.15f, 0.028f), P(0.148f, 0.06f), P(0.14f, 0.15f), P(0.1f, 0.2f), P(0, 0.215f) }, Paint.Wool(Black), 28);
            m.Lathe(V(0, 1.325f, 0), new[] { P(0.149f, 0), P(0.156f, 0.005f), P(0.154f, 0.045f), P(0.147f, 0.05f) }, Paint.Plain(Red, 0.5f), 28);
            var scarf = new Vector3[13];
            for (int i = 0; i < 13; i++) { float a = i * Mathf.PI / 6; scarf[i] = V(Mathf.Sin(a) * 0.185f, 0.99f + 0.012f * Mathf.Cos(a * 2), Mathf.Cos(a) * 0.185f); }
            m.Tube(scarf, 0.048f, 0.048f, Paint.Plaid(0xE9D9C5), 10, 3);
            m.Slab(V(0, 0.93f, 0.262f), new[] { P(-0.03f, 0.03f), P(0.03f, 0.03f), P(0.022f, -0.01f), P(0.05f, -0.2f), P(0, -0.26f), P(-0.05f, -0.2f), P(-0.022f, -0.01f) }, 0.018f, Paint.Plain(Red, 0.5f), 0.005f, R(-14, 0, 0));
            m.Box(V(0.12f, 0.86f, 0.235f), V(0.1f, 0.055f, 0.012f), Paint.Plain(0xF7F4EA), 0.004f, R(-8, 27, 0));
            m.Ball(V(0, 0, 0), V(0.46f, 0.07f, 0.46f), Paint.Snow(), 3, 0.12f);
        }

        static void Cart(MeshBuilder m)
        {
            m.Box(V(0, 0.27f, 0), V(0.52f, 0.05f, 0.8f), Paint.Wood(Timber), 0.01f);
            foreach (int x in new[] { -1, 1 })
            {
                for (int i = 0; i < 2; i++) m.Box(V(x * 0.265f, 0.34f + i * 0.085f, 0), V(0.03f, 0.075f, 0.82f), Paint.Wood(Red).Frosted(0.6f), 0.008f);
                foreach (int z in new[] { -1, 1 })
                {
                    Wheel(m, V(x * 0.31f, 0.165f, z * 0.25f), 0.165f);
                    m.Tube(new[] { V(x * 0.25f, 0.3f, z * 0.38f), V(x * 0.25f, 0.95f, z * 0.38f) }, 0.014f, 0.014f, Paint.Wood(DarkTimber), 10, 1);
                }
            }
            foreach (int z in new[] { -1, 1 }) m.Box(V(0, 0.38f, z * 0.4f), V(0.52f, 0.16f, 0.03f), Paint.Wood(Red).Frosted(0.6f), 0.008f);
            // Striped awning that sags between its poles.
            for (int s = 0; s < 8; s++)
            {
                Paint cloth = Paint.Wool(s % 2 == 0 ? Red : Cream).Frosted(0.55f);
                float z0 = -0.46f + s * 0.115f, z1 = z0 + 0.115f;
                for (int k = -4; k < 4; k++) m.Quad(A(k, z0, 0), A(k, z1, 0), A(k + 1, z1, 0), A(k + 1, z0, 0), cloth);
                for (int k = -4; k < 4; k++) m.Quad(A(k + 1, z0, 0.02f), A(k + 1, z1, 0.02f), A(k, z1, 0.02f), A(k, z0, 0.02f), cloth);
                foreach (int x in new[] { -4, 4 })
                {
                    Vector3 a = A(x, z0, 0), b = A(x, z1, 0), low = V(Mathf.Sign(x) * 0.01f, -0.07f, 0), c = (a + b) / 2 + low * 1.35f;
                    m.Triangle(a, b, c, cloth); m.Triangle(b, a, c, cloth);
                }
            }
            m.Smooth();
            var random = new System.Random(5);
            int[] papers = { Green, Navy, Cream, Gold, DarkRed, Teal };
            for (int i = 0; i < 9; i++)
            {
                float size = 0.13f + 0.07f * (float)random.NextDouble();
                m.At(V((i % 3 - 1) * 0.16f, 0.295f + (i > 5 ? 0.17f : 0), (i / 3 % 2 - 0.5f) * 0.36f + (float)random.NextDouble() * 0.05f), R(0, random.Next(-25, 25), 0));
                Gift(m, V(size, size * 0.9f, size), papers[i % 6], i % 2 == 0 ? Gold : Red);
            }
            m.At();
            Lantern(m, V(0.25f, 0.8f, -0.47f), 0.09f);

            Vector3 A(int k, float z, float drop) { float u = k / 4f; return V(u * 0.33f, 1.06f - u * u * 0.12f - drop + 0.012f * Mathf.Sin(z * 9), z); }
        }

        static void Wheel(MeshBuilder m, Vector3 centre, float r)
        {
            Quaternion q = R(0, 0, 90);
            m.Lathe(centre + V(0.022f, 0, 0), new[] { P(r * 0.82f, 0), P(r * 0.96f, 0), P(r, 0.008f), P(r, 0.036f), P(r * 0.96f, 0.044f), P(r * 0.82f, 0.044f), P(r * 0.8f, 0.036f), P(r * 0.8f, 0.008f), P(r * 0.82f, 0) }, Paint.Wood(DarkTimber), 28, q);
            m.Cylinder(centre + V(0.03f, 0, 0), r * 0.2f, r * 0.2f, 0.06f, Paint.Steel(0x6B717D), 16, q);
            for (int i = 0; i < 8; i++) m.Box(centre + R(i * 45, 0, 0) * V(0, r * 0.5f, 0), V(0.02f, r * 0.7f, 0.022f), Paint.Wood(Timber), 0.005f, R(i * 45, 0, 0));
        }

        /// <summary>Hanging storm lantern; its hook is at the top.</summary>
        static void Lantern(MeshBuilder m, Vector3 hook, float size)
        {
            Paint iron = Paint.Steel(0x3A3D46);
            m.Tube(new[] { hook, hook - Vector3.up * size * 0.5f }, size * 0.05f, size * 0.05f, iron, 6, 1);
            m.Lathe(hook - Vector3.up * size * 1.75f, new[] { P(0, 0), P(size * 0.42f, 0), P(size * 0.45f, size * 0.08f), P(size * 0.34f, size * 0.16f) }, iron, 12);
            m.Cylinder(hook - Vector3.up * size * 1.6f, size * 0.3f, size * 0.3f, size * 0.85f, Paint.Light(Warm, 5), 12);
            m.Lathe(hook - Vector3.up * size * 0.8f, new[] { P(size * 0.34f, 0), P(size * 0.5f, 0.02f * size), P(size * 0.44f, size * 0.14f), P(size * 0.12f, size * 0.34f), P(0, size * 0.36f) }, iron, 12);
            for (int i = 0; i < 4; i++)
                m.Tube(new[] { hook + R(0, i * 90 + 45, 0) * V(0, -size * 1.65f, size * 0.36f), hook + R(0, i * 90 + 45, 0) * V(0, -size * 0.75f, size * 0.36f) }, size * 0.035f, size * 0.035f, iron, 6, 1);
        }

        /// <summary>Window with frame and glowing panes, facing -Z before rotation.</summary>
        static void Window(MeshBuilder m, Vector3 centre, float w, float h, Quaternion q, int frame, bool sill = true)
        {
            float t = w * 0.1f;
            m.Box(centre, V(w, h, t * 0.4f), Paint.Light(Warm, 2.6f), 0, q);
            Paint wood = Paint.Wood(frame).Frosted(0.7f);
            foreach (int s in new[] { -1, 1 })
            {
                m.Box(centre + q * V(s * w * 0.5f, 0, -t * 0.2f), V(t, h + t, t), wood, -1, q);
                m.Box(centre + q * V(0, s * h * 0.5f, -t * 0.2f), V(w + t, t, t), wood, -1, q);
            }
            m.Box(centre + q * V(0, 0, -t * 0.2f), V(t * 0.5f, h, t * 0.6f), wood, 0, q).Box(centre + q * V(0, 0, -t * 0.2f), V(w, t * 0.5f, t * 0.6f), wood, 0, q);
            if (sill) m.Box(centre + q * V(0, -h * 0.5f - t * 0.6f, -t * 0.9f), V(w + t * 2.6f, t * 0.8f, t * 2.4f), wood, -1, q);
        }

        static void Icicles(MeshBuilder m, Vector3 from, Vector3 to, int count, float length, int seed)
        {
            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float h = length * (0.35f + 0.65f * (float)random.NextDouble());
                m.Lathe(Vector3.Lerp(from, to, (i + (float)random.NextDouble() * 0.7f) / count), new[] { P(0, -h), P(h * 0.045f, -h * 0.6f), P(h * 0.1f, 0) }, Paint.Ice(0xC6E2F4), 6);
            }
        }

        /// <summary>A tiled roof with its ridge along Z, a thick snow blanket and overhanging eaves.</summary>
        static void Roof(MeshBuilder m, float y, float width, float height, float depth, float thick, int tiles, float snow)
        {
            float angle = Mathf.Atan2(height, width * 0.5f) * Mathf.Rad2Deg, length = Mathf.Sqrt(height * height + width * width * 0.25f);
            foreach (int s in new[] { -1, 1 })
            {
                Quaternion q = R(0, 0, -s * angle);
                Vector3 middle = V(s * width * 0.25f, y + height * 0.5f, 0), up = q * Vector3.up;
                m.Box(middle, V(length + thick, thick, depth), Paint.Tiles(tiles), thick * 0.2f, q);
                m.Box(middle + up * thick * 0.9f - q * V(s * length * 0.03f, 0, 0), V(length * 0.95f, thick * 1.5f, depth * 0.975f), Paint.Snow(), thick * 0.7f, q);
                if (snow > 0) Icicles(m, V(s * (width * 0.5f + thick * 0.2f), y - thick * 0.4f, -depth * 0.47f), V(s * (width * 0.5f + thick * 0.2f), y - thick * 0.4f, depth * 0.47f), 16, snow, 3 + s);
                foreach (int z in new[] { -1, 1 })
                    m.Box(V(s * width * 0.25f, y + height * 0.5f - thick * 0.35f, z * depth * 0.485f), V(length, thick * 1.7f, thick * 0.6f), Paint.Wood(DarkTimber).Frosted(0.5f), -1, q);
            }
            m.Tube(new[] { V(0, y + height + thick * 1.1f, -depth * 0.47f), V(0, y + height + thick * 1.25f, 0), V(0, y + height + thick * 1.1f, depth * 0.47f) }, thick * 1.1f, thick * 1.1f, Paint.Snow(), 12);
        }

        static void Gable(MeshBuilder m, float y, float width, float height, float z, Paint paint)
        {
            m.Slab(V(0, y, 0), new[] { P(-width / 2, 0), P(0, height), P(width / 2, 0) }, z * 2, paint);
        }

        static void Drift(MeshBuilder m, float x, float z, float height, int seed)
        {
            // Snow piled against the walls hides the hard edge to the ground.
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI / 5 + seed;
                m.Ball(V(Mathf.Cos(a) * x, 0, Mathf.Sin(a) * z), V(0.17f, height * (0.7f + 0.4f * Mathf.Sin(i * 2.3f + seed)), 0.17f), Paint.Snow(), 2, 0.1f);
            }
        }

        static void Door(MeshBuilder m, Vector3 foot, float w, float h, int colour)
        {
            m.Box(foot + V(0, h * 0.5f, 0), V(w, h, 0.02f), Paint.Wood(colour), 0.004f);
            foreach (int s in new[] { -1, 1 }) m.Box(foot + V(s * w * 0.56f, h * 0.5f, -0.004f), V(w * 0.13f, h * 1.04f, 0.036f), Paint.Wood(DarkTimber), 0.004f);
            m.Box(foot + V(0, h * 1.04f, -0.004f), V(w * 1.32f, w * 0.14f, 0.044f), Paint.Wood(DarkTimber).Frosted(), 0.004f);
            m.Ball(foot + V(w * 0.34f, h * 0.48f, -0.018f), w * 0.05f, Paint.Steel(Gold), 2);
            m.Box(foot + V(0, 0.008f, -0.05f), V(w * 1.5f, 0.022f, 0.09f), Paint.Stone().Frosted(), 0.004f);
            var wreath = new Vector3[13];
            for (int i = 0; i < 13; i++) { float a = i * Mathf.PI / 6; wreath[i] = foot + V(Mathf.Sin(a) * w * 0.25f, h * 0.7f + Mathf.Cos(a) * w * 0.25f, -0.02f); }
            m.Tube(wreath, w * 0.075f, w * 0.075f, Paint.Needles(), 8, 2);
            m.Ball(foot + V(0, h * 0.7f - w * 0.26f, -0.03f), w * 0.07f, Paint.Plain(Red, 0.6f), 2);
        }

        static void Shed(MeshBuilder m)
        {
            Paint wall = Paint.Wood(0x8C3B34).Scaled(0.7f);
            m.Box(V(0, 0.26f, 0), V(0.6f, 0.52f, 0.66f), wall, 0.004f);
            Gable(m, 0.52f, 0.6f, 0.27f, 0.33f, wall);
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) m.Box(V(x * 0.3f, 0.26f, z * 0.33f), V(0.045f, 0.53f, 0.045f), Paint.Wood(Cream), 0.006f);
            Roof(m, 0.5f, 0.76f, 0.34f, 0.82f, 0.028f, 0x4B4F62, 0.07f);
            Door(m, V(-0.1f, 0, -0.335f), 0.2f, 0.4f, Green);
            Window(m, V(0.16f, 0.29f, -0.335f), 0.12f, 0.13f, Quaternion.identity, Cream);
            Window(m, V(0.305f, 0.29f, 0.05f), 0.18f, 0.14f, R(0, -90, 0), Cream);
            Lantern(m, V(-0.1f, 0.6f, -0.4f), 0.05f);
            for (int i = 0; i < 7; i++) m.Cylinder(V(-0.34f, 0.045f + (i > 3 ? 0.075f : 0), (i > 3 ? i - 3.5f : i) * 0.085f - 0.12f), 0.042f, 0.042f, 0.2f, Paint.Bark(), 12, R(0, 0, 90));
            Drift(m, 0.34f, 0.37f, 0.06f, 1);
        }

        static void Cottage(MeshBuilder m)
        {
            Paint wall = Paint.Plaster(Cream), beam = Paint.Wood(DarkTimber);
            m.Box(V(0, 0.03f, 0), V(0.62f, 0.09f, 0.72f), Paint.Stone().Frosted(), 0.008f);
            m.Box(V(0, 0.24f, 0), V(0.58f, 0.4f, 0.68f), wall, 0.004f);
            Gable(m, 0.44f, 0.58f, 0.36f, 0.34f, wall);
            // Timber frame.
            foreach (int z in new[] { -1, 1 })
            {
                foreach (float x in new[] { -0.28f, 0.28f }) m.Box(V(x, 0.25f, z * 0.337f), V(0.035f, 0.4f, 0.024f), beam, 0.004f);
                m.Box(V(0, 0.43f, z * 0.34f), V(0.6f, 0.035f, 0.024f), beam, 0.004f).Box(V(0, 0.62f, z * 0.34f), V(0.28f, 0.026f, 0.022f), beam, 0.004f);
                m.Box(V(0, 0.6f, z * 0.341f), V(0.028f, 0.34f, 0.022f), beam, 0.004f);
                foreach (int s in new[] { -1, 1 }) m.Box(V(s * 0.12f, 0.525f, z * 0.34f), V(0.024f, 0.2f, 0.02f), beam, 0.004f, R(0, 0, s * 40));
            }
            foreach (int x in new[] { -1, 1 })
            {
                foreach (float z in new[] { -0.33f, 0, 0.33f }) m.Box(V(x * 0.292f, 0.25f, z), V(0.02f, 0.4f, 0.03f), beam, 0.004f);
                foreach (int z in new[] { -1, 1 }) Window(m, V(x * 0.293f, 0.26f, z * 0.165f), 0.12f, 0.14f, R(0, -90 * x, 0), 0x7A2E2A);
            }
            Roof(m, 0.42f, 0.78f, 0.47f, 0.84f, 0.026f, 0x5A3A3A, 0.055f);
            m.Box(V(0.19f, 0.78f, 0.16f), V(0.11f, 0.42f, 0.11f), Paint.Brick(), 0.004f).Box(V(0.19f, 0.99f, 0.16f), V(0.14f, 0.035f, 0.14f), Paint.Stone().Frosted(), 0.006f);
            m.Cylinder(V(0.19f, 1, 0.16f), 0.03f, 0.026f, 0.05f, Paint.Brick(0x7C3B2E), 12);
            Door(m, V(0, 0.03f, -0.35f), 0.12f, 0.26f, Teal);
            foreach (int s in new[] { -1, 1 }) Window(m, V(s * 0.185f, 0.25f, -0.345f), 0.12f, 0.14f, Quaternion.identity, 0x7A2E2A);
            Window(m, V(0, 0.55f, -0.352f), 0.09f, 0.09f, Quaternion.identity, 0x7A2E2A, false);
            Lantern(m, V(0.085f, 0.36f, -0.38f), 0.03f);
            // A string of lights under the eaves.
            var wire = new Vector3[15];
            for (int i = 0; i < 15; i++)
            {
                float u = i / 7f - 1;
                wire[i] = V(u * 0.37f, 0.44f + (1 - Mathf.Abs(u)) * 0.445f - (i % 2) * 0.016f, -0.435f);
                if (i % 2 == 1) Bulb(m, wire[i], 0.011f, i / 2);
            }
            m.Tube(wire, 0.0025f, 0.0025f, Paint.Plain(Black), 5, 3);
            Drift(m, 0.33f, 0.38f, 0.055f, 2);
        }

        static void Church(MeshBuilder m)
        {
            Paint stone = Paint.Stone(0x8F94A2);
            m.Box(V(0, 0.22f, 0.12f), V(0.4f, 0.44f, 0.62f), stone, 0.004f);
            Gable(m, 0.44f, 0.4f, 0.27f, 0.42f, stone);
            m.Transform = Matrix4x4.Translate(V(0, 0, 0.13f));
            Roof(m, 0.42f, 0.54f, 0.35f, 0.68f, 0.02f, 0x3F4660, 0.04f);
            m.At();
            for (int i = 0; i < 4; i++)
                foreach (int x in new[] { -1, 1 })
                {
                    m.Box(V(x * 0.215f, 0.17f, i * 0.17f - 0.13f), V(0.045f, 0.34f, 0.04f), stone.Frosted(), 0.006f);
                    if (i < 3) Arch(m, V(x * 0.202f, 0.13f, i * 0.17f - 0.045f), 0.075f, 0.2f, R(0, -90 * x, 0));
                }
            // Tower with belfry and spire.
            m.Box(V(0, 0.42f, -0.28f), V(0.25f, 0.84f, 0.25f), stone, 0.004f);
            foreach (float y in new[] { 0.44f, 0.8f }) m.Box(V(0, y, -0.28f), V(0.28f, 0.03f, 0.28f), stone.Frosted(), 0.006f);
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
                {
                    m.Box(V(x * 0.125f, 0.3f, -0.28f + z * 0.125f), V(0.045f, 0.6f, 0.045f), stone.Frosted(), 0.006f);
                    m.Lathe(V(x * 0.12f, 0.81f, -0.28f + z * 0.12f), new[] { P(0.022f, 0), P(0.024f, 0.04f), P(0.012f, 0.07f), P(0, 0.12f) }, stone.Frosted(), 8);
                }
            for (int i = 0; i < 4; i++) Arch(m, V(0, 0.55f, -0.28f) + R(0, i * 90, 0) * V(0, 0, -0.127f), 0.09f, 0.19f, R(0, i * 90, 0));
            m.Lathe(V(0, 0.82f, -0.28f), new[] { P(0, 0), P(0.185f, 0), P(0.19f, 0.012f), P(0.13f, 0.1f), P(0.06f, 0.34f), P(0.008f, 0.58f), P(0, 0.58f) }, Paint.Tiles(0x3F4660).Frosted(0.8f), 8, R(0, 22.5f, 0));
            m.Transform = Matrix4x4.Translate(V(0, 1.45f, -0.28f));
            m.Slab(Vector3.zero, Star5(0.055f, 0.024f), 0.02f, Paint.Light(0xFFD779, 4), 0.004f);
            m.At();
            // Clock: always five minutes to the deadline.
            m.Cylinder(V(0, 0.36f, -0.405f), 0.065f, 0.065f, 0.02f, Paint.Light(0xFFE3B0, 1.4f), 28, R(-90, 0, 0));
            m.Box(V(-0.008f, 0.38f, -0.43f), V(0.008f, 0.045f, 0.006f), Paint.Plain(Black), 0, R(0, 0, 15)).Box(V(-0.006f, 0.372f, -0.43f), V(0.01f, 0.03f, 0.006f), Paint.Plain(Black), 0, R(0, 0, 0));
            Door(m, V(0, 0, -0.41f), 0.11f, 0.2f, DarkRed);
            Drift(m, 0.25f, 0.46f, 0.035f, 3);
        }

        public static Vector2[] Star5(float outer, float inner)
        {
            var p = new Vector2[10];
            for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5; p[i] = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (i % 2 == 0 ? outer : inner); }
            return p;
        }

        /// <summary>Glowing arched window, facing -Z before rotation.</summary>
        static void Arch(MeshBuilder m, Vector3 foot, float w, float h, Quaternion q)
        {
            var o = new Vector2[13];
            var big = new Vector2[13];
            o[0] = P(-w / 2, 0); o[12] = P(w / 2, 0);
            for (int i = 0; i <= 10; i++) { float a = Mathf.PI * (1 - i / 10f); o[i + 1] = new Vector2(Mathf.Cos(a) * w / 2, h - w / 2 + Mathf.Sin(a) * w * 0.7f); }
            for (int i = 0; i < 13; i++) big[i] = new Vector2(o[i].x * 1.32f, i % 12 == 0 ? -w * 0.12f : (o[i].y - h * 0.5f) * 1.12f + h * 0.5f);
            m.Slab(foot, big, w * 0.2f, Paint.Stone(0x6E7484).Frosted(0.5f), w * 0.05f, q);
            m.Slab(foot + q * V(0, 0, -w * 0.06f), o, w * 0.16f, Paint.Light(Warm, 2.4f), 0, q);
            m.Box(foot + q * V(0, h * 0.5f, -w * 0.15f), V(w * 0.08f, h, w * 0.05f), Paint.Steel(0x3A3D46), 0, q).Box(foot + q * V(0, h * 0.5f, -w * 0.15f), V(w, w * 0.08f, w * 0.05f), Paint.Steel(0x3A3D46), 0, q);
        }

        static void PineHill(MeshBuilder m)
        {
            m.Ball(V(0, -0.02f, 0), V(0.5f, 0.24f, 0.5f), Paint.Snow(), 4, 0.07f, 1.8f);
            var random = new System.Random(3);
            for (int i = 0; i < 13; i++)
            {
                float a = i * 2.4f, r = 0.4f * Mathf.Sqrt(i / 13f), y = 0.22f * Mathf.Sqrt(1 - r * r * 4.2f) - 0.03f;
                Pine(m, V(r * Mathf.Cos(a), y, r * Mathf.Sin(a)), 0.24f + 0.15f * (float)random.NextDouble(), i, 1);
            }
            m.Ball(V(0.3f, 0.12f, -0.22f), V(0.07f, 0.05f, 0.06f), Paint.Stone().Frosted(), 2, 0.15f);
        }

        /// <summary>A snowy pine with ragged, drooping branches. Fine 1 is enough for a crowd, 2 for a single tree.</summary>
        public static void Pine(MeshBuilder m, Vector3 foot, float h, int seed, int fine)
        {
            m.Cylinder(foot - Vector3.up * h * 0.03f, h * 0.045f, h * 0.02f, h * 0.5f, Paint.Bark(), 8);
            int layers = 3 + fine * 2;
            for (int i = 0; i < layers; i++)
            {
                float t = i / (float)layers;
                Skirt(m, foot + Vector3.up * h * (0.16f + t * 0.66f), h * 0.3f * (1 - t * 0.78f), h * (0.36f - t * 0.1f), 5 + fine * 3, seed * 7 + i, Paint.Needles(i % 2 == 0 ? 0x24543B : 0x1C4632).Frosted(1.3f));
            }
        }

        /// <summary>One ring of branches: a cone whose rim runs out into drooping tips.</summary>
        public static void Skirt(MeshBuilder m, Vector3 foot, float radius, float height, int tips, int seed, Paint paint)
        {
            var random = new System.Random(seed);
            int n = tips * 2;
            float turn = (float)random.NextDouble() * 6.28f;
            var rim = new Vector3[n];
            var mid = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                float a = turn + k * Mathf.PI * 2 / n, r = radius * (k % 2 == 0 ? 0.92f + 0.2f * (float)random.NextDouble() : 0.66f);
                rim[k] = foot + V(Mathf.Cos(a) * r, k % 2 == 0 ? -height * 0.07f : height * 0.07f, Mathf.Sin(a) * r);
                mid[k] = foot + V(Mathf.Cos(a) * radius * (k % 2 == 0 ? 0.55f : 0.43f), height * 0.32f, Mathf.Sin(a) * radius * (k % 2 == 0 ? 0.55f : 0.43f));
            }
            Vector3 top = foot + Vector3.up * height, under = foot + Vector3.up * height * 0.22f;
            for (int k = 0; k < n; k++)
            {
                int j = (k + 1) % n;
                m.Quad(rim[k], mid[k], mid[j], rim[j], paint);
                m.Triangle(mid[k], top, mid[j], paint);
                m.Triangle(rim[j], under, rim[k], paint);
            }
            m.Smooth();
        }

        // ---- Scenery ----

        public static Mesh Basin()
        {
            var m = new MeshBuilder();
            const int stones = 20;
            for (int i = 0; i < stones; i++)
            {
                float a = i * 360f / stones;
                Vector3 p = R(0, a, 0) * V(0, 0.2f, Tuning.BasinRadius);
                m.Box(p, V(1.06f, 0.5f + (i % 3) * 0.05f, 0.55f), Paint.Stone(i % 2 == 0 ? 0x8A90A0 : 0x747A8C).Frosted(0.8f), 0.07f, R(0, a + (i % 3 - 1) * 2, 0));
                if (i % 5 != 0) continue;
                m.At(p + Vector3.up * 0.27f, R(0, a, 0));
                m.Cylinder(Vector3.zero, 0.2f, 0.17f, 0.12f, Paint.Steel(0x3A3D46), 16).Ball(V(0, 0.27f, 0), 0.17f, Paint.Light(Warm, 4), 3);
                m.At();
            }
            m.Cylinder(V(0, 0.02f, 0), Tuning.BasinRadius - 0.22f, Tuning.BasinRadius - 0.22f, 0.1f, Paint.Ice(), 40);
            return m.Build("Basin");
        }

        /// <summary>Lamp post, 3.6 m tall, with the light at the end of its arm at (0, 3.05, 0.75).</summary>
        public static Mesh LampPost()
        {
            var m = new MeshBuilder();
            Paint iron = Paint.Enamel(0x1F4A45);
            m.Lathe(Vector3.zero, new[] { P(0, 0), P(0.24f, 0), P(0.25f, 0.06f), P(0.2f, 0.14f), P(0.12f, 0.22f), P(0.11f, 0.5f), P(0.13f, 0.54f), P(0.08f, 0.62f), P(0.055f, 3.3f), P(0.08f, 3.34f), P(0.05f, 3.42f), P(0, 3.5f) }, iron, 18);
            m.Tube(new[] { V(0, 3.1f, 0), V(0, 3.5f, 0.2f), V(0, 3.55f, 0.55f), V(0, 3.35f, 0.75f) }, 0.035f, 0.03f, iron, 10);
            m.Lathe(V(0, 3.05f, 0.75f), new[] { P(0.33f, 0), P(0.35f, 0.015f), P(0.3f, 0.09f), P(0.12f, 0.24f), P(0.07f, 0.33f), P(0, 0.34f) }, iron.Frosted(), 22);
            m.Lathe(V(0, 3.04f, 0.75f), new[] { P(0, -0.07f), P(0.12f, -0.05f), P(0.17f, 0), P(0.32f, 0.02f) }, Paint.Light(Warm, 7), 18);
            // A red and white candy stripe, sponsored.
            for (int i = 0; i < 5; i++) m.Cylinder(V(0, 0.75f + i * 0.17f, 0), 0.083f, 0.083f, 0.085f, Paint.Plain(i % 2 == 0 ? Red : 0xF2EFE6, 0.5f), 16);
            m.Ball(V(0, 0.02f, 0), V(0.42f, 0.12f, 0.42f), Paint.Snow(), 3, 0.12f);
            return m.Build("Lamp post");
        }

        /// <summary>Brazier without its flames, 1 unit across.</summary>
        public static Mesh Brazier()
        {
            var m = new MeshBuilder();
            Paint iron = Paint.Steel(0x3A3D46);
            for (int i = 0; i < 3; i++) m.Tube(new[] { R(0, i * 120, 0) * V(0, 0, 0.42f), R(0, i * 120, 0) * V(0, 0.3f, 0.24f), R(0, i * 120, 0) * V(0, 0.62f, 0.36f) }, 0.035f, 0.03f, iron, 8);
            m.Lathe(V(0, 0.42f, 0), new[] { P(0, 0), P(0.2f, 0.02f), P(0.36f, 0.14f), P(0.42f, 0.32f), P(0.46f, 0.34f), P(0.45f, 0.38f), P(0.39f, 0.35f), P(0.3f, 0.22f), P(0, 0.2f) }, iron, 24);
            var random = new System.Random(2);
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2.4f, r = 0.3f * Mathf.Sqrt(i / 14f);
                m.Ball(V(Mathf.Cos(a) * r, 0.7f + 0.05f * (float)random.NextDouble(), Mathf.Sin(a) * r), V(0.09f, 0.07f, 0.08f), i % 3 == 0 ? Paint.Stone(0x2A2B31) : Paint.Light(0xFF6A1F, 3), 1, 0.2f);
            }
            return m.Build("Brazier");
        }

        /// <summary>Bare, wet stones where the heat keeps the snow away, with radius 1.</summary>
        /// <summary>How far the thaw reaches in a direction, as a share of its radius: bays and tongues, no circle.</summary>
        public static float ThawEdge(float turn) { return 1 + 0.13f * Mathf.Sin(turn * 2 + 0.7f) + 0.09f * Mathf.Sin(turn * 3 + 2.1f) + 0.04f * Mathf.Sin(turn * 7 + 4); }

        public static Mesh HeatRing(bool bank = true)
        {
            var m = new MeshBuilder();
            const int n = 72;
            // Paving and earth that were there all along. Their material takes the grain from the world.
            Paint soot = Paint.Stone(0x6B5A55), earth = Paint.Stone(0x85706A), slush = Paint.Plain(0x99909E, 0.55f), snow = Paint.Snow();
            // Outer edge of each band, its height and how ragged it is. Heights are squashed by the scale of the ring.
            float[] radius = { 0.42f, 0.7f, 0.89f, 0.99f, 1.12f }, height = { 0.012f, 0.02f, 0.03f, 0.22f, 0 }, ragged = { 0.035f, 0.035f, 0.025f, 0.025f, 0.03f };
            Paint[] paint = { soot, earth, slush, snow, snow };
            // Without a bank: flat, at the heights of the trail behind it.
            if (!bank) height = new[] { 0.012f, 0.012f, -0.01f };
            System.Func<int, int, Vector3> at = (band, i) =>
            {
                Vector3 way = R(0, i % n * 360f / n, 0) * Vector3.forward;
                // Long soft bays, a different set on every band: no points, which made a star of it.
                float turn = i % n * Mathf.PI * 2 / n, wobble = Mathf.Sin(turn * 3 + band * 1.9f) + 0.6f * Mathf.Sin(turn * 5 + band * 4.3f);
                return way * (radius[band] * ThawEdge(turn) + ragged[band] * wobble) + Vector3.up * height[band];
            };
            for (int i = 0; i < n; i++)
            {
                m.Triangle(Vector3.up * 0.012f, at(0, i), at(0, i + 1), soot);
                for (int band = 1; band < height.Length; band++)
                {
                    // Without a bank the slush lies flat and low: sloping down from the earth, it showed as a thin line across the trail.
                    Vector3 drop = !bank && band == 2 ? Vector3.up * (height[2] - height[1]) : Vector3.zero;
                    m.Quad(at(band - 1, i) + drop, at(band, i), at(band, i + 1), at(band - 1, i + 1) + drop, paint[band]);
                    // The step this leaves is closed, or the ground below shines through it.
                    if (drop != Vector3.zero) m.Quad(at(1, i), at(1, i) + drop, at(1, i + 1) + drop, at(1, i + 1), earth);
                }
            }
            return m.Build("Heat ring");
        }

        /// <summary>A sign board on two posts, 2 m wide; text goes at (0, 1.55, -0.07).</summary>
        public static Mesh Sign()
        {
            var m = new MeshBuilder();
            foreach (int x in new[] { -1, 1 }) m.Box(V(x * 0.8f, 0.85f, 0.03f), V(0.11f, 1.8f, 0.11f), Paint.Wood(DarkTimber).Frosted(), 0.02f);
            m.Box(V(0, 1.5f, 0), V(2.1f, 1, 0.09f), Paint.Enamel(Green), 0.03f).Box(V(0, 1.5f, -0.035f), V(1.98f, 0.88f, 0.05f), Paint.Plain(0xEFE6CF), 0.02f);
            m.Box(V(0, 2.04f, 0), V(2.14f, 0.12f, 0.2f), Paint.Snow(), 0.05f);
            foreach (int x in new[] { -1, 1 }) m.Ball(V(x * 0.8f, 0, 0.03f), V(0.3f, 0.12f, 0.25f), Paint.Snow(), 2, 0.1f);
            return m.Build("Sign");
        }

        public static Mesh Ground()
        {
            var m = new MeshBuilder();
            float[] radii = { 0, 3, 6, 9, 12, 16, 20, 25, 30, 36, 43, 52, 62, 74, 88, 101, 115, 132, 150, 170, 190, 215, 242, 270, 300, 312, 326, 342, 362, 390, 430, 480, 540, 620, 720 };
            const int sides = 120;
            for (int i = 0; i < radii.Length - 1; i++)
                for (int k = 0; k < sides; k++) m.Quad(At(i, k + 1), At(i + 1, k + 1), At(i + 1, k), At(i, k), Paint.Snow());
            m.Smooth(-1);
            return m.Build("Ground");

            Vector3 At(int i, int k)
            {
                float a = (k % sides) * Mathf.PI * 2 / sides, r = radii[i], x = r * Mathf.Cos(a), z = r * Mathf.Sin(a);
                return V(x, GroundHeight(x, z), z);
            }
        }

        /// <summary>The village is flat because the rules are; hills start behind the last ice wall.</summary>
        public static float GroundHeight(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z), flat = -0.05f * Mathf.PerlinNoise(x * 0.3f + 9, z * 0.3f + 9);
            if (r < 308) return flat;
            float hills = Mathf.PerlinNoise(x * 0.011f + 50, z * 0.011f + 50), peaks = Mathf.PerlinNoise(x * 0.03f + 7, z * 0.03f + 3);
            return flat + (r - 308) * (0.12f + 0.5f * hills) + Mathf.Min(1, (r - 308) / 120) * peaks * 45;
        }

        /// <summary>The four avenues: trodden snow between low, uneven banks.</summary>
        public static Mesh Avenues()
        {
            var m = new MeshBuilder();
            // Distance from the edge of the path in bank widths, and height in bank heights.
            Vector2[] bank = { P(-0.25f, 0), P(0, 0.12f), P(0.3f, 0.7f), P(0.6f, 1), P(1, 0.75f), P(1.5f, 0.2f), P(2.1f, -0.6f) };
            for (int side = 0; side < 4; side++)
            {
                Quaternion q = R(0, side * 90, 0);
                float from = Tuning.BasinRadius + 0.4f;
                while (from < 299)
                {
                    float to = Mathf.Min(300, from + 0.7f + from * 0.03f);
                    m.Quad(q * Edge(from, -1, 0), q * Edge(to, -1, 0), q * Edge(to, 1, 0), q * Edge(from, 1, 0), Paint.PackedSnow());
                    foreach (int s in new[] { -1, 1 })
                        for (int i = 0; i < bank.Length - 1; i++)
                        {
                            Paint paint = i == 0 ? Paint.PackedSnow() : Paint.Snow();
                            Vector3 a = q * Edge(from, s, i), b = q * Edge(to, s, i), c = q * Edge(to, s, i + 1), d = q * Edge(from, s, i + 1);
                            if (s > 0) m.Quad(a, b, c, d, paint);
                            else m.Quad(d, c, b, a, paint);
                        }
                    from = to;

                    Vector3 Edge(float r, int s, int i)
                    {
                        float wide = 0.3f + r * 0.004f, rough = MeshBuilder.Noise(V(r * 0.9f, s * 3 + side * 7, i * 0.7f));
                        return V(s * (Width(r, side) + (bank[i].x + rough * 0.18f) * wide), 0.012f + bank[i].y * (0.07f + r * 0.0004f) * (1 + rough * 0.6f), r);
                    }
                }
                m.Smooth(-1);
            }
            return m.Build("Avenues");

            }

        /// <summary>Half the width of an avenue at this distance from the tree.</summary>
        public static float Width(float r, int side) { return 1.1f + r * 0.026f + 0.18f * Mathf.Sin(r * 0.7f + side); }
    }
}
