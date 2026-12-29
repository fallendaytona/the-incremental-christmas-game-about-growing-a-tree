#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
using System;
using System.Collections;
using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>Pictures and a gameplay recording for the README. Started with "-demo readme folder"; SNOW_SCENES picks "pictures" or "play".</summary>
    public static class DemoReadme
    {
        public static IEnumerator Run(DebugTools t)
        {
            bool all = DebugTools.Wanted.Length == 0;
            if (all || Array.IndexOf(DebugTools.Wanted, "pictures") >= 0) yield return Pictures(t);
            if (all || Array.IndexOf(DebugTools.Wanted, "play") >= 0) yield return Play(t);
        }

        static IEnumerator Pictures(DebugTools t)
        {
            // Rolling the first balls between the presents.
            yield return Go(t, 0, 1.1f, 8);
            yield return t.Shot("rolling");
            // The crew at work, seen by somebody who should be working too.
            GameState yard = DebugTools.RingState(1);
            yard.Upgrades[(int)Upgrade.Gnomes] = 12;
            yard.HasBall = false;
            yard.HintsSeen = 9;
            yard.PlayerX = 3; yard.PlayerZ = -13;
            t.Load(yard);
            t.Drive(-12, 6, Vector2.zero);
            yield return new WaitForSeconds(6);
            yield return t.Shot("yard");
            yield return Go(t, 2, 7, 6);
            yield return t.Shot("machine");
            yield return Go(t, 3, 15, 7);
            yield return t.Shot("village");
            GameState tall = DebugTools.RingState(3);
            tall.HasBall = false;
            tall.HintsSeen = 9;
            tall.PlayerX = 6; tall.PlayerZ = -26;
            t.Load(tall);
            t.Drive(-13, -26, Vector2.zero);
            yield return new WaitForSeconds(3);
            yield return t.Shot("tree");
            t.App.OpenSheet();
            // The sheet fades in by the real clock, which runs differently from the film's.
            yield return new WaitForSecondsRealtime(1);
            yield return t.Shot("orders");
            t.Press("sheet-wardrobe");
            yield return new WaitForSeconds(1);
            yield return t.Shot("wardrobe");
            t.Press("wardrobe-close");
            t.Press("sheet-close");
        }

        /// <summary>A few seconds from every part of the game, filmed in one go with cuts.</summary>
        static IEnumerator Play(DebugTools t)
        {
            int cut = 0;
            foreach (var (ring, size, before, seconds) in new[] { (0, 0.7f, 2f, 6f), (1, 3.2f, 3f, 5f), (2, 7f, 3f, 5f), (3, 15f, 3f, 5f), (4, 29f, 3f, 5f) })
            {
                yield return Go(t, ring, size, before);
                yield return t.Film("play" + cut++, seconds);
            }
            // The sale, seen from behind the ball.
            GameState sale = DebugTools.RingState(1);
            sale.BallDiameter = 2.4f;
            sale.HintsSeen = 9;
            sale.BallX = 0; sale.BallZ = -9;
            sale.PlayerZ = -11;
            t.Load(sale);
            t.Drive(0, 0, Vector2.up, true);
            yield return t.Film("play" + cut, 5);
        }

        static IEnumerator Go(DebugTools t, int ring, float size, float seconds)
        {
            GameState s = DebugTools.RingState(ring);
            s.BallDiameter = size;
            s.HintsSeen = 9;
            t.Load(s);
            t.App.Autopilot = t.Seek;
            yield return new WaitForSeconds(seconds);
        }
    }
}
#endif
