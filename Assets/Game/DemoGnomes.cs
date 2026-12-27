#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>Started with "-demo gnomes folder". Set GNOME_SCENES to a comma separated list to film only those scenes.</summary>
    public static class DemoGnomes
    {
        static Camera side;

        public static IEnumerator Run(DebugTools t)
        {
            Bare(t);
            string only = Environment.GetEnvironmentVariable("GNOME_SCENES") ?? "yard,hire,flat";
            foreach (string scene in only.Split(','))
            {
                IEnumerator run = Scene(t, scene);
                while (run.MoveNext()) yield return run.Current;
                if (side != null) UnityEngine.Object.Destroy(side.gameObject);
                yield return null;
            }
        }

        static GameState State(int level, float ballZ = -14)
        {
            GameState s = DebugTools.RingState(0);
            s.Upgrades[(int)Upgrade.Gnomes] = level;
            s.BallZ = ballZ;
            s.PlayerZ = ballZ - 1.6f;
            return s;
        }

        static IEnumerator Scene(DebugTools t, string scene)
        {
            switch (scene)
            {
                // The player's own view.
                case "yard":
                    t.Load(State(12));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(2);
                    yield return t.Film("yard", 4, 3);
                    break;
                // One gnome from close up, for the model, the walk and the hat.
                case "lineup":
                    t.Load(State(12));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.5f);
                    for (int i = 0; i < 8; i++) { Watch(t, i, 1.7f, 35); yield return t.Film("lineup" + i, 0.7f, 10); }
                    break;
                default:
                    // "0" to "27": follow this gnome from the side for a while. "4@6@-60" starts after 6 seconds, from that angle.
                    int who;
                    string[] part = scene.Split('@');
                    if (int.TryParse(part[0], out who))
                    {
                        t.Load(State(20, -20));
                        t.Drive(0, 8, Vector2.zero);
                        Watch(t, who, 2.3f, part.Length > 2 ? int.Parse(part[2]) : 60);
                        yield return new WaitForSeconds(part.Length > 1 ? int.Parse(part[1]) : 1);
                        yield return t.Film("gnome" + who, 9, 3);
                    }
                    break;
                // Across the view, frame by frame.
                case "walk":
                    t.Load(State(1, -20));
                    yield return null;
                    t.App.Gnomes.DebugWalk(0, new Vector2(-9, -9.4f), new Vector2(9, -9.4f), 0.9f);
                    Watch(t, 0, 1.9f, 75);
                    yield return new WaitForSeconds(2);
                    yield return t.Film("walk", 1.2f, 1);
                    Watch(t, 0, 1.9f, 10);
                    yield return t.Film("walkfront", 1.2f, 1);
                    t.App.Gnomes.DebugWalk(0, new Vector2(-9, -9.4f), new Vector2(9, -9.4f), 3);
                    Watch(t, 0, 2.2f, 75);
                    yield return new WaitForSeconds(1);
                    yield return t.Film("walkrun", 0.8f, 1);
                    break;
                case "fast":
                    t.Load(State(1, -20));
                    yield return null;
                    Time.captureFramerate = 240;
                    t.App.Gnomes.DebugWalk(0, new Vector2(-9, -9.4f), new Vector2(9, -9.4f), 0.9f);
                    Watch(t, 0, 1.9f, 75);
                    yield return new WaitForSeconds(2);
                    yield return t.Film("fast", 9, 11);
                    t.Load(State(1, -16));
                    yield return new WaitForSeconds(0.2f);
                    t.App.Gnomes.DebugStand(0, new Vector2(0.1f, -10.5f), 180);
                    if (side != null) UnityEngine.Object.DestroyImmediate(side.gameObject);
                    Fixed(new Vector3(3.2f, 1.1f, -11.8f), new Vector3(0, 0.45f, -10.4f), 48);
                    t.Drive(0, 8, new Vector2(0, 1), true);
                    yield return new WaitForSeconds(1.5f);
                    t.Drive(0, 8, Vector2.zero);
                    yield return t.Film("fastpeel", 44, 33);
                    Time.captureFramerate = 30;
                    break;
                case "hire":
                    GameState s = State(0);
                    t.Load(s);
                    t.Drive(0, 6, new Vector2(0, 0));
                    yield return new WaitForSeconds(0.3f);
                    s.Upgrades[(int)Upgrade.Gnomes] = 2;
                    yield return t.Film("hire", 5, 3);
                    break;
                case "hireside":
                    GameState c = State(0, -22);
                    t.Load(c);
                    t.Drive(0, 6, new Vector2(0, 0));
                    yield return new WaitForSeconds(0.3f);
                    c.Upgrades[(int)Upgrade.Gnomes] = 1;
                    yield return null;
                    yield return null;
                    Vector3 drop = t.App.Gnomes.DebugCrate();
                    Fixed(drop + new Vector3(1.6f, 1.5f, -3.4f), drop + Vector3.up * 0.75f, 48);
                    yield return new WaitForSeconds(0.4f);
                    yield return t.Film("hireside", 4.5f, 2);
                    break;
                // The ball runs over somebody.
                case "flat":
                    t.Load(State(1, -16));
                    yield return new WaitForSeconds(0.2f);
                    t.App.Gnomes.DebugStand(0, new Vector2(0.1f, -10.5f), 180);
                    Fixed(new Vector3(3.2f, 1.1f, -11.8f), new Vector3(0, 0.45f, -10.4f), 48);
                    t.Drive(0, 8, new Vector2(0, 1), true);
                    yield return t.Film("flat", 1.5f, 2);
                    t.Drive(0, 8, Vector2.zero);
                    yield return t.Film("peel", 6.5f, 3);
                    break;
                case "panic":
                    t.Load(State(16, -17));
                    yield return new WaitForSeconds(1);
                    t.Drive(0, 14, new Vector2(0, 1), true, true);
                    yield return t.Film("panic", 3, 2);
                    break;
                // Somebody in the way of a big ball, from the side.
                case "run":
                    t.Load(State(16, -17));
                    yield return new WaitForSeconds(0.5f);
                    t.App.Gnomes.DebugWalk(0, new Vector2(0.3f, -11), new Vector2(0.3f, -15), 0.9f);
                    Watch(t, 0, 2.6f, 70);
                    t.Drive(0, 14, new Vector2(0, 1), true);
                    yield return t.Film("run", 4, 2);
                    break;
                // Caught asleep: the player walks up to the napper.
                case "nap":
                    t.Load(State(12));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(7);
                    Watch(t, 4, 2.6f, 35);
                    yield return t.Film("sleep", 1, 6);
                    t.App.Game.S.PlayerX = t.App.Gnomes.DebugRoot(4).position.x * 1.22f;
                    t.App.Game.S.PlayerZ = t.App.Gnomes.DebugRoot(4).position.z * 1.22f;
                    yield return t.Film("wake", 4.5f, 3);
                    break;
                // The arrival through the real camera, with the app's bars and bubbles. Optional tree height: "arrive@40".
                case string arrive when arrive.StartsWith("arrive"):
                    GameState n = State(0);
                    n.GnomesMet = false;
                    string[] tall = arrive.Split('@');
                    if (tall.Length > 1) n.Water = Tuning.WaterFor(int.Parse(tall[1]));
                    n.HasBall = tall.Length < 2;
                    n.Milestones = Tuning.MilestoneHeights.Length;
                    n.Cheer = 1e9;
                    t.Load(n);
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.5f);
                    n.Upgrades[(int)Upgrade.Gnomes] = 1;
                    Call(t, "StartArrival");
                    yield return t.Film("arrive" + (tall.Length > 1 ? tall[1] + "m" : ""), 14.5f, 4);
                    break;
                // Skipped in the middle: everybody has to be at work, nothing may be left over.
                case "skip":
                    GameState k = State(0);
                    t.Load(k);
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.3f);
                    k.Upgrades[(int)Upgrade.Gnomes] = 1;
                    Call(t, "StartArrival");
                    yield return new WaitForSeconds(5.2f);
                    yield return t.Film("skip0", 0.2f, 2);
                    Call(t, "FinishArrival");
                    yield return t.Film("skip1", 3, 8);
                    break;
                case "talk":
                    t.Load(State(12));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.3f);
                    Bare(t);
                    for (int i = 0; i < 3; i++)
                    {
                        t.App.Gnomes.DebugStand(i, new Vector2(i * 0.9f - 0.9f, -12), 180);
                        Watch(t, i, 1.25f, 25);
                        yield return new WaitForSeconds(0.4f);
                        t.App.Gnomes.DebugSay(i);
                        yield return t.Film("talk" + i, 1.2f, 3);
                    }
                    break;
                // A kicked box.
                case "skittle":
                    t.Load(State(1, -20));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.2f);
                    Bare(t);
                    t.App.Gnomes.DebugStand(0, new Vector2(0, -10), 180);
                    t.App.Gnomes.DebugStand(1, new Vector2(0.15f, -8.9f), 180);
                    int box = Array.FindIndex(t.App.Game.Props, p => p.Tier == 2);
                    t.App.Game.Props[box].X = 0; t.App.Game.Props[box].Z = -14; t.App.Game.Props[box].SpeedZ = 11;
                    t.App.Gnomes.DebugFly(box);
                    Fixed(new Vector3(-4.6f, 1.5f, -10.5f), new Vector3(0, 0.6f, -8.8f), 55);
                    yield return t.Film("skittle", 3, 2);
                    break;
                // Hit by a ball, by a kicked prop and by the player at a run.
                case "thrown":
                    t.Load(State(1, -16));
                    yield return new WaitForSeconds(0.2f);
                    Bare(t);
                    t.App.Gnomes.DebugStand(0, new Vector2(0.35f, -11.5f), 180);
                    Watch(t, 0, 4.2f, -75, true);
                    t.Drive(0, 8, new Vector2(0, 1), true, true);
                    yield return new WaitForSeconds(0.5f);
                    yield return t.Film("thrown", 1, 1);
                    t.Drive(0, 8, Vector2.zero);
                    yield return t.Film("thrownup", 5.5f, 3);
                    break;
                case "barge":
                    GameState b = State(1, -20);
                    b.HasBall = false; b.PlayerZ = -14;
                    t.Load(b);
                    yield return new WaitForSeconds(0.2f);
                    Bare(t);
                    t.App.Gnomes.DebugStand(0, new Vector2(0.15f, -11), 180);
                    t.App.Gnomes.DebugStand(1, new Vector2(-0.15f, -7.6f), 180);
                    Watch(t, 0, 3.4f, -75, true);
                    t.Drive(0, 8, new Vector2(0, 1));
                    yield return t.Film("barge", 1, 2);
                    Watch(t, 1, 4, -75, true);
                    t.Drive(0, 8, new Vector2(0, 1), false, true);
                    yield return t.Film("bargerun", 3, 2);
                    break;
                // A fire goes out and somebody comes to light it.
                case "relight":
                    t.Load(State(8, -9));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.5f);
                    Bare(t);
                    int fire = t.App.Gnomes.FireOf(0);
                    t.App.Game.Braziers[fire].Out = Tuning.DousedSeconds;
                    Vector2 f0 = t.App.Gnomes.FireAt(fire);
                    Vector3 hot = new Vector3(f0.x, 0.6f, f0.y), aside = Vector3.Cross(Vector3.up, hot.normalized);
                    Fixed(hot + aside * 4.4f + Vector3.up * 0.9f, hot, 45);
                    yield return new WaitForSeconds(5);
                    yield return t.Film("relight", 6, 5);
                    t.App.Game.Braziers[fire].Out = 4;
                    yield return t.Film("relit", 9, 5);
                    break;
                // Starting over sends everyone home.
                case "leave":
                    GameState l = State(8, -9);
                    t.Load(l);
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(1);
                    l.Upgrades[(int)Upgrade.Gnomes] = 0;
                    yield return t.Film("leave", 3.5f, 3);
                    break;
                // Later in the game: the ball fills the yard and the player looks down on it.
                case "ring1":
                case "ring2":
                    GameState r = DebugTools.RingState(scene == "ring1" ? 1 : 2);
                    r.Upgrades[(int)Upgrade.Gnomes] = 20;
                    t.Load(r);
                    t.Drive(0, 14, new Vector2(0, 0.5f), true);
                    yield return new WaitForSeconds(1);
                    yield return t.Film(scene, 3, 4);
                    break;
                case "cheer":
                    t.Load(State(16, -5.5f));
                    Watch(t, 1, 3.2f, 20);
                    t.Drive(0, 14, Vector2.zero);
                    yield return new WaitForSeconds(1);
                    t.Drive(0, 14, new Vector2(0, 1), true);
                    yield return t.Film("cheer", 4, 3);
                    break;
                case "conga":
                    GameState m = State(16, -5.5f);
                    m.Water = Tuning.WaterFor(3.9);
                    t.Load(m);
                    Fixed(new Vector3(0.5f, 1.9f, -11), new Vector3(0, 0.3f, -5.5f), 58);
                    t.Drive(0, 14, Vector2.zero);
                    yield return new WaitForSeconds(0.5f);
                    t.App.Gnomes.DebugConga();
                    yield return new WaitForSeconds(1.5f);
                    yield return t.Film("conga", 8, 4);
                    break;
            }
        }

        /// <summary>The app starts and ends the scene itself; nobody else may, except here.</summary>
        static void Call(DebugTools t, string method) { t.App.GetType().GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(t.App, null); }

        static Camera Second(float fov)
        {
            if (side == null)
            {
                side = new GameObject("Side camera").AddComponent<Camera>();
                side.depth = 10;
                side.nearClipPlane = 0.06f;
                side.farClipPlane = 1600;
                side.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            }
            side.fieldOfView = fov;
            return side;
        }

        static void Bare(DebugTools t) { t.App.Hud.Show("hud", false); }

        static void Fixed(Vector3 at, Vector3 to, float fov) { Second(fov).transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at)); }

        static void Watch(DebugTools t, int who, float far, float angle, bool steady = false)
        {
            Follow f;
            if (!Second(38).TryGetComponent(out f)) f = side.gameObject.AddComponent<Follow>();
            f.Gnomes = t.App.Gnomes; f.Who = who; f.Far = far; f.Angle = angle; f.Fresh = true; f.Steady = steady;
        }

        class Follow : MonoBehaviour
        {
            public Gnomes Gnomes;
            public int Who;
            public float Far, Angle;
            /// <summary>The angle belongs to the world, for gnomes that turn head over heels.</summary>
            public bool Fresh, Steady;
            float yaw;
            Vector3 at;

            void LateUpdate()
            {
                Transform g = Gnomes.DebugRoot(Who);
                yaw = Fresh ? g.eulerAngles.y : Mathf.LerpAngle(yaw, g.eulerAngles.y, 0.03f);
                if (Steady) yaw = 0;
                Vector3 p = new Vector3(g.position.x, 0, g.position.z);
                at = Fresh ? p : Vector3.Lerp(at, p, 0.35f);
                Fresh = false;
                Vector3 to = at + Vector3.up * 0.5f;
                transform.position = to + Quaternion.Euler(0, yaw + Angle, 0) * new Vector3(0, 0.45f, Far);
                transform.rotation = Quaternion.LookRotation(to - transform.position);
            }
        }
    }
}
#endif
