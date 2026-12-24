using System;
using System.Diagnostics;
using System.IO;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Audio;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.Net.Protocol;
using UnityEngine;

namespace ProtoHarness.Net.Client
{
    // The client's side of prediction and reconciliation (DESIGN.md P3). It is the game's input source: each
    // tick it takes the controls from the real source and remembers them; the caller calls AfterTick once the
    // tick is done, and the state it left behind is remembered too (StepTick bumps the tick and prepares the
    // circuit before it asks for the input, so a snapshot taken inside Consume is not a state between ticks).
    // When the server's state for a past tick arrives (OnServerState) it compares it with
    // what was predicted. Equal: nothing happens. Different: the game goes back to the server's state and the
    // remembered controls are run again up to the present tick (a correction), so the server's word wins and
    // the controls typed since are not lost. States come over an unreliable channel: one that is not newer than the
    // newest taken is ignored, and a lost one costs nothing. A state for a tick the client has not reached means the client
    // lost time the server did not: the game goes to that state and runs on live controls until it is as far ahead of the
    // server as the caller says (SetResyncLead), or as it was at the first state (a resynchronization). When the server's run ends (OnServerEnd), the client takes
    // the state it ended in, whatever states came before it, and predicts nothing after it. When the client's own run ends
    // first and the server's state for that tick or a later one arrives, the server's run was still going there: the game goes
    // back to that state, runs the remembered controls again, and then runs on live controls until it is as far ahead of the
    // server as it was when its run ended (a catch-up); an older state whose correction puts the ended run back to going
    // catches up the same way. Anything that cannot be taken, a restart, or a silence longer than the history breaks the
    // prediction for good (Faulted). Nothing here knows about the network.
    public sealed class ClientPredictor : IInputSource
    {
        // How many ticks the client may run ahead of the newest server state it has taken.
        public const int Window = 512;
        // How far ahead of the newest server state the client may be: a resynchronization goes no further, however far ahead the
        // client was at the first state or the caller wants it, and the caller runs no live tick past it (RaceClient).
        // The server's window for inputs (ServerInputBuffer.Window) is wider.
        public const int MaxLead = 32;
        // How far ahead it goes when the server was ahead from the first state on, so there is no lead to go back to.
        public const int DefaultLead = 10;

        // What CheckHistory found: the client never predicted that tick, it predicted that very state, or something else.
        public enum HistoryCheck
        {
            NoRecord,
            Match,
            Mismatch,
        }

        private readonly ChainRushGame game;
        private readonly IInputSource live;
        // The last tick a catch-up or a resynchronization may run (the caller's last tick; int.MaxValue: no limit).
        private readonly int catchUpLimit;
        private readonly TickInput[] inputs = new TickInput[Window];
        private readonly int[] inputTicks = new int[Window];
        private readonly byte[][] states = new byte[Window][];
        private readonly int[] stateTicks = new int[Window];
        // What each remembered state says of the client's prediction for its tick (CheckHistory): Match, the prediction itself,
        // to be compared; Mismatch, the server's state put in place of a wrong one; NoRecord, one a resynchronization went to.
        private readonly HistoryCheck[] stateKinds = new HistoryCheck[Window];
        // The newest state for a tick the client has not reached, until ApplyHeldState (null: none).
        private byte[] heldState;
        private bool replaying;
        private int lastInputTick;
        // The tick of the newest server state taken; -1 before the first, so that the one for tick 0 is newer.
        private int ackedTick;
        // How far ahead of the server a resynchronization goes when the caller has not said: set by the first state taken,
        // never again (-1 until then).
        private int leadTarget;
        // What the caller said (SetResyncLead), or -1. Clear leaves it: it is about the connection, not the run.
        private int resyncLead = -1;
        // The client's own run has finished, so its finish has been heard (ChainRushGame.CompleteRun), even if it was undone.
        private bool finishHeard;
        // True once the predictor has given the controls of a live tick: from then on a Clear is a restart, not a start. Not
        // set by AfterTick, which hears every tick of the game, also those run on another source before this one is set.
        private bool armed;

        // catchUpLimit: the last tick a catch-up or a resynchronization may run. The caller that stops sending controls after
        // some tick passes that tick, so neither runs past it (RaceClient's target).
        public ClientPredictor(ChainRushGame game, IInputSource live, int catchUpLimit = int.MaxValue)
        {
            this.game = game != null ? game : throw new ArgumentNullException(nameof(game));
            this.live = live ?? throw new ArgumentNullException(nameof(live));
            if (catchUpLimit < 1) throw new ArgumentOutOfRangeException(nameof(catchUpLimit), catchUpLimit, "ClientPredictor: a catch-up limit is a tick, 1 or more.");
            this.catchUpLimit = catchUpLimit;
            // The state after each tick is remembered by the game's own tick-completed event, for live ticks and replays alike.
            game.TickCompleted += OnTickCompleted;
            Clear();
        }

        // Stops listening to the game. Call it when the predictor is replaced.
        public void Detach() => game.TickCompleted -= OnTickCompleted;

        private void OnTickCompleted(int tick) => AfterTick();

        // Raised once per live tick (not on replays) with the tick and its controls: the client sends them to the server.
        public event Action<int, TickInput> InputConsumed;

        public int Corrections { get; private set; }
        // The server states held against the prediction (not those a resynchronization went to, nor the ignored ones).
        public int StatesCompared { get; private set; }
        // The server states that came too late to say anything: not newer than the newest taken, or after the server's end.
        public int StatesIgnored { get; private set; }
        public int ReplayedTicks { get; private set; }
        public int LongestReplay { get; private set; }
        public double ReplayMilliseconds { get; private set; }
        // The most a correction moved the runner on screen, in metres (position before the correction vs after the replay).
        public float LargestJolt { get; private set; }
        // The first server tick that did not match the prediction, or -1.
        public int FirstMismatchTick { get; private set; }
        // The tick of the newest server state taken, -1 before the first.
        public int LastComparedTick => ackedTick;
        // The tick of the newest server state that is here, taken or held (ReceiveServerState), -1 before the first.
        public int NewestServerTick => heldState == null ? ackedTick : Math.Max(ackedTick, SimSnapshotCodec.TickOf(heldState));
        public int LastInputTick => lastInputTick;
        // True once the server's end has been taken: the client's run ended on EndTick for EndReason, as the server's did,
        // and nothing is predicted after it. EndTick is -1 and EndReason meaningless until then.
        public bool ServerEnded { get; private set; }
        public int EndTick { get; private set; }
        public RaceWire.EndReason EndReason { get; private set; }
        // True once the prediction broke: a server state or the server's end could not be taken (OnServerState or OnServerEnd
        // threw, for any reason), the run was restarted (Clear after the run began), or no state came for so long that the
        // history would be overwritten (Consume). The client can no longer follow the server's run, and a failed replay leaves
        // the game on a tick that is neither run. Consume, OnServerState and OnServerEnd throw from then on, with FaultReason
        // (the first cause, with its tick; null until then). Nothing lifts it: a new race needs a new predictor.
        public bool Faulted { get; private set; }
        public string FaultReason { get; private set; }
        // The tick the client's run ended on (a fall or a finish, seen after the tick that ended it, whichever way that tick
        // ran), and how far ahead of the newest server state taken the client then was (of tick 0 before the first).
        // Both -1 while the run is going: a correction that puts the run back to going forgets them.
        public int ClientEndTick { get; private set; }
        public int ClientEndLead { get; private set; }
        // Catch-ups that ran at least one tick, and the live ticks they ran in all. Not part of ReplayedTicks: those ticks
        // are new controls, sent to the server like any live tick.
        public int CatchUps { get; private set; }
        public int CaughtUpTicks { get; private set; }
        // Resynchronizations, and the ticks the client never ran because of them (the server's tick less the client's, added
        // up). They are not corrections or catch-ups, and are in none of those numbers.
        public int Resyncs { get; private set; }
        public int ResyncSkippedTicks { get; private set; }
        public double ResyncMilliseconds { get; private set; }

        // How far ahead of the server the next resynchronizations go (MaxLead at most), from a caller that knows how long
        // messages take (RaceClock). Until it is called they go as far as the client was ahead at the first state.
        public void SetResyncLead(int ticks)
        {
            if (ticks < 1) throw new ArgumentOutOfRangeException(nameof(ticks), ticks, "ClientPredictor: a lead is 1 tick or more.");
            resyncLead = Math.Min(ticks, MaxLead);
        }

        public void Poll() => live.Poll();

        // Starts the predictor over, before its run begins (SetInputSource and StartRun both call it). Once the predictor
        // has given the controls of a tick it is a restart (R or Enter, ChainRushGame.Update), which a network race does
        // not have: the server's run goes on. So it then breaks the prediction instead (Faulted) and clears nothing; on a
        // predictor that is already Faulted it does nothing.
        public void Clear()
        {
            if (Faulted) return;
            if (armed)
            {
                string newest = ackedTick < 0 ? "no server state had been taken" : $"the server's state for tick {ackedTick} was the newest taken";
                FaultReason = $"the run was restarted after tick {lastInputTick} ({newest}); a network race has no restart.";
                Faulted = true;
                return;
            }
            live.Clear();
            for (int i = 0; i < Window; i++)
            {
                inputTicks[i] = -1;
                stateTicks[i] = -1;
                states[i] = null;
            }
            heldState = null;
            replaying = false;
            lastInputTick = 0;
            ackedTick = -1;
            leadTarget = -1;
            finishHeard = false;
            ServerEnded = false;
            EndTick = -1;
            EndReason = default;
            Faulted = false;
            FaultReason = null;
            ClientEndTick = -1;
            ClientEndLead = -1;
            CatchUps = 0;
            CaughtUpTicks = 0;
            Resyncs = 0;
            ResyncSkippedTicks = 0;
            ResyncMilliseconds = 0d;
            Corrections = 0;
            StatesCompared = 0;
            StatesIgnored = 0;
            ReplayedTicks = 0;
            LongestReplay = 0;
            ReplayMilliseconds = 0d;
            LargestJolt = 0f;
            FirstMismatchTick = -1;
        }

        public TickInput Consume()
        {
            int tick = game.Tick;
            if (Faulted) throw FaultedError($"the controls for tick {tick} were asked for");
            if (!replaying && tick - AheadFrom >= Window)
            {
                // Said once and for good: thrown alone it would come again every tick.
                FaultReason = $"{tick - AheadFrom} ticks went by without a server state (window {Window}, the client at tick {tick}); the history would be overwritten.";
                Faulted = true;
                throw new InvalidOperationException("ClientPredictor: " + FaultReason);
            }
            TickInput input;
            if (replaying)
            {
                if (inputTicks[tick % Window] != tick)
                    throw new InvalidOperationException($"ClientPredictor: the controls for tick {tick} are gone from the history.");
                input = inputs[tick % Window];
            }
            else
            {
                input = live.Consume();
                inputs[tick % Window] = input;
                inputTicks[tick % Window] = tick;
                lastInputTick = tick;
                armed = true;
                InputConsumed?.Invoke(tick, input);
            }
            return input;
        }

        // What the client is ahead of: the newest server state taken, tick 0 before the first.
        private int AheadFrom => Math.Max(ackedTick, 0);

        // Remembers the state the game is in after the tick that just ran. TickCompleted calls it after every tick; call it
        // once yourself after StartRun, for tick 0. A run that has just ended has no state to remember (the server's states
        // stop there too, if its run ended there as well); the first call after a fall or a finish remembers the tick instead,
        // with how far ahead of the server the client was (ClientEndTick, ClientEndLead). A paused run is not an ended one.
        public void AfterTick()
        {
            if (!game.IsRunning)
            {
                if (game.HasFinished) finishHeard = true;
                if ((game.HasFailed || game.HasFinished) && ClientEndTick != game.Tick)
                {
                    ClientEndTick = game.Tick;
                    ClientEndLead = lastInputTick - AheadFrom;
                }
                return;
            }
            Store(game.Tick, SimSnapshotCodec.Encode(game.CaptureSnapshot()));
        }

        // The server's state after tick N (encoded). Call it between ticks, never from inside StepTick.
        // Returns true when the game was moved to it: it differed from the prediction (a correction), or the client had not got
        // that far (a resynchronization).
        // A state not newer than the newest taken, or one that comes after the server's end, is ignored (StatesIgnored): the
        // channel loses, repeats and reorders them.
        // A state for a tick the client's run, still going, has not reached is no fault: the client stood still, or lost time
        // for good. The game goes to that state and runs live controls (sent, InputConsumed) until it is as far past it as
        // SetResyncLead said, or, when that was never called, as it was past the first state taken (MaxLead at most;
        // DefaultLead when the server was ahead from the start), but never past the catch-up limit. The ticks in between never had controls and are not sent.
        // If the client's run has ended on tick E and the state is for E or later (even past the client's tick), the
        // server's run was still going on that tick: had it ended there too it would have sent its end instead of a state.
        // That is always a correction: the game goes back to the state, the remembered controls are run again up to the
        // last tick that has them, and then live controls are run (and sent, InputConsumed) until the client is
        // ClientEndLead ticks past the state, as far ahead as when its run ended (MaxLead at most), but never past the catch-up limit. A run
        // that ends again during either stops there and is remembered again. Such a correction is not in LargestJolt (an
        // ended run has no position to measure from).
        // A state for a tick before the client's end that puts the run back to going is an ordinary correction, but the client
        // stood still while its run was over, so after the replay it catches up the same way, to ClientEndLead ticks past
        // the state, MaxLead at most.
        // A state that cannot be taken is a broken prediction, as an end that cannot be: every exception that leaves here
        // leaves the predictor Faulted first, with the cause and the tick in FaultReason, so the caller stops the run
        // (RaceClient). Broken bytes do not touch the game; a state of another kind of race (its laps), or a replay that threw,
        // leaves it where it got to.
        public bool OnServerState(byte[] encoded)
        {
            if (Faulted) throw FaultedError("a server state arrived");
            int serverTick = -1;
            try
            {
                serverTick = SimSnapshotCodec.TickOf(encoded);
                return TakeServerState(serverTick, encoded);
            }
            catch (Exception e)
            {
                // Not handled here: the cause is recorded, and the exception goes on unchanged.
                if (!Faulted)
                {
                    string which = serverTick >= 0 ? $"the server's state for tick {serverTick}" : "a server state";
                    FaultReason = $"{which} could not be taken (the client at tick {game.Tick}): {e.GetType().Name}: {e.Message}";
                    Faulted = true;
                }
                throw;
            }
        }

        // For states that come in a bunch: after a standstill every state the server sent meanwhile arrives in one frame. One for
        // a tick the client's run, still going, has not reached is held, and only the newest of them is gone to, by
        // ApplyHeldState once the bunch is over: going to each in turn would resynchronize again and again, and stop short of
        // the lead. Any other state is taken at once (OnServerState, whose answer this gives).
        public bool ReceiveServerState(byte[] encoded)
        {
            // OnServerState refuses it: a broken predictor, or bytes too short to have a tick.
            if (Faulted || ServerEnded || encoded == null || encoded.Length < sizeof(int)) return OnServerState(encoded);
            int serverTick = SimSnapshotCodec.TickOf(encoded);
            if (serverTick <= game.Tick || ClientEndTick >= 0) return OnServerState(encoded);
            if (heldState != null)
            {
                // One of the two is not needed any more.
                StatesIgnored++;
                if (serverTick <= SimSnapshotCodec.TickOf(heldState)) return false;
            }
            heldState = encoded;
            return false;
        }

        public bool HasHeldState => heldState != null;

        // Takes the held state, if there is one (OnServerState, whose answer this gives). Call it between ticks, once the
        // network has been read.
        public bool ApplyHeldState()
        {
            if (heldState == null) return false;
            byte[] encoded = heldState;
            heldState = null;
            return OnServerState(encoded);
        }

        // Breaks the prediction from outside: the caller got something from the server without which the race cannot go on, and
        // could not read it. A predictor that is already Faulted keeps its first cause.
        public void Break(string cause)
        {
            if (Faulted) return;
            FaultReason = cause ?? throw new ArgumentNullException(nameof(cause));
            Faulted = true;
        }

        private bool TakeServerState(int serverTick, byte[] encoded)
        {
            if (replaying) throw new InvalidOperationException("ClientPredictor: OnServerState called during a replay.");
            if (serverTick < 0) throw new InvalidDataException($"ClientPredictor: a server state for tick {serverTick}.");
            if (ServerEnded || serverTick <= ackedTick)
            {
                StatesIgnored++;
                return false;
            }
            if (leadTarget < 0) leadTarget = serverTick > game.Tick ? DefaultLead : Math.Min(game.Tick - serverTick, MaxLead);
            if (ClientEndTick >= 0 && serverTick >= ClientEndTick) return TakeStatePastClientEnd(serverTick, encoded);
            if (serverTick > game.Tick) return Resynchronize(serverTick, encoded);
            // Between ticks, so the present state can be taken now if AfterTick was not called for it.
            if (serverTick == game.Tick && stateTicks[serverTick % Window] != serverTick)
                Store(serverTick, SimSnapshotCodec.Encode(game.CaptureSnapshot()));
            if (stateTicks[serverTick % Window] != serverTick)
                throw new InvalidOperationException($"ClientPredictor: the predicted state for tick {serverTick} is gone from the history.");

            bool same = SimSnapshotCodec.SameState(states[serverTick % Window], encoded);
            // Read before anything is counted, so that broken bytes change nothing.
            SimSnapshot snapshot = same ? default : SimSnapshotCodec.Decode(encoded);
            StatesCompared++;
            ackedTick = serverTick;
            if (same) return false;

            if (FirstMismatchTick < 0) FirstMismatchTick = serverTick;
            Corrections++;
            long start = Stopwatch.GetTimestamp();
            // Where the runner is drawn now, to measure how far a correction moves it: the remembered state of the present
            // tick, running or paused (RaceClient pauses on its last tick). An ended run remembers no state for its last tick.
            int now = game.Tick;
            bool drawnKnown = (game.IsRunning || game.IsPaused) && stateTicks[now % Window] == now;
            Vector3 before = drawnKnown ? SimSnapshotCodec.Decode(states[now % Window]).Position : default;
            // An ended run stood still while the server's states came; if the replay puts it back to going it catches up.
            bool wasEnded = ClientEndTick >= 0;
            int endLead = ClientEndLead;
            game.RestoreSnapshot(snapshot);
            // The run is going again; an end the replay reaches is remembered afresh.
            ForgetClientEnd();
            Store(serverTick, encoded, HistoryCheck.Mismatch);
            int replayed = ReplayTo(lastInputTick);
            if (drawnKnown && game.IsRunning)
            {
                float jolt = Vector3.Distance(before, game.CaptureSnapshot().Position);
                if (jolt > LargestJolt) LargestJolt = jolt;
            }
            ReplayedTicks += replayed;
            if (replayed > LongestReplay) LongestReplay = replayed;
            ReplayMilliseconds += (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency;
            if (wasEnded && game.IsRunning)
            {
                if (endLead < 0)
                    throw new InvalidOperationException($"ClientPredictor: the client's run had ended with a lead of {endLead} ticks over the server's states.");
                CatchUp(serverTick, endLead);
            }
            return true;
        }

        // The server's state for a tick at or past the one the client's run ended on (OnServerState checked the order).
        private bool TakeStatePastClientEnd(int serverTick, byte[] encoded)
        {
            if (game.IsRunning || game.Tick != ClientEndTick || !(game.HasFailed || game.HasFinished))
                throw new InvalidOperationException($"ClientPredictor: the client's run was seen to end at tick {ClientEndTick}, but the game is at tick {game.Tick} (running {game.IsRunning}, failed {game.HasFailed}, finished {game.HasFinished}).");
            int lead = ClientEndLead;
            if (lead < 0)
                throw new InvalidOperationException($"ClientPredictor: the client's run ended at tick {ClientEndTick} with a lead of {lead} ticks over the server's states.");
            SimSnapshot snapshot = SimSnapshotCodec.Decode(encoded);
            StatesCompared++;
            ackedTick = serverTick;
            if (FirstMismatchTick < 0) FirstMismatchTick = serverTick;
            Corrections++;
            long start = Stopwatch.GetTimestamp();
            game.RestoreSnapshot(snapshot);
            ForgetClientEnd();
            Store(serverTick, encoded, HistoryCheck.Mismatch);
            int replayed = ReplayTo(lastInputTick);
            ReplayedTicks += replayed;
            if (replayed > LongestReplay) LongestReplay = replayed;
            ReplayMilliseconds += (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency;
            CatchUp(serverTick, lead);
            return true;
        }

        // The server's state for a tick the client's run, still going (or paused), has not reached.
        private bool Resynchronize(int serverTick, byte[] encoded)
        {
            SimSnapshot snapshot = SimSnapshotCodec.Decode(encoded);
            long start = Stopwatch.GetTimestamp();
            int skipped = serverTick - game.Tick;
            game.RestoreSnapshot(snapshot);
            ackedTick = serverTick;
            Store(serverTick, encoded, HistoryCheck.NoRecord);
            Resyncs++;
            ResyncSkippedTicks += skipped;
            RunLive(serverTick + (resyncLead >= 0 ? resyncLead : leadTarget));
            ResyncMilliseconds += (Stopwatch.GetTimestamp() - start) * 1000d / Stopwatch.Frequency;
            return true;
        }

        // Runs the remembered controls up to `target`, or until the run ends.
        private int ReplayTo(int target)
        {
            int replayed = 0;
            replaying = true;
            try
            {
                while (game.Tick < target && game.IsRunning)
                {
                    game.StepTick(this);
                    replayed++;
                }
            }
            finally
            {
                replaying = false;
            }
            return replayed;
        }

        // After a correction of a run that had ended: live ticks up to `target` (RunLive), counted.
        private void CatchUp(int serverTick, int lead)
        {
            // The lead was counted from the newest state taken then; a newer one may have been here, waiting.
            int ran = RunLive(serverTick + Math.Min(lead, MaxLead));
            CaughtUpTicks += ran;
            if (ran > 0) CatchUps++;
        }

        // Runs live ticks (controls taken, remembered and sent, as on any live tick) up to `target` but never past the
        // catch-up limit, or until the run ends. Only ticks past the last one that has controls: a tick whose controls were
        // sent once is never sent again. Returns how many ran.
        private int RunLive(int target)
        {
            int until = Math.Min(target, catchUpLimit);
            if (game.IsRunning && game.Tick < lastInputTick)
                throw new InvalidOperationException($"ClientPredictor: live ticks from tick {game.Tick} on would take new controls for ticks up to {lastInputTick}, which were already sent.");
            int ran = 0;
            while (game.IsRunning && game.Tick < until)
            {
                game.StepTick(this);
                ran++;
            }
            return ran;
        }

        private void ForgetClientEnd()
        {
            ClientEndTick = -1;
            ClientEndLead = -1;
        }

        // The server's word that its run ended, for `reason`, with the state that run's last tick left (encoded; the tick is in
        // it). It needs no state before it and nothing of the client's: the client may have lost them, or not have got that far.
        // If the client's run ended on that tick for that reason in that very state, nothing happens. Otherwise the game is put
        // in the server's ended state (a correction; as after any ended run it is not in LargestJolt). Either way the run is
        // over and nothing is predicted after it. Putting it there makes no sound, so when the run finished and the client's
        // own never had, the finish is played here, once. Call it between ticks, never from inside StepTick. Returns true when
        // the game was corrected.
        // An end that cannot be taken is a broken prediction, whatever the reason: broken bytes, an unknown reason, a second
        // end, an end on a tick whose state said the run was going, or a finish whose laps are not done. Every exception that
        // leaves here leaves the predictor Faulted first, with the cause and the tick in FaultReason, so the caller stops the
        // run (RaceClient). A call on a predictor that is already Faulted throws without changing the first cause.
        public bool OnServerEnd(byte[] encoded, RaceWire.EndReason reason)
        {
            if (Faulted) throw FaultedError("the server's end arrived");
            int tick = -1;
            try
            {
                tick = SimSnapshotCodec.TickOf(encoded);
                return TakeServerEnd(tick, encoded, reason);
            }
            catch (Exception e)
            {
                // Not handled here: the cause is recorded, and the exception goes on unchanged.
                if (!Faulted)
                {
                    string which = tick >= 0 ? $"the server's end for tick {tick}" : "a server's end";
                    FaultReason = $"{which} ({reason}) could not be taken: {e.GetType().Name}: {e.Message}";
                    Faulted = true;
                }
                throw;
            }
        }

        private bool TakeServerEnd(int tick, byte[] encoded, RaceWire.EndReason reason)
        {
            if (replaying) throw new InvalidOperationException("ClientPredictor: OnServerEnd called during a replay.");
            if (!RaceWire.IsKnown(reason))
                throw new ArgumentOutOfRangeException(nameof(reason), reason, $"ClientPredictor: not an end reason (tick {tick}).");
            if (ServerEnded)
                throw new InvalidOperationException($"ClientPredictor: the server's run already ended at tick {EndTick}; another end for tick {tick} arrived.");
            if (tick < 1) throw new InvalidDataException($"ClientPredictor: a run cannot end on tick {tick}.");
            if (tick <= ackedTick)
                throw new InvalidOperationException($"ClientPredictor: the server's run ended at tick {tick}, but its state for tick {ackedTick} said it was still going.");
            SimSnapshot snapshot = SimSnapshotCodec.Decode(encoded);
            bool same = EndedAt(tick, reason) && SimSnapshotCodec.SameState(SimSnapshotCodec.Encode(game.CaptureEndedSnapshot()), encoded);
            bool playFinish = reason == RaceWire.EndReason.Finished && !finishHeard;
            if (!same)
            {
                game.RestoreEnded(snapshot, reason == RaceWire.EndReason.Finished);
                if (FirstMismatchTick < 0) FirstMismatchTick = tick;
                Corrections++;
                // No tick ran, so TickCompleted did not say that the client's run is over now.
                AfterTick();
            }
            if (heldState != null)
            {
                heldState = null;
                StatesIgnored++;
            }
            ServerEnded = true;
            EndTick = tick;
            EndReason = reason;
            if (playFinish) game.PlayCue(RaceCue.Finish);
            return !same;
        }

        // Whether the client predicted `encoded`, a state of the server's run still going, for its tick. It only looks: the game,
        // the history and every count stay as they are. Mismatch: it predicted another state (also when a correction has since
        // put the server's in its place), or that its run would be over by then. NoRecord, which is no match: it has not got to
        // that tick, or never ran it (a resynchronization went to it or past it), or it is older than the history.
        public HistoryCheck CheckHistory(byte[] encoded)
        {
            int tick = SimSnapshotCodec.TickOf(encoded);
            if (tick < 0) throw new InvalidDataException($"ClientPredictor: a server state for tick {tick}.");
            if (tick >= game.Tick && (game.HasFailed || game.HasFinished)) return HistoryCheck.Mismatch;
            if (tick > game.Tick || stateTicks[tick % Window] != tick) return HistoryCheck.NoRecord;
            HistoryCheck kind = stateKinds[tick % Window];
            if (kind != HistoryCheck.Match) return kind;
            return SimSnapshotCodec.SameState(states[tick % Window], encoded) ? HistoryCheck.Match : HistoryCheck.Mismatch;
        }

        // The checkpoint, the server's state for the caller's last tick (CheckHistory). False while the client may still get to
        // that tick: ask again after the next one. A tick it got past without predicting it cannot be compared, now or later:
        // that is no pass but breaks the prediction (Faulted, and false).
        public bool TryCheckpoint(byte[] encoded, out HistoryCheck result)
        {
            result = HistoryCheck.NoRecord;
            if (Faulted || heldState != null) return false;
            int tick = SimSnapshotCodec.TickOf(encoded);
            if (tick > game.Tick && !game.HasFailed && !game.HasFinished) return false;
            result = CheckHistory(encoded);
            if (result != HistoryCheck.NoRecord) return true;
            Break($"the server's checkpoint for tick {tick} could not be compared: this client never predicted that tick ({Resyncs} resynchronizations over {ResyncSkippedTicks} ticks, now at tick {game.Tick}).");
            return false;
        }

        // Built only once Faulted is set, so a healthy tick makes no message.
        private InvalidOperationException FaultedError(string what) =>
            new InvalidOperationException($"ClientPredictor: {what} after the prediction broke: {FaultReason}");

        private bool EndedAt(int tick, RaceWire.EndReason reason) =>
            game.Tick == tick && (reason == RaceWire.EndReason.Failed ? game.HasFailed : game.HasFinished);

        private void Store(int tick, byte[] encoded, HistoryCheck kind = HistoryCheck.Match)
        {
            stateKinds[tick % Window] = kind;
            states[tick % Window] = encoded;
            stateTicks[tick % Window] = tick;
        }
    }
}
