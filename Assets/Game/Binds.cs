using System;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>Everything the player can give another key.</summary>
    public enum Deed { Forward, Back, Left, Right, Run, Jump, Crouch, Grip, Kick, Order, Shuttle }

    /// <summary>
    /// Which key or mouse button does what. Escape always pauses. A code is a Key, which stands for a place on the keyboard
    /// whatever the layout, or a mouse button when below zero.
    /// </summary>
    public static class Binds
    {
        public const int LeftMouse = -1, RightMouse = -2, MiddleMouse = -3, BackMouse = -4, ForwardMouse = -5;

        static readonly int[] Defaults = { (int)Key.W, (int)Key.S, (int)Key.A, (int)Key.D, (int)Key.LeftShift, (int)Key.Space, (int)Key.LeftCtrl, RightMouse, LeftMouse, (int)Key.Tab, (int)Key.R };
        /// <summary>Second keys that work as long as nothing else was given them.</summary>
        static readonly (Deed Deed, Key Key)[] Spares = { (Deed.Forward, Key.UpArrow), (Deed.Back, Key.DownArrow), (Deed.Left, Key.LeftArrow), (Deed.Right, Key.RightArrow), (Deed.Crouch, Key.C) };
        static readonly int[] codes = (int[])Defaults.Clone();

        public static event Action Changed;

        public static int Code(Deed a) { return codes[(int)a]; }

        static ButtonControl Control(int code)
        {
            if (code >= 0) return Keyboard.current == null ? null : Keyboard.current[(Key)code];
            Mouse m = Mouse.current;
            if (m == null) return null;
            return code == LeftMouse ? m.leftButton : code == RightMouse ? m.rightButton : code == MiddleMouse ? m.middleButton : code == BackMouse ? m.backButton : m.forwardButton;
        }

        public static bool Held(Deed a) { return Any(a, c => c.isPressed); }
        public static bool Down(Deed a) { return Any(a, c => c.wasPressedThisFrame); }

        static bool Any(Deed a, Func<ButtonControl, bool> test)
        {
            ButtonControl own = Control(codes[(int)a]);
            if (own != null && test(own)) return true;
            foreach (var spare in Spares)
                if (spare.Deed == a && Array.IndexOf(codes, (int)spare.Key) < 0 && Keyboard.current != null && test(Keyboard.current[spare.Key])) return true;
            return false;
        }

        public static bool Pressing(int code) { ButtonControl c = Control(code); return c != null && c.isPressed; }

        /// <summary>The key or button that went down this frame, or null. Escape is never one of them.</summary>
        public static int? Pressed()
        {
            if (Keyboard.current != null)
                foreach (KeyControl k in Keyboard.current.allKeys)
                    if (k != null && k.keyCode != Key.Escape && !k.synthetic && k.name != "IMESelected" && k.wasPressedThisFrame) return (int)k.keyCode;
            for (int code = LeftMouse; code >= ForwardMouse; code--)
            {
                ButtonControl c = Control(code);
                if (c != null && c.wasPressedThisFrame) return code;
            }
            return null;
        }

        /// <summary>Gives an action a key. Whoever had it gets the old one in exchange, so that nothing is left without.</summary>
        public static void Set(Deed a, int code)
        {
            int other = Array.IndexOf(codes, code);
            if (other >= 0) codes[other] = codes[(int)a];
            codes[(int)a] = code;
            Save();
        }

        public static void Reset()
        {
            Defaults.CopyTo(codes, 0);
            Save();
        }

        public static void Load()
        {
            Defaults.CopyTo(codes, 0);
            for (int i = 0; Settings.Keep && i < codes.Length; i++)
            {
                int code = PlayerPrefs.GetInt("bind-" + (Deed)i, Defaults[i]);
                if (code >= ForwardMouse && (code < 0 || Enum.IsDefined(typeof(Key), code) && code != (int)Key.None)) codes[i] = code;
            }
            if (Changed != null) Changed();
        }

        static void Save()
        {
            for (int i = 0; Settings.Keep && i < codes.Length; i++) PlayerPrefs.SetInt("bind-" + (Deed)i, codes[i]);
            if (Changed != null) Changed();
        }

        /// <summary>As written on a key cap.</summary>
        public static string Name(Deed a) { return Name(codes[(int)a]); }

        public static string Name(int code)
        {
            switch (code)
            {
                case LeftMouse: return Lang.T("Left mouse");
                case RightMouse: return Lang.T("Right mouse");
                case MiddleMouse: return Lang.T("Middle mouse");
                case BackMouse: return Lang.T("Mouse 4");
                case ForwardMouse: return Lang.T("Mouse 5");
            }
            var key = (Key)code;
            if (key == Key.LeftShift) return Lang.T("Shift");
            if (key == Key.LeftCtrl) return Lang.T("Ctrl");
            if (key == Key.LeftAlt) return Lang.T("Alt");
            if (key >= Key.Digit1 && key <= Key.Digit0) return key.ToString().Substring(5);
            return Regex.Replace(key.ToString(), "(?<=[a-z])(?=[A-Z0-9])", " ");
        }

        /// <summary>Puts the names of the keys into a sentence: {grip}, {run} and so on. A capital starts it with one.</summary>
        public static string Fill(string sentence)
        {
            return Regex.Replace(sentence, @"\{(\w+)\}", m =>
            {
                string word = m.Groups[1].Value, lower = word.ToLowerInvariant(), said;
                if (lower == "move")
                {
                    said = Name(Deed.Forward) + Name(Deed.Left) + Name(Deed.Back) + Name(Deed.Right);
                    if (said.Length > 4) said = Name(Deed.Forward) + ", " + Name(Deed.Left) + ", " + Name(Deed.Back) + ", " + Name(Deed.Right);
                }
                else
                {
                    Deed a;
                    if (!Enum.TryParse(lower, true, out a)) return m.Value;
                    int code = codes[(int)a];
                    said = code == LeftMouse ? Lang.T("the left mouse button") : code == RightMouse ? Lang.T("the right mouse button") : Name(code);
                }
                return char.IsUpper(word[0]) ? char.ToUpperInvariant(said[0]) + said.Substring(1) : said;
            });
        }
    }
}
