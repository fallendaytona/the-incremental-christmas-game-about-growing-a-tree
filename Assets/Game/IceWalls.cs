using System.Collections.Generic;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>The ice walls around the closed areas.</summary>
    public class IceWalls : MonoBehaviour
    {
        Game game;
        readonly List<Transform> walls = new List<Transform>();

        public static float Height(int ring) { return 3.2f + ring * 1.6f; }

        public void Build()
        {
            for (int ring = 0; ring < Tuning.RingOuter.Length - 1; ring++) walls.Add(Kit.Make("Ice wall " + ring, Wall(ring), transform));
        }

        static Mesh Wall(int ring)
        {
            var m = new MeshBuilder();
            float r = Tuning.RingOuter[ring] + 0.6f, h = Height(ring);
            int n = Mathf.RoundToInt(2 * Mathf.PI * r / (2.2f + ring * 0.9f));
            var random = new System.Random(ring);
            for (int i = 0; i < n; i++)
            {
                float a = i * 360f / n, tall = h * (0.8f + 0.4f * (float)random.NextDouble()), wide = 2 * Mathf.PI * r / n * 1.12f;
                m.At(Quaternion.Euler(0, a, 0) * Vector3.forward * r, Quaternion.Euler(0, a + random.Next(-9, 9), random.Next(-5, 5)));
                m.Box(new Vector3(0, tall * 0.5f - 0.2f, 0), new Vector3(wide, tall, 1.1f + ring * 0.2f), Paint.Ice(i % 3 == 0 ? 0xA9D3EC : 0x86BBDD).Frosted(), 0.16f);
            }
            m.At();
            return m.Build("Ice wall");
        }

        /// <summary>Jumps to the state of a new or loaded game.</summary>
        public void Bind(Game g)
        {
            game = g;
            for (int ring = 0; ring < walls.Count; ring++)
            {
                walls[ring].gameObject.SetActive(ring >= g.OpenRing);
                walls[ring].localPosition = Vector3.zero;
            }
        }

        /// <summary>The player has just replanted: every wall is closed again.</summary>
        public void Replanted() { Bind(game); }

        public void Tick(Frame f)
        {
            for (int ring = 0; ring < walls.Count; ring++)
            {
                if (ring >= game.OpenRing || !walls[ring].gameObject.activeSelf) continue;
                walls[ring].localPosition += Vector3.down * f.Dt * (2 + ring * 2);
                if (walls[ring].localPosition.y < -8 - ring * 3) walls[ring].gameObject.SetActive(false);
            }
        }
    }
}
