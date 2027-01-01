using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>
    /// The end of the season. The tree has touched the star; the crew comes to look at it, burns its targets, and says thank you
    /// to the one who did the pushing. Then everybody has to be in the photograph.
    /// </summary>
    public class GnomeFinale : GnomeScene
    {
        public enum Beat { Gather, Wonder, Boss, Burn, Cheer, Thanks, Squeeze, Pose, Photo }

        /// <summary>The leaning one lets go this long after the camera starts to beep, and the shutter takes a little longer.</summary>
        const float LeansAt = 2, ShutterAt = 2.75f;
        /// <summary>Where the tripod stands, in front of the middle of the stage.</summary>
        public const float LensAt = 4.35f;
        /// <summary>The picture is taken to the notice board in the office, which is a few times larger than life and far below the snow.</summary>
        const float PrintSize = 8, Office = -160;
        /// <summary>The material of the picture fades close to other things, so it lies this far in front of its card.</summary>
        const float PrintGap = 0.06f;

        public Beat Now { get; private set; }
        public float Since { get; private set; }
        /// <summary>The one at the back who will not be able to stand still.</summary>
        public Gnome Leaner { get; private set; }
        public Transform Report { get; private set; }
        public Transform Parcel { get; private set; }
        public Transform Mitten { get; private set; }
        public Vector3 Eye { get; private set; }
        public Vector3 Fire { get { return barrel.Mouth; } }
        public Vector3 Star { get { return TreeView.StarPosition; } }

        readonly List<Gnome> crowd = new List<Gnome>();
        FireBarrel barrel;
        Transform crate, tripod, board, border, picture, pin;
        readonly List<Transform> writing = new List<Transform>();
        Light starlight, key, flash, office;
        Camera lens;
        RenderTexture film;
        Material print;
        float beep, motes;

        public GnomeFinale(Gnomes yard) : base(yard, "Finale") { }

        protected override void Build()
        {
            barrel = new FireBarrel(Thing("Fire barrel", GnomeStageProps.Barrel()));
            Report = Thing("Report", GnomeStageProps.Report());
            Write(Report, "TARGETS", new Vector3(0, 0.11f, -0.0055f), 0.0075f);
            Write(Report, "more", new Vector3(0, 0, -0.0055f), 0.0085f);
            Parcel = Thing("Parcel", GnomeParts.Gift(2));
            Mitten = Thing("Mitten", GnomeStageProps.Mitten());
            crate = Thing("Podium", GnomeStageProps.Box());
            tripod = Thing("Tripod", GnomeStageProps.Tripod());
            starlight = Lamp("Light of the star", new Color(1, 0.86f, 0.58f), 9);
            key = Lamp("Key light", new Color(1, 0.72f, 0.44f), 12);
            flash = Lamp("Flash", new Color(1, 0.9f, 0.72f), 16);

            board = Thing("Notice board", GnomeStageProps.NoticeBoard());
            border = Thing("Photograph", GnomeStageProps.Border());
            pin = Thing("Pin", GnomeStageProps.Pin());
            print = new Material(Kit.Soft);
            var sheet = new Mesh { name = "Picture" };
            sheet.vertices = new[] { new Vector3(-0.8f, -0.45f, 0), new Vector3(-0.8f, 0.45f, 0), new Vector3(0.8f, 0.45f, 0), new Vector3(0.8f, -0.45f, 0) };
            sheet.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            sheet.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            sheet.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            sheet.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            picture = Kit.Make("Picture", sheet, border, Vector3.back * PrintGap, print);
            office = Lamp("Desk lamp", new Color(1, 0.84f, 0.62f), 40);
            var ink = new Material(Kit.Ink);
            ink.SetColor("_Ink", new Color(0.05f, 0.09f, 0.32f, 1));
            Scribble("the whole damn family", new Vector3(-0.05f, -0.565f, -0.012f), 0.0165f, ink);
            Scribble("(take 14)", new Vector3(0.56f, -0.665f, -0.012f), 0.0105f, ink);

            lens = Kit.Group("Lens", root).gameObject.AddComponent<Camera>();
            lens.enabled = false;
            lens.nearClipPlane = 0.06f;
            lens.farClipPlane = 1600;
            lens.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        }

        /// <summary>Handwriting: every letter by itself, none of them straight.</summary>
        void Scribble(string english, Vector3 middle, float size, Material ink)
        {
            string text = Lang.T(english);
            var random = new System.Random(text.Length);
            Kit.Letters.RequestCharactersInTexture(text, 64);
            var wide = new float[text.Length];
            float all = 0;
            for (int i = 0; i < text.Length; i++) { CharacterInfo c; Kit.Letters.GetCharacterInfo(text[i], out c, 64); all += wide[i] = c.advance * size * 0.1f * (text[i] == ' ' ? 1.3f : 1.08f); }
            float x = -all * 0.5f;
            for (int i = 0; i < text.Length; i++)
            {
                float a = (float)random.NextDouble() - 0.5f, b = (float)random.NextDouble() - 0.5f;
                if (text[i] != ' ')
                {
                    TextMesh letter = Write(border, text[i].ToString(), middle + new Vector3(x + wide[i] * 0.5f, x * 0.035f + a * size * 0.5f, 0), size * (1 + b * 0.16f), 0, TextAnchor.MiddleCenter, ink);
                    letter.fontStyle = FontStyle.Italic;
                    letter.transform.localRotation = Quaternion.Euler(0, 0, a * 13 + 2);
                    ink.mainTexture = Kit.Letters.material.mainTexture;
                    writing.Add(letter.transform);
                }
                x += wide[i];
            }
        }

        protected override void Enter()
        {
            Now = Beat.Gather;
            Since = beep = motes = 0;
            // Just outside the branches: from here the star can be seen, and the lights of the tree hang overhead.
            TakeStage(Mathf.Clamp(yard.CrownRadius + 5.5f, 11, yard.Wall - 10), 5.5f, 5, 9);
            barrel.Light(Spot(-0.35f, 0, 0.35f), 0.3f);
            starlight.intensity = flash.intensity = office.intensity = 0;
            key.transform.position = Spot(2.6f, 3.2f, 4.2f);
            key.intensity = 6;
            crowd.Clear();
            foreach (Gnome g in cast) if (g != Boss && g != Smallest) crowd.Add(g);
            Leaner = crowd[crowd.Count - 1];
            Boss.Lead(this, Mark(4.4f, -1.2f), Mark(0.62f, 0.05f));
            Smallest.Follow(this, Mark(-5, 0.9f), Mark(-1.55f, 0.35f));
            for (int i = 0; i < crowd.Count; i++)
            {
                Vector2 post = Around(i), from = post + (post - Mark(0, 0.5f)).normalized * Random.Range(2.6f, 4.2f);
                crowd[i].Come(this, i, from, post);
            }
        }

        protected override void Clear()
        {
            barrel.Clear();
            lens.targetTexture = null;
            if (film != null) { film.Release(); UnityEngine.Object.Destroy(film); film = null; }
        }

        protected override void Always()
        {
            Since += dt;
            barrel.Tick(dt);
            flash.intensity = Mathf.Lerp(flash.intensity, 0, Kit.Damp(5, dt));
            if (Now == Beat.Wonder || Now == Beat.Boss)
            {
                // Star dust.
                motes += dt * 14;
                while (motes > 1) { motes--; glow.Spawn(Spot(Random.Range(-3f, 3), Random.Range(1.6f, 3.4f), Random.Range(-1.6f, 1.6f)), new Vector3(Random.Range(-0.15f, 0.15f), -0.35f, 0), Random.Range(0.02f, 0.05f), Random.Range(1.5f, 2.6f), new Color(1, 0.85f, 0.5f, 0.9f)); }
            }
        }

        // ---- Places ----

        /// <summary>A half circle around the fire, open towards the camera, in up to three rows.</summary>
        Vector2 Around(int i)
        {
            int row = 0, n = crowd.Count, first = Mathf.Min(n, 9);
            if (i >= 9) { i -= 9; row = 1; first = Mathf.Min(n - 9, 10); }
            if (row == 1 && i >= 10) { i -= 10; row = 2; first = n - 19; }
            float a = Mathf.PI * (first == 1 ? 0.5f : (i + 0.5f) / first), r = 1.95f + row * 0.62f;
            return Mark(Mathf.Cos(a) * r * 1.12f, 0.35f - Mathf.Sin(a) * r * 0.8f);
        }

        /// <summary>Three rows for the photograph. The further back, the higher.</summary>
        public Vector2 InThePicture(int i, out float height)
        {
            if (crowd[i] == Leaner) { height = 0.82f; return Mark(0.95f, -1.15f); }
            int n = crowd.Count - 1, row = i * 3 / n, from = (row * n + 2) / 3, to = ((row + 1) * n + 2) / 3;
            height = row * 0.2f;
            // The middle of the front row belongs to the boss and the smallest.
            float x = (i - from - (to - from - 1) * 0.5f) * 0.5f;
            if (row == 0) x += x >= 0 ? 0.42f : -0.42f;
            return Mark(x, 0.65f - row * 0.52f);
        }

        /// <summary>Two rows behind the smallest, when he makes his speech.</summary>
        public Vector2 InTheBack(int i)
        {
            int row = i % 2, k = i / 2, side = k % 2 == 0 ? 1 : -1;
            return Mark(side * (0.36f + k / 2 * 0.54f + row * 0.27f), 0.75f - row * 0.6f);
        }

        /// <summary>It spreads from the one at the back. Below 0 are the two in the middle of the front row.</summary>
        public bool Falls(int i)
        {
            if (Now != Beat.Pose) return false;
            if (i >= 0 && crowd[i] == Leaner) return Since > LeansAt;
            float height;
            Vector2 at = i < 0 ? Mark(0, 1) : InThePicture(i, out height);
            return Since > LeansAt + 0.2f + (at - Mark(0.95f, -1)).magnitude * 0.13f;
        }

        void Cue(Beat beat) { Now = beat; Since = 0; }

        // ---- The story ----

        protected override IEnumerator Run()
        {
            float at = 0, was;
            // 1. They come from all sides, hats in their hands, and for once nobody says a word.
            yield return Take(3.8f, t =>
            {
                float k = Kit.Smooth(t);
                Shot(Spot(-1.5f + k * 0.9f, 0.62f + k * 0.25f, 5.6f - k * 1.1f), Spot(-0.1f, 0.95f + k * 0.12f, -0.3f), 50);
            });
            // 2. What they are looking at.
            Cue(Beat.Wonder);
            yield return Take(2.8f, t =>
            {
                Sweep(t);
                // From within the circle, along the faces.
                float a = Mathf.Lerp(142, 78, Kit.Smooth(t)) * Mathf.Deg2Rad;
                Shot(Spot(-Mathf.Cos(a) * 0.3f, 0.86f, -0.05f), Spot(Mathf.Cos(a) * 2.1f, 0.82f, 0.35f - Mathf.Sin(a) * 1.6f), 44);
            });
            yield return Take(2.7f, t =>
            {
                Unfog();
                float k = Kit.Smooth(t * 1.25f - 0.05f);
                Vector3 from = Spot(0.25f, 0.75f, 3.2f), low = (Spot(0, 1.5f, -2) - from).normalized, high = (Star - from).normalized;
                Shot(from, from + Vector3.Slerp(low, high, k * 0.96f), 58);
            });
            // 3. The targets have been met.
            Cue(Beat.Boss);
            at = 0;
            yield return Take(3, t =>
            {
                was = at; at = t * 3;
                if (Passed(1.75f)) yard.Line(Boss, "GnomeIdle", "Target... met.", 0.5f);
                Shot(Spot(-0.75f + t * 0.1f, 0.88f, 2.7f - t * 0.25f), Spot(0.25f, 0.74f, 0.1f), 42);
            });
            Cue(Beat.Burn);
            Vector3 hand = Report.position;
            Quaternion turn = Report.rotation;
            yard.Line(Boss, "GnomeWork", "Ah, fuck it.", 0.8f);
            bool burns = false;
            yield return Take(1.6f, t =>
            {
                // Over the shoulder and into the fire.
                float k = Mathf.Clamp01((Since - 0.32f) / 0.6f);
                if (Since > 0.32f && !burns)
                {
                    Report.SetParent(root, true);
                    Report.SetPositionAndRotation(Vector3.Lerp(hand, barrel.Mouth + Vector3.down * 0.12f, k) + Vector3.up * (k * (1 - k) * 3), turn * Quaternion.Euler(-560 * k, 40 * k, 0));
                }
                else if (!burns) { hand = Report.position; turn = Report.rotation; }
                if (k >= 1 && !burns)
                {
                    burns = true;
                    Report.gameObject.SetActive(false);
                    barrel.Feed();
                    yard.Play("Burst", Fire, 0.7f, 0.7f, 7);
                    yard.Play("Paper", Fire, 0.5f, 0.7f, 6);
                }
                Shot(Spot(-0.95f, 0.95f, 3.1f), Spot(0.12f, 0.9f, 0.1f), 45);
            });
            Cue(Beat.Cheer);
            yard.Play("GnomeCheer", Spot(0, 1, 0), 0.8f, 1, 9);
            for (int i = 0; i < 5 && i < crowd.Count; i++) yard.Play("GnomeCheer", crowd[i].Body.Head.position, 0.45f, crowd[i].Voice, 7, 0);
            yield return Take(1.8f, t => Shot(Spot(-0.5f + t * 0.5f, 0.45f + t * 0.2f, 4.4f + t * 0.4f), Spot(0, 1.12f, -0.2f), 54));

            // 4. Somebody wants to say something to you. The camera is the player now.
            Cue(Beat.Thanks);
            // He has been on his way for a moment.
            Since = 0.6f;
            barrel.Light(Spot(-3.1f, 0, -0.6f), 0.6f);
            key.transform.position = Spot(1.5f, 2.3f, 4.8f);
            at = 0;
            yield return Take(6.3f, t => Speech(0.6f + t * 6.3f));
            // The others are no help.
            yield return Take(2.1f, t =>
            {
                Speech(6.9f + t * 2.1f);
                Shot(Spot(0.55f, 0.86f, 2.55f), Spot(0.85f, 0.72f, 0.5f), 38);
            });
            yield return Take(4.2f, t => Speech(9 + t * 4.2f));

            // 5. The photograph.
            Cue(Beat.Squeeze);
            Parcel.gameObject.SetActive(false);
            Mitten.gameObject.SetActive(false);
            Put(tripod, Spot(0, 0, LensAt), Quaternion.LookRotation(-away));
            Put(crate, Spot(0.95f, 0, -1.15f), Quaternion.LookRotation(away), 0.82f);
            key.transform.position = Spot(-1.8f, 2.8f, 4.4f);
            key.intensity = 11;
            barrel.Light(Spot(2.95f, 0, -1.1f), 0.5f);
            yard.Line(Boss, "GnomeWork", "Ten seconds! Everybody squeeze in!", 0.8f);
            yield return Take(2.2f, t => { Beep(0.5f); Shot(Spot(0.8f - t * 0.12f, 1.35f, 6.35f - t * 0.15f), Spot(-0.05f, 0.9f, 1), 48); });
            Cue(Beat.Pose);
            tripod.gameObject.SetActive(false);
            at = 0;
            while (Since < ShutterAt)
            {
                was = at; at = Since;
                Beep(Mathf.Lerp(0.42f, 0.09f, Since / LeansAt));
                if (Passed(0.45f)) yard.Line(Boss, "GnomeIdle", "Nobody. Move.");
                if (Passed(LeansAt + 0.12f)) yard.Line(Leaner, "GnomeHit", "Oh, bollocks...", 0.9f);
                Through();
                if (was < ShutterAt - 0.1f && at >= ShutterAt - 0.1f)
                {
                    // Warm, and gone again before it could dazzle anybody.
                    flash.transform.position = Spot(0.4f, 1.9f, 4.3f);
                    flash.intensity = 13;
                    yard.Play("Pop", Spot(0, 1.1f, 5), 0.9f, 1.3f, 6);
                    yard.Play("Click", Spot(0, 1.1f, 5), 1, 0.8f, 6);
                }
                yield return null;
            }
            Expose();
            Cue(Beat.Photo);
            yard.Play("Paper", Vector3.up * Office, 0.5f, 0.9f, 20);
            // 6. It hangs in the office to this day.
            Vector3 there = Vector3.up * Office;
            Quaternion hung = Quaternion.LookRotation(Vector3.forward) * Quaternion.Euler(0, 0, -2.4f);
            Put(board, there, Quaternion.identity, PrintSize);
            office.transform.position = there + new Vector3(-6, 9, -13);
            office.intensity = 420;
            bool pinned = false;
            yield return Take(3.4f, t =>
            {
                // Starts as the same picture that was just seen, and only then turns out to be one.
                float s = t * 3.4f, back = Kit.OutBack((s - 0.12f) / 0.75f, 0.9f);
                Put(border, there + new Vector3(0, 0.1f * PrintSize, -0.1f * PrintSize), Quaternion.SlerpUnclamped(Quaternion.identity, hung, back), PrintSize);
                if (s > 0.75f)
                {
                    float drop = Kit.In((s - 0.75f) / 0.12f);
                    Put(pin, border.TransformPoint(0, 0.487f, -0.012f - 0.25f * (1 - drop)), border.rotation, PrintSize * 1.25f);
                    if (drop >= 1 && !pinned) { pinned = true; yard.Play("Wood", pin.position, 0.7f, 1.4f, 20); }
                }
                float close = 0.45f * PrintSize / Mathf.Tan(23 * Mathf.Deg2Rad), far = 0.94f * PrintSize / Mathf.Tan(23 * Mathf.Deg2Rad) * (1 - 0.03f * t);
                Vector3 middle = there + new Vector3(0, 0.1f * PrintSize, 0);
                Shot(Vector3.LerpUnclamped(middle, middle + Vector3.down * 0.1f * PrintSize, back) + Vector3.back * Mathf.LerpUnclamped(close + (0.1f + PrintGap) * PrintSize, far, back), Vector3.LerpUnclamped(middle, middle + Vector3.down * 0.1f * PrintSize, back), 46);
            });

            bool Passed(float moment) { return was < moment && at >= moment; }

            void Sweep(float t)
            {
                // The light of the star goes over their faces.
                starlight.transform.position = Spot(Mathf.Lerp(-3.4f, 3.2f, t), 2.3f, 0);
                starlight.intensity = 11 * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
            }
            void Unfog()
            {
                starlight.transform.position = Spot(0, 3, 1);
                starlight.intensity = 6;
                // The air is clear tonight: from below, the fog would swallow most of the tree.
                RenderSettings.fogDensity = 0.0012f;
            }
        }

        /// <summary>One line after the other, as seen by somebody who goes down on one knee.</summary>
        void Speech(float at)
        {
            float before = at - dt;
            starlight.intensity = 0;
            Vector3 beside = Smallest.Body.Root.position + across * 0.3f + Vector3.up * 0.78f;
            if (Passed(3.55f)) yard.Line(Smallest, "GnomeIdle", "Made you something.", 0.5f, beside);
            if (Passed(5.6f)) yard.Line(Smallest, "GnomeIdle", "Yeah, it's... small.", 0.5f, beside);
            if (Passed(7)) yard.Line(Smallest, "GnomeWork", "You're the best damn... the tall one.", 0.6f, beside);
            if (Passed(9.3f)) yard.Line(Smallest, "GnomeHit", "We're... ah, shit.", 0.5f, beside);
            if (Passed(10.75f)) yard.Line(Smallest, "GnomeHello", "Merry Christmas.", 0.6f, beside);
            if (Passed(4.45f))
            {
                yard.Play("Pop", Parcel.position, 0.6f, 1.2f, 4);
                yard.Play("Paper", Parcel.position, 0.6f, 1.1f, 4);
                for (int i = 0; i < 26; i++) glow.Spawn(Parcel.position, Random.insideUnitSphere * 0.9f + Vector3.up * 0.7f, Random.Range(0.03f, 0.09f), Random.Range(0.4f, 0.9f), new Color(1, 0.85f, 0.5f, 0.9f));
            }
            // Down to where the conversation takes place.
            float kneel = Kit.Smooth((at - 1.1f) / 1.7f), breathe = Mathf.Sin(at * 1.7f) * 0.008f;
            Eye = Spot(0.02f, Mathf.Lerp(1.68f, 0.84f, kneel) + breathe, Mathf.Lerp(4.5f, 4.2f, kneel));
            Vector3 face = Smallest.Body.Head.position + Vector3.down * 0.03f, low = Vector3.Lerp(Smallest.Body.Root.position + Vector3.up * 0.5f, face, kneel);
            Shot(Eye, Vector3.Lerp(low, Spot(0, 0.75f, 0), 0.12f), Mathf.Lerp(56, 45, Kit.Smooth((at - 2.5f) / 2)));

            bool Passed(float moment) { return before < moment && at >= moment; }
        }

        void Beep(float pause)
        {
            beep -= dt;
            if (beep > 0) return;
            beep = pause;
            yard.Play("Click", Spot(0, 1.1f, 5), 0.5f, 2.1f, 6, 0.02f);
        }

        /// <summary>The view through the lens.</summary>
        void Through() { Shot(Spot(0, 0.72f, LensAt), Spot(0, 0.72f + LensAt * 0.24f, 0), 62); }

        /// <summary>Takes the picture: exactly what the camera sees at this moment.</summary>
        void Expose()
        {
            if (film == null) film = new RenderTexture(1600, 900, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 4, name = "Film" };
            Through();
            lens.transform.SetPositionAndRotation(View.position, View.rotation);
            lens.fieldOfView = Fov;
            lens.aspect = 16f / 9;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = film };
            RenderPipeline.SubmitRenderRequest(lens, request);
            print.mainTexture = film;
        }
    }

    public partial class Gnome
    {
        Transform ownHat;

        /// <summary>Takes the hat off and holds it in front of the belly, politely. It has no other place to be, so it is put there after each step of the body.</summary>
        void HatInHand()
        {
            if (Body.Hat != GnomeBody.HatState.On) return;
            if (ownHat == null) ownHat = Body.Head.Find("Hat");
            if (ownHat == null) return;
            ownHat.position = (Body.Hand(0) + Body.Hand(1)) * 0.5f + Body.Trunk.forward * 0.09f * Body.Look.Size - Body.Trunk.up * 0.05f * Body.Look.Size;
            ownHat.rotation = Body.Trunk.rotation * Quaternion.Euler(24, 0, 0);
            ownHat.localScale = Vector3.one * 0.8f;
        }

        void Humble()
        {
            Body.Target.Left = V(-0.1f, 0.13f, 0.22f); Body.Target.Right = V(0.1f, 0.13f, 0.22f);
            Body.Target.Swing = 0;
        }

        /// <summary>Looks up as far as a neck without a hat can go.</summary>
        void Marvel(GnomeFinale s)
        {
            // The eyes do the rest, or the beard would hide the face.
            // The star stands almost straight above.
            Look(Body.Head.position + Up(s.Front * 3, 8));
            Body.Target.Head.x = Mathf.Max(Body.Target.Head.x, -20);
            Body.Target.Lean = V(-7, 0, 0);
            Body.Target.Lid = 1.25f;
            Body.Target.Brow = 0.02f; Body.Target.BrowTilt = 13;
        }

        // ---- The crew ----

        public void Come(GnomeFinale s, int part, Vector2 from, Vector2 post) { Perform(s, from, 0, 0, Coming(s, part, post)); Body.Yaw = Mathf.Atan2(post.x - from.x, post.y - from.y) * Mathf.Rad2Deg; }

        IEnumerator Coming(GnomeFinale s, int part, Vector2 post)
        {
            after = HatInHand;
            float late = part * 0.618f % 1 * 0.9f;
            for (float t = 0; t < late; t += dt) { Humble(); yield return null; }
            Vector2 fire = new Vector2(s.Fire.x, s.Fire.z);
            for (float t = 0; (post - At).magnitude > 0.06f && t < 5; t += dt)
            {
                Vector2 way = post - At;
                Stride(way.normalized * Mathf.Min(1.45f, 0.1f + way.magnitude * 2.5f));
                Humble();
                Body.Target.Head = V(-12 * Kit.Smooth(2 - way.magnitude), 0, 0);
                yield return null;
            }
            while (s.Now < GnomeFinale.Beat.Boss)
            {
                face = fire + s.Front * 0.5f;
                Humble();
                Marvel(s);
                if (part % 4 == 1) Body.Target.Lid = 1.05f + Wave(3) * 0.1f;
                // The one who has something in his eye.
                if (part % 7 == 3 && s.Now == GnomeFinale.Beat.Wonder) { Body.Target.Right = V(0.055f + Wave(9) * 0.012f, 0.42f, 0.17f); Body.Target.Lid = 0.5f; }
                yield return null;
            }
            while (s.Now < GnomeFinale.Beat.Cheer) { face = fire; Humble(); Watch(s.Boss); if (s.Now == GnomeFinale.Beat.Burn && s.Since > 0.9f) Amazed(); yield return null; }
            yield return Jubilate(s, part);

            // Behind the smallest one, and very interested.
            Vector2 place = s.InTheBack(part);
            Body.Snap(place, Body.Yaw);
            after = null;
            float nudge = part % 4 == 0 ? 1 : part % 4 == 2 ? -1 : 0;
            while (s.Now == GnomeFinale.Beat.Thanks)
            {
                face = At + s.Front - s.Right * Vector2.Dot(At, s.Right) * 0.3f;
                Watch(s.Smallest);
                Body.Target.Head.z += Wave(0.9f) * 5;
                float t = s.Since;
                if (nudge != 0 && t > 6.8f && t < 9.2f)
                {
                    // An elbow for the neighbour: listen, he is doing it.
                    float n = Mathf.Max(0, Mathf.Sin((t - 6.8f) * 7 + part)) * 0.8f;
                    Body.Target.Lean = V(3, 0, -11 * n * nudge);
                    Body.Target.Head = V(0, 48 * nudge, 0);
                    Vector3 elbow = V(0.31f * nudge, 0.16f, 0.12f + 0.08f * n);
                    if (nudge > 0) Body.Target.Right = elbow; else Body.Target.Left = elbow;
                    Body.Target.Lid = 0.7f; Body.Target.Brow = 0.016f;
                }
                else if (part == 1 && t > 7.1f && t < 8.9f)
                {
                    // Blows his nose. The beard is right there.
                    float blow = t - 7.3f, honk = blow > 0.4f && blow < 1.15f ? 1 : 0;
                    Body.Target.Left = V(-0.045f, 0.36f, 0.2f); Body.Target.Right = V(0.045f, 0.36f, 0.2f);
                    Body.Target.Lean = V(8 + honk * 16, 0, honk * Mathf.Sin(clock * 55) * 3);
                    Body.Target.Head = V(12 + honk * 10, 0, 0);
                    Body.Target.Lid = 0; Body.Target.BrowTilt = 20; Body.Target.Brow = 0.02f;
                    Body.Target.Stiff = 2;
                    if (blow > 0.4f && blow - dt <= 0.4f) { yard.Play("Servo", Nose, 0.7f, 0.42f, 5); yard.Play("Rattle", Nose, 0.3f, 0.6f, 5); }
                    if (honk > 0 && Chance < dt * 22) yard.Steam(Nose, Up(Body.Heading, -0.5f) * 0.7f);
                }
                else if (part % 5 == 3 && t > 9.4f) { Body.Target.Right = V(0.055f + Wave(9) * 0.012f, 0.42f, 0.17f); Body.Target.Lid = 0.4f; Body.Target.BrowTilt = 18; }
                else if (t > 11.6f) { Applaud(0.35f); Body.Target.Lid = 0.6f; }
                yield return null;
            }

            // Into the picture, from wherever.
            float height;
            place = s.InThePicture(part, out height);
            bool leans = this == s.Leaner;
            float side = part * 0.618f % 1 * 3 - 1.5f;
            Body.Snap(place + s.Front * Between(0.2f, 0.9f) + s.Right * side, Body.Yaw);
            float held = 0;
            while (s.Now == GnomeFinale.Beat.Squeeze || s.Now == GnomeFinale.Beat.Pose && s.Since < 5)
            {
                held += dt;
                Vector2 way = place - At;
                perch = Mathf.MoveTowards(perch, way.magnitude < 0.6f ? height : 0, dt * 2.2f);
                if (way.magnitude > 0.05f) Stride(way.normalized * Mathf.Min(2.1f, way.magnitude * 3.5f));
                bool posing = s.Now == GnomeFinale.Beat.Pose || way.magnitude < 0.1f;
                if (posing) { face = At + s.Front; Gazing(s.Now == GnomeFinale.Beat.Pose ? s.Since : 0); }
                if (s.Now == GnomeFinale.Beat.Pose && s.Falls(part)) break;
                yield return null;
            }
            perch = 0;
            if (part % 3 == 0 || leans) yard.Say("GnomeHit", Nose, 0.4f, Voice * 1.1f, 40);
            Body.LoseHat(Up(s.Front, 0) * Between(0.4f, 1.6f) + Vector3.up * Between(2.4f, 3.8f) + s.Across * Between(-1, 1));
            Body.Throw(Up(s.Front, 0) * (leans ? 2.6f : Between(1.1f, 2)) + s.Across * Between(-0.9f, 0.9f) + Vector3.up * Between(1.1f, 2), Vector3.Cross(Vector3.up, Up(s.Front, 0)) * Between(2.6f, 4.2f) + UnityEngine.Random.insideUnitSphere * 1.6f);
            while (true) { Limp(); yield return null; }

            void Gazing(float t)
            {
                Look(s.Spot(0, 0.95f, GnomeFinale.LensAt));
                Body.Target.Lean = V(-3, 0, Wave(1.8f) * 4);
                Body.Target.Lid = 1.1f;
                if (leans)
                {
                    // Taller than everybody for once. It will not last.
                    float wobble = Mathf.Clamp01(t / 2);
                    Body.Target.Lean = V(-6 + wobble * 30 * Mathf.Sin(t * 5.2f), 0, Mathf.Sin(t * 7.3f) * 16 * wobble);
                    Body.Target.Hip = V(Mathf.Sin(t * 7.3f) * 0.05f * wobble, 0, Mathf.Sin(t * 5.2f) * 0.05f * wobble);
                    float a = t * 16;
                    Body.Target.Left = Vector3.Lerp(V(-0.2f, 0.6f, 0.05f), V(-0.33f, 0.34f + Mathf.Sin(a) * 0.19f, Mathf.Cos(a) * 0.17f), wobble * 1.6f);
                    Body.Target.Right = Vector3.Lerp(V(0.2f, 0.6f, 0.05f), V(0.33f, 0.34f - Mathf.Sin(a) * 0.19f, -Mathf.Cos(a) * 0.17f), wobble * 1.6f);
                    if (wobble > 0.4f) Amazed();
                    return;
                }
                switch (part % 5)
                {
                    // Bunny ears, a wave, thumbs up, arms around the neighbours, chest out.
                    case 0: Body.Target.Right = V(0.3f, 0.52f, 0.02f); Body.Target.Lid = 0.7f; break;
                    case 1: Body.Target.Left = V(-0.27f + Mathf.Sin(clock * 15) * 0.07f, 0.52f, 0.1f); break;
                    case 2: Body.Target.Right = V(0.2f, 0.33f, 0.26f); Body.Target.Head.z = 9; break;
                    case 3: Body.Target.Left = V(-0.36f, 0.3f, 0.04f); Body.Target.Right = V(0.36f, 0.3f, 0.04f); break;
                    default: Body.Target.Lean = V(-11, 0, 0); Body.Target.Left = V(-0.2f, 0.05f, 0.05f); Body.Target.Right = V(0.2f, 0.05f, 0.05f); break;
                }
            }
        }

        /// <summary>Hats up. They were in the hands anyway.</summary>
        IEnumerator Jubilate(GnomeFinale s, int part)
        {
            yield return For(0.05f + part % 5 * 0.06f, t => { Humble(); Body.Target.Hip.y = -0.07f; Body.Target.Scale = V(1.1f, 0.84f, 1.1f); Body.Target.Stiff = 1.8f; });
            after = null;
            Body.LoseHat(Vector3.up * Between(5, 7) + new Vector3(Between(-0.9f, 0.9f), 0, Between(-0.9f, 0.9f)));
            Body.Jump(Between(2.4f, 3.1f));
            while (s.Now == GnomeFinale.Beat.Cheer)
            {
                face = At + s.Front;
                Arms(0.8f + Wave(13) * 0.2f);
                Body.Target.Head = V(-14, 0, Wave(9) * 10);
                Body.Target.Lid = 0.6f; Body.Target.Brow = 0.02f;
                if (Body.Grounded && Chance < dt * 4) Body.Jump(Between(1.8f, 2.8f));
                yield return null;
            }
        }

        // ---- The boss ----

        public void Lead(GnomeFinale s, Vector2 from, Vector2 post) { Perform(s, from, 0, 0, Leading(s, post)); Body.Yaw = Mathf.Atan2(post.x - from.x, post.y - from.y) * Mathf.Rad2Deg; }

        IEnumerator Leading(GnomeFinale s, Vector2 post)
        {
            s.Report.gameObject.SetActive(true);
            s.Report.SetParent(Body.Trunk, false);
            s.Report.localScale = Vector3.one * 0.62f;
            Vector2 fire = new Vector2(s.Fire.x, s.Fire.z);
            for (float t = 0; (post - At).magnitude > 0.06f && t < 5; t += dt) { Vector2 way = post - At; Stride(way.normalized * Mathf.Min(1.5f, 0.1f + way.magnitude * 2.5f)); Holds(0); yield return null; }
            while (s.Now < GnomeFinale.Beat.Boss) { face = fire + s.Front * 0.9f; Marvel(s); Holds(0); yield return null; }
            while (s.Now == GnomeFinale.Beat.Boss)
            {
                float t = s.Since, down = Kit.Smooth((t - 0.75f) / 0.25f) * (1 - Kit.Smooth((t - 1.55f) / 0.25f)), sigh = Kit.Smooth((t - 2.5f) / 0.4f);
                face = At + s.Front * 0.8f - s.Right * 0.7f;
                // The tree. The paper. The tree.
                if (down < 0.5f) Marvel(s);
                Holds(down);
                if (down >= 0.5f) { Look(s.Report.position); Body.Target.Lid = 0.8f; }
                Body.Target.Hip.y -= 0.02f * sigh;
                Body.Target.Lean.x += 6 * sigh;
                if (sigh > 0) { Body.Target.Head = V(4, 0, 6 * sigh); Body.Target.Lid = 0.9f; Body.Target.Brow = 0.018f; }
                yield return null;
            }
            while (s.Now == GnomeFinale.Beat.Burn)
            {
                float t = s.Since;
                face = t < 0.6f ? At - s.Right * 0.6f + s.Front : fire;
                if (t < 0.32f)
                {
                    float wind = Kit.Smooth(t / 0.24f);
                    Holds(0);
                    s.Report.localPosition = Vector3.Lerp(V(-0.07f, 0.16f, 0.27f), V(0.22f, 0.36f, -0.02f), wind);
                    Body.Target.Right = s.Report.localPosition;
                    Body.Target.Left = V(-0.24f, 0.2f, 0.12f);
                    Body.Target.Lean = V(-6, 28 * wind, 0);
                    Body.Target.Stiff = 2.6f;
                }
                else if (t < 0.6f) { Body.Target.Right = V(-0.05f, 0.32f, 0.33f); Body.Target.Lean = V(14, -30, 0); Body.Target.Stiff = 3; }
                else
                {
                    // Dusts off the mittens.
                    float clap = Mathf.Abs(Mathf.Sin(clock * 9));
                    Body.Target.Left = V(-0.035f - clap * 0.06f, 0.2f, 0.27f); Body.Target.Right = V(0.035f + clap * 0.06f, 0.2f, 0.27f);
                    Look(s.Fire);
                    Body.Target.Lid = 0.7f; Body.Target.Brow = 0.014f;
                }
                yield return null;
            }
            yield return Jubilate(s, 0);
            Body.Snap(s.Mark(-0.95f, 1.35f), Body.Yaw);
            while (s.Now == GnomeFinale.Beat.Thanks)
            {
                face = s.Smallest.At + s.Front * 0.5f;
                Watch(s.Smallest);
                float t = s.Since;
                Body.Target.Left = V(-0.07f, 0.2f, 0.2f); Body.Target.Right = V(0.07f, 0.2f, 0.2f);
                Body.Target.BrowTilt = 15; Body.Target.Brow = 0.014f;
                // Mouths the words along, and then has to look away.
                if (t > 7.2f && t < 8.6f) Body.Target.Head.x += Mathf.Sin(t * 11) * 6;
                if (t > 10) { Body.Target.Right = V(0.055f + Wave(9) * 0.012f, 0.42f, 0.17f); Body.Target.Head.y -= 26; Body.Target.Lid = 0.4f; }
                yield return null;
            }
            // Presses the button and runs.
            Body.Snap(s.Mark(-0.42f, 4.2f), Body.Yaw);
            Vector2 place = s.Mark(0.3f, 0.95f);
            while (s.Now == GnomeFinale.Beat.Squeeze || !s.Falls(-1))
            {
                Vector2 way = place - At;
                if (s.Now == GnomeFinale.Beat.Squeeze && s.Since < 0.55f) { face = At + s.Front + s.Right * 0.5f; Look(s.Spot(0, 1.1f, GnomeFinale.LensAt)); Body.Target.Right = V(0.16f, 0.5f, 0.24f); }
                else if (way.magnitude > 0.06f) { Stride(way.normalized * Mathf.Min(3.2f, way.magnitude * 4)); Body.Target.Lean = V(12, 0, 0); }
                else
                {
                    face = At + s.Front;
                    Look(s.Spot(0, 0.95f, GnomeFinale.LensAt));
                    Body.Target.Lean = V(-10, 0, 0);
                    Body.Target.Left = V(-0.2f, 0.05f, 0.05f); Body.Target.Right = V(0.2f, 0.05f, 0.05f);
                    Body.Target.Lid = 1.1f;
                }
                yield return null;
            }
            yield return Fallen(s);

            void Holds(float reads)
            {
                Body.Target.Swing = 0.2f;
                s.Report.localPosition = Vector3.Lerp(V(-0.07f, 0.13f, 0.26f), V(-0.03f, 0.22f, 0.29f), reads);
                s.Report.localRotation = Quaternion.Euler(38, 10, 0);
                Body.Target.Left = s.Report.localPosition + V(-0.1f, -0.03f, -0.02f);
                Body.Target.Right = Vector3.Lerp(V(0.2f, 0.02f, 0.06f), s.Report.localPosition + V(0.1f, -0.03f, -0.02f), reads);
            }
        }

        IEnumerator Fallen(GnomeFinale s)
        {
            Body.LoseHat(Vector3.up * Between(2.4f, 3.8f) + s.Across * Between(-1, 1));
            Body.Throw(Up(s.Front, 0) * Between(1, 1.7f) + s.Across * Between(-0.6f, 0.6f) + Vector3.up * Between(1, 1.7f), Vector3.Cross(Vector3.up, Up(s.Front, 0)) * Between(2.4f, 3.6f) + UnityEngine.Random.insideUnitSphere);
            while (true) { Limp(); yield return null; }
        }

        // ---- The smallest one ----

        public void Follow(GnomeFinale s, Vector2 from, Vector2 post) { Perform(s, from, 0, 0, Following(s, post)); Body.Yaw = Mathf.Atan2(post.x - from.x, post.y - from.y) * Mathf.Rad2Deg; }

        IEnumerator Following(GnomeFinale s, Vector2 post)
        {
            after = HatInHand;
            Vector2 fire = new Vector2(s.Fire.x, s.Fire.z);
            yield return For(0.7f, t => Humble());
            for (float t = 0; (post - At).magnitude > 0.06f && t < 5; t += dt) { Vector2 way = post - At; Stride(way.normalized * Mathf.Min(1.55f, 0.1f + way.magnitude * 2.5f)); Humble(); yield return null; }
            while (s.Now < GnomeFinale.Beat.Cheer) { face = fire + s.Front * 0.5f; Humble(); if (s.Now < GnomeFinale.Beat.Boss) Marvel(s); else Watch(s.Boss); yield return null; }
            yield return Jubilate(s, 2);

            // Trudges up to the tall one. It is a long way.
            Body.Snap(s.Mark(0.1f, 1.05f), Mathf.Atan2(s.Front.x, s.Front.y) * Mathf.Rad2Deg);
            Vector2 stand = s.Mark(0, 3.12f);
            yield return For(0.35f, t => { face = At + s.Front; Look(s.Eye); Body.Target.Left = V(-0.07f, 0.12f, 0.2f); Body.Target.Right = V(0.07f, 0.12f, 0.2f); });
            for (float t = 0; (stand - At).magnitude > 0.05f && t < 3.5f; t += dt)
            {
                Vector2 way = stand - At;
                Stride(way.normalized * Mathf.Min(1.05f, 0.1f + way.magnitude * 3));
                Body.Target.Head = V(t < 1.4f ? 24 : -8, 0, 0);
                Body.Target.Lean = V(8, 0, 0);
                Body.Target.Swing = 1.3f;
                yield return null;
            }
            bool given = false, opened = false;
            Spring size = default, pop = default;
            float spin = 0;
            after = () =>
            {
                Vector3 hands = (Body.Hand(0) + Body.Hand(1)) * 0.5f;
                float t = s.Since;
                bool parcel = t > 2.95f && t < 4.45f, mitten = t >= 4.45f && t < 14;
                s.Parcel.gameObject.SetActive(parcel);
                s.Mitten.gameObject.SetActive(mitten);
                if (parcel)
                {
                    if (!given) { given = true; size = default; }
                    float shake = Kit.Smooth((t - 3.9f) / 0.5f);
                    s.Parcel.SetPositionAndRotation(hands + Vector3.down * 0.05f + Vector3.up * Mathf.Abs(Mathf.Sin(t * 19)) * 0.02f * shake, Body.Root.rotation * Quaternion.Euler(0, 14, Mathf.Sin(t * 38) * 5 * shake));
                    s.Parcel.localScale = Vector3.one * Mathf.Max(0.01f, size.To(0.95f, 3.4f, 0.4f, dt));
                }
                if (!mitten) return;
                if (!opened) { opened = true; pop = new Spring { Value = 0.3f, Velocity = 9 }; spin = 420; }
                spin = Mathf.Lerp(spin, 0, Kit.Damp(4, dt));
                float up = pop.To(1, 2.6f, 0.3f, dt);
                // Held up by the cuff, so that everything about it can be seen.
                s.Mitten.SetPositionAndRotation(hands + Vector3.up * (0.015f + 0.06f * (up - 1)), Body.Root.rotation * Quaternion.Euler(0, 180 + spin + Mathf.Sin(t * 1.3f) * 9, Mathf.Sin(t * 2.1f) * 4));
                s.Mitten.localScale = Vector3.one * 1.05f * Mathf.Max(0.05f, up);
            };
            while (s.Now == GnomeFinale.Beat.Thanks)
            {
                float t = s.Since;
                face = At + s.Front;
                Look(s.Eye);
                Body.Target.Swing = 0;
                Body.Target.Left = V(-0.07f, 0.14f, 0.2f); Body.Target.Right = V(0.07f, 0.14f, 0.2f);
                if (t < 2.95f)
                {
                    // It was in here somewhere.
                    float dig = clock * 17;
                    Body.Target.Left = V(-0.05f, 0.05f, 0.21f); Body.Target.Right = V(0.09f + Mathf.Sin(dig) * 0.03f, 0.06f + Mathf.Cos(dig) * 0.035f, 0.2f);
                    Body.Target.Head = V(28, 12, Mathf.Sin(dig * 0.5f) * 5);
                    Body.Target.Lean = V(12, Mathf.Sin(dig) * 7, 0);
                    Body.Target.Lid = 0.7f;
                }
                else if (t < 4.45f)
                {
                    float give = Kit.OutBack((t - 2.95f) / 0.4f);
                    Offer(give);
                    Body.Target.Lid = 1.2f; Body.Target.Brow = 0.02f; Body.Target.BrowTilt = 14;
                }
                else
                {
                    // Lower after a while: the face belongs to it.
                    Offer(1 - 0.75f * Kit.Smooth((t - 5) / 0.6f));
                    Body.Target.Brow = 0.018f; Body.Target.BrowTilt = 17;
                    // Proud. Then he sees it next to the hands it is meant for.
                    if (t > 5.2f && t < 6.6f) { Look(s.Mitten.position); Body.Target.Lid = 0.9f; Body.Target.Head.z = 8; }
                    if (t > 6.6f && t < 7.9f) { Body.Target.Hip.y = 0.012f; Body.Target.Lid = 1.15f; }
                    // The word is gone.
                    if (t > 7.9f && t < 9.2f) { Body.Target.Head = V(-10, Mathf.Sin(t * 5) * 22, 0); Body.Gaze = new Vector2(Mathf.Sin(t * 5) * 30, -20); Body.Target.Lid = 1.3f; }
                    if (t > 9.2f && t < 10.6f) { float s1 = Kit.Smooth((t - 9.7f) / 0.3f); Body.Target.Head = V(26 * s1, 14 * s1, 0); Body.Gaze = new Vector2(0, 30 * s1); Body.Target.Lean = V(9 * s1, 0, 0); Body.Target.Lid = 0.8f; Body.Target.Hip.y = -0.015f * s1; }
                    if (t > 10.6f) { Look(s.Eye); Body.Target.Head.z = 9; Body.Target.Lid = t > 11.9f && t < 12.3f ? 0 : 1.05f; Body.Target.Brow = 0.022f; Body.Target.BrowTilt = 20; Body.Target.Hip.y = 0.01f; }
                }
                yield return null;
            }
            after = null;
            Vector2 place = s.Mark(-0.28f, 1.05f);
            Body.Snap(place + s.Front * 0.5f - s.Right * 0.5f, Body.Yaw);
            while (s.Now == GnomeFinale.Beat.Squeeze || !s.Falls(-2))
            {
                Vector2 way = place - At;
                if (way.magnitude > 0.05f) Stride(way.normalized * Mathf.Min(1.8f, way.magnitude * 3));
                else { face = At + s.Front; Look(s.Spot(0, 0.95f, GnomeFinale.LensAt)); Arms(0.7f + Wave(8) * 0.2f); Body.Target.Lid = 0.7f; Body.Target.Brow = 0.02f; if (Body.Grounded && Chance < dt * 1.5f) Body.Jump(1.6f); }
                yield return null;
            }
            yield return Fallen(s);

            void Offer(float k)
            {
                Body.Target.Left = Vector3.LerpUnclamped(V(-0.07f, 0.1f, 0.2f), V(-0.055f, 0.3f, 0.29f), k);
                Body.Target.Right = Vector3.LerpUnclamped(V(0.07f, 0.1f, 0.2f), V(0.055f, 0.3f, 0.29f), k);
                Body.Target.Lean = V(5, 0, 0);
            }
        }
    }
}
