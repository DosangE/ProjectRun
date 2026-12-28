using UnityEngine;
using UnityEngine.InputSystem;

namespace ProtoHarness.ChainRush.Flow.Lobby
{
    // The runners (RunnerPicker). A click on a tile only highlights it, and the start button or Enter starts the race.
    public sealed class RunnerPage : LobbyPage
    {
        private readonly RunnerPicker picker;
        private string trackAndSpeed;

        public RunnerPage(LobbyContext context)
            : base(context, LobbyMenu.Page.Runner, "RUNNER", "← / →  선택      ENTER  결정      ESC  뒤로      마우스 드래그  회전")
        {
            picker = new RunnerPicker(context);
        }

        public override string Heading => "CHOOSE YOUR RUNNER";
        public override int Count => picker.Count;
        public override string Label(int row) => picker.Label(row);
        public override bool HorizontalSelection => true;
        public override bool ClickChooses => false;

        public override Step Confirm(int row)
        {
            Context.Runner = row;
            return Step.Launch;
        }

        public override Step Back() => Step.Open(LobbyMenu.Page.Track, Context.Track);

        public override void Opened(int highlight)
        {
            trackAndSpeed = Context.Tracks[Context.Track].Title + "  /  " + SpeedPage.LabelAt(Context.Speed);
            picker.Open(highlight);
        }

        public override void Closed() => picker.Close();
        public override void Highlighted(int row) => picker.Show(row);
        public override void Point(Mouse mouse) => picker.Point(mouse);
        public override Rect RowRect(int row, int count, float width, float height) => RunnerPicker.TileRect(row, count, width, height);
        public override void DrawRow(LobbyView view, Rect face, int row) => picker.DrawTile(view, face, row);

        // The preview, the stats and the start button. Returns whether the start button was pressed.
        public override bool DrawSide(LobbyView view, int cursor, float width, float height)
        {
            picker.DrawPreview(view, width, cursor);
            picker.DrawStats(view, width, cursor, trackAndSpeed);
            return RunnerPicker.DrawButton(view, "레이스 시작   ENTER  →", width, height);
        }
    }
}
