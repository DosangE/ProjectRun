using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Audio;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Flow.Lobby;
using ProtoHarness.ChainRush.Flow.Multi;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.Net.Client;
using ProtoHarness.Net.Protocol;
using ProtoHarness.Net.Server;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace ProtoHarness.Tests.PlayMode
{
    // Joining a race from the lobby and coming back (docs/PROPOSAL_M7_MULTIPLAYER.md 8-19): the real lobby, client and race
    // scenes against a real RaceServer in this process. The client replaces every scene as it goes (LoadSceneMode.Single),
    // so the server's worlds are kept out of its way in the DontDestroyOnLoad scene. They share the default physics scene
    // with the client's world there, which a real server never does: these tests are about the way in and out, and hold
    // nothing against the prediction (NetReconcileTests does).
    [Category("Net")]
    public sealed class LobbyMultiTests
    {
        private const string LobbyPath = "Assets/_Project/Scenes/ChainRushLobby.unity";
        private const string CircuitScene = "Assets/_Project/Scenes/ChainRushCircuit.unity";
        private const string Lost = "서버와 연결이 끊겼습니다.";
        private static readonly string CustomFolder = Path.Combine(Path.GetTempPath(), "ProtoHarnessTests", "MultiCustomTracks");

        // The server and its worlds.
        private readonly List<GameObject> hosts = new List<GameObject>();
        private GameSettings settings;
        // The server's runners and tracks.
        private RaceCatalog catalog;
        private float timeScale;
        private Func<RaceCatalog, RaceAddress, string, IRaceConnection> connector;
        private LossyRelay relay;

        [SetUp]
        public void SetUp()
        {
            settings = new GameSettings("ChainRush.Test.LobbyMulti.");
            settings.Clear();
            LobbyMenu.DefaultSettings = settings;
            LobbyMenu.DefaultCustomTracks = new CustomTrackFiles(CustomFolder);
            LobbyMenu.DefaultRecords = new BestRecords("ChainRush.Test.LobbyMulti.");
            RaceLaunch.Clear();
            timeScale = Time.timeScale;
            Time.timeScale = 1f;
            connector = MultiLaunch.Connector;
            Assert.That(connector, Is.Not.Null, "ProtoHarness.Net sets it as play starts.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            MultiLaunch.Connector = connector;
            MultiLaunch.Current?.Leave();
            yield return Until(() => MultiLaunch.Current == null, 10f);
            bool closed = MultiLaunch.Current == null;
            MultiLaunch.TryTakeReturn(out _);
            RaceLaunch.Clear();
            Time.timeScale = timeScale;
            yield return null;
            try
            {
                Assert.That(relay?.Failure, Is.Null, "The line broke, and with it whatever the test says.");
                TestLogs.AssertNoUnexpected();
                Assert.That(closed, Is.True, "The connection never ended.");
            }
            finally
            {
                foreach (GameObject host in hosts) if (host != null) UnityEngine.Object.Destroy(host);
                hosts.Clear();
                LobbyMenu.DefaultSettings = null;
                LobbyMenu.DefaultCustomTracks = null;
                LobbyMenu.DefaultRecords = null;
                settings.Clear();
                // Last: it throws when its thread does not end.
                LossyRelay used = relay;
                relay = null;
                used?.Dispose();
            }
            for (int frame = 0; frame < 3; frame++) yield return null;
        }

        // ---- in, and out again ---------------------------------------------------------------------------

        [UnityTest, Timeout(180000)]
        public IEnumerator Multi_JoinRaceAndLeave_LeavesNothingBehind_AndJoinsAgain()
        {
            RaceServer server = null;
            yield return StartServer(7901, 1, made => server = made);
            bool ranInBackground = Application.runInBackground;
            for (int race = 1; race <= 2; race++)
            {
                LobbyMenu menu = Lobby();
                if (race == 1) OpenMultiPage(menu);
                Assert.That(menu.CurrentPage, Is.EqualTo(LobbyMenu.Page.Multi));
                menu.Multi.Address = " 127.0.0.1:7901 ";
                menu.Confirm();
                Assert.That((menu.Multi.Status, menu.CurrentHelp, menu.Multi.TakesText), Is.EqualTo(("접속하는 중", "ESC  취소", false)));
                Assert.That(settings.MultiAddress, Is.EqualTo("127.0.0.1:7901"), "Remembered as typed, but for the spaces.");
                yield return UntilRacing(20);
                RaceClient client = Client();
                ChainRushGame game = client.WorldOf(0);
                ChainRushHud hud = Hud();
                Assert.That((hud.RaceCaption, hud.AsksToLeave), Is.EqualTo(("MULTI RACE / CIRCUIT", false)), $"race {race}");

                // The question is up, and the race and this player's inputs go on.
                hud.ToggleLeaveQuestion();
                Assert.That(hud.AsksToLeave, Is.True);
                int tick = game.Tick;
                long received = server.BufferOf(0).Received;
                yield return new WaitForSecondsRealtime(0.6f);
                Assert.That((game.IsRunning, game.IsPaused, hud.AsksToLeave), Is.EqualTo((true, false, true)));
                Assert.That(game.Tick, Is.GreaterThan(tick + 15));
                Assert.That(server.BufferOf(0).Received, Is.GreaterThan(received + 15), "The server still hears this player.");
                hud.ToggleLeaveQuestion();
                Assert.That(hud.AsksToLeave, Is.False);

                hud.ToggleLeaveQuestion();
                hud.LeaveRace();
                hud.LeaveRace();
                yield return UntilBackInTheLobby("");
                AssertNothingLeft(ranInBackground);
                yield return Until(() => !HasClient(server, 0), 5f);
                Assert.That(HasClient(server, 0), Is.False, "The server was told.");
                Assert.That(Lobby().Multi.Password, Is.Empty);
                yield return null;
            }
        }

        // The keys: space is a letter while typing, ESC in a race asks, ESC again goes on, Enter leaves.
        [UnityTest, Timeout(120000)]
        public IEnumerator Multi_Keys_SpaceDoesNotConnect_AndEscapeAsksBeforeEnterLeaves()
        {
            yield return StartServer(7902, 1, _ => { });
            Keyboard before = Keyboard.current;
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                keyboard.MakeCurrent();
                LobbyMenu menu = Lobby();
                OpenMultiPage(menu);
                menu.Multi.Address = "127.0.0.1:7902";
                yield return Press(keyboard, Key.Space);
                Assert.That((MultiLaunch.Current, menu.CurrentPage), Is.EqualTo(((IRaceConnection)null, LobbyMenu.Page.Multi)));
                yield return Press(keyboard, Key.Enter);
                Assert.That(MultiLaunch.Current, Is.Not.Null, "Enter connects.");
                yield return UntilRacing(20);
                ChainRushHud hud = Hud();
                yield return Press(keyboard, Key.Enter);
                Assert.That((MultiLaunch.Current != null, hud.AsksToLeave), Is.EqualTo((true, false)), "Enter alone does nothing.");
                yield return Press(keyboard, Key.Escape);
                Assert.That(hud.AsksToLeave, Is.True);
                yield return Press(keyboard, Key.Escape);
                Assert.That((hud.AsksToLeave, Client().WorldOf(0).IsRunning), Is.EqualTo((false, true)));
                yield return Press(keyboard, Key.Escape);
                yield return Press(keyboard, Key.Enter);
                yield return UntilBackInTheLobby("");
            }
            finally
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.RemoveDevice(keyboard);
                if (before != null) before.MakeCurrent();
            }
        }

        // ---- the waiting room ----------------------------------------------------------------------------

        // Who is there and what they chose, as the server tells it; what this player does there reaches the server.
        [UnityTest, Timeout(120000)]
        public IEnumerator Room_ShowsWhoIsThere_AndTellsTheServerWhatThePlayerChooses()
        {
            RaceServer server = null;
            yield return StartServer(7913, 2, made => server = made);
            settings.SetLastRunner(catalog.RunnerAt(1).DisplayName);
            LobbyMenu menu = Lobby();
            menu.Settings = settings;
            Join(7913);
            yield return UntilInTheRoom();
            RoomPage room = menu.Room;
            string Name(int runner) => catalog.RunnerAt(runner).DisplayName;
            Assert.That(menu.Cursor, Is.EqualTo(1), "The last runner.");
            yield return Until(() => room.SeatText(0) == "1   " + Name(1) + "  (나)", 5f);
            Assert.That((room.ListHeading, room.SeatText(0), room.SeatText(1), room.IsReady),
                Is.EqualTo(("참가자  1 / 2", "1   " + Name(1) + "  (나)", "2   빈 자리", false)));
            Assert.That(room.Clock, Does.Match(@"^모집  (2:00|1:5\d)$"));

            var host = new GameObject("RaceClient");
            hosts.Add(host);
            RaceClient other = host.AddComponent<RaceClient>();
            other.Configure(catalog, new InputReplay(new InputLog()), "127.0.0.1", 7913, 0d, 0d, 2, 200, showRemote: false, quitWhenDone: false);
            other.ChoosesByHand = true;
            other.Begin();
            yield return Until(() => other.Room != null && room.ListHeading == "참가자  2 / 2", 10f);
            Assert.That((room.ListHeading, room.SeatText(1)), Is.EqualTo(("참가자  2 / 2", "2   " + Name(0))));
            Assert.That(room.Clock, Does.Match(@"^출발까지  (1:00|0:5\d)$"));
            other.Choose(catalog.RunnerAt(4).name, true);
            yield return Until(() => MultiLaunch.Current.Room[1].Ready, 5f);
            Assert.That((room.SeatText(1), MultiLaunch.Current.Room[1].Ready), Is.EqualTo(("2   " + Name(4), true)));
            other.Choose(catalog.RunnerAt(4).name, false);
            yield return Until(() => !MultiLaunch.Current.Room[1].Ready, 5f);

            (string, bool) Heard() => (other.Room[0].RunnerId, other.Room[0].Ready);
            menu.Highlight(2);
            yield return Until(() => other.Room[0].RunnerId == catalog.RunnerAt(2).name, 5f);
            Assert.That((Heard(), settings.LastRunner), Is.EqualTo(((catalog.RunnerAt(2).name, false), Name(1))), "Looking at one is no choice for the next time.");
            menu.Confirm();
            yield return Until(() => other.Room[0].Ready, 5f);
            Assert.That((Heard(), room.IsReady, settings.LastRunner, menu.CurrentPage), Is.EqualTo(((catalog.RunnerAt(2).name, true), true, Name(2), LobbyMenu.Page.Room)));
            // A click on the tile it is on already, twice as long as the server lets changes wait.
            menu.Highlight(2);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That((Heard(), room.IsReady), Is.EqualTo(((catalog.RunnerAt(2).name, true), true)), "The same runner is no other one.");
            menu.Confirm();
            yield return Until(() => !other.Room[0].Ready, 5f);
            Assert.That((Heard(), room.IsReady), Is.EqualTo(((catalog.RunnerAt(2).name, false), false)), "Enter takes it back.");
            menu.Confirm();
            yield return Until(() => other.Room[0].Ready, 5f);
            menu.Highlight(3);
            yield return Until(() => !other.Room[0].Ready, 5f);
            Assert.That((Heard(), room.IsReady, server.Round), Is.EqualTo(((catalog.RunnerAt(3).name, false), false, 0u)), "Another runner takes it back too.");

            menu.Back();
            yield return UntilBackInTheLobby("");
            Assert.That(Lobby(), Is.SameAs(menu));
            yield return Until(() => !other.Room[0].Taken, 5f);
            Assert.That((other.Room.Taken, other.LeftRace), Is.EqualTo((1, false)));
            other.Disconnect();
            yield return null;
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Room_TheChosenRunner_RacesOnBothSides()
        {
            RaceServer server = null;
            yield return StartServer(7914, 1, made => server = made);
            Join(7914);
            yield return UntilInTheRoom();
            Lobby().Highlight(3);
            yield return UntilRacing(5);
            object slot = SlotOf(server, 0);
            var world = (RaceWorld)slot.GetType().GetField("World").GetValue(slot);
            Assert.That((world.Player.Profile, Client().WorldOf(0).Player.Profile), Is.EqualTo((catalog.RunnerAt(3), catalog.RunnerAt(3))));
            Hud().LeaveRace();
            yield return UntilBackInTheLobby("");
        }

        // The server has begun the race with what it knew, and the player, who has not heard of it yet, moves on to another
        // runner: the last one they used is the one that raced.
        [UnityTest, Timeout(120000)]
        public IEnumerator Room_AnotherRunnerWhileTheRaceBegins_IsNotTheOneRemembered()
        {
            RaceServer server = null;
            yield return StartServer(7918, 1, made => server = made);
            LobbyMenu menu = Lobby();
            menu.Settings = settings;
            Join(7918);
            yield return UntilInTheRoom();
            menu.Highlight(2);
            menu.Confirm();
            Assert.That(settings.LastRunner, Is.EqualTo(catalog.RunnerAt(2).DisplayName));
            yield return Until(() => server.Round != 0, 5f);
            Assert.That((server.Round, MultiLaunch.Current.HasSetup, menu.CurrentPage), Is.EqualTo((1u, false, LobbyMenu.Page.Room)), "Premise: the setup is on its way.");
            menu.Highlight(3);
            yield return Until(() => MultiLaunch.Current == null || (Client().Predictor != null && Client().Predictor.Tick > 5), 40f);
            Assert.That((Client().WorldOf(0).Player.Profile, settings.LastRunner), Is.EqualTo((catalog.RunnerAt(2), catalog.RunnerAt(2).DisplayName)));
            Hud().LeaveRace();
            yield return UntilBackInTheLobby("");
        }

        // ---- not getting in ------------------------------------------------------------------------------

        [UnityTest, Timeout(60000)]
        public IEnumerator Multi_NoServer_GivesUpAfterTenSeconds_AndSaysSo()
        {
            LogAssert.Expect(LogType.Warning, new Regex("RACE-LOBBY no server answered within 10 s"));
            yield return LoadLobby();
            LobbyMenu menu = Lobby();
            OpenMultiPage(menu);
            menu.Multi.Address = "127.0.0.1:7903";
            menu.Multi.Password = "typed";
            float from = Time.realtimeSinceStartup;
            menu.Confirm();
            yield return Until(() => MultiLaunch.Current == null, 15f);
            Assert.That(Time.realtimeSinceStartup - from, Is.InRange(LobbyRaceConnection.ConnectSeconds - 0.1f, LobbyRaceConnection.ConnectSeconds + 2f));
            yield return UntilBackInTheLobby("서버에 접속하지 못했습니다. 주소와 게임 버전을 확인하세요.");
            Assert.That(Lobby(), Is.SameAs(menu), "The lobby was never left.");
            Assert.That((menu.Multi.Address, menu.Multi.Password), Is.EqualTo(("127.0.0.1:7903", "typed")), "What was typed is still there to correct.");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Multi_WrongPassword_IsRefusedWithTheReason_AndTheRightOneThenGetsIn()
        {
            LogAssert.Expect(LogType.Warning, new Regex("RaceServer: client .* wrong password"));
            RaceServer server = null;
            yield return StartServer(7904, 2, made => server = made, "right");
            LobbyMenu menu = Lobby();
            OpenMultiPage(menu);
            menu.Multi.Address = "127.0.0.1:7904";
            menu.Multi.Password = "wrong";
            var heard = new List<UiSound.Cue>();
            Action<UiSound.Cue> listen = heard.Add;
            UiSound.Played += listen;
            try
            {
                menu.Confirm();
                yield return UntilBackInTheLobby("암호가 틀렸습니다.");
            }
            finally
            {
                UiSound.Played -= listen;
            }
            Assert.That(heard, Is.EqualTo(new[] { UiSound.Cue.Confirm, UiSound.Cue.Denied }));
            menu.Multi.Password = "right";
            menu.Confirm();
            yield return Until(() => HasClient(server, 0), 5f);
            Assert.That((HasClient(server, 0), menu.Multi.Status, menu.Notice), Is.EqualTo((true, "접속하는 중", "")));
            yield return UntilInTheRoom();
            menu.Back();
            yield return UntilBackInTheLobby("");
        }

        // What the server says as it sends a waiting player away reaches the page. The words themselves: ReasonTexts_.
        [UnityTest, Timeout(60000)]
        public IEnumerator Multi_SentAwayWhileWaiting_StaysOnThePageWithTheReason(
            [Values(RaceServer.FullReason, RaceServer.NotFilledReason)] string reason)
        {
            RaceServer server = null;
            yield return StartServer(7905, 2, made => server = made);
            LobbyMenu menu = Lobby();
            OpenMultiPage(menu);
            menu.Multi.Address = "127.0.0.1:7905";
            menu.Confirm();
            yield return Until(() => HasClient(server, 0), 5f);
            Assert.That(HasClient(server, 0), Is.True, "Premise: it waits.");
            yield return UntilInTheRoom();
            SendAway(server, reason);
            yield return UntilBackInTheLobby(LobbyRaceConnection.TextOf(reason));
            Assert.That(Lobby(), Is.SameAs(menu));
        }

        // A code of a newer server reaches the page as it is, and loudly; anything that is no code does not.
        [UnityTest, Timeout(60000)]
        public IEnumerator Multi_SentAwayWithAnUnknownReason_ShowsOnlyWhatIsACode([Values("race.room-closed", "race.<b>Hello")] string reason)
        {
            RaceServer server = null;
            yield return StartServer(7912, 2, made => server = made);
            Join(7912);
            yield return Until(() => HasClient(server, 0), 5f);
            Assert.That(HasClient(server, 0), Is.True, "Premise: it waits.");
            bool isCode = reason == "race.room-closed";
            if (isCode) LogAssert.Expect(LogType.Error, new Regex("no text for the reason 'race.room-closed'"));
            SendAway(server, reason);
            yield return UntilBackInTheLobby(isCode ? "레이스를 계속할 수 없습니다 (race.room-closed)." : Lost);
        }

        // The password goes to the server it was typed for and to no other.
        [UnityTest, Timeout(60000)]
        public IEnumerator Multi_PasswordSentToOneServer_IsForgottenForAnother()
        {
            yield return LoadLobby();
            var sent = new List<string>();
            MultiLaunch.Connector = (_, address, password) =>
            {
                sent.Add(address + " " + (password ?? "none"));
                return new NoConnection();
            };
            LobbyMenu menu = Lobby();
            OpenMultiPage(menu);
            MultiPage page = menu.Multi;
            page.Password = "secret";
            page.Address = "192.168.0.10";
            Assert.That(page.Password, Is.EqualTo("secret"), "Nothing has been sent yet: the fields can be filled in any order.");
            yield return ConnectAndGiveUp(menu);
            // The same server, with its port written out.
            page.Address = "192.168.0.10:" + RaceAddress.DefaultPort;
            yield return ConnectAndGiveUp(menu);
            page.Address = "192.168.0.10:7791";
            Assert.That(page.Password, Is.Empty, "Another port is another server.");
            yield return ConnectAndGiveUp(menu);
            page.Password = "second";
            yield return ConnectAndGiveUp(menu);
            // On the way to another address the field holds none.
            page.Address = "192.168.0.";
            page.Address = "192.168.0.10:7791";
            Assert.That(page.Password, Is.Empty);
            page.Password = "third";
            menu.Back();
            Assert.That(menu.CurrentPage, Is.EqualTo(LobbyMenu.Page.Main));
            OpenMultiPage(menu);
            Assert.That(page.Password, Is.Empty, "Left the page.");
            yield return ConnectAndGiveUp(menu);
            Assert.That(sent, Is.EqualTo(new[]
            {
                "192.168.0.10:7790 secret", "192.168.0.10:7790 secret", "192.168.0.10:7791 none", "192.168.0.10:7791 second", "192.168.0.10:7791 none",
            }));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Multi_FieldsThatCannotConnect_AreRefusedWithoutAConnection()
        {
            yield return LoadLobby();
            LobbyMenu menu = Lobby();
            OpenMultiPage(menu);
            Assert.That((menu.Multi.Address, menu.Multi.Password), Is.EqualTo((GameSettings.DefaultMultiAddress, "")));
            foreach (string address in new[] { "", "localhost", "127.0.0.1:0" })
            {
                menu.Multi.Address = address;
                menu.Confirm();
                Assert.That((MultiLaunch.Current == null, menu.CurrentPage, menu.Notice.Length > 0), Is.EqualTo((true, LobbyMenu.Page.Multi, true)), address);
            }
            menu.Multi.Address = "127.0.0.1";
            // Eleven letters, but 33 bytes.
            menu.Multi.Password = new string('가', 11);
            menu.Confirm();
            Assert.That((MultiLaunch.Current == null, menu.Notice), Is.EqualTo((true, "암호가 너무 깁니다. 영문 32자, 한글 10자까지입니다.")));
            Assert.That(settings.MultiAddress, Is.EqualTo(GameSettings.DefaultMultiAddress), "Nothing refused is remembered.");
            menu.Back();
            Assert.That((menu.CurrentPage, menu.Cursor), Is.EqualTo((LobbyMenu.Page.Main, MainPage.MultiRow)));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Multi_WithoutAConnectorOrACatalog_RefusesLoudly([Values("connector", "no catalog", "empty catalog")] string missing)
        {
            yield return LoadLobby();
            LobbyMenu menu = Lobby();
            RaceCatalog empty = null;
            if (missing == "connector") MultiLaunch.Connector = null;
            else
            {
                if (missing == "empty catalog") empty = ScriptableObject.CreateInstance<RaceCatalog>();
                typeof(MultiPage).GetField("catalog", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(menu.Multi, empty);
            }
            LogAssert.Expect(LogType.Error, new Regex("MultiPage: nobody can join a race from this lobby"));
            OpenMultiPage(menu);
            menu.Confirm();
            Assert.That((MultiLaunch.Current == null, menu.CurrentPage, menu.Notice), Is.EqualTo((true, LobbyMenu.Page.Multi, "이 게임에서는 멀티 레이스에 접속할 수 없습니다.")));
            if (empty != null) UnityEngine.Object.Destroy(empty);
        }

        // ---- giving up on the way in ---------------------------------------------------------------------

        [UnityTest, Timeout(60000)]
        public IEnumerator Multi_BackWhileConnectingOrWaiting_GoesBackToTheFields([Values(false, true)] bool waiting)
        {
            RaceServer server = null;
            if (waiting) yield return StartServer(7906, 2, made => server = made);
            else yield return LoadLobby();
            bool ranInBackground = Application.runInBackground;
            LobbyMenu menu = Lobby();
            OpenMultiPage(menu);
            menu.Multi.Address = "127.0.0.1:7906";
            menu.Confirm();
            if (waiting) yield return Until(() => HasClient(server, 0), 5f);
            else yield return new WaitForSecondsRealtime(0.5f);
            if (waiting) yield return UntilInTheRoom();
            else Assert.That(menu.Multi.Status, Is.EqualTo("접속하는 중"));
            menu.Back();
            menu.Back();
            Assert.That(menu.CurrentPage, Is.EqualTo(waiting ? LobbyMenu.Page.Room : LobbyMenu.Page.Multi), "The first steps back only give the connection up.");
            yield return UntilBackInTheLobby("");
            Assert.That(Lobby(), Is.SameAs(menu));
            AssertNothingLeft(ranInBackground);
            if (waiting)
            {
                yield return Until(() => !HasClient(server, 0), 5f);
                Assert.That(HasClient(server, 0), Is.False, "Its place is free again.");
            }
            menu.Back();
            Assert.That(menu.CurrentPage, Is.EqualTo(LobbyMenu.Page.Main));
        }

        // A setup for four racers, given up while this player's own race scene is still on its way (from the lobby's page) or
        // while an opponent's world is (from the race's HUD). Neither may turn up over the lobby later.
        [UnityTest, Timeout(120000)]
        public IEnumerator Multi_LeavingWhileTheWorldsLoad_BringsTheLobbyBackAlone([Values(false, true)] bool ownWorldStands)
        {
            RaceServer server = null;
            yield return StartServer(7907, 1, made => server = made);
            bool ranInBackground = Application.runInBackground;
            object slot = SlotOf(server, 0);
            FieldInfo toOwner = slot.GetType().GetField("ToOwner");
            var real = (DelayedSender)toOwner.GetValue(slot);
            toOwner.SetValue(slot, new DelayedSender((name, reliable, bytes) =>
            {
                if (name == "race.setup")
                {
                    RoundSetup one = RoundSetup.Decode(bytes);
                    var runners = new (string, ulong)[4];
                    for (int i = 0; i < runners.Length; i++) runners[i] = one.Runner(0);
                    bytes = new RoundSetup(one.Round, one.TrackId, one.TrackHash, one.Speed, one.GridSeed, runners, 0, one.Interaction).Encode();
                }
                real.Send(name, reliable, bytes, 0d);
                real.Pump(0d);
            }, 0d, 0d, 0d, 1));
            LobbyMenu menu = Lobby();
            OpenMultiPage(menu);
            menu.Multi.Address = "127.0.0.1:7907";
            menu.Confirm();
            yield return UntilReady();
            yield return Until(() => MultiLaunch.Current.HasSetup, 10f);
            Assert.That(MultiLaunch.Current.HasSetup, Is.True, "Premise: the worlds load.");
            if (ownWorldStands)
            {
                FieldInfo opponent = typeof(RaceClient).GetField("loadingOpponent", BindingFlags.NonPublic | BindingFlags.Instance);
                RaceClient client = Client();
                yield return Until(() => (bool)opponent.GetValue(client), 20f);
                Assert.That(((bool)opponent.GetValue(client), MultiLaunch.Current.IsAssembled), Is.EqualTo((true, false)), "Premise: an opponent's world is on its way.");
                yield return null;
                Hud().LeaveRace();
            }
            else
            {
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(RaceLaunch.LobbyScene), "Premise: the lobby is still up.");
                Assert.That((menu.CurrentPage, menu.CurrentHelp), Is.EqualTo((LobbyMenu.Page.Room, "ESC  나가기")), "The room says that the track loads.");
                menu.Back();
            }
            yield return UntilBackInTheLobby("");
            // Long enough for a late world to turn up.
            yield return new WaitForSecondsRealtime(3f);
            AssertNothingLeft(ranInBackground);
            Assert.That(RaceLaunch.HasPending, Is.False);
        }

        // ---- losing the server ---------------------------------------------------------------------------

        // The server lets go, or the client breaks (null), while this player's race scene is on its way and the lobby still
        // stands. The client then drops its request before the connection hears of it, but the scene comes all the same
        // (review 2026-12-28).
        [UnityTest, Timeout(120000)]
        public IEnumerator Multi_LostWhileTheWorldLoads_BringsTheLobbyBackWithTheReason([Values(RaceServer.NotReadyReason, null)] string reason)
        {
            RaceServer server = null;
            yield return StartServer(7911, 1, made => server = made);
            bool ranInBackground = Application.runInBackground;
            Join(7911);
            yield return UntilReady();
            yield return Until(() => MultiLaunch.Current.HasSetup, 10f);
            RaceClient client = Client();
            if (reason != null) SendAway(server, reason);
            else
            {
                LogAssert.Expect(LogType.Error, new Regex("RACE-CLIENT-FAULT"));
                Private(typeof(RaceClient), "ProtocolFault").Invoke(client, new object[] { "broken by the test" });
            }
            yield return Until(() => client.LeftRace || client.Faulted, 10f);
            Assert.That((client.LeftRace || client.Faulted, SceneManager.GetActiveScene().name), Is.EqualTo((true, RaceLaunch.LobbyScene)), "Premise: it was lost before its race scene came.");
            string told = reason != null ? LobbyRaceConnection.TextOf(reason) : Lost;
            yield return UntilBackInTheLobby(told);
            // Long enough for a late world to turn up.
            yield return new WaitForSecondsRealtime(3f);
            AssertNothingLeft(ranInBackground);
            Assert.That((RaceLaunch.HasPending, Lobby().Notice), Is.EqualTo((false, told)));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Multi_ServerGoneInTheRace_ComesBackToThePageWithTheReason()
        {
            RaceServer server = null;
            yield return StartServer(7908, 1, made => server = made);
            bool ranInBackground = Application.runInBackground;
            Join(7908);
            yield return UntilRacing(20);
            Shutdown(server);
            yield return UntilBackInTheLobby(Lost);
            AssertNothingLeft(ranInBackground);
        }

        // Whoever took too long is told so where they can join again.
        [UnityTest, Timeout(120000)]
        public IEnumerator Multi_SentAwayInTheRace_ComesBackToThePageWithTheReason([Values(RaceServer.FinishLimitReason, RaceServer.TimeLimitReason)] string reason)
        {
            RaceServer server = null;
            yield return StartServer(7919, 1, made => server = made);
            Join(7919);
            yield return UntilRacing(20);
            SendAway(server, reason);
            yield return UntilBackInTheLobby(reason == RaceServer.FinishLimitReason
                ? "1등이 들어온 뒤 제한 시간이 지나 레이스가 끝났습니다." : "제한 시간이 지났습니다.");
        }

        // A client that broke: it is not told of any leaving, and stands still behind a page nobody could leave.
        [UnityTest, Timeout(120000)]
        public IEnumerator Multi_ClientBreaksInTheRace_ComesBackToThePageWithTheReason()
        {
            yield return StartServer(7909, 1, _ => { });
            Join(7909);
            yield return UntilRacing(20);
            RaceClient client = Client();
            Assert.That(client.Faulted, Is.False);
            LogAssert.Expect(LogType.Error, new Regex("RACE-CLIENT-FAULT the run was restarted"));
            client.WorldOf(0).ReturnToStart();
            yield return UntilBackInTheLobby(Lost);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Multi_ServerGoneAfterTheFinish_KeepsTheResultUntilThePlayerLeaves()
        {
            RaceServer server = null;
            yield return StartServer(7910, 1, made => server = made);
            Join(7910);
            yield return UntilRacing(60);
            RaceClient client = Client();
            ChainRushGame game = client.WorldOf(0);
            ChainRushHud hud = Hud();
            hud.ToggleLeaveQuestion();
            PutBeforeTheFinish(((RaceWorld)SlotOf(server, 0).GetType().GetField("World").GetValue(SlotOf(server, 0))).Game);
            yield return Until(() => client.Finished && game.HasFinished, 10f);
            Assert.That((client.Finished, game.HasFinished), Is.EqualTo((true, true)), "Premise: the finish was heard.");
            Assert.That(hud.AsksToLeave, Is.False, "The result screen has its own way out.");
            Shutdown(server);
            yield return Until(() => client.LeftRace, 5f);
            Assert.That(client.LeftRace, Is.True, "Premise: the server is gone.");
            yield return new WaitForSecondsRealtime(1f);
            Assert.That((SceneManager.GetActiveScene().name, game.HasFinished, MultiLaunch.Current != null), Is.EqualTo((RaceLaunch.RaceScene, true, true)));
            hud.LeaveRace();
            yield return UntilBackInTheLobby("");
        }

        // ---- the results, and another race ----------------------------------------------------------------

        // The results come up at the finish; another race is offered once the server has let go. It leads through the lobby back
        // into the same server's room, password and all, with the runner of the race before, though the player never said
        // ready. A race left the plain way leaves no password behind.
        [UnityTest, Timeout(180000)]
        public IEnumerator Multi_RaceAgain_JoinsTheSameRoomWithTheSameRunner_AndRacesASecondTime()
        {
            RaceServer server = null;
            yield return StartServer(7915, 1, made => server = made, "right", choose: 4d, results: 1d);
            bool ranInBackground = Application.runInBackground;
            LobbyMenu menu = Lobby();
            menu.Settings = settings;
            OpenMultiPage(menu);
            menu.Multi.Address = "127.0.0.1:7915";
            menu.Multi.Password = "right";
            menu.Confirm();
            yield return UntilInTheRoom();
            menu.Highlight(2);
            yield return Until(() => MultiLaunch.Current == null || (Client().Predictor != null && Client().Predictor.Tick > 20), 40f);
            RaceClient client = Client();
            ChainRushHud hud = Hud();
            Assert.That((client.WorldOf(0).Player.Profile, client.StandingsView.IsHidden, hud.OffersRaceAgain), Is.EqualTo((catalog.RunnerAt(2), false, false)));

            Finish(server);
            yield return Until(() => client.Finished && Hud().RaceAgainText.Length > 0 && client.WorldOf(0).HasFinished, 10f);
            yield return null;
            IReadOnlyList<RaceResultLine> lines = MultiLaunch.Current.Results;
            Assert.That((lines.Count, lines[0].Place, lines[0].Name, lines[0].IsYou, lines[0].IsRacing, lines[0].IsOut), Is.EqualTo((1, "1", "YOU", true, false, false)));
            Assert.That(lines[0].Status, Does.Match(@"^\d\d:\d\d\.\d  확정$"));
            Assert.That((client.StandingsView.IsHidden, client.LeftRace, hud.OffersRaceAgain, hud.RaceAgainText), Is.EqualTo((true, false, false, "잠시만 기다리세요")));
            Assert.Throws<InvalidOperationException>(hud.RaceAgain);
            yield return Until(() => hud.OffersRaceAgain, 5f);
            Assert.That((hud.OffersRaceAgain, hud.RaceAgainText, client.LeftBecause), Is.EqualTo((true, "한 판 더   ENTER", RaceServer.OverReason)));
            Assert.That((MultiLaunch.Current.Results[0].Status.EndsWith("확정"), MultiLaunch.Current.ResultsNotice), Is.EqualTo((true, "")), "The results stay.");

            hud.RaceAgain();
            hud.RaceAgain();
            yield return Until(() => client == null && SceneManager.GetActiveScene().name == RaceLaunch.LobbyScene, 20f);
            Assert.That(client == null, Is.True, "The race before is gone.");
            yield return UntilInTheRoom();
            menu = Lobby();
            Assert.That((menu.Cursor, menu.Room.IsReady, menu.Multi.Address, MultiLaunch.TryTakeJoinAgain(out _, out string kept), kept),
                Is.EqualTo((2, false, "127.0.0.1:7915", false, (string)null)));
            yield return UntilRacing(20);
            Assert.That((server.Round, Client().Round, Client().WorldOf(0).Player.Profile), Is.EqualTo((2u, 2u, catalog.RunnerAt(2))));
            Assert.That((MultiLaunch.Current.Results[0].IsRacing, Hud().OffersRaceAgain), Is.EqualTo((true, false)), "Nothing of the race before.");
            Hud().LeaveRace();
            yield return UntilBackInTheLobby("");
            AssertNothingLeft(ranInBackground);
            Assert.That((Lobby().Multi.Password, MultiLaunch.TryTakeJoinAgain(out _, out _)), Is.EqualTo(("", false)));
        }

        // A line that loses a fifth of the packets each way, 100 ms there and back and up to 30 more: the lobby still gets into
        // the room and the race, and the last places are there before the server lets go of its clients (RaceBootstrap's 3
        // seconds). Reliable messages are lost here like any other and have to be sent again. A race of two, where the places
        // wait for the other one, is NetReconcileTests' Connected_OverALineThatLosesPackets_.
        [UnityTest, Timeout(180000)]
        public IEnumerator Multi_OverALineThatLosesPackets_GetsIn_AndHearsTheLastPlaces([Values(1, 2, 3, 4, 5)] int seed)
        {
            RaceServer server = null;
            yield return StartServer(7923, 1, made => server = made, results: 3d);
            relay = new LossyRelay(7923, 0.2d, 50, 15, seed);
            float from = Time.realtimeSinceStartup;
            Join(relay.Port);
            yield return UntilInTheRoom();
            float room = Time.realtimeSinceStartup - from;
            yield return UntilRacing(50);
            RaceClient client = Client();
            Finish(server);
            from = Time.realtimeSinceStartup;
            yield return Until(() => client.LeftRace || (client.Finished && MultiLaunch.Current.Results[0].Status.EndsWith("확정")), 10f);
            float places = Time.realtimeSinceStartup - from;
            Assert.That((client.Finished, MultiLaunch.Current.Results[0].Status.EndsWith("확정"), client.LeftRace), Is.EqualTo((true, true, false)), $"After {places:F2} s: {MultiLaunch.Current.Results[0].Status}, {client.LeftBecause}");
            // The client may not have heard yet that it was sent away.
            Assert.That(IsKept(server, 0), Is.True, $"The places came after {places:F2} s, when the server had let go.");
            // 3 seconds with the results, and at most 3 more when neither the reason nor the closing came (RaceClient.LeaveIfLetGo).
            yield return Until(() => Hud().OffersRaceAgain, 8f);
            float again = Time.realtimeSinceStartup - from;
            yield return null;
            TestContext.WriteLine($"in the room after {room:F2} s; the last places {places:F2} s after the finish, another race offered after {again:F2} s ({client.LeftBecause}); lost {relay.LostToServer} to the server and {relay.LostToClients} to the client, passed {relay.Passed}");
            Assert.That((Hud().OffersRaceAgain, MultiLaunch.Current.ResultsNotice), Is.EqualTo((true, "")), $"After {again:F2} s, {client.LeftBecause}.");
            Assert.That((relay.LostToServer > 0, relay.LostToClients > 0, relay.Failure), Is.EqualTo((true, true, (Exception)null)), "Premise: the line loses packets both ways.");
            Hud().LeaveRace();
            yield return UntilBackInTheLobby("");
        }

        // The server says why it lets go and closes the connection in the same frame, each only once. The reason alone is enough
        // for the client, which does not wait for the transport to miss the server (30 s), and the room takes the player back.
        [UnityTest, Timeout(180000)]
        public IEnumerator Multi_OnlyTheClosingIsLost_OffersAnotherRaceSoon_InTheSameRoom()
        {
            RaceServer server = null;
            yield return StartServer(7927, 1, made => server = made, results: 3d);
            relay = new LossyRelay(7927, 0d, 0, 0, 1) { LosesClosings = true };
            Join(relay.Port);
            yield return UntilRacing(20);
            RaceClient client = Client();
            Finish(server);
            float from = Time.realtimeSinceStartup;
            yield return Until(() => Hud().OffersRaceAgain, 6f);
            float again = Time.realtimeSinceStartup - from;
            yield return null;
            TestContext.WriteLine($"another race offered after {again:F2} s ({client.LeftBecause})");
            Assert.That(relay.ClosingsLost, Is.GreaterThan(0), "Premise: the server closed the connection, and the client did not hear it.");
            Assert.That((Hud().OffersRaceAgain, client.LeftBecause, MultiLaunch.Current.ResultsNotice), Is.EqualTo((true, RaceServer.OverReason, "")), $"After {again:F2} s.");
            Hud().RaceAgain();
            yield return Until(() => client == null && SceneManager.GetActiveScene().name == RaceLaunch.LobbyScene, 20f);
            yield return UntilInTheRoom();
            Assert.That(HasClient(server, 0), Is.True);
            Lobby().Back();
            yield return UntilBackInTheLobby("");
        }

        // Neither the reason nor the closing comes: with the race over for everybody, a server that no longer answers has let go,
        // and there is nothing to tell the player. One that still answers has not, however long it takes.
        [UnityTest, Timeout(180000)]
        public IEnumerator Multi_NothingMoreComesAfterTheRace_OffersAnotherRaceSoon_AndSaysNothing()
        {
            RaceServer server = null;
            // No time for the results: this server never lets go by itself.
            yield return StartServer(7928, 1, made => server = made);
            relay = new LossyRelay(7928, 0d, 0, 0, 1);
            Join(relay.Port);
            yield return UntilRacing(20);
            RaceClient client = Client();
            Finish(server);
            yield return Until(() => client.Finished && MultiLaunch.Current.Results[0].Status.EndsWith("확정"), 10f);
            Assert.That(MultiLaunch.Current.Results[0].Status, Does.EndWith("확정"), "Premise: the last places are there.");
            yield return new WaitForSecondsRealtime(5f);
            Assert.That((client.LeftRace, Hud().OffersRaceAgain, IsKept(server, 0)), Is.EqualTo((false, false, true)), "The server still answers.");
            // Two seconds without an answer are too few, and the next answer starts the count again.
            relay.LosesAllToClients = true;
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(client.LeftRace, Is.False, "After 2 s without an answer.");
            relay.LosesAllToClients = false;
            yield return new WaitForSecondsRealtime(2f);
            Assert.That((client.LeftRace, IsKept(server, 0)), Is.EqualTo((false, true)), "It answers again.");
            relay.LosesAllToClients = true;
            float from = Time.realtimeSinceStartup;
            yield return Until(() => Hud().OffersRaceAgain, 5f);
            float again = Time.realtimeSinceStartup - from;
            yield return null;
            TestContext.WriteLine($"another race offered {again:F2} s after the last answer ({client.LeftBecause})");
            Assert.That((Hud().OffersRaceAgain, client.LeftBecause, MultiLaunch.Current.ResultsNotice), Is.EqualTo((true, RaceClient.ConnectionLostReason, "")), $"After {again:F2} s.");
            // 3 seconds from the last answer, which came up to a quarter of a second before the line went.
            Assert.That(again, Is.GreaterThan(2.5f), "Too soon: the server may still have it.");
            Hud().LeaveRace();
            yield return UntilBackInTheLobby("");
        }

        // Enter on the results joins again, and nothing before that is offered. A server that is gone by then is told like any
        // other that does not answer.
        [UnityTest, Timeout(120000)]
        public IEnumerator Multi_RaceAgain_ByEnter_WithTheServerGone_SaysSo()
        {
            RaceServer server = null;
            yield return StartServer(7916, 1, made => server = made);
            LogAssert.Expect(LogType.Warning, new Regex("RACE-LOBBY no server answered"));
            Join(7916);
            yield return UntilRacing(20);
            RaceClient client = Client();
            ChainRushHud hud = Hud();
            Keyboard before = Keyboard.current;
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                keyboard.MakeCurrent();
                yield return Press(keyboard, Key.Enter);
                Finish(server);
                yield return Until(() => client.Finished && client.WorldOf(0).HasFinished, 10f);
                yield return Press(keyboard, Key.Enter);
                Assert.That((SceneManager.GetActiveScene().name, client != null, hud.OffersRaceAgain), Is.EqualTo((RaceLaunch.RaceScene, true, false)));
                Shutdown(server);
                yield return Until(() => hud.OffersRaceAgain, 5f);
                Assert.That(hud.OffersRaceAgain, Is.True);
                yield return Press(keyboard, Key.Enter);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                before?.MakeCurrent();
            }
            yield return Until(() => client == null && SceneManager.GetActiveScene().name == RaceLaunch.LobbyScene && MultiLaunch.Current != null, 20f);
            Assert.That((Lobby().CurrentPage, Lobby().Multi.Status), Is.EqualTo((LobbyMenu.Page.Multi, "접속하는 중")));
            yield return UntilBackInTheLobby(LobbyRaceConnection.TextOf(RaceClient.ConnectFailedReason));
        }

        // One race after another on the same server, each joined from the results of the one before: what is left in the waiting
        // room is the same however many there were. The bytes are only told, the editor's own are among them.
        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator Bench_TenRacesInARow_LeaveNoMoreObjectsThanThree()
        {
            const int races = 10;
            RaceServer server = null;
            yield return StartServer(7922, 1, made => server = made, results: 0.5d);
            Join(7922);
            string third = null, last = null;
            Dictionary<string, int> after3 = null, now = null;
            for (int race = 1; race <= races; race++)
            {
                yield return UntilRacing(50);
                RaceClient client = Client();
                Finish(server);
                yield return Until(() => client.Finished && client.WorldOf(0).HasFinished, 10f);
                ChainRushHud hud = Hud();
                yield return Until(() => hud.OffersRaceAgain, 10f);
                hud.RaceAgain();
                yield return Until(() => client == null && SceneManager.GetActiveScene().name == RaceLaunch.LobbyScene, 20f);
                yield return UntilInTheRoom();
                yield return Resources.UnloadUnusedAssets();
                GC.Collect();
                yield return null;
                last = $"objects {Count<GameObject>()}, components {Count<Component>()}, meshes {Count<Mesh>()}, materials {Count<Material>()}, textures {Count<Texture>()}";
                now = Names();
                if (race == 3) (third, after3) = (last, now);
                TestContext.WriteLine($"after race {race}: {last}, allocated {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576d:F1} MB, managed {GC.GetTotalMemory(false) / 1048576d:F1} MB");
            }
            foreach (KeyValuePair<string, int> name in now)
                if (!after3.TryGetValue(name.Key, out int before) || name.Value != before) TestContext.WriteLine($"since race 3: {name.Key} {before} -> {name.Value}");
            Lobby().Back();
            yield return UntilBackInTheLobby("");
            Assert.That((server.Round, last), Is.EqualTo((0u, third)));
        }

        private static int Count<T>() where T : UnityEngine.Object => Resources.FindObjectsOfTypeAll<T>().Length;

        private static Dictionary<string, int> Names()
        {
            var names = new Dictionary<string, int>();
            foreach (Type type in new[] { typeof(Material), typeof(Texture), typeof(Font), typeof(Mesh) })
                foreach (UnityEngine.Object any in Resources.FindObjectsOfTypeAll(type))
                {
                    string name = type.Name + " '" + any.name + "'";
                    names[name] = names.TryGetValue(name, out int seen) ? seen + 1 : 1;
                }
            return names;
        }


        // While somebody still races the places may be old when the connection is lost, and the results say that it was. ESC
        // leaves them at once.
        [UnityTest, Timeout(120000)]
        public IEnumerator Result_WhenTheServerIsLost_SaysSo_AndEscapeLeaves()
        {
            RaceServer server = null;
            yield return StartServer(7920, 1, made => server = made);
            Join(7920);
            yield return UntilRacing(20);
            RaceClient client = Client();
            ChainRushHud hud = Hud();
            Finish(server);
            yield return Until(() => client.Finished && client.WorldOf(0).HasFinished, 10f);
            yield return null;
            Assert.That(MultiLaunch.Current.ResultsNotice, Is.Empty);
            Assert.That(MultiLaunch.Current.Results.Count, Is.EqualTo(1), "Premise: the results are made up, and stay as they are.");
            // The lobby's client has room for no second racer here, so the last standings it heard are given one.
            typeof(RaceClient).GetField("standings", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(client,
                new[] { client.Standings[0], new RaceStandings.Entry(RaceStandings.Status.Running, -1, 0, false) });
            Shutdown(server);
            yield return Until(() => hud.OffersRaceAgain, 5f);
            yield return null;
            Assert.That((client.LeftRace, MultiLaunch.Current.ResultsNotice), Is.EqualTo((true, Lost)));
            Keyboard before = Keyboard.current;
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                keyboard.MakeCurrent();
                yield return Press(keyboard, Key.Escape);
                Assert.That(hud == null || !hud.AsksToLeave, Is.True, "The results do not ask.");
                yield return UntilBackInTheLobby("");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                before?.MakeCurrent();
            }
        }

        // While others race, the button says what it waits for.
        [UnityTest, Timeout(120000)]
        public IEnumerator Result_WhileOthersRace_SaysWhatItWaitsFor()
        {
            RaceServer server = null;
            yield return StartServer(7917, 1, made => server = made);
            Join(7917);
            yield return UntilRacing(20);
            ChainRushHud hud = Hud();
            Finish(server);
            yield return Until(() => Client().Finished && Client().WorldOf(0).HasFinished, 10f);
            FieldInfo connection = typeof(ChainRushHud).GetField("connection", BindingFlags.NonPublic | BindingFlags.Instance);
            object real = connection.GetValue(hud);
            var lines = new RaceResultLine[8];
            for (int i = 0; i < lines.Length; i++)
                lines[i] = new RaceResultLine((i + 1).ToString(), i == 0 ? "YOU" : "RACER " + i, i < 6 ? "02:38.5  잠정" : i == 6 ? "주행 중" : "이탈", i == 0, i == 6, i == 7);
            connection.SetValue(hud, new NoConnection { Results = lines });
            // Drawn a few times: eight lines and a locked button.
            for (int frame = 0; frame < 5; frame++) yield return null;
            Assert.That((hud.OffersRaceAgain, hud.RaceAgainText), Is.EqualTo((false, "다른 참가자가 달리는 중")));
            connection.SetValue(hud, real);
            hud.LeaveRace();
            yield return UntilBackInTheLobby("");
        }

        // ---- the words -----------------------------------------------------------------------------------

        // Every reason the two ends know has its words; a new one added without them fails here and not before a player.
        [Test]
        public void ReasonTexts_EveryKnownReasonHasItsOwn_AndAnUnknownOneShowsItsCodeLoudly()
        {
            int known = 0;
            foreach (Type end in new[] { typeof(RaceServer), typeof(RaceClient) })
                foreach (FieldInfo field in end.GetFields(BindingFlags.Public | BindingFlags.Static))
                {
                    if (!field.IsLiteral || !field.Name.EndsWith("Reason", StringComparison.Ordinal)) continue;
                    Assert.That(LobbyRaceConnection.TextOf((string)field.GetRawConstantValue()), Is.Not.Empty, field.Name);
                    known++;
                }
            Assert.That(known, Is.EqualTo(18));
            LogAssert.NoUnexpectedReceived();
            LogAssert.Expect(LogType.Error, new Regex("no text for the reason 'race.new'"));
            Assert.That(LobbyRaceConnection.TextOf("race.new"), Does.Contain("race.new"));
        }

        [Test]
        public void MaxPasswordBytes_IsWhatTheProtocolTakes()
        {
            Assert.DoesNotThrow(() => RaceWire.EncodeHello(new string('a', MultiLaunch.MaxPasswordBytes)));
            Assert.Throws<ArgumentException>(() => RaceWire.EncodeHello(new string('a', MultiLaunch.MaxPasswordBytes + 1)));
        }

        // ---- helpers -------------------------------------------------------------------------------------

        private static IEnumerator LoadLobby()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(LobbyPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Fail("These tests require the Unity Editor.");
            yield break;
#endif
            yield return null;
        }

        // The lobby, and a server for that many racers beside it.
        private IEnumerator StartServer(ushort port, int racers, Action<RaceServer> made, string password = null, double choose = 60d, double results = 0d)
        {
            yield return LoadLobby();
            var worlds = new RaceWorld[racers];
            for (int i = 0; i < racers; i++)
            {
#if UNITY_EDITOR
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, new LoadSceneParameters(LoadSceneMode.Additive));
#endif
                Scene scene = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
                worlds[i] = RaceWorld.FromScene(scene);
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                    foreach (Camera camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                    foreach (Light lamp in root.GetComponentsInChildren<Light>(true)) lamp.enabled = false;
                    foreach (ChainRushHud hud in root.GetComponentsInChildren<ChainRushHud>(true)) hud.enabled = false;
                    var assembler = root.GetComponentInChildren<RaceAssembler>(true);
                    if (assembler != null) catalog = assembler.Catalog;
                }
                Assert.That(catalog.TryFindRunner("RunnerProfile_Alpha", out RunnerProfile alpha), Is.True);
                worlds[i].Player.Configure(alpha);
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    UnityEngine.Object.DontDestroyOnLoad(root);
                    hosts.Add(root);
                }
                yield return SceneManager.UnloadSceneAsync(scene);
            }
            var host = new GameObject("RaceServer");
            UnityEngine.Object.DontDestroyOnLoad(host);
            hosts.Add(host);
            RaceServer server = host.AddComponent<RaceServer>();
            server.Configure(worlds, port, 3, 0d, 0d, 1, 0f, password: password, gridSeed: 0, interaction: false, catalog: catalog,
                chooseTimeoutSeconds: choose, resultSeconds: results);
            server.Begin();
            made(server);
        }

        private static void OpenMultiPage(LobbyMenu menu)
        {
            menu.Highlight(MainPage.MultiRow);
            menu.Confirm();
            Assert.That((menu.CurrentPage, menu.Cursor), Is.EqualTo((LobbyMenu.Page.Multi, MultiPage.AddressRow)));
        }

        private static void Join(ushort port)
        {
            LobbyMenu menu = Lobby();
            OpenMultiPage(menu);
            menu.Multi.Address = "127.0.0.1:" + port;
            menu.Confirm();
        }

        // The server has given this player a seat, and the lobby shows its waiting room.
        private static IEnumerator UntilInTheRoom()
        {
            LobbyMenu menu = Lobby();
            yield return Until(() => MultiLaunch.Current == null || menu.CurrentPage == LobbyMenu.Page.Room, 15f);
            Assert.That((MultiLaunch.Current != null, menu.CurrentPage), Is.EqualTo((true, LobbyMenu.Page.Room)), menu.Notice);
        }

        // In the room, and this player says they are ready.
        private static IEnumerator UntilReady()
        {
            yield return UntilInTheRoom();
            Lobby().Confirm();
            Assert.That(Lobby().Room.IsReady, Is.True);
        }

        // This player is ready, and the race they joined runs and has gone past that tick.
        private static IEnumerator UntilRacing(int tick)
        {
            yield return UntilReady();
            yield return Until(() => MultiLaunch.Current == null || (Client().Predictor != null && Client().Predictor.Tick > tick), 40f);
            Assert.That(MultiLaunch.Current, Is.Not.Null, "The connection ended before the race.");
            Assert.That(Client().Predictor, Is.Not.Null, "The race was not assembled.");
            Assert.That(Client().Predictor.Tick, Is.GreaterThan(tick));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(RaceLaunch.RaceScene));
        }

        // No connection any more, and the lobby on its multi page with that notice.
        private static IEnumerator UntilBackInTheLobby(string notice)
        {
            yield return Until(() => MultiLaunch.Current == null && SceneManager.GetActiveScene().name == RaceLaunch.LobbyScene, 20f);
            Assert.That((MultiLaunch.Current == null, SceneManager.GetActiveScene().name), Is.EqualTo((true, RaceLaunch.LobbyScene)));
            yield return null;
            yield return null;
            LobbyMenu menu = Lobby();
            Assert.That((menu.CurrentPage, menu.Notice, menu.Multi.Status, menu.Multi.TakesText), Is.EqualTo((LobbyMenu.Page.Multi, notice, "", true)));
        }

        // Only the lobby and what the test itself put up are left.
        private void AssertNothingLeft(bool ranInBackground)
        {
            Assert.That((SceneManager.sceneCount, SceneManager.GetActiveScene().name), Is.EqualTo((1, RaceLaunch.LobbyScene)));
            Assert.That(UnityEngine.Object.FindObjectsByType<RaceClient>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            Assert.That(UnityEngine.Object.FindObjectsByType<LobbyRaceConnection>(FindObjectsInactive.Include, FindObjectsSortMode.None), Is.Empty);
            foreach (ChainRushGame game in UnityEngine.Object.FindObjectsByType<ChainRushGame>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Assert.That(hosts, Does.Contain(game.gameObject), "A race's world is still there.");
            int managers = 0, servers = 0;
            foreach (Transform any in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (any.name == "RaceNetworkManager") managers++;
                if (any.TryGetComponent(out RaceServer _)) servers++;
            }
            Assert.That(managers, Is.EqualTo(servers), "Only the server's network manager stays.");
            Assert.That(Application.runInBackground, Is.EqualTo(ranInBackground));
        }

        private static IEnumerator Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            // A press was lost once and nothing told why (2026-12-29): the game reads the current keyboard, whichever that is.
            if (Keyboard.current != keyboard || !keyboard[key].isPressed)
                TestContext.WriteLine($"{key} may not have reached the game: current keyboard {Keyboard.current?.name ?? "none"}, the test's {keyboard.name} (enabled {keyboard.enabled}, pressed {keyboard[key].isPressed}), focused {Application.isFocused}");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        private static LobbyMenu Lobby() => Find<LobbyMenu>(SceneManager.GetActiveScene());
        private static ChainRushHud Hud() => Find<ChainRushHud>(SceneManager.GetActiveScene());
        private static RaceClient Client() => ((LobbyRaceConnection)MultiLaunch.Current).Client;

        private static T Find<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            Assert.Fail($"Scene '{scene.name}' has no {typeof(T).Name}.");
            return null;
        }

        // Never gets anywhere.
        private sealed class NoConnection : IRaceConnection
        {
            public RaceRoom Room => null;
            public float RoomSecondsLeft => -1f;
            public bool HasSetup => false;
            public RunnerProfile OwnRunner => null;
            public string ResultsNotice => "";
            public bool IsAssembled => false;
            public void Choose(RunnerProfile runner, bool ready) { }
            public IReadOnlyList<RaceResultLine> Results { get; set; } = Array.Empty<RaceResultLine>();
            public bool CanRaceAgain => false;
            public void RaceAgain() => throw new InvalidOperationException("Not offered.");
            public void Leave() => MultiLaunch.End(this, "");
        }

        private static IEnumerator ConnectAndGiveUp(LobbyMenu menu)
        {
            menu.Confirm();
            Assert.That(MultiLaunch.Current, Is.Not.Null, menu.Notice);
            menu.Back();
            Assert.That(MultiLaunch.Current, Is.Null);
            // The lobby takes the return.
            yield return null;
            yield return null;
        }

        private static void SendAway(RaceServer server, string reason) =>
            Private(typeof(RaceServer), "SendAway").Invoke(server, new[] { SlotOf(server, 0), reason });

        // The server's run of the only racer is over on its next tick.
        private static void Finish(RaceServer server) =>
            PutBeforeTheFinish(((RaceWorld)SlotOf(server, 0).GetType().GetField("World").GetValue(SlotOf(server, 0))).Game);

        private static MethodInfo Private(Type type, string name) => type.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance);

        private static object SlotOf(RaceServer server, int index) =>
            ((Array)typeof(RaceServer).GetField("slots", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(server)).GetValue(index);

        private static bool HasClient(RaceServer server, int index)
        {
            object slot = SlotOf(server, index);
            return (bool)slot.GetType().GetField("HasClient").GetValue(slot);
        }

        // The server has that client and has not sent it away; once the client has gone the place is as new, and says neither.
        private static bool IsKept(RaceServer server, int index)
        {
            object slot = SlotOf(server, index);
            return HasClient(server, index) && !(bool)slot.GetType().GetField("SentAway").GetValue(slot);
        }

        // Closes every connection with none of the server's reasons.
        private static void Shutdown(RaceServer server)
        {
            object manager = typeof(RaceServer).GetField("manager", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(server);
            manager.GetType().GetMethod("Shutdown").Invoke(manager, new object[] { false });
        }

        // The last lap is done, so the server's run finishes on its next tick. Nobody runs here, so unlike in
        // NetReconcileTests there is no step left to the line, and a metre to spare.
        private static void PutBeforeTheFinish(ChainRushGame run)
        {
            SimSnapshot now = run.CaptureSnapshot();
            CircuitRace.Snapshot circuitNow = now.Circuit;
            LapCounter.Snapshot laps = circuitNow.Laps;
            int lapCount = laps.LapEndTicks.Length;
            laps.Completed = lapCount - 1;
            laps.NextCheckpoint = laps.CheckpointTicks.Length / lapCount;
            laps.Progress = run.Circuit.Definition.LapLength * lapCount + 1d;
            circuitNow.Laps = laps;
            run.RestoreSnapshot(new SimSnapshot(now.Tick, now.Racer, now.Position, circuitNow));
        }

        // Waits until it is so, or that many seconds; the caller asserts which.
        private static IEnumerator Until(Func<bool> done, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
        }
    }
}
