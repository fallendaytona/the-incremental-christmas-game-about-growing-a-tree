using System.Collections.Generic;
using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>
    /// The ending around the tree: light gathers at its foot, and when the light from the star has run down the branches it rolls
    /// out over the village while snow crystals burst in the sky. TreeView moves the tree and the star at the same moments.
    /// </summary>
    public class Finale : MonoBehaviour
    {
        const float Seconds = 19, RollSeconds = 3.6f, Village = 330;

        struct Rocket { public Vector3 At, Speed; public float Fuse, Size; public int Kind; }

        static readonly Color[] Tints = { new Color(1, 0.72f, 0.34f), new Color(0.55f, 0.82f, 1), new Color(1, 0.9f, 0.72f), new Color(1, 0.45f, 0.36f), new Color(0.6f, 1, 0.78f) };

        Game game;
        ParticleSystem crystals;
        Transform roll;
        Material rollLight;
        readonly List<Rocket> rockets = new List<Rocket>();
        float age = -1, nextRocket, embers;
        int shot, nextProp;

        public void Build()
        {
            crystals = Kit.Particles("Snow crystals", transform, Kit.Glow, 3600);
            // Every dot stops after 40% of its life, at a distance in proportion to its speed: the crystal opens up and then holds.
            var pace = crystals.velocityOverLifetime;
            pace.enabled = true;
            pace.speedModifier = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 0.4f, 0));
            rollLight = new Material(Kit.Glow);
            roll = Kit.Make("Rolling light", Wheel(), transform, Vector3.up * 1.6f, rollLight);
            roll.gameObject.SetActive(false);
        }

        /// <summary>A flat ring with radius 1 at its bright front edge and a long soft tail towards the middle.</summary>
        static Mesh Wheel()
        {
            const int sides = 120;
            float[] radii = { 0.72f, 0.97f, 1.02f }, v = { 1, 0.52f, 1 };
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                for (int k = 0; k < 3; k++)
                {
                    points.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radii[k]);
                    uvs.Add(new Vector2(0.5f, v[k]));
                    colours.Add(new Color(1, 0.72f, 0.38f, 0.42f));
                }
                if (i == sides) break;
                for (int k = 0; k < 2; k++) { int n = i * 3 + k; triangles.AddRange(new[] { n, n + 1, n + 4, n, n + 4, n + 3 }); }
            }
            var mesh = new Mesh { name = "Rolling light" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        public void Bind(Game g)
        {
            game = g;
            age = -1;
            rockets.Clear();
            crystals.Clear();
            roll.gameObject.SetActive(false);
            g.Won += () => { age = 0; nextRocket = TreeView.TouchAt + 0.5f; shot = nextProp = 0; };
        }

        public void Tick(Frame f)
        {
            if (f.Dt <= 0 || age < 0) return;
            float before = age;
            age += f.Dt;
            if (age < TreeView.ClimbAt + 0.4f) Gather(f.Dt);
            if (before < TreeView.TouchAt && age >= TreeView.TouchAt) Touch();
            if (before < TreeView.LandAt && age >= TreeView.LandAt)
            {
                Effects.Jolt(f.Eye, 6);
                Sound.Play("Gong", 0.6f, 0.8f);
                Effects.Snow.Burst(30, Vector3.up * 2, 4, Vector3.up * 3, 12, 5, 2, Effects.Powder(0.5f));
            }
            Roll();
            // The closing salvo comes as the camera arrives at the star.
            while (age > nextRocket && nextRocket < 13.5f)
            {
                nextRocket += nextRocket > 9.8f ? Random.Range(0.1f, 0.22f) : Random.Range(0.28f, 0.6f);
                Launch(f.Eye);
            }
            Fly(f.Dt);
            if (age > Seconds) age = -1;
        }

        /// <summary>Embers are drawn to the trunk from all sides and climb it.</summary>
        void Gather(float dt)
        {
            embers += dt * 160;
            while (embers > 1)
            {
                embers--;
                float a = Random.value * Mathf.PI * 2, r = Random.Range(14f, 46f), life = Random.Range(0.7f, 1.2f);
                var from = new Vector3(Mathf.Cos(a) * r, Random.Range(1f, 30f), Mathf.Sin(a) * r);
                Vector3 to = Vector3.up * Random.Range(4f, 60f);
                Effects.Sparks.Spawn(from, (to - from) / life * 1.6f, Random.Range(0.4f, 1.1f), life, new Color(1, 0.7f, 0.35f, 0.75f));
            }
        }

        void Touch()
        {
            Vector3 star = TreeView.StarPosition;
            Crystal(star, 46, Tints[2], 3, 2.6f);
            for (int i = 0; i < 90; i++) crystals.Spawn(star, Random.onUnitSphere * Random.Range(20f, 55f), Random.Range(1f, 3f), Random.Range(1.2f, 2.6f), new Color(1, 0.8f, 0.45f, 0.85f));
            Sound.Play("Chime", 0.9f, 0.8f);
            Sound.Play("Burst", 0.5f, 0.6f);
        }

        void Roll()
        {
            float u = (age - TreeView.LandAt) / RollSeconds;
            bool on = u > 0 && u < 1;
            if (roll.gameObject.activeSelf != on) roll.gameObject.SetActive(on);
            if (!on) return;
            float r = Mathf.Lerp(4, Village, 1 - Mathf.Pow(1 - u, 1.6f));
            roll.localScale = new Vector3(r, 1, r);
            rollLight.SetColor("_Tint", Color.white * 2 * (1 - Kit.In(u)));
            // Every roof it passes answers with a puff of glitter.
            for (int k = 0; k < 9; k++)
            {
                nextProp = (nextProp + 37) % game.Props.Length;
                Prop p = game.Props[nextProp];
                float gap = r - Mathf.Sqrt(p.X * p.X + p.Z * p.Z);
                if (!p.Present || p.Size < 1.5f || gap < 0 || gap > r * 0.12f) continue;
                Effects.Sparks.Burst(4, new Vector3(p.X, p.Size * 0.8f, p.Z), p.Size * 0.4f, Vector3.up * p.Size * 0.6f, p.Size * 0.3f, 0.3f + p.Size * 0.09f, 1.4f, new Color(1, 0.8f, 0.5f, 0.8f));
            }
        }

        // ---- Fireworks ----

        void Launch(Vector3 eye)
        {
            // In a ring around the tree, at the height the viewer is looking at.
            float a = Mathf.Atan2(eye.z, eye.x) + Mathf.PI + Random.Range(-1.15f, 1.15f), r = Random.Range(55f, 130f), high = Mathf.Clamp(eye.y + Random.Range(-30f, 45f), 45, 335);
            var to = new Vector3(Mathf.Cos(a) * r, high, Mathf.Sin(a) * r);
            float fuse = Random.Range(0.7f, 1.05f);
            Vector3 speed = new Vector3(Random.Range(-6f, 6f), 62, Random.Range(-6f, 6f));
            rockets.Add(new Rocket { At = to - speed * fuse * 0.72f, Speed = speed, Fuse = fuse, Size = Random.Range(0.75f, 1.35f), Kind = shot++ });
        }

        void Fly(float dt)
        {
            for (int i = rockets.Count - 1; i >= 0; i--)
            {
                Rocket r = rockets[i];
                r.Fuse -= dt;
                Vector3 from = r.At;
                r.Speed *= Mathf.Exp(-0.8f * dt);
                r.At += r.Speed * dt;
                Color tint = Tints[r.Kind % Tints.Length];
                int trail = Mathf.Max(1, Mathf.RoundToInt(dt * 90));
                for (int k = 0; k < trail; k++)
                    crystals.Spawn(Vector3.Lerp(from, r.At, k / (float)trail), Random.insideUnitSphere * 1.5f, Random.Range(0.5f, 1.2f), Random.Range(0.3f, 0.7f), new Color(1, 0.82f, 0.55f, 0.5f));
                rockets[i] = r;
                if (r.Fuse > 0) continue;
                Crystal(r.At, 34 * r.Size, tint, 1 + r.Kind % 3, 2);
                Sound.PlayAt("Burst", r.At, 0.55f, 1.25f - 0.35f * r.Size, 45, 0.12f);
                if (r.Kind % 3 == 0) Sound.PlayAt("Chime", r.At, 0.3f, 1.2f, 45, 0.3f);
                rockets.RemoveAt(i);
            }
        }

        /// <summary>A burst in the shape of a snow crystal: six arms with side branches, facing any way, that opens, hangs and goes out.</summary>
        void Crystal(Vector3 at, float reach, Color tint, int branches, float life)
        {
            Quaternion q = Quaternion.LookRotation(Vector3.Slerp(new Vector3(at.x, 0, at.z).normalized, Random.onUnitSphere, 0.35f)) * Quaternion.Euler(0, 0, Random.Range(0, 60f));
            for (int arm = 0; arm < 6; arm++)
            {
                Quaternion turn = q * Quaternion.Euler(0, 0, arm * 60);
                for (int k = 1; k <= 9; k++) Dot(turn * new Vector3(0, k / 9f, 0), k == 9 ? 1.6f : 1);
                for (int b = 0; b < branches; b++)
                {
                    float foot = 0.42f + b * 0.22f, length = 0.34f - b * 0.08f;
                    foreach (int s in new[] { -1, 1 })
                        for (int k = 1; k <= 3; k++) Dot(turn * (new Vector3(0, foot, 0) + Quaternion.Euler(0, 0, s * 60) * Vector3.up * (length * k / 3)), 0.8f);
                }
            }
            for (int i = 0; i < 14; i++) crystals.Spawn(at, Random.onUnitSphere * reach * 0.5f, Random.Range(0.4f, 1f), life * Random.Range(0.4f, 0.8f), new Color(1, 0.95f, 0.85f, 0.8f));

            void Dot(Vector3 way, float size)
            {
                Color c = tint;
                c.a = 0.95f;
                crystals.Spawn(at, way * (reach / (0.2f * life)) + Random.insideUnitSphere * 0.6f, reach * 0.055f * size * Random.Range(0.8f, 1.2f), life, c);
            }
        }
    }
}
