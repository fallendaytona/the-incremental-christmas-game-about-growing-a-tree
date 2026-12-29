using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChristmasTree
{
    /// <summary>
    /// A stiff body made of a few points that falls, bounces, slides and comes to rest on the snow.
    /// Works in small fixed steps, so a throw looks the same at any frame rate.
    /// </summary>
    public class Rigid
    {
        const float Step = 1 / 180f, Gravity = 11;

        public Vector3 Centre, Speed, Spin;
        public Quaternion Turn;
        /// <summary>It has come to rest.</summary>
        public bool Still { get; private set; }
        /// <summary>Hit the ground: where, and how fast.</summary>
        public Action<Vector3, float> Bumped;
        /// <summary>Keeps the body out of everything that is not the ground.</summary>
        public Action<Rigid> Collide;
        public Func<Vector2, float> Ground;
        /// <summary>Share of the speed that is left after a bounce.</summary>
        public float Bounce;

        readonly Vector3[] points;
        readonly float spread, grip;
        float owed, calm, age, quiet;

        /// <summary>Points are relative to the centre of mass. Spread is how far the mass sits from it on average.</summary>
        public Rigid(Vector3[] points, float spread, float bounce, float grip) { this.points = points; this.spread = spread; Bounce = bounce; this.grip = grip; }

        public void Throw(Vector3 at, Quaternion turn, Vector3 speed, Vector3 spin)
        {
            Centre = at; Turn = turn; Speed = speed; Spin = spin;
            Still = false;
            owed = calm = age = quiet = 0;
        }

        public void Tick(float dt)
        {
            for (owed += Mathf.Min(dt, 0.1f); owed > Step && !Still; owed -= Step) Move();
        }

        void Move()
        {
            age += Step;
            quiet -= Step;
            Speed += Vector3.down * Gravity * Step;
            Centre += Speed * Step;
            float turn = Spin.magnitude;
            if (turn > 1e-4f) Turn = (Quaternion.AngleAxis(turn * Step * Mathf.Rad2Deg, Spin / turn) * Turn).normalized;
            if (Collide != null) Collide(this);

            float inertia = 1 / (spread * spread), deepest = 0, hardest = 0;
            Vector3 mark = Centre;
            bool touching = false;
            foreach (Vector3 point in points)
            {
                Vector3 arm = Turn * point, p = Centre + arm;
                float depth = (Ground != null ? Ground(new Vector2(p.x, p.z)) : 0) - p.y;
                if (depth < 0) continue;
                touching = true;
                deepest = Mathf.Max(deepest, depth);
                Vector3 v = Speed + Vector3.Cross(Spin, arm);
                if (v.y >= 0) continue;
                if (-v.y > hardest) { hardest = -v.y; mark = p; }
                float push = -v.y * (1 + (v.y < -1 ? Bounce : 0)) / (1 + Vector3.Cross(arm, Vector3.up).sqrMagnitude * inertia);
                Shove(Vector3.up * push, arm, inertia);
                // Snow brakes what slides over it, but never turns it round.
                var slide = new Vector3(v.x, 0, v.z);
                float fast = slide.magnitude;
                if (fast < 1e-3f) continue;
                slide /= fast;
                Shove(-slide * Mathf.Min(grip * push, fast / (1 + Vector3.Cross(arm, slide).sqrMagnitude * inertia)), arm, inertia);
            }
            Centre.y += deepest * 0.6f;
            // The longer it takes, the deeper it sinks in: nothing rolls for ever.
            Spin *= Mathf.Exp(-(touching ? 1.6f + age : 0.25f) * Step);
            if (touching) Speed *= Mathf.Exp(-0.5f * age * Step);
            if (hardest > 0.9f && quiet < 0 && Bumped != null) { quiet = 0.12f; Bumped(mark, hardest); }
            calm = touching && Speed.sqrMagnitude < 0.12f && Spin.sqrMagnitude < 1.6f ? calm + Step : 0;
            Still = calm > 0.12f || age > 6;
        }

        void Shove(Vector3 impulse, Vector3 arm, float inertia)
        {
            Speed += impulse;
            Spin += Vector3.Cross(arm, impulse) * inertia;
        }
    }

    /// <summary>
    /// One gnome: model, joints and motion. The owner fills in Target each frame; springs carry the body there.
    /// Feet stand still in the world and step when the body has moved on, so the walk never slides.
    /// </summary>
    public class GnomeBody
    {
        /// <summary>What the body should look like now. Angles are Euler degrees, places are in metres for a gnome of size 1.</summary>
        public struct Pose
        {
            /// <summary>Shift of the hips, turn of the trunk, turn of the head on the trunk.</summary>
            public Vector3 Hip, Lean, Head;
            /// <summary>Hands relative to the hips.</summary>
            public Vector3 Left, Right;
            /// <summary>How much the walk swings the arms.</summary>
            public float Swing;
            /// <summary>Eyelids: 0 closed, 1 normal, 1.4 wide open. Brows: up in metres, and the inner ends up in degrees.</summary>
            public float Lid, Brow, BrowTilt;
            public Vector3 Scale;
            /// <summary>Tips the whole gnome over its heels: -90 lies on its back, 90 on its nose.</summary>
            public float Lie;
            /// <summary>Feet follow the pose instead of the ground.</summary>
            public bool Loose;
            public Vector3 FootLeft, FootRight;
            /// <summary>Speed of the springs; 1 is relaxed.</summary>
            public float Stiff;
        }

        /// <summary>Looks and temperament.</summary>
        public class Traits
        {
            public float Size, Girth, Stride, Pace, Nerve;
            public int Coat, Vest, Hat, Beard, BeardShape, Boots, Skin, Extra;
        }

        /// <summary>How a thrown gnome came to rest.</summary>
        public enum Landing { Feet, Back, Front }

        public enum HatState { On, Thrown, Lost, Returning }

        class Foot
        {
            public float Side, T, Seconds, Yaw, FromYaw, Pitch;
            public bool Swinging;
            public Vector3 World, From;
            public Spring3 Local;
            public Transform Boot, Leg;
        }

        /// <summary>A part that dangles from its parent and lags behind in the world.</summary>
        class Dangle
        {
            public Transform Bone, Parent;
            public Vector3 Rest;
            public float Length, Hertz, Damping, Sag;
            Spring3 tip;

            /// <summary>Another thing hangs here now, and swings in its own way.</summary>
            public void Change(GnomeClothes.Hang h) { Bone.localPosition = h.At; Rest = h.Rest; Length = h.Length; Hertz = h.Hertz; Damping = h.Damping; Sag = h.Sag; }

            public void Tick(float size, float dt, Transform trunk, float front)
            {
                Vector3 foot = Bone.position, way = (Parent.TransformDirection(Rest) + Vector3.down * Sag).normalized;
                float length = Length * size;
                Vector3 to = foot + way * length;
                // Far from where it should be: the gnome was put somewhere else.
                if ((tip.Value - to).sqrMagnitude > 4) { tip.Value = to; tip.Velocity = Vector3.zero; }
                Vector3 now = tip.To(to, Hertz, Damping, dt) - foot;
                if (trunk != null)
                {
                    // Beards and badges rest on the belly instead of sinking into it.
                    Vector3 inside = Quaternion.Inverse(trunk.rotation) * (tip.Value - trunk.position);
                    if (inside.z < front * size) { inside.z = front * size; now = trunk.position + trunk.rotation * inside - foot; }
                }
                now = now.sqrMagnitude > 1e-8f ? now.normalized : way;
                tip.Value = foot + now * length;
                // The front stays in front, however the part swings.
                Vector3 local = Parent.InverseTransformDirection(now);
                Bone.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, local), local);
            }

            public void Kick(Vector3 v) { tip.Velocity += v; }
        }

        const float HipHeight = 0.235f, UpperArm = 0.165f, ForeArm = 0.175f, Gravity = 11, Middle = 0.42f;
        static readonly Vector3 HatSeat = new Vector3(0, 0.185f, -0.012f);

        /// <summary>Height of the ground at a point.</summary>
        public Func<Vector2, float> Ground;
        /// <summary>A boot has come down: where, and how hard from 0 to 1.</summary>
        public Action<Vector3, float> Stepped;
        /// <summary>Both feet are back on the ground after a jump, with this speed.</summary>
        public Action<float> Landed;
        /// <summary>A thrown body hit the ground: where, and how fast.</summary>
        public Action<Vector3, float> Bumped;

        public Pose Target;
        public Vector2 At, Velocity;
        public float Yaw;
        /// <summary>Height above the ground during a jump.</summary>
        public float Air { get; private set; }
        public float AirSpeed { get; private set; }
        public bool Grounded { get; private set; }
        /// <summary>No ground below: the gnome falls through the snow.</summary>
        public bool Sinks;
        /// <summary>Thrown and not yet put back on its feet: the solver moves the whole body.</summary>
        public bool Thrown { get; private set; }
        public readonly Rigid Flight;
        public HatState Hat { get; private set; }
        public readonly Traits Look;
        public readonly Transform Root;
        public Transform Trunk { get { return trunk; } }
        public Transform Head { get { return head; } }
        public Vector3 HatPlace { get { return hat.position; } }
        /// <summary>Things in the mittens turn with these, relative to the trunk.</summary>
        public Quaternion HoldLeft = Quaternion.identity, HoldRight = Quaternion.identity;
        /// <summary>Where the eyes want to look; the head follows with the pose.</summary>
        public Vector2 Gaze;

        readonly Transform fold, trunk, barrel, head, beard, beardTip, badge, hat, broom, mouth;
        /// <summary>Which way the felt of the pointed hat has come to lie.</summary>
        readonly Vector3 fall;
        int clothes = -1, hats = -1, beards = -1;
        readonly Transform[] upper = new Transform[2], fore = new Transform[2], eyes = new Transform[2], lids = new Transform[2], brows = new Transform[2], items = new Transform[2];
        readonly MeshFilter[] itemMesh = new MeshFilter[2];
        readonly Spring[] itemSize = new Spring[2];
        readonly Mesh[] itemWanted = new Mesh[2];
        readonly Foot[] feet = { new Foot { Side = -1 }, new Foot { Side = 1 } };
        readonly List<Dangle> dangles = new List<Dangle>();
        readonly List<Renderer> small = new List<Renderer>(), all = new List<Renderer>();
        readonly Dangle hatTop, hatTip;

        Spring3 hip, lean, headTurn, left, right, scale;
        Spring lie, lid, brow, browTilt, broomSize, eyeX, eyeY;
        float blinkIn, blink = 1, breath, talk, open, hatLift, hatSpeed, hatSpin, hatTurn, hatBack;
        bool wasLoose;
        bool broomWanted, near = true;
        Vector3 hatVelocity, hatFrom;
        Quaternion hatFromTurn;
        readonly float phase;
        // Where the thrown body lay compared to the pose that takes over, which fades out.
        Vector3 leftOver;
        Quaternion leftTurn = Quaternion.identity;
        float leftShare;
        Vector3 handLeft, handRight;

        // ---- Model ----

        public GnomeBody(Transform parent, Traits look, float seed)
        {
            Look = look;
            phase = seed * 7.3f;
            Root = Kit.Group("Gnome", parent);
            Root.localScale = Vector3.one * look.Size;
            fold = Kit.Group("Fold", Root);
            trunk = Kit.Group("Trunk", fold);
            barrel = Part("Barrel", null, trunk);
            head = Part("Head", GnomeParts.Head(look.Skin), trunk, new Vector3(0, 0.33f, 0));
            for (int k = 0; k < 2; k++)
            {
                float side = k * 2 - 1;
                upper[k] = Part("Upper arm", null, trunk);
                fore[k] = Part("Forearm", null, trunk);
                feet[k].Leg = Part("Leg", null, fold);
                feet[k].Boot = Part("Boot", null, fold);
                eyes[k] = Part("Eye", GnomeParts.Eye(), head, new Vector3(side * 0.05f, 0.112f, 0.1f), true);
                lids[k] = Part("Lid", GnomeParts.Lid(look.Skin), head, eyes[k].localPosition, true);
                brows[k] = Part("Brow", GnomeParts.Brow(look.Beard, k), head, default, true);
                items[k] = Part("Item", null, trunk);
                itemMesh[k] = items[k].GetComponent<MeshFilter>();
                items[k].gameObject.SetActive(false);
            }
            broom = Part("Broom", GnomeParts.Broom(), trunk);
            broom.gameObject.SetActive(false);

            beard = Part("Beard", null, head, new Vector3(0, 0.05f, 0.095f));
            beardTip = Part("Beard tip", null, beard, new Vector3(0, 0.13f, 0));
            dangles.Add(new Dangle { Bone = beard, Parent = head, Rest = new Vector3(0, -1, 0.42f).normalized, Length = 0.13f, Hertz = 3.4f, Damping = 0.32f, Sag = 0.4f });
            dangles.Add(new Dangle { Bone = beardTip, Parent = beard, Rest = Vector3.up, Length = 0.14f, Hertz = 2.5f, Damping = 0.24f, Sag = 0.45f });

            mouth = Part("Mouth", GnomeParts.Mouth(), beard, new Vector3(0, 0.045f, 0.05f), true);

            badge = Part("Badge", null, trunk, default, true);
            dangles.Add(new Dangle { Bone = badge, Parent = trunk });

            bool hard = look.Extra == 3;
            hat = Part("Hat", null, head);
            Transform top = Part("Hat top", null, hat), tip = Part("Hat tip", null, top, new Vector3(0, 0.14f, 0));
            float flop = seed * 2.4f;
            fall = new Vector3(Mathf.Sin(flop), 0, -0.55f - 0.45f * Mathf.Abs(Mathf.Cos(flop)));
            hatTop = new Dangle { Bone = top, Parent = hat };
            hatTip = new Dangle { Bone = tip, Parent = top, Rest = (Vector3.up + (hard ? new Vector3(0, 0, -0.3f) : fall * 0.95f)).normalized, Length = 0.16f, Hertz = 1.9f, Damping = 0.15f, Sag = 0.42f };

            if (look.Extra == 1) Part("Glasses", GnomeParts.Glasses(), head, default, true);
            if (look.Extra == 2) Part("Headset", GnomeParts.Headset(), head, default, true);
            float s = look.Size, g = look.Girth;
            var hull = new[]
            {
                new Vector3(0, 0.37f, 0), new Vector3(-0.13f, 0.24f, 0), new Vector3(0.13f, 0.24f, 0), new Vector3(0, 0.23f, 0.17f), new Vector3(0, 0.24f, -0.13f),
                new Vector3(0, -0.06f, 0.2f * g), new Vector3(0, -0.06f, -0.2f * g), new Vector3(-0.24f * g, -0.04f, 0), new Vector3(0.24f * g, -0.04f, 0),
                new Vector3(-0.1f, -Middle, 0.07f), new Vector3(0.1f, -Middle, 0.07f), new Vector3(-0.1f, -Middle, -0.09f), new Vector3(0.1f, -Middle, -0.09f)
            };
            for (int i = 0; i < hull.Length; i++) hull[i] *= s;
            Flight = new Rigid(hull, 0.25f * s, 0.42f, 0.55f) { Bumped = Bump };
            Dress(0, 0, 0);
            Snap(Vector2.zero, 0);
        }

        /// <summary>Puts on what was chosen in the wardrobe, whatever the gnome is doing. Only what has changed is touched.
        /// Tells whether anything has.</summary>
        public bool Dress(int newClothes, int newHats, int newBeards)
        {
            if (clothes == newClothes && hats == newHats && beards == newBeards) return false;
            GnomeClothes.Hang hang;
            if (clothes != newClothes)
            {
                clothes = newClothes;
                Wear(barrel, GnomeClothes.Barrel(clothes, Look));
                for (int k = 0; k < 2; k++)
                {
                    Wear(upper[k], GnomeClothes.UpperArm(clothes, Look));
                    Wear(fore[k], GnomeClothes.ForeArm(clothes, Look, k));
                    Wear(feet[k].Leg, GnomeClothes.Leg(clothes, Look));
                    Wear(feet[k].Boot, GnomeClothes.Boot(clothes, Look));
                }
                Wear(badge, GnomeClothes.Badge(clothes, Look, out hang));
                dangles[2].Change(hang);
            }
            if (hats != newHats)
            {
                hats = newHats;
                Wear(hat, GnomeClothes.HatBase(hats, Look));
                Wear(hatTop.Bone, GnomeClothes.HatTop(hats, Look, fall, out hang));
                hatTop.Change(hang);
                Wear(hatTip.Bone, GnomeClothes.HatTip(hats, Look));
            }
            if (beards != newBeards)
            {
                beards = newBeards;
                Wear(beard, GnomeClothes.Beard(beards, Look));
                Wear(beardTip, GnomeClothes.BeardTip(beards, Look));
            }
            return true;

            static void Wear(Transform part, Mesh mesh) { part.GetComponent<MeshFilter>().sharedMesh = mesh; }
        }

        Transform Part(string name, Mesh mesh, Transform parent, Vector3 at = default, bool detail = false)
        {
            Transform t = Kit.Make(name, mesh, parent, at);
            var r = t.GetComponent<MeshRenderer>();
            all.Add(r);
            if (detail) { small.Add(r); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            return t;
        }

        /// <summary>Small parts and shadows are left out when the gnome is only a few pixels tall.</summary>
        public void SetNear(bool value)
        {
            if (near == value) return;
            near = value;
            foreach (Renderer r in all) r.shadowCastingMode = value ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (Renderer r in small) { r.enabled = value; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        }

        // ---- Orders ----

        /// <summary>Puts the gnome somewhere at once, at rest and with its hat on.</summary>
        public void Snap(Vector2 at, float yaw)
        {
            At = at; Yaw = yaw; Velocity = Vector2.zero;
            Air = AirSpeed = 0; Grounded = true; Sinks = Thrown = false;
            leftShare = talk = open = 0;
            Target = Rest(0);
            hip = lean = headTurn = scale = default;
            scale.Value = Vector3.one;
            left = right = default;
            left.Value = Target.Left; right.Value = Target.Right;
            lie = brow = browTilt = default;
            lid = new Spring { Value = 1 };
            Hold(null, null); SetBroom(false);
            for (int k = 0; k < 2; k++) { itemSize[k] = default; items[k].gameObject.SetActive(false); }
            broomSize = default; broom.gameObject.SetActive(false);
            Root.SetPositionAndRotation(new Vector3(at.x, Ground != null ? Ground(at) : 0, at.y), Facing);
            fold.localPosition = Vector3.zero; fold.localRotation = Quaternion.identity; fold.localScale = Vector3.one;
            WearHat();
            foreach (Foot f in feet) { f.Swinging = false; f.World = Home(f); f.Yaw = yaw + f.Side * 12; f.Pitch = 0; }
        }

        /// <summary>Is somewhere else from now on, in the same state.</summary>
        public void Move(Vector2 at, float yaw)
        {
            At = at; Yaw = yaw; Velocity = Vector2.zero;
            foreach (Foot f in feet) { f.Swinging = false; f.World = Home(f); f.Yaw = yaw + f.Side * 12; }
        }

        /// <summary>Standing about: breathing, and the weight going from one leg to the other.</summary>
        public Pose Rest(float clock)
        {
            float sway = Mathf.Sin(clock * 0.8f + phase), g = Look.Girth;
            return new Pose
            {
                Hip = new Vector3(sway * 0.016f, Mathf.Sin(clock * 2.1f) * 0.003f, 0),
                Lean = new Vector3(1, Mathf.Sin(clock * 0.47f + phase) * 4, -sway * 2.2f),
                Head = new Vector3(0, 0, sway * 3),
                Left = new Vector3(-0.23f * g, 0.0f, 0.045f), Right = new Vector3(0.23f * g, 0.0f, 0.045f),
                Swing = 1, Lid = 1, Scale = Vector3.one, Stiff = 1,
                FootLeft = new Vector3(-0.085f, 0.03f, 0.03f), FootRight = new Vector3(0.085f, 0.05f, 0.07f)
            };
        }

        public void Jump(float speed)
        {
            if (!Grounded) return;
            Grounded = false;
            AirSpeed = speed;
            scale.Velocity += new Vector3(-1.1f, 2.6f, -1.1f) * Mathf.Min(1.5f, speed / 2.5f);
            foreach (Foot f in feet) f.Local = new Spring3 { Value = f.Boot.localPosition };
        }

        /// <summary>Throws the whole gnome through the air.</summary>
        public void Throw(Vector3 speed, Vector3 spin)
        {
            Flight.Throw(fold.position + fold.rotation * new Vector3(0, Middle * Look.Size, 0), fold.rotation, speed, spin);
            Thrown = true;
            Grounded = false;
            Velocity = Vector2.zero;
            Air = AirSpeed = 0;
            leftShare = 0;
            lie = default;
            foreach (Foot f in feet) f.Local = new Spring3 { Value = f.Boot.localPosition };
        }

        /// <summary>Hands a thrown body back to the poses. Tells which side is up; the lying pose fits what was seen last.</summary>
        public Landing Settle()
        {
            Vector3 up = Flight.Turn * Vector3.up, ahead = Flight.Turn * Vector3.forward;
            Landing how = up.y > 0.7f ? Landing.Feet : ahead.y < 0 ? Landing.Front : Landing.Back;
            float side = how == Landing.Front ? 1 : -1, tilt = how == Landing.Feet ? 0 : 90 * side;
            Vector3 way = how == Landing.Feet ? ahead : up * side;
            Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            At = new Vector2(Flight.Centre.x, Flight.Centre.z);
            if (how != Landing.Feet) At -= Heading * (side * Middle * Look.Size);
            Thrown = false;
            Grounded = wasLoose = true;
            lie = new Spring { Value = tilt };
            Target.Lie = tilt;
            Vector3 foot = Facing * new Vector3(0, Mathf.Abs(Mathf.Sin(tilt * Mathf.Deg2Rad)) * 0.19f, 0) * Look.Size, seen = Flight.Centre - Flight.Turn * new Vector3(0, Middle * Look.Size, 0);
            leftTurn = Flight.Turn * Quaternion.Inverse(Facing * Quaternion.Euler(tilt, 0, 0));
            leftOver = seen - new Vector3(At.x, Ground != null ? Ground(At) : 0, At.y) - leftTurn * foot;
            leftShare = 1;
            return how;
        }

        void Bump(Vector3 at, float speed)
        {
            // Squashed along the side that hit.
            Vector3 n = Quaternion.Inverse(Flight.Turn) * Vector3.up;
            n = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            float hard = Mathf.Min(1.5f, speed / 3);
            scale.Velocity += (Vector3.one * 1.5f - n * 4.6f) * hard;
            Vector3 jolt = Quaternion.Inverse(Flight.Turn) * Vector3.down * (speed * 0.35f);
            left.Velocity += jolt; right.Velocity += jolt;
            foreach (Foot f in feet) f.Local.Velocity += jolt * 0.5f;
            headTurn.Velocity += new Vector3(jolt.z * 260, 0, -jolt.x * 260);
            if (Bumped != null) Bumped(at, speed);
        }

        /// <summary>Mouth, beard and head move as if speaking.</summary>
        public void Talk(float seconds) { talk = seconds; }

        /// <summary>A shove that the springs swallow again.</summary>
        public void Kick(Vector3 trunkTurn, Vector3 headShove, float squash)
        {
            lean.Velocity += trunkTurn;
            headTurn.Velocity += headShove;
            scale.Velocity += new Vector3(-0.5f, 1, -0.5f) * squash;
        }

        /// <summary>Sets the size directly, for poses that must be there on the very frame.</summary>
        public void Force(Vector3 size, float tilt) { scale = new Spring3 { Value = size }; lie = new Spring { Value = tilt }; }

        public void Hold(Mesh inLeft, Mesh inRight) { itemWanted[0] = inLeft; itemWanted[1] = inRight; }
        public void SetBroom(bool held) { broomWanted = held; }

        public void ThrowHat(float speed)
        {
            if (Hat != HatState.On) return;
            Hat = HatState.Thrown;
            hatLift = 0; hatSpeed = speed; hatTurn = 0;
            // Whole turns, so that it lands the right way up.
            hatSpin = 360 / (2 * speed / Gravity) * (UnityEngine.Random.value < 0.5f ? 1 : -1);
        }

        public void LoseHat(Vector3 velocity)
        {
            if (Hat == HatState.Lost) return;
            Hat = HatState.Lost;
            hat.SetParent(Root.parent, true);
            hatVelocity = velocity;
        }

        /// <summary>The hat flies from where it lies back onto the head.</summary>
        public void ReturnHat()
        {
            if (Hat != HatState.Lost) return;
            Hat = HatState.Returning;
            hatBack = 0; hatFrom = hat.position; hatFromTurn = hat.rotation;
        }

        public void WearHat()
        {
            Hat = HatState.On;
            hat.SetParent(head, false);
            hat.localPosition = HatSeat;
            hat.localRotation = Quaternion.Euler(-13, 0, 0);
            hat.localScale = Vector3.one;
        }

        public Vector3 Hand(int k) { return trunk.TransformPoint(k == 0 ? handLeft : handRight); }

        /// <summary>Head angles that look at a point in the world, as far as the neck allows.</summary>
        public Vector3 TurnTo(Vector3 point)
        {
            Vector3 way = Quaternion.Euler(0, -Yaw, 0) * (point - head.position);
            float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, pitch = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
            Gaze = new Vector2(Mathf.Clamp(yaw, -110, 110), Mathf.Clamp(pitch, -50, 40));
            return new Vector3(Mathf.Clamp(pitch, -38, 28) - lean.Value.x * 0.7f, Mathf.Clamp(yaw, -72, 72) - lean.Value.y, 0);
        }

        // ---- Motion ----

        Quaternion Facing { get { return Quaternion.Euler(0, Yaw, 0); } }

        Vector3 Home(Foot f)
        {
            Vector3 p = new Vector3(At.x, 0, At.y) + Facing * new Vector3(f.Side * 0.09f, 0, 0.065f) * Look.Size;
            return p;
        }

        public void Tick(float dt)
        {
            if (!Grounded)
            {
                AirSpeed -= Gravity * dt;
                Air += AirSpeed * dt;
                if (Air <= 0 && AirSpeed < 0 && !Sinks) Land();
            }
            if (Thrown)
            {
                Flight.Tick(dt);
                At = new Vector2(Flight.Centre.x, Flight.Centre.z);
            }
            float floor = Ground != null ? Ground(At) : 0;
            if (Thrown) Root.SetPositionAndRotation(Flight.Centre - Flight.Turn * new Vector3(0, Middle * Look.Size, 0), Flight.Turn);
            else
            {
                leftShare = Mathf.Max(0, leftShare - dt / 0.35f);
                float share = Kit.Smooth(leftShare);
                Root.SetPositionAndRotation(new Vector3(At.x, floor + Air, At.y) + leftOver * share, Quaternion.Slerp(Quaternion.identity, leftTurn, share) * Facing);
            }

            float s = Target.Stiff;
            Vector3 size = scale.To(Target.Scale, 3.4f * s, 0.34f, dt);
            size = Vector3.Max(size, Vector3.one * 0.05f);
            float tilt = lie.To(Target.Lie, 3 * s, 0.6f, dt);
            fold.localScale = size;
            fold.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(tilt * Mathf.Deg2Rad)) * 0.19f * size.z, 0);
            fold.localRotation = Quaternion.Euler(tilt, 0, 0);

            Feet(dt, floor);
            Vector3 step = Gait();
            Vector3 h = hip.To(Target.Hip, 4.5f * s, 0.5f, dt), l = lean.To(Target.Lean, 4 * s, 0.48f, dt), n = headTurn.To(Target.Head, 3.8f * s, 0.55f, dt);
            float speed = Velocity.magnitude, forward = Vector2.Dot(Velocity, Heading);
            // Waddle: the trunk goes up and over the leg it stands on, while the head stays level.
            float roll = step.x * (8 + speed * 1.2f), twist = step.z * 70 * Target.Swing;
            trunk.localPosition = new Vector3(h.x - step.x * 0.026f, HipHeight + h.y + step.y, h.z);
            trunk.localRotation = Quaternion.Euler(l.x + Mathf.Clamp(forward * 6, -10, 20), l.y + twist, l.z + roll);
            head.localRotation = Quaternion.Euler(n.x - Mathf.Clamp(forward * 5, -8, 16), n.y - twist * 0.8f, n.z - roll * 0.65f);

            breath += dt;
            float air = Mathf.Sin(breath * 2.1f + phase) * 0.012f;
            barrel.localScale = new Vector3(Look.Girth + air, 1 + air * 0.4f, Look.Girth + air * 1.5f);

            float swing = step.z * 0.62f * Target.Swing, lift = speed * 0.012f * Target.Swing;
            handLeft = left.To(Target.Left, 5.5f * s, 0.5f, dt) + new Vector3(0, Mathf.Abs(swing) * 0.35f + lift, swing);
            handRight = right.To(Target.Right, 5.5f * s, 0.5f, dt) + new Vector3(0, Mathf.Abs(swing) * 0.35f + lift, -swing);
            handLeft = Arm(0, handLeft);
            handRight = Arm(1, handRight);

            Items(dt);
            if (Hat != HatState.On) MoveHat(dt);
            // Flattened parts have no room to swing.
            if (size.z > 0.3f && dt > 0)
            {
                float k = Look.Size;
                dangles[0].Tick(k, dt, trunk, 0.155f * Look.Girth);
                dangles[1].Tick(k, dt, trunk, 0.2f * Look.Girth);
                if (near) dangles[2].Tick(k, dt, trunk, 0.18f * Look.Girth);
                hatTop.Tick(k, dt, null, 0);
                hatTip.Tick(k, dt, null, 0);
            }
            if (near) { Speech(dt); Face(dt, n); }
        }

        public Vector2 Heading { get { return new Vector2(Mathf.Sin(Yaw * Mathf.Deg2Rad), Mathf.Cos(Yaw * Mathf.Deg2Rad)); } }

        void Land()
        {
            float speed = -AirSpeed;
            Air = AirSpeed = 0;
            Grounded = true;
            scale.Velocity += new Vector3(1.6f, -3.6f, 1.6f) * Mathf.Min(1.6f, speed / 2.6f);
            foreach (Foot f in feet)
            {
                f.Swinging = false;
                f.World = Root.TransformPoint(f.Boot.localPosition);
                f.World.y = 0;
                f.Yaw = Yaw + f.Side * 12;
                f.Pitch = 0;
            }
            if (Landed != null) Landed(speed);
        }

        void Feet(float dt, float floor)
        {
            Quaternion back = Quaternion.Inverse(Facing);
            float speed = Velocity.magnitude;
            Vector3 v = new Vector3(Velocity.x, 0, Velocity.y);
            if (!Grounded || Target.Loose)
            {
                for (int k = 0; k < 2; k++)
                {
                    Foot f = feet[k];
                    if (Grounded && !wasLoose) f.Local = new Spring3 { Value = f.Boot.localPosition };
                    f.Local.To(k == 0 ? Target.FootLeft : Target.FootRight, 5.5f * Target.Stiff, 0.45f, dt);
                    f.Pitch = Mathf.Lerp(f.Pitch, Target.Loose ? 0 : 18, Kit.Damp(12, dt));
                    f.Boot.localPosition = f.Local.Value;
                    f.Boot.localRotation = Quaternion.Euler(f.Pitch, f.Side * 14, 0);
                    f.Swinging = false;
                    SetLeg(f);
                }
                wasLoose = true;
                return;
            }
            if (wasLoose)
            {
                foreach (Foot f in feet) { f.World = Root.TransformPoint(f.Boot.localPosition); f.World.y = 0; f.Yaw = Yaw + f.Side * 14; }
                wasLoose = false;
            }

            float length = Look.Stride * (0.17f + 0.13f * speed), seconds = Mathf.Clamp(length / Mathf.Max(speed, 0.01f), 0.17f, 0.36f);
            Foot next = null;
            float most = 0;
            foreach (Foot f in feet)
            {
                if (f.Swinging) continue;
                Vector3 off = Home(f) - f.World;
                off.y = 0;
                float gap = speed > 0.25f ? Vector3.Dot(off, v) / speed : off.magnitude;
                float turned = Mathf.Abs(Mathf.DeltaAngle(f.Yaw, Yaw + f.Side * 12));
                float need = Mathf.Max(gap / (speed > 0.25f ? 0.05f : 0.07f), turned / 38, off.magnitude / 0.3f);
                if (need > 1 && need > most) { most = need; next = f; }
            }
            if (next != null)
            {
                Foot other = next == feet[0] ? feet[1] : feet[0];
                // A run lifts one foot before the other is down.
                if (!other.Swinging || speed > 2 && other.T > 0.72f)
                {
                    next.Swinging = true; next.T = 0; next.Seconds = seconds; next.From = next.World; next.FromYaw = next.Yaw;
                }
            }
            // Lands as far ahead as it will later be behind. In a run both feet are in the air for a while, so that is less.
            float lead = Mathf.Lerp(0.5f, 0.34f, speed - 1.4f);
            foreach (Foot f in feet)
            {
                Vector3 p = f.World;
                float height = 0, pitch;
                if (f.Swinging)
                {
                    f.T += dt / f.Seconds;
                    Vector3 to = Home(f) + v * (Mathf.Max(0, 1 - f.T) + lead) * f.Seconds;
                    float t = Mathf.Clamp01(f.T), ease = Mathf.Lerp(t, Kit.Smooth(t), 0.7f);
                    p = Vector3.Lerp(f.From, to, ease);
                    f.World = p;
                    f.Yaw = Mathf.LerpAngle(f.FromYaw, Yaw + f.Side * 12, ease);
                    height = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.8f)) * (0.05f + 0.03f * speed) * Look.Size;
                    // Heel leaves first, toes come up before it lands.
                    pitch = speed < 0.25f ? 0 : Mathf.Lerp(38 + speed * 6, -26, Kit.Smooth(t * 1.25f));
                    if (f.T >= 1)
                    {
                        f.Swinging = false;
                        scale.Velocity += new Vector3(0.22f, -0.5f, 0.22f) * Mathf.Min(1.6f, speed);
                        if (Stepped != null && speed > 0.3f) Stepped(p, Mathf.Clamp01(speed / 3));
                    }
                }
                else
                {
                    // The heel peels off as the body rolls over the planted foot.
                    float behind = Vector3.Dot(Home(f) - f.World, v.normalized);
                    pitch = speed < 0.25f ? 0 : Mathf.Clamp((behind - 0.03f) * 300, 0, 34);
                }
                f.Pitch = Mathf.Lerp(f.Pitch, pitch, Kit.Damp(28, dt));
                p.y = (Ground != null ? Ground(new Vector2(p.x, p.z)) : 0) + height;
                Vector3 local = back * (p - Root.position) / Look.Size;
                // Pitching turns about the ball of the foot, so the heel must not dig in.
                local.y += Mathf.Max(0, -Mathf.Sin(f.Pitch * Mathf.Deg2Rad)) * 0.11f;
                f.Boot.localPosition = local;
                f.Boot.localRotation = Quaternion.Euler(f.Pitch, Mathf.DeltaAngle(Yaw, f.Yaw), 0);
                SetLeg(f);
            }
        }

        /// <summary>x: over which leg the weight is, y: height of the hips, z: how far the right foot is ahead of the left.</summary>
        Vector3 Gait()
        {
            if (!Grounded || Target.Loose) return Vector3.zero;
            float over = 0, up = 0, speed = Velocity.magnitude;
            foreach (Foot f in feet)
                if (f.Swinging) { float w = Mathf.Sin(Mathf.PI * Mathf.Clamp01(f.T)); over += f.Side * w; up += w; }
            float apart = feet[1].Boot.localPosition.z - feet[0].Boot.localPosition.z;
            return new Vector3(over, up * (0.018f + 0.014f * speed) - Mathf.Abs(apart) * 0.1f, apart);
        }

        void SetLeg(Foot f)
        {
            Vector3 top = new Vector3(f.Side * 0.07f, 0.03f, 0), from = trunk.localPosition + trunk.localRotation * top;
            Vector3 ankle = f.Boot.localPosition + f.Boot.localRotation * new Vector3(0, 0.17f, -0.085f), way = ankle - from;
            float length = way.magnitude;
            f.Leg.localPosition = from;
            f.Leg.localRotation = Quaternion.FromToRotation(Vector3.up, way);
            f.Leg.localScale = new Vector3(1, Mathf.Max(0.02f, length), 1);
        }

        /// <summary>Bends the elbow so that the mitten reaches a point. Returns where it really is.</summary>
        Vector3 Arm(int k, Vector3 hand)
        {
            float side = k * 2 - 1;
            Vector3 from = new Vector3(side * 0.15f * Look.Girth, 0.27f, 0.01f), way = hand - from;
            float length = Mathf.Clamp(way.magnitude, 0.07f, (UpperArm + ForeArm) * 0.995f);
            way = way.sqrMagnitude > 1e-8f ? way.normalized : Vector3.down;
            float cos = Mathf.Clamp((UpperArm * UpperArm + length * length - ForeArm * ForeArm) / (2 * UpperArm * length), -1, 1);
            var pole = Vector3.ProjectOnPlane(new Vector3(side * 0.75f, -0.5f, -0.55f), way).normalized;
            Vector3 elbow = from + (way * cos + pole * Mathf.Sqrt(1 - cos * cos)) * UpperArm, end = from + way * length;
            var thumb = new Vector3(-side * 0.35f, 1, 1);
            upper[k].localPosition = from;
            upper[k].localRotation = Quaternion.LookRotation(elbow - from, thumb);
            fore[k].localPosition = elbow;
            fore[k].localRotation = Quaternion.LookRotation(end - elbow, thumb);
            return end;
        }

        void Items(float dt)
        {
            for (int k = 0; k < 2; k++)
            {
                // The old thing shrinks away before the new one pops up.
                bool same = itemMesh[k].sharedMesh == itemWanted[k] && itemWanted[k] != null;
                float size = itemSize[k].To(same ? 1 : 0, same ? 3.5f : 5, same ? 0.4f : 1, dt);
                if (!same && size < 0.05f) { itemMesh[k].sharedMesh = itemWanted[k]; itemSize[k].Value = 0.05f; }
                bool shown = itemMesh[k].sharedMesh != null && size > 0.01f;
                if (items[k].gameObject.activeSelf != shown) items[k].gameObject.SetActive(shown);
                if (!shown) continue;
                items[k].localPosition = k == 0 ? handLeft : handRight;
                items[k].localRotation = k == 0 ? HoldLeft : HoldRight;
                items[k].localScale = Vector3.one * size;
            }
            float b = broomSize.To(broomWanted ? 1 : 0, broomWanted ? 3 : 5, broomWanted ? 0.45f : 1, dt);
            bool on = b > 0.03f;
            if (broom.gameObject.activeSelf != on) broom.gameObject.SetActive(on);
            if (!on) return;
            // The stick runs through both mittens.
            Vector3 way = handLeft - handRight;
            broom.localPosition = handRight;
            broom.localRotation = Quaternion.FromToRotation(Vector3.down, way.sqrMagnitude > 1e-6f ? way : Vector3.down);
            broom.localScale = Vector3.one * b;
        }

        void MoveHat(float dt)
        {
            Vector3 seat = head.TransformPoint(HatSeat);
            if (Hat == HatState.Thrown)
            {
                hatSpeed -= Gravity * dt;
                hatLift += hatSpeed * dt;
                hatTurn += hatSpin * dt;
                if (hatLift <= 0) { WearHat(); HatOn(); return; }
                hat.position = seat + Vector3.up * hatLift;
                hat.rotation = Facing * Quaternion.Euler(-13, 0, hatTurn);
            }
            else if (Hat == HatState.Lost)
            {
                hatVelocity += Vector3.down * Gravity * 0.75f * dt;
                hatVelocity *= 1 - Kit.Damp(0.8f, dt);
                Vector3 p = hat.position + hatVelocity * dt;
                float floor = 0.06f + (Ground != null ? Ground(new Vector2(p.x, p.z)) : 0);
                if (p.y < floor)
                {
                    p.y = floor;
                    hatVelocity = new Vector3(hatVelocity.x * 0.45f, -hatVelocity.y * 0.38f, hatVelocity.z * 0.45f);
                }
                hat.position = p;
                float fast = new Vector2(hatVelocity.x, hatVelocity.z).magnitude;
                hat.Rotate(new Vector3(1, 0.4f, 0), (fast * 170 + Mathf.Abs(hatVelocity.y) * 60) * dt, Space.World);
                if (p.y < floor + 0.02f) hat.rotation = Quaternion.Slerp(hat.rotation, Quaternion.FromToRotation(hat.up, Vector3.ProjectOnPlane(hat.up, Vector3.up) + Vector3.up * 0.55f) * hat.rotation, Kit.Damp(6, dt));
            }
            else
            {
                hatBack += dt / 0.42f;
                float t = Kit.Smooth(hatBack);
                hat.position = Vector3.Lerp(hatFrom, seat, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.38f;
                hat.rotation = Quaternion.Slerp(hatFromTurn, head.rotation * Quaternion.Euler(-13, 0, 0), t);
                if (hatBack >= 1) { WearHat(); HatOn(); }
            }
        }

        /// <summary>The hat lands on the head and pushes the gnome into its boots.</summary>
        void HatOn()
        {
            Kick(Vector3.zero, new Vector3(160, 0, 0), -2.2f);
            hatTop.Kick(Vector3.down * 1.5f);
            hatTip.Kick(Vector3.down * 2.5f);
        }

        void Speech(float dt)
        {
            talk -= dt;
            // Syllables of different lengths, now and then a pause.
            float wide = talk > 0 ? Mathf.Clamp01(Mathf.Abs(Mathf.Sin(talk * 15 + phase)) * 1.3f - 0.25f * (1 + Mathf.Sin(talk * 6.3f))) : 0;
            open = Mathf.Lerp(open, wide, Kit.Damp(28, dt));
            bool shown = open > 0.06f;
            if (mouth.gameObject.activeSelf != shown) mouth.gameObject.SetActive(shown);
            mouth.localScale = new Vector3(1.1f - open * 0.25f, open, 1);
            beard.localPosition = new Vector3(0, 0.05f - open * 0.022f, 0.095f);
            if (talk > 0) { dangles[1].Kick(Vector3.down * ((wide - open) * dt * 60)); headTurn.Velocity.x -= (wide - open) * dt * 1500; }
        }

        void Face(float dt, Vector3 turned)
        {
            blinkIn -= dt;
            if (blinkIn < 0) blinkIn = UnityEngine.Random.value < 0.2f ? 0.22f : UnityEngine.Random.Range(1.6f, 4.8f);
            blink = blinkIn < 0.13f ? 0 : 1;
            float open = lid.To(Mathf.Min(Target.Lid, blink * 2), 11, 0.75f, dt);
            float up = brow.To(Target.Brow, 5, 0.5f, dt), slant = browTilt.To(Target.BrowTilt, 5, 0.5f, dt);
            float x = eyeX.To(Mathf.Clamp(Gaze.x - turned.y, -28, 28), 8, 0.9f, dt), y = eyeY.To(Mathf.Clamp(Gaze.y - turned.x, -18, 18), 8, 0.9f, dt);
            for (int k = 0; k < 2; k++)
            {
                float side = k * 2 - 1;
                eyes[k].localRotation = Quaternion.Euler(y, x, 0);
                lids[k].localRotation = Quaternion.Euler(Mathf.LerpUnclamped(84, -44, open), 0, side * -6);
                brows[k].localPosition = new Vector3(side * 0.056f, 0.162f + up, 0.128f);
                brows[k].localRotation = Quaternion.Euler(0, side * 24, -side * (slant + 7));
            }
        }
    }

    /// <summary>The shapes of a gnome and of the things it carries. Every mesh is built once and shared.</summary>
    public static class GnomeParts
    {
        static readonly Dictionary<int, Mesh> made = new Dictionary<int, Mesh>();

        static readonly int[] Coats = { 0x2F6E78, 0x3D4F86, 0x4E7A3E, 0x8A3344, 0x7A5A34 };
        static readonly int[] Vests = { 0xFF6A1C, 0xD8EE2E };
        internal static readonly int[] Hats = { 0xC8262F, 0x2F8A57, 0x3565B5, 0xE09A22, 0x8E3FA0, 0xD9D3C6 };
        static readonly int[] Beards = { 0xF1ECE2, 0xC96A2A, 0x6A4329, 0x9FA3AD, 0xE2B764 };
        static readonly int[] Rubber = { 0xE8B51E, 0x2F7A4A, 0xB92F2F, 0x2C3040 };
        static readonly int[] Skins = { 0xE9AE88, 0xC98660, 0x8E5A3C };
        const int Trousers = 0x3B3F52;

        internal static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        internal static Vector2 P(float r, float y) { return new Vector2(r, y); }
        internal static Quaternion R(float x, float y, float z) { return Quaternion.Euler(x, y, z); }
        internal static Paint Cloth(int hex) { return Paint.Wool(hex).Scaled(2.2f); }
        internal static Paint Hair(int beard) { Paint p = Paint.Needles(Beards[beard % Beards.Length]).Scaled(2.6f); p.Detail = 0.35f; return p; }
        internal static Paint Skin(int i) { return Paint.Plain(Skins[i % Skins.Length], 0.35f); }

        /// <summary>Makes the things that gnomes only pick up later.</summary>
        public static void Warm()
        {
            Snowball(); Torch(); Parachute(); Clipboard(); Pencil(); Ladder(); Pointer(); Mug(); Bubble(); Easel(); Supplies(); Puddle();
            for (int i = 0; i < 3; i++) Gift(i);
            for (int i = 0; i < 2; i++) Sheet(i);
            for (int i = 0; i < 5; i++) CratePanel(i);
        }

        /// <summary>Skin is for shapes that show some of it.</summary>
        internal static Mesh Once(int part, int variant, string name, Action<MeshBuilder> draw, int skin = 0)
        {
            Mesh mesh;
            int key = (part * 100 + skin) * 1000 + variant;
            if (made.TryGetValue(key, out mesh)) return mesh;
            var m = new MeshBuilder();
            draw(m);
            return made[key] = m.Build(name);
        }

        public static Mesh Barrel(int coat, int vest)
        {
            return Once(1, coat * 10 + vest, "Gnome barrel", m =>
            {
                Paint cloth = Cloth(Coats[coat]), loud = Paint.Plain(Vests[vest], 0.25f), shine = Paint.Light(0xDDE6F0, 0.22f), dark = Paint.Plain(0x2A2420, 0.5f);
                loud.Glow = 0.06f;
                m.Lathe(Vector3.zero, new[] { P(0, -0.03f), P(0.15f, -0.075f), P(0.178f, -0.08f), P(0.19f, -0.065f), P(0.192f, 0), P(0.198f, 0.05f), P(0.196f, 0.12f), P(0.184f, 0.19f), P(0.16f, 0.255f), P(0.125f, 0.305f), P(0.075f, 0.335f), P(0, 0.34f) }, cloth, 28);
                m.Lathe(Vector3.zero, new[] { P(0.194f, 0.045f), P(0.21f, 0.05f), P(0.211f, 0.075f), P(0.208f, 0.125f), P(0.195f, 0.195f), P(0.171f, 0.26f), P(0.136f, 0.31f), P(0.115f, 0.322f), P(0.11f, 0.3f) }, loud, 28);
                m.Lathe(Vector3.zero, new[] { P(0.2f, 0.083f), P(0.2145f, 0.084f), P(0.213f, 0.112f), P(0.2f, 0.113f) }, shine, 28);
                m.Lathe(Vector3.zero, new[] { P(0.19f, 0.168f), P(0.2055f, 0.169f), P(0.199f, 0.194f), P(0.186f, 0.195f) }, shine, 28);
                m.Box(V(0, 0.14f, 0.2f), V(0.03f, 0.2f, 0.03f), dark, 0.008f, R(-9, 0, 0));
                m.Lathe(Vector3.zero, new[] { P(0.18f, 0.005f), P(0.203f, 0.007f), P(0.206f, 0.022f), P(0.203f, 0.038f), P(0.18f, 0.04f) }, dark, 28);
                m.Box(V(0, 0.022f, 0.205f), V(0.062f, 0.052f, 0.016f), Paint.Steel(0xD9A441), 0.006f).Box(V(0, 0.022f, 0.212f), V(0.036f, 0.028f, 0.01f), dark, 0.003f);
                // Big coat pockets and a scarf.
                foreach (int x in new[] { -1, 1 }) m.Box(R(0, x * 42, 0) * V(0, -0.03f, 0.194f), V(0.075f, 0.055f, 0.02f), cloth, 0.008f, R(0, x * 42, 0));
                m.Lathe(V(0, 0.3f, 0), new[] { P(0.08f, -0.015f), P(0.13f, -0.022f), P(0.15f, 0), P(0.135f, 0.03f), P(0.08f, 0.04f) }, Paint.Plaid(Hats[(coat * 2 + vest) % Hats.Length]).Scaled(2), 22);
                foreach (int x in new[] { -1, 1 }) m.Tube(new[] { V(x * 0.1f, 0.325f, 0.07f), V(x * 0.095f, 0.25f, 0.165f), V(0.075f + x * 0.012f, 0.175f, 0.2f) }, 0.006f, 0.006f, Paint.Plain(0x2455C8, 0.4f), 6, 5);
            });
        }

        public static Mesh UpperArm(int coat) { return Once(2, coat, "Gnome upper arm", m => m.Tube(new[] { Vector3.zero, V(0, 0, 0.165f) }, 0.062f, 0.05f, Cloth(Coats[coat]), 14, 3)); }

        public static Mesh ForeArm(int coat, int side)
        {
            return Once(3, coat * 2 + side, "Gnome forearm", m =>
            {
                Paint mitten = Paint.Wool(0xD23B3B).Scaled(3);
                m.Tube(new[] { Vector3.zero, V(0, 0, 0.1f) }, 0.05f, 0.052f, Cloth(Coats[coat]), 14, 3);
                m.Lathe(V(0, 0, 0.095f), new[] { P(0.03f, 0), P(0.058f, 0.002f), P(0.064f, 0.014f), P(0.06f, 0.03f), P(0.04f, 0.034f) }, Paint.Wool(0xEFE8DA).Scaled(3), 16, R(90, 0, 0));
                m.Ball(V(0, 0, 0.175f), V(0.052f, 0.043f, 0.064f), mitten, 3);
                m.Ball(V(side == 0 ? 0.02f : -0.02f, 0.045f, 0.155f), V(0.021f, 0.034f, 0.024f), mitten, 2, 0, 1, R(25, 0, side == 0 ? -25 : 25));
            });
        }

        /// <summary>One metre long; it is stretched between hip and boot.</summary>
        public static Mesh Leg()
        {
            return Once(4, 0, "Gnome leg", m => m.Lathe(Vector3.zero, new[] { P(0, 0), P(0.062f, 0.02f), P(0.06f, 0.5f), P(0.052f, 1), P(0, 1) }, Cloth(Trousers), 14));
        }

        /// <summary>Stands with the ball of the foot at the origin.</summary>
        public static Mesh Boot(int colour)
        {
            return Once(5, colour, "Gnome boot", m =>
            {
                Paint rubber = Paint.Plain(Rubber[colour], 0.72f), sole = Paint.Plain(0x24221F, 0.3f);
                m.At(Vector3.zero, null, 1.2f);
                m.Lathe(V(0, 0, 0.012f), new[] { P(0, 0), P(0.056f, 0), P(0.064f, 0.008f), P(0.064f, 0.024f), P(0.05f, 0.034f), P(0, 0.034f) }, sole, 20);
                m.Box(V(0, 0.017f, -0.055f), V(0.1f, 0.034f, 0.12f), sole, 0.014f);
                m.Ball(V(0, 0.054f, 0.012f), V(0.061f, 0.05f, 0.073f), rubber, 3);
                m.Ball(V(0, 0.058f, -0.05f), V(0.055f, 0.05f, 0.075f), rubber, 3);
                m.Lathe(V(0, 0.05f, -0.07f), new[] { P(0.03f, -0.02f), P(0.052f, 0), P(0.052f, 0.05f), P(0.06f, 0.098f), P(0.068f, 0.1f), P(0.07f, 0.115f), P(0.066f, 0.13f), P(0.052f, 0.13f), P(0.048f, 0.1f), P(0, 0.095f) }, rubber, 20);
                m.Box(V(0, 0.045f, 0.074f), V(0.062f, 0.03f, 0.02f), sole, 0.009f);
            });
        }

        public static Mesh Head(int skin)
        {
            return Once(6, skin, "Gnome head", m =>
            {
                Paint s = Skin(skin), red = s;
                Color32 c = s.Tint;
                red.Tint = Color32.Lerp(c, new Color32(0xE0, 0x4A, 0x3C, 255), 0.42f);
                m.Ball(V(0, 0.09f, 0), V(0.137f, 0.13f, 0.122f), s, 3);
                m.Ball(V(0, 0.07f, 0.15f), V(0.052f, 0.047f, 0.054f), red, 3);
                foreach (int x in new[] { -1, 1 })
                {
                    m.Ball(V(x * 0.078f, 0.062f, 0.082f), V(0.042f, 0.036f, 0.034f), red, 2);
                    m.Ball(V(x * 0.143f, 0.085f, -0.005f), V(0.02f, 0.043f, 0.032f), s, 2, 0, 1, R(0, 0, x * -14));
                    m.Ball(V(x * 0.153f, 0.085f, 0.003f), V(0.012f, 0.026f, 0.018f), red, 2, 0, 1, R(0, 0, x * -14));
                }
                // What the hat hides: three brave hairs.
                for (int i = -1; i <= 1; i++) m.Tube(new[] { V(i * 0.012f, 0.215f, -0.01f), V(i * 0.022f, 0.245f, -0.015f), V(i * 0.045f, 0.262f, -0.03f) }, 0.004f, 0.002f, Paint.Plain(0x6A4329), 6, 4);
            });
        }

        public static Mesh Eye()
        {
            return Once(7, 0, "Gnome eye", m =>
            {
                Paint white = Paint.Plain(0xF7F3EA, 0.8f);
                white.Glow = 0.1f;
                m.Ball(Vector3.zero, 0.041f, white, 3).Ball(V(0, 0, 0.0255f), V(0.022f, 0.0245f, 0.018f), Paint.Plain(0x17130F, 0.9f), 2);
                m.Ball(V(0.008f, 0.01f, 0.037f), 0.0055f, Paint.Light(0xFFFFFF, 1), 1);
            });
        }

        public static Mesh Lid(int skin)
        {
            return Once(8, skin, "Gnome eyelid", m => m.Lathe(Vector3.zero, new[] { P(0.034f, -0.006f), P(0.0455f, -0.003f), P(0.0445f, 0.011f), P(0.0395f, 0.022f), P(0.029f, 0.035f), P(0.015f, 0.042f), P(0, 0.0445f) }, Skin(skin), 18));
        }

        public static Mesh Brow(int beard, int side)
        {
            float s = side * 2 - 1;
            return Once(9, beard * 2 + side, "Gnome brow", m => m.Tube(new[] { V(-s * 0.032f, -0.004f, 0), V(0, 0.007f, 0.008f), V(s * 0.04f, -0.008f, -0.006f) }, 0.014f, 0.008f, Hair(beard), 8, 4));
        }

        /// <summary>Lies on the beard, whose bone points down. Closed when its height is 0.</summary>
        public static Mesh Mouth()
        {
            return Once(35, 0, "Mouth", m => m.Ball(Vector3.zero, V(0.042f, 0.034f, 0.026f), Paint.Plain(0x3A0F12, 0.6f), 3).Ball(V(0, 0.014f, 0.012f), V(0.026f, 0.014f, 0.016f), Paint.Plain(0xD0525A, 0.7f), 2));
        }

        /// <summary>Moustache and upper beard. The bone runs along +Y, away from the chin.</summary>
        public static Mesh Beard(int colour, int shape)
        {
            return Once(10, colour * 10 + shape, "Gnome beard", m => DrawBeard(m, colour, shape));
        }

        internal static void DrawBeard(MeshBuilder m, int colour, int shape)
        {
            Paint hair = Hair(colour);
            foreach (int x in new[] { -1, 1 })
            {
                m.Tube(new[] { V(x * 0.01f, -0.012f, 0.048f), V(x * 0.055f, 0, 0.044f), V(x * 0.1f, 0.018f, 0.02f), V(x * 0.128f, -0.006f, 0.006f) }, 0.028f, 0.009f, hair, 12, 4);
                // Side whiskers up to the ears.
                m.Tube(new[] { V(x * 0.128f, -0.055f, -0.075f), V(x * 0.118f, 0.02f, -0.045f), V(x * 0.075f, 0.075f, -0.012f) }, 0.026f, 0.04f, hair, 10, 4);
            }
            float wide = shape == 1 ? 0.135f : 0.115f;
            m.Ball(V(0, 0.05f, 0.006f), V(wide, 0.095f, 0.062f), hair, 3, 0.06f, 5);
            m.Ball(V(0, 0.115f, 0.004f), V(wide * 0.92f, 0.075f, 0.056f), hair, 3, 0.07f, 5);
        }

        public static Mesh BeardTip(int colour, int shape)
        {
            return Once(11, colour * 10 + shape, "Gnome beard tip", m => DrawBeardTip(m, colour, shape));
        }

        internal static void DrawBeardTip(MeshBuilder m, int colour, int shape)
        {
            Paint hair = Hair(colour);
            if (shape == 0)
            {
                m.Ball(V(0, 0.02f, 0), V(0.098f, 0.075f, 0.05f), hair, 3, 0.07f, 5);
                foreach (int x in new[] { -1, 0, 1 }) m.Tube(new[] { V(x * 0.05f, 0, 0), V(x * 0.032f, 0.075f, -0.004f), V(x * 0.012f, 0.15f - Mathf.Abs(x) * 0.02f, 0.006f) }, 0.042f, 0.007f, hair, 10, 4);
            }
            else if (shape == 1) m.Ball(V(0, 0.015f, 0), V(0.118f, 0.085f, 0.058f), hair, 3, 0.09f, 6);
            else
                foreach (int x in new[] { -1, 1 })
                {
                    // Two braids with ribbons.
                    for (int i = 0; i < 4; i++) m.Ball(V(x * (0.046f + i * 0.004f), -0.005f + i * 0.042f, 0), V(0.043f - i * 0.005f, 0.032f, 0.036f - i * 0.004f), hair, 2, 0.05f, 5);
                    m.Lathe(V(x * 0.06f, 0.142f, 0), new[] { P(0.012f, 0), P(0.024f, 0.003f), P(0.024f, 0.015f), P(0.012f, 0.018f) }, Paint.Plain(Hats[(colour + 1) % 5]), 12);
                    m.Ball(V(x * 0.061f, 0.175f, 0), V(0.022f, 0.026f, 0.018f), hair, 2, 0.1f, 6);
                }
        }

        public static Mesh HatBase(int colour, bool hard)
        {
            return Once(12, colour * 2 + (hard ? 1 : 0), "Gnome hat", m =>
            {
                Paint felt = Cloth(Hats[colour]), band = Paint.Wool(0xEFE8DA).Scaled(3);
                if (!hard)
                {
                    m.Lathe(Vector3.zero, new[] { P(0.12f, -0.02f), P(0.146f, -0.03f), P(0.166f, -0.016f), P(0.17f, 0.006f), P(0.16f, 0.026f), P(0.138f, 0.032f) }, band, 26);
                    m.Lathe(Vector3.zero, new[] { P(0.148f, 0.02f), P(0.142f, 0.05f), P(0.128f, 0.09f), P(0.113f, 0.12f), P(0.1f, 0.15f), P(0.07f, 0.185f), P(0, 0.2f) }, felt, 24);
                    m.Box(V(0.06f, 0.075f, 0.118f), V(0.05f, 0.045f, 0.012f), Paint.Plaid(Hats[(colour + 2) % Hats.Length]).Scaled(2), 0.005f, R(-20, 26, 8));
                    return;
                }
                DrawShell(m, 0xF2C416);
            });
        }

        internal static void DrawShell(MeshBuilder m, int colour)
        {
            Paint shell = Paint.Plain(colour, 0.75f);
            m.Lathe(Vector3.zero, new[] { P(0, -0.004f), P(0.13f, -0.012f), P(0.176f, -0.016f), P(0.182f, -0.008f), P(0.158f, 0.004f), P(0.156f, 0.04f), P(0.14f, 0.085f), P(0.105f, 0.12f), P(0.055f, 0.138f), P(0, 0.142f) }, shell, 28);
            m.Ball(V(0, -0.01f, 0.125f), V(0.115f, 0.012f, 0.085f), shell, 2);
            foreach (int x in new[] { -1, 0, 1 })
                m.Tube(new[] { V(x * 0.045f, 0.03f, 0.152f), V(x * 0.042f, 0.105f, 0.095f), V(x * 0.04f, 0.14f, 0), V(x * 0.042f, 0.105f, -0.095f), V(x * 0.045f, 0.03f, -0.152f) }, 0.012f, 0.012f, shell, 8, 4);
            m.Lathe(V(0, 0.055f, 0.15f), new[] { P(0, 0), P(0.032f, 0), P(0.036f, 0.01f), P(0.032f, 0.03f), P(0, 0.034f) }, Paint.Steel(0x3A3D46), 16, R(90, 0, 0));
            m.Ball(V(0, 0.055f, 0.178f), V(0.028f, 0.028f, 0.012f), Paint.Light(0xFFE2A0, 5), 2);
        }

        public static Mesh HatTop(int colour)
        {
            return Once(13, colour, "Gnome hat top", m =>
            {
                Paint felt = Cloth(Hats[colour]);
                m.Tube(new[] { Vector3.zero, V(0, 0.07f, 0), V(0, 0.14f, 0) }, 0.102f, 0.072f, felt, 20, 3);
                // A crease in the felt.
                m.Lathe(V(0, 0.05f, 0), new[] { P(0.08f, -0.018f), P(0.1f, -0.008f), P(0.098f, 0.01f), P(0.08f, 0.018f) }, felt, 20, R(9, 0, 5));
            });
        }

        public static Mesh HatTip(int colour)
        {
            return Once(14, colour, "Gnome hat tip", m =>
            {
                m.Tube(new[] { Vector3.zero, V(0, 0.07f, 0.004f), V(0, 0.15f, 0) }, 0.072f, 0.03f, Cloth(Hats[colour]), 18, 3);
                if (colour % 2 == 0) m.Ball(V(0, 0.185f, 0), 0.044f, Paint.Wool(0xF3EFE6).Scaled(4), 3, 0.1f, 6);
                else
                {
                    Paint brass = Paint.Steel(0xE3B04A);
                    m.Lathe(V(0, 0.225f, 0), new[] { P(0, 0), P(0.012f, 0), P(0.042f, 0.002f), P(0.044f, 0.01f), P(0.032f, 0.028f), P(0.025f, 0.05f), P(0, 0.06f) }, brass, 18);
                    m.Ball(V(0, 0.222f, 0), 0.012f, brass, 2);
                }
            });
        }

        public static Mesh Glasses()
        {
            return Once(15, 0, "Glasses", m =>
            {
                Paint frame = Paint.Plain(0x1C1A1E, 0.8f);
                foreach (int x in new[] { -1, 1 })
                {
                    var ring = new Vector3[13];
                    for (int i = 0; i < 13; i++) { float a = i * Mathf.PI / 6; ring[i] = V(x * 0.053f + Mathf.Cos(a) * 0.046f, 0.112f + Mathf.Sin(a) * 0.043f, 0.142f - Mathf.Abs(Mathf.Cos(a) * x + 1) * 0.008f); }
                    m.Tube(ring, 0.0065f, 0.0065f, frame, 7, 2);
                    m.Tube(new[] { V(x * 0.098f, 0.115f, 0.128f), V(x * 0.148f, 0.115f, 0.06f), V(x * 0.15f, 0.11f, -0.01f) }, 0.006f, 0.006f, frame, 6, 3);
                }
                m.Tube(new[] { V(-0.012f, 0.12f, 0.14f), V(0, 0.126f, 0.145f), V(0.012f, 0.12f, 0.14f) }, 0.006f, 0.006f, frame, 6, 2);
            });
        }

        public static Mesh Headset()
        {
            return Once(16, 0, "Headset", m =>
            {
                Paint black = Paint.Plain(0x23252C, 0.6f);
                foreach (int x in new[] { -1, 1 })
                {
                    m.Cylinder(V(x * 0.135f, 0.09f, 0), 0.043f, 0.038f, 0.035f, black, 18, R(0, 0, x * -90));
                    m.Tube(new[] { V(x * 0.158f, 0.1f, 0), V(x * 0.16f, 0.16f, -0.006f), V(x * 0.14f, 0.2f, -0.01f) }, 0.009f, 0.009f, black, 8, 3);
                }
                m.Tube(new[] { V(-0.165f, 0.08f, 0.01f), V(-0.155f, 0.03f, 0.1f), V(-0.075f, 0.022f, 0.175f) }, 0.006f, 0.006f, black, 7, 5);
                m.Ball(V(-0.066f, 0.022f, 0.18f), 0.017f, black, 2).Ball(V(-0.172f, 0.09f, 0.012f), 0.008f, Paint.Light(0x40FF70, 4), 1);
            });
        }

        /// <summary>The badge, or a tie for those with ambitions. It hangs along +Y.</summary>
        public static Mesh Badge(bool tie)
        {
            return Once(17, tie ? 1 : 0, "Badge", m =>
            {
                if (tie)
                {
                    Paint silk = Paint.Plain(0xB3262E, 0.6f);
                    m.Slab(V(0, 0, 0.0f), new[] { P(-0.018f, -0.012f), P(-0.012f, 0.02f), P(-0.034f, 0.15f), P(0, 0.19f), P(0.034f, 0.15f), P(0.012f, 0.02f), P(0.018f, -0.012f) }, 0.014f, silk, 0.004f);
                    return;
                }
                m.Box(V(0, 0.055f, 0), V(0.064f, 0.09f, 0.009f), Paint.Plain(0xF4F2EC, 0.7f), 0.004f);
                foreach (int z in new[] { -1, 1 })
                {
                    m.Box(V(0, 0.026f, z * 0.005f), V(0.058f, 0.016f, 0.003f), Paint.Plain(0xB3262E), 0);
                    m.Box(V(-0.012f, 0.056f, z * 0.005f), V(0.026f, 0.032f, 0.003f), Paint.Plain(0x7FA8C9), 0).Box(V(0, 0.086f, z * 0.005f), V(0.046f, 0.006f, 0.003f), Paint.Plain(0x44464E), 0);
                }
                m.Cylinder(V(0, -0.012f, 0), 0.006f, 0.006f, 0.028f, Paint.Steel(), 8);
            });
        }

        // ---- Things to carry ----

        /// <summary>Held by the upper hand at the origin, bristles down.</summary>
        public static Mesh Broom()
        {
            return Once(20, 0, "Broom", m =>
            {
                m.Cylinder(V(0, -0.47f, 0), 0.0125f, 0.0125f, 0.6f, Paint.Plain(0xB98A52, 0.4f), 10).Ball(V(0, 0.13f, 0), 0.017f, Paint.Plain(0xB3262E), 2);
                m.Lathe(V(0, -0.5f, 0), new[] { P(0.028f, 0), P(0.032f, 0.02f), P(0.018f, 0.06f), P(0.012f, 0.062f) }, Paint.Plain(0xB3262E), 14);
                var straw = Paint.Needles(0xD6A955).Scaled(2);
                for (int i = 0; i < 11; i++)
                {
                    float a = i * 2.4f, r = 0.02f + 0.045f * Mathf.Sqrt(i / 11f);
                    m.Tube(new[] { V(Mathf.Cos(a) * 0.016f, -0.49f, Mathf.Sin(a) * 0.012f), V(Mathf.Cos(a) * r * 1.5f, -0.62f, Mathf.Sin(a) * r * 0.75f) }, 0.014f, 0.007f, straw, 6, 2);
                }
            });
        }

        /// <summary>Lies in the palm: up is the paper side, the far edge is +Z.</summary>
        public static Mesh Clipboard()
        {
            return Once(21, 0, "Clipboard", m =>
            {
                m.Box(V(0, 0.012f, 0.05f), V(0.15f, 0.012f, 0.2f), Paint.Wood(0x8A5A34), 0.004f).Box(V(0, 0.02f, 0.044f), V(0.13f, 0.006f, 0.17f), Paint.Plain(0xF7F4EA), 0.002f);
                m.Box(V(0, 0.027f, 0.138f), V(0.06f, 0.016f, 0.024f), Paint.Steel(), 0.005f);
                for (int i = 0; i < 5; i++)
                {
                    m.Box(V(0.012f, 0.0235f, 0.105f - i * 0.028f), V(0.075f, 0.002f, 0.006f), Paint.Plain(0x5A5F6C), 0);
                    m.Box(V(-0.044f, 0.0235f, 0.105f - i * 0.028f), V(0.013f, 0.003f, 0.013f), Paint.Plain(i < 3 ? 0x2F9A55 : 0xC8262F), 0);
                }
            });
        }

        public static Mesh Pencil()
        {
            return Once(22, 0, "Pencil", m => m.Cylinder(V(0, -0.05f, 0), 0.008f, 0.008f, 0.12f, Paint.Plain(0xE8B51E), 8).Cylinder(V(0, -0.075f, 0), 0.001f, 0.008f, 0.026f, Paint.Plain(0xE5C79A), 8).Ball(V(0, 0.075f, 0), 0.01f, Paint.Plain(0xE07A8A), 1));
        }

        public static Mesh Mug()
        {
            return Once(23, 0, "Mug", m =>
            {
                Paint pot = Paint.Plain(0xF2EFE6, 0.8f);
                m.Lathe(V(0, -0.02f, 0.012f), new[] { P(0, 0), P(0.036f, 0), P(0.042f, 0.008f), P(0.044f, 0.09f), P(0.041f, 0.093f), P(0.036f, 0.088f), P(0.034f, 0.07f), P(0, 0.07f) }, pot, 18);
                m.Lathe(V(0, 0.02f, 0.012f), new[] { P(0.04f, 0), P(0.0455f, 0.001f), P(0.0457f, 0.02f), P(0.04f, 0.021f) }, Paint.Plain(0xB3262E), 18);
                m.Cylinder(V(0, 0.046f, 0.012f), 0.035f, 0.035f, 0.008f, Paint.Plain(0x3B2115, 0.9f), 16);
            });
        }

        public static Mesh Pointer()
        {
            return Once(24, 0, "Pointer", m => m.Cylinder(V(0, -0.05f, 0), 0.012f, 0.005f, 0.52f, Paint.Plain(0xD8C39A), 8).Ball(V(0, 0.475f, 0), 0.016f, Paint.Plain(0xC8262F, 0.7f), 2));
        }

        /// <summary>A stick with a burning rag.</summary>
        public static Mesh Torch()
        {
            return Once(36, 0, "Torch", m =>
            {
                m.Cylinder(V(0, -0.1f, 0), 0.014f, 0.018f, 0.36f, Paint.Plain(0x7A5230), 8);
                m.Ball(V(0, 0.27f, 0), V(0.035f, 0.045f, 0.035f), Paint.Wool(0x3A2A22), 2, 0.1f, 5);
                m.Ball(V(0, 0.31f, 0), V(0.026f, 0.05f, 0.026f), Paint.Light(0xFF9A3C, 5), 2, 0.12f, 4);
            });
        }

        /// <summary>The company's cheapest parachute: radius 1.6 m, strings meet at the origin.</summary>
        public static Mesh Parachute()
        {
            return Once(37, 0, "Parachute", m =>
            {
                Paint red = Cloth(0xC8262F), white = Cloth(0xF1ECE2);
                const int gores = 12;
                for (int i = 0; i < gores; i++)
                    for (int k = 0; k < 6; k++)
                    {
                        Vector3 a = Dome(i, k), b = Dome(i, k + 1), c = Dome(i + 1, k + 1), d = Dome(i + 1, k);
                        Paint p = i % 2 == 0 ? red : white;
                        m.Quad(a, b, c, d, p);
                        m.Quad(d, c, b, a, p);
                    }
                for (int i = 0; i < gores; i += 2) m.Tube(new[] { Vector3.zero, Dome(i, 0) }, 0.012f, 0.012f, Paint.Plain(0xD8C39A), 5, 1);
                // One patch, sewn on with love.
                m.Box(Dome(1, 3) * 1.01f, V(0.34f, 0.3f, 0.03f), Paint.Plaid(0x2F7A4A), 0.01f, Quaternion.LookRotation(Dome(1, 3) - V(0, 1.4f, 0)));

                Vector3 Dome(int i, int k)
                {
                    float a = i * Mathf.PI * 2 / gores, up = k / 6f * Mathf.PI * 0.5f;
                    return V(Mathf.Sin(a) * Mathf.Cos(up) * 1.6f, 2.1f + Mathf.Sin(up) * 1.05f - (k == 0 && i % 2 == 0 ? 0.1f : 0), Mathf.Cos(a) * Mathf.Cos(up) * 1.6f);
                }
            });
        }

        /// <summary>Gift box standing on its foot. The first is the largest.</summary>
        public static Mesh Gift(int i)
        {
            return Once(25, i, "Gift", m =>
            {
                Vector3 s = i == 0 ? V(0.34f, 0.2f, 0.3f) : i == 1 ? V(0.26f, 0.17f, 0.24f) : V(0.18f, 0.15f, 0.17f);
                int paper = i == 0 ? 0x2F7A4A : i == 1 ? 0xB3262E : 0x3565B5, ribbon = i == 0 ? 0xE8C25A : i == 1 ? 0xF2EFE6 : 0xF08A2A;
                Paint band = Paint.Plain(ribbon, 0.7f);
                m.Box(V(0, s.y * 0.5f, 0), s, Paint.Plain(paper, 0.55f), 0.014f);
                m.Box(V(0, s.y * 0.5f, 0), V(0.035f, s.y + 0.006f, s.z + 0.006f), band, 0.012f).Box(V(0, s.y * 0.5f, 0), V(s.x + 0.006f, s.y + 0.006f, 0.035f), band, 0.012f);
                if (i < 2) return;
                foreach (int x in new[] { -1, 1 }) m.Tube(new[] { V(0, s.y, 0), V(x * 0.04f, s.y + 0.045f, 0.01f), V(x * 0.065f, s.y + 0.02f, 0), V(0, s.y + 0.005f, 0) }, 0.012f, 0.01f, band, 8, 4);
            });
        }

        public static Mesh Snowball() { return Once(26, 0, "Small snowball", m => m.Ball(Vector3.zero, 1, Paint.Snow(), 3, 0.06f, 2.5f)); }

        /// <summary>Lies along Z from its middle, rungs upright.</summary>
        public static Mesh Ladder()
        {
            return Once(27, 0, "Ladder", m =>
            {
                Paint wood = Paint.Wood(0xB07A45).Scaled(2);
                foreach (int y in new[] { -1, 1 }) m.Box(V(0, y * 0.13f, 0), V(0.035f, 0.05f, 2.1f), wood, 0.01f);
                for (int i = 0; i < 8; i++) m.Cylinder(V(0, -0.14f, -0.91f + i * 0.26f), 0.015f, 0.015f, 0.28f, wood, 10);
                foreach (int z in new[] { -1, 1 }) m.Box(V(0, -0.13f, z * 1.03f), V(0.042f, 0.058f, 0.06f), Paint.Plain(0xC8262F), 0.01f);
            });
        }

        /// <summary>One wall of a hiring crate: 0.86 m wide, 0.96 m tall, foot at the origin, outside towards +Z. Panel 4 is the lid.</summary>
        public static Mesh CratePanel(int i)
        {
            return Once(28, i == 4 ? 1 : 0, "Crate panel", m =>
            {
                Paint plank = Paint.Wood(0xA9753F).Scaled(1.6f), batten = Paint.Wood(0x7A5230).Scaled(1.6f);
                float h = i == 4 ? 0.88f : 0.96f;
                for (int k = 0; k < 5; k++) m.Box(V(-0.344f + k * 0.172f, h * 0.5f, 0), V(0.166f, h, 0.03f), plank, 0.008f);
                foreach (float y in new[] { 0.09f, h - 0.09f }) m.Box(V(0, y, 0.025f), V(0.88f, 0.11f, 0.03f), batten, 0.008f);
                m.Box(V(0, h * 0.5f, 0.022f), V(0.1f, 0.98f, 0.024f), batten, 0.008f, R(0, 0, 45));
                foreach (int x in new[] { -1, 1 }) foreach (float y in new[] { 0.09f, h - 0.09f }) m.Ball(V(x * 0.38f, y, 0.041f), V(0.014f, 0.014f, 0.007f), Paint.Steel(), 1);
                if (i == 4) m.Box(V(0, 0.44f, 0.04f), V(0.42f, 0.26f, 0.012f), Paint.Plain(0xF4F2EC), 0.004f).Box(V(0, 0.5f, 0.048f), V(0.36f, 0.06f, 0.004f), Paint.Plain(0xC8262F), 0).Box(V(0, 0.4f, 0.048f), V(0.3f, 0.03f, 0.004f), Paint.Plain(0x44464E), 0);
            });
        }

        // ---- Things in the yard ----

        /// <summary>Easel for the flip chart. The board faces +Z.</summary>
        public static Mesh Easel()
        {
            return Once(30, 0, "Easel", m =>
            {
                Paint wood = Paint.Wood(0x7A5230).Scaled(2);
                foreach (int x in new[] { -1, 1 }) m.Tube(new[] { V(x * 0.42f, 0, 0.12f), V(x * 0.2f, 1.42f, -0.06f) }, 0.024f, 0.02f, wood, 8, 1);
                m.Tube(new[] { V(0, 0, -0.5f), V(0, 1.4f, -0.09f) }, 0.024f, 0.02f, wood, 8, 1);
                m.Box(V(0, 0.92f, 0), V(0.86f, 0.98f, 0.035f), Paint.Plain(0xE9E4D6, 0.5f), 0.012f, R(-7, 0, 0));
                m.Box(V(0, 1.4f, -0.045f), V(0.9f, 0.07f, 0.08f), Paint.Steel(), 0.015f, R(-7, 0, 0));
                m.Box(V(0, 0.45f, 0.08f), V(0.6f, 0.025f, 0.08f), wood, 0.008f);
            });
        }

        /// <summary>A sheet that hangs from its top edge. Each one proves the opposite of the one before.</summary>
        public static Mesh Sheet(int i)
        {
            return Once(31, i, "Chart sheet", m =>
            {
                Paint paper = Paint.Plain(0xFBF8EF);
                paper.Glow = 0.05f;
                // Drawn on the -Z side and turned round, so that it reads the right way for the audience.
                m.At(Vector3.zero, R(0, 180, 0));
                m.Box(V(0, -0.44f, 0), V(0.78f, 0.88f, 0.008f), paper, 0.003f);
                Paint ink = Paint.Plain(0x2A2D38), red = Paint.Plain(0xD2262F), green = Paint.Plain(0x2F9A55);
                m.Box(V(-0.3f, -0.46f, -0.007f), V(0.014f, 0.62f, 0.006f), ink, 0).Box(V(0, -0.77f, -0.007f), V(0.62f, 0.014f, 0.006f), ink, 0);
                m.Box(V(0, -0.075f, -0.007f), V(0.5f, 0.045f, 0.006f), i == 0 ? green : red, 0);
                if (i == 0)
                {
                    for (int k = 0; k < 4; k++) { float h = 0.1f + k * k * 0.05f; m.Box(V(-0.2f + k * 0.14f, -0.763f + h * 0.5f, -0.008f), V(0.09f, h, 0.01f), green, 0.003f); }
                    return;
                }
                Vector3[] line = { V(-0.27f, -0.2f, -0.01f), V(-0.12f, -0.3f, -0.01f), V(-0.02f, -0.24f, -0.01f), V(0.12f, -0.55f, -0.01f), V(0.27f, -0.72f, -0.01f) };
                for (int k = 0; k < 4; k++) m.Tube(new[] { line[k], line[k + 1] }, 0.012f, 0.012f, red, 7, 1);
                m.Slab(V(0.28f, -0.725f, -0.01f), new[] { P(-0.045f, 0.02f), P(0.03f, 0.05f), P(0.02f, -0.045f) }, 0.014f, red);
            });
        }

        /// <summary>Supplies nobody ordered, good for leaning on. The free side is +Z.</summary>
        public static Mesh Supplies()
        {
            return Once(32, 0, "Supplies", m =>
            {
                Crate(V(0, 0, 0), V(0.72f, 0.6f, 0.6f), 0);
                Crate(V(0.04f, 0.6f, -0.05f), V(0.5f, 0.4f, 0.44f), 9);
                m.Lathe(V(-0.62f, 0, -0.08f), new[] { P(0, 0), P(0.17f, 0), P(0.2f, 0.12f), P(0.21f, 0.25f), P(0.19f, 0.4f), P(0.16f, 0.5f), P(0.12f, 0.5f), P(0, 0.47f) }, Cloth(0x9A8258).Frosted(0.7f), 20);
                m.Ball(V(-0.1f, -0.06f, -0.05f), V(0.95f, 0.16f, 0.62f), Paint.Snow(), 4, 0.05f, 2);

                void Crate(Vector3 foot, Vector3 s, float yaw)
                {
                    m.At(foot, R(0, yaw, 0));
                    Paint plank = Paint.Wood(0x9A6B3C).Scaled(1.6f).Frosted(0.9f), batten = Paint.Wood(0x6A4630).Scaled(1.6f);
                    m.Box(V(0, s.y * 0.5f, 0), s * 0.96f, plank, 0.015f);
                    foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) m.Box(V(x * s.x * 0.46f, s.y * 0.5f, z * s.z * 0.46f), V(0.07f, s.y, 0.07f), batten, 0.014f);
                    foreach (float y in new[] { 0.05f, s.y - 0.05f }) foreach (int z in new[] { -1, 1 }) m.Box(V(0, y, z * s.z * 0.485f), V(s.x, 0.07f, 0.03f), batten, 0.01f);
                    m.At();
                }
            });
        }

        /// <summary>A frozen puddle with radius 1.</summary>
        public static Mesh Puddle()
        {
            return Once(33, 0, "Frozen puddle", m =>
            {
                const int n = 40;
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = Rim(i), b = Rim(i + 1);
                    m.Triangle(V(0, 0.014f, 0), a, b, Paint.Ice(0xA9D6EE));
                    m.Quad(a, a * 1.05f + V(0, 0.022f, 0), b * 1.05f + V(0, 0.022f, 0), b, Paint.Snow());
                    m.Quad(a * 1.05f + V(0, 0.022f, 0), a * 1.22f - V(0, 0.05f, 0), b * 1.22f - V(0, 0.05f, 0), b * 1.05f + V(0, 0.022f, 0), Paint.Snow());
                }

                Vector3 Rim(int i)
                {
                    float a = i % n * Mathf.PI * 2 / n, r = 0.86f + 0.14f * Mathf.Sin(a * 3 + 1) * Mathf.Cos(a * 2);
                    return V(Mathf.Sin(a) * r, 0.014f, Mathf.Cos(a) * r);
                }
            });
        }

        /// <summary>For the model in the wardrobe. Its top is the ground.</summary>
        public static Mesh Podium()
        {
            return Once(38, 0, "Podium", m =>
            {
                m.Lathe(Vector3.zero, new[] { P(0, -0.15f), P(0.4f, -0.15f), P(0.415f, -0.135f), P(0.4f, -0.12f), P(0.39f, -0.05f), P(0.41f, -0.03f), P(0.41f, -0.008f), P(0.4f, 0), P(0, 0) }, Paint.Wood(0x7A3A2A).Scaled(2), 40);
                m.Lathe(Vector3.zero, new[] { P(0.38f, -0.034f), P(0.417f, -0.032f), P(0.419f, -0.022f), P(0.417f, -0.012f), P(0.38f, -0.01f) }, Paint.Steel(0xE3B04A), 40);
                m.Ball(V(0, -0.003f, 0), V(0.36f, 0.012f, 0.36f), Paint.Plain(0xB3262E, 0.1f), 3);
                for (int i = 0; i < 12; i++) m.Ball(R(0, i * 30, 0) * V(0, -0.085f, 0.4f), 0.014f, Paint.Light(0xFFD890, 3), 1);
            });
        }

        /// <summary>Sleeping gnomes blow one of these.</summary>
        public static Mesh Bubble() { return Once(34, 0, "Bubble", m => m.Ball(V(0, 0, 1), 1, Paint.Ice(0xBFE6FF), 3)); }
    }
}
