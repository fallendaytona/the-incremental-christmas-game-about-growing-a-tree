using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Snowstar.Core;

namespace Snowstar
{
    /// <summary>All interface elements. It reads the game and reports clicks; App decides what happens.</summary>
    public class Hud
    {
        const int TagCount = 4;

        public event Action<Upgrade> BuyClicked;
        public event Action<int> OrnamentClicked;
        public event Action ReplantClicked;

        readonly VisualElement root;
        readonly Label cheer, income, height, goal, next, ball, payout, melting, memoTitle, memoText, hint, budget, sheetKey, fastKey, sheetNote;
        readonly VisualElement bar, stamina, prompt;
        readonly Button replant;
        readonly HashSet<string> open = new HashSet<string>();
        readonly Texture2D[] ornamentIcons;
        readonly Button[] upgradeButtons = new Button[GameState.UpgradeCount];
        readonly Label[] upgradeNames = new Label[GameState.UpgradeCount], upgradeCosts = new Label[GameState.UpgradeCount], upgradeLevels = new Label[GameState.UpgradeCount];
        readonly Label[] tags = new Label[TagCount];
        readonly Queue<KeyValuePair<string, string>> memos = new Queue<KeyValuePair<string, string>>();
        float memoLeft;
        double shownCheer = -1;

        public Hud(VisualElement root, Texture2D[] upgradeIcons, Texture2D[] ornamentPictures)
        {
            this.root = root;
            ornamentIcons = ornamentPictures;
            cheer = Get<Label>("cheer"); income = Get<Label>("income"); height = Get<Label>("height"); goal = Get<Label>("goal");
            next = Get<Label>("next"); ball = Get<Label>("ball"); payout = Get<Label>("payout"); melting = Get<Label>("melting");
            memoTitle = Get<Label>("memo-title"); memoText = Get<Label>("memo-text"); hint = Get<Label>("hint");
            budget = Get<Label>("budget"); sheetKey = Get<Label>("sheet-key"); fastKey = Get<Label>("fast-key"); sheetNote = Get<Label>("sheet-note");
            bar = Get<VisualElement>("bar-fill"); stamina = Get<VisualElement>("stamina"); prompt = Get<VisualElement>("prompt"); replant = Get<Button>("replant");
            Get<VisualElement>("title-shade").style.backgroundImage = Shade();
            OnClick(replant, () => ReplantClicked());
            foreach (string screen in new[] { "hud", "title", "pause", "sheet", "ornaments", "settings", "dialog", "memo" }) Get<VisualElement>(screen).style.display = DisplayStyle.None;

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
                upgradeNames[i] = Add(words, "name", Words.Upgrades[i, 0]);
                Add(words, "what", Words.Upgrades[i, 1]);
                upgradeLevels[i] = Add(words, "level", "");
                b.Add(words);
                upgradeCosts[i] = Add(b, "cost", "");
                list.Add(b);
                upgradeButtons[i] = b;
            }
            for (int i = 0; i < TagCount; i++)
            {
                tags[i] = Add(Get<VisualElement>("tags"), "tag", "");
                tags[i].style.display = DisplayStyle.None;
            }
        }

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
        public void OnClick(Button b, Action action)
        {
            b.clicked += () =>
            {
                VisualElement e = b;
                while (e != null && !e.ClassListContains("screen")) e = e.parent;
                if (e == null || !open.Contains(e.name)) return;
                Sound.Play("Click", 0.5f);
                action();
            };
            b.RegisterCallback<PointerEnterEvent>(_ => Sound.Play("Hover", 0.25f));
        }

        public void Focus(string name) { Get<VisualElement>(name).schedule.Execute(() => Get<VisualElement>(name).Focus()); }

        // ---- HUD ----

        public void Refresh(Game g)
        {
            // The number runs to its new value and jumps a little on a gain.
            if (shownCheer < 0 || Math.Abs(g.S.Cheer - shownCheer) < 0.05) shownCheer = g.S.Cheer;
            cheer.EnableInClassList("bump", g.S.Cheer > shownCheer * 1.05 + 1);
            shownCheer += (g.S.Cheer - shownCheer) * Kit.Damp(7, Time.unscaledDeltaTime);
            cheer.text = Words.Number(shownCheer);
            budget.text = Words.Number(g.S.Cheer) + " Cheer";
            string seeds = g.S.Seeds > 0 ? g.S.Seeds + (g.S.Seeds == 1 ? " Seed" : " Seeds") + ", all Cheer " + Words.Multiplier(g.SeedMultiplier) : "";
            string gnomes = g.GnomeRate > 0 ? "+" + Words.Number(g.GnomeRate) + " per second, courtesy of gnomes" : "";
            income.text = seeds.Length > 0 && gnomes.Length > 0 ? gnomes + "\n" + seeds : gnomes + seeds;
            height.text = Words.Metres(g.Height);
            goal.text = g.S.Won ? "past the star, still growing" : "of 1000 m, the North Star";
            int m = g.S.Milestones;
            if (m < Tuning.MilestoneHeights.Length)
            {
                double from = m == 0 ? 0 : Tuning.MilestoneHeights[m - 1], to = Tuning.MilestoneHeights[m];
                Bar((g.Height - from) / (to - from));
                int ring = Tuning.MilestoneOpensRing[m];
                next.text = "At " + to + " m: an ornament" + (ring > 0 ? " and " + Words.RingNames[ring] : "");
            }
            else
            {
                Bar((g.Height - 800) / 200);
                next.text = g.S.Won ? "Target met. Please await a larger target." : "At 1000 m: the North Star";
            }

            ball.text = Words.Metres(g.S.BallDiameter);
            bool full = g.S.BallDiameter >= Tuning.RingCap[Game.RingAt(g.S.BallX, g.S.BallZ)] * 0.995f;
            payout.text = "worth " + Words.Number(g.DepositValue) + " Cheer";
            string warning = g.InHeat ? "Too close to a fire: melting fast" : full ? "Full size for this area" : "";
            melting.text = warning;
            melting.style.display = warning.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            stamina.style.width = Length.Percent(g.Stamina / g.MaxStamina * 100);
            stamina.EnableInClassList("low", g.Stamina < g.MaxStamina * 0.3f);
            fastKey.text = g.Pushing ? "Charge" : "Run";
            int can = 0;

            for (int i = 0; i < upgradeButtons.Length; i++)
            {
                var u = (Upgrade)i;
                upgradeLevels[i].text = "Level " + g.Level(u) + " of " + Tuning.UpgradeMax[i];
                if (g.CanBuy(u)) can++;
                upgradeCosts[i].text = g.IsMaxed(u) ? "Max" : Words.Number(g.Cost(u));
                upgradeButtons[i].EnableInClassList("can", g.CanBuy(u));
            }
            sheetKey.text = can == 0 ? "Order equipment" : "Order equipment (" + can + " in budget)";
            sheetKey.EnableInClassList("can", can > 0);
            sheetNote.text = g.CanReplant ? "Replanting starts a new tree and raises all Cheer for good." : "Reach " + Tuning.ReplantHeight + " m to qualify for replanting. Keys 1 to 8 also order.";
            replant.style.display = g.CanReplant ? DisplayStyle.Flex : DisplayStyle.None;
            replant.text = "Replant for " + g.SeedsOnReplant + (g.SeedsOnReplant == 1 ? " Seed" : " Seeds");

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

        void Bar(double share) { bar.style.width = Length.Percent(Mathf.Clamp01((float)share) * 100); }

        public bool MemoIdle { get { return memoLeft <= 0 && memos.Count == 0; } }
        public void Memo(string title, string text) { memos.Enqueue(new KeyValuePair<string, string>(title, text)); }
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

        public void Prompt(bool playing, bool pushing, bool canPush)
        {
            prompt.EnableInClassList("on", playing && canPush && !pushing);
        }

        /// <summary>Tags the nearest things that are still too big with the size they need.</summary>
        public void Tag(Game g, Camera camera, bool visible)
        {
            var nearest = new int[TagCount];
            var distance = new float[TagCount];
            for (int k = 0; k < TagCount; k++) { nearest[k] = -1; distance[k] = float.MaxValue; }
            float d = g.S.BallDiameter, range = 7 + d * 6;
            for (int i = 0; visible && i < g.Props.Length; i++)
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
                    tags[k].text = Tuning.TierNames[p.Tier] + ", needs " + Words.Metres(Game.RequiredDiameter(p.Tier));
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
                Add(b, "name", Words.Ornaments[o, 0]);
                Add(b, "effect", Words.Ornaments[o, 1]);
                Add(b, "joke", Words.Ornaments[o, 2]);
                if (g.S.Ornaments[o] > 0) Add(b, "owned", "You have " + g.S.Ornaments[o] + ". Effects add up.");
                row.Add(b);
            }
            int more = g.S.Pending.Count - 1;
            Get<Label>("ornaments-left").text = "It stays on the tree until you replant." + (more > 0 ? " " + more + " more to choose after this." : "");
            Show("ornaments", true);
            Focus("offer-0");
        }

        /// <summary>Buttons are label, style class and action. The first one gets the focus.</summary>
        public void Dialog(string title, string body, params (string label, string css, Action action)[] buttons)
        {
            Get<Label>("dialog-title").text = title;
            Get<Label>("dialog-body").text = body;
            VisualElement row = Get<VisualElement>("dialog-buttons");
            row.Clear();
            for (int i = 0; i < buttons.Length; i++)
            {
                Action action = buttons[i].action;
                var b = new Button { text = buttons[i].label, name = "dialog-" + i };
                OnClick(b, action);
                if (buttons[i].css.Length > 0) b.AddToClassList(buttons[i].css);
                row.Add(b);
            }
            Show("dialog", true);
            Focus("dialog-0");
        }
    }
}
