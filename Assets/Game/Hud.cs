using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>All interface elements. It reads the game and reports clicks; App decides what happens.</summary>
    public class Hud
    {
        const int TagCount = 4;

        public event Action<Upgrade> BuyClicked;
        public event Action<int> OrnamentClicked;
        public event Action ReplantClicked;
        public event Action<Look, int> Worn;

        readonly VisualElement root;
        readonly Label cheer, income, height, goal, next, ball, payout, melting, memoTitle, memoText, hint, budget, sheetKey, fastKey, shuttleKey, percent;
        readonly VisualElement bar, stamina, prompt, promptFill;
        readonly Label promptText;
        readonly Label orderCaption, area, wallTag, sceneTitle, sceneLine;
        class Marker { public VisualElement Root, Arrow; public Label Text; }
        readonly Marker[] markers = new Marker[Tuning.MaxBalls];
        readonly Button replant;
        readonly HashSet<string> open = new HashSet<string>();
        readonly Texture2D[] ornamentIcons;
        readonly Button[] upgradeButtons = new Button[GameState.UpgradeCount];
        readonly Label[] upgradeNames = new Label[GameState.UpgradeCount], upgradeCosts = new Label[GameState.UpgradeCount], upgradeLevels = new Label[GameState.UpgradeCount], upgradeEffects = new Label[GameState.UpgradeCount];
        readonly Label[] tags = new Label[TagCount];
        readonly Queue<KeyValuePair<string, string>> memos = new Queue<KeyValuePair<string, string>>();
        float memoLeft, rolled;
        double shownCheer = -1;

        public Hud(VisualElement root, Texture2D[] upgradeIcons, Texture2D[] ornamentPictures)
        {
            this.root = root;
            ornamentIcons = ornamentPictures;
            cheer = Get<Label>("cheer"); income = Get<Label>("income"); height = Get<Label>("height"); goal = Get<Label>("goal");
            next = Get<Label>("next"); ball = Get<Label>("ball"); payout = Get<Label>("payout"); melting = Get<Label>("melting");
            memoTitle = Get<Label>("memo-title"); memoText = Get<Label>("memo-text"); hint = Get<Label>("hint");
            budget = Get<Label>("budget"); sheetKey = Get<Label>("sheet-key"); fastKey = Get<Label>("fast-key"); shuttleKey = Get<Label>("shuttle-key"); percent = Get<Label>("percent");
            bar = Get<VisualElement>("bar-fill"); stamina = Get<VisualElement>("stamina"); prompt = Get<VisualElement>("prompt"); promptFill = Get<VisualElement>("prompt-fill"); promptText = Get<Label>("prompt-text"); replant = Get<Button>("replant");
            Binds.Changed += ShowKeys;
            Language.Changed += ShowKeys;
            ShowKeys();
            sceneTitle = Get<Label>("scene-title"); sceneLine = Get<Label>("scene-line"); orderCaption = Get<Label>("order-caption"); area = Get<Label>("area");
            for (int i = 0; i < markers.Length; i++) markers[i] = NewMarker(Get<VisualElement>("markers"));
            wallTag = Add(Get<VisualElement>("tags"), "wall-tag", "");
            wallTag.style.display = DisplayStyle.None;
            Get<VisualElement>("title-shade").style.backgroundImage = Shade();
            OnClick(replant, () => ReplantClicked());
            foreach (string screen in new[] { "hud", "title", "pause", "sheet", "ornaments", "settings", "dialog", "memo", "scene", "slots", "wardrobe", "credits", "achievements" }) Get<VisualElement>(screen).style.display = DisplayStyle.None;

            VisualElement list = Get<VisualElement>("upgrades");
            for (int i = 0; i < upgradeButtons.Length; i++)
            {
                var u = (Upgrade)i;
                var b = new Button { name = "upgrade-" + i };
                OnClick(b, () => BuyClicked(u));
                b.AddToClassList("upgrade");
                b.Add(Icon(upgradeIcons[i]));
                var words = new VisualElement { pickingMode = PickingMode.Ignore };
                words.AddToClassList("words");
                upgradeNames[i] = Add(words, "name", Lang.T(Words.Upgrades[i, 0]));
                upgradeEffects[i] = Add(words, "what", "");
                upgradeLevels[i] = Add(words, "level", "");
                b.Add(words);
                upgradeCosts[i] = Add(b, "cost", "");
                list.Add(b);
                upgradeButtons[i] = b;
            }
            for (int i = 0; i < bubbles.Length; i++)
            {
                bubbles[i] = new Bubble { Text = Add(Get<VisualElement>("tags"), "bubble", "") };
                bubbles[i].Text.pickingMode = PickingMode.Ignore;
            }
            for (int i = 0; i < TagCount; i++)
            {
                tags[i] = Add(Get<VisualElement>("tags"), "tag", "");
                tags[i].style.display = DisplayStyle.None;
            }
        }

        public bool Dark { set { root.EnableInClassList("dark", value); } }

        public T Get<T>(string name) where T : VisualElement { return root.Q<T>(name); }

        static Label Add(VisualElement parent, string css, string text)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList(css);
            parent.Add(l);
            return l;
        }

        static VisualElement Icon(Texture2D picture)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList("icon");
            e.style.backgroundImage = picture;
            return e;
        }

        /// <summary>Darkness that runs out to the right, so the title is readable over any view.</summary>
        static Texture2D Shade()
        {
            var t = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) t.SetPixel(x, 0, new Color(0.02f, 0.03f, 0.08f, 0.85f * Mathf.SmoothStep(1, 0, x / 63f)));
            t.Apply();
            return t;
        }

        public bool IsOpen(string screen) { return open.Contains(screen); }

        class Bubble { public Label Text; public Transform Who; public float Left; }
        readonly Bubble[] bubbles = new Bubble[4];

        /// <summary>Shows a line above somebody's head for a few seconds. A new line replaces the oldest one.</summary>
        public void Speak(Transform who, string line)
        {
            Bubble b = bubbles[0];
            foreach (Bubble other in bubbles)
            {
                if (other.Who == who) { b = other; break; }
                if (other.Left < b.Left) b = other;
            }
            b.Who = who;
            b.Left = 1.6f + line.Length * 0.055f;
            b.Text.text = line;
        }

        /// <summary>Nobody goes on talking across a cut.</summary>
        public void ClearBubbles() { foreach (Bubble b in bubbles) b.Left = 0; }


        /// <summary>Sets the roll up below the screen.</summary>
        public void ShowCredits()
        {
            VisualElement roll = Get<VisualElement>("credits-roll");
            roll.Clear();
            foreach (string english in Words.Credits)
            {
                string line = Lang.T(english);
                if (english == "{gnomes}")
                    for (int i = 0; i < GnomeLines.Names.Length; i++) Add(roll, "cast", Lang.F("{0}: {1}", Lang.T(GnomeLines.Names[i]), Lang.T(Words.GnomeCredits[i])));
                else if (line.StartsWith("## ")) Add(roll, "heading", line.Substring(3));
                else if (line.StartsWith("# ")) Add(roll, "big", line.Substring(2));
                else if (line.StartsWith("- ")) Add(roll, "small", line.Substring(2));
                else Add(roll, "cast", line);
            }
            rolled = 0;
            roll.style.translate = new Translate(0, 0);
            Show("credits", true);
        }

        /// <summary>Moves the roll up. True once its last line has left the screen.</summary>
        public bool RollCredits(float dt)
        {
            VisualElement roll = Get<VisualElement>("credits-roll");
            float room = roll.parent.resolvedStyle.height, length = roll.resolvedStyle.height;
            rolled += dt * 60;
            roll.style.translate = new Translate(0, -rolled);
            // Not laid out yet: both are nothing, and nothing has been read.
            return room > 0 && length > 0 && rolled > room + length;
        }

        /// <summary>What the lower black bar of a scene says. Empty words fade out.</summary>
        public void Caption(string title, string line)
        {
            if (title.Length > 0) { sceneTitle.text = Lang.T(title); sceneLine.text = Lang.T(line); }
            sceneTitle.parent.EnableInClassList("open", title.Length > 0);
        }

        /// <summary>Nobody talks over a showcase.</summary>
        public void TickBubbles(Camera camera, float dt, bool visible)
        {
            foreach (Bubble b in bubbles)
            {
                b.Left -= dt;
                Vector3 seen = b.Left > 0 && b.Who != null ? camera.WorldToViewportPoint(b.Who.position + Vector3.up * 1.25f) : Vector3.back;
                bool on = visible && seen.z > 0.5f && seen.z < 26 && seen.x > 0 && seen.x < 1 && seen.y > 0 && seen.y < 1;
                b.Text.EnableInClassList("on", on);
                if (!on) continue;
                b.Text.style.left = Length.Percent(seen.x * 100);
                b.Text.style.top = Length.Percent((1 - seen.y) * 100);
            }
        }

        /// <summary>Screens fade in and out; the rules in Hud.uss do the motion.</summary>
        public void Show(string screen, bool visible)
        {
            VisualElement e = Get<VisualElement>(screen);
            if (visible == open.Contains(screen)) return;
            if (visible)
            {
                open.Add(screen);
                e.style.display = DisplayStyle.Flex;
                // One frame later, so that there is a state to start the transition from.
                e.schedule.Execute(() => e.EnableInClassList("open", open.Contains(screen))).StartingIn(20);
            }
            else
            {
                open.Remove(screen);
                e.RemoveFromClassList("open");
                e.schedule.Execute(() => { if (!open.Contains(screen)) e.style.display = DisplayStyle.None; }).StartingIn(screen == "memo" ? 420 : 180);
            }
        }

        /// <summary>A button on a screen that is fading out no longer works.</summary>
        /// <summary>True while the next press is wanted for something else: no button acts on it.</summary>
        public Func<bool> Busy;

        public void OnClick(Button b, Action action)
        {
            b.clicked += () =>
            {
                if (Busy != null && Busy()) return;
                VisualElement e = b;
                while (e != null && !e.ClassListContains("screen")) e = e.parent;
                if (e == null || !open.Contains(e.name)) return;
                // The keyboard also reaches buttons that lie under another screen.
                for (int i = e.parent.IndexOf(e) + 1; i < e.parent.childCount; i++) if (e.parent[i].ClassListContains("screen") && open.Contains(e.parent[i].name)) return;
                Sound.Play("Click", 0.5f);
                action();
            };
            b.RegisterCallback<PointerEnterEvent>(_ => Sound.Play("Hover", 0.25f));
        }

        public void Focus(string name) { Get<VisualElement>(name).schedule.Execute(() => Get<VisualElement>(name).Focus()); }

        // ---- HUD ----

        /// <summary>Memos wait while another screen covers them.</summary>
        public void Refresh(Game g, bool playing)
        {
            // The number runs to its new value and jumps a little on a gain.
            if (shownCheer < 0 || Math.Abs(g.S.Cheer - shownCheer) < 0.05) shownCheer = g.S.Cheer;
            cheer.EnableInClassList("bump", g.S.Cheer > shownCheer * 1.05 + 1);
            shownCheer += (g.S.Cheer - shownCheer) * Kit.Damp(7, Time.unscaledDeltaTime);
            cheer.text = Words.Number(shownCheer);
            budget.text = Lang.F("{0} Jollars", Words.Number(g.S.Cheer));
            string seeds = g.S.Seeds > 0 ? Lang.F("{0}: every sale pays {1}", Words.Seeds(g.S.Seeds), Words.Multiplier(g.SeedMultiplier)) : "";
            string gnomes = g.GnomeRate > 0 ? Lang.F("+{0} per second, courtesy of gnomes", Words.Number(g.GnomeRate)) : "";
            income.text = seeds.Length > 0 && gnomes.Length > 0 ? gnomes + "\n" + seeds : gnomes + seeds;
            height.text = Words.Metres(g.Height);
            Order(g);

            ball.text = Words.Metres(g.S.BallDiameter);
            bool full = g.S.HasBall && g.S.BallDiameter >= g.Cap * 0.995f;
            if (!g.S.HasBall) ball.text = Lang.T("None");
            payout.text = g.S.HasBall ? Lang.F("worth {0} Jollars", Words.Number(g.DepositValue)) : Lang.F("hold {0} on snow", gripName);
            if (g.S.Resting.Count > 0) payout.text += "\n" + Lang.F("{0} more lying about", g.S.Resting.Count);
            string warning = g.InHeat ? Lang.T("Too close to a fire: melting fast") : g.InWarmth ? Lang.T("Somebody is heating that cottage: melting faster") : full ? Lang.T("Full size for this area") : "";
            melting.text = warning;
            melting.style.display = warning.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            stamina.style.width = Length.Percent(g.Stamina / g.MaxStamina * 100);
            stamina.EnableInClassList("low", g.Stamina < g.MaxStamina * 0.3f);
            fastKey.text = g.Pushing ? Lang.T("Charge") : Lang.T("Run");
            shuttleKey.text = g.S.HasBall ? Lang.F("Company shuttle, keeps {0}%", Mathf.RoundToInt(g.ShuttleKeeps * 100)) : Lang.T("Company shuttle, needs a snowball");
            int can = 0;
            bool sheet = IsOpen("sheet");
            for (int i = 0; i < upgradeButtons.Length; i++)
            {
                var u = (Upgrade)i;
                if (g.CanBuy(u)) can++;
                if (!sheet) continue;
                bool known = g.IsUnlocked(u);
                upgradeNames[i].text = Lang.T(Words.Upgrades[i, 0]);
                upgradeEffects[i].text = known ? Lang.T(Words.Upgrades[i, 1]) : Lang.F("On the sheet once the tree is {0} m tall", Tuning.UpgradeUnlock[i]);
                upgradeLevels[i].text = known ? Lang.F("Level {0} of {1}", g.Level(u), Tuning.UpgradeMax[i]) : Lang.T("Not available yet");
                upgradeButtons[i].EnableInClassList("locked", !known);
                upgradeCosts[i].text = !known ? "" : g.IsMaxed(u) ? Lang.T("Max") : Words.Number(g.Cost(u));
                upgradeButtons[i].EnableInClassList("can", g.CanBuy(u));
            }
            sheetKey.text = can == 0 ? Lang.T("Order equipment") : Lang.F("Order equipment ({0} in budget)", can);
            sheetKey.EnableInClassList("can", can > 0);
            if (sheet)
            {
                Get<Label>("seeds-title").text = g.S.Seeds > 0 ? Lang.F("You have {0}: every sale pays {1}", Words.Seeds(g.S.Seeds), Words.Multiplier(g.SeedMultiplier)) : Lang.T("Seeds: you have none yet");
                Get<Label>("seeds-text").text = Words.SeedCard(g);
                replant.style.display = g.CanReplant ? DisplayStyle.Flex : DisplayStyle.None;
                replant.text = Lang.F("Replant for {0}", Words.Seeds(g.SeedsOnReplant));
            }

            if (!playing) return;
            if (memoLeft > 0)
            {
                memoLeft -= Time.unscaledDeltaTime;
                if (memoLeft <= 0) Show("memo", false);
            }
            else if (memos.Count > 0)
            {
                KeyValuePair<string, string> n = memos.Dequeue();
                memoTitle.text = n.Key;
                memoText.text = n.Value;
                memoLeft = 5 + n.Value.Length * 0.045f;
                Show("memo", true);
            }
        }

        /// <summary>The next area is the goal that matters, so it leads; the ornament on the way there is the small print.</summary>
        void Order(Game g)
        {
            int m = g.S.Milestones, open = g.NextArea;
            string ornament = m < Tuning.MilestoneHeights.Length ? Lang.F("At {0} m: an ornament", Tuning.MilestoneHeights[m]) : "";
            if (open >= 0)
            {
                double from = 0, to = Tuning.MilestoneHeights[open];
                for (int i = 0; i < open; i++) if (Tuning.MilestoneOpensRing[i] > 0) from = Tuning.MilestoneHeights[i];
                orderCaption.text = Lang.T("NEXT AREA");
                area.text = Words.AreaTitle(Tuning.MilestoneOpensRing[open]);
                goal.text = Lang.F("of {0} m. Sell snow to grow the tree.", to);
                next.text = m < open ? ornament : Lang.T("The ice wall melts, and you get an ornament");
                Bar((g.Height - from) / (to - from));
                return;
            }
            orderCaption.text = Lang.T(g.S.Won ? "TARGET MET" : "FINAL TARGET");
            area.text = Lang.T("The North Star");
            goal.text = g.S.Won ? Lang.T("past the star, still growing") : Lang.T("of 1000 m");
            next.text = g.S.Won ? Lang.T("Please await a larger target.") : ornament.Length > 0 ? ornament : Lang.T("All areas are open. Up is what is left.");
            Bar((g.Height - 250) / 750);
        }

        /// <summary>Near a closed ice wall it says what opens it.</summary>
        public void TagWall(Game g, Camera camera, bool visible)
        {
            int ring = g.OpenRing;
            float r = new Vector2(g.S.PlayerX, g.S.PlayerZ).magnitude, wall = Tuning.RingOuter[ring];
            bool on = visible && g.NextArea >= 0 && r > wall - 9 - ring * 6;
            if (on)
            {
                var world = new Vector3(g.S.PlayerX / r * wall, camera.transform.position.y + 0.5f, g.S.PlayerZ / r * wall);
                on = camera.WorldToViewportPoint(world).z > 1;
                Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, camera);
                wallTag.style.left = at.x;
                wallTag.style.top = at.y;
                wallTag.text = Words.AreaTitle(ring + 1) + "\n" + Lang.F("This wall melts when the tree is {0} m tall. Now: {1}", Tuning.MilestoneHeights[g.NextArea], Words.Metres(g.Height));
            }
            wallTag.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static Marker NewMarker(VisualElement parent)
        {
            var m = new Marker { Root = Part(parent, "marker"), Text = new Label { pickingMode = PickingMode.Ignore } };
            m.Arrow = Part(m.Root, "marker-arrow");
            m.Arrow.generateVisualContent += DrawArrow;
            Part(m.Root, "marker-ball");
            m.Text.AddToClassList("marker-text");
            m.Root.Add(m.Text);
            return m;
        }

        static VisualElement Part(VisualElement parent, string css)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList(css);
            parent.Add(e);
            return e;
        }

        /// <summary>Points to every ball that is out of sight or far away: the one in play and those left lying.</summary>
        public void Mark(Game g, Camera camera, bool visible)
        {
            GameState s = g.S;
            // The first is the ball in play, which needs none while it is being pushed.
            Point(markers[0], g, camera, visible && s.HasBall && !g.Pushing, s.BallX, s.BallZ, s.BallDiameter);
            for (int i = 1; i < markers.Length; i++)
            {
                SnowBall b = i <= s.Resting.Count ? s.Resting[i - 1] : null;
                if (b == null) markers[i].Root.RemoveFromClassList("on");
                else Point(markers[i], g, camera, visible, b.X, b.Z, b.Diameter);
            }
        }

        static void Point(Marker m, Game g, Camera camera, bool wanted, float x, float z, float diameter)
        {
            float away = new Vector2(x - g.S.PlayerX, z - g.S.PlayerZ).magnitude - diameter * 0.5f;
            Vector3 seen = camera.WorldToViewportPoint(new Vector3(x, diameter + 0.4f, z));
            bool inside = seen.z > 0 && seen.x > 0.04f && seen.x < 0.96f && seen.y > 0.08f && seen.y < 0.94f;
            bool on = wanted && (away > 12 || !inside && away > 2);
            m.Root.EnableInClassList("on", on);
            if (!on) return;
            Vector2 at = new Vector2(seen.x - 0.5f, 0.5f - seen.y);
            if (!inside)
            {
                // Behind the camera everything is mirrored. Then it slides along an oval inside the edge of the screen.
                if (seen.z < 0) at = new Vector2(-at.x, Mathf.Abs(at.y) + 0.2f);
                float turn = Mathf.Atan2(at.y, at.x);
                at = new Vector2(Mathf.Cos(turn) * 0.42f, Mathf.Sin(turn) * 0.36f);
                m.Arrow.style.rotate = new Rotate(turn * Mathf.Rad2Deg);
            }
            else m.Arrow.style.rotate = new Rotate(90);
            m.Root.style.left = Length.Percent((at.x + 0.5f) * 100);
            m.Root.style.top = Length.Percent((at.y + 0.5f) * 100);
            m.Text.text = Lang.F("{0} m", Mathf.RoundToInt(Mathf.Max(0, away)));
        }

        static void DrawArrow(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            p.fillColor = new Color(0.31f, 0.8f, 0.75f);
            p.BeginPath();
            p.MoveTo(new Vector2(62, 32));
            p.LineTo(new Vector2(50, 22));
            p.LineTo(new Vector2(50, 42));
            p.ClosePath();
            p.Fill();
        }

        void Bar(double share)
        {
            share = Math.Max(0, Math.Min(1, share)) * 100;
            bar.style.width = Length.Percent((float)share);
            // Rounded down: 100% is only shown when it is true.
            percent.text = (Math.Floor(share * 1000) / 1000).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + "%";
        }

        public bool MemoIdle { get { return memoLeft <= 0 && memos.Count == 0; } }
        public void Memo(string title, string text) { memos.Enqueue(new KeyValuePair<string, string>(Lang.T(title), Lang.T(text))); }
        public void ClearMemos() { memos.Clear(); memoLeft = 0; Show("memo", false); shownCheer = -1; }

        /// <summary>The picture jumps when its upgrade is bought.</summary>
        public void Bought(Upgrade u)
        {
            Button b = upgradeButtons[(int)u];
            b.AddToClassList("bought");
            b.schedule.Execute(() => b.RemoveFromClassList("bought")).StartingIn(90);
        }

        public void Hint(string text)
        {
            hint.text = text;
            hint.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        string gripName;

        /// <summary>The key caps on the screen show what the player has chosen.</summary>
        void ShowKeys()
        {
            Get<Label>("sheet-cap").text = Binds.Name(Deed.Order);
            Get<Label>("fast-cap").text = Binds.Name(Deed.Run);
            Get<Label>("shuttle-cap").text = Binds.Name(Deed.Shuttle);
            int grip = Binds.Code(Deed.Grip);
            gripName = grip < 0 ? Binds.Name(grip).ToLowerInvariant() : Binds.Name(grip);
            // The little picture of a mouse only fits the button it was drawn for.
            bool drawn = grip == Binds.RightMouse;
            Get<VisualElement>("prompt-mouse").style.display = drawn ? DisplayStyle.Flex : DisplayStyle.None;
            Label cap = Get<Label>("prompt-cap");
            cap.text = Binds.Name(grip);
            cap.style.display = drawn ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public void Prompt(bool playing, bool pushing, bool canPush, bool hasBall, bool canMake, float making)
        {
            // With several balls about, both can be on offer: taking hold of one comes first.
            bool take = canPush && !pushing && making <= 0, make = making > 0 || !hasBall && canMake;
            prompt.EnableInClassList("on", playing && (take || make));
            promptText.text = Lang.T(take ? "Hold to push" : "Hold to roll a new snowball");
            promptFill.style.width = Length.Percent(making * 100);
        }

        readonly int[] nearest = new int[TagCount];
        readonly float[] distance = new float[TagCount];

        /// <summary>Tags the nearest things that are still too big with the size they need.</summary>
        public void Tag(Game g, Camera camera, bool visible)
        {
            for (int k = 0; k < TagCount; k++) { nearest[k] = -1; distance[k] = float.MaxValue; }
            float d = g.S.BallDiameter, range = 7 + d * 6;
            for (int i = 0; visible && g.S.HasBall && i < g.Props.Length; i++)
            {
                Prop p = g.Props[i];
                if (!p.Present || g.CanAbsorb(i)) continue;
                float gap = new Vector2(p.X - g.S.BallX, p.Z - g.S.BallZ).magnitude - (p.Size + d) * 0.5f;
                if (gap > range) continue;
                for (int k = 0; k < TagCount; k++)
                {
                    if (gap >= distance[k]) continue;
                    for (int m = TagCount - 1; m > k; m--) { distance[m] = distance[m - 1]; nearest[m] = nearest[m - 1]; }
                    distance[k] = gap;
                    nearest[k] = i;
                    break;
                }
            }
            for (int k = 0; k < TagCount; k++)
            {
                bool on = nearest[k] >= 0;
                if (on)
                {
                    Prop p = g.Props[nearest[k]];
                    var world = new Vector3(p.X, Mathf.Min(p.Size * 1.2f, d * 1.5f + 0.8f), p.Z);
                    on = camera.WorldToViewportPoint(world).z > 0;
                    Vector2 at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, world, camera);
                    tags[k].style.left = at.x;
                    tags[k].style.top = at.y;
                    tags[k].text = Lang.T(Tuning.TierNames[p.Tier]) + Lang.F(", needs {0}", Words.Metres(Game.RequiredDiameter(p.Tier)));
                }
                tags[k].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        // ---- Screens ----

        public void ShowOffers(Game g)
        {
            OrnamentChoice c = g.S.Pending[0];
            VisualElement row = Get<VisualElement>("offers");
            row.Clear();
            for (int slot = 0; slot < 3; slot++)
            {
                int s = slot, o = c[slot];
                var b = new Button { name = "offer-" + s };
                OnClick(b, () => OrnamentClicked(s));
                b.AddToClassList("offer");
                b.Add(Icon(ornamentIcons[o]));
                // The cards arrive one after the other.
                b.style.transitionDelay = new List<TimeValue> { new TimeValue(s * 90, TimeUnit.Millisecond) };
                b.schedule.Execute(() => b.style.transitionDelay = StyleKeyword.Null).StartingIn(800);
                Add(b, "name", Lang.T(Words.Ornaments[o, 0]));
                Add(b, "effect", Lang.T(Words.Ornaments[o, 1]));
                Add(b, "joke", Lang.T(Words.Ornaments[o, 2]));
                if (g.S.Ornaments[o] > 0) Add(b, "owned", Lang.F("You have {0}. Effects add up.", g.S.Ornaments[o]));
                row.Add(b);
            }
            int more = g.S.Pending.Count - 1;
            Get<Label>("ornaments-left").text = Lang.T("It stays on the tree until you replant.") + (more > 0 ? " " + Lang.F("{0} more to choose after this.", more) : "");
            Show("ornaments", true);
            Focus("offer-0");
        }

        public void ShowAchievements(Game g)
        {
            VisualElement list = Get<VisualElement>("awards");
            list.Clear();
            int earned = 0;
            for (int i = 0; i < GameState.AchievementCount; i++)
            {
                bool got = g.S.Achievements[i];
                if (got) earned++;
                var card = new VisualElement();
                card.AddToClassList("award");
                card.EnableInClassList("got", got);
                var top = new VisualElement();
                top.AddToClassList("row");
                top.AddToClassList("award-top");
                Add(top, "name", Lang.T(Words.Achievements[i, 0]));
                Add(top, "state", Lang.T(got ? "Earned" : "Not yet"));
                card.Add(top);
                Add(card, "what", Lang.T(Words.Achievements[i, 1]));
                list.Add(card);
            }
            Get<Label>("awards-count").text = Lang.F("{0} of {1} earned. They stay when you replant.", earned, GameState.AchievementCount);
            Show("achievements", true);
            Focus("achievements-close");
        }

        // ---- Wardrobe ----

        /// <summary>The kind of thing that was changed last. The model shows it.</summary>
        public Look Fitting { get; private set; }

        /// <summary>One line per kind with arrows to both sides. What is still locked can be seen, but not worn.</summary>
        public void ShowWardrobe(Game g)
        {
            VisualElement list = Get<VisualElement>("wardrobe-lines");
            list.Clear();
            for (int i = 0; i < Wardrobe.Unlock.Length; i++)
            {
                var look = (Look)i;
                int worn = g.S.Worn[i];
                if (i == 0 || i == (int)Look.GnomeClothes) Add(list, "wardrobe-head", Lang.T(i == 0 ? "You" : "The gnomes"));
                var row = new VisualElement();
                row.AddToClassList("row");
                row.AddToClassList("wardrobe-row");
                Add(row, "wardrobe-kind", Lang.T(Words.LookKinds[i]));
                row.Add(Arrow(look, -1, worn, g));
                Add(row, "wardrobe-choice", Lang.T(Words.LookNames[i][worn]));
                row.Add(Arrow(look, 1, worn, g));
                int next = Array.FindIndex(Wardrobe.Unlock[i], h => h > Math.Max(g.S.BestHeight, g.Height));
                Add(row, "wardrobe-next", next < 0 ? Lang.T("All unlocked") : Lang.F("Next at {0} m", Wardrobe.Unlock[i][next]));
                list.Add(row);
            }
        }

        Button Arrow(Look look, int step, int worn, Game g)
        {
            int count = 0;
            while (g.CanWear(look, count)) count++;
            var b = new Button { text = step < 0 ? "<" : ">", name = "wear-" + (int)look + (step < 0 ? "-back" : "-next") };
            b.AddToClassList("plain");
            b.AddToClassList("arrow");
            string name = b.name;
            OnClick(b, () => { Fitting = look; Worn(look, (worn + step + count) % count); Focus(name); });
            return b;
        }

        /// <summary>The three saves. A null entry is an empty drawer.</summary>
        public void ShowSlots(string title, GameState[] saves, Action<int> pick, Action<int> delete)
        {
            Get<Label>("slots-title").text = Lang.T(title);
            VisualElement row = Get<VisualElement>("slot-cards");
            row.Clear();
            for (int i = 0; i < saves.Length; i++)
            {
                int slot = i;
                GameState s = saves[i];
                var card = new VisualElement();
                card.AddToClassList("slot");
                var b = new Button { name = "slot-" + i };
                b.AddToClassList("open-slot");
                OnClick(b, () => pick(slot));
                card.Add(b);
                row.Add(card);
                Add(b, "drawer", Lang.F("Drawer {0}", i + 1));
                Add(b, "name", s == null ? Lang.T("Empty") : Lang.F("Tree {0}", Words.Metres(Tuning.Height(s.Water))));
                Add(b, "facts", s == null ? Lang.T("Start a new career here.") : Words.Slot(s));
                if (s == null) continue;
                var remove = new Button { name = "slot-delete-" + i, text = Lang.T("Delete") };
                remove.AddToClassList("plain");
                remove.AddToClassList("delete");
                OnClick(remove, () => delete(slot));
                card.Add(remove);
            }
            Show("slots", true);
            Focus("slot-0");
        }

        /// <summary>Buttons are label, style class and action. The first one gets the focus.</summary>
        public void Dialog(string title, string body, params (string label, string css, Action action)[] buttons)
        {
            Get<Label>("dialog-title").text = Lang.T(title);
            Get<Label>("dialog-body").text = Lang.T(body);
            VisualElement row = Get<VisualElement>("dialog-buttons");
            row.Clear();
            for (int i = 0; i < buttons.Length; i++)
            {
                Action action = buttons[i].action;
                var b = new Button { text = Lang.T(buttons[i].label), name = "dialog-" + i };
                OnClick(b, action);
                if (buttons[i].css.Length > 0) b.AddToClassList(buttons[i].css);
                row.Add(b);
            }
            Show("dialog", true);
            Focus("dialog-0");
        }
    }
}
