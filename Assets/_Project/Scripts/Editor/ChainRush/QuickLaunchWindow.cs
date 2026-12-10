using System;
using System.Collections.Generic;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Bots;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Track;
using UnityEditor;
using UnityEngine;

namespace ProtoHarness.Editor.ChainRush
{
    // Starts a race straight from the editor, skipping the title and the lobby's pages (DECISIONS 2026-12-09
    // "Quick Start"). Play mode starts in the lobby scene (EditorRaceLaunch) so its own track and runner lists (title,
    // environment scene, look) decide the race; once the lobby is awake, LobbyMenu.LaunchDirect races the chosen entry.
    // The play mode start scene is put back as it was. Changes no scene, asset or project setting.
    public sealed class QuickLaunchWindow : EditorWindow
    {
        private const string Launcher = "Quick Start";
        // Only the game's own data; test-made definitions and runners live elsewhere.
        private const string DataFolder = "Assets/_Project/Data";

        private static readonly string[] SpeedLabels = { "보통 (Normal)", "빠름 (Fast)", "매우 빠름 (Very Fast)" };
        private static readonly SpeedClass[] Speeds = { SpeedClass.Normal, SpeedClass.Fast, SpeedClass.VeryFast };
        private static readonly string[] ModeLabels = { "싱글 (혼자 달리기)", "봇전 (Bots)" };
        private static readonly RaceMode[] Modes = { RaceMode.Single, RaceMode.Bots };
        private static readonly string[] DifficultyLabels = { "쉬움 (Easy)", "보통 (Normal)", "어려움 (Hard)" };
        private static readonly BotDifficulty[] Difficulties = { BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard };

        [SerializeField] private TrackDefinition track;
        [SerializeField] private RunnerProfile runner;
        [SerializeField] private int speedIndex = 1;
        [SerializeField] private int modeIndex;
        [SerializeField] private int difficultyIndex;
        [SerializeField] private int seed;
        [SerializeField] private bool keepRecord;

        // The request lives in SessionState, not in the window: it survives the domain reload of entering play mode.
        private const string KeyPrefix = "ProtoHarness.QuickStart.";
        private const string TrackKey = KeyPrefix + "Track";
        private const string RunnerKey = KeyPrefix + "Runner";
        private const string SpeedKey = KeyPrefix + "Speed";
        private const string ModeKey = KeyPrefix + "Mode";
        private const string DifficultyKey = KeyPrefix + "Difficulty";
        private const string SeedKey = KeyPrefix + "Seed";
        private const string KeepRecordKey = KeyPrefix + "KeepRecord";

        private readonly List<TrackDefinition> tracks = new List<TrackDefinition>();
        private readonly List<RunnerProfile> runners = new List<RunnerProfile>();
        private string[] trackLabels = Array.Empty<string>();
        private string[] runnerLabels = Array.Empty<string>();

        [MenuItem("ProtoHarness/Chain Rush/Quick Start")]
        public static void Open()
        {
            QuickLaunchWindow window = GetWindow<QuickLaunchWindow>("Quick Start");
            window.minSize = new Vector2(320f, 300f);
            window.Show();
        }

        private void OnEnable() => RefreshLists();

        // After every domain reload, window open or not: the launch must be known when play mode is entered.
        [InitializeOnLoadMethod]
        private static void Register() => EditorRaceLaunch.Register(Launcher, LaunchPending);

        private void OnFocus() => RefreshLists();

        private void RefreshLists()
        {
            Collect(tracks, "t:TrackDefinition");
            Collect(runners, "t:RunnerProfile");
            trackLabels = new string[tracks.Count];
            for (int i = 0; i < tracks.Count; i++) trackLabels[i] = tracks[i].name;
            runnerLabels = new string[runners.Count];
            for (int i = 0; i < runners.Count; i++)
                runnerLabels[i] = string.IsNullOrEmpty(runners[i].DisplayName) ? runners[i].name : runners[i].DisplayName;
            if (track == null && tracks.Count > 0) track = tracks[0];
            if (runner == null && runners.Count > 0) runner = runners[0];
        }

        private static void Collect<T>(List<T> into, string filter) where T : UnityEngine.Object
        {
            into.Clear();
            foreach (string guid in AssetDatabase.FindAssets(filter, new[] { DataFolder }))
            {
                T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) into.Add(asset);
            }
            into.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("타이틀·로비를 건너뛰고 바로 레이스를 시작합니다.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(4f);
            if (tracks.Count == 0 || runners.Count == 0)
            {
                EditorGUILayout.HelpBox($"{DataFolder} 에서 트랙(TrackDefinition) 또는 러너(RunnerProfile) 에셋을 찾지 못했습니다.", MessageType.Error);
                return;
            }

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                track = tracks[Popup("트랙", "달릴 트랙. 제목·장식 씬·Look 은 로비 목록에서 가져옵니다.", tracks.IndexOf(track), trackLabels)];
                runner = runners[Popup("러너", "내가 조종할 러너", runners.IndexOf(runner), runnerLabels)];
                speedIndex = Popup("속도", "속도 등급", speedIndex, SpeedLabels);
                modeIndex = Popup("모드", "싱글 또는 봇전 (멀티·튜토리얼은 여기서 시작하지 않습니다)", modeIndex, ModeLabels);

                bool bots = Modes[modeIndex] == RaceMode.Bots;
                using (new EditorGUI.DisabledScope(!bots))
                {
                    difficultyIndex = Popup("봇 난이도", "봇전 상대의 실력", difficultyIndex, DifficultyLabels);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        seed = EditorGUILayout.IntField(new GUIContent("시드", "봇 상대 구성과 출발 자리를 정하는 수. 같은 수면 같은 구성입니다."), seed);
                        if (GUILayout.Button(new GUIContent("무작위", "로비처럼 시드를 무작위로 뽑습니다"), GUILayout.Width(56f)))
                            seed = UnityEngine.Random.Range(0, int.MaxValue);
                    }
                }
                using (new EditorGUI.DisabledScope(bots))
                {
                    keepRecord = EditorGUILayout.ToggleLeft(
                        new GUIContent("기록·고스트 저장", "켜면 완주 기록이 실제 최고 기록과 고스트를 덮어쓸 수 있습니다. 봇전은 원래 기록하지 않습니다."),
                        keepRecord);
                }

                EditorGUILayout.Space(8f);
                if (GUILayout.Button(new GUIContent("시작 ▶", "로비 씬으로 Play 를 시작한 뒤 바로 레이스로 넘어갑니다"), GUILayout.Height(32f)))
                    Launch();
            }

            if (EditorApplication.isPlaying)
                EditorGUILayout.HelpBox("Play 중입니다. 다시 시작하려면 Play 를 끝내세요.", MessageType.Info);
            else
                EditorGUILayout.HelpBox("열려 있는 씬의 저장하지 않은 변경은 Play 를 시작해도 그대로 남습니다(Play 중 변경은 끝나면 사라집니다).", MessageType.None);
        }

        private static int Popup(string label, string tooltip, int index, string[] options) =>
            EditorGUILayout.Popup(new GUIContent(label, tooltip), Mathf.Clamp(index, 0, options.Length - 1), options);

        private void Launch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetString(TrackKey, AssetDatabase.GetAssetPath(track));
            SessionState.SetString(RunnerKey, AssetDatabase.GetAssetPath(runner));
            SessionState.SetInt(SpeedKey, speedIndex);
            SessionState.SetInt(ModeKey, modeIndex);
            SessionState.SetInt(DifficultyKey, difficultyIndex);
            SessionState.SetInt(SeedKey, seed);
            SessionState.SetBool(KeepRecordKey, keepRecord && Modes[modeIndex] == RaceMode.Single);
            EditorRaceLaunch.Request(Launcher, this);
        }

        // Runs once play mode has entered the lobby (EditorRaceLaunch), with the start scene already put back.
        private static void LaunchPending()
        {
            var track = AssetDatabase.LoadAssetAtPath<TrackDefinition>(SessionState.GetString(TrackKey, ""));
            var runner = AssetDatabase.LoadAssetAtPath<RunnerProfile>(SessionState.GetString(RunnerKey, ""));
            int speed = SessionState.GetInt(SpeedKey, -1), mode = SessionState.GetInt(ModeKey, -1), difficulty = SessionState.GetInt(DifficultyKey, -1);
            if (track == null || runner == null || speed < 0 || speed >= Speeds.Length || mode < 0 || mode >= Modes.Length ||
                difficulty < 0 || difficulty >= Difficulties.Length)
            {
                Debug.LogError("QuickLaunchWindow: the Quick Start request could not be read back (a track or runner asset moved?); nothing was launched.");
                return;
            }
            LobbyMenu menu = EditorRaceLaunch.FindLobby();
            if (menu == null) return;
            menu.LaunchDirect(track, Speeds[speed], runner, Modes[mode], Difficulties[difficulty], SessionState.GetInt(SeedKey, 0),
                SessionState.GetBool(KeepRecordKey, false));
        }
    }
}
