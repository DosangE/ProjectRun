using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.Net.Client;
using ProtoHarness.Net.Protocol;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProtoHarness.Tests.PlayMode
{
    // The parts of the two-racer race that need neither a scene nor a connection (DESIGN.md P3 C1): drawing another racer
    // from late positions, the client's clock (RaceClock), the position, time and go messages, and the input log file the
    // player processes read.
    [Category("Net")]
    public sealed class NetRemoteTests
    {
        private const float TicksPerSecond = 50f;

        // ---- drawing another racer ----------------------------------------------------------------

        [Test]
        public void Remote_DrawsBetweenPositions_ThreeTicksBehindTheNewest()
        {
            var remote = new RemoteInterpolator(delayTicks: 4f, maxLagTicks: 25f);
            Assert.That(remote.TryEvaluate(out _), Is.False, "Nothing to draw before a position arrives.");
            for (int tick = 1; tick <= 10; tick++) remote.Add(tick, new Vector3(tick * 2f, 0f, 0f));

            remote.Advance(0f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(6f), "The clock starts the delay behind the newest position.");
            Assert.That(remote.TryEvaluate(out Vector3 p), Is.True);
            Assert.That(p.x, Is.EqualTo(12f).Within(1e-4f));

            // A new position lets the clock run on at the tick rate, and it interpolates between the two around it.
            remote.Add(11, new Vector3(22f, 0f, 0f));
            remote.Advance(0.01f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(6.5f).Within(1e-4f));
            Assert.That(remote.TryEvaluate(out p), Is.True);
            Assert.That(p.x, Is.EqualTo(13f).Within(1e-4f), "Half way between tick 6 (x 12) and tick 7 (x 14).");
        }

        [Test]
        public void Remote_WhenNothingNewArrives_WaitsOnTheLastPositionInsteadOfRunningOn()
        {
            var remote = new RemoteInterpolator(delayTicks: 4f, maxLagTicks: 25f);
            for (int tick = 1; tick <= 10; tick++) remote.Add(tick, new Vector3(tick, 0f, 0f));
            remote.Advance(0f, TicksPerSecond);
            // Two seconds pass and no message comes: the clock must stop at the newest position minus the delay, not extrapolate.
            for (int i = 0; i < 100; i++) remote.Advance(0.02f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(6f));
            Assert.That(remote.TryEvaluate(out Vector3 p), Is.True);
            Assert.That(p.x, Is.EqualTo(6f).Within(1e-4f));
        }

        [Test]
        public void Remote_AfterALongSilence_CatchesUpInOneStepToTheLongestLag()
        {
            var remote = new RemoteInterpolator(delayTicks: 4f, maxLagTicks: 25f);
            for (int tick = 1; tick <= 10; tick++) remote.Add(tick, new Vector3(tick, 0f, 0f));
            remote.Advance(0f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(6f));

            // The next message is for tick 100: the clock cannot lag more than 25 ticks behind it.
            remote.Add(100, new Vector3(100f, 0f, 0f));
            remote.Advance(0.02f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(75f), "Pulled up to newest - maxLag.");
            Assert.That(remote.TryEvaluate(out Vector3 p), Is.True);
            Assert.That(p.x, Is.InRange(10f, 100f));
        }

        // The channel is unreliable: a late or repeated position is ordinary. It is dropped, and drawing goes on as if it had
        // never come.
        [Test]
        public void Remote_DropsPositionsThatComeLateOrTwice_AndRefusesBadSettings()
        {
            var remote = new RemoteInterpolator(delayTicks: 4f, maxLagTicks: 25f);
            Assert.That(remote.Add(5, new Vector3(5f, 0f, 0f)), Is.True);
            Assert.That(remote.Add(5, new Vector3(-1f, 0f, 0f)), Is.False, "The same tick twice.");
            Assert.That(remote.Add(4, new Vector3(-1f, 0f, 0f)), Is.False, "An older tick.");
            Assert.That((remote.Count, remote.NewestTick), Is.EqualTo((1, 5)));
            Assert.That(remote.Add(9, new Vector3(9f, 0f, 0f)), Is.True, "Ticks 6 to 8 were lost.");
            Assert.That(remote.Add(7, new Vector3(-1f, 0f, 0f)), Is.False, "One of the missing ticks, too late.");
            Assert.That(remote.Add(11, new Vector3(11f, 0f, 0f)), Is.True);
            remote.Advance(0f, TicksPerSecond);
            Assert.That(remote.DisplayTick, Is.EqualTo(7f));
            Assert.That(remote.TryEvaluate(out Vector3 p), Is.True);
            Assert.That(p.x, Is.EqualTo(7f).Within(1e-4f), "Drawn across the gap from tick 5 to tick 9, not where the dropped position was.");
            Assert.Throws<ArgumentOutOfRangeException>(() => new RemoteInterpolator(-1f, 25f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RemoteInterpolator(float.NaN, 25f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RemoteInterpolator(10f, 5f), "The longest lag cannot be shorter than the delay.");
        }

        [Test]
        public void Remote_KeepsOnlyWhatTheClockCanStillReach()
        {
            var remote = new RemoteInterpolator(delayTicks: 2f, maxLagTicks: 10f);
            for (int tick = 1; tick <= 500; tick++)
            {
                remote.Add(tick, new Vector3(tick, 0f, 0f));
                remote.Advance(0.02f, TicksPerSecond);
            }
            Assert.That(remote.Count, Is.LessThan(40), "Old positions must be dropped as the clock moves on.");
            Assert.That(remote.TryEvaluate(out Vector3 p), Is.True);
            Assert.That(p.x, Is.EqualTo(498f).Within(1e-3f));
        }

        [UnityTest]
        public IEnumerator Ghost_CopiesTheLocalModelWithoutColliders_AndFollowsTheRacer()
        {
            var runner = new GameObject("Runner");
            var host = new GameObject("Ghost host");
            try
            {
                // Like the scenes' Armored Runner: primitives under one model, their colliders already off.
                Transform model = new GameObject("Armored Runner").transform;
                model.SetParent(runner.transform, false);
                model.localPosition = new Vector3(0f, 0.1f, 0f);
                model.rotation = Quaternion.Euler(0f, 70f, 0f);
                foreach (string part in new[] { "Helmet", "Boot" })
                {
                    GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube.name = part;
                    cube.transform.SetParent(model, false);
                    cube.GetComponent<Collider>().enabled = false;
                }

                var remote = new RemoteInterpolator(delayTicks: 1f, maxLagTicks: 25f);
                var ghost = host.AddComponent<RemoteGhost>();
                ghost.Initialize(remote, model);
                Assert.Throws<ArgumentNullException>(() => host.AddComponent<RemoteGhost>().Initialize(remote, null));

                Transform copy = host.transform.Find("Remote racer/Armored Runner");
                Assert.That(copy, Is.Not.Null, "The copy sits under the root that follows the racer.");
                Assert.That(copy.Find("Helmet"), Is.Not.Null);
                Assert.That(copy.Find("Boot"), Is.Not.Null);
                Assert.That(copy.localPosition, Is.EqualTo(model.localPosition));
                Assert.That(copy.localRotation, Is.EqualTo(Quaternion.identity), "The local runner's facing is not copied.");
                MeshFilter[] source = model.GetComponentsInChildren<MeshFilter>();
                MeshFilter[] copied = copy.GetComponentsInChildren<MeshFilter>();
                Assert.That(copied.Length, Is.EqualTo(source.Length));
                for (int i = 0; i < source.Length; i++)
                {
                    Assert.That(copied[i].sharedMesh, Is.SameAs(source[i].sharedMesh));
                    Assert.That(copied[i].GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(source[i].GetComponent<MeshRenderer>().sharedMaterial));
                }
                foreach (Collider collider in copy.GetComponentsInChildren<Collider>(true))
                    Assert.That(collider.enabled, Is.False, "No collider may be on, even before it is destroyed.");

                remote.Add(1, new Vector3(3f, 0f, 4f));
                remote.Add(2, new Vector3(3f, 0f, 6f));
                yield return null;
                yield return null;
                Assert.That(copy.GetComponentsInChildren<Collider>(true), Is.Empty, "The copy's colliders are destroyed.");
                Assert.That(model.GetComponentsInChildren<Collider>(true).Length, Is.EqualTo(2), "The local model is left as it was.");
                Assert.That(ghost.HasPosition, Is.True);
                Assert.That(ghost.Position, Is.EqualTo(new Vector3(3f, 0f, 4f)), "One tick behind the newest, waiting there.");
                Assert.That(ghost.Visible, Is.True);
            }
            finally
            {
                UnityEngine.Object.Destroy(runner);
                UnityEngine.Object.Destroy(host);
            }
        }

        // ---- the client's clock ----------------------------------------------------------------

        private const double Tick = 0.02d;

        // The server's clock is 1000 s ahead of the client's in all of these.
        private static RaceClock ClockWith(int slackTarget, double roundTrip)
        {
            var clock = new RaceClock { SlackTarget = slackTarget };
            clock.AddSample(10d, 1010d + roundTrip / 2d, 10d + roundTrip);
            return clock;
        }

        private static void AddSlacks(RaceClock clock, int slack, int count)
        {
            for (int i = 0; i < count; i++) clock.AddSlack(slack);
        }

        // Runs every tick that is due, and says how many there were.
        private static int TakeAll(RaceClock clock)
        {
            int taken = 0;
            while (clock.TickDue)
            {
                clock.TakeTick();
                taken++;
            }
            return taken;
        }

        [Test]
        public void Clock_GoesByTheSampleWithTheShortestRoundTrip_AmongTheLastSixteen()
        {
            var clock = new RaceClock();
            // Out in 50 ms, back in 150 ms: half the round trip is 50 ms off.
            clock.AddSample(1d, 1001.05d, 1.2d);
            Assert.That(clock.RoundTripSeconds, Is.EqualTo(0.2d).Within(1e-9d));
            Assert.That(clock.ToLocal(1002d), Is.EqualTo(2.05d).Within(1e-9d));
            // 40 ms each way: the best so far.
            clock.AddSample(2d, 1002.04d, 2.08d);
            Assert.That(clock.RoundTripSeconds, Is.EqualTo(0.08d).Within(1e-9d));
            Assert.That(clock.ToLocal(1003d), Is.EqualTo(3d).Within(1e-9d));
            // Slower ones do not replace it while it is one of the last sixteen.
            for (int i = 0; i < RaceClock.EstimateSamples - 1; i++) clock.AddSample(3d + i, 1003.1d + i, 3.3d + i);
            Assert.That(clock.RoundTripSeconds, Is.EqualTo(0.08d).Within(1e-9d));
            clock.AddSample(30d, 1030.1d, 30.3d);
            Assert.That(clock.RoundTripSeconds, Is.EqualTo(0.3d).Within(1e-9d), "Sixteen samples later it is forgotten.");
            Assert.That(clock.ToLocal(1030d), Is.EqualTo(30.05d).Within(1e-9d));

            Assert.Throws<ArgumentOutOfRangeException>(() => clock.AddSample(5d, 1005d, 4.9d), "An answer before its request.");
            foreach (double wrong in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => clock.AddSample(wrong, 1005d, 5d), $"sent at {wrong}");
                Assert.Throws<ArgumentOutOfRangeException>(() => clock.AddSample(5d, wrong, 5d), $"the server's clock {wrong}");
                Assert.Throws<ArgumentOutOfRangeException>(() => clock.AddSample(5d, 1005d, wrong), $"received at {wrong}");
            }
            Assert.That(clock.RoundTripSeconds, Is.EqualTo(0.3d).Within(1e-9d), "A refused sample changes nothing.");
        }

        [Test]
        public void Clock_WithoutASample_SaysNothingAboutTheServer_ButCountsTicks()
        {
            var clock = new RaceClock { SlackTarget = 3 };
            Assert.That(clock.HasEstimate, Is.False);
            Assert.Throws<InvalidOperationException>(() => clock.ToLocal(1000d));
            Assert.Throws<InvalidOperationException>(() => clock.FirstTickAt(1000d));
            Assert.Throws<InvalidOperationException>(() => _ = clock.RoundTripSeconds);
            Assert.Throws<InvalidOperationException>(() => _ = clock.ResyncLead);
            Assert.Throws<InvalidOperationException>(() => clock.Advance(1d), "Not started.");
            clock.Start(1d);
            clock.Advance(1.11d);
            Assert.That(TakeAll(clock), Is.EqualTo(5));
            Assert.Throws<InvalidOperationException>(() => clock.TakeTick(), "No tick is due.");
            foreach (int wrong in new[] { 0, -1, ClientPredictor.MaxLead + 1 })
                Assert.Throws<ArgumentOutOfRangeException>(() => clock.SlackTarget = wrong, $"slack target {wrong}");
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.AddSlack(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Start(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(double.PositiveInfinity));
        }

        // The first input is under way for half the round trip and is to arrive 2 ticks and the target before the server needs it.
        [Test]
        public void Clock_TheFirstTick_IsEarlierThanTheServersByTheWayThereAndTheSlack()
        {
            RaceClock clock = ClockWith(3, 0.1d);
            double at = clock.FirstTickAt(1020d);
            Assert.That(at, Is.EqualTo(20d - 0.05d - 5d * Tick).Within(1e-6d));
            // Counted from that time on, not from the frame that noticed it.
            clock.Start(at);
            clock.Advance(at - 1d);
            Assert.That(clock.OwedTicks, Is.Zero, "The time has not come.");
            clock.Advance(at + 1.5d * Tick);
            Assert.That(clock.OwedTicks, Is.EqualTo(1.5d).Within(1e-3d));

            // A start that is past already: the ticks since then are owed.
            clock = ClockWith(3, 0.1d);
            clock.Start(clock.FirstTickAt(1020d));
            clock.Advance(20.05d);
            Assert.That(clock.OwedTicks, Is.EqualTo(10d).Within(1e-3d));
        }

        // Round trip in ticks, rounded up, 2 ticks for jitter and the target; no more than the client may be ahead.
        [Test]
        public void Clock_TheResyncLead_IsTheRoundTripTheJitterAndTheTarget_Capped()
        {
            foreach ((double roundTrip, int target, int lead, bool capped) in new[]
            {
                (0d, 3, 5, false), (0.1d, 3, 10, false), (0.101d, 3, 11, false), (0.1d, 10, 17, false),
                (0.54d, 3, 32, false), (0.56d, 3, 32, true), (0d, 32, 32, true), (100d, 1, 32, true),
            })
            {
                RaceClock clock = ClockWith(target, roundTrip);
                Assert.That((clock.ResyncLead, clock.LeadIsCapped), Is.EqualTo((lead, capped)), $"round trip {roundTrip} s, slack target {target}");
            }
        }

        // 2 % for each tick the median slack is off the target, 10 % at most, and nothing for one tick. No slack at all is too
        // little for any target.
        [Test]
        public void Clock_RunsFasterWithTooLittleSlackAndSlowerWithTooMuch()
        {
            foreach ((int target, int slack, double rate) in new[]
            {
                (10, 10, 1d), (10, 9, 1d), (10, 11, 1d), (10, 8, 1.04d), (10, 12, 0.96d), (10, 6, 1.08d),
                (10, 5, 1.10d), (10, 0, 1.10d), (10, 15, 0.90d), (10, 64, 0.90d), (3, 0, 1.06d), (1, 1, 1d), (1, 0, 1.02d),
            })
            {
                var clock = new RaceClock { SlackTarget = target };
                clock.Start(5d);
                Assert.That(clock.Rate, Is.EqualTo(1d), "No slack is known yet.");
                clock.AddSlack(slack);
                Assert.That(clock.Rate, Is.EqualTo(rate).Within(1e-9d), $"target {target}, slack {slack}, from the first value on");
                AddSlacks(clock, slack, 40);
                Assert.That(clock.Rate, Is.EqualTo(rate).Within(1e-9d), $"target {target}, slack {slack}");
                clock.Advance(6d);
                Assert.That(clock.OwedTicks, Is.EqualTo(50d * rate).Within(1e-3d), $"target {target}, slack {slack}: ticks in a second");
            }

            // The median of the last 25: lost inputs that leave the slack at 0 for a moment change nothing.
            var steady = new RaceClock { SlackTarget = 3 };
            AddSlacks(steady, 3, 13);
            AddSlacks(steady, 0, 12);
            Assert.That(steady.Rate, Is.EqualTo(1d));
            steady.AddSlack(0);
            Assert.That(steady.Rate, Is.EqualTo(1.06d).Within(1e-9d), "13 of the last 25 are 0 now.");
            AddSlacks(steady, 9, 13);
            Assert.That(steady.Rate, Is.EqualTo(0.90d).Within(1e-9d));
            // An even number of values: between the two in the middle.
            var few = new RaceClock { SlackTarget = 10 };
            few.AddSlack(4);
            few.AddSlack(10);
            Assert.That(few.Rate, Is.EqualTo(1.06d).Within(1e-9d));
        }

        [Test]
        public void Clock_AfterAStandstill_OwesItsTicks_UpToSixtyFour()
        {
            var clock = new RaceClock { SlackTarget = 3 };
            clock.Start(10d);
            // Frames of 10 ms for a second.
            int ran = 0;
            for (int frame = 1; frame <= 100; frame++)
            {
                clock.Advance(10d + frame * 0.01d);
                ran += TakeAll(clock);
            }
            Assert.That(ran + clock.OwedTicks, Is.EqualTo(50d).Within(1e-3d));

            clock.Start(20d);
            clock.Advance(20.6d);
            Assert.That(TakeAll(clock), Is.EqualTo(30), "600 ms");
            Assert.That(clock.DroppedTicks, Is.Zero);
            clock.Start(30d);
            clock.Advance(32d);
            Assert.That(TakeAll(clock), Is.EqualTo(RaceClock.MaxOwedTicks), "2 s are 100 ticks.");
            Assert.That(clock.DroppedTicks, Is.EqualTo(36d).Within(1e-3d));
            clock.Advance(32.11d);
            Assert.That(TakeAll(clock), Is.EqualTo(5), "The time that was dropped does not come back.");
        }

        // The caller is as far ahead as it may get. The ticks it cannot run stay owed, unless the slack says that the server has
        // more than enough inputs.
        [Test]
        public void Clock_TicksHeldBack_StayOwed_UnlessTheServerHasTooManyInputs()
        {
            var clock = new RaceClock { SlackTarget = 3 };
            clock.Start(0d);
            clock.Advance(0.21d);
            clock.HoldBack();
            Assert.That(clock.OwedTicks, Is.EqualTo(10.5d).Within(1e-3d), "Nothing is known of the slack.");
            AddSlacks(clock, 4, 25);
            clock.HoldBack();
            Assert.That(clock.OwedTicks, Is.EqualTo(10.5d).Within(1e-3d), "One over the target is as it should be.");
            Assert.That(clock.DroppedTicks, Is.Zero);
            AddSlacks(clock, 5, 25);
            clock.HoldBack();
            Assert.That(clock.OwedTicks, Is.EqualTo(0.5d).Within(1e-3d), "The part of the next tick stays.");
            Assert.That(clock.DroppedTicks, Is.EqualTo(10d));
        }

        [Test]
        public void Clock_Rebase_OwesNothingAndForgetsTheSlack()
        {
            RaceClock clock = ClockWith(10, 0.1d);
            clock.Start(100d);
            AddSlacks(clock, 0, 25);
            clock.Advance(103d);
            double dropped = clock.DroppedTicks;
            Assert.That((clock.OwedTicks, dropped > 0d, clock.Rate > 1d), Is.EqualTo(((double)RaceClock.MaxOwedTicks, true, true)));
            clock.Rebase(103d);
            Assert.That((clock.OwedTicks, clock.Rate, clock.DroppedTicks), Is.EqualTo((0d, 1d, dropped)));
            Assert.That((clock.HasEstimate, clock.SlackTarget), Is.EqualTo((true, 10)), "What is known of the server's clock stays.");
            clock.Advance(103.11d);
            Assert.That(TakeAll(clock), Is.EqualTo(5), "Counted from the time of the rebase.");
            clock.AddSlack(8);
            Assert.That(clock.Rate, Is.EqualTo(1.04d).Within(1e-9d), "The values from before do not count any more.");
        }

        // ---- the time, position and go messages --------------------------------------------------

        [Test]
        public void Wire_ClockPositionAndGo_KeepTheirBytes()
        {
            void Check(string name, byte[] bytes, string expected) =>
                Assert.That(BitConverter.ToString(bytes).Replace("-", ""), Is.EqualTo(expected),
                    $"{name} changed. Check that ProtocolVersion was raised.");

            Check("race.time request", RaceWire.EncodeTimeRequest(1d), "000000000000F03F0000000000000000");
            Check("race.time answer", RaceWire.EncodeTimeAnswer(BitConverter.DoubleToInt64Bits(1d), 2d), "000000000000F03F0000000000000040");
            Check("race.remote", RaceWire.EncodeRemote(1, 3, 258, new RemoteState(new Vector3(1f, -2f, 0.5f),
                90f, 10f, -1f, -2f, RemoteState.Flags.Grounded | RemoteState.Flags.Boosting, 255)),
                "0100000003020100000000803F000000C00000003F00402881FC09FF");
            Check("race.go", RaceWire.EncodeGo(1, 2, 3, 3, 2d), "010000000203030000000000000040");
        }

        [Test]
        public void Wire_TimeRoundTrips_AndTheServerSendsBackWhatItGot()
        {
            byte[] request = RaceWire.EncodeTimeRequest(1234.5678d);
            Assert.That(request.Length, Is.EqualTo(RaceWire.TimeBytes).And.EqualTo(16));
            Assert.That(RaceWire.TryDecodeTimeRequest(request, request.Length, out long echo, out string problem), Is.True, problem);
            byte[] answer = RaceWire.EncodeTimeAnswer(echo, 98.75d);
            Assert.That(answer.Length, Is.EqualTo(RaceWire.TimeBytes));
            RaceWire.DecodeTimeAnswer(answer, out double clientTime, out double serverTime);
            Assert.That((clientTime, serverTime), Is.EqualTo((1234.5678d, 98.75d)));

            // Whatever the first 8 bytes are, they go back as they came: the server does not read them.
            foreach (byte value in new byte[] { 0x00, 0x7F, 0xFF })
            {
                var odd = new byte[RaceWire.TimeBytes];
                for (int i = 0; i < odd.Length; i++) odd[i] = value;
                Assert.That(RaceWire.TryDecodeTimeRequest(odd, odd.Length, out echo, out problem), Is.True, problem);
                answer = RaceWire.EncodeTimeAnswer(echo, 1d);
                for (int i = 0; i < 8; i++) Assert.That(answer[i], Is.EqualTo(value), $"byte {i} of 0x{value:X2}");
            }

            // Any other length is refused with a reason, never with an exception.
            var buffer = new byte[RaceWire.TimeBytes + 8];
            for (int length = 0; length <= buffer.Length; length++)
            {
                if (length == RaceWire.TimeBytes) continue;
                Assert.That(RaceWire.TryDecodeTimeRequest(buffer, length, out _, out problem), Is.False, $"{length} bytes");
                Assert.That(problem, Is.Not.Null.And.Not.Empty, $"{length} bytes");
                byte[] wrong = new byte[length];
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeTimeAnswer(wrong, out _, out _), $"an answer of {length} bytes");
            }
            foreach (double wrong in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeTimeRequest(wrong));
                Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeTimeAnswer(0L, wrong));
                byte[] clientsWrong = RaceWire.EncodeTimeAnswer(BitConverter.DoubleToInt64Bits(wrong), 1d);
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeTimeAnswer(clientsWrong, out _, out _), $"the client's clock {wrong}");
                byte[] serversWrong = RaceWire.EncodeTimeAnswer(0L, 1d);
                BitConverter.GetBytes(wrong).CopyTo(serversWrong, 8);
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeTimeAnswer(serversWrong, out _, out _), $"the server's clock {wrong}");
            }
            Assert.Throws<ArgumentNullException>(() => RaceWire.DecodeTimeAnswer(null, out _, out _));
        }

        [Test]
        public void Wire_RemotePositionRoundTripsAndABadLengthThrows()
        {
            byte[] bytes = RaceWire.EncodeRemote(1, 7, 321, new RemoteState(new Vector3(1.5f, -2.25f, 3000.125f),
                359.99f, 80f, -1f, -100f, (RemoteState.Flags)63, 254));
            RemoteState state = RaceWire.DecodeRemote(bytes, out uint round, out int racer, out int tick);
            Assert.That((bytes.Length, round, racer), Is.EqualTo((28, 1u, 7)));
            Assert.That(state.Heading, Is.EqualTo(65534 * (360f / 65536f)));
            Assert.That((state.ForwardSpeed, state.Steer, state.VerticalSpeed), Is.EqualTo((63.75f, -1f, -64f)));
            Assert.That((state.Status, state.Bump), Is.EqualTo(((RemoteState.Flags)63, (byte)254)));
            Vector3 back = state.Position;
            Assert.That(tick, Is.EqualTo(321));
            Assert.That(back, Is.EqualTo(new Vector3(1.5f, -2.25f, 3000.125f)));
            var shortBytes = new byte[bytes.Length - 1];
            Array.Copy(bytes, shortBytes, shortBytes.Length);
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeRemote(shortBytes, out _, out _, out _));
            var longBytes = new byte[bytes.Length + 1];
            Array.Copy(bytes, longBytes, bytes.Length);
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeRemote(longBytes, out _, out _, out _));
        }

        [Test]
        public void Wire_RemoteWrapsHeadingAndRejectsMalformedSamples()
        {
            foreach (var pair in new[] { (-90f, 270f), (450f, 90f), (359.999f, 0f) })
            {
                var state = new RemoteState(Vector3.zero, pair.Item1, -1f, -0.25f, 90f, 0, 0);
                byte[] bytes = RaceWire.EncodeRemote(1, 0, 0, state);
                RemoteState result = RaceWire.DecodeRemote(bytes, out _, out _, out _);
                Assert.That((result.Heading, result.ForwardSpeed, result.Steer, result.VerticalSpeed),
                    Is.EqualTo((pair.Item2, 0f, -32f / 127f, 63.5f)));
            }
            foreach (float bad in new[] { float.NaN, float.NegativeInfinity, float.PositiveInfinity })
            {
                Assert.Throws<ArgumentException>(() => RaceWire.EncodeRemote(1, 0, 0,
                    new RemoteState(Vector3.zero, bad, 0f, 0f, 0f, 0, 0)));
                Assert.Throws<ArgumentException>(() => RaceWire.EncodeRemote(1, 0, 0,
                    new RemoteState(new Vector3(0f, bad, 0f), 0f, 0f, 0f, 0f, 0, 0)));
            }
            foreach (var change in new[] { (0, 0), (4, 8), (8, 128), (26, 64), (26, 128) })
            {
                byte[] bytes = RaceWire.EncodeRemote(1, 0, 0, default);
                bytes[change.Item1] = (byte)change.Item2;
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeRemote(bytes, out _, out _, out _));
            }
            foreach (int offset in new[] { 9, 13, 17 })
            {
                byte[] bytes = RaceWire.EncodeRemote(1, 0, 0, default);
                bytes[offset + 2] = 128;
                bytes[offset + 3] = 127;
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeRemote(bytes, out _, out _, out _));
            }
        }

        [Test]
        public void Remote_InterpolatesOnlyPosition_AndHoldsThePriorSampleUntilTheExactTick()
        {
            var remote = new RemoteInterpolator(0f);
            remote.Add(1, new RemoteState(Vector3.zero, 0, 0, 0, 0, 0, 7));
            remote.Advance(0f, 1f);
            remote.Add(3, new RemoteState(Vector3.right, 90, 0, 0, 0, 0, 8));
            remote.Advance(1f, 1f);
            Assert.That(remote.TryEvaluate(out Vector3 p, out RemoteState a), Is.True);
            Assert.That((p.x, a.Bump), Is.EqualTo((0.5f, (byte)7)));
            remote.Advance(1f, 1f);
            Assert.That(remote.TryEvaluate(out _, out RemoteState b), Is.True);
            Assert.That(b.Bump, Is.EqualTo(8));
        }

        [Test]
        public void Wire_GoRoundTrips_AndAnythingElseThrows()
        {
            foreach ((int racers, int slackTarget, double startsAt) in new[] { (2, 3, 1234.5678d), (8, ClientPredictor.MaxLead, 0d), (1, 1, -5.25d) })
            {
                byte[] bytes = RaceWire.EncodeGo(1, racers, (1 << racers) - 1, slackTarget, startsAt);
                Assert.That(bytes.Length, Is.EqualTo(15));
                Assert.That((bytes[4], bytes[6]), Is.EqualTo(((byte)racers, (byte)slackTarget)));
                Assert.That(RaceWire.DecodeGo(bytes, out uint round, out int mask, out int backSlack, out double backStart), Is.EqualTo(racers));
                Assert.That((round, mask), Is.EqualTo((1u, (1 << racers) - 1)));
                Assert.That((backSlack, backStart), Is.EqualTo((slackTarget, startsAt)));
            }
            byte[] good = RaceWire.EncodeGo(1, 2, 3, 3, 100d);
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeGo(new byte[0], out _, out _, out _, out _), "Empty.");
            var shortBytes = new byte[good.Length - 1];
            Array.Copy(good, shortBytes, shortBytes.Length);
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeGo(shortBytes, out _, out _, out _, out _), "Too short.");
            var longBytes = new byte[good.Length + 1];
            Array.Copy(good, longBytes, good.Length);
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeGo(longBytes, out _, out _, out _, out _), "Too long.");
            byte[] nobody = (byte[])good.Clone();
            nobody[4] = 0;
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeGo(nobody, out _, out _, out _, out _), "No racers.");
            foreach (var change in new[] { (0, 0), (4, 9), (5, 0), (5, 4), (5, 5) })
            {
                byte[] bad = (byte[])good.Clone();
                bad[change.Item1] = (byte)change.Item2;
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeGo(bad, out _, out _, out _, out _), change.ToString());
            }
            foreach (int mask in new[] { -1, 0, 4, 5 })
                Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeGo(1, 2, mask, 3, 100d));
            foreach (byte wrong in new byte[] { 0, ClientPredictor.MaxLead + 1, 255 })
            {
                byte[] slack = (byte[])good.Clone();
                slack[6] = wrong;
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeGo(slack, out _, out _, out _, out _), $"An input slack of {wrong}.");
            }
            foreach (double wrong in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                byte[] start = (byte[])good.Clone();
                BitConverter.GetBytes(wrong).CopyTo(start, 7);
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeGo(start, out _, out _, out _, out _), $"A start at {wrong}.");
                Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeGo(1, 2, 3, 3, wrong), $"A start at {wrong}.");
            }
            Assert.Throws<ArgumentNullException>(() => RaceWire.DecodeGo(null, out _, out _, out _, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeGo(1, 0, 3, 3, 100d));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeGo(1, 256, 3, 3, 100d));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeGo(1, 2, 3, 0, 100d));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeGo(1, 2, 3, ClientPredictor.MaxLead + 1, 100d));
        }

        // ---- the input codec and the input log file -------------------------------------------

        // Seven active buttons (bit 2 = 4 is the retired attack bit, kept reserved and refused by FromFlags).
        [Test]
        public void InputCodec_EveryCombinationOfTheSevenButtonsRoundTripsAndRefusesReservedBit()
        {
            for (int bits = 0; bits < 256; bits++)
            {
                if ((bits & 4) != 0)
                {
                    int reserved = bits;
                    Assert.Throws<InvalidDataException>(() => TickInputCodec.FromFlags(-0.5f, (byte)reserved), $"reserved bit 2 in 0x{reserved:X2}");
                    continue;
                }
                var input = new TickInput(-0.5f, (bits & 1) != 0, (bits & 2) != 0, (bits & 8) != 0, (bits & 16) != 0, (bits & 32) != 0,
                    (bits & 64) != 0, (bits & 128) != 0);
                byte flags = TickInputCodec.ToFlags(input);
                Assert.That(flags, Is.EqualTo((byte)bits));
                TickInput back = TickInputCodec.FromFlags(-0.5f, flags);
                Assert.That(TickInputCodec.ToFlags(back), Is.EqualTo(flags));
                Assert.That(back.Steer, Is.EqualTo(-0.5f));
            }
            Assert.That(TickInputCodec.FromFlags(0f, 0).Coasting, Is.False, "Bytes from before coasting existed read as full throttle.");
            Assert.That(TickInputCodec.FromFlags(0f, 64).Reversing, Is.False, "Bytes from before reversing existed read as not backing up.");
            Assert.Throws<ArgumentOutOfRangeException>(() => TickInputCodec.FromFlags(1.5f, 0), "A steer outside [-1, 1] is refused.");
            Assert.Throws<ArgumentOutOfRangeException>(() => TickInputCodec.FromFlags(float.NaN, 0));
        }

        [Test]
        public void InputLogFile_RoundTripsALogAndRefusesAnythingElse()
        {
            var log = new InputLog();
            for (int i = 0; i < 300; i++)
                log.Add(new TickInput(Mathf.Sin(i * 0.1f), i % 7 == 0, i % 11 == 0, i % 3 == 0, i % 5 == 0, i % 2 == 0, i % 4 == 1));
            byte[] bytes = InputLogFile.Encode(log);
            Assert.That(bytes.Length, Is.EqualTo(12 + 300 * 5));
            InputLog back = InputLogFile.Decode(bytes);
            Assert.That(back.Count, Is.EqualTo(300));
            for (int i = 0; i < 300; i++)
            {
                Assert.That(BitConverter.SingleToInt32Bits(back[i].Steer), Is.EqualTo(BitConverter.SingleToInt32Bits(log[i].Steer)), $"steer of tick {i + 1}");
                Assert.That(TickInputCodec.ToFlags(back[i]), Is.EqualTo(TickInputCodec.ToFlags(log[i])), $"buttons of tick {i + 1}");
            }
            Assert.That(InputLogFile.Decode(InputLogFile.Encode(new InputLog())).Count, Is.EqualTo(0), "An empty log is a valid file.");

            Assert.Throws<InvalidDataException>(() => InputLogFile.Decode(new byte[5]), "Shorter than the header.");
            byte[] wrongMagic = (byte[])bytes.Clone();
            wrongMagic[0] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => InputLogFile.Decode(wrongMagic));
            byte[] wrongVersion = (byte[])bytes.Clone();
            wrongVersion[4] = 9;
            Assert.Throws<InvalidDataException>(() => InputLogFile.Decode(wrongVersion));
            var truncated = new byte[bytes.Length - 1];
            Array.Copy(bytes, truncated, truncated.Length);
            Assert.Throws<InvalidDataException>(() => InputLogFile.Decode(truncated));
            var padded = new byte[bytes.Length + 1];
            Array.Copy(bytes, padded, bytes.Length);
            Assert.Throws<InvalidDataException>(() => InputLogFile.Decode(padded));
            // No button byte is refused any more: since reversing (2026-10-22) all eight bits are known.
            byte[] nanSteer = (byte[])bytes.Clone();
            BitConverter.GetBytes(float.NaN).CopyTo(nanSteer, 12);
            Assert.Throws<ArgumentOutOfRangeException>(() => InputLogFile.Decode(nanSteer));
        }

        [Test]
        public void InputLogFile_SavesToDiskAndLoadsBack()
        {
            string path = Path.Combine(Path.GetTempPath(), "ProtoHarness-InputLogFile-test.bin");
            try
            {
                var log = new InputLog();
                for (int i = 0; i < 50; i++) log.Add(new TickInput(i / 50f, i % 2 == 0, false));
                InputLogFile.Save(path, log);
                InputLog back = InputLogFile.Load(path);
                Assert.That(back.Count, Is.EqualTo(50));
                Assert.That(back[49].Steer, Is.EqualTo(49 / 50f));
                Assert.Throws<FileNotFoundException>(() => InputLogFile.Load(path + ".missing"));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
