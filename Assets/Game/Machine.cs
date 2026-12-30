using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>
    /// The company pushing machine for balls that are taller than the player: a suitcase that unfolds into a cab on a scissor lift.
    /// It only changes the view, never the rules. Everything is placed from one number, how far it is unfolded, so it can turn back at any moment.
    /// The cab stays inside the ball's outline seen from above and over its top, so it cannot enter walls the ball does not touch.
    /// </summary>
    public class Machine : MonoBehaviour
    {
        const int Orange = 0xD9772B, Teal = 0x1E6B66, Cream = 0xE7D9B8, Dark = 0x23252C, Gold = 0xD9A441, Red = 0xB3262E, Green = 0x1F5A3A;
        const float UnfoldAt = 1.7f, FoldBelow = 1.5f;
        const int MostStages = 10, MostFlakes = 44;
        /// <summary>Height of the seated driver's eyes above the cab floor.</summary>
        const float EyeOverFloor = 1.15f;

        /// <summary>A moment of the unfolding that can be heard.</summary>
        struct Beat { public float At; public string Name; public float Loudness, Pitch; public int Steam; }

        static readonly Beat[] Beats =
        {
            new Beat { At = 0.165f, Name = "Slam", Loudness = 0.5f, Pitch = 1.3f, Steam = -1 }, new Beat { At = 0.2f, Name = "Switch", Loudness = 0.7f, Pitch = 1 }, new Beat { At = 0.24f, Name = "Servo", Loudness = 0.6f, Pitch = 0.9f, Steam = 8 },
            new Beat { At = 0.33f, Name = "Spring", Loudness = 0.45f, Pitch = 0.8f }, new Beat { At = 0.45f, Name = "Metal", Loudness = 0.6f, Pitch = 0.8f, Steam = 3 }, new Beat { At = 0.5f, Name = "Metal", Loudness = 0.6f, Pitch = 0.9f, Steam = 4 },
            new Beat { At = 0.58f, Name = "Metal", Loudness = 0.5f, Pitch = 1.1f }, new Beat { At = 0.63f, Name = "Slam", Loudness = 0.35f, Pitch = 1.6f, Steam = 2 }, new Beat { At = 0.68f, Name = "Pop", Loudness = 0.4f, Pitch = 1 },
            new Beat { At = 0.72f, Name = "Pop", Loudness = 0.4f, Pitch = 1.15f }, new Beat { At = 0.76f, Name = "Pop", Loudness = 0.4f, Pitch = 1.3f }, new Beat { At = 0.79f, Name = "Servo", Loudness = 0.4f, Pitch = 1.4f },
            new Beat { At = 0.85f, Name = "Thud", Loudness = 0.7f, Pitch = 0.8f, Steam = 2 }, new Beat { At = 0.9f, Name = "Switch", Loudness = 0.8f, Pitch = 0.8f }, new Beat { At = 0.96f, Name = "Rattle", Loudness = 0.35f, Pitch = 0.9f, Steam = 6 }
        };

        class Dial { public Transform Root, Needle; public Spring Turn; public float From; }

        Game game;
        BallView ball;
        bool open;
        float size, progress, yaw, lift;
        Vector2 lastBall;
        Vector3 velocity, push;
        float yawRate, lastYaw, clock;

        // On the ground: the case that everything comes out of, its wheels and the lift.
        Transform chassis, lid, axles, boom, pusher;
        readonly Transform[] wheels = new Transform[4], stagesA = new Transform[MostStages], stagesB = new Transform[MostStages];
        Spring3 sway;

        // The cab. Its origin is at the driver's eyes; the front slides up from below the chest while the ball is in the way.
        Transform cab, front, dash, wheel, lever, brake, bobble, bobbleHead, freshener, antenna, cap, stack, platform, seat, pedals;
        readonly Transform[] pillars = new Transform[2], roofs = new Transform[2], wipers = new Transform[2], arms = new Transform[2], forearms = new Transform[2], rollers = new Transform[2], beams = new Transform[2];
        readonly Dial[] dials = new Dial[3];
        Light headlight, cabLight;
        Material warning;
        Spring clear, steer, throttle, bounce, jolt;
        Spring3 nod, swing, lag, whip;
        readonly Spring[] press = new Spring[2];
        float rolled, puffIn, wiped, flakeIn, heat;
        /// <summary>Seconds left in which the machine takes in that its ball is gone.</summary>
        float sigh;
        Spring sag, limp;

        struct Flake { public Vector2 At, Way; public float Size, Fade; }
        readonly Flake[] flakes = new Flake[MostFlakes];
        readonly ParticleSystem.Particle[] shown = new ParticleSystem.Particle[MostFlakes];
        ParticleSystem glass, smoke;

        /// <summary>0 folded, 1 ready to drive.</summary>
        public float Progress { get { return progress; } }
        /// <summary>The hands belong on the wheel.</summary>
        public bool Driving { get { return (open || sigh > 0) && progress > 0.7f; } }
        /// <summary>Where the driver's eyes are, on the way up as well.</summary>
        public Vector3 Eyes { get; private set; }
        /// <summary>Tilt of the cab in degrees: pitch, yaw, roll.</summary>
        public Vector3 Tilt { get; private set; }
        /// <summary>The case, while it is still in the player's hands.</summary>
        public Transform Case { get { return chassis; } }
        public Transform Wheel { get { return wheel; } }
        public Transform Lever { get { return lever; } }
        readonly Transform[] posts = new Transform[2];
        public Transform Cab { get { return cab; } }
        public const float WheelRadius = 0.17f;

        /// <summary>The wheel of the later tiers, on the same column. Null while it is the plain one.</summary>
        Gadget committee;
        int wheelTier;

        /// <summary>Puts on the steering wheel of a tier.</summary>
        public void Fit(int tier)
        {
            tier = Mathf.Min(tier, GearModels.Highest(Upgrade.Steering));
            if (tier == wheelTier) return;
            wheelTier = tier;
            wheel.GetComponent<MeshRenderer>().enabled = tier == 0;
            if (committee == null) committee = GearModels.Wheel(WheelRadius, wheel);
            committee.Root.gameObject.SetActive(tier > 0);
        }

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector2 P(float r, float y) { return new Vector2(r, y); }
        static Quaternion Q(float x, float y, float z) { return Quaternion.Euler(x, y, z); }

        // ---- Building ----

        public void Build(BallView snowball)
        {
            ball = snowball;
            smoke = Kit.Particles("Machine steam", transform, Kit.Soft, 260, -0.05f, 1.6f);
            BuildChassis();
            BuildCab();
            BuildArms();
            Hide();
        }

        void BuildChassis()
        {
            Paint orange = Paint.Enamel(Orange), steel = Paint.Steel(), dark = Paint.Plain(Dark, 0.4f), leather = Paint.Plain(0x7A4A2B, 0.45f);
            // The case is half a metre wide when closed; its front faces the ball.
            var m = new MeshBuilder();
            m.Box(V(0, 0.07f, 0), V(0.56f, 0.13f, 0.4f), leather, 0.03f);
            foreach (int x in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 }) m.Box(V(x * 0.255f, 0.07f, z * 0.175f), V(0.07f, 0.14f, 0.07f), Paint.Enamel(Gold), 0.018f);
            m.Box(V(0, 0.135f, 0), V(0.5f, 0.02f, 0.34f), dark, 0.005f);
            m.Tube(new[] { V(-0.08f, 0.07f, -0.2f), V(-0.07f, 0.07f, -0.25f), V(0.07f, 0.07f, -0.25f), V(0.08f, 0.07f, -0.2f) }, 0.013f, 0.013f, dark, 8, 4);
            chassis = Kit.Make("Case", m.Build("Case"), transform);

            m = new MeshBuilder();
            m.Box(V(0, 0.04f, 0.2f), V(0.56f, 0.09f, 0.4f), leather, 0.03f);
            foreach (int x in new[] { -1, 1 }) m.Box(V(x * 0.15f, 0.04f, 0.2f), V(0.05f, 0.1f, 0.41f), Paint.Plain(0x4A2B1A, 0.4f), 0.01f);
            // Travel stickers.
            m.Cylinder(V(-0.02f, 0.082f, 0.24f), 0.07f, 0.07f, 0.006f, Paint.Enamel(Gold), 24);
            m.Slab(V(-0.02f, 0.09f, 0.225f), new[] { P(-0.035f, -0.02f), P(0, 0.05f), P(0.035f, -0.02f) }, 0.004f, Paint.Plain(Green), 0, Q(90, 0, 0));
            m.Box(V(0.2f, 0.084f, 0.13f), V(0.09f, 0.006f, 0.06f), Paint.Plain(Red), 0.002f, Q(0, 20, 0));
            m.Box(V(-0.2f, 0.084f, 0.1f), V(0.08f, 0.006f, 0.08f), Paint.Plain(Teal), 0.002f, Q(0, -12, 0));
            lid = Kit.Make("Case lid", m.Build("Case lid"), chassis, V(0, 0.14f, -0.2f));

            m = new MeshBuilder();
            m.Cylinder(V(-0.055f, 0, 0), 0.13f, 0.13f, 0.11f, dark, 26, Q(0, 0, -90), 0.03f);
            for (int i = 0; i < 12; i++) m.Box(Q(i * 30, 0, 0) * V(0, 0.128f, 0), V(0.1f, 0.018f, 0.028f), dark, 0.005f, Q(i * 30, 0, 0));
            foreach (int x in new[] { -1, 1 }) m.Cylinder(V(x * 0.052f, 0, 0), 0.062f, 0.05f, 0.014f, orange, 20, Q(0, 0, x * -90));
            for (int i = 0; i < 5; i++) m.Ball(Q(i * 72, 0, 0) * V(0.066f, 0.034f, 0), 0.008f, steel, 1);
            Mesh tyre = m.Build("Machine tyre");
            for (int i = 0; i < 4; i++) wheels[i] = Kit.Make("Tyre", tyre, chassis);

            // Two axles that slide out of the case, wider than the cab.
            m = new MeshBuilder();
            foreach (int z in new[] { -1, 1 }) m.Box(V(0, 0.055f, z * 0.24f), V(1.2f, 0.05f, 0.05f), orange, 0.012f);
            m.Box(V(0, 0.055f, 0), V(0.1f, 0.04f, 0.5f), steel, 0.01f);
            axles = Kit.Make("Axles", m.Build("Axles"), chassis);

            // One pair of scissor bars, a metre long, along Z and joined by rods. They stand wider than the cab, so the driver sees them past the seat.
            Mesh a = Bars(Paint.Enamel(Orange), 0.8f), b = Bars(Paint.Enamel(Cream), 0.73f);
            for (int i = 0; i < MostStages; i++)
            {
                stagesA[i] = Kit.Make("Scissor", a, transform);
                stagesB[i] = Kit.Make("Scissor", b, transform);
            }
            m = new MeshBuilder();
            foreach (int x in new[] { -1, 1 }) m.Box(V(x * 0.66f, 0, 0.5f), V(0.07f, 0.1f, 1.02f), orange, 0.02f);
            for (int i = 0; i < 4; i++) m.Box(V(0, 0, 0.1f + i * 0.27f), V(1.6f, 0.05f, 0.03f), steel, 0.01f);
            boom = Kit.Make("Boom", m.Build("Boom"), transform);

            m = new MeshBuilder();
            m.Cylinder(V(-0.42f, 0, 0), 0.2f, 0.2f, 0.84f, Paint.Wool(Red).Scaled(2), 28, Q(0, 0, -90), 0.05f);
            foreach (int x in new[] { -1, 1 }) m.Cylinder(V(x * 0.42f, 0, 0), 0.1f, 0.08f, 0.04f, steel, 20, Q(0, 0, x * -90));
            pusher = Kit.Make("Rear roller", m.Build("Rear roller"), transform);
        }

        static Mesh Bars(Paint paint, float half)
        {
            var m = new MeshBuilder();
            foreach (int x in new[] { -1, 1 }) m.Box(V(x * half, 0, 0), V(0.05f, 0.07f, 1), paint, 0.016f);
            for (int z = -1; z <= 1; z++) m.Cylinder(V(-half - 0.03f, 0, z * 0.48f), 0.02f, 0.02f, half * 2 + 0.06f, Paint.Steel(), 10, Q(0, 0, -90));
            return m.Build("Scissor bars");
        }

        void BuildCab()
        {
            Paint orange = Paint.Enamel(Orange), teal = Paint.Enamel(Teal), steel = Paint.Steel(), dark = Paint.Plain(Dark, 0.35f), cream = Paint.Plain(Cream, 0.4f), gold = Paint.Enamel(Gold);
            cab = Kit.Group("Cab", transform);

            // A thin grating, so that the lift, the wheels and the ground can be seen below the boots.
            var m = new MeshBuilder();
            foreach (int x in new[] { -1, 1 }) m.Box(V(x * 0.72f, -1.2f, 0.02f), V(0.1f, 0.12f, 1.5f), orange, 0.03f);
            foreach (float z in new[] { -0.7f, 0.74f }) m.Box(V(0, -1.2f, z), V(1.5f, 0.12f, 0.1f), orange, 0.03f);
            for (int i = 0; i < 9; i++) m.Box(V(0, -1.17f, -0.6f + i * 0.15f), V(1.4f, 0.03f, 0.022f), Paint.Steel(0x6A7280), 0.007f);
            m.Box(V(0, -1.15f, 0.5f), V(0.5f, 0.02f, 0.36f), Paint.Steel(0x6A7280), 0.008f);
            // A rail around the seat, on posts.
            m.Tube(new[] { V(-0.74f, -0.72f, 0.7f), V(-0.75f, -0.7f, 0), V(-0.73f, -0.7f, -0.66f), V(-0.62f, -0.7f, -0.74f), V(0.62f, -0.7f, -0.74f), V(0.73f, -0.7f, -0.66f), V(0.75f, -0.7f, 0), V(0.74f, -0.72f, 0.7f) }, 0.022f, 0.022f, teal, 12, 5);
            foreach (int x in new[] { -1, 1 })
                foreach (float z in new[] { -0.68f, 0, 0.6f }) m.Cylinder(V(x * 0.735f, -1.16f, z), 0.018f, 0.018f, 0.46f, teal, 12).Cylinder(V(x * 0.735f, -1.14f, z), 0.03f, 0.03f, 0.03f, gold, 14);
            platform = Kit.Make("Floor", m.Build("Cab floor"), cab);
            m = new MeshBuilder();
            m.Box(V(0, -0.2f, 0), V(0.16f, 0.4f, 0.16f), dark, 0.03f);
            m.Box(V(0, 0.05f, 0), V(0.52f, 0.13f, 0.5f), Paint.Plaid(Red), 0.05f);
            m.Box(V(0, 0.34f, -0.34f), V(0.5f, 0.55f, 0.12f), Paint.Plaid(Red), 0.05f, Q(-14, 0, 0));
            foreach (int x in new[] { -1, 1 })
            {
                m.Tube(new[] { V(x * 0.29f, 0.05f, -0.2f), V(x * 0.31f, 0.24f, -0.18f), V(x * 0.31f, 0.27f, 0.02f), V(x * 0.31f, 0.26f, 0.16f) }, 0.018f, 0.018f, steel, 10, 5);
                m.Box(V(x * 0.31f, 0.285f, 0.03f), V(0.075f, 0.04f, 0.28f), dark, 0.018f);
            }
            // The engine behind the seat, which a look over the shoulder finds.
            m.Box(V(0, -0.08f, -0.56f), V(0.5f, 0.3f, 0.22f), teal, 0.04f);
            foreach (int x in new[] { -1, 0, 1 })
            {
                m.Cylinder(V(x * 0.15f, 0.05f, -0.56f), 0.055f, 0.05f, 0.15f, steel, 20, null, 0.01f);
                for (int k = 0; k < 4; k++) m.Cylinder(V(x * 0.15f, 0.075f + k * 0.028f, -0.56f), 0.066f, 0.066f, 0.01f, Paint.Steel(0x6A7280), 20);
                m.Ball(V(x * 0.15f, 0.215f, -0.56f), 0.024f, gold, 2);
            }
            seat = Kit.Make("Seat", m.Build("Seat"), cab, V(0, -0.83f, -0.14f));
            m = new MeshBuilder();
            foreach (int x in new[] { -1, 1 })
            {
                m.Box(V(x * 0.14f, -1.03f, 0.56f), V(0.13f, 0.025f, 0.19f), Paint.Plain(Dark, 0.3f), 0.01f, Q(-38, 0, 0));
                m.Tube(new[] { V(x * 0.14f, -1.05f, 0.58f), V(x * 0.14f, -1, 0.7f), V(x * 0.14f, -0.9f, 0.76f) }, 0.014f, 0.014f, steel, 8, 3);
            }
            pedals = Kit.Make("Pedals", m.Build("Pedals"), cab);

            front = Kit.Group("Front", cab);
            BuildDash(orange, teal, steel, dark, cream, gold);

            for (int i = 0; i < 2; i++)
            {
                int x = i == 0 ? -1 : 1;
                m = new MeshBuilder();
                m.Tube(new[] { Vector3.zero, V(0, 0.85f, 0), V(0, 1.72f, -0.02f) }, 0.024f, 0.02f, teal, 12, 4);
                foreach (float y in new[] { 0.02f, 0.72f, 1.68f }) m.Cylinder(V(0, y, 0), 0.034f, 0.034f, 0.045f, gold, 16, null, 0.008f);
                pillars[i] = Kit.Make("Pillar", m.Build("Pillar"), front, V(x * 0.82f, -1.12f, 0.78f));

                // Half a roof, hinged at the top of its pillar. It lies towards the middle when open.
                m = new MeshBuilder();
                m.Box(V(-x * 0.42f, 0.03f, -0.7f), V(0.85f, 0.05f, 1.6f), Paint.Enamel(Orange).Frosted(), 0.02f);
                m.Box(V(-x * 0.42f, 0.005f, 0.09f), V(0.85f, 0.075f, 0.05f), cream, 0.02f);
                for (int k = 0; k < 4; k++) m.Box(V(-x * (0.1f + k * 0.21f), 0.005f, 0.118f), V(0.085f, 0.06f, 0.008f), Paint.Enamel(Red), 0.003f, Q(0, 0, 0));
                roofs[i] = Kit.Make("Roof", m.Build("Roof half"), front, V(x * 0.82f, 0.6f, 0.76f));

                m = new MeshBuilder();
                m.Tube(new[] { Vector3.zero, V(0.09f, 0.012f, 0.004f), V(0.2f, 0.006f, 0) }, 0.0075f, 0.005f, dark, 7, 3);
                m.Box(V(0.215f, 0.004f, 0), V(0.29f, 0.013f, 0.009f), dark, 0.003f);
                m.Ball(Vector3.zero, 0.014f, steel, 2);
                wipers[i] = Kit.Make("Wiper", m.Build("Wiper"), front, V(-0.42f + i * 0.44f, -0.375f, 0.79f));

                // Headlights on brackets below the windscreen.
                m = new MeshBuilder();
                m.Lathe(V(0, 0, -0.1f), new[] { P(0, 0), P(0.05f, 0.005f), P(0.085f, 0.05f), P(0.095f, 0.13f), P(0.1f, 0.14f), P(0.085f, 0.145f), P(0.08f, 0.12f), P(0, 0.115f) }, teal, 24, Q(90, 0, 0));
                m.Ball(V(0, 0, 0.022f), V(0.078f, 0.078f, 0.028f), Paint.Light(0xFFE3B0, 5), 2);
                beams[i] = Kit.Make("Headlight", m.Build("Headlight"), front, V(x * 0.62f, -0.62f, 0.98f));
                Kit.Make("Beam", Beam(), beams[i], V(0, 0, 0.05f), Kit.Cone);
            }
            headlight = Kit.Group("Headlight glow", front, V(0, -0.6f, 1.05f)).gameObject.AddComponent<Light>();
            headlight.type = LightType.Spot;
            headlight.color = new Color(1, 0.84f, 0.6f);
            headlight.spotAngle = 62;
            headlight.innerSpotAngle = 20;
            cabLight = Kit.Group("Cab lamp", front, V(0, 0.2f, 0.28f)).gameObject.AddComponent<Light>();
            cabLight.type = LightType.Point;
            cabLight.color = new Color(1, 0.8f, 0.6f);
            cabLight.range = 1.7f;

            // Hangs from the roof on a thread.
            m = new MeshBuilder();
            m.Tube(new[] { Vector3.zero, V(0.002f, -0.09f, 0), V(0, -0.17f, 0) }, 0.0016f, 0.0016f, cream, 5, 3);
            var mitten = new[] { P(-0.03f, -0.062f), P(-0.034f, -0.01f), P(-0.052f, -0.002f), P(-0.056f, 0.022f), P(-0.04f, 0.03f), P(-0.03f, 0.018f), P(-0.028f, 0.05f), P(-0.012f, 0.066f), P(0.012f, 0.066f), P(0.028f, 0.05f), P(0.03f, -0.062f) };
            m.Slab(V(0, -0.23f, 0), mitten, 0.006f, Paint.Plain(0x3E8F5C, 0.3f), 0.0015f);
            m.Box(V(0, -0.285f, 0), V(0.07f, 0.02f, 0.01f), Paint.Plain(Cream), 0.003f);
            m.Ball(V(0, -0.215f, 0), V(0.015f, 0.015f, 0.005f), Paint.Plain(Gold), 1);
            freshener = Kit.Make("Air freshener", m.Build("Air freshener"), front, V(-0.4f, 0.53f, 0.74f));

            // A whip aerial with a pennant.
            m = new MeshBuilder();
            m.Tube(new[] { Vector3.zero, V(0, 0.45f, 0), V(0, 0.95f, 0) }, 0.009f, 0.004f, dark, 7, 3);
            m.Slab(V(0, 0.86f, 0), new[] { P(0, -0.055f), P(0, 0.06f), P(0.17f, 0) }, 0.005f, Paint.Plain(Red), 0, Q(0, 60, 0));
            m.Ball(V(0, 0.96f, 0), 0.014f, gold, 2);
            antenna = Kit.Make("Aerial", m.Build("Aerial"), front, V(1, -0.62f, 1.05f));

            // The exhaust stack, with a lid that claps.
            m = new MeshBuilder();
            m.Tube(new[] { V(0.25f, -0.4f, 0), V(0.03f, -0.36f, 0), V(0, -0.2f, 0), V(0, 0.36f, 0) }, 0.035f, 0.035f, steel, 14, 5);
            m.Cylinder(V(0, 0.02f, 0), 0.05f, 0.05f, 0.24f, Paint.Steel(0x5A606C), 18);
            stack = Kit.Make("Exhaust", m.Build("Exhaust"), front, V(-1.02f, -0.55f, 0.98f));
            cap = Kit.Make("Exhaust lid", new MeshBuilder().Cylinder(V(0, 0, 0.038f), 0.046f, 0.046f, 0.012f, Paint.Enamel(Red), 18).Build("Exhaust lid"), stack, V(0, 0.4f, -0.038f));

            glass = Kit.Particles("Snow on the windscreen", front, Kit.Soft, MostFlakes);
            var main = glass.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var shrink = glass.sizeOverLifetime;
            shrink.enabled = false;
        }

        void BuildDash(Paint orange, Paint teal, Paint steel, Paint dark, Paint cream, Paint gold)
        {
            var m = new MeshBuilder();
            // The origin is the hinge at the bottom.
            m.Box(V(0, 0.2f, 0.06f), V(0.88f, 0.3f, 0.2f), orange, 0.06f);
            m.Box(V(0, 0.345f, 0.07f), V(0.83f, 0.045f, 0.19f), dark, 0.02f);
            m.Box(V(0, 0.2f, -0.045f), V(0.76f, 0.19f, 0.03f), teal, 0.012f, Q(14, 0, 0));
            // Low wings, so the rollers on the ball stay in sight.
            foreach (int x in new[] { -1, 1 })
            {
                m.Box(V(x * 0.57f, 0.1f, 0.07f), V(0.34f, 0.2f, 0.18f), orange, 0.05f);
                m.Box(V(x * 0.58f, 0.2f, 0.075f), V(0.3f, 0.03f, 0.16f), dark, 0.014f);
                for (int i = 0; i < 4; i++) m.Box(V(x * 0.57f, 0.06f + i * 0.03f, -0.022f), V(0.18f, 0.011f, 0.012f), dark, 0.004f);
                foreach (float y in new[] { 0.09f, 0.3f }) m.Ball(V(x * 0.405f, y, -0.042f), 0.011f, steel, 1);
            }
            // A memo held by a pin.
            m.Box(V(0.27f, 0.2f, -0.066f), V(0.09f, 0.1f, 0.003f), Paint.Plain(0xF4EFC0, 0.1f), 0, Q(14, 0, 5));
            for (int i = 0; i < 4; i++) m.Box(V(0.27f, 0.228f - i * 0.018f, -0.061f - i * 0.0045f), V(0.06f - i % 2 * 0.02f, 0.005f, 0.003f), Paint.Plain(0x5A5F70), 0, Q(14, 0, 5));
            m.Ball(V(0.272f, 0.246f, -0.06f), 0.009f, Paint.Plain(Red, 0.7f), 2);
            dash = Kit.Make("Dashboard", m.Build("Dashboard"), front, V(0, -0.75f, 0.68f));

            // Stamina and size on the sides, speed in the middle.
            int[] colours = { 0xE8662A, 0x7FD0E8, 0xE7C35A };
            float[] at = { -0.27f, 0, 0.27f };
            for (int i = 0; i < 3; i++) dials[i] = MakeDial(i, colours[i], V(at[i], 0.375f + (i == 1 ? 0.012f : 0), 0.01f), i == 1 ? 1.15f : 1);

            warning = new Material(Kit.Surface);
            m = new MeshBuilder();
            m.Cylinder(Vector3.zero, 0.022f, 0.02f, 0.012f, steel, 18);
            m.Ball(V(0, 0.012f, 0), V(0.0165f, 0.02f, 0.0165f), Paint.Light(0xFF4A1E, 1), 2);
            Kit.Make("Heat warning", m.Build("Heat warning"), dash, V(0.385f, 0.365f, 0.0f)).GetComponent<MeshRenderer>().sharedMaterial = warning;

            // The wheel turns around Z; the driver sits on its -Z side.
            m = new MeshBuilder();
            var rim = new Vector3[29];
            for (int i = 0; i < rim.Length; i++) { float a = i * Mathf.PI * 2 / (rim.Length - 1); rim[i] = V(Mathf.Cos(a), Mathf.Sin(a), 0) * WheelRadius; }
            m.Tube(rim, 0.0145f, 0.0145f, dark, 12, 2);
            for (int i = 0; i < 24; i++) { float a = (i + 0.5f) * Mathf.PI / 12; m.Ball(V(Mathf.Cos(a), Mathf.Sin(a), 0.045f) * (WheelRadius + 0.002f), V(0.009f, 0.009f, 0.013f), Paint.Plain(0x35383F, 0.3f), 1); }
            foreach (float a in new[] { 90f, 210f, 330f })
            {
                Vector3 way = Q(0, 0, a) * Vector3.right;
                m.Tube(new[] { V(0, 0, 0.02f), way * 0.08f + V(0, 0, 0.016f), way * WheelRadius }, 0.013f, 0.009f, cream, 8, 3);
            }
            m.Cylinder(V(0, 0, 0.035f), 0.045f, 0.04f, 0.035f, orange, 24, Q(-90, 0, 0));
            m.Cylinder(V(0, 0, 0.003f), 0.028f, 0.027f, 0.006f, gold, 24, Q(-90, 0, 0));
            m.Slab(V(0, 0, -0.005f), new[] { P(-0.015f, -0.012f), P(0, 0.02f), P(0.015f, -0.012f) }, 0.004f, Paint.Plain(Green));
            wheel = Kit.Make("Wheel", m.Build("Machine wheel"), front, V(0, -0.555f, 0.5f));

            m = new MeshBuilder();
            m.Tube(new[] { Vector3.zero, V(0, 0.1f, 0), V(0, 0.2f, -0.01f) }, 0.009f, 0.008f, steel, 10, 3);
            m.Ball(V(0, 0.215f, -0.01f), V(0.026f, 0.024f, 0.026f), Paint.Enamel(Red), 3);
            m.Cylinder(V(0, -0.01f, 0), 0.03f, 0.018f, 0.04f, dark, 16);
            Mesh stick = m.Build("Lever");
            lever = Kit.Make("Charge lever", stick, front, V(0.31f, -0.63f, 0.52f));
            brake = Kit.Make("Lift lever", stick, front, V(-0.31f, -0.66f, 0.53f));
            brake.localScale = Vector3.one * 0.85f;
            m = new MeshBuilder();
            m.Cylinder(V(0, -0.075f, 0), 0.028f, 0.04f, 0.075f, dark, 16);
            m.Tube(new[] { V(0, -0.06f, 0), V(0, -0.22f, 0.05f), V(0, -0.52f, 0.09f) }, 0.022f, 0.03f, steel, 10, 3);
            Mesh column = m.Build("Lever column");
            posts[0] = Kit.Make("Lever column", column, front, lever.localPosition);
            posts[1] = Kit.Make("Lever column", column, front, brake.localPosition);

            // The bobblehead: a snowman with a loose head.
            m = new MeshBuilder();
            m.Cylinder(Vector3.zero, 0.034f, 0.03f, 0.012f, gold, 22);
            m.Ball(V(0, 0.036f, 0), V(0.031f, 0.028f, 0.031f), Paint.Snow(0xF4F7FC), 3);
            foreach (float y in new[] { 0.03f, 0.044f }) m.Ball(V(0, y, -0.0295f), 0.0036f, dark, 1);
            m.Tube(new[] { V(0, 0.05f, 0), V(0.003f, 0.06f, 0), V(0, 0.068f, 0) }, 0.004f, 0.004f, steel, 6, 3);
            bobble = Kit.Make("Bobblehead", m.Build("Bobblehead"), dash, V(0.56f, 0.212f, 0.04f));
            bobble.localScale = Vector3.one * 1.15f;
            m = new MeshBuilder();
            m.Ball(V(0, 0.028f, 0), 0.029f, Paint.Snow(0xF4F7FC), 3);
            m.Cylinder(V(0, 0.027f, -0.027f), 0.006f, 0.0008f, 0.028f, Paint.Plain(0xE8702A, 0.4f), 10, Q(-90, 0, 0));
            foreach (int x in new[] { -1, 1 }) m.Ball(V(x * 0.01f, 0.037f, -0.025f), 0.0036f, dark, 1);
            m.Lathe(V(0, 0.048f, 0), new[] { P(0, 0), P(0.033f, 0), P(0.034f, 0.003f), P(0.021f, 0.005f), P(0.022f, 0.032f), P(0.019f, 0.034f), P(0, 0.034f) }, dark, 20);
            m.Cylinder(V(0, 0.053f, 0), 0.0225f, 0.0225f, 0.007f, Paint.Plain(Red), 20, null, 0.001f);
            bobbleHead = Kit.Make("Loose head", m.Build("Bobblehead head"), bobble, V(0, 0.062f, 0));
        }

        Dial MakeDial(int kind, int colour, Vector3 at, float scale)
        {
            Paint dark = Paint.Plain(Dark, 0.4f), ink = Paint.Light(0x2A2C33, 0), face = Paint.Light(0xF6E8C6, 0.55f), light = Paint.Light(colour, 1.1f), red = Paint.Light(0xE0321E, 1.1f);
            var m = new MeshBuilder();
            // Seen from -Z, tilted up to the eyes.
            m.Lathe(V(0, 0, 0.05f), new[] { P(0.03f, 0), P(0.052f, 0.006f), P(0.0615f, 0.03f), P(0.064f, 0.058f), P(0.0605f, 0.063f), P(0.056f, 0.058f), P(0.055f, 0.05f) }, Paint.Steel(0xB9A070), 32, Q(-90, 0, 0));
            m.Cylinder(V(0, 0, 0.005f), 0.0565f, 0.0565f, 0.004f, face, 32, Q(-90, 0, 0), 0.0005f);
            for (int i = 0; i <= 10; i++)
            {
                Quaternion q = Q(0, 0, 120 - i * 24);
                bool big = i % 5 == 0;
                m.Box(q * V(0, 0.0475f, 0) + V(0, 0, 0.0005f), V(big ? 0.0034f : 0.0019f, big ? 0.012f : 0.008f, 0.0016f), ink, 0, q);
            }
            // The coloured band: low stamina and an almost full ball are red.
            for (int i = 0; i < 20; i++)
            {
                float t = (i + 0.5f) / 20;
                bool warn = kind == 0 ? t < 0.25f : kind == 1 ? t > 0.85f : t > 0.9f;
                Quaternion q = Q(0, 0, 120 - t * 240);
                m.Box(q * V(0, 0.0375f, 0) + V(0, 0, 0.0007f), V(0.0086f, 0.0052f, 0.0014f), warn ? red : light, 0, q);
            }
            Vector3 icon = V(0, -0.026f, 0);
            if (kind == 0)
            {
                // A tiny cup of espresso.
                m.Slab(icon, new[] { P(-0.009f, 0.006f), P(0.009f, 0.006f), P(0.006f, -0.008f), P(-0.006f, -0.008f) }, 0.002f, ink);
                m.Tube(new[] { icon + V(0.008f, 0.004f, 0), icon + V(0.014f, 0.001f, 0), icon + V(0.007f, -0.004f, 0) }, 0.0013f, 0.0013f, ink, 5, 3);
            }
            else if (kind == 1) m.Ball(icon, V(0.0095f, 0.0095f, 0.002f), Paint.Light(0x6FA8CC, 0.8f), 2);
            else foreach (float x in new[] { -0.007f, 0.001f }) m.Slab(icon, new[] { P(x, 0.008f), P(x + 0.008f, 0), P(x, -0.008f), P(x + 0.003f, 0) }, 0.002f, ink);
            Transform root = Kit.Make("Dial", m.Build("Dial"), dash, at);
            root.localRotation = Q(24, at.x * 40, 0);
            root.localScale = Vector3.one * scale;
            m = new MeshBuilder();
            m.Slab(V(0, 0, -0.004f), new[] { P(-0.0032f, -0.012f), P(-0.0008f, 0.044f), P(0.0008f, 0.044f), P(0.0032f, -0.012f) }, 0.0022f, Paint.Light(0xC8281C, 0.7f));
            m.Cylinder(V(0, 0, -0.001f), 0.0075f, 0.0065f, 0.006f, dark, 16, Q(-90, 0, 0));
            return new Dial { Root = root, Needle = Kit.Make("Needle", m.Build("Needle"), root) };
        }

        void BuildArms()
        {
            Paint teal = Paint.Enamel(Teal), steel = Paint.Steel(), dark = Paint.Plain(0x3A3D46, 0.3f), orange = Paint.Enamel(Orange);
            // A metre long along Z and stretched to the length that is needed.
            var m = new MeshBuilder();
            m.Box(V(0, 0, 0.5f), V(0.09f, 0.12f, 1), teal, 0.02f);
            m.Cylinder(V(0, 0.1f, 0.08f), 0.03f, 0.03f, 0.5f, orange, 14, Q(90, 0, 0), 0.004f);
            m.Cylinder(V(0, 0.1f, 0.5f), 0.017f, 0.017f, 0.42f, steel, 12, Q(90, 0, 0), 0.002f);
            Mesh upper = m.Build("Roller arm");
            m = new MeshBuilder();
            m.Box(V(0, 0, 0.5f), V(0.075f, 0.09f, 1), orange, 0.02f);
            m.Cylinder(V(-0.075f, 0, 0), 0.075f, 0.075f, 0.15f, steel, 18, Q(0, 0, -90));
            Mesh lower = m.Build("Roller forearm");
            // A soft tyre of radius 1 and width 1.5.
            m = new MeshBuilder();
            m.Cylinder(V(-0.75f, 0, 0), 0.93f, 0.93f, 1.5f, dark, 32, Q(0, 0, -90), 0.25f);
            for (int i = 0; i < 14; i++) m.Box(Q(i * 360f / 14, 0, 0) * V(0, 0.93f, 0), V(1.15f, 0.14f, 0.2f), i % 7 == 0 ? Paint.Plain(Cream, 0.3f) : dark, 0.05f, Q(i * 360f / 14, 0, 0));
            foreach (int x in new[] { -1, 1 })
            {
                m.Cylinder(V(x * 0.74f, 0, 0), 0.5f, 0.42f, 0.09f, orange, 24, Q(0, 0, x * -90));
                for (int i = 0; i < 5; i++) m.Ball(Q(i * 72, 0, 0) * V(x * 0.83f, 0.27f, 0), 0.06f, Paint.Enamel(Gold), 1);
            }
            Mesh roller = m.Build("Roller");
            for (int i = 0; i < 2; i++)
            {
                arms[i] = Kit.Make("Roller arm", upper, transform);
                forearms[i] = Kit.Make("Roller forearm", lower, transform);
                rollers[i] = Kit.Make("Roller", roller, transform);
            }
        }

        /// <summary>A light beam a metre long with half that width; the shader fades it along V.</summary>
        static Mesh Beam()
        {
            const int n = 24;
            var vertices = new Vector3[(n + 1) * 2];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var colours = new Color[vertices.Length];
            var triangles = new int[n * 6];
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / n;
                Vector3 way = V(Mathf.Cos(a), Mathf.Sin(a), 0);
                for (int k = 0; k < 2; k++)
                {
                    int at = i * 2 + k;
                    vertices[at] = way * (k == 0 ? 0.01f : 0.22f) + V(0, 0, k);
                    normals[at] = (way + V(0, 0, -0.2f)).normalized;
                    uv[at] = P(0.5f, 1 - k);
                    colours[at] = new Color(1, 0.86f, 0.62f, 0.3f);
                }
                if (i == n) break;
                int v = i * 2, t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 3;
                triangles[t + 3] = v; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
            }
            var mesh = new Mesh { name = "Headlight beam", vertices = vertices, normals = normals, uv = uv, colors = colours, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- Motion ----

        public void Bind(Game g)
        {
            game = g;
            size = g.S.BallDiameter;
            lastBall = new Vector2(g.S.BallX, g.S.BallZ);
            Fold();
            smoke.Clear();
            g.Deposited += _ => Sigh();
        }

        /// <summary>Gone at once, without any show.</summary>
        void Fold()
        {
            open = false;
            progress = lift = rolled = wiped = heat = 0;
            velocity = push = Tilt = Vector3.zero;
            sigh = 0;
            clear = steer = throttle = bounce = jolt = sag = limp = new Spring();
            nod = swing = lag = whip = sway = new Spring3();
            press[0] = press[1] = new Spring();
            foreach (Dial d in dials) d.Turn = new Spring { Value = 120 };
            for (int i = 0; i < MostFlakes; i++) flakes[i].Size = 0;
            Hide();
        }

        void Hide()
        {
            cab.gameObject.SetActive(false);
            foreach (Transform t in new[] { chassis, boom, pusher }) t.gameObject.SetActive(false);
            for (int i = 0; i < MostStages; i++) { stagesA[i].gameObject.SetActive(false); stagesB[i].gameObject.SetActive(false); }
            for (int i = 0; i < 2; i++) { arms[i].gameObject.SetActive(false); forearms[i].gameObject.SetActive(false); rollers[i].gameObject.SetActive(false); }
        }

        /// <summary>The ball has hit something; strength 0 to 1.</summary>
        public void Hit(float strength)
        {
            jolt.Velocity += strength * 0.5f;
            nod.Velocity += Random.insideUnitSphere * strength * 0.5f;
            swing.Velocity += Random.insideUnitSphere * strength * 200;
        }

        /// <summary>Stand is where the player's feet are and footEye how high their eyes would be there.</summary>
        public void Tick(Frame f, Vector2 stand, float footEye, bool motion)
        {
            float dt = f.Dt;
            // Without a ball it stays where the last one was.
            bool away = !f.HasBall && (stand - lastBall).magnitude > size + 20;
            if (!f.HasBall) f.Ball = lastBall;
            if (away || (f.Ball - lastBall).magnitude > 4 + size) Fold();
            Vector2 moved = f.Ball - lastBall;
            lastBall = f.Ball;
            if (f.HasBall) size = Mathf.Lerp(size, ball.Diameter, Kit.Damp(ball.Diameter < size ? 3 : 14, dt));

            bool before = open;
            open = game.Pushing && f.Diameter > (open ? FoldBelow : UnfoldAt);
            if (open) yaw = f.Heading;
            float full = size * 1.15f + 1.2f, old = progress;
            // Slower while the case is in the hands, or nobody would see it.
            float pace = progress < 0.09f ? 0.38f : 1;
            sigh -= dt;
            // The next ball does not wait for old sorrows.
            if (game.Making > 0) { sigh = 0; pace = 2.5f; }
            if (sigh <= 0) progress = Mathf.MoveTowards(progress, open ? 1 : 0, pace * dt / (open ? 1.2f + full * 0.012f : 0.85f + full * 0.01f));
            if (progress <= 0)
            {
                if (old > 0) { Hide(); Tilt = Vector3.zero; }
                lastYaw = f.Heading;
                velocity = push = Vector3.zero;
                Eyes = new Vector3(stand.x, footEye, stand.y);
                return;
            }
            if (old <= 0) Unpack(f.Heading);
            if (open && !before && old > 0) lastYaw = yaw;

            sag.To(sigh > 0 ? 1 : 0, 1.5f, 0.3f, dt);
            limp.To(f.HasBall ? 0 : 1, 1.7f, 0.22f, dt);
            Drive(dt, moved);
            Place(f, stand, footEye, full, motion);
            Listen(old);
        }

        /// <summary>The ball is sold: everything that pushed against it goes slack, and the pressure leaves the lift.</summary>
        void Sigh()
        {
            if (progress < 0.6f) return;
            sigh = 1.05f;
            push = Vector3.forward * 25;
            jolt.Velocity -= 0.6f;
            Sound.Play("Servo", 0.8f, 0.45f);
            Sound.Play("Spring", 0.4f, 0.5f);
            for (int i = 0; i < 2; i++) smoke.Burst(9, cab.TransformPoint(V(i == 0 ? -0.85f : 0.85f, -0.75f, 0.7f)), 0.08f, Vector3.up * 0.7f, 0.5f, 0.32f, 1.5f, new Color(0.85f, 0.88f, 0.95f, 0.35f));
        }

        void Unpack(float at)
        {
            lastYaw = at;
            clear = new Spring();
            cab.gameObject.SetActive(true);
            foreach (Transform t in new[] { chassis, boom, pusher }) t.gameObject.SetActive(true);
            for (int i = 0; i < 2; i++) { arms[i].gameObject.SetActive(true); forearms[i].gameObject.SetActive(true); rollers[i].gameObject.SetActive(true); }
        }

        /// <summary>What the cab feels: speed, acceleration and turning, in its own directions.</summary>
        void Drive(float dt, Vector2 moved)
        {
            if (dt <= 0) return;
            clock += dt;
            Quaternion inside = Quaternion.Euler(0, -yaw, 0);
            Vector3 now = inside * new Vector3(moved.x, 0, moved.y) / dt, last = velocity;
            velocity = Vector3.Lerp(velocity, now, Kit.Damp(14, dt));
            push = Vector3.Lerp(push, Vector3.ClampMagnitude((velocity - last) / dt, 40), Kit.Damp(12, dt));
            yawRate = Mathf.Lerp(yawRate, Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yaw) / dt, -400, 400), Kit.Damp(16, dt));
            lastYaw = yaw;
            rolled += velocity.z * dt;

            Vector3 felt = push + new Vector3(yawRate * 0.05f, 0, 0);
            nod.To(new Vector3(-felt.x, 0, -felt.z) * 0.0011f, 2.7f, 0.1f, dt);
            nod.Value = Vector3.ClampMagnitude(nod.Value, 0.03f);
            swing.To(new Vector3(-felt.z, yawRate * 0.12f, felt.x) * 1.1f, 1.15f, 0.1f, dt);
            swing.Value = Vector3.ClampMagnitude(swing.Value, 48);
            whip.To(new Vector3(-felt.z - velocity.z * 0.35f, 0, felt.x) * 0.9f, 2.1f, 0.12f, dt);
            whip.Value = Vector3.ClampMagnitude(whip.Value, 35);
            lag.To(new Vector3(Mathf.Clamp(-push.z * 0.07f, -2, 2), Mathf.Clamp(-yawRate * 0.022f, -4, 4), Mathf.Clamp(push.x * 0.07f + yawRate * 0.022f, -2.5f, 2.5f)) + Uneven() * 1.1f, 2.2f, 0.4f, dt);
            jolt.To(0, 3.2f, 0.3f, dt);
            bounce.To(0, 2.4f, 0.35f, dt);
            float side = velocity.magnitude > 0.3f ? Mathf.Clamp(velocity.x / game.Speed, -1, 1) : 0;
            steer.To(Mathf.Clamp(-yawRate * 0.75f - side * 34, -58, 58), 2.6f, 0.7f, dt);
            throttle.To(game.Charging ? 1 : game.Pushing && velocity.magnitude > 0.5f ? 0.35f : 0, 3.5f, 0.45f, dt);
        }

        /// <summary>The ground under the wheels, by distance rolled: pitch and roll, about -1 to 1.</summary>
        Vector3 Uneven() { return new Vector3(Mathf.PerlinNoise(rolled * 0.45f, 2) - 0.5f, 0, Mathf.PerlinNoise(rolled * 0.38f, 9) - 0.5f) * 2 * Mathf.Clamp01(velocity.magnitude * 0.4f); }

        /// <summary>Overshooting share of the way for a part that unfolds between two moments.</summary>
        float Part(float from, float to, float over = 1.7f) { return Kit.OutBack(Kit.Part(progress, from, to), over); }

        void Place(Frame f, Vector2 stand, float footEye, float full, bool motion)
        {
            float dt = f.Dt, r = size * 0.5f;
            lift = Kit.Smooth(Kit.Part(progress, 0.24f, 0.93f));

            // The way up follows the outline of the ball with room for the cab, then moves over its top.
            float y = Mathf.Lerp(footEye, full, lift), low = y - 1.25f;
            float outline = low <= r ? r : low < size ? Mathf.Sqrt(r * r - (low - r) * (low - r)) : 0;
            float distance = Mathf.Max(r * 0.9f, outline + 0.45f + 0.4f * Kit.Smooth(Kit.Part(progress, 0.08f, 0.26f)));
            Vector2 offset = stand - f.Ball;
            float start = Mathf.Atan2(offset.x, offset.y) * Mathf.Rad2Deg;
            float angle = Mathf.LerpAngle(start, yaw + 180, Kit.Smooth(Kit.Part(progress, 0, 0.3f)));
            distance = Mathf.Lerp(offset.magnitude, distance, Kit.Smooth(Kit.Part(progress, 0, 0.24f)));
            Vector3 ground = new Vector3(f.Ball.x, 0, f.Ball.y), way = Quaternion.Euler(0, angle, 0) * Vector3.forward;
            Quaternion turn = Quaternion.Euler(0, yaw, 0);

            // Tall lifts sway more and slower.
            float reach = 0.012f * full;
            sway.To(Vector3.ClampMagnitude(push * -0.0011f * full, reach), 1.3f / (1 + full * 0.05f), 0.22f, dt);
            Vector3 swayed = turn * Vector3.ClampMagnitude(sway.Value, reach * 1.5f) * lift;
            Vector3 heave = Vector3.up * (jolt.Value * 0.35f + bounce.Value + Uneven().x * 0.02f - 0.2f * sag.Value) * lift;
            Eyes = ground + way * distance + Vector3.up * y + (motion ? swayed + heave : Vector3.zero);
            Tilt = (lag.Value + new Vector3(7, 0, 2.5f) * sag.Value) * lift;

            float floorUnder = Mathf.Lerp(1.68f, EyeOverFloor, Kit.Smooth(Kit.Part(progress, 0.27f, 0.45f)));
            PlaceCab(turn, floorUnder, low < size ? Mathf.Clamp01((distance - outline) / 0.95f) : 1, dt);
            PlaceLift(ground, turn, way, r, y - floorUnder, full - EyeOverFloor, swayed, footEye);
            PlaceArms(ground, turn, r, dt);
            Shine(ground, turn, r);
            Smoke(dt);
        }

        void PlaceCab(Quaternion turn, float floorUnder, float room, float dt)
        {
            // Engine shake: felt in the cab, not in the eyes.
            float work = progress < 1 ? 0.4f : 0.35f + 0.65f * Mathf.Clamp01(velocity.magnitude / game.Speed) + (game.Charging ? 0.7f : 0), beat = clock * 13;
            Vector3 shake = new Vector3(Mathf.PerlinNoise(beat, 1) - 0.5f, Mathf.PerlinNoise(beat, 7) - 0.5f, Mathf.PerlinNoise(beat, 13) - 0.5f) * 0.0055f * work;
            cab.SetPositionAndRotation(Eyes + turn * shake - Vector3.up * (jolt.Value * 0.25f), turn * Quaternion.Euler(Tilt) * Quaternion.Euler(shake * 60));

            clear.To(room, 3.6f, 0.75f, dt);
            front.localPosition = new Vector3(0, EyeOverFloor - floorUnder, (Mathf.Min(1.02f, clear.Value) - 1) * 0.55f);
            seat.localPosition = V(0, -0.83f - 0.5f * (1 - Part(0.26f, 0.38f)), -0.14f - 0.5f * (1 - Part(0.26f, 0.38f, 1)));
            // The floor slides out sideways from the case.
            platform.localScale = new Vector3(Mathf.Max(0.001f, Part(0.2f, 0.31f)), 1, Mathf.Max(0.001f, Part(0.18f, 0.27f)));
            seat.localScale = Vector3.one * Mathf.Max(0.001f, Part(0.26f, 0.36f));
            stack.localScale = new Vector3(1, Mathf.Max(0.001f, Part(0.5f, 0.6f, 2.5f)), 1);
            pedals.localScale = Vector3.one * Mathf.Max(0.01f, Part(0.4f, 0.5f));

            for (int i = 0; i < 2; i++)
            {
                int x = i == 0 ? -1 : 1;
                float up = Part(0.34f + i * 0.05f, 0.45f + i * 0.05f, 2.2f), over = Part(0.47f + i * 0.05f, 0.58f + i * 0.05f, 1.4f);
                pillars[i].localRotation = Q(-18 * (1 - up), 0, x * (-1.5f - 112 * (1 - up)));
                pillars[i].localScale = new Vector3(1, Mathf.Lerp(0.35f, 1, up), 1);
                beams[i].localScale = Vector3.one * Mathf.Max(0.001f, Part(0.56f + i * 0.03f, 0.65f + i * 0.03f, 2.5f));
                roofs[i].localPosition = pillars[i].localPosition + pillars[i].localRotation * V(0, 1.72f * pillars[i].localScale.y, -0.02f);
                roofs[i].localRotation = Q(0, 0, x * 96 * (1 - over)) * Quaternion.Slerp(Quaternion.identity, pillars[i].localRotation, 1 - up);
                roofs[i].localScale = Vector3.one * Mathf.Clamp01(Kit.Part(progress, 0.4f, 0.46f) + 0.001f);
            }
            float flip = Part(0.5f, 0.63f, 1.2f);
            dash.localRotation = Q(-105 * (1 - flip), 0, 0);
            dash.localPosition = V(0, -0.75f - 0.35f * (1 - flip), 0.68f - 0.25f * (1 - flip));

            float column = Part(0.62f, 0.72f, 2.4f);
            wheel.localPosition = V(0, -0.555f, 0.5f) + V(0, -0.09f, 0.16f) * (1 - column);
            wheel.localRotation = Q(36, 0, 0) * Q(0, 0, steer.Value + 300 * (1 - Kit.Smooth(Kit.Part(progress, 0.62f, 0.76f))));
            wheel.localScale = Vector3.one * Mathf.Clamp01(column * 1.4f + 0.001f);
            // The harder it steers, the livelier the debate.
            if (wheelTier > 0) { committee.Work = Mathf.Clamp01(Mathf.Abs(steer.Velocity) * 0.01f + (game.Charging ? 0.4f : 0)); committee.Tick(dt); }
            float sticks = Mathf.Max(0.001f, Part(0.7f, 0.79f, 2.4f));
            lever.localScale = Vector3.one * sticks;
            brake.localScale = Vector3.one * sticks * 0.85f;
            posts[0].localScale = posts[1].localScale = Vector3.one * sticks;
            lever.localRotation = Q(-24 + 46 * throttle.Value, 0, -6);
            brake.localRotation = Q(26 - 40 * Kit.Smooth(Kit.Part(progress, 0.75f, 0.98f)) + 5 * throttle.Value, 0, 5);

            Dials(dt);

            float head = Part(0.74f, 0.82f, 2.5f);
            bobble.localScale = Vector3.one * 1.15f * Mathf.Max(0.001f, head);
            bobbleHead.localPosition = V(nod.Value.x * 0.6f, 0.062f - nod.Value.sqrMagnitude * 6, nod.Value.z * 0.6f);
            // It shakes its head about the loss.
            bobbleHead.localRotation = Q(nod.Value.z * 1100 + 16 * sag.Value, nod.Value.x * 500 + Mathf.Sin(clock * 9) * 32 * sag.Value, -nod.Value.x * 1100);
            freshener.localScale = Vector3.one * Mathf.Max(0.001f, Part(0.6f, 0.74f, 1.5f));
            freshener.localRotation = Q(swing.Value.x, swing.Value.y * 3 + Mathf.Sin(clock * 0.7f) * 25, swing.Value.z);
            antenna.localScale = V(1, Mathf.Max(0.001f, Part(0.76f, 0.9f, 1.2f)), 1);
            antenna.localRotation = Q(whip.Value.x + 38 * sag.Value, 0, whip.Value.z);
            Wipe(dt);
        }

        void Dials(float dt)
        {
            float cap = game.Cap;
            for (int i = 0; i < 3; i++)
            {
                Dial d = dials[i];
                float up = Kit.Part(progress, 0.65f + i * 0.04f, 0.72f + i * 0.04f);
                d.Root.localScale = Vector3.one * (i == 1 ? 1.15f : 1) * Mathf.Max(0.001f, Kit.OutBack(up, 3));
                float share = i == 0 ? game.Stamina / game.MaxStamina : i == 1 ? (game.S.HasBall ? game.S.BallDiameter / cap : 0) : velocity.magnitude / (game.Speed * Tuning.ChargeSpeed);
                // The needles sweep to the end and back once when they get power.
                share = up < 1 ? 0 : progress < 0.95f ? Mathf.Sin(Mathf.PI * Kit.Part(progress, 0.74f, 0.95f)) : share;
                float tremble = (Mathf.PerlinNoise(clock * 9, i * 5) - 0.5f) * (i == 2 ? 7 : 2.5f) * Mathf.Clamp01(velocity.magnitude * 0.3f);
                d.Turn.To(120 - 240 * Mathf.Clamp01(share) + tremble, i == 2 ? 2 : 3, 0.45f, dt);
                d.Needle.localRotation = Q(0, 0, Mathf.Clamp(d.Turn.Value, -128, 126));
            }
            bool low = game.Charging && game.Stamina < game.MaxStamina * 0.25f;
            bool was = heat > 0;
            heat = game.InHeat || low ? heat + dt : 0;
            if (heat > 0 && !was && Driving) Sound.Play("Bell", 0.25f, 1.7f, 2);
            // A slow swell, not a flicker.
            warning.SetFloat("_GlowScale", heat > 0 ? 2.6f - 2.2f * Mathf.Cos(heat * Mathf.PI * 2 * 1.1f) : 0.12f);
        }

        /// <summary>Snow settles on the windscreen; the wipers push it off now and then.</summary>
        void Wipe(float dt)
        {
            float ready = Kit.Part(progress, 0.8f, 0.86f), last = Angle(wiped);
            if (progress >= 1) wiped = Mathf.Repeat(wiped + dt, 6.5f);
            else wiped = 0;
            if (progress >= 1 && wiped < dt * 1.5f) Sound.Play("Servo", 0.12f, 1.8f);
            float now = Angle(wiped);
            for (int i = 0; i < 2; i++)
            {
                wipers[i].localScale = Vector3.one * Mathf.Max(0.001f, ready);
                wipers[i].localRotation = Q(0, 0, now);
            }
            flakeIn -= dt;
            for (int i = 0; i < MostFlakes; i++)
            {
                Flake k = flakes[i];
                if (k.Size <= 0)
                {
                    if (flakeIn <= 0 && progress >= 1)
                    {
                        flakeIn = 0.16f;
                        k = new Flake { At = P(Random.Range(-0.76f, 0.76f), Random.Range(-0.34f, 0.52f)), Size = Random.Range(0.012f, 0.03f) };
                    }
                }
                else if (k.Way != Vector2.zero || progress < 1)
                {
                    k.At += k.Way * dt;
                    k.Way *= Mathf.Exp(-4 * dt);
                    k.Fade += dt * 2.6f;
                    if (k.Fade >= 1) k = new Flake();
                }
                else
                {
                    k.At.y -= dt * 0.006f;
                    for (int w = 0; w < 2 && now != last; w++)
                    {
                        Vector2 from = k.At - (Vector2)wipers[w].localPosition;
                        float a = Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg;
                        if (from.magnitude < 0.37f && a > Mathf.Min(now, last) - 1 && a < Mathf.Max(now, last) + 1)
                            k.Way = P(-from.y, from.x) * Mathf.Sign(now - last) * 3.2f + P(0, Random.Range(-0.15f, 0.1f));
                    }
                }
                flakes[i] = k;
                shown[i].position = V(k.At.x, k.At.y, 0.795f);
                shown[i].startSize = Mathf.Max(0.0001f, k.Size * (1 + k.Fade * 0.6f));
                shown[i].startColor = new Color(0.88f, 0.94f, 1, 0.75f * (1 - k.Fade));
                shown[i].startLifetime = shown[i].remainingLifetime = 100;
            }
            glass.SetParticles(shown, MostFlakes);

            // Two sweeps, then a rest.
            float Angle(float t) { return t < 2.2f ? 3 + 99 * (0.5f - 0.5f * Mathf.Cos(t / 1.1f * Mathf.PI * 2)) : 3; }
        }

        static void Stretch(Transform t, Vector3 from, Vector3 to, float thick)
        {
            Vector3 way = to - from;
            // Still folded into its own hinge.
            if (way.sqrMagnitude < 1e-6f) way = Vector3.forward * 0.01f;
            float length = Mathf.Max(0.01f, way.magnitude);
            t.SetPositionAndRotation(from, Quaternion.LookRotation(way / length));
            t.localScale = new Vector3(thick, thick, length);
        }

        void PlaceLift(Vector3 ground, Quaternion turn, Vector3 way, float r, float floor, float fullFloor, Vector3 swayed, float footEye)
        {
            float thick = 1 + size * 0.045f, opened = Part(0.18f, 0.3f, 2);
            // Far enough behind the cab to be seen over the rail when the driver looks back.
            Vector3 foot = ground + way * (r + Mathf.Lerp(0.5f, 1, lift) + (thick - 1) * 0.12f);

            // Out of the hands and down onto the snow, then it hops open.
            float fall = Kit.In(Kit.Part(progress, 0.075f, 0.165f)), hop = Mathf.Sin(Mathf.PI * Kit.Part(progress, 0.175f, 0.26f)) * 0.12f;
            Vector3 carried = new Vector3(Eyes.x, footEye, Eyes.z) + turn * V(0, -0.45f - 0.3f * (1 - Kit.Smooth(Kit.Part(progress, 0, 0.035f))), 0.56f);
            float wide = Mathf.Lerp(1, thick * 1.35f, opened);
            chassis.SetPositionAndRotation(Vector3.Lerp(carried, foot + Vector3.up * (0.02f + hop + 0.13f * wide * opened), fall), turn * Q(-78 * (1 - fall), 0, 8 * (1 - fall)));
            float flat = Kit.Part(progress, 0.165f, 0.18f) * Kit.Part(progress, 0.23f, 0.2f);
            chassis.localScale = new Vector3(wide * (1 + flat * 0.12f), wide * (1 - flat * 0.3f), wide);
            lid.localRotation = Q(-190 * Part(0.185f, 0.25f, 1.2f), 0, 0);
            for (int i = 0; i < 4; i++)
            {
                int x = i % 2 == 0 ? -1 : 1, z = i < 2 ? -1 : 1;
                float on = Part(0.2f + i * 0.015f, 0.28f + i * 0.015f, 2.5f);
                wheels[i].localPosition = V(x * Mathf.Lerp(0.15f, 0.62f, on), 0.055f, z * Mathf.Lerp(0.08f, 0.24f, on));
                wheels[i].localScale = Vector3.one * Mathf.Max(0.001f, on * 1.45f);
                wheels[i].localRotation = Q(rolled / (0.19f * wide) * Mathf.Rad2Deg, 0, 0);
            }

            float spread = Part(0.2f, 0.3f, 2);
            axles.localScale = V(Mathf.Max(0.1f, spread), 1, Mathf.Lerp(0.4f, 1, spread));

            // Scissor stages from the case to the cab floor, bent by the sway.
            float bottom = 0.3f * wide, top = floor - 0.12f, height = Mathf.Max(0.02f, top - bottom);
            int stages = Mathf.Clamp(Mathf.RoundToInt(fullFloor / 0.6f), 3, MostStages);
            float each = height / stages, bar = Mathf.Max(0.55f, fullFloor / stages * 1.14f);
            bar = Mathf.Max(each * 1.02f, Mathf.Lerp(0.5f, bar, lift));
            float cross = Mathf.Asin(Mathf.Clamp(each / bar, 0, 1)) * Mathf.Rad2Deg;
            bool up = progress > 0.22f;
            for (int i = 0; i < MostStages; i++)
            {
                bool on = up && i < stages;
                stagesA[i].gameObject.SetActive(on);
                stagesB[i].gameObject.SetActive(on);
                if (!on) continue;
                float share = (i + 0.5f) / stages;
                Vector3 at = new Vector3(foot.x, bottom + (i + 0.5f) * each, foot.z) + swayed * share * share;
                Quaternion lean = Quaternion.FromToRotation(Vector3.up, Vector3.up * height + swayed * 2 * share) * turn;
                stagesA[i].SetPositionAndRotation(at, lean * Q(cross, 0, 0));
                stagesB[i].SetPositionAndRotation(at, lean * Q(-cross, 0, 0));
                stagesA[i].localScale = stagesB[i].localScale = new Vector3(thick * Mathf.Lerp(0.25f, 1, opened), thick, bar);
            }
            Vector3 mast = new Vector3(foot.x, top, foot.z) + swayed;
            Stretch(boom, mast - turn * Vector3.forward * 0.3f * thick, new Vector3(Eyes.x, top, Eyes.z) + turn * Vector3.forward * 0.72f, Mathf.Lerp(1, 1.6f, size / 40));
            boom.gameObject.SetActive(up);

            // Pushes at the height of the ball's middle, where the mast is closest to the snow.
            float at0 = Mathf.Min(r, floor - 0.4f);
            float lean0 = Mathf.Sqrt(Mathf.Max(0, r * r - (at0 - r) * (at0 - r)));
            pusher.gameObject.SetActive(progress > 0.42f);
            pusher.SetPositionAndRotation(ground + way * (Mathf.Lerp(r + 0.5f, lean0 + 0.2f, Part(0.45f, 0.6f)) + 0.02f) + Vector3.up * at0, turn * Q(-rolled / 0.2f * Mathf.Rad2Deg, 0, 0));
        }

        void PlaceArms(Vector3 ground, Quaternion turn, float r, float dt)
        {
            Vector3 centre = ground + Vector3.up * r;
            float radius = 0.1f + size * 0.03f, thick = 0.75f + size * 0.022f;
            for (int i = 0; i < 2; i++)
            {
                int x = i == 0 ? -1 : 1;
                float down = Kit.Part(progress, 0.7f + i * 0.025f, 0.84f + i * 0.025f);
                bool on = progress > 0.55f;
                arms[i].gameObject.SetActive(on);
                forearms[i].gameObject.SetActive(on);
                rollers[i].gameObject.SetActive(on);
                if (!on) continue;
                // The rollers ride over the uneven snow.
                float bump = down >= 1 ? (Mathf.PerlinNoise(rolled / size * 5 + i * 7, 3) - 0.5f) * size * 0.022f : 0;
                press[i].To(bump, 5, 0.35f, dt);
                Vector3 way = turn * V(x * 0.75f, 0.62f, 0.28f).normalized;
                Vector3 shoulder = cab.TransformPoint(V(x * 0.62f, -1.22f, 0.6f));
                Vector3 touch = centre + way * (r + radius * 0.93f + press[i].Value);
                Vector3 folded = shoulder + turn * V(x * 0.1f, 0.35f + size * 0.12f, 0.5f + size * 0.1f);
                float swingIn = down < 1 ? Kit.In(down) : 1;
                Vector3 axle = Vector3.Lerp(folded, touch, swingIn) + Vector3.up * Mathf.Sin(Mathf.PI * swingIn) * size * 0.12f;
                axle = Vector3.Lerp(shoulder, axle, Kit.Smooth(Kit.Part(progress, 0.56f, 0.7f)));
                // Without a ball they hang down and dangle.
                axle = Vector3.LerpUnclamped(axle, shoulder + turn * V(x * 0.3f, -0.6f - size * 0.22f, 0.5f + size * 0.2f), limp.Value * swingIn);
                Vector3 elbow = Vector3.Lerp(shoulder, axle, 0.5f) + (Vector3.up * Mathf.Lerp(0.1f, 0.02f, size / 30) + turn * Vector3.right * x * 0.2f) * (axle - shoulder).magnitude;
                Stretch(arms[i], shoulder, elbow, thick);
                Stretch(forearms[i], elbow, axle, thick);
                rollers[i].SetPositionAndRotation(axle, turn * Q(0, 0, -x * 38) * Q(-rolled / radius * Mathf.Rad2Deg, 0, 0));
                rollers[i].localScale = Vector3.one * radius * Kit.Part(progress, 0.55f, 0.6f);
            }
        }

        /// <summary>The headlights aim at the ground in front of the ball.</summary>
        void Shine(Vector3 ground, Quaternion turn, float r)
        {
            float on = Kit.Part(progress, 0.88f, 0.94f);
            // A cold lamp stutters once before it burns.
            on *= 1 - 0.75f * Mathf.Clamp01(sag.Value);
            on *= progress < 1 && progress > 0.91f && progress < 0.925f ? 0.3f : 1;
            Vector3 aim = ground + turn * Vector3.forward * (r * 1.6f + 5);
            for (int i = 0; i < 2; i++)
            {
                Vector3 from = beams[i].position, to = aim + turn * Vector3.right * (i == 0 ? -1 : 1) * (1.2f + r * 0.5f) - from;
                beams[i].rotation = Quaternion.LookRotation(to);
                Transform beam = beams[i].GetChild(0);
                // Beside a giant ball the driver looks along the beams and would see their outlines as circles.
                beam.gameObject.SetActive(on > 0.5f && r < 10);
                beam.localScale = V(0.8f, 0.8f, 1) * to.magnitude * 0.9f;
            }
            // The light itself starts beyond the ball, which would otherwise catch all of it.
            Vector3 source = ground + turn * Vector3.forward * (r + 0.5f) + Vector3.up * (r * 1.3f + 0.9f), middle = aim + turn * Vector3.forward * r - source;
            headlight.transform.SetPositionAndRotation(source, Quaternion.LookRotation(middle));
            headlight.range = middle.magnitude * 2.2f;
            headlight.intensity = on * 0.8f * middle.sqrMagnitude;
            cabLight.intensity = 0.55f * Kit.Part(progress, 0.55f, 0.65f);
        }

        void Smoke(float dt)
        {
            puffIn -= dt;
            float lifted = 0;
            if (progress >= 1)
            {
                float work = Mathf.Clamp01(velocity.magnitude / game.Speed) + (game.Charging ? 0.8f : 0), pause = 0.55f - 0.22f * work;
                if (puffIn <= 0)
                {
                    puffIn = pause;
                    Vector3 drift = Quaternion.Euler(0, yaw, 0) * velocity * 0.55f;
                    smoke.Burst(2, cap.position, 0.02f, Vector3.up * (1.2f + work) + drift, 0.25f, 0.2f + 0.1f * work, 0.8f, new Color(0.62f, 0.66f, 0.76f, 0.3f));
                }
                lifted = Mathf.Clamp01(1 - (pause - puffIn) * 5);
            }
            cap.localRotation = Q(-55 * lifted, 0, 0);
        }

        /// <summary>Clanks, steam and bumps as the parts lock in, in both directions.</summary>
        void Listen(float old)
        {
            foreach (Beat b in Beats)
            {
                bool up = old < b.At && progress >= b.At, down = old >= b.At && progress < b.At;
                if (!up && !down) continue;
                Sound.Play(b.Name, b.Loudness * (up ? 1 : 0.6f), b.Pitch * (up ? 1 : 0.85f), 0.02f);
                if (up) { bounce.Velocity += 0.12f; nod.Velocity += Random.insideUnitSphere * 0.12f; swing.Velocity += Random.insideUnitSphere * 40; }
                Quaternion turn = Quaternion.Euler(0, yaw, 0);
                if (b.Steam < 0) smoke.Burst(14, chassis.position, 0.25f, Vector3.up * 0.8f, 1.6f, 0.22f, 0.7f, new Color(0.86f, 0.92f, 1, 0.55f));
                for (int k = 0; k < b.Steam; k++)
                {
                    int x = k % 2 == 0 ? -1 : 1;
                    Vector3 from = b.At < 0.3f ? chassis.position : cab.TransformPoint(V(x * 0.75f, -0.55f, 0.75f));
                    smoke.Burst(2, from, 0.05f, turn * V(x * 1.6f, 0.9f, 0.2f), 0.4f, 0.28f, 0.6f, new Color(0.85f, 0.88f, 0.95f, 0.32f));
                }
                if (b.At > 0.95f && up) bounce.Velocity -= 0.5f;
            }
        }
    }
}
