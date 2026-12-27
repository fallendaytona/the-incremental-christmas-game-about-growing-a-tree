#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
using System;
using System.Collections;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>Started with "-demo hands folder". Add "-part name" to film only one of the scenes; the others play only that way.</summary>
    public static class DemoHands
    {
        public static IEnumerator Run(DebugTools t)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-part");
            string part = at < 0 ? "" : args[at + 1];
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
