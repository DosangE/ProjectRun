using UnityEngine;

namespace ProtoHarness.ChainRush.Motion
{
    // Running rules (free steering, COURSE.md 4-3): the turn, the forward speed the runner heads for, how fast it gets
    // there, and gravity. The state they work on lives in RacerState, so a rollback restores it; RunnerMotor fills
    // Settings from its serialized values every tick, so a value changed in the inspector or by a test applies at once.
    public static class RunDrive
    {
        // Forward acceleration while hanging from a grapple in the air.
        private const float GrappleAirAcceleration = 5f;
        private const float MaxFallSpeed = 28f;
        // A carried speed (a swing let go, a boost pad) ends once it is this close to the running speed (its falloff only
        // nears it).
        private const float CarryEnd = 0.5f;

        // The values the rules run on (RunnerMotor's, the speeds already scaled by the runner's profile and the speed
        // class). Treat it as read-only.
        public struct Settings
        {
            public float RunSpeed;
            // How fast a grapple reels the runner in, unless running is faster.
            public float GrappleReelSpeed;
            public float RunAcceleration;
            public float MaxTurnRate;
            public float TurnAcceleration;
            public float AirTurnScale;
            public float MinTurnRadius;
            // MinTurnRadius grows by this while a slingshot booster runs.
            public float BoostTurnRadiusScale;
            // The turn rate stops growing with speed above this, in m/s (0: no cap): a pad's carry, a swing let go or a
            // booster just ended turns no faster than a run at this speed does.
            public float MaxTurnSpeed;
            public float TurnSpeedLoss;
            // The share of the usual overspeed falloff that speed lost only to turning falls at.
            public float TurnFalloffScale;
            public float CoastDeceleration;
            public float BrakeDeceleration;
            public float ReverseSpeed;
            public float ReverseAcceleration;
            public float AirDeceleration;
            public float SideGrip;
            public float AirSideGrip;
            public float SlopeSpeedFactor;
            public float MinSlopeSpeedScale;
            public float MaxSlopeSpeedScale;
            public float OverspeedFalloff;
            // The share of a swing's let-go speed, and of a boost pad's, above running speed lost each second on the ground.
            public float SwingCarryFalloff;
            public float BoostZoneFalloff;
            public float Gravity;
        }

        // What holds for the runner this tick, as Step worked it out before driving.
        public struct Conditions
        {
            public bool Grounded;
            public bool Swinging;
            public bool Coasting;
            public bool Reversing;
            public bool Pulling;
            public bool Carrying;
            public bool GrappleAttached;
            // A draft's boost is running (Slipstream).
            public bool Drafting;
            // The speed a race's catch-up adds to the target this tick, in m/s (Catchup, from RaceField); 0 racing alone.
            public float Catchup;
        }

        // What the running force reached for this tick: the forward speed it headed for and how fast. A guard turns the
        // same push along itself (GuardContact.Slide).
        public readonly struct Push
        {
            public readonly float Target;
            public readonly float Acceleration;
            // Whether a race's catch-up raised the speed this tick heads for: false with no catch-up, coasting, or while a
            // pad's carry holds a larger run target (Drive's Max); true on a grapple, whose reel goal always takes it. Display only (the HUD's TOW, Phase C-3); nothing in the simulation reads it.
            public readonly bool Pulled;

            public Push(float target, float acceleration, bool pulled)
            {
                Target = target;
                Acceleration = acceleration;
                Pulled = pulled;
            }
        }

        public static Vector3 FacingOf(float heading)
        {
            float radians = heading * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
        }

        public static Vector3 RightOf(float heading)
        {
            float radians = heading * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(radians), 0f, -Mathf.Sin(radians));
        }

        // The ground turn rate full steering reaches at this velocity, in degrees a second: MaxTurnRate, held to
        // speed / MinTurnRadius when that is set. A booster's speed must not buy a tighter turn (user 2026-11-04 "오히려
        // 덜꺽여야"), so its radius is wider by BoostTurnRadiusScale; a draft's boost widens it
        // the same way (TurnRadiusScale). Above MaxTurnSpeed the rate stops growing: it holds at that speed's rate on
        // MinTurnRadius. A booster's or a draft's wider radius keeps it under that until the speed is far past (a draft
        // over 33.8 m/s, a booster over 52 at the circuit's values, as on a pad).
        public static float TurnLimit(Vector3 velocity, float radiusScale, in Settings settings)
        {
            if (settings.MinTurnRadius <= 0f) return settings.MaxTurnRate;
            float radius = settings.MinTurnRadius * radiusScale;
            float limit = Mathf.Min(settings.MaxTurnRate, new Vector2(velocity.x, velocity.z).magnitude / radius * Mathf.Rad2Deg);
            return settings.MaxTurnSpeed > 0f ? Mathf.Min(limit, settings.MaxTurnSpeed / settings.MinTurnRadius * Mathf.Rad2Deg) : limit;
        }

        // How much wider than MinTurnRadius the runner turns: a booster's scale, a draft's, or both.
        public static float TurnRadiusScale(RacerState racer, in Settings settings) =>
            (racer.SlingTicks > 0 ? settings.BoostTurnRadiusScale : 1f) * (racer.DraftBoostTicks > 0 ? Slipstream.TurnRadiusScale : 1f);

        // Backing up, the facing turns the other way, so the key still says which way the runner goes. Only while the down
        // arrow is held: a runner turned round against its velocity some other way steers as it always did.
        public static float SteerSign(Vector3 velocity, float heading, bool reversing) =>
            reversing && Vector3.Dot(velocity, FacingOf(heading)) < 0f ? -1f : 1f;

        // Input turns the facing, and running and grip act along the facing. The track only supplies the grade; it no
        // longer decides which way is ahead. Returns the turn rate limit at the current speed.
        public static float Turn(RacerState racer, bool grounded, bool swinging, bool reversing, float dt, in Settings settings)
        {
            ref float turnRate = ref racer.TurnRate;
            ref float heading = ref racer.Heading;
            float turnScale = grounded ? 1f : settings.AirTurnScale;
            // A swing ignores steering for the facing (steering works the rope there): the rope sets the facing
            // (PoleSwing.Step), and turning the facing first would split the velocity across it and let the side grip eat
            // the swing's speed.
            float turnLimit = TurnLimit(racer.Velocity, TurnRadiusScale(racer, settings), settings);
            float steerSign = SteerSign(racer.Velocity, heading, reversing);
            turnRate = swinging ? 0f : Mathf.MoveTowards(turnRate, steerSign * racer.Steer * turnLimit * turnScale, settings.TurnAcceleration * dt);
            heading = Mathf.Repeat(heading + turnRate * dt + 180f, 360f) - 180f;
            return turnLimit;
        }

        // The running force: grip takes out the side speed, the forward speed moves toward the target at the chosen
        // acceleration, and gravity pulls the vertical speed down. grade is the track's under the runner.
        public static Push Drive(RacerState racer, float grade, in Conditions now, float turnLimit, float dt, in Settings settings,
            in Slingshot.Settings sling)
        {
            ref Vector3 velocity = ref racer.Velocity;
            Vector3 facing = FacingOf(racer.Heading);
            Vector3 right = RightOf(racer.Heading);
            float grip = now.Grounded ? settings.SideGrip : settings.AirSideGrip;
            float sideSpeed = Mathf.MoveTowards(Vector3.Dot(velocity, right), 0f, grip * dt);
            float baseTarget = RunTarget(racer, grade, now, turnLimit, dt, settings);
            float swingCarried = CarryTarget(ref racer.SwingCarrySpeed, baseTarget, settings.SwingCarryFalloff, dt);
            float padCarried = CarryTarget(ref racer.BoostZoneCarrySpeed, baseTarget, settings.BoostZoneFalloff, dt);
            float turnCost = TurnCost(racer, now, turnLimit, settings);
            // A race's catch-up goes on top of the run, a swing let go and a booster, less what turning costs, and never
            // without the throttle (it would keep a coasting or backing runner going). A pad's carry is not raised: the
            // larger of the two holds, so a pulled runner is never slower than its run on a pad's carry. With no catch-up
            // this is the larger of the two carries, raised by a booster, as before (Max is exact either way round).
            float pull = now.Coasting ? 0f : now.Catchup;
            float raised = Slingshot.RaiseTarget(swingCarried, now.Pulling, now.Carrying, turnCost, sling) + pull * turnCost;
            float runTarget = Mathf.Max(raised, padCarried);
            // A grapple heads for its reel speed with the pull on top (goal below) whatever a pad's carry, so it is pulled.
            bool pulled = pull > 0f && (now.GrappleAttached || raised > padCarried);
            // A draft's boost goes on top of whatever the runner heads for (user 2026-11-26 "속도 상한에 안걸리도록"), less what
            // turning costs. The carried speeds above still wear off toward the undrafted target, so it does not cut them short.
            float draft = now.Drafting ? Slipstream.SpeedBonus(racer, settings.RunSpeed) : 0f;
            if (now.Drafting) runTarget += draft * turnCost;
            float currentForward = Vector3.Dot(velocity, facing);
            float acceleration = ForwardAcceleration(currentForward, runTarget, now, settings, sling);
            // Speed that only the turn took the target away from wears off gently (user 2026-11-04): the limit stays, it just
            // takes longer to get there. Speed above the straight target falls as any overspeed.
            if (turnCost < 1f && currentForward > runTarget && currentForward <= runTarget / turnCost)
                acceleration *= settings.TurnFalloffScale;
            // A carried speed wears off in proportion to what is left above running speed (user 2026-10-30, the inverse of
            // the slingshot's pull; a pad first, then a swing let go): hard at first, easing as it nears running speed. In
            // the air it keeps, so a jump flies on the speed it left with.
            float falloff = Mathf.Max(racer.SwingCarrySpeed > 0f ? settings.SwingCarryFalloff : 0f,
                racer.BoostZoneCarrySpeed > 0f ? settings.BoostZoneFalloff : 0f);
            if (falloff > 0f && now.Grounded && !now.Swinging && !now.GrappleAttached && currentForward > runTarget)
                acceleration = Mathf.Max(acceleration, falloff * (currentForward - baseTarget));
            // A grapple reels at GrappleReelSpeed, or at running speed when that is faster.
            float goal = now.GrappleAttached ? Mathf.Max(settings.GrappleReelSpeed, settings.RunSpeed) + draft + pull : runTarget;
            // The swing sets its own speed (PoleSwing.SpeedUp), a draft's too.
            if (now.Drafting && !now.Swinging && currentForward < goal)
                acceleration = Mathf.Max(acceleration, settings.RunAcceleration * Slipstream.AccelerationScale);
            float forwardSpeed = Mathf.MoveTowards(currentForward, goal, acceleration * dt);
            velocity = facing * forwardSpeed + right * sideSpeed + Vector3.up * velocity.y;
            velocity.y = Mathf.Max(velocity.y - settings.Gravity * dt, -MaxFallSpeed);
            return new Push(runTarget, acceleration, pulled);
        }

        // The forward speed the runner heads for this tick before a booster raises it (Slingshot.RaiseTarget).
        private static float RunTarget(RacerState racer, float grade, in Conditions now, float turnLimit, float dt, in Settings settings)
        {
            // In the air too the road below sets the target, so jumping off an uphill does not reach for the flat speed.
            float runTarget = settings.RunSpeed * Mathf.Clamp(1f - settings.SlopeSpeedFactor * grade, settings.MinSlopeSpeedScale, settings.MaxSlopeSpeedScale);
            runTarget *= TurnCost(racer, now, turnLimit, settings);
            // Without the throttle a grounded runner rolls to a stop; in the air the jump keeps what it took off with.
            if (now.Coasting && now.Grounded) runTarget = now.Reversing ? -settings.ReverseSpeed : 0f;
            return runTarget;
        }

        // The share of a target left by turning on the ground: 1 going straight, 1 - TurnSpeedLoss at the turn limit. It
        // takes from a booster's speed as from a run's (Slingshot.RaiseTarget).
        private static float TurnCost(RacerState racer, in Conditions now, float turnLimit, in Settings settings) =>
            settings.TurnSpeedLoss > 0f && now.Grounded && !now.Swinging && turnLimit > 0f
                ? 1f - settings.TurnSpeedLoss * Mathf.Min(1f, Mathf.Abs(racer.TurnRate) / turnLimit)
                : 1f;

        // A carried speed (RacerState.SwingCarrySpeed, BoostZoneCarrySpeed) falls off by falloff of its part above
        // runTarget a second and holds the target up while it lasts; within CarryEnd of running speed it is gone.
        private static float CarryTarget(ref float carry, float runTarget, float falloff, float dt)
        {
            if (carry <= 0f) return runTarget;
            carry -= falloff * Mathf.Max(0f, carry - runTarget) * dt;
            if (carry > runTarget + CarryEnd) return carry;
            carry = 0f;
            return runTarget;
        }

        // How fast the forward speed moves toward the target this tick.
        private static float ForwardAcceleration(float currentForward, float runTarget, in Conditions now, in Settings settings,
            in Slingshot.Settings sling)
        {
            // In the air the throttle speeds the runner up as on the ground, never past the target; let go, the speed stays.
            float acceleration = now.Pulling ? Slingshot.BoostAcceleration(currentForward, runTarget, sling)
                : !now.Grounded && now.GrappleAttached ? GrappleAirAcceleration
                : !now.Grounded && now.Coasting ? 0f
                // Backing up (grounded here): brake while still going forward, then speed up backward.
                : now.Reversing ? (currentForward > 0f ? settings.BrakeDeceleration : settings.ReverseAcceleration)
                : currentForward > runTarget ? (!now.Grounded ? settings.AirDeceleration : now.Coasting ? settings.CoastDeceleration : settings.OverspeedFalloff)
                : now.Carrying ? Slingshot.BoostAcceleration(currentForward, runTarget, sling) : settings.RunAcceleration;
            // The swing sets its own speed (PoleSwing.Step): no running force acts on it.
            return now.Swinging ? 0f : acceleration;
        }
    }
}
