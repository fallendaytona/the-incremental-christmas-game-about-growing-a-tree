#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
using System.Collections;
using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>Started with "-demo models folder": one picture of every kind of prop, from close by.</summary>
    public static class DemoModels
    {
        public static IEnumerator Run(DebugTools t)
        {
            GameState s = DebugTools.RingState(4);
            t.Load(s);
            t.App.Hud.Show("hud", false);
            var camera = new GameObject("Close-up").AddComponent<Camera>();
            camera.CopyFrom(t.App.Rig.Camera);
            UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(camera).renderPostProcessing = true;
            camera.depth = 5;
            camera.fieldOfView = 40;
            foreach (Transform sign in t.App.World.GetComponentsInChildren<Transform>())
            {
                if (sign.name != "Sign") continue;
                float size = sign.localScale.x;
                camera.transform.position = sign.TransformPoint(new Vector3(0.6f, 1.6f, -4));
                camera.transform.LookAt(sign.TransformPoint(new Vector3(0, 1.2f, 0)));
                yield return new WaitForSeconds(0.2f);
                yield return t.Film("sign" + size.ToString("0.0"), 0.034f, 1);
            }
            for (int tier = 0; tier < Tuning.TierNames.Length; tier++)
            {
                int i = System.Array.FindIndex(t.App.Game.Props, p => p.Tier == tier && p.Present);
                Prop prop = t.App.Game.Props[i];
                var at = new Vector3(prop.X, prop.Size * 0.5f, prop.Z);
                // The villagers' front doors face the camera.
                camera.transform.position = at + Quaternion.Euler(0, prop.Yaw + 28, 0) * new Vector3(0, 0.35f, -1.9f) * prop.Size;
                camera.transform.LookAt(at);
                s.PlayerX = prop.X; s.PlayerZ = prop.Z - prop.Size * 2;
                yield return new WaitForSeconds(0.5f);
                yield return t.Film("tier" + tier.ToString("00"), 0.034f, 1);
            }
        }
    }
}
#endif
