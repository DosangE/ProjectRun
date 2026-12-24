using ProtoHarness.ChainRush.Bots;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.ChainRush.Visuals;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace ProtoHarness.Tests.PlayMode
{
    // A race with opponents (MP1, DECISIONS 2026-11-12 "MP1 구조"): every opponent gets an isolated copy of the race
    // scene, a RaceField steps all the worlds on the same tick, and the player's run is bit for bit the run it is alone.
    // The copies show only their runner. Same machine and editor only.
    public sealed class ChainRushRaceFieldTests
    {
        private const string CircuitScene = "Assets/_Project/Scenes/ChainRushCircuit.unity";
        private const string StadiumPath = "Assets/_Project/Data/Circuit_Stadium.asset";
        private const string ProfilePath = "Assets/_Project/Data/RunnerProfile_{0}.asset";
        private const string WrongLookPath = "Assets/_Project/Art/Models/ShortcutSign.fbx";
        private const int BotTicks = 1700;

        private float timeScale;
        private float listenerVolume;
        private BestRecords records;
        private GhostFiles ghosts;
        private RaceAssembler assembler;
        private RaceWorld player;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            timeScale = Time.timeScale;
            listenerVolume = AudioListener.volume;
            AudioListener.volume = 0f;
            RaceLaunch.Clear();
            records = new BestRecords("ChainRush.Test.RaceFieldTests.");
            ghosts = new GhostFiles(Path.Combine(Path.GetTempPath(), "ProtoHarnessTests", "RaceFieldGhosts"));
            // A race reads its record and ghost in Start, before a test hands it these: the same stores, never the player's.
            RaceAssembler.DefaultRecords = records;
            RaceAssembler.DefaultGhosts = ghosts;
            assembler = null;
            player = null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            // The games may still be running when a test ends; idle sources keep a bot from running on.
            if (player != null) player.Game.SetInputSource(new InputReplay(new InputLog()));
            if (assembler != null && assembler.Field != null)
                foreach (RaceWorld world in assembler.Field.Opponents) world.Game.SetInputSource(new InputReplay(new InputLog()));
            BenchCleanUp();
            Time.timeScale = timeScale;
            AudioListener.volume = listenerVolume;
            RaceLaunch.Clear();
            RaceAssembler.DefaultRecords = null;
            RaceAssembler.DefaultGhosts = null;
            if (Directory.Exists(ghosts.Folder)) Directory.Delete(ghosts.Folder, true);
            yield return null;
            TestLogs.AssertNoUnexpected();
        }

        // ---- the setup ---------------------------------------------------------------------------------

        [Test]
        public void RaceSetup_WithOpponents_KeepsThemAndRefusesWhatCannotRace()
        {
            RaceSetup alone = Setup(RaceMode.Bots);
            Assert.That(alone.OpponentCount, Is.EqualTo(0));
            Assert.That(alone.IsOpponentWorld, Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => alone.Opponent(0));

            RunnerProfile beta = Profile("Beta");
            RunnerProfile theta = Profile("Theta");
            var given = new[] { beta, theta };
            RaceSetup race = alone.WithOpponents(given);
            given[0] = null;
            Assert.That(race.OpponentCount, Is.EqualTo(2));
            Assert.That(race.Opponent(0), Is.SameAs(beta), "The setup keeps its own copy of the list.");
            Assert.That(race.Opponent(1), Is.SameAs(theta));
            Assert.That(race.Runner, Is.SameAs(alone.Runner));
            Assert.That(race.IsOpponentWorld, Is.False);

            RaceSetup world = race.ForOpponent(1);
            Assert.That(world.Runner, Is.SameAs(theta));
            Assert.That(world.Track, Is.SameAs(race.Track));
            Assert.That(world.Speed, Is.EqualTo(race.Speed));
            Assert.That(world.IsOpponentWorld, Is.True);
            Assert.That(world.OpponentCount, Is.EqualTo(0));
            Assert.That(world.EnvironmentScene, Is.Empty);
            Assert.That(world.Look, Is.Null);

            Assert.Throws<ArgumentNullException>(() => alone.WithOpponents(null));
            Assert.Throws<ArgumentException>(() => alone.WithOpponents(beta, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => alone.WithOpponents(new RunnerProfile[RaceSetup.MaxOpponents + 1]));
            Assert.Throws<InvalidOperationException>(() => world.WithOpponents(beta));
            Assert.Throws<InvalidOperationException>(() => default(RaceSetup).WithOpponents(beta));
            var tutorial = new RaceSetup(alone.Track, "TUTORIAL", "", RaceMode.Tutorial, SpeedClass.Fast, alone.Runner);
            Assert.Throws<ArgumentException>(() => tutorial.WithOpponents(beta));
        }

        // ---- the worlds --------------------------------------------------------------------------------

        [UnityTest, Timeout(120000)]
        public IEnumerator Race_WithThreeOpponents_LoadsAnIsolatedWorldForEach_ShowingOnlyItsRunner()
        {
            RunnerProfile[] runners = { Profile("Beta"), Profile("Theta"), Profile("Delta") };
            yield return LoadRace(Setup(RaceMode.Bots).WithOpponents(runners));
            RaceField field = assembler.Field;
            Assert.That(field, Is.Not.Null, "A race with opponents has a field.");
            Assert.That(field.RacerCount, Is.EqualTo(4));
            Assert.That(field.Opponents.Count, Is.EqualTo(3));
            Assert.That(player.Game.SelfStepping, Is.False, "The field steps the player's game.");
            Assert.That(player.Game.ManualStart, Is.True, "The player still starts the race.");
            Assert.That(player.Game.IsCountingDown, Is.True, "The race counts in once the field is gathered.");
            Assert.That(player.Player.Profile, Is.SameAs(Profile("Alpha")));

            const float GridToleranceMetres = 0.001f;
            const float BodyDiameterMetres = 0.76f;
            int[] slots = StartGrid.Assign(field.RacerCount, assembler.Setup.Seed);
            var starts = new Vector3[field.RacerCount];
            void AssertGridSlot(RaceWorld world, int racer, string which)
            {
                Vector2 offset = StartGrid.Slot(world.Circuit.Definition, field.RacerCount, slots[racer]);
                TrackFrame frame = world.Game.Track.FrameAt(-offset.x);
                Vector3 expected = frame.TransformPoint(new Vector3(offset.y, 0f, 0f));
                Vector3 actual = world.Player.transform.position;
                TrackCoord coordinate = world.Game.Track.Project(actual);
                Assert.That(coordinate.S, Is.EqualTo(-(double)offset.x).Within(GridToleranceMetres), which + " stands on its grid slot (S).");
                Assert.That(coordinate.D, Is.EqualTo(offset.y).Within(GridToleranceMetres), which + " stands on its grid slot (D).");
                var horizontalError = new Vector2(actual.x - expected.x, actual.z - expected.z);
                Assert.That(horizontalError.magnitude, Is.LessThanOrEqualTo(GridToleranceMetres), which + " stands on its grid slot (horizontal error).");
                starts[racer] = actual;
                for (int other = 0; other < racer; other++)
                {
                    var separation = new Vector2(actual.x - starts[other].x, actual.z - starts[other].z);
                    Assert.That(separation.magnitude, Is.GreaterThanOrEqualTo(BodyDiameterMetres), which + " stands at least one body diameter from racer " + other + ".");
                }
            }
            AssertGridSlot(player, 0, "player");

            var physics = new List<PhysicsScene> { player.PhysicsWorld };
            for (int i = 0; i < field.Opponents.Count; i++)
            {
                RaceWorld world = field.Opponents[i];
                string which = "opponent " + i;
                Assert.That(world.Scene, Is.Not.EqualTo(player.Scene), which);
                Assert.That(physics, Has.No.Member(world.PhysicsWorld), which + " must have a physics scene of its own.");
                physics.Add(world.PhysicsWorld);
                Assert.That(world.Player.Profile, Is.SameAs(runners[i]), which);
                Assert.That(world.Player.SpeedClassScale, Is.EqualTo(player.Player.SpeedClassScale), which);
                Assert.That(world.Circuit.Definition, Is.SameAs(player.Circuit.Definition), which);
                Assert.That(world.Game.SelfStepping, Is.False, which);
                Assert.That(world.Game.ManualStart, Is.False, which);
                Assert.That(world.Game.IsReady, Is.True, which + " waits on the start line.");
                AssertGridSlot(world, i + 1, which);

                RaceAssembler its = Find<RaceAssembler>(world.Scene);
                Assert.That(its.Setup.IsOpponentWorld, Is.True, which);
                Assert.That(its.IsAssembling, Is.False, which);
                Assert.That(its.Field, Is.Null, which);
                Assert.That(its.HasGhost, Is.False, which);
                foreach (Camera camera in All<Camera>(world.Scene)) Assert.That(camera.enabled, Is.False, which + ": " + camera.name);
                foreach (AudioListener listener in All<AudioListener>(world.Scene)) Assert.That(listener.enabled, Is.False, which);
                foreach (Light light in All<Light>(world.Scene)) Assert.That(light.enabled, Is.False, which + ": " + light.name);
                foreach (AudioSource source in All<AudioSource>(world.Scene)) Assert.That(source.mute, Is.True, which + ": " + source.name);
                foreach (ChainRushHud hud in All<ChainRushHud>(world.Scene)) Assert.That(hud.enabled, Is.False, which);
                int shown = 0;
                foreach (Renderer renderer in All<Renderer>(world.Scene))
                {
                    bool runnerPart = renderer.transform.IsChildOf(world.Player.transform);
                    if (!runnerPart) Assert.That(renderer.enabled, Is.False, which + " still draws " + renderer.name);
                    else if (renderer.enabled) shown++;
                }
                Assert.That(shown, Is.GreaterThan(0), which + " must still show its runner.");
                Assert.That(world.Circuit.PieceCount, Is.GreaterThan(0), which + " still has its road to run on.");
            }

            int listeners = 0;
            foreach (AudioListener listener in All<AudioListener>(player.Scene)) if (listener.enabled) listeners++;
            Assert.That(listeners, Is.EqualTo(1), "The player's world keeps the one listener.");
            int roads = 0;
            foreach (Renderer renderer in All<Renderer>(player.Scene))
                if (renderer.enabled && !renderer.transform.IsChildOf(player.Player.transform)) roads++;
            Assert.That(roads, Is.GreaterThan(0), "The player's world draws the road.");
        }

        // An opponent's world lights nothing from the moment it is loaded (sceneLoaded: after its Awake, before the Start
        // that hides the rest), as its camera and listener: a copy's sun on beside the player's would light the player's
        // world twice for as long as it stays on.
        [UnityTest, Timeout(120000)]
        public IEnumerator Race_WithThreeOpponents_EachWorldHasItsLightsOffOnceLoaded()
        {
            var lightsOnLoad = new List<int>();
            var playersSunOnLoad = new List<bool>();
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> loaded = (scene, mode) =>
            {
                if (mode != LoadSceneMode.Additive || scene.name != RaceLaunch.RaceScene) return;
                lightsOnLoad.Add(EnabledLights(scene));
                // The player's world is the active scene; its sun is the one Lighting > Sun Source names.
                Light sun = RenderSettings.sun;
                playersSunOnLoad.Add(sun != null && sun.enabled && sun.gameObject.activeInHierarchy
                    && sun.gameObject.scene == SceneManager.GetActiveScene());
            };
            SceneManager.sceneLoaded += loaded;
            try
            {
                yield return LoadRace(Setup(RaceMode.Bots).WithOpponents(Profile("Beta"), Profile("Theta"), Profile("Delta")));
            }
            finally
            {
                SceneManager.sceneLoaded -= loaded;
            }
            Assert.That(lightsOnLoad.Count, Is.EqualTo(3), "Every opponent's world was loaded.");
            for (int i = 0; i < lightsOnLoad.Count; i++)
            {
                Assert.That(lightsOnLoad[i], Is.EqualTo(0), "Opponent copy " + i + " had lights on once loaded.");
                Assert.That(playersSunOnLoad[i], Is.True, "The player's sun still shines as opponent copy " + i + " loads.");
            }
            Light playersSun = RenderSettings.sun;
            Assert.That(playersSun != null && playersSun.enabled && playersSun.gameObject.activeInHierarchy, Is.True,
                "The player's sun shines once the field is gathered.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Core_ExcludesDeparturesButKeepsFinishersUntilReset()
        {
            yield return LoadRace(Setup(RaceMode.Bots).WithOpponents(Profile("Beta")));
            Time.timeScale = 0f;
            ChainRushGame leader = player.Game;
            ChainRushGame other = assembler.Field.Opponents[0].Game;
            var core = new RaceFieldCore(new[] { leader, other });
            Assert.Throws<ArgumentOutOfRangeException>(() => core.Exclude(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => core.Exclude(2));
            other.SetInputSource(new InputReplay(new InputLog()));
            other.StartRun();
            leader.StartRun();
            SimSnapshot now = leader.CaptureSnapshot();
            CircuitRace.Snapshot circuit = now.Circuit;
            LapCounter.Snapshot laps = circuit.Laps;
            laps.Completed = laps.LapEndTicks.Length;
            laps.Progress = leader.Circuit.Definition.LapLength * laps.Completed;
            circuit.Laps = laps;
            leader.RestoreEnded(new SimSnapshot(now.Tick, now.Racer, now.Position, circuit), true);
            core.UpdateProgress(0);
            core.StepTick();
            Assert.That(other.Player.AppliedCatchupShare, Is.GreaterThan(0f), "A finisher still leads.");
            leader.ReturnToStart();
            core.Exclude(0);
            Assert.Throws<InvalidOperationException>(() => core.UpdateProgress(0));
            core.StepTick();
            Assert.That(other.Player.AppliedCatchupShare, Is.Zero);
            other.ReturnToStart();
            core.Exclude(1);
            Assert.DoesNotThrow(core.StepTick);
            core.Reset();
            leader.StartRun();
            other.StartRun();
            core.StepTick();
            Assert.That(other.Player.AppliedCatchupShare, Is.Zero);
            Assert.That(core.UpdateProgress(0), Is.EqualTo(leader.Circuit.Laps.Progress));
            leader.ReturnToStart();
            other.ReturnToStart();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Field_Initialize_RefusesUnsupportedCatchupSpeedClassScale()
        {
            yield return LoadRace(Setup(RaceMode.Bots).WithOpponents(Profile("Beta"), Profile("Theta")));
            IReadOnlyList<RaceWorld> opponents = assembler.Field.Opponents;
            var inputs = new IInputSource[] { new InputReplay(new InputLog()), new InputReplay(new InputLog()) };
            float supported = SpeedScale.Of(SpeedClass.Fast);
            const float unsupported = 0.01f;

            var host = new GameObject("RaceFieldCatchupProbe");
            RaceField probe = host.AddComponent<RaceField>();
            try
            {
                // Positive control: LoadRace already initialized assembler.Field with supported speed class scales.
                Assert.That(assembler.Field, Is.Not.Null);
                Assert.That(assembler.Field.enabled, Is.True);

                player.Player.Configure(player.Player.Profile, unsupported);
                var playerEx = Assert.Throws<ArgumentException>(() => probe.Initialize(player.Game, opponents, inputs));
                Assert.That(playerEx.ParamName, Is.EqualTo("playerGame"));
                player.Player.Configure(player.Player.Profile, supported);

                opponents[1].Player.Configure(opponents[1].Player.Profile, unsupported);
                var opponentEx = Assert.Throws<ArgumentException>(() => probe.Initialize(player.Game, opponents, inputs));
                Assert.That(opponentEx.ParamName, Is.EqualTo("opponentWorlds"));
            }
            finally
            {
                player.Player.Configure(player.Player.Profile, supported);
                opponents[1].Player.Configure(opponents[1].Player.Profile, supported);
                probe.enabled = false;
                UnityEngine.Object.Destroy(host);
            }
        }

        // An opponent's world that fails to assemble itself (here its runner's look does not fit the runner model, so the
        // copy's RaceAssembler refuses it and switches its game off) must stop the race, loudly, as every other failure to
        // assemble does: no field, no count-in, and the copies already loaded go away.
        [UnityTest, Timeout(120000)]
        public IEnumerator Race_AnOpponentWhoseWorldFailsToAssemble_StopsTheRaceAndUnloadsTheCopies()
        {
            RunnerProfile misfit = UnityEngine.Object.Instantiate(Profile("Theta"));
            try
            {
#if UNITY_EDITOR
                // An asset, not a scene object: loading the race scene would destroy a GameObject made here. The road sign
                // model has nothing of the runner model's hierarchy.
                var wrongLook = AssetDatabase.LoadAssetAtPath<GameObject>(WrongLookPath);
                Assert.That(wrongLook, Is.Not.Null, "No model at " + WrongLookPath);
                var data = new SerializedObject(misfit);
                data.FindProperty("look").objectReferenceValue = wrongLook;
                data.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(misfit.Look, Is.SameAs(wrongLook));
#endif
                LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("ArgumentException"));
                LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"RaceAssembler: .*opponent 1.* The race is not run\."));

#if UNITY_EDITOR
                RaceLaunch.Request(Setup(RaceMode.Bots).WithOpponents(Profile("Beta"), misfit));
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, new LoadSceneParameters(LoadSceneMode.Single));
#else
                Assert.Fail("Race field tests require the Unity Editor.");
                yield break;
#endif
                Scene scene = SceneManager.GetActiveScene();
                player = RaceWorld.FromScene(scene);
                assembler = Find<RaceAssembler>(scene);
                assembler.Records = records;
                assembler.Ghosts = ghosts;
                float deadline = Time.realtimeSinceStartup + 60f;
                while (assembler.enabled && assembler.IsAssembling && Time.realtimeSinceStartup < deadline) yield return null;
                // The copies are unloaded asynchronously.
                deadline = Time.realtimeSinceStartup + 10f;
                while (SceneManager.sceneCount > 1 && Time.realtimeSinceStartup < deadline) yield return null;

                Assert.That(assembler.enabled, Is.False, "The assembler must stop when an opponent's world did not assemble.");
                Assert.That(assembler.Field, Is.Null, "A field must not be made with a world that switched itself off.");
                Assert.That(player.Game.enabled, Is.False, "The race must not be run.");
                Assert.That(player.Game.IsCountingDown || player.Game.IsRunning, Is.False);
                Assert.That(RaceLaunch.HasPending, Is.False, "No request may be left for the next race.");
                Assert.That(SceneManager.sceneCount, Is.EqualTo(1), "The opponents' copies must be unloaded.");
            }
            finally
            {
                UnityEngine.Object.Destroy(misfit);
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Race_Alone_HasNoField_AndTheGameStepsItself()
        {
            yield return LoadRace(Setup());
            Assert.That(assembler.Field, Is.Null);
            Assert.That(player.Game.SelfStepping, Is.True);
            Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
        }

        // ---- the run -----------------------------------------------------------------------------------

        // The opponents are other runners driven by their own bots, in real time, while the player's world replays a
        // recorded run: with them alongside it must give exactly the ticks it gave alone.
        [UnityTest, Timeout(240000)]
        public IEnumerator Race_WithThreeOpponents_ThePlayersRunIsBitForBitItsSoloRun_AndEveryWorldIsOnTheSameTick()
        {
            yield return LoadRace(Setup());
            Time.timeScale = 0f;
            // D11/MP2: compare the same grid slot with contact disabled; solo's default start stays unchanged.
            int playerSlot = StartGrid.Assign(4, Setup(RaceMode.Bots).Seed)[0];
            player.Circuit.UseStartSlot(4, playerSlot);
            var log = new InputLog();
            var recorder = new InputRecorder(Bot(player), log);
            player.Game.SetInputSource(recorder);
            player.Game.StartRun();
            while (player.Game.IsRunning && player.Game.Tick < BotTicks) player.Game.StepTick(recorder);
            Assert.That(player.Game.IsRunning, Is.True, $"The bot's run ended at tick {player.Game.Tick}.");
            StateTrace solo = Trace(player, new InputReplay(log));
            player.Game.SetInputSource(solo);
            player.Game.StartRun();
            for (int t = 0; t < BotTicks; t++) player.Game.StepTick(solo);
            Assert.That(player.Game.IsRunning, Is.True, $"The replay ended at tick {player.Game.Tick}.");
            Time.timeScale = timeScale;

            yield return LoadRace(Setup(RaceMode.Bots).WithOpponents(Profile("Beta"), Profile("Theta"), Profile("Delta")));
            RaceField field = assembler.Field;
            field.ContactEnabled = false;
            field.DraftEnabled = false;
            field.CatchupEnabled = false;
            foreach (RaceWorld world in field.Opponents) world.Game.SetInputSource(Bot(world));
            StateTrace together = Trace(player, new InputReplay(log));
            player.Game.SetInputSource(together);
            int outOfStep = 0;
            int checkedTicks = 0;
            Action<int> onTick = tick =>
            {
                // D11: all inputs and movements have run before the first runner's judgment completes.
                checkedTicks++;
                foreach (RaceWorld world in field.Opponents)
                    if (world.Game.IsRunning && world.Game.Tick != tick) outOfStep++;
            };
            player.Game.TickCompleted += onTick;
            try
            {
                Time.timeScale = 6f;
                player.Game.StartRun();
                float deadline = Time.realtimeSinceStartup + 90f;
                while (player.Game.IsRunning && player.Game.Tick <= BotTicks && Time.realtimeSinceStartup < deadline) yield return null;
                Time.timeScale = 0f;
            }
            finally
            {
                player.Game.TickCompleted -= onTick;
            }

            Assert.That(player.Game.Tick, Is.GreaterThan(BotTicks), "The race did not run long enough.");
            Assert.That(field.enabled, Is.True, "The field stopped the race.");
            Assert.That(checkedTicks, Is.GreaterThan(BotTicks));
            Assert.That(outOfStep, Is.EqualTo(0), "An opponent was not on the same tick during judgment.");
            for (int i = 0; i < field.Opponents.Count; i++)
            {
                RaceWorld world = field.Opponents[i];
                Assert.That(world.Game.IsRunning, Is.True, $"Opponent {i}'s run ended at tick {world.Game.Tick}.");
                Assert.That(world.Game.Tick, Is.EqualTo(player.Game.Tick), $"Opponent {i} is not on the player's tick between steps.");
                Assert.That(world.Circuit.Laps.Progress, Is.GreaterThan(200d), $"Opponent {i}'s bot must have run.");
            }
            string difference = StateTrace.Compare(solo, together, BotTicks);
            Assert.That(difference, Is.Null, "Three opponents alongside changed the player's run: " + difference);
            Assert.That(together.Hash(BotTicks), Is.EqualTo(solo.Hash(BotTicks)));
            Debug.Log($"ChainRush race field: the player's {BotTicks} ticks with three opponents alongside equal its solo run (hash 0x{solo.Hash(BotTicks):X16}); " +
                      $"opponents' progress {field.Opponents[0].Circuit.Laps.Progress:F1} / {field.Opponents[1].Circuit.Laps.Progress:F1} / {field.Opponents[2].Circuit.Laps.Progress:F1} m, the player's {player.Circuit.Laps.Progress:F1} m.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Field_PauseAndRestart_TheOpponentsFollowThePlayersGame()
        {
            yield return LoadRace(Setup(RaceMode.Bots).WithOpponents(Profile("Beta"), Profile("Omega")));
            RaceField field = assembler.Field;
            ChainRushGame game = player.Game;
            var idle = new InputReplay(new InputLog());
            game.SetInputSource(idle);
            foreach (RaceWorld world in field.Opponents) world.Game.SetInputSource(new InputReplay(new InputLog()));

            game.StartRun();
            yield return WaitForTick(game, 10);
            AssertInStep(field, game, "running");

            game.TogglePause();
            yield return null;
            yield return null;
            int pausedAt = game.Tick;
            foreach (RaceWorld world in field.Opponents) Assert.That(world.Game.IsPaused, Is.True, "An opponent runs on while the player's game is paused.");
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(game.Tick, Is.EqualTo(pausedAt));
            AssertTicks(field, pausedAt, "paused");

            game.TogglePause();
            yield return WaitForTick(game, pausedAt + 10);
            AssertInStep(field, game, "resumed");

            game.StartCountdown();
            yield return null;
            yield return null;
            foreach (RaceWorld world in field.Opponents)
            {
                Assert.That(world.Game.IsReady, Is.True, "An opponent must wait on the start line while the player's game counts down.");
                Assert.That(world.Game.Tick, Is.EqualTo(0));
            }

            game.StartRun();
            yield return WaitForTick(game, 5);
            AssertInStep(field, game, "restarted");
            Assert.That(field.enabled, Is.True);
        }

        // ---- measurement ---------------------------------------------------------------------------

        // docs/PROPOSAL_MP2_REMAINING.md ④ (user 2026-11-17 "현상유지인 4인으로"): the draw batches of the race as the player
        // sees it on the start line, alone and with three opponents, with the closed and the open face; one runner's share
        // is (4 − 1) ÷ 3. The setup is the 2026-11-12 spike's (no environment scene, no look; DECISIONS "MP1 구조"), whose
        // old model came to ≈150 batches a runner. The face is selected on every runner's model after the field is gathered:
        // each copy dresses its runner with its own RaceAssembler's openFace. Measures only. UnityStats reads the last Game
        // view frame, so keep the editor in front; focused is logged. Frame time is not judged here.
        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator Measure_DrawBatches_AloneAndWithThreeOpponents_ClosedAndOpenFace([Values("Stadium", "PalmCoast")] string track)
        {
#if UNITY_EDITOR
            const int SettleFrames = 30;
            var definition = AssetDatabase.LoadAssetAtPath<TrackDefinition>("Assets/_Project/Data/Circuit_" + track + ".asset");
            Assert.That(definition, Is.Not.Null, "No track " + track);
            var lines = new List<string>();
            foreach (bool openFace in new[] { false, true })
            {
                var batches = new int[2];
                for (int c = 0; c < 2; c++)
                {
                    bool withOpponents = c == 1;
                    var setup = new RaceSetup(definition, track, "", withOpponents ? RaceMode.Bots : RaceMode.Single, SpeedClass.Fast, Profile("Alpha"));
                    if (withOpponents) setup = setup.WithOpponents(Profile("Beta"), Profile("Theta"), Profile("Delta"));
                    yield return LoadRace(setup);
                    Time.timeScale = 0f;
                    var shown = new List<RaceWorld> { player };
                    if (withOpponents) shown.AddRange(assembler.Field.Opponents);
                    int runnerRenderers = 0, runnerSlots = 0;
                    foreach (RaceWorld world in shown)
                    {
                        RunnerVisual model = world.Player.GetComponentInChildren<RunnerVisual>(true);
                        Assert.That(model, Is.Not.Null, "A runner without a RunnerVisual.");
                        model.Select(openFace);
                        foreach (Renderer part in world.Player.GetComponentsInChildren<Renderer>())
                        {
                            if (!part.enabled) continue;
                            runnerRenderers++;
                            runnerSlots += part.sharedMaterials.Length;
                        }
                    }
                    for (int f = 0; f < SettleFrames; f++) yield return null;
                    batches[c] = UnityStats.batches;
                    bool focused = UnityEditorInternal.InternalEditorUtility.isApplicationActive;
                    lines.Add($"{track} {(openFace ? "open" : "closed")} face, {shown.Count} runner(s): batches={UnityStats.batches} setPass={UnityStats.setPassCalls} " +
                              $"tris={UnityStats.triangles} verts={UnityStats.vertices} | runner renderers shown={runnerRenderers} material slots={runnerSlots} | focused={focused}");
                    Time.timeScale = timeScale;
                }
                lines.Add($"{track} {(openFace ? "open" : "closed")} face: one runner = ({batches[1]} - {batches[0]}) / 3 = {(batches[1] - batches[0]) / 3f:F1} batches (old model ≈150, DECISIONS 2026-11-12 \"MP1 구조\")");
            }
            Debug.Log("ChainRush draw batches:\n" + string.Join("\n", lines));
#else
            Assert.Fail("Race field tests require the Unity Editor.");
            yield break;
#endif
        }

        // ---- frame benchmarks ------------------------------------------------------------------------

        // docs/PROPOSAL_PERF_PROFILE.md Phase A (P1~P3 = (a), user 2026-12-05). The race as the lobby loads it — its
        // environment scene and look (ChainRushFlowTests.LobbyLapSetup), Alpha's runner, Fast — with the records, ghosts
        // and settings kept apart (the lobby's, the HUD's and the camera's) and time at 1. Each bench waits out the
        // countdown and the "GO!" cue (ChainRushHud CueSeconds, 1 s), skips BenchWarmup frames and samples every frame:
        // Time.unscaledDeltaTime, the Game view's UnityStats and the profiler counters (names, data types and units from
        // ProfilerRecorderHandle.GetAvailable on 6000.3.25f1, 2026-12-05). Measures only. Keep the editor in front with
        // its Game view at the size to measure (logged): a frame out of focus voids the run, which fails once its numbers
        // are logged. What a bench changes is put back in TearDown (BenchCleanUp), so a failure halfway leaves nothing.
        private const int BenchWarmup = 60;
        private const int BenchSamples = 600;
        private const float BenchDriveSeconds = 20f;
        private const float BenchAfterGo = 1.5f;
        private const string BenchLobby = "Assets/_Project/Scenes/ChainRushLobby.unity";
        private const string SkywayStreets = "16 Ground streets";
        private static readonly string[] BenchTracks = { "STADIUM", "SKYWAY LOOP", "FINGER LANES", "PALM COAST", "SUMMIT DROP" };
        private static readonly string[] BenchMinimapTracks = { "FINGER LANES", "STADIUM", "PALM COAST" };

        private GameSettings benchSettings;
        private GameSettings benchPriorSettings;
        private BestRecords benchPriorRecords;
        private GameObject benchStreets;
        private ChainRushHud benchMinimapHud;
        private FrameSampler benchSampler;
        // Bench_GlQuads_BatchSplit's camera, drawer and material, owned here so TearDown removes them even after a timeout
        // (a timed-out UnityTest is not disposed, so its finally does not run).
        private GameObject benchProbeCamera;
        private GameObject benchProbeDrawer;
        private Material benchProbeMaterial;
        private Texture2D benchProbeTexture;
        private UnityEngine.Events.UnityAction<Scene, LoadSceneMode> benchLoaded;

        // ① The runner held on the start line (coasting) after GO!. SKYWAY also times its ground streets on, off, off, on
        // in the same race (2026-11-22: 4.43 → 9.40 ms there with the streets off, DECISIONS "SKYWAY 출발선").
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Bench_Frame_StartLine([ValueSource(nameof(BenchTracks))] string title)
        {
#if UNITY_EDITOR
            RaceSetup setup = default;
            yield return BenchLobbySetup(title, chosen => setup = chosen);
            yield return BenchLoad(setup, null);
            player.Game.SetInputSource(new HoldStill());
            yield return BenchWaitForGo();
            Scene environment = SceneManager.GetSceneByName(setup.EnvironmentScene);
            string scene = $"{EnvironmentRenderers(environment)} decoration renderers on, ghost {(assembler.HasGhost ? "shown" : "none")}";
            var results = new List<FrameSampler>();
            if (title != "SKYWAY LOOP")
            {
                yield return BenchSample("start line", null, BenchSamples, 0f, results);
            }
            else
            {
                benchStreets = FindIn(environment, SkywayStreets);
                Assert.That(benchStreets, Is.Not.Null, $"No '{SkywayStreets}' in {setup.EnvironmentScene}.");
                foreach (bool on in new[] { true, false, false, true })
                {
                    benchStreets.SetActive(on);
                    yield return BenchSample("start line, streets " + (on ? "on" : "off"), null, BenchSamples, 0f, results);
                }
            }
            BenchReport(title, scene, results);
#else
            Assert.Fail("Race field tests require the Unity Editor.");
            yield break;
#endif
        }

        // ② The player's runner driven by the Normal race bot (swings, boosters, the HUD) from GO! for at least BenchSamples
        // frames and BenchDriveSeconds, alone on the track; a frame after the run stops is not taken, and a run that stops
        // before both are reached fails.
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Bench_Frame_Driving([ValueSource(nameof(BenchTracks))] string title)
        {
#if UNITY_EDITOR
            RaceSetup setup = default;
            yield return BenchLobbySetup(title, chosen => setup = chosen);
            yield return BenchLoad(setup, null);
            player.Game.SetInputSource(new RaceBot(player.Game, player.Player, player.Grapple, player.Circuit, BotTuning.Normal));
            yield return BenchWaitForGo();
            var results = new List<FrameSampler>();
            yield return BenchSample("driving", player.Player, BenchSamples, BenchDriveSeconds, results);
            string scene = $"{EnvironmentRenderers(SceneManager.GetSceneByName(setup.EnvironmentScene))} decoration renderers on, " +
                           $"ghost {(assembler.HasGhost ? "shown" : "none")}, reached {player.Circuit.Laps.Progress:0} m";
            BenchReport(title, scene, results);
#else
            Assert.Fail("Race field tests require the Unity Editor.");
            yield break;
#endif
        }

        // ③ A bot race of four (MP1: three isolated copies of the race scene), the player's runner on the Normal race bot.
        // Loading — from the race scene's load to the count-in — is sampled apart from the run, frame by frame with the
        // same counters, and each opponent copy's load is tied to the loading frame it came in, with the lights it has on
        // then (sceneLoaded: after its Awake, before the Start that hides them, RaceAssembler.HideAllButTheRunner). The
        // run is sampled as ②, with the lights on in every loaded scene after it.
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Bench_Frame_BotRaceOfFour([ValueSource(nameof(BenchTracks))] string title)
        {
#if UNITY_EDITOR
            RaceSetup alone = default;
            yield return BenchLobbySetup(title, chosen => alone = chosen);
            RaceSetup setup = new RaceSetup(alone.Track, alone.Title, alone.EnvironmentScene, RaceMode.Bots, alone.Speed, alone.Runner,
                alone.Look, difficulty: BotDifficulty.Normal).WithOpponents(Profile("Beta"), Profile("Theta"), Profile("Delta"));
            var loading = new FrameSampler("bot race of four, loading", null);
            yield return BenchLoad(setup, loading);
            Assert.That(assembler.Field, Is.Not.Null, "The bot race has no field.");
            Assert.That(assembler.Field.Opponents.Count, Is.EqualTo(3));
            Assert.That(loading.Copies.Count, Is.EqualTo(3), "Not every opponent copy was seen loading.");
            player.Game.SetInputSource(new RaceBot(player.Game, player.Player, player.Grapple, player.Circuit, BotTuning.Normal));
            yield return BenchWaitForGo();
            var results = new List<FrameSampler> { loading };
            yield return BenchSample("bot race of four, driving", player.Player, BenchSamples, BenchDriveSeconds, results);
            string scene = $"lights on while racing {EnabledLightsInAllScenes()}, opponents reached " +
                           $"{assembler.Field.Opponents[0].Circuit.Laps.Progress:0}/{assembler.Field.Opponents[1].Circuit.Laps.Progress:0}/" +
                           $"{assembler.Field.Opponents[2].Circuit.Laps.Progress:0} m, the player {player.Circuit.Laps.Progress:0} m";
            BenchReport(title, scene, results);
#else
            Assert.Fail("Race field tests require the Unity Editor.");
            yield break;
#endif
        }

        // ④ Minimap on/off/off/on (ABBA) in a bot race of four (docs/PROPOSAL_UI_MINIMAP.md §3: FINGER, STADIUM, PALM,
        // target p99 <= 0.5 ms and GC 0 B). Each pass reloads the race from the same start line and samples the same
        // 20 s bot segment so track geometry and opponent density match across ON and OFF. Toggles ChainRushHud.showMinimap
        // via SerializedObject without changing runtime code.
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Bench_Frame_Minimap([ValueSource(nameof(BenchMinimapTracks))] string title)
        {
#if UNITY_EDITOR
            RaceSetup alone = default;
            yield return BenchLobbySetup(title, chosen => alone = chosen);
            RaceSetup setup = new RaceSetup(alone.Track, alone.Title, alone.EnvironmentScene, RaceMode.Bots, alone.Speed, alone.Runner,
                alone.Look, difficulty: BotDifficulty.Normal).WithOpponents(Profile("Beta"), Profile("Theta"), Profile("Delta"));
            var results = new List<FrameSampler>();
            var reached = new List<string>();
            foreach (bool on in new[] { true, false, false, true })
            {
                yield return BenchLoad(setup, null);
                Assert.That(assembler.Field, Is.Not.Null, "The bot race has no field.");
                Assert.That(assembler.Field.Opponents.Count, Is.EqualTo(3));
                ChainRushHud hud = Find<ChainRushHud>(SceneManager.GetActiveScene());
                SetShowMinimap(hud, on);
                benchMinimapHud = hud;
                player.Game.SetInputSource(new RaceBot(player.Game, player.Player, player.Grapple, player.Circuit, BotTuning.Normal));
                yield return BenchWaitForGo();
                Assert.That(hud.ShowsMinimap, Is.EqualTo(on), $"ChainRushHud.ShowsMinimap did not become {on}.");
                yield return BenchSample("bot race of four, minimap " + (on ? "on" : "off"), player.Player, BenchSamples, BenchDriveSeconds, results, hud);
                // An ON pass counts only if the map really repainted in (nearly) every sampled frame, an OFF pass if it never did.
                FrameSampler pass = results[results.Count - 1];
                if (on)
                    Assert.That(pass.MapFramesDrawn, Is.GreaterThanOrEqualTo(pass.Count * 99 / 100),
                        $"Minimap on, but it repainted in only {pass.MapFramesDrawn} of {pass.Count} sampled frames.");
                else
                    Assert.That(pass.MapFramesDrawn, Is.EqualTo(0), "Minimap off, but it repainted while sampling.");
                reached.Add($"{player.Circuit.Laps.Progress:0}");
                SetShowMinimap(hud, true);
                benchMinimapHud = null;
            }
            string scene = $"minimap same-segment ABBA, player reached {string.Join("/", reached)} m";
            BenchReport(title, scene, results);
#else
            Assert.Fail("Race field tests require the Unity Editor.");
            yield break;
#endif
        }

        // ⑤ How one GL.QUADS immediate-mode batch splits into batches/draw calls as the quad count grows (docs/HANDOFF.md 4번
        // "batches 분할 기준", 2026-12-07; the Frame Debugger cannot be read from a script here). A camera and one OnGUI
        // drawer that draws like ChainRushHud.DrawTrackDotsGl (Sprites/Default, one SetPass, one GL.Begin(QUADS)) N quads
        // per repaint; reports the per-frame median of UnityStats batches/draw calls/setPass at each N and its rise over N=0.
        // N=0 runs again last to show drift. Measures only. Keep the editor in front with the Game view visible.
        [UnityTest, Explicit, Timeout(300000)]
        public IEnumerator Bench_GlQuads_BatchSplit()
        {
#if UNITY_EDITOR
            int[] counts = { 0, 1, 16, 17, 18, 19, 20, 35, 36, 37, 38, 64, 128, 256, 512, 1024, 2048, 4096, 8192, 0 };
            const int Warmup = 10, Frames = 60;
            Shader shader = Shader.Find("Sprites/Default");
            Assert.That(shader, Is.Not.Null, "Sprites/Default shader not found.");
            // Owned by the fixture as soon as made; BenchCleanUp (TearDown) destroys them on pass, failure or timeout.
            // Same texture and quad size as the HUD's track dots (ChainRushHud dotMaterial: a 16 px disc, MinimapLook.TrackDot).
            benchProbeTexture = MinimapLook.BuildDisc(16);
            benchProbeMaterial = new Material(shader) { mainTexture = benchProbeTexture, hideFlags = HideFlags.HideAndDontSave };
            Material material = benchProbeMaterial;
            benchProbeCamera = new GameObject("GlQuadsProbeCamera");
            GameObject cameraObject = benchProbeCamera;
            benchProbeDrawer = new GameObject("GlQuadsProbe");
            GameObject probeObject = benchProbeDrawer;
            {
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = 0;
                camera.depth = 100f;
                GlQuadsProbe probe = probeObject.AddComponent<GlQuadsProbe>();
                probe.Material = material;

                var lines = new List<string>();
                float baseBatches = 0f, baseDraws = 0f, baseSetPass = 0f;
                int unfocused = 0;
                for (int step = 0; step < counts.Length; step++)
                {
                    probe.Quads = counts[step];
                    for (int i = 0; i < Warmup; i++) yield return null;
                    probe.FramesDrawn = 0;
                    var batches = new List<float>(Frames);
                    var draws = new List<float>(Frames);
                    var setPass = new List<float>(Frames);
                    for (int i = 0; i < Frames; i++)
                    {
                        yield return null;
                        batches.Add(UnityStats.batches);
                        draws.Add(UnityStats.drawCalls);
                        setPass.Add(UnityStats.setPassCalls);
                        if (!UnityEditorInternal.InternalEditorUtility.isApplicationActive) unfocused++;
                    }
                    Assert.That(probe.Failed, Is.False, "Sprites/Default SetPass(0) failed in the probe.");
                    if (counts[step] > 0)
                        Assert.That(probe.FramesDrawn, Is.GreaterThanOrEqualTo(Frames * 9 / 10),
                            $"N={counts[step]}: the probe repainted in only {probe.FramesDrawn} of {Frames} frames.");
                    float b = Median(batches), d = Median(draws), s = Median(setPass);
                    if (step == 0) { baseBatches = b; baseDraws = d; baseSetPass = s; }
                    lines.Add($"  N={counts[step],5} quads ({counts[step] * 4,6} verts) | batches {b} (+{b - baseBatches}) | " +
                              $"draw calls {d} (+{d - baseDraws}) | setPass {s} (+{s - baseSetPass}) | " +
                              $"min/max batches {Min(batches)}/{Max(batches)} | repainted {probe.FramesDrawn}/{Frames}");
                }
                TestContext.Out.WriteLine(
                    $"GL.QUADS batch split probe (Unity {Application.unityVersion}, {Screen.width}x{Screen.height}, " +
                    $"medians of {Frames} frames, out of focus {unfocused}):");
                foreach (string line in lines) TestContext.Out.WriteLine(line);
                Assert.That(unfocused, Is.EqualTo(0), "The editor lost focus while sampling; numbers are not comparable.");
            }
#else
            Assert.Fail("Race field tests require the Unity Editor.");
            yield break;
#endif
        }

        private static float Median(List<float> values)
        {
            var sorted = new List<float>(values);
            sorted.Sort();
            return sorted[sorted.Count / 2];
        }

        private static float Min(List<float> values)
        {
            float min = float.MaxValue;
            foreach (float v in values) min = Mathf.Min(min, v);
            return min;
        }

        private static float Max(List<float> values)
        {
            float max = float.MinValue;
            foreach (float v in values) max = Mathf.Max(max, v);
            return max;
        }

        // Draws Quads small quads in one GL.QUADS batch per repaint, the way ChainRushHud.DrawTrackDotsGl does.
        private sealed class GlQuadsProbe : MonoBehaviour
        {
            public Material Material { get; set; }
            public int Quads { get; set; }
            public int FramesDrawn { get; set; }
            public bool Failed { get; private set; }

            private void OnGUI()
            {
                if (Event.current.type != EventType.Repaint || Quads <= 0 || Material == null) return;
                float width = Screen.width, height = Screen.height;
                GL.PushMatrix();
                GL.LoadPixelMatrix(0f, width, height, 0f);
                if (!Material.SetPass(0))
                {
                    GL.PopMatrix();
                    Failed = true;
                    return;
                }
                GL.Begin(GL.QUADS);
                GL.Color(Color.white);
                const float Size = MinimapLook.TrackDot, Step = MinimapLook.TrackDot + 1f, Half = Size * 0.5f;
                int columns = Mathf.Max(1, Mathf.FloorToInt(width / Step));
                int rows = Mathf.Max(1, Mathf.FloorToInt(height / Step));
                for (int i = 0; i < Quads; i++)
                {
                    float x = Half + (i % columns) * Step, y = Half + (i / columns % rows) * Step;
                    GL.TexCoord2(0f, 0f); GL.Vertex3(x - Half, y - Half, 0f);
                    GL.TexCoord2(1f, 0f); GL.Vertex3(x + Half, y - Half, 0f);
                    GL.TexCoord2(1f, 1f); GL.Vertex3(x + Half, y + Half, 0f);
                    GL.TexCoord2(0f, 1f); GL.Vertex3(x - Half, y + Half, 0f);
                }
                GL.End();
                GL.PopMatrix();
                FramesDrawn++;
            }
        }

        // The lobby's, HUD's and camera's settings are a bench's own (ChainRushProbeTests keeps the lobby's apart the same
        // way): a Tab pressed while it runs moves only this store's minimap, and the player's speed view is not used.
        private void BenchUseOwnSettings()
        {
            benchPriorSettings = LobbyMenu.DefaultSettings;
            benchPriorRecords = LobbyMenu.DefaultRecords;
            LobbyMenu.DefaultRecords = new BestRecords("ChainRush.Test.RaceFieldBenchLobby.");
            benchSettings = new GameSettings("ChainRush.Test.RaceFieldBench.");
            benchSettings.Clear();
            LobbyMenu.DefaultSettings = benchSettings;
        }

        // Called from TearDown: whatever a bench left on, put back.
        private void BenchCleanUp()
        {
            try
            {
                benchSampler?.Stop();
                benchSampler = null;
                if (benchLoaded != null) SceneManager.sceneLoaded -= benchLoaded;
                benchLoaded = null;
                if (benchStreets != null) benchStreets.SetActive(true);
                benchStreets = null;
                if (benchMinimapHud != null) SetShowMinimap(benchMinimapHud, true);
                benchMinimapHud = null;
            }
            finally
            {
                if (benchProbeDrawer != null) UnityEngine.Object.Destroy(benchProbeDrawer);
                benchProbeDrawer = null;
                if (benchProbeCamera != null) UnityEngine.Object.Destroy(benchProbeCamera);
                benchProbeCamera = null;
                if (benchProbeMaterial != null) UnityEngine.Object.Destroy(benchProbeMaterial);
                benchProbeMaterial = null;
                if (benchProbeTexture != null) UnityEngine.Object.Destroy(benchProbeTexture);
                benchProbeTexture = null;
                if (benchSettings != null)
                {
                    LobbyMenu.DefaultSettings = benchPriorSettings;
                    LobbyMenu.DefaultRecords = benchPriorRecords;
                    benchPriorRecords = null;
                    benchSettings.Clear();
                    benchSettings = null;
                    benchPriorSettings = null;
                }
            }
        }

#if UNITY_EDITOR
        private IEnumerator BenchLobbySetup(string title, Action<RaceSetup> chosen)
        {
            Time.timeScale = 1f;
            BenchUseOwnSettings();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(BenchLobby, new LoadSceneParameters(LoadSceneMode.Single));
            LobbyMenu menu = Find<LobbyMenu>(SceneManager.GetActiveScene());
            chosen(ChainRushFlowTests.LobbyLapSetup(menu, title, SpeedClass.Fast, Profile("Alpha")));
        }
#endif

        // Loads the race as ChainRushFlowTests.LoadLapRace does (its checks included), with this fixture's records and
        // ghosts, then gives the HUD and the camera the bench's settings. Given a sampler, also samples every loading
        // frame and notes each opponent copy's load in it.
        private IEnumerator BenchLoad(RaceSetup setup, FrameSampler loading)
        {
            if (loading != null)
            {
                benchLoaded = (scene, mode) =>
                {
                    if (mode == LoadSceneMode.Additive && scene.name == RaceLaunch.RaceScene) loading.NoteCopy(EnabledLights(scene));
                };
                SceneManager.sceneLoaded += benchLoaded;
                benchSampler = loading;
                loading.Start();
            }
            IEnumerator load = ChainRushFlowTests.LoadLapRace(setup, records, ghosts, found => assembler = found);
            while (load.MoveNext())
            {
                yield return load.Current;
                loading?.Sample();
            }
            if (loading != null)
            {
                // Capture the final opponent copy's settle frames right after LoadLapRace completes.
                for (int extra = 0; extra < 2; extra++)
                {
                    yield return null;
                    loading.Sample();
                }
                loading.Stop();
                benchSampler = null;
                SceneManager.sceneLoaded -= benchLoaded;
                benchLoaded = null;
            }
            Scene race = SceneManager.GetActiveScene();
            player = RaceWorld.FromScene(race);
            Find<ChainRushHud>(race).Settings = benchSettings;
            Find<FollowCamera>(race).Settings = benchSettings;
        }

        private IEnumerator BenchWaitForGo()
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while ((!player.Game.IsRunning || player.Game.Elapsed < BenchAfterGo) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(player.Game.IsRunning, Is.True, "The race never started after its countdown.");
            Assert.That(player.Game.Elapsed, Is.GreaterThanOrEqualTo(BenchAfterGo), "The run stopped before GO! went.");
        }

        // BenchWarmup frames, then a frame sample each frame the run is still going, until at least minFrames frames and
        // minSeconds; a run that stops first fails.
        // Given a HUD, also samples the minimap's part markers and its track dots drawn.
        private IEnumerator BenchSample(string label, RunnerMotor runner, int minFrames, float minSeconds, List<FrameSampler> results,
            ChainRushHud hud = null)
        {
            var sampler = new FrameSampler(label, runner, hud);
            results.Add(sampler);
            for (int f = 0; f < BenchWarmup; f++) yield return null;
            benchSampler = sampler;
            sampler.Start();
            float start = Time.realtimeSinceStartup;
            bool stopped = false;
            while (sampler.Count < minFrames || Time.realtimeSinceStartup - start < minSeconds)
            {
                yield return null;
                if (!player.Game.IsRunning)
                {
                    stopped = true;
                    break;
                }
                sampler.Sample();
            }
            sampler.Stop();
            benchSampler = null;
            Assert.That(stopped, Is.False, $"{label}: the run stopped after {sampler.Count} frames and {sampler.Seconds:0.0} s.");
        }

        // One line per sampled stretch, then the run fails if any frame was taken with the editor out of focus.
        private static void BenchReport(string title, string scene, List<FrameSampler> results)
        {
            var lines = new List<string>();
            int unfocused = 0;
            foreach (FrameSampler sampler in results)
            {
                lines.Add(sampler.Summary());
                unfocused += sampler.Unfocused;
            }
            Debug.Log($"ChainRush bench {title} (Unity {Application.unityVersion}, Fast, {scene}):\n" + string.Join("\n", lines));
            Assert.That(unfocused, Is.EqualTo(0), "The editor lost focus while sampling; these numbers do not count. Run it again in front.");
        }

        private static void SetShowMinimap(ChainRushHud hud, bool on)
        {
#if UNITY_EDITOR
            var serialized = new SerializedObject(hud);
            SerializedProperty prop = serialized.FindProperty("showMinimap");
            Assert.That(prop, Is.Not.Null, "ChainRushHud has no serialized field 'showMinimap'.");
            prop.boolValue = on;
            serialized.ApplyModifiedPropertiesWithoutUndo();
#endif
        }

        private static GameObject FindIn(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
                    if (part.name == name) return part.gameObject;
            return null;
        }

        // Renderers on in the decoration scene. Not its vertices: a statically batched MeshFilter gives the combined mesh.
        private static int EnvironmentRenderers(Scene scene)
        {
            int shown = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Renderer part in root.GetComponentsInChildren<Renderer>(false))
                    if (part.enabled) shown++;
            return shown;
        }

        private static int EnabledLights(Scene scene)
        {
            int lights = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Light lamp in root.GetComponentsInChildren<Light>(false))
                    if (lamp.enabled) lights++;
            return lights;
        }

        private static int EnabledLightsInAllScenes()
        {
            int lights = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++) lights += EnabledLights(SceneManager.GetSceneAt(i));
            return lights;
        }

        // The p-th fraction of sorted values (nearest rank).
        private static float Percentile(List<float> sorted, float p)
        {
            if (sorted.Count == 0) return 0f;
            int rank = Mathf.Clamp(Mathf.CeilToInt(p * sorted.Count) - 1, 0, sorted.Count - 1);
            return sorted[rank];
        }

        // Holds the throttle off, so the runner stays on the start line.
        private sealed class HoldStill : IInputSource
        {
            public void Poll() { }
            public void Clear() { }
            public TickInput Consume() => new TickInput(0f, false, false, coasting: true);
        }

        // Per-frame samples of one stretch of a bench, taken by Sample between Start and Stop. The two CPU frame times
        // are Double counters, the rest Int64 (GetAvailable, 6000.3.25f1); times are ns, the GC counter bytes.
        private sealed class FrameSampler
        {
            private readonly string label;
            private readonly RunnerMotor runner;
            private readonly List<float> delta = new List<float>(BenchSamples * 4);
            private readonly List<float> statsFrame = new List<float>(BenchSamples * 4);
            private readonly List<float> statsRender = new List<float>(BenchSamples * 4);
            private readonly List<float> mainThread = new List<float>(BenchSamples * 4);
            private readonly List<float> renderThread = new List<float>(BenchSamples * 4);
            private readonly List<float> gpuFrame = new List<float>(BenchSamples * 4);
            private readonly List<float> waitPresent = new List<float>(BenchSamples * 4);
            private readonly List<float> waitTargetFps = new List<float>(BenchSamples * 4);
            private readonly List<float> physics = new List<float>(BenchSamples * 4);
            private readonly List<float> gui = new List<float>(BenchSamples * 4);
            private readonly List<float> gcBytes = new List<float>(BenchSamples * 4);
            private readonly List<float> batches = new List<float>(BenchSamples * 4);
            private readonly List<float> setPass = new List<float>(BenchSamples * 4);
            private readonly List<float> vertices = new List<float>(BenchSamples * 4);
            // The minimap's parts (ChainRushHud.Marker*) and the track dots it drew, only when given a HUD.
            private readonly ChainRushHud hud;
            private readonly List<float> mapBackdrop = new List<float>(BenchSamples * 4);
            private readonly List<float> mapTrackDots = new List<float>(BenchSamples * 4);
            private readonly List<float> mapRacerDots = new List<float>(BenchSamples * 4);
            private readonly List<float> mapPlayer = new List<float>(BenchSamples * 4);
            private readonly List<float> mapDotsDrawn = new List<float>(BenchSamples * 4);
            // The four parts summed in the same frame (a p99 of each part does not bound the p99 of their sum).
            private readonly List<float> mapTotal = new List<float>(BenchSamples * 4);
            private ProfilerRecorder mainRecorder, renderRecorder, gpuRecorder, presentRecorder, targetFpsRecorder, physicsRecorder, guiRecorder, gcRecorder;
            private ProfilerRecorder backdropRecorder, trackDotsRecorder, racerDotsRecorder, playerRecorder;
            private bool recording;
            private float startedAt;
            private int swinging, boosting, drafting;
            private int presentObserved, targetFpsObserved;
            private int width, height;

            public FrameSampler(string label, RunnerMotor runner, ChainRushHud hud = null)
            {
                this.label = label;
                this.runner = runner;
                this.hud = hud;
            }

            public int Count => delta.Count;
            public float Seconds { get; private set; }
            public int Unfocused { get; private set; }
            // Sampled frames in which the minimap repainted (only counted when given a HUD).
            public int MapFramesDrawn { get; private set; }
            // Each opponent copy seen loading: the index of the next sample when it loaded, and its lights on then. Whether
            // its cost lands in that sample's frame or the one after depends on where sceneLoaded falls in the frame against
            // the coroutine's resume, so read it as that frame ± 1.
            public List<(int frame, int lights)> Copies { get; } = new List<(int frame, int lights)>();

            public void Start()
            {
                try
                {
                    mainRecorder = Begin(ProfilerCategory.Render, "CPU Main Thread Frame Time");
                    renderRecorder = Begin(ProfilerCategory.Render, "CPU Render Thread Frame Time");
                    gpuRecorder = Begin(ProfilerCategory.Render, "GPU Frame Time");
                    presentRecorder = Begin(ProfilerCategory.Render, "Gfx.WaitForPresentOnGfxThread");
                    targetFpsRecorder = Begin(new ProfilerCategory("VSync"), "WaitForTargetFPS");
                    physicsRecorder = Begin(ProfilerCategory.Physics, "Physics.Simulate");
                    guiRecorder = Begin(ProfilerCategory.Gui, "GUI.Repaint");
                    gcRecorder = Begin(ProfilerCategory.Memory, "GC Allocated In Frame");
                    if (hud != null)
                    {
                        backdropRecorder = Begin(ProfilerCategory.Gui, ChainRushHud.MarkerBackdrop);
                        trackDotsRecorder = Begin(ProfilerCategory.Gui, ChainRushHud.MarkerTrackDots);
                        racerDotsRecorder = Begin(ProfilerCategory.Gui, ChainRushHud.MarkerRacerDots);
                        playerRecorder = Begin(ProfilerCategory.Gui, ChainRushHud.MarkerPlayer);
                    }
                }
                catch
                {
                    DisposeRecorders();
                    throw;
                }
                recording = true;
                width = Screen.width;
                height = Screen.height;
                startedAt = Time.realtimeSinceStartup;
            }

            // Safe to call twice (a bench, then TearDown).
            public void Stop()
            {
                if (!recording) return;
                recording = false;
                Seconds = Time.realtimeSinceStartup - startedAt;
                DisposeRecorders();
            }

            private void DisposeRecorders()
            {
                if (mainRecorder.Valid) mainRecorder.Dispose();
                if (renderRecorder.Valid) renderRecorder.Dispose();
                if (gpuRecorder.Valid) gpuRecorder.Dispose();
                if (presentRecorder.Valid) presentRecorder.Dispose();
                if (targetFpsRecorder.Valid) targetFpsRecorder.Dispose();
                if (physicsRecorder.Valid) physicsRecorder.Dispose();
                if (guiRecorder.Valid) guiRecorder.Dispose();
                if (gcRecorder.Valid) gcRecorder.Dispose();
                if (backdropRecorder.Valid) backdropRecorder.Dispose();
                if (trackDotsRecorder.Valid) trackDotsRecorder.Dispose();
                if (racerDotsRecorder.Valid) racerDotsRecorder.Dispose();
                if (playerRecorder.Valid) playerRecorder.Dispose();
            }

            private static ProfilerRecorder Begin(ProfilerCategory category, string name)
            {
                ProfilerRecorder recorder = ProfilerRecorder.StartNew(category, name);
                if (recorder.Valid) return recorder;
                recorder.Dispose();
                throw new InvalidOperationException($"No profiler counter '{name}' in this editor.");
            }

            public void NoteCopy(int lights) => Copies.Add((delta.Count, lights));

            public void Sample()
            {
                if (!recording) throw new InvalidOperationException($"{label}: Sample outside Start/Stop.");
                delta.Add(Time.unscaledDeltaTime * 1000f);
#if UNITY_EDITOR
                statsFrame.Add(UnityStats.frameTime * 1000f);
                statsRender.Add(UnityStats.renderTime * 1000f);
                batches.Add(UnityStats.batches);
                setPass.Add(UnityStats.setPassCalls);
                vertices.Add(UnityStats.vertices);
                if (!UnityEditorInternal.InternalEditorUtility.isApplicationActive) Unfocused++;
#endif
                mainThread.Add((float)(mainRecorder.LastValueAsDouble / 1e6));
                renderThread.Add((float)(renderRecorder.LastValueAsDouble / 1e6));
                gpuFrame.Add((float)(gpuRecorder.LastValueAsDouble / 1e6));
                if (presentRecorder.Count > 0)
                {
                    presentObserved++;
                    waitPresent.Add(presentRecorder.LastValue / 1e6f);
                }
                if (targetFpsRecorder.Count > 0)
                {
                    targetFpsObserved++;
                    waitTargetFps.Add(targetFpsRecorder.LastValue / 1e6f);
                }
                physics.Add(physicsRecorder.LastValue / 1e6f);
                gui.Add(guiRecorder.LastValue / 1e6f);
                gcBytes.Add(gcRecorder.LastValue);
                if (hud != null)
                {
                    float backdropMs = backdropRecorder.LastValue / 1e6f;
                    float trackDotsMs = trackDotsRecorder.LastValue / 1e6f;
                    float racerDotsMs = racerDotsRecorder.LastValue / 1e6f;
                    float playerMs = playerRecorder.LastValue / 1e6f;
                    mapBackdrop.Add(backdropMs);
                    mapTrackDots.Add(trackDotsMs);
                    mapRacerDots.Add(racerDotsMs);
                    mapPlayer.Add(playerMs);
                    mapTotal.Add(backdropMs + trackDotsMs + racerDotsMs + playerMs);
                    mapDotsDrawn.Add(hud.MinimapShown ? hud.MinimapTrackDots : 0);
                    // The track dots' GL batch takes time whenever the map repaints, so a frame with none did not draw it.
                    if (trackDotsRecorder.LastValue > 0) MapFramesDrawn++;
                }
                if (runner == null) return;
                if (runner.IsSwinging) swinging++;
                if (runner.IsSlingPulling) boosting++;
                if (runner.IsDrafting) drafting++;
            }

            public string Summary()
            {
                string line = $"  [{label}] {delta.Count} frames over {Seconds:0.0} s at {width}x{height}, out of focus {Unfocused} | " +
                              $"dt ms {Stats(delta)} | statsFrame {Stats(statsFrame)} | statsRender {Stats(statsRender)} | " +
                              $"CPU main {Stats(mainThread)} | CPU render {Stats(renderThread)} | GPU {Stats(gpuFrame)} | " +
                              $"waitPresent {OptionalStats(waitPresent, presentObserved)} | waitTargetFPS {OptionalStats(waitTargetFps, targetFpsObserved)} | Physics.Simulate {Stats(physics)} | " +
                              $"GUI.Repaint {Stats(gui)} | GC B/frame {Stats(gcBytes)} | batches {Stats(batches)} | setPass {Stats(setPass)} | " +
                              $"verts {Stats(vertices)}";
                // Not `hud != null`: by the report a sampled pass's HUD is destroyed with its scene, and Unity's == says null.
                if (!ReferenceEquals(hud, null))
                    line += $" | minimap ms backdrop {Stats(mapBackdrop)} | track dots {Stats(mapTrackDots)} | racer dots {Stats(mapRacerDots)} | " +
                            $"player {Stats(mapPlayer)} | per-frame total {Stats(mapTotal)} | drawn in {MapFramesDrawn}/{delta.Count} frames | " +
                            $"track dots drawn {Stats(mapDotsDrawn)}";
                if (runner != null)
                    line += $" | frames swinging {swinging}, booster pulling {boosting}, drafting {drafting}";
                if (Copies.Count > 0 || label.Contains("loading"))
                    line += $"\n    per frame dt ms [{string.Join(", ", delta.ConvertAll(v => v.ToString("0.0")))}]" +
                            $"\n    per frame CPU main ms [{string.Join(", ", mainThread.ConvertAll(v => v.ToString("0.0")))}]" +
                            $"\n    opponent copies loaded at sample (±1, lights on then) [{string.Join(", ", Copies.ConvertAll(c => $"#{c.frame} ({c.lights})"))}]";
                return line;
            }

            private static string OptionalStats(List<float> values, int observed)
                => observed == 0 ? "unobserved" : $"{Stats(values)} (n={observed})";

            // mean / p50 / p99 / max.
            private static string Stats(List<float> values)
            {
                if (values.Count == 0) return "-";
                var sorted = new List<float>(values);
                sorted.Sort();
                double sum = 0d;
                foreach (float v in sorted) sum += v;
                return $"{sum / sorted.Count:0.##}/{Percentile(sorted, 0.5f):0.##}/{Percentile(sorted, 0.99f):0.##}/{sorted[sorted.Count - 1]:0.##}";
            }
        }

        // ---- helpers -------------------------------------------------------------------------------

        private static RunnerProfile Profile(string name)
        {
#if UNITY_EDITOR
            var profile = AssetDatabase.LoadAssetAtPath<RunnerProfile>(string.Format(ProfilePath, name));
            Assert.That(profile, Is.Not.Null, "No runner profile " + name);
            return profile;
#else
            Assert.Fail("Race field tests require the Unity Editor.");
            return null;
#endif
        }

        private static RaceSetup Setup(RaceMode mode = RaceMode.Single)
        {
#if UNITY_EDITOR
            var stadium = AssetDatabase.LoadAssetAtPath<TrackDefinition>(StadiumPath);
            Assert.That(stadium, Is.Not.Null);
            return new RaceSetup(stadium, "STADIUM", "", mode, SpeedClass.Fast, Profile("Alpha"));
#else
            Assert.Fail("Race field tests require the Unity Editor.");
            return default;
#endif
        }

        // Loads the race scene with the setup, as the lobby does, and waits until it is assembled (opponents included).
        private IEnumerator LoadRace(RaceSetup setup)
        {
#if UNITY_EDITOR
            RaceLaunch.Request(setup);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Fail("Race field tests require the Unity Editor.");
            yield break;
#endif
            Scene scene = SceneManager.GetActiveScene();
            player = RaceWorld.FromScene(scene);
            assembler = Find<RaceAssembler>(scene);
            assembler.Records = records;
            assembler.Ghosts = ghosts;
            float deadline = Time.realtimeSinceStartup + 60f;
            while (assembler.IsAssembling && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(assembler.IsAssembling, Is.False, "The race was never assembled.");
            Assert.That(assembler.IsLaunched, Is.True);
            yield return null;
        }

        private static IEnumerator WaitForTick(ChainRushGame game, int tick)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (game.Tick < tick && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(game.Tick, Is.GreaterThanOrEqualTo(tick), "The race did not reach tick " + tick);
        }

        private static void AssertInStep(RaceField field, ChainRushGame game, string when)
        {
            Assert.That(game.IsRunning, Is.True, when);
            AssertTicks(field, game.Tick, when);
            foreach (RaceWorld world in field.Opponents) Assert.That(world.Game.IsRunning, Is.True, when);
        }

        private static void AssertTicks(RaceField field, int tick, string when)
        {
            for (int i = 0; i < field.Opponents.Count; i++)
                Assert.That(field.Opponents[i].Game.Tick, Is.EqualTo(tick), $"Opponent {i} while {when}.");
        }

        private static CircuitBot Bot(RaceWorld world) => new CircuitBot(world.Game, world.Player, world.Grapple, world.Circuit);

        private static StateTrace Trace(RaceWorld world, IInputSource inner) => new StateTrace(world.Game, world.Player, inner,
            ("lapProgress", () => world.Circuit.Laps.Progress),
            ("checkpoints", () => world.Circuit.Laps.CheckpointsPassed),
            ("laps", () => world.Circuit.Laps.CompletedLaps));

        private static T Find<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            Assert.Fail($"The scene '{scene.name}' has no {typeof(T).Name}.");
            return null;
        }

        private static List<T> All<T>(Scene scene) where T : Component
        {
            var found = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects()) found.AddRange(root.GetComponentsInChildren<T>(true));
            return found;
        }
    }
}
