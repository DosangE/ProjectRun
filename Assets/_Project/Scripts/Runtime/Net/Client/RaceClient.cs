using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Flow.Multi;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.ChainRush.Visuals;
using ProtoHarness.Net.Protocol;
using ProtoHarness.Net.Server;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProtoHarness.Net.Client
{
    // The predicting side: on connection it queues a reliable race.hello for a place, then asks for time. In the waiting
    // room (race.room) it says which runner it wants and that it is ready (race.choice): at once, unless a player chooses.
    // The server says what the race is (race.setup): it assembles every racer's world in the server's field order
    // (its own world plus one isolated opponent world per other racer) and answers race.ready. Once the server says who
    // runs and when the race starts (race.go), it counts down and drives FieldPredictor by the wall clock (SelfStepping,
    // ManualStart and AllowPause off on every world). Every frame polls live controls once before stepping owed ticks,
    // sends recent inputs unreliably (with overlap), receives the server's unreliable whole-field broadcasts (race.field),
    // and applies only the newest after owed ticks. Rollback jumps ease out on each runner's visual model only
    // (RunnerTilt.AddVisualOffset, snapped on respawn), while simulation roots stay authoritative. Standings, order,
    // end and test checkpoints arrive reliably as before.
    [DefaultExecutionOrder(50)]
    public sealed class RaceClient : MonoBehaviour
    {
        // How often the server is asked for its clock, in seconds.
        private const double TimeRequestSeconds = 0.25d;
        // Without a word from the server for this long the race is lost.
        private const double SilenceSeconds = 10d;
        // The most one frame adds to the silence: when this process stood still, it was not the server that was silent.
        private const double SilenceFrameSeconds = 0.5d;
        // How long the connection may stay open after the server's reason, which it closes in the same frame (LeaveIfLetGo).
        private const double ClosingSeconds = 1d;
        // With the race over for everybody, a server that answers nothing for this long has let go: a dozen requests. No less than
        // the server's usual time with the results (-raceResultSeconds, 3): a client that only missed the answers finds the room
        // new when it comes back. On a server with a longer time, or none, it may be told that the race has started.
        private const double UnansweredSeconds = 3d;
        // How long the last messages get to leave before the process ends after a fault, a timeout or leaving the race.
        private const float QuitSeconds = 1f;

        public const string ConnectFailedReason = "race.connect-failed";
        public const string ConnectionLostReason = "race.connection-lost";
        public const string LeftReason = "race.left";
        public const string UnknownContentReason = "race.unknown-content";
        public const string ContentMismatchReason = "race.content-mismatch";
        public const string LoadFailedReason = "race.load-failed";

        private RaceCatalog catalog;
        private RaceWorldLoader loader;
        private readonly List<Scene> opponentScenes = new List<Scene>();
        private RoundSetup setup;
        private bool ready;
        internal bool NeverReady { get; set; }
        // Before Begin: a player chooses the runner and says when they are ready (Choose), as from the lobby. Without it the
        // client is ready as soon as it is in the room, with RunnerId or, when that is empty, the runner the server gives.
        public bool ChoosesByHand { get; set; }
        public string RunnerId { get; set; } = "";
        // The waiting room as last heard; null before that.
        public RaceRoom Room { get; private set; }
        private float roomHeardAt;
        public float RoomSecondsLeft => Room == null || Room.SecondsLeft < 0 ? -1f
            : Mathf.Max(0f, Room.SecondsLeft - (Time.realtimeSinceStartup - roomHeardAt));
        public uint Round => setup.Round;
        public int RunningMask { get; private set; }

        private ChainRushGame[] preloadedGames;
        private ChainRushGame[] games;
        private RunnerTilt[] tilts;
        private bool[] savedManualStart;
        private bool[] savedAllowPause;
        private bool[] savedSelfStepping;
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
        private bool quitting;
        private bool closing;
        private bool faultReported;
        private NetworkManager manager;
        private FieldPredictor predictor;
        private DelayedSender delayed;
        private readonly RaceClock clock = new RaceClock();
        private bool started;
        private double nextTimeRequestAt;
        private double letGoCheckedAt;
        private double reasonHeldSeconds;
        private double unansweredSeconds;
        private long undelivered;
        private bool began;
        private bool ranInBackground;
        private bool targetReachedLogged;
        private bool reported;
        private RaceStandings.Entry[] standings;
        private int you = -1;
        private int standingsReceived;
        private int[] order;
        private int orderTick = -1;
        private int orderReceived;
        private bool goReceived;
        private double serverStartsAt;
        private bool runStarted;
        private bool earlyFieldTold;
        private double goAt;
        private bool noClockTold;
        private bool leadCappedTold;
        private double silentSeconds;
        private int serverReached;
        private double lastFrameAt;
        private bool endHeard;
        private long driverTicks;
        private byte[] checkpoint;
        private bool checkpointCompared;
        private ClientPredictor.HistoryCheck checkpointResult;
        private readonly TickInput[] recentInputs = new TickInput[RaceWire.MaxInputs];
        private int recentCount;
        private int recentNewest;
        private byte[] lastInputs;
        private int resendsLeft;
        private int resendsFor;
        private long lastInputsAt;
        private int inputsLost;
        private bool slackStopped;
        private int remoteStatesReceived;
        private int pendingCancelledOpponentLoads;
        private bool loadingOpponent;
        private string[] racerNames;
        private ChainRushHud hud;

        public FieldPredictor Predictor => predictor;
        public bool GoReceived => goReceived;
        public IReadOnlyList<RaceStandings.Entry> Standings => standings;
        public int You => you;
        public int StandingsReceived => standingsReceived;
        // Nobody races any more, by the last standings heard: no place changes after that, and the server lets everybody go.
        public bool IsRaceOver
        {
            get
            {
                if (standings == null) return false;
                for (int i = 0; i < standings.Length; i++)
                    if (standings[i].Status == RaceStandings.Status.Waiting || standings[i].Status == RaceStandings.Status.Running) return false;
                return true;
            }
        }
        public IReadOnlyList<int> Order => order;
        public int OrderTick => orderTick;
        public int OrderReceived => orderReceived;
        // This client's place as the standings panel shows it (the server's word, never the prediction's): 0 for none.
        public int OwnPlace { get; private set; }
        // Each racer's name for the standings panel (RaceStandingsText.Names); null before the race is assembled.
        public IReadOnlyList<string> RacerNames => racerNames;

        private void CheckRacer(int racer)
        {
            if (racer < 0 || racer >= (Round == 0 ? RoundSetup.MaxRacers : setup.Count))
                throw new ArgumentOutOfRangeException(nameof(racer));
        }

        // The racer's local simulation world in server field order, or null before assembly completes.
        public ChainRushGame WorldOf(int racer)
        {
            CheckRacer(racer);
            return games != null && racer < games.Length ? games[racer] : null;
        }

        // The racer's visual tilt/smoothing component, or null before assembly or if the world has none.
        public RunnerTilt TiltOf(int racer)
        {
            CheckRacer(racer);
            return tilts != null && racer < tilts.Length ? tilts[racer] : null;
        }

        public RaceStandingsView StandingsView { get; private set; }
        public bool Connected => started;
        public bool LeftRace { get; private set; }
        public string LeftBecause { get; private set; }
        // This client has begun to load its race's worlds. Its own replaces every scene that stands, also when it is no longer
        // wanted by then: a load on its way cannot be called back (CancelLoad drops only the request it was made for).
        public bool HasBegunToLoad { get; private set; }
        // The runner of the catalog the server lets this client race with; null until its setup has been taken.
        public RunnerProfile OwnRunner { get; private set; }
        // This client broke (RACE-CLIENT-FAULT) and stands still; no leaving of the race.
        public bool Faulted => faultReported;
        public int InputsLost => inputsLost;
        public double DroppedTicks => clock.DroppedTicks;
        public bool Finished => predictor != null && (predictor.ServerEnded || checkpointCompared);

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

        public event Action<int, int> SlackReceived;

        // Single-world convenience overload for 1-racer tests.
        public void Configure(ChainRushGame game, IInputSource live, string address, ushort port, double delaySeconds, double jitterSeconds, int seed, int targetTicks, bool showRemote, bool quitWhenDone, float timeoutSeconds = 0f, double lossRate = 0d, float staySeconds = 1f, string password = null)
        {
            if (game == null) throw new ArgumentNullException(nameof(game));
            Configure(new[] { game }, live, address, port, delaySeconds, jitterSeconds, seed, targetTicks, showRemote, quitWhenDone, timeoutSeconds, lossRate, staySeconds, password);
        }

        // Pre-loaded multi-world overload for in-process tests: games must match the server's racer count in field order.
        public void Configure(IReadOnlyList<ChainRushGame> games, IInputSource live, string address, ushort port, double delaySeconds, double jitterSeconds, int seed, int targetTicks, bool showRemote, bool quitWhenDone, float timeoutSeconds = 0f, double lossRate = 0d, float staySeconds = 1f, string password = null)
        {
            if (games == null) throw new ArgumentNullException(nameof(games));
            if (games.Count < 1 || games.Count > RoundSetup.MaxRacers)
                throw new ArgumentException("RaceClient: one to eight worlds are required.", nameof(games));
            var copy = new ChainRushGame[games.Count];
            for (int i = 0; i < games.Count; i++)
            {
                if (games[i] == null) throw new ArgumentException($"RaceClient: world {i} is missing.", nameof(games));
                for (int j = 0; j < i; j++)
                    if (games[j] == games[i]) throw new ArgumentException($"RaceClient: worlds {j} and {i} are the same.", nameof(games));
                copy[i] = games[i];
            }
            preloadedGames = copy;
            catalog = null;
            ConfigureConnection(live, address, port, delaySeconds, jitterSeconds, seed, targetTicks, showRemote, quitWhenDone, timeoutSeconds, lossRate, staySeconds, password);
        }

        // Catalog overload: assembles this client's world and one isolated world per opponent from race.setup.
        public void Configure(RaceCatalog catalog, IInputSource live, string address, ushort port, double delaySeconds, double jitterSeconds, int seed, int targetTicks, bool showRemote, bool quitWhenDone, float timeoutSeconds = 0f, double lossRate = 0d, float staySeconds = 1f, string password = null)
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (!catalog.TryValidate(out string error)) throw new ArgumentException(error, nameof(catalog));
            this.catalog = catalog;
            preloadedGames = null;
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
            if (!(staySeconds >= 0f)) throw new ArgumentOutOfRangeException(nameof(staySeconds), staySeconds, "The time to stay must be zero or more.");
            this.timeoutSeconds = timeoutSeconds;
            this.staySeconds = staySeconds;
            this.lossRate = lossRate;
        }

        public void Begin()
        {
            if (preloadedGames == null && catalog == null) throw new InvalidOperationException("RaceClient: call Configure before Begin.");
            if (catalog != null) DontDestroyOnLoad(gameObject);
            delayed = new DelayedSender(SendToServer, delaySeconds, jitterSeconds, lossRate, seed);
            began = true;
            ranInBackground = Application.runInBackground;
            Application.runInBackground = true;
            manager = RaceNetwork.Create(address, port);
            manager.OnClientConnectedCallback += OnConnected;
            manager.OnClientDisconnectCallback += OnDisconnected;
            if (!manager.StartClient()) throw new InvalidOperationException($"RaceClient: could not start a client for {address}:{port}.");
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.RoomMessage, OnRoom);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.SetupMessage, OnSetup);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.TimeMessage, OnTime);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.FieldMessage, OnField);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.EndMessage, OnEnd);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.StandingsMessage, OnStandings);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.OrderMessage, OnOrder);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.GoMessage, OnGo);
            manager.CustomMessagingManager.RegisterNamedMessageHandler(RaceNetwork.CheckpointMessage, OnCheckpoint);
        }

        private void CancelLoad()
        {
            if (loadingOpponent)
            {
                loadingOpponent = false;
                if (pendingCancelledOpponentLoads == 0) SceneManager.sceneLoaded += OnLateCancelledOpponentScene;
                pendingCancelledOpponentLoads++;
            }
            loader?.Cancel();
            loader = null;
            UnloadOpponents();
        }

        private void OnLateCancelledOpponentScene(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive || scene.name != RaceLaunch.RaceScene) return;
            if (scene.IsValid() && scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
            pendingCancelledOpponentLoads--;
            if (pendingCancelledOpponentLoads <= 0)
            {
                pendingCancelledOpponentLoads = 0;
                SceneManager.sceneLoaded -= OnLateCancelledOpponentScene;
            }
        }

        private void UnloadOpponents()
        {
            for (int i = 0; i < opponentScenes.Count; i++)
                if (opponentScenes[i].IsValid() && opponentScenes[i].isLoaded) SceneManager.UnloadSceneAsync(opponentScenes[i]);
            opponentScenes.Clear();
        }

        private void Reject(string reason, string detail = "")
        {
            Leave(reason, detail);
            Disconnect();
        }

        private void OnRoom(ulong sender, FastBufferReader reader)
        {
            if (closing || LeftRace || faultReported) return;
            RaceRoom room;
            try
            {
                if (Round != 0) throw new InvalidDataException("A room after the setup.");
                if (reader.Length - reader.Position > RaceWire.MaxRoomBytes) throw new InvalidDataException("Oversized room.");
                room = RaceWire.DecodeRoom(RaceNetwork.Read(reader));
            }
            catch (Exception e)
            {
                ProtocolFault($"the server's room could not be read: {e.GetType().Name}: {e.Message}");
                throw;
            }
            if (catalog != null && !Knows(room))
            {
                Reject(UnknownContentReason);
                return;
            }
            bool first = Room == null;
            Room = room;
            roomHeardAt = Time.realtimeSinceStartup;
            if (first && !ChoosesByHand) Choose(RunnerId, true);
        }

        private bool Knows(RaceRoom room)
        {
            if (!catalog.TryFindTrack(room.TrackId, out _, out _)) return false;
            for (int i = 0; i < room.Count; i++) if (!catalog.TryFindRunner(room[i].RunnerId, out _)) return false;
            return true;
        }

        // Tells the server the runner this client wants (a RaceCatalog id, empty for the one the server gives) and whether it is
        // ready. Before there is a room, and once the setup is there or the race is over, there is nothing to choose: the
        // setup may be on its way as a player chooses, and what it says counts.
        public void Choose(string runnerId, bool ready)
        {
            if (Room == null || Round != 0 || closing || LeftRace || faultReported) return;
            delayed.Send(RaceNetwork.ChoiceMessage, true, RaceWire.EncodeChoice(runnerId, ready), Time.realtimeSinceStartupAsDouble);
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
                if (preloadedGames.Length != setup.Count)
                {
                    Reject(LoadFailedReason);
                    return;
                }
                for (int i = 0; i < setup.Count; i++)
                {
                    ChainRushGame w = preloadedGames[i];
                    var runner = setup.Runner(i);
                    var profile = w.Player.Profile;
                    if (w.Circuit.Definition.name != setup.TrackId || profile == null || profile.name != runner.Id)
                    {
                        Reject(UnknownContentReason);
                        return;
                    }
                    if (TrackHash.Compute(w.Circuit.Definition) != setup.TrackHash || profile.StatsHash() != runner.StatsHash
                        || w.Player.SpeedClassScale != SpeedScale.Of(setup.Speed))
                    {
                        Reject(ContentMismatchReason);
                        return;
                    }
                }
                games = preloadedGames;
                game = games[setup.You];
                TakeGrid();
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
            var mainSetup = new RaceSetup(track, title, "", RaceMode.Multi, setup.Speed, catalogProfiles[setup.You], keepRecord: false);
            OwnRunner = catalogProfiles[setup.You];
            HasBegunToLoad = true;
            StartCoroutine(LoadWorlds(mainSetup, catalogProfiles));
        }

        private IEnumerator LoadWorlds(RaceSetup mainSetup, RunnerProfile[] profiles)
        {
            var loaded = new ChainRushGame[setup.Count];
            loader = new RaceWorldLoader();
            RaceWorld ownWorld = null;
            yield return RaceBootstrap.Assemble(loader, mainSetup, new LoadSceneParameters(LoadSceneMode.Single), this,
                world => ownWorld = world, () => closing || LeftRace);
            if (closing || LeftRace) yield break;
            loader = null;
            if (ownWorld == null)
            {
                Reject(LoadFailedReason);
                yield break;
            }
            loaded[setup.You] = ownWorld.Game;

            for (int i = 0; i < setup.Count; i++)
            {
                if (i == setup.You) continue;
                var current = new RaceWorldLoader();
                loader = current;
                loadingOpponent = true;
                RaceWorld opponentWorld = null;
                yield return RaceBootstrap.Assemble(current, mainSetup.ForOpponent(profiles[i]), RaceWorld.IsolatedLoad, this,
                    world => opponentWorld = world, () => loader != current || closing || LeftRace);
                loadingOpponent = false;
                Scene scene = current.Scene;
                if (scene.IsValid() && scene.isLoaded) opponentScenes.Add(scene);
                if (loader != current || closing || LeftRace)
                {
                    UnloadOpponents();
                    yield break;
                }
                loader = null;
                if (opponentWorld == null)
                {
                    Reject(LoadFailedReason);
                    yield break;
                }
                loaded[i] = opponentWorld.Game;
            }

            games = loaded;
            game = games[setup.You];
            TakeGrid();
        }

        private void TakeGrid()
        {
            try
            {
                int count = games.Length;
                savedManualStart = new bool[count];
                savedAllowPause = new bool[count];
                savedSelfStepping = new bool[count];
                tilts = new RunnerTilt[count];
                int[] slots = StartGrid.Assign(count, setup.GridSeed);
                for (int i = 0; i < count; i++)
                {
                    ChainRushGame w = games[i];
                    savedManualStart[i] = w.ManualStart;
                    savedAllowPause[i] = w.AllowPause;
                    savedSelfStepping[i] = w.SelfStepping;
                    w.ManualStart = false;
                    w.AllowPause = false;
                    w.SelfStepping = false;
                    w.ReturnToStart();
                    w.Circuit.UseStartSlot(count, slots[i]);
                    w.ReturnToStart();
                    tilts[i] = w.Player.GetComponent<RunnerTilt>();
                    if (showRemote && tilts[i] == null)
                        throw new InvalidOperationException("RaceClient: missing RunnerTilt for remote models.");
                }
                predictor = new FieldPredictor(games, setup.You, live, setup.Interaction, targetTicks);
                predictor.InputConsumed += OnInputConsumed;
                predictor.VisualShifted += OnVisualShifted;
                predictor.StateReceived += OnFieldStateReceived;
                for (int i = 0; i < count; i++)
                {
                    if (games[i].HasPresentation)
                    {
                        if (games[i].Player.TryGetComponent(out RunnerAnimation anim))
                            anim.BindFieldCore(predictor.Core, i);
                        else
                            Debug.LogError($"RaceClient: racer {i} has presentation enabled but no RunnerAnimation component.", this);
                    }
                    if (i != setup.You && games[i].Player.Profile != null)
                        Debug.Log($"RACE-CLIENT-REMOTE racer={i} runner={games[i].Player.Profile.name}");
                }
                if (showRemote)
                {
                    var runnerNames = new string[count];
                    for (int i = 0; i < count; i++) runnerNames[i] = games[i].Player.Profile.DisplayName;
                    racerNames = RaceStandingsText.Names(runnerNames);
                    if (game.TryGetComponent(out hud)) hud.BindRace(games, setup.You, IsShown, () => OwnPlace);
                    else Debug.LogError("RaceClient: this race's world has no ChainRushHud; its place and the opponents on the map are not drawn.", this);
                    StandingsView = gameObject.AddComponent<RaceStandingsView>();
                    StandingsView.Initialize(this);
                }
                ApplyOpponentVisibility();
                Debug.Log($"RACE-CLIENT-SETUP round={Round} racer={setup.You} track={game.Circuit.Definition.name} speed={setup.Speed} runner={game.Player.Profile.name} slot={slots[setup.You]} interaction={(setup.Interaction ? "on" : "off")}");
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

        private void OnVisualShifted(int racer, Vector3 delta, bool snap)
        {
            if (tilts == null || racer < 0 || racer >= tilts.Length) return;
            RunnerTilt tilt = tilts[racer];
            if (tilt == null) return;
            if (snap) tilt.ClearVisualOffset();
            else tilt.AddVisualOffset(delta);
        }

        private void OnFieldStateReceived(int racer, int tick, Vector3 position)
        {
            if (racer != setup.You) remoteStatesReceived++;
        }

        // Whether an opponent's model is on screen (ApplyOpponentVisibility).
        private bool IsShown(int racer) => tilts[racer] != null && tilts[racer].Body != null && tilts[racer].Body.gameObject.activeSelf;

        private void RefreshOwnPlace() => OwnPlace = standings == null ? 0 : RaceStandingsText.PlaceOf(standings, order, setup.You);

        private void ApplyOpponentVisibility()
        {
            if (tilts == null || games == null) return;
            for (int i = 0; i < tilts.Length; i++)
            {
                if (i == setup.You || tilts[i] == null || tilts[i].Body == null) continue;
                bool visible = showRemote;
                bool hiddenByStandings = false;
                if (visible && goReceived && (RunningMask & (1 << i)) == 0) visible = false;
                if (visible && standings != null)
                {
                    RaceStandings.Status status = standings[i].Status;
                    if (status == RaceStandings.Status.Finished || status == RaceStandings.Status.Failed || status == RaceStandings.Status.Left)
                    {
                        visible = false;
                        hiddenByStandings = true;
                    }
                }
                bool wasVisible = tilts[i].Body.gameObject.activeSelf;
                if (wasVisible != visible)
                {
                    tilts[i].Body.gameObject.SetActive(visible);
                    if (wasVisible && !visible && hiddenByStandings)
                        Debug.Log($"RACE-CLIENT-GHOST hidden: racer {i} {RaceStandings.Describe(standings[i])}");
                }
            }
        }

        private void ProtocolFault(string reason)
        {
            predictor?.Break(reason);
            HaltOnFault(reason);
            Disconnect();
        }

        private bool Current(byte[] bytes) => !closing && !LeftRace && Round != 0 && RaceWire.RoundOf(bytes) == Round;

        public void Disconnect()
        {
            ReleaseHud();
            CancelLoad();
            if (manager == null) return;
            if (predictor != null && predictor.Faulted && !LeftRace) HaltOnFault();
            closing = true;
            if (manager.IsListening) manager.Shutdown();
        }

        private void OnDisconnected(ulong id)
        {
            if (closing) return;
            string reason = manager.DisconnectReason;
            if (RaceServer.IsDisconnectReason(reason)) Leave(reason);
            else Leave(started ? ConnectionLostReason : ConnectFailedReason, $" event={manager.DisconnectEvent}");
        }

        private void Leave(string reason, string detail = "")
        {
            if (LeftRace) return;
            if (predictor != null && predictor.Faulted)
            {
                HaltOnFault();
                return;
            }
            ReleaseHud();
            CancelLoad();
            LeftRace = true;
            LeftBecause = reason;
            string line = $"RACE-CLIENT-LEFT reason={reason} connected={started} tick={(game != null ? game.Tick : 0)} finished={Finished}{detail}";
            if (started) Debug.Log(line);
            else Debug.LogWarning(line + ": there never was a connection to the server.", this);
            Hold();
            if (quitWhenDone && !Finished) QuitAfter(QuitSeconds);
        }

        // Lets the HUD go once, when this client's race is over for it (left, disconnected, broken or destroyed). It must not
        // be let go later: by then another client may show its own race on the same HUD.
        private void ReleaseHud()
        {
            if (hud != null) hud.UnbindRace();
            hud = null;
        }

        private void Hold()
        {
            if (game == null) return;
            if (goReceived && !runStarted && game.IsCountingDown) game.ReturnToStart();
            PauseWorlds();
        }

        private void PauseWorlds()
        {
            if (games != null)
            {
                for (int i = 0; i < games.Length; i++)
                    if (games[i] != null && games[i].IsRunning) games[i].TogglePause();
            }
            else if (game != null && game.IsRunning) game.TogglePause();
        }

        private void OnConnected(ulong id)
        {
            if (started) return;
            delayed.Send(RaceNetwork.HelloMessage, true, hello, Time.realtimeSinceStartupAsDouble);
            started = true;
            connectedAt = Time.realtimeSinceStartup;
            Debug.Log($"RACE-CLIENT connected as {id}; waiting for setup.");
        }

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
            unansweredSeconds = 0d;
        }

        // The server says why it lets a client go and closes the connection in the same frame, and neither is sent again when it
        // is lost. Without the closing the transport would miss the server only after 30 seconds. True when this client has left.
        private bool LeaveIfLetGo(double now)
        {
            double passed = Math.Min(now - letGoCheckedAt, SilenceFrameSeconds);
            letGoCheckedAt = now;
            string reason = manager.DisconnectReason;
            if (RaceServer.IsDisconnectReason(reason))
            {
                reasonHeldSeconds += passed;
                if (reasonHeldSeconds < ClosingSeconds) return false;
                Reject(reason, $": the connection was still open {reasonHeldSeconds:F1} s after the server's reason.");
                return true;
            }
            if (!IsRaceOver)
            {
                unansweredSeconds = 0d;
                return false;
            }
            unansweredSeconds += passed;
            if (unansweredSeconds < UnansweredSeconds) return false;
            Reject(ConnectionLostReason, $": the race is over and the server has not answered for {unansweredSeconds:F1} s.");
            return true;
        }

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
                ProtocolFault($"the server's go could not be read: {e.GetType().Name}: {e.Message}");
                throw;
            }
            if (goReceived) throw new InvalidDataException($"RaceClient: a second go (for {racers} racers).");
            RunningMask = mask;
            goReceived = true;
            goAt = Time.realtimeSinceStartupAsDouble;
            serverStartsAt = startsAt;
            clock.SlackTarget = slackTarget;
            game.ShowCountdown(ChainRushGame.CountdownSeconds);
            ApplyOpponentVisibility();
            Debug.Log($"RACE-CLIENT-GO {racers} racers; counting down to {startsAt:F3} s by the server's clock, input slack {slackTarget} ticks.");
        }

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
                Debug.LogWarning($"RACE-CLIENT there is no answer about the server's clock {now - goAt:F1} s after the go; the countdown stands until one comes, or a server field.", this);
            }
            game.ShowCountdown((float)Math.Min(left, ChainRushGame.CountdownSeconds));
        }

        private void StartLate()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            StartRun(clock.HasEstimate ? Math.Min(clock.FirstTickAt(serverStartsAt), now) : now, now);
        }

        private void StartRun(double firstTickAt, double now)
        {
            runStarted = true;
            lastFrameAt = now;
            clock.Start(firstTickAt);
            predictor.Start(Round, RunningMask);
            ApplyOpponentVisibility();
            Debug.Log("RACE-CLIENT-COUNTDOWN done; run started.");
        }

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
            resendsLeft = 0;
            SendLastInputs();
        }

        private void SendLastInputs()
        {
            int lost = delayed.Lost;
            delayed.Send(RaceNetwork.InputMessage, false, lastInputs, Time.realtimeSinceStartupAsDouble);
            inputsLost += delayed.Lost - lost;
        }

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
            if (!manager.IsConnectedClient)
            {
                undelivered++;
                if (undelivered == 1) Debug.Log($"RACE-CLIENT {name} dropped: there is no connection any more. Later messages are dropped without a word.");
                return;
            }
            RaceNetwork.Send(manager, name, NetworkManager.ServerClientId, reliable, bytes);
        }

        private void OnField(ulong sender, FastBufferReader reader)
        {
            byte[] message = RaceNetwork.Read(reader);
            if (predictor == null || predictor.Faulted || LeftRace || closing) return;
            if (!goReceived)
            {
                if (!earlyFieldTold) Debug.Log("RACE-CLIENT a server field came before the go; fields are ignored until it is here.");
                earlyFieldTold = true;
                return;
            }
            int serverTick;
            int slack;
            try
            {
                if (!Current(message)) return;
                serverTick = RaceWire.FieldTickOf(message, out slack);
            }
            catch (Exception e)
            {
                predictor.Break($"a server field could not be read (the client at tick {predictor.Tick}): {e.GetType().Name}: {e.Message}");
                HaltOnFault();
                throw;
            }
            silentSeconds = 0d;
            serverReached = Math.Max(serverReached, serverTick);
            if (!runStarted) StartLate();
            if (!predictor.ServerEnded && predictor.Confirmed(predictor.You) == RaceWire.FieldStatus.Running)
                clock.AddSlack(slack);
            else if (!slackStopped)
            {
                slackStopped = true;
                clock.ClearSlack();
            }
            SlackReceived?.Invoke(serverTick, slack);
            // The server's run goes on past the target without this client's controls, so those fields are not compared.
            if (serverTick > targetTicks) return;
            try
            {
                predictor.Receive(message);
            }
            finally
            {
                if (predictor.Faulted) HaltOnFault();
            }
        }

        private void TakeField(double now)
        {
            int clientTick = predictor.Tick;
            int resyncs = predictor.Resyncs;
            double resyncMilliseconds = predictor.ResyncMilliseconds;
            try
            {
                predictor.Apply();
            }
            finally
            {
                if (predictor.Faulted) HaltOnFault();
            }
            if (!slackStopped && (predictor.ServerEnded || predictor.Confirmed(predictor.You) != RaceWire.FieldStatus.Running))
            {
                slackStopped = true;
                clock.ClearSlack();
            }
            if (predictor.Resyncs == resyncs) return;
            clock.Rebase(now);
            Debug.Log($"RACE-CLIENT-RESYNC at tick {clientTick}: the server was at tick {predictor.AckedTick}; now at tick {predictor.Tick} ({predictor.ResyncMilliseconds - resyncMilliseconds:F3} ms).");
        }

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

        private void CompareCheckpoint()
        {
            if (checkpoint == null || checkpointCompared || predictor == null || predictor.Faulted || predictor.ServerEnded || !runStarted) return;
            checkpointCompared = predictor.TryCheckpoint(checkpoint, out checkpointResult);
            if (predictor.Faulted) HaltOnFault();
        }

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
                if (predictor == null)
                {
                    ProtocolFault($"the server's end could not be read (before the race was assembled): {e.GetType().Name}: {e.Message}");
                    throw;
                }
                predictor.Break($"the server's end could not be read (the client at tick {predictor.Tick}): {e.GetType().Name}: {e.Message}");
                HaltOnFault();
                throw;
            }
            endHeard = true;
            serverReached = Math.Max(serverReached, tick);
            if (!runStarted && !predictor.Faulted) StartLate();
            if (tick > targetTicks) return;
            bool corrected;
            try
            {
                corrected = predictor.OnServerEnd(endedState, reason);
            }
            finally
            {
                if (predictor.Faulted) HaltOnFault();
            }
            if (!slackStopped)
            {
                slackStopped = true;
                clock.ClearSlack();
            }
            Debug.Log($"RACE-CLIENT the server's run ended: {reason} at tick {tick} (corrected {corrected}).");
        }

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
            RefreshOwnPlace();
            Debug.Log($"RACE-CLIENT-STANDINGS you={racer} {RaceStandings.Describe(entries)}");
            ApplyOpponentVisibility();
            if (own.Status == RaceStandings.Status.Left) Leave(LeftReason);
        }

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
            RefreshOwnPlace();
            Debug.Log($"RACE-CLIENT-ORDER tick={tick} {RaceOrder.Describe(places)}");
        }

        private void Update()
        {
            if (!began) return;
            if (LeftRace || closing)
            {
                Hold();
                if (Finished) ReportDone();
                return;
            }
            double now = Time.realtimeSinceStartupAsDouble;
            if (started) AskForTime(now);
            delayed.Pump(now);
            // A client that broke stays as it is (Leave).
            if (started && (predictor == null || !predictor.Faulted) && LeaveIfLetGo(now)) return;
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
                if (predictor.Faulted) return;
                // Poll live controls once per frame before stepping owed ticks (PROPOSAL_M7 8-15 4-a constraint 1).
                predictor.Poll();
                RunOwedTicks(now);
                TellTheLead();
                if (predictor.HasHeldState) TakeField(now);
                if (predictor.Tick >= targetTicks && !targetReachedLogged)
                {
                    targetReachedLogged = true;
                    Debug.Log($"RACE-CLIENT reached tick {targetTicks}.");
                }
            }
            CompareCheckpoint();
            if (Finished) ReportDone();
            else if (started && quitWhenDone && timeoutSeconds > 0f && !Finished && !gaveUp && Time.realtimeSinceStartup - connectedAt > timeoutSeconds)
            {
                gaveUp = true;
                FieldPredictor p = predictor;
                Debug.LogError($"RACE-CLIENT-TIMEOUT neither the server's end nor a comparison with its checkpoint for tick {targetTicks} after {timeoutSeconds:F0} s (checkpoint {(checkpoint == null ? "not received" : "received")}, the client at tick {p.Tick}, newest server field taken {p.AckedTick}, resyncs {p.Resyncs}, corrections {p.Corrections}, guessCorrections {p.GuessCorrections}, dropped={DroppedTicks:F1}).", this);
                QuitAfter(QuitSeconds);
            }
        }

        private void ReportDone()
        {
            if (reported || gaveUp || faultReported) return;
            reported = true;
            FieldPredictor p = predictor;
            string ended = p.ServerEnded ? $"{p.EndReason}@{p.EndTick}" : "none";
            Debug.Log($"RACE-CLIENT-DONE compared={p.StatesCompared} remote={remoteStatesReceived} corrections={p.Corrections} ownCorrections={p.OwnCorrections} guessCorrections={p.GuessCorrections} knownInputCorrections={p.KnownInputCorrections} knownInputCompared={p.KnownInputComparisons} firstMismatch={p.FirstMismatchTick} replayed={p.ReplayedTicks} longest={p.LongestReplay} ms={p.ReplayMilliseconds:F3} replayP99={p.ReplayP99Milliseconds:F3} jolt={p.LargestJolt:F4} noContactJoltP99={p.NoContactJoltP99:F4} noContactJoltMax={p.NoContactJoltMax:F4} ended={ended} catchUps={p.Resyncs} caughtUp={p.ResyncSkippedTicks} inputsLost={InputsLost} resyncs={p.Resyncs} skipped={p.ResyncSkippedTicks} resyncMs={p.ResyncMilliseconds:F3} statesIgnored={p.StatesIgnored} checkpoint={Checkpoint} dropped={DroppedTicks:F1}");
            if (quitWhenDone) QuitAfter(staySeconds);
        }

        private void CountSilence(double now)
        {
            double passed = Math.Min(now - lastFrameAt, SilenceFrameSeconds);
            lastFrameAt = now;
            if (endHeard || Finished) return;
            silentSeconds += passed;
            if (silentSeconds < SilenceSeconds) return;
            predictor.Break($"no server field came for {SilenceSeconds:F0} s (the client at tick {predictor.Tick}, the newest server field for tick {predictor.NewestServerTick}).");
            HaltOnFault();
        }

        private void RunOwedTicks(double now)
        {
            clock.Advance(now);
            int limit = Math.Max(predictor.NewestServerTick, serverReached) + ClientPredictor.MaxLead;
            while (clock.TickDue)
            {
                bool runs = !predictor.Over && predictor.Tick < targetTicks;
                if (runs && predictor.Tick >= limit)
                {
                    clock.HoldBack();
                    return;
                }
                clock.TakeTick();
                driverTicks++;
                if (runs)
                {
                    try
                    {
                        predictor.Step();
                    }
                    finally
                    {
                        if (predictor.Faulted) HaltOnFault();
                    }
                    if (predictor.Faulted) return;
                }
                ResendLastInputs();
            }
        }

        private void TellTheLead()
        {
            if (!clock.HasEstimate) return;
            predictor.SetResyncLead(clock.ResyncLead);
            if (leadCappedTold || !clock.LeadIsCapped) return;
            leadCappedTold = true;
            Debug.LogWarning($"RACE-CLIENT the connection is slow: with a round trip of {clock.RoundTripSeconds * 1000d:F0} ms an input slack of {clock.SlackTarget} ticks takes a lead of more than {ClientPredictor.MaxLead} ticks. Some inputs will come late.", this);
        }

        private void HaltOnFault(string reason = null)
        {
            ReleaseHud();
            PauseWorlds();
            if (faultReported) return;
            faultReported = true;
            Debug.LogError($"RACE-CLIENT-FAULT {reason ?? predictor.FaultReason} dropped={DroppedTicks:F1}", this);
            if (quitWhenDone) QuitAfter(QuitSeconds);
        }

        private void QuitAfter(float seconds)
        {
            if (quitting) return;
            quitting = true;
            StartCoroutine(QuitSoon(seconds));
        }

        private IEnumerator QuitSoon(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            Disconnect();
            yield return null;
            Application.Quit();
        }

        private void OnDestroy()
        {
            ReleaseHud();
            CancelLoad();
            if (pendingCancelledOpponentLoads > 0)
            {
                pendingCancelledOpponentLoads = 0;
                SceneManager.sceneLoaded -= OnLateCancelledOpponentScene;
            }
            closing = true;
            if (began) Application.runInBackground = ranInBackground;
            if (tilts != null)
                for (int i = 0; i < tilts.Length; i++)
                    if (tilts[i] != null) tilts[i].ClearVisualOffset();
            if (games != null && savedManualStart != null)
            {
                for (int i = 0; i < games.Length; i++)
                {
                    if (games[i] == null) continue;
                    games[i].ManualStart = savedManualStart[i];
                    games[i].AllowPause = savedAllowPause[i];
                    games[i].SelfStepping = savedSelfStepping[i];
                }
            }
            RaceNetwork.Destroy(manager);
        }
    }
}
