using System;
using ProtoHarness.ChainRush.Race;
using System.Collections.Generic;
using System.IO;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Visuals;
using Unity.Netcode;
using UnityEngine;

namespace ProtoHarness.Net
{
    // The predicting side: once the server says every racer is here (race.go) it counts down and runs the game on its own
    // controls (the keyboard cannot start or restart it: ManualStart off), sends every tick's controls to the server through a
    // DelayedSender (unreliably, with those of the ticks before them, so a lost message costs nothing), and hands the
    // server's states for this racer to ClientPredictor, which corrects the game when they
    // disagree, or puts it on the server's tick when it has fallen behind (DESIGN.md P3). The other racers' positions go to a
    // RemoteInterpolator and are drawn by a RemoteGhost. States and positions come unreliably: what is lost or late is done
    // without. After `targetTicks` ticks it stops sending. It is Finished once the server has said that this racer's run
    // ended within those ticks (race.end), or once the server's checkpoint, its state for the last of them, sent reliably
    // (race.checkpoint), has been held against what was predicted; a server run without a checkpoint gives only the end.
    // A state or an end the predictor cannot take (any exception from OnServerState or OnServerEnd), a restart (StartRun
    // called on the game mid-race), or a server silent for too long leaves it Faulted: the run is then stopped for good (RACE-CLIENT-FAULT), not Finished. The standings the
    // server sends (race.standings) are kept as they come (Standings, You), and so is the order of the racers still running
    // (race.order: Order, OrderTick); they only tell, the run never reads them. With showRemote they are drawn
    // (RaceStandingsView), and the ghost is hidden once the standings say the other racer's run has ended or that it left.
    public sealed class RaceClient : MonoBehaviour
    {
        private ChainRushGame game;
        private IInputSource live;
        private string address;
        private ushort port;
        private double delaySeconds;
        private double jitterSeconds;
        private int seed;
        private int targetTicks;
        private double lossRate;
        private bool showRemote;
        private bool quitWhenDone;
        private float timeoutSeconds;
        private float connectedAt;
        private bool gaveUp;
        private bool faultReported;
        private NetworkManager manager;
        private ClientPredictor predictor;
        private DelayedSender delayed;
        private RemoteInterpolator remote;
        private bool started;
        private bool paused;
        private bool reported;
        private int remoteSamples;
        private RaceStandings.Entry[] standings;
        private int you = -1;
        private int standingsReceived;
        private int[] order;
        private int orderTick = -1;
        private int orderReceived;
        private bool goReceived;
        // The server's checkpoint as it came (null before), kept until this client has run its tick, and what the comparison said.
        private byte[] checkpoint;
        private bool checkpointCompared;
        private ClientPredictor.HistoryCheck checkpointResult;
        // The controls of the newest ticks, oldest first and without a gap: what an input message carries.
        private readonly TickInput[] recentInputs = new TickInput[RaceWire.MaxInputs];
        private int recentCount;
        private int recentNewest;
        // The newest message, when it was first sent (fixed time), and, once no later one will follow it, how many times it is
        // still to be sent again; resendsFor is the tick that was last decided for (0: none).
        private byte[] lastInputs;
        private int resendsLeft;
        private int resendsFor;
        private double lastInputsAt;

        public ClientPredictor Predictor => predictor;
        // True once the server has said every racer has a client (race.go) and the countdown has begun.
        public bool GoReceived => goReceived;
        // The newest standings from the server, by racer, or null before the first arrive.
        public IReadOnlyList<RaceStandings.Entry> Standings => standings;
        // Which racer the server made this client (from the standings), or -1 before the first arrive.
        public int You => you;
        public int StandingsReceived => standingsReceived;
        // The newest order from the server: each racer's place among those running (RaceOrder, 0 = none), or null before the
        // first arrives; and the tick of their own runs it compared them on.
        public IReadOnlyList<int> Order => order;
        public int OrderTick => orderTick;
        public int OrderReceived => orderReceived;
        public RemoteInterpolator Remote => remote;
        // The picture of the other racer, or null when the client was made without one.
        public RemoteGhost Ghost { get; private set; }
        // The standings panel, or null when the client was made without one (as the ghost).
        public RaceStandingsView StandingsView { get; private set; }
        public bool Connected => started;
        // How many positions of the other racer were taken (not those that came late or twice).
        public int RemoteSamples => remoteSamples;
        // How many input messages were lost on purpose (Configure's lossRate).
        public int InputsLost => delayed == null ? 0 : delayed.Lost;
        // True once the server's end has been taken, or its checkpoint has been held against the prediction.
        public bool Finished => predictor != null && (predictor.ServerEnded || checkpointCompared);
        // What the checkpoint said about the prediction for the last tick: "match" or "mismatch" (an input the server missed just
        // before can do that to an honest client). "end" when the server's run ended first; "waiting" before either, and for
        // good when the prediction broke, as it does when this client never predicted that tick.
        public string Checkpoint
        {
            get
            {
                if (!checkpointCompared) return predictor != null && predictor.ServerEnded ? "end" : "waiting";
                switch (checkpointResult)
                {
                    case ClientPredictor.HistoryCheck.Match: return "match";
                    case ClientPredictor.HistoryCheck.Mismatch: return "mismatch";
                    default: throw new InvalidOperationException($"RaceClient: unknown checkpoint result {checkpointResult}.");
                }
            }
        }

        // Raised for every position of another racer that is taken, with its tick (before it is drawn).
        public event Action<int, Vector3> RemoteReceived;

        // timeoutSeconds: with quitWhenDone, how long after connecting the client waits for the server's end or its checkpoint
        // before it gives up and ends the process (0 = forever). Both are sent reliably, so a timeout means something did not
        // arrive, or that the server was not told to send a checkpoint for tick `targetTicks`.
        // lossRate: for tests, the share of the input messages that is lost (0 to 1).
        public void Configure(ChainRushGame game, IInputSource live, string address, ushort port, double delaySeconds, double jitterSeconds, int seed, int targetTicks, bool showRemote, bool quitWhenDone, float timeoutSeconds = 0f, double lossRate = 0d)
        {
            this.game = game != null ? game : throw new ArgumentNullException(nameof(game));
            this.live = live ?? throw new ArgumentNullException(nameof(live));
            if (string.IsNullOrEmpty(address)) throw new ArgumentException("An address is needed.", nameof(address));
            if (targetTicks < 1) throw new ArgumentOutOfRangeException(nameof(targetTicks), targetTicks, "The client has to run at least one tick.");
            this.address = address;
            this.port = port;
            this.delaySeconds = delaySeconds;
            this.jitterSeconds = jitterSeconds;
            this.seed = seed;
            this.targetTicks = targetTicks;
            this.showRemote = showRemote;
            this.quitWhenDone = quitWhenDone;
            if (timeoutSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(timeoutSeconds), timeoutSeconds, "The timeout must be zero or more.");
            this.timeoutSeconds = timeoutSeconds;
            this.lossRate = lossRate;
        }

        public void Begin()
        {
            if (game == null) throw new InvalidOperationException("RaceClient: call Configure before Begin.");
            // Controls past the target are not sent (OnInputConsumed), so neither a catch-up nor a resynchronization runs past it.
            predictor = new ClientPredictor(game, live, targetTicks);
            delayed = new DelayedSender(SendToServer, delaySeconds, jitterSeconds, lossRate, seed);
            predictor.InputConsumed += OnInputConsumed;
            // The server starts the run (race.go); the keyboard and the HUD may not start or restart it.
            game.ManualStart = false;
            game.CountdownFinished += OnCountdownFinished;
            remote = new RemoteInterpolator();
            if (showRemote)
            {
                RunnerTilt tilt = game.Player.GetComponent<RunnerTilt>();
                if (tilt == null) throw new InvalidOperationException("RaceClient: the runner has no RunnerTilt, so there is no model to draw the other racer with.");
                Ghost = gameObject.AddComponent<RemoteGhost>();
                Ghost.Initialize(remote, tilt.Body);
                StandingsView = gameObject.AddComponent<RaceStandingsView>();
                StandingsView.Initialize(this);
            }
            manager = RaceNetwork.Create(address, port);
            manager.OnClientConnectedCallback += OnConnected;
            if (!manager.StartClient()) throw new InvalidOperationException($"RaceClient: could not start a client for {address}:{port}.");
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.StateMessage, OnState);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.EndMessage, OnEnd);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.RemoteMessage, OnRemote);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.StandingsMessage, OnStandings);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.OrderMessage, OnOrder);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.GoMessage, OnGo);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.CheckpointMessage, OnCheckpoint);
        }

        // Closes the connection (the server notices when its client leaves).
        public void Disconnect()
        {
            if (manager != null && manager.IsListening) manager.Shutdown();
        }

        // Connected: the run waits for the server's go (OnGo), which comes once every racer has a client.
        private void OnConnected(ulong id)
        {
            if (started) return;
            started = true;
            connectedAt = Time.realtimeSinceStartup;
            Debug.Log($"RACE-CLIENT connected as {id}; waiting for the go.");
        }

        // Every racer has a client: count down (ChainRushGame.StartCountdown), then the run starts (OnCountdownFinished).
        // The server starts every racer together once each has sent enough inputs, so a client that hears the go a little
        // later than another only makes the other wait in the server's buffer. A second go is a bug and throws (Netcode logs it).
        private void OnGo(ulong sender, FastBufferReader reader)
        {
            byte[] payload = RaceNetwork.Read(reader);
            int racers = RaceWire.DecodeGo(payload);
            if (goReceived) throw new InvalidDataException($"RaceClient: a second go (for {racers} racers).");
            goReceived = true;
            game.SetInputSource(predictor);
            game.StartCountdown();
            Debug.Log($"RACE-CLIENT-GO {racers} racers; counting down {ChainRushGame.CountdownSeconds:F0} s.");
        }

        private void OnCountdownFinished()
        {
            predictor.AfterTick();
            Debug.Log("RACE-CLIENT-COUNTDOWN done; run started.");
        }

        // Sends the tick's controls with those of the ticks right before it, as many as there are (up to RaceWire.MaxInputs).
        // A resynchronization, or a correction past the end of this client's own run, jumps over ticks that never had controls
        // here (ClientPredictor); the message then starts over after the gap, since its ticks must follow one another.
        private void OnInputConsumed(int tick, TickInput input)
        {
            if (tick > targetTicks) return;
            if (recentCount > 0 && tick != recentNewest + 1) recentCount = 0;
            if (recentCount == recentInputs.Length)
            {
                recentCount--;
                Array.Copy(recentInputs, 1, recentInputs, 0, recentCount);
            }
            recentInputs[recentCount++] = input;
            recentNewest = tick;
            lastInputs = RaceWire.EncodeInputs(tick, recentInputs, recentCount);
            lastInputsAt = Time.fixedTimeAsDouble;
            // This message repeats what an earlier one was being sent again for (a correction put an ended run back to going).
            resendsLeft = 0;
            delayed.Send(RaceNetwork.InputMessage, false, lastInputs, Time.realtimeSinceStartupAsDouble);
        }

        // After the target tick, or the tick that ended this client's own run, no later message repeats the last ticks'
        // controls, so the last message is sent again itself: once a tick, as long as later ticks would have repeated it. Not in
        // the tick that first sent it (whichever of the game and this runs first in it), so that a short outage does not take
        // two at once. Once the server's end is here it has no more use for them.
        private void ResendLastInputs()
        {
            if (recentCount == 0 || predictor.ServerEnded) return;
            bool last = recentNewest >= targetTicks || game.HasFinished || game.HasFailed;
            if (last && resendsFor != recentNewest)
            {
                resendsFor = recentNewest;
                resendsLeft = RaceWire.MaxInputs - 1;
            }
            if (resendsLeft == 0 || Time.fixedTimeAsDouble <= lastInputsAt) return;
            resendsLeft--;
            delayed.Send(RaceNetwork.InputMessage, false, lastInputs, Time.realtimeSinceStartupAsDouble);
        }

        private void SendToServer(string name, bool reliable, byte[] bytes) =>
            RaceNetwork.Send(manager, name, NetworkManager.ServerClientId, reliable, bytes);

        // Runs between ticks (the network update), never inside StepTick. A state for a tick this client has not reached waits for
        // the rest of what came with it (TakeState, from FixedUpdate or Update).
        private void OnState(ulong sender, FastBufferReader reader)
        {
            byte[] payload = RaceNetwork.Read(reader);
            // Told once already (HaltOnFault); the server's states keep coming until this client leaves.
            if (predictor.Faulted) return;
            // The run goes on past the target with idle controls; the server never saw those, so they are not compared.
            int serverTick = SimSnapshotCodec.TickOf(payload);
            if (serverTick > targetTicks) return;
            TakeState(payload);
        }

        // Gives the predictor a state that came, or with null the one it holds.
        private void TakeState(byte[] payload)
        {
            int clientTick = game.Tick;
            int resyncs = predictor.Resyncs;
            double resyncMilliseconds = predictor.ResyncMilliseconds;
            try
            {
                if (payload != null) predictor.ReceiveServerState(payload);
                else predictor.ApplyHeldState();
            }
            finally
            {
                // As in OnEnd: the exception goes on to whoever called, and the game is stopped before the next tick.
                if (predictor.Faulted) HaltOnFault();
            }
            if (predictor.Resyncs != resyncs)
                Debug.Log($"RACE-CLIENT-RESYNC at tick {clientTick}: the server was at tick {predictor.LastComparedTick}; now at tick {game.Tick} ({predictor.ResyncMilliseconds - resyncMilliseconds:F3} ms).");
        }

        // The server's state for the last tick, sent once and reliably, so that finishing does not hang on one unreliable
        // message. It is compared and never restored; it can come before this client has run that tick, so it is kept until
        // then (CompareCheckpoint). One for another tick means the server was started for another number of ticks, and a second
        // one is a bug; both throw (Netcode logs it).
        private void OnCheckpoint(ulong sender, FastBufferReader reader)
        {
            byte[] payload = RaceNetwork.Read(reader);
            int tick = SimSnapshotCodec.TickOf(payload);
            if (tick != targetTicks) throw new InvalidDataException($"RaceClient: a checkpoint for tick {tick}, but this client's last tick is {targetTicks}.");
            if (checkpoint != null) throw new InvalidDataException($"RaceClient: a second checkpoint for tick {tick}.");
            checkpoint = payload;
            CompareCheckpoint();
        }

        // Runs between ticks. Compared once, as soon as this client has got to the checkpoint's tick or its run is over; a tick it
        // never predicted fails the run (ClientPredictor.TryCheckpoint).
        private void CompareCheckpoint()
        {
            if (checkpoint == null || checkpointCompared || predictor.Faulted || predictor.ServerEnded) return;
            checkpointCompared = predictor.TryCheckpoint(checkpoint, out checkpointResult);
            if (predictor.Faulted) HaltOnFault();
        }

        // Runs between ticks (the network update), never inside StepTick. It can overtake the last states, which come unreliably.
        private void OnEnd(ulong sender, FastBufferReader reader)
        {
            byte[] payload = RaceNetwork.Read(reader);
            byte[] endedState;
            RaceWire.EndReason reason;
            int tick;
            try
            {
                endedState = RaceWire.DecodeEnd(payload, out reason);
                tick = SimSnapshotCodec.TickOf(endedState);
            }
            catch (Exception e)
            {
                // It comes once: without it this client would run on after the server's run is over. The exception goes on to Netcode.
                predictor.Break($"the server's end could not be read (the client at tick {game.Tick}): {e.GetType().Name}: {e.Message}");
                HaltOnFault();
                throw;
            }
            // An end past the target ran on controls the client never sent; like a state there, it is not compared.
            if (tick > targetTicks) return;
            bool corrected;
            try
            {
                corrected = predictor.OnServerEnd(endedState, reason);
            }
            finally
            {
                // The exception itself goes on to Netcode, which logs it. The game is stopped here, before the next
                // FixedUpdate can run a tick on the broken prediction and send an input the server already has.
                if (predictor.Faulted) HaltOnFault();
            }
            Debug.Log($"RACE-CLIENT the server's run ended: {reason} at tick {tick} (corrected {corrected}).");
        }

        // The server sends this racer's own end before any standings that hold it, on the same ordered queue. So an end
        // within the target ticks that the predictor did not take, or took differently, is a bug and throws (Netcode logs it).
        // A broken predictor is not checked: its end may never have been taken.
        private void OnStandings(ulong sender, FastBufferReader reader)
        {
            byte[] payload = RaceNetwork.Read(reader);
            RaceStandings.Entry[] entries = RaceWire.DecodeStandings(payload, out int racer);
            if (you >= 0 && (racer != you || entries.Length != standings.Length))
                throw new InvalidDataException($"RaceClient: standings for racer {racer} of {entries.Length}, but earlier ones were for racer {you} of {standings.Length}.");
            RaceStandings.Entry own = entries[racer];
            bool ended = own.Status == RaceStandings.Status.Finished || own.Status == RaceStandings.Status.Failed;
            if (ended && own.EndTick <= targetTicks && !predictor.Faulted)
            {
                RaceWire.EndReason reason = own.Status == RaceStandings.Status.Finished ? RaceWire.EndReason.Finished : RaceWire.EndReason.Failed;
                if (!predictor.ServerEnded || predictor.EndTick != own.EndTick || predictor.EndReason != reason)
                    throw new InvalidDataException($"RaceClient: the standings say racer {racer} ended {reason} at tick {own.EndTick}, but the end this client took was {(predictor.ServerEnded ? $"{predictor.EndReason} at tick {predictor.EndTick}" : "none")}.");
            }
            // The remote positions carry no racer number: the ghost is "the other one", which only means something with two.
            if (Ghost != null && entries.Length != 2)
                throw new InvalidOperationException($"RaceClient: the ghost shows the one other racer, but the standings have {entries.Length} racers.");
            standings = entries;
            you = racer;
            standingsReceived++;
            Debug.Log($"RACE-CLIENT-STANDINGS you={racer} {RaceStandings.Describe(entries)}");
            if (Ghost != null && Ghost.Visible)
            {
                int other = 1 - racer;
                RaceStandings.Status status = entries[other].Status;
                if (status == RaceStandings.Status.Finished || status == RaceStandings.Status.Failed || status == RaceStandings.Status.Left)
                {
                    Ghost.Hide();
                    Debug.Log($"RACE-CLIENT-GHOST hidden: racer {other} {RaceStandings.Describe(entries[other])}");
                }
            }
        }

        // The server sends the standings of a race before any order (a racer's start is in the standings first), so an order
        // for a different number of racers than the standings or the order before it is a bug and throws (Netcode logs it).
        private void OnOrder(ulong sender, FastBufferReader reader)
        {
            byte[] payload = RaceNetwork.Read(reader);
            int[] places = RaceWire.DecodeOrder(payload, out int tick);
            int expected = standings != null ? standings.Length : order != null ? order.Length : places.Length;
            if (places.Length != expected)
                throw new InvalidDataException($"RaceClient: an order for {places.Length} racers, but the race has {expected}.");
            order = places;
            orderTick = tick;
            orderReceived++;
            Debug.Log($"RACE-CLIENT-ORDER tick={tick} {RaceOrder.Describe(places)}");
        }

        private void OnRemote(ulong sender, FastBufferReader reader)
        {
            byte[] payload = RaceNetwork.Read(reader);
            Vector3 position = RaceWire.DecodeRemote(payload, out int tick);
            // Late or repeated: the unreliable channel does that.
            if (!remote.Add(tick, position)) return;
            remoteSamples++;
            RemoteReceived?.Invoke(tick, position);
        }

        private void Update()
        {
            if (delayed != null) delayed.Pump(Time.realtimeSinceStartupAsDouble);
            if (predictor != null && predictor.Faulted)
            {
                HaltOnFault();
                return;
            }
            // When no FixedUpdate came between the network update and here.
            if (predictor != null && predictor.HasHeldState) TakeState(null);
            CompareCheckpoint();
            if (Finished && !reported)
            {
                reported = true;
                ClientPredictor p = predictor;
                // Always present, so a log without it is from a build that predates race.end.
                string ended = p.ServerEnded ? $"{p.EndReason}@{p.EndTick}" : "none";
                Debug.Log($"RACE-CLIENT-DONE compared={p.StatesCompared} corrections={p.Corrections} firstMismatch={p.FirstMismatchTick} replayed={p.ReplayedTicks} longest={p.LongestReplay} ms={p.ReplayMilliseconds:F3} jolt={p.LargestJolt:F4} remote={remoteSamples} ended={ended} catchUps={p.CatchUps} caughtUp={p.CaughtUpTicks} inputsLost={InputsLost} resyncs={p.Resyncs} skipped={p.ResyncSkippedTicks} resyncMs={p.ResyncMilliseconds:F3} statesIgnored={p.StatesIgnored} checkpoint={Checkpoint}");
                if (quitWhenDone) StartCoroutine(QuitSoon());
            }
            else if (started && quitWhenDone && timeoutSeconds > 0f && !Finished && !gaveUp && Time.realtimeSinceStartup - connectedAt > timeoutSeconds)
            {
                gaveUp = true;
                ClientPredictor p = predictor;
                Debug.LogError($"RACE-CLIENT-TIMEOUT neither the server's end nor a comparison with its checkpoint for tick {targetTicks} after {timeoutSeconds:F0} s (checkpoint {(checkpoint == null ? "not received" : "received")}, the client at tick {game.Tick}, newest server state taken {p.LastComparedTick}, resyncs {p.Resyncs}, corrections {p.Corrections}, remote {remoteSamples}).", this);
                StartCoroutine(QuitSoon());
            }
        }

        // The predictor broke (a state or the server's end could not be taken, or the run was restarted). No tick may run on it
        // again: each would throw, and an input for a tick the server already has would be sent a second time. So the run is
        // held paused, the fault is told once, and with quitWhenDone the process ends as on a timeout. Safe to call every frame.
        private void HaltOnFault()
        {
            if (game.IsRunning) game.TogglePause();
            if (faultReported) return;
            faultReported = true;
            Debug.LogError($"RACE-CLIENT-FAULT {predictor.FaultReason}", this);
            if (quitWhenDone) StartCoroutine(QuitSoon());
        }

        // A moment for the last messages to leave before the process ends.
        private System.Collections.IEnumerator QuitSoon()
        {
            yield return new WaitForSecondsRealtime(1f);
            Disconnect();
            yield return null;
            Application.Quit();
        }

        private void FixedUpdate()
        {
            if (!started) return;
            // A paused run can be resumed from the keyboard (ChainRushGame.Update), so a broken one is held every tick.
            if (predictor.Faulted)
            {
                HaltOnFault();
                return;
            }
            // The network has been read, and the ticks of a long frame come now. The game's own FixedUpdate may have run one first.
            if (predictor.HasHeldState) TakeState(null);
            ResendLastInputs();
            // After the last tick stop the game; a correction near the end puts the run back to going, so check every tick.
            if (predictor.LastInputTick >= targetTicks && game.IsRunning)
            {
                game.TogglePause();
                if (!paused) Debug.Log($"RACE-CLIENT reached tick {targetTicks}.");
                paused = true;
            }
        }

        private void OnDestroy()
        {
            if (game != null)
            {
                game.CountdownFinished -= OnCountdownFinished;
                game.ManualStart = true;
            }
            predictor?.Detach();
            RaceNetwork.Destroy(manager);
        }
    }
}
