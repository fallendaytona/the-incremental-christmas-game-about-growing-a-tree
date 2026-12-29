#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>Development builds only: F1 opens a panel of cheats. Using one switches saving off until the title screen, so real saves stay clean.</summary>
    public class DebugMenu : MonoBehaviour
    {
        App app;
        VisualElement panel;
        Label status;
        Vector3 fly;
        float frames, since;
        bool open;

        public static void Attach(App app) { app.gameObject.AddComponent<DebugMenu>().app = app; }

        void Start()
        {
            VisualElement root = app.Hud.Get<VisualElement>("hud").parent;
            panel = new VisualElement();
            panel.style.position = Position.Absolute;
            panel.style.right = 36;
            panel.style.top = 210;
            panel.style.width = 620;
            panel.style.paddingLeft = panel.style.paddingRight = panel.style.paddingTop = panel.style.paddingBottom = 16;
            panel.style.backgroundColor = new Color(0.04f, 0.05f, 0.1f, 0.94f);
            panel.style.flexDirection = FlexDirection.Row;
            panel.style.flexWrap = Wrap.Wrap;
            panel.style.display = DisplayStyle.None;
            root.Add(panel);
            status = new Label();
            status.style.width = Length.Percent(100);
            status.style.fontSize = 20;
            panel.Add(status);

            Cheat("Noclip (F2)", ToggleFly);
            Cheat("No melting", () => app.Game.NoMelt = !app.Game.NoMelt);
            Cheat("Speed x1 / x4 / x12", () => Time.timeScale = Time.timeScale < 2 ? 4 : Time.timeScale < 5 ? 12 : 1);
            Cheat("Jollars x100", () => app.Game.S.Cheer = Math.Max(1000, app.Game.S.Cheer * 100));
            Cheat("Ball x1.5", () => Ball(app.Game.S.BallDiameter * 1.5f));
            Cheat("New ball here", () => Ball(app.Game.StartDiameter));
            Cheat("Next milestone", () => { GameState s = app.Game.S; if (s.Milestones < Tuning.MilestoneHeights.Length) s.Water = Tuning.WaterFor(Tuning.MilestoneHeights[s.Milestones] * 1.0001); });
            Cheat("All upgrades", () => { app.Game.S.BestHeight = 1000; for (int i = 0; i < GameState.UpgradeCount; i++) app.Game.S.Upgrades[i] = Math.Max(app.Game.S.Upgrades[i], Tuning.UpgradeMax[i] / 2); });
            Cheat("Scenes again", () => { app.Game.S.GnomesMet = false; Array.Clear(app.Game.S.TierSeen, 0, GameState.UpgradeCount); });
            Cheat("+5 levels each", () => { app.Game.S.BestHeight = 1000; app.Game.S.Cheer = 1e30; for (int i = 0; i < GameState.UpgradeCount; i++) app.Game.S.Upgrades[i] = Math.Min(Tuning.UpgradeMax[i], (app.Game.S.Upgrades[i] / 5 + 1) * 5 - 1); app.OpenSheet(); });
            for (int n = 0; n <= Gnomes.Finale; n++) { int number = n; Cheat(n == Gnomes.Finale ? "Finale" : "Gnome scene " + n, () => app.PlayScene(number)); }
            Cheat("Put out fires", () => { for (int i = 0; i < app.Game.Braziers.Length; i++) app.Game.Braziers[i].Out = 60; });
            Cheat("Light the fires", () => { for (int i = 0; i < app.Game.Braziers.Length; i++) app.Game.Braziers[i].Out = 0; });
            Cheat("Things come back", () => { for (int i = 0; i < app.Game.Props.Length; i++) if (!app.Game.Props[i].Present) app.Game.Props[i].Respawn = 0.01f; });
            Cheat("Bulletin", () => app.Hud.Memo("Company bulletin", Words.Bulletins[UnityEngine.Random.Range(0, Words.Bulletins.Length)]));
            Cheat("Almost at the star", () => { app.Game.S.Milestones = Tuning.MilestoneHeights.Length; app.Game.S.Water = Tuning.WaterFor(999.9); });
            for (int i = 0; i < 5; i++) { int ring = i; Cheat("Area " + (ring + 1), () => { app.Begin(DebugTools.RingState(ring)); app.Rig.Cut(); }); }
            // Last, so the numbers of the buttons above stay as they are.
            Cheat("Credits", app.PlayCredits);
        }

        void Cheat(string label, Action action)
        {
            var b = new Button(() => { if (app.Hud.IsOpen("title")) return; app.SaveOff = true; action(); }) { text = label, focusable = false, name = "cheat-" + (panel.childCount - 1) };
            b.style.fontSize = 20;
            b.style.marginRight = 8;
            panel.Add(b);
        }

        void Ball(float diameter)
        {
            GameState s = app.Game.S;
            if (!s.HasBall)
            {
                float yaw = app.Player.Yaw * Mathf.Deg2Rad;
                s.BallX = s.PlayerX + Mathf.Sin(yaw) * (diameter * 0.5f + 1);
                s.BallZ = s.PlayerZ + Mathf.Cos(yaw) * (diameter * 0.5f + 1);
            }
            s.HasBall = true;
            s.BallDiameter = Mathf.Min(diameter, 60);
            app.World.Ball.Snap(s);
        }

        /// <summary>The camera leaves the body. Landing puts the player where the camera is.</summary>
        void ToggleFly()
        {
            app.SaveOff = true;
            if (app.Rig.Free == null)
            {
                fly = app.Rig.transform.position;
                app.Rig.Free = fly;
                app.Autopilot = () => new App.Intent();
                return;
            }
            app.Rig.Free = null;
            app.Autopilot = null;
            app.Game.S.PlayerX = fly.x;
            app.Game.S.PlayerZ = fly.z;
        }

        void Update()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (k.f1Key.wasPressedThisFrame) { open = !open; panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None; }
            if (k.f2Key.wasPressedThisFrame && app.Hud.IsOpen("hud")) ToggleFly();
            app.ReleasePointer = open;
            frames++;
            since += Time.unscaledDeltaTime;
            if (since > 0.5f)
            {
                GameState s = app.Game.S;
                status.text = "F1 closes. " + (frames / since).ToString("0") + " fps, x" + Time.timeScale + ", at " + s.PlayerX.ToString("0") + " / " + s.PlayerZ.ToString("0") + (app.Game.NoMelt ? ", no melting" : "")
                    + (app.Rig.Free != null ? "\nNoclip: WASD, E up, Q down, Shift faster" : "") + (app.SaveOff ? "\nSaving is off until you go to the title." : "");
                frames = since = 0;
            }
            if (app.Rig.Free == null) return;
            if (Mouse.current != null && UnityEngine.Cursor.lockState == CursorLockMode.Locked) app.Player.Look(Mouse.current.delta.ReadValue());
            Vector3 way = Vector3.zero;
            if (k.wKey.isPressed) way.z++;
            if (k.sKey.isPressed) way.z--;
            if (k.dKey.isPressed) way.x++;
            if (k.aKey.isPressed) way.x--;
            way = Quaternion.Euler(app.Player.Pitch, app.Player.Yaw, 0) * way;
            if (k.eKey.isPressed) way.y++;
            if (k.qKey.isPressed) way.y--;
            fly += way * Time.unscaledDeltaTime * (k.leftShiftKey.isPressed ? 60 : 14);
            app.Rig.Free = fly;
        }
    }
}
#endif
