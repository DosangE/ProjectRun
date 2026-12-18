using ProtoHarness.ChainRush.Track;
using ProtoHarness.ChainRush.Visuals;
using UnityEngine;

namespace ProtoHarness.ChainRush.Flow.Lobby
{
    // The tracks: the scene's (LobbyMenu.TrackChoice) with each one's best record at the speed class chosen on the page
    // before (named in the line), then the custom tracks read from their files (circuit maker 2-A), then the tracks still
    // to come (Placeholders), locked. A custom track that cannot race is locked with its reason, and one its author has not
    // finished is locked in a bot race (Q1-a, Q3-a). The list shows VisibleRows at a time and scrolls with the highlight.
    // Choosing one goes on to the runner page.
    public sealed class TrackPage : LobbyPage
    {
        // Tracks still to come, listed after the scene's tracks and locked; they have no definition yet.
        private static readonly string[] Placeholders = { "NEON HARBOR" };
        private static readonly string[] PlaceholderDescriptions =
        {
            "네온이 비치는 항구 부두를 도는 코스.\n준비 중인 트랙입니다.",
        };
        private const string PlaceholderRecord = "준비 중";
        private const string PlaceholderNotice = "새 트랙은 다음 업데이트에 열립니다.";
        private const string BrokenRecord = "달릴 수 없음";
        private const string BotsNotice = "봇전은 완주 검증된 커스텀 트랙만 달릴 수 있습니다. 타임어택은 됩니다.";
        // As many rows as fit above the notice line (LobbyView.DrawFooter, 900 high: the sixth ends at 738).
        public const int VisibleRows = 6;

        // The listed tracks, then Placeholders; a placeholder's index is past the listed tracks.
        private readonly string[] labels;
        private readonly string[] descriptions;
        // Per track, its best record at the chosen speed class (RefreshRecords).
        private readonly string[] records;
        // The scroll bar beside the rows when they do not all fit: a faint rail the rows' height and a thumb for the window
        // (user 2026-12-10: a bar, not a "more above/below" line).
        private const float BarGap = 14f, BarWidth = 8f;
        private static readonly Color BarRail = new Color(LobbyView.Ink.r, LobbyView.Ink.g, LobbyView.Ink.b, .12f);
        // The first row shown.
        private int first;

        public TrackPage(LobbyContext context) : base(context, LobbyMenu.Page.Track, "TRACK")
        {
            int listed = Context.Tracks.Count;
            int count = listed + Placeholders.Length;
            labels = new string[count];
            descriptions = new string[count];
            records = new string[count];
            for (int i = 0; i < listed; i++)
            {
                LobbyMenu.TrackChoice track = Context.Tracks[i];
                labels[i] = track.Title;
                descriptions[i] = track.IsCustom ? CustomDescription(track) : DescriptionOf(track.Title);
            }
            for (int p = 0; p < Placeholders.Length; p++)
            {
                int i = listed + p;
                labels[i] = Placeholders[p];
                records[i] = PlaceholderRecord;
                descriptions[i] = PlaceholderDescriptions[p];
            }
            RefreshRecords();
            Reveal(0);
        }

        public override int Count => labels.Length;
        public override string Label(int row) => labels[row];
        public override bool IsLocked(int row)
        {
            if (row >= Context.Tracks.Count) return true;
            LobbyMenu.TrackChoice track = Context.Tracks[row];
            return track.Definition == null || (Context.Mode == RaceMode.Bots && !track.BotsAllowed);
        }
        public override string LockedNotice => PlaceholderNotice;
        public override string LockedNoticeAt(int row)
        {
            if (row >= Context.Tracks.Count) return PlaceholderNotice;
            LobbyMenu.TrackChoice track = Context.Tracks[row];
            return track.Definition == null ? "이 트랙은 달릴 수 없습니다: " + track.Problem : BotsNotice;
        }
        public override string LockedTagAt(int row)
        {
            if (row >= Context.Tracks.Count) return base.LockedTagAt(row);
            return Context.Tracks[row].Definition == null ? "LOCKED  ·  달릴 수 없음" : "LOCKED  ·  봇전은 검증 후";
        }
        public override string DescriptionTag => "TRACK";
        public override string Description(int row) => descriptions[row];
        public override string DescriptionFoot(int row) => records[row];

        // The record line for a track: "최고 기록 (빠름)  01:19.2  ·  BETA", "빠름 기록 없음", BrokenRecord or PlaceholderRecord.
        public string RecordText(int row) => records[row];

        // A scene track's description, by its title; empty for a title not written here.
        public static string DescriptionOf(string title)
        {
            switch (title)
            {
                case "STADIUM": return "야간 조명 아래의 경기장 서킷.\n지금 달릴 수 있는 트랙입니다.";
                case "SKYWAY LOOP": return "마을을 지나 고가도로를 달리는 2바퀴 코스.\n긴 고가 직선 뒤 급한 내리막이 기다립니다.";
                case "FINGER LANES": return "손가락처럼 뻗은 일곱 줄을 U턴으로 잇는 2바퀴 코스.\n봉 스윙으로 U턴을 끊고 좁은 시계탑 통로를 지납니다.";
                case "PALM COAST": return "야자수 해변과 다리를 도는 넓은 2바퀴 코스.\n초록 부스트존을 밟으면 부스터보다 빠르게 튀어 나갑니다.";
                case "SUMMIT DROP": return "정상에서 바닥까지 내려가는 1바퀴 편도 코스.\n벽 없는 벼랑길과 지름길을 조심하세요.";
                default: return "";
            }
        }

        // A custom track's: its laps and length and whether bots may race it, or why it cannot race.
        private static string CustomDescription(in LobbyMenu.TrackChoice track)
        {
            if (track.Definition == null) return "달릴 수 없는 커스텀 트랙입니다.\n" + track.Problem;
            TrackDefinition definition = track.Definition;
            string course = definition.IsOpenCourse ? "편도" : definition.LapCount + "바퀴";
            string shape = "커스텀 트랙  ·  " + course + "  ·  한 바퀴 " + definition.LapLength.ToString("0") + " m";
            return track.BotsAllowed
                ? shape + "\n완주 검증됨 — 봇전도 달릴 수 있습니다."
                : shape + "\n미검증 — 타임어택만 달릴 수 있습니다.\n제작기에서 완주하거나 봇 1랩 검증을 통과하면 봇전이 열립니다.";
        }

        // Reads the best records again: on waking (a race may have just set one), whenever this page opens and when the
        // records' store changes. The placeholders keep PlaceholderRecord, a track that cannot race BrokenRecord.
        public void RefreshRecords()
        {
            SpeedClass speed = SpeedPage.ClassAt(Context.Speed);
            string speedName = SpeedPage.LabelAt(Context.Speed);
            for (int i = 0; i < Context.Tracks.Count; i++)
            {
                TrackDefinition definition = Context.Tracks[i].Definition;
                if (definition == null) { records[i] = BrokenRecord; continue; }
                // A record faster than the track allows is not one (BestRecords.MinPlausibleTicks): shown as none, loudly.
                records[i] = Context.Records.TryGet(definition.name, speed, out BestRecords.Record best, BestRecords.MinPlausibleTicks(definition))
                    ? "최고 기록 (" + speedName + ")  " + ChainRushHud.FormatTime(Ticks.ToSeconds(best.Ticks)) + "  ·  " + best.Runner
                    : speedName + " 기록 없음";
            }
        }

        public override Step Confirm(int row)
        {
            Context.Track = row;
            return Step.Open(LobbyMenu.Page.Runner, Context.Runner);
        }

        public override Step Back() => Step.Open(LobbyMenu.Page.Speed, Context.Speed);

        public override void Opened(int highlight)
        {
            RefreshRecords();
            Reveal(highlight);
        }

        public override void Highlighted(int row) => Reveal(row);

        // The first row shown (where the scroll bar's thumb sits), for tests.
        public int FirstShown => first;
        public override bool RowShown(int row) => row >= first && row < first + VisibleRows;
        public override Rect RowRect(int row, int count, float width, float height) => base.RowRect(row - first, count, width, height);

        // The name, then the track's record at the row's right end.
        public override void DrawRow(LobbyView view, Rect face, int row)
        {
            base.DrawRow(view, face, row);
            GUI.Label(new Rect(face.x + 225, face.y, face.width - 249, face.height), records[row], view.RowValue);
        }

        // The rows, then the scroll bar right of them when they do not all fit.
        public override int DrawBody(LobbyView view, int cursor, float width, float height)
        {
            int clicked = view.DrawList(this, cursor, width, height);
            int count = Count;
            if (count > VisibleRows)
            {
                Rect top = base.RowRect(0, count, width, height);
                Rect bottom = base.RowRect(VisibleRows - 1, count, width, height);
                var rail = new Rect(top.xMax + BarGap, top.y, BarWidth, bottom.yMax - top.y);
                NightUi.Block(rail, BarRail);
                NightUi.Block(new Rect(rail.x, rail.y + rail.height * first / count, BarWidth, rail.height * VisibleRows / count), LobbyView.Gold);
            }
            return clicked;
        }

        // Scrolls just enough that the row shows.
        private void Reveal(int row)
        {
            if (row < first) first = row;
            else if (row >= first + VisibleRows) first = row - VisibleRows + 1;
            first = Mathf.Clamp(first, 0, Mathf.Max(0, Count - VisibleRows));
        }
    }
}
