using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>
    /// Everything that bursts, flies or topples when something happens in the world. Also lends its snow, sparks and debris to
    /// the ball, the tree and the walls.
    /// </summary>
    public class Effects : MonoBehaviour
    {
        const int MaxFlights = 24;

        /// <summary>An absorbed thing on its way from the ground into the ball.</summary>
        class Flight
        {
            public Transform Thing;
            public MeshFilter Shape;
            public Material Skin;
            public Prop Prop;
            public bool Busy, Torn, Leaps;
            public float Age, Rattle, Fly, Arc, Spin;
            /// <summary>Middle of the thing at the start, and where it lands as a direction from the ball's middle.</summary>
            public Vector3 From, Way, Axis;
            public Quaternion Stood, Lands;
        }

        /// <summary>A lump of snow or light that spirals up the trunk after a deposit.</summary>
        struct Swirl
        {
            public Vector3 From;
            public float Wait, Age, Time, Angle, Wide, Top, Size, Turns, Dropped, Tree;
            public bool Light;
        }

        /// <summary>Cheer on its way to the player.</summary>
        struct Mote { public Vector3 At, Speed; public float Age, Hover, Size; }

        /// <summary>A thing that was hit but is too big: it shakes on its spot.</summary>
        struct Shudder { public int Prop; public float Age, Push; public Vector3 Axis; }

        /// <summary>Where the light of a standing lamp comes from, relative to its foot.</summary>
        public static readonly Vector3 LampHead = new Vector3(0, 3, 0.75f);

        static Effects current;

        /// <summary>Powder, slow clouds, and additive glitter. Clouds and powder fade; sparks shrink.</summary>
        public static ParticleSystem Snow, Mist, Sparks;

        /// <summary>How much the ground shakes at the viewer, 0 to 1. It fades by itself.</summary>
        public float Shake { get; private set; }

        Game game;
        WorldView world;
        BallView ball;
        Lamps lamps;
        Finale finale;
        Debris debris;
        Sprites glow;
        Vector3 eye;
        readonly Flight[] flights = new Flight[MaxFlights];
        readonly List<Swirl> swirls = new List<Swirl>();
        readonly List<Mote> motes = new List<Mote>();
        readonly List<Shudder> shudders = new List<Shudder>();
        readonly List<int> chimneys = new List<int>();
        float gustIn, smokeIn, meteorIn, meteorAge, moteSounds;
        Vector3 meteorFrom, meteorWay;

        public void Build(WorldView view)
        {
            current = this;
            world = view;
            ball = view.Ball;
            Snow = Fading(Kit.Particles("Powder", transform, Kit.Soft, 1600, 0.45f, 1.4f), 0.5f);
            Mist = Fading(Kit.Particles("Mist", transform, Kit.Soft, 700, -0.004f, 0.7f), 0.35f);
            Sparks = Kit.Particles("Sparks", transform, Kit.Glow, 2600, 0.05f, 1.2f);
            Mist.GetComponent<ParticleSystemRenderer>().maxParticleSize = 1.5f;
            debris = new Debris();
            glow = new Sprites("Motes", transform, Kit.Glow, 160);
            for (int i = 0; i < flights.Length; i++)
            {
                var skin = new Material(Kit.Surface);
                Transform t = Kit.Make("Flying thing", null, transform);
                t.GetComponent<MeshRenderer>().sharedMaterial = skin;
                t.gameObject.SetActive(false);
                flights[i] = new Flight { Thing = t, Shape = t.GetComponent<MeshFilter>(), Skin = skin };
            }
            lamps = new GameObject("Lamps").AddComponent<Lamps>();
            lamps.transform.SetParent(transform);
            lamps.Build(world);
            finale = new GameObject("Finale").AddComponent<Finale>();
            finale.transform.SetParent(transform);
            finale.Build();
        }

        /// <summary>Clouds grow while they fade away; Kit's particles shrink instead.</summary>
        static ParticleSystem Fading(ParticleSystem p, float first)
        {
            var size = p.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, first), new Keyframe(0.25f, 0.8f), new Keyframe(1, 1)));
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0.45f, 0.5f), new GradientAlphaKey(0, 1) });
            var colour = p.colorOverLifetime;
            colour.enabled = true;
            colour.color = fade;
            return p;
        }

        // ---- For the other views ----

        /// <summary>Powder snow. The particles are not lit; they have to stand out a little from the snow behind them.</summary>
        public static Color Powder(float alpha) { return new Color(0.80f, 0.88f, 1, alpha); }

        /// <summary>A heavy blow somewhere. Size is roughly the size of the thing in metres.</summary>
        public static void Jolt(Vector3 at, float size)
        {
            float share = 0.7f * size / (size + Vector3.Distance(at, current.eye) + 3);
            current.Shake = Mathf.Min(1, current.Shake + share * (1 - current.Shake * 0.5f));
        }

        /// <summary>One solid piece that falls, bounces and melts away.</summary>
        public static void Throw(Bit kind, Vector3 at, Vector3 speed, float size, float life) { current.debris.Throw(kind, at, speed, size, life); }

        /// <summary>A handful of pieces.</summary>
        public static void Scatter(Bit kind, int count, Vector3 at, float radius, Vector3 push, float spread, float size, float life)
        {
            for (int i = 0; i < count; i++)
                Throw(kind, at + Random.insideUnitSphere * radius, push * Random.Range(0.5f, 1.2f) + Random.insideUnitSphere * spread, size * Random.Range(0.45f, 1.3f), life * Random.Range(0.7f, 1.3f));
        }

        // ---- Events ----

        public void Bind(Game g)
        {
            // Things that were still shaking go back to their exact place first.
            foreach (Shudder s in shudders) Settle(s.Prop);
            shudders.Clear();
            swirls.Clear();
            motes.Clear();
            debris.Clear();
            Snow.Clear();
            Mist.Clear();
            Sparks.Clear();
            foreach (Flight f in flights) End(f);
            Shake = 0;
            meteorIn = 12;
            meteorAge = -1;

            game = g;
            chimneys.Clear();
            for (int i = 0; i < g.Props.Length; i++) if (g.Props[i].Tier == 8 || g.Props[i].Tier == 9) chimneys.Add(i);
            ball.Watch(g);
            lamps.Bind(g);
            finale.Bind(g);
            g.Absorbed += Absorb;
            g.Blocked += Block;
            g.PropReturned += Return;
            g.Deposited += _ => Deposit();
        }

        void Absorb(int i)
        {
            Prop p = game.Props[i];
            // The empty village copy has no size, so the light in its windows goes out with it.
            world.PropView(i).localScale = Vector3.zero;
            for (int k = shudders.Count - 1; k >= 0; k--) if (shudders[k].Prop == i) { Settle(i); shudders.RemoveAt(k); }

            Flight f = null;
            foreach (Flight other in flights) if (!other.Busy) { f = other; break; }
            Vector3 middle = new Vector3(p.X, p.Size * 0.4f, p.Z), centre = ball.Centre;
            if (f == null)
            {
                Snow.Burst(4, middle, p.Size * 0.3f, Vector3.up * 2, 1 + p.Size * 0.5f, p.Size * 0.4f, 0.7f, Powder(0.5f));
                ball.Swallow(p.Size, (middle - centre).normalized);
                return;
            }
            Vector3 away = middle - centre;
            away.y = 0;
            float gap = away.magnitude - ball.Diameter * 0.5f - p.Size * 0.5f;
            away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.forward;
            f.Busy = true;
            f.Torn = false;
            f.Leaps = gap > 0.12f * ball.Diameter + 0.1f;
            f.Prop = p;
            f.Age = 0;
            f.Rattle = (0.05f + 0.04f * Mathf.Pow(p.Size, 0.75f)) * Random.Range(0.8f, 1.2f);
            f.Fly = (0.2f + 0.055f * Mathf.Pow(p.Size, 0.8f)) * Random.Range(0.85f, 1.15f) + Mathf.Max(0, gap) * 0.03f;
            f.Arc = p.Size * 0.5f + ball.Diameter * 0.16f + Mathf.Max(0, gap) * 0.45f;
            f.From = middle;
            f.Way = (away * 0.75f + Vector3.up * Random.Range(0.45f, 1.1f) + Vector3.Cross(Vector3.up, away) * Random.Range(-0.55f, 0.55f)).normalized;
            f.Axis = Vector3.Cross(Vector3.up, -away) + Random.insideUnitSphere * 0.5f;
            f.Axis.Normalize();
            f.Spin = (Random.value < 0.75f ? 1 : -1) * (p.Size > 5 ? Random.Range(60f, 170f) : Random.Range(200f, 420f));
            f.Stood = Quaternion.Euler(0, p.Yaw, 0);
            f.Lands = Quaternion.FromToRotation(Vector3.up, f.Way) * Quaternion.Euler(Random.Range(-38f, 38f), Random.Range(0, 360f), Random.Range(-38f, 38f));
            f.Shape.sharedMesh = world.TierMesh(p.Tier);
            f.Skin.SetFloat("_GlowScale", 1);
            f.Thing.gameObject.SetActive(true);
            Pose(f, middle, f.Stood, Vector3.one);
            if (p.Tier >= 7) Sound.PlayAt("Rattle", middle, 0.8f, 1.3f - p.Size * 0.035f, p.Size, 0.12f);
        }

        static void Pose(Flight f, Vector3 middle, Quaternion turn, Vector3 stretch)
        {
            Vector3 size = stretch * f.Prop.Size;
            f.Thing.SetPositionAndRotation(middle - turn * Vector3.up * (0.4f * size.y), turn);
            f.Thing.localScale = size;
        }

        static void End(Flight f)
        {
            f.Busy = false;
            f.Thing.gameObject.SetActive(false);
        }

        void Fly(Flight f, float dt)
        {
            f.Age += dt;
            float size = f.Prop.Size, radius = ball.Diameter * 0.5f;
            Vector3 centre = ball.Centre, away = f.From - centre;
            away.y = 0;
            away.Normalize();
            if (f.Age < f.Rattle)
            {
                // Hit: it leans away from the ball and rattles harder and harder. Leaping things crouch first.
                float u = f.Age / f.Rattle, shake = Mathf.Sin(f.Age * (90 - Mathf.Min(45, size * 4)) + f.Spin) * 7 * u;
                Quaternion lean = Quaternion.AngleAxis(f.Leaps ? -6 * u : 13 * u, Vector3.Cross(Vector3.up, away)) * Quaternion.AngleAxis(shake, away);
                float crouch = f.Leaps ? 0.22f * Mathf.Sin(u * Mathf.PI) : 0.08f * u;
                Vector3 at = f.From + Vector3.down * size * 0.4f * crouch;
                Pose(f, KeepOff(at, centre, radius * 0.94f + size * 0.38f), lean * f.Stood, new Vector3(1 + crouch * 0.5f, 1 - crouch, 1 + crouch * 0.5f));
                if (f.Prop.Tier >= 7) f.Skin.SetFloat("_GlowScale", Mathf.PerlinNoise(f.Age * 25, size) * (1.3f - u));
                return;
            }
            if (!f.Torn)
            {
                f.Torn = true;
                f.From = KeepOff(f.From, centre, radius * 0.94f + size * 0.38f);
                Tear(f, away);
            }
            float t = Mathf.Clamp01((f.Age - f.Rattle) / f.Fly), e = t * t * (2.2f - 1.2f * t);
            Vector3 lands = centre + f.Way * (radius * 0.96f + size * 0.12f), rises = f.From + Vector3.up * size * 0.5f * Kit.Out(t * 2);
            Vector3 middle = Vector3.Lerp(rises, lands, e) + Vector3.up * f.Arc * 4 * t * (1 - t);
            middle = KeepOff(middle, centre, radius * 0.96f + size * Mathf.Lerp(0.36f, 0.12f, e));
            Quaternion turn = Quaternion.AngleAxis(f.Spin * (1 - e), f.Axis) * Quaternion.Slerp(Quaternion.AngleAxis(-f.Spin, f.Axis) * f.Stood, f.Lands, Kit.Smooth(e));
            // Stretched by the pull, back to normal on the way.
            float pull = 0.16f * Mathf.Sin(Mathf.Min(1, t * 1.6f) * Mathf.PI);
            Pose(f, middle, turn, new Vector3(1 - pull * 0.5f, 1 + pull, 1 - pull * 0.5f) * Mathf.Lerp(1, BallView.StuckScale, e));
            if (t < 1) return;

            End(f);
            ball.Stick(f.Shape.sharedMesh, f.Prop.Size, f.Way, f.Lands);
            Vector3 mark = centre + f.Way * radius;
            float share = size / ball.Diameter;
            Snow.Burst(size > 3 ? 9 : 5, mark, size * 0.3f, f.Way * (1 + size * 0.3f), 0.5f + size * 0.35f, 0.08f + size * 0.3f, 0.6f, Powder(0.55f));
            if (share > 0.2f) Scatter(Bit.Snow, 3, mark, size * 0.2f, f.Way * (1.5f + size * 0.25f), 1 + size * 0.2f, 0.03f + size * 0.07f, 0.9f);
            if (size < 3) Sound.PlayAt("Pop", mark, Mathf.Lerp(0.3f, 0.6f, share), 1.45f - size * 0.25f, 2, 0.05f);
            else
            {
                Sound.PlayAt("Thud", mark, 0.8f, 1.1f - size * 0.035f, size, 0.08f);
                Jolt(mark, size * 0.5f);
            }
        }

        static Vector3 KeepOff(Vector3 at, Vector3 centre, float gap)
        {
            Vector3 d = at - centre;
            float m = d.magnitude;
            return m >= gap || m < 1e-4f ? at : centre + d * (gap / m);
        }

        /// <summary>The moment a thing comes loose from the ground.</summary>
        void Tear(Flight f, Vector3 away)
        {
            Prop p = f.Prop;
            Vector3 foot = f.From - Vector3.up * p.Size * 0.3f;
            if (p.Tier < 7)
            {
                Snow.Burst(4 + p.Tier, foot, p.Size * 0.35f, Vector3.up * (0.8f + p.Size * 0.6f), 0.6f + p.Size * 0.6f, 0.08f + p.Size * 0.32f, 0.7f, Powder(0.55f));
                Scatter(Bit.Snow, 2 + p.Tier / 2, foot, p.Size * 0.3f, Vector3.up * (1.8f + p.Size * 0.8f), 0.8f + p.Size * 0.5f, 0.025f + p.Size * 0.05f, 0.9f);
                if (p.Tier == 3 || p.Tier == 4 || p.Tier == 6) Sound.PlayAt("Wood", foot, 0.4f, 1.3f - p.Size * 0.12f, 2, 0.07f);
                if (p.Tier == 4 || p.Tier == 6) Scatter(Bit.Splinter, 4, foot, p.Size * 0.3f, Vector3.up * 3, 2, p.Size * 0.09f, 1);
                return;
            }
            f.Skin.SetFloat("_GlowScale", 0);
            // Roots, frozen ground and a skirt of powder, then the snow from the roof.
            for (int i = 0; i < 12; i++)
            {
                Vector3 way = Quaternion.Euler(0, i * 30 + Random.Range(-12, 12), 0) * Vector3.forward;
                Vector3 rim = foot + way * p.Size * 0.42f;
                Throw(Bit.Dirt, rim, way * Random.Range(1f, 4f) + Vector3.up * Random.Range(3f, 5f + p.Size * 0.4f), p.Size * Random.Range(0.025f, 0.075f), 1.6f);
                if (i % 2 == 0) Throw(Bit.Snow, rim, way * Random.Range(2f, 5f) + Vector3.up * Random.Range(3f, 6f), p.Size * Random.Range(0.05f, 0.1f), 1.5f);
                Snow.Spawn(rim, way * (1.5f + p.Size * 0.35f) + Vector3.up * 1.5f, p.Size * Random.Range(0.25f, 0.45f), Random.Range(0.8f, 1.4f), Powder(0.5f));
            }
            if (p.Tier < 10) Scatter(Bit.Splinter, 9, foot, p.Size * 0.35f, Vector3.up * (4 + p.Size * 0.25f), 3 + p.Size * 0.2f, p.Size * 0.07f, 1.5f);
            else Scatter(Bit.Needles, 12, foot + Vector3.up * p.Size * 0.3f, p.Size * 0.4f, Vector3.up * 5, 5, p.Size * 0.05f, 1.6f);
            Vector3 roof = f.From + Vector3.up * p.Size * 0.4f;
            Scatter(Bit.Snow, 10, roof, p.Size * 0.4f, Vector3.up * 2 - away * 2, 2 + p.Size * 0.15f, p.Size * 0.08f, 1.8f);
            Snow.Burst(8, roof, p.Size * 0.4f, Vector3.zero, 1.5f, p.Size * 0.35f, 1.3f, Powder(0.4f));
            Sound.PlayAt(p.Tier == 10 ? "Burst" : "Slam", foot, 0.9f, 1.25f - p.Size * 0.035f, p.Size, 0.1f);
            Sound.PlayAt("Wood", foot, 0.8f, 0.9f - p.Size * 0.02f, p.Size, 0.1f);
            Jolt(foot, p.Size);
        }

        void Block(int i)
        {
            Prop p = game.Props[i];
            for (int k = 0; k < shudders.Count; k++) if (shudders[k].Prop == i && shudders[k].Age < 0.45f) return;
            for (int k = shudders.Count - 1; k >= 0; k--) if (shudders[k].Prop == i) shudders.RemoveAt(k);
            Vector3 centre = ball.Centre, way = new Vector3(p.X - centre.x, 0, p.Z - centre.z).normalized;
            float d = ball.Diameter, ratio = Mathf.Clamp01(d / p.Size);
            shudders.Add(new Shudder { Prop = i, Push = Mathf.Lerp(4, 15, ratio), Axis = Vector3.Cross(Vector3.up, way) });
            ball.Bump(way, 1);
            Vector3 mark = centre + way * d * 0.48f;
            Snow.Burst(16, mark, d * 0.2f, -way * 1.2f + Vector3.up, 0.8f + d * 0.45f, 0.14f + d * 0.28f, 0.9f, Powder(0.75f));
            Scatter(Bit.Snow, 6, mark, d * 0.15f, -way * (1 + d * 0.2f) + Vector3.up * 2, 1 + d * 0.3f, 0.03f + d * 0.04f, 1.1f);
            // Snow slides off whatever was hit.
            var top = new Vector3(p.X, p.Size * 0.75f, p.Z);
            Scatter(Bit.Snow, 9, top, p.Size * 0.35f, -way * 0.6f, 0.8f, 0.03f + p.Size * 0.05f, 1.6f);
            Snow.Burst(12, top, p.Size * 0.38f, Vector3.down, 0.7f, 0.1f + p.Size * 0.24f, 1.2f, Powder(0.6f));
            Sound.PlayAt("Thud", mark, 0.9f, Mathf.Clamp(1.5f - Mathf.Log(1 + p.Size) * 0.32f, 0.5f, 1.5f), 2 + p.Size, 0.1f);
            if (p.Tier == 3 || p.Tier == 4 || p.Tier >= 6 && p.Tier <= 8) Sound.PlayAt("Wood", mark, 0.5f, 1.1f - p.Size * 0.04f, 2 + p.Size, 0.1f);
            Jolt(mark, d * 0.7f);
        }

        void Settle(int i)
        {
            Transform t = world.PropView(i);
            t.localPosition = new Vector3(game.Props[i].X, 0, game.Props[i].Z);
            t.localRotation = Quaternion.Euler(0, game.Props[i].Yaw, 0);
        }

        void Return(int i)
        {
            Prop p = game.Props[i];
            var foot = new Vector3(p.X, p.Size * 0.1f, p.Z);
            if (Vector3.Distance(foot, eye) > 25 + p.Size * 12) return;
            Snow.Burst(7, foot, p.Size * 0.4f, Vector3.up * (0.6f + p.Size * 0.2f), 0.5f + p.Size * 0.4f, 0.08f + p.Size * 0.3f, 0.9f, Powder(0.45f));
            Sound.PlayAt("Pop", foot, 0.25f, 0.8f, 1 + p.Size * 0.5f, 0.2f);
        }

        void Deposit()
        {
            float d = ball.Diameter, big = Mathf.InverseLerp(0.5f, 14, d);
            Vector3 centre = ball.Centre, inward = new Vector3(-centre.x, 0, -centre.z).normalized;
            ball.Burst();
            float tree = TreeView.Shown(game.Height), top = Mathf.Max(1.6f, tree * 0.52f), wide = Mathf.Max(Tuning.BasinRadius - 0.3f, d * 0.3f), start = Mathf.Atan2(centre.z, centre.x);
            int lumps = Mathf.RoundToInt(Mathf.Lerp(9, 34, big)), lights = Mathf.RoundToInt(Mathf.Lerp(7, 22, big));
            for (int i = 0; i < lumps + lights; i++)
                swirls.Add(new Swirl
                {
                    From = centre + Random.insideUnitSphere * d * 0.38f, Wait = 0.1f + 0.5f * i / (lumps + lights) * Random.Range(0.6f, 1.3f), Time = Random.Range(1.15f, 1.6f) + big * 0.5f,
                    Angle = start + Random.Range(-0.5f, 0.5f), Wide = wide * Random.Range(0.85f, 1.2f), Top = top * Random.Range(0.8f, 1.25f), Turns = Random.Range(1.6f, 2.4f),
                    Size = Mathf.Max(0.05f, d * Random.Range(0.05f, 0.13f)), Tree = tree, Light = i % (lumps + lights) >= lumps
                });
            Vector3 rim = centre + inward * d * 0.4f;
            rim.y = Mathf.Min(rim.y, 1 + d * 0.2f);
            Snow.Burst(Mathf.RoundToInt(Mathf.Lerp(14, 60, big)), rim, d * 0.38f, inward * (2 + d * 0.3f) + Vector3.up * (1.2f + d * 0.2f), 1 + d * 0.45f, 0.14f + d * 0.27f, 1.2f, Powder(0.8f));
            Mist.Burst(Mathf.RoundToInt(Mathf.Lerp(4, 16, big)), rim, d * 0.5f, Vector3.up * 0.5f, 0.6f + d * 0.3f, 0.5f + d * 0.6f, 2.6f, Powder(0.32f));
            Scatter(Bit.Snow, Mathf.RoundToInt(Mathf.Lerp(10, 40, big)), rim, d * 0.35f, inward * (1.5f + d * 0.25f) + Vector3.up * (2.5f + d * 0.3f), 1.5f + d * 0.3f, 0.03f + d * 0.05f, 1.5f);
            int coins = Mathf.RoundToInt(Mathf.Lerp(8, 30, big));
            for (int i = 0; i < coins; i++)
            {
                Vector3 way = Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward;
                motes.Add(new Mote
                {
                    At = way * Tuning.TrunkRadius + Vector3.up * Random.Range(1f, 2.5f + d * 0.2f), Speed = way * Random.Range(1.5f, 4) + Vector3.up * Random.Range(3f, 6f) - inward * 2,
                    Age = -0.55f - i * 0.035f, Hover = Random.Range(0.55f, 0.85f), Size = Random.Range(0.07f, 0.12f)
                });
            }
            moteSounds = 0;
            Sound.PlayAt("Burst", rim, 0.9f, Mathf.Lerp(1.35f, 0.6f, big), 4 + d);
            Sound.PlayAt("Slam", rim, Mathf.Lerp(0.3f, 1, big), Mathf.Lerp(1.4f, 0.6f, big), 4 + d);
            Sound.Play("Chime", 0.35f + 0.2f * big);
            Jolt(rim, 0.6f + d * 0.8f);
        }

        // ---- Every frame ----

        public void Tick(Frame f)
        {
            eye = f.Eye;
            float dt = f.Dt;
            Shake *= Mathf.Exp(-4.2f * dt);
            if (Shake < 0.002f) Shake = 0;
            if (dt > 0)
            {
                foreach (Flight flight in flights) if (flight.Busy) Fly(flight, dt);
                TickShudders(dt);
                Ambience(f);
            }
            TickSwirls(dt);
            TickMotes(f);
            lamps.Tick(f);
            finale.Tick(f);
            debris.Tick(dt);
        }

        void TickShudders(float dt)
        {
            for (int k = shudders.Count - 1; k >= 0; k--)
            {
                Shudder s = shudders[k];
                s.Age += dt;
                Prop p = game.Props[s.Prop];
                Settle(s.Prop);
                if (s.Age > 0.9f) { shudders.RemoveAt(k); continue; }
                // A knock away from the ball, then a rattle that dies down. Bigger things answer more slowly.
                float beat = Mathf.Lerp(27, 11, Mathf.InverseLerp(0.5f, 14, p.Size)), fade = Mathf.Exp(-s.Age * 4.5f) * (1 - s.Age / 0.9f);
                Transform t = world.PropView(s.Prop);
                t.localRotation = Quaternion.AngleAxis(s.Push * fade * Mathf.Sin(s.Age * beat), s.Axis) * Quaternion.Euler(0, s.Push * 0.35f * fade * Mathf.Sin(s.Age * beat * 1.7f), 0) * t.localRotation;
                t.localPosition += Vector3.Cross(s.Axis, Vector3.up) * (p.Size * 0.0025f * s.Push * fade * Mathf.Sin(s.Age * beat * 1.3f));
                shudders[k] = s;
            }
        }

        void TickSwirls(float dt)
        {
            for (int i = swirls.Count - 1; i >= 0; i--)
            {
                Swirl s = swirls[i];
                if (s.Wait > 0) { s.Wait -= dt; swirls[i] = s; continue; }
                s.Age += dt;
                float u = s.Age / s.Time;
                if (u >= 1)
                {
                    if (s.Light) Sparks.Burst(5, On(s, 1), 0.3f, Vector3.up * 2, 2, 0.1f + s.Size * 0.5f, 0.7f, new Color(1, 0.72f, 0.35f, 0.7f));
                    swirls.RemoveAt(i);
                    continue;
                }
                Vector3 at = On(s, u);
                s.Dropped += dt;
                if (s.Light)
                {
                    float size = 0.12f + s.Size * 0.9f + s.Tree * 0.008f;
                    // One spark per 60th of a second whatever the frame rate.
                    while (s.Dropped > 0)
                    {
                        s.Dropped -= 1 / 60f;
                        Sparks.Spawn(On(s, Mathf.Clamp01(u - s.Dropped / s.Time)), Random.insideUnitSphere * 0.3f, size * Random.Range(0.5f, 1), Random.Range(0.25f, 0.6f), new Color(1, 0.66f, 0.3f, 0.4f));
                    }
                }
                else
                {
                    debris.Show(Bit.Snow, at, Quaternion.Euler(s.Age * 300, s.Angle * 500, s.Age * 210), s.Size * Kit.Smooth(u * 8) * (1 - Kit.In(u)));
                    if (s.Dropped > 0.05f)
                    {
                        s.Dropped = 0;
                        Snow.Spawn(at, Random.insideUnitSphere * 0.4f, s.Size * Random.Range(1.2f, 2.2f), 0.7f, Powder(0.3f));
                    }
                }
                swirls[i] = s;
            }
        }

        /// <summary>From the burst ball in an arc to the trunk, then round and round it, faster and tighter towards the crown.</summary>
        static Vector3 On(Swirl s, float u)
        {
            float climb = Mathf.Clamp01((u - 0.18f) / 0.82f), turn = s.Angle + s.Turns * Mathf.PI * 2 * Mathf.Pow(climb, 1.25f), high = 0.7f + s.Top * Mathf.Pow(climb, 1.4f);
            // Close to the trunk below the crown, then along the tips of the branches.
            float wide = Mathf.Max(Mathf.Lerp(s.Wide, Tuning.TrunkRadius * 0.75f, Mathf.Pow(climb, 0.8f)), TreeView.Crown(s.Tree, high) * 1.12f);
            var round = new Vector3(Mathf.Cos(turn) * wide, high, Mathf.Sin(turn) * wide);
            float join = Kit.Smooth(u / 0.34f);
            return Vector3.Lerp(s.From, round, join) + Vector3.up * s.Wide * 0.35f * Mathf.Sin(join * Mathf.PI);
        }

        void TickMotes(Frame f)
        {
            Vector3 ahead = Quaternion.Euler(0, f.Yaw, 0) * Vector3.forward, pocket = f.Eye + ahead * 0.75f + Vector3.down * 0.5f;
            float scale = 1 + Mathf.Max(0, f.Eye.y - 3) * 0.12f;
            moteSounds -= f.Dt;
            for (int i = motes.Count - 1; i >= 0; i--)
            {
                Mote m = motes[i];
                m.Age += f.Dt;
                if (m.Age > 0 && f.Dt > 0)
                {
                    if (m.Age < m.Hover)
                    {
                        // Popped out of the tree: slows down and hangs in the air for a moment.
                        m.Speed *= Mathf.Exp(-2.6f * f.Dt);
                        m.At += m.Speed * f.Dt;
                    }
                    else
                    {
                        float hurry = m.Age - m.Hover;
                        Vector3 to = pocket - m.At;
                        m.Speed = Vector3.Lerp(m.Speed, to.normalized * (4 + hurry * 38), Kit.Damp(5 + hurry * 12, f.Dt));
                        float step = m.Speed.magnitude * f.Dt;
                        m.At += m.Speed * f.Dt;
                        if (to.magnitude < step + 0.35f || hurry > 2.5f)
                        {
                            motes.RemoveAt(i);
                            if (f.Playing) Sparks.Burst(3, pocket + ahead * 0.25f, 0.06f, ahead, 0.7f, 0.05f, 0.35f, new Color(1, 0.75f, 0.35f, 0.6f));
                            if (moteSounds <= 0) { moteSounds = 0.06f; Sound.Play("Bell", 0.14f, 1.7f + 0.03f * (30 - Mathf.Min(30, motes.Count))); }
                            continue;
                        }
                    }
                }
                if (m.Age > 0)
                {
                    float size = m.Size * scale * Kit.OutBack(m.Age / 0.25f), pulse = 0.85f + 0.15f * Mathf.Sin(m.Age * 9 + i);
                    glow.Add(m.At, size * 3.2f, new Color(1, 0.5f, 0.15f, 0.35f * pulse));
                    glow.Add(m.At, size, new Color(1, 0.86f, 0.5f, 1));
                }
                motes[i] = m;
            }
            glow.Show();
        }

        /// <summary>Drifting snow, smoking chimneys and now and then a shooting star.</summary>
        void Ambience(Frame f)
        {
            float height = Mathf.Max(0, f.Eye.y - 3), scale = 1 + height * 0.1f;
            gustIn -= f.Dt;
            if (gustIn < 0)
            {
                gustIn = Random.Range(0.12f, 0.35f);
                Vector2 at = Random.insideUnitCircle * 26 * scale;
                float gust = 0.5f + Mathf.PerlinNoise(Time.time * 0.15f, 3), size = Random.Range(1.5f, 3.5f) * scale;
                Mist.Spawn(new Vector3(f.Eye.x + at.x, size * 0.2f, f.Eye.z + at.y), new Vector3(-3.6f, 0.1f, 1.3f) * gust * Mathf.Sqrt(scale), size, Random.Range(2.5f, 4.5f), Powder(0.05f * gust));
            }

            smokeIn -= f.Dt;
            if (smokeIn < 0)
            {
                smokeIn = 0.28f;
                foreach (int i in chimneys)
                {
                    Prop p = game.Props[i];
                    if (!p.Present) continue;
                    float dx = p.X - f.Eye.x, dz = p.Z - f.Eye.z, reach = 90 + height * 5;
                    if (dx * dx + dz * dz > reach * reach || Random.value < 0.35f) continue;
                    Vector3 pot = Quaternion.Euler(0, p.Yaw, 0) * (p.Tier == 8 ? new Vector3(0.19f, 1.07f, 0.16f) : new Vector3(0.1f, 0.76f, 0.32f)) * p.Size + new Vector3(p.X, 0, p.Z);
                    Mist.Spawn(pot, new Vector3(-0.5f, 1.5f, 0.2f) * (p.Size * 0.1f), p.Size * Random.Range(0.1f, 0.2f), Random.Range(3f, 5f), new Color(0.42f, 0.44f, 0.55f, 0.16f));
                }
            }

            meteorIn -= f.Dt;
            if (meteorIn < 0)
            {
                meteorIn = Random.Range(22f, 55f);
                meteorAge = 0;
                Quaternion q = Quaternion.Euler(0, Random.Range(0, 360f), 0);
                meteorFrom = f.Eye + q * new Vector3(-260, 330, 620);
                meteorWay = q * new Vector3(Random.Range(260f, 420f), -Random.Range(70f, 150f), 0);
            }
            if (meteorAge < 0) return;
            float before = meteorAge;
            meteorAge += f.Dt;
            for (float t = before; t < meteorAge; t += 0.012f)
            {
                float share = t / 1.1f;
                if (share > 1) { meteorAge = -1; break; }
                Sparks.Spawn(meteorFrom + meteorWay * share, Vector3.zero, 7 * Mathf.Sin(share * Mathf.PI) + 1, 0.55f, new Color(0.75f, 0.88f, 1, 0.5f));
            }
        }
    }

    /// <summary>What a flying piece is made of.</summary>
    public enum Bit { Snow, Splinter, Ice, Dirt, Needles }

    /// <summary>Many small solid pieces, drawn together. They fall, bounce, come to rest and melt.</summary>
    public class Debris
    {
        struct Piece
        {
            public Bit Kind;
            public Vector3 At, Speed, Axis;
            public Quaternion Turn;
            public float Size, Age, Life, Spin;
        }

        const int Max = 620, Kinds = 5, Shown = 480;

        readonly Piece[] pieces = new Piece[Max];
        readonly Mesh[] shapes = new Mesh[Kinds];
        readonly Matrix4x4[][] poses = new Matrix4x4[Kinds][];
        readonly int[] used = new int[Kinds];
        readonly RenderParams[] looks = new RenderParams[Kinds];
        int count, oldest;

        public Debris()
        {
            shapes[0] = new MeshBuilder().Ball(Vector3.zero, new Vector3(0.5f, 0.42f, 0.46f), Paint.Snow(), 2, 0.2f, 1.6f).Build("Clod");
            shapes[1] = new MeshBuilder().Box(Vector3.zero, new Vector3(0.16f, 0.1f, 1.1f), Paint.Wood(0x9A6A42)).Box(new Vector3(0.09f, 0.02f, 0.3f), new Vector3(0.1f, 0.07f, 0.7f), Paint.Wood(0x7A5236), -1, Quaternion.Euler(0, 9, 0)).Build("Splinter");
            shapes[2] = new MeshBuilder().Lathe(Vector3.down * 0.5f, new[] { new Vector2(0, 0), new Vector2(0.24f, 0.22f), new Vector2(0.3f, 0.55f), new Vector2(0.12f, 0.9f), new Vector2(0, 1) }, IceWalls.Ice(0xA9D8F2, 0.3f), 5).Build("Shard");
            shapes[3] = new MeshBuilder().Ball(Vector3.zero, new Vector3(0.5f, 0.4f, 0.45f), Paint.Stone(0x4A3A30).Scaled(3), 1, 0.3f, 1.8f).Build("Dirt");
            var tuft = new MeshBuilder();
            for (int i = 0; i < 5; i++) tuft.Box(Vector3.zero, new Vector3(0.16f, 0.05f, 1), Paint.Needles().Frosted(0.6f), -1, Quaternion.Euler(i * 23 - 40, i * 41, 0));
            shapes[4] = tuft.Build("Needles");
            for (int k = 0; k < Kinds; k++)
            {
                poses[k] = new Matrix4x4[Shown];
                looks[k] = new RenderParams(k == 2 ? IceWalls.Glass : Kit.Surface) { worldBounds = new Bounds(Vector3.zero, Vector3.one * 2500), shadowCastingMode = ShadowCastingMode.On, receiveShadows = true };
            }
        }

        public void Clear() { count = 0; }

        public void Throw(Bit kind, Vector3 at, Vector3 speed, float size, float life)
        {
            int i;
            if (count < Max) i = count++;
            else { i = oldest; oldest = (oldest + 1) % Max; }
            pieces[i] = new Piece { Kind = kind, At = at, Speed = speed, Axis = Random.onUnitSphere, Turn = Random.rotationUniform, Size = size, Life = life, Spin = Random.Range(150f, 700f) / (1 + size) };
        }

        /// <summary>Draws one piece for this frame only.</summary>
        public void Show(Bit kind, Vector3 at, Quaternion turn, float size)
        {
            int k = (int)kind;
            if (used[k] < Shown && size > 0) poses[k][used[k]++] = Matrix4x4.TRS(at, turn, Vector3.one * size);
        }

        public void Tick(float dt)
        {
            for (int i = count - 1; i >= 0; i--)
            {
                Piece p = pieces[i];
                p.Age += dt;
                if (p.Age >= p.Life) { pieces[i] = pieces[--count]; continue; }
                p.Speed.y -= 13 * dt;
                p.At += p.Speed * dt;
                p.Turn = Quaternion.AngleAxis(p.Spin * dt, p.Axis) * p.Turn;
                float floor = p.Size * 0.22f;
                if (p.At.y < floor && p.Speed.y < 0)
                {
                    p.At.y = floor;
                    p.Speed = new Vector3(p.Speed.x * 0.55f, p.Speed.y < -1.2f ? p.Speed.y * -0.32f : 0, p.Speed.z * 0.55f);
                    p.Spin *= 0.45f;
                }
                pieces[i] = p;
                // Melts into the ground at the end.
                float left = Kit.Smooth((p.Life - p.Age) / (p.Life * 0.35f));
                Show(p.Kind, p.At, p.Turn, p.Size * left);
            }
            for (int k = 0; k < Kinds; k++)
            {
                if (used[k] > 0) Graphics.RenderMeshInstanced(looks[k], shapes[k], 0, poses[k], used[k]);
                used[k] = 0;
            }
        }
    }

    /// <summary>Soft dots that are placed anew every frame: halos, bulbs and motes.</summary>
    public class Sprites
    {
        readonly ParticleSystem system;
        readonly ParticleSystem.Particle[] list;
        int count;

        public Sprites(string name, Transform parent, Material material, int max)
        {
            system = Kit.Particles(name, parent, material, max);
            var size = system.sizeOverLifetime;
            size.enabled = false;
            system.GetComponent<ParticleSystemRenderer>().maxParticleSize = 3;
            list = new ParticleSystem.Particle[max];
            for (int i = 0; i < max; i++) { list[i].startLifetime = 1000; list[i].remainingLifetime = 1000; }
        }

        public void Add(Vector3 at, float size, Color colour)
        {
            if (count == list.Length) return;
            list[count].position = at;
            list[count].startSize = size;
            list[count].startColor = colour;
            count++;
        }

        public void Show()
        {
            system.SetParticles(list, count);
            count = 0;
        }
    }
}
