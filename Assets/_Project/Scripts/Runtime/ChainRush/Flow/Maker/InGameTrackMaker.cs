using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ProtoHarness.ChainRush.Audio;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.ChainRush.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ProtoHarness.ChainRush.Flow.Maker
{
    // In-game IMGUI circuit maker (circuit maker 2-B, docs/PROPOSAL_CIRCUIT_MAKER_2B.md).
    // Attached at runtime by RaceAssembler.Awake when ChainRushCircuit is opened via TrackEditorSession.
    public sealed class InGameTrackMaker : MonoBehaviour
    {
        private enum Tab { Files, Settings, Segments, Elements }

        private const float RefWidth = 1600f;
        private const float RefHeight = 900f;
        private const float TopBarHeight = 56f;
        private const float LeftPanelWidth = 440f;
        private const float RightPanelWidth = 350f;

        private Camera viewCamera;
        private TrackEditorCamera freeCamera;
        private TrackEditorPreview preview;
        private TrackLook[] looks = Array.Empty<TrackLook>();
        private CustomTrackFiles store;
        private TrackData draft;
        private string idInput = "custom_track";
        private bool idDirty;
        private string titleInput = "My Track";
        private string loadedOrSavedFileName = "";
        private string pendingOverwriteId = "";
        private string pendingDeleteFile = "";
        private Tab activeTab = Tab.Segments;
        private bool panelOpen = true;
        private int selectedSegment;
        private bool shiftElements = true;
        private float closureRadius = TrackClosureSolver.DefaultRadius;
        private List<TrackDefinition.Segment> closurePreview;
        private readonly List<string> closureWarnings = new List<string>(4);
        private SpeedClass testSpeed = SpeedClass.Fast;
        private readonly List<Vector2> polyCorners = new List<Vector2>(8);
        private readonly List<float> polyRadii = new List<float>(8);

        private bool isLaunchReady;
        private string reportText = "";
        private string statusMessage = "";
        private bool statusIsError;
        private bool dirty = true;
        private bool leaving;

        private List<CustomTrackFiles.Entry> savedEntries = new List<CustomTrackFiles.Entry>();
        private Vector2 leftScroll;
        private Vector2 listScroll;
        private Vector2 reportScroll;

        private Font font;
        private GUIStyle titleStyle;
        private GUIStyle headerStyle;
        private GUIStyle bodyStyle;
        private GUIStyle smallStyle;
        private GUIStyle errorStyle;
        private GUIStyle okStyle;
        private GUIStyle btnStyle;
        private GUIStyle fieldStyle;
        private bool stylesReady;

        private Rect topBarRect;
        private Rect leftPanelRect;
        private Rect rightPanelRect;

        public TrackData Draft => draft;
        public bool IsLaunchReady => isLaunchReady;
        public string StatusMessage => statusMessage;
        public bool HasFullScenery => preview != null && preview.HasFullScenery;
        public int SelectedSegment => selectedSegment;

        public void Initialize(Camera camera, Material roadMaterial, Material railMaterial, Material lightMaterial,
            TrackData initialDraft, TrackLook[] availableLooks, CustomTrackFiles customTracks, string initialNotice)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (roadMaterial == null) throw new ArgumentNullException(nameof(roadMaterial));
            if (railMaterial == null) throw new ArgumentNullException(nameof(railMaterial));
            if (lightMaterial == null) throw new ArgumentNullException(nameof(lightMaterial));
            store = customTracks ?? throw new ArgumentNullException(nameof(customTracks));
            viewCamera = camera;
            looks = availableLooks ?? Array.Empty<TrackLook>();

            ResetPolygon();
            freeCamera = new TrackEditorCamera(viewCamera);
            preview = new TrackEditorPreview(transform, viewCamera, roadMaterial, railMaterial, lightMaterial);

            draft = initialDraft ?? TrackEditorOps.CreateDefaultOval("custom_track", "My Track");
            SyncHeaderInputs();
            TrackEditorSession.SetDraft(draft);
            RefreshSavedList();
            RebuildNow();
            freeCamera.SetIsometric(preview.TrackBounds.center, preview.TrackBounds.extents.magnitude);

            if (!string.IsNullOrEmpty(initialNotice))
            {
                statusMessage = initialNotice;
                statusIsError = false;
            }
        }

        private void Update()
        {
            if (leaving || freeCamera == null || preview == null) return;
            if (dirty) RebuildNow();

            bool pointerOverUi = IsPointerOverUi();
            bool typingText = GUIUtility.keyboardControl != 0;
            freeCamera.Tick(Time.unscaledDeltaTime, pointerOverUi, typingText,
                preview.TrackBounds.center, preview.TrackBounds.extents.magnitude, preview.SelectedFocusPoint);
        }

        private void OnDestroy()
        {
            ReleaseSavedEntries();
            preview?.Dispose();
            preview = null;
        }

        public void NewOval()
        {
            draft = TrackEditorOps.CreateDefaultOval("custom_track", "My Track");
            SyncHeaderInputs();
            loadedOrSavedFileName = "";
            pendingOverwriteId = "";
            pendingDeleteFile = "";
            selectedSegment = 0;
            closurePreview = null;
            SetStatus("새 오벌 트랙을 만들었습니다.", false);
            MarkDirty();
            RebuildNow();
            freeCamera?.SetIsometric(preview.TrackBounds.center, preview.TrackBounds.extents.magnitude);
        }

        public void NewDraft()
        {
            draft = TrackEditorOps.CreateStarterDraft("custom_draft", "New Draft");
            SyncHeaderInputs();
            loadedOrSavedFileName = "";
            pendingOverwriteId = "";
            pendingDeleteFile = "";
            selectedSegment = 0;
            closurePreview = null;
            SetStatus("새 초안(직선 1개)을 만들었습니다.", false);
            MarkDirty();
            RebuildNow();
            freeCamera?.SetIsometric(preview.TrackBounds.center, preview.TrackBounds.extents.magnitude);
        }

        public bool SaveCurrent(bool allowOverwrite = false)
        {
            if (idDirty || !TrackData.IsValidId(draft.Id))
            {
                string bad = idDirty ? idInput : draft.Id;
                SetStatus($"잘못된 ID '{bad}': 영문·숫자·'_'·'-' 1~{TrackData.MaxIdLength}자만 허용됩니다.", true);
                return false;
            }
            SyncHeaderInputs();
            string existingFile = store.FindFileNameForId(draft.Id);
            if (!string.IsNullOrEmpty(existingFile) &&
                !string.Equals(existingFile, loadedOrSavedFileName, StringComparison.OrdinalIgnoreCase) &&
                !allowOverwrite)
            {
                pendingOverwriteId = draft.Id;
                SetStatus($"기존 파일 '{existingFile}' 이(가) 있습니다. 덮어쓰기 확인을 누르거나 ID를 바꾸세요.", true);
                return false;
            }
            try
            {
                string path = store.Save(draft);
                loadedOrSavedFileName = Path.GetFileName(path);
                pendingOverwriteId = "";
                TrackEditorSession.SetDraft(draft);
                RefreshSavedList();
                SetStatus($"저장 완료: {loadedOrSavedFileName}", false);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException || e is ArgumentException)
            {
                Debug.LogException(e, this);
                SetStatus("저장 실패: " + e.Message, true);
                return false;
            }
        }

        public bool LoadById(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < savedEntries.Count; i++)
            {
                CustomTrackFiles.Entry entry = savedEntries[i];
                if (entry.Data == null) continue;
                if (!string.Equals(entry.Data.Id, id, StringComparison.Ordinal)) continue;
                // Re-parse JSON so editing the loaded TrackData never mutates the cached list entry.
                draft = TrackCodec.ParseJson(TrackCodec.ToJson(entry.Data, false));
                SyncHeaderInputs();
                loadedOrSavedFileName = entry.FileName;
                pendingOverwriteId = "";
                pendingDeleteFile = "";
                selectedSegment = draft.Segments.Count > 0 ? 0 : -1;
                closurePreview = null;
                TrackEditorSession.SetDraft(draft);
                SetStatus($"불러오기 완료: {entry.FileName}", false);
                MarkDirty();
                RebuildNow();
                freeCamera?.SetIsometric(preview.TrackBounds.center, preview.TrackBounds.extents.magnitude);
                return true;
            }
            SetStatus($"'{id}' 트랙을 찾지 못했습니다.", true);
            return false;
        }

        public bool DeleteFile(string fileName)
        {
            try
            {
                store.DeleteFile(fileName);
                if (string.Equals(loadedOrSavedFileName, fileName, StringComparison.OrdinalIgnoreCase))
                    loadedOrSavedFileName = "";
                pendingDeleteFile = "";
                RefreshSavedList();
                SetStatus($"삭제 완료: {fileName}", false);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                Debug.LogException(e, this);
                SetStatus("삭제 실패: " + e.Message, true);
                return false;
            }
        }

        public bool PreviewAutoClose()
        {
            closureWarnings.Clear();
            if (!TrackClosureSolver.TrySolve(draft, closureRadius, out List<TrackDefinition.Segment> closing, out string error, closureWarnings))
            {
                closurePreview = null;
                SetStatus("자동 닫힘 실패: " + error, true);
                MarkDirty();
                return false;
            }
            closurePreview = closing;
            if (closing.Count == 0) SetStatus("이미 닫혀 있는 트랙입니다.", false);
            else SetStatus($"자동 닫힘 미리보기: {closing.Count}조각" + (closureWarnings.Count > 0 ? $" (경고 {closureWarnings.Count}건)" : ""), false);
            MarkDirty();
            return true;
        }

        public bool ApplyAutoClose()
        {
            closureWarnings.Clear();
            if (!TrackEditorOps.ApplyClosure(draft, closureRadius, out int added, out string error, closureWarnings))
            {
                SetStatus("자동 닫힘 실패: " + error, true);
                return false;
            }
            closurePreview = null;
            if (added == 0) SetStatus("이미 닫혀 있는 트랙입니다.", false);
            else SetStatus($"자동 닫힘 적용: {added}조각 추가", false);
            MarkDirty();
            RebuildNow();
            return true;
        }

        public bool TryStartTestDrive()
        {
            if (leaving) return false;
            if (idDirty || !TrackData.IsValidId(draft.Id))
            {
                string bad = idDirty ? idInput : draft.Id;
                SetStatus($"시주행 불가: ID '{bad}' 형식이 올바르지 않습니다.", true);
                return false;
            }
            SyncHeaderInputs();
            if (!TrackDefinition.TryFromData(draft, null, out TrackDefinition runtimeTrack, out string error))
            {
                SetStatus("시주행 불가: " + error, true);
                return false;
            }
            if (!TrackReport.IsLaunchReady(runtimeTrack, out string reason))
            {
                CustomTrackFiles.Release(runtimeTrack);
                SetStatus("시주행 불가: " + reason, true);
                return false;
            }
            TrackLook look = FindLook(draft.LookPreset);
            TrackEditorSession.BeginTestDrive(draft, runtimeTrack, look, testSpeed);
            leaving = true;
            SceneManager.LoadScene(RaceLaunch.RaceScene);
            return true;
        }

        public void ExitToLobby()
        {
            if (leaving) return;
            leaving = true;
            TrackEditorSession.Clear();
            SceneManager.LoadScene(RaceLaunch.LobbyScene);
        }

        private void RebuildNow()
        {
            dirty = false;
            if (draft == null) return;
            TrackEditorSession.SetDraft(draft);
            TrackLook look = FindLook(draft.LookPreset);
            preview.Rebuild(draft, look, selectedSegment, closurePreview);
            string json = TrackCodec.ToJson(draft, false);
            reportText = TrackReport.Describe(json);
            isLaunchReady = false;
            if (TrackDefinition.TryFromData(draft, "check", out TrackDefinition def, out _))
            {
                try { isLaunchReady = TrackReport.IsLaunchReady(def, out _); }
                finally { CustomTrackFiles.Release(def); }
            }
        }

        private void MarkDirty() => dirty = true;

        private void SyncHeaderInputs()
        {
            idInput = draft != null && !string.IsNullOrEmpty(draft.Id) ? draft.Id : "custom_track";
            idDirty = false;
            titleInput = draft != null ? draft.Title : "";
        }

        private void SetStatus(string message, bool isError)
        {
            statusMessage = message ?? "";
            statusIsError = isError;
        }

        private TrackLook FindLook(string preset)
        {
            if (string.IsNullOrEmpty(preset)) return null;
            for (int i = 0; i < looks.Length; i++)
                if (looks[i] != null && looks[i].name == preset) return looks[i];
            return null;
        }

        private void RefreshSavedList()
        {
            ReleaseSavedEntries();
            try
            {
                savedEntries = store.List();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogException(e, this);
                savedEntries = new List<CustomTrackFiles.Entry>();
                SetStatus("폴더 읽기 실패: " + e.Message, true);
            }
        }

        private void ReleaseSavedEntries()
        {
            for (int i = 0; i < savedEntries.Count; i++)
                if (savedEntries[i].Definition != null) CustomTrackFiles.Release(savedEntries[i].Definition);
            savedEntries.Clear();
        }

        private bool IsPointerOverUi()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return false;
            float scale = GuiScale();
            Vector2 pos = mouse.position.ReadValue();
            Vector2 guiPos = new Vector2(pos.x / scale, (Screen.height - pos.y) / scale);
            if (topBarRect.Contains(guiPos)) return true;
            if (panelOpen && leftPanelRect.Contains(guiPos)) return true;
            if (rightPanelRect.Contains(guiPos)) return true;
            return false;
        }

        private static float GuiScale() => Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight);

        private void EnsureStyles()
        {
            if (stylesReady) return;
            font = NightUi.DisplayFont();
            if (font == null)
            {
                Debug.LogError("InGameTrackMaker: could not create the font.", this);
                enabled = false;
                return;
            }
            titleStyle = NightUi.Style(font, 24, Color.white, FontStyle.Bold);
            headerStyle = NightUi.Style(font, 18, NightUi.Accent, FontStyle.Bold);
            bodyStyle = NightUi.Style(font, 16, Color.white);
            smallStyle = NightUi.Style(font, 14, NightUi.Muted);
            smallStyle.wordWrap = true;
            errorStyle = NightUi.Style(font, 15, new Color(1f, 0.45f, 0.45f));
            errorStyle.wordWrap = true;
            okStyle = NightUi.Style(font, 15, new Color(0.45f, 0.95f, 0.65f));
            okStyle.wordWrap = true;
            btnStyle = NightUi.Style(font, 15, Color.white, FontStyle.Bold);
            btnStyle.alignment = TextAnchor.MiddleCenter;
            fieldStyle = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 15 };
            stylesReady = true;
        }

        private void OnGUI()
        {
            if (leaving || draft == null) return;
            EnsureStyles();
            if (!stylesReady) return;

            Matrix4x4 prev = GUI.matrix;
            float scale = GuiScale();
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            topBarRect = new Rect(0, 0, width, TopBarHeight);
            leftPanelRect = new Rect(12, TopBarHeight + 10, LeftPanelWidth, height - TopBarHeight - 22);
            rightPanelRect = new Rect(width - RightPanelWidth - 12, TopBarHeight + 10, RightPanelWidth, 360f);

            DrawTopBar(width);
            if (panelOpen) DrawLeftPanel();
            DrawRightStatus();
            DrawCameraHint(width, height);

            GUI.matrix = prev;
        }

        private void DrawTopBar(float width)
        {
            NightUi.Block(topBarRect, new Color(10f / 255f, 16f / 255f, 28f / 255f, 0.95f));
            NightUi.Block(new Rect(0, TopBarHeight - 2, width, 2), NightUi.Border);

            GUI.Label(new Rect(18, 12, 220, 32), "TRACK MAKER", titleStyle);
            bool verified = TrackEditorOps.IsVerified(draft);
            GUI.Label(new Rect(230, 16, 180, 26), verified ? "● 완주 검증됨" : "○ 미검증", verified ? okStyle : smallStyle);

            if (SmallButton(new Rect(410, 10, 86, 34), panelOpen ? "패널 숨김" : "패널 열기")) panelOpen = !panelOpen;
            if (SmallButton(new Rect(506, 10, 74, 34), "탑뷰[1]")) freeCamera.SetTopDown(preview.TrackBounds.center, preview.TrackBounds.extents.magnitude);
            if (SmallButton(new Rect(586, 10, 84, 34), "쿼터[2]")) freeCamera.SetIsometric(preview.TrackBounds.center, preview.TrackBounds.extents.magnitude);
            if (SmallButton(new Rect(676, 10, 84, 34), "출발[3]")) freeCamera.SetStartLine();
            if (SmallButton(new Rect(766, 10, 84, 34), "포커스[F]")) freeCamera.FocusOn(preview.SelectedFocusPoint);

            float right = width - 16;
            if (SmallButton(new Rect(right - 104, 10, 104, 34), "로비로")) { UiSound.Play(UiSound.Cue.Back); ExitToLobby(); }
            right -= 114;
            bool confirmOverwrite = !string.IsNullOrEmpty(pendingOverwriteId) && string.Equals(pendingOverwriteId, draft.Id, StringComparison.Ordinal);
            float saveW = confirmOverwrite ? 128 : 92;
            if (NightUi.CardButton(new Rect(right - saveW, 10, saveW, 34), confirmOverwrite ? "덮어쓰기 확인" : "저장", btnStyle,
                confirmOverwrite ? NightUi.CardLook.Selected : NightUi.CardLook.Plain))
            {
                UiSound.Play(UiSound.Cue.Confirm);
                SaveCurrent(allowOverwrite: confirmOverwrite);
            }
            right -= saveW + 10;

            NightUi.CardLook driveLook = isLaunchReady ? NightUi.CardLook.Action : NightUi.CardLook.Locked;
            if (NightUi.CardButton(new Rect(right - 150, 10, 150, 34), "시주행 (검증)", btnStyle, driveLook))
            {
                if (isLaunchReady) { UiSound.Play(UiSound.Cue.Confirm); TryStartTestDrive(); }
                else { UiSound.Play(UiSound.Cue.Denied); SetStatus("시주행 불가: 오른쪽 검증 오류를 먼저 해결하세요.", true); }
            }
        }

        private void DrawLeftPanel()
        {
            NightUi.Block(leftPanelRect, new Color(16f / 255f, 24f / 255f, 37f / 255f, 0.94f));
            NightUi.Block(new Rect(leftPanelRect.x, leftPanelRect.y, leftPanelRect.width, 3), NightUi.Accent);

            float tabW = (leftPanelRect.width - 20) / 4f;
            float tabY = leftPanelRect.y + 10;
            if (TabButton(new Rect(leftPanelRect.x + 10, tabY, tabW - 4, 34), "파일", activeTab == Tab.Files)) activeTab = Tab.Files;
            if (TabButton(new Rect(leftPanelRect.x + 10 + tabW, tabY, tabW - 4, 34), "기본", activeTab == Tab.Settings)) activeTab = Tab.Settings;
            if (TabButton(new Rect(leftPanelRect.x + 10 + tabW * 2, tabY, tabW - 4, 34), "조각", activeTab == Tab.Segments)) activeTab = Tab.Segments;
            if (TabButton(new Rect(leftPanelRect.x + 10 + tabW * 3, tabY, tabW - 4, 34), "요소", activeTab == Tab.Elements)) activeTab = Tab.Elements;

            Rect body = new Rect(leftPanelRect.x + 10, tabY + 42, leftPanelRect.width - 20, leftPanelRect.height - 62);
            GUILayout.BeginArea(body);
            leftScroll = GUILayout.BeginScrollView(leftScroll);
            switch (activeTab)
            {
                case Tab.Files: DrawFilesTab(); break;
                case Tab.Settings: DrawSettingsTab(); break;
                case Tab.Segments: DrawSegmentsTab(); break;
                case Tab.Elements: DrawElementsTab(); break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawFilesTab()
        {
            GUILayout.Label("새 트랙", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("새 오벌(닫힘)", GUILayout.Height(30))) NewOval();
            if (GUILayout.Button("새 초안(직선 1)", GUILayout.Height(30))) NewDraft();
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label($"저장된 커스텀 트랙 ({savedEntries.Count})", headerStyle);
            if (GUILayout.Button("목록 새로고침", GUILayout.Height(26))) RefreshSavedList();
            GUILayout.Space(4);

            string idToLoad = null;
            string fileToDelete = null;
            for (int i = 0; i < savedEntries.Count; i++)
            {
                CustomTrackFiles.Entry entry = savedEntries[i];
                GUILayout.BeginVertical("box");
                string badge = entry.Definition == null ? "[오류]" : entry.Verified ? "[검증됨]" : "[타임어택]";
                GUILayout.Label($"{entry.Title} ({entry.FileName}) {badge}", bodyStyle);
                if (entry.Problem.Length > 0) GUILayout.Label(entry.Problem, errorStyle);
                bool confirmingDelete = string.Equals(pendingDeleteFile, entry.FileName, StringComparison.Ordinal);
                GUILayout.BeginHorizontal();
                GUI.enabled = entry.Data != null;
                if (GUILayout.Button("열기", GUILayout.Height(26))) idToLoad = entry.Data.Id;
                GUI.enabled = true;
                if (confirmingDelete)
                {
                    if (GUILayout.Button("삭제 확인", GUILayout.Height(26), GUILayout.Width(84))) fileToDelete = entry.FileName;
                    if (GUILayout.Button("취소", GUILayout.Height(26), GUILayout.Width(54))) pendingDeleteFile = "";
                }
                else
                {
                    if (GUILayout.Button("삭제", GUILayout.Height(26), GUILayout.Width(64))) pendingDeleteFile = entry.FileName;
                }
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }
            if (fileToDelete != null) DeleteFile(fileToDelete);
            else if (idToLoad != null) LoadById(idToLoad);
        }

        private void DrawSettingsTab()
        {
            GUILayout.Label("트랙 식별", headerStyle);
            GUILayout.Label("ID (영문·숫자·_·-, 파일명)", smallStyle);
            string nextId = GUILayout.TextField(idInput, TrackData.MaxIdLength, fieldStyle);
            if (nextId != idInput)
            {
                idInput = nextId;
                pendingOverwriteId = "";
                if (TrackData.IsValidId(nextId)) { draft.Id = nextId; idDirty = false; }
                else idDirty = true;
            }
            GUILayout.Label("표시 이름", smallStyle);
            string nextTitle = GUILayout.TextField(titleInput, 48, fieldStyle);
            if (nextTitle != titleInput) { titleInput = nextTitle; draft.Title = nextTitle; }

            GUILayout.Space(8);
            GUILayout.Label("분위기 (TrackLook)", headerStyle);
            GUILayout.Label($"현재: {(string.IsNullOrEmpty(draft.LookPreset) ? "(기본)" : draft.LookPreset)}", bodyStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("기본", GUILayout.Height(26))) { draft.LookPreset = ""; MarkDirty(); }
            for (int i = 0; i < looks.Length; i++)
            {
                if (looks[i] == null) continue;
                string label = looks[i].name.Replace("TrackLook_", "");
                if (GUILayout.Button(label, GUILayout.Height(26))) { draft.LookPreset = looks[i].name; MarkDirty(); }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("코스 규칙", headerStyle);
            bool open = GUILayout.Toggle(draft.OpenCourse, " 편도 코스 (OpenCourse)");
            if (open != draft.OpenCourse) { draft.OpenCourse = open; closurePreview = null; MarkDirty(); }

            int laps = IntStepper("랩 수", draft.LapCount, 1, 20, 1);
            if (laps != draft.LapCount) { draft.LapCount = laps; MarkDirty(); }

            float halfW = FloatStepper("기본 도로 반폭 (m)", draft.RoadHalfWidth, TrackDefinition.MinHalfWidth, 12f, 0.5f);
            if (!Mathf.Approximately(halfW, draft.RoadHalfWidth)) { draft.RoadHalfWidth = halfW; MarkDirty(); }

            if (draft.OpenCourse)
            {
                float runway = FloatStepper("출발 런웨이 (m)", draft.StartRunway, 0f, 100f, 5f);
                if (!Mathf.Approximately(runway, draft.StartRunway)) { draft.StartRunway = runway; MarkDirty(); }
                float runout = FloatStepper("결승 런아웃 (m)", draft.FinishRunout, 10f, 150f, 5f);
                if (!Mathf.Approximately(runout, draft.FinishRunout)) { draft.FinishRunout = runout; MarkDirty(); }
            }

            GUILayout.Space(8);
            GUILayout.Label($"체크포인트 ({draft.CheckpointFractions.Length}개)", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("1개 (50%)", GUILayout.Height(26))) { draft.CheckpointFractions = new[] { 0.5f }; MarkDirty(); }
            if (GUILayout.Button("2개 (33/66)", GUILayout.Height(26))) { draft.CheckpointFractions = new[] { 0.33f, 0.66f }; MarkDirty(); }
            if (GUILayout.Button("3개 (25/50/75)", GUILayout.Height(26))) { draft.CheckpointFractions = new[] { 0.25f, 0.5f, 0.75f }; MarkDirty(); }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("시주행 속도", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(testSpeed == SpeedClass.Normal ? "[보통]" : "보통", GUILayout.Height(26))) testSpeed = SpeedClass.Normal;
            if (GUILayout.Button(testSpeed == SpeedClass.Fast ? "[빠름]" : "빠름", GUILayout.Height(26))) testSpeed = SpeedClass.Fast;
            if (GUILayout.Button(testSpeed == SpeedClass.VeryFast ? "[매우 빠름]" : "매우 빠름", GUILayout.Height(26))) testSpeed = SpeedClass.VeryFast;
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            DrawPolygonWizard();
        }

        // Polygon wizard (circuit maker 2-C): corners on the ground (x, z) each rounded by its radius, applied as the whole
        // loop through TrackClosureSolver.TryFromPolygon. The lap starts halfway along the first edge.
        private void DrawPolygonWizard()
        {
            GUILayout.Label($"다각형으로 만들기 (꼭짓점 {polyCorners.Count}개)", headerStyle);
            GUILayout.Label("꼭짓점 (x, z) 와 모서리 반지름을 정하고 적용하면 조각 전체가 그 다각형 루프로 바뀝니다. 봉·앵커 등 요소는 그대로 둡니다.", smallStyle);
            // Every "삭제" in this window only marks a row; the row goes after its loop, so each pass draws the same
            // controls its Layout pass counted (as the saved-file delete does, Codex 2-B).
            int removeAt = -1;
            for (int i = 0; i < polyCorners.Count; i++)
            {
                GUILayout.BeginVertical("box");
                GUILayout.BeginHorizontal();
                GUILayout.Label($"꼭짓점 #{i}", bodyStyle);
                if (GUILayout.Button("삭제", GUILayout.Width(54))) removeAt = i;
                GUILayout.EndHorizontal();
                float x = FloatStepper("x (m)", polyCorners[i].x, -1000f, 1000f, 10f);
                float z = FloatStepper("z (m)", polyCorners[i].y, -1000f, 1000f, 10f);
                float r = FloatStepper("반지름 (m)", polyRadii[i], TrackDefinition.MinRadius, 300f, 5f);
                polyCorners[i] = new Vector2(x, z);
                polyRadii[i] = r;
                GUILayout.EndVertical();
            }
            if (removeAt >= 0)
            {
                if (polyCorners.Count <= 3) SetStatus("꼭짓점은 3개 이상이어야 합니다.", true);
                else { polyCorners.RemoveAt(removeAt); polyRadii.RemoveAt(removeAt); }
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+ 꼭짓점 (마지막 뒤)", GUILayout.Height(26)))
            {
                Vector2 last = polyCorners[polyCorners.Count - 1], first = polyCorners[0];
                polyCorners.Add((last + first) * 0.5f);
                polyRadii.Add(polyRadii[polyRadii.Count - 1]);
            }
            if (GUILayout.Button("사각형으로 초기화", GUILayout.Height(26))) ResetPolygon();
            GUILayout.EndHorizontal();
            if (GUILayout.Button("다각형 적용 (조각 전체 교체)", GUILayout.Height(30))) ApplyPolygon();
        }

        private bool ApplyPolygon()
        {
            if (!TrackEditorOps.TryApplyPolygon(draft, polyCorners, polyRadii, out string error))
            {
                SetStatus("다각형 적용 실패: " + error, true);
                return false;
            }
            selectedSegment = 0;
            closurePreview = null;
            SetStatus($"다각형 적용: {draft.Segments.Count}조각, 총 {TrackEditorOps.TotalLength(draft):F0} m", false);
            MarkDirty();
            RebuildNow();
            freeCamera?.SetIsometric(preview.TrackBounds.center, preview.TrackBounds.extents.magnitude);
            return true;
        }

        private void ResetPolygon()
        {
            polyCorners.Clear();
            polyRadii.Clear();
            polyCorners.Add(new Vector2(-60f, -100f));
            polyCorners.Add(new Vector2(-60f, 100f));
            polyCorners.Add(new Vector2(60f, 100f));
            polyCorners.Add(new Vector2(60f, -100f));
            for (int i = 0; i < polyCorners.Count; i++) polyRadii.Add(30f);
        }

        private void DrawSegmentsTab()
        {
            shiftElements = GUILayout.Toggle(shiftElements, " 조각 길이 변경 시 뒤 요소(봉·앵커·지름길·베이·열린 가장자리) S 연동 이동");
            GUILayout.Space(4);
            GUILayout.Label("조각 추가", headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("+직선", GUILayout.Height(26))) AddSegment(TrackEditorOps.SegmentKind.Straight);
            if (GUILayout.Button("+원호", GUILayout.Height(26))) AddSegment(TrackEditorOps.SegmentKind.Arc);
            if (GUILayout.Button("+틈", GUILayout.Height(26))) AddSegment(TrackEditorOps.SegmentKind.Gap);
            if (GUILayout.Button("+킥커", GUILayout.Height(26))) AddSegment(TrackEditorOps.SegmentKind.Kicker);
            if (GUILayout.Button("+부스트", GUILayout.Height(26))) AddSegment(TrackEditorOps.SegmentKind.BoostStraight);
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label($"조각 목록 ({draft.Segments.Count}개, 총 {TrackEditorOps.TotalLength(draft):F1} m)", headerStyle);
            listScroll = GUILayout.BeginScrollView(listScroll, GUILayout.Height(180));
            for (int i = 0; i < draft.Segments.Count; i++)
            {
                TrackDefinition.Segment s = draft.Segments[i];
                string summary = FormatSegment(i, s);
                GUILayout.BeginHorizontal();
                GUI.color = i == selectedSegment ? NightUi.Action : Color.white;
                if (GUILayout.Button(summary, GUILayout.Height(24))) { selectedSegment = i; MarkDirty(); }
                GUI.color = Color.white;
                if (GUILayout.Button("▲", GUILayout.Width(26), GUILayout.Height(24)) && TrackEditorOps.MoveSegment(draft, i, -1))
                {
                    selectedSegment = i - 1;
                    MarkDirty();
                }
                if (GUILayout.Button("▼", GUILayout.Width(26), GUILayout.Height(24)) && TrackEditorOps.MoveSegment(draft, i, 1))
                {
                    selectedSegment = i + 1;
                    MarkDirty();
                }
                if (GUILayout.Button("×", GUILayout.Width(26), GUILayout.Height(24)) && draft.Segments.Count > 1)
                {
                    TrackEditorOps.RemoveSegment(draft, i, shiftElements);
                    selectedSegment = Mathf.Clamp(selectedSegment, 0, draft.Segments.Count - 1);
                    closurePreview = null;
                    MarkDirty();
                    GUILayout.EndHorizontal();
                    break;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            if (selectedSegment >= 0 && selectedSegment < draft.Segments.Count)
            {
                GUILayout.Space(6);
                DrawSelectedSegmentInspector(selectedSegment);
            }

            if (!draft.OpenCourse)
            {
                GUILayout.Space(8);
                GUILayout.Label("루프 자동 닫힘", headerStyle);
                closureRadius = FloatStepper("최소 반지름 (m)", closureRadius, TrackDefinition.MinRadius, 120f, 5f);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("닫힘 미리보기", GUILayout.Height(28))) PreviewAutoClose();
                if (GUILayout.Button("닫힘 적용", GUILayout.Height(28))) ApplyAutoClose();
                GUILayout.EndHorizontal();
                for (int i = 0; i < closureWarnings.Count; i++)
                    GUILayout.Label("! " + closureWarnings[i], errorStyle);
            }
        }

        private void DrawSelectedSegmentInspector(int index)
        {
            TrackDefinition.Segment s = draft.Segments[index];
            TrackEditorOps.SegmentKind kind = TrackEditorOps.KindOf(s);
            GUILayout.Label($"선택 조각 #{index} ({kind}, S={TrackEditorOps.SegmentStartS(draft, index):F1} m)", headerStyle);

            bool changed = false;
            TrackDefinition.Segment updated = s;

            if (kind == TrackEditorOps.SegmentKind.Arc)
            {
                float radius = FloatStepper("반지름 (m)", s.Radius, TrackDefinition.MinRadius, 300f, 5f);
                float degrees = FloatStepper("회전각 (°)", s.Degrees, -180f, 180f, 15f);
                if (Mathf.Abs(degrees) < 5f) degrees = degrees < 0f ? -5f : 5f;
                float grade = FloatStepper("끝 경사", s.EndGrade, -TrackDefinition.MaxGrade, TrackDefinition.MaxGrade, 0.02f);
                float endW = FloatStepper("끝 반폭 (0=기본)", s.EndHalfWidth, 0f, TrackDefinition.MaxHalfWidth, 1f);
                if (!Mathf.Approximately(radius, s.Radius) || !Mathf.Approximately(degrees, s.Degrees) ||
                    !Mathf.Approximately(grade, s.EndGrade) || !Mathf.Approximately(endW, s.EndHalfWidth))
                {
                    updated = TrackDefinition.Segment.Arc(radius, degrees, grade, endW);
                    changed = true;
                }
            }
            else if (kind == TrackEditorOps.SegmentKind.Gap)
            {
                float len = FloatStepper("틈 길이 (m)", s.RawLength, 5f, 120f, 5f);
                if (!Mathf.Approximately(len, s.RawLength))
                {
                    updated = TrackDefinition.Segment.Gap(len);
                    changed = true;
                }
            }
            else if (kind == TrackEditorOps.SegmentKind.Kicker)
            {
                float len = FloatStepper("길이 (m)", s.RawLength, 5f, 200f, 5f);
                float grade = FloatStepper("끝 경사", s.EndGrade, -TrackDefinition.MaxGrade, TrackDefinition.MaxGrade, 0.02f);
                float launch = FloatStepper("발사 경사", s.Launch, 0.05f, TrackDefinition.MaxLaunch, 0.05f);
                float endW = FloatStepper("끝 반폭 (0=기본)", s.EndHalfWidth, 0f, TrackDefinition.MaxHalfWidth, 1f);
                if (!Mathf.Approximately(len, s.RawLength) || !Mathf.Approximately(grade, s.EndGrade) ||
                    !Mathf.Approximately(launch, s.Launch) || !Mathf.Approximately(endW, s.EndHalfWidth))
                {
                    updated = TrackDefinition.Segment.Kicker(len, grade, launch, endW);
                    changed = true;
                }
            }
            else if (kind == TrackEditorOps.SegmentKind.BoostStraight)
            {
                float len = FloatStepper("길이 (m)", s.RawLength, 15f, 300f, 5f);
                float boostAt = FloatStepper("부스트 위치 (m)", s.BoostAt, 0f, Mathf.Max(0f, len - 1f), 5f);
                float grade = FloatStepper("끝 경사", s.EndGrade, -TrackDefinition.MaxGrade, TrackDefinition.MaxGrade, 0.02f);
                float endW = FloatStepper("끝 반폭 (0=기본)", s.EndHalfWidth, 0f, TrackDefinition.MaxHalfWidth, 1f);
                if (!Mathf.Approximately(len, s.RawLength) || !Mathf.Approximately(boostAt, s.BoostAt) ||
                    !Mathf.Approximately(grade, s.EndGrade) || !Mathf.Approximately(endW, s.EndHalfWidth))
                {
                    updated = TrackDefinition.Segment.BoostStraight(len, boostAt, grade, endW);
                    changed = true;
                }
            }
            else
            {
                float len = FloatStepper("길이 (m)", s.RawLength, 5f, 300f, 5f);
                float grade = FloatStepper("끝 경사", s.EndGrade, -TrackDefinition.MaxGrade, TrackDefinition.MaxGrade, 0.02f);
                float endW = FloatStepper("끝 반폭 (0=기본)", s.EndHalfWidth, 0f, TrackDefinition.MaxHalfWidth, 1f);
                if (!Mathf.Approximately(len, s.RawLength) || !Mathf.Approximately(grade, s.EndGrade) || !Mathf.Approximately(endW, s.EndHalfWidth))
                {
                    updated = TrackDefinition.Segment.Straight(len, grade, endW);
                    changed = true;
                }
            }

            if (changed)
            {
                TrackEditorOps.ReplaceSegment(draft, index, updated, shiftElements);
                closurePreview = null;
                MarkDirty();
            }
        }

        private void DrawElementsTab()
        {
            float maxS = Mathf.Max(10f, TrackEditorOps.TotalLength(draft));

            GUILayout.Label($"추가 봉 (Pole: {draft.Poles.Count}개)", headerStyle);
            if (GUILayout.Button("+ 봉 추가", GUILayout.Height(26)))
            {
                float defaultS = selectedSegment >= 0 && selectedSegment < draft.Segments.Count
                    ? TrackEditorOps.SegmentStartS(draft, selectedSegment) + draft.Segments[selectedSegment].Length * 0.5f
                    : 20f;
                draft.Poles.Add(new TrackDefinition.Pole(defaultS, 0f, 15f));
                MarkDirty();
            }
            int removePole = -1;
            for (int i = 0; i < draft.Poles.Count; i++)
            {
                TrackDefinition.Pole p = draft.Poles[i];
                GUILayout.BeginVertical("box");
                GUILayout.BeginHorizontal();
                GUILayout.Label($"봉 #{i}", bodyStyle);
                if (GUILayout.Button("삭제", GUILayout.Width(54))) removePole = i;
                GUILayout.EndHorizontal();
                float s = FloatStepper("S (m)", p.S, 0f, maxS, 5f);
                float off = FloatStepper("오프셋 (m)", p.Offset, -20f, 20f, 1f);
                float reach = FloatStepper("도달 반경 (m)", p.Reach, TrackDefinition.MinPoleReach, TrackDefinition.MaxPoleReach, 2f);
                if (!Mathf.Approximately(s, p.S) || !Mathf.Approximately(off, p.Offset) || !Mathf.Approximately(reach, p.Reach))
                {
                    draft.Poles[i] = new TrackDefinition.Pole(s, off, reach);
                    MarkDirty();
                }
                GUILayout.EndVertical();
            }
            if (removePole >= 0) { draft.Poles.RemoveAt(removePole); MarkDirty(); }

            GUILayout.Space(10);
            GUILayout.Label($"그래플 앵커 ({draft.Anchors.Count} / {TrackReport.SceneAnchorPool})", headerStyle);
            if (GUILayout.Button("+ 앵커 추가", GUILayout.Height(26)))
            {
                float defaultS = selectedSegment >= 0 && selectedSegment < draft.Segments.Count
                    ? TrackEditorOps.SegmentStartS(draft, selectedSegment) + draft.Segments[selectedSegment].Length * 0.5f
                    : 20f;
                draft.Anchors.Add(new TrackDefinition.Anchor(defaultS, 0f, 6f));
                MarkDirty();
            }
            int removeAnchor = -1;
            for (int i = 0; i < draft.Anchors.Count; i++)
            {
                TrackDefinition.Anchor a = draft.Anchors[i];
                GUILayout.BeginVertical("box");
                GUILayout.BeginHorizontal();
                GUILayout.Label($"앵커 #{i}", bodyStyle);
                if (GUILayout.Button("삭제", GUILayout.Width(54))) removeAnchor = i;
                GUILayout.EndHorizontal();
                float s = FloatStepper("S (m)", a.S, 0f, maxS, 5f);
                float off = FloatStepper("오프셋 (m)", a.Offset, -20f, 20f, 1f);
                float h = FloatStepper("높이 (m)", a.Height, 1f, 30f, 1f);
                if (!Mathf.Approximately(s, a.S) || !Mathf.Approximately(off, a.Offset) || !Mathf.Approximately(h, a.Height))
                {
                    draft.Anchors[i] = new TrackDefinition.Anchor(s, off, h);
                    MarkDirty();
                }
                GUILayout.EndVertical();
            }
            if (removeAnchor >= 0) { draft.Anchors.RemoveAt(removeAnchor); MarkDirty(); }

            GUILayout.Space(10);
            DrawShortcuts(maxS);
            GUILayout.Space(10);
            DrawBays(maxS);
            GUILayout.Space(10);
            DrawOpenEdges(maxS);
        }

        // Shortcuts off the right side (circuit maker 2-C): set where it leaves, its radius and width, and "끝 자동 맞춤"
        // finds where it lands on the road coming back (TrackEditorOps.TryFitShortcut).
        private void DrawShortcuts(float maxS)
        {
            GUILayout.Label($"지름길 (오른쪽, {draft.Shortcuts.Count}개)", headerStyle);
            GUILayout.Label("출발 S·반지름·반폭을 정하고 '끝 자동 맞춤'으로 돌아올 S·직선을 맞춥니다. 출발·도착 모두 평평한 직선이어야 합니다.", smallStyle);
            if (GUILayout.Button("+ 지름길 추가 (선택 조각에서 출발)", GUILayout.Height(26)))
            {
                float fromS = SelectedSegmentStartS() + 10f;
                float mainHalf = TrackEditorOps.DraftHalfWidthAt(draft, fromS);
                float halfWidth = Mathf.Max(TrackDefinition.MinHalfWidth, Mathf.Round(mainHalf * 0.6f));
                float radius = Mathf.Max(TrackDefinition.MinShortcutRadius, Mathf.Ceil(mainHalf + halfWidth + 6f));
                if (TrackEditorOps.TryFitShortcut(draft, fromS, radius, halfWidth, out TrackDefinition.Shortcut fitted, out string error))
                {
                    draft.Shortcuts.Add(fitted);
                    SetStatus($"지름길 추가: S {fitted.FromS:F1} → {fitted.ToS:F1} m, 직선 {fitted.Straight:F1} m", false);
                    MarkDirty();
                }
                else SetStatus("지름길 추가 실패: " + error, true);
            }
            int removeAt = -1;
            for (int i = 0; i < draft.Shortcuts.Count; i++)
            {
                TrackDefinition.Shortcut c = draft.Shortcuts[i];
                GUILayout.BeginVertical("box");
                GUILayout.BeginHorizontal();
                GUILayout.Label($"지름길 #{i} (길이 {c.Length:F0} m)", bodyStyle);
                if (GUILayout.Button("삭제", GUILayout.Width(54))) removeAt = i;
                GUILayout.EndHorizontal();
                float from = FloatStepper("출발 S (m)", c.FromS, 0f, maxS, 5f);
                float to = FloatStepper("도착 S (m)", c.ToS, 0f, maxS, 5f);
                float radius = FloatStepper("반지름 (m)", c.Radius, TrackDefinition.MinShortcutRadius, 120f, 2f);
                float straight = FloatStepper("직선 (m)", c.Straight, 0.5f, 500f, 5f);
                float half = FloatStepper("반폭 (m)", c.HalfWidth, TrackDefinition.MinHalfWidth, TrackDefinition.MaxHalfWidth, 0.5f);
                if (!Mathf.Approximately(from, c.FromS) || !Mathf.Approximately(to, c.ToS) || !Mathf.Approximately(radius, c.Radius) ||
                    !Mathf.Approximately(straight, c.Straight) || !Mathf.Approximately(half, c.HalfWidth))
                {
                    draft.Shortcuts[i] = new TrackDefinition.Shortcut(from, to, radius, straight, half);
                    MarkDirty();
                }
                if (GUILayout.Button("끝 자동 맞춤", GUILayout.Height(24)))
                {
                    TrackDefinition.Shortcut current = draft.Shortcuts[i];
                    if (TrackEditorOps.TryFitShortcut(draft, current.FromS, current.Radius, current.HalfWidth, out TrackDefinition.Shortcut fitted, out string error))
                    {
                        draft.Shortcuts[i] = fitted;
                        SetStatus($"지름길 #{i} 맞춤: 도착 S {fitted.ToS:F1} m, 직선 {fitted.Straight:F1} m", false);
                        MarkDirty();
                    }
                    else SetStatus($"지름길 #{i} 맞춤 실패: " + error, true);
                }
                GUILayout.EndVertical();
            }
            if (removeAt >= 0) { draft.Shortcuts.RemoveAt(removeAt); MarkDirty(); }
        }

        // Dead-end widenings beside a flat straight (TrackDefinition.Bay). A straight deck (Bay.Highway) keeps its kind
        // and extension; only its ends and width are edited here.
        private void DrawBays(float maxS)
        {
            GUILayout.Label($"베이 (옆 확장, {draft.Bays.Count}개)", headerStyle);
            if (GUILayout.Button("+ 베이 추가 (선택 조각 안쪽)", GUILayout.Height(26)))
            {
                SelectedSegmentRange(out float segFrom, out float segTo);
                float from = segFrom + 5f, to = Mathf.Max(from + 30f, segTo - 5f);
                var added = new TrackDefinition.Bay(from, to, 6f, 15f, false);
                int clash = TrackEditorOps.FindOverlappingBay(draft, added, -1);
                if (clash >= 0) SetStatus($"베이 추가 안 함: 같은 쪽의 베이 #{clash} 와 겹칩니다. 다른 조각을 고르거나 그 베이를 옮기세요.", true);
                else
                {
                    draft.Bays.Add(added);
                    MarkDirty();
                }
            }
            int removeAt = -1;
            for (int i = 0; i < draft.Bays.Count; i++)
            {
                TrackDefinition.Bay b = draft.Bays[i];
                GUILayout.BeginVertical("box");
                GUILayout.BeginHorizontal();
                GUILayout.Label(b.StraightDeck ? $"베이 #{i} (고가 덱)" : $"베이 #{i}", bodyStyle);
                if (GUILayout.Button("삭제", GUILayout.Width(54))) removeAt = i;
                GUILayout.EndHorizontal();
                float from = FloatStepper("시작 S (m)", b.FromS, 0f, maxS, 5f);
                float to = FloatStepper("끝 S (m)", b.ToS, 0f, maxS, 5f);
                float width = FloatStepper("확장 폭 (m)", b.Width, TrackDefinition.MinHalfWidth, 2f * TrackDefinition.MaxHalfWidth, 1f);
                float taper = b.Taper;
                bool left = b.Left;
                if (!b.StraightDeck)
                {
                    taper = FloatStepper("넓어지는 길이 (m)", b.Taper, 1f, 100f, 5f);
                    left = GUILayout.Toggle(b.Left, " 왼쪽에 둔다");
                }
                if (!Mathf.Approximately(from, b.FromS) || !Mathf.Approximately(to, b.ToS) || !Mathf.Approximately(width, b.Width) ||
                    !Mathf.Approximately(taper, b.Taper) || left != b.Left)
                {
                    TrackDefinition.Bay edited = b.StraightDeck
                        ? TrackDefinition.Bay.Highway(from, to, width, b.Extension)
                        : new TrackDefinition.Bay(from, to, width, taper, left);
                    int clash = TrackEditorOps.FindOverlappingBay(draft, edited, i);
                    if (clash >= 0) SetStatus($"베이 #{i} 변경 안 함: 같은 쪽의 베이 #{clash} 와 겹칩니다.", true);
                    else
                    {
                        draft.Bays[i] = edited;
                        MarkDirty();
                    }
                }
                GUILayout.EndVertical();
            }
            if (removeAt >= 0) { draft.Bays.RemoveAt(removeAt); MarkDirty(); }
        }

        // Road edges without a guard (TrackDefinition.OpenEdge).
        private void DrawOpenEdges(float maxS)
        {
            GUILayout.Label($"열린 가장자리 (가드 없음, {draft.OpenEdges.Count}개)", headerStyle);
            if (GUILayout.Button("+ 열린 가장자리 추가 (선택 조각 구간)", GUILayout.Height(26)))
            {
                SelectedSegmentRange(out float segFrom, out float segTo);
                draft.OpenEdges.Add(new TrackDefinition.OpenEdge(segFrom, Mathf.Max(segFrom + 1f, segTo), false));
                MarkDirty();
            }
            int removeAt = -1;
            for (int i = 0; i < draft.OpenEdges.Count; i++)
            {
                TrackDefinition.OpenEdge e = draft.OpenEdges[i];
                GUILayout.BeginVertical("box");
                GUILayout.BeginHorizontal();
                GUILayout.Label($"열린 가장자리 #{i}", bodyStyle);
                if (GUILayout.Button("삭제", GUILayout.Width(54))) removeAt = i;
                GUILayout.EndHorizontal();
                float from = FloatStepper("시작 S (m)", e.FromS, 0f, maxS, 5f);
                float to = FloatStepper("끝 S (m)", e.ToS, 0f, maxS, 5f);
                bool left = GUILayout.Toggle(e.Left, " 왼쪽 가장자리");
                if (!Mathf.Approximately(from, e.FromS) || !Mathf.Approximately(to, e.ToS) || left != e.Left)
                {
                    draft.OpenEdges[i] = new TrackDefinition.OpenEdge(from, to, left);
                    MarkDirty();
                }
                GUILayout.EndVertical();
            }
            if (removeAt >= 0) { draft.OpenEdges.RemoveAt(removeAt); MarkDirty(); }
        }

        private float SelectedSegmentStartS() =>
            selectedSegment >= 0 && selectedSegment < draft.Segments.Count ? TrackEditorOps.SegmentStartS(draft, selectedSegment) : 0f;

        private void SelectedSegmentRange(out float from, out float to)
        {
            if (selectedSegment >= 0 && selectedSegment < draft.Segments.Count)
            {
                from = TrackEditorOps.SegmentStartS(draft, selectedSegment);
                to = TrackEditorOps.SegmentStartS(draft, selectedSegment + 1);
            }
            else
            {
                from = 0f;
                to = Mathf.Min(40f, TrackEditorOps.TotalLength(draft));
            }
        }

        private void DrawRightStatus()
        {
            NightUi.Block(rightPanelRect, new Color(16f / 255f, 24f / 255f, 37f / 255f, 0.90f));
            NightUi.Block(new Rect(rightPanelRect.x, rightPanelRect.y, rightPanelRect.width, 3), isLaunchReady ? NightUi.Accent : new Color(1f, 0.45f, 0.45f));

            Rect area = new Rect(rightPanelRect.x + 12, rightPanelRect.y + 10, rightPanelRect.width - 24, rightPanelRect.height - 20);
            GUILayout.BeginArea(area);
            GUILayout.Label(isLaunchReady ? "검증 통과 (시주행 가능)" : "초안 / 검증 필요", isLaunchReady ? okStyle : errorStyle);
            if (!string.IsNullOrEmpty(statusMessage))
            {
                GUILayout.Space(4);
                GUILayout.Label(statusMessage, statusIsError ? errorStyle : okStyle);
            }
            GUILayout.Space(6);
            reportScroll = GUILayout.BeginScrollView(reportScroll);
            GUILayout.Label(reportText, smallStyle);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawCameraHint(float width, float height)
        {
            Rect r = new Rect(width - 560, height - 32, 548, 24);
            NightUi.Block(r, new Color(10f / 255f, 16f / 255f, 28f / 255f, 0.78f));
            GUI.Label(new Rect(r.x + 8, r.y + 3, r.width - 16, 20),
                "우클릭: 회전  |  중클릭/Shift+우클릭: 이동  |  휠: 줌  |  WASD/QE: 비행  |  1/2/3/F: 시점", smallStyle);
        }

        private void AddSegment(TrackEditorOps.SegmentKind kind)
        {
            int insertAt = selectedSegment >= 0 && selectedSegment < draft.Segments.Count ? selectedSegment + 1 : draft.Segments.Count;
            TrackEditorOps.InsertSegment(draft, insertAt, TrackEditorOps.DefaultSegment(kind), shiftElements);
            selectedSegment = insertAt;
            closurePreview = null;
            MarkDirty();
        }

        private static string FormatSegment(int index, in TrackDefinition.Segment s)
        {
            if (s.IsArc) return $"#{index} 원호 R{s.Radius:F0} {s.Degrees:+0;-0}° ({s.Length:F0}m)";
            if (s.IsGap) return $"#{index} 틈 {s.Length:F0}m";
            if (s.Launch > 0f) return $"#{index} 킥커 {s.Length:F0}m (발사 {s.Launch:F2})";
            if (s.HasBoostZone) return $"#{index} 부스트 {s.Length:F0}m (@{s.BoostAt:F0})";
            return $"#{index} 직선 {s.Length:F0}m";
        }

        private bool SmallButton(Rect rect, string label) => NightUi.CardButton(rect, label, btnStyle, NightUi.CardLook.Plain);

        private bool TabButton(Rect rect, string label, bool selected) =>
            NightUi.CardButton(rect, label, btnStyle, selected ? NightUi.CardLook.Selected : NightUi.CardLook.Plain);

        private int IntStepper(string label, int value, int min, int max, int step)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label}: {value}", bodyStyle, GUILayout.Width(220));
            if (GUILayout.Button("-", GUILayout.Width(34))) value = Mathf.Clamp(value - step, min, max);
            if (GUILayout.Button("+", GUILayout.Width(34))) value = Mathf.Clamp(value + step, min, max);
            GUILayout.EndHorizontal();
            return value;
        }

        private float FloatStepper(string label, float value, float min, float max, float step)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, bodyStyle, GUILayout.Width(170));
            if (GUILayout.Button("-", GUILayout.Width(30))) value = Mathf.Clamp(value - step, min, max);
            string text = value.ToString("0.##", CultureInfo.InvariantCulture);
            string next = GUILayout.TextField(text, 12, fieldStyle, GUILayout.Width(82));
            if (next != text && float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) && !float.IsNaN(parsed) && !float.IsInfinity(parsed))
                value = Mathf.Clamp(parsed, min, max);
            if (GUILayout.Button("+", GUILayout.Width(30))) value = Mathf.Clamp(value + step, min, max);
            GUILayout.EndHorizontal();
            return value;
        }
    }
}
