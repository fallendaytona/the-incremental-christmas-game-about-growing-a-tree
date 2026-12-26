#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>Started with "-demo gnomes folder".</summary>
    public static class DemoGnomes
    {
        public static IEnumerator Run(DebugTools t)
        {
            GameState s = DebugTools.RingState(0);
            s.Upgrades[(int)Upgrade.Gnomes] = 8;
            t.Load(s);
            t.Drive(0, 8, Vector2.zero);
            yield return t.Film("yard", 3);
        }
    }
}
#endif
