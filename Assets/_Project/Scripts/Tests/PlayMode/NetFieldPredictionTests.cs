using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Audio;
using ProtoHarness.ChainRush.Bots;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.Net.Client;
using ProtoHarness.Net.Protocol;
using ProtoHarness.Net.Server;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace ProtoHarness.Tests.PlayMode
{
    // M7 stage 4-a: the whole field predicted, put back and run again (FieldPredictor), without a network. Four worlds play
    // the server's race first, through its own input buffers and message format, and keep every tick's message; then the same
    // worlds are a client's, which gets those messages late, changed or not at all. The server's messages are the truth: a
    // tick is right when all four racers' states are the ones in it, bit for bit.
    [Category("Net")]
    public sealed class NetFieldPredictionTests
    {
        private const int Count = 4;
        private const int Limit = 6000;
        // Every input up to this many ticks ahead fits in the message, so a client no further ahead has nothing to guess.
        private const int Known = RaceWire.MaxEarly;

        private RaceWorld[] worlds;
        private ChainRushGame[] games;
        private int stateBytes;
        private float scale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            scale = Time.timeScale;
            Time.timeScale = 0f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = scale;
            RaceLaunch.Clear();
            yield return null;
            TestLogs.AssertNoUnexpected();
        }

        private IEnumerator Load(string track)
        {
            RaceField field = null;
            yield return RaceBotTests.LoadRace(track, BotDifficulty.Hard, true, 1, (player, f) =>
            {
                field = f;
                worlds = new[] { player, f.Opponents[0], f.Opponents[1], f.Opponents[2] };
            });
            Assert.That(field.RacerCount, Is.EqualTo(Count));
            games = Array.ConvertAll(worlds, w => w.Game);
            foreach (ChainRushGame game in games) game.SelfStepping = false;
        }

        // A hard bot, writing down the controls it gives. One it loses never reaches its server, which then runs the tick on what
        // was held; the bot sees where that leads and drives on from there. A falling one only steers from tick `fallFrom` on, so it runs into a gap, until it has been put back once.
        private sealed class Driver : IInputSource
        {
            private readonly RaceBot bot;
            private readonly ChainRushGame game;
            private readonly InputLog log;
            private readonly int fallFrom;
            private readonly Func<int, bool> lost;
            private TickInput last;
            private bool fell;

            public Driver(RaceWorld world, InputLog log, int fallFrom, Func<int, bool> lost)
            {
                bot = new RaceBot(world.Game, world.Player, world.Grapple, world.Circuit, BotTuning.Hard);
                game = world.Game;
                this.log = log;
                this.fallFrom = fallFrom;
                this.lost = lost;
            }

            public void Poll() { }
            public void Clear() => bot.Clear();

            public TickInput Consume()
            {
                TickInput next = bot.Consume();
                if (game.Tick >= fallFrom && !fell)
                {
                    fell = game.Player.IsRespawning;
                    if (!fell) next = new TickInput(next.Steer, false, false);
                }
                log.Add(next);
                last = lost(game.Tick) ? ServerInputBuffer.HeldOnly(last) : next;
                return last;
            }
        }

        // The server's race: a message for each tick from 0 to Last, and what was seen on the way.
        private sealed class Race
        {
            public InputLog[] Logs;
            public readonly List<byte[]> Messages = new List<byte[]>();
            public readonly List<RaceFieldCore.Contacts[]> Contacts = new List<RaceFieldCore.Contacts[]>();
            public int LeaveTick = -1, Leaver = -1, Missed;
            public bool Touched, SwingBroken, Respawned, Pulled;
            public int Last => Messages.Count - 1;
        }

        // Records four bots, then runs their inputs through the server's buffers. fall: racer 3 falls once. leave: whoever leads
        // at that tick is gone before the next. lead: how many ticks ahead of the server each input arrives (many: all of them
        // early). lose: every so many ticks one racer's input never comes.
        private IEnumerator Serve(Race race, bool fall = false, int leave = -1, int lead = 32, int lose = 0)
        {
            var core = new RaceFieldCore(games);
            race.Logs = new InputLog[Count];
            for (int i = 0; i < Count; i++)
            {
                int racer = i;
                race.Logs[i] = new InputLog();
                games[i].SetInputSource(new Driver(worlds[i], race.Logs[i], fall && i == Count - 1 ? 0 : int.MaxValue,
                    tick => Lost(racer, tick, lose)));
                games[i].StartRun();
            }
            for (int tick = 1; Running() > 0; tick++)
            {
                Assert.That(tick, Is.LessThan(Limit), "precondition: the bots' race ends.");
                if (tick == leave)
                {
                    for (int i = race.Leaver = 0; i < Count; i++)
                        if (games[i].Circuit.Laps.Progress > games[race.Leaver].Circuit.Laps.Progress) race.Leaver = i;
                    race.LeaveTick = tick;
                    Leave(core, race.Leaver);
                }
                core.StepTick();
                for (int i = 0; i < Count; i++) if (games[i].Tick == tick) core.UpdateProgress(i);
                if (tick % 200 == 0) yield return null;
            }
            stateBytes = Capture(games[race.Leaver == 0 ? 1 : 0]).Length;

            core.Reset();
            var buffers = new ServerInputBuffer[Count];
            var given = new int[Count];
            for (int i = 0; i < Count; i++)
            {
                buffers[i] = new ServerInputBuffer(games[i]);
                games[i].SetInputSource(buffers[i]);
                games[i].StartRun();
            }
            try
            {
                Give(0);
                race.Messages.Add(Message(race, core, buffers, 0));
                for (int tick = 1; Running() > 0; tick++)
                {
                    Assert.That(tick, Is.LessThan(Limit), "precondition: the server's race ends.");
                    if (tick == leave) Leave(core, race.Leaver);
                    Give(tick);
                    core.StepTick();
                    for (int i = 0; i < Count; i++)
                    {
                        if (games[i].Tick != tick) continue;
                        core.UpdateProgress(i);
                        race.Respawned |= worlds[i].Player.IsRespawning;
                    }
                    race.Messages.Add(Message(race, core, buffers, tick));
                    if (tick % 200 == 0) yield return null;
                }
                foreach (ServerInputBuffer buffer in buffers) race.Missed += buffer.Missed;
            }
            finally
            {
                foreach (ServerInputBuffer buffer in buffers) buffer.Detach();
            }

            // What has arrived when the server is about to run `tick`.
            void Give(int tick)
            {
                for (int i = 0; i < Count; i++)
                    for (; given[i] < tick + lead - 1; given[i]++)
                    {
                        int at = given[i] + 1;
                        if (Lost(i, at, lose) || (i == race.Leaver && tick >= race.LeaveTick)) continue;
                        buffers[i].Receive(at, at <= race.Logs[i].Count ? race.Logs[i][at - 1] : default);
                    }
            }
        }

        // As RaceServer.LeaveRace does it, between two ticks.
        private void Leave(RaceFieldCore core, int racer)
        {
            core.Exclude(racer);
            games[racer].ReturnToStart();
        }

        private static bool Lost(int racer, int tick, int every) => every > 0 && tick % every == 0 && tick / every % Count == racer;

        private int Running()
        {
            int running = 0;
            foreach (ChainRushGame game in games) if (game.IsRunning) running++;
            return running;
        }

        private byte[] Message(Race race, RaceFieldCore core, ServerInputBuffer[] buffers, int tick)
        {
            var racers = new RaceWire.FieldRacer[Count];
            var contacts = new RaceFieldCore.Contacts[Count];
            for (int i = 0; i < Count; i++)
            {
                ChainRushGame game = games[i];
                var racer = racers[i] = new RaceWire.FieldRacer { Status = i == race.Leaver && tick >= race.LeaveTick ? RaceWire.FieldStatus.Left : StatusOf(game) };
                contacts[i] = core.CaptureContacts(i);
                race.Touched |= contacts[i].Touching;
                race.SwingBroken |= contacts[i].SwingBreaks > 0;
                race.Pulled |= worlds[i].Player.AppliedCatchupShare > 0f;
                if (racer.Status == RaceWire.FieldStatus.Left) continue;
                racer.State = Capture(game);
                racer.Used = buffers[i].LastInput;
                racer.Known = buffers[i].CopyUpcoming(racer.Early);
            }
            race.Contacts.Add(contacts);
            return RaceWire.EncodeField(1, tick, 3, racers);
        }

        private static RaceWire.FieldStatus StatusOf(ChainRushGame game) =>
            game.IsRunning ? RaceWire.FieldStatus.Running : game.HasFinished ? RaceWire.FieldStatus.Finished : RaceWire.FieldStatus.Failed;

        private static byte[] Capture(ChainRushGame game) =>
            SimSnapshotCodec.Encode(game.IsRunning ? game.CaptureSnapshot() : game.CaptureEndedSnapshot());

        private RaceWire.FieldRacer[] Read(byte[] message)
        {
            var racers = new RaceWire.FieldRacer[Count];
            for (int i = 0; i < Count; i++) racers[i] = new RaceWire.FieldRacer { State = new byte[stateBytes] };
            RaceWire.DecodeField(message, racers, out _, out _, out _);
            return racers;
        }

        // The racers whose worlds are not the server's at `tick`, as a text; empty when the field is.
        private string Differences(Race race, int tick)
        {
            string found = "";
            RaceWire.FieldRacer[] truth = Read(race.Messages[tick]);
            for (int i = 0; i < Count; i++)
            {
                if (truth[i].Status == RaceWire.FieldStatus.Left)
                {
                    if (games[i].IsRunning) found += $" {i}: still runs;";
                    continue;
                }
                if (StatusOf(games[i]) != truth[i].Status) found += $" {i}: {StatusOf(games[i])}, not {truth[i].Status};";
                else if (!SimSnapshotCodec.SameState(Capture(games[i]), truth[i].State)) found += $" {i}: another state;";
            }
            return found;
        }

        // This client's controls for the tick the field runs next, whatever ticks a resynchronization skipped.
        private sealed class Controls : IInputSource
        {
            private readonly InputLog log;
            public FieldPredictor Field;

            public Controls(InputLog log) => this.log = log;
            public void Poll() { }
            public void Clear() { }
            public TickInput Consume() => Field.Tick < log.Count ? log[Field.Tick] : default;
        }

        private FieldPredictor Client(Race race, int you, int running = (1 << Count) - 1)
        {
            var controls = new Controls(race.Logs[you]);
            var field = new FieldPredictor(games, you, controls);
            controls.Field = field;
            field.Start(1, running);
            return field;
        }

        // The message of a tick with one racer moved aside: whoever takes it is on a wrong run.
        private byte[] Wrong(Race race, int tick)
        {
            RaceWire.FieldRacer[] racers = Read(race.Messages[tick]);
            int moved = -1;
            for (int k = 0; k < Count && moved < 0; k++)
                if (racers[(tick / 2 + k) % Count].Status == RaceWire.FieldStatus.Running) moved = (tick / 2 + k) % Count;
            if (moved < 0) return race.Messages[tick];
            SimSnapshot state = SimSnapshotCodec.Decode(racers[moved].State);
            racers[moved].State = SimSnapshotCodec.Encode(new SimSnapshot(state.Tick, state.Racer, state.Position + new Vector3(0.05f, 0f, 0f), state.Circuit));
            return RaceWire.EncodeField(1, tick, 3, racers);
        }

        // Every second message is wrong, so each true one after it finds the client on another run and takes all four worlds
        // back; the ticks run again must then be the server's own. Twice, so that every tick is gone back to.
        private IEnumerator RewindToEveryTick(Race race)
        {
            for (int turn = 0; turn < 2; turn++)
            {
                int you = turn == 0 ? 0 : Count - 1;
                if (you == race.Leaver) you = 1;
                FieldPredictor field = Client(race, you);
                int rewinds = 0, trueOnes = 0;
                for (int tick = 0; tick <= race.Last; tick++)
                {
                    while (field.Tick < tick + Known && !field.Over) field.Step();
                    bool wrong = tick % 2 == turn && tick < race.Last;
                    int before = field.Corrections;
                    field.Receive(wrong ? Wrong(race, tick) : race.Messages[tick]);
                    field.Apply();
                    if (wrong) continue;
                    trueOnes++;
                    if (field.Corrections > before) rewinds++;
                    // A racer that leaves is not known to be gone before a message from that tick on says so.
                    bool untold = tick < race.LeaveTick && field.Tick >= race.LeaveTick;
                    if (!untold)
                    {
                        // Past the last tick everyone stands as it left them.
                        string differences = Differences(race, Math.Min(field.Tick, race.Last));
                        if (differences != "") Assert.Fail($"turn {turn}, back to tick {tick}, now {field.Tick}:{differences}");
                    }
                    if (tick % 200 < 2) yield return null;
                }
                Assert.That(field.Faulted, Is.False, field.FaultReason);
                Assert.That(field.Over, Is.True);
                Assert.That(rewinds, Is.GreaterThan(trueOnes * 9 / 10), "precondition: nearly every true message took the field back.");
                Assert.That(field.LongestReplay, Is.EqualTo(Known));
                Assert.That(field.KnownInputCorrections, Is.EqualTo(field.Corrections), "a message came for every tick, so no input was guessed.");
                Debug.Log($"FIELD turn {turn}: {rewinds} rewinds for {trueOnes} true messages");
                yield return null;
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Field_PutBackToEveryTick_RunsTheServersRaceAgainBitForBit([Values("Stadium", "SummitDrop")] string track)
        {
            yield return Load(track);
            var race = new Race();
            yield return Serve(race);
            Assert.That(race.Missed, Is.Zero);
            Assert.That(race.Touched, Is.True, "precondition: racers touch.");
            Assert.That(race.SwingBroken, Is.True, "precondition: a contact breaks a swing.");
            Assert.That(race.Pulled, Is.True, "precondition: somebody is pulled along.");
            yield return RewindToEveryTick(race);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Field_PutBackAroundAFallAndTheRespawn_RunsTheServersRaceAgainBitForBit()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race, fall: true);
            Assert.That(race.Respawned, Is.True, "precondition: a racer falls and is put back.");
            yield return RewindToEveryTick(race);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Field_WhenTheLeaderLeaves_ItIsOutOfTheOthersRaceFromThatTick()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race, leave: 900);
            Assert.That(race.Leaver, Is.GreaterThanOrEqualTo(0));
            yield return RewindToEveryTick(race);
            FieldPredictor field = Client(race, (race.Leaver + 1) % Count);
            field.SetResyncLead(8);
            field.Receive(race.Messages[race.LeaveTick - 5]);
            field.Apply();
            Assert.That(field.Tick, Is.EqualTo(race.LeaveTick + 3));
            Assert.That(games[race.Leaver].IsRunning, Is.True, "nobody has said so yet.");
            field.Receive(race.Messages[race.LeaveTick]);
            Assert.That(field.Apply(), Is.True);
            Assert.That(field.Confirmed(race.Leaver), Is.EqualTo(RaceWire.FieldStatus.Left));
            Assert.That(Differences(race, field.Tick), Is.Empty);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Field_WithEveryInputKnown_IsNeverCorrected_AndCountsTheServersContacts()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race);
            FieldPredictor field = Client(race, 1);
            field.Receive(race.Messages[0]);
            field.Apply();
            var sent = new List<int>();
            field.InputConsumed += (tick, _) => sent.Add(tick);
            for (int tick = 1; tick <= race.Last; tick++)
            {
                while (field.Tick < tick + Known - 1 && !field.Over) field.Step();
                field.Receive(race.Messages[tick]);
                Assert.That(field.Apply(), Is.False, $"tick {tick}");
                if (field.Tick <= race.Last)
                    for (int i = 0; i < Count; i++)
                        if (field.Core.ContactSequence(i) != race.Contacts[field.Tick][i].Sequence) Assert.Fail($"racer {i}'s contacts at tick {field.Tick}");
                if (tick % 200 == 0) yield return null;
            }
            Assert.That(field.Corrections + field.GuessCorrections + field.Resyncs, Is.Zero);
            Assert.That((field.StatesCompared, field.KnownInputComparisons), Is.EqualTo((race.Last + 1, race.Last + 1)));
            Assert.That(field.Over, Is.True);
            Assert.That(sent.Count, Is.EqualTo(field.Tick));
            for (int i = 0; i < sent.Count; i++) Assert.That(sent[i], Is.EqualTo(i + 1), "each tick's controls go out once, in order.");
        }

        // A correction after a wrong guess is told from one that no guess explains, to the very tick the inputs were known to.
        [UnityTest, Timeout(600000)]
        public IEnumerator Field_CorrectedOnInputsItKnew_IsCountedApartFromAWrongGuess()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race);
            FieldPredictor field = Client(race, 0);
            // The first field comes late, as after a long frame at the start: the others' first inputs were guessed.
            const int first = 30;
            Take(race.Messages[first], first);
            Assert.That((field.Corrections, field.KnownInputCorrections, field.OwnCorrections, field.FirstMismatchTick), Is.EqualTo((1, 0, 0, first)), "guessed from the start");
            // Now they are known, and a state that differs all the same is no guess's fault; nor is the way back from it.
            Take(Wrong(race, first + 1), first + 1);
            Assert.That((field.Corrections, field.KnownInputCorrections), Is.EqualTo((2, 1)), "a wrong state on known inputs");
            Take(race.Messages[first + 2], first + 2);
            Assert.That((field.Corrections, field.KnownInputCorrections), Is.EqualTo((3, 2)), "the true state after it");
            // The last tick whose input that message told of, and then the first one after what the next message told of.
            int last = first + 2 + Known, after = last + Known + 1;
            AllTold(first + 2);
            AllTold(last);
            Take(Wrong(race, last), last);
            Assert.That((field.Corrections, field.KnownInputCorrections), Is.EqualTo((4, 3)), "the last known tick");
            Take(race.Messages[after], after);
            Assert.That((field.Corrections, field.KnownInputCorrections), Is.EqualTo((5, 3)), "one tick past the known ones");
            Assert.That((field.StatesCompared, field.KnownInputComparisons), Is.EqualTo((5, 3)), "the first and the last field came on guesses.");
            Assert.That((field.Resyncs, field.Faulted), Is.EqualTo((0, false)), field.FaultReason);

            void Take(byte[] message, int tick)
            {
                while (field.Tick < tick + 2) field.Step();
                field.Receive(message);
                field.Apply();
            }

            void AllTold(int tick)
            {
                foreach (RaceWire.FieldRacer racer in Read(race.Messages[tick]))
                    Assert.That((racer.Status, racer.Known), Is.EqualTo((RaceWire.FieldStatus.Running, Known)), $"precondition: tick {tick} tells of {Known} ticks ahead.");
            }
        }

        // Every second message tells of another input for the last tick run and the next one takes it back, so the field goes back
        // every time, over ticks it had right:
        // the contacts on the way are counted once, not once for each time they are run.
        [UnityTest, Timeout(600000)]
        public IEnumerator Field_PutBackOverItsContacts_CountsEachOnce()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race);
            Assert.That(race.Touched && race.SwingBroken, Is.True, "precondition: contacts, one of them in a swing.");
            FieldPredictor field = Client(race, 0);
            int counted = 0, last = race.Last - Known - 1;
            for (int tick = 0; tick < last; tick += 2)
            {
                while (field.Tick < tick + Known) field.Step();
                RaceWire.FieldRacer[] racers = Read(race.Messages[tick]);
                RaceWire.FieldRacer other = racers[1 + tick / 2 % (Count - 1)];
                if (other.Known == Known)
                {
                    TickInput input = other.Early[Known - 1];
                    other.Early[Known - 1] = new TickInput(tick % 4 == 0 ? 0.5f : -0.5f, input.PrimaryPressed, input.ReleasePressed, input.SwingHeld,
                        input.ChainActionPressed, input.SwingPressed, input.Coasting, input.Reversing);
                }
                field.Receive(RaceWire.EncodeField(1, tick, 3, racers));
                field.Apply();
                field.Receive(race.Messages[tick + 1]);
                field.Apply();
                for (int i = 0; i < Count; i++)
                {
                    RaceFieldCore.Contacts here = field.Core.CaptureContacts(i), server = race.Contacts[field.Tick][i];
                    if (here.Sequence != server.Sequence || here.SwingBreaks != server.SwingBreaks || here.Touching != server.Touching)
                        Assert.Fail($"racer {i} at tick {field.Tick}: {here.Sequence} contacts, {here.SwingBreaks} in a swing; the server {server.Sequence}, {server.SwingBreaks}");
                }
                if (field.Core.ContactSequence(0) > 0) counted++;
                if (tick % 200 == 0) yield return null;
            }
            Assert.That(field.Corrections, Is.Zero, "the states themselves were always right.");
            Assert.That(field.GuessCorrections, Is.GreaterThan(last * 9 / 10), "precondition: it went back at nearly every message.");
            Assert.That(counted, Is.Positive);
        }

        // What cannot be repaired stops the prediction for good, and says why.
        [UnityTest, Timeout(600000)]
        public IEnumerator Field_WithoutTheServerOrOnABadMessageOrARestart_BreaksAndSaysWhy()
        {
            yield return Load("Stadium");
            stateBytes = 0;
            var race = new Race { Logs = new[] { new InputLog(), new InputLog(), new InputLog(), new InputLog() } };
            Assert.Throws<ArgumentOutOfRangeException>(() => new FieldPredictor(games, Count, new Controls(race.Logs[0])));
            Assert.Throws<ArgumentNullException>(() => new FieldPredictor(games, 0, null));
            Assert.Throws<ArgumentException>(() => Client(race, 0, 0b1110), "this client's own racer has to run.");
            Assert.Throws<ArgumentException>(() => Client(race, 0, 0b11111));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FieldPredictor(games, 0, new Controls(race.Logs[0])).Start(0, 1));
            Assert.Throws<InvalidOperationException>(() => new FieldPredictor(games, 0, new Controls(race.Logs[0])).Step());
            Assert.Throws<InvalidOperationException>(() => new FieldPredictor(games, 0, new Controls(race.Logs[0])).Poll());

            FieldPredictor field = Client(race, 0, 0b0101);
            Assert.That(games[1].IsRunning || games[3].IsRunning, Is.False, "who was not started is out.");
            Assert.That(field.Confirmed(1), Is.EqualTo(RaceWire.FieldStatus.Left));
            for (int i = 1; i < ClientPredictor.Window; i++) field.Step();
            Assert.That(field.Faulted, Is.False);
            Assert.Throws<InvalidOperationException>(field.Step);
            Assert.That(field.FaultReason, Does.Contain("without a server field"));
            string first = field.FaultReason;
            field.Break("a later cause");
            Assert.That(field.FaultReason, Is.EqualTo(first));
            Assert.Throws<InvalidOperationException>(() => field.Apply());

            field = Client(race, 0);
            for (int i = 0; i < 5; i++) field.Step();
            Assert.Throws<System.IO.InvalidDataException>(() => field.Receive(new byte[] { 1, 0, 0, 0, 3, 0, 0, 0, 2, 9 }));
            Assert.That(field.Faulted, Is.True);
            Assert.That(field.Tick, Is.EqualTo(5), "a message that cannot be read moves nobody.");
            Assert.That(field.AckedTick, Is.EqualTo(-1));

            field = Client(race, 0);
            field.Step();
            games[2].StartRun();
            Assert.That(field.FaultReason, Does.Contain("restart"));
        }

        // The message of a tick with one racer's state changed.
        private byte[] Changed(Race race, int tick, int racer, Func<SimSnapshot, SimSnapshot> change, RaceWire.FieldStatus status = RaceWire.FieldStatus.Running)
        {
            RaceWire.FieldRacer[] racers = Read(race.Messages[tick]);
            racers[racer].Status = status;
            racers[racer].State = SimSnapshotCodec.Encode(change(SimSnapshotCodec.Decode(racers[racer].State)));
            return RaceWire.EncodeField(1, tick, 3, racers);
        }

        private delegate void LapChange(ref LapCounter.Snapshot laps);

        private static Func<SimSnapshot, SimSnapshot> Laps(LapChange change) => state =>
        {
            CircuitRace.Snapshot circuit = state.Circuit;
            change(ref circuit.Laps);
            return new SimSnapshot(state.Tick, state.Racer, state.Position, circuit);
        };

        // A state of the right length that no race can be in: refused with every world still where it was, though the racers
        // before it were fine.
        [UnityTest, Timeout(600000)]
        public IEnumerator Field_OnAStateNoRaceCanBeIn_BreaksBeforeAnyWorldIsMoved()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race);
            LapCounter course = games[0].Circuit.Laps;
            int laps = course.LapCount, checkpoints = course.CheckpointCount;
            var bad = new (string what, Func<SimSnapshot, SimSnapshot> change, RaceWire.FieldStatus status)[]
            {
                ("a checkpoint below 0", Laps((ref LapCounter.Snapshot l) => l.NextCheckpoint = -1), RaceWire.FieldStatus.Running),
                ("a checkpoint too many", Laps((ref LapCounter.Snapshot l) => l.NextCheckpoint = checkpoints + 1), RaceWire.FieldStatus.Running),
                ("a lap below 0", Laps((ref LapCounter.Snapshot l) => l.Completed = -1), RaceWire.FieldStatus.Running),
                ("all laps and still running", Laps((ref LapCounter.Snapshot l) => l.Completed = laps), RaceWire.FieldStatus.Running),
                ("finished without the laps", state => state, RaceWire.FieldStatus.Finished),
                ("laps not begun", Laps((ref LapCounter.Snapshot l) => l.Started = false), RaceWire.FieldStatus.Running),
                ("a distance that is none", Laps((ref LapCounter.Snapshot l) => l.Progress = double.NaN), RaceWire.FieldStatus.Running),
                ("the arrays of another course", Laps((ref LapCounter.Snapshot l) => (l.LapEndTicks, l.CheckpointTicks) = (l.CheckpointTicks, l.LapEndTicks)), RaceWire.FieldStatus.Running),
                ("a place that is none", state => new SimSnapshot(state.Tick, state.Racer, new Vector3(float.PositiveInfinity, 0f, 0f), state.Circuit), RaceWire.FieldStatus.Running),
            };
            foreach ((string what, Func<SimSnapshot, SimSnapshot> change, RaceWire.FieldStatus status) in bad)
                foreach (int tick in new[] { 3, 40 })
                {
                    FieldPredictor field = Client(race, 0);
                    while (field.Tick < 5) field.Step();
                    byte[][] before = Array.ConvertAll(games, Capture);
                    field.Receive(Changed(race, tick, Count - 1, change, status));
                    Assert.Throws<System.IO.InvalidDataException>(() => field.Apply(), $"{what}, tick {tick}");
                    Assert.That(field.Faulted, Is.True);
                    Assert.That((field.Tick, field.AckedTick), Is.EqualTo((5, -1)), what);
                    for (int i = 0; i < Count; i++) Assert.That(Capture(games[i]), Is.EqualTo(before[i]), $"{what}: racer {i}");
                }
        }

        // An earlier round's message, however high its tick, does not count, and the caller may use its array again at once.
        [UnityTest, Timeout(600000)]
        public IEnumerator Field_KeepsTheNewestMessageOfItsRound_WhateverBecomesOfTheArray()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race);
            byte[] old = RaceWire.EncodeField(2, 500, 3, Read(race.Messages[500]));
            foreach (bool oldFirst in new[] { true, false })
            {
                FieldPredictor field = Client(race, 0);
                if (oldFirst) field.Receive(old);
                field.Receive(race.Messages[100]);
                if (!oldFirst) field.Receive(old);
                Assert.That(field.StatesIgnored, Is.EqualTo(1));
                Assert.That(field.Apply(), Is.True);
                Assert.That(field.AckedTick, Is.EqualTo(100));
                Assert.That(field.Tick, Is.EqualTo(100 + ClientPredictor.DefaultLead), "behind from the start: ahead by the default.");
            }

            var shared = (byte[])race.Messages[100].Clone();
            Assert.That(race.Messages[99].Length, Is.EqualTo(shared.Length));
            var controls = new Controls(race.Logs[0]);
            var limited = new FieldPredictor(games, 0, controls, catchUpLimit: 103);
            controls.Field = limited;
            limited.Start(1, (1 << Count) - 1);
            limited.Receive(shared);
            race.Messages[99].CopyTo(shared, 0);
            limited.Receive(shared);
            limited.Apply();
            Assert.That(limited.AckedTick, Is.EqualTo(100));
            Assert.That(limited.Tick, Is.EqualTo(103), "no live tick past the limit.");
            Assert.That(Differences(race, 103), Is.Empty);
        }

        // Controls that change only when they are read, as a keyboard's do.
        private sealed class Pad : IInputSource
        {
            public TickInput Now;
            private TickInput read;
            public void Poll() => read = Now;
            public void Clear() => read = default;
            public TickInput Consume() => read;
        }

        // This client sees its own finish, the server does not: the run goes on there, on the controls given meanwhile.
        [UnityTest, Timeout(600000)]
        public IEnumerator Field_WhenItsOwnRunEndsOnlyHere_StillReadsAndSendsTheControls()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race);
            LapCounter course = games[0].Circuit.Laps;
            int laps = course.LapCount, checkpoints = course.CheckpointCount;
            double length = course.LapLength * laps;
            int from = 1;
            while (SimSnapshotCodec.Decode(Read(race.Messages[from])[0].State).Circuit.Laps.Completed < laps - 1) from++;
            from += 100;
            var pad = new Pad();
            var field = new FieldPredictor(games, 0, pad);
            var sent = new List<TickInput>();
            field.InputConsumed += (_, input) => sent.Add(input);
            field.Start(1, (1 << Count) - 1);
            field.SetResyncLead(1);
            pad.Now = race.Logs[0][from];
            field.Poll();
            field.Receive(Changed(race, from, 0, Laps((ref LapCounter.Snapshot l) =>
            {
                l.Completed = laps - 1;
                l.NextCheckpoint = checkpoints;
                l.Progress = length - 0.001d;
            })));
            field.Apply();
            Assert.That(games[0].HasFinished, Is.True, "precondition: the run ends here.");
            Assert.That(field.Confirmed(0), Is.EqualTo(RaceWire.FieldStatus.Running));
            for (int i = 1; i < 5; i++)
            {
                pad.Now = race.Logs[0][from + i];
                field.Poll();
                field.Step();
            }
            Assert.That(sent.Count, Is.EqualTo(5));
            for (int i = 0; i < 5; i++) Assert.That(sent[i], Is.EqualTo(race.Logs[0][from + i]), $"tick {from + 1 + i}");
            field.Receive(race.Messages[from + 1]);
            Assert.That(field.Apply(), Is.True);
            Assert.That(field.Tick, Is.EqualTo(from + 5));
            Assert.That(Differences(race, from + 5), Is.Empty, "it ran on what was given after the end seen here.");
        }

        // A guess holds what was held and presses nothing again; and one that differs in the sign of a zero is a wrong one.
        [UnityTest, Timeout(600000)]
        public IEnumerator Field_GuessesOnlyWhatWasHeld_AndTellsMinusZeroFromZero()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race);
            RaceFieldCore core = Client(race, 0).Core;
            // A tick on which pressing again would show.
            byte[] onHeld = null;
            int at = 300;
            for (; ; at++)
            {
                Assert.That(at, Is.LessThan(2500), "precondition: a press that changes the next tick when it is pressed again.");
                TickInput used = race.Logs[2][at - 1], held = ServerInputBuffer.HeldOnly(used);
                if (used.Equals(held)) continue;
                PutBack(race, core, at, true);
                StepOn(race, core, at + 1, 2, used);
                byte[] again = Capture(games[2]);
                PutBack(race, core, at, true);
                StepOn(race, core, at + 1, 2, held);
                onHeld = Capture(games[2]);
                if (!SimSnapshotCodec.SameState(again, onHeld)) break;
            }
            RaceWire.FieldRacer[] racers = Read(race.Messages[at]);
            racers[2].Known = 0;
            FieldPredictor field = Client(race, 0);
            field.SetResyncLead(1);
            field.Receive(RaceWire.EncodeField(1, at, 3, racers));
            field.Apply();
            Assert.That(field.Tick, Is.EqualTo(at + 1));
            Assert.That(SimSnapshotCodec.SameState(Capture(games[2]), onHeld), Is.True);

            racers = Read(race.Messages[at]);
            racers[2].Early[2] = new TickInput(0f, false, false);
            field = Client(race, 0);
            field.SetResyncLead(Known);
            field.Receive(RaceWire.EncodeField(1, at, 3, racers));
            field.Apply();
            racers = Read(race.Messages[at + 1]);
            racers[2].Early[1] = new TickInput(-0f, false, false);
            field.Receive(RaceWire.EncodeField(1, at + 1, 3, racers));
            Assert.That(field.Apply(), Is.True);
            Assert.That((field.Corrections, field.GuessCorrections), Is.EqualTo((0, 1)));
        }

        // What running a tick allocates, live and again: this is 50 times a second, and up to a round trip of ticks at once.
        [UnityTest, Timeout(600000)]
        public IEnumerator Field_RunningTicks_AllocatesOnlyTheLapTimesOfEachState()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race);
            FieldPredictor field = Client(race, 0);
            while (field.Tick < 300) field.Step();
            int live = Allocations(() => { for (int i = 0; i < 100; i++) field.Step(); });
            field.Receive(race.Messages[390]);
            int back = Allocations(() => field.Apply());
            Debug.Log($"FIELD allocations live={live}/100 ticks, back={back} for {field.LongestReplay} ticks");
            Assert.That(field.LongestReplay, Is.EqualTo(10));
            Assert.That(live, Is.EqualTo(100 * Count * 2), "LapCounter.Capture's two arrays for each racer.");
            Assert.That(back, Is.LessThan(200), "those for ten ticks, and the server's four states read once.");
        }

        private static int Allocations(Action run)
        {
            Recorder recorder = Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            run();
            recorder.enabled = false;
            recorder.CollectFromAllThreads();
            return recorder.sampleBlockCount;
        }

        // Losses, repeats, late and reordered messages, inputs the server never got, inputs known only a few ticks ahead,
        // and a standstill in every thousand ticks, longer than the client is ahead.
        [UnityTest, Timeout(600000)]
        public IEnumerator Field_OverABadConnection_FollowsTheServerToTheEnd([Values("Stadium", "SummitDrop")] string track)
        {
            yield return Load(track);
            var race = new Race();
            yield return Serve(race, lead: 4, lose: 97);
            Assert.That(race.Missed, Is.Positive, "precondition: the server misses inputs.");
            for (int you = 0; you < Count; you += 3)
            {
                var random = new System.Random(5 + you);
                var due = new List<(int at, int tick)>();
                for (int tick = 0; tick <= race.Last; tick++)
                {
                    // The last one is sent until it arrives.
                    if (tick < race.Last && random.Next(100) < 10) continue;
                    due.Add((tick + 3 + random.Next(4), tick));
                    if (random.Next(100) < 5) due.Add((tick + 4 + random.Next(20), tick));
                }
                due.Sort((a, b) => a.at.CompareTo(b.at));
                FieldPredictor field = Client(race, you);
                field.SetResyncLead(10);
                int sentTick = 0;
                bool inOrder = true;
                field.InputConsumed += (tick, _) =>
                {
                    inOrder &= tick > sentTick;
                    sentTick = tick;
                };
                int next = 0, right = 0;
                // The server's clock. The client owes the ticks up to 7 ahead of it, except while it stands still.
                for (int now = 0; !field.Over; now++)
                {
                    Assert.That(now, Is.LessThan(race.Last + 100), "the end never came.");
                    bool still = now % 1000 > 300 && now % 1000 < 340;
                    if (still) continue;
                    if (now % 1000 != 340) while (field.Tick < now + 7 && !field.Over) field.Step();
                    int newest = field.AckedTick;
                    for (; next < due.Count && due[next].at <= now; next++)
                    {
                        newest = Math.Max(newest, due[next].tick);
                        field.Receive(race.Messages[due[next].tick]);
                    }
                    field.Apply();
                    Assert.That(field.AckedTick, Is.EqualTo(newest));
                    if (field.Tick <= race.Last && Differences(race, field.Tick) == "") right++;
                    if (now % 200 == 0) yield return null;
                }
                Assert.That(field.Faulted, Is.False, field.FaultReason);
                Assert.That(Differences(race, race.Last), Is.Empty, "the race ends as the server's did.");
                Assert.That(inOrder, Is.True, "no tick's controls go out twice, however often it is run.");
                Assert.That(sentTick, Is.InRange(SimSnapshotCodec.TickOf(Read(race.Messages[race.Last])[you].State), field.Tick), "and they go out until the server ends the run.");
                Assert.That(right, Is.Positive, "now and then every guess holds, up to the tick it is at.");
                Assert.That(field.Corrections, Is.Positive);
                Assert.That(field.GuessCorrections, Is.Positive);
                Assert.That(field.StatesIgnored, Is.Positive);
                Assert.That(field.Resyncs, Is.InRange(1, race.Last / 1000 + 1));
                Assert.That(field.LongestReplay, Is.LessThanOrEqualTo(ClientPredictor.MaxLead));
                Debug.Log($"FIELD {track} you={you} corrections={field.Corrections} guesses={field.GuessCorrections} replayed={field.ReplayedTicks} longest={field.LongestReplay} ms={field.ReplayMilliseconds:F1} jolt={field.LargestJolt:F3} resyncs={field.Resyncs} rightNow={right}/{race.Last}");
                yield return null;
            }
        }

        // The checks above can fail: another input for one racer, and distances left out when the worlds are put back.
        [UnityTest, Timeout(600000)]
        public IEnumerator Field_WithAnotherInputOrWithoutTheDistances_LeavesTheServersRace()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race);

            const int From = 500;
            FieldPredictor field = Client(race, 0);
            field.SetResyncLead(1);
            field.Receive(race.Messages[From + 1]);
            field.Apply();
            Assert.That(field.Resyncs, Is.EqualTo(1));
            Assert.That(Differences(race, From + 2), Is.Empty);
            RaceWire.FieldRacer[] racers = Read(race.Messages[From + 1]);
            TickInput input = racers[2].Early[0];
            racers[2].Early[0] = new TickInput(input.Steer > 0f ? -1f : 1f, input.PrimaryPressed, input.ReleasePressed, input.SwingHeld, input.ChainActionPressed, input.SwingPressed, input.Coasting, input.Reversing);
            field = Client(race, 0);
            field.SetResyncLead(1);
            field.Receive(RaceWire.EncodeField(1, From + 1, 3, racers));
            field.Apply();
            Assert.That(field.Tick, Is.EqualTo(From + 2));
            Assert.That(Differences(race, From + 2), Is.EqualTo(" 2: another state;"), "only the racer whose input was another, from the first tick on.");

            // By hand, what the predictor does to go back: without the distances the pull is gone, and with it the server's race.
            RaceFieldCore core = Client(race, 0).Core;
            int at = From;
            do
            {
                Assert.That(++at, Is.LessThan(From + 1000), "precondition: a tick on which the pull changes somebody's state.");
                PutBack(race, core, at, false);
                StepOn(race, core, at + 1);
            }
            while (Differences(race, at + 1) == "");
            PutBack(race, core, at, true);
            StepOn(race, core, at + 1);
            Assert.That(Differences(race, at + 1), Is.Empty);
        }

        private void PutBack(Race race, RaceFieldCore core, int tick, bool distances)
        {
            RaceWire.FieldRacer[] racers = Read(race.Messages[tick]);
            core.Reset();
            for (int i = 0; i < Count; i++)
            {
                Assert.That(racers[i].Status, Is.EqualTo(RaceWire.FieldStatus.Running));
                games[i].RestoreSnapshot(SimSnapshotCodec.Decode(racers[i].State));
                if (distances) core.UpdateProgress(i);
            }
        }

        private void StepOn(Race race, RaceFieldCore core, int tick, int other = -1, TickInput instead = default)
        {
            for (int i = 0; i < Count; i++) games[i].SetInputSource(new One(i == other ? instead : race.Logs[i][tick - 1]));
            core.StepTick();
            for (int i = 0; i < Count; i++) core.UpdateProgress(i);
        }

        // 4-b wiring features on FieldPredictor: rollback suppresses cues on all worlds, raises VisualShifted (snapping on
        // respawn), verifies TryCheckpoint bit-for-bit, accepts reliable OnServerEnd, and collects p99 / no-contact jolt metrics.
        [UnityTest, Timeout(300000)]
        public IEnumerator FieldPredictor_ReplaySuppressesCues_ShiftsVisuals_ChecksCheckpointAndServerEnd()
        {
            yield return Load("Stadium");
            var race = new Race();
            yield return Serve(race);

            FieldPredictor field = Client(race, 0);
            int replayCues = 0;
            int finishCues = 0;
            bool replaying = false;
            foreach (ChainRushGame g in games) g.CuePlayed += _ => { if (replaying) replayCues++; };
            games[0].CuePlayed += cue => { if (cue == RaceCue.Finish) finishCues++; };

            var shifts = new List<(int Racer, Vector3 Delta, bool Snap)>();
            field.VisualShifted += (racer, delta, snap) => shifts.Add((racer, delta, snap));

            // Advance 80 ticks without server messages so opponent guesses diverge, then apply tick 60 to force a rollback.
            for (int t = 1; t <= 80; t++)
            {
                field.Poll();
                field.Step();
            }
            // Before any rollback, tick 5 (unmodified prediction) matches bit-for-bit, and a tampered snapshot mismatches.
            RaceWire.FieldRacer[] at5 = Read(race.Messages[5]);
            Assert.That(field.TryCheckpoint(at5[0].State, out ClientPredictor.HistoryCheck earlyCheck), Is.True);
            Assert.That(earlyCheck, Is.EqualTo(ClientPredictor.HistoryCheck.Match));
            SimSnapshot snap5 = SimSnapshotCodec.Decode(at5[0].State);
            byte[] moved = SimSnapshotCodec.Encode(new SimSnapshot(snap5.Tick, snap5.Racer, snap5.Position + Vector3.right, snap5.Circuit));
            Assert.That(field.TryCheckpoint(moved, out ClientPredictor.HistoryCheck mismatch), Is.True);
            Assert.That(mismatch, Is.EqualTo(ClientPredictor.HistoryCheck.Mismatch));

            field.Receive(race.Messages[60]);
            replaying = true;
            bool rolledBack = field.Apply();
            replaying = false;
            Assert.That(rolledBack, Is.True, "Premise: opponent guesses diverged so tick 60 forces rollback.");
            Assert.That(replayCues, Is.EqualTo(0), "Rollback replay must suppress CuePlayed on every world.");
            Assert.That(shifts.Count, Is.GreaterThan(0), "Rollback must emit VisualShifted for moved worlds.");
            Assert.That(field.RollbackFrameSamples, Is.EqualTo(1));
            Assert.That(field.ReplayP99Milliseconds, Is.GreaterThan(0d));

            // If racer 0's own prediction at tick 60 was overwritten by a correction, TryCheckpoint must report Mismatch
            // rather than comparing the overwritten server state against itself.
            RaceWire.FieldRacer[] at60 = Read(race.Messages[60]);
            Assert.That(field.TryCheckpoint(at60[0].State, out ClientPredictor.HistoryCheck check60), Is.True);
            Assert.That(check60, Is.EqualTo(field.OwnCorrections > 0 ? ClientPredictor.HistoryCheck.Mismatch : ClientPredictor.HistoryCheck.Match));

            // Reliable OnServerEnd marks ServerEnded, snaps racer 0 cleanly, plays RaceCue.Finish once, and ignores older fields.
            RaceWire.FieldRacer[] last = Read(race.Messages[race.Last]);
            Assert.That(last[0].Status, Is.EqualTo(RaceWire.FieldStatus.Finished));
            int beforeEndIgnored = field.StatesIgnored;
            field.OnServerEnd(last[0].State, RaceWire.EndReason.Finished);
            Assert.That((field.ServerEnded, field.EndReason, field.EndTick), Is.EqualTo((true, RaceWire.EndReason.Finished, SimSnapshotCodec.TickOf(last[0].State))));
            Assert.That(games[0].HasFinished, Is.True);
            Assert.That(finishCues, Is.EqualTo(1), "OnServerEnd must play RaceCue.Finish once when not already heard live.");
            field.Receive(race.Messages[61]);
            Assert.That(field.StatesIgnored, Is.EqualTo(beforeEndIgnored + 1), "Fields older than EndTick must be ignored after OnServerEnd.");
        }

        private sealed class One : IInputSource
        {
            private readonly TickInput input;
            public One(TickInput input) => this.input = input;
            public void Poll() { }
            public void Clear() { }
            public TickInput Consume() => input;
        }
    }
}
