using System;
using System.Collections.Generic;
using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>
    /// The arrival of a new look, in front of the player's own eyes: the old thing goes, something delivers the new one with a bang, it is held
    /// up and turned in good light, tried out, and celebrated. The try-out is the performance from HandProps, with the new model.
    /// Everything is placed relative to the eyes, so it works wherever the player stands. Boots are different: they arrive on the feet, and fly.
    /// </summary>
    public class Showcase
    {
        /// <summary>For each upgrade and tier what is new, for the headline, and one dry line. Same order as the Upgrade enum.</summary>
        static readonly string[][] News =
        {
            new[] { "now with springs", "Every step forward includes a step up. And down.", "now with rockets", "The launch is approved. The landing is a separate project.", "now with a flight plan", "Cabin crew not included. There is no cabin." },
            new[] { "now with straps", "Tightness is a mindset. So is circulation.", "now with pistons", "Handshakes must be announced in writing.", "now under pressure", "The needle is in the red. Red is our brand colour.", "now load-bearing", "Rated for four tonnes. The rating was done by the gloves." },
            new[] { "now with a gauge", "It measures how cold the coffee is. It is not proud of it.", "now cryogenic", "Your coffee is preserved for future generations.", "now with a reactor", "The meltdown is scheduled for spring." },
            new[]
            {
                "now with receipts", "Proof that something happened.", "now with gears", "The numbers go round until they look right.", "now steam-powered", "Cooking the books requires a boiler.", "now with a second opinion", "Two sets of books. One of them is for reading.",
                "now with tubes", "Runs warm. So does the audit.", "now with a lever", "Pull until the quarter is good.", "now offshore", "The profits are on holiday. They did not say where.", "now with a department", "One desk, one lamp, no questions."
            },
            new[] { "now motorised", "Talent used to walk in. Now it is collected.", "now with magnetism", "Attracts people. Also spoons." },
            new[] { "now inflated", "The second round closed at twice the snow.", "now a unicorn", "Valued at a billion. Weighs two kilos." },
            new string[0],
            new[] { "now a double", "Two storeys. The lift is out of order.", "now with a boiler", "Sleep has been moved to the backlog." },
            new[] { "now with duct tape", "Leaving is still possible. It just makes a noise.", "now with glue", "The snow may resign at any time, with a solvent.", "now under contract", "The snow has signed. We held its hand." },
            new[] { "now with a spare", "The first one is on fire.", "now with a siren", "The drill was a success. The building was not." },
            new[] { "now in session", "The motion to turn left was carried, five to four." },
            new[] { "now in gold", "Includes access to the lounge. The lounge is a bench." },
            new[] { "now with a drawer", "It opens by itself when nobody is looking.", "now with a combination", "Please do not tell anybody the code. It is on the note.", "now a bank", "Too small to fail." },
            new[] { "now ahead of time", "It rang yesterday." },
            new[] { "now automatic", "Approves first. Reads never." },
            new[] { "now with a supervisor", "The clipboard is watched by a clipboard.", "now a dashboard", "Morale is shown in green. There is no other colour.", "now an organisation", "Everybody reports to the clipboard." },
        };

        static readonly string[] Numerals = { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX" };

        // When things happen, in seconds.
        const float Toss = 0.34f, Arrive = 0.5f, Land = 1.12f, Flip = 1.68f, Take = 1.95f, TryFor = 1.72f, Cheer = 0.78f;

        /// <summary>From where in each performance the thing is already in the hands. Same order as the Upgrade enum.</summary>
        static readonly float[] Skip = { 0.72f, 0, 0.42f, 0.4f, 0.24f, 0.3f, 0, 0.38f, 0.36f, 0.4f, 0.3f, 0.34f, 0.32f, 0.38f, 0.36f, 0.42f };
        static readonly Act[] Finishes = { Act.ThumbsUp, Act.Guns, Act.FistPump, Act.Kiss };
        static readonly int[] Sides = { -1, 1 };

        /// <summary>Something that brings the goods: its parts are moved by the clock of the scene.</summary>
        class Carrier { public Transform Root; public Transform[] Parts; }

        /// <summary>A piece on show: its middle and how much it has to shrink to fit the picture.</summary>
        struct Piece { public Gadget Gadget; public Vector3 Middle; public float Scale, Half; }

        readonly Transform view;
        readonly HandProps props;
        readonly Glove left, right;
        readonly Light key, fill;
        readonly Carrier[] carriers = new Carrier[5];
        readonly ParticleSystem confetti;

        Piece old, fresh;
        Vector3 fly, spin, stood;
        Quaternion turned;
        float time, before, bright, returned;
        Spring sink, pop;
        bool returning;

        public bool Showing { get; private set; }
        public Upgrade Gear { get; private set; }
        public int Tier { get; private set; }
        public string Title { get; private set; }
        public string Line { get; private set; }
        /// <summary>What the player wears of this upgrade right now: the old look, then nothing, then the new one.</summary>
        public int Worn { get { return OnFeet ? time < Swap ? Tier - 1 : Tier : time < Toss ? Tier - 1 : time < Take + 0.1f ? 0 : Tier; } }

        // ---- Boots: the player looks down at them. ----

        const float Swap = 0.85f, Off = 2.05f, Down = 3.6f, Up = 3.95f, Over = 4.75f;
        /// <summary>The boots, left and right, wherever the legs put them.</summary>
        public Transform[] Boots;
        public bool OnFeet { get { return Showing && Gear == Upgrade.Speed; } }
        /// <summary>Whether the eyes are on the feet.</summary>
        public bool LooksDown { get { return Showing && OnFeet && time < Up; } }
        /// <summary>How high the boots carry the player, in metres, and how hard they work, 0 to 1.</summary>
        public float Lift { get; private set; }
        public float Thrust { get; private set; }
        /// <summary>How far the toes of each boot are turned out and up to be looked at, 0 to 1.</summary>
        public float Toes(int side) { return !LooksDown ? 0 : side == 0 ? Hump(time, 1.05f, 1.5f) : Hump(time, 1.4f, 1.85f); }

        void Fly(float dt, ref HandPose l, ref HandPose r)
        {
            if (At(0.5f) || At(0.68f)) props.Stomp(time < 0.6f ? 0 : 1);
            if (At(Swap))
            {
                Sound.Play("Burst", 0.7f, 1.5f);
                Sound.Play("Bell", 0.4f, 1.8f);
                props.Jolt(0.35f);
                foreach (Transform b in Boots)
                {
                    props.Steam(view.InverseTransformPoint(b.position), Vector3.zero, 14, 0.3f, 0.7f);
                    foreach (Color c in new[] { new Color(1, 0.8f, 0.3f), new Color(1, 0.35f, 0.35f), Color.white }) confetti.Burst(6, b.position, 0.08f, Vector3.up * 1.6f, 1, 0.03f, 0.8f, c);
                }
            }
            if (At(Swap + 0.12f)) Announce();
            if (At(1.25f) || At(1.6f)) Sound.Play("Spring", 0.3f, 1.6f);
            // Springs throw the player up twice, rockets carry them for a second.
            bool springs = Tier == 1;
            float air = Kit.Part(time, Off, 3), again = Kit.Part(time, 3, Down);
            Lift = springs ? 4 * air * (1 - air) + 1.5f * again * (1 - again)
                : Kit.Smooth(Kit.Part(time, Off, Off + 0.45f)) * (1 - Kit.In(Kit.Part(time, 3.3f, Down))) * (1 + 0.03f * Mathf.Sin(time * 9));
            Thrust = springs ? Mathf.Max(Hump(time, Off - 0.3f, Off + 0.3f), Hump(time, 2.8f, 3.3f)) : Kit.Part(time, Off - 0.35f, Off - 0.1f) * Kit.Part(time, Down, Down - 0.15f);
            if (time > Off && (Thrust > 0.3f && !springs || At(3) || time < Off + 0.1f) && Mathf.Floor(time * 25) != Mathf.Floor(before * 25))
                foreach (Transform b in Boots)
                    for (int i = 0; i < 3; i++) { Vector3 out_ = Q(0, UnityEngine.Random.Range(0, 360f), 0) * Vector3.forward; Effects.Snow.Burst(2, V(b.position.x, 0.03f, b.position.z) + out_ * 0.12f, 0.03f, out_ * 1.5f + Vector3.up * 0.3f, 0.3f, 0.07f, 0.55f, Effects.Powder(0.55f)); }
            if (At(Off)) { Sound.Play(springs ? "Spring" : "Burst", 0.8f, springs ? 0.8f : 1); props.Jolt(0.35f); }
            if (springs && At(3)) { Sound.Play("Spring", 0.7f, 1.1f); props.Stomp(0); }
            if (!springs && At(2.6f)) Sound.Play("Burst", 0.3f, 1.4f);
            if (!springs && Thrust > 0.3f && Mathf.Floor(time * 30) != Mathf.Floor(before * 30))
                foreach (Transform b in Boots) props.Steam(view.InverseTransformPoint(b.position + Vector3.down * 0.12f), Quaternion.Inverse(view.rotation) * Vector3.down * 1.6f, Tier, 0.13f, 0.35f, Tier == 3);
            if (At(Down)) { props.Stomp(0); props.Stomp(1); Sound.Play("Slam", 0.4f, 1.2f); }

            // Arms out to the sides, rowing for balance while there is no ground.
            float high = Mathf.Clamp01(Lift * 3), row = time * 9;
            for (int side = 0; side < 2; side++)
            {
                float turn = row + side * 2.1f;
                var p = new HandPose(V(0.37f + 0.03f * high, -0.17f + 0.03f * Mathf.Sin(turn) * high, 0.43f + 0.03f * Mathf.Cos(turn) * high), Q(-8 + 14 * Mathf.Sin(turn) * high, 28, 4), 0.3f - 0.22f * high, 0, -1, 0.4f + high);
                if (side == 0) l = p.Mirror(); else r = p;
            }
            if (time < Up) return;
            if (At(Up)) props.Start(Finishes[Tier % 4]);
            props.Offset = V(0, 0.07f, -0.03f);
            props.Tick(dt * props.Length / (Over - Up), ref l, ref r);
            props.Offset = Vector3.zero;
            if (time >= Over) Showing = false;
        }

        void Announce()
        {
            Title = Lang.T(Words.Upgrades[(int)Gear, 0]) + " " + Numerals[Mathf.Min(Tier, Numerals.Length - 1)] + ": " + Lang.T(News[(int)Gear][Tier * 2 - 2]);
            Line = Lang.T(News[(int)Gear][Tier * 2 - 1]);
        }

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector2 P(float r, float y) { return new Vector2(r, y); }
        static Quaternion Q(float x, float y, float z) { return Quaternion.Euler(x, y, z); }

        public Showcase(Transform eyes, HandProps hands, Glove leftGlove, Glove rightGlove)
        {
            view = eyes;
            props = hands;
            left = leftGlove;
            right = rightGlove;
            Title = Line = "";
            confetti = Kit.Particles("Confetti", view, Kit.Soft, 90, 0.35f, 1.6f);
            key = Lamp("Key light", V(-0.42f, 0.42f, -0.02f), new Color(1, 0.86f, 0.68f), 2.2f);
            fill = Lamp("Fill light", V(0.5f, -0.12f, 0.12f), new Color(0.62f, 0.78f, 1), 1.6f);
        }

        Light Lamp(string name, Vector3 at, Color colour, float range)
        {
            var l = Kit.Group(name, view, at).gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = colour;
            l.range = range;
            l.enabled = false;
            return l;
        }

        /// <summary>Warm light on whatever is held up. Strength runs from 0 to 1; it is also used by the wardrobe.</summary>
        public void Shine(float strength)
        {
            key.enabled = fill.enabled = strength > 0.01f;
            key.intensity = 0.5f * strength;
            fill.intensity = 0.24f * strength;
        }

        public void Start(Upgrade gear, int tier)
        {
            End();
            Gear = gear;
            Tier = Mathf.Clamp(tier, 1, Mathf.Max(1, GearModels.Highest(gear)));
            string[] news = News[(int)gear];
            // Nothing to show: over before it begins.
            if (news.Length < Tier * 2) return;
            Showing = true;
            Title = Line = "";
            time = before = returned = 0;
            returning = false;
            sink = pop = new Spring();
            if (OnFeet) return;
            old = Stand(Tier - 1, 0.22f);
            fresh = Stand(Tier, 0.3f);
            fresh.Gadget.Root.gameObject.SetActive(false);
            turned = Q(0, 0, 0);
        }

        /// <summary>Leaves nothing behind, at any moment.</summary>
        public void End()
        {
            Lift = Thrust = 0;
            if (!Showing && old.Gadget == null) return;
            Showing = false;
            Title = Line = "";
            foreach (Piece p in new[] { old, fresh }) if (p.Gadget != null) { p.Gadget.Root.gameObject.SetActive(false); UnityEngine.Object.Destroy(p.Gadget.Root.gameObject); }
            old = fresh = new Piece();
            foreach (Carrier c in carriers) if (c != null) c.Root.gameObject.SetActive(false);
            confetti.Clear();
            props.Stop();
            props.Clear();
            bright = 0;
            Shine(0);
        }

        /// <summary>Measures a model, so that every one fills the picture equally.</summary>
        Piece Stand(int tier, float size)
        {
            Gadget g = GearModels.Make(Gear, tier, view);
            var box = new Bounds();
            bool any = false;
            foreach (MeshFilter f in g.Root.GetComponentsInChildren<MeshFilter>())
            {
                Matrix4x4 m = g.Root.worldToLocalMatrix * f.transform.localToWorldMatrix;
                Bounds b = f.sharedMesh != null ? f.sharedMesh.bounds : new Bounds();
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, V(i % 2 * 2 - 1, i / 2 % 2 * 2 - 1, i / 4 * 2 - 1)));
                    if (any) box.Encapsulate(p); else box = new Bounds(p, Vector3.zero);
                    any = true;
                }
            }
            Glove.Touchable(g.Root);
            float scale = Mathf.Min(size / box.size.y, size * 1.25f / box.size.x);
            return new Piece { Gadget = g, Middle = box.center, Scale = scale, Half = box.extents.y * scale };
        }

        static void Put(Piece p, Vector3 middle, Quaternion turn, float grown = 1)
        {
            Transform t = p.Gadget.Root;
            t.localScale = Vector3.one * p.Scale * Mathf.Max(0.01f, grown);
            t.localRotation = turn;
            t.localPosition = middle - turn * p.Middle * p.Scale * grown;
        }

        bool At(float moment) { return before < moment && time >= moment; }
        static float Hump(float t, float from, float to) { return Mathf.Sin(Mathf.PI * Kit.Smooth(Kit.Part(t, from, to))); }

        /// <summary>Both palms up, side by side, with something standing on them. Written for the right hand.</summary>
        static HandPose Palms(Vector3 under, float apart, float curl) { return new HandPose(new Vector3(under.x + apart, under.y - 0.038f, under.z - 0.075f), Q(-6, -14, 172), curl, 0.15f, -1, 0.7f); }

        /// <summary>Moves on and takes over both hands. All poses are relative to the eyes.</summary>
        public void Tick(float dt, ref HandPose l, ref HandPose r)
        {
            before = time;
            time += dt;
            if (OnFeet) { Fly(dt, ref l, ref r); return; }
            bright = Mathf.MoveTowards(bright, 1, dt * 4);
            float end = Take + TryFor + Cheer;
            Shine(Kit.Smooth(bright) * Kit.Smooth((end - time) / 0.3f));
            sink.To(0, 3.4f, 0.4f, dt);
            pop.To(1, 4.2f, 0.42f, dt);
            Discard(dt);
            if (time < Take + 0.18f) Deliver(dt);
            if (At(Land - 0.1f)) Announce();
            if (time < Take)
            {
                HandPose a, b;
                Hands(out a, out b);
                float share = Kit.Smooth(time / 0.16f);
                l = HandPose.Lerp(l, a.Mirror(), share);
                r = HandPose.Lerp(r, b, share);
                return;
            }
            Try(dt, ref l, ref r);
            if (time >= end) Showing = false;
        }

        // ---- Away with the old one ----

        int Way { get { return ((int)Gear + Tier) % 4; } }

        void Discard(float dt)
        {
            if (time < Toss)
            {
                // Up from below, for a last look.
                stood = Vector3.LerpUnclamped(V(0, -0.5f, 0.47f), V(0, -0.09f, 0.47f), Kit.OutBack(time / 0.22f, 1.2f)) + Vector3.down * 0.05f * Hump(time, 0.2f, Toss);
                Put(old, stood, Q(6, 25 - 60 * time, 0));
                return;
            }
            if (before < Toss)
            {
                turned = old.Gadget.Root.localRotation;
                fly = new[] { V(1.35f, 1.75f, -1.5f), V(0.05f, 0.25f, 0.1f), V(0.5f, 2.1f, 5.5f), V(-2.7f, 0.9f, 0.4f) }[Way];
                spin = new[] { V(-500, 90, -260), V(60, 20, 50), V(620, 150, 90), V(80, 200, 640) }[Way];
                Sound.Play("Spring", 0.25f, 1.3f);
            }
            float since = time - Toss;
            if (At(Toss + (Way == 1 ? 0.32f : 0.62f))) { Sound.Play(Way == 2 ? "Pop" : Way == 3 ? "Wood" : "Metal", 0.45f, 0.8f); Sound.Play("Thud", 0.35f, 1.4f); }
            if (returning) { Return(dt); return; }
            old.Gadget.Root.gameObject.SetActive(since < 0.75f);
            if (since >= 0.75f) return;
            fly += Vector3.down * 7.5f * dt;
            stood += fly * dt;
            turned = Quaternion.AngleAxis(spin.magnitude * dt, spin) * turned;
            Put(old, stood, turned);
        }

        /// <summary>What goes up over a shoulder comes down again, on the fist that celebrates.</summary>
        void Return(float dt)
        {
            Vector3 fist = right.At + right.Turn * V(0, 0.02f, 0.07f);
            fly += Vector3.down * 8 * dt;
            stood += fly * dt;
            if (returned == 0 && stood.y < fist.y + old.Half + 0.02f)
            {
                returned = 1;
                fly = V(0.9f, 1.3f, 0.3f);
                spin *= -0.7f;
                right.Press(12);
                props.Jolt(0.3f);
                Sound.Play("Metal", 0.55f, 0.9f);
                Sound.Play("Thud", 0.6f, 1.3f);
                props.Sparks(fist + Vector3.up * 0.05f, 8, 0.6f, new Color(1, 0.8f, 0.4f));
            }
            turned = Quaternion.AngleAxis(spin.magnitude * dt, spin) * turned;
            old.Gadget.Root.gameObject.SetActive(stood.y > -0.8f);
            Put(old, stood, turned);
        }

        // ---- The delivery ----

        /// <summary>Where the new piece stands on the palms, and where it is held up to be admired.</summary>
        Vector3 Caught { get { return V(0, -0.215f + fresh.Half, 0.47f); } }
        Vector3 Admired { get { return V(0, -0.012f, 0.415f); } }
        int Kind { get { return ((int)Gear * 2 + Tier) % carriers.Length; } }

        void Deliver(float dt)
        {
            Carrier c = carriers[Kind];
            if (time < Arrive) return;
            if (c == null) c = carriers[Kind] = Build(Kind);
            if (before < Arrive) foreach (Transform t in c.Parts) { t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one; t.gameObject.SetActive(true); }
            c.Root.gameObject.SetActive(time < 1.65f);
            Transform root = c.Root, item = fresh.Gadget.Root;
            Vector3 at = Caught;
            Quaternion turn = Quaternion.identity;
            float grown = 1, t0 = time;
            bool there = false;
            switch (Kind)
            {
                case 0:
                {
                    // A crate comes down like a decision from above.
                    const float hit = 0.76f, open = 0.84f;
                    float fall = Kit.In(Kit.Part(t0, Arrive, hit)), leave = Kit.In(Kit.Part(t0, 1.18f, 1.6f));
                    root.localPosition = V(0, Mathf.Lerp(1.3f, -0.4f, fall) - 1.1f * leave, 0.84f);
                    root.localRotation = Q(0, 24, 7 * (1 - fall) + 3 * Mathf.Sin(t0 * 60) * Kit.Part(t0, open, hit));
                    float flat = Kit.Part(t0, hit, hit + 0.03f) * Kit.Part(t0, open + 0.05f, hit + 0.03f);
                    root.localScale = V(1 + 0.12f * flat, 1 - 0.2f * flat, 1 + 0.12f * flat);
                    if (At(hit)) { Sound.Play("Slam", 0.9f, 0.9f); Sound.Play("Wood", 0.8f, 0.7f); props.Jolt(0.7f); props.Steam(V(0, -0.42f, 0.75f), V(0, 0.6f, -0.3f), 22, 0.22f, 0.45f); }
                    if (At(open)) { Sound.Play("Burst", 0.5f, 1.2f); Sound.Play("Wood", 0.7f, 1.3f); for (int i = 0; i < 3; i++) Shower(V(0, -0.22f, 0.8f), 8, 1.7f, new Color(0.72f, 0.52f, 0.32f, 1)); }
                    float gone = Mathf.Max(0, t0 - open);
                    c.Parts[4].localPosition = V(0.5f, 2.9f, 0.9f) * gone + Vector3.down * 3.2f * gone * gone;
                    c.Parts[4].localRotation = Q(gone * 700, gone * 200, 0);
                    for (int i = 0; i < 4; i++)
                    {
                        c.Parts[i].localRotation = Q(0, i * 90, 0);
                        c.Parts[i].GetChild(0).localRotation = Q(-96 * Kit.OutBack(Kit.Part(t0, open + i * 0.02f, open + 0.17f + i * 0.02f), 0.8f), 0, 0);
                    }
                    there = t0 > hit;
                    float way = Kit.Part(t0, open, Land);
                    at = Vector3.Lerp(V(0, -0.36f, 0.84f), at, Kit.Smooth(way)) + Vector3.up * 0.5f * Mathf.Sin(Mathf.PI * way) * (1 - 0.35f * way);
                    turn = Q(0, 380 * Kit.Out(way) - 380, 0);
                    grown = Mathf.Lerp(0.9f, 1, way);
                    break;
                }
                case 1:
                {
                    // Pneumatic post. The pipe swallows hard first.
                    const float shot = 0.93f;
                    float down = Kit.OutBack(Kit.Part(t0, Arrive, 0.68f), 1.4f) * (1 - Kit.In(Kit.Part(t0, 1.16f, 1.45f))), choke = Kit.Part(t0, 0.7f, 0.74f) * Kit.Part(t0, shot + 0.02f, shot - 0.02f);
                    root.localPosition = V(0.012f * Mathf.Sin(t0 * 83) * choke, Mathf.Lerp(1.05f, 0.21f, down) + 0.09f * Hump(t0, shot, shot + 0.2f), 0.5f);
                    root.localRotation = Q(0, 0, 9 * (1 - down) + 2.5f * Mathf.Sin(t0 * 61) * choke);
                    // The lump that travels down the pipe.
                    c.Parts[1].localPosition = V(0, Mathf.Lerp(0.55f, 0.02f, Kit.Part(t0, 0.7f, shot)), 0);
                    c.Parts[1].gameObject.SetActive(choke > 0);
                    c.Parts[0].localScale = V(1 + 0.05f * Mathf.Sin(t0 * 55) * choke, 1, 1 - 0.05f * Mathf.Sin(t0 * 55) * choke);
                    if (At(0.66f)) { Sound.Play("Metal", 0.6f, 0.8f); props.Jolt(0.2f); }
                    for (int i = 0; i < 3; i++) if (At(0.72f + i * 0.07f)) Sound.Play("Rattle", 0.4f, 1 + i * 0.2f);
                    if (At(shot)) { Sound.Play("Burst", 0.8f, 1.4f); Sound.Play("Pop", 0.8f, 0.6f); props.Jolt(0.5f); props.Steam(root.localPosition, V(0, -1.5f, -0.2f), 18, 0.14f, 0.5f); pop = new Spring { Value = 0.55f }; }
                    there = t0 > shot;
                    float way = Kit.Part(t0, shot, Land - 0.03f);
                    at = Vector3.Lerp(V(0, 0.26f, 0.5f), at, way * way);
                    turn = Q(0, 300 * way - 300, 0);
                    grown = Mathf.Lerp(0.25f, 1, Kit.Out(way * 1.6f)) * pop.Value;
                    if (t0 > Land) grown = pop.Value;
                    break;
                }
                case 2:
                {
                    // Dropped from high up. The parachute remembers its purpose late.
                    const float opens = 0.68f;
                    float swing = 9 * Mathf.Sin((t0 - opens) * 11) * Kit.Part(t0, opens, opens + 0.1f) * (1 - Kit.Part(t0, 1, Land));
                    float y = t0 < opens ? Mathf.Lerp(1.1f, 0.3f, Kit.Part(t0, Arrive, opens)) : Mathf.Lerp(0.3f, at.y, 1 - Mathf.Pow(1 - Kit.Part(t0, opens, Land), 1.6f));
                    at = V(Mathf.Sin(swing * Mathf.Deg2Rad) * 0.3f, y, at.z);
                    turn = Q(0, 240 * (Kit.Part(t0, Arrive, Land) - 1), swing);
                    there = true;
                    float bloom = Kit.OutBack(Kit.Part(t0, opens, opens + 0.14f), 2.4f), off = Mathf.Max(0, t0 - Land);
                    root.localPosition = at + turn * Vector3.up * fresh.Half + V(-1.4f, 1.1f, 0.9f) * off * (1 + off);
                    root.localRotation = Q(0, 0, swing * 0.7f + 190 * off);
                    c.Parts[0].localScale = V(Mathf.Lerp(0.18f, 1, bloom), Mathf.Lerp(1.25f, 1, bloom), Mathf.Lerp(0.18f, 1, bloom)) * (1 - 0.5f * Mathf.Clamp01(off * 3));
                    if (At(Arrive)) Sound.Play("Spring", 0.3f, 2.2f);
                    if (At(opens)) { Sound.Play("Burst", 0.6f, 1.6f); Sound.Play("Paper", 0.8f, 0.6f); props.Jolt(0.25f); }
                    break;
                }
                case 3:
                {
                    // Room service. The waiter is too short to be seen.
                    const float lifted = 0.9f;
                    float up = Kit.OutBack(Kit.Part(t0, Arrive, 0.74f), 1.5f), away = Kit.In(Kit.Part(t0, Land, 1.45f)), off = Mathf.Max(0, t0 - lifted);
                    root.localPosition = V(0, Mathf.Lerp(-1.05f, -0.235f, up) - 0.9f * away + 0.006f * Mathf.Sin(t0 * 37) * (1 - away), 0.48f);
                    root.localRotation = Q(0, 0, 5 * (1 - up) + 2 * Mathf.Sin(t0 * 9));
                    float ease = off * off * 5;
                    c.Parts[1].localPosition = V(-1.1f * ease, 1.5f * off + 2 * ease, 0.3f * ease);
                    c.Parts[1].localRotation = Q(0, 0, 420 * off * off + 35 * off);
                    if (At(0.66f)) { Sound.Play("Metal", 0.4f, 1.7f); props.Jolt(0.15f); }
                    if (At(lifted)) { Sound.Play("Bell", 0.7f, 1.5f); Sound.Play("Spring", 0.5f, 1.5f); props.Sparks(at, 26, 1, new Color(1, 0.86f, 0.5f)); props.Steam(at + V(0, -0.1f, -0.05f), V(0, 0.4f, 0), 10, 0.12f, 0.35f); }
                    there = t0 > lifted - 0.02f;
                    grown = Mathf.Lerp(0.62f, 1, Kit.OutBack(Kit.Part(t0, lifted, Land), 2));
                    at.y += (grown - 1) * fresh.Half;
                    turn = Q(0, -20 * Kit.Part(t0, Land, lifted), 0);
                    break;
                }
                default:
                {
                    // A present that cannot keep a secret.
                    const float caught = 0.78f, burst = 0.98f;
                    float way = Kit.Part(t0, Arrive, caught), shake = Kit.Part(t0, caught + 0.03f, burst) * (t0 < burst ? 1 : 0), off = Mathf.Max(0, t0 - burst);
                    root.localPosition = Vector3.Lerp(V(-1.1f, -0.1f, 0.75f), V(0, -0.11f, 0.47f), way) + Vector3.up * (0.42f * Mathf.Sin(Mathf.PI * way) + 0.012f * Mathf.Sin(t0 * 70) * shake + (t0 > caught ? sink.Value * 0.6f : 0));
                    root.localRotation = Q(200 * (way - 1), 25, 320 * (way - 1) + 7 * Mathf.Sin(t0 * 58) * shake);
                    root.localScale = Vector3.one * (1 + 0.16f * shake * shake);
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 blown = i == 4 ? V(0.4f, 3, 0.3f) : i == 5 ? V(0, -1.2f, 0) : Q(0, i * 90, 0) * V(0, 1, -2.4f);
                        c.Parts[i].localPosition = blown * off + Vector3.down * 4 * off * off;
                        c.Parts[i].localRotation = Quaternion.AngleAxis(560 * off, V(blown.z, 0.3f, -blown.x + 0.01f));
                    }
                    if (At(caught)) { Sound.Play("Thud", 0.7f, 1.2f); sink.Velocity = -1.1f; left.Press(7); right.Press(7); props.Jolt(0.2f); }
                    if (At(0.84f) || At(0.9f)) Sound.Play("Rattle", 0.4f, 1.6f);
                    if (At(burst))
                    {
                        Sound.Play("Burst", 0.8f, 1.7f);
                        Sound.Play("Bell", 0.45f, 2);
                        props.Jolt(0.45f);
                        pop = new Spring { Value = 0.4f };
                        for (int i = 0; i < 5; i++) Shower(V(0, -0.08f, 0.45f), 9, 1.5f, new[] { new Color(1, 0.35f, 0.35f), new Color(1, 0.8f, 0.3f), new Color(0.4f, 0.85f, 0.6f), new Color(0.45f, 0.75f, 1), Color.white }[i]);
                    }
                    there = t0 > burst;
                    grown = pop.Value;
                    at.y += (grown - 1) * fresh.Half;
                    break;
                }
            }
            item.gameObject.SetActive(there);
            if (At(Land) && Kind != 4) { Sound.Play("Thud", 0.45f, 1.5f); sink.Velocity = -0.9f; left.Press(6); right.Press(6); }
            fresh.Gadget.Work = 0.15f + 0.85f * Hump(time, 1.36f, 1.72f);
            fresh.Gadget.Tick(dt);
            if (t0 < Land) { Put(fresh, at, turn, grown); return; }

            // Up into the light, turned to both sides, then thrown up once with a spin.
            float rise = Kit.Smooth(Kit.Part(t0, Land + 0.06f, 1.36f)), sight = Kit.Part(t0, Land + 0.05f, 1.34f), other = Kit.Part(t0, 1.36f, Flip), flip = Kit.Part(t0, Flip, Take + 0.12f);
            at = Vector3.Lerp(at, Admired, rise) + Vector3.up * (sink.Value * 0.5f + 0.42f * flip * (1 - flip));
            float yaw = -36 * Kit.Smooth(sight) + 74 * Kit.Smooth(other) + 322 * Kit.Smooth(flip);
            Quaternion look = Q(-7 * rise, yaw, 0) * Quaternion.Slerp(turn, Quaternion.identity, sight * 3);
            if (At(Flip)) Sound.Play("Spring", 0.35f, 1.6f);
            if (At(1.4f)) { Sound.Play("Bell", 0.25f, 2.6f); props.Sparks(at + V(0.09f, 0.1f, -0.06f), 5, 0.25f, Color.white); }
            if (time >= Take) Hand(ref at, ref look, ref grown);
            Put(fresh, at, look, grown);
        }

        /// <summary>From the air into the place where the performance holds it, or onto the hands and feet.</summary>
        void Hand(ref Vector3 at, ref Quaternion look, ref float grown)
        {
            float share = Kit.Smooth(Kit.Part(time, Take, Take + 0.17f));
            Transform to = props.Model;
            // These two leave their stand behind: only the ball and the stamp go on.
            if (to != null && Gear != Upgrade.StartSize && Gear != Upgrade.Zoning)
            {
                Quaternion inverse = Quaternion.Inverse(view.rotation), held = inverse * to.rotation;
                float size = to.lossyScale.x / fresh.Scale;
                at = Vector3.Lerp(at, view.InverseTransformPoint(to.position) + held * fresh.Middle * fresh.Scale * size, share);
                look = Quaternion.Slerp(look, held, share);
                grown = Mathf.Lerp(grown, size, share);
                return;
            }
            Vector3 place = to != null ? V(0, -0.85f, 0.5f) : Gear == Upgrade.Magnet ? right.At + right.Turn * V(0, 0.06f, 0) : (left.At + right.At) / 2 + V(0, 0, 0.05f);
            at = Vector3.Lerp(at, place, share);
            grown *= Mathf.Lerp(1, to != null ? 0.9f : 0.45f, share);
        }

        void Shower(Vector3 at, int count, float force, Color colour)
        {
            confetti.Burst(count, view.TransformPoint(at), 0.05f, view.rotation * V(0, 0.75f, -0.12f) * force, force * 0.62f, 0.026f, 0.8f, colour);
        }

        // ---- The hands ----

        void Hands(out HandPose l, out HandPose r)
        {
            float t = time;
            // Under the old one, throwing it, ready for the new one, under that.
            float held = 0.2f * 0.5f, bottom = -0.09f - old.Half * 0.95f;
            HandPose lift = Palms(V(0, t < Toss ? stood.y - old.Half * 0.95f : bottom, 0.47f), held, 0.3f);
            HandPose ready = Palms(V(0, -0.27f, 0.47f), 0.15f, 0.08f);
            float thrown = Hump(t, Toss - 0.06f, Toss + 0.22f);
            HandPose throwing = Palms(V(new[] { 0.04f, 0, 0, -0.05f }[Way], bottom + new[] { 0.13f, -0.02f, 0.1f, 0.04f }[Way], 0.47f + new[] { -0.05f, 0, 0.1f, 0 }[Way]), Way == 1 ? 0.2f : held, 0);
            HandPose p = HandPose.Lerp(HandPose.Lerp(lift, throwing, thrown), ready, Kit.Smooth(Kit.Part(t, Toss + 0.12f, 0.62f)));
            if (Kind == 4) p = HandPose.Lerp(p, Palms(V(0, -0.225f, 0.47f), 0.1f, 0.3f), Kit.Smooth(Kit.Part(t, 0.62f, 0.76f)));
            float under = Kit.Smooth(Kit.Part(t, Land - 0.16f, Land));
            float rise = Kit.Smooth(Kit.Part(t, Land + 0.06f, 1.36f)), flip = Kit.Part(t, Flip, Take);
            Vector3 middle = Vector3.Lerp(Caught, Admired, rise);
            HandPose carry = Palms(V(0, middle.y - fresh.Half - 0.004f, middle.z), Mathf.Clamp(0.07f + fresh.Half * 0.12f, 0.075f, 0.12f), 0.28f);
            // A twist of both wrists turns the piece; then a dip and a throw.
            carry.At.y += 0.05f * Hump(flip, 0.15f, 0.8f) - 0.05f * Hump(t, Flip - 0.13f, Flip + 0.05f) - 0.03f * Kit.Smooth(Kit.Part(flip, 0.6f, 1));
            p = HandPose.Lerp(p, carry, under);
            p.At.y += sink.Value * 0.55f;
            float twist = -14 * Hump(t, Land + 0.05f, 1.5f) + 16 * Hump(t, 1.36f, Flip + 0.1f);
            l = r = p;
            // The left hand is mirrored afterwards, so the same twist has to go the other way.
            r.At += V(0, 0, twist * 0.0016f);
            l.At -= V(0, 0, twist * 0.0016f);
            r.Turn = Q(0, twist, 0) * r.Turn;
            l.Turn = Q(0, -twist, 0) * l.Turn;
        }

        // ---- Trying it out ----

        void Try(float dt, ref HandPose l, ref HandPose r)
        {
            float tried = time - Take;
            Act act = Act.Boots + (int)Gear;
            if (before < Take) { props.Start(act, Skip[(int)Gear]); if (Gear == Upgrade.Density) Sound.Play("Switch", 0.8f, 0.8f); }
            if (Gear == Upgrade.Density && At(Take + 0.12f)) { Sound.Play("Metal", 0.6f, 1.2f); left.Press(8); right.Press(8); props.Sparks(V(0, -0.15f, 0.46f), 8, 0.6f, new Color(1, 0.8f, 0.4f)); }
            if (tried >= 0.18f) { old.Gadget.Root.gameObject.SetActive(returning && old.Gadget.Root.gameObject.activeSelf); fresh.Gadget.Root.gameObject.SetActive(false); }
            float rate = Mathf.Max(1, (props.Length - 0.2f - Skip[(int)Gear]) / TryFor);
            if (time >= Take + TryFor && props.Now == act || props.Now == Act.None && tried > 0.1f && time < Take + TryFor + 0.1f)
            {
                props.Start(Finishes[((int)Gear + Tier * 3) % 4]);
                if (Way == 0)
                {
                    returning = true;
                    returned = 0;
                    stood = V(0.21f, 0.8f, 0.5f);
                    fly = Vector3.down * 1.6f;
                }
            }
            if (props.Now != act) rate = props.Length / Cheer;
            props.Offset = Gear == Upgrade.Cold || Gear == Upgrade.Stamina ? V(0, 0.04f, -0.01f) : V(0, 0.07f, -0.03f);
            props.Tick(dt * rate, ref l, ref r);
            props.Offset = Vector3.zero;
            // There must not be two of it while it is still in the air.
            if (tried < 0.18f && props.Model != null && Gear != Upgrade.StartSize && Gear != Upgrade.Zoning) props.Model.gameObject.SetActive(false);
        }

        // ---- What it comes in ----

        Carrier Build(int kind)
        {
            Transform root = Kit.Group("Carrier " + kind, view);
            var meshes = new List<Mesh>();
            Paint gold = Paint.Steel(0xE0B050), steel = Paint.Steel(0xC9CFD9), red = Paint.Plain(0xB3262E, 0.5f);
            if (kind == 0)
            {
                // Four sides that fall over their lower edge, and a lid.
                Paint wood = Paint.Wood(0xB07A48), dark = Paint.Wood(0x7A5030);
                var m = new MeshBuilder();
                for (int i = 0; i < 4; i++) m.Box(V(0, 0.055f + i * 0.105f, -0.22f), V(0.42f, 0.095f, 0.02f), wood, 0.005f);
                foreach (int s in Sides) m.Box(V(s * 0.195f, 0.21f, -0.235f), V(0.05f, 0.43f, 0.018f), dark, 0.005f);
                m.Box(V(0, 0.21f, -0.235f), V(0.05f, 0.5f, 0.016f), dark, 0.005f, Q(0, 0, 41));
                foreach (int x in Sides) foreach (int y in Sides) m.Ball(V(x * 0.195f, 0.21f + y * 0.18f, -0.245f), 0.009f, steel, 1);
                Mesh side = m.Build("Crate side");
                for (int i = 0; i < 4; i++) meshes.Add(side);
                m = new MeshBuilder();
                for (int i = 0; i < 4; i++) m.Box(V(-0.165f + i * 0.11f, 0.435f, 0), V(0.1f, 0.02f, 0.46f), wood, 0.005f);
                foreach (int s in Sides) m.Box(V(0, 0.452f, s * 0.17f), V(0.44f, 0.018f, 0.05f), dark, 0.005f);
                m.Box(V(0, 0.4615f, 0), V(0.2f, 0.004f, 0.12f), red, 0.001f, Q(0, 14, 0));
                meshes.Add(m.Build("Crate lid"));
            }
            else if (kind == 1)
            {
                var m = new MeshBuilder();
                m.Lathe(default, new[] { P(0.1f, 0.004f), P(0.125f, 0), P(0.13f, 0.012f), P(0.105f, 0.05f), P(0.092f, 0.1f), P(0.092f, 1.1f), P(0.08f, 1.1f), P(0.08f, 0.1f), P(0.1f, 0.004f) }, gold, 34);
                foreach (float y in new[] { 0.13f, 0.4f, 0.7f })
                {
                    m.Lathe(V(0, y, 0), new[] { P(0.09f, 0), P(0.112f, 0.003f), P(0.112f, 0.03f), P(0.09f, 0.033f) }, Paint.Steel(0xC0713E), 34);
                    for (int i = 0; i < 8; i++) m.Ball(V(0, y + 0.016f, 0) + Q(0, i * 45 + 20, 0) * V(0, 0, 0.112f), 0.0075f, steel, 1);
                }
                m.Box(V(0, 0.27f, -0.094f), V(0.1f, 0.06f, 0.012f), Paint.Plain(0xF4EFC0, 0.2f), 0.003f);
                for (int i = 0; i < 3; i++) m.Box(V(0, 0.288f - i * 0.017f, -0.1015f), V(0.075f - i * 0.015f, 0.006f, 0.002f), Paint.Plain(0x4A5063), 0);
                meshes.Add(m.Build("Pneumatic pipe"));
                meshes.Add(new MeshBuilder().Lathe(default, new[] { P(0.09f, -0.09f), P(0.118f, -0.03f), P(0.122f, 0.02f), P(0.09f, 0.1f) }, gold, 34).Build("Lump"));
            }
            else if (kind == 2)
            {
                var m = new MeshBuilder();
                const int panels = 16;
                for (int i = 0; i < panels; i++)
                    for (int k = 0; k < 6; k++)
                    {
                        Paint cloth = Paint.Plain(i / 2 % 2 == 0 ? 0xC22F38 : 0xF1EDE2, 0.3f);
                        Vector3 a = Dome(i, k), b = Dome(i + 1, k), c = Dome(i + 1, k + 1), d = Dome(i, k + 1);
                        m.Quad(a, d, c, b, cloth);
                        m.Quad(a * 0.985f + V(0, 0.003f, 0), b * 0.985f + V(0, 0.003f, 0), c * 0.985f + V(0, 0.003f, 0), d * 0.985f + V(0, 0.003f, 0), cloth);
                    }
                m.Smooth();
                for (int i = 0; i < panels; i += 2) m.Tube(new[] { V(0, 0, 0), Dome(i, 6) }, 0.0022f, 0.0022f, Paint.Plain(0xE7D9B8), 5, 1);
                m.Ball(Vector3.zero, 0.014f, gold, 2);
                meshes.Add(m.Build("Parachute"));
            }
            else if (kind == 3)
            {
                var m = new MeshBuilder();
                Paint sleeve = Paint.Plain(0x23252C, 0.3f), skin = Paint.Plain(0xF4F1EA, 0.35f);
                m.Lathe(default, new[] { P(0, 0), P(0.19f, 0), P(0.215f, 0.008f), P(0.225f, 0.018f), P(0.215f, 0.02f), P(0.19f, 0.011f), P(0, 0.01f) }, steel, 44);
                // A small white glove, a cuff with a gold button, and a sleeve that is all there is of him.
                m.Ball(V(0, -0.03f, 0), V(0.05f, 0.026f, 0.05f), skin, 3);
                for (int i = 0; i < 4; i++) { Vector3 way = Q(0, -50 + i * 34, 0) * Vector3.back; m.Tube(new[] { V(0, -0.028f, 0) + way * 0.04f, V(0, -0.014f, 0) + way * 0.085f, V(0, -0.008f, 0) + way * 0.105f }, 0.0145f, 0.012f, skin, 10, 4); }
                m.Tube(new[] { V(0, -0.028f, 0) + Vector3.right * 0.04f, V(0.07f, -0.01f, 0.01f) }, 0.0145f, 0.012f, skin, 10, 2);
                m.Cylinder(V(0, -0.1f, 0), 0.044f, 0.048f, 0.055f, skin, 24, null, 0.006f).Cylinder(V(0, -0.8f, 0), 0.075f, 0.056f, 0.72f, sleeve, 26, null, 0.006f).Ball(V(0, -0.13f, -0.057f), 0.008f, gold, 1);
                meshes.Add(m.Build("Platter"));
                m = new MeshBuilder();
                m.Lathe(V(0, 0.012f, 0), new[] { P(0.19f, 0), P(0.2f, 0.004f), P(0.2f, 0.016f), P(0.188f, 0.022f), P(0.186f, 0.12f), P(0.162f, 0.21f), P(0.1f, 0.272f), P(0, 0.292f) }, Paint.Steel(0xE4E8EE), 44).Lathe(V(0, 0.3f, 0), new[] { P(0.02f, 0), P(0.012f, 0.014f), P(0.022f, 0.028f), P(0.02f, 0.044f), P(0, 0.05f) }, gold, 20);
                m.Lathe(V(0, 0.012f, 0), new[] { P(0.2005f, 0.004f), P(0.2035f, 0.006f), P(0.2035f, 0.014f), P(0.2005f, 0.016f) }, gold, 44);
                meshes.Add(m.Build("Cloche"));
            }
            else
            {
                Paint paper = Paint.Plain(0x1E6B66, 0.45f), ribbon = Paint.Plain(0xE9A63B, 0.7f);
                var m = new MeshBuilder();
                m.Box(V(0, 0, -0.115f), V(0.236f, 0.22f, 0.012f), paper, 0.004f).Box(V(0, 0, -0.1225f), V(0.04f, 0.22f, 0.006f), ribbon, 0.002f);
                for (int i = 0; i < 5; i++) m.Slab(V(i % 2 * 0.15f - 0.075f, -0.08f + i * 0.04f, -0.123f), Models.Star5(0.014f, 0.006f), 0.003f, Paint.Plain(0xF1EDE2, 0.5f));
                Mesh one = m.Build("Gift side");
                for (int i = 0; i < 4; i++) meshes.Add(Turned(one, i * 90));
                m = new MeshBuilder();
                m.Box(V(0, 0.115f, 0), V(0.262f, 0.032f, 0.262f), paper, 0.006f).Box(V(0, 0.117f, 0), V(0.044f, 0.034f, 0.268f), ribbon, 0.004f).Box(V(0, 0.117f, 0), V(0.268f, 0.034f, 0.044f), ribbon, 0.004f);
                foreach (int s in Sides) m.Tube(new[] { V(0, 0.135f, 0), V(s * 0.06f, 0.2f, 0.01f), V(s * 0.115f, 0.175f, 0), V(s * 0.07f, 0.145f, -0.01f), V(0, 0.137f, 0) }, 0.013f, 0.013f, ribbon, 10, 5).Tube(new[] { V(0, 0.137f, 0), V(s * 0.05f, 0.14f, -0.08f), V(s * 0.08f, 0.12f, -0.14f) }, 0.01f, 0.012f, ribbon, 8, 4);
                m.Ball(V(0, 0.142f, 0), 0.021f, ribbon, 2);
                meshes.Add(m.Build("Gift lid"));
                meshes.Add(new MeshBuilder().Box(V(0, -0.113f, 0), V(0.236f, 0.012f, 0.236f), paper, 0.004f).Build("Gift floor"));
            }
            var parts = new Transform[meshes.Count];
            for (int i = 0; i < parts.Length; i++)
            {
                // The sides of the crate turn around their lower edge.
                parts[i] = Kit.Group("Part", root);
                if (kind == 0 && i < 4) { Mesh hinged = Hinged(meshes[i]); Kit.Make("Side", hinged, parts[i], V(0, 0, -0.22f)); }
                else Kit.Make("Part", meshes[i], parts[i]);
            }
            return new Carrier { Root = root, Parts = parts };

            Vector3 Dome(int i, int k)
            {
                float a = i * Mathf.PI * 2 / 16, up = k / 6f * 1.32f, r = 0.29f * Mathf.Sin(up) * (1 + (i % 2 == 0 ? 0.03f : -0.025f) * k / 6f);
                return V(Mathf.Cos(a) * r, 0.36f + 0.2f * Mathf.Cos(up) - 0.05f, Mathf.Sin(a) * r);
            }
        }

        /// <summary>The same mesh, moved so that its hinge is at the origin.</summary>
        static Mesh Hinged(Mesh from)
        {
            Mesh m = UnityEngine.Object.Instantiate(from);
            Vector3[] p = m.vertices;
            for (int i = 0; i < p.Length; i++) p[i].z += 0.22f;
            m.vertices = p;
            m.RecalculateBounds();
            return m;
        }

        static Mesh Turned(Mesh from, float yaw)
        {
            Mesh m = UnityEngine.Object.Instantiate(from);
            Vector3[] p = m.vertices, n = m.normals;
            Quaternion q = Q(0, yaw, 0);
            for (int i = 0; i < p.Length; i++) { p[i] = q * p[i]; n[i] = q * n[i]; }
            m.vertices = p;
            m.normals = n;
            m.RecalculateBounds();
            return m;
        }
    }
}
