namespace ProtoHarness.ChainRush.Flow.Lobby
{
    // The main menu: single race (to the mode page — time attack or bots, user 2026-11-13 — then speed, track and runner;
    // user 2026-10-29: the track page shows the records of the speed already chosen), multi (locked until M7), the
    // tutorial's stages and settings. Back leaves for the title.
    public sealed class MainPage : LobbyPage
    {
        public const int SingleRow = 0, MultiRow = 1, TutorialRow = 2, SettingsRow = 3;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public const int MakerRow = 4;
        private static readonly string[] Labels = { "싱글 레이스", "멀티 레이스", "튜토리얼", "설정", "트랙 제작 (DEV)" };
        private static readonly bool[] Locks = { false, true, false, false, false };
        private static readonly string[] Descriptions =
        {
            "혼자 기록에 도전하는 타임어택,\n봇 3명과 순위를 겨루는 봇전.\n속도와 트랙, 러너를 골라 출발하세요.",
            "다른 러너들과 같은 코스에서 순위를 겨룹니다.\n멀티 레이스는 다음 업데이트에 열립니다.",
            "넓은 연습장에서 과제를 따라가며\n이동, 봉 스윙, 부스터를 익힙니다.",
            "볼륨과 속도 시야 효과를 조절하고\n조작 키를 확인합니다.",
            "[개발자 도구 · 배포 빌드 제외]\n직선·원호·틈·봉·앵커를 조합해\n서킷을 만들고 시주행으로 검증합니다.",
        };
#else
        private static readonly string[] Labels = { "싱글 레이스", "멀티 레이스", "튜토리얼", "설정" };
        private static readonly bool[] Locks = { false, true, false, false };
        private static readonly string[] Descriptions =
        {
            "혼자 기록에 도전하는 타임어택,\n봇 3명과 순위를 겨루는 봇전.\n속도와 트랙, 러너를 골라 출발하세요.",
            "다른 러너들과 같은 코스에서 순위를 겨룹니다.\n멀티 레이스는 다음 업데이트에 열립니다.",
            "넓은 연습장에서 과제를 따라가며\n이동, 봉 스윙, 부스터를 익힙니다.",
            "볼륨과 속도 시야 효과를 조절하고\n조작 키를 확인합니다.",
        };
#endif

        public MainPage(LobbyContext context) : base(context, LobbyMenu.Page.Main, "MAIN MENU") { }

        public override int Count => Labels.Length;
        public override string Label(int row) => Labels[row];
        public override bool IsLocked(int row) => Locks[row];
        public override string LockedNotice => "멀티는 다음 업데이트에 열립니다.";
        public override string DescriptionTag => "MODE";
        public override string Description(int row) => Descriptions[row];

        public override Step Confirm(int row) =>
            row == SingleRow ? Step.Open(LobbyMenu.Page.Mode, SingleModePage.RowOf(Context.Mode))
            : row == TutorialRow ? Step.Open(LobbyMenu.Page.Tutorial, 0)
            : row == SettingsRow ? Step.Open(LobbyMenu.Page.Settings, 0)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            : row == MakerRow ? Step.Maker
#endif
            : Step.Stay;

        public override Step Back() => Step.Title;
    }
}
