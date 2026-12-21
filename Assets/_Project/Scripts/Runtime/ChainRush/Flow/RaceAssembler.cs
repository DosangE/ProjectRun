using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Bots;
using ProtoHarness.ChainRush.Control;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using ProtoHarness.ChainRush.Flow.Maker;
using ProtoHarness.ChainRush.Track;
#endif
using ProtoHarness.ChainRush.Tutorial;
using ProtoHarness.ChainRush.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ProtoHarness.ChainRush.Flow
{
    // Puts the race scene together from the lobby's RaceSetup (RaceLaunch): swaps in the chosen track definition before
    // the circuit is built, gives the runner the chosen profile at the chosen speed class (SpeedScale) and its look, loads the track's environment scene additively, then counts the race in. A finish
    // goes to the best records (BestRecords) and, when it is the best for its track and speed, becomes the ghost there
    // (GhostFiles), which every race there shows running alongside, whichever runner (GhostRunner). After the race, ESC or the HUD's button goes back to the lobby. Without a request (the scene opened directly) it does nothing and
    // the scene runs as saved, Enter to start. A tutorial (RaceMode.Tutorial) lays the round floor instead of a road, has a
    // TutorialDirector run its stages, and keeps no record or ghost.
    // A race with opponents (RaceSetup.WithOpponents) loads one more copy of the race scene for each of them, on a physics
    // scene of its own, and hands them to a RaceField that steps every world on the same tick; only then does it count the
    // race in. In such a copy (RaceSetup.IsOpponentWorld) this assembles the simulation and the runner's model and
    // switches off everything else there is to see or hear: the player's world draws the road and plays the sound.
    // Runs before the game and the circuit so the definition is in place when either Awake builds the circuit.
    [DefaultExecutionOrder(-100)]
    public sealed class RaceAssembler : MonoBehaviour
    {
        [SerializeField] private ChainRushGame game;
        [SerializeField] private CircuitRace circuit;
        [SerializeField] private RunnerMotor player;
        [Tooltip("The race camera, which draws the track look's sky (UseSky).")]
        [SerializeField] private Camera viewCamera;
        [Tooltip("Which face the runner wears: off the closed one (visor), on the open one (goggles). Set in the editor; no lobby page picks it.")]
        [SerializeField] private bool openFace;
        private RaceSetup setup;
        private bool launched;
        private bool countedIn;
        private bool leaving;
        private bool wasFinished;
        // Read on first use (DefaultRecords, DefaultGhosts): a test sets those before the race scene loads.
        private BestRecords records;
        private GhostFiles ghosts;
        // The run's path so far, for the ghost of a new best (M4). Read after each tick, never by the simulation.
        private readonly GhostTrace trace = new GhostTrace();
        private bool traceBroken;
        private bool started;
        private GhostRunner ghost;
        // A finish in this race saved a new ghost; the next count-in shows it.
        private bool ghostReplaced;
        private TutorialDirector tutorial;
        private RaceField field;
        // A request for an opponent's world is waiting in RaceLaunch for the copy being loaded to take.
        private bool requestedWorld;
        private Scene loadedOpponent;
        // The opponents' copies of the race scene loaded so far, unloaded again if the race cannot be assembled.
        private readonly System.Collections.Generic.List<Scene> opponentScenes = new System.Collections.Generic.List<Scene>();

        // The opponents' worlds and their stepping, in a race with opponents once it is assembled; null otherwise.
        public RaceField Field => field;

        // Where a finish from the lobby is kept (the player's records; a test gives its own).
        // Changing it once the race is set up shows the ghost again against this store's record, as Ghosts does.
        public BestRecords Records
        {
            get => records ??= DefaultRecords ?? BestRecords.Player;
            set
            {
                records = value ?? throw new System.ArgumentNullException(nameof(value));
                if (started) ShowGhost();
            }
        }
        // Where the ghost of each track and speed's best is kept (the player's ghosts; a test gives its own folder). Changing it once
        // the race is set up shows that store's ghost instead, as the lobby reads its records again when they change.
        public GhostFiles Ghosts
        {
            get => ghosts ??= DefaultGhosts ?? GhostFiles.Player;
            set
            {
                ghosts = value ?? throw new System.ArgumentNullException(nameof(value));
                if (started) ShowGhost();
            }
        }
        // Test-only seams: when set before the race scene loads, new races use these stores instead of the player's, so
        // a race that reads its record and ghost in Start never reads the player's (LobbyMenu.DefaultRecords likewise).
        public static BestRecords DefaultRecords { get; set; }
        public static GhostFiles DefaultGhosts { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDefaultStores()
        {
            DefaultRecords = null;
            DefaultGhosts = null;
        }

        // The best run here racing alongside (M4-3), or null when there is none (or its file could not be read).
        public GhostRunner Ghost => ghost;
        // The tutorial's stages in a tutorial; null in a race.
        public TutorialDirector Tutorial => tutorial;
        public bool HasGhost => ghost != null;
        public enum FinishKeepOutcome
        {
            TestDrive,
            BelowMinimum,
            Submit,
        }

        // Pure decision for KeepFinish so EditMode tests cover test drives, below-minimum finishes and submissions.
        public static FinishKeepOutcome KeepDecision(int ticks, int minTicks, bool keepRecord)
        {
            if (minTicks < 1) throw new System.ArgumentOutOfRangeException(nameof(minTicks), minTicks, "A finish takes at least one tick.");
            if (!keepRecord) return FinishKeepOutcome.TestDrive;
            if (ticks < minTicks) return FinishKeepOutcome.BelowMinimum;
            return FinishKeepOutcome.Submit;
        }

        // Whether the last finish beat the best record for its track and speed class.
        public bool LastFinishWasBest { get; private set; }
        // Whether the last finish also saved its ghost (false when the best was kept without a ghost because the path was incomplete).
        public bool LastFinishKeptGhost { get; private set; }
        // The last finish against the records kept before it, for the result screen (M4-2). Valid once HasLastFinish.
        public FinishComparison LastFinish { get; private set; }
        public bool HasLastFinish { get; private set; }

        // Whether this race came from the lobby (and so goes back to it).
        public bool IsLaunched => launched;
        // Launched, and the environment is still loading: the countdown has not begun.
        public bool IsAssembling => launched && !countedIn;
        public RaceSetup Setup => setup;

        private void Awake()
        {
            if (game == null || circuit == null || player == null || viewCamera == null)
            {
                Debug.LogError("RaceAssembler: game, circuit, player and the view camera are required.", this);
                enabled = false;
                return;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (TrackEditorSession.TryTakeEditorEntry(out TrackData draft, out TrackLook[] looks, out _, out CustomTrackFiles store, out string notice))
            {
                EnterTrackMaker(draft, looks, store, notice);
                return;
            }
#endif
            if (!RaceLaunch.TryTake(out setup))
            {
                Debug.Log("RaceAssembler: no race was requested; the scene runs as saved (opened directly).", this);
                return;
            }
            if (setup.Mode == RaceMode.Bots && !setup.IsOpponentWorld && setup.OpponentCount == 0)
            {
                StopAssembling("a bot race needs opponents.");
                return;
            }
            // An opponent's world has nothing to show from its own camera, hear through its own listener or light with its
            // own sun, even when it fails to assemble below: two AudioListeners log on every frame they are both on, and a
            // copy's sun beside the player's lights the player's world twice until Start hides the rest.
            if (setup.IsOpponentWorld)
                foreach (GameObject root in gameObject.scene.GetRootGameObjects())
                {
                    foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                    foreach (Camera camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                    foreach (Light lamp in root.GetComponentsInChildren<Light>(true)) lamp.enabled = false;
                }
            // Only what the simulation can race today: multi is locked in the lobby.
            if (setup.Mode == RaceMode.Multi)
            {
                Debug.LogError($"RaceAssembler: {setup.Mode} at {setup.Speed} cannot be raced yet (multi: M7).", this);
                game.enabled = false;
                enabled = false;
                return;
            }
            // Records and ghosts are named by the track's definition asset (BestRecords, GhostFiles).
            if (string.IsNullOrEmpty(setup.Track.name))
            {
                Debug.LogError($"RaceAssembler: the track '{setup.Title}' has no asset name to keep its records under.", this);
                game.enabled = false;
                enabled = false;
                return;
            }
            circuit.UseDefinition(setup.Track);
            bool isTutorial = setup.Mode == RaceMode.Tutorial;
            if (isTutorial) circuit.UseArena(TutorialCourse.RingRadius, TutorialCourse.IslandRadius, TutorialCourse.FloorRadius);
            if (setup.Look != null)
            {
                circuit.UseLook(setup.Look);
                game.UseTrackSounds(setup.Look.Music, setup.Look.Ambience);
            }
            player.Configure(setup.Runner, SpeedScale.Of(setup.Speed));
            if (setup.Runner.Look != null && !TryDress(setup.Runner.Look)) return;
            launched = true;
            // Enter waits for the field (CountIn gives it back): a run started while the opponents' worlds load would have
            // no grid slot and no opponents (Codex review 2026-11-14). Set in Awake, before any Update can read it.
            if (!setup.IsOpponentWorld && setup.OpponentCount > 0) game.ManualStart = false;
            if (setup.IsOpponentWorld) return;
            if (isTutorial)
            {
                player.ReachPolesFrom(TutorialCourse.FloorRadius);
                tutorial = gameObject.AddComponent<TutorialDirector>();
                tutorial.Initialize(game, player, circuit.LightMaterial, setup.FirstStage);
                return;
            }
            if (setup.Mode != RaceMode.Bots) game.TickCompleted += RecordTick;
        }

        private void OnDestroy()
        {
            if (launched && game != null) game.TickCompleted -= RecordTick;
            SceneManager.sceneLoaded -= OpponentLoaded;
            // A copy that was being loaded when the race was left will not take its request; the next race must not find it.
            if (requestedWorld) RaceLaunch.Clear();
            // The ring was made for this tutorial (TutorialCourse.Setup), so it goes with it — even if TryDress stopped Awake before TutorialDirector was added.
            if (setup.Mode == RaceMode.Tutorial && setup.Track != null) Destroy(setup.Track);
        }

        // Tick 1 is a new run (a restart starts over). Ticks arrive in order in a single race; if one does not, this run
        // has no ghost rather than a wrong one.
        private void RecordTick(int tick)
        {
            if (tick == 1)
            {
                trace.Clear();
                traceBroken = false;
            }
            if (traceBroken) return;
            if (trace.Count >= GhostTrace.MaxTicks)
            {
                Debug.LogError($"RaceAssembler: the run went past {GhostTrace.MaxTicks} ticks; this run will keep no ghost.", this);
                traceBroken = true;
                return;
            }
            if (tick != trace.Count + 1)
            {
                Debug.LogError($"RaceAssembler: tick {tick} came after {trace.Count}; this run will keep no ghost.", this);
                traceBroken = true;
                return;
            }
            trace.Add(player.transform.position, player.Heading);
        }

        // Puts the runner's look on the race's runner model (presentation only, RunnerLook). A look that does not fit
        // the model is refused loudly and the race is not run in it: there is no right look to fall back to.
        private bool TryDress(GameObject look)
        {
            Transform body = player.TryGetComponent(out RunnerTilt tilt) ? tilt.Body : null;
            RunnerVisual model = body != null ? body.GetComponentInChildren<RunnerVisual>(true) : null;
            if (model == null)
            {
                Debug.LogError($"RaceAssembler: the runner has no RunnerTilt with a body that has a RunnerVisual to wear the look '{look.name}'.", this);
                game.enabled = false;
                enabled = false;
                return false;
            }
            try
            {
                // A look with no RunnerVisual does not fit the model either: refused as RunnerLook refuses any other misfit.
                RunnerVisual wanted = look.GetComponentInChildren<RunnerVisual>(true);
                if (wanted == null) throw new System.ArgumentException($"RaceAssembler: the look '{look.name}' has no RunnerVisual.", nameof(look));
                RunnerLook.Apply(model, wanted, openFace);
            }
            catch (System.ArgumentException e)
            {
                Debug.LogException(e, this);
                game.enabled = false;
                enabled = false;
                return false;
            }
            return true;
        }

        private void Start()
        {
            if (!launched) return;
            started = true;
            if (setup.IsOpponentWorld)
            {
                // Every Awake of the copy has run, so its road is laid and can be hidden. The field starts its run.
                HideAllButTheRunner();
                countedIn = true;
                return;
            }
            if (setup.Look != null && setup.Look.Sky != null) UseSky(setup.Look);
            if (setup.Look != null && setup.Look.OwnLight) UseLight(setup.Look);
            if (tutorial == null) ShowGhost();
            if (setup.EnvironmentScene.Length == 0)
            {
                GatherTheField();
                return;
            }
            AsyncOperation load = SceneManager.LoadSceneAsync(setup.EnvironmentScene, LoadSceneMode.Additive);
            if (load == null)
            {
                Debug.LogError($"RaceAssembler: could not load the environment scene '{setup.EnvironmentScene}'. Is it in the build's scene list?", this);
                game.enabled = false;
                enabled = false;
                return;
            }
            load.completed += _ => GatherTheField();
        }

        // Counts the race in, after loading the opponents' worlds when the race has opponents.
        private void GatherTheField()
        {
            if (setup.OpponentCount == 0) CountIn();
            else StartCoroutine(LoadOpponents());
        }

        // One copy of the race scene for each opponent, one after another (RaceLaunch holds one request at a time), each
        // on a physics scene of its own; then the field that steps them with the player's game, and the count-in. A copy
        // that does not come up as a race world, or whose own assembler refused its setup (and switched its game off),
        // stops the race, loudly: there is no race to run without it.
        private System.Collections.IEnumerator LoadOpponents()
        {
            var worlds = new System.Collections.Generic.List<RaceWorld>(setup.OpponentCount);
            var inputs = new System.Collections.Generic.List<IInputSource>(setup.OpponentCount);
            for (int i = 0; i < setup.OpponentCount; i++)
            {
                if (leaving) yield break;
                RaceLaunch.Request(setup.ForOpponent(i));
                requestedWorld = true;
                loadedOpponent = default;
                SceneManager.sceneLoaded += OpponentLoaded;
                AsyncOperation load = SceneManager.LoadSceneAsync(RaceLaunch.RaceScene, RaceWorld.IsolatedLoad);
                if (load == null)
                {
                    StopAssembling($"could not load a copy of the scene '{RaceLaunch.RaceScene}' for opponent {i}. Is it in the build's scene list?");
                    yield break;
                }
                yield return load;
                SceneManager.sceneLoaded -= OpponentLoaded;
                Scene copy = loadedOpponent;
                if (!copy.IsValid() || !copy.isLoaded)
                {
                    StopAssembling($"the sceneLoaded event did not supply opponent {i}'s world.");
                    yield break;
                }
                opponentScenes.Add(copy);
                if (RaceLaunch.HasPending)
                {
                    StopAssembling($"the world loaded for opponent {i} did not take its race setup.");
                    yield break;
                }
                requestedWorld = false;
                RaceWorld world;
                try
                {
                    world = RaceWorld.FromScene(copy);
                }
                catch (System.Exception e) when (e is System.ArgumentException || e is System.InvalidOperationException)
                {
                    Debug.LogException(e, this);
                    StopAssembling($"the scene loaded for opponent {i} is not a race world.");
                    yield break;
                }
                RaceAssembler its = AssemblerOf(copy);
                if (its == null || !its.IsLaunched || !its.enabled || !world.Game.enabled)
                {
                    StopAssembling($"the world loaded for opponent {i} did not assemble itself (see its error before this).");
                    yield break;
                }
                worlds.Add(world);
                // Every difficulty is a RaceBot preset; Easy was CircuitBot (no technique at all) until Phase C-4 (user
                // 2026-12-08). CircuitBot stays the fixed bot of the tests and the circuit fingerprint.
                inputs.Add(new RaceBot(world.Game, world.Player, world.Grapple, world.Circuit,
                    setup.Difficulty == BotDifficulty.Easy ? BotTuning.Easy
                    : setup.Difficulty == BotDifficulty.Normal ? BotTuning.Normal : BotTuning.Hard));
            }
            if (setup.Mode == RaceMode.Bots)
            {
                try
                {
                    int count = worlds.Count + 1;
                    int[] slots = StartGrid.Assign(count, setup.Seed);
                    circuit.UseStartSlot(count, slots[0]);
                    game.ReturnToStart();
                    for (int i = 0; i < worlds.Count; i++) worlds[i].Circuit.UseStartSlot(count, slots[i + 1]);
                }
                catch (System.ArgumentException e)
                {
                    // A start section too narrow for the grid (StartGrid, docs/COURSE.md §7-2a): no race to run on it.
                    Debug.LogException(e, this);
                    StopAssembling("the start grid does not fit this track's start section.");
                    yield break;
                }
            }
            field = gameObject.AddComponent<RaceField>();
            try
            {
                field.Initialize(game, worlds, inputs);
            }
            catch (System.ArgumentException e)
            {
                Debug.LogException(e, this);
                Destroy(field);
                field = null;
                StopAssembling("the opponents' worlds could not make a field.");
                yield break;
            }
            BindBumps(game, 0);
            for (int i = 0; i < worlds.Count; i++) BindBumps(worlds[i].Game, i + 1);
            CountIn();
        }

        // Each runner's model flinches when a contact with another runner begins (RaceField.ContactSequence). Presentation
        // only. A world without the presentation (ChainRushGame.HasPresentation off) has no poses to bump; one with it
        // whose runner carries no RunnerAnimation is a scene that does not fit, and says so.
        private void BindBumps(ChainRushGame racerGame, int racer)
        {
            if (!racerGame.HasPresentation) return;
            if (!racerGame.Player.TryGetComponent(out RunnerAnimation animation))
            {
                Debug.LogError($"RaceAssembler: racer {racer}'s runner has no RunnerAnimation; it will not flinch at contact.", racerGame.Player);
                return;
            }
            animation.BindField(field, racer);
        }

        private void OpponentLoaded(Scene scene, LoadSceneMode mode)
        {
            if (requestedWorld && mode == LoadSceneMode.Additive && scene.name == RaceLaunch.RaceScene)
                loadedOpponent = scene;
        }

        private static RaceAssembler AssemblerOf(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                RaceAssembler found = root.GetComponentInChildren<RaceAssembler>(true);
                if (found != null) return found;
            }
            return null;
        }

        // Stops this race before it counts in and takes down the opponents' worlds loaded for it, so nothing of it runs on.
        private void StopAssembling(string why)
        {
            SceneManager.sceneLoaded -= OpponentLoaded;
            Debug.LogError("RaceAssembler: " + why + " The race is not run.", this);
            if (requestedWorld) RaceLaunch.Clear();
            requestedWorld = false;
            game.enabled = false;
            enabled = false;
            foreach (Scene copy in opponentScenes)
                if (copy.isLoaded) SceneManager.UnloadSceneAsync(copy);
            opponentScenes.Clear();
        }

        // In an opponent's world only the runner's model is left to see and nothing to hear: the road, the lights, the HUD
        // and the sound are the player's world's (the copies stand in the same place). Presentation only, so the copy's
        // run is unchanged: the simulation is stepped by calls (ChainRushGame.StepTick), not by these components.
        private void HideAllButTheRunner()
        {
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                foreach (Renderer shown in root.GetComponentsInChildren<Renderer>(true))
                    if (!shown.transform.IsChildOf(player.transform)) shown.enabled = false;
                foreach (Light lamp in root.GetComponentsInChildren<Light>(true)) lamp.enabled = false;
                foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>(true)) source.mute = true;
                foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null || behaviour.transform.IsChildOf(player.transform)) continue;
                    if (behaviour is ChainRushGame || behaviour is CircuitRace || behaviour is RaceAssembler) continue;
                    behaviour.enabled = false;
                }
            }
        }

        // The track look's sky behind everything and its horizon colour as the fog (user 2026-11-02, "최외곽이 살짝
        // 비어보인다"), so the far land fades into the sky; the camera draws no further than the fog's end, where nothing
        // but fog is left. Set in Start, once the race scene is the active one: these render settings are the race
        // scene's and go with it when the lobby loads. Presentation only.
        private void UseSky(TrackLook look)
        {
            RenderSettings.skybox = look.Sky;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = look.Horizon;
            RenderSettings.fogStartDistance = look.FogStart;
            RenderSettings.fogEndDistance = look.FogEnd;
            viewCamera.clearFlags = CameraClearFlags.Skybox;
            viewCamera.farClipPlane = look.FogEnd;
        }

        // The track look's own light (user 2026-11-19, PALM's colours under the scene's cold light): the race scene's sun
        // (Lighting > Sun Source) takes the look's colour and intensity, its direction kept, and the ambient the look's
        // sky, horizon and ground colours. Set in Start with the sky, so these go with the race scene too. Presentation
        // only. A race scene with no sun is a broken scene: say so and leave its light as it is.
        private void UseLight(TrackLook look)
        {
            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                Debug.LogError($"{nameof(RaceAssembler)}: {look.name} has its own light but the race scene has no sun (Lighting > Sun Source); the scene's light stays.", this);
                return;
            }
            sun.color = look.SunColor;
            sun.intensity = look.SunIntensity;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.AmbientSky;
            RenderSettings.ambientEquatorColor = look.AmbientEquator;
            RenderSettings.ambientGroundColor = look.AmbientGround;
            DynamicGI.UpdateEnvironment();
        }

        // The best run on this track at this speed, whichever runner set it, loaded before the start and again when a race
        // that set a new best counts in once more (Update). A file that does not read is no reason to stop the race: it
        // runs without a ghost, and says why (the file stays until the next best replaces it). The ghost must belong to
        // the record (docs/PROPOSAL_SECURITY.md Q1-a): a record that does not check out shows no ghost, a valid one only
        // a ghost of its own length; with no record at all, a ghost that decodes (signed for this track and speed) runs.
        private void ShowGhost()
        {
            // An opponent's world shows no ghost, whichever store it is given.
            if (setup.IsOpponentWorld || setup.Mode == RaceMode.Bots) return;
            ghostReplaced = false;
            if (ghost != null)
            {
                Destroy(ghost.gameObject);
                ghost = null;
            }
            int minTicks = BestRecords.MinPlausibleTicks(setup.Track);
            BestRecords.ReadStatus status = Records.Read(setup.Track.name, setup.Speed, out BestRecords.Record record, out string recordError, minTicks);
            if (status == BestRecords.ReadStatus.Tampered)
            {
                Debug.LogError($"RaceAssembler: the best record on {setup.Track.name} at {setup.Speed} failed its check; racing without its ghost. {recordError}", this);
                return;
            }
            GhostTrace best;
            try
            {
                if (!Ghosts.TryLoad(setup.Track.name, setup.Speed, out best)) return;
            }
            catch (System.Exception e) when (e is System.IO.InvalidDataException || e is System.IO.IOException)
            {
                Debug.LogError($"RaceAssembler: the ghost on {setup.Track.name} at {setup.Speed} could not be read; racing without it. {e.Message}", this);
                return;
            }
            if (status == BestRecords.ReadStatus.Valid && best.Count != record.Ticks)
            {
                Debug.LogError($"RaceAssembler: the ghost on {setup.Track.name} at {setup.Speed} is {best.Count} ticks but the best record is {record.Ticks}; racing without it.", this);
                return;
            }
            Transform model = player.TryGetComponent(out RunnerTilt tilt) ? tilt.Body : null;
            if (model == null)
            {
                Debug.LogError("RaceAssembler: the runner has no RunnerTilt with a body to copy for its ghost; racing without it.", this);
                return;
            }
            var root = new GameObject("Ghost runner");
            SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            ghost = root.AddComponent<GhostRunner>();
            ghost.Initialize(game, best, model);
        }

        private void CountIn()
        {
            if (leaving) return;
            countedIn = true;
            if (setup.OpponentCount > 0) game.ManualStart = true;
            if (tutorial != null) game.ReturnToStart();
            else game.StartCountdown();
        }

        private void Update()
        {
            // An opponent's world keeps no record and does not leave for the lobby by itself.
            if (!launched || setup.IsOpponentWorld) return;
            // Each finish counts once; a restart (pause menu or RUN AGAIN) clears it and the next finish counts again.
            // Marked before it is kept, so a store that throws is not tried (and the flags not overwritten) every frame.
            bool finished = game.HasFinished;
            bool newFinish = finished && !wasFinished;
            wasFinished = finished;
            if (newFinish && tutorial == null && setup.Mode != RaceMode.Bots) KeepFinish();
            // RUN AGAIN or a restart after a new best: race the new ghost from this count-in.
            if (ghostReplaced && game.IsCountingDown) ShowGhost();
            if (!(finished || game.HasFailed)) return;
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ReturnToLobby();
        }

        // The finish goes to the best for its track and speed class; a new best keeps this run's path as the ghost there.
        // The ghost is always the best's own run: a new best whose path is incomplete removes the old ghost, loudly.
        private void KeepFinish()
        {
            int ticks = circuit.Laps.TotalTicks;
            string track = setup.Track.name;
            // Read before the finish replaces it: the result screen compares with what was there.
            int minTicks = BestRecords.MinPlausibleTicks(setup.Track);
            bool hadBest = Records.TryGet(track, setup.Speed, out BestRecords.Record before, minTicks);
            LastFinish = new FinishComparison(ticks, hadBest ? before.Ticks : 0, hadBest ? before.Runner : "");
            HasLastFinish = true;
            LastFinishKeptGhost = false;
            FinishKeepOutcome outcome = KeepDecision(ticks, minTicks, setup.KeepRecord);
            // A test drive (Quick Start, the Circuit Maker) is compared with the records but kept nowhere.
            if (outcome == FinishKeepOutcome.TestDrive)
            {
                LastFinishWasBest = false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (TrackEditorSession.IsTestDrive) TrackEditorSession.MarkTestDriveFinished();
#endif
                Debug.Log($"RaceAssembler: this race keeps no record (an editor test drive); {ticks} ticks on {track} at {setup.Speed} were not saved.", this);
                return;
            }
            // Faster than the track allows is not kept (it cannot be a run); the result screen still shows it.
            if (outcome == FinishKeepOutcome.BelowMinimum)
            {
                LastFinishWasBest = false;
                Debug.LogError($"RaceAssembler: a finish of {ticks} ticks on {track} at {setup.Speed} is under the {minTicks} any finish there takes; it and its ghost are not kept.", this);
                return;
            }
            LastFinishWasBest = Records.Submit(track, setup.Speed, ticks, setup.Runner.DisplayName, minTicks);
            if (!LastFinishWasBest) return;
            if (traceBroken || trace.Count == 0)
            {
                Debug.LogError($"RaceAssembler: the best on {track} at {setup.Speed} is kept without a ghost (the run's path is incomplete); the old ghost is removed.", this);
                Ghosts.Delete(track, setup.Speed);
                ghostReplaced = true;
                return;
            }
            Ghosts.Save(track, setup.Speed, trace);
            LastFinishKeptGhost = true;
            ghostReplaced = true;
        }

        // Leaves the race (and its environment scene) for the lobby, or back to the in-game maker after a test drive.
        public void ReturnToLobby()
        {
            if (!launched) throw new System.InvalidOperationException("RaceAssembler: a race opened directly has no lobby to go back to.");
            if (leaving) return;
            leaving = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (TrackEditorSession.IsTestDrive)
            {
                TrackEditorSession.ReturnToEditor();
                SceneManager.LoadScene(RaceLaunch.RaceScene);
                return;
            }
#endif
            SceneManager.LoadScene(RaceLaunch.LobbyScene);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Boots ChainRushCircuit in in-game maker mode (circuit maker 2-B, dev/editor only): switches off race
        // simulation/HUD/runner before their Awake runs and mounts InGameTrackMaker on its own root object.
        private void EnterTrackMaker(TrackData draft, TrackLook[] looks, CustomTrackFiles store, string notice)
        {
            Material road = circuit.RoadMaterial;
            Material rail = circuit.RailMaterial;
            Material light = circuit.LightMaterial;

            if (viewCamera.TryGetComponent(out FollowCamera follow)) follow.enabled = false;
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                foreach (ChainRushHud hud in root.GetComponentsInChildren<ChainRushHud>(true)) hud.enabled = false;
                foreach (Audio.ChainRushAudio raceAudio in root.GetComponentsInChildren<Audio.ChainRushAudio>(true)) raceAudio.enabled = false;
            }
            player.gameObject.SetActive(false);
            if (circuit.gameObject != gameObject) circuit.gameObject.SetActive(false);
            if (game.gameObject != gameObject) game.gameObject.SetActive(false);

            var makerRoot = new GameObject("InGameTrackMaker");
            SceneManager.MoveGameObjectToScene(makerRoot, gameObject.scene);
            InGameTrackMaker maker = makerRoot.AddComponent<InGameTrackMaker>();
            maker.Initialize(viewCamera, road, rail, light, draft, looks, store, notice);

            // Deactivate this object last so no sibling race component on the same GameObject wakes up.
            gameObject.SetActive(false);
        }
#endif
    }
}
