using ProtoHarness.ChainRush.Bots;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.Net;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace ProtoHarness.Tests.PlayMode
{
    // P3 spike, the parts that need no network (DESIGN.md 7-5): the snapshot as bytes, the client's prediction and
    // correction, the server's input buffer and the delay queue. One simulation plays all the roles in turn, by
    // hand (Time.timeScale = 0, ChainRushGame.StepTick), so the server's run, the truth and the client's run can be
    // held against each other tick by tick, bit for bit.
    [Category("Net")]
    public sealed class NetReconcileTests
    {
        private const string CircuitScene = "Assets/_Project/Scenes/ChainRushCircuit.unity";
        private const int BotTicks = 1700;
        // More than the bot's three laps take (158.46 s = 7923 ticks, DECISIONS 2026-10-08 "코스 T4").
        private const int RaceTicksLimit = 12000;

        private ChainRushGame game;
        private RunnerMotor player;
        private GrappleController grapple;
        private CircuitRace circuit;
        private float timeScale;
        // The predictor and buffer of the last run: they listen to the game, so they are let go before the next run and at the end.
        private ClientPredictor activePredictor;
        private ServerInputBuffer activeBuffer;

        // Plays a log, but runs tick `dropTick` on what the previous tick held: what the server does when an input is late
        // (ServerInputBuffer.HeldOnly).
        private sealed class DroppedInputReplay : IInputSource
        {
            private readonly InputLog log;
            private readonly int dropTick;
            private int position;
            private TickInput last;

            public DroppedInputReplay(InputLog log, int dropTick)
            {
                this.log = log;
                this.dropTick = dropTick;
            }

            public void Poll() { }
            public void Clear() { position = 0; last = default; }

            public TickInput Consume()
            {
                int tick = position + 1;
                TickInput input = position < log.Count ? log[position] : default;
                position++;
                if (tick == dropTick) input = ServerInputBuffer.HeldOnly(last);
                last = input;
                return input;
            }
        }

        // Plays a log by the game's own tick, so it can go on from a restored snapshot. Tick `dropTick` runs on what the tick
        // before held, as DroppedInputReplay and the server's buffer give it.
        private sealed class TickReplay : IInputSource
        {
            private readonly ChainRushGame game;
            private readonly InputLog log;
            private readonly int dropTick;

            public TickReplay(ChainRushGame game, InputLog log, int dropTick)
            {
                if (dropTick < 2) throw new ArgumentOutOfRangeException(nameof(dropTick), dropTick, "The dropped tick needs a tick before it.");
                this.game = game;
                this.log = log;
                this.dropTick = dropTick;
            }

            public void Poll() { }
            public void Clear() { }

            public TickInput Consume()
            {
                int tick = game.Tick;
                if (tick < 1 || tick > log.Count) throw new InvalidOperationException($"TickReplay: no input for tick {tick} in a log of {log.Count}.");
                return tick == dropTick ? ServerInputBuffer.HeldOnly(log[tick - 2]) : log[tick - 1];
            }
        }

        // Plays a log by the game's own tick, idle past its end (as InputReplay is), so a variant can go on from a restored
        // snapshot of the recorded run.
        private sealed class LogAtTick : IInputSource
        {
            private readonly ChainRushGame game;
            private readonly InputLog log;

            public LogAtTick(ChainRushGame game, InputLog log)
            {
                this.game = game;
                this.log = log;
            }

            public void Poll() { }
            public void Clear() { }
            public TickInput Consume() => InputFor(game.Tick);

            public TickInput InputFor(int tick)
            {
                if (tick < 1) throw new ArgumentOutOfRangeException(nameof(tick), tick, "Ticks start at 1.");
                return tick <= log.Count ? log[tick - 1] : default;
            }
        }

        // What the server's buffer raised when its run ended.
        private struct ServerEnd
        {
            public int Tick;
            public RaceWire.EndReason Reason;
            public TickInput Input;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            timeScale = Time.timeScale;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // The game is still running when a test ends; give it an idle source so FixedUpdate does not keep asking a
            // finished test's predictor or buffer for controls.
            activePredictor?.Detach();
            activeBuffer?.Detach();
            activePredictor = null;
            activeBuffer = null;
            if (game != null) game.SetInputSource(new InputReplay(new InputLog()));
            Time.timeScale = timeScale;
            yield return null;
            TestLogs.AssertNoUnexpected();
        }

        // ---- the snapshot as bytes ---------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator Codec_SnapshotsFromARealRun_RoundTripToTheSameBytes()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            byte[][] states = RunTruth(log, BotTicks);
            int checkedStates = 0;
            for (int t = 0; t <= BotTicks; t += 50)
            {
                SimSnapshot decoded = SimSnapshotCodec.Decode(states[t]);
                Assert.That(decoded.Tick, Is.EqualTo(t));
                Assert.That(SimSnapshotCodec.TickOf(states[t]), Is.EqualTo(t));
                Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(decoded), states[t]), Is.True, $"tick {t} does not round trip.");
                checkedStates++;
            }
            // A decoded snapshot puts the game back where the original did: running on gives the same next tick.
            game.RestoreSnapshot(SimSnapshotCodec.Decode(states[400]));
            game.StepTick(new InputReplay(SingleInput(log, 400)));
            Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), states[401]), Is.True, "Restoring a decoded snapshot and stepping must give the original tick 401.");
            Debug.Log($"Net codec: {checkedStates} snapshots of a {BotTicks}-tick run round trip; {states[400].Length} bytes each at tick 400.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Codec_EveryFieldOfTheSnapshotChangesTheBytes()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            SimSnapshot baseline = SimSnapshotCodec.Decode(RunTruth(log, BotTicks)[BotTicks]);
            byte[] reference = SimSnapshotCodec.Encode(baseline);
            int fields = 0;

            foreach (FieldInfo field in typeof(RacerState.Snapshot).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object boxed = baseline.Racer;
                field.SetValue(boxed, Mutate(field.GetValue(boxed)));
                var changed = new SimSnapshot(baseline.Tick, (RacerState.Snapshot)boxed, baseline.Position, baseline.Circuit);
                Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(changed), reference), Is.False, $"RacerState.Snapshot.{field.Name} is not in the encoding.");
                fields++;
            }
            foreach (FieldInfo field in typeof(LapCounter.Snapshot).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object boxed = baseline.Circuit.Laps;
                field.SetValue(boxed, Mutate(field.GetValue(boxed)));
                var circuitState = new CircuitRace.Snapshot { Laps = (LapCounter.Snapshot)boxed, LastS = baseline.Circuit.LastS };
                var changed = new SimSnapshot(baseline.Tick, baseline.Racer, baseline.Position, circuitState);
                Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(changed), reference), Is.False, $"LapCounter.Snapshot.{field.Name} is not in the encoding.");
                fields++;
            }
            var lastS = new CircuitRace.Snapshot { Laps = baseline.Circuit.Laps, LastS = baseline.Circuit.LastS + 1d };
            Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(new SimSnapshot(baseline.Tick, baseline.Racer, baseline.Position, lastS)), reference), Is.False, "CircuitRace.Snapshot.LastS is not in the encoding.");
            Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(new SimSnapshot(baseline.Tick + 1, baseline.Racer, baseline.Position, baseline.Circuit)), reference), Is.False, "Tick is not in the encoding.");
            Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(new SimSnapshot(baseline.Tick, baseline.Racer, baseline.Position + new Vector3(0f, 1e-3f, 0f), baseline.Circuit)), reference), Is.False, "Position is not in the encoding.");
            Debug.Log($"Net codec: all {fields + 3} snapshot fields change the bytes.");
        }

        [Test]
        public void Codec_DefaultSnapshotWithNullArrays_RoundTripsAndBadBytesThrow()
        {
            SimSnapshot empty = default;
            byte[] bytes = SimSnapshotCodec.Encode(empty);
            SimSnapshot back = SimSnapshotCodec.Decode(bytes);
            Assert.That(back.Circuit.Laps.LapEndTicks, Is.Null);
            Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(back), bytes), Is.True);
            var shortBytes = new byte[bytes.Length - 1];
            Array.Copy(bytes, shortBytes, shortBytes.Length);
            Assert.Throws<EndOfStreamException>(() => SimSnapshotCodec.Decode(shortBytes));
            var longBytes = new byte[bytes.Length + 1];
            Array.Copy(bytes, longBytes, bytes.Length);
            Assert.Throws<InvalidDataException>(() => SimSnapshotCodec.Decode(longBytes));
            Assert.Throws<InvalidDataException>(() => SimSnapshotCodec.TickOf(new byte[2]));
        }

        [Test]
        public void Codec_AnArrayLengthPastTheEndOfTheBytes_ThrowsInvalidData()
        {
            byte[] bytes = SimSnapshotCodec.Encode(default);
            // The bytes end with: the lap end ticks' length (4) | the checkpoint ticks' length (4) | last s (8). Both arrays are null here (-1).
            foreach (int at in new[] { bytes.Length - 16, bytes.Length - 12 })
            {
                Assert.That(BitConverter.ToInt32(bytes, at), Is.EqualTo(-1), $"Byte {at} is not the length of a null array.");
                int fits = (bytes.Length - at - sizeof(int)) / sizeof(int);
                foreach (int length in new[] { fits + 1, 10000000, int.MaxValue })
                {
                    var corrupt = (byte[])bytes.Clone();
                    BitConverter.GetBytes(length).CopyTo(corrupt, at);
                    Assert.Throws<InvalidDataException>(() => SimSnapshotCodec.Decode(corrupt), $"array length {length} at byte {at}");
                }
            }
        }

        [Test]
        public void Wire_InputsRoundTripAndCorruptOnesAreRefused()
        {
            var input = new TickInput(-0.375f, true, false, true, false);
            byte[] bytes = RaceWire.EncodeInputs(1234, new[] { input }, 1);
            var received = new TickInput[RaceWire.MaxInputs];
            Assert.That(RaceWire.TryDecodeInputs(bytes, bytes.Length, received, out int tick, out int count, out string problem), Is.True, problem);
            TickInput back = received[0];
            Assert.That(tick, Is.EqualTo(1234));
            Assert.That(count, Is.EqualTo(1));
            Assert.That(back.Steer, Is.EqualTo(-0.375f));
            Assert.That((back.PrimaryPressed, back.ReleasePressed, back.SwingHeld, back.ChainActionPressed), Is.EqualTo((true, false, true, false)));
            // tick (4) | count (1) | steer (4) | buttons (1)
            byte[] reserved = RaceWire.EncodeInputs(1, new TickInput[1], 1);
            reserved[9] |= 4;
            AssertRefused(reserved, reserved.Length, "reserved bit 2");
            byte[] nan = RaceWire.EncodeInputs(1, new TickInput[1], 1);
            BitConverter.GetBytes(float.NaN).CopyTo(nan, 5);
            AssertRefused(nan, nan.Length, "NaN steer");
        }

        [Test]
        public void Wire_AFullInputMessage_CarriesItsTicksOldestFirst()
        {
            var sent = new TickInput[RaceWire.MaxInputs];
            for (int i = 0; i < sent.Length; i++) sent[i] = TickInputCodec.FromFlags(i / 8f, (byte)(1 << i & ~4));
            byte[] bytes = RaceWire.EncodeInputs(100, sent, sent.Length);
            Assert.That(bytes.Length, Is.EqualTo(RaceWire.MaxInputBytes));
            Assert.That(RaceWire.MaxInputBytes, Is.EqualTo(45));
            Assert.That(BitConverter.ToSingle(bytes, 5), Is.EqualTo(sent[0].Steer), "The oldest tick comes first.");
            var received = new TickInput[RaceWire.MaxInputs];
            Assert.That(RaceWire.TryDecodeInputs(bytes, bytes.Length, received, out int newest, out int count, out string problem), Is.True, problem);
            Assert.That((newest, count), Is.EqualTo((100, RaceWire.MaxInputs)));
            for (int i = 0; i < count; i++) Assert.That(SameInput(received[i], sent[i]), Is.True, $"input {i}, for tick {newest - count + 1 + i}");
            // A buffer longer than the message, as the server's is for a short one.
            byte[] one = RaceWire.EncodeInputs(1, sent, 1);
            Array.Resize(ref one, RaceWire.MaxInputBytes);
            Assert.That(RaceWire.TryDecodeInputs(one, 10, received, out newest, out count, out problem), Is.True, problem);
            Assert.That((newest, count), Is.EqualTo((1, 1)));
        }

        [Test]
        public void Wire_EncodingInputsThatCannotBe_Throws()
        {
            var inputs = new TickInput[RaceWire.MaxInputs + 1];
            Assert.Throws<ArgumentNullException>(() => RaceWire.EncodeInputs(1, null, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeInputs(10, inputs, 0), "no inputs");
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeInputs(10, inputs, RaceWire.MaxInputs + 1), "too many");
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeInputs(10, new TickInput[2], 3), "more than there are");
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeInputs(2, inputs, 3), "a tick before 1");
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeInputs(int.MinValue, inputs, 1), "a tick before 1");
        }

        [Test]
        public void Wire_InputMessagesOfAWrongLengthCountOrTick_AreRefusedWithAReason()
        {
            byte[] one = RaceWire.EncodeInputs(50, new TickInput[1], 1);
            byte[] two = RaceWire.EncodeInputs(50, new TickInput[2], 2);
            byte[] full = RaceWire.EncodeInputs(50, new TickInput[RaceWire.MaxInputs], RaceWire.MaxInputs);
            AssertRefused(Array.Empty<byte>(), 0, "an empty message");
            for (int length = 0; length < full.Length; length++) AssertRefused(full, length, $"a full message cut to {length} bytes");
            var tooLong = new byte[full.Length + 1];
            full.CopyTo(tooLong, 0);
            AssertRefused(tooLong, tooLong.Length, "a byte after a full message");
            foreach (byte said in new byte[] { 0, 2, RaceWire.MaxInputs, RaceWire.MaxInputs + 1, byte.MaxValue })
                AssertRefused(With(one, 4, said), one.Length, $"one input that says it is {said}");
            AssertRefused(With(two, 4, 1), two.Length, "two inputs that say they are one");
            AssertRefused(With(full, 4, RaceWire.MaxInputs + 1), full.Length, "a full message that says it has one more");

            foreach (int newest in new[] { 0, -1, int.MinValue, int.MinValue + 1 })
            {
                AssertRefused(WithTick(one, newest), one.Length, $"one input for tick {newest}");
                AssertRefused(WithTick(full, newest), full.Length, $"{RaceWire.MaxInputs} inputs up to tick {newest}");
            }
            AssertRefused(WithTick(full, RaceWire.MaxInputs - 1), full.Length, "inputs from tick 0 on");
            AssertRefused(WithTick(full, 1), full.Length, "inputs from before tick 0 on");

            // Up to the edges it is a message. What a tick this far ahead means is the buffer's to say.
            var received = new TickInput[RaceWire.MaxInputs];
            foreach (int newest in new[] { RaceWire.MaxInputs, int.MaxValue })
            {
                Assert.That(RaceWire.TryDecodeInputs(WithTick(full, newest), full.Length, received, out int tick, out int count, out string problem), Is.True, problem);
                Assert.That((tick, count), Is.EqualTo((newest, RaceWire.MaxInputs)));
            }
        }

        // RaceWire looks at the buttons itself so that TickInputCodec, which throws, is never asked about bad ones. The two
        // must agree on every byte.
        [Test]
        public void Wire_InputButtonsAndSteer_AreRefusedExactlyWhereTheCodecWouldThrow()
        {
            var received = new TickInput[RaceWire.MaxInputs];
            foreach (int at in new[] { 0, RaceWire.MaxInputs - 1 })
            {
                byte[] good = RaceWire.EncodeInputs(50, new TickInput[RaceWire.MaxInputs], RaceWire.MaxInputs);
                int steerAt = 5 + at * 5;
                for (int flags = 0; flags <= byte.MaxValue; flags++)
                {
                    byte buttons = (byte)flags;
                    byte[] bytes = With(good, steerAt + 4, buttons);
                    // A button the codec refuses and the decoder does not would throw out of TryDecodeInputs and fail here too.
                    if (RaceWire.TryDecodeInputs(bytes, bytes.Length, received, out _, out _, out _))
                    {
                        Assert.That(TickInputCodec.ToFlags(received[at]), Is.EqualTo(buttons), $"input {at} with the buttons 0x{buttons:X2}");
                        continue;
                    }
                    AssertRefused(bytes, bytes.Length, $"input {at} with the buttons 0x{buttons:X2}");
                    Assert.Throws<InvalidDataException>(() => TickInputCodec.FromFlags(0f, buttons), $"The decoder refuses the buttons 0x{buttons:X2}, which the codec takes.");
                }
                foreach (float steer in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, float.MaxValue, 1.0000001f, -1.0000001f })
                {
                    byte[] bytes = (byte[])good.Clone();
                    BitConverter.GetBytes(steer).CopyTo(bytes, steerAt);
                    AssertRefused(bytes, bytes.Length, $"input {at} with the steer {steer:R}");
                }
                foreach (float steer in new[] { 1f, -1f })
                {
                    byte[] bytes = (byte[])good.Clone();
                    BitConverter.GetBytes(steer).CopyTo(bytes, steerAt);
                    Assert.That(RaceWire.TryDecodeInputs(bytes, bytes.Length, received, out _, out _, out string problem), Is.True, problem);
                }
            }
        }

        // Whatever arrives, the decoder answers: a throw here fails the test. What it takes is a message, byte for byte.
        [Test]
        public void Wire_RandomInputBytes_NeverThrow_AndWhatIsTakenEncodesToTheSameBytes()
        {
            const int cases = 100000;
            var random = new System.Random(20261223);
            var bytes = new byte[RaceWire.MaxInputBytes + 5];
            var received = new TickInput[RaceWire.MaxInputs];
            int taken = 0;
            for (int i = 0; i < cases; i++)
            {
                random.NextBytes(bytes);
                int length = random.Next(0, bytes.Length + 1);
                // Every other case has a count and a length that fit, or hardly any would get as far as the ticks and controls.
                if (i % 2 == 0)
                {
                    int said = random.Next(1, RaceWire.MaxInputs + 1);
                    bytes[4] = (byte)said;
                    length = 5 + said * 5;
                }
                if (!RaceWire.TryDecodeInputs(bytes, length, received, out int newest, out int count, out string problem))
                {
                    if (string.IsNullOrEmpty(problem)) Assert.Fail($"case {i} was refused without a reason.");
                    continue;
                }
                taken++;
                byte[] again = RaceWire.EncodeInputs(newest, received, count);
                bool same = again.Length == length;
                for (int b = 0; same && b < length; b++) same = again[b] == bytes[b];
                if (!same) Assert.Fail($"case {i} was taken as {BitConverter.ToString(again)}, but it was {BitConverter.ToString(bytes, 0, length)}.");
            }
            // By chance about one in fifty of the cases made to fit is a message (one input: half the ticks, steers and buttons).
            Assert.That(taken, Is.GreaterThan(500).And.LessThan(cases / 2), "The cases must cover both answers.");
        }

        [Test]
        public void Wire_EndsRoundTripAndCorruptOnesThrow()
        {
            var input = new TickInput(0.625f, false, true, true, true);
            foreach (RaceWire.EndReason reason in new[] { RaceWire.EndReason.Failed, RaceWire.EndReason.Finished })
            {
                byte[] bytes = RaceWire.EncodeEnd(812, reason, input);
                TickInput back = RaceWire.DecodeEnd(bytes, out int tick, out RaceWire.EndReason backReason);
                Assert.That(tick, Is.EqualTo(812));
                Assert.That(backReason, Is.EqualTo(reason));
                Assert.That(back.Steer, Is.EqualTo(0.625f));
                Assert.That((back.PrimaryPressed, back.ReleasePressed, back.SwingHeld, back.ChainActionPressed), Is.EqualTo((false, true, true, true)));
            }
            byte[] good = RaceWire.EncodeEnd(812, RaceWire.EndReason.Failed, input);
            var shortBytes = new byte[good.Length - 1];
            Array.Copy(good, shortBytes, shortBytes.Length);
            Assert.Throws<EndOfStreamException>(() => RaceWire.DecodeEnd(shortBytes, out _, out _), "a short end");
            var longBytes = new byte[good.Length + 1];
            Array.Copy(good, longBytes, good.Length);
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeEnd(longBytes, out _, out _), "a long end");
            // The reason is the byte after the tick.
            foreach (byte unknown in new byte[] { 0, 3, 0xFF })
            {
                var badReason = (byte[])good.Clone();
                badReason[4] = unknown;
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeEnd(badReason, out _, out _), $"end reason {unknown}");
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeEnd(1, (RaceWire.EndReason)3, input), "an end reason that does not exist is not sent");
        }

        // A saved input log is the same run: the file holds exactly what the simulation consumed (DESIGN.md P2).
        [UnityTest, Timeout(120000)]
        public IEnumerator InputLogFile_ARecordedRun_ReplaysTheSameTicksFromTheFileBytes()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            byte[][] truth = RunTruth(log, BotTicks);
            InputLog loaded = InputLogFile.Decode(InputLogFile.Encode(log));
            Assert.That(loaded.Count, Is.EqualTo(log.Count));
            byte[][] fromFile = RunTruth(loaded, BotTicks);
            for (int t = 0; t <= BotTicks; t++)
                Assert.That(SimSnapshotCodec.SameState(truth[t], fromFile[t]), Is.True, $"tick {t} differs after the log went through the file format.");
        }

        // ---- the delay queue -----------------------------------------------------------------------

        [Test]
        public void DelayedSender_HoldsMessagesForTheDelayAndKeepsTheirOrder()
        {
            var got = new List<byte>();
            var sender = new DelayedSender((name, reliable, p) => got.Add(p[0]), 0.05d, 0.04d, 0d, 7);
            for (byte i = 0; i < 20; i++) sender.Send("race.test", true, new[] { i }, i * 0.02d);
            sender.Pump(0.049d);
            Assert.That(got, Is.Empty, "Nothing is due before the delay has passed.");
            sender.Pump(100d);
            Assert.That(got.Count, Is.EqualTo(20));
            for (int i = 0; i < 20; i++) Assert.That(got[i], Is.EqualTo(i), "The channel is ordered: no message overtakes another.");
            Assert.That(sender.Pending, Is.EqualTo(0));

            // Same seed, same schedule.
            var first = DueTimes(3);
            var second = DueTimes(3);
            Assert.That(second, Is.EqualTo(first));
            Assert.That(DueTimes(4), Is.Not.EqualTo(first), "Another seed must change the jitter.");
            foreach (double due in first) Assert.That(due, Is.GreaterThanOrEqualTo(0.05d));
        }

        [Test]
        public void DelayedSender_RejectsNegativeDelayOrJitter()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DelayedSender((name, reliable, p) => { }, -0.001d, 0d, 0d, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DelayedSender((name, reliable, p) => { }, 0d, -0.001d, 0d, 1));
        }

        [Test]
        public void DelayedSender_RejectsALossRateOutsideZeroToOne()
        {
            foreach (double rate in new[] { -0.001d, 1.001d, double.NaN })
                Assert.Throws<ArgumentOutOfRangeException>(() => new DelayedSender((name, reliable, p) => { }, 0d, 0d, rate, 1), $"loss rate {rate}");
        }

        [Test]
        public void DelayedSender_RejectsAMessageWithoutANameOrAPayload()
        {
            var sender = new DelayedSender((name, reliable, p) => { }, 0d, 0d, 0d, 1);
            Assert.Throws<ArgumentException>(() => sender.Send(null, true, new byte[1], 0d));
            Assert.Throws<ArgumentException>(() => sender.Send("", true, new byte[1], 0d));
            Assert.Throws<ArgumentNullException>(() => sender.Send("race.test", true, null, 0d));
            Assert.That(sender.Pending, Is.EqualTo(0), "A refused message is not queued.");
        }

        [Test]
        public void DelayedSender_MixedMessagesUnderLossAndJitter_KeepsEveryReliableOneInOrder_AndEachWithItsName()
        {
            List<(string Name, bool Reliable, int Number)> got = SendMixed(7, 0.3d, out int lost);
            Assert.That(lost, Is.GreaterThan(0), "Nothing was lost, so this says nothing about loss.");
            var sentReliable = new List<int>();
            for (int i = 0; i < MixedMessages; i++) if (IsReliable(i)) sentReliable.Add(i);
            var gotReliable = new List<int>();
            foreach ((string name, bool reliable, int number) in got)
            {
                Assert.That((name, reliable), Is.EqualTo((NameOf(number), IsReliable(number))), $"message {number} came out with another's name or delivery.");
                if (reliable) gotReliable.Add(number);
            }
            Assert.That(gotReliable, Is.EqualTo(sentReliable));
        }

        [Test]
        public void DelayedSender_UnreliableMessages_OvertakeEachOtherAndAreLost()
        {
            List<(string Name, bool Reliable, int Number)> got = SendMixed(7, 0.3d, out int lost);
            var numbers = new List<int>();
            foreach ((string _, bool reliable, int number) in got) if (!reliable) numbers.Add(number);
            int sent = 0;
            for (int i = 0; i < MixedMessages; i++) if (!IsReliable(i)) sent++;
            Assert.That(lost, Is.GreaterThan(0).And.LessThan(sent));
            Assert.That(numbers.Count, Is.EqualTo(sent - lost), "Every unreliable message is either handed on or counted as lost.");
            Assert.That(numbers, Is.Unique);
            int overtaken = 0;
            for (int i = 1; i < numbers.Count; i++) if (numbers[i] < numbers[i - 1]) overtaken++;
            Assert.That(overtaken, Is.GreaterThan(0), "40 ms of jitter on messages 5 ms apart must change their order.");
        }

        [Test]
        public void DelayedSender_AnUnreliableMessage_NeitherWaitsForAReliableOneNorHoldsItBack()
        {
            // No jitter: the second message is given an earlier clock instead, so it is due before the first.
            foreach (bool firstReliable in new[] { true, false })
            {
                var got = new List<bool>();
                var sender = new DelayedSender((name, reliable, p) => got.Add(reliable), 0.05d, 0d, 0d, 1);
                sender.Send("race.first", firstReliable, new byte[1], 1d);
                sender.Send("race.second", !firstReliable, new byte[1], 0d);
                sender.Pump(0.5d);
                Assert.That(got, Is.EqualTo(new[] { !firstReliable }), $"first reliable {firstReliable}");
                sender.Pump(2d);
                Assert.That(got, Is.EqualTo(new[] { !firstReliable, firstReliable }), $"first reliable {firstReliable}");
            }
        }

        [Test]
        public void DelayedSender_TheSameSeed_LosesAndReordersTheSame_AndALossRateOfOneLosesOnlyTheUnreliable()
        {
            List<(string Name, bool Reliable, int Number)> first = SendMixed(5, 0.3d, out int firstLost);
            List<(string Name, bool Reliable, int Number)> second = SendMixed(5, 0.3d, out int secondLost);
            Assert.That(second, Is.EqualTo(first));
            Assert.That(secondLost, Is.EqualTo(firstLost));
            Assert.That(SendMixed(6, 0.3d, out _), Is.Not.EqualTo(first), "Another seed must change what is lost or its order.");

            List<(string Name, bool Reliable, int Number)> onlyReliable = SendMixed(5, 1d, out int allLost);
            int reliableSent = 0;
            for (int i = 0; i < MixedMessages; i++) if (IsReliable(i)) reliableSent++;
            Assert.That(allLost, Is.EqualTo(MixedMessages - reliableSent));
            Assert.That(onlyReliable.Count, Is.EqualTo(reliableSent));
            Assert.That(onlyReliable.TrueForAll(m => m.Reliable), Is.True);
        }

        [Test]
        public void DelayedSender_ASinkThatSendsMore_GetsThoseInTheirTurn()
        {
            var got = new List<byte>();
            double clock = 0d;
            DelayedSender sender = null;
            sender = new DelayedSender((name, reliable, p) =>
            {
                got.Add(p[0]);
                if (p[0] < 10) sender.Send(name, reliable, new[] { (byte)(p[0] + 10) }, clock);
            }, 0.05d, 0d, 0d, 1);
            for (byte i = 0; i < 4; i++) sender.Send("race.test", i % 2 == 0, new[] { i }, 0d);
            clock = 0.06d;
            sender.Pump(clock);
            Assert.That(got, Is.EqualTo(new byte[] { 0, 1, 2, 3 }), "The answers wait for the delay too.");
            Assert.That(sender.Pending, Is.EqualTo(4));
            clock = 0.2d;
            sender.Pump(clock);
            Assert.That(got, Is.EqualTo(new byte[] { 0, 1, 2, 3, 10, 11, 12, 13 }));
            Assert.That(sender.Pending, Is.EqualTo(0));
        }

        // ---- the server's buffer ----------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_ALateInput_RunsOnWhatWasHeldAndIsCounted()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            int dropTick = BiggestSteerChange(log, 600, 1000);
            byte[][] manual = RunWith(new DroppedInputReplay(log, dropTick), BotTicks);
            byte[][] viaBuffer = RunServer(log, BotTicks, dropTick, out ServerInputBuffer buffer);
            Assert.That(buffer.Missed, Is.EqualTo(1));
            Assert.That(buffer.Late, Is.EqualTo(1), "The dropped input arrives after its tick and is thrown away.");
            Assert.That(buffer.Buffered, Is.EqualTo(0));
            for (int t = 0; t <= BotTicks; t++)
                Assert.That(SimSnapshotCodec.SameState(manual[t], viaBuffer[t]), Is.True, $"The buffer's state after tick {t} differs from holding the last input by hand.");
            byte[][] truth = RunTruth(log, BotTicks);
            Assert.That(FirstDifference(truth, viaBuffer), Is.EqualTo(dropTick), "Dropping the input of tick " + dropTick + " must change the state after that very tick.");
            Assert.Throws<ArgumentOutOfRangeException>(() => buffer.Receive(0, default));
        }

        [Test]
        public void ServerBuffer_HeldOnly_KeepsWhatIsHeldAndDropsEveryPress()
        {
            var all = new TickInput(0.625f, true, true, true, true, true, true, true);
            TickInput held = ServerInputBuffer.HeldOnly(all);
            Assert.That(held.Steer, Is.EqualTo(0.625f));
            Assert.That(held.SwingHeld, Is.True, "held: the swing key");
            Assert.That(held.Coasting, Is.True, "held: the throttle let go");
            Assert.That(held.Reversing, Is.True, "held: the down arrow");
            Assert.That(held.PrimaryPressed, Is.False, "a press: primary");
            Assert.That(held.ReleasePressed, Is.False, "a press: release");
            Assert.That(held.ChainActionPressed, Is.False, "a press: chain action");
            Assert.That(held.SwingPressed, Is.False, "a press: swing");
            Assert.That(SameInput(ServerInputBuffer.HeldOnly(default), default), Is.True, "Nothing held stays nothing held.");
            foreach (byte flag in new byte[] { 8, 64, 128 })
                Assert.That(TickInputCodec.ToFlags(ServerInputBuffer.HeldOnly(TickInputCodec.FromFlags(-1f, flag))), Is.EqualTo(flag), $"flag {flag} alone");
            Assert.That(typeof(TickInput).GetProperties().Length, Is.EqualTo(8), "TickInput has a new control: decide whether HeldOnly keeps it, and check it here.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_AMissedTick_RunsOnWhatWasHeld_AndTheEndCarriesThoseControls()
        {
            yield return Load();
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            var pressed = new TickInput(0.5f, true, true, true, true, true, true, true);
            TickInput held = ServerInputBuffer.HeldOnly(pressed);
            var ends = new List<ServerEnd>();
            buffer.RunEnded += (tick, reason, input) => ends.Add(new ServerEnd { Tick = tick, Reason = reason, Input = input });
            buffer.Receive(1, pressed);
            Assert.That(SameInput(ConsumeAt(buffer, start, 1), pressed), Is.True, "The tick the input is for gets it whole.");
            Assert.That(SameInput(ConsumeAt(buffer, start, 2), held), Is.True);
            Assert.That(SameInput(ConsumeAt(buffer, start, 3), held), Is.True, "What is held stays held as long as nothing comes.");
            game.FailRun();
            buffer.AfterTick();
            Assert.That(ends.Count, Is.EqualTo(1));
            Assert.That((ends[0].Tick, ends[0].Reason), Is.EqualTo((3, RaceWire.EndReason.Failed)));
            Assert.That(SameInput(ends[0].Input, held), Is.True, "The end carries what the last tick ran on, not the input before it.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_TheSameTickAgain_KeepsTheFirstInputAndCountsNothing()
        {
            yield return Load();
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            Assert.That(buffer.Receive(1, NumberedInput(1)), Is.True);
            Assert.That(buffer.Receive(1, NumberedInput(2)), Is.True, "A repeat is no fault of the client's.");
            Assert.That((buffer.Received, buffer.Buffered), Is.EqualTo((1, 1)));
            Assert.That(SameInput(ConsumeAt(buffer, start, 1), NumberedInput(1)), Is.True, "The first input for a tick stays.");
            Assert.That(buffer.Receive(1, NumberedInput(2)), Is.True);
            Assert.That((buffer.Received, buffer.Buffered, buffer.Missed, buffer.Late), Is.EqualTo((1, 0, 0, 0)), "A repeat of an input already used is neither received nor late.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_InputsOutOfOrder_EachRunsOnItsOwnTick()
        {
            yield return Load();
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            foreach (int tick in new[] { 4, 2, 1, 3 }) buffer.Receive(tick, NumberedInput(tick));
            Assert.That((buffer.Received, buffer.Buffered), Is.EqualTo((4, 4)));
            for (int t = 1; t <= 4; t++) Assert.That(SameInput(ConsumeAt(buffer, start, t), NumberedInput(t)), Is.True, $"tick {t}");
            Assert.That((buffer.Buffered, buffer.Missed, buffer.Late), Is.EqualTo((0, 0, 0)));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_TheWindow_TakesItsLastTickAndDropsTheNext()
        {
            yield return Load();
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            const int window = ServerInputBuffer.Window;
            Assert.That(buffer.Receive(window, NumberedInput(1)), Is.True);
            Assert.That(buffer.Receive(window + 1, NumberedInput(2)), Is.False);
            Assert.That((buffer.Received, buffer.Buffered), Is.EqualTo((1, 1)), "A dropped input is not received.");
            Assert.That(buffer.HasBuffered(window + 1), Is.False, "nor does it let the run start.");

            // A message with the last ticks an int holds is well made, and every one of its inputs is dropped here.
            var received = new TickInput[RaceWire.MaxInputs];
            byte[] far = RaceWire.EncodeInputs(int.MaxValue, received, received.Length);
            Assert.That(RaceWire.TryDecodeInputs(far, far.Length, received, out int newest, out int count, out string problem), Is.True, problem);
            for (int i = 0; i < count; i++) Assert.That(buffer.Receive(newest - count + 1 + i, received[i]), Is.False, $"tick {newest - count + 1 + i}");
            Assert.That((buffer.Received, buffer.Buffered), Is.EqualTo((1, 1)));

            // The window moves with the ticks run.
            ConsumeAt(buffer, start, 1);
            Assert.That(buffer.Receive(window + 2, default), Is.False);
            Assert.That(buffer.Receive(window + 1, NumberedInput(3)), Is.True);
            Assert.That(SameInput(ConsumeAt(buffer, start, window), NumberedInput(1)), Is.True);
            Assert.That(SameInput(ConsumeAt(buffer, start, window + 1), NumberedInput(3)), Is.True);

            // Its end past the largest int must not wrap around.
            ConsumeAt(buffer, start, int.MaxValue - 10);
            Assert.That(buffer.Receive(int.MaxValue, default), Is.True);
            // Off that tick again: the game runs on for a frame after the test.
            game.StartRun();
        }

        // The server waits for every client before it starts, so an honest one can be as far ahead as its predictor lets it go
        // (ClientPredictor.Window without a server state), and it stays that far ahead for the whole run.
        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_AClientAsFarAheadAsItsPredictorAllows_HasEveryInputTaken()
        {
            yield return Load();
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            const int lead = ClientPredictor.Window - 1;
            for (int t = 1; t <= lead; t++) Assert.That(buffer.Receive(t, NumberedInput(t)), Is.True, $"tick {t}, before the start");
            game.StartRun();
            for (int t = 1; t <= 2 * lead; t++)
            {
                Assert.That(SameInput(ConsumeAt(buffer, start, t), NumberedInput(t)), Is.True, $"tick {t}");
                Assert.That(buffer.Receive(lead + t, NumberedInput(lead + t)), Is.True, $"tick {lead + t}, with the server at tick {t}");
            }
            Assert.That((buffer.Missed, buffer.Late, buffer.Buffered), Is.EqualTo((0, 0, lead)));
        }

        // Every tick that arrived is Received once, in time or not, so the ticks run are the ones missed and the ones received
        // in time: NetworkRaceTests reads Missed = ticks - Received off a run with none late.
        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_ReceivedMissedAndLate_CountEachTickOnce()
        {
            yield return Load();
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            foreach (int tick in new[] { 1, 2, 4, 5 }) buffer.Receive(tick, NumberedInput(tick));
            for (int t = 1; t <= 5; t++) ConsumeAt(buffer, start, t);
            Assert.That((buffer.Received, buffer.Missed, buffer.Late), Is.EqualTo((4, 1, 0)));
            Assert.That(buffer.Missed, Is.EqualTo(5 - buffer.Received));
            for (int i = 0; i < 3; i++) Assert.That(buffer.Receive(3, NumberedInput(3)), Is.True);
            Assert.That((buffer.Received, buffer.Missed, buffer.Late), Is.EqualTo((5, 1, 1)), "A missed input is late the first time it comes and a repeat after that.");
            Assert.That(buffer.Missed, Is.EqualTo(5 - (buffer.Received - buffer.Late)));
            foreach (int tick in new[] { 1, 2, 4, 5 }) buffer.Receive(tick, NumberedInput(tick));
            Assert.That((buffer.Received, buffer.Missed, buffer.Late), Is.EqualTo((5, 1, 1)), "Inputs already used count nothing when they come again.");

            // What is remembered of the missed ticks has a fixed size: a miss gives way to the one a window later.
            ConsumeAt(buffer, start, 6);
            ConsumeAt(buffer, start, 6 + ServerInputBuffer.Window);
            Assert.That(buffer.Receive(6, NumberedInput(6)), Is.True);
            Assert.That((buffer.Received, buffer.Missed, buffer.Late), Is.EqualTo((5, 3, 1)));
            buffer.Receive(6 + ServerInputBuffer.Window, NumberedInput(6));
            Assert.That((buffer.Received, buffer.Missed, buffer.Late), Is.EqualTo((6, 3, 2)));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_ManyTurnsOfTheRing_NeverGiveAnOldInputToANewTick()
        {
            yield return Load();
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            const int window = ServerInputBuffer.Window;
            const int turns = 6, ahead = 3;
            // Now and then a tick is missing, and the whole third turn is: every place in the ring still holds the second's.
            bool Arrives(int tick) => tick % 7 != 0 && (tick <= 2 * window || tick > 3 * window);
            int received = 0, missed = 0;
            TickInput expected = default;
            for (int t = 1 - ahead; t <= turns * window; t++)
            {
                int arriving = t + ahead;
                if (arriving <= turns * window && Arrives(arriving))
                {
                    Assert.That(buffer.Receive(arriving, NumberedInput(arriving)), Is.True, $"tick {arriving}");
                    received++;
                }
                if (t < 1) continue;
                if (!Arrives(t)) missed++;
                expected = Arrives(t) ? NumberedInput(t) : ServerInputBuffer.HeldOnly(expected);
                TickInput got = ConsumeAt(buffer, start, t);
                if (!SameInput(got, expected)) Assert.Fail($"tick {t} ran on the steer {got.Steer} (tick {got.Steer * 4096f}'s), not {expected.Steer}.");
            }
            Assert.That((buffer.Received, buffer.Missed, buffer.Late, buffer.Buffered), Is.EqualTo((received, missed, 0, 0)));
        }

        // The channel is unreliable, so the first ticks can be lost for good: the start waits for a tick far enough, not for them.
        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_HasBuffered_GoesByTheNewestTickEvenWithoutTheFirst()
        {
            yield return Load();
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            Assert.That(buffer.HasBuffered(1), Is.False);
            buffer.Receive(3, NumberedInput(3));
            Assert.That(buffer.HasBuffered(3), Is.True);
            Assert.That(buffer.HasBuffered(4), Is.False);
            // The server asks before it starts the run, which clears the buffer: what has arrived stays.
            game.StartRun();
            Assert.That((buffer.Buffered, buffer.HasBuffered(3)), Is.EqualTo((1, true)));
            Assert.That(SameInput(ConsumeAt(buffer, start, 1), default), Is.True, "Nothing was held before the first tick.");
            ConsumeAt(buffer, start, 2);
            Assert.That(SameInput(ConsumeAt(buffer, start, 3), NumberedInput(3)), Is.True);
            Assert.That((buffer.Received, buffer.Missed), Is.EqualTo((1, 2)));
        }

        // ---- what the server puts up with from a client -------------------------------------------------

        // 50 inputs and 4 clock messages (race.time, M7 batch 4) a second.
        [Test]
        public void ClientGuard_AnOrdinaryClient_ScoresNothingInAMinute()
        {
            var guard = new ClientGuard();
            for (int i = 0; i < 54 * 60; i++) Assert.That(guard.TryTake(1000d + i / 54d), Is.True, $"message {i}");
            Assert.That((guard.Violations, guard.Score(1060d), guard.ShouldDisconnect), Is.EqualTo((0, 0, false)));
        }

        [Test]
        public void ClientGuard_TooManyMessages_AreNotTaken_AndTheRateComesBack()
        {
            var guard = new ClientGuard();
            Assert.That(TakenOf(guard, ClientGuard.Burst + 50, 5d), Is.EqualTo(ClientGuard.Burst));
            // Half a second gives half the rate back (one less when the division rounds down).
            Assert.That(TakenOf(guard, 150, 5.5d), Is.InRange(49, 50));
            Assert.That(TakenOf(guard, ClientGuard.Burst + 50, 60d), Is.EqualTo(ClientGuard.Burst), "No more than the burst piles up, however long it was quiet.");
        }

        [Test]
        public void ClientGuard_FiftyPointsWithinTheWindow_SendTheClientAway()
        {
            var guard = new ClientGuard();
            for (int i = 0; i < ClientGuard.Limit; i++)
            {
                Assert.That(guard.ShouldDisconnect, Is.False, $"after {i} points");
                Assert.That(guard.DisconnectReason, Is.Null);
                bool first = guard.Violate(20d + i * 0.125d, ClientGuard.Violation.OutsideWindow);
                Assert.That(first, Is.EqualTo(i == 0), $"point {i}: only the first violation is the first.");
            }
            Assert.That(guard.ShouldDisconnect, Is.True);
            Assert.That(guard.DisconnectReason, Does.Contain("50 violations").And.Contain("OutsideWindow"));
            Assert.That((guard.Violations, guard.Seen(ClientGuard.Violation.OutsideWindow)), Is.EqualTo((50, 50L)));
            Assert.That(guard.Summary(), Does.Contain("50 violations").And.Contain("outside the input window 50"));
        }

        [Test]
        public void ClientGuard_PointsOlderThanTheWindow_NoLongerCount()
        {
            var guard = new ClientGuard();
            for (int i = 0; i < ClientGuard.Limit - 1; i++) guard.Violate(i * 0.125d, ClientGuard.Violation.BeforeGo);
            Assert.That(guard.Score(6d), Is.EqualTo(ClientGuard.Limit - 1));
            // The point given at 0 s is exactly the window old.
            Assert.That(guard.Score(ClientGuard.WindowSeconds), Is.EqualTo(ClientGuard.Limit - 2));
            Assert.That(guard.Score(30d), Is.EqualTo(0));
            // 4 a second is 40 in any 10 s: never enough, however long it goes on.
            for (int i = 0; i < 400; i++) guard.Violate(30d + i * 0.25d, ClientGuard.Violation.BeforeGo);
            Assert.That(guard.Score(30d + 399 * 0.25d), Is.EqualTo(40));
            Assert.That((guard.ShouldDisconnect, guard.Violations), Is.EqualTo((false, ClientGuard.Limit - 1 + 400)));
        }

        // A server that stood still takes everything that came meanwhile in one frame, at one clock value. The most an honest
        // client can have under way is what its predictor lets it run without a server state, and the resends of the last message.
        [Test]
        public void ClientGuard_AllAnHonestClientCanHaveUnderWay_IsTakenInOneFrame()
        {
            const int most = ClientPredictor.Window - 1 + RaceWire.MaxInputs - 1;
            var guard = new ClientGuard();
            Assert.That(TakenOf(guard, most, 40d), Is.EqualTo(most));
            for (int i = 1; i <= 500; i++) Assert.That(guard.TryTake(40d + i * 0.02d), Is.True, $"message {i} after the pile");
            // The next standstill, which cannot come before the client has heard from the server again: 10 s of its ticks later.
            Assert.That(TakenOf(guard, most, 50d + most * 0.02d), Is.EqualTo(most));
            Assert.That((guard.Violations, guard.ShouldDisconnect), Is.EqualTo((0, false)));
        }

        // Whole piles at a time, seldom: each message past the burst counts, or a client that floods one frame in many would stay.
        [Test]
        public void ClientGuard_AFloodInOneFrame_SendsTheClientAway()
        {
            var guard = new ClientGuard();
            int firsts = 0;
            for (int i = 0; i < ClientGuard.Burst + ClientGuard.Limit; i++)
            {
                Assert.That(guard.ShouldDisconnect, Is.False, $"after {i} messages");
                if (!guard.TryTake(40d) && guard.Violate(40d, ClientGuard.Violation.TooFast)) firsts++;
            }
            Assert.That(firsts, Is.EqualTo(1));
            Assert.That((guard.Violations, guard.Score(40d), guard.ShouldDisconnect), Is.EqualTo((ClientGuard.Limit, ClientGuard.Limit, true)));
            Assert.That(guard.DisconnectReason, Does.Contain("TooFast"));
        }

        [Test]
        public void ClientGuard_OtherViolationsInOneFrame_AreOnePoint()
        {
            var guard = new ClientGuard();
            for (int i = 0; i < 300; i++) guard.Violate(40d, i % 2 == 0 ? ClientGuard.Violation.OutsideWindow : ClientGuard.Violation.BeforeGo);
            Assert.That((guard.Violations, guard.Score(40d), guard.ShouldDisconnect), Is.EqualTo((1, 1, false)));
            Assert.That((guard.Seen(ClientGuard.Violation.OutsideWindow), guard.Seen(ClientGuard.Violation.BeforeGo)), Is.EqualTo((150L, 150L)), "Every one is counted for the summary.");
        }

        [Test]
        public void ClientGuard_AMalformedMessage_SendsTheClientAwayAtOnce()
        {
            var guard = new ClientGuard();
            Assert.That(guard.Malformed("3 bytes are too few for inputs"), Is.True, "It is the first violation.");
            Assert.That((guard.ShouldDisconnect, guard.Violations), Is.EqualTo((true, 1)));
            Assert.That(guard.DisconnectReason, Does.Contain("3 bytes are too few for inputs"));
            string reason = guard.DisconnectReason;
            Assert.That(guard.Malformed("something else"), Is.False);
            Assert.That(guard.DisconnectReason, Is.EqualTo(reason), "The first cause stays.");
            Assert.Throws<ArgumentException>(() => guard.Malformed(null));
        }

        // ---- prediction and correction ----------------------------------------------------------------

        // The server missed one input, so its run differs from what the client predicted. The server's state for each tick
        // reaches the client `latency` ticks later. The client must keep the truth until the first different state
        // arrives, then take the server's run, and correct exactly once.
        [UnityTest, Timeout(180000)]
        public IEnumerator Client_WhenTheServerMissedAnInput_CorrectsOnceAndTakesTheServersRun()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            int dropTick = BiggestSteerChange(log, 600, 1000);
            byte[][] truth = RunTruth(log, BotTicks);
            byte[][] server = RunServer(log, BotTicks, dropTick, out _);
            int diverge = FirstDifference(truth, server);
            Assert.That(diverge, Is.EqualTo(dropTick));

            foreach (int latency in new[] { 5, 15, 40 })
            {
                byte[][] client = RunClient(log, BotTicks, server, latency, out ClientPredictor predictor);
                int arrival = diverge + latency;
                Assert.That(predictor.Corrections, Is.EqualTo(1), $"latency {latency}: one missed input is one correction.");
                Assert.That(predictor.FirstMismatchTick, Is.EqualTo(diverge));
                Assert.That(predictor.ReplayedTicks, Is.EqualTo(latency), $"latency {latency}: the correction replays the ticks since the server's state.");
                Assert.That(predictor.StatesCompared, Is.EqualTo(BotTicks - latency + 1));
                for (int t = 0; t < arrival; t++)
                    Assert.That(SimSnapshotCodec.SameState(client[t], truth[t]), Is.True, $"latency {latency}: before the correction the client predicts the truth (tick {t}).");
                for (int t = arrival; t <= BotTicks; t++)
                    Assert.That(SimSnapshotCodec.SameState(client[t], server[t]), Is.True, $"latency {latency}: after the correction the client follows the server's run (tick {t}).");
                Debug.Log($"Net client: latency {latency} ticks ({latency * 20} ms): diverged at {diverge}, corrected at tick {arrival}, replayed {predictor.ReplayedTicks} ticks in {predictor.ReplayMilliseconds:F3} ms.");
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Client_WhenTheServerAgrees_NeverCorrects()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            byte[][] truth = RunTruth(log, BotTicks);
            byte[][] client = RunClient(log, BotTicks, truth, 15, out ClientPredictor predictor);
            Assert.That(predictor.Corrections, Is.EqualTo(0));
            Assert.That(predictor.StatesCompared, Is.EqualTo(BotTicks - 15 + 1));
            Assert.That(predictor.ReplayedTicks, Is.EqualTo(0));
            for (int t = 0; t <= BotTicks; t++) Assert.That(SimSnapshotCodec.SameState(client[t], truth[t]), Is.True, $"tick {t}");
        }

        // The control: without the corrections the client stays on its prediction and ends up somewhere else.
        [UnityTest, Timeout(180000)]
        public IEnumerator Client_WhenTheServersStatesAreIgnored_StaysOnItsOwnWrongRun()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            int dropTick = BiggestSteerChange(log, 600, 1000);
            byte[][] truth = RunTruth(log, BotTicks);
            byte[][] server = RunServer(log, BotTicks, dropTick, out _);
            // The server's states are delivered up to the missed input and not after, and the run stops well inside the
            // predictor's window (a longer silence is refused loudly).
            int ticks = dropTick + 400;
            byte[][] client = RunClient(log, ticks, server, 15, out ClientPredictor predictor, dropTick);
            Assert.That(predictor.Corrections, Is.EqualTo(0));
            for (int t = 0; t <= ticks; t++) Assert.That(SimSnapshotCodec.SameState(client[t], truth[t]), Is.True, $"tick {t}");
            Assert.That(FirstDifference(client, server), Is.EqualTo(dropTick), "Without corrections the client disagrees with the server from the missed input on.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Client_WithAServerStateFromTheFuture_ThrowsLoudly()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            byte[][] truth = RunTruth(log, BotTicks);
            // Each case on its own fresh client: a refused state breaks the prediction for good
            // (Client_AStateThatCannotBeTaken_LeavesThePredictorFaulted).
            Assert.Throws<InvalidOperationException>(() => PredictorAt10(log).OnServerState(truth[11]));
            Assert.That(PredictorAt10(log).OnServerState(truth[10]), Is.False, "A state for the present tick is compared with the live one.");
            ClientPredictor predictor = PredictorAt10(log);
            Assert.That(predictor.OnServerState(truth[10]), Is.False);
            Assert.Throws<InvalidOperationException>(() => predictor.OnServerState(truth[9]), "A state older than the newest compared one is a bug.");
        }

        // ---- the end of the server's run ----------------------------------------------------------------

        // The server missed a press (a jump or a grapple), so its run falls into a gap where the client's run, on the controls
        // the client really typed, goes on. A fall does not end a circuit run: the server's run is put back on the track and
        // held there (RunnerMotor.RespawnOnTrack), and its states correct the client once, after which the client follows
        // the server's run through the fall, the respawn and the hold, bit for bit. With the longer latency the correction's
        // replay runs the respawn itself.
        [UnityTest, Timeout(300000)]
        public IEnumerator Client_WhenTheServersRunFellAfterAMissedInput_CorrectsOnceAndFollowsItsRespawn()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            byte[][] truth = RunTruth(log, BotTicks);
            int dropTick = FindRespawningDrop(log, truth, out int respawnTick);
            byte[][] server = RunServer(log, BotTicks, dropTick, out _);
            Assert.That(RespawnHoldOf(server[respawnTick - 1]), Is.Zero, "The buffer's run must not be held before it falls.");
            Assert.That(RespawnHoldOf(server[respawnTick]), Is.GreaterThan(0), "The buffer's run must be put back on the tick repeating the input by hand was.");
            int diverge = FirstDifference(truth, server);
            Assert.That(diverge, Is.EqualTo(dropTick), "The missed press must change the server's state on that very tick.");

            foreach (int latency in new[] { 5, respawnTick - dropTick + 5 })
            {
                Assert.That(latency, Is.LessThan(ClientPredictor.Window - 8), "precondition: the client must not outrun its window while it waits.");
                byte[][] client = RunClient(log, BotTicks, server, latency, out ClientPredictor predictor);
                int arrival = diverge + latency;
                Assert.That(predictor.Corrections, Is.EqualTo(1), $"latency {latency}: one missed input is one correction.");
                Assert.That(predictor.FirstMismatchTick, Is.EqualTo(diverge), $"latency {latency}");
                Assert.That(predictor.ReplayedTicks, Is.EqualTo(latency), $"latency {latency}: the correction replays the ticks since the server's state.");
                Assert.That(predictor.Faulted, Is.False, $"latency {latency}");
                for (int t = 0; t < arrival; t++)
                    Assert.That(SimSnapshotCodec.SameState(client[t], truth[t]), Is.True, $"latency {latency}: before the correction the client predicts the truth (tick {t}).");
                for (int t = arrival; t <= BotTicks; t++)
                    Assert.That(SimSnapshotCodec.SameState(client[t], server[t]), Is.True, $"latency {latency}: after the correction the client follows the server's run (tick {t}).");
                Debug.Log($"Net respawn: missed press at tick {dropTick}, server put back on the track at tick {respawnTick}; latency {latency} ticks: client corrected at tick {arrival}, replayed {predictor.ReplayedTicks} ticks.");
            }
        }

        // The server missed the input of the very tick its run ended on, and ran that tick on the tick before's controls,
        // while the client's own controls for it keep the client's run going. Every state the server sent agrees with the
        // prediction (the inputs before were all the same), so it is the end that corrects: the client goes back to the
        // state before that tick, runs it on the controls the end carries, and ends on the same tick for the same reason
        // (OnServerEnd returns true). The end must carry the repeated controls, not the ones the client typed.
        // The finish: in a circuit race a fall puts the runner back on the track and does not end the run
        // (RunnerMotor.RespawnOnTrack), so the finish is the only end. A finish is the lap counter's progress reaching
        // the race length on the tick, so a run that crosses the line by less than one tick's controls can change stays short
        // of it on the client's controls; FindFinishReplayCase looks for such a run (a second slingshot is the lever).
        // NetEndReplay: out of the gate until multiplayer reopens (M7). Since a booster speeds a swing up, the search finds
        // no such run (docs/DECISIONS.md 2026-10-19 "스윙 중 부스터"); it is redesigned then. The server no longer repeats a
        // press either (ServerInputBuffer.HeldOnly), which was the search's lever: the redesign needs another one.
        [UnityTest, Category("NetEndReplay"), Timeout(300000)]
        public IEnumerator ClientEnd_WhenTheServerMissedTheInputOfItsLastTick_ReplaysThatTickOnTheServersControlsAndEndsTheSame()
        {
            yield return Load();
            InputLog log = RecordSwingBotToFinish(RaceTicksLimit, ShortRelease);
            InputLog clientLog = FindFinishReplayCase(log, game.Tick, out int endTick, out string found);
            RaceWire.EndReason reason = RaceWire.EndReason.Finished;
            TickInput typed = clientLog[endTick - 1];
            TickInput repeated = ServerInputBuffer.HeldOnly(clientLog[endTick - 2]);
            Assert.That(SameInput(typed, repeated), Is.False, "precondition: the client's controls for the last tick must differ from the tick before's, or the check on the end's controls could not tell them apart.");

            byte[][] server = RunServerToEnd(clientLog, RaceTicksLimit, endTick, out ServerEnd end);
            Assert.That((end.Tick, end.Reason), Is.EqualTo((endTick, reason)), "The buffer's run must end where repeating the input by hand did.");
            Assert.That(end.Input.Steer, Is.EqualTo(repeated.Steer), "The end carries the controls the server ran its last tick on: the tick before's, repeated.");
            Assert.That(TickInputCodec.ToFlags(end.Input), Is.EqualTo(TickInputCodec.ToFlags(repeated)), "The end carries the repeated controls, not the ones the client typed.");
            Assert.That(server.Length, Is.EqualTo(endTick), "One state for every tick before the end.");

            foreach (int latency in new[] { 5, 15, 40 })
            {
                bool corrected = RunClientToEnd(clientLog, server, end, latency, out ClientPredictor predictor);
                Assert.That(corrected, Is.True, $"latency {latency}: the client's run did not end on tick {endTick}, so the end must correct it.");
                Assert.That(predictor.Corrections, Is.EqualTo(1), $"latency {latency}: the states all agreed; the end is the one correction.");
                Assert.That(predictor.FirstMismatchTick, Is.EqualTo(endTick), $"latency {latency}: the first disagreement is the end's tick.");
                Assert.That(predictor.ReplayedTicks, Is.EqualTo(1), $"latency {latency}: the end replays its own tick only.");
                Assert.That(predictor.LongestReplay, Is.EqualTo(1), $"latency {latency}");
                Assert.That(predictor.StatesCompared, Is.EqualTo(endTick), $"latency {latency}: every state the server sent (ticks 0..{endTick - 1}) is compared.");
                Assert.That(predictor.Faulted, Is.False, $"latency {latency}");
                Assert.That(predictor.ServerEnded, Is.True, $"latency {latency}");
                Assert.That((predictor.EndTick, predictor.EndReason), Is.EqualTo((endTick, reason)), $"latency {latency}");
                Assert.That(game.Tick, Is.EqualTo(endTick), $"latency {latency}: the client's run must end on the server's tick.");
                Assert.That(game.IsRunning, Is.False, $"latency {latency}");
                Assert.That(game.HasFinished, Is.True, $"latency {latency}: the client's run must end for the server's reason ({reason}).");
                Debug.Log($"Net end replay: {found}; the server missed tick {endTick} and ended there ({reason}) on the repeated controls (steer {repeated.Steer:F3}, flags {TickInputCodec.ToFlags(repeated)}), where the client's (steer {typed.Steer:F3}, flags {TickInputCodec.ToFlags(typed)}) kept it going; latency {latency} ticks: the end corrected the client to {reason} at tick {game.Tick}.");
            }
        }

        // The server and the client run on the same controls to the end of the race: the client finishes on the server's
        // tick by itself, so the end changes nothing.
        [UnityTest, Timeout(600000)]
        public IEnumerator ClientEnd_WhenTheServerFinishesOnTheSameControls_NeverCorrects()
        {
            yield return Load();
            InputLog log = RecordBotToFinish(RaceTicksLimit);
            int finishTick = game.Tick;
            byte[][] server = RunServerToEnd(log, RaceTicksLimit, 0, out ServerEnd end);
            Assert.That((end.Tick, end.Reason), Is.EqualTo((finishTick, RaceWire.EndReason.Finished)), "The server's run must finish where the recorded run did.");
            bool corrected = RunClientToEnd(log, server, end, 15, out ClientPredictor predictor);
            Assert.That(corrected, Is.False);
            Assert.That(predictor.Corrections, Is.EqualTo(0));
            Assert.That(predictor.ReplayedTicks, Is.EqualTo(0));
            Assert.That(predictor.StatesCompared, Is.EqualTo(end.Tick));
            Assert.That(predictor.ServerEnded, Is.True);
            Assert.That((predictor.EndTick, predictor.EndReason), Is.EqualTo((finishTick, RaceWire.EndReason.Finished)));
            Assert.That(game.HasFinished, Is.True);
            Assert.That(game.Tick, Is.EqualTo(finishTick));
            Debug.Log($"Net end: the race finished at tick {finishTick} on the server and on the client, with no correction.");
        }

        // The end must come after the server's state for the tick before it; anything else is a bug, and so is an end the
        // client cannot play the same way. Either way the end cannot be taken, so the predictor is Faulted (with the cause)
        // and refuses everything after; a refused end leaves the game as it was. Each case starts from its own fresh client.
        [UnityTest, Timeout(120000)]
        public IEnumerator ClientEnd_BeforeTheStateForTheTickBeforeIt_ThrowsLoudly()
        {
            yield return Load();
            const int ticks = 60;
            InputLog log = RecordBot(ticks);
            byte[][] truth = RunTruth(log, ticks);

            // Out of order: an end whose tick before has no compared state yet, and an end older than the newest compared state.
            foreach ((int endTick, string cause, string why) in new[]
            {
                (12, "not 11", "The state for tick 11 has not been compared."),
                (9, "not 8", "An end older than the newest compared state."),
            })
            {
                ClientPredictor refused = PredictorAt20(log, truth);
                byte[] stateBefore = SimSnapshotCodec.Encode(game.CaptureSnapshot());
                Assert.Throws<InvalidOperationException>(() => refused.OnServerEnd(endTick, RaceWire.EndReason.Failed, log[endTick - 1]), why);
                Assert.That(refused.ServerEnded, Is.False, $"end {endTick}");
                Assert.That(refused.Corrections, Is.EqualTo(0), $"end {endTick}");
                Assert.That(game.Tick, Is.EqualTo(20), $"end {endTick}: a refused end must not touch the game.");
                Assert.That(game.IsRunning, Is.True, $"end {endTick}");
                Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), stateBefore), Is.True, $"end {endTick}: a refused end must leave the game's state as it was.");
                // The refusal still breaks the prediction: the client cannot end its run as the server's did.
                Assert.That(refused.Faulted, Is.True, $"end {endTick}: a refused end must leave the predictor faulted.");
                string firstCause = refused.FaultReason;
                Assert.That(firstCause, Does.Contain($"tick {endTick}").And.Contain(cause), $"end {endTick}: the fault keeps its cause and tick.");
                var refusedConsume = Assert.Throws<InvalidOperationException>(() => refused.Consume(), $"end {endTick}: a faulted predictor gives no controls.");
                Assert.That(refusedConsume.Message, Does.Contain(firstCause), $"end {endTick}: the refusal carries the cause.");
                Assert.Throws<InvalidOperationException>(() => refused.OnServerState(truth[10]), $"end {endTick}: a faulted predictor compares no more states.");
                Assert.Throws<InvalidOperationException>(() => refused.OnServerEnd(10, RaceWire.EndReason.Failed, log[9]), $"end {endTick}: a faulted predictor takes no other end, not even one in order.");
                Assert.That(refused.FaultReason, Is.EqualTo(firstCause), $"end {endTick}: later refusals keep the first cause.");
                Assert.That(refused.Corrections, Is.EqualTo(0), $"end {endTick}: the end in order after the fault was not replayed.");
                Assert.That(game.Tick, Is.EqualTo(20), $"end {endTick}");
            }

            // In order, but the run does not fall on tick 10 on these controls: the replay cannot play the server's ending.
            ClientPredictor predictor = PredictorAt20(log, truth);
            Assert.Throws<InvalidOperationException>(() => predictor.OnServerEnd(10, RaceWire.EndReason.Failed, log[9]), "An end the client's simulation does not reproduce.");
            Assert.That(predictor.ServerEnded, Is.False);

            // That leaves the game on a replayed tick 10 that is neither run: the predictor is broken for good, and says so on
            // everything that would go on from there (a tick, a state, another end), not just once.
            Assert.That(predictor.Faulted, Is.True, "An end that could not be played must leave the predictor faulted.");
            Assert.That(predictor.FaultReason, Does.Contain("tick 10"), "The fault keeps its cause.");
            var onConsume = Assert.Throws<InvalidOperationException>(() => predictor.Consume(), "A faulted predictor gives no controls.");
            Assert.That(onConsume.Message, Does.Contain(predictor.FaultReason), "The refusal carries the cause.");
            Assert.That(game.IsRunning, Is.True, "precondition: the replayed tick 10 left the run going, so a step would ask for controls.");
            Assert.Throws<InvalidOperationException>(() => game.StepTick(predictor), "A tick on a faulted predictor must not run quietly.");
            Assert.Throws<InvalidOperationException>(() => predictor.OnServerState(truth[10]), "A faulted predictor compares no more states.");
            Assert.Throws<InvalidOperationException>(() => predictor.OnServerEnd(11, RaceWire.EndReason.Failed, log[10]), "A faulted predictor takes no other end.");
            Assert.That(predictor.Faulted, Is.True, "Nothing lifts the fault.");
            Assert.That(predictor.ServerEnded, Is.False);

            // A new race needs a new predictor: Clear is a restart, which a network race does not have
            // (Client_RestartedDuringARace_IsFaultedAndStaysFaulted).
            string replayFault = predictor.FaultReason;
            predictor.Clear();
            Assert.That(predictor.Faulted, Is.True, "Clear does not lift the fault.");
            Assert.That(predictor.FaultReason, Is.EqualTo(replayFault), "The first cause stays.");
        }

        // ---- the client's run ended first ---------------------------------------------------------------

        // The mirror of the replay test above: the client fired the slingshot on the tick F its run finishes (FindClientOnlyFinish),
        // the server missed F's controls, ran F on the tick before's (no press) and stayed short of the line. The
        // server's state for F reaches the client after its own run has finished there: the server's run was still going, so
        // the state is a correction. The client goes back to it, catches up on live controls (sent like any other), and ends
        // where the server's run ends, on the same tick, for the same reason, at the same position, with no other correction.
        // The server is given the client's controls after F as if they arrived in time.
        [UnityTest, Timeout(300000)]
        public IEnumerator ClientEnd_WhenOnlyTheClientsRunFinished_GoesBackToTheServersStateAndEndsWhereTheServersRunDoes()
        {
            yield return Load();
            InputLog log = RecordSwingBotToFinish(RaceTicksLimit, LongRelease);
            ClientOnlyFinish found = FindClientOnlyFinish(log, game.Tick, false);
            int finish = found.FinishTick;
            byte[][] server = RunServerToEnd(found.ClientLog, RaceTicksLimit, found.ServerMisses, out ServerEnd end);
            var serverEnded = EndedAt();
            Assert.That(end.Reason, Is.EqualTo(RaceWire.EndReason.Finished), "The server's run must finish too, later.");
            Assert.That(end.Tick, Is.GreaterThan(finish), $"The server missed the press on tick {finish} and must still have been running on it.");
            Assert.That(server.Length, Is.EqualTo(end.Tick), "One state for every tick before the server's end, F's among them.");

            foreach (int latency in new[] { 5, 15, 40 })
            {
                var sent = new List<int>();
                ClientPredictor predictor = StartClient(found.ClientLog, int.MaxValue, sent);
                bool tookFinishState = false;
                bool corrected = StepClientToEnd(predictor, server, end, latency, tick =>
                {
                    if (tick == finish - 1)
                    {
                        Assert.That((game.HasFinished, game.Tick), Is.EqualTo((true, finish)), $"latency {latency}: precondition: the client's own run finishes on tick {finish}.");
                        // At the tick that finished it the client had sent `latency` + 1 ticks past the newest state compared:
                        // a step runs its tick before that step's state arrives.
                        Assert.That((predictor.ClientEndTick, predictor.ClientEndLead), Is.EqualTo((finish, latency + 1)), $"latency {latency}: the client's end and its lead then are remembered.");
                        Assert.That(predictor.Corrections, Is.EqualTo(0), $"latency {latency}: every state before F agrees.");
                    }
                    else if (tick == finish)
                    {
                        tookFinishState = true;
                        int caughtUpTo = Math.Min(end.Tick, finish + latency + 1);
                        Assert.That(predictor.Corrections, Is.EqualTo(1), $"latency {latency}: the server's state for F is a correction.");
                        Assert.That(predictor.FirstMismatchTick, Is.EqualTo(finish), $"latency {latency}");
                        Assert.That(predictor.LastComparedTick, Is.EqualTo(finish), $"latency {latency}");
                        Assert.That(predictor.ReplayedTicks, Is.EqualTo(0), $"latency {latency}: no controls past F were taken, so nothing is replayed.");
                        Assert.That((predictor.CatchUps, predictor.CaughtUpTicks), Is.EqualTo((1, caughtUpTo - finish)), $"latency {latency}: the client catches up on live controls until it is as far ahead as when its run ended, or its run ends.");
                        Assert.That(game.Tick, Is.EqualTo(caughtUpTo), $"latency {latency}");
                        Assert.That(sent, Is.EqualTo(TickRange(1, game.Tick)), $"latency {latency}: every tick's controls are sent once and in order, the caught-up ones too.");
                    }
                });
                Assert.That(tookFinishState, Is.True, $"latency {latency}: the server's state for F was never delivered.");
                Assert.That(corrected, Is.False, $"latency {latency}: from the server's state the client runs on as the server did, so the end changes nothing.");
                Assert.That(predictor.Corrections, Is.EqualTo(1), $"latency {latency}");
                Assert.That(predictor.Faulted, Is.False, $"latency {latency}");
                Assert.That((predictor.ServerEnded, predictor.EndTick, predictor.EndReason), Is.EqualTo((true, end.Tick, end.Reason)), $"latency {latency}");
                Assert.That(predictor.StatesCompared, Is.EqualTo(end.Tick), $"latency {latency}: every state the server sent (ticks 0..{end.Tick - 1}) is taken, F's too.");
                Assert.That(EndedAt(), Is.EqualTo(serverEnded), $"latency {latency}: the client's run must end exactly where the server's did (tick, reason, position, progress).");
                Debug.Log($"Net client-only finish: {found.Found}; the server missed tick {finish} and finished on tick {end.Tick}; latency {latency} ticks: the client went back to the server's state {finish} and caught up {predictor.CaughtUpTicks} ticks, ending on tick {game.Tick}.");
            }
        }

        // A correction's replay can be what finishes the client's run, with controls left past the tick it finishes on. The
        // client steered toward the corner pole on D - 1 and away on D during the last swing, which left its rope as it was,
        // and pressed the chain action on F (FindClientOnlyFinish with a swing tick missed): its own run is still going after
        // F. The server missed D (a rope 0.24 m shorter, a faster swing) and F (no press): its state for D corrects the client
        // after the client has run past F, and the replay, from the server's state on the client's own later controls,
        // finishes on F, short of the last tick with controls. Then the server's state for F arrives: the server's
        // run was still going there, so the client goes back to it and runs its remembered controls after F again (they
        // were sent, so they are not taken anew), and ends where the server's run ends.
        [UnityTest, Timeout(300000)]
        public IEnumerator ClientEnd_WhenACorrectionsReplayFinishedBeforeItsLastControls_GoesBackToTheServersStateAndReplaysTheRest()
        {
            yield return Load();
            InputLog log = RecordSwingBotToFinish(RaceTicksLimit, ShortRelease);
            ClientOnlyFinish found = FindClientOnlyFinish(log, game.Tick, true);
            int finish = found.FinishTick;
            int missed = finish - found.MissLead;
            // The state for D arrives once the client has run its own tick F + 2.
            int latency = found.MissLead + 3;
            Assert.That(latency, Is.LessThan(ClientPredictor.Window), "precondition: the predictor must still hold the ticks since D.");
            byte[][] server = RunServerToEnd(found.ClientLog, RaceTicksLimit, found.ServerMisses, out ServerEnd end);
            var serverEnded = EndedAt();
            Assert.That(end.Reason, Is.EqualTo(RaceWire.EndReason.Finished), "The server's run must finish too, later.");
            Assert.That(end.Tick, Is.GreaterThan(finish), $"The server missed the press on tick {finish} and must still have been running on it.");

            var sent = new List<int>();
            ClientPredictor predictor = StartClient(found.ClientLog, int.MaxValue, sent);
            int lastInput = -1;
            int lead = -1;
            int replayedBefore = -1;
            bool tookFinishState = false;
            bool corrected = StepClientToEnd(predictor, server, end, latency, tick =>
            {
                if (tick < missed)
                {
                    Assert.That(predictor.Corrections, Is.EqualTo(0), $"tick {tick}: the server's states before the missed swing tick agree.");
                }
                else if (tick == missed)
                {
                    lastInput = predictor.LastInputTick;
                    lead = predictor.ClientEndLead;
                    Assert.That(predictor.Corrections, Is.EqualTo(1), $"The server's state for the missed swing tick {missed} corrects the client.");
                    Assert.That(predictor.FirstMismatchTick, Is.EqualTo(missed));
                    Assert.That((game.HasFinished, game.Tick), Is.EqualTo((true, finish)), $"The replay from the server's state {missed}, on the client's own later controls, must finish on tick {finish}.");
                    Assert.That(lastInput, Is.GreaterThan(finish), "precondition: the client had controls past F when its replay finished there.");
                    Assert.That((predictor.ClientEndTick, lead), Is.EqualTo((finish, lastInput - missed)), "The replay's end and the lead then are remembered.");
                    Assert.That(predictor.ReplayedTicks, Is.EqualTo(finish - missed), "The replay stops on the tick the run ends.");
                    replayedBefore = predictor.ReplayedTicks;
                }
                else if (tick < finish)
                {
                    Assert.That(predictor.Corrections, Is.EqualTo(1), $"tick {tick}: after the replay the client is on the server's run.");
                }
                else if (tick == finish)
                {
                    tookFinishState = true;
                    // The remembered controls run up to the last one, or until the run ends; live ones only after that.
                    int replayedTo = Math.Min(end.Tick, lastInput);
                    int caughtUpTo = Math.Max(replayedTo, Math.Min(end.Tick, finish + lead));
                    Assert.That(predictor.Corrections, Is.EqualTo(2), $"The server's state for F, past the client's end, is the second correction.");
                    Assert.That(predictor.LastComparedTick, Is.EqualTo(finish));
                    Assert.That(predictor.ReplayedTicks - replayedBefore, Is.EqualTo(replayedTo - finish), "The remembered controls after F are run again.");
                    Assert.That(game.Tick, Is.EqualTo(caughtUpTo));
                    Assert.That(predictor.CaughtUpTicks, Is.EqualTo(caughtUpTo - replayedTo), "Only ticks past the last remembered controls are caught up.");
                    Assert.That(sent, Is.EqualTo(TickRange(1, Math.Max(lastInput, game.Tick))), "No tick's controls are sent twice.");
                }
            });
            Assert.That(tookFinishState, Is.True, "The server's state for F was never delivered.");
            Assert.That(corrected, Is.False, "From the server's state the client runs on as the server did, so the end changes nothing.");
            Assert.That(predictor.Corrections, Is.EqualTo(2));
            Assert.That(predictor.Faulted, Is.False);
            Assert.That((predictor.ServerEnded, predictor.EndTick, predictor.EndReason), Is.EqualTo((true, end.Tick, end.Reason)));
            Assert.That(predictor.StatesCompared, Is.EqualTo(end.Tick));
            Assert.That(EndedAt(), Is.EqualTo(serverEnded), "The client's run must end exactly where the server's did (tick, reason, position, progress).");
            Debug.Log($"Net replay-ended client: {found.Found}; the server missed ticks {missed} and {finish} and finished on tick {end.Tick}; latency {latency} ticks: the state for {missed} replayed the client to a finish on {finish} with controls up to {lastInput}, the state for {finish} put it back on the server's run, ending on tick {game.Tick}.");
        }

        // The catch-up never runs past the limit it was given (RaceClient's target: controls past it are not sent). With the
        // limit on F itself the client, after the server's state for F, stands on that state exactly, though it was
        // `latency` + 1 ticks ahead when its run ended, and takes no controls past F until its next live tick.
        [UnityTest, Timeout(300000)]
        public IEnumerator ClientEnd_CatchingUpAfterTheClientsOwnFinish_StopsAtTheCatchUpLimit()
        {
            yield return Load();
            InputLog log = RecordSwingBotToFinish(RaceTicksLimit, LongRelease);
            ClientOnlyFinish found = FindClientOnlyFinish(log, game.Tick, false);
            int finish = found.FinishTick;
            const int latency = 15;
            byte[][] server = RunServerToEnd(found.ClientLog, RaceTicksLimit, found.ServerMisses, out ServerEnd end);
            var serverEnded = EndedAt();
            Assert.That(end.Tick, Is.GreaterThan(finish), $"The server missed the press on tick {finish} and must still have been running on it.");

            var sent = new List<int>();
            ClientPredictor predictor = StartClient(found.ClientLog, finish, sent);
            bool tookFinishState = false;
            bool corrected = StepClientToEnd(predictor, server, end, latency, tick =>
            {
                if (tick == finish - 1)
                {
                    Assert.That((predictor.ClientEndTick, predictor.ClientEndLead), Is.EqualTo((finish, latency + 1)), "precondition: without the limit the client would catch up past F.");
                }
                else if (tick == finish)
                {
                    tookFinishState = true;
                    Assert.That(predictor.Corrections, Is.EqualTo(1));
                    Assert.That((game.Tick, game.IsRunning), Is.EqualTo((finish, true)), "The catch-up stops at the limit: the client stands on the server's state for F, running.");
                    Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), server[finish]), Is.True, "The client's state is the server's, bit for bit.");
                    Assert.That((predictor.CatchUps, predictor.CaughtUpTicks), Is.EqualTo((0, 0)));
                    Assert.That(predictor.ClientEndTick, Is.EqualTo(-1), "The run is going again; its end is forgotten.");
                    Assert.That(predictor.LastInputTick, Is.EqualTo(finish));
                    Assert.That(sent, Is.EqualTo(TickRange(1, finish)), "No controls past the limit are taken by the catch-up.");
                }
            });
            Assert.That(tookFinishState, Is.True, "The server's state for F was never delivered.");
            Assert.That(corrected, Is.False, "From the server's state the client's next live ticks run as the server's did.");
            Assert.That(predictor.Corrections, Is.EqualTo(1));
            Assert.That(predictor.CaughtUpTicks, Is.EqualTo(0), "Live ticks after a stopped catch-up are not catch-up ticks.");
            Assert.That(EndedAt(), Is.EqualTo(serverEnded), "The client's run must end exactly where the server's did (tick, reason, position, progress).");
            Debug.Log($"Net catch-up limit: {found.Found}; latency {latency} ticks: the catch-up stopped at the limit {finish}; the client then finished on tick {game.Tick} with the server.");
        }

        // ---- a broken prediction stays broken -------------------------------------------------------------

        // A state the predictor refuses (from the future, or older than one already compared) is a broken stream, like an end
        // out of order: the predictor is Faulted with the cause and the tick, refuses everything after, and the refused state
        // leaves the game as it was. Each case starts from its own fresh client.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_AStateThatCannotBeTaken_LeavesThePredictorFaulted()
        {
            yield return Load();
            const int ticks = 60;
            InputLog log = RecordBot(ticks);
            byte[][] truth = RunTruth(log, ticks);

            foreach ((int stateTick, string why) in new[]
            {
                (21, "A state for a tick the client has not run yet."),
                (8, "A state older than the newest compared one."),
            })
            {
                ClientPredictor refused = PredictorAt20(log, truth);
                byte[] stateBefore = SimSnapshotCodec.Encode(game.CaptureSnapshot());
                Assert.Throws<InvalidOperationException>(() => refused.OnServerState(truth[stateTick]), why);
                Assert.That(game.Tick, Is.EqualTo(20), $"state {stateTick}: a refused state must not touch the game.");
                Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), stateBefore), Is.True, $"state {stateTick}: a refused state must leave the game's state as it was.");
                Assert.That(refused.Faulted, Is.True, $"state {stateTick}: a refused state must leave the predictor faulted.");
                string firstCause = refused.FaultReason;
                Assert.That(firstCause, Does.Contain($"tick {stateTick}"), $"state {stateTick}: the fault keeps its cause and tick.");
                var refusedConsume = Assert.Throws<InvalidOperationException>(() => refused.Consume(), $"state {stateTick}: a faulted predictor gives no controls.");
                Assert.That(refusedConsume.Message, Does.Contain(firstCause), $"state {stateTick}: the refusal carries the cause.");
                Assert.Throws<InvalidOperationException>(() => refused.OnServerState(truth[10]), $"state {stateTick}: a faulted predictor compares no more states, not even one in order.");
                Assert.Throws<InvalidOperationException>(() => refused.OnServerEnd(11, RaceWire.EndReason.Failed, log[10]), $"state {stateTick}: a faulted predictor takes no end.");
                Assert.That(refused.FaultReason, Is.EqualTo(firstCause), $"state {stateTick}: later refusals keep the first cause.");
                Assert.That((refused.StatesCompared, refused.LastComparedTick), Is.EqualTo((10, 9)), $"state {stateTick}: nothing after the fault was compared.");
            }
        }

        // R or Enter (ChainRushGame.Update) restarts the run, and StartRun clears the input source, the predictor. A network
        // race has no restart (the server's run goes on), so once the predictor has remembered its run's first state a Clear
        // breaks the prediction instead of starting it over; and nothing lifts a fault, not even another Clear.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_RestartedDuringARace_IsFaultedAndStaysFaulted()
        {
            yield return Load();
            const int ticks = 60;
            InputLog log = RecordBot(ticks);
            byte[][] truth = RunTruth(log, ticks);

            // Made while the game still runs on another source (RaceClient makes it in Begin, before it connects): it hears
            // those ticks too, and setting it and starting the run afterwards is still a start, not a restart.
            activePredictor?.Detach();
            var early = new ClientPredictor(game, new InputReplay(log));
            activePredictor = early;
            var other = new InputReplay(log);
            game.SetInputSource(other);
            game.StartRun();
            for (int i = 0; i < 5; i++) game.StepTick(other);
            game.SetInputSource(early);
            game.StartRun();
            early.AfterTick();
            Assert.That(early.Faulted, Is.False, "Ticks run on another source before the predictor was set are not its run.");

            ClientPredictor predictor = PredictorAt20(log, truth);
            game.StartRun();
            Assert.That(predictor.Faulted, Is.True, "A restart in the middle of a network race must break the prediction.");
            string cause = predictor.FaultReason;
            Assert.That(cause, Does.Contain("restart").And.Contain("tick 20"), "The fault says what happened and where the run was.");
            Assert.That((predictor.LastInputTick, predictor.LastComparedTick, predictor.StatesCompared), Is.EqualTo((20, 9, 10)), "The broken prediction is kept as it was, not cleared.");
            Assert.That(game.IsRunning, Is.True, "precondition: the restarted run is going, so a step would ask for controls.");
            var onConsume = Assert.Throws<InvalidOperationException>(() => game.StepTick(predictor), "A tick on a restarted network race must not run quietly.");
            Assert.That(onConsume.Message, Does.Contain(cause), "The refusal carries the cause.");
            Assert.Throws<InvalidOperationException>(() => predictor.OnServerState(truth[10]), "A faulted predictor compares no more states.");

            predictor.Clear();
            game.SetInputSource(predictor);
            Assert.That((predictor.Faulted, predictor.FaultReason), Is.EqualTo((true, cause)), "Nothing lifts the fault, and the first cause stays.");
        }

        // A correction that arrives while the client stands paused (RaceClient pauses the run on its last tick and waits for the
        // server's last states) moves the runner from where it is drawn, the state of the paused tick, not from the origin.
        [UnityTest, Timeout(180000)]
        public IEnumerator Client_ACorrectionWhilePaused_MeasuresTheJoltFromWhereTheRunnerStands()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            int dropTick = BiggestSteerChange(log, 600, 1000);
            byte[][] server = RunServer(log, BotTicks, dropTick, out _);
            const int latency = 15;
            ClientPredictor predictor = StartClient(log);
            for (int step = 1; step <= dropTick + latency; step++)
            {
                game.StepTick(predictor);
                int arrived = step - latency;
                if (arrived >= 0 && arrived < dropTick) predictor.OnServerState(server[arrived]);
            }
            Assert.That(predictor.Corrections, Is.EqualTo(0), "precondition: every state before the missed input agrees.");
            game.TogglePause();
            Assert.That(game.IsPaused, Is.True);
            Vector3 drawn = player.transform.position;

            Assert.That(predictor.OnServerState(server[dropTick]), Is.True, "The missed input's state is a correction.");
            Assert.That((game.IsRunning, game.Tick), Is.EqualTo((true, dropTick + latency)), "The replay runs up to the last tick with controls.");
            Vector3 after = game.CaptureSnapshot().Position;
            float expected = Vector3.Distance(drawn, after);
            Assert.That(Vector3.Distance(Vector3.zero, after), Is.Not.EqualTo(expected), "precondition: a jolt measured from the origin must be told apart.");
            Assert.That(predictor.LargestJolt, Is.EqualTo(expected), "The jolt is measured from where the paused runner stood.");
            Debug.Log($"Net paused correction: missed input at tick {dropTick}, corrected while paused at tick {dropTick + latency}; jolt {predictor.LargestJolt:F4} m (from the origin it would read {Vector3.Distance(Vector3.zero, after):F4} m).");
        }

        // ---- helpers -------------------------------------------------------------------------------

        private IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Fail("Spike tests require the Unity Editor.");
            yield break;
#endif
            game = null;
            player = null;
            circuit = null;
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.TryGetComponent(out ChainRushGame g)) game = g;
                if (root.TryGetComponent(out RunnerMotor p)) { player = p; grapple = p.GetComponent<GrappleController>(); }
                if (root.TryGetComponent(out CircuitRace c)) circuit = c;
            }
            Assert.That(game, Is.Not.Null);
            yield return null;
        }

        private InputLog RecordBot(int ticks)
        {
            var log = new InputLog();
            var recorder = new InputRecorder(new CircuitBot(game, player, grapple, circuit), log);
            Time.timeScale = 0f;
            game.SetInputSource(recorder);
            game.StartRun();
            while (game.IsRunning && game.Tick < ticks) game.StepTick(recorder);
            Assert.That(game.IsRunning, Is.True, $"The bot's run ended at tick {game.Tick}.");
            Assert.That(log.Count, Is.GreaterThanOrEqualTo(ticks));
            return log;
        }

        // The state after t ticks, for t = 0..ticks, of a run on this source.
        private byte[][] RunWith(IInputSource source, int ticks)
        {
            var states = new byte[ticks + 1][];
            Time.timeScale = 0f;
            game.SetInputSource(source);
            game.StartRun();
            states[0] = SimSnapshotCodec.Encode(game.CaptureSnapshot());
            for (int t = 1; t <= ticks; t++)
            {
                game.StepTick(source);
                Assert.That(game.IsRunning, Is.True, $"The run ended at tick {game.Tick}.");
                states[t] = SimSnapshotCodec.Encode(game.CaptureSnapshot());
            }
            return states;
        }

        private byte[][] RunTruth(InputLog log, int ticks) => RunWith(new InputReplay(log), ticks);

        // The server's run: every input but dropTick arrives in time (0 = none dropped), the dropped one afterwards.
        private byte[][] RunServer(InputLog log, int ticks, int dropTick, out ServerInputBuffer buffer)
        {
            activeBuffer?.Detach();
            buffer = new ServerInputBuffer(game);
            activeBuffer = buffer;
            var states = new List<byte[]>(ticks + 1);
            buffer.StateReady += bytes => states.Add(bytes);
            Time.timeScale = 0f;
            game.SetInputSource(buffer);
            game.StartRun();
            buffer.AfterTick();
            for (int t = 1; t <= ticks; t++)
            {
                // Each right before its tick: the buffer takes only ServerInputBuffer.Window ticks ahead.
                if (t != dropTick) buffer.Receive(t, log[t - 1]);
                game.StepTick(buffer);
            }
            if (dropTick > 0) buffer.Receive(dropTick, log[dropTick - 1]);
            Assert.That(states.Count, Is.EqualTo(ticks + 1));
            return states.ToArray();
        }

        // A buffer on a run that has just started. `start` is the run's state then, for ConsumeAt.
        private ServerInputBuffer StartBuffer(out SimSnapshot start)
        {
            activeBuffer?.Detach();
            var buffer = new ServerInputBuffer(game);
            activeBuffer = buffer;
            Time.timeScale = 0f;
            game.SetInputSource(buffer);
            game.StartRun();
            start = game.CaptureSnapshot();
            return buffer;
        }

        // What the buffer hands out for a tick. The game is only put on that tick, not run to it: its tick is all Consume reads.
        private TickInput ConsumeAt(ServerInputBuffer buffer, in SimSnapshot start, int tick)
        {
            game.RestoreSnapshot(new SimSnapshot(tick, start.Racer, start.Position, start.Circuit));
            return buffer.Consume();
        }

        // An input that tells which tick it was made for (up to 4096, exactly), with a press that a missed tick must not repeat.
        private static TickInput NumberedInput(int tick) => new TickInput(tick / 4096f, true, false, true);

        // How many of `messages` messages at one time the guard takes.
        private static int TakenOf(ClientGuard guard, int messages, double now)
        {
            int taken = 0;
            for (int i = 0; i < messages; i++) if (guard.TryTake(now)) taken++;
            return taken;
        }

        private static void AssertRefused(byte[] bytes, int length, string what)
        {
            bool taken = RaceWire.TryDecodeInputs(bytes, length, new TickInput[RaceWire.MaxInputs], out int newest, out int count, out string problem);
            Assert.That(taken, Is.False, $"{what} must be refused.");
            Assert.That(problem, Is.Not.Null.And.Not.Empty, $"{what} must be refused with a reason.");
            Assert.That((newest, count), Is.EqualTo((0, 0)), what);
        }

        private static byte[] With(byte[] bytes, int at, byte value)
        {
            var changed = (byte[])bytes.Clone();
            changed[at] = value;
            return changed;
        }

        // An input message with another newest tick.
        private static byte[] WithTick(byte[] message, int newestTick)
        {
            var changed = (byte[])message.Clone();
            BitConverter.GetBytes(newestTick).CopyTo(changed, 0);
            return changed;
        }

        // The client's run with the server's states arriving `latency` ticks late (null: never). Returns the client's
        // state after each tick as the client held it at the end of that tick.
        private byte[][] RunClient(InputLog log, int ticks, byte[][] server, int latency, out ClientPredictor predictor, int deliverBelow = int.MaxValue)
        {
            activePredictor?.Detach();
            predictor = new ClientPredictor(game, new InputReplay(log));
            activePredictor = predictor;
            var states = new byte[ticks + 1][];
            Time.timeScale = 0f;
            game.SetInputSource(predictor);
            game.StartRun();
            predictor.AfterTick();
            states[0] = SimSnapshotCodec.Encode(game.CaptureSnapshot());
            for (int t = 1; t <= ticks; t++)
            {
                game.StepTick(predictor);
                Assert.That(game.IsRunning, Is.True, $"The run ended at tick {game.Tick}.");
                if (server != null && t - latency >= 0 && t - latency < deliverBelow) predictor.OnServerState(server[t - latency]);
                states[t] = SimSnapshotCodec.Encode(game.CaptureSnapshot());
            }
            return states;
        }

        // A fresh client 10 ticks into the log, with no server state compared.
        private ClientPredictor PredictorAt10(InputLog log)
        {
            activePredictor?.Detach();
            var predictor = new ClientPredictor(game, new InputReplay(log));
            activePredictor = predictor;
            Time.timeScale = 0f;
            game.SetInputSource(predictor);
            game.StartRun();
            predictor.AfterTick();
            for (int i = 0; i < 10; i++) game.StepTick(predictor);
            return predictor;
        }

        // A fresh client 20 ticks into the log, with the server's states for ticks 0..9 compared (all the truth's).
        private ClientPredictor PredictorAt20(InputLog log, byte[][] truth)
        {
            activePredictor?.Detach();
            var predictor = new ClientPredictor(game, new InputReplay(log));
            activePredictor = predictor;
            Time.timeScale = 0f;
            game.SetInputSource(predictor);
            game.StartRun();
            predictor.AfterTick();
            for (int i = 0; i < 20; i++) game.StepTick(predictor);
            for (int t = 0; t <= 9; t++) predictor.OnServerState(truth[t]);
            Assert.That((game.Tick, predictor.LastComparedTick, predictor.Faulted), Is.EqualTo((20, 9, false)));
            return predictor;
        }

        // The bot's run to the finish of the race, recorded; the game is left finished.
        private InputLog RecordBotToFinish(int maxTicks)
        {
            var log = new InputLog();
            var recorder = new InputRecorder(new CircuitBot(game, player, grapple, circuit), log);
            Time.timeScale = 0f;
            game.SetInputSource(recorder);
            game.StartRun();
            while (game.IsRunning && game.Tick < maxTicks) game.StepTick(recorder);
            Assert.That(game.HasFinished, Is.True, $"The bot's run did not finish within {maxTicks} ticks: tick {game.Tick}, failed {game.HasFailed}.");
            Assert.That(log.Count, Is.GreaterThanOrEqualTo(game.Tick));
            return log;
        }

        // A tick whose input, when the server misses it, makes the server's run fall and be put back on the track: a press of
        // the primary control (a jump or a grapple) that the repeated input of the tick before loses. Each press is tried from
        // the truth's state before it; respawnTick is the tick the run was put back on.
        private int FindRespawningDrop(InputLog log, byte[][] truth, out int respawnTick)
        {
            Time.timeScale = 0f;
            var tried = new System.Text.StringBuilder();
            for (int d = 3; d < BotTicks; d++)
            {
                if (!log[d - 1].PrimaryPressed || log[d - 2].PrimaryPressed) continue;
                var source = new TickReplay(game, log, d);
                game.RestoreSnapshot(SimSnapshotCodec.Decode(truth[d - 1]));
                while (game.IsRunning && !player.IsRespawning && game.Tick < BotTicks) game.StepTick(source);
                tried.Append($" {d}:{(player.IsRespawning ? "fell" : "ran")}@{game.Tick}");
                if (player.IsRespawning)
                {
                    respawnTick = game.Tick;
                    return d;
                }
            }
            Assert.Fail($"No single missed press makes the run fall within {BotTicks} ticks. Presses tried (tick:outcome@last tick):{tried}");
            respawnTick = -1;
            return -1;
        }

        private static int RespawnHoldOf(byte[] state) => SimSnapshotCodec.Decode(state).Racer.RespawnHoldTicks;

        // ---- finish cases: the levers (R4b) ---------------------------------------------------------------
        //
        // A run finishes on the tick the lap counter's progress reaches the race length (LapCounter.Update, CircuitRace.Step,
        // ChainRushGame.RunTick), by however far it passed the line on that tick. For the client and the server to split on
        // one tick's controls, that tick's controls must move the runner by more than the margin. Until R4b drift was the
        // lever (it slowed a grounded runner for the ticks it was held); drift is gone, and steering moves the runner along
        // the track by far less than a millimetre in one tick. These searches use the slingshot instead: a press of the chain
        // action with a gauge slot fires it and speeds the runner up on that very tick by about 0.02 to 0.03 m.
        // The gauge comes from the run itself: PoleSwingBot swings every arc (35 m swung = one slot), so the gauge is full
        // after the first arc and again after the last, and it lets go releaseMargin before each arc ends, so the finish line
        // (the end of the last arc) is crossed running, where a slingshot has its effect.
        // Where the run is when it reaches the line is tuned by two ticks of rope: during the last swing, steering toward the
        // pole on two ticks shortens the rope by 0.24 m, and the swing runs about 0.6 % faster for the rest of it (about
        // 1.2 mm further a tick). Trying that tweak at TuneTicks places, one tick apart, moves the margin in steps far finer
        // than the lever, over more than one tick's travel. The search is bounded by this fixed set of tries, not by the
        // clock, so its outcome does not depend on the machine; the test's Timeout guards the wall clock.

        // How far before each arc's end PoleSwingBot lets go: far enough for a slingshot pressed shortly before the finish
        // line to find the runner off the pole, for the searches that fire one there. Less than an arc (R4c 2026-10-18:
        // R22 quarter turns, 34.6 m), or the bot never hooks a pole.
        private const float LongRelease = 12f;
        // Just before the end: a swing that lasts until shortly before the finish line, for the searches that need the server's
        // run to differ from the client's within a few hundred ticks of it, or a slingshot to run on through the swing.
        private const float ShortRelease = 4f;
        // The rope tweak's places: its second tick on each of the last TuneTicks swing ticks before the release.
        private const int TuneTicks = 240;
        // ChainRushCircuit.unity's runner (2026-10-19): slingPullTime 0.4 s + slingCarryTime 2.6 s. A press while a
        // slingshot runs does nothing, so a press on the slingshot's last tick does nothing and the same press one tick later
        // fires a new one.
        private const int SlingTicks = 150;
        // The farthest a missed tick may be before the finish in FindClientOnlyFinish(missFirst): the client's predictor keeps
        // ClientPredictor.Window ticks, and the test delivers the state for the missed tick after the client has run past
        // the finish (a latency a little over this).
        private const int MaxMissLead = 250;
        // How hard SwingBotFrom's rope tweak steers. Since a slingshot speeds a swing up (2026-10-19 "C"), a full tweak in the
        // slingshot-shortened last swing moved the finish about 11 mm per tick of its place, more than the lever (the second
        // slingshot's first tick, 3 to 6 mm), so the search stepped over every fit; a gentler tweak steps finer.
        private const float SwingTweakSteer = 0.15f;

        // The circuit bot, plus the swing key: in an arc with more than releaseMargin of it ahead, a corner pole in reach is
        // hooked and held, with no steering while swinging (steering works the rope, so it keeps its length); with
        // releaseMargin or less of the arc left the key is let go and the circuit bot runs on. Reads only the game, so it can
        // go on from a restored snapshot.
        private sealed class PoleSwingBot : IInputSource
        {
            private readonly ChainRushGame game;
            private readonly RunnerMotor player;
            private readonly CircuitBot driver;
            private readonly float releaseMargin;

            public PoleSwingBot(ChainRushGame game, RunnerMotor player, GrappleController grapple, CircuitRace circuit, float releaseMargin)
            {
                this.game = game;
                this.player = player;
                this.releaseMargin = releaseMargin;
                driver = new CircuitBot(game, player, grapple, circuit);
            }

            public void Poll() { }
            public void Clear() { }

            public TickInput Consume()
            {
                TickInput driven = driver.Consume();
                double s = game.Track.Project(player.transform.position).S;
                bool inArc = game.Track.FrameAt(s).Curvature != 0f && game.Track.FrameAt(s + releaseMargin).Curvature != 0f;
                bool swinging = player.IsSwinging;
                bool press = !swinging && inArc && player.TryFindPole(out _);
                bool hold = swinging ? inArc : press;
                float steer = swinging || press ? 0f : driven.Steer;
                return new TickInput(steer, driven.PrimaryPressed, false, hold, false, press);
            }
        }

        // PoleSwingBot's run to the finish of the race, recorded; the game is left finished.
        private InputLog RecordSwingBotToFinish(int maxTicks, float releaseMargin)
        {
            var log = new InputLog();
            var recorder = new InputRecorder(new PoleSwingBot(game, player, grapple, circuit, releaseMargin), log);
            Time.timeScale = 0f;
            game.SetInputSource(recorder);
            game.StartRun();
            while (game.IsRunning && game.Tick < maxTicks) game.StepTick(recorder);
            Assert.That(game.HasFinished, Is.True, $"The swing bot's run did not finish within {maxTicks} ticks: tick {game.Tick}, failed {game.HasFailed}.");
            Assert.That(game.Racer.Gauge, Is.EqualTo(RacerState.MaxGauge), "The swings must have filled the gauge.");
            return log;
        }

        // A recorded run's states: [t] is the state after tick t (the one tick t + 1 starts from), for t = from .. finish - 1.
        private byte[][] StatesBefore(InputLog log, int finish, int from)
        {
            var states = new byte[finish][];
            var replay = new InputReplay(log);
            Time.timeScale = 0f;
            game.SetInputSource(replay);
            game.StartRun();
            while (game.IsRunning && game.Tick < finish)
            {
                if (game.Tick >= from) states[game.Tick] = SimSnapshotCodec.Encode(game.CaptureSnapshot());
                game.StepTick(replay);
            }
            Assert.That((game.HasFinished, game.Tick), Is.EqualTo((true, finish)), "Replaying the recorded log must finish where the recording did.");
            return states;
        }

        // The last tick of the recorded run's last swing before the finish (the tick it ended on), from its states.
        private static int LastSwingTick(byte[][] states, int from, int finish)
        {
            for (int t = finish - 1; t > from; t--)
                if (SimSnapshotCodec.Decode(states[t - 1]).Racer.SwingTicks > 0 && SimSnapshotCodec.Decode(states[t]).Racer.SwingTicks == 0) return t;
            Assert.Fail($"The recorded run has no swing that ends between ticks {from} and {finish}.");
            return -1;
        }

        // +1 when the pole of the swing in `state` is on the runner's right (steer +1 is the key toward it), -1 when on its left.
        private static float PoleSide(byte[] state)
        {
            SimSnapshot s = SimSnapshotCodec.Decode(state);
            Assert.That(s.Racer.SwingTicks, Is.GreaterThan(0), $"The runner is not swinging after tick {s.Tick}.");
            float radians = s.Racer.Heading * Mathf.Deg2Rad;
            var right = new Vector3(Mathf.Cos(radians), 0f, -Mathf.Sin(radians));
            return Vector3.Dot(s.Racer.SwingCenter - s.Position, right) >= 0f ? 1f : -1f;
        }

        private static TickInput WithSteer(in TickInput x, float steer) =>
            new TickInput(steer, x.PrimaryPressed, x.ReleasePressed, x.SwingHeld, x.ChainActionPressed, x.SwingPressed);

        private static TickInput WithChainPress(in TickInput x) =>
            new TickInput(x.Steer, x.PrimaryPressed, x.ReleasePressed, x.SwingHeld, true, x.SwingPressed);

        // `log` as a log of `length` ticks (idle past its end, as InputReplay gives), with tick t's input changed by edit(t, input).
        private static InputLog Edited(InputLog log, int length, Func<int, TickInput, TickInput> edit)
        {
            var copy = new InputLog();
            for (int t = 1; t <= length; t++) copy.Add(edit(t, t <= log.Count ? log[t - 1] : default));
            return copy;
        }

        // The log with the rope tweak on ticks tick - 1 and tick: steer toward the pole (side, PoleSide) on both, or with
        // `undo` toward it on tick - 1 and away from it on tick, which leaves the rope as it was.
        private static InputLog Tweaked(InputLog log, int length, int tick, float side, bool undo) =>
            Edited(log, length, (t, x) => t == tick - 1 ? WithSteer(x, side) : t == tick ? WithSteer(x, undo ? -side : side) : x);

        // From `state`, the run on `log` until it ends (or maxTicks): the tick it finished on, or -1 when it did not finish.
        private int FinishFrom(byte[] state, InputLog log, int maxTicks)
        {
            var source = new LogAtTick(game, log);
            game.RestoreSnapshot(SimSnapshotCodec.Decode(state));
            while (game.IsRunning && game.Tick < maxTicks) game.StepTick(source);
            return game.HasFinished ? game.Tick : -1;
        }

        // From `state`, the run on `log` up to tick `tick` (the state tick + 1 starts from); null if the run ended first.
        private byte[] StateAfter(byte[] state, InputLog log, int tick)
        {
            var source = new LogAtTick(game, log);
            game.RestoreSnapshot(SimSnapshotCodec.Decode(state));
            while (game.IsRunning && game.Tick < tick) game.StepTick(source);
            return game.IsRunning && game.Tick == tick ? SimSnapshotCodec.Encode(game.CaptureSnapshot()) : null;
        }

        // Whether a chain press in `state` fires the slingshot: a whole slot, no slingshot running, and, unless swinging is
        // allowed, not swinging (a slingshot on a swing speeds the swing up instead, 2026-10-19 "C").
        private static bool SlingReady(byte[] state, bool swingAllowed = false)
        {
            RacerState.Snapshot racer = SimSnapshotCodec.Decode(state).Racer;
            return racer.SlingTicks == 0 && racer.Gauge >= 1f && (swingAllowed || racer.SwingTicks == 0);
        }

        // The client's controls for FindFinishReplayCase: `tuned` up to P - 1, then PoleSwingBot (ShortRelease) run on from
        // `state` (the state before P) so that it hooks the last pole wherever the slingshot has taken the runner, with the
        // chain pressed on P and on F - 1 and the rope tweak (toward the pole, SwingTweakSteer) on the swing's ticks tweakIndex - 1 and
        // tweakIndex (counted from its hook, RacerState.SwingTicks; 0: none); recorded until 64 ticks past F. beforeF is the
        // state F starts from, or null when the run ended first.
        // The tweak goes by the swing's own ticks, not the recording's tick numbers: since a slingshot speeds a swing up
        // (2026-10-19 "C"), the slingshot fired on P shortens the last swing, and ticks taken from the recorded swing could
        // land after this one ended, where the tweak does nothing (gate 2026-10-19: every Q gave the same results).
        private InputLog SwingBotFrom(byte[] state, InputLog tuned, int p, int f, int tweakIndex, out byte[] beforeF)
        {
            var client = new InputLog();
            for (int t = 1; t < p; t++) client.Add(tuned[t - 1]);
            var bot = new PoleSwingBot(game, player, grapple, circuit, ShortRelease);
            game.RestoreSnapshot(SimSnapshotCodec.Decode(state));
            beforeF = null;
            while (game.IsRunning && game.Tick < f + 64)
            {
                int t = game.Tick + 1;
                if (t == f) beforeF = SimSnapshotCodec.Encode(game.CaptureSnapshot());
                TickInput x = bot.Consume();
                int swingTick = game.Racer.SwingTicks;
                if (tweakIndex > 0 && swingTick > 0 && (swingTick == tweakIndex - 1 || swingTick == tweakIndex))
                    x = WithSteer(x, SwingTweakSteer * PoleSide(SimSnapshotCodec.Encode(game.CaptureSnapshot())));
                if (t == p || t == f - 1) x = WithChainPress(x);
                client.Add(x);
                StepOn(x);
            }
            return client;
        }

        // A finish the client has to be corrected to: the server finishes on tick F on the controls of the tick before (it
        // missed F's), the client's own controls for F keep its run going. The lever: the client pressed the chain action on
        // P = F - SlingTicks, which fired a slingshot ending on F - 1, and again on F - 1, which did nothing (the slingshot was
        // still running); the server repeats that press on F, where it fires a second slingshot. A slingshot (SlingTicks)
        // lasts longer than the last swing (an R22 quarter turn), so P comes before the last corner and the slingshot moves
        // where the runner gets there: from P on, the client's controls are PoleSwingBot's run on from that state
        // (SwingBotFrom), which hooks the pole wherever the runner is. With the rope tweaked on Q - 1 and Q of the last
        // swing (none first, then Q = R - 1, R - 2, .. back to the hook, for R the release), and P tried from early to
        // late, the client's own F must keep its run going while the server's repeated press finishes it on F.
        // Since 2026-12-23 the server repeats only what was held (ServerInputBuffer.HeldOnly), so there is no repeated press
        // and this search finds nothing until it is given another lever (NetEndReplay, M7 batch 3).
        // Deterministic: Q, then P in order; the first fit is taken. Returns the client's log; F and a description come out.
        // Fails with every case tried when none fits.
        private InputLog FindFinishReplayCase(InputLog log, int recordedFinish, out int endTick, out string found)
        {
            Time.timeScale = 0f;
            // Measured for the log line only; never part of the judgement.
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var tried = new System.Text.StringBuilder();
            int from = recordedFinish - TuneTicks - 600;
            byte[][] states = StatesBefore(log, recordedFinish, from);
            int release = LastSwingTick(states, from, recordedFinish);
            int hooked = release;
            while (hooked > from && SimSnapshotCodec.Decode(states[hooked - 1]).Racer.SwingTicks > 0) hooked--;
            int length = recordedFinish + 64;
            for (int q = 0; q <= TuneTicks && (q == 0 || release - q - 2 >= hooked); q++)
            {
                int tweak = q == 0 ? 0 : release - q;
                int startTick = q == 0 ? release : tweak - 2;
                byte[] tunedStart = states[startTick];
                InputLog tuned = q == 0 ? log : Tweaked(log, length, tweak, PoleSide(tunedStart), false);
                int tunedFinish = FinishFrom(tunedStart, tuned, RaceTicksLimit);
                if (tunedFinish < 0)
                {
                    tried.Append($" Q{tweak}:ran");
                    continue;
                }
                tried.Append($" Q{tweak}:fin@{tunedFinish}[");
                // The first slingshot gains the runner up to some 60 ticks when it fires before the last corner, nothing when it
                // runs out inside the last swing.
                int firstP = tunedFinish - SlingTicks - 60, lastP = tunedFinish - SlingTicks + 2;
                // The tuned run's state before each P in turn, one tick on from the last. Before the tweak it is the recording's.
                byte[] beforeP = firstP - 1 <= startTick ? states[firstP - 1] : StateAfter(tunedStart, tuned, firstP - 1);
                for (int p = firstP; p <= lastP && beforeP != null; p++)
                {
                    int f = p + SlingTicks;
                    int press = p;
                    byte[] here = beforeP;
                    game.RestoreSnapshot(SimSnapshotCodec.Decode(here));
                    StepOn(tuned[p - 1]);
                    beforeP = game.IsRunning ? SimSnapshotCodec.Encode(game.CaptureSnapshot()) : null;
                    if (!SlingReady(here, true))
                    {
                        tried.Append($" P{p}:not-ready");
                        continue;
                    }
                    // The tweak's place within the swing: as far from the hook as it is in the recorded swing.
                    InputLog client = SwingBotFrom(here, tuned, press, f, q == 0 ? 0 : tweak - hooked + 1, out byte[] beforeF);
                    if (beforeF == null)
                    {
                        tried.Append($" P{p}:ends<{f}");
                        continue;
                    }
                    if (!SlingReady(beforeF))
                    {
                        tried.Append($" P{p}:F-not-ready");
                        continue;
                    }
                    TickInput repeated = ServerInputBuffer.HeldOnly(client[f - 2]);
                    TickInput own = client[f - 1];
                    bool ownEnds = EndsOnNextTick(beforeF, own, out _, out double ownPast);
                    bool serverEnds = EndsOnNextTick(beforeF, repeated, out RaceWire.EndReason serverReason, out double serverPast);
                    if (ownEnds || !serverEnds || serverReason != RaceWire.EndReason.Finished)
                    {
                        tried.Append($" P{p}:C{ownPast:+0.000;-0.000},A{serverPast:+0.000;-0.000}");
                        continue;
                    }
                    endTick = f;
                    found = $"rope tweak {(q == 0 ? "none" : $"on the last swing's ticks {tweak - hooked}-{tweak - hooked + 1}")}, chain presses on ticks {p} and {f - 1}: on tick {f} the server's repeated press fires a second slingshot and finishes {serverPast:F5} m past the line, the client's own controls leave it {-ownPast:F5} m short (search {watch.Elapsed.TotalSeconds:F1} s)";
                    return client;
                }
                tried.Append(" ]");
            }
            Assert.Fail($"No case fits: with the rope tweak on none of the swing ticks from the hook on tick {hooked} to the release on tick {release}, and the chain presses tried, does the server's repeated press finish the race on a tick the client's own controls do not (recorded finish {recordedFinish}).\n" +
                        $"Cases (Q tick:finish[P tick: C/A = the client's own / the server's repeated controls on F, +/- metres past the line]; search {watch.Elapsed.TotalSeconds:F1} s):{tried}");
            endTick = -1;
            found = null;
            return null;
        }

        // A run whose finish only the client sees, found by FindClientOnlyFinish.
        private struct ClientOnlyFinish
        {
            // The client's controls from tick 1, long enough to run past the finish (idle past the recorded log).
            public InputLog ClientLog;
            // F: the client's run, from the server's state before F, finishes on F; the server's run does not.
            public int FinishTick;
            // F - D, for D the first tick the server missed (missFirst); 0 when it missed only F.
            public int MissLead;
            // The ticks whose controls the server misses (and runs on the controls before): F, and D when asked for.
            public int[] ServerMisses;
            public string Found;
        }

        // A finish only the client sees: the mirror of FindFinishReplayCase. The client pressed the chain action on F and the
        // slingshot carried it over the line on F; the server missed F's controls, ran F on the tick before's (no press) and
        // stays short of the line. Tuned by the rope tweak on two ticks of the last swing (none first, then ending on R - 1,
        // R - 2, ..): F is the tick before the one the tuned run finishes on, and the press must carry it over.
        // With missFirst, the server also missed a tick D of the last swing (ShortRelease: the swing lasts until shortly
        // before the finish). The client steered toward the pole on D - 1 and away from it on D, which leaves its rope as it
        // was; the server ran D on D - 1's controls, so its rope is 0.24 m shorter and its swing faster for the rest of it. The
        // client, corrected from the server's state for D with its own later controls, must finish on F (its press carries it
        // over, the server's repeated controls of F - 1 do not), while its own run (the rope as it was) must not finish on F.
        // The client's own run is the recorded one whatever D is, so F is tried one and two ticks before its finish. D is
        // tried from the release back (the longer the faster rope runs, the farther ahead the server's run is), at most
        // MaxMissLead ticks before F. Deterministic: in order; the first fit is taken. Fails with every case tried when none fits.
        private ClientOnlyFinish FindClientOnlyFinish(InputLog log, int recordedFinish, bool missFirst)
        {
            Time.timeScale = 0f;
            // Measured for the log line only; never part of the judgement.
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var tried = new System.Text.StringBuilder();
            int from = recordedFinish - TuneTicks - 600;
            byte[][] states = StatesBefore(log, recordedFinish, from);
            int release = LastSwingTick(states, from, recordedFinish);
            int length = recordedFinish + 64;

            for (int q = 0; q <= TuneTicks; q++)
            {
                // missFirst: q counts the missed tick D back from the release instead of placing the rope tweak.
                if (missFirst && q == 0) continue;
                int tick = q == 0 ? 0 : release - q;
                byte[] start = states[q == 0 ? release : tick - 2];
                InputLog tuned = q == 0 ? log : Tweaked(log, length, tick, PoleSide(start), missFirst);
                int tunedFinish = FinishFrom(start, tuned, RaceTicksLimit);
                if (tunedFinish < 0)
                {
                    tried.Append($" {tick}:ran");
                    continue;
                }
                if (missFirst && tunedFinish - 1 - tick > MaxMissLead)
                {
                    tried.Append($" {tick}:lead{tunedFinish - 1 - tick}");
                    break;
                }
                tried.Append($" {tick}:fin@{tunedFinish}[");
                for (int back = 1; back <= (missFirst ? 2 : 1); back++)
                {
                    int f = tunedFinish - back;
                    InputLog client = Edited(tuned, length, (t, x) => t == f ? WithChainPress(x) : x);
                    byte[] beforeF = StateAfter(start, client, f - 1);
                    if (beforeF == null || !SlingReady(beforeF))
                    {
                        tried.Append($" F{f}:not-ready");
                        continue;
                    }
                    TickInput repeated = ServerInputBuffer.HeldOnly(client[f - 2]);
                    TickInput own = client[f - 1];
                    if (!missFirst)
                    {
                        bool serverEnds = EndsOnNextTick(beforeF, repeated, out _, out double serverPast);
                        bool clientEnds = EndsOnNextTick(beforeF, own, out RaceWire.EndReason clientReason, out double clientPast);
                        if (serverEnds || !clientEnds || clientReason != RaceWire.EndReason.Finished)
                        {
                            tried.Append($" F{f}:A{serverPast:+0.000;-0.000},C{clientPast:+0.000;-0.000}");
                            continue;
                        }
                        return new ClientOnlyFinish
                        {
                            ClientLog = client,
                            FinishTick = f,
                            MissLead = 0,
                            ServerMisses = new[] { f },
                            Found = $"rope tweak {(q == 0 ? "none" : $"on ticks {tick - 1}-{tick}")}, chain press on tick {f}: the server's repeated controls leave it {-serverPast:F5} m short of the line and the client's own carry it {clientPast:F5} m past (search {watch.Elapsed.TotalSeconds:F1} s)",
                        };
                    }

                    // The client's own run (rope as it was) must not finish on F, press and all.
                    bool ownEnds = EndsOnNextTick(beforeF, own, out _, out double ownPast);
                    if (ownEnds)
                    {
                        tried.Append($" F{f}:own{ownPast:+0.000;-0.000}");
                        continue;
                    }
                    // The server's run: D on D - 1's controls (missed), then the client's up to F - 1.
                    byte[] clientAtD = StateAfter(start, client, tick);
                    game.RestoreSnapshot(SimSnapshotCodec.Decode(StateAfter(start, client, tick - 1)));
                    StepOn(ServerInputBuffer.HeldOnly(client[tick - 2]));
                    byte[] serverAtD = SimSnapshotCodec.Encode(game.CaptureSnapshot());
                    if (SimSnapshotCodec.SameState(serverAtD, clientAtD))
                    {
                        tried.Append($" F{f}:same@D");
                        continue;
                    }
                    byte[] serverBeforeF = StateAfter(serverAtD, client, f - 1);
                    if (serverBeforeF == null || !SlingReady(serverBeforeF))
                    {
                        tried.Append($" F{f}:srv-not-ready");
                        continue;
                    }
                    bool serverEndsOnF = EndsOnNextTick(serverBeforeF, repeated, out _, out double srvPast);
                    bool replayEnds = EndsOnNextTick(serverBeforeF, own, out RaceWire.EndReason replayReason, out double replayPast);
                    if (serverEndsOnF || !replayEnds || replayReason != RaceWire.EndReason.Finished)
                    {
                        tried.Append($" F{f}:own{ownPast:+0.000},A{srvPast:+0.000;-0.000},C{replayPast:+0.000;-0.000}");
                        continue;
                    }
                    return new ClientOnlyFinish
                    {
                        ClientLog = client,
                        FinishTick = f,
                        MissLead = f - tick,
                        ServerMisses = new[] { tick, f },
                        Found = $"the server missed tick {tick} of the last swing (its rope 0.24 m shorter than the client's from there) and the chain press on tick {f}: the client's own run stays {-ownPast:F5} m short on F, the server's repeated controls {-srvPast:F5} m short, and the client corrected from the server's state is carried {replayPast:F5} m past (search {watch.Elapsed.TotalSeconds:F1} s)",
                    };
                }
                tried.Append(" ]");
            }
            Assert.Fail($"No case fits{(missFirst ? " (the server also missing a tick of the last swing)" : "")}: tried the last {TuneTicks} swing ticks before the release on tick {release} (recorded finish {recordedFinish}).\n" +
                        $"Cases (tick:finish[F tick: A = the server's repeated controls on F, C = the client's own (or corrected) on F, own = the client's own run, +/- metres past the line]; search {watch.Elapsed.TotalSeconds:F1} s):{tried}");
            return default;
        }

        // One tick on `input`.
        private void StepOn(in TickInput input)
        {
            var one = new InputLog();
            one.Add(input);
            game.StepTick(new InputReplay(one));
        }

        // Whether one tick on `input` from the encoded state ends the run on that tick, why, and how far the lap counter's
        // progress then is past the race length (negative: short of the finish line).
        private bool EndsOnNextTick(byte[] state, in TickInput input, out RaceWire.EndReason reason, out double pastLine)
        {
            game.RestoreSnapshot(SimSnapshotCodec.Decode(state));
            int tick = game.Tick + 1;
            var one = new InputLog();
            one.Add(input);
            game.StepTick(new InputReplay(one));
            Assert.That(game.Tick, Is.EqualTo(tick), "One step is one tick.");
            reason = game.HasFailed ? RaceWire.EndReason.Failed : RaceWire.EndReason.Finished;
            LapCounter laps = circuit.Laps;
            pastLine = laps.Progress - laps.LapLength * laps.LapCount;
            return !game.IsRunning;
        }

        private static bool SameInput(in TickInput a, in TickInput b) =>
            a.Steer == b.Steer && TickInputCodec.ToFlags(a) == TickInputCodec.ToFlags(b);

        // The server's run to its end: every input but dropTick arrives in time (0 = none dropped). Returns the states it
        // handed out (ticks 0 .. end - 1) and the end it raised.
        private byte[][] RunServerToEnd(InputLog log, int maxTicks, int dropTick, out ServerEnd end) =>
            RunServerToEnd(log, maxTicks, new[] { dropTick }, out end);

        // The same, with every input but those of dropTicks arriving in time.
        private byte[][] RunServerToEnd(InputLog log, int maxTicks, int[] dropTicks, out ServerEnd end)
        {
            activeBuffer?.Detach();
            var buffer = new ServerInputBuffer(game);
            activeBuffer = buffer;
            var states = new List<byte[]>(maxTicks + 1);
            int ends = 0;
            ServerEnd raised = default;
            buffer.StateReady += bytes => states.Add(bytes);
            buffer.RunEnded += (tick, reason, input) =>
            {
                ends++;
                raised = new ServerEnd { Tick = tick, Reason = reason, Input = input };
            };
            Time.timeScale = 0f;
            game.SetInputSource(buffer);
            game.StartRun();
            buffer.AfterTick();
            while (game.IsRunning && game.Tick < maxTicks)
            {
                // Each right before its tick: the buffer takes only ServerInputBuffer.Window ticks ahead.
                int t = game.Tick + 1;
                if (t <= log.Count && Array.IndexOf(dropTicks, t) < 0) buffer.Receive(t, log[t - 1]);
                game.StepTick(buffer);
            }
            Assert.That(game.IsRunning, Is.False, $"The server's run was still going at tick {game.Tick}.");
            // After the end nothing more is handed out: no tick runs, and the end is not raised again.
            game.StepTick(buffer);
            buffer.AfterTick();
            Assert.That(ends, Is.EqualTo(1), "The end is raised once.");
            Assert.That(raised.Tick, Is.EqualTo(game.Tick));
            Assert.That(states.Count, Is.EqualTo(raised.Tick), "One state for every tick before the end, none for the end.");
            // The client's run comes next on the same game; the buffer must not hear its ticks.
            buffer.Detach();
            activeBuffer = null;
            end = raised;
            return states.ToArray();
        }

        // The client's run with the server's states arriving `latency` ticks late, and the server's end right after the state
        // for the tick before it, as on the ordered channel. Steps until the end has been taken; once the client's own run has
        // ended a step runs no tick. Returns what OnServerEnd returned.
        private bool RunClientToEnd(InputLog log, byte[][] server, ServerEnd end, int latency, out ClientPredictor predictor)
        {
            predictor = StartClient(log);
            return StepClientToEnd(predictor, server, end, latency, null);
        }

        // A fresh client on `log` (played in order, one input per live tick) at tick 0, its state for tick 0 taken. `sent`, if
        // given, gets the tick of every control the client sends (InputConsumed), in order.
        private ClientPredictor StartClient(InputLog log, int catchUpLimit = int.MaxValue, List<int> sent = null)
        {
            activePredictor?.Detach();
            var predictor = new ClientPredictor(game, new InputReplay(log), catchUpLimit);
            activePredictor = predictor;
            if (sent != null) predictor.InputConsumed += (tick, _) => sent.Add(tick);
            Time.timeScale = 0f;
            game.SetInputSource(predictor);
            game.StartRun();
            predictor.AfterTick();
            return predictor;
        }

        // The rest of RunClientToEnd: one step is one live tick (none once the client's run has ended), then whatever arrives.
        // `onState`, if given, is called after each server state has been taken, with its tick.
        private bool StepClientToEnd(ClientPredictor predictor, byte[][] server, ServerEnd end, int latency, Action<int> onState)
        {
            bool corrected = false;
            for (int step = 1; !predictor.ServerEnded; step++)
            {
                Assert.That(step, Is.LessThanOrEqualTo(end.Tick + latency), "The end should have been delivered by now.");
                game.StepTick(predictor);
                int arrived = step - latency;
                if (arrived >= 0 && arrived < end.Tick)
                {
                    predictor.OnServerState(server[arrived]);
                    onState?.Invoke(arrived);
                }
                else if (arrived == end.Tick) corrected = predictor.OnServerEnd(end.Tick, end.Reason, end.Input);
            }
            return corrected;
        }

        // Where the run stands once it has ended: the tick, why, the runner's position and the lap counter's progress (a
        // finished run has no snapshot; these are what its last tick moved).
        private (int Tick, bool Failed, bool Finished, float X, float Y, float Z, double Progress) EndedAt()
        {
            Assert.That(game.IsRunning, Is.False, "The run must have ended.");
            Vector3 p = player.transform.position;
            return (game.Tick, game.HasFailed, game.HasFinished, p.x, p.y, p.z, circuit.Laps.Progress);
        }

        // The ticks from .. to, in order.
        private static List<int> TickRange(int from, int to)
        {
            var ticks = new List<int>(Math.Max(0, to - from + 1));
            for (int t = from; t <= to; t++) ticks.Add(t);
            return ticks;
        }

        private static InputLog SingleInput(InputLog log, int index)
        {
            var one = new InputLog();
            one.Add(log[index]);
            return one;
        }

        // The tick in [from, to] whose steer differs most from the tick before: dropping that input changes the state at once,
        // and it only nudges the heading, so the rest of the bot's run still works (a dropped jump would fall into the gap).
        private static int BiggestSteerChange(InputLog log, int from, int to)
        {
            int best = -1;
            float bestChange = 0f;
            for (int t = from; t <= to; t++)
            {
                float change = Mathf.Abs(log[t - 1].Steer - log[t - 2].Steer);
                if (change > bestChange) { bestChange = change; best = t; }
            }
            var seen = new System.Text.StringBuilder();
            for (int t = 2; t <= log.Count && seen.Length < 600; t++)
                if (log[t - 1].Steer != log[t - 2].Steer) seen.Append($" {t}:{log[t - 2].Steer:F3}>{log[t - 1].Steer:F3}");
            Assert.That(best, Is.GreaterThan(0), $"The bot never changes its steer between ticks {from} and {to}. Steer changes in the log:{seen}");
            return best;
        }

        private static int FirstDifference(byte[][] a, byte[][] b)
        {
            for (int t = 0; t < a.Length; t++) if (!SimSnapshotCodec.SameState(a[t], b[t])) return t;
            return -1;
        }

        private static object Mutate(object value)
        {
            switch (value)
            {
                case float f: return f + 1f;
                case double d: return d + 1d;
                case int i: return i + 1;
                case bool b: return !b;
                case Vector3 v: return v + new Vector3(1f, 0f, 0f);
                case int[] a: return new int[(a?.Length ?? 0) + 1];
                case null: return new int[1];
                default: throw new NotSupportedException("Mutate: no rule for " + value.GetType());
            }
        }

        // The delay queue's mixed traffic: message i is sent 5 ms after the one before it, every third one reliable, with its
        // number as the payload and a name that goes with the number.
        private const int MixedMessages = 300;

        private static bool IsReliable(int number) => number % 3 == 0;

        private static string NameOf(int number) => (IsReliable(number) ? "race.reliable" : "race.unreliable") + number % 4;

        private static List<(string Name, bool Reliable, int Number)> SendMixed(int seed, double lossRate, out int lost)
        {
            var got = new List<(string Name, bool Reliable, int Number)>();
            var sender = new DelayedSender((name, reliable, p) => got.Add((name, reliable, BitConverter.ToInt32(p, 0))), 0.05d, 0.04d, lossRate, seed);
            for (int i = 0; i < MixedMessages; i++)
            {
                double now = i * 0.005d;
                sender.Send(NameOf(i), IsReliable(i), BitConverter.GetBytes(i), now);
                sender.Pump(now);
            }
            sender.Pump(100d);
            Assert.That(sender.Pending, Is.EqualTo(0));
            lost = sender.Lost;
            return got;
        }

        private static List<double> DueTimes(int seed)
        {
            var dues = new List<double>();
            double clock = 0d;
            var sender = new DelayedSender((name, reliable, p) => dues.Add(clock), 0.05d, 0.04d, 0d, seed);
            for (int i = 0; i < 20; i++) sender.Send("race.test", true, new byte[1], 0d);
            for (clock = 0d; clock < 1d; clock += 0.001d) sender.Pump(clock);
            return dues;
        }
    }
}
