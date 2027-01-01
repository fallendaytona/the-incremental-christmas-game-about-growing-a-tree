using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ChristmasTree.Core
{
    /// <summary>
    /// The text of the game in the player's language. The English text is the key, so a string with no translation,
    /// and English itself, is shown as it is written in the code. A table is one file per language in Assets/Resources/Lang:
    /// one line per string, the English, " => ", the translation. \n, \t and \\ are escapes. Russian plurals: see Plural.
    /// </summary>
    public static class Lang
    {
        /// <summary>Supported languages, in the order of the settings button. Each row of the three lists belongs together.</summary>
        public static readonly string[] Codes = { "en", "ru", "es", "fr", "de" };
        /// <summary>The name of each language, in that language.</summary>
        public static readonly string[] Names = { "English", "Русский", "Español", "Français", "Deutsch" };
        /// <summary>The name Unity gives the system language for each one above, so the game can start in it.</summary>
        public static readonly string[] SystemNames = { "English", "Russian", "Spanish", "French", "German" };

        /// <summary>Between the English and the translation in a table. The first one on a line is the one that counts.</summary>
        const string Separator = " => ";

        static readonly Dictionary<string, string> table = new Dictionary<string, string>();

        /// <summary>The code of the language in use.</summary>
        public static string Code { get; private set; } = "en";

        /// <summary>The culture for dates in the language in use.</summary>
        public static CultureInfo Culture { get { return CultureInfo.GetCultureInfo(Code); } }

        /// <summary>The language for a system language name, or English when the game does not have it.</summary>
        public static string ForSystem(string systemName)
        {
            int i = Array.IndexOf(SystemNames, systemName);
            return i < 0 ? "en" : Codes[i];
        }

        /// <summary>Uses the table of one language. Empty text or English gives the English back.</summary>
        public static void Load(string code, string text)
        {
            table.Clear();
            Code = code;
            if (string.IsNullOrEmpty(text)) return;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                int at = line.IndexOf(Separator, StringComparison.Ordinal);
                if (at < 0) continue;
                table[Unescape(line.Substring(0, at))] = Unescape(line.Substring(at + Separator.Length));
            }
        }

        /// <summary>The translation of a string as written in the code, or the string itself.</summary>
        public static string T(string english)
        {
            string text;
            return english != null && table.TryGetValue(english, out text) ? text : english;
        }

        /// <summary>A translated format string with its numbers and words filled in, as string.Format does.</summary>
        public static string F(string english, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, T(english), args);
        }

        /// <summary>The translated template for a count: "one" is the singular key, "other" the plural key. Russian
        /// has three forms: its "other" value holds the form for 2 to 4 and the form for 5 and up, split by a section sign (§).
        /// Use it as: F(Plural(n, "{0} Seed", "{0} Seeds"), n), with n as the first argument.</summary>
        public static string Plural(int n, string one, string other)
        {
            if (Code != "ru") return n == 1 ? T(one) : T(other);
            string[] forms = T(other).Split('§');
            int d = Math.Abs(n) % 10, h = Math.Abs(n) % 100;
            if (d == 1 && h != 11) return T(one);
            if (d >= 2 && d <= 4 && (h < 12 || h > 14)) return forms[0];
            return forms[forms.Length - 1];
        }

        /// <summary>Every key of the table in use, for the checks in the tests.</summary>
        public static IEnumerable<string> Keys { get { return table.Keys; } }

        static string Unescape(string s)
        {
            if (s.IndexOf('\\') < 0) return s;
            var b = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    b.Append(n == 'n' ? '\n' : n == 't' ? '\t' : n);
                }
                else b.Append(c);
            }
            return b.ToString();
        }
    }
}
