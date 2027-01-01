using System.Collections.Generic;
using UnityEngine;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>The snowball: it rolls, wobbles and bursts, carries the things stuck in it and presses a track into the snow.</summary>
    public class BallView : MonoBehaviour
    {
        const int MaxStuck = 36;
        /// <summary>Things look a little smaller once they are packed in snow.</summary>
        public const float StuckScale = 0.85f;

        class Stuck
        {
            public Transform Thing;
            public MeshFilter Shape;
            public Vector3 Way;
            public Quaternion Turn;
            /// <summary>Metres, how tall it is, and how far its foot is from the middle of the ball.</summary>
            public float Size, Tall, Foot;
            /// <summary>How much deeper it sits right now, so that it does not stand in the driver's view.</summary>
            public float Duck;
            public bool Used, Pressed;
            public Spring Pop, Sink;
        }

        /// <summary>What a ball looks like beyond its size: how it lies and what sticks in it.</summary>
        struct Thing { public Mesh Mesh; public Vector3 Way; public Quaternion Turn; public float Size, Tall, Foot; public bool Pressed; }
        class Resting { public Transform Root; public Quaternion Roll; public readonly List<Thing> Things = new List<Thing>(); }

        /// <summary>A lump of snow that is swept up from the ground into the new ball.</summary>
        struct Clod { public Vector3 From; public float Age, Time, Size, Bend; }

        /// <summary>The sold ball has hit the basin: where, and how big it was.</summary>
        public event System.Action<Vector3, float> Splashed;

        Game game;
        // Body squashes, level undoes its turn, roller rolls.
        Transform body, level, roller, skin;
        Material snow;
        Mesh lumps;
        readonly Dictionary<SnowBall, Resting> resting = new Dictionary<SnowBall, Resting>();
        readonly List<SnowBall> gone = new List<SnowBall>();
        Track track;
        readonly Stuck[] stuck = new Stuck[MaxStuck];
        int next;
        float diameter, charge, spray, drip, wet, tremble, making, pat, sale = -1, saleTime;
        bool had;
        Spring tall, along, pop, tilt;
        Vector3 last, saleFrom, saleTo;
        readonly List<Clod> clods = new List<Clod>();
        float yaw;

        /// <summary>There is a ball to fly to, also while it is being sold.</summary>
        public bool Here { get { return had || sale >= 0; } }
        public Vector3 Centre { get { return transform.position; } }
        /// <summary>Shown size; it follows the rules' size with a short delay.</summary>
        public float Diameter { get { return diameter; } }

        public void Build()
        {
            body = Kit.Group("Squash", transform);
            level = Kit.Group("Level", body);
            roller = Kit.Group("Roll", level);
            snow = new Material(Kit.Surface);
            lumps = Lumps();
            skin = Kit.Make("Snow", lumps, roller, default, snow);
            skin.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            for (int i = 0; i < MaxStuck; i++)
            {
                Transform t = Kit.Make("Stuck", null, roller);
                t.gameObject.SetActive(false);
                stuck[i] = new Stuck { Thing = t, Shape = t.GetComponent<MeshFilter>() };
            }
            track = new Track(transform.parent);
        }

        /// <summary>A ball rolled by hand: uneven, with pats of snow that were pressed on later and run into each other.</summary>
        static Mesh Lumps()
        {
            Mesh mesh = new MeshBuilder().Ball(Vector3.zero, 0.5f, Paint.Snow(), 5).Build("Snowball");
            const int pats = 70;
            var random = new System.Random(8);
            var middles = new Vector3[pats];
            var sizes = new float[pats];
            for (int i = 0; i < pats; i++)
            {
                // Even spread over the sphere, pushed around a little.
                float y = 1 - (i + 0.5f) * 2 / pats, a = i * 2.39996f, r = Mathf.Sqrt(1 - y * y);
                middles[i] = (new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) + 0.13f * new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f)).normalized;
                sizes[i] = 0.17f + 0.24f * (float)random.NextDouble();
            }
            Vector3[] points = mesh.vertices;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 way = points[i].normalized;
                float pat = 0;
                for (int k = 0; k < pats; k++)
                {
                    float d = 1 - (way - middles[k]).sqrMagnitude / (sizes[k] * sizes[k]);
                    if (d > 0) pat = Mathf.Max(pat, d * (2 - d) * (0.55f + sizes[k]));
                }
                points[i] = way * (0.468f + 0.022f * MeshBuilder.Noise(way * 1.7f) + 0.03f * pat + 0.006f * MeshBuilder.Noise(way * 7));
            }
            mesh.vertices = points;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The ball reads heat and charging from the current game, and follows which of the balls is in play.</summary>
        public void Watch(Game g)
        {
            game = g;
            foreach (Resting r in resting.Values) Destroy(r.Root.gameObject);
            resting.Clear();
            g.Parked += Leave;
            g.Taken += TakeUp;
            g.Merged += Merge;
        }

        // ---- Balls left lying ----

        /// <summary>The ball in play stays where it is, with everything in it.</summary>
        void Leave(SnowBall b)
        {
            var r = new Resting { Roll = roller.localRotation };
            foreach (Stuck s in stuck) if (s.Used) r.Things.Add(new Thing { Mesh = s.Shape.sharedMesh, Way = s.Way, Turn = s.Turn, Size = s.Size, Tall = s.Tall, Foot = s.Foot, Pressed = s.Pressed });
            resting[b] = r;
            Lay(b, r);
            Clear();
            had = false;
            making = 0;
            body.gameObject.SetActive(false);
        }

        /// <summary>Builds the still picture of a resting ball.</summary>
        void Lay(SnowBall b, Resting r)
        {
            r.Root = Kit.Group("Resting ball", transform.parent);
            Transform ball = Kit.Group("Roll", r.Root);
            ball.localRotation = r.Roll;
            Transform snowball = Kit.Make("Snow", lumps, ball, default, new Material(Kit.Surface));
            snowball.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            foreach (Thing t in r.Things)
            {
                Transform thing = Kit.Make("Stuck", t.Mesh, ball);
                // The group is scaled to the size of the ball, so what is in it is given as a share of that.
                thing.localPosition = t.Way * (t.Foot / b.Diameter);
                thing.localRotation = t.Turn;
                thing.localScale = Vector3.one * (t.Size / b.Diameter);
            }
            r.Root.localPosition = new Vector3(b.X, b.Diameter * 0.5f, b.Z);
            r.Root.localScale = Vector3.one * b.Diameter;
        }

        /// <summary>A smaller ball was rolled over: it bursts into the one in play.</summary>
        void Merge(SnowBall b)
        {
            pop = new Spring { Value = 0.9f, Velocity = 3 };
            var at = new Vector3(b.X, b.Diameter * 0.5f, b.Z);
            Effects.Snow.Burst(24, at, b.Diameter * 0.4f, Vector3.up * 1.5f, 1.5f + b.Diameter, 0.15f * b.Diameter, 1, Effects.Powder(0.6f));
            Sound.PlayAt("Thud", at, 0.8f, 0.9f, 3 + b.Diameter);
        }

        /// <summary>Takes a resting ball into play again, as it was left.</summary>
        void TakeUp(SnowBall b)
        {
            if (sale >= 0) Burst();
            Resting r;
            if (!resting.TryGetValue(b, out r)) r = new Resting { Roll = Random.rotationUniform };
            else { resting.Remove(b); Destroy(r.Root.gameObject); }
            Clear();
            had = true;
            making = 0;
            diameter = b.Diameter;
            transform.position = last = new Vector3(b.X, diameter * 0.5f, b.Z);
            roller.localRotation = r.Roll;
            wet = charge = 0;
            tall = along = tilt = new Spring();
            pop = new Spring { Value = 1 };
            track.Clear();
            body.gameObject.SetActive(true);
            next = 0;
            // Melted since it was left: what sticks out comes along.
            float shrunk = diameter * 0.5f;
            foreach (Thing t in r.Things)
            {
                Stuck s = stuck[next];
                next = (next + 1) % MaxStuck;
                s.Used = true; s.Pressed = t.Pressed; s.Duck = 0;
                s.Way = t.Way; s.Turn = t.Turn; s.Size = t.Size; s.Tall = t.Tall; s.Foot = Mathf.Min(t.Foot, shrunk);
                s.Pop = new Spring { Value = 1 };
                s.Sink = new Spring { Value = t.Pressed ? 1 : 0 };
                s.Shape.sharedMesh = t.Mesh;
                s.Thing.gameObject.SetActive(true);
                Show(s, 0);
            }
            Place(Vector3.zero);
        }

        /// <summary>Keeps the resting balls as the rules have them: they melt, and after loading or replanting they come and go.</summary>
        void KeepResting()
        {
            if (game == null) return;
            foreach (SnowBall b in game.S.Resting)
            {
                Resting r;
                if (!resting.TryGetValue(b, out r))
                {
                    var luck = new System.Random(Mathf.RoundToInt(b.X * 13 + b.Z * 7));
                    resting[b] = r = new Resting { Roll = Quaternion.Euler(luck.Next(360), luck.Next(360), luck.Next(360)) };
                    Lay(b, r);
                }
                // Snow and contents shrink together while it lies there.
                r.Root.localPosition = new Vector3(b.X, b.Diameter * 0.5f, b.Z);
                r.Root.localScale = Vector3.one * b.Diameter;
            }
            if (resting.Count == game.S.Resting.Count) return;
            gone.Clear();
            foreach (SnowBall b in resting.Keys) if (!game.S.Resting.Contains(b)) gone.Add(b);
            foreach (SnowBall b in gone) { Destroy(resting[b].Root.gameObject); resting.Remove(b); }
        }

        /// <summary>Jumps to the state of a new or loaded game.</summary>
        public void Snap(GameState s)
        {
            Clear();
            diameter = s.BallDiameter;
            transform.position = new Vector3(s.BallX, diameter * 0.5f, s.BallZ);
            last = transform.position;
            tall = along = tilt = new Spring();
            pop = new Spring { Value = 1 };
            had = s.HasBall;
            sale = -1;
            clods.Clear();
            charge = wet = making = 0;
            body.gameObject.SetActive(had);
            track.Clear();
            Place(Vector3.zero);
        }

        void Clear() { foreach (Stuck s in stuck) Free(s); }

        static void Free(Stuck s)
        {
            s.Used = false;
            s.Thing.gameObject.SetActive(false);
        }

        /// <summary>The ball hit something. Way points from the ball to it.</summary>
        public void Bump(Vector3 way, float strength)
        {
            yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            along.Velocity -= 6.5f * strength;
            tilt.Velocity += 60 * strength;
        }

        /// <summary>The ball took something in. Way points from its middle to the spot.</summary>
        public void Swallow(float size, Vector3 way)
        {
            float share = Mathf.Clamp01(size / Mathf.Max(diameter, 0.1f));
            tall.Velocity -= (0.5f + 3.8f * share) * (0.4f + 0.6f * Mathf.Abs(way.y));
            if (Mathf.Abs(way.x) + Mathf.Abs(way.z) < 0.1f) return;
            yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            along.Velocity -= 2.6f * share;
        }

        /// <summary>Leaves an absorbed thing sticking out of the snow. The turn is where it is in the world right now.</summary>
        public void Stick(Mesh mesh, float metres, Vector3 way, Quaternion turn)
        {
            Swallow(metres, way);
            if (!had || metres < diameter * 0.03f) return;
            Stuck s = stuck[next];
            next = (next + 1) % MaxStuck;
            Quaternion back = Quaternion.Inverse(roller.localRotation);
            s.Used = true;
            s.Pressed = false;
            s.Duck = 0;
            s.Size = metres * StuckScale;
            s.Tall = mesh.bounds.max.y * s.Size;
            s.Foot = Mathf.Max(0, diameter * 0.5f - s.Tall * 0.3f);
            s.Way = back * way;
            s.Turn = back * turn;
            s.Pop = new Spring { Value = 1.12f, Velocity = -5 };
            s.Sink = new Spring();
            s.Shape.sharedMesh = mesh;
            s.Thing.gameObject.SetActive(true);
            Show(s, 0);
        }

        void Show(Stuck s, float dt)
        {
            float high = s.Pop.To(1, 5, 0.35f, dt), sink = s.Sink.To(s.Pressed ? 1 : 0, 4, 0.6f, dt);
            // Rolling over it crushes it until it hardly sticks out.
            float most = diameter * 0.5f * 1.1f + 0.03f, foot = Mathf.Lerp(s.Foot, Mathf.Min(s.Foot, most - s.Tall * 0.8f), sink);
            // The machine's cab looks over the top of the ball: up there nothing may rise above the snow, on the sides it may.
            float up = (roller.localRotation * s.Way).y, duck = 0;
            if (up > 0.1f)
            {
                float free = (diameter * 0.5f - s.Size * (0.4f * Mathf.Sqrt(1 - Mathf.Min(1, up * up)) + 0.2f * up)) / up - s.Tall * high;
                duck = Mathf.Clamp(foot - free, 0, foot) * Mathf.InverseLerp(1.4f, 2.2f, diameter);
            }
            s.Duck = Mathf.Lerp(s.Duck, duck, Kit.Damp(duck > s.Duck ? 14 : 4, dt));
            foot -= s.Duck;
            s.Thing.localPosition = s.Way * foot;
            s.Thing.localRotation = s.Turn;
            float wide = s.Size * (1 + (1 - high) * 0.5f) * (1 - 0.12f * sink);
            s.Thing.localScale = new Vector3(wide, s.Size * high * (1 - 0.2f * sink), wide);
        }

        // ---- The sale ----

        /// <summary>Sold: a small ball leaps over the rim, a big one slumps over it. Splashed follows when it bursts.</summary>
        public void Sell()
        {
            had = false;
            sale = 0;
            saleTime = 0.5f + 0.014f * diameter;
            saleFrom = transform.position;
            Vector3 outward = new Vector3(saleFrom.x, 0, saleFrom.z).normalized;
            saleTo = outward * Mathf.Max(1.4f, diameter * 0.32f) + Vector3.up * Mathf.Max(0.12f + diameter * 0.4f, diameter * 0.3f);
            yaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg;
            Sound.PlayAt("Spring", saleFrom, 0.5f, Mathf.Clamp(1.4f - diameter * 0.05f, 0.5f, 1.4f), 3 + diameter);
        }

        void TickSale(float dt)
        {
            sale += dt;
            float u = sale / saleTime;
            if (u >= 1) { Burst(); return; }
            // Crouches, stretches into the leap and flattens where it lands.
            float jump = Kit.Part(u, 0.28f, 1), heavy = Mathf.InverseLerp(1.5f, 12, diameter), crouch = Mathf.Sin(Kit.Part(u, 0, 0.34f) * Mathf.PI), leap = 4 * jump * (1 - jump);
            transform.position = Vector3.Lerp(saleFrom, saleTo, Kit.Smooth(jump)) + Vector3.up * leap * Mathf.Lerp(0.9f + diameter * 0.55f, diameter * 0.06f, heavy);
            tall.Value = -0.24f * crouch + 0.2f * leap * (1 - heavy);
            along.Value = 0;
            Place(Vector3.zero);
            float sag = heavy * Kit.In(jump);
            body.localScale = Vector3.Scale(body.localScale, new Vector3(1 + 0.4f * sag, 1 - 0.55f * sag, 1 + 0.4f * sag));
            body.localPosition += Vector3.down * diameter * 0.27f * sag;
            roller.localRotation = Quaternion.AngleAxis(-260 / (1 + diameter * 0.3f) * dt, Quaternion.Euler(0, yaw, 0) * Vector3.right) * roller.localRotation;
        }

        /// <summary>What stuck in the ball is flung out: some of it stays in the basin, the rest flies off.</summary>
        void Burst()
        {
            sale = -1;
            int thrown = 0;
            foreach (Stuck s in stuck)
            {
                if (!s.Used) continue;
                Vector3 at = s.Thing.position, way = (at - transform.position).normalized;
                way.y = Mathf.Abs(way.y) * 0.6f + 0.5f;
                bool stays = thrown++ % 3 == 0;
                float push = stays ? 0.8f : 2.5f + Mathf.Sqrt(diameter) * 2;
                Effects.Fling(s.Shape.sharedMesh, at, s.Thing.rotation, way * push * Random.Range(0.8f, 1.3f) + Vector3.up * (2.5f + Mathf.Sqrt(diameter) * 1.3f), Random.onUnitSphere * Random.Range(3f, 9f) / (1 + s.Size * 0.3f), s.Size, Random.Range(4f, 6f));
            }
            Clear();
            body.gameObject.SetActive(false);
            Splashed(transform.position, diameter);
        }

        // ---- A new ball ----

        /// <summary>Snow is swept together from all around while the player pats it into shape. Letting go early lets it crumble.</summary>
        void Make(Frame f)
        {
            float dt = f.Dt, final = game == null ? 0.5f : game.StartDiameter;
            if (f.Making <= 0)
            {
                if (making <= 0) return;
                if (making > 0.05f)
                {
                    Vector3 at = transform.position;
                    Effects.Scatter(Bit.Snow, 5 + Mathf.RoundToInt(making * 12), at, diameter * 0.35f, Vector3.up * 0.8f, 0.9f, 0.05f + diameter * 0.16f, 1.8f);
                    Effects.Snow.Burst(9, at, diameter * 0.4f, Vector3.up * 0.3f, 0.7f, 0.12f + diameter * 0.35f, 0.9f, Effects.Powder(0.6f));
                    Sound.PlayAt("Step", at, 0.6f, 0.8f, 2);
                }
                making = 0;
                body.gameObject.SetActive(false);
                return;
            }
            if (sale >= 0) Burst();
            if (making <= 0)
            {
                body.gameObject.SetActive(true);
                roller.localRotation = Random.rotationUniform;
                tall = along = tilt = new Spring();
                pop = new Spring { Value = 1 };
                pat = 0;
                spray = 0;
            }
            making = f.Making;
            // From a handful to the full size: the volume grows evenly.
            diameter = Mathf.Lerp(0.16f, final, Mathf.Pow(making, 0.6f));
            transform.position = last = new Vector3(f.MakingAt.x, diameter * 0.5f, f.MakingAt.y);
            pat -= dt;
            if (pat < 0)
            {
                pat = 0.17f;
                yaw = Random.Range(0, 360f);
                tall.Velocity -= 2.6f;
                along.Velocity += Random.Range(-2f, 2f);
                roller.localRotation = Quaternion.AngleAxis(Random.Range(25f, 60f), Random.onUnitSphere) * roller.localRotation;
                Effects.Snow.Burst(3, transform.position, diameter * 0.5f, Vector3.up * 0.5f, 0.6f, 0.1f + diameter * 0.3f, 0.6f, Effects.Powder(0.5f));
                Sound.PlayAt("Step", transform.position, 0.45f, 1 + 0.35f * making, 2);
            }
            tall.To(0, 6, 0.2f, dt);
            along.To(0, 6, 0.2f, dt);
            Place(Vector3.zero);
            spray += dt * 38;
            while (spray > 1)
            {
                spray--;
                Vector3 way = Quaternion.Euler(0, Random.Range(0, 360f), 0) * Vector3.forward;
                clods.Add(new Clod { From = new Vector3(f.MakingAt.x, 0.02f, f.MakingAt.y) + way * final * Random.Range(1.6f, 3.4f), Time = Random.Range(0.3f, 0.5f), Size = final * Random.Range(0.07f, 0.2f), Bend = Random.Range(-0.5f, 0.5f) });
            }
        }

        void TickClods(float dt)
        {
            for (int i = clods.Count - 1; i >= 0; i--)
            {
                Clod c = clods[i];
                c.Age += dt;
                float u = c.Age / c.Time;
                if (u >= 1 || making <= 0 && !had) { clods.RemoveAt(i); continue; }
                // Slides over the ground in a curve and hops up at the end.
                Vector3 to = transform.position, way = to - c.From;
                Vector3 at = Vector3.Lerp(c.From, to, u * u) + Vector3.Cross(Vector3.up, way) * (c.Bend * u * (1 - u));
                at.y = Mathf.Lerp(c.Size * 0.3f, to.y, Kit.In(u));
                Effects.Show(Bit.Snow, at, Quaternion.Euler(c.Age * 500, c.Bend * 700, 0), c.Size * Kit.Smooth(u * 5));
                if (Random.value < dt * 24) Effects.Snow.Spawn(at, way.normalized * 0.4f + Vector3.up * 0.15f, c.Size * 2.2f, 0.5f, Effects.Powder(0.45f));
                clods[i] = c;
            }
        }

        /// <summary>One last squeeze and the ball is done.</summary>
        void Finish(Frame f)
        {
            had = true;
            making = 0;
            sale = -1;
            diameter = f.Diameter;
            transform.position = last = f.BallCentre;
            body.gameObject.SetActive(true);
            track.Clear();
            wet = charge = 0;
            tall = along = tilt = new Spring();
            pop = new Spring { Value = 0.72f, Velocity = 9 };
            Effects.Snow.Burst(12, last, diameter * 0.4f, Vector3.up * 0.5f, 1 + diameter * 0.4f, 0.12f + diameter * 0.3f, 0.7f, Effects.Powder(0.7f));
            Effects.Scatter(Bit.Snow, 7, last, diameter * 0.4f, Vector3.up * 1.6f, 1.4f, 0.03f + diameter * 0.07f, 1.4f);
            Sound.PlayAt("Pop", last, 0.8f, 1.1f, 3);
        }

        void Place(Vector3 shake)
        {
            float t = Mathf.Clamp(tall.Value, -0.24f, 0.24f), a = Mathf.Clamp(along.Value, -0.24f, 0.24f), size = Mathf.Max(0.001f, pop.Value) * diameter, side = 1 / Mathf.Sqrt(1 + t);
            var squash = new Vector3(side * (1 - a * 0.4f), (1 + t) * (1 - a * 0.35f), side * (1 + a));
            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            body.localPosition = new Vector3(0, size * 0.5f * squash.y - diameter * 0.5f, 0) + shake;
            body.localRotation = turn;
            body.localScale = squash;
            level.localRotation = Quaternion.Inverse(turn);
            skin.localScale = Vector3.one * size;
        }

        public void Tick(Frame f)
        {
            float dt = f.Dt;
            KeepResting();
            if (!f.HasBall)
            {
                if (dt > 0)
                {
                    Make(f);
                    if (sale >= 0) TickSale(dt);
                    TickClods(dt);
                }
                track.Tick(dt);
                return;
            }
            if (!had) Finish(f);
            TickClods(dt);
            diameter = Mathf.Lerp(diameter, f.Diameter, Kit.Damp(14, dt));
            transform.position = new Vector3(f.Ball.x, diameter * 0.5f, f.Ball.y);
            Vector3 moved = transform.position - last;
            moved.y = 0;
            last = transform.position;
            if (moved.sqrMagnitude > diameter * diameter * 9 + 1) { track.Clear(); moved = Vector3.zero; }

            pop.To(1, 2.8f, 0.42f, dt);
            // Bigger balls wobble more slowly.
            float beat = Mathf.Clamp(5.2f / Mathf.Pow(Mathf.Max(diameter, 0.5f), 0.32f), 1.7f, 6.5f);
            tall.To(0, beat, 0.2f, dt);
            along.To(0, beat, 0.24f, dt);
            tilt.To(0, beat * 0.8f, 0.3f, dt);
            float speed = dt > 0 ? moved.magnitude / dt : 0;
            if (moved.sqrMagnitude > 1e-9f)
                roller.localRotation = Quaternion.AngleAxis(moved.magnitude / (diameter * 0.5f) * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, moved).normalized) * roller.localRotation;

            bool charging = game != null && game.Charging;
            charge = Mathf.Lerp(charge, charging ? 1 : 0, Kit.Damp(8, dt));
            tremble += dt * 34;
            Vector3 shake = new Vector3(Mathf.Sin(tremble), Mathf.Abs(Mathf.Sin(tremble * 0.83f)), Mathf.Sin(tremble * 1.31f + 1)) * (diameter * 0.009f * charge);
            Place(shake);

            foreach (Stuck s in stuck)
            {
                if (!s.Used) continue;
                Show(s, dt);
                // Gone once the snow has closed over it.
                if (s.Foot + s.Tall < diameter * 0.49f) { Free(s); continue; }
                if (s.Pressed || (roller.localRotation * s.Way).y > -0.35f) continue;
                s.Pressed = true;
                float share = s.Size / diameter;
                if (share < 0.25f) continue;
                tall.Velocity += 1.5f * share;
                Vector3 mark = transform.position + Vector3.down * diameter * 0.45f;
                Effects.Snow.Burst(5, mark, diameter * 0.25f, Vector3.up * 0.8f, 0.6f + diameter * 0.25f, 0.08f + diameter * 0.14f, 0.7f, Effects.Powder(0.5f));
                Sound.PlayAt("Step", mark, 0.7f * share, 1.1f - Mathf.Min(0.6f, diameter * 0.03f), 2 + diameter, 0.12f);
            }

            Spray(moved, speed, dt);
            Melt(dt);
            if (diameter > 0.1f) track.Roll(transform.position, moved, diameter * Mathf.Min(1, pop.Value));
            track.Tick(dt);
        }

        /// <summary>Crumbs and powder thrown up where the ball presses into the ground, by distance rolled.</summary>
        void Spray(Vector3 moved, float speed, float dt)
        {
            if (speed < 0.4f) return;
            float r = diameter * 0.5f, pace = Mathf.Clamp01(speed / (6 * Mathf.Sqrt(Mathf.Max(diameter, 0.5f)))), each = 0.12f + diameter * 0.16f;
            Vector3 way = moved.normalized, side = Vector3.Cross(Vector3.up, way), foot = transform.position + Vector3.down * r;
            spray += moved.magnitude * (1 + charge);
            int most = 6;
            while (spray > each && most-- > 0)
            {
                spray -= each;
                float s = Random.value < 0.5f ? -1 : 1;
                // At the two edges of the footprint, thrown outwards and a little forwards.
                Vector3 at = foot + side * (s * r * Random.Range(0.4f, 0.62f)) + way * (r * Random.Range(-0.1f, 0.35f)) + Vector3.up * r * 0.12f;
                Vector3 push = side * (s * Random.Range(0.3f, 0.9f)) + way * Random.Range(0.1f, 0.7f) + Vector3.up * Random.Range(0.35f, 0.9f);
                float throwing = Mathf.Sqrt(r) * (0.8f + 2.2f * pace) + charge * Mathf.Sqrt(r) * 1.2f;
                Effects.Throw(Bit.Snow, at, push * throwing * 1.25f, (0.018f + diameter * 0.028f) * Random.Range(0.4f, 1.4f), 0.9f + diameter * 0.03f);
                Effects.Snow.Spawn(at, push * throwing * 0.75f + way * speed * 0.15f, (0.1f + diameter * 0.15f) * Random.Range(0.7f, 1.3f) * (1 + charge * 0.4f), Random.Range(0.45f, 0.9f), Effects.Powder(0.16f + 0.3f * pace));
                // Loose bits shaken off the top.
                if (Random.value < 0.25f) Effects.Throw(Bit.Snow, transform.position + (Vector3.up * 0.8f - way * 0.5f + side * Random.Range(-0.6f, 0.6f)).normalized * r, way * speed * 0.7f + Random.insideUnitSphere, 0.015f + diameter * 0.018f, 1.1f);
            }
            if (most < 0) spray = 0;
        }

        void Melt(float dt)
        {
            wet = Mathf.Lerp(wet, game != null && (game.InHeat || game.InWarmth) ? 1 : 0, Kit.Damp(2.5f, dt));
            // Melting snow is glassy, and the fire glows through its edge.
            snow.SetColor("_Tint", Color.Lerp(Color.white, new Color(1, 0.86f, 0.74f), wet * 0.8f));
            snow.SetColor("_Rim", new Color(1, 0.32f, 0.07f) * (wet * (0.42f + 0.12f * Mathf.Sin(tremble * 0.25f))));
            if (wet < 0.05f) { drip = 0; return; }
            drip += dt * wet;
            while (drip > 0.045f)
            {
                drip -= 0.045f;
                Vector3 way = Random.onUnitSphere;
                float r = diameter * 0.5f;
                // Drops gather and fall from the lower half; steam rises from the top.
                Vector3 low = new Vector3(way.x, -Mathf.Abs(way.y) * 0.5f, way.z).normalized, high = new Vector3(way.x, Mathf.Abs(way.y) + 0.3f, way.z).normalized;
                Effects.Throw(Bit.Ice, transform.position + low * r, low * 0.3f, 0.025f + diameter * 0.02f, 0.9f);
                if (Random.value < 0.5f) Effects.Mist.Spawn(transform.position + high * r * 0.95f, Vector3.up * (0.6f + r * 0.35f) + high * 0.3f, 0.15f + diameter * 0.45f, Random.Range(1f, 1.9f), Effects.Powder(0.42f * wet));
            }
        }

    }

    /// <summary>The groove a rolling ball presses into the snow: a packed bed between two raised edges. It sinks back into the ground instead of fading, so it is plain lit snow all the way.</summary>
    class Track
    {
        const int Sections = 230;
        const float Seconds = 16;
        // Cross-section: share of half the width, and share of the height of the edges.
        static readonly float[] Across = { -1.55f, -1.26f, -1.06f, -0.84f, -0.42f, 0, 0.42f, 0.84f, 1.06f, 1.26f, 1.55f };
        static readonly float[] Up = { -0.5f, 0.55f, 1, 0.25f, 0.03f, 0, 0.03f, 0.25f, 1, 0.55f, -0.5f };

        struct Section { public Vector3 At, Side; public float Wide, Rise, Left, Right, Bed, Age, Start; }

        readonly Section[] ring = new Section[Sections];
        readonly Mesh mesh;
        readonly Vector3[] vertices = new Vector3[Sections * 11], normals = new Vector3[Sections * 11];
        int head, count;
        Vector3 way;
        float gone, run, wait;

        public Track(Transform parent)
        {
            int n = Across.Length;
            var colours = new Color32[vertices.Length];
            var surface = new Vector4[vertices.Length];
            var more = new Vector4[vertices.Length];
            Paint loose = Paint.Snow(), packed = Paint.PackedSnow(0xC4CFE2);
            for (int i = 0; i < vertices.Length; i++)
            {
                int k = i % n;
                Paint p = Mathf.Abs(Across[k]) < 0.8f ? packed : loose;
                colours[i] = p.Tint;
                surface[i] = new Vector4(loose.Layer, loose.Detail, loose.Scale, loose.Smooth);
            }
            var triangles = new int[(Sections - 1) * (n - 1) * 6];
            int t = 0;
            for (int s = 0; s < Sections - 1; s++)
                for (int k = 0; k < n - 1; k++)
                {
                    int a = s * n + k, b = a + 1, c = a + n, d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = d;
                    triangles[t++] = a; triangles[t++] = d; triangles[t++] = b;
                }
            mesh = new Mesh { name = "Track", vertices = vertices, normals = normals, colors32 = colours };
            mesh.MarkDynamic();
            mesh.SetUVs(0, surface);
            mesh.SetUVs(1, more);
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1500);
            Kit.Make("Track", mesh, parent).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Clear() { count = 0; gone = 0; wait = 1; }

        /// <summary>The edges swell and break off along the way.</summary>
        float Uneven(float side) { return 0.25f + 1.25f * Mathf.PerlinNoise(run, side) + Random.Range(-0.16f, 0.16f); }

        /// <summary>The ball moved. The newest section always stays under it.</summary>
        public void Roll(Vector3 centre, Vector3 moved, float diameter)
        {
            if (moved.sqrMagnitude < 1e-8f && count > 0) return;
            if (moved.sqrMagnitude > 1e-8f) way = Vector3.Slerp(way == Vector3.zero ? moved.normalized : way, moved.normalized, Mathf.Clamp01(moved.magnitude / (diameter * 0.35f)));
            gone += moved.magnitude;
            if (count == 0 || gone > 0.14f + diameter * 0.11f)
            {
                gone = 0;
                head = (head + 1) % Sections;
                count = Mathf.Min(count + 1, Sections);
                run += 0.31f;
                ring[head] = new Section { Left = Uneven(3), Right = Uneven(40), Bed = Random.Range(-0.1f, 0.16f), Start = Kit.Smooth((count - 1) / 7f) };
            }
            Section s = ring[head];
            s.At = new Vector3(centre.x, 0, centre.z);
            s.Side = Vector3.Cross(Vector3.up, way).normalized;
            s.Wide = diameter * 0.3f;
            s.Rise = 0.016f + diameter * 0.034f;
            s.Age = 0;
            ring[head] = s;
        }

        public void Tick(float dt)
        {
            // 60 times a second is enough for a groove, whatever the frame rate.
            wait += dt;
            if (wait < 1 / 61f) return;
            dt = wait;
            wait = 0;
            int n = Across.Length;
            for (int i = 0; i < Sections; i++)
            {
                // From the oldest to the newest; unused ones fold into the oldest.
                int back = Mathf.Min(Sections - 1 - i, Mathf.Max(0, count - 1)), at = (head - back + Sections) % Sections;
                Section s = ring[at];
                if (Sections - 1 - i == back) { s.Age += dt; ring[at] = s; }
                float old = Mathf.Max(s.Age / Seconds, (back - Sections * 0.6f) / (Sections * 0.36f));
                float fresh = (1 - Kit.Smooth(old)) * s.Start, rise = s.Rise * fresh * (count > 1 ? 1 : 0), ground = Mathf.Lerp(-0.075f, 0.02f, fresh);
                for (int k = 0; k < n; k++)
                {
                    float x = Across[k], edge = x < 0 ? s.Left : s.Right, high = Up[k] * edge + (Mathf.Abs(x) < 0.5f ? s.Bed * 0.3f : 0);
                    vertices[i * n + k] = s.At + s.Side * (x * s.Wide * (Mathf.Abs(x) > 0.8f ? 0.86f + 0.14f * edge : 1)) + Vector3.up * (ground + high * rise);
                    int l = Mathf.Max(0, k - 1), r = Mathf.Min(n - 1, k + 1);
                    float slope = (Up[r] - Up[l]) * edge * rise / ((Across[r] - Across[l]) * Mathf.Max(0.01f, s.Wide));
                    normals[i * n + k] = new Vector3(-s.Side.x * slope, 1, -s.Side.z * slope).normalized;
                }
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
        }
    }
}
