using System;
using UnityEngine;
using UnityEngine.UIElements;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>The settings form: four pages of sliders and toggles that remember their values. App applies them.</summary>
    public class Settings
    {
        public const int Pages = 4;
        /// <summary>Above the highest useful limit the slider means no limit.</summary>
        public const float NoLimit = 250;

        class Line { public int Page; public string Name; public float Default, Step; public Func<float, string> Show; public Label Value; }

        /// <summary>Off in test runs, so that they never change the player's settings.</summary>
        public static bool Keep = true;

        public event Action Changed;

        readonly Hud hud;
        readonly Line[] sliders =
        {
            new Line { Page = 0, Name = "master", Default = 1, Step = 0.05f, Show = Percent },
            new Line { Page = 0, Name = "music", Default = 0.6f, Step = 0.05f, Show = Percent },
            new Line { Page = 0, Name = "sound", Default = 0.8f, Step = 0.05f, Show = Percent },
            new Line { Page = 0, Name = "voices", Default = 1, Step = 0.05f, Show = Percent },
            new Line { Page = 1, Name = "quality", Default = 2, Step = 1, Show = v => v < 0.5f ? Lang.T("Low") : v < 1.5f ? Lang.T("Medium") : Lang.T("High") },
            new Line { Page = 1, Name = "brightness", Default = 1, Step = 0.05f, Show = Percent },
            new Line { Page = 1, Name = "bloom", Default = 1, Step = 0.05f, Show = Percent },
            new Line { Page = 1, Name = "limit", Default = NoLimit, Step = 10, Show = v => v >= NoLimit ? Lang.T("None") : Lang.F("{0} fps", v.ToString("0")) },
            new Line { Page = 2, Name = "sensitivity", Default = 1, Step = 0.05f, Show = Percent },
            new Line { Page = 3, Name = "fov", Default = 75, Step = 1, Show = v => v.ToString("0") + "°" },
            new Line { Page = 3, Name = "size", Default = 1, Step = 0.05f, Show = Percent },
        };
        readonly Line[] toggles =
        {
            new Line { Page = 0, Name = "background", Default = 1 },
            new Line { Page = 1, Name = "vsync", Default = 1 },
            new Line { Page = 1, Name = "blur", Default = 1 },
            new Line { Page = 2, Name = "invert", Default = 0 },
            new Line { Page = 3, Name = "motion", Default = 1 },
            new Line { Page = 3, Name = "bulletins", Default = 1 },
            new Line { Page = 3, Name = "dark", Default = 0 },
        };

        public int Page { get; private set; }

        /// <summary>The keys of the controls page, in the order of its two columns.</summary>
        static readonly string[] Chores = { "Walk forward; push", "Walk back", "Step left; steer", "Step right; steer", "Run; charge with the ball", "Jump", "Crouch; slide at a run", "Hold the ball, or roll one", "Kick", "Order equipment", "Company shuttle" };
        readonly Button[] caps = new Button[Chores.Length];
        readonly Label[] choreNames = new Label[Chores.Length];
        /// <summary>The action that waits for its new key, what was pressed for it, and when the waiting began.</summary>
        Deed? waiting;
        int? caught;
        int since;

        static string Percent(float v) { return Mathf.RoundToInt(v * 100) + "%"; }

        public Settings(Hud hud)
        {
            this.hud = hud;
            foreach (Line line in sliders)
            {
                Line l = line;
                var s = hud.Get<Slider>(l.Name);
                l.Value = new Label { pickingMode = PickingMode.Ignore };
                l.Value.AddToClassList("value");
                s.Add(l.Value);
                s.RegisterValueChangedCallback(e =>
                {
                    s.SetValueWithoutNotify(Mathf.Clamp(Mathf.Round(e.newValue / l.Step) * l.Step, s.lowValue, s.highValue));
                    l.Value.text = l.Show(s.value);
                    if (Keep) PlayerPrefs.SetFloat(l.Name, s.value);
                    if (Changed != null) Changed();
                });
                s.SetValueWithoutNotify(PlayerPrefs.GetFloat(l.Name, l.Default));
                l.Value.text = l.Show(s.value);
            }
            foreach (Line line in toggles)
            {
                Line l = line;
                var t = hud.Get<Toggle>(l.Name);
                // Blur used to be part of camera motion, so it starts out the way that was set.
                t.SetValueWithoutNotify(PlayerPrefs.GetInt(l.Name, l.Name == "blur" ? PlayerPrefs.GetInt("motion", 1) : (int)l.Default) == 1);
                t.RegisterValueChangedCallback(e =>
                {
                    if (Keep) PlayerPrefs.SetInt(l.Name, e.newValue ? 1 : 0);
                    if (Changed != null) Changed();
                });
            }
            for (int i = 0; i < Chores.Length; i++)
            {
                var act = (Deed)i;
                var row = new VisualElement();
                row.AddToClassList("row");
                row.AddToClassList("bind-line");
                choreNames[i] = new Label(Lang.T(Chores[i]));
                row.Add(choreNames[i]);
                var cap = caps[i] = new Button { name = "bind-" + i };
                cap.AddToClassList("plain");
                hud.OnClick(cap, () => { waiting = act; caught = null; since = Time.frameCount; ShowCaps(); });
                row.Add(cap);
                hud.Get<VisualElement>(i < 6 ? "binds-a" : "binds-b").Add(row);
            }
            Binds.Changed += ShowCaps;
            Language.Changed += Relabel;
            hud.Busy = () => waiting != null;
            Binds.Load();
            for (int i = 0; i < Pages; i++) { int page = i; hud.OnClick(hud.Get<Button>("tab-" + i), () => Open(page)); }
            hud.OnClick(hud.Get<Button>("settings-reset"), () => Reset(Page));
            Open(0);
        }

        public float this[string slider] { get { return hud.Get<Slider>(slider).value; } }
        public bool On(string toggle) { return hud.Get<Toggle>(toggle).value; }

        public void Open(int page)
        {
            Page = page;
            for (int i = 0; i < Pages; i++)
            {
                hud.Get<Button>("tab-" + i).EnableInClassList("chosen", i == page);
                hud.Get<VisualElement>("page-" + i).style.display = i == page ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        void ShowCaps()
        {
            for (int i = 0; i < caps.Length; i++) caps[i].text = waiting == (Deed)i && caught == null ? Lang.T("Press a key") : Binds.Name((Deed)i);
        }

        /// <summary>Puts the words of the page in the language in use: the labels, the values and the keys.</summary>
        void Relabel()
        {
            for (int i = 0; i < Chores.Length; i++) choreNames[i].text = Lang.T(Chores[i]);
            foreach (Line l in sliders) l.Value.text = l.Show(hud.Get<Slider>(l.Name).value);
            ShowCaps();
        }

        /// <summary>
        /// Called every frame. True while a key is being chosen: until it has been let go and a frame more, so that the same press
        /// does nothing else, such as clicking the button it lands on. Escape gives up.
        /// </summary>
        public bool Capture()
        {
            if (waiting == null) return false;
            // The press that opened the question is not the answer.
            if (Time.frameCount <= since + 1) return true;
            if (caught != null)
            {
                if (Binds.Pressing(caught.Value)) since = Time.frameCount;
                else waiting = null;
                return true;
            }
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys != null && keys.escapeKey.wasPressedThisFrame) { StopCapture(); return true; }
            caught = Binds.Pressed();
            if (caught == null) return true;
            since = Time.frameCount;
            Binds.Set(waiting.Value, caught.Value);
            return true;
        }

        public void StopCapture()
        {
            waiting = null;
            ShowCaps();
        }

        public void Reset(int page)
        {
            if (page == 2) Binds.Reset();
            foreach (Line l in sliders) if (l.Page == page) hud.Get<Slider>(l.Name).value = l.Default;
            foreach (Line l in toggles) if (l.Page == page) hud.Get<Toggle>(l.Name).value = l.Default == 1;
        }
    }
}
