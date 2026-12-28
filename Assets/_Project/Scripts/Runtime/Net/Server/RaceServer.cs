using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Flow.Multi;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.Net.Client;
using ProtoHarness.Net.Protocol;
using Unity.Netcode;
using Result = ProtoHarness.Net.Server.PendingClients.Result;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProtoHarness.Net.Server
{
    // The authoritative side: one racer per client, each in a world of its own (RaceWorld, DESIGN.md P3 C1). A connection
    // first waits for race.hello. Only a client that passes the password check can take a free racer. Until every
    // racer has a client and all of them are ready, or their time to choose is up, they are in the waiting room (race.room):
    // each may choose its runner and say whether it is ready (race.choice). Then setup locks the roster. Ready racers receive a go with their start time. Each
    // client counts down to that and sends its inputs, which go to its racer's ServerInputBuffer. For that it asks for this
    // clock (race.time), and is answered from the moment it has a racer. Nothing a client sends is trusted: its ClientGuard
    // counts messages that come too fast or make no sense, and too many of those, or one that cannot be decoded, get the
    // client sent away (Update).
    // Every racer starts in the same frame, when that time has come, whatever inputs are there: nobody can hold up the
    // others, and a tick without its input runs on what was held. So the worlds step together and the same tick of two runs
    // is the same moment. After every tick, once all worlds have finished stepping, the whole field (race.field: every
    // racer's status, snapshot, used input and up to RaceWire.MaxEarly buffered upcoming inputs) is broadcast unreliably to
    // every connected client (including finishers), with each receiver's own input slack written in the header: a newer one
    // makes a lost one good. The tick that ends a racer's run sends its owner the end (race.end: the reason and the ended
    // state), reliably; subsequent field broadcasts carry that ended state and never turn a finished/failed racer into Left.
    // The server keeps the standings (RaceStandings: starts, states, ends) and each time they change sends them to every racer,
    // reliably, through that racer's own DelayedSender, so a racer always hears of its own end before the standings that hold it.
    // It also keeps the order of the racers still running (RaceOrder: progress on the same tick of each run) and sends it the
    // same way, behind the standings, each time it changes. For tests, the state after one tick (checkpointTick) also goes to
    // its owner reliably (race.checkpoint), so that a client whose last fields were lost still knows where it stood.
    // RaceFieldCore steps all worlds together, resolving contact before judgment and sharing draft and catch-up.
    // A client that leaves before setup gives up its place. After setup its number stays vacant and counts as Left
    // at go or on departure. Finished racers keep their places. Limits cover filling, choosing, readiness, silence,
    // race duration, the time after the first finish and the time with the results. A client that
    // is sent away is told why with one of the codes below (NetworkManager.DisconnectReason). When the last racer's client has
    // left, the process ends (quitWhenEmpty) or the room is made new for the next ones: nothing of the race before is left.
    public sealed class RaceServer : MonoBehaviour
    {
        // How far one running racer has to get ahead of another to swap places with it (DECISIONS P3 C1c-3).
        private const double OrderMarginMetres = 1d;
        // From the go to the start: long enough for a go that took its time, and for the client's 3, 2, 1.
        private const double StartDelaySeconds = ChainRushGame.CountdownSeconds;
        // With a checkpoint (tests), how often each racer's missed inputs are logged, in ticks.
        private const int MissedLogTicks = 100;
        // The most one frame adds to a client's silence (RaceClient.SilenceFrameSeconds): when this process stood still, it was
        // not the client that was silent.
        private const double SilenceFrameSeconds = PendingClients.MaxFrameSeconds;
        private const int RefusalLogLimit = 20;
        // Changes in the waiting room this soon after it was last told go out together, however fast they come.
        private const double RoomIntervalSeconds = 0.1d;

        // Why a client is sent away: the only texts that go to it, compared as they are (IsDisconnectReason). What exactly its
        // guard held against it stays in the log here.
        public const string NotReadyReason = "race.not-ready";
        public const string NotFilledReason = "race.not-filled";
        public const string NoInputReason = "race.no-input";
        public const string TimeLimitReason = "race.time-limit";
        public const string ViolationReason = "race.violation";
        public const string AlreadyStartedReason = "race.already-started";
        public const string NoHelloReason = "race.no-hello";
        public const string WrongPasswordReason = "race.wrong-password";
        public const string FullReason = "race.full";
        public const string ServerErrorReason = "race.server-error";
        public const string FinishLimitReason = "race.finish-limit";
        // No fault of anybody: every run is over, and the room is wanted for the next race.
        public const string OverReason = "race.over";

        private sealed class Slot
        {
            public RaceWorld World;
            public ServerInputBuffer Buffer;
            public DelayedSender ToOwner;
            public ulong ClientId;
            public bool HasClient;
            // In the waiting room: the runner its client chose (null for the one the server gives), whether it is ready to race,
            // and whether it asked for a runner this server does not know.
            public RunnerProfile Choice;
            public bool Chosen;
            public bool AskedUnknown;
            // Its world stands on the client's side too (race.ready).
            public bool Ready;
            public bool Running;
            public bool Ended;
            public byte[] EndedState;
            public RaceWire.EndReason EndReason;
            public bool EndReported;

            public void Detach() => Buffer?.Detach();

            // What this racer's client did wrong, from when it took the racer; a new client gets a new one.
            public ClientGuard Guard;
            // The client has been told to leave; Netcode closes its connection later in the same frame.
            public bool SentAway;
            // While the racer runs: the buffer's Received when it last went up, and for how long it has not.
            public int ReceivedSeen;
            public double SilentSeconds;
            // Messages for this racer's client that had nowhere to go (it was not connected, or had left).
            public int Dropped;
        }

        private Slot[] slots;
        private RaceFieldCore core;
        private RaceWire.FieldRacer[] fieldRacers;
        private int fieldTick;
        private bool[] selfStepping;
        private bool[] savedAllowPause;
        private bool stopped;
        private bool interaction;
        private IPAddress listenAddress;
        private RaceStandings standings;
        private int sentStandings;
        private RaceOrder order;
        private int sentOrder;
        private ushort port;
        private int bufferTicks;
        private double delaySeconds;
        private double jitterSeconds;
        private double lossRate;
        private int checkpointTick;
        private int seed;
        private float connectTimeoutSeconds;
        private double fillTimeoutSeconds;
        private double inputTimeoutSeconds;
        private double maxRaceSeconds;
        private double finishTimeoutSeconds;
        private double resultSeconds;
        // How long the others have been racing on since the first finish, and how long the race has been over for everybody.
        private double finishElapsed;
        private double overElapsed;
        private bool quitWhenEmpty;
        private NetworkManager manager;
        private bool began;
        // This component is being destroyed: whoever leaves now leaves a server that is no more.
        private bool closing;
        private bool anyClientEver;
        // The clients that have a racer.
        private int connectedClients;
        // Only Update admits or refuses a connection. The waiting list belongs to the server, across rooms.
        private readonly List<PendingClients.Entry> arrivals = new List<PendingClients.Entry>(PendingClients.Capacity);
        private readonly PendingClients pending = new PendingClients();
        private readonly byte[] helloBytes = new byte[RaceWire.MaxHelloBytes];
        private byte[] requiredHello;
        private long refusals;
        // The last client has left; the next Update makes the room new before it looks at anybody else.
        private bool roomEmptied;
        // Since when this room waits to fill: its first client got its racer, or it was full and someone left
        // (Time.realtimeSinceStartupAsDouble).
        private double fillingSince;
        // Every racer has a client, and for how long that has been so.
        private bool roomFull;
        private double chooseElapsed;
        // The room is full anew: its time to choose begins with this frame, not with the one before, however long that was.
        private bool chooseRestarts;
        private double chooseTimeoutSeconds;
        // What a runner's id stands for; without one a client can only keep the runner the server gives.
        private RaceCatalog catalog;
        // The runner each racer has when its client chooses none.
        private RunnerProfile[] givenRunners;
        private bool roomChanged;
        private double roomToldAt;
        private double lastFrameAt;
        private float startedAt;
        private uint lastRound;
        public uint Round { get; private set; }
        private int baseGridSeed;
        private SpeedClass speed;
        private double readyTimeoutSeconds;
        private double setupAt;
        private double readyElapsed;
        private RaceWorldLoader loader;
        private bool goSent;
        // When the race starts (Time.realtimeSinceStartupAsDouble), from the go on.
        private double startsAt;
        private bool racersStarted;
        // Application.runInBackground as Begin found it, to be put back.
        private bool ranInBackground;
        // Every message from a client is read into these, so taking one allocates nothing (but a race.choice its runner's id).
        private readonly byte[] timeBytes = new byte[RaceWire.TimeBytes];
        private readonly byte[] inputBytes = new byte[RaceWire.MaxInputBytes];
        private readonly TickInput[] inputs = new TickInput[RaceWire.MaxInputs];
        // Messages from clients with no racer: the first is logged, all are counted.
        private long strayMessages;

        public int SlotCount => slots == null ? 0 : slots.Length;
        public ServerInputBuffer BufferOf(int slot) => slots[slot].Buffer;
        public bool IsRunning(int slot) => slots[slot].Running;
        public RaceStandings Standings => standings;
        public RaceOrder Order => order;

        // bufferTicks: the input slack the clients are to keep, in ticks (the go tells them).
        // lossRate: for tests, the share of the unreliable messages (fields and time answers) that is lost (0 to 1).
        // checkpointTick: for tests, the tick whose state each racer's client is also sent reliably (0 = none). With one the
        // server also logs each racer's missed inputs as it goes (RACE-SERVER-MISSED).
        // The time limits, in seconds, 0 for none as with connectTimeoutSeconds; whoever they send away hears why.
        // fillTimeoutSeconds: how long the first client waits for the race to fill (counted anew once the room was empty).
        // inputTimeoutSeconds: how long a running racer's client may send no new tick's input. A client that stops at a last
        // tick of its own (RaceClient's targetTicks, tests) is silent from there on, so give such a server more.
        // chooseTimeoutSeconds: how long a room that is full waits for everyone to be ready; then the race begins with the runners
        // chosen so far, and nobody is sent away.
        // maxRaceSeconds: how long after the start everyone still there is sent away; no run is ended for it.
        // finishTimeoutSeconds: how long after the first finish those still racing are sent away.
        // resultSeconds: how long after the last run is over everyone still there is sent away, which frees the room for the next
        // race. Long enough for the last standings to arrive: nothing is sent to a client that is gone. 0: they stay.
        // quitWhenEmpty: the process ends when the last client has left, instead of waiting for the next ones.
        // catalog: the runners a client may choose; without one it can only keep its world's.
        public void Configure(IReadOnlyList<RaceWorld> worlds, ushort port, int bufferTicks, double delaySeconds, double jitterSeconds, int seed, float connectTimeoutSeconds, double lossRate = 0d, int checkpointTick = 0,
            double fillTimeoutSeconds = 120d, double inputTimeoutSeconds = 10d, double maxRaceSeconds = 900d, bool quitWhenEmpty = false, string password = null,
            int? gridSeed = null, double readyTimeoutSeconds = 30d,
            bool interaction = true, string listenAddress = "127.0.0.1", RaceCatalog catalog = null, double chooseTimeoutSeconds = 60d,
            double finishTimeoutSeconds = 0d, double resultSeconds = 0d)
        {
            if (worlds == null || worlds.Count == 0 || worlds.Count > RoundSetup.MaxRacers) throw new ArgumentException("The server needs one to eight worlds.", nameof(worlds));
            if (bufferTicks < 1) throw new ArgumentOutOfRangeException(nameof(bufferTicks), bufferTicks, "The clients have to keep at least one input of slack.");
            if (bufferTicks > ClientPredictor.MaxLead) throw new ArgumentOutOfRangeException(nameof(bufferTicks), bufferTicks, $"A client runs at most {ClientPredictor.MaxLead} ticks ahead of the server; it could never keep that slack.");
            if (checkpointTick < 0) throw new ArgumentOutOfRangeException(nameof(checkpointTick), checkpointTick, "The checkpoint is a tick, or 0 for none.");
            RequireLimit(readyTimeoutSeconds, nameof(readyTimeoutSeconds));
            RequireLimit(fillTimeoutSeconds, nameof(fillTimeoutSeconds));
            RequireLimit(inputTimeoutSeconds, nameof(inputTimeoutSeconds));
            RequireLimit(maxRaceSeconds, nameof(maxRaceSeconds));
            RequireLimit(chooseTimeoutSeconds, nameof(chooseTimeoutSeconds));
            RequireLimit(finishTimeoutSeconds, nameof(finishTimeoutSeconds));
            RequireLimit(resultSeconds, nameof(resultSeconds));
            if (catalog != null && !catalog.TryValidate(out string error)) throw new ArgumentException(error, nameof(catalog));
            this.catalog = catalog;
            this.chooseTimeoutSeconds = chooseTimeoutSeconds;
            this.listenAddress = ParseListenAddress(listenAddress);
            this.interaction = interaction;
            byte[] hello = RaceWire.EncodeHello(password);
            requiredHello = password == null ? null : hello;
            slots = new Slot[worlds.Count];
            for (int i = 0; i < slots.Length; i++)
            {
                if (worlds[i] == null) throw new ArgumentException($"World {i} is missing.", nameof(worlds));
                slots[i] = new Slot { World = worlds[i] };
            }
            this.readyTimeoutSeconds = readyTimeoutSeconds;
            baseGridSeed = gridSeed ?? new System.Random().Next();
            Debug.Log($"RACE-SERVER-GRID seed={baseGridSeed}");
            float scale = worlds[0].Player.SpeedClassScale;
            speed = scale == SpeedScale.Fast ? SpeedClass.Fast : scale == SpeedScale.Normal ? SpeedClass.Normal
                : scale == SpeedScale.VeryFast ? SpeedClass.VeryFast : throw new ArgumentException("Unknown world speed.", nameof(worlds));
            this.port = port;
            this.bufferTicks = bufferTicks;
            this.delaySeconds = delaySeconds;
            this.jitterSeconds = jitterSeconds;
            this.lossRate = lossRate;
            this.checkpointTick = checkpointTick;
            this.seed = seed;
            this.connectTimeoutSeconds = connectTimeoutSeconds;
            this.fillTimeoutSeconds = fillTimeoutSeconds;
            this.inputTimeoutSeconds = inputTimeoutSeconds;
            this.maxRaceSeconds = maxRaceSeconds;
            this.finishTimeoutSeconds = finishTimeoutSeconds;
            this.resultSeconds = resultSeconds;
            this.quitWhenEmpty = quitWhenEmpty;
        }

        private static IPAddress ParseListenAddress(string listenAddress)
        {
            if (!IPAddress.TryParse(listenAddress, out var ip))
                throw new ArgumentException("Expected a listening IP address.", nameof(listenAddress));
            return ip;
        }

        // NaN fails the comparison.
        private static void RequireLimit(double seconds, string name)
        {
            if (!(seconds >= 0d)) throw new ArgumentOutOfRangeException(name, seconds, "A time limit is zero (none) or more seconds.");
        }

        // Whether a client's disconnect reason is a code of a race server: "race." and up to 32 lower-case letters, digits and
        // hyphens. By its form and not by a list, so that a newer server's code still reaches the player and the log, while
        // no other text does: without a reason Netcode gives one of its own, and a stranger's server can send anything.
        public static bool IsDisconnectReason(string reason)
        {
            const string prefix = "race.";
            if (reason == null || !reason.StartsWith(prefix, StringComparison.Ordinal)) return false;
            int length = reason.Length - prefix.Length;
            if (length < 1 || length > 32) return false;
            for (int i = prefix.Length; i < reason.Length; i++)
            {
                char c = reason[i];
                if ((c < 'a' || c > 'z') && (c < '0' || c > '9') && c != '-') return false;
            }
            return true;
        }

        // Validate all selections before loading any world. The opening scene supplies only the catalog.
        public void Launch(int racers, ushort port, int bufferTicks, double delaySeconds, double jitterSeconds, int seed, float connectTimeoutSeconds, double lossRate = 0d, int checkpointTick = 0,
            double fillTimeoutSeconds = 120d, double inputTimeoutSeconds = 10d, double maxRaceSeconds = 900d, bool quitWhenEmpty = false, string password = null,
            string trackId = "Circuit_Stadium", SpeedClass speed = SpeedClass.Fast, string[] runnerIds = null,
            int? gridSeed = null, double readyTimeoutSeconds = 30d,
            bool interaction = true, string listenAddress = "127.0.0.1", double chooseTimeoutSeconds = 60d,
            double finishTimeoutSeconds = 0d, double resultSeconds = 0d)
        {
            if (racers < 1 || racers > RoundSetup.MaxRacers) throw new ArgumentOutOfRangeException(nameof(racers));
            if (runnerIds != null && runnerIds.Length != racers) throw new ArgumentException("One runner per racer is required.");
            RequireLimit(readyTimeoutSeconds, nameof(readyTimeoutSeconds));
            RequireLimit(chooseTimeoutSeconds, nameof(chooseTimeoutSeconds));
            RequireLimit(finishTimeoutSeconds, nameof(finishTimeoutSeconds));
            RequireLimit(resultSeconds, nameof(resultSeconds));
            ParseListenAddress(listenAddress);
            Scene firstScene = SceneManager.GetActiveScene();
            RaceCatalog catalog = RaceBootstrap.CatalogOf(firstScene);
            if (!catalog.TryFindTrack(trackId, out var track, out string title)) throw new ArgumentException("Unknown track.");
            var setups = new RaceSetup[racers];
            for (int i = 0; i < racers; i++)
            {
                if (!catalog.TryFindRunner(runnerIds == null ? "RunnerProfile_Alpha" : runnerIds[i], out var runner))
                    throw new ArgumentException($"Unknown runner for racer {i}.");
                setups[i] = new RaceSetup(track, title, "", RaceMode.Multi, speed, runner, keepRecord: false);
            }
            DontDestroyOnLoad(gameObject);
            StartCoroutine(LaunchRoutine(firstScene, setups, port, bufferTicks, delaySeconds, jitterSeconds, seed,
                connectTimeoutSeconds, lossRate, checkpointTick, fillTimeoutSeconds, inputTimeoutSeconds, maxRaceSeconds,
                quitWhenEmpty, password, gridSeed, readyTimeoutSeconds, interaction, listenAddress, catalog, chooseTimeoutSeconds,
                finishTimeoutSeconds, resultSeconds));
        }

        private IEnumerator LaunchRoutine(Scene firstScene, RaceSetup[] setups, ushort port, int bufferTicks, double delaySeconds,
            double jitterSeconds, int seed, float connectTimeoutSeconds, double lossRate, int checkpointTick,
            double fillTimeoutSeconds, double inputTimeoutSeconds, double maxRaceSeconds, bool quitWhenEmpty, string password,
            int? gridSeed, double readyTimeoutSeconds, bool interaction, string listenAddress, RaceCatalog catalog, double chooseTimeoutSeconds,
            double finishTimeoutSeconds, double resultSeconds)
        {
            SwitchOffViews(firstScene);
            var worlds = new List<RaceWorld>(setups.Length);
            foreach (RaceSetup setup in setups)
            {
                loader = new RaceWorldLoader();
                RaceWorld world = null;
                yield return RaceBootstrap.Assemble(loader, setup, RaceWorld.IsolatedLoad, this, assembled => world = assembled);
                loader = null;
                if (world == null)
                {
                    Application.Quit(1);
                    yield break;
                }
                SwitchOffViews(world.Scene);
                worlds.Add(world);
            }
            if (!SceneManager.SetActiveScene(worlds[0].Scene))
            {
                Debug.LogError("RaceServer: cannot activate the first race world.", this);
                Application.Quit(1);
                yield break;
            }
            AsyncOperation unload = SceneManager.UnloadSceneAsync(firstScene);
            if (unload == null)
            {
                Debug.LogError("RaceServer: cannot unload the opening scene.", this);
                Application.Quit(1);
                yield break;
            }
            yield return unload;
            try
            {
                Configure(worlds, port, bufferTicks, delaySeconds, jitterSeconds, seed, connectTimeoutSeconds, lossRate, checkpointTick,
                    fillTimeoutSeconds, inputTimeoutSeconds, maxRaceSeconds, quitWhenEmpty, password, gridSeed, readyTimeoutSeconds, interaction, listenAddress,
                    catalog, chooseTimeoutSeconds, finishTimeoutSeconds, resultSeconds);
                Begin();
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                Application.Quit(1);
            }
        }

        private static void SwitchOffViews(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            }
        }

        public void Begin()
        {
            if (began) throw new InvalidOperationException("RaceServer: already started.");
            if (slots == null) throw new InvalidOperationException("RaceServer: call Configure before Begin.");
            for (int i = 0; i < slots.Length; i++)
            {
                RaceWorld world = slots[i].World;
                if (world.Player.Profile == null) throw new InvalidOperationException($"RaceServer: missing profile for racer {i}.");
                var track = world.Circuit.Definition;
                var first = slots[0].World.Circuit.Definition;
                if (world.Player.SpeedClassScale != SpeedScale.Of(speed) || (track != first &&
                    (track.name != first.name || TrackHash.Compute(track) != TrackHash.Compute(first))))
                    throw new InvalidOperationException("RaceServer: all worlds must share a track and speed.");
                for (int j = 0; j < i; j++)
                    if (world.Game == slots[j].World.Game) throw new InvalidOperationException("RaceServer: each racer needs a separate world.");
            }
            givenRunners = new RunnerProfile[slots.Length];
            for (int i = 0; i < slots.Length; i++) givenRunners[i] = slots[i].World.Player.Profile;
            var games = new ChainRushGame[slots.Length];
            for (int i = 0; i < games.Length; i++) games[i] = slots[i].World.Game;
            core = new RaceFieldCore(games)
            {
                ContactEnabled = interaction,
                DraftEnabled = interaction,
                CatchupEnabled = interaction
            };
            selfStepping = new bool[games.Length];
            savedAllowPause = new bool[games.Length];
            for (int i = 0; i < games.Length; i++)
            {
                selfStepping[i] = games[i].SelfStepping;
                savedAllowPause[i] = games[i].AllowPause;
            }
            try
            {
                for (int i = 0; i < games.Length; i++)
                {
                    games[i].SelfStepping = false;
                    games[i].AllowPause = false;
                }
                PrepareRoom();
                StartNetwork();
            }
            finally
            {
                if (!began)
                {
                    RestoreStepping();
                    foreach (Slot slot in slots)
                    {
                        slot.Detach();
                        slot.World.Game.ManualStart = true;
                    }
                    // It is no use without a server, and this object may stay.
                    RaceNetwork.Destroy(manager);
                }
            }
        }

        private void RestoreStepping()
        {
            if (selfStepping == null) return;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].World.Game == null) continue;
                slots[i].World.Game.SelfStepping = selfStepping[i];
                if (savedAllowPause != null) slots[i].World.Game.AllowPause = savedAllowPause[i];
            }
            selfStepping = null;
            savedAllowPause = null;
        }

        private void StartNetwork()
        {
            if (requiredHello == null && !IPAddress.IsLoopback(listenAddress))
                Debug.LogWarning("RaceServer: listening outside loopback without a password.", this);
            // Only this server starts a run (StartRacers): in a window, Enter would start any world that stands.
            for (int i = 0; i < slots.Length; i++) slots[i].World.Game.ManualStart = false;
            manager = RaceNetwork.Create("127.0.0.1", port, listenAddress.ToString());
            manager.OnClientConnectedCallback += OnClientConnected;
            manager.OnClientDisconnectCallback += OnClientDisconnected;
            if (!manager.StartServer()) throw new InvalidOperationException($"RaceServer: could not listen on port {port}.");
            var messages = manager.CustomMessagingManager;
            messages.RegisterNamedMessageHandler(RaceNetwork.HelloMessage, OnHello);
            messages.RegisterNamedMessageHandler(RaceNetwork.RoomMessage, OnServerMessage);
            messages.RegisterNamedMessageHandler(RaceNetwork.ChoiceMessage, OnChoice);
            messages.RegisterNamedMessageHandler(RaceNetwork.SetupMessage, OnServerMessage);
            messages.RegisterNamedMessageHandler(RaceNetwork.ReadyMessage, OnReady);
            messages.RegisterNamedMessageHandler(RaceNetwork.StateMessage, OnServerMessage);
            messages.RegisterNamedMessageHandler(RaceNetwork.FieldMessage, OnServerMessage);
            messages.RegisterNamedMessageHandler(RaceNetwork.EndMessage, OnServerMessage);
            messages.RegisterNamedMessageHandler(RaceNetwork.RemoteMessage, OnServerMessage);
            messages.RegisterNamedMessageHandler(RaceNetwork.StandingsMessage, OnServerMessage);
            messages.RegisterNamedMessageHandler(RaceNetwork.OrderMessage, OnServerMessage);
            messages.RegisterNamedMessageHandler(RaceNetwork.GoMessage, OnServerMessage);
            messages.RegisterNamedMessageHandler(RaceNetwork.CheckpointMessage, OnServerMessage);
            messages.OnUnnamedMessage += OnServerMessage;
            messages.RegisterNamedMessageHandler(RaceNetwork.InputMessage, OnInput);
            messages.RegisterNamedMessageHandler(RaceNetwork.TimeMessage, OnTime);
            ranInBackground = Application.runInBackground;
            Application.runInBackground = true;
            startedAt = Time.realtimeSinceStartup;
            lastFrameAt = Time.realtimeSinceStartupAsDouble;
            began = true;
            Debug.Log($"RACE-SERVER listening on {port}: {slots.Length} racers, buffer {bufferTicks} ticks, delay {delaySeconds * 1000d:F0} ms + jitter {jitterSeconds * 1000d:F0} ms, loss {lossRate * 100d:F0} %, checkpoint {(checkpointTick > 0 ? $"tick {checkpointTick}" : "none")}. Password {(requiredHello == null ? "absent" : "present")}. Interaction {(interaction ? "on" : "off")}, listen {listenAddress}.");
            Debug.Log($"RACE-SERVER-LIMITS (0 = none) to fill {fillTimeoutSeconds:F1} s, to choose {chooseTimeoutSeconds:F1} s, without input {inputTimeoutSeconds:F1} s, race {maxRaceSeconds:F1} s, after the first finish {finishTimeoutSeconds:F1} s, with the results {resultSeconds:F1} s; when empty {(quitWhenEmpty ? "quits" : "waits for the next racers")}. Ready {readyTimeoutSeconds:F1} s.");
        }

        // A room nobody has been in: every racer waits, with a buffer, senders and standings of its own. The caller has let go
        // of the buffers before (RenewRoom).
        private void PrepareRoom()
        {
            ReportRefusals();
            standings = new RaceStandings(slots.Length);
            sentStandings = standings.Version;
            order = new RaceOrder(slots.Length, OrderMarginMetres);
            sentOrder = order.Version;
            fieldRacers = new RaceWire.FieldRacer[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                int index = i;
                // A new one, so that nothing of the client and the race before stays; only the world is kept.
                var slot = new Slot { World = slots[i].World };
                slots[i] = slot;
                fieldRacers[i] = new RaceWire.FieldRacer();
                slot.Buffer = new ServerInputBuffer(slot.World.Game);
                slot.ToOwner = new DelayedSender((name, reliable, bytes) => SendTo(name, reliable, index, bytes), delaySeconds, jitterSeconds, lossRate, seed + i * 101);
                slot.Buffer.RunEnded += (endedState, reason) => OnRunEnded(index, endedState, reason);
            }
            fieldTick = 0;
            connectedClients = 0;
            fillingSince = 0d;
            roomFull = false;
            chooseElapsed = 0d;
            chooseRestarts = false;
            roomChanged = false;
            Round = 0;
            goSent = false;
            startsAt = 0d;
            racersStarted = false;
            finishElapsed = 0d;
            overElapsed = 0d;
            stopped = false;
            roomEmptied = false;
        }

        // The last client has left: everything of its race goes, and the worlds stand at the start line again.
        private void RenewRoom()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i].Detach();
                slots[i].World.Game.ReturnToStart();
            }
            PrepareRoom();
            Debug.Log("RACE-SERVER-ROOM empty; waiting for the next racers.");
        }

        private int SlotOfClient(ulong id)
        {
            for (int i = 0; i < slots.Length; i++) if (slots[i].HasClient && slots[i].ClientId == id) return i;
            return -1;
        }

        // The last client of the previous race may leave in this same frame, in either order.
        private void OnClientConnected(ulong id)
        {
            if (SlotOfClient(id) < 0 && pending.IndexOf(id) < 0 && ArrivalOf(id) < 0)
                arrivals.Add(new PendingClients.Entry(id));
        }

        private int ArrivalOf(ulong id)
        {
            for (int i = 0; i < arrivals.Count; i++) if (arrivals[i].Id == id) return i;
            return -1;
        }

        private void CheckArrivals(double passed)
        {
            // Time before this frame's arrivals was not theirs to answer in.
            pending.Advance(passed);
            for (int i = 0; i < arrivals.Count; i++)
                if (!pending.TryAdd(arrivals[i])) Refuse(arrivals[i].Id, FullReason, "waiting list full");
            arrivals.Clear();
            for (int i = 0; i < pending.Count;)
            {
                PendingClients.Entry entry = pending[i];
                if (entry.Answer == Result.Waiting)
                {
                    i++;
                    continue;
                }
                pending.RemoveAt(i);
                switch (entry.Answer)
                {
                    case Result.Accepted: Admit(entry.Id); break;
                    case Result.Malformed: Refuse(entry.Id, ViolationReason, entry.Problem); break;
                    case Result.WrongPassword: Refuse(entry.Id, WrongPasswordReason, "wrong password"); break;
                    case Result.TimedOut: Refuse(entry.Id, NoHelloReason, "no hello in time"); break;
                    default: throw new InvalidOperationException("Unknown admission result.");
                }
            }
        }

        private void Refuse(ulong id, string reason, string problem)
        {
            if (LogRefusal())
                Debug.LogWarning($"RaceServer: client {id} {problem}; sending it away ({reason}).", this);
            manager.DisconnectClient(id, reason);
        }

        // Only strangers can repeat a refusal at will. What happens to a racer (RACE-SERVER-TIMEOUT) is always logged.
        private bool LogRefusal() => ++refusals <= RefusalLogLimit;

        private void ReportRefusals()
        {
            if (refusals > RefusalLogLimit)
                Debug.LogWarning($"RaceServer: {refusals - RefusalLogLimit} further refusals in this room.", this);
            refusals = 0;
        }

        // Gives a client that has connected a racer, or sends it away.
        private void Admit(ulong id)
        {
            if (Round != 0)
            {
                Refuse(id, AlreadyStartedReason, goSent ? "connected after the race was told to go" : "connected after setup");
                return;
            }
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].HasClient) continue;
                slots[i].ClientId = id;
                slots[i].HasClient = true;
                slots[i].Guard = new ClientGuard();
                slots[i].SentAway = false;
                slots[i].Choice = null;
                slots[i].Chosen = false;
                slots[i].AskedUnknown = false;
                // What still waits is for the client that had this racer before: answers with its clock.
                slots[i].ToOwner.Clear();
                anyClientEver = true;
                if (connectedClients == 0) fillingSince = Time.realtimeSinceStartupAsDouble;
                connectedClients++;
                roomChanged = true;
                // Whoever comes for one that left in this same frame has all the time there is.
                chooseRestarts = true;
                Debug.Log($"RACE-SERVER client {id} is racer {i}.");
                return;
            }
            Refuse(id, FullReason, "connected but all racers have a client");
        }

        // Every way of leaving ends here, and only here is a racer given up: its client left, was lost, or was sent away.
        // Netcode calls it before or after the Updates of a frame, never from inside this one (SendAway gives a reason).
        private void OnClientDisconnected(ulong id)
        {
            int arrival = ArrivalOf(id);
            if (arrival >= 0) arrivals.RemoveAt(arrival);
            int waiting = pending.IndexOf(id);
            if (waiting >= 0) pending.RemoveAt(waiting);
            int slot = SlotOfClient(id);
            if (slot < 0) return;
            slots[slot].HasClient = false;
            connectedClients--;
            roomChanged = true;
            Debug.Log($"RACE-SERVER client {id} (racer {slot}) disconnected.");
            // Before the world goes back to the start line, which puts its tick back to 0.
            Report(slot);
            if (closing) return;
            if (!stopped && goSent && Round != 0) LeaveRace(slot);
            if (connectedClients > 0) return;
            // A field that broke is no race that was run (the log says why).
            if (quitWhenEmpty) Application.Quit(stopped ? 1 : 0);
            else roomEmptied = true;
        }

        // The racer's client is gone after the go. A racer that is not over yet leaves the race, waiting or running: its world
        // stands at the start line and runs no tick more, and the others hear of it. One that is over keeps its line.
        private void LeaveRace(int index)
        {
            RaceStandings.Status status = standings[index].Status;
            if (status != RaceStandings.Status.Waiting && status != RaceStandings.Status.Running) return;
            Slot slot = slots[index];
            if (slot.Running)
            {
                core.Exclude(index);
                slot.Running = false;
                slot.World.Game.ReturnToStart();
            }
            standings.Leave(index);
            order.Leave(index);
            double now = Time.realtimeSinceStartupAsDouble;
            SendStandingsIfChanged(now);
            SendOrderIfChanged(now);
        }

        private void OnHello(ulong sender, FastBufferReader reader)
        {
            int index = SlotOfClient(sender);
            if (index < 0)
            {
                BeforeAdmission(sender, RaceNetwork.HelloMessage, reader);
                return;
            }
            Slot slot = slots[index];
            if (!slot.SentAway && !slot.Guard.ShouldDisconnect) RefuseMalformed(index, "a hello", "a second hello");
        }

        // A client has no reason to send a server message. Before admission it counts just like an early input.
        private void OnServerMessage(ulong sender, FastBufferReader reader)
        {
            int index = SlotOfClient(sender);
            if (index < 0) BeforeAdmission(sender, "unexpected message", reader);
            else if (!slots[index].SentAway && !slots[index].Guard.ShouldDisconnect)
                RefuseMalformed(index, "an unexpected message", "server-only or unnamed message");
        }

        private void BeforeAdmission(ulong sender, string name, FastBufferReader reader)
        {
            int index = pending.IndexOf(sender);
            int arrival = index < 0 ? ArrivalOf(sender) : -1;
            if (index < 0 && arrival < 0)
            {
                // Never reached as Netcode is now: it reads messages before Update, closes a refused connection at the end of
                // that same frame, and drops what comes after. So a message here means that our own lists are wrong.
                strayMessages++;
                if (strayMessages == 1) Debug.LogError($"RACE-SERVER-GUARD {name} from client {sender}, who has no racer; dropped. Any more like it are only counted.", this);
                return;
            }
            // An unreliable clock request can overtake a reliable hello. Neither it nor anything after the first
            // decision in this frame is read or counted.
            PendingClients.Entry entry = index >= 0 ? pending[index] : arrivals[arrival];
            if (name == RaceNetwork.TimeMessage || entry.Answer != Result.Waiting) return;
            Result answer = Result.Malformed;
            string problem;
            if (name != RaceNetwork.HelloMessage) problem = "message before hello";
            else if (!RaceNetwork.TryRead(reader, helloBytes, out int length)) problem = "oversized hello";
            else if (RaceWire.TryDecodeHello(helloBytes, length, out problem))
                answer = requiredHello == null || helloBytes.AsSpan(0, length).SequenceEqual(requiredHello)
                    ? Result.Accepted : Result.WrongPassword;

            if (index >= 0) pending.Record(index, answer, problem);
            else
            {
                entry.Record(answer, problem);
                arrivals[arrival] = entry;
            }
        }

        // Whether a message from a client is to be read, and whose it is. The cheap questions come first, so a flood is dropped
        // unread; every kind of message that a client has a reason to send counts toward the same rate. `now` is the time this frame began, so that everything
        // taken in one frame has the same (ClientGuard). Nothing here or in the handlers disconnects anyone: Netcode is in the
        // middle of its messages, so Update does it.
        private bool TryTakeMessage(ulong sender, string name, FastBufferReader reader, out int index, out double now)
        {
            now = Time.unscaledTimeAsDouble;
            index = SlotOfClient(sender);
            if (index < 0)
            {
                BeforeAdmission(sender, name, reader);
                return false;
            }
            Slot slot = slots[index];
            // It is being sent away: nothing more is taken from it.
            if (slot.SentAway || slot.Guard.ShouldDisconnect) return false;
            if (slot.Guard.TryTake(now)) return true;
            CountViolation(index, now, ClientGuard.Violation.TooFast, 0);
            return false;
        }

        // Tells a client what the clock here says (race.time), before the go and after: it needs that to start on time. The
        // answer goes the way of every other message to it, so that its delay is measured too.
        private void OnTime(ulong sender, FastBufferReader reader)
        {
            if (!TryTakeMessage(sender, RaceNetwork.TimeMessage, reader, out int index, out _)) return;
            if (!RaceNetwork.TryRead(reader, timeBytes, out int length))
            {
                RefuseMalformed(index, "a time request", $"{length} bytes are more than the {RaceWire.TimeBytes} of a time request");
                return;
            }
            if (!RaceWire.TryDecodeTimeRequest(timeBytes, length, out long echo, out string problem))
            {
                RefuseMalformed(index, "a time request", problem);
                return;
            }
            double clock = Time.realtimeSinceStartupAsDouble;
            slots[index].ToOwner.Send(RaceNetwork.TimeMessage, false, RaceWire.EncodeTimeAnswer(echo, clock), clock);
        }

        // Validate first. Before setup discard completed rounds and count premature future messages.
        // After setup discard every other round. For this round count input before go and duplicate
        // or post-go ready. After go check the input window until the run ends.
        private bool Stale(uint round) => Round == 0 ? round <= lastRound : round != Round;

        // What a client wants in the waiting room. Update tells the others and sends away whoever asked for a runner that is
        // not in the catalog: an honest client of another build does.
        private void OnChoice(ulong sender, FastBufferReader reader)
        {
            if (!TryTakeMessage(sender, RaceNetwork.ChoiceMessage, reader, out int index, out _)) return;
            if (!RaceNetwork.TryRead(reader, inputBytes, out int length))
            {
                RefuseMalformed(index, "a choice", "oversized choice");
                return;
            }
            if (!RaceWire.TryDecodeChoice(inputBytes, length, out string id, out bool ready, out string problem))
            {
                RefuseMalformed(index, "a choice", problem);
                return;
            }
            // It crossed the setup on its way, which is nobody's fault.
            if (Round != 0) return;
            Slot slot = slots[index];
            RunnerProfile runner = null;
            if (id.Length > 0 && id != givenRunners[index].name && (catalog == null || !catalog.TryFindRunner(id, out runner)))
            {
                slot.AskedUnknown = true;
                return;
            }
            if (slot.Choice == runner && slot.Chosen == ready) return;
            slot.Choice = runner;
            slot.Chosen = ready;
            roomChanged = true;
        }

        private void OnReady(ulong sender, FastBufferReader reader)
        {
            if (!TryTakeMessage(sender, RaceNetwork.ReadyMessage, reader, out int index, out double now)) return;
            if (!RaceNetwork.TryRead(reader, inputBytes, out int length))
            {
                RefuseMalformed(index, "a ready", "oversized ready");
                return;
            }
            if (!RaceWire.TryDecodeReady(inputBytes, length, out uint round, out string problem))
            {
                RefuseMalformed(index, "a ready", problem);
                return;
            }
            if (Stale(round)) return;
            if (Round == 0 || slots[index].Ready || goSent)
            {
                CountViolation(index, now, ClientGuard.Violation.UnexpectedReady, 0);
                return;
            }
            slots[index].Ready = true;
            Debug.Log(FormattableString.Invariant($"RACE-SERVER-READY racer={index} after={Time.realtimeSinceStartupAsDouble - setupAt:F3}"));
        }

        // Takes a client's inputs.
        private void OnInput(ulong sender, FastBufferReader reader)
        {
            if (!TryTakeMessage(sender, RaceNetwork.InputMessage, reader, out int index, out double now)) return;
            Slot slot = slots[index];
            if (!RaceNetwork.TryRead(reader, inputBytes, out int length))
            {
                RefuseMalformed(index, "an input message", $"{length} bytes are more than the {RaceWire.MaxInputBytes} inputs can take");
                return;
            }
            if (!RaceWire.TryDecodeInputs(inputBytes, length, inputs, out uint round, out int newestTick, out int count, out string problem))
            {
                RefuseMalformed(index, "an input message", problem);
                return;
            }
            if (Stale(round)) return;
            if (!goSent)
            {
                CountViolation(index, now, ClientGuard.Violation.BeforeGo, 0);
                return;
            }
            // Inputs still under way when the run ended are nobody's fault. Only here: a client whose run is over may no more
            // flood the server or send nonsense than any other.
            ChainRushGame game = slot.World.Game;
            if (slot.Running && (game.HasFailed || game.HasFinished)) return;
            bool outside = false;
            for (int i = 0; i < count; i++) if (!slot.Buffer.Receive(newestTick - count + 1 + i, inputs[i])) outside = true;
            // Before the start too: an honest client stops ClientPredictor.MaxLead ticks past the newest state it has, or past 0.
            if (outside) CountViolation(index, now, ClientGuard.Violation.OutsideWindow, newestTick);
        }

        // newestTick: the message's newest tick, or 0 when it was not read.
        private void CountViolation(int index, double now, ClientGuard.Violation kind, int newestTick)
        {
            Slot slot = slots[index];
            if (!slot.Guard.Violate(now, kind)) return;
            string where = newestTick > 0 ? $" (inputs up to tick {newestTick}, the racer is at tick {slot.World.Game.Tick})" : "";
            Debug.LogWarning($"RACE-SERVER-GUARD client {slot.ClientId} (racer {index}): first violation, {kind}{where}. Later ones are only counted.", this);
        }

        private void RefuseMalformed(int index, string what, string problem)
        {
            Slot slot = slots[index];
            if (slot.Guard.Malformed(problem)) Debug.LogWarning($"RACE-SERVER-GUARD client {slot.ClientId} (racer {index}): first violation, {what} that cannot be read: {problem}.", this);
        }

        // Tells a client to go, and why; the caller logs it. With a reason DisconnectClient sends that first and closes the
        // connection at the end of this frame, which raises OnClientDisconnected like any other leaving, so the racer is
        // given up there and only there. Until then the client still has it (SentAway). What the delay still holds back for the
        // client goes out first: its own end may be among it, and nothing can follow the closing.
        private void SendAway(Slot slot, string reason)
        {
            if (!slot.HasClient || slot.SentAway) return;
            slot.SentAway = true;
            slot.ToOwner.Pump(double.MaxValue);
            manager.DisconnectClient(slot.ClientId, reason);
        }

        private void SendEveryoneAway(string reason)
        {
            for (int i = 0; i < slots.Length; i++) SendAway(slots[i], reason);
        }

        // The clients that have a racer and have not been told to leave.
        private int ClientsStaying()
        {
            int staying = 0;
            for (int i = 0; i < slots.Length; i++) if (slots[i].HasClient && !slots[i].SentAway) staying++;
            return staying;
        }

        // The clients whose guard has had enough.
        private void SendAwayOffenders()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (!slot.HasClient || slot.SentAway || !slot.Guard.ShouldDisconnect) continue;
                Debug.LogWarning($"RACE-SERVER-GUARD client {slot.ClientId} (racer {i}) is sent away: {slot.Guard.DisconnectReason}. {slot.Guard.Summary()}.", this);
                SendAway(slot, ViolationReason);
            }
        }

        // The clients that asked for a runner this server does not have: they are of another build.
        private void SendAwayStrangers()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (!slot.HasClient || slot.SentAway || !slot.AskedUnknown) continue;
                Debug.LogWarning($"RaceServer: client {slot.ClientId} (racer {i}) chose a runner this server does not have; sending it away ({RaceClient.UnknownContentReason}).", this);
                SendAway(slot, RaceClient.UnknownContentReason);
            }
        }

        // The race has not filled in time: whoever waits need not wait any longer, and the room is free for others.
        private void SendAwayTheWaiting(double now)
        {
            if (fillTimeoutSeconds <= 0d || connectedClients == 0 || now - fillingSince < fillTimeoutSeconds) return;
            int staying = ClientsStaying();
            if (staying == 0) return;
            Debug.LogWarning($"RACE-SERVER-TIMEOUT only {staying} of {slots.Length} racers have a client {now - fillingSince:F1} s after the room began to fill; everyone is sent away ({NotFilledReason}).", this);
            SendEveryoneAway(NotFilledReason);
        }

        // The clients of running racers that have sent no input for a new tick for too long. `passed` is what this frame adds.
        // What came during a standstill of this process has been taken before (Netcode reads its messages before Update).
        private void SendAwayTheSilent(double passed)
        {
            if (inputTimeoutSeconds <= 0d) return;
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (!slot.HasClient || slot.SentAway || !slot.Running || !slot.World.Game.IsRunning) continue;
                if (slot.Buffer.Received != slot.ReceivedSeen)
                {
                    slot.ReceivedSeen = slot.Buffer.Received;
                    slot.SilentSeconds = 0d;
                    continue;
                }
                slot.SilentSeconds += passed;
                if (slot.SilentSeconds < inputTimeoutSeconds) continue;
                Debug.LogWarning($"RACE-SERVER-TIMEOUT client {slot.ClientId} (racer {i}) sent no new input for {slot.SilentSeconds:F1} s (at tick {slot.World.Game.Tick}, {slot.Buffer.Received} received); it is sent away ({NoInputReason}).", this);
                SendAway(slot, NoInputReason);
            }
        }

        // The race has gone on for too long, for the running and for those that linger after their end. No run is ended for it:
        // its client has already been told of ticks after which it was going (ClientPredictor.OnServerEnd refuses such an end).
        // With a time for the results only those that still race go: the others hear of it, and EndTheRace lets them go.
        private void SendAwayAtTheLimit(double now)
        {
            if (maxRaceSeconds <= 0d || now - startsAt < maxRaceSeconds) return;
            if (resultSeconds > 0d)
            {
                SendTheRacingAway(TimeLimitReason, now - startsAt, "the start", maxRaceSeconds);
                return;
            }
            int staying = ClientsStaying();
            if (staying == 0) return;
            Debug.LogWarning($"RACE-SERVER-TIMEOUT the race started {now - startsAt:F1} s ago, the limit is {maxRaceSeconds:F1} s; the {staying} clients still here are sent away ({TimeLimitReason}).", this);
            SendEveryoneAway(TimeLimitReason);
        }

        // Once somebody has finished the others have only so long, and once nobody races any more the clients have only so long
        // with the results: then the room is made new (RenewRoom), and whoever wants another race joins again. As at the
        // longest time, no run is ended for it. `passed` is what this frame adds.
        private void EndTheRace(double passed)
        {
            bool racing = false, finished = false;
            for (int i = 0; i < slots.Length; i++)
            {
                RaceStandings.Status status = standings[i].Status;
                racing |= IsRacing(status);
                finished |= status == RaceStandings.Status.Finished;
            }
            if (!racing)
            {
                if (resultSeconds <= 0d) return;
                overElapsed += passed;
                if (overElapsed < resultSeconds || ClientsStaying() == 0) return;
                Debug.Log($"RACE-SERVER-OVER round={Round} the race is over for everyone; the {ClientsStaying()} clients still here are sent away ({OverReason}). {RaceStandings.Describe(standings.ToArray())}");
                SendEveryoneAway(OverReason);
                return;
            }
            if (!finished || finishTimeoutSeconds <= 0d) return;
            finishElapsed += passed;
            if (finishElapsed >= finishTimeoutSeconds) SendTheRacingAway(FinishLimitReason, finishElapsed, "the first finish", finishTimeoutSeconds);
        }

        private void SendTheRacingAway(string reason, double seconds, string since, double limit)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (!slot.HasClient || slot.SentAway || !IsRacing(standings[i].Status)) continue;
                Debug.LogWarning($"RACE-SERVER-TIMEOUT client {slot.ClientId} (racer {i}) has not finished {seconds:F1} s after {since}, the limit is {limit:F1} s (at tick {slot.World.Game.Tick}); it is sent away ({reason}).", this);
                SendAway(slot, reason);
            }
        }

        private static bool IsRacing(RaceStandings.Status status) => status == RaceStandings.Status.Waiting || status == RaceStandings.Status.Running;

        // Encodes the whole field once for `tick` and sends it unreliably to every connected client (including finishers),
        // with each receiver's own input slack written in the header. Checkpoints for running racers go out reliably here too.
        private void SendField(int tick, double now)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                RaceWire.FieldRacer entry = fieldRacers[i];
                if (standings[i].Status == RaceStandings.Status.Left || (!slot.Running && !slot.Ended))
                {
                    entry.Status = RaceWire.FieldStatus.Left;
                    entry.State = null;
                    entry.Known = 0;
                }
                else if (slot.Ended)
                {
                    entry.Status = slot.EndReason == RaceWire.EndReason.Finished
                        ? RaceWire.FieldStatus.Finished : RaceWire.FieldStatus.Failed;
                    entry.State = slot.EndedState;
                    entry.Known = 0;
                }
                else
                {
                    entry.Status = RaceWire.FieldStatus.Running;
                    entry.Used = slot.Buffer.LastInput;
                    byte[] snapshot = SimSnapshotCodec.Encode(slot.World.Game.CaptureSnapshot());
                    entry.State = snapshot;
                    entry.Known = slot.Buffer.CopyUpcoming(entry.Early);
                    if (checkpointTick > 0 && tick == checkpointTick)
                        SendToOwner(slot, RaceNetwork.CheckpointMessage, RaceWire.EncodeCheckpoint(Round, snapshot), now);
                }
            }
            byte[] body = RaceWire.EncodeField(Round, tick, 0, fieldRacers);
            for (int k = 0; k < slots.Length; k++)
            {
                Slot target = slots[k];
                if (!target.HasClient || target.SentAway || standings[k].Status == RaceStandings.Status.Left) continue;
                var msg = (byte[])body.Clone();
                RaceWire.WriteFieldSlack(msg, target.Buffer.Slack);
                target.ToOwner.Send(RaceNetwork.FieldMessage, false, msg, now);
            }
        }

        // A racer's run ended: its owner is told how, with the state the last tick left. Its ended state is kept for
        // subsequent field broadcasts (never turned into Left even if its client disconnects). Every racer then hears of it
        // in the standings.
        private void OnRunEnded(int index, byte[] endedState, RaceWire.EndReason reason)
        {
            int tick = SimSnapshotCodec.TickOf(endedState);
            Slot slot = slots[index];
            slot.Ended = true;
            slot.EndedState = endedState;
            slot.EndReason = reason;
            Debug.Log($"RACE-SERVER-END racer={index} reason={reason} tick={tick}");
            double now = Time.realtimeSinceStartupAsDouble;
            SendToOwner(slot, RaceNetwork.EndMessage, RaceWire.EncodeEnd(Round, reason, endedState), now);
            standings.End(index, tick, reason);
            order.End(index);
        }

        // Every racer gets the standings, with which of them it is, behind whatever its own sender already holds. A racer
        // with no client drops them (counted in Dropped) and hears the next ones.
        private void SendStandingsIfChanged(double now)
        {
            if (standings.Version == sentStandings) return;
            sentStandings = standings.Version;
            RaceStandings.Entry[] entries = standings.ToArray();
            Debug.Log($"RACE-SERVER-STANDINGS v={standings.Version} {RaceStandings.Describe(entries)}");
            for (int k = 0; k < slots.Length; k++) SendToOwner(slots[k], RaceNetwork.StandingsMessage, RaceWire.EncodeStandings(Round, k, entries), now);
        }

        // Every racer gets the order of the racers still running, the same way, after any standings sent for the same event.
        private void SendOrderIfChanged(double now)
        {
            if (order.Version == sentOrder) return;
            sentOrder = order.Version;
            int[] places = order.ToArray();
            Debug.Log($"RACE-SERVER-ORDER v={order.Version} tick={order.ComparedTick} {RaceOrder.Describe(places)}");
            byte[] bytes = RaceWire.EncodeOrder(Round, order.ComparedTick, places);
            for (int k = 0; k < slots.Length; k++) SendToOwner(slots[k], RaceNetwork.OrderMessage, bytes, now);
        }

        // Everything for the owner but its states and the time answers shares one reliable queue, so it arrives in the order it was sent.
        private static void SendToOwner(Slot slot, string name, byte[] bytes, double now) => slot.ToOwner.Send(name, true, bytes, now);

        private void SendTo(string name, bool reliable, int slotIndex, byte[] bytes)
        {
            Slot target = slots[slotIndex];
            if (!target.HasClient)
            {
                // Nobody to send to (not connected yet, or gone): the message is dropped, and counted for the report.
                target.Dropped++;
                return;
            }
            RaceNetwork.Send(manager, name, target.ClientId, reliable, bytes);
        }

        private void FixedUpdate()
        {
            if (!began || !racersStarted || stopped) return;
            bool anyRunning = false;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i].Running && slots[i].World.Game.IsRunning) { anyRunning = true; break; }
            if (!anyRunning) return;
            try
            {
                core.StepTick();
                fieldTick++;
                for (int i = 0; i < slots.Length; i++)
                {
                    Slot slot = slots[i];
                    if (!slot.Running) continue;
                    ChainRushGame game = slot.World.Game;
                    if (game.IsRunning && game.Tick != fieldTick)
                        throw new InvalidOperationException($"RaceServer: racer {i} at tick {game.Tick}, expected {fieldTick}.");
                    core.UpdateProgress(i);
                    if (game.IsRunning)
                    {
                        standings.Advance(i, fieldTick);
                        order.Advance(i, fieldTick, game.Circuit.Laps.Progress);
                        if (checkpointTick > 0 && fieldTick % MissedLogTicks == 0)
                            Debug.Log($"RACE-SERVER-MISSED racer={i} tick={fieldTick} missed={slot.Buffer.Missed}");
                    }
                }
                // Every end is already in its owner's reliable queue before the combined standings.
                double now = Time.realtimeSinceStartupAsDouble;
                SendField(fieldTick, now);
                SendStandingsIfChanged(now);
                SendOrderIfChanged(now);
            }
            catch (Exception e)
            {
                stopped = true;
                Debug.LogException(e, this);
                Debug.LogError($"RaceServer: field stopped in round {Round} ({ServerErrorReason}).", this);
            }
        }

        private void Update()
        {
            if (!began) return;
            // First, so that nobody who came meanwhile is held against the race before, or forgotten with it.
            if (roomEmptied) RenewRoom();
            double now = Time.realtimeSinceStartupAsDouble;
            double passed = Math.Min(now - lastFrameAt, SilenceFrameSeconds);
            lastFrameAt = now;
            CheckArrivals(passed);
            if (stopped)
            {
                SendEveryoneAway(ServerErrorReason);
                return;
            }
            SendAwayOffenders();
            SendAwayStrangers();
            for (int i = 0; i < slots.Length; i++) slots[i].ToOwner.Pump(now);
            if (!anyClientEver && connectTimeoutSeconds > 0f && Time.realtimeSinceStartup - startedAt > connectTimeoutSeconds)
            {
                Debug.LogError($"RaceServer: no client within {connectTimeoutSeconds:F0} s; quitting.", this);
                Application.Quit(2);
                return;
            }
            // A client on its way out still has its racer until this frame ends; it is neither told to go nor started with.
            bool leaving = ClientsStaying() < connectedClients;
            if (Round == 0) UpdateRoom(!leaving && connectedClients == slots.Length, now, passed);
            else if (!goSent) CheckReady(now, passed);
            else if (!racersStarted)
            {
                if (now >= startsAt) StartRacers(now);
            }
            else
            {
                SendAwayTheSilent(passed);
                SendAwayAtTheLimit(now);
                EndTheRace(passed);
            }
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (slot.Running && !slot.EndReported && !slot.World.Game.IsRunning)
                {
                    slot.EndReported = true;
                    ChainRushGame game = slot.World.Game;
                    Debug.Log($"RACE-SERVER racer {i}: the run is no longer going at tick {game.Tick} (failed {game.HasFailed}, finished {game.HasFinished}).");
                }
            }
        }

        // The waiting room: fills in its time, then gives everyone theirs to choose, and begins the race.
        private void UpdateRoom(bool full, double now, double passed)
        {
            if (full != roomFull)
            {
                roomFull = full;
                roomChanged = true;
                chooseRestarts = true;
                // Those who stay have all the time to fill again, not what was left when the last one came.
                if (!full) fillingSince = now;
            }
            if (!full) SendAwayTheWaiting(now);
            else
            {
                chooseElapsed = chooseRestarts ? 0d : chooseElapsed + passed;
                chooseRestarts = false;
                bool expired = chooseTimeoutSeconds > 0d && chooseElapsed >= chooseTimeoutSeconds;
                if (expired || EveryoneHasChosen())
                {
                    if (expired) Debug.Log($"RACE-SERVER-ROOM not everyone was ready within {chooseTimeoutSeconds:F0} s; the race begins with the runners chosen so far.");
                    SendSetup(now);
                    return;
                }
            }
            TellTheRoom(now);
        }

        private bool EveryoneHasChosen()
        {
            for (int i = 0; i < slots.Length; i++) if (!slots[i].Chosen) return false;
            return true;
        }

        private RunnerProfile RunnerOf(int racer)
        {
            RunnerProfile choice = slots[racer].HasClient ? slots[racer].Choice : null;
            return choice != null ? choice : givenRunners[racer];
        }

        // Tells everyone in the waiting room who is there, what they chose and how long it lasts, when that has changed.
        private void TellTheRoom(double now)
        {
            if (!roomChanged || now - roomToldAt < RoomIntervalSeconds) return;
            roomChanged = false;
            roomToldAt = now;
            double limit = roomFull ? chooseTimeoutSeconds : fillTimeoutSeconds;
            double left = limit - (roomFull ? chooseElapsed : now - fillingSince);
            // What does not fit in the message is as good as no limit.
            int secondsLeft = limit <= 0d || left >= ushort.MaxValue - 1 ? -1 : (int)Math.Ceiling(Math.Max(0d, left));
            var seats = new RaceRoom.Seat[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                bool taken = slots[i].HasClient && !slots[i].SentAway;
                seats[i] = new RaceRoom.Seat(taken, taken && slots[i].Chosen, RunnerOf(i).name);
            }
            string track = slots[0].World.Circuit.Definition.name;
            for (int i = 0; i < slots.Length; i++)
                if (seats[i].Taken) SendToOwner(slots[i], RaceNetwork.RoomMessage, RaceWire.EncodeRoom(new RaceRoom(track, speed, seats, i, secondsLeft)), now);
        }

        private void SendSetup(double now)
        {
            Round = lastRound = checked(lastRound + 1);
            setupAt = now;
            readyElapsed = 0d;
            int gridSeed = unchecked(baseGridSeed + (int)Round);
            int[] grid = StartGrid.Assign(slots.Length, gridSeed);
            var track = slots[0].World.Circuit.Definition;
            ulong hash = TrackHash.Compute(track);
            var runners = new (string, ulong)[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                RaceWorld world = slots[i].World;
                RunnerProfile runner = RunnerOf(i);
                runners[i] = (runner.name, runner.StatsHash());
                world.Circuit.UseStartSlot(slots.Length, grid[i]);
                world.Game.ReturnToStart();
                // Every setup says it anew, so nothing of the race before is left. The model stays; this side shows none.
                world.Player.Configure(runner, SpeedScale.Of(speed));
            }
            Debug.Log($"RACE-SERVER-SETUP round={Round} track={track.name} speed={speed} seed={gridSeed} slots={string.Join(",", grid)} runners={string.Join(",", Array.ConvertAll(runners, runner => runner.Item1))}");
            for (int i = 0; i < slots.Length; i++)
            {
                var setup = new RoundSetup(Round, track.name, hash, speed, gridSeed, runners, i, interaction);
                SendToOwner(slots[i], RaceNetwork.SetupMessage, setup.Encode(), now);
            }
        }

        private void CheckReady(double now, double passed)
        {
            readyElapsed += passed;
            bool expired = readyTimeoutSeconds > 0d && readyElapsed >= readyTimeoutSeconds;
            int mask = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (!slot.HasClient || slot.SentAway) continue;
                if (slot.Ready) mask |= 1 << i;
                else if (!expired) return;
                else SendAway(slot, NotReadyReason);
            }
            if (mask == 0) return;
            goSent = true;
            startsAt = now + StartDelaySeconds;
            Debug.Log($"RACE-SERVER-GO mask={mask} starts in {StartDelaySeconds:F0} s.");
            byte[] bytes = RaceWire.EncodeGo(Round, slots.Length, mask, bufferTicks, startsAt);
            for (int i = 0; i < slots.Length; i++)
            {
                if ((mask & (1 << i)) != 0) SendToOwner(slots[i], RaceNetwork.GoMessage, bytes, now);
                else
                {
                    standings.Leave(i);
                    order.Leave(i);
                }
            }
            SendStandingsIfChanged(now);
            SendOrderIfChanged(now);
        }

        // Starts every racer that has a client in this one frame, so the worlds step together from here and a tick of one
        // run is the same moment as that tick of every other. A racer without a client is not started: it left after the go.
        private void StartRacers(double now)
        {
            core.Reset();
            fieldTick = 0;
            racersStarted = true;
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (!slot.HasClient || slot.SentAway || !slot.Ready)
                {
                    core.Exclude(i);
                    continue;
                }
                ChainRushGame game = slot.World.Game;
                game.SetInputSource(slot.Buffer);
                game.StartRun();
                // Netcode would only refuse it in a debug build (RaceWire.MaxStateBytes). Snapshot size does not change during a run.
                int snapshotBytes = SimSnapshotCodec.Encode(game.CaptureSnapshot()).Length;
                int maxFieldBytes = RaceWire.MaxFieldBytes(slots.Length, snapshotBytes);
                if (maxFieldBytes <= RaceWire.MaxStateBytes) continue;
                for (int j = 0; j <= i; j++)
                    if (slots[j].HasClient && !slots[j].SentAway && slots[j].Ready) slots[j].World.Game.ReturnToStart();
                stopped = true;
                Debug.LogError($"RaceServer: a field of {slots.Length} racers can be {maxFieldBytes} bytes, more than the {RaceWire.MaxStateBytes} one unreliable message may have; the race does not start ({ServerErrorReason}).", this);
                SendEveryoneAway(ServerErrorReason);
                return;
            }
            for (int i = 0; i < slots.Length; i++)
            {
                Slot slot = slots[i];
                if (!slot.HasClient || slot.SentAway || !slot.Ready) continue;
                slot.Running = true;
                slot.ReceivedSeen = slot.Buffer.Received;
                slot.SilentSeconds = 0d;
                Debug.Log($"RACE-SERVER racer {i} started on frame {Time.frameCount} with {slot.Buffer.Buffered} inputs buffered.");
                standings.Start(i);
                order.Start(i);
            }
            // The starts go out together, before tick 0's field broadcast and initial order.
            SendStandingsIfChanged(now);
            for (int i = 0; i < slots.Length; i++)
            {
                if (!slots[i].Running) continue;
                standings.Advance(i, 0);
                order.Advance(i, 0, slots[i].World.Game.Circuit.Laps.Progress);
            }
            SendField(0, now);
            SendOrderIfChanged(now);
        }

        private void Report(int i)
        {
            Slot slot = slots[i];
            if (slot.Buffer == null) return;
            // The messages for this racer that were lost on purpose: fields and time answers (Configure's lossRate).
            int lost = slot.ToOwner.Lost;
            Debug.Log($"RACE-SERVER-DONE racer={i} ticks={slot.World.Game.Tick} received={slot.Buffer.Received} missed={slot.Buffer.Missed} late={slot.Buffer.Late} buffered={slot.Buffer.Buffered} dropped={slot.Dropped} violations={slot.Guard.Violations} lost={lost}");
        }

        private void OnDestroy()
        {
            // Netcode still tells of every client that leaves with the server.
            loader?.Cancel();
            RestoreStepping();
            closing = true;
            ReportRefusals();
            if (began) Application.runInBackground = ranInBackground;
            if (strayMessages > 0) Debug.LogWarning($"RACE-SERVER-GUARD {strayMessages} messages in all came from clients with no racer.", this);
            if (slots != null)
                for (int i = 0; i < slots.Length; i++)
                {
                    slots[i]?.Detach();
                    if (began && slots[i].World.Game != null) slots[i].World.Game.ManualStart = true;
                }
            RaceNetwork.Destroy(manager);
        }
    }
}
