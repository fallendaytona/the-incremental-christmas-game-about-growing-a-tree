using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>The camera: the player's eyes during play, slow flights for the title and the ending. Also the snowfall around it.</summary>
    public class CameraRig : MonoBehaviour
    {
        public enum Shot { Play, Title, Ending, Scene }

        public Shot Mode = Shot.Title;
        public Camera Camera { get; private set; }
        /// <summary>Where the camera is during a Scene shot. The scene moves it.</summary>
        public Pose Scene = Pose.identity;
        public float SceneFov = 50;
        /// <summary>Set by the development menu: the camera leaves the player and flies.</summary>
        public Vector3? Free;

        const float EaseSeconds = 1.6f;

        float shotTime, shadowReach;
        Shot lastMode;
        Vector3 fromPosition;
        Quaternion fromRotation;
        float shakeTime;
        FirstPerson player;
        TreeView tree;
        ParticleSystem snow;

        public void Build(FirstPerson eyes, TreeView treeView)
        {
            player = eyes;
            tree = treeView;
            Camera = gameObject.AddComponent<Camera>();
            Camera.farClipPlane = 1600;
            Camera.nearClipPlane = 0.06f;
            gameObject.AddComponent<AudioListener>();
            Camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            Camera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            Camera.GetUniversalAdditionalCameraData().antialiasingQuality = AntialiasingQuality.High;

            snow = new GameObject("Snowfall").AddComponent<ParticleSystem>();
            snow.Stop();
            var main = snow.main;
            main.startLifetime = 7;
            main.startSpeed = 0;
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.05f);
            main.startColor = new Color(0.85f, 0.9f, 1, 0.75f);
            var emission = snow.emission;
            emission.rateOverTime = 420;
            var shape = snow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28, 1, 28);
            var fall = snow.velocityOverLifetime;
            fall.enabled = true;
            fall.space = ParticleSystemSimulationSpace.World;
            fall.x = new ParticleSystem.MinMaxCurve(-0.9f, 0.1f);
            fall.y = new ParticleSystem.MinMaxCurve(-2, -1.1f);
            fall.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
            var noise = snow.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.4f;
            var r = snow.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Kit.Soft;
            r.shadowCastingMode = ShadowCastingMode.Off;
            snow.Play();
        }

        /// <summary>Goes straight to the current shot instead of easing into it.</summary>
        public void Cut() { lastMode = Mode; shotTime = EaseSeconds; }

        /// <summary>Heavy blows are felt. Strength runs from 0 to 1; it turns the view and never moves it into things.</summary>
        public void Shake(float strength, float dt)
        {
            shakeTime += dt * 22;
            float s = strength * strength * 2.2f;
            transform.rotation *= Quaternion.Euler((Mathf.PerlinNoise(shakeTime, 0) - 0.5f) * s * 2, (Mathf.PerlinNoise(0, shakeTime) - 0.5f) * s * 2, (Mathf.PerlinNoise(shakeTime, 9) - 0.5f) * s * 2);
        }

        public void Tick(Frame f)
        {
            if (Mode != lastMode)
            {
                shotTime = 0;
                lastMode = Mode;
                fromPosition = transform.position;
                fromRotation = transform.rotation;
            }
            // A film is taken slower than it plays, so there the frames are the clock.
            shotTime += Time.captureFramerate > 0 ? Time.deltaTime : Time.unscaledDeltaTime;
            Vector3 position;
            Quaternion rotation;
            float fov = 55, top = tree.Top;

            if (Mode == Shot.Title)
            {
                float a = shotTime * 0.04f + 0.6f, r = 11 + top * 0.9f;
                position = new Vector3(Mathf.Sin(a) * r, 2.2f + top * 0.22f, Mathf.Cos(a) * r);
                rotation = Quaternion.LookRotation(new Vector3(0, 1.8f + top * 0.55f, 0) - position);
            }
            else if (Mode == Shot.Ending)
            {
                float t = Mathf.SmoothStep(0, 1, shotTime / 11), a = 0.6f + shotTime * 0.12f, r = Mathf.Lerp(150, 75, t);
                float y = Mathf.Lerp(12, TreeView.StarPosition.y - 8, t);
                position = new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
                rotation = Quaternion.LookRotation(new Vector3(0, Mathf.Lerp(50, TreeView.StarPosition.y - 33, t), 0) - position);
            }
            else if (Mode == Shot.Scene)
            {
                position = Scene.position;
                rotation = Scene.rotation;
                fov = SceneFov;
            }
            else
            {
                position = Free ?? player.Eye;
                rotation = player.Rotation;
                fov = player.Fov;
            }

            // The title starts with a cut; everything else eases in from the shot before.
            // A scene moves its own camera, so it is only blended into briefly.
            float ease = Mode == Shot.Title ? 1 : Kit.Smooth(shotTime / EaseSeconds);
            transform.SetPositionAndRotation(Vector3.Lerp(fromPosition, position, ease), Quaternion.Slerp(fromRotation, rotation, ease));
            Camera.fieldOfView = Mathf.Lerp(Camera.fieldOfView, fov, Mode == Shot.Title ? 1 : ease);

            float height = Mathf.Max(0, transform.position.y - 2), scale = 1 + height * 0.08f;
            snow.transform.position = transform.position + transform.forward * 5 * scale + Vector3.up * 7 * scale;
            snow.transform.localScale = Vector3.one * scale;
            RenderSettings.fogDensity = Mode == Shot.Play || Mode == Shot.Scene ? 0.013f / (1 + height * 0.18f) : 0.0012f;
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            // In steps, because every change makes the edges of all shadows crawl.
            float reach = Mode == Shot.Play || Mode == Shot.Scene ? Mathf.Clamp(45 + height * 7, 45, 420) : 160;
            if (reach > shadowReach || reach < shadowReach * 0.6f) shadowReach = reach <= 45 ? 45 : reach * 1.2f;
            if (pipeline != null && pipeline.shadowDistance != shadowReach) pipeline.shadowDistance = shadowReach;
        }
    }
}
