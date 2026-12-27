#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
using System;
using System.Collections;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>
    /// Films cutscenes as the player sees them. Started with "-demo scenes folder" and SNOW_SCENES:
    /// "gnomes-0" to "gnomes-5" are the scenes with the gnomes, "Speed-1" the showcase of the boots at tier 1, and so on.
    /// "gnomes-3-skip-5" skips after 5 seconds and checks that nothing is left over; "gnomes-5-none" has nobody hired,
    /// "gnomes-1-area-4" takes place in another state of the game, and "gnomes-1-ball" with a ball in the middle of the yard.
    /// </summary>
    public static class DemoScenes
    {
        public static IEnumerator Run(DebugTools t)
        {
            foreach (string scene in DebugTools.Wanted)
            {
                string[] part = scene.Split('-');
                int number = int.Parse(part[1]);
                bool gnomes = part[0] == "gnomes";
                var gear = gnomes ? Upgrade.Gnomes : (Upgrade)Enum.Parse(typeof(Upgrade), part[0]);
                // As far on in the game as somebody is who sees this scene.
                int skip = Array.IndexOf(part, "skip"), area = Array.IndexOf(part, "area");
                int ring = area > 0 ? int.Parse(part[area + 1]) : gnomes && number == Gnomes.Finale ? 4 : Mathf.Min(4, number);
                GameState s = DebugTools.RingState(ring);
                if (gnomes && number == Gnomes.Finale) { s.Water = Tuning.WaterFor(1001); s.Won = true; s.Milestones = Tuning.MilestoneHeights.Length; }
                for (int i = 0; i < s.Upgrades.Length; i++) if ((Upgrade)i != gear) s.Upgrades[i] = Math.Min(s.Upgrades[i], Tuning.UpgradeMax[i]);
                s.Upgrades[(int)gear] = gnomes && number == 0 ? 1 : Math.Min(Tuning.UpgradeMax[(int)gear], gnomes && number == Gnomes.Finale ? 20 : number * Tuning.LevelsPerTier);
                if (Array.IndexOf(part, "none") > 0) s.Upgrades[(int)gear] = 0;
                s.HasBall = Array.IndexOf(part, "ball") > 0;
                if (s.HasBall) { s.BallX = -7; s.BallZ = -8; }
                s.PlayerX = 4; s.PlayerZ = -12;
                // Dressed up: the clothes, hats, beards, voices and behaviours of the wardrobe with this number.
                int worn;
                if (int.TryParse(Environment.GetEnvironmentVariable("SNOW_WORN"), out worn)) for (int i = 0; i < s.Worn.Length; i++) s.Worn[i] = worn % Wardrobe.Unlock[i].Length;
                t.Load(s);
                t.Drive(-20, 6, Vector2.zero);
                yield return new WaitForSeconds(1);
                if (gnomes) t.App.PlayScene(number); else t.App.PlayShowcase(gear, number);
                float end = skip > 0 ? Time.time + float.Parse(part[skip + 1]) : float.MaxValue;
                yield return t.Film(scene, i => t.App.InScene && Time.time < end, 4);
                t.App.SkipScene();
                if (gnomes)
                {
                    string wrong = t.App.Gnomes.DebugLeftovers();
                    Debug.Log("DEMO " + scene + (wrong == "" ? " left nothing behind" : " LEFT BEHIND:" + wrong));
                    yield return t.Film(scene + "-after", 1, 10);
                }
                Debug.Log("DEMO " + scene + " done");
            }
        }
    }
}
#endif
