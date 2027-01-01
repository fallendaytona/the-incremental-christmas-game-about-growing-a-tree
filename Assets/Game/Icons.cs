using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ChristmasTree.Core;
using Object = UnityEngine.Object;

namespace ChristmasTree
{
    /// <summary>Small pictures for the interface, rendered once from real models far below the village.</summary>
    public static class Icons
    {
        const int Size = 256;

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector2 P(float r, float y) { return new Vector2(r, y); }
        static Quaternion R(float x, float y, float z) { return Quaternion.Euler(x, y, z); }

        /// <summary>The pictures on the order sheet, and the tier that each of them shows.</summary>
        static Texture2D[] gear;
        static readonly int[] shown = new int[GameState.UpgradeCount];

        /// <summary>The equipment as it looks at the start. Show changes these same pictures later.</summary>
        public static Texture2D[] Gear()
        {
            Array.Clear(shown, 0, shown.Length);
            gear = Blank(shown.Length);
            Shoot(gear, (i, studio) => GearModels.Make((Upgrade)i, 0, studio).Root);
            return gear;
        }

        /// <summary>Called every frame: takes a new picture of a piece that has had a new look since its last one. One at a time, because each takes some milliseconds.</summary>
        public static void Show(Game g)
        {
            for (int i = 0; i < shown.Length; i++)
            {
                var u = (Upgrade)i;
                int tier = Mathf.Min(g.Tier(u), GearModels.Highest(u));
                if (shown[i] == tier) continue;
                shown[i] = tier;
                // Gnomes look the same at every tier.
                if (u != Upgrade.Gnomes) Shoot(new[] { gear[i] }, (_, studio) => GearModels.Make(u, tier, studio).Root);
                return;
            }
        }

        public static Texture2D[] Render(Mesh[] meshes)
        {
            Texture2D[] result = Blank(meshes.Length);
            Shoot(result, (i, studio) => Kit.Make("Icon", meshes[i], studio));
            return result;
        }

        static Texture2D[] Blank(int n)
        {
            var result = new Texture2D[n];
            for (int i = 0; i < n; i++) result[i] = new Texture2D(Size, Size, TextureFormat.RGBA32, true);
            return result;
        }

        static void Shoot(Texture2D[] into, Func<int, Transform, Transform> model)
        {
            Transform studio = Kit.Group("Icon studio", null, new Vector3(0, -3000, 0));
            var camera = Kit.Group("Icon camera", studio).gameObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.fieldOfView = 20;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 30;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            Light(new Vector3(-3, 4, -4), new Color(1, 0.9f, 0.78f), 42);
            Light(new Vector3(4, 1, -3), new Color(0.6f, 0.78f, 1), 20);
            Light(new Vector3(1, 3, 4), Color.white, 30);
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            for (int i = 0; i < into.Length; i++)
            {
                Transform shot = model(i, studio);
                var b = new Bounds();
                foreach (MeshRenderer r in shot.GetComponentsInChildren<MeshRenderer>())
                    if (b.size == Vector3.zero) b = r.bounds; else b.Encapsulate(r.bounds);
                camera.transform.localRotation = R(20, -28, 0);
                camera.transform.position = b.center + camera.transform.rotation * Vector3.back * b.extents.magnitude * 5f;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                into[i].ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                into[i].Apply();
                RenderTexture.active = null;
                // Destroy waits until the end of the frame, and the next icon is rendered before that.
                shot.gameObject.SetActive(false);
            }
            target.Release();
            Object.Destroy(target);
            Object.Destroy(studio.gameObject);
            studio.gameObject.SetActive(false);

            void Light(Vector3 at, Color colour, float intensity)
            {
                var l = Kit.Group("Icon light", studio, at).gameObject.AddComponent<Light>();
                l.range = 30;
                l.color = colour;
                l.intensity = intensity;
            }
        }

        /// <summary>The plain equipment of the first levels, about 1 unit in size.</summary>
        public static void Goods(MeshBuilder m, Upgrade u)
        {
            switch (u)
            {
                case Upgrade.Speed: Boots(m); break;
                case Upgrade.Density: Gloves(m); break;
                case Upgrade.Cold: Thermos(m); break;
                case Upgrade.Yield: Calculator(m); break;
                case Upgrade.Magnet: Grabber(m); break;
                case Upgrade.StartSize: BoxedSnowball(m); break;
                case Upgrade.Gnomes: GnomeHat(m); break;
                case Upgrade.Stamina: Espresso(m); break;
                case Upgrade.Rolling: StickySnow(m); break;
                case Upgrade.FireSafety: Extinguisher(m); break;
                case Upgrade.Steering: SteeringWheel(m); break;
                case Upgrade.ShuttleCard: Card(m); break;
                case Upgrade.PettyCash: CashBox(m); break;
                case Upgrade.JustInTime: Clock(m); break;
                case Upgrade.Zoning: Stamp(m); break;
                case Upgrade.Fertiliser: WateringCan(m); break;
                default: Clipboard(m); break;
            }
        }

        static void StickySnow(MeshBuilder m)
        {
            m.Ball(V(0, 0.42f, 0), 0.36f, Paint.Snow().Scaled(2), 5, 0.05f, 3);
            m.At(V(0.17f, 0.52f, -0.27f), R(-12, -30, 14));
            m.Lathe(default, new[] { P(0.1f, 0), P(0.17f, 0), P(0.175f, 0.015f), P(0.175f, 0.085f), P(0.17f, 0.1f), P(0.1f, 0.1f), P(0.1f, 0) }, Paint.Plain(0xD9B45B, 0.7f), 40, R(-90, 0, 0));
            m.Lathe(V(0, 0, -0.002f), new[] { P(0.085f, 0), P(0.1f, 0), P(0.1f, 0.104f), P(0.085f, 0.104f), P(0.085f, 0) }, Paint.Plain(0xB98B5A), 40, R(-90, 0, 0));
            m.At();
            m.Tube(new[] { V(0.02f, 0.63f, -0.33f), V(-0.15f, 0.62f, -0.34f), V(-0.28f, 0.52f, -0.27f), V(-0.36f, 0.38f, -0.12f) }, 0.035f, 0.035f, Paint.Plain(0xD9B45B, 0.7f), 8);
        }

        static void Extinguisher(MeshBuilder m)
        {
            Paint red = Paint.Enamel(0xC22F38), black = Paint.Plain(0x2A2D36, 0.4f), steel = Paint.Steel(0xB9C0CC);
            m.Lathe(default, new[] { P(0, 0.02f), P(0.17f, 0.02f), P(0.2f, 0.05f), P(0.2f, 0.62f), P(0.17f, 0.73f), P(0.07f, 0.79f), P(0.06f, 0.84f) }, red, 36);
            m.Lathe(V(0, 0.25f, 0), new[] { P(0.201f, 0), P(0.206f, 0.01f), P(0.206f, 0.24f), P(0.201f, 0.25f) }, Paint.Plain(0xF1E9D6, 0.6f), 36);
            m.Cylinder(V(0, 0.83f, 0), 0.05f, 0.05f, 0.07f, steel, 16).Cylinder(V(0, 0.86f, -0.05f), 0.035f, 0.035f, 0.02f, Paint.Plain(0xF7F4EA), 16, R(-90, 0, 0));
            m.Tube(new[] { V(0.02f, 0.9f, 0), V(-0.1f, 0.94f, 0), V(-0.2f, 0.91f, 0) }, 0.02f, 0.016f, black, 8).Tube(new[] { V(0.02f, 0.93f, 0), V(-0.09f, 1.02f, 0), V(-0.19f, 1.02f, 0) }, 0.02f, 0.016f, red, 8);
            m.Tube(new[] { V(0.05f, 0.88f, 0), V(0.2f, 0.92f, 0), V(0.3f, 0.78f, 0), V(0.29f, 0.5f, -0.02f), V(0.27f, 0.34f, -0.03f) }, 0.022f, 0.022f, black, 10);
            m.Lathe(V(0.27f, 0.34f, -0.03f), new[] { P(0.055f, -0.19f), P(0.07f, -0.2f), P(0.035f, -0.05f), P(0.025f, 0), P(0.018f, -0.05f), P(0.055f, -0.19f) }, black, 16);
        }

        static void SteeringWheel(MeshBuilder m)
        {
            m.At(V(0, 0.4f, 0), R(-62, 0, 0));
            Paint wood = Paint.Wood(0x6A4630), steel = Paint.Steel(0xC9CFD9);
            var rim = new Vector3[25];
            for (int i = 0; i < 25; i++) rim[i] = R(0, i * 15, 0) * V(0, 0, 0.38f);
            m.Tube(rim, 0.045f, 0.045f, wood, 14, 2);
            for (int i = 0; i < 3; i++) m.Tube(new[] { V(0, -0.04f, 0), R(0, 60 + i * 120, 0) * V(0, -0.02f, 0.2f), R(0, 60 + i * 120, 0) * V(0, 0, 0.36f) }, 0.026f, 0.02f, steel, 10);
            m.Lathe(V(0, -0.06f, 0), new[] { P(0.05f, -0.2f), P(0.05f, 0), P(0.11f, 0.02f), P(0.11f, 0.06f), P(0.07f, 0.09f), P(0, 0.095f) }, Paint.Enamel(0x1E6B66), 28);
        }

        static void Card(MeshBuilder m)
        {
            m.At(V(0, 0.4f, 0), R(6, 0, -12));
            m.Box(default, V(0.92f, 0.58f, 0.02f), Paint.Plain(0x1E6B66, 0.7f), 0.009f);
            m.Box(V(0, 0.2f, -0.011f), V(0.92f, 0.1f, 0.004f), Paint.Plain(0xE9A63B, 0.6f), 0.001f);
            for (int i = 0; i < 10; i++)
            {
                Vector3 at = V(-0.32f + i % 5 * 0.16f, i < 5 ? 0.03f : -0.15f, -0.014f);
                m.Cylinder(at, 0.058f, 0.058f, 0.008f, Paint.Plain(0xF1E9D6, 0.5f), 20, R(-90, 0, 0));
                if (i < 7) m.Slab(at + V(0, 0, -0.012f), Models.Star5(0.045f, 0.02f), 0.006f, Paint.Plain(0xC22F38, 0.5f), 0.001f);
            }
        }

        static void CashBox(MeshBuilder m)
        {
            Paint box = Paint.Enamel(0x2A4B7A);
            m.Box(V(0, 0.18f, 0), V(0.72f, 0.34f, 0.48f), box, 0.03f);
            m.Box(V(0, 0.42f, 0.24f), V(0.72f, 0.06f, 0.48f), box, 0.03f, R(-72, 0, 0));
            m.Cylinder(V(0, 0.22f, -0.24f), 0.045f, 0.045f, 0.02f, Paint.Steel(0xE0B050), 20, R(-90, 0, 0));
            for (int i = 0; i < 16; i++) m.Cylinder(V(-0.24f + i % 4 * 0.16f + i % 3 * 0.02f, 0.34f + i / 8 * 0.03f, -0.13f + i / 4 % 2 * 0.17f), 0.085f, 0.085f, 0.025f, Paint.Steel(0xE0B050), 24, R(i * 7 % 24 - 12, 0, i * 13 % 30 - 15));
            for (int i = 0; i < 2; i++) m.Box(V(0.14f - i * 0.3f, 0.45f, 0.06f), V(0.24f, 0.2f, 0.012f), Paint.Plain(0x7FB08A, 0.2f), 0.002f, R(-20, i * 24 - 10, 8 - i * 20));
        }

        static void Clock(MeshBuilder m)
        {
            Paint red = Paint.Enamel(0xC22F38), steel = Paint.Steel(0xC9CFD9), ink = Paint.Plain(0x23252C, 0.5f);
            m.Lathe(V(0, 0.42f, 0.1f), new[] { P(0, 0), P(0.3f, 0), P(0.36f, 0.04f), P(0.36f, 0.2f), P(0.33f, 0.23f), P(0.31f, 0.2f) }, red, 44, R(-90, 0, 0));
            m.Cylinder(V(0, 0.42f, -0.06f), 0.315f, 0.315f, 0.03f, Paint.Plain(0xF7F4EA, 0.6f), 44, R(-90, 0, 0));
            for (int i = 0; i < 12; i++) m.Box(V(0, 0.42f, -0.093f) + R(0, 0, i * 30) * V(0, 0.26f, 0), V(0.018f, i % 3 == 0 ? 0.06f : 0.035f, 0.006f), ink, 0.001f, R(0, 0, i * 30));
            m.Box(V(0.045f, 0.47f, -0.1f), V(0.028f, 0.16f, 0.01f), ink, 0.002f, R(0, 0, -42)).Box(V(-0.03f, 0.52f, -0.105f), V(0.02f, 0.23f, 0.01f), ink, 0.002f, R(0, 0, 14)).Ball(V(0, 0.42f, -0.1f), 0.022f, red, 2);
            foreach (int s in new[] { -1, 1 })
            {
                m.Ball(V(s * 0.2f, 0.78f, 0), V(0.13f, 0.1f, 0.13f), steel, 3, 0, 1, R(0, 0, s * -30));
                m.Tube(new[] { V(s * 0.2f, 0.14f, 0), V(s * 0.29f, 0, 0) }, 0.035f, 0.025f, steel, 10, 1);
            }
            m.Tube(new[] { V(-0.09f, 0.86f, 0), V(0, 0.95f, 0), V(0.09f, 0.86f, 0) }, 0.02f, 0.02f, steel, 8).Cylinder(V(0, 0.77f, 0), 0.015f, 0.015f, 0.08f, steel, 8).Ball(V(0, 0.86f, 0), 0.04f, steel, 2);
        }

        static void Stamp(MeshBuilder m)
        {
            m.Box(V(0.02f, 0.012f, -0.02f), V(0.95f, 0.02f, 0.72f), Paint.Plain(0xF7F4EA, 0.2f), 0.004f, R(0, 14, 0));
            m.Box(V(-0.17f, 0.026f, -0.17f), V(0.4f, 0.006f, 0.16f), Paint.Plain(0xC22F38, 0.3f), 0.001f, R(0, 26, 0)).Box(V(-0.17f, 0.029f, -0.17f), V(0.35f, 0.006f, 0.11f), Paint.Plain(0xF7F4EA, 0.2f), 0.001f, R(0, 26, 0));
            m.At(V(0.15f, 0.06f, 0.08f), R(0, 26, -16));
            m.Box(V(0, 0.05f, 0), V(0.42f, 0.1f, 0.2f), Paint.Wood(0x6A4630), 0.02f).Box(V(0, -0.015f, 0), V(0.4f, 0.03f, 0.18f), Paint.Plain(0xC22F38, 0.2f), 0.004f);
            m.Lathe(V(0, 0.1f, 0), new[] { P(0.07f, 0), P(0.045f, 0.06f), P(0.04f, 0.2f), P(0.075f, 0.3f), P(0.09f, 0.38f), P(0.06f, 0.45f), P(0, 0.47f) }, Paint.Plain(0x2A2D36, 0.7f), 28);
        }

        static void WateringCan(MeshBuilder m)
        {
            Paint green = Paint.Enamel(0x2E7D4F), brass = Paint.Steel(0xC98A3A);
            m.Cylinder(V(0.08f, 0.3f, 0), 0.27f, 0.25f, 0.5f, green, 28);
            m.Tube(new[] { V(-0.12f, 0.2f, 0), V(-0.34f, 0.42f, 0), V(-0.48f, 0.62f, 0) }, 0.06f, 0.04f, green, 10);
            m.Cylinder(V(-0.51f, 0.66f, 0), 0.05f, 0.1f, 0.08f, brass, 16, R(0, 0, 38));
            m.Tube(new[] { V(-0.08f, 0.54f, 0), V(0.04f, 0.76f, 0), V(0.24f, 0.74f, 0), V(0.34f, 0.5f, 0) }, 0.035f, 0.035f, brass, 8);
        }

        static void Clipboard(MeshBuilder m)
        {
            m.At(V(0, 0.46f, 0), R(-12, 14, 4));
            m.Box(default, V(0.66f, 0.92f, 0.03f), Paint.Wood(0x8A5E3F), 0.012f);
            m.Box(V(0, -0.03f, -0.02f), V(0.58f, 0.8f, 0.012f), Paint.Plain(0xF7F4EA, 0.2f), 0.002f);
            m.Box(V(0, 0.41f, -0.035f), V(0.24f, 0.09f, 0.04f), Paint.Steel(0xC9CFD9), 0.015f).Cylinder(V(-0.06f, 0.46f, -0.035f), 0.02f, 0.02f, 0.12f, Paint.Steel(0xC9CFD9), 12, R(0, 0, -90));
            for (int i = 0; i < 5; i++)
            {
                float y = 0.24f - i * 0.125f;
                m.Box(V(0.06f, y, -0.028f), V(0.34f - i % 3 * 0.06f, 0.025f, 0.004f), Paint.Plain(0x4A5063), 0).Box(V(-0.2f, y, -0.028f), V(0.07f, 0.07f, 0.004f), Paint.Plain(0x1E6B4A), 0.002f);
                // Nobody has ticked the last two: rest and pay.
                if (i < 3) m.Tube(new[] { V(-0.225f, y, -0.036f), V(-0.205f, y - 0.022f, -0.036f), V(-0.16f, y + 0.04f, -0.036f) }, 0.009f, 0.009f, Paint.Plain(0xF7F4EA, 0.4f), 6, 1);
            }
            m.Tube(new[] { V(0.36f, 0.3f, -0.03f), V(0.39f, -0.12f, -0.05f) }, 0.022f, 0.022f, Paint.Plain(0xE9A63B, 0.5f), 10, 1).Lathe(V(0.39f, -0.12f, -0.05f), new[] { P(0, -0.06f), P(0.022f, 0) }, Paint.Plain(0xE8C9A0), 10);
        }

        static void Boots(MeshBuilder m)
        {
            Paint leather = Paint.Plain(0xC98A3C, 0.45f), rubber = Paint.Plain(0x2A2D36, 0.3f), lace = Paint.Plain(0xF1E9D6);
            foreach (int s in new[] { -1, 1 })
            {
                m.At(V(s * 0.2f, 0, s * 0.06f), R(0, s * 7, 0));
                m.Box(V(0, 0.05f, -0.06f), V(0.3f, 0.1f, 0.68f), rubber, 0.045f);
                for (int i = 0; i < 5; i++) m.Box(V(0, 0.015f, 0.2f - i * 0.13f), V(0.31f, 0.05f, 0.05f), rubber, 0.012f);
                m.Ball(V(0, 0.15f, -0.22f), V(0.14f, 0.13f, 0.2f), leather, 3);
                m.Lathe(V(0, 0.08f, 0.12f), new[] { P(0.13f, 0), P(0.15f, 0.08f), P(0.14f, 0.3f), P(0.155f, 0.48f), P(0.17f, 0.5f), P(0.175f, 0.56f), P(0.15f, 0.58f), P(0.13f, 0.5f) }, leather, 24);
                m.Lathe(V(0, 0.56f, 0.12f), new[] { P(0.15f, 0), P(0.19f, 0.03f), P(0.19f, 0.08f), P(0.15f, 0.11f), P(0.12f, 0.08f) }, Paint.Wool(0xEDE4D2), 24);
                for (int i = 0; i < 5; i++)
                {
                    float y = 0.24f + i * 0.072f, z = -0.07f + i * 0.021f;
                    m.Tube(new[] { V(-0.07f, y, z), V(0, y + 0.025f, z - 0.03f), V(0.07f, y, z) }, 0.012f, 0.012f, lace, 6);
                }
                m.Tube(new[] { V(0, 0.55f, -0.04f), V(0.08f, 0.6f, -0.08f), V(0.1f, 0.5f, -0.09f), V(0, 0.55f, -0.04f), V(-0.08f, 0.6f, -0.08f), V(-0.1f, 0.5f, -0.09f), V(0, 0.55f, -0.04f) }, 0.011f, 0.011f, lace, 6);
            }
        }

        static void Gloves(MeshBuilder m)
        {
            foreach (int s in new[] { -1, 1 })
            {
                m.At(V(s * 0.25f, 0.05f, s * 0.04f), R(0, 0, s * -9));
                Paint cloth = Paint.Wool(0xB3262E), palm = Paint.Plain(0xE9A63B, 0.4f);
                m.Ball(V(0, 0.36f, 0), V(0.19f, 0.2f, 0.1f), cloth, 3).Ball(V(0, 0.36f, -0.035f), V(0.16f, 0.17f, 0.08f), palm, 3);
                for (int f = 0; f < 4; f++)
                {
                    float x = -0.135f + f * 0.09f, h = 0.22f - Mathf.Abs(f - 1.4f) * 0.035f;
                    m.Tube(new[] { V(x, 0.46f, 0), V(x * 1.1f, 0.5f + h * 0.6f, -0.01f), V(x * 1.14f, 0.5f + h, -0.03f) }, 0.05f, 0.043f, cloth, 14);
                    m.Tube(new[] { V(x * 1.05f, 0.5f, -0.02f), V(x * 1.14f, 0.5f + h * 0.95f, -0.045f) }, 0.036f, 0.032f, palm, 10, 3);
                }
                m.Tube(new[] { V(s * -0.13f, 0.27f, 0), V(s * -0.24f, 0.36f, -0.02f), V(s * -0.28f, 0.48f, -0.04f) }, 0.062f, 0.05f, cloth, 14);
                m.Lathe(V(0, 0, 0), new[] { P(0.14f, 0), P(0.17f, 0.01f), P(0.175f, 0.04f), P(0.15f, 0.06f), P(0.165f, 0.09f), P(0.145f, 0.12f), P(0.16f, 0.15f), P(0.14f, 0.18f), P(0.15f, 0.26f) }, Paint.Wool(0x2A3A63), 24);
            }
        }

        static void Thermos(MeshBuilder m)
        {
            Paint steel = Paint.Steel(0xB9C0CC), body = Paint.Enamel(0x1E6B66);
            m.Lathe(V(0, 0, 0), new[] { P(0, 0), P(0.19f, 0), P(0.21f, 0.02f), P(0.21f, 0.08f), P(0.2f, 0.09f) }, steel, 32);
            m.Lathe(V(0, 0.09f, 0), new[] { P(0.2f, 0), P(0.205f, 0.02f), P(0.205f, 0.5f), P(0.2f, 0.56f), P(0.15f, 0.65f), P(0.14f, 0.7f) }, body, 32);
            m.Lathe(V(0, 0.77f, 0), new[] { P(0.145f, 0), P(0.17f, 0.01f), P(0.175f, 0.03f), P(0.16f, 0.23f), P(0.14f, 0.26f), P(0, 0.265f) }, steel, 32);
            m.Lathe(V(0, 0.3f, 0), new[] { P(0.206f, 0), P(0.209f, 0.01f), P(0.209f, 0.2f), P(0.206f, 0.21f) }, Paint.Plain(0xF1E9D6), 32);
            m.Tube(new[] { V(0.2f, 0.6f, 0), V(0.34f, 0.58f, 0), V(0.36f, 0.4f, 0), V(0.32f, 0.24f, 0), V(0.2f, 0.2f, 0) }, 0.028f, 0.028f, Paint.Plain(0x2A2D36, 0.4f), 12);
            for (int i = 0; i < 3; i++) m.Box(V(0, 0.4f, -0.209f), V(0.17f, 0.022f, 0.01f), Paint.Plain(0x3F8FD6), 0.002f, R(0, 0, i * 60));
        }

        static void Calculator(MeshBuilder m)
        {
            m.At(default, R(-24, 0, 0));
            m.Box(V(0, 0.45f, 0), V(0.62f, 0.9f, 0.12f), Paint.Plain(0xE7D9B8, 0.45f), 0.05f);
            m.Box(V(0, 0.74f, -0.055f), V(0.5f, 0.18f, 0.04f), Paint.Plain(0x2A2D36, 0.7f), 0.015f);
            for (int i = 0; i < 4; i++) m.Box(V(0.17f - i * 0.1f, 0.74f, -0.076f), V(0.06f, 0.1f, 0.006f), Paint.Light(0x7DF0A8, 1.6f), 0.002f);
            for (int y = 0; y < 4; y++)
                for (int x = 0; x < 4; x++)
                    m.Box(V(-0.19f + x * 0.127f, 0.12f + y * 0.127f, -0.07f), V(0.1f, 0.1f, 0.06f), Paint.Plain(x == 3 ? y == 0 ? 0xB3262E : 0xD9772B : 0x4A5063, 0.5f), 0.02f);
            m.Tube(new[] { V(-0.25f, 0.88f, 0.02f), V(-0.24f, 1.02f, 0.05f), V(-0.1f, 1.13f, -0.02f), V(0.06f, 1.2f, 0.06f) }, 0.004f, 0.004f, Paint.Plain(0xF7F4EA), 4);
            m.Box(V(0, 0.99f, 0.05f), V(0.4f, 0.26f, 0.006f), Paint.Plain(0xF7F4EA, 0.1f), 0, R(-14, 0, 0));
            for (int i = 0; i < 3; i++) m.Box(V(-0.03f, 0.96f + i * 0.05f, 0.038f + i * 0.012f), V(0.26f - i * 0.05f, 0.012f, 0.006f), Paint.Plain(0xB3262E), 0, R(-14, 0, 0));
        }

        static void Grabber(MeshBuilder m)
        {
            m.At(V(0, 0.1f, 0), R(0, 0, -38));
            Paint red = Paint.Enamel(0xB3262E), steel = Paint.Steel(0xB9C0CC);
            m.Cylinder(V(0, 0.05f, 0), 0.05f, 0.05f, 0.4f, red, 18).Cylinder(V(0, 0.43f, 0), 0.037f, 0.037f, 0.32f, steel, 18).Cylinder(V(0, 0.73f, 0), 0.026f, 0.026f, 0.2f, steel, 18);
            m.Tube(new[] { V(0, 0.1f, 0), V(0.02f, -0.05f, 0), V(0.05f, -0.2f, 0) }, 0.062f, 0.055f, Paint.Plain(0x2A2D36, 0.3f), 14);
            m.Tube(new[] { V(0.05f, 0.06f, 0), V(0.17f, 0, 0), V(0.18f, -0.12f, 0) }, 0.02f, 0.016f, steel, 10);
            m.Ball(V(0, 0.95f, 0), 0.062f, red, 3);
            for (int i = 0; i < 3; i++)
            {
                Quaternion q = R(0, i * 120 + 30, 0);
                m.Tube(new[] { V(0, 0.96f, 0), V(0, 1, 0) + q * V(0, 0, 0.13f), V(0, 1.13f, 0) + q * V(0, 0, 0.16f), V(0, 1.25f, 0) + q * V(0, 0, 0.06f) }, 0.028f, 0.018f, steel, 10);
                m.Ball(V(0, 1.25f, 0) + q * V(0, 0, 0.06f), 0.034f, Paint.Plain(0xE9A63B, 0.3f), 2);
            }
        }

        static void BoxedSnowball(MeshBuilder m)
        {
            Paint card = Paint.Plain(0xB98B5A, 0.15f);
            m.Box(V(0, 0.03f, 0), V(0.8f, 0.04f, 0.8f), card, 0.008f);
            foreach (int s in new[] { -1, 1 })
            {
                m.Box(V(s * 0.39f, 0.2f, 0), V(0.03f, 0.36f, 0.8f), card, 0.008f).Box(V(0, 0.2f, s * 0.39f), V(0.8f, 0.36f, 0.03f), card, 0.008f);
                m.Box(V(s * 0.52f, 0.34f, 0), V(0.3f, 0.025f, 0.78f), card, 0.008f, R(0, 0, s * -32));
            }
            m.Box(V(0, 0.2f, -0.408f), V(0.5f, 0.14f, 0.01f), Paint.Plain(0xB3262E, 0.4f), 0.002f);
            m.Ball(V(0, 0.42f, 0), 0.35f, Paint.Snow().Scaled(2), 5, 0.05f, 3);
        }

        static void GnomeHat(MeshBuilder m)
        {
            m.Ball(V(0, 0.32f, -0.02f), V(0.27f, 0.25f, 0.24f), Paint.Plain(0xE8B08C, 0.35f), 4);
            m.Ball(V(0, 0.33f, -0.27f), V(0.085f, 0.08f, 0.08f), Paint.Plain(0xE08F72, 0.4f), 3);
            for (int i = -3; i <= 3; i++)
                m.Tube(new[] { V(i * 0.075f, 0.28f, -0.17f), V(i * 0.085f, 0.1f, -0.25f), V(i * 0.045f, -0.1f + Mathf.Abs(i) * 0.05f, -0.21f) }, 0.085f, 0.03f, Paint.Wool(0xF1ECE2), 12);
            foreach (int s in new[] { -1, 1 }) m.Ball(V(s * 0.1f, 0.43f, -0.225f), V(0.024f, 0.032f, 0.02f), Paint.Plain(0x23252C, 0.9f), 2);
            m.Lathe(V(0, 0.46f, 0), new[] { P(0.24f, -0.01f), P(0.31f, 0), P(0.32f, 0.05f), P(0.29f, 0.09f), P(0.24f, 0.08f) }, Paint.Plaid(0xF1E4D0), 28);
            m.Tube(new[] { V(0, 0.5f, 0), V(0, 0.68f, 0.01f), V(0.04f, 0.9f, 0.03f), V(0.2f, 1.02f, 0.02f), V(0.36f, 0.94f, -0.02f) }, 0.25f, 0.035f, Paint.Wool(0xB3262E), 22, 6);
            m.Ball(V(0.39f, 0.9f, -0.03f), 0.08f, Paint.Wool(0xF1ECE2), 3, 0.1f, 6);
        }

        static void Espresso(MeshBuilder m)
        {
            Paint china = Paint.Plain(0xF4EFE4, 0.8f);
            m.Lathe(default, new[] { P(0, 0.01f), P(0.2f, 0), P(0.38f, 0.04f), P(0.44f, 0.075f), P(0.43f, 0.09f), P(0.24f, 0.05f), P(0, 0.04f) }, china, 40);
            m.Lathe(V(0, 0.05f, 0), new[] { P(0.13f, 0), P(0.15f, 0.02f), P(0.22f, 0.12f), P(0.27f, 0.3f), P(0.285f, 0.4f), P(0.275f, 0.41f), P(0.26f, 0.39f), P(0.24f, 0.3f) }, china, 40);
            m.Lathe(V(0, 0.2f, 0), new[] { P(0.24f, 0.005f), P(0.264f, 0.075f), P(0.262f, 0.07f), P(0.238f, 0) }, Paint.Plain(0xB3262E, 0.7f), 40);
            m.Cylinder(V(0, 0.36f, 0), 0.25f, 0.255f, 0.05f, Paint.Plain(0x3A1F12, 0.85f), 40, null, 0);
            m.Lathe(V(0, 0.411f, 0), new[] { P(0.254f, 0.002f), P(0.19f, 0) }, Paint.Plain(0xB57A3E, 0.5f), 40);
            m.Tube(new[] { V(0.25f, 0.38f, 0), V(0.4f, 0.38f, 0), V(0.4f, 0.2f, 0), V(0.23f, 0.17f, 0) }, 0.03f, 0.026f, china, 12);
            for (int i = 0; i < 3; i++) m.Tube(new[] { V(-0.1f + i * 0.1f, 0.47f, 0), V(-0.06f + i * 0.1f, 0.6f, 0), V(-0.13f + i * 0.1f, 0.72f, 0), V(-0.08f + i * 0.1f, 0.85f - i % 2 * 0.06f, 0) }, 0.018f, 0.004f, Paint.Light(0xDDE6F2, 0.7f), 8);
            m.Tube(new[] { V(-0.36f, 0.1f, -0.2f), V(-0.12f, 0.11f, -0.32f), V(0.1f, 0.1f, -0.33f) }, 0.013f, 0.02f, Paint.Steel(0xC9CFD9), 8);
        }

        /// <summary>One model per ornament for the offer cards. Same order as the Ornament enum.</summary>
        public static Mesh Trinket(Ornament o)
        {
            var m = new MeshBuilder();
            Paint gold = Paint.Steel(0xE0B050), red = Paint.Plain(0xC22F38, 0.85f), white = Paint.Plain(0xF4EFE4, 0.6f);
            switch (o)
            {
                case Ornament.Bauble:
                    m.Ball(default, 0.4f, red, 5);
                    m.Lathe(default, new[] { P(0.392f, -0.09f), P(0.41f, -0.08f), P(0.42f, 0.08f), P(0.392f, 0.09f) }, gold, 48);
                    for (int i = 0; i < 12; i++) m.Ball(R(0, i * 30, 0) * V(0, 0, 0.42f), 0.035f, white, 2);
                    m.Cylinder(V(0, 0.38f, 0), 0.09f, 0.08f, 0.1f, gold, 20);
                    break;
                case Ornament.Tinsel:
                    var turn = new Vector3[25];
                    for (int i = 0; i < 25; i++) turn[i] = R(0, i * 45, 0) * V(0, i * 0.035f - 0.42f, 0.36f - i * 0.011f);
                    m.Tube(turn, 0.03f, 0.02f, gold, 6, 3);
                    for (int i = 0; i < 300; i++)
                    {
                        float t = i / 300f * 24;
                        int k = Mathf.Min(23, (int)t);
                        Vector3 at = Vector3.Lerp(turn[k], turn[k + 1], t - k), way = R(i * 77, i * 137, 0) * Vector3.up * 0.1f;
                        m.Tube(new[] { at, at + way }, 0.01f, 0.003f, i % 3 == 0 ? red : gold, 4, 1);
                    }
                    break;
                case Ornament.CandyCane:
                    for (int i = 0; i < 22; i++)
                    {
                        float a = i / 21f, b = (i + 1) / 21f;
                        m.Tube(new[] { Cane(a), Cane((a + b) / 2), Cane(b) }, 0.085f, 0.085f, i % 2 == 0 ? red : white, 18, 3);
                    }
                    m.Ball(V(-0.15f, -0.06f, -0.09f), 0.07f, Paint.Plain(0x1E6B4A, 0.6f), 3);
                    foreach (int s in new[] { -1, 1 }) m.Ball(V(-0.15f + s * 0.13f, -0.05f, -0.09f), V(0.12f, 0.075f, 0.04f), Paint.Plain(0x1E6B4A, 0.6f), 3, 0, 1, R(0, 0, s * 20));
                    break;
                case Ornament.Bell:
                    m.Lathe(V(0, -0.35f, 0), new[] { P(0.36f, 0.03f), P(0.44f, 0), P(0.46f, 0.03f), P(0.38f, 0.12f), P(0.31f, 0.3f), P(0.28f, 0.5f), P(0.18f, 0.65f), P(0, 0.7f) }, gold, 48);
                    m.Ball(V(0, -0.36f, 0), 0.1f, Paint.Steel(0x8A6A32), 3);
                    m.Tube(new[] { V(-0.07f, 0.34f, 0), V(-0.05f, 0.47f, 0), V(0.05f, 0.47f, 0), V(0.07f, 0.34f, 0) }, 0.025f, 0.025f, gold, 10);
                    foreach (int s in new[] { -1, 1 }) m.Ball(V(s * 0.17f, 0.36f, -0.08f), V(0.17f, 0.09f, 0.05f), red, 3, 0, 1, R(0, 0, s * 25));
                    break;
                case Ornament.Icicle:
                    foreach (Vector3 c in new[] { V(0, 0.85f, 0), V(-0.17f, 0.55f, 0.03f), V(0.17f, 0.62f, 0.02f) })
                        m.Lathe(V(c.x, 0.4f - c.y, c.z), new[] { P(0, 0), P(0.03f, c.y * 0.25f), P(0.055f, c.y * 0.5f), P(0.075f, c.y * 0.75f), P(0.11f, c.y) }, Paint.Ice(0xBFE2F5), 12);
                    m.Ball(V(0, 0.42f, 0), V(0.34f, 0.1f, 0.14f), Paint.Snow().Scaled(3), 3, 0.1f);
                    break;
                case Ornament.Gingerbread:
                    Paint dough = Paint.Plain(0xA9683A, 0.15f), icing = Paint.Plain(0xFBF6EA, 0.5f);
                    m.Ball(V(0, 0.27f, 0), V(0.2f, 0.19f, 0.07f), dough, 4).Ball(V(0, -0.05f, 0), V(0.19f, 0.24f, 0.075f), dough, 4);
                    foreach (int s in new[] { -1, 1 })
                    {
                        m.Tube(new[] { V(s * 0.12f, 0.06f, 0), V(s * 0.34f, 0.03f, 0) }, 0.08f, 0.075f, dough, 16, 2).Tube(new[] { V(s * 0.09f, -0.2f, 0), V(s * 0.15f, -0.42f, 0) }, 0.09f, 0.08f, dough, 16, 2);
                        m.Ball(V(s * 0.07f, 0.31f, -0.07f), 0.018f, icing, 2);
                        m.Tube(new[] { V(s * 0.36f, 0.09f, -0.055f), V(s * 0.33f, 0.03f, -0.08f), V(s * 0.36f, -0.03f, -0.055f) }, 0.01f, 0.01f, icing, 6).Tube(new[] { V(s * 0.08f, -0.42f, -0.06f), V(s * 0.15f, -0.4f, -0.085f), V(s * 0.21f, -0.42f, -0.06f) }, 0.01f, 0.01f, icing, 6);
                    }
                    m.Tube(new[] { V(-0.08f, 0.22f, -0.07f), V(0, 0.19f, -0.075f), V(0.08f, 0.22f, -0.07f) }, 0.01f, 0.01f, icing, 6);
                    m.Slab(V(0, 0.03f, -0.085f), new[] { P(-0.03f, 0.05f), P(0.03f, 0.05f), P(0.05f, -0.13f), P(0, -0.19f), P(-0.05f, -0.13f) }, 0.015f, red, 0.004f);
                    break;
                case Ornament.PaperFlake:
                    for (int i = 0; i < 6; i++)
                    {
                        Quaternion q = R(0, 0, i * 60);
                        m.Box(q * V(0, 0.22f, 0), V(0.05f, 0.46f, 0.03f), white, 0.01f, q);
                        foreach (int s in new[] { -1, 1 })
                        {
                            m.Box(q * V(s * 0.07f, 0.3f, 0), V(0.04f, 0.18f, 0.028f), white, 0.01f, q * R(0, 0, s * -48));
                            m.Box(q * V(s * 0.05f, 0.17f, 0), V(0.035f, 0.13f, 0.028f), white, 0.01f, q * R(0, 0, s * -48));
                        }
                        m.Ball(q * V(0, 0.46f, 0), 0.035f, Paint.Light(0xBFE2F5, 1.2f), 2);
                    }
                    break;
                default:
                    m.Cylinder(V(0, -0.22f, 0), 0.075f, 0.075f, 0.44f, white, 20);
                    m.Lathe(V(0, -0.06f, 0), new[] { P(0.08f, -0.06f), P(0.28f, -0.03f), P(0.3f, 0), P(0.27f, 0.01f), P(0.08f, -0.02f) }, gold, 28);
                    foreach (int s in new[] { -1, 1 })
                    {
                        m.Lathe(V(0, s * 0.28f, 0), new[] { P(0.055f, -0.02f), P(0.06f, 0.03f), P(0.03f, 0.12f), P(0, 0.2f) }, Paint.Light(0xFFB04A, 4), 14, s > 0 ? Quaternion.identity : R(180, 0, 0));
                        m.Tube(new[] { V(0.07f, s * 0.2f, -0.02f), V(0.085f, s * 0.08f, -0.03f) }, 0.022f, 0.03f, white, 8, 2);
                    }
                    break;
            }
            return m.Build(o.ToString());

            Vector3 Cane(float t)
            {
                t *= 1.5f;
                if (t < 0.9f) return V(-0.15f, -0.45f + t * 0.75f, 0);
                float a = (t - 0.9f) / 0.6f * 200 * Mathf.Deg2Rad;
                return V(-0.15f + 0.17f - Mathf.Cos(a) * 0.17f, 0.225f + Mathf.Sin(a) * 0.17f, 0);
            }
        }
    }
}
