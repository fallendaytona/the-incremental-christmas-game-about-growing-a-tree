using System.Collections.Generic;
using UnityEngine;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>The star tree with its ornaments, and the North Star above it.</summary>
    public class TreeView : MonoBehaviour
    {
        /// <summary>Metres on screen per metre of official tree height. Marketing rounds up.</summary>
        const float TreeScale = 0.3f;
        public static readonly Vector3 StarPosition = new Vector3(0, (float)Tuning.StarHeight * TreeScale + 15, 0);
        const int Layers = 9;
        static readonly int[] BaubleColours = { 0xD8343C, 0xE8B04A, 0x3F8FD6, 0x3FAE6A };

        Game game;
        Transform tree, star;
        readonly List<Transform> baubles = new List<Transform>();
        Mesh[] baubleMeshes;
        float shownHeight;

        /// <summary>Height of the crown on screen in metres.</summary>
        public float Top { get { return tree.localScale.y; } }

        static float LayerFoot(int i) { return 0.1f + 0.78f * i / Layers; }
        static float LayerRadius(int i) { return 0.34f * (1 - 0.86f * i / Layers); }

        public void Build()
        {
            var m = new MeshBuilder();
            m.Cylinder(new Vector3(0, -0.02f, 0), 0.05f, 0.012f, 0.9f, Paint.Bark(), 16);
            for (int i = 0; i < Layers; i++)
                Models.Skirt(m, Vector3.up * LayerFoot(i), LayerRadius(i), 0.24f - 0.012f * i, 16, i, Paint.Needles(i % 2 == 0 ? 0x24543B : 0x1C4632).Frosted(0.8f));
            tree = Kit.Make("Star tree", m.Build("Star tree"), transform);
            star = Kit.Make("North Star", new MeshBuilder().Slab(Vector3.zero, Models.Star5(1, 0.42f), 0.35f, Paint.Light(0xFFD98A, 5), 0.12f).Build("Star"), transform, StarPosition);
            star.localScale = Vector3.one * 9;
            baubleMeshes = new Mesh[BaubleColours.Length];
            for (int i = 0; i < baubleMeshes.Length; i++)
                baubleMeshes[i] = new MeshBuilder().Ball(Vector3.zero, 0.5f, Paint.Light(BaubleColours[i], 1.6f), 3).Cylinder(new Vector3(0, 0.45f, 0), 0.12f, 0.12f, 0.14f, Paint.Steel(0xD9A441), 12).Build("Bauble");
        }

        /// <summary>Jumps to the state of a new or loaded game.</summary>
        public void Bind(Game g)
        {
            game = g;
            shownHeight = (float)g.Height;
            RefreshBaubles();
        }

        /// <summary>The player has just replanted: the old tree goes, the twig comes.</summary>
        public void Replanted() { Bind(game); }

        /// <summary>The player has just chosen an ornament.</summary>
        public void RefreshBaubles()
        {
            foreach (Transform b in baubles) Destroy(b.gameObject);
            baubles.Clear();
            int n = 0;
            for (int type = 0; type < game.S.Ornaments.Length; type++)
                for (int k = 0; k < game.S.Ornaments[type] * 6; k++, n++)
                {
                    int layer = n % (Layers - 1);
                    float angle = n * 2.399f, r = LayerRadius(layer) * 0.94f;
                    baubles.Add(Kit.Make("Bauble", baubleMeshes[type % baubleMeshes.Length], tree, new Vector3(Mathf.Cos(angle) * r, LayerFoot(layer) + 0.012f, Mathf.Sin(angle) * r)));
                }
        }

        public void Tick(Frame f)
        {
            shownHeight = Mathf.Lerp(shownHeight, (float)game.Height, Kit.Damp(2.5f, f.Dt));
            float h = 1.2f + Mathf.Min(shownHeight, (float)Tuning.StarHeight) * TreeScale;
            // Tall trees stay slim, so the crown does not cover the village.
            float w = 1.3f * Mathf.Pow(h, 0.72f);
            tree.localScale = new Vector3(w, h, w);
            float size = 0.055f * w;
            foreach (Transform b in baubles) b.localScale = new Vector3(size / w, size / h, size / w);
            // The star is flat, so it always shows its face, with a slight sway.
            star.rotation = Quaternion.LookRotation(StarPosition - f.Eye) * Quaternion.Euler(0, 25 * Mathf.Sin(Time.time * 0.7f), 0);
        }
    }
}
