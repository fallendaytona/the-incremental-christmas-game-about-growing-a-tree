using UnityEngine;
using UnityEngine.Rendering;

namespace Snowstar
{
    /// <summary>What every view gets each frame. Dt is 0 while the game is paused.</summary>
    public struct Frame
    {
        public float Dt;
        /// <summary>Positions on the ground between two rule steps, so movement is smooth.</summary>
        public Vector2 Ball, Player;
        public float Diameter, Yaw;
        /// <summary>Direction in degrees in which the ball is pushed. While pushing, the view may look elsewhere.</summary>
        public float Heading;
        /// <summary>False between a delivery and the next ball; Ball and Diameter then mean nothing.</summary>
        public bool HasBall;
        /// <summary>How far a new ball is rolled together, 0 to 1, and where it will lie.</summary>
        public float Making;
        public Vector2 MakingAt;
        public Vector3 Eye;
        public bool Playing;

        public Vector3 BallCentre { get { return new Vector3(Ball.x, Diameter * 0.5f, Ball.y); } }
    }

    /// <summary>Shared materials, easing and small helpers for everything that builds or animates objects.</summary>
    public static class Kit
    {
        /// <summary>Surface: every solid model. Glow: additive soft dot. Soft: the same, but opaque enough for snow and smoke.
        /// Cone: light beam with UV y from 0 (faded) to 1. Trail: soft-edged strip. Outline: second material for things that fit into the ball.</summary>
        public static Material Surface, Outline, Glow, Soft, Cone, Trail, Ink;
        public static Font Letters;

        public static Transform Group(string name, Transform parent, Vector3 at = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        public static Transform Make(string name, Mesh mesh, Transform parent, Vector3 at = default, Material material = null)
        {
            Transform t = Group(name, parent, at);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material != null ? material : Surface;
            if (material != null && material != Surface) r.shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }

        /// <summary>A particle system that only shows what Emit or Burst adds. Particles live in world space.</summary>
        public static ParticleSystem Particles(string name, Transform parent, Material material, int max, float gravity = 0, float drag = 0)
        {
            var p = Group(name, parent).gameObject.AddComponent<ParticleSystem>();
            p.Stop();
            var main = p.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startSpeed = 0;
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = p.emission;
            emission.enabled = false;
            var shape = p.shape;
            shape.enabled = false;
            if (drag > 0)
            {
                var limit = p.limitVelocityOverLifetime;
                limit.enabled = true;
                limit.drag = drag;
                limit.limit = 1000;
            }
            var size = p.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.12f, 1), new Keyframe(1, 0)));
            var r = p.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            p.Play();
            return p;
        }

        /// <summary>One particle with full control.</summary>
        public static void Spawn(this ParticleSystem p, Vector3 at, Vector3 velocity, float size, float life, Color colour)
        {
            p.Emit(new ParticleSystem.EmitParams { position = at, velocity = velocity, startSize = size, startLifetime = life, startColor = colour }, 1);
        }

        /// <summary>A puff: particles that fly out from a point, mostly along a direction.</summary>
        public static void Burst(this ParticleSystem p, int count, Vector3 at, float radius, Vector3 push, float spread, float size, float life, Color colour)
        {
            for (int i = 0; i < count; i++)
                p.Spawn(at + Random.insideUnitSphere * radius, push * Random.Range(0.5f, 1.2f) + Random.insideUnitSphere * spread, size * Random.Range(0.5f, 1.4f), life * Random.Range(0.6f, 1.3f), colour);
        }

        // ---- Motion ----

        /// <summary>Share of the way to go this frame: x = Lerp(x, target, Damp(rate, dt)).</summary>
        public static float Damp(float rate, float dt) { return 1 - Mathf.Exp(-rate * dt); }

        public static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
        public static float In(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        public static float Out(float t) { t = 1 - Mathf.Clamp01(t); return 1 - t * t * t; }
        /// <summary>Overshoots before it settles.</summary>
        public static float OutBack(float t, float over = 1.7f) { t = Mathf.Clamp01(t) - 1; return 1 + t * t * ((over + 1) * t + over); }

        public static float OutBounce(float t)
        {
            t = Mathf.Clamp01(t);
            if (t < 1 / 2.75f) return 7.5625f * t * t;
            if (t < 2 / 2.75f) { t -= 1.5f / 2.75f; return 7.5625f * t * t + 0.75f; }
            if (t < 2.5f / 2.75f) { t -= 2.25f / 2.75f; return 7.5625f * t * t + 0.9375f; }
            t -= 2.625f / 2.75f;
            return 7.5625f * t * t + 0.984375f;
        }

        /// <summary>How far t is between two moments, 0 to 1.</summary>
        public static float Part(float t, float from, float to) { return Mathf.Clamp01((t - from) / (to - from)); }
    }

    /// <summary>Damped spring that stays stable at any frame rate. Damping below 1 overshoots. Add to Velocity to kick it.</summary>
    public struct Spring
    {
        public float Value, Velocity;

        public float To(float target, float hertz, float damping, float dt)
        {
            if (dt <= 0) return Value;
            float w = 2 * Mathf.PI * hertz, f = 1 + 2 * dt * damping * w, k = dt * w * w, inv = 1 / (f + dt * k);
            float v = (Velocity + k * (target - Value)) * inv;
            Value = (f * Value + dt * Velocity + dt * k * target) * inv;
            Velocity = v;
            return Value;
        }
    }

    /// <summary>The same spring for positions and Euler angles.</summary>
    public struct Spring3
    {
        public Vector3 Value, Velocity;

        public Vector3 To(Vector3 target, float hertz, float damping, float dt)
        {
            if (dt <= 0) return Value;
            float w = 2 * Mathf.PI * hertz, f = 1 + 2 * dt * damping * w, k = dt * w * w, inv = 1 / (f + dt * k);
            Vector3 v = (Velocity + k * (target - Value)) * inv;
            Value = (f * Value + dt * Velocity + dt * k * target) * inv;
            Velocity = v;
            return Value;
        }
    }
}
