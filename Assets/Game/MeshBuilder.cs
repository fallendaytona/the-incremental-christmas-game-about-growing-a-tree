using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    /// <summary>What a surface is made of. Every model shares one material; this is stored per vertex.</summary>
    public struct Paint : IEquatable<Paint>
    {
        // Order of the layers in the surface texture arrays.
        const int SnowTex = 0, PackedTex = 1, PlasterTex = 2, PlankTex = 3, BarkTex = 4, StoneTex = 5, BrickTex = 6, TileTex = 7, MetalTex = 8, WoolTex = 9, KnitTex = 10, TwillTex = 11;

        public Color32 Tint;
        /// <summary>Texture layer, how strongly it shows, and repeats per metre.</summary>
        public float Layer, Detail, Scale;
        public float Smooth, Metal, Glow;
        /// <summary>How much snow settles on faces that point up, 0 to 1. Above 1 it also holds on to steeper faces.</summary>
        public float Frost;

        static Paint Make(int hex, int layer, float detail, float scale, float smooth, float metal = 0, float glow = 0, float frost = 0)
        {
            return new Paint
            {
                Tint = new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255),
                Layer = layer, Detail = detail, Scale = scale, Smooth = smooth, Metal = metal, Glow = glow, Frost = frost
            };
        }

        public static Paint Snow(int hex = 0xE9EFF8) { return Make(hex, SnowTex, 0.35f, 0.4f, 0.25f); }
        public static Paint PackedSnow(int hex = 0xC9D3E4) { return Make(hex, PackedTex, 0.45f, 0.8f, 0.3f); }
        public static Paint Plaster(int hex) { return Make(hex, PlasterTex, 0.45f, 0.35f, 0.2f); }
        public static Paint Wood(int hex) { return Make(hex, PlankTex, 0.8f, 0.5f, 0.3f); }
        public static Paint Bark(int hex = 0x5B3E2B) { return Make(hex, BarkTex, 0.9f, 0.5f, 0.15f); }
        public static Paint Stone(int hex = 0x7C8393) { return Make(hex, StoneTex, 0.8f, 0.35f, 0.25f); }
        public static Paint Brick(int hex = 0x9A4A3A) { return Make(hex, BrickTex, 0.7f, 0.5f, 0.2f); }
        public static Paint Tiles(int hex = 0x4B5166) { return Make(hex, TileTex, 0.75f, 0.4f, 0.35f); }
        /// <summary>Painted machinery: scratched, half glossy.</summary>
        public static Paint Enamel(int hex) { return Make(hex, MetalTex, 0.35f, 0.5f, 0.55f); }
        public static Paint Steel(int hex = 0x8D95A3) { return Make(hex, MetalTex, 0.4f, 0.5f, 0.6f, 0.9f); }
        public static Paint Wool(int hex) { return Make(hex, WoolTex, 0.35f, 1.6f, 0.05f); }
        /// <summary>The same cloth with its full plaid pattern.</summary>
        public static Paint Plaid(int hex) { return Make(hex, WoolTex, 1, 1.6f, 0.05f); }
        /// <summary>Rows of stitches, 4 mm wide.</summary>
        public static Paint Knit(int hex) { return Make(hex, KnitTex, 0.85f, 15.6f, 0.05f); }
        /// <summary>Tightly woven work cloth.</summary>
        public static Paint Twill(int hex, float smooth = 0.2f) { return Make(hex, TwillTex, 0.6f, 9, smooth); }
        public static Paint Needles(int hex = 0x24543B) { return Make(hex, BarkTex, 0.5f, 1.5f, 0.1f); }
        /// <summary>Clean surface with a hint of grain: rubber, skin, plastic, polished wood.</summary>
        public static Paint Plain(int hex, float smooth = 0.4f) { return Make(hex, PlasterTex, 0.12f, 0.6f, smooth); }
        public static Paint Ice(int hex = 0x9CCBE8) { return Make(hex, SnowTex, 0.5f, 0.3f, 0.92f); }
        public static Paint Light(int hex, float glow = 4) { return Make(hex, PlasterTex, 0, 1, 0.5f, 0, glow); }

        /// <summary>The same surface with snow lying on top of it.</summary>
        public Paint Frosted(float amount = 1) { Paint p = this; p.Frost = amount; return p; }
        public Paint Scaled(float factor) { Paint p = this; p.Scale *= factor; return p; }

        /// <summary>For things that point along Z, such as sleeves and fingers: the cloth runs that way on all sides.</summary>
        public Paint Lengthwise() { return Scaled(-1); }

        public bool Equals(Paint o)
        {
            return Tint.Equals(o.Tint) && Layer == o.Layer && Detail == o.Detail && Scale == o.Scale && Smooth == o.Smooth && Metal == o.Metal && Glow == o.Glow && Frost == o.Frost;
        }

        public override bool Equals(object o) { return o is Paint && Equals((Paint)o); }
        public override int GetHashCode() { return Tint.r << 16 ^ Tint.g << 8 ^ Tint.b ^ (int)Layer << 24 ^ Glow.GetHashCode(); }
    }

    /// <summary>
    /// Builds smooth, bevelled meshes from simple solids. All shapes take a rotation around their own origin.
    /// Set Transform to place a group of shapes. Edges sharper than 40 degrees stay sharp.
    /// </summary>
    public class MeshBuilder
    {
        struct Corner : IEquatable<Corner>
        {
            public Vector3 Position, Normal;
            public Paint Paint;
            public bool Equals(Corner o) { return Position == o.Position && Normal == o.Normal && Paint.Equals(o.Paint); }
            public override bool Equals(object o) { return o is Corner && Equals((Corner)o); }
            public override int GetHashCode() { return Position.GetHashCode() ^ Normal.GetHashCode() * 31; }
        }

        /// <summary>Cosine of 40 degrees.</summary>
        const float Crease = 0.766f;

        readonly List<Corner> corners = new List<Corner>();
        int shapeStart;
        public Matrix4x4 Transform = Matrix4x4.identity;

        /// <summary>Places the shapes that follow. Call without arguments to reset.</summary>
        /// <summary>Builds everything with far fewer triangles and without rounded edges, for things that are seen from far away.</summary>
        public bool Coarse;

        public MeshBuilder At(Vector3 position = default, Quaternion? rotation = null, float scale = 1)
        {
            Transform = Matrix4x4.TRS(position, rotation ?? Quaternion.identity, Vector3.one * scale);
            return this;
        }

        // ---- Triangles ----

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Paint paint) { Triangle(a, b, c, Vector3.zero, Vector3.zero, Vector3.zero, paint); }

        /// <summary>A zero normal is worked out from the neighbouring faces of the same shape.</summary>
        void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Paint paint)
        {
            Add(a, na, paint); Add(b, nb, paint); Add(c, nc, paint);
        }

        void Add(Vector3 p, Vector3 n, Paint paint)
        {
            corners.Add(new Corner { Position = Transform.MultiplyPoint3x4(p), Normal = n == Vector3.zero ? n : Transform.MultiplyVector(n).normalized, Paint = paint });
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Paint paint)
        {
            if ((a - b).sqrMagnitude > 1e-12f && (b - c).sqrMagnitude > 1e-12f) Triangle(a, b, c, paint);
            if ((c - d).sqrMagnitude > 1e-12f && (d - a).sqrMagnitude > 1e-12f) Triangle(a, c, d, paint);
        }

        /// <summary>Ends a shape: smooths its normals. Called by every solid; call it after adding your own triangles.
        /// Pass -1 to round off every edge, for terrain.</summary>
        public MeshBuilder Smooth(float crease = Crease)
        {
            var faces = new Dictionary<Vector3Int, List<Vector3>>();
            for (int i = shapeStart; i < corners.Count; i += 3)
            {
                if (corners[i].Normal != Vector3.zero) continue;
                Vector3 n = Vector3.Cross(corners[i + 1].Position - corners[i].Position, corners[i + 2].Position - corners[i].Position);
                for (int k = 0; k < 3; k++)
                {
                    Vector3Int key = Key(corners[i + k].Position);
                    List<Vector3> list;
                    if (!faces.TryGetValue(key, out list)) faces[key] = list = new List<Vector3>(6);
                    list.Add(n);
                }
            }
            if (faces.Count > 0)
                for (int i = shapeStart; i < corners.Count; i += 3)
                {
                    if (corners[i].Normal != Vector3.zero) continue;
                    Vector3 own = Unit(Vector3.Cross(corners[i + 1].Position - corners[i].Position, corners[i + 2].Position - corners[i].Position));
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 sum = Vector3.zero;
                        foreach (Vector3 n in faces[Key(corners[i + k].Position)]) if (Vector3.Dot(Unit(n), own) > crease) sum += n;
                        Corner c = corners[i + k];
                        c.Normal = Unit(sum.sqrMagnitude > 0 ? sum : own);
                        corners[i + k] = c;
                    }
                }
            shapeStart = corners.Count;
            return this;
        }

        /// <summary>Vector3.normalized gives zero for the cross products of small triangles.</summary>
        static Vector3 Unit(Vector3 v) { float m = v.magnitude; return m > 1e-18f ? v / m : Vector3.up; }

        static Vector3Int Key(Vector3 p) { return Vector3Int.RoundToInt(p * 5000); }

        // ---- Solids ----

        /// <summary>Box with rounded edges. A negative bevel picks one that suits the size.</summary>
        public MeshBuilder Box(Vector3 centre, Vector3 size, Paint paint, float bevel = -1, Quaternion? rotation = null)
        {
            Quaternion q = rotation ?? Quaternion.identity;
            Vector3 h = size * 0.5f;
            float least = Mathf.Min(h.x, h.y, h.z), b = Coarse ? 0 : bevel < 0 ? least * 0.22f : Mathf.Min(bevel, least);
            Vector3 core = h - Vector3.one * b;
            for (int axis = 0; axis < 3; axis++)
                for (int side = -1; side <= 1; side += 2)
                {
                    int u = (axis + 1) % 3, v = (axis + 2) % 3;
                    float[] us = Lines(h[u], b), vs = Lines(h[v], b);
                    for (int i = 0; i < us.Length - 1; i++)
                        for (int k = 0; k < vs.Length - 1; k++)
                        {
                            Corner c0 = At(us[i], vs[k]), c1 = At(us[i + 1], vs[k]), c2 = At(us[i + 1], vs[k + 1]), c3 = At(us[i], vs[k + 1]);
                            if (side < 0) { Corner t = c1; c1 = c3; c3 = t; }
                            Triangle(c0.Position, c1.Position, c2.Position, c0.Normal, c1.Normal, c2.Normal, paint);
                            Triangle(c0.Position, c2.Position, c3.Position, c0.Normal, c2.Normal, c3.Normal, paint);
                        }

                    Corner At(float a, float d)
                    {
                        var p = new Vector3();
                        p[axis] = side * h[axis]; p[u] = a; p[v] = d;
                        var inner = new Vector3(Mathf.Clamp(p.x, -core.x, core.x), Mathf.Clamp(p.y, -core.y, core.y), Mathf.Clamp(p.z, -core.z, core.z));
                        Vector3 n = (p - inner).normalized;
                        if (b <= 0) { n = Vector3.zero; n[axis] = side; }
                        return new Corner { Position = centre + q * (inner + n * b), Normal = q * n };
                    }
                }
            shapeStart = corners.Count;
            return this;
        }

        static float[] Lines(float h, float b)
        {
            if (b <= 0) return new[] { -h, h };
            // The middle line sits where the rounded edge is halfway round.
            float m = h - b * 0.586f;
            return h - b < 1e-5f ? new[] { -h, -m, 0, m, h } : new[] { -h, -m, -h + b, h - b, m, h };
        }

        /// <summary>Turns a profile of (radius, height) points around the vertical axis, from bottom to top.</summary>
        public MeshBuilder Lathe(Vector3 foot, Vector2[] profile, Paint paint, int sides = 24, Quaternion? rotation = null)
        {
            Quaternion q = rotation ?? Quaternion.identity;
            if (Coarse) sides = Mathf.Max(6, sides / 2);
            for (int k = 0; k < sides; k++)
            {
                Vector3 a = Around(k, sides), b = Around(k + 1, sides);
                for (int i = 0; i < profile.Length - 1; i++)
                {
                    Vector2 p = profile[i], n = profile[i + 1];
                    Quad(foot + q * (a * p.x + Vector3.up * p.y), foot + q * (a * n.x + Vector3.up * n.y),
                        foot + q * (b * n.x + Vector3.up * n.y), foot + q * (b * p.x + Vector3.up * p.y), paint);
                }
            }
            return Smooth();
        }

        /// <summary>Cylinder, cone or anything between, closed and with rounded rims, standing on its foot.</summary>
        public MeshBuilder Cylinder(Vector3 foot, float bottom, float top, float height, Paint paint, int sides = 24, Quaternion? rotation = null, float bevel = -1)
        {
            float r0 = bevel < 0 ? Mathf.Min(height, bottom) * 0.12f : bevel, r1 = bevel < 0 ? Mathf.Min(height, top) * 0.12f : Mathf.Min(bevel, top);
            return Lathe(foot, new[]
            {
                new Vector2(0, 0), new Vector2(bottom - r0, 0), new Vector2(bottom - r0 * 0.3f, r0 * 0.3f), new Vector2(bottom, r0),
                new Vector2(top, height - r1), new Vector2(top - r1 * 0.3f, height - r1 * 0.3f), new Vector2(top - r1, height), new Vector2(0, height)
            }, paint, sides, rotation);
        }

        static Vector3 Around(int i, int sides)
        {
            float a = (i % sides) * Mathf.PI * 2 / sides;
            return new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
        }

        /// <summary>Sphere or ellipsoid. Detail 4 has 5120 triangles, each step less a quarter of that. Rough pushes the surface in and out by that share.</summary>
        public MeshBuilder Ball(Vector3 centre, Vector3 radii, Paint paint, int detail = 3, float rough = 0, float bumps = 2.5f, Quaternion? rotation = null)
        {
            Quaternion q = rotation ?? Quaternion.identity;
            if (Coarse) detail = Mathf.Max(Mathf.Min(detail, 1), detail - 1);
            float t = (1 + Mathf.Sqrt(5)) / 2;
            Vector3[] v =
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
            };
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            for (int i = 0; i < f.Length; i += 3) Facet(v[f[i]].normalized, v[f[i + 1]].normalized, v[f[i + 2]].normalized, detail);
            return Smooth();

            void Facet(Vector3 a, Vector3 b, Vector3 c, int left)
            {
                if (left == 0) { Triangle(Point(a), Point(b), Point(c), Normal(a), Normal(b), Normal(c), paint); return; }
                Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                Facet(a, ab, ca, left - 1); Facet(ab, b, bc, left - 1); Facet(ca, bc, c, left - 1); Facet(ab, bc, ca, left - 1);
            }

            Vector3 Point(Vector3 n) { return centre + q * Vector3.Scale(n, radii) * (rough == 0 ? 1 : 1 + rough * Noise(n * bumps)); }

            Vector3 Normal(Vector3 n)
            {
                return rough != 0 ? Vector3.zero : (q * new Vector3(n.x / radii.x, n.y / radii.y, n.z / radii.z)).normalized;
            }
        }

        public MeshBuilder Ball(Vector3 centre, float radius, Paint paint, int detail = 3, float rough = 0, float bumps = 2.5f)
        {
            return Ball(centre, Vector3.one * radius, paint, detail, rough, bumps);
        }

        /// <summary>Smooth noise from about -1 to 1 with two octaves.</summary>
        public static float Noise(Vector3 p)
        {
            return Wave(p) * 0.67f + Wave(p * 2.3f + Vector3.one * 5) * 0.33f;
        }

        static float Wave(Vector3 p)
        {
            float a = Mathf.PerlinNoise(p.x + 31.4f, p.y + 47.2f) + Mathf.PerlinNoise(p.y + 11.7f, p.z + 83.1f) + Mathf.PerlinNoise(p.z + 65.3f, p.x + 19.9f);
            return (a - 1.5f) * 1.6f;
        }

        /// <summary>Round tube through the given points with round ends. The radius runs from the first to the last value.</summary>
        public MeshBuilder Tube(Vector3[] points, float from, float to, Paint paint, int sides = 10, int steps = 6)
        {
            if (Coarse) { sides = Mathf.Max(4, sides / 2); steps = Mathf.Max(1, steps / 2); }
            var path = new List<Vector3>();
            for (int i = 0; i < points.Length - 1; i++)
                for (int k = 0; k < steps; k++)
                    path.Add(Curve(points[Mathf.Max(0, i - 1)], points[i], points[i + 1], points[Mathf.Min(points.Length - 1, i + 2)], k / (float)steps));
            path.Add(points[points.Length - 1]);

            var centres = new List<Vector3>();
            var radii = new List<float>();
            var ways = new List<Vector3>();
            Vector3 first = (path[1] - path[0]).normalized, last = (path[path.Count - 1] - path[path.Count - 2]).normalized;
            for (int k = 0; k <= 3; k++) { float a = k * Mathf.PI / 6; Ring(path[0] - first * from * Mathf.Cos(a), from * Mathf.Sin(a), first); }
            for (int i = 1; i < path.Count - 1; i++) Ring(path[i], Mathf.Lerp(from, to, i / (float)(path.Count - 1)), (path[i + 1] - path[i - 1]).normalized);
            for (int k = 3; k >= 0; k--) { float a = k * Mathf.PI / 6; Ring(path[path.Count - 1] + last * to * Mathf.Cos(a), to * Mathf.Sin(a), last); }

            Vector3 side = Vector3.Cross(first, Mathf.Abs(first.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var rings = new Vector3[centres.Count][];
            for (int i = 0; i < centres.Count; i++)
            {
                // Carried along the path, so the tube does not twist.
                side = Vector3.ProjectOnPlane(side, ways[i]).normalized;
                Vector3 other = Vector3.Cross(ways[i], side);
                rings[i] = new Vector3[sides];
                for (int k = 0; k < sides; k++)
                {
                    float a = k * Mathf.PI * 2 / sides;
                    rings[i][k] = centres[i] + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * radii[i];
                }
            }
            for (int i = 0; i < rings.Length - 1; i++)
                for (int k = 0; k < sides; k++)
                    Quad(rings[i][k], rings[i][(k + 1) % sides], rings[i + 1][(k + 1) % sides], rings[i + 1][k], paint);
            return Smooth();

            void Ring(Vector3 c, float r, Vector3 way) { centres.Add(c); radii.Add(r); ways.Add(way); }
        }

        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            return 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
        }

        /// <summary>Flat outline in X and Y, given clockwise as seen from -Z, pulled along Z with bevelled edges. It must be visible from its middle point.</summary>
        public MeshBuilder Slab(Vector3 centre, Vector2[] outline, float depth, Paint paint, float bevel = 0, Quaternion? rotation = null)
        {
            Quaternion q = rotation ?? Quaternion.identity;
            Vector2 middle = Vector2.zero;
            foreach (Vector2 p in outline) middle += p / outline.Length;
            float h = depth * 0.5f;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                Vector2 ia = Inset(a), ib = Inset(b);
                Quad(P(a, -h + bevel), P(a, h - bevel), P(b, h - bevel), P(b, -h + bevel), paint);
                if (bevel > 0)
                {
                    Quad(P(ia, -h), P(a, -h + bevel), P(b, -h + bevel), P(ib, -h), paint);
                    Quad(P(ib, h), P(b, h - bevel), P(a, h - bevel), P(ia, h), paint);
                }
                Triangle(P(middle, -h), P(ia, -h), P(ib, -h), paint);
                Triangle(P(middle, h), P(ib, h), P(ia, h), paint);
            }
            return Smooth();

            Vector2 Inset(Vector2 p) { return p - (p - middle).normalized * bevel; }
            Vector3 P(Vector2 p, float z) { return centre + q * new Vector3(p.x, p.y, z); }
        }

        /// <summary>A round thing along Z with any radius at any place: angle in degrees (0 is up, 90 is -X), share of the length from 0 to 1. Every facet can have its own paint, by its column and row.</summary>
        public MeshBuilder Cloth(float from, float to, Func<float, float, float> radius, Func<int, int, Paint> paint, int sides, int rows)
        {
            var points = new Vector3[rows + 1, sides];
            for (int i = 0; i <= rows; i++)
                for (int k = 0; k < sides; k++)
                {
                    float a = k * 360f / sides, r = radius(a, i / (float)rows);
                    points[i, k] = new Vector3(-Mathf.Sin(a * Mathf.Deg2Rad) * r, Mathf.Cos(a * Mathf.Deg2Rad) * r, Mathf.Lerp(from, to, i / (float)rows));
                }
            Vector3 low = new Vector3(0, 0, from), high = new Vector3(0, 0, to);
            for (int k = 0; k < sides; k++)
            {
                int n = (k + 1) % sides;
                for (int i = 0; i < rows; i++) Quad(points[i, k], points[i, n], points[i + 1, n], points[i + 1, k], paint(k, i));
                Triangle(low, points[0, n], points[0, k], paint(k, 0));
                Triangle(high, points[rows, k], points[rows, n], paint(k, rows - 1));
            }
            return Smooth();
        }

        /// <summary>
        /// The surface of anything that can be said as a distance: below 0 is inside. Parts that are joined softly flow into each other, which no other solid here can do.
        /// The shape has to fit into the box from low to high. Works like surface nets: one corner in each cell that the surface passes, one facet for each edge that it cuts.
        /// </summary>
        public MeshBuilder Sculpt(Vector3 low, Vector3 high, float cell, Func<Vector3, float> shape, Func<Vector3, Paint> paint)
        {
            // Faces in the outermost cells are not made. A margin keeps a shape that nearly fills its box closed there.
            low -= Vector3.one * (cell * 2);
            high += Vector3.one * cell;
            int nx = Mathf.CeilToInt((high.x - low.x) / cell) + 1, ny = Mathf.CeilToInt((high.y - low.y) / cell) + 1, nz = Mathf.CeilToInt((high.z - low.z) / cell) + 1;
            var d = new float[nx * ny * nz];
            // Most of the box is far from the surface. There, one value does for a whole block.
            const int block = 4;
            for (int bz = 0; bz < nz; bz += block) for (int by = 0; by < ny; by += block) for (int bx = 0; bx < nx; bx += block)
            {
                float middle = shape(low + new Vector3(bx + 1.5f, by + 1.5f, bz + 1.5f) * cell);
                bool far = Mathf.Abs(middle) > cell * block * 1.6f;
                for (int z = bz; z < Mathf.Min(bz + block, nz); z++) for (int y = by; y < Mathf.Min(by + block, ny); y++) for (int x = bx; x < Mathf.Min(bx + block, nx); x++)
                    d[x + y * nx + z * nx * ny] = far ? middle : shape(low + new Vector3(x, y, z) * cell);
            }
            for (int z = 0; z < nz; z++) for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
                if (d[x + y * nx + z * nx * ny] < 0 && (x < 2 || y < 2 || z < 2 || x == nx - 1 || y == ny - 1 || z == nz - 1))
                {
                    Debug.LogError("Sculpt box too small, the mesh has a hole: " + low + " to " + high);
                    x = nx; y = ny; z = nz;
                }
            int[] step = { 1, nx, nx * ny };
            Vector3[] way = { Vector3.right, Vector3.up, Vector3.forward };
            var spots = new Vector3[d.Length];
            var normals = new Vector3[d.Length];
            for (int z = 0; z < nz - 1; z++) for (int y = 0; y < ny - 1; y++) for (int x = 0; x < nx - 1; x++)
            {
                int at = x + y * nx + z * nx * ny, cuts = 0;
                Vector3 sum = Vector3.zero, slope = Vector3.zero;
                for (int axis = 0; axis < 3; axis++)
                    for (int k = 0; k < 4; k++)
                    {
                        int u = (axis + 1) % 3, v = (axis + 2) % 3, a = at + (k & 1) * step[u] + (k >> 1) * step[v];
                        float da = d[a], db = d[a + step[axis]];
                        slope[axis] += db - da;
                        if (da < 0 == db < 0) continue;
                        cuts++;
                        sum += (k & 1) * way[u] + (k >> 1) * way[v] + way[axis] * (da / (da - db));
                    }
                if (cuts == 0) continue;
                Vector3 p = low + (new Vector3(x, y, z) + sum / cuts) * cell;
                normals[at] = Unit(slope);
                // Cells cut corners; a small step along the slope puts the point back onto the surface.
                spots[at] = p - normals[at] * Mathf.Clamp(shape(p), -cell, cell) * 0.8f;
            }
            for (int z = 1; z < nz - 1; z++) for (int y = 1; y < ny - 1; y++) for (int x = 1; x < nx - 1; x++)
            {
                int at = x + y * nx + z * nx * ny;
                for (int axis = 0; axis < 3; axis++)
                {
                    bool inside = d[at] < 0;
                    if (inside == d[at + step[axis]] < 0) continue;
                    int u = step[(axis + 1) % 3], v = step[(axis + 2) % 3], a = at - u - v, b = at - v, c = at, e = at - u;
                    if (!inside) (b, e) = (e, b);
                    Paint one = paint((spots[a] + spots[b] + spots[c] + spots[e]) * 0.25f);
                    Triangle(spots[a], spots[b], spots[c], normals[a], normals[b], normals[c], one);
                    Triangle(spots[a], spots[c], spots[e], normals[a], normals[c], normals[e], one);
                }
            }
            shapeStart = corners.Count;
            return this;
        }

        /// <summary>A strand of fur or a loose thread end: three thin faces, lit like the surface it grows on.</summary>
        public MeshBuilder Tuft(Vector3 root, Vector3 tip, float wide, Paint paint)
        {
            Vector3 way = (tip - root).normalized, side = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized * wide;
            Quaternion third = Quaternion.AngleAxis(120, way);
            for (int k = 0; k < 3; k++)
            {
                Vector3 next = third * side;
                Triangle(root + side, root + next, tip, (way + side / wide * 0.6f).normalized, (way + next / wide * 0.6f).normalized, way, paint);
                side = next;
            }
            shapeStart = corners.Count;
            return this;
        }

        // ---- Result ----

        public Mesh Build(string name)
        {
            Smooth();
            var index = new Dictionary<Corner, int>(corners.Count);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colours = new List<Color32>();
            var surface = new List<Vector4>();
            var more = new List<Vector4>();
            var triangles = new int[corners.Count];
            for (int i = 0; i < corners.Count; i++)
            {
                Corner c = corners[i];
                int at;
                if (!index.TryGetValue(c, out at))
                {
                    index[c] = at = vertices.Count;
                    vertices.Add(c.Position);
                    normals.Add(c.Normal);
                    colours.Add(c.Paint.Tint);
                    surface.Add(new Vector4(c.Paint.Layer, c.Paint.Detail, c.Paint.Scale, c.Paint.Smooth));
                    more.Add(new Vector4(c.Paint.Metal, c.Paint.Glow, c.Paint.Frost, 0));
                }
                triangles[i] = at;
            }
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetUVs(0, surface);
            mesh.SetUVs(1, more);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
