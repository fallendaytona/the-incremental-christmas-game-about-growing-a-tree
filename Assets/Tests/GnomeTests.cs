using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Snowstar;

public class GnomeTests
{
    /// <summary>The bubble is 340 px wide at size 24; more than this makes a third row.</summary>
    const int Longest = 59;

    /// <summary>Every line with whether it is marked as swearing.</summary>
    static IEnumerable<(string Line, bool Swears)> Lines()
    {
        foreach (Topic t in GnomeLines.All) for (int i = 0; i < t.Count; i++) yield return (t[i], t.Swears(i));
        foreach (string line in GnomeLines.Talks.SelectMany(t => t)) yield return (line, false);
        foreach (string line in GnomeLines.RudeTalks.SelectMany(t => t)) yield return (line, line.ToLowerInvariant().Split(' ', '.', ',', '\'').Any(w => w == "bloody" || w == "damn" || w == "shit" || w == "numbskull"));
    }

    [Test]
    public void EveryGnomeHasANameOfItsOwn()
    {
        Assert.AreEqual(28, GnomeLines.Names.Length);
        Assert.AreEqual(28, GnomeLines.Names.Distinct().Count());
        Assert.AreEqual(28, Gnomes.Most);
    }

    [Test]
    public void NeighboursSoundDifferent()
    {
        for (int i = 0; i < Gnomes.Most; i++)
        {
            Assert.That(Gnomes.PitchOf(i), Is.InRange(0.69f, 1.51f));
            if (i > 0) Assert.That(Gnomes.PitchOf(i) / Gnomes.PitchOf(i - 1), Is.Not.InRange(0.8f, 1.25f), GnomeLines.Names[i]);
        }
    }

    [Test]
    public void EveryLineFitsItsBubble()
    {
        string name = GnomeLines.Names.OrderByDescending(n => n.Length).First();
        foreach (var l in Lines())
        {
            string said = GnomeLines.Fill(l.Line, name);
            Assert.LessOrEqual(said.Length, Longest, said);
            Assert.False(said.Contains('{') || said.Contains('}'), said);
            Assert.AreEqual(said.Trim(), said);
        }
    }

    [Test]
    public void WhoIsAloneHasSomethingToSayToo()
    {
        foreach (Topic t in GnomeLines.All) if (t != GnomeLines.Down && t != GnomeLines.Ladder) Assert.GreaterOrEqual(Enumerable.Range(0, t.Count).Count(i => !GnomeLines.HasName(t[i])), 2, t[0]);
    }

    [Test]
    public void NobodySaysTheSameTwice()
    {
        var all = Lines().Select(l => l.Line).ToList();
        CollectionAssert.AllItemsAreUnique(all);
        // What was there before the crew learned to swear.
        var old = new[] { Words.GnomeHello, Words.GnomeWork, Words.GnomeIdle, Words.GnomeHit, Words.GnomeCheer, Words.GnomeSalute, Words.GnomeCold }.SelectMany(l => l);
        Assert.GreaterOrEqual(all.Except(old).Count(), 60);
    }

    [Test]
    public void AboutOneLineInFourSwears()
    {
        var all = Lines().ToList();
        Assert.That(all.Count(l => l.Swears) / (float)all.Count, Is.InRange(0.15f, 0.35f));
    }
}
