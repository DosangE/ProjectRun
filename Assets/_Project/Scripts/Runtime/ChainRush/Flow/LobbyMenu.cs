using System;
using System.Collections.Generic;
using System.IO;
using ProtoHarness.ChainRush.Bots;
using ProtoHarness.ChainRush.Audio;
using ProtoHarness.ChainRush.Flow.Lobby;
using ProtoHarness.ChainRush.Flow.Multi;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.ChainRush.Tutorial;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ProtoHarness.ChainRush.Flow
{
    // The lobby: main menu (single race / multi / tutorial / settings), then for a single race the speed class, the track
    // (with that speed's records, user 2026-10-29) and the runner, then RaceLaunch and the race scene. ↑/↓ choose, Enter confirms, ESC goes back (from the main menu,
    // to the title). Locked entries are shown but refuse with a notice. Drawn like ChainRushHud (OnGUI, 1600 x 900).
    // Each page is a LobbyPage (Flow/Lobby/: its rows, what choosing and going back do, how it is drawn); this keeps the
    // page shown and the cursor, reads the keys and the mouse, plays the cues and changes pages and scenes. Moving,
    // choosing, going back and a refusal each play their UiSound cue.
    public sealed class LobbyMenu : MonoBehaviour
    {
        // In the order of the page list built in Awake.
        public enum Page { Main, Settings, Track, Speed, Runner, Keys, Tutorial, Mode, Difficulty, Multi, Room }

        // One track the lobby offers: what the circuit is built from and the scene loaded around it for looks.
        [Serializable]
        public struct TrackChoice
        {
            [SerializeField] private string title;
            [SerializeField] private TrackDefinition definition;
            [Tooltip("Scene loaded additively around the race for looks; empty for none. It must be in the build's scene list.")]
            [SerializeField] private string environmentScene;
            [Tooltip("The track's own road and wall materials; empty keeps the race scene's.")]
            [SerializeField] private TrackLook look;
            // A custom track's (made at runtime from CustomTrackFiles, never saved with the scene).
            [NonSerialized] private bool custom;
            [NonSerialized] private bool verified;
            [NonSerialized] private string problem;

            public string Title => title;
            // Null for a custom track that cannot race (Problem says why).
            public TrackDefinition Definition => definition;
            public string EnvironmentScene => environmentScene;
            public TrackLook Look => look;
            public bool IsCustom => custom;
            // Whether bots may race here: every scene track, and a custom one its author finished as it is (Q1-a).
            public bool BotsAllowed => !custom || verified;
            // Why a custom track cannot race; empty when it can.
            public string Problem => problem ?? "";

            // A custom track from its file: raced with no environment scene and a look from the scene's tracks (D3).
            public static TrackChoice Custom(string title, TrackDefinition definition, TrackLook look, bool verified)
            {
                if (string.IsNullOrEmpty(title)) throw new ArgumentException("A track needs a title.", nameof(title));
                if (definition == null) throw new ArgumentNullException(nameof(definition));
                return new TrackChoice { title = title, definition = definition, environmentScene = "", look = look, custom = true, verified = verified };
            }

            // A custom track file that cannot race, listed locked with the reason (Q3-a).
            public static TrackChoice Broken(string title, string problem)
            {
                if (string.IsNullOrEmpty(title)) throw new ArgumentException("A track needs a title.", nameof(title));
                if (string.IsNullOrEmpty(problem)) throw new ArgumentException("A broken track needs its reason.", nameof(problem));
                return new TrackChoice { title = title, environmentScene = "", custom = true, problem = problem };
            }
        }

        [SerializeField] private TrackChoice[] tracks;
        // The scene's tracks, then the custom tracks read in Awake: what the track page lists and BuildSetup indexes.
        private TrackChoice[] listed;
        [SerializeField] private RunnerProfile[] runners;
        [SerializeField] private Texture2D runnerArtwork;
        [Tooltip("The tracks and runners a race server can name. Without it the lobby runs, but nobody can join a race.")]
        [SerializeField] private RaceCatalog raceCatalog;
        // Set in Awake from DefaultRecords, so a test's store is the one the first RefreshRecords reads.
        private BestRecords records;
        // Set in Awake, not here: GameSettings reads PlayerPrefs when it is made, which Unity refuses in a field initializer.
        private GameSettings settings;
        private LobbyContext context;
        // Indexed by Page.
        private LobbyPage[] pages;
        private TrackPage trackPage;
        private MultiPage multiPage;
        private RoomPage roomPage;
        private LobbyPage page;
        private int cursor;
        private RunnerPreview preview;
        private LobbyView view;
        private string notice = "";
        private bool leaving;
        // The custom track a race was launched on: the race scene still needs it, so OnDestroy leaves it.
        private TrackDefinition launched;

        // Where the track page reads best records from (the player's; a test gives its own).
        public BestRecords Records
        {
            get => records;
            set
            {
                records = value ?? throw new ArgumentNullException(nameof(value));
                if (context == null) return;
                context.Records = records;
                trackPage.RefreshRecords();
            }
        }
        // Where the lobby reads and writes settings (the player's; a test gives its own).
        public GameSettings Settings
        {
            get => settings;
            set
            {
                settings = value ?? throw new ArgumentNullException(nameof(value));
                if (context == null) return;
                context.Settings = settings;
                RestoreRunner();
            }
        }
        // Test-only seam: when set before Awake, new lobbies use this store instead of GameSettings.Player.
        public static GameSettings DefaultSettings { get; set; }

        // Test-only seam: when set before Awake, new lobbies list the custom tracks of this folder instead of
        // CustomTrackFiles.Player.
        public static CustomTrackFiles DefaultCustomTracks { get; set; }

        // Test-only seam: when set before Awake, new lobbies read best records from this store instead of
        // BestRecords.Player (the track page reads them in Awake, before a test could set Records).
        public static BestRecords DefaultRecords { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetDefaultSettings()
        {
            DefaultSettings = null;
            DefaultCustomTracks = null;
            DefaultRecords = null;
        }

        public Page CurrentPage => page.Id;
        public string CurrentHelp => page.Help;
        // The track page's record line for a track: "최고 기록 (빠름)  01:19.2  ·  BETA", or "빠름 기록 없음".
        public string TrackRecordText(int index) => trackPage.RecordText(index);
        // The first track row the track page shows (it scrolls a window of TrackPage.VisibleRows over a long list).
        public int TrackFirstShown => trackPage.FirstShown;
        // The page a race server is joined from (null if the lobby failed to wake).
        public MultiPage Multi => multiPage;
        // The waiting room of the server that was joined (null if the lobby failed to wake).
        public RoomPage Room => roomPage;
        public int Cursor => cursor;
        // The runner the lobby colors follow: where a runner is chosen the highlighted one, elsewhere the last launched one.
        public int SetupRunner => page.Id == Page.Runner || page.Id == Page.Room ? cursor : context.Runner;
        // The highlighted entry's description on the main, track and speed pages; empty on the others.
        public string Description => page.Description(cursor);
        // The runner page's preview (null if the lobby failed to wake).
        public RunnerPreview Preview => preview;
        // The last refusal (a locked entry), shown under the list; empty when there is none.
        public string Notice => notice;

        private void Awake()
        {
            if (settings == null) settings = DefaultSettings ?? GameSettings.Player;
            if (records == null) records = DefaultRecords ?? BestRecords.Player;
            if (tracks == null || tracks.Length == 0)
            {
                Debug.LogError("LobbyMenu: at least one track is required.", this);
                enabled = false;
                return;
            }
            for (int i = 0; i < tracks.Length; i++)
            {
                if (tracks[i].Definition == null || string.IsNullOrEmpty(tracks[i].Title) || tracks[i].EnvironmentScene == null)
                {
                    Debug.LogError($"LobbyMenu: track {i} needs a title and a definition.", this);
                    enabled = false;
                    return;
                }
                // A track without a description still races; the empty panel is the loud part, with this error.
                if (TrackPage.DescriptionOf(tracks[i].Title).Length == 0)
                    Debug.LogError($"LobbyMenu: track {i} ({tracks[i].Title}) has no description in TrackPage.DescriptionOf.", this);
            }
            if (runners == null || runners.Length == 0)
            {
                Debug.LogError("LobbyMenu: at least one runner is required.", this);
                enabled = false;
                return;
            }
            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i] == null || !runners[i].TryValidate(out _))
                {
                    Debug.LogError($"LobbyMenu: runner {i} is missing or invalid.", this);
                    enabled = false;
                    return;
                }
                if (!runners[i].TryValidateLobbyColors(out string error))
                {
                    Debug.LogError(error, this);
                    enabled = false;
                    return;
                }
            }
            var looks = new GameObject[runners.Length];
            for (int i = 0; i < runners.Length; i++) looks[i] = runners[i].Look;
            try
            {
                preview = RunnerPicker.MakePreview(looks);
            }
            catch (ArgumentException e)
            {
                // A look with nothing to draw: the lobby stops, as for any other invalid runner.
                Debug.LogException(e, this);
                enabled = false;
                return;
            }
            listed = ListTracks(DefaultCustomTracks ?? CustomTrackFiles.Player);
            context = new LobbyContext(listed, runners, preview, settings, records);
            RestoreRunner();
            trackPage = new TrackPage(context);
            multiPage = new MultiPage(context, raceCatalog);
            roomPage = new RoomPage(context, raceCatalog);
            pages = new LobbyPage[]
            {
                new MainPage(context), new SettingsPage(context), trackPage,
                new SpeedPage(context), new RunnerPage(context), new KeysPage(context), new TutorialPage(context),
                new SingleModePage(context), new DifficultyPage(context), multiPage, roomPage,
            };
            for (int i = 0; i < pages.Length; i++)
                if (pages[i].Id != (Page)i)
                    throw new InvalidOperationException($"LobbyMenu: page {i} is {pages[i].Id}, not {(Page)i}; keep the list in Page order.");
            page = pages[(int)Page.Main];
        }

        private void RestoreRunner() => context.Runner = LastRunnerIndex(runners, settings, this);

        // The scene's tracks, then each custom track file. A custom track takes its look by name from the scene's tracks'
        // looks (Q4-a, no Resources); a name none of them has makes it a broken entry, logged, not a track in another look.
        private TrackChoice[] ListTracks(CustomTrackFiles files)
        {
            List<CustomTrackFiles.Entry> entries;
            try
            {
                entries = files.List();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Recovered by keeping the scene's tracks and listing the folder itself as a locked row with the reason:
                // a folder the game cannot read does not take the lobby down with it (Codex review 2026-12-10).
                Debug.LogException(e, this);
                var withFolder = new TrackChoice[tracks.Length + 1];
                Array.Copy(tracks, withFolder, tracks.Length);
                withFolder[tracks.Length] = TrackChoice.Broken("커스텀 트랙 폴더", "폴더를 읽지 못했습니다(" + files.Folder + "): " + e.Message);
                return withFolder;
            }
            var all = new TrackChoice[tracks.Length + entries.Count];
            Array.Copy(tracks, all, tracks.Length);
            for (int i = 0; i < entries.Count; i++)
            {
                CustomTrackFiles.Entry entry = entries[i];
                if (entry.Definition == null)
                {
                    all[tracks.Length + i] = TrackChoice.Broken(entry.Title, entry.Problem);
                    continue;
                }
                string preset = entry.Data.LookPreset;
                TrackLook look = null;
                if (preset.Length > 0)
                {
                    for (int t = 0; t < tracks.Length && look == null; t++)
                        if (tracks[t].Look != null && tracks[t].Look.name == preset) look = tracks[t].Look;
                    if (look == null)
                    {
                        string problem = $"모습 프리셋 '{preset}' 을(를) 로비의 트랙들이 쓰지 않습니다. 제작기에서 모습을 다시 고르세요.";
                        Debug.LogError($"LobbyMenu: the custom track {entry.FileName} cannot race: {problem}", this);
                        CustomTrackFiles.Release(entry.Definition);
                        all[tracks.Length + i] = TrackChoice.Broken(entry.Title, problem);
                        continue;
                    }
                }
                all[tracks.Length + i] = TrackChoice.Custom(entry.Title, entry.Definition, look, entry.Verified);
            }
            return all;
        }

        // The index in runners of the stored last runner, or 0 (the first) when none is stored. A stored name that is not
        // among runners is logged against owner and also gives 0. The lobby and the title both start from it.
        internal static int LastRunnerIndex(RunnerProfile[] runners, GameSettings settings, UnityEngine.Object owner)
        {
            string name = settings.LastRunner;
            if (name.Length == 0) return 0;
            for (int i = 0; i < runners.Length; i++)
                if (string.Equals(runners[i].DisplayName, name, StringComparison.Ordinal)) return i;
            Debug.LogError($"{owner.GetType().Name}: the last runner '{name}' is not in the runners; starting from {runners[0].DisplayName}.", owner);
            return 0;
        }

        private void OnValidate()
        {
            if (tracks != null)
                for (int i = 0; i < tracks.Length; i++)
                    if (tracks[i].Definition == null || string.IsNullOrEmpty(tracks[i].Title))
                        Debug.LogError($"LobbyMenu: track {i} needs a title and a definition.", this);
            if (runners != null)
                for (int i = 0; i < runners.Length; i++)
                    if (runners[i] == null) Debug.LogError($"LobbyMenu: runner {i} is missing.", this);
            if (raceCatalog == null) Debug.LogError("LobbyMenu: the race catalog is missing; nobody can join a race.", this);
        }

        private void Update()
        {
            if (!leaving && MultiLaunch.TryTakeReturn(out string why))
            {
                // This frame's keys were pressed at what was there before.
                ShowReturn(why);
                if (MultiLaunch.TryTakeJoinAgain(out RaceAddress server, out string password))
                {
                    multiPage.Fill(server, password);
                    Confirm();
                }
                return;
            }
            if (!leaving && page.Id == Page.Multi && MultiLaunch.Current?.Room != null)
            {
                Open(Page.Room, context.Runner);
                return;
            }
            RunnerProfile racesWith = page.Id == Page.Room ? MultiLaunch.Current?.OwnRunner : null;
            if (racesWith != null) roomPage.RaceBegins(racesWith);
            var mouse = Mouse.current;
            if (mouse != null && !leaving) page.Point(mouse);
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            bool confirm = keyboard.enterKey.wasPressedThisFrame || (!page.TakesText && keyboard.spaceKey.wasPressedThisFrame);
            if (page.HorizontalSelection)
            {
                if (keyboard.leftArrowKey.wasPressedThisFrame) Move(-1);
                else if (keyboard.rightArrowKey.wasPressedThisFrame) Move(1);
                else if (confirm) Confirm();
                else if (keyboard.escapeKey.wasPressedThisFrame) Back();
                return;
            }
            if (keyboard.upArrowKey.wasPressedThisFrame) Move(-1);
            else if (keyboard.downArrowKey.wasPressedThisFrame) Move(1);
            else if (keyboard.leftArrowKey.wasPressedThisFrame) Adjust(-1);
            else if (keyboard.rightArrowKey.wasPressedThisFrame) Adjust(1);
            else if (confirm) Confirm();
            else if (keyboard.escapeKey.wasPressedThisFrame) Back();
        }

        // A connection to a race server is over: the page it was made from, with why unless the player left by choice. A
        // race that was lost comes back to a new lobby; a server that could not be joined finds the page still open, with
        // what the player typed.
        private void ShowReturn(string why)
        {
            if (page.Id != Page.Multi) Open(Page.Multi, MultiPage.AddressRow);
            notice = why;
            if (why.Length > 0) UiSound.Play(UiSound.Cue.Denied);
        }

        // Moves the highlight, wrapping around the list.
        public void Move(int delta)
        {
            int count = page.Count;
            if (count == 0) return;
            int was = cursor;
            cursor = ((cursor + delta) % count + count) % count;
            if (cursor != was) UiSound.Play(UiSound.Cue.Move);
            notice = "";
            page.Highlighted(cursor);
        }

        // Changes the highlighted row on a page that takes ←/→ (settings); nothing elsewhere.
        public void Adjust(int delta)
        {
            if (!enabled || leaving || !page.Adjusts) return;
            notice = "";
            page.Adjust(cursor, delta);
        }

        // Chooses the highlighted entry, or refuses a locked one with the page's notice.
        public void Confirm()
        {
            if (!enabled || leaving) return;
            if (page.Count > 0 && page.IsLocked(cursor))
            {
                notice = page.LockedNoticeAt(cursor);
                UiSound.Play(UiSound.Cue.Denied);
                return;
            }
            notice = "";
            UiSound.Play(UiSound.Cue.Confirm);
            Go(page.Confirm(cursor));
        }

        // One page back; from the main menu, back to the title.
        public void Back()
        {
            if (!enabled || leaving) return;
            notice = "";
            UiSound.Play(UiSound.Cue.Back);
            Go(page.Back());
        }

        // Highlights a row without choosing it, as ↑/↓ would.
        public void Highlight(int row)
        {
            int count = page.Count;
            if (row < 0 || row >= count)
                throw new ArgumentOutOfRangeException(nameof(row), row, $"LobbyMenu: the {page.Id} page has {count} rows.");
            Move(row - cursor);
        }

        // The race the current choices make (track, speed class and runner as last confirmed).
        public RaceSetup BuildSetup() =>
            Compose(listed[context.Track], SpeedPage.ClassAt(context.Speed), runners[context.Runner], context.Mode,
                context.Difficulty, context.Seed, true);

        // The editor's Quick Start: races this lobby's own entry for the track and runner (its title, environment scene
        // and look) without going through the pages, and leaves the lobby's choices and saved runner as they were.
        // Only a track and a runner this lobby lists can race; anything else is refused, not raced as something else.
        public void LaunchDirect(TrackDefinition track, SpeedClass speed, RunnerProfile runner, RaceMode mode,
            BotDifficulty difficulty, int seed, bool keepRecord)
        {
            if (context == null || !enabled) throw new InvalidOperationException("LobbyMenu: the lobby did not wake; see the error above.");
            if (leaving) throw new InvalidOperationException("LobbyMenu: the lobby is already leaving.");
            if (track == null) throw new ArgumentNullException(nameof(track));
            if (runner == null) throw new ArgumentNullException(nameof(runner));
            // A multi race is joined from its page (MultiLaunch) and the tutorial has its own setup (BuildTutorialSetup).
            if (mode != RaceMode.Single && mode != RaceMode.Bots) throw new ArgumentException($"Only a single or bot race can be launched directly, not {mode}.", nameof(mode));
            int trackIndex = -1;
            for (int i = 0; i < tracks.Length; i++)
                if (tracks[i].Definition == track) { trackIndex = i; break; }
            if (trackIndex < 0) throw new ArgumentException($"The lobby does not list the track '{track.name}'.", nameof(track));
            if (Array.IndexOf(runners, runner) < 0) throw new ArgumentException($"The lobby does not list the runner '{runner.name}'.", nameof(runner));
            RaceLaunch.Request(Compose(tracks[trackIndex], speed, runner, mode, difficulty, seed, keepRecord));
            leaving = true;
            SceneManager.LoadScene(RaceLaunch.RaceScene);
        }

        // The race these choices make; a bot race gets its lineup from the seed (BotLineup).
        private RaceSetup Compose(in TrackChoice track, SpeedClass speed, RunnerProfile runner, RaceMode mode,
            BotDifficulty difficulty, int seed, bool keepRecord)
        {
            bool bots = mode == RaceMode.Bots;
            // The track page locks these; reaching here anyway is a bug, not a race on something else.
            if (track.Definition == null) throw new InvalidOperationException($"LobbyMenu: the custom track '{track.Title}' cannot race: {track.Problem}");
            if (bots && !track.BotsAllowed) throw new InvalidOperationException($"LobbyMenu: bots race only on a verified custom track, not '{track.Title}'.");
            var setup = new RaceSetup(track.Definition, track.Title, track.EnvironmentScene, mode, speed, runner, track.Look,
                seed: bots ? seed : 0, difficulty: bots ? difficulty : BotDifficulty.Easy, keepRecord: keepRecord);
            if (!bots) return setup;
            RunnerProfile[] opponents = BotLineup.Pick(runners, setup.Runner, setup.Seed);
            Debug.Log($"ChainRush bot lineup: seed {setup.Seed}", this);
            return setup.WithOpponents(opponents);
        }

        // The tutorial from a stage on: the first runner, with the first track's materials and sky on its round floor.
        public RaceSetup BuildTutorialSetup(int stage) => TutorialCourse.Setup(runners[0], tracks[0].Look, stage);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Unique non-null TrackLooks from the scene's tracks, handed to the in-game maker (Q4-a, no Resources).
        private TrackLook[] CollectLooks()
        {
            var unique = new List<TrackLook>(tracks.Length);
            for (int i = 0; i < tracks.Length; i++)
            {
                TrackLook look = tracks[i].Look;
                if (look != null && !unique.Contains(look)) unique.Add(look);
            }
            return unique.ToArray();
        }
#endif

        private void Go(LobbyPage.Step step)
        {
            switch (step.What)
            {
                case LobbyPage.Step.Kind.Stay:
                    break;
                case LobbyPage.Step.Kind.Open:
                    Open(step.Page, step.Highlight);
                    break;
                case LobbyPage.Step.Kind.Launch:
                    RaceSetup setup = BuildSetup();
                    launched = setup.Track;
                    RaceLaunch.Request(setup);
                    leaving = true;
                    SceneManager.LoadScene(RaceLaunch.RaceScene);
                    // Queue the scene before saving so a preferences error cannot strand the launch request.
                    settings.SetLastRunner(runners[context.Runner].DisplayName);
                    break;
                case LobbyPage.Step.Kind.Tutorial:
                    RaceLaunch.Request(BuildTutorialSetup(step.Highlight));
                    leaving = true;
                    SceneManager.LoadScene(RaceLaunch.RaceScene);
                    break;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                case LobbyPage.Step.Kind.Maker:
                    TrackEditorSession.Enter(CollectLooks(), runners[context.Runner], DefaultCustomTracks ?? CustomTrackFiles.Player);
                    leaving = true;
                    SceneManager.LoadScene(RaceLaunch.RaceScene);
                    break;
#endif
                case LobbyPage.Step.Kind.Title:
                    leaving = true;
                    SceneManager.LoadScene(RaceLaunch.TitleScene);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(step), step.What, "LobbyMenu: unknown step.");
            }
        }

        private void Open(Page next, int highlight)
        {
            page.Closed();
            page = pages[(int)next];
            cursor = highlight;
            page.Opened(cursor);
        }

        private void OnGUI()
        {
            if (view == null) view = new LobbyView(runnerArtwork);
            if (!view.Ready)
            {
                Debug.LogError("LobbyMenu: could not create the font.", this);
                enabled = false;
                return;
            }
            Matrix4x4 previous = GUI.matrix;
            float scale = LobbyView.GuiScale();
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            int shownRunner = SetupRunner;
            view.UpdateRunnerColors(shownRunner, runners[shownRunner]);
            bool back = view.DrawFrame(page, width, height);
            int clicked = page.DrawBody(view, cursor, width, height);
            view.DrawFooter(notice, page.Help, width, height);
            bool enter = page.DrawSide(view, cursor, width, height);
            GUI.matrix = previous;
            // Acted on after drawing: each changes the page the rest of this draw would read.
            if (back) Back();
            else if (enter) Confirm();
            else if (clicked >= 0)
            {
                if (page.ClickChooses) { cursor = clicked; Confirm(); }
                else Highlight(clicked);
            }
        }

        private void OnDestroy()
        {
            view?.Release();
            preview?.Release();
            // The custom tracks made for this lobby (CustomTrackFiles.List), all but the one a race was launched on.
            if (listed == null) return;
            for (int i = tracks.Length; i < listed.Length; i++)
                if (listed[i].Definition != null && listed[i].Definition != launched) CustomTrackFiles.Release(listed[i].Definition);
        }
    }
}
