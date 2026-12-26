using System.Collections.Generic;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>Seasonal gnome workers. Decoration: they never block anything and never change the rules.</summary>
    public class Gnomes : MonoBehaviour
    {
        Game game;
        readonly List<Transform> gnomes = new List<Transform>();
        Mesh body;

        public void Build()
        {
            var m = new MeshBuilder();
            m.Ball(new Vector3(0, 0.32f, 0), new Vector3(0.24f, 0.3f, 0.22f), Paint.Wool(0x1E6B66), 3);
            m.Ball(new Vector3(0, 0.62f, 0), 0.16f, Paint.Plain(0xE8B08C, 0.3f), 3);
            m.Lathe(new Vector3(0, 0.68f, 0), new[] { new Vector2(0.19f, 0), new Vector2(0.17f, 0.06f), new Vector2(0.08f, 0.28f), new Vector2(0, 0.5f) }, Paint.Wool(0xB3262E), 20);
            body = m.Build("Gnome");
        }

        public void Bind(Game g) { game = g; }

        public void Tick(Frame f)
        {
            int want = Mathf.Min(24, game.Level(Upgrade.Gnomes) * 2);
            while (gnomes.Count < want) gnomes.Add(Kit.Make("Gnome", body, transform));
            for (int i = 0; i < gnomes.Count; i++)
            {
                gnomes[i].gameObject.SetActive(i < want);
                float a = i * 2.4f + Time.time * 0.12f, r = 6.5f + i % 5 * 1.7f;
                gnomes[i].localPosition = new Vector3(Mathf.Cos(a) * r, Mathf.Abs(Mathf.Sin(Time.time * 7 + i)) * 0.06f, Mathf.Sin(a) * r);
                gnomes[i].localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
            }
        }
    }
}
