using System.Collections.Generic;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>The snowball, the things stuck in it and its trail.</summary>
    public class BallView : MonoBehaviour
    {
        const int MaxStuck = 40;

        Transform skin, stuckRoot;
        TrailRenderer trail;
        readonly List<Transform> stuck = new List<Transform>();
        float diameter;
        Vector3 last;

        public Vector3 Centre { get { return transform.position; } }
        /// <summary>Shown size; it follows the rules' size with a short delay.</summary>
        public float Diameter { get { return diameter; } }

        public void Build()
        {
            skin = Kit.Make("Snow", new MeshBuilder().Ball(Vector3.zero, 0.5f, Paint.Snow(), 5, 0.035f, 3).Build("Snowball"), transform);
            stuckRoot = Kit.Group("Stuck things", transform);

            trail = new GameObject("Trail").AddComponent<TrailRenderer>();
            trail.transform.SetParent(transform.parent);
            trail.transform.rotation = Quaternion.Euler(90, 0, 0);
            trail.alignment = LineAlignment.TransformZ;
            trail.sharedMaterial = Kit.Trail;
            trail.time = 12;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(0.55f, 0), new GradientAlphaKey(0, 1) });
            trail.colorGradient = fade;
        }

        /// <summary>Jumps to the state of a new or loaded game.</summary>
        public void Snap(GameState s)
        {
            while (stuck.Count > 0) Remove(stuck.Count - 1);
            diameter = s.BallDiameter;
            Place(new Vector2(s.BallX, s.BallZ));
            last = transform.position;
            trail.Clear();
        }

        /// <summary>The snow is gone: into the basin.</summary>
        public void Empty() { while (stuck.Count > 0) Remove(stuck.Count - 1); }

        void Place(Vector2 at)
        {
            transform.position = new Vector3(at.x, diameter * 0.5f, at.y);
            skin.localScale = Vector3.one * diameter;
            trail.transform.position = new Vector3(at.x, 0.025f, at.y);
            trail.widthMultiplier = diameter * 0.75f;
            trail.minVertexDistance = Mathf.Max(0.1f, diameter * 0.15f);
        }

        public void Tick(Frame f)
        {
            diameter = Mathf.Lerp(diameter, f.Diameter, Kit.Damp(14, f.Dt));
            Place(f.Ball);
            Vector3 moved = transform.position - last;
            moved.y = 0;
            last = transform.position;
            if (moved.sqrMagnitude > diameter * diameter * 9) { trail.Clear(); return; }
            if (moved.sqrMagnitude > 1e-9f)
            {
                Quaternion roll = Quaternion.AngleAxis(moved.magnitude / (diameter * 0.5f) * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, moved).normalized);
                skin.rotation = roll * skin.rotation;
                stuckRoot.rotation = roll * stuckRoot.rotation;
            }
            for (int i = stuck.Count - 1; i >= 0; i--)
            {
                // Gone once the snow has closed over it.
                float outer = stuck[i].localPosition.magnitude + stuck[i].localScale.x * 0.7f;
                if (outer < diameter * 0.5f) Remove(i);
            }
        }

        /// <summary>Leaves an absorbed thing sticking out of the snow.</summary>
        public void Stick(Mesh mesh, Prop p)
        {
            if (stuck.Count >= MaxStuck) Remove(0);
            Transform t = Kit.Make("Stuck", mesh, stuckRoot);
            Vector3 way = new Vector3(p.X, p.Size * 0.5f, p.Z) - transform.position;
            way = way.sqrMagnitude > 1e-6f ? way.normalized : Vector3.forward;
            t.position = transform.position + way * diameter * 0.44f;
            t.up = way;
            t.localScale = Vector3.one * p.Size * 0.85f;
            stuck.Add(t);
        }

        void Remove(int i)
        {
            Destroy(stuck[i].gameObject);
            stuck.RemoveAt(i);
        }
    }
}
