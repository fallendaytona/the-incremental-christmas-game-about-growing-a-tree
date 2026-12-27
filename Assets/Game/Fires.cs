using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>The fires of the village. Some stand still, some patrol, and a ball that rolls into one puts it out for a while.</summary>
    public class Fires : MonoBehaviour
    {
        Game game;
        WorldView world;
        Transform[] bowls, rings;
        Light[] lights;
        ParticleSystem flames, smoke;
        float next;

        public void Build(WorldView view)
        {
            world = view;
            flames = Kit.Particles("Flames", transform, Kit.Glow, 1500);
            smoke = Kit.Particles("Smoke", transform, Kit.Soft, 700);
        }

        /// <summary>Jumps to the state of a new or loaded game.</summary>
        public void Bind(Game g)
        {
            game = g;
            if (bowls == null)
            {
                int n = g.Braziers.Length;
                bowls = new Transform[n]; rings = new Transform[n]; lights = new Light[n];
                Mesh bowl = Models.Brazier(), ring = Models.HeatRing();
                for (int i = 0; i < n; i++)
                {
                    float r = g.Braziers[i].Radius;
                    bowls[i] = Kit.Make("Brazier", bowl, transform);
                    bowls[i].localScale = Vector3.one * r * 0.55f;
                    rings[i] = Kit.Make("Heat ring", ring, transform);
                    rings[i].localScale = new Vector3(r, 0.4f, r);
                    lights[i] = Kit.Group("Fire light", transform).gameObject.AddComponent<Light>();
                    world.AddLight(lights[i], new Color(1, 0.45f, 0.14f), r * 5, r * r * 2.5f, true);
                }
            }
            flames.Clear();
            smoke.Clear();
            g.Doused += Douse;
        }

        void Douse(int i)
        {
            Brazier b = game.Braziers[i];
            var at = new Vector3(b.X, b.Radius * 0.4f, b.Z);
            smoke.Burst(30, at, b.Radius * 0.2f, Vector3.up * b.Radius, b.Radius * 0.6f, b.Radius * 0.7f, 2.5f, new Color(0.7f, 0.75f, 0.85f, 0.35f));
            Sound.PlayAt("Burst", at, 0.8f, 1.5f, 4 + b.Radius);
        }

        public void Tick(Frame f)
        {
            float height = Mathf.Max(0, f.Eye.y - 3);
            int loudest = -1;
            float loud = 0;
            for (int i = 0; i < bowls.Length; i++)
            {
                Brazier b = game.Braziers[i];
                bowls[i].localPosition = new Vector3(b.X, 0, b.Z);
                rings[i].localPosition = new Vector3(b.X, 0.02f, b.Z);
                rings[i].gameObject.SetActive(b.Burning);
                lights[i].transform.localPosition = new Vector3(b.X, b.Radius * 0.7f, b.Z);
                // The world switches lights by distance; a cold fire has no reach.
                lights[i].range = b.Burning ? b.Radius * 5 : 0.01f;
                float share = b.Burning ? b.Radius / Vector3.Distance(new Vector3(b.X, 0, b.Z), f.Eye) : 0;
                if (share > loud) { loud = share; loudest = i; }
            }
            if (loudest >= 0) Sound.Fire(bowls[loudest].localPosition + Vector3.up * game.Braziers[loudest].Radius * 0.5f, game.Braziers[loudest].Radius * 0.6f);

            next += f.Dt;
            while (next > 0.04f)
            {
                next -= 0.04f;
                foreach (Brazier b in game.Braziers)
                {
                    var foot = new Vector3(b.X, b.Radius * 0.4f, b.Z);
                    if (!b.Burning || Vector3.Distance(foot, f.Eye) > 60 + b.Radius * 12 + height * 3) continue;
                    float r = b.Radius * 0.55f;
                    Vector2 at = Random.insideUnitCircle * r * 0.28f;
                    flames.Spawn(foot + new Vector3(at.x, 0, at.y), Vector3.up * r * Random.Range(1.2f, 2.4f), r * Random.Range(0.3f, 0.55f), Random.Range(0.35f, 0.7f), new Color(1, Random.Range(0.28f, 0.5f), 0.1f, 0.55f));
                    if (Random.value < 0.18f) flames.Spawn(foot + new Vector3(at.x, r * 0.5f, at.y), new Vector3(Random.Range(-0.5f, 0.5f), 2.4f, Random.Range(-0.5f, 0.5f)) * r, r * 0.05f, 1.6f, new Color(1, 0.6f, 0.2f, 1));
                    if (Random.value < 0.12f) smoke.Spawn(foot + Vector3.up * r * 1.5f, new Vector3(0.3f, 1, 0.1f) * r, r * 1.3f, 3.5f, new Color(0.28f, 0.28f, 0.36f, 0.12f));
                }
            }
        }
    }
}
