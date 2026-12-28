using ProtoHarness.ChainRush.Flow.Multi;
using ProtoHarness.ChainRush.Visuals;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProtoHarness.ChainRush.Flow.Lobby
{
    // The waiting room of a race server (M7 6-b): who is there, what they chose and whether they are ready, on the left;
    // this player's runner (RunnerPicker) in the rest. Enter says ready or takes it back, and another runner takes it back
    // too. LobbyMenu opens the page once the connection has a room and leaves it when the connection is over; everything
    // shown of the others, and of this player in the list, is what the server said last (IRaceConnection.Room).
    public sealed class RoomPage : LobbyPage
    {
        private const float ListLeft = 64f, ListTop = 238f, ListWidth = 360f, ListHeight = 382f, LineHeight = 40f;

        private readonly RunnerPicker picker;
        private readonly RaceCatalog catalog;
        private bool ready;
        // The runner the server was last told; the row is said to be highlighted again when its tile is clicked.
        private int toldRunner;
        private bool raced;
        // The room the texts below were made for, and the second the clock was.
        private RaceRoom told;
        private string[] names = System.Array.Empty<string>();
        private string heading = "";
        private string race = "";
        private int clockSecond = -1;
        private bool clockFull;
        private string clock = "";

        public RoomPage(LobbyContext context, RaceCatalog catalog) : base(context, LobbyMenu.Page.Room, "MULTI RACE")
        {
            this.catalog = catalog;
            picker = new RunnerPicker(context);
        }

        // Whether this player has said they are ready.
        public bool IsReady => ready;
        // How many of the seats are taken: "참가자  2 / 4".
        public string ListHeading { get { Read(); return heading; } }
        // A seat's line: its number and its runner, "(나)" behind this player's, or "빈 자리".
        public string SeatText(int seat) { Read(); return names[seat]; }
        // What becomes of the room and when; empty without a limit.
        public string Clock { get { Read(); return clock; } }

        private static bool IsLoading => MultiLaunch.Current != null && MultiLaunch.Current.HasSetup;

        public override string Breadcrumb => "MULTI RACE  /  WAITING ROOM";
        public override string Heading => "WAITING ROOM";
        public override string Help => IsLoading ? "ESC  나가기"
            : ready ? "← / →  러너      ENTER  준비 취소      ESC  나가기" : "← / →  러너      ENTER  준비      ESC  나가기";
        public override int Count => picker.Count;
        public override string Label(int row) => picker.Label(row);
        public override bool HorizontalSelection => true;
        public override bool ClickChooses => false;

        public override void Opened(int highlight)
        {
            ready = false;
            raced = false;
            picker.Open(highlight);
            Tell(highlight);
        }

        public override void Closed()
        {
            picker.Close();
            told = null;
        }

        public override void Highlighted(int row)
        {
            picker.Show(row);
            if (IsLoading || row == toldRunner) return;
            ready = false;
            Tell(row);
        }

        public override Step Confirm(int row)
        {
            if (IsLoading || MultiLaunch.Current == null) return Step.Stay;
            ready = !ready;
            // First, so that trouble with saving does not leave the server without what the page shows.
            Tell(row);
            if (ready) Remember(row);
            return Step.Stay;
        }

        // The race begins with that runner, which is the last one this player used: perhaps they were not ready, or have
        // moved on to another one that came too late.
        public void RaceBegins(RunnerProfile runner)
        {
            if (raced) return;
            raced = true;
            for (int i = 0; i < Context.Runners.Count; i++)
            {
                if (Context.Runners[i] != runner) continue;
                Remember(i);
                return;
            }
            throw new System.InvalidOperationException($"RoomPage: the race begins with {runner.name}, which is not one of the lobby's runners.");
        }

        private void Remember(int runner)
        {
            Context.Runner = runner;
            Context.Settings.SetLastRunner(Context.Runners[runner].DisplayName);
        }

        // Gives the seat up. The page is left when the connection is over (LobbyMenu).
        public override Step Back()
        {
            MultiLaunch.Current?.Leave();
            return Step.Stay;
        }

        public override void Point(Mouse mouse) => picker.Point(mouse);
        public override Rect RowRect(int row, int count, float width, float height) => RunnerPicker.TileRect(row, count, width, height);
        public override void DrawRow(LobbyView view, Rect face, int row) => picker.DrawTile(view, face, row);

        public override bool DrawSide(LobbyView view, int cursor, float width, float height)
        {
            Read();
            picker.DrawPreview(view, width, cursor);
            picker.DrawStats(view, width, cursor, race);
            DrawSeats(view);
            if (!IsLoading) return RunnerPicker.DrawButton(view, ready ? "준비 취소   ENTER" : "준비   ENTER  →", width, height);
            GUI.Label(new Rect(width - 484, height - 240, 420, 140), "트랙을 불러오는 중", view.EnterButton);
            return false;
        }

        private void DrawSeats(LobbyView view)
        {
            if (told == null) return;
            NightUi.PanelCard(new Rect(ListLeft, ListTop, ListWidth, ListHeight), view.Palette);
            float left = ListLeft + 22f, inner = ListWidth - 44f;
            GUI.Label(new Rect(left, ListTop + 18f, inner, 28f), heading, view.Small);
            GUI.Label(new Rect(left, ListTop + 14f, inner, 28f), clock, view.RowValue);
            for (int i = 0; i < told.Count; i++)
            {
                var line = new Rect(left, ListTop + 50f + i * LineHeight, inner, LineHeight - 6f);
                GUI.Label(line, names[i], view.Body);
                if (told[i].Ready) GUI.Label(line, "준비", view.SettingValue);
            }
        }

        private void Tell(int row)
        {
            toldRunner = row;
            MultiLaunch.Current?.Choose(Context.Runners[row], ready);
        }

        // Makes the texts again when the server has told something new, and the clock's when its second is another.
        private void Read()
        {
            IRaceConnection connection = MultiLaunch.Current;
            RaceRoom room = connection?.Room;
            if (room == null) return;
            if (!ReferenceEquals(room, told))
            {
                told = room;
                heading = "참가자  " + room.Taken + " / " + room.Count;
                race = TrackTitle(room.TrackId) + "  /  " + SpeedPage.LabelOf(room.Speed);
                names = new string[room.Count];
                for (int i = 0; i < names.Length; i++)
                    names[i] = (i + 1) + "   " + (!room[i].Taken ? "빈 자리" : RunnerName(room[i].RunnerId) + (i == room.You ? "  (나)" : ""));
            }
            float left = connection.RoomSecondsLeft;
            int second = left < 0f ? -1 : Mathf.CeilToInt(left);
            if (second == clockSecond && clockFull == room.IsFull) return;
            clockSecond = second;
            clockFull = room.IsFull;
            clock = second < 0 ? "" : (clockFull ? "출발까지  " : "모집  ") + second / 60 + ":" + (second % 60).ToString("00");
        }

        // The connection has refused a room with an id its catalog does not have (RaceClient), so both are found; an id
        // shown as it is would mean that this page was given another catalog.
        private string TrackTitle(string id) => catalog.TryFindTrack(id, out _, out string title) ? title : id;
        private string RunnerName(string id) => catalog.TryFindRunner(id, out RunnerProfile runner) ? runner.DisplayName : id;
    }
}
