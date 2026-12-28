using ProtoHarness.ChainRush.Bots;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Audio;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Flow.Multi;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.Net.Client;
using ProtoHarness.Net.Protocol;
using ProtoHarness.Net.Server;
using Unity.Profiling;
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
    // The Connected_ tests are the exception: a real RaceServer and RaceClient in this one process, over the loopback, with
    // what the server sends its client changed or dropped on the way, for what only shows between the two; and with clients
    // that leave, fall silent or never come, for what the server and the others make of it.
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
        // The hosts of the server and the clients of a Connected_ test.
        private readonly List<GameObject> hosts = new List<GameObject>();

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

        // What the server's buffer raised when its run ended: the encoded state the last tick left, that tick, and why.
        private struct ServerEnd
        {
            public int Tick;
            public RaceWire.EndReason Reason;
            public byte[] State;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            timeScale = Time.timeScale;
            yield return null;
        }

        private LossyRelay line;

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
            try
            {
                Assert.That(line?.Failure, Is.Null, "The line broke, and with it whatever the test says.");
                TestLogs.AssertNoUnexpected();
            }
            finally
            {
                // Each puts back what it changed as it goes. After the check, for the server logs who leaves; an error still fails.
                foreach (GameObject host in hosts) if (host != null) UnityEngine.Object.Destroy(host);
                hosts.Clear();
                // Last: it throws when its thread does not end.
                LossyRelay used = line;
                line = null;
                used?.Dispose();
            }
            yield return null;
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
        public void Wire_HelloNeedsItsFormatAndExactlyTheBytesItNames()
        {
            Assert.That(RaceWire.EncodeHello(null), Is.EqualTo(new byte[] { 1, 0 }));
            Assert.Throws<ArgumentException>(() => RaceWire.EncodeHello(""));
            Assert.Throws<ArgumentException>(() => RaceWire.EncodeHello(new string('가', 11)));
            byte[] full = RaceWire.EncodeHello(new string('가', 10) + "ab");
            Assert.That(full.Length, Is.EqualTo(34).And.EqualTo(RaceWire.MaxHelloBytes));
            Assert.That(RaceWire.TryDecodeHello(full, full.Length, out string why), Is.True, why);
            void Refused(byte[] bytes, int length)
            {
                Assert.That(RaceWire.TryDecodeHello(bytes, length, out string problem), Is.False);
                Assert.That(problem, Is.Not.Null.And.Not.Empty);
            }
            for (int n = 0; n < full.Length; n++) Refused(full, n);
            Refused(With(full, 0, 2), full.Length);
            Refused(With(full, 1, 31), full.Length);
            Refused(With(full, 1, 0), full.Length);
            Refused(new byte[] { 1, 0, 0 }, 3);
            Array.Resize(ref full, 35);
            Refused(With(full, 1, 33), full.Length);
            byte[] lie = { 1, 255 };
            bool taken = true;
            Refused(lie, 2);
            long allocated = AllocatedBy(() => taken = RaceWire.TryDecodeHello(lie, 2, out _));
            Assert.That(taken, Is.False);
            Assert.That(allocated, Is.LessThan(255L), "No array of the size it claims.");
        }

        [Test]
        public void Wire_RandomHelloBytes_NeverThrow_AndOnlyExactLengthsAreTaken()
        {
            var random = new System.Random(20261224);
            var bytes = new byte[40];
            for (int i = 0; i < 100000; i++)
            {
                random.NextBytes(bytes);
                int length = random.Next(bytes.Length + 1);
                if (i % 2 == 0) bytes[0] = 1;
                if (i % 4 == 0 && length >= 2) bytes[1] = (byte)(length - 2);
                bool fits = length >= 2 && length <= 34 && bytes[0] == 1 && bytes[1] == length - 2;
                bool taken = RaceWire.TryDecodeHello(bytes, length, out string problem);
                if (taken != fits || (taken ? problem != null : string.IsNullOrEmpty(problem)))
                    Assert.Fail($"hello {i} of {length} bytes: taken {taken}, expected {fits}, problem {problem}");
            }
        }

        [Test]
        public void Wire_HelloInputsStatesEndsStandingsAndOrder_KeepTheirBytes()
        {
            void Check(string name, byte[] bytes, string expected) =>
                Assert.That(BitConverter.ToString(bytes).Replace("-", ""), Is.EqualTo(expected),
                    $"{name} changed. Check that ProtocolVersion was raised.");

            Check("race.hello", RaceWire.EncodeHello("A가"), "010441EAB080");
            Check("race.input", RaceWire.EncodeInputs(1, 258, new[] { new TickInput(-0.5f, true, false, true) }, 1), "010000000201000001000000BF09");
            Check("race.order", RaceWire.EncodeOrder(1, 258, new[] { 2, 1 }), "0100000002010000020201");
            Check("race.standings", RaceWire.EncodeStandings(1, 1, new[]
            {
                new RaceStandings.Entry(RaceStandings.Status.Finished, 258, 1, true),
                new RaceStandings.Entry(RaceStandings.Status.Left, -1, 0, true),
            }), "0100000001000000020202010000010104FFFFFFFF0001");

            // Tick, 120 bytes of racer, position, 29 bytes of laps, two null arrays and last s.
            const string snapshot = "02010000"
                + "00000000000000000000000000000000000000000000000000000000000000000000000000000000"
                + "00000000000000000000000000000000000000000000000000000000000000000000000000000000"
                + "00000000000000000000000000000000000000000000000000000000000000000000000000000000"
                + "0000803F000000C00000003F"
                + "0000000000000000000000000000000000000000000000000000000000"
                + "FFFFFFFFFFFFFFFF0000000000000040";
            byte[] state = SimSnapshotCodec.Encode(new SimSnapshot(258, default, new Vector3(1f, -2f, 0.5f),
                new CircuitRace.Snapshot { LastS = 2d }));
            Check("race.checkpoint", RaceWire.EncodeCheckpoint(1, state), "01000000" + snapshot);
            Assert.That(RaceWire.DecodeCheckpoint(RaceWire.EncodeCheckpoint(1, state), out uint round), Is.EqualTo(state));
            Assert.That(round, Is.EqualTo(1u));
            Check("race.state", RaceWire.EncodeState(1, 3, state), "0100000003" + snapshot);
            Check("race.end", RaceWire.EncodeEnd(1, RaceWire.EndReason.Finished, state), "0100000002" + snapshot);
        }

        [Test]
        public void Wire_Room_KeepsItsBytes_AndRejectsInvalidFields()
        {
            RaceRoom.Seat Seat(bool taken, bool ready, string runner) => new RaceRoom.Seat(taken, ready, runner);
            var room = new RaceRoom("T", SpeedClass.Fast, new[] { Seat(false, false, "A"), Seat(true, true, "가") }, 1, 258);
            byte[] bytes = RaceWire.EncodeRoom(room);
            Assert.That(BitConverter.ToString(bytes).Replace("-", ""), Is.EqualTo("0201020201020101540141" + "03EAB080"), "race.room changed. Check that ProtocolVersion was raised.");
            RaceRoom back = RaceWire.DecodeRoom(bytes);
            Assert.That((back.TrackId, back.Speed, back.Count, back.Taken, back.IsFull, back.You, back.SecondsLeft), Is.EqualTo(("T", SpeedClass.Fast, 2, 1, false, 1, 258)));
            Assert.That((back[0].Taken, back[0].Ready, back[0].RunnerId, back[1].Taken, back[1].Ready, back[1].RunnerId), Is.EqualTo((false, false, "A", true, true, "가")));
            Assert.That(RaceWire.DecodeRoom(RaceWire.EncodeRoom(new RaceRoom("T", SpeedClass.Fast, new[] { Seat(true, false, "A") }, 0, -1))).SecondsLeft, Is.EqualTo(-1));
            for (int length = 0; length < bytes.Length; length++)
            {
                var cut = new byte[length];
                Array.Copy(bytes, cut, length);
                Assert.That(() => RaceWire.DecodeRoom(cut), Throws.InstanceOf<InvalidDataException>().Or.InstanceOf<EndOfStreamException>(), $"cut to {length}");
            }
            // No seat, nine of them, somebody else's number, a third seat taken, an empty one ready, an empty one of your own,
            // a speed there is none of, and ids of no length and too much of it.
            foreach (var change in new[] { (0, 0), (0, 9), (1, 2), (2, 6), (3, 3), (2, 1), (4, 9), (7, 0), (7, 41), (9, 0) })
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeRoom(With(bytes, change.Item1, (byte)change.Item2)), change.ToString());
            Array.Resize(ref bytes, bytes.Length + 1);
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeRoom(bytes));
            string key = new string('가', 13) + "A";
            var full = new RaceRoom.Seat[RoundSetup.MaxRacers];
            for (int i = 0; i < full.Length; i++) full[i] = Seat(true, true, key);
            byte[] largest = RaceWire.EncodeRoom(new RaceRoom(key, SpeedClass.VeryFast, full, 7, 60));
            Assert.That(largest.Length, Is.EqualTo(RaceWire.MaxRoomBytes).And.EqualTo(376));
            Assert.That(RaceWire.EncodeRoom(RaceWire.DecodeRoom(largest)), Is.EqualTo(largest));
        }

        [Test]
        public void Wire_ChoiceKeepsItsBytes_AndRandomOnesNeverThrow()
        {
            Assert.That(RaceWire.EncodeChoice("가", true), Is.EqualTo(new byte[] { 1, 3, 0xEA, 0xB0, 0x80 }), "race.choice changed. Check that ProtocolVersion was raised.");
            Assert.That(RaceWire.EncodeChoice("", false), Is.EqualTo(new byte[] { 0, 0 }));
            Assert.Throws<ArgumentException>(() => RaceWire.EncodeChoice(new string('A', 41), true));
            byte[] full = RaceWire.EncodeChoice(new string('A', 40), true);
            Assert.That(full.Length, Is.EqualTo(RaceWire.MaxChoiceBytes).And.LessThanOrEqualTo(RaceWire.MaxInputBytes), "The server reads both into one buffer.");
            Assert.That(RaceWire.TryDecodeChoice(full, full.Length, out string id, out bool ready, out string why), Is.True, why);
            Assert.That((id, ready), Is.EqualTo((new string('A', 40), true)));
            for (int n = 0; n < full.Length; n++) Assert.That(RaceWire.TryDecodeChoice(full, n, out _, out _, out _), Is.False, $"cut to {n}");
            Assert.That(RaceWire.TryDecodeChoice(new byte[] { 1, 1, 255 }, 3, out _, out _, out why), Is.False);
            Assert.That(why, Is.EqualTo("invalid runner id"));
            var random = new System.Random(20261228);
            var bytes = new byte[64];
            for (int i = 0; i < 100000; i++)
            {
                random.NextBytes(bytes);
                int length = random.Next(bytes.Length + 1);
                if (i % 2 == 0) bytes[0] &= 1;
                if (i % 4 == 0 && length >= 2) bytes[1] = (byte)(length - 2);
                // ASCII, so that the id itself is fine.
                if (i % 8 == 0) for (int k = 2; k < bytes.Length; k++) bytes[k] &= 127;
                bool shape = length >= 2 && length <= 42 && bytes[0] <= 1 && bytes[1] == length - 2;
                bool taken = RaceWire.TryDecodeChoice(bytes, length, out string runner, out _, out string problem);
                if (taken && !shape || shape && i % 8 == 0 && !taken || taken != (problem == null) || taken != (runner != null)) Assert.Fail($"choice {i} of {length} bytes: taken {taken}, problem {problem}");
            }
        }

        [Test]
        public void Wire_SetupOwnsItsLineup_AndRejectsInvalidFields()
        {
            var runners = new[] { ("R", 3UL) };
            var setup = new RoundSetup(1, "T", 2, SpeedClass.Fast, -1, runners, 0);
            runners[0] = ("X", 4UL);
            byte[] bytes = setup.Encode();
            Assert.That(BitConverter.ToString(bytes).Replace("-", ""),
                Is.EqualTo("010000000154020000000000000001FFFFFFFF01015203000000000000000001"));
            var back = RoundSetup.Decode(bytes);
            Assert.That((back.Round, back.TrackId, back.TrackHash, back.Speed, back.GridSeed, back.Count, back.You, back.Interaction),
                Is.EqualTo((1u, "T", 2UL, SpeedClass.Fast, -1, 1, 0, true)));
            Assert.That(back.Runner(0), Is.EqualTo(("R", 3UL)));
            var noInteract = RoundSetup.Decode(new RoundSetup(1, "T", 2, SpeedClass.Fast, -1, new[] { ("R", 3UL) }, 0, interaction: false).Encode());
            Assert.That(noInteract.Interaction, Is.False);
            for (int length = 0; length < bytes.Length; length++)
            {
                var cut = new byte[length];
                Array.Copy(bytes, cut, length);
                if (length == 5 || length >= 20)
                    Assert.Throws<InvalidDataException>(() => RoundSetup.Decode(cut), $"cut to {length}");
                else Assert.Throws<EndOfStreamException>(() => RoundSetup.Decode(cut), $"cut to {length}");
            }
            foreach (var change in new[] { (0, 0), (4, 0), (4, 41), (14, 3), (19, 0), (19, 9), (20, 0), (20, 41), (30, 1), (31, 2) })
                Assert.Throws<InvalidDataException>(() => RoundSetup.Decode(With(bytes, change.Item1, (byte)change.Item2)), change.ToString());
            foreach (int at in new[] { 5, 21 })
                Assert.Throws<System.Text.DecoderFallbackException>(() => RoundSetup.Decode(With(bytes, at, 255)));
            Array.Resize(ref bytes, bytes.Length + 1);
            Assert.Throws<InvalidDataException>(() => RoundSetup.Decode(bytes));
            string key = new string('가', 13) + "A";
            var full = new (string, ulong)[8];
            for (int i = 0; i < full.Length; i++) full[i] = (key, (ulong)i);
            byte[] largest = new RoundSetup(uint.MaxValue, key, 1, SpeedClass.VeryFast, int.MaxValue, full, 7).Encode();
            Assert.That(largest.Length, Is.EqualTo(RoundSetup.MaxBytes));
            Assert.That(RoundSetup.Decode(largest).Encode(), Is.EqualTo(largest));
        }

        [Test]
        public void Wire_ReadyRequiresExactlyOneNonzeroRound()
        {
            Assert.That(RaceWire.ProtocolVersion, Is.EqualTo(5));
            Assert.That(RaceWire.EncodeReady(258), Is.EqualTo(new byte[] { 2, 1, 0, 0 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeReady(0));
            Assert.That(RaceWire.TryDecodeReady(new byte[4], 4, out _, out _), Is.False);
            byte[] bytes = new byte[64];
            var random = new System.Random(20261224);
            for (int i = 0; i < 100000; i++)
            {
                random.NextBytes(bytes);
                int length = i % (bytes.Length + 1);
                bool ok = RaceWire.TryDecodeReady(bytes, length, out uint round, out string problem);
                uint expected = length == 4 ? BitConverter.ToUInt32(bytes, 0) : 0;
                if (ok != (expected != 0) || round != expected || ok != (problem == null)) Assert.Fail($"case {i}");
            }
            byte[] input = RaceWire.EncodeInputs(1, 1, new TickInput[1], 1);
            AssertRefused(With(input, 0, 0), input.Length, "zero round");
        }

        [Test]
        public void Wire_InputsRoundTripAndCorruptOnesAreRefused()
        {
            var input = new TickInput(-0.375f, true, false, true, false);
            byte[] bytes = RaceWire.EncodeInputs(1, 1234, new[] { input }, 1);
            var received = new TickInput[RaceWire.MaxInputs];
            Assert.That(RaceWire.TryDecodeInputs(bytes, bytes.Length, received, out _, out int tick, out int count, out string problem), Is.True, problem);
            TickInput back = received[0];
            Assert.That(tick, Is.EqualTo(1234));
            Assert.That(count, Is.EqualTo(1));
            Assert.That(back.Steer, Is.EqualTo(-0.375f));
            Assert.That((back.PrimaryPressed, back.ReleasePressed, back.SwingHeld, back.ChainActionPressed), Is.EqualTo((true, false, true, false)));
            // round (4) | tick (4) | count (1) | steer (4) | buttons (1)
            byte[] reserved = RaceWire.EncodeInputs(1, 1, new TickInput[1], 1);
            reserved[13] |= 4;
            AssertRefused(reserved, reserved.Length, "reserved bit 2");
            byte[] nan = RaceWire.EncodeInputs(1, 1, new TickInput[1], 1);
            BitConverter.GetBytes(float.NaN).CopyTo(nan, 9);
            AssertRefused(nan, nan.Length, "NaN steer");
        }

        [Test]
        public void Wire_AFullInputMessage_CarriesItsTicksOldestFirst()
        {
            var sent = new TickInput[RaceWire.MaxInputs];
            for (int i = 0; i < sent.Length; i++) sent[i] = TickInputCodec.FromFlags(i / 8f, (byte)(1 << i & ~4));
            byte[] bytes = RaceWire.EncodeInputs(1, 100, sent, sent.Length);
            Assert.That(bytes.Length, Is.EqualTo(RaceWire.MaxInputBytes));
            Assert.That(RaceWire.MaxInputBytes, Is.EqualTo(49));
            Assert.That(BitConverter.ToSingle(bytes, 9), Is.EqualTo(sent[0].Steer), "The oldest tick comes first.");
            var received = new TickInput[RaceWire.MaxInputs];
            Assert.That(RaceWire.TryDecodeInputs(bytes, bytes.Length, received, out _, out int newest, out int count, out string problem), Is.True, problem);
            Assert.That((newest, count), Is.EqualTo((100, RaceWire.MaxInputs)));
            for (int i = 0; i < count; i++) Assert.That(SameInput(received[i], sent[i]), Is.True, $"input {i}, for tick {newest - count + 1 + i}");
            // A buffer longer than the message, as the server's is for a short one.
            byte[] one = RaceWire.EncodeInputs(1, 1, sent, 1);
            Array.Resize(ref one, RaceWire.MaxInputBytes);
            Assert.That(RaceWire.TryDecodeInputs(one, 14, received, out _, out newest, out count, out problem), Is.True, problem);
            Assert.That((newest, count), Is.EqualTo((1, 1)));
        }

        // Bytes from outside never make the server's decoders throw; a caller that hands them wrong storage does, so that a
        // mistake of the server's own is not held against a client.
        [Test]
        public void Wire_ServerDecodersWithWrongStorage_Throw()
        {
            var bytes = new byte[RaceWire.MaxInputBytes];
            var inputs = new TickInput[RaceWire.MaxInputs];
            Assert.Throws<ArgumentNullException>(() => RaceWire.TryDecodeInputs(null, 0, inputs, out _, out _, out _, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.TryDecodeInputs(bytes, bytes.Length + 1, inputs, out _, out _, out _, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.TryDecodeInputs(bytes, -1, inputs, out _, out _, out _, out _));
            Assert.Throws<ArgumentNullException>(() => RaceWire.TryDecodeInputs(bytes, bytes.Length, null, out _, out _, out _, out _));
            Assert.Throws<ArgumentException>(() => RaceWire.TryDecodeInputs(bytes, bytes.Length, new TickInput[RaceWire.MaxInputs - 1], out _, out _, out _, out _));
            Assert.Throws<ArgumentNullException>(() => RaceWire.TryDecodeReady(null, 0, out _, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.TryDecodeReady(bytes, bytes.Length + 1, out _, out _));
            Assert.Throws<ArgumentNullException>(() => RaceWire.TryDecodeTimeRequest(null, 0, out _, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.TryDecodeTimeRequest(bytes, bytes.Length + 1, out _, out _));
        }

        [Test]
        public void Wire_EncodingInputsThatCannotBe_Throws()
        {
            var inputs = new TickInput[RaceWire.MaxInputs + 1];
            Assert.Throws<ArgumentNullException>(() => RaceWire.EncodeInputs(1, 1, null, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeInputs(1, 10, inputs, 0), "no inputs");
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeInputs(1, 10, inputs, RaceWire.MaxInputs + 1), "too many");
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeInputs(1, 10, new TickInput[2], 3), "more than there are");
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeInputs(1, 2, inputs, 3), "a tick before 1");
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeInputs(1, int.MinValue, inputs, 1), "a tick before 1");
        }

        [Test]
        public void Wire_InputMessagesOfAWrongLengthCountOrTick_AreRefusedWithAReason()
        {
            byte[] one = RaceWire.EncodeInputs(1, 50, new TickInput[1], 1);
            byte[] two = RaceWire.EncodeInputs(1, 50, new TickInput[2], 2);
            byte[] full = RaceWire.EncodeInputs(1, 50, new TickInput[RaceWire.MaxInputs], RaceWire.MaxInputs);
            AssertRefused(Array.Empty<byte>(), 0, "an empty message");
            for (int length = 0; length < full.Length; length++) AssertRefused(full, length, $"a full message cut to {length} bytes");
            var tooLong = new byte[full.Length + 1];
            full.CopyTo(tooLong, 0);
            AssertRefused(tooLong, tooLong.Length, "a byte after a full message");
            foreach (byte said in new byte[] { 0, 2, RaceWire.MaxInputs, RaceWire.MaxInputs + 1, byte.MaxValue })
                AssertRefused(With(one, 8, said), one.Length, $"one input that says it is {said}");
            AssertRefused(With(two, 8, 1), two.Length, "two inputs that say they are one");
            AssertRefused(With(full, 8, RaceWire.MaxInputs + 1), full.Length, "a full message that says it has one more");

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
                Assert.That(RaceWire.TryDecodeInputs(WithTick(full, newest), full.Length, received, out _, out int tick, out int count, out string problem), Is.True, problem);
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
                byte[] good = RaceWire.EncodeInputs(1, 50, new TickInput[RaceWire.MaxInputs], RaceWire.MaxInputs);
                int steerAt = 9 + at * 5;
                for (int flags = 0; flags <= byte.MaxValue; flags++)
                {
                    byte buttons = (byte)flags;
                    byte[] bytes = With(good, steerAt + 4, buttons);
                    // A button the codec refuses and the decoder does not would throw out of TryDecodeInputs and fail here too.
                    if (RaceWire.TryDecodeInputs(bytes, bytes.Length, received, out _, out _, out _, out _))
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
                    Assert.That(RaceWire.TryDecodeInputs(bytes, bytes.Length, received, out _, out _, out _, out string problem), Is.True, problem);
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
                    bytes[8] = (byte)said;
                    length = 9 + said * 5;
                }
                if (!RaceWire.TryDecodeInputs(bytes, length, received, out uint round, out int newest, out int count, out string problem))
                {
                    if (string.IsNullOrEmpty(problem)) Assert.Fail($"case {i} was refused without a reason.");
                    continue;
                }
                taken++;
                byte[] again = RaceWire.EncodeInputs(round, newest, received, count);
                bool same = again.Length == length;
                for (int b = 0; same && b < length; b++) same = again[b] == bytes[b];
                if (!same) Assert.Fail($"case {i} was taken as {BitConverter.ToString(again)}, but it was {BitConverter.ToString(bytes, 0, length)}.");
            }
            // By chance about one in fifty of the cases made to fit is a message (one input: half the ticks, steers and buttons).
            Assert.That(taken, Is.GreaterThan(500).And.LessThan(cases / 2), "The cases must cover both answers.");
        }

        // A length or a count that a message only states must not become memory: refusing it costs what its few bytes and the
        // refusal take, never the array it asks for: 40 MB and more for a snapshot, 255 inputs for an input message. What the
        // server reads and what a client reads. How a message comes out of Netcode is not measured here.
        [Test]
        public void Wire_MessagesThatStateMoreThanTheyHold_AreRefusedWithoutTheMemoryTheyAskFor()
        {
            const long most = 64 * 1024;
            const int control = 4 * 1024 * 1024;
            byte[] kept = null;
            Assert.That(AllocatedBy(() => kept = new byte[control]), Is.GreaterThanOrEqualTo(control), "Premise: the counter sees an array.");
            Assert.That(kept.Length, Is.EqualTo(control));

            // An input's count is one byte, so what it asks for is small: held against the very array.
            TickInput[] asked = null;
            long wouldTake = AllocatedBy(() => asked = new TickInput[byte.MaxValue]);
            Assert.That(wouldTake, Is.GreaterThan(asked.Length * sizeof(float)), "Premise: the counter sees the inputs' array too.");
            var received = new TickInput[RaceWire.MaxInputs];
            byte[] lying = With(RaceWire.EncodeInputs(1, 50, new TickInput[1], 1), 8, byte.MaxValue);
            bool taken = true;
            long took = AllocatedBy(() => taken = RaceWire.TryDecodeInputs(lying, lying.Length, received, out _, out _, out _, out _));
            Assert.That(taken, Is.False);
            Assert.That(took, Is.LessThan(wouldTake), "one input that says it is 255");

            byte[] snapshot = SimSnapshotCodec.Encode(default);
            // Where the lengths of its two arrays are: Codec_AnArrayLengthPastTheEndOfTheBytes_ThrowsInvalidData.
            foreach (int at in new[] { snapshot.Length - 16, snapshot.Length - 12 })
            {
                foreach (int length in new[] { 10000000, int.MaxValue })
                {
                    var corrupt = (byte[])snapshot.Clone();
                    BitConverter.GetBytes(length).CopyTo(corrupt, at);
                    byte[] state = RaceWire.EncodeState(1, 0, corrupt);
                    byte[] end = (byte[])state.Clone();
                    end[4] = (byte)RaceWire.EndReason.Finished;
                    foreach ((string what, Action decode) in new (string, Action)[]
                    {
                        ("a state", () => RaceWire.DecodeState(state, out _, out _)),
                        ("an end", () => RaceWire.DecodeEnd(end, out _, out _)),
                    })
                    {
                        Exception refusal = null;
                        long allocated = AllocatedBy(() =>
                        {
                            try { decode(); }
                            catch (InvalidDataException e) { refusal = e; }
                        });
                        Assert.That(refusal, Is.Not.Null, $"{what} with the array length {length} at byte {at} must be refused.");
                        Assert.That(allocated, Is.LessThan(most), $"{what} with the array length {length} at byte {at}");
                    }
                }
            }
        }

        // Every racer of a field comes back as it went, however it stands; four fit in one packet with all their early inputs.
        [Test]
        public void Wire_FieldsRoundTrip_AndCorruptOnesThrow()
        {
            byte[] State(int tick, int numbers = 12) => SimSnapshotCodec.Encode(new SimSnapshot(tick, new RacerState().Capture(), new Vector3(tick, -2.25f, 0.5f),
                new CircuitRace.Snapshot { Laps = new LapCounter.Snapshot { LapEndTicks = new int[3], CheckpointTicks = new int[numbers - 3] }, LastS = 12.5d }));
            int length = State(1).Length;
            RaceWire.FieldRacer Racer(RaceWire.FieldStatus status, int tick, int known)
            {
                var racer = new RaceWire.FieldRacer { Status = status, State = State(tick), Known = known, Used = new TickInput(-0f, true, false) };
                for (int k = 0; k < known; k++) racer.Early[k] = new TickInput(k / 8f, false, false, swingHeld: k % 2 == 0, reversing: k == 3);
                return racer;
            }
            RaceWire.FieldRacer[] Field() => new[]
            {
                Racer(RaceWire.FieldStatus.Running, 70, 0), Racer(RaceWire.FieldStatus.Finished, 60, 0),
                Racer(RaceWire.FieldStatus.Left, 1, 0), Racer(RaceWire.FieldStatus.Failed, 70, 0), Racer(RaceWire.FieldStatus.Running, 70, RaceWire.MaxEarly),
            };
            RaceWire.FieldRacer[] Room(int racers = 5, int bytes = 0)
            {
                var room = new RaceWire.FieldRacer[racers];
                for (int i = 0; i < racers; i++) room[i] = new RaceWire.FieldRacer { State = new byte[bytes == 0 ? length : bytes], Known = 3 };
                return room;
            }

            RaceWire.FieldRacer[] sent = Field(), back = Room();
            byte[] good = RaceWire.EncodeField(9, 70, 300, sent);
            RaceWire.DecodeField(good, back, out uint round, out int tick, out int slack);
            Assert.That((round, tick, slack), Is.EqualTo((9u, 70, 255)));
            Assert.That(RaceWire.FieldTickOf(good, out _), Is.EqualTo(70));
            for (int i = 0; i < sent.Length; i++)
            {
                Assert.That(back[i].Status, Is.EqualTo(sent[i].Status));
                Assert.That(back[i].Known, Is.EqualTo(sent[i].Known));
                if (sent[i].Status != RaceWire.FieldStatus.Left) Assert.That(back[i].State, Is.EqualTo(sent[i].State));
                for (int k = 0; k < sent[i].Known; k++) Assert.That(back[i].Early[k], Is.EqualTo(sent[i].Early[k]));
            }
            Assert.That(back[0].Used.PrimaryPressed, Is.True);
            Assert.That(BitConverter.SingleToInt32Bits(back[0].Used.Steer), Is.EqualTo(BitConverter.SingleToInt32Bits(-0f)), "the sign of a zero steer is kept.");
            RaceWire.WriteFieldSlack(good, 4);
            RaceWire.DecodeField(good, back, out _, out _, out slack);
            Assert.That(slack, Is.EqualTo(4));

            void Refused(string what, byte[] bytes, RaceWire.FieldRacer[] room = null) =>
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeField(bytes, room ?? Room(), out _, out _, out _), what);
            byte[] With(int at, byte value)
            {
                var bytes = (byte[])good.Clone();
                bytes[at] = value;
                return bytes;
            }
            for (int cut = 0; cut < good.Length; cut++)
            {
                var bytes = new byte[cut];
                Array.Copy(good, bytes, cut);
                Refused($"{cut} of {good.Length} bytes", bytes);
            }
            var longer = new byte[good.Length + 1];
            Array.Copy(good, longer, good.Length);
            Refused("one byte more", longer);
            Refused("a racer more than the race has", good, Room(4));
            Refused("a racer less than the race has", good, Room(6));
            Refused("states of another length", good, Room(5, length + 4));
            Refused("no round", RoundZero());
            byte[] RoundZero() => With(0, 0);
            Refused("a negative tick", With(7, 0x80));
            Refused("a state for another tick", With(4, 71));
            Refused("an unknown status", With(9, 4));
            Refused("a retired button", With(14, 4));
            Refused("a steer out of range", With(13, 0x40));
            int knownAt = 9 + 1 + 5 + length;
            Assert.That(good[knownAt], Is.Zero);
            Refused("seven early inputs", With(knownAt, RaceWire.MaxEarly + 1));

            Assert.Throws<ArgumentNullException>(() => RaceWire.DecodeField(null, Room(), out _, out _, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeField(1, 70, -1, Field()));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeField(1, -1, 0, Field()));
            Assert.Throws<ArgumentException>(() => RaceWire.EncodeField(1, 71, 0, Field()), "states of another tick.");
            sent[0].Known = RaceWire.MaxEarly + 1;
            Assert.Throws<ArgumentException>(() => RaceWire.EncodeField(1, 70, 0, sent));

            // STADIUM has the longest state of the built-in tracks: three laps of three checkpoints.
            Assert.That(length, Is.EqualTo(181 + 4 * 12));
            var four = new RaceWire.FieldRacer[4];
            for (int i = 0; i < 4; i++) four[i] = Racer(RaceWire.FieldStatus.Running, 70, RaceWire.MaxEarly);
            int most = RaceWire.EncodeField(1, 70, 0, four).Length;
            Assert.That(most, Is.EqualTo(1073).And.EqualTo(RaceWire.MaxFieldBytes(4, length)).And.LessThanOrEqualTo(RaceWire.MaxStateBytes));
            Assert.That(RaceWire.MaxFieldBytes(8, length), Is.GreaterThan(RaceWire.MaxStateBytes), "eight racers need more than one packet.");
        }

        // The slack goes in front of the snapshot, which comes back as it was; one message carries both within MaxStateBytes.
        [Test]
        public void Wire_StatesRoundTripWithTheirSlack_AndCorruptOnesThrow()
        {
            byte[] state = SimSnapshotCodec.Encode(new SimSnapshot(812, new RacerState().Capture(), new Vector3(1.5f, -2.25f, 300.125f),
                new CircuitRace.Snapshot { Laps = new LapCounter.Snapshot { Completed = 1, LapEndTicks = new[] { 812 }, CheckpointTicks = new[] { 200, 500 } }, LastS = 12.5d }));
            foreach ((int slack, int carried) in new[] { (0, 0), (3, 3), (255, 255), (256, 255), (int.MaxValue, 255) })
            {
                byte[] bytes = RaceWire.EncodeState(1, slack, state);
                Assert.That(bytes.Length, Is.EqualTo(state.Length + 5));
                byte[] back = RaceWire.DecodeState(bytes, out _, out int backSlack);
                Assert.That(backSlack, Is.EqualTo(carried), $"slack {slack}");
                Assert.That(back, Is.EqualTo(state));
            }

            byte[] good = RaceWire.EncodeState(1, 3, state);
            var shortBytes = new byte[good.Length - 1];
            Array.Copy(good, shortBytes, shortBytes.Length);
            Assert.Throws<EndOfStreamException>(() => RaceWire.DecodeState(shortBytes, out _, out _), "a short state");
            Assert.Throws<EndOfStreamException>(() => RaceWire.DecodeState(new byte[] { 1, 0, 0, 0, 3 }, out _, out _), "a slack alone");
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeState(Array.Empty<byte>(), out _, out _), "an empty state");
            var longBytes = new byte[good.Length + 1];
            Array.Copy(good, longBytes, good.Length);
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeState(longBytes, out _, out _), "a long state");
            Assert.Throws<ArgumentNullException>(() => RaceWire.DecodeState(null, out _, out _));
            Assert.Throws<ArgumentNullException>(() => RaceWire.EncodeState(1, 3, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeState(1, -1, state));

            // 181 + 4 x 253 snapshot bytes and the five-byte header fit. One more number exceeds the MTU.
            byte[] Sized(int numbers) => SimSnapshotCodec.Encode(new SimSnapshot(1, new RacerState().Capture(), default,
                new CircuitRace.Snapshot { Laps = new LapCounter.Snapshot { LapEndTicks = new int[1], CheckpointTicks = new int[numbers - 1] } }));
            byte[] biggest = RaceWire.EncodeState(1, 255, Sized(253));
            Assert.That(biggest.Length, Is.EqualTo(1198).And.LessThanOrEqualTo(RaceWire.MaxStateBytes));
            Assert.That(RaceWire.DecodeState(biggest, out _, out _), Is.EqualTo(Sized(253)));
            Assert.That(RaceWire.EncodeState(1, 255, Sized(254)).Length, Is.GreaterThan(RaceWire.MaxStateBytes));
        }

        [Test]
        public void Wire_EndsRoundTripAndCorruptOnesThrow()
        {
            byte[] state = SimSnapshotCodec.Encode(new SimSnapshot(812, new RacerState().Capture(), new Vector3(1.5f, -2.25f, 300.125f),
                new CircuitRace.Snapshot { Laps = new LapCounter.Snapshot { Completed = 1, LapEndTicks = new[] { 812 }, CheckpointTicks = new[] { 200, 500 } }, LastS = 12.5d }));
            foreach (RaceWire.EndReason reason in new[] { RaceWire.EndReason.Failed, RaceWire.EndReason.Finished })
            {
                byte[] bytes = RaceWire.EncodeEnd(1, reason, state);
                Assert.That(bytes.Length, Is.EqualTo(state.Length + 5));
                byte[] back = RaceWire.DecodeEnd(bytes, out _, out RaceWire.EndReason backReason);
                Assert.That(backReason, Is.EqualTo(reason));
                Assert.That(back, Is.EqualTo(state));
                Assert.That(SimSnapshotCodec.TickOf(back), Is.EqualTo(812), "The tick is the state's.");
            }
            byte[] good = RaceWire.EncodeEnd(1, RaceWire.EndReason.Failed, state);
            var shortBytes = new byte[good.Length - 1];
            Array.Copy(good, shortBytes, shortBytes.Length);
            Assert.Throws<EndOfStreamException>(() => RaceWire.DecodeEnd(shortBytes, out _, out _), "a short end");
            Assert.Throws<EndOfStreamException>(() => RaceWire.DecodeEnd(new byte[] { 1, 0, 0, 0, (byte)RaceWire.EndReason.Failed }, out _, out _), "a reason alone");
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeEnd(Array.Empty<byte>(), out _, out _), "an empty end");
            var longBytes = new byte[good.Length + 1];
            Array.Copy(good, longBytes, good.Length);
            Assert.Throws<InvalidDataException>(() => RaceWire.DecodeEnd(longBytes, out _, out _), "a long end");
            // The reason is the byte after the round.
            foreach (byte unknown in new byte[] { 0, 3, 0xFF })
                Assert.Throws<InvalidDataException>(() => RaceWire.DecodeEnd(With(good, 4, unknown), out _, out _), $"end reason {unknown}");
            Assert.Throws<ArgumentOutOfRangeException>(() => RaceWire.EncodeEnd(1, (RaceWire.EndReason)3, state), "an end reason that does not exist is not sent");
            Assert.Throws<ArgumentNullException>(() => RaceWire.EncodeEnd(1, RaceWire.EndReason.Failed, null));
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

        // What the server sends a racer around the end of its run, as it sends it: a state each tick, and on one tick the end,
        // the standings and the order at the same clock value. With states lost and late, each message must still come out
        // under its own name with its own bytes, and the reliable three in that order.
        [Test]
        public void DelayedSender_AnEndAndStandingsSentAtOnceWhileStatesAreLost_ComeOutEachWithItsNameAndInOrder()
        {
            const int endTick = 20, ticks = 40;
            byte[] end = RaceWire.EncodeEnd(1, RaceWire.EndReason.Finished, SnapshotAt(endTick));
            byte[] standings = RaceWire.EncodeStandings(1, 0, new[]
            {
                new RaceStandings.Entry(RaceStandings.Status.Finished, endTick, 1, true),
                new RaceStandings.Entry(RaceStandings.Status.Running, -1, 0, false),
            });
            byte[] order = RaceWire.EncodeOrder(1, endTick, new[] { 0, 1 });
            // What each message must come out as, kept apart from what is sent.
            var expected = new Dictionary<string, byte[]> { ["race.end"] = (byte[])end.Clone(), ["race.standings"] = (byte[])standings.Clone(), ["race.order"] = (byte[])order.Clone() };
            byte[] StateFor(int tick) => RaceWire.EncodeState(1, tick % 5, SnapshotAt(tick));
            int lost = 0, afterTheEnd = 0;
            for (int seed = 0; seed < 50; seed++)
            {
                var reliable = new List<string>();
                var states = new HashSet<int>();
                var sender = new DelayedSender((name, isReliable, bytes) =>
                {
                    Assert.That(isReliable, Is.EqualTo(name != "race.state"), $"seed {seed}: {name}");
                    if (isReliable) reliable.Add(name);
                    if (!isReliable)
                    {
                        int tick = StateTick(bytes);
                        Assert.That(tick, Is.InRange(1, ticks).And.Not.EqualTo(endTick), $"seed {seed}");
                        Assert.That(states.Add(tick), Is.True, $"seed {seed}: the state for tick {tick} came twice.");
                        Assert.That(bytes, Is.EqualTo(StateFor(tick)), $"seed {seed}: the state for tick {tick}");
                        if (tick < endTick && reliable.Contains("race.end")) afterTheEnd++;
                        return;
                    }
                    Assert.That(expected.ContainsKey(name), Is.True, $"seed {seed}: a message named {name} was never sent.");
                    Assert.That(bytes, Is.EqualTo(expected[name]), $"seed {seed}: {name}");
                }, 0.05d, 0.06d, 0.3d, seed);
                for (int tick = 1; tick <= ticks; tick++)
                {
                    double now = tick * 0.02d;
                    if (tick == endTick)
                    {
                        sender.Send("race.end", true, end, now);
                        sender.Send("race.standings", true, standings, now);
                        sender.Send("race.order", true, order, now);
                    }
                    else sender.Send("race.state", false, StateFor(tick), now);
                    sender.Pump(now);
                }
                sender.Pump(100d);
                Assert.That(reliable, Is.EqualTo(new[] { "race.end", "race.standings", "race.order" }), $"seed {seed}");
                Assert.That(states.Count + sender.Lost, Is.EqualTo(ticks - 1), $"seed {seed}: every state is either lost or comes.");
                lost += sender.Lost;
            }
            Assert.That(lost, Is.GreaterThan(0), "Nothing was lost, so this says nothing about loss.");
            Assert.That(afterTheEnd, Is.GreaterThan(0), "No earlier state came after an end, so this says nothing about overtaking.");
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
        public IEnumerator ServerBuffer_AMissedTick_RunsOnWhatWasHeld_AndTheEndCarriesTheStateItLeft()
        {
            yield return Load();
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            var pressed = new TickInput(0.5f, true, true, true, true, true, true, true);
            TickInput held = ServerInputBuffer.HeldOnly(pressed);
            var ends = new List<ServerEnd>();
            buffer.RunEnded += (state, reason) => ends.Add(new ServerEnd { Tick = SimSnapshotCodec.TickOf(state), Reason = reason, State = state });
            buffer.Receive(1, pressed);
            Assert.That(SameInput(ConsumeAt(buffer, start, 1), pressed), Is.True, "The tick the input is for gets it whole.");
            Assert.That(SameInput(ConsumeAt(buffer, start, 2), held), Is.True);
            Assert.That(SameInput(ConsumeAt(buffer, start, 3), held), Is.True, "What is held stays held as long as nothing comes.");
            game.FailRun();
            buffer.AfterTick();
            Assert.That(ends.Count, Is.EqualTo(1));
            Assert.That((ends[0].Tick, ends[0].Reason), Is.EqualTo((3, RaceWire.EndReason.Failed)));
            Assert.That(SimSnapshotCodec.SameState(ends[0].State, SimSnapshotCodec.Encode(game.CaptureEndedSnapshot())), Is.True, "The end carries the state the run ended in.");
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

            // A message with the last ticks an int holds is well made, and every one of its inputs is dropped here.
            var received = new TickInput[RaceWire.MaxInputs];
            byte[] far = RaceWire.EncodeInputs(1, int.MaxValue, received, received.Length);
            Assert.That(RaceWire.TryDecodeInputs(far, far.Length, received, out _, out int newest, out int count, out string problem), Is.True, problem);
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

        // An honest client can be as far ahead as it lets itself go (ClientPredictor.MaxLead past the newest server state, or past 0
        // before the first), before the start and for the whole run.
        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_AClientAsFarAheadAsItsPredictorAllows_HasEveryInputTaken()
        {
            yield return Load();
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            const int lead = ClientPredictor.MaxLead;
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

        // The race starts by the clock, whatever has arrived, and the channel is unreliable, so the first ticks can be lost for
        // good, as many as one message carries: the run goes through them on nothing held and takes up the controls after them.
        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_WithTheFirstEightTicksLost_RunsThemOnNothingAndGoesOn()
        {
            yield return Load();
            const int ticks = 200, lost = RaceWire.MaxInputs;
            InputLog log = RecordBot(ticks);
            var withoutTheFirst = new InputLog();
            for (int t = 1; t <= ticks; t++) withoutTheFirst.Add(t <= lost ? default : log[t - 1]);
            byte[][] expected = RunTruth(withoutTheFirst, ticks);
            byte[][] server = RunServer(log, ticks, t => t <= lost, out ServerInputBuffer ran);
            Assert.That((ran.Missed, ran.Received, ran.Late), Is.EqualTo((lost, ticks - lost, 0)));
            Assert.That(FirstDifference(expected, server), Is.EqualTo(-1), "The run must be the one without those controls.");

            // What came before the start stays when the run starts.
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            for (int t = lost + 1; t <= lost + 3; t++) buffer.Receive(t, NumberedInput(t));
            game.StartRun();
            Assert.That((buffer.Buffered, buffer.Slack), Is.EqualTo((3, 0)));
            for (int t = 1; t <= lost; t++) Assert.That(SameInput(ConsumeAt(buffer, start, t), default), Is.True, $"tick {t}: nothing was held before the first input.");
            Assert.That(buffer.Slack, Is.EqualTo(3));
            for (int t = lost + 1; t <= lost + 3; t++) Assert.That(SameInput(ConsumeAt(buffer, start, t), NumberedInput(t)), Is.True, $"tick {t}");
            Assert.That((buffer.Received, buffer.Missed, buffer.Slack), Is.EqualTo((3, lost, 0)));
        }

        // The slack is what the run could go on with if nothing more came: it ends at the first gap.
        [UnityTest, Timeout(120000)]
        public IEnumerator ServerBuffer_Slack_CountsFromTheNextTickToTheFirstGap()
        {
            yield return Load();
            ServerInputBuffer buffer = StartBuffer(out SimSnapshot start);
            const int window = ServerInputBuffer.Window;
            Assert.That(buffer.Slack, Is.Zero);
            foreach (int tick in new[] { 1, 2, 3, 5, 6 }) buffer.Receive(tick, NumberedInput(tick));
            Assert.That((buffer.Slack, buffer.Buffered), Is.EqualTo((3, 5)), "Tick 4 is missing.");
            ConsumeAt(buffer, start, 1);
            Assert.That(buffer.Slack, Is.EqualTo(2));
            buffer.Receive(4, NumberedInput(4));
            Assert.That(buffer.Slack, Is.EqualTo(5), "The gap is closed.");
            for (int t = 2; t <= 6; t++) ConsumeAt(buffer, start, t);
            Assert.That(buffer.Slack, Is.Zero);
            ConsumeAt(buffer, start, 7);
            buffer.Receive(7, NumberedInput(7));
            Assert.That((buffer.Slack, buffer.Late), Is.EqualTo((0, 1)), "An input that came too late is no slack.");

            for (int t = 8; t <= 7 + window; t++) Assert.That(buffer.Receive(t, NumberedInput(t)), Is.True, $"tick {t}");
            Assert.That(buffer.Receive(8 + window, NumberedInput(1)), Is.False);
            Assert.That(buffer.Slack, Is.EqualTo(window), "No more than the window holds.");
            ConsumeAt(buffer, start, 8);
            Assert.That(buffer.Slack, Is.EqualTo(window - 1));

            // The last ticks an int can hold must not wrap around.
            ConsumeAt(buffer, start, int.MaxValue - 1);
            Assert.That(buffer.Slack, Is.Zero);
            buffer.Receive(int.MaxValue, default);
            Assert.That(buffer.Slack, Is.EqualTo(1));
            // Off that tick again: the game runs on for a frame after the test.
            game.StartRun();
        }

        [UnityTest]
        public IEnumerator ServerBuffer_CopyUpcoming_GivesTheInputsUpToTheFirstGap_AndTakesNone()
        {
            yield return Load();
            var buffer = new ServerInputBuffer(game);
            var into = new TickInput[RaceWire.MaxEarly];
            game.SetInputSource(buffer);
            game.StartRun();
            Assert.That(buffer.CopyUpcoming(into), Is.Zero);
            foreach (int tick in new[] { 1, 2, 3, 5, 6, 7, 8, 9, 10, 11, 12 }) buffer.Receive(tick, new TickInput(tick / 16f, tick == 1, false));
            Assert.That(buffer.CopyUpcoming(into), Is.EqualTo(3), "tick 4 is missing.");
            for (int i = 0; i < 3; i++) Assert.That(into[i].Steer, Is.EqualTo((i + 1) / 16f));
            Assert.That(buffer.Buffered, Is.EqualTo(11), "they stay for their ticks.");
            game.StepTick();
            Assert.That(buffer.LastInput.Steer, Is.EqualTo(1f / 16f));
            Assert.That(buffer.LastInput.PrimaryPressed, Is.True);
            Assert.That(buffer.CopyUpcoming(into), Is.EqualTo(2));
            for (int tick = 2; tick <= 4; tick++) game.StepTick();
            Assert.That(buffer.Missed, Is.EqualTo(1));
            Assert.That(buffer.LastInput.Steer, Is.EqualTo(3f / 16f), "tick 4 ran on what was held.");
            Assert.That(buffer.CopyUpcoming(into), Is.EqualTo(RaceWire.MaxEarly), "no more than there is room for.");
            Assert.That(into[0].Steer, Is.EqualTo(5f / 16f));
            Assert.Throws<ArgumentNullException>(() => buffer.CopyUpcoming(null));
            buffer.Detach();
        }

        [Test]
        public void PendingClients_EightWaitInArrivalOrder_AndOneLeavingMakesRoomForOne()
        {
            var pending = new PendingClients();
            for (ulong id = 10; id > 2; id--) Assert.That(pending.TryAdd(new PendingClients.Entry(id)), Is.True);
            Assert.That(pending.TryAdd(new PendingClients.Entry(11)), Is.False);
            pending.RemoveAt(pending.IndexOf(7));
            Assert.That(pending.IndexOf(7), Is.EqualTo(-1));
            Assert.That(pending.TryAdd(new PendingClients.Entry(11)), Is.True);
            Assert.That(pending.Count, Is.EqualTo(8));
            ulong[] ids = { 10, 9, 8, 6, 5, 4, 3, 11 };
            for (int i = 0; i < ids.Length; i++) Assert.That(pending[i].Id, Is.EqualTo(ids[i]));
        }

        [Test]
        public void PendingClients_ThreeSecondsOfListening_SendOnlyThoseStillSilentAway()
        {
            var pending = new PendingClients();
            for (ulong i = 1; i <= 3; i++) pending.TryAdd(new PendingClients.Entry(i));
            for (int i = 0; i < 5; i++) pending.Advance(30d);
            pending.TryAdd(new PendingClients.Entry(4));
            pending.Advance(0.375d);
            Assert.That(pending[0].Answer, Is.EqualTo(PendingClients.Result.Waiting));
            pending.Record(1, PendingClients.Result.Accepted);
            pending.Record(2, PendingClients.Result.Malformed, "input before hello");
            pending.Record(2, PendingClients.Result.Accepted);
            pending.Advance(0.125d);
            Assert.That(pending[0].Answer, Is.EqualTo(PendingClients.Result.TimedOut));
            Assert.That(pending[1].Answer, Is.EqualTo(PendingClients.Result.Accepted));
            Assert.That((pending[2].Answer, pending[2].Problem), Is.EqualTo((PendingClients.Result.Malformed, "input before hello")));
            Assert.That(pending[3].Answer, Is.EqualTo(PendingClients.Result.Waiting));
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
        // client can have under way: the ticks it owes after a standstill of its own, those of a resynchronization, the resends
        // of the last message, and 4 time requests a second for the 10 s after which it gives the server up. 143 in all.
        [Test]
        public void ClientGuard_AllAnHonestClientCanHaveUnderWay_IsTakenInOneFrame()
        {
            const int most = RaceClock.MaxOwedTicks + ClientPredictor.MaxLead + RaceWire.MaxInputs - 1 + 4 * 10;
            Assert.That(most, Is.EqualTo(143));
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

        // The channel may reorder, repeat and lose states, and the client may lose time: neither is a fault.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_WithAServerStateFromTheFuture_GoesToIt_AndIgnoresAnOlderOne()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            byte[][] truth = RunTruth(log, BotTicks);
            ClientPredictor predictor = PredictorAt10(log);
            Assert.That(predictor.OnServerState(truth[11]), Is.True, "The client is moved to a state it has not reached.");
            Assert.That((predictor.Resyncs, predictor.ResyncSkippedTicks, predictor.LastComparedTick), Is.EqualTo((1, 1, 11)));
            Assert.That(game.Tick, Is.EqualTo(11 + ClientPredictor.DefaultLead), "The server was ahead from the first state on, so there is no lead to go back to.");
            Assert.That((predictor.Corrections, predictor.CatchUps, predictor.StatesCompared, predictor.Faulted), Is.EqualTo((0, 0, 0, false)));

            predictor = PredictorAt10(log);
            Assert.That(predictor.OnServerState(truth[10]), Is.False, "A state for the present tick is compared with the live one.");
            Assert.That(predictor.OnServerState(truth[9]), Is.False, "A state older than the newest taken says nothing new.");
            Assert.That(predictor.OnServerState(truth[10]), Is.False, "Nor does the same one again.");
            Assert.That((predictor.StatesCompared, predictor.StatesIgnored, predictor.LastComparedTick), Is.EqualTo((1, 2, 10)));
            Assert.That((game.Tick, predictor.Corrections, predictor.Resyncs, predictor.Faulted), Is.EqualTo((10, 0, 0, false)));
            Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), truth[10]), Is.True, "Ignored states leave the game as it was.");
        }

        // The client stood still while the server ran on without its controls. The first state past the client's tick puts it
        // on the server's run, as far ahead as it was at the first state; the controls it then sends are the ones the server
        // runs on, so from there every state agrees, bit for bit, and nothing is sent twice.
        [UnityTest, Timeout(180000)]
        public IEnumerator Client_WhenTheServerGetsAhead_ResynchronizesAndThenAgreesBitForBit()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            byte[][] truth = RunTruth(log, BotTicks);
            const int ticks = 900, stoodAt = 300, serverAt = 330, latency = 8;
            const int skipped = serverAt - stoodAt;
            // What the client sends: InputReplay plays its log in order, so after the resynchronization tick t gets the
            // controls recorded for tick t - skipped. The ticks in between are never sent; the server runs them on what was held.
            var clientSends = new InputLog();
            for (int t = 1; t <= ticks; t++) clientSends.Add(t <= stoodAt ? log[t - 1] : t <= serverAt ? default : log[t - 1 - skipped]);
            byte[][] server = RunServer(clientSends, ticks, t => t > stoodAt && t <= serverAt, out _);

            var sent = new List<int>();
            ClientPredictor predictor = StartClient(log, ticks, sent);
            predictor.InputConsumed += (tick, input) => Assert.That(SameInput(input, clientSends[tick - 1]), Is.True, $"premise: the controls for tick {tick} are the ones the server had.");
            for (int t = 1; t <= stoodAt; t++)
            {
                game.StepTick(predictor);
                if (t >= latency) Assert.That(predictor.OnServerState(server[t - latency]), Is.False, $"tick {t - latency}");
            }
            Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), truth[stoodAt]), Is.True);

            Assert.That(predictor.OnServerState(server[serverAt]), Is.True);
            Assert.That((predictor.Resyncs, predictor.ResyncSkippedTicks), Is.EqualTo((1, skipped)));
            Assert.That(game.Tick, Is.EqualTo(serverAt + latency), "The client is as far ahead again as at the first state.");
            Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), server[game.Tick]), Is.True, "The ticks it ran from the server's state are the server's.");
            List<int> expected = TickRange(1, stoodAt);
            expected.AddRange(TickRange(serverAt + 1, serverAt + latency));
            Assert.That(sent, Is.EqualTo(expected), "Every tick it ran is sent once; the ticks it never ran are not.");
            Assert.That(predictor.OnServerState(server[serverAt - 5]), Is.False);
            Assert.That(predictor.StatesIgnored, Is.EqualTo(1), "A state from before the one it went to.");

            while (game.Tick < ticks)
            {
                game.StepTick(predictor);
                predictor.OnServerState(server[game.Tick - latency]);
                Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), server[game.Tick]), Is.True, $"tick {game.Tick}");
            }
            Assert.That((predictor.Resyncs, predictor.Corrections, predictor.CatchUps, predictor.CaughtUpTicks, predictor.LargestJolt), Is.EqualTo((1, 0, 0, 0, 0f)), "A resynchronization is not a correction, and none was needed after it.");
            Assert.That(predictor.StatesCompared, Is.EqualTo(ticks - latency + 1 - skipped - latency), "Every state but the one it went to and those that never came was compared.");
            Debug.Log($"Net resync: stood at tick {stoodAt}, the server at {serverAt}; ran on to tick {serverAt + latency} in {predictor.ResyncMilliseconds:F3} ms; every state up to tick {ticks} agreed.");
        }

        // How far ahead a resynchronization goes: the lead at the first state taken, at most MaxLead, never measured again (right
        // after a standstill it would be next to nothing), and never past the caller's last tick.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_AResynchronizationsLead_IsTheFirstStatesLead_CappedAndNotMeasuredAgain()
        {
            yield return Load();
            const int ticks = 260;
            InputLog log = RecordBot(ticks);
            byte[][] truth = RunTruth(log, ticks);

            ClientPredictor predictor = StartClient(log);
            for (int i = 0; i < 10; i++) game.StepTick(predictor);
            predictor.OnServerState(truth[7]);
            predictor.OnServerState(truth[40]);
            Assert.That(game.Tick, Is.EqualTo(43));
            // The server's state for the client's own tick: it is not ahead of it at all now.
            predictor.OnServerState(truth[43]);
            Assert.That((game.Tick, predictor.LastComparedTick), Is.EqualTo((43, 43)));
            predictor.OnServerState(truth[60]);
            Assert.That(game.Tick, Is.EqualTo(63), "The lead of the first state, not the last one.");
            Assert.That((predictor.Resyncs, predictor.ResyncSkippedTicks, predictor.Faulted), Is.EqualTo((2, 30 + 17, false)));

            predictor = StartClient(log);
            for (int i = 0; i < 200; i++) game.StepTick(predictor);
            predictor.OnServerState(truth[0]);
            predictor.OnServerState(truth[230]);
            Assert.That(game.Tick, Is.EqualTo(230 + ClientPredictor.MaxLead));

            foreach (int limit in new[] { 45, 40 })
            {
                var sent = new List<int>();
                predictor = StartClient(log, limit, sent);
                for (int i = 0; i < 10; i++) game.StepTick(predictor);
                predictor.OnServerState(truth[0]);
                predictor.OnServerState(truth[40]);
                Assert.That((game.Tick, game.IsRunning, predictor.Resyncs), Is.EqualTo((limit, true, 1)), $"limit {limit}");
                List<int> expected = TickRange(1, 10);
                expected.AddRange(TickRange(41, limit));
                Assert.That(sent, Is.EqualTo(expected), $"limit {limit}");
            }
        }

        // A caller that knows how long messages take says how far ahead a resynchronization goes; that comes before the lead of the
        // first state, with the same limits. Until it does, the rule above holds.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_AResynchronizationsLead_IsTheCallersOnceItSaysOne()
        {
            yield return Load();
            const int ticks = 160;
            InputLog log = RecordBot(ticks);
            byte[][] truth = RunTruth(log, ticks);

            ClientPredictor predictor = StartClient(log);
            for (int i = 0; i < 10; i++) game.StepTick(predictor);
            predictor.OnServerState(truth[7]);
            predictor.SetResyncLead(12);
            predictor.OnServerState(truth[40]);
            Assert.That((game.Tick, predictor.Resyncs), Is.EqualTo((52, 1)), "The caller's lead, not the first state's 3.");
            predictor.SetResyncLead(5);
            predictor.OnServerState(truth[60]);
            Assert.That(game.Tick, Is.EqualTo(65), "It may say another one at any time.");
            predictor.SetResyncLead(ClientPredictor.MaxLead + 100);
            predictor.OnServerState(truth[80]);
            Assert.That((game.Tick, predictor.Resyncs, predictor.Faulted), Is.EqualTo((80 + ClientPredictor.MaxLead, 3, false)));
            Assert.Throws<ArgumentOutOfRangeException>(() => predictor.SetResyncLead(0));

            // Said before the run starts, which clears the predictor; and never past the caller's last tick.
            activePredictor.Detach();
            predictor = new ClientPredictor(game, new InputReplay(log), 45);
            activePredictor = predictor;
            predictor.SetResyncLead(12);
            game.SetInputSource(predictor);
            game.StartRun();
            predictor.AfterTick();
            predictor.OnServerState(truth[20]);
            Assert.That(game.Tick, Is.EqualTo(32), "The server was ahead from the first state on: the caller's lead, not DefaultLead.");
            predictor.OnServerState(truth[40]);
            Assert.That(game.Tick, Is.EqualTo(45));
        }

        // The newest tick the server is known to have run: also that of a state held until the ticks owed have been run.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_TheNewestServerTick_IsTheOneTakenOrHeld()
        {
            yield return Load();
            const int ticks = 80;
            InputLog log = RecordBot(ticks);
            byte[][] truth = RunTruth(log, ticks);
            ClientPredictor predictor = PredictorAt10(log);
            Assert.That(predictor.NewestServerTick, Is.EqualTo(-1));
            predictor.ReceiveServerState(truth[4]);
            Assert.That((predictor.NewestServerTick, predictor.LastComparedTick), Is.EqualTo((4, 4)));
            predictor.ReceiveServerState(truth[30]);
            predictor.ReceiveServerState(truth[25]);
            Assert.That((predictor.NewestServerTick, predictor.LastComparedTick, predictor.HasHeldState), Is.EqualTo((30, 4, true)));
            // The ticks that were owed are run first; then the state is behind the client, and nothing is resynchronized.
            for (int i = 0; i < 25; i++) game.StepTick(predictor);
            Assert.That(predictor.ApplyHeldState(), Is.False);
            Assert.That((predictor.NewestServerTick, predictor.LastComparedTick, predictor.Resyncs, predictor.Corrections, game.Tick), Is.EqualTo((30, 30, 0, 0, 35)));
        }

        // The server missed one input. Its states are lost, overtake each other and come twice, with a fixed seed: the client is
        // corrected once, by the first state that differs and gets there, and is on the server's run from then on.
        [UnityTest, Timeout(180000)]
        public IEnumerator Client_StatesLostReorderedAndRepeated_AreCorrectedOnceAndFollowed()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            int dropTick = BiggestSteerChange(log, 600, 1000);
            byte[][] truth = RunTruth(log, BotTicks);
            byte[][] server = RunServer(log, BotTicks, dropTick, out _);

            var random = new System.Random(20261224);
            var arrivals = new List<int>[BotTicks + 1];
            int lost = 0, repeated = 0;
            void Arrive(int step, int tick)
            {
                if (step > BotTicks) return;
                (arrivals[step] ??= new List<int>()).Add(tick);
            }
            for (int t = 0; t <= BotTicks; t++)
            {
                if (random.NextDouble() < 0.3d) { lost++; continue; }
                int step = t + 5 + random.Next(0, 12);
                Arrive(step, t);
                if (random.NextDouble() < 0.2d) { repeated++; Arrive(step + random.Next(0, 8), t); }
            }
            Assert.That(lost, Is.GreaterThan(0).And.LessThan(BotTicks), "premise");
            Assert.That(repeated, Is.GreaterThan(0), "premise");

            ClientPredictor predictor = StartClient(log);
            int delivered = 0, newest = -1, older = 0;
            for (int step = 1; step <= BotTicks; step++)
            {
                game.StepTick(predictor);
                if (arrivals[step] != null)
                    foreach (int tick in arrivals[step])
                    {
                        delivered++;
                        if (tick <= newest) older++;
                        else newest = tick;
                        predictor.OnServerState(server[tick]);
                        Assert.That(predictor.LastComparedTick, Is.EqualTo(newest), "Only the newest counts.");
                    }
                byte[] want = newest < dropTick ? truth[step] : server[step];
                Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), want), Is.True, $"tick {step}, newest state {newest}, missed input {dropTick}");
            }
            Assert.That(older, Is.GreaterThan(0), "premise: some states must come late or twice.");
            Assert.That((predictor.StatesIgnored, predictor.StatesCompared), Is.EqualTo((older, delivered - older)));
            Assert.That((predictor.Corrections, predictor.Resyncs, predictor.Faulted), Is.EqualTo((1, 0, false)));
            Debug.Log($"Net unreliable states: {lost} of {BotTicks + 1} lost, {repeated} repeated, {older} ignored; first mismatch at tick {predictor.FirstMismatchTick} (missed input {dropTick}).");
        }

        // The checkpoint: a state of the server's is held against the history, and nothing else happens.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_ACheckpoint_MatchesOrDiffersOrHasNoRecord_AndChangesNothing()
        {
            yield return Load();
            const int ticks = 80;
            InputLog log = RecordBot(ticks);
            byte[][] truth = RunTruth(log, ticks);
            ClientPredictor predictor = PredictorAt20(log, truth);
            byte[] before = SimSnapshotCodec.Encode(game.CaptureSnapshot());
            SimSnapshot other = SimSnapshotCodec.Decode(truth[15]);
            byte[] different = SimSnapshotCodec.Encode(new SimSnapshot(15, other.Racer, other.Position + new Vector3(0f, 0.001f, 0f), other.Circuit));
            Assert.That(predictor.CheckHistory(truth[15]), Is.EqualTo(ClientPredictor.HistoryCheck.Match));
            Assert.That(predictor.CheckHistory(truth[20]), Is.EqualTo(ClientPredictor.HistoryCheck.Match), "the present tick");
            Assert.That(predictor.CheckHistory(different), Is.EqualTo(ClientPredictor.HistoryCheck.Mismatch));
            Assert.That(predictor.CheckHistory(truth[21]), Is.EqualTo(ClientPredictor.HistoryCheck.NoRecord), "It came before the client ran that tick.");
            Assert.That((game.Tick, predictor.StatesCompared, predictor.LastComparedTick, predictor.Corrections, predictor.FirstMismatchTick), Is.EqualTo((20, 10, 9, 0, -1)), "It only looks.");
            Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), before), Is.True);
            game.StepTick(predictor);
            Assert.That(predictor.CheckHistory(truth[21]), Is.EqualTo(ClientPredictor.HistoryCheck.Match), "Now it has.");

            // A resynchronization jumps over ticks: they have no record, which is no match.
            predictor.OnServerState(truth[40]);
            Assert.That(predictor.Resyncs, Is.EqualTo(1));
            Assert.That(predictor.CheckHistory(truth[30]), Is.EqualTo(ClientPredictor.HistoryCheck.NoRecord));
            Assert.That(predictor.CheckHistory(truth[40]), Is.EqualTo(ClientPredictor.HistoryCheck.NoRecord), "The state it went to is the server's own, not a prediction.");
            Assert.That(predictor.CheckHistory(truth[41]), Is.EqualTo(ClientPredictor.HistoryCheck.Match), "From there it predicts again.");

            // Nor is a state a correction put in place of the prediction: that tick was predicted wrong, whichever of the state
            // and the checkpoint comes first.
            predictor = PredictorAt20(log, truth);
            predictor.OnServerState(different);
            Assert.That(predictor.Corrections, Is.EqualTo(1));
            Assert.That(predictor.CheckHistory(different), Is.EqualTo(ClientPredictor.HistoryCheck.Mismatch), "The correction hides nothing.");

            // The client's run is over on a tick the server's run was still going: predicted wrong, on that tick and after it.
            predictor = PredictorAt20(log, truth);
            game.FailRun();
            Assert.That(predictor.CheckHistory(truth[20]), Is.EqualTo(ClientPredictor.HistoryCheck.Mismatch));
            Assert.That(predictor.CheckHistory(truth[30]), Is.EqualTo(ClientPredictor.HistoryCheck.Mismatch));
            Assert.That(predictor.CheckHistory(truth[19]), Is.EqualTo(ClientPredictor.HistoryCheck.Match));
        }

        // When a checkpoint is settled: not before the client gets to its tick, at once when the client's own run ended before it
        // (no tick will ever run, and the states that would put it back can be lost), and never as a pass when the tick was not
        // predicted.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_ACheckpointThatCameEarly_WaitsForItsTick_AndNeitherHangsNorPassesWithoutAPrediction()
        {
            yield return Load();
            const int ticks = 80;
            InputLog log = RecordBot(ticks);
            byte[][] truth = RunTruth(log, ticks);

            ClientPredictor predictor = PredictorAt20(log, truth);
            Assert.That(predictor.TryCheckpoint(truth[21], out _), Is.False, "It came before its tick.");
            Assert.That(predictor.Faulted, Is.False);
            game.StepTick(predictor);
            Assert.That(predictor.TryCheckpoint(truth[21], out ClientPredictor.HistoryCheck result), Is.True);
            Assert.That(result, Is.EqualTo(ClientPredictor.HistoryCheck.Match));

            predictor = PredictorAt20(log, truth);
            game.FailRun();
            Assert.That(predictor.TryCheckpoint(truth[25], out result), Is.True, "The client's run is over; it never gets to tick 25.");
            Assert.That((result, predictor.Faulted), Is.EqualTo((ClientPredictor.HistoryCheck.Mismatch, false)));

            predictor = PredictorAt20(log, truth);
            Assert.That(predictor.ReceiveServerState(truth[40]), Is.False);
            Assert.That(predictor.TryCheckpoint(truth[40], out _), Is.False, "The state held is to be gone to first.");
            Assert.That(predictor.Faulted, Is.False);
            Assert.That(predictor.ApplyHeldState(), Is.True);
            Assert.That(predictor.TryCheckpoint(truth[40], out _), Is.False);
            Assert.That(predictor.Faulted, Is.True, "A tick the client never predicted is not a pass.");
            Assert.That(predictor.FaultReason, Does.Contain("checkpoint").And.Contain("tick 40"));
        }

        // After a standstill the states the server sent meanwhile come all at once. The client goes to the newest, once, and is
        // then as far ahead of it as it was at the first state; also when it stood still because its run was paused.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_StatesOfAStandstillInOneBunch_AreOneResynchronizationToTheNewest()
        {
            yield return Load();
            const int ticks = 120;
            InputLog log = RecordBot(ticks);
            byte[][] truth = RunTruth(log, ticks);
            foreach (bool paused in new[] { false, true })
            {
                // Tick 20, the first state (tick 0) taken there: 20 ahead.
                ClientPredictor predictor = PredictorAt20(log, truth);
                var sent = new List<int>();
                predictor.InputConsumed += (tick, _) => sent.Add(tick);
                if (paused) game.TogglePause();
                for (int t = 10; t <= 60; t++) if (t != 58) Assert.That(predictor.ReceiveServerState(truth[t]), Is.False, $"tick {t}");
                // Overtaken by the newer ones.
                predictor.ReceiveServerState(truth[58]);
                Assert.That((game.Tick, predictor.LastComparedTick, predictor.HasHeldState), Is.EqualTo((20, 20, true)), $"paused {paused}: nothing is gone to yet.");
                Assert.That(predictor.ApplyHeldState(), Is.True);
                Assert.That((predictor.Resyncs, predictor.ResyncSkippedTicks, predictor.LastComparedTick, predictor.HasHeldState), Is.EqualTo((1, 40, 60, false)), $"paused {paused}");
                Assert.That((game.Tick, game.IsRunning, predictor.Corrections, predictor.Faulted), Is.EqualTo((80, true, 0, false)), $"paused {paused}: 20 ahead again.");
                Assert.That(predictor.StatesIgnored, Is.EqualTo(39), $"paused {paused}: ticks 21 to 59.");
                Assert.That(sent, Is.EqualTo(TickRange(61, 80)), $"paused {paused}");
                Assert.That(predictor.ApplyHeldState(), Is.False, "It is taken once.");
            }

            // An end that comes with them is the last word.
            ClientPredictor ended = PredictorAt20(log, truth);
            ended.ReceiveServerState(truth[30]);
            Assert.That(ended.OnServerEnd(truth[40], RaceWire.EndReason.Failed), Is.True);
            Assert.That((ended.HasHeldState, ended.ApplyHeldState(), game.Tick, game.HasFailed, ended.Resyncs), Is.EqualTo((false, false, 40, true, 0)));
        }

        // What the caller could not read, but cannot do without, breaks the prediction as anything else does.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_BrokenFromOutside_IsFaultedWithTheFirstCause()
        {
            yield return Load();
            InputLog log = RecordBot(80);
            ClientPredictor predictor = PredictorAt20(log, RunTruth(log, 80));
            predictor.Break("the first cause");
            predictor.Break("another");
            Assert.That((predictor.Faulted, predictor.FaultReason), Is.EqualTo((true, "the first cause")));
            Assert.Throws<InvalidOperationException>(() => game.StepTick(predictor));
        }

        // Without a state from the server the client runs on until its history would be overwritten. That breaks the prediction,
        // once and for good, instead of throwing anew on every tick.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_AWindowOfTicksWithoutAServerState_IsFaultedWithTheCause()
        {
            yield return Load();
            InputLog log = RecordBot(BotTicks);
            byte[][] truth = RunTruth(log, 100);
            foreach (int newest in new[] { -1, 100 })
            {
                var sent = new List<int>();
                ClientPredictor predictor = StartClient(log, int.MaxValue, sent);
                int last = Math.Max(newest, 0) + ClientPredictor.Window - 1;
                while (game.Tick < last)
                {
                    game.StepTick(predictor);
                    if (game.Tick == newest) predictor.OnServerState(truth[newest]);
                }
                Assert.That(predictor.Faulted, Is.False, $"newest state {newest}");
                var thrown = Assert.Throws<InvalidOperationException>(() => game.StepTick(predictor), $"newest state {newest}");
                Assert.That((predictor.Faulted, predictor.LastInputTick), Is.EqualTo((true, last)), $"newest state {newest}");
                string cause = predictor.FaultReason;
                Assert.That(cause, Does.Contain($"{ClientPredictor.Window} ticks").And.Contain($"tick {last + 1}"));
                Assert.That(thrown.Message, Does.Contain(cause));
                Assert.Throws<InvalidOperationException>(() => game.StepTick(predictor), "It stays broken.");
                Assert.Throws<InvalidOperationException>(() => predictor.OnServerState(truth[100]), "A state that comes after all does not mend it.");
                Assert.That(predictor.FaultReason, Is.EqualTo(cause), "The first cause stays.");
                Assert.That(sent, Is.EqualTo(TickRange(1, last)), "No controls were sent for the refused ticks.");
            }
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

        // The server missed an input shortly before its finish, and every state from that tick on was lost: the client hears only
        // the end. No state differed, so it is the end that corrects: the client is put in the state the server's run ended in,
        // on the server's tick, without having run it. With these latencies the client's own run has finished before that, in
        // another state, so its finish has been heard and is not heard again.
        [UnityTest, Timeout(300000)]
        public IEnumerator ClientEnd_WhenTheServerMissedAnInputBeforeItsFinishAndTheStatesAfterItAreLost_TakesTheServersEndedState()
        {
            yield return Load();
            InputLog bot = RecordBotToFinish(RaceTicksLimit);
            // The bot holds one steer all the way to the line, so there is nothing to miss there: it is let go for one tick, and
            // the client's own run is the bot's with that. The server, which misses it, goes on holding.
            int dropTick = game.Tick - 30;
            Assert.That(bot[dropTick - 2].Steer, Is.Not.EqualTo(0f), "premise: the bot must be steering, or letting go is no change.");
            InputLog log = bot.CopyWith(dropTick - 1, WithSteer(bot[dropTick - 1], 0f));
            RunServerToEnd(log, RaceTicksLimit, 0, out ServerEnd own);
            Assert.That(own.Reason, Is.EqualTo(RaceWire.EndReason.Finished), "premise: the client's own run must finish.");
            int ownFinish = own.Tick;
            byte[] ownEnd = own.State;
            byte[][] server = RunServerToEnd(log, RaceTicksLimit, dropTick, out ServerEnd end);
            var serverEnded = EndedAt();
            Assert.That(end.Reason, Is.EqualTo(RaceWire.EndReason.Finished));
            Assert.That(end.Tick, Is.GreaterThan(dropTick), "premise: the server's run must go on past the missed input.");
            Assert.That(SimSnapshotCodec.SameState(end.State, ownEnd), Is.False, "premise: the missed input must change the state the run ends in.");

            foreach (int latency in new[] { 5, 15, 40 })
            {
                ClientPredictor predictor = StartClient(log);
                int finishes = 0;
                Action<RaceCue> hear = cue => { if (cue == RaceCue.Finish) finishes++; };
                game.CuePlayed += hear;
                bool corrected;
                try
                {
                    corrected = StepClientToEnd(predictor, server, end, latency, null, lostFrom: dropTick);
                }
                finally
                {
                    game.CuePlayed -= hear;
                }
                Assert.That(corrected, Is.True, $"latency {latency}: the client's own finish is not the server's, so the end must correct it.");
                Assert.That(predictor.Corrections, Is.EqualTo(1), $"latency {latency}: every state that came agreed; the end is the one correction.");
                Assert.That(predictor.FirstMismatchTick, Is.EqualTo(end.Tick), $"latency {latency}: the first disagreement is the end's.");
                Assert.That((predictor.ReplayedTicks, predictor.Resyncs, predictor.LargestJolt), Is.EqualTo((0, 0, 0f)), $"latency {latency}: nothing is run again.");
                Assert.That(predictor.StatesCompared, Is.EqualTo(dropTick), $"latency {latency}: the states before the missed input (ticks 0..{dropTick - 1}) are compared.");
                Assert.That((predictor.Faulted, predictor.ServerEnded, predictor.EndTick, predictor.EndReason), Is.EqualTo((false, true, end.Tick, end.Reason)), $"latency {latency}");
                Assert.That(EndedAt(), Is.EqualTo(serverEnded), $"latency {latency}: the client's run must end exactly where the server's did (tick, reason, position, progress).");
                Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureEndedSnapshot()), end.State), Is.True, $"latency {latency}: the ended state is the server's, bit for bit.");
                Assert.That(finishes, Is.EqualTo(1), $"latency {latency}: the finish is heard once.");
            }
            Debug.Log($"Net end after a loss: the server missed tick {dropTick} and finished on tick {end.Tick} (the client's own run on tick {ownFinish}); the client took its ended state.");
        }

        // The reliable end can overtake the unreliable states and reach a client that is nowhere near it. The client then ends
        // there without having finished itself, so the finish is heard now, once; the states still under way are ignored, and
        // no tick runs any more. A second end is a bug.
        [UnityTest, Timeout(600000)]
        public IEnumerator ClientEnd_BeforeTheLastStatesAndTheClientsOwnFinish_IsTakenAtOnce_AndLaterStatesAreIgnored()
        {
            yield return Load();
            InputLog log = RecordBotToFinish(RaceTicksLimit);
            byte[][] server = RunServerToEnd(log, RaceTicksLimit, 0, out ServerEnd end);
            var serverEnded = EndedAt();
            ClientPredictor predictor = PredictorAt20(log, server);
            int finishes = 0;
            Action<RaceCue> hear = cue => { if (cue == RaceCue.Finish) finishes++; };
            game.CuePlayed += hear;
            try
            {
                Assert.That(predictor.OnServerEnd(end.State, end.Reason), Is.True);
                Assert.That(finishes, Is.EqualTo(1), "The client never finished itself, so the end must be heard.");
                Assert.That((predictor.ServerEnded, predictor.EndTick, predictor.EndReason, predictor.Corrections, predictor.Faulted), Is.EqualTo((true, end.Tick, end.Reason, 1, false)));
                Assert.That(EndedAt(), Is.EqualTo(serverEnded));

                Assert.That(predictor.OnServerState(server[end.Tick - 1]), Is.False, "A state that comes after the end says nothing new.");
                Assert.That(predictor.OnServerState(server[12]), Is.False);
                Assert.That((predictor.StatesIgnored, predictor.StatesCompared, predictor.Faulted), Is.EqualTo((2, 10, false)));
                game.StepTick(predictor);
                Assert.That(EndedAt(), Is.EqualTo(serverEnded), "Nothing runs or changes after the end.");
                Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureEndedSnapshot()), end.State), Is.True);

                Assert.Throws<InvalidOperationException>(() => predictor.OnServerEnd(end.State, end.Reason), "A second end is a bug.");
                Assert.That(predictor.Faulted, Is.True);
                Assert.That(predictor.FaultReason, Does.Contain($"tick {end.Tick}").And.Contain("already ended"));
                Assert.That(finishes, Is.EqualTo(1));
            }
            finally
            {
                game.CuePlayed -= hear;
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

        // An end needs no state before it: the client takes it past ticks whose states it never got, behind its own tick or ahead
        // of it. An end that cannot be taken is a bug: the predictor is Faulted (with the cause) and refuses everything after;
        // a refused end leaves the game as it was. Each case starts from its own fresh client.
        [UnityTest, Timeout(120000)]
        public IEnumerator ClientEnd_WithoutTheStateForTheTickBeforeIt_IsTaken_AndABrokenOneThrowsLoudly()
        {
            yield return Load();
            const int ticks = 60;
            InputLog log = RecordBot(ticks);
            byte[][] truth = RunTruth(log, ticks);

            foreach ((int endTick, string why) in new[]
            {
                (12, "The client is past it; the state for tick 11 was never compared."),
                (20, "The client is on it, still running."),
                (35, "The client has not got to it."),
            })
            {
                byte[] state = FailedStateAt(log, endTick);
                ClientPredictor taken = PredictorAt20(log, truth);
                int cues = 0;
                Action<RaceCue> hear = cue => cues++;
                game.CuePlayed += hear;
                Assert.That(taken.OnServerEnd(state, RaceWire.EndReason.Failed), Is.True, why);
                game.CuePlayed -= hear;
                Assert.That((taken.ServerEnded, taken.EndTick, taken.EndReason, taken.Faulted), Is.EqualTo((true, endTick, RaceWire.EndReason.Failed, false)), why);
                Assert.That((taken.Corrections, taken.FirstMismatchTick, taken.ReplayedTicks, taken.Resyncs), Is.EqualTo((1, endTick, 0, 0)), why);
                Assert.That((game.Tick, game.HasFailed), Is.EqualTo((endTick, true)), why);
                Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureEndedSnapshot()), state), Is.True, why);
                Assert.That(cues, Is.EqualTo(0), why + " A fall that ends a run has no sound of its own.");
                game.StepTick(taken);
                Assert.That((game.Tick, taken.LastInputTick), Is.EqualTo((endTick, 20)), why + " No tick runs after it.");
            }

            byte[] good = FailedStateAt(log, 35);
            var cut = new byte[good.Length - 1];
            Array.Copy(good, cut, cut.Length);
            var padded = new byte[good.Length + 1];
            Array.Copy(good, padded, good.Length);
            foreach ((byte[] state, RaceWire.EndReason reason, int endTick, string what) in new[]
            {
                (cut, RaceWire.EndReason.Failed, 35, "a byte short"),
                (padded, RaceWire.EndReason.Failed, 35, "a byte long"),
                (good, (RaceWire.EndReason)3, 35, "an unknown reason"),
                (good, RaceWire.EndReason.Finished, 35, "a finish with laps to go"),
                (FailedStateAt(log, 9), RaceWire.EndReason.Failed, 9, "a tick whose state said the run was going"),
            })
            {
                ClientPredictor refused = PredictorAt20(log, truth);
                byte[] stateBefore = SimSnapshotCodec.Encode(game.CaptureSnapshot());
                Assert.That(() => refused.OnServerEnd(state, reason), Throws.Exception, what);
                Assert.That((refused.ServerEnded, refused.Corrections, refused.FirstMismatchTick), Is.EqualTo((false, 0, -1)), what);
                Assert.That((game.Tick, game.IsRunning), Is.EqualTo((20, true)), $"{what}: a refused end must not touch the game.");
                Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), stateBefore), Is.True, $"{what}: a refused end must leave the game's state as it was.");
                // The refusal still breaks the prediction: the client cannot end its run as the server's did.
                Assert.That(refused.Faulted, Is.True, $"{what}: a refused end must leave the predictor faulted.");
                string firstCause = refused.FaultReason;
                Assert.That(firstCause, Does.Contain($"tick {endTick}"), $"{what}: the fault keeps its cause and tick.");
                var refusedConsume = Assert.Throws<InvalidOperationException>(() => refused.Consume(), $"{what}: a faulted predictor gives no controls.");
                Assert.That(refusedConsume.Message, Does.Contain(firstCause), $"{what}: the refusal carries the cause.");
                Assert.Throws<InvalidOperationException>(() => game.StepTick(refused), $"{what}: a tick on a faulted predictor must not run quietly.");
                Assert.Throws<InvalidOperationException>(() => refused.OnServerState(truth[10]), $"{what}: a faulted predictor compares no more states.");
                Assert.Throws<InvalidOperationException>(() => refused.OnServerEnd(good, RaceWire.EndReason.Failed), $"{what}: a faulted predictor takes no other end, not even a good one.");
                Assert.That((refused.ServerEnded, refused.Corrections), Is.EqualTo((false, 0)), what);
                // A new race needs a new predictor: Clear is a restart, which a network race does not have
                // (Client_RestartedDuringARace_IsFaultedAndStaysFaulted).
                refused.Clear();
                Assert.That((refused.Faulted, refused.FaultReason), Is.EqualTo((true, firstCause)), $"{what}: nothing lifts the fault, and the first cause stays.");
            }
        }

        // ---- the client's run ended first ---------------------------------------------------------------

        // The client fired the slingshot on the tick F its run finishes (FindClientOnlyFinish),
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

        // The client predicted a finish far ahead of the newest state taken, and the server's run was still going. The live ticks
        // of the catch-up go no further past that state than the client may be ahead (ClientPredictor.MaxLead): the server's
        // window for inputs is made for that.
        [UnityTest, Timeout(300000)]
        public IEnumerator ClientEnd_CatchingUpFromFarAhead_StopsAtTheMostTheClientMayBeAhead()
        {
            yield return Load();
            InputLog log = RecordBotToFinish(RaceTicksLimit);
            int finish = game.Tick;
            byte[][] truth = RunTruth(log, finish - 1);
            const int latency = 70;
            var sent = new List<int>();
            ClientPredictor predictor = StartClient(log, int.MaxValue, sent);
            for (int t = 1; t <= finish; t++)
            {
                game.StepTick(predictor);
                if (t >= latency) predictor.OnServerState(truth[t - latency]);
            }
            Assert.That((game.HasFinished, predictor.ClientEndTick), Is.EqualTo((true, finish)), "Premise: the client's own run finished.");
            Assert.That(predictor.ClientEndLead, Is.GreaterThan(ServerInputBuffer.Window), "Premise: it was further ahead than the server takes inputs for.");
            // Where the run was 400 ticks earlier, as if the server were only that far now.
            const int past = 5;
            byte[] behind = (byte[])truth[finish - 400].Clone();
            BitConverter.GetBytes(finish + past).CopyTo(behind, 0);
            Assert.That(SimSnapshotCodec.TickOf(behind), Is.EqualTo(finish + past));
            predictor.OnServerState(behind);
            Assert.That((game.IsRunning, game.Tick), Is.EqualTo((true, finish + past + ClientPredictor.MaxLead)));
            Assert.That(predictor.CaughtUpTicks, Is.EqualTo(ClientPredictor.MaxLead));
            Assert.That(sent[sent.Count - 1], Is.EqualTo(finish + past + ClientPredictor.MaxLead), "No input goes out for a later tick.");
        }

        // ---- a server and a client, connected ------------------------------------------------------------

        private static void ExpectWarning(string pattern) =>
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(pattern));

        private static PendingClients WaitingOn(RaceServer server) =>
            (PendingClients)Private(typeof(RaceServer), "pending").GetValue(server);

        // Replace the sender before the transport connects. The real sender still goes through Netcode.
        private static DelayedSender HoldHello(RaceClient client) => HoldMessage(client, "race.hello");

        private static DelayedSender HoldMessage(RaceClient client, string held)
        {
            FieldInfo field = Private(typeof(RaceClient), "delayed");
            var real = (DelayedSender)field.GetValue(client);
            field.SetValue(client, new DelayedSender((name, reliable, bytes) =>
            {
                if (name == held) return;
                real.Send(name, reliable, bytes, 0d);
                real.Pump(double.MaxValue);
            }, 0d, 0d, 0d, 1));
            return real;
        }

        private static void SendNow(DelayedSender sender, string name, byte[] bytes)
        {
            sender.Send(name, true, bytes, 0d);
            sender.Pump(double.MaxValue);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AnEmptyOrOversizedPassword_IsRefusedAtBothEnds()
        {
            yield return Load();
            var worlds = new[] { RaceWorld.FromScene(SceneManager.GetActiveScene()) };
            var host = new GameObject("RaceServer and RaceClient");
            hosts.Add(host);
            RaceServer server = host.AddComponent<RaceServer>();
            RaceClient client = host.AddComponent<RaceClient>();
            foreach (string invalid in new[] { "", new string('가', 11) })
            {
                Assert.Throws<ArgumentException>(() => server.Configure(worlds, 7847, 3, 0d, 0d, 1, 0f, password: invalid));
                Assert.Throws<ArgumentException>(() => client.Configure(game, new InputReplay(new InputLog()), "127.0.0.1",
                    7847, 0d, 0d, 2, 200, false, false, password: invalid));
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_OnlyTheRightPasswordGetsAPlace_AndAnOpenRoomIgnoresIt()
        {
            yield return Load();
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetActiveScene());
            Time.timeScale = 1f;
            const string password = "room가";
            var worlds = new RaceWorld[2];
            worlds[0] = world;
            yield return FillWorlds(worlds);
            RaceServer server = MakeServer(worlds, 7840, 0d, 0, password: password);
            RaceStandings room = server.Standings;
            foreach (string wrong in new[] { "room나", null })
            {
                ExpectWarning("sending it away .*race[.]wrong-password");
                RaceClient client = MakeClient(7840, 200, new InputReplay(new InputLog()), password: wrong);
                yield return Until(() => client.LeftRace, 10f);
                Assert.That((client.Connected, client.LeftBecause, client.GoReceived), Is.EqualTo((true, RaceServer.WrongPasswordReason, false)));
                Assert.That(HasClient(server, 0), Is.False);
                Assert.That(server.Standings, Is.SameAs(room));
                UnityEngine.Object.Destroy(client.gameObject);
                yield return null;
            }
            RaceClient right = MakeClient(7840, 200, new InputReplay(new InputLog()), password: password);
            yield return Until(() => HasClient(server, 0), 10f);
            Assert.That(right.Connected && HasClient(server, 0), Is.True);
            right.Disconnect();
            yield return null;
            yield return CloseAll();

            server = MakeServer(worlds, 7841, 0d, 0);
            RaceClient extra = MakeClient(7841, 200, new InputReplay(new InputLog()), password: password);
            yield return Until(() => HasClient(server, 0), 10f);
            Assert.That(extra.Connected && HasClient(server, 0), Is.True);
            yield return CloseAll();
        }

        [Test]
        public void Bootstrap_APasswordOptionWithoutItsValue_IsRefusedWithoutTellingWhatStoodThere()
        {
            MethodInfo password = typeof(ProtoHarness.Net.RaceBootstrap).GetMethod("Password", BindingFlags.NonPublic | BindingFlags.Static);
            object Read(params string[] args) => password.Invoke(null, new object[] { args });
            Assert.That(Read("-raceServer"), Is.Null);
            Assert.That(Read("-raceServer", "-racePassword", "room", "-raceQuitWhenEmpty"), Is.EqualTo("room"));
            foreach (string[] args in new[] { new[] { "-racePassword" }, new[] { "-racePassword", "-raceQuitWhenEmpty" } })
            {
                var thrown = Assert.Throws<TargetInvocationException>(() => Read(args));
                Assert.That(thrown.InnerException, Is.TypeOf<ArgumentException>());
                Assert.That(thrown.InnerException.Message, Does.Not.Contain("QuitWhenEmpty"));
            }
        }

        // The twentieth refusal of a room is the last to get a line of its own; the rest are told in one.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AfterTwentyRefusals_TheRestAreOnlyCounted()
        {
            yield return Load();
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetActiveScene());
            Time.timeScale = 1f;
            RaceServer server = MakeServer(new[] { world }, 7848, 0d, 0, password: "room");
            FieldInfo refusals = Private(typeof(RaceServer), "refusals");
            refusals.SetValue(server, 19L);
            int lines = 0;
            int summaries = 0;
            void Watch(string line, string stack, LogType type)
            {
                if (line.Contains("sending it away (" + RaceServer.WrongPasswordReason)) lines++;
                if (line.Contains("RaceServer: 2 further refusals in this room")) summaries++;
            }
            Application.logMessageReceived += Watch;
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    RaceClient client = MakeClient(7848, 200, new InputReplay(new InputLog()));
                    yield return Until(() => client.LeftRace, 10f);
                    Assert.That(client.LeftBecause, Is.EqualTo(RaceServer.WrongPasswordReason), "It is told why all the same.");
                    UnityEngine.Object.Destroy(client.gameObject);
                    yield return null;
                }
                Assert.That((refusals.GetValue(server), lines, summaries), Is.EqualTo(((object)22L, 1, 0)));
                yield return CloseAll();
                Assert.That(summaries, Is.EqualTo(1));
            }
            finally
            {
                Application.logMessageReceived -= Watch;
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_ADifferentProtocolVersion_NeverConnects()
        {
            yield return Load();
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetActiveScene());
            Time.timeScale = 1f;
            RaceServer server = MakeServer(new[] { world }, 7842, 0d, 0);
            ExpectWarning("NetworkConfig mismatch");
            ExpectWarning("RACE-CLIENT-LEFT reason=race[.]connect-failed connected=False");
            RaceClient client = MakeClient(7842, 200, new InputReplay(new InputLog()));
            // No frame has run. On transport connect SendConnectionRequest calls GetConfig(false), bypassing the cache.
            object manager = Private(typeof(RaceClient), "manager").GetValue(client);
            object config = manager.GetType().GetField("NetworkConfig").GetValue(manager);
            FieldInfo version = config.GetType().GetField("ProtocolVersion");
            Assert.That(version.GetValue(config), Is.EqualTo(RaceWire.ProtocolVersion));
            version.SetValue(config, (ushort)(RaceWire.ProtocolVersion + 1));
            yield return Until(() => client.LeftRace, 30f);
            Assert.That((client.Connected, client.LeftBecause), Is.EqualTo((false, RaceClient.ConnectFailedReason)));
            Assert.That((HasClient(server, 0), WaitingOn(server).Count), Is.EqualTo((false, 0)));
            yield return CloseAll();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_BeforeHello_OnlyTimeIsIgnored(
            [Values("time only", "input", "short", "long", "bad UTF-8", "server message", "choice")] string first)
        {
            yield return Load();
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetActiveScene());
            Time.timeScale = 1f;
            var worlds = new RaceWorld[2];
            worlds[0] = world;
            yield return FillWorlds(worlds);
            RaceServer server = MakeServer(worlds, 7843, 0d, 0, password: "\uFFFD");
            string reason = first == "time only" ? RaceServer.NoHelloReason :
                first == "bad UTF-8" ? RaceServer.WrongPasswordReason : RaceServer.ViolationReason;
            ExpectWarning("sending it away .*" + System.Text.RegularExpressions.Regex.Escape(reason));
            RaceClient client = MakeClient(7843, 200, new InputReplay(new InputLog()));
            DelayedSender sender = HoldHello(client);
            yield return Until(() => client.Connected, 10f);
            Assert.That(client.Connected, Is.True);
            Assert.That(HasClient(server, 0), Is.False);
            switch (first)
            {
                case "time only": break; // RaceClient keeps asking.
                case "input": SendNow(sender, "race.input", RaceWire.EncodeInputs(1, 1, new TickInput[1], 1)); break;
                case "short": SendNow(sender, "race.hello", new byte[] { 1 }); break;
                case "long": SendNow(sender, "race.hello", new byte[1000]); break;
                case "bad UTF-8": SendNow(sender, "race.hello", new byte[] { 1, 1, 255 }); break;
                case "server message": SendNow(sender, "race.go", RaceWire.EncodeGo(1, 2, 3, 3, 1d)); break;
                case "choice": SendNow(sender, "race.choice", RaceWire.EncodeChoice("", true)); break;
                default: throw new ArgumentException("Unknown first message.", nameof(first));
            }
            yield return Until(() => client.LeftRace, 15f);
            Assert.That((client.LeftBecause, client.GoReceived, HasClient(server, 0)), Is.EqualTo((reason, false, false)));
            Assert.That(WaitingOn(server).Count, Is.Zero);
            yield return CloseAll();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AHelloAfterAClockRequestGetsAPlace_ASecondHelloLosesIt()
        {
            yield return Load();
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetActiveScene());
            Time.timeScale = 1f;
            var worlds = new RaceWorld[2];
            worlds[0] = world;
            yield return FillWorlds(worlds);
            RaceServer server = MakeServer(worlds, 7844, 0d, 0);
            RaceClient client = MakeClient(7844, 200, new InputReplay(new InputLog()));
            DelayedSender sender = HoldHello(client);
            yield return Until(() => client.Connected, 10f);
            Assert.That(client.Connected, Is.True);
            SendNow(sender, "race.time", RaceWire.EncodeTimeRequest(Time.realtimeSinceStartupAsDouble));
            SendNow(sender, "race.hello", RaceWire.EncodeHello(null));
            yield return Until(() => HasClient(server, 0), 5f);
            Assert.That(HasClient(server, 0), Is.True);
            ClientGuard guard = GuardOf(server, 0);
            Assert.That(guard.Violations, Is.Zero);
            ExpectWarning("first violation, a hello");
            ExpectWarning("is sent away: malformed message");
            SendNow(sender, "race.hello", RaceWire.EncodeHello(null));
            yield return Until(() => client.LeftRace, 5f);
            Assert.That((client.LeftBecause, guard.Violations), Is.EqualTo((RaceServer.ViolationReason, 1)));
            yield return CloseAll();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_TwoHellosForTheLastPlace_TheFirstGetsItAndTheOtherHearsFull()
        {
            yield return Load();
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetActiveScene());
            Time.timeScale = 1f;
            RaceServer server = MakeServer(new[] { world }, 7845, 0d, 0);
            PendingClients pending = WaitingOn(server);
            RaceClient first = MakeClient(7845, 200, new InputReplay(new InputLog()));
            DelayedSender one = HoldHello(first);
            yield return Until(() => first.Connected && pending.Count == 1, 10f);
            Assert.That(first.Connected && pending.Count == 1, Is.True);
            RaceClient second = MakeClient(7845, 200, new InputReplay(new InputLog()));
            DelayedSender two = HoldHello(second);
            yield return Until(() => second.Connected && pending.Count == 2, 5f);
            Assert.That(second.Connected && pending.Count == 2, Is.True);
            // Let Netcode deliver both before the same server Update, even if they take different frames.
            server.enabled = false;
            SendNow(two, "race.hello", RaceWire.EncodeHello(null));
            SendNow(one, "race.hello", RaceWire.EncodeHello(null));
            bool Both() => pending[0].Answer == PendingClients.Result.Accepted && pending[1].Answer == PendingClients.Result.Accepted;
            yield return Until(Both, 5f);
            Assert.That(Both(), Is.True);
            ExpectWarning("all racers have a client.*race[.]full");
            server.enabled = true;
            yield return Until(() => first.GoReceived && second.LeftRace, 5f);
            Assert.That((first.GoReceived, second.LeftBecause), Is.EqualTo((true, RaceServer.FullReason)));
            yield return CloseAll();
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_EightWaitingKeepTheNinthOut_AndTheRaceGoesOn()
        {
            const ushort port = 7846;
            RaceServer server = null;
            RaceClient racer = null;
            yield return Connect(port, 5000, new InputReplay(new InputLog()), null, (s, c) => (server, racer) = (s, c));
            yield return Until(() => racer.Predictor.StatesCompared > 40, 15f);
            Assert.That(racer.Predictor.StatesCompared, Is.GreaterThan(40));
            // The extra clients need a game that will not run or be paused by their leaving.
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, RaceWorld.IsolatedLoad);
#endif
            Scene copy = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
            foreach (GameObject root in copy.GetRootGameObjects())
                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            ChainRushGame idle = RaceWorld.FromScene(copy).Game;
            Assert.That(idle, Is.Not.SameAs(game));
            RaceClient Extra() => MakeClient(port, 200, new InputReplay(new InputLog()), idle);
            ExpectWarning("connected after the race was told to go");
            RaceClient late = Extra();
            yield return Until(() => late.LeftRace, 10f);
            Assert.That(late.LeftBecause, Is.EqualTo(RaceServer.AlreadyStartedReason));
            var waiting = new List<RaceClient>();
            for (int i = 0; i < 8; i++)
            {
                RaceClient client = Extra();
                HoldHello(client);
                waiting.Add(client);
            }
            PendingClients pending = WaitingOn(server);
            yield return Until(() => pending.Count == 8 && waiting.TrueForAll(c => c.Connected), 10f);
            Assert.That(waiting.TrueForAll(c => c.Connected && !c.LeftRace), Is.True);
            Assert.That(pending.Count, Is.EqualTo(8));
            int tick = game.Tick;
            int compared = racer.Predictor.StatesCompared;
            int inputs = server.BufferOf(0).Received;
            ExpectWarning("waiting list full.*race[.]full");
            RaceClient ninth = Extra();
            yield return Until(() => ninth.LeftRace && game.Tick >= tick + 25, 5f);
            Assert.That(ninth.LeftBecause, Is.EqualTo(RaceServer.FullReason));
            Assert.That(pending.Count, Is.EqualTo(8));
            Assert.That(game.Tick, Is.GreaterThanOrEqualTo(tick + 25));
            Assert.That(racer.Predictor.StatesCompared, Is.GreaterThan(compared));
            Assert.That(server.BufferOf(0).Received, Is.GreaterThan(inputs));
            Assert.That((racer.LeftRace, racer.Predictor.Faulted, GuardOf(server, 0).Violations), Is.EqualTo((false, false, 0)));
            FieldInfo refusals = Private(typeof(RaceServer), "refusals");
            object refused = refusals.GetValue(server);
            foreach (RaceClient client in waiting) client.Disconnect();
            yield return Until(() => pending.Count == 0, 1f);
            Assert.That((pending.Count, server.IsRunning(0)), Is.EqualTo((0, true)));
            Assert.That(refusals.GetValue(server), Is.EqualTo(refused), "They must be forgotten for leaving, not for their time running out.");
            yield return CloseAll();
        }

        // The states for the last ticks before the target are lost, more of them than the client may be ahead. The ones after
        // the target are not compared, but they say that the server is there, so the client goes on to its last tick.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_WhenTheStatesBeforeTheLastTickAreLost_TheClientStillGetsThereAndFinishes()
        {
            const int ticks = 150;
            const int lostFrom = 100;
            RaceServer server = null;
            RaceClient client = null;
            yield return Connect(7801, ticks, new InputReplay(new InputLog()), (name, bytes) =>
            {
                if (name != "race.field") return bytes;
                int tick = FieldTick(bytes);
                return tick >= lostFrom && tick <= ticks ? null : bytes;
            }, (s, c) => (server, client) = (s, c));
            yield return Until(() => client.Finished, 15f);
            Assert.That(client.Predictor.Faulted, Is.False, client.Predictor.FaultReason);
            Assert.That((client.Finished, game.Tick), Is.EqualTo((true, ticks)), $"newest field taken {client.Predictor.LastComparedTick}, checkpoint {client.Checkpoint}");
        }

        // A resynchronization takes time, and the server runs on meanwhile: the client owes those ticks afterwards. Its controls
        // take 60 ms a tick here for as long as it resynchronizes.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_TheTimeAResynchronizationTakes_IsMadeUpForInTheNextFrame()
        {
            const int slowMs = 60;
            var live = new SlowInput();
            RaceClient client = null;
            yield return Connect(7802, 2000, live, null, (s, c) => client = c);
            yield return Until(() => client.Predictor.StatesCompared > 40, 15f);
            Assert.That(client.Predictor.StatesCompared, Is.GreaterThan(40), "Premise: the race is on.");
            // Hold client updates past MaxOwedTicks so the server gets ahead without pausing any world, and slow only the resync steps.
            int stalledAt = game.Tick;
            client.enabled = false;
            yield return Until(() => client.Predictor.NewestServerTick > stalledAt + RaceClock.MaxOwedTicks + 10, 5f);
            int slowFrom = stalledAt + RaceClock.MaxOwedTicks + 5;
            live.Active = () => game.Tick >= slowFrom;
            live.Milliseconds = slowMs;
            live.Taken = 0;
            client.enabled = true;
            yield return Until(() => client.Predictor.Resyncs > 0, 5f);
            live.Milliseconds = 0;
            live.Active = null;
            Assert.That(client.Predictor.Resyncs, Is.EqualTo(1), "Premise: the client resynchronized.");
            Assert.That(live.Taken, Is.GreaterThanOrEqualTo(4), "Premise: on live controls.");
            int spent = live.Taken * slowMs / 20;
            int before = game.Tick;
            yield return null;
            Assert.That(game.Tick - before, Is.GreaterThanOrEqualTo(spent - 2), $"The resynchronization took {live.Taken} x {slowMs} ms, {spent} ticks.");
        }

        // The go comes once. A client that cannot read it can never start.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AGoThatCannotBeRead_BreaksTheClient()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("RACE-CLIENT-FAULT .*go could not be read"));
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("a go is 15 bytes, not 14"));
            RaceClient client = null;
            RaceServer server = null;
            yield return Connect(7803, 200, new InputReplay(new InputLog()), (name, bytes) =>
            {
                if (name != "race.go") return bytes;
                var cut = new byte[bytes.Length - 1];
                Array.Copy(bytes, cut, cut.Length);
                return cut;
            }, (s, c) => (server, client) = (s, c));
            yield return Until(() => client.Predictor.Faulted, 5f);
            Assert.That((client.Predictor.Faulted, client.GoReceived), Is.EqualTo((true, false)));
            // It closes the connection too, so that its racer does not hold up the others.
            yield return Until(() => !HasClient(server, 0), 5f);
            Assert.That(HasClient(server, 0), Is.False);
            yield return CloseAll();
        }

        // Without the server's clock nobody knows when the race starts, and without its states nobody knows that it has: the
        // countdown stands, and says so once.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_WithoutTheServersClock_TheCountdownStandsAndSaysSo()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("RACE-CLIENT .*no answer about the server's clock"));
            RaceClient client = null;
            yield return Connect(7804, 200, new InputReplay(new InputLog()), (name, bytes) => name == "race.time" || name == "race.field" ? null : bytes, (s, c) => client = c);
            yield return Until(() => client.GoReceived, 5f);
            yield return new WaitForSecondsRealtime(4f);
            Assert.That((client.GoReceived, game.IsRunning, game.Tick), Is.EqualTo((true, false, 0)));
            Assert.That(client.Predictor.Faulted, Is.False);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_WhenTheServerSaysNothingForTenSeconds_TheClientBreaks()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"RACE-CLIENT-FAULT no server field came for 10 s.* dropped=\d"));
            bool silent = false;
            RaceClient client = null;
            yield return Connect(7805, 2000, new InputReplay(new InputLog()), (name, bytes) => silent && name == "race.field" ? null : bytes, (s, c) => client = c);
            yield return Until(() => client.Predictor.StatesCompared > 40, 15f);
            Assert.That(client.Predictor.StatesCompared, Is.GreaterThan(40), "Premise: the race is on.");
            silent = true;
            float from = Time.realtimeSinceStartup;
            yield return Until(() => client.Predictor.Faulted, 20f);
            Assert.That(client.Predictor.Faulted, Is.True);
            Assert.That(Time.realtimeSinceStartup - from, Is.InRange(9f, 15f));
            Assert.That(game.IsRunning, Is.False, "No tick runs on a broken prediction.");
            Assert.That(game.Tick, Is.LessThanOrEqualTo(client.Predictor.NewestServerTick + ClientPredictor.MaxLead));
        }

        // The server answers a second late. One client asks and leaves, and another takes its place before the answers are due:
        // they are not for the new one, whose own come a second after it asked. Alone, its leaving empties the room, which is made
        // new; with another client that stays, only its place changes hands.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AClientThatTakesAnothersPlace_GetsNoneOfItsAnswers([Values(false, true)] bool anotherStays)
        {
            const double delay = 1d;
            yield return Load();
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetActiveScene());
            Time.timeScale = 1f;
            ushort port = (ushort)(anotherStays ? 7828 : 7806);
            // One place more than there are clients, so the race never starts; no world is run.
            var worlds = new RaceWorld[anotherStays ? 3 : 2];
            worlds[0] = world;
            yield return FillWorlds(worlds);
            RaceServer server = MakeServer(worlds, port, delay, 0);
            int place = 0;
            RaceClient stays = null;
            if (anotherStays)
            {
                stays = MakeClient(port, 200, new InputReplay(new InputLog()));
                yield return Until(() => stays.Connected && HasClient(server, 0), 10f);
                Assert.That(stays.Connected && HasClient(server, 0), Is.True, "Premise: the one that stays is racer 0.");
                place = 1;
            }
            RaceStandings room = server.Standings;
            RaceClient first = MakeClient(port, 200, new InputReplay(new InputLog()));
            yield return Until(() => first.Connected, 10f);
            Assert.That(first.Connected, Is.True, "Premise: the first client is connected.");
            float asked = Time.realtimeSinceStartup;
            yield return Until(() => HasClient(server, place), 10f);
            Assert.That(HasClient(server, place), Is.True);
            object occupied = SlotOf(server, place);
            var answers = (DelayedSender)occupied.GetType().GetField("ToOwner").GetValue(occupied);
            yield return Until(() => answers.Pending > 0, 5f);
            Assert.That(answers.Pending, Is.Positive, "Premise: an answer for the first client is held back.");
            yield return new WaitForSecondsRealtime(0.1f);
            first.Disconnect();
            yield return Until(() => !HasClient(server, place), 5f);
            Assert.That(HasClient(server, place), Is.False, "Premise: it has left.");
            UnityEngine.Object.Destroy(first.gameObject);
            yield return null;

            RaceClient second = MakeClient(port, 200, new InputReplay(new InputLog()));
            yield return Until(() => second.Connected && HasClient(server, place), 10f);
            float connected = Time.realtimeSinceStartup;
            Assert.That(second.Connected && HasClient(server, place), Is.True, "Premise: the second client has its place.");
            Assert.That(ReferenceEquals(server.Standings, room), Is.EqualTo(anotherStays), "Premise: the room is made new only when nobody stays.");
            Assert.That(connected - asked, Is.LessThan(0.9f), "Premise: before the first one's answers were due.");
            var clock = (RaceClock)typeof(RaceClient).GetField("clock", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(second);
            yield return Until(() => clock.HasEstimate, 5f);
            Assert.That(clock.HasEstimate, Is.True, "Its own answers must come.");
            Assert.That(Time.realtimeSinceStartup - connected, Is.GreaterThan(0.95f), "An answer came sooner than its own could.");
            // As a client's process ends (RaceClient.QuitSoon): Netcode closes a connection at the end of a frame, and its manager
            // must still be there then.
            if (stays != null) stays.Disconnect();
            second.Disconnect();
            yield return null;
            yield return CloseAll();
        }

        // One comes and nobody else does. When the time to fill the race is over the one is sent away and told why, and the
        // place is free: the next one gets it, with the whole time to wait.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_WhenARaceDoesNotFill_EveryoneIsSentAwayAndTheNextMayWaitAsLong()
        {
            const double fill = 2d;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("RACE-SERVER-TIMEOUT only 1 of 2 racers have a client"));
            yield return Load();
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetActiveScene());
            Time.timeScale = 1f;
            // Two places, so the race never starts; neither world is run.
            var worlds = new RaceWorld[2];
            worlds[0] = world;
            yield return FillWorlds(worlds);
            RaceServer server = MakeServer(worlds, 7807, 0d, 0, fill: fill);
            RaceClient first = MakeClient(7807, 200, new InputReplay(new InputLog()));
            yield return Until(() => first.Connected, 10f);
            Assert.That(first.Connected, Is.True, "Premise: the first client is connected.");
            float connected = Time.realtimeSinceStartup;
            yield return Until(() => first.LeftRace, 10f);
            Assert.That((first.LeftRace, first.LeftBecause), Is.EqualTo((true, RaceServer.NotFilledReason)));
            // It heard that it is connected a few frames before its hello got it a place.
            Assert.That(Time.realtimeSinceStartup - connected, Is.InRange((float)fill - 0.5f, (float)fill + 3f));
            Assert.That((first.Predictor == null || !first.Predictor.Faulted, first.GoReceived), Is.EqualTo((true, false)), first.Predictor?.FaultReason);
            Assert.That(HasClient(server, 0), Is.False, "Its place must be free.");
            UnityEngine.Object.Destroy(first.gameObject);
            yield return null;

            RaceClient second = MakeClient(7807, 200, new InputReplay(new InputLog()));
            yield return Until(() => second.Connected && HasClient(server, 0), 10f);
            Assert.That(second.Connected && HasClient(server, 0), Is.True, "The next one must get the place.");
            yield return new WaitForSecondsRealtime((float)fill * 0.5f);
            Assert.That((second.LeftRace, HasClient(server, 0)), Is.EqualTo((false, true)), "Its own time has only begun.");
            yield return CloseAll();
        }

        // All that the client sends is lost, so the server hears no input once the race is on. It counts from the start, not from
        // the go, and sends the client away; the client says why and stands still, which is no fault.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AClientThatSendsNoInput_IsSentAwayAndStandsStillWithoutAFault()
        {
            const double limit = 1.5d;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"RACE-SERVER-TIMEOUT client \d+ \(racer 0\) sent no new input"));
            RaceServer server = null;
            RaceClient client = null;
            yield return Connect(7808, 5000, new InputReplay(new InputLog()), null, (s, c) => (server, client) = (s, c), input: limit, clientLoss: 1d);
            yield return Until(() => client.Predictor.StatesCompared > 0 || client.LeftRace, 15f);
            float started = Time.realtimeSinceStartup;
            Assert.That(client.LeftRace, Is.False, "The time before the start must not count.");
            yield return Until(() => client.LeftRace, 10f);
            Assert.That((client.LeftRace, client.LeftBecause), Is.EqualTo((true, RaceServer.NoInputReason)));
            Assert.That(Time.realtimeSinceStartup - started, Is.InRange((float)limit - 0.5f, (float)limit + 3f));
            Assert.That(client.InputsLost, Is.GreaterThan(0), "Premise: it did send.");
            yield return AssertStandsStill(client, game);
            Assert.That(server.IsRunning(0) || HasClient(server, 0), Is.False, "The racer must be free again.");
            yield return CloseAll();
        }

        // The first to finish waits for the other. Once both have, they have a moment with the final places, and the server lets
        // them go and takes the next one in.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_ARaceThatIsOverForEveryone_IsClosedWithTheFinalPlaces_AndTheRoomIsFree()
        {
            const double results = 1d;
            var pair = new Pair();
            yield return StartPair(7896, pair, results: results);
            RaceServer server = pair.Server;
            RaceClient one = pair.Clients[0], two = pair.Clients[1];
            yield return UntilBothRace(pair);
            PutBeforeTheFinish(pair.Worlds[0].Game);
            yield return Until(() => one.Finished && one.Standings[0].Status == RaceStandings.Status.Finished, 5f);
            Assert.That(RaceStandings.Describe(one.Standings), Does.Match(@"^0=Finished@\d+#1\?? 1=Running$"), "Premise.");
            yield return new WaitForSecondsRealtime((float)results + 1f);
            Assert.That((one.LeftRace, two.LeftRace), Is.EqualTo((false, false)), "The other one still races.");
            PutBeforeTheFinish(pair.Worlds[1].Game);
            yield return Until(() => server.Standings[1].Status == RaceStandings.Status.Finished, 5f);
            float over = Time.realtimeSinceStartup;
            yield return Until(() => one.LeftRace && two.LeftRace, 10f);
            Assert.That((one.LeftBecause, two.LeftBecause), Is.EqualTo((RaceServer.OverReason, RaceServer.OverReason)));
            Assert.That(Time.realtimeSinceStartup - over, Is.InRange((float)results - 0.3f, (float)results + 3f));
            foreach (RaceClient client in pair.Clients)
            {
                Assert.That((client.Finished, client.Predictor.Faulted), Is.EqualTo((true, false)), client.Predictor.FaultReason);
                Assert.That(RaceStandings.Describe(client.Standings), Does.Match(@"^0=Finished@\d+#1 1=Finished@\d+#2$"), "No place is provisional any more.");
            }
            yield return Until(() => server.Round == 0, 5f);
            Assert.That((server.Round, HasClient(server, 0), HasClient(server, 1)), Is.EqualTo((0u, false, false)));
            RaceClient next = MakeClient(7896, 5000, new InputReplay(new InputLog()), pair.ClientGames[0], byHand: true);
            yield return Until(() => next.Room != null || next.LeftRace, 10f);
            Assert.That((next.Room != null, next.LeftBecause), Is.EqualTo((true, (string)null)), "There is room for another race.");
            next.Disconnect();
            yield return null;
            yield return CloseAll();
        }

        // The same line again and again: whoever connects gets in, well within the lobby's 10 seconds. With the transport's own
        // times 7 of 50 never did (RaceNetwork.Create).
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_OverALineThatLosesPackets_EveryoneGetsInEveryTime()
        {
            const int rounds = 20;
            var pair = new Pair();
            line = new LossyRelay(7926, 0.2d, 50, 15, 77);
            yield return StartPair(7926, pair, byHand: true, through: line.Port);
            RaceClient[] clients = pair.Clients;
            var seconds = new List<float>();
            for (int round = 0; round < rounds; round++)
            {
                yield return LeaveAll(clients);
                foreach (RaceClient client in clients) UnityEngine.Object.Destroy(client.gameObject);
                yield return null;
                clients = new RaceClient[2];
                for (int i = 0; i < 2; i++) clients[i] = MakeClient(line.Port, 5000, new InputReplay(new InputLog()), pair.ClientGames[i], byHand: true);
                float from = Time.realtimeSinceStartup;
                yield return Until(() => clients[0].Connected && clients[1].Connected, 10f);
                seconds.Add(Time.realtimeSinceStartup - from);
                Assert.That((clients[0].Connected, clients[1].Connected), Is.EqualTo((true, true)), $"Round {round + 1} of {rounds}; the ones before took {string.Join(" ", seconds.ConvertAll(s => s.ToString("F2")))} s.");
            }
            seconds.Sort();
            TestContext.WriteLine($"{rounds} times two connected; the slower one after {seconds[rounds / 2]:F2} s in the middle and {seconds[rounds - 1]:F2} s at most; lost {line.LostToServer} to the server and {line.LostToClients} to the clients");
            Assert.That((line.LostToServer > 0, line.LostToClients > 0), Is.EqualTo((true, true)), "Premise: the line loses packets both ways.");
            yield return LeaveAll(clients);
            yield return CloseAll();
        }

        // Over a line that loses a fifth of the packets each way, 100 ms there and back and up to 30 more: two finish one after the
        // other, and both hear the final places, the same as the server's, before it lets them go (RaceBootstrap's 3 seconds).
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_OverALineThatLosesPackets_BothHearTheFinalPlacesInTime([Values(1, 2, 3, 4, 5)] int seed)
        {
            var pair = new Pair();
            line = new LossyRelay(7925, 0.2d, 50, 15, seed);
            yield return StartPair(7925, pair, results: 3d, through: line.Port);
            RaceServer server = pair.Server;
            RaceClient one = pair.Clients[0], two = pair.Clients[1];
            yield return UntilBothRace(pair);
            PutBeforeTheFinish(pair.Worlds[1].Game);
            yield return Until(() => one.Standings[1].Status == RaceStandings.Status.Finished && two.Finished, 10f);
            Assert.That((RaceStandings.Describe(one.Standings), two.Finished), Is.EqualTo((RaceStandings.Describe(server.Standings.ToArray()), true)));
            Assert.That(RaceStandings.Describe(one.Standings), Does.Match(@"^0=Running 1=Finished@\d+#1\??$"), "Premise: the other one still races.");
            PutBeforeTheFinish(pair.Worlds[0].Game);
            yield return Until(() => server.Standings[0].Status == RaceStandings.Status.Finished, 5f);
            float over = Time.realtimeSinceStartup;
            string final = RaceStandings.Describe(server.Standings.ToArray());
            Assert.That(final, Does.Match(@"^0=Finished@\d+#2 1=Finished@\d+#1$"));
            yield return Until(() => RaceStandings.Describe(one.Standings) == final && RaceStandings.Describe(two.Standings) == final, 10f);
            float places = Time.realtimeSinceStartup - over;
            TestContext.WriteLine($"both have the final places {places:F2} s after the last finish; lost {line.LostToServer} to the server and {line.LostToClients} to the clients, passed {line.Passed}");
            Assert.That((RaceStandings.Describe(one.Standings), RaceStandings.Describe(two.Standings)), Is.EqualTo((final, final)));
            // The clients may not have heard yet that they were sent away.
            Assert.That((IsKept(server, 0), IsKept(server, 1)), Is.EqualTo((true, true)), $"The places came after {places:F2} s, when the server had let go.");
            Assert.That((one.Finished, two.Finished, one.Predictor.Faulted, two.Predictor.Faulted), Is.EqualTo((true, true, false, false)));
            Assert.That((line.LostToServer > 0, line.LostToClients > 0), Is.EqualTo((true, true)), "Premise: the line loses packets both ways.");
            yield return LeaveAll(pair.Clients);
            yield return CloseAll();
        }

        // Nobody waits for ever for one that does not finish: from the first finish on it has only so long. Its run is not ended
        // for it, and the race is over without it. Before the first finish there is no such limit.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_ARacerThatDoesNotFinishInTimeAfterTheFirst_IsSentAway_AndTheRaceIsOver()
        {
            const double limit = 1.5d;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"RACE-SERVER-TIMEOUT client \d+ \(racer 1\) has not finished"));
            var pair = new Pair();
            yield return StartPair(7897, pair, finishLimit: limit, results: 1d);
            RaceServer server = pair.Server;
            RaceClient one = pair.Clients[0], two = pair.Clients[1];
            yield return UntilBothRace(pair);
            yield return new WaitForSecondsRealtime((float)limit + 1f);
            Assert.That((one.LeftRace, two.LeftRace), Is.EqualTo((false, false)), "Nobody has finished yet.");
            PutBeforeTheFinish(pair.Worlds[0].Game);
            yield return Until(() => server.Standings[0].Status == RaceStandings.Status.Finished, 5f);
            float finished = Time.realtimeSinceStartup;
            yield return Until(() => two.LeftRace, 10f);
            Assert.That((two.LeftRace, two.LeftBecause), Is.EqualTo((true, RaceServer.FinishLimitReason)));
            Assert.That(Time.realtimeSinceStartup - finished, Is.InRange((float)limit - 0.3f, (float)limit + 3f));
            Assert.That((two.Finished, two.Predictor.ServerEnded, two.Predictor.Faulted), Is.EqualTo((false, false, false)), "Its run was not ended.");
            Assert.That(one.LeftRace, Is.False, "The one that finished may see how it ends.");
            yield return Until(() => one.LeftRace, 10f);
            Assert.That((one.LeftBecause, one.Finished), Is.EqualTo((RaceServer.OverReason, true)));
            Assert.That(RaceStandings.Describe(one.Standings), Does.Match(@"^0=Finished@\d+#1 1=Left$"));
            yield return CloseAll();
        }

        // The longest time of a race comes before the one after the first finish. Whoever still races is sent away; the one that
        // has finished hears that they left and has its moment with the final places like after any other race.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AtTheLongestTime_TheOneThatFinishedStillGetsTheFinalPlaces()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("RACE-SERVER-TIMEOUT .*the limit is 900.0 s"));
            var pair = new Pair();
            yield return StartPair(7899, pair, finishLimit: 60d, results: 1d);
            RaceServer server = pair.Server;
            RaceClient one = pair.Clients[0], two = pair.Clients[1];
            yield return UntilBothRace(pair);
            PutBeforeTheFinish(pair.Worlds[0].Game);
            yield return Until(() => one.Finished && one.Standings[0].Status == RaceStandings.Status.Finished, 5f);
            Assert.That(RaceStandings.Describe(one.Standings), Does.Match(@"^0=Finished@\d+#1\?? 1=Running$"), "Premise.");
            Private(typeof(RaceServer), "startsAt").SetValue(server, Time.realtimeSinceStartupAsDouble - 1000d);
            float reached = Time.realtimeSinceStartup;
            yield return Until(() => two.LeftRace, 5f);
            Assert.That((two.LeftRace, two.LeftBecause, two.Finished), Is.EqualTo((true, RaceServer.TimeLimitReason, false)));
            yield return Until(() => one.LeftRace, 10f);
            Assert.That(RaceStandings.Describe(one.Standings), Does.Match(@"^0=Finished@\d+#1 1=Left$"), "Nobody races any more.");
            Assert.That((one.LeftRace, one.LeftBecause, one.Finished), Is.EqualTo((true, RaceServer.OverReason, true)));
            Assert.That(Time.realtimeSinceStartup - reached, Is.InRange(0.7f, 4f));
            yield return CloseAll();
        }

        // The time after the first finish needs a finish: one that fell is none, however long the other takes. Once both have
        // fallen the race is over like any other.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_WhenTheOnlyOneThatIsOverHasFallen_TheOtherHasAllItsTime()
        {
            const double limit = 1d;
            var pair = new Pair();
            yield return StartPair(7900, pair, finishLimit: limit, results: 1d);
            RaceServer server = pair.Server;
            RaceClient one = pair.Clients[0], two = pair.Clients[1];
            yield return UntilBothRace(pair);
            LetFall(pair.Worlds[0].Game);
            yield return Until(() => server.Standings[0].Status == RaceStandings.Status.Failed, 5f);
            Assert.That(RaceStandings.Describe(server.Standings.ToArray()), Does.Match(@"^0=Failed@\d+ 1=Running$"), "Premise.");
            yield return new WaitForSecondsRealtime((float)limit + 1.5f);
            Assert.That((one.LeftRace, two.LeftRace, two.Finished), Is.EqualTo((false, false, false)), "Nobody has finished.");
            LetFall(pair.Worlds[1].Game);
            yield return Until(() => one.LeftRace && two.LeftRace, 10f);
            foreach (RaceClient client in pair.Clients)
            {
                Assert.That((client.LeftBecause, client.Finished, client.Predictor.Faulted), Is.EqualTo((RaceServer.OverReason, true, false)), client.Predictor.FaultReason);
                Assert.That(RaceStandings.Describe(client.Standings), Does.Match(@"^0=Failed@\d+ 1=Failed@\d+$"));
            }
            yield return CloseAll();
        }

        // A second server on the same port says so and leaves its world as it was and no network manager; the first one goes on
        // taking clients in. Once that one is gone the second can begin after all.
        [UnityTest, Timeout(120000)]
        public IEnumerator Server_OnAPortThatIsTaken_RefusesLoudlyAndLeavesNothing()
        {
            const ushort port = 7921;
            yield return Load();
            var worlds = new RaceWorld[2];
            for (int i = 0; i < worlds.Length; i++)
            {
#if UNITY_EDITOR
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, RaceWorld.IsolatedLoad);
#endif
                Scene copy = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
                foreach (GameObject root in copy.GetRootGameObjects())
                {
                    foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                    foreach (Camera camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                }
                worlds[i] = RaceWorld.FromScene(copy);
            }
            MakeServer(new[] { worlds[0] }, port, 0d, 0);
            Assert.That(NetworkManagers(), Is.EqualTo(1), "Premise.");
            ChainRushGame given = worlds[1].Game;
            Assert.That((given.SelfStepping, given.AllowPause), Is.EqualTo((true, true)), "Premise: a server turns both off.");
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("address is already in use"));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Server failed to bind"));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Server is shutting down due to network transport start failure"));
            var refused = Assert.Throws<InvalidOperationException>(() => MakeServer(new[] { worlds[1] }, port, 0d, 0));
            Assert.That(refused.Message, Does.Contain($"could not listen on port {port}"));
            yield return null;
            Assert.That(NetworkManagers(), Is.EqualTo(1), "Only the first server's is left.");
            Assert.That((given.SelfStepping, given.AllowPause, given.ManualStart), Is.EqualTo((true, true, true)));
            Assert.That((hosts.Count, hosts[1] != null), Is.EqualTo((2, true)), "The server itself stays.");
            RaceServer second = hosts[1].GetComponent<RaceServer>();
            yield return AssertTakesAClientIn(port);
            UnityEngine.Object.Destroy(hosts[0]);
            for (int frame = 0; frame < 3; frame++) yield return null;
            Assert.That(NetworkManagers(), Is.Zero);
            second.Begin();
            yield return AssertTakesAClientIn(port);
            yield return CloseAll();
        }

        private IEnumerator AssertTakesAClientIn(ushort port)
        {
            RaceClient client = MakeClient(port, 5000, new InputReplay(new InputLog()), byHand: true);
            yield return Until(() => client.Room != null || client.LeftRace, 10f);
            Assert.That((client.Room != null, client.LeftBecause), Is.EqualTo((true, (string)null)));
            client.Disconnect();
            yield return null;
            UnityEngine.Object.Destroy(client.gameObject);
            yield return null;
        }

        private static int NetworkManagers()
        {
            int standing = 0;
            foreach (Transform any in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (any.name == "RaceNetworkManager") standing++;
            return standing;
        }

        // Without the two limits a race that is over stays as it is until its clients leave.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_WithoutLimitsAfterTheFinish_EveryoneStays()
        {
            var pair = new Pair();
            yield return StartPair(7898, pair);
            yield return UntilBothRace(pair);
            foreach (RaceWorld world in pair.Worlds) PutBeforeTheFinish(world.Game);
            yield return Until(() => pair.Clients[0].Finished && pair.Clients[1].Finished, 5f);
            yield return new WaitForSecondsRealtime(4f);
            Assert.That((pair.Clients[0].Finished, pair.Clients[1].Finished, pair.Clients[0].LeftRace, pair.Clients[1].LeftRace, pair.Server.Round),
                Is.EqualTo((true, true, false, false, 1u)));
            foreach (RaceClient client in pair.Clients) client.Disconnect();
            yield return null;
            yield return CloseAll();
        }

        // The server's run fails with its next tick, as one that falls does on a track that is no circuit: before anyone hears of
        // that tick.
        private static void LetFall(ChainRushGame run)
        {
            FieldInfo heard = Private(typeof(ChainRushGame), "TickCompleted");
            heard.SetValue(run, (Action<int>)(_ => run.FailRun()) + (Action<int>)heard.GetValue(run));
        }

        private static IEnumerator UntilBothRace(Pair pair)
        {
            bool Races(RaceClient client) => client.Predictor != null && client.Predictor.StatesCompared > 40;
            yield return Until(() => Races(pair.Clients[0]) && Races(pair.Clients[1]), 20f);
            Assert.That(Races(pair.Clients[0]) && Races(pair.Clients[1]), Is.True, "Premise: the race is on.");
        }

        // The race has a longest time. The client that is still on its way then is sent away like any other: its run is not ended
        // for it, which its prediction could not take. As long as it sent inputs it was not silent.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_PastTheLongestTimeOfARace_WhoeverIsLeftIsSentAwayWithoutAnEnd()
        {
            const double limit = 4d;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("RACE-SERVER-TIMEOUT the race started .* the 1 clients still here are sent away"));
            RaceClient client = null;
            yield return Connect(7809, 5000, new InputReplay(new InputLog()), null, (s, c) => client = c, input: 2d, longest: limit);
            yield return Until(() => client.Predictor.StatesCompared > 0 || client.LeftRace, 15f);
            float started = Time.realtimeSinceStartup;
            yield return Until(() => client.LeftRace, 15f);
            Assert.That((client.LeftRace, client.LeftBecause), Is.EqualTo((true, RaceServer.TimeLimitReason)));
            Assert.That(Time.realtimeSinceStartup - started, Is.InRange((float)limit - 0.5f, (float)limit + 3f));
            Assert.That((client.Finished, client.Predictor.ServerEnded), Is.EqualTo((false, false)), "The run was not ended.");
            yield return AssertStandsStill(client, game);
            yield return CloseAll();
        }

        // One of two leaves between the go and the start. The other starts at the time the go named, alone, and its place is final
        // when it finishes: a racer that waited for ever would hold it back. Whoever comes now is told that the race has begun.
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_ARacerThatLeavesBetweenTheGoAndTheStart_IsNotStarted_AndHoldsNobodyBack()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("connected after the race was told to go"));
            var pair = new Pair();
            yield return StartPair(7810, pair);
            RaceServer server = pair.Server;
            yield return Until(() => pair.Clients[0].GoReceived && pair.Clients[1].GoReceived, 10f);
            Assert.That(pair.Clients[0].GoReceived && pair.Clients[1].GoReceived, Is.True, "Premise: both were told to go.");
            double startsAt = (double)Private(typeof(RaceServer), "startsAt").GetValue(server);
            pair.Clients[1].Disconnect();
            yield return Until(() => !HasClient(server, 1), 2f);
            Assert.That((HasClient(server, 1), server.IsRunning(0)), Is.EqualTo((false, false)), "Premise: it left before the start.");
            Assert.That(RaceStandings.Describe(server.Standings.ToArray()), Is.EqualTo("0=Waiting 1=Left"));

            yield return Until(() => server.IsRunning(0), 6f);
            Assert.That(server.IsRunning(0), Is.True, "The other must start.");
            Assert.That(Time.realtimeSinceStartupAsDouble - startsAt, Is.InRange(0d, 0.5d), "At the time the go named.");
            yield return Until(() => pair.Worlds[0].Game.Tick > 60, 10f);
            Assert.That(pair.Worlds[0].Game.Tick, Is.GreaterThan(60));
            Assert.That((server.IsRunning(1), pair.Worlds[1].Game.IsRunning, pair.Worlds[1].Game.Tick), Is.EqualTo((false, false, 0)), "The racer that left must not start.");
            Assert.That((pair.Games[1].IsRunning, pair.Games[1].Tick, pair.Clients[1].LeftRace, pair.Clients[1].Predictor.Faulted), Is.EqualTo((false, 0, false, false)),
                "Nor does its client, which left of its own accord and needs no telling.");

            PutBeforeTheFinish(pair.Worlds[0].Game);
            yield return Until(() => pair.Clients[0].Finished && pair.Clients[0].Standings[0].Final, 5f);
            string standings = RaceStandings.Describe(pair.Clients[0].Standings);
            Assert.That(pair.Clients[0].Predictor.Faulted, Is.False, pair.Clients[0].Predictor.FaultReason);
            Assert.That(standings, Does.Match(@"^0=Finished@\d+#1 1=Left$"));

            UnityEngine.Object.Destroy(pair.Clients[1].gameObject);
            yield return null;
            RaceClient late = MakeClient(7810, 5000, new InputReplay(new InputLog()), pair.Games[1]);
            yield return Until(() => late.LeftRace, 10f);
            Assert.That((late.LeftRace, late.LeftBecause, late.GoReceived), Is.EqualTo((true, RaceServer.AlreadyStartedReason, false)));
            yield return CloseAll();
        }

        // One of two leaves in the middle of its run: its world runs no tick more, the other hears that it left and races on to a
        // final place. The run did not end, so the server says nothing of an end.
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_ARacerThatLeavesWhileRunning_StopsItsWorld_AndTheOtherFinishesWithAFinalPlace()
        {
            var pair = new Pair();
            yield return StartPair(7821, pair);
            RaceServer server = pair.Server;
            yield return Until(() => pair.Worlds[0].Game.Tick > 60 && pair.Worlds[1].Game.Tick > 60, 15f);
            Assert.That(pair.Worlds[1].Game.Tick, Is.GreaterThan(60), "Premise: both run.");
            Assert.That(RaceStandings.Describe(server.Standings.ToArray()), Is.EqualTo("0=Running 1=Running"), "Premise: both run.");
            var logs = new List<string>();
            Application.LogCallback watch = (message, stackTrace, type) => logs.Add(message);
            Application.logMessageReceived += watch;
            try
            {
                pair.Clients[1].Disconnect();
                yield return Until(() => !HasClient(server, 1), 5f);
                Assert.That(HasClient(server, 1), Is.False, "Premise: it has left.");
                Assert.That((server.IsRunning(1), pair.Worlds[1].Game.IsRunning, pair.Worlds[1].Game.Tick), Is.EqualTo((false, false, 0)));
                Assert.That(RaceStandings.Describe(server.Standings.ToArray()), Is.EqualTo("0=Running 1=Left"));
                Assert.That(RaceOrder.Describe(server.Order.ToArray()), Is.EqualTo("0=1 1=-"));

                int before = pair.Worlds[0].Game.Tick;
                RaceClient other = pair.Clients[0];
                yield return Until(() => other.Standings[1].Status == RaceStandings.Status.Left && other.Order[1] == 0, 5f);
                Assert.That((RaceStandings.Describe(other.Standings), RaceOrder.Describe(other.Order)), Is.EqualTo(("0=Running 1=Left", "0=1 1=-")), "The other must hear of it.");
                yield return Until(() => pair.Worlds[0].Game.Tick > before + 20, 5f);
                Assert.That(pair.Worlds[0].Game.Tick, Is.GreaterThan(before + 20), "The other must run on.");
                Assert.That(pair.Worlds[1].Game.Tick, Is.EqualTo(0), "The world of the racer that left must stand.");

                PutBeforeTheFinish(pair.Worlds[0].Game);
                yield return Until(() => other.Finished && other.Standings[0].Final, 5f);
                Assert.That(other.Predictor.Faulted, Is.False, other.Predictor.FaultReason);
                Assert.That(RaceStandings.Describe(other.Standings), Does.Match(@"^0=Finished@\d+#1 1=Left$"));
            }
            finally
            {
                Application.logMessageReceived -= watch;
            }
            Assert.That(logs.FindAll(l => l.Contains("RACE-SERVER racer 1: the run is no longer going")), Is.Empty, "Its run did not end.");
            string done = logs.Find(l => l.StartsWith("RACE-SERVER-DONE racer=1 ", StringComparison.Ordinal));
            Assert.That(done, Does.Match(@" ticks=(6[1-9]|[7-9]\d|\d{3,}) "), "The report must tell how far it had got.");
            yield return CloseAll();
        }

        // One of two runs and sends its inputs like any other, and then nothing more comes from it. The server waits as long as
        // it may, sends it away and has it leave the race; the other never stops, and finishes with a final place. Silence is
        // no violation.
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_ARacerThatFallsSilentWhileRunning_IsSentAway_AndTheOtherFinishesWithAFinalPlace()
        {
            const double limit = 1.5d;
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"RACE-SERVER-TIMEOUT client \d+ \(racer 1\) sent no new input"));
            var pair = new Pair();
            yield return StartPair(7834, pair, input: limit);
            RaceServer server = pair.Server;
            RaceClient honest = pair.Clients[0], silent = pair.Clients[1];
            yield return Until(() => pair.Worlds[0].Game.Tick > 100 && pair.Worlds[1].Game.Tick > 100, 15f);
            AssertBothRunPast(pair, 100);
            Assert.That(BufferOf(server, 1).Received, Is.GreaterThan(50), "Premise: its inputs came until now.");
            Private(typeof(RaceClient), "delayed").SetValue(silent, new DelayedSender((name, reliable, bytes) => { }, 0d, 0d, 0d, 1));
            float since = Time.realtimeSinceStartup;
            int before = pair.Worlds[0].Game.Tick;
            ClientGuard guard = GuardOf(server, 1);

            // The server counts at most half a second of a frame as silence, so on a machine that stands still it takes longer:
            // only sooner is wrong.
            yield return Until(() => silent.LeftRace, 30f);
            Assert.That((silent.LeftRace, silent.LeftBecause), Is.EqualTo((true, RaceServer.NoInputReason)));
            Assert.That(Time.realtimeSinceStartup - since, Is.GreaterThan((float)limit - 0.5f));
            Assert.That(silent.Predictor.Faulted, Is.False, silent.Predictor.FaultReason);
            Assert.That((HasClient(server, 1), server.IsRunning(1)), Is.EqualTo((false, false)), "It must be out of the race.");
            Assert.That(pair.Worlds[0].Game.Tick, Is.GreaterThan(before + 25), "The other must have run on meanwhile.");

            PutBeforeTheFinish(pair.Worlds[0].Game);
            yield return Until(() => honest.Finished && honest.Standings[0].Final, 5f);
            Assert.That(honest.Predictor.Faulted, Is.False, honest.Predictor.FaultReason);
            Assert.That(honest.Predictor.ServerEnded, Is.True, "It must be told that its run finished.");
            Assert.That(RaceStandings.Describe(honest.Standings), Does.Match(@"^0=Finished@\d+#1 1=Left$"));
            Assert.That((GuardOf(server, 0).Violations, guard.Violations), Is.EqualTo((0, 0)), "Neither broke a rule.");
            yield return CloseAll();
        }

        // One of two clients of the same server is not ours: over its real connection it sends what no honest client can. It is
        // sent away and told so, and the other notices nothing but that it left: its run goes on, its inputs keep coming in time,
        // its prediction needs no correction, nothing is held against it, and it finishes with a final place. Before that it
        // sends steering for ticks still to come, which is allowed: it must turn its own racer and not the other's.
        // Everything goes reliably, so that the server gets all of it.
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_AClientThatAttacksTheServer_IsSentAway_AndTheOtherIsNotDisturbed(
            [Values("short input", "long input", "input that lies about its count", "short time request", "flood", "far ahead")] string attack)
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"RACE-SERVER-GUARD client \d+ \(racer 1\): first violation"));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"RACE-SERVER-GUARD client \d+ \(racer 1\) is sent away: "));
            var pair = new Pair();
            yield return StartPair(7835, pair);
            RaceServer server = pair.Server;
            RaceClient honest = pair.Clients[0], attacker = pair.Clients[1];
            yield return Until(() => pair.Worlds[0].Game.Tick > 100 && pair.Worlds[1].Game.Tick > 100, 15f);
            AssertBothRunPast(pair, 100);
            ClientGuard guard = GuardOf(server, 1);
            ServerInputBuffer inputs = BufferOf(server, 0);
            int tickBefore = pair.Worlds[0].Game.Tick, inTimeBefore = inputs.Received - inputs.Late, comparedBefore = honest.Predictor.StatesCompared;

            var toServer = (DelayedSender)Private(typeof(RaceClient), "delayed").GetValue(attacker);
            // Full steer, which neither client gives by itself: whichever racer it is taken for, that one's client is corrected.
            var steering = new TickInput[RaceWire.MaxInputs];
            for (int i = 0; i < steering.Length; i++) steering[i] = WithSteer(default, 1f);
            byte[] SteeringUpTo(int tick) => RaceWire.EncodeInputs(1, tick, steering, steering.Length);
            void Attack(string name, byte[] bytes) => toServer.Send(name, true, bytes, 0d);

            // Further ahead than either client's own inputs are by now, and within the window.
            int steered = pair.Worlds[1].Game.Tick + 40;
            Attack("race.input", SteeringUpTo(steered));
            yield return Until(() => attacker.Predictor.Corrections > 0 && pair.Worlds[0].Game.Tick > steered + 10, 10f);
            Assert.That(attacker.Predictor.Corrections, Is.GreaterThan(0), "Premise: the server took the steering for its own racer.");
            Assert.That(pair.Worlds[0].Game.Tick, Is.GreaterThan(steered + 10), "Premise: the other has run those ticks too.");
            Assert.That(honest.Predictor.Corrections, Is.EqualTo(0), "The steering must not reach the other's racer.");
            Assert.That(guard.Violations, Is.EqualTo(0), "Premise: until now it broke no rule.");

            switch (attack)
            {
                case "short input": Attack("race.input", new byte[3]); break;
                case "long input": Attack("race.input", new byte[1000]); break;
                case "input that lies about its count": Attack("race.input", With(SteeringUpTo(200), 8, byte.MaxValue)); break;
                case "short time request": Attack("race.time", new byte[RaceWire.TimeBytes - 1]); break;
                case "flood":
                    // Well made and for ticks that have run, so the number of them is all that is wrong.
                    byte[] again = SteeringUpTo(pair.Worlds[1].Game.Tick);
                    for (int i = 0; i < 1000; i++) Attack("race.input", again);
                    break;
                case "far ahead":
                    // One point a frame at most, 50 of them within 10 s: 20 a second, too few to break the rate as well.
                    byte[] far = SteeringUpTo(int.MaxValue);
                    float next = 0f;
                    for (float until = Time.realtimeSinceStartup + 9f; !attacker.LeftRace && Time.realtimeSinceStartup < until;)
                    {
                        if (Time.realtimeSinceStartup >= next)
                        {
                            Attack("race.input", far);
                            next = Time.realtimeSinceStartup + 0.05f;
                        }
                        yield return null;
                    }
                    break;
                default: throw new ArgumentException($"No such attack: {attack}.", nameof(attack));
            }

            yield return Until(() => attacker.LeftRace, 10f);
            Assert.That((attacker.LeftRace, attacker.LeftBecause), Is.EqualTo((true, RaceServer.ViolationReason)), guard.Summary());
            // For that and nothing else.
            string why = attack == "flood" ? "the last TooFast" : attack == "far ahead" ? "the last OutsideWindow" : "malformed message";
            Assert.That(guard.DisconnectReason, Does.Contain(why));
            Assert.That(guard.Seen(ClientGuard.Violation.TooFast), attack == "flood" ? Is.GreaterThanOrEqualTo((long)ClientGuard.Limit) : Is.EqualTo(0L), guard.Summary());
            Assert.That(guard.Seen(ClientGuard.Violation.OutsideWindow), attack == "far ahead" ? Is.GreaterThanOrEqualTo((long)ClientGuard.Limit) : Is.EqualTo(0L), guard.Summary());
            Assert.That((HasClient(server, 1), server.IsRunning(1)), Is.EqualTo((false, false)), "It must be out of the race.");

            // A second of the honest client's race after it, too.
            int tickAfter = pair.Worlds[0].Game.Tick;
            yield return Until(() => pair.Worlds[0].Game.Tick >= tickAfter + 50, 5f);
            int ran = pair.Worlds[0].Game.Tick - tickBefore, inTime = inputs.Received - inputs.Late - inTimeBefore;
            string honestRun = $"{attack}: the other racer ran {ran} ticks from tick {tickBefore} on, {inTime} inputs came in time, {honest.Predictor.StatesCompared - comparedBefore} states compared, {honest.Predictor.Corrections} field corrections ({honest.Predictor.OwnCorrections} own, jolt {honest.Predictor.LargestJolt:F4}), {honest.Predictor.Resyncs} resyncs; {guard.Summary()}";
            TestContext.WriteLine(honestRun);
            Assert.That(pair.Worlds[0].Game.Tick, Is.GreaterThanOrEqualTo(tickAfter + 50), "The other must run on. " + honestRun);
            Assert.That(honest.Predictor.Faulted, Is.False, honest.Predictor.FaultReason);
            Assert.That((honest.LeftRace, honest.Predictor.OwnCorrections, GuardOf(server, 0).Violations), Is.EqualTo((false, 0, 0)), honestRun);
            Assert.That(honest.Predictor.Corrections, Is.LessThanOrEqualTo(1), "At most the single field update marking the attacker Left. " + honestRun);
            Assert.That(honest.Predictor.LargestJolt, Is.EqualTo(0f), honestRun);
            // Its inputs run ahead of the ticks by a slack that changes with the frames, by a few either way.
            Assert.That(inTime, Is.InRange(ran - 10, ran + 10), "Its inputs must keep coming in time. " + honestRun);
            Assert.That(honest.Predictor.StatesCompared, Is.GreaterThan(comparedBefore + 25), "Its states must keep coming. " + honestRun);

            // Only the server's run is put there, so from here on the client is corrected, and rightly.
            PutBeforeTheFinish(pair.Worlds[0].Game);
            yield return Until(() => honest.Finished && honest.Standings[0].Final, 5f);
            Assert.That(RaceStandings.Describe(honest.Standings), Does.Match(@"^0=Finished@\d+#1 1=Left$"));
            Assert.That((honest.Predictor.Faulted, honest.LeftRace, GuardOf(server, 0).Violations), Is.EqualTo((false, false, 0)), honest.Predictor.FaultReason);
            yield return CloseAll();
        }

        // The server's own end and standings, sent on one tick while a third of the states to that client is lost and the rest is
        // late: each goes out under its own name with what it says, the end first, and the client takes both.
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_AnEndAndStandingsWhileStatesAreLost_ReachTheClientEachAsWhatItIs()
        {
            var pair = new Pair();
            yield return StartPair(7836, pair);
            RaceServer server = pair.Server;
            RaceClient client = pair.Clients[0];
            yield return Until(() => pair.Worlds[0].Game.Tick > 60 && pair.Worlds[1].Game.Tick > 60, 15f);
            AssertBothRunPast(pair, 60);
            object slot = SlotOf(server, 0);
            FieldInfo toOwner = slot.GetType().GetField("ToOwner");
            var real = (DelayedSender)toOwner.GetValue(slot);
            var said = new List<string>();
            int states = 0;
            var lossy = new DelayedSender((name, reliable, bytes) =>
            {
                // Read as what its name says it is: another message's bytes would throw here or read as nonsense below.
                if (name == "race.end") said.Add($"end {SimSnapshotCodec.TickOf(RaceWire.DecodeEnd(bytes, out _, out RaceWire.EndReason reason))} {reason}");
                else if (name == "race.standings") said.Add("standings " + RaceStandings.Describe(RaceWire.DecodeStandings(bytes, out _, out _)));
                else if (name == "race.field") states += FieldTick(bytes) > 60 ? 1 : 0;
                real.Send(name, reliable, bytes, 0d);
                // It has sent before: a reliable message is due no earlier than the last one was.
                real.Pump(double.MaxValue);
            }, 0.05d, 0.06d, 0.3d, 5);
            toOwner.SetValue(slot, lossy);
            yield return Until(() => lossy.Lost > 10 && states > 10, 10f);
            Assert.That((lossy.Lost > 10, states > 10), Is.EqualTo((true, true)), "Premise: states are lost, and others come.");

            PutBeforeTheFinish(pair.Worlds[0].Game);
            yield return Until(() => client.Finished && client.Standings[0].Status == RaceStandings.Status.Finished, 5f);
            Assert.That(client.Predictor.Faulted, Is.False, client.Predictor.FaultReason);
            Assert.That((client.Predictor.ServerEnded, client.Predictor.EndReason), Is.EqualTo((true, RaceWire.EndReason.Finished)));
            int tick = client.Predictor.EndTick;
            Assert.That(client.Standings[0].EndTick, Is.EqualTo(tick), "The standings must be of the same end.");
            Assert.That(said.Count, Is.GreaterThanOrEqualTo(2), string.Join("; ", said));
            Assert.That(said[0], Is.EqualTo($"end {tick} Finished"), string.Join("; ", said));
            Assert.That(said[1], Does.StartWith($"standings 0=Finished@{tick}#1"), string.Join("; ", said));
            // As a client's process ends: see Connected_AClientThatTakesAnothersPlace_GetsNoneOfItsAnswers.
            foreach (RaceClient c in pair.Clients) c.Disconnect();
            yield return null;
            yield return CloseAll();
        }

        // Leaving after the finish changes no line. When the last one leaves, in the middle of its run, the room is new.
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_ARacerThatLeavesAfterItsFinish_KeepsItsPlace_AndTheRoomIsNewOnceTheLastHasLeft()
        {
            var pair = new Pair();
            yield return StartPair(7822, pair);
            RaceServer server = pair.Server;
            yield return Until(() => pair.Worlds[0].Game.Tick > 60 && pair.Worlds[1].Game.Tick > 60, 15f);
            Assert.That(pair.Worlds[1].Game.Tick, Is.GreaterThan(60), "Premise: both run.");
            PutBeforeTheFinish(pair.Worlds[1].Game);
            // Final once the other has run past that tick.
            yield return Until(() => pair.Clients[1].Finished && server.Standings[1].Final, 5f);
            string standings = RaceStandings.Describe(server.Standings.ToArray());
            Assert.That(standings, Does.Match(@"^0=Running 1=Finished@\d+#1$"), "Premise: racer 1 has finished.");
            RaceStandings race = server.Standings;
            int version = race.Version;

            pair.Clients[1].Disconnect();
            yield return Until(() => !HasClient(server, 1), 5f);
            Assert.That(HasClient(server, 1), Is.False, "Premise: it has left.");
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That((RaceStandings.Describe(server.Standings.ToArray()), server.Standings.Version), Is.EqualTo((standings, version)));
            Assert.That(RaceStandings.Describe(pair.Clients[0].Standings), Is.EqualTo(standings));
            Assert.That((server.IsRunning(0), pair.Clients[1].Finished), Is.EqualTo((true, true)), "The other runs on, and the one that left keeps its result.");

            pair.Clients[0].Disconnect();
            yield return Until(() => !HasClient(server, 0) && server.Standings != race, 5f);
            Assert.That(RaceStandings.Describe(race.ToArray()), Does.Match(@"^0=Left 1=Finished@\d+#1$"), "The race that is over ended with that.");
            Assert.That(RaceStandings.Describe(server.Standings.ToArray()), Is.EqualTo("0=Waiting 1=Waiting"));
            Assert.That((server.IsRunning(0), server.IsRunning(1)), Is.EqualTo((false, false)));
            yield return CloseAll();
        }

        // The last client leaves in the middle of its race, and the next one gets a race of its own on the same server: from tick
        // 0, with nothing of the first one's standings, inputs or violations.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AfterTheRoomEmpties_TheNextRaceStartsFromNothing()
        {
            RaceServer server = null;
            RaceClient first = null;
            yield return Connect(7823, 5000, new InputReplay(new InputLog()), null, (s, c) => (server, first) = (s, c));
            yield return Until(() => first.Predictor.StatesCompared > 40, 15f);
            Assert.That(first.Predictor.StatesCompared, Is.GreaterThan(40), "Premise: the first race is on.");
            ServerInputBuffer oldBuffer = server.BufferOf(0);
            RaceStandings oldStandings = server.Standings;
            Assert.That(oldBuffer.Received, Is.GreaterThan(0), "Premise: it had inputs.");
            GuardOf(server, 0).Violate(0d, ClientGuard.Violation.OutsideWindow);
            Assert.That(GuardOf(server, 0).Violations, Is.EqualTo(1), "Premise: it had something against its client.");
            first.Disconnect();
            yield return Until(() => !HasClient(server, 0) && server.Standings != oldStandings, 5f);
            Assert.That(server.Standings, Is.Not.SameAs(oldStandings), "The room must be new.");
            Assert.That(RaceStandings.Describe(oldStandings.ToArray()), Is.EqualTo("0=Left"));
            Assert.That((RaceStandings.Describe(server.Standings.ToArray()), server.Order.ComparedTick, server.IsRunning(0)), Is.EqualTo(("0=Waiting", -1, false)));
            Assert.That(server.BufferOf(0), Is.Not.SameAs(oldBuffer));
            Assert.That((server.BufferOf(0).Received, server.BufferOf(0).Buffered, server.BufferOf(0).Slack), Is.EqualTo((0, 0, 0)));
            UnityEngine.Object.Destroy(first.gameObject);
            yield return null;

            RaceClient second = MakeClient(7823, 5000, new InputReplay(new InputLog()));
            var ticks = new List<int>();
            second.SlackReceived += (tick, slack) => ticks.Add(tick);
            yield return Until(() => (second.Predictor != null && second.Predictor.StatesCompared > 40) || second.LeftRace, 20f);
            Assert.That(second.LeftRace, Is.False, second.LeftBecause);
            Assert.That(second.Predictor.StatesCompared, Is.GreaterThan(40), "The next race must be on.");
            Assert.That((ticks[0], second.Predictor.Faulted), Is.EqualTo((0, false)), second.Predictor.FaultReason);
            Assert.That(RaceStandings.Describe(second.Standings), Is.EqualTo("0=Running"));
            Assert.That((second.You, GuardOf(server, 0).Violations), Is.EqualTo((0, 0)));
            // Both idle, so anything the server's world had kept of the first race would show as a state to correct.
            Assert.That((second.Predictor.Corrections, second.Predictor.FirstMismatchTick), Is.EqualTo((0, -1)), "The server's run must be the one the client predicts from the start.");
            yield return CloseAll();
        }

        // The finish is still held back for the delay when the race's longest time is over. The client hears of its finish all
        // the same, and of its place, before it is sent away.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AFinishRightBeforeTheLongestTime_IsHeardBeforeTheClientIsSentAway()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("RACE-SERVER-TIMEOUT the race started .* the 1 clients still here are sent away"));
            RaceServer server = null;
            RaceClient client = null;
            yield return Connect(7830, 5000, new InputReplay(new InputLog()), null, (s, c) => (server, client) = (s, c));
            yield return Until(() => client.Predictor.StatesCompared > 40, 15f);
            Assert.That(client.Predictor.StatesCompared, Is.GreaterThan(40), "Premise: the race is on.");
            object slot = SlotOf(server, 0);
            FieldInfo toOwner = slot.GetType().GetField("ToOwner");
            var real = (DelayedSender)toOwner.GetValue(slot);
            // From here on what the server says takes a second, much longer than the finish is before the limit.
            toOwner.SetValue(slot, new DelayedSender((name, reliable, bytes) =>
            {
                real.Send(name, reliable, bytes, 0d);
                real.Pump(double.MaxValue);
            }, 1d, 0d, 0d, 1));
            PutBeforeTheFinish(((RaceWorld)slot.GetType().GetField("World").GetValue(slot)).Game);
            yield return Until(() => server.Standings[0].Status == RaceStandings.Status.Finished, 5f);
            Assert.That((server.Standings[0].Status, client.Finished), Is.EqualTo((RaceStandings.Status.Finished, false)), "Premise: it has finished and does not know.");
            Private(typeof(RaceServer), "startsAt").SetValue(server, Time.realtimeSinceStartupAsDouble - 1000d);
            yield return Until(() => client.LeftRace, 5f);
            Assert.That((client.LeftRace, client.LeftBecause), Is.EqualTo((true, RaceServer.TimeLimitReason)));
            Assert.That((client.Finished, client.Predictor.Faulted), Is.EqualTo((true, false)), client.Predictor.FaultReason);
            Assert.That(RaceStandings.Describe(client.Standings), Does.Match(@"^0=Finished@\d+#1$"));
            yield return CloseAll();
        }

        // The server closes the connection and gives none of its reasons. The client is out of the race and stands still, and its
        // line says how the connection ended, which the reason cannot.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_WhenTheServerShutsDown_TheClientStandsStillAndSaysTheConnectionWasLost()
        {
            RaceServer server = null;
            RaceClient client = null;
            yield return Connect(7829, 5000, new InputReplay(new InputLog()), null, (s, c) => (server, client) = (s, c));
            yield return Until(() => client.Predictor.StatesCompared > 40, 15f);
            Assert.That(client.Predictor.StatesCompared, Is.GreaterThan(40), "Premise: the race is on.");
            var logs = new List<string>();
            Application.LogCallback watch = (message, stackTrace, type) => logs.Add(message);
            Application.logMessageReceived += watch;
            try
            {
                object manager = Private(typeof(RaceServer), "manager").GetValue(server);
                manager.GetType().GetMethod("Shutdown").Invoke(manager, new object[] { false });
                yield return Until(() => client.LeftRace, 5f);
                Assert.That((client.LeftRace, client.LeftBecause), Is.EqualTo((true, RaceClient.ConnectionLostReason)));
                yield return AssertStandsStill(client, game);
            }
            finally
            {
                Application.logMessageReceived -= watch;
            }
            List<string> left = logs.FindAll(l => l.StartsWith("RACE-CLIENT-LEFT ", StringComparison.Ordinal));
            Assert.That(left.Count, Is.EqualTo(1));
            Assert.That(left[0], Does.Match(" event=[A-Za-z]+$"));
            yield return CloseAll();
        }

        // The prediction breaks, and before the client has told of it the connection closes. The fault is told, once, and the
        // client has not "left without a fault".
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AFaultRightBeforeTheConnectionCloses_IsStillTold_AndIsNoLeaving()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("RACE-CLIENT-FAULT the run was restarted"));
            RaceServer server = null;
            RaceClient client = null;
            yield return Connect(7831, 5000, new InputReplay(new InputLog()), null, (s, c) => (server, client) = (s, c));
            yield return Until(() => client.Predictor.StatesCompared > 40, 15f);
            Assert.That(client.Predictor.StatesCompared, Is.GreaterThan(40), "Premise: the race is on.");
            // As a restart does it (Seat.Clear): the client only finds out in its next Update.
            game.ReturnToStart();
            Assert.That(client.Predictor.Faulted, Is.True, "Premise: broken.");
            typeof(RaceClient).GetMethod("OnDisconnected", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(client, new object[] { 0ul });
            UnityEngine.Object.Destroy(server.gameObject);
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That((client.Predictor.Faulted, client.LeftRace, client.LeftBecause, game.IsRunning), Is.EqualTo((true, false, (string)null, false)));
            yield return CloseAll();
        }

        // A client that has given up waiting still has a moment before its process ends. The end that comes then is too late: it
        // has said how its race went, and does not say otherwise now.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AnEndAfterTheClientGaveUp_IsNotReportedAsDone()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("RACE-CLIENT-TIMEOUT"));
            RaceServer server = null;
            RaceClient client = null;
            yield return Connect(7832, 5000, new InputReplay(new InputLog()), null, (s, c) => (server, client) = (s, c));
            yield return Until(() => client.Predictor.StatesCompared > 40, 15f);
            Assert.That(client.Predictor.StatesCompared, Is.GreaterThan(40), "Premise: the race is on.");
            var logs = new List<string>();
            Application.LogCallback watch = (message, stackTrace, type) => logs.Add(message);
            Application.logMessageReceived += watch;
            try
            {
                Private(typeof(RaceClient), "timeoutSeconds").SetValue(client, 0.01f);
                // The editor ignores Application.Quit.
                Private(typeof(RaceClient), "quitWhenDone").SetValue(client, true);
                yield return Until(() => logs.Exists(l => l.StartsWith("RACE-CLIENT-TIMEOUT", StringComparison.Ordinal)), 2f);
                object slot = SlotOf(server, 0);
                PutBeforeTheFinish(((RaceWorld)slot.GetType().GetField("World").GetValue(slot)).Game);
                yield return Until(() => client.Finished, 0.8f);
                Assert.That(client.Finished, Is.True, "Premise: the end came after all.");
                yield return new WaitForSecondsRealtime(1.5f);
            }
            finally
            {
                Application.logMessageReceived -= watch;
            }
            Assert.That(logs.FindAll(l => l.StartsWith("RACE-CLIENT-DONE", StringComparison.Ordinal)), Is.Empty);
            yield return CloseAll();
        }

        // The keyboard starts a run that stands (Enter, ChainRushGame.Update). None of the server's may be started by it: the
        // world of a racer that left stands while the race goes on.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_TheServersWorlds_CannotBeStartedFromTheKeyboard()
        {
            yield return Load();
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetActiveScene());
            Assert.That(world.Game.ManualStart, Is.True, "Premise: by itself it can.");
            MakeServer(new[] { world }, 7833, 0d, 0);
            Assert.That(world.Game.ManualStart, Is.False);
            yield return CloseAll();
            Assert.That(world.Game.ManualStart, Is.True, "Without the server it is as before.");
        }

        // Netcode tells of a new client and of the last one leaving in one frame, in either order. The new one must neither be
        // refused for the race that is over nor lose its place when the room is made new. No connection does that when asked
        // to, so the two are told by hand here, of clients that do not exist.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AClientThatComesInTheFrameTheRoomEmpties_IsGivenAPlaceAndKeepsIt([Values(true, false)] bool comesFirst)
        {
            yield return Load();
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetActiveScene());
            Time.timeScale = 1f;
            // Two places, so the room is never full and nothing is sent to those clients.
            var worlds = new RaceWorld[2];
            worlds[0] = world;
            yield return FillWorlds(worlds);
            RaceServer server = MakeServer(worlds, (ushort)(comesFirst ? 7825 : 7826), 0d, 0);
            MethodInfo connected = typeof(RaceServer).GetMethod("OnClientConnected", BindingFlags.NonPublic | BindingFlags.Instance);
            MethodInfo disconnected = typeof(RaceServer).GetMethod("OnClientDisconnected", BindingFlags.NonPublic | BindingFlags.Instance);
            FieldInfo goSent = Private(typeof(RaceServer), "goSent");
            void Arrive(ulong id)
            {
                connected.Invoke(server, new object[] { id });
                var arrivals = (List<PendingClients.Entry>)Private(typeof(RaceServer), "arrivals").GetValue(server);
                int last = arrivals.Count - 1;
                PendingClients.Entry entry = arrivals[last];
                Assert.That(entry.Id, Is.EqualTo(id));
                entry.Record(PendingClients.Result.Accepted, null);
                arrivals[last] = entry;
            }
            Arrive(101ul);
            yield return null;
            yield return null;
            Assert.That(HasClient(server, 0), Is.True, "Premise: the first has a place.");
            // As if its race were on.
            typeof(RaceServer).GetProperty("Round").SetValue(server, 1u);
            goSent.SetValue(server, true);
            if (comesFirst) Arrive(102ul);
            disconnected.Invoke(server, new object[] { 101ul });
            if (!comesFirst) Arrive(102ul);
            for (int frame = 0; frame < 5; frame++)
            {
                yield return null;
                object slot = SlotOf(server, 0);
                Assert.That((HasClient(server, 0), slot.GetType().GetField("ClientId").GetValue(slot), goSent.GetValue(server)), Is.EqualTo((true, (object)102ul, (object)false)), $"frame {frame}");
            }
            Assert.That(RaceStandings.Describe(server.Standings.ToArray()), Is.EqualTo("0=Waiting 1=Waiting"));
            yield return CloseAll();
        }

        // Standings that say this client's racer left: it stands still as when it is sent away, and keeps what they said.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_StandingsThatSayTheClientsRacerLeft_StopItWithoutAFault()
        {
            RaceServer server = null;
            RaceClient client = null;
            yield return Connect(7824, 5000, new InputReplay(new InputLog()), null, (s, c) => (server, client) = (s, c));
            yield return Until(() => client.Predictor.StatesCompared > 40, 15f);
            Assert.That(client.Predictor.StatesCompared, Is.GreaterThan(40), "Premise: the race is on.");
            object slot = SlotOf(server, 0);
            var toOwner = (DelayedSender)slot.GetType().GetField("ToOwner").GetValue(slot);
            toOwner.Send("race.standings", true, RaceWire.EncodeStandings(1, 0, new[] { new RaceStandings.Entry(RaceStandings.Status.Left, -1, 0, true) }), 0d);
            yield return Until(() => client.LeftRace, 5f);
            Assert.That((client.LeftRace, client.LeftBecause), Is.EqualTo((true, RaceClient.LeftReason)));
            Assert.That(RaceStandings.Describe(client.Standings), Is.EqualTo("0=Left"));
            yield return AssertStandsStill(client, game);
            yield return CloseAll();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_ANegativeOrNaNTimeLimit_IsRefused_AndZeroIsNoLimit()
        {
            yield return Load();
            var worlds = new[] { RaceWorld.FromScene(SceneManager.GetActiveScene()) };
            var host = new GameObject("RaceServer and RaceClient");
            hosts.Add(host);
            RaceServer server = host.AddComponent<RaceServer>();
            foreach (double bad in new[] { -1d, double.NaN })
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => server.Configure(worlds, 7827, 3, 0d, 0d, 1, 0f, fillTimeoutSeconds: bad), $"fill {bad}");
                Assert.Throws<ArgumentOutOfRangeException>(() => server.Configure(worlds, 7827, 3, 0d, 0d, 1, 0f, inputTimeoutSeconds: bad), $"input {bad}");
                Assert.Throws<ArgumentOutOfRangeException>(() => server.Configure(worlds, 7827, 3, 0d, 0d, 1, 0f, maxRaceSeconds: bad), $"race {bad}");
                Assert.Throws<ArgumentOutOfRangeException>(() => server.Configure(worlds, 7827, 3, 0d, 0d, 1, 0f, readyTimeoutSeconds: bad));
            }
            Assert.DoesNotThrow(() => server.Configure(worlds, 7827, 3, 0d, 0d, 1, 0f, fillTimeoutSeconds: 0d, inputTimeoutSeconds: 0d, maxRaceSeconds: 0d, readyTimeoutSeconds: 0d), "0 is no limit.");
            RaceClient client = host.AddComponent<RaceClient>();
            foreach (float bad in new[] { -1f, float.NaN })
                Assert.Throws<ArgumentOutOfRangeException>(() => client.Configure(game, new InputReplay(new InputLog()), "127.0.0.1", 7827, 0d, 0d, 2, 200, showRemote: false, quitWhenDone: false, staySeconds: bad), $"stay {bad}");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_CatalogClientBeforeAssembly_KeepsTimeAndBreaksOnMalformedSetup()
        {
            yield return Load();
            var worlds = new RaceWorld[2];
            worlds[0] = RaceWorld.FromScene(SceneManager.GetActiveScene());
            yield return FillWorlds(worlds);
            Time.timeScale = 1f;
            RaceServer server = MakeServer(worlds, 7855, 0d, 0);
            var host = new GameObject("RaceClient");
            hosts.Add(host);
            var client = host.AddComponent<RaceClient>();
            client.Configure(Catalog(game), new InputReplay(new InputLog()), "127.0.0.1", 7855, 0d, 0d, 2, 500, true, false);
            client.Begin();
            var clock = (RaceClock)Private(typeof(RaceClient), "clock").GetValue(client);
            yield return Until(() => clock.HasEstimate, 10f);
            Assert.That(clock.HasEstimate, Is.True);
            Assert.That(client.Predictor, Is.Null);
            Assert.That((client.WorldOf(1), client.TiltOf(1)), Is.EqualTo(((ChainRushGame)null, (ProtoHarness.ChainRush.Visuals.RunnerTilt)null)));
            Assert.That(client.StandingsView, Is.Null);
            Assert.That((client.Round, client.GoReceived, client.Finished, client.Checkpoint), Is.EqualTo((0u, false, false, "waiting")));
            object slot = SlotOf(server, 0);
            var owner = (DelayedSender)slot.GetType().GetField("ToOwner").GetValue(slot);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("RACE-CLIENT-FAULT .*setup could not be read"));
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("Missing round[.]"));
            SendNow(owner, "race.setup", new byte[4]);
            yield return Until(() => !HasClient(server, 0), 5f);
            Assert.That(HasClient(server, 0), Is.False);
            Assert.That((client.GoReceived, client.LeftRace), Is.EqualTo((false, false)));
            yield return CloseAll();
        }

        private static DelayedSender Sender(RaceClient client) =>
            (DelayedSender)Private(typeof(RaceClient), "delayed").GetValue(client);

        // ---- the waiting room --------------------------------------------------------------------------------

        // The race waits for everyone to be ready, begins with the runners they chose, and the next one knows nothing of them.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_TheRoomWaitsForEveryone_AndRacesTheChosenRunners()
        {
            var pair = new Pair();
            yield return StartPair(7891, pair, byHand: true);
            RaceServer server = pair.Server;
            RaceClient one = pair.Clients[0], two = pair.Clients[1];
            RaceCatalog catalog = Catalog(game);
            Assert.That(catalog.TryFindRunner("RunnerProfile_Alpha", out RunnerProfile alpha) & catalog.TryFindRunner("RunnerProfile_Omega", out RunnerProfile omega), Is.True);
            Assert.That(omega.StatsHash(), Is.Not.EqualTo(alpha.StatsHash()), "Premise: they run differently.");
            string Told(RaceClient client)
            {
                if (client.Room == null) return "none";
                var seats = new string[client.Room.Count];
                for (int i = 0; i < seats.Length; i++) seats[i] = client.Room[i].Taken ? client.Room[i].RunnerId + (client.Room[i].Ready ? "!" : "") : "empty";
                return client.Room.You + ": " + string.Join(" ", seats);
            }
            IEnumerator BothHear(string seats)
            {
                yield return Until(() => Told(one) == "0: " + seats && Told(two) == "1: " + seats, 5f);
                Assert.That((Told(one), Told(two), server.Round), Is.EqualTo(("0: " + seats, "1: " + seats, 0u)));
            }
            yield return BothHear("RunnerProfile_Alpha RunnerProfile_Alpha");
            Assert.That((one.Room.TrackId, one.Room.Speed, one.Room.IsFull), Is.EqualTo((game.Circuit.Definition.name, SpeedClass.Fast, true)));
            Assert.That(one.RoomSecondsLeft, Is.InRange(50f, 60f), "The time to choose, not to fill.");
            one.Choose("RunnerProfile_Omega", true);
            yield return BothHear("RunnerProfile_Omega! RunnerProfile_Alpha");
            one.Choose("RunnerProfile_Omega", false);
            yield return BothHear("RunnerProfile_Omega RunnerProfile_Alpha");
            two.Choose("", true);
            yield return BothHear("RunnerProfile_Omega RunnerProfile_Alpha!");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That((server.Round, one.Round), Is.EqualTo((0u, 0u)), "One of them is not ready.");
            Assert.That(pair.Worlds[0].Player.Profile, Is.SameAs(alpha), "A choice is applied with the setup.");

            // These clients' worlds stand already, so the test dresses them as the setup will say.
            foreach (ChainRushGame[] games in pair.ClientGames) games[0].Player.Configure(omega);
            DelayedSender sender = HoldMessage(one, "nothing");
            one.Choose("RunnerProfile_Omega", true);
            yield return Until(() => one.GoReceived && two.GoReceived, 10f);
            Assert.That((one.GoReceived, two.GoReceived, server.Round), Is.EqualTo((true, true, 1u)), $"{one.LeftBecause} {two.LeftBecause}");
            Assert.That((pair.Worlds[0].Player.Profile, pair.Worlds[1].Player.Profile), Is.EqualTo((omega, alpha)));
            Assert.That(pair.Worlds[0].Player.SwingMetersPerSlot, Is.EqualTo(one.WorldOf(0).Player.SwingMetersPerSlot));
            // A choice that crossed the setup is nobody's fault.
            SendNow(sender, "race.choice", RaceWire.EncodeChoice("", false));
            yield return Until(() => one.Predictor.StatesCompared > 30 && two.Predictor.StatesCompared > 30, 15f);
            Assert.That(one.Predictor.StatesCompared > 30 && two.Predictor.StatesCompared > 30, Is.True);
            Assert.That((one.Predictor.Corrections, two.Predictor.Corrections, GuardOf(server, 0).Violations), Is.EqualTo((0, 0, 0)));
            foreach (RaceClient client in pair.Clients) client.Disconnect();
            yield return Until(() => server.Round == 0, 5f);
            foreach (RaceClient client in pair.Clients) UnityEngine.Object.Destroy(client.gameObject);
            yield return null;

            foreach (ChainRushGame[] games in pair.ClientGames)
            {
                foreach (ChainRushGame run in games) run.ReturnToStart();
                games[0].Player.Configure(alpha);
            }
            for (int i = 0; i < 2; i++)
            {
                int racer = i;
                pair.Clients[i] = MakeClient(7891, 5000, new InputReplay(new InputLog()), pair.ClientGames[i]);
                yield return Until(() => HasClient(server, racer), 5f);
            }
            yield return Until(() => pair.Clients[0].GoReceived && pair.Clients[1].GoReceived, 10f);
            Assert.That((pair.Clients[0].GoReceived, pair.Clients[1].GoReceived, server.Round), Is.EqualTo((true, true, 2u)), "Without a player to ask they are ready at once.");
            Assert.That((pair.Worlds[0].Player.Profile, pair.Worlds[1].Player.Profile), Is.EqualTo((alpha, alpha)));
            foreach (RaceClient client in pair.Clients) client.Disconnect();
            yield return null;
            yield return CloseAll();
        }

        // Two places, and two clients whose player chooses. They have one world, so they would leave at a setup.
        private IEnumerator StartRoom(ushort port, double fill, Action<RaceServer, RaceClient, RaceClient> made)
        {
            yield return Load();
            var worlds = new RaceWorld[2];
            worlds[0] = RaceWorld.FromScene(SceneManager.GetActiveScene());
            Time.timeScale = 1f;
            yield return FillWorlds(worlds);
            RaceServer server = MakeServer(worlds, port, 0d, 0, fill: fill);
            var clients = new RaceClient[2];
            for (int i = 0; i < 2; i++)
            {
                int racer = i;
                clients[i] = MakeClient(port, 200, new InputReplay(new InputLog()), byHand: true);
                yield return Until(() => HasClient(server, racer) && clients[racer].Room != null, 10f);
                Assert.That(clients[i].Room, Is.Not.Null, $"Premise: client {i} is in the room.");
            }
            made(server, clients[0], clients[1]);
        }

        // One chose a runner and one nothing, and neither is ready: they race all the same.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_ATimeToChooseThatIsOver_BeginsTheRaceWithWhatWasChosen()
        {
            var pair = new Pair();
            yield return StartPair(7892, pair, byHand: true, choose: 3d);
            RaceServer server = pair.Server;
            RaceClient one = pair.Clients[0], two = pair.Clients[1];
            Assert.That(Catalog(game).TryFindRunner("RunnerProfile_Beta", out RunnerProfile beta), Is.True);
            RunnerProfile alpha = pair.Worlds[1].Player.Profile;
            yield return Until(() => one.Room != null && two.Room != null, 2f);
            one.Choose("RunnerProfile_Beta", false);
            // These clients' worlds stand already, so the test dresses them as the setup will say.
            foreach (ChainRushGame[] games in pair.ClientGames) games[0].Player.Configure(beta);
            yield return Until(() => two.Room[0].RunnerId == "RunnerProfile_Beta", 2f);
            Assert.That((two.Room[0].RunnerId, two.Room[0].Ready, two.Room[1].Ready, server.Round), Is.EqualTo(("RunnerProfile_Beta", false, false, 0u)), "Premise: heard in time, and nobody is ready.");
            yield return Until(() => one.GoReceived && two.GoReceived, 15f);
            Assert.That((one.GoReceived, two.GoReceived, one.LeftRace, two.LeftRace, server.Round), Is.EqualTo((true, true, false, false, 1u)), $"{one.LeftBecause} {two.LeftBecause}");
            Assert.That((one.RunningMask, pair.Worlds[0].Player.Profile, pair.Worlds[1].Player.Profile), Is.EqualTo((3, beta, alpha)));
            yield return Until(() => one.Predictor.StatesCompared > 30 && two.Predictor.StatesCompared > 30, 15f);
            Assert.That(one.Predictor.StatesCompared > 30 && two.Predictor.StatesCompared > 30, Is.True, "Both race.");
            Assert.That((one.Predictor.Corrections, two.Predictor.Corrections), Is.EqualTo((0, 0)));
            foreach (RaceClient client in pair.Clients) client.Disconnect();
            yield return null;
            yield return CloseAll();
        }

        // The frame that takes the last one in may have been a long one, and it was over before they came.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_TheTimeToChoose_BeginsWhenTheRoomIsFull()
        {
            RaceServer server = null;
            RaceClient one = null, two = null;
            yield return StartRoom(7895, 120d, (s, a, b) => (server, one, two) = (s, a, b));
            FieldInfo elapsed = Private(typeof(RaceServer), "chooseElapsed");
            MethodInfo update = typeof(RaceServer).GetMethod("UpdateRoom", BindingFlags.NonPublic | BindingFlags.Instance);
            void Frame(bool full, double passed) => update.Invoke(server, new object[] { full, Time.realtimeSinceStartupAsDouble, passed });
            Frame(false, 0d);
            Frame(true, 0.5d);
            Assert.That((double)elapsed.GetValue(server), Is.Zero);
            Frame(true, 0.25d);
            Assert.That((double)elapsed.GetValue(server), Is.EqualTo(0.25d));
            one.Disconnect();
            two.Disconnect();
            yield return null;
            yield return CloseAll();
        }

        // The first came long ago, yet whoever stays when a full room loses somebody waits as if it had just begun.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_LeavingAFullRoom_GivesTheOthersAllTheTimeToFillAgain()
        {
            const double fill = 2d;
            RaceServer server = null;
            RaceClient one = null, two = null;
            yield return StartRoom(7893, fill, (s, a, b) => (server, one, two) = (s, a, b));
            one.Choose("RunnerProfile_Beta", true);
            yield return new WaitForSecondsRealtime((float)fill + 1f);
            Assert.That((one.LeftRace, two.LeftRace, one.Room.IsFull), Is.EqualTo((false, false, true)), "A full room does not run out of time to fill.");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("RACE-SERVER-TIMEOUT only 1 of 2 racers have a client"));
            two.Disconnect();
            yield return Until(() => !HasClient(server, 1), 5f);
            float left = Time.realtimeSinceStartup;
            yield return Until(() => !one.Room.IsFull, 5f);
            Assert.That((one.LeftRace, one.Room.Taken, one.Room[0].Ready, one.Room[0].RunnerId), Is.EqualTo((false, 1, true, "RunnerProfile_Beta")));
            Assert.That(one.RoomSecondsLeft, Is.InRange(0f, (float)fill));
            yield return Until(() => one.LeftRace, 10f);
            Assert.That(one.LeftBecause, Is.EqualTo(RaceServer.NotFilledReason));
            Assert.That(Time.realtimeSinceStartup - left, Is.InRange((float)fill - 0.5f, (float)fill + 3f));
            yield return CloseAll();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AChoiceTheServerCannotTake_SendsOnlyThatClientAway([Values("unknown", "malformed")] string choice)
        {
            RaceServer server = null;
            RaceClient one = null, two = null;
            yield return StartRoom(7894, 120d, (s, a, b) => (server, one, two) = (s, a, b));
            if (choice == "unknown") ExpectWarning("chose a runner this server does not have.*race[.]unknown-content");
            else
            {
                ExpectWarning("first violation, a choice that cannot be read: invalid choice flag");
                ExpectWarning("is sent away: malformed message");
            }
            SendNow(HoldMessage(one, "nothing"), "race.choice", choice == "unknown" ? RaceWire.EncodeChoice("RunnerProfile_Nobody", true) : new byte[] { 2, 0 });
            yield return Until(() => one.LeftRace, 5f);
            Assert.That(one.LeftBecause, Is.EqualTo(choice == "unknown" ? RaceClient.UnknownContentReason : RaceServer.ViolationReason));
            yield return Until(() => !two.Room[0].Taken, 5f);
            Assert.That((two.LeftRace, two.Room.Taken, two.Room[0].RunnerId, server.Round), Is.EqualTo((false, 1, "RunnerProfile_Alpha", 0u)));
            two.Disconnect();
            yield return null;
            yield return CloseAll();
        }

        private static bool Prepared(RaceServer server, int racer)
        {
            object slot = SlotOf(server, racer);
            return (bool)slot.GetType().GetField("Ready").GetValue(slot);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_OneNotReady_OnlyTheOtherRunsAndHearsLeft([Values(false, true)] bool leaves)
        {
            var pair = new Pair();
            yield return StartPair(7850, pair, withhold: 2, readyTimeout: leaves ? 0d : 2d);
            RaceClient racing = pair.Clients[0], absent = pair.Clients[1];
            yield return Until(() => Prepared(pair.Server, 0) && absent.Round != 0, 5f);
            Assert.That((racing.GoReceived, Prepared(pair.Server, 0), Prepared(pair.Server, 1)), Is.EqualTo((false, true, false)));
            if (leaves)
            {
                ExpectWarning("connected after setup");
                RaceClient late = MakeClient(7850, 200, new InputReplay(new InputLog()));
                yield return Until(() => late.LeftRace, 5f);
                Assert.That(late.LeftBecause, Is.EqualTo(RaceServer.AlreadyStartedReason));
                absent.Disconnect();
            }
            yield return Until(() => racing.GoReceived && racing.Standings != null && !HasClient(pair.Server, 1), 6f);
            Assert.That((racing.GoReceived, racing.RunningMask, absent.GoReceived), Is.EqualTo((true, 1, false)));
            if (!leaves) Assert.That(absent.LeftBecause, Is.EqualTo(RaceServer.NotReadyReason));
            Assert.That(racing.Standings[1].Status, Is.EqualTo(RaceStandings.Status.Left));
            yield return Until(() => pair.Worlds[0].Game.Tick > 10, 8f);
            Assert.That(pair.Worlds[0].Game.Tick, Is.GreaterThan(10));
            Assert.That((pair.Server.IsRunning(1), pair.Worlds[1].Game.Tick, pair.Server.Order[1]), Is.EqualTo((false, 0, 0)));
            racing.Disconnect();
            yield return null;
            yield return CloseAll();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_NobodyReady_TheRoomIsRenewed([Values(false, true)] bool leave)
        {
            var pair = new Pair();
            yield return StartPair(7851, pair, withhold: 3, readyTimeout: leave ? 0d : 2d);
            yield return Until(() => pair.Clients[0].Round == 1 && pair.Clients[1].Round == 1, 5f);
            Assert.That(pair.Server.Round, Is.EqualTo(1u));
            RaceStandings before = pair.Server.Standings;
            if (leave) foreach (var client in pair.Clients) client.Disconnect();
            yield return Until(() => pair.Server.Standings != before, 8f);
            Assert.That(pair.Server.Standings, Is.Not.SameAs(before));
            Assert.That(pair.Server.Round, Is.Zero);
            foreach (var client in pair.Clients)
            {
                Assert.That(client.GoReceived, Is.False);
                if (!leave) Assert.That(client.LeftBecause, Is.EqualTo(RaceServer.NotReadyReason));
            }
            yield return CloseAll();
        }

        private static (int, int, int) PositionBits(Vector3 p) =>
            (BitConverter.SingleToInt32Bits(p.x), BitConverter.SingleToInt32Bits(p.y), BitConverter.SingleToInt32Bits(p.z));

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_NextRound_ChangesGridAndIgnoresOldInputsAndReady()
        {
            var pair = new Pair();
            yield return StartPair(7852, pair, withhold: 3, readyTimeout: 0d);
            var server = pair.Server;
            yield return Until(() => pair.Clients[0].Round == 1 && pair.Clients[1].Round == 1, 5f);
            Assert.That(server.Round, Is.EqualTo(1u));
            var first = PositionBits(game.Player.transform.position);
            foreach (var c in pair.Clients) c.Disconnect();
            yield return Until(() => server.Round == 0, 5f);
            foreach (var c in pair.Clients) UnityEngine.Object.Destroy(c.gameObject);
            yield return null;
            int[] grid = StartGrid.Assign(2, 2);
            game.Circuit.UseStartSlot(2, grid[0]);
            game.StartRun();
            SimSnapshot round2Start = game.CaptureSnapshot();
            var expected = PositionBits(round2Start.Position);
            int stateBytes = SimSnapshotCodec.Encode(round2Start).Length;
            game.ReturnToStart();
            Assert.That(expected, Is.Not.EqualTo(first));
            RaceClient one = MakeClient(7852, 500, new InputReplay(new InputLog()), pair.ClientGames[0]);
            var firstSender = HoldMessage(one, "race.ready");
            yield return Until(() => HasClient(server, 0), 5f);
            ExpectWarning("first violation, UnexpectedReady");
            SendNow(firstSender, "race.ready", RaceWire.EncodeReady(2));
            yield return Until(() => GuardOf(server, 0).Violations == 1, 5f);
            Assert.That(GuardOf(server, 0).Violations, Is.EqualTo(1));
            RaceClient two = MakeClient(7852, 500, new InputReplay(new InputLog()), pair.ClientGames[1]);
            var sender = HoldMessage(two, "race.ready");
            yield return Until(() => one.Round == 2 && two.Round == 2, 5f);
            Assert.That((server.Round, one.Round, two.Round), Is.EqualTo((2u, 2u, 2u)));
            Assert.That(PositionBits(game.Player.transform.position), Is.EqualTo(expected));
            Assert.That(PositionBits(pair.Worlds[0].Player.transform.position), Is.EqualTo(expected));
            // A valid ready on the ordered channel fences both stale messages.
            SendNow(sender, "race.input", RaceWire.EncodeInputs(1, 1, new TickInput[1], 1));
            SendNow(sender, "race.ready", RaceWire.EncodeReady(1));
            SendNow(sender, "race.ready", RaceWire.EncodeReady(2));
            yield return Until(() => Prepared(server, 1), 5f);
            Assert.That(Prepared(server, 1), Is.True);
            Assert.That((GuardOf(server, 1).Violations, server.BufferOf(1).Received), Is.EqualTo((0, 0)));
            ExpectWarning("first violation, UnexpectedReady");
            SendNow(sender, "race.ready", RaceWire.EncodeReady(2));
            yield return Until(() => GuardOf(server, 1).Violations > 0, 5f);
            Assert.That(GuardOf(server, 1).Violations, Is.EqualTo(1));
            SendNow(sender, "race.input", RaceWire.EncodeInputs(2, 1, new TickInput[1], 1));
            yield return Until(() => GuardOf(server, 1).Violations > 1, 5f);
            Assert.That((GuardOf(server, 1).Violations, server.BufferOf(1).Received), Is.EqualTo((2, 0)));
            Vector3? start = null;
            object slot0 = SlotOf(server, 0);
            FieldInfo toOwnerField = slot0.GetType().GetField("ToOwner");
            var realToOwner = (DelayedSender)toOwnerField.GetValue(slot0);
            toOwnerField.SetValue(slot0, new DelayedSender((name, reliable, bytes) =>
            {
                if (name == "race.field" && RaceWire.FieldTickOf(bytes, out _) == 0)
                {
                    var racers = new RaceWire.FieldRacer[2];
                    for (int i = 0; i < 2; i++) racers[i] = new RaceWire.FieldRacer { State = new byte[stateBytes] };
                    RaceWire.DecodeField(bytes, racers, out _, out _, out _);
                    start = SimSnapshotCodec.Decode(racers[0].State).Position;
                }
                double t = Time.realtimeSinceStartupAsDouble;
                realToOwner.Send(name, reliable, bytes, t);
                realToOwner.Pump(t);
            }, 0d, 0d, 0d, 1));
            SendNow(firstSender, "race.ready", RaceWire.EncodeReady(2));
            yield return Until(() => start.HasValue && one.Predictor.StatesCompared > 0, 10f);
            Assert.That((one.GoReceived, two.GoReceived, start.HasValue), Is.EqualTo((true, true, true)));
            Assert.That(PositionBits(start.Value), Is.EqualTo(expected));
            Assert.That(one.Predictor.Corrections, Is.Zero);
            SendNow(sender, "race.input", RaceWire.EncodeInputs(1, int.MaxValue, new TickInput[1], 1));
            SendNow(sender, "race.ready", RaceWire.EncodeReady(1));
            SendNow(sender, "race.ready", RaceWire.EncodeReady(2));
            yield return Until(() => GuardOf(server, 1).Seen(ClientGuard.Violation.UnexpectedReady) >= 2, 5f);
            Assert.That(GuardOf(server, 1).Seen(ClientGuard.Violation.UnexpectedReady), Is.EqualTo(2));
            Assert.That(GuardOf(server, 1).Seen(ClientGuard.Violation.OutsideWindow), Is.Zero);
            Assert.That(GuardOf(server, 1).Violations, Is.EqualTo(3));
            // Netcode leaves an exception behind when a connected client is destroyed (DECISIONS "M7 1단계 묶음 4-b").
            one.Disconnect();
            two.Disconnect();
            yield return null;
            yield return CloseAll();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_ContentDisagrees_LeavesBeforeReady([Values("track", "runner", "unknown")] string change)
        {
            RaceClient client = null;
            yield return Connect(7853, 200, new InputReplay(new InputLog()), (name, bytes) =>
            {
                if (name != "race.setup") return bytes;
                var setup = RoundSetup.Decode(bytes);
                var runner = setup.Runner(0);
                if (change == "runner") runner.StatsHash ^= 1UL;
                return new RoundSetup(setup.Round, change == "unknown" ? "?" : setup.TrackId,
                    change == "track" ? setup.TrackHash ^ 1UL : setup.TrackHash, setup.Speed, setup.GridSeed,
                    new[] { runner }, 0).Encode();
            }, (s, c) => client = c);
            yield return Until(() => client.LeftRace, 5f);
            Assert.That(client.LeftBecause, Is.EqualTo(change == "unknown" ? RaceClient.UnknownContentReason : RaceClient.ContentMismatchReason));
            Assert.That(client.GoReceived, Is.False);
            yield return CloseAll();
        }

        // The client a player runs: it looks the race up in its catalog and has no game before it is assembled. Whatever it
        // cannot find or finds different, it leaves for, and loads nothing.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_CatalogDisagrees_LeavesBeforeLoading([Values("track id", "track hash", "runner id", "runner hash")] string change)
        {
            RaceServer server = null;
            RaceClient client = null;
            yield return ConnectCatalogClient(7857, bytes =>
            {
                var setup = RoundSetup.Decode(bytes);
                var runner = setup.Runner(0);
                if (change == "runner id") runner.Id = "?";
                if (change == "runner hash") runner.StatsHash ^= 1UL;
                return new RoundSetup(setup.Round, change == "track id" ? "?" : setup.TrackId,
                    change == "track hash" ? setup.TrackHash ^ 1UL : setup.TrackHash, setup.Speed, setup.GridSeed,
                    new[] { runner }, 0).Encode();
            }, (s, c) => (server, client) = (s, c));
            yield return Until(() => client.LeftRace, 5f);
            Assert.That(client.LeftBecause, Is.EqualTo(change.EndsWith("id") ? RaceClient.UnknownContentReason : RaceClient.ContentMismatchReason));
            Assert.That((client.GoReceived, client.Predictor), Is.EqualTo((false, (FieldPredictor)null)));
            Assert.That(Private(typeof(RaceClient), "loader").GetValue(client), Is.Null, "It must not load a race it will not run.");
            yield return Until(() => !HasClient(server, 0), 5f);
            Assert.That(HasClient(server, 0), Is.False);
            yield return CloseAll();
        }

        // An end that cannot be read while the race is still being assembled: there is no prediction to break yet, and what was
        // wrong with the message must still be told.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AnUnreadableEndBeforeAssembly_IsAFaultThatSaysWhy()
        {
            RaceServer server = null;
            RaceClient client = null;
            RoundSetup setup = default;
            yield return ConnectCatalogClient(7858, bytes =>
            {
                setup = RoundSetup.Decode(bytes);
                return null;
            }, (s, c) => (server, client) = (s, c));
            yield return Until(() => setup.Round == 1, 5f);
            Assert.That(setup.Round, Is.EqualTo(1u));
            // As it is while the scene loads; loading it here would take this test's own scene away.
            Private(typeof(RaceClient), "setup").SetValue(client, setup);
            Assert.That((client.Round, client.Predictor), Is.EqualTo((1u, (FieldPredictor)null)));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("RACE-CLIENT-FAULT the server's end could not be read.*InvalidDataException"));
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("InvalidDataException: Missing round number"));
            object slot = SlotOf(server, 0);
            SendNow((DelayedSender)slot.GetType().GetField("ToOwner").GetValue(slot), "race.end", new byte[1]);
            yield return Until(() => !HasClient(server, 0), 5f);
            Assert.That((HasClient(server, 0), client.LeftRace), Is.EqualTo((false, false)), "It closes the connection, for a fault and not as one who leaves.");
            yield return CloseAll();
        }

        // One client on the scene's catalog, and a server for one racer. onSetup: the setup's bytes to send instead, or null for none.
        private IEnumerator ConnectCatalogClient(ushort port, Func<byte[], byte[]> onSetup, Action<RaceServer, RaceClient> made)
        {
            yield return Load();
            var worlds = new RaceWorld[2];
            yield return FillWorlds(worlds);
            Time.timeScale = 1f;
            RaceServer server = MakeServer(new[] { worlds[1] }, port, 0d, 0);
            object slot = SlotOf(server, 0);
            FieldInfo toOwner = slot.GetType().GetField("ToOwner");
            var real = (DelayedSender)toOwner.GetValue(slot);
            toOwner.SetValue(slot, new DelayedSender((name, reliable, bytes) =>
            {
                byte[] instead = name == "race.setup" ? onSetup(bytes) : bytes;
                if (instead == null) return;
                real.Send(name, reliable, instead, 0d);
                real.Pump(0d);
            }, 0d, 0d, 0d, 1));
            var host = new GameObject("RaceClient");
            hosts.Add(host);
            RaceClient client = host.AddComponent<RaceClient>();
            client.Configure(Catalog(game), new InputReplay(new InputLog()), "127.0.0.1", port, 0d, 0d, 2, 500, true, false);
            client.Begin();
            made(server, client);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_ServerOnlyOrUnnamedMessage_IsMalformed([Values("race.setup", "race.go", "")] string name)
        {
            var pair = new Pair();
            yield return StartPair(7854, pair, withhold: 3);
            RaceClient client = pair.Clients[0];
            yield return Until(() => client.Round == 1, 5f);
            Assert.That(client.Round, Is.EqualTo(1u));
            ExpectWarning("first violation, an unexpected message");
            ExpectWarning("is sent away: malformed message");
            if (name.Length == 0) SendUnnamed(client);
            else SendNow(Sender(client), name, new byte[] { 1 });
            yield return Until(() => client.LeftRace, 5f);
            Assert.That(client.LeftBecause, Is.EqualTo(RaceServer.ViolationReason));
            pair.Clients[1].Disconnect();
            yield return null;
            yield return CloseAll();
        }

        // Without RunnerTilt the client has no model to copy for remote ghosts, so setup fails and it leaves with load-failed.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_WhenTheRaceCannotBeSetUp_TheClientLeavesWithLoadFailed()
        {
            yield return Load();
            var worlds = new RaceWorld[2];
            yield return FillWorlds(worlds);
            Time.timeScale = 1f;
            RaceServer server = MakeServer(new[] { worlds[1] }, 7856, 0d, 0);
            // Without its model there is nothing to draw the others with.
            UnityEngine.Object.DestroyImmediate(game.Player.GetComponent<ProtoHarness.ChainRush.Visuals.RunnerTilt>());
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("missing RunnerTilt for remote models"));
            RaceClient client = MakeClient(7856, 200, new InputReplay(new InputLog()), showRemote: true);
            yield return Until(() => client.LeftRace, 10f);
            Assert.That((client.LeftBecause, client.GoReceived), Is.EqualTo((RaceClient.LoadFailedReason, false)));
            yield return Until(() => server.Round == 0, 5f);
            Assert.That((HasClient(server, 0), server.Round), Is.EqualTo((false, 0u)), "Its racer is free again.");
            yield return CloseAll();
        }

        private static void SendUnnamed(RaceClient client)
        {
            object manager = Private(typeof(RaceClient), "manager").GetValue(client);
            object messages = manager.GetType().GetProperty("CustomMessagingManager").GetValue(manager);
            foreach (MethodInfo method in messages.GetType().GetMethods())
            {
                if (method.Name != "SendUnnamedMessage") continue;
                var parameters = method.GetParameters();
                if (parameters[0].ParameterType != typeof(ulong)) continue;
                Type writerType = parameters[1].ParameterType;
                Type allocator = writerType.GetConstructors()[0].GetParameters()[1].ParameterType;
                using var writer = (IDisposable)Activator.CreateInstance(writerType, 1, Enum.Parse(allocator, "Temp"), -1);
                writerType.GetMethod("WriteByteSafe", new[] { typeof(byte) }).Invoke(writer, new object[] { (byte)1 });
                method.Invoke(messages, new object[] { 0UL, writer, parameters[2].DefaultValue });
                return;
            }
            Assert.Fail("Missing NGO single-recipient unnamed message overload.");
        }

        private static IEnumerator FillWorlds(RaceWorld[] worlds)
        {
            for (int i = 1; i < worlds.Length; i++)
            {
#if UNITY_EDITOR
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, RaceWorld.IsolatedLoad);
#else
                yield break;
#endif
                Scene scene = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                    foreach (Camera camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                }
                worlds[i] = RaceWorld.FromScene(scene);
            }
        }

        private static RaceCatalog Catalog(ChainRushGame run)
        {
            foreach (GameObject root in run.gameObject.scene.GetRootGameObjects())
            {
                var assembler = root.GetComponentInChildren<RaceAssembler>(true);
                if (assembler != null) return assembler.Catalog;
            }
            throw new InvalidOperationException("Missing race assembler.");
        }

        private static void GiveAlpha(ChainRushGame run)
        {
            if (run.Player.Profile != null) return;
            Assert.That(Catalog(run).TryFindRunner("RunnerProfile_Alpha", out var alpha), Is.True);
            run.Player.Configure(alpha);
        }

        // ---- the server's field ------------------------------------------------------------------------------

        // Gives the only racer's client a setup and a go for four, and nothing that counts one racer.
        private static Func<string, byte[], byte[]> AsOneOfFour(int mask) => (name, bytes) =>
        {
            if (name == "race.setup")
            {
                RoundSetup one = RoundSetup.Decode(bytes);
                var runners = new (string, ulong)[4];
                for (int i = 0; i < runners.Length; i++) runners[i] = one.Runner(0);
                return new RoundSetup(one.Round, one.TrackId, one.TrackHash, one.Speed, one.GridSeed, runners, 0, one.Interaction).Encode();
            }
            if (name == "race.go")
            {
                RaceWire.DecodeGo(bytes, out uint round, out _, out int slack, out double startsAt);
                return RaceWire.EncodeGo(round, 4, mask, slack, startsAt);
            }
            return name == "race.standings" || name == "race.order" || name == "race.field" ? null : bytes;
        };

        // Four worlds assembled for a client stand Idle on their own distinct grid slots before the race starts,
        // and WorldOf/TiltOf reject out-of-range racer indices.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_FourWorlds_StandOnTheirGridSlotsBeforeStart_AndEnforceBounds()
        {
            yield return Load();
            var all = new RaceWorld[5];
            all[0] = RaceWorld.FromScene(SceneManager.GetActiveScene());
            yield return FillWorlds(all);
            Time.timeScale = 1f;
            RaceServer server = MakeServer(new[] { all[4] }, 7860, 0d, 0);
            object slot = SlotOf(server, 0);
            FieldInfo toOwner = slot.GetType().GetField("ToOwner");
            var real = (DelayedSender)toOwner.GetValue(slot);
            Func<string, byte[], byte[]> filter = AsOneOfFour(15);
            toOwner.SetValue(slot, new DelayedSender((name, reliable, bytes) =>
            {
                byte[] instead = filter(name, bytes);
                if (instead == null) return;
                real.Send(name, reliable, instead, 0d);
                real.Pump(0d);
            }, 0d, 0d, 0d, 1));
            var clientWorlds = new[] { all[0].Game, all[1].Game, all[2].Game, all[3].Game };
            RaceClient client = MakeClient(7860, 5000, new InputReplay(new InputLog()), clientWorlds, showRemote: true);
            yield return Until(() => client.GoReceived, 10f);
            Assert.That((client.GoReceived, client.RunningMask), Is.EqualTo((true, 15)), "Premise: it races as one of four.");

            int[] gridSlots = StartGrid.Assign(4, 1);
            var positions = new Vector3[4];
            for (int racer = 0; racer < 4; racer++)
            {
                ChainRushGame world = client.WorldOf(racer);
                Assert.That(world, Is.SameAs(clientWorlds[racer]), $"racer {racer} world must match field order.");
                Assert.That(client.TiltOf(racer), Is.Not.Null, $"racer {racer} must have a RunnerTilt.");
                Assert.That((world.AllowPause, world.ManualStart, world.SelfStepping), Is.EqualTo((false, false, false)), $"racer {racer} flags locked during race.");
                Pose expected = game.Circuit.StartPose(4, gridSlots[racer]);
                positions[racer] = world.Player.transform.position;
                Assert.That((positions[racer].x, positions[racer].z), Is.EqualTo((expected.position.x, expected.position.z)), $"racer {racer} grid position.");
                if (racer > 0)
                {
                    var anim = world.Player.GetComponent<ProtoHarness.ChainRush.Visuals.RunnerAnimation>();
                    Assert.That(anim.Current, Is.EqualTo(ProtoHarness.ChainRush.Visuals.RunnerAnimation.Pose.Idle), $"racer {racer} stands Idle before start.");
                }
            }
            for (int a = 0; a < 4; a++)
                for (int b = a + 1; b < 4; b++)
                    Assert.That(Vector3.Distance(positions[a], positions[b]), Is.GreaterThan(1f), $"slots for racers {a} and {b} must differ.");

            Assert.Throws<ArgumentOutOfRangeException>(() => client.WorldOf(4));
            Assert.Throws<ArgumentOutOfRangeException>(() => client.TiltOf(-1));
            client.Disconnect();
            yield return null;
            yield return CloseAll();
            for (int racer = 0; racer < 4; racer++)
                Assert.That((clientWorlds[racer].AllowPause, clientWorlds[racer].ManualStart), Is.EqualTo((true, true)), $"racer {racer} flags restored on destroy.");
        }

        // The HUD of a client's own world shows the server's place for it and its opponents on the minimap; one that has left
        // the race goes off the map with its model, and the HUD is let go with the client.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_TheHud_ShowsTheServersPlace_AndTheOpponentsStillInTheRace()
        {
            yield return Load();
            var all = new RaceWorld[5];
            all[0] = RaceWorld.FromScene(SceneManager.GetActiveScene());
            yield return FillWorlds(all);
            Time.timeScale = 1f;
            RaceServer server = MakeServer(new[] { all[4] }, 7862, 0d, 0);
            object slot = SlotOf(server, 0);
            FieldInfo toOwner = slot.GetType().GetField("ToOwner");
            var real = (DelayedSender)toOwner.GetValue(slot);
            Func<string, byte[], byte[]> filter = AsOneOfFour(15);
            toOwner.SetValue(slot, new DelayedSender((name, reliable, bytes) =>
            {
                byte[] instead = filter(name, bytes);
                if (instead == null) return;
                real.Send(name, reliable, instead, 0d);
                real.Pump(0d);
            }, 0d, 0d, 0d, 1));
            var hud = game.GetComponent<ChainRushHud>();
            Assert.That((hud.BotPlaceText, hud.MinimapOpponents), Is.EqualTo(("", 0)), "Premise: no race, no opponents.");
            RaceClient client = MakeClient(7862, 5000, new InputReplay(new InputLog()), new[] { all[0].Game, all[1].Game, all[2].Game, all[3].Game }, showRemote: true);
            yield return Until(() => client.GoReceived && hud.MinimapShown, 10f);
            Assert.That((client.GoReceived, hud.MinimapShown), Is.EqualTo((true, true)), "Premise: the race counts in, with its map.");
            Assert.That(client.RacerNames, Is.EqualTo(new[] { "ALPHA 1", "ALPHA 2", "ALPHA 3", "ALPHA 4" }));
            Assert.That(hud.MinimapOpponents, Is.EqualTo(3), "Every opponent on the grid is on the map.");
            Assert.That(hud.BotPlaceText, Is.Empty, "The server has not placed it yet.");

            var running = new RaceStandings.Entry(RaceStandings.Status.Running, -1, 0, false);
            SendNow(real, "race.standings", RaceWire.EncodeStandings(client.Round, 0, new[] { running, running, running, running }));
            SendNow(real, "race.order", RaceWire.EncodeOrder(client.Round, 0, new[] { 3, 1, 2, 4 }));
            yield return Until(() => hud.BotPlaceText.Length > 0, 5f);
            Assert.That((client.OwnPlace, hud.BotPlaceText), Is.EqualTo((3, "3rd")));
            Assert.That(hud.MinimapOpponents, Is.EqualTo(3));

            var left = new RaceStandings.Entry(RaceStandings.Status.Left, -1, 0, true);
            SendNow(real, "race.standings", RaceWire.EncodeStandings(client.Round, 0, new[] { running, running, left, running }));
            yield return Until(() => hud.BotPlaceText == "2nd" && hud.MinimapOpponents == 2, 5f);
            Assert.That((client.OwnPlace, hud.BotPlaceText, hud.MinimapOpponents), Is.EqualTo((2, "2nd", 2)), "The one that left is out of the places and off the map.");
            Assert.That(client.LeftRace, Is.False, client.LeftBecause);

            client.Disconnect();
            Assert.That((client != null, hud.BotPlaceText), Is.EqualTo((true, "")), "The HUD is let go with the race, not only with the client's object.");
            var own = new[] { game };
            hud.BindRace(own, 0, _ => false, () => 1);
            Assert.Throws<InvalidOperationException>(() => hud.BindRace(own, 0, _ => false, () => 1), "One race at a time.");
            yield return CloseAll();
            yield return null;
            Assert.That(hud.BotPlaceText, Is.EqualTo("1st"), "The old client's end leaves the next race on the HUD.");
            hud.UnbindRace();
            Assert.That(hud.BotPlaceText, Is.Empty);
        }

        // An opponent's world as a race loads it (all but its runner hidden) still draws the chain its runner swings on.
        [UnityTest, Timeout(120000)]
        public IEnumerator OpponentWorld_WhileItsRunnerSwings_DrawsItsChain()
        {
            yield return Load();
            RaceCatalog catalog = Catalog(game);
            Assert.That(catalog.TryFindTrack(game.Circuit.Definition.name, out TrackDefinition track, out string title), Is.True, "Premise: the scene's track is in the catalog.");
            RunnerProfile runner = catalog.RunnerAt(0);
            var loader = new RaceWorldLoader();
            yield return loader.Load(new RaceSetup(track, title, "", RaceMode.Multi, SpeedClass.Fast, runner, keepRecord: false).ForOpponent(runner), RaceWorld.IsolatedLoad);
            Assert.That(loader.Succeeded, Is.True, loader.Error);
            RaceWorld opponent = loader.World;
            yield return null;
            yield return null;
            Assert.That(opponent.Game.GetComponent<ChainRushHud>().enabled, Is.False, "Premise: all but its runner is hidden.");
            MeshRenderer chain = null;
            foreach (MeshRenderer renderer in opponent.Player.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.name == "Steel chain mesh") chain = renderer;
            Assert.That(chain, Is.Not.Null, "The runner has a chain.");
            opponent.Game.SelfStepping = false;
            opponent.Game.StartRun();
            yield return null;
            Assert.That(chain.enabled, Is.False, "It swings on nothing yet.");
            opponent.Game.Racer.SwingCenter = opponent.Player.transform.position + Vector3.right * 6f;
            opponent.Game.Racer.SwingTicks = 1;
            yield return null;
            yield return null;
            Assert.That(chain.enabled, Is.True, "It swings: its chain shows.");
            Assert.That(chain.gameObject.activeInHierarchy, Is.True);
            opponent.Game.Racer.SwingTicks = 0;
            yield return null;
            yield return null;
            Assert.That(chain.enabled, Is.False);
            yield return SceneManager.UnloadSceneAsync(loader.Scene);
        }

        // A go that leaves this client out: it was not ready in time, whatever it thinks.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_AGoWithoutThisClient_IsLeavingForNotReady()
        {
            yield return Load();
            var all = new RaceWorld[5];
            all[0] = RaceWorld.FromScene(SceneManager.GetActiveScene());
            yield return FillWorlds(all);
            Time.timeScale = 1f;
            RaceServer server = MakeServer(new[] { all[4] }, 7861, 0d, 0);
            object slot = SlotOf(server, 0);
            FieldInfo toOwner = slot.GetType().GetField("ToOwner");
            var real = (DelayedSender)toOwner.GetValue(slot);
            Func<string, byte[], byte[]> filter = AsOneOfFour(14);
            toOwner.SetValue(slot, new DelayedSender((name, reliable, bytes) =>
            {
                byte[] instead = filter(name, bytes);
                if (instead == null) return;
                real.Send(name, reliable, instead, 0d);
                real.Pump(0d);
            }, 0d, 0d, 0d, 1));
            RaceClient client = MakeClient(7861, 5000, new InputReplay(new InputLog()), new[] { all[0].Game, all[1].Game, all[2].Game, all[3].Game });
            yield return Until(() => client.LeftRace, 10f);
            Assert.That((client.LeftRace, client.LeftBecause, client.GoReceived), Is.EqualTo((true, RaceServer.NotReadyReason, false)));
            Assert.That(client.Predictor.Faulted, Is.False, client.Predictor.FaultReason);
            yield return CloseAll();
        }

        // Three places, and one never says that it is ready. The two that start race, tick for tick and bit for bit, as a field
        // of those two alone from the same grid, on the inputs the server ran them with (a missed one too), with contact, draft
        // and catch-up on. One field step is one tick of every world.
        [UnityTest, Timeout(240000)]
        public IEnumerator Connected_AFieldWithoutTheOneNotReady_IsTheFieldOfTheOthersBitForBit()
        {
            const ushort port = 7862;
            const int ticks = 500;
            yield return Load();
            var all = new RaceWorld[12];
            all[0] = RaceWorld.FromScene(SceneManager.GetActiveScene());
            yield return FillWorlds(all);
            var worlds = new[] { all[9], all[10], all[11] };
            Time.timeScale = 1f;
            RaceServer server = MakeServer(worlds, port, 0d, 0, readyTimeout: 3d, interaction: true);
            foreach (RaceWorld world in worlds) Assert.That(world.Game.SelfStepping, Is.False, "The field steps the server's worlds.");
            var ran = new[] { new List<byte[]>(), new List<byte[]>() };
            var inputs = new[] { new InputLog(), new InputLog() };
            FieldInfo consumed = Private(typeof(ServerInputBuffer), "last");
            var watches = new Action<int>[2];
            for (int i = 0; i < 2; i++)
            {
                ChainRushGame run = worlds[i].Game;
                List<byte[]> states = ran[i];
                InputLog log = inputs[i];
                int racer = i;
                watches[i] = tick =>
                {
                    if (!run.IsRunning) return;
                    states.Add(SimSnapshotCodec.Encode(run.CaptureSnapshot()));
                    log.Add((TickInput)consumed.GetValue(BufferOf(server, racer)));
                };
                run.TickCompleted += watches[i];
            }
            var clients = new List<RaceClient>();
            for (int i = 0; i < 3; i++)
            {
                int racer = i;
                var clientGames = new[] { all[i * 3].Game, all[i * 3 + 1].Game, all[i * 3 + 2].Game };
                RaceWorld ownWorld = all[i * 3 + i];
                var bot = new CircuitBot(ownWorld.Game, ownWorld.Player, ownWorld.Grapple, ownWorld.Circuit);
                RaceClient client = MakeClient(port, 5000, bot, clientGames, neverReady: i == 2);
                clients.Add(client);
                yield return Until(() => client.Connected && HasClient(server, racer), 10f);
                Assert.That(HasClient(server, racer), Is.True, $"Premise: client {i} is racer {i}.");
            }
            yield return Until(() => ran[0].Count > 0, 20f);
            Assert.That(ran[0].Count, Is.GreaterThan(0), "Premise: the race started.");
            yield return new WaitForFixedUpdate();
            int before = worlds[0].Game.Tick;
            for (int i = 0; i < 10; i++) yield return new WaitForFixedUpdate();
            Assert.That(worlds[0].Game.Tick - before, Is.EqualTo(10), "One physics step is one tick.");
            yield return Until(() => ran[0].Count >= ticks && ran[1].Count >= ticks, 20f);
            Assert.That(Math.Min(ran[0].Count, ran[1].Count), Is.GreaterThanOrEqualTo(ticks), "Premise: both ran that far.");
            Assert.That((worlds[2].Game.IsRunning, worlds[2].Game.Tick), Is.EqualTo((false, 0)));
            for (int i = 0; i < 2; i++) worlds[i].Game.TickCompleted -= watches[i];
            yield return LeaveAll(clients);
            yield return CloseAll();
            foreach (RaceWorld world in worlds) Assert.That(world.Game.SelfStepping, Is.True, "The server gives back what it took.");

            int[] grid = StartGrid.Assign(3, 1);
            var alone = new[] { worlds[0].Game, worlds[1].Game };
            foreach (ChainRushGame run in alone) run.SelfStepping = false;
            for (int i = 0; i < 2; i++)
            {
                alone[i].ReturnToStart();
                alone[i].Circuit.UseStartSlot(3, grid[i]);
                alone[i].ReturnToStart();
                alone[i].SetInputSource(new InputReplay(inputs[i]));
            }
            var core = new RaceFieldCore(alone);
            foreach (ChainRushGame run in alone) run.StartRun();
            int shared = 0;
            for (int t = 0; t < ticks; t++)
            {
                core.StepTick();
                for (int i = 0; i < 2; i++)
                {
                    core.UpdateProgress(i);
                    Assert.That(ran[i][t], Is.EqualTo(SimSnapshotCodec.Encode(alone[i].CaptureSnapshot())), $"racer {i} after tick {t + 1}");
                    if (alone[i].Player.AppliedCatchupShare > 0f || alone[i].Player.DraftCharge > 0f || core.ContactSequence(i) > 0) shared++;
                }
            }
            Assert.That(shared, Is.GreaterThan(0), "Premise: the two did something to each other.");
        }

        // Oversized field (5 racers > 1200 B unreliable message limit): StartRacers fails ONCE, logs an error, and sends
        // every client away with ServerErrorReason instead of throwing repeatedly every frame.
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_OversizedField_StopsOnceAndSendsEveryoneAwayWithServerError()
        {
            const ushort port = 7866;
            const int racers = 5;
            yield return Load();
            var all = new RaceWorld[racers * 2];
            all[0] = RaceWorld.FromScene(game.gameObject.scene);
            yield return FillWorlds(all);
            var serverWorlds = new RaceWorld[racers];
            var clientGames = new ChainRushGame[racers];
            for (int i = 0; i < racers; i++)
            {
                clientGames[i] = all[i].Game;
                serverWorlds[i] = all[racers + i];
            }

            int errorCount = 0;
            Application.LogCallback watch = (msg, _, type) =>
            {
                if (type == LogType.Error && msg.Contains("one unreliable message may have")) errorCount++;
            };
            Application.logMessageReceived += watch;
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"RaceServer: a field of 5 racers can be \d+ bytes, more than the 1200 one unreliable message may have; the race does not start \(race\.server-error\)\."));
            try
            {
                Time.timeScale = 1f;
                RaceServer server = MakeServer(serverWorlds, port, 0d, 0, readyTimeout: 0.2d, interaction: true);
                var clients = new RaceClient[racers];
                for (int i = 0; i < racers; i++)
                {
                    int r = i;
                    clients[i] = MakeClient(port, 500, new InputReplay(new InputLog()), clientGames, neverReady: r < racers - 1);
                    yield return Until(() => clients[r].Connected && HasClient(server, r), 10f);
                    Assert.That(HasClient(server, r), Is.True, $"Premise: client {r} joined.");
                }
                yield return Until(() => clients[0].LeftRace && clients[1].LeftRace && clients[2].LeftRace && clients[3].LeftRace, 5f);
                for (int i = 0; i < racers - 1; i++) clients[i].enabled = false;
                yield return Until(() => clients[racers - 1].LeftRace, 15f);
                for (int f = 0; f < 10; f++) yield return null;
                Assert.That(errorCount, Is.EqualTo(1), "Oversized field error must fire once, never repeat every frame.");
                Assert.That((clients[racers - 1].LeftRace, clients[racers - 1].LeftBecause), Is.EqualTo((true, RaceServer.ServerErrorReason)));
                yield return CloseAll();
            }
            finally
            {
                Application.logMessageReceived -= watch;
            }
        }

        // Authoritative server worlds disable AllowPause (so Esc cannot freeze broadcasts) and restore it on destroy;
        // RaceClock.ClearSlack resets a skewed clock rate back to 1x once a racer finishes.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_ServerWorlds_DisableAllowPauseAndRestoreOnDestroy_AndClockClearsSlack()
        {
            var pair = new Pair();
            yield return StartPair(7867, pair);
            yield return Until(() => pair.Clients[0].Round == 1 && pair.Clients[1].Round == 1, 5f);
            Assert.That((pair.Clients[0].Round, pair.Clients[1].Round), Is.EqualTo((1u, 1u)), "Premise: both clients took the grid.");
            Assert.That(pair.Worlds[0].Game.AllowPause, Is.False);
            Assert.That(pair.Worlds[1].Game.AllowPause, Is.False);
            Assert.That(pair.Games[0].AllowPause, Is.False);
            Assert.That(pair.Games[1].AllowPause, Is.False);
            yield return LeaveAll(pair.Clients);
            yield return CloseAll();
            Assert.That(pair.Worlds[0].Game.AllowPause, Is.True);
            Assert.That(pair.Worlds[1].Game.AllowPause, Is.True);
            Assert.That(pair.Games[0].AllowPause, Is.True);
            Assert.That(pair.Games[1].AllowPause, Is.True);

            var clock = new RaceClock { SlackTarget = 3 };
            for (int i = 0; i < 10; i++) clock.AddSlack(0);
            Assert.That(clock.Rate, Is.GreaterThan(1d), "Premise: zero slack speeds the clock up.");
            clock.ClearSlack();
            Assert.That(clock.Rate, Is.EqualTo(1d), "ClearSlack must restore neutral 1x rate after finish.");
        }

        // Both finish on one tick: both are first, and the standings that say so are one message.
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_TwoFinishesOnOneTick_AreBothFirst_InOneMessage()
        {
            var pair = new Pair();
            yield return StartPair(7863, pair);
            yield return Until(() => pair.Worlds[0].Game.Tick > 60 && pair.Worlds[1].Game.Tick > 60, 15f);
            AssertBothRunPast(pair, 60);
            var lines = new List<string>();
            Application.LogCallback watch = (message, stackTrace, type) =>
            {
                if (message.StartsWith("RACE-SERVER-STANDINGS", StringComparison.Ordinal) || message.StartsWith("RACE-SERVER-ORDER", StringComparison.Ordinal)) lines.Add(message);
            };
            yield return new WaitForFixedUpdate();
            Application.logMessageReceived += watch;
            try
            {
                foreach (RaceWorld world in pair.Worlds) PutBeforeTheFinish(world.Game);
                yield return Until(() => pair.Clients[0].Finished && pair.Clients[1].Finished && pair.Clients[0].Standings[1].Final && pair.Clients[1].Standings[0].Final, 5f);
            }
            finally
            {
                Application.logMessageReceived -= watch;
            }
            List<string> standings = lines.FindAll(l => l.StartsWith("RACE-SERVER-STANDINGS", StringComparison.Ordinal));
            Assert.That(standings.Count, Is.EqualTo(1), string.Join(" | ", lines));
            Assert.That(standings[0], Does.Match(@"0=Finished@(\d+)#1 1=Finished@\1#1$"));
            Assert.That(lines.Count - standings.Count, Is.LessThanOrEqualTo(1), "The order goes once a tick at most: " + string.Join(" | ", lines));
            foreach (RaceClient client in pair.Clients) Assert.That((client.Standings[0].Place, client.Standings[1].Place), Is.EqualTo((1, 1)));
            yield return LeaveAll(pair.Clients);
            yield return CloseAll();
        }

        // The field breaks in the middle of a step (a world throws), or its worlds are no longer on one tick. Nobody races on in
        // a broken field: everyone is told why, and the room takes the next racers.
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_WhenTheFieldBreaks_EveryoneIsSentAway_AndTheNextRaceRuns([Values(false, true)] bool outOfStep)
        {
            ushort port = (ushort)(outOfStep ? 7865 : 7864);
            var pair = new Pair();
            yield return StartPair(port, pair);
            yield return Until(() => pair.Worlds[0].Game.Tick > 60 && pair.Worlds[1].Game.Tick > 60, 15f);
            AssertBothRunPast(pair, 60);
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex(outOfStep ? "RaceServer: racer 1 at tick \\d+, expected \\d+" : BrokenInput.Message));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("RaceServer: field stopped in round 1 .*race[.]server-error"));
            yield return new WaitForFixedUpdate();
            if (outOfStep) pair.Worlds[1].Game.StepTick();
            else pair.Worlds[1].Game.SetInputSource(new BrokenInput());
            yield return Until(() => pair.Clients[0].LeftRace && pair.Clients[1].LeftRace, 5f);
            foreach (RaceClient client in pair.Clients)
            {
                Assert.That((client.LeftRace, client.LeftBecause, client.Finished), Is.EqualTo((true, RaceServer.ServerErrorReason, false)));
                Assert.That(client.Predictor.Faulted, Is.False, client.Predictor.FaultReason);
            }
            yield return Until(() => pair.Server.Round == 0, 5f);
            Assert.That(pair.Server.Round, Is.Zero, "The room must be new.");
            foreach (RaceClient client in pair.Clients) UnityEngine.Object.Destroy(client.gameObject);
            yield return null;
            for (int i = 0; i < 2; i++)
            {
                int racer = i;
                pair.Clients[i] = MakeClient(port, 5000, new InputReplay(new InputLog()), pair.ClientGames[i]);
                yield return Until(() => HasClient(pair.Server, racer), 10f);
            }
            yield return Until(() => pair.Worlds[0].Game.Tick > 60 && pair.Worlds[1].Game.Tick > 60, 15f);
            AssertBothRunPast(pair, 60);
            Assert.That((pair.Server.Round, pair.Clients[0].LeftRace, pair.Clients[1].LeftRace), Is.EqualTo((2u, false, false)));
            yield return LeaveAll(pair.Clients);
            yield return CloseAll();
        }

        private sealed class BrokenInput : IInputSource
        {
            public const string Message = "This test's input is broken";
            public void Poll() { }
            public void Clear() { }
            public TickInput Consume() => throw new InvalidOperationException(Message);
        }

        // Who leaves while running no longer counts as the leader the others are pulled towards; who has finished still does.
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_WhoLeavesWhileRunning_IsOutOfTheLead_WhoFinishedStaysInIt([Values(false, true)] bool finished)
        {
            var pair = new Pair();
            yield return StartPair((ushort)(finished ? 7867 : 7866), pair, interaction: true);
            yield return Until(() => pair.Worlds[0].Game.Tick > 60 && pair.Worlds[1].Game.Tick > 60, 15f);
            AssertBothRunPast(pair, 60);
            var core = (RaceFieldCore)Private(typeof(RaceServer), "core").GetValue(pair.Server);
            var progress = (double[])Private(typeof(RaceFieldCore), "progress").GetValue(core);
            Assert.That(progress[1], Is.GreaterThan(0d), "Premise: its distance counts.");
            if (finished)
            {
                PutBeforeTheFinish(pair.Worlds[1].Game);
                yield return Until(() => pair.Clients[1].Finished, 5f);
                Assert.That(pair.Clients[1].Finished, Is.True, "Premise: it has finished.");
            }
            pair.Clients[1].Disconnect();
            yield return Until(() => !HasClient(pair.Server, 1), 5f);
            int tick = pair.Worlds[0].Game.Tick;
            yield return Until(() => pair.Worlds[0].Game.Tick > tick + 5, 5f);
            Assert.That(pair.Worlds[0].Game.Tick, Is.GreaterThan(tick + 5), "The other runs on.");
            if (finished) Assert.That(progress[1], Is.GreaterThan(progress[0]));
            else Assert.That(progress[1], Is.EqualTo(double.NegativeInfinity));
            yield return CloseAll();
        }

        // Two consecutive rounds on one server with interaction (contact, draft, catch-up) enabled: round 1's state,
        // contacts and progress do not bleed into round 2, and both clients predict the opponent's world through race.field.
        [UnityTest, Timeout(180000)]
        public IEnumerator Connected_WithInteraction_TwoRoundsInARow_CarryNoStateAcrossRounds()
        {
            const ushort port = 7869;
            var pair = new Pair();
            yield return StartPair(port, pair, interaction: true);
            yield return Until(() => pair.Worlds[0].Game.Tick > 80 && pair.Worlds[1].Game.Tick > 80, 15f);
            AssertBothRunPast(pair, 80);
            Assert.That(pair.Clients[1].WorldOf(0).Player.IsGrounded, Is.True, "Opponent world runs on the ground via race.field.");
            Assert.That((pair.Clients[0].Predictor.Faulted, pair.Clients[1].Predictor.Faulted), Is.EqualTo((false, false)));

            yield return LeaveAll(pair.Clients);
            yield return Until(() => pair.Server.Round == 0, 5f);
            Assert.That(pair.Server.Round, Is.Zero, "The server room must reset after everyone leaves.");
            foreach (RaceClient c in pair.Clients) UnityEngine.Object.Destroy(c.gameObject);
            yield return null;

            for (int i = 0; i < 2; i++)
            {
                int racer = i;
                pair.Clients[i] = MakeClient(port, 5000, new InputReplay(new InputLog()), pair.ClientGames[i]);
                yield return Until(() => HasClient(pair.Server, racer), 10f);
            }
            yield return Until(() => pair.Worlds[0].Game.Tick > 80 && pair.Worlds[1].Game.Tick > 80, 15f);
            AssertBothRunPast(pair, 80);
            Assert.That(pair.Server.Round, Is.EqualTo(2u));
            Assert.That((pair.Clients[0].Round, pair.Clients[1].Round), Is.EqualTo((2u, 2u)));
            Assert.That((pair.Clients[0].Predictor.Faulted, pair.Clients[1].Predictor.Faulted), Is.EqualTo((false, false)));
            Assert.That((pair.Clients[0].Predictor.Corrections, pair.Clients[1].Predictor.Corrections), Is.EqualTo((0, 0)),
                "Clean idle inputs in round 2 must match bit for bit with no bleed from round 1.");
            yield return LeaveAll(pair.Clients);
            yield return CloseAll();
        }

        // An address that is none is refused before anything starts. The server takes the stepping of its worlds and gives it back.
        [UnityTest, Timeout(120000)]
        public IEnumerator Connected_TheListeningAddress_MustBeAnIp()
        {
            yield return Load();
            GiveAlpha(game);
            var worlds = new[] { RaceWorld.FromScene(SceneManager.GetActiveScene()) };
            var host = new GameObject("RaceServer");
            hosts.Add(host);
            RaceServer server = host.AddComponent<RaceServer>();
            foreach (string bad in new[] { "", "localhost", "256.0.0.1" })
                Assert.Throws<ArgumentException>(() => server.Configure(worlds, 7868, 3, 0d, 0d, 1, 0f, listenAddress: bad), bad);
            server.Configure(worlds, 7868, 3, 0d, 0d, 1, 0f, listenAddress: "127.0.0.2");
            server.Begin();
            Assert.That(game.SelfStepping, Is.False);
            yield return CloseAll();
            Assert.That(game.SelfStepping, Is.True);
        }

        // A race of two in this one process: racer i's client runs ClientGames[i] (with Games[i] = ClientGames[i][i] as its own),
        // and the server runs both racers in Worlds[0..1].
        private sealed class Pair
        {
            public RaceServer Server;
            public readonly RaceWorld[] Worlds = new RaceWorld[2];
            public readonly RaceClient[] Clients = new RaceClient[2];
            public readonly ChainRushGame[] Games = new ChainRushGame[2];
            public readonly ChainRushGame[][] ClientGames = { new ChainRushGame[2], new ChainRushGame[2] };
        }

        // Client 0 owns `game` as its racer 0 world; five isolated copies supply client 0's opponent, client 1's two worlds,
        // and the server's two worlds.
        private IEnumerator StartPair(ushort port, Pair pair, double input = 10d, int withhold = 0, double readyTimeout = 30d, bool interaction = false, bool byHand = false, double choose = 60d, double finishLimit = 0d, double results = 0d, ushort through = 0)
        {
            yield return Load();
            pair.ClientGames[0][0] = game;
            pair.Games[0] = game;
            var copies = new RaceWorld[5];
            for (int i = 0; i < copies.Length; i++)
            {
#if UNITY_EDITOR
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, RaceWorld.IsolatedLoad);
#endif
                Scene copy = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
                foreach (GameObject root in copy.GetRootGameObjects())
                {
                    foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                    foreach (Camera camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                }
                RaceWorld world = RaceWorld.FromScene(copy);
                Assert.That(world.Game, Is.Not.SameAs(game));
                copies[i] = world;
            }
            pair.Worlds[0] = copies[0];
            pair.Worlds[1] = copies[1];
            pair.ClientGames[0][1] = copies[2].Game;
            pair.ClientGames[1][0] = copies[3].Game;
            pair.ClientGames[1][1] = copies[4].Game;
            pair.Games[1] = copies[4].Game;
            Time.timeScale = 1f;
            pair.Server = MakeServer(pair.Worlds, port, 0d, 0, input: input, readyTimeout: readyTimeout, interaction: interaction, choose: choose, finishLimit: finishLimit, results: results);
            for (int i = 0; i < 2; i++)
            {
                int racer = i;
                RaceClient client = MakeClient(through != 0 ? through : port, 5000, new InputReplay(new InputLog()), pair.ClientGames[i], neverReady: (withhold & (1 << i)) != 0, byHand: byHand);
                pair.Clients[i] = client;
                yield return Until(() => client.Connected && HasClient(pair.Server, racer), 10f);
                Assert.That(client.Connected && HasClient(pair.Server, racer), Is.True, $"Premise: client {i} is connected and is racer {i}.");
            }
        }

        // The runner stays where it is, but its last lap is done but for a step: the server's run finishes on one of its next
        // ticks. The lap times are nonsense, and nobody reads them here. Between ticks, while it runs.
        private static void PutBeforeTheFinish(ChainRushGame run)
        {
            SimSnapshot now = run.CaptureSnapshot();
            CircuitRace.Snapshot circuitNow = now.Circuit;
            LapCounter.Snapshot laps = circuitNow.Laps;
            int lapCount = laps.LapEndTicks.Length;
            laps.Completed = lapCount - 1;
            laps.NextCheckpoint = laps.CheckpointTicks.Length / lapCount;
            laps.Progress = run.Circuit.Definition.LapLength * lapCount - 0.01d;
            circuitNow.Laps = laps;
            run.RestoreSnapshot(new SimSnapshot(now.Tick, now.Racer, now.Position, circuitNow));
        }

        // Out of the race: no fault, and no tick more.
        private static IEnumerator AssertStandsStill(RaceClient client, ChainRushGame run)
        {
            int tick = run.Tick;
            Assert.That((client.Predictor.Faulted, run.IsRunning, client.Finished), Is.EqualTo((false, false, false)), client.Predictor.FaultReason);
            // As the keyboard would (ChainRushGame.Update).
            run.TogglePause();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That((client.Predictor.Faulted, run.IsRunning, run.Tick), Is.EqualTo((false, false, tick)), client.Predictor.FaultReason);
        }

        // Two clients still connected when their managers are destroyed in one frame make Netcode log an exception of its own.
        private static IEnumerator LeaveAll(IEnumerable<RaceClient> clients)
        {
            foreach (RaceClient client in clients) client.Disconnect();
            yield return null;
        }

        // Ends the test's servers and clients while it still runs: what they log as they go is not for TearDown's check.
        private IEnumerator CloseAll()
        {
            foreach (GameObject host in hosts) if (host != null) UnityEngine.Object.Destroy(host);
            hosts.Clear();
            for (int frame = 0; frame < 3; frame++) yield return null;
        }

        private static FieldInfo Private(Type type, string name) => type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);

        private static ServerInputBuffer BufferOf(RaceServer server, int index)
        {
            object slot = SlotOf(server, index);
            return (ServerInputBuffer)slot.GetType().GetField("Buffer").GetValue(slot);
        }

        private static void AssertBothRunPast(Pair pair, int tick)
        {
            for (int i = 0; i < 2; i++)
            {
                Assert.That(pair.Server.IsRunning(i), Is.True, $"Premise: racer {i} runs.");
                Assert.That(pair.Worlds[i].Game.Tick, Is.GreaterThan(tick), $"Premise: racer {i} has got that far.");
            }
        }

        private static ClientGuard GuardOf(RaceServer server, int index)
        {
            object slot = SlotOf(server, index);
            return (ClientGuard)slot.GetType().GetField("Guard").GetValue(slot);
        }

        // Plays nothing, and takes `Milliseconds` for each tick.
        private sealed class SlowInput : IInputSource
        {
            public int Milliseconds;
            public int Taken;
            public Func<bool> Active;

            public void Poll() { }
            public void Clear() { }

            public TickInput Consume()
            {
                if (Active == null || Active())
                {
                    Taken++;
                    if (Milliseconds > 0) System.Threading.Thread.Sleep(Milliseconds);
                }
                return default;
            }
        }

        // Loads two worlds and connects a client in the first (`game`) to a server that runs its racer in the second. `filter`,
        // if given, is asked about everything the server sends that client: what to send instead, or null for nothing.
        // input, longest: the server's time limits (inputTimeoutSeconds, maxRaceSeconds); clientLoss: the client's lossRate.
        private IEnumerator Connect(ushort port, int ticks, IInputSource live, Func<string, byte[], byte[]> filter, Action<RaceServer, RaceClient> made,
            double input = 10d, double longest = 900d, double clientLoss = 0d, bool showRemote = false)
        {
            yield return Load();
            Scene clientScene = SceneManager.GetActiveScene();
            // Unity logs every frame that there are two listeners.
            foreach (GameObject root in clientScene.GetRootGameObjects())
                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, RaceWorld.IsolatedLoad);
#endif
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetSceneAt(SceneManager.sceneCount - 1));
            Assert.That(world.Game, Is.Not.SameAs(game));
            Time.timeScale = 1f;
            RaceServer server = MakeServer(new[] { world }, port, 0d, ticks, input: input, longest: longest);
            if (filter != null)
            {
                object slot = SlotOf(server, 0);
                FieldInfo toOwner = slot.GetType().GetField("ToOwner");
                var real = (DelayedSender)toOwner.GetValue(slot);
                toOwner.SetValue(slot, new DelayedSender((name, reliable, bytes) =>
                {
                    byte[] instead = filter(name, bytes);
                    if (instead == null) return;
                    real.Send(name, reliable, instead, 0d);
                    real.Pump(0d);
                }, 0d, 0d, 0d, 1));
            }
            RaceClient client = MakeClient(port, ticks, live, lossRate: clientLoss, showRemote: showRemote);
            made(server, client);
            yield return Until(() => (client.Connected && client.Predictor != null) || client.LeftRace, 10f);
            Assert.That(client.Connected || client.LeftRace, Is.True, "Premise: the client is connected.");
        }

        // fill, input, longest: the time limits, which are RaceServer.Configure's own when not given. interaction: contact, draft
        // and catch-up, off unless a test is about them: a client predicts its own run alone, so they would show as corrections.
        private RaceServer MakeServer(IReadOnlyList<RaceWorld> worlds, ushort port, double delaySeconds, int checkpointTick, double fill = 120d, double input = 10d, double longest = 900d, string password = null, double readyTimeout = 30d, bool interaction = false, double choose = 60d, double finishLimit = 0d, double results = 0d)
        {
            var host = new GameObject("RaceServer");
            hosts.Add(host);
            RaceServer server = host.AddComponent<RaceServer>();
            foreach (RaceWorld world in worlds) GiveAlpha(world.Game);
            server.Configure(worlds, port, 3, delaySeconds, 0d, 1, 0f, 0d, checkpointTick, fill, input, longest, password: password, gridSeed: 0, readyTimeoutSeconds: readyTimeout, interaction: interaction,
                catalog: Catalog(worlds[0].Game), chooseTimeoutSeconds: choose, finishTimeoutSeconds: finishLimit, resultSeconds: results);
            server.Begin();
            return server;
        }

        // on: the game it plays, `game` when not given.
        private RaceClient MakeClient(ushort port, int ticks, IInputSource live, ChainRushGame on = null, double lossRate = 0d, string password = null, bool neverReady = false, bool showRemote = false, bool byHand = false) =>
            MakeClient(port, ticks, live, new[] { on != null ? on : game }, lossRate, password, neverReady, showRemote, byHand);

        private RaceClient MakeClient(ushort port, int ticks, IInputSource live, IReadOnlyList<ChainRushGame> worlds, double lossRate = 0d, string password = null, bool neverReady = false, bool showRemote = false, bool byHand = false)
        {
            var host = new GameObject("RaceClient");
            hosts.Add(host);
            RaceClient client = host.AddComponent<RaceClient>();
            for (int i = 0; i < worlds.Count; i++) GiveAlpha(worlds[i]);
            if (neverReady) typeof(RaceClient).GetProperty("NeverReady", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(client, true);
            client.Configure(worlds, live, "127.0.0.1", port, 0d, 0d, 2, ticks, showRemote: showRemote, quitWhenDone: false, lossRate: lossRate, password: password);
            client.ChoosesByHand = byHand;
            client.Begin();
            return client;
        }

        private static object SlotOf(RaceServer server, int index) =>
            ((Array)typeof(RaceServer).GetField("slots", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(server)).GetValue(index);

        // The server has that client and has not sent it away; once the client has gone the place is as new, and says neither.
        private static bool IsKept(RaceServer server, int index)
        {
            object slot = SlotOf(server, index);
            return HasClient(server, index) && !(bool)slot.GetType().GetField("SentAway").GetValue(slot);
        }

        private static bool HasClient(RaceServer server, int index)
        {
            object slot = SlotOf(server, index);
            return (bool)slot.GetType().GetField("HasClient").GetValue(slot);
        }

        private static int StateTick(byte[] message) => SimSnapshotCodec.TickOf(RaceWire.DecodeState(message, out _, out _));
        private static int FieldTick(byte[] message) => RaceWire.FieldTickOf(message, out _);

        // Waits until it is so, or that many seconds; the caller asserts which.
        private static IEnumerator Until(Func<bool> done, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        // ---- a broken prediction stays broken -------------------------------------------------------------

        // A state the predictor cannot take (broken bytes, or a race with other laps than this one) is a broken stream, like an
        // end that cannot be taken: the predictor is Faulted with the cause and the tick, and refuses everything after. Bytes
        // that cannot be read leave the game and the counts as they were. Each case starts from its own fresh client.
        [UnityTest, Timeout(120000)]
        public IEnumerator Client_AStateThatCannotBeTaken_LeavesThePredictorFaulted()
        {
            yield return Load();
            const int ticks = 60;
            InputLog log = RecordBot(ticks);
            byte[][] truth = RunTruth(log, ticks);

            foreach ((int stateTick, bool broken, string why) in new[]
            {
                (15, true, "A state cut short, for a tick the client has run."),
                (40, true, "A state cut short, for a tick the client has not reached."),
                (15, false, "A state of a race with one more lap."),
                (40, false, "A state of a race with one more lap, for a tick the client has not reached."),
            })
            {
                byte[] state = broken ? CutShort(truth[stateTick]) : WithOneMoreLap(truth[stateTick]);
                ClientPredictor refused = PredictorAt20(log, truth);
                byte[] stateBefore = SimSnapshotCodec.Encode(game.CaptureSnapshot());
                Assert.That(() => refused.OnServerState(state), Throws.Exception, why);
                Assert.That(game.Tick, Is.EqualTo(20), why);
                if (broken)
                {
                    Assert.That(SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureSnapshot()), stateBefore), Is.True, $"{why} Bytes that cannot be read must leave the game's state as it was.");
                    Assert.That((refused.StatesCompared, refused.LastComparedTick, refused.Corrections, refused.Resyncs), Is.EqualTo((10, 9, 0, 0)), $"{why} Nothing is counted.");
                }
                Assert.That(refused.Faulted, Is.True, $"{why} It must leave the predictor faulted.");
                string firstCause = refused.FaultReason;
                Assert.That(firstCause, Does.Contain($"tick {stateTick}"), $"{why} The fault keeps its cause and tick.");
                int compared = refused.StatesCompared, newest = refused.LastComparedTick;
                var refusedConsume = Assert.Throws<InvalidOperationException>(() => refused.Consume(), $"{why} A faulted predictor gives no controls.");
                Assert.That(refusedConsume.Message, Does.Contain(firstCause), $"{why} The refusal carries the cause.");
                Assert.Throws<InvalidOperationException>(() => refused.OnServerState(truth[10]), $"{why} A faulted predictor compares no more states, not even one in order.");
                Assert.Throws<InvalidOperationException>(() => refused.OnServerEnd(truth[11], RaceWire.EndReason.Failed), $"{why} A faulted predictor takes no end.");
                Assert.That(refused.FaultReason, Is.EqualTo(firstCause), $"{why} Later refusals keep the first cause.");
                Assert.That((refused.StatesCompared, refused.LastComparedTick), Is.EqualTo((compared, newest)), $"{why} Nothing after the fault was compared.");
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

        // The same, with every input but those of the ticks `missed` says arriving in time, and those never.
        private byte[][] RunServer(InputLog log, int ticks, Predicate<int> missed, out ServerInputBuffer buffer)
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
                if (!missed(t)) buffer.Receive(t, log[t - 1]);
                game.StepTick(buffer);
            }
            Assert.That(states.Count, Is.EqualTo(ticks + 1));
            // The client's run comes next on the same game; the buffer must not hear its ticks.
            buffer.Detach();
            activeBuffer = null;
            return states.ToArray();
        }

        // The state a run on `log` is left in when it fails on tick `tick`. No circuit run fails by itself (a fall puts the
        // runner back on the track), so it is told to.
        private byte[] FailedStateAt(InputLog log, int tick)
        {
            activePredictor?.Detach();
            activePredictor = null;
            RunTruth(log, tick);
            game.FailRun();
            return SimSnapshotCodec.Encode(game.CaptureEndedSnapshot());
        }

        private static byte[] CutShort(byte[] state)
        {
            var cut = new byte[state.Length - 1];
            Array.Copy(state, cut, cut.Length);
            return cut;
        }

        // The state as a race with one more lap would have it: well made, but not one of this race.
        private static byte[] WithOneMoreLap(byte[] state)
        {
            SimSnapshot s = SimSnapshotCodec.Decode(state);
            CircuitRace.Snapshot circuitState = s.Circuit;
            circuitState.Laps.LapEndTicks = new int[circuitState.Laps.LapEndTicks.Length + 1];
            return SimSnapshotCodec.Encode(new SimSnapshot(s.Tick, s.Racer, s.Position, circuitState));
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
            bool taken = RaceWire.TryDecodeInputs(bytes, length, new TickInput[RaceWire.MaxInputs], out _, out int newest, out int count, out string problem);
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
            BitConverter.GetBytes(newestTick).CopyTo(changed, 4);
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
        // The farthest a missed tick may be before the finish in FindClientOnlyFinish(missFirst): the client's predictor keeps
        // ClientPredictor.Window ticks, and the test delivers the state for the missed tick after the client has run past
        // the finish (a latency a little over this).
        private const int MaxMissLead = 250;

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

        // Whether a chain press in `state` fires the slingshot: a whole slot, no slingshot running, and not swinging (a
        // slingshot on a swing speeds the swing up instead, 2026-10-19 "C").
        private static bool SlingReady(byte[] state)
        {
            RacerState.Snapshot racer = SimSnapshotCodec.Decode(state).Racer;
            return racer.SlingTicks == 0 && racer.Gauge >= 1f && racer.SwingTicks == 0;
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

        // A finish only the client sees. The client pressed the chain action on F and the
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
            buffer.RunEnded += (state, reason) =>
            {
                ends++;
                raised = new ServerEnd { Tick = SimSnapshotCodec.TickOf(state), Reason = reason, State = state };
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

        // The client's run with the server's states arriving `latency` ticks late, and the server's end as late, a tick after the
        // state for the tick before it. Steps until the end has been taken; once the client's own run has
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
        // `onState`, if given, is called after each server state has been taken, with its tick. The states for ticks from
        // `lostFrom` on never arrive.
        private bool StepClientToEnd(ClientPredictor predictor, byte[][] server, ServerEnd end, int latency, Action<int> onState, int lostFrom = int.MaxValue)
        {
            bool corrected = false;
            for (int step = 1; !predictor.ServerEnded; step++)
            {
                Assert.That(step, Is.LessThanOrEqualTo(end.Tick + latency), "The end should have been delivered by now.");
                game.StepTick(predictor);
                int arrived = step - latency;
                if (arrived >= 0 && arrived < end.Tick)
                {
                    if (arrived >= lostFrom) continue;
                    predictor.OnServerState(server[arrived]);
                    onState?.Invoke(arrived);
                }
                else if (arrived == end.Tick) corrected = predictor.OnServerEnd(end.State, end.Reason);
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

        private static byte[] SnapshotAt(int tick) => SimSnapshotCodec.Encode(new SimSnapshot(tick, new RacerState().Capture(), new Vector3(tick, 0f, 0f), default));

        // The managed memory that running it takes, in bytes. The counter is the whole process's: other threads can only add.
        private static long AllocatedBy(Action run)
        {
            using ProfilerRecorder counter = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            Assert.That(counter.Valid, Is.True, "Premise: Unity has the counter.");
            long before = counter.CurrentValue;
            run();
            return counter.CurrentValue - before;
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
