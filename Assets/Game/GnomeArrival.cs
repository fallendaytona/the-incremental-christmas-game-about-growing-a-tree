using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Snowstar.Core;
using Random = UnityEngine.Random;

namespace Snowstar
{
    /// <summary>
    /// The scene in which the first team is delivered: a crate falls from the sky, bursts, and the staff lines up. Nearly.
    /// Runs as one iterator that waits for what really happens, so the physics may take their time.
    /// Everything is placed on a stage: across, up, and away from the tree.
    /// </summary>
    public class GnomeArrival
    {
        /// <summary>How many gnomes play in it. The last one is always late.</summary>
        public const int Cast = 6;
        const float Big = 2.1f, CrateAt = 8.6f, LineAt = 10.9f, Gap = 0.66f;

        public bool On { get; private set; }
        public Pose View { get; private set; } = Pose.identity;
        public float Fov { get; private set; } = 50;

        /// <summary>Set once it is time for that; the gnomes wait for them.</summary>
        public bool LateWakes, Salute, Work;
        /// <summary>Seconds since the late one ran into the line, or below 0.</summary>
        public float SinceCrash { get; private set; } = -1;

        readonly Gnomes yard;
        readonly Transform root, parachute;
        readonly Transform[] panels = new Transform[6];
        readonly Rigid box;
        readonly Light lantern;
        List<Gnome> cast;
        readonly List<Gnome> line = new List<Gnome>();
        IEnumerator run;
        Vector3 across, away;
        float dt, shake, chuteFor;
        Spring puff;
        Vector3 chuteAt, chuteSpeed;
        bool tied;

        public GnomeArrival(Gnomes yard, Transform parent)
        {
            this.yard = yard;
            root = Kit.Group("Staff delivery", parent);
            for (int i = 0; i < 6; i++) panels[i] = Kit.Make("Panel", GnomeParts.CratePanel(Mathf.Min(i, 4)), root);
            // Of all four walls, the one with the arrow text is upside down.
            Letter(panels[0], "THIS SIDE UP", 180);
            Letter(panels[1], "STAFF\n(ASSORTED)", 0);
            Letter(panels[2], "FRAGILE-ISH", 0);
            Letter(panels[3], "DO NOT FEED\nBEFORE 5 PM", 0);
            parachute = Kit.Make("Parachute", GnomeParts.Parachute(), parent);
            // The falling crate would be black against the sky.
            lantern = Kit.Group("Delivery light", parent).gameObject.AddComponent<Light>();
            lantern.color = new Color(1, 0.75f, 0.45f);
            lantern.range = 11;
            const float half = 0.45f * Big;
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++) corners[i] = new Vector3((i & 1) == 0 ? -half : half, (i & 2) == 0 ? -half : half, (i & 4) == 0 ? -half : half);
            box = new Rigid(corners, 0.72f, 0.26f, 0.8f) { Bumped = Slam };
            // It may tumble, but not out of the picture.
            box.Collide = r => { r.Speed.x *= 0.99f; r.Speed.z *= 0.99f; };
            Stop();
        }

        static void Letter(Transform panel, string text, float turn)
        {
            Transform t = Kit.Group("Letters", panel, new Vector3(0, 0.48f, 0.056f));
            t.localRotation = Quaternion.Euler(0, 180, turn);
            var letters = t.gameObject.AddComponent<TextMesh>();
            letters.font = Kit.Letters;
            letters.fontSize = 64;
            letters.characterSize = 0.0135f;
            letters.anchor = TextAnchor.MiddleCenter;
            letters.alignment = TextAlignment.Center;
            letters.text = text;
            Kit.Ink.mainTexture = Kit.Letters.material.mainTexture;
            letters.GetComponent<MeshRenderer>().sharedMaterial = Kit.Ink;
        }

        public void Start(List<Gnome> staff)
        {
            cast = staff;
            line.Clear();
            On = true;
            LateWakes = Salute = Work = false;
            SinceCrash = -1;
            shake = 0;
            away = yard.Stage(CrateAt, LineAt + 4, out across);
            for (int i = 0; i < 6; i++) Gnomes.SetPanel(panels[i], root, i);
            // The sixth is the floor, which is seen from below.
            panels[5].localPosition = new Vector3(0, -0.01f, -0.44f);
            panels[5].localRotation = Quaternion.Euler(90, 0, 0);
            root.localScale = Vector3.one * Big;
            box.Throw(Place(0.2f, 25, CrateAt), Quaternion.LookRotation(away) * Quaternion.Euler(24, 20, -16), Vector3.down * 9, new Vector3(0.5f, 0.35f, 0.4f));
            box.Ground = yard.Floor;
            puff = default;
            chuteFor = 0;
            tied = false;
            root.gameObject.SetActive(true);
            parachute.gameObject.SetActive(false);
            lantern.enabled = true;
            Show();
            run = Run();
            Shot(Place(1.7f, 0.45f, CrateAt + 5), box.Centre, 60);
        }

        public void Stop()
        {
            On = false;
            run = null;
            lantern.enabled = false;
            root.gameObject.SetActive(false);
            parachute.gameObject.SetActive(false);
        }

        public void Tick(float step)
        {
            dt = step;
            shake = Mathf.Lerp(shake, 0, Kit.Damp(5, dt));
            if (SinceCrash >= 0) SinceCrash += dt;
            Chute();
            if (!run.MoveNext()) On = false;
        }

        // ---- Places ----

        public Vector3 Place(float x, float y, float z) { return across * x + Vector3.up * y + away * z; }
        Vector2 Flat(float x, float z) { Vector3 p = Place(x, 0, z); return new Vector2(p.x, p.z); }
        /// <summary>Where a gnome stands in line. The late one's place is at the end, further out.</summary>
        public Vector2 InLine(int i) { return Flat(LineX(i), LineAt); }
        float LineX(int i) { return (i - (cast.Count - 1) * 0.5f) * Gap; }
        /// <summary>Hands out places from left to right as they lie in the heap, so that nobody has to cross.</summary>
        public int PlaceOf(Gnome g)
        {
            if (line.Count == 0)
            {
                line.AddRange(cast);
                line.RemoveAt(line.Count - 1);
                line.Sort((a, b) => Vector2.Dot(a.At, new Vector2(across.x, across.z)).CompareTo(Vector2.Dot(b.At, new Vector2(across.x, across.z))));
            }
            return line.IndexOf(g);
        }

        public Vector2 Front { get { return new Vector2(away.x, away.z); } }
        public Vector3 Across { get { return across; } }
        public bool IsLate(Gnome g) { return g == cast[cast.Count - 1]; }
        public int Count { get { return cast.Count; } }

        /// <summary>The late one has reached the line.</summary>
        public void Crash()
        {
            if (SinceCrash >= 0) return;
            SinceCrash = 0;
            shake = 0.35f;
        }

        // ---- The scene ----

        IEnumerator Run()
        {
            // 1. Out of the night sky. The parachute opens, for a moment.
            Vector3 aim = box.Centre;
            float time = 0;
            while (time < 0.5f) { time += dt; Fall(); LookUp(9); yield return null; }
            tied = true;
            parachute.gameObject.SetActive(true);
            puff.Velocity = 9;
            yard.Play("Burst", box.Centre, 0.35f, 1.5f, 12);
            for (time = 0; time < 0.85f; time += dt)
            {
                box.Speed = Vector3.Lerp(box.Speed, Vector3.down * 4, Kit.Damp(7, dt));
                box.Spin = Vector3.Lerp(box.Spin, new Vector3(Mathf.Sin(time * 5), 0, Mathf.Cos(time * 5)) * 0.7f, Kit.Damp(6, dt));
                Fall();
                LookUp(7);
                yield return null;
            }
            // The strings were on offer.
            tied = false;
            yard.Play("Spring", box.Centre, 0.6f, 0.7f, 12);
            chuteSpeed = Vector3.up * 9 + across * 3;
            box.Speed = Vector3.down * 12;
            box.Spin = new Vector3(1.6f, 0.4f, -1.1f);
            for (time = 0; !box.Still && time < 1.75f; time += dt) { Fall(); LookUp(13); yield return null; }

            // 2. Silence. Then something knocks.
            Vector3 there = box.Centre;
            cast[0].Body.Root.position = there + Vector3.up * 0.1f;
            for (time = 0; time < 0.35f; time += dt) { Fall(); Close(time); yield return null; }
            yard.Speak(cast[0], "GnomeHello", Words.GnomeHello);
            for (int knock = 0; knock < 3; knock++)
            {
                float hard = 0.8f + knock * 0.6f;
                box.Throw(box.Centre, box.Turn, Vector3.up * hard, new Vector3(Random.Range(-1f, 1f), Random.Range(-0.4f, 0.4f), Random.Range(-1f, 1f)) * hard);
                yard.Play("Wood", box.Centre, 0.4f + knock * 0.1f, 1.1f - knock * 0.08f, 6);
                shake = 0.05f * knock;
                for (float t = 0; t < 0.32f - knock * 0.035f; t += dt) { time += dt; Fall(); Close(time); yield return null; }
            }
            // Draws breath.
            for (float t = 0; t < 0.22f; t += dt)
            {
                time += dt;
                Fall();
                root.localScale = Vector3.one * Big * (1 - 0.07f * Kit.Smooth(t / 0.2f));
                Close(time);
                yield return null;
            }

            // 3. Everybody out, in no particular order.
            there = box.Centre;
            Open();
            lantern.enabled = false;
            for (time = 0; time < 1.95f; time += dt)
            {
                Vector3 from = Place(-0.9f + time * 0.25f, 1.15f, CrateAt + 6.4f - time * 0.35f);
                Shot(from, Vector3.Lerp(new Vector3(there.x, 1.1f, there.z), Place(0, 0.6f, LineAt - 1), Kit.Smooth(time / 1.9f)), 48);
                yield return null;
            }

            // 4. The line. One place stays empty.
            LateWakes = true;
            for (time = 0; time < 1.75f; time += dt)
            {
                float x = Mathf.Lerp(-1.5f, 0.25f, Kit.Smooth(time / 1.7f));
                Shot(Place(x, 0.62f, LineAt + 2.7f), Place(x + 0.35f, 0.56f, LineAt), 48);
                yield return null;
            }
            Salute = true;
            for (time = 0; time < 0.6f; time += dt) { Shot(Place(0.3f, 0.75f, LineAt + 3.7f + time * 0.15f), Place(0.1f, 0.6f, LineAt), 46); yield return null; }

            // 5. He makes it after all.
            for (time = 0; SinceCrash < 0 && time < 2.5f; time += dt) { Side(time); yield return null; }
            Crash();
            while (SinceCrash < 1.5f) { time += dt; Side(time); yield return null; }

            // 6. To work.
            Work = true;
            yard.Speak(cast[0], "GnomeWork", Words.GnomeWork, true);
            for (time = 0; time < 1.4f; time += dt)
            {
                float up = Kit.Smooth(time / 1.6f);
                Shot(Place(-0.6f, 1.2f + up * 3.4f, LineAt + 3.8f + up * 3.4f), Place(0, 0.6f + up * 1.6f, LineAt - 2 - up * 5), 52);
                yield return null;
            }

            void LookUp(float speed)
            {
                aim = Vector3.Lerp(aim, box.Centre + box.Speed * 0.05f, Kit.Damp(speed, dt));
                Shot(Place(1.7f, 0.45f, CrateAt + 5), aim, 60);
            }
            void Close(float t) { Shot(there + across * (2.2f - t * 0.15f) + away * (4.6f - t * 0.35f) + Vector3.down * (there.y - 0.55f), there + Vector3.up * 0.2f, 44); }
            void Side(float t) { Shot(Place(-3.7f - t * 0.1f, 0.62f, LineAt + 1.9f), Place(0.4f, 0.55f, LineAt - 0.1f), 50); }
        }

        void Shot(Vector3 from, Vector3 to, float fov)
        {
            if (yard.Shaking && shake > 0.002f)
            {
                float t = Time.time * 27;
                from += (across * (Mathf.PerlinNoise(t, 0) - 0.5f) + Vector3.up * (Mathf.PerlinNoise(0, t) - 0.5f)) * shake;
                from.y = Mathf.Max(0.2f, from.y);
            }
            View = new Pose(from, Quaternion.LookRotation(to - from));
            Fov = fov;
        }

        // ---- Crate and parachute ----

        void Fall()
        {
            box.Tick(dt);
            Show();
        }

        void Show()
        {
            // Lamps take over near the ground.
            lantern.intensity = Mathf.Lerp(1.5f, 26, (box.Centre.y - 2) / 9);
            lantern.transform.position = box.Centre + away * 2.6f + across * 1.2f + Vector3.down * 0.8f;
            root.SetPositionAndRotation(box.Centre - box.Turn * new Vector3(0, 0.48f * Big, 0), box.Turn);
        }

        void Slam(Vector3 at, float speed)
        {
            if (speed < 1.5f) return;
            float hard = Mathf.Clamp01(speed / 14);
            shake = Mathf.Max(shake, hard * 0.9f);
            yard.Play("Slam", at, 0.25f + hard * 0.75f, 1.15f - hard * 0.35f, 9);
            yard.Play("Rattle", at, hard * 0.4f, 0.8f, 6);
            int n = Mathf.RoundToInt(hard * 26);
            for (int i = 0; i < n; i++)
            {
                Vector3 way = Quaternion.Euler(0, i * 360f / n, 0) * Vector3.forward;
                yard.Puff(3, new Vector3(at.x, 0.15f, at.z) + way * 1.1f, 0.2f, way * (2 + hard * 4) + Vector3.up * 1.4f, 0.9f, 0.65f, 1.3f);
            }
        }

        void Open()
        {
            Vector3 at = box.Centre;
            shake = 0.4f;
            yard.Play("Burst", at, 0.6f, 0.9f, 8);
            yard.Play("Wood", at, 0.7f, 0.7f, 8);
            yard.Play("Spring", at, 0.4f, 1, 8);
            yard.Puff(60, at, 0.7f, Vector3.up * 1.6f, 3.4f, 0.6f, 1.2f);
            foreach (Transform p in panels)
            {
                Vector3 way = p.forward;
                yard.Toss(p, way * Random.Range(3f, 4.6f) + Vector3.up * Random.Range(2.5f, 4.5f), Random.Range(3.4f, 4.4f), Vector3.forward, p.right * Random.Range(120, 240) + Random.insideUnitSphere * 60);
            }
            root.gameObject.SetActive(false);
            for (int i = 0; i < cast.Count; i++)
            {
                float a = i * 2.4f + 0.6f, r = 0.36f;
                var from = new Vector2(at.x, at.z) + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r;
                Vector3 speed = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0) * Vector3.forward * Random.Range(0.5f, 1.3f) + away * Random.Range(0.3f, 1.2f) + Vector3.up * (3.6f + i * 0.45f);
                cast[i].Enter(this, i, from, 0.25f + (i % 3) * 0.3f, speed, Random.insideUnitSphere * 7 + across * 4);
            }
        }

        /// <summary>Hangs above the crate, and once it has torn off it leaves like a jellyfish.</summary>
        void Chute()
        {
            if (!parachute.gameObject.activeSelf) return;
            chuteFor += dt;
            float open = puff.To(1, 2.6f, 0.3f, dt), flap = 0;
            if (tied)
            {
                chuteAt = box.Centre + Vector3.up * 0.9f;
                chuteFor = 0;
            }
            else
            {
                flap = Mathf.Sin(chuteFor * 9) * 0.16f;
                chuteSpeed = Vector3.Lerp(chuteSpeed, new Vector3(1.5f, 1.6f, 0.6f) + across * Mathf.Sin(chuteFor * 2) * 2.4f, Kit.Damp(1.8f, dt));
                chuteAt += chuteSpeed * dt;
                if (chuteFor > 7) parachute.gameObject.SetActive(false);
            }
            float sway = Mathf.Sin(yard.Meeting * 4) * 9;
            parachute.SetPositionAndRotation(chuteAt, Quaternion.Euler(sway + flap * 60, yard.Meeting * 25, sway * 0.6f));
            float wide = Mathf.Max(0.05f, open) * (1 - flap) * 1.25f;
            parachute.localScale = new Vector3(wide, Mathf.Max(0.3f, 1.6f - open * 0.6f + flap) * 1.25f, wide);
        }
    }

    public partial class Gnome
    {
        /// <summary>Comes out of the crate in the arrival scene and plays its part.</summary>
        public void Enter(GnomeArrival scene, int part, Vector2 at, float height, Vector3 speed, Vector3 spin)
        {
            Reset(at, Between(0, 360));
            Do(Introduce(scene, part), OnStage);
            Body.Root.position += Vector3.up * height;
            Body.Throw(speed, spin);
        }

        IEnumerator Introduce(GnomeArrival scene, int part)
        {
            bool late = scene.IsLate(this);
            if (part % 2 == 1 || late) Body.LoseHat(Vector3.up * Between(3.5f, 5) + UnityEngine.Random.insideUnitSphere);
            if (part < 3) yard.Say("GnomeHit", Nose, 0.35f, Voice * 1.2f, 40);
            yield return Land(1.5f);
            if (late)
            {
                yield return Miss(scene);
                yield break;
            }

            yield return Rise(0.12f + part * 0.07f);
            int stand = scene.PlaceOf(this);
            Body.ReturnHat();
            if (part % 2 == 0) yield return Shake(0.3f);
            yield return Go(scene.InLine(stand), 3, 0.1f);
            // Into line with a stamp.
            Vector2 from = At, place = scene.InLine(stand);
            yield return For(0.16f, t => { Body.At = Vector2.Lerp(from, place, Kit.Smooth(t)); face = At + scene.Front; });
            Body.Jump(1.3f);
            float since = 0;
            while (!scene.Work && scene.SinceCrash < (scene.Count - 2 - stand) * 0.085f)
            {
                face = At + scene.Front;
                since = scene.Salute ? since + dt : 0;
                Attention(since - stand * 0.045f);
                yield return null;
            }
            // Dominoes: each one takes the next along.
            float side = -1;
            if (!scene.Work)
            {
                Body.LoseHat(Vector3.up * Between(2.6f, 4) + scene.Across * side * Between(0.4f, 1.4f));
                Body.Throw(scene.Across * side * Between(1.7f, 2.3f) + Vector3.up * Between(1.4f, 2), Vector3.Cross(Vector3.up, scene.Across * side) * Between(3.5f, 5.5f));
                yard.Say("GnomeHit", Nose, 0.35f, Voice, 40);
                yield return Land(3);
                while (!scene.Work) { Limp(); yield return null; }
                yield return Rise(0.05f);
            }
            Body.ReturnHat();
            Vector2 off = At.normalized * 2 + new Vector2(Between(-3, 3), Between(-3, 3));
            Body.Jump(1.8f);
            yield return Go(At + off, 3.2f, 0.4f);
        }

        /// <summary>In flight and at rest, until it lies still.</summary>
        IEnumerator Land(float most)
        {
            for (float t = 0; t < most && !Body.Flight.Still; t += dt) { Limp(); yield return null; }
        }

        /// <summary>Chest out, chin up. The salute comes when its time has come.</summary>
        void Attention(float salute)
        {
            Body.Target.Lean = V(-7, 0, 0);
            Body.Target.Hip.y = 0.012f;
            Body.Target.Head = V(-4, 0, 0);
            Body.Target.Left = V(-0.2f, -0.01f, 0); Body.Target.Right = V(0.2f, -0.01f, 0);
            Body.Target.Lid = 1.15f;
            Body.Target.Brow = 0.012f;
            Body.Gaze = Vector2.zero;
            if (salute <= 0) return;
            if (salute <= dt) { if (Job != GnomeJob.Porter && Job != GnomeJob.Boss) yard.Speak(this, "GnomeSalute", Words.GnomeSalute, true); Body.Kick(V(-60, 0, 0), Vector3.zero, 0.8f); }
            Body.Target.Stiff = 1.6f;
            Body.Target.Right = V(0.125f, 0.45f + Mathf.Sin(salute * 60) * 0.003f, 0.15f);
        }

        /// <summary>The one who overslept: wakes up, sees the line, runs, and cannot stop.</summary>
        IEnumerator Miss(GnomeArrival scene)
        {
            while (!scene.LateWakes) { Limp(); Body.Target.Lid = 0; yield return null; }
            yield return Rise(0.35f);
            Body.ReturnHat();
            yield return For(0.25f, t => { face = At + scene.Front; Body.Target.Lid = 1.45f; Body.Target.Brow = 0.028f; Arms(0.5f); });
            Vector2 post = scene.InLine(scene.Count - 1), next = scene.InLine(scene.Count - 2), way = (next - post).normalized, start = post - way * 1.9f;
            for (float t = 0; t < 2 && (start - At).magnitude > 0.25f; t += dt) { want = (start - At).normalized * 4.2f; goal = start; Flail(); yield return null; }
            // The boots stop. The rest does not.
            yard.Say("Ice", Foot, 0.3f, 1.3f, 40);
            Vector2 from = At;
            float slide = (post - from).magnitude / 4.4f;
            yield return For(slide, t =>
            {
                Body.At = Vector2.Lerp(from, post, t);
                face = At + way;
                Body.Target.Loose = true;
                Body.Target.FootLeft = V(-0.1f, 0.03f, 0.2f); Body.Target.FootRight = V(0.1f, 0.03f, 0.24f);
                Body.Target.Stiff = 1.6f;
                Body.Target.Lean = V(-26, 0, Mathf.Sin(clock * 20) * 8);
                Flail();
                if (Chance < dt * 30) yard.Puff(2, Foot + Up(way, 0) * 0.25f, 0.05f, Up(way, 1) * 0.8f, 0.4f, 0.16f, 0.5f);
            });
            scene.Crash();
            Body.Velocity = Vector2.zero;
            Body.Kick(V(260, 0, 0), V(200, 0, 0), -2);
            yard.Say("Thud", Foot, 0.4f, 1.2f, 40);
            yield return For(0.55f, t => { face = At + way; Body.Target.Lid = 1.4f; Body.Target.Brow = 0.028f; Body.Target.Left = V(-0.12f, 0.3f, 0.2f); Body.Target.Right = V(0.12f, 0.3f, 0.2f); });
            // Looks at the heap, looks ahead, and does what everybody else did.
            float since = 0;
            while (!scene.Work)
            {
                since += dt;
                face = At + scene.Front;
                if (since > 0.25f) Attention(since - 0.4f);
                yield return null;
            }
            yield return For(0.5f, t => { face = At + scene.Front; Attention(2); });
            Body.Jump(1.8f);
            yield return Go(At + At.normalized * 2 - way * 2, 3.2f, 0.4f);

            void Flail()
            {
                float a = clock * 24;
                Body.Target.Swing = 0;
                Body.Target.Left = V(-0.32f, 0.36f + Mathf.Sin(a) * 0.18f, Mathf.Cos(a) * 0.14f);
                Body.Target.Right = V(0.32f, 0.36f - Mathf.Sin(a) * 0.18f, -Mathf.Cos(a) * 0.14f);
                Body.Target.Lid = 1.45f; Body.Target.Brow = 0.028f; Body.Target.BrowTilt = 20;
            }
        }
    }
}
