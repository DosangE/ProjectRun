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
    // version and the build. The colors are the last launched runner's lobby colors (the first runner's when none is
    // stored), so the title looks like the lobby it opens. The title shows no runner and does not change runners (user
    // 2026-12-09: the 2026-12-08 runner preview, its arrows and its automatic cycling are gone).
    public sealed class TitleScreen : MonoBehaviour
    {
        // Not the Player Settings bundle version (ProjectSettings is off limits, CLAUDE.md §0); raised by hand to match
        // the milestone tag (user 2026-10-29).
        public const string Version = "0.7.1";
        // The lobby's runners, in the lobby's order: the title draws in the last launched one's colors.
        [SerializeField] private RunnerProfile[] runners;
        private static readonly Color LogoShadow = new Color(LobbyView.Ink.r, LobbyView.Ink.g, LobbyView.Ink.b, .18f);
        private static readonly Color CheckerDark = new Color(LobbyView.Ink.r, LobbyView.Ink.g, LobbyView.Ink.b, .85f);
        private static readonly Color CheckerLight = new Color(LobbyView.Ink.r, LobbyView.Ink.g, LobbyView.Ink.b, .08f);
        // The stripes' lean in degrees about z; with OnGUI's y pointing down, negative raises the right end.
        private const float StripeAngle = -9f;
        private const int CheckerSize = 14, CheckerColumns = 34;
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
        private bool leaving;
        private RunnerProfile runner;
        private NightUi.Palette palette;
        // What OnGUI draws with, set once in Awake: the backdrop's wide and inner stripes and the accent.
        private Color stripe;
        private Color innerStripe;
        private Color accent;

        // "TEST BUILD" in the editor and development builds, "RELEASE" in a release build.
        public static string BuildName => Debug.isDebugBuild ? "TEST BUILD" : "RELEASE";

        // The runner whose lobby colors the title draws in (null if a runner was missing or invalid).
        public RunnerProfile Runner => runner;
        // The colors drawn: the backdrop's wide stripe (the runner's LobbyColor), its inner stripe (LobbyStripeColor) and
        // the accent of the logo's RUSH, the version tag, the speed stripes and the card (LobbyAccentColor).
        public Color BackdropStripe => stripe;
        public Color BackdropInnerStripe => innerStripe;
        public Color Accent => accent;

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
            runner = runners[LobbyMenu.LastRunnerIndex(runners, LobbyMenu.DefaultSettings ?? GameSettings.Player, this)];
            stripe = runner.LobbyColor;
            innerStripe = runner.LobbyStripeColor;
            accent = runner.LobbyAccentColor;
            palette = LobbyView.CreateBrightPalette(accent);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)) Enter();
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
            accentTitle = NightUi.Style(displayFont, 160, accent, FontStyle.BoldAndItalic);
            brand = NightUi.Style(displayFont, 34, LobbyView.Ink, FontStyle.BoldAndItalic);
            button = Style(26, NightUi.Background, FontStyle.Bold);
            button.alignment = TextAnchor.MiddleCenter;
            versionLabel = NightUi.Style(displayFont, 20, LobbyView.Ink, FontStyle.Bold);
            versionLabel.alignment = TextAnchor.MiddleLeft;
            buildLabel = NightUi.Style(displayFont, 16, LobbyView.Gold, FontStyle.Bold);
            buildLabel.alignment = TextAnchor.MiddleRight;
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
            if (Event.current.type == EventType.Repaint)
                LobbyView.DrawBackdrop(width, height, stripe, innerStripe);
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

            // The start button, its glow breathing so the eye finds it.
            Rect enter = new Rect(100, height - 190, 450, 84);
            float glow = Mathf.PingPong(Time.unscaledTime * 0.8f, 1f);
            NightUi.Block(new Rect(enter.x - 6, enter.y - 6, enter.width + 12, enter.height + 12),
                new Color(NightUi.Action.r, NightUi.Action.g, NightUi.Action.b, .12f + .3f * glow));
            bool start = NightUi.CardButton(enter, "레이스 시작     ENTER   →", button, NightUi.CardLook.Action);
            GUI.Label(new Rect(64, height - 60, 700, 24), "ENTER 시작", small);
            GUI.matrix = previous;
            // Acted on after drawing, as the lobby does.
            if (start) Enter();
        }

        private void OnDestroy()
        {
            if (font != null) Destroy(font);
            if (displayFont != null) Destroy(displayFont);
        }
    }
}
