using UnityEngine;
using UnityEngine.Rendering;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>What a flying piece is made of. Coal goes out and turns to dirt.</summary>
    public enum Bit { Snow, Splinter, Ice, Dirt, Needles, Block, Coal }

    /// <summary>
    /// A box that falls, bounces on its corners, tumbles, slides and comes to rest. The project has no physics module, and the
    /// ground is flat, so this small solver is all it needs.
    /// </summary>
    public struct Body
    {
        const float Gravity = 13, RimHeight = 0.45f;

        public Vector3 At, Speed, Half;
        /// <summary>Radians per second around each world axis.</summary>
        public Vector3 Spin;
        public Quaternion Turn;
        public float Grip, Bounce;
        public bool Asleep;
        float calm;

        public void Wake() { Asleep = false; calm = 0; }

        /// <summary>Advances the body and returns how hard it hit the ground in metres per second.</summary>
        public float Step(float dt)
        {
            if (Asleep || dt <= 0) return 0;
            Speed.y -= Gravity * dt;
            At += Speed * dt;
            Turn = Quaternion.AngleAxis(Spin.magnitude * Mathf.Rad2Deg * dt, Spin) * Turn;
            float reach = Half.magnitude, hit = 0, deepest = 0, floor = Floor();
            if (At.y - reach > floor) { calm = 0; return 0; }
            // Inverse inertia of a box, averaged over its axes.
            float light = 4.5f / (reach * reach);
            for (int i = 0; i < 8; i++)
            {
                Vector3 arm = Turn * new Vector3((i & 1) == 0 ? Half.x : -Half.x, (i & 2) == 0 ? Half.y : -Half.y, (i & 4) == 0 ? Half.z : -Half.z);
                float depth = floor - At.y - arm.y;
                if (depth <= 0) continue;
                deepest = Mathf.Max(deepest, depth);
                float fall = (Speed + Vector3.Cross(Spin, arm)).y;
                if (fall >= 0) continue;
                hit = Mathf.Max(hit, -fall);
                Vector3 lever = Vector3.Cross(arm, Vector3.up);
                float push = -fall * (fall < -1.2f ? 1 + Bounce : 1) / (1 + lever.sqrMagnitude * light);
                Speed.y += push;
                Spin += lever * (push * light);
                Vector3 slip = Speed + Vector3.Cross(Spin, arm);
                slip.y = 0;
                float pace = slip.magnitude;
                if (pace < 1e-4f) continue;
                slip /= pace;
                lever = Vector3.Cross(arm, slip);
                float drag = Mathf.Min(Grip * push, pace / (1 + lever.sqrMagnitude * light));
                Speed -= slip * drag;
                Spin -= lever * (drag * light);
            }
            if (deepest <= 0) { calm = 0; return 0; }
            At.y += deepest;
            Spin *= Mathf.Exp(-2.4f * dt);
            Speed *= Mathf.Exp(-0.5f * dt);
            calm = Speed.sqrMagnitude < 0.09f && Spin.sqrMagnitude < 0.5f ? calm + dt : 0;
            Asleep = calm > 0.25f;
            return hit;
        }

        /// <summary>Height of the ground below: snow, the stone rim of the basin, or its ice. The rim also stops things from the side.</summary>
        float Floor()
        {
            float r = Mathf.Sqrt(At.x * At.x + At.z * At.z), inner = Tuning.BasinRadius - 0.27f, outer = Tuning.BasinRadius + 0.27f;
            if (r > outer || r < 0.01f) return 0;
            if (r < inner) return 0.12f;
            if (At.y >= RimHeight) return RimHeight;
            var way = new Vector3(At.x / r, 0, At.z / r);
            float side = r > Tuning.BasinRadius ? 1 : -1, into = Vector3.Dot(Speed, way) * side;
            At += way * ((side > 0 ? outer : inner) - r);
            if (into < 0) Speed -= way * (side * into * 1.4f);
            return side > 0 ? 0 : 0.12f;
        }

        /// <summary>Something round on the ground shoves the body aside.</summary>
        public void Avoid(Vector3 centre, float radius, Vector3 moving)
        {
            float y = At.y - centre.y, wide = radius * radius - y * y;
            if (wide <= 0) return;
            float room = Mathf.Sqrt(wide) + Mathf.Min(Half.x, Mathf.Min(Half.y, Half.z));
            var away = new Vector3(At.x - centre.x, 0, At.z - centre.z);
            float gap = away.magnitude;
            if (gap >= room || gap < 1e-4f) return;
            away /= gap;
            At += away * (room - gap);
            float into = Vector3.Dot(Speed - moving, away);
            if (into >= 0) return;
            Speed -= away * (into * 1.35f);
            Speed.y += Mathf.Min(3, -into * 0.35f);
            Spin += Vector3.Cross(Vector3.up, away) * Mathf.Min(12, -into / Half.magnitude);
            Wake();
        }
    }

    /// <summary>Loose pieces and whole things that were thrown. Pieces of one kind are drawn together. In the end they melt away.</summary>
    public class Debris
    {
        struct Piece
        {
            public Bit Kind;
            public Body Body;
            public float Size, Age, Life;
        }

        struct Thing
        {
            public Mesh Mesh;
            public Body Body;
            public float Size, Age, Life;
        }

        const int Max = 900, Kinds = 7, Shown = 640, MaxThings = 48;

        // Half the size of each kind, how well it grips the snow and how much it bounces.
        static readonly Vector3[] Halves = { new Vector3(0.45f, 0.38f, 0.42f), new Vector3(0.1f, 0.07f, 0.52f), new Vector3(0.24f, 0.48f, 0.24f), new Vector3(0.45f, 0.36f, 0.4f), new Vector3(0.35f, 0.16f, 0.48f), new Vector3(0.45f, 0.32f, 0.38f), new Vector3(0.45f, 0.36f, 0.4f) };
        static readonly float[] Grips = { 0.7f, 0.5f, 0.13f, 0.7f, 0.8f, 0.16f, 0.5f }, Bounces = { 0.12f, 0.42f, 0.3f, 0.2f, 0.1f, 0.18f, 0.35f };

        readonly Piece[] pieces = new Piece[Max];
        readonly Thing[] things = new Thing[MaxThings];
        readonly Mesh[] shapes = new Mesh[Kinds];
        readonly Matrix4x4[][] poses = new Matrix4x4[Kinds][];
        readonly int[] used = new int[Kinds];
        readonly RenderParams[] looks = new RenderParams[Kinds];
        readonly Sprites embers;
        int count, oldest, thingCount, oldestThing;

        public Debris(Transform parent)
        {
            embers = new Sprites("Embers", parent, Kit.Glow, 200);
            shapes[0] = new MeshBuilder().Ball(Vector3.zero, new Vector3(0.5f, 0.42f, 0.46f), Paint.Snow(), 2, 0.2f, 1.6f).Build("Clod");
            shapes[1] = new MeshBuilder().Box(Vector3.zero, new Vector3(0.16f, 0.1f, 1.1f), Paint.Wood(0x9A6A42)).Box(new Vector3(0.09f, 0.02f, 0.3f), new Vector3(0.1f, 0.07f, 0.7f), Paint.Wood(0x7A5236), -1, Quaternion.Euler(0, 9, 0)).Build("Splinter");
            shapes[2] = new MeshBuilder().Lathe(Vector3.down * 0.5f, new[] { new Vector2(0, 0), new Vector2(0.24f, 0.22f), new Vector2(0.3f, 0.55f), new Vector2(0.12f, 0.9f), new Vector2(0, 1) }, IceWalls.Ice(0xA9D8F2, 0.3f), 5).Build("Shard");
            shapes[3] = new MeshBuilder().Ball(Vector3.zero, new Vector3(0.5f, 0.4f, 0.45f), Paint.Stone(0x4A3A30).Scaled(3), 1, 0.3f, 1.8f).Build("Dirt");
            var tuft = new MeshBuilder();
            for (int i = 0; i < 5; i++) tuft.Box(Vector3.zero, new Vector3(0.16f, 0.05f, 1), Paint.Needles().Frosted(0.6f), -1, Quaternion.Euler(i * 23 - 40, i * 41, 0));
            shapes[4] = tuft.Build("Needles");
            Paint ice = IceWalls.Ice(0x8CC2E6, 0.16f);
            shapes[5] = new MeshBuilder().Box(Vector3.zero, new Vector3(0.9f, 0.6f, 0.74f), ice.Frosted(), 0.09f).Box(new Vector3(0.12f, 0.06f, -0.05f), new Vector3(0.7f, 0.56f, 0.7f), ice, 0.12f, Quaternion.Euler(8, 21, -9)).Build("Block");
            shapes[6] = new MeshBuilder().Ball(Vector3.zero, new Vector3(0.5f, 0.4f, 0.45f), Paint.Light(0xFF5A16, 4), 1, 0.3f, 1.8f).Build("Coal");
            for (int k = 0; k < Kinds; k++)
            {
                poses[k] = new Matrix4x4[Shown];
                looks[k] = new RenderParams(k == (int)Bit.Ice || k == (int)Bit.Block ? IceWalls.Glass : Kit.Surface) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 2500), shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
            }
        }

        public void Clear() { count = thingCount = 0; }

        public void Throw(Bit kind, Vector3 at, Vector3 speed, float size, float life)
        {
            int i;
            if (count < Max) i = count++;
            else { i = oldest; oldest = (oldest + 1) % Max; }
            int k = (int)kind;
            pieces[i] = new Piece
            {
                Kind = kind, Size = size, Life = life,
                Body = new Body { At = at, Speed = speed, Half = Halves[k] * size, Grip = Grips[k], Bounce = Bounces[k], Turn = Random.rotationUniform, Spin = Random.onUnitSphere * (Random.Range(3f, 12f) / (1 + size)) }
            };
        }

        /// <summary>A whole thing flies off. At is its origin, not its middle.</summary>
        public void Fling(Mesh mesh, Vector3 at, Quaternion turn, Vector3 speed, Vector3 spin, float size, float life)
        {
            int i;
            if (thingCount < MaxThings) i = thingCount++;
            else { i = oldestThing; oldestThing = (oldestThing + 1) % MaxThings; }
            Bounds b = mesh.bounds;
            // Models are rounder than their bounds.
            things[i] = new Thing { Mesh = mesh, Size = size, Life = life, Body = new Body { At = at + turn * b.center * size, Speed = speed, Spin = spin, Turn = turn, Half = b.extents * (size * 0.88f), Grip = 0.45f, Bounce = 0.36f } };
        }

        /// <summary>Draws one piece for this frame only.</summary>
        public void Show(Bit kind, Vector3 at, Quaternion turn, float size)
        {
            int k = (int)kind;
            if (used[k] < Shown && size > 0) poses[k][used[k]++] = Matrix4x4.TRS(at, turn, Vector3.one * size);
        }

        /// <summary>The ball ploughs through what lies around; ballRadius is 0 without a ball. The player's boots do the same.</summary>
        public void Tick(float dt, Vector3 ball, float ballRadius, Vector3 ballSpeed, Vector3 player, Vector3 playerSpeed)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                Piece p = pieces[i];
                p.Age += dt;
                if (p.Age >= p.Life) { pieces[i] = pieces[--count]; continue; }
                if (dt > 0 && p.Age > 0.4f)
                {
                    // Crumbs are simply rolled over.
                    if (p.Size > ballRadius * 0.15f) p.Body.Avoid(ball, ballRadius, ballSpeed);
                    p.Body.Avoid(player, 0.35f, playerSpeed);
                }
                float hit = p.Body.Step(dt);
                if (hit > 2.5f && p.Size > 0.45f) Land(p.Kind == Bit.Ice || p.Kind == Bit.Block ? "Ice" : "Thud", p.Body.At, hit, p.Size);
                // Melts into the ground at the end.
                float left = Kit.Smooth((p.Life - p.Age) / (p.Life * 0.3f));
                Bit kind = p.Kind;
                if (kind == Bit.Coal)
                {
                    float hot = 1 - p.Age / (p.Life * 0.6f);
                    if (hot > 0) embers.Add(p.Body.At, p.Size * 2.6f, new Color(1, 0.42f, 0.08f, 0.32f * hot));
                    else kind = Bit.Dirt;
                }
                pieces[i] = p;
                Show(kind, p.Body.At, p.Body.Turn, p.Size * left);
            }
            for (int i = thingCount - 1; i >= 0; i--)
            {
                Thing t = things[i];
                t.Age += dt;
                if (t.Age >= t.Life) { things[i] = things[--thingCount]; continue; }
                if (dt > 0 && t.Age > 0.6f)
                {
                    t.Body.Avoid(ball, ballRadius, ballSpeed);
                    t.Body.Avoid(player, 0.35f, playerSpeed);
                }
                float hit = t.Body.Step(dt);
                if (hit > 2)
                {
                    Land("Thud", t.Body.At, hit, t.Size);
                    Effects.Snow.Burst(3, t.Body.At + Vector3.down * t.Body.Half.y, t.Size * 0.3f, Vector3.up * 0.6f, 0.5f + t.Size * 0.4f, 0.1f + t.Size * 0.35f, 0.7f, Effects.Powder(0.5f));
                }
                things[i] = t;
                float size = t.Size * Kit.Smooth((t.Life - t.Age) / 0.7f);
                Graphics.RenderMesh(looks[0], t.Mesh, 0, Matrix4x4.TRS(t.Body.At - t.Body.Turn * t.Mesh.bounds.center * size, t.Body.Turn, Vector3.one * size));
            }
            for (int k = 0; k < Kinds; k++)
            {
                if (used[k] > 0) Graphics.RenderMeshInstanced(looks[k], shapes[k], 0, poses[k], used[k]);
                used[k] = 0;
            }
            embers.Show();
        }

        static void Land(string sound, Vector3 at, float hit, float size)
        {
            Sound.PlayAt(sound, at, Mathf.Clamp01(hit * 0.06f), Mathf.Clamp(1.35f - size * 0.15f, 0.6f, 1.35f), 2 + size * 2, 0.08f);
        }
    }
}
