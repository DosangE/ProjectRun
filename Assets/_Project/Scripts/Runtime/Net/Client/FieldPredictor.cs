using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Audio;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.Net.Protocol;
using ProtoHarness.Net.Server;
using UnityEngine;

namespace ProtoHarness.Net.Client
{
    // Predicts the whole field: every racer's world runs here through the same RaceFieldCore the server uses, so contact,
    // drafting and catch-up happen at once and not a round trip later (docs/PROPOSAL_M7_MULTIPLAYER.md 8-15). This client's
    // own racer runs on its live controls. Another racer runs on what the server already had for that tick (the message's
    // early inputs) and past that on what it was last holding (ServerInputBuffer.HeldOnly), which is a guess.
    // The server's field for a past tick is held against what was predicted. If any racer's state differs, or a tick already
    // run used another input than is now known, every world goes back to the server's tick and the ticks since are run again.
    // Messages come unreliably: only the newest counts, and a lost one costs nothing. One for a tick this client has not
    // reached means it lost time the server did not: the field goes there and runs live until it is as far ahead as the
    // caller says (a resynchronization). ClientPredictor does the same for one racer alone; the limits are its own.
    // Nothing here knows about the network, and nothing here is drawn: the caller steps it (Step) by its own clock.
    public sealed class FieldPredictor
    {
        private const int Window = ClientPredictor.Window;
        // Ticks before a replay window in which a contact with this racer excludes the frame from the no-contact jolt metric.
        private const int NoContactLookbackTicks = 25;

        // What a world runs its tick on. The field gives every racer its input before the tick; the live source is asked by the
        // field and not by the world, which stops asking when its run ends here (Poll). A Clear the predictor did not cause is a restart, which a network race does not have.
        private sealed class Seat : IInputSource
        {
            private readonly FieldPredictor field;
            public TickInput Value;

            public Seat(FieldPredictor field) => this.field = field;

            public void Poll() { }
            public TickInput Consume() => Value;

            public void Clear()
            {
                if (field.started && !field.placing) field.Break($"the run was restarted after tick {field.Tick}; a network race has no restart.");
            }
        }

        private readonly ChainRushGame[] games;
        private readonly RaceFieldCore core;
        private readonly IInputSource live;
        private readonly int catchUpLimit;
        private readonly Seat[] seats;
        // By racer, then tick % Window: what was predicted, and the input each tick ran on.
        private readonly SimSnapshot[][] states;
        private readonly RaceWire.FieldStatus[][] statuses;
        private readonly RaceFieldCore.Contacts[][] contacts;
        private readonly TickInput[][] used;
        // The tick each slot of those holds, -1 for none.
        private readonly int[] ticks = new int[Window];
        // Whether this client's own prediction at each slot is intact (Match), was overwritten by a correction (Mismatch), or
        // was never predicted live (NoRecord, after a resynchronization).
        private readonly ClientPredictor.HistoryCheck[] ownKinds = new ClientPredictor.HistoryCheck[Window];
        // This racer's own controls, by tick, for the ticks run again.
        private readonly TickInput[] own = new TickInput[Window];
        private readonly int[] ownTicks = new int[Window];
        // The other racers' inputs the server has told of, by tick, up to earlyTo; after that `held`.
        private readonly TickInput[][] early;
        private readonly int[] earlyTo;
        private readonly TickInput[] held;
        // How each racer stood in the newest field taken. One that was over stays so.
        private readonly RaceWire.FieldStatus[] confirmed;
        // The newest field, waiting for Apply or being taken, and the room the next one is read into: a message is the caller's
        // again once Receive returns, and one that cannot be read spoils nothing.
        private RaceWire.FieldRacer[] received, room;
        private readonly SimSnapshot[] decoded;
        private readonly Vector3[] beforePositions;
        private readonly bool[] wasRunning;
        private readonly bool[] wasRespawning;
        private readonly List<double> rollbackFrameMs = new List<double>(256);
        private readonly List<float> noContactJolts = new List<float>(256);
        private bool waiting;
        private int waitingTick;
        private double waitingDecodeMs;
        private uint round;
        private bool started, placing, finishHeard;
        private int leadTarget = -1, resyncLead = -1;

        // games: every racer's world in the server's field order, each with its own physics scene. catchUpLimit: the last tick
        // a resynchronization may run live. interaction: whether the server's racers touch, draft and are pulled along.
        public FieldPredictor(IReadOnlyList<ChainRushGame> games, int you, IInputSource live, bool interaction = true, int catchUpLimit = int.MaxValue)
        {
            core = new RaceFieldCore(games) { ContactEnabled = interaction, DraftEnabled = interaction, CatchupEnabled = interaction };
            if (you < 0 || you >= games.Count) throw new ArgumentOutOfRangeException(nameof(you), you, $"FieldPredictor: a field of {games.Count} racers.");
            if (catchUpLimit < 1) throw new ArgumentOutOfRangeException(nameof(catchUpLimit), catchUpLimit, "FieldPredictor: a catch-up limit is a tick, 1 or more.");
            this.live = live ?? throw new ArgumentNullException(nameof(live));
            this.catchUpLimit = catchUpLimit;
            You = you;
            int count = games.Count;
            this.games = new ChainRushGame[count];
            seats = new Seat[count];
            states = new SimSnapshot[count][];
            statuses = new RaceWire.FieldStatus[count][];
            contacts = new RaceFieldCore.Contacts[count][];
            used = new TickInput[count][];
            early = new TickInput[count][];
            earlyTo = new int[count];
            held = new TickInput[count];
            confirmed = new RaceWire.FieldStatus[count];
            received = new RaceWire.FieldRacer[count];
            room = new RaceWire.FieldRacer[count];
            decoded = new SimSnapshot[count];
            beforePositions = new Vector3[count];
            wasRunning = new bool[count];
            wasRespawning = new bool[count];
            for (int i = 0; i < count; i++)
            {
                this.games[i] = games[i];
                seats[i] = new Seat(this);
                states[i] = new SimSnapshot[Window];
                statuses[i] = new RaceWire.FieldStatus[Window];
                contacts[i] = new RaceFieldCore.Contacts[Window];
                used[i] = new TickInput[Window];
                early[i] = new TickInput[Window];
                received[i] = new RaceWire.FieldRacer();
                room[i] = new RaceWire.FieldRacer();
            }
            for (int i = 0; i < Window; i++) ticks[i] = ownTicks[i] = -1;
        }

        public int You { get; }
        // The last tick the field has run here.
        public int Tick { get; private set; }
        // For reading only (contact counts, drawing): stepping or resetting it from outside breaks the prediction.
        public RaceFieldCore Core => core;
        // The tick of the newest field taken, -1 before the first.
        public int AckedTick { get; private set; } = -1;
        public int LastComparedTick => AckedTick;
        public bool HasHeldState => waiting;
        public int NewestServerTick => waiting ? Math.Max(AckedTick, waitingTick) : AckedTick;
        // How a racer stood in it, and whether that leaves nobody running.
        public RaceWire.FieldStatus Confirmed(int racer) => confirmed[racer];
        public bool Over { get; private set; }
        public bool ServerEnded { get; private set; }
        public int EndTick { get; private set; }
        public RaceWire.EndReason EndReason { get; private set; }

        // Raised once for each live tick with this racer's controls, never for a tick run again: the client sends them. Its own
        // run may be over here before the server says so. The controls are still taken then, because the server's may go on.
        public event Action<int, TickInput> InputConsumed;

        // Raised after a correction or resync for each racer whose visual model should ease out `delta` (before - after),
        // or snap immediately when `snap` is true (respawn or ended run).
        public event Action<int, Vector3, bool> VisualShifted;

        // Raised for each non-Left racer when a server field for `tick` is accepted: racer index, tick, authoritative position.
        public event Action<int, int, Vector3> StateReceived;

        // Fields that differed from the prediction, those where this client's own racer differed, and guess-only replays.
        public int Corrections { get; private set; }
        public int OwnCorrections { get; private set; }
        public int GuessCorrections { get; private set; }
        // Of Corrections and of StatesCompared, those where nothing had been guessed: up to that tick the server had told of
        // every other running racer's inputs. A wrong guess is no cause for such a correction (a racer that left, or one of
        // this client's own inputs that the server missed, still is).
        public int KnownInputCorrections { get; private set; }
        public int KnownInputComparisons { get; private set; }
        public int FirstMismatchTick { get; private set; } = -1;
        public int StatesCompared { get; private set; }
        public int StatesIgnored { get; private set; }
        public int ReplayedTicks { get; private set; }
        public int LongestReplay { get; private set; }
        public double ReplayMilliseconds { get; private set; }
        // The most one of either moved this racer, in metres, while its run was going before and after.
        public float LargestJolt { get; private set; }
        public int Resyncs { get; private set; }
        public int ResyncSkippedTicks { get; private set; }
        public double ResyncMilliseconds { get; private set; }
        public int RollbackFrameSamples => rollbackFrameMs.Count;
        public int NoContactJoltSamples => noContactJolts.Count;
        public double ReplayP99Milliseconds => Percentile(rollbackFrameMs, 0.99d);
        public float NoContactJoltP99 => Percentile(noContactJolts, 0.99d);
        public float NoContactJoltMax => Max(noContactJolts);

        // Once the prediction has broken nothing lifts it: Step, Receive and Apply throw, with the first cause.
        public bool Faulted => FaultReason != null;
        public string FaultReason { get; private set; }

        public void Break(string cause)
        {
            if (cause == null) throw new ArgumentNullException(nameof(cause));
            FaultReason ??= cause;
        }

        // How far ahead of the server the next resynchronizations go (MaxLead at most); until it is called, as far as this
        // client was ahead at the first field.
        public void SetResyncLead(int lead)
        {
            if (lead < 1) throw new ArgumentOutOfRangeException(nameof(lead), lead, "FieldPredictor: a lead is 1 tick or more.");
            resyncLead = Math.Min(lead, ClientPredictor.MaxLead);
        }

        // Starts every run of `running` (bit i: racer i) at tick 0. The others are out of the race, as on the server. Only
        // messages of this round count (RaceWire).
        public void Start(uint round, int running)
        {
            if (round == 0) throw new ArgumentOutOfRangeException(nameof(round), round, "FieldPredictor: rounds start at 1.");
            if (started) throw new InvalidOperationException("FieldPredictor: already started; a new race needs a new predictor.");
            if (running >> games.Length != 0 || (running >> You & 1) == 0)
                throw new ArgumentException($"FieldPredictor: racers {running:X} of {games.Length} with this client's racer {You}.", nameof(running));
            foreach (ChainRushGame game in games)
                if (game.SelfStepping) throw new InvalidOperationException("FieldPredictor: a world that steps itself would leave the field.");
            live.Clear();
            core.Reset();
            this.round = round;
            started = placing = true;
            try
            {
                for (int i = 0; i < games.Length; i++)
                {
                    games[i].SetInputSource(seats[i]);
                    if ((running >> i & 1) != 0) games[i].StartRun();
                    else Remove(i);
                }
            }
            finally
            {
                placing = false;
            }
            Remember(0);
            int stateBytes = SimSnapshotCodec.Encode(states[You][0]).Length;
            for (int i = 0; i < games.Length; i++)
            {
                received[i].State = new byte[stateBytes];
                room[i].State = new byte[stateBytes];
            }
        }

        // Reads this racer's controls. Call it once a frame, before that frame's ticks. The worlds do not: theirs stops when a
        // run ends here, and the server's may go on.
        public void Poll()
        {
            Ready("the controls were to be read");
            if (confirmed[You] == RaceWire.FieldStatus.Running) live.Poll();
        }

        // One live tick for the whole field.
        public void Step()
        {
            Ready("a tick was asked for");
            if (Over) return;
            int tick = Tick + 1;
            if (tick - Math.Max(AckedTick, 0) >= Window)
            {
                Break($"{tick - Math.Max(AckedTick, 0)} ticks without a server field (window {Window}, the client at tick {Tick}); the history would be overwritten.");
                Ready("a tick was asked for");
            }
            try
            {
                if (confirmed[You] == RaceWire.FieldStatus.Running)
                {
                    TickInput input = live.Consume();
                    own[tick % Window] = input;
                    ownTicks[tick % Window] = tick;
                    InputConsumed?.Invoke(tick, input);
                }
                Run(tick);
            }
            catch (Exception e)
            {
                Break($"tick {tick} could not be run: {e.GetType().Name}: {e.Message}");
                throw;
            }
        }

        // Takes a field message in. Only the newest is kept until Apply: after a standstill a whole bunch arrives at once. One
        // of another round, or older than a reliable ServerEnded tick for this racer, is ignored.
        public void Receive(byte[] message)
        {
            Ready("a server field arrived");
            try
            {
                long begin = Stopwatch.GetTimestamp();
                int tick = RaceWire.FieldTickOf(message, out _);
                if (RaceWire.RoundOf(message) != round || tick <= AckedTick
                    || (ServerEnded && tick < EndTick)
                    || (waiting && tick <= waitingTick))
                {
                    StatesIgnored++;
                    return;
                }
                RaceWire.DecodeField(message, room, out _, out _, out _);
                if (waiting) StatesIgnored++;
                (received, room) = (room, received);
                waiting = true;
                waitingTick = tick;
                waitingDecodeMs = (Stopwatch.GetTimestamp() - begin) * 1000d / Stopwatch.Frequency;
            }
            catch (Exception e)
            {
                Break($"a server field could not be read: {e.GetType().Name}: {e.Message}");
                throw;
            }
        }

        // Holds the newest field against the prediction, between ticks. True when the worlds were moved to it.
        public bool Apply()
        {
            Ready("a server field was to be taken");
            if (!waiting) return false;
            waiting = false;
            double decodeMs = waitingDecodeMs;
            waitingDecodeMs = 0d;
            if (ServerEnded && waitingTick < EndTick)
            {
                StatesIgnored++;
                return false;
            }
            try
            {
                return Take(waitingTick, decodeMs);
            }
            catch (Exception e)
            {
                Break($"the server's field for tick {waitingTick} could not be taken (the client at tick {Tick}): {e.GetType().Name}: {e.Message}");
                throw;
            }
        }

        // Reliable end for this client's own racer (race.end): may arrive before or after a field message carrying it.
        // Restores this racer to the exact ended state when not yet confirmed ended, without replaying past it.
        public bool OnServerEnd(byte[] endedState, RaceWire.EndReason reason)
        {
            Ready("the server's end arrived");
            if (endedState == null) throw new ArgumentNullException(nameof(endedState));
            if (!RaceWire.IsKnown(reason)) throw new ArgumentOutOfRangeException(nameof(reason), reason, "FieldPredictor: unknown end reason.");
            if (ServerEnded)
            {
                Break($"the server's run already ended at tick {EndTick}; another end arrived.");
                throw new InvalidOperationException($"FieldPredictor: {FaultReason}");
            }
            try
            {
                SimSnapshot snapshot = SimSnapshotCodec.Decode(endedState);
                int tick = snapshot.Tick;
                if (tick < 1) throw new InvalidDataException($"FieldPredictor: a run cannot end on tick {tick}.");
                RaceWire.FieldStatus status = reason == RaceWire.EndReason.Finished
                    ? RaceWire.FieldStatus.Finished : RaceWire.FieldStatus.Failed;
                string wrong = Impossible(snapshot, status, games[You].Circuit.Laps);
                if (wrong != null) throw new InvalidDataException($"FieldPredictor: ended state has {wrong}.");
                if (AckedTick >= tick && confirmed[You] == RaceWire.FieldStatus.Running)
                    throw new InvalidOperationException($"FieldPredictor: the server's run ended at tick {tick}, but its field for tick {AckedTick} said it was still going.");
                if (confirmed[You] != RaceWire.FieldStatus.Running && confirmed[You] != status)
                    throw new InvalidDataException($"FieldPredictor: racer {You} was {confirmed[You]} at tick {AckedTick} and ended as {status} at tick {tick}.");

                bool corrected = false;
                bool playFinish = reason == RaceWire.EndReason.Finished && !finishHeard;
                if (confirmed[You] == RaceWire.FieldStatus.Running)
                {
                    int slot = tick % Window;
                    bool matched = tick <= Tick && ticks[slot] == tick && ownKinds[slot] == ClientPredictor.HistoryCheck.Match
                        && statuses[You][slot] == status
                        && SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(states[You][slot]), endedState);
                    corrected = !matched;
                    confirmed[You] = status;
                    placing = true;
                    try
                    {
                        games[You].RestoreEnded(snapshot, reason == RaceWire.EndReason.Finished);
                    }
                    finally
                    {
                        placing = false;
                    }
                    VisualShifted?.Invoke(You, Vector3.zero, true);
                    if (tick == Tick)
                    {
                        statuses[You][slot] = status;
                        states[You][slot] = snapshot;
                        if (corrected) ownKinds[slot] = ClientPredictor.HistoryCheck.Mismatch;
                    }
                    bool anyone = false;
                    for (int i = 0; i < games.Length; i++) anyone |= confirmed[i] == RaceWire.FieldStatus.Running;
                    Over = !anyone;
                }
                ServerEnded = true;
                EndTick = tick;
                EndReason = reason;
                if (playFinish)
                {
                    finishHeard = true;
                    games[You].PlayCue(RaceCue.Finish);
                }
                return corrected;
            }
            catch (Exception e)
            {
                Break($"the server's end could not be taken (the client at tick {Tick}): {e.GetType().Name}: {e.Message}");
                throw;
            }
        }

        // Compares this racer's predicted state at the checkpoint tick against the server's reliable snapshot.
        // Returns false while a field is waiting to be applied or while the field has not reached that tick (or on fault when
        // that tick was never predicted or fell out of history). A tick whose own state was overwritten by a correction returns Mismatch.
        public bool TryCheckpoint(byte[] snapshot, out ClientPredictor.HistoryCheck result)
        {
            Ready("a checkpoint was to be checked");
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            int tick = SimSnapshotCodec.TickOf(snapshot);
            if (tick < 0) throw new InvalidDataException($"FieldPredictor: a checkpoint for tick {tick}.");
            result = ClientPredictor.HistoryCheck.NoRecord;
            if (waiting) return false;
            if (Tick < tick && !Over) return false;
            int slot = tick % Window;
            if (ticks[slot] != tick || ownKinds[slot] == ClientPredictor.HistoryCheck.NoRecord)
            {
                Break($"the prediction for checkpoint tick {tick} is gone from the history (the client at tick {Tick}).");
                return false;
            }
            if (ownKinds[slot] == ClientPredictor.HistoryCheck.Mismatch || statuses[You][slot] != RaceWire.FieldStatus.Running)
            {
                result = ClientPredictor.HistoryCheck.Mismatch;
                return true;
            }
            result = SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(states[You][slot]), snapshot)
                ? ClientPredictor.HistoryCheck.Match : ClientPredictor.HistoryCheck.Mismatch;
            return true;
        }

        private bool Take(int tick, double decodeMs)
        {
            long frameBegin = Stopwatch.GetTimestamp();
            bool ahead = tick > Tick;
            int slot = tick % Window;
            if (!ahead && ticks[slot] != tick) throw new InvalidOperationException($"FieldPredictor: the prediction for tick {tick} is gone from the history.");
            if (leadTarget < 0) leadTarget = ahead ? ClientPredictor.DefaultLead : Math.Min(Tick - tick, ClientPredictor.MaxLead);
            bool differs = false;
            bool ownDiffers = false;
            for (int i = 0; i < games.Length; i++)
            {
                RaceWire.FieldRacer racer = received[i];
                if (confirmed[i] != RaceWire.FieldStatus.Running && racer.Status != confirmed[i])
                    throw new InvalidDataException($"FieldPredictor: racer {i} was {confirmed[i]} at tick {AckedTick} and is {racer.Status} at tick {tick}.");
                if (!ahead && (!differs || i == You))
                {
                    if (!Predicted(i, slot, racer))
                    {
                        differs = true;
                        if (i == You) ownDiffers = true;
                    }
                }
            }
            // All of them before anything is changed, so a state that no race can be in changes nothing.
            if (ahead || differs) DecodeStates();
            bool inputsKnown = InputsKnownTo(tick);
            for (int i = 0; i < games.Length; i++) Learn(i, tick, received[i]);
            bool again = ahead || differs || GuessedWrong(tick);
            // These are the states predicted here, bit for bit.
            if (again && !ahead && !differs) DecodeStates();
            AckedTick = tick;
            bool anyone = false;
            for (int i = 0; i < games.Length; i++)
            {
                confirmed[i] = received[i].Status;
                anyone |= confirmed[i] == RaceWire.FieldStatus.Running;
            }
            Over = !anyone;
            if (!ahead)
            {
                StatesCompared++;
                if (inputsKnown) KnownInputComparisons++;
            }
            if (StateReceived != null)
            {
                for (int i = 0; i < games.Length; i++)
                {
                    if (received[i].Status == RaceWire.FieldStatus.Left) continue;
                    Vector3 pos = (ahead || differs || again) ? decoded[i].Position : states[i][slot].Position;
                    StateReceived(i, tick, pos);
                }
            }
            if (!again)
            {
                rollbackFrameMs.Add(decodeMs + (Stopwatch.GetTimestamp() - frameBegin) * 1000d / Stopwatch.Frequency);
                if (!ahead && games[You].IsRunning && !TouchedNear(You, tick, Tick)) noContactJolts.Add(0f);
                return false;
            }

            for (int i = 0; i < games.Length; i++)
            {
                wasRunning[i] = games[i].IsRunning;
                wasRespawning[i] = games[i].Player.IsRespawning;
                beforePositions[i] = games[i].Player.transform.position;
            }

            if (ahead)
            {
                long resyncBegin = Stopwatch.GetTimestamp();
                Resyncs++;
                ResyncSkippedTicks += tick - Tick;
                GoTo(tick, ClientPredictor.HistoryCheck.NoRecord);
                int until = Math.Min(tick + (resyncLead >= 0 ? resyncLead : leadTarget), catchUpLimit);
                while (Tick < until && !Over) Step();
                if (games[You].HasFinished && !finishHeard)
                {
                    finishHeard = true;
                    games[You].PlayCue(RaceCue.Finish);
                }
                ResyncMilliseconds += (Stopwatch.GetTimestamp() - resyncBegin) * 1000d / Stopwatch.Frequency;
                rollbackFrameMs.Add(decodeMs + (Stopwatch.GetTimestamp() - frameBegin) * 1000d / Stopwatch.Frequency);
                NotifyVisualShifts(isResync: true);
                return true;
            }
            if (differs)
            {
                Corrections++;
                if (ownDiffers) OwnCorrections++;
                if (inputsKnown) KnownInputCorrections++;
                if (FirstMismatchTick < 0) FirstMismatchTick = tick;
            }
            else GuessCorrections++;
            long begin = Stopwatch.GetTimestamp();
            int now = Tick;
            bool hadContactNear = TouchedNear(You, tick, now);
            uint contactBefore = core.ContactSequence(You);
            ClientPredictor.HistoryCheck atTickKind = ownDiffers ? ClientPredictor.HistoryCheck.Mismatch : ownKinds[slot];
            GoTo(tick, atTickKind);
            for (int i = 0; i < games.Length; i++) games[i].SuppressCues = true;
            try
            {
                while (Tick < now) Run(Tick + 1);
            }
            finally
            {
                for (int i = 0; i < games.Length; i++) games[i].SuppressCues = false;
            }
            if (games[You].HasFinished && !finishHeard)
            {
                finishHeard = true;
                games[You].PlayCue(RaceCue.Finish);
            }
            if (wasRunning[You] && games[You].IsRunning)
            {
                float jolt = Vector3.Distance(beforePositions[You], games[You].Player.transform.position);
                LargestJolt = Mathf.Max(LargestJolt, jolt);
                if (!hadContactNear && !TouchedNear(You, tick, now) && core.ContactSequence(You) == contactBefore)
                    noContactJolts.Add(jolt);
            }
            ReplayedTicks += now - tick;
            LongestReplay = Math.Max(LongestReplay, now - tick);
            ReplayMilliseconds += (Stopwatch.GetTimestamp() - begin) * 1000d / Stopwatch.Frequency;
            rollbackFrameMs.Add(decodeMs + (Stopwatch.GetTimestamp() - frameBegin) * 1000d / Stopwatch.Frequency);
            NotifyVisualShifts(isResync: false);
            return true;
        }

        private void NotifyVisualShifts(bool isResync)
        {
            if (VisualShifted == null) return;
            for (int i = 0; i < games.Length; i++)
            {
                bool snap = isResync || !wasRunning[i] || !games[i].IsRunning || wasRespawning[i] || games[i].Player.IsRespawning;
                Vector3 delta = snap ? Vector3.zero : beforePositions[i] - games[i].Player.transform.position;
                if (snap || delta != Vector3.zero) VisualShifted(i, delta, snap);
            }
        }

        private bool TouchedNear(int racer, int fromTick, int toTick)
        {
            int start = Math.Max(0, fromTick - NoContactLookbackTicks);
            for (int t = start; t <= toTick; t++)
            {
                int s = t % Window;
                if (ticks[s] == t && contacts[racer][s].Touching) return true;
            }
            return false;
        }

        private static double Percentile(List<double> values, double p)
        {
            if (values.Count == 0) return 0d;
            double[] copy = values.ToArray();
            Array.Sort(copy);
            int idx = Math.Min(copy.Length - 1, Math.Max(0, (int)Math.Ceiling(copy.Length * p) - 1));
            return copy[idx];
        }

        private static float Percentile(List<float> values, double p)
        {
            if (values.Count == 0) return 0f;
            float[] copy = values.ToArray();
            Array.Sort(copy);
            int idx = Math.Min(copy.Length - 1, Math.Max(0, (int)Math.Ceiling(copy.Length * p) - 1));
            return copy[idx];
        }

        private static float Max(List<float> values)
        {
            float max = 0f;
            for (int i = 0; i < values.Count; i++) if (values[i] > max) max = values[i];
            return max;
        }

        private void DecodeStates()
        {
            for (int i = 0; i < games.Length; i++)
            {
                if (received[i].Status == RaceWire.FieldStatus.Left) continue;
                decoded[i] = SimSnapshotCodec.Decode(received[i].State);
                string wrong = Impossible(decoded[i], received[i].Status, games[i].Circuit.Laps);
                if (wrong != null) throw new InvalidDataException($"FieldPredictor: racer {i}'s state has {wrong}.");
            }
        }

        // What in a state would break the world it is put in, or null: numbers that are none, and laps this course does not have.
        // A number that is only wrong is not found; the server is the one to know.
        private static string Impossible(in SimSnapshot state, RaceWire.FieldStatus status, LapCounter course)
        {
            LapCounter.Snapshot laps = state.Circuit.Laps;
            RacerState.Snapshot racer = state.Racer;
            // One that is not finite makes the sum so.
            double sum = 0d + state.Position.x + state.Position.y + state.Position.z + racer.Velocity.x + racer.Velocity.y + racer.Velocity.z
                + racer.SwingCenter.x + racer.SwingCenter.y + racer.SwingCenter.z + racer.Gauge + racer.SwingRadius + racer.SwingHookSpeed
                + racer.SwingHookRadius + racer.SwingCarrySpeed + racer.BoostZoneCarrySpeed + racer.Steer + racer.Heading + racer.TurnRate
                + racer.CoyoteTime + racer.RopeLength + racer.LastGroundedS + laps.Progress + laps.LastS + state.Circuit.LastS;
            if (double.IsNaN(sum) || double.IsInfinity(sum)) return "a number that is not finite";
            if (laps.LapEndTicks == null || laps.LapEndTicks.Length != course.LapCount
                || laps.CheckpointTicks == null || laps.CheckpointTicks.Length != course.LapCount * course.CheckpointCount) return "the laps of another course";
            if (!laps.Started) return "laps that were not begun";
            if (laps.NextCheckpoint < 0 || laps.NextCheckpoint > course.CheckpointCount) return $"checkpoint {laps.NextCheckpoint} of {course.CheckpointCount}";
            if (laps.Completed < 0 || laps.Completed > course.LapCount) return $"{laps.Completed} laps of {course.LapCount}";
            bool done = laps.Completed == course.LapCount;
            if (status == RaceWire.FieldStatus.Finished ? !done : status == RaceWire.FieldStatus.Running && done) return $"{laps.Completed} laps done and is {status}";
            return null;
        }

        private bool Predicted(int racer, int slot, RaceWire.FieldRacer server) =>
            statuses[racer][slot] == server.Status &&
            (server.Status == RaceWire.FieldStatus.Left || SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(states[racer][slot]), server.State));

        private void Learn(int racer, int tick, RaceWire.FieldRacer server)
        {
            for (int k = 0; k < server.Known; k++) early[racer][(tick + 1 + k) % Window] = server.Early[k];
            earlyTo[racer] = tick + server.Known;
            held[racer] = ServerInputBuffer.HeldOnly(server.Known > 0 ? server.Early[server.Known - 1] : server.Used);
        }

        private TickInput Believed(int racer, int tick) => tick <= earlyTo[racer] ? early[racer][tick % Window] : held[racer];

        // Whether the server had told of every input up to `tick`. To be asked before Learn and before `confirmed` is the new
        // field's: a racer that ended on a tick whose field never came still counts as running, and so as not told of.
        private bool InputsKnownTo(int tick)
        {
            for (int i = 0; i < games.Length; i++)
                if (i != You && confirmed[i] == RaceWire.FieldStatus.Running && earlyTo[i] < tick) return false;
            return true;
        }

        // Whether a tick after `tick` has run on another input than is believed now.
        private bool GuessedWrong(int tick)
        {
            for (int i = 0; i < games.Length; i++)
            {
                if (i == You || received[i].Status != RaceWire.FieldStatus.Running) continue;
                for (int t = tick + 1; t <= Tick; t++)
                    if (!SameInput(Believed(i, t), used[i][t % Window])) return true;
            }
            return false;
        }

        // Bit for bit, as states are compared: a bot steers -0 as well as 0, and the state keeps which.
        private static bool SameInput(in TickInput a, in TickInput b) =>
            BitConverter.SingleToInt32Bits(a.Steer) == BitConverter.SingleToInt32Bits(b.Steer) && TickInputCodec.ToFlags(a) == TickInputCodec.ToFlags(b);

        // Puts every world in the received field's tick. The distances the catch-up goes by are in the states (laps); the
        // contact counts are not, so they come from what was predicted for that tick, or stay when it never was.
        private void GoTo(int tick, ClientPredictor.HistoryCheck ownKind)
        {
            int slot = tick % Window;
            for (int i = 0; i < games.Length; i++)
                if (ticks[slot] != tick) contacts[i][slot] = new RaceFieldCore.Contacts(core.ContactSequence(i), core.CaptureContacts(i).SwingBreaks, false);
            core.Reset();
            placing = true;
            try
            {
                for (int i = 0; i < games.Length; i++)
                {
                    core.RestoreContacts(i, contacts[i][slot]);
                    switch (received[i].Status)
                    {
                        case RaceWire.FieldStatus.Left:
                            Remove(i);
                            continue;
                        case RaceWire.FieldStatus.Running:
                            games[i].RestoreSnapshot(decoded[i]);
                            break;
                        default:
                            games[i].RestoreEnded(decoded[i], received[i].Status == RaceWire.FieldStatus.Finished);
                            break;
                    }
                    // On the start line nobody has a distance yet (RaceFieldCore.Reset).
                    if (tick > 0) core.UpdateProgress(i);
                }
            }
            finally
            {
                placing = false;
            }
            Tick = tick;
            Remember(tick, ownKind);
        }

        private void Remove(int racer)
        {
            core.Exclude(racer);
            confirmed[racer] = RaceWire.FieldStatus.Left;
            if (games[racer].Tick != 0 || games[racer].IsRunning) games[racer].ReturnToStart();
        }

        // Runs one tick of the field on the inputs known or guessed for it, live or again.
        private void Run(int tick)
        {
            int slot = tick % Window;
            for (int i = 0; i < games.Length; i++)
            {
                TickInput input = default;
                if (i != You) input = Believed(i, tick);
                else if (ownTicks[slot] == tick) input = own[slot];
                else if (confirmed[You] == RaceWire.FieldStatus.Running)
                    throw new InvalidOperationException($"FieldPredictor: the controls for tick {tick} are gone from the history.");
                seats[i].Value = input;
                used[i][slot] = input;
            }
            core.StepTick();
            Tick = tick;
            if (!games[You].SuppressCues && games[You].HasFinished) finishHeard = true;
            for (int i = 0; i < games.Length; i++)
            {
                if (games[i].Tick == tick) core.UpdateProgress(i);
                else if (games[i].IsRunning) throw new InvalidOperationException($"FieldPredictor: racer {i} is at tick {games[i].Tick} in the field's tick {tick}.");
            }
            Remember(tick);
        }

        private void Remember(int tick, ClientPredictor.HistoryCheck ownKind = ClientPredictor.HistoryCheck.Match)
        {
            int slot = tick % Window;
            ticks[slot] = tick;
            ownKinds[slot] = ownKind;
            for (int i = 0; i < games.Length; i++)
            {
                ChainRushGame game = games[i];
                contacts[i][slot] = core.CaptureContacts(i);
                if (confirmed[i] == RaceWire.FieldStatus.Left)
                {
                    statuses[i][slot] = RaceWire.FieldStatus.Left;
                    continue;
                }
                if (game.IsRunning)
                {
                    statuses[i][slot] = RaceWire.FieldStatus.Running;
                    states[i][slot] = game.CaptureSnapshot();
                    continue;
                }
                if (!game.HasFinished && !game.HasFailed) throw new InvalidOperationException($"FieldPredictor: racer {i} stands still at tick {tick} (paused?); a network race has no pause.");
                statuses[i][slot] = game.HasFinished ? RaceWire.FieldStatus.Finished : RaceWire.FieldStatus.Failed;
                states[i][slot] = game.CaptureEndedSnapshot();
            }
        }

        private void Ready(string what)
        {
            if (Faulted) throw new InvalidOperationException($"FieldPredictor: {what} after the prediction broke: {FaultReason}");
            if (!started) throw new InvalidOperationException($"FieldPredictor: {what} before the start.");
        }
    }
}
