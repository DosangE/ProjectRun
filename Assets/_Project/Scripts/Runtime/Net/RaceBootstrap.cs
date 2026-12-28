using System;
using System.Collections;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Bots;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.Net.Client;
using ProtoHarness.Net.Server;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProtoHarness.Net
{
    // Turns a standalone player into a race server (-raceServer) or a scripted client (-raceClient) from the command line;
    // the editor and every other player ignore this.
    //   server: -racePort, -raceRacers, -raceBuffer (the input slack the clients are to keep, in ticks), -raceDelayMs, -raceJitterMs, -raceSeed, -raceConnectTimeout (s, 0 = wait forever),
    //           -raceListen (IP, default 127.0.0.1), -raceNoInteraction (no value: disable contact, draft and catch-up),
    //           -raceTrack Circuit_Stadium, -raceSpeed Fast, -raceRunners (comma-separated asset names, default RunnerProfile_Alpha for each; a client may choose another),
    //           -raceGridSeed (random if absent, plus the round number), -raceReadyTimeout (30 seconds, 0 = unlimited),
    //           -raceChooseTimeout (s a full waiting room has until everyone is ready; then the race begins with what they chose, 60, 0 = unlimited),
    //           -raceLossPct (whole percent of the states, positions and time answers lost, for tests; 0 = none),
    //           -raceCheckpointTick (for tests: the state after this tick also goes out reliably, 0 = none; give it the clients' -raceTicks, a client ends on it),
    //           -raceFillTimeout (s from the first client until the race must have filled), -raceInputTimeout (s a running racer's client may send no new input;
    //           a client past its -raceTicks sends none), -raceMaxSeconds (s from the start until everyone still there is sent away),
    //           -raceFinishTimeout (s from the first finish until those still racing are sent away, 60), each 0 = no limit,
    //           -raceResultSeconds (s from the last end until the clients are sent away and the room opens for the next race, 3, 0 = they stay),
    //           -raceQuitWhenEmpty (no value: end the process when the last client has left, instead of waiting for the next race)
    //   client: -racePort, one of -raceInputLog (a file written by InputLogFile) / -raceLive (keyboard controls) /
    //           -raceBot Easy|Normal|Hard (live closed-loop RaceBot), -raceTicks, -raceDelayMs, -raceJitterMs, -raceSeed, -raceTimeout (s, 0 = forever),
    //           -raceAddress (server IP, default 127.0.0.1), -raceRunner (asset name of the runner it chooses, default the server's),
    //           -raceLossPct (whole percent of the input messages and time requests lost, for tests; 0 = none),
    //           -raceStaySeconds (for tests: s it stays connected after it is done), -raceNeverReady (for tests: withhold ready)
    //   both: -racePassword (optional, 1 to 32 UTF-8 bytes, not beginning with -race; visible on the command line and sent in clear text)
    // Both take the catalog from the opening scene and load fresh race worlds. The whole game opens on its title, which has
    // none: there the race scene is opened first, as it is saved.
    public static class RaceBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Run()
        {
            string[] args = Environment.GetCommandLineArgs();
            bool server = Array.IndexOf(args, "-raceServer") >= 0;
            bool client = Array.IndexOf(args, "-raceClient") >= 0;
            if (!server && !client) return;
            OrQuit(() =>
            {
                if (server && client) throw new ArgumentException("RaceBootstrap: -raceServer and -raceClient are exclusive.");
                // A headless player would otherwise draw frames as fast as it can and still emit audio on Windows.
                Application.targetFrameRate = 100;
                if (Application.isBatchMode) { AudioListener.pause = true; AudioListener.volume = 0f; }
                if (FindAssembler(SceneManager.GetActiveScene()) != null)
                {
                    Begin(args, server);
                    return;
                }
                // LoadScene only logs when the build has no such scene, and this process would then wait for good.
                if (!Application.CanStreamedLevelBeLoaded(RaceLaunch.RaceScene))
                    throw new InvalidOperationException($"RaceBootstrap: this build has no scene '{RaceLaunch.RaceScene}'.");
                SceneManager.sceneLoaded += OnLoaded;
                SceneManager.LoadScene(RaceLaunch.RaceScene);

                void OnLoaded(Scene scene, LoadSceneMode mode)
                {
                    SceneManager.sceneLoaded -= OnLoaded;
                    OrQuit(() => Begin(args, server));
                }
            });
        }

        private static void Begin(string[] args, bool server)
        {
            if (server) StartServer(args);
            else StartClient(args);
        }

        private static void OrQuit(Action start)
        {
            try
            {
                start();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Application.Quit(1);
            }
        }

        private static void StartServer(string[] args)
        {
            var host = new GameObject("RaceServer");
            var server = host.AddComponent<RaceServer>();
            string speedName = Option(args, "-raceSpeed", nameof(SpeedClass.Fast));
            if (!Enum.TryParse(speedName, false, out SpeedClass speed) || !Enum.IsDefined(typeof(SpeedClass), speed)
                || speed.ToString() != speedName) throw new ArgumentException("Unknown race speed.");
            server.Launch(
                IntArg(args, "-raceRacers", 2),
                (ushort)IntArg(args, "-racePort", 7790),
                IntArg(args, "-raceBuffer", 3),
                IntArg(args, "-raceDelayMs", 0) / 1000d,
                IntArg(args, "-raceJitterMs", 0) / 1000d,
                IntArg(args, "-raceSeed", 1),
                IntArg(args, "-raceConnectTimeout", 120),
                lossRate: IntArg(args, "-raceLossPct", 0) / 100d,
                checkpointTick: IntArg(args, "-raceCheckpointTick", 0),
                fillTimeoutSeconds: IntArg(args, "-raceFillTimeout", 120),
                inputTimeoutSeconds: IntArg(args, "-raceInputTimeout", 10),
                maxRaceSeconds: IntArg(args, "-raceMaxSeconds", 900),
                quitWhenEmpty: Array.IndexOf(args, "-raceQuitWhenEmpty") >= 0,
                password: Password(args),
                trackId: Option(args, "-raceTrack", "Circuit_Stadium"), speed: speed,
                runnerIds: Option(args, "-raceRunners", null)?.Split(','),
                gridSeed: Array.IndexOf(args, "-raceGridSeed") < 0 ? (int?)null : IntArg(args, "-raceGridSeed", 0),
                readyTimeoutSeconds: IntArg(args, "-raceReadyTimeout", 30),
                interaction: Array.IndexOf(args, "-raceNoInteraction") < 0,
                listenAddress: Option(args, "-raceListen", "127.0.0.1"),
                chooseTimeoutSeconds: IntArg(args, "-raceChooseTimeout", 60),
                finishTimeoutSeconds: IntArg(args, "-raceFinishTimeout", 60),
                resultSeconds: IntArg(args, "-raceResultSeconds", 3));
        }

        private static void StartClient(string[] args)
        {
            if (!System.Net.IPAddress.TryParse(Option(args, "-raceAddress", "127.0.0.1"), out var address))
                throw new ArgumentException("Expected an IP address for -raceAddress.");
            bool hasLog = Array.IndexOf(args, "-raceInputLog") >= 0;
            bool livePlay = Array.IndexOf(args, "-raceLive") >= 0;
            bool liveBot = Array.IndexOf(args, "-raceBot") >= 0;
            int modes = (hasLog ? 1 : 0) + (livePlay ? 1 : 0) + (liveBot ? 1 : 0);
            if (modes != 1)
                throw new ArgumentException("RaceBootstrap: specify exactly one of -raceInputLog, -raceLive, or -raceBot.");

            RaceCatalog catalog = CatalogOf(SceneManager.GetActiveScene());
            string runnerId = Option(args, "-raceRunner", "");
            if (runnerId.Length > 0 && !catalog.TryFindRunner(runnerId, out _)) throw new ArgumentException($"Unknown -raceRunner '{runnerId}'.");
            var host = new GameObject("RaceClient");
            host.SetActive(false);
            var client = host.AddComponent<RaceClient>();
            IInputSource source;
            int defaultTicks;
            if (hasLog)
            {
                InputLog log = InputLogFile.Load(StringArg(args, "-raceInputLog"));
                source = new InputReplay(log);
                defaultTicks = log.Count;
            }
            else if (livePlay)
            {
                source = new KeyboardMouseInputSource();
                defaultTicks = 12000;
            }
            else
            {
                string diffName = StringArg(args, "-raceBot");
                if (!Enum.TryParse(diffName, false, out BotDifficulty diff) || !Enum.IsDefined(typeof(BotDifficulty), diff)
                    || diff.ToString() != diffName) throw new ArgumentException($"Unknown -raceBot difficulty '{diffName}'.");
                BotTuning tuning = diff == BotDifficulty.Easy ? BotTuning.Easy
                    : diff == BotDifficulty.Normal ? BotTuning.Normal : BotTuning.Hard;
                source = new DeferredBotInput(client, tuning);
                defaultTicks = 12000;
            }
            client.Configure(catalog, source, address.ToString(),
                (ushort)IntArg(args, "-racePort", 7790),
                IntArg(args, "-raceDelayMs", 0) / 1000d,
                IntArg(args, "-raceJitterMs", 0) / 1000d,
                IntArg(args, "-raceSeed", 1),
                IntArg(args, "-raceTicks", defaultTicks),
                showRemote: true, quitWhenDone: !livePlay,
                timeoutSeconds: IntArg(args, "-raceTimeout", 0),
                lossRate: IntArg(args, "-raceLossPct", 0) / 100d,
                staySeconds: IntArg(args, "-raceStaySeconds", 1),
                password: Password(args));
            client.RunnerId = runnerId;
            client.NeverReady = Array.IndexOf(args, "-raceNeverReady") >= 0;
            host.SetActive(true);
            client.Begin();
        }

        // Creates a live closed-loop RaceBot once RaceClient has assembled its local world for this racer.
        private sealed class DeferredBotInput : IInputSource
        {
            private readonly RaceClient client;
            private readonly BotTuning tuning;
            private RaceBot bot;

            public DeferredBotInput(RaceClient client, BotTuning tuning)
            {
                this.client = client;
                this.tuning = tuning;
            }

            public void Poll() => bot?.Poll();
            public void Clear() => bot?.Clear();

            public TickInput Consume()
            {
                if (bot == null)
                {
                    if (client.Predictor == null) throw new InvalidOperationException("RaceBootstrap: bot consumed before predictor was ready.");
                    ChainRushGame w = client.WorldOf(client.Predictor.You);
                    if (w == null || w.Player == null || w.Circuit == null)
                        throw new InvalidOperationException("RaceBootstrap: bot world is missing required components.");
                    GrappleController grapple = w.Player.GetComponent<GrappleController>();
                    if (grapple == null) throw new InvalidOperationException("RaceBootstrap: bot runner has no GrappleController.");
                    bot = new RaceBot(w, w.Player, grapple, w.Circuit, tuning);
                }
                return bot.Consume();
            }
        }

        private static string Option(string[] args, string name, string fallback) =>
            Array.IndexOf(args, name) < 0 ? fallback : StringArg(args, name);

        private static RaceAssembler AssemblerOf(Scene scene)
        {
            RaceAssembler assembler = FindAssembler(scene);
            if (assembler == null) throw new InvalidOperationException("RaceBootstrap: missing race assembler.");
            return assembler;
        }

        private static RaceAssembler FindAssembler(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                var assembler = root.GetComponentInChildren<RaceAssembler>(true);
                if (assembler != null) return assembler;
            }
            return null;
        }

        internal static RaceCatalog CatalogOf(Scene scene)
        {
            RaceCatalog catalog = AssemblerOf(scene).Catalog;
            if (catalog == null) throw new InvalidOperationException("RaceBootstrap: missing race catalog.");
            if (!catalog.TryValidate(out string error)) throw new InvalidOperationException(error);
            return catalog;
        }

        // Drive the loader and wait for Start to finish the assembly. Exceptions in nested Unity
        // coroutines would bypass the caller's failure path, so advance the iterator here.
        internal static IEnumerator Assemble(RaceWorldLoader loader, RaceSetup setup, LoadSceneParameters how,
            MonoBehaviour owner, Action<RaceWorld> completed, Func<bool> cancelled = null)
        {
            IEnumerator load = loader.Load(setup, how);
            while (true)
            {
                try
                {
                    if (!load.MoveNext()) break;
                }
                catch (Exception e)
                {
                    Debug.LogException(e, owner);
                    loader.Cancel();
                    yield break;
                }
                yield return load.Current;
                if (cancelled != null && cancelled()) yield break;
            }
            if (!loader.Succeeded)
            {
                Debug.LogError(loader.Error, owner);
                yield break;
            }
            RaceAssembler assembler = AssemblerOf(loader.Scene);
            while (assembler != null && assembler.isActiveAndEnabled && assembler.IsAssembling)
            {
                yield return null;
                if (cancelled != null && cancelled()) yield break;
            }
            if (assembler == null || !assembler.isActiveAndEnabled || !loader.World.Game.isActiveAndEnabled)
            {
                Debug.LogError("RaceBootstrap: assembly stopped.", owner);
                yield break;
            }
            completed(loader.World);
        }

        private static string Password(string[] args)
        {
            const string name = "-racePassword";
            if (Array.IndexOf(args, name) < 0) return null;
            string value = StringArg(args, name);
            // With the value left out the next option would become the password, and nobody would be told: the log only says
            // that there is one. The message leaves the value out too.
            if (value.StartsWith("-race", StringComparison.Ordinal))
                throw new ArgumentException($"RaceBootstrap: {name} needs a value, and it cannot begin with -race.");
            return value;
        }

        private static int IntArg(string[] args, string name, int fallback)
        {
            int index = Array.IndexOf(args, name);
            if (index < 0) return fallback;
            if (index + 1 >= args.Length || !int.TryParse(args[index + 1], out int value))
                throw new ArgumentException($"RaceBootstrap: {name} needs an integer value.");
            return value;
        }

        private static string StringArg(string[] args, string name)
        {
            int index = Array.IndexOf(args, name);
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException($"RaceBootstrap: {name} needs a value.");
            return args[index + 1];
        }
    }
}
