#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>Started with "-demo effects folder".</summary>
    public static class DemoEffects
    {
        public static IEnumerator Run(DebugTools t)
        {
            t.Load(DebugTools.RingState(1));
            t.Drive(0, 8, Vector2.up, true);
            yield return t.Film("absorb", 4);
        }
    }
}
#endif
