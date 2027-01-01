using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ChristmasTree.Core;

public class LanguageTests
{
    static string Assets => UnityEngine.Application.dataPath;

    static string ReadTable(string code)
    {
        return File.ReadAllText(Path.Combine(Assets, "Resources/Lang/" + code + ".txt"));
    }

    /// <summary>The key and the translation of every line of a table, as written in the file (escapes not undone).</summary>
    static List<KeyValuePair<string, string>> Lines(string code)
    {
        var rows = new List<KeyValuePair<string, string>>();
        foreach (string raw in ReadTable(code).Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            int at = line.IndexOf(" => ", System.StringComparison.Ordinal);
            if (at < 0) continue;
            rows.Add(new KeyValuePair<string, string>(line.Substring(0, at), line.Substring(at + 4)));
        }
        return rows;
    }

    /// <summary>All code and layout text, with the escapes of the source undone so keys can be found in it.</summary>
    static string SourceText()
    {
        var text = new System.Text.StringBuilder();
        foreach (string folder in new[] { "Core", "Game" })
            foreach (string file in Directory.GetFiles(Path.Combine(Assets, folder), "*.cs", SearchOption.AllDirectories))
                text.Append(File.ReadAllText(file)).Append('\n');
        text.Append(File.ReadAllText(Path.Combine(Assets, "UI/Hud.uxml")));
        return text.ToString().Replace("&#10;", "\\n").Replace("\\\"", "\"").Replace("&quot;", "\"");
    }

    static readonly string[] Tables = { "ru", "es", "fr", "de" };

    [Test]
    public void EveryLanguageHasATable()
    {
        for (int i = 0; i < Lang.Codes.Length; i++)
        {
            if (Lang.Codes[i] == "en") continue;
            Assert.IsTrue(File.Exists(Path.Combine(Assets, "Resources/Lang/" + Lang.Codes[i] + ".txt")), Lang.Codes[i]);
        }
        Assert.AreEqual(Lang.Codes.Length, Lang.Names.Length);
        Assert.AreEqual(Lang.Codes.Length, Lang.SystemNames.Length);
    }

    [Test]
    public void EveryTableKeyIsStillInTheSource()
    {
        string source = SourceText();
        foreach (string code in Tables)
            foreach (var row in Lines(code))
                Assert.IsTrue(source.Contains(row.Key), code + ": key not in source: " + row.Key);
    }

    [Test]
    public void PlaceholdersMatchTheEnglish()
    {
        var placeholder = new Regex(@"\{[^{}]*\}");
        foreach (string code in Tables)
            foreach (var row in Lines(code))
            {
                var english = placeholder.Matches(row.Key).Cast<Match>().Select(m => m.Value).OrderBy(v => v);
                // A Russian plural holds one translated form per section sign (§); each form must keep the placeholders.
                foreach (string form in row.Value.Split('§'))
                {
                    var translated = placeholder.Matches(form).Cast<Match>().Select(m => m.Value).OrderBy(v => v);
                    Assert.AreEqual(string.Join(" ", english), string.Join(" ", translated), code + ": " + row.Key);
                }
            }
    }

    [Test]
    public void MissingTranslationFallsBackToEnglish()
    {
        Lang.Load("xx", "");
        Assert.AreEqual("Quit", Lang.T("Quit"));
        Lang.Load("ru", "Quit => Выход");
        Assert.AreEqual("Выход", Lang.T("Quit"));
        Assert.AreEqual("Delete", Lang.T("Delete"));
        Lang.Load("en", "");
    }

    [Test]
    public void RussianPluralsUseTheRightForm()
    {
        Lang.Load("ru", "one => один\nmany => два§пять\n");
        Assert.AreEqual("один", Lang.Plural(1, "one", "many"));
        Assert.AreEqual("два", Lang.Plural(2, "one", "many"));
        Assert.AreEqual("два", Lang.Plural(34, "one", "many"));
        Assert.AreEqual("пять", Lang.Plural(5, "one", "many"));
        Assert.AreEqual("пять", Lang.Plural(11, "one", "many"));
        Assert.AreEqual("один", Lang.Plural(21, "one", "many"));
        Lang.Load("en", "");
        Assert.AreEqual("one", Lang.Plural(1, "one", "many"));
        Assert.AreEqual("many", Lang.Plural(2, "one", "many"));
    }

    [Test]
    public void SystemLanguagePicksASupportedLanguage()
    {
        Assert.AreEqual("ru", Lang.ForSystem("Russian"));
        Assert.AreEqual("en", Lang.ForSystem("Klingon"));
    }

    [Test]
    public void RussianStylesheetMatchesTheEnglishOne()
    {
        string english = File.ReadAllText(Path.Combine(Assets, "UI/Hud.uss"));
        string russian = File.ReadAllText(Path.Combine(Assets, "Resources/UI/Hud.ru.uss"));
        string expected = english
            .Replace("BarlowCondensed-Medium.ttf", "FiraSansCondensed-Medium.ttf")
            .Replace("BarlowCondensed-SemiBold.ttf", "FiraSansCondensed-SemiBold.ttf");
        Assert.AreEqual(expected, russian);
    }
}
