using System;
using ProtoHarness.ChainRush.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProtoHarness.ChainRush.Flow.Lobby
{
    // Choosing a runner, as the runner page and the waiting room show it: portrait tiles along the bottom, the highlighted
    // runner's look turning in the preview (drag across it with the left button) and its stats beside it. What a choice
    // means is its page's business.
    public sealed class RunnerPicker
    {
        // The preview sits between the list and the right-hand panels, as tall as the stats panel's bottom; its texture is
        // drawn at twice the lobby's units.
        private const float PreviewWidth = 480f, PreviewTop = 165f, PreviewHeight = 480f;
        private const int PreviewTextureScale = 2;
        // Transparent, so the backdrop shows around the runner.
        private static readonly Color PreviewBackground = new Color(0, 0, 0, 0);
        private static readonly string[] StatNames = { "최고 속도", "가속", "게이지 충전", "무게" };
        // A stat bar is full at this scale; the runners differ by a few percent, so the bars start from StatBarFloor.
        private const float StatBarFloor = 0.7f, StatBarCeiling = 1.3f;

        private readonly RunnerPreview preview;
        private readonly string[] labels;
        // Per runner: the four stats (StatNames order) and their "x1.03" labels, made once.
        private readonly float[,] stats;
        private readonly string[,] statTexts;
        // A drag that began on the preview turns it until the button is released.
        private bool dragging;

        public RunnerPicker(LobbyContext context)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            preview = context.Preview;
            int count = context.Runners.Count;
            labels = new string[count];
            stats = new float[count, StatNames.Length];
            statTexts = new string[count, StatNames.Length];
            for (int i = 0; i < count; i++)
            {
                RunnerProfile runner = context.Runners[i];
                labels[i] = runner.DisplayName;
                float[] values = { runner.TopSpeedScale, runner.AccelerationScale, runner.GaugeChargeScale, runner.Weight };
                for (int s = 0; s < values.Length; s++)
                {
                    stats[i, s] = values[s];
                    statTexts[i, s] = "×" + values[s].ToString("0.00");
                }
            }
        }

        // The preview the pages share: one copy of each look, its texture sized for them. Throws ArgumentException for
        // a look with nothing to draw.
        public static RunnerPreview MakePreview(GameObject[] looks) =>
            new RunnerPreview(looks, (int)PreviewWidth * PreviewTextureScale, (int)PreviewHeight * PreviewTextureScale, PreviewBackground);

        public int Count => labels.Length;
        public string Label(int runner) => labels[runner];

        public void Open(int runner)
        {
            dragging = false;
            preview.Show(runner);
        }

        public void Show(int runner) => preview.Show(runner);
        public void Close() => preview.Hide();

        // Turns the preview while the left button, pressed on it, is held.
        public void Point(Mouse mouse)
        {
            if (mouse.leftButton.wasPressedThisFrame) dragging = OverPreview(mouse.position.ReadValue());
            else if (!mouse.leftButton.isPressed) dragging = false;
            if (dragging) preview.Turn(mouse.delta.ReadValue().x / LobbyView.GuiScale());
        }

        // A tile per runner along the bottom, left of the page's button.
        public static Rect TileRect(int runner, int count, float width, float height)
        {
            float tileWidth = (width - 580) / count;
            return new Rect(64 + runner * tileWidth, height - 240, tileWidth - 12, 140);
        }

        public void DrawTile(LobbyView view, Rect face, int runner)
        {
            NightUi.Portrait(view.RunnerArtwork, runner, new Rect(face.center.x - 42, face.y + 1, 84, 105));
            GUI.Label(new Rect(face.x + 8, face.y + 103, face.width - 16, 34), labels[runner], view.TileLabel);
        }

        // The page's button, right of the tiles. Returns whether it was pressed.
        public static bool DrawButton(LobbyView view, string label, float width, float height) =>
            NightUi.CardButton(new Rect(width - 484, height - 240, 420, 140), label, view.EnterButton, NightUi.CardLook.Action, view.Palette);

        // The highlighted runner's look as the preview draws it, or a line when the runner has none.
        public void DrawPreview(LobbyView view, float width, int shown)
        {
            var rect = new Rect(PreviewLeft(width), PreviewTop, PreviewWidth, PreviewHeight);
            if (preview.HasModel(shown)) GUI.DrawTexture(rect, preview.Texture, ScaleMode.StretchToFill, true);
            else GUI.Label(new Rect(rect.x + 24, rect.y + rect.height * 0.5f - 15, rect.width - 48, 30), "디자인 없음", view.Body);
        }

        // The highlighted runner's stats as bars between StatBarFloor and StatBarCeiling, with their scales, and under them
        // the page's line about the race.
        public void DrawStats(LobbyView view, float width, int shown, string race)
        {
            NightUi.PanelCard(new Rect(width - 484, 238, 420, 382), view.Palette);
            GUI.Label(new Rect(width - 452, 261, 360, 28), "RUNNER PROFILE", view.Small);
            GUI.Label(new Rect(width - 452, 298, 360, 62), labels[shown], view.Heading);
            for (int s = 0; s < StatNames.Length; s++)
            {
                float y = 390 + s * 43;
                GUI.Label(new Rect(width - 452, y, 120, 28), StatNames[s], view.Small);
                var bar = new Rect(width - 308, y + 9, 150, 6);
                NightUi.Block(bar, LobbyView.Slate);
                bar.width *= Mathf.InverseLerp(StatBarFloor, StatBarCeiling, stats[shown, s]);
                NightUi.Block(bar, view.Palette.Accent);
                GUI.Label(new Rect(width - 135, y, 65, 28), statTexts[shown, s], view.Small);
            }
            GUI.Label(new Rect(width - 452, 574, 360, 28), race, view.Small);
        }

        // The preview's left edge in the lobby's units: centred between the list and the right-hand panels.
        private static float PreviewLeft(float width) => width * .27f;

        // Whether a mouse position (screen pixels, y up) is over the preview.
        private static bool OverPreview(Vector2 point)
        {
            float scale = LobbyView.GuiScale();
            float x = point.x / scale, y = (Screen.height - point.y) / scale;
            float left = PreviewLeft(Screen.width / scale);
            return x >= left && x < left + PreviewWidth && y >= PreviewTop && y < PreviewTop + PreviewHeight;
        }
    }
}
