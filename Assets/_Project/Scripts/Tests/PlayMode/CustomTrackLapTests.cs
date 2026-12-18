using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Bots;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

namespace ProtoHarness.Tests.PlayMode
{
    // One bot lap on each custom track JSON (docs/PROPOSAL_CIRCUIT_MAKER.md 2-4): the race scene with no decoration
    // (EnvironmentScene ""), a one-lap copy, CircuitBot driving, test stores for records and ghosts, nothing kept.
    // The numbers go to the result XML's output as "key: value" lines for whoever wrote the track (a person or an AI).
    // A bot that does not finish is reported as that, not as a broken track: CircuitBot has only ever raced the built-in
    // tracks, so a failure here does not say which of the two is at fault. Explicit: run it by name.
    [Explicit]
    public sealed class CustomTrackLapTests
    {
        private const string RacePath = "Assets/_Project/Scenes/ChainRushCircuit.unity";
        private const float LapTimeout = 120f;

        private RunnerProfile runner;
        private BestRecords records;
        private GhostFiles ghosts;
        private string ghostFolder;
        private TrackDefinition track;
        private float scale;

        // File names only, so a case reads BotLap_OnTheCustomTrack("sample-loop.json") and can be picked by name.
        public static IEnumerable<string> TrackFiles()
        {
            if (!Directory.Exists(TrackReport.CustomTracksFolder))
                throw new DirectoryNotFoundException("CustomTrackLapTests: there is no folder " + TrackReport.CustomTracksFolder + ".");
            string[] files = Directory.GetFiles(TrackReport.CustomTracksFolder, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string file in files) yield return Path.GetFileName(file);
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            scale = Time.timeScale;
            RaceLaunch.Clear();
            runner = ScriptableObject.CreateInstance<RunnerProfile>();
            runner.name = "TestRunner";
            records = new BestRecords("ChainRush.Test.CustomTrackLap.");
            ghostFolder = Path.Combine(Path.GetTempPath(), "ProtoHarnessTests", "CustomTrackGhosts");
            if (Directory.Exists(ghostFolder)) Directory.Delete(ghostFolder, true);
            ghosts = new GhostFiles(ghostFolder);
            // A race reads its record and ghost in Start, before a test hands it these: the same stores, never the player's.
            RaceAssembler.DefaultRecords = records;
            RaceAssembler.DefaultGhosts = ghosts;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = scale;
            RaceLaunch.Clear();
            RaceAssembler.DefaultRecords = null;
            RaceAssembler.DefaultGhosts = null;
            if (track != null)
            {
                foreach (SpeedClass speed in Enum.GetValues(typeof(SpeedClass))) records.Clear(track.name, speed);
                UnityEngine.Object.Destroy(track);
            }
            if (runner != null) UnityEngine.Object.Destroy(runner);
            if (Directory.Exists(ghostFolder)) Directory.Delete(ghostFolder, true);
            yield return null;
            TestLogs.AssertNoUnexpected();
        }

        [UnityTest, Explicit, Timeout(180000)]
        public IEnumerator BotLap_OnTheCustomTrack([ValueSource(nameof(TrackFiles))] string file)
        {
#if UNITY_EDITOR
            string json = File.ReadAllText(Path.Combine(TrackReport.CustomTracksFolder, file));
            TrackData data = TrackCodec.ParseJson(json);
            // Records and ghosts would be kept under the original's key, so the one-lap copy carries that name.
            string key = TrackHash.CustomKey(data.Id, TrackHash.Compute(data));
            TrackData oneLap = data.Clone();
            oneLap.LapCount = 1;
            track = TrackDefinition.FromData(oneLap, key);
            Assert.That(TrackReport.IsLaunchReady(track, out string notReady), Is.True, "The race scene would refuse " + file + ": " + notReady);
            TrackLook look = null;
            if (data.LookPreset.Length > 0)
            {
                look = AssetDatabase.LoadAssetAtPath<TrackLook>("Assets/_Project/Data/" + data.LookPreset + ".asset");
                Assert.That(look, Is.Not.Null, $"{file}: no TrackLook named {data.LookPreset} in Assets/_Project/Data.");
            }
            var setup = new RaceSetup(track, data.Title, "", RaceMode.Single, SpeedClass.Fast, runner, look, keepRecord: false);

            RaceLaunch.Request(setup);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(RacePath, new LoadSceneParameters(LoadSceneMode.Single));
            Scene scene = SceneManager.GetActiveScene();
            RaceAssembler assembler = Find<RaceAssembler>(scene);
            assembler.Records = records;
            assembler.Ghosts = ghosts;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (assembler.IsAssembling && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(assembler.IsAssembling, Is.False, file + ": the race never finished assembling.");
            Assert.That(assembler.IsLaunched, Is.True, file + ": the race did not launch.");
            CircuitRace circuit = Find<CircuitRace>(scene);
            Assert.That(circuit.Definition, Is.SameAs(track));
            ChainRushGame game = Find<ChainRushGame>(scene);
            RunnerMotor player = Find<RunnerMotor>(scene);

            game.SetInputSource(new CircuitBot(game, player, player.GetComponent<GrappleController>(), circuit));
            Time.timeScale = 6f;
            game.StartRun();
            deadline = Time.realtimeSinceStartup + LapTimeout;
            while (!game.HasFinished && !game.HasFailed && Time.realtimeSinceStartup < deadline) yield return null;
            Time.timeScale = scale;

            int ticks = game.HasFinished ? circuit.Laps.TotalTicks : 0;
            TestContext.WriteLine("file: " + file);
            TestContext.WriteLine("track: " + key);
            TestContext.WriteLine("lapLength: " + track.LapLength.ToString("F1") + " m");
            TestContext.WriteLine("finished: " + (game.HasFinished ? "yes" : "no"));
            TestContext.WriteLine("fell: " + (game.HasFailed ? "yes" : "no"));
            TestContext.WriteLine("lapTicks: " + ticks);
            TestContext.WriteLine("lapSeconds: " + Ticks.ToSeconds(ticks).ToString("F2"));
            Assert.That(game.HasFailed, Is.False, file + ": the bot fell (bot did not finish — the track or the bot, not told apart).");
            Assert.That(game.HasFinished, Is.True, file + $": the bot did not finish within {LapTimeout} s (bot did not finish — the track or the bot, not told apart).");

            yield return null;
            Assert.That(records.TryGet(key, SpeedClass.Fast, out _), Is.False, "A test drive keeps no best.");
            Assert.That(ghosts.TryLoad(key, SpeedClass.Fast, out _), Is.False, "A test drive keeps no ghost.");

            assembler.ReturnToLobby();
            deadline = Time.realtimeSinceStartup + 10f;
            while (SceneManager.GetActiveScene().name != RaceLaunch.LobbyScene && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(RaceLaunch.LobbyScene));
#else
            Assert.Fail("Custom track laps require the Unity Editor.");
            yield break;
#endif
        }

        private static T Find<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            Assert.Fail($"No {typeof(T).Name} in {scene.name}.");
            return null;
        }
    }
}
