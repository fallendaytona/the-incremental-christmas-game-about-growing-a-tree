#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>
    /// Development builds only. F6 to F10 load a state per ring, F11 toggles 10x time.
    /// "-tour folder" plays through every screen, saves screenshots there and quits.
    /// "-demo name folder" runs one animation demo at a fixed 30 frames per second of game time and films it there.
    /// Neither touches the real save or takes the mouse away.
    /// </summary>
    public class DebugTools : MonoBehaviour
    {
        App app;
        string tourFolder, demo;

        public App App { get { return app; } }

        public static string Attach(App app, string saveFolder)
        {
            var tools = app.gameObject.AddComponent<DebugTools>();
            tools.app = app;
            string[] args = Environment.GetCommandLineArgs();
            int tour = Array.IndexOf(args, "-tour"), film = Array.IndexOf(args, "-demo");
            if (tour < 0 && film < 0) return saveFolder;
            app.FreePointer = true;
            AudioListener.volume = 0;
            // The test has its own mouse and keyboard, so a person can go on using theirs.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (InputDevice d in InputSystem.devices.ToArray()) InputSystem.DisableDevice(d);
            InputSystem.AddDevice<Keyboard>().MakeCurrent();
            InputSystem.AddDevice<Mouse>().MakeCurrent();
            if (film >= 0) { tools.demo = args[film + 1]; tools.tourFolder = args[film + 2]; }
            else tools.tourFolder = args[tour + 1];
            // An unattended run must not hang on an error.
            Application.logMessageReceived += (text, stack, type) => { if (type == LogType.Exception) Application.Quit(1); };
            string own = Path.Combine(tools.tourFolder, "save");
            if (Directory.Exists(own)) Directory.Delete(own, true);
            Directory.CreateDirectory(own);
            return own;
        }

        /// <summary>A typical save for a ring, 0 to 4, with the player behind the ball and facing the tree.</summary>
        public static GameState RingState(int ring)
        {
            double[] heights = { 2, 12, 40, 100, 500 };
            float[] balls = { 1.2f, 3.2f, 7, 15, 29 };
            var s = new GameState { Water = Tuning.WaterFor(heights[ring]), Cheer = 500 * Math.Pow(60, ring), HintsSeen = 5, BallDiameter = balls[ring] };
            while (s.Milestones < Tuning.MilestoneHeights.Length && Tuning.MilestoneHeights[s.Milestones] <= heights[ring]) s.Milestones++;
            for (int k = 0; k < s.Milestones; k++) s.Ornaments[k % GameState.OrnamentCount]++;
            for (int k = 0; k < s.Upgrades.Length; k++) s.Upgrades[k] = Math.Min(ring * 3, Tuning.UpgradeMax[k]);
            s.BallZ = -(ring == 0 ? 14 : Tuning.RingOuter[ring - 1] + 12 + ring * 8);
            s.PlayerZ = s.BallZ - s.BallDiameter * 0.5f - 1;
            s.BestDeposit = Math.Pow(balls[ring], 3) * 20;
            s.Seeds = ring * 3;
            s.TotalCheer = s.Water;
            return s;
        }

        public void Load(GameState s)
        {
            app.Begin(s);
            app.Rig.Mode = CameraRig.Shot.Play;
        }

        // ---- For the demos ----

        /// <summary>Steers the player: a yaw in degrees, movement relative to it (y is forward), the left mouse button and Shift.</summary>
        public void Drive(float yaw, float pitch, Vector2 move, bool push = false, bool fast = false)
        {
            app.Autopilot = () =>
            {
                app.Player.Face(yaw, pitch);
                Vector3 w = Quaternion.Euler(0, yaw, 0) * new Vector3(move.x, 0, move.y);
                return new App.Intent { Move = new Vector2(w.x, w.z), Push = push, Fast = fast };
            };
        }

        /// <summary>Saves every n-th frame as label-0000.png for some seconds of game time.</summary>
        public IEnumerator Film(string label, float seconds, int every = 3)
        {
            int frames = Mathf.RoundToInt(seconds * 30);
            for (int i = 0; i < frames; i++)
            {
                if (i % every == 0) ScreenCapture.CaptureScreenshot(Path.Combine(tourFolder, label + "-" + i.ToString("0000") + ".png"));
                yield return null;
            }
        }

        IEnumerator Demo()
        {
            Time.captureFramerate = 30;
            UnityEngine.Random.InitState(1);
            yield return null;
            // The engine's own start screen fades out first.
            yield return new WaitForSeconds(3);
            Press("new");
            yield return new WaitForSeconds(2);
            switch (demo)
            {
                case "models": yield return DemoModels.Run(this); break;
                case "hands": yield return DemoHands.Run(this); break;
                case "gnomes": yield return DemoGnomes.Run(this); break;
                case "effects": yield return DemoEffects.Run(this); break;
            }
            yield return null;
            yield return null;
            Debug.Log("DEMO done");
            Application.Quit();
        }

        void Update()
        {
            Keyboard k = Keyboard.current;
            if (k == null || tourFolder != null) return;
            for (int ring = 0; ring < 5; ring++) if (k[Key.F6 + ring].wasPressedThisFrame) Load(RingState(ring));
            if (k.f11Key.wasPressedThisFrame) Time.timeScale = Time.timeScale > 1 ? 1 : 10;
        }

        IEnumerator Start()
        {
            if (tourFolder == null) yield break;
            if (demo != null) { yield return Demo(); yield break; }
            UnityEngine.Random.InitState(1);
            yield return new WaitForSeconds(2);
            yield return Shot("01-title");
            app.ShowSettings(true);
            yield return Shot("02-settings");
            app.ShowSettings(false);
            Press("new");
            yield return new WaitForSeconds(2);
            yield return Shot("03-start");
            yield return RealInput();
            app.Autopilot = Seek;
            yield return new WaitForSeconds(9);
            yield return Shot("04-ring0");
            for (int ring = 0; ring < 5; ring++)
            {
                Load(RingState(ring));
                yield return new WaitForSeconds(5);
                yield return Shot("1" + ring + "-ring" + ring);
                float t = Time.realtimeSinceStartup;
                int f = Time.frameCount;
                yield return new WaitForSeconds(3);
                Debug.Log("TOUR ring " + ring + " fps " + ((Time.frameCount - f) / (Time.realtimeSinceStartup - t)).ToString("0") + " ball " + app.Game.S.BallDiameter);
            }
            Load(RingState(4));
            Drive(0, -38, Vector2.zero);
            yield return new WaitForSeconds(3);
            yield return Shot("20-look-up");
            app.OpenSheet();
            yield return Shot("21-sheet");
            app.AskReplant();
            yield return Shot("21-replant");
            Press("dialog-1");
            yield return new WaitForSeconds(1);
            Drive(0, 0, Vector2.zero);
            GameState near = RingState(1);
            near.Milestones--;
            near.BallDiameter = 2;
            near.BallX = 0;
            near.BallZ = -4;
            near.Upgrades[(int)Upgrade.Gnomes] = 1;
            Load(near);
            yield return new WaitForSeconds(1.5f);
            yield return Shot("22-ornament");
            Press("offer-1");
            yield return new WaitForSeconds(1);
            yield return Shot("23-wall-melting");
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Escape));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return Shot("24-pause");
            Press("resume");
            GameState last = RingState(4);
            last.Water = Tuning.WaterFor(999.9999);
            last.Milestones = Tuning.MilestoneHeights.Length;
            last.BestDeposit = last.Water;
            Load(last);
            yield return new WaitForSeconds(6);
            yield return Shot("30-ending");
            yield return new WaitForSeconds(9);
            yield return Shot("31-ending-memo");
            Debug.Log("TOUR done");
            Application.Quit();
        }

        /// <summary>Checks keyboard and mouse through the same path as a player's devices.</summary>
        IEnumerator RealInput()
        {
            GameState s = app.Game.S;
            float z = s.PlayerZ, ball = s.BallZ;
            Vector2 middle = new Vector2(Screen.width, Screen.height) * 0.5f;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W));
            yield return new WaitForSeconds(0.5f);
            Check("W walks towards the ball without pushing it, " + z + " to " + s.PlayerZ, s.PlayerZ > z + 0.1f && Mathf.Abs(s.BallZ - ball) < 0.01f);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = middle }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            yield return new WaitForSeconds(0.8f);
            Check("Holding the left button pushes the ball, " + ball + " to " + s.BallZ, app.Game.Pushing && s.BallZ > ball + 0.5f);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W, Key.LeftShift));
            yield return new WaitForSeconds(0.3f);
            Check("Shift charges", app.Game.Charging);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = middle });
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return new WaitForSeconds(0.2f);
            Check("Letting go stops pushing", !app.Game.Pushing);
            float yaw = app.Player.Yaw;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = middle, delta = new Vector2(200, 0) });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = middle });
            Check("The mouse turns the view", Mathf.DeltaAngle(yaw, app.Player.Yaw) > 5);

            s.Cheer = 1000;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Tab));
            yield return new WaitForSeconds(0.1f);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            Check("Tab opens the sheet", app.Hud.IsOpen("sheet"));
            yield return new WaitForSeconds(0.5f);
            Rect b = app.Hud.Get<Button>("upgrade-1").worldBound;
            float scale = Screen.width / app.Hud.Get<VisualElement>("sheet").worldBound.width;
            var at = new Vector2(b.center.x * scale, Screen.height - b.center.y * scale);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            yield return new WaitForSeconds(0.1f);
            Check("Clicking an upgrade does not grab the ball", !app.Game.Pushing);
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = at });
            // The interface ignores the mouse while the window has no focus, and taking the focus would disturb whoever is at the computer.
            bool real = Application.isFocused;
            if (!real)
            {
                VisualElement hit = app.Hud.Get<VisualElement>("sheet").panel.Pick(b.center);
                using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown, mousePosition = b.center, clickCount = 1 })) { down.target = hit; hit.SendEvent(down); }
                using (var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp, mousePosition = b.center, clickCount = 1 })) { up.target = hit; hit.SendEvent(up); }
            }
            yield return new WaitForSeconds(0.1f);
            Check("Clicking an upgrade buys it once, " + (real ? "mouse" : "click sent to the interface, window not focused"), app.Game.Level(Upgrade.Density) == 1);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Tab));
            yield return new WaitForSeconds(0.1f);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return new WaitForSeconds(0.4f);
            Check("Tab closes the sheet", !app.Hud.IsOpen("sheet"));
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Escape));
            yield return new WaitForSeconds(0.1f);
            Check("Escape opens the menu", app.Hud.IsOpen("pause"));
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return new WaitForSeconds(0.1f);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Escape));
            yield return new WaitForSeconds(0.1f);
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            Check("Escape closes the menu", !app.Hud.IsOpen("pause"));
            Check("A save was written", File.Exists(Path.Combine(tourFolder, "save", "save.json")));
            s.Cheer = 0;
        }

        static void Check(string what, bool ok) { Debug.Log("TOUR " + (ok ? "ok: " : "FAILED: ") + what); }

        /// <summary>Pushes towards the best thing nearby.</summary>
        App.Intent Seek()
        {
            Game g = app.Game;
            float best = 0;
            Vector2 to = Vector2.up;
            for (int i = 0; i < g.Props.Length; i++)
            {
                Prop p = g.Props[i];
                if (!p.Present || p.Ring > g.OpenRing || !g.CanAbsorb(i)) continue;
                Vector2 way = new Vector2(p.X - g.S.BallX, p.Z - g.S.BallZ);
                float value = p.Size * p.Size * p.Size / (way.magnitude + 1);
                if (value > best) { best = value; to = way.normalized; }
            }
            float yaw = Mathf.MoveTowardsAngle(app.Player.Yaw, Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg, 120 * Time.deltaTime);
            app.Player.Face(yaw, 6);
            return new App.Intent { Move = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad)), Push = true };
        }

        void Press(string button)
        {
            Button b = app.Hud.Get<Button>(button);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        IEnumerator Shot(string label)
        {
            yield return new WaitForSeconds(0.6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(tourFolder, label + ".png"));
            yield return null;
            yield return null;
        }
    }
}
#endif
