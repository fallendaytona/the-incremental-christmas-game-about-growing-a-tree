using System;
using System.Collections.Generic;

namespace Snowstar.Core
{
    public struct Prop
    {
        public int Tier, Ring;
        public float X, Z, Size, Yaw;
        /// <summary>Seconds until the prop is back; zero or less means present.</summary>
        public float Respawn;
        public bool Present { get { return Respawn <= 0f; } }
    }

    public struct Brazier
    {
        public float X, Z, Radius;
    }

    /// <summary>The village: the same for every player and every run.</summary>
    public static class Layout
    {
        /// <summary>Minimum distance from a prop's centre to an avenue axis, per unit of prop size.</summary>
        public const float AvenueClearance = 1.6f;

        // Tier and count pairs per ring.
        static readonly int[][] Contents =
        {
            new[] { 0, 70, 1, 45, 2, 26, 3, 10 },
            new[] { 2, 24, 3, 34, 4, 26, 5, 12 },
            new[] { 4, 30, 5, 34, 6, 26, 7, 14 },
            new[] { 6, 26, 7, 28, 8, 22, 9, 5 },
            new[] { 8, 28, 9, 22, 10, 16 },
        };

        static readonly int[] BraziersPerRing = { 2, 4, 6, 8, 10 };

        public static void Build(out Prop[] props, out Brazier[] braziers)
        {
            var random = new Random(24121225);
            var list = new List<Prop>();
            var fires = new List<Brazier>();
            for (int ring = 0; ring < Contents.Length; ring++)
            {
                float inner = ring == 0 ? Tuning.RingInnerStart : Tuning.RingOuter[ring - 1];
                float outer = Tuning.RingOuter[ring];
                int[] c = Contents[ring];
                // Largest first: small props then fill the gaps.
                for (int i = c.Length - 2; i >= 0; i -= 2)
                    for (int n = 0; n < c[i + 1]; n++)
                        list.Add(Place(random, list, c[i], ring, inner, outer));
                for (int n = 0; n < BraziersPerRing[ring]; n++)
                {
                    float r = Lerp(inner, outer, 0.2f + 0.6f * (float)random.NextDouble());
                    double a = random.NextDouble() * Math.PI * 2;
                    fires.Add(new Brazier
                    {
                        X = r * (float)Math.Cos(a), Z = r * (float)Math.Sin(a), Radius = 2.5f + 2.5f * ring
                    });
                }
            }
            props = list.ToArray();
            braziers = fires.ToArray();
        }

        static Prop Place(Random random, List<Prop> placed, int tier, int ring, float inner, float outer)
        {
            float size = Tuning.TierSize[tier];
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                float lo = inner + size * 0.6f, hi = outer - size * 0.6f;
                // Square root keeps the density even over the ring's area.
                float r = (float)Math.Sqrt(lo * lo + (hi * hi - lo * lo) * random.NextDouble());
                double a = random.NextDouble() * Math.PI * 2;
                float x = r * (float)Math.Cos(a), z = r * (float)Math.Sin(a);
                if (Math.Min(Math.Abs(x), Math.Abs(z)) < size * AvenueClearance) continue;
                if (Overlaps(placed, x, z, size)) continue;
                return new Prop { Tier = tier, Ring = ring, X = x, Z = z, Size = size, Yaw = (float)random.NextDouble() * 360f };
            }
            throw new InvalidOperationException("No room for tier " + tier + " in ring " + ring);
        }

        static bool Overlaps(List<Prop> placed, float x, float z, float size)
        {
            foreach (Prop p in placed)
            {
                float dx = p.X - x, dz = p.Z - z, gap = (p.Size + size) * 0.55f;
                if (dx * dx + dz * dz < gap * gap) return true;
            }
            return false;
        }

        static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
    }
}
