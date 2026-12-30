using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.ChainRush.Visuals;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace ProtoHarness.Tests.PlayMode
{
    public sealed class ChainRushTests
    {
        // Holds the throttle and nothing else, for the tests that need a running runner but not the keys: running needs
        // the throttle since 2026-10-19, and the default keyboard source reads it as let go when no key is down.
        private sealed class FullThrottleInputSource : IInputSource
        {
            public void Poll() { }
            public TickInput Consume() => new TickInput(0f, false, false);
            public void Clear() { }
        }

        // Scripted edges are consumed once on the next tick, while the throttle stays held like FullThrottleInputSource.
        private sealed class FeedbackInputSource : IInputSource
        {
            private bool primary;
            private bool boost;

            public void PressPrimary() => primary = true;
            public void PressBoost() => boost = true;
            public void Poll() { }
            public TickInput Consume()
            {
                var input = new TickInput(0f, primary, false, chainActionPressed: boost);
                Clear();
                return input;
            }
            public void Clear() { primary = false; boost = false; }
        }

        // Makes a NightUi style inside OnGUI, the only place GUI.skin can be read.
        private sealed class StyleProbe : MonoBehaviour
        {
            public GUIStyle Made;

            private void OnGUI()
            {
                if (Made == null) Made = NightUi.Style(null, 20, Color.red);
            }
        }

        private ChainRushGame game;
        private RunnerMotor player;
        private GrappleController grapple;
        private ChainRushHud hud;
        private ControlFeedback feedback;
        private float previousTimeScale;
        // Disposed by TearDown: the test runner does not run the finally of a test whose nested coroutine threw.
        private TestKeyboard keyboard;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            previousTimeScale = Time.timeScale;
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/ChainRushTestBench.unity", new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Fail("These prototype tests require the Unity Editor.");
            yield break;
#endif
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.TryGetComponent(out ChainRushGame foundGame)) game = foundGame;
                if (root.TryGetComponent(out RunnerMotor foundPlayer)) player = foundPlayer;
                if (root.TryGetComponent(out GrappleController foundGrapple)) grapple = foundGrapple;
                if (root.TryGetComponent(out ChainRushHud foundHud)) hud = foundHud;
            }
            Assert.That(game, Is.Not.Null);
            Assert.That(player, Is.Not.Null);
            Assert.That(grapple, Is.Not.Null);
            Assert.That(hud, Is.Not.Null);
            Assert.That(hud.gameObject, Is.EqualTo(game.gameObject), "The HUD belongs to the game root.");
            feedback = hud.GetComponent<ControlFeedback>();
            Assert.That(feedback, Is.Not.Null);
            Assert.That(feedback.enabled, Is.True);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            keyboard?.Dispose();
            keyboard = null;
            Time.timeScale = previousTimeScale;
            yield return null;
            TestLogs.AssertNoUnexpected();
        }

        [UnityTest]
        public IEnumerator StartRun_Ready_RunsAndMovesForward()
        {
            Assert.That(game.IsReady, Is.True);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ChainRush-ready.png"));
            yield return new WaitForSeconds(0.15f);
            game.SetInputSource(new FullThrottleInputSource());
            game.StartRun();
            float initialZ = player.transform.position.z;
            yield return new WaitForSeconds(0.5f);
            Assert.That(game.IsRunning, Is.True);
            Assert.That(player.transform.position.z, Is.GreaterThan(initialZ + 2f));
            Assert.That(player.IsGrounded, Is.True);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ChainRush-running.png"));
            yield return new WaitForSeconds(0.15f);
        }

        [UnityTest]
        public IEnumerator Grapple_JumpAtGap_AttachesConstrainsAndReleases()
        {
            // Running toward the anchor needs the throttle; jumping in place no longer reaches it (GrappleJumpZ).
            game.SetInputSource(new FullThrottleInputSource());
            game.StartRun();
            MovePlayer(new Vector3(0f, 1f, GrappleJumpZ));
            yield return new WaitForFixedUpdate();
            player.PrimaryAction();
            yield return WaitForAnchorInReach();
            Assert.That(player.IsGrounded, Is.False);
            Assert.That(grapple.TryAttach(), Is.True);
            Assert.That(game.Grapples, Is.EqualTo(1));
            Vector3 displacement = Vector3.down * 50f;
            Vector3 velocity = Vector3.down * 25f;
            grapple.ConstrainMotion(player.transform.position, ref displacement, ref velocity, 0.02f);
            Assert.That(Vector3.Distance(player.transform.position + displacement, grapple.AnchorPosition),
                Is.LessThanOrEqualTo(grapple.RopeLength + 0.001f));
            grapple.Release(true);
            Assert.That(grapple.IsAttached, Is.False);
            Assert.That(player.Velocity.y, Is.GreaterThanOrEqualTo(7f));
        }

        // The mint edges (user 2026-11-22 "보이는 시간을 좀 더 늘리고"): a burst as the booster fires, held while it lasts,
        // gone shortly after it ends.
        [UnityTest]
        public IEnumerator ChainRushHud_BoosterSlotSpent_FlashesHoldsWhileItLastsThenFades()
        {
            var input = new FeedbackInputSource();
            game.SetInputSource(input);
            game.StartRun();
            game.Racer.AddGauge(1f);
            input.PressBoost();
            float deadline = Time.time + 0.5f;
            while (hud.BoostFlash <= 0f && Time.time < deadline) yield return null;
            Assert.That(player.Gauge, Is.EqualTo(0f).Within(0.001f), "The chain action must spend the prepared slot.");
            Assert.That(hud.BoostFlash, Is.GreaterThan(FeedbackLook.BoostEdgeHold), "It fires as a burst.");
            yield return new WaitForSeconds(FeedbackLook.BoostFlashTime + 0.05f);
            Assert.That(feedback.Boosting, Is.True, "The booster outlasts the burst.");
            Assert.That(hud.BoostFlash, Is.EqualTo(FeedbackLook.BoostEdgeHold).Within(0.001f), "Held while the booster lasts.");
            deadline = Time.time + 3f;
            while (feedback.Boosting && Time.time < deadline) yield return null;
            Assert.That(feedback.Boosting, Is.False, "The booster must end within 3 s.");
            Assert.That(hud.BoostFlash, Is.GreaterThan(0f), "It fades out rather than cutting off.");
            yield return new WaitForSeconds(FeedbackLook.BoostEdgeFadeTime + 0.05f);
            Assert.That(hud.BoostFlash, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ChainRushHud_BoostEdge_BurstsThenHoldsThenFades()
        {
            Assert.That(FeedbackLook.BoostEdge(-1f, false, -1f), Is.Zero, "No booster yet.");
            Assert.That(FeedbackLook.BoostEdge(0f, true, -1f), Is.EqualTo(1f));
            float mid = FeedbackLook.BoostEdge(FeedbackLook.BoostFlashTime * 0.25f, true, -1f);
            Assert.That(mid, Is.GreaterThan(FeedbackLook.BoostEdgeHold).And.LessThan(1f));
            Assert.That(FeedbackLook.BoostEdge(1f, true, -1f), Is.EqualTo(FeedbackLook.BoostEdgeHold), "Held while it lasts.");
            Assert.That(FeedbackLook.BoostEdge(1.2f, false, 0f), Is.EqualTo(FeedbackLook.BoostEdgeHold), "Its end starts the fade.");
            Assert.That(FeedbackLook.BoostEdge(1.2f + FeedbackLook.BoostEdgeFadeTime * 0.5f, false, FeedbackLook.BoostEdgeFadeTime * 0.5f),
                Is.EqualTo(FeedbackLook.BoostEdgeHold * 0.5f).Within(1e-4f));
            Assert.That(FeedbackLook.BoostEdge(2f, false, FeedbackLook.BoostEdgeFadeTime), Is.Zero);
            Assert.That(FeedbackLook.BoostEdge(0.1f, false, 0f), Is.EqualTo(FeedbackLook.Fade(0.1f, FeedbackLook.BoostFlashTime)),
                "A booster cut inside its burst still lets the burst run out.");
            yield break;
        }

        // A slot filling is a moment of its own (user 2026-11-22 "슬롯 미미하다"): noticed once, naming the slot it filled.
        [UnityTest]
        public IEnumerator ControlFeedback_GaugeSlotFills_IsNoticedNamingTheSlot()
        {
            game.SetInputSource(new FullThrottleInputSource());
            game.StartRun();
            yield return null;
            Assert.That(player.Gauge, Is.Zero, "The bench starts a run with an empty gauge.");
            Assert.That(feedback.SinceSlotGained(Time.time), Is.LessThan(0f));
            Assert.That(feedback.GainedSlot, Is.EqualTo(-1));
            game.Racer.AddGauge(0.5f);
            yield return null;
            yield return null;
            Assert.That(feedback.SinceSlotGained(Time.time), Is.LessThan(0f), "Half a slot fills none.");
            game.Racer.AddGauge(0.5f);
            yield return null;
            yield return null;
            Assert.That(feedback.SinceSlotGained(Time.time), Is.GreaterThanOrEqualTo(0f));
            Assert.That(feedback.GainedSlot, Is.Zero);
            float firstAt = Time.time - feedback.SinceSlotGained(Time.time);
            yield return null;
            Assert.That(Time.time - feedback.SinceSlotGained(Time.time), Is.EqualTo(firstAt).Within(1e-4f), "Noticed once.");
            game.Racer.AddGauge(1f);
            yield return null;
            yield return null;
            Assert.That(feedback.GainedSlot, Is.EqualTo(1));
        }

        // As a booster starts every wind line shoots out at once, and its tail is layered (user 2026-11-22 "이펙트가 너무 심심하다").
        [UnityTest]
        public IEnumerator SpeedTrails_BoosterStart_ShootsEveryWindLineAndLayersTheTail()
        {
            var input = new FeedbackInputSource();
            game.SetInputSource(input);
            game.StartRun();
            yield return null;
            Assert.That(feedback.WindLinesOn, Is.Zero);
            Assert.That(feedback.LayerTailsEmitting, Is.False);
            game.Racer.AddGauge(1f);
            input.PressBoost();
            float deadline = Time.time + 0.5f;
            while (!feedback.Boosting && Time.time < deadline) yield return null;
            Assert.That(feedback.Boosting, Is.True);
            Assert.That(feedback.WindLinesOn, Is.EqualTo(SpeedTrails.WindLineCount));
            Assert.That(feedback.LayerTailsEmitting, Is.True);
            Assert.That(feedback.TrailEmitting, Is.True);
        }

        // A boost pad (user 2026-10-30): the wind is full the moment the pad's carry jumps up, then only as strong as the
        // pad's speed is above running speed, and gone with it. This scene has no pad, so the carry is set as a pad sets it,
        // and cut as letting go of the throttle cuts it (Slingshot.Cut): at a pad's speed the bench's road ends within a few
        // seconds, before the carry wears off by itself (the Palm Coast pad test follows that in the simulation).
        [UnityTest]
        public IEnumerator ChainRushHud_BoostPad_BlowsWindThatDiesWithItsSpeed()
        {
            var input = new FeedbackInputSource();
            game.SetInputSource(input);
            game.StartRun();
            yield return new WaitForSeconds(0.2f);
            Assert.That(hud.PadWind, Is.Zero, "No wind before a pad.");
            game.Racer.BoostZoneCarrySpeed = player.BoostZoneSpeed;
            yield return null;
            yield return null;
            Assert.That(hud.PadWind, Is.GreaterThan(0.9f), "Full at the pad.");
            yield return new WaitForSeconds(1.5f);
            Assert.That(hud.PadWind, Is.GreaterThan(0f).And.LessThan(0.5f), "It wears off with the pad's speed.");
            Assert.That(game.IsRunning, Is.True, "precondition: the run is still on.");
            game.Racer.BoostZoneCarrySpeed = 0f;
            yield return null;
            Assert.That(hud.PadWind, Is.Zero, "Gone with the pad's speed.");
        }

        [UnityTest]
        public IEnumerator ChainRushHud_GrappleAttached_ShowsHookFlash()
        {
            var input = new FeedbackInputSource();
            game.SetInputSource(input);
            game.StartRun();
            MovePlayer(new Vector3(0f, 1f, GrappleJumpZ));
            yield return new WaitForFixedUpdate();
            input.PressPrimary();
            yield return WaitForAnchorInReach();
            Assert.That(player.IsGrounded, Is.False);
            input.PressPrimary();
            float deadline = Time.time + 0.5f;
            while (hud.HookFlash <= 0f && Time.time < deadline) yield return null;
            Assert.That(grapple.IsAttached, Is.True);
            Assert.That(hud.HookFlash, Is.GreaterThan(0f));
        }

        // The bench has no corner poles. Build the same R30 road as its Shift/Ctrl test here, without device events.
        [UnityTest]
        public IEnumerator ControlFeedback_PoleWithinReach_ShowsReadyRingAndHidesWhenPaused()
        {
            var built = new List<Object>();
            try
            {
                var line = new Centerline(new Vector3(300f, 0f, 0f), 0f);
                line.AppendStraight(30f);
                line.AppendArc(30f, 90f);
                line.AppendStraight(40f);
                TestRoad.Build(line, -5d, line.EndS, 6f, true, built);
                game.SetTrack(line);
                game.SetInputSource(new FullThrottleInputSource());
                game.StartRun();
                MovePlayer(line.FrameAt(16d).TransformPoint(new Vector3(0f, 1.2f, 0f)));
                player.FaceTrack();
                Physics.SyncTransforms();
                Assert.That(player.TryFindPole(out _), Is.True, "The R30 road must offer its corner pole here.");
                float deadline = Time.time + 0.5f;
                while (!feedback.PoleReadyShown && Time.time < deadline) yield return null;
                Assert.That(grapple.HasPoleCandidate, Is.True);
                Assert.That(feedback.PoleReadyShown, Is.True);
                game.TogglePause();
                yield return null;
                Assert.That(feedback.PoleReadyShown, Is.False);
                Assert.That(feedback.TrailEmitting, Is.False);
            }
            finally
            {
                if (game.IsPaused) game.TogglePause();
                for (int i = 0; i < built.Count; i++) if (built[i] != null) Object.Destroy(built[i]);
            }
        }

        // A second miss while the first still counts (JustMissed lasts 0.75 s and nothing stops another press) shakes
        // again (Codex review 2026-10-29).
        [UnityTest]
        public IEnumerator ChainRushHud_SecondMissWhileTheFirstStillCounts_ShakesAgain()
        {
            game.SetInputSource(new FullThrottleInputSource());
            game.StartRun();
            MovePlayer(new Vector3(50f, 5f, 12f));
            yield return new WaitForFixedUpdate();
            Assert.That(grapple.TryAttach(), Is.False);
            yield return null;
            Assert.That(hud.MissShake, Is.GreaterThan(0f));
            yield return new WaitForSeconds(FeedbackLook.MissShakeTime + 0.05f);
            Assert.That(hud.MissShake, Is.Zero);
            Assert.That(grapple.JustMissed, Is.True, "precondition: the first miss still counts.");
            Assert.That(player.IsGrounded, Is.False, "precondition: still in the air.");
            Assert.That(grapple.TryAttach(), Is.False);
            yield return null;
            Assert.That(hud.MissShake, Is.GreaterThan(0f));
        }

        // A booster spent while another still runs (the slingshot pulling as the grapple it led into is empowered with a
        // second slot) shows again: each spend is its own moment (Codex review 2026-10-29).
        [UnityTest]
        public IEnumerator ChainRushHud_GrappleEmpoweredWhileTheSlingshotPulls_FlashesAgain()
        {
            var input = new FeedbackInputSource();
            game.SetInputSource(input);
            game.StartRun();
            MovePlayer(new Vector3(0f, 1f, GrappleJumpZ));
            yield return new WaitForFixedUpdate();
            input.PressPrimary();
            yield return WaitForAnchorInReach();
            game.Racer.AddGauge(2f);
            input.PressBoost();
            float deadline = Time.time + 0.5f;
            while (!player.IsSlingPulling && Time.time < deadline) yield return null;
            Assert.That(player.IsSlingPulling, Is.True, "precondition: the slingshot fired in the air.");
            yield return null;
            Assert.That(feedback.SinceBoost(Time.time), Is.GreaterThanOrEqualTo(0f));
            float firstAt = Time.time - feedback.SinceBoost(Time.time);
            Assert.That(grapple.TryAttach(), Is.True);
            input.PressBoost();
            deadline = Time.time + 0.5f;
            while (!game.Racer.GrappleEmpowered && Time.time < deadline) yield return new WaitForFixedUpdate();
            Assert.That(game.Racer.GrappleEmpowered, Is.True, "precondition: the second slot empowered the grapple.");
            Assert.That(player.IsSlingPulling, Is.True, "precondition: the slingshot was still pulling.");
            yield return null;
            float secondAt = Time.time - feedback.SinceBoost(Time.time);
            Assert.That(secondAt, Is.GreaterThan(firstAt), "The second spend must start the booster effect again.");
            Assert.That(hud.BoostFlash, Is.GreaterThan(0f));
            Assert.That(player.Gauge, Is.EqualTo(0f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator Grapple_NoAnchorInRange_DoesNotAttach()
        {
            game.StartRun();
            MovePlayer(new Vector3(50f, 5f, 12f));
            yield return new WaitForFixedUpdate();
            Assert.That(grapple.TryAttach(), Is.False);
            Assert.That(grapple.IsAttached, Is.False);
        }

        [UnityTest]
        public IEnumerator Grapple_SecondPressInTheSameAir_IsRefusedWithoutAMissUntilLanding()
        {
            game.SetInputSource(new FullThrottleInputSource());
            game.StartRun();
            MovePlayer(new Vector3(0f, 1f, GrappleJumpZ));
            yield return new WaitForFixedUpdate();
            player.PrimaryAction();
            yield return WaitForAnchorInReach();
            Assert.That(grapple.TryAttach(), Is.True);
            grapple.Release(false);
            Assert.That(player.IsGrounded, Is.False);
            Assert.That(grapple.TryAttach(), Is.False, "The anchor is still in range, but this time in the air already had its grapple.");
            Assert.That(grapple.JustMissed, Is.False);
            Assert.That(game.Grapples, Is.EqualTo(1));
            yield return null;
            Assert.That(grapple.Candidate, Is.Null);
            // Put the runner back over solid road at rest, so the jump's leftover climb does not keep it in the air.
            MovePlayer(new Vector3(0f, 1f, 10f));
            game.Racer.Velocity = Vector3.zero;
            float deadline = Time.time + 1f;
            while (!player.IsGrounded && Time.time < deadline) yield return new WaitForFixedUpdate();
            Assert.That(player.IsGrounded, Is.True,
                $"Never landed: position {player.transform.position}, velocity {game.Racer.Velocity}.");
            Assert.That(game.Racer.AirGrappleUsed, Is.False);
        }

        // Device: depends on virtual keyboard event delivery, which failed repeatedly in the editor (docs/DECISIONS.md 2026-10-04)
        // until TestKeyboard (2026-12-30). Still excluded from the merge gate run; run it with the Device menu.
        // KartRider-style keys with no mouse (2026-10-18): arrows steer, left Alt jumps and grapples, letting go of it releases.
        // The up arrow is the throttle (2026-10-19): held through every step that needs the runner moving.
        [UnityTest]
        [Category("Device")]
        public IEnumerator Input_ArrowKeys_StartsSteersJumpsGrapplesAndRestarts()
        {
            keyboard = new TestKeyboard();
            // Enter counts down 3, 2, 1, then the run starts.
            keyboard.Hold(Key.Enter);
            yield return new WaitForSeconds(0.15f);
            keyboard.AssertHeld();
            Assert.That(game.IsCountingDown, Is.True);
            keyboard.Hold();
            yield return WaitOutCountdown();
            Assert.That(game.IsRunning, Is.True);
            float startZ = player.transform.position.z;
            yield return new WaitForSeconds(0.3f);
            Assert.That(player.transform.position.z - startZ, Is.LessThan(0.1f), "Without the up arrow the runner stays on the start line.");
            // The bench runs circuit physics (2026-10-19): the turn rate is held to speed / 22 m, so a runner at rest
            // barely turns. Get up to speed on the up arrow first.
            keyboard.Hold(Key.UpArrow);
            yield return new WaitForSeconds(0.7f);
            keyboard.AssertHeld();
            Assert.That(player.transform.position.z - startZ, Is.GreaterThan(2f), "The up arrow is the throttle.");
            // Free steering (2026-10-05, T2a): the left and right arrows turn the facing.
            keyboard.Hold(Key.UpArrow, Key.LeftArrow);
            yield return new WaitForSeconds(0.3f);
            keyboard.AssertHeld();
            float leftHeading = player.Heading;
            Assert.That(leftHeading, Is.LessThan(-10f));
            keyboard.Hold(Key.UpArrow, Key.RightArrow);
            yield return new WaitForSeconds(0.4f);
            keyboard.AssertHeld();
            Assert.That(player.Heading, Is.GreaterThan(leftHeading + 10f));
            keyboard.Hold(Key.UpArrow);
            MovePlayer(new Vector3(0f, 1f, GrappleJumpZ));
            player.FaceTrack();
            yield return new WaitForFixedUpdate();
            keyboard.Hold(Key.UpArrow, Key.LeftAlt);
            yield return new WaitForSeconds(0.15f);
            keyboard.AssertHeld();
            Assert.That(player.IsGrounded, Is.False);
            keyboard.Hold(Key.UpArrow);
            // Left Alt again once the anchor is in reach (about 9 m since 2026-10-19, see GrappleJumpZ).
            yield return WaitForAnchorInReach();
            keyboard.Hold(Key.UpArrow, Key.LeftAlt);
            yield return new WaitForSeconds(0.1f);
            keyboard.AssertHeld();
            Assert.That(grapple.IsAttached, Is.True);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ChainRush-grapple.png"));
            yield return new WaitForSeconds(0.05f);
            keyboard.Hold(Key.UpArrow);
            yield return new WaitForSeconds(0.05f);
            keyboard.AssertHeld();
            Assert.That(grapple.IsAttached, Is.False);
            // R no longer restarts (user 2026-10-20): the run goes on.
            int tickBeforeR = game.Tick;
            keyboard.Hold(Key.UpArrow, Key.R);
            yield return new WaitForSeconds(0.15f);
            keyboard.AssertHeld();
            Assert.That(game.IsRunning, Is.True, "R must not restart the run.");
            Assert.That(game.Tick, Is.GreaterThan(tickBeforeR));
            Assert.That(game.Grapples, Is.GreaterThan(0));
            // ESC opens the pause menu; ↓ then Enter picks 재시작, which puts the runner back on the start line and
            // counts down again.
            keyboard.Hold(Key.Escape);
            yield return new WaitForSeconds(0.05f);
            keyboard.AssertHeld();
            Assert.That(game.IsPaused, Is.True);
            keyboard.Hold(Key.DownArrow);
            yield return new WaitForSeconds(0.05f);
            keyboard.AssertHeld();
            keyboard.Hold(Key.Enter);
            yield return new WaitForSeconds(0.05f);
            keyboard.AssertHeld();
            Assert.That(game.IsCountingDown, Is.True);
            Assert.That(game.Grapples, Is.Zero);
            Assert.That(player.transform.position.z, Is.LessThan(7f));
            keyboard.Hold();
            yield return WaitOutCountdown();
            Assert.That(game.IsRunning, Is.True);
        }

        // Device: left Shift pressed with a corner pole in reach hooks it, the right arrow held with it shortens the rope of a right-hand
        // corner, letting go of Shift ends the swing; left Ctrl spends a slot (NEXT_REQUESTS.md R4b). On an R30 test road
        // beside the bench course (as ChainRushCornerSwingTests): straight 30 m, then the arc, its pole in reach from s = 10.1.
        [UnityTest]
        [Category("Device")]
        public IEnumerator Input_ShiftAndCtrl_SwingsOnThePoleAndFiresChainAction()
        {
            keyboard = new TestKeyboard();
            var built = new List<Object>();
            try
            {
                var line = new Centerline(new Vector3(300f, 0f, 0f), 0f);
                line.AppendStraight(30f);
                line.AppendArc(30f, 90f);
                line.AppendStraight(40f);
                TestRoad.Build(line, -5d, line.EndS, 6f, true, built);
                game.SetTrack(line);
                keyboard.Hold(Key.Enter);
                yield return new WaitForSeconds(0.15f);
                keyboard.AssertHeld();
                keyboard.Hold();
                yield return WaitOutCountdown();
                Assert.That(game.IsRunning, Is.True);
                // The up arrow is the throttle (2026-10-19): held while the runner has to get to the pole.
                keyboard.Hold(Key.UpArrow);
                player.ShiftOrigin(line.FrameAt(5d).TransformPoint(new Vector3(0f, 1.2f, 0f)) - player.transform.position);
                Physics.SyncTransforms();
                float deadline = Time.time + 4f;
                while (game.IsRunning && line.Project(player.transform.position).S < 16d && Time.time < deadline) yield return new WaitForFixedUpdate();
                Assert.That(line.Project(player.transform.position).S, Is.GreaterThanOrEqualTo(16d), "The runner never reached the hook point on the test road.");
                Assert.That(player.TryFindPole(out _), Is.True, "precondition: the pole is in reach here.");
                keyboard.Hold(Key.UpArrow, Key.LeftShift);
                yield return new WaitForSeconds(0.1f);
                keyboard.AssertHeld();
                Assert.That(player.IsSwinging, Is.True, "Pressing left Shift with a pole in reach must hook it.");
                keyboard.Hold(Key.UpArrow, Key.LeftShift, Key.RightArrow);
                yield return new WaitForSeconds(0.2f);
                keyboard.AssertHeld();
                Assert.That(player.IsSwinging, Is.True, "The swing lasts while left Shift is held.");
                Assert.That(game.Racer.SwingRadius, Is.LessThan(game.Racer.SwingHookRadius - 0.5f), "The right arrow is the key toward the pole of a right-hand corner: it shortens the rope.");
                keyboard.Hold(Key.UpArrow);
                yield return new WaitForSeconds(0.1f);
                keyboard.AssertHeld();
                Assert.That(player.IsSwinging, Is.False, "Letting go of left Shift ends the swing.");
                game.Racer.AddGauge(1f);
                float before = game.Racer.Gauge;
                keyboard.Hold(Key.UpArrow, Key.LeftCtrl);
                yield return new WaitForSeconds(0.1f);
                keyboard.AssertHeld();
                Assert.That(game.Racer.Gauge, Is.EqualTo(before - 1f).Within(0.05f), "Left Ctrl must spend one slot.");
                keyboard.Hold();
            }
            finally
            {
                for (int i = 0; i < built.Count; i++) if (built[i] != null) Object.Destroy(built[i]);
            }
        }

        // Device: with ManualStart off (a network race), Enter and R neither start nor restart a run.
        [UnityTest]
        [Category("Device")]
        public IEnumerator Input_ManualStartOff_EnterAndRDoNothing()
        {
            keyboard = new TestKeyboard();
            game.ManualStart = false;
            try
            {
                keyboard.Hold(Key.Enter);
                yield return new WaitForSeconds(0.15f);
                keyboard.AssertHeld();
                keyboard.Hold();
                yield return new WaitForSeconds(0.05f);
                Assert.That(game.IsReady, Is.True, "Enter must not start a run while ManualStart is off.");
                keyboard.Hold(Key.R);
                yield return new WaitForSeconds(0.15f);
                keyboard.AssertHeld();
                keyboard.Hold();
                Assert.That(game.IsReady, Is.True, "R must not start a run while ManualStart is off.");

                game.StartRun();
                yield return new WaitForSeconds(0.3f);
                int tick = game.Tick;
                Assert.That(tick, Is.GreaterThan(0));
                keyboard.AssertHeld();
                keyboard.Hold(Key.R);
                yield return new WaitForSeconds(0.15f);
                keyboard.AssertHeld();
                keyboard.Hold();
                Assert.That(game.IsRunning, Is.True, "R must not restart a run while ManualStart is off.");
                Assert.That(game.Tick, Is.GreaterThan(tick), "The run must go on, not start over.");
            }
            finally
            {
                game.ManualStart = true;
            }
        }

        // Without the Game view's focus the input package drops keys. The tests' keyboard reaches the game all the same, also when
        // the focus goes while it is there, and leaves the package's settings as they were.
        [UnityTest]
        public IEnumerator TestKeyboard_WithoutTheFocus_StillReachesTheGame()
        {
            InputSettings settings = InputSystem.settings;
            var before = (settings.backgroundBehavior, settings.editorInputBehaviorInPlayMode);
            try
            {
                SignalFocus(false);
                Keyboard plain = InputSystem.AddDevice<Keyboard>();
                bool enabled = plain.enabled;
                InputSystem.RemoveDevice(plain);
                Assert.That(enabled, Is.False, "Premise: without the focus the package disables a new keyboard.");
                keyboard = new TestKeyboard();
                keyboard.Hold(Key.Enter);
                yield return null;
                yield return null;
                keyboard.AssertHeld();
                Assert.That(game.IsCountingDown, Is.True, "Enter counts down.");
                SignalFocus(true);
                SignalFocus(false);
                keyboard.Hold(Key.UpArrow);
                yield return null;
                yield return null;
                keyboard.AssertHeld();
                keyboard.Dispose();
                keyboard = null;
                Assert.That((settings.backgroundBehavior, settings.editorInputBehaviorInPlayMode), Is.EqualTo(before));
            }
            finally
            {
                // The focus as it is now: the user may have moved between windows meanwhile.
                SignalFocus(Application.isFocused);
            }
        }

        // As Unity itself tells that the Game view got or lost the focus (Application.focusChanged): a test cannot move the real one
        // while the editor is behind another window.
        private static void SignalFocus(bool focused)
        {
            MethodInfo signal = typeof(Application).GetMethod("InvokeFocusChanged", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(signal, Is.Not.Null, "Premise: this Unity version has Application.InvokeFocusChanged.");
            signal.Invoke(null, new object[] { focused });
        }

        // The countdown before a run: 3, 2, 1 (game time), then one CountdownFinished and the run starts at tick 0.
        [UnityTest]
        public IEnumerator StartCountdown_CountsThreeTwoOne_ThenStartsTheRunOnce()
        {
            Assert.That(game.ManualStart, Is.True, "Enter and R start runs unless something turns that off.");
            int finished = 0;
            int tickAtFinish = -1;
            System.Action onFinished = () => { finished++; tickAtFinish = game.Tick; };
            game.CountdownFinished += onFinished;
            try
            {
                float startedAt = Time.time;
                game.StartCountdown();
                Assert.That(game.IsCountingDown, Is.True);
                Assert.That(game.IsRunning, Is.False);
                Assert.That(game.CountdownNumber, Is.EqualTo(3));
                Assert.That(game.CountdownNumberAge, Is.Zero, "A new number has only just appeared.");
                var seen = new System.Collections.Generic.List<int> { game.CountdownNumber };
                float deadline = Time.realtimeSinceStartup + ChainRushGame.CountdownSeconds + 2f;
                while (game.IsCountingDown && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    int number = game.CountdownNumber;
                    if (number > 0 && number != seen[seen.Count - 1]) seen.Add(number);
                    Assert.That(game.Tick, Is.Zero, "No tick may run during the countdown.");
                    Assert.That(game.CountdownNumberAge, Is.InRange(0f, 1f), "Each number is up for one second.");
                }
                Assert.That(game.IsRunning, Is.True, "The run must start when the countdown ends.");
                Assert.That(seen, Is.EqualTo(new[] { 3, 2, 1 }));
                Assert.That(Time.time - startedAt, Is.GreaterThanOrEqualTo(ChainRushGame.CountdownSeconds - 0.05f));
                Assert.That(finished, Is.EqualTo(1));
                Assert.That(tickAtFinish, Is.Zero, "CountdownFinished comes before the run's first tick.");
                Assert.That(game.CountdownNumber, Is.Zero);
                yield return new WaitForSeconds(0.3f);
                Assert.That(finished, Is.EqualTo(1));
                Assert.That(game.Tick, Is.GreaterThan(0));
            }
            finally
            {
                game.CountdownFinished -= onFinished;
            }
        }

        // The countdown a network race shows: its caller says what is left. By itself it neither moves nor starts the run, and
        // whatever starts a run afterwards works as it always does.
        [UnityTest]
        public IEnumerator ShowCountdown_ShowsWhatItIsTold_AndStartsNothingByItself()
        {
            int finished = 0;
            System.Action onFinished = () => finished++;
            game.CountdownFinished += onFinished;
            try
            {
                game.StartRun();
                yield return new WaitForSeconds(0.2f);
                Assert.That(game.Tick, Is.GreaterThan(0), "precondition: a run is going.");

                game.ShowCountdown(2.5f);
                Assert.That((game.IsCountingDown, game.IsRunning, game.Tick), Is.EqualTo((true, false, 0)), "The first call puts the runner on the start line.");
                Assert.That(game.CountdownNumber, Is.EqualTo(3));
                Assert.That(game.CountdownNumberAge, Is.EqualTo(0.5f).Within(1e-5f));
                Vector3 moved = player.transform.position + Vector3.up;
                player.transform.position = moved;
                game.ShowCountdown(1.25f);
                Assert.That(game.CountdownNumber, Is.EqualTo(2));
                Assert.That(player.transform.position, Is.EqualTo(moved), "Only the first call resets the run.");
                game.ShowCountdown(0.05f);
                yield return new WaitForSeconds(0.3f);
                Assert.That((game.IsCountingDown, game.CountdownNumber, game.Tick, finished), Is.EqualTo((true, 1, 0, 0)), "The time is up, but the caller has not started the run.");

                foreach (float wrong in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                    Assert.Throws<System.ArgumentOutOfRangeException>(() => game.ShowCountdown(wrong), $"{wrong} s");
                Assert.That((game.IsCountingDown, game.CountdownNumber), Is.EqualTo((true, 1)), "A refused call changes nothing.");

                game.StartRun();
                Assert.That((game.IsRunning, game.Tick, game.CountdownNumber), Is.EqualTo((true, 0, 0)));
                yield return new WaitForSeconds(0.2f);
                Assert.That(game.Tick, Is.GreaterThan(0), "The run goes on by itself.");
                Assert.That(finished, Is.Zero, "CountdownFinished is StartCountdown's.");

                // The countdown that runs by itself is not held by one that was shown before it.
                game.ShowCountdown(3f);
                game.StartCountdown();
                float deadline = Time.realtimeSinceStartup + ChainRushGame.CountdownSeconds + 2f;
                while (game.IsCountingDown && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That((game.IsRunning, finished), Is.EqualTo((true, 1)));
            }
            finally
            {
                game.CountdownFinished -= onFinished;
            }
        }

        // Each cue comes in large, shrinks to its resting size and goes by shrinking away when its time is up.
        [UnityTest]
        public IEnumerator ChainRushHud_Cue_ShrinksToItsSizeThenAway()
        {
            Assert.That(FeedbackLook.CueScale(0f, 1f), Is.EqualTo(FeedbackLook.CueStartScale));
            float half = FeedbackLook.CueScale(FeedbackLook.CueShrinkTime * 0.5f, 1f);
            Assert.That(half, Is.GreaterThan(1f).And.LessThan(FeedbackLook.CueStartScale));
            Assert.That(half - 1f, Is.LessThan((FeedbackLook.CueStartScale - 1f) * 0.5f), "It slows as it nears its size.");
            Assert.That(FeedbackLook.CueScale(FeedbackLook.CueShrinkTime, 1f), Is.EqualTo(1f));
            Assert.That(FeedbackLook.CueScale(1f - FeedbackLook.CueExitTime, 1f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(FeedbackLook.CueScale(1f - FeedbackLook.CueExitTime * 0.5f, 1f), Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(FeedbackLook.CueScale(1f, 1f), Is.Zero);
            yield break;
        }

        // A label under the mouse draws its hover state, which the skin leaves white (the countdown's mint turned white,
        // user 2026-11-06): a style keeps its colour there.
        [UnityTest]
        public IEnumerator NightUi_Style_KeepsItsColourUnderTheMouse()
        {
            var probe = new GameObject("Style probe").AddComponent<StyleProbe>();
            float deadline = Time.realtimeSinceStartup + 2f;
            while (probe.Made == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(probe.Made, Is.Not.Null, "OnGUI never ran.");
            Assert.That(probe.Made.normal.textColor, Is.EqualTo(Color.red));
            Assert.That(probe.Made.hover.textColor, Is.EqualTo(Color.red));
        }

        // The HUD shows km/h, a whole number; the simulation's speeds stay in m/s.
        [UnityTest]
        public IEnumerator ChainRushHud_Speed_IsShownInKmh()
        {
            Assert.That(FeedbackLook.Kmh(20f), Is.EqualTo(72f).Within(1e-3f));
            Assert.That(FeedbackLook.Kmh(55f), Is.EqualTo(198f).Within(1e-3f));
            Assert.That(player.HorizontalSpeed, Is.Zero, "The runner stands still before a run.");
            Assert.That(hud.SpeedText, Is.EqualTo("0"));
            yield break;
        }

        // The bench's straight course has no circuit (docs/PROPOSAL_UI_MINIMAP.md): its caption says it is the test bench,
        // not a track, and it has no minimap, so Tab has nothing to move.
        [UnityTest]
        public IEnumerator ChainRushHud_TestBench_SaysSoAndHasNoMinimap()
        {
            Assert.That(game.IsCircuit, Is.False);
            Assert.That(hud.RaceCaption, Is.EqualTo("TEST BENCH"));
            game.SetInputSource(new FullThrottleInputSource());
            game.StartRun();
            yield return null;
            yield return null;
            Assert.That(game.IsRunning, Is.True);
            Assert.That(hud.ShowsMinimap, Is.False);
            Assert.That(hud.MinimapShown, Is.False);
            Assert.Throws<System.InvalidOperationException>(() => hud.ToggleMinimapSide());
        }

        // A run a countdown starts begins exactly as one started at once, wherever the runner was before: on the start line,
        // facing the track. Counting down again starts the count over.
        [UnityTest]
        public IEnumerator StartCountdown_TheRunBeginsAsOneStartedAtOnce_AndAgainStartsTheCountOver()
        {
            game.StartRun();
            Vector3 atOnce = player.transform.position;
            float headingAtOnce = player.Heading;
            yield return new WaitForSeconds(0.3f);
            MovePlayer(new Vector3(3f, 1f, 30f));
            game.StartCountdown();
            Assert.That(player.transform.position, Is.EqualTo(atOnce), "The runner waits on the start line.");
            yield return new WaitForSeconds(1.5f);
            Assert.That(game.CountdownNumber, Is.EqualTo(2).Or.EqualTo(1));
            game.StartCountdown();
            Assert.That(game.CountdownNumber, Is.EqualTo(3), "Counting down again starts from 3.");
            Vector3 atStart = default;
            float headingAtStart = float.NaN;
            System.Action onFinished = () => { atStart = player.transform.position; headingAtStart = player.Heading; };
            game.CountdownFinished += onFinished;
            try
            {
                yield return WaitOutCountdown();
                Assert.That(game.IsRunning, Is.True);
                Assert.That(BitsOf(atStart), Is.EqualTo(BitsOf(atOnce)), "The run must begin where one started at once begins.");
                Assert.That(System.BitConverter.SingleToInt32Bits(headingAtStart), Is.EqualTo(System.BitConverter.SingleToInt32Bits(headingAtOnce)));
            }
            finally
            {
                game.CountdownFinished -= onFinished;
            }
        }

        private static (int, int, int) BitsOf(Vector3 v) =>
            (System.BitConverter.SingleToInt32Bits(v.x), System.BitConverter.SingleToInt32Bits(v.y), System.BitConverter.SingleToInt32Bits(v.z));

        // Until the countdown is over (with a second to spare; a countdown that never ends fails the caller's next check).
        private IEnumerator WaitOutCountdown()
        {
            float deadline = Time.realtimeSinceStartup + ChainRushGame.CountdownSeconds + 1f;
            while (game.IsCountingDown && Time.realtimeSinceStartup < deadline) yield return null;
        }

        [UnityTest]
        public IEnumerator Pause_Running_FreezesMotionAndTimer()
        {
            game.SetInputSource(new FullThrottleInputSource());
            game.StartRun();
            yield return new WaitForSeconds(0.2f);
            game.TogglePause();
            Vector3 position = player.transform.position;
            float elapsed = game.Elapsed;
            yield return new WaitForSeconds(0.3f);
            Assert.That(player.transform.position, Is.EqualTo(position));
            Assert.That(game.Elapsed, Is.EqualTo(elapsed));
            game.TogglePause();
            yield return new WaitForSeconds(0.2f);
            Assert.That(player.transform.position.z, Is.GreaterThan(position.z));
        }

        // The bench deck ends at z 48 and its anchor hangs at z 56, 10 m up. Since 2026-10-19 an anchor is in reach only
        // within its height over the track less standing height (GrappleController.minHangHeight): about 9 m, where it was
        // 20 m. A jump from rest 1 m before the edge brings it in reach in the air.
        private const float GrappleJumpZ = 47f;

        // Waits (up to 1 s) for the grapple to offer an anchor, then the test presses. Pressing earlier would be a miss.
        private IEnumerator WaitForAnchorInReach()
        {
            float deadline = Time.time + 1f;
            while (grapple.Candidate == null && Time.time < deadline) yield return new WaitForFixedUpdate();
            Assert.That(grapple.Candidate, Is.Not.Null, $"No anchor came within the rope's reach: runner at {player.transform.position}.");
        }

        private void MovePlayer(Vector3 position)
        {
            CharacterController controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = position;
            controller.enabled = true;
            controller.Move(Vector3.down * 0.2f);
        }
    }
}
