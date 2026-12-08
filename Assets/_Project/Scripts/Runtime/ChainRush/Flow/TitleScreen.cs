using System;
using ProtoHarness.ChainRush.Audio;
using ProtoHarness.ChainRush.Flow.Lobby;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using ProtoHarness.ChainRush.Visuals;

namespace ProtoHarness.ChainRush.Flow
{
    // The entry scene: the game's name, and Enter (or a click) into the lobby. Drawn like ChainRushHud (OnGUI,
    // a 1600 x 900 canvas scaled to the screen, Malgun Gothic). The logo follows KartRider's title (user 2026-10-21): a
    // big slanted name crossed by speed stripes over a checker band, and a pulsing start button; the top right names the
    // version and the build. The right-hand middle shows a runner as the lobby's preview draws it (user 2026-12-08), with
    // its name between two arrows. It opens on the last launched runner (the first when none is stored) in that runner's
    // lobby colors, so the title looks like the lobby it opens; every AutoCycleSeconds, or on ←/→ or an arrow, it moves
    // to the next runner, easing to its colors as the lobby does. Looking through runners here stores nothing.
    public sealed class TitleScreen : MonoBehaviour
    {
        // Not the Player Settings bundle version (ProjectSettings is off limits, CLAUDE.md §0); raised by hand to match
        // the milestone tag (user 2026-10-29).
        public const string Version = "0.7.1";
        // The lobby's runners, in the lobby's order: the title opens on the last launched one and shows them in turn.
        [SerializeField] private RunnerProfile[] runners;
        private static readonly Color LogoShadow = new Color(LobbyView.Ink.r, LobbyView.Ink.g, LobbyView.Ink.b, .18f);
        private static readonly Color CheckerDark = new Color(LobbyView.Ink.r, LobbyView.Ink.g, LobbyView.Ink.b, .85f);
        private static readonly Color CheckerLight = new Color(LobbyView.Ink.r, LobbyView.Ink.g, LobbyView.Ink.b, .08f);
        // The stripes' lean in degrees about z; with OnGUI's y pointing down, negative raises the right end.
        private const float StripeAngle = -9f;
        private const int CheckerSize = 14, CheckerColumns = 34;
        // The runner preview, centred on the backdrop's wide stripe; its texture is drawn at twice the title's units,
        // cleared to transparent so the stripes show around the runner.
        private const float PreviewSize = 520f, PreviewRight = 610f, PreviewMinTop = 120f;
        private const int PreviewTextureScale = 2;
        private static readonly Color PreviewBackground = new Color(0, 0, 0, 0);
        private const float NameBadgeWidth = 360f, NameBadgeHeight = 56f, NameBadgeGap = 12f, ArrowWidth = 64f;
        private const float AutoCycleSeconds = 5f;
        private GUIStyle small;
        private GUIStyle title;
        private GUIStyle button;
        private GUIStyle accentTitle;
        private GUIStyle brand;
        private GUIStyle versionLabel;
        private GUIStyle buildLabel;
        private string versionText;
        private string buildText;
        private Font font;
        private Font displayFont;
        private GUIStyle runnerName;
        private GUIStyle arrow;
        // Per runner its name, and the two arrows, made once: OnGUI's string overloads would make a string per call.
        private GUIContent[] runnerNames;
        private readonly GUIContent previousArrow = new GUIContent("◀");
        private readonly GUIContent nextArrow = new GUIContent("▶");
        private readonly GUIContent noDesign = new GUIContent("디자인 없음");
        private bool leaving;
        private int runnerIndex;
        private RunnerProfile runner;
        private RunnerPreview preview;
        private float nextCycle;
        private NightUi.Palette palette;
        // What OnGUI draws with: the backdrop's wide and inner stripes, their bounce and the accent.
        private readonly LobbyView.ColorTransition colors = new LobbyView.ColorTransition();

        // "TEST BUILD" in the editor and development builds, "RELEASE" in a release build.
        public static string BuildName => Debug.isDebugBuild ? "TEST BUILD" : "RELEASE";

        // The runner shown, whose lobby colors the title draws in or eases to (null if a runner was missing or invalid).
        public RunnerProfile Runner => runner;
        // The colors drawn: the backdrop's wide stripe (the runner's LobbyColor), its inner stripe (LobbyStripeColor) and
        // the accent of the logo's RUSH, the version tag, the speed stripes and the card (LobbyAccentColor). Between
        // runners they are on the way from one runner's to the next's.
        public Color BackdropStripe => colors.Stripe;
        public Color BackdropInnerStripe => colors.Inner;
        public Color Accent => colors.Accent;

        private void Awake()
        {
            // The game starts here, so the stored screen settings take effect here (ScreenOptions).
            ScreenOptions.Apply(GameSettings.Player);
            if (runners == null || runners.Length == 0)
            {
                Debug.LogError("TitleScreen: at least one runner is required. Assign the lobby's runners in the inspector.", this);
                enabled = false;
                return;
            }
            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i] == null)
                {
                    Debug.LogError($"TitleScreen: runner {i} is missing.", this);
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
            // The lobby's store, so a test's store (LobbyMenu.DefaultSettings) is read here too.
            runnerIndex = LobbyMenu.LastRunnerIndex(runners, LobbyMenu.DefaultSettings ?? GameSettings.Player, this);
            runner = runners[runnerIndex];
            colors.Advance(runnerIndex, runner, Time.unscaledTime);
            palette = LobbyView.CreateBrightPalette(colors.Accent);
            var looks = new GameObject[runners.Length];
            runnerNames = new GUIContent[runners.Length];
            for (int i = 0; i < runners.Length; i++)
            {
                looks[i] = runners[i].Look;
                runnerNames[i] = new GUIContent(runners[i].DisplayName);
            }
            int textureSize = (int)PreviewSize * PreviewTextureScale;
            try
            {
                preview = new RunnerPreview(looks, textureSize, textureSize, PreviewBackground);
            }
            catch (ArgumentException e)
            {
                // A look with nothing to draw: the title stops, as the lobby does (LobbyMenu.Awake).
                Debug.LogException(e, this);
                enabled = false;
                return;
            }
            preview.Show(runnerIndex);
            nextCycle = Time.unscaledTime + AutoCycleSeconds;
        }

        // The preview's camera draws only while the title does: a title switched off (or stopped by a font it could
        // not make) leaves no camera rendering into a texture nobody shows.
        private void OnEnable() => preview?.Show(runnerIndex);
        private void OnDisable() => preview?.Hide();

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame) Enter();
                else if (keyboard.leftArrowKey.wasPressedThisFrame) StepRunner(-1);
                else if (keyboard.rightArrowKey.wasPressedThisFrame) StepRunner(1);
            }
            float now = Time.unscaledTime;
            if (runners.Length > 1 && now >= nextCycle) Show(runnerIndex + 1, now);
            if (colors.Advance(runnerIndex, runner, now))
            {
                palette.SetAccent(colors.Accent, Color.Lerp(Color.white, colors.Accent, .16f));
                if (accentTitle != null) accentTitle.normal.textColor = colors.Accent;
            }
        }

        // Shows the runner delta places on (wrapping), with the move sound, and restarts the wait for the next automatic
        // change. Does not store the runner: the lobby still opens on the last launched one. Ignored once leaving.
        public void StepRunner(int delta)
        {
            if (preview == null) throw new InvalidOperationException("TitleScreen: the title did not wake with its runners.");
            if (leaving) return;
            UiSound.Play(UiSound.Cue.Move);
            Show(runnerIndex + delta, Time.unscaledTime);
        }

        private void Show(int index, float now)
        {
            runnerIndex = (index % runners.Length + runners.Length) % runners.Length;
            runner = runners[runnerIndex];
            preview.Show(runnerIndex);
            nextCycle = now + AutoCycleSeconds;
        }

        // Goes on to the lobby.
        public void Enter()
        {
            if (leaving) return;
            leaving = true;
            UiSound.Play(UiSound.Cue.Confirm);
            SceneManager.LoadScene(RaceLaunch.LobbyScene);
        }

        private GUIStyle Style(int size, Color color, FontStyle weight = FontStyle.Normal) => NightUi.Style(font, size, color, weight);

        private void InitializeStyles()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 24);
            displayFont = NightUi.DisplayFont();
            if (font == null || displayFont == null)
            {
                Debug.LogError("TitleScreen: could not create the font.", this);
                enabled = false;
                return;
            }
            small = Style(15, LobbyView.Muted);
            title = NightUi.Style(displayFont, 160, LobbyView.Ink, FontStyle.BoldAndItalic);
            accentTitle = NightUi.Style(displayFont, 160, colors.Accent, FontStyle.BoldAndItalic);
            brand = NightUi.Style(displayFont, 34, LobbyView.Ink, FontStyle.BoldAndItalic);
            button = Style(26, NightUi.Background, FontStyle.Bold);
            button.alignment = TextAnchor.MiddleCenter;
            versionLabel = NightUi.Style(displayFont, 20, LobbyView.Ink, FontStyle.Bold);
            versionLabel.alignment = TextAnchor.MiddleLeft;
            buildLabel = NightUi.Style(displayFont, 16, LobbyView.Gold, FontStyle.Bold);
            buildLabel.alignment = TextAnchor.MiddleRight;
            runnerName = NightUi.Style(displayFont, 30, LobbyView.Ink, FontStyle.BoldAndItalic);
            runnerName.alignment = TextAnchor.MiddleCenter;
            arrow = Style(24, LobbyView.Ink, FontStyle.Bold);
            arrow.alignment = TextAnchor.MiddleCenter;
            versionText = "v" + Version;
            buildText = BuildName;
        }

        // Draws a block leaning StripeAngle degrees about pivot (all in the title's units).
        private static void Stripe(Matrix4x4 canvas, Vector2 pivot, Rect rect, Color color)
        {
            GUI.matrix = canvas * Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, StripeAngle), Vector3.one)
                * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
            NightUi.Block(rect, color);
            GUI.matrix = canvas;
        }

        // A checkered flag band, two rows deep.
        private static void Checker(float x, float y)
        {
            for (int row = 0; row < 2; row++)
                for (int column = 0; column < CheckerColumns; column++)
                    NightUi.Block(new Rect(x + column * CheckerSize, y + row * CheckerSize, CheckerSize, CheckerSize),
                        (row + column) % 2 == 0 ? CheckerDark : CheckerLight);
        }

        private void OnGUI()
        {
            if (small == null) InitializeStyles();
            if (!enabled) return;
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            Matrix4x4 canvas = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.matrix = canvas;
            Color accent = colors.Accent;
            if (Event.current.type == EventType.Repaint)
                LobbyView.DrawBackdrop(width, height, colors.Stripe, colors.Inner, colors.StripeScale);
            GUI.Label(new Rect(64, 38, 500, 52), "CHAIN RUSH", brand);

            // Version and build, top right.
            var tag = new Rect(width - 324, 40, 260, 44);
            NightUi.Card(tag, palette: palette);
            NightUi.Block(new Rect(tag.x, tag.y, 4, tag.height), accent);
            GUI.Label(new Rect(tag.x + 20, tag.y, 110, tag.height), versionText, versionLabel);
            GUI.Label(new Rect(tag.x + 110, tag.y, tag.width - 128, tag.height), buildText, buildLabel);

            // Speed stripes behind the logo, leaning up to the right.
            var pivot = new Vector2(480, 420);
            Stripe(canvas, pivot, new Rect(-300, 352, 1380, 18), new Color(accent.r, accent.g, accent.b, .85f));
            Stripe(canvas, pivot, new Rect(-300, 380, 1220, 6), new Color(LobbyView.Ink.r, LobbyView.Ink.g, LobbyView.Ink.b, .25f));
            Stripe(canvas, pivot, new Rect(-300, 395, 1060, 3), LobbyView.Yellow);
            Stripe(canvas, pivot, new Rect(-300, 520, 900, 2), new Color(accent.r, accent.g, accent.b, .35f));

            NightUi.ShadowLabel(new Rect(87, 235, 780, 190), "CHAIN", title, shadowColor: LogoShadow);
            NightUi.ShadowLabel(new Rect(167, 387, 780, 190), "RUSH", accentTitle, shadowColor: LogoShadow);
            Checker(100, 590);
            int step = DrawRunner(width, height);

            // The start button, its glow breathing so the eye finds it.
            Rect enter = new Rect(100, height - 190, 450, 84);
            float glow = Mathf.PingPong(Time.unscaledTime * 0.8f, 1f);
            NightUi.Block(new Rect(enter.x - 6, enter.y - 6, enter.width + 12, enter.height + 12),
                new Color(NightUi.Action.r, NightUi.Action.g, NightUi.Action.b, .12f + .3f * glow));
            bool start = NightUi.CardButton(enter, "레이스 시작     ENTER   →", button, NightUi.CardLook.Action);
            GUI.Label(new Rect(64, height - 60, 700, 24), "ENTER 시작      ← / →  러너 보기", small);
            GUI.matrix = previous;
            // Acted on after drawing, as the lobby does.
            if (start) Enter();
            else if (step != 0) StepRunner(step);
        }

        // The shown runner on the backdrop's wide stripe, and under it its name between two arrows. Returns the step an
        // arrow asked for (-1 or 1), or 0.
        private int DrawRunner(float width, float height)
        {
            var rect = new Rect(width - PreviewRight, Mathf.Max(PreviewMinTop, (height - PreviewSize) * 0.5f - 20f),
                PreviewSize, PreviewSize);
            if (preview.HasModel(runnerIndex))
            {
                if (Event.current.type == EventType.Repaint)
                    GUI.DrawTexture(rect, preview.Texture, ScaleMode.StretchToFill, true);
            }
            else GUI.Label(new Rect(rect.x, rect.center.y - 15, rect.width, 30), noDesign, small);

            var badge = new Rect(rect.center.x - NameBadgeWidth * 0.5f, rect.yMax + NameBadgeGap, NameBadgeWidth, NameBadgeHeight);
            NightUi.Card(badge, palette: palette);
            NightUi.Block(new Rect(badge.x, badge.yMax - 4, badge.width, 4), colors.Accent);
            GUI.Label(new Rect(badge.x + ArrowWidth, badge.y, badge.width - 2 * ArrowWidth, badge.height), runnerNames[runnerIndex], runnerName);
            int step = 0;
            if (ArrowButton(new Rect(badge.x + 6, badge.y + 6, ArrowWidth - 12, badge.height - 12), previousArrow)) step = -1;
            if (ArrowButton(new Rect(badge.xMax - ArrowWidth + 6, badge.y + 6, ArrowWidth - 12, badge.height - 12), nextArrow)) step = 1;
            return step;
        }

        // NightUi.CardButton with a made GUIContent in place of its string.
        private bool ArrowButton(Rect rect, GUIContent content)
        {
            Rect face = NightUi.PressableCard(rect, NightUi.CardLook.Plain, out bool clicked, palette);
            GUI.Label(face, content, arrow);
            return clicked;
        }

        private void OnDestroy()
        {
            if (font != null) Destroy(font);
            if (displayFont != null) Destroy(displayFont);
            preview?.Release();
            preview = null;
        }
    }
}
