using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>The ice walls around the closed areas. When an area opens, its wall cracks, trembles and comes down in a wave that runs both ways from the player.</summary>
    public class IceWalls : MonoBehaviour
    {
        const int Shapes = 5, Sectors = 10;
        /// <summary>From the first crack to the first block that falls, and how long a block takes to grow back.</summary>
        const float CrackSeconds = 1.5f, GrowSeconds = 0.9f;

        enum State { Closed, Opening, Open, Growing }

        struct Block
        {
            public Vector3 At;
            public Quaternion Turn;
            public int Shape;
            /// <summary>0 at the start of the wave, 1 where its two ends meet.</summary>
            public float Order, Seed;
            public bool Gone;
        }

        class Ring
        {
            public GameObject Whole;
            public Block[] Blocks;
            public Mesh[] Ice, Cracks;
            public Transform Shine;
            public State State;
            public float Age, Cross, Tall, Radius;
            public Vector3 Start;
            public int Fallen;
        }

        /// <summary>Glossy, with a cold glow where it turns away from the eye. Also used for shards.</summary>
        public static Material Glass;

        Game game;
        Material crackLight;
        Light chill;
        RenderParams iceLook, crackLook;
        readonly List<Ring> rings = new List<Ring>();
        readonly Matrix4x4[][] poses = new Matrix4x4[Shapes][], crackPoses = new Matrix4x4[Shapes][];
        readonly int[] used = new int[Shapes], cracksUsed = new int[Shapes];

        public static float Height(int ring) { return 3.2f + ring * 1.6f; }

        /// <summary>Ice that is lit from within.</summary>
        public static Paint Ice(int hex, float glow)
        {
            Paint p = Paint.Ice(hex);
            p.Glow = glow;
            return p;
        }

        public void Build()
        {
            Glass = new Material(Kit.Surface);
            Glass.SetColor("_Rim", new Color(0.16f, 0.42f, 0.62f));
            crackLight = new Material(Kit.Surface);
            iceLook = new RenderParams(Glass) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 700), shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
            crackLook = new RenderParams(crackLight) { worldBounds = iceLook.worldBounds, shadowCastingMode = ShadowCastingMode.Off };
            for (int k = 0; k < Shapes; k++) { poses[k] = new Matrix4x4[128]; crackPoses[k] = new Matrix4x4[128]; }
            for (int ring = 0; ring < Tuning.RingOuter.Length - 1; ring++) rings.Add(Wall(ring));
            chill = Kit.Group("Ice light", transform).gameObject.AddComponent<Light>();
            chill.type = LightType.Point;
            chill.color = new Color(0.35f, 0.72f, 1);
            chill.shadows = LightShadows.None;
        }

        Ring Wall(int ring)
        {
            float r = Tuning.RingOuter[ring] + 0.6f, h = Height(ring);
            int n = Mathf.RoundToInt(2 * Mathf.PI * r / (2.2f + ring * 0.9f));
            float wide = 2 * Mathf.PI * r / n * 1.1f, deep = 1.1f + ring * 0.2f;
            var made = new Ring { Blocks = new Block[n], Ice = new Mesh[Shapes], Cracks = new Mesh[Shapes], Tall = h, Radius = r, Cross = 1.7f + ring * 0.75f };
            for (int k = 0; k < Shapes; k++)
            {
                var one = new MeshBuilder();
                Column(one, ring * 10 + k, wide, h, deep);
                made.Ice[k] = one.Build("Ice block");
                made.Cracks[k] = Cracks(ring * 10 + k, wide, h, deep);
            }
            Transform whole = Kit.Group("Ice wall " + ring, transform);
            made.Whole = whole.gameObject;
            var random = new System.Random(ring);
            var part = new List<CombineInstance>();
            for (int i = 0; i < n; i++)
            {
                float a = i * 360f / n;
                var b = new Block
                {
                    At = Quaternion.Euler(0, a, 0) * Vector3.forward * r + Vector3.down * 0.3f * (float)random.NextDouble(),
                    Turn = Quaternion.Euler(0, a + random.Next(-8, 8), random.Next(-4, 4)), Shape = random.Next(Shapes), Seed = (float)random.NextDouble()
                };
                made.Blocks[i] = b;
                // The standing wall is a few big pieces; single blocks are only drawn while it moves.
                part.Add(new CombineInstance { mesh = made.Ice[b.Shape], transform = Matrix4x4.TRS(b.At, b.Turn, Vector3.one) });
                if ((i + 1) * Sectors / n == i * Sectors / n) continue;
                var piece = new Mesh { name = "Ice wall", indexFormat = IndexFormat.UInt32 };
                piece.CombineMeshes(part.ToArray());
                Kit.Make("Part", piece, whole).GetComponent<MeshRenderer>().sharedMaterial = Glass;
                part.Clear();
            }
            made.Shine = Kit.Make("Inner glow", Curtain(r - deep * 0.5f - 0.35f, h * 0.95f), whole, default, Kit.Glow);
            return made;
        }

        /// <summary>One stack of hewn ice with a snow cap and icicles. Its inner face looks along -Z.</summary>
        static void Column(MeshBuilder m, int seed, float wide, float high, float deep)
        {
            var random = new System.Random(seed);
            float tall = high * (0.8f + 0.09f * (seed % 5)), y = -0.35f;
            int pieces = 2 + seed % 2;
            int[] tints = { 0x7FB6DC, 0x9ACBEA, 0x6FA5D2 };
            for (int i = 0; i < pieces; i++)
            {
                float part = (tall + 0.35f) / pieces * (0.9f + 0.2f * (float)random.NextDouble());
                if (i == pieces - 1) part = tall - y;
                // Deeper ice glows more: the light sits at the foot of the wall.
                Paint ice = Ice(tints[(seed + i) % 3], 0.2f - 0.12f * i / pieces);
                float w = wide * (1 - 0.05f * i) * (0.94f + 0.08f * (float)random.NextDouble()), d = deep * (1 - 0.1f * i);
                var centre = new Vector3(((float)random.NextDouble() - 0.5f) * wide * 0.06f, y + part * 0.5f, ((float)random.NextDouble() - 0.5f) * deep * 0.16f);
                m.Box(centre, new Vector3(w, part * 1.02f, d), ice.Frosted(), 0.13f + high * 0.012f, Quaternion.Euler(0, ((float)random.NextDouble() - 0.5f) * 7, 0));
                // Hewn faces: big planes of the same ice that lean a little, so each catches the light differently.
                for (int k = 0; k < 2; k++)
                {
                    float s = k == 0 ? -1 : 1;
                    m.Box(centre + new Vector3(s * w * 0.21f, part * 0.12f * ((float)random.NextDouble() - 0.5f), -d * 0.5f + 0.12f), new Vector3(w * 0.5f, part * (0.62f + 0.25f * (float)random.NextDouble()), 0.4f), ice, 0.16f, Quaternion.Euler(random.Next(-5, 6), s * random.Next(3, 13), random.Next(-7, 8)));
                }
                y += part;
                if (i == pieces - 1) break;
                for (int k = 0; k < 3; k++) Icicle(new Vector3(w * (-0.36f + 0.36f * k + 0.1f * (float)random.NextDouble()), y - 0.02f, -d * 0.5f - 0.04f), part * (0.14f + 0.16f * (float)random.NextDouble()));
            }
            // The snow cap hangs over the edge a little.
            float cap = 0.12f + high * 0.022f;
            m.Ball(new Vector3(-wide * 0.17f, tall, 0), new Vector3(wide * 0.38f, cap * 1.5f, deep * 0.55f), Paint.Snow(), 3, 0.08f, 2);
            m.Ball(new Vector3(wide * 0.2f, tall - cap * 0.2f, -deep * 0.05f), new Vector3(wide * 0.34f, cap * 1.25f, deep * 0.56f), Paint.Snow(), 3, 0.08f, 3);
            for (int k = 0; k < 4; k++) Icicle(new Vector3(wide * (-0.38f + 0.24f * k + 0.08f * (float)random.NextDouble()), tall - cap * 0.6f, -deep * 0.5f), high * (0.07f + 0.11f * (float)random.NextDouble()));
            m.Ball(new Vector3(0, -0.02f, -deep * 0.55f), new Vector3(wide * 0.56f, 0.14f + high * 0.02f, 0.4f), Paint.Snow(), 2, 0.12f);

            void Icicle(Vector3 top, float length)
            {
                m.Lathe(top, new[] { new Vector2(0, -length), new Vector2(length * 0.045f, -length * 0.6f), new Vector2(length * 0.09f, -length * 0.2f), new Vector2(length * 0.12f, 0) }, Ice(0xC9EAFB, 0.25f), 7);
            }
        }

        /// <summary>Jagged lines of light on the inner face, from the foot upwards.</summary>
        static Mesh Cracks(int seed, float wide, float high, float deep)
        {
            var m = new MeshBuilder();
            var random = new System.Random(seed + 500);
            Paint light = Paint.Light(0x9FE4FF, 5);
            float z = -deep * 0.5f - 0.06f, thick = 0.014f + high * 0.0035f;
            var at = new Vector3(((float)random.NextDouble() - 0.5f) * wide * 0.4f, 0.05f, z);
            float step = high * 0.12f;
            while (at.y < high * 0.86f)
            {
                Vector3 to = at + new Vector3(((float)random.NextDouble() - 0.5f) * step * 1.7f, step * (0.6f + 0.7f * (float)random.NextDouble()), 0);
                to.x = Mathf.Clamp(to.x, -wide * 0.42f, wide * 0.42f);
                m.Tube(new[] { at, to }, thick, thick * 0.85f, light, 5, 1);
                if (random.NextDouble() < 0.75)
                {
                    float s = random.NextDouble() < 0.5 ? -1 : 1;
                    Vector3 a = to + new Vector3(s * step * 0.7f, step * 0.35f, 0), b = a + new Vector3(s * step * 0.45f, step * (0.7f * (float)random.NextDouble() - 0.1f), 0);
                    m.Tube(new[] { to, a }, thick * 0.7f, thick * 0.5f, light, 5, 1).Tube(new[] { a, b }, thick * 0.5f, thick * 0.15f, light, 5, 1);
                }
                at = to;
            }
            return m.Build("Cracks");
        }

        /// <summary>A faint sheet of light just in front of the wall, bright at the foot.</summary>
        static Mesh Curtain(float r, float high)
        {
            const int sides = 96;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                Vector3 way = Quaternion.Euler(0, i * 360f / sides, 0) * Vector3.forward * r;
                for (int k = 0; k < 2; k++)
                {
                    vertices.Add(way + Vector3.up * k * high);
                    uvs.Add(new Vector2(0.5f, 0.55f + 0.45f * k));
                    colours.Add(new Color(0.2f, 0.55f, 0.9f, 0.085f));
                }
                if (i == sides) break;
                int n = i * 2;
                triangles.AddRange(new[] { n, n + 1, n + 3, n, n + 3, n + 2 });
            }
            var mesh = new Mesh { name = "Inner glow" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        /// <summary>Jumps to the state of a new or loaded game.</summary>
        public void Bind(Game g)
        {
            game = g;
            for (int i = 0; i < rings.Count; i++)
            {
                rings[i].State = i >= g.OpenRing ? State.Closed : State.Open;
                rings[i].Whole.SetActive(i >= g.OpenRing);
            }
        }

        /// <summary>The player has just replanted: every wall that is down grows back.</summary>
        public void Replanted()
        {
            var player = new Vector2(game.S.PlayerX, game.S.PlayerZ);
            foreach (Ring r in rings) if (r.State == State.Open || r.State == State.Opening) Begin(r, State.Growing, player);
        }

        static void Begin(Ring r, State state, Vector2 player)
        {
            r.State = state;
            r.Age = 0;
            r.Fallen = 0;
            r.Whole.SetActive(false);
            Vector3 way = player.sqrMagnitude > 0.01f ? new Vector3(player.x, 0, player.y).normalized : Vector3.back;
            r.Start = way * r.Radius;
            for (int i = 0; i < r.Blocks.Length; i++)
            {
                r.Blocks[i].Order = Vector3.Angle(way, new Vector3(r.Blocks[i].At.x, 0, r.Blocks[i].At.z)) / 180;
                r.Blocks[i].Gone = false;
            }
        }

        public void Tick(Frame f)
        {
            Ring next = null;
            for (int i = 0; i < rings.Count; i++)
            {
                Ring r = rings[i];
                if (i < game.OpenRing && (r.State == State.Closed || r.State == State.Growing))
                {
                    Begin(r, State.Opening, f.Player);
                    Sound.PlayAt("Ice", r.Start, 1, 0.55f, 14 + r.Radius * 0.5f);
                    Sound.PlayAt("Gong", r.Start, 0.5f, 0.6f, 14 + r.Radius * 0.5f);
                }
                if (r.State == State.Opening) Collapse(r, f);
                else if (r.State == State.Growing) Grow(r, f);
                if (next == null && r.State == State.Closed) next = r;
            }
            Chill(next, f);
        }

        /// <summary>One light follows the nearest piece of wall, so the ice shines wherever the player looks at it from close by.</summary>
        void Chill(Ring r, Frame f)
        {
            var eye = new Vector3(f.Eye.x, 0, f.Eye.z);
            float gap = r == null ? 999 : r.Radius - eye.magnitude, reach = 16 + (r == null ? 0 : r.Tall * 2.5f);
            chill.enabled = gap < reach && eye.sqrMagnitude > 1;
            if (!chill.enabled) return;
            chill.transform.position = eye.normalized * (r.Radius - 2.2f - r.Tall * 0.2f) + Vector3.up * r.Tall * 0.4f;
            chill.range = 6 + r.Tall * 2.2f;
            chill.intensity = (2 + r.Tall * r.Tall * 0.22f) * Mathf.Clamp01((reach - gap) / 8) * (0.9f + 0.1f * Mathf.Sin(Time.time * 0.8f));
        }

        // ---- Coming down ----

        void Collapse(Ring r, Frame f)
        {
            float before = r.Age;
            r.Age += f.Dt;
            float end = CrackSeconds + r.Cross + 1.6f;
            if (r.Age > end)
            {
                r.State = State.Open;
                return;
            }
            // The light in the cracks swells until the ice gives way.
            crackLight.SetFloat("_GlowScale", 0.5f + 1.3f * Kit.Smooth(r.Age / CrackSeconds) + 0.15f * Mathf.Sin(r.Age * 9));
            if (before < CrackSeconds && f.Dt > 0)
            {
                float u = r.Age / CrackSeconds;
                Effects.Jolt(r.Start, 0.6f * u * f.Dt * 60);
                if (Mathf.FloorToInt(before * 7) != Mathf.FloorToInt(r.Age * 7)) Sound.PlayAt("Ice", Front(r, r.Age / CrackSeconds, Random.value < 0.5f), 0.7f, 0.7f + 0.5f * u, 8 + r.Radius * 0.3f);
            }
            float topple = 0.55f + 0.05f * r.Tall;
            for (int i = 0; i < r.Blocks.Length; i++)
            {
                Block b = r.Blocks[i];
                if (b.Gone) continue;
                float cracked = Kit.Out((r.Age - b.Order * CrackSeconds * 0.8f) / 0.45f), falls = r.Age - CrackSeconds - b.Order * r.Cross - b.Seed * 0.22f;
                Vector3 at = b.At;
                Quaternion turn = b.Turn;
                if (falls < 0)
                {
                    // Trembles harder and harder the closer the wave comes.
                    float fear = cracked * Mathf.Clamp01(1.1f + falls * 0.8f);
                    turn = b.Turn * Quaternion.Euler(1.3f * fear * Mathf.Sin(r.Age * 47 + b.Seed * 40), 0, 1.5f * fear * Mathf.Sin(r.Age * 39 + b.Seed * 70));
                    at += Vector3.up * 0.03f * fear * Mathf.Abs(Mathf.Sin(r.Age * 31 + b.Seed * 20));
                }
                else
                {
                    float u = falls / topple;
                    if (u >= 1) { Shatter(r, b, f.Eye); r.Blocks[i].Gone = true; continue; }
                    // A short hop, then over: most fall inwards, some outwards, some just drop.
                    float drop = u * u;
                    if (b.Seed < 0.28f)
                    {
                        at += Vector3.down * r.Tall * 0.95f * drop;
                        turn = b.Turn * Quaternion.Euler(25 * (b.Seed - 0.14f) * 7 * drop, 30 * drop, 60 * (b.Seed - 0.14f) * 3 * drop);
                    }
                    else
                    {
                        float way = b.Seed < 0.8f ? -1 : 1;
                        turn = b.Turn * Quaternion.Euler(way * 84 * Mathf.Pow(u, 2.3f), 0, (b.Seed - 0.5f) * 40 * drop);
                        at += Vector3.up * 0.25f * Mathf.Sin(Mathf.Min(1, u * 2.2f) * Mathf.PI) + Vector3.down * 0.4f * drop;
                    }
                }
                Show(r, b.Shape, at, turn, cracked);
            }
            Flush(r);
        }

        /// <summary>Where the wave is right now on one of its two sides.</summary>
        static Vector3 Front(Ring r, float order, bool left)
        {
            return Quaternion.Euler(0, (left ? -180 : 180) * Mathf.Clamp01(order), 0) * r.Start + Vector3.up * r.Tall * 0.4f;
        }

        void Shatter(Ring r, Block b, Vector3 eye)
        {
            float h = r.Tall, near = Mathf.Clamp01(1.25f - Vector3.Distance(b.At, eye) / (60 + h * 14));
            Vector3 way = b.Seed < 0.28f ? Vector3.zero : b.Turn * Vector3.forward * (b.Seed < 0.8f ? -1 : 1);
            Vector3 middle = b.At + way * h * 0.5f + Vector3.up * 0.4f;
            // Blocks that crash and slide, with splinters around them.
            int chunks = Mathf.RoundToInt(3.4f * near), shards = Mathf.RoundToInt(2 + 5 * near);
            for (int k = 0; k < chunks + shards; k++)
            {
                bool chunk = k < chunks;
                Vector3 at = b.At + way * h * Random.Range(0.15f, 0.95f) + Vector3.up * Random.Range(0.3f, 0.9f) + Random.insideUnitSphere * 0.6f;
                Vector3 speed = way * Random.Range(1f, 4f + h * 0.5f) + Vector3.up * Random.Range(1f, chunk ? 2.5f : 3.5f + h * 0.4f) + Random.insideUnitSphere * 2.4f;
                Effects.Throw(chunk ? Bit.Block : Bit.Ice, at, speed, h * (chunk ? Random.Range(0.18f, 0.38f) : Random.Range(0.06f, 0.18f)), Random.Range(3f, 5f));
            }
            Effects.Snow.Burst(2 + Mathf.RoundToInt(4 * near), middle, h * 0.4f, Vector3.up * 1.2f + way, 1 + h * 0.25f, h * 0.34f, 1.3f, Effects.Powder(0.5f));
            Effects.Mist.Burst(1 + Mathf.RoundToInt(near), middle, h * 0.4f, Vector3.up * 0.4f, 0.8f, h * 0.8f, 3, new Color(0.5f, 0.68f, 0.9f, 0.22f));
            Effects.Sparks.Burst(Mathf.RoundToInt(5 * near), middle, h * 0.4f, Vector3.up * 2, 2.5f, 0.1f + h * 0.02f, 0.9f, new Color(0.6f, 0.88f, 1, 0.7f));
            Effects.Jolt(middle, h * 0.55f);
            r.Fallen++;
            Sound.PlayAt(r.Fallen % 3 == 0 ? "Slam" : "Ice", middle, 0.9f, Random.Range(0.6f, 0.95f), 8 + h * 2, 0.09f);
            if (r.Fallen % 4 == 0) Sound.PlayAt("Burst", middle, 0.7f, 0.7f, 8 + h * 2, 0.2f);
        }

        // ---- Growing back ----

        void Grow(Ring r, Frame f)
        {
            r.Age += f.Dt;
            float cross = r.Cross * 0.75f, wait = 0.7f;
            if (r.Age > wait + cross + GrowSeconds + 0.3f)
            {
                r.State = State.Closed;
                r.Whole.SetActive(true);
                return;
            }
            for (int i = 0; i < r.Blocks.Length; i++)
            {
                Block b = r.Blocks[i];
                float u = (r.Age - wait - b.Order * cross - b.Seed * 0.25f) / GrowSeconds;
                if (u <= 0) continue;
                if (!b.Gone)
                {
                    // Here it only means: has broken through the snow.
                    r.Blocks[i].Gone = true;
                    if (Vector3.Distance(b.At, f.Eye) < 90) Effects.Snow.Burst(3, b.At, r.Tall * 0.2f, Vector3.up * 1.5f, 1.2f, r.Tall * 0.25f, 1, Effects.Powder(0.5f));
                    if (i % 4 == 0) Sound.PlayAt("Ice", b.At, 0.6f, 1.2f, 6 + r.Tall, 0.12f);
                }
                Vector3 at = b.At + Vector3.down * r.Tall * 1.35f * (1 - Kit.OutBack(u, 1.3f));
                Show(r, b.Shape, at, b.Turn * Quaternion.Euler(0, 0, 5 * (1 - Mathf.Clamp01(u)) * Mathf.Sin(u * 14 + b.Seed * 9)), 0);
            }
            Flush(r);
        }

        // ---- Drawing single blocks ----

        void Show(Ring r, int shape, Vector3 at, Quaternion turn, float cracked)
        {
            if (used[shape] < poses[shape].Length) poses[shape][used[shape]++] = Matrix4x4.TRS(at, turn, Vector3.one);
            if (cracked > 0.01f && cracksUsed[shape] < crackPoses[shape].Length) crackPoses[shape][cracksUsed[shape]++] = Matrix4x4.TRS(at, turn, new Vector3(1, cracked, 1));
        }

        void Flush(Ring r)
        {
            for (int k = 0; k < Shapes; k++)
            {
                if (used[k] > 0) Graphics.RenderMeshInstanced(iceLook, r.Ice[k], 0, poses[k], used[k]);
                if (cracksUsed[k] > 0) Graphics.RenderMeshInstanced(crackLook, r.Cracks[k], 0, crackPoses[k], cracksUsed[k]);
                used[k] = cracksUsed[k] = 0;
            }
        }
    }
}
