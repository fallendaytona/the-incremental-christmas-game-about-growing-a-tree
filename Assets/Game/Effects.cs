using System.Collections.Generic;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>Everything that bursts, flies or topples when something happens in the world.</summary>
    public class Effects : MonoBehaviour
    {
        /// <summary>Where the light of a standing lamp comes from, relative to its foot.</summary>
        public static readonly Vector3 LampHead = new Vector3(0, 3, 0.75f);

        Game game;
        WorldView world;
        BallView ball;
        ParticleSystem puffs;
        readonly List<Transform> lamps = new List<Transform>();

        public void Build(WorldView view)
        {
            world = view;
            ball = view.Ball;
            puffs = Kit.Particles("Snow puffs", transform, Kit.Soft, 1500, 0.5f, 1);
            Mesh post = Models.LampPost();
            for (int ring = 0; ring < Tuning.RingOuter.Length; ring++)
            {
                // Pairs of lamps along the four avenues.
                float from = ring == 0 ? 9 : Tuning.RingOuter[ring - 1] + 5, step = 10 + ring * 7;
                for (float r = from; r < Tuning.RingOuter[ring] - 3; r += step)
                    for (int side = 0; side < 4; side++)
                    {
                        Quaternion q = Quaternion.Euler(0, side * 90, 0);
                        float x = 2.4f + r * 0.03f;
                        Transform lamp = Kit.Make("Lamp post", post, transform, q * new Vector3((Mathf.RoundToInt(r / step) + side) % 2 == 0 ? x : -x, 0, r));
                        lamp.rotation = Quaternion.LookRotation(q * Vector3.forward * -1) * Quaternion.Euler(0, lamp.localPosition.x * lamp.localPosition.z > 0 ? 60 : -60, 0);
                        lamp.localScale = Vector3.one * (1 + ring * 0.35f);
                        var glow = Kit.Group("Lamp light", lamp, LampHead).gameObject.AddComponent<Light>();
                        world.AddLight(glow, new Color(1, 0.62f, 0.28f), 14 + ring * 4, 14 + ring * 10);
                        lamps.Add(lamp);
                    }
            }
        }

        public void Bind(Game g)
        {
            game = g;
            g.Absorbed += i =>
            {
                Prop p = g.Props[i];
                ball.Stick(world.TierMesh(p.Tier), p);
                puffs.Burst(10, new Vector3(p.X, p.Size * 0.4f, p.Z), p.Size * 0.3f, Vector3.up * 2, 1 + p.Size, 0.15f + p.Size * 0.25f, 0.8f, new Color(0.9f, 0.95f, 1, 0.6f));
            };
            g.Deposited += _ => ball.Empty();
        }

        public void Tick(Frame f) { }
    }
}
