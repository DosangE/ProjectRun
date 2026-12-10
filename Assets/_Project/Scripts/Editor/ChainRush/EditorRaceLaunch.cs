using System;
using System.Collections.Generic;
using ProtoHarness.ChainRush.Flow;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProtoHarness.Editor.ChainRush
{
    // Enters play mode in the lobby scene and, once it is entered, hands over to the editor tool that asked (Quick Start,
    // the Circuit Maker's test drive), then puts the play mode start scene back as it was (moved out of QuickLaunchWindow,
    // docs/PROPOSAL_CIRCUIT_MAKER.md Q4). The swap and the request live in SessionState, not in a window: they survive the
    // domain reload of entering play mode and outlive the window, so closing it never strands the start scene on the
    // lobby. Each tool registers its launch under a name from an [InitializeOnLoadMethod] and keeps its own request data.
    public static class EditorRaceLaunch
    {
        public const string LobbyScenePath = "Assets/_Project/Scenes/ChainRushLobby.unity";

        private const string KeyPrefix = "ProtoHarness.EditorRaceLaunch.";
        private const string SwappedKey = KeyPrefix + "Swapped";
        private const string PreviousKey = KeyPrefix + "PreviousStartScene";
        private const string PendingKey = KeyPrefix + "Pending";
        private const string LauncherKey = KeyPrefix + "Launcher";
        // How long a requested play mode may take to start leaving edit mode before the request counts as refused.
        private const double EnterTimeout = 3d;

        private static readonly Dictionary<string, Action> Launchers = new Dictionary<string, Action>();
        private static double requestedAt;
        private static bool leavingEditMode;

        // After every domain reload. Outside play mode a swap still standing means play mode never came (a compile error
        // refused it, then the fix reloaded the domain): undo it and drop the request, loudly.
        [InitializeOnLoadMethod]
        private static void Initialize()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            if (!EditorApplication.isPlayingOrWillChangePlaymode && (SessionState.GetBool(SwappedKey, false) || SessionState.GetBool(PendingKey, false)))
                Abandon("play mode did not start after the last request");
        }

        // `launch` runs once play mode has entered the lobby scene, with the start scene already put back.
        public static void Register(string launcher, Action launch)
        {
            if (string.IsNullOrEmpty(launcher)) throw new ArgumentException("A launcher needs a name.", nameof(launcher));
            Launchers[launcher] = launch ?? throw new ArgumentNullException(nameof(launch));
        }

        // Starts play mode in the lobby for `launcher`; false (said why) when play mode is on or the lobby is missing.
        public static bool Request(string launcher, UnityEngine.Object context)
        {
            if (!Launchers.ContainsKey(launcher)) throw new ArgumentException($"EditorRaceLaunch: no launcher named '{launcher}' is registered.", nameof(launcher));
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("EditorRaceLaunch: play mode is already on; stop it first.", context);
                return false;
            }
            // A swap left from a request that never started must not become the "previous" start scene.
            if (SessionState.GetBool(SwappedKey, false) || SessionState.GetBool(PendingKey, false))
                Abandon("an earlier request never reached play mode");
            var lobby = AssetDatabase.LoadAssetAtPath<SceneAsset>(LobbyScenePath);
            if (lobby == null)
            {
                Debug.LogError($"EditorRaceLaunch: the lobby scene was not found at {LobbyScenePath}.", context);
                return false;
            }
            SceneAsset previous = EditorSceneManager.playModeStartScene;
            SessionState.SetString(PreviousKey, previous == null ? "" : AssetDatabase.GetAssetPath(previous));
            SessionState.SetString(LauncherKey, launcher);
            EditorSceneManager.playModeStartScene = lobby;
            SessionState.SetBool(SwappedKey, true);
            SessionState.SetBool(PendingKey, true);
            leavingEditMode = false;
            requestedAt = EditorApplication.timeSinceStartup;
            EditorApplication.update -= WatchForRefusal;
            EditorApplication.update += WatchForRefusal;
            EditorApplication.EnterPlaymode();
            return true;
        }

        // The lobby is the scene play mode started in; its menu is looked up once, from that scene's roots.
        public static LobbyMenu FindLobby()
        {
            Scene scene = SceneManager.GetSceneByPath(LobbyScenePath);
            if (!scene.isLoaded)
            {
                Debug.LogError($"EditorRaceLaunch: play mode did not start in {LobbyScenePath}; nothing was launched.");
                return null;
            }
            LobbyMenu found = null;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (LobbyMenu menu in root.GetComponentsInChildren<LobbyMenu>(true))
                {
                    if (found != null)
                    {
                        Debug.LogError("EditorRaceLaunch: the lobby scene has more than one LobbyMenu; nothing was launched.", menu);
                        return null;
                    }
                    found = menu;
                }
            if (found == null) Debug.LogError("EditorRaceLaunch: the lobby scene has no LobbyMenu; nothing was launched.");
            return found;
        }

        // Play mode that does not even start leaving edit mode was refused (no state change event comes then).
        private static void WatchForRefusal()
        {
            if (leavingEditMode || !SessionState.GetBool(PendingKey, false))
            {
                EditorApplication.update -= WatchForRefusal;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup - requestedAt < EnterTimeout) return;
            EditorApplication.update -= WatchForRefusal;
            Abandon($"play mode did not start within {EnterTimeout:0} s (see the Console for why)");
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) leavingEditMode = true;
            // Whatever happens next, the start scene goes back as soon as play mode is entered or abandoned.
            if (change == PlayModeStateChange.EnteredEditMode)
            {
                RestoreStartScene();
                if (SessionState.GetBool(PendingKey, false))
                {
                    SessionState.EraseBool(PendingKey);
                    Debug.LogError($"EditorRaceLaunch: play mode ended before the {SessionState.GetString(LauncherKey, "?")} race was launched; nothing was launched.");
                }
                return;
            }
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            RestoreStartScene();
            if (!SessionState.GetBool(PendingKey, false)) return;
            SessionState.EraseBool(PendingKey);
            string launcher = SessionState.GetString(LauncherKey, "");
            if (!Launchers.TryGetValue(launcher, out Action launch))
            {
                Debug.LogError($"EditorRaceLaunch: no launcher named '{launcher}' is registered after the reload; nothing was launched.");
                return;
            }
            launch();
        }

        // Undoes the swap and drops the request, saying why.
        private static void Abandon(string why)
        {
            RestoreStartScene();
            SessionState.EraseBool(PendingKey);
            Debug.LogWarning($"EditorRaceLaunch: {why}; the play mode start scene was put back and nothing was launched.");
        }

        // Puts back the start scene only while it is still the lobby this set: a start scene another tool chose since
        // is left alone.
        private static void RestoreStartScene()
        {
            if (!SessionState.GetBool(SwappedKey, false)) return;
            SessionState.EraseBool(SwappedKey);
            string previousPath = SessionState.GetString(PreviousKey, "");
            SessionState.EraseString(PreviousKey);
            SceneAsset current = EditorSceneManager.playModeStartScene;
            if (current == null || AssetDatabase.GetAssetPath(current) != LobbyScenePath)
            {
                Debug.Log($"EditorRaceLaunch: the play mode start scene was changed to '{(current == null ? "(none)" : AssetDatabase.GetAssetPath(current))}' since it was set; left as it is.");
                return;
            }
            if (string.IsNullOrEmpty(previousPath))
            {
                EditorSceneManager.playModeStartScene = null;
                return;
            }
            var previous = AssetDatabase.LoadAssetAtPath<SceneAsset>(previousPath);
            if (previous == null)
                Debug.LogError($"EditorRaceLaunch: the previous play mode start scene '{previousPath}' is gone; the start scene is cleared instead.");
            EditorSceneManager.playModeStartScene = previous;
        }
    }
}
