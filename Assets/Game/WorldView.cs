using System.Collections.Generic;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>The village itself: ground, things to absorb, fires and lights. It never changes the rules' state.</summary>
    public class WorldView : MonoBehaviour
    {
        class Lamp { public Light Light; public float Intensity, Reach; public bool Fire; }

        public BallView Ball { get; private set; }

        Game game;
        Material[] plain, outlined;
        readonly List<Mesh> tierMeshes = new List<Mesh>();
        readonly List<Lamp> lamps = new List<Lamp>();
        MeshRenderer[] props;
        float[] pop;
        bool[] marked;
        ParticleSystem fire, smoke;
        readonly List<Transform> signs = new List<Transform>();
        float fireTime;

        public void Build()
        {
            plain = new[] { Kit.Surface };
            outlined = new[] { Kit.Surface, Kit.Outline };
            Kit.Make("Ground", Models.Ground(), transform).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Kit.Make("Avenues", Models.Avenues(), transform).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Kit.Make("Basin", Models.Basin(), transform);
            for (int i = 0; i < 4; i++)
                AddLight(Kit.Group("Basin light", transform, Quaternion.Euler(0, i * 90, 0) * new Vector3(0, 1.1f, Tuning.BasinRadius)).gameObject.AddComponent<Light>(), new Color(1, 0.66f, 0.34f), 9, 3);
            Mesh board = Models.Sign();
            AddSign(board, 0, new Vector3(3.9f, 0, -4.6f), 18, 1);
            for (int ring = 1; ring < Words.Signs.Length; ring++)
                for (int side = 0; side < 4; side++)
                {
                    float size = 0.9f + ring * ring * 0.5f, r = Tuning.RingOuter[ring - 1] + size * 3;
                    AddSign(board, ring, Quaternion.Euler(0, side * 90, 0) * new Vector3(Models.Width(r, side) + size * 1.6f + 0.6f, 0, r), side * 90 + 12, size);
                }
            for (int tier = 0; tier < Tuning.TierNames.Length; tier++) tierMeshes.Add(Models.Prop(tier));
            fire = Kit.Particles("Flames", transform, Kit.Glow, 1200);
            smoke = Kit.Particles("Smoke", transform, Kit.Soft, 600);
            Ball = new GameObject("Snowball").AddComponent<BallView>();
            Ball.transform.SetParent(transform);
            Ball.Build();
        }

        void AddSign(Mesh board, int text, Vector3 at, float yaw, float size)
        {
            Transform sign = Kit.Make("Sign", board, transform, at);
            sign.localRotation = Quaternion.Euler(0, yaw, 0);
            sign.localScale = Vector3.one * size;
            var letters = Kit.Group("Text", sign, new Vector3(0, 1.5f, -0.065f)).gameObject.AddComponent<TextMesh>();
            letters.font = Kit.Letters;
            letters.fontSize = 64;
            letters.characterSize = 0.033f;
            letters.anchor = TextAnchor.MiddleCenter;
            letters.alignment = TextAlignment.Center;
            letters.text = Words.Signs[text];
            Kit.Ink.mainTexture = Kit.Letters.material.mainTexture;
            letters.GetComponent<MeshRenderer>().sharedMaterial = Kit.Ink;
            signs.Add(sign);
        }

        public Mesh TierMesh(int tier) { return tierMeshes[tier]; }

        /// <summary>The village copy of a prop. It is hidden while the prop is absorbed.</summary>
        public Transform PropView(int i) { return props[i].transform; }

        /// <summary>Registers a light. It is only switched on while the viewer is near enough to notice it.</summary>
        public void AddLight(Light light, Color colour, float range, float intensity, bool flickers = false)
        {
            light.type = LightType.Point;
            light.color = colour;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            lamps.Add(new Lamp { Light = light, Intensity = intensity, Reach = 30 + range * 4, Fire = flickers });
        }

        /// <summary>Points the view at a new or loaded game and jumps to its state.</summary>
        public void Bind(Game g)
        {
            game = g;
            if (props == null) BuildProps();
            g.Absorbed += i => props[i].enabled = false;
            g.PropReturned += i => { props[i].enabled = true; pop[i] = 0; };
            Ball.Snap(g.S);
            Refresh();
        }

        /// <summary>Shows every prop as the rules have it now, after loading or replanting.</summary>
        public void Refresh()
        {
            for (int i = 0; i < props.Length; i++)
            {
                props[i].enabled = game.Props[i].Present;
                pop[i] = 1;
                props[i].transform.localScale = Vector3.one * game.Props[i].Size;
            }
        }

        void BuildProps()
        {
            Transform parent = Kit.Group("Props", transform);
            props = new MeshRenderer[game.Props.Length];
            pop = new float[props.Length];
            marked = new bool[props.Length];
            for (int i = 0; i < props.Length; i++)
            {
                Prop p = game.Props[i];
                Transform t = Kit.Make(Tuning.TierNames[p.Tier], tierMeshes[p.Tier], parent, new Vector3(p.X, 0, p.Z));
                t.localRotation = Quaternion.Euler(0, p.Yaw, 0);
                t.localScale = Vector3.one * p.Size;
                props[i] = t.GetComponent<MeshRenderer>();
                // Small things far away are not worth drawing.
                var lod = t.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.006f, new Renderer[] { props[i] }) });
                lod.RecalculateBounds();
                if (p.Tier >= 7) AddLight(Kit.Group("Window light", t, new Vector3(0, 0.3f, -0.62f)).gameObject.AddComponent<Light>(), new Color(1, 0.64f, 0.32f), p.Size * 1.4f, p.Size * 0.7f);
            }
            Mesh brazier = Models.Brazier(), heat = Models.HeatRing();
            foreach (Brazier b in game.Braziers)
            {
                var at = new Vector3(b.X, 0, b.Z);
                Kit.Make("Brazier", brazier, parent, at).localScale = Vector3.one * b.Radius * 0.55f;
                Kit.Make("Heat ring", heat, parent, at + Vector3.up * 0.02f).localScale = new Vector3(b.Radius, 0.4f, b.Radius);
                AddLight(Kit.Group("Fire light", parent, at + Vector3.up * b.Radius * 0.7f).gameObject.AddComponent<Light>(), new Color(1, 0.45f, 0.14f), b.Radius * 5, b.Radius * b.Radius * 2.5f, true);
            }
        }

        public void Tick(Frame f)
        {
            float t = Time.time, height = Mathf.Max(0, f.Eye.y - 3);
            for (int i = 0; i < lamps.Count; i++)
            {
                Lamp l = lamps[i];
                // From high up, lights further away are in view.
                float gap = Vector3.Distance(l.Light.transform.position, f.Eye), reach = l.Reach + height * 4;
                bool on = gap < reach && l.Light.transform.lossyScale.x > 0;
                if (l.Light.enabled != on) l.Light.enabled = on;
                if (on) l.Light.intensity = l.Intensity * Mathf.Clamp01((reach - gap) / 15) * (l.Fire ? 0.85f + 0.3f * Mathf.PerlinNoise(t * 6, i * 7.3f) : 1);
            }

            // Signs fall flat under the ball and get up again. Company property is resilient.
            foreach (Transform sign in signs)
            {
                float size = sign.localScale.x;
                bool down = (new Vector2(sign.position.x, sign.position.z) - f.Ball).magnitude < f.Diameter * 0.5f + size * 1.1f;
                Vector3 angles = sign.localEulerAngles;
                sign.localRotation = Quaternion.Euler(Mathf.Lerp(angles.x, down ? 87 : 0, Kit.Damp(down ? 14 : 3, f.Dt)), angles.y, 0);
            }

            for (int i = 0; i < props.Length; i++)
            {
                if (pop[i] < 1)
                {
                    pop[i] = Mathf.Min(1, pop[i] + f.Dt * 1.6f);
                    props[i].transform.localScale = Vector3.one * (game.Props[i].Size * Kit.OutBack(pop[i]));
                }
                bool can = game.CanAbsorb(i) && (new Vector2(game.Props[i].X, game.Props[i].Z) - f.Ball).magnitude < 14 + f.Diameter * 9;
                if (can == marked[i]) continue;
                marked[i] = can;
                props[i].sharedMaterials = can ? outlined : plain;
            }

            Brazier loudest = game.Braziers[0];
            foreach (Brazier b in game.Braziers)
                if (Loudness(b) > Loudness(loudest)) loudest = b;
            Sound.Fire(new Vector3(loudest.X, loudest.Radius * 0.5f, loudest.Z), loudest.Radius * 0.6f);
            float Loudness(Brazier b) { return b.Radius / Vector3.Distance(new Vector3(b.X, 0, b.Z), f.Eye); }

            fireTime += f.Dt;
            while (fireTime > 0.04f)
            {
                fireTime -= 0.04f;
                foreach (Brazier b in game.Braziers)
                {
                    var foot = new Vector3(b.X, b.Radius * 0.4f, b.Z);
                    if (Vector3.Distance(foot, f.Eye) > 60 + b.Radius * 12 + height * 3) continue;
                    float r = b.Radius * 0.55f;
                    Vector2 at = Random.insideUnitCircle * r * 0.28f;
                    fire.Spawn(foot + new Vector3(at.x, 0, at.y), Vector3.up * r * Random.Range(1.2f, 2.4f), r * Random.Range(0.3f, 0.55f), Random.Range(0.35f, 0.7f), new Color(1, Random.Range(0.28f, 0.5f), 0.1f, 0.55f));
                    if (Random.value < 0.18f) fire.Spawn(foot + new Vector3(at.x, r * 0.5f, at.y), new Vector3(Random.Range(-0.5f, 0.5f), 2.4f, Random.Range(-0.5f, 0.5f)) * r, r * 0.05f, 1.6f, new Color(1, 0.6f, 0.2f, 1));
                    if (Random.value < 0.12f) smoke.Spawn(foot + Vector3.up * r * 1.5f, new Vector3(0.3f, 1, 0.1f) * r, r * 1.3f, 3.5f, new Color(0.28f, 0.28f, 0.36f, 0.12f));
                }
            }
        }
    }
}
