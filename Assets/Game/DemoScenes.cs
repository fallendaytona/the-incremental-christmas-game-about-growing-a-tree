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
                int ring = gnomes && number == Gnomes.Finale ? 4 : Mathf.Min(4, number);
                GameState s = DebugTools.RingState(ring);
                if (gnomes && number == Gnomes.Finale) { s.Water = Tuning.WaterFor(1001); s.Won = true; s.Milestones = Tuning.MilestoneHeights.Length; }
                for (int i = 0; i < s.Upgrades.Length; i++) if ((Upgrade)i != gear) s.Upgrades[i] = Math.Min(s.Upgrades[i], Tuning.UpgradeMax[i]);
                s.Upgrades[(int)gear] = gnomes && number == 0 ? 1 : Math.Min(Tuning.UpgradeMax[(int)gear], gnomes && number == Gnomes.Finale ? 20 : number * Tuning.LevelsPerTier);
                s.HasBall = false;
                s.PlayerX = 4; s.PlayerZ = -12;
                t.Load(s);
                t.Drive(-20, 6, Vector2.zero);
                yield return new WaitForSeconds(1);
                if (gnomes) t.App.PlayScene(number); else t.App.PlayShowcase(gear, number);
                yield return t.Film(scene, i => t.App.InScene, 4);
                Debug.Log("DEMO " + scene + " done");
            }
        }
    }
}
#endif
