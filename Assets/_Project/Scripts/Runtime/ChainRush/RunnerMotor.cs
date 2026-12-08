using UnityEngine;
using UnityEngine.Serialization;
using ProtoHarness.ChainRush.Audio;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Motion;
using ProtoHarness.ChainRush.Track;

namespace ProtoHarness.ChainRush
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class RunnerMotor : MonoBehaviour
    {
        // Fixed rules of the motion, the same for every runner and scene (not serialized). The running rules' own are in
        // Motion/RunDrive.
        // How long after leaving the ground a jump still counts.
        private const float CoyoteSeconds = 0.1f;
        // How far below the track surface a runner has fallen.
        private const float FallDepth = 12f;
        // The least forward speed a grapple release throws the runner with (before the speed class); an empowered one uses
        // EmpoweredReleaseSpeed.
        private const float ReleaseSpeed = 13f;
        // How fast a grapple reels the runner in, unless running is faster (before the speed class).
        private const float GrappleReelSpeed = 16f;
        [SerializeField] private CharacterController controller;
        [SerializeField] private ChainRushGame game;
        [SerializeField] private GrappleController grapple;
        [SerializeField] private float runSpeed = 10f;
        [SerializeField] private float jumpSpeed = 11.5f;
        [SerializeField] private float gravity = 22f;
        // Steering turns the runner (free steering, COURSE.md 4-3): input sets a target turn rate, the rate
        // follows it by turnAcceleration, and running follows the facing. Air control is scaled down. With a
        // minTurnRadius above 0 the turn rate is also kept to speed / minTurnRadius, so at speed steering alone turns wide
        // (KartRider style: tight corners are for the pole swing); 0 leaves only maxTurnRate.
        [SerializeField] private float maxTurnRate = 120f;
        [SerializeField] private float turnAcceleration = 1200f;
        [SerializeField] private float airTurnScale = 0.5f;
        [SerializeField] private float minTurnRadius = 0f;
        // While a slingshot booster runs minTurnRadius grows by this, so its speed does not buy a tighter turn: 2 at the
        // circuit's run 20 and booster 32 turns 0.8 times as fast as running (user 2026-11-04 "오히려 덜꺽여야").
        [SerializeField] private float boostTurnRadiusScale = 2f;
        // Above run speed times this the turn rate stops growing with speed (user 2026-11-28, "가속했을때 조향이 확
        // 꺾이는"): a pad's 55 m/s reached 120 degrees a second, a booster ending at 32 m/s 73, a swing let go at 29 m/s 66,
        // against a run's 46. 1.3 is the slope's top scale, so a downhill run or a catch-up alone turns as before; both
        // together go past it and are held to it (user 2026-11-30, review: 71 down to 60 degrees a second at the most).
        [SerializeField] private float turnSpeedCapScale = 1.3f;
        // Turning costs speed on the ground (KartRider style): the run target, and a booster's, drops by turnSpeedLoss times
        // turnSpeedLossScale times how hard the runner turns (its turn rate over the turn limit). 0 turns it off. The scale
        // halves the 0.2 saved in the scenes (user 2026-11-04 "감속 절반"), which only the editor may change.
        [SerializeField] private float turnSpeedLoss = 0f;
        [SerializeField] private float turnSpeedLossScale = 0.5f;
        // Speed lost only to turning falls at this share of the overspeed falloff, so a turn eases the speed down to its
        // limit instead of dropping to it (user 2026-11-04 "감속 속도를 1/3", then "1/3 더").
        [SerializeField] private float turnFalloffScale = 1f / 9f;
        // How fast a grounded runner below its run target speeds up to it, in m/s a second.
        [SerializeField] private float runAcceleration = 30f;
        // How fast a grounded runner with the throttle let go slows toward a stop, in m/s a second (2026-10-19).
        [SerializeField] private float coastDeceleration = 6f;
        // Down held without the throttle (user 2026-10-22): a grounded runner still moving forward brakes by brakeDeceleration,
        // then backs up toward reverseSpeed by reverseAcceleration (m/s a second). While it moves backward with the key held,
        // steering turns the other way, as a car's does. In the air it is only coasting.
        [SerializeField] private float brakeDeceleration = 20f;
        [SerializeField] private float reverseSpeed = 6f;
        [SerializeField] private float reverseAcceleration = 8f;
        // An airborne runner (not on a grapple) with the throttle held speeds up as on the ground, toward the run target the
        // road below sets (so not past an uphill's); above it, it slows by airDeceleration in m/s a second. 0 keeps that
        // speed through the jump. With the throttle let go the air keeps the speed as it is (user 2026-10-19).
        [FormerlySerializedAs("airAcceleration")]
        [SerializeField] private float airDeceleration = 5f;
        // Velocity across the facing (from rope swings, wall glances) bleeds off at these rates.
        [SerializeField] private float sideGrip = 60f;
        [SerializeField] private float airSideGrip = 18f;
        // Share of speed lost in a head-on guard hit; glancing hits lose proportionally less. A tick of contact also scrapes
        // off guardScrapeDecel (m/s a second) of speed, 0 turns that off, except for a run pushing into the guard: that slides
        // along it (GuardContact.Slide), and a scrape would stop a shallow rub dead (2026-11-04: 2 degrees, 20 to 0 m/s).
        [SerializeField] private float guardSpeedLoss = 0.15f;
        [SerializeField] private float guardScrapeDecel = 0f;
        // The least turn rate (degrees a second) steering keeps against a guard, where the speed that sets the turn limit is
        // gone: a guard never turns the runner (user 2026-11-04), so the player must be able to.
        [SerializeField] private float guardTurnRate = 60f;
        // TryFindGuardAhead: how far the cast looks, the share of the capsule radius its sphere is drawn in by, and the gap
        // square to a guard (beyond the skin and that inset) that still counts as against it.
        private const float GuardProbeReach = 12f;
        private const float GuardProbeInset = 0.2f;
        private const float GuardProbeGap = 0.05f;
        // Grounded run speed scales by 1 - factor * grade, clamped: uphill slows, downhill speeds up.
        [SerializeField] private float slopeSpeedFactor = 1.5f;
        [SerializeField] private float minSlopeSpeedScale = 0.7f;
        [SerializeField] private float maxSlopeSpeedScale = 1.3f;
        // How fast speed above the grounded run target (a slingshot or swing let go) falls back to it, in m/s a second.
        [SerializeField] private float overspeedFalloff = 30f;
        // How far below the capsule a downhill road may drop in one tick and still be followed.
        [SerializeField] private float groundSnapDistance = 0.3f;
        // Chain slingshot (chain action when not grappling): the chain hooks a point slingLead ahead along the
        // runner's facing and pushes that way without turning the runner, then extra speed carries for a moment.
        // While it runs and the runner is below its boost speed, it accelerates by slingPullAcceleration scaled by how far
        // below that speed it is (2026-10-19): strong from low speed, easing off as it closes in.
        [SerializeField] private float slingLead = 18f;
        [SerializeField] private float slingPullTime = 0.4f;
        [SerializeField] private float slingPullAcceleration = 45f;
        [SerializeField] private float slingTopSpeed = 20f;
        [SerializeField] private float slingCarryTime = 0.8f;
        [SerializeField] private float slingCarrySpeed = 16f;
        // A road pad's instant forward speed, far above the slingshot. It is the same for every runner and speed class
        // (user 2026-10-30 "55까지만"), so a jump that needs the pads (Palm Coast) flies as far in every class. On the
        // ground the part above running speed then falls off by boostZoneFalloff of itself a second (user 2026-10-30
        // "순간에 폭발적인 부스트만": hard at first, easing near running speed; about 5 s from 55 to running speed).
        [SerializeField] private float boostZoneSpeed = 55f;
        [SerializeField] private float boostZoneFalloff = 0.8f;
        // Empowered grapple (chain action while attached): the release throws harder along the facing.
        [SerializeField] private float empoweredReleaseSpeed = 18f;
        // Corner pole swing, the drift of this game (NEXT_REQUESTS.md R4b): every arc has a pole at its center. Pressing
        // the swing key on the ground hooks the nearest pole within poleMaxAngle either side of the track's direction and no farther than its arc's
        // radius plus poleReach (holding the key into reach does not), and only up to poleHookArcShare of the way round its
        // arc, never a corner already passed (user 2026-10-30); the runner circles it for as long as the key is
        // held, with no running force and no time limit. Steering works the rope instead of the facing: the key toward
        // the pole shortens it, the other lets it out, by ropeRate a second, never below minRopeLength; the rope only sets
        // how tight the circle is, the swing goes at the hook's speed (user 2026-10-30). A booster while swinging raises the
        // hook's speed toward its own (PoleSwing.SpeedUp), and
        // without one the throttle held raises it toward swingThrottleSpeedScale times the run speed by the run acceleration
        // (user 2026-10-22); let go, the hook's speed stays. Every swingMetersPerSlot swung fills one gauge slot. Letting go carries
        // the runner straight on at that speed, the part above running speed falling off by swingCarryDecay of itself a
        // second on the ground, as a boost pad's does (user 2026-10-30; it was 3 m/s a second under the name
        // swingCarryFalloff, so the field has a new name rather than read the scenes' 3 as a share).
        // Touching a guard, or a grapple taking hold, ends the swing; a guard ends it without the carry.
        [SerializeField] private float poleMaxAngle = 95f;
        [SerializeField] private float poleReach = 6f;
        [SerializeField] private float poleHookArcShare = 0.5f;
        [SerializeField] private float ropeRate = 6f;
        [SerializeField] private float minRopeLength = 2f;
        [SerializeField] private float swingThrottleSpeedScale = 1.2f;
        [SerializeField] private float swingMetersPerSlot = 35f;
        [SerializeField] private float swingCarryDecay = 0.8f;
        // Falling in a circuit race (KartRider style): the runner comes back on the centerline respawnBackoff metres
        // before where it last stood, at rest, and stands there for respawnHoldTime. The time lost is the penalty.
        [SerializeField] private float respawnBackoff = 4f;
        [SerializeField] private float respawnHoldTime = 1f;
        // A fall within respawnPadReach metres after a boost pad comes back respawnBackoff before that pad instead: a jump
        // only a pad's speed clears (Palm Coast) would otherwise put the runner back past the pad, at rest, to fall again.
        [SerializeField] private float respawnPadReach = 50f;
        // The runner's character and the race's speed class (Configure): scales on the values above, all 1 until given.
        private RunnerProfile profile;
        private float topSpeedScale = 1f;
        private float accelerationScale = 1f;
        private float gaugeChargeScale = 1f;
        private float speedClassScale = 1f;
        // Extra pole reach for a course that permits distant hooks (the tutorial); races keep zero.
        private float extraPoleReach;
        private Vector3 spawnPosition;
        // Scratch for one Move call: the most head-on side contact OnControllerColliderHit reported.
        private Vector3 guardNormal;
        private bool hitGuard;
        // Presentation reads these; the simulation recomputes them every tick.
        private Vector3 slingTarget;
        private Vector3 swingAnchor;

        // Motion state lives in the racer's RacerState; the motor only integrates it.
        public Vector3 Velocity => game.Racer.Velocity;
        public float Steer => game.Racer.Steer;
        public float Heading => game.Racer.Heading;
        public Vector3 Facing => RunDrive.FacingOf(game.Racer.Heading);
        public float ForwardSpeed => Vector3.Dot(game.Racer.Velocity, Facing);
        // The ground turn rate full steering reaches at the current speed, in degrees a second (Step's limit, before the
        // air scale): maxTurnRate, held to speed / minTurnRadius when that is set, a wider radius under a booster or a draft's boost,
        // and no more than at run speed times turnSpeedCapScale.
        public float TurnLimit
        {
            get
            {
                RunDrive.Settings drive = DriveSettings();
                return RunDrive.TurnLimit(game.Racer.Velocity, RunDrive.TurnRadiusScale(game.Racer, drive), drive);
            }
        }
        public float SideSpeed => Vector3.Dot(game.Racer.Velocity, RunDrive.RightOf(game.Racer.Heading));
        public bool IsGrounded => game.Racer.Grounded;
        public float Speed => game.Racer.Velocity.magnitude;
        // Speed along the ground only: a grounded runner keeps a small downward velocity that holds it to the road
        // (-2 m/s plus one tick of gravity), which Speed counts and a speedometer must not.
        public float HorizontalSpeed => new Vector2(game.Racer.Velocity.x, game.Racer.Velocity.z).magnitude;
        public float Gauge => game.Racer.Gauge;
        public bool IsSlingPulling => Slingshot.IsPulling(game.Racer.SlingTicks, SlingSettings());
        public Vector3 SlingTarget => slingTarget;
        public bool IsSwinging => game.Racer.SwingTicks > 0;
        public Vector3 SwingAnchor => swingAnchor;
        public bool IsRespawning => game.Racer.RespawnHoldTicks > 0;
        // A contact with another runner broke this runner's swing a moment ago: a swing press hooks nothing yet.
        public bool IsHookCoolingDown => game.Racer.HookCooldownTicks > 0;
        // How near a draft's charge is to its boost, 0 to 1 (Slipstream); 0 while the runner is not right behind another.
        public float DraftCharge => game.Racer.DraftChargeTicks / (float)Slipstream.ChargeTicks;
        public bool IsDrafting => game.Racer.DraftBoostTicks > 0;
        // The share of its running speed the race's catch-up actually pulled this runner along by on its latest Step: the
        // share given while swinging, or while running with the throttle; 0 coasting or backing up off a swing, while a
        // pad's carry holds the run above the pulled target (Phase C-3), during a respawn hold and when not running. Presentation only (the HUD's TOW mark, Phase C-2 B3): not simulation state,
        // not in RacerState or a snapshot, recomputed by every Step.
        public float AppliedCatchupShare { get; private set; }
        // How long a runner whose swing another runner's contact broke hooks no pole (user 2026-11-21, swing cooldown
        // S1-S3): the 25th tick after the contact hooks again, 0.5 s, the wait the bots kept on their own before
        // (BotTuning.ContactRehookTicks), now the simulation's for every runner.
        public static readonly int ContactRehookTicks = Ticks.FromSeconds(0.5f);
        // The profile given by Configure; null runs on the scene's values.
        public RunnerProfile Profile => profile;
        public Vector3 ContactCenter => transform.TransformPoint(controller.center);
        public float ContactRadius => controller.radius;
        public float ContactHeight => controller.height;
        // The speed class's scale given by Configure (Flow.SpeedScale); 1 is the scene's speeds.
        public float SpeedClassScale => speedClassScale;
        // The values the simulation runs on: the scene's, scaled by the profile and the speed class.
        public float RunSpeed => runSpeed * topSpeedScale * speedClassScale;
        public float RunAcceleration => runAcceleration * accelerationScale * speedClassScale;
        public float SlingTopSpeed => slingTopSpeed * topSpeedScale * speedClassScale;
        public float SlingCarrySpeed => slingCarrySpeed * topSpeedScale * speedClassScale;
        public float BoostZoneSpeed => boostZoneSpeed;
        public float EmpoweredReleaseSpeed => empoweredReleaseSpeed * topSpeedScale * speedClassScale;
        public float SwingMetersPerSlot => swingMetersPerSlot / gaugeChargeScale;

        // Gives the runner a character for the runs to come (the lobby's choice, RaceAssembler), at the scene's speeds.
        public void Configure(RunnerProfile runner) => Configure(runner, 1f);

        // Gives the runner a character and the race's speed class scale (Flow.SpeedScale) for the runs to come. The scale
        // goes on the speeds and the run acceleration, as the profile's do, and on the grapple's fixed release and reel
        // speeds; jumps, gravity, decelerations and the turn radius stay. Not while a run is going: the run would change halfway.
        public void Configure(RunnerProfile runner, float speedScale)
        {
            if (runner == null) throw new System.ArgumentNullException(nameof(runner));
            if (!runner.TryValidate(out string error)) throw new System.ArgumentException(error, nameof(runner));
            if (!(speedScale > 0f) || float.IsInfinity(speedScale))
                throw new System.ArgumentOutOfRangeException(nameof(speedScale), speedScale, "RunnerMotor: the speed class scale must be positive.");
            if (game.IsRunning || game.IsPaused) throw new System.InvalidOperationException("RunnerMotor: configure the runner before the run, not during it.");
            profile = runner;
            topSpeedScale = runner.TopSpeedScale;
            accelerationScale = runner.AccelerationScale;
            gaugeChargeScale = runner.GaugeChargeScale;
            speedClassScale = speedScale;
        }

        public void ReachPolesFrom(float metres)
        {
            if (!(metres >= 0f) || float.IsInfinity(metres))
                throw new System.ArgumentOutOfRangeException(nameof(metres), metres, "RunnerMotor: extra pole reach must be finite and not negative.");
            if (game.IsRunning || game.IsPaused)
                throw new System.InvalidOperationException("RunnerMotor: set pole reach before the run, not during it.");
            extraPoleReach = metres;
        }

        private void Awake()
        {
            if (controller == null || game == null || grapple == null)
            {
                Debug.LogError("RunnerMotor: controller, game and grapple must be assigned.", this);
                enabled = false;
                return;
            }
            spawnPosition = transform.position;
        }

        private void OnValidate()
        {
            if (runSpeed <= 0f || jumpSpeed <= 0f || gravity <= 0f)
                Debug.LogError("RunnerMotor: movement settings must be positive.", this);
            if (maxTurnRate <= 0f || turnAcceleration <= 0f || airTurnScale < 0f || airTurnScale > 1f || minTurnRadius < 0f)
                Debug.LogError("RunnerMotor: turn rate and acceleration must be positive, air turn scale within [0, 1], the turn radius not negative.", this);
            if (turnSpeedCapScale < 1f)
                Debug.LogError("RunnerMotor: the turn speed cap scale must be at least 1 (the run turns as it always did).", this);
            if (boostTurnRadiusScale < 1f || turnSpeedLossScale < 0f || turnSpeedLossScale > 1f || turnFalloffScale <= 0f || turnFalloffScale > 1f)
                Debug.LogError("RunnerMotor: the booster's turn radius scale must be at least 1, the turn speed loss scale within [0, 1], the turn falloff scale within (0, 1].", this);
            if (turnSpeedLoss < 0f || turnSpeedLoss >= 1f || runAcceleration <= 0f || airDeceleration < 0f)
                Debug.LogError("RunnerMotor: the turn speed loss must be within [0, 1), the run acceleration positive, the air deceleration not negative.", this);
            if (sideGrip < 0f || airSideGrip < 0f || guardSpeedLoss < 0f || guardSpeedLoss > 1f || guardScrapeDecel < 0f || guardTurnRate < 0f)
                Debug.LogError("RunnerMotor: grips, the guard scrape and the guard turn rate cannot be negative, guard speed loss within [0, 1].", this);
            if (slopeSpeedFactor < 0f || minSlopeSpeedScale <= 0f || minSlopeSpeedScale > 1f || maxSlopeSpeedScale < 1f)
                Debug.LogError("RunnerMotor: slope factor cannot be negative, and the speed scale range must be within (0, 1] .. [1, inf).", this);
            if (groundSnapDistance < 0f || overspeedFalloff <= 0f || coastDeceleration <= 0f)
                Debug.LogError("RunnerMotor: ground snap distance cannot be negative, the overspeed falloff and coast deceleration must be positive.", this);
            if (brakeDeceleration <= 0f || reverseSpeed <= 0f || reverseAcceleration <= 0f)
                Debug.LogError("RunnerMotor: the brake deceleration, reverse speed and reverse acceleration must be positive.", this);
            if (slingLead <= 0f || slingPullTime <= 0f || slingPullAcceleration <= 0f || slingTopSpeed <= runSpeed
                || slingCarryTime < 0f || slingCarrySpeed < runSpeed || empoweredReleaseSpeed < ReleaseSpeed)
                Debug.LogError($"RunnerMotor: slingshot settings must be positive, its speeds above run speed, and the empowered release at least the normal {ReleaseSpeed}.", this);
            if (!(boostZoneSpeed > slingTopSpeed) || float.IsInfinity(boostZoneSpeed) || !(boostZoneFalloff > 0f) || float.IsInfinity(boostZoneFalloff))
                Debug.LogError("RunnerMotor: boost zone speed must be finite and above slingshot top speed, its falloff positive and finite.", this);
            if (!(poleMaxAngle > 0f && poleMaxAngle < 180f) || poleReach < 0f || !(poleHookArcShare > 0f && poleHookArcShare <= 1f) || ropeRate < 0f || minRopeLength <= 0f)
                Debug.LogError("RunnerMotor: the pole angle must be within (0, 180) degrees, the pole reach and rope rate not negative, the hook's arc share within (0, 1], the shortest rope positive.", this);
            if (swingMetersPerSlot <= 0f || !(swingCarryDecay > 0f) || float.IsInfinity(swingCarryDecay))
                Debug.LogError("RunnerMotor: the swing's metres per slot and carry decay must be positive.", this);
            if (swingThrottleSpeedScale < 1f)
                Debug.LogError("RunnerMotor: the swing throttle speed scale must be at least 1 (the run speed).", this);
            if (respawnBackoff < 0f || respawnHoldTime < 0f || !(respawnPadReach >= 0f))
                Debug.LogError("RunnerMotor: respawn backoff, hold time and pad reach cannot be negative.", this);
        }

        public void PrimaryAction()
        {
            if (!game.IsRunning) return;
            RacerState racer = game.Racer;
            if (IsGrounded || racer.CoyoteTime > 0f) racer.JumpQueued = true;
            else grapple.TryAttach();
        }

        // One simulation tick, called only by ChainRushGame.FixedUpdate. The stages run in the order below, each on what
        // the ones before it left in the racer's state; the order is part of the replay fingerprint. The rules live in
        // Motion/; the motor reads the input, moves the controller and keeps the order. behind: the runner is right behind
        // another (RaceField works that out before anyone moves), which charges a draft. catchupShare: the share of the
        // running speed a race's catch-up adds this tick (Catchup.Share, from RaceField's standings); 0 racing alone.
        public void Step(in TickInput input, bool behind = false, float catchupShare = 0f)
        {
            if (!(catchupShare >= 0f && catchupShare <= Catchup.MaxShare))
                throw new System.ArgumentOutOfRangeException(nameof(catchupShare), catchupShare, $"RunnerMotor: a catch-up share is from 0 to {Catchup.MaxShare}.");
            AppliedCatchupShare = 0f;
            if (!game.IsRunning) return;
            NormalizeController();
            RacerState racer = game.Racer;
            // The wait after a contact broke a swing runs on every tick, a respawn hold's too.
            if (racer.HookCooldownTicks > 0) racer.HookCooldownTicks--;
            // A runner just put back on the track stands still and ignores its controls until the hold runs out.
            if (racer.RespawnHoldTicks > 0)
            {
                racer.RespawnHoldTicks--;
                racer.Steer = 0f;
                return;
            }
            RunDrive.Settings drive = DriveSettings();
            Slingshot.Settings sling = SlingSettings();
            racer.Steer = input.Steer;
            if (input.PrimaryPressed) PrimaryAction();
            if (input.ReleasePressed) grapple.Release(true);
            float dt = Ticks.Seconds;
            bool grounded = racer.Grounded;
            ApplyJump(racer, grounded, dt);
            TrackFrame frame = game.Track.Frame(transform.position);
            if (input.ChainActionPressed) ChainAction(input.Coasting);
            // What a race's catch-up adds this tick, in m/s (Catchup). A swing goes this much faster than its own speed
            // whatever the throttle, as it keeps its own speed without it (PoleSwing.Step); the run is pulled only with the
            // throttle (catchup below, RunDrive.Drive), so a coasting or backing runner still slows down.
            float swingPull = catchupShare * RunSpeed;
            if (input.SwingPressed) TryHookPole(swingPull);
            // A swing lasts while the swing key is held. A press counts as held for its own tick, so a tap that comes and
            // goes between two ticks still swings for one tick.
            bool swingHeld = input.SwingHeld || input.SwingPressed;
            bool coasting = input.Coasting;
            float catchup = coasting ? 0f : swingPull;
            if (racer.SwingTicks > 0 && (!swingHeld || grapple.IsAttached))
                PoleSwing.End(racer, racer.Velocity, racer.Heading, Slipstream.SpeedBonus(racer, RunSpeed) + swingPull);
            // Backing up is coasting with the down arrow, so it cuts a booster too.
            bool reversing = coasting && input.Reversing;
            if (coasting) Slingshot.Cut(racer);
            if (Slipstream.Advance(racer, behind, coasting)) game.PlayCue(RaceCue.Draft);
            bool swinging = racer.SwingTicks > 0;
            AppliedCatchupShare = swinging || !coasting ? catchupShare : 0f; // As MoveAndCollide takes swingPull / catchup below.
            bool pulling = Slingshot.IsPulling(racer.SlingTicks, sling);
            bool carrying = racer.SlingTicks > 0 && !pulling;
            float turnLimit = RunDrive.Turn(racer, grounded, swinging, reversing, dt, drive);
            PoleSwing.SpeedUp(racer, swinging, coasting, pulling, carrying, dt, SwingSettings(), sling);
            if (pulling && !swinging) slingTarget = Slingshot.HookPoint(racer.Heading, transform.position, sling);
            var now = new RunDrive.Conditions
            {
                Grounded = grounded,
                Swinging = swinging,
                Coasting = coasting,
                Reversing = reversing,
                Pulling = pulling,
                Carrying = carrying,
                GrappleAttached = grapple.IsAttached,
                Drafting = racer.DraftBoostTicks > 0,
                Catchup = catchup,
            };
            Vector3 arrived = racer.Velocity;
            RunDrive.Push push = RunDrive.Drive(racer, frame.Grade, now, turnLimit, dt, drive, sling);
            // Off a swing the pull only works through the run's target, which a pad's larger carry can hold above it: then
            // nothing was pulled this tick and the TOW goes out (Phase C-3, Codex re-review ② of C-2).
            if (!swinging && !push.Pulled) AppliedCatchupShare = 0f;
            // Only the run on the ground pushes along a guard; a swing, a grapple or a jump just loses the push into it.
            if (grounded && !swinging && !grapple.IsAttached && TryFindGuardAhead(push.Target, out Vector3 guard))
            {
                GlanceOffGuard(ref arrived, guard);
                GuardContact.Slide(ref racer.Velocity, arrived, Facing, guard, push, dt);
                float steer = RunDrive.SteerSign(arrived, racer.Heading, reversing) * racer.Steer;
                GuardContact.TurnOut(ref racer.Heading, steer, turnLimit, guardTurnRate, dt);
            }
            MoveAndCollide(racer, frame, grounded, swinging, push.Target, dt, swingPull, catchup);
            CountDownAndCheckFall(racer);
        }

        // The speed into a guard that sounds as a hit. Glance takes that speed away, so a runner held against the guard or
        // rubbing along it stays under this and each hit sounds once, with nothing kept between ticks.
        private const float GuardHitCueSpeed = 3f;

        private void GlanceOffGuard(ref Vector3 velocity, Vector3 guard)
        {
            if (GuardContact.SpeedInto(velocity, guard) >= GuardHitCueSpeed) game.PlayCue(RaceCue.GuardHit);
            GuardContact.Glance(ref velocity, guard, guardSpeedLoss);
        }

        // Finds the guard the run is pushing into, before the move: a contact found only after it leaves that tick's move to
        // the side grip, and a slow run along a guard barely goes (2026-11-04: 1.24 m/s shown, 0.10 m moved in a second). The
        // cast goes the way the run pushes; a shallow push reaches the guard far along it, so what counts is the gap square
        // to the guard. Nothing is kept between ticks: the answer comes from the position, as SnapToGround's does.
        private bool TryFindGuardAhead(float push, out Vector3 normal)
        {
            normal = Vector3.zero;
            if (push == 0f) return false;
            Vector3 direction = Facing * Mathf.Sign(push);
            float inset = controller.radius * GuardProbeInset;
            // The sphere is drawn in so that it starts clear of a guard the capsule rests against: a cast misses what it
            // starts inside.
            PhysicsScene world = gameObject.scene.GetPhysicsScene();
            if (!world.SphereCast(transform.TransformPoint(controller.center), controller.radius - inset, direction, out RaycastHit hit,
                    GuardProbeReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            normal = hit.normal;
            if (!IsGuard(ref normal)) return false;
            return hit.distance * -Vector3.Dot(direction, normal) <= controller.skinWidth + inset + GuardProbeGap;
        }

        // Coyote time, then a queued jump if it still counts.
        private void ApplyJump(RacerState racer, bool grounded, float dt)
        {
            ref Vector3 velocity = ref racer.Velocity;
            ref float coyoteTime = ref racer.CoyoteTime;
            coyoteTime = grounded ? CoyoteSeconds : Mathf.Max(0f, coyoteTime - dt);
            if (grounded && velocity.y < 0f) velocity.y = -2f;
            if (!racer.JumpQueued) return;
            if (coyoteTime > 0f)
            {
                velocity.y = jumpSpeed;
                coyoteTime = 0f;
                game.PlayCue(RaceCue.Jump);
            }
            racer.JumpQueued = false;
        }

        // Moves the capsule by this tick's velocity, held by the grapple's rope and the swing, then settles the contacts:
        // the ceiling, a guard, a kicker's crest, the ground and the grapple.
        // swingPull and runPull: what a race's catch-up adds to the swing's speed and to the run's this tick (Step).
        private void MoveAndCollide(RacerState racer, TrackFrame frame, bool grounded, bool swinging, float push, float dt,
            float swingPull, float runPull)
        {
            ref Vector3 velocity = ref racer.Velocity;
            ref float heading = ref racer.Heading;
            Vector3 before = transform.position;
            Vector3 displacement = velocity * dt;
            grapple.ConstrainMotion(transform.position, ref displacement, ref velocity, dt);
            if (swinging) PoleSwing.Step(racer, transform.position, ref velocity, ref heading, ref displacement, dt, SwingSettings(), out swingAnchor, swingPull);
            hitGuard = false;
            CollisionFlags flags = controller.Move(displacement);
            SyncGrounded();
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;
            if (hitGuard)
            {
                // A swing that carries the runner into a guard snaps there, without the carry.
                racer.SwingTicks = 0;
                GlanceOffGuard(ref velocity, guardNormal);
                bool runPushing = grounded && !swinging && !grapple.IsAttached && push * Vector3.Dot(Facing, guardNormal) < 0f;
                if (guardScrapeDecel > 0f && !runPushing) GuardContact.Scrape(ref velocity, guardScrapeDecel, dt);
            }
            // A runner that ran over a kicker's lip this tick leaves the road climbing by its forward speed (user 2026-10-25,
            // Finger Lanes: the faster, the farther); the up speed also keeps the ground snap below from pulling it back.
            // The lip is found by the S moved along the frame, so nothing new is kept between ticks.
            if (grounded && !swinging && !grapple.IsAttached
                && game.Track.TryLaunchBetween(frame.S, frame.S + Vector3.Dot(transform.position - before, frame.Forward), out float lift))
                velocity.y = Mathf.Max(velocity.y, lift * Mathf.Max(0f, velocity.x * frame.Forward.x + velocity.z * frame.Forward.z));
            // A pad uses the same S moved as a kicker. Only the horizontal facing component rises; sideways and vertical
            // speed stay. The speed it gives is kept as the pad's carry (RacerState.BoostZoneCarrySpeed), which the next
            // ticks' drive wears off (RunDrive.BoostZoneTarget).
            if (grounded && !swinging && !grapple.IsAttached
                && game.Track.TryBoostBetween(frame.S, frame.S + Vector3.Dot(transform.position - before, frame.Forward)))
            {
                Slingshot.Cut(racer);
                Vector3 facing = Facing;
                float forwardSpeed = Vector3.Dot(velocity, facing);
                float boosted = Mathf.Max(forwardSpeed, BoostZoneSpeed);
                velocity += facing * (boosted - forwardSpeed);
                // A draft's boost goes on top of the carry (RunDrive.Drive), so the carry is the pad's speed without it. The
                // catch-up does not raise a pad's carry, so the speed it gave is left out too (review 2026-11-27, Codex: a
                // runner coming in faster than the pad kept the pull in the carry after the pull was gone).
                racer.BoostZoneCarrySpeed = Mathf.Max(forwardSpeed - Slipstream.SpeedBonus(racer, RunSpeed) - runPull, BoostZoneSpeed);
                game.PlayCue(RaceCue.BoostZone);
            }
            if (grounded && !racer.Grounded && velocity.y <= 0f && !grapple.IsAttached) SnapToGround();
            if (racer.Grounded && grapple.IsAttached) grapple.Release(false);
            if (racer.Grounded) racer.ClearAirGrapple();
            if (grapple.IsAttached && Vector3.Dot(transform.position - grapple.AnchorPosition, frame.Forward) > 0.5f)
                grapple.Release(true);
        }

        // Counts the slingshot and a draft's boost down and the swing up, then checks for a fall. Falling is measured from the track surface,
        // so a long downhill is not a fall. A circuit race puts the runner back on the track; the other courses end the run.
        private void CountDownAndCheckFall(RacerState racer)
        {
            if (racer.SlingTicks > 0) racer.SlingTicks--;
            Slipstream.CountDown(racer);
            if (racer.SwingTicks > 0) racer.SwingTicks++;
            TrackCoord here = game.Track.Project(transform.position);
            if (here.H < -FallDepth)
            {
                if (game.IsCircuit) RespawnOnTrack();
                else game.FailRun();
                return;
            }
            if (racer.Grounded) racer.LastGroundedS = here.S;
        }

        // The values the motion rules run on, read from the serialized fields on every call so a change made in the
        // inspector or by a test applies at once. Speeds come scaled by the runner's profile.
        private RunDrive.Settings DriveSettings() => new RunDrive.Settings
        {
            RunSpeed = RunSpeed,
            GrappleReelSpeed = GrappleReelSpeed * speedClassScale,
            RunAcceleration = RunAcceleration,
            MaxTurnRate = maxTurnRate,
            TurnAcceleration = turnAcceleration,
            AirTurnScale = airTurnScale,
            MinTurnRadius = minTurnRadius,
            BoostTurnRadiusScale = boostTurnRadiusScale,
            MaxTurnSpeed = RunSpeed * turnSpeedCapScale,
            TurnSpeedLoss = turnSpeedLoss * turnSpeedLossScale,
            TurnFalloffScale = turnFalloffScale,
            CoastDeceleration = coastDeceleration,
            BrakeDeceleration = brakeDeceleration,
            ReverseSpeed = reverseSpeed,
            ReverseAcceleration = reverseAcceleration,
            AirDeceleration = airDeceleration,
            SideGrip = sideGrip,
            AirSideGrip = airSideGrip,
            SlopeSpeedFactor = slopeSpeedFactor,
            MinSlopeSpeedScale = minSlopeSpeedScale,
            MaxSlopeSpeedScale = maxSlopeSpeedScale,
            OverspeedFalloff = overspeedFalloff,
            SwingCarryFalloff = swingCarryDecay,
            BoostZoneFalloff = boostZoneFalloff,
            Gravity = gravity,
        };

        private Slingshot.Settings SlingSettings() => new Slingshot.Settings
        {
            Lead = slingLead,
            PullTime = slingPullTime,
            PullAcceleration = slingPullAcceleration,
            TopSpeed = SlingTopSpeed,
            CarryTime = slingCarryTime,
            CarrySpeed = SlingCarrySpeed,
            OverspeedFalloff = overspeedFalloff,
        };

        private PoleSwing.Settings SwingSettings() => new PoleSwing.Settings
        {
            RopeRate = ropeRate,
            MinRopeLength = minRopeLength,
            ThrottleSpeedScale = swingThrottleSpeedScale,
            MetersPerSlot = SwingMetersPerSlot,
            RunSpeed = RunSpeed,
            RunAcceleration = RunAcceleration,
            CarryDecay = swingCarryDecay,
        };

        // Puts a fallen runner on the centerline respawnBackoff metres before where it last stood, as high as the start
        // slot, facing along the track and at rest, and starts the hold. The chain gauge is kept; a grapple, slingshot or
        // swing ends without its boost. LastGroundedS stays, so a second fall before landing comes back to the same place.
        // Just after a boost pad it comes back before the pad (respawnPadReach).
        private void RespawnOnTrack()
        {
            RacerState racer = game.Racer;
            grapple.Release(false);
            double s = racer.LastGroundedS - respawnBackoff;
            // A landing just beyond a gap must not put the backoff inside that gap, on a loop as on an open course (user
            // 2026-11-19, Palm Coast: a fall just past the sea came back above it, again and again). The gap comes first so
            // that the pad that throws over it is then found from its near side.
            if (game.Circuit.TryGetNextGap(s, out double gapStart, out double gapEnd, out _) && s >= gapStart && s <= gapEnd)
                s = gapStart - respawnBackoff;
            if (game.Track.TryBoostZoneBehind(s, respawnPadReach, out double pad)) s = pad - respawnBackoff;
            // The open course's start is a hard bound: respawning there faces the road ahead rather than the rear end guard.
            if (!game.Track.IsLoop) s = System.Math.Max(0d, System.Math.Min(game.Circuit.Definition.LapLength, s));
            TrackFrame frame = game.Track.FrameAt(s);
            controller.enabled = false;
            transform.position = frame.TransformPoint(new Vector3(0f, 1.05f, 0f));
            controller.enabled = true;
            controller.Move(Vector3.down * 0.3f);
            SyncGrounded();
            Physics.SyncTransforms();
            racer.Velocity = Vector3.zero;
            racer.JumpQueued = false;
            racer.CoyoteTime = 0f;
            racer.SlingTicks = 0;
            racer.SwingTicks = 0;
            racer.SwingCarrySpeed = 0f;
            racer.BoostZoneCarrySpeed = 0f;
            racer.Heading = Mathf.Atan2(frame.Forward.x, frame.Forward.z) * Mathf.Rad2Deg;
            racer.TurnRate = 0f;
            racer.RespawnHoldTicks = Ticks.FromSeconds(respawnHoldTime);
            racer.HookCooldownTicks = 0;
            racer.DraftChargeTicks = 0;
            racer.DraftBoostTicks = 0;
            racer.DraftCooldownTicks = 0;
            game.PlayCue(RaceCue.Respawn);
        }

        // One gauge slot buys the chain action that fits the moment: while grappling it empowers the grapple;
        // otherwise it fires the slingshot. Without a whole slot, or with that action already running, nothing
        // happens and nothing is spent. Corner pole swings are the swing key's, not the chain action's.
        // On a grapple the chain action empowers it; otherwise it fires the slingshot booster, which needs the throttle
        // (KartRider style, 2026-10-19): without it the press does nothing and the slot is kept.
        private void ChainAction(bool coasting)
        {
            RacerState racer = game.Racer;
            if (grapple.IsAttached)
            {
                if (racer.GrappleEmpowered || !racer.TrySpendGaugeSlot()) return;
                racer.EmpowerGrapple();
                game.PlayCue(RaceCue.Boost);
                return;
            }
            if (Slingshot.TryFire(racer, coasting, SlingSettings())) game.PlayCue(RaceCue.Boost);
        }

        // A swing key press hooks the corner pole in reach, if there is one, at the rope length and speed of this moment.
        // It costs nothing. In the air (a jump, or past the coyote time off a ledge), while grappling or already swinging,
        // a press does nothing, and so it does for ContactRehookTicks after a contact broke a swing. Step calls it after
        // the jump, which clears the coyote time, so a press on the takeoff tick does not hook either.
        private void TryHookPole(float pull)
        {
            RacerState racer = game.Racer;
            if (racer.CoyoteTime <= 0f || grapple.IsAttached || racer.SwingTicks > 0 || racer.HookCooldownTicks > 0 || !TryFindPole(out Vector3 pole)) return;
            PoleSwing.Hook(racer, transform.position, pole, pull);
            game.PlayCue(RaceCue.PoleHook);
        }

        // The corner pole a swing key press would hook from here and now, if any (see poleMaxAngle, poleReach and poleHookArcShare). The
        // angle is taken from the track's direction here, not the facing: in a corner the facing falls behind the track (the
        // turn limit), which put the pole past the angle halfway round (measured 2026-10-25, DECISIONS "측정: 코너 중간에 …").
        // The simulation asks it on a press; presentation and bots may ask it any time, since it only reads.
        public bool TryFindPole(out Vector3 pole)
        {
            Vector3 forward = game.Track.Frame(transform.position).Forward;
            // Distant hooks on an open floor must cover the whole ring, including the shared half-turn boundaries.
            // With no additional reach, races keep their original corner cutoff and every query value.
            float arcShare = extraPoleReach > 0f ? 1f : poleHookArcShare;
            return game.Track.TryFindPole(transform.position, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg, poleMaxAngle, poleReach + extraPoleReach, out pole, arcShare);
        }

        // Downhill the road can drop away faster than one tick of grounded fall. When ground is still within
        // reach, pull the capsule back onto it so grounded checks (jump, encounters) do not flicker.
        // Past a ledge the cast finds nothing and the runner falls as before.
        private void SnapToGround()
        {
            float radius = controller.radius;
            Vector3 bottom = transform.TransformPoint(controller.center) + Vector3.down * (controller.height * 0.5f - radius);
            float reach = groundSnapDistance + controller.skinWidth;
            // The physics world of the scene this runner lives in: a race world loaded on its own physics scene must
            // not see another racer's world (for the main scene this is the default physics scene).
            PhysicsScene world = gameObject.scene.GetPhysicsScene();
            if (!world.SphereCast(bottom, radius, Vector3.down, out RaycastHit hit, reach,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            controller.Move(Vector3.down * (hit.distance + controller.skinWidth));
            SyncGrounded();
        }

        // The physics controller keeps its own position at higher precision than transform.position, so a runner put
        // back at a saved transform position (a rollback) would start the next Move from a slightly different place
        // than the run that was saved. Re-enabling the controller makes its position exactly the transform's, so
        // every tick starts from the float position alone and a restored tick is the same tick.
        // Grounded is not touched: it is the racer's copy, taken after the last Move.
        private void NormalizeController()
        {
            controller.enabled = false;
            controller.enabled = true;
        }

        // The racer's copy of the controller's grounded answer (see RacerState.Grounded). Call it right after anything
        // that moves or re-enables the controller.
        private void SyncGrounded() => game.Racer.Grounded = controller.isGrounded;

        // empowered: the grapple was empowered by a chain action before this release.
        public void AddReleaseBoost(bool empowered)
        {
            // A full takeoff impulse keeps the capsule above the next platform lip.
            ref Vector3 velocity = ref game.Racer.Velocity;
            float heading = game.Racer.Heading;
            Vector3 facing = RunDrive.FacingOf(heading);
            Vector3 right = RunDrive.RightOf(heading);
            float forwardSpeed = Mathf.Max(Vector3.Dot(velocity, facing), empowered ? EmpoweredReleaseSpeed : ReleaseSpeed * speedClassScale);
            velocity = facing * forwardSpeed + right * Vector3.Dot(velocity, right) + Vector3.up * Mathf.Max(velocity.y, jumpSpeed);
        }

        // Turns the facing to the track's direction here. StartRun calls it after the racer state resets.
        public void FaceTrack()
        {
            Vector3 forward = game.Track.Frame(transform.position).Forward;
            game.Racer.Heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            game.Racer.TurnRate = 0f;
        }

        // Guards are the walls along the road edges. A contact counts when its normal is level and runs
        // across the track; deck lips and fronts face along the track and are left to the controller.
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Vector3 normal = hit.normal;
            if (!IsGuard(ref normal)) return;
            if (hitGuard && Vector3.Dot(normal, Facing) >= Vector3.Dot(guardNormal, Facing)) return;
            guardNormal = normal;
            hitGuard = true;
        }

        // Levels a contact's normal and says whether it is a guard's.
        private bool IsGuard(ref Vector3 normal)
        {
            if (Mathf.Abs(normal.y) > 0.3f) return false;
            normal.y = 0f;
            normal.Normalize();
            return Mathf.Abs(Vector3.Dot(normal, game.Track.Frame(transform.position).Forward)) <= 0.5f;
        }

        public void ShiftOrigin(Vector3 offset)
        {
            controller.enabled = false;
            transform.position += offset;
            controller.enabled = true;
            SyncGrounded();
            // A swing's pole is a world position like the track it came from (Centerline.ShiftOrigin moves that).
            if (game.Racer.SwingTicks > 0) game.Racer.SwingCenter += offset;
        }

        // Puts the runner at a position without moving it through the world (a rollback, a test). The grounded
        // copy is refreshed from the controller; a rollback then overwrites it with the saved answer.
        public void SetPosition(Vector3 position)
        {
            controller.enabled = false;
            transform.position = position;
            controller.enabled = true;
            SyncGrounded();
            Physics.SyncTransforms();
        }

        public void ResetAtSpawn()
        {
            AppliedCatchupShare = 0f; // A restart's countdown steps nothing: no pull is left over from the last run.
            grapple.Release(false);
            grapple.ClearMiss();
            controller.enabled = false;
            transform.position = spawnPosition;
            controller.enabled = true;
            controller.Move(Vector3.down * 0.3f);
            SyncGrounded();
            RacerState racer = game.Racer;
            racer.Velocity = Vector3.zero;
            racer.Steer = 0f;
            racer.JumpQueued = false;
            racer.CoyoteTime = 0f;
        }

        // A field's contact pass is not another simulation tick: no drive, rope release, pads, gauge or timers.
        public Vector3 ApplyContact(Vector3 displacement, Vector3 velocityChange)
        {
            if (displacement.y != 0f || velocityChange.y != 0f)
                throw new System.ArgumentException("RunnerMotor: contact must be horizontal.");
            if (displacement == Vector3.zero && velocityChange == Vector3.zero) return Vector3.zero;
            RacerState racer = game.Racer;
            racer.Velocity += velocityChange;
            // A broken swing starts the wait before the next hook; a contact that breaks none starts nothing.
            if (racer.SwingTicks > 0) racer.HookCooldownTicks = ContactRehookTicks;
            racer.SwingTicks = 0;
            bool grounded = racer.Grounded;
            hitGuard = false;
            controller.Move(displacement);
            Vector3 wallNormal = hitGuard ? guardNormal : Vector3.zero;
            SyncGrounded();
            if (grounded && !racer.Grounded && racer.Velocity.y <= 0f && !grapple.IsAttached) SnapToGround();
            if (racer.Grounded) racer.LastGroundedS = game.Track.Project(transform.position).S;
            return wallNormal;
        }

        // Retained across ResetAtSpawn, including countdowns and restarts. Solo runs never call this.
        public void UseStartPosition(Vector3 position)
        {
            if (game.IsRunning || game.IsPaused) throw new System.InvalidOperationException("RunnerMotor: set the start position before the run.");
            spawnPosition = position;
        }
    }
}
