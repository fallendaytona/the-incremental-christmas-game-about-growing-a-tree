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
                    fires.Add(fire);
                }
            }
            props = list.ToArray();
            braziers = fires.ToArray();
            // Only now, so that no draw of the props moves: every fire goes where nothing solid stands in its way.
            for (int i = 0, ring = 0, left = BraziersPerRing[0]; i < braziers.Length; i++, left--)
            {
                if (left == 0) left = BraziersPerRing[++ring];
                Settle(braziers, i, ring, props);
                braziers[i].MoveTo(0);
            }
        }

        /// <summary>How far along each avenue the lamps of a ring stand.</summary>
        public static IEnumerable<float> LampRows(int ring)
        {
            float from = ring == 0 ? 9 : Tuning.RingOuter[ring - 1] + 5;
            for (float r = from; r < Tuning.RingOuter[ring] - 3; r += 10 + ring * 7) yield return r;
        }

        /// <summary>How far beside the avenue's middle that lamp stands. Side counts the avenues in quarter turns.</summary>
        public static float LampAcross(int ring, float r, int side)
        {
            float x = 2.4f + r * 0.03f;
            return ((int)Math.Round(r / (10 + ring * 7)) + side) % 2 == 0 ? x : -x;
        }

        /// <summary>Whether something round touches a fire anywhere on its round.</summary>
        public static bool InLane(Brazier f, float x, float z, float radius)
        {
            double turn = Math.IEEERemainder(Math.Atan2(z, x) - f.Angle, Math.PI * 2);
            double a = f.Angle + Math.Max(-f.Swing, Math.Min(f.Swing, turn));
            double dx = x - f.Distance * Math.Cos(a), dz = z - f.Distance * Math.Sin(a), clear = f.Radius * Tuning.FireSpace + radius;
            return dx * dx + dz * dz < clear * clear;
        }

        /// <summary>Moves fire i from where it was drawn to the nearest try that is free. A patrol shortens its round if it must.</summary>
        static void Settle(Brazier[] fires, int i, int ring, Prop[] props)
        {
            float inner = ring == 0 ? Tuning.RingInnerStart : Tuning.RingOuter[ring - 1], outer = Tuning.RingOuter[ring];
            Brazier f = fires[i];
            float drawn = f.Angle, share = ((f.Distance - inner) / (outer - inner) - 0.2f) / 0.6f, peak = f.Pace * f.Swing * f.Distance;
            foreach (float swing in f.Swing > 0 ? new[] { 0.55f, 0.4f, 0.3f, 0.2f, 0.12f, 0.07f } : new[] { 0f })
                for (int t = 0; t < 600; t++)
                {
                    double s = share + t * 0.618034;
                    f.Distance = Lerp(inner, outer, 0.2f + 0.6f * (float)(s - Math.Floor(s)));
                    f.Angle = drawn + t * 2.3999632f;
                    f.Swing = swing;
                    // A shorter round is driven as fast as a long one.
                    if (swing > 0) f.Pace = peak / (swing * f.Distance);
                    if (!IsClear(fires, i, f, props)) continue;
                    fires[i] = f;
                    return;
                }
            throw new InvalidOperationException("No room for fire " + i);
        }

        static bool IsClear(Brazier[] fires, int i, Brazier f, Prop[] props)
        {
            foreach (Prop p in props) if (p.Size > Tuning.ShoveMax && InLane(f, p.X, p.Z, p.Size * 0.5f)) return false;
            for (int ring = 0; ring < Tuning.RingOuter.Length; ring++)
                foreach (float r in LampRows(ring))
                    for (int side = 0; side < 4; side++)
                    {
                        float across = LampAcross(ring, r, side), post = 0.3f * (1 + ring * 0.35f);
                        double q = side * Math.PI / 2, x = across * Math.Cos(q) + r * Math.Sin(q), z = r * Math.Cos(q) - across * Math.Sin(q);
                        if (InLane(f, (float)x, (float)z, post)) return false;
                    }
            int steps = 1 + (int)(2 * f.Swing * f.Distance / (f.Radius * Tuning.FireSpace));
            for (int k = 0; k <= steps; k++)
            {
                double a = f.Angle - f.Swing + 2 * f.Swing * k / steps;
                float x = f.Distance * (float)Math.Cos(a), z = f.Distance * (float)Math.Sin(a);
                for (int other = 0; other < i; other++) if (InLane(fires[other], x, z, f.Radius * Tuning.FireSpace)) return false;
            }
            return true;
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
