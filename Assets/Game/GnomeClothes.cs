using System;
using UnityEngine;
using static ChristmasTree.GnomeParts;

namespace ChristmasTree
{
    /// <summary>
    /// The wardrobe of the crew: clothes, hats and beards, each in several colours so that no two gnomes look the same.
    /// Choice 0 of each kind is what they were hired in. Every mesh is built when it is first worn.
    /// </summary>
    public static class GnomeClothes
    {
        public const int HiVis = 0, Pyjamas = 1, Suit = 2, Hawaii = 3, Jumper = 4, Tuxedo = 5;
        public const int Pointed = 0, Hard = 1, Bobble = 2, Cone = 3, Topper = 4, Crown = 5;
        public const int Natural = 0, Braided = 1, Moustache = 2, Candyfloss = 3, Lights = 4;

        /// <summary>How a loose part hangs from its parent.</summary>
        public struct Hang { public Vector3 At, Rest; public float Length, Hertz, Damping, Sag; }

        const int White = 0xF4F1E8, Black = 0x15161C, Brass = 0xE3B04A;
        // One entry per coat colour of a gnome.
        static readonly int[] Flannel = { 0xC4DAF3, 0xF8CFDA, 0xD5EDC8, 0xF8E8BA, 0xDCD0F2 }, Stripe = { 0x4F7CC4, 0xD85C83, 0x5E9E4C, 0xDF9430, 0x8463BF };
        static readonly int[] Cloths = { 0x33466E, 0x6B6F78, 0x7A5638, 0x6E2C3C, 0x3E5B45 }, Ties = { 0xE0342E, 0xF2B824, 0x3D8FE0, 0x4FB04A, 0xE86AA0 };
        static readonly int[] Shirts = { 0x18A3B8, 0xE8452F, 0xF08C1C, 0x7B3FB0, 0x2E9E58 }, Petals = { 0xFFD23C, 0xFFF3E0, 0xFF4F7B, 0xFFC21E, 0xFF7A2A };
        static readonly int[] Yarn = { 0xB3202A, 0x1F6B45, 0x2A4F9E, 0x7A2D7C, 0xC65A1C }, Knit = { 0xF4F1E8, 0xF4F1E8, 0xF7D34A, 0xF4F1E8, 0x2B2F4A };
        static readonly int[] Silks = { 0xC8262F, 0x2E63C9, 0xD9A21E, 0x7E37A8, 0x1E8A5A };
        static readonly int[] Fluffs = { 0xFF8FC4, 0x8FD0FF, 0xFFB0D8, 0xB79BFF, 0x9BF0CF };
        static readonly int[] Bulbs = { 0xFF3B30, 0xFFC02E, 0x35D65A, 0x3A9BFF, 0xFF5FD0 };

        /// <summary>The outline of a gnome's trunk.</summary>
        static readonly Vector2[] Torso = { P(0, -0.03f), P(0.15f, -0.075f), P(0.178f, -0.08f), P(0.19f, -0.065f), P(0.192f, 0), P(0.198f, 0.05f), P(0.196f, 0.12f), P(0.184f, 0.19f), P(0.16f, 0.255f), P(0.125f, 0.305f), P(0.075f, 0.335f), P(0, 0.34f) };
        /// <summary>The same without the bottom and the neck, for things worn over it.</summary>
        static readonly Vector2[] Side = { P(0.178f, -0.08f), P(0.19f, -0.065f), P(0.192f, 0), P(0.198f, 0.05f), P(0.196f, 0.12f), P(0.184f, 0.19f), P(0.16f, 0.255f), P(0.125f, 0.305f), P(0.09f, 0.33f) };

        // ---- Helpers ----

        /// <summary>Turns a profile like Lathe, but each patch has a paint of its own, or is left out. Patch 0 is in front; they count towards the gnome's right.</summary>
        static void Wrap(MeshBuilder m, Vector2[] profile, int sides, Func<int, int, Paint?> paint)
        {
            for (int k = 0; k < sides; k++)
            {
                Vector3 a = Around(k - 0.5f), b = Around(k + 0.5f);
                for (int i = 0; i < profile.Length - 1; i++)
                {
                    Paint? p = paint(k, i);
                    if (p.HasValue) m.Quad(a * profile[i].x + Vector3.up * profile[i].y, a * profile[i + 1].x + Vector3.up * profile[i + 1].y, b * profile[i + 1].x + Vector3.up * profile[i + 1].y, b * profile[i].x + Vector3.up * profile[i].y, p.Value);
                }
            }
            m.Smooth();

            Vector3 Around(float k) { float t = k * Mathf.PI * 2 / sides; return V(-Mathf.Sin(t), 0, Mathf.Cos(t)); }
        }

        /// <summary>The same profile in rings of equal height, for patterns.</summary>
        static Vector2[] Fine(Vector2[] p, int rings, float wider = 0)
        {
            var all = new Vector2[rings + 1];
            float whole = 0;
            for (int i = 1; i < p.Length; i++) whole += (p[i] - p[i - 1]).magnitude;
            for (int k = 0; k <= rings; k++)
            {
                float left = whole * k / rings;
                int i = 1;
                while (i < p.Length - 1 && left > (p[i] - p[i - 1]).magnitude) { left -= (p[i] - p[i - 1]).magnitude; i++; }
                all[k] = Vector2.Lerp(p[i - 1], p[i], left / (p[i] - p[i - 1]).magnitude) + Vector2.right * wider;
            }
            return all;
        }

        /// <summary>Radius of the trunk at a height.</summary>
        static float Wide(float y)
        {
            for (int i = 1; i < Side.Length; i++) if (y <= Side[i].y) return Mathf.Lerp(Side[i - 1].x, Side[i].x, Mathf.InverseLerp(Side[i - 1].y, Side[i].y, y));
            return Side[Side.Length - 1].x;
        }

        /// <summary>A point on the trunk: degrees from the front, height, and how far off the surface.</summary>
        static Vector3 On(float angle, float y, float off = 0) { return R(0, angle, 0) * V(0, y, Wide(y) + off); }

        /// <summary>Lies along Z from the shoulder to the elbow, or on to the wrist.</summary>
        static readonly Vector2[] Upper = { P(0, -0.062f), P(0.036f, -0.05f), P(0.055f, -0.026f), P(0.062f, 0), P(0.056f, 0.09f), P(0.05f, 0.165f), P(0.034f, 0.202f), P(0, 0.214f) };
        static readonly Vector2[] Fore = { P(0, -0.05f), P(0.034f, -0.036f), P(0.05f, 0), P(0.052f, 0.1f), P(0.03f, 0.115f) };
        static readonly Vector2[] Thigh = { P(0, 0), P(0.062f, 0.02f), P(0.06f, 0.5f), P(0.052f, 1), P(0, 1) };

        static void Mitten(MeshBuilder m, int side, Paint wool, Paint cuff)
        {
            m.Lathe(V(0, 0, 0.095f), new[] { P(0.03f, 0), P(0.058f, 0.002f), P(0.064f, 0.014f), P(0.06f, 0.03f), P(0.04f, 0.034f) }, cuff, 16, R(90, 0, 0));
            m.Ball(V(0, 0, 0.175f), V(0.052f, 0.043f, 0.064f), wool, 3);
            m.Ball(V(side == 0 ? 0.02f : -0.02f, 0.045f, 0.155f), V(0.021f, 0.034f, 0.024f), wool, 2, 0, 1, R(25, 0, side == 0 ? -25 : 25));
        }

        /// <summary>A hand without a mitten: four fat fingers and a thumb.</summary>
        static void Hand(MeshBuilder m, int side, Paint skin)
        {
            m.Ball(V(0, 0, 0.15f), V(0.042f, 0.034f, 0.045f), skin, 3);
            for (int i = 0; i < 4; i++) m.Tube(new[] { V((i - 1.5f) * 0.021f, 0.004f, 0.17f), V((i - 1.5f) * 0.024f, -0.002f, 0.2f), V((i - 1.5f) * 0.022f, -0.018f, 0.222f) }, 0.0135f, 0.012f, skin, 8, 2);
            float x = side == 0 ? 1 : -1;
            m.Tube(new[] { V(x * 0.02f, 0.018f, 0.135f), V(x * 0.03f, 0.045f, 0.155f), V(x * 0.026f, 0.06f, 0.175f) }, 0.014f, 0.012f, skin, 8, 2);
        }

        static void Flower(MeshBuilder m, Vector3 at, Quaternion turn, float size, int petals, int heart)
        {
            Paint p = Paint.Plain(petals, 0.35f);
            for (int i = 0; i < 5; i++) { float a = i * Mathf.PI * 0.4f; m.Ball(at + turn * V(Mathf.Sin(a) * size, Mathf.Cos(a) * size, 0), V(size * 0.62f, size * 0.62f, 0.006f), p, 1, 0, 1, turn); }
            m.Ball(at + turn * V(0, 0, 0.004f), size * 0.4f, Paint.Plain(heart, 0.4f), 1);
        }

        // ---- Clothes ----

        public static Mesh Barrel(int clothes, GnomeBody.Traits look)
        {
            int c = look.Coat;
            switch (clothes)
            {
                case Pyjamas: return Once(40, c, "Gnome pyjamas", m =>
                {
                    Paint pale = Cloth(Flannel[c]), dark = Cloth(Stripe[c]), white = Paint.Plain(White, 0.6f);
                    Wrap(m, Torso, 40, (k, i) => (k + 41) % 4 < 2 ? pale : dark);
                    // The edge down the front, the buttons and a soft collar.
                    m.Tube(new[] { On(0, -0.05f, 0.002f), On(0, 0.05f, 0.003f), On(0, 0.15f, 0.003f), On(0, 0.27f, 0.002f) }, 0.007f, 0.007f, Cloth(White), 6, 4);
                    for (int i = 0; i < 4; i++) m.Ball(On(6, -0.02f + i * 0.07f, 0.005f), V(0.013f, 0.013f, 0.007f), white, 2);
                    foreach (int x in new[] { -1, 1 }) m.Box(On(x * 24, 0.283f, 0.012f), V(0.095f, 0.05f, 0.014f), dark, 0.006f, R(0, x * 24, 0) * R(-48, 0, x * 26));
                    // A breast pocket with a toothbrush, for emergencies.
                    m.Box(On(-34, 0.155f, 0.004f), V(0.07f, 0.065f, 0.014f), pale, 0.005f, R(0, -34, 0) * R(-9, 0, 0)).Box(On(-34, 0.187f, 0.006f), V(0.074f, 0.012f, 0.016f), dark, 0.004f, R(0, -34, 0));
                    m.Tube(new[] { On(-38, 0.16f, 0.012f), On(-38, 0.235f, 0.02f) }, 0.006f, 0.006f, Paint.Plain(0x2FB6C9, 0.7f), 6, 1);
                    m.Box(On(-38, 0.24f, 0.032f), V(0.014f, 0.034f, 0.022f), white, 0.004f, R(0, -38, 0));
                });
                case Suit: return Once(41, c, "Gnome suit", m =>
                {
                    Paint cloth = Cloth(Cloths[c]), shirt = Cloth(White), lapel = Paint.Plain(Cloths[c], 0.35f), belt = Paint.Plain(0x2A1C14, 0.6f);
                    m.Lathe(Vector3.zero, Torso, shirt, 30);
                    // Trousers that gave up below the belly.
                    m.Lathe(Vector3.zero, new[] { P(0.12f, -0.085f), P(0.18f, -0.088f), P(0.2f, -0.07f), P(0.203f, -0.028f), P(0.19f, -0.022f) }, cloth, 28);
                    m.Lathe(Vector3.zero, new[] { P(0.19f, -0.045f), P(0.209f, -0.044f), P(0.209f, -0.02f), P(0.19f, -0.018f) }, belt, 28).Box(V(0, -0.032f, 0.208f), V(0.05f, 0.036f, 0.012f), Paint.Steel(Brass), 0.005f);
                    // The jacket ends where the belly begins, and hangs on one button.
                    Wrap(m, Fine(new[] { P(0.2f, 0.028f), P(0.21f, 0.03f), P(0.21f, 0.05f), P(0.209f, 0.12f), P(0.197f, 0.19f), P(0.173f, 0.255f), P(0.138f, 0.308f), P(0.1f, 0.335f) }, 16), 48, (k, i) => Mathf.Min(k, 48 - k) * 7.5f < Open(0.028f + i * 0.0195f) ? (Paint?)null : cloth);
                    foreach (int x in new[] { -1, 1 })
                    {
                        m.Tube(new[] { Edge(x, 0.03f), Edge(x, 0.07f), Edge(x, 0.115f) }, 0.007f, 0.009f, cloth, 8, 4);
                        // Lapels.
                        m.Tube(new[] { Edge(x, 0.11f), Edge(x, 0.16f), Edge(x, 0.22f), Edge(x, 0.29f) }, 0.008f, 0.022f, lapel, 8, 4);
                        m.Box(On(x * 48, 0.235f, 0.02f), V(0.05f, 0.028f, 0.012f), lapel, 0.004f, R(0, x * 48, 0) * R(-25, 0, x * 38));
                        m.Box(On(x * 52, 0.065f, 0.014f), V(0.07f, 0.018f, 0.012f), lapel, 0.004f, R(0, x * 52, 0));
                        m.Box(On(x * 13, 0.3f, 0.018f), V(0.05f, 0.036f, 0.01f), shirt, 0.004f, R(0, x * 13, 0) * R(-45, 0, x * 30));
                    }
                    m.Ball(On(0, 0.115f, 0.018f), V(0.014f, 0.014f, 0.008f), Paint.Plain(0x1C1512, 0.7f), 2);
                    // A gap between two shirt buttons.
                    m.Ball(On(0, 0.035f, 0.0005f), V(0.018f, 0.024f, 0.006f), Skin(look.Skin), 2);

                    float Open(float y) { return 3 + Mathf.Max(0, 0.115f - y) * 330 + Mathf.Max(0, y - 0.115f) * 170; }
                    Vector3 Edge(int x, float y) { return On(x * (Open(y) + 1), y, 0.013f); }
                }, look.Skin);
                case Hawaii: return Once(42, c, "Gnome shirt", m =>
                {
                    Paint shirt = Paint.Plain(Shirts[c], 0.25f), skin = Skin(look.Skin), shorts = Cloth(Petals[(c + 1) % 5]);
                    m.Lathe(Vector3.zero, Torso, skin, 28);
                    m.Lathe(Vector3.zero, new[] { P(0.12f, -0.085f), P(0.18f, -0.088f), P(0.197f, -0.07f), P(0.2f, -0.02f), P(0.19f, -0.015f) }, shorts, 28);
                    // Open at the neck, as laid down in the holiday policy.
                    Wrap(m, Fine(new[] { P(0.195f, -0.05f), P(0.212f, -0.052f), P(0.211f, 0.05f), P(0.208f, 0.12f), P(0.196f, 0.19f), P(0.172f, 0.255f), P(0.137f, 0.308f), P(0.09f, 0.337f) }, 18), 44, (k, i) => Mathf.Min(k, 44 - k) * 8.2f < Mathf.Max(0, -0.06f + i * 0.0215f - 0.12f) * 150 ? (Paint?)null : shirt);
                    m.Tube(new[] { On(0, -0.045f, 0.014f), On(0, 0.05f, 0.014f), On(0, 0.13f, 0.012f) }, 0.004f, 0.004f, Paint.Plain(White), 6, 4);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = 28 + i * 137.5f, y = -0.02f + Mathf.Repeat(i * 0.381f, 1) * 0.25f;
                        // Not under the collar.
                        if (Mathf.Abs(Mathf.DeltaAngle(a, 0)) < 24 && y > 0.1f) continue;
                        Flower(m, On(a, y, 0.013f), R(0, a, 0) * R(y > 0.18f ? -35 : 0, 0, i * 40), 0.023f + i % 3 * 0.004f, i % 3 == 0 ? White : Petals[c], i % 2 == 0 ? 0xE8452F : 0xFFE27A);
                        if (i % 2 == 0) foreach (int x in new[] { -1, 1 }) m.Ball(On(a + x * 13, y - 0.024f, 0.012f), V(0.022f, 0.008f, 0.004f), Paint.Plain(0x1F7A3E), 1, 0, 1, R(0, a + x * 13, 0) * R(0, 0, x * -30));
                    }
                    // Chest hair, the only warm thing about this outfit.
                    for (int i = 0; i < 5; i++) m.Tube(new[] { On(-6 + i * 3, 0.2f + i % 2 * 0.012f, -0.002f), On(-7 + i * 3.4f, 0.212f + i % 2 * 0.012f, 0.012f) }, 0.0025f, 0.001f, Hair(2), 5, 1);
                    // A flower chain.
                    for (int i = 0; i < 16; i++)
                    {
                        float a = i * 22.5f;
                        Vector3 at = R(0, a, 0) * V(0, 0.292f - 0.05f * Mathf.Max(0, Mathf.Cos(a * Mathf.Deg2Rad)), 0.158f + 0.022f * Mathf.Max(0, Mathf.Cos(a * Mathf.Deg2Rad)));
                        m.Ball(at, V(0.031f, 0.031f, 0.024f), Paint.Plain(i % 3 == 0 ? 0xFF5FA8 : i % 3 == 1 ? 0xFFF3E0 : 0xFFC21E, 0.3f), 2, 0, 1, R(0, a, 0));
                    }
                }, look.Skin);
                case Jumper: return Once(43, c, "Gnome jumper", m =>
                {
                    Paint yarn = Paint.Wool(Yarn[c]).Scaled(4), knit = Paint.Wool(Knit[c]).Scaled(4), third = Paint.Wool(Yarn[(c + 2) % 5]).Scaled(4), hem = Paint.Wool(Yarn[(c + 2) % 5]).Scaled(4);
                    string[] motif = Motifs[c];
                    const int sides = 44;
                    Wrap(m, Fine(Side, 26, 0.012f), sides, (k, i) =>
                    {
                        if (i < 2) return hem;
                        // Zigzags at the bottom and around the shoulders, and something nobody asked for on the belly.
                        if (i == 3 || i == 5) return k % 4 < 2 ? knit : yarn;
                        if (i == 4) return k % 4 < 2 ? yarn : knit;
                        if (i >= 19 && i <= 22) return (k + i) % 4 == 0 || (k - i + 100) % 4 == 0 ? knit : i == 19 ? third : yarn;
                        int row = 17 - i, column = (k + sides / 2) % sides - sides / 2 + motif[0].Length / 2;
                        char dot = row >= 0 && row < motif.Length && column >= 0 && column < motif[0].Length ? motif[row][column] : '.';
                        return dot == '#' ? knit : dot == 'o' ? third : (k * 7 + i * 5) % 23 == 0 && Mathf.Abs(column - 5) > 7 ? knit : yarn;
                    });
                    m.Lathe(Vector3.zero, new[] { P(0, -0.03f), P(0.15f, -0.078f), P(0.18f, -0.088f), P(0.2f, -0.08f), P(0.208f, -0.066f), P(0.206f, -0.052f), P(0.19f, -0.05f) }, hem, 28);
                    // A roll neck in rolls.
                    for (int i = 0; i < 3; i++) m.Lathe(V(0, 0.292f + i * 0.02f, 0), new[] { P(0.06f, -0.016f), P(0.137f - i * 0.013f, -0.016f), P(0.149f - i * 0.013f, 0), P(0.137f - i * 0.013f, 0.016f), P(0.06f, 0.018f) }, i == 1 ? knit : hem, 24);
                    // Baubles, sewn on.
                    for (int i = 0; i < 3; i++) m.Ball(On(-30 + i * 30, 0.045f + (i == 1 ? 0.0f : 0.03f), 0.022f), 0.0135f, Paint.Light(Bulbs[(c + i) % 5], 1.4f), 2);
                });
                case Tuxedo: return Once(44, c, "Gnome tuxedo", m =>
                {
                    Paint coat = Paint.Plain(Black, 0.3f), satin = Paint.Plain(0x24262F, 0.85f), shirt = Paint.Plain(White, 0.45f), silk = Paint.Plain(Silks[c], 0.8f);
                    m.Lathe(Vector3.zero, Torso, shirt, 30);
                    Wrap(m, Fine(new[] { P(0.12f, -0.088f), P(0.186f, -0.09f), P(0.203f, -0.07f), P(0.205f, 0), P(0.211f, 0.05f), P(0.209f, 0.12f), P(0.197f, 0.19f), P(0.173f, 0.255f), P(0.138f, 0.308f), P(0.1f, 0.335f) }, 22), 48, (k, i) => Mathf.Min(k, 48 - k) * 7.5f < Open(-0.1f + i * 0.022f) ? (Paint?)null : coat);
                    // Pleats, studs, a sash and two shiny lapels.
                    foreach (int x in new[] { -2, -1, 1, 2 }) m.Tube(new[] { On(x * 5, 0.06f, 0.001f), On(x * 5, 0.15f, 0.001f), On(x * 5, 0.25f, 0) }, 0.004f, 0.004f, shirt, 6, 3);
                    for (int i = 0; i < 3; i++) m.Ball(On(0, 0.085f + i * 0.055f, 0.004f), 0.0085f, Paint.Steel(Brass), 2);
                    for (int i = 0; i < 4; i++) m.Lathe(V(0, -0.022f + i * 0.018f, 0), new[] { P(0.18f, -0.01f), P(0.2055f, -0.009f), P(0.208f, 0), P(0.2055f, 0.009f), P(0.18f, 0.01f) }, silk, 28);
                    foreach (int x in new[] { -1, 1 })
                    {
                        m.Tube(new[] { Edge(x, 0.045f), Edge(x, 0.12f), Edge(x, 0.2f), Edge(x, 0.285f) }, 0.011f, 0.027f, satin, 10, 4);
                        // Tails, for when the evening gets out of hand.
                        m.Slab(V(x * 0.055f, -0.02f, -0.212f), new[] { P(-0.05f, 0.03f), P(0.05f, 0.03f), P(0.042f, -0.1f), P(0, -0.165f), P(-0.042f, -0.1f) }, 0.014f, coat, 0.005f, R(-12, 0, x * 4));
                        m.Ball(V(x * 0.03f, 0.02f, -0.215f), 0.009f, Paint.Steel(Brass), 2);
                        // Bow tie.
                        m.Ball(V(x * 0.042f, 0.268f, 0.178f), V(0.036f, 0.026f, 0.016f), silk, 2, 0, 1, R(-20, x * 12, x * 8));
                    }
                    m.Ball(V(0, 0.268f, 0.188f), V(0.013f, 0.015f, 0.012f), silk, 2);
                    // Something in the buttonhole.
                    m.Ball(On(-40, 0.2f, 0.026f), V(0.022f, 0.022f, 0.017f), Paint.Plain(Silks[c], 0.3f), 2, 0.25f, 7);

                    float Open(float y) { return y < -0.01f ? 0 : 10 + Mathf.Max(0, y - 0.03f) * 95; }
                    Vector3 Edge(int x, float y) { return On(x * (Open(y) + 2), y, 0.014f); }
                });
                default: return GnomeParts.Barrel(look.Coat, look.Vest);
            }
        }

        /// <summary>Knitted by somebody's aunt: # in the second colour, o in the third.</summary>
        static readonly string[][] Motifs =
        {
            new[] { ".#...#...#.", ".##..#..##.", "..#######..", "....###....", "...#o#o#...", "...#####...", "....#o#....", "....###....", ".....#....." },
            new[] { ".....o.....", "....###....", "...##o##...", "....###....", "...#####...", "..#o###o#..", "...#####...", ".####o####.", ".....#....." },
            new[] { ".....#.....", ".#..#.#..#.", "..#..#..#..", "...#.#.#...", "#####o#####", "...#.#.#...", "..#..#..#..", ".#..#.#..#.", ".....#....." },
            new[] { "...#####...", "..#.....#..", ".#.o...o.#.", ".#...o...#.", ".#.#...#.#.", ".#..###..#.", "..#.....#..", "...#####...", "..........." },
            new[] { "...##.##...", "..#..#..#..", "...##.##...", ".####o####.", ".#...o...#.", ".ooooooooo.", ".#...o...#.", ".#...o...#.", ".####o####." },
        };

        public static Mesh UpperArm(int clothes, GnomeBody.Traits look)
        {
            int c = look.Coat;
            Quaternion along = R(90, 0, 0);
            switch (clothes)
            {
                case Pyjamas: return Once(45, c, "Pyjama sleeve", m => { m.At(Vector3.zero, along); Wrap(m, Upper, 16, (k, i) => k % 4 < 2 ? Cloth(Flannel[c]) : Cloth(Stripe[c])); });
                case Suit: return Once(46, c, "Suit sleeve", m => m.Lathe(Vector3.zero, Upper, Cloth(Cloths[c]), 14, along));
                case Hawaii: return Once(47, c, "Short sleeve", m =>
                {
                    m.Lathe(Vector3.zero, new[] { P(0, -0.05f), P(0.04f, -0.02f), P(0.045f, 0.1f), P(0.042f, 0.165f), P(0.03f, 0.2f), P(0, 0.207f) }, Skin(look.Skin), 14, along);
                    m.Lathe(Vector3.zero, new[] { P(0, -0.064f), P(0.038f, -0.052f), P(0.06f, -0.024f), P(0.067f, 0.01f), P(0.074f, 0.115f), P(0.07f, 0.12f), P(0.06f, 0.1f) }, Paint.Plain(Shirts[c], 0.25f), 16, along);
                    for (int i = 0; i < 4; i++) Flower(m, R(0, 0, i * 90 + 20) * V(0, 0.071f, 0.035f + i % 2 * 0.045f), R(0, 0, i * 90 + 20) * R(-90, 0, 0), 0.018f, i % 2 == 0 ? White : Petals[c], 0xE8452F);
                }, look.Skin);
                case Jumper: return Once(48, c, "Knitted sleeve", m =>
                {
                    Paint yarn = Paint.Wool(Yarn[c]).Scaled(4), knit = Paint.Wool(Knit[c]).Scaled(4);
                    m.At(Vector3.zero, along);
                    Wrap(m, Fine(Upper, 12, 0.004f), 16, (k, i) => i == 5 || i == 7 ? (k % 4 < 2 ? knit : yarn) : i == 6 ? (k % 4 < 2 ? yarn : knit) : yarn);
                });
                case Tuxedo: return Once(49, 0, "Tuxedo sleeve", m => m.Lathe(Vector3.zero, Upper, Paint.Plain(Black, 0.3f), 14, along));
                default: return GnomeParts.UpperArm(look.Coat);
            }
        }

        public static Mesh ForeArm(int clothes, GnomeBody.Traits look, int side)
        {
            int c = look.Coat;
            Quaternion along = R(90, 0, 0);
            switch (clothes)
            {
                case Pyjamas: return Once(50, c * 2 + side, "Pyjama forearm", m =>
                {
                    m.At(Vector3.zero, along);
                    Wrap(m, Fore, 16, (k, i) => k % 4 < 2 ? Cloth(Flannel[c]) : Cloth(Stripe[c]));
                    m.At();
                    Mitten(m, side, Paint.Wool(Stripe[c]).Scaled(3), Cloth(White));
                });
                case Suit: return Once(51, c * 2 + side, "Suit forearm", m =>
                {
                    // Sleeves for somebody with shorter arms.
                    m.Lathe(Vector3.zero, new[] { P(0, -0.05f), P(0.034f, -0.036f), P(0.05f, 0), P(0.054f, 0.028f), P(0.045f, 0.03f) }, Cloth(Cloths[c]), 14, along);
                    m.Lathe(Vector3.zero, new[] { P(0.03f, 0.02f), P(0.046f, 0.025f), P(0.05f, 0.058f), P(0.036f, 0.06f) }, Cloth(White), 14, along).Ball(V(0, 0.049f, 0.045f), 0.007f, Paint.Steel(Brass), 1);
                    m.Lathe(Vector3.zero, new[] { P(0, 0.02f), P(0.034f, 0.03f), P(0.034f, 0.13f), P(0, 0.14f) }, Skin(look.Skin), 12, along);
                    Hand(m, side, Skin(look.Skin));
                }, look.Skin);
                case Hawaii: return Once(52, side, "Bare forearm", m =>
                {
                    m.Lathe(Vector3.zero, new[] { P(0, -0.045f), P(0.03f, -0.03f), P(0.042f, 0.01f), P(0.041f, 0.06f), P(0.031f, 0.125f), P(0, 0.14f) }, Skin(look.Skin), 14, along);
                    // A watch, so as not to miss the end of the holiday.
                    if (side == 0) m.Lathe(V(0, 0, 0.098f), new[] { P(0.03f, 0), P(0.041f, 0.001f), P(0.041f, 0.018f), P(0.03f, 0.019f) }, Paint.Plain(0x2A2420, 0.6f), 14, along).Ball(V(0, 0.041f, 0.107f), V(0.018f, 0.008f, 0.018f), Paint.Steel(Brass), 2);
                    Hand(m, side, Skin(look.Skin));
                }, look.Skin);
                case Jumper: return Once(53, c * 2 + side, "Knitted forearm", m =>
                {
                    Paint yarn = Paint.Wool(Yarn[c]).Scaled(4), knit = Paint.Wool(Knit[c]).Scaled(4), third = Paint.Wool(Yarn[(c + 2) % 5]).Scaled(4);
                    m.At(Vector3.zero, along);
                    Wrap(m, Fine(Fore, 9, 0.004f), 16, (k, i) => i == 5 ? knit : i == 6 ? third : yarn);
                    m.At();
                    Mitten(m, side, knit, third);
                });
                case Tuxedo: return Once(54, side, "Tuxedo forearm", m =>
                {
                    m.Lathe(Vector3.zero, Fore, Paint.Plain(Black, 0.3f), 14, along);
                    Mitten(m, side, Paint.Plain(0xFBFAF4, 0.4f), Paint.Plain(0xFBFAF4, 0.55f));
                    m.Ball(V(0, 0.062f, 0.108f), 0.008f, Paint.Steel(Brass), 1);
                });
                default: return GnomeParts.ForeArm(look.Coat, side);
            }
        }

        /// <summary>One metre long; it is stretched between hip and boot.</summary>
        public static Mesh Leg(int clothes, GnomeBody.Traits look)
        {
            int c = look.Coat;
            switch (clothes)
            {
                case Pyjamas: return Once(55, c, "Pyjama leg", m => Wrap(m, Thigh, 16, (k, i) => k % 4 < 2 ? Cloth(Flannel[c]) : Cloth(Stripe[c])));
                case Suit: return Once(56, c, "Short trousers", m =>
                {
                    m.Lathe(Vector3.zero, new[] { P(0, 0), P(0.064f, 0.02f), P(0.062f, 0.6f), P(0.05f, 0.6f) }, Cloth(Cloths[c]), 14);
                    m.Lathe(Vector3.zero, new[] { P(0.04f, 0.5f), P(0.042f, 1), P(0, 1) }, Paint.Wool(Ties[c]).Scaled(3), 14);
                });
                case Hawaii: return Once(57, c, "Shorts", m =>
                {
                    m.Lathe(Vector3.zero, new[] { P(0, 0), P(0.07f, 0.02f), P(0.078f, 0.45f), P(0.07f, 0.46f), P(0.04f, 0.4f) }, Cloth(Petals[(c + 1) % 5]), 14);
                    m.Lathe(Vector3.zero, new[] { P(0.03f, 0.3f), P(0.042f, 0.5f), P(0.043f, 0.75f), P(0.03f, 0.8f) }, Skin(look.Skin), 14);
                    m.Lathe(Vector3.zero, new[] { P(0.044f, 0.7f), P(0.049f, 0.71f), P(0.047f, 1), P(0, 1) }, Paint.Wool(White).Scaled(3), 14);
                }, look.Skin);
                case Tuxedo: return Once(58, 0, "Tuxedo leg", m => m.Lathe(Vector3.zero, Thigh, Paint.Plain(Black, 0.3f), 14));
                default: return GnomeParts.Leg();
            }
        }

        /// <summary>Stands with the ball of the foot at the origin.</summary>
        public static Mesh Boot(int clothes, GnomeBody.Traits look)
        {
            int c = look.Coat;
            switch (clothes)
            {
                case Pyjamas: return Once(59, c, "Bunny slipper", m =>
                {
                    int fur = c == 0 ? 0xF6F1EA : c == 1 ? 0xF7B8CC : c == 2 ? 0xC9CCD4 : c == 3 ? 0xE2C19A : 0xD9C6F2;
                    Paint soft = Paint.Wool(fur).Scaled(4), pink = Paint.Plain(0xF28CA8, 0.3f), eye = Paint.Plain(Black, 0.9f);
                    m.Ball(V(0, 0.052f, 0.01f), V(0.082f, 0.058f, 0.1f), soft, 3, 0.05f, 6).Ball(V(0, 0.055f, -0.075f), V(0.072f, 0.056f, 0.08f), soft, 3, 0.05f, 6);
                    m.Lathe(V(0, 0.075f, -0.078f), new[] { P(0.04f, 0), P(0.068f, 0.004f), P(0.076f, 0.03f), P(0.064f, 0.052f), P(0.04f, 0.05f), P(0, 0.048f) }, soft, 18);
                    foreach (int x in new[] { -1, 1 })
                    {
                        m.Tube(new[] { V(x * 0.03f, 0.095f, 0.02f), V(x * 0.05f, 0.155f, -0.005f), V(x * 0.075f, 0.185f, -0.045f) }, 0.022f, 0.014f, soft, 10, 4);
                        m.Tube(new[] { V(x * 0.032f, 0.105f, 0.033f), V(x * 0.052f, 0.155f, 0.011f), V(x * 0.073f, 0.18f, -0.028f) }, 0.012f, 0.007f, pink, 8, 4);
                        m.Ball(V(x * 0.032f, 0.083f, 0.085f), 0.0105f, eye, 2);
                    }
                    m.Ball(V(0, 0.062f, 0.108f), V(0.013f, 0.01f, 0.01f), pink, 2).Ball(V(0, 0.06f, -0.158f), 0.03f, Paint.Wool(White).Scaled(4), 2, 0.12f, 6);
                });
                case Suit: case Tuxedo: return Once(60, clothes == Suit ? 0 : 1, "Good shoe", m =>
                {
                    Paint leather = Paint.Plain(clothes == Suit ? 0x4A2A18 : 0x0E0F14, 0.92f), sole = Paint.Plain(0x120F0D, 0.4f);
                    m.Ball(V(0, 0.017f, 0.012f), V(0.07f, 0.018f, 0.1f), sole, 3).Box(V(0, 0.02f, -0.075f), V(0.1f, 0.04f, 0.09f), sole, 0.018f);
                    m.Ball(V(0, 0.05f, 0.02f), V(0.062f, 0.044f, 0.094f), leather, 3).Ball(V(0, 0.062f, -0.065f), V(0.058f, 0.056f, 0.075f), leather, 3);
                    m.Lathe(V(0, 0.07f, -0.075f), new[] { P(0.03f, 0), P(0.056f, 0.01f), P(0.056f, 0.05f), P(0.044f, 0.055f), P(0.03f, 0.04f) }, leather, 18);
                    foreach (int x in new[] { -1, 1 }) m.Tube(new[] { V(0, 0.103f, -0.005f), V(x * 0.03f, 0.112f, 0.01f), V(x * 0.036f, 0.1f, 0.026f), V(0, 0.1f, 0) }, 0.005f, 0.004f, sole, 6, 3);
                });
                case Hawaii: return Once(61, c, "Sandal with sock", m =>
                {
                    Paint sock = Paint.Wool(White).Scaled(3), strap = Paint.Plain(0x7A4A26, 0.5f);
                    m.Ball(V(0, 0.014f, 0), V(0.072f, 0.016f, 0.092f), strap, 3).Box(V(0, 0.016f, -0.075f), V(0.115f, 0.03f, 0.1f), strap, 0.013f);
                    m.Ball(V(0, 0.056f, 0.01f), V(0.056f, 0.042f, 0.076f), sock, 3).Ball(V(0, 0.064f, -0.06f), V(0.052f, 0.052f, 0.066f), sock, 3);
                    m.Lathe(V(0, 0.07f, -0.075f), new[] { P(0.03f, 0), P(0.05f, 0.01f), P(0.05f, 0.1f), P(0.03f, 0.11f) }, sock, 16);
                    foreach (float z in new[] { 0.035f, -0.02f }) m.Tube(new[] { V(-0.064f, 0.022f, z), V(-0.05f, 0.075f, z), V(0, 0.1f, z), V(0.05f, 0.075f, z), V(0.064f, 0.022f, z) }, 0.012f, 0.012f, strap, 8, 4);
                });
                default: return GnomeParts.Boot(look.Boots);
            }
        }

        /// <summary>The thing on the chest: badge, tie, camera or a loose thread. It hangs along +Y.</summary>
        public static Mesh Badge(int clothes, GnomeBody.Traits look, out Hang hang)
        {
            int c = look.Coat;
            hang = new Hang { At = V(0.075f, 0.17f, 0.182f), Rest = V(0, -1, 0.12f).normalized, Length = 0.1f, Hertz = 2.8f, Damping = 0.14f, Sag = 0.8f };
            if (clothes == Suit)
            {
                hang.At = V(0, 0.272f, 0.162f);
                hang.Length = 0.2f;
                hang.Hertz = 2.1f;
                // The only thing in his size, times two.
                return Once(62, c, "Long tie", m =>
                {
                    Paint silk = Paint.Plain(Ties[c], 0.6f), dark = Paint.Plain(Cloths[c], 0.5f);
                    m.Ball(V(0, 0.004f, 0.004f), V(0.022f, 0.018f, 0.014f), silk, 2);
                    m.Slab(V(0, 0, 0.002f), new[] { P(-0.014f, 0.01f), P(-0.038f, 0.27f), P(0, 0.315f), P(0.038f, 0.27f), P(0.014f, 0.01f) }, 0.013f, silk, 0.004f);
                    for (int i = 0; i < 4; i++) m.Box(V(0, 0.07f + i * 0.055f, 0.0065f), V(0.045f + i * 0.007f, 0.012f, 0.004f), dark, 0, R(0, 0, 28));
                });
            }
            if (clothes == Hawaii)
            {
                hang.At = V(0.0f, 0.225f, 0.172f);
                hang.Hertz = 2.2f;
                return Once(63, 0, "Camera", m =>
                {
                    Paint body = Paint.Plain(0x22242B, 0.6f), steel = Paint.Steel();
                    foreach (int x in new[] { -1, 1 }) m.Tube(new[] { V(x * 0.05f, 0.05f, 0), V(x * 0.05f, 0, -0.004f), V(x * 0.075f, -0.07f, -0.03f) }, 0.005f, 0.005f, body, 6, 3);
                    m.Box(V(0, 0.085f, 0.006f), V(0.12f, 0.075f, 0.036f), body, 0.01f).Box(V(0, 0.056f, 0.006f), V(0.122f, 0.02f, 0.038f), steel, 0.006f);
                    // Upside down for everyone but the gnome.
                    m.Cylinder(V(0, 0.09f, 0.02f), 0.03f, 0.026f, 0.034f, steel, 18, R(90, 0, 0)).Ball(V(0, 0.09f, 0.05f), V(0.021f, 0.021f, 0.009f), Paint.Ice(0x3A5A8A), 2);
                    m.Ball(V(0.042f, 0.054f, 0.026f), 0.009f, Paint.Light(0xFF4030, 2), 1);
                });
            }
            if (clothes == Jumper)
            {
                hang.At = V(-0.09f, 0.02f, 0.188f);
                hang.Hertz = 1.8f;
                return Once(64, c, "Loose thread", m => m.Tube(new[] { Vector3.zero, V(0.012f, 0.04f, 0.004f), V(-0.006f, 0.085f, 0), V(0, 0.12f, 0) }, 0.005f, 0.005f, Paint.Wool(Yarn[c]).Scaled(4), 6, 4).Ball(V(0, 0.14f, 0), 0.028f, Paint.Wool(Knit[c]).Scaled(4), 2, 0.14f, 7));
            }
            if (clothes == Tuxedo) return null;
            if (look.Extra == 4) hang.At = V(0, 0.27f, 0.14f);
            return GnomeParts.Badge(look.Extra == 4);
        }

        // ---- Hats ----

        static readonly int[] Shells = { 0xF2C416, 0xF0742A, 0xF1EFE8, 0x2F6FD0, 0xD0302C, 0x3FA052 };
        static readonly int[] Felts = { 0x1B1C24, 0x1B1C24, 0x5B2333, 0x2B3A5E, 0x55585F, 0x24503C }, Bands = { 0xC8262F, 0xE3B04A, 0xE8D9B0, 0xF08A2A, 0x3FA6D8, 0xE86AA0 };
        static readonly int[] Papers = { 0xF7C62F, 0xE8487E, 0x2FA98C, 0x8E55C7, 0xF0762E, 0x3F8FDB };

        public static Mesh HatBase(int hats, GnomeBody.Traits look)
        {
            int c = look.Hat;
            switch (hats)
            {
                case Hard: return Once(70, c, "Hard hat", m =>
                {
                    DrawShell(m, Shells[c]);
                    Paint cup = Paint.Plain(Shells[(c + 1) % 6], 0.6f), black = Paint.Plain(0x23252C, 0.6f);
                    foreach (int x in new[] { -1, 1 })
                    {
                        // Ear defenders, against the carols.
                        m.Ball(V(x * 0.166f, -0.085f, 0.015f), V(0.032f, 0.054f, 0.046f), cup, 3).Cylinder(V(x * 0.128f, -0.085f, 0.015f), 0.044f, 0.048f, 0.026f, black, 18, R(0, 0, x * -90));
                        m.Tube(new[] { V(x * 0.186f, -0.08f, 0.015f), V(x * 0.192f, 0, 0.012f), V(x * 0.158f, 0.045f, 0.008f) }, 0.009f, 0.009f, black, 8, 3);
                    }
                    m.Box(V(0.075f, 0.07f, 0.128f), V(0.05f, 0.03f, 0.006f), Paint.Plain(White), 0.002f, R(-40, 32, 0));
                });
                case Bobble: return Once(71, c, "Bobble hat", m =>
                {
                    Paint wool = Paint.Wool(Hats[c]).Scaled(4), pale = Paint.Wool(c == 5 ? 0xB3202A : 0xF3EFE6).Scaled(4), third = Paint.Wool(Hats[(c + 2) % 6]).Scaled(4);
                    // The fold is ribbed.
                    Wrap(m, new[] { P(0.13f, -0.028f), P(0.158f, -0.036f), P(0.172f, -0.018f), P(0.174f, 0.014f), P(0.164f, 0.034f), P(0.142f, 0.036f) }, 48, (k, i) => k % 2 == 0 ? pale : third);
                    Wrap(m, Fine(new[] { P(0.154f, 0.03f), P(0.151f, 0.07f), P(0.136f, 0.115f), P(0.106f, 0.152f), P(0.062f, 0.175f), P(0, 0.182f) }, 15), 36, (k, i) =>
                        i == 2 || i == 8 ? third : i == 3 || i == 7 ? (k % 6 == 0 ? pale : wool) : i == 4 || i == 6 ? (k % 6 < 2 || k % 6 == 5 ? pale : wool) : i == 5 ? (k % 6 == 3 ? wool : pale) : wool);
                    // Flaps over the ears, with strings nobody ties.
                    foreach (int x in new[] { -1, 1 })
                    {
                        m.Ball(V(x * 0.146f, -0.062f, -0.005f), V(0.022f, 0.062f, 0.055f), wool, 3, 0, 1, R(0, 0, x * 6));
                        m.Tube(new[] { V(x * 0.15f, -0.115f, 0), V(x * 0.165f, -0.17f, 0.02f), V(x * 0.158f, -0.225f, 0.03f) }, 0.007f, 0.007f, third, 6, 4);
                        m.Ball(V(x * 0.158f, -0.24f, 0.03f), 0.023f, pale, 2, 0.14f, 7);
                    }
                });
                case Cone: return Once(72, c, "Traffic cone", m =>
                {
                    int orange = c == 3 ? 0xF4D01E : c == 4 ? 0xFF4A1E : 0xFF6A14;
                    Paint rubber = Paint.Plain(0x24242A, 0.35f), plastic = Paint.Plain(orange, 0.55f), band = Paint.Light(0xF3F6FA, 0.18f);
                    plastic.Glow = 0.05f;
                    m.Box(V(0, 0.012f, 0), V(0.39f, 0.036f, 0.39f), rubber, 0.014f, R(0, 45, 0));
                    foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) m.Box(V(x * 0.125f, 0.034f, z * 0.125f), V(0.05f, 0.012f, 0.05f), rubber, 0.005f, R(0, 45, 0));
                    m.Lathe(Vector3.zero, new[] { P(0.12f, 0.02f), P(0.152f, 0.028f), P(0.148f, 0.05f), P(0.128f, 0.12f), P(0.063f, 0.355f), P(0.045f, 0.378f), P(0.034f, 0.378f), P(0.03f, 0.34f), P(0, 0.335f) }, plastic, 30);
                    Ring(0.13f, 0.205f);
                    Ring(0.25f, 0.3f);
                    // A dent with a story.
                    m.Ball(V(0.05f, 0.1f, 0.112f), V(0.03f, 0.016f, 0.012f), rubber, 1, 0.2f, 5, R(-15, 20, 25));

                    void Ring(float a, float b) { m.Lathe(Vector3.zero, new[] { P(R0(a) - 0.01f, a), P(R0(a) + 0.003f, a + 0.002f), P(R0(b) + 0.003f, b - 0.002f), P(R0(b) - 0.01f, b) }, band, 30); }
                    float R0(float y) { return Mathf.Lerp(0.128f, 0.063f, (y - 0.12f) / 0.235f); }
                });
                case Topper: return Once(73, c, "Top hat brim", m =>
                {
                    Paint felt = Paint.Plain(Felts[c], 0.7f);
                    m.Lathe(Vector3.zero, new[] { P(0.12f, 0.004f), P(0.17f, -0.006f), P(0.215f, 0.004f), P(0.235f, 0.024f), P(0.23f, 0.034f), P(0.21f, 0.02f), P(0.17f, 0.01f), P(0.14f, 0.016f) }, felt, 32);
                    m.Lathe(Vector3.zero, new[] { P(0.12f, 0.005f), P(0.146f, 0.008f), P(0.148f, 0.062f), P(0.12f, 0.066f) }, Paint.Plain(Bands[c], 0.75f), 28);
                    // Holly, with berries.
                    foreach (int x in new[] { -1, 1 }) m.Ball(V(0.09f + x * 0.024f, 0.05f, 0.122f - x * 0.014f), V(0.03f, 0.014f, 0.008f), Paint.Plain(0x2F7A3E, 0.6f), 2, 0.2f, 6, R(0, 36, x * 24));
                    for (int i = 0; i < 3; i++) m.Ball(V(0.085f + i * 0.01f, 0.043f + i % 2 * 0.014f, 0.131f - i * 0.005f), 0.0095f, Paint.Plain(0xE02A2A, 0.85f), 2);
                });
                case Crown: return Once(74, c, "Paper crown", m =>
                {
                    Paint paper = Paint.Plain(Papers[c], 0.25f), inside = Paint.Plain(Papers[c], 0.1f), dot = Paint.Plain(Papers[(c + 2) % 6], 0.3f);
                    paper.Glow = 0.04f;
                    const int points = 9;
                    for (int i = 0; i < points; i++)
                    {
                        // Folded between the points; one of them did not survive the party.
                        float top = i == c % points ? 0.075f : 0.135f;
                        Vector3 a = At(i, 0.153f, -0.018f), b = At(i + 0.5f, 0.16f, -0.012f), d = At(i + 1, 0.153f, -0.018f), va = At(i, 0.158f, 0.05f), vb = At(i + 0.5f, 0.182f, top), vd = At(i + 1, 0.158f, 0.05f), mid = At(i + 0.5f, 0.166f, 0.045f);
                        Sheet(a, va, mid, b); Sheet(b, mid, vd, d);
                        Tri(va, vb, mid); Tri(mid, vb, vd);
                        m.Smooth();
                        m.Ball(At(i + 0.5f, 0.169f, 0.02f), V(0.016f, 0.016f, 0.004f), dot, 1, 0, 1, Quaternion.LookRotation(At(i + 0.5f, 1, 0)));
                    }

                    Vector3 At(float i, float r, float y) { float t = i * Mathf.PI * 2 / points + 0.35f; return V(Mathf.Cos(t) * r, y, Mathf.Sin(t) * r); }
                    void Sheet(Vector3 p, Vector3 q, Vector3 r, Vector3 s) { m.Quad(p, q, r, s, paper); m.Quad(s * 0.994f, r * 0.994f, q * 0.994f, p * 0.994f, inside); }
                    void Tri(Vector3 p, Vector3 q, Vector3 r) { m.Triangle(p, q, r, paper); m.Triangle(r * 0.994f, q * 0.994f, p * 0.994f, inside); }
                });
                default: return GnomeParts.HatBase(look.Hat, look.Extra == 3);
            }
        }

        /// <summary>The part of the hat that wobbles.</summary>
        public static Mesh HatTop(int hats, GnomeBody.Traits look, Vector3 fall, out Hang hang)
        {
            int c = look.Hat;
            bool shell = hats == Pointed && look.Extra == 3;
            hang = new Hang { At = shell ? V(0, 0.035f, -0.115f) : V(0, 0.125f, 0), Rest = (shell ? V(0, 0.1f, -1) : Vector3.up + fall * 0.42f).normalized, Length = 0.14f, Hertz = 2.9f, Damping = 0.2f, Sag = 0.12f };
            switch (hats)
            {
                case Pointed: return GnomeParts.HatTop(look.Hat);
                case Hard:
                    hang = new Hang { At = V(0, 0.138f, 0), Rest = Vector3.up, Length = 0.12f, Hertz = 3.6f, Damping = 0.09f, Sag = 0 };
                    return Once(75, c % 2, "Beacon on a spring", m =>
                    {
                        var coil = new Vector3[17];
                        for (int i = 0; i < 17; i++) { float a = i * 1.35f; coil[i] = V(Mathf.Cos(a) * 0.016f, i * 0.0048f, Mathf.Sin(a) * 0.016f); }
                        m.Tube(coil, 0.0035f, 0.0035f, Paint.Steel(), 6, 3);
                        m.Cylinder(V(0, 0.076f, 0), 0.028f, 0.028f, 0.014f, Paint.Plain(0x23252C, 0.6f), 16).Ball(V(0, 0.098f, 0), V(0.026f, 0.034f, 0.026f), Paint.Light(c % 2 == 0 ? 0xFF7A18 : 0x3A9BFF, 3.5f), 3);
                    });
                case Bobble:
                    hang = new Hang { At = V(0, 0.172f, 0), Rest = Vector3.up + fall * 0.12f, Length = 0.1f, Hertz = 2.7f, Damping = 0.11f, Sag = 0.1f };
                    return Once(76, c, "Bobble", m => m.Tube(new[] { Vector3.zero, V(0, 0.03f, 0) }, 0.014f, 0.014f, Paint.Wool(Hats[c]).Scaled(4), 8, 1).Ball(V(0, 0.092f, 0), 0.08f, Paint.Wool(c == 5 ? 0xB3202A : 0xF3EFE6).Scaled(5), 3, 0.17f, 9));
                case Topper:
                    hang = new Hang { At = V(0, 0.03f, 0), Rest = (Vector3.up + fall * 0.05f).normalized, Length = 0.25f, Hertz = 4.2f, Damping = 0.22f, Sag = 0.02f };
                    return Once(77, c, "Top hat", m =>
                    {
                        Paint felt = Paint.Plain(Felts[c], 0.7f);
                        m.Lathe(Vector3.zero, new[] { P(0, -0.008f), P(0.12f, -0.01f), P(0.142f, 0), P(0.138f, 0.08f), P(0.142f, 0.19f), P(0.156f, 0.285f), P(0.152f, 0.298f), P(0.135f, 0.3f), P(0, 0.293f) }, felt, 30);
                    });
                default: return null;
            }
        }

        public static Mesh HatTip(int hats, GnomeBody.Traits look) { return hats == Pointed ? GnomeParts.HatTip(look.Hat) : null; }

        // ---- Beards ----

        /// <summary>Moustache and upper beard. The bone runs along +Y, away from the chin; the mouth lies on it.</summary>
        public static Mesh Beard(int beards, GnomeBody.Traits look)
        {
            int c = look.Beard, shape = look.BeardShape;
            switch (beards)
            {
                case Braided: return Once(80, c, "Braided beard", m =>
                {
                    Paint hair = Hair(c);
                    m.Ball(V(0, 0.04f, 0.004f), V(0.108f, 0.08f, 0.06f), hair, 3, 0.06f, 5).Ball(V(0, 0.105f, 0.006f), V(0.075f, 0.07f, 0.052f), hair, 3, 0.07f, 5);
                    foreach (int x in new[] { -1, 1 })
                    {
                        m.Tube(new[] { V(x * 0.128f, -0.055f, -0.075f), V(x * 0.115f, 0.02f, -0.045f), V(x * 0.07f, 0.07f, -0.012f) }, 0.026f, 0.034f, hair, 10, 4);
                        // The moustache ends in two small plaits.
                        m.Tube(new[] { V(x * 0.008f, -0.012f, 0.05f), V(x * 0.06f, -0.002f, 0.05f), V(x * 0.112f, 0.014f, 0.034f) }, 0.027f, 0.019f, hair, 12, 4);
                        Plait(m, V(x * 0.118f, 0.02f, 0.034f), V(x * 0.128f, 0.13f, 0.03f), 0.021f, 0.014f, 5, hair);
                        Bead(m, V(x * 0.129f, 0.136f, 0.03f), 0.02f, Paint.Steel(Brass));
                    }
                });
                case Moustache: return Once(81, c * 3 + shape, "Moustache", m =>
                {
                    Paint hair = Hair(c), skin = Skin(look.Skin);
                    m.Ball(V(0, 0.045f, -0.004f), V(0.082f, 0.058f, 0.05f), skin, 3).Ball(V(0, 0.082f, 0.022f), V(0.03f, 0.018f, 0.02f), skin, 2);
                    foreach (int x in new[] { -1, 1 })
                    {
                        if (shape == 0) m.Tube(new[] { V(x * 0.006f, -0.014f, 0.052f), V(x * 0.06f, 0.012f, 0.06f), V(x * 0.125f, 0.01f, 0.05f), V(x * 0.178f, -0.03f, 0.036f), V(x * 0.178f, -0.075f, 0.036f), V(x * 0.148f, -0.082f, 0.042f), V(x * 0.145f, -0.058f, 0.045f) }, 0.036f, 0.007f, hair, 12, 5);
                        else if (shape == 1)
                        {
                            // The walrus.
                            m.Tube(new[] { V(x * 0.01f, -0.016f, 0.05f), V(x * 0.055f, 0.004f, 0.062f), V(x * 0.095f, 0.05f, 0.05f), V(x * 0.108f, 0.115f, 0.036f) }, 0.036f, 0.018f, hair, 12, 5);
                            m.Tube(new[] { V(x * 0.015f, -0.002f, 0.058f), V(x * 0.04f, 0.03f, 0.066f), V(x * 0.062f, 0.075f, 0.056f) }, 0.03f, 0.014f, hair, 10, 4);
                        }
                        else m.Tube(new[] { V(x * 0.006f, -0.012f, 0.054f), V(x * 0.07f, -0.004f, 0.058f), V(x * 0.14f, -0.02f, 0.046f), V(x * 0.2f, -0.062f, 0.03f), V(x * 0.218f, -0.115f, 0.022f) }, 0.024f, 0.003f, hair, 10, 5);
                    }
                    if (shape == 2) m.Tube(new[] { V(0, 0.07f, 0.045f), V(0, 0.115f, 0.05f) }, 0.016f, 0.003f, hair, 8, 3);
                }, look.Skin);
                case Candyfloss: return Once(82, c, "Candyfloss", m =>
                {
                    Paint fluff = Fluff(c), deep = Fluff(c + 1);
                    m.Ball(V(0, 0.055f, 0), V(0.15f, 0.115f, 0.085f), fluff, 3, 0.13f, 6);
                    foreach (int x in new[] { -1, 1 })
                    {
                        m.Ball(V(x * 0.115f, 0.0f, -0.03f), V(0.075f, 0.08f, 0.06f), fluff, 3, 0.15f, 5).Ball(V(x * 0.055f, -0.004f, 0.05f), V(0.066f, 0.034f, 0.034f), deep, 3, 0.15f, 5);
                        m.Ball(V(x * 0.085f, 0.115f, 0.014f), V(0.08f, 0.075f, 0.066f), x < 0 ? deep : fluff, 3, 0.15f, 5);
                    }
                });
                case Lights: return Once(83, c * 10 + shape, "Beard with lights", m =>
                {
                    DrawBeard(m, c, shape);
                    float wide = shape == 1 ? 0.135f : 0.115f;
                    String(m, 3, 0.022f, 0.042f, y => wide * Mathf.Sqrt(Mathf.Max(0.1f, 1 - Mathf.Pow((y - 0.06f) / 0.105f, 2))), 0.07f, 0);
                    // Two at the ends of the moustache.
                    foreach (int x in new[] { -1, 1 }) Bulb(m, V(x * 0.132f, -0.012f, 0.012f), V(x, -0.6f, 0.4f), x < 0 ? 0 : 2);
                });
                default: return GnomeParts.Beard(look.Beard, look.BeardShape);
            }
        }

        public static Mesh BeardTip(int beards, GnomeBody.Traits look)
        {
            int c = look.Beard, shape = look.BeardShape;
            switch (beards)
            {
                case Braided: return Once(84, c * 2 + shape % 2, "Long plait", m =>
                {
                    Paint hair = Hair(c), ring = Paint.Steel(shape % 2 == 0 ? Brass : 0xC9D2DC);
                    if (shape % 2 == 0)
                    {
                        // One rope down to the belt.
                        Plait(m, V(0, 0.005f, 0.004f), V(0, 0.225f, 0.004f), 0.05f, 0.03f, 7, hair);
                        Bead(m, V(0, 0.012f, 0.004f), 0.058f, ring); Bead(m, V(0, 0.238f, 0.004f), 0.034f, ring);
                        Tuft(V(0, 0.262f, 0.004f), 0.032f);
                        return;
                    }
                    foreach (int x in new[] { -1, 1 })
                    {
                        Plait(m, V(x * 0.03f, 0, 0.004f), V(x * 0.07f, 0.165f, 0.004f), 0.037f, 0.023f, 6, hair);
                        Bead(m, V(x * 0.045f, 0.06f, 0.004f), 0.04f, ring); Bead(m, V(x * 0.072f, 0.178f, 0.004f), 0.027f, ring);
                        Tuft(V(x * 0.075f, 0.2f, 0.004f), 0.026f);
                    }

                    void Tuft(Vector3 at, float size) { m.Ball(at, V(size, size * 1.35f, size * 0.85f), hair, 2, 0.16f, 7); }
                });
                case Moustache: return null;
                case Candyfloss: return Once(85, c, "Candyfloss tip", m => m.Ball(V(0, 0.03f, 0), V(0.125f, 0.095f, 0.08f), Fluff(c), 3, 0.14f, 6).Ball(V(0.035f, 0.105f, 0.006f), V(0.075f, 0.065f, 0.056f), Fluff(c + 1), 3, 0.15f, 5).Tube(new[] { V(-0.01f, 0.13f, 0), V(-0.035f, 0.175f, 0.006f), V(-0.005f, 0.2f, 0.01f), V(0.012f, 0.182f, 0.01f) }, 0.036f, 0.006f, Fluff(c), 9, 5));
                case Lights: return Once(86, c * 10 + shape, "Beard tip with lights", m =>
                {
                    DrawBeardTip(m, c, shape);
                    String(m, 3, 0.012f, 0.045f, y => shape == 2 ? 0.085f : (shape == 1 ? 0.118f : 0.092f) * Mathf.Clamp01(1.12f - y * 4.6f), 0.053f, 2);
                    Bulb(m, V(0, shape == 0 ? 0.165f : shape == 1 ? 0.105f : 0.02f, 0.02f), V(0, 1, 0.5f), 1);
                });
                default: return GnomeParts.BeardTip(look.Beard, look.BeardShape);
            }
        }

        static Paint Fluff(int c)
        {
            Paint p = Paint.Snow(Fluffs[c % Fluffs.Length]).Scaled(6);
            p.Smooth = 0.05f;
            p.Glow = 0.07f;
            return p;
        }

        /// <summary>Strands that take turns to lie on top.</summary>
        static void Plait(MeshBuilder m, Vector3 from, Vector3 to, float thick, float thin, int turns, Paint hair)
        {
            for (int i = 0; i < turns; i++)
            {
                float t = i / (turns - 1f), r = Mathf.Lerp(thick, thin, t), side = i % 2 == 0 ? 1 : -1;
                m.Ball(Vector3.Lerp(from, to, t) + V(side * r * 0.32f, 0, r * 0.16f), V(r * 0.92f, r * 0.62f, r * 0.8f), hair, 2, 0.07f, 7, R(0, 0, side * 34));
            }
        }

        static void Bead(MeshBuilder m, Vector3 at, float r, Paint metal) { m.Lathe(at, new[] { P(r * 0.6f, -0.009f), P(r, -0.008f), P(r * 1.08f, 0), P(r, 0.008f), P(r * 0.6f, 0.009f) }, metal, 14); }

        /// <summary>A cable that winds to and fro over the beard, with a bulb wherever it felt like it.</summary>
        static void String(MeshBuilder m, int rows, float first, float step, Func<float, float> width, float front, int colour)
        {
            var cable = new Vector3[rows * 5];
            for (int r = 0; r < rows; r++)
                for (int k = 0; k < 5; k++)
                {
                    float x = (k - 2) / 2f * (r % 2 == 0 ? 1 : -1), y = first + (r + k / 5f) * step;
                    cable[r * 5 + k] = V(x * width(y) * 0.88f, y, front * Mathf.Sqrt(1 - x * x * 0.62f));
                }
            m.Tube(cable, 0.0042f, 0.0042f, Paint.Plain(0x1F4A2E, 0.5f), 5, 3);
            for (int i = 0; i < cable.Length; i += 2) Bulb(m, cable[i], V(cable[i].x * 9, i % 4 == 0 ? 0.5f : -0.3f, 1), colour + i / 2);
        }

        static void Bulb(MeshBuilder m, Vector3 at, Vector3 way, int colour)
        {
            Quaternion q = Quaternion.FromToRotation(Vector3.up, way);
            m.Cylinder(at, 0.0068f, 0.0068f, 0.011f, Paint.Plain(0x1F4A2E, 0.5f), 7, q).Ball(at + q * V(0, 0.02f, 0), V(0.0115f, 0.0165f, 0.0115f), Paint.Light(Bulbs[colour % Bulbs.Length], 4), 2, 0, 1, q);
        }
    }
}
