using System;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Motion;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.ChainRush.Bots
{
    // Decisions use only the track, this runner, and the field's common pre-input position/velocity snapshot.
    // No simulation mutation: even chain actions go through TickInput and the motor's real gauge spending rule.
    public sealed class RaceBot : IInputSource
    {
        private enum Stage { OnLoop, FirstSwing, Straight, SecondSwing }
        private readonly ChainRushGame game;
        private readonly RunnerMotor runner;
        private readonly GrappleController grapple;
        private readonly CircuitRace circuit;
        private readonly double[] leaveS, straightEndS, shortcutToS;
        private RaceField field;
        private int racerIndex;
        private Stage stage;
        private int active = -1;
        private float turnFrom;
        private bool pressed;
        private int swingLeft, cooldown, retryLeft, observedBreaks;
        private bool retryShortcut;
        // The runner a draft pass is under way past (field index, -1 for none), the side it goes by, and the ticks it keeps
        // going once the boost is over (Phase C-4: dropping the pass as soon as it was out of line ran it back in).
        private int passTarget = -1, passHold;
        private float passSign;
        // Once this far ahead of the runner passed along the road, the bot goes back to its own line.
        private const float PassClearGap = 2f;
        private static readonly int PassHoldTicks = Ticks.FromSeconds(1f);

        public BotTuning Tuning { get; }

        public RaceBot(ChainRushGame game, RunnerMotor runner, GrappleController grapple, CircuitRace circuit, BotTuning tuning)
        {
            this.game = game ?? throw new ArgumentNullException(nameof(game));
            this.runner = runner ?? throw new ArgumentNullException(nameof(runner));
            this.grapple = grapple ?? throw new ArgumentNullException(nameof(grapple));
            this.circuit = circuit ?? throw new ArgumentNullException(nameof(circuit));
            tuning.Validate(); // Reject a zero-initialized struct too.
            Tuning = tuning;
            int count = circuit.Definition.Shortcuts.Count;
            leaveS = new double[count];
            straightEndS = new double[count];
            shortcutToS = new double[count];
            for (int i = 0; i < count; i++)
            {
                TrackDefinition.Shortcut shortcut = circuit.Definition.Shortcuts[i];
                leaveS[i] = shortcut.FromS;
                shortcutToS[i] = shortcut.ToS;
                double along = Mathf.PI * shortcut.Radius * 0.5d + shortcut.Straight;
                straightEndS[i] = shortcut.FromS + along / shortcut.Length * (shortcut.ToS - shortcut.FromS);
            }
        }

        // Bind after the field has its full lineup; a solo bot never binds and sees no other runners.
        public void Observe(RaceField raceField, int index)
        {
            if (raceField == null) throw new ArgumentNullException(nameof(raceField));
            if (index < 0 || index >= raceField.RacerCount) throw new ArgumentException("RaceBot: invalid field index.", nameof(index));
            field = raceField;
            racerIndex = index;
            observedBreaks = field.ContactSwingBreaks(index);
        }

        public void Poll() { }
        public void Clear()
        {
            stage = Stage.OnLoop;
            active = -1;
            turnFrom = 0f;
            pressed = false;
            swingLeft = cooldown = retryLeft = 0;
            retryShortcut = false;
            observedBreaks = 0;
            passTarget = -1;
            passHold = 0;
            passSign = 0f;
        }

        public TickInput Consume()
        {
            // Keep TrackFollower's operation order exactly, including Frame then Project, for all-off bit equality.
            Vector3 position = runner.transform.position;
            TrackFrame frame = game.Track.Frame(position);
            float offset = game.Track.Project(position).D;
            float target = 0f;
            if (Tuning.InsideLine)
            {
                float curve = frame.Curvature;
                if (curve == 0f) curve = game.Track.FrameAt(game.Track.Project(position).S + Tuning.CornerLookAhead).Curvature;
                if (curve != 0f) target = Mathf.Sign(curve) * Tuning.InsideOffset;
            }
            bool crowded = false;
            if (Tuning.ContactResponse && field != null) target = AvoidNearby(position, frame, target, out crowded);
            bool passing = false;
            if (Tuning.DraftPass && field != null) target = PassAhead(position, frame, target, out passing);
            float trackYaw = Mathf.Atan2(frame.Forward.x, frame.Forward.z) * Mathf.Rad2Deg;
            float wanted = trackYaw - Mathf.Clamp((offset - target) * Tuning.OffsetGain, -Tuning.HeadingClamp, Tuning.HeadingClamp);
            float turnLimit = runner.TurnLimit;
            float feedForward = turnLimit > 0f ? runner.ForwardSpeed * frame.Curvature * Mathf.Rad2Deg / turnLimit : 0f;
            float steer = Mathf.Clamp(feedForward + Mathf.DeltaAngle(runner.Heading, wanted) / Tuning.HeadingDivisor, -1f, 1f);
            bool primary = false;
            TrackCoord coord = game.Track.Project(position);
            if (circuit.TryGetNextGap(coord.S, out double startS, out _, out bool hasAnchor))
            {
                if (runner.IsGrounded)
                {
                    double toEdge = startS - coord.S;
                    primary = toEdge > 0d && toEdge <= (hasAnchor ? Tuning.GrappleGapJumpDistance : Tuning.JumpGapJumpDistance);
                }
                else if (hasAnchor && !grapple.IsAttached && coord.H > Tuning.GrappleHeight && coord.S > startS - 10d && coord.S < startS + 20d)
                    primary = true;
            }

            bool press = false, held = false;
            if (field != null)
            {
                int breaks = field.ContactSwingBreaks(racerIndex);
                if (breaks > observedBreaks)
                {
                    // A broken swing is not a finished one: it starts no corner cooldown, whatever the tuning, so the next
                    // hook waits only for the simulation's rehook wait below (Phase C-3, Codex review ① of C-2: Normal and
                    // Hard run without ContactResponse and waited the whole SwingCooldownTicks, 77 ticks at the least).
                    swingLeft = 0;
                    cooldown = 0;
                    if (Tuning.ContactResponse)
                    {
                        retryShortcut = stage == Stage.FirstSwing || stage == Stage.SecondSwing;
                        retryLeft = Tuning.ContactRetryTicks;
                    }
                }
                observedBreaks = breaks;
            }
            // A runner put back on the track ignores its controls until the hold runs out (RunnerMotor.Step), so a press now
            // would only start a swing that never comes and its corner cooldown after it: press nothing, and drop a swing
            // the respawn cut short, so the first hook after the hold is not held back (Phase C-3, Codex review ② of C-2).
            bool waitingRetry = retryLeft > 0;
            if (waitingRetry) retryLeft--;
            if (runner.IsRespawning)
            {
                swingLeft = 0;
                cooldown = 0;
                waitingRetry = true;
                // A shortcut retry a contact left is for the spot the runner fell from: dropped, as a retry with no pole
                // in reach is (ShortcutInput), so it never hooks from wherever the respawn puts it (Codex review of C-3).
                if (retryShortcut) { retryShortcut = false; retryLeft = 0; stage = Stage.OnLoop; active = -1; }
            }
            // A contact-broken swing's wait is the simulation's (RunnerMotor.ContactRehookTicks, user 2026-11-16 0.5 s): no new
            // hook while it runs. Input is read before the step counts the wait down, so a press now hooks once the step
            // takes it to zero: more than one tick left still waits, as a player pressing every tick does (25th tick, not
            // 26th), and a respawn's reset ends the wait at once (Phase C-2 B1, DECISIONS 2026-12-08).
            if (game.Racer.HookCooldownTicks > 1) waitingRetry = true;
            if (Tuning.ShortcutSwing)
                ShortcutInput(position, coord.S, crowded || primary || waitingRetry, ref steer, out held, out press);
            if (Tuning.CornerSwing && stage == Stage.OnLoop && !held)
            {
                if (swingLeft > 0)
                {
                    swingLeft--;
                    // Past the minimum hold, a corner swing that still runs along the road keeps going until the corner
                    // ends (DECISIONS 2026-11-15 "MP2 ④", round 22: fixed-tick swings let go mid-corner). The road's yaw is
                    // recomputed here, not read from trackYaw: keeping trackYaw alive this long changed the steering's float
                    // bits and broke the all-off bit equality with CircuitBot (RaceBotTests, 2026-11-16).
                    if (swingLeft == 0 && Tuning.HoldThroughCorner && game.Racer.SwingTicks > 0 &&
                        game.Racer.SwingTicks < Tuning.CornerHoldLimitTicks && frame.Curvature != 0f &&
                        Mathf.Abs(Mathf.DeltaAngle(runner.Heading, Mathf.Atan2(frame.Forward.x, frame.Forward.z) * Mathf.Rad2Deg)) <= Tuning.CornerReleaseHeading)
                        swingLeft = 1;
                    held = swingLeft > 0 && game.Racer.SwingTicks > 0;
                    if (!held) { swingLeft = 0; cooldown = Tuning.SwingCooldownTicks; }
                }
                else if (cooldown > 0) cooldown--;
                else if (!crowded && !passing && !primary && !waitingRetry && runner.IsGrounded && !grapple.IsAttached &&
                    (!Tuning.InsideLine || frame.Curvature != 0f) && runner.TryFindPole(out _))
                {
                    press = held = true;
                    swingLeft = Tuning.SwingHoldTicks;
                }
                if (held) steer = SwingSteering();
            }
            bool chain = false;
            if (runner.Gauge >= 1f && game.Racer.SlingTicks == 0)
            {
                // The motor calls both a straight launch and the swing booster Slingshot. The flags select contexts.
                if (Tuning.Booster && !grapple.IsAttached &&
                    (game.Racer.SwingTicks > 0 || (runner.IsGrounded && runner.HorizontalSpeed >= runner.RunSpeed * Tuning.BoosterMinSpeedRatio && ClearStraight(coord.S, Tuning.BoosterStraight))))
                    chain = true;
                if (Tuning.Slingshot && ((grapple.IsAttached && !game.Racer.GrappleEmpowered) ||
                    (runner.IsGrounded && !grapple.IsAttached && runner.HorizontalSpeed <= runner.RunSpeed * Tuning.SlingshotMaxSpeedRatio && ClearStraight(coord.S, Tuning.SlingshotStraight))))
                    chain = true;
            }
            return new TickInput(steer, primary, false, held, chain, press);
        }

        private float AvoidNearby(Vector3 position, TrackFrame frame, float target, out bool crowded)
        {
            crowded = false;
            float shift = 0f;
            for (int i = 0; i < field.ObservedRacerCount; i++)
            {
                if (i == racerIndex) continue;
                Vector3 delta = field.ObservedPosition(i) - position;
                // Use current relative closing speed only; no future state or another runner's controls are visible.
                Vector3 relativeVelocity = field.ObservedVelocity(i) - runner.Velocity;
                float distance = delta.magnitude;
                if (distance > Tuning.ContactDistance) continue;
                crowded = true;
                if (Vector3.Dot(delta, relativeVelocity) > 0f) continue;
                float side = Vector3.Dot(delta, frame.Right);
                // An exact tie follows stable field order, never the input visitation order.
                shift += side == 0f ? (i < racerIndex ? Tuning.AvoidOffset : -Tuning.AvoidOffset) : -Mathf.Sign(side) * Tuning.AvoidOffset;
            }
            if (!crowded) return target;
            float half = circuit.Definition.HalfWidthAt(game.Track.Project(position).S);
            float limit = Mathf.Max(0f, half - runner.ContactRadius - Tuning.EdgeMargin);
            return Mathf.Clamp(target + shift, -limit, limit);
        }

        // Passing while drafting (DECISIONS 2026-11-26 "봇 드래프트 추월"): a draft's boost closes on the runner ahead at up to
        // +30 % and, in line, ran into its back and broke its swing (16 bot races: 8 broken swings without drafting, 233 with).
        // So a boosting bot steps out to whichever side of the nearest runner in line ahead has more road, and hooks no corner
        // pole meanwhile, so it does not join that runner's circle round it. A shortcut's hook still goes first: its window is
        // HookWindow (0.6 m) wide and held back it would be missed (review 2026-11-26, Codex). A charging bot keeps in line,
        // since one tick out of Slipstream.HalfWidth loses the charge, unless it is closing on a runner right in front of it.
        // In line is judged as a draft is (Slipstream.IsBehind): on the same road, ahead by S, across and up by the road's D
        // and H, so it bends with a corner; the reach is the ground distance. The other runner's spot is projected on this
        // world's track, which only reads it.
        // A pass once begun is kept past the runner until the bot is PassClearGap ahead of it, it is left a draft's road
        // gap behind, it is respawning, or PassHoldTicks have gone by after the boost (user 2026-12-08, "뒷러너가 드래프트를
        // 받으면 옆으로 비켜 추월하게"): out beside it the runner is no longer in line, and choosing afresh every tick ran the bot
        // back into its line and its back (Diagnose_DraftPasses: 27-44 % of the bots that got out beyond HalfWidth came back
        // in, and few of those then passed). The side stays the one chosen at the start.
        private float PassAhead(Vector3 position, TrackFrame frame, float target, out bool passing)
        {
            passing = false;
            RacerState racer = game.Racer;
            bool boosting = racer.DraftBoostTicks > 0;
            Centerline track = game.Track;
            track.Locate(position, out TrackCoord own, out int road);
            double lap = track.IsLoop ? circuit.Definition.LapLength : 0d;
            if (passTarget >= 0)
            {
                if (KeepPassing(track, own, road, lap, boosting, out float passedD))
                {
                    passing = true;
                    return PassLine(road, own.S, passedD, passSign);
                }
                passTarget = -1;
            }
            if (!boosting && racer.DraftChargeTicks == 0) return target;
            float reach = boosting ? Tuning.PassLookAhead : Tuning.PassCloseDistance;
            int nearest = -1;
            float nearestDistance = float.MaxValue, nearestD = 0f;
            for (int i = 0; i < field.ObservedRacerCount; i++)
            {
                if (i == racerIndex) continue;
                Vector3 other = field.ObservedPosition(i);
                float x = other.x - position.x, z = other.z - position.z;
                float distance = Mathf.Sqrt(x * x + z * z);
                // An exact tie keeps the lower field index, never the input visitation order.
                if (distance > reach || distance >= nearestDistance) continue;
                track.Locate(other, out TrackCoord at, out int otherRoad);
                if (otherRoad != road) continue;
                double gap = at.S - own.S;
                if (lap > 0d) gap -= Math.Floor(gap / lap + 0.5d) * lap;
                if (gap < Slipstream.MinRoadGap || gap > Slipstream.MaxRoadGap) continue;
                if (Mathf.Abs(at.D - own.D) >= Slipstream.HalfWidth || Mathf.Abs(at.H - own.H) > Slipstream.HeightGap) continue;
                // Closing along the road, not by a fall or a jump.
                if (!boosting && Vector3.Dot(field.ObservedVelocity(i) - runner.Velocity, frame.Forward) >= 0f) continue;
                nearest = i;
                nearestDistance = distance;
                nearestD = at.D;
            }
            if (nearest < 0) return target;
            passing = true;
            float limit = PassLimit(road, own.S);
            float aheadD = nearestD;
            float toRight = limit - aheadD, toLeft = limit + aheadD;
            // A runner right on the centreline is passed by stable field order, never the input visitation order.
            float sign = toRight == toLeft ? (nearest < racerIndex ? 1f : -1f) : (toRight > toLeft ? 1f : -1f);
            passTarget = nearest;
            passSign = sign;
            passHold = PassHoldTicks;
            return PassLine(road, own.S, aheadD, sign);
        }

        // Whether the pass under way goes on this tick, and the passed runner's D if so.
        private bool KeepPassing(Centerline track, TrackCoord own, int road, double lap, bool boosting, out float passedD)
        {
            passedD = 0f;
            if (runner.IsRespawning || passTarget >= field.ObservedRacerCount) return false;
            track.Locate(field.ObservedPosition(passTarget), out TrackCoord at, out int otherRoad);
            if (otherRoad != road) return false;
            double gap = at.S - own.S;
            if (lap > 0d) gap -= Math.Floor(gap / lap + 0.5d) * lap;
            if (gap < -PassClearGap || gap > Slipstream.MaxRoadGap) return false;
            if (boosting) passHold = PassHoldTicks;
            else if (--passHold <= 0) return false;
            passedD = at.D;
            return true;
        }

        // On a shortcut D is the shortcut's own and its road is narrower than the main one (Centerline.AddBranch in
        // shortcut order).
        private float PassLimit(int road, double s)
        {
            float half = road >= 0 ? circuit.Definition.Shortcuts[road].HalfWidth : circuit.Definition.HalfWidthAt(s);
            return Mathf.Max(0f, half - runner.ContactRadius - Tuning.EdgeMargin);
        }

        private float PassLine(int road, double s, float passedD, float sign)
        {
            float limit = PassLimit(road, s);
            return Mathf.Clamp(passedD + sign * Tuning.PassOffset, -limit, limit);
        }

        private bool ClearStraight(double s, double ahead)
        {
            if (!game.Track.IsLoop && s + ahead >= game.Track.EndS) return false;
            if (game.Track.TryBoostBetween(s, s + ahead)) return false;
            if (circuit.TryGetNextGap(s, out double gap, out _, out _) && gap - s <= ahead) return false;
            for (double d = 0d; d <= ahead; d += 5d)
                if (game.Track.FrameAt(s + d).Curvature != 0f) return false;
            return true;
        }

        private float SwingSteering()
        {
            if (game.Racer.SwingTicks == 0) return 0f;
            Vector3 toPole = game.Racer.SwingCenter - runner.transform.position;
            float side = Vector3.Dot(toPole, RunDrive.RightOf(runner.Heading)) >= 0f ? 1f : -1f;
            return side * Tuning.SwingSteer;
        }

        private void ShortcutInput(Vector3 position, double s, bool delay, ref float steer, out bool held, out bool press)
        {
            held = press = false;
            if (retryShortcut)
            {
                if (delay) return;
                if (runner.IsGrounded && runner.TryFindPole(out _))
                {
                    press = true;
                    turnFrom = runner.Heading;
                    retryShortcut = false;
                }
                else { retryShortcut = false; stage = Stage.OnLoop; active = -1; }
            }
            else if (stage == Stage.OnLoop && !delay)
            {
                for (int i = 0; i < leaveS.Length; i++)
                    if (s >= leaveS[i] - Tuning.HookWindow && s < leaveS[i])
                    { active = i; stage = Stage.FirstSwing; turnFrom = runner.Heading; press = true; break; }
            }
            else if (stage == Stage.Straight)
            {
                // Recover to OnLoop if delayed or pushed past the shortcut exit, wrapped to a new lap, or back on the main road.
                if (s >= shortcutToS[active] || s < leaveS[active] - Tuning.HookWindow || game.Track.BranchAt(position) != active)
                { stage = Stage.OnLoop; active = -1; }
                else if (!delay && s >= straightEndS[active] - Tuning.HookWindow)
                { stage = Stage.SecondSwing; turnFrom = runner.Heading; press = true; }
            }
            else if (stage == Stage.FirstSwing || stage == Stage.SecondSwing)
            {
                if (pressed && game.Racer.SwingTicks == 0) { stage = Stage.OnLoop; active = -1; }
                else if (game.Racer.SwingTicks == 0 || Mathf.DeltaAngle(turnFrom, runner.Heading) >= Tuning.ShortcutTurn)
                {
                    if (stage == Stage.FirstSwing) stage = Stage.Straight;
                    else { stage = Stage.OnLoop; active = -1; }
                }
            }
            pressed = press;
            held = stage == Stage.FirstSwing || stage == Stage.SecondSwing;
            if (held) steer = SwingSteering();
        }
    }
}
