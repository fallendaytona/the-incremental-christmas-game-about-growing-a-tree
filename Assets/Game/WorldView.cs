using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>The village itself: ground, things to absorb, signs and lights. It never changes the rules' state.</summary>
    public class WorldView : MonoBehaviour
    {
        /// <summary>How a prop rocks, spins and hops after a knock.</summary>
        struct Rock { public bool Active; public Spring X, Z, Spin, Hop; public float Yaw; }

        class Lamp { public Light Light; public float Intensity, Reach; public bool Fire, Casts; }

        public BallView Ball { get; private set; }

        Game game;
        Material[] plain, outlined;
        readonly List<Mesh> tierMeshes = new List<Mesh>(), farMeshes = new List<Mesh>();
        MeshFilter[] shapes;
        readonly List<Lamp> lamps = new List<Lamp>();
        MeshRenderer[] props;
        float[] pop;
        /// <summary>How far a snowman has melted, 0 to 1. Below 0 it takes its state at once.</summary>
        float[] melt;
        const int Snowman = 5;
        bool[] marked;
        Rock[] rocks;
        /// <summary>Where a prop that stands still is shown. Asking the scene for it would cost more than everything else here.</summary>
        Vector2[] resting;
        /// <summary>A board on two hinges in the snow. Angle is how far it has fallen back, in degrees; negative is forwards.</summary>
        class Sign
        {
            public Transform Board;
            public TextMesh Text;
            public float Size, Yaw, Angle, Speed, Twist, TwistSpeed, Lying;
            public bool Fresh;
        }

        readonly List<Sign> signs = new List<Sign>();
        int nextBoard;

        public void Build()
        {
            plain = new[] { Kit.Surface };
            outlined = new[] { Kit.Surface, Kit.Outline };
            Kit.Make("Ground", Models.Ground(), transform).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var roads = new Material(Kit.Surface);
            roads.SetFloat("_Melts", 1);
            Kit.Make("Avenues", Models.Avenues(), transform, default, roads);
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
            for (int tier = 0; tier < Tuning.TierNames.Length; tier++) { tierMeshes.Add(Models.Prop(tier)); farMeshes.Add(Models.Prop(tier, true)); }
            Ball = new GameObject("Snowball").AddComponent<BallView>();
            Ball.transform.SetParent(transform);
            Ball.Build();
        }

        /// <summary>Places a sign with its first text.</summary>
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
            letters.text = Lang.T(Words.Signs[text]);
            Kit.Ink.mainTexture = Kit.Letters.material.mainTexture;
            letters.GetComponent<MeshRenderer>().sharedMaterial = Kit.Ink;
            signs.Add(new Sign { Board = sign, Text = letters, Size = size, Yaw = yaw });
        }

        public Mesh TierMesh(int tier) { return tierMeshes[tier]; }

        /// <summary>The village copy of a prop. It is hidden while the prop is absorbed.</summary>
        public Transform PropView(int i) { return props[i].transform; }

        /// <summary>Registers a light. It is only switched on while the viewer is near enough to notice it.
        /// With a housing, a radius in metres around the light that does not block it, everything else casts a shadow in it.</summary>
        public void AddLight(Light light, Color colour, float range, float intensity, bool flickers = false, float housing = 0)
        {
            light.type = LightType.Point;
            light.color = colour;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            if (housing > 0)
            {
                light.shadowNearPlane = housing;
                light.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
            }
            lamps.Add(new Lamp { Light = light, Intensity = intensity, Reach = 25 + range * 2.5f, Fire = flickers, Casts = housing > 0 });
        }

        /// <summary>Points the view at a new or loaded game and jumps to its state.</summary>
        public void Bind(Game g)
        {
            game = g;
            if (props == null) BuildProps();
            g.Absorbed += i => props[i].enabled = false;
            g.PropReturned += i => { Settle(i); props[i].enabled = true; pop[i] = melt[i] = 0; };
            g.Shoved += Knock;
            g.Kicked += Boot;
            Ball.Snap(g.S);
            nextBoard = Random.Range(0, Words.Boards.Length);
            Refresh();
        }

        /// <summary>Shows every prop as the rules have it now, after loading or replanting.</summary>
        public void Refresh()
        {
            for (int i = 0; i < props.Length; i++)
            {
                props[i].enabled = game.Props[i].Present;
                Settle(i);
                pop[i] = 1;
                melt[i] = game.Props[i].Tier == Snowman ? -1 : 0;
                props[i].transform.localScale = Vector3.one * game.Props[i].Size;
            }
        }

        /// <summary>
        /// Follows a prop that was kicked or shoved. Small round things roll, the rest skids, rocks and settles.
        /// Knocks come from the rules' Shoved event, so everything reacts, even what is too heavy to move.
        /// </summary>
        void Move(int i, Frame f)
        {
            ref Prop p = ref game.Props[i];
            if (!rocks[i].Active && p.X == resting[i].x && p.Z == resting[i].y) return;
            Transform t = props[i].transform;
            Vector3 from = t.localPosition, to = new Vector3(p.X, 0, p.Z), way = to - from;
            Rock k = rocks[i];
            bool moved = way.sqrMagnitude > 1e-8f;
            if (!moved && !k.Active) { resting[i] = new Vector2(p.X, p.Z); return; }
            k.Active = true;
            rocks[i] = k;
            bool jumped = way.sqrMagnitude > 9;
            if (!p.Present || jumped) { t.localPosition = to; if (jumped) Settle(i); return; }
            float dt = f.Dt;
            Vector3 place = Vector3.Lerp(from, to, Kit.Damp(30, dt)), step = place - from;
            Quaternion turn = t.localRotation;
            if (moved && Rolls(p.Tier))
            {
                turn = Quaternion.AngleAxis(step.magnitude / (p.Size * 0.45f) * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, step).normalized) * turn;
                k.Hop.To(0, 3, 0.4f, dt);
                place.y = Mathf.Max(0, k.Hop.Value) + (1 - Mathf.Abs((turn * Vector3.up).y)) * p.Size * 0.18f;
                rocks[i] = k;
            }
            else if (!Rolls(p.Tier))
            {
                float heavy = Mathf.Clamp(3.4f / Mathf.Sqrt(Mathf.Max(0.3f, p.Size)), 0.9f, 4.5f);
                k.X.To(0, heavy, 0.16f, dt);
                k.Z.To(0, heavy, 0.16f, dt);
                k.Spin.Velocity *= Mathf.Exp(-2.5f * dt);
                k.Yaw += k.Spin.Velocity * dt;
                k.Hop.To(0, heavy, 0.35f, dt);
                turn = Quaternion.Euler(k.X.Value, 0, k.Z.Value) * Quaternion.Euler(0, p.Yaw + k.Yaw, 0);
                place.y = Mathf.Max(0, k.Hop.Value) + (Mathf.Abs(k.X.Value) + Mathf.Abs(k.Z.Value)) * Mathf.Deg2Rad * p.Size * 0.3f;
                rocks[i] = k;
            }
            t.localPosition = place;
            t.localRotation = turn;
            bool calm = !moved && Mathf.Abs(k.X.Velocity) + Mathf.Abs(k.Z.Velocity) < 0.3f && Mathf.Abs(k.X.Value) + Mathf.Abs(k.Z.Value) < 0.1f && Mathf.Abs(k.Hop.Value) < 0.002f;
            if (calm) { k.Active = false; rocks[i] = k; resting[i] = new Vector2(p.X, p.Z); }
        }

        static bool Rolls(int tier) { return tier == 0 || tier == 1 || tier == 11 || tier == 12 || tier == 13; }

        void Knock(int i, float speed)
        {
            Prop p = game.Props[i];
            var way = new Vector3(p.SpeedX, 0, p.SpeedZ);
            if (way.sqrMagnitude < 0.01f) way = new Vector3(p.X - game.S.BallX, 0, p.Z - game.S.BallZ);
            way.Normalize();
            float hit = Mathf.Min(speed / Mathf.Sqrt(Mathf.Max(0.25f, p.Size)), 6);
            Rock k = rocks[i];
            k.Active = true;
            // It leans back over the edge that catches in the snow.
            k.X.Velocity += -way.z * hit * 60;
            k.Z.Velocity += way.x * hit * 60;
            k.Spin.Velocity += Random.Range(-1f, 1f) * hit * 90;
            k.Hop.Velocity += hit * Mathf.Min(0.6f, p.Size * 0.6f);
            rocks[i] = k;
            if (speed > 1) Sound.PlayAt(p.Tier == 2 || p.Tier == 20 || p.Tier == 13 ? "Metal" : p.Size < 0.5f ? "Click" : "Wood", props[i].transform.position, Mathf.Clamp01(0.12f + speed * 0.08f), 1.3f / Mathf.Pow(Mathf.Max(0.3f, p.Size), 0.25f), 2 + p.Size, 0.07f);
        }

        /// <summary>Back to where the rules have it, standing still.</summary>
        void Settle(int i)
        {
            rocks[i] = new Rock();
            resting[i] = new Vector2(game.Props[i].X, game.Props[i].Z);
            props[i].transform.localRotation = Quaternion.Euler(0, game.Props[i].Yaw, 0);
            props[i].transform.localPosition = new Vector3(game.Props[i].X, 0, game.Props[i].Z);
        }

        /// <summary>Company property is resilient: a sign is knocked flat, bounces, gets up again with a wobble and has something new to say.</summary>
        void Swing(Sign s, Frame f)
        {
            float dt = Mathf.Min(f.Dt, 0.05f);
            if (dt <= 0) return;
            Vector3 at = s.Board.position;
            Quaternion undo = Quaternion.Euler(0, -s.Yaw, 0);
            Vector3 ball = undo * (new Vector3(f.Ball.x, 0, f.Ball.y) - at);
            float reach = f.Diameter * 0.5f + s.Size * 0.15f;
            bool under = f.HasBall && Mathf.Abs(ball.x) < f.Diameter * 0.5f + s.Size && Mathf.Abs(ball.z) < reach;
            if (under)
            {
                float side = s.Lying > 0 || Mathf.Abs(s.Angle) > 25 ? Mathf.Sign(s.Angle) : ball.z < 0 ? 1 : -1;
                float speed = new Vector2(game.VelocityX, game.VelocityZ).magnitude;
                if (s.Lying <= 0 && Mathf.Abs(s.Speed) < 90)
                {
                    s.Speed = side * (160 + speed * 45 / s.Size);
                    s.TwistSpeed += Mathf.Clamp(ball.x / s.Size, -1, 1) * -60;
                    Sound.PlayAt("Wood", at, 0.8f, 1.2f / Mathf.Sqrt(s.Size), 3 + s.Size * 2, 0.1f);
                }
                s.Speed += side * 500 * dt;
            }
            else if (s.Lying > 0) s.Lying -= dt;
            else
            {
                // The springs in its feet pull it upright. They are a little too eager.
                float pull = 5.5f / Mathf.Sqrt(s.Size);
                s.Speed += (-s.Angle * pull * pull - s.Speed * pull * 0.34f) * dt;
            }
            s.Angle += s.Speed * dt;
            if (Mathf.Abs(s.Angle) >= 87)
            {
                s.Angle = 87 * Mathf.Sign(s.Angle);
                if (Mathf.Abs(s.Speed) > 60)
                {
                    float hit = Mathf.Clamp01(Mathf.Abs(s.Speed) / 400);
                    s.Speed *= -0.32f;
                    Sound.PlayAt("Thud", at, 0.3f + 0.6f * hit, 1.1f / Mathf.Sqrt(s.Size), 3 + s.Size * 2, 0.05f);
                    Effects.Snow.Burst(Mathf.RoundToInt(6 + 14 * hit), at + s.Board.up * s.Size * 1.2f, s.Size * 0.7f, Vector3.up * 0.8f, 0.8f * s.Size, 0.25f * s.Size, 0.9f, Effects.Powder(0.5f));
                }
                else s.Speed = 0;
                s.Lying = 1.1f;
                s.Fresh = false;
            }
            else if (!s.Fresh && Mathf.Abs(s.Angle) > 40 && !under && s.Lying <= 0)
            {
                s.Fresh = true;
                s.Text.text = Lang.T(Words.Boards[nextBoard++ % Words.Boards.Length]);
            }
            s.TwistSpeed += (-s.Twist * 60 - s.TwistSpeed * 3) * dt;
            s.Twist += s.TwistSpeed * dt;
            s.Board.localRotation = Quaternion.Euler(0, s.Yaw + s.Twist, 0) * Quaternion.Euler(s.Angle, 0, 0);
        }

        /// <summary>An upright sign is solid: a row of posts as far as the rules know.</summary>
        void Block(Sign s, int number, Frame f)
        {
            Vector3 at = s.Board.position;
            if (s.Lying > 0 || Mathf.Abs(s.Angle) > 40 || new Vector2(at.x - f.Player.x, at.z - f.Player.y).magnitude > s.Size + 4) return;
            Vector3 along = Quaternion.Euler(0, s.Yaw, 0) * Vector3.right;
            int posts = Mathf.CeilToInt(s.Size * 4) + 1;
            for (int i = 0; i < posts; i++)
            {
                Vector3 p = at + along * (s.Size * 0.9f * (2f * i / (posts - 1) - 1));
                game.Bumpers.Add(new Bumper { X = p.x, Z = p.z, Radius = 0.12f, Height = 2 * s.Size, Owner = -1 - number });
            }
        }

        /// <summary>A sign that was kicked falls over the other way.</summary>
        void Boot(float x, float z)
        {
            foreach (Sign s in signs)
            {
                Vector3 at = s.Board.position, along = Quaternion.Euler(0, s.Yaw, 0) * Vector3.right, to = new Vector3(game.S.PlayerX, 0, game.S.PlayerZ) - at;
                Vector3 near = at + along * Mathf.Clamp(Vector3.Dot(to, along), -s.Size, s.Size);
                if (s.Lying > 0 || !game.InReach(near.x, near.z, 0.1f, x, z)) continue;
                float side = Vector3.Dot(Quaternion.Euler(0, s.Yaw, 0) * Vector3.forward, new Vector3(x, 0, z)) > 0 ? 1 : -1;
                s.Speed += side * 420 / s.Size;
                s.TwistSpeed += Vector3.Dot(near - at, along) / s.Size * -80;
                Sound.PlayAt("Wood", near, 0.8f, 1.2f / Mathf.Sqrt(s.Size), 3, 0.1f);
            }
        }

        void BuildProps()
        {
            Transform parent = Kit.Group("Props", transform);
            props = new MeshRenderer[game.Props.Length];
            shapes = new MeshFilter[props.Length];
            pop = new float[props.Length];
            melt = new float[props.Length];
            marked = new bool[props.Length];
            rocks = new Rock[props.Length];
            resting = new Vector2[props.Length];
            for (int i = 0; i < props.Length; i++)
            {
                Prop p = game.Props[i];
                Transform t = Kit.Make(Tuning.TierNames[p.Tier], tierMeshes[p.Tier], parent, new Vector3(p.X, 0, p.Z));
                t.localRotation = Quaternion.Euler(0, p.Yaw, 0);
                t.localScale = Vector3.one * p.Size;
                props[i] = t.GetComponent<MeshRenderer>();
                shapes[i] = t.GetComponent<MeshFilter>();
                // Small things far away are not worth drawing.
                var lod = t.gameObject.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.006f, new Renderer[] { props[i] }) });
                lod.RecalculateBounds();
                if (p.Tier >= 7 && p.Tier <= 9) AddLight(Kit.Group("Window light", t, new Vector3(0, 0.3f, -0.62f)).gameObject.AddComponent<Light>(), new Color(1, 0.64f, 0.32f), p.Size * 1.4f, p.Size * 0.7f);
            }
        }

        readonly Lamp[] near = new Lamp[3];
        readonly float[] gaps = new float[3];

        /// <summary>The two nearest lamps or fires cast shadows. A shadow is gone by the time the third is as near, so none ever jumps.</summary>
        void CastShadows(Vector3 eye)
        {
            for (int k = 0; k < 3; k++) { near[k] = null; gaps[k] = 45; }
            foreach (Lamp l in lamps)
            {
                if (!l.Casts) continue;
                if (l.Light.shadows != LightShadows.None) l.Light.shadowStrength = 0;
                if (!l.Light.enabled) continue;
                Lamp one = l;
                float gap = Vector3.Distance(l.Light.transform.position, eye);
                for (int k = 0; k < 3; k++) if (gap < gaps[k]) { (near[k], one) = (one, near[k]); (gaps[k], gap) = (gap, gaps[k]); if (one == null) break; }
            }
            for (int k = 0; k < 2; k++) if (near[k] != null) near[k].Light.shadowStrength = 0.75f * Mathf.Clamp01((gaps[2] - gaps[k]) / (gaps[2] * 0.25f));
            foreach (Lamp l in lamps)
            {
                if (!l.Casts) continue;
                LightShadows wanted = (l == near[0] || l == near[1]) && l.Light.shadowStrength > 0.01f ? LightShadows.Soft : LightShadows.None;
                if (l.Light.shadows != wanted) l.Light.shadows = wanted;
            }
        }

        void Melt(int i, float dt)
        {
            float x = game.Props[i].X, z = game.Props[i].Z, goal = 0;
            foreach (Brazier b in game.Braziers)
                if (b.Burning && (x - b.X) * (x - b.X) + (z - b.Z) * (z - b.Z) < b.Radius * b.Radius) { goal = 1; break; }
            if (melt[i] == goal) return;
            // Melting takes a few seconds, freezing again much longer.
            melt[i] = melt[i] < 0 ? goal : Mathf.MoveTowards(melt[i], goal, dt * (goal > melt[i] ? 0.22f : 0.06f));
            Shape(i);
        }

        void Shape(int i)
        {
            float m = Mathf.Max(0, melt[i]), size = game.Props[i].Size * (pop[i] < 1 ? Kit.OutBack(pop[i]) : 1);
            props[i].transform.localScale = new Vector3(1 + 0.35f * m, 1 - 0.62f * m, 1 + 0.35f * m) * size;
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

            CastShadows(f.Eye);

            for (int i = 0; i < signs.Count; i++) { Swing(signs[i], f); Block(signs[i], i, f); }

            for (int i = 0; i < props.Length; i++)
            {
                if (pop[i] < 1)
                {
                    pop[i] = Mathf.Min(1, pop[i] + f.Dt * 1.6f);
                    Shape(i);
                }
                if (game.Props[i].Tier == Snowman && props[i].enabled) Melt(i, f.Dt);
                Move(i, f);
                // Seen from the machine, the shadows of small things are lost anyway, but cost as much as the big ones. A few props are looked at in each frame.
                if ((i + Time.frameCount) % 16 == 0)
                {
                    float gap = (new Vector3(game.Props[i].X, 0, game.Props[i].Z) - f.Eye).magnitude;
                    var casts = gap < 28 + game.Props[i].Size * 24 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (props[i].shadowCastingMode != casts) props[i].shadowCastingMode = casts;
                    // From this far the simpler model looks the same.
                    Mesh shape = (gap < 6 + game.Props[i].Size * 13 ? tierMeshes : farMeshes)[game.Props[i].Tier];
                    if (shapes[i].sharedMesh != shape) shapes[i].sharedMesh = shape;
                }
                bool can = f.HasBall && game.CanAbsorb(i) && (new Vector2(game.Props[i].X, game.Props[i].Z) - f.Ball).magnitude < 14 + f.Diameter * 5;
                if (can == marked[i]) continue;
                marked[i] = can;
                props[i].sharedMaterials = can ? outlined : plain;
            }

        }
    }
}
