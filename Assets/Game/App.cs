using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using ChristmasTree.Core;

namespace ChristmasTree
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

        enum Screen_ { Title, Playing, Sheet, Pause, Ornament, Dialog, Ending, Scene, Showcase, Wardrobe, Credits, Achievements }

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
        float previousLift, previousHeading, shownHeading;
        /// <summary>Scenes that wait until the order sheet is closed: the upgrade and its new tier.</summary>
        readonly Queue<(Upgrade Gear, int Tier)> scenes = new Queue<(Upgrade, int)>();
        /// <summary>What happens after the scene that is running.</summary>
        Action sceneDone;
        int blockedCount;
        // A button or key that closed a menu must not do anything in the game.
        bool gripReady, jumpReady;

        /// <summary>What the player wants: x to the side and y ahead as the player sees it, holding on, and hurrying.</summary>
        public struct Intent { public Vector2 Move; public bool Push, Fast, Kick, Jump, Crouch; }

        /// <summary>Set by the development tools to replace the player's input.</summary>
        public Func<Intent> Autopilot;
        /// <summary>Set by the development tools: the view turns along with the ball although nobody is at the mouse.</summary>
        public bool Follow;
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
            var trinkets = new Mesh[GameState.OrnamentCount];
            for (int i = 0; i < trinkets.Length; i++) trinkets[i] = Icons.Trinket((Ornament)i);
            Hud = new Hud(document.rootVisualElement, Icons.Gear(), Icons.Render(trinkets));
            Language.Attach(document.rootVisualElement, Letters);
            Language.Use(Language.Preferred());
            WireUi();

            string folder = Application.persistentDataPath;
#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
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
                Hud.Dialog("A save is in use", Lang.T("Another program is holding one of your saves, perhaps a backup or a virus scan. Nothing was changed. Please try again in a moment.\n\n") + locked, ("Quit", "", Application.Quit));
                return;
            }
            if (damaged == LoadResult.FromBackup)
                Notice("We found your backup", Lang.T("One of your saves could not be read, so its backup was loaded. You may have lost a few seconds of play. The damaged file was kept in:\n") + folder);
            if (damaged == LoadResult.Damaged)
                Notice("A save could not be read", Lang.T("Neither the save nor its backup could be read. Nothing was deleted: the files were renamed and kept in:\n") + folder);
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
            Click("pause-wardrobe", () => OpenWardrobe(Screen_.Pause));
            Click("sheet-wardrobe", () => OpenWardrobe(Screen_.Sheet));
            Click("wardrobe-close", CloseWardrobe);
            Hud.Worn += Wear;
            Click("pause-achievements", OpenAchievements);
            Click("achievements-close", CloseAchievements);
            Click("settings-close", () => ShowSettings(false));
            Click("language", Language.Next);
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
            Hud.Dark = s.On("dark");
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
            pipeline.mainLightShadowmapResolution = 1024 << Mathf.Min(quality, 2);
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
            shownHeading = Heading;
            accumulator = 0;
            blockedCount = 0;
            scenes.Clear();
            Game.Blocked += _ => blockedCount++;
            Game.Made += Settle;
            // Another ball is in play all at once: nothing to interpolate from.
            Game.Taken += _ => Settle();
            Game.Deposited += _ => { Settle(); Save(); };
            Game.MilestoneReached += m => Hud.Memo(Lang.F("Memo: {0} reached", Words.Metres(Tuning.MilestoneHeights[m])), Words.Memo(m));
            Game.Achieved += a => Hud.Memo(Lang.F("Achievement: {0}", Lang.T(Words.Achievements[(int)a, 0])), Words.Achievements[(int)a, 1]);
            Game.Won += () => Sound.Play("Fanfare", 0.9f);
        }

        /// <summary>The ball or the player has jumped, so there is nothing to interpolate from.</summary>
        void Settle() { previousBall = BallAt; previousPlayer = PlayerAt; previousLift = Game.Lift; previousHeading = Heading; }

        void Continue()
        {
            double away = SaveFile.SecondsAway(Game.S, DateTime.UtcNow);
            StartPlaying();
            double gain = Game.ApplyOffline(away);
            // Saved at once, so the same absence is never paid twice.
            Save();
            // The game was closed while the tree touched the star: the party is still to come.
            if (Game.S.Won && !Game.S.EndingSeen) StartFinale();
            else if (gain > 0 && away > 60) Notice("While you were out", Words.Offline(away, gain));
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
            Hud.Dialog(Lang.F("Delete drawer {0}?", i + 1), Words.Slot(saves[i]) + Lang.T("\n\nThis save and its backup will be deleted. This cannot be undone."),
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
            scenes.Clear();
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
                if (!saveFailed) Hud.Memo("Your game could not be saved", e.Message + Lang.T("\nThe game keeps trying."));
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
            Hud.Get<Label>("stats").text = Words.Stats(Game.S) + (saveFailed ? Lang.T("\n\nYour game could not be saved. If you quit now, you lose what came after the last save.") : "");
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
            NextScene();
        }

        void OpenAchievements()
        {
            if (screen != Screen_.Pause) return;
            Hud.Show("pause", false);
            Hud.ShowAchievements(Game);
            screen = Screen_.Achievements;
        }

        void CloseAchievements()
        {
            Hud.Show("achievements", false);
            Hud.Show("pause", true);
            Hud.Focus("pause-achievements");
            screen = Screen_.Pause;
        }

        // ---- Wardrobe ----

        Screen_ wardrobeBack;

        void OpenWardrobe(Screen_ from)
        {
            if (screen != from) return;
            wardrobeBack = from;
            Hud.Show(from == Screen_.Pause ? "pause" : "sheet", false);
            Hud.Show("wardrobe", true);
            Hud.ShowWardrobe(Game);
            Hud.Focus("wardrobe-close");
            screen = Screen_.Wardrobe;
        }

        void CloseWardrobe()
        {
            Hud.Show("wardrobe", false);
            Player.Model(false);
            Gnomes.Model(false);
            Save();
            screen = wardrobeBack;
            Hud.Show(wardrobeBack == Screen_.Pause ? "pause" : "sheet", true);
            Hud.Focus(wardrobeBack == Screen_.Pause ? "pause-wardrobe" : "sheet-wardrobe");
        }

        void Wear(ChristmasTree.Core.Look look, int choice)
        {
            if (screen != Screen_.Wardrobe || !Game.Wear(look, choice)) return;
            if (look <= ChristmasTree.Core.Look.Sleeves) Player.Dress();
            else Gnomes.Dress();
            Hud.ShowWardrobe(Game);
        }

        void Resume()
        {
            Hud.Show("pause", false);
            screen = Screen_.Playing;
        }

        public void ShowSettings(bool open)
        {
            settingsOpen = open;
            if (!open) Settings.StopCapture();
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
                ("Keep growing", "plain", () => { CloseDialog(); NextScene(); }),
                ("Replant", "danger", () =>
                {
                    CloseDialog();
                    // What was ordered last is gone with the tree. Its showing waits for the next time.
                    scenes.Clear();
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
            if (screen != Screen_.Sheet) return;
            // Only the first purchase of each upgrade gets a small moment. Replanting clears the levels but not what has been shown.
            bool first = Game.Level(u) == 0 && Game.S.TierSeen[(int)u] == 0 && !(u == Upgrade.Gnomes && Game.S.GnomesMet);
            if (!Game.Buy(u)) return;
            if (first) Hud.Bought(u);
            int tier = Game.Tier(u);
            if (u == Upgrade.Gnomes && !Game.S.GnomesMet) Queue(u, 0);
            // Each new look has its moment once in a career; the first purchase of the rest is a gesture.
            if (tier > Game.S.TierSeen[(int)u]) Queue(u, tier);
            else if (first) Player.Bought(u);
            Sound.Play("Bell", 0.35f, 1.3f);
            if (Game.S.HintsSeen == 3) Game.S.HintsSeen = 4;
            Save();
        }

        void Queue(Upgrade u, int tier) { if (!scenes.Contains((u, tier))) scenes.Enqueue((u, tier)); }

        void ChooseOrnament(int slot)
        {
            if (screen != Screen_.Ornament || !Game.ChooseOrnament(slot)) return;
            Tree.RefreshBaubles();
            Sound.Play("Bell", 0.6f);
            Save();
            Hud.Show("ornaments", false);
            screen = Screen_.Playing;
        }

        /// <summary>Plays what the last orders have brought, one after the other.</summary>
        void NextScene()
        {
            if (scenes.Count == 0) { screen = Screen_.Playing; return; }
            (Upgrade gear, int tier) = scenes.Dequeue();
            // It counts as seen from here on, not when it was ordered: the game may be closed in between.
            if (gear == Upgrade.Gnomes) Game.S.GnomesMet = true;
            Game.S.TierSeen[(int)gear] = Math.Max(Game.S.TierSeen[(int)gear], tier);
            Save();
            if (gear == Upgrade.Gnomes) StartScene(tier, NextScene);
            else StartShowcase(gear, tier);
        }

        void StartShowcase(Upgrade gear, int tier)
        {
            Player.StartShowcase(gear, tier);
            Hud.Show("hud", false);
            Hud.Show("scene", true);
            HideTags();
            screen = Screen_.Showcase;
        }

        void FinishShowcase()
        {
            Player.EndShowcase();
            Hud.Caption("", "");
            Hud.Show("scene", false);
            Hud.Show("hud", true);
            NextScene();
        }

        /// <summary>A scene with the gnomes: 0 is their arrival, then one for each new tier of their contract, and Gnomes.Finale the party at the end.</summary>
        void StartScene(int number, Action then)
        {
            sceneDone = then;
            Hud.Show("hud", false);
            Hud.Show("scene", true);
            HideTags();
            Hud.ClearBubbles();
            Gnomes.StartScene(number);
            Rig.Scene = Gnomes.View;
            Rig.Mode = CameraRig.Shot.Scene;
            Rig.Cut();
            screen = Screen_.Scene;
        }

        /// <summary>For the development tools.</summary>
        public void PlayScene(int number) { if (screen == Screen_.Playing) StartScene(number, NextScene); }
        public void PlayShowcase(Upgrade gear, int tier) { if (screen == Screen_.Playing) StartShowcase(gear, tier); }
        public bool InScene { get { return screen == Screen_.Scene || screen == Screen_.Showcase; } }
        public void SkipScene() { if (screen == Screen_.Scene) FinishScene(); else if (screen == Screen_.Showcase) FinishShowcase(); else if (screen == Screen_.Credits) FinishCredits(); }

        void FinishScene()
        {
            Gnomes.EndScene();
            Hud.ClearBubbles();
            Hud.Show("scene", false);
            Hud.Show("hud", true);
            Rig.Mode = CameraRig.Shot.Play;
            Rig.Cut();
            sceneDone();
        }

        void HideTags()
        {
            Hud.Tag(Game, Rig.Camera, false);
            Hud.TagWall(Game, Rig.Camera, false);
        }

        void StartEnding()
        {
            screen = Screen_.Ending;
            endingFor = 0;
            Hud.Show("hud", false);
            HideTags();
            Rig.Mode = CameraRig.Shot.Ending;
            Save();
        }

        Action creditsDone;

        void StartFinale() { StartScene(Gnomes.Finale, () => StartCredits(FinishEnding)); }

        /// <summary>The names roll over a slow flight around the tree.</summary>
        void StartCredits(Action then)
        {
            creditsDone = then;
            Hud.Show("hud", false);
            HideTags();
            Hud.ClearBubbles();
            Rig.Mode = CameraRig.Shot.Ending;
            Rig.Cut();
            Hud.ShowCredits();
            screen = Screen_.Credits;
        }

        void FinishCredits()
        {
            Hud.Show("credits", false);
            Hud.Show("hud", true);
            Rig.Mode = CameraRig.Shot.Play;
            Rig.Cut();
            creditsDone();
        }

        /// <summary>For the development tools.</summary>
        public void PlayCredits() { if (screen == Screen_.Playing) StartCredits(() => screen = Screen_.Playing); }

        void FinishEnding()
        {
            Game.S.EndingSeen = true;
            Save();
            Hud.Show("hud", false);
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
            // The key that closes the order sheet must not skip the scene that starts with it.
            bool running = InScene, rolling = screen == Screen_.Credits;
            // While a key is being chosen, whatever is pressed is the choice and nothing else.
            if (Settings.Capture()) { keys = null; escape = false; }
            if (keys != null)
            {
                bool tab = Binds.Down(Deed.Order);
                if (escape && settingsOpen) ShowSettings(false);
                else if (escape && slotsOpen && screen == Screen_.Title) CloseSlots();
                else if (screen == Screen_.Sheet && (escape || tab)) CloseSheet();
                else if (screen == Screen_.Wardrobe && escape) CloseWardrobe();
                else if (screen == Screen_.Achievements && escape) CloseAchievements();
                else if (screen == Screen_.Pause && escape) Resume();
                else if (screen == Screen_.Playing && escape) Pause();
                else if (screen == Screen_.Playing && tab) OpenSheet();
            }

            // The key that skips a scene must not make the player jump as well.
            bool space = keys != null && keys.spaceKey.wasPressedThisFrame;
            jumpReady = screen == Screen_.Playing;
            if (screen == Screen_.Scene && (!Gnomes.Acting || running && (escape || space))) FinishScene();
            else if (screen == Screen_.Showcase && (!Player.Showing || running && (escape || space))) FinishShowcase();
            // Space only hurries the roll; the names get their time unless Escape takes it from them.
            else if (screen == Screen_.Credits && (Hud.RollCredits(Time.deltaTime * (keys != null && keys.spaceKey.isPressed ? 5 : 1)) || rolling && escape)) FinishCredits();
            Icons.Show(Game);
            if (screen == Screen_.Showcase || screen == Screen_.Scene) Hud.Caption(Player.ShowTitle, Player.ShowLine);
            if (screen == Screen_.Wardrobe)
            {
                bool own = Hud.Fitting <= ChristmasTree.Core.Look.Sleeves;
                Player.Model(own);
                Gnomes.Model(!own);
            }

            if (screen == Screen_.Sheet && keys != null)
                for (int i = 0; i < 9; i++)
                    if (keys[Key.Digit1 + i].wasPressedThisFrame) Buy((Upgrade)i);

            // The interface would grow under the hand that drags the slider, so its size waits for the button to be let go.
            var size = new Vector2Int(Mathf.RoundToInt(1920 / Settings["size"]), Mathf.RoundToInt(1080 / Settings["size"]));
            if (Panel.referenceResolution != size && (Mouse.current == null || !Mouse.current.leftButton.isPressed)) Panel.referenceResolution = size;
            AudioListener.pause = !Application.isFocused && !Settings.On("background");

            bool playing = screen == Screen_.Playing;
            bool holdPointer = (playing || screen == Screen_.Showcase || screen == Screen_.Scene || screen == Screen_.Credits) && Application.isFocused && !FreePointer && !ReleasePointer;
            UnityEngine.Cursor.lockState = holdPointer ? CursorLockMode.Locked : CursorLockMode.None;
            UnityEngine.Cursor.visible = !holdPointer;
            if (playing)
            {
                Intent want = Autopilot != null ? Autopilot() : ReadInput();
                float yaw = Player.Yaw * Mathf.Deg2Rad;
                bool wonBefore = Game.S.Won;
                if (want.Jump) Game.Jump();
                if (want.Kick) Game.Kick(Mathf.Sin(yaw), Mathf.Cos(yaw));
                Game.Crouching = want.Crouch;
                accumulator = Mathf.Min(accumulator + Time.deltaTime, 0.25f);
                while (accumulator >= StepSeconds)
                {
                    accumulator -= StepSeconds;
                    Settle();
                    bool held = Game.Pushing;
                    Game.Drive(StepSeconds, want.Move.y, want.Move.x, Mathf.Sin(yaw), Mathf.Cos(yaw), want.Push, want.Fast);
                    // Taking hold is a jump of the heading, not a turn.
                    if (!held && Game.Pushing) previousHeading = shownHeading = Heading;
                }
                // Steering turns the player around the ball, so the view turns along, evenly between two steps of the rules.
                float turned = Mathf.LerpAngle(previousHeading, Heading, accumulator / StepSeconds);
                // The rules turn at full speed at once; the eye gets a soft start and stop.
                float eased = Mathf.LerpAngle(shownHeading, turned, Kit.Damp(15, Time.deltaTime));
                if (Game.Pushing && (Autopilot == null || Follow)) Player.Face(Player.Yaw + Mathf.DeltaAngle(shownHeading, eased), Player.Pitch);
                shownHeading = eased;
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
                    if (endingFor > 13) StartFinale();
                }
            }
            float speed = !Game.S.HasBall ? 0 : new Vector2(Game.VelocityX, Game.VelocityZ).magnitude / Game.Speed;
            sound.Tick(playing ? speed : 0, Game.S.BallDiameter, Rig.transform.position.y, screen == Screen_.Title, screen == Screen_.Wardrobe);
        }

        void LateUpdate()
        {
            float share = accumulator / StepSeconds, facing = Player.Yaw * Mathf.Deg2Rad, newX, newZ;
            Game.NewBallSpot(Mathf.Sin(facing), Mathf.Cos(facing), out newX, out newZ);
            var f = new Frame
            {
                Dt = screen == Screen_.Playing || screen == Screen_.Ending || screen == Screen_.Title || screen == Screen_.Scene || screen == Screen_.Showcase || screen == Screen_.Wardrobe || screen == Screen_.Credits ? Time.deltaTime : 0,
                Ball = Vector2.Lerp(previousBall, BallAt, share),
                Player = Vector2.Lerp(previousPlayer, PlayerAt, share),
                Diameter = Game.S.BallDiameter,
                Yaw = Player.Yaw,
                Heading = shownHeading,
                Lift = Mathf.Lerp(previousLift, Game.Lift, share),
                Crouching = Game.Crouching && Game.Lift <= 0 && !Game.Pushing && screen != Screen_.Showcase,
                Sliding = Game.Sliding && screen != Screen_.Showcase,
                HasBall = Game.S.HasBall,
                Making = Game.Making,
                MakingAt = new Vector2(newX, newZ),
                Eye = Rig.transform.position,
                Playing = Rig.Mode == CameraRig.Shot.Play
            };
            if (screen == Screen_.Scene) { Rig.Scene = Gnomes.View; Rig.SceneFov = Gnomes.ViewFov; }
            // Filled anew by the views.
            Game.Bumpers.Clear();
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
            Gnomes.Hold = screen == Screen_.Sheet || screen == Screen_.Showcase;
            Gnomes.Tick(f);
            Hud.TickBubbles(Rig.Camera, f.Dt, screen != Screen_.Showcase && screen != Screen_.Credits);
            if (screen == Screen_.Title || screen == Screen_.Ending || screen == Screen_.Scene || screen == Screen_.Showcase || screen == Screen_.Credits) return;
            Hud.Refresh(Game, screen == Screen_.Playing);
            float yaw = Player.Yaw * Mathf.Deg2Rad;
            Hud.Prompt(screen == Screen_.Playing, Game.Pushing, Game.CanPush(Mathf.Sin(yaw), Mathf.Cos(yaw)), Game.S.HasBall, Game.CanMake(Mathf.Sin(yaw), Mathf.Cos(yaw)), Game.Making);
            Hud.Tag(Game, Rig.Camera, screen == Screen_.Playing);
            Hud.TagWall(Game, Rig.Camera, screen == Screen_.Playing);
            Hud.Mark(Game, Rig.Camera, screen == Screen_.Playing);
        }

        Intent ReadInput()
        {
            var want = new Intent();
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (UnityEngine.Cursor.lockState == CursorLockMode.Locked || FreePointer) Player.Look(mouse.delta.ReadValue());
            }
            if (!Application.isFocused && !FreePointer) gripReady = false;
            else if (!Binds.Held(Deed.Grip) || Binds.Down(Deed.Grip)) gripReady = true;
            want.Push = gripReady && Binds.Held(Deed.Grip);
            want.Kick = Binds.Down(Deed.Kick) && (Application.isFocused || FreePointer);
            Vector2 direction = Vector2.zero;
            if (Binds.Held(Deed.Forward)) direction.y += 1;
            if (Binds.Held(Deed.Back)) direction.y -= 1;
            if (Binds.Held(Deed.Left)) direction.x -= 1;
            if (Binds.Held(Deed.Right)) direction.x += 1;
            want.Move = direction;
            want.Fast = Binds.Held(Deed.Run);
            want.Jump = jumpReady && Binds.Down(Deed.Jump);
            want.Crouch = Binds.Held(Deed.Crouch);
            if (Game.S.HasBall && Binds.Down(Deed.Shuttle)) { Game.Shuttle(); World.Ball.Snap(Game.S); Settle(); Player.Face(0, Player.Pitch); }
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
            Hud.Hint(Binds.Fill(Lang.T(hint)));

            bulletinIn -= Time.deltaTime;
            if (bulletinIn > 0 || !Hud.MemoIdle || !Settings.On("bulletins")) return;
            bulletinIn = UnityEngine.Random.Range(80f, 140f);
            Hud.Memo("Company bulletin", Words.Bulletins[UnityEngine.Random.Range(0, Words.Bulletins.Length)]);
        }
    }
}
