using System.Collections.Generic;
using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>The lamp posts along the avenues. They sway, and a big enough ball knocks them over; the company puts them back up.</summary>
    public class Lamps : MonoBehaviour
    {
        const float BackUpAfter = 20;

        class Lamp
        {
            public Transform Post, Beam, Sign;
            public MeshRenderer View;
            public Light Light;
            public Material Own;
            public Vector3 Foot, Falls;
            public Quaternion Stands;
            public float Size, Seed, Angle, Speed, Down, Lit = 1, Flicker;
            public bool Lies, Rises;
            public Spring Lean, Swing;
            /// <summary>How far a small ball bends the post, in degrees around the world's X and Z axes.</summary>
            public Spring3 Bend;
        }

        WorldView world;
        Sprites halos;
        readonly List<Lamp> lamps = new List<Lamp>();
        Vector2 last;
        float glitter;

        public void Build(WorldView view)
        {
            world = view;
            halos = new Sprites("Lamp halos", transform, Kit.Glow, 160);
            Mesh post = Models.LampPost(), beam = Beam(), sign = Sign();
            for (int ring = 0; ring < Tuning.RingOuter.Length; ring++)
            {
                // Pairs of lamps along the four avenues.
                float from = ring == 0 ? 9 : Tuning.RingOuter[ring - 1] + 5, step = 10 + ring * 7;
                for (float r = from; r < Tuning.RingOuter[ring] - 3; r += step)
                    for (int side = 0; side < 4; side++)
                    {
                        Quaternion q = Quaternion.Euler(0, side * 90, 0);
                        float x = 2.4f + r * 0.03f;
                        Transform t = Kit.Make("Lamp post", post, transform, q * new Vector3((Mathf.RoundToInt(r / step) + side) % 2 == 0 ? x : -x, 0, r));
                        t.rotation = Quaternion.LookRotation(q * Vector3.forward * -1) * Quaternion.Euler(0, t.localPosition.x * t.localPosition.z > 0 ? 60 : -60, 0);
                        t.localScale = Vector3.one * (1 + ring * 0.35f);
                        var light = Kit.Group("Lamp light", t, Effects.LampHead).gameObject.AddComponent<Light>();
                        world.AddLight(light, new Color(1, 0.62f, 0.28f), 14 + ring * 4, 14 + ring * 10, false, 0.42f * t.localScale.x);
                        var lamp = new Lamp { Post = t, View = t.GetComponent<MeshRenderer>(), Light = light, Foot = t.localPosition, Stands = t.localRotation, Size = t.localScale.x, Seed = lamps.Count * 1.7f };
                        lamp.Beam = Kit.Make("Beam", beam, t, Effects.LampHead + Vector3.down * 0.05f, Kit.Cone);
                        if (lamps.Count % 3 == 0) lamp.Sign = Kit.Make("Hanging sign", sign, t, new Vector3(0, 2.72f, -0.42f));
                        lamps.Add(lamp);
                    }
            }
        }

        /// <summary>A cone of light from the lamp to the ground. V is 1 at the lamp, where the light is strongest.</summary>
        static Mesh Beam()
        {
            const int sides = 28;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                var way = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int k = 0; k < 2; k++)
                {
                    vertices.Add(way * (k == 0 ? 0.24f : 1.5f) + Vector3.down * (k == 0 ? 0 : 3));
                    normals.Add((way + Vector3.up * 0.4f).normalized);
                    uvs.Add(new Vector2(0.5f, k == 0 ? 1 : 0.12f));
                    colours.Add(new Color(1, 0.62f, 0.28f, 0.34f));
                }
                if (i == sides) break;
                int n = i * 2;
                triangles.AddRange(new[] { n, n + 1, n + 3, n, n + 3, n + 2 });
            }
            var mesh = new Mesh { name = "Beam" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        /// <summary>A small board on two chains, hanging from its origin on an iron arm.</summary>
        static Mesh Sign()
        {
            var m = new MeshBuilder();
            Paint iron = Paint.Steel(0x3A3D46);
            m.Tube(new[] { new Vector3(0, 0.02f, 0.42f), new Vector3(0, 0.03f, 0), new Vector3(0, 0.02f, -0.36f) }, 0.022f, 0.016f, iron, 8, 3).Ball(new Vector3(0, 0.02f, -0.38f), 0.032f, Paint.Steel(0xD9A441), 2);
            foreach (float z in new[] { -0.24f, 0.24f })
                for (int i = 0; i < 3; i++) m.Tube(new[] { new Vector3(0, -i * 0.05f, z), new Vector3(0, -0.05f - i * 0.05f, z) }, 0.008f, 0.008f, iron, 6, 1);
            m.Box(new Vector3(0, -0.34f, 0), new Vector3(0.05f, 0.38f, 0.62f), Paint.Wood(0x7C1B24), 0.018f);
            m.Box(new Vector3(0, -0.34f, 0), new Vector3(0.062f, 0.29f, 0.53f), Paint.Plain(0xEFE6CF), 0.012f);
            m.Slab(new Vector3(0, -0.34f, 0), Models.Star5(0.11f, 0.048f), 0.085f, Paint.Light(0xFFC868, 1.8f), 0.01f, Quaternion.Euler(0, 90, 0));
            m.Box(new Vector3(0, -0.14f, 0), new Vector3(0.075f, 0.04f, 0.64f), Paint.Snow(), 0.02f);
            return m.Build("Hanging sign");
        }

        public void Bind(Game g)
        {
            foreach (Lamp l in lamps)
            {
                l.Lies = l.Rises = false;
                l.Angle = l.Speed = l.Down = l.Flicker = 0;
                l.Lit = 1;
                l.Lean = l.Swing = new Spring();
                l.Bend = new Spring3();
                l.View.sharedMaterial = Kit.Surface;
                l.Post.localPosition = l.Foot;
                l.Post.localRotation = l.Stands;
            }
            last = new Vector2(g.S.BallX, g.S.BallZ);
        }

        public void Tick(Frame f)
        {
            Vector2 moved = f.Ball - last;
            last = f.Ball;
            float high = Mathf.Max(0, f.Eye.y - 3), ball = f.HasBall ? f.Diameter * 0.5f : 0;
            glitter += f.Dt;
            bool twinkle = glitter > 0.07f;
            if (twinkle) glitter = 0;
            foreach (Lamp l in lamps)
            {
                float gap = Vector3.Distance(l.Foot, f.Eye), reach = (75 + high * 6) * l.Size;
                var apart = new Vector2(l.Foot.x - f.Ball.x, l.Foot.z - f.Ball.y);
                float room = apart.magnitude;
                bool hit = f.HasBall && room < ball + 0.16f * l.Size;
                // A small ball only bends the post; it springs back once the ball has passed.
                bool bends = hit && ball < 0.75f * l.Size;
                if (hit && !bends && !l.Lies && f.Dt > 0 && moved.sqrMagnitude > 1e-7f && moved.sqrMagnitude < 100) Knock(l, moved, f.Dt);
                if (l.Lies) l.Bend = new Spring3();
                else
                {
                    Vector2 off = bends ? (room > 0.01f ? apart / room : Vector2.up) * Mathf.Min(34, Mathf.Atan2(ball + 0.16f * l.Size - room, ball) * Mathf.Rad2Deg) : Vector2.zero;
                    if (bends && l.Bend.Value.sqrMagnitude < 4 && l.Bend.Velocity.sqrMagnitude < 400) Clank(l);
                    l.Bend.To(new Vector3(off.y, 0, -off.x), bends ? 9 : 2.6f / Mathf.Sqrt(l.Size), bends ? 0.7f : 0.07f, f.Dt);
                }
                if (gap > reach && !l.Lies && l.Lit >= 1) { if (l.Beam.gameObject.activeSelf) l.Beam.gameObject.SetActive(false); continue; }
                if (l.Lies) Lie(l, f, room > ball + 3.6f * l.Size);

                float t = Time.time * 0.9f + l.Seed, wind = Mathf.PerlinNoise(Time.time * 0.25f, l.Seed) - 0.3f;
                float sway = l.Lean.To(l.Lies ? 0 : wind * 1.6f + 0.5f * Mathf.Sin(t * 1.9f), 1.6f, 0.12f, f.Dt);
                if (l.Lies) l.Post.localRotation = Quaternion.AngleAxis(l.Angle, Vector3.Cross(Vector3.up, l.Falls)) * l.Stands;
                else l.Post.localRotation = Quaternion.Euler(l.Bend.Value) * Quaternion.Euler(sway * 0.5f, 0, sway) * l.Stands;
                if (l.Sign != null) l.Sign.localRotation = Quaternion.Euler(0, 0, l.Swing.To(sway * 5 - l.Bend.Velocity.magnitude * 0.12f * Mathf.Sign(l.Bend.Velocity.x + l.Bend.Velocity.z) + 5 * Mathf.Sin(t * 1.4f), 1.1f, 0.12f, f.Dt));

                float lit = l.Lit;
                if (l.Beam.gameObject.activeSelf != lit > 0.4f) l.Beam.gameObject.SetActive(lit > 0.4f);
                // The village has just set this light for the frame.
                l.Light.intensity *= lit;
                if (l.Own != null && l.View.sharedMaterial == l.Own) l.Own.SetFloat("_GlowScale", lit);
                if (lit < 0.02f) continue;
                Vector3 head = l.Post.TransformPoint(Effects.LampHead);
                float near = Mathf.Clamp01((reach - gap) / 15) * lit;
                halos.Add(head, 3.2f * l.Size, new Color(1, 0.6f, 0.24f, 0.065f * near));
                halos.Add(head, 1.15f * l.Size, new Color(1, 0.72f, 0.38f, 0.26f * near));
                if (!twinkle || gap > 22 * l.Size || lit < 0.9f || Random.value > 0.6f) continue;
                // Flakes that catch the light inside the beam.
                float down = Random.Range(0.3f, 2.6f);
                Vector2 at = Random.insideUnitCircle * (0.24f + down * 0.4f);
                Effects.Sparks.Spawn(head + new Vector3(at.x, -down, at.y) * l.Size, new Vector3(-0.25f, -0.45f, 0.05f), Random.Range(0.02f, 0.05f) * l.Size, Random.Range(0.5f, 1.4f), new Color(1, 0.84f, 0.6f, 0.9f));
            }
            halos.Show();
        }

        static void Clank(Lamp l)
        {
            Vector3 head = l.Post.TransformPoint(Effects.LampHead);
            Effects.Scatter(Bit.Snow, 6, head, 0.3f * l.Size, Vector3.zero, 0.8f, 0.1f * l.Size, 2);
            Effects.Snow.Burst(5, head, 0.3f * l.Size, Vector3.down * 0.5f, 0.5f, 0.35f * l.Size, 1, Effects.Powder(0.5f));
            Sound.PlayAt("Metal", l.Foot + Vector3.up, 0.7f, 1.15f, 3, 0.2f);
        }

        void Knock(Lamp l, Vector2 moved, float dt)
        {
            l.Lies = true;
            l.Rises = false;
            l.Down = 0;
            l.Angle = 1;
            l.Falls = new Vector3(moved.x, 0, moved.y).normalized;
            // The ball gives it a push; gravity does the rest.
            l.Speed = Mathf.Clamp(moved.magnitude / dt * 12 / l.Size, 25, 150);
            l.Flicker = 0.9f;
            if (l.Own == null) l.Own = new Material(Kit.Surface);
            l.View.sharedMaterial = l.Own;
            world.Ball.Bump(l.Falls, 0.35f);
            Effects.Scatter(Bit.Snow, 9, l.Foot + Vector3.up * 0.2f, 0.3f * l.Size, Vector3.up * 3, 2, 0.12f * l.Size, 1.2f);
            Effects.Scatter(Bit.Dirt, 6, l.Foot, 0.2f * l.Size, Vector3.up * 3, 2, 0.08f * l.Size, 1.2f);
            Effects.Snow.Burst(7, l.Foot, 0.3f * l.Size, Vector3.up, 1.5f, 0.6f * l.Size, 0.9f, Effects.Powder(0.5f));
            Sound.PlayAt("Metal", l.Foot + Vector3.up, 0.9f, 0.85f, 4);
        }

        void Lie(Lamp l, Frame f, bool free)
        {
            l.Down += f.Dt;
            if (l.Flicker > 0)
            {
                // Two or three slow stutters, then dark.
                l.Flicker -= f.Dt;
                l.Lit = l.Flicker <= 0 ? 0 : Mathf.Clamp01(l.Flicker * 1.6f) * (0.35f + 0.65f * Mathf.PerlinNoise(l.Flicker * 9, l.Seed));
            }
            if (!l.Rises)
            {
                float flat = 86;
                if (l.Angle < flat || l.Speed != 0)
                {
                    l.Speed += 260 / l.Size * Mathf.Sin(Mathf.Max(6, l.Angle) * Mathf.Deg2Rad) * f.Dt;
                    l.Angle += l.Speed * f.Dt;
                    if (l.Angle >= flat)
                    {
                        l.Angle = flat;
                        bool first = l.Speed > 60;
                        l.Speed = first ? l.Speed * -0.24f : 0;
                        if (first) Crash(l);
                    }
                }
                if (l.Down < BackUpAfter || !free) return;
                l.Rises = true;
                l.Speed = 0;
                l.Down = 0;
                Sound.PlayAt("Servo", l.Foot, 0.6f, 0.8f, 4);
                return;
            }
            // Hauled up in jerks, overshoots, and the light stutters back on.
            float u = l.Down / 1.6f, jerks = u + 0.05f * Mathf.Sin(u * Mathf.PI * 6);
            l.Angle = 86 * (1 - Kit.OutBack(Kit.Smooth(jerks), 1.4f));
            if (u > 0.75f) l.Lit = Mathf.Clamp01((u - 0.75f) * 2.2f) * (0.4f + 0.6f * Mathf.PerlinNoise(l.Down * 9, l.Seed));
            if (l.Down < 2.1f) return;
            l.Lies = l.Rises = false;
            l.Lit = 1;
            l.Lean.Velocity = 14;
            l.Swing.Velocity = 160;
            l.View.sharedMaterial = Kit.Surface;
            Effects.Snow.Burst(6, l.Foot, 0.25f * l.Size, Vector3.up, 1, 0.45f * l.Size, 0.8f, Effects.Powder(0.5f));
            Sound.PlayAt("Switch", l.Foot + Vector3.up * 3, 0.6f, 1, 4);
        }

        static void Crash(Lamp l)
        {
            for (int i = 1; i <= 4; i++)
            {
                Vector3 at = l.Foot + l.Falls * (i * 0.85f * l.Size) + Vector3.up * 0.1f;
                Effects.Snow.Burst(4, at, 0.2f * l.Size, Vector3.up * 1.2f, 1.3f, 0.5f * l.Size, 0.9f, Effects.Powder(0.55f));
                Effects.Scatter(Bit.Snow, 3, at, 0.2f * l.Size, Vector3.up * 2.4f, 1.6f, 0.09f * l.Size, 1);
            }
            Vector3 head = l.Post.TransformPoint(Effects.LampHead);
            Effects.Sparks.Burst(16, head, 0.15f, Vector3.up * 1.5f, 2.6f, 0.09f * l.Size, 0.7f, new Color(1, 0.62f, 0.25f, 0.9f));
            Sound.PlayAt("Slam", head, 0.7f, 1.35f, 4);
            Sound.PlayAt("Rattle", head, 0.5f, 1.3f, 4);
            Effects.Jolt(head, 1.6f * l.Size);
        }
    }
}
