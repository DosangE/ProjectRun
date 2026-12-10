using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Bots;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProtoHarness.Editor.ChainRush
{
    // The Circuit Maker (docs/PROPOSAL_CIRCUIT_MAKER.md 2-3): builds a track from pieces in order, shows it in the
    // SceneView (CircuitScenePreview), checks it with the same text the headless entry gives (TrackReport), proposes a
    // closing (TrackClosureSolver), test-drives it or lets the bot lap it once, and saves it as draft JSON, verified
    // JSON or a TrackDefinition asset. The draft lives in SessionState as JSON so it survives the domain reload of
    // play mode and a closed window. A drive keeps no record or ghost (keepRecord: false); a finish on an unchanged
    // track marks the draft verified (authorVerified + verifiedHash). Changes no scene, and only writes the files the
    // user picks in a save panel.
    public sealed class CircuitMakerWindow : EditorWindow
    {
        private const string Launcher = "Circuit Maker";
        private const string DataFolder = "Assets/_Project/Data";
        private const string KeyPrefix = "ProtoHarness.CircuitMaker.";
        private const string DraftKey = KeyPrefix + "Draft";
        private const string RevisionKey = KeyPrefix + "Revision";
        private const string SourceKey = KeyPrefix + "Source";
        private const string FollowKey = KeyPrefix + "FollowS";
        private const string DriveJsonKey = KeyPrefix + "DriveJson";
        private const string DriveBotKey = KeyPrefix + "DriveBot";
        private const string DriveRunnerKey = KeyPrefix + "DriveRunner";
        private const string OutcomeKey = KeyPrefix + "Outcome";

        // Built-in tracks are opened as copies (Q3-a): their decoration builders and fingerprints hold their S values.
        private static readonly string[] BuiltIn =
        {
            "Assets/_Project/Data/Circuit_Stadium.asset", ChainRushCircuitSceneBuilder.SkywayPath, ChainRushCircuitSceneBuilder.FingerLanesPath,
            ChainRushCircuitSceneBuilder.PalmCoastPath, ChainRushCircuitSceneBuilder.SummitDropPath,
        };

        private enum Kind { Straight, Arc, Gap, Kicker, Boost }
        private static readonly string[] KindLabels = { "직선", "곡선(원호)", "틈(점프)", "킥커(발사대)", "부스트 직선" };

        private TrackData data;
        private string loadError;
        private int revision = -1;
        private string report = "";
        private readonly Dictionary<string, string> facts = new Dictionary<string, string>();
        private int selected = -1;
        private Vector2 scroll;
        private string checkpointText = "";
        private string idText = "";
        private float closeRadius = TrackClosureSolver.DefaultRadius;
        private List<TrackDefinition.Segment> closing;
        private readonly List<string> closingWarnings = new List<string>();
        private string closingMessage;
        private string notice;
        private MessageType noticeType;

        private readonly List<RunnerProfile> runners = new List<RunnerProfile>();
        private readonly List<string> looks = new List<string>();
        private string[] runnerLabels = Array.Empty<string>();
        private string[] lookLabels = Array.Empty<string>();
        private int runnerIndex;

        [MenuItem("ProtoHarness/Chain Rush/Circuit Maker")]
        public static void Open()
        {
            CircuitMakerWindow window = GetWindow<CircuitMakerWindow>("Circuit Maker");
            window.minSize = new Vector2(420f, 480f);
            window.Show();
        }

        private void OnEnable()
        {
            RefreshAssets();
            Load();
        }

        private void OnDisable() => CircuitScenePreview.Hide();

        private void OnFocus() => RefreshAssets();

        // ---- draft state --------------------------------------------------------------------------------------------

        // Reads the draft back from SessionState; a new one when there is none. A draft that no longer parses is shown
        // with its reason and kept, not replaced, until the user starts a new one.
        private void Load()
        {
            revision = SessionState.GetInt(RevisionKey, 0);
            closing = null;
            string json = SessionState.GetString(DraftKey, "");
            if (json.Length == 0)
            {
                Replace(TrackData.NewDraft("my-track", "MY TRACK"), "");
                return;
            }
            try
            {
                data = TrackCodec.ParseJson(json);
                loadError = null;
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException)
            {
                data = null;
                loadError = e.Message;
                Debug.LogError("CircuitMakerWindow: the draft in this editor session does not parse: " + e.Message, this);
                CircuitScenePreview.Hide();
                return;
            }
            AfterChange(false);
        }

        private void Replace(TrackData next, string source)
        {
            data = next;
            loadError = null;
            selected = -1;
            closing = null;
            SessionState.SetString(SourceKey, source);
            Commit();
        }

        // After every edit: stores the draft, drops a verification the track no longer matches, re-checks and redraws.
        private void Commit()
        {
            closing = null;
            AfterChange(true);
        }

        private void AfterChange(bool store)
        {
            string hash = TrackHash.ToHex(TrackHash.Compute(data));
            if (data.AuthorVerified && data.VerifiedHash != hash)
            {
                data.AuthorVerified = false;
                data.VerifiedHash = "";
                Notify("트랙 내용이 바뀌어 완주 검증 표시를 지웠습니다. 다시 시주행하거나 봇 1랩으로 검증하세요.", MessageType.Info);
            }
            string json = TrackCodec.ToJson(data);
            if (store)
            {
                SessionState.SetString(DraftKey, json);
                revision = SessionState.GetInt(RevisionKey, 0) + 1;
                SessionState.SetInt(RevisionKey, revision);
            }
            report = TrackReport.Describe(json);
            facts.Clear();
            foreach (string line in report.Split('\n'))
            {
                int colon = line.IndexOf(": ", StringComparison.Ordinal);
                if (colon > 0 && !facts.ContainsKey(line.Substring(0, colon))) facts[line.Substring(0, colon)] = line.Substring(colon + 2);
            }
            idText = data.Id;
            checkpointText = JoinFloats(data.CheckpointFractions);
            CircuitScenePreview.Show(data, closing, selected);
            Repaint();
        }

        private string Fact(string key) => facts.TryGetValue(key, out string value) ? value : "";
        private bool LaunchReady => Fact("launchReady") == "yes";
        private bool Verified => data.AuthorVerified && data.VerifiedHash == Fact("hash");
        private bool FollowS
        {
            get => SessionState.GetBool(FollowKey, true);
            set => SessionState.SetBool(FollowKey, value);
        }

        private void Notify(string message, MessageType type)
        {
            notice = message;
            noticeType = type;
        }

        private void RefreshAssets()
        {
            runners.Clear();
            looks.Clear();
            foreach (string guid in AssetDatabase.FindAssets("t:RunnerProfile", new[] { DataFolder }))
            {
                var runner = AssetDatabase.LoadAssetAtPath<RunnerProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (runner != null) runners.Add(runner);
            }
            runners.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            foreach (string guid in AssetDatabase.FindAssets("t:TrackLook", new[] { DataFolder }))
                looks.Add(Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)));
            looks.Sort(StringComparer.Ordinal);
            runnerLabels = new string[runners.Count];
            for (int i = 0; i < runners.Count; i++)
                runnerLabels[i] = string.IsNullOrEmpty(runners[i].DisplayName) ? runners[i].name : runners[i].DisplayName;
            lookLabels = new string[looks.Count + 1];
            lookLabels[0] = "(없음 — 기본 모습)";
            for (int i = 0; i < looks.Count; i++) lookLabels[i + 1] = looks[i];
            string lastRunner = SessionState.GetString(DriveRunnerKey, "");
            for (int i = 0; i < runners.Count; i++)
                if (AssetDatabase.GetAssetPath(runners[i]) == lastRunner) runnerIndex = i;
        }

        // ---- GUI ----------------------------------------------------------------------------------------------------

        private void OnGUI()
        {
            if (SessionState.GetInt(RevisionKey, 0) != revision) Load();
            EditorGUILayout.LabelField("조각을 순서대로 이어 서킷을 만듭니다. 씬 뷰에 미리보기가 그려집니다(씬은 바뀌지 않습니다).", EditorStyles.wordWrappedMiniLabel);
            FileRow();
            if (data == null)
            {
                EditorGUILayout.HelpBox("이 세션의 초안을 읽지 못했습니다:\n" + loadError + "\n\n'새 초안' 으로 새로 시작하거나 JSON 을 여세요.", MessageType.Error);
                return;
            }
            if (!string.IsNullOrEmpty(notice)) EditorGUILayout.HelpBox(notice, noticeType);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                scroll = EditorGUILayout.BeginScrollView(scroll);
                TrackFields();
                Section("조각 (Segments)");
                SegmentList();
                Section("앵커 · 봉 (Anchors · Poles)");
                AnchorList();
                PoleList();
                if (data.Shortcuts.Count + data.Bays.Count + data.OpenEdges.Count > 0)
                    EditorGUILayout.HelpBox($"지름길 {data.Shortcuts.Count} · 베이 {data.Bays.Count} · 열린 가장자리 {data.OpenEdges.Count} 개는 그대로 보존합니다(이 창에서는 편집하지 않습니다).", MessageType.None);
                Section("자동 닫힘 (Auto Close)");
                ClosePanel();
                Section("검증 (Check)");
                CheckPanel();
                EditorGUILayout.EndScrollView();
                Section("시주행 · 저장");
                DrivePanel();
                SavePanel();
            }
            if (EditorApplication.isPlaying) EditorGUILayout.HelpBox("Play 중입니다. 끝내면 결과가 이 창에 반영됩니다.", MessageType.Info);
        }

        private static void Section(string title)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        }

        private void FileRow()
        {
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("새 초안", "직선 하나짜리 새 트랙으로 시작합니다")) && MayDiscard("새로 시작"))
                    Replace(TrackData.NewDraft("my-track", "MY TRACK"), "");
                if (GUILayout.Button(new GUIContent("JSON 열기", "트랙 JSON(초안 포함)을 엽니다")) && MayDiscard("열기")) OpenJson();
                if (GUILayout.Button(new GUIContent("트랙 에셋 열기", "TrackDefinition 에셋을 사본으로 엽니다")) && MayDiscard("열기")) OpenAsset();
                if (GUILayout.Button(new GUIContent("씬 뷰 맞추기", "씬 뷰를 트랙 전체에 맞춥니다"), GUILayout.Width(80f))) CircuitScenePreview.Frame();
            }
            string source = SessionState.GetString(SourceKey, "");
            EditorGUILayout.LabelField("출처: " + (source.Length == 0 ? "(새 초안)" : source), EditorStyles.miniLabel);
        }

        // The draft has one slot, so anything that replaces it asks first (Codex review 2026-12-10).
        private bool MayDiscard(string action) =>
            data == null || EditorUtility.DisplayDialog("Circuit Maker", "지금 초안을 바꿉니다. 저장하지 않은 변경은 사라집니다. 계속할까요?", action, "취소");

        private void TrackFields()
        {
            EditorGUI.BeginChangeCheck();
            idText = EditorGUILayout.TextField(new GUIContent("ID", "영문·숫자·_·- 만, 40자까지. 기록·고스트 키와 파일 이름에 쓰입니다."), idText);
            bool idOk = TrackData.IsValidId(idText);
            if (!idOk) EditorGUILayout.HelpBox("ID 는 영문·숫자·_·- 로 1~40자여야 합니다. 고칠 때까지 이전 ID 를 씁니다.", MessageType.Warning);
            string title = EditorGUILayout.TextField(new GUIContent("제목", "레이스 화면에 보이는 이름"), data.Title);
            // A preset this project does not have (a typo, another folder) is kept as written, not turned into "none".
            bool unknownLook = data.LookPreset.Length > 0 && !looks.Contains(data.LookPreset);
            int shownLook = looks.IndexOf(data.LookPreset) + 1;
            int look = EditorGUILayout.Popup(new GUIContent("모습 (Look)", "노면·벽·하늘·조명 프리셋. 장식 씬은 없습니다."), shownLook, lookLabels);
            if (unknownLook)
                EditorGUILayout.HelpBox($"모습 프리셋 '{data.LookPreset}' 을(를) {DataFolder} 에서 찾지 못했습니다. 그대로 두면 시주행은 씬 기본 모습으로 달리고, 봇 1랩 테스트(CustomTrackLapTests)는 실패합니다. 목록에서 고르면 바뀝니다.", MessageType.Warning);
            int laps = EditorGUILayout.IntSlider(new GUIContent("랩 수"), data.LapCount, 1, 20);
            bool open = EditorGUILayout.Toggle(new GUIContent("편도 코스", "끝이 출발선으로 돌아오지 않는 코스"), data.OpenCourse);
            float half = EditorGUILayout.Slider(new GUIContent("도로 반폭 (m)", "기본 도로 폭의 절반. 조각별 끝 반폭이 0 이면 이 값으로 돌아옵니다."), data.RoadHalfWidth, 3f, 12f);
            float runout = data.FinishRunout, runway = data.StartRunway;
            if (open)
            {
                runout = EditorGUILayout.FloatField(new GUIContent("결승 뒤 여유 (m)"), runout);
                runway = EditorGUILayout.FloatField(new GUIContent("출발 뒤 여유 (m)"), runway);
            }
            if (EditorGUI.EndChangeCheck())
            {
                string typed = idText;
                if (idOk) data.Id = idText;
                data.Title = title;
                if (look != shownLook) data.LookPreset = look <= 0 ? "" : looks[look - 1];
                data.LapCount = laps;
                data.OpenCourse = open;
                data.RoadHalfWidth = half;
                data.FinishRunout = runout;
                data.StartRunway = runway;
                Commit();
                // An ID still being typed stays in the field while the track keeps its last valid one.
                if (!idOk) idText = typed;
            }
            EditorGUI.BeginChangeCheck();
            checkpointText = EditorGUILayout.DelayedTextField(new GUIContent("체크포인트", "랩의 비율(0~1 사이, 오름차순)을 쉼표로. 예: 0.25, 0.5, 0.75"), checkpointText);
            if (EditorGUI.EndChangeCheck())
            {
                if (TryParseFloats(checkpointText, out float[] fractions))
                {
                    data.CheckpointFractions = fractions;
                    Commit();
                }
                else Notify("체크포인트를 숫자 목록으로 읽지 못했습니다: '" + checkpointText + "'. 이전 값을 유지합니다.", MessageType.Warning);
            }
            FollowS = EditorGUILayout.ToggleLeft(new GUIContent("조각 길이를 바꾸면 뒤쪽 앵커·봉도 함께 옮기기",
                "켜면 조각을 늘이거나 줄이거나 넣거나 뺄 때 그 뒤에 있는 앵커·봉의 S 를 같은 만큼 옮깁니다. 체크포인트는 비율이라 그대로입니다."), FollowS);
        }

        // ---- segments -----------------------------------------------------------------------------------------------

        private void SegmentList()
        {
            double start = 0d;
            for (int i = 0; i < data.Segments.Count; i++)
            {
                TrackDefinition.Segment segment = data.Segments[i];
                using (new EditorGUILayout.VerticalScope(i == selected ? EditorStyles.helpBox : GUIStyle.none))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Toggle(i == selected, $"{i}", EditorStyles.miniButton, GUILayout.Width(28f)) != (i == selected))
                        {
                            selected = i == selected ? -1 : i;
                            CircuitScenePreview.Show(data, closing, selected);
                        }
                        Kind kind = KindOf(segment);
                        Kind chosen = (Kind)EditorGUILayout.Popup((int)kind, KindLabels, GUILayout.Width(100f));
                        EditorGUILayout.LabelField($"S {start:F1} · {segment.Length:F1} m", EditorStyles.miniLabel, GUILayout.Width(120f));
                        GUILayout.FlexibleSpace();
                        using (new EditorGUI.DisabledScope(i == 0))
                            if (GUILayout.Button("▲", EditorStyles.miniButtonLeft, GUILayout.Width(24f))) { Swap(i, i - 1); return; }
                        using (new EditorGUI.DisabledScope(i == data.Segments.Count - 1))
                            if (GUILayout.Button("▼", EditorStyles.miniButtonMid, GUILayout.Width(24f))) { Swap(i, i + 1); return; }
                        if (GUILayout.Button(new GUIContent("+", "이 조각 뒤에 같은 조각을 하나 더 넣습니다"), EditorStyles.miniButtonMid, GUILayout.Width(24f))) { Insert(i + 1, segment); return; }
                        if (GUILayout.Button(new GUIContent("✕", "이 조각을 뺍니다"), EditorStyles.miniButtonRight, GUILayout.Width(24f))) { Remove(i); return; }
                        if (chosen != kind) { Change(i, start, Default(chosen, segment)); return; }
                    }
                    TrackDefinition.Segment edited = SegmentFields(segment);
                    if (!edited.Equals(segment)) { Change(i, start, edited); return; }
                }
                start += segment.Length;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("끝에 추가:", GUILayout.Width(60f));
                for (int k = 0; k < KindLabels.Length; k++)
                    if (GUILayout.Button(KindLabels[k], EditorStyles.miniButton)) { Insert(data.Segments.Count, Default((Kind)k, null)); return; }
            }
        }

        private static Kind KindOf(TrackDefinition.Segment segment) =>
            segment.IsArc ? Kind.Arc : segment.IsGap ? Kind.Gap : segment.HasBoostZone ? Kind.Boost : segment.Launch > 0f ? Kind.Kicker : Kind.Straight;

        // A new piece of a kind, keeping what it can of `from` (length, grade, width).
        private static TrackDefinition.Segment Default(Kind kind, TrackDefinition.Segment? from)
        {
            float length = from.HasValue && !from.Value.IsArc ? from.Value.RawLength : 30f;
            float grade = from?.EndGrade ?? 0f, width = from?.EndHalfWidth ?? 0f;
            switch (kind)
            {
                case Kind.Arc: return TrackDefinition.Segment.Arc(TrackClosureSolver.DefaultRadius, 90f, grade, width);
                case Kind.Gap: return TrackDefinition.Segment.Gap(6f);
                case Kind.Kicker: return TrackDefinition.Segment.Kicker(Mathf.Max(length, 10f), 0.15f, 0.2f, width);
                case Kind.Boost: return TrackDefinition.Segment.BoostStraight(length, length * 0.5f, grade, width);
                default: return TrackDefinition.Segment.Straight(length, grade, width);
            }
        }

        private static TrackDefinition.Segment SegmentFields(TrackDefinition.Segment segment)
        {
            const float Label = 64f;
            float oldWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Label;
            try
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    switch (KindOf(segment))
                    {
                        case Kind.Arc:
                            float radius = EditorGUILayout.FloatField(new GUIContent("반지름", "m, 20 이상"), segment.Radius);
                            float degrees = EditorGUILayout.FloatField(new GUIContent("각도", "도. + 는 오른쪽, - 는 왼쪽"), segment.Degrees);
                            float grade = EditorGUILayout.FloatField(new GUIContent("끝 경사", "끝의 경사(0.1 = 10%). 최대 0.2"), segment.EndGrade);
                            float width = EditorGUILayout.FloatField(new GUIContent("끝 반폭", "0 이면 기본 반폭"), segment.EndHalfWidth);
                            return TrackDefinition.Segment.Arc(radius, degrees, grade, width);
                        case Kind.Gap:
                            return TrackDefinition.Segment.Gap(EditorGUILayout.FloatField(new GUIContent("길이", "뛰어넘을 거리 m. 앞뒤로 15 m 평지 필요"), segment.RawLength));
                        case Kind.Kicker:
                            float kLength = EditorGUILayout.FloatField(new GUIContent("길이"), segment.RawLength);
                            float kGrade = EditorGUILayout.FloatField(new GUIContent("끝 경사"), segment.EndGrade);
                            float launch = EditorGUILayout.FloatField(new GUIContent("발사", "끝에서 띄우는 세기, 최대 0.5"), segment.Launch);
                            float kWidth = EditorGUILayout.FloatField(new GUIContent("끝 반폭"), segment.EndHalfWidth);
                            return TrackDefinition.Segment.Kicker(kLength, kGrade, launch, kWidth);
                        case Kind.Boost:
                            float bLength = EditorGUILayout.FloatField(new GUIContent("길이"), segment.RawLength);
                            float at = EditorGUILayout.FloatField(new GUIContent("부스트 위치", "조각 시작에서 m"), segment.BoostAt);
                            float bGrade = EditorGUILayout.FloatField(new GUIContent("끝 경사"), segment.EndGrade);
                            float bWidth = EditorGUILayout.FloatField(new GUIContent("끝 반폭"), segment.EndHalfWidth);
                            return TrackDefinition.Segment.BoostStraight(bLength, at, bGrade, bWidth);
                        default:
                            float sLength = EditorGUILayout.FloatField(new GUIContent("길이"), segment.RawLength);
                            float sGrade = EditorGUILayout.FloatField(new GUIContent("끝 경사", "끝의 경사(0.1 = 10%). 최대 0.2"), segment.EndGrade);
                            float sWidth = EditorGUILayout.FloatField(new GUIContent("끝 반폭", "0 이면 기본 반폭"), segment.EndHalfWidth);
                            return TrackDefinition.Segment.Straight(sLength, sGrade, sWidth);
                    }
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = oldWidth;
            }
        }

        private void Change(int index, double start, TrackDefinition.Segment next)
        {
            float delta = next.Length - data.Segments[index].Length;
            data.Segments[index] = next;
            if (delta != 0f) Follow(start + next.Length - delta, delta);
            selected = index;
            Commit();
        }

        private void Insert(int index, TrackDefinition.Segment segment)
        {
            Follow(StartOf(index), segment.Length);
            data.Segments.Insert(index, segment);
            selected = index;
            Commit();
        }

        private void Remove(int index)
        {
            if (data.Segments.Count == 1)
            {
                Notify("마지막 조각은 뺄 수 없습니다.", MessageType.Warning);
                return;
            }
            double start = StartOf(index);
            float length = data.Segments[index].Length;
            data.Segments.RemoveAt(index);
            Follow(start + length, -length);
            selected = -1;
            Commit();
        }

        // Moving a piece keeps every S where it was: what follows it is laid elsewhere, so the check says what moved off.
        private void Swap(int a, int b)
        {
            (data.Segments[a], data.Segments[b]) = (data.Segments[b], data.Segments[a]);
            selected = b;
            Commit();
        }

        private double StartOf(int index)
        {
            double s = 0d;
            for (int i = 0; i < index; i++) s += data.Segments[i].Length;
            return s;
        }

        // Q2-a: anchors and poles at or past `from` move by delta when the toggle is on.
        private void Follow(double from, float delta)
        {
            if (!FollowS || delta == 0f) return;
            const double Slack = 1e-3;
            for (int i = 0; i < data.Anchors.Count; i++)
            {
                TrackDefinition.Anchor a = data.Anchors[i];
                if (a.S >= from - Slack) data.Anchors[i] = new TrackDefinition.Anchor(a.S + delta, a.Offset, a.Height);
            }
            for (int i = 0; i < data.Poles.Count; i++)
            {
                TrackDefinition.Pole p = data.Poles[i];
                if (p.S >= from - Slack) data.Poles[i] = new TrackDefinition.Pole(p.S + delta, p.Offset, p.Reach);
            }
        }

        // ---- anchors and poles --------------------------------------------------------------------------------------

        private void AnchorList()
        {
            EditorGUILayout.LabelField($"그래플 앵커 {data.Anchors.Count} / 씬 풀 {TrackReport.SceneAnchorPool}", EditorStyles.miniBoldLabel);
            for (int i = 0; i < data.Anchors.Count; i++)
            {
                TrackDefinition.Anchor a = data.Anchors[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    float s = Small("S", "랩 시작에서 m (틈 위)", a.S);
                    float offset = Small("옆", "중심선 오른쪽 m", a.Offset);
                    float height = Small("높이", "노면 위 m, 1 이상", a.Height);
                    bool remove = GUILayout.Button("✕", EditorStyles.miniButton, GUILayout.Width(24f));
                    if (remove) { data.Anchors.RemoveAt(i); Commit(); return; }
                    if (EditorGUI.EndChangeCheck()) { data.Anchors[i] = new TrackDefinition.Anchor(s, offset, height); Commit(); return; }
                }
            }
            if (GUILayout.Button(new GUIContent("앵커 추가", "선택한 조각(없으면 첫 틈)의 가운데 위 10 m 에 놓습니다"), EditorStyles.miniButton))
            {
                data.Anchors.Add(new TrackDefinition.Anchor((float)PlaceS(true), 0f, 10f));
                Commit();
            }
        }

        private void PoleList()
        {
            EditorGUILayout.LabelField($"추가 봉 {data.Poles.Count} (곡선 중심의 봉은 자동)", EditorStyles.miniBoldLabel);
            for (int i = 0; i < data.Poles.Count; i++)
            {
                TrackDefinition.Pole p = data.Poles[i];
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    float s = Small("S", "랩 시작에서 m", p.S);
                    float offset = Small("옆", "중심선 오른쪽 m (도로 폭 안)", p.Offset);
                    float reach = Small("닿는 거리", "2~40 m", p.Reach);
                    bool remove = GUILayout.Button("✕", EditorStyles.miniButton, GUILayout.Width(24f));
                    if (remove) { data.Poles.RemoveAt(i); Commit(); return; }
                    if (EditorGUI.EndChangeCheck()) { data.Poles[i] = new TrackDefinition.Pole(s, offset, reach); Commit(); return; }
                }
            }
            if (GUILayout.Button(new GUIContent("봉 추가", "선택한 조각(없으면 첫 조각)의 가운데에 놓습니다"), EditorStyles.miniButton))
            {
                data.Poles.Add(new TrackDefinition.Pole((float)PlaceS(false), 0f, 12f));
                Commit();
            }
        }

        private static float Small(string label, string tooltip, float value)
        {
            float old = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 52f;
            value = EditorGUILayout.FloatField(new GUIContent(label, tooltip), value);
            EditorGUIUtility.labelWidth = old;
            return value;
        }

        // The middle of the selected piece, else (for an anchor) of the first gap, else of the first piece.
        private double PlaceS(bool overGap)
        {
            int index = selected;
            if (index < 0 && overGap) index = data.Segments.FindIndex(x => x.IsGap);
            if (index < 0) index = 0;
            return StartOf(index) + data.Segments[index].Length * 0.5;
        }

        // ---- closing and checks -------------------------------------------------------------------------------------

        private void ClosePanel()
        {
            if (data.OpenCourse)
            {
                EditorGUILayout.LabelField("편도 코스는 닫지 않습니다.", EditorStyles.miniLabel);
                return;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                closeRadius = EditorGUILayout.FloatField(new GUIContent("곡선 반지름", "닫는 곡선의 반지름 m (20 이상)"), closeRadius);
                if (GUILayout.Button(new GUIContent("닫힘 제안", "끝에서 출발선까지 직선·곡선으로 잇는 조각을 계산해 점선으로 보여 줍니다"), GUILayout.Width(80f)))
                {
                    closingWarnings.Clear();
                    if (TrackClosureSolver.TrySolve(data, closeRadius, out List<TrackDefinition.Segment> pieces, out string error, closingWarnings))
                    {
                        closing = pieces;
                        double length = 0d;
                        foreach (TrackDefinition.Segment piece in pieces) length += piece.Length;
                        closingMessage = pieces.Count == 0 ? "이미 닫혀 있습니다." : $"조각 {pieces.Count}개, {length:F1} m 로 닫힙니다. 씬 뷰의 점선을 확인하고 '적용' 하세요.";
                    }
                    else
                    {
                        closing = null;
                        closingMessage = "닫지 못했습니다: " + error;
                    }
                    CircuitScenePreview.Show(data, closing, selected);
                }
            }
            if (string.IsNullOrEmpty(closingMessage)) return;
            EditorGUILayout.HelpBox(closingMessage, closing == null ? MessageType.Warning : MessageType.Info);
            foreach (string warning in closingWarnings) EditorGUILayout.HelpBox("주의: " + warning, MessageType.Warning);
            if (closing == null || closing.Count == 0) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("적용"))
                {
                    data.Segments.AddRange(closing);
                    closingMessage = null;
                    closingWarnings.Clear();
                    Commit();
                }
                if (GUILayout.Button("취소"))
                {
                    closing = null;
                    closingMessage = null;
                    closingWarnings.Clear();
                    CircuitScenePreview.Show(data, null, selected);
                }
            }
        }

        private void CheckPanel()
        {
            string status = Fact("status");
            MessageType type = status == "ok" ? (LaunchReady ? MessageType.Info : MessageType.Warning) : status == "draft" ? MessageType.Warning : MessageType.Error;
            string headline = status == "ok" ? (LaunchReady ? "달릴 수 있습니다." : "트랙은 맞지만 레이스 씬이 받지 않습니다.") :
                status == "draft" ? "아직 초안입니다(검증 통과 전)." : "형식 오류가 있습니다.";
            string verified = Verified ? "완주 검증됨 (hash " + data.VerifiedHash + ")" : "미검증";
            EditorGUILayout.HelpBox($"{headline}  ·  {verified}", type);
            if (!string.IsNullOrEmpty(CircuitScenePreview.LayoutError))
                EditorGUILayout.HelpBox("미리보기: " + CircuitScenePreview.LayoutError, MessageType.Warning);
            EditorGUILayout.SelectableLabel(report, EditorStyles.helpBox, GUILayout.Height(EditorStyles.helpBox.CalcHeight(new GUIContent(report), position.width - 30f)));
        }

        // ---- drive and save -----------------------------------------------------------------------------------------

        private void DrivePanel()
        {
            if (runners.Count == 0)
            {
                EditorGUILayout.HelpBox($"{DataFolder} 에 러너(RunnerProfile) 에셋이 없어 시주행할 수 없습니다.", MessageType.Error);
                return;
            }
            runnerIndex = EditorGUILayout.Popup(new GUIContent("러너", "시주행할 러너"), Mathf.Clamp(runnerIndex, 0, runners.Count - 1), runnerLabels);
            using (new EditorGUI.DisabledScope(!LaunchReady))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("시주행 ▶", "혼자 타임어택으로 달립니다. 완주하면 완주 검증됩니다. 기록·고스트는 남기지 않습니다."), GUILayout.Height(28f)))
                    Drive(false);
                if (GUILayout.Button(new GUIContent("봇 1랩 검증 ▶", "봇이 1랩을 돕니다. 완주하면 완주 검증됩니다. 기록·고스트는 남기지 않습니다."), GUILayout.Height(28f)))
                    Drive(true);
            }
            if (!LaunchReady) EditorGUILayout.LabelField("검증을 통과해야 시주행할 수 있습니다: " + Fact("error"), EditorStyles.wordWrappedMiniLabel);
            string outcome = SessionState.GetString(OutcomeKey, "");
            if (outcome.Length > 0) EditorGUILayout.LabelField("지난 주행: " + outcome, EditorStyles.wordWrappedMiniLabel);
        }

        private void Drive(bool bot)
        {
            SessionState.SetString(DriveJsonKey, TrackCodec.ToJson(data, false));
            SessionState.SetBool(DriveBotKey, bot);
            SessionState.SetString(DriveRunnerKey, AssetDatabase.GetAssetPath(runners[runnerIndex]));
            SessionState.EraseString(OutcomeKey);
            EditorRaceLaunch.Request(Launcher, this);
        }

        private void SavePanel()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("초안 JSON 저장", "닫히지 않았거나 검증 전이어도 저장합니다(완주 검증 표시는 빼고)."))) SaveJson(false);
                using (new EditorGUI.DisabledScope(!(Verified && LaunchReady)))
                    if (GUILayout.Button(new GUIContent("확정 JSON 저장", "검증을 통과하고 지금 내용으로 완주 검증된 트랙만 저장합니다."))) SaveJson(true);
                using (new EditorGUI.DisabledScope(Fact("status") != "ok"))
                    if (GUILayout.Button(new GUIContent("트랙 에셋 저장", "TrackDefinition 에셋(.asset)으로 저장합니다. 완주 검증 표시는 에셋에 남지 않습니다."))) SaveAsset();
            }
            using (new EditorGUI.DisabledScope(!LaunchReady))
                if (GUILayout.Button(new GUIContent("게임 트랙 목록으로 내보내기",
                        "게임 로비의 트랙 목록에 넣습니다(" + CustomTrackFiles.Player.Folder + "). 완주 검증된 트랙은 봇전도, 미검증 트랙은 타임어택만 열립니다.")))
                    ExportToGame();
        }

        // Writes the draft where the game's lobby lists custom tracks (CustomTrackFiles.Player, 2-A). Kept verified only
        // when this very content was finished; otherwise the lobby opens it for time attack only (Q1-a).
        private void ExportToGame()
        {
            TrackData copy = data.Clone();
            bool verified = Verified;
            if (!verified)
            {
                copy.AuthorVerified = false;
                copy.VerifiedHash = "";
            }
            CustomTrackFiles files = CustomTrackFiles.Player;
            string path = files.PathOf(copy.Id);
            if (File.Exists(path) && !EditorUtility.DisplayDialog("게임 트랙 덮어쓰기",
                    $"게임 트랙 목록에 id '{copy.Id}' 가 이미 있습니다.\n{path}\n\n덮어쓰면 내용이 바뀐 트랙은 기록·고스트가 새로 시작합니다. 덮어쓸까요?", "덮어쓰기", "취소"))
                return;
            try
            {
                files.Save(copy);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)
            {
                // Save leaves the old file as it was; the export is reported failed, with the reason.
                Notify("게임 목록으로 내보내지 못했습니다: " + e.Message, MessageType.Error);
                Debug.LogError($"CircuitMakerWindow: could not export {copy.Id} to {path}: {e.Message}", this);
                return;
            }
            Notify((verified ? "완주 검증된 트랙으로" : "미검증 트랙으로(타임어택만)") + " 게임 목록에 내보냈습니다: " + path, MessageType.Info);
            Debug.Log($"CircuitMakerWindow: exported {(verified ? "verified" : "unverified")} track {copy.Id} to {path} (hash {Fact("hash")}).", this);
        }

        private void OpenJson()
        {
            string path = EditorUtility.OpenFilePanel("트랙 JSON 열기", TrackReport.CustomTracksFolder, "json");
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                TrackData opened = TrackCodec.ParseJson(File.ReadAllText(path));
                Replace(opened, ProjectRelative(path));
                Notify("열었습니다: " + ProjectRelative(path), MessageType.Info);
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException || e is IOException)
            {
                Notify("JSON 을 열지 못했습니다: " + e.Message, MessageType.Error);
                Debug.LogError("CircuitMakerWindow: could not open " + path + ": " + e.Message, this);
            }
        }

        private void OpenAsset()
        {
            string path = EditorUtility.OpenFilePanel("트랙 에셋 열기", DataFolder, "asset");
            if (string.IsNullOrEmpty(path)) return;
            string relative = ProjectRelative(path);
            var definition = AssetDatabase.LoadAssetAtPath<TrackDefinition>(relative);
            if (definition == null)
            {
                Notify(relative + " 은(는) TrackDefinition 에셋이 아닙니다(프로젝트 안의 에셋만 열 수 있습니다).", MessageType.Error);
                return;
            }
            string id = TrackData.IsValidId(definition.name) ? definition.name : "track";
            string suffix = definition.name.StartsWith("Circuit_", StringComparison.Ordinal) ? definition.name.Substring("Circuit_".Length) : "";
            string look = looks.Contains("TrackLook_" + suffix) ? "TrackLook_" + suffix : "";
            Replace(TrackCodec.FromDefinition(definition, id, definition.name, look), relative);
            Notify(IsBuiltIn(relative)
                ? "내장 트랙을 사본으로 열었습니다. 저장은 기본으로 새 파일에 합니다(내장 트랙을 덮으면 장식과 지문 테스트가 깨집니다)."
                : "열었습니다: " + relative, IsBuiltIn(relative) ? MessageType.Warning : MessageType.Info);
        }

        private void SaveJson(bool verified)
        {
            TrackData copy = data.Clone();
            if (!verified)
            {
                copy.AuthorVerified = false;
                copy.VerifiedHash = "";
            }
            string path = EditorUtility.SaveFilePanelInProject(verified ? "확정 JSON 저장" : "초안 JSON 저장", data.Id, "json",
                "트랙 JSON 을 저장할 곳", TrackReport.CustomTracksFolder);
            if (string.IsNullOrEmpty(path)) return;
            File.WriteAllText(path, TrackCodec.ToJson(copy), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(path);
            SessionState.SetString(SourceKey, path);
            Notify((verified ? "확정 JSON" : "초안 JSON") + " 을 저장했습니다: " + path, MessageType.Info);
            Debug.Log($"CircuitMakerWindow: saved {(verified ? "verified" : "draft")} JSON {path} (hash {Fact("hash")}).", this);
        }

        private void SaveAsset()
        {
            string source = SessionState.GetString(SourceKey, "");
            string folder = source.EndsWith(".asset", StringComparison.Ordinal) && !IsBuiltIn(source) ? Path.GetDirectoryName(source) : DataFolder;
            string path = EditorUtility.SaveFilePanelInProject("트랙 에셋 저장", "Circuit_" + data.Id, "asset", "TrackDefinition 에셋을 저장할 곳", folder);
            if (string.IsNullOrEmpty(path)) return;
            if (IsBuiltIn(path) && !EditorUtility.DisplayDialog("내장 트랙 덮어쓰기",
                    path + " 은(는) 내장 트랙입니다. 덮으면 장식 배치와 서킷 지문 테스트가 깨질 수 있습니다. 정말 덮어쓸까요?", "덮어쓰기", "취소"))
                return;
            try
            {
                ChainRushCircuitSceneBuilder.SaveTrack(path, data.Title, data.Segments.ToArray(), data.Poles.ToArray(), data.CheckpointFractions,
                    data.LapCount, data.RoadHalfWidth, data.Shortcuts.ToArray(), data.Bays.ToArray(), data.OpenCourse, data.FinishRunout,
                    data.StartRunway, data.OpenEdges.ToArray(), data.Anchors.ToArray(), data.StartSlots, data.RoadThickness);
            }
            catch (InvalidOperationException e)
            {
                Notify("에셋으로 저장하지 못했습니다: " + e.Message, MessageType.Error);
                Debug.LogError("CircuitMakerWindow: could not save " + path + ": " + e.Message, this);
                return;
            }
            SessionState.SetString(SourceKey, path);
            Notify("트랙 에셋을 저장했습니다: " + path + " (완주 검증 표시는 JSON 에만 남습니다)", MessageType.Info);
        }

        // Paths on Windows ignore case, and so does the asset lookup SaveTrack makes (Codex review 2026-12-10).
        private static bool IsBuiltIn(string path)
        {
            foreach (string builtIn in BuiltIn)
                if (string.Equals(builtIn, path, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static string ProjectRelative(string path)
        {
            string full = Path.GetFullPath(path).Replace('\\', '/');
            string root = Path.GetFullPath(".").Replace('\\', '/') + "/";
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full.Substring(root.Length) : full;
        }

        private static string JoinFloats(float[] values)
        {
            if (values == null) return "";
            var parts = new string[values.Length];
            for (int i = 0; i < values.Length; i++) parts[i] = values[i].ToString("0.###", CultureInfo.InvariantCulture);
            return string.Join(", ", parts);
        }

        private static bool TryParseFloats(string text, out float[] values)
        {
            string[] parts = text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            values = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]) || float.IsNaN(values[i]) || float.IsInfinity(values[i]))
                    return false;
            return true;
        }

        // ---- the drive in play mode (static: it outlives the window and the domain reload) ---------------------------

        private static TrackDefinition driveTrack;
        private static string driveHash;
        private static bool driveBot;
        private static ChainRushGame driveGame;
        private static CircuitRace driveCircuit;
        private static double nextLookup;

        [InitializeOnLoadMethod]
        private static void RegisterDrive()
        {
            EditorRaceLaunch.Register(Launcher, LaunchDrive);
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        // Runs once play mode has entered the lobby (EditorRaceLaunch): the race scene with this track, no decoration.
        private static void LaunchDrive()
        {
            string json = SessionState.GetString(DriveJsonKey, "");
            var runner = AssetDatabase.LoadAssetAtPath<RunnerProfile>(SessionState.GetString(DriveRunnerKey, ""));
            if (json.Length == 0 || runner == null)
            {
                Debug.LogError("CircuitMakerWindow: the test drive request could not be read back (the runner asset moved?); nothing was launched.");
                return;
            }
            TrackData data;
            try
            {
                data = TrackCodec.ParseJson(json);
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException)
            {
                Debug.LogError("CircuitMakerWindow: the test drive track does not parse; nothing was launched: " + e.Message);
                return;
            }
            driveBot = SessionState.GetBool(DriveBotKey, false);
            ulong hash = TrackHash.Compute(data);
            driveHash = TrackHash.ToHex(hash);
            // Records and ghosts would be kept under the original's key, so a one-lap bot copy carries that name too.
            TrackData raced = data;
            if (driveBot)
            {
                raced = data.Clone();
                raced.LapCount = 1;
            }
            if (!TrackDefinition.TryFromData(raced, TrackHash.CustomKey(data.Id, hash), out TrackDefinition track, out string error))
            {
                Debug.LogError("CircuitMakerWindow: the test drive track does not validate; nothing was launched: " + error);
                return;
            }
            if (!TrackReport.IsLaunchReady(track, out string notReady))
            {
                UnityEngine.Object.Destroy(track);
                Debug.LogError("CircuitMakerWindow: the race scene would refuse this track; nothing was launched: " + notReady);
                return;
            }
            TrackLook look = null;
            if (data.LookPreset.Length > 0)
            {
                look = AssetDatabase.LoadAssetAtPath<TrackLook>(DataFolder + "/" + data.LookPreset + ".asset");
                if (look == null) Debug.LogWarning($"CircuitMakerWindow: no TrackLook named {data.LookPreset} in {DataFolder}; driving with the scene's own look.");
            }
            // Play mode must have started in the lobby (EditorRaceLaunch); it is left untouched and unloaded with its scene,
            // so its choices and saved runner stay as they were.
            if (EditorRaceLaunch.FindLobby() == null)
            {
                UnityEngine.Object.Destroy(track);
                return;
            }
            driveTrack = track;
            driveGame = null;
            driveCircuit = null;
            nextLookup = 0d;
            RaceLaunch.Request(new RaceSetup(track, data.Title, "", RaceMode.Single, SpeedClass.Fast, runner, look, keepRecord: false));
            SceneManager.LoadScene(RaceLaunch.RaceScene);
            EditorApplication.update -= WatchDrive;
            EditorApplication.update += WatchDrive;
            Debug.Log($"CircuitMakerWindow: {(driveBot ? "bot lap" : "test drive")} on {track.name} (hash {driveHash}); no record or ghost is kept.");
        }

        // Each editor frame of the drive: finds the race (again after a restart), hands the bot the controls, and keeps
        // the first finish or fall.
        private static void WatchDrive()
        {
            if (!EditorApplication.isPlaying || driveTrack == null)
            {
                EditorApplication.update -= WatchDrive;
                return;
            }
            if (driveGame == null)
            {
                // Looked up a few times a second, not every editor frame, while the race is not there yet.
                if (EditorApplication.timeSinceStartup < nextLookup) return;
                nextLookup = EditorApplication.timeSinceStartup + 0.25d;
                if (!FindRace()) return;
            }
            if (driveGame.HasFinished)
            {
                Record("finished", driveCircuit.Laps.TotalTicks);
                EditorApplication.update -= WatchDrive;
            }
            else if (driveGame.HasFailed && SessionState.GetString(OutcomeKey, "").Length == 0)
            {
                Record("fell", 0);
                if (driveBot) EditorApplication.update -= WatchDrive;
            }
        }

        private static bool FindRace()
        {
            Scene scene = SceneManager.GetSceneByName(RaceLaunch.RaceScene);
            if (!scene.isLoaded) return false;
            RaceAssembler assembler = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                assembler = root.GetComponentInChildren<RaceAssembler>(true);
                if (assembler != null) break;
            }
            if (assembler == null || !assembler.IsLaunched) return false;
            if (assembler.Setup.Track != driveTrack)
            {
                Debug.Log("CircuitMakerWindow: another race was launched; the Circuit Maker stops watching this play session.");
                EditorApplication.update -= WatchDrive;
                return false;
            }
            ChainRushGame game = null;
            RunnerMotor player = null;
            CircuitRace circuit = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (game == null) game = root.GetComponentInChildren<ChainRushGame>(true);
                if (player == null) player = root.GetComponentInChildren<RunnerMotor>(true);
                if (circuit == null) circuit = root.GetComponentInChildren<CircuitRace>(true);
            }
            if (game == null || player == null || circuit == null)
            {
                Debug.LogError("CircuitMakerWindow: the race scene has no ChainRushGame, RunnerMotor or CircuitRace; the drive is not watched.");
                EditorApplication.update -= WatchDrive;
                return false;
            }
            // The bot takes over once the race is assembled (the count-in then starts the run with it); after a restart the
            // new race's game is found and handed to a new bot the same way.
            if (driveBot)
            {
                if (!game.IsCountingDown && !game.IsRunning) return false;
                game.SetInputSource(new CircuitBot(game, player, player.GetComponent<GrappleController>(), circuit));
            }
            driveGame = game;
            driveCircuit = circuit;
            return true;
        }

        private static void Record(string what, int ticks)
        {
            string by = driveBot ? "봇 1랩" : "시주행";
            string text = what == "finished" ? $"{by} 완주 — {Ticks.ToSeconds(ticks):F2} 초 ({ticks} ticks), hash {driveHash}" : $"{by} 중 추락 — hash {driveHash}";
            SessionState.SetString(OutcomeKey, (what == "finished" ? "finished|" : "fell|") + driveHash + "|" + text);
            Debug.Log("CircuitMakerWindow: " + text);
        }

        // Back in edit mode: the drive's track goes, and a finish on the track as it still is marks the draft verified.
        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.update -= WatchDrive;
            if (driveTrack != null) UnityEngine.Object.DestroyImmediate(driveTrack);
            driveTrack = null;
            driveGame = null;
            driveCircuit = null;
            string outcome = SessionState.GetString(OutcomeKey, "");
            if (outcome.Length == 0) return;
            string[] parts = outcome.Split(new[] { '|' }, 3);
            SessionState.SetString(OutcomeKey, parts.Length == 3 ? parts[2] : outcome);
            if (parts.Length != 3 || parts[0] != "finished") return;
            string draftJson = SessionState.GetString(DraftKey, "");
            TrackData draft;
            try
            {
                draft = TrackCodec.ParseJson(draftJson);
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException)
            {
                Debug.LogError("CircuitMakerWindow: the finish could not be marked; the draft does not parse: " + e.Message);
                return;
            }
            string current = TrackHash.ToHex(TrackHash.Compute(draft));
            if (current != parts[1])
            {
                Debug.LogWarning($"CircuitMakerWindow: the draft changed during the drive (hash {current}, driven {parts[1]}); it is not marked verified.");
                return;
            }
            draft.AuthorVerified = true;
            draft.VerifiedHash = current;
            SessionState.SetString(DraftKey, TrackCodec.ToJson(draft));
            SessionState.SetInt(RevisionKey, SessionState.GetInt(RevisionKey, 0) + 1);
            Debug.Log($"CircuitMakerWindow: the draft is marked verified (hash {current}).");
        }
    }
}
