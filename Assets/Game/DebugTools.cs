#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>
    /// Development builds only. For the cheat panel see DebugMenu (F1).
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
            DebugMenu.Attach(app);
            if (tour < 0 && film < 0) return saveFolder;
            app.FreePointer = true;
            AudioListener.volume = 0;
            Settings.Keep = false;
            for (int i = 0; i < Settings.Pages; i++) app.Settings.Reset(i);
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
            // The second half of the quitting test needs what the first half has saved.
            if (Directory.Exists(own) && Array.IndexOf(args, "reopen") < 0) Directory.Delete(own, true);
            Directory.CreateDirectory(own);
            return own;
        }

        /// <summary>A typical save for a ring, 0 to 4, with the player behind the ball and facing the tree.</summary>
        public static GameState RingState(int ring)
        {
            double[] heights = { 2, 12, 40, 100, 500 };
            float[] balls = { 1.2f, 3.2f, 7, 15, 29 };
            var s = new GameState { Water = Tuning.WaterFor(heights[ring]), Cheer = 500 * Math.Pow(60, ring), HintsSeen = 5, HasBall = true, GnomesMet = true, BallDiameter = balls[ring], BestHeight = heights[ring] };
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
                return new App.Intent { Move = move, Push = push, Fast = fast };
            };
        }

        /// <summary>Scenes to film, from the environment variable SNOW_SCENES, separated by commas. Empty means all.</summary>
        public static string[] Wanted { get { return (Environment.GetEnvironmentVariable("SNOW_SCENES") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries); } }

        /// <summary>Set by the environment variable SNOW_VIDEO: films every frame, and the sound into label.wav.</summary>
        static bool Video { get { return Environment.GetEnvironmentVariable("SNOW_VIDEO") == "1"; } }

        /// <summary>Saves every n-th frame as label-0000.png for some seconds of game time.</summary>
        public IEnumerator Film(string label, float seconds, int every = 3)
        {
            int frames = Mathf.RoundToInt(seconds * 30);
            return Film(label, i => i < frames, every);
        }

        /// <summary>Films as long as it goes on, at most five minutes.</summary>
        public IEnumerator Film(string label, Func<int, bool> goesOn, int every = 3)
        {
            if (Video) every = 1;
            var sound = Video ? new List<float>() : null;
            if (Video) AudioListener.volume = 1;
            for (int i = 0; i < 9000 && goesOn(i); i++)
            {
                if (i % every == 0) ScreenCapture.CaptureScreenshot(Path.Combine(tourFolder, label + "-" + i.ToString("0000") + ".png"));
                yield return null;
                if (sound != null) Hear(sound);
            }
            if (sound == null) yield break;
            AudioListener.volume = 0;
            WriteWave(Path.Combine(tourFolder, label + ".wav"), sound);
        }

        /// <summary>The sound that belongs to one frame of the film. The recorder keeps it from the loudspeakers.</summary>
        static void Hear(List<float> into)
        {
            int n = AudioRenderer.GetSampleCountForCaptureFrame();
            using (var some = new Unity.Collections.NativeArray<float>(n * 2, Unity.Collections.Allocator.Temp))
                if (AudioRenderer.Render(some)) into.AddRange(some);
        }

        static void WriteWave(string path, List<float> samples)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int rate = AudioSettings.outputSampleRate, bytes = samples.Count * 2;
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(rate); w.Write(rate * 4); w.Write((short)4); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                foreach (float s in samples) w.Write((short)(Mathf.Clamp(s, -1, 1) * 32767));
            }
        }

        IEnumerator Demo()
        {
            Time.captureFramerate = 30;
            if (Video && (AudioSettings.speakerMode != AudioSpeakerMode.Stereo || !AudioRenderer.Start())) Debug.Log("DEMO no sound: " + AudioSettings.speakerMode);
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
                case "scenes": yield return DemoScenes.Run(this); break;
                case "readme": yield return DemoReadme.Run(this); break;
            }
            yield return null;
            yield return null;
            Debug.Log("DEMO done");
            Application.Quit();
        }

        IEnumerator Start()
        {
            if (tourFolder == null) yield break;
            if (demo != null) { yield return Demo(); yield break; }
            UnityEngine.Random.InitState(1);
            yield return new WaitForSeconds(2);
            // The parts do not depend on each other, so they can run side by side.
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-part");
            string part = at < 0 ? "" : args[at + 1];
            if (part == "" || part == "input") yield return InputPart();
            if (part == "" || part == "rings") yield return RingsPart();
            if (part == "" || part == "screens") yield return ScreensPart();
            if (part == "leave") yield return LeavePart();
            if (part == "reopen") yield return ReopenPart();
            Debug.Log("TOUR done");
            Application.Quit();
        }

        /// <summary>Plays and quits in the middle of it. Between this and "reopen", the time in the save can be set back.</summary>
        IEnumerator LeavePart()
        {
            Press("new");
            yield return new WaitForSeconds(0.5f);
            Load(RingState(2));
            Drive(0, 0, Vector2.up, true);
            yield return new WaitForSeconds(3);
            GameState s = app.Game.S;
            Debug.Log("TOUR left with cheer " + s.Cheer + " water " + s.Water + " ball " + s.BallDiameter + " at " + s.BallX + " " + s.BallZ);
        }

        IEnumerator ReopenPart()
        {
            GameState s = app.Game.S;
            double cheer = s.Cheer, away = SaveFile.SecondsAway(s, DateTime.UtcNow), pay = app.Game.GnomeRate * Tuning.OfflineEfficiency * Math.Min(away, Tuning.OfflineCapSeconds);
            Debug.Log("TOUR found cheer " + cheer + " water " + s.Water + " ball " + s.BallDiameter + " at " + s.BallX + " " + s.BallZ + " after " + away + " s");
            Check("The career is still there", app.Hud.Get<Button>("continue").enabledSelf && s.HasBall && s.Upgrades[0] > 0);
            Press("continue");
            yield return new WaitForSeconds(0.5f);
            double gained = app.Game.S.Cheer - cheer;
            Check("Gnomes are paid for the absence, " + gained + " of " + pay, pay > 0 && Math.Abs(gained / pay - 1) < 0.01);
            GameState written;
            new SaveFile(Path.Combine(tourFolder, "save", "save.json")).Load(out written);
            Check("The payment is saved at once", written != null && written.Cheer > cheer + pay * 0.99 && SaveFile.SecondsAway(written, DateTime.UtcNow) < 5);
            Check("The absence is reported", app.Hud.IsOpen("dialog"));
            yield return Shot("40-offline");
            Press("dialog-0");
            yield return Tap(Key.Escape);
            Press("to-title");
            cheer = app.Game.S.Cheer;
            yield return new WaitForSeconds(0.5f);
            Press("continue");
            yield return new WaitForSeconds(0.5f);
            Check("The same absence is not paid twice", app.Game.S.Cheer - cheer < pay * 0.01 && !app.Hud.IsOpen("dialog"));
        }

        IEnumerator InputPart()
        {
            yield return Shot("01-title");
            app.ShowSettings(true);
            for (int i = 0; i < Settings.Pages; i++)
            {
                Press("tab-" + i);
                yield return Shot("02-settings-" + i);
            }
            float saved = PlayerPrefs.GetFloat("fov", 75);
            app.Hud.Get<Slider>("fov").value = 91.3f;
            app.Hud.Get<Slider>("size").value = 1.15f;
            yield return Shot("02-settings-large");
            Check("A setting works at once and only in this run", app.Player.FieldOfView == 91 && app.Panel.referenceResolution.x < 1700 && PlayerPrefs.GetFloat("fov", 75) == saved);
            Press("settings-reset");
            yield return null;
            Check("Reset puts the page back", app.Player.FieldOfView == 75 && app.Settings["size"] == 1);
            app.ShowSettings(false);
            Press("new");
            yield return new WaitForSeconds(2);
            yield return Shot("03-start");
            yield return RealInput();
            app.Autopilot = Seek;
            yield return new WaitForSeconds(9);
            yield return Shot("04-playing");
            app.Autopilot = null;
        }

        IEnumerator RingsPart()
        {
            Press("new");
            app.Autopilot = Seek;
            for (int ring = 0; ring < 5; ring++)
            {
                Load(RingState(ring));
                yield return new WaitForSeconds(5);
                yield return Shot("1" + ring + "-ring" + ring);
                float t = Time.realtimeSinceStartup;
                int frames = 0;
                double main = 0, render = 0, gpu = 0;
                var timing = new FrameTiming[1];
                while (Time.realtimeSinceStartup - t < 3)
                {
                    yield return null;
                    FrameTimingManager.CaptureFrameTimings();
                    frames++;
                    if (FrameTimingManager.GetLatestTimings(1, timing) == 0) continue;
                    main += timing[0].cpuMainThreadFrameTime; render += timing[0].cpuRenderThreadFrameTime; gpu += timing[0].gpuFrameTime;
                }
                Debug.Log("TOUR ring " + ring + " fps " + (frames / (Time.realtimeSinceStartup - t)).ToString("0") + " main " + (main / frames).ToString("0.0") + " render " + (render / frames).ToString("0.0") + " gpu " + (gpu / frames).ToString("0.0") + " ms, ball " + app.Game.S.BallDiameter);
            }
        }

        IEnumerator ScreensPart()
        {
            string folder = Path.Combine(tourFolder, "save");
            Press("new");
            yield return new WaitForSeconds(1);
            GameState lost = RingState(1);
            lost.BallX = 20;
            lost.PlayerZ = -(Tuning.RingOuter[1] - 6);
            Load(lost);
            Drive(180, 0, Vector2.zero);
            yield return new WaitForSeconds(2);
            yield return Shot("18-wall-and-marker");
            Load(RingState(4));
            Drive(0, -38, Vector2.zero);
            yield return new WaitForSeconds(3);
            yield return Shot("20-look-up");
            app.OpenSheet();
            yield return Shot("21-sheet");
            app.Hud.Get<Slider>("size").value = 1.15f;
            yield return Shot("21-sheet-large");
            app.Hud.Get<Slider>("size").value = 1;
            Press("sheet-wardrobe");
            yield return Shot("21-wardrobe");
            int worn = app.Game.S.Worn[0];
            Press("wear-0-next");
            yield return null;
            Check("The wardrobe changes the mittens", app.Game.S.Worn[0] == worn + 1);
            Press("wardrobe-close");
            yield return null;
            Check("Back to the order sheet", app.Hud.IsOpen("sheet"));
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
            Check("The delivered ball is gone", !app.Game.S.HasBall);
            Press("offer-1");
            yield return new WaitForSeconds(1);
            yield return Shot("23-wall-melting");
            yield return Tap(Key.Escape);
            yield return Shot("24-pause");
            Press("pause-achievements");
            yield return Shot("24-achievements");
            app.Hud.Dark = !app.Settings.On("dark");
            yield return Shot("24-achievements-other-theme");
            app.Hud.Dark = app.Settings.On("dark");
            app.Hud.Get<Slider>("size").value = 1.15f;
            yield return Shot("24-achievements-large");
            app.Hud.Get<Slider>("size").value = 1;
            yield return Tap(Key.Escape);
            Check("Back to the pause screen", app.Hud.IsOpen("pause") && !app.Hud.IsOpen("achievements"));
            Press("to-title");
            yield return new WaitForSeconds(0.5f);

            Press("new");
            yield return new WaitForSeconds(0.5f);
            app.Game.S.Cheer = 77;
            yield return Tap(Key.Escape);
            Press("to-title");
            yield return new WaitForSeconds(0.5f);
            Press("load");
            yield return Shot("25-slots");
            Check("Two careers in two files", File.Exists(Path.Combine(folder, "save.json")) && File.Exists(Path.Combine(folder, "save-2.json")));
            Press("slot-0");
            yield return new WaitForSeconds(0.5f);
            Check("The first drawer holds the first career", app.Game.S.Cheer != 77 && app.Game.S.Seeds > 0);
            yield return Tap(Key.Escape);
            Press("to-title");
            yield return new WaitForSeconds(0.5f);
            Press("load");
            yield return new WaitForSeconds(0.5f);
            Press("slot-delete-1");
            yield return Shot("26-delete");
            Press("continue");
            yield return null;
            Check("Buttons under a dialog do nothing", app.Hud.IsOpen("title") && app.Hud.IsOpen("dialog"));
            Press("dialog-1");
            yield return new WaitForSeconds(0.5f);
            Check("Deleting removes only that career", File.Exists(Path.Combine(folder, "save.json")) && !File.Exists(Path.Combine(folder, "save-2.json")));
            Press("slots-close");
            Press("continue");
            yield return new WaitForSeconds(0.5f);

            yield return Tap(Key.F1);
            double cheer = app.Game.S.Cheer;
            Press("cheat-3");
            Press("cheat-0");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("28-debug-menu");
            Check("Cheats work and switch saving off", app.Game.S.Cheer > cheer * 50 && app.SaveOff && app.Rig.Free != null);
            yield return Tap(Key.F2);
            yield return Tap(Key.F1);
            Check("Landing gives the player back", app.Rig.Free == null && app.Autopilot == null);
            yield return Tap(Key.Escape);
            Press("to-title");
            yield return new WaitForSeconds(0.5f);
            Press("continue");
            yield return new WaitForSeconds(0.5f);
            Check("The real save is untouched by cheats", !app.SaveOff && app.Game.S.Cheer < cheer * 2);

            GameState first = RingState(1);
            first.GnomesMet = false;
            first.Upgrades[(int)Upgrade.Gnomes] = 0;
            Load(first);
            Drive(0, 0, Vector2.zero);
            yield return new WaitForSeconds(0.5f);
            app.OpenSheet();
            yield return new WaitForSeconds(0.5f);
            Press("upgrade-6");
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(3);
            yield return Shot("27-arrival");
            yield return new WaitForSeconds(11);
            Check("The arrival ends by itself", app.Hud.IsOpen("hud") && app.Game.S.GnomesMet);

            // The fifth level of two things at once: both have their showing after the sheet is closed, and only once.
            GameState fifth = RingState(1);
            fifth.Upgrades[(int)Upgrade.Speed] = fifth.Upgrades[(int)Upgrade.Gnomes] = 4;
            fifth.Cheer = 1e12;
            Load(fifth);
            Drive(0, 0, Vector2.zero);
            yield return new WaitForSeconds(0.5f);
            app.OpenSheet();
            yield return new WaitForSeconds(0.5f);
            Press("upgrade-0");
            Press("upgrade-6");
            yield return Tap(Key.Escape);
            yield return new WaitForSeconds(2.6f);
            Check("New boots are shown off, also when Escape closes the sheet", app.InScene && app.Player.Showing);
            yield return Shot("27-showcase");
            yield return Tap(Key.Space);
            yield return new WaitForSeconds(1);
            Check("Then the gnomes have their scene", app.InScene && app.Gnomes.Acting);
            yield return Shot("27-team-building");
            yield return Tap(Key.Space);
            yield return new WaitForSeconds(0.5f);
            Check("Space skips both and nobody jumps", !app.InScene && app.Hud.IsOpen("hud") && app.Game.Lift == 0);
            app.OpenSheet();
            Press("upgrade-0");
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(0.5f);
            Check("The sixth level is no occasion", !app.InScene);

            // A big order: the first team, its fifth level and two pieces of gear. The camera is on each scene, and nothing is delivered behind its back.
            GameState big = RingState(1);
            big.Upgrades[(int)Upgrade.Speed] = big.Upgrades[(int)Upgrade.Rolling] = 4;
            big.Upgrades[(int)Upgrade.Gnomes] = 0;
            big.GnomesMet = false;
            big.Cheer = 1e12;
            Load(big);
            yield return new WaitForSeconds(0.5f);
            app.OpenSheet();
            yield return new WaitForSeconds(0.3f);
            Press("upgrade-" + (int)Upgrade.Speed);
            for (int i = 0; i < 5; i++) Press("upgrade-" + (int)Upgrade.Gnomes);
            Press("upgrade-" + (int)Upgrade.Rolling);
            yield return Tap(Key.Escape);
            int shows = 0, acts = 0, unseen = 0, behind = 0;
            while (app.InScene && shows + acts < 9)
            {
                yield return new WaitForSeconds(1.5f);
                if (app.Gnomes.Acting) { acts++; if ((app.Rig.transform.position - app.Gnomes.View.position).magnitude > 0.5f) unseen++; }
                else { shows++; if (app.Gnomes.Delivering) behind++; }
                app.SkipScene();
                yield return null;
            }
            Check("A big order shows every scene on camera: " + shows + " shows, " + acts + " gnome scenes, " + unseen + " unseen, " + behind + " deliveries behind", shows == 2 && acts == 2 && unseen == 0 && behind == 0);

            // An order that is felled together with its tree is not shown, and not forgotten either.
            GameState felled = RingState(2);
            felled.Water = Tuning.WaterFor(50);
            felled.Upgrades[(int)Upgrade.Speed] = 4;
            felled.Cheer = 1e12;
            Load(felled);
            yield return new WaitForSeconds(0.5f);
            app.OpenSheet();
            yield return new WaitForSeconds(0.5f);
            Press("upgrade-0");
            app.AskReplant();
            yield return new WaitForSeconds(0.3f);
            Press("dialog-1");
            yield return new WaitForSeconds(0.5f);
            app.OpenSheet();
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(0.5f);
            Check("Replanting drops the showing", !app.InScene && app.Game.S.Replants == 1 && app.Game.S.TierSeen[(int)Upgrade.Speed] == 0);

            GameState last = RingState(4);
            last.Water = Tuning.WaterFor(999.9999);
            last.Milestones = Tuning.MilestoneHeights.Length;
            last.BestDeposit = last.Water;
            Load(last);
            yield return new WaitForSeconds(6);
            yield return Shot("30-ending");
            yield return new WaitForSeconds(9);
            Check("The finale follows the ending", app.InScene);
            app.SkipScene();
            yield return new WaitForSeconds(1);
            Check("The credits follow the finale", app.Hud.IsOpen("credits") && !app.Hud.IsOpen("dialog"));
            yield return new WaitForSeconds(9);
            yield return Shot("31-credits-start");
            Time.timeScale = 12;
            yield return new WaitForSeconds(18);
            Time.timeScale = 1;
            yield return Shot("31-credits-middle");
            Time.timeScale = 12;
            VisualElement roll = app.Hud.Get<VisualElement>("credits-roll");
            for (float t = 0; t < 120 && roll.worldBound.yMax > roll.parent.worldBound.yMax - 60; t += Time.deltaTime) yield return null;
            Time.timeScale = 1;
            yield return Shot("31-credits-end");
            Time.timeScale = 12;
            for (float t = 0; t < 120 && app.Hud.IsOpen("credits"); t += Time.deltaTime) yield return null;
            Time.timeScale = 1;
            yield return new WaitForSeconds(0.5f);
            Check("The roll ends by itself and the memo follows", !app.Hud.IsOpen("credits") && app.Hud.IsOpen("dialog"));
            yield return Shot("31-ending-memo");
        }

        /// <summary>Checks keyboard and mouse through the same path as a player's devices.</summary>
        IEnumerator RealInput()
        {
            GameState s = app.Game.S;
            float z = s.PlayerZ;
            Vector2 middle = new Vector2(Screen.width, Screen.height) * 0.5f;
            Check("A new game starts without a ball", !s.HasBall);
            Keys(Key.S);
            yield return new WaitForSeconds(0.8f);
            Keys();
            Check("S walks backwards, " + z + " to " + s.PlayerZ, s.PlayerZ < z - 1);
            Hold(true);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("03-rolling-a-ball");
            yield return new WaitForSeconds(0.9f);
            Check("Holding the right button makes a ball", s.HasBall && app.Game.Pushing);
            float ball = s.BallZ, before = s.BallDiameter;
            Keys(Key.W);
            yield return new WaitForSeconds(0.4f);
            Check("W pushes it, " + ball + " to " + s.BallZ, s.BallZ > ball + 0.4f);
            Keys(Key.S);
            yield return new WaitForSeconds(1.2f);
            ball = s.BallZ;
            yield return new WaitForSeconds(0.5f);
            Check("S does not pull it", Mathf.Abs(s.BallZ - ball) < 0.05f);
            float heading = app.Game.HeadingX, viewed = app.Player.Yaw;
            Keys(Key.D);
            yield return new WaitForSeconds(0.7f);
            Check("D steers to the right and turns the view along", app.Game.HeadingX > heading + 0.3f && Mathf.DeltaAngle(viewed, app.Player.Yaw) > 15);
            Keys(Key.W, Key.LeftShift);
            yield return new WaitForSeconds(0.3f);
            Check("Shift charges", app.Game.Charging);
            yield return new WaitForSeconds(0.7f);
            Check("Rolling makes it grow, " + before + " to " + s.BallDiameter, s.BallDiameter > before * 1.02f);
            Keys();
            Hold(false);
            yield return new WaitForSeconds(0.2f);
            Check("Letting go stops pushing", !app.Game.Pushing && s.HasBall);
            float yaw;
            yaw = app.Player.Yaw;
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

            app.Player.Face(Mathf.Atan2(s.BallX - s.PlayerX, s.BallZ - s.PlayerZ) * Mathf.Rad2Deg, 20);
            yield return Tap(Key.Tab);
            var corner = new MouseState { position = new Vector2(4, 4) };
            InputSystem.QueueStateEvent(Mouse.current, corner.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right));
            yield return new WaitForSeconds(0.1f);
            yield return Tap(Key.Tab);
            yield return new WaitForSeconds(0.3f);
            Check("A button held since a menu does not grab the ball", !app.Hud.IsOpen("sheet") && !app.Game.Pushing);
            Hold(false);
            yield return new WaitForSeconds(0.1f);
            Hold(true);
            yield return new WaitForSeconds(0.2f);
            Check("Pressing it again does", app.Game.Pushing);
            Hold(false);
            yield return new WaitForSeconds(0.1f);
            app.Player.Face(180, 20);
            yield return Tap(Key.R);
            yaw = app.Player.Yaw * Mathf.Deg2Rad;
            Check("The shuttle leaves the ball in front of the player", app.Game.CanPush(Mathf.Sin(yaw), Mathf.Cos(yaw)));
            Keys(Key.Space);
            yield return new WaitForSeconds(0.3f);
            Check("Space jumps, " + app.Game.Lift, app.Game.Lift > 0.5f && app.Player.Eye.y > 2.1f);
            Keys();
            yield return new WaitForSeconds(0.9f);
            Keys(Key.LeftCtrl);
            yield return new WaitForSeconds(0.6f);
            Check("Ctrl crouches", app.Game.Crouching && app.Player.Eye.y < 1.1f);
            Keys();
            yield return new WaitForSeconds(0.6f);
            bool kicked = false;
            app.Game.Kicked += (x, z) => kicked = true;
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = middle }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left));
            yield return new WaitForSeconds(0.1f);
            Hold(false);
            Check("The left button kicks", kicked && !app.Game.Pushing);

            // A run turned into a slide.
            app.Player.Face(180, 10);
            Keys(Key.W, Key.LeftShift);
            yield return new WaitForSeconds(0.8f);
            Keys(Key.W, Key.LeftShift, Key.LeftCtrl);
            yield return new WaitForSeconds(0.2f);
            Check("Ducking at a run slides", app.Game.Sliding);
            yield return Shot("04-slide");
            Keys();
            yield return new WaitForSeconds(1);

            // Another ball, well away from the first. The kick has sold the one there was.
            app.Player.Face(180, 30);
            if (!s.HasBall)
            {
                Hold(true);
                yield return new WaitForSeconds(1.5f);
                Hold(false);
                yield return new WaitForSeconds(0.5f);
            }
            // Backs away from it, turns round and rolls the next one.
            Keys(Key.S, Key.LeftShift);
            yield return new WaitForSeconds(0.9f);
            Keys();
            yield return new WaitForSeconds(0.5f);
            app.Player.Face(0, 30);
            yield return new WaitForSeconds(0.2f);
            Hold(true);
            yield return new WaitForSeconds(1.5f);
            Check("A second snowball can be rolled, " + s.Resting.Count, s.HasBall && s.Resting.Count == 1);
            Hold(false);
            yield return new WaitForSeconds(0.5f);
            // Far enough back to see both.
            app.Player.Face(180, 20);
            Keys(Key.S);
            yield return new WaitForSeconds(0.8f);
            Keys();
            yield return Shot("05-two-balls");

            // Balls far off on several sides, each with its marker.
            s.Resting.Clear();
            s.HasBall = true;
            s.BallDiameter = 1; s.BallX = -12; s.BallZ = -34;
            s.Resting.Add(new SnowBall { X = 14, Z = -36, Diameter = 1.4f });
            s.Resting.Add(new SnowBall { X = 2, Z = 24, Diameter = 2 });
            app.World.Ball.Snap(s);
            s.PlayerX = 0; s.PlayerZ = -13;
            app.Player.Face(180, 8);
            yield return new WaitForSeconds(1);
            int marked = app.Hud.Get<VisualElement>("markers").Query(className: "on").ToList().Count;
            Check("Every snowball has its marker, " + marked, marked == 3);
            yield return Shot("05a-markers");

            app.PlayCredits();
            yield return new WaitForSeconds(1);
            Check("The credits can be played from the debug menu", app.Hud.IsOpen("credits"));
            VisualElement roll = app.Hud.Get<VisualElement>("credits-roll");
            float from = roll.style.translate.value.y.value;
            yield return new WaitForSeconds(1);
            float slow = from - roll.style.translate.value.y.value;
            Keys(Key.Space);
            yield return null;
            from = roll.style.translate.value.y.value;
            yield return new WaitForSeconds(1);
            float fast = from - roll.style.translate.value.y.value;
            Keys();
            Check("Holding Space hurries the credits, " + slow + " then " + fast, fast > slow * 3 && app.Hud.IsOpen("credits"));
            yield return Tap(Key.Escape);
            yield return new WaitForSeconds(0.5f);
            Check("Escape ends the credits and nothing else", !app.Hud.IsOpen("credits") && !app.Hud.IsOpen("pause") && app.Hud.IsOpen("hud") && app.Game.Lift == 0);

            // Two balls set out on the avenue, the first with something in it, then each taken up and sold.
            Binds.Reset();
            s.Resting.Clear();
            s.HasBall = true;
            s.BallDiameter = 1; s.BallX = 0; s.BallZ = -19;
            s.PlayerX = 0; s.PlayerZ = -13;
            app.World.Ball.Snap(s);
            app.World.Ball.Stick(new MeshBuilder().Box(Vector3.up * 0.5f, new Vector3(0.4f, 1, 0.4f), Paint.Plain(0xC22F38, 0.5f), 0.05f).Build("Stuck in it"), 0.5f, new Vector3(0, 0.7f, 0.7f).normalized, Quaternion.Euler(45, 0, 0));
            app.Player.Face(180, 30);
            yield return new WaitForSeconds(1);
            Hold(true);
            yield return new WaitForSeconds(1.6f);
            Hold(false);
            Check("The first stays behind, " + s.Resting.Count, s.HasBall && s.Resting.Count == 1);
            s.PlayerZ = -10;
            app.Player.Face(180, 18);
            yield return Shot("05b-both");
            s.PlayerZ = -17.4f;
            app.Player.Face(180, 30);
            yield return new WaitForSeconds(1);
            Vector3 eye = app.Player.Eye;
            float jump = 0;
            Hold(true);
            for (float t = 0; t < 1; t += Time.deltaTime) { yield return null; jump = Mathf.Max(jump, (app.Player.Eye - eye).magnitude); eye = app.Player.Eye; }
            Check("Taking up the other one moves the view no further than " + jump, app.Game.Pushing && s.Resting.Count == 1 && jump < 0.5f);
            yield return Shot("05c-taken");
            Hold(false);
            for (int sale = 0; sale < 2; sale++)
            {
                if (sale == 1)
                {
                    SnowBall other = s.Resting[0];
                    s.PlayerX = other.X; s.PlayerZ = other.Z + 1.6f;
                    app.Player.Face(180, 30);
                    yield return new WaitForSeconds(0.8f);
                    Hold(true);
                    yield return new WaitForSeconds(0.3f);
                    Hold(false);
                    Check("And the one left after a sale, " + s.Resting.Count, s.HasBall && s.Resting.Count == 0);
                }
                yield return Tap(Key.R);
                yield return new WaitForSeconds(0.5f);
                Hold(true);
                Keys(Key.W);
                for (float t = 0; t < 5 && s.HasBall; t += Time.deltaTime) yield return null;
                Keys();
                Hold(false);
                Check("Ball " + (sale + 1) + " is sold", !s.HasBall);
                yield return new WaitForSeconds(1.5f);
            }

            // Another key for jumping, chosen in the settings.
            yield return Tap(Key.Escape);
            Press("pause-settings");
            Press("tab-2");
            yield return null;
            yield return Shot("06-controls");
            Press("bind-5");
            yield return new WaitForSeconds(0.2f);
            yield return Tap(Key.G);
            Check("A new key is taken, " + Binds.Name(Deed.Jump), Binds.Name(Deed.Jump) == "G" && app.Hud.Get<Button>("bind-5").text == "G" && app.Hud.IsOpen("settings"));
            Press("bind-5");
            yield return new WaitForSeconds(0.2f);
            yield return Tap(Key.Escape);
            Check("Escape gives up choosing", Binds.Name(Deed.Jump) == "G" && app.Hud.IsOpen("settings"));
            Press("settings-close");
            yield return Tap(Key.Escape);
            yield return Tap(Key.G);
            Check("The new key jumps", app.Game.Lift > 0);
            yield return new WaitForSeconds(1);
            Binds.Set(Deed.Grip, (int)Key.E);
            Keys(Key.E);
            yield return new WaitForSeconds(0.1f);
            Keys();
            yield return Shot("07-rebound");
            Binds.Reset();
            Check("Reset gives the old keys back", Binds.Name(Deed.Jump) == "Space" && Binds.Code(Deed.Grip) == Binds.RightMouse);
            Check("A save was written", File.Exists(Path.Combine(tourFolder, "save", "save.json")));
            s.Cheer = 0;
        }

        static void Keys(params Key[] down) { InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(down)); }

        static IEnumerator Tap(Key key)
        {
            Keys(key);
            yield return new WaitForSeconds(0.1f);
            Keys();
            yield return new WaitForSeconds(0.2f);
        }

        static void Hold(bool down)
        {
            var state = new MouseState { position = new Vector2(Screen.width, Screen.height) * 0.5f };
            InputSystem.QueueStateEvent(Mouse.current, down ? state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right) : state);
        }

        static void Check(string what, bool ok) { Debug.Log("TOUR " + (ok ? "ok: " : "FAILED: ") + what); }

        /// <summary>Pushes towards the best thing nearby.</summary>
        public App.Intent Seek()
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
            if (!g.S.HasBall || !g.Pushing)
            {
                Vector2 look = g.S.HasBall ? new Vector2(g.S.BallX - g.S.PlayerX, g.S.BallZ - g.S.PlayerZ) : new Vector2(g.S.PlayerX, g.S.PlayerZ);
                app.Player.Face(Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg, 12);
                return new App.Intent { Push = Time.frameCount % 200 > 2 };
            }
            float heading = Mathf.Atan2(g.HeadingX, g.HeadingZ) * Mathf.Rad2Deg, turn = Mathf.DeltaAngle(heading, Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg);
            app.Player.Face(heading, 6);
            return new App.Intent { Move = new Vector2(Mathf.Clamp(turn / 15, -1, 1), 1), Push = true };
        }

        public void Press(string button)
        {
            Button b = app.Hud.Get<Button>(button);
            using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        public IEnumerator Shot(string label)
        {
            yield return new WaitForSeconds(0.6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(tourFolder, label + ".png"));
            yield return null;
            yield return null;
        }
    }
}
#endif
