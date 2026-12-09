using System;
using System.Collections.Generic;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Bots;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProtoHarness.Editor.ChainRush
{
    // Starts a race straight from the editor, skipping the title and the lobby's pages (DECISIONS 2026-12-09
    // "Quick Start"). Play mode starts in the lobby scene so its own track and runner lists (title, environment scene,
    // look) decide the race; once the lobby is awake, LobbyMenu.LaunchDirect races the chosen entry. The play mode
    // start scene is put back as it was. Changes no scene, asset or project setting.
    public sealed class QuickLaunchWindow : EditorWindow
    {
        private const string LobbyScenePath = "Assets/_Project/Scenes/ChainRushLobby.unity";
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

        // Survive the domain reload of entering play mode: the launch is made after it.
        [SerializeField] private bool launchPending;
        [SerializeField] private bool startSceneSwapped;
        [SerializeField] private string previousStartScenePath = "";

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

        private void OnEnable()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            RefreshLists();
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        }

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
            var lobby = AssetDatabase.LoadAssetAtPath<SceneAsset>(LobbyScenePath);
            if (lobby == null)
            {
                Debug.LogError($"QuickLaunchWindow: the lobby scene was not found at {LobbyScenePath}.");
                return;
            }
            SceneAsset previous = EditorSceneManager.playModeStartScene;
            previousStartScenePath = previous == null ? "" : AssetDatabase.GetAssetPath(previous);
            EditorSceneManager.playModeStartScene = lobby;
            startSceneSwapped = true;
            launchPending = true;
            EditorApplication.EnterPlaymode();
        }

        private void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            // Whatever happens next, the start scene goes back as soon as play mode is entered or abandoned.
            if (change == PlayModeStateChange.EnteredPlayMode || change == PlayModeStateChange.EnteredEditMode) RestoreStartScene();
            if (change == PlayModeStateChange.EnteredEditMode) launchPending = false;
            if (change != PlayModeStateChange.EnteredPlayMode || !launchPending) return;
            launchPending = false;
            LobbyMenu menu = FindLobby();
            if (menu == null) return;
            menu.LaunchDirect(track, Speeds[speedIndex], runner, Modes[modeIndex], Difficulties[difficultyIndex], seed,
                keepRecord && Modes[modeIndex] == RaceMode.Single);
        }

        private void RestoreStartScene()
        {
            if (!startSceneSwapped) return;
            startSceneSwapped = false;
            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previousStartScenePath)
                ? null
                : AssetDatabase.LoadAssetAtPath<SceneAsset>(previousStartScenePath);
        }

        // The lobby is the scene play mode started in; its menu is looked up once, from that scene's roots.
        private static LobbyMenu FindLobby()
        {
            Scene scene = SceneManager.GetSceneByPath(LobbyScenePath);
            if (!scene.isLoaded)
            {
                Debug.LogError($"QuickLaunchWindow: play mode did not start in {LobbyScenePath}; nothing was launched.");
                return null;
            }
            LobbyMenu found = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (LobbyMenu menu in root.GetComponentsInChildren<LobbyMenu>(true))
                {
                    if (found != null)
                    {
                        Debug.LogError("QuickLaunchWindow: the lobby scene has more than one LobbyMenu; nothing was launched.", menu);
                        return null;
                    }
                    found = menu;
                }
            if (found == null) Debug.LogError("QuickLaunchWindow: the lobby scene has no LobbyMenu; nothing was launched.");
            return found;
        }
    }
}
