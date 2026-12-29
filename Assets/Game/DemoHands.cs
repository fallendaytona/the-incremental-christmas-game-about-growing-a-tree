#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
using System;
using System.Collections;
using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>Started with "-demo hands folder". Add "-part name", or name it in SNOW_SCENES, to film only one of the scenes; the others play only that way.</summary>
    public static class DemoHands
    {
        public static IEnumerator Run(DebugTools t)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-part");
            string part = at >= 0 ? args[at + 1] : DebugTools.Wanted.Length > 0 ? DebugTools.Wanted[0] : "";
            if (part == "" || part == "foot") yield return OnFoot(t);
            if (part == "acts" || part == "later") yield return Acts(t, part == "later");
            if (part == "" || part == "unfold") yield return Unfold(t);
            if (part == "" || part == "sizes") yield return Sizes(t);
            if (part == "outside") yield return Outside(t);
            if (part == "knocks") yield return Knocks(t);
            if (part == "tired") yield return Tired(t);
            if (part == "cheers") yield return Cheers(t);
            if (part == "make") yield return Make(t);
            if (part == "sale") yield return Sale(t);
            if (part == "cab") yield return Cab(t);
            if (part == "kick") yield return Kick(t);
            if (part == "gear") yield return Gear(t);
            if (part == "clothes") { yield return Line(t, "clothes", Cupboard, 28); yield return Line(t, "coats", Coats, 28); }
            if (part == "moves") yield return Moves(t);
            if (part == "steer") yield return Steer(t);
            if (part == "wardrobe") yield return Dressed(t);
            if (part == "anywhere") yield return Anywhere(t);
            if (part == "sheet") yield return Sheet(t);
            if (part == "worn") yield return Work(t);
        }

        // ---- Line-ups in a studio, away from the village ----

        /// <summary>Every tier of every upgrade in a row, one picture each.</summary>
        static IEnumerator Gear(DebugTools t)
        {
            foreach (Upgrade u in Enum.GetValues(typeof(Upgrade)))
            {
                if (u == Upgrade.Gnomes) continue;
                yield return Line(t, "g" + ((int)u).ToString("00") + u, studio =>
                {
                    int n = GearModels.Highest(u) + 1, wide = n > 5 ? 5 : n;
                    for (int i = 0; i < n; i++)
                    {
                        Transform place = Kit.Group("Place", studio, new Vector3((i % wide - (wide - 1) / 2f) * 1.5f, n > 5 ? (i < wide ? 0.95f : -1.35f) : -0.3f, 0));
                        place.localRotation = Quaternion.Euler(-8, 24, 0);
                        Gadget g = GearModels.Make(u, i, place);
                        g.Work = 0.8f;
                        for (int k = 0; k < 40; k++) g.Tick(1 / 30f);
                    }
                }, GearModels.Highest(u) > 4 ? 28 : 5 + 5 * GearModels.Highest(u));
            }
        }

        /// <summary>All mittens with all compression gloves on top, and all sleeves.</summary>
        static void Cupboard(Transform studio)
        {
            for (int row = 0; row < 5; row++)
                for (int i = 0; i < Wardrobe.Count(Core.Look.Mittens); i++)
                {
                    Transform place = Kit.Group("Place", studio, new Vector3((i - 3.5f) * 0.88f, 1.75f - row * 0.72f, 0));
                    place.localScale = Vector3.one * 2.9f;
                    place.localRotation = Quaternion.Euler(-74, 0, 0) * Quaternion.Euler(0, row % 2 * 14, row == 4 ? 30 : 0);
                    var g = new Glove(place, 1);
                    g.Dress(i, row);
                    g.Snap(new HandPose(Vector3.zero, Quaternion.identity, new[] { 0.1f, 0.35f, 0.6f, 1, 0.15f }[row], new[] { 0, 0.3f, 0.5f, 0.9f, -0.4f }[row], -1, 0.6f));
                }
            for (int i = 0; i < Wardrobe.Count(Core.Look.Sleeves); i++)
                foreach (bool fore in new[] { false, true })
                {
                    Transform place = Kit.Make("Sleeve", Clothes.Sleeve(i, fore), studio, new Vector3((i - 2.5f) * 1.2f - (fore ? 0 : 0.5f), -1.75f, 0));
                    place.localScale = Vector3.one * 1.9f;
                    place.localRotation = Quaternion.Euler(0, 90, 0);
                }
        }

        /// <summary>All coats, and trousers and boots of every tier.</summary>
        static void Coats(Transform studio)
        {
            for (int i = 0; i < Wardrobe.Count(Core.Look.Sleeves); i++)
            {
                Transform coat = Kit.Make("Coat", Clothes.Torso(i), studio, new Vector3((i - 2.5f) * 1.25f, 0.6f, 0));
                coat.localScale = Vector3.one * 2.3f;
                coat.localRotation = Quaternion.Euler(-14, 205, 0);
            }
            for (int i = 0; i < 4; i++)
            {
                Transform place = Kit.Group("Place", studio, new Vector3((i - 1.5f) * 1.9f, -1.35f, 0));
                place.localScale = Vector3.one * 2.3f;
                place.localRotation = Quaternion.Euler(-12, 130 + i * 25, 0);
                Gadget boot = GearModels.Boot(i, 1, place);
                for (int k = 0; k < 20; k++) boot.Tick(1 / 30f);
                Clothes.Leg(place).Reach(new Vector3(0, 0.78f, -0.15f), new Vector3(0, 0.06f, -0.01f), Vector3.forward);
            }
        }

        static IEnumerator Line(DebugTools t, string name, Action<Transform> fill, float fov)
        {
            Transform studio = Kit.Group("Studio", null, new Vector3(0, -900, 0));
            var camera = Kit.Group("Studio camera", studio, new Vector3(0, 0.2f, -9.4f)).gameObject.AddComponent<Camera>();
            camera.depth = 10;
            camera.fieldOfView = fov;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.09f, 0.16f);
            foreach (var l in new[] { (new Vector3(-3, 4, -5), new Color(1, 0.9f, 0.78f), 60f), (new Vector3(5, 1, -4), new Color(0.6f, 0.78f, 1), 30f), (new Vector3(1, 3, 4), Color.white, 30f) })
            {
                var lamp = Kit.Group("Lamp", studio, l.Item1).gameObject.AddComponent<Light>();
                lamp.range = 40;
                lamp.color = l.Item2;
                lamp.intensity = l.Item3;
            }
            fill(studio);
            t.App.Hud.Show("hud", false);
            yield return new WaitForSeconds(0.3f);
            yield return t.Film(name, 0.04f, 1);
            yield return null;
            UnityEngine.Object.Destroy(studio.gameObject);
            yield return null;
        }

        // ---- New moves ----

        static void Do(DebugTools t, float yaw, float pitch, Func<App.Intent> what)
        {
            t.App.Autopilot = () => { t.App.Player.Face(yaw, pitch); return what(); };
        }

        /// <summary>Jumps standing and running, with the eyes ahead and down; crouching; kicks at nothing, something light, something heavy and the ball.</summary>
        static IEnumerator Moves(DebugTools t)
        {
            GameState s = Ball(1);
            s.BallX = 25;
            foreach (int boots in new[] { 0, 10 })
            {
                s.Upgrades[(int)Upgrade.Speed] = boots;
                Load(t, s);
                foreach (int pitch in new[] { 8, 52 })
                {
                    bool once = true;
                    Do(t, 180, pitch, () => { var w = new App.Intent { Jump = once, Move = pitch > 20 ? Vector2.up : Vector2.zero }; once = false; return w; });
                    yield return t.Film("a" + boots + "-jump" + pitch, 1.4f, 2);
                }
            }
            s.Upgrades[(int)Upgrade.Speed] = 0;
            Load(t, s);
            Do(t, 180, 14, () => new App.Intent { Crouch = true, Move = Vector2.up });
            yield return t.Film("b-creep", 2, 4);
            Do(t, 180, 60, () => new App.Intent { Crouch = true, Move = Vector2.up });
            yield return t.Film("c-creep-down", 1.2f, 4);
            // Out on the open snow there is nothing to hit.
            foreach (var kick in new[] { ("miss", 0f), ("light", 0.4f), ("heavy", 1.6f), ("ball", 0f) })
            {
                GameState k = Ball(1.4f);
                if (kick.Item1 != "ball") k.HasBall = false;
                else { k.PlayerX = k.BallX; k.PlayerZ = k.BallZ - 1.2f; }
                if (kick.Item2 > 0)
                {
                    int best = -1;
                    Prop[] props = t.App.Game.Props;
                    for (int i = 0; i < props.Length; i++) if (props[i].Ring == 0 && props[i].Size < 3 && (best < 0 || Mathf.Abs(props[i].Size - kick.Item2) < Mathf.Abs(props[best].Size - kick.Item2))) best = i;
                    k.PlayerX = props[best].X;
                    k.PlayerZ = props[best].Z - props[best].Size * 0.5f - 0.7f;
                }
                else if (kick.Item1 == "miss") { k.PlayerX = 0; k.PlayerZ = -14; }
                Load(t, k);
                Do(t, 0, 20, () => new App.Intent());
                yield return new WaitForSeconds(0.6f);
                bool once = true;
                Do(t, 0, 20, () => { var w = new App.Intent { Kick = once }; once = false; return w; });
                yield return t.Film("d-" + kick.Item1, 1.2f, 1);
            }
        }

        /// <summary>Steering left and right at different sizes, every frame. Logs how evenly view, body and hands turn.</summary>
        static IEnumerator Steer(DebugTools t)
        {
            foreach (float d in new[] { 0.6f, 1.4f, 3, 15 })
            {
                GameState s = d > 2 ? DebugTools.RingState(d > 5 ? 3 : 1) : Ball(d);
                s.BallDiameter = d;
                s.PlayerZ = s.BallZ - d * 0.5f - 1;
                Load(t, s);
                t.App.Follow = true;
                t.App.Player.Face(0, 10);
                float side = 0;
                t.App.Autopilot = () => new App.Intent { Move = new Vector2(side, 1), Push = true };
                yield return new WaitForSeconds(d > 2 ? 3 : 1);
                // As fine as on a fast screen, so that uneven steps show.
                Time.captureFramerate = 120;
                foreach (int way in new[] { 1, -1 })
                {
                    side = way;
                    var log = new System.Text.StringBuilder("DEMO steer " + d + " " + way + ":");
                    bool on = true;
                    t.StartCoroutine(Measure(t, log, () => on));
                    yield return t.Film("s" + d.ToString("0.0") + (way > 0 ? "-right" : "-left"), 1.6f, 6);
                    on = false;
                    Debug.Log(log);
                }
                t.App.Follow = false;
                Time.captureFramerate = 30;
            }
        }

        /// <summary>Showcases in bad places: in the cab behind a big ball, bent over a small one, face to a wall and looking at the sky. Then skipped at three moments; logs what is left over.</summary>
        static IEnumerator Anywhere(DebugTools t)
        {
            var places = new[] { ("cab", 7f, 30f, Upgrade.Speed), ("cab-side", 3f, 8f, Upgrade.Steering), ("small", 0.6f, 40f, Upgrade.Yield), ("sky", 1.4f, -70f, Upgrade.Cold) };
            foreach (var p in places)
            {
                GameState s = p.Item2 > 2 ? DebugTools.RingState(p.Item2 > 5 ? 2 : 1) : Ball(p.Item2);
                s.BallDiameter = p.Item2;
                s.PlayerZ = s.BallZ - p.Item2 * 0.5f - 1;
                Load(t, s);
                t.Drive(p.Item1 == "cab-side" ? 80 : 0, p.Item3, Vector2.up * 0.2f, true);
                yield return new WaitForSeconds(2.6f);
                float before = Time.realtimeSinceStartup;
                t.App.PlayShowcase(p.Item4, 1);
                Debug.Log("DEMO starting the showcase of " + p.Item4 + " took " + (Time.realtimeSinceStartup - before) + " s");
                yield return t.Film(p.Item1, i => t.App.InScene, 12);
                yield return t.Film(p.Item1 + "-after", 0.6f, 6);
            }
            foreach (float after in new[] { 0.25f, 1, 2.6f })
            {
                t.App.PlayShowcase(Upgrade.StartSize, 2);
                yield return new WaitForSeconds(after);
                t.App.SkipScene();
                yield return null;
                yield return null;
                int left = 0;
                foreach (Transform c in t.App.Rig.transform.Find("Hands")) if (c.gameObject.activeSelf) left++;
                Debug.Log("DEMO skipped after " + after + ": " + left + " things active at the hands, layer " + t.App.Rig.transform.Find("Hands").gameObject.layer + ", cameras " + Camera.allCamerasCount);
                yield return t.Film("skip" + after.ToString("0"), 0.4f, 6);
            }
        }

        static IEnumerator Measure(DebugTools t, System.Text.StringBuilder log, Func<bool> on)
        {
            float view = t.App.Rig.transform.eulerAngles.y, body = t.App.Player.BodyYaw;
            while (on())
            {
                yield return new WaitForEndOfFrame();
                float v = t.App.Rig.transform.eulerAngles.y, b = t.App.Player.BodyYaw;
                log.Append(" " + Mathf.DeltaAngle(view, v).ToString("0.00") + "/" + Mathf.DeltaAngle(body, b).ToString("0.00"));
                view = v; body = b;
            }
        }

        /// <summary>The bulky mittens at work: on the ball, on the wheel, around a cup, on the keys. Then the boots before and after replanting.</summary>
        static IEnumerator Work(DebugTools t)
        {
            foreach (int choice in new[] { 6, 3, 1 })
            {
                foreach (float d in new[] { 1.3f, 2.4f })
                {
                    GameState s = Ball(d);
                    s.Worn[(int)Core.Look.Mittens] = choice;
                    s.Worn[(int)Core.Look.Sleeves] = choice == 1 ? 1 : 5;
                    s.Upgrades[(int)Upgrade.Steering] = 5;
                    s.Upgrades[(int)Upgrade.Magnet] = 10;
                    s.Upgrades[(int)Upgrade.Yield] = 10;
                    s.Upgrades[(int)Upgrade.Density] = d > 2 ? 15 : 0;
                    Load(t, s);
                    t.Drive(0, d > 2 ? 34 : 14, Vector2.up * 0.3f, true);
                    yield return new WaitForSeconds(2.4f);
                    yield return t.Film("a" + choice + (d > 2 ? "-wheel" : "-ball"), 0.3f, 8);
                    if (d > 2) continue;
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.6f);
                    foreach (Upgrade u in new[] { Upgrade.Cold, Upgrade.Yield, Upgrade.Magnet })
                    {
                        t.App.Player.Bought(u);
                        yield return new WaitForSeconds(0.9f);
                        yield return t.Film("b" + choice + "-" + u, 0.2f, 5);
                        yield return new WaitForSeconds(1.6f);
                    }
                }
            }
            GameState g = DebugTools.RingState(4);
            g.HasBall = false;
            g.Upgrades[(int)Upgrade.Speed] = g.Upgrades[(int)Upgrade.Density] = 15;
            Load(t, g);
            t.Drive(0, 62, Vector2.zero);
            yield return new WaitForSeconds(0.7f);
            yield return t.Film("c-before", 0.04f, 1);
            t.App.Game.Replant();
            t.App.World.Refresh();
            t.App.Tree.Replanted();
            t.App.Walls.Replanted();
            yield return new WaitForSeconds(0.7f);
            yield return t.Film("d-replanted", 0.04f, 1);
        }

        /// <summary>The order sheet at the first level, at the first new looks and at the end, then the wardrobe over it.</summary>
        static IEnumerator Sheet(DebugTools t)
        {
            foreach (int level in new[] { 0, 5, 99 })
            {
                GameState s = Ball(1);
                s.BestHeight = 1000;
                for (int i = 0; i < s.Upgrades.Length; i++) s.Upgrades[i] = Mathf.Min(level, Tuning.UpgradeMax[i]);
                Load(t, s);
                t.Drive(0, 8, Vector2.zero);
                yield return new WaitForSeconds(0.5f);
                t.App.OpenSheet();
                yield return new WaitForSeconds(0.6f);
                yield return t.Film("s" + level, 0.04f, 1);
                if (level == 99) break;
                t.Press("sheet-close");
                yield return new WaitForSeconds(0.4f);
            }
            t.Press("sheet-wardrobe");
            yield return t.Film("wardrobe", 1.4f, 10);
        }

        /// <summary>What the wardrobe shows: each pair of mittens with a sleeve, held up and turned.</summary>
        static IEnumerator Dressed(DebugTools t)
        {
            GameState s = Ball(1);
            s.HasBall = false;
            Load(t, s);
            t.Drive(0, 8, Vector2.zero);
            yield return new WaitForSeconds(0.8f);
            for (int i = 0; i < Wardrobe.Count(Core.Look.Mittens); i++)
            {
                s.Worn[(int)Core.Look.Mittens] = i;
                s.Worn[(int)Core.Look.Sleeves] = i % Wardrobe.Count(Core.Look.Sleeves);
                s.Upgrades[(int)Upgrade.Density] = i % 5 * 5;
                t.App.Player.Dress();
                t.App.Player.Model(true);
                yield return t.Film("w" + i, i == 0 ? 6.4f : 1.6f, 8);
            }
            t.App.Player.Model(false);
            yield return t.Film("x-back", 0.4f, 3);
        }

        static void Load(DebugTools t, GameState s)
        {
            t.Load(s);
            t.App.Rig.Cut();
        }

        static GameState Ball(float diameter)
        {
            GameState s = DebugTools.RingState(0);
            s.BallDiameter = diameter;
            s.PlayerZ = s.BallZ - diameter * 0.5f - 1.2f;
            return s;
        }

        /// <summary>Walk, sprint, take hold, push, charge until empty, let go, look down.</summary>
        static IEnumerator OnFoot(DebugTools t)
        {
            GameState s = Ball(1.2f);
            s.BallZ = -26;
            s.PlayerZ = -29.5f;
            Load(t, s);
            t.Drive(0, 8, Vector2.zero);
            yield return new WaitForSeconds(0.8f);
            yield return t.Film("a-idle", 0.4f);
            t.Drive(0, 8, Vector2.up);
            yield return t.Film("b-walk", 0.5f, 1);
            t.Drive(0, 8, Vector2.up, true);
            yield return t.Film("c-grab", 0.5f, 1);
            yield return t.Film("d-push", 0.7f, 2);
            t.Drive(0, 8, Vector2.up, true, true);
            yield return t.Film("e-charge", 1.2f, 6);
            t.Drive(0, 8, Vector2.zero);
            yield return t.Film("f-let-go", 0.6f, 1);
            t.Drive(180, 8, Vector2.up, false, true);
            yield return t.Film("g-sprint", 1, 3);
            t.Drive(180, 70, Vector2.up);
            yield return new WaitForSeconds(0.4f);
            yield return t.Film("h-look-down", 0.6f, 4);
            Load(t, Ball(0.5f));
            t.Drive(0, 14, Vector2.up, true);
            yield return new WaitForSeconds(0.5f);
            yield return t.Film("i-small-ball", 0.5f, 4);
            Load(t, Ball(1.6f));
            t.Drive(0, 8, Vector2.up, true);
            yield return new WaitForSeconds(0.5f);
            yield return t.Film("j-big-ball", 0.5f, 4);
        }

        /// <summary>One moment per upgrade, then the celebrations after a deposit.</summary>
        static IEnumerator Acts(DebugTools t, bool later)
        {
            GameState s = Ball(1.2f);
            s.PlayerZ -= 6;
            Load(t, s);
            t.Drive(0, 4, Vector2.zero);
            yield return new WaitForSeconds(0.8f);
            foreach (Upgrade u in Enum.GetValues(typeof(Upgrade)))
            {
                if (later != (u > Upgrade.Stamina)) continue;
                t.App.Player.Bought(u);
                yield return new WaitForSeconds(0.3f);
                yield return t.Film("act" + (int)u + "-" + u, 2.1f, 3);
            }
        }

        /// <summary>The ball outgrows the player: the suitcase opens, lifts, drives and folds again.</summary>
        static IEnumerator Unfold(DebugTools t)
        {
            Load(t, Ball(2));
            t.Drive(0, 10, Vector2.zero);
            yield return new WaitForSeconds(0.6f);
            t.Drive(0, 10, Vector2.up * 0.3f, true);
            yield return t.Film("m-unfold", 1.6f, 2);
            t.Drive(0, 10, Vector2.up, true, true);
            yield return t.Film("n-charge", 0.6f, 4);
            t.Drive(0, 10, Vector2.zero);
            yield return t.Film("o-fold", 1.2f, 2);
        }

        static IEnumerator Sizes(DebugTools t)
        {
            for (int ring = 1; ring <= 4; ring++)
            {
                GameState s = DebugTools.RingState(ring);
                if (ring == 1) s.BallDiameter = 2;
                if (ring == 4) s.BallDiameter = 35;
                Load(t, s);
                t.Drive(0, 8, Vector2.up, true);
                yield return new WaitForSeconds(2.2f);
                yield return t.Film("s" + ring + "-ahead", 0.5f, 5);
                t.Drive(20, 24, new Vector2(0.4f, 1), true);
                yield return t.Film("s" + ring + "-turn", 0.5f, 5);
            }
        }

        /// <summary>The machine as nobody ever sees it, from the side.</summary>
        static IEnumerator Outside(DebugTools t)
        {
            foreach (int ring in new[] { 1, 2, 4 })
            {
                GameState s = DebugTools.RingState(ring);
                if (ring == 1) s.BallDiameter = 2.2f;
                Load(t, s);
                t.Drive(0, 8, Vector2.zero);
                yield return new WaitForSeconds(0.7f);
                var camera = new GameObject("Side camera").AddComponent<Camera>();
                camera.depth = 10;
                camera.farClipPlane = 1600;
                float d = s.BallDiameter;
                var middle = new Vector3(s.BallX, d * 0.65f, s.BallZ - d * 0.3f);
                camera.transform.position = middle + new Vector3(d * 0.9f + 3.6f, d * 0.3f, -d * 0.6f - 1.8f);
                camera.transform.LookAt(middle);
                t.Drive(0, 8, Vector2.up * 0.02f, true);
                yield return t.Film("x" + ring, 2, 3);
                UnityEngine.Object.Destroy(camera.gameObject);
            }
        }

        /// <summary>Charges until the stamina is gone, stands out of breath, then once more without camera motion.</summary>
        static IEnumerator Tired(DebugTools t)
        {
            GameState s = Ball(1);
            s.BallZ = -30;
            s.PlayerZ = -32;
            Load(t, s);
            // In a circle, to stay away from the walls and the lake.
            for (float yaw = 0; yaw < 300; yaw += 9)
            {
                t.Drive(yaw, 8, Vector2.up, true, true);
                yield return new WaitForSeconds(0.1f);
            }
            yield return t.Film("t-empty", 1.2f, 5);
            t.Drive(300, 8, Vector2.zero);
            yield return t.Film("u-breath", 2, 5);
            t.App.Player.Motion = false;
            t.Drive(300, 8, Vector2.up);
            yield return t.Film("v-calm", 0.6f, 5);
            t.App.Player.Motion = true;
        }

        /// <summary>Several deposits for the different celebrations, a run into something too big, then a long wait.</summary>
        static IEnumerator Cheers(DebugTools t)
        {
            for (int i = 0; i < 4; i++)
            {
                GameState s = Ball(1.3f);
                s.BallZ = -7;
                s.PlayerZ = -8.6f;
                Load(t, s);
                t.Drive(0, 8, Vector2.up, true);
                yield return new WaitForSeconds(1.2f);
                t.Drive(0, 8, Vector2.zero);
                yield return t.Film("c" + i + "-cheer", 1.8f, 6);
            }

            Game g = t.App.Game;
            Prop big = default;
            foreach (Prop p in g.Props)
                if (p.Size > 1.3f && p.Size < 3 && p.Z < -12 && p.Z > -26 && Mathf.Abs(p.X) < 14) { big = p; break; }
            if (big.Size > 0)
            {
                GameState s = Ball(1);
                s.BallX = s.PlayerX = big.X;
                s.BallZ = big.Z - big.Size * 0.5f - 2.5f;
                s.PlayerZ = s.BallZ - 1.4f;
                Load(t, s);
                t.Drive(0, 8, Vector2.up, true, true);
                yield return t.Film("d-blocked", 1.6f, 3);
            }
            Load(t, Ball(1));
            t.Drive(0, 4, Vector2.zero);
            yield return new WaitForSeconds(6);
            yield return t.Film("e-idle", 3, 8);
        }

        /// <summary>Rolls a new ball by hand, small and big, and lets go too early.</summary>
        static IEnumerator Make(DebugTools t)
        {
            foreach (int funding in new[] { 0, 10 })
            {
                GameState s = Ball(1);
                s.HasBall = false;
                s.Upgrades[(int)Upgrade.StartSize] = funding;
                Load(t, s);
                t.Drive(0, 14, Vector2.zero);
                yield return new WaitForSeconds(0.6f);
                t.Drive(0, 14, Vector2.zero, true);
                yield return t.Film("a" + funding + "-make", 1.5f, 2);
                t.Drive(0, 14, Vector2.up, true);
                yield return t.Film("b" + funding + "-push", 0.6f, 4);
            }
            GameState again = Ball(1);
            again.HasBall = false;
            Load(t, again);
            t.Drive(0, 14, Vector2.zero, true);
            yield return new WaitForSeconds(0.7f);
            t.Drive(0, 14, Vector2.zero);
            yield return t.Film("c-early", 1.3f, 3);
        }

        /// <summary>The ball is sold on foot and out of the machine.</summary>
        static IEnumerator Sale(DebugTools t)
        {
            foreach (float d in new[] { 1.3f, 2.1f, 7 })
            {
                // Every milestone is behind it, so no dialog interrupts the scene.
                GameState s = d > 1.5f ? DebugTools.RingState(4) : Ball(d);
                s.Milestones = Tuning.MilestoneHeights.Length;
                s.BallDiameter = d;
                Array.Clear(s.Upgrades, 0, s.Upgrades.Length);
                s.BallZ = -3.5f - d * 0.5f - 6;
                s.PlayerZ = s.BallZ - d * 0.5f - 1;
                Load(t, s);
                t.Drive(0, 14, new Vector2(0, d > 3 ? 0.2f : 0.4f), true);
                yield return new WaitForSeconds(1.8f);
                t.Drive(0, 14, Vector2.up, true);
                float wait = 0;
                while (t.App.Game.S.HasBall && wait < 5) { wait += Time.deltaTime; yield return null; }
                t.Drive(0, 14, Vector2.zero);
                yield return t.Film("s" + d.ToString("0") + "-sale", 3.4f, 4);
            }
        }

        /// <summary>Looking around in the machine: down, to the sides, over the shoulder, and steering with A and D.</summary>
        static IEnumerator Cab(DebugTools t)
        {
            foreach (int ring in new[] { 0, 2 })
            {
                GameState s = ring == 0 ? Ball(2) : DebugTools.RingState(ring);
                if (ring == 0) { s.BallZ = -24; s.PlayerZ = -26; }
                Load(t, s);
                t.Drive(0, 8, Vector2.up * 0.5f, true);
                yield return new WaitForSeconds(2);
                string name = "r" + ring;
                foreach (var look in new[] { (0, 55), (0, 78), (70, 35), (180, 30), (-110, 45), (140, 50), (-125, 58) })
                {
                    t.Drive(look.Item1, look.Item2, Vector2.up * 0.5f, true);
                    yield return new WaitForSeconds(0.1f);
                    yield return t.Film(name + "-look" + look.Item1 + "-" + look.Item2, 0.2f, 3);
                }
                foreach (int side in new[] { 1, -1 })
                {
                    t.App.Autopilot = () =>
                    {
                        t.App.Player.Face(Mathf.Atan2(t.App.Game.HeadingX, t.App.Game.HeadingZ) * Mathf.Rad2Deg, 22);
                        return new App.Intent { Move = new Vector2(side, 1), Push = true };
                    };
                    yield return t.Film(name + (side > 0 ? "-right" : "-left"), 0.9f, 7);
                }
            }
            Load(t, Ball(1.2f));
            t.Drive(0, 8, Vector2.zero, true);
            yield return new WaitForSeconds(0.8f);
            foreach (int yaw in new[] { 60, 120, -60 })
            {
                t.Drive(yaw, 30, Vector2.up * 0.4f, true);
                yield return new WaitForSeconds(0.2f);
                yield return t.Film("w-body" + yaw, 0.2f, 3);
            }
        }

        /// <summary>Walks into the small things that lie around.</summary>
        static IEnumerator Kick(DebugTools t)
        {
            GameState s = Ball(1);
            s.HasBall = false;
            for (int n = 0; n < 4; n++)
            {
                int seen = 0;
                foreach (Prop p in t.App.Game.Props)
                {
                    if (p.Ring != 0 || p.Size < 0.3f || p.Size > 0.8f || seen++ != n * 7) continue;
                    s.PlayerX = p.X;
                    s.PlayerZ = p.Z - 2.2f;
                    break;
                }
                Load(t, s);
                t.Drive(0, 26, Vector2.up);
                yield return new WaitForSeconds(0.2f);
                yield return t.Film("k" + n, 0.8f, 2);
            }
        }

        /// <summary>A deposit on foot, then props pulled in with the grabber, by hand and from the machine.</summary>
        static IEnumerator Knocks(DebugTools t)
        {
            GameState s = Ball(1.3f);
            s.BallZ = -8.5f;
            s.PlayerZ = -11;
            s.Pending.Clear();
            Load(t, s);
            t.Drive(0, 8, Vector2.up, true);
            yield return t.Film("p-deposit", 3, 4);
            s = DebugTools.RingState(2);
            s.Upgrades[(int)Upgrade.Magnet] = 6;
            s.BallDiameter = 1.4f;
            s.BallZ = -20;
            s.PlayerZ = -21.5f;
            Load(t, s);
            t.Drive(40, 8, Vector2.up, true);
            yield return t.Film("q-grabber", 2.5f, 3);
            Load(t, DebugTools.RingState(2));
            t.Drive(30, 8, Vector2.up, true, true);
            yield return new WaitForSeconds(1.8f);
            yield return t.Film("r-machine-grabber", 2.5f, 3);
        }
    }
}
#endif
