using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>
    /// Puts the screens in the player's language. Every text of the layout is remembered as it was written, so that
    /// switching again translates from English, not from the last language. Russian also needs its own font: the
    /// Cyrillic style sheet is added on top of Hud.uss, and the signs in the yard use the same family.
    /// </summary>
    public static class Language
    {
        const string Pref = "language";
        const string Button = "language";

        static readonly Dictionary<TextElement, string> texts = new Dictionary<TextElement, string>();
        static readonly Dictionary<VisualElement, string> labels = new Dictionary<VisualElement, string>();
        /// <summary>Raised after a language is in use, so that the screens that made their own labels can read them again.</summary>
        public static event System.Action Changed;

        static VisualElement root;
        static StyleSheet cyrillic;
        static Font english;

        /// <summary>The language the player chose, else the system language when the game has it, else English.</summary>
        public static string Preferred()
        {
            string saved = PlayerPrefs.GetString(Pref, "");
            if (System.Array.IndexOf(Lang.Codes, saved) >= 0) return saved;
            return Lang.ForSystem(Application.systemLanguage.ToString());
        }

        /// <summary>Remembers the text of every element of the layout, before any language is set. Call once, after the Hud exists.</summary>
        public static void Attach(VisualElement document, Font englishLetters)
        {
            root = document;
            english = englishLetters;
            cyrillic = Resources.Load<StyleSheet>("UI/Hud.ru");
            Remember(document);
        }

        static void Remember(VisualElement e)
        {
            if (e is TextElement text && text.name != Button) texts[text] = text.text;
            if (e is Toggle toggle) labels[toggle] = toggle.label;
            if (e is Slider slider) labels[slider] = slider.label;
            foreach (VisualElement child in e.Children()) Remember(child);
        }

        /// <summary>Switches to a language and keeps the choice for the next start.</summary>
        public static void Choose(string code)
        {
            PlayerPrefs.SetString(Pref, code);
            PlayerPrefs.Save();
            Use(code);
        }

        /// <summary>The next language in the settings button's order.</summary>
        public static void Next()
        {
            int i = System.Array.IndexOf(Lang.Codes, Lang.Code);
            Choose(Lang.Codes[(i + 1) % Lang.Codes.Length]);
        }

        /// <summary>Loads the table of a language, retranslates the layout and picks its font.</summary>
        public static void Use(string code)
        {
            var asset = code == "en" ? null : Resources.Load<TextAsset>("Lang/" + code);
            Lang.Load(code, asset == null ? "" : asset.text);
            foreach (KeyValuePair<TextElement, string> pair in texts) pair.Key.text = Lang.T(pair.Value);
            foreach (KeyValuePair<VisualElement, string> pair in labels)
            {
                if (pair.Key is Toggle toggle) toggle.label = Lang.T(pair.Value);
                else ((Slider)pair.Key).label = Lang.T(pair.Value);
            }

            bool cyrillicFont = code == "ru";
            if (cyrillic != null) root.styleSheets.Remove(cyrillic);
            if (cyrillicFont && cyrillic != null) root.styleSheets.Add(cyrillic);
            Kit.Letters = cyrillicFont ? Resources.Load<Font>("Fonts/FiraSansCondensed-SemiBold") : english;

            int i = System.Array.IndexOf(Lang.Codes, code);
            root.Q<Button>(Button).text = Lang.Names[i < 0 ? 0 : i];
            if (Changed != null) Changed();
        }
    }
}
