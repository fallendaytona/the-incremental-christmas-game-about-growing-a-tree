#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>Started with "-demo effects folder". CHRISTMASTREE_SCENES picks scenes by name, separated by commas.</summary>
    public static class DemoEffects
    {
        static Camera second;

        public static IEnumerator Run(DebugTools t)
        {
            string only = Environment.GetEnvironmentVariable("CHRISTMASTREE_SCENES") ?? "";
            (string, Func<DebugTools, IEnumerator>)[] scenes =
            {
                ("small", Small), ("large", Large), ("blocked", Blocked), ("gift", Gift), ("giftbig", GiftBig), ("wall", Wall), ("ornament", Ornament),
                ("lamp", Lamp), ("replant", Replant), ("ending", Ending), ("tree", Tree), ("under", Under), ("load", Load), ("heat", Heat), ("make", Make), ("douse", Douse), ("bend", Bend), ("roof", Roof), ("cab", Cab), ("patch", Patch), ("logo", Logo)
            };
            t.App.Hud.Show("hud", false);
            foreach (var (name, scene) in scenes)
            {
                if (only != "" && Array.IndexOf(only.Split(','), name) < 0) continue;
                yield return scene(t);
                Release();
                Time.timeScale = 1;
            }
        }

        /// <summary>A second camera on top of the player's, which may follow something.</summary>
        static void Look(Vector3 from, Vector3 at, float fov = 50)
        {
            if (second == null)
            {
                second = new GameObject("Second camera").AddComponent<Camera>();
                second.depth = 10;
                second.farClipPlane = 1600;
                second.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            }
            second.fieldOfView = fov;
            second.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
        }

        static void Release() { if (second != null) UnityEngine.Object.DestroyImmediate(second.gameObject); }

        static GameState At(int ring, float x, float z, float diameter)
        {
            GameState s = DebugTools.RingState(ring);
            s.BallX = x; s.BallZ = z; s.BallDiameter = diameter;
            s.PlayerX = x; s.PlayerZ = z - diameter * 0.5f - 0.45f;
            return s;
        }

        /// <summary>Puts the ball just before the first thing of a tier, so that pushing along +Z meets it.</summary>
        static GameState Before(int ring, int tier, float diameter, float gap, int skip = 0)
        {
            GameState s = DebugTools.RingState(ring);
            Prop[] props;
            Brazier[] fires;
            Layout.Build(out props, out fires);
            foreach (Prop p in props)
                if (p.Tier == tier && p.Ring <= ring && skip-- == 0) return At(ring, p.X, p.Z - p.Size * 0.5f - diameter * 0.5f - gap, diameter);
            return s;
        }

        static IEnumerator Small(DebugTools t)
        {
            t.Load(At(0, 6, -20, 0.9f));
            t.Drive(20, 12, Vector2.up, true);
            yield return t.Film("small", 2.5f, 2);
            GameState s = Before(0, 3, 1.75f, 1.6f, 2);
            t.Load(s);
            t.Drive(0, 5, Vector2.up, true);
            Look(new Vector3(s.BallX + 4.2f, 1.5f, s.BallZ + 1.4f), new Vector3(s.BallX, 0.7f, s.BallZ + 2.4f));
            yield return t.Film("sled", 1.4f, 1);
        }

        static IEnumerator Large(DebugTools t)
        {
            GameState s = Before(3, 8, 15, 6, 1);
            t.Load(s);
            t.Drive(0, 6, Vector2.up, true);
            Look(new Vector3(s.BallX + 34, 9, s.BallZ + 6), new Vector3(s.BallX, 6, s.BallZ + 14));
            yield return t.Film("cottage", 2.6f, 2);
            Release();
            t.Load(Before(3, 7, 15, 6, 6));
            t.Drive(0, 14, Vector2.up, true);
            yield return t.Film("eyes", 2.4f, 2);
        }

        static IEnumerator Blocked(DebugTools t)
        {
            GameState s = Before(1, 5, 1.6f, 1.5f, 3);
            t.Load(s);
            t.Drive(0, 5, Vector2.up, true);
            Look(new Vector3(s.BallX + 4.5f, 1.6f, s.BallZ + 1), new Vector3(s.BallX, 1, s.BallZ + 2.6f));
            yield return t.Film("blocked", 1.6f, 1);
        }

        static IEnumerator Gift(DebugTools t)
        {
            GameState s = Before(0, 14, 1.6f, 0.5f);
            t.Load(s);
            // Something has to stick in the ball that flies off again.
            t.Drive(0, 14, Vector2.up, true);
            yield return new WaitForSeconds(0.6f);
            Game g = t.App.Game;
            g.S.BallX = 0; g.S.BallZ = -7; g.S.PlayerX = 0; g.S.PlayerZ = -8.2f;
            Look(new Vector3(-6, 2.6f, -7.5f), new Vector3(0, 1.3f, -2), 60);
            yield return t.Film("gift", 3.6f, 2);
            Release();
            t.Load(At(0, 0, -7, 1.3f));
            t.Drive(0, 14, Vector2.up, true);
            t.App.Rig.Cut();
            yield return t.Film("gifteyes", 3, 3);
        }

        static IEnumerator GiftBig(DebugTools t)
        {
            t.Load(At(3, 0, -20, 12));
            t.Drive(0, 8, Vector2.up, true);
            Look(new Vector3(26, 8, -26), new Vector3(0, 11, 0), 62);
            yield return t.Film("giftbig", 4, 3);
        }

        static GameState Near(int ring, float x, float z)
        {
            GameState near = At(ring, 0, -5, 2);
            near.Milestones = 0;
            while (Tuning.MilestoneOpensRing[near.Milestones] != ring) near.Milestones++;
            near.Upgrades[(int)Upgrade.Gnomes] = 1;
            near.Water = Tuning.WaterFor(Tuning.MilestoneHeights[near.Milestones] * 1.01);
            Array.Clear(near.Ornaments, 0, near.Ornaments.Length);
            for (int i = 0; i < near.Milestones; i++) near.Ornaments[i]++;
            near.BallX = x; near.BallZ = z;
            near.PlayerX = x; near.PlayerZ = z - 1.5f;
            return near;
        }

        static IEnumerator Choose(DebugTools t)
        {
            // The milestone also offers an ornament, which stops the game.
            yield return new WaitUntil(() => t.App.Game.S.Pending.Count > 0);
            while (t.App.Game.S.Pending.Count > 0)
            {
                yield return null;
                Button b = t.App.Hud.Get<Button>("offer-1");
                using (var e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
                yield return null;
            }
        }

        static IEnumerator Wall(DebugTools t)
        {
            GameState s = Near(1, 6, -21);
            t.Load(s);
            t.Drive(170, -2, Vector2.zero);
            // Give the view time to arrive.
            t.App.Rig.Cut();
            yield return Choose(t);
            yield return t.Film("wall", 5, 3);
            t.Load(Near(2, 6, -21));
            t.Drive(170, -2, Vector2.zero);
            // Give the view time to arrive.
            t.App.Rig.Cut();
            yield return Choose(t);
            Look(new Vector3(20, 13, -30), new Vector3(0, 0, -60), 60);
            yield return t.Film("wall2", 5.5f, 5);
        }

        static IEnumerator Ornament(DebugTools t)
        {
            t.Load(Near(1, 0, -5.5f));
            t.App.Game.S.PlayerX = 3; t.App.Game.S.PlayerZ = -7;
            t.Drive(-23, -10, Vector2.zero);
            yield return Choose(t);
            yield return t.Film("ornament", 3.4f, 2);
        }

        /// <summary>The foot of a lamp on the south avenue.</summary>
        static Vector3 Post()
        {
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
                if (r.name == "Lamp post" && r.transform.position.z < -30 && r.transform.position.z > -45) return r.transform.position;
            return Vector3.zero;
        }

        static IEnumerator Lamp(DebugTools t)
        {
            Vector3 foot = Post();
            GameState s = At(2, foot.x, foot.z - 9, 5.5f);
            t.Load(s);
            t.Drive(0, 4, Vector2.up, true);
            Look(foot + new Vector3(13, 3, -3), foot + new Vector3(0, 2.4f, 1.5f), 50);
            yield return t.Film("lamp", 2.6f, 2);
            t.Drive(90, 4, Vector2.up, true);
            Look(foot + new Vector3(7, 2, 4), foot + new Vector3(0, 1.8f, 2), 50);
            Time.timeScale = 4;
            yield return new WaitForSeconds(16.5f);
            Time.timeScale = 1;
            yield return t.Film("lampup", 3.4f, 4);
        }

        static IEnumerator Replant(DebugTools t)
        {
            GameState s = At(3, 0, -30, 3);
            t.Load(s);
            yield return new WaitForSeconds(0.5f);
            Plant(t);
            Look(new Vector3(38, 9, -34), new Vector3(0, 12, 6), 60);
            yield return t.Film("replant", 4.8f, 4);
            t.Load(At(3, 0, -30, 3));
            yield return new WaitForSeconds(0.2f);
            Release();
            t.Drive(0, -14, Vector2.zero);
            Plant(t);
            yield return t.Film("replanteyes", 5.5f, 5);
        }

        /// <summary>What the menu does.</summary>
        static void Plant(DebugTools t)
        {
            t.App.Game.Replant();
            t.App.World.Refresh();
            t.App.World.Ball.Snap(t.App.Game.S);
            t.App.Tree.Replanted();
            t.App.Walls.Replanted();
        }

        static IEnumerator Ending(DebugTools t)
        {
            GameState last = DebugTools.RingState(4);
            last.Water = Tuning.WaterFor(999.9999);
            last.Milestones = Tuning.MilestoneHeights.Length;
            last.BestDeposit = last.Water;
            t.Load(last);
            t.StartCoroutine(Fly(t.App.Rig));
            yield return t.Film("ending", 13.4f, 9);
        }

        /// <summary>Keeps the flight of the camera on film time; by itself it runs on the real clock.</summary>
        static IEnumerator Fly(CameraRig rig)
        {
            var clock = typeof(CameraRig).GetField("shotTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            for (float age = 0; age < 13; age += Time.deltaTime)
            {
                if (age > 0.1f) clock.SetValue(rig, age);
                yield return null;
            }
        }

        static IEnumerator Make(DebugTools t)
        {
            GameState s = At(1, 6, -14, 1);
            s.HasBall = false;
            t.Load(s);
            t.Drive(20, 30, Vector2.zero);
            t.App.Rig.Cut();
            yield return new WaitForSeconds(0.3f);
            t.Drive(20, 30, Vector2.zero, true);
            yield return t.Film("make", 1.7f, 2);
            s = At(1, 6, -14, 1);
            s.HasBall = false;
            t.Load(s);
            t.Drive(20, 30, Vector2.zero, true);
            Look(new Vector3(9, 1.2f, -14), new Vector3(6.3f, 0.3f, -13.6f), 40);
            yield return t.Film("side", 0.8f, 2);
            t.Drive(20, 30, Vector2.zero);
            yield return t.Film("crumble", 0.8f, 2);
        }

        static IEnumerator Douse(DebugTools t)
        {
            Prop[] props;
            Brazier[] fires;
            Layout.Build(out props, out fires);
            foreach (int i in new[] { 4, 5 })
            {
                GameState s = At(1, 0, -20, 2.6f);
                Brazier b = fires[i];
                b.MoveTo(s.PlaySeconds + 1.2f);
                s.BallX = b.X; s.BallZ = b.Z - 6.5f;
                s.PlayerX = b.X; s.PlayerZ = b.Z - 8.3f;
                t.Load(s);
                t.Drive(0, 5, Vector2.up, true);
                Look(new Vector3(b.X + 9, 3, b.Z - 4), new Vector3(b.X, 1.6f, b.Z - 0.5f), 55);
                yield return t.Film("douse" + i, 3, 2);
                t.Drive(0, 5, Vector2.zero);
                Time.timeScale = 6;
                yield return new WaitForSeconds(i == 4 ? 32.5f : 23);
                Time.timeScale = 1;
                Look(new Vector3(b.X - 7, 6, b.Z - 7), new Vector3(b.X, 1.2f, b.Z), 65);
                yield return t.Film("relight" + i, i == 4 ? 5.5f : 14, i == 4 ? 5 : 14);
            }
        }

        static IEnumerator Bend(DebugTools t)
        {
            Vector3 foot = Post();
            t.Load(At(2, foot.x + 0.35f, foot.z - 3, 1.1f));
            t.Drive(0, 4, Vector2.up, true);
            Look(foot + new Vector3(6, 2, -2), foot + new Vector3(0, 1.8f, 0), 50);
            yield return t.Film("bend", 3, 2);
        }

        /// <summary>The driver's view over balls full of things.</summary>
        static IEnumerator Cab(DebugTools t)
        {
            foreach (var (ring, size) in new[] { (2, 7f), (3, 16f), (4, 37f) })
            {
                GameState s = At(ring, Tuning.RingOuter[ring] * -0.35f, -Tuning.RingOuter[ring] * 0.55f, size);
                t.Load(s);
                t.Drive(0, 6, Vector2.up, true);
                yield return t.Film("cab" + size, 7, 15);
                Vector3 at = t.App.World.Ball.Centre;
                Look(at + new Vector3(size * 1.6f, size * 0.4f, size * 0.7f), at, 50);
                yield return t.Film("side" + size, 0.2f, 3);
                Release();
            }
        }

        static IEnumerator Roof(DebugTools t)
        {
            foreach (int tier in new[] { 7, 8 })
            {
                GameState s = Before(3, tier, 4.5f, 3, 2);
                t.Load(s);
                t.Drive(0, 5, Vector2.up, true);
                float size = Tuning.TierSize[tier];
                var house = new Vector3(s.BallX, 0, s.BallZ + 5.2f + size * 0.5f);
                Look(house + new Vector3(size * 1.5f, size * 0.7f, -size * 1.2f), house + Vector3.up * size * 0.35f, 55);
                yield return t.Film("roof" + tier, 3, 3);
            }
        }

        static IEnumerator Tree(DebugTools t)
        {
            double[] heights = { 0, 2.5, 6, 14, 40, 110, 320, 950 };
            foreach (double h in heights)
            {
                GameState s = DebugTools.RingState(4);
                s.Water = Tuning.WaterFor(h);
                s.Milestones = 0;
                s.BestDeposit = 0;
                s.BestHeight = h;
                // Gnomes would water a small tree through several milestones at once.
                s.Upgrades[(int)Upgrade.Gnomes] = 0;
                Array.Clear(s.Ornaments, 0, s.Ornaments.Length);
                while (s.Milestones < Tuning.MilestoneHeights.Length && Tuning.MilestoneHeights[s.Milestones] <= h) s.Ornaments[s.Milestones++ % 8]++;
                s.HasBall = false; s.PlayerX = 80;
                t.Load(s);
                t.Drive(0, 0, Vector2.zero);
                float top = TreeView.Shown(h);
                Look(new Vector3(-top * 0.35f, 1.4f + top * 0.12f, -2.5f - top * 1.05f), new Vector3(0, top * 0.48f, 0), 55);
                yield return new WaitForSeconds(0.4f);
                yield return t.Film("tree" + (int)h, 0.1f, 1);
                if (h != 14 && h != 320) continue;
                Look(new Vector3(2, 1.7f, -7 - top * 0.1f), new Vector3(0, 2 + top * 0.35f, 0), 65);
                yield return t.Film("close" + (int)h, 0.1f, 1);
            }
        }

        /// <summary>The tree on a square picture, for the game's logo: a darker night and brighter lights.</summary>
        static IEnumerator Logo(DebugTools t)
        {
            var volume = UnityEngine.Object.FindFirstObjectByType<UnityEngine.Rendering.Volume>().profile;
            volume.TryGet(out ColorAdjustments colour);
            volume.TryGet(out Bloom bloom);
            float exposure = colour.postExposure.value, strength = bloom.intensity.value, threshold = bloom.threshold.value;
            colour.postExposure.value = -0.45f;
            bloom.intensity.value = 2.6f;
            bloom.threshold.value = 0.8f;
            TreeView.BulbBoost = 2.4f;
            foreach (double h in new double[] { 110, 1000 })
            {
                GameState s = DebugTools.RingState(4);
                s.Water = Tuning.WaterFor(h);
                s.Milestones = 0;
                s.BestDeposit = 0;
                s.BestHeight = h;
                s.Won = h >= Tuning.StarHeight;
                s.Upgrades[(int)Upgrade.Gnomes] = 0;
                Array.Clear(s.Ornaments, 0, s.Ornaments.Length);
                while (s.Milestones < Tuning.MilestoneHeights.Length && Tuning.MilestoneHeights[s.Milestones] <= h) s.Ornaments[s.Milestones++ % 8]++;
                s.HasBall = false; s.PlayerX = 80;
                t.Load(s);
                t.Drive(0, 0, Vector2.zero);
                float top = TreeView.Shown(h);
                // Two warm lamps and a cold one from behind, to lift the tree off the night.
                var lamps = new GameObject("Logo lamps");
                foreach (var (at, tint) in new[] { (new Vector3(-0.35f, 0.25f, -0.35f), new Color(1, 0.62f, 0.3f)), (new Vector3(0.35f, 0.6f, -0.3f), new Color(1, 0.75f, 0.45f)), (new Vector3(0.3f, 0.75f, 0.35f), new Color(0.35f, 0.75f, 1)) })
                {
                    var lamp = new GameObject("Lamp").AddComponent<Light>();
                    lamp.transform.SetParent(lamps.transform);
                    lamp.transform.position = at * top;
                    lamp.color = tint;
                    lamp.range = top * 1.2f;
                    lamp.intensity = top * top * 0.12f;
                }
                // From low down, so the tree stands against the sky and the village stays small.
                foreach (var (view, from, at, fov) in new[] { ("low", new Vector3(-0.22f, 0.04f, -1.05f), 0.54f, 56f), ("mid", new Vector3(-0.3f, 0.3f, -1.5f), 0.52f, 42f) })
                {
                    Look(from * top + new Vector3(0, 1.2f, -2), new Vector3(0, top * at, 0), fov);
                    var picture = new RenderTexture(2048, 2048, 24);
                    second.targetTexture = picture;
                    yield return new WaitForSeconds(1);
                    yield return new WaitForEndOfFrame();
                    RenderTexture.active = picture;
                    var read = new Texture2D(2048, 2048, TextureFormat.RGB24, false);
                    read.ReadPixels(new Rect(0, 0, 2048, 2048), 0, 0);
                    RenderTexture.active = null;
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(Environment.GetEnvironmentVariable("LOGO_OUT"), view + (int)h + ".png"), read.EncodeToPNG());
                    second.targetTexture = null;
                    picture.Release();
                }
                UnityEngine.Object.Destroy(lamps);
            }
            colour.postExposure.value = exposure;
            bloom.intensity.value = strength;
            bloom.threshold.value = threshold;
            TreeView.BulbBoost = 1;
        }

        /// <summary>What the player sees beside the basin when looking up, from a young tree to the finished one.</summary>
        static IEnumerator Under(DebugTools t)
        {
            foreach (double h in new double[] { 7, 14, 40, 110, 320, 1000 })
            {
                GameState s = DebugTools.RingState(4);
                s.Water = Tuning.WaterFor(h);
                s.BestDeposit = 0;
                s.BestHeight = h;
                s.Won = h >= Tuning.StarHeight;
                s.Upgrades[(int)Upgrade.Gnomes] = 0;
                s.Milestones = 0;
                Array.Clear(s.Ornaments, 0, s.Ornaments.Length);
                while (s.Milestones < Tuning.MilestoneHeights.Length && Tuning.MilestoneHeights[s.Milestones] <= h) s.Ornaments[s.Milestones++ % 8]++;
                s.HasBall = false; s.PlayerX = 0; s.PlayerZ = -Tuning.BasinRadius - 0.45f;
                t.Load(s);
                float age = 0;
                t.App.Autopilot = () =>
                {
                    age += Time.deltaTime;
                    t.App.Player.Face(-35 + 22 * age, Mathf.Lerp(h < 20 ? -12 : -32, h < 20 ? -45 : -75, Kit.Smooth(age / 3.4f)));
                    return new App.Intent();
                };
                t.App.Rig.Cut();
                yield return new WaitForSeconds(0.4f);
                Count(t, h);
                yield return t.Film("under" + h.ToString("0000"), 3, 22);
                if (h != 110 && h != 320) continue;
                foreach (string find in new[] { "Nest", "Badge", "Ladder" })
                {
                    Transform thing = GameObject.Find(find).transform;
                    Vector3 way = thing.position;
                    way.y = 0;
                    t.App.Game.S.PlayerX = way.normalized.x * 4; t.App.Game.S.PlayerZ = way.normalized.z * 4;
                    yield return new WaitForSeconds(0.4f);
                    Look(way.normalized * 4 + Vector3.up * 1.65f, thing.TransformPoint(Vector3.down * 0.5f), h > 200 ? 25 : 45);
                    yield return new WaitForSeconds(0.2f);
                    yield return t.Film("under" + h.ToString("0000") + "-" + find, 0.1f, 5);
                }
                Look(new Vector3(-3, 2.2f, -4.5f), new Vector3(0, 0.7f, 0));
                yield return new WaitForSeconds(0.2f);
                yield return t.Film("under" + h.ToString("0000") + "-foot", 0.1f, 5);
                Release();
            }
        }

        /// <summary>Prints what the tree costs: triangles of every mesh in it, and all that is shown now.</summary>
        static void Count(DebugTools t, double h)
        {
            var parts = new System.Collections.Generic.SortedDictionary<string, int>();
            long all = 0;
            foreach (MeshFilter m in t.App.Tree.GetComponentsInChildren<MeshFilter>())
            {
                if (m.sharedMesh == null) continue;
                int n = (int)m.sharedMesh.GetIndexCount(0) / 3;
                all += n;
                parts[m.sharedMesh.name + " of " + n] = (parts.TryGetValue(m.sharedMesh.name + " of " + n, out int k) ? k : 0) + 1;
            }
            string list = "";
            foreach (var p in parts) list += ", " + p.Value + " x " + p.Key;
            Debug.Log("DEMO tree of " + h + " m: " + all + " triangles" + list);
        }

        static IEnumerator Load(DebugTools t)
        {
            t.Load(DebugTools.RingState(4));
            float turn = 0;
            t.App.Autopilot = () =>
            {
                turn += Time.deltaTime * 14;
                t.App.Player.Face(turn, 10);
                return new App.Intent { Move = new Vector2(Mathf.Sin(turn * Mathf.Deg2Rad), Mathf.Cos(turn * Mathf.Deg2Rad)), Push = true, Fast = true };
            };
            yield return t.Film("load", 12, 12);
        }

        /// <summary>Thawed ground, a snowman beside a fire, a jump out of a crouch, a look down while rolling and the machine's sticks.</summary>
        static IEnumerator Patch(DebugTools t)
        {
            Prop[] props;
            Brazier[] fires;
            Layout.Build(out props, out fires);
            // The snowman that stands nearest to a fire.
            int fire = 0, man = 0;
            float best = float.MaxValue;
            for (int f = 0; f < fires.Length; f++)
                for (int p = 0; p < props.Length; p++)
                {
                    float gap = new Vector2(props[p].X - fires[f].X, props[p].Z - fires[f].Z).magnitude - fires[f].Radius;
                    if (props[p].Tier == 5 && fires[f].Swing == 0 && gap < best) { best = gap; fire = f; man = p; }
                }
            GameState s = DebugTools.RingState(4);
            s.HasBall = false;
            s.PlayerX = fires[fire].X; s.PlayerZ = fires[fire].Z - fires[fire].Radius - 3;
            t.Load(s);
            t.Drive(0, 10, Vector2.zero);
            var at = new Vector3(fires[fire].X, 0, fires[fire].Z);
            var by = new Vector3(props[man].X, 0, props[man].Z);
            Look(at + new Vector3(0, fires[fire].Radius * 2, -fires[fire].Radius * 1.6f), at);
            yield return new WaitForSeconds(1);
            yield return t.Film("p-ground", 0.1f, 1);
            Look((at + by) * 0.5f + new Vector3(3, 3, -7), (at + by) * 0.5f + Vector3.up);
            yield return new WaitForSeconds(6);
            yield return t.Film("p-snowman", 0.1f, 1);
            // A patrolling fire, watched from one place: the opening travels and the paving stays.
            int cart = Array.FindIndex(fires, f => f.Swing > 0);
            var round = new Vector3(t.App.Game.Braziers[cart].X, 0, t.App.Game.Braziers[cart].Z);
            s = DebugTools.RingState(4);
            s.HasBall = false; s.PlayerX = round.x; s.PlayerZ = round.z - fires[cart].Radius - 6;
            t.Load(s);
            yield return new WaitForSeconds(0.5f);
            round = new Vector3(t.App.Game.Braziers[cart].X, 0, t.App.Game.Braziers[cart].Z);
            Look(round + new Vector3(0, fires[cart].Radius * 2.6f, -fires[cart].Radius * 0.6f), round);
            for (int i = 0; i < 3; i++) { yield return t.Film("p-cart" + i, 0.1f, 3); yield return new WaitForSeconds(0.8f); }
            // The same cart from higher up, after it has driven for a while.
            Look(round + new Vector3(0, fires[cart].Radius * 5, -fires[cart].Radius * 1.5f), round);
            foreach (int wait in new[] { 6, 14 }) { yield return new WaitForSeconds(wait); yield return t.Film("p-trail" + wait, 0.1f, 3); }
            // Low behind the cart, where its round patch lies over the trail.
            Vector3 head = new Vector3(t.App.Game.Braziers[cart].X, 0, t.App.Game.Braziers[cart].Z);
            Look(head + new Vector3(fires[cart].Radius * 0.9f, fires[cart].Radius * 0.9f, -fires[cart].Radius * 1.2f), head);
            yield return t.Film("p-seam", 0.1f, 1);
            Look(head + new Vector3(-fires[cart].Radius * 0.9f, fires[cart].Radius * 0.9f, fires[cart].Radius * 1.2f), head);
            yield return t.Film("p-seam-front", 0.1f, 1);
            Release();

            s = DebugTools.RingState(0);
            s.HasBall = false; s.PlayerX = 0; s.PlayerZ = -14;
            t.Load(s);
            foreach (int pitch in new[] { 10, 65 })
            {
                float age = 0;
                t.App.Autopilot = () =>
                {
                    float before = age;
                    age += Time.deltaTime;
                    t.App.Player.Face(180, pitch);
                    return new App.Intent { Crouch = true, Jump = before < 0.8f && age >= 0.8f };
                };
                yield return t.Film("p-hop" + pitch, 2f, 4);
            }
            s = At(0, 0, -14, 1.2f);
            t.Load(s);
            foreach (int pitch in new[] { 65, 85 })
            {
                // Looks down once and then leaves the head alone, as a mouse would: the limit has to bring it back up.
                bool looked = false;
                t.App.Autopilot = () =>
                {
                    if (!looked) t.App.Player.Face(0, pitch);
                    looked = true;
                    return new App.Intent { Move = Vector2.up * 0.5f, Push = true };
                };
                yield return new WaitForSeconds(1);
                yield return t.Film("p-roll" + pitch, 0.2f, 3);
            }
            s.HasBall = false;
            t.Load(s);
            t.App.Autopilot = () => { t.App.Player.Face(0, 75); return new App.Intent { Push = true }; };
            yield return t.Film("p-make", 2.4f, 12);

            s = At(0, 0, -24, 2);
            t.Load(s);
            t.Drive(0, 8, Vector2.up * 0.5f, true);
            yield return new WaitForSeconds(2);
            foreach (var look in new[] { (35, 45), (-35, 45), (0, 38) })
            {
                t.Drive(look.Item1, look.Item2, Vector2.up * 0.5f, true);
                yield return new WaitForSeconds(0.2f);
                yield return t.Film("p-cab" + look.Item1, 0.1f, 3);
            }
            Transform eye = t.App.Rig.Camera.transform;
            Vector3 front = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, front);
            t.Drive(0, 20, Vector2.zero, true);
            yield return new WaitForSeconds(0.6f);
            Look(eye.position + right * 2.2f - front * 0.2f, eye.position + front * 0.4f - Vector3.up * 0.7f);
            yield return t.Film("p-side", 0.1f, 3);
            Release();

            s = DebugTools.RingState(2);
            s.HasBall = false; s.Upgrades[(int)Upgrade.Gnomes] = 12;
            t.Load(s);
            t.Drive(0, 10, Vector2.zero);
            yield return new WaitForSeconds(8);
            Vector2 easel = t.App.Gnomes.EaselAt, way = t.App.Gnomes.EaselWay(new Vector2(1.4f, 2.4f));
            Look(new Vector3(easel.x + way.x, 2.1f, easel.y + way.y), new Vector3(easel.x, 1.1f, easel.y));
            while (t.App.Gnomes.Meeting % Gnomes.MeetingRound < 10.4f || t.App.Gnomes.Meeting % Gnomes.MeetingRound > 10.6f) yield return null;
            yield return t.Film("p-chart", 2.4f, 8);
            Release();

            // The paper screens in both themes.
            t.Load(DebugTools.RingState(2));
            t.App.Hud.Show("hud", true);
            foreach (bool dark in new[] { false, true })
            {
                string name = dark ? "p-dark-" : "p-light-";
                t.Load(DebugTools.RingState(2));
                t.App.Hud.Get<UnityEngine.UIElements.Toggle>("dark").value = dark;
                t.App.OpenSheet();
                yield return new WaitForSeconds(1);
                yield return t.Film(name + "sheet", 0.1f, 3);
                t.Press("sheet-close");
                yield return new WaitForSeconds(0.3f);
                t.App.ShowSettings(true);
                foreach (int page in new[] { 3, 1 })
                {
                    t.App.Settings.Open(page);
                    yield return new WaitForSeconds(0.6f);
                    yield return t.Film(name + "settings" + page, 0.1f, 3);
                }
                t.App.ShowSettings(false);
            }
            t.App.Hud.Show("hud", false);
        }

        static IEnumerator Heat(DebugTools t)
        {
            Prop[] props;
            Brazier[] fires;
            Layout.Build(out props, out fires);
            GameState s = At(1, fires[2].X, fires[2].Z - fires[2].Radius - 0.5f, 2.4f);
            t.Load(s);
            t.Drive(0, 5, Vector2.zero);
            Look(new Vector3(s.BallX + 4.5f, 2, s.BallZ - 3), new Vector3(s.BallX, 1.2f, s.BallZ));
            yield return t.Film("heat", 2, 6);
        }
    }
}
#endif
