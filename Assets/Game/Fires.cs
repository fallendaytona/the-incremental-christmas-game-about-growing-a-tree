using System.Collections.Generic;
using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>
    /// The company heaters. Half of them stand and crackle, the other half patrol on wheels. Their flames reach for the ball, and
    /// a ball that rolls into one knocks the bowl off and puts it out for a while.
    /// </summary>
    public class Fires : MonoBehaviour
    {
        /// <summary>Seconds before the fire burns again at which the bowl hops back. A cart also has to catch up with its round.</summary>
        const float StandBack = 3, CartBack = 12, HopSeconds = 0.8f;

        class Heater
        {
            public Transform Root, Bowl, Ring, Edge;
            public Transform[] Wheels;
            public Light Light;
            public Material Coals;
            public bool Cart, Cold, Off;
            public float Size, Seed, Near, Hop = 1, Squeak;
            public Vector3 At, Lick, HopFrom;
            public Quaternion HopTurn;
            public Spring Yaw, Lit, TiltX, TiltZ;
            public Body Body;
            public Trail Trail;
        }

        Game game;
        WorldView world;
        Heater[] heaters;
        Mesh tongue;
        Material edgeLight, ground;
        RenderParams flameLook;
        Sprites halos;
        ParticleSystem flames, smoke;
        float next, time;
        static readonly Vector3 Seat = new Vector3(0, 0.42f, 0), BowlMiddle = new Vector3(0, 0.2f, 0);

        public void Build(WorldView view)
        {
            world = view;
            flames = Kit.Particles("Flames", transform, Kit.Glow, 1500);
            smoke = Kit.Particles("Smoke", transform, Kit.Soft, 500);
            halos = new Sprites("Fire halos", transform, Kit.Glow, 100);
            tongue = Tongue();
            edgeLight = new Material(Kit.Glow);
            ground = new Material(Kit.Surface);
            ground.SetFloat("_World", 1);
            var fire = new Material(Kit.Cone);
            fire.SetColor("_Tint", new Color(0.5f, 0.27f, 0.16f, 1));
            flameLook = new RenderParams(fire) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 2500) };
        }

        // ---- Models ----

        /// <summary>One flame, 1 tall: yellow at the foot, red and thin at the tip. V fades it, the shader softens its sides.</summary>
        public static Mesh Tongue()
        {
            const int sides = 12;
            float[] wide = { 0.1f, 0.27f, 0.31f, 0.24f, 0.13f, 0.01f }, high = { 0, 0.1f, 0.27f, 0.5f, 0.75f, 1 }, v = { 0.55f, 0.95f, 1, 0.9f, 0.7f, 0.3f };
            Color[] colour = { new Color(1, 0.5f, 0.14f, 0.6f), new Color(1, 0.62f, 0.2f, 0.8f), new Color(1, 0.5f, 0.12f, 0.8f), new Color(1, 0.32f, 0.06f, 0.75f), new Color(1, 0.18f, 0.03f, 0.65f), new Color(0.9f, 0.1f, 0.02f, 0.4f) };
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i < wide.Length; i++)
                for (int k = 0; k <= sides; k++)
                {
                    float a = k * Mathf.PI * 2 / sides;
                    var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    points.Add(way * wide[i] + Vector3.up * high[i]);
                    normals.Add(way);
                    uvs.Add(new Vector2(0.5f, v[i]));
                    colours.Add(colour[i]);
                    if (i == wide.Length - 1 || k == sides) continue;
                    int n = i * (sides + 1) + k, up = n + sides + 1;
                    triangles.AddRange(new[] { n, up, up + 1, n, up + 1, n + 1 });
                }
            return Sheet("Flame", points, normals, uvs, colours, triangles);
        }

        /// <summary>The glowing border of the heat: what lies inside melts.</summary>
        static Mesh Border()
        {
            const int sides = 64;
            float[] radii = { 0.7f, 0.93f, 1.04f }, v = { 1, 0.5f, 1 };
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i <= sides; i++)
                for (int k = 0; k < 3; k++)
                {
                    float a = i * Mathf.PI * 2 / sides;
                    // The same outline as the thaw, which counts its turn from +Z towards +X.
                    points.Add(new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * (radii[k] * Models.ThawEdge(a)));
                    normals.Add(Vector3.up);
                    uvs.Add(new Vector2(0.5f, v[k]));
                    colours.Add(new Color(1, 0.26f, 0.05f, 0.28f));
                    if (i == sides || k == 2) continue;
                    int n = i * 3 + k;
                    triangles.AddRange(new[] { n, n + 4, n + 1, n, n + 3, n + 4 });
                }
            return Sheet("Heat border", points, normals, uvs, colours, triangles);
        }

        static Mesh Sheet(string name, List<Vector3> points, List<Vector3> normals, List<Vector2> uvs, List<Color> colours, List<int> triangles)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        /// <summary>The bowl with its foot at the origin.</summary>
        static Mesh Bowl()
        {
            var m = new MeshBuilder();
            Paint iron = Paint.Steel(0x3A3D46);
            m.Lathe(Vector3.zero, new[] { new Vector2(0, 0), new Vector2(0.2f, 0.02f), new Vector2(0.36f, 0.14f), new Vector2(0.42f, 0.32f), new Vector2(0.47f, 0.34f), new Vector2(0.46f, 0.39f), new Vector2(0.39f, 0.35f), new Vector2(0.3f, 0.22f), new Vector2(0, 0.2f) }, iron, 28);
            for (int i = 0; i < 10; i++)
            {
                // Slots through which the coals shine.
                Quaternion q = Quaternion.Euler(0, i * 36, 0);
                m.Box(q * new Vector3(0, 0.22f, 0.392f), new Vector3(0.05f, 0.1f, 0.02f), Paint.Light(0xFF5A16, 3), 0.008f, q * Quaternion.Euler(16, 0, 0));
            }
            foreach (int s in new[] { -1, 1 }) m.Tube(new[] { new Vector3(s * 0.44f, 0.3f, -0.1f), new Vector3(s * 0.56f, 0.33f, -0.05f), new Vector3(s * 0.56f, 0.33f, 0.05f), new Vector3(s * 0.44f, 0.3f, 0.1f) }, 0.022f, 0.022f, Paint.Steel(0xC98A3A), 8, 4);
            var random = new System.Random(2);
            for (int i = 0; i < 16; i++)
            {
                float a = i * 2.4f, r = 0.32f * Mathf.Sqrt(i / 16f);
                m.Ball(new Vector3(Mathf.Cos(a) * r, 0.28f + 0.06f * (float)random.NextDouble(), Mathf.Sin(a) * r), new Vector3(0.09f, 0.07f, 0.08f), Paint.Light(i % 3 == 0 ? 0xC23A0C : 0xFF6A1F, i % 3 == 0 ? 1.5f : 3.5f), 1, 0.2f);
            }
            return m.Build("Fire bowl");
        }

        static Mesh Stand()
        {
            var m = new MeshBuilder();
            Paint iron = Paint.Steel(0x3A3D46);
            for (int i = 0; i < 3; i++)
            {
                Quaternion q = Quaternion.Euler(0, i * 120, 0);
                m.Tube(new[] { q * new Vector3(0, 0.02f, 0.46f), q * new Vector3(0, 0.05f, 0.42f), q * new Vector3(0, 0.3f, 0.24f), q * new Vector3(0, 0.55f, 0.4f) }, 0.036f, 0.028f, iron, 8);
                m.Ball(q * new Vector3(0, 0.03f, 0.45f), new Vector3(0.07f, 0.035f, 0.07f), iron, 2);
            }
            m.Tube(Hoop(0.25f, 0.29f), 0.024f, 0.024f, iron, 8, 2);
            return m.Build("Fire stand");
        }

        static Vector3[] Hoop(float radius, float y)
        {
            var hoop = new Vector3[13];
            for (int i = 0; i < 13; i++) hoop[i] = Quaternion.Euler(0, i * 30, 0) * new Vector3(0, y, radius);
            return hoop;
        }

        /// <summary>An iron cart with a push bar at the back and a warning lamp. It drives along +Z.</summary>
        static Mesh Cart()
        {
            var m = new MeshBuilder();
            Paint iron = Paint.Steel(0x3A3D46), red = Paint.Enamel(0xA9232C), cream = Paint.Enamel(0xEFE6CF);
            m.Box(new Vector3(0, 0.29f, 0), new Vector3(0.52f, 0.09f, 0.84f), red, 0.03f);
            // Warning stripes along the sides.
            foreach (int s in new[] { -1, 1 })
            {
                for (int i = 0; i < 6; i++) m.Box(new Vector3(s * 0.262f, 0.29f, -0.35f + i * 0.14f), new Vector3(0.012f, 0.06f, 0.055f), cream, 0.004f, Quaternion.Euler(28, 0, 0));
                m.Tube(new[] { new Vector3(s * 0.2f, 0.3f, -0.4f), new Vector3(s * 0.2f, 0.62f, -0.56f), new Vector3(s * 0.17f, 0.74f, -0.62f), new Vector3(0, 0.76f, -0.63f) }, 0.022f, 0.022f, iron, 8);
                m.Cylinder(new Vector3(-0.36f, 0.16f, s * 0.29f), 0.022f, 0.022f, 0.72f, iron, 10, Quaternion.Euler(0, 0, -90));
            }
            m.Tube(Hoop(0.25f, 0.38f), 0.026f, 0.026f, iron, 8, 2);
            for (int i = 0; i < 4; i++) m.Tube(new[] { Quaternion.Euler(0, 45 + i * 90, 0) * new Vector3(0, 0.3f, 0.3f), Quaternion.Euler(0, 45 + i * 90, 0) * new Vector3(0, 0.58f, 0.41f) }, 0.024f, 0.02f, iron, 8, 1);
            m.Cylinder(new Vector3(0, 0.3f, 0.4f), 0.05f, 0.045f, 0.07f, iron, 12).Ball(new Vector3(0, 0.4f, 0.4f), new Vector3(0.045f, 0.055f, 0.045f), Paint.Light(0xFFB02E, 5), 2);
            return m.Build("Fire cart");
        }

        /// <summary>A spoked wheel around the X axis.</summary>
        static Mesh Wheel()
        {
            var m = new MeshBuilder();
            Paint iron = Paint.Steel(0x2E3038), brass = Paint.Steel(0xC98A3A);
            Quaternion side = Quaternion.Euler(0, 0, 90);
            var hoop = Hoop(0.135f, 0);
            for (int i = 0; i < hoop.Length; i++) hoop[i] = side * hoop[i];
            m.Tube(hoop, 0.026f, 0.026f, iron, 8, 2);
            for (int i = 0; i < 6; i++) m.Tube(new[] { Vector3.zero, Quaternion.Euler(i * 60, 0, 0) * new Vector3(0, 0.13f, 0) }, 0.014f, 0.012f, brass, 6, 1);
            m.Ball(Vector3.zero, new Vector3(0.045f, 0.035f, 0.035f), brass, 2);
            return m.Build("Cart wheel");
        }

        // ---- State ----

        /// <summary>Jumps to the state of a new or loaded game.</summary>
        public void Bind(Game g)
        {
            game = g;
            if (heaters == null) Place();
            for (int i = 0; i < heaters.Length; i++)
            {
                Heater h = heaters[i];
                Brazier b = g.Braziers[i];
                h.At = new Vector3(b.X, 0, b.Z);
                if (h.Trail != null) h.Trail.Clear();
                h.Cold = h.Off = false;
                h.Hop = 1;
                h.Near = 0;
                h.Lick = Vector3.zero;
                h.Yaw = h.TiltX = h.TiltZ = new Spring();
                h.Yaw.Value = Mathf.Atan2(-b.Z, b.X) * Mathf.Rad2Deg;
                h.Lit = new Spring { Value = 1 };
            }
            flames.Clear();
            smoke.Clear();
            g.Doused += Douse;
        }

        void Place()
        {
            Mesh bowl = Bowl(), stand = Stand(), cart = Cart(), wheel = Wheel(), ring = Models.HeatRing(), head = Models.HeatRing(false), border = Border();
            heaters = new Heater[game.Braziers.Length];
            for (int i = 0; i < heaters.Length; i++)
            {
                Brazier b = game.Braziers[i];
                float r = b.Radius;
                var h = new Heater { Cart = b.Swing > 0, Size = r * Tuning.FireSize, Seed = i * 3.1f, Coals = new Material(Kit.Surface), Wheels = new Transform[b.Swing > 0 ? 4 : 0] };
                h.Root = Kit.Make("Heater", h.Cart ? cart : stand, transform);
                h.Root.localScale = Vector3.one * h.Size;
                for (int k = 0; k < h.Wheels.Length; k++) h.Wheels[k] = Kit.Make("Wheel", wheel, h.Root, new Vector3(k % 2 == 0 ? -0.33f : 0.33f, 0.16f, k < 2 ? -0.29f : 0.29f));
                h.Bowl = Kit.Make("Fire bowl", bowl, transform);
                h.Bowl.GetComponent<MeshRenderer>().sharedMaterial = h.Coals;
                h.Bowl.localScale = Vector3.one * h.Size;
                // A fire on wheels has no bank of snow around it: it would lie across its own trail.
                h.Ring = Kit.Make("Heat ring", h.Cart ? head : ring, transform, default, ground);
                if (h.Cart) h.Trail = new Trail(b, transform, ground);
                h.Ring.localScale = new Vector3(r, 0.4f, r);
                h.Edge = Kit.Make("Heat border", border, transform, default, edgeLight);
                h.Edge.localScale = Vector3.one * r;
                // Each thaw is turned its own way, and stays so while its cart drives.
                h.Ring.localRotation = h.Edge.localRotation = Quaternion.Euler(0, h.Seed * 71, 0);
                h.Light = Kit.Group("Fire light", transform).gameObject.AddComponent<Light>();
                world.AddLight(h.Light, new Color(1, 0.45f, 0.14f), r * 5, r * r * 2.5f, true, h.Size * 0.65f);
                heaters[i] = h;
            }
        }

        void Douse(int i)
        {
            Heater h = heaters[i];
            var push = new Vector3(game.VelocityX, 0, game.VelocityZ);
            Vector3 way = push.sqrMagnitude > 0.01f ? push.normalized : (h.At - world.Ball.Centre).normalized, at = h.Bowl.position + Vector3.up * h.Size * 0.3f;
            float s = h.Size;
            h.Cold = h.Off = true;
            h.Hop = 0;
            h.Lit = new Spring();
            h.TiltX.Velocity += way.z * 260;
            h.TiltZ.Velocity -= way.x * 260;
            h.Body = new Body { At = h.Bowl.position + h.Bowl.rotation * BowlMiddle * s, Turn = h.Bowl.rotation, Half = new Vector3(0.4f, 0.18f, 0.4f) * s, Grip = 0.45f, Bounce = 0.38f, Speed = push * 0.8f + way * 1.5f + Vector3.up * (2.5f + Mathf.Sqrt(s) * 1.6f), Spin = Vector3.Cross(Vector3.up, way) * (7 / Mathf.Sqrt(s)) + Random.insideUnitSphere * 2 };
            // The steam goes up like a bomb, then hangs around.
            Effects.Snow.Burst(30, at, s * 0.4f, Vector3.up * (3 + s * 2.4f), 3 + s * 2.4f, s * 0.7f, 1.2f, Effects.Powder(0.6f));
            Effects.Mist.Burst(13, at, s * 0.6f, Vector3.up * (2 + s * 1.6f), 1.2f + s * 1.3f, s * 1.5f, 2.6f, Effects.Powder(0.2f));
            Effects.Sparks.Burst(40, at, s * 0.3f, way * 3 + Vector3.up * (2 + s), 3 + s, 0.05f + s * 0.05f, 1.2f, new Color(1, 0.5f, 0.15f, 1));
            Effects.Scatter(Bit.Coal, 13, at, s * 0.25f, push * 0.8f + way * 2 + Vector3.up * (2.5f + s * 0.5f), 1.6f + s * 0.5f, s * 0.14f, 6);
            Sound.PlayAt("Burst", at, 1, 1.7f, 5 + s * 2, 0);
            Sound.PlayAt("Burst", at, 0.9f, 0.6f, 5 + s * 2, 0);
            Sound.PlayAt("Metal", at, 1, 0.8f - Mathf.Min(0.3f, s * 0.05f), 5 + s * 2, 0);
            Effects.Jolt(at, 1.5f + s * 1.5f);
        }

        // ---- Every frame ----

        readonly Vector4[] thaws = new Vector4[160];

        void Thaw()
        {
            int n = 0;
            for (int i = 0; i < heaters.Length && n < thaws.Length; i++)
                if (game.Braziers[i].Burning) thaws[n++] = new Vector4(heaters[i].At.x, heaters[i].At.z, game.Braziers[i].Radius, 0);
            // Where a trail crosses an avenue, its banks sink as well.
            foreach (Heater h in heaters)
                if (h.Trail != null) h.Trail.AcrossRoads(thaws, ref n);
            Shader.SetGlobalVectorArray("_Thaws", thaws);
            Shader.SetGlobalFloat("_ThawCount", n);
        }

        /// <summary>
        /// What a fire on wheels leaves behind: its round, thawed where it has lately been and filling with snow from both sides.
        /// The round never changes, so this is one strip along it that opens and closes, with no overlapping patches.
        /// </summary>
        class Trail
        {
            /// <summary>Seconds until the snow has closed again.</summary>
            const float Fill = 25;

            readonly Mesh mesh;
            readonly GameObject shown;
            readonly Vector3[] points, built;
            /// <summary>For each corner of the mesh: the station along the round, and its place across, in half widths of the thaw.</summary>
            readonly int[] station;
            readonly float[] across;
            readonly Vector3[] middle, side;
            readonly double[] passed;
            readonly float[] open;
            readonly float radius;
            double drawn = -1;

            public Trail(Brazier b, Transform parent, Material ground)
            {
                radius = b.Radius;
                int n = Mathf.Max(4, Mathf.CeilToInt(2 * b.Swing * b.Distance / (b.Radius * 0.3f)));
                middle = new Vector3[n + 1];
                side = new Vector3[n + 1];
                passed = new double[n + 1];
                open = new float[n + 1];
                float spare = b.Radius * 0.3f / b.Distance;
                for (int k = 0; k <= n; k++)
                {
                    float a = b.Angle + Mathf.Lerp(-b.Swing - spare, b.Swing + spare, k / (float)n);
                    side[k] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    middle[k] = side[k] * b.Distance;
                }
                var m = new MeshBuilder();
                Paint slush = Paint.Plain(0x99909E, 0.55f), earth = Paint.Stone(0x6B5A55);
                for (int k = 0; k < n; k++)
                {
                    // Slush lies lower than earth, the trail's and the head's alike, so that where they meet no line of slush runs through.
                    Strip(m, k, 0.7f, 0.016f, slush);
                    Strip(m, k, 0.54f, 0.024f, earth);
                }
                mesh = m.Build("Thawed trail");
                points = mesh.vertices;
                built = mesh.vertices;
                station = new int[built.Length];
                across = new float[built.Length];
                for (int i = 0; i < built.Length; i++)
                {
                    Vector3 v = built[i];
                    float turn = Mathf.DeltaAngle(b.Angle * Mathf.Rad2Deg, Mathf.Atan2(v.z, v.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    station[i] = Mathf.Clamp(Mathf.RoundToInt(Mathf.InverseLerp(-b.Swing - spare, b.Swing + spare, turn) * n), 0, n);
                    across[i] = (new Vector2(v.x, v.z).magnitude - b.Distance) / b.Radius;
                }
                Transform t = Kit.Make("Thawed trail", mesh, parent, default, ground);
                shown = t.gameObject;
                Clear();

                void Strip(MeshBuilder into, int k, float half, float y, Paint paint)
                {
                    Vector3 up = Vector3.up * y, a = middle[k] + up, c = middle[k + 1] + up;
                    into.Quad(a + side[k] * half * radius, a - side[k] * half * radius, c - side[k + 1] * half * radius, c + side[k + 1] * half * radius, paint);
                }
            }

            public void Clear()
            {
                for (int k = 0; k < passed.Length; k++) { passed[k] = -Fill; open[k] = 0; }
                drawn = -1;
                shown.SetActive(false);
            }

            public void Tick(Vector3 at, bool burning, double now, float gap)
            {
                if (burning)
                    for (int k = 0; k < middle.Length; k++)
                        if ((middle[k] - at).sqrMagnitude < radius * radius * 0.09f) passed[k] = now;
                // Snow fills slowly: a few looks a second are enough, and none from far away.
                if (now - drawn < 0.1 && now >= drawn) return;
                drawn = now;
                bool any = false;
                for (int k = 0; k < open.Length; k++)
                {
                    float left = Mathf.Clamp01(1 - (float)(now - passed[k]) / Fill);
                    open[k] = Mathf.Pow(left, 0.6f);
                    any |= left > 0;
                }
                any &= gap < 220;
                shown.SetActive(any);
                if (!any) return;
                for (int i = 0; i < points.Length; i++)
                {
                    int k = station[i];
                    // Ragged edges, fixed to the ground. A closed stretch sinks under the snow.
                    float wide = open[k] * (1 + 0.1f * Mathf.Sin(k * 0.55f) + 0.06f * Mathf.Sin(k * 1.25f + 1));
                    points[i] = middle[k] + side[k] * (across[i] * radius * wide) + Vector3.up * (open[k] > 0 ? built[i].y : -0.1f);
                }
                mesh.vertices = points;
            }

            public void AcrossRoads(Vector4[] into, ref int n)
            {
                for (int k = 0; k < open.Length && n < into.Length; k += 2)
                    if (open[k] > 0.1f && Mathf.Min(Mathf.Abs(middle[k].x), Mathf.Abs(middle[k].z)) < 4 + radius)
                        into[n++] = new Vector4(middle[k].x, middle[k].z, radius * 0.7f * open[k], 0);
            }
        }

        public void Tick(Frame f)
        {
            float dt = f.Dt, height = Mathf.Max(0, f.Eye.y - 3), loud = 0;
            time += dt;
            edgeLight.SetColor("_Tint", Color.white * (1.5f + 0.45f * Mathf.Sin(time * 2.4f)));
            Heater loudest = null;
            next += dt;
            bool emits = next > 0.04f;
            if (emits) next = Mathf.Min(next - 0.04f, 0.04f);
            for (int i = 0; i < heaters.Length; i++)
            {
                Heater h = heaters[i];
                Brazier b = game.Braziers[i];
                float gap = Vector3.Distance(h.At, f.Eye);
                Drive(h, b, dt, gap);
                Bowl(h, b, dt);
                if (h.Cold && b.Burning) Relight(h);
                float lit = Mathf.Max(0, h.Lit.To(b.Burning ? 1 : 0, 1.3f, 0.3f, dt));
                bool hot = b.Burning;
                if (h.Trail != null) h.Trail.Tick(h.At, hot, game.S.PlaySeconds, gap);
                if (h.Ring.gameObject.activeSelf != hot) { h.Ring.gameObject.SetActive(hot); h.Edge.gameObject.SetActive(hot); }
                h.Ring.localPosition = h.At + Vector3.up * 0.02f;
                h.Edge.localPosition = h.At + Vector3.up * 0.09f;
                h.Light.transform.localPosition = h.At + Vector3.up * b.Radius * 0.7f + h.Lick * 0.3f;
                // The world has just set the light for this frame.
                h.Light.intensity *= lit * (1 + 0.5f * h.Near);
                h.Coals.SetFloat("_GlowScale", Mathf.Lerp(h.Coals.GetFloat("_GlowScale"), hot ? lit * (0.85f + 0.3f * Mathf.PerlinNoise(time * 3, h.Seed)) : 0, Kit.Damp(hot ? 10 : 0.8f, dt)));
                if (!hot) continue;
                float share = b.Radius / Mathf.Max(0.1f, gap);
                if (share > loud) { loud = share; loudest = h; }
                if (gap > 70 + b.Radius * 14 + height * 4) continue;
                Reach(h, b, f);
                Burn(h, lit, gap, emits);
            }
            halos.Show();
            Thaw();
            if (loudest != null) Sound.Fire(loudest.At + Vector3.up * loudest.Size, loudest.Size * (1.1f + 0.8f * loudest.Near));
        }

        /// <summary>Where the heater is and how it leans. Carts turn on the spot at the end of their round and sway while they do.</summary>
        void Drive(Heater h, Brazier b, float dt, float gap)
        {
            var goal = new Vector3(b.X, 0, b.Z);
            if (dt <= 0) return;
            Vector3 before = h.At;
            // The rules move it 60 times a second; the picture glides after it.
            if (!h.Cold) h.At = Vector3.Lerp(h.At, goal, Kit.Damp(20, dt));
            else if (h.Hop >= 1) h.At = Vector3.Lerp(h.At, goal, Mathf.Clamp01(dt / Mathf.Max(dt, b.Out - 0.3f)));
            Vector3 moved = h.At - before;
            if (h.Cart)
            {
                float pace = moved.magnitude / dt, yaw = h.Yaw.Value;
                if (pace > 0.15f) h.Yaw.To(yaw + Mathf.DeltaAngle(yaw, Mathf.Atan2(moved.x, moved.z) * Mathf.Rad2Deg), 0.55f, 0.45f, dt);
                Quaternion roll = Quaternion.Euler(moved.magnitude / (h.Size * 0.16f) * Mathf.Rad2Deg, 0, 0);
                foreach (Transform w in h.Wheels) w.localRotation *= roll;
                h.Squeak -= dt * pace;
                if (h.Squeak < 0 && gap < 14 + h.Size * 6)
                {
                    h.Squeak = h.Size * Random.Range(0.9f, 1.6f);
                    Sound.PlayAt("Servo", h.At, 0.13f, Random.Range(1.3f, 1.7f), 2 + h.Size, 0.15f);
                    // A bump in the road.
                    h.TiltX.Velocity += Random.Range(-28f, 28f);
                    h.TiltZ.Velocity += Random.Range(-22f, 22f);
                }
            }
            // A flame that reaches for the ball pulls its cart along a little.
            Quaternion turn = Quaternion.Euler(0, h.Yaw.Value, 0);
            Vector3 lean = h.Lick / h.Size * 5;
            float x = h.TiltX.To(lean.z, 2.4f / Mathf.Sqrt(h.Size), 0.14f, dt), z = h.TiltZ.To(-lean.x, 2.4f / Mathf.Sqrt(h.Size), 0.14f, dt);
            float corner = h.Cart ? Mathf.Clamp(h.Yaw.Velocity * 0.09f, -13, 13) : 0;
            h.Root.SetPositionAndRotation(h.At, Quaternion.Euler(Mathf.Clamp(x, -30, 30), 0, Mathf.Clamp(z, -30, 30)) * turn * Quaternion.Euler(0, 0, corner));
        }

        /// <summary>The bowl sits on its heater, tumbles through the snow, or hops back.</summary>
        void Bowl(Heater h, Brazier b, float dt)
        {
            Vector3 seat = h.Root.TransformPoint(Seat);
            Quaternion rest = h.Root.rotation;
            if (h.Hop >= 1 || !h.Off) { h.Bowl.SetPositionAndRotation(seat, rest); return; }
            if (h.Hop <= 0 && b.Out > (h.Cart ? CartBack : StandBack))
            {
                h.Body.Avoid(world.Ball.Centre, world.Ball.Here ? world.Ball.Diameter * 0.5f : 0, new Vector3(game.VelocityX, 0, game.VelocityZ));
                float hit = h.Body.Step(dt);
                if (hit > 1.6f)
                {
                    Sound.PlayAt("Metal", h.Body.At, Mathf.Clamp01(hit * 0.13f), 0.95f - Mathf.Min(0.3f, h.Size * 0.05f), 4 + h.Size, 0.06f);
                    Effects.Snow.Burst(4, h.Body.At, h.Size * 0.3f, Vector3.up, 1, 0.3f * h.Size, 0.8f, Effects.Powder(0.5f));
                }
                if (Random.value < dt * 5 && b.Out > 25) Effects.Mist.Spawn(h.Body.At, Vector3.up * 0.8f, h.Size * 0.8f, 2.5f, Effects.Powder(0.22f));
                h.Bowl.SetPositionAndRotation(h.Body.At - h.Body.Turn * BowlMiddle * h.Size, h.Body.Turn);
                return;
            }
            if (h.Hop <= 0) { h.HopFrom = h.Bowl.position; h.HopTurn = h.Bowl.rotation; Sound.PlayAt("Spring", h.HopFrom, 0.7f, 0.8f, 4 + h.Size); }
            h.Hop += dt / HopSeconds;
            float u = Mathf.Clamp01(h.Hop);
            h.Bowl.SetPositionAndRotation(Vector3.Lerp(h.HopFrom, seat, Kit.Smooth(u)) + Vector3.up * h.Size * 4.4f * u * (1 - u), Quaternion.AngleAxis(360 * (1 - Kit.Smooth(u)), rest * Vector3.right) * Quaternion.Slerp(h.HopTurn, rest, Kit.Smooth(u * 1.4f)));
            if (u < 1) return;
            h.Off = false;
            h.TiltX.Velocity += 90;
            Sound.PlayAt("Metal", seat, 0.8f, 0.7f, 4 + h.Size);
        }

        void Relight(Heater h)
        {
            h.Cold = h.Off = false;
            h.Hop = 1;
            h.Lit = new Spring { Velocity = 9 };
            Vector3 at = h.At + Vector3.up * h.Size * 0.8f;
            for (int i = 0; i < 26; i++)
                flames.Spawn(at + Random.insideUnitSphere * h.Size * 0.25f, (Vector3.up * Random.Range(1.5f, 4) + Random.insideUnitSphere * 1.3f) * h.Size, h.Size * Random.Range(0.3f, 0.7f), Random.Range(0.4f, 0.8f), new Color(1, Random.Range(0.3f, 0.5f), 0.1f, 0.5f));
            Effects.Snow.Burst(12, h.At, h.Size, Vector3.up * 0.4f, h.Size * 2, h.Size * 0.6f, 1, Effects.Powder(0.4f));
            Sound.PlayAt("Burst", at, 0.9f, 0.5f, 5 + h.Size * 2, 0);
        }

        /// <summary>The closer the ball, the longer the flames that lean towards it.</summary>
        void Reach(Heater h, Brazier b, Frame f)
        {
            Vector3 to = f.BallCentre - h.At;
            to.y = 0;
            float far = to.magnitude, near = f.HasBall ? Mathf.Clamp01(1 - (far - f.Diameter * 0.5f - b.Radius * Tuning.FireBowl) / (b.Radius * 1.25f)) : 0;
            h.Near = Mathf.Lerp(h.Near, near, Kit.Damp(6, f.Dt));
            h.Lick = Vector3.Lerp(h.Lick, far > 0.01f ? to / far * (h.Size * 1.5f * near) : Vector3.zero, Kit.Damp(5, f.Dt));
            if (near > 0.15f && f.Dt > 0) Sound.PlayAt("Burst", h.At, 0.16f * near, 2, 3 + h.Size, 0.32f);
        }

        void Burn(Heater h, float lit, float gap, bool emits)
        {
            Vector3 foot = h.Root.TransformPoint(new Vector3(0, 0.66f, 0));
            int tongues = gap < 45 + h.Size * 8 ? 7 : 4;
            for (int k = 0; k < tongues; k++)
            {
                float a = k * 2.4f + h.Seed, off = k == 0 ? 0 : 0.2f, beat = time * (2.6f + k * 0.37f) + h.Seed * k;
                float tall = h.Size * lit * (k == 0 ? 1.75f : 1.15f) * (0.72f + 0.6f * Mathf.PerlinNoise(beat, k + h.Seed)) * (1 + 0.45f * h.Near), wide = h.Size * (k == 0 ? 1.15f : 0.8f) * Mathf.Sqrt(lit);
                Vector3 up = Vector3.up * tall + h.Lick * (0.7f + 0.3f * Mathf.Sin(beat * 1.9f)) + new Vector3(Mathf.Sin(beat * 1.7f), 0, Mathf.Cos(beat * 1.3f)) * (h.Size * 0.16f) + Vector3.left * h.Size * 0.12f;
                Vector3 at = foot + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (off * h.Size);
                // Sheared, not turned: the foot stays flat in the bowl while the tip leans.
                Graphics.RenderMesh(flameLook, tongue, 0, new Matrix4x4(new Vector4(wide, 0, 0, 0), up, new Vector4(0, 0, wide, 0), new Vector4(at.x, at.y, at.z, 1)));
            }
            // Seen as a fire from the other end of the village.
            halos.Add(foot + Vector3.up * h.Size * 0.6f, Mathf.Max(h.Size * 3.4f, gap * 0.04f), new Color(1, 0.42f, 0.06f, (0.1f + 0.08f * h.Near) * lit));
            if (!emits) return;
            Vector2 spot = Random.insideUnitCircle * h.Size * 0.3f;
            Vector3 from = foot + new Vector3(spot.x, 0.2f * h.Size, spot.y);
            if (Random.value < 0.45f) flames.Spawn(from, new Vector3(Random.Range(-0.6f, 0.4f), Random.Range(1.6f, 3), Random.Range(-0.5f, 0.5f)) * h.Size + h.Lick, h.Size * Random.Range(0.03f, 0.07f), Random.Range(0.9f, 1.8f), new Color(1, 0.55f, 0.18f, 1));
            if (h.Near > 0.2f) flames.Spawn(from, h.Lick * Random.Range(1.6f, 2.6f) + Vector3.up * h.Size * Random.Range(0.4f, 1.3f), h.Size * Random.Range(0.25f, 0.5f), Random.Range(0.3f, 0.55f), new Color(1, Random.Range(0.25f, 0.42f), 0.08f, 0.4f * h.Near));
            if (Random.value < 0.14f) smoke.Spawn(foot + Vector3.up * h.Size * 1.9f, new Vector3(-0.5f, 1.2f, 0.15f) * Mathf.Sqrt(h.Size), h.Size * 1.2f, 3.5f, new Color(0.2f, 0.2f, 0.27f, 0.2f));
        }
    }
}
