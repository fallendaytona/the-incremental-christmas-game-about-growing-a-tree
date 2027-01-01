using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ChristmasTree.Core;
using Random = UnityEngine.Random;

namespace ChristmasTree
{
    /// <summary>
    /// What all scenes with the gnomes share: a stage, a camera, props, and a story that runs as one iterator.
    /// The gnomes play their parts as acts of their own and take their cues from the scene. Stop leaves nothing behind, at any moment.
    /// </summary>
    public abstract class GnomeScene
    {
        public bool On { get; private set; }
        public Pose View { get; private set; } = Pose.identity;
        public float Fov { get; private set; } = 50;
        /// <summary>How many gnomes play in it. If fewer are hired, seasonal ones turn up.</summary>
        public virtual int Least { get { return 6; } }
        public virtual int Most { get { return 28; } }
        public Gnome Boss { get; private set; }
        public Gnome Smallest { get; private set; }

        protected readonly Gnomes yard;
        protected Transform root;
        protected List<Gnome> cast = new List<Gnome>();
        /// <summary>Across points to the right of the picture, away from the tree towards the camera.</summary>
        protected Vector3 across, away;
        /// <summary>Distance of the middle of the stage from the tree.</summary>
        protected float middle;
        protected float dt, shake;
        /// <summary>Light that belongs to the scene: sparks, embers, a shooting star.</summary>
        protected ParticleSystem glow;

        readonly Stack<IEnumerator> run = new Stack<IEnumerator>();
        readonly List<Transform> things = new List<Transform>();
        readonly string label;
        bool built;

        protected GnomeScene(Gnomes yard, string label) { this.yard = yard; this.label = label; }

        /// <summary>Makes the props, once.</summary>
        protected abstract void Build();
        /// <summary>Puts everything and everybody in place.</summary>
        protected abstract void Enter();
        protected abstract IEnumerator Run();
        protected virtual void Always() { }
        /// <summary>For what is not a thing on the stage.</summary>
        protected virtual void Clear() { }

        public void Start(List<Gnome> staff)
        {
            if (!built)
            {
                built = true;
                root = Kit.Group(label, yard.transform);
                glow = Kit.Particles("Stage glow", root, Kit.Glow, 600, 0.12f, 0.6f);
                Build();
            }
            cast = staff;
            Boss = cast.Find(g => g.Job == GnomeJob.Boss) ?? cast[0];
            Smallest = null;
            foreach (Gnome g in cast) if (g != Boss && (Smallest == null || g.Body.Look.Size < Smallest.Body.Look.Size)) Smallest = g;
            On = true;
            shake = dt = 0;
            root.gameObject.SetActive(true);
            Enter();
            run.Clear();
            run.Push(Run());
            // The first picture is there before the camera cuts to it.
            Advance();
        }

        public void Stop()
        {
            On = false;
            run.Clear();
            foreach (Gnome g in cast) g.LeaveStage();
            cast = new List<Gnome>();
            yard.Unveil();
            if (!built) return;
            foreach (Transform t in things) { t.SetParent(root, false); t.gameObject.SetActive(false); }
            glow.Clear();
            Clear();
            root.gameObject.SetActive(false);
        }

        public void Tick(float step)
        {
            dt = step;
            shake = Mathf.Lerp(shake, 0, Kit.Damp(5, dt));
            Always();
            Advance();
        }

        void Advance()
        {
            while (run.Count > 0)
            {
                IEnumerator now = run.Peek();
                if (!now.MoveNext()) { run.Pop(); continue; }
                var next = now.Current as IEnumerator;
                if (next == null) return;
                run.Push(next);
            }
            On = false;
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
        public bool DebugOpen { get { return On || root != null && root.gameObject.activeSelf; } }
#endif

        // ---- Stage ----

        /// <summary>Finds a stage at about this distance from the tree and takes away whatever stands on it or before the camera.</summary>
        protected void TakeStage(float distance, float wide, float back, float front)
        {
            middle = distance;
            away = yard.Room(distance, wide, back, front);
            across = Vector3.Cross(away, Vector3.up);
            yard.Veil(across, away, distance, wide, back, front, float.MaxValue);
        }

        /// <summary>A place on the stage: to the right, up, and towards the camera.</summary>
        public Vector3 Spot(float x, float y, float z) { return across * x + Vector3.up * y + away * (middle + z); }
        public Vector2 Mark(float x, float z) { Vector3 p = Spot(x, 0, z); return new Vector2(p.x, p.z); }
        public Vector2 Front { get { return new Vector2(away.x, away.z); } }
        public Vector2 Right { get { return new Vector2(across.x, across.z); } }
        public Vector3 Across { get { return across; } }
        /// <summary>A yaw that looks to the right, and towards the camera.</summary>
        protected float Towards(float x, float z) { Vector2 v = Right * x + Front * z; return Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg; }

        protected Transform Thing(string name, Mesh mesh, Material material = null)
        {
            Transform t = Kit.Make(name, mesh, root, default, material);
            things.Add(t);
            return t;
        }

        protected static void Put(Transform t, Vector3 at, Quaternion turn, float size = 1)
        {
            t.gameObject.SetActive(true);
            t.SetPositionAndRotation(at, turn);
            t.localScale = Vector3.one * size;
        }

        /// <summary>Hangs a thing on a part of a gnome. It comes back to the stage by itself at the end.</summary>
        protected static void Give(Transform t, Transform part, Vector3 at, Quaternion turn, float size = 1)
        {
            t.gameObject.SetActive(true);
            t.SetParent(part, false);
            t.localPosition = at;
            t.localRotation = turn;
            t.localScale = Vector3.one * size;
        }

        /// <summary>Letters that are read looking along +Z.</summary>
        protected static TextMesh Write(Transform on, string text, Vector3 at, float size, float turn = 0, TextAnchor anchor = TextAnchor.MiddleCenter, Material ink = null)
        {
            Transform t = Kit.Group("Letters", on, at);
            t.localRotation = Quaternion.Euler(0, turn, 0);
            var letters = t.gameObject.AddComponent<TextMesh>();
            letters.font = Kit.Letters;
            letters.fontSize = 64;
            letters.characterSize = size;
            letters.anchor = anchor;
            letters.alignment = TextAlignment.Center;
            letters.text = Lang.T(text);
            Kit.Ink.mainTexture = Kit.Letters.material.mainTexture;
            letters.GetComponent<MeshRenderer>().sharedMaterial = ink != null ? ink : Kit.Ink;
            return letters;
        }

        protected Light Lamp(string name, Color colour, float range)
        {
            var l = Kit.Group(name, root).gameObject.AddComponent<Light>();
            l.color = colour;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        // ---- Camera ----

        /// <summary>One shot. The camera gets the share of its time that has passed.</summary>
        protected IEnumerator Take(float seconds, Action<float> shot)
        {
            for (float t = 0; t < seconds; t += dt) { shot(t / seconds); yield return null; }
        }

        protected void Shot(Vector3 from, Vector3 to, float fov, float roll = 0)
        {
            if (yard.Shaking && shake > 0.002f)
            {
                float t = Time.time * 27;
                from += (across * (Mathf.PerlinNoise(t, 0) - 0.5f) + Vector3.up * (Mathf.PerlinNoise(0, t) - 0.5f)) * shake;
                from.y = Mathf.Max(0.2f, from.y);
            }
            View = new Pose(from, Quaternion.LookRotation(to - from) * Quaternion.Euler(0, 0, roll));
            Fov = fov;
        }

        // ---- Bodies ----

        /// <summary>What a gnome bounces off that was thrown on stage: the basin and the others, also those above and below.</summary>
        public virtual void Collide(Rigid r, Gnome self)
        {
            const float room = 0.44f;
            var at = new Vector2(r.Centre.x, r.Centre.z);
            float far = at.magnitude, wall = Tuning.BasinRadius + 0.26f;
            if (r.Centre.y < 0.8f && far < wall && far > 0.01f)
            {
                Vector3 n = new Vector3(at.x, 0, at.y) / far;
                r.Centre += n * (wall - far);
                float into = -Vector3.Dot(r.Speed, n);
                if (into > 0) r.Speed += n * into * 1.4f;
            }
            foreach (Gnome g in cast)
            {
                if (g == self || g.Gone || g.Ghost) continue;
                Vector3 off = r.Centre - (g.Body.Thrown ? g.Body.Flight.Centre : g.Body.Root.position + Vector3.up * 0.4f);
                float d = off.sqrMagnitude;
                if (d > room * room || d < 1e-6f) continue;
                d = Mathf.Sqrt(d);
                off /= d;
                r.Centre += off * (room - d) * 0.35f;
                r.Spin *= 0.97f;
                float into = -Vector3.Dot(r.Speed, off);
                if (into <= 0) continue;
                r.Speed += off * into * 1.1f;
                if (g.Body.Thrown && !g.Body.Flight.Still) g.Body.Flight.Speed -= off * into * 0.4f;
            }
        }
    }

    public partial class Gnomes
    {
        readonly List<Renderer> veiled = new List<Renderer>();
        WorldView village;
        Transform prompter;

        /// <summary>Every scene by its number: the arrival, one for each new tier of the contract, the party.</summary>
        GnomeScene[] Scenes() { return new GnomeScene[] { new GnomeArrival(this), new TeamBuilding(this), new Promotion(this), new Strike(this), new StarTower(this), new GnomeFinale(this) }; }

        public string NameOf(Gnome g) { return Lang.T(GnomeLines.Names[crew.IndexOf(g) % GnomeLines.Names.Length]); }

        /// <summary>Says exactly this, whoever else is talking. In a close-up the bubble has to be told where it is in the picture.</summary>
        public void Line(Gnome who, string sound, string line, float loud = 0.55f, Vector3? beside = null)
        {
            line = Lang.T(line);
            quiet = 2.2f + line.Length * 0.055f;
            Play(sound, who.Body.Head.position, loud, who.Voice, 4.5f, 0);
            who.Body.Talk(0.45f + line.Length * 0.03f);
            if (Spoke == null || rehearsing) return;
            // The next line ends a close-up; its bubble must not hang about in the new shot.
            if (beside == null) { if (prompter != null) prompter.position = Vector3.down * 999; Spoke(who.Body.Root, line); return; }
            // Bubbles hang above the place they belong to, about as high as a gnome with a hat.
            if (prompter == null) prompter = Kit.Group("Prompter", transform);
            prompter.position = beside.Value + Vector3.down * 1.25f;
            Spoke(prompter, line);
        }

        /// <summary>
        /// The direction from the tree in which the least would have to be taken away for a stage: a box around a point at this distance,
        /// so wide to both sides, so far back to the tree and forward to the camera. Fires, avenues and the wall cannot be taken away.
        /// </summary>
        public Vector3 Room(float distance, float wide, float back, float front)
        {
            Vector3 best = Vector3.back;
            float least = float.MaxValue;
            for (int k = 0; k < 72; k++)
            {
                float a = k * 5 * Mathf.Deg2Rad;
                Vector3 way = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)), side = Vector3.Cross(way, Vector3.up);
                float crowd = Mathf.Max(0, wide + 2.2f - distance * Mathf.Min(Mathf.Abs(way.x), Mathf.Abs(way.z))) * 15;
                foreach (Prop p in game.Props) if (p.Present && Inside(p.X, p.Z, p.Size * 0.5f)) crowd += p.Size * p.Size;
                foreach (Brazier b in game.Braziers) if (Inside(b.X, b.Z, b.Radius * 1.2f)) crowd += 80;
                // The sign with the rules would also be read from further away.
                if (Inside(3.9f, -4.6f, 3.5f)) crowd += 40;
                if (crowd < least) { least = crowd; best = way; }

                bool Inside(float x, float z, float radius)
                {
                    float right = side.x * x + side.z * z, ahead = way.x * x + way.z * z - distance;
                    return Mathf.Abs(right) < wide + radius && ahead > -back - radius && ahead < front + radius;
                }
            }
            return best;
        }

        /// <summary>Stops drawing the props on a stage, up to a size, and the furniture and the ball if they are in the way.</summary>
        public void Veil(Vector3 across, Vector3 away, float distance, float wide, float back, float front, float biggest)
        {
            if (village == null) village = FindAnyObjectByType<WorldView>();
            for (int i = 0; i < game.Props.Length; i++)
            {
                Prop p = game.Props[i];
                if (p.Size <= biggest && Inside(p.X, p.Z, p.Size * 0.5f)) Hide(village.PropView(i));
            }
            if (biggest < 100) return;
            foreach (Stand s in stands) if (Inside(s.At.x, s.At.y, s.Radius)) Hide(s.Thing);
            if (Now.HasBall && Inside(Now.Ball.x, Now.Ball.y, Now.Diameter * 0.5f + 1)) Hide(village.Ball.transform);

            bool Inside(float x, float z, float radius)
            {
                float right = across.x * x + across.z * z, ahead = away.x * x + away.z * z - distance;
                return Mathf.Abs(right) < wide + radius && ahead > -back - radius && ahead < front + radius;
            }
            void Hide(Transform t) { foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true)) { r.forceRenderingOff = true; veiled.Add(r); } }
        }

        public void Unveil()
        {
            foreach (Renderer r in veiled) r.forceRenderingOff = false;
            veiled.Clear();
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
        /// <summary>What a scene has left behind. Empty is right.</summary>
        public string DebugLeftovers()
        {
            string wrong = "";
            if (Acting) wrong += " still acting;";
            if (veiled.Count > 0) wrong += " props hidden;";
            for (int i = 0; i < crew.Count; i++)
            {
                Gnome g = crew[i];
                if (g.Gone == i < hired) wrong += " gnome " + i + (g.Gone ? " missing;" : " too many;");
                if (!g.Gone && g.Acting || g.OffDuty) wrong += " gnome " + i + " on stage;";
                if (!g.Gone && g.Body.Hat != GnomeBody.HatState.On) wrong += " gnome " + i + " without a hat;";
                if (!g.Gone && g.Body.Root.position.y > 0.5f) wrong += " gnome " + i + " in the air;";
            }
            foreach (GnomeScene s in scenes) if (s.DebugOpen) wrong += " " + s.GetType().Name + " open;";
            return wrong;
        }
#endif
    }

    public partial class Gnome
    {
        GnomeScene stage;
        Vector2 stride;
        /// <summary>Height of the thing this gnome stands on, in a scene.</summary>
        float perch;
        /// <summary>Others fall through this one: it only plays a trick.</summary>
        public bool Ghost { get; private set; }
        /// <summary>Follows the rules of a scene instead of those of the yard.</summary>
        public bool OffDuty { get { return stage != null; } }

        /// <summary>Takes a part in a scene. Props and hats of the scene are its own business.</summary>
        void Perform(GnomeScene scene, Vector2 at, float yaw, float height, IEnumerator act)
        {
            stage = scene;
            perch = height;
            stride = Vector2.zero;
            Ghost = false;
            // A lost hat does not stand on the same crate.
            Body.Ground = p => (p - Body.At).sqrMagnitude < 0.12f ? perch : 0;
            Body.Flight.Collide = r => scene.Collide(r, this);
            Reset(at, yaw);
            Do(act, OnStage);
        }

        public void LeaveStage()
        {
            if (stage == null) return;
            stage = null;
            Ghost = false;
            after = null;
            Body.Ground = yard.Floor;
            Body.Flight.Collide = r => yard.Collide(r, this);
            Body.WearHat();
        }

        // ---- Building blocks for the stage ----

        /// <summary>Walks in a straight line. The stage is clear, so nothing has to be steered around.</summary>
        void Stride(Vector2 speed)
        {
            stride = Vector2.Lerp(stride, speed, Kit.Damp(9, dt));
            // Move is about to brake by this much.
            Body.Velocity = stride * Mathf.Exp((Body.Grounded ? 8 : 1.5f) * dt);
        }

        IEnumerator March(Vector2 to, float pace, float near = 0.05f)
        {
            float most = 2 + (to - At).magnitude / pace * 2;
            for (float t = 0; t < most; t += dt)
            {
                Vector2 way = to - At;
                float left = way.magnitude;
                if (left < near) break;
                Stride(way / left * Mathf.Min(pace, 0.12f + left * 4));
                yield return null;
            }
        }

        void Watch(Gnome who) { Look(who.Body.Head.position); }

        void Applaud(float energy)
        {
            float clap = Mathf.Abs(Mathf.Sin(clock * (10 + seed % 3)));
            Body.Target.Left = V(-0.03f - clap * 0.1f, 0.27f + energy * 0.08f, 0.27f);
            Body.Target.Right = V(0.03f + clap * 0.1f, 0.27f + energy * 0.08f, 0.27f);
            Body.Target.Stiff = 1.7f;
            Body.Target.Swing = 0;
            Body.Target.Hip.y += clap * 0.012f;
            Body.Target.Lid = 0.5f;
            Body.Target.Brow = 0.02f;
            Body.Target.BrowTilt = 12;
            Body.Target.Head.z += Wave(7) * 6;
            if (Body.Grounded && Chance < dt * 1.6f * energy) Body.Jump(Between(1.2f, 1.9f));
        }

        /// <summary>Flat on the back, limbs all over the place.</summary>
        void Lying(float yawn = 0)
        {
            Body.Target.Loose = true;
            Body.Target.Lie = -90;
            Body.Target.Lean = Body.Target.Hip = Vector3.zero;
            Body.Target.Left = V(-0.38f, 0.38f, 0.02f); Body.Target.Right = V(0.38f, 0.38f, 0.02f);
            Body.Target.FootLeft = V(-0.17f, 0.04f, 0.06f); Body.Target.FootRight = V(0.17f, 0.04f, 0.06f);
            Body.Target.Head = V(-6, yawn, 0);
        }

        /// <summary>Eyebrows up, eyes wide.</summary>
        void Amazed() { Body.Target.Lid = 1.42f; Body.Target.Brow = 0.026f; Body.Target.BrowTilt = 14; }

        // ---- Team building ----

        /// <summary>The one with blind faith.</summary>
        public void Trust(TeamBuilding s, Vector2 at, float yaw) { Perform(s, at, yaw, TeamBuilding.Top, Trusting(s)); }

        IEnumerator Trusting(TeamBuilding s)
        {
            Vector2 ahead = -s.Right;
            float since = 0;
            while (s.Now < TeamBuilding.Beat.Tips)
            {
                face = At + ahead;
                if (s.Now < TeamBuilding.Beat.Ready)
                {
                    if (Mathf.Sin(clock * 2.2f) > 0) Watch(s.Boss);
                    Body.Target.Left = V(-0.12f, 0.1f, 0.2f); Body.Target.Right = V(0.12f, 0.1f, 0.2f);
                }
                else
                {
                    since += dt;
                    float back = Kit.Smooth(since / 0.25f) * (1 - Kit.Smooth((since - 1.15f) / 0.3f)), nod = Mathf.Sin(since * 13) * back;
                    Crossed(Kit.Smooth((since - 1.3f) / 0.3f));
                    // One look over the shoulder. They all have their arms out. How nice.
                    Body.Target.Lean.y = 34 * back;
                    Body.Target.Head = V(nod * 8, 66 * back, 0);
                    Body.Gaze = new Vector2(100 * back, 10 * back);
                    Body.Target.Lid = since < 1.4f ? 1.1f : 0;
                    Body.Target.Hip.y = since > 1.4f ? 0.022f : 0;
                }
                yield return null;
            }
            // Slowly, like a tree that was told it would be caught.
            yield return For(TeamBuilding.TipSeconds, t => { Plank(); Body.Target.Lie = -34 * Kit.In(t) - 3 * t; });
            perch = 0;
            // Nobody touches him on the way, and he always ends up on his back: everything after this depends on it.
            Body.Flight.Collide = null;
            Body.Throw(s.Across * 0.85f + Vector3.up * 0.25f, Vector3.Cross(Vector3.up, s.Across) * 2.75f);
            while (Body.Flight.Centre.y > 0.4f && !Body.Flight.Still) { Plank(); Body.Target.Lie = 0; yield return null; }
            s.Hit();
            Body.LoseHat(s.Across * 0.5f + Vector3.up * 4.2f);
            Body.Settle();
            Body.Kick(Vector3.zero, V(-260, 0, 0), -3.4f);
            // Slides round, so that his face and the arm to come can be seen.
            Vector2 from = At, rests = s.Mark(-0.62f, 0.2f);
            ahead = -(s.Right * 0.5f + s.Front * 0.85f);
            yield return For(0.55f, t =>
            {
                // Two bounces, the second one only a memory.
                perch = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2)) * 0.17f * (1 - t) * (1 - t);
                Body.At = Vector2.Lerp(from, rests, Kit.Out(t));
                face = At + ahead;
                Lying();
                Body.Target.Lid = 0;
                Body.Target.Stiff = 1.5f;
            });
            perch = 0;
            float up = 0, twitch = 0;
            while (true)
            {
                face = At + ahead;
                Lying();
                twitch += dt;
                Body.Target.Lid = 1.4f;
                Body.Gaze = Vector2.zero;
                if (twitch > 0.9f && twitch < 1.15f) Body.Target.FootLeft.x -= Mathf.Sin(twitch * 80) * 0.03f;
                if (s.Now >= TeamBuilding.Beat.Thumb)
                {
                    up += dt;
                    Body.Target.Stiff = 0.8f;
                    Body.Target.Right = Vector3.Lerp(V(0.38f, 0.38f, 0.02f), V(0.2f + Mathf.Sin(up * 9) * 0.012f, 0.33f, 0.37f), Kit.Smooth(up / 0.5f));
                    Body.Target.Lid = 0.95f; Body.Target.Brow = 0.014f;
                }
                yield return null;
            }

            void Crossed(float k)
            {
                Body.Target.Left = Vector3.Lerp(V(-0.2f, 0, 0.06f), V(0.075f, 0.24f, 0.2f), k);
                Body.Target.Right = Vector3.Lerp(V(0.2f, 0, 0.06f), V(-0.075f, 0.21f, 0.23f), k);
            }
            void Plank()
            {
                face = At + ahead;
                Crossed(1);
                Body.Target.Loose = true;
                Body.Target.Lean = Body.Target.Hip = Vector3.zero;
                Body.Target.FootLeft = V(-0.08f, 0.02f, 0.05f); Body.Target.FootRight = V(0.08f, 0.02f, 0.05f);
                Body.Target.Head = V(-10, 0, 0);
                Body.Target.Lid = 0;
                Body.Target.Brow = 0.016f; Body.Target.BrowTilt = 10;
            }
        }

        /// <summary>Colleagues. The first ones are supposed to catch, the others came for the biscuits.</summary>
        public void Attend(TeamBuilding s, int part, Vector2 at, Vector2 post, bool catches, float yaw) { Perform(s, at, yaw, 0, Attending(s, part, post, catches)); if (!catches) Body.Hold(null, GnomeParts.Mug()); }

        IEnumerator Attending(TeamBuilding s, int part, Vector2 post, bool catches)
        {
            float late = 0.05f + part * 0.06f;
            while (s.Now < TeamBuilding.Beat.Ready)
            {
                face = At + s.Front * 0.6f + s.Right * 0.5f;
                Watch(s.Boss);
                if (!catches) Sip();
                yield return null;
            }
            if (catches)
            {
                yield return For(late, null);
                yield return March(post, 2.3f);
                Body.Jump(1.1f);
                while (s.Now < TeamBuilding.Beat.Star)
                {
                    face = At + s.Front;
                    float bounce = Mathf.Abs(Wave(5.5f));
                    Net(bounce);
                    Watch(s.Faller);
                    Body.Target.Head.x += Mathf.Sin(clock * 9 + part) * 5;
                    yield return null;
                }
            }
            else while (s.Now < TeamBuilding.Beat.Star) { face = At + s.Front - s.Right * 0.4f; Watch(s.Faller); Sip(); yield return null; }

            // Something shiny.
            Vector2 aside = s.Right * 0.75f - s.Front * 0.25f;
            yield return For(late, t => { face = At + s.Front; if (catches) Net(0); });
            bool points = part == 2;
            float since = 0;
            while (s.Now < TeamBuilding.Beat.Look)
            {
                since += dt;
                face = At + aside + s.Front * 0.5f;
                Look(s.Shiny);
                Amazed();
                Body.Target.Lean = V(-6, 0, 0);
                float drop = Kit.Smooth(since / 0.35f);
                Body.Target.Left = Vector3.Lerp(V(-0.12f, 0.24f, 0.3f), V(-0.23f, 0, 0.05f), drop);
                Body.Target.Right = Vector3.Lerp(V(0.12f, 0.24f, 0.3f), points ? V(0.2f, 0.5f, 0.2f) : V(0.23f, 0, 0.05f), drop);
                // They felt that. It cannot have been important.
                if (s.SinceThud > 0.03f && s.SinceThud - dt <= 0.03f) Body.Jump(Between(1.1f, 1.5f));
                yield return null;
            }
            yield return For(0.25f + part * 0.17f, t => { face = At + aside + s.Front * 0.5f; Look(s.Shiny); Body.Target.Lid = 1.2f; });
            while (s.Now < TeamBuilding.Beat.Clap)
            {
                face = Vector2.Lerp(At + s.Front, s.Faller.At, 0.7f);
                Look(s.Faller.Body.Head.position);
                Body.Target.Lean = V(9, 0, 0);
                Body.Target.Lid = 1.3f; Body.Target.Brow = 0.012f; Body.Target.BrowTilt = 18;
                if (part % 3 == 1) Body.Target.Right = V(0.1f, 0.36f, 0.17f);
                yield return null;
            }
            yield return For(late, t => { face = s.Faller.At; Look(s.Faller.Body.Head.position); });
            Body.Hold(null, null);
            while (true) { face = At + s.Front + (s.Faller.At - At) * 0.3f; Applaud(1); yield return null; }

            void Net(float bounce)
            {
                Body.Target.Left = V(-0.15f, 0.2f + bounce * 0.03f, 0.31f); Body.Target.Right = V(0.15f, 0.2f + bounce * 0.03f, 0.31f);
                Body.Target.Lean = V(17, 0, 0);
                Body.Target.Hip = V(0, -0.05f + bounce * 0.02f, -0.05f);
                Body.Target.Swing = 0;
                Body.Target.Lid = 1.15f; Body.Target.BrowTilt = -10;
            }
            void Sip()
            {
                float sip = Kit.Smooth(Mathf.Sin(clock * 0.9f + part) * 4 - 2.6f);
                Body.HoldRight = Quaternion.Euler(-60 * sip, 0, 0);
                Body.Target.Right = Vector3.Lerp(V(0.13f, 0.17f, 0.22f), V(0.05f, 0.36f, 0.24f), sip);
            }
        }

        public void Instruct(TeamBuilding s, Vector2 at, float yaw) { Perform(s, at, yaw, 0, Instructing(s)); Body.Hold(GnomeParts.Clipboard(), GnomeStageProps.Whistle()); }

        IEnumerator Instructing(TeamBuilding s)
        {
            Clipboard();
            yield return For(0.25f, t => { Clipboard(); face = At + s.Front * 0.7f - s.Right; Body.Target.Right = V(0.02f, 0.34f, 0.24f); Body.Target.Lean = V(-10 * t, 0, 0); });
            yard.Play("Servo", Nose, 0.5f, 2.6f, 5);
            yield return For(0.32f, t => { Clipboard(); face = At + s.Front * 0.7f - s.Right; Body.Target.Right = V(0.02f, 0.34f, 0.24f); Body.Target.Lean = V(14, 0, 0); Body.Target.Lid = 0; Body.Target.Head = V(-8, 0, Mathf.Sin(clock * 70) * 3); Body.Target.Scale = V(1.06f, 0.95f, 1.06f); });
            yard.Line(this, "GnomeWork", Lang.F("Trust exercise! {0} falls, you lot catch.", yard.NameOf(s.Faller)), 0.6f, Body.Head.position - s.Across * 1.1f + Vector3.up * 0.42f);
            float since = 0;
            while (s.Now < TeamBuilding.Beat.Star)
            {
                Clipboard();
                since += dt;
                face = At + s.Front * 0.5f - s.Right;
                Watch(s.Faller);
                float wag = since < 1.7f ? 1 : 0;
                Body.Target.Right = V(0.2f, 0.12f + 0.2f * wag, 0.16f + Mathf.Sin(clock * 9) * 0.05f * wag);
                yield return null;
            }
            while (s.Now < TeamBuilding.Beat.Look) { Clipboard(); face = At + s.Right * 0.7f + s.Front * 0.3f; Look(s.Shiny); Amazed(); yield return null; }
            Body.Hold(null, null);
            while (true)
            {
                face = s.Now < TeamBuilding.Beat.Tick ? s.Faller.At : At + s.Front * 0.8f - s.Right * 0.6f;
                Look(s.Sheet.position);
                Body.Target.Left = Reach(s.Sheet.TransformPoint(-0.17f, -0.1f, 0.02f));
                Body.Target.Right = Reach(s.Pencil.position);
                Body.Target.Stiff = 2;
                Body.Target.Lid = 0.75f;
                Body.Target.Brow = 0.01f;
                yield return null;
            }

            void Clipboard() { Body.Target.Left = V(-0.1f, 0.13f, 0.21f); Body.HoldLeft = Quaternion.Euler(-32, 22, 8); Body.HoldRight = Quaternion.Euler(-10, 180, 0); Body.Target.Swing = 0.3f; }
        }
    }

    /// <summary>Contract level 5: a trust fall. Everybody is ready to catch, until something shiny goes by.</summary>
    public class TeamBuilding : GnomeScene
    {
        public enum Beat { Briefing, Ready, Tips, Star, Look, Thumb, Clap, Tick }

        /// <summary>Height of the crate, and how long the fall takes to make up its mind.</summary>
        public const float Top = 0.82f, TipSeconds = 1.15f;

        public Beat Now { get; private set; }
        public Gnome Faller { get; private set; }
        public float SinceThud { get; private set; }
        /// <summary>Where the shooting star is, and later was.</summary>
        public Vector3 Shiny { get; private set; }
        public Transform Sheet { get; private set; }
        public Transform Pencil { get; private set; }

        Transform crate;
        readonly Transform[] boxes = new Transform[3], strokes = new Transform[2];
        Light lamp;
        float streak, trail;

        public TeamBuilding(Gnomes yard) : base(yard, "Team building") { }

        public override int Most { get { return 10; } }

        protected override void Build()
        {
            crate = Thing("Podium", GnomeStageProps.Box());
            Sheet = Thing("Report", GnomeStageProps.Report());
            Pencil = Thing("Pencil", GnomeParts.Pencil());
            Write(Sheet, "TEAM BUILDING", new Vector3(0, 0.125f, -0.0055f), 0.0052f);
            string[] rows = { "Caught", "Not caught", "Learned something" };
            for (int i = 0; i < 3; i++)
            {
                float y = 0.05f - i * 0.075f;
                boxes[i] = Kit.Make("Box", GnomeStageProps.Tickbox(), Sheet, new Vector3(-0.108f, y, -0.006f));
                boxes[i].localScale = Vector3.one * 0.034f;
                Write(Sheet, rows[i], new Vector3(-0.08f, y, -0.0055f), 0.0042f, 0, TextAnchor.MiddleLeft);
            }
            for (int i = 0; i < 2; i++) strokes[i] = Kit.Make("Tick", GnomeStageProps.Stroke(), Sheet);
            lamp = Lamp("Key light", new Color(1, 0.74f, 0.46f), 9);
        }

        protected override void Enter()
        {
            Now = Beat.Briefing;
            SinceThud = -1;
            streak = -1;
            TakeStage(10.6f, 4, 2.2f, 6.2f);
            Shiny = Spot(9, 7, -13);
            Put(crate, Spot(-1.75f, 0, 0), Quaternion.LookRotation(away) * Quaternion.Euler(0, 4, 0), Top);
            lamp.transform.position = Spot(1.6f, 3, 3);
            lamp.intensity = 7;
            Faller = null;
            foreach (Gnome g in cast) if (g != Boss && (Faller == null || g.Body.Look.Size > Faller.Body.Look.Size)) Faller = g;
            Boss.Instruct(this, Mark(2.5f, 0.55f), Towards(-1, 0.6f));
            Faller.Trust(this, Mark(-1.62f, 0), Towards(-1, 0));
            int part = 0;
            foreach (Gnome g in cast)
            {
                if (g == Boss || g == Faller) continue;
                bool catches = part < 5;
                Vector2 post = catches ? Mark(-1.08f + part * 0.53f, -0.52f) : Mark(new[] { -2.95f, 2.55f, -3.5f }[part % 3], new[] { -0.6f, -0.9f, -0.1f }[part % 3]);
                Vector2 at = catches ? post + Right * Random.Range(-0.2f, 0.5f) - Front * Random.Range(0.35f, 0.8f) : post;
                g.Attend(this, part++, at, post, catches, Towards(0, 1));
            }
        }

        protected override void Always()
        {
            if (SinceThud >= 0) SinceThud += dt;
            if (streak < 0 || streak > 1) return;
            streak += dt / 1.3f;
            Shiny = Vector3.Lerp(Spot(1.5f, 8.6f, -14), Spot(8.5f, 5.6f, -13), Kit.Out(streak) * 0.5f + streak * 0.5f);
            trail += dt * 200;
            while (trail > 1) { trail--; glow.Spawn(Shiny + Random.insideUnitSphere * 0.08f, Random.insideUnitSphere * 0.25f - across * 0.8f, Random.Range(0.1f, 0.34f), Random.Range(0.35f, 0.9f), new Color(1, 0.88f, 0.6f, 0.8f)); }
            glow.Spawn(Shiny, Vector3.zero, 0.9f, 0.09f, new Color(1, 0.95f, 0.8f, 1));
        }

        /// <summary>Snow takes everybody.</summary>
        public void Hit()
        {
            SinceThud = 0;
            shake = 0.28f;
            Vector3 at = Faller.Body.Flight.Centre;
            at.y = 0.1f;
            yard.Play("Thud", at, 1, 0.7f, 8);
            yard.Play("Slam", at, 0.35f, 1.3f, 8);
            for (int i = 0; i < 22; i++) { Vector3 way = Quaternion.Euler(0, i * 16.4f, 0) * Vector3.forward; yard.Puff(2, at + way * 0.35f, 0.1f, way * 2.4f + Vector3.up * 1.3f, 0.6f, 0.36f, 1); }
        }

        protected override IEnumerator Run()
        {
            // 1. The rules of the game.
            bool said = false;
            Gnome speaker = cast.Find(g => g != Boss && g != Faller);
            yield return Take(2.8f, t =>
            {
                if (t > 0.4f) Now = Beat.Ready;
                if (t > 0.7f && !said) { said = true; yard.Line(speaker, "GnomeSalute", Lang.F("We got you, {0}!", yard.NameOf(Faller))); }
                Shot(Spot(0.75f - t * 0.35f, 1.2f, 5.5f - t * 0.5f), Spot(0.05f, 0.72f, 0), 45);
            });
            // 2. Faith.
            yield return Take(2.25f, t =>
            {
                if (t > 0.3f && said) { said = false; yard.Line(Faller, "GnomeIdle", "I trust you idiots with my life."); }
                Shot(Spot(-3.0f + t * 0.12f, 0.7f, 2.75f - t * 0.15f), Spot(-1.4f, 1.32f, -0.1f), 46);
            });
            // 3. Physics.
            Now = Beat.Tips;
            yield return Take(0.55f, t => Side(t * 0.55f));
            Now = Beat.Star;
            streak = 0;
            yard.Play("Chime", Spot(3, 3, -2), 0.35f, 1.4f, 12);
            yard.Line(cast.FindAll(g => g != Boss && g != Faller)[2], "GnomeCheer", "Ooh! Shooting star!");
            float held = 0.55f;
            while (SinceThud < 0 && held < 4) { held += dt; Side(held); yield return null; }
            yield return Take(1.25f, t => Side(held + t * 1.25f));
            // 4. Silence.
            Now = Beat.Look;
            yield return Take(1.4f, t => Above(t * 0.6f));
            Now = Beat.Thumb;
            yield return Take(1.05f, t => Above(0.6f + t * 0.4f));
            // 5. A complete success.
            yard.Line(Faller, "GnomeIdle", "...Nailed it.");
            yield return Take(2.1f, t =>
            {
                if (t > 0.35f && Now < Beat.Clap) { Now = Beat.Clap; yard.Play("GnomeCheer", Spot(0, 1, 0), 0.6f, 1, 8); }
                if (Now < Beat.Clap) { Shot(Spot(1.15f - t * 0.25f, 0.62f, 3.5f), Spot(-0.2f, 0.62f, -0.2f), 47); return; }
                if (Random.value < dt * 26) yard.Play("Pop", Spot(Random.Range(-2f, 2), 0.7f, -0.4f), 0.13f, Random.Range(0.9f, 1.4f), 6, 0.02f);
                Shot(Spot(1.15f - t * 0.25f, 0.62f, 3.5f), Spot(-0.2f, 0.62f, -0.2f), 47);
            });
            // 6. For the file.
            Now = Beat.Tick;
            Boss.Body.Hold(null, null);
            float asked = 0;
            yield return Take(2.4f, t =>
            {
                float was = asked;
                asked = t * 2.4f;
                Form(asked);
                if (was < 1.15f && asked >= 1.15f) yard.Play("Paper", Sheet.position, 0.6f, 1.5f, 4);
                if (was < 1.3f && asked >= 1.3f) yard.Line(Boss, "GnomeWork", "Excellent. Same time next week.");
            });

            void Side(float t) { Shot(Spot(-0.15f - t * 0.06f, 0.82f, 4.35f - t * 0.1f), Spot(-0.35f, 0.88f, 0), 45); }
            void Above(float t) { Vector3 at = Faller.Body.Root.position; Shot(at + across * (0.75f - t * 0.2f) + Vector3.up * (1.12f - t * 0.1f) + away * (2.15f - t * 0.25f), at + across * 0.25f + Vector3.up * 0.34f - away * 0.2f, 44); }
        }

        /// <summary>The boss's view of the evening: the pencil hesitates over the first box, and then makes the best of it.</summary>
        void Form(float t)
        {
            Transform b = Boss.Body.Root;
            Vector3 eye = b.TransformPoint(-0.4f, 0.98f, 0.06f), at = b.TransformPoint(0.02f, 0.5f, 0.42f);
            Put(Sheet, at + Vector3.up * Mathf.Sin(t * 2) * 0.003f, Quaternion.LookRotation(at - eye, Vector3.up));
            Vector3 first = new Vector3(-0.1f, 0.055f, 0), second = new Vector3(-0.112f, -0.026f, 0), low = new Vector3(-0.1f, -0.04f, 0), end = new Vector3(-0.064f, 0.008f, 0), tip;
            if (t < 0.65f) tip = first + new Vector3(Mathf.Sin(t * 11) * 0.006f, Mathf.Cos(t * 9) * 0.005f, -0.022f);
            else if (t < 1) tip = Vector3.Lerp(first, second, Kit.Smooth((t - 0.65f) / 0.35f)) + Vector3.back * 0.022f;
            else if (t < 1.1f) tip = Vector3.Lerp(second, low, (t - 1) / 0.1f);
            else if (t < 1.28f) tip = Vector3.Lerp(low, end, Kit.Smooth((t - 1.1f) / 0.18f));
            else tip = Vector3.Lerp(end, new Vector3(0.02f, 0.03f, -0.06f), Kit.Smooth((t - 1.35f) / 0.4f));
            tip.z -= 0.008f;
            Pencil.gameObject.SetActive(true);
            Pencil.SetParent(Sheet, false);
            // The point of the pencil is 0.075 below its middle.
            Quaternion q = Quaternion.Euler(-52, 0, -34);
            Pencil.localRotation = q;
            Pencil.localScale = Vector3.one * 1.5f;
            Pencil.localPosition = tip + q * Vector3.up * 0.1125f;
            Draw(strokes[0], second, low, (t - 1) / 0.1f);
            Draw(strokes[1], low, end, (t - 1.1f) / 0.18f);
            Shot(eye, at + Vector3.up * 0.01f, 36 - Kit.Smooth(t / 2.4f) * 3);

            void Draw(Transform s, Vector3 from, Vector3 to, float share)
            {
                share = Mathf.Clamp01(share);
                s.gameObject.SetActive(share > 0);
                s.localPosition = from + Vector3.back * 0.008f;
                s.localRotation = Quaternion.FromToRotation(Vector3.right, to - from);
                s.localScale = new Vector3((to - from).magnitude * share, 0.055f, 0.03f);
            }
        }
    }

    /// <summary>Contract level 10: somebody is promoted. The helmet is made of gold and far too big, and so is the voice.</summary>
    public class Promotion : GnomeScene
    {
        public enum Beat { Roll, Called, Crowned, Order, Silence, Dark, March, Crash, Heir }

        public Beat Now { get; private set; }
        public Gnome Hero { get; private set; }
        public Transform Helmet { get; private set; }
        /// <summary>Seconds since the stack of gifts was hit.</summary>
        public float SinceCrash { get; private set; }
        /// <summary>Where the gifts are stacked, seen from the middle of the stage.</summary>
        public const float StackAt = -2.55f;

        Transform crate, cushion, drum;
        readonly Transform[] gifts = new Transform[7];
        readonly Rigid[] boxes = new Rigid[7];
        readonly float[] half = new float[7];
        readonly List<Gnome> crowd = new List<Gnome>();
        Light lamp;
        float rolling, slid;
        Vector3 helmetFrom;
        Quaternion helmetTurn;

        public Promotion(Gnomes yard) : base(yard, "Promotion") { }

        public override int Least { get { return 8; } }
        public override int Most { get { return 13; } }

        protected override void Build()
        {
            crate = Thing("Podium", GnomeStageProps.Box());
            cushion = Thing("Cushion", GnomeStageProps.Cushion());
            Helmet = Thing("Golden helmet", GnomeStageProps.GoldenHelmet());
            drum = Thing("Drum", GnomeStageProps.Drum());
            for (int i = 0; i < gifts.Length; i++)
            {
                gifts[i] = Thing("Gift", GnomeParts.Gift(i / 3));
                Vector3 h = GnomeParts.Gift(i / 3).bounds.extents;
                half[i] = h.y;
                var corners = new Vector3[8];
                for (int k = 0; k < 8; k++) corners[k] = new Vector3((k & 1) == 0 ? -h.x : h.x, (k & 2) == 0 ? -h.y : h.y, (k & 4) == 0 ? -h.z : h.z);
                boxes[i] = new Rigid(corners, h.magnitude * 0.62f, 0.25f, 0.6f) { Ground = yard.Floor };
                boxes[i].Bumped = (at, speed) => { yard.Play("Wood", at, Mathf.Clamp01(speed * 0.09f), 1.5f, 5); yard.Puff(4, at, 0.1f, Vector3.up * 0.5f, 0.7f, 0.18f, 0.6f); };
            }
            lamp = Lamp("Limelight", new Color(1, 0.8f, 0.5f), 8);
        }

        protected override void Enter()
        {
            Now = Beat.Roll;
            rolling = slid = 0;
            SinceCrash = -1;
            TakeStage(10.6f, 4.8f, 2.2f, 6);
            Quaternion front = Quaternion.LookRotation(away);
            Put(crate, Spot(0, 0, -0.6f), front, 0.55f);
            Put(cushion, Spot(0, 0.55f, -0.6f), front, 0.75f);
            Put(Helmet, Spot(0, 0.655f, -0.6f), front * Quaternion.Euler(0, -24, 0));
            float high = 0;
            for (int i = 0; i < gifts.Length; i++)
            {
                Put(gifts[i], Spot(StackAt + Mathf.Sin(i * 2.6f) * 0.03f, high, 0.3f), front * Quaternion.Euler(0, i * 37 % 26 - 13, 0));
                high += half[i] * 2;
            }
            lamp.transform.position = Spot(0.6f, 2.7f, 1.6f);
            lamp.intensity = 9;
            crowd.Clear();
            Hero = null;
            Boss.Preside(this, Mark(-0.75f, -0.45f), Towards(0.25f, 1));
            Gnome drummer = null;
            int fallen = 0;
            foreach (Gnome g in cast)
            {
                if (g == Boss || g == Smallest) continue;
                if (Hero == null) { Hero = g; continue; }
                if (drummer == null) { drummer = g; continue; }
                if (fallen < 3) { g.Topple(this, 0.2f + fallen * 0.19f, Mark(StackAt - 0.62f - fallen * 0.5f, 0.32f), Towards(0.5f, 0.9f)); fallen++; continue; }
                crowd.Add(g);
            }
            // The smallest stands in front, or nobody would know that he is there.
            crowd.Insert(Mathf.Min(1, crowd.Count), Smallest);
            for (int i = 0; i < crowd.Count; i++) crowd[i].Witness(this, i, Mark(1.4f + i * 0.5f, i == 1 ? -0.1f : -0.5f - 0.35f * (i % 2)), Towards(-0.55f, 1));
            Hero.Promote(this, Mark(0.88f, -0.6f), Towards(-0.3f, 1));
            drummer.Drum(this, Mark(-1.5f, -0.75f), Towards(0.3f, 1));
            Give(drum, drummer.Body.Trunk, new Vector3(0, 0.1f, 0.32f), Quaternion.Euler(14, 0, 0));
        }

        protected override void Always()
        {
            if (SinceCrash >= 0)
            {
                SinceCrash += dt;
                for (int i = 0; i < gifts.Length; i++) { boxes[i].Tick(dt); gifts[i].SetPositionAndRotation(boxes[i].Centre - boxes[i].Turn * Vector3.up * half[i], boxes[i].Turn); }
            }
            if (Now == Beat.Roll)
            {
                rolling -= dt;
                if (rolling < 0) { rolling = 0.06f; yard.Play("Thud", Spot(-1.5f, 0.6f, -0.4f), Random.Range(0.14f, 0.26f), Random.Range(1.9f, 2.1f), 5, 0.01f); }
            }
            if (Now < Beat.Order && Random.value < dt * 7) glow.Spawn(Helmet.position + Vector3.up * 0.12f + Random.insideUnitSphere * 0.24f, Vector3.zero, Random.Range(0.05f, 0.14f), 0.45f, new Color(1, 0.86f, 0.5f, 0.9f));
            if (Now == Beat.Dark && slid < 1)
            {
                // First a warning, then gravity.
                float before = slid;
                slid += dt / 0.75f;
                float k = Kit.In(Mathf.Clamp01((slid - 0.35f) / 0.65f)), warn = Mathf.Sin(Mathf.Clamp01(slid / 0.35f) * Mathf.PI) * 5;
                Helmet.localPosition = Vector3.Lerp(new Vector3(0, 0.125f, -0.01f), new Vector3(0, 0.05f, 0.022f), k);
                Helmet.localRotation = Quaternion.Euler(-7 + warn + 17 * k, 0, 0);
                if (before < 1 && slid >= 1) { yard.Play("Metal", Helmet.position, 0.6f, 1.2f, 5); Hero.Bonk(1.6f); }
            }
        }

        /// <summary>The helmet comes down on a head.</summary>
        void Crown(Gnome who, float deep, float tilt)
        {
            Give(Helmet, who.Body.Head, new Vector3(0, deep, -0.01f), Quaternion.Euler(tilt, 0, 0));
            who.Bonk(3.4f);
            shake = 0.12f;
            yard.Play("Metal", Helmet.position, 0.9f, 0.9f, 6);
            yard.Puff(10, who.Body.Root.position + Vector3.up * 0.05f, 0.2f, Vector3.up * 0.4f, 1.1f, 0.2f, 0.7f);
        }

        /// <summary>The hero has found the gifts.</summary>
        public void Crash()
        {
            SinceCrash = 0;
            shake = 0.25f;
            Now = Beat.Crash;
            for (int i = 0; i < gifts.Length; i++)
                boxes[i].Throw(gifts[i].position + gifts[i].up * half[i], gifts[i].rotation, -across * (0.7f + i * 0.42f) + away * Random.Range(-0.25f, 0.45f) + Vector3.up * (0.3f + 0.12f * i), Vector3.Cross(Vector3.up, -across) * (1.4f + 0.5f * i) + Random.insideUnitSphere);
            Helmet.SetParent(root, true);
            helmetFrom = Helmet.position;
            helmetTurn = Helmet.rotation;
            Vector3 at = Spot(StackAt, 0.6f, 0.3f);
            yard.Play("Slam", at, 0.7f, 1.1f, 7);
            yard.Play("Rattle", at, 0.5f, 1, 7);
            yard.Puff(20, at, 0.4f, -across * 1.2f + Vector3.up, 1.4f, 0.3f, 0.9f);
        }

        protected override IEnumerator Run()
        {
            float at = 0, was;
            // 1. The golden helmet, and a very long drum roll.
            yield return Take(2.4f, t =>
            {
                was = at; at = t;
                if (was < 0.3f && t >= 0.3f) yard.Line(Boss, "GnomeWork", "And the new Senior Gnome is...");
                float k = Kit.Smooth(t * 1.15f - 0.1f);
                Shot(Vector3.Lerp(Spot(0.42f, 0.95f, 0.75f), Spot(0.35f, 1.2f, 4.0f), k), Vector3.Lerp(Spot(0, 0.77f, -0.6f), Spot(0.05f, 0.82f, -0.4f), k), 42);
            });
            // 2. An honour.
            Now = Beat.Called;
            yard.Play("Thud", Spot(-1.5f, 0.6f, -0.4f), 0.7f, 1.3f, 6);
            yard.Line(Boss, "GnomeWork", Lang.F("{0}!", yard.NameOf(Hero)));
            Vector3 cradle = Helmet.position;
            yield return Take(2.35f, t =>
            {
                float s = t * 2.35f, lift = Kit.Smooth((s - 0.75f) / 0.5f), over = Kit.Smooth((s - 1.15f) / 0.5f), drop = Kit.In((s - 1.95f) / 0.3f);
                Vector3 head = Hero.Body.Head.TransformPoint(0, 0.125f, -0.01f), high = Vector3.Lerp(cradle + Vector3.up * 0.55f, head + Vector3.up * 0.42f, over);
                Helmet.SetPositionAndRotation(Vector3.Lerp(Vector3.Lerp(cradle, high, lift), head, drop), Quaternion.Slerp(Quaternion.LookRotation(away) * Quaternion.Euler(0, -24, 0), Hero.Body.Head.rotation, over));
                Shot(Spot(0.35f - t * 0.1f, 1.2f - t * 0.1f, 4.0f - t * 0.5f), Spot(0.05f, 0.84f, -0.2f), 42);
            });
            Now = Beat.Crowned;
            Crown(Hero, 0.125f, -7);
            yard.Play("Gong", Hero.Body.Head.position, 0.25f, 1.6f, 6);
            yield return Take(0.6f, t => Shot(Spot(0.25f, 1.1f, 3.5f - t * 0.1f), Spot(0.05f, 0.84f, -0.2f), 42));
            // 3. Power.
            Now = Beat.Order;
            at = 0;
            yield return Take(2, t =>
            {
                was = at; at = t;
                if (was < 0.26f && t >= 0.26f) yard.Line(Hero, "GnomeSalute", "Right, you lot! Fall in!", 0.8f);
                Vector3 h = Hero.Body.Root.position;
                Shot(h + away * (1.9f - t * 0.25f) + across * (0.55f - t * 0.1f) + Vector3.up * 0.25f, h + Vector3.up * (0.78f + t * 0.05f), 46);
            });
            // 4. The effect of power.
            Now = Beat.Silence;
            at = 0;
            Gnome speaker = crowd[Mathf.Min(2, crowd.Count - 1)];
            yield return Take(2, t =>
            {
                was = at; at = t;
                if (was < 0.62f && t >= 0.62f) yard.Line(speaker, "GnomeIdle", "Nah.");
                Shot(Spot(1.2f + t * 0.25f, 0.72f, 2.5f), Spot(2.05f + t * 0.12f, 0.58f, -0.45f), 45);
            });
            // 5. The weight of power.
            Now = Beat.Dark;
            at = 0;
            yield return Take(1.8f, t =>
            {
                was = at; at = t;
                if (was < 0.5f && t >= 0.5f) yard.Line(Hero, "GnomeHit", "Who turned off the damn lights?");
                Vector3 h = Hero.Body.Root.position;
                Shot(h + away * 1.75f - across * 0.35f + Vector3.up * 0.82f, h + Vector3.up * 0.84f, 38);
            });
            // 6. Forward.
            Now = Beat.March;
            float held = 0;
            while (SinceCrash < 1 && held < 5)
            {
                held += dt;
                Shot(Spot(-1.35f - Mathf.Min(0.7f, held * 0.35f), 0.95f, 4.5f), Spot(-1.35f - Mathf.Min(0.9f, held * 0.5f), 0.68f, 0.1f), 50);
                if (SinceCrash >= 0) Fly(SinceCrash / 1.35f);
                yield return null;
            }
            // 7. The succession.
            while (SinceCrash < 1.35f) { Fly(SinceCrash / 1.35f); Heir(0); yield return null; }
            Now = Beat.Heir;
            Smallest.Body.LoseHat(across * 1.4f + Vector3.up * 3);
            Crown(Smallest, 0.045f, 4);
            at = 0;
            bool sighed = false;
            yield return Take(3.1f, t =>
            {
                was = at; at = t;
                float up = Kit.OutBack((t - 0.2f) / 0.1f, 2);
                if (t > 0.2f) { Helmet.localPosition = Vector3.Lerp(new Vector3(0, 0.045f, -0.01f), new Vector3(0, 0.135f, -0.02f), up); Helmet.localRotation = Quaternion.Euler(Mathf.LerpUnclamped(4, -13, up), 0, 0); }
                if (was < 0.36f && t >= 0.36f) yard.Line(Smallest, "GnomeSalute", "RIGHT, YOU LOT!", 0.9f);
                if (t >= 0.68f && !sighed) { sighed = true; yard.Line(crowd[0], "GnomeIdle", "Oh, for fuck's sake."); }
                Heir(t);
            });

            void Heir(float t) { Shot(Spot(1.55f + t * 0.1f, 0.55f, 2.15f - t * 0.25f), Spot(1.78f, 0.66f, -0.2f), 47); }
            void Fly(float t)
            {
                Vector3 to = Smallest.Body.Head.TransformPoint(0, 0.045f, -0.01f);
                t = Mathf.Clamp01(t);
                Helmet.SetPositionAndRotation(Vector3.Lerp(helmetFrom, to, t) + Vector3.up * (t * (1 - t) * 11), Quaternion.Slerp(helmetTurn, Smallest.Body.Head.rotation, t) * Quaternion.Euler(720 * (1 - t), 0, 0));
            }
        }
    }

    public partial class Gnome
    {
        /// <summary>Something heavy lands on the head.</summary>
        public void Bonk(float hard) { Body.Kick(Vector3.zero, V(120 * hard, 0, 0), -hard); }

        public void Preside(Promotion s, Vector2 at, float yaw) { Perform(s, at, yaw, 0, Presiding(s)); Body.Hold(GnomeParts.Clipboard(), null); }

        IEnumerator Presiding(Promotion s)
        {
            while (s.Now == Promotion.Beat.Roll)
            {
                Body.Target.Left = V(-0.06f, 0.17f, 0.22f);
                Body.HoldLeft = Quaternion.Euler(-32, 22, 8);
                Body.Target.Right = V(0.26f + Wave(3) * 0.02f, 0.38f, 0.12f);
                Body.Target.Lean = V(-7, 0, 0);
                Body.Target.Head = V(Wave(1.4f) > 0.2f ? 20 : -6, Wave(1.1f) * 22, 0);
                yield return null;
            }
            Body.Hold(null, null);
            Vector2 post = s.Mark(-0.5f, -0.05f);
            yield return For(0.6f, t => { Watch(s.Hero); Body.Target.Right = V(0.22f, 0.36f, 0.2f); });
            for (float t = 0; s.Now == Promotion.Beat.Called; t += dt)
            {
                // Carries it over with both hands, as if it could go off.
                if (t > 0.35f && (post - At).magnitude > 0.05f) Stride((post - At) * 3);
                face = Vector2.Lerp(At + s.Front, s.Hero.At, 0.8f);
                Vector3 h = s.Helmet.position;
                Body.Target.Left = Reach(h - s.Across * 0.18f); Body.Target.Right = Reach(h + s.Across * 0.18f);
                Look(h);
                Body.Target.Stiff = 2;
                yield return null;
            }
            while (s.Now < Promotion.Beat.Order) { Applaud(0.4f); face = s.Hero.At; yield return null; }
            // Out of the light. It is not his any more.
            yield return March(s.Mark(-1.05f, -0.4f), 1.6f);
            while (true)
            {
                face = At + s.Front;
                if (s.Now >= Promotion.Beat.Crash && s.Now < Promotion.Beat.Heir) { Amazed(); face = At - s.Right; Body.Target.Left = V(-0.1f, 0.4f, 0.15f); Body.Target.Right = V(0.1f, 0.4f, 0.15f); }
                else Watch(s.Hero);
                yield return null;
            }
        }

        public void Drum(Promotion s, Vector2 at, float yaw) { Perform(s, at, yaw, 0, Drumming(s)); Body.Hold(GnomeStageProps.Drumstick(), GnomeStageProps.Drumstick()); }

        IEnumerator Drumming(Promotion s)
        {
            float still = 0;
            while (true)
            {
                bool rolls = s.Now == Promotion.Beat.Roll;
                still = rolls ? 0 : still + dt;
                float a = clock * 46, l = rolls ? Mathf.Max(0, Mathf.Sin(a)) : 0, r = rolls ? Mathf.Max(0, -Mathf.Sin(a)) : still < 0.16f ? 2.4f * (1 - still / 0.16f) : 0;
                Body.Target.Stiff = 4;
                Body.Target.Swing = 0;
                Body.Target.Left = V(-0.15f, 0.2f + l * 0.05f, 0.23f); Body.Target.Right = V(0.15f, 0.2f + r * 0.05f, 0.23f);
                Body.HoldLeft = Quaternion.Euler(74 - l * 26, 24, 0); Body.HoldRight = Quaternion.Euler(74 - r * 26, -24, 0);
                Body.Target.Lean = V(rolls ? 10 : -4, 0, 0);
                Body.Target.Head = V(rolls ? Mathf.Sin(a * 0.25f) * 4 : 0, 0, 0);
                Body.Target.Lid = rolls ? 0.5f : 1;
                if (!rolls && s.Now < Promotion.Beat.March) Watch(s.Hero);
                if (s.Now >= Promotion.Beat.Crash) { Amazed(); Look(s.Spot(Promotion.StackAt, 0.4f, 0.3f)); }
                yield return null;
            }
        }

        /// <summary>Those who are about to be managed.</summary>
        public void Witness(Promotion s, int part, Vector2 at, float yaw) { Perform(s, at, yaw, 0, Witnessing(s, part)); if (part == 0) Body.Hold(null, GnomeParts.Mug()); }

        IEnumerator Witnessing(Promotion s, int part)
        {
            Vector2 way = Body.Heading;
            float silent = 0, heir = 0;
            while (true)
            {
                bool me = this == s.Smallest;
                face = At + way;
                Watch(s.Hero);
                if (part == 0) Body.Target.Right = V(0.13f, 0.17f, 0.22f);
                if (s.Now == Promotion.Beat.Roll) { Body.Target.Lean = V(8, 0, 0); Body.Target.Hip.y = 0.014f; Body.Target.Lid = 1.2f; }
                else if (s.Now <= Promotion.Beat.Crowned) { if (part != 0) Applaud(0.5f); }
                else if (s.Now == Promotion.Beat.Silence)
                {
                    // The full weight of being asked to do something.
                    silent += dt;
                    face = At + s.Front - s.Right * 0.5f;
                    Body.Gaze = new Vector2(-22, 0);
                    Body.Target.Head = V(0, -18, part % 2 == 0 ? 7 : -4);
                    Body.Target.Lid = 0.62f;
                    Body.Target.Brow = -0.004f;
                    if (part == 0) { float sip = Kit.Smooth((silent - 0.35f) / 0.35f) * (1 - Kit.Smooth((silent - 1.1f) / 0.3f)); Body.HoldRight = Quaternion.Euler(-60 * sip, 0, 0); Body.Target.Right = Vector3.Lerp(V(0.13f, 0.17f, 0.22f), V(0.05f, 0.36f, 0.24f), sip); }
                    else if (part == 2) { Body.Target.Left = V(0.06f, 0.16f, 0.21f); Body.Target.Right = V(-0.06f, 0.19f, 0.22f); if (silent > 1.4f) Body.Target.Head.y += Mathf.Sin(silent * 14) * 12; }
                    else if (part == 3) Body.Target.Right = V(0.09f + Mathf.Sin(clock * 14) * 0.012f, 0.3f, 0.19f);
                }
                else if (s.Now >= Promotion.Beat.March && s.Now < Promotion.Beat.Heir) { Look(s.Helmet.position); if (s.Now == Promotion.Beat.Crash) Amazed(); }
                else if (s.Now == Promotion.Beat.Heir)
                {
                    heir += dt;
                    if (me)
                    {
                        face = At + s.Front;
                        Body.Target.Head = Vector3.zero;
                        Body.Gaze = Vector2.zero;
                        if (heir < 0.6f) { Body.Target.Lean = V(0, 0, Mathf.Sin(heir * 12) * 6); Body.Target.Left = V(-0.3f, 0.12f, 0.1f); Body.Target.Right = V(0.3f, 0.12f, 0.1f); }
                        else Command(heir - 0.6f, 1.34f, 1);
                    }
                    else
                    {
                        Watch(s.Smallest);
                        float tired = Kit.Smooth((heir - 1.9f) / 0.4f);
                        Body.Target.Lid = 1.1f - 0.7f * tired;
                        Body.Target.Head.x += 22 * tired;
                        Body.Target.Lean.x += 9 * tired;
                    }
                }
                yield return null;
            }
        }

        /// <summary>Chest out, two sizes bigger, one arm showing others where to go: 1 is the right one, -1 the left.</summary>
        void Command(float since, float size, int side)
        {
            float grown = Kit.Smooth(since / 0.25f), order = Kit.Smooth((since - 0.4f) / 0.12f) * (1 - Kit.Smooth((since - 1.7f) / 0.4f));
            Body.Target.Scale = Vector3.Lerp(Vector3.one, V(size * 0.97f, size * 1.04f, size * 0.97f), grown);
            Body.Target.Lean = V(-13, order * 12 * side, 0);
            Body.Target.Head = V(-4, 0, 0);
            Body.Target.Lid = 1.2f;
            Body.Target.BrowTilt = -20; Body.Target.Brow = 0.004f;
            Body.Target.Stiff = 1.6f;
            Vector3 rest = V(0.21f, 0.03f, 0.06f), shows = Vector3.Lerp(rest, V(0.36f, 0.34f + Mathf.Sin(since * 30) * 0.01f, 0.2f), order);
            Body.Target.Left = Vector3.Scale(side < 0 ? shows : rest, V(-1, 1, 1));
            Body.Target.Right = side < 0 ? rest : shows;
        }

        public void Promote(Promotion s, Vector2 at, float yaw) { Perform(s, at, yaw, 0, Promoted(s)); }

        IEnumerator Promoted(Promotion s)
        {
            while (s.Now == Promotion.Beat.Roll) { face = At + s.Front - s.Right * 0.3f; Watch(s.Boss); Body.Target.Lid = 1.25f; Body.Target.Left = V(-0.06f, 0.22f, 0.22f); Body.Target.Right = V(0.06f, 0.22f, 0.22f); yield return null; }
            Body.Jump(1.6f);
            // Me? Me!
            yield return For(0.5f, t => { face = At + s.Front; Watch(s.Boss); Amazed(); Body.Target.Right = V(-0.02f, 0.2f + Mathf.Sin(t * 20) * 0.02f, 0.22f); });
            Body.LoseHat(s.Across * 1.6f + Vector3.up * 3.4f);
            Vector2 post = s.Mark(0.12f, 0.12f);
            yield return March(post, 1.9f);
            while (s.Now < Promotion.Beat.Crowned)
            {
                face = At + s.Front;
                Body.Target.Hip.y = -0.02f;
                Body.Target.Lean = V(9, 0, 0);
                Body.Target.Head = V(6, 0, 0);
                Body.Target.Lid = 0.1f; Body.Target.Brow = 0.014f; Body.Target.BrowTilt = 10;
                Body.Target.Left = V(-0.05f, 0.2f, 0.23f); Body.Target.Right = V(0.05f, 0.2f, 0.23f);
                yield return null;
            }
            float since = 0;
            while (s.Now < Promotion.Beat.Order) { since += dt; face = At + s.Front; Body.Target.Lid = 1.3f; Body.Gaze = new Vector2(0, -30); Body.Target.Lean.z = Mathf.Sin(since * 14) * 6 * (1 - since); Body.Target.Left = V(-0.28f, 0.1f, 0.1f); Body.Target.Right = V(0.28f, 0.1f, 0.1f); yield return null; }
            for (since = 0; s.Now < Promotion.Beat.Dark; since += dt) { face = At + s.Front; Command(since, 1.24f, -1); yield return null; }
            for (since = 0; s.Now < Promotion.Beat.March; since += dt)
            {
                face = At + s.Front;
                bool blind = since > 0.75f;
                Body.Target.Scale = Vector3.Lerp(Vector3.one * 1.24f, Vector3.one, Kit.Smooth(since / 0.7f));
                Body.Target.Lean = blind ? V(4, Mathf.Sin(since * 6) * 14, 0) : V(-13 + since * 12, 0, 0);
                Body.Gaze = new Vector2(0, -40 * Mathf.Clamp01(since * 2));
                if (blind) { Body.Target.Left = V(-0.18f, 0.27f + Wave(7) * 0.04f, 0.32f); Body.Target.Right = V(0.18f, 0.27f + Wave(6, 2) * 0.04f, 0.32f); }
                yield return null;
            }
            // Leadership is mostly about direction.
            Vector2 to = s.Mark(Promotion.StackAt, 0.3f);
            for (float t = 0; t < 3 && Vector2.Dot(At - to, s.Right) > 0.36f; t += dt)
            {
                face = to;
                if (Mathf.Abs(Mathf.DeltaAngle(Body.Yaw, Mathf.Atan2(to.x - At.x, to.y - At.y) * Mathf.Rad2Deg)) < 40) Stride((to - At).normalized * 1.9f);
                Body.Target.Lean = V(-9, 0, 0);
                Body.Target.Swing = 0;
                Body.Target.Left = V(-0.17f, 0.3f + Wave(8) * 0.04f, 0.32f); Body.Target.Right = V(0.17f, 0.3f + Wave(7, 2) * 0.04f, 0.32f);
                yield return null;
            }
            s.Crash();
            yard.Say("GnomeHit", Nose, 0.5f, Voice, 40);
            Body.Throw(s.Across * 1.1f + Vector3.up * 1.9f, Vector3.Cross(Vector3.up, s.Across) * 3.2f);
            yield return Land(3);
            Body.Settle();
            while (true) { Lying(); Body.Target.Lid = 1.3f; Body.Gaze = new Vector2(Mathf.Sin(clock * 6) * 26, Mathf.Cos(clock * 6) * 16); yield return null; }
        }

        /// <summary>Has nothing to do with it, and is next in line.</summary>
        public void Topple(Promotion s, float after, Vector2 at, float yaw) { Perform(s, at, yaw, 0, Toppling(s, after)); }

        IEnumerator Toppling(Promotion s, float after)
        {
            Vector2 way = Body.Heading;
            while (s.SinceCrash < after)
            {
                face = At + way;
                Watch(s.Hero);
                if (s.Now == Promotion.Beat.March) { Amazed(); Body.Target.Left = V(-0.14f, 0.3f, 0.27f); Body.Target.Right = V(0.14f, 0.3f, 0.27f); Body.Target.Lean = V(-10, 0, 0); }
                yield return null;
            }
            Body.LoseHat(-s.Across * Between(0.3f, 1) + Vector3.up * Between(2.8f, 4));
            Body.Throw(-s.Across * Between(1.7f, 2.3f) + Vector3.up * Between(1.3f, 1.9f), Vector3.Cross(Vector3.up, -s.Across) * Between(3.5f, 5));
            yard.Say("GnomeHit", Nose, 0.4f, Voice, 40);
            yield return Land(3);
            while (true) { Limp(); yield return null; }
        }
    }

    /// <summary>Contract level 15: the crew walks out. There are principles, and then there is soup.</summary>
    public class Strike : GnomeScene
    {
        public enum Beat { Chant, Halt, Offer, Stare, Stampede, Empty }

        /// <summary>The first one belongs to the leader, and falls over at the end.</summary>
        static readonly string[] Demands =
        {
            "WE CANNOT\nBE BOUGHT", "MORE", "OUR KNEES\nARE TIRED", "8 HOURS\nOF NAPS", "HONK\nIF COLD", "I JUST LIKE\nSIGNS", "BEARDS ARE\nOVERTIME", "NO CHAIR\nNO CHEER",
            "THIS IS\nMY BREAK", "PAY US IN\nMONEY", "MY FEET:\n2 OUT OF 5", "DOWN WITH\nUP"
        };

        public Beat Now { get; private set; }
        public float Phase { get; private set; }
        public float Since { get; private set; }
        public Gnome Leader { get; private set; }
        public Transform Pot { get; private set; }
        public Transform Lid { get; private set; }

        readonly Transform[] pickets = new Transform[12];
        readonly bool[] held = new bool[12];
        readonly Spring[] tiltX = new Spring[12], tiltZ = new Spring[12];
        readonly List<Gnome> line = new List<Gnome>();
        FireBarrel barrel;
        Light lamp;
        float steam, falling, fallSpeed;

        public Strike(Gnomes yard) : base(yard, "Strike") { }

        public override int Least { get { return 9; } }
        public override int Most { get { return 15; } }

        protected override void Build()
        {
            for (int i = 0; i < pickets.Length; i++)
            {
                pickets[i] = Thing("Picket", GnomeStageProps.Picket());
                int longest = 0;
                foreach (string row in Demands[i].Split('\n')) longest = Mathf.Max(longest, row.Length);
                Write(pickets[i], Demands[i], new Vector3(0, 1.26f, 0.032f), Mathf.Min(0.03f, 0.29f / longest), 180);
            }
            Pot = Thing("Soup pot", GnomeStageProps.Pot());
            Lid = Thing("Pot lid", GnomeStageProps.PotLid());
            barrel = new FireBarrel(Thing("Fire barrel", GnomeStageProps.Barrel()));
            lamp = Lamp("Key light", new Color(1, 0.74f, 0.46f), 10);
        }

        protected override void Enter()
        {
            Now = Beat.Chant;
            Phase = Since = steam = falling = fallSpeed = 0;
            TakeStage(10.8f, 4.4f, 2.8f, 7);
            barrel.Light(Spot(-2.75f, 0, -1.35f), 0.7f);
            lamp.transform.position = Spot(1.2f, 3.2f, 3.4f);
            lamp.intensity = 9;
            line.Clear();
            int warm = 0;
            for (int i = cast.Count - 1; i >= 0; i--)
            {
                Gnome g = cast[i];
                if (g == Boss) continue;
                if (g != Smallest && warm < 2) { g.Idle(this, Mark(-2.75f + (warm == 0 ? 0.8f : -0.15f), warm == 0 ? -1.5f : -2.15f), Mark(-2.75f, -1.35f)); warm++; }
                else line.Add(g);
            }
            Leader = line[0];
            for (int i = 0; i < line.Count; i++)
            {
                Give(pickets[i], root, Vector3.zero, Quaternion.identity);
                held[i] = true;
                tiltX[i] = tiltZ[i] = default;
                line[i].Picket(this, i, OnTheRound(i), Towards(1, 0));
            }
            Boss.Bargain(this, Mark(4.6f, 1.75f), Towards(-1, 0));
            Give(Pot, Boss.Body.Trunk, new Vector3(0, 0.05f, -0.3f), Quaternion.identity);
            Give(Lid, Pot, new Vector3(0, 0.186f, 0), Quaternion.identity);
        }

        protected override void Clear() { barrel.Clear(); }

        protected override void Always()
        {
            Since += dt;
            if (Now == Beat.Chant) Phase += dt * 0.46f;
            barrel.Tick(dt);
            if (Now >= Beat.Offer && Now < Beat.Empty)
            {
                steam -= dt;
                if (steam < 0) { steam = 0.05f; yard.Steam(Pot.TransformPoint(Random.insideUnitSphere * 0.08f + Vector3.up * 0.2f), Vector3.up * 0.55f + Random.insideUnitSphere * 0.12f); }
            }
            for (int i = 0; i < line.Count; i++)
            {
                if (held[i]) continue;
                // Stuck in the snow, still trembling with conviction.
                float x = tiltX[i].To((i * 37 % 11 - 5) * 1.1f, 2.6f, 0.1f, dt), z = tiltZ[i].To((i * 23 % 9 - 4) * 1.6f, 2.2f, 0.09f, dt);
                pickets[i].rotation = Quaternion.LookRotation(away) * Quaternion.Euler(x - (i == 0 ? falling : 0), i * 29 % 21 - 10, z);
            }
        }

        // ---- For the gnomes ----

        /// <summary>The picket line goes round in a long loop.</summary>
        public Vector2 OnTheRound(int i) { float a = Phase + i * Mathf.PI * 2 / line.Count; return Mark(Mathf.Sin(a) * 2.15f + 0.2f, Mathf.Cos(a) * 0.72f - 0.55f); }
        /// <summary>Two rows in front of the boss, the leader in the middle.</summary>
        public Vector2 InTheRow(int i)
        {
            int k = i / 2, side = k % 2 == 0 ? 1 : -1;
            return Mark((k + 1) / 2 * side * 0.84f + i % 2 * 0.42f, i == 0 ? -0.05f : -0.35f - i % 2 * 0.75f);
        }

        /// <summary>A sign in a hand: upright, facing the public, in step.</summary>
        public void Carry(int i, Vector3 hand, float lean) { pickets[i].SetPositionAndRotation(hand - Vector3.up * 0.47f, Quaternion.LookRotation(away) * Quaternion.Euler(lean * 0.6f, i * 31 % 17 - 8, lean)); }

        /// <summary>Lets go. The sign stays where it is, out of principle.</summary>
        public void Plant(int i)
        {
            held[i] = false;
            Vector3 at = pickets[i].position;
            pickets[i].position = new Vector3(at.x, -0.12f, at.z);
            tiltX[i].Velocity = Random.Range(-160, 160);
            tiltZ[i].Velocity = Random.Range(-160, 160);
            yard.Puff(5, new Vector3(at.x, 0.05f, at.z), 0.08f, Vector3.up * 0.7f, 0.5f, 0.16f, 0.6f);
            yard.Play("Wood", at, 0.25f, 1.3f, 5, 0.05f);
        }

        void Cue(Beat beat) { Now = beat; Since = 0; }

        protected override IEnumerator Run()
        {
            float at = 0, was;
            // 1. Solidarity.
            Gnome doubter = line[line.Count / 2];
            yield return Take(3.5f, t =>
            {
                was = at; at = t * 3.5f;
                if (Passed(0.25f)) yard.Line(Leader, "GnomeWork", "WHAT DO WE WANT?", 0.8f);
                if (Passed(1.05f)) { yard.Line(line[1], "GnomeCheer", "MORE!", 0.8f); for (int i = 2; i < line.Count; i += 2) yard.Play("GnomeCheer", line[i].Body.Head.position, 0.4f, line[i].Voice, 5, 0); }
                if (Passed(1.85f)) yard.Line(doubter, "GnomeIdle", "More what?");
                if (Passed(2.6f)) yard.Line(Leader, "GnomeWork", Lang.F("Shut up and march, {0}.", yard.NameOf(doubter)));
                Shot(Spot(-0.9f + t * 1.1f, 1.15f - t * 0.1f, 4.9f - t * 0.5f), Spot(-0.15f + t * 0.5f, 0.98f, -0.5f), 47);
            });
            // 2. Management.
            Cue(Beat.Halt);
            at = 0;
            yield return Take(3.5f, t =>
            {
                was = at; at = t * 3.5f;
                if (Passed(0.75f)) yard.Line(Boss, "GnomeWork", "Fine. What are your demands?");
                if (Passed(2)) yard.Line(Leader, "GnomeWork", "Dignity! Dental! A bloody chair!", 0.8f);
                Shot(Spot(1.6f - t * 0.25f, 1.32f, 5.1f - t * 0.35f), Spot(0.5f, 0.9f, 0.2f), 47);
            });
            // 3. A counter-offer.
            Cue(Beat.Offer);
            at = 0;
            yard.Play("Metal", Pot.position, 0.3f, 1.5f, 5);
            yield return Take(1.7f, t =>
            {
                was = at; at = t * 1.7f;
                if (Passed(0.75f)) { yard.Play("Pop", Pot.position, 0.5f, 0.9f, 5); yard.Line(Boss, "GnomeIdle", "Counter-offer.", 0.55f, Boss.Body.Head.position - across * 0.45f + Vector3.up * 0.15f); }
                Vector3 b = Boss.Body.Root.position;
                Shot(b - away * (1.55f - t * 0.2f) - across * 0.95f + Vector3.up * 0.9f, b + Vector3.up * 0.84f, 48);
            });
            // 4. The longest two seconds in the history of labour.
            Cue(Beat.Stare);
            at = 0;
            yield return Take(2.5f, t =>
            {
                was = at; at = t * 2.5f;
                if (Passed(1.7f)) yard.Line(Leader, "GnomeIdle", "...Is that soup?", 0.35f, Leader.Body.Head.position + across * 0.22f + Vector3.up * 0.02f);
                float x = Mathf.Lerp(-1.35f, 0.05f, Kit.Smooth(t * 1.35f));
                Shot(Spot(x + 0.1f, 0.74f, 1.35f), Spot(x, 0.66f, -0.4f), 46 - t * 6);
            });
            // 5. Principles.
            Cue(Beat.Stampede);
            yard.Line(Leader, "GnomeCheer", "SOUP!", 1);
            foreach (Gnome g in line) if (g != Leader) yard.Play("GnomeCheer", g.Body.Head.position, 0.45f, g.Voice, 6, 0);
            at = 0;
            yield return Take(2.3f, t =>
            {
                was = at; at = t * 2.3f;
                if (Passed(0.2f)) yard.Line(Boss, "GnomeHit", "FORM A QUEUE! FORM A FUCKING QUEUE!", 0.9f);
                if (at > 0.5f && at < 1.9f) shake = Mathf.Max(shake, 0.07f);
                Shot(Spot(-0.35f, 0.55f, 5.9f), Spot(0.35f, 0.85f, 0), 47);
            });
            // 6. What remains.
            Cue(Beat.Empty);
            at = 0;
            bool down = false;
            yield return Take(4.3f, t =>
            {
                was = at; at = t * 4.3f;
                for (int i = 0; i < 5; i++) if (Passed(0.45f + i * 0.33f)) yard.Play("Ice", Spot(2, 0.4f, 7), 0.16f, 0.55f + i % 3 * 0.12f, 6);
                if (Passed(1.55f)) yard.Play("Wood", pickets[0].position, 0.3f, 0.6f, 6);
                if (at > 1.55f && !down)
                {
                    // It holds out for a moment.
                    fallSpeed += (at < 2.1f ? Mathf.Sin(at * 34) * 26 + 6 : 30 + falling * 5.5f) * dt;
                    falling += fallSpeed * dt;
                    // The point comes out of the snow, and the board ends up on top of it.
                    Vector3 foot = pickets[0].position;
                    pickets[0].position = new Vector3(foot.x, Mathf.Lerp(-0.12f, 0.05f, falling / 84), foot.z);
                    if (falling > 84)
                    {
                        falling = 84; down = true; shake = 0.06f;
                        Vector3 mid = pickets[0].TransformPoint(0, 1.2f, 0);
                        yard.Play("Thud", mid, 0.7f, 0.9f, 7);
                        for (int i = 0; i < 16; i++) yard.Puff(2, mid + Quaternion.Euler(0, i * 22, 0) * Vector3.forward * 0.4f, 0.1f, Quaternion.Euler(0, i * 22, 0) * Vector3.forward * 1.3f + Vector3.up * 0.7f, 0.4f, 0.28f, 0.9f);
                    }
                }
                float crane = Kit.Smooth((at - 2) / 1.1f);
                Shot(Vector3.Lerp(Spot(0.3f - t * 0.2f, 1.3f, 4.2f), Spot(0.1f, 2.3f, 2.2f), crane), Vector3.Lerp(Spot(0.1f, 0.8f, -0.5f), Spot(0, 0.15f, -0.95f), crane), 46);
            });

            bool Passed(float moment) { return was < moment && at >= moment; }
        }
    }

    /// <summary>The barrel that every picket line has. Flames like those of the heaters, only smaller.</summary>
    public class FireBarrel
    {
        static Mesh tongue;
        static Material fire;

        readonly Transform barrel;
        readonly Light light;
        readonly Transform[] flames = new Transform[6];
        readonly ParticleSystem sparks;
        float time, next, strength;
        /// <summary>Something has been thrown in: 1 at that moment.</summary>
        public float Fed;

        public FireBarrel(Transform barrel)
        {
            this.barrel = barrel;
            if (tongue == null) { tongue = Fires.Tongue(); fire = new Material(Kit.Cone); fire.SetColor("_Tint", new Color(0.5f, 0.27f, 0.16f, 1)); }
            for (int i = 0; i < flames.Length; i++) flames[i] = Kit.Make("Flame", tongue, barrel, default, fire);
            light = Kit.Group("Firelight", barrel, Vector3.up * 1.15f).gameObject.AddComponent<Light>();
            light.color = new Color(1, 0.5f, 0.18f);
            light.shadows = LightShadows.None;
            sparks = Kit.Particles("Barrel sparks", barrel.parent, Kit.Glow, 160, -0.03f);
        }

        public Vector3 Mouth { get { return barrel.position + Vector3.up * 0.8f; } }

        /// <summary>Strength is less where people stand close to it.</summary>
        public void Light(Vector3 at, float strength)
        {
            barrel.gameObject.SetActive(true);
            barrel.SetPositionAndRotation(at, Quaternion.identity);
            barrel.localScale = Vector3.one * 0.82f;
            Fed = 0;
            this.strength = strength;
        }

        public void Clear() { sparks.Clear(); }

        /// <summary>It likes paper.</summary>
        public void Feed()
        {
            Fed = 1;
            sparks.Burst(45, Mouth, 0.14f, Vector3.up * 3.2f, 1.1f, 0.07f, 1.3f, new Color(1, 0.6f, 0.2f, 1));
        }

        public void Tick(float dt)
        {
            time += dt;
            Fed = Mathf.Max(0, Fed - dt / 1.5f);
            float roar = 1 + 1.1f * Fed * Fed;
            light.range = 6.5f + 3 * Fed;
            light.intensity = strength * (7 + 2.2f * Mathf.PerlinNoise(time * 5, 3)) * (1 + 1.3f * Fed);
            for (int k = 0; k < flames.Length; k++)
            {
                float a = k * 2.4f, off = k == 0 ? 0 : 0.13f, beat = time * (2.9f + k * 0.37f) + k * 5;
                float tall = (k == 0 ? 0.95f : 0.66f) * (0.7f + 0.6f * Mathf.PerlinNoise(beat, k)) * roar;
                flames[k].localPosition = new Vector3(Mathf.Cos(a) * off, 0.66f, Mathf.Sin(a) * off);
                flames[k].localRotation = Quaternion.Euler(Mathf.Sin(beat * 1.7f) * 8, 0, Mathf.Cos(beat * 1.3f) * 8 + 4);
                flames[k].localScale = new Vector3(0.62f, tall, 0.62f);
            }
            next -= dt;
            if (next > 0) return;
            next = Random.Range(0.04f, 0.14f);
            sparks.Spawn(Mouth + Random.insideUnitSphere * 0.12f, new Vector3(Random.Range(-0.4f, 0.3f), Random.Range(1f, 2.1f), Random.Range(-0.3f, 0.3f)), Random.Range(0.025f, 0.05f), Random.Range(0.8f, 1.7f), new Color(1, 0.62f, 0.24f, 1));
        }
    }

    public partial class Gnomes
    {
        /// <summary>A wisp of steam that stays in sight longer than breath does.</summary>
        public void Steam(Vector3 at, Vector3 speed) { mist.Spawn(at, speed, Random.Range(0.12f, 0.26f), Random.Range(0.7f, 1.3f), new Color(0.92f, 0.94f, 1, 0.3f)); }
    }

    public partial class Gnome
    {
        public void Idle(Strike s, Vector2 at, Vector2 fire) { Perform(s, at, 0, 0, Warming(s, fire)); Body.Yaw = Mathf.Atan2(fire.x - at.x, fire.y - at.y) * Mathf.Rad2Deg; }

        IEnumerator Warming(Strike s, Vector2 fire)
        {
            while (s.Now < Strike.Beat.Stampede)
            {
                face = fire;
                if (s.Now >= Strike.Beat.Offer) { Look(s.Pot.position); Amazed(); }
                Body.Target.Left = V(-0.1f, 0.2f + Wave(5) * 0.02f, 0.31f); Body.Target.Right = V(0.1f, 0.2f - Wave(5) * 0.02f, 0.31f);
                Body.Target.Lean = V(10, 0, 0);
                yield return null;
            }
            yield return For(0.25f, t => face = s.Boss.At);
            yield return Charge(s, s.Mark(1.9f + seed % 2 * 0.3f, 9));
        }

        public void Picket(Strike s, int part, Vector2 at, float yaw) { Perform(s, at, yaw, 0, Picketing(s, part)); }

        IEnumerator Picketing(Strike s, int part)
        {
            float lean = 0;
            bool holds = true;
            after = () => { if (holds) s.Carry(part, Body.Hand(1), lean); };
            while (s.Now == Strike.Beat.Chant)
            {
                // Everybody in step, more or less.
                float beat = s.Since * 6.2f + (part % 5 == 3 ? 1.1f : 0), hop = Mathf.Abs(Mathf.Sin(beat));
                Vector2 to = s.OnTheRound(part);
                Stride((to - At) * 5);
                lean = Mathf.Sin(beat) * 7;
                Body.Target.Swing = 0.5f;
                Body.Target.Hip.y += hop * 0.03f;
                Body.Target.Right = V(0.15f, 0.27f + hop * 0.09f, 0.24f);
                Body.Target.Left = V(-0.2f, 0.12f + (part % 3 == 0 ? hop * 0.3f : 0), 0.12f);
                Body.Target.BrowTilt = -17;
                Body.Target.Head = V(-6, 0, Mathf.Sin(beat) * 5);
                if (part > 0 && s.Since > 1 && s.Since < 1.7f) { Body.Target.Lid = 0.3f; if (s.Since - dt <= 1) Body.Talk(0.5f); }
                yield return null;
            }
            // Turns to face the enemy.
            for (float t = 0; s.Now == Strike.Beat.Halt; t += dt)
            {
                Vector2 way = s.InTheRow(part) - At;
                if (way.magnitude > 0.05f) Stride(way.normalized * Mathf.Min(2.2f, way.magnitude * 4));
                else face = At + s.Front;
                Hold();
                Watch(s.Boss);
                Body.Target.BrowTilt = -20; Body.Target.Brow = -0.004f;
                if (this == s.Leader && t > 1.9f && t < 3.3f) { Body.Target.Left = V(-0.12f, 0.3f + Mathf.Sin(t * 17) * 0.08f, 0.3f); Body.Target.Lean = V(12, 0, 0); }
                yield return null;
            }
            Vector2 post = At;
            float since = 0;
            while (s.Now < Strike.Beat.Stampede)
            {
                since += dt;
                face = At + s.Front;
                Hold();
                Look(s.Pot.position);
                // The smell arrives. One after the other.
                float smell = Kit.Smooth((since - 1.2f - part * 0.11f) / 0.35f);
                Body.Target.Lid = 0.85f + 0.6f * smell;
                Body.Target.Brow = 0.028f * smell; Body.Target.BrowTilt = -20 + 36 * smell;
                Body.Target.Lean = V(Mathf.Lerp(-3, 11, smell), 0, 0);
                Body.Target.Head.x -= 8 * smell * Mathf.Abs(Mathf.Sin(since * 5));
                Body.Target.Hip.y += 0.012f * smell;
                Body.Target.Right.y -= 0.16f * smell;
                lean = 9 * smell * (part % 2 == 0 ? 1 : -1);
                yield return null;
            }
            // So much for that.
            yield return For(0.05f + part * 0.035f, t => { face = At + s.Front; Amazed(); Hold(); });
            Body.Jump(Between(1.5f, 2.2f));
            holds = false;
            s.Plant(part);
            while (!Body.Grounded) { Arms(1); Body.Target.Lid = 1.4f; yield return null; }
            float aside = Vector2.Dot(post, s.Right);
            // Past the camera, not through it.
            yield return Charge(s, s.Mark(aside < -0.2f ? Mathf.Min(aside * 1.5f, 0) - 1.6f : aside * 1.3f + 0.75f, 9.5f));

            void Hold() { Body.Target.Right = V(0.16f, 0.27f, 0.23f); Body.Target.Swing = 0.4f; }
        }

        /// <summary>Soup.</summary>
        IEnumerator Charge(Strike s, Vector2 to)
        {
            float pace = Between(3.1f, 4);
            while ((to - At).magnitude > 0.3f)
            {
                Stride((to - At).normalized * pace);
                float a = clock * 21 + seed;
                Body.Target.Swing = 0;
                Body.Target.Lean = V(15, Mathf.Sin(a) * 8, 0);
                Body.Target.Left = V(-0.18f, 0.34f + Mathf.Sin(a) * 0.09f, 0.29f); Body.Target.Right = V(0.18f, 0.34f - Mathf.Sin(a) * 0.09f, 0.29f);
                Body.Target.Lid = 1.4f; Body.Target.Brow = 0.02f;
                if (Body.Grounded && Chance < dt * 1.1f) Body.Jump(1.6f);
                if (Chance < dt * 9) yard.Puff(2, Foot, 0.08f, Vector3.up * 0.8f - Up(stride, 0) * 0.2f, 0.5f, 0.24f, 0.7f);
                yield return null;
            }
            while (true) { face = At + s.Front; yield return null; }
        }

        public void Bargain(Strike s, Vector2 at, float yaw) { Perform(s, at, yaw, 0, Bargaining(s)); }

        IEnumerator Bargaining(Strike s)
        {
            while (s.Now == Strike.Beat.Chant) yield return null;
            Vector2 post = s.Mark(1.75f, 1.55f);
            Body.At = s.Mark(3.1f, 1.95f);
            for (float t = 0; s.Now == Strike.Beat.Halt; t += dt)
            {
                Vector2 way = post - At;
                if (way.magnitude > 0.05f) Stride(way.normalized * Mathf.Min(1.8f, way.magnitude * 4));
                else face = s.Leader.At;
                Watch(s.Leader);
                // Both hands behind the back. What could he have there?
                Body.Target.Left = V(-0.17f, 0.03f, -0.2f); Body.Target.Right = V(0.17f, 0.03f, -0.2f);
                Body.Target.Swing = 0;
                Body.Target.Lean = V(-5, 0, 0);
                if (t > 2.4f) Body.Target.Head.y += Mathf.Sin((t - 2.4f) * 9) * 16;
                yield return null;
            }
            // Out it comes.
            s.Pot.SetParent(Body.Trunk, false);
            s.Pot.localPosition = V(0, 0.1f, 0.34f);
            float off = 0;
            for (float t = 0; s.Now < Strike.Beat.Stampede; t += dt)
            {
                face = s.Leader.At;
                off = Kit.Smooth((t - 0.6f) / 0.3f);
                s.Pot.localPosition = V(0, 0.09f + 0.03f * Kit.OutBack(t / 0.4f), 0.33f);
                s.Lid.localPosition = V(0.24f * off, 0.186f + 0.16f * Mathf.Sin(off * 2), 0.02f);
                s.Lid.localRotation = Quaternion.Euler(0, 0, -38 * off);
                Body.Target.Left = V(-0.21f, 0.2f, 0.29f);
                Body.Target.Right = Vector3.Lerp(V(0.21f, 0.2f, 0.29f), s.Pot.localPosition + s.Lid.localPosition + V(0, 0.04f, 0), Mathf.Clamp01(t * 3 - 0.8f));
                Body.Target.Lean = V(-6, 0, 0);
                Body.Target.Head = V(6, 0, 7 * off);
                Body.Target.Lid = 0.62f; Body.Target.Brow = 0.018f * off; Body.Target.BrowTilt = -8;
                Body.Target.Swing = 0;
                yield return null;
            }
            // A miscalculation.
            Body.Jump(1.9f);
            s.Lid.gameObject.SetActive(false);
            Vector2[] path = { s.Mark(0.75f, 3.2f), s.Mark(0.9f, 5.8f), s.Mark(1.9f, 10) };
            for (int k = 0; k < path.Length; k++)
                while ((path[k] - At).magnitude > 0.3f)
                {
                    Stride((path[k] - At).normalized * 2.5f);
                    float a = clock * 24;
                    s.Pot.localPosition = V(Mathf.Sin(a) * 0.03f, 0.62f, 0.05f);
                    s.Pot.localRotation = Quaternion.Euler(Mathf.Cos(a) * 7, 0, Mathf.Sin(a) * 9);
                    Body.Target.Swing = 0;
                    Body.Target.Stiff = 2;
                    Body.Target.Left = V(-0.2f, 0.64f, 0.05f); Body.Target.Right = V(0.2f, 0.64f, 0.05f);
                    Body.Target.Lean = V(-8, Mathf.Sin(a * 0.5f) * 8, 0);
                    Amazed();
                    yield return null;
                }
            while (true) { face = At + s.Front; yield return null; }
        }
    }

    /// <summary>Contract level 20: growing a tree takes too long. The crew takes the direct way to the star.</summary>
    public class StarTower : GnomeScene
    {
        public enum Beat { Plan, Hats, Build, Climb, Reach, Sneeze, Fall, Heap }

        /// <summary>From one pair of shoulders to the next, and the time a layer has to get into place.</summary>
        const float Floor = 0.6f, LayerTime = 0.29f;

        public Beat Now { get; private set; }
        public float Since { get; private set; }
        /// <summary>Where the smallest one stands at the end.</summary>
        public float Height { get; private set; }
        public int Layers { get; private set; }
        public Transform Biscuit { get; private set; }
        public Vector3 Star { get { return TreeView.StarPosition; } }

        struct Post { public int Layer; public float Angle, Radius; }

        readonly List<Gnome> stack = new List<Gnome>();
        readonly List<Post> posts = new List<Post>();
        Transform flake, mound;
        Light lamp;
        float tilt, tiltSpeed, built;
        Vector3 fallWay, flakeAt;

        public StarTower(Gnomes yard) : base(yard, "Star tower") { }

        public override int Least { get { return 10; } }

        protected override void Build()
        {
            flake = Thing("Snowflake", GnomeStageProps.Snowflake());
            mound = Thing("Heap of snow", GnomeParts.Snowball());
            Biscuit = Thing("Star biscuit", GnomeStageProps.Biscuit());
            lamp = Lamp("Key light", new Color(1, 0.76f, 0.5f), 13);
        }

        protected override void Enter()
        {
            Now = Beat.Plan;
            Since = tilt = tiltSpeed = built = 0;
            // Out from under the branches, or the star could not be seen.
            TakeStage(Mathf.Clamp(yard.CrownRadius + 5.5f, 11, yard.Wall - 9), 5, 3.4f, 8.5f);
            fallWay = (across * 0.92f + away * 0.4f).normalized;
            lamp.transform.position = Spot(-2.4f, 3.4f, 4.4f);
            lamp.intensity = 15;
            stack.Clear();
            foreach (Gnome g in cast) if (g != Smallest) stack.Add(g);
            Arrange();
            // The strongest at the bottom, by their own account.
            for (int i = 0; i < stack.Count; i++) stack[i].Stack(this, i, Waiting(i), Towards(-0.1f, 0.3f) + Random.Range(-30, 30));
            Boss.Body.Yaw = Towards(0, 1);
            Smallest.ClimbUp(this, Mark(1.75f, 1.1f), Towards(-0.5f, 0.7f));
        }

        /// <summary>One, one, two, three and so on downwards. Whoever is left over strengthens the bottom.</summary>
        void Arrange()
        {
            var size = new List<int>();
            int left = stack.Count;
            for (int k = 0; left > 0; k++) { int n = Mathf.Min(left, Mathf.Max(1, k)); if (n < Mathf.Max(1, k)) break; size.Add(n); left -= n; }
            for (int k = size.Count - 1; left > 0; k = k > 1 ? k - 1 : size.Count - 1, left--) size[k]++;
            size.Reverse();
            Layers = size.Count;
            Height = Layers * Floor;
            posts.Clear();
            for (int k = 0; k < size.Count; k++)
                for (int i = 0; i < size[k]; i++)
                    posts.Add(new Post { Layer = k, Angle = (i + (k % 2) * 0.5f) / size[k] * Mathf.PI * 2 + 0.3f, Radius = size[k] == 1 ? 0 : Mathf.Max(0.2f, 0.225f / Mathf.Sin(Mathf.PI / size[k])) });
        }

        // ---- For the gnomes ----

        Vector2 Waiting(int i)
        {
            if (stack[i] == Boss) return Mark(0.1f, 0.9f);
            float a = (i * 0.618f % 1 - 0.5f) * 2.9f, r = 0.9f + 0.4f * Mathf.Sqrt(i);
            return Mark(Mathf.Sin(a) * r * 1.2f, 0.45f - Mathf.Cos(a) * r);
        }

        public float StartsAt(int i) { return posts[i].Layer * LayerTime + (i * 37 % 10) * 0.016f; }
        public int LayerOf(int i) { return posts[i].Layer; }

        /// <summary>A point of the tower that would be at this place if it stood still. The higher, the more it swings.</summary>
        public Vector3 Bend(float x, float y, float z)
        {
            float share = y / Mathf.Max(Height, 1), swing = share * share * (0.1f + 0.035f * Layers) * Mathf.Clamp01(built), t = Time.time;
            var p = new Vector3(x + swing * Mathf.Sin(t * 1.9f), y, z + swing * 0.6f * Mathf.Sin(t * 2.5f + 1));
            Vector3 local = across * p.x + away * p.z + Vector3.up * y;
            return Spot(0, 0, 0) + Quaternion.AngleAxis(tilt * (0.5f + 0.5f * share), Vector3.Cross(Vector3.up, fallWay)) * local;
        }

        public Vector3 PlaceOf(int i) { Post p = posts[i]; return Bend(Mathf.Sin(p.Angle) * p.Radius, p.Layer * Floor, Mathf.Cos(p.Angle) * p.Radius); }
        /// <summary>Which way a member of the tower looks: outwards, and alone towards the camera.</summary>
        public Vector2 Outwards(int i) { Post p = posts[i]; return p.Radius == 0 ? Front : Right * Mathf.Sin(p.Angle) + Front * Mathf.Cos(p.Angle); }
        public Vector3 TopNow { get { return Bend(0, Height, 0); } }
        public Vector3 FlakeAt { get { return flakeAt; } }

        /// <summary>The top lets go first; the news travels downwards.</summary>
        public bool LetsGo(int layer) { return Now >= Beat.Fall && Since > 1.1f + (Layers - layer) * 0.12f; }
        /// <summary>How fast the tower carries somebody at this height along.</summary>
        public Vector3 Carried(float y) { return fallWay * Mathf.Min(5.2f, y * tiltSpeed * Mathf.Deg2Rad) + Vector3.down * Mathf.Sin(tilt * Mathf.Deg2Rad) * 0.8f; }
        public Vector3 FallAxis { get { return Vector3.Cross(Vector3.up, fallWay); } }

        void Cue(Beat beat) { Now = beat; Since = 0; }

        protected override void Always()
        {
            Since += dt;
            if (Now >= Beat.Build) built += dt / (Layers * LayerTime);
            if (Now == Beat.Fall)
            {
                // It thinks about it, and then it is a matter of leverage.
                tiltSpeed += (9 + tilt * 7) * dt;
                tilt = Mathf.Min(75, tilt + tiltSpeed * dt);
            }
        }

        protected override IEnumerator Run()
        {
            float at = 0, was;
            // 1. The star, and a management decision.
            yield return Take(3, t =>
            {
                was = at; at = t * 3;
                if (Passed(1.15f)) yard.Line(Boss, "GnomeWork", "Screw the tree. We'll get that star ourselves!", 0.8f);
                Vector3 from = Spot(0.35f, 0.85f, 3.9f);
                Vector3 star = (Star - from).normalized, crew = (Spot(0.05f, 0.95f, 0) - from).normalized;
                Shot(from, from + Vector3.Slerp(star, crew, Kit.Smooth((t - 0.13f) / 0.3f)), 52);
            });
            Cue(Beat.Hats);
            foreach (Gnome g in cast) if (Random.value < 0.5f) yard.Play("GnomeCheer", g.Body.Head.position, 0.4f, g.Voice, 6, 0);
            yield return Take(0.95f, t => Shot(Spot(0.35f - t * 0.1f, 0.85f + t * 0.1f, 3.9f + t * 0.5f), Spot(0.05f, 0.95f + t * 0.35f, 0), 52));
            // 2. Up.
            Cue(Beat.Build);
            float building = Layers * LayerTime + 0.55f;
            yield return Take(building, t =>
            {
                float up = Kit.Smooth(t);
                Shot(Spot(-1.4f + t * 1.1f, 0.9f + up * 0.5f, 5.2f + up * Height * 0.42f), Spot(0, 0.9f + up * Height * 0.42f, 0), 52);
            });
            // 3. The smallest one has the most responsible position.
            Cue(Beat.Climb);
            at = 0;
            float climbing = ClimbSeconds + 0.25f;
            yield return Take(climbing, t =>
            {
                was = at; at = t * climbing;
                float y = Smallest.Body.Root.position.y;
                if (Passed(climbing * 0.42f)) yard.Line(stack[posts.FindIndex(p => p.Layer == Layers / 2)], "GnomeHit", "My nose!");
                Shot(Spot(0.95f, 0.8f + y * 0.75f, 4.7f), new Vector3(0, 0.75f + y * 0.88f, 0) + Spot(0.15f, 0, 0), 50);
            });
            // 4. Almost.
            Cue(Beat.Reach);
            at = 0;
            yield return Take(2.3f, t =>
            {
                was = at; at = t * 2.3f;
                if (Passed(0.75f)) yard.Line(Smallest, "GnomeIdle", "Almost... almost...", 0.6f);
                // Up along the tower, from the boots of the first to the fingers of the last.
                float up = Kit.Smooth(t * 1.25f);
                Vector3 from = Spot(0.3f, Mathf.Lerp(0.35f, Height - 1.2f, up), Mathf.Lerp(1.9f, 1.4f, up)), top = TopNow + Vector3.up * 0.85f;
                Shot(from, from + Vector3.RotateTowards((Star - from).normalized, (top - from).normalized, 23 * Mathf.Deg2Rad, 0), 66);
            });
            // 5. One single snowflake.
            Cue(Beat.Sneeze);
            at = 0;
            Vector3 start = Vector3.zero;
            bool landed = false;
            yield return Take(2.95f, t =>
            {
                was = at; at = t * 2.95f;
                Vector3 nose = Smallest.Body.Head.TransformPoint(0, 0.082f, 0.207f);
                float down = Mathf.Clamp01(at / 1.05f);
                if (start == Vector3.zero) start = nose + Vector3.up * 0.85f + across * 0.3f;
                flakeAt = Vector3.Lerp(start, nose, down) + across * Mathf.Sin(down * 9) * 0.09f * (1 - down);
                if (down < 1) Put(flake, flakeAt, Quaternion.LookRotation(away) * Quaternion.Euler(0, at * 160 * (1 - down), at * 70 * (1 - down)), 0.05f);
                else if (!landed) { landed = true; Give(flake, Smallest.Body.Head, new Vector3(0, 0.082f, 0.207f), Quaternion.Euler(-12, 0, 14), 0.038f / Smallest.Body.Look.Size); yard.Play("Ice", nose, 0.2f, 2, 3); }
                if (Passed(1.75f)) yard.Line(Smallest, "GnomeIdle", "Ah... ah...", 0.6f, TopNow + across * 0.32f + Vector3.up * 0.72f);
                if (Passed(2.45f))
                {
                    flake.gameObject.SetActive(false);
                    yard.Line(Smallest, "GnomeHit", "CHOO!", 1, TopNow + across * 0.32f + Vector3.up * 0.72f);
                    yard.Play("Burst", nose, 0.35f, 1.7f, 4);
                    yard.Puff(16, nose, 0.05f, away * 2.6f + Vector3.down * 0.4f, 0.7f, 0.16f, 0.6f);
                    shake = 0.15f;
                }
                Vector3 top = TopNow;
                Shot(top + away * (1.5f - t * 0.35f) + across * 0.22f + Vector3.up * 0.5f, Vector3.Lerp(top, Smallest.Body.Root.position, 0.8f) + Vector3.up * 0.72f, 42);
            });
            // 6. The short way down.
            Cue(Beat.Fall);
            yard.Play("Wood", Spot(0, 1, 0), 0.6f, 0.45f, 9);
            at = 0;
            yield return Take(3.3f, t =>
            {
                was = at; at = t * 3.3f;
                if (Passed(0.55f)) yard.Line(Boss, "GnomeHit", "Oh, shit.", 0.8f);
                if (at > 1.9f && at < 2.7f && shake < 0.12f) shake = 0.16f;
                float down = Kit.Smooth((at - 1.15f) / 0.9f);
                Shot(Spot(-0.6f + down * 0.9f, 1.25f, 4.6f + Height * (0.5f - 0.22f * down)), Spot(0.4f + Height * 0.2f * down, 0.55f + Height * 0.45f * (1 - down), 0), 52);
            });
            // 7. But.
            Vector3 heap = Vector3.zero;
            foreach (Gnome g in stack) heap += g.Body.Flight.Centre / stack.Count;
            // In front of the bodies, as seen from the camera.
            heap = new Vector3(heap.x, 0, heap.z) + away * 0.5f;
            Put(mound, heap + Vector3.down * 0.12f, Quaternion.Euler(0, 40, 0));
            mound.localScale = new Vector3(0.72f, 0.58f, 0.66f);
            foreach (Gnome g in stack) g.MakeRoom(heap, 0.85f);
            Cue(Beat.Heap);
            Smallest.Buried(this, new Vector2(heap.x, heap.z));
            at = 0;
            yield return Take(4.1f, t =>
            {
                was = at; at = t * 4.1f;
                if (Passed(1)) { yard.Puff(14, heap + Vector3.up * 0.55f, 0.12f, Vector3.up * 1.7f, 0.8f, 0.2f, 0.8f); yard.Play("Pop", heap, 0.7f, 0.8f, 5); }
                if (Passed(1.7f)) yard.Line(Smallest, "GnomeIdle", "Got one.");
                if (Passed(3.15f)) yard.Play("Ice", heap, 0.8f, 1.5f, 5);
                if (at > 1 && at < 2.6f && Random.value < dt * 9) glow.Spawn(Biscuit.position + Random.insideUnitSphere * 0.2f, Vector3.up * 0.1f, Random.Range(0.05f, 0.12f), 0.5f, new Color(1, 0.86f, 0.5f, 0.8f));
                Shot(heap + away * (2.6f - t * 0.6f) + across * (0.35f - t * 0.2f) + Vector3.up * 0.9f, heap + Vector3.up * 0.74f, 42);
            });

            bool Passed(float moment) { return was < moment && at >= moment; }
        }

        public float ClimbSeconds { get { return 0.55f + Layers * 0.2f; } }
    }

    public partial class Gnomes
    {
        /// <summary>How far the lowest branches of the tree reach, and how far away the closed wall is.</summary>
        public float CrownRadius { get { float h = TreeView.Shown(game.Height); return TreeView.Crown(h, h * 0.1f); } }
        public float Wall { get { return Tuning.RingOuter[game.OpenRing]; } }
    }

    public partial class Gnome
    {
        public void Stack(StarTower s, int part, Vector2 at, float yaw) { Perform(s, at, yaw, 0, Stacking(s, part)); }

        IEnumerator Stacking(StarTower s, int part)
        {
            bool boss = this == s.Boss;
            float turned = Body.Yaw;
            while (s.Now == StarTower.Beat.Plan)
            {
                if (boss)
                {
                    face = At + s.Front;
                    float shows = Kit.Smooth((s.Since - 1.1f) / 0.2f);
                    if (shows <= 0) { Look(s.Star); Body.Target.Left = V(-0.2f, 0.04f, 0.05f); Body.Target.Right = V(0.2f, 0.04f, 0.05f); }
                    Body.Target.Right = Vector3.Lerp(Body.Target.Right, V(0.16f + Mathf.Sin(s.Since * 14) * 0.03f, 0.58f, 0.08f), shows);
                    Body.Target.Lean = V(-8 * shows, 0, 0);
                    Body.Target.BrowTilt = -16 * shows;
                }
                else if (s.Since < 1.3f + part * 0.02f) { Body.Yaw = turned; Look(s.Star); Body.Target.Lid = 1.2f; }
                else { face = s.Boss.At; Watch(s.Boss); }
                yield return null;
            }
            // Hats off. This is serious.
            yield return For(0.12f + part % 5 * 0.07f, t => { Body.Target.Hip.y = -0.06f; Body.Target.Scale = V(1.08f, 0.86f, 1.08f); Arms(0); });
            Body.LoseHat(Vector3.up * Between(4.2f, 6) + new Vector3(Between(-1.6f, 1.6f), 0, Between(-1.6f, 1.6f)));
            Body.Jump(Between(1.8f, 2.6f));
            while (s.Now == StarTower.Beat.Hats) { Arms(1); Body.Target.Head = V(-20, 0, 0); Body.Target.Lid = 1.2f; yield return null; }

            while (s.Since < s.StartsAt(part)) { Vector3 post = s.PlaceOf(part); face = new Vector2(post.x, post.z); Look(post + Vector3.up * 0.5f); yield return null; }
            // Up with a jump, the higher the bolder.
            Vector3 from = Up(At, Body.Air), to;
            int layer = s.LayerOf(part);
            float seconds = 0.4f + layer * 0.025f;
            yard.Play("Spring", from, 0.3f, 0.75f + layer * 0.11f, 6, 0.04f);
            for (float t = 0; t < 1; t += dt / seconds)
            {
                to = s.PlaceOf(part);
                Vector3 p = Vector3.Lerp(from, to, Kit.Smooth(t));
                Body.At = new Vector2(p.x, p.z);
                perch = Mathf.Lerp(from.y, to.y, Kit.Out(t)) + Mathf.Sin(t * Mathf.PI) * (0.35f + layer * 0.05f);
                Arms(1);
                Body.Target.Loose = true;
                Body.Target.Lean = V(18, 0, 0);
                Body.Target.FootLeft = V(-0.12f, 0.08f, -0.05f); Body.Target.FootRight = V(0.12f, 0.12f, 0.06f);
                face = At + s.Outwards(part);
                Body.Target.Lid = 1.4f;
                yield return null;
            }
            Body.Kick(Vector3.zero, V(140, 0, 0), -2.6f);
            yard.Play("Thud", Up(At, perch), 0.2f, 1.4f, 5, 0.05f);
            float strain = Mathf.Clamp01(1 - layer / (float)s.Layers), held = 0;
            while (!s.LetsGo(layer))
            {
                held += dt;
                to = s.PlaceOf(part);
                Body.At = new Vector2(to.x, to.z);
                perch = to.y;
                face = At + s.Outwards(part);
                float shiver = Mathf.Sin(clock * 34 + part * 2) * strain;
                Body.Target.Loose = true;
                Body.Target.FootLeft = V(-0.125f, 0.01f, 0.02f); Body.Target.FootRight = V(0.125f, 0.01f, 0.02f);
                Body.Target.Hip = V(shiver * 0.006f, -0.045f * strain, 0);
                Body.Target.Lean = V(3, shiver * 3, Wave(2.4f) * 5);
                // Holds on to the ankles of whoever stands on top.
                Body.Target.Left = V(-0.2f, 0.42f, 0.09f); Body.Target.Right = V(0.2f, 0.42f, 0.09f);
                if (layer == s.Layers - 1) Arms(0.25f + Wave(5) * 0.2f);
                Body.Target.Head = V(-4, Wave(1.6f) * 14, 0);
                Body.Target.Lid = strain > 0.6f ? 0.25f : 1.1f;
                Body.Target.BrowTilt = strain > 0.6f ? -20 : 14;
                Body.Target.Stiff = 1.6f;
                if (s.Now >= StarTower.Beat.Fall || s.Now == StarTower.Beat.Sneeze && s.Since > 2.45f) { Amazed(); Body.Target.Lid = 1.45f; Arms(0.3f + Mathf.Sin(clock * 20 + part) * 0.3f); }
                yield return null;
            }
            float height = perch;
            perch = 0;
            if (part % 3 == 0) yard.Say("GnomeHit", Nose, 0.4f, Voice * 1.1f, 40);
            Body.Throw(s.Carried(height) + UnityEngine.Random.insideUnitSphere * 0.7f + Vector3.up * Between(0, 0.8f), s.FallAxis * Between(0.8f, 2.6f) + UnityEngine.Random.insideUnitSphere * 2.2f);
            yield return Land(7);
            while (true) { Limp(); Body.Target.Lid = part % 2 == 0 ? 0 : 1.3f; yield return null; }
        }

        public void ClimbUp(StarTower s, Vector2 at, float yaw) { Perform(s, at, yaw, 0, Climbing(s)); }

        IEnumerator Climbing(StarTower s)
        {
            while (s.Now == StarTower.Beat.Plan) { if (s.Since < 1.3f) Look(s.Star); else { face = s.Boss.At; Watch(s.Boss); } yield return null; }
            Body.LoseHat(Vector3.up * 4.8f + s.Across * 0.8f);
            Body.Jump(2.4f);
            while (s.Now < StarTower.Beat.Climb) { Vector3 top = s.TopNow; face = new Vector2(top.x, top.z); Look(Up(face.Value, s.Since * 1.2f)); Amazed(); yield return null; }
            // Straight up the front, over everybody.
            float seconds = s.ClimbSeconds;
            Vector3 from = Up(At, 0);
            for (float t = 0; t < 1; t += dt / seconds)
            {
                float run = Kit.Smooth(t / 0.16f), y = Mathf.Lerp(0, s.Height, Kit.Smooth((t - 0.12f) / 0.88f)), a = 0.75f - 0.6f * t, wide = Mathf.Lerp(0.95f, 0.1f, Mathf.Pow(y / s.Height, 0.7f)) + 0.24f * Kit.Smooth((1 - t) * 6);
                Vector3 to = s.Bend(Mathf.Sin(a) * wide, y, Mathf.Cos(a) * wide), p = Vector3.Lerp(from, to, run);
                Body.At = new Vector2(p.x, p.z);
                float step = clock * 17;
                perch = p.y + Mathf.Abs(Mathf.Sin(step)) * 0.05f;
                Vector3 middle = s.Bend(0, y, 0);
                face = new Vector2(middle.x, middle.z) - s.Front * 0.2f;
                Body.Target.Loose = true;
                Body.Target.Stiff = 2.4f;
                Body.Target.Lean = V(14, Mathf.Sin(step) * 14, 0);
                Body.Target.Head = V(-30, 0, 0);
                Body.Target.Left = V(-0.13f, 0.4f + Mathf.Sin(step) * 0.17f, 0.22f); Body.Target.Right = V(0.13f, 0.4f - Mathf.Sin(step) * 0.17f, 0.22f);
                Body.Target.FootLeft = V(-0.12f, 0.07f - Mathf.Sin(step) * 0.09f, 0.08f); Body.Target.FootRight = V(0.12f, 0.07f + Mathf.Sin(step) * 0.09f, 0.08f);
                if (Chance < dt * 7) yard.Play("Step", Up(At, perch), 0.3f, 1.5f, 5, 0.05f);
                yield return null;
            }
            Body.Kick(Vector3.zero, Vector3.zero, -1.8f);
            float sneeze = 0;
            while (!s.LetsGo(s.Layers))
            {
                Vector3 p = s.TopNow;
                Body.At = new Vector2(p.x, p.z);
                perch = p.y;
                face = At + s.Front;
                Body.Target.Loose = true;
                float reach = s.Now == StarTower.Beat.Reach ? Kit.Smooth((s.Since - 0.35f) / 0.6f) : 0;
                Body.Target.FootLeft = V(-0.1f, 0.02f, 0.02f); Body.Target.FootRight = V(0.1f + 0.1f * reach, 0.02f + 0.16f * reach, 0.02f);
                if (s.Now <= StarTower.Beat.Reach)
                {
                    // Every millimetre counts.
                    float strain = Mathf.Sin(clock * 27) * 0.012f * reach;
                    Look(s.Star);
                    Body.Target.Scale = Vector3.Lerp(Vector3.one, V(0.93f, 1.13f, 0.93f), reach);
                    Body.Target.Hip = V(0.02f * reach, 0.045f * reach + strain, 0);
                    Body.Target.Lean = V(-4, 0, 30 * reach);
                    Body.Target.Left = V(-0.3f, 0.12f + Wave(6) * 0.05f, 0);
                    // All of him goes into this one arm.
                    Body.Target.Right = Vector3.Lerp(V(0.28f, 0.15f - Wave(6) * 0.05f, 0), V(0.38f, 0.56f + strain, 0.05f), reach);
                    Body.Target.Lid = 1.3f;
                }
                else
                {
                    sneeze = s.Now == StarTower.Beat.Sneeze ? s.Since : 3;
                    Vector3 eye = Quaternion.Euler(0, -Body.Yaw, 0) * (s.FlakeAt - Body.Head.position);
                    float gather = Kit.Smooth((sneeze - 1.4f) / 0.95f) * (sneeze < 2.42f ? 1 : 0), out_ = Mathf.Clamp01((sneeze - 2.42f) / 0.08f) * (1 - Kit.Smooth((sneeze - 2.6f) / 0.35f));
                    // Both eyes on the enemy.
                    Body.Gaze = new Vector2(eye.x * 90, sneeze < 1.05f ? -Mathf.Atan2(eye.y, eye.z) * Mathf.Rad2Deg : 30);
                    Body.Target.Head = V(sneeze < 1.05f ? -14 : -3 - gather * 30 + out_ * 58, 0, 0);
                    Body.Target.Lean = V(-gather * 15 + out_ * 42, 0, 0);
                    Body.Target.Scale = V(1 - 0.05f * gather, 1 + 0.09f * gather - 0.14f * out_, 1);
                    Body.Target.Lid = out_ > 0 ? 0 : Mathf.Lerp(1.4f, 0.35f, gather);
                    Body.Target.Brow = 0.02f; Body.Target.BrowTilt = 18 * gather;
                    Body.Target.Left = V(-0.27f, 0.2f + gather * 0.12f, 0.06f); Body.Target.Right = V(0.27f, 0.2f + gather * 0.12f, 0.06f);
                    Body.Target.Stiff = out_ > 0 ? 4 : 1.3f;
                    if (s.Now >= StarTower.Beat.Fall) { Amazed(); Arms(0.5f + Mathf.Sin(clock * 22) * 0.4f); }
                }
                yield return null;
            }
            float high = perch;
            perch = 0;
            Body.Throw(s.Carried(high) + Vector3.up * 1.5f, s.FallAxis * 4 + s.Across * 1.5f);
            while (true) { Limp(); yield return null; }
        }

        /// <summary>Rolls out of the way while nobody looks.</summary>
        public void MakeRoom(Vector3 centre, float radius)
        {
            Vector3 off = Body.Flight.Centre - centre;
            off.y = 0;
            if (off.magnitude < radius) Body.Flight.Centre += off.normalized * (radius - off.magnitude);
        }

        /// <summary>Under the snow, up to one hand.</summary>
        public void Buried(StarTower s, Vector2 at)
        {
            Perform(s, at, 0, 0, Digging(s));
            Ghost = true;
            Body.LoseHat(Vector3.down);
            Body.Yaw = Mathf.Atan2(s.Front.x, s.Front.y) * Mathf.Rad2Deg;
        }

        IEnumerator Digging(StarTower s)
        {
            Body.HoldRight = Quaternion.identity;
            after = () =>
            {
                // Between finger and thumb, face to the camera.
                s.Biscuit.gameObject.SetActive(s.Since < 3.05f && s.Since > 0.9f);
                Vector3 hand = Body.Hand(1);
                s.Biscuit.SetPositionAndRotation(hand + Vector3.up * 0.16f, Quaternion.LookRotation(-Up(s.Front, 0)) * Quaternion.Euler(0, Mathf.Sin(s.Since * 2.4f) * 22, Mathf.Sin(s.Since * 3) * 7));
                s.Biscuit.localScale = Vector3.one * 1.15f;
            };
            while (true)
            {
                float out_ = Kit.OutBack((s.Since - 0.95f) / 0.28f, 1.4f) * (1 - Kit.Smooth((s.Since - 2.7f) / 0.25f)), thumb = Kit.OutBack((s.Since - 3.55f) / 0.25f, 1.4f), up = Mathf.Max(out_, s.Since > 3.5f ? thumb : 0);
                perch = -0.26f + 0.2f * up;
                face = At + s.Front;
                Body.Target.Loose = true;
                Body.Target.Stiff = 2.5f;
                Body.Target.Lean = V(0, 0, 40);
                Body.Target.Head = V(20, 0, 30);
                Body.Target.Left = V(0, 0.1f, 0.15f);
                Body.Target.Right = Vector3.LerpUnclamped(V(0.1f, 0.12f, 0.1f), V(0.42f, 0.5f, 0.02f), up);
                yield return null;
            }
        }
    }
}
