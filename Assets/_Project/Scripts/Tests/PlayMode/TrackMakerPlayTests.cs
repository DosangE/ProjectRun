#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Bots;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Flow.Lobby;
using ProtoHarness.ChainRush.Flow.Maker;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProtoHarness.Tests.PlayMode
{
    // End-to-end flow for the in-game track maker (circuit maker 2-B, docs/PROPOSAL_CIRCUIT_MAKER_2B.md):
    // lobby entry -> maker mode on ChainRushCircuit -> save/load -> test drive finish verifies -> return to maker -> lobby.
    public sealed class TrackMakerPlayTests
    {
        private static readonly string CustomFolder = Path.Combine(Path.GetTempPath(), "ProtoHarnessTests", "MakerPlayTracks");
        private static readonly string RaceGhostFolder = Path.Combine(Path.GetTempPath(), "ProtoHarnessTests", "MakerPlayRaceGhosts");
        private CustomTrackFiles customTracks;
        private GameSettings lobbySettings;
        private float savedTimeScale;

        [SetUp]
        public void SetUp()
        {
            savedTimeScale = Time.timeScale;
            lobbySettings = new GameSettings("ChainRush.Test.MakerPlay.");
            lobbySettings.Clear();
            LobbyMenu.DefaultSettings = lobbySettings;
            // The track page reads records in the lobby's Awake: an empty store of the tests' own, never the player's.
            LobbyMenu.DefaultRecords = new BestRecords("ChainRush.Test.TrackMakerLobby.");
            if (Directory.Exists(CustomFolder)) Directory.Delete(CustomFolder, true);
            customTracks = new CustomTrackFiles(CustomFolder);
            LobbyMenu.DefaultCustomTracks = customTracks;
            // A race reads its record and ghost in Start: stores of the tests' own, never the player's.
            RaceAssembler.DefaultRecords = new BestRecords("ChainRush.Test.TrackMakerRace.");
            if (Directory.Exists(RaceGhostFolder)) Directory.Delete(RaceGhostFolder, true);
            RaceAssembler.DefaultGhosts = new GhostFiles(RaceGhostFolder);
            RaceLaunch.Clear();
            TrackEditorSession.Clear();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            try
            {
                Time.timeScale = savedTimeScale;
                RaceLaunch.Clear();
                TrackEditorSession.Clear();
                yield return null;
                TestLogs.AssertNoUnexpected();
            }
            finally
            {
                LobbyMenu.DefaultSettings = null;
                LobbyMenu.DefaultRecords = null;
                LobbyMenu.DefaultCustomTracks = null;
                RaceAssembler.DefaultRecords = null;
                RaceAssembler.DefaultGhosts = null;
                if (Directory.Exists(RaceGhostFolder)) Directory.Delete(RaceGhostFolder, true);
                if (Directory.Exists(CustomFolder)) Directory.Delete(CustomFolder, true);
            }
        }

        [UnityTest]
        public IEnumerator Maker_FromLobby_EntersMakerMode_SavesLoadsAndReturnsToLobby()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(RaceLaunch.LobbyScene);
            while (!load.isDone) yield return null;
            yield return null;

            LobbyMenu menu = FindInActiveScene<LobbyMenu>();
            Assert.That(menu, Is.Not.Null, "LobbyMenu must be present.");

            menu.Highlight(MainPage.MakerRow);
            menu.Confirm();

            yield return WaitForScene(RaceLaunch.RaceScene);
            yield return null;

            InGameTrackMaker maker = FindInActiveScene<InGameTrackMaker>();
            Assert.That(maker, Is.Not.Null, "Entering MakerRow mounts InGameTrackMaker on ChainRushCircuit.");
            Assert.That(maker.IsLaunchReady, Is.True, "Default oval is launch ready.");
            Assert.That(maker.HasFullScenery, Is.True, "Default oval builds full 3D scenery.");
            Assert.That(FindInActiveScene<ChainRushGame>(), Is.Null, "Race game component must be inactive in maker mode.");

            // No fog in the maker (user 2026-12-10): the far track stays clear, and the camera draws well past it.
            Camera view = Camera.main;
            Assert.That(view, Is.Not.Null, "The race scene's camera is tagged MainCamera.");
            Assert.That(RenderSettings.fog, Is.False, "The maker draws no fog.");
            Assert.That(view.farClipPlane, Is.GreaterThanOrEqualTo(3000f), "The maker camera draws far past the track.");

            // Save, switch to an unclosed draft, then load the saved oval back.
            maker.Draft.Id = "play_oval";
            maker.Draft.Title = "Play Oval";
            Assert.That(maker.SaveCurrent(), Is.True, maker.StatusMessage);
            Assert.That(File.Exists(customTracks.PathOf("play_oval")), Is.True);

            maker.NewDraft();
            Assert.That(maker.IsLaunchReady, Is.False, "Unclosed starter draft is not launch ready.");
            Assert.That(maker.HasFullScenery, Is.False, "Unclosed draft renders wireframe, not full scenery.");

            Assert.That(maker.LoadById("play_oval"), Is.True, maker.StatusMessage);
            Assert.That(maker.Draft.Id, Is.EqualTo("play_oval"));
            Assert.That(maker.IsLaunchReady, Is.True);

            // A fresh oval with the same id as an existing file must require explicit overwrite confirmation.
            maker.NewOval();
            maker.Draft.Id = "play_oval";
            maker.Draft.Title = "Should Not Overwrite";
            Assert.That(maker.SaveCurrent(allowOverwrite: false), Is.False, "Fresh draft must not silently overwrite existing file.");
            Assert.That(maker.SaveCurrent(allowOverwrite: true), Is.True, "Explicit overwrite succeeds.");

            // Deleting a mismatched copy.json must not erase play_oval.json even if copy.json embeds id 'play_oval'.
            string copyPath = Path.Combine(CustomFolder, "copy.json");
            File.WriteAllText(copyPath, TrackCodec.ToJson(maker.Draft));
            Assert.That(maker.DeleteFile("copy.json"), Is.True, maker.StatusMessage);
            Assert.That(File.Exists(copyPath), Is.False);
            Assert.That(File.Exists(customTracks.PathOf("play_oval")), Is.True);

            maker.ExitToLobby();
            yield return WaitForScene(RaceLaunch.LobbyScene);
            yield return null;

            LobbyMenu returned = FindInActiveScene<LobbyMenu>();
            Assert.That(returned, Is.Not.Null, "ExitToLobby returns to ChainRushLobby.");
            Assert.That(TrackEditorSession.HasPendingEditor, Is.False);
            Assert.That(TrackEditorSession.IsTestDrive, Is.False);
        }

        [UnityTest]
        public IEnumerator Maker_TestDriveFinish_VerifiesDraftAndReturnsToMaker()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync(RaceLaunch.LobbyScene);
            while (!load.isDone) yield return null;
            yield return null;

            LobbyMenu menu = FindInActiveScene<LobbyMenu>();
            menu.Highlight(MainPage.MakerRow);
            menu.Confirm();

            yield return WaitForScene(RaceLaunch.RaceScene);
            yield return null;

            InGameTrackMaker maker = FindInActiveScene<InGameTrackMaker>();
            Assert.That(maker, Is.Not.Null);
            // Make a quick 1-lap oval so the test finishes fast.
            maker.Draft.LapCount = 1;
            Assert.That(TrackEditorOps.IsVerified(maker.Draft), Is.False);
            Assert.That(maker.TryStartTestDrive(), Is.True, maker.StatusMessage);

            yield return WaitForActiveComponent<RaceAssembler>();
            yield return null;

            RaceAssembler assembler = FindInActiveScene<RaceAssembler>();
            Assert.That(assembler, Is.Not.Null);
            Assert.That(assembler.IsLaunched, Is.True);
            Assert.That(assembler.Setup.KeepRecord, Is.False, "Maker test drive must not write records.");
            Assert.That(TrackEditorSession.IsTestDrive, Is.True);

            while (assembler.IsAssembling) yield return null;

            ChainRushGame game = FindInActiveScene<ChainRushGame>();
            CircuitRace circuit = FindInActiveScene<CircuitRace>();
            RunnerMotor player = FindInActiveScene<RunnerMotor>();
            GrappleController grapple = player.GetComponent<GrappleController>();
            game.SetInputSource(new CircuitBot(game, player, grapple, circuit));

            Time.timeScale = 6f;
            float deadline = Time.realtimeSinceStartup + 25f;
            while (!game.HasFinished && !game.HasFailed && Time.realtimeSinceStartup < deadline)
                yield return null;
            Time.timeScale = savedTimeScale;

            Assert.That(game.HasFinished, Is.True, "1-lap default oval test drive must finish.");
            // Wait one frame for RaceAssembler.Update -> KeepFinish -> MarkTestDriveFinished.
            yield return null;

            assembler.ReturnToLobby();
            // The HUD draws again before the scene load lands: it must still read the test drive ("제작기로").
            Assert.That(TrackEditorSession.IsTestDrive, Is.True, "Leaving for the maker keeps the test drive until the maker re-opens.");
            yield return WaitForActiveComponent<InGameTrackMaker>();
            yield return null;

            InGameTrackMaker returnedMaker = FindInActiveScene<InGameTrackMaker>();
            Assert.That(returnedMaker, Is.Not.Null, "Returning from test drive re-opens InGameTrackMaker.");
            Assert.That(TrackEditorSession.IsTestDrive, Is.False);
            Assert.That(TrackEditorOps.IsVerified(returnedMaker.Draft), Is.True, "Finishing test drive must verify the draft.");
            Assert.That(returnedMaker.StatusMessage, Does.Contain("완주 검증 완료"));
        }

        [UnityTest]
        public IEnumerator Maker_BrokenUnsignedDraft_ReSavedCannotLaunderBotVerification()
        {
            // Plant a mismatched-filename unsigned JSON claiming authorVerified=true with a matching TrackHash.
            TrackDefinition ring = TrackDefinition.Ring("ring", 40f);
            TrackData forged;
            try
            {
                forged = TrackCodec.FromDefinition(ring, "laundered", "Laundered");
            }
            finally
            {
                UnityEngine.Object.Destroy(ring);
            }
            forged.AuthorVerified = true;
            forged.VerifiedHash = TrackHash.ToHex(TrackHash.Compute(forged));
            Directory.CreateDirectory(CustomFolder);
            File.WriteAllText(Path.Combine(CustomFolder, "copy.json"), TrackCodec.ToJson(forged));

            var copyBroken = new Regex("CustomTrackFiles: .*copy\\.json cannot race");
            // Lobby Awake lists the folder (1).
            LogAssert.Expect(LogType.Error, copyBroken);
            AsyncOperation load = SceneManager.LoadSceneAsync(RaceLaunch.LobbyScene);
            while (!load.isDone) yield return null;
            yield return null;

            LobbyMenu menu = FindInActiveScene<LobbyMenu>();
            menu.Highlight(MainPage.MakerRow);
            // Maker Awake -> RefreshSavedList lists the folder (2).
            LogAssert.Expect(LogType.Error, copyBroken);
            menu.Confirm();

            yield return WaitForScene(RaceLaunch.RaceScene);
            yield return null;

            InGameTrackMaker maker = FindInActiveScene<InGameTrackMaker>();
            Assert.That(maker, Is.Not.Null);
            Assert.That(maker.LoadById("laundered"), Is.True, maker.StatusMessage);
            Assert.That(maker.Draft.AuthorVerified, Is.False, "Unsigned Broken entry must not carry AuthorVerified into the maker.");
            Assert.That(TrackEditorOps.IsVerified(maker.Draft), Is.False);

            // SaveCurrent writes laundered.json + .sig and refreshes the list while copy.json is still present (3).
            LogAssert.Expect(LogType.Error, copyBroken);
            Assert.That(maker.SaveCurrent(allowOverwrite: true), Is.True, maker.StatusMessage);
            Assert.That(maker.DeleteFile("copy.json"), Is.True, maker.StatusMessage);

            maker.ExitToLobby();
            yield return WaitForScene(RaceLaunch.LobbyScene);
            yield return null;

            LobbyMenu returned = FindInActiveScene<LobbyMenu>();
            returned.Highlight(MainPage.SingleRow);
            returned.Confirm();
            returned.Highlight(SingleModePage.BotsRow);
            returned.Confirm();
            returned.Confirm(); // difficulty
            returned.Confirm(); // speed
            Assert.That(returned.CurrentPage, Is.EqualTo(LobbyMenu.Page.Track));
            returned.Highlight(5);
            Assert.That(returned.Description, Does.Contain("미검증"));
            returned.Confirm();
            Assert.That(returned.CurrentPage, Is.EqualTo(LobbyMenu.Page.Track), "Laundered track must stay locked out of bot races.");
        }

        [UnityTest]
        public IEnumerator Maker_MinRadiusWideRoadShortcutTrack_FinishIsNotRefusedByMinPlausibleTicks()
        {
            // Valid 1-lap track combining MinRadius (20 m), wide arc half-width (15 m), and a shortcut.
            TrackData data = TrackData.NewDraft("wide-r20-sc", "Wide R20 SC");
            data.LapCount = 1;
            data.RoadHalfWidth = 12f;
            data.CheckpointFractions = new[] { 0.5f };
            data.StartSlots = new[] { 0f };
            data.Segments.Clear();
            data.Segments.Add(TrackDefinition.Segment.Straight(80f, endHalfWidth: 12f));
            data.Segments.Add(TrackDefinition.Segment.Straight(20f, endHalfWidth: 15f));
            data.Segments.Add(TrackDefinition.Segment.Arc(20f, 180f, endHalfWidth: 15f));
            data.Segments.Add(TrackDefinition.Segment.Straight(20f, endHalfWidth: 12f));
            data.Segments.Add(TrackDefinition.Segment.Straight(80f, endHalfWidth: 12f));
            data.Segments.Add(TrackDefinition.Segment.Arc(20f, 180f, endHalfWidth: 12f));
            data.Shortcuts.Add(new TrackDefinition.Shortcut(20f, (float)(100d + 20d * Math.PI + 80d), 16f, 8f, 3f));
            string key = TrackHash.CustomKey("wide-r20-sc", TrackHash.Compute(data));
            RaceAssembler.DefaultRecords.Clear(key, SpeedClass.Fast);
            customTracks.Save(data);

            try
            {
                AsyncOperation load = SceneManager.LoadSceneAsync(RaceLaunch.LobbyScene);
                while (!load.isDone) yield return null;
                yield return null;

                LobbyMenu menu = FindInActiveScene<LobbyMenu>();
                menu.Highlight(MainPage.SingleRow);
                menu.Confirm();
                menu.Highlight(SingleModePage.TimeAttackRow);
                menu.Confirm();
                menu.Confirm(); // speed (Fast)
                Assert.That(menu.CurrentPage, Is.EqualTo(LobbyMenu.Page.Track));
                menu.Highlight(5);
                menu.Confirm(); // track -> runner
                Assert.That(menu.CurrentPage, Is.EqualTo(LobbyMenu.Page.Runner));
                menu.Confirm(); // start race

                yield return WaitForScene(RaceLaunch.RaceScene);
                yield return WaitForActiveComponent<RaceAssembler>();
                yield return null;

                RaceAssembler assembler = FindInActiveScene<RaceAssembler>();
                while (assembler.IsAssembling) yield return null;

                ChainRushGame game = FindInActiveScene<ChainRushGame>();
                CircuitRace circuit = FindInActiveScene<CircuitRace>();
                RunnerMotor player = FindInActiveScene<RunnerMotor>();
                GrappleController grapple = player.GetComponent<GrappleController>();
                game.SetInputSource(new CircuitBot(game, player, grapple, circuit));

                Time.timeScale = 6f;
                float deadline = Time.realtimeSinceStartup + 25f;
                while (!game.HasFinished && !game.HasFailed && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Time.timeScale = savedTimeScale;

                Assert.That(game.HasFinished, Is.True, "Wide R20 + shortcut track must finish cleanly.");
                yield return null;

                Assert.That(assembler.HasLastFinish, Is.True);
                Assert.That(assembler.LastFinishWasBest, Is.True, "Legitimate finish must not be refused by MinPlausibleTicks.");
                Assert.That(assembler.LastFinishKeptGhost, Is.True);
                Assert.That(RaceAssembler.DefaultRecords.TryGet(key, SpeedClass.Fast, out BestRecords.Record kept,
                    BestRecords.MinPlausibleTicks(assembler.Setup.Track)), Is.True);
                Assert.That(kept.Ticks, Is.EqualTo(circuit.Laps.TotalTicks));
            }
            finally
            {
                RaceAssembler.DefaultRecords.Clear(key, SpeedClass.Fast);
            }
        }

        private static IEnumerator WaitForScene(string sceneName)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (SceneManager.GetActiveScene().name != sceneName && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(sceneName), $"Timed out waiting for scene '{sceneName}'.");
        }

        private static IEnumerator WaitForActiveComponent<T>() where T : Component
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (FindInActiveScene<T>() == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(FindInActiveScene<T>(), Is.Not.Null, $"Timed out waiting for active {typeof(T).Name}.");
        }

        private static T FindInActiveScene<T>() where T : Component
        {
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (!root.activeInHierarchy) continue;
                T found = root.GetComponentInChildren<T>(false);
                if (found != null) return found;
            }
            return null;
        }
    }
}
#endif
