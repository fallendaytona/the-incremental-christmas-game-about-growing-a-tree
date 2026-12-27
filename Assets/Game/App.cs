using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>The only component in the scene. Builds everything, runs the game loop and handles the screens.</summary>
    public class App : MonoBehaviour
    {
        const float StepSeconds = 1f / 60;
        const float AutosaveSeconds = 30;

        // Saved assets, so the build keeps their shaders.
        public Material Surface, Outline, Glow, Soft, Cone, Sky, Ink;
        public Font Letters;
        public AudioClip[] Clips;
        public PanelSettings Panel;
        public VisualTreeAsset Layout;
        public UnityEngine.Rendering.VolumeProfile Look;

        enum Screen_ { Title, Playing, Sheet, Pause, Ornament, Dialog, Ending, Scene }

        public Game Game { get; private set; }
        public Hud Hud { get; private set; }
        public CameraRig Rig { get; private set; }
        public WorldView World { get; private set; }
        public FirstPerson Player { get; private set; }
        public Gnomes Gnomes { get; private set; }
        public Effects Effects { get; private set; }
        public Fires Fires { get; private set; }
        public TreeView Tree { get; private set; }
        public IceWalls Walls { get; private set; }
        public Settings Settings { get; private set; }

        Sound sound;
        UnityEngine.Rendering.Universal.MotionBlur motionBlur;
        UnityEngine.Rendering.Universal.Bloom bloom;
        UnityEngine.Rendering.Universal.ColorAdjustments colour;
        /// <summary>One file and its last known content per save slot; null means empty.</summary>
        readonly SaveFile[] files = new SaveFile[3];
        readonly GameState[] saves = new GameState[3];
        int slot;
        Screen_ screen;
        bool settingsOpen, saveFailed;
        float accumulator, autosaveIn, bulletinIn = 60, endingFor;
        Vector2 previousBall, previousPlayer;
        int blockedCount;
        // A click that closed a menu must not grab the ball.
        bool gripReady;

        /// <summary>What the player wants: x to the side and y ahead as the player sees it, holding on, and hurrying.</summary>
        public struct Intent { public Vector2 Move; public bool Push, Fast; }

        /// <summary>Set by the development tools to replace the player's input.</summary>
        public Func<Intent> Autopilot;
        /// <summary>Set by the development tools, so that a test run never takes the mouse away.</summary>
        public bool FreePointer;
        /// <summary>Set by the development menu: it needs the pointer, and a game that was tampered with is not saved.</summary>
        public bool ReleasePointer, SaveOff;

        void Awake()
        {
            Texture2D dot = Dot();
            Kit.Surface = Surface; Kit.Outline = Outline; Kit.Glow = new Material(Glow); Kit.Soft = new Material(Soft); Kit.Cone = Cone; Kit.Ink = new Material(Ink); Kit.Letters = Letters;
            Kit.Glow.mainTexture = Kit.Soft.mainTexture = dot;
            RenderSettings.skybox = Sky;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.10f, 0.14f, 0.28f);
            RenderSettings.ambientEquatorColor = new Color(0.09f, 0.10f, 0.19f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.06f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.035f, 0.05f, 0.11f);
            var moon = new GameObject("Moon").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.76f, 1);
            moon.intensity = 0.42f;
            moon.shadows = LightShadows.Soft;
            moon.transform.rotation = Quaternion.Euler(38, -38, 0);
            RenderSettings.sun = moon;
            var volume = new GameObject("Look").AddComponent<UnityEngine.Rendering.Volume>();
            volume.sharedProfile = Look;
            volume.profile.TryGet(out motionBlur);
            volume.profile.TryGet(out bloom);
            volume.profile.TryGet(out colour);

            sound = new GameObject("Sound").AddComponent<Sound>();
            sound.Build(Clips);
            World = Part<WorldView>("World");
            World.Build();
            Tree = Part<TreeView>("Tree");
            Tree.Build();
            Walls = Part<IceWalls>("Ice walls");
            Walls.Build();
            Effects = Part<Effects>("Effects");
            Effects.Build(World);
            Fires = Part<Fires>("Fires");
            Fires.Build(World);
            Gnomes = Part<Gnomes>("Gnomes");
            Gnomes.Build();
            Gnomes.Spoke += (who, line) => Hud.Speak(who, line);
            Rig = Part<CameraRig>("Camera");
            Player = Part<FirstPerson>("Player");
            Rig.Build(Player, Tree);
            Player.Build(Rig.transform);

            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = Panel;
            document.visualTreeAsset = Layout;
            var gear = new Mesh[GameState.UpgradeCount];
            var trinkets = new Mesh[GameState.OrnamentCount];
            for (int i = 0; i < gear.Length; i++) gear[i] = Icons.Gear((Upgrade)i);
            for (int i = 0; i < trinkets.Length; i++) trinkets[i] = Icons.Trinket((Ornament)i);
            Hud = new Hud(document.rootVisualElement, Icons.Render(gear), Icons.Render(trinkets));
            WireUi();

            string folder = Application.persistentDataPath;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            folder = DebugTools.Attach(this, folder);
#endif
            var damaged = LoadResult.None;
            string locked = null;
            for (int i = 0; i < files.Length; i++)
            {
                // The first slot keeps the name from when there was only one.
                files[i] = new SaveFile(Path.Combine(folder, i == 0 ? "save.json" : "save-" + (i + 1) + ".json"));
                LoadResult result = LoadResult.None;
                try { result = files[i].Load(out saves[i]); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { locked = e.Message; }
                if (result == LoadResult.Damaged || result == LoadResult.FromBackup && damaged == LoadResult.None) damaged = result;
                if (saves[i] != null && (saves[slot] == null || saves[i].SavedAtUtcTicks > saves[slot].SavedAtUtcTicks)) slot = i;
            }
            Begin(saves[slot] ?? new GameState());
            GoToTitle();
            if (locked != null)
            {
                // Playing on would treat the drawer as empty and write over a good save.
                screen = Screen_.Dialog;
                Hud.Dialog("A save is in use", "Another program is holding one of your saves, perhaps a backup or a virus scan. Nothing was changed. Please try again in a moment.\n\n" + locked, ("Quit", "", Application.Quit));
                return;
            }
            if (damaged == LoadResult.FromBackup)
                Notice("We found your backup", "One of your saves could not be read, so its backup was loaded. You may have lost a few seconds of play. The damaged file was kept in:\n" + folder);
            if (damaged == LoadResult.Damaged)
                Notice("A save could not be read", "Neither the save nor its backup could be read. Nothing was deleted: the files were renamed and kept in:\n" + folder);
        }

        static T Part<T>(string label) where T : Component { return new GameObject(label).AddComponent<T>(); }

        static Texture2D Dot()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude / (n / 2f);
                    t.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(1, 0, r)));
                }
            t.Apply();
            return t;
        }

        void WireUi()
        {
            Click("continue", Continue);
            Click("new", NewGame);
            Click("load", () => ShowSlots("Which career do you want to continue?"));
            Click("slots-close", CloseSlots);
            Click("title-settings", () => ShowSettings(true));
            Click("quit", Application.Quit);
            Click("resume", Resume);
            Click("pause-settings", () => ShowSettings(true));
            Click("to-title", () => { Save(); GoToTitle(); });
            Click("pause-quit", Application.Quit);
            Click("sheet-close", CloseSheet);
            Click("settings-close", () => ShowSettings(false));
            Hud.BuyClicked += Buy;
            Hud.OrnamentClicked += ChooseOrnament;
            Hud.ReplantClicked += AskReplant;

            var full = Hud.Get<Toggle>("fullscreen");
            full.value = Screen.fullScreen;
            full.RegisterValueChangedCallback(e =>
            {
                Resolution r = Screen.currentResolution;
                if (e.newValue) Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
                else Screen.SetResolution(r.width * 3 / 4, r.height * 3 / 4, FullScreenMode.Windowed);
            });
            Settings = new Settings(Hud);
            Settings.Changed += ApplySettings;
            ApplySettings();
        }

        void ApplySettings()
        {
            Settings s = Settings;
            sound.SetVolumes(s["music"] * s["master"], s["sound"] * s["master"], s["voices"]);
            Player.Sensitivity = s["sensitivity"];
            Player.UpsideDown = s.On("invert");
            Player.FieldOfView = s["fov"];
            Player.Motion = Gnomes.Shaking = s.On("motion");
            motionBlur.active = s.On("blur");
            bloom.intensity.value = 1.15f * s["bloom"];
            colour.postExposure.value = 0.55f + (s["brightness"] - 1) * 2;
            QualitySettings.vSyncCount = s.On("vsync") ? 1 : 0;
            Application.targetFrameRate = s.On("vsync") || s["limit"] >= Settings.NoLimit ? -1 : (int)s["limit"];
            int quality = (int)s["quality"];
            var pipeline = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            pipeline.msaaSampleCount = 1 << quality;
            pipeline.renderScale = quality == 0 ? 0.75f : 1;
            pipeline.mainLightShadowmapResolution = quality == 0 ? 1024 : 2048;
        }

        void Click(string button, Action action) { Hud.OnClick(Hud.Get<Button>(button), action); }

        // ---- Starting and saving ----

        public void Begin(GameState state)
        {
            Game = new Game(state);
            World.Bind(Game);
            Tree.Bind(Game);
            Walls.Bind(Game);
            Effects.Bind(Game);
            Fires.Bind(Game);
            Gnomes.Bind(Game);
            Player.Bind(Game);
            Settle();
            accumulator = 0;
            blockedCount = 0;
            Game.Blocked += _ => blockedCount++;
            Game.Made += Settle;
            Game.Deposited += _ => { Settle(); Save(); };
            Game.MilestoneReached += m => Hud.Memo("Memo: " + Words.Metres(Tuning.MilestoneHeights[m]) + " reached", Words.Memo(m));
            Game.Won += () => Sound.Play("Fanfare", 0.9f);
        }

        /// <summary>The ball or the player has jumped, so there is nothing to interpolate from.</summary>
        void Settle() { previousBall = BallAt; previousPlayer = PlayerAt; }

        void Continue()
        {
            double away = SaveFile.SecondsAway(Game.S, DateTime.UtcNow);
            StartPlaying();
            double gain = Game.ApplyOffline(away);
            // Saved at once, so the same absence is never paid twice.
            Save();
            if (gain > 0 && away > 60) Notice("While you were out", Words.Offline(away, gain));
        }

        /// <summary>Starts in the first empty slot, or asks for one when all are in use.</summary>
        void NewGame()
        {
            int free = Array.IndexOf(saves, null);
            if (free >= 0) StartNew(free);
            else ShowSlots("All three drawers are full. Delete one to start over.");
        }

        void StartNew(int into)
        {
            slot = into;
            Begin(new GameState());
            StartPlaying();
            Save();
        }

        bool slotsOpen;

        void ShowSlots(string title)
        {
            slotsOpen = true;
            Hud.ShowSlots(title, saves, PickSlot, AskDelete);
        }

        void CloseSlots()
        {
            slotsOpen = false;
            Hud.Show("slots", false);
            Hud.Focus("load");
        }

        void PickSlot(int i)
        {
            CloseSlots();
            if (saves[i] == null) { StartNew(i); return; }
            slot = i;
            Begin(saves[i]);
            Continue();
        }

        void AskDelete(int i)
        {
            Screen_ back = screen;
            screen = Screen_.Dialog;
            Hud.Dialog("Delete drawer " + (i + 1) + "?", Words.Slot(saves[i]) + "\n\nThis save and its backup will be deleted. This cannot be undone.",
                ("Keep it", "plain", () => { CloseDialog(); screen = back; }),
                ("Delete", "danger", () =>
                {
                    CloseDialog();
                    screen = back;
                    try { files[i].Delete(); saves[i] = null; }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Notice("The save could not be deleted", e.Message); return; }
                    if (i == slot)
                    {
                        // The title shows the newest career that is left.
                        for (int k = 0; k < saves.Length; k++) if (saves[k] != null && (saves[slot] == null || saves[k].SavedAtUtcTicks > saves[slot].SavedAtUtcTicks)) slot = k;
                        Begin(saves[slot] ?? new GameState());
                    }
                    Hud.Get<Button>("continue").SetEnabled(saves[slot] != null);
                    ShowSlots("Which career do you want to continue?");
                }));
        }

        void StartPlaying()
        {
            Hud.Show("title", false);
            Hud.Show("hud", true);
            Hud.ClearMemos();
            // A warning that was cleared with them has to come again.
            saveFailed = false;
            Rig.Mode = CameraRig.Shot.Play;
            autosaveIn = AutosaveSeconds;
            screen = Screen_.Playing;
        }

        void GoToTitle()
        {
            Hud.Show("pause", false);
            Hud.Show("sheet", false);
            Hud.Show("hud", false);
            Hud.Show("title", true);
            Hud.Tag(Game, Rig.Camera, false);
            Hud.TagWall(Game, Rig.Camera, false);
            Rig.Mode = CameraRig.Shot.Title;
            screen = Screen_.Title;
            // After tampering, the title shows the last real save again.
            if (SaveOff)
            {
                Time.timeScale = 1; Autopilot = null; Rig.Free = null;
                SaveOff = false; saves[slot] = null; files[slot].Load(out saves[slot]); Begin(saves[slot] ?? new GameState());
            }
            Hud.Get<Button>("continue").SetEnabled(saves[slot] != null);
            Hud.Focus(saves[slot] != null ? "continue" : "new");
        }

        bool Started { get { return Hud != null && !Hud.IsOpen("title"); } }

        void Save()
        {
            if (SaveOff) return;
            saves[slot] = Game.S;
            try
            {
                files[slot].Write(Game.S, DateTime.UtcNow);
                saveFailed = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Save failed: " + e.Message);
                if (!saveFailed) Hud.Memo("Your game could not be saved", e.Message + "\nThe game keeps trying.");
                saveFailed = true;
            }
        }

        void OnApplicationQuit()
        {
            if (Started) Save();
            PlayerPrefs.Save();
        }

        // ---- Screens ----

        void Pause()
        {
            if (screen != Screen_.Playing) return;
            screen = Screen_.Pause;
            Save();
            Hud.Get<Label>("stats").text = Words.Stats(Game.S) + (saveFailed ? "\n\nYour game could not be saved. If you quit now, you lose what came after the last save." : "");
            Hud.Show("pause", true);
            Hud.Focus("resume");
        }

        public void OpenSheet()
        {
            if (screen != Screen_.Playing) return;
            screen = Screen_.Sheet;
            Hud.Show("sheet", true);
            Hud.Focus("upgrade-0");
            Sound.Play("Paper", 0.7f);
        }

        void CloseSheet()
        {
            Hud.Show("sheet", false);
            screen = Screen_.Playing;
            Sound.Play("Paper", 0.5f, 1.2f);
        }

        void Resume()
        {
            Hud.Show("pause", false);
            screen = Screen_.Playing;
        }

        public void ShowSettings(bool open)
        {
            settingsOpen = open;
            Hud.Show("settings", open);
            if (open) Hud.Focus("tab-" + Settings.Page);
            else { PlayerPrefs.Save(); Hud.Focus(screen == Screen_.Title ? "title-settings" : "pause-settings"); }
        }

        void Notice(string title, string body)
        {
            Screen_ back = screen;
            screen = Screen_.Dialog;
            Hud.Dialog(title, body, ("Noted", "", () => { CloseDialog(); screen = back; if (back == Screen_.Title) Hud.Focus("continue"); }));
        }

        void CloseDialog()
        {
            Hud.Show("dialog", false);
            screen = Screen_.Playing;
        }

        public void AskReplant()
        {
            if (screen != Screen_.Sheet || !Game.CanReplant) return;
            Hud.Show("sheet", false);
            screen = Screen_.Dialog;
            Hud.Dialog("Proposal: strategic replanting", Words.Replant(Game),
                ("Keep growing", "plain", CloseDialog),
                ("Replant", "danger", () =>
                {
                    CloseDialog();
                    Game.Replant();
                    World.Refresh();
                    World.Ball.Snap(Game.S);
                    Tree.Replanted();
                    Walls.Replanted();
                    Settle();
                    Hud.ClearMemos();
                    Hud.Memo("Memo: a fresh start", "The old tree has been let go. We thank it for its service and wish it well in the fireplace.");
                    Save();
                }));
        }

        void Buy(Upgrade u)
        {
            if (screen != Screen_.Sheet || !Game.Buy(u)) return;
            Player.Bought(u);
            Hud.Bought(u);
            Sound.Play("Bell", 0.35f, 1.3f);
            if (Game.S.HintsSeen == 3) Game.S.HintsSeen = 4;
            Save();
            if (u == Upgrade.Gnomes && !Game.S.GnomesMet) StartArrival();
        }

        void ChooseOrnament(int slot)
        {
            if (screen != Screen_.Ornament || !Game.ChooseOrnament(slot)) return;
            Tree.RefreshBaubles();
            Sound.Play("Bell", 0.6f);
            Save();
            Hud.Show("ornaments", false);
            screen = Screen_.Playing;
        }

        /// <summary>The first gnomes are introduced properly.</summary>
        void StartArrival()
        {
            Game.S.GnomesMet = true;
            Hud.Show("sheet", false);
            Hud.Show("hud", false);
            Hud.Show("scene", true);
            Hud.Tag(Game, Rig.Camera, false);
            Hud.TagWall(Game, Rig.Camera, false);
            Gnomes.StartArrival();
            Rig.Scene = Gnomes.View;
            Rig.Mode = CameraRig.Shot.Scene;
            Rig.Cut();
            screen = Screen_.Scene;
        }

        void FinishArrival()
        {
            Gnomes.EndArrival();
            Hud.Show("scene", false);
            Hud.Show("hud", true);
            Rig.Mode = CameraRig.Shot.Play;
            Rig.Cut();
            screen = Screen_.Playing;
        }

        void StartEnding()
        {
            screen = Screen_.Ending;
            endingFor = 0;
            Hud.Show("hud", false);
            Hud.Tag(Game, Rig.Camera, false);
            Hud.TagWall(Game, Rig.Camera, false);
            Rig.Mode = CameraRig.Shot.Ending;
            Save();
        }

        void FinishEnding()
        {
            screen = Screen_.Dialog;
            Hud.Dialog("Target met", Words.Ending(Game),
                ("Keep growing", "", () => { CloseDialog(); StartPlaying(); }),
                ("Go to title", "plain", () => { CloseDialog(); GoToTitle(); }));
        }

        // ---- Loop ----

        Vector2 BallAt { get { return new Vector2(Game.S.BallX, Game.S.BallZ); } }
        float Heading { get { return Mathf.Atan2(Game.HeadingX, Game.HeadingZ) * Mathf.Rad2Deg; } }
        Vector2 PlayerAt { get { return new Vector2(Game.S.PlayerX, Game.S.PlayerZ); } }

        void Update()
        {
            Keyboard keys = Keyboard.current;
            bool escape = keys != null && keys.escapeKey.wasPressedThisFrame;
            if (keys != null)
            {
                bool tab = keys.tabKey.wasPressedThisFrame;
                if (escape && settingsOpen) ShowSettings(false);
                else if (escape && slotsOpen && screen == Screen_.Title) CloseSlots();
                else if (screen == Screen_.Sheet && (escape || tab)) CloseSheet();
                else if (screen == Screen_.Pause && escape) Resume();
                else if (screen == Screen_.Playing && escape) Pause();
                else if (screen == Screen_.Playing && tab) OpenSheet();
            }

            if (screen == Screen_.Scene && (!Gnomes.Arriving || escape || keys != null && keys.spaceKey.wasPressedThisFrame)) FinishArrival();

            if (screen == Screen_.Sheet && keys != null)
                for (int i = 0; i < 9; i++)
                    if (keys[Key.Digit1 + i].wasPressedThisFrame) Buy((Upgrade)i);

            // The interface would grow under the hand that drags the slider, so its size waits for the button to be let go.
            var size = new Vector2Int(Mathf.RoundToInt(1920 / Settings["size"]), Mathf.RoundToInt(1080 / Settings["size"]));
            if (Panel.referenceResolution != size && (Mouse.current == null || !Mouse.current.leftButton.isPressed)) Panel.referenceResolution = size;
            AudioListener.pause = !Application.isFocused && !Settings.On("background");

            bool playing = screen == Screen_.Playing;
            bool holdPointer = playing && Application.isFocused && !FreePointer && !ReleasePointer;
            UnityEngine.Cursor.lockState = holdPointer ? CursorLockMode.Locked : CursorLockMode.None;
            UnityEngine.Cursor.visible = !holdPointer;
            if (playing)
            {
                Intent want = Autopilot != null ? Autopilot() : ReadInput(keys);
                float yaw = Player.Yaw * Mathf.Deg2Rad;
                bool wonBefore = Game.S.Won;
                accumulator = Mathf.Min(accumulator + Time.deltaTime, 0.25f);
                while (accumulator >= StepSeconds)
                {
                    accumulator -= StepSeconds;
                    Settle();
                    bool held = Game.Pushing;
                    float heading = Heading;
                    Game.Drive(StepSeconds, want.Move.y, want.Move.x, Mathf.Sin(yaw), Mathf.Cos(yaw), want.Push, want.Fast);
                    // Steering turns the player around the ball, so the view turns along.
                    if (held && Game.Pushing && Autopilot == null) Player.Face(Player.Yaw + Mathf.DeltaAngle(heading, Heading), Player.Pitch);
                }
                autosaveIn -= Time.deltaTime;
                if (autosaveIn <= 0) { autosaveIn = AutosaveSeconds; Save(); }
                Chatter();
                if (Game.S.Won && !wonBefore) StartEnding();
                else if (Game.S.Pending.Count > 0) { screen = Screen_.Ornament; Hud.ShowOffers(Game); }
            }
            else
            {
                gripReady = false;
                if (screen == Screen_.Ending)
                {
                    endingFor += Time.deltaTime;
                    if (endingFor > 13) FinishEnding();
                }
            }
            float speed = !Game.S.HasBall ? 0 : new Vector2(Game.VelocityX, Game.VelocityZ).magnitude / Game.Speed;
            sound.Tick(playing ? speed : 0, Game.S.BallDiameter, Rig.transform.position.y, screen == Screen_.Title);
        }

        void LateUpdate()
        {
            float share = accumulator / StepSeconds, facing = Player.Yaw * Mathf.Deg2Rad, newX, newZ;
            Game.NewBallSpot(Mathf.Sin(facing), Mathf.Cos(facing), out newX, out newZ);
            var f = new Frame
            {
                Dt = screen == Screen_.Playing || screen == Screen_.Ending || screen == Screen_.Title || screen == Screen_.Scene ? Time.deltaTime : 0,
                Ball = Vector2.Lerp(previousBall, BallAt, share),
                Player = Vector2.Lerp(previousPlayer, PlayerAt, share),
                Diameter = Game.S.BallDiameter,
                Yaw = Player.Yaw,
                Heading = Heading,
                HasBall = Game.S.HasBall,
                Making = Game.Making,
                MakingAt = new Vector2(newX, newZ),
                Eye = Rig.transform.position,
                Playing = Rig.Mode == CameraRig.Shot.Play
            };
            if (screen == Screen_.Scene) { Rig.Scene = Gnomes.View; Rig.SceneFov = Gnomes.ViewFov; }
            World.Ball.Tick(f);
            Player.Tick(f);
            Rig.Tick(f);
            f.Eye = Rig.transform.position;
            if (Player.Motion && f.Playing) Rig.Shake(Effects.Shake, f.Dt);
            World.Tick(f);
            Tree.Tick(f);
            Walls.Tick(f);
            Effects.Tick(f);
            Fires.Tick(f);
            Gnomes.Tick(f);
            Hud.TickBubbles(Rig.Camera, f.Dt);
            if (screen == Screen_.Title || screen == Screen_.Ending || screen == Screen_.Scene) return;
            Hud.Refresh(Game, screen == Screen_.Playing);
            float yaw = Player.Yaw * Mathf.Deg2Rad;
            Hud.Prompt(screen == Screen_.Playing, Game.Pushing, Game.CanPush(Mathf.Sin(yaw), Mathf.Cos(yaw)), Game.S.HasBall, Game.CanMake(Mathf.Sin(yaw), Mathf.Cos(yaw)), Game.Making);
            Hud.Tag(Game, Rig.Camera, screen == Screen_.Playing);
            Hud.TagWall(Game, Rig.Camera, screen == Screen_.Playing);
            Hud.Mark(Game, Rig.Camera, screen == Screen_.Playing);
        }

        Intent ReadInput(Keyboard keys)
        {
            var want = new Intent();
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (UnityEngine.Cursor.lockState == CursorLockMode.Locked || FreePointer) Player.Look(mouse.delta.ReadValue());
                if (!Application.isFocused && !FreePointer) gripReady = false;
                else if (!mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame) gripReady = true;
                want.Push = gripReady && mouse.leftButton.isPressed;
            }
            if (keys == null) return want;
            Vector2 direction = Vector2.zero;
            if (keys.wKey.isPressed || keys.upArrowKey.isPressed) direction.y += 1;
            if (keys.sKey.isPressed || keys.downArrowKey.isPressed) direction.y -= 1;
            if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) direction.x -= 1;
            if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) direction.x += 1;
            want.Move = direction;
            want.Fast = keys.leftShiftKey.isPressed;
            if (Game.S.HasBall && keys.rKey.wasPressedThisFrame) { Game.Shuttle(); World.Ball.Snap(Game.S); Settle(); Player.Face(0, Player.Pitch); }
            return want;
        }

        /// <summary>First-run hints and the occasional company bulletin.</summary>
        void Chatter()
        {
            GameState s = Game.S;
            string hint = "";
            if (s.HintsSeen == 0 && s.HasBall) s.HintsSeen = 1;
            if (s.HintsSeen == 1 && s.BallDiameter > 0.75f) s.HintsSeen = 2;
            if (s.HintsSeen <= 2 && s.TotalCheer > 0) s.HintsSeen = 3;
            if (s.HintsSeen == 6 && s.Replants > 0) s.HintsSeen = 7;
            if (s.HintsSeen <= 2) hint = Words.Hints[s.HintsSeen];
            else if (s.HintsSeen == 3 && s.Cheer >= Game.Cost(Upgrade.Speed)) hint = Words.Hints[3];
            else if (s.HintsSeen == 4) { hint = Words.Hints[4]; if (s.HasBall && s.BallDiameter > Game.StartDiameter * 1.15f) s.HintsSeen = 5; }
            else if (s.HintsSeen == 5 && blockedCount > 0) { hint = Words.Hints[5]; if (blockedCount > 3 || s.PropsAbsorbed > 150) s.HintsSeen = 6; }
            if (s.HintsSeen >= 5 && s.HintsSeen < 7 && Game.CanReplant) { s.HintsSeen = 6; hint = Words.Hints[6]; }
            if (Game.InHeat && s.PropsAbsorbed < 200) hint = Words.HeatHint;
            Hud.Hint(hint);

            bulletinIn -= Time.deltaTime;
            if (bulletinIn > 0 || !Hud.MemoIdle || !Settings.On("bulletins")) return;
            bulletinIn = UnityEngine.Random.Range(80f, 140f);
            Hud.Memo("Company bulletin", Words.Bulletins[UnityEngine.Random.Range(0, Words.Bulletins.Length)]);
        }
    }
}
