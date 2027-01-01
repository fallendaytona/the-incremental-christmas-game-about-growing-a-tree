using UnityEngine;
using UnityEngine.Rendering.Universal;
using ChristmasTree.Core;

namespace ChristmasTree
{
    /// <summary>The player's own body: eyes, gloves, coat and boots. It turns rule state into a camera pose; CameraRig applies it.</summary>
    public class FirstPerson : MonoBehaviour
    {
        const float EyeHeight = 1.65f, CrouchHeight = 0.85f;
        /// <summary>When a hand that reaches for the ball lands on it, in seconds.</summary>
        const float PlantAt = 0.2f;
        /// <summary>Share of the making of a ball in which the first snow is scooped up.</summary>
        const float Scoop = 0.22f;

        /// <summary>Settings.</summary>
        public float Sensitivity = 1, FieldOfView = 75;
        /// <summary>Head bob, shake and tilt. Off for players who get motion sick; gloves still move.</summary>
        public bool Motion = true;
        /// <summary>Moving the mouse up looks down.</summary>
        public bool UpsideDown;

        /// <summary>Result of the last Tick.</summary>
        public Vector3 Eye { get; private set; }
        public Quaternion Rotation { get; private set; }
        public float Fov { get; private set; }

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        /// <summary>For the development tools.</summary>
        public float BodyYaw { get { return bodyYaw; } }

        Game game;
        BallView ball;
        Machine machine;
        Transform hands, body, torso;
        Glove left, right;
        Limb leftArm, rightArm;
        readonly Limb[] legs = new Limb[2];
        readonly Transform[] boots = new Transform[2];
        readonly Gadget[] bootGear = new Gadget[2];
        int bootTier = -1, gloveTier = -1;
        readonly HandProps props = new HandProps();
        Claw claw;
        int clawSide;
        Showcase show;
        /// <summary>Draws only the hands and what they hold, over everything else, while something is shown.</summary>
        Camera stage;
        Camera eyes;
        bool staged;
        const int StageLayer = 31;
        /// <summary>How far the view has been levelled for a showing, 0 to 1.</summary>
        float levelled, bowed, flying;
        float modelled;
        bool modelling;
        ParticleSystem breath, crumbs;

        // Walking.
        Vector2 stand, lastPlayer, lastBall, velocity;
        float steps, stride, clock, lastYaw, lastPitch;
        bool wasPushing, wasCharging, visible;
        // Holding and letting go; seconds since each began.
        float held, released;
        // 1 right after the stamina has run out, falling to 0 as the breath comes back.
        float tired;
        float leverShare;
        /// <summary>Where the body faces, in degrees. The head can look elsewhere while the hands hold on to something.</summary>
        float bodyYaw;
        float making;
        // Seconds since the ball was sold, and since a boot hit something.
        float emptied, kicked;
        int kickSide;
        Vector3 kickWay;
        /// <summary>Size of the biggest thing that the last kick has hit; 0 when it hit nothing.</summary>
        float struck, kickHit;
        // Seconds since the boots left the ground, and since they came back to it, and how hard.
        float flown, landed, landing;
        float crouch, slide, spray;
        float breathIn, idle, blockedIn, actIn, lift;
        Act next, afterNext, cheer, lastCheer;

        Spring height, back, leanRoll, zoom, headLow, trip, stoop, squat;
        Spring3 sway, bump, tip;
        float trauma;

        /// <summary>Things parented to the camera move with the view.</summary>
        public void Build(Transform camera)
        {
            ball = FindAnyObjectByType<BallView>();
            hands = Kit.Group("Hands", camera);
            left = new Glove(hands, -1);
            right = new Glove(hands, 1);
            leftArm = Clothes.Arm(hands);
            rightArm = Clothes.Arm(hands);
            claw = new Claw(hands);
            props.Build(hands, left, right);
            props.Breath = strength => Exhale(strength);
            props.Stomp = Stomp;
            props.Crumbs = at => Crumble(Eye + Rotation * at, 5, 0.6f);
            props.Spray = Foam;
            props.Jolt = strength => { trauma = Mathf.Min(0.75f, trauma + strength); bump.Velocity += Vector3.down * strength * 0.5f; tip.Velocity += new Vector3(28, 0, Random.Range(-10f, 10f)) * strength; };
            props.TierOf = TierOf;
            show = new Showcase(hands, props, left, right) { Boots = boots };

            body = Kit.Group("Body", transform);
            torso = Kit.Make("Coat", Clothes.Torso(0), body);
            Kit.Make("Head", Clothes.Head(), torso, new Vector3(0, 0.8f, 0.06f)).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            for (int i = 0; i < 2; i++)
            {
                legs[i] = Clothes.Leg(body);
                boots[i] = Kit.Group("Boot", body);
            }
            breath = Kit.Particles("Breath", transform, Kit.Soft, 60, -0.02f, 1.5f);
            crumbs = Kit.Particles("Snow crumbs", transform, Kit.Soft, 200, 0.7f, 0.5f);

            eyes = camera.GetComponent<Camera>();
            stage = Kit.Group("Stage camera", camera).gameObject.AddComponent<Camera>();
            stage.cullingMask = 1 << StageLayer;
            stage.nearClipPlane = 0.03f;
            stage.farClipPlane = 60;
            stage.enabled = false;
            var over = stage.GetUniversalAdditionalCameraData();
            over.renderType = CameraRenderType.Overlay;
            eyes.cullingMask &= ~(1 << StageLayer);
            eyes.GetUniversalAdditionalCameraData().cameraStack.Add(stage);

            machine = new GameObject("Pushing machine").AddComponent<Machine>();
            machine.Build(ball);
        }

        /// <summary>Jumps to the state of a new or loaded game.</summary>
        public void Bind(Game g)
        {
            game = g;
            stand = lastPlayer = new Vector2(g.S.PlayerX, g.S.PlayerZ);
            lastBall = new Vector2(g.S.BallX, g.S.BallZ);
            // Towards the ball, or towards the tree.
            Vector2 seen = g.S.HasBall ? lastBall - stand : -stand;
            Yaw = lastYaw = bodyYaw = Mathf.Atan2(seen.x, seen.y) * Mathf.Rad2Deg;
            Pitch = lastPitch = 8;
            velocity = Vector2.zero;
            steps = stride = tired = leverShare = trauma = idle = blockedIn = making = held = 0;
            released = emptied = kicked = flown = landed = 9;
            struck = kickHit = landing = crouch = slide = levelled = modelled = 0;
            breathIn = 2;
            wasPushing = wasCharging = visible = false;
            next = afterNext = cheer = Act.None;
            height = new Spring { Value = EyeHeight };
            back = leanRoll = zoom = headLow = trip = stoop = squat = new Spring();
            sway = bump = tip = new Spring3();
            EndShowcase();
            Model(false);
            props.Stop();
            props.Clear();
            claw.Reset();
            breath.Clear();
            crumbs.Clear();
            machine.Bind(g);
            g.Absorbed += Absorbed;
            g.Blocked += Blocked;
            g.Deposited += Deposited;
            g.Made += Made;
            g.Kicked += Kicked;
            g.Shoved += (i, speed) => struck = Mathf.Max(struck, g.Props[i].Size);
            g.Jumped += Jumped;
            g.Landed += Landed;
            // Another ball is in play: the view must not swing round after it as it does when taking hold of one.
            g.Made += () => lastBall = new Vector2(g.S.BallX, g.S.BallZ);
            g.Taken += b => lastBall = new Vector2(b.X, b.Z);
            Dress();
        }

        /// <summary>How far down the eyes go, in degrees: less with the hands on the snow, where the body leans in under them.</summary>
        float lowest = LowestOnFoot, madeTowards;
        const float LowestOnFoot = 72, LowestAtBall = 52, MostTurn = 80;

        public void Look(Vector2 pixels)
        {
            Yaw = Mathf.Repeat(Yaw + pixels.x * 0.09f * Sensitivity, 360);
            Pitch = Mathf.Clamp(Pitch - pixels.y * 0.09f * Sensitivity * (UpsideDown ? -1 : 1), -85, lowest);
        }

        /// <summary>For the development tools.</summary>
        public void Face(float yaw, float pitch) { Yaw = yaw; Pitch = pitch; }

        /// <summary>The player has just bought an upgrade. Its moment plays when the sheet is closed; only the last two are kept.</summary>
        public void Bought(Upgrade u)
        {
            // Both lists have the same order.
            Act act = Act.Boots + (int)u;
            if (act == next || act == afterNext) return;
            if (next == Act.None) next = act;
            else
            {
                if (afterNext != Act.None) next = afterNext;
                afterNext = act;
            }
            actIn = 0.3f;
        }

        // ---- What happens in the game ----

        void Absorbed(int i)
        {
            Prop p = game.Props[i];
            float size = game.S.BallDiameter, strength = Mathf.Clamp01((p.Size / size - 0.12f) / 0.6f);
            trauma = Mathf.Min(0.7f, trauma + 0.32f * strength);
            tip.Velocity += new Vector3(14, 0, Random.Range(-9f, 9f)) * strength;
            if (game.Pushing) { left.Press(4 * strength); right.Press(4 * strength); }
            machine.Hit(strength);

            // Pulled in from a distance: the Talent Grabber did it.
            float dx = p.X - game.S.BallX, dz = p.Z - game.S.BallZ, gap = Mathf.Sqrt(dx * dx + dz * dz) - size * 0.5f - p.Size * 0.5f;
            if (gap < 0.2f + size * 0.05f || claw.Busy || props.Now == Act.Grabber || !visible) return;
            Vector3 target = new Vector3(p.X, p.Size * 0.5f, p.Z), seen = Quaternion.Inverse(Rotation) * (target - Eye);
            if (seen.z < 0.6f || Mathf.Abs(seen.x) > seen.z * 1.6f) return;
            clawSide = seen.x < 0 ? -1 : 1;
            claw.Fire(target);
            // In the cab it came across as a spring somewhere in the machine.
            if (machine.Progress <= 0) Sound.Play("Spring", 0.4f, 1.1f, 0.15f);
        }

        /// <summary>Stopped by something too big: the body runs on for a moment.</summary>
        void Blocked(int i)
        {
            if (blockedIn > 0) return;
            blockedIn = 0.45f;
            float strength = Mathf.Clamp01(velocity.magnitude / game.Speed);
            trauma = Mathf.Min(0.7f, trauma + 0.45f * strength);
            bump.Velocity += new Vector3(0, -0.35f, 1.5f) * strength;
            tip.Velocity += new Vector3(65, 0, Random.Range(-25f, 25f)) * strength;
            left.Press(9 * strength);
            right.Press(9 * strength);
            machine.Hit(1.6f * strength);
            Sound.Play("Thud", 0.4f + 0.5f * strength, 1.2f / Mathf.Pow(Mathf.Max(1, game.S.BallDiameter), 0.2f));
        }

        void Deposited(double gain)
        {
            trauma = Mathf.Min(0.75f, trauma + 0.45f);
            bump.Velocity += new Vector3(0, -0.8f, 0);
            tip.Velocity += new Vector3(40, 0, 0);
            if (machine.Progress <= 0)
            {
                // The snow that carried the weight is gone: half a step into the empty space.
                emptied = 0;
                trip.Velocity = 3.4f;
            }
            // Never the same twice in a row.
            do cheer = Act.ThumbsUp + Random.Range(0, 3); while (cheer == lastCheer);
            lastCheer = cheer;
            actIn = Mathf.Max(actIn, 0.8f);
        }

        /// <summary>The new ball drops the last bit onto the snow with both hands on it.</summary>
        void Made()
        {
            trauma = Mathf.Min(0.6f, trauma + 0.22f);
            bump.Velocity += new Vector3(0, -0.5f, 0.2f);
            left.Press(8);
            right.Press(8);
            Sound.Play("Thud", 0.45f, 1.3f);
            Vector3 at = new Vector3(game.S.BallX, 0.05f, game.S.BallZ);
            for (int i = 0; i < 6; i++) Crumble(at + Quaternion.Euler(0, i * 60, 0) * Vector3.forward * game.S.BallDiameter * 0.4f, 3, 1.2f);
        }

        /// <summary>The boot swings, whether it hits something or not. What it hit has been told just before.</summary>
        void Kicked(float x, float z)
        {
            if (game.S.HasBall && game.InReach(game.S.BallX, game.S.BallZ, game.S.BallDiameter * 0.5f, x, z)) struck = Mathf.Max(struck, game.S.BallDiameter);
            foreach (Bumper b in game.Bumpers) if (game.InReach(b.X, b.Z, b.Radius, x, z)) struck = Mathf.Max(struck, 0.6f);
            foreach (Prop p in game.Props) if (p.Size > Tuning.ShoveMax && p.Present && game.InReach(p.X, p.Z, p.Size * 0.5f, x, z)) struck = Mathf.Max(struck, p.Size);
            kickHit = struck;
            if (machine.Progress > 0) return;
            kicked = 0;
            kickWay = new Vector3(x, 0, z);
            kickSide = 1 - kickSide;
            float roll = kickSide == 0 ? -1 : 1;
            if (kickHit == 0)
            {
                // Nothing there: the leg takes the rest of the player along.
                tip.Velocity += new Vector3(-62, 0, 34 * roll);
                bump.Velocity += new Vector3(0, 0.35f, 0.7f);
                trip.Velocity -= 1.1f;
                Sound.Play("Step", 0.35f, 1.9f);
                return;
            }
            if (Heavy)
            {
                // The toes learn something about mass.
                trauma = Mathf.Min(0.7f, trauma + 0.42f);
                tip.Velocity += new Vector3(46, 0, -30 * roll);
                bump.Velocity += new Vector3(0, -0.25f, -0.6f);
                Sound.Play("Thud", 0.8f, 0.8f);
                Sound.Play("Wood", 0.4f, 0.7f);
                return;
            }
            trauma = Mathf.Min(0.6f, trauma + 0.18f);
            tip.Velocity += new Vector3(-30, 0, 22 * roll);
            bump.Velocity += new Vector3(0, 0.1f, 0.35f);
            Sound.Play("Thud", 0.5f, 1.5f);
        }

        bool Heavy { get { return kickHit > 1; } }

        void Jumped()
        {
            flown = 0;
            landed = 9;
            bump.Velocity += Vector3.down * 0.7f;
            tip.Velocity += new Vector3(-16, 0, 0);
            Sound.Play(bootTier == 1 ? "Spring" : "Step", 0.6f, 1.3f);
            if (bootTier > 1) Sound.Play("Burst", 0.25f, 1.8f);
            Crumble(new Vector3(stand.x, 0.05f, stand.y), 8, 1);
        }

        void Landed(float speed)
        {
            landed = 0;
            landing = Mathf.Clamp01(speed / 5);
            trauma = Mathf.Min(0.6f, trauma + speed * 0.05f);
            squat.Velocity -= speed * 0.34f;
            bump.Velocity += Vector3.down * speed * 0.12f;
            tip.Velocity += new Vector3(speed * 8, 0, Random.Range(-1.5f, 1.5f) * speed);
            Sound.Play("Step", 0.9f, 0.8f);
            Sound.Play("Thud", 0.12f * speed, 1.1f);
            if (bootTier == 1) Sound.Play("Spring", 0.35f, 0.8f);
            for (int side = -1; side <= 1; side += 2) Crumble(new Vector3(stand.x, 0.05f, stand.y) + Quaternion.Euler(0, Yaw, 0) * new Vector3(side * 0.16f, 0, 0.12f), 9, 1.3f);
        }

        // ---- Showing off ----

        /// <summary>A new look of an upgrade is being presented to the player's own eyes.</summary>
        public bool Showing { get { return show.Showing; } }
        /// <summary>Name of what is shown, and what there is to say about it. Empty until it is there.</summary>
        public string ShowTitle { get { return show.Title; } }
        public string ShowLine { get { return show.Line; } }

        public void StartShowcase(Upgrade gear, int tier)
        {
            // The gesture for the same order would only repeat it.
            next = afterNext = Act.None;
            show.Start(gear, tier);
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR || SNOW_FILM
        public string DebugInside() { string l = left.DebugInside(), r = right.DebugInside(); return (l == "" ? "" : "L" + l) + (r == "" ? "" : "R" + r); }
#endif

        public void EndShowcase()
        {
            show.End();
            next = afterNext = Act.None;
            // The hands may have been anywhere.
            sway = new Spring3();
        }

        /// <summary>The tier that an upgrade has for the eye: during a showing it is the one that is shown.</summary>
        int TierOf(Upgrade u) { return show.Showing && show.Gear == u ? show.Tier : game.Tier(u); }
        int Worn(Upgrade u) { return show.Showing && show.Gear == u ? show.Worn : game.Tier(u); }

        /// <summary>The mittens or sleeves were changed in the wardrobe.</summary>
        public void Dress()
        {
            int sleeves = game.S.Worn[(int)Core.Look.Sleeves];
            foreach (Limb arm in new[] { leftArm, rightArm }) arm.Dress(Clothes.Sleeve(sleeves, false), Clothes.Sleeve(sleeves, true));
            torso.GetComponent<MeshFilter>().sharedMesh = Clothes.Torso(sleeves);
            gloveTier = -1;
            Refit();
        }

        /// <summary>Everything that is worn shows its current tier at once: after buying, loading and replanting.</summary>
        void Refit()
        {
            int feet = Worn(Upgrade.Speed), fists = Worn(Upgrade.Density), reach = Worn(Upgrade.Magnet);
            if (feet != bootTier)
            {
                for (int i = 0; i < 2; i++)
                {
                    if (bootGear[i] != null) { bootGear[i].Root.gameObject.SetActive(false); Destroy(bootGear[i].Root.gameObject); }
                    bootGear[i] = GearModels.Boot(feet, i == 0 ? -1 : 1, boots[i]);
                }
                bootTier = feet;
            }
            if (fists != gloveTier)
            {
                gloveTier = fists;
                left.Dress(game.S.Worn[(int)Core.Look.Mittens], fists);
                right.Dress(game.S.Worn[(int)Core.Look.Mittens], fists);
            }
            if (Mathf.Min(reach, GearModels.Highest(Upgrade.Magnet)) != claw.Tier)
            {
                claw.Discard();
                claw = new Claw(hands, reach);
            }
            machine.Fit(Worn(Upgrade.Steering));
        }

        /// <summary>While the wardrobe is open the hands are held up to be looked at.</summary>
        public void Model(bool on)
        {
            if (on == modelling) return;
            modelling = on;
            modelled = 0;
            if (!on) show.Shine(0);
        }

        /// <summary>Hands and equipment get a camera of their own, so that no ball, wall or machine can stand in front of them.</summary>
        void Stage(bool on)
        {
            if (on != staged)
            {
                staged = on;
                stage.enabled = on;
                // The picture is only finished once, by the last camera.
                eyes.GetUniversalAdditionalCameraData().renderPostProcessing = !on;
                stage.GetUniversalAdditionalCameraData().renderPostProcessing = on;
                if (!on) foreach (Transform t in new[] { hands, body, breath.transform, crumbs.transform }) Layer(t, 0);
            }
            if (!on) return;
            foreach (Transform t in new[] { hands, body, breath.transform, crumbs.transform }) Layer(t, StageLayer);
            stage.fieldOfView = Fov;
        }

        static void Layer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) Layer(t.GetChild(i), layer);
        }

        void Stomp(int side)
        {
            Sound.Play("Thud", 0.6f, 1.25f);
            Sound.Play("Step", 0.8f, 0.85f);
            trauma = Mathf.Min(0.6f, trauma + 0.3f);
            bump.Velocity += Vector3.down * 0.9f;
            tip.Velocity += new Vector3(30, 0, side == 0 ? 18 : -18);
            if (machine.Progress <= 0) Crumble(boots[side].position + Vector3.down * 0.08f, 16, 1.5f);
        }

        void Exhale(float strength)
        {
            Vector3 at = Eye + Rotation * new Vector3(0, -0.13f, 0.34f), way = Rotation * new Vector3(0, -0.12f, 1) + new Vector3(velocity.x, 0, velocity.y) * 0.9f;
            breath.Burst(Mathf.RoundToInt(3 + 3 * strength), at, 0.02f, way * (0.7f + 0.35f * strength), 0.12f, 0.1f + 0.06f * strength, 1.2f, new Color(0.85f, 0.91f, 1, 0.1f + 0.16f * strength));
        }

        void Crumble(Vector3 at, int count, float force)
        {
            crumbs.Burst(count, at, 0.03f, Vector3.up * force, force * 0.6f, 0.028f, 0.5f, new Color(0.9f, 0.95f, 1, 0.85f));
        }

        void Foam(Vector3 at)
        {
            Vector3 way = Rotation * new Vector3(-0.05f, 0.05f, 1);
            breath.Burst(2, Eye + Rotation * at, 0.015f, way * 3.4f, 0.5f, 0.13f, 0.75f, new Color(0.93f, 0.96f, 1, 0.5f));
        }

        // ---- Every frame ----

        public void Tick(Frame f)
        {
            float dt = f.Dt;
            clock += dt;
            // Right after a new ball is made the frame still glides over from where the old one was.
            var real = new Vector2(game.S.BallX, game.S.BallZ);
            if ((f.Ball - real).sqrMagnitude > 1) f.Ball = real;
            bool cab = machine.Progress > 0;
            Walk(f, cab);
            Refit();
            bool posing = show.Showing || modelling;
            if (!posing) Choose(dt);
            struck = 0;
            flown += dt;
            landed += dt;
            crouch = Mathf.Lerp(crouch, f.Crouching ? 1 : 0, Kit.Damp(9, dt));
            slide = Mathf.Lerp(slide, f.Sliding ? 1 : 0, Kit.Damp(10, dt));
            levelled = Mathf.MoveTowards(levelled, posing ? 1 : 0, dt * 2.6f);

            Quaternion flat = Quaternion.Euler(0, Yaw, 0);
            Quaternion facing = Face(f, dt);
            bool holding = game.Pushing && !cab, rolling = f.Making > 0 && !cab;
            float d = ball.Diameter, breathing = Mathf.Sin(clock * (tired > 0.05f ? 9 : 1.7f));

            // Down to a small ball, up on the toes behind one that is almost too big.
            float low = holding ? Behind(d) - (game.Charging ? 0.07f : 0) : f.Crouching ? CrouchHeight - (f.Sliding ? 0.15f : 0) : EyeHeight - 0.1f * tired;
            // Down on the knees for the first snow, and up again as the ball grows.
            if (rolling) low = Mathf.Lerp(0.86f, Behind(game.StartDiameter), Kit.Smooth(f.Making));
            height.To(low, holding ? 2.6f : f.Sliding ? 4 : f.Crouching ? 3 : 2.2f, 0.8f, dt);
            flying = show.Showing ? show.Lift : Mathf.MoveTowards(flying, 0, dt * 6);
            lift = Mathf.Max(f.Lift, flying);
            // Leans over the little ball and gives way as it grows.
            back.To(rolling ? Mathf.Max(0.78f, MadeRadius(f.Making) + 0.55f) - game.StartDiameter * 0.5f - Tuning.PushGap : holding ? Mathf.Lerp(0.22f, 0.06f, Kit.Part(d, 0.5f, 1.6f)) - (game.Charging ? 0.1f : 0) : 0, 2.6f, 0.8f, dt);
            Vector3 feet = new Vector3(stand.x, 0, stand.y) - facing * Vector3.forward * back.Value;
            machine.Tick(f, new Vector2(feet.x, feet.z), height.Value, Motion);
            cab = machine.Progress > 0;
            Eye = cab ? machine.Eyes : feet + Vector3.up * (height.Value + lift);
            lowest = (holding || rolling || cab ? LowestAtBall : LowestOnFoot) - Mathf.Max(0, FieldOfView - 75) * 0.5f;
            if (Pitch > lowest) Pitch = Mathf.MoveTowards(Pitch, lowest, dt * 120);
            // Rolling a new ball, the body follows the head, so the way it started counts.
            if (!rolling) madeTowards = Yaw;
            if (cab || holding || rolling)
            {
                float ahead = rolling ? madeTowards : facing.eulerAngles.y, turned = Mathf.DeltaAngle(ahead, Yaw);
                if (Mathf.Abs(turned) > MostTurn) Yaw = Mathf.Repeat(ahead + Mathf.Clamp(turned, -MostTurn, MostTurn), 360);
            }
            Feel(f, flat, facing, cab, breathing);

            // Nothing is shown while the camera is still on its way from the title.
            bool near = f.Playing && (f.Eye - Eye).sqrMagnitude < 4 + d * d;
            if (near != visible)
            {
                visible = near;
                if (near)
                {
                    left.Snap(Natural(-1, 0).Moved(Vector3.down * 0.35f));
                    right.Snap(Natural(1, 0).Moved(Vector3.down * 0.35f));
                }
            }
            hands.gameObject.SetActive(visible);
            body.gameObject.SetActive(visible);
            if (visible)
            {
                // Shoulders and knees belong to the view while something is shown.
                Hands(f, posing ? flat : facing, breathing);
                Body(posing ? flat : facing, cab, holding, dt);
            }
            // Nothing is held up while the boots are shown, and their shadow has to fall on the snow.
            Stage(visible && posing && !show.OnFeet);
            making = f.Making;
            wasPushing = game.Pushing;
            wasCharging = game.Charging;
        }

        /// <summary>Eye height behind a ball of this size.</summary>
        static float Behind(float diameter) { return Mathf.Lerp(1, 1.7f, Kit.Part(diameter, 0.5f, 1.65f)); }

        /// <summary>The body follows the head at once, except while it holds on to the ball or sits in the machine.</summary>
        Quaternion Face(Frame f, float dt)
        {
            float twist = Mathf.DeltaAngle(lastYaw, bodyYaw) * (1 - Kit.Damp(9, dt));
            if (game.Pushing) bodyYaw = Mathf.LerpAngle(bodyYaw, f.Heading, Kit.Damp(20, dt));
            else if (machine.Progress < 0.3f) bodyYaw = Yaw + twist;
            return Quaternion.Euler(0, bodyYaw, 0);
        }

        /// <summary>Follows the rules' position and counts steps by the way covered.</summary>
        void Walk(Frame f, bool cab)
        {
            float dt = f.Dt;
            // Taking hold moves the player around the ball at once; the view follows on a circle.
            if (game.Pushing && (f.Ball - lastBall).sqrMagnitude < 100)
            {
                Vector2 from = stand - lastBall, to = f.Player - f.Ball;
                float share = Kit.Damp(18, dt), a = Mathf.LerpAngle(Mathf.Atan2(from.x, from.y) * Mathf.Rad2Deg, Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg, share) * Mathf.Deg2Rad;
                stand = f.Ball + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * Mathf.Lerp(from.magnitude, to.magnitude, share);
            }
            else stand = (stand - f.Player).sqrMagnitude > 100 ? f.Player : Vector2.Lerp(stand, f.Player, Kit.Damp(30, dt));

            if (dt > 0)
            {
                Vector2 now = (game.Pushing ? f.Ball - lastBall : f.Player - lastPlayer) / dt;
                if (now.sqrMagnitude > 90 * 90) now = Vector2.zero;
                velocity = Vector2.Lerp(velocity, now, Kit.Damp(14, dt));
            }
            // Steering without a push is a shuffle around a ball that stays where it is.
            // The legs hold still in a slide, however fast the ground goes by.
            float speed = cab || f.Sliding ? 0 : velocity.magnitude;
            if (!cab && game.Pushing && held > 0.3f && dt > 0) speed = Mathf.Min(game.WalkingSpeed * 1.5f, Mathf.Max(speed, (f.Player - lastPlayer).magnitude / dt));
            lastPlayer = f.Player;
            lastBall = f.Ball;

            spray -= dt;
            if (f.Sliding && dt > 0 && spray <= 0)
            {
                spray = 0.09f;
                Crumble(new Vector3(stand.x, 0.05f, stand.y) + Quaternion.Euler(0, Yaw, 0) * new Vector3(Random.Range(-0.25f, 0.25f), 0, 0.7f), 4, 1.6f);
                Sound.Play("Step", 0.35f, 0.55f, 0.08f);
            }

            stride = Mathf.Lerp(stride, Mathf.Clamp(speed / game.WalkingSpeed, 0, 1.5f), Kit.Damp(9, dt));
            float before = Mathf.Floor(steps);
            steps += speed * dt / (0.75f + speed * 0.17f);
            if (Mathf.Floor(steps) == before || stride < 0.25f || f.Lift > 0) return;
            // A foot comes down: the right one on even counts.
            float weight = Mathf.Min(1.3f, stride);
            Sound.Play("Step", 0.3f + 0.25f * weight, game.Pushing ? 0.9f : 1);
            bump.Velocity += new Vector3(0, -0.3f * weight, 0);
            tip.Velocity += new Vector3(5 * weight, 0, Mathf.Repeat(Mathf.Floor(steps), 2) < 1 ? -4 * weight : 4 * weight);
            if (stride > 1.1f) Crumble(new Vector3(stand.x, 0.05f, stand.y) + Quaternion.Euler(0, Yaw, 0) * new Vector3(Mathf.Floor(steps) % 2 == 0 ? 0.14f : -0.14f, 0, 0.3f), 5, 1);
        }

        /// <summary>Which performance the hands give next.</summary>
        void Choose(float dt)
        {
            blockedIn -= dt;
            emptied += dt;
            kicked += dt;
            // Let go too early: the snow falls apart and has to be brushed off.
            if (game.Making > 0) props.Stop();
            else if (making > 0.1f && !game.S.HasBall) props.Start(Act.Brush);
            bool moving = game.Pushing || stride > 0.15f || machine.Progress > 0;
            idle = moving || props.Now != Act.None && props.Now < Act.Rub ? 0 : idle + dt;
            // Passing the time never holds up something that matters.
            if (props.Now >= Act.Rub && (moving || next != Act.None || cheer != Act.None)) props.Stop();
            if (dt <= 0 || !visible || game.Making > 0) return;
            actIn -= dt;
            if (props.Now != Act.None || actIn > 0) return;
            bool settled = machine.Progress <= 0 || machine.Progress >= 1;
            if (cheer != Act.None && machine.Progress <= 0) { props.Start(cheer); cheer = Act.None; actIn = 0.1f; }
            else if (next != Act.None && settled) { props.Start(next); next = afterNext; afterNext = Act.None; actIn = 0.1f; }
            else if (idle > 6) { props.Start(Act.Rub + Random.Range(0, 3)); idle = Random.Range(-6f, 0); }
        }

        /// <summary>Everything that only shakes, bobs or tilts the view.</summary>
        void Feel(Frame f, Quaternion flat, Quaternion facing, bool cab, float breathing)
        {
            float dt = f.Dt;
            if (wasCharging && !game.Charging && game.Stamina < 0.1f) { tired = 1; breathIn = 0; }
            tired = Mathf.MoveTowards(tired, 0, dt / 3.2f);
            breathIn -= dt;
            if (breathIn <= 0 && visible && dt > 0)
            {
                if (!cab || tired > 0) Exhale(tired > 0 ? 0.8f : 0.2f);
                breathIn = tired > 0 ? 0.7f : stride > 1.1f ? 1.3f : Random.Range(3f, 4.5f);
            }

            trauma = Mathf.MoveTowards(trauma, 0, dt * 1.5f);
            bump.To(Vector3.zero, 3.4f, 0.42f, dt);
            tip.To(Vector3.zero, 3, 0.42f, dt);
            trip.To(0, 1.15f, 0.55f, dt);
            squat.To(0, 1.9f, 0.62f, dt);
            stoop.To(f.Making > 0 && !cab ? 1 - 0.5f * f.Making : 0, 2.2f, 0.75f, dt);
            Vector2 local = new Vector2(Vector3.Dot(new Vector3(velocity.x, 0, velocity.y), flat * Vector3.right), Vector3.Dot(new Vector3(velocity.x, 0, velocity.y), flat * Vector3.forward));
            float speedShare = Mathf.Clamp01(velocity.magnitude / game.Speed);
            leanRoll.To(Mathf.Clamp(local.x * -0.22f, -1.5f, 1.5f) - (game.Charging && !cab ? 1.8f : 0), 2, 0.7f, dt);
            zoom.To(game.Charging ? 7 : game.Sliding ? 9 : !game.Pushing && stride > 1.2f ? 4 : 0, 1.8f, 0.6f, dt);
            headLow.To(game.Charging && !cab ? 1 : 0, 2.4f, 0.6f, dt);

            // Something held up is looked at straight, wherever the eyes were before.
            bowed = Mathf.Lerp(bowed, show.LooksDown ? 1 : 0, Kit.Damp(8, dt));
            Quaternion aim = Quaternion.Euler(Mathf.Lerp(Mathf.Lerp(Pitch, 5, Kit.Smooth(levelled)), 71, bowed), Yaw, 0);
            Rotation = aim;
            Fov = Mathf.Lerp(FieldOfView, 43 + 7 * flying, bowed);
            if (!Motion) return;
            float bob = cab ? 0 : Mathf.Min(1.2f, stride) * (1 + 0.6f * crouch), cycle = steps * Mathf.PI;
            float strain = game.Charging ? 1 - game.Stamina / game.MaxStamina : 0;
            // Constant rumble from the weight of the ball, plus knocks that fade.
            float rumble = speedShare * (game.Pushing ? 0.12f + 0.2f * Kit.Part(ball.Diameter, 2, 30) : 0) + strain * 0.22f + props.Shiver * 0.42f, shake = Mathf.Max(trauma * trauma, rumble * rumble) + rumble * 0.03f;
            Vector3 noise = new Vector3(Noise(1), Noise(2), Noise(3)), turn = new Vector3(Noise(4), Noise(5), Noise(6));
            // Knocks come from where the body faces, whatever the eyes look at.
            Quaternion across = Quaternion.Inverse(flat) * facing;
            Vector3 move = new Vector3(Mathf.Sin(cycle) * 0.014f * bob, -Mathf.Cos(cycle * 2) * 0.017f * bob + breathing * (0.003f + 0.02f * tired) + squat.Value + props.Rise, 0) + across * (bump.Value + new Vector3(0, -0.3f * Mathf.Abs(trip.Value), trip.Value)) + noise * shake * (0.07f + ball.Diameter * 0.003f);
            Vector3 tilt = new Vector3(-Mathf.Cos(cycle * 2) * 0.12f * bob + breathing * tired * 0.7f + headLow.Value * 1.6f, 0, Mathf.Sin(cycle) * 0.28f * bob + leanRoll.Value) + across * (tip.Value + machine.Tilt * 0.45f + new Vector3(trip.Value * 16, 0, 0)) + turn * shake * 2.4f + props.Nod + new Vector3(13 * stoop.Value - 24 * squat.Value, 0, -3.5f * slide);
            Eye += flat * move;
            Rotation = aim * Quaternion.Euler(tilt);
            Fov += zoom.Value + props.Wide;

            float Noise(int row) { return (Mathf.PerlinNoise(clock * 13, row * 17.3f) - 0.5f) * 2; }
        }

        // ---- Hands ----

        /// <summary>Where a hand hangs when it has nothing to do, in front of the body.</summary>
        HandPose Natural(int side, float breathing)
        {
            float run = Kit.Part(stride, 0.9f, 1.4f), on = Mathf.Min(1, stride), swing = -Mathf.Cos(steps * Mathf.PI) * side * on;
            // Arms swing against the legs; running brings the fists up.
            float x = 0.3f - 0.05f * run - 0.045f * Mathf.Max(0, swing) * (1 + run), y = -0.27f + 0.02f * run + (0.035f + 0.045f * run) * swing + breathing * (0.0035f + 0.022f * tired) - 0.085f * tired;
            float z = 0.42f + (0.05f + 0.05f * run) * swing;
            var turn = Quaternion.Euler(-12 - 16 * run - swing * (9 + 12 * run) + 14 * tired, -10 - 10 * run - 6 * swing, -28 - 32 * run);
            float curl = Mathf.Lerp(0.36f + 0.05f * Mathf.Sin(clock * 0.9f + side), 0.95f, run) - 0.1f * swing;
            var p = new HandPose(new Vector3(x, y, z), turn, curl, Mathf.Lerp(0.3f, 0.9f, run), curl - 0.1f);
            // Creeping: palms low and flat, feeling the way one after the other.
            if (crouch > 0.01f)
                p = HandPose.Lerp(p, new HandPose(new Vector3(0.25f + 0.02f * swing, -0.265f + 0.035f * Mathf.Max(0, swing), 0.47f + 0.07f * swing), Quaternion.Euler(-9 - 12 * swing, -16, 6), 0.16f, 0.1f, -1, 1), crouch);
            // Sliding: one arm out for balance, the other trailing.
            if (slide > 0.01f)
                p = HandPose.Lerp(p, new HandPose(new Vector3(0.44f, side < 0 ? -0.13f : -0.25f, side < 0 ? 0.46f : 0.34f), Quaternion.Euler(-24, 30, side < 0 ? 34 : -10), 0.12f, 0, -1, 1.3f), slide);
            p = Leap(p);
            if (kicked < 1) p = Balance(p, side);
            return side > 0 ? p : p.Mirror();
        }

        /// <summary>Arms in a jump: up at once, out for balance on the way down, and slammed low by the landing.</summary>
        HandPose Leap(HandPose p)
        {
            if (lift > 0)
            {
                var up = new HandPose(new Vector3(0.34f, 0f, 0.46f), Quaternion.Euler(-62, 14, -10), 0.05f, -0.2f, -1, 1.2f);
                var wide = new HandPose(new Vector3(0.43f, -0.12f, 0.43f), Quaternion.Euler(-24, 34, 12), 0.12f, 0, -1, 1.3f);
                return HandPose.Lerp(p, HandPose.Lerp(up, wide, Kit.Smooth(Kit.Part(flown, 0.28f, 0.6f))), Kit.Smooth(flown / 0.1f));
            }
            if (landed > 0.5f) return p;
            var low = new HandPose(new Vector3(0.33f, -0.37f, 0.47f), Quaternion.Euler(20, -8, -16), 0.85f, 0.7f);
            return HandPose.Lerp(p, low, landing * Kit.Part(landed, 0, 0.05f) * (1 - Kit.Smooth(Kit.Part(landed, 0.14f, 0.5f))));
        }

        /// <summary>The arms answer a kick: the far one swings forward, the near one back. A miss makes them row, a stubbed toe pulls them in.</summary>
        HandPose Balance(HandPose p, int side)
        {
            bool near = side > 0 == (kickSide == 1);
            float swing = Kit.Smooth(kicked / 0.07f) * (1 - Kit.Smooth(Kit.Part(kicked, 0.16f, 0.55f)));
            if (kickHit == 0)
            {
                float row = Kit.Smooth(kicked / 0.08f) * (1 - Kit.Smooth(Kit.Part(kicked, 0.5f, 0.95f))), a = kicked * 15 + (near ? 0 : Mathf.PI);
                return HandPose.Lerp(p, new HandPose(new Vector3(0.41f, -0.1f + 0.1f * Mathf.Sin(a), 0.44f + 0.07f * Mathf.Cos(a)), Quaternion.Euler(-30 - 26 * Mathf.Sin(a), 28, 8), 0.06f, -0.1f, -1, 1.3f), row);
            }
            if (Heavy && kicked > 0.1f)
            {
                float hurt = Kit.Smooth(Kit.Part(kicked, 0.1f, 0.2f)) * (1 - Kit.Smooth(Kit.Part(kicked, 0.6f, 0.95f)));
                return HandPose.Lerp(p, new HandPose(new Vector3(0.17f, -0.17f + 0.012f * Mathf.Sin(kicked * 44), 0.4f), Quaternion.Euler(-34, -30, -50), 0.95f, 0.8f), hurt);
            }
            var pose = near ? new HandPose(new Vector3(0.4f, -0.33f, 0.33f), Quaternion.Euler(10, 14, -20), 0.9f, 0.7f) : new HandPose(new Vector3(0.24f, -0.12f, 0.53f), Quaternion.Euler(-34, -16, -40), 0.8f, 0.6f);
            return HandPose.Lerp(p, pose, swing);
        }

        void Hands(Frame f, Quaternion flat, float breathing)
        {
            float dt = f.Dt;
            bool cab = machine.Progress > 0;
            // The hands are already on a ball that they have just made.
            if (game.Pushing) { held = wasPushing ? held + dt : making > 0 ? PlantAt + 0.1f : 0; released = 9; }
            else released = wasPushing && emptied > 0.1f ? 0 : released + dt;

            // Lag behind the view.
            if (dt > 0)
            {
                Vector2 rate = new Vector2(Mathf.DeltaAngle(lastYaw, Yaw), Pitch - lastPitch) / dt;
                sway.To(new Vector3(Mathf.Clamp(-rate.x * 0.00035f, -0.07f, 0.07f), Mathf.Clamp(rate.y * 0.00035f, -0.06f, 0.06f), 0), 2.6f, 0.45f, dt);
            }
            lastYaw = Yaw;
            lastPitch = Pitch;

            // Free hands belong to the body, so they only partly follow a look at the sky or the boots.
            float follow = props.Now != Act.None ? Pitch : Pitch > 25 ? 25 + (Pitch - 25) * 0.78f : Pitch < -15 ? -15 + (Pitch + 15) * 0.8f : Pitch;
            Quaternion inverse = Quaternion.Inverse(Rotation), frame = inverse * flat * Quaternion.Euler(follow, 0, 0);
            HandPose l = Natural(-1, breathing), r = Natural(1, breathing);
            bool lockLeft = false, lockRight = false;
            float hertz = 4.2f, damping = 0.62f;

            if (cab)
            {
                hertz = 7;
                damping = 0.7f;
                lockLeft = Drive(-1, inverse, ref l, dt);
                lockRight = Drive(1, inverse, ref r, dt);
                if (!machine.Driving && machine.Progress >= 0.1f)
                {
                    l = Within(l, frame);
                    r = Within(r, frame);
                }
            }
            else if (game.Pushing)
            {
                hertz = 9;
                damping = 0.75f;
                lockLeft = Hold(-1, held, inverse, frame, ref l, dt);
                lockRight = Hold(1, held - 0.055f, inverse, frame, ref r, dt);
            }
            else if (f.Making > 0)
            {
                hertz = 9;
                damping = 0.75f;
                lockLeft = Make(-1, f, inverse, frame, ref l);
                lockRight = Make(1, f, inverse, frame, ref r);
            }
            else
            {
                if (emptied < 0.85f)
                {
                    l = Stumble(l.Mirror(), emptied).Mirror();
                    r = Stumble(r, emptied - 0.05f);
                    hertz = 6;
                    damping = 0.5f;
                }
                else if (released < 0.42f)
                {
                    // Lets go with a shove and follows through.
                    float push = Mathf.Sin(Mathf.PI * Kit.Out(released / 0.42f));
                    var shove = new HandPose(new Vector3(0.17f, -0.13f, 0.62f), Quaternion.Euler(-62, -6, -8), 0.02f, -0.1f, -1, 1.2f);
                    r = HandPose.Lerp(r, shove, push);
                    l = HandPose.Lerp(l, shove.Mirror(), push);
                    hertz = 6.5f;
                }
                l = Within(l, frame);
                r = Within(r, frame);
            }

            if (show.Showing)
            {
                show.Tick(dt, ref l, ref r);
                lockLeft = lockRight = false;
                hertz = 9;
                damping = 0.7f;
            }
            else if (modelling)
            {
                Pose(dt, ref l, ref r);
                lockLeft = lockRight = false;
                hertz = 5;
            }
            else if (props.Now != Act.None)
            {
                Quaternion toFrame = Quaternion.Inverse(frame);
                HandPose a = l.Within(Vector3.zero, toFrame), b = r.Within(Vector3.zero, toFrame);
                props.Tick(dt * (game.Pushing ? 1.25f : 1), ref a, ref b);
                if (props.UsesLeft) { l = a.Within(Vector3.zero, frame); lockLeft = false; }
                if (props.UsesRight) { r = b.Within(Vector3.zero, frame); lockRight = false; }
                hertz = 8;
                damping = 0.68f;
                if (!props.UsesLeft && !lockLeft && !props.UsesRight && !lockRight) hertz = 5;
            }
            float tremble = props.Shiver * 0.006f + (game.Charging ? 0.0012f + 0.0065f * Mathf.Pow(1 - game.Stamina / game.MaxStamina, 2) : 0);
            if (tremble > 0)
            {
                l.At += Tremor(3) * tremble;
                r.At += Tremor(8) * tremble;
            }
            left.Careful = right.Careful = show.Showing || props.Now != Act.None;
            left.Follow(l, lockLeft, hertz, damping, dt);
            right.Follow(r, lockRight, hertz, damping, dt);
            Arm(leftArm, left, -1, inverse, flat);
            Arm(rightArm, right, 1, inverse, flat);
            Grabber(dt, inverse);
        }

        /// <summary>For the wardrobe: both hands up, left of the menu, turned to show back and palm (thumbs coming round the near side, as wrists do), with fingers that cannot keep still.</summary>
        void Pose(float dt, ref HandPose l, ref HandPose r)
        {
            modelled += dt;
            show.Shine(Kit.Smooth(modelled / 0.4f));
            float t = modelled;
            for (int side = -1; side <= 1; side += 2)
            {
                // Back, palm, back again; the two hands take turns.
                float phase = Mathf.Repeat(t / 6.4f + (side > 0 ? 0 : 0.5f), 1), palm = Kit.Smooth(Kit.Part(phase, 0.5f, 0.62f)) * (1 - Kit.Smooth(Kit.Part(phase, 0.88f, 1)));
                float wave = Mathf.Sin(t * 1.6f + side), fist = Kit.Smooth(Kit.Part(phase, 0.24f, 0.3f)) * (1 - Kit.Smooth(Kit.Part(phase, 0.36f, 0.44f)));
                float ripple = 0.13f + 0.13f * Mathf.Sin(t * 7), late = 0.13f + 0.13f * Mathf.Sin(t * 7 - 1.4f);
                var p = new HandPose(new Vector3((side < 0 ? 0.285f : -0.085f) + 0.006f * wave, -0.13f + 0.012f * Mathf.Sin(t * 1.9f + side * 1.3f), 0.38f), Quaternion.Euler(-76 + 5 * wave, 0, 0) * Quaternion.Euler(0, 0, -14 - 158 * palm + 6 * wave),
                    Mathf.Lerp(late, 1, fist), Mathf.Lerp(0.05f, 0.9f, fist), Mathf.Lerp(ripple, 1, fist), Mathf.Lerp(0.7f, 0, fist));
                if (side < 0) l = p.Mirror(); else r = p;
            }
        }

        Vector3 Tremor(int row) { return new Vector3(Mathf.PerlinNoise(clock * 21, row) - 0.5f, Mathf.PerlinNoise(clock * 21, row + 0.33f) - 0.5f, Mathf.PerlinNoise(clock * 21, row + 0.66f) - 0.5f) * 2; }

        HandPose Within(HandPose p, Quaternion frame)
        {
            p = p.Within(Vector3.zero, frame);
            p.At += sway.Value;
            return p;
        }

        /// <summary>A palm on the snow, in the world. Step runs from 0 to 1 while the palm moves up with the rolling surface.</summary>
        HandPose OnBall(int side, float step, float above)
        {
            float d = ball.Diameter, r = d * 0.5f;
            Vector3 centre = ball.Centre, towards = Eye - centre;
            towards.y = 0;
            towards.Normalize();
            float up = Mathf.Asin(Mathf.Clamp((Mathf.Min(0.17f + 0.65f * d, 1.22f) - r) / r, -0.2f, 0.85f)) * Mathf.Rad2Deg + (step - 0.45f) * Mathf.Lerp(20, 12, Kit.Part(d, 0.5f, 1.6f));
            float out_ = Mathf.Asin(Mathf.Clamp(Mathf.Min(0.2f, r * 0.62f) / (r * Mathf.Cos(up * Mathf.Deg2Rad)), 0, 0.85f));
            return Palm(centre, r, up, out_, towards, side, above);
        }

        /// <summary>A palm flat on a ball: up in degrees above its middle, out in radians from the side that faces the player.</summary>
        static HandPose Palm(Vector3 centre, float r, float up, float out_, Vector3 towards, int side, float above)
        {
            Vector3 aside = Vector3.Cross(towards, Vector3.up) * side;
            Vector3 flatWay = towards * Mathf.Cos(out_) + aside * Mathf.Sin(out_), normal = flatWay * Mathf.Cos(up * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(up * Mathf.Deg2Rad);
            Vector3 fingers = Vector3.ProjectOnPlane(Vector3.up - towards * 0.5f + aside * 0.28f, normal).normalized;
            float bend = Mathf.Clamp(0.085f / r, 0.05f, 0.34f);
            Vector3 palm = centre + normal * (r * 0.985f + 0.024f + above);
            return new HandPose(palm - fingers * 0.06f, Quaternion.LookRotation(fingers, normal), bend + above, 0.05f, -1, 0.9f);
        }

        /// <summary>Radius of a new ball while it is rolled, the same as BallView shows.</summary>
        float MadeRadius(float making) { return Mathf.Lerp(0.16f, game.StartDiameter, Mathf.Pow(making, 0.6f)) * 0.5f; }

        /// <summary>Scoops snow together with both hands, then pats and turns it, left and right in turn. Returns whether the hand sticks to the snow.</summary>
        bool Make(int side, Frame f, Quaternion inverse, Quaternion frame, ref HandPose p)
        {
            float m = f.Making, r = MadeRadius(m);
            Vector3 centre = new Vector3(f.MakingAt.x, r, f.MakingAt.y), towards = Eye - centre;
            towards.y = 0;
            towards.Normalize();
            if (m < Scoop)
            {
                // Edge of the hand first, from far out along the ground.
                float s = Kit.Smooth(Kit.Part(m, 0.06f, Scoop));
                Vector3 aside = Vector3.Cross(towards, Vector3.up) * side;
                Vector3 at = new Vector3(centre.x, 0.07f, centre.z) + aside * Mathf.Lerp(0.46f, r + 0.05f, s) + towards * Mathf.Lerp(-0.12f, 0.05f, s);
                var reach = new HandPose(at, Quaternion.LookRotation(-towards - aside * 0.35f * s + Vector3.down * 0.25f, Vector3.Slerp(Vector3.up, aside, 0.25f + 0.6f * s)), 0.25f, 0.2f, -1, 0.4f);
                p = HandPose.Lerp(Within(p, frame), Seen(reach, inverse), Kit.Smooth(m / 0.08f));
                if (side > 0 && making < 0.1f && m >= 0.1f) Sound.Play("Step", 0.7f, 0.7f);
                if (m > 0.08f && f.Dt > 0) Crumble(at, 1, 0.9f);
                return false;
            }
            // Six pats, and firmly on both sides for the last bit.
            float beat = Beat(m, side), t = beat - Mathf.Floor(beat), settle = Kit.Smooth(Kit.Part(m, 0.84f, 0.95f)), lift = t < 0.5f ? Mathf.Sin(Mathf.PI * t * 2) * 0.1f * (1 - settle) : 0;
            float turn = Mathf.Sin(Mathf.Floor(beat + 0.5f) * 2.3f + side);
            HandPose pat = Palm(centre, r, Mathf.Min(30 + 24 * turn, Mathf.Asin(Mathf.Clamp((1.22f - r) / r, 0, 1)) * Mathf.Rad2Deg), Mathf.Lerp(1.15f, 0.8f, m) + 0.2f * turn, towards, side, lift);
            // The same place at which the pushing hand starts.
            float up = Mathf.Asin(Mathf.Clamp((Mathf.Min(0.17f + 1.3f * r, 1.22f) - r) / r, -0.2f, 0.85f)) * Mathf.Rad2Deg;
            HandPose hold = Palm(centre, r, up, Mathf.Asin(Mathf.Clamp(Mathf.Min(0.2f, r * 0.62f) / (r * Mathf.Cos(up * Mathf.Deg2Rad)), 0, 0.85f)), towards, side, 0);
            p = Seen(HandPose.Lerp(pat, hold, settle), inverse);
            if (f.Dt > 0 && settle < 0.5f && Mathf.Floor(beat + 0.5f) != Mathf.Floor(Beat(making, side) + 0.5f))
            {
                (side > 0 ? right : left).Press(6);
                bump.Velocity += new Vector3(0, -0.14f, 0);
                Sound.Play("Step", 0.3f, 1.5f - 0.5f * m);
                Crumble(Eye + Rotation * (p.At + p.Turn * new Vector3(0, -0.02f, 0.09f)), 7, 1);
            }
            return m > Scoop + 0.08f;
        }

        static float Beat(float making, int side) { return (making - Scoop) / (1 - Scoop) * 3.5f + (side > 0 ? 0.5f : 0); }

        /// <summary>Nothing left to lean on: the arms fall forwards, then fly up to catch the balance. Written for the right hand.</summary>
        static HandPose Stumble(HandPose rest, float t)
        {
            var fall = new HandPose(new Vector3(0.17f, -0.27f, 0.72f), Quaternion.Euler(22, -4, -12), 0.05f, 0, -1, 1.2f);
            var fling = new HandPose(new Vector3(0.46f, -0.05f, 0.5f), Quaternion.Euler(-42, 34, 20), 0.12f, -0.1f, -1, 1.3f);
            return HandPose.Lerp(HandPose.Lerp(fall, fling, Kit.Smooth(Kit.Part(t, 0.2f, 0.42f))), rest, Kit.Smooth(Kit.Part(t, 0.52f, 0.85f)));
        }

        /// <summary>Reaches for the ball, lands on it and shoves in step. Returns whether the hand is on the snow.</summary>
        bool Hold(int side, float time, Quaternion inverse, Quaternion frame, ref HandPose p, float dt)
        {
            if (time < PlantAt)
            {
                // Winds up a little, then lands flat.
                HandPose wind = Within(p, frame);
                float reach = Kit.Part(time, 0.04f, PlantAt);
                p = HandPose.Lerp(wind.Moved(new Vector3(0, 0.05f, -0.07f)), Seen(OnBall(side, 0.45f, 0.13f * (1 - Kit.In(reach))), inverse), Kit.Smooth(reach * 1.4f));
                p.Fingers = 0;
                p.Index = 0;
                p.Spread = 1.3f;
                return false;
            }
            float moving = Mathf.Clamp01(velocity.magnitude / 1.5f) * (game.Charging ? 0.75f : 1);
            float cycle = Mathf.Repeat((steps + (side > 0 ? 1 : 0)) * 0.5f, 1), lift = 0, step;
            const float contact = 0.64f;
            if (cycle < contact) step = cycle / contact;
            else
            {
                float t = (cycle - contact) / (1 - contact);
                step = 1 - Kit.Smooth(t);
                lift = Mathf.Sin(Mathf.PI * t) * 0.075f * moving;
            }
            float perFrame = velocity.magnitude * dt / (0.75f + velocity.magnitude * 0.17f) * 0.5f;
            bool lands = time - dt < PlantAt || moving > 0.4f && cycle < perFrame;
            p = Seen(OnBall(side, Mathf.Lerp(0.45f, step, moving), lift), inverse);
            if (lands && dt > 0)
            {
                bool first = time - dt < PlantAt;
                Glove hand = side > 0 ? right : left;
                hand.Press(first ? 9 : 4);
                if (first)
                {
                    Sound.Play("Step", 0.7f, 0.75f, 0.02f);
                    bump.Velocity += new Vector3(0, -0.1f, 0.22f);
                }
                Crumble(Eye + Rotation * (p.At + p.Turn * new Vector3(0, -0.02f, 0.09f)), first ? 9 : 4, 0.9f);
            }
            return true;
        }

        /// <summary>From the world to the camera's space.</summary>
        HandPose Seen(HandPose p, Quaternion inverse) { return p.Moved(-Eye).Within(Vector3.zero, inverse); }

        /// <summary>Hands and the machine: carrying the case, holding on, steering.</summary>
        bool Drive(int side, Quaternion inverse, ref HandPose p, float dt)
        {
            if (machine.Progress < 0.1f)
            {
                Transform box = machine.Case;
                p = Seen(new HandPose(box.position + box.rotation * new Vector3(side * 0.3f, 0.2f, 0.05f), box.rotation * Quaternion.Euler(0, 0, -90 * side), 0.45f, 0.2f), inverse);
                return machine.Progress > 0.02f && machine.Progress < 0.075f;
            }
            if (!machine.Driving)
            {
                // Arms out for balance while the floor moves.
                p = new HandPose(new Vector3(0.36f, -0.2f + 0.03f * Mathf.Sin(clock * 9 + side), 0.46f), Quaternion.Euler(-28, 18, -12), 0.1f, 0, -1, 1.2f);
                if (side < 0) p = p.Mirror();
                return false;
            }
            Transform wheel = machine.Wheel;
            HandPose onWheel = Glove.OnWheel(side, Machine.WheelRadius).Within(wheel.position, wheel.rotation);
            if (side > 0)
            {
                // The right hand slams the lever forward and holds it there during a charge.
                leverShare = Mathf.MoveTowards(leverShare, game.Charging ? 1 : 0, dt * 6);
                Transform lever = machine.Lever;
                Quaternion q = lever.rotation * Quaternion.Euler(14, -12, 0);
                var onLever = new HandPose(lever.position + lever.up * 0.247f - q * new Vector3(0, 0, 0.075f), q, 0.62f, 0.5f);
                onWheel = HandPose.Lerp(onWheel, onLever, Kit.Smooth(leverShare)).Moved(Vector3.up * 0.06f * Mathf.Sin(Mathf.PI * leverShare));
            }
            p = Seen(onWheel, inverse);
            return true;
        }

        void Arm(Limb arm, Glove hand, int side, Quaternion inverse, Quaternion flat)
        {
            float lean = machine.Progress > 0 ? 0 : game.Pushing ? -0.06f : making > 0 ? -0.04f : 0, drop = side > 0 ? headLow.Value * 0.05f : 0;
            Vector3 shoulder = inverse * (flat * new Vector3(side * (lean < 0 ? 0.17f : 0.21f), -0.35f - drop, -0.13f + lean));
            arm.Reach(shoulder, hand.At + hand.Turn * new Vector3(0, 0, -0.03f), inverse * (flat * new Vector3(side * (machine.Progress > 0.7f ? 0.45f : 0.75f), -1, -0.2f)));
        }

        void Grabber(float dt, Quaternion inverse)
        {
            float open;
            if (props.Now == Act.Grabber)
            {
                float length, roll;
                props.Reach(out length, out open, out roll);
                claw.Turn(dt, length > 0.05f ? 1 : 0.2f);
                claw.Show(right.At + right.Turn * new Vector3(0, 0.058f, -0.02f), right.Turn * Quaternion.Euler(4, 0, 0), length, open, roll, 1);
                return;
            }
            if (!claw.Busy) { claw.Hide(); return; }
            float share = claw.Tick(dt, out open);
            bool cab = machine.Progress > 0;
            float size = cab ? Mathf.Min(1.3f + ball.Diameter * 0.03f, 2) : 1;
            Glove hand = clawSide > 0 ? right : left;
            Vector3 from = cab ? inverse * (machine.Cab.TransformPoint(new Vector3(clawSide * 0.98f, -0.78f, 1.05f)) - Eye) : hand.At + hand.Turn * new Vector3(0, 0.06f, -0.09f);
            Vector3 way = inverse * (claw.Target - Eye) - from;
            claw.Show(from, Quaternion.LookRotation(way), Mathf.Min(way.magnitude, 8 + ball.Diameter) * share, open, clock * 200, size);
        }

        // ---- Body ----

        void Body(Quaternion flat, bool cab, bool holding, float dt)
        {
            float seated = cab ? Kit.Smooth(Kit.Part(machine.Progress, 0.27f, 0.45f)) : 0;
            float drop = Mathf.Lerp(0.71f, 0.72f, seated);
            Vector3 hips = Eye + flat * new Vector3(0, -drop, holding ? -0.36f : -0.27f);
            if (!cab) hips.y = lift + Mathf.Clamp(hips.y - lift, 0.4f, 0.97f);
            Vector3 neck = Eye + flat * new Vector3(0, -0.22f, -0.21f), spine = neck - hips;
            torso.SetPositionAndRotation(hips, Quaternion.LookRotation(Vector3.ProjectOnPlane(flat * Vector3.forward, spine), spine));
            torso.localScale = new Vector3(0.92f, spine.magnitude / 0.6f, 0.85f);

            // In the air the knees come up, highest in the middle of the jump.
            float tuck = lift > 0 ? Kit.Smooth(flown / 0.16f) * (1 - Kit.Smooth(Kit.Part(flown, 0.5f, 0.82f))) : 0;
            Vector3 way = velocity.magnitude > 0.3f ? new Vector3(velocity.x, 0, velocity.y).normalized : flat * Vector3.forward;
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? -1 : 1;
                float cycle = Mathf.Repeat((steps + (side > 0 ? 0 : 1)) * 0.5f, 1), on = Mathf.Min(1, stride), along, raise = 0;
                const float ground = 0.55f;
                if (cycle < ground) along = 0.5f - cycle / ground;
                else
                {
                    float t = (cycle - ground) / (1 - ground);
                    along = Kit.Smooth(t) - 0.5f;
                    raise = Mathf.Sin(Mathf.PI * t) * on * (1 + 0.5f * crouch);
                }
                Vector3 foot = new Vector3(hips.x, 0.115f + raise * 0.17f + lift * (1 + 0.12f * side), hips.z) + flat * new Vector3(side * 0.12f, 0, holding ? -0.02f : 0.25f + slide * (side > 0 ? 0.55f : 0.2f)) + way * along * 0.62f * on;
                // Creeping sets the foot down toes first.
                Quaternion toes = flat * Quaternion.Euler(raise * 28 + lift * 25 - Mathf.Max(0, along) * on * (24 - 50 * crouch), side * 9, 0);
                if (tuck > 0)
                {
                    foot += flat * new Vector3(side * 0.05f, (side > 0 ? 0.4f : 0.3f), side > 0 ? 0.42f : 0.3f) * tuck;
                    toes *= Quaternion.Euler(-34 * tuck, side * 10 * tuck, 0);
                }
                if (landed < 0.4f) foot += flat * new Vector3(side * 0.09f, 0, side * 0.05f) * landing * (1 - Kit.Smooth(landed / 0.4f));
                if (cab)
                {
                    Vector3 pedal = Eye + flat * new Vector3(side * 0.14f, -0.95f, 0.47f);
                    foot = Vector3.Lerp(Eye + flat * new Vector3(side * 0.13f, -1.55f, 0.05f), pedal, seated);
                    toes = flat * Quaternion.Euler(-30 * seated, side * 4, 0);
                }
                if (!cab && i == 1) foot += flat * new Vector3(0, Mathf.Max(0, trip.Value) * 0.3f, trip.Value * 1.5f);
                if (bowed > 0.01f)
                {
                    // Set apart and forward to be looked at, then one after the other shown from the side.
                    float shown = show.Toes(i);
                    foot += flat * new Vector3(side * 0.07f, 0.09f * shown, 0.3f + 0.06f * shown) * bowed;
                    // In the air the toes stay up, and the feet dangle a little.
                    toes *= Quaternion.Euler(-30 * shown - flying * (30 + 7 * Mathf.Sin(clock * 5 + side)), side * (38 * shown + 9 * flying), 0);
                }
                if (i == kickSide && kicked < 1 && !cab) Swing(ref foot, ref toes, side, flat);
                float kick = props.Kick[i];
                if (kick != 0)
                {
                    Vector3 high = Eye + Rotation * (new Vector3(side * 0.16f, -0.36f, 0.72f));
                    high = Vector3.Lerp(high, Eye + Rotation * new Vector3(side * 0.2f, -0.13f, 0.74f), props.Aloft);
                    foot = Vector3.LerpUnclamped(foot, high, kick) + flat * Vector3.back * Mathf.Sin(Mathf.PI * Mathf.Clamp01(kick)) * 0.1f;
                    toes = Quaternion.SlerpUnclamped(toes, Rotation * Quaternion.Euler(Mathf.Lerp(-102, -14, props.Aloft) + 9 * Mathf.Sin(clock * 22), side * 14, side * -14), kick);
                }
                boots[i].SetPositionAndRotation(foot, toes);
                bootGear[i].Work = Mathf.Max(props.Thrust, show.Thrust, lift > 0 && flown < 0.45f ? 0.8f : 0, stride > 1.25f && !cab ? 0.25f + 0.3f * raise : 0);
                bootGear[i].Tick(dt);
                Vector3 hip = hips + flat * new Vector3(side * 0.1f, 0.02f, 0);
                legs[i].Reach(hip, foot + toes * new Vector3(0, 0.06f, -0.01f), flat * new Vector3(side * 0.15f, 0.25f, 1));
            }
        }

        /// <summary>The kicking boot. The hit has already happened when it is known, so the boot is on its way at once and shows the rest: through, stopped dead, or far too high.</summary>
        void Swing(ref Vector3 foot, ref Quaternion toes, int side, Quaternion flat)
        {
            float k = kicked;
            Vector3 aside = Vector3.Cross(Vector3.up, kickWay) * side * 0.1f, contact = Ahead(-0.72f, 0.82f), top, from = foot;
            Quaternion facing = Quaternion.LookRotation(kickWay), hit = facing * Quaternion.Euler(-22, 0, side * -10), high;
            if (kickHit > 0 && Heavy)
            {
                // Stopped by the thing itself, then shaken out on the way back.
                float back = Kit.Smooth(Kit.Part(k, 0.13f, 0.32f)), down = Kit.Smooth(Kit.Part(k, 0.68f, 0.95f)), ache = Kit.Part(k, 0.28f, 0.36f) * (1 - down);
                Vector3 hurt = Ahead(-0.66f, 0.55f) + Vector3.up * 0.025f * Mathf.Sin(k * 46) * ache;
                foot = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(from, contact, Kit.In(k / 0.05f + 0.4f)), hurt, back), from, down);
                toes = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Slerp(toes, hit, k / 0.04f), facing * Quaternion.Euler(-46 + 16 * Mathf.Sin(k * 40) * ache, 9 * Mathf.Sin(k * 31) * ache, side * -14), back), toes, down);
                return;
            }
            bool miss = kickHit == 0;
            float peak = miss ? 0.2f : 0.15f, hold = miss ? 0.3f : 0.2f, end = miss ? 0.85f : 0.5f;
            top = miss ? Ahead(-0.3f, 0.88f) : Ahead(-0.44f, 0.94f);
            high = facing * Quaternion.Euler(miss ? -86 : -66, 0, side * -12);
            // Through the point of contact and up, on a curve around the hip.
            float up = Kit.Out(k / peak), fall = Kit.Smooth(Kit.Part(k, hold, end));
            Vector3 there = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(from, contact, 0.6f), contact, up * 1.6f), top, Mathf.Clamp01(up * 1.6f - 0.6f));
            foot = Vector3.Lerp(there, from, fall) + kickWay * 0.12f * Mathf.Sin(Mathf.PI * fall);
            toes = Quaternion.Slerp(Quaternion.Slerp(Quaternion.Slerp(toes, hit, 0.6f + up), high, up), toes, fall);

            Vector3 Ahead(float below, float far) { return new Vector3(Eye.x, Mathf.Max(0.16f, Eye.y + below), Eye.z) + kickWay * far + aside; }
        }
    }
}
