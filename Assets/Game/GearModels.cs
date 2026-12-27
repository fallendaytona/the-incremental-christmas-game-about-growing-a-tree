using System;
using System.Collections.Generic;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>One piece of equipment with its moving parts.</summary>
    public class Gadget
    {
        /// <summary>Moves a part. Time runs faster the harder it works; work goes from 0 to 1.</summary>
        public delegate void Motion(Transform part, float time, float work);

        public readonly Transform Root;
        /// <summary>How hard it works, 0 to 1.</summary>
        public float Work;
        readonly List<KeyValuePair<Transform, Motion>> parts = new List<KeyValuePair<Transform, Motion>>();
        readonly List<Gadget> followers = new List<Gadget>();
        float time, eased;

        public Gadget(string name, Transform parent) { Root = Kit.Group(name, parent); }

        public Transform Add(Mesh mesh, Vector3 at = default, Motion motion = null, Transform on = null, Material material = null)
        {
            Transform t = Kit.Make(mesh.name, mesh, on != null ? on : Root, at, material);
            if (motion == null) return t;
            parts.Add(new KeyValuePair<Transform, Motion>(t, motion));
            motion(t, 0, 0);
            return t;
        }

        /// <summary>Another piece that is part of this one and works along with it.</summary>
        public void Follow(Gadget other) { followers.Add(other); }

        public void Tick(float dt)
        {
            foreach (Gadget g in followers) { g.Work = Work; g.Tick(dt); }
            eased = Mathf.Lerp(eased, Work, Kit.Damp(9, dt));
            time += dt * (0.3f + 1.7f * eased);
            foreach (KeyValuePair<Transform, Motion> p in parts) p.Value(p.Key, time, eased);
        }

        public static Motion Spin(Vector3 axis, float degrees) { return (t, time, work) => t.localRotation = Quaternion.AngleAxis(time * degrees, axis); }
        /// <summary>Swings around an axis.</summary>
        public static Motion Sway(Vector3 axis, float degrees, float speed) { return (t, time, work) => t.localRotation = Quaternion.AngleAxis(Mathf.Sin(time * speed) * degrees, axis); }
        /// <summary>The needle of a gauge that faces -Z. It trembles, and climbs with the work.</summary>
        public static Motion Needle(float rest = 70) { return (t, time, work) => t.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(rest, -105, work) + Mathf.Sin(time * 23) * (2 + 5 * work)); }
        /// <summary>A flame or jet that only burns while working. Its mesh points along its own Y.</summary>
        public static Motion Flame(float idle = 0)
        {
            return (t, time, work) =>
            {
                float on = Mathf.Max(idle, work);
                t.gameObject.SetActive(on > 0.03f);
                float wide = on * (0.92f + 0.08f * Mathf.Sin(time * 31));
                t.localScale = new Vector3(wide, on * (0.9f + 0.16f * Mathf.Sin(time * 43) + 0.1f * Mathf.Sin(time * 71)), wide);
            };
        }
    }

    /// <summary>
    /// What the equipment looks like: a new look for every five levels, each a bigger waste of money than the one before.
    /// All models stand on the ground, face -Z and are about 1 unit tall, except boots and gloves, which are built to be worn.
    /// </summary>
    public static class GearModels
    {
        const int Red = 0xB3262E, Cream = 0xE7D9B8, Orange = 0xD9772B, Gold = 0xE0B050, Teal = 0x1E6B66, Dark = 0x23252C, Green = 0x1F5A3A, White = 0xF1EDE2, Copper = 0xC0713E, Navy = 0x2A3A63;

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector2 P(float r, float y) { return new Vector2(r, y); }
        static Quaternion R(float x, float y, float z) { return Quaternion.Euler(x, y, z); }
        /// <summary>Turns something that stands up so that it points at the viewer, or to one side.</summary>
        static readonly Quaternion Front = Quaternion.Euler(-90, 0, 0), ToRight = Quaternion.Euler(0, 0, -90), ToLeft = Quaternion.Euler(0, 0, 90);
        static readonly int[] Sides = { -1, 1 };

        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        /// <summary>Every mesh is built once, when it is first needed.</summary>
        static Mesh Once(string name, Action<MeshBuilder> build)
        {
            Mesh mesh;
            if (meshes.TryGetValue(name, out mesh)) return mesh;
            var m = new MeshBuilder();
            build(m);
            return meshes[name] = m.Build(name);
        }

        /// <summary>For models that are drawn in one go: a mesh of this name is only made once.</summary>
        public static Mesh Keep(MeshBuilder m, string name)
        {
            Mesh mesh;
            return meshes.TryGetValue(name, out mesh) ? mesh : meshes[name] = m.Build(name);
        }

        public static int Highest(Upgrade u) { return Tuning.Tier(Tuning.UpgradeMax[(int)u]); }

        /// <summary>The model for the order sheet and for the showing of a new one. Tier 0 is the plain goods.</summary>
        public static Gadget Make(Upgrade u, int tier, Transform parent)
        {
            tier = Mathf.Min(tier, Highest(u));
            var g = new Gadget(u + " " + tier, parent);
            if (tier <= 0 || u == Upgrade.Gnomes) { g.Add(Once("Goods " + u, m => Icons.Goods(m, u))); return g; }
            switch (u)
            {
                case Upgrade.Speed: BootPair(g, tier); break;
                case Upgrade.Density: GlovePair(g, tier); break;
                case Upgrade.Cold: Thermos(g, tier); break;
                case Upgrade.Yield: Calculator(g, tier); break;
                case Upgrade.Magnet: g.Follow(new Claw(g.Root, tier).Display()); break;
                case Upgrade.StartSize: Funding(g, tier); break;
                case Upgrade.Stamina: Espresso(g, tier); break;
                case Upgrade.Rolling: Retention(g, tier); break;
                case Upgrade.FireSafety: Extinguisher(g, tier); break;
                case Upgrade.Steering: Committee(g); break;
                case Upgrade.ShuttleCard: GoldCard(g); break;
                case Upgrade.PettyCash: CashBox(g, tier); break;
                case Upgrade.JustInTime: Clock(g); break;
                case Upgrade.Zoning: Stamp(g); break;
                default: Clipboard(g, tier); break;
            }
            return g;
        }

        // ---- Shapes that come up again and again ----

        /// <summary>A gear wheel that faces the viewer and turns around its own middle.</summary>
        static Mesh Cog(string name, float r, int teeth, float depth, Paint paint, Paint hub)
        {
            return Once(name, m =>
            {
                m.Lathe(V(0, 0, depth / 2), new[] { P(r * 0.62f, 0), P(r * 0.9f, 0), P(r * 0.93f, depth * 0.15f), P(r * 0.93f, depth * 0.85f), P(r * 0.9f, depth), P(r * 0.62f, depth), P(r * 0.62f, 0) }, paint, 28, Front);
                for (int i = 0; i < teeth; i++) m.Box(R(0, 0, i * 360f / teeth) * V(0, r * 0.98f, 0), V(r * 2.6f / teeth, r * 0.2f, depth * 0.9f), paint, r * 0.03f, R(0, 0, i * 360f / teeth));
                for (int i = 0; i < 4; i++) m.Box(R(0, 0, i * 90 + 20) * V(0, r * 0.36f, 0), V(r * 0.16f, r * 0.62f, depth * 0.6f), paint, r * 0.03f, R(0, 0, i * 90 + 20));
                m.Cylinder(V(0, 0, depth * 0.8f), r * 0.24f, r * 0.2f, depth * 1.6f, hub, 18, Front);
            });
        }

        static void Coil(MeshBuilder m, Vector3 foot, float radius, float height, int turns, float wire, Paint paint)
        {
            var p = new Vector3[turns * 8 + 1];
            for (int i = 0; i < p.Length; i++) p[i] = foot + R(0, i * 45, 0) * V(0, height * i / (p.Length - 1), radius);
            m.Tube(p, wire, wire, paint, 7, 2);
        }

        /// <summary>A round gauge that faces the viewer, with a red end. The needle is a part of its own.</summary>
        static void Gauge(MeshBuilder m, Vector3 at, float r, Paint rim)
        {
            m.Lathe(at + V(0, 0, r * 0.35f), new[] { P(0, 0), P(r * 0.85f, 0), P(r * 1.02f, r * 0.1f), P(r * 1.08f, r * 0.45f), P(r, r * 0.55f), P(r * 0.9f, r * 0.45f) }, rim, 30, Front);
            m.Cylinder(at + V(0, 0, 0.001f), r * 0.92f, r * 0.92f, r * 0.06f, Paint.Light(0xF6E8C6, 0.55f), 30, Front, 0);
            for (int i = 0; i <= 8; i++)
            {
                Quaternion q = R(0, 0, 110 - i * 27.5f);
                m.Box(at + q * V(0, r * 0.7f, 0) + V(0, 0, -r * 0.07f), V(r * 0.08f, r * (i % 4 == 0 ? 0.3f : 0.18f), r * 0.03f), i > 5 ? Paint.Light(0xE0321E, 1) : Paint.Plain(Dark), 0, q);
            }
        }

        static Mesh Pointer(float r)
        {
            return Once("Pointer " + r, m =>
            {
                m.Slab(V(0, 0, -r * 0.14f), new[] { P(-r * 0.09f, -r * 0.18f), P(-r * 0.02f, r * 0.75f), P(r * 0.02f, r * 0.75f), P(r * 0.09f, -r * 0.18f) }, r * 0.05f, Paint.Light(0xC8281C, 0.7f));
                m.Cylinder(V(0, 0, -r * 0.05f), r * 0.14f, r * 0.12f, r * 0.14f, Paint.Plain(Dark), 14, Front);
            });
        }

        static void AddGauge(Gadget g, Vector3 at, float r, float rest = 70) { g.Add(Pointer(r), at, Gadget.Needle(rest)); }

        static void Rivets(MeshBuilder m, Vector3 middle, float r, int n, float size, Paint paint, Quaternion? turn = null)
        {
            for (int i = 0; i < n; i++) m.Ball(middle + (turn ?? Quaternion.identity) * R(0, i * 360f / n, 0) * V(0, 0, r), size, paint, 1);
        }

        /// <summary>A flame that stands on its foot, with a white-hot middle.</summary>
        static Mesh Jet(string name, float r, float length, int colour, int core)
        {
            return Once(name, m =>
            {
                m.Lathe(default, new[] { P(0, 0), P(r * 0.8f, 0), P(r, length * 0.18f), P(r * 0.72f, length * 0.5f), P(r * 0.25f, length * 0.85f), P(0, length) }, Paint.Light(colour, 3.2f), 14);
                m.Lathe(V(0, -0.002f, 0), new[] { P(0, 0), P(r * 1.02f, 0), P(r * 0.7f, -length * 0.03f), P(0, -length * 0.06f) }, Paint.Light(core, 5), 14);
            });
        }

        /// <summary>A small lamp dome on a collar.</summary>
        static void Lamp(MeshBuilder m, Vector3 at, float r, int colour, float glow, Quaternion? turn = null)
        {
            Quaternion q = turn ?? Quaternion.identity;
            m.Cylinder(at, r * 1.25f, r * 1.15f, r * 0.45f, Paint.Steel(), 18, q);
            m.Ball(at + q * V(0, r * 0.55f, 0), V(r, r * 1.15f, r), Paint.Light(colour, glow), 2, 0, 1, q);
        }

        static readonly int[] Bulbs = { 0xFF5A3C, 0xFFC24A, 0x5FD08A, 0x63B8FF };

        // ---- Agile Boots ----

        /// <summary>A boot with its ankle at the origin, sole 0.1 below it and toes along Z, like Clothes.Boot. Side is -1 for the left one.</summary>
        public static Gadget Boot(int tier, int side, Transform parent)
        {
            tier = Mathf.Min(tier, Highest(Upgrade.Speed));
            var g = new Gadget("Boot", parent);
            if (tier <= 0) { g.Add(Once("Boot 0", m => Clothes.Boot(m))); return g; }
            Paint steel = Paint.Steel(0xC9CFD9), gold = Paint.Steel(Gold), dark = Paint.Plain(Dark, 0.45f);
            if (tier == 1)
            {
                g.Add(Once("Boot 1", m =>
                {
                    // Between the sole and the plate it lands on sit the springs.
                    Upper(m, 0.052f, Paint.Plain(Teal, 0.5f), steel, Paint.Wool(Cream), Paint.Plain(Orange, 0.4f));
                    foreach (float y in new[] { 0f, 0.1f }) m.Cylinder(V(0, 0.03f + y, -0.01f), 0.0755f, 0.0755f, 0.022f, Paint.Plain(0x7A4A2B, 0.4f), 22, null, 0.004f);
                    foreach (float y in new[] { 0.041f, 0.141f }) m.Box(V(0, y, 0.066f), V(0.034f, 0.03f, 0.012f), gold, 0.004f).Box(V(0, y, 0.072f), V(0.02f, 0.016f, 0.008f), dark, 0.002f);
                }));
                Transform plate = g.Add(Once("Boot plate 1", m =>
                {
                    m.Box(V(0, -0.098f, 0.06f), V(0.118f, 0.018f, 0.275f), Paint.Enamel(0x9AA2B0), 0.008f);
                    for (int i = 0; i < 6; i++) m.Box(V(0, -0.108f, -0.055f + i * 0.046f), V(0.112f, 0.014f, 0.026f), dark, 0.004f);
                }), default, (t, time, work) => t.localPosition = V(0, -0.012f * work * Mathf.Abs(Mathf.Sin(time * 9)), 0));
                foreach (float z in new[] { -0.03f, 0.14f })
                    g.Add(Once("Boot spring", m => Coil(m, V(0, -0.09f, 0), 0.036f, 0.058f, 4, 0.0062f, Paint.Enamel(Red))), V(0, 0, z));
                return g;
            }
            if (tier == 2)
            {
                g.Add(Once("Boot 2", m =>
                {
                    Upper(m, 0.012f, Paint.Enamel(Orange), Paint.Enamel(Cream), Paint.Wool(0x4A2B1A), Paint.Steel());
                    m.Box(V(0, -0.088f, 0.06f), V(0.13f, 0.04f, 0.29f), dark, 0.016f);
                    for (int i = 0; i < 5; i++) m.Box(V(0, -0.106f, -0.05f + i * 0.055f), V(0.124f, 0.02f, 0.034f), dark, 0.006f);
                    foreach (int s in Sides)
                    {
                        // A nozzle on each side of the heel, fed by a tank behind the ankle.
                        m.Lathe(V(s * 0.092f, 0.055f, -0.055f), new[] { P(0, 0), P(0.02f, -0.004f), P(0.024f, -0.03f), P(0.017f, -0.052f), P(0.034f, -0.105f), P(0.029f, -0.103f), P(0.012f, -0.055f), P(0, -0.055f) }, steel, 20);
                        m.Lathe(V(s * 0.092f, 0.055f, -0.055f), new[] { P(0.0245f, -0.03f), P(0.0265f, -0.026f), P(0.0265f, -0.018f), P(0.0235f, -0.014f) }, gold, 20);
                        m.Tube(new[] { V(s * 0.092f, 0.055f, -0.055f), V(s * 0.088f, 0.085f, -0.06f), V(s * 0.05f, 0.095f, -0.092f) }, 0.0085f, 0.0085f, Paint.Steel(Copper), 8, 4);
                        // Fins.
                        m.Slab(V(s * 0.05f, 0, -0.1f), new[] { P(-0.05f, -0.06f), P(-0.055f, 0.0f), P(0.01f, 0.06f), P(0.014f, -0.04f) }, 0.007f, Paint.Enamel(Red), 0.002f, R(0, 90, 0));
                    }
                    m.Lathe(V(0, 0.03f, -0.104f), new[] { P(0, 0), P(0.02f, 0.003f), P(0.027f, 0.015f), P(0.027f, 0.095f), P(0.018f, 0.112f), P(0.008f, 0.116f), P(0.008f, 0.13f), P(0, 0.13f) }, Paint.Enamel(0xD8DCE6), 20);
                    m.Cylinder(V(0, 0.075f, -0.104f), 0.0278f, 0.0278f, 0.016f, Paint.Enamel(Red), 20, null, 0.002f);
                    Gauge(m.At(V(0, 0.14f, 0.075f), R(-28, 180, 0)), default, 0.021f, gold);
                    m.At();
                }));
                foreach (int s in Sides) g.Add(Jet("Boot flame", 0.026f, 0.17f, 0xFF8A2A, 0xFFF0C0), V(s * 0.092f, -0.045f, -0.055f), Downwards(Gadget.Flame()));
                return g;
            }
            g.Add(Once("Boot 3", m =>
            {
                Paint white = Paint.Enamel(White);
                Upper(m, 0.02f, white, gold, Paint.Wool(0xC9D3E8), gold);
                m.Box(V(0, -0.086f, 0.055f), V(0.146f, 0.05f, 0.31f), white, 0.02f);
                m.Box(V(0, -0.082f, 0.055f), V(0.151f, 0.013f, 0.315f), Paint.Light(0x5FE0FF, 2.4f), 0.005f);
                for (int i = 0; i < 5; i++) m.Box(V(0, -0.108f, -0.06f + i * 0.058f), V(0.134f, 0.018f, 0.036f), dark, 0.006f);
                foreach (int s in Sides)
                {
                    // A turbine on each side, big enough for a small airliner.
                    m.Lathe(V(s * 0.108f, 0.035f, -0.085f), new[] { P(0.026f, 0), P(0.034f, 0.006f), P(0.043f, 0.05f), P(0.045f, 0.09f), P(0.041f, 0.1f), P(0.036f, 0.092f), P(0.034f, 0.05f), P(0.022f, 0.004f) }, white, 26, R(90, 0, 0));
                    m.Lathe(V(s * 0.108f, 0.035f, -0.085f), new[] { P(0.0445f, 0.082f), P(0.047f, 0.085f), P(0.047f, 0.094f), P(0.043f, 0.1f) }, gold, 26, R(90, 0, 0));
                    m.Box(V(s * 0.075f, 0.035f, -0.04f), V(0.05f, 0.018f, 0.05f), steel, 0.006f);
                    // Wings with the correct lights, port and starboard.
                    m.At(V(s * 0.145f, 0.04f, -0.05f), R(0, 0, s * 12));
                    m.Slab(V(0, 0, 0), s > 0 ? new[] { P(0, -0.03f), P(0, 0.04f), P(0.085f, -0.02f), P(0.085f, -0.045f) } : new[] { P(0, -0.03f), P(-0.085f, -0.045f), P(-0.085f, -0.02f), P(0, 0.04f) }, 0.009f, white, 0.002f, R(90, 0, 0));
                    m.Ball(V(s * 0.087f, 0, -0.032f), 0.0085f, Paint.Light(s * side > 0 ? 0x4BFF7A : 0xFF4A3A, 3), 2);
                    m.At();
                }
                m.Slab(V(0, 0.09f, -0.12f), new[] { P(-0.05f, -0.09f), P(-0.055f, 0.07f), P(-0.015f, 0.065f), P(0.03f, -0.06f) }, 0.01f, gold, 0.003f, R(0, 90, 0));
                m.Box(V(0, 0.135f, 0.068f), V(0.07f, 0.035f, 0.012f), dark, 0.005f, R(18, 0, 0));
                for (int i = 0; i < 4; i++) m.Box(V(-0.024f + i * 0.016f, 0.135f, 0.076f), V(0.009f, 0.008f + i * 0.005f, 0.004f), Paint.Light(0x7DF0A8, 2), 0, R(18, 0, 0));
            }));
            foreach (int s in Sides)
            {
                Transform fan = g.Add(Once("Boot fan", m =>
                {
                    for (int i = 0; i < 9; i++) m.Box(R(0, 0, i * 40) * V(0, 0.02f, 0), V(0.0095f, 0.03f, 0.003f), steel, 0.001f, R(0, 0, i * 40) * R(0, 35, 0));
                    m.Lathe(default, new[] { P(0.011f, -0.004f), P(0.011f, 0.003f), P(0.006f, 0.014f), P(0, 0.018f) }, gold, 16, R(90, 0, 0));
                }), V(s * 0.108f, 0.035f, 0.003f), Gadget.Spin(Vector3.forward, 900));
                g.Add(Jet("Boot jet", 0.024f, 0.2f, 0x4FB4FF, 0xE8FBFF), V(s * 0.108f, 0.035f, -0.085f), Turned(R(-90, 0, 0), Gadget.Flame(0.12f)));
            }
            g.Add(Jet("Boot flame 3", 0.034f, 0.22f, 0x4FB4FF, 0xE8FBFF), V(0, -0.1f, -0.02f), Downwards(Gadget.Flame()));
            return g;
        }

        static Gadget.Motion Turned(Quaternion q, Gadget.Motion motion) { return (t, time, work) => { motion(t, time, work); t.localRotation = q; }; }
        static Gadget.Motion Downwards(Gadget.Motion motion) { return Turned(R(180, 0, 0), motion); }

        /// <summary>Shaft, foot, cap and collar of a boot, raised by some height.</summary>
        static void Upper(MeshBuilder m, float raise, Paint leather, Paint toe, Paint fur, Paint lace)
        {
            m.At(V(0, raise, 0));
            m.Lathe(V(0, -0.06f, -0.01f), new[] { P(0.03f, 0), P(0.062f, 0.02f), P(0.064f, 0.08f), P(0.07f, 0.16f), P(0.066f, 0.175f), P(0.05f, 0.17f) }, leather, 22);
            m.Ball(V(0, -0.045f, 0.08f), V(0.056f, 0.046f, 0.105f), leather, 3);
            m.Ball(V(0, -0.05f, 0.135f), V(0.059f, 0.047f, 0.064f), toe, 3);
            m.Lathe(V(0, 0.085f, -0.01f), new[] { P(0.055f, 0), P(0.083f, 0.008f), P(0.09f, 0.028f), P(0.082f, 0.05f), P(0.055f, 0.055f) }, fur.Scaled(4), 22);
            m.Box(V(0, -0.084f, 0.06f), V(0.12f, 0.024f, 0.277f), Paint.Plain(Dark, 0.45f), 0.011f);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.03f - i * 0.022f, z = 0.07f + i * 0.02f;
                m.Tube(new[] { V(-0.026f, y, z - 0.008f), V(0, y + 0.01f, z + 0.005f), V(0.026f, y, z - 0.008f) }, 0.0044f, 0.0044f, lace, 6, 3);
            }
            m.At();
        }

        /// <summary>Both boots side by side, as delivered.</summary>
        static void BootPair(Gadget g, int tier)
        {
            foreach (int s in Sides)
            {
                Gadget boot = Boot(tier, s, g.Root);
                boot.Root.localPosition = V(s * 0.3f, 0.32f, 0.1f + s * 0.05f);
                boot.Root.localRotation = R(0, 180 + s * 16, 0);
                boot.Root.localScale = Vector3.one * 2.8f;
                g.Follow(boot);
            }
        }

        // ---- Compression Gloves ----

        /// <summary>The technical part of a glove, worn on top of any mitten. Coordinates as in Glove: fingers along Z, back of the hand along Y.</summary>
        public static Gadget Straps(int tier, Transform palm)
        {
            var g = new Gadget("Compression " + tier, palm);
            if (tier <= 0) return g;
            Paint gold = Paint.Steel(Gold), steel = Paint.Steel(0xC9CFD9), dark = Paint.Plain(Dark, 0.45f);
            g.Add(Once("Glove straps " + tier, m =>
            {
                Paint strap = tier == 1 ? Paint.Plain(0x6A4630, 0.4f) : tier == 4 ? Paint.Enamel(White) : dark;
                // One strap across the hand and one around the wrist, with buckles and a loose end.
                m.Box(V(0, 0, 0.066f), V(0.112f, 0.058f, 0.02f), strap, 0.009f);
                m.Lathe(V(0, 0, -0.012f), new[] { P(0.046f, 0), P(0.053f, 0.002f), P(0.053f, 0.022f), P(0.046f, 0.024f) }, strap, 26, R(90, 0, 0));
                m.Box(V(0.022f, 0.031f, 0.066f), V(0.026f, 0.006f, 0.027f), gold, 0.0025f).Box(V(0.022f, 0.0335f, 0.066f), V(0.014f, 0.005f, 0.015f), strap, 0.001f);
                m.Box(V(-0.012f, 0.054f, 0), V(0.024f, 0.006f, 0.03f), gold, 0.0025f).Box(V(-0.012f, 0.0565f, 0), V(0.013f, 0.005f, 0.018f), strap, 0.001f);
                m.Tube(new[] { V(-0.002f, 0.0545f, 0), V(0.02f, 0.058f, 0.003f), V(0.034f, 0.066f, 0.007f) }, 0.0055f, 0.004f, strap, 6, 4);
                if (tier == 1)
                {
                    for (int i = 0; i < 4; i++) m.Ball(V(-0.04f + i * 0.014f, 0.0297f, 0.066f), 0.0028f, gold, 1);
                    return;
                }
                // A piston for every knuckle.
                for (int i = 0; i < 4; i++)
                {
                    float x = Glove.Along[i];
                    m.Cylinder(V(x, 0.036f, 0.036f), 0.0088f, 0.0088f, 0.038f, tier == 4 ? gold : Paint.Enamel(Orange), 14, R(90, 0, 0), 0.002f);
                    m.Cylinder(V(x, 0.036f, 0.071f), 0.0105f, 0.0105f, 0.008f, steel, 14, R(90, 0, 0), 0.0015f);
                }
                m.Box(V(0, 0.029f, 0.038f), V(0.098f, 0.012f, 0.014f), tier == 4 ? Paint.Enamel(White) : steel, 0.004f);
                if (tier == 2) return;
                // The boiler house: a gauge above the wrist, tanks and hoses.
                Gauge(m.At(V(0, 0.062f, 0.006f), R(62, 180, 0)), default, tier == 4 ? 0.026f : 0.023f, gold);
                m.At();
                m.Box(V(0, 0.047f, 0.004f), V(0.03f, 0.022f, 0.026f), tier == 4 ? Paint.Enamel(White) : Paint.Enamel(Teal), 0.007f);
                foreach (int s in Sides)
                {
                    m.Tube(new[] { V(s * 0.042f, 0.036f, -0.03f), V(s * 0.042f, 0.038f, 0.012f) }, 0.0115f, 0.0115f, tier == 4 ? gold : Paint.Enamel(Red), 14, 2);
                    m.Cylinder(V(s * 0.042f, 0.037f, -0.01f), 0.013f, 0.013f, 0.006f, steel, 14, R(90, 0, 0), 0.001f);
                    m.Tube(new[] { V(s * 0.042f, 0.041f, 0.02f), V(s * 0.043f, 0.056f, 0.034f), V(s * 0.037f, 0.047f, 0.046f) }, 0.0042f, 0.0042f, Paint.Steel(Copper), 7, 4);
                    m.Tube(new[] { V(s * 0.012f, 0.054f, 0.018f), V(s * 0.017f, 0.063f, 0.033f), V(s * 0.0125f, 0.047f, 0.046f) }, 0.0042f, 0.0042f, Paint.Steel(Copper), 7, 4);
                }
                if (tier == 3) return;
                // Load-bearing: armour, a beam along the arm, and a lamp for safety.
                foreach (int s in Sides)
                {
                    m.Slab(V(s * 0.057f, 0.012f, 0.045f), new[] { P(-0.05f, -0.018f), P(-0.045f, 0.02f), P(0.03f, 0.026f), P(0.045f, 0.004f), P(0.04f, -0.02f) }, 0.008f, Paint.Enamel(White), 0.002f, R(0, -90, 0));
                    m.Box(V(s * 0.063f, 0.012f, 0.03f), V(0.005f, 0.008f, 0.05f), Paint.Light(0x5FE0FF, 2.6f), 0.002f);
                    m.Tube(new[] { V(s * 0.03f, 0.05f, -0.02f), V(s * 0.034f, 0.075f, -0.034f), V(s * 0.036f, 0.092f, -0.034f) }, 0.007f, 0.0085f, steel, 12, 4);
                }
            }));
            if (tier >= 3)
            {
                Transform holder = Kit.Group("Gauge", g.Root, V(0, 0.062f, 0.006f));
                holder.localRotation = R(62, 180, 0);
                g.Add(Pointer(tier == 4 ? 0.026f : 0.023f), default, Gadget.Needle(tier == 4 ? -40 : 40), holder);
            }
            if (tier == 4) g.Add(Once("Glove beacon", m => { m.Ball(default, V(0.0105f, 0.0125f, 0.0105f), Paint.Light(0xFFA62E, 3.4f), 2).Box(V(0, 0.002f, 0.0095f), V(0.013f, 0.019f, 0.005f), dark, 0.002f); }), V(0.045f, 0.05f, 0.058f), Gadget.Spin(Vector3.up, 260));
            return g;
        }

        /// <summary>What sits on the lower part of a finger, and on its tip; null when there is nothing.</summary>
        public static Mesh FingerPart(int tier, bool tip)
        {
            Paint steel = Paint.Steel(0xC9CFD9), gold = Paint.Steel(Gold), dark = Paint.Plain(Dark, 0.45f), white = Paint.Enamel(White);
            if (tier <= 0 || tip && tier < 2) return null;
            Quaternion along = R(90, 0, 0);
            return Once("Finger part " + tier + tip, m =>
            {
                Paint ring = tier == 1 ? Paint.Plain(0x6A4630, 0.4f) : tier == 4 ? gold : steel;
                m.Lathe(V(0, 0, tip ? 0.004f : 0.022f), new[] { P(0.0155f, 0), P(0.0187f, 0.001f), P(0.0187f, 0.01f), P(0.0155f, 0.011f) }, ring, 16, along);
                if (tier == 1) { m.Box(V(0, 0.019f, 0.0275f), V(0.01f, 0.004f, 0.012f), gold, 0.0015f); return; }
                if (!tip)
                {
                    // The rod that comes out of the piston on the back of the hand.
                    m.Tube(new[] { V(0, 0.03f, -0.016f), V(0, 0.03f, 0.008f), V(0, 0.022f, 0.026f) }, 0.0042f, 0.0042f, steel, 8, 4);
                    m.Ball(V(0, 0.0225f, 0.0265f), 0.0068f, tier == 4 ? Paint.Light(0x5FE0FF, 2.2f) : Paint.Enamel(tier == 3 ? Teal : Orange), 2);
                }
                if (tier == 4) m.Ball(V(0, 0.0075f, tip ? 0.024f : 0.014f), V(0.0165f, 0.0125f, tip ? 0.0145f : 0.017f), white, 2);
                else if (tier == 3 && tip) m.Ball(V(0, 0.0085f, 0.026f), V(0.0125f, 0.0095f, 0.011f), gold, 2);
            });
        }

        static void GlovePair(Gadget g, int tier)
        {
            foreach (int s in Sides)
            {
                Transform at = Kit.Group("Glove", g.Root, V(s * 0.27f, 0.2f, s * 0.05f));
                at.localRotation = R(-90, 0, 0) * R(0, s * -10, 0);
                at.localScale = Vector3.one * 4;
                var glove = new Glove(at, s);
                glove.Dress(0, tier);
                var p = new HandPose(Vector3.zero, R(0, 0, 0), 0.12f, 0, -1, 0.7f);
                glove.Snap(s > 0 ? p : p.Mirror());
                g.Follow(glove.Tech);
            }
        }

        // ---- Company Thermos ----

        static void Thermos(Gadget g, int tier)
        {
            Paint steel = Paint.Steel(0xB9C0CC), gold = Paint.Steel(Gold), dark = Paint.Plain(Dark, 0.4f);
            if (tier == 1)
            {
                g.Add(Once("Thermos 1", m =>
                {
                    m.Lathe(default, new[] { P(0, 0), P(0.2f, 0), P(0.23f, 0.02f), P(0.23f, 0.1f), P(0.205f, 0.12f) }, gold, 34);
                    m.Lathe(V(0, 0.1f, 0), new[] { P(0.205f, 0), P(0.21f, 0.02f), P(0.21f, 0.55f), P(0.19f, 0.62f), P(0.15f, 0.68f), P(0.145f, 0.72f) }, Paint.Enamel(Teal), 34);
                    m.Cylinder(V(0, 0.18f, 0), 0.214f, 0.214f, 0.13f, Paint.Plaid(Red).Scaled(0.7f), 34, null, 0.004f);
                    foreach (float y in new[] { 0.165f, 0.3f, 0.64f }) m.Cylinder(V(0, y, 0), 0.218f - (y > 0.6f ? 0.012f : 0), 0.218f - (y > 0.6f ? 0.012f : 0), 0.022f, gold, 34, null, 0.006f);
                    m.Lathe(V(0, 0.82f, 0), new[] { P(0.15f, 0), P(0.18f, 0.01f), P(0.185f, 0.04f), P(0.17f, 0.17f), P(0.12f, 0.22f), P(0, 0.235f) }, steel, 34);
                    m.Cylinder(V(0, 1.045f, 0), 0.03f, 0.022f, 0.04f, gold, 16).Ball(V(0, 1.1f, 0), 0.038f, Paint.Plain(Red, 0.8f), 3);
                    m.Tube(new[] { V(0.2f, 0.68f, 0), V(0.36f, 0.68f, 0), V(0.4f, 0.46f, 0), V(0.36f, 0.24f, 0), V(0.2f, 0.22f, 0) }, 0.034f, 0.034f, Paint.Plain(0x7A4A2B, 0.4f), 12);
                    // The tap, with one drop of doubt.
                    m.Cylinder(V(-0.19f, 0.24f, 0), 0.035f, 0.03f, 0.13f, gold, 16, ToLeft).Tube(new[] { V(-0.32f, 0.24f, 0), V(-0.36f, 0.235f, 0), V(-0.365f, 0.17f, 0) }, 0.024f, 0.022f, gold, 12).Cylinder(V(-0.3f, 0.26f, 0), 0.012f, 0.012f, 0.07f, gold, 10).Tube(new[] { V(-0.35f, 0.335f, 0), V(-0.25f, 0.335f, 0) }, 0.014f, 0.014f, Paint.Plain(Red, 0.7f), 10, 1);
                    m.Ball(V(-0.365f, 0.125f, 0), V(0.013f, 0.02f, 0.013f), Paint.Plain(0x3A1F12, 0.9f), 2);
                    Gauge(m, V(0, 0.48f, -0.215f), 0.105f, gold);
                }));
                AddGauge(g, V(0, 0.48f, -0.222f), 0.105f, 100);
                return;
            }
            if (tier == 2)
            {
                g.Add(Once("Thermos 2", m =>
                {
                    Paint shell = Paint.Enamel(0xE4EAF2);
                    m.Lathe(default, new[] { P(0, 0), P(0.24f, 0), P(0.27f, 0.03f), P(0.27f, 0.1f), P(0.22f, 0.15f) }, dark, 36);
                    foreach (float y in new[] { 0.13f, 0.62f }) m.Lathe(V(0, y, 0), new[] { P(0.16f, 0), P(0.225f, 0), P(0.235f, 0.015f), P(0.235f, 0.12f), P(0.225f, 0.135f), P(0.16f, 0.135f) }, shell, 36);
                    // Glass in the middle: the coffee is in there, blue and patient.
                    m.Cylinder(V(0, 0.25f, 0), 0.17f, 0.17f, 0.39f, Paint.Light(0x3FA8FF, 1.5f), 30, null, 0);
                    foreach (float h in new[] { 0.36f, 0.47f, 0.55f }) m.Ball(V(0.06f * Mathf.Sin(h * 40), h, -0.15f), 0.024f, Paint.Light(0xD8F2FF, 2.4f), 2);
                    for (int i = 0; i < 6; i++) m.Box(R(0, 30 + i * 60, 0) * V(0, 0.44f, 0.215f), V(0.035f, 0.37f, 0.03f), steel, 0.01f, R(0, 30 + i * 60, 0));
                    for (int i = 0; i < 10; i++) m.Box(R(0, i * 36, 0) * V(0, 0.69f, 0.2345f), V(0.034f, 0.13f, 0.006f), i % 2 == 0 ? Paint.Plain(0xF0B62E, 0.5f) : dark, 0.001f, R(0, i * 36, 0) * R(0, 0, 24));
                    m.Lathe(V(0, 0.755f, 0), new[] { P(0.22f, 0), P(0.2f, 0.07f), P(0.12f, 0.12f), P(0.08f, 0.14f), P(0.08f, 0.2f) }, shell.Frosted(1.25f), 36);
                    foreach (int s in Sides)
                    {
                        m.Lathe(V(s * 0.33f, 0.16f, 0.02f), new[] { P(0, 0), P(0.07f, 0.01f), P(0.08f, 0.04f), P(0.08f, 0.42f), P(0.05f, 0.49f), P(0.03f, 0.5f), P(0.03f, 0.55f), P(0, 0.55f) }, Paint.Enamel(0x3F8FD6).Frosted(1.1f), 24);
                        foreach (float y in new[] { 0.27f, 0.52f }) m.Box(V(s * 0.27f, y, 0.02f), V(0.14f, 0.04f, 0.13f), steel, 0.01f);
                        m.Tube(new[] { V(s * 0.33f, 0.71f, 0.02f), V(s * 0.32f, 0.82f, 0.02f), V(s * 0.2f, 0.88f, 0.01f), V(s * 0.09f, 0.86f, 0) }, 0.016f, 0.016f, Paint.Steel(Copper), 9, 5);
                    }
                    for (int i = 0; i < 3; i++) m.Box(V(0, 0.195f, -0.2365f), V(0.09f, 0.012f, 0.006f), Paint.Plain(0x3F8FD6), 0.002f, R(0, 0, i * 60));
                    // Icicles, a feature.
                    for (int i = 0; i < 9; i++) m.Lathe(R(0, i * 40 + 12, 0) * V(0, 0.625f, 0.222f), new[] { P(0, -0.05f - i % 3 * 0.035f), P(0.012f, -0.01f), P(0.016f, 0) }, Paint.Ice(0xD5ECFA), 8);
                }));
                g.Add(Once("Thermos valve", m =>
                {
                    var rim = new Vector3[17];
                    for (int i = 0; i < 17; i++) rim[i] = R(0, i * 22.5f, 0) * V(0, 0, 0.12f);
                    m.Tube(rim, 0.019f, 0.019f, Paint.Enamel(Red), 10, 2);
                    for (int i = 0; i < 4; i++) m.Tube(new[] { Vector3.zero, R(0, i * 90, 0) * V(0, 0, 0.115f) }, 0.013f, 0.013f, Paint.Enamel(Red), 8, 1);
                    m.Cylinder(V(0, -0.04f, 0), 0.03f, 0.028f, 0.065f, gold, 16);
                }), V(0, 0.99f, 0), Gadget.Spin(Vector3.up, 120));
                return;
            }
            // Tier 3: a small power station that also holds coffee.
            g.Add(Once("Thermos 3", m =>
            {
                Paint shell = Paint.Enamel(White), hull = Paint.Steel(0x5A606C);
                m.Lathe(default, new[] { P(0, 0), P(0.33f, 0), P(0.36f, 0.03f), P(0.36f, 0.09f), P(0.3f, 0.13f), P(0.25f, 0.14f) }, hull, 40);
                m.Lathe(V(0, 0.13f, 0), new[] { P(0.27f, 0), P(0.2f, 0.12f), P(0.17f, 0.17f) }, shell, 40);
                m.Lathe(V(0, 0.66f, 0), new[] { P(0.17f, 0), P(0.21f, 0.06f), P(0.24f, 0.16f), P(0.235f, 0.2f), P(0.14f, 0.24f), P(0.1f, 0.25f) }, shell, 40);
                foreach (float y in new[] { 0.28f, 0.65f }) m.Cylinder(V(0, y, 0), 0.19f, 0.19f, 0.035f, gold, 40, null, 0.01f);
                m.Cylinder(V(0, 0.3f, 0), 0.075f, 0.075f, 0.37f, Paint.Light(0x7DF7E8, 3.4f), 24, null, 0);
                for (int i = 0; i < 3; i++) m.Cylinder(R(0, i * 120, 0) * V(0, 0.3f, 0.165f), 0.016f, 0.016f, 0.36f, hull, 12);
                foreach (int s in Sides)
                {
                    // Cooling towers for one cup.
                    m.Lathe(V(s * 0.44f, 0, 0.05f), new[] { P(0, 0), P(0.15f, 0), P(0.115f, 0.16f), P(0.1f, 0.3f), P(0.115f, 0.42f), P(0.1f, 0.42f), P(0.088f, 0.3f), P(0, 0.29f) }, shell, 30);
                    foreach (float y in new[] { 0.33f, 0.385f }) m.Lathe(V(s * 0.44f, y, 0.05f), new[] { P(0.103f + (y - 0.33f) * 0.13f, 0), P(0.111f + (y - 0.33f) * 0.13f, 0.002f), P(0.115f + (y - 0.33f) * 0.13f, 0.026f), P(0.106f + (y - 0.33f) * 0.13f, 0.028f) }, Paint.Enamel(Red), 30);
                    m.Tube(new[] { V(s * 0.36f, 0.1f, 0.03f), V(s * 0.3f, 0.22f, 0), V(s * 0.21f, 0.27f, 0) }, 0.028f, 0.028f, Paint.Steel(Copper), 12, 5);
                }
                Lamp(m, V(0.13f, 0.88f, -0.07f), 0.028f, 0xFF4A2A, 3);
                Gauge(m, V(0, 0.79f, -0.232f), 0.07f, gold);
                m.Lathe(V(0, 0.9f, 0), new[] { P(0.1f, 0), P(0.13f, 0.01f), P(0.135f, 0.04f), P(0.12f, 0.15f), P(0, 0.17f) }, Paint.Steel(0xC9CFD9), 34);
                // The sign says what kind of cold this is.
                m.Slab(V(0, 0.19f, -0.262f), new[] { P(-0.075f, -0.05f), P(0, 0.08f), P(0.075f, -0.05f) }, 0.012f, Paint.Plain(0xF0B62E, 0.5f), 0.004f, R(-34, 0, 0));
                for (int i = 0; i < 3; i++) m.Box(V(0, 0.183f, -0.2745f), V(0.055f, 0.009f, 0.004f), dark, 0, R(-34, 0, 0) * R(0, 0, i * 60));
            }));
            AddGauge(g, V(0, 0.79f, -0.237f), 0.07f, 20);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.39f + i * 0.09f, way = i % 2 == 0 ? 1 : -1;
                g.Add(Once("Thermos ring", m =>
                {
                    m.Lathe(default, new[] { P(0.115f, 0), P(0.135f, -0.012f), P(0.15f, 0), P(0.135f, 0.012f), P(0.115f, 0) }, gold, 30);
                    for (int k = 0; k < 3; k++) m.Ball(R(0, k * 120, 0) * V(0, 0, 0.138f), 0.022f, Paint.Light(0xA8FFF2, 3), 2);
                }), V(0, y, 0), (t, time, work) => t.localRotation = R(12 * Mathf.Sin(time * 1.4f + y * 30), time * 210 * way, 8 * Mathf.Cos(time * 1.7f + y * 30)));
            }
        }

        // ---- Creative Accounting ----

        static readonly int[] Segments = { 0x77, 0x12, 0x5D, 0x5B, 0x3A, 0x6B, 0x6F, 0x52, 0x7F, 0x7B };

        /// <summary>A digit out of seven bars, facing the viewer.</summary>
        static void Digit(MeshBuilder m, Vector3 at, float h, int n, Paint paint)
        {
            float w = h * 0.5f, t = h * 0.13f;
            int on = Segments[n % 10];
            Bar(6, 0, h / 2, true); Bar(5, -w / 2, h / 4, false); Bar(4, w / 2, h / 4, false); Bar(3, 0, 0, true); Bar(2, -w / 2, -h / 4, false); Bar(1, w / 2, -h / 4, false); Bar(0, 0, -h / 2, true);

            void Bar(int bit, float x, float y, bool flat) { if ((on >> bit & 1) == 1) m.Box(at + V(x, y, 0), flat ? V(w * 0.8f, t, 0.004f) : V(t, h * 0.4f, 0.004f), paint, 0); }
        }

        /// <summary>Body, display and sixteen keys. The big key at the bottom right is a part of its own.</summary>
        static void Keys(MeshBuilder m, Paint shell, Paint keys, Paint side, int digits, bool round = false, int glow = 0x7DF0A8)
        {
            m.Box(V(0, 0.45f, 0), V(0.62f, 0.9f, 0.14f), shell, 0.05f);
            m.Box(V(0, 0.74f, -0.065f), V(0.52f, 0.19f, 0.04f), Paint.Plain(0x14161C, 0.8f), 0.015f);
            for (int i = 0; i < 5; i++) Digit(m, V(-0.19f + i * 0.095f, 0.74f, -0.087f), 0.11f, digits / (int)Mathf.Pow(10, 4 - i) % 10, Paint.Light(glow, 1.8f));
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                {
                    if (x == 3 && y == 0) continue;
                    Vector3 at = V(-0.19f + x * 0.127f, 0.12f + y * 0.127f, -0.08f);
                    if (round) m.Cylinder(at + V(0, 0, 0.02f), 0.054f, 0.054f, 0.04f, Paint.Steel(Gold), 20, Front, 0.006f).Cylinder(at + V(0, 0, -0.018f), 0.042f, 0.042f, 0.008f, x == 3 ? side : keys, 18, Front, 0.002f);
                    else m.Box(at, V(0.1f, 0.1f, 0.06f), x == 3 ? side : keys, 0.02f);
                }
        }

        static void Roll(MeshBuilder m, float y)
        {
            Paint paper = Paint.Plain(0xF7F4EA, 0.15f);
            foreach (int s in Sides) m.Box(V(s * 0.25f, y - 0.02f, 0.03f), V(0.03f, 0.2f, 0.09f), Paint.Steel(Gold), 0.01f).Cylinder(V(s * 0.262f, y + 0.05f, 0.03f), 0.03f, 0.026f, 0.03f, Paint.Plain(Red, 0.6f), 16, s > 0 ? ToRight : ToLeft);
            m.Cylinder(V(-0.225f, y + 0.05f, 0.03f), 0.095f, 0.095f, 0.45f, paper, 30, ToRight, 0.004f);
        }

        /// <summary>The bill that comes out at the top. It is longer the more there is to hide.</summary>
        static void Bill(Gadget g, float y, float z = -0.04f)
        {
            g.Add(Once("Bill", m =>
            {
                Paint paper = Paint.Plain(0xF7F4EA, 0.1f);
                Vector3 last = default;
                for (int i = 1; i <= 12; i++)
                {
                    float a = i * 0.2f;
                    Vector3 next = last + V(0, Mathf.Cos(a * 0.9f), -Mathf.Sin(a * 0.9f)) * 0.032f, w = Vector3.right * 0.19f, up = Vector3.Cross(next - last, Vector3.right).normalized * 0.002f;
                    m.Quad(last - w + up, next - w + up, next + w + up, last + w + up, paper);
                    m.Quad(last + w - up, next + w - up, next - w - up, last - w - up, paper);
                    if (i % 2 == 0) foreach (int s in Sides) m.Box((last + next) / 2 + V(-0.04f + 0.012f * (i % 5), 0, 0) + up * 1.6f * s, V(0.2f + i % 5 * 0.018f, 0.011f, 0.002f), Paint.Plain(i == 12 ? Red : 0x4A5063), 0, Quaternion.LookRotation(up, next - last));
                    last = next;
                }
            }), V(0, y, z), (t, time, work) => t.localScale = V(1, 0.75f + 0.55f * work, 0.75f + 0.55f * work));
        }

        static void BigKey(Gadget g, Paint paint)
        {
            string name = "Big key " + paint.Tint;
            g.Add(Once(name, m => m.Box(V(0, 0, 0), V(0.108f, 0.108f, 0.07f), paint, 0.022f)), V(0.191f, 0.12f, -0.085f), (t, time, work) => t.localPosition = V(0.191f, 0.12f, -0.085f + 0.028f * work * (Mathf.Sin(time * 14) > 0.2f ? 1 : 0)));
        }

        static void Calculator(Gadget g, int tier)
        {
            Paint gold = Paint.Steel(Gold), steel = Paint.Steel(0xC9CFD9), copper = Paint.Steel(Copper), dark = Paint.Plain(Dark, 0.45f), brass = Paint.Steel(0xD0A24A), walnut = Paint.Wood(0x6A4630);
            BigKey(g, tier == 8 ? Paint.Light(0xFF5A3C, 2.2f) : tier == 6 ? Paint.Light(0xFFC24A, 2) : Paint.Light(0xE8662A, 1));
            switch (tier)
            {
                case 1:
                    g.Add(Once("Calculator 1", m =>
                    {
                        Keys(m, Paint.Enamel(Teal), Paint.Plain(Cream, 0.5f), Paint.Plain(Orange, 0.5f), 1024);
                        Roll(m, 0.93f);
                        // The first receipts, on a spike.
                        m.Cylinder(V(0.36f, 0, 0), 0.05f, 0.045f, 0.03f, dark, 18).Cylinder(V(0.36f, 0.02f, 0), 0.007f, 0.003f, 0.36f, steel, 8);
                        for (int i = 0; i < 4; i++) m.Box(V(0.36f, 0.09f + i * 0.05f, 0), V(0.13f, 0.005f, 0.1f), Paint.Plain(i == 2 ? 0xF4D9C0 : 0xF7F4EA, 0.1f), 0, R(i * 5 - 7, i * 37, 6 - i * 4));
                    }));
                    Bill(g, 1.02f);
                    break;
                case 2:
                    g.Add(Once("Calculator 2", m =>
                    {
                        Keys(m, walnut, Paint.Plain(Cream, 0.6f), Paint.Plain(Red, 0.6f), 31415, true);
                        m.Box(V(0, 0.45f, 0.01f), V(0.68f, 0.08f, 0.15f), brass, 0.02f).Box(V(0, 0.03f, 0), V(0.72f, 0.07f, 0.22f), brass, 0.02f);
                        foreach (int s in Sides) foreach (float y in new[] { 0.62f, 0.86f }) m.Ball(V(s * 0.285f, y, -0.066f), 0.016f, brass, 2);
                        Roll(m, 0.95f);
                        m.Cylinder(V(0.31f, 0.45f, 0), 0.02f, 0.02f, 0.16f, steel, 12, ToRight);
                    }));
                    g.Add(Cog("Big cog", 0.17f, 14, 0.045f, brass, copper), V(-0.36f, 0.72f, 0), Gadget.Spin(Vector3.forward, 80));
                    g.Add(Cog("Small cog", 0.105f, 9, 0.045f, copper, brass), V(-0.375f, 0.45f, 0), Gadget.Spin(Vector3.back, 124));
                    g.Add(Cog("Top cog", 0.12f, 10, 0.04f, Paint.Steel(0x9AA0AC), brass), V(0.29f, 0.93f, 0.05f), Gadget.Spin(Vector3.back, 113));
                    g.Add(Once("Crank", m => { m.Tube(new[] { Vector3.zero, V(0, 0.17f, 0) }, 0.017f, 0.014f, brass, 10, 1).Cylinder(V(0, 0.17f, 0), 0.014f, 0.014f, 0.05f, steel, 10, ToRight).Tube(new[] { V(0.05f, 0.17f, 0), V(0.14f, 0.17f, 0) }, 0.028f, 0.024f, Paint.Plain(Red, 0.6f), 14, 1); }), V(0.47f, 0.45f, 0), Gadget.Spin(Vector3.right, 160));
                    Bill(g, 1.04f);
                    break;
                case 3:
                    g.Add(Once("Calculator 3", m =>
                    {
                        Keys(m, copper, Paint.Plain(Cream, 0.6f), Paint.Plain(Teal, 0.6f), 77700, true);
                        // The boiler lies on top; the firebox is where the interest goes.
                        m.Lathe(V(-0.36f, 1.03f, 0.02f), new[] { P(0, 0), P(0.08f, 0.012f), P(0.13f, 0.05f), P(0.135f, 0.09f), P(0.135f, 0.63f), P(0.13f, 0.67f), P(0.08f, 0.708f), P(0, 0.72f) }, copper, 34, ToRight);
                        foreach (float x in new[] { -0.25f, 0.02f, 0.25f }) { m.Cylinder(V(x - 0.015f, 1.03f, 0.02f), 0.141f, 0.141f, 0.03f, brass, 34, ToRight, 0.006f); Rivets(m, V(x, 1.03f, 0.02f), 0.142f, 14, 0.009f, brass, ToRight); }
                        m.Lathe(V(-0.2f, 1.13f, 0.02f), new[] { P(0.05f, 0), P(0.05f, 0.2f), P(0.075f, 0.26f), P(0.08f, 0.31f), P(0.06f, 0.31f), P(0.045f, 0.2f) }, Paint.Steel(0x5A606C), 24);
                        m.Lathe(V(0.12f, 1.13f, 0.02f), new[] { P(0.055f, 0), P(0.06f, 0.03f), P(0.045f, 0.075f), P(0, 0.1f) }, brass, 22);
                        foreach (int s in Sides) m.Tube(new[] { V(s * 0.33f, 0.98f, 0), V(s * 0.38f, 0.85f, -0.01f), V(s * 0.38f, 0.3f, -0.01f), V(s * 0.3f, 0.12f, 0) }, 0.026f, 0.026f, brass, 12, 6).Cylinder(V(s * 0.38f, 0.52f, -0.01f), 0.036f, 0.036f, 0.05f, copper, 16);
                        m.Box(V(0, 0.0f, -0.01f), V(0.5f, 0.09f, 0.2f), Paint.Steel(0x5A606C), 0.02f);
                        for (int i = 0; i < 6; i++) m.Box(V(-0.17f + i * 0.068f, 0.0f, -0.108f), V(0.042f, 0.05f, 0.012f), Paint.Light(0xFF7A2A, 3), 0.006f);
                        Gauge(m, V(0.2f, 1.04f, -0.128f), 0.085f, brass);
                        m.At();
                    }));
                    AddGauge(g, V(0.2f, 1.04f, -0.134f), 0.085f);
                    g.Add(Once("Flywheel", m => { var rim = new Vector3[21]; for (int i = 0; i < 21; i++) rim[i] = R(i * 18, 0, 0) * V(0, 0, 0.16f); m.Tube(rim, 0.022f, 0.022f, Paint.Enamel(Red), 10, 2); for (int i = 0; i < 5; i++) m.Tube(new[] { Vector3.zero, R(i * 72, 0, 0) * V(0, 0, 0.155f) }, 0.013f, 0.013f, Paint.Enamel(Red), 8, 1); m.Cylinder(V(-0.03f, 0, 0), 0.035f, 0.035f, 0.06f, brass, 16, ToRight); }), V(0.44f, 0.62f, 0.02f), Gadget.Spin(Vector3.right, 200));
                    Bill(g, 0.88f, -0.075f);
                    break;
                case 4:
                    g.Add(Once("Calculator 4", m =>
                    {
                        // The official books in front, the others behind them, slightly richer.
                        Keys(m.At(V(0.16f, 0.09f, 0.14f), R(0, 0, -9)), Paint.Enamel(Red), Paint.Plain(Cream, 0.5f), gold, 99999, false, 0xFF6A5A);
                        Keys(m.At(), Paint.Enamel(Green), Paint.Plain(Cream, 0.5f), gold, 12, false);
                        m.Box(V(0, 0.45f, 0.005f), V(0.65f, 0.93f, 0.05f), gold, 0.02f);
                        // An abacus on top, for the numbers that must not touch electricity.
                        foreach (float y in new[] { 0.93f, 1.3f }) m.Box(V(-0.04f, y, -0.02f), V(0.66f, 0.045f, 0.07f), walnut, 0.012f);
                        foreach (int s in Sides) m.Box(V(-0.04f + s * 0.315f, 1.115f, -0.02f), V(0.04f, 0.37f, 0.07f), walnut, 0.012f);
                        for (int k = 0; k < 3; k++) m.Cylinder(V(-0.35f, 1.02f + k * 0.095f, -0.02f), 0.007f, 0.007f, 0.62f, steel, 8, ToRight);
                        for (int k = 0; k < 3; k++) for (int i = 0; i < 2 + k; i++) m.Ball(V(-0.29f + i * 0.066f, 1.02f + k * 0.095f, -0.02f), V(0.03f, 0.04f, 0.04f), Paint.Plain(new[] { Red, Gold, 0x3F8FD6 }[k], 0.7f), 2);
                    }));
                    for (int k = 0; k < 3; k++)
                    {
                        float y = 1.02f + k * 0.095f, phase = k * 1.7f;
                        g.Add(Once("Beads " + k, m => { for (int i = 0; i < 4 - k; i++) m.Ball(V(-i * 0.066f, 0, 0), V(0.03f, 0.04f, 0.04f), Paint.Plain(new[] { Red, Gold, 0x3F8FD6 }[k], 0.7f), 2); }), V(0.2f, y, -0.02f), (t, time, work) => t.localPosition = V(0.23f - (0.03f + 0.09f * work) * Mathf.Clamp01(Mathf.Sin(time * 5 + phase) * 2 + 0.5f), y, -0.02f));
                    }
                    break;
                case 5:
                    g.Add(Once("Calculator 5", m =>
                    {
                        Keys(m, Paint.Plain(0x2A1C16, 0.75f), Paint.Plain(0x5A3A2A, 0.7f), brass, 80085, true, 0xFF9A3C);
                        m.Box(V(0, 0.93f, 0), V(0.72f, 0.09f, 0.26f), walnut, 0.025f).Box(V(0, 0.01f, 0), V(0.72f, 0.07f, 0.24f), walnut, 0.025f);
                        foreach (int s in Sides) m.Box(V(s * 0.325f, 0.45f, 0), V(0.035f, 0.88f, 0.16f), brass, 0.01f);
                        for (int i = 0; i < 4; i++)
                        {
                            // Glowing numbers in glass. The glass is only its shiny edges.
                            float x = -0.24f + i * 0.16f;
                            m.Cylinder(V(x, 0.97f, -0.01f), 0.06f, 0.056f, 0.035f, dark, 20).Cylinder(V(x, 1.29f, -0.01f), 0.03f, 0.012f, 0.035f, brass, 14);
                            m.Cylinder(V(x, 1, 0.022f), 0.05f, 0.05f, 0.28f, Paint.Plain(0x241410, 0.9f), 20);
                            for (int k = 0; k < 5; k++) m.Box(V(x, 1.04f + k * 0.052f, -0.03f), V(0.09f, 0.003f, 0.003f), Paint.Light(0xFF7A2A, 0.8f), 0);
                            Digit(m, V(x, 1.145f, -0.04f), 0.17f, new[] { 1, 9, 8, 4 }[i], Paint.Light(0xFFA24A, 4));
                            foreach (int s in Sides) m.Tube(new[] { V(x + s * 0.055f, 1.01f, -0.02f), V(x + s * 0.057f, 1.2f, -0.02f), V(x + s * 0.03f, 1.29f, -0.02f) }, 0.004f, 0.004f, Paint.Light(0xBFD8E8, 0.5f), 6, 4);
                        }
                    }));
                    for (int i = 0; i < 2; i++)
                    {
                        // An arc jumps between two horns, slowly climbing.
                        int s = i == 0 ? -1 : 1;
                        g.Add(Once("Horn " + s, m => { m.Tube(new[] { V(0, 0, 0), V(s * 0.01f, 0.2f, 0), V(s * 0.09f, 0.42f, 0) }, 0.014f, 0.008f, copper, 9, 5).Ball(V(s * 0.09f, 0.42f, 0), 0.02f, copper, 2).Cylinder(V(0, -0.03f, 0), 0.04f, 0.03f, 0.05f, Paint.Plain(0xF1E9D6, 0.8f), 16); }), V(s * 0.05f, 0.99f, 0.09f));
                    }
                    g.Add(Once("Arc", m => m.Tube(new[] { V(-0.5f, 0, 0), V(-0.3f, 0.12f, 0.05f), V(-0.12f, -0.1f, 0), V(0.1f, 0.13f, -0.04f), V(0.3f, -0.08f, 0), V(0.5f, 0, 0) }, 0.05f, 0.05f, Paint.Light(0xBFA8FF, 5), 6, 1)), V(0, 1.1f, 0.09f), (t, time, work) =>
                    {
                        float up = Mathf.Repeat(time * 0.8f, 1);
                        t.localPosition = V(0, 1.03f + up * 0.37f, 0.09f);
                        t.localScale = V(0.1f + 0.18f * up * up, 0.12f + 0.1f * Mathf.Sin(time * 37), 0.12f) * (up < 0.93f ? 1 : 0.01f);
                    });
                    Bill(g, 0.9f, -0.1f);
                    break;
                case 6:
                    g.Add(Once("Calculator 6", m =>
                    {
                        Keys(m, Paint.Enamel(0xC22F38), Paint.Plain(White, 0.7f), gold, 777, false, 0xFFC24A);
                        // The arch with the lights, the reels in a window, and a tray for the winnings.
                        m.Box(V(0, 1.06f, 0), V(0.66f, 0.36f, 0.24f), Paint.Enamel(0xC22F38), 0.05f);
                        m.Lathe(V(0, 1.22f, 0.11f), new[] { P(0, 0), P(0.3f, 0), P(0.32f, 0.02f), P(0.32f, 0.2f), P(0.3f, 0.22f), P(0, 0.22f) }, Paint.Enamel(0xC22F38), 40, Front);
                        m.Slab(V(0, 1.34f, -0.125f), Models.Star5(0.13f, 0.06f), 0.04f, Paint.Light(0xFFC24A, 1.8f), 0.01f);
                        foreach (float y in new[] { 0.885f, 1.225f }) m.Box(V(0, y, -0.01f), V(0.7f, 0.035f, 0.26f), gold, 0.012f);
                        foreach (int s in Sides) m.Box(V(s * 0.335f, 1.06f, -0.01f), V(0.035f, 0.34f, 0.26f), gold, 0.012f);
                        m.Box(V(0, 1.055f, -0.105f), V(0.54f, 0.23f, 0.04f), dark, 0.01f);
                        m.Box(V(0, -0.01f, -0.08f), V(0.6f, 0.07f, 0.3f), gold, 0.02f);
                        for (int i = 0; i < 13; i++) m.Cylinder(V(-0.22f + i % 7 * 0.072f, 0.03f + i / 7 * 0.018f, -0.16f + i % 3 * 0.03f), 0.05f, 0.05f, 0.016f, gold, 20, R(i * 7 % 20 - 10, 0, i * 11 % 20 - 10), 0.003f);
                        m.Cylinder(V(0.33f, 0.95f, 0), 0.06f, 0.055f, 0.06f, gold, 20, ToRight);
                    }));
                    for (int i = 0; i < 3; i++)
                    {
                        float x = -0.17f + i * 0.17f, speed = 700 + i * 160;
                        int face = i;
                        g.Add(Once("Reel", m =>
                        {
                            m.Cylinder(V(-0.07f, 0, 0), 0.115f, 0.115f, 0.14f, Paint.Light(0xF6EEDC, 0.5f), 30, ToRight, 0.004f);
                            for (int k = 0; k < 6; k++)
                            {
                                Quaternion q = R(k * 60, 0, 0);
                                if (k % 2 == 0) Digit(m.At(default, q), V(0, 0, -0.117f), 0.075f, 7, Paint.Light(Red, 0.7f));
                                else m.At(default, q).Ball(V(0, 0, -0.112f), V(0.034f, 0.034f, 0.012f), Paint.Light(k == 3 ? 0xE8A030 : 0x3FA05A, 0.7f), 2);
                            }
                            m.At();
                        }), V(x, 1.055f, -0.04f), (t, time, work) => t.localRotation = R(-Mathf.Lerp(Mathf.Sin(time * 2 + face) * 4, Mathf.Repeat(time * speed, 360), work > 0.35f ? 1 : 0), 0, 0));
                    }
                    g.Add(Once("Lever", m => m.Tube(new[] { Vector3.zero, V(0.04f, 0.05f, 0), V(0.05f, 0.4f, 0) }, 0.02f, 0.016f, steel, 12, 5).Ball(V(0.05f, 0.44f, 0), 0.065f, Paint.Plain(Red, 0.85f), 3)), V(0.4f, 0.95f, 0), (t, time, work) => t.localRotation = R(-70 * work * Mathf.Clamp01(1.4f - Mathf.Repeat(time * 0.7f, 1.6f)), 0, 0));
                    for (int half = 0; half < 2; half++)
                    {
                        int which = half;
                        g.Add(Once("Bulbs " + half, m => { for (int i = which; i < 13; i += 2) { float a = -90 + i * 15; m.Ball(V(0, 1.22f, -0.115f) + R(0, 0, -a) * V(0, 0.27f, 0), 0.026f, Paint.Light(0xFFE09A, 3.4f), 2); } }), default, (t, time, work) => t.localScale = Vector3.one * (0.985f + 0.03f * (Mathf.Sin(time * 5 + which * Mathf.PI) > 0 ? 1 : 0)));
                    }
                    Bill(g, 0.86f, -0.14f);
                    break;
                case 7:
                    g.Add(Once("Calculator 7", m =>
                    {
                        Keys(m, Paint.Enamel(White), Paint.Plain(0x5FC8D8, 0.7f), gold, 0, false, 0x63F0FF);
                        m.Box(V(0, 0.45f, 0.005f), V(0.65f, 0.93f, 0.1f), gold, 0.04f);
                        // The island where the profits live.
                        m.Lathe(V(0, 0.9f, 0), new[] { P(0.1f, -0.03f), P(0.4f, 0), P(0.44f, 0.04f), P(0.43f, 0.07f), P(0, 0.07f) }, Paint.Ice(0x3FB8D8), 40);
                        m.Ball(V(0, 0.955f, 0), V(0.34f, 0.09f, 0.28f), Paint.Plain(0xF2D9A0, 0.15f), 4, 0.06f, 4);
                        m.Tube(new[] { V(-0.16f, 1, 0.02f), V(-0.13f, 1.2f, 0.02f), V(-0.05f, 1.4f, 0.01f) }, 0.034f, 0.022f, Paint.Bark(0x8A6A44).Scaled(4), 12, 5);
                        for (int i = 0; i < 4; i++) m.Lathe(V(-0.155f + i * 0.018f + i * i * 0.006f, 1.06f + i * 0.085f, 0.02f), new[] { P(0.03f, 0), P(0.041f - i * 0.003f, 0.02f), P(0.028f, 0.03f) }, Paint.Bark(0x8A6A44).Scaled(4), 12);
                        for (int i = 0; i < 3; i++) m.Ball(V(-0.05f, 1.38f, 0.01f) + R(0, i * 120, 0) * V(0, -0.01f, 0.035f), 0.028f, Paint.Plain(0x5A3A22, 0.5f), 2);
                        // Somebody has left a suitcase and an umbrella.
                        m.Cylinder(V(0.17f, 1.0f, -0.05f), 0.007f, 0.007f, 0.24f, steel, 8, R(0, 0, -10));
                        for (int i = 0; i < 8; i++) { Quaternion q = R(0, 0, -10) * R(0, i * 45, 0); Vector3 top = V(0.215f, 1.25f, -0.05f); m.Triangle(top, top + q * V(-0.054f, -0.05f, 0.13f), top + q * V(0.054f, -0.05f, 0.13f), Paint.Plain(i % 2 == 0 ? Red : White, 0.3f)); m.Triangle(top, top + q * V(0.054f, -0.052f, 0.13f), top + q * V(-0.054f, -0.052f, 0.13f), Paint.Plain(0x8A5A50, 0.3f)); }
                        m.Smooth();
                        m.Box(V(0.05f, 1.065f, -0.17f), V(0.12f, 0.08f, 0.045f), Paint.Plain(0x7A4A2B, 0.5f), 0.012f, R(0, 18, 0)).Box(V(0.052f, 1.065f, -0.194f), V(0.02f, 0.02f, 0.008f), gold, 0.002f, R(0, 18, 0));
                    }));
                    g.Add(Once("Palm leaves", m =>
                    {
                        for (int i = 0; i < 7; i++)
                        {
                            Quaternion q = R(0, i * 51.4f, 0);
                            for (int k = 0; k < 5; k++)
                            {
                                float a = k / 5f, b = (k + 1) / 5f, wa = 0.055f * Mathf.Sin(Mathf.PI * Mathf.Max(0.12f, a)), wb = 0.055f * Mathf.Sin(Mathf.PI * Mathf.Max(0.12f, Mathf.Min(0.97f, b)));
                                Vector3 pa = V(0, 0.09f * Mathf.Sin(a * 3) - 0.13f * a * a, a * 0.26f), pb = V(0, 0.09f * Mathf.Sin(b * 3) - 0.13f * b * b, b * 0.26f);
                                foreach (int s in Sides) { Vector3 oa = pa + V(s * wa, -0.02f, 0), ob = pb + V(s * wb, -0.02f, 0); Paint leaf = Paint.Plain(i % 2 == 0 ? 0x3E9A4C : 0x2F8443, 0.35f); if (s > 0) { m.Quad(q * pa, q * pb, q * ob, q * oa, leaf); m.Quad(q * oa, q * ob, q * pb, q * pa, leaf); } else { m.Quad(q * oa, q * ob, q * pb, q * pa, leaf); m.Quad(q * pa, q * pb, q * ob, q * oa, leaf); } }
                            }
                        }
                        m.Smooth();
                    }), V(-0.05f, 1.4f, 0.01f), Gadget.Sway(V(0.4f, 0, 1), 7, 2.2f));
                    g.Add(Once("Dish", m => { m.Lathe(default, new[] { P(0.02f, 0), P(0.09f, 0.018f), P(0.14f, 0.055f), P(0.143f, 0.058f), P(0.138f, 0.062f), P(0.088f, 0.028f), P(0, 0.012f) }, Paint.Enamel(0xD8DCE6), 28, R(-60, 0, 0)); Vector3 up = R(-60, 0, 0) * Vector3.up; m.Tube(new[] { up * 0.01f, up * 0.12f }, 0.006f, 0.006f, steel, 8, 1).Ball(up * 0.125f, 0.018f, Paint.Light(0xFF5A3C, 3), 2).Cylinder(V(0, -0.1f, 0), 0.03f, 0.014f, 0.11f, steel, 14); }), V(0.12f, 1.15f, 0.13f), Gadget.Sway(Vector3.up, 60, 0.9f));
                    break;
                default:
                    Rack(g);
                    break;
            }
        }

        /// <summary>The last word in accounting: a computer room in a rack, and on its roof the one who does the work.</summary>
        static void Rack(Gadget g)
        {
            Paint gold = Paint.Steel(Gold), steel = Paint.Steel(0xC9CFD9), dark = Paint.Plain(0x2C303B, 0.5f), wood = Paint.Wood(0x8A5E3F);
            g.Add(Once("Calculator 8", m =>
            {
                Keys(m, dark, Paint.Plain(0x5A6272, 0.6f), Paint.Plain(Orange, 0.6f), 88888, false, 0x63F0FF);
                m.Box(V(0, 0.75f, 0.17f), V(0.78f, 1.5f, 0.3f), dark, 0.025f);
                foreach (int s in Sides)
                {
                    m.Box(V(s * 0.375f, 0.75f, 0), V(0.04f, 1.5f, 0.05f), steel, 0.01f);
                    // Cables that nobody dares to pull.
                    for (int i = 0; i < 3; i++) m.Tube(new[] { V(s * 0.36f, 1.42f - i * 0.12f, 0.02f), V(s * (0.45f + i * 0.02f), 1.2f - i * 0.1f, 0.03f), V(s * (0.44f + i * 0.025f), 0.7f, 0.02f), V(s * 0.36f, 0.3f - i * 0.08f, 0) }, 0.016f, 0.016f, Paint.Plain(new[] { 0x3F8FD6, Red, 0xF0B62E }[i], 0.5f), 8, 6);
                }
                for (int k = 0; k < 5; k++)
                {
                    float y = 0.97f + k * 0.115f;
                    m.Box(V(0, y, 0), V(0.7f, 0.1f, 0.06f), Paint.Enamel(0x3A4152), 0.012f);
                    foreach (int s in Sides) m.Box(V(s * 0.31f, y, -0.035f), V(0.014f, 0.06f, 0.02f), steel, 0.005f);
                    for (int i = 0; i < 6; i++) m.Box(V(-0.06f + i * 0.026f, y, -0.031f), V(0.012f, 0.066f, 0.006f), Paint.Plain(0x14161C), 0.002f);
                }
                // The office: desk, chair, mug, a pile of work and a very small window with no view.
                m.Box(V(0, 1.515f, 0.12f), V(0.84f, 0.035f, 0.44f), gold, 0.012f);
                m.Box(V(-0.02f, 1.69f, 0.08f), V(0.42f, 0.025f, 0.22f), wood, 0.008f);
                foreach (int s in Sides) m.Box(V(-0.02f + s * 0.18f, 1.61f, 0.08f), V(0.03f, 0.15f, 0.18f), wood, 0.008f);
                m.Box(V(0.33f, 1.6f, 0.09f), V(0.11f, 0.02f, 0.11f), Paint.Plaid(Red), 0.008f).Box(V(0.38f, 1.68f, 0.09f), V(0.018f, 0.17f, 0.11f), Paint.Plaid(Red), 0.008f, R(0, 0, -8)).Cylinder(V(0.33f, 1.53f, 0.09f), 0.03f, 0.012f, 0.07f, steel, 12);
                for (int i = 0; i < 7; i++) m.Box(V(0.1f, 1.71f + i * 0.013f, 0.09f), V(0.1f, 0.011f, 0.13f), Paint.Plain(i % 3 == 1 ? 0xF4D9C0 : 0xF7F4EA, 0.1f), 0.001f, R(0, i * 23 % 17 - 8, 0));
                m.Lathe(V(-0.02f, 1.702f, 0.02f), new[] { P(0, 0), P(0.022f, 0), P(0.024f, 0.045f), P(0.02f, 0.045f), P(0.019f, 0.036f), P(0, 0.036f) }, Paint.Plain(Red, 0.7f), 16);
                m.Box(V(0.02f, 1.6f, -0.036f), V(0.2f, 0.06f, 0.006f), Paint.Plain(Teal), 0.002f);
            }));
            for (int k = 0; k < 5; k++)
            {
                float y = 0.97f + k * 0.115f, speed = 3 + k * 1.3f;
                int row = k;
                g.Add(Once("Lights " + k, m => { for (int i = 0; i < 6; i++) m.Box(V(-0.265f + i % 3 * 0.034f, (i / 3 - 0.5f) * 0.036f, 0), V(0.02f, 0.018f, 0.01f), Paint.Light(new[] { 0x5FFF9A, 0x5FFF9A, 0x63B8FF, 0xFFC24A }[(i + row) % 4], 2.8f), 0.003f); }), V(0, y, -0.034f), (t, time, work) => t.localPosition = V(0, y, Mathf.Sin(time * speed) > -0.5f ? -0.034f : -0.02f));
            }
            foreach (int s in new[] { 0, 1 })
                g.Add(Once("Rack fan", m => { m.Cylinder(V(0, 0, 0.012f), 0.02f, 0.017f, 0.02f, gold, 14, Front); for (int i = 0; i < 7; i++) m.Box(R(0, 0, i * 51.4f) * V(0, 0.028f, 0), V(0.016f, 0.036f, 0.003f), steel, 0.001f, R(0, 0, i * 51.4f) * R(0, 38, 0)); }), V(0.17f + s * 0.09f, 1.2f, -0.034f), Gadget.Spin(Vector3.forward, 700));
            Transform lamp = Kit.Group("Desk lamp", g.Root, V(-0.17f, 1.7f, 0.1f));
            lamp.localScale = Vector3.one * 1.25f;
            g.Add(Once("Desk lamp", m =>
            {
                m.Cylinder(Vector3.zero, 0.045f, 0.04f, 0.014f, Paint.Enamel(Red), 18).Tube(new[] { V(0, 0.01f, 0), V(-0.04f, 0.09f, 0), V(0.02f, 0.18f, 0) }, 0.007f, 0.007f, Paint.Enamel(Red), 8, 1);
                m.Lathe(V(0.07f, 0.13f, 0), new[] { P(0.055f, 0), P(0.05f, 0.012f), P(0.022f, 0.06f), P(0.012f, 0.075f), P(0, 0.077f) }, Paint.Enamel(Red), 20, R(0, 0, 28)).Ball(V(0.066f, 0.133f, 0), 0.026f, Paint.Light(0xFFD890, 6), 2);
            }), default, Gadget.Sway(Vector3.up, 5, 1.1f), lamp);
            Bill(g, 0.86f, -0.1f);
        }

        // ---- Pre-Rolled Funding ----

        /// <summary>The snowball itself, 0.1 across at tier 0, as it lies in the hands. The richer the round, the odder the animal.</summary>
        public static Gadget Snowball(int tier, Transform parent)
        {
            tier = Mathf.Min(tier, Highest(Upgrade.StartSize));
            var g = new Gadget("Tiny snowball", parent);
            if (tier <= 0) { g.Add(Once("Tiny snowball", m => m.Ball(Vector3.zero, 0.05f, Paint.Snow(), 4, 0.05f, 3))); return g; }
            if (tier == 1)
            {
                g.Add(Once("Inflated snowball", m =>
                {
                    m.Ball(Vector3.zero, V(0.062f, 0.058f, 0.062f), Paint.Snow(), 5, 0.035f, 2.5f);
                    // Seams, a patch and the valve.
                    for (int i = 0; i < 3; i++) { var ring = new Vector3[25]; for (int k = 0; k < 25; k++) ring[k] = R(0, i * 60, 0) * R(k * 15, 0, 0) * V(0, 0, 0.0625f); m.Tube(ring, 0.0016f, 0.0016f, Paint.Plain(0x9FB2CC, 0.4f), 5, 1); }
                    m.Box(V(0.02f, 0.012f, -0.0565f), V(0.026f, 0.022f, 0.004f), Paint.Plain(0xE9A98A, 0.3f), 0.003f, R(-10, -20, 12));
                    foreach (int s in Sides) m.Box(V(0.02f + s * 0.006f, 0.012f, -0.0592f + s * -0.0019f), V(0.0015f, 0.03f, 0.002f), Paint.Plain(0x7A3A2A), 0, R(-10, -20, 12));
                    m.Cylinder(V(-0.02f, 0.046f, 0), 0.0085f, 0.006f, 0.022f, Paint.Steel(Gold), 14, R(0, 0, 22)).Cylinder(V(-0.0265f, 0.063f, 0), 0.0055f, 0.0055f, 0.008f, Paint.Plain(Red, 0.6f), 12, R(0, 0, 22));
                }));
                return g;
            }
            g.Add(Once("Unicorn", m =>
            {
                m.Ball(Vector3.zero, 0.066f, Paint.Snow(0xF6F2FA), 5, 0.03f, 3);
                // The horn: a cream cone with a golden thread.
                m.Lathe(V(0, 0.058f, -0.022f), new[] { P(0.014f, 0), P(0.0105f, 0.03f), P(0.006f, 0.06f), P(0.0015f, 0.088f), P(0, 0.09f) }, Paint.Plain(0xFFF3D6, 0.7f), 18, R(-18, 0, 0));
                var thread = new Vector3[33];
                for (int i = 0; i < 33; i++) { float t = i / 32f; thread[i] = V(0, 0.058f, -0.022f) + R(-18, 0, 0) * (R(0, i * 45, 0) * V(0, t * 0.084f, Mathf.Lerp(0.0145f, 0.002f, t))); }
                m.Tube(thread, 0.0022f, 0.0012f, Paint.Light(0xFFC24A, 1.6f), 6, 2);
                foreach (int s in Sides)
                {
                    m.Lathe(V(s * 0.034f, 0.05f, -0.01f), new[] { P(0.004f, 0), P(0.0115f, 0.012f), P(0.007f, 0.028f), P(0, 0.036f) }, Paint.Snow(0xF6F2FA), 12, R(-8, 0, s * -28));
                    // Eyes closed: it knows what it is worth.
                    m.Tube(new[] { V(s * 0.031f, 0.014f, -0.0585f), V(s * 0.0225f, 0.0085f, -0.0628f), V(s * 0.014f, 0.014f, -0.064f) }, 0.002f, 0.002f, Paint.Plain(Dark), 6, 4);
                    m.Ball(V(s * 0.034f, -0.002f, -0.056f), V(0.0085f, 0.0055f, 0.0035f), Paint.Plain(0xF2A0B4), 2, 0, 1, R(0, s * -30, 0));
                }
                for (int i = 0; i < 9; i++)
                {
                    float a = -10 + i * 20;
                    Vector3 at = R(a, 0, 0) * V(0, 0.064f, 0);
                    int colour = new[] { 0xF27A9A, 0xF7B65A, 0xF5E06A, 0x7ED68A, 0x6AB8F2, 0xA98AF0 }[i % 6];
                    foreach (int s in Sides) m.Tube(new[] { at, at + R(a, 0, 0) * V(s * 0.012f, 0.02f, 0.006f), at + R(a, 0, 0) * V(s * 0.026f, 0.008f, 0.012f) }, 0.0088f, 0.003f, Paint.Plain(colour, 0.5f), 8, 4);
                }
            }));
            return g;
        }

        static void Funding(Gadget g, int tier)
        {
            Paint gold = Paint.Steel(Gold);
            if (tier == 1)
            {
                g.Add(Once("Funding 1", m =>
                {
                    Paint wood = Paint.Wood(0xB07A48);
                    m.Box(V(0, 0.04f, 0), V(0.94f, 0.06f, 0.86f), wood, 0.012f);
                    for (int k = 0; k < 2; k++)
                        foreach (int s in Sides) m.Box(V(s * 0.45f, 0.14f + k * 0.15f, 0), V(0.035f, 0.13f, 0.86f), wood, 0.01f).Box(V(0, 0.14f + k * 0.15f, s * 0.42f), V(0.94f, 0.13f, 0.035f), wood, 0.01f);
                    foreach (int x in Sides) foreach (int z in Sides) m.Box(V(x * 0.46f, 0.19f, z * 0.43f), V(0.07f, 0.36f, 0.07f), Paint.Enamel(Teal), 0.014f);
                    m.Box(V(0, 0.22f, -0.444f), V(0.46f, 0.16f, 0.012f), Paint.Plain(Red, 0.4f), 0.003f);
                    for (int i = 0; i < 3; i++) m.Box(V(-0.12f + i * 0.12f, 0.22f, -0.455f), V(0.045f, 0.05f + i * 0.03f, 0.008f), Paint.Plain(White, 0.4f), 0.002f);
                    // A bottle of second round, connected to the first.
                    m.Lathe(V(0.6f, 0, -0.1f), new[] { P(0, 0), P(0.12f, 0.01f), P(0.13f, 0.03f), P(0.13f, 0.5f), P(0.08f, 0.6f), P(0.04f, 0.62f), P(0.04f, 0.68f), P(0, 0.68f) }, Paint.Enamel(Orange), 26);
                    m.Cylinder(V(0.6f, 0.2f, -0.1f), 0.133f, 0.133f, 0.08f, Paint.Plain(White), 26, null, 0.003f);
                    m.Tube(new[] { V(0.6f, 0.66f, -0.1f), V(0.58f, 0.85f, -0.1f), V(0.35f, 1.02f, -0.05f), V(0.12f, 1.05f, 0), V(0.02f, 0.93f, 0) }, 0.026f, 0.026f, Paint.Plain(Dark, 0.4f), 10, 6);
                    Gauge(m, V(0.6f, 0.4f, -0.236f), 0.085f, gold);
                }));
                AddGauge(g, V(0.6f, 0.4f, -0.243f), 0.085f);
            }
            else
            {
                g.Add(Once("Funding 2", m =>
                {
                    // On a pedestal, behind a rope. One does not touch a valuation.
                    Paint marble = Paint.Plain(0xF1EDE8, 0.8f), velvet = Paint.Plain(0x7A1E34, 0.2f);
                    m.Box(V(0, 0.05f, 0), V(0.96f, 0.1f, 0.96f), marble, 0.025f).Box(V(0, 0.125f, 0), V(0.8f, 0.06f, 0.8f), gold, 0.02f);
                    m.Lathe(V(0, 0.15f, 0), new[] { P(0.32f, 0), P(0.27f, 0.05f), P(0.25f, 0.14f), P(0.28f, 0.2f), P(0.35f, 0.24f), P(0.35f, 0.28f), P(0, 0.28f) }, marble, 40);
                    m.Ball(V(0, 0.45f, 0), V(0.33f, 0.09f, 0.33f), velvet, 4);
                    for (int i = 0; i < 4; i++) { Vector3 at = R(0, i * 90 + 45, 0) * V(0, 0.44f, 0.36f); m.Ball(at, 0.035f, gold, 2).Tube(new[] { at, at + V(0, -0.07f, 0) + R(0, i * 90 + 45, 0) * V(0, 0, 0.02f) }, 0.018f, 0.03f, gold, 8, 1); }
                    m.Box(V(0, 0.27f, -0.27f), V(0.3f, 0.09f, 0.02f), gold, 0.006f);
                    for (int i = 0; i < 9; i++) m.Lathe(V(-0.112f + i * 0.028f, 0.27f, -0.281f), new[] { P(0.0055f, 0), P(0.01f, 0), P(0.01f, 0.004f), P(0.0055f, 0.004f), P(0.0055f, 0) }, Paint.Plain(Dark), 12, Front);
                    foreach (int s in Sides) { m.Cylinder(V(s * 0.42f, 0.1f, -0.42f), 0.05f, 0.045f, 0.03f, gold, 18).Cylinder(V(s * 0.42f, 0.12f, -0.42f), 0.018f, 0.018f, 0.26f, gold, 12).Ball(V(s * 0.42f, 0.4f, -0.42f), 0.034f, gold, 2); }
                    m.Tube(new[] { V(-0.42f, 0.35f, -0.42f), V(0, 0.2f, -0.45f), V(0.42f, 0.35f, -0.42f) }, 0.024f, 0.024f, velvet, 10, 8);
                }));
            }
            Gadget ball = Snowball(tier, g.Root);
            ball.Root.localPosition = V(0, tier == 1 ? 0.55f : 0.78f, 0);
            ball.Root.localScale = Vector3.one * (tier == 1 ? 6.2f : 5.2f);
        }

        // ---- Mandatory Espresso ----

        static void Espresso(Gadget g, int tier)
        {
            Paint gold = Paint.Steel(Gold), coffee = Paint.Plain(0x3A1F12, 0.85f), copper = Paint.Steel(Copper);
            if (tier == 1)
            {
                g.Add(Once("Espresso 1", m =>
                {
                    // Two storeys: the second cup stands on the first.
                    Paint china = Paint.Plain(0xF4EFE4, 0.8f), red = Paint.Plain(Red, 0.8f);
                    for (int k = 0; k < 2; k++)
                    {
                        float y = k * 0.4f, s = 1 - k * 0.12f;
                        Paint shell = k == 0 ? red : china;
                        m.Lathe(V(0, y, 0), new[] { P(0, 0), P(0.13f * s, 0), P(0.15f * s, 0.02f), P(0.22f * s, 0.12f), P(0.27f * s, 0.3f), P(0.285f * s, 0.4f), P(0.275f * s, 0.41f), P(0.26f * s, 0.39f), P(0.24f * s, 0.3f), P(0, 0.3f) }, shell, 40);
                        m.Lathe(V(0, y + 0.18f, 0), new[] { P(0.244f * s, 0), P(0.268f * s, 0.07f), P(0.271f * s, 0.075f), P(0.247f * s, 0.005f) }, k == 0 ? china : red, 40);
                        m.Tube(new[] { V(0.25f * s, y + 0.34f, 0), V(0.42f * s, y + 0.34f, 0), V(0.42f * s, y + 0.15f, 0), V(0.21f * s, y + 0.13f, 0) }, 0.034f, 0.03f, shell, 12, 6);
                        m.Cylinder(V(0, y + 0.33f, 0), 0.244f * s, 0.25f * s, 0.05f, coffee, 40, null, 0);
                    }
                    m.Lathe(V(0, 0.781f, 0), new[] { P(0.15f, 0), P(0.215f, 0.002f) }, Paint.Plain(0xB57A3E, 0.5f), 40);
                    // A spring straw reaches the lower floor.
                    m.Tube(new[] { V(-0.08f, 0.72f, 0.03f), V(-0.12f, 1.02f, 0.03f), V(-0.16f, 1.12f, 0.02f), V(-0.29f, 1.18f, 0) }, 0.021f, 0.021f, Paint.Plain(Teal, 0.6f), 10, 5);
                    for (int i = 0; i < 4; i++) m.Lathe(V(-0.125f - i * 0.005f, 1.02f + i * 0.02f, 0.03f), new[] { P(0.02f, 0), P(0.03f, 0.007f), P(0.02f, 0.014f) }, Paint.Plain(Orange, 0.6f), 12);
                }));
                return;
            }
            g.Add(Once("Espresso 2", m =>
            {
                // A whole coffee machine with a handle, to drink out of.
                m.Lathe(default, new[] { P(0, 0), P(0.24f, 0), P(0.28f, 0.03f), P(0.28f, 0.1f), P(0.24f, 0.12f) }, Paint.Plain(Dark, 0.5f), 40);
                m.Lathe(V(0, 0.11f, 0), new[] { P(0.24f, 0), P(0.255f, 0.02f), P(0.255f, 0.5f), P(0.24f, 0.53f) }, copper, 40);
                foreach (float y in new[] { 0.16f, 0.58f }) { m.Cylinder(V(0, y, 0), 0.265f, 0.265f, 0.045f, gold, 40, null, 0.012f); Rivets(m, V(0, y + 0.022f, 0), 0.266f, 18, 0.011f, gold); }
                m.Lathe(V(0, 0.63f, 0), new[] { P(0.25f, 0), P(0.275f, 0.01f), P(0.285f, 0.08f), P(0.27f, 0.09f), P(0.24f, 0.05f), P(0, 0.05f) }, gold, 40);
                m.Cylinder(V(0, 0.665f, 0), 0.245f, 0.25f, 0.03f, coffee, 40, null, 0).Lathe(V(0, 0.696f, 0), new[] { P(0.17f, 0), P(0.247f, 0.002f) }, Paint.Plain(0xB57A3E, 0.5f), 40);
                m.Tube(new[] { V(0.24f, 0.6f, 0), V(0.46f, 0.62f, 0), V(0.47f, 0.24f, 0), V(0.24f, 0.2f, 0) }, 0.045f, 0.045f, Paint.Plain(0x4A2B1A, 0.6f), 14, 7);
                // The brewing dome behind it, with an eagle that has had five.
                m.Lathe(V(-0.02f, 0.62f, 0.2f), new[] { P(0.13f, -0.35f), P(0.14f, 0.1f), P(0.15f, 0.36f), P(0.12f, 0.47f), P(0.05f, 0.52f), P(0, 0.53f) }, copper, 34);
                m.Cylinder(V(-0.02f, 0.94f, 0.2f), 0.158f, 0.158f, 0.035f, gold, 34, null, 0.01f);
                Vector3 bird = V(-0.02f, 1.18f, 0.2f);
                m.Ball(bird + V(0, 0.05f, 0), V(0.035f, 0.06f, 0.035f), gold, 3).Ball(bird + V(0, 0.13f, -0.015f), 0.028f, gold, 2).Cylinder(bird + V(0, 0.128f, -0.035f), 0.011f, 0.002f, 0.03f, Paint.Enamel(Orange), 10, Front);
                foreach (int s in Sides) { m.Slab(bird + V(0, 0.06f, 0.01f), s > 0 ? new[] { P(0.02f, -0.03f), P(0.03f, 0.03f), P(0.17f, 0.12f), P(0.13f, 0.02f) } : new[] { P(-0.02f, -0.03f), P(-0.13f, 0.02f), P(-0.17f, 0.12f), P(-0.03f, 0.03f) }, 0.016f, gold, 0.004f); m.Ball(bird + V(s * 0.013f, 0.138f, -0.038f), 0.008f, Paint.Light(0xFFFFFF, 1), 1); }
                Gauge(m, V(0, 0.38f, -0.262f), 0.11f, gold);
                // Pipes, a tap with a steam nozzle and a small red button for the brave.
                m.Tube(new[] { V(-0.24f, 0.55f, 0.02f), V(-0.36f, 0.58f, 0), V(-0.38f, 0.42f, -0.03f), V(-0.37f, 0.27f, -0.05f) }, 0.019f, 0.013f, gold, 10, 6);
                m.Cylinder(V(0, 0.235f, -0.255f), 0.034f, 0.034f, 0.016f, gold, 18, Front).Ball(V(0, 0.235f, -0.272f), V(0.025f, 0.025f, 0.013f), Paint.Light(0xFF4A2A, 2), 2);
            }));
            AddGauge(g, V(0, 0.38f, -0.27f), 0.11f, 30);
        }

        // ---- Snow Retention Policy ----

        static void Retention(Gadget g, int tier)
        {
            Paint tape = Paint.Plain(0xD9B45B, 0.7f), steel = Paint.Steel(0xB9C0CC), gold = Paint.Steel(Gold), dark = Paint.Plain(Dark, 0.45f);
            g.Add(Once("Retention " + tier, m =>
            {
                m.Ball(V(0, 0.42f, 0), 0.37f, Paint.Snow().Scaled(2), 5, 0.05f, 3);
                if (tier == 1)
                {
                    // Wound up like a parcel that has been returned twice.
                    for (int i = 0; i < 4; i++)
                    {
                        Quaternion q = R(18 + i * 23, i * 53, i * 41);
                        m.Lathe(V(0, 0.42f, 0) + q * V(0, -0.045f, 0), new[] { P(0.36f, 0), P(0.386f, 0.004f), P(0.392f, 0.045f), P(0.386f, 0.086f), P(0.36f, 0.09f) }, i % 2 == 0 ? tape : Paint.Plain(0xC7CDD8, 0.8f), 44, q);
                    }
                    // The roll sits on top like a hat, with one end that found nothing to hold on to.
                    Paint duct = Paint.Steel(0xAEB6C4);
                    m.At(V(-0.07f, 0.76f, 0.02f), R(8, 0, 17));
                    m.Lathe(default, new[] { P(0.12f, 0), P(0.225f, 0), P(0.232f, 0.012f), P(0.232f, 0.138f), P(0.225f, 0.15f), P(0.12f, 0.15f), P(0.12f, 0) }, duct, 44);
                    m.Lathe(V(0, -0.004f, 0), new[] { P(0.1f, 0), P(0.122f, 0), P(0.122f, 0.158f), P(0.1f, 0.158f), P(0.1f, 0) }, Paint.Plain(0xB98B5A), 40);
                    for (int i = 0; i < 7; i++) m.Box(V(0.2f + i * 0.034f, 0.075f + 0.0035f * i * i, -0.125f - 0.0025f * i * i), V(0.04f, 0.14f, 0.008f), duct, 0.002f, R(0, 6 + i * 5, i * 11));
                    m.At();
                    // Two plasters, where it hurt.
                    foreach (int s in Sides) m.Box(V(0.06f, 0.43f, -0.392f), V(0.25f, 0.075f, 0.014f), Paint.Plain(0xE9A98A, 0.3f), 0.006f, R(0, -8, s * 38)).Box(V(0.06f, 0.43f, -0.4f), V(0.075f, 0.055f, 0.01f), Paint.Plain(0xF4D9C0, 0.2f), 0.004f, R(0, -8, s * 38));
                }
                else if (tier == 2)
                {
                    // Glue, by the bucket.
                    Paint glue = Paint.Plain(0xF0C23A, 0.95f);
                    m.Ball(V(0, 0.56f, 0), V(0.365f, 0.265f, 0.365f), glue, 5, 0.03f, 3);
                    for (int i = 0; i < 9; i++)
                    {
                        Vector3 way = R(0, i * 40 + i % 2 * 9, 0) * Vector3.back;
                        float low = 0.36f - i * 37 % 5 * 0.05f;
                        m.Tube(new[] { V(0, 0.58f, 0) + way * 0.34f, V(0, 0.46f, 0) + way * 0.385f, V(0, low, 0) + way * 0.375f }, 0.055f, 0.034f, glue, 10, 4).Ball(V(0, low - 0.01f, 0) + way * 0.375f, V(0.042f, 0.052f, 0.042f), glue, 2);
                    }
                    m.At(V(0.12f, 0.83f, -0.06f), R(-24, 8, -34));
                    m.Lathe(default, new[] { P(0, 0), P(0.13f, 0), P(0.14f, 0.01f), P(0.155f, 0.26f), P(0.165f, 0.27f), P(0.16f, 0.285f), P(0.14f, 0.27f), P(0.13f, 0.03f), P(0, 0.03f) }, steel, 34);
                    m.Cylinder(V(0, 0.07f, 0), 0.151f, 0.156f, 0.13f, Paint.Enamel(Teal), 34, null, 0.004f).Ball(V(0, 0.135f, -0.152f), V(0.05f, 0.05f, 0.01f), Paint.Plain(White), 2);
                    for (int i = 0; i < 3; i++) m.Box(V(0, 0.135f, -0.163f), V(0.07f, 0.009f, 0.004f), Paint.Plain(0x3F8FD6), 0, R(0, 0, i * 60));
                    m.Tube(new[] { V(-0.155f, 0.24f, 0), V(-0.13f, 0.36f, -0.07f), V(0, 0.42f, -0.1f), V(0.13f, 0.36f, -0.07f), V(0.155f, 0.24f, 0) }, 0.009f, 0.009f, dark, 7, 5);
                    m.At();
                    // Things that came too close.
                    m.Box(V(-0.3f, 0.5f, -0.24f), V(0.16f, 0.11f, 0.007f), Paint.Plain(White, 0.2f), 0.001f, R(10, 50, 24)).Tube(new[] { V(-0.2f, 0.62f, -0.31f), V(-0.31f, 0.83f, -0.35f) }, 0.016f, 0.016f, Paint.Plain(0xE9A63B, 0.5f), 8, 1);
                    m.Lathe(V(-0.31f, 0.83f, -0.35f), new[] { P(0.016f, 0), P(0, 0.05f) }, Paint.Plain(0xE8C9A0), 8, R(-10, 0, 27));
                }
                else
                {
                    // Chained up, locked, sealed and signed.
                    foreach (int turn in new[] { 0, 1 })
                    {
                        Quaternion q = turn == 0 ? R(0, 0, 38) : R(0, 0, -38);
                        for (int i = 0; i < 20; i++)
                        {
                            Quaternion a = q * R(0, i * 18, 0);
                            var link = new Vector3[13];
                            for (int k = 0; k < 13; k++) { float b = k * Mathf.PI / 6; Vector3 flat = V(Mathf.Cos(b) * 0.076f, Mathf.Sin(b) * 0.042f, 0); link[k] = V(0, 0.42f, 0) + a * (V(0, 0, -0.4f) + R(i % 2 * 90, 0, 0) * flat); }
                            m.Tube(link, 0.016f, 0.016f, i % 5 == 0 ? gold : steel, 7, 1);
                        }
                    }
                    m.Box(V(0, 0.36f, -0.46f), V(0.27f, 0.23f, 0.11f), gold, 0.035f);
                    m.Tube(new[] { V(-0.085f, 0.46f, -0.46f), V(-0.085f, 0.58f, -0.46f), V(0, 0.66f, -0.46f), V(0.085f, 0.58f, -0.46f), V(0.085f, 0.46f, -0.46f) }, 0.026f, 0.026f, steel, 12, 5);
                    m.Cylinder(V(0, 0.38f, -0.512f), 0.028f, 0.028f, 0.01f, dark, 16, Front).Box(V(0, 0.335f, -0.516f), V(0.018f, 0.07f, 0.008f), dark, 0.002f);
                    // The contract is rolled up on top. All pages say the same.
                    m.At(V(0.03f, 0.86f, -0.05f), R(12, 20, 4));
                    m.Cylinder(V(-0.26f, 0, 0), 0.075f, 0.075f, 0.52f, Paint.Plain(0xF4EBD2, 0.2f), 28, ToRight, 0.01f).Cylinder(V(-0.272f, 0, 0), 0.045f, 0.045f, 0.544f, Paint.Plain(0xE0D2AE, 0.2f), 20, ToRight);
                    m.Cylinder(V(-0.03f, 0, 0), 0.079f, 0.079f, 0.06f, Paint.Plain(Red, 0.7f), 28, ToRight, 0.003f);
                    foreach (int s in Sides) m.Box(V(s * 0.035f, -0.085f, -0.085f), V(0.045f, 0.16f, 0.006f), Paint.Plain(Red, 0.7f), 0.001f, R(-14, 0, s * 14));
                    m.Lathe(V(0, 0, -0.075f), new[] { P(0.062f, 0), P(0.068f, 0.008f), P(0.058f, 0.02f), P(0.045f, 0.014f), P(0, 0.014f) }, Paint.Plain(0x8A1622, 0.85f), 20, Front).Slab(V(0, 0, -0.093f), Models.Star5(0.035f, 0.015f), 0.006f, Paint.Plain(0xC22F38, 0.8f), 0.001f);
                    m.At();
                }
            }));
        }

        // ---- Fire Safety Training ----

        static void Extinguisher(Gadget g, int tier)
        {
            Paint red = Paint.Enamel(0xC22F38), black = Paint.Plain(0x2A2D36, 0.4f), steel = Paint.Steel(0xB9C0CC), gold = Paint.Steel(Gold), cream = Paint.Plain(0xF1E9D6, 0.6f);
            g.Add(Once("Extinguisher " + tier, m =>
            {
                float wide = tier == 1 ? 0.15f : 0.17f;
                foreach (int s in Sides)
                {
                    float x = s * wide, r = tier == 1 ? 0.145f : 0.165f;
                    m.Lathe(V(x, 0, 0), new[] { P(0, 0.02f), P(r * 0.86f, 0.02f), P(r, 0.05f), P(r, 0.6f), P(r * 0.86f, 0.69f), P(r * 0.4f, 0.74f), P(r * 0.35f, 0.8f) }, tier == 1 ? red : s < 0 ? red : Paint.Enamel(White), 32);
                    m.Lathe(V(x, 0.24f, 0), new[] { P(r + 0.001f, 0), P(r + 0.006f, 0.01f), P(r + 0.006f, 0.2f), P(r + 0.001f, 0.21f) }, tier == 1 ? cream : gold, 32);
                }
                foreach (float y in new[] { 0.14f, 0.53f }) m.Box(V(0, y, 0), V(wide * 2 + 0.33f, 0.05f, 0.12f), tier == 1 ? steel : gold, 0.02f);
                // One valve for both, or the other way round.
                m.Tube(new[] { V(-wide, 0.78f, 0), V(-wide * 0.8f, 0.86f, 0), V(0, 0.88f, 0), V(wide * 0.8f, 0.86f, 0), V(wide, 0.78f, 0) }, 0.034f, 0.034f, steel, 12, 5).Cylinder(V(0, 0.82f, 0), 0.055f, 0.055f, 0.1f, gold, 20);
                Gauge(m, V(0, 0.86f, -0.06f), 0.062f, gold);
                m.Tube(new[] { V(0.02f, 0.93f, 0), V(-0.12f, 0.96f, 0), V(-0.24f, 0.93f, 0) }, 0.022f, 0.018f, black, 10).Tube(new[] { V(0.02f, 0.96f, 0), V(-0.11f, 1.05f, 0), V(-0.23f, 1.05f, 0) }, 0.022f, 0.018f, red, 10);
                m.Tube(new[] { V(0.05f, 0.9f, 0), V(0.3f, 0.97f, 0), V(0.4f, 0.8f, 0), V(0.4f, 0.5f, -0.02f), V(0.37f, 0.36f, -0.03f) }, 0.027f, 0.027f, black, 11, 6);
                m.Lathe(V(0.37f, 0.36f, -0.03f), new[] { P(0.03f, 0), P(0.045f, -0.05f), P(0.1f, -0.25f), P(0.08f, -0.24f) }, tier == 1 ? black : gold, 22);
                if (tier == 1)
                {
                    // Instructions: a flame, crossed out. That is all of them.
                    m.Lathe(V(-wide, 0.345f, -0.152f), new[] { P(0.052f, 0), P(0.066f, 0), P(0.066f, 0.006f), P(0.052f, 0.006f), P(0.052f, 0) }, Paint.Plain(Red), 26, Front).Ball(V(-wide, 0.335f, -0.151f), V(0.022f, 0.033f, 0.006f), Paint.Plain(Orange), 2).Box(V(-wide, 0.345f, -0.161f), V(0.012f, 0.115f, 0.004f), Paint.Plain(Red), 0, R(0, 0, 45));
                    return;
                }
                // On top of the drill: helmet, siren, and a brass bell in case the siren is on fire.
                m.Lathe(V(-wide, 0.72f, 0.02f), new[] { P(0.21f, -0.005f), P(0.215f, 0.01f), P(0.15f, 0.025f), P(0.145f, 0.08f), P(0.1f, 0.15f), P(0, 0.175f) }, Paint.Enamel(0xF0B62E), 34);
                m.Box(V(-wide, 0.85f, 0.02f), V(0.022f, 0.1f, 0.27f), Paint.Enamel(0xF0B62E), 0.01f).Slab(V(-wide, 0.79f, -0.135f), new[] { P(-0.04f, 0.04f), P(0.04f, 0.04f), P(0.035f, -0.025f), P(0, -0.045f), P(-0.035f, -0.025f) }, 0.012f, red, 0.003f);
                m.Lathe(V(wide + 0.02f, 0.72f, -0.04f), new[] { P(0.12f, 0), P(0.135f, 0.012f), P(0.105f, 0.045f), P(0.085f, 0.1f), P(0.05f, 0.125f), P(0, 0.13f) }, gold, 30);
                m.Cylinder(V(0, 0.95f, 0.02f), 0.075f, 0.07f, 0.03f, black, 24);
                for (int i = 0; i < 5; i++) m.Box(V(wide, 0.06f + i * 0.02f, -0.166f), V(0.12f, 0.009f, 0.004f), Paint.Plain(i % 2 == 0 ? 0xF0B62E : Dark), 0);
            }));
            AddGauge(g, V(0, 0.86f, -0.066f), 0.062f);
            if (tier == 2) g.Add(Once("Siren", m => { m.Lathe(default, new[] { P(0.058f, 0), P(0.06f, 0.06f), P(0.045f, 0.1f), P(0, 0.115f) }, Paint.Light(0xFF4A2A, 1.6f), 24); m.Slab(V(0, 0.05f, -0.057f), new[] { P(-0.03f, -0.035f), P(-0.03f, 0.03f), P(0.03f, 0.03f), P(0.03f, -0.035f) }, 0.012f, Paint.Light(0xFFE8C0, 5)); m.Slab(V(0, 0.05f, 0.057f), new[] { P(-0.03f, -0.035f), P(-0.03f, 0.03f), P(0.03f, 0.03f), P(0.03f, -0.035f) }, 0.012f, Paint.Light(0xFFE8C0, 5)); }), V(0, 0.98f, 0.02f), Gadget.Spin(Vector3.up, 200));
        }

        // ---- Power Steering Committee ----

        /// <summary>
        /// The wheel of tier 1: around the Z axis, driver on the -Z side, for hands at a given radius. Its hub is a round table, and the committee is in session.
        /// </summary>
        public static Gadget Wheel(float radius, Transform parent)
        {
            var g = new Gadget("Committee wheel", parent);
            float k = radius / 0.17f;
            g.Root.localScale = Vector3.one * k;
            Paint gold = Paint.Steel(Gold), walnut = Paint.Wood(0x6A4630).Scaled(4), leather = Paint.Plain(0x3A2018, 0.55f), dark = Paint.Plain(Dark, 0.4f);
            g.Add(Once("Committee wheel", m =>
            {
                var rim = new Vector3[33];
                for (int i = 0; i < 33; i++) rim[i] = R(0, 0, i * 11.25f) * V(0.17f, 0, 0);
                m.Tube(rim, 0.0155f, 0.0155f, walnut, 14, 2);
                // Leather with stitches where the hands are.
                foreach (float at in new[] { 38f, 142f })
                {
                    var grip = new Vector3[9];
                    for (int i = 0; i < 9; i++) grip[i] = R(0, 0, at - 30 + i * 7.5f) * V(0.17f, 0, 0);
                    m.Tube(grip, 0.0175f, 0.0175f, leather, 14, 2);
                    foreach (int end in new[] { 0, 8 }) m.Lathe(grip[end], new[] { P(0.015f, -0.004f), P(0.0195f, -0.003f), P(0.0195f, 0.003f), P(0.015f, 0.004f) }, gold, 16, R(0, 0, at - 30 + end * 7.5f));
                    for (int i = 1; i < 8; i++) m.Box(grip[i] * 0.92f + V(0, 0, -0.0125f), V(0.007f, 0.0016f, 0.002f), Paint.Plain(Cream), 0, R(0, 0, at - 30 + i * 7.5f + 25));
                }
                foreach (float a in new[] { 0f, 180f, 270f })
                {
                    Vector3 way = R(0, 0, a) * Vector3.right;
                    m.Tube(new[] { V(0, 0, 0.03f), way * 0.09f + V(0, 0, 0.02f), way * 0.165f }, 0.015f, 0.011f, gold, 10, 3);
                    // Vote buttons: yes, no, and defer.
                    for (int i = 0; i < 3; i++) if (a < 200) m.Ball(way * (0.103f + i * 0.0165f) + V(0, 0, 0.004f), V(0.0062f, 0.0062f, 0.005f), Paint.Light(new[] { 0x5FD08A, 0xFF5A3C, 0xFFC24A }[i], 2.2f), 2);
                }
                m.Cylinder(V(0, 0, 0.045f), 0.05f, 0.078f, 0.045f, dark, 34, Front, 0.004f);
                m.Lathe(V(0, 0, 0.004f), new[] { P(0.07f, 0), P(0.082f, 0.001f), P(0.082f, 0.008f), P(0.077f, 0.01f), P(0.07f, 0.006f), P(0, 0.006f) }, walnut, 36, Front);
                m.Lathe(V(0, 0, -0.002f), new[] { P(0.026f, 0), P(0.032f, 0), P(0.032f, 0.0015f), P(0.026f, 0.0015f) }, gold, 28, Front);
                // Papers in front of everybody, all with the same question.
                for (int i = 0; i < 9; i++) m.Box(R(0, 0, i * 40) * V(0, 0.043f, 0) + V(0, 0, -0.0035f), V(0.01f, 0.014f, 0.0012f), Paint.Plain(0xF7F4EA, 0.2f), 0, R(0, 0, i * 40 + i * 31 % 17 - 8));
                Lamp(m, V(0, 0, -0.002f), 0.0095f, 0xFFC24A, 2.4f, Front);
            }));
            for (int i = 0; i < 9; i++)
            {
                // Nine members. Five lean one way and four the other, and then they think again.
                int hat = new[] { Red, Teal, 0xE9A63B, 0x5A4A8A, Green }[i % 5];
                float phase = i * 2.4f, way = i % 2 == 0 ? 1 : -1;
                Quaternion seat = R(0, 0, i * 40) * Front;
                Vector3 at = R(0, 0, i * 40) * V(0, 0.066f, 0) + V(0, 0, -0.003f);
                g.Add(Once("Member " + hat, m =>
                {
                    m.Ball(V(0, 0.007f, 0), V(0.0085f, 0.0085f, 0.0075f), Paint.Plain(hat, 0.2f), 2).Ball(V(0, 0.0175f, 0), 0.0068f, Paint.Plain(0xE8B08C, 0.35f), 2).Ball(V(0, 0.0145f, -0.0045f), V(0.0055f, 0.006f, 0.0035f), Paint.Wool(0xF1ECE2), 2).Ball(V(0, 0.0182f, -0.0068f), 0.0021f, Paint.Plain(0xE08F72), 1);
                    m.Tube(new[] { V(0, 0.0195f, 0.001f), V(0, 0.028f, 0.002f), V(0.003f, 0.037f, 0.004f) }, 0.0072f, 0.0012f, Paint.Plain(hat, 0.2f), 10, 4);
                }), at, (t, time, work) => t.localRotation = seat * R(0, 0, way * (6 + 22 * work) * Mathf.Sin(time * 3 + phase * 0.3f)) * R(8 * Mathf.Sin(time * 4.3f + phase), 0, 0));
            }
            return g;
        }

        static void Committee(Gadget g)
        {
            Transform at = Kit.Group("Wheel", g.Root, V(0, 0.45f, 0));
            at.localRotation = R(24, 0, 0);
            g.Follow(Wheel(0.4f, at));
            g.Add(Once("Steering column", m => m.Cylinder(V(0, 0, 0), 0.06f, 0.05f, 0.3f, Paint.Steel(0x5A606C), 20, R(114, 0, 0)).Box(V(0, -0.05f, 0.27f), V(0.3f, 0.1f, 0.12f), Paint.Enamel(Teal), 0.03f)), V(0, 0.42f, 0.08f));
        }

        // ---- Shuttle Loyalty Card ----

        static void GoldCard(Gadget g)
        {
            Paint gold = Paint.Steel(0xF0C050), black = Paint.Plain(0x1A1B22, 0.85f);
            g.Add(Once("Gold card", m =>
            {
                m.At(V(0, 0.42f, 0));
                m.Box(default, V(1, 0.64f, 0.03f), gold, 0.014f).Box(V(0, 0, -0.012f), V(0.94f, 0.58f, 0.012f), black, 0.005f);
                // The chip, the row of stars, and a border fit for a banknote.
                m.Box(V(-0.33f, 0.07f, -0.02f), V(0.15f, 0.12f, 0.008f), gold, 0.004f);
                foreach (float y in new[] { 0.045f, 0.095f }) m.Box(V(-0.33f, y, -0.0245f), V(0.15f, 0.005f, 0.002f), Paint.Plain(Dark), 0);
                m.Box(V(-0.33f, 0.07f, -0.0245f), V(0.005f, 0.12f, 0.002f), Paint.Plain(Dark), 0);
                for (int i = 0; i < 5; i++) m.Slab(V(-0.37f + i * 0.115f, -0.17f, -0.022f), Models.Star5(0.05f, 0.022f), 0.012f, Paint.Light(0xFFC24A, 1.3f), 0.002f);
                m.Box(V(0.26f, 0.225f, -0.02f), V(0.3f, 0.05f, 0.006f), gold, 0.002f).Box(V(-0.16f, -0.05f, -0.02f), V(0.5f, 0.022f, 0.004f), gold, 0.001f);
                // The shuttle itself: a sleigh with a little snowball in it.
                m.Tube(new[] { V(0.08f, -0.02f, -0.022f), V(0.36f, -0.02f, -0.022f), V(0.41f, 0.03f, -0.022f), V(0.385f, 0.07f, -0.022f) }, 0.009f, 0.009f, gold, 8, 5);
                m.Slab(V(0.22f, 0.045f, -0.022f), new[] { P(-0.12f, 0.055f), P(0.13f, 0.03f), P(0.1f, -0.045f), P(-0.09f, -0.045f) }, 0.016f, gold, 0.003f).Ball(V(0.2f, 0.115f, -0.02f), 0.055f, Paint.Snow(), 3);
                // Tassel and lounge key ring.
                m.At(V(-0.46f, 0.68f, 0));
                m.Lathe(V(0, 0, 0.012f), new[] { P(0.028f, 0), P(0.045f, 0), P(0.045f, 0.024f), P(0.028f, 0.024f), P(0.028f, 0) }, gold, 20, Front);
                m.At();
            }));
            g.Add(Once("Card tassel", m => { m.Tube(new[] { Vector3.zero, V(-0.02f, -0.14f, -0.01f), V(-0.015f, -0.24f, -0.015f) }, 0.008f, 0.008f, Paint.Plain(Red), 7, 4).Ball(V(-0.015f, -0.26f, -0.015f), 0.032f, gold, 2); for (int i = 0; i < 9; i++) m.Tube(new[] { V(-0.015f, -0.28f, -0.015f), V(-0.015f, -0.28f, -0.015f) + R(0, i * 40, 0) * V(0.028f, -0.13f, 0) }, 0.009f, 0.007f, Paint.Plain(Red), 6, 1); }), V(-0.46f, 0.68f, -0.03f), Gadget.Sway(Vector3.forward, 9, 3.4f));
            // The hologram turns, so that everybody can see it is real.
            g.Add(Once("Hologram", m => m.Slab(default, Models.Star5(0.075f, 0.035f), 0.016f, Paint.Light(0x7DF0F8, 2.4f), 0.004f)), V(0.36f, -0.17f, 0) + V(0, 0.42f, -0.05f), Gadget.Spin(Vector3.up, 150));
        }

        // ---- Petty Cash ----

        static void Coins(MeshBuilder m, Vector3 at, float wide, float deep, int n, float r = 0.07f)
        {
            for (int i = 0; i < n; i++) m.Cylinder(at + V((i * 0.618f % 1 - 0.5f) * wide, i * 0.12f / n, (i * 0.382f % 1 - 0.5f) * deep), r, r, 0.02f, Paint.Steel(Gold), 22, R(i * 7 % 24 - 12, 0, i * 13 % 30 - 15), 0.004f);
        }

        static void CashBox(Gadget g, int tier)
        {
            Paint gold = Paint.Steel(Gold), steel = Paint.Steel(0xB9C0CC), dark = Paint.Plain(Dark, 0.5f), marble = Paint.Plain(0xF1EDE8, 0.75f), box = Paint.Enamel(tier == 1 ? Red : tier == 2 ? 0x2F5A46 : 0x2A4B7A);
            if (tier == 1)
            {
                g.Add(Once("Cash box 1", m =>
                {
                    // Half cash box, half till: the drawer has its own opinion about being closed.
                    m.Box(V(0, 0.2f, 0.03f), V(0.8f, 0.36f, 0.5f), box, 0.04f).Box(V(0, 0.02f, 0.03f), V(0.84f, 0.05f, 0.54f), gold, 0.016f);
                    m.Box(V(0, 0.5f, 0.15f), V(0.66f, 0.3f, 0.24f), box, 0.05f, R(-18, 0, 0));
                    for (int y = 0; y < 3; y++) for (int x = 0; x < 6; x++) m.Cylinder(V(-0.24f + x * 0.096f, 0.41f + y * 0.075f, 0.005f + y * 0.025f), 0.031f, 0.029f, 0.035f, x == 5 ? Paint.Plain(Orange, 0.6f) : Paint.Plain(White, 0.6f), 16, R(-108, 0, 0));
                    m.Box(V(0, 0.76f, 0.2f), V(0.5f, 0.17f, 0.1f), gold, 0.03f).Box(V(0, 0.76f, 0.147f), V(0.42f, 0.11f, 0.012f), dark, 0.004f);
                    for (int i = 0; i < 4; i++) Digit(m, V(-0.13f + i * 0.09f, 0.76f, 0.137f), 0.075f, new[] { 0, 0, 0, 1 }[i], Paint.Light(0xFFB04A, 2));
                    m.Ball(V(0.3f, 0.72f, 0.18f), V(0.08f, 0.055f, 0.08f), gold, 3).Ball(V(0.3f, 0.785f, 0.18f), 0.017f, steel, 1);
                    m.Tube(new[] { V(0.42f, 0.4f, 0.1f), V(0.5f, 0.42f, 0.1f), V(0.52f, 0.62f, 0.02f) }, 0.018f, 0.015f, steel, 10, 4).Ball(V(0.52f, 0.64f, 0.01f), 0.036f, Paint.Plain(Red, 0.8f), 2);
                }));
                g.Add(Once("Cash drawer", m => { m.Box(V(0, 0, -0.03f), V(0.7f, 0.2f, 0.05f), box, 0.02f).Box(V(0, -0.07f, 0.16f), V(0.66f, 0.03f, 0.36f), dark, 0.006f).Cylinder(V(0, 0.01f, -0.055f), 0.035f, 0.03f, 0.03f, gold, 18, Front); foreach (int s in Sides) m.Box(V(s * 0.33f, 0, 0.15f), V(0.02f, 0.14f, 0.36f), dark, 0.006f); Coins(m, V(0, -0.04f, 0.12f), 0.5f, 0.2f, 14); }), V(0, 0.2f, -0.23f), (t, time, work) => t.localPosition = V(0, 0.2f, -0.25f - 0.13f * Mathf.Clamp01(0.15f + work * (1.1f + 0.4f * Mathf.Sin(time * 11)))));
                return;
            }
            if (tier == 2)
            {
                g.Add(Once("Cash box 2", m =>
                {
                    m.Box(V(0, 0.42f, 0.02f), V(0.84f, 0.74f, 0.6f), box, 0.06f).Box(V(0, 0.42f, -0.285f), V(0.68f, 0.58f, 0.05f), Paint.Enamel(0x3A6E56), 0.025f);
                    foreach (int x in Sides)
                    {
                        foreach (int z in Sides) m.Cylinder(V(x * 0.33f, 0, z * 0.2f + 0.02f), 0.06f, 0.07f, 0.07f, dark, 18);
                        foreach (int y in Sides) m.Box(V(x * 0.4f, 0.42f + y * 0.34f, -0.27f), V(0.09f, 0.09f, 0.06f), gold, 0.02f).Ball(V(x * 0.4f, 0.42f + y * 0.34f, -0.305f), 0.018f, steel, 1);
                        // Hinges for a door that everybody has the code of.
                        if (x < 0) foreach (float y in new[] { 0.24f, 0.6f }) m.Cylinder(V(-0.36f, y - 0.05f, -0.3f), 0.028f, 0.028f, 0.1f, gold, 14);
                    }
                    m.Lathe(V(-0.12f, 0.45f, -0.31f), new[] { P(0.13f, 0), P(0.145f, 0.005f), P(0.145f, 0.02f), P(0.13f, 0.025f), P(0, 0.025f) }, steel, 34, Front);
                    for (int i = 0; i < 20; i++) m.Box(V(-0.12f, 0.45f, -0.338f) + R(0, 0, i * 18) * V(0, 0.12f, 0), V(0.006f, i % 5 == 0 ? 0.028f : 0.016f, 0.004f), dark, 0, R(0, 0, i * 18));
                    // The code, on a yellow note.
                    m.Box(V(0.22f, 0.63f, -0.313f), V(0.15f, 0.13f, 0.003f), Paint.Plain(0xF4E27A, 0.1f), 0, R(0, 0, -7));
                    for (int i = 0; i < 4; i++) Digit(m, V(0.172f + i * 0.032f, 0.636f - i * 0.004f, -0.317f), 0.045f, i + 1, Paint.Plain(Dark));
                    m.Box(V(0, 0.81f, 0.02f), V(0.5f, 0.05f, 0.3f), gold, 0.02f).Tube(new[] { V(-0.16f, 0.83f, 0.02f), V(-0.13f, 0.93f, 0.02f), V(0.13f, 0.93f, 0.02f), V(0.16f, 0.83f, 0.02f) }, 0.024f, 0.024f, steel, 12, 5);
                    Coins(m, V(0.28f, 0.8f, -0.12f), 0.16f, 0.14f, 5, 0.06f);
                }));
                g.Add(Once("Safe dial", m => { m.Cylinder(Vector3.zero, 0.085f, 0.07f, 0.05f, dark, 26, Front); for (int i = 0; i < 14; i++) m.Box(R(0, 0, i * 25.7f) * V(0, 0.08f, 0) + V(0, 0, -0.022f), V(0.014f, 0.014f, 0.04f), dark, 0.003f, R(0, 0, i * 25.7f)); m.Box(V(0, 0.052f, -0.052f), V(0.012f, 0.045f, 0.006f), Paint.Plain(White), 0.001f); }), V(-0.12f, 0.45f, -0.335f), (t, time, work) => t.localRotation = R(0, 0, Mathf.Round(Mathf.Sin(time * 2.1f) * 6) * 30));
                g.Add(Once("Safe handle", m => { for (int i = 0; i < 3; i++) m.Tube(new[] { Vector3.zero, R(0, 0, i * 120) * V(0, 0.11f, 0) }, 0.016f, 0.013f, gold, 10, 1).Ball(R(0, 0, i * 120) * V(0, 0.12f, 0), 0.026f, gold, 2); m.Cylinder(V(0, 0, 0.03f), 0.04f, 0.036f, 0.06f, gold, 20, Front); }), V(0.2f, 0.36f, -0.345f), (t, time, work) => t.localRotation = R(0, 0, 160 * work));
                return;
            }
            g.Add(Once("Cash box 3", m =>
            {
                // Still the blue box. It has only been given columns.
                foreach (int i in new[] { 0, 1, 2 }) m.Box(V(0, 0.025f + i * 0.045f, -0.06f + i * 0.045f), V(1.06f - i * 0.05f, 0.05f, 0.8f - i * 0.09f), marble, 0.01f);
                m.Box(V(0, 0.42f, 0.09f), V(0.84f, 0.58f, 0.46f), box, 0.03f);
                m.Box(V(0, 0.36f, -0.15f), V(0.2f, 0.42f, 0.03f), gold, 0.01f);
                foreach (int s in Sides)
                {
                    foreach (float x in new[] { 0.19f, 0.4f })
                    {
                        m.Lathe(V(s * x, 0.13f, -0.25f), new[] { P(0.062f, 0), P(0.062f, 0.03f), P(0.045f, 0.045f), P(0.042f, 0.45f), P(0.05f, 0.47f), P(0.066f, 0.49f), P(0.066f, 0.52f), P(0, 0.52f) }, marble, 20);
                        for (int i = 0; i < 8; i++) m.Tube(new[] { V(s * x, 0.2f, -0.25f) + R(0, i * 45, 0) * V(0, 0, 0.044f), V(s * x, 0.56f, -0.25f) + R(0, i * 45, 0) * V(0, 0, 0.041f) }, 0.006f, 0.006f, Paint.Plain(0xD8D2C8, 0.6f), 5, 1);
                    }
                    m.Lathe(V(s * 0.44f, 0.86f, -0.2f), new[] { P(0.02f, 0), P(0.045f, 0.01f), P(0.03f, 0.05f), P(0.055f, 0.09f), P(0.05f, 0.1f), P(0, 0.09f) }, gold, 18).Ball(V(s * 0.44f, 0.97f, -0.2f), V(0.035f, 0.05f, 0.035f), Paint.Light(0xFFB04A, 3.4f), 2);
                }
                m.Box(V(0, 0.69f, -0.02f), V(1, 0.08f, 0.66f), marble, 0.015f).Box(V(0, 0.69f, -0.352f), V(0.8f, 0.04f, 0.006f), gold, 0.002f);
                m.Slab(V(0, 0.73f, -0.02f), new[] { P(-0.52f, 0), P(0, 0.27f), P(0.52f, 0) }, 0.66f, marble, 0.02f);
                m.Cylinder(V(0, 0.815f, -0.345f), 0.075f, 0.075f, 0.025f, gold, 28, Front).Slab(V(0, 0.815f, -0.374f), Models.Star5(0.05f, 0.022f), 0.01f, Paint.Light(0xFFE09A, 1.8f), 0.002f);
                // Gold bars and coins on the steps, as if somebody had been in a hurry.
                foreach (Vector3 at in new[] { V(-0.32f, 0.12f, -0.42f), V(-0.2f, 0.12f, -0.44f), V(-0.26f, 0.18f, -0.43f) }) m.Slab(at, new[] { P(-0.055f, -0.03f), P(-0.04f, 0.03f), P(0.04f, 0.03f), P(0.055f, -0.03f) }, 0.17f, gold, 0.006f);
                Coins(m, V(0.27f, 0.09f, -0.42f), 0.3f, 0.14f, 12, 0.055f);
                m.Cylinder(V(0, 0.97f, 0), 0.01f, 0.008f, 0.32f, steel, 8);
            }));
            foreach (int s in Sides)
                g.Add(Once("Bank door " + s, m => { m.Box(V(-s * 0.045f, 0, 0), V(0.088f, 0.36f, 0.02f), Paint.Steel(0x9A7A3A), 0.006f); for (int i = 0; i < 3; i++) m.Box(V(-s * 0.045f, -0.11f + i * 0.11f, -0.011f), V(0.055f, 0.08f, 0.008f), gold, 0.004f); m.Ball(V(-s * 0.078f, 0, -0.018f), 0.009f, steel, 1); }), V(s * 0.09f, 0.33f, -0.17f), (t, time, work) => t.localRotation = R(0, s * -115 * Mathf.Clamp01(work * 1.4f), 0));
            g.Add(Once("Bank flag", m => { for (int i = 0; i < 6; i++) { float a = i / 6f, b = (i + 1) / 6f; Vector3 pa = V(a * 0.24f, 0, Mathf.Sin(a * 6) * 0.02f), pb = V(b * 0.24f, 0, Mathf.Sin(b * 6) * 0.02f), h = V(0, 0.13f, 0); Paint cloth = Paint.Plain(i % 2 == 0 ? Teal : Gold, 0.3f); m.Quad(pa, pa + h, pb + h, pb, cloth); m.Quad(pb, pb + h, pa + h, pa, cloth); } m.Smooth(); }), V(0, 1.15f, 0), Gadget.Sway(Vector3.up, 18, 2.6f));
        }

        // ---- Just-in-Time Objects ----

        static void Clock(Gadget g)
        {
            Paint red = Paint.Enamel(0xC22F38), steel = Paint.Steel(0xC9CFD9), gold = Paint.Steel(Gold), ink = Paint.Plain(Dark, 0.5f);
            g.Add(Once("Clock 1", m =>
            {
                m.Lathe(V(0, 0.48f, 0.14f), new[] { P(0, 0), P(0.32f, 0), P(0.38f, 0.04f), P(0.38f, 0.24f), P(0.35f, 0.27f), P(0.33f, 0.24f) }, red, 46, Front);
                m.Lathe(V(0, 0.48f, -0.06f), new[] { P(0.33f, 0.04f), P(0.372f, 0.05f), P(0.392f, 0.03f), P(0.392f, 0) }, gold, 46, Front);
                m.Cylinder(V(0, 0.48f, -0.06f), 0.335f, 0.335f, 0.03f, Paint.Light(0xF7F4EA, 0.45f), 46, Front);
                for (int i = 0; i < 12; i++) m.Box(V(0, 0.48f, -0.093f) + R(0, 0, i * 30) * V(0, 0.285f, 0), V(0.02f, i % 3 == 0 ? 0.06f : 0.035f, 0.006f), ink, 0.001f, R(0, 0, i * 30));
                // A window into the machinery, and a countdown that has already ended.
                m.Cylinder(V(0, 0.62f, -0.089f), 0.075f, 0.075f, 0.004f, ink, 24, Front, 0).Box(V(0, 0.3f, -0.092f), V(0.2f, 0.075f, 0.01f), ink, 0.004f);
                m.Box(V(-0.07f, 0.3f, -0.099f), V(0.022f, 0.007f, 0.003f), Paint.Light(0xFF5A3C, 3), 0);
                for (int i = 0; i < 3; i++) Digit(m, V(-0.03f + i * 0.045f, 0.3f, -0.099f), 0.05f, new[] { 0, 0, 5 }[i], Paint.Light(0xFF5A3C, 3));
                foreach (int s in Sides)
                {
                    m.Ball(V(s * 0.25f, 0.84f, 0.02f), V(0.16f, 0.12f, 0.16f), gold, 3, 0, 1, R(0, 0, s * -30));
                    // Rockets, so that it is on time everywhere at once.
                    m.Lathe(V(s * 0.46f, 0.36f, 0.04f), new[] { P(0, -0.02f), P(0.03f, -0.015f), P(0.05f, 0.02f), P(0.062f, 0.1f), P(0.062f, 0.26f), P(0.045f, 0.36f), P(0, 0.44f) }, steel, 24).Cylinder(V(s * 0.46f, 0.5f, 0.04f), 0.066f, 0.066f, 0.04f, red, 24, null, 0.006f);
                    m.Lathe(V(s * 0.46f, 0.36f, 0.04f), new[] { P(0.03f, 0), P(0.032f, -0.02f), P(0.055f, -0.08f), P(0.045f, -0.078f), P(0.02f, -0.02f) }, gold, 20);
                    m.Box(V(s * 0.4f, 0.5f, 0.04f), V(0.08f, 0.09f, 0.05f), red, 0.015f);
                    m.Tube(new[] { V(s * 0.2f, 0.18f, 0.02f), V(s * 0.3f, 0, 0.02f) }, 0.04f, 0.028f, steel, 12, 1);
                }
                m.Tube(new[] { V(-0.1f, 0.94f, 0.02f), V(0, 1.05f, 0.02f), V(0.1f, 0.94f, 0.02f) }, 0.024f, 0.024f, gold, 10, 6);
            }));
            g.Add(Cog("Clock cog", 0.055f, 9, 0.014f, gold, steel), V(0, 0.62f, -0.098f), Gadget.Spin(Vector3.forward, 200));
            // The hands run ahead. The third one runs back, for balance.
            g.Add(Once("Hour hand", m => m.Box(V(0, 0.08f, 0), V(0.032f, 0.19f, 0.01f), ink, 0.003f)), V(0, 0.48f, -0.103f), Gadget.Spin(Vector3.back, 60));
            g.Add(Once("Minute hand", m => m.Box(V(0, 0.12f, 0), V(0.022f, 0.27f, 0.01f), ink, 0.003f)), V(0, 0.48f, -0.111f), Gadget.Spin(Vector3.back, 420));
            g.Add(Once("Second hand", m => m.Box(V(0, 0.1f, 0), V(0.01f, 0.32f, 0.006f), Paint.Light(0xE0321E, 1), 0.002f).Cylinder(V(0, 0, 0.006f), 0.026f, 0.024f, 0.022f, gold, 18, Front)), V(0, 0.48f, -0.118f), Gadget.Spin(Vector3.forward, 130));
            g.Add(Once("Hammer", m => m.Cylinder(V(0, 0, 0), 0.014f, 0.014f, 0.12f, steel, 8).Tube(new[] { V(-0.035f, 0.13f, 0), V(0.035f, 0.13f, 0) }, 0.034f, 0.034f, steel, 14, 1)), V(0, 0.82f, 0.02f), (t, time, work) => t.localRotation = R(0, 0, (4 + 22 * work) * Mathf.Sin(time * (6 + 40 * (work > 0.5f ? 1 : 0)))));
            foreach (int s in Sides) g.Add(Jet("Clock flame", 0.036f, 0.2f, 0xFF8A2A, 0xFFF0C0), V(s * 0.46f, 0.285f, 0.04f), Downwards(Gadget.Flame()));
        }

        // ---- Zoning Exemption ----

        /// <summary>The automatic stamp as it is held: fist at the origin, rubber 0.1 below it.</summary>
        public static Gadget HandStamp(Transform parent)
        {
            var g = new Gadget("Stamp", parent);
            Paint gold = Paint.Steel(Gold), steel = Paint.Steel(0xC9CFD9), dark = Paint.Plain(Dark, 0.6f);
            g.Add(Once("Stamp 1", m =>
            {
                m.Lathe(V(0, -0.045f, 0), new[] { P(0.03f, 0), P(0.018f, 0.012f), P(0.0165f, 0.04f), P(0.0165f, 0.08f), P(0.024f, 0.09f), P(0.024f, 0.1f), P(0, 0.1f) }, dark, 24);
                m.Box(V(0, -0.053f, 0), V(0.094f, 0.02f, 0.06f), Paint.Enamel(Teal), 0.007f);
                foreach (int s in Sides)
                {
                    m.Cylinder(V(s * 0.036f, -0.045f, 0), 0.0095f, 0.0095f, 0.05f, gold, 14).Cylinder(V(s * 0.036f, -0.09f, 0), 0.0055f, 0.0055f, 0.06f, steel, 12);
                    m.Tube(new[] { V(s * 0.036f, 0.004f, 0), V(s * 0.044f, 0.045f, 0), V(s * 0.022f, 0.068f, 0) }, 0.0042f, 0.0042f, Paint.Steel(Copper), 7, 5);
                }
                // The great seal of a department that consists of this stamp.
                m.Ball(V(0, 0.066f, 0), V(0.026f, 0.02f, 0.026f), gold, 3).Slab(V(0, 0.105f, 0), Models.Star5(0.026f, 0.012f), 0.008f, Paint.Light(0xFFC24A, 1.4f), 0.002f);
                foreach (int s in Sides) for (int i = 0; i < 4; i++) m.Tube(new[] { V(s * 0.02f, 0.075f + i * 0.004f, 0), V(s * (0.05f + i * 0.004f), 0.076f + i * 0.013f, 0) }, 0.0055f, 0.003f, gold, 7, 1);
            }));
            g.Add(Once("Stamp foot", m => m.Box(V(0, 0.006f, 0), V(0.112f, 0.016f, 0.062f), Paint.Enamel(Red), 0.005f).Box(V(0, 0.017f, 0), V(0.08f, 0.01f, 0.04f), gold, 0.003f).Box(V(0, -0.004f, 0), V(0.106f, 0.008f, 0.056f), Paint.Plain(Red, 0.2f), 0.002f)), V(0, -0.096f, 0), (t, time, work) => t.localPosition = V(0, -0.096f + 0.014f * work * Mathf.Abs(Mathf.Sin(time * 14)), 0));
            return g;
        }

        static void Stamp(Gadget g)
        {
            g.Add(Once("Papers", m =>
            {
                for (int i = 0; i < 6; i++) m.Box(V(0.02f, 0.01f + i * 0.022f, -0.02f), V(0.95f, 0.018f, 0.72f), Paint.Plain(i % 2 == 0 ? 0xF7F4EA : 0xEADFC8, 0.2f), 0.004f, R(0, 14 - i * 5, 0));
                for (int i = 0; i < 3; i++)
                {
                    // Approved, approved, approved.
                    Vector3 at = V(-0.3f + i * 0.13f, 0.136f, -0.26f + i * 0.17f);
                    m.Box(at, V(0.25f, 0.005f, 0.1f), Paint.Plain(0xC22F38, 0.3f), 0.001f, R(0, 20 - i * 23, 0)).Box(at + V(0, 0.003f, 0), V(0.21f, 0.005f, 0.065f), Paint.Plain(0xF7F4EA, 0.2f), 0.001f, R(0, 20 - i * 23, 0));
                }
            }));
            Gadget stamp = HandStamp(g.Root);
            stamp.Root.localPosition = V(0.17f, 0.62f, 0.08f);
            stamp.Root.localRotation = R(0, 26, -12);
            stamp.Root.localScale = Vector3.one * 4.4f;
            g.Follow(stamp);
        }

        // ---- Gnome Management ----

        static void Clipboard(Gadget g, int tier)
        {
            Paint gold = Paint.Steel(Gold), steel = Paint.Steel(0xC9CFD9), paper = Paint.Plain(0xF7F4EA, 0.2f), ink = Paint.Plain(0x4A5063), dark = Paint.Plain(0x14161C, 0.8f);
            g.Add(Once("Clipboard " + tier, m =>
            {
                m.At(V(0, 0.46f, 0));
                Paint board = tier == 1 ? Paint.Wood(0x8A5E3F) : tier == 2 ? Paint.Enamel(Navy) : Paint.Enamel(White);
                if (tier == 1)
                {
                    // The clipboard has a clipboard. The little one watches the big one.
                    Sheet(m, V(0.66f, 0.92f, 0.03f), board, paper, steel, ink);
                    m.At(V(0.2f, 0.3f, -0.07f), R(0, 0, -9), 0.5f);
                    Sheet(m, V(0.66f, 0.92f, 0.05f), Paint.Enamel(Red), paper, gold, ink);
                    m.At(V(0, 0.46f, 0));
                    for (int i = 0; i < 4; i++) m.Box(V(0.345f, 0.24f - i * 0.16f, -0.02f), V(0.07f, 0.11f, 0.006f), Paint.Plain(new[] { Orange, Teal, Gold, 0x3F8FD6 }[i], 0.4f), 0.002f);
                    m.Tube(new[] { V(-0.08f, 0.48f, -0.04f), V(-0.24f, 0.56f, -0.06f), V(-0.4f, 0.42f, -0.06f), V(-0.4f, 0.2f, -0.05f) }, 0.007f, 0.007f, steel, 6, 6).Tube(new[] { V(-0.4f, 0.2f, -0.05f), V(-0.385f, -0.14f, -0.06f) }, 0.024f, 0.02f, Paint.Enamel(Red), 12, 1);
                    return;
                }
                if (tier == 2)
                {
                    // The dashboard. All charts go up; the paper was turned until they did.
                    m.Box(default, V(0.74f, 0.98f, 0.06f), board, 0.03f).Box(V(0, 0, 0.004f), V(0.78f, 1.02f, 0.03f), gold, 0.014f);
                    m.Box(V(0, 0.18f, -0.033f), V(0.62f, 0.42f, 0.016f), dark, 0.006f);
                    for (int i = 0; i < 7; i++) m.Box(V(-0.25f + i * 0.062f, 0.02f + (0.05f + i * i * 0.0048f) / 2, -0.043f), V(0.042f, 0.05f + i * i * 0.0048f, 0.006f), Paint.Light(0x5FE08A, 1.7f), 0.002f);
                    m.Tube(new[] { V(-0.26f, 0.12f, -0.049f), V(-0.12f, 0.16f, -0.049f), V(0, 0.13f, -0.049f), V(0.24f, 0.33f, -0.049f) }, 0.007f, 0.007f, Paint.Light(0xFFC24A, 2.4f), 6, 5).Slab(V(0.25f, 0.34f, -0.049f), new[] { P(-0.03f, 0.015f), P(0.03f, 0.03f), P(0.015f, -0.03f) }, 0.006f, Paint.Light(0xFFC24A, 2.4f));
                    Gauge(m, V(-0.2f, -0.2f, -0.035f), 0.105f, gold); Gauge(m, V(0.06f, -0.2f, -0.035f), 0.105f, gold);
                    for (int i = 0; i < 4; i++) m.Cylinder(V(0.24f, -0.12f - i * 0.055f, -0.03f), 0.02f, 0.018f, 0.018f, Paint.Light(Bulbs[i], 1.6f), 14, Front);
                    m.Box(V(0, -0.39f, -0.035f), V(0.56f, 0.1f, 0.012f), paper, 0.003f);
                    for (int i = 0; i < 2; i++) m.Box(V(-0.03f - i * 0.05f, -0.37f - i * 0.035f, -0.042f), V(0.42f - i * 0.1f, 0.013f, 0.003f), ink, 0);
                    Clip(m, 0.47f, gold, 1.2f);
                    return;
                }
                // Tier 3: the organisation chart, lit from the inside, with everybody on it.
                m.Box(default, V(0.92f, 1.12f, 0.07f), board, 0.035f).Box(V(0, 0, 0.004f), V(0.97f, 1.17f, 0.04f), gold, 0.018f).Box(V(0, -0.02f, -0.036f), V(0.82f, 0.98f, 0.014f), Paint.Plain(0x24324E, 0.3f), 0.006f);
                Clip(m, 0.56f, gold, 1.5f);
                Vector3 boss = V(0, 0.35f, -0.05f);
                // The boss is a clipboard.
                m.Box(boss, V(0.13f, 0.17f, 0.012f), Paint.Wood(0x8A5E3F).Scaled(3), 0.004f).Box(boss + V(0, -0.008f, -0.008f), V(0.105f, 0.135f, 0.004f), paper, 0.001f).Box(boss + V(0, 0.078f, -0.01f), V(0.05f, 0.024f, 0.012f), gold, 0.004f);
                foreach (int s in Sides) { m.Ball(boss + V(s * 0.024f, 0.012f, -0.013f), 0.0095f, Paint.Plain(Dark, 0.9f), 1); }
                m.Tube(new[] { boss + V(-0.024f, -0.032f, -0.011f), boss + V(0, -0.024f, -0.012f), boss + V(0.024f, -0.032f, -0.011f) }, 0.004f, 0.004f, Paint.Plain(Dark), 6, 3);
                for (int row = 0; row < 3; row++)
                    for (int i = 0; i <= row + 1; i++)
                    {
                        Vector3 at = V((i - (row + 1) / 2f) * 0.185f, 0.1f - row * 0.2f, -0.05f), up = row == 0 ? boss + V(0, -0.09f, 0) : V((Mathf.Clamp(i, 0, row) - row / 2f) * 0.185f, 0.1f - (row - 1) * 0.2f - 0.05f, -0.05f);
                        m.Tube(new[] { up + V(0, 0, 0.006f), V(at.x, (up.y + at.y + 0.05f) / 2, -0.044f), at + V(0, 0.07f, 0.006f) }, 0.006f, 0.006f, Paint.Light(0xFFC24A, 1.6f), 6, 3);
                        int hat = new[] { Red, Teal, 0xE9A63B, 0x5A4A8A, Green }[(i + row * 2) % 5];
                        m.Cylinder(at + V(0, 0, 0.004f), 0.058f, 0.058f, 0.008f, paper, 22, Front, 0.001f).Ball(at + V(0, -0.008f, -0.006f), V(0.026f, 0.026f, 0.014f), Paint.Plain(0xE8B08C), 2).Ball(at + V(0, -0.025f, -0.012f), V(0.024f, 0.021f, 0.012f), Paint.Wool(0xF1ECE2), 2).Slab(at + V(0, 0.02f, -0.012f), new[] { P(-0.031f, -0.01f), P(0.008f, 0.052f), P(0.031f, -0.01f) }, 0.012f, Paint.Plain(hat, 0.3f), 0.003f);
                    }
                // A megaphone, in case the chart is not heard.
                m.Lathe(V(0.52f, 0.02f, -0.08f), new[] { P(0.03f, -0.16f), P(0.045f, -0.05f), P(0.13f, 0.13f), P(0.115f, 0.13f), P(0, -0.02f) }, Paint.Enamel(Red), 28, R(-60, 25, 0)).Tube(new[] { V(0.5f, 0.05f, 0.02f), V(0.49f, -0.09f, 0.0f) }, 0.02f, 0.018f, Paint.Plain(Dark), 10, 1);
            }));
            if (tier == 2)
            {
                AddGauge(g, V(-0.2f, 0.26f, -0.043f), 0.105f, 95);
                AddGauge(g, V(0.06f, 0.26f, -0.043f), 0.105f, 40);
            }
            if (tier == 3)
                for (int half = 0; half < 2; half++)
                {
                    int which = half;
                    g.Add(Once("Chart bulbs " + half, m => { for (int i = 0; i < 26; i++) { if (i % 2 != which) continue; float a = i / 26f * 4; Vector3 at = a < 1 ? V(Mathf.Lerp(-0.45f, 0.45f, a), 0.55f, 0) : a < 2 ? V(0.45f, Mathf.Lerp(0.55f, -0.55f, a - 1), 0) : a < 3 ? V(Mathf.Lerp(0.45f, -0.45f, a - 2), -0.55f, 0) : V(-0.45f, Mathf.Lerp(-0.55f, 0.55f, a - 3), 0); m.Ball(at + V(0, 0, -0.045f), 0.019f, Paint.Light(Bulbs[i / 2 % 4], 3), 2); } }), V(0, 0.46f, 0), (t, time, work) => t.localScale = V(1, 1, Mathf.Sin(time * 4 + which * Mathf.PI) > 0 ? 1.25f : 0.8f));
                }
        }

        /// <summary>A board with a list on it. The last two boxes stay empty: rest and pay.</summary>
        static void Sheet(MeshBuilder m, Vector3 size, Paint board, Paint paper, Paint clip, Paint ink)
        {
            m.Box(default, size, board, 0.012f).Box(V(0, -0.03f, -size.z * 0.5f - 0.004f), V(size.x * 0.88f, size.y * 0.87f, 0.012f), paper, 0.002f);
            float z = -size.z * 0.5f - 0.013f;
            m.Box(V(0, 0.41f, z - 0.01f), V(0.24f, 0.09f, 0.04f), clip, 0.015f).Cylinder(V(-0.06f, 0.46f, z - 0.01f), 0.02f, 0.02f, 0.12f, clip, 12, ToRight);
            for (int i = 0; i < 5; i++)
            {
                float y = 0.24f - i * 0.125f;
                m.Box(V(0.06f, y, z), V(0.34f - i % 3 * 0.06f, 0.025f, 0.004f), ink, 0).Box(V(-0.2f, y, z), V(0.07f, 0.07f, 0.004f), Paint.Plain(0x1E6B4A), 0.002f);
                if (i < 3) m.Tube(new[] { V(-0.225f, y, z - 0.008f), V(-0.205f, y - 0.022f, z - 0.008f), V(-0.16f, y + 0.04f, z - 0.008f) }, 0.009f, 0.009f, Paint.Plain(0xF7F4EA, 0.4f), 6, 1);
            }
        }

        static void Clip(MeshBuilder m, float y, Paint paint, float s)
        {
            m.Box(V(0, y, -0.05f), V(0.26f * s, 0.09f * s, 0.05f), paint, 0.018f);
            m.Tube(new[] { V(-0.07f * s, y + 0.03f, -0.05f), V(-0.06f * s, y + 0.1f * s, -0.05f), V(0.06f * s, y + 0.1f * s, -0.05f), V(0.07f * s, y + 0.03f, -0.05f) }, 0.014f * s, 0.014f * s, paint, 10, 5);
        }
    }
}
