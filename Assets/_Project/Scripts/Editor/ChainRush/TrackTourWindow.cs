using System;
using System.Collections.Generic;
using System.Globalization;
using ProtoHarness.ChainRush.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ProtoHarness.Editor.ChainRush
{
    // Read-only SceneView track tour and S-coordinate overlay for inspecting exterior decorations against a track's
    // centerline (docs/PROPOSAL_TRACK_TOUR.md). Never modifies scenes, prefabs or track assets.
    public sealed class TrackTourWindow : EditorWindow
    {
        private readonly struct BuiltInTrack
        {
            public readonly string Label;
            public readonly string AssetPath;
            public readonly string SceneName;

            public BuiltInTrack(string label, string assetPath, string sceneName)
            {
                Label = label;
                AssetPath = assetPath;
                SceneName = sceneName;
            }
        }

        private static readonly BuiltInTrack[] BuiltInTracks =
        {
            new BuiltInTrack("스타디움", "Assets/_Project/Data/Circuit_Stadium.asset", "ChainRushTrackStadium"),
            new BuiltInTrack("서밋", "Assets/_Project/Data/Circuit_SummitDrop.asset", "ChainRushTrackSummitDrop"),
            new BuiltInTrack("핑거", "Assets/_Project/Data/Circuit_FingerLanes.asset", "ChainRushTrackFingerLanes"),
            new BuiltInTrack("스카이웨이", "Assets/_Project/Data/Circuit_Skyway.asset", "ChainRushTrackSkyway"),
            new BuiltInTrack("팜 코스트", "Assets/_Project/Data/Circuit_PalmCoast.asset", "ChainRushTrackPalmCoast"),
        };

        private const double RoadSampleStep = 4d;
        private const double TickInterval = 50d;
        private const float OverlayLift = 0.15f;
        private const float PoleDrawHeight = 14f;

        private TrackDefinition definition;
        private int definitionDirtyCount = -1;
        private Centerline centerline;
        private string validationError;
        private readonly List<Vector3> cachedPoles = new List<Vector3>(32);
        private readonly List<Centerline> cachedShortcuts = new List<Centerline>(4);

        private double currentS;
        private float tourSpeed = 25f;
        private bool reverseTour;
        private bool isTouring;
        private double lastUpdateTime;
        private TrackTourMath.ViewPreset viewPreset = TrackTourMath.ViewPreset.Driver;

        private bool showRoadEdges = true;
        private bool showSTicks = true;
        private bool showPolesAndAnchors = true;
        private bool showShortcuts = true;
        private bool showSelectionCoord = true;

        private GUIStyle labelStyle;
        private GUIStyle noteStyle;
        private Vector2 scrollPosition;

        [MenuItem("ProtoHarness/Chain Rush/트랙 둘러보기 (Track Tour)")]
        public static void Open()
        {
            TrackTourWindow window = GetWindow<TrackTourWindow>("트랙 둘러보기");
            window.minSize = new Vector2(340f, 440f);
            window.Show();
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
            EditorApplication.update += OnEditorUpdate;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChanged;
            Undo.undoRedoPerformed += OnUndoRedo;
            Selection.selectionChanged += Repaint;

            if (definition == null) AutoSelectForActiveScene();
            else RebuildCache();
        }

        private void OnDisable()
        {
            StopTour();
            SceneView.duringSceneGui -= OnSceneGUI;
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorSceneManager.sceneOpened -= OnSceneOpened;
            EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChanged;
            Undo.undoRedoPerformed -= OnUndoRedo;
            Selection.selectionChanged -= Repaint;
        }

        private void OnFocus()
        {
            RefreshIfDefinitionChanged();
        }

        private void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            StopTour();
            if (TrySelectForScene(scene.name))
                Repaint();
        }

        private void OnActiveSceneChanged(Scene previous, Scene current)
        {
            StopTour();
            if (TrySelectForScene(current.name))
                Repaint();
        }

        private void OnUndoRedo()
        {
            StopTour();
            RebuildCache();
            Repaint();
        }

        private void RefreshIfDefinitionChanged()
        {
            if (definition == null) return;
            int dirty = EditorUtility.GetDirtyCount(definition);
            if (dirty != definitionDirtyCount)
            {
                StopTour();
                RebuildCache();
            }
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.EnteredPlayMode)
                StopTour();
        }

        private void AutoSelectForActiveScene()
        {
            if (TrySelectForScene(SceneManager.GetActiveScene().name))
                return;

            SelectAssetAtPath(BuiltInTracks[0].AssetPath);
        }

        private bool TrySelectForScene(string sceneName)
        {
            for (int i = 0; i < BuiltInTracks.Length; i++)
            {
                if (string.Equals(sceneName, BuiltInTracks[i].SceneName, StringComparison.OrdinalIgnoreCase))
                    return SelectAssetAtPath(BuiltInTracks[i].AssetPath);
            }
            return false;
        }

        private bool SelectAssetAtPath(string assetPath)
        {
            TrackDefinition loaded = AssetDatabase.LoadAssetAtPath<TrackDefinition>(assetPath);
            if (loaded == null)
            {
                Debug.LogError($"Track Tour: TrackDefinition 을 찾지 못함 — {assetPath}");
                return false;
            }
            definition = loaded;
            currentS = 0d;
            RebuildCache();
            return true;
        }

        private void RebuildCache()
        {
            centerline = null;
            validationError = null;
            cachedPoles.Clear();
            cachedShortcuts.Clear();
            definitionDirtyCount = definition != null ? EditorUtility.GetDirtyCount(definition) : -1;

            if (definition == null)
            {
                SceneView.RepaintAll();
                return;
            }

            if (!definition.TryValidate(out string error))
            {
                validationError = error;
                SceneView.RepaintAll();
                return;
            }

            centerline = definition.BuildCenterline(Vector3.zero, 0f);
            centerline.GetPoles(cachedPoles);

            IReadOnlyList<TrackDefinition.Shortcut> shortcuts = definition.Shortcuts;
            for (int i = 0; i < shortcuts.Count; i++)
                cachedShortcuts.Add(TrackDefinition.ShortcutLine(centerline, shortcuts[i]));

            currentS = TrackTourMath.WrapS(currentS, definition.LapLength, !definition.IsOpenCourse);
            SceneView.RepaintAll();
        }

        private void OnGUI()
        {
            RefreshIfDefinitionChanged();

            using (var scroll = new EditorGUILayout.ScrollViewScope(scrollPosition))
            {
                scrollPosition = scroll.scrollPosition;
                DrawTrackSelector();
                DrawSceneMismatchWarning();
                EditorGUILayout.Space(6f);

                if (definition == null)
                {
                    EditorGUILayout.HelpBox("위에서 내장 트랙을 고르거나 TrackDefinition 에셋을 지정하세요.", MessageType.Info);
                    return;
                }

                if (!string.IsNullOrEmpty(validationError))
                {
                    EditorGUILayout.HelpBox($"TrackDefinition 검증 실패: {validationError}", MessageType.Error);
                    return;
                }

                if (centerline == null) RebuildCache();
                if (centerline == null) return;

                DrawTourControls();
                EditorGUILayout.Space(6f);
                DrawOverlayToggles();
                EditorGUILayout.Space(6f);
                DrawReadout();
            }
        }

        private void DrawTrackSelector()
        {
            EditorGUILayout.LabelField("트랙 선택", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            TrackDefinition next = (TrackDefinition)EditorGUILayout.ObjectField(
                new GUIContent("트랙 정의", "둘러볼 TrackDefinition 에셋 (읽기 전용, 에셋을 수정하지 않습니다)"),
                definition,
                typeof(TrackDefinition),
                false);
            if (EditorGUI.EndChangeCheck())
            {
                StopTour();
                definition = next;
                currentS = 0d;
                RebuildCache();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                for (int i = 0; i < BuiltInTracks.Length; i++)
                {
                    if (GUILayout.Button(BuiltInTracks[i].Label))
                    {
                        StopTour();
                        if (SelectAssetAtPath(BuiltInTracks[i].AssetPath))
                            SnapCameraToCurrentS();
                    }
                }
            }
        }

        private void DrawSceneMismatchWarning()
        {
            if (definition == null) return;
            string activeScene = SceneManager.GetActiveScene().name;
            string selectedPath = AssetDatabase.GetAssetPath(definition);
            for (int i = 0; i < BuiltInTracks.Length; i++)
            {
                if (!string.Equals(activeScene, BuiltInTracks[i].SceneName, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(selectedPath, BuiltInTracks[i].AssetPath, StringComparison.OrdinalIgnoreCase))
                {
                    EditorGUILayout.HelpBox(
                        $"현재 열린 씬({activeScene})과 선택한 트랙({definition.name})이 다릅니다. 좌표 복사가 다른 트랙 기준으로 계산됩니다.",
                        MessageType.Warning);
                }
                return;
            }
        }

        private void DrawTourControls()
        {
            EditorGUILayout.LabelField("투어 카메라", EditorStyles.boldLabel);
            double lap = definition.LapLength;

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                float sliderValue = EditorGUILayout.Slider(
                    new GUIContent("위치 S (m)", "출발선부터 트랙 중심선을 따라 잰 거리(m)"),
                    (float)currentS,
                    0f,
                    (float)lap);
                if (EditorGUI.EndChangeCheck())
                {
                    StopTour();
                    SetSAndSnap(sliderValue);
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("이전 조각", "이전 직선/코너 조각의 시작 지점으로 이동")))
                {
                    StopTour();
                    SetSAndSnap(TrackTourMath.AdjacentSegmentS(definition, currentS, -1));
                }
                if (GUILayout.Button(new GUIContent("다음 조각", "다음 직선/코너 조각의 시작 지점으로 이동")))
                {
                    StopTour();
                    SetSAndSnap(TrackTourMath.AdjacentSegmentS(definition, currentS, 1));
                }

                EditorGUI.BeginChangeCheck();
                double typed = EditorGUILayout.DoubleField(currentS, GUILayout.Width(80f));
                if (EditorGUI.EndChangeCheck() && double.IsFinite(typed))
                {
                    StopTour();
                    SetSAndSnap(typed);
                }
            }

            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginDisabledGroup(EditorApplication.isPlayingOrWillChangePlaymode);
                if (GUILayout.Button(
                    new GUIContent(
                        isTouring ? "자동 순회 일시정지" : "자동 순회 재생",
                        "트랙을 따라 SceneView 카메라를 자동 이동합니다. SceneView 를 마우스로 조작하면 자동으로 멈춥니다."),
                    GUILayout.Height(24f)))
                {
                    if (isTouring) StopTour();
                    else StartTour();
                }
                EditorGUI.EndDisabledGroup();

                if (GUILayout.Button(new GUIContent("카메라 맞추기", "현재 S 위치와 선택한 시점으로 SceneView 카메라를 즉시 이동"), GUILayout.Height(24f)))
                {
                    SnapCameraToCurrentS();
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                tourSpeed = EditorGUILayout.Slider(new GUIContent("순회 속도 (m/s)", "자동 순회 이동 속도"), tourSpeed, 5f, 80f);
                reverseTour = GUILayout.Toggle(reverseTour, new GUIContent("역주행", "켜면 S가 줄어드는 반대 방향으로 순회합니다"), "Button", GUILayout.Width(54f));
            }
            if (reverseTour)
                DrawToggleNote("역주행 켜짐: S가 줄어드는 반대 방향으로 순회합니다.");

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawPresetButton("레이서 시점", "실제 주행 카메라(FollowCamera)와 같은 높이와 거리", TrackTourMath.ViewPreset.Driver);
                DrawPresetButton("조감도", "도로 전체와 주변 장식 배치를 위에서 내려다봄", TrackTourMath.ViewPreset.BirdsEye);
                DrawPresetButton("왼쪽 측면", "도로 왼쪽 바깥에서 우측 장식·벽면을 직각으로 확인", TrackTourMath.ViewPreset.SideLeft);
                DrawPresetButton("오른쪽 측면", "도로 오른쪽 바깥에서 좌측 장식·벽면을 직각으로 확인", TrackTourMath.ViewPreset.SideRight);
            }
        }

        private void DrawPresetButton(string label, string tooltip, TrackTourMath.ViewPreset preset)
        {
            bool active = viewPreset == preset;
            bool clicked = GUILayout.Toggle(active, new GUIContent(label, tooltip), "Button");
            if (clicked && !active)
            {
                viewPreset = preset;
                SnapCameraToCurrentS();
            }
        }

        private void DrawOverlayToggles()
        {
            EditorGUILayout.LabelField("SceneView 오버레이 (켜면 해설 표시)", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();

            showRoadEdges = DrawExplainedToggle(
                showRoadEdges,
                "도로 경계선",
                "하늘색: 도로 좌·우 경계 / 흰색: 중심선 / 빨간색: 틈(점프·그래플 구간)");
            showSTicks = DrawExplainedToggle(
                showSTicks,
                "50m S 눈금",
                "노란 횡단선과 S=거리(m) 라벨을 50m 간격으로 표시합니다.");
            showPolesAndAnchors = DrawExplainedToggle(
                showPolesAndAnchors,
                "봉 · 앵커",
                "초록 기둥·원: 코너/추가 스윙 봉 / 주황 점선·구: 공중 그래플 앵커");
            showShortcuts = DrawExplainedToggle(
                showShortcuts,
                "지름길",
                "보라색 선: 본선에서 분기되는 지름길 좌·우 경계선");
            showSelectionCoord = DrawExplainedToggle(
                showSelectionCoord,
                "선택 오브젝트 좌표 (S, D, H)",
                "선택한 장식 오브젝트와 중심선을 노란 점선으로 잇고 (S, 옆 거리 D, 높이 H, 조각 번호)를 표시합니다.");

            if (EditorGUI.EndChangeCheck())
                SceneView.RepaintAll();
        }

        private bool DrawExplainedToggle(bool value, string label, string explanation)
        {
            bool next = EditorGUILayout.ToggleLeft(new GUIContent(label, explanation), value);
            if (next)
                DrawToggleNote(explanation);
            return next;
        }

        private void DrawToggleNote(string text)
        {
            EnsureNoteStyle();
            EditorGUILayout.LabelField("  ↳ " + text, noteStyle);
        }

        private void DrawReadout()
        {
            EditorGUILayout.LabelField("좌표 정보", EditorStyles.boldLabel);
            TrackFrame frame = centerline.FrameAt(currentS);
            int segIndex = TrackTourMath.SegmentIndexAt(definition, currentS);
            float halfWidth = definition.HalfWidthAt(currentS);
            EditorGUILayout.LabelField(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "현재 위치: S={0:F1}m / {1:F1}m  조각 #{2}  반폭 {3:F1}m  경사 {4:+0.00;-0.00;0.00}",
                    currentS,
                    definition.LapLength,
                    segIndex,
                    halfWidth,
                    frame.Grade));

            GameObject selected = Selection.activeGameObject;
            if (selected == null)
            {
                EditorGUILayout.LabelField("선택 오브젝트: (없음 — Hierarchy/SceneView 에서 장식을 고르면 좌표가 표시됩니다)", EditorStyles.miniLabel);
                return;
            }

            centerline.Locate(selected.transform.position, out TrackCoord coord, out TrackFrame selFrame, out int branch);
            int selSeg = TrackTourMath.SegmentIndexAt(definition, coord.S);
            EditorGUILayout.LabelField($"선택 오브젝트: {selected.name}");
            EditorGUILayout.SelectableLabel(TrackTourMath.FormatCoord(coord, selSeg, branch), EditorStyles.textField, GUILayout.Height(18f));

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("좌표 복사 (S, D, H)", "장식 빌더 코드에 참고할 수 있는 (s, offset, height) 형식으로 복사")))
                {
                    EditorGUIUtility.systemCopyBuffer = TrackTourMath.FormatCopySnippet(coord, branch);
                }
                if (GUILayout.Button(new GUIContent("선택 위치로 이동", "선택한 오브젝트 위치(지름길 포함)로 투어 카메라 이동")))
                {
                    StopTour();
                    currentS = TrackTourMath.WrapS(coord.S, definition.LapLength, !definition.IsOpenCourse);
                    float selHalfWidth = branch >= 0 && branch < definition.Shortcuts.Count
                        ? definition.Shortcuts[branch].HalfWidth
                        : definition.HalfWidthAt(currentS);
                    SnapCameraToFrame(selFrame, selHalfWidth);
                    Repaint();
                }
            }
        }

        private void StartTour()
        {
            if (centerline == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            isTouring = true;
            lastUpdateTime = EditorApplication.timeSinceStartup;
            SnapCameraToCurrentS();
        }

        private void StopTour()
        {
            if (!isTouring) return;
            isTouring = false;
            Repaint();
        }

        private void SetSAndSnap(double s)
        {
            if (definition == null || centerline == null) return;
            currentS = TrackTourMath.WrapS(s, definition.LapLength, !definition.IsOpenCourse);
            SnapCameraToCurrentS();
            Repaint();
        }

        private void OnEditorUpdate()
        {
            if (!isTouring) return;
            RefreshIfDefinitionChanged();
            if (!isTouring || definition == null || centerline == null || !string.IsNullOrEmpty(validationError) || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                StopTour();
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            double dt = now - lastUpdateTime;
            lastUpdateTime = now;
            if (dt <= 0d || dt > 0.25d) return;

            double delta = tourSpeed * dt * (reverseTour ? -1d : 1d);
            double nextS = currentS + delta;
            if (definition.IsOpenCourse && (nextS <= 0d || nextS >= definition.LapLength))
            {
                currentS = TrackTourMath.WrapS(nextS, definition.LapLength, false);
                SnapCameraToCurrentS();
                StopTour();
                return;
            }

            currentS = TrackTourMath.WrapS(nextS, definition.LapLength, !definition.IsOpenCourse);
            SnapCameraToCurrentS();
            Repaint();
        }

        private void SnapCameraToCurrentS()
        {
            if (definition == null || centerline == null || !string.IsNullOrEmpty(validationError)) return;
            SnapCameraToFrame(centerline.FrameAt(currentS), definition.HalfWidthAt(currentS));
        }

        private void SnapCameraToFrame(TrackFrame frame, float halfWidth)
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null && SceneView.sceneViews.Count > 0)
                view = SceneView.sceneViews[0] as SceneView;
            if (view == null) return;

            TrackTourMath.CameraPose pose = TrackTourMath.CameraPoseFromFrame(frame, viewPreset, halfWidth);

            float fovDeg = view.camera != null ? view.camera.fieldOfView : 60f;
            float sinHalfFov = Mathf.Sin(fovDeg * 0.5f * Mathf.Deg2Rad);
            float size = Mathf.Max(1f, pose.Distance * sinHalfFov);

            if (view.in2DMode) view.in2DMode = false;
            view.orthographic = false;
            view.pivot = pose.Pivot;
            view.rotation = pose.Rotation;
            view.size = size;
            view.Repaint();
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            RefreshIfDefinitionChanged();
            if (definition == null || centerline == null || !string.IsNullOrEmpty(validationError)) return;

            Event e = Event.current;
            if (isTouring && e != null && IsUserCameraInput(e))
                StopTour();

            if (e != null && e.type != EventType.Repaint) return;

            CompareFunction prevZTest = Handles.zTest;
            Color prevColor = Handles.color;
            Handles.zTest = CompareFunction.LessEqual;
            try
            {
                if (showRoadEdges) DrawRoadEdges();
                if (showSTicks) DrawSTicks();
                if (showPolesAndAnchors) DrawPolesAndAnchors();
                if (showShortcuts) DrawShortcuts();
                DrawCurrentMarker();
                if (showSelectionCoord) DrawSelectedObjectCoord();
            }
            finally
            {
                Handles.zTest = prevZTest;
                Handles.color = prevColor;
            }
        }

        private static bool IsUserCameraInput(Event e)
        {
            if (e.type == EventType.ScrollWheel) return true;
            if (e.type == EventType.MouseDown && (e.button == 1 || e.button == 2 || e.alt)) return true;
            return false;
        }

        private void DrawRoadEdges()
        {
            IReadOnlyList<TrackDefinition.Segment> segments = definition.Segments;
            double segStart = 0d;
            for (int i = 0; i < segments.Count; i++)
            {
                TrackDefinition.Segment seg = segments[i];
                double segEnd = segStart + seg.Length;
                int steps = Mathf.Max(1, Mathf.CeilToInt((float)(seg.Length / RoadSampleStep)));
                Color edgeColor = seg.IsGap ? new Color(1f, 0.35f, 0.35f, 0.9f) : new Color(0.25f, 0.9f, 1f, 0.85f);
                Color centerColor = seg.IsGap ? new Color(1f, 0.35f, 0.35f, 0.5f) : new Color(1f, 1f, 1f, 0.45f);

                Vector3 prevLeft = Vector3.zero;
                Vector3 prevRight = Vector3.zero;
                Vector3 prevCenter = Vector3.zero;

                for (int k = 0; k <= steps; k++)
                {
                    double s = segStart + (seg.Length * k) / steps;
                    TrackFrame frame = centerline.FrameAt(s);
                    float hw = definition.HalfWidthAt(s);
                    Vector3 lift = Vector3.up * OverlayLift;
                    Vector3 center = frame.Position + lift;
                    Vector3 left = center - frame.Right * hw;
                    Vector3 right = center + frame.Right * hw;

                    if (k > 0)
                    {
                        Handles.color = edgeColor;
                        Handles.DrawLine(prevLeft, left);
                        Handles.DrawLine(prevRight, right);
                        Handles.color = centerColor;
                        Handles.DrawLine(prevCenter, center);
                    }

                    prevLeft = left;
                    prevRight = right;
                    prevCenter = center;
                }

                segStart = segEnd;
            }
        }

        private void DrawSTicks()
        {
            EnsureLabelStyle();
            double lap = definition.LapLength;
            Handles.color = new Color(1f, 0.92f, 0.3f, 0.85f);
            for (double s = 0d; s < lap; s += TickInterval)
            {
                TrackFrame frame = centerline.FrameAt(s);
                float hw = definition.HalfWidthAt(s);
                Vector3 lift = Vector3.up * (OverlayLift + 0.05f);
                Vector3 left = frame.Position + lift - frame.Right * hw;
                Vector3 right = frame.Position + lift + frame.Right * hw;
                Handles.DrawLine(left, right);
                Handles.Label(right + frame.Right * 1.5f + Vector3.up * 0.5f, $"S={s:F0}", labelStyle);
            }
        }

        private void DrawPolesAndAnchors()
        {
            Handles.color = new Color(0.3f, 1f, 0.45f, 0.9f);
            for (int i = 0; i < cachedPoles.Count; i++)
            {
                Vector3 p = cachedPoles[i];
                Handles.DrawLine(p, p + Vector3.up * PoleDrawHeight);
                Handles.DrawWireDisc(p + Vector3.up * 0.2f, Vector3.up, 1.2f);
            }

            IReadOnlyList<TrackDefinition.Anchor> anchors = definition.Anchors;
            Handles.color = new Color(1f, 0.75f, 0.15f, 0.95f);
            for (int i = 0; i < anchors.Count; i++)
            {
                TrackDefinition.Anchor anchor = anchors[i];
                TrackFrame frame = centerline.FrameAt(anchor.S);
                Vector3 basePos = frame.TransformPoint(new Vector3(anchor.Offset, 0f, 0f));
                Vector3 anchorPos = basePos + Vector3.up * anchor.Height;
                Handles.DrawDottedLine(basePos, anchorPos, 3f);
                Handles.SphereHandleCap(0, anchorPos, Quaternion.identity, 1.4f, EventType.Repaint);
            }
        }

        private void DrawShortcuts()
        {
            IReadOnlyList<TrackDefinition.Shortcut> shortcuts = definition.Shortcuts;
            Handles.color = new Color(0.95f, 0.45f, 1f, 0.85f);
            for (int i = 0; i < cachedShortcuts.Count && i < shortcuts.Count; i++)
            {
                Centerline branch = cachedShortcuts[i];
                float hw = shortcuts[i].HalfWidth;
                double len = branch.EndS;
                int steps = Mathf.Max(2, Mathf.CeilToInt((float)(len / RoadSampleStep)));
                Vector3 prevL = Vector3.zero;
                Vector3 prevR = Vector3.zero;
                for (int k = 0; k <= steps; k++)
                {
                    double s = (len * k) / steps;
                    TrackFrame f = branch.FrameAt(s);
                    Vector3 lift = Vector3.up * (OverlayLift + 0.1f);
                    Vector3 l = f.Position + lift - f.Right * hw;
                    Vector3 r = f.Position + lift + f.Right * hw;
                    if (k > 0)
                    {
                        Handles.DrawLine(prevL, l);
                        Handles.DrawLine(prevR, r);
                    }
                    prevL = l;
                    prevR = r;
                }
            }
        }

        private void DrawCurrentMarker()
        {
            TrackFrame frame = centerline.FrameAt(currentS);
            Vector3 pos = frame.Position + Vector3.up * (OverlayLift + 0.25f);
            Handles.color = new Color(1f, 0.3f, 0.1f, 1f);
            Handles.DrawLine(pos, pos + frame.Forward * 6f);
            Handles.DrawWireDisc(pos, Vector3.up, 2f);
        }

        private void DrawSelectedObjectCoord()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null) return;

            EnsureLabelStyle();
            Vector3 pos = selected.transform.position;
            centerline.Locate(pos, out TrackCoord coord, out TrackFrame frame, out int branch);
            int segIndex = TrackTourMath.SegmentIndexAt(definition, coord.S);

            Handles.color = new Color(1f, 0.95f, 0.2f, 0.95f);
            Handles.DrawDottedLine(frame.Position, pos, 4f);
            Handles.Label(pos + Vector3.up * 1.5f, TrackTourMath.FormatCoord(coord, segIndex, branch), labelStyle);
        }

        private void EnsureLabelStyle()
        {
            if (labelStyle != null) return;
            labelStyle = new GUIStyle(EditorStyles.boldLabel);
            labelStyle.normal.textColor = new Color(1f, 0.96f, 0.7f, 1f);
        }

        private void EnsureNoteStyle()
        {
            if (noteStyle != null) return;
            noteStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel);
            noteStyle.normal.textColor = new Color(0.75f, 0.85f, 0.95f, 1f);
        }
    }
}
