#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>Started with "-demo gnomes folder". Set GNOME_SCENES to a comma separated list to film only those scenes.</summary>
    public static class DemoGnomes
    {
        static Camera side;

        public static IEnumerator Run(DebugTools t)
        {
            Bare(t);
            string only = Environment.GetEnvironmentVariable("GNOME_SCENES") ?? "yard,hire,flat";
            foreach (string scene in only.Split(','))
            {
                IEnumerator run = Scene(t, scene);
                while (run.MoveNext()) yield return run.Current;
                if (side != null) UnityEngine.Object.Destroy(side.gameObject);
                yield return null;
            }
        }

        static GameState State(int level, float ballZ = -14)
        {
            GameState s = DebugTools.RingState(0);
            s.Upgrades[(int)Upgrade.Gnomes] = level;
            s.BallZ = ballZ;
            s.PlayerZ = ballZ - 1.6f;
            return s;
        }

        static IEnumerator Scene(DebugTools t, string scene)
        {
            switch (scene)
            {
                // The player's own view.
                case "yard":
                    t.Load(State(12));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(2);
                    yield return t.Film("yard", 4, 3);
                    break;
                // One gnome from close up, for the model, the walk and the hat.
                case "lineup":
                    t.Load(State(12));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.5f);
                    for (int i = 0; i < 8; i++) { Watch(t, i, 1.7f, 35); yield return t.Film("lineup" + i, 0.7f, 10); }
                    break;
                default:
                    // "0" to "27": follow this gnome from the side for a while. "4@6@-60" starts after 6 seconds, from that angle.
                    int who;
                    string[] part = scene.Split('@');
                    if (int.TryParse(part[0], out who))
                    {
                        t.Load(State(20, -20));
                        t.Drive(0, 8, Vector2.zero);
                        Watch(t, who, 2.3f, part.Length > 2 ? int.Parse(part[2]) : 60);
                        yield return new WaitForSeconds(part.Length > 1 ? int.Parse(part[1]) : 1);
                        yield return t.Film("gnome" + who, 9, 3);
                    }
                    break;
                // Across the view, frame by frame.
                case "walk":
                    t.Load(State(1, -20));
                    yield return null;
                    t.App.Gnomes.DebugWalk(0, new Vector2(-9, -9.4f), new Vector2(9, -9.4f), 0.9f);
                    Watch(t, 0, 1.9f, 75);
                    yield return new WaitForSeconds(2);
                    yield return t.Film("walk", 1.2f, 1);
                    Watch(t, 0, 1.9f, 10);
                    yield return t.Film("walkfront", 1.2f, 1);
                    t.App.Gnomes.DebugWalk(0, new Vector2(-9, -9.4f), new Vector2(9, -9.4f), 3);
                    Watch(t, 0, 2.2f, 75);
                    yield return new WaitForSeconds(1);
                    yield return t.Film("walkrun", 0.8f, 1);
                    break;
                case "fast":
                    t.Load(State(1, -20));
                    yield return null;
                    Time.captureFramerate = 240;
                    t.App.Gnomes.DebugWalk(0, new Vector2(-9, -9.4f), new Vector2(9, -9.4f), 0.9f);
                    Watch(t, 0, 1.9f, 75);
                    yield return new WaitForSeconds(2);
                    yield return t.Film("fast", 9, 11);
                    t.Load(State(1, -16));
                    yield return new WaitForSeconds(0.2f);
                    t.App.Gnomes.DebugStand(0, new Vector2(0.1f, -10.5f), 180);
                    if (side != null) UnityEngine.Object.DestroyImmediate(side.gameObject);
                    Fixed(new Vector3(3.2f, 1.1f, -11.8f), new Vector3(0, 0.45f, -10.4f), 48);
                    t.Drive(0, 8, new Vector2(0, 1), true);
                    yield return new WaitForSeconds(1.5f);
                    t.Drive(0, 8, Vector2.zero);
                    yield return t.Film("fastpeel", 44, 33);
                    Time.captureFramerate = 30;
                    break;
                case "hire":
                    GameState s = State(0);
                    t.Load(s);
                    t.Drive(0, 6, new Vector2(0, 0));
                    yield return new WaitForSeconds(0.3f);
                    s.Upgrades[(int)Upgrade.Gnomes] = 2;
                    yield return t.Film("hire", 5, 3);
                    break;
                case "hireside":
                    GameState c = State(0, -22);
                    t.Load(c);
                    t.Drive(0, 6, new Vector2(0, 0));
                    yield return new WaitForSeconds(0.3f);
                    c.Upgrades[(int)Upgrade.Gnomes] = 1;
                    yield return null;
                    yield return null;
                    Vector3 drop = t.App.Gnomes.DebugCrate();
                    Fixed(drop + new Vector3(1.6f, 1.5f, -3.4f), drop + Vector3.up * 0.75f, 48);
                    yield return new WaitForSeconds(0.4f);
                    yield return t.Film("hireside", 4.5f, 2);
                    break;
                // The ball runs over somebody.
                case "flat":
                    t.Load(State(1, -16));
                    yield return new WaitForSeconds(0.2f);
                    t.App.Gnomes.DebugStand(0, new Vector2(0.1f, -10.5f), 180);
                    Fixed(new Vector3(3.2f, 1.1f, -11.8f), new Vector3(0, 0.45f, -10.4f), 48);
                    t.Drive(0, 8, new Vector2(0, 1), true);
                    yield return t.Film("flat", 1.5f, 2);
                    t.Drive(0, 8, Vector2.zero);
                    yield return t.Film("peel", 6.5f, 3);
                    break;
                case "panic":
                    t.Load(State(16, -17));
                    yield return new WaitForSeconds(1);
                    t.Drive(0, 14, new Vector2(0, 1), true, true);
                    yield return t.Film("panic", 3, 2);
                    break;
                // Somebody in the way of a big ball, from the side.
                case "run":
                    t.Load(State(16, -17));
                    yield return new WaitForSeconds(0.5f);
                    t.App.Gnomes.DebugWalk(0, new Vector2(0.3f, -11), new Vector2(0.3f, -15), 0.9f);
                    Watch(t, 0, 2.6f, 70);
                    t.Drive(0, 14, new Vector2(0, 1), true);
                    yield return t.Film("run", 4, 2);
                    break;
                // Caught asleep: the player walks up to the napper.
                case "nap":
                    t.Load(State(12));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(7);
                    Watch(t, 4, 2.6f, 35);
                    yield return t.Film("sleep", 1, 6);
                    t.App.Game.S.PlayerX = t.App.Gnomes.DebugRoot(4).position.x * 1.22f;
                    t.App.Game.S.PlayerZ = t.App.Gnomes.DebugRoot(4).position.z * 1.22f;
                    yield return t.Film("wake", 4.5f, 3);
                    break;
                // The arrival through the real camera, with the app's bars and bubbles. Optional tree height: "arrive@40".
                case string arrive when arrive.StartsWith("arrive"):
                    GameState n = State(0);
                    n.GnomesMet = false;
                    string[] tall = arrive.Split('@');
                    if (tall.Length > 1) n.Water = Tuning.WaterFor(int.Parse(tall[1]));
                    n.HasBall = tall.Length < 2;
                    n.Milestones = Tuning.MilestoneHeights.Length;
                    n.Cheer = 1e9;
                    t.Load(n);
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.5f);
                    n.Upgrades[(int)Upgrade.Gnomes] = 1;
                    t.App.PlayScene(0);
                    yield return t.Film("arrive" + (tall.Length > 1 ? tall[1] + "m" : ""), 14.5f, 4);
                    break;
                // Skipped in the middle: everybody has to be at work, nothing may be left over.
                case "skip":
                    GameState k = State(0);
                    t.Load(k);
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.3f);
                    k.Upgrades[(int)Upgrade.Gnomes] = 1;
                    t.App.PlayScene(0);
                    yield return new WaitForSeconds(5.2f);
                    yield return t.Film("skip0", 0.2f, 2);
                    t.App.SkipScene();
                    yield return t.Film("skip1", 3, 8);
                    break;
                case "talk":
                    t.Load(State(12));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.3f);
                    Bare(t);
                    for (int i = 0; i < 3; i++)
                    {
                        t.App.Gnomes.DebugStand(i, new Vector2(i * 0.9f - 0.9f, -12), 180);
                        Watch(t, i, 1.25f, 25);
                        yield return new WaitForSeconds(0.4f);
                        t.App.Gnomes.DebugSay(i);
                        yield return t.Film("talk" + i, 1.2f, 3);
                    }
                    break;
                // Two of them have a word, then the ones who do not mind whether the player hears it.
                case "chat":
                    t.Load(State(12));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(2);
                    t.App.Gnomes.DebugQuiet();
                    t.App.Game.S.PlayerZ = -15.4f; t.App.Game.S.BallX = 4;
                    for (int i = 0; i < 2; i++) { t.App.Gnomes.DebugGnome(i).StartWorking(new Vector2(i * 0.9f - 0.45f, -12.6f), 180); }
                    yield return new WaitForSeconds(0.2f);
                    t.App.Gnomes.DebugTalk(0, 1, 6);
                    yield return t.Film("chat", 6, 3);
                    break;
                // The boot, seen by the player, and from the side.
                case "kick":
                case "kickside":
                    GameState o = State(4, -20);
                    o.HasBall = false; o.PlayerZ = -13.2f;
                    t.Load(o);
                    t.Drive(0, 14, Vector2.zero);
                    yield return new WaitForSeconds(0.3f);
                    t.App.Gnomes.DebugQuiet();
                    // The view has to arrive first.
                    yield return new WaitForSeconds(1.8f);
                    t.App.Gnomes.DebugStand(0, new Vector2(0.05f, -12.1f), 180);
                    if (scene == "kickside") { Bare(t); t.App.Gnomes.DebugGnome(0).Body.Dress(3, 3, 3); Watch(t, 0, 3.4f, 75, true); }
                    yield return new WaitForSeconds(0.4f);
                    bool booted = false;
                    t.App.Autopilot = () => { bool now = !booted; booted = true; t.App.Player.Face(0, 14); return new App.Intent { Kick = now }; };
                    yield return t.Film(scene, 12, scene == "kick" ? 5 : 2);
                    break;
                // Kept up in the air.
                case "juggle":
                    GameState q = State(1, -20);
                    q.HasBall = false; q.PlayerZ = -13.2f;
                    t.Load(q);
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.3f);
                    Bare(t);
                    t.App.Gnomes.DebugStand(0, new Vector2(0.05f, -12.1f), 180);
                    Fixed(new Vector3(6.2f, 1.5f, -9.5f), new Vector3(0, 1.1f, -8.2f), 66);
                    for (int i = 0; i < 3; i++)
                    {
                        t.App.Gnomes.DebugGnome(0).Booted(Vector3.forward * 0.5f);
                        yield return t.Film("juggle" + i, 0.9f, 3);
                    }
                    yield return t.Film("juggled", 2, 3);
                    break;
                // Walked into, again and again.
                case "bump":
                    GameState w = State(1, -20);
                    w.HasBall = false; w.PlayerZ = -14.6f;
                    t.Load(w);
                    t.Drive(0, 14, Vector2.zero);
                    yield return new WaitForSeconds(2);
                    t.App.Gnomes.DebugQuiet();
                    for (int i = 0; i < 3; i++)
                    {
                        t.App.Game.S.PlayerX = 0; t.App.Game.S.PlayerZ = -14.6f;
                        t.App.Gnomes.DebugGnome(0).Body.Snap(new Vector2(0.1f, -12.6f), 180);
                        t.Drive(0, 14, new Vector2(0, 1));
                        yield return t.Film("bump" + i, 0.6f, 3);
                        t.Drive(0, 14, Vector2.zero);
                        yield return t.Film("bumped" + i, 4, 8);
                    }
                    break;
                // Down to their height, and over their heads.
                case "crouch":
                    GameState z = State(1, -20);
                    z.HasBall = false; z.PlayerZ = -14.6f;
                    t.Load(z);
                    t.Drive(0, 6, Vector2.zero);
                    yield return new WaitForSeconds(2);
                    t.App.Gnomes.DebugQuiet();
                    t.App.Gnomes.DebugGnome(0).StartWorking(new Vector2(0, -12.8f), 180);
                    t.App.Autopilot = () => { t.App.Player.Face(0, 6); return new App.Intent { Crouch = true }; };
                    yield return t.Film("crouch", 4, 5);
                    int leap = 0;
                    t.App.Gnomes.DebugGnome(0).Body.Snap(new Vector2(t.App.Game.S.PlayerX, -11.6f), 180);
                    t.App.Autopilot = () => { t.App.Player.Face(0, 30); leap++; return new App.Intent { Move = leap < 40 ? Vector2.up : Vector2.zero, Fast = true, Jump = leap == 12 }; };
                    yield return t.Film("leap", 3, 3);
                    break;
                // Everything in the wardrobe: first all choices side by side, then each one on six different gnomes.
                case "crew-clothes":
                case "crew-hats":
                case "crew-beards":
                    int kind = scene == "crew-clothes" ? 0 : scene == "crew-hats" ? 1 : 2, choices = Wardrobe.Count(Look.GnomeClothes + kind);
                    t.Load(State(12, -24));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.3f);
                    Bare(t);
                    t.App.Gnomes.DebugQuiet();
                    for (int shot = 0; shot <= choices; shot++)
                    {
                        for (int i = 0; i < 6; i++)
                        {
                            int c1 = shot == 0 ? i % choices : shot - 1;
                            Gnome g = t.App.Gnomes.DebugGnome(i);
                            g.Body.Dress(kind == 0 ? c1 : 0, kind == 1 ? c1 : 0, kind == 2 ? c1 : 0);
                            t.App.Gnomes.DebugStand(i, new Vector2(i * 0.72f - 1.8f, -12), 180);
                        }
                        Fixed(new Vector3(0, 0.95f, -15.6f), new Vector3(0, 0.56f, -12), kind == 0 ? 40 : 38);
                        yield return new WaitForSeconds(0.7f);
                        yield return t.Film(scene + shot, 0.1f, 3);
                        if (kind == 2) continue;
                        for (int i = 0; i < 6; i++) t.App.Gnomes.DebugStand(i, new Vector2(i * 0.72f - 1.8f, -12), 20);
                        yield return new WaitForSeconds(0.5f);
                        yield return t.Film(scene + shot + "back", 0.1f, 3);
                    }
                    break;
                // In motion: what swings, and what gets lost.
                case "crew-walk":
                    t.Load(State(12, -24));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.3f);
                    Bare(t);
                    t.App.Gnomes.DebugQuiet();
                    for (int i = 0; i < 6; i++)
                    {
                        t.App.Gnomes.DebugGnome(0).Body.Dress(i, i, i % 5);
                        t.App.Gnomes.DebugWalk(0, new Vector2(-4, -12), new Vector2(9, -12), 1.1f);
                        Watch(t, 0, 2, 40);
                        yield return new WaitForSeconds(0.8f);
                        yield return t.Film("walk" + i, 0.7f, 7);
                        t.App.Gnomes.DebugGnome(0).Struck(new Vector3(0.3f, 4, 0.3f));
                        Watch(t, 0, 3, 40);
                        yield return t.Film("hat" + i, 5.4f, 9);
                    }
                    break;
                // The crew at work with each kind of behaviour, and one of them from close by.
                case string antics when antics.StartsWith("antics-"):
                    int manner = int.Parse(antics.Substring(7, 1));
                    GameState a = State(16, -16);
                    a.BestHeight = 1000; a.Worn[(int)Look.GnomeAntics] = manner;
                    a.HasBall = false; a.PlayerZ = -13.5f;
                    t.Load(a);
                    t.Drive(0, 6, Vector2.zero);
                    Bare(t);
                    yield return new WaitForSeconds(2.5f);
                    yield return t.Film(antics + "yard", 9, 18);
                    t.App.Gnomes.DebugQuiet();
                    a.Upgrades[(int)Upgrade.Gnomes] = 0;
                    yield return new WaitForSeconds(0.1f);
                    a.Upgrades[(int)Upgrade.Gnomes] = 1;
                    t.Load(a);
                    t.Drive(0, 6, Vector2.zero);
                    t.App.Gnomes.DebugQuiet();
                    for (int i = 0; i < 3; i++)
                    {
                        t.App.Gnomes.DebugGnome(i).StartWorking(new Vector2(i * 1.3f - 1.3f, -9.8f), 180);
                        t.App.Gnomes.DebugShow(i);
                    }
                    Fixed(new Vector3(0, 1.1f, -13.3f), new Vector3(0, 0.55f, -9.8f), 42);
                    yield return t.Film(antics + "close", 9, 6);
                    break;
                // A full crew with each behaviour through everything that can happen, and what a frame of it costs. Numbers go to the log.
                case string soak when soak.StartsWith("soak"):
                    int mood = int.Parse(soak.Substring(4));
                    GameState y = State(20, -17);
                    y.BestHeight = 1000;
                    for (int k2 = (int)Look.GnomeClothes; k2 <= (int)Look.GnomeBeards; k2++) y.Worn[k2] = mood % Wardrobe.Count((Look)k2);
                    y.Worn[(int)Look.GnomeVoices] = mood % 4;
                    y.Worn[(int)Look.GnomeAntics] = mood;
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    t.Load(y);
                    Debug.Log("DEMO loaded in " + watch.ElapsedMilliseconds + " ms");
                    t.Drive(0, 14, Vector2.zero);
                    yield return new WaitForSeconds(12);
                    yield return t.Film(soak + "work", 6, 30);
                    Frame now = t.App.Gnomes.Now;
                    now.Dt = 1 / 60f;
                    watch.Restart();
                    for (int i = 0; i < 300; i++) t.App.Gnomes.Tick(now);
                    Debug.Log("DEMO tick takes " + watch.Elapsed.TotalMilliseconds / 300 + " ms");
                    t.App.Game.Braziers[t.App.Gnomes.FireOf(0)].Out = Tuning.DousedSeconds;
                    yield return t.Film(soak + "fire", 6, 30);
                    t.Drive(0, 14, new Vector2(0, 1), true, true);
                    yield return t.Film(soak + "ball", 3, 15);
                    t.Drive(0, 14, Vector2.zero);
                    t.App.Gnomes.DebugConga();
                    yield return new WaitForSeconds(4);
                    yield return t.Film(soak + "conga", 2, 15);
                    yield return new WaitForSeconds(9);
                    y.Upgrades[(int)Upgrade.Gnomes] = 0;
                    yield return t.Film(soak + "leave", 4, 15);
                    Debug.Log("DEMO still here: " + System.Linq.Enumerable.Count(System.Linq.Enumerable.Range(0, Gnomes.Most), i => !t.App.Gnomes.DebugGnome(i).Gone));
                    break;
                // How long it takes to make what the whole crew wears, and the slowest single gnome.
                case "cost":
                    t.Load(State(1));
                    yield return null;
                    for (int kind1 = 0; kind1 < 3; kind1++)
                        for (int c2 = 1; c2 < Wardrobe.Count(Look.GnomeClothes + kind1); c2++)
                        {
                            double all = 0, worst = 0;
                            for (int i = 0; i < Gnomes.Most; i++)
                            {
                                var one = System.Diagnostics.Stopwatch.StartNew();
                                t.App.Gnomes.DebugGnome(i).Body.Dress(kind1 == 0 ? c2 : 0, kind1 == 1 ? c2 : 0, kind1 == 2 ? c2 : 0);
                                all += one.Elapsed.TotalMilliseconds; worst = Math.Max(worst, one.Elapsed.TotalMilliseconds);
                            }
                            Debug.Log("DEMO " + (Look.GnomeClothes + kind1) + " " + c2 + ": " + (int)all + " ms, slowest " + (int)worst);
                        }
                    yield return t.Film("cost", 0.1f, 3);
                    break;
                // The whole routine of the dancers, and how each kind walks.
                case "routine":
                    GameState d = State(1, -16);
                    d.BestHeight = 1000; d.Worn[(int)Look.GnomeAntics] = 1; d.HasBall = false; d.PlayerZ = -13.5f;
                    t.Load(d);
                    t.Drive(0, 6, Vector2.zero);
                    Bare(t);
                    t.App.Gnomes.DebugQuiet();
                    Fixed(new Vector3(0, 0.9f, -12.8f), new Vector3(0, 0.55f, -9.8f), 40);
                    for (int i = 0; i < 9; i++)
                    {
                        if (i % 3 == 0) for (int k1 = 0; k1 < 3; k1++) { if (i == 0) t.App.Gnomes.DebugGnome(k1).StartWorking(new Vector2(k1 * 1.1f - 1.1f, -9.8f), 180); t.App.Gnomes.DebugShow(k1); }
                        yield return t.Film("routine" + i, 1.9f, 5);
                    }
                    break;
                case string gait when gait.StartsWith("gait-"):
                    GameState e = State(1, -20);
                    e.BestHeight = 1000; e.Worn[(int)Look.GnomeAntics] = int.Parse(gait.Substring(5)); e.HasBall = false; e.PlayerZ = -17;
                    t.Load(e);
                    t.Drive(0, 6, Vector2.zero);
                    yield return new WaitForSeconds(0.2f);
                    Bare(t);
                    t.App.Gnomes.DebugQuiet();
                    t.App.Gnomes.DebugWalk(0, new Vector2(-7, -10.4f), new Vector2(9, -10.4f), 0.95f);
                    Watch(t, 0, 2.6f, 200, true);
                    yield return new WaitForSeconds(0.3f);
                    yield return t.Film(gait, 9, 5);
                    break;
                // The wardrobe through the real app: every kind of choice in turn.
                case "model":
                    GameState v = State(4, -14);
                    v.BestHeight = 1000;
                    t.Load(v);
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.5f);
                    Call(t, "Pause");
                    yield return new WaitForSeconds(0.3f);
                    Press(t, "pause-wardrobe");
                    yield return new WaitForSeconds(0.3f);
                    for (int look = (int)Look.GnomeClothes; look <= (int)Look.GnomeAntics; look++)
                        for (int n1 = 1; n1 <= Wardrobe.Count((Look)look); n1++)
                        {
                            // The behaviours need time, the rest only a glance.
                            Press(t, "wear-" + look + "-next");
                            yield return t.Film("model" + look + n1, look == (int)Look.GnomeAntics ? 5 : 2, look == (int)Look.GnomeAntics ? 12 : 20);
                        }
                    Press(t, "wardrobe-close");
                    yield return t.Film("modelgone", 0.3f, 6);
                    break;
                // A kicked box.
                case "skittle":
                    t.Load(State(1, -20));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.2f);
                    Bare(t);
                    t.App.Gnomes.DebugStand(0, new Vector2(0, -10), 180);
                    t.App.Gnomes.DebugStand(1, new Vector2(0.15f, -8.9f), 180);
                    int box = Array.FindIndex(t.App.Game.Props, p => p.Tier == 2);
                    t.App.Game.Props[box].X = 0; t.App.Game.Props[box].Z = -14; t.App.Game.Props[box].SpeedZ = 11;
                    t.App.Gnomes.DebugFly(box);
                    Fixed(new Vector3(-4.6f, 1.5f, -10.5f), new Vector3(0, 0.6f, -8.8f), 55);
                    yield return t.Film("skittle", 3, 2);
                    break;
                // Hit by a ball, by a kicked prop and by the player at a run.
                case "thrown":
                    t.Load(State(1, -16));
                    yield return new WaitForSeconds(0.2f);
                    Bare(t);
                    t.App.Gnomes.DebugStand(0, new Vector2(0.35f, -11.5f), 180);
                    Watch(t, 0, 4.2f, -75, true);
                    t.Drive(0, 8, new Vector2(0, 1), true, true);
                    yield return new WaitForSeconds(0.5f);
                    yield return t.Film("thrown", 1, 1);
                    t.Drive(0, 8, Vector2.zero);
                    yield return t.Film("thrownup", 5.5f, 3);
                    break;
                case "barge":
                    GameState b = State(1, -20);
                    b.HasBall = false; b.PlayerZ = -14;
                    t.Load(b);
                    yield return new WaitForSeconds(0.2f);
                    Bare(t);
                    t.App.Gnomes.DebugStand(0, new Vector2(0.15f, -11), 180);
                    t.App.Gnomes.DebugStand(1, new Vector2(-0.15f, -7.6f), 180);
                    Watch(t, 0, 3.4f, -75, true);
                    t.Drive(0, 8, new Vector2(0, 1));
                    yield return t.Film("barge", 1, 2);
                    Watch(t, 1, 4, -75, true);
                    t.Drive(0, 8, new Vector2(0, 1), false, true);
                    yield return t.Film("bargerun", 3, 2);
                    break;
                // A fire goes out and somebody comes to light it.
                case "relight":
                    t.Load(State(8, -9));
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(0.5f);
                    Bare(t);
                    int fire = t.App.Gnomes.FireOf(0);
                    t.App.Game.Braziers[fire].Out = Tuning.DousedSeconds;
                    Vector2 f0 = t.App.Gnomes.FireAt(fire);
                    Vector3 hot = new Vector3(f0.x, 0.6f, f0.y), aside = Vector3.Cross(Vector3.up, hot.normalized);
                    Fixed(hot + aside * 4.4f + Vector3.up * 0.9f, hot, 45);
                    yield return new WaitForSeconds(5);
                    yield return t.Film("relight", 6, 5);
                    t.App.Game.Braziers[fire].Out = 4;
                    yield return t.Film("relit", 9, 5);
                    break;
                // Starting over sends everyone home.
                case "leave":
                    GameState l = State(8, -9);
                    t.Load(l);
                    t.Drive(0, 8, Vector2.zero);
                    yield return new WaitForSeconds(1);
                    l.Upgrades[(int)Upgrade.Gnomes] = 0;
                    yield return t.Film("leave", 3.5f, 3);
                    break;
                // Later in the game: the ball fills the yard and the player looks down on it.
                case "ring1":
                case "ring2":
                    GameState r = DebugTools.RingState(scene == "ring1" ? 1 : 2);
                    r.Upgrades[(int)Upgrade.Gnomes] = 20;
                    t.Load(r);
                    t.Drive(0, 14, new Vector2(0, 0.5f), true);
                    yield return new WaitForSeconds(1);
                    yield return t.Film(scene, 3, 4);
                    break;
                case "cheer":
                    t.Load(State(16, -5.5f));
                    Watch(t, 1, 3.2f, 20);
                    t.Drive(0, 14, Vector2.zero);
                    yield return new WaitForSeconds(1);
                    t.Drive(0, 14, new Vector2(0, 1), true);
                    yield return t.Film("cheer", 4, 3);
                    break;
                case "conga":
                    GameState m = State(16, -5.5f);
                    m.Water = Tuning.WaterFor(3.9);
                    t.Load(m);
                    Fixed(new Vector3(0.5f, 1.9f, -11), new Vector3(0, 0.3f, -5.5f), 58);
                    t.Drive(0, 14, Vector2.zero);
                    yield return new WaitForSeconds(0.5f);
                    t.App.Gnomes.DebugConga();
                    yield return new WaitForSeconds(1.5f);
                    yield return t.Film("conga", 8, 4);
                    break;
            }
        }

        /// <summary>The app starts and ends the scene itself; nobody else may, except here.</summary>
        static void Call(DebugTools t, string method) { t.App.GetType().GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(t.App, null); }

        static void Press(DebugTools t, string button)
        {
            var b = t.App.Hud.Get<UnityEngine.UIElements.Button>(button);
            using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
        }

        static Camera Second(float fov)
        {
            if (side == null)
            {
                side = new GameObject("Side camera").AddComponent<Camera>();
                side.depth = 10;
                side.nearClipPlane = 0.06f;
                side.farClipPlane = 1600;
                side.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            }
            side.fieldOfView = fov;
            return side;
        }

        static void Bare(DebugTools t) { t.App.Hud.Show("hud", false); }

        static void Fixed(Vector3 at, Vector3 to, float fov) { Second(fov).transform.SetPositionAndRotation(at, Quaternion.LookRotation(to - at)); }

        static void Watch(DebugTools t, int who, float far, float angle, bool steady = false)
        {
            Follow f;
            if (!Second(38).TryGetComponent(out f)) f = side.gameObject.AddComponent<Follow>();
            f.Gnomes = t.App.Gnomes; f.Who = who; f.Far = far; f.Angle = angle; f.Fresh = true; f.Steady = steady;
        }

        class Follow : MonoBehaviour
        {
            public Gnomes Gnomes;
            public int Who;
            public float Far, Angle;
            /// <summary>The angle belongs to the world, for gnomes that turn head over heels.</summary>
            public bool Fresh, Steady;
            float yaw;
            Vector3 at;

            void LateUpdate()
            {
                Transform g = Gnomes.DebugRoot(Who);
                yaw = Fresh ? g.eulerAngles.y : Mathf.LerpAngle(yaw, g.eulerAngles.y, 0.03f);
                if (Steady) yaw = 0;
                Vector3 p = new Vector3(g.position.x, 0, g.position.z);
                at = Fresh ? p : Vector3.Lerp(at, p, 0.35f);
                Fresh = false;
                Vector3 to = at + Vector3.up * 0.5f;
                transform.position = to + Quaternion.Euler(0, yaw + Angle, 0) * new Vector3(0, 0.45f, Far);
                transform.rotation = Quaternion.LookRotation(to - transform.position);
            }
        }
    }
}
#endif
