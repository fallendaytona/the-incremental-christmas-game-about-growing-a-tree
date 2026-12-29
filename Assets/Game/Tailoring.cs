using System;
using UnityEngine;

namespace ChristmasTree
{
    /// <summary>Distances to simple shapes, below 0 inside, and ways to combine them. For MeshBuilder.Sculpt.</summary>
    public static class Form
    {
        public static float Capsule(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
        {
            Vector3 way = b - a, from = p - a;
            float t = Mathf.Clamp01(Vector3.Dot(from, way) / way.sqrMagnitude);
            return (from - way * t).magnitude - Mathf.Lerp(ra, rb, t);
        }

        /// <summary>A box with rounded edges; half is measured from the middle to the outside.</summary>
        public static float Block(Vector3 p, Vector3 half, float round)
        {
            var q = new Vector3(Mathf.Abs(p.x) - half.x + round, Mathf.Abs(p.y) - half.y + round, Mathf.Abs(p.z) - half.z + round);
            return Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(0, Mathf.Max(q.x, Mathf.Max(q.y, q.z))) - round;
        }

        /// <summary>An ellipsoid; the distance is only right close to its surface.</summary>
        public static float Egg(Vector3 p, Vector3 r)
        {
            float a = new Vector3(p.x / r.x, p.y / r.y, p.z / r.z).magnitude, b = new Vector3(p.x / (r.x * r.x), p.y / (r.y * r.y), p.z / (r.z * r.z)).magnitude;
            return b < 1e-5f ? -Mathf.Min(r.x, Mathf.Min(r.y, r.z)) : a * (a - 1) / b;
        }

        /// <summary>Both shapes, flowing into each other over the distance k.</summary>
        public static float Join(float a, float b, float k) { float h = Mathf.Max(0, k - Mathf.Abs(a - b)) / k; return Mathf.Min(a, b) - h * h * k * 0.25f; }

        /// <summary>Only what is in both, with an edge rounded over the distance k.</summary>
        public static float Cut(float a, float b, float k) { return -Join(-a, -b, k); }

        /// <summary>Where a straight line from a point meets a shape.</summary>
        public static Vector3 Meet(Func<Vector3, float> shape, Vector3 from, Vector3 towards)
        {
            Vector3 way = (towards - from).normalized;
            for (int i = 0; i < 24; i++) from += way * shape(from) * 0.8f;
            return from;
        }
    }

    /// <summary>A piece of cloth around the Z axis, and everything that is sewn onto it. Places are an angle in degrees (0 is up, 90 is -X) and a Z in metres.</summary>
    public class Garment
    {
        readonly float from, to;
        readonly Func<float, float, float> radius;

        /// <summary>The radius is asked for by angle and Z.</summary>
        public Garment(float from, float to, Func<float, float, float> radius) { this.from = from; this.to = to; this.radius = radius; }

        public Vector3 On(float a, float z, float above = 0)
        {
            float r = radius(a, z) + above;
            return new Vector3(-Mathf.Sin(a * Mathf.Deg2Rad) * r, Mathf.Cos(a * Mathf.Deg2Rad) * r, z);
        }

        /// <summary>Lies flat on the cloth there: Y points away from it, Z along it.</summary>
        public Quaternion Flat(float a, float z)
        {
            Vector3 along = On(a, z + 0.004f) - On(a, z - 0.004f), around = On(a + 2, z) - On(a - 2, z);
            return Quaternion.LookRotation(along, Vector3.Cross(around, along));
        }

        public Garment Sew(MeshBuilder m, Func<int, int, Paint> paint, int sides, int rows)
        {
            m.Cloth(from, to, (a, t) => radius(a, Mathf.Lerp(from, to, t)), paint, sides, rows);
            return this;
        }

        static readonly float[] Lines = { -1, -0.985f, -0.94f, -0.86f, -0.6f, -0.3f, 0, 0.3f, 0.6f, 0.86f, 0.94f, 0.985f, 1 };

        /// <summary>A second layer with a rounded edge. Wide is in degrees, tall in metres. With thread, it shows how it was sewn on.</summary>
        public Garment Patch(MeshBuilder m, float a, float z, float wide, float tall, float thick, Func<int, int, Paint> paint, Paint? thread = null)
        {
            int n = Lines.Length;
            var p = new Vector3[n, n];
            for (int i = 0; i < n; i++)
                for (int k = 0; k < n; k++)
                {
                    float u = Lines[k], v = Lines[i], edge = 1 - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
                    p[i, k] = On(a + u * (1 - 0.07f * v * v) * wide / 2, z + v * (1 - 0.07f * u * u) * tall / 2, edge <= 0 ? -0.003f : thick * Mathf.Sqrt(Mathf.Min(1, edge / 0.14f)));
                }
            for (int i = 0; i < n - 1; i++) for (int k = 0; k < n - 1; k++) m.Quad(p[i, k], p[i, k + 1], p[i + 1, k + 1], p[i + 1, k], paint(k, i));
            m.Smooth();
            if (thread != null)
            {
                float w = wide * 0.41f, h = tall * 0.41f;
                Stitches(m, a - w, z - h, a + w, z - h, thread.Value, thick).Stitches(m, a - w, z + h, a + w, z + h, thread.Value, thick);
                Stitches(m, a - w, z - h, a - w, z + h, thread.Value, thick).Stitches(m, a + w, z - h, a + w, z + h, thread.Value, thick);
            }
            return this;
        }

        public Garment Patch(MeshBuilder m, float a, float z, float wide, float tall, float thick, Paint paint, Paint? thread = null) { return Patch(m, a, z, wide, tall, thick, (k, i) => paint, thread); }

        /// <summary>A cord that lies on the cloth from one place to another.</summary>
        public Garment Cord(MeshBuilder m, float a, float z, float toA, float toZ, float thick, Paint paint, int steps = 16)
        {
            var line = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++) line[i] = On(Mathf.Lerp(a, toA, i / (float)steps), Mathf.Lerp(z, toZ, i / (float)steps), thick * 0.3f);
            m.Tube(line, thick, thick, paint, 6, 1);
            return this;
        }

        /// <summary>A row of single stitches, 5 mm each.</summary>
        public Garment Stitches(MeshBuilder m, float a, float z, float toA, float toZ, Paint paint, float above = 0)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((On(toA, toZ) - On(a, z)).magnitude / 0.0085f));
            for (int i = 0; i < n; i++)
            {
                float s = (i + 0.2f) / n, e = (i + 0.8f) / n;
                m.Tube(new[] { On(Mathf.Lerp(a, toA, s), Mathf.Lerp(z, toZ, s), above + 0.0004f), On(Mathf.Lerp(a, toA, e), Mathf.Lerp(z, toZ, e), above + 0.0004f) }, 0.0011f, 0.0011f, paint, 4, 1);
            }
            return this;
        }

        // ---- Finished pieces ----

        /// <summary>Ribbed knitting that closes around a wrist or a neck, from one Z to a higher one.</summary>
        public static void Ribbed(MeshBuilder m, float from, float to, float r, Func<int, Paint> paint, int ribs = 26, float deep = 0.0026f, float narrow = 0)
        {
            m.Cloth(from, to, (a, t) =>
            {
                float edge = Mathf.Min(t, 1 - t) * 7;
                return (r - narrow * Mathf.Clamp01(1 - t * 2.2f) + deep * (Mathf.Sqrt(Mathf.Abs(Mathf.Cos(a * Mathf.Deg2Rad * ribs / 2))) - 0.6f) + deep * 0.5f * MeshBuilder.Noise(new Vector3(a * 0.02f, t * 3, r * 50))) * (edge < 1 ? 0.88f + 0.12f * Mathf.Sqrt(1 - (1 - edge) * (1 - edge)) : 1);
            }, (k, i) => paint(i), ribs * 5, 14);
        }

        /// <summary>A ring of fur, standing on its foot like a lathe.</summary>
        public static void Fur(MeshBuilder m, Vector3 foot, float r, float height, Paint paint, Quaternion? rotation = null, int strands = 260, float length = 0.014f)
        {
            Quaternion q = rotation ?? Quaternion.identity;
            float thick = height * 0.32f;
            var profile = new Vector2[11];
            for (int i = 0; i < 11; i++) { float a = i * Mathf.PI / 10; profile[i] = new Vector2(r + thick * Mathf.Sin(a), height * 0.5f * (1 - Mathf.Cos(a))); }
            // A shade darker at the roots, or the strands would not show.
            Paint root_ = paint;
            root_.Tint = Color32.Lerp(paint.Tint, new Color32(40, 48, 74, 255), 0.3f);
            m.Lathe(foot, profile, root_, 30, q);
            for (int i = 0; i < strands; i++)
            {
                // Evenly spread, never in rows: the two numbers must not be related.
                float a = i * 271.76f, s = Mathf.Repeat(i * 0.56984f, 1) * Mathf.PI, wild = MeshBuilder.Noise(new Vector3(i * 1.7f, i * 0.9f, 3));
                Quaternion turn = Quaternion.Euler(0, a, 0);
                Vector3 root = turn * new Vector3(r + thick * Mathf.Sin(s) * 0.9f, height * 0.5f * (1 - Mathf.Cos(s) * 0.95f), 0);
                Vector3 way = turn * new Vector3(Mathf.Sin(s) * 0.75f - Mathf.Cos(s) * 0.6f, -Mathf.Cos(s) * 0.75f - Mathf.Sin(s) * 0.6f + 0.4f * MeshBuilder.Noise(new Vector3(a, s, 1)), wild).normalized;
                m.Tuft(foot + q * root, foot + q * (root + way * length * (0.8f + 0.35f * wild)), length * 0.24f, paint);
            }
        }
    }
}
