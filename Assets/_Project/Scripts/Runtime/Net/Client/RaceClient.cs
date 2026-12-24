using System;
using System.Collections;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Track;
using UnityEngine.SceneManagement;
using ProtoHarness.ChainRush.Race;
using System.Collections.Generic;
using System.IO;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Visuals;
using ProtoHarness.Net.Protocol;
using ProtoHarness.Net.Server;
using Unity.Netcode;
using UnityEngine;

namespace ProtoHarness.Net.Client
{
    // The predicting side: on connection it queues a reliable race.hello for a place, then asks for time.
    // The server says what the race is (race.setup): it assembles that and answers race.ready. Once the server says who runs and
    // when the race starts (race.go) it counts down and
    // runs the game on its own controls (the keyboard cannot start or restart it: ManualStart off). It runs the ticks itself,
    // by the clock on the wall and not by FixedUpdate (SelfStepping off): it asks the server for its time all along
    // (race.time), and RaceClock says when to start for the inputs to arrive in time, how many ticks are owed after a frame
    // of any length, and, from the slack the server sends with every state, whether to run a little faster or slower. It
    // runs no further than ClientPredictor.MaxLead ticks past the newest server state. It sends every tick's controls to
    // the server through a DelayedSender (unreliably, with those of the ticks before them, so a lost message costs nothing),
    // and hands the server's states for this racer to ClientPredictor, which corrects the game when they
    // disagree, or puts it on the server's tick when it has fallen behind (DESIGN.md P3). Each other racer has its own
    // RemoteInterpolator and optional RemoteGhost. States and positions come unreliably: what is lost or late is done
    // without. After `targetTicks` ticks it stops sending. It is Finished once the server has said that this racer's run
    // ended within those ticks (race.end), or once the server's checkpoint, its state for the last of them, sent reliably
    // (race.checkpoint), has been held against what was predicted; a server run without a checkpoint gives only the end.
    // A state or an end the predictor cannot take (any exception from OnServerState or OnServerEnd), a restart (StartRun
    // called on the game mid-race), or a server silent for too long (SilenceSeconds) leaves it Faulted: the run is then stopped
    // for good (RACE-CLIENT-FAULT), not Finished. A connection that closes, or standings that say this racer left, are no fault:
    // the client is out of the race (LeftRace, LeftBecause, RACE-CLIENT-LEFT), its run stands still and it sends nothing
    // more, but what it had Finished before stays. The standings the
    // server sends (race.standings) are kept as they come (Standings, You), and so is the order of the racers still running
    // (race.order: Order, OrderTick); they only tell, the run never reads them. With showRemote they are drawn
    // (RaceStandingsView), and the standings hide each ghost when that racer ends or leaves.
    // Its Update comes after the game's own, which reads the controls, and before the components that draw the runner.
    [DefaultExecutionOrder(50)]
    public sealed class RaceClient : MonoBehaviour
    {
        // How often the server is asked for its clock, in seconds.
        private const double TimeRequestSeconds = 0.25d;
        // Without a word from the server for this long the race is lost. A run that waits for the server at its lead limit
        // would never get to the predictor's own limit, a history that is full (ClientPredictor.Window).
        private const double SilenceSeconds = 10d;
        // The most one frame adds to the silence: when this process stood still, it was not the server that was silent.
        private const double SilenceFrameSeconds = 0.5d;
        // How long the last messages get to leave before the process ends after a fault, a timeout or leaving the race.
        private const float QuitSeconds = 1f;

        // Why this client is out of the race when the server gave none of its reasons (RaceServer.IsDisconnectReason): the
        // connection closed, or was never made; or the server's standings say that this racer left.
        public const string ConnectFailedReason = "race.connect-failed";
        public const string ConnectionLostReason = "race.connection-lost";
        public const string LeftReason = "race.left";
        public const string UnknownContentReason = "race.unknown-content";
        public const string ContentMismatchReason = "race.content-mismatch";
        public const string LoadFailedReason = "race.load-failed";

        private RaceCatalog catalog;
        private RaceWorldLoader loader;
        private RoundSetup setup;
        private RunnerProfile[] runnerProfiles;
        private bool ready;
        internal bool NeverReady { get; set; }
        public uint Round => setup.Round;
        public int RunningMask { get; private set; }

        private ChainRushGame game;
        private IInputSource live;
        private byte[] hello;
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
        private float staySeconds;
        private float connectedAt;
        private bool gaveUp;
        // The process is about to end (QuitSoon).
        private bool quitting;
        // This client closes the connection itself: Netcode reports that like any other end of one.
        private bool closing;
        private bool faultReported;
        private NetworkManager manager;
        private ClientPredictor predictor;
        private DelayedSender delayed;
        private RemoteInterpolator[] remotes;
        private RemoteGhost[] ghosts;
        private readonly RaceClock clock = new RaceClock();
        private bool started;
        private double nextTimeRequestAt;
        // Messages that had no connection to go to: the first is logged, all are counted.
        private long undelivered;
        // What Begin found, to be put back.
        private bool began;
        private bool ranInBackground;
        private bool steppedItself;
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
        // When the race starts, by the server's clock (the go says it).
        private double serverStartsAt;
        private bool runStarted;
        private bool earlyStateTold;
        // When the go came, and whether the countdown has said that it cannot go on (WaitForStart).
        private double goAt;
        private bool noClockTold;
        private bool leadCappedTold;
        // How long no server state has come while the run was going, as far as this process was there to hear it.
        private double silentSeconds;
        // The newest tick the server is known to have run, also past the target, where its states are not taken.
        private int serverReached;
        private double lastFrameAt;
        // The server's end has come, also one past the target ticks: no more states will.
        private bool endHeard;
        // The ticks this drives, counted also while the run stands (paused, or over).
        private long driverTicks;
        // The server's checkpoint as it came (null before), kept until this client has run its tick, and what the comparison said.
        private byte[] checkpoint;
        private bool checkpointCompared;
        private ClientPredictor.HistoryCheck checkpointResult;
        // The controls of the newest ticks, oldest first and without a gap: what an input message carries.
        private readonly TickInput[] recentInputs = new TickInput[RaceWire.MaxInputs];
        private int recentCount;
        private int recentNewest;
        // The newest message, when it was first sent (driverTicks), and, once no later one will follow it, how many times it is
        // still to be sent again; resendsFor is the tick that was last decided for (0: none).
        private byte[] lastInputs;
        private int resendsLeft;
        private int resendsFor;
        private long lastInputsAt;
        private int inputsLost;

        public ClientPredictor Predictor => predictor;
        // True once this client is in the running mask and the countdown has begun.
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
        // Before setup a protocol-valid number has no sample or ghost yet. The local slot stays empty.
        private void CheckRacer(int racer)
        {
            if (racer < 0 || racer >= (Round == 0 ? RoundSetup.MaxRacers : setup.Count))
                throw new ArgumentOutOfRangeException(nameof(racer));
        }

        public RemoteInterpolator RemoteOf(int racer)
        {
            CheckRacer(racer);
            return remotes?[racer];
        }

        public RemoteGhost GhostOf(int racer)
        {
            CheckRacer(racer);
            return ghosts?[racer];
        }
        // The standings panel, or null when the client was made without one (as the ghost).
        public RaceStandingsView StandingsView { get; private set; }
        public bool Connected => started;
        // True once this client is out of the race without a fault of its prediction: the connection is closed, not by itself
        // (Disconnect), or the server's standings say that it left. When Finished is true as well its race was over before,
        // and the result stands.
        public bool LeftRace { get; private set; }
        // Why, once LeftRace: one of the server's codes (RaceServer.NotFilledReason and the others there),
        // connection failure, lost connection, departure, unknown content, content mismatch or failed load.
        public string LeftBecause { get; private set; }
        // How many positions of all other racers were taken (not those that came late or twice).
        public int RemoteSamples => remoteSamples;
        // How many input messages were lost on purpose (Configure's lossRate).
        public int InputsLost => inputsLost;
        // The ticks this client owed by the clock and never ran: more than a standstill can be made up for, or time the server
        // lost (RaceClock.DroppedTicks).
        public double DroppedTicks => clock.DroppedTicks;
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

        // Raised for every position of another racer that is taken: the racer, the tick, the position (before it is drawn).
        public event Action<int, int, Vector3> RemoteReceived;

        // Raised for every server state that comes, in the order they come, with its tick and the input slack the server then
        // had for this client (ServerInputBuffer.Slack).
        public event Action<int, int> SlackReceived;

        // timeoutSeconds: with quitWhenDone, how long after connecting the client waits for the server's end or its checkpoint
        // before it gives up and ends the process (0 = forever). Both are sent reliably, so a timeout means something did not
        // arrive, or that the server was not told to send a checkpoint for tick `targetTicks`.
        // lossRate: for tests, the share of the input messages and time requests that is lost (0 to 1).
        // staySeconds: with quitWhenDone, how long the process stays connected after it is done (RACE-CLIENT-DONE).
        public void Configure(ChainRushGame game, IInputSource live, string address, ushort port, double delaySeconds, double jitterSeconds, int seed, int targetTicks, bool showRemote, bool quitWhenDone, float timeoutSeconds = 0f, double lossRate = 0d, float staySeconds = 1f, string password = null)
        {
            this.game = game != null ? game : throw new ArgumentNullException(nameof(game));
            ConfigureConnection(live, address, port, delaySeconds, jitterSeconds, seed, targetTicks, showRemote, quitWhenDone, timeoutSeconds, lossRate, staySeconds, password);
        }

        public void Configure(RaceCatalog catalog, IInputSource live, string address, ushort port, double delaySeconds, double jitterSeconds, int seed, int targetTicks, bool showRemote, bool quitWhenDone, float timeoutSeconds = 0f, double lossRate = 0d, float staySeconds = 1f, string password = null)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (!catalog.TryValidate(out string error)) throw new ArgumentException(error, nameof(catalog));
            this.catalog = catalog;
            ConfigureConnection(live, address, port, delaySeconds, jitterSeconds, seed, targetTicks, showRemote, quitWhenDone, timeoutSeconds, lossRate, staySeconds, password);
        }

        private void ConfigureConnection(IInputSource live, string address, ushort port, double delaySeconds, double jitterSeconds, int seed, int targetTicks, bool showRemote, bool quitWhenDone, float timeoutSeconds, double lossRate, float staySeconds, string password)
        {
            hello = RaceWire.EncodeHello(password);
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
            // NaN fails the comparison.
            if (!(staySeconds >= 0f)) throw new ArgumentOutOfRangeException(nameof(staySeconds), staySeconds, "The time to stay must be zero or more.");
            this.timeoutSeconds = timeoutSeconds;
            this.staySeconds = staySeconds;
            this.lossRate = lossRate;
        }

        public void Begin()
        {
            if (game == null && catalog == null) throw new InvalidOperationException("RaceClient: call Configure before Begin.");
            if (catalog != null) DontDestroyOnLoad(gameObject);
            else BindGame();
            delayed = new DelayedSender(SendToServer, delaySeconds, jitterSeconds, lossRate, seed);
            began = true;
            ranInBackground = Application.runInBackground;
            Application.runInBackground = true;
            manager = RaceNetwork.Create(address, port);
            manager.OnClientConnectedCallback += OnConnected;
            manager.OnClientDisconnectCallback += OnDisconnected;
            if (!manager.StartClient()) throw new InvalidOperationException($"RaceClient: could not start a client for {address}:{port}.");
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.SetupMessage, OnSetup);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.TimeMessage, OnTime);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.StateMessage, OnState);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.EndMessage, OnEnd);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.RemoteMessage, OnRemote);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.StandingsMessage, OnStandings);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.OrderMessage, OnOrder);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.GoMessage, OnGo);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.CheckpointMessage, OnCheckpoint);
        }

        private void BindGame()
        {
            predictor = new ClientPredictor(game, live, targetTicks);
            predictor.InputConsumed += OnInputConsumed;
            // The server says when the run starts (race.go); the keyboard and the HUD may not start or restart it.
            game.ManualStart = false;
            steppedItself = game.SelfStepping;
        }

        private void CreateRemotes(int[] slots)
        {
            remotes = new RemoteInterpolator[setup.Count];
            RunnerTilt tilt = null;
            float settled = 0f;
            if (showRemote)
            {
                tilt = game.Player.GetComponent<RunnerTilt>();
                if (tilt == null) throw new InvalidOperationException("RaceClient: missing RunnerTilt for remote models.");
                settled = game.Player.transform.position.y - game.Circuit.StartPose(setup.Count, slots[setup.You]).position.y;
                ghosts = new RemoteGhost[setup.Count];
            }
            for (int i = 0; i < setup.Count; i++)
            {
                if (i == setup.You) continue;
                remotes[i] = new RemoteInterpolator();
                if (!showRemote) continue;
                RunnerProfile profile = runnerProfiles != null ? runnerProfiles[i] : null;
                // A runner is put a little above its slot and settles onto the road (TakeGrid has just done that to this one). The
                // others stand as far down, so none hangs in the air until its first message.
                Pose startPose = game.Circuit.StartPose(setup.Count, slots[i]);
                startPose.position.y += settled;
                ghosts[i] = gameObject.AddComponent<RemoteGhost>();
                ghosts[i].Initialize(remotes[i], tilt.Body, profile, startPose);
                if (profile != null) Debug.Log($"RACE-CLIENT-REMOTE racer={i} runner={profile.name}");
                // Only a client made without a catalog: it knows no runner but its own.
                else Debug.LogWarning($"RACE-CLIENT-REMOTE racer={i}: this client has no catalog to find its runner in, so it is drawn as this client's own.");
            }
            if (showRemote)
            {
                StandingsView = gameObject.AddComponent<RaceStandingsView>();
                StandingsView.Initialize(this);
            }
        }

        private void CancelLoad()
        {
            loader?.Cancel();
            loader = null;
        }

        private void Reject(string reason)
        {
            Leave(reason);
            Disconnect();
        }

        private void OnSetup(ulong sender, FastBufferReader reader)
        {
            if (closing || LeftRace || faultReported) return;
            if (Round != 0) throw new InvalidDataException("RaceClient: a second setup.");
            try
            {
                if (reader.Length - reader.Position > RoundSetup.MaxBytes) throw new InvalidDataException("Oversized setup.");
                setup = RoundSetup.Decode(RaceNetwork.Read(reader));
            }
            catch (Exception e)
            {
                ProtocolFault($"the server's setup could not be read: {e.GetType().Name}");
                throw;
            }

            if (catalog == null)
            {
                var runner = setup.Runner(setup.You);
                var profile = game.Player.Profile;
                if (game.Circuit.Definition.name != setup.TrackId || profile == null || profile.name != runner.Id)
                    Reject(UnknownContentReason);
                else if (TrackHash.Compute(game.Circuit.Definition) != setup.TrackHash || profile.StatsHash() != runner.StatsHash
                    || game.Player.SpeedClassScale != SpeedScale.Of(setup.Speed)) Reject(ContentMismatchReason);
                else
                {
                    var profiles = new RunnerProfile[setup.Count];
                    for (int i = 0; i < setup.Count; i++)
                        if (string.Equals(setup.Runner(i).Id, profile.name, StringComparison.Ordinal)) profiles[i] = profile;
                    runnerProfiles = profiles;
                    TakeGrid();
                }
                return;
            }
            if (!catalog.TryFindTrack(setup.TrackId, out var track, out string title))
            {
                Reject(UnknownContentReason);
                return;
            }
            if (TrackHash.Compute(track) != setup.TrackHash)
            {
                Reject(ContentMismatchReason);
                return;
            }
            var catalogProfiles = new RunnerProfile[setup.Count];
            for (int i = 0; i < setup.Count; i++)
            {
                var runner = setup.Runner(i);
                if (!catalog.TryFindRunner(runner.Id, out var profile))
                {
                    Reject(UnknownContentReason);
                    return;
                }
                if (profile.StatsHash() != runner.StatsHash)
                {
                    Reject(ContentMismatchReason);
                    return;
                }
                catalogProfiles[i] = profile;
            }
            runnerProfiles = catalogProfiles;
            RunnerProfile own = catalogProfiles[setup.You];
            loader = new RaceWorldLoader();
            StartCoroutine(LoadWorld(loader, new RaceSetup(track, title, "", RaceMode.Multi, setup.Speed, own, keepRecord: false)));
        }

        private IEnumerator LoadWorld(RaceWorldLoader current, RaceSetup race)
        {
            RaceWorld assembled = null;
            yield return RaceBootstrap.Assemble(current, race, new LoadSceneParameters(LoadSceneMode.Single), this, world => assembled = world,
                () => loader != current);
            if (current != loader || closing || LeftRace) yield break;
            loader = null;
            if (assembled == null)
            {
                Reject(LoadFailedReason);
                yield break;
            }
            game = assembled.Game;
            TakeGrid();
        }

        private void TakeGrid()
        {
            try
            {
                if (predictor == null) BindGame();
                game.SetInputSource(predictor);
                game.ReturnToStart();
                int[] slots = StartGrid.Assign(setup.Count, setup.GridSeed);
                int slot = slots[setup.You];
                game.Circuit.UseStartSlot(setup.Count, slot);
                game.ReturnToStart();
                CreateRemotes(slots);
                ApplyGhostStatus();
                Debug.Log($"RACE-CLIENT-SETUP round={Round} racer={setup.You} track={game.Circuit.Definition.name} speed={setup.Speed} runner={game.Player.Profile.name} slot={slot}");
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                Reject(LoadFailedReason);
                return;
            }
            if (NeverReady) return;
            ready = true;
            delayed.Send(RaceNetwork.ReadyMessage, true, RaceWire.EncodeReady(Round), Time.realtimeSinceStartupAsDouble);
        }

        private void ProtocolFault(string reason)
        {
            predictor?.Break(reason);
            HaltOnFault(reason);
            Disconnect();
        }

        private bool Current(byte[] bytes) => !closing && !LeftRace && Round != 0 && RaceWire.RoundOf(bytes) == Round;

        // Closes the connection (the server notices when its client leaves). The run stands still from here on, and nothing is
        // told: whoever calls this knows.
        public void Disconnect()
        {
            CancelLoad();
            if (manager == null) return;
            // Update tells of no fault once this is closing. One that came after this client had left is none of the race's.
            if (predictor != null && predictor.Faulted && !LeftRace) HaltOnFault();
            closing = true;
            if (manager.IsListening) manager.Shutdown();
        }

        // The connection is closed, or could not be made. Netcode shuts the manager down right after this, so the reason is read
        // here. What the server sent before it closed the connection has been taken already. A server that gives no reason
        // leaves a text of Netcode's own there, and any other text is not this server's either: neither is repeated. How the
        // transport saw it end is told instead (NetworkManager.DisconnectEvent, one of a few names).
        private void OnDisconnected(ulong id)
        {
            if (closing) return;
            string reason = manager.DisconnectReason;
            if (RaceServer.IsDisconnectReason(reason)) Leave(reason);
            else Leave(started ? ConnectionLostReason : ConnectFailedReason, $" event={manager.DisconnectEvent}");
        }

        // Out of the race, and not by a fault: told once. A countdown is taken back, a run stands still (Hold). A prediction that
        // broke before is what ended this client's race, so that is told, if it has not been yet, and this is not.
        private void Leave(string reason, string detail = "")
        {
            if (LeftRace) return;
            if (predictor != null && predictor.Faulted)
            {
                HaltOnFault();
                return;
            }
            CancelLoad();
            LeftRace = true;
            LeftBecause = reason;
            string line = $"RACE-CLIENT-LEFT reason={reason} connected={started} tick={(game != null ? game.Tick : 0)} finished={Finished}{detail}";
            if (started) Debug.Log(line);
            else Debug.LogWarning(line + ": there never was a connection to the server.", this);
            Hold();
            // Once Finished the process ends by that (Update), after its stay.
            if (quitWhenDone && !Finished) QuitAfter(QuitSeconds);
        }

        // Runs between ticks. A paused run can be resumed from the keyboard (ChainRushGame.Update), so a client that is out of the
        // race calls it every frame.
        private void Hold()
        {
            if (game == null) return;
            if (goReceived && !runStarted && game.IsCountingDown) game.ReturnToStart();
            else if (game.IsRunning) game.TogglePause();
        }

        // Connected: the hello goes out, and the run waits for the setup, the assembly and the go. Meanwhile the server is asked
        // for its clock (AskForTime).
        private void OnConnected(ulong id)
        {
            if (started) return;
            delayed.Send(RaceNetwork.HelloMessage, true, hello, Time.realtimeSinceStartupAsDouble);
            started = true;
            connectedAt = Time.realtimeSinceStartup;
            Debug.Log($"RACE-CLIENT connected as {id}; waiting for setup.");
        }

        // Asks the server for its clock, unreliably: a lost request is made up for by the next. After a standstill one is sent,
        // not all that were missed.
        private void AskForTime(double now)
        {
            if (now < nextTimeRequestAt || !manager.IsConnectedClient) return;
            nextTimeRequestAt = now + TimeRequestSeconds;
            delayed.Send(RaceNetwork.TimeMessage, false, RaceWire.EncodeTimeRequest(now), now);
        }

        private void OnTime(ulong sender, FastBufferReader reader)
        {
            RaceWire.DecodeTimeAnswer(RaceNetwork.Read(reader), out double sentAt, out double serverTime);
            clock.AddSample(sentAt, serverTime, Time.realtimeSinceStartupAsDouble);
        }

        // Every racer that will run is ready: count down to the start the go names (WaitForStart), a time by the server's clock, so that a
        // go that took long does not make this client late. The server starts then, with or without this client's inputs. A
        // second go is a bug and throws (Netcode logs it).
        private void OnGo(ulong sender, FastBufferReader reader)
        {
            if (LeftRace || closing) return;
            byte[] payload = RaceNetwork.Read(reader);
            int racers;
            int mask;
            int slackTarget;
            double startsAt;
            try
            {
                if (!Current(payload)) return;
                racers = RaceWire.DecodeGo(payload, out _, out mask, out slackTarget, out startsAt);
                if (racers != setup.Count) throw new InvalidDataException("Go and setup disagree on racer count.");
                if ((mask & (1 << setup.You)) == 0)
                {
                    Reject(RaceServer.NotReadyReason);
                    return;
                }
                if (!ready) throw new InvalidDataException("Go before ready.");
            }
            catch (Exception e)
            {
                // As in OnEnd: it comes once, and without it this client never starts. The exception goes on to Netcode.
                ProtocolFault($"the server's go could not be read: {e.GetType().Name}: {e.Message}");
                throw;
            }
            if (goReceived) throw new InvalidDataException($"RaceClient: a second go (for {racers} racers).");
            RunningMask = mask;
            goReceived = true;
            goAt = Time.realtimeSinceStartupAsDouble;
            serverStartsAt = startsAt;
            clock.SlackTarget = slackTarget;
            game.SelfStepping = false;
            game.ShowCountdown(ChainRushGame.CountdownSeconds);
            Debug.Log($"RACE-CLIENT-GO {racers} racers; counting down to {startsAt:F3} s by the server's clock, input slack {slackTarget} ticks.");
        }

        // Shows what is left of the countdown and starts the run when it is over: earlier than the server does, by the time an
        // input takes to get there and the slack it is to have (RaceClock.FirstTickAt). Without a time sample nobody knows how
        // much is left, so the count stands until there is one, or until a server state says that the race is on (OnState);
        // when it has stood for as long as it should have taken, that is told once.
        private void WaitForStart(double now)
        {
            double left = ChainRushGame.CountdownSeconds;
            if (clock.HasEstimate)
            {
                double firstTickAt = clock.FirstTickAt(serverStartsAt);
                left = firstTickAt - now;
                if (left <= 0d)
                {
                    StartRun(firstTickAt, now);
                    return;
                }
            }
            else if (!noClockTold && now - goAt >= ChainRushGame.CountdownSeconds)
            {
                noClockTold = true;
                Debug.LogWarning($"RACE-CLIENT there is no answer about the server's clock {now - goAt:F1} s after the go; the countdown stands until one comes, or a server state.", this);
            }
            game.ShowCountdown((float)Math.Min(left, ChainRushGame.CountdownSeconds));
        }

        // Something of the server's run is here before this client's has started: it is late, or its clock was wrong. The run
        // starts at once, with the ticks it should have run by now, and the server's state does the rest.
        private void StartLate()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            StartRun(clock.HasEstimate ? Math.Min(clock.FirstTickAt(serverStartsAt), now) : now, now);
        }

        // Runs between ticks. The ticks are owed from `firstTickAt` on.
        private void StartRun(double firstTickAt, double now)
        {
            runStarted = true;
            lastFrameAt = now;
            clock.Start(firstTickAt);
            game.StartRun();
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
            lastInputs = RaceWire.EncodeInputs(Round, tick, recentInputs, recentCount);
            lastInputsAt = driverTicks;
            // This message repeats what an earlier one was being sent again for (a correction put an ended run back to going).
            resendsLeft = 0;
            SendLastInputs();
        }

        private void SendLastInputs()
        {
            // The time requests go through the same sender, and their losses are not the inputs'.
            int lost = delayed.Lost;
            delayed.Send(RaceNetwork.InputMessage, false, lastInputs, Time.realtimeSinceStartupAsDouble);
            inputsLost += delayed.Lost - lost;
        }

        // After the target tick, or the tick that ended this client's own run, no later message repeats the last ticks'
        // controls, so the last message is sent again itself: once a driver tick, as long as later ticks would have repeated it.
        // Not in the tick that first sent it, so that a short outage does not take two at once. Once the server's end is here it
        // has no more use for them.
        private void ResendLastInputs()
        {
            if (recentCount == 0 || predictor.ServerEnded) return;
            bool last = recentNewest >= targetTicks || game.HasFinished || game.HasFailed;
            if (last && resendsFor != recentNewest)
            {
                resendsFor = recentNewest;
                resendsLeft = RaceWire.MaxInputs - 1;
            }
            if (resendsLeft == 0 || driverTicks <= lastInputsAt) return;
            resendsLeft--;
            SendLastInputs();
        }

        private void SendToServer(string name, bool reliable, byte[] bytes)
        {
            // Netcode has nobody to send to any more once the connection is closed, from either side; what was still held back
            // for the delay ends here.
            if (!manager.IsConnectedClient)
            {
                undelivered++;
                if (undelivered == 1) Debug.Log($"RACE-CLIENT {name} dropped: there is no connection any more. Later messages are dropped without a word.");
                return;
            }
            RaceNetwork.Send(manager, name, NetworkManager.ServerClientId, reliable, bytes);
        }

        // Runs between ticks (the network update), never inside StepTick. A state for a tick this client has not reached waits for
        // the rest of what came with it and for the ticks this client owes (TakeState, from Update).
        private void OnState(ulong sender, FastBufferReader reader)
        {
            byte[] message = RaceNetwork.Read(reader);
            // Told once already (HaltOnFault); the server's states keep coming until this client leaves.
            if (predictor == null || predictor.Faulted || LeftRace || closing) return;
            if (!goReceived)
            {
                // The go is reliable, so it is still on its way; the race can be joined at any state after it (StartLate).
                if (!earlyStateTold) Debug.Log("RACE-CLIENT a server state came before the go; states are ignored until it is here.");
                earlyStateTold = true;
                return;
            }
            byte[] payload;
            int slack;
            int serverTick;
            try
            {
                if (!Current(message)) return;
                payload = RaceWire.DecodeState(message, out _, out slack);
                serverTick = SimSnapshotCodec.TickOf(payload);
            }
            catch (Exception e)
            {
                // As in OnEnd: a state that cannot be read breaks the prediction, and the exception goes on to Netcode.
                predictor.Break($"a server state could not be read (the client at tick {game.Tick}): {e.GetType().Name}: {e.Message}");
                HaltOnFault();
                throw;
            }
            silentSeconds = 0d;
            serverReached = Math.Max(serverReached, serverTick);
            if (!runStarted) StartLate();
            clock.AddSlack(slack);
            SlackReceived?.Invoke(serverTick, slack);
            // The server's run goes on past the target without this client's controls, so those states are not compared.
            if (serverTick > targetTicks) return;
            // One the client has not reached is only held, so this is never a resynchronization.
            TakeState(payload, Time.realtimeSinceStartupAsDouble);
        }

        // Gives the predictor a state that came, or with null the one it holds. `now` is the time the ticks owed are counted to.
        private void TakeState(byte[] payload, double now)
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
            if (predictor.Resyncs == resyncs) return;
            // The run is where the clock wants it, whatever was owed before. The state came in this frame, so what this frame
            // has taken since it began, the resynchronization itself too, is owed from the next on.
            clock.Rebase(now);
            Debug.Log($"RACE-CLIENT-RESYNC at tick {clientTick}: the server was at tick {predictor.LastComparedTick}; now at tick {game.Tick} ({predictor.ResyncMilliseconds - resyncMilliseconds:F3} ms).");
        }

        // The server's state for the last tick, sent once and reliably, so that finishing does not hang on one unreliable
        // message. It is compared and never restored; it can come before this client has run that tick, so it is kept until
        // then (CompareCheckpoint). One for another tick means the server was started for another number of ticks, and a second
        // one is a bug; both throw (Netcode logs it).
        private void OnCheckpoint(ulong sender, FastBufferReader reader)
        {
            if (LeftRace) return;
            byte[] message = RaceNetwork.Read(reader);
            if (!Current(message) || !goReceived) return;
            byte[] payload = RaceWire.DecodeCheckpoint(message, out _);
            int tick = SimSnapshotCodec.TickOf(payload);
            if (tick != targetTicks) throw new InvalidDataException($"RaceClient: a checkpoint for tick {tick}, but this client's last tick is {targetTicks}.");
            if (checkpoint != null) throw new InvalidDataException($"RaceClient: a second checkpoint for tick {tick}.");
            checkpoint = payload;
            serverReached = Math.Max(serverReached, tick);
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
            if (LeftRace) return;
            byte[] payload = RaceNetwork.Read(reader);
            byte[] endedState;
            RaceWire.EndReason reason;
            int tick;
            try
            {
                if (!Current(payload) || !goReceived) return;
                endedState = RaceWire.DecodeEnd(payload, out _, out reason);
                tick = SimSnapshotCodec.TickOf(endedState);
            }
            catch (Exception e)
            {
                // It comes once: without it this client would run on after the server's run is over. The exception goes on to Netcode.
                // While the race is still being assembled there is neither a game nor a prediction to break.
                if (predictor == null)
                {
                    ProtocolFault($"the server's end could not be read (before the race was assembled): {e.GetType().Name}: {e.Message}");
                    throw;
                }
                predictor.Break($"the server's end could not be read (the client at tick {game.Tick}): {e.GetType().Name}: {e.Message}");
                HaltOnFault();
                throw;
            }
            endHeard = true;
            serverReached = Math.Max(serverReached, tick);
            if (!runStarted && !predictor.Faulted) StartLate();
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
                // Update can run a tick on the broken prediction and send an input the server already has.
                if (predictor.Faulted) HaltOnFault();
            }
            Debug.Log($"RACE-CLIENT the server's run ended: {reason} at tick {tick} (corrected {corrected}).");
        }

        // The server sends this racer's own end before any standings that hold it, on the same ordered queue. So an end
        // within the target ticks that the predictor did not take, or took differently, is a bug and throws (Netcode logs it).
        // A broken predictor is not checked: its end may never have been taken. Standings that say this racer left are taken like
        // any others, and then this client is out of the race, as when the connection closes.
        private void OnStandings(ulong sender, FastBufferReader reader)
        {
            byte[] payload = RaceNetwork.Read(reader);
            if (!Current(payload)) return;
            RaceStandings.Entry[] entries = RaceWire.DecodeStandings(payload, out _, out int racer);
            if (racer != setup.You || entries.Length != setup.Count) throw new InvalidDataException("Standings disagree with setup.");
            if (you >= 0 && (racer != you || entries.Length != standings.Length))
                throw new InvalidDataException($"RaceClient: standings for racer {racer} of {entries.Length}, but earlier ones were for racer {you} of {standings.Length}.");
            RaceStandings.Entry own = entries[racer];
            bool ended = own.Status == RaceStandings.Status.Finished || own.Status == RaceStandings.Status.Failed;
            if (ended && own.EndTick <= targetTicks && predictor != null && !predictor.Faulted)
            {
                RaceWire.EndReason reason = own.Status == RaceStandings.Status.Finished ? RaceWire.EndReason.Finished : RaceWire.EndReason.Failed;
                if (!predictor.ServerEnded || predictor.EndTick != own.EndTick || predictor.EndReason != reason)
                    throw new InvalidDataException($"RaceClient: the standings say racer {racer} ended {reason} at tick {own.EndTick}, but the end this client took was {(predictor.ServerEnded ? $"{predictor.EndReason} at tick {predictor.EndTick}" : "none")}.");
            }
            standings = entries;
            you = racer;
            standingsReceived++;
            Debug.Log($"RACE-CLIENT-STANDINGS you={racer} {RaceStandings.Describe(entries)}");
            ApplyGhostStatus();
            if (own.Status == RaceStandings.Status.Left) Leave(LeftReason);
        }

        private void ApplyGhostStatus()
        {
            if (ghosts == null || standings == null) return;
            for (int other = 0; other < ghosts.Length; other++)
            {
                RemoteGhost ghost = ghosts[other];
                if (ghost == null || !ghost.Visible) continue;
                RaceStandings.Status status = standings[other].Status;
                if (status == RaceStandings.Status.Finished || status == RaceStandings.Status.Failed || status == RaceStandings.Status.Left)
                {
                    ghost.Hide();
                    Debug.Log($"RACE-CLIENT-GHOST hidden: racer {other} {RaceStandings.Describe(standings[other])}");
                }
            }
        }

        // The server sends the standings of a race before any order (a racer's start is in the standings first), so an order
        // for a different number of racers than the standings or the order before it is a bug and throws (Netcode logs it).
        private void OnOrder(ulong sender, FastBufferReader reader)
        {
            byte[] payload = RaceNetwork.Read(reader);
            if (!Current(payload)) return;
            int[] places = RaceWire.DecodeOrder(payload, out _, out int tick);
            int expected = setup.Count;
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
            if (!Current(payload) || !goReceived) return;
            RemoteState state = RaceWire.DecodeRemote(payload, out _, out int racer, out int tick);
            if (racer >= setup.Count || racer == setup.You) throw new InvalidDataException("Invalid remote racer.");
            if (!remotes[racer].Add(tick, state)) return;
            remoteSamples++;
            RemoteReceived?.Invoke(racer, tick, state.Position);
        }

        // One frame: what is due goes out, then the ticks this client owes, and only then the server state that is ahead of it,
        // so that a standstill shorter than the owed ticks can make up for needs no resynchronization.
        private void Update()
        {
            // Begin has not been called.
            if (!began) return;
            // Out of the race: no tick, no message, no silence and no timeout any more. Its end may have come right before.
            if (LeftRace || closing)
            {
                Hold();
                if (Finished) ReportDone();
                return;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (started) AskForTime(now);
            delayed.Pump(now);
            if (predictor == null)
            {
                if (started && quitWhenDone && timeoutSeconds > 0f && !gaveUp && Time.realtimeSinceStartup - connectedAt > timeoutSeconds)
                {
                    gaveUp = true;
                    Debug.LogError("RACE-CLIENT-TIMEOUT waiting for setup or assembly.", this);
                    QuitAfter(QuitSeconds);
                }
                return;
            }
            if (predictor.Faulted)
            {
                HaltOnFault();
                return;
            }
            if (goReceived && !runStarted) WaitForStart(now);
            if (runStarted)
            {
                CountSilence(now);
                // Broken by the silence: nothing more runs.
                if (predictor.Faulted) return;
                RunOwedTicks(now);
                TellTheLead();
                if (predictor.HasHeldState) TakeState(null, now);
                // After the last tick stop the game; a correction near the end puts the run back to going, so check every frame.
                if (game.IsRunning && game.Tick >= targetTicks)
                {
                    game.TogglePause();
                    if (!paused) Debug.Log($"RACE-CLIENT reached tick {targetTicks}.");
                    paused = true;
                }
            }
            CompareCheckpoint();
            if (Finished) ReportDone();
            else if (started && quitWhenDone && timeoutSeconds > 0f && !Finished && !gaveUp && Time.realtimeSinceStartup - connectedAt > timeoutSeconds)
            {
                gaveUp = true;
                ClientPredictor p = predictor;
                Debug.LogError($"RACE-CLIENT-TIMEOUT neither the server's end nor a comparison with its checkpoint for tick {targetTicks} after {timeoutSeconds:F0} s (checkpoint {(checkpoint == null ? "not received" : "received")}, the client at tick {game.Tick}, newest server state taken {p.LastComparedTick}, resyncs {p.Resyncs}, corrections {p.Corrections}, remote {remoteSamples}, dropped={DroppedTicks:F1}).", this);
                QuitAfter(QuitSeconds);
            }
        }

        // Done, once: the numbers of the race. Not after this client has told of a fault or that it gave up (it still has a moment
        // before the process ends): that is how its race went. With quitWhenDone the process stays connected a while (staySeconds) and ends.
        private void ReportDone()
        {
            if (reported || gaveUp || faultReported) return;
            reported = true;
            ClientPredictor p = predictor;
            // Always present, so a log without it is from a build that predates race.end.
            string ended = p.ServerEnded ? $"{p.EndReason}@{p.EndTick}" : "none";
            Debug.Log($"RACE-CLIENT-DONE compared={p.StatesCompared} corrections={p.Corrections} firstMismatch={p.FirstMismatchTick} replayed={p.ReplayedTicks} longest={p.LongestReplay} ms={p.ReplayMilliseconds:F3} jolt={p.LargestJolt:F4} remote={remoteSamples} ended={ended} catchUps={p.CatchUps} caughtUp={p.CaughtUpTicks} inputsLost={InputsLost} resyncs={p.Resyncs} skipped={p.ResyncSkippedTicks} resyncMs={p.ResyncMilliseconds:F3} statesIgnored={p.StatesIgnored} checkpoint={Checkpoint} dropped={DroppedTicks:F1}");
            if (quitWhenDone) QuitAfter(staySeconds);
        }

        // Breaks the prediction when the server has said nothing for SilenceSeconds. Any state counts, also one past the target;
        // after the server's end, or once this client is done, there is nothing more to hear.
        private void CountSilence(double now)
        {
            double passed = Math.Min(now - lastFrameAt, SilenceFrameSeconds);
            lastFrameAt = now;
            if (endHeard || Finished) return;
            silentSeconds += passed;
            if (silentSeconds < SilenceSeconds) return;
            predictor.Break($"no server state came for {SilenceSeconds:F0} s (the client at tick {game.Tick}, the newest server state for tick {predictor.NewestServerTick}).");
            HaltOnFault();
        }

        // Runs the ticks the clock says are owed, one after another, as far as the client may get ahead of the newest state the
        // server has sent (also one that waits, HasHeldState, or that is past the target and not taken); those past that stay
        // owed. While the run stands, at the target, over or paused, the time goes by all the same.
        private void RunOwedTicks(double now)
        {
            clock.Advance(now);
            int limit = Math.Max(predictor.NewestServerTick, serverReached) + ClientPredictor.MaxLead;
            while (clock.TickDue)
            {
                bool runs = game.IsRunning && game.Tick < targetTicks;
                if (runs && game.Tick >= limit)
                {
                    clock.HoldBack();
                    return;
                }
                clock.TakeTick();
                driverTicks++;
                if (runs) game.StepTick();
                ResendLastInputs();
            }
        }

        // The predictor is to go as far ahead as the messages take, should it have to resynchronize.
        private void TellTheLead()
        {
            if (!clock.HasEstimate) return;
            predictor.SetResyncLead(clock.ResyncLead);
            if (leadCappedTold || !clock.LeadIsCapped) return;
            leadCappedTold = true;
            Debug.LogWarning($"RACE-CLIENT the connection is slow: with a round trip of {clock.RoundTripSeconds * 1000d:F0} ms an input slack of {clock.SlackTarget} ticks takes a lead of more than {ClientPredictor.MaxLead} ticks. Some inputs will come late.", this);
        }

        // The predictor broke (a state or the server's end could not be taken, the server fell silent, or the run was
        // restarted). No tick may run on it
        // again: each would throw, and an input for a tick the server already has would be sent a second time. So the run is
        // held paused, the fault is told once, and with quitWhenDone the process ends as on a timeout. Safe to call every frame.
        private void HaltOnFault(string reason = null)
        {
            if (game != null && game.IsRunning) game.TogglePause();
            if (faultReported) return;
            faultReported = true;
            Debug.LogError($"RACE-CLIENT-FAULT {reason ?? predictor.FaultReason} dropped={DroppedTicks:F1}", this);
            if (quitWhenDone) QuitAfter(QuitSeconds);
        }

        // The first to ask is the one that counts.
        private void QuitAfter(float seconds)
        {
            if (quitting) return;
            quitting = true;
            StartCoroutine(QuitSoon(seconds));
        }

        // A moment for the last messages to leave before the process ends.
        private System.Collections.IEnumerator QuitSoon(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            Disconnect();
            yield return null;
            Application.Quit();
        }

        private void OnDestroy()
        {
            CancelLoad();
            closing = true;
            if (began) Application.runInBackground = ranInBackground;
            if (game != null)
            {
                game.ManualStart = true;
                if (began) game.SelfStepping = steppedItself;
            }
            predictor?.Detach();
            RaceNetwork.Destroy(manager);
        }
    }
}
