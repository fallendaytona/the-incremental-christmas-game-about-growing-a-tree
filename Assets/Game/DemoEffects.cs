#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>Started with "-demo effects folder". SNOWSTAR_SCENES picks scenes by name, separated by commas.</summary>
    public static class DemoEffects
    {
        static Camera second;

        public static IEnumerator Run(DebugTools t)
        {
            string only = Environment.GetEnvironmentVariable("SNOWSTAR_SCENES") ?? "";
            (string, Func<DebugTools, IEnumerator>)[] scenes =
            {
                ("small", Small), ("large", Large), ("blocked", Blocked), ("gift", Gift), ("giftbig", GiftBig), ("wall", Wall), ("ornament", Ornament),
                ("lamp", Lamp), ("replant", Replant), ("ending", Ending), ("tree", Tree), ("load", Load), ("heat", Heat)
            };
            t.App.Hud.Show("hud", false);
            foreach (var (name, scene) in scenes)
            {
                if (only != "" && Array.IndexOf(only.Split(','), name) < 0) continue;
                yield return scene(t);
                Release();
                Time.timeScale = 1;
            }
        }

        /// <summary>A second camera on top of the player's, which may follow something.</summary>
        static void Look(Vector3 from, Vector3 at, float fov = 50)
        {
            if (second == null)
            {
                second = new GameObject("Second camera").AddComponent<Camera>();
                second.depth = 10;
                second.farClipPlane = 1600;
                second.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            }
            second.fieldOfView = fov;
            second.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
        }

        static void Release() { if (second != null) UnityEngine.Object.DestroyImmediate(second.gameObject); }

        static GameState At(int ring, float x, float z, float diameter)
        {
            GameState s = DebugTools.RingState(ring);
            s.BallX = x; s.BallZ = z; s.BallDiameter = diameter;
            s.PlayerX = x; s.PlayerZ = z - diameter * 0.5f - 0.45f;
            return s;
        }

        /// <summary>Puts the ball just before the first thing of a tier, so that pushing along +Z meets it.</summary>
        static GameState Before(int ring, int tier, float diameter, float gap, int skip = 0)
        {
            GameState s = DebugTools.RingState(ring);
            Prop[] props;
            Brazier[] fires;
            Layout.Build(out props, out fires);
            foreach (Prop p in props)
                if (p.Tier == tier && p.Ring <= ring && skip-- == 0) return At(ring, p.X, p.Z - p.Size * 0.5f - diameter * 0.5f - gap, diameter);
            return s;
        }

        static IEnumerator Small(DebugTools t)
        {
            t.Load(At(0, 6, -20, 0.9f));
            t.Drive(20, 12, Vector2.up, true);
            yield return t.Film("small", 2.5f, 2);
            GameState s = Before(0, 3, 1.75f, 1.6f, 2);
            t.Load(s);
            t.Drive(0, 5, Vector2.up, true);
            Look(new Vector3(s.BallX + 4.2f, 1.5f, s.BallZ + 1.4f), new Vector3(s.BallX, 0.7f, s.BallZ + 2.4f));
            yield return t.Film("sled", 1.4f, 1);
        }

        static IEnumerator Large(DebugTools t)
        {
            GameState s = Before(3, 8, 15, 6, 1);
            t.Load(s);
            t.Drive(0, 6, Vector2.up, true);
            Look(new Vector3(s.BallX + 34, 9, s.BallZ + 6), new Vector3(s.BallX, 6, s.BallZ + 14));
            yield return t.Film("cottage", 2.6f, 2);
            Release();
            t.Load(Before(3, 7, 15, 6, 6));
            t.Drive(0, 14, Vector2.up, true);
            yield return t.Film("eyes", 2.4f, 2);
        }

        static IEnumerator Blocked(DebugTools t)
        {
            GameState s = Before(1, 5, 1.6f, 1.5f, 3);
            t.Load(s);
            t.Drive(0, 5, Vector2.up, true);
            Look(new Vector3(s.BallX + 4.5f, 1.6f, s.BallZ + 1), new Vector3(s.BallX, 1, s.BallZ + 2.6f));
            yield return t.Film("blocked", 1.6f, 1);
        }

        static IEnumerator Gift(DebugTools t)
        {
            t.Load(At(0, 0, -7, 1.3f));
            t.Drive(0, 14, Vector2.up, true);
            yield return t.Film("gift", 3.6f, 2);
        }

        static IEnumerator GiftBig(DebugTools t)
        {
            t.Load(At(3, 0, -20, 12));
            t.Drive(0, 8, Vector2.up, true);
            Look(new Vector3(26, 8, -26), new Vector3(0, 11, 0), 62);
            yield return t.Film("giftbig", 4, 3);
        }

        static GameState Near(int ring, float x, float z)
        {
            GameState near = At(ring, 0, -5, 2);
            near.Milestones = 0;
            while (Tuning.MilestoneOpensRing[near.Milestones] != ring) near.Milestones++;
            near.Upgrades[(int)Upgrade.Gnomes] = 1;
            near.Water = Tuning.WaterFor(Tuning.MilestoneHeights[near.Milestones] * 1.01);
            Array.Clear(near.Ornaments, 0, near.Ornaments.Length);
            for (int i = 0; i < near.Milestones; i++) near.Ornaments[i]++;
            near.BallX = x; near.BallZ = z;
            near.PlayerX = x; near.PlayerZ = z - 1.5f;
            return near;
        }

        static IEnumerator Choose(DebugTools t)
        {
            // The milestone also offers an ornament, which stops the game.
            yield return new WaitUntil(() => t.App.Game.S.Pending.Count > 0);
            while (t.App.Game.S.Pending.Count > 0)
            {
                yield return null;
                Button b = t.App.Hud.Get<Button>("offer-1");
                using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
                yield return null;
            }
        }

        static IEnumerator Wall(DebugTools t)
        {
            GameState s = Near(1, 6, -21);
            t.Load(s);
            t.Drive(170, -2, Vector2.zero);
            // Give the view time to arrive.
            t.App.Rig.Cut();
            yield return Choose(t);
            yield return t.Film("wall", 5, 3);
            t.Load(Near(2, 6, -21));
            t.Drive(170, -2, Vector2.zero);
            // Give the view time to arrive.
            t.App.Rig.Cut();
            yield return Choose(t);
            Look(new Vector3(20, 13, -30), new Vector3(0, 0, -60), 60);
            yield return t.Film("wall2", 5.5f, 5);
        }

        static IEnumerator Ornament(DebugTools t)
        {
            t.Load(Near(1, 0, -5.5f));
            t.App.Game.S.PlayerX = 3; t.App.Game.S.PlayerZ = -7;
            t.Drive(-23, -10, Vector2.zero);
            yield return Choose(t);
            yield return t.Film("ornament", 3.4f, 2);
        }

        static IEnumerator Lamp(DebugTools t)
        {
            Vector3 foot = Vector3.zero;
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
                if (r.name == "Lamp post" && r.transform.position.z < -30 && r.transform.position.z > -45) foot = r.transform.position;
            GameState s = At(2, foot.x, foot.z - 9, 5.5f);
            t.Load(s);
            t.Drive(0, 4, Vector2.up, true);
            Look(foot + new Vector3(13, 3, -3), foot + new Vector3(0, 2.4f, 1.5f), 50);
            yield return t.Film("lamp", 2.6f, 2);
            t.Drive(90, 4, Vector2.up, true);
            Look(foot + new Vector3(7, 2, 4), foot + new Vector3(0, 1.8f, 2), 50);
            Time.timeScale = 4;
            yield return new WaitForSeconds(16.5f);
            Time.timeScale = 1;
            yield return t.Film("lampup", 3.4f, 4);
        }

        static IEnumerator Replant(DebugTools t)
        {
            GameState s = At(3, 0, -30, 3);
            t.Load(s);
            yield return new WaitForSeconds(0.5f);
            Plant(t);
            Look(new Vector3(38, 9, -34), new Vector3(0, 12, 6), 60);
            yield return t.Film("replant", 4.8f, 4);
            t.Load(At(3, 0, -30, 3));
            yield return new WaitForSeconds(0.2f);
            Release();
            t.Drive(0, -14, Vector2.zero);
            Plant(t);
            yield return t.Film("replanteyes", 5.5f, 5);
        }

        /// <summary>What the menu does.</summary>
        static void Plant(DebugTools t)
        {
            t.App.Game.Replant();
            t.App.World.Refresh();
            t.App.World.Ball.Snap(t.App.Game.S);
            t.App.Tree.Replanted();
            t.App.Walls.Replanted();
        }

        static IEnumerator Ending(DebugTools t)
        {
            GameState last = DebugTools.RingState(4);
            last.Water = Tuning.WaterFor(999.9999);
            last.Milestones = Tuning.MilestoneHeights.Length;
            last.BestDeposit = last.Water;
            t.Load(last);
            t.StartCoroutine(Fly());
            yield return t.Film("ending", 13.4f, 9);
        }

        /// <summary>The flight of CameraRig in film time; the rig itself runs on the real clock.</summary>
        static IEnumerator Fly()
        {
            for (float age = 0; age < 13; age += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0, 1, age / 11), a = 0.6f + age * 0.12f, r = Mathf.Lerp(150, 75, u), star = TreeView.StarPosition.y;
                Look(new Vector3(Mathf.Sin(a) * r, Mathf.Lerp(12, star - 8, u), Mathf.Cos(a) * r), new Vector3(0, Mathf.Lerp(50, star - 33, u), 0), 55);
                yield return null;
            }
        }

        static IEnumerator Tree(DebugTools t)
        {
            double[] heights = { 0, 2.5, 6, 14, 40, 110, 320, 950 };
            foreach (double h in heights)
            {
                GameState s = DebugTools.RingState(4);
                s.Water = Tuning.WaterFor(h);
                s.Milestones = 0;
                s.BestDeposit = 0;
                Array.Clear(s.Ornaments, 0, s.Ornaments.Length);
                while (s.Milestones < Tuning.MilestoneHeights.Length && Tuning.MilestoneHeights[s.Milestones] <= h) s.Ornaments[s.Milestones++ % 8]++;
                s.BallX = 60; s.PlayerX = 80;
                t.Load(s);
                t.Drive(0, 0, Vector2.zero);
                float top = TreeView.Shown(h);
                Look(new Vector3(-top * 0.35f, 1.4f + top * 0.12f, -2.5f - top * 1.05f), new Vector3(0, top * 0.48f, 0), 55);
                yield return new WaitForSeconds(0.4f);
                yield return t.Film("tree" + (int)h, 0.1f, 1);
                if (h != 14 && h != 320) continue;
                Look(new Vector3(2, 1.7f, -7 - top * 0.1f), new Vector3(0, 2 + top * 0.35f, 0), 65);
                yield return t.Film("close" + (int)h, 0.1f, 1);
            }
        }

        static IEnumerator Load(DebugTools t)
        {
            t.Load(DebugTools.RingState(4));
            float turn = 0;
            t.App.Autopilot = () =>
            {
                turn += Time.deltaTime * 14;
                t.App.Player.Face(turn, 10);
                return new App.Intent { Move = new Vector2(Mathf.Sin(turn * Mathf.Deg2Rad), Mathf.Cos(turn * Mathf.Deg2Rad)), Push = true, Fast = true };
            };
            yield return t.Film("load", 12, 12);
        }

        static IEnumerator Heat(DebugTools t)
        {
            Prop[] props;
            Brazier[] fires;
            Layout.Build(out props, out fires);
            GameState s = At(1, fires[2].X, fires[2].Z - fires[2].Radius * 0.75f, 2.4f);
            t.Load(s);
            t.Drive(0, 5, Vector2.zero);
            Look(new Vector3(s.BallX + 4.5f, 2, s.BallZ - 3), new Vector3(s.BallX, 1.2f, s.BallZ));
            yield return t.Film("heat", 2, 6);
        }
    }
}
#endif
