#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>Started with "-demo hands folder".</summary>
    public static class DemoHands
    {
        public static IEnumerator Run(DebugTools t)
        {
            // Walk up, take hold, push, charge, let go; then the same with a ball that needs the machine.
            t.Load(DebugTools.RingState(0));
            t.Drive(0, 8, Vector2.up);
            yield return t.Film("walk", 1);
            t.Drive(0, 8, Vector2.up, true);
            yield return t.Film("push", 2);
            t.Load(DebugTools.RingState(1));
            t.Drive(0, 8, Vector2.up, true);
            yield return t.Film("machine", 3);
        }
    }
}
#endif
