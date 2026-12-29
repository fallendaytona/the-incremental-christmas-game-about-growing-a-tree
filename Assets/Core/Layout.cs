using System;
using System.Collections.Generic;

namespace ChristmasTree.Core
{
    public struct Prop
    {
        public int Tier, Ring;
        public float X, Z, Size, Yaw;
        /// <summary>Where it stands when nobody has moved it, and how fast it slides now.</summary>
        public float HomeX, HomeZ, SpeedX, SpeedZ;
        /// <summary>Seconds until the prop is back; zero or less means present.</summary>
        public float Respawn;
        public bool Present { get { return Respawn <= 0f; } }
    }

    /// <summary>Something upright the player bumps into. Owner is for the display: gnomes count up from 0, signs down from -1.</summary>
    public struct Bumper { public float X, Z, Radius, Height; public int Owner; }

    public struct Brazier
    {
        public float X, Z, Radius;
        /// <summary>Place on the ring. Fires on patrol swing around it by Swing radians; the others have none.</summary>
        public float Distance, Angle, Swing, Pace;
        /// <summary>Seconds until a doused fire burns again.</summary>
        public float Out;
        public bool Burning { get { return Out <= 0f; } }

        public void MoveTo(double seconds)
        {
            double a = Angle + Swing * Math.Sin(seconds * Pace);
            X = Distance * (float)Math.Cos(a);
            Z = Distance * (float)Math.Sin(a);
        }
    }

    /// <summary>The village: the same for every player and every run.</summary>
    public static class Layout
    {
        /// <summary>Minimum distance from a prop's centre to an avenue axis, per unit of prop size.</summary>
        public const float AvenueClearance = 1.6f;

        // Tier and count pairs per ring.
        static readonly int[][] Contents =
        {
            new[] { 11, 34, 0, 38, 12, 30, 13, 22, 14, 26, 1, 26, 15, 22, 16, 14, 2, 18, 17, 16, 18, 16, 3, 12, 19, 14, 20, 12, 7, 3 },
            new[] { 15, 50, 16, 30, 2, 40, 17, 34, 18, 26, 3, 44, 19, 24, 20, 24, 4, 44, 5, 26, 6, 10, 7, 12, 8, 3 },
            new[] { 3, 60, 20, 30, 4, 80, 5, 80, 6, 60, 7, 40, 8, 14, 9, 2 },
            new[] { 5, 90, 6, 80, 7, 80, 8, 60, 9, 14, 10, 4 },
            new[] { 6, 70, 7, 60, 8, 80, 9, 45, 10, 40 },
        };

        static readonly int[] BraziersPerRing = { 4, 6, 8, 10, 12 };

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
                    // Every second fire patrols, so no route is safe for ever.
                    float swing = n % 2 == 1 ? 0.55f : 0f;
                    var fire = new Brazier { Distance = r, Angle = (float)a, Radius = 2.5f + 2.5f * ring, Swing = swing, Pace = (1.1f + 0.9f * ring) / (0.55f * r) };
                    fire.MoveTo(0);
                    fires.Add(fire);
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
                // Buildings among small things keep their distance from the middle.
                float lo = inner + size * (size > Tuning.ShoveMax ? 1.6f : 0.6f), hi = outer - size * 0.6f;
                // Square root keeps the density even over the ring's area.
                float r = (float)Math.Sqrt(lo * lo + (hi * hi - lo * lo) * random.NextDouble());
                double a = random.NextDouble() * Math.PI * 2;
                float x = r * (float)Math.Cos(a), z = r * (float)Math.Sin(a);
                if (Math.Min(Math.Abs(x), Math.Abs(z)) < size * AvenueClearance) continue;
                if (Overlaps(placed, x, z, size)) continue;
                return new Prop { Tier = tier, Ring = ring, X = x, Z = z, HomeX = x, HomeZ = z, Size = size, Yaw = (float)random.NextDouble() * 360f };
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
