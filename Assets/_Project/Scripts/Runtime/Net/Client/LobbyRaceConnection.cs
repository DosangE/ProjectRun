using System;
using System.Collections;
using System.Collections.Generic;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Flow.Multi;
using ProtoHarness.Net.Protocol;
using ProtoHarness.Net.Server;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProtoHarness.Net.Client
{
    // A RaceClient for a player who joins from the lobby (MultiLaunch), and the one place that takes such a race down
    // again: it lets go of the server, brings the lobby back if the race scene had taken its place, and only then removes
    // the client. The client outlives scene changes, so whoever loaded the lobby around it would leave it holding worlds
    // that are gone; removed before the lobby is up, it would give the stopped worlds their keys back.
    // It ends when the player leaves, when the server cannot be reached in time, and when the race is lost before this
    // racer's finish. After the finish the result stays up whatever becomes of the server, which ends the connection itself
    // once the race is over for everybody (RaceServer.OverReason): another race on it is another connection, which the lobby
    // makes with the same address and password (RaceAgain, MultiLaunch.EndToJoinAgain).
    [DefaultExecutionOrder(60)]
    public sealed class LobbyRaceConnection : MonoBehaviour, IRaceConnection
    {
        // How long the player waits for a server that does not answer (user 2026-12-28); the transport alone would take 60 s.
        public const float ConnectSeconds = 10f;

        private RaceClient client;
        private float beganAt;
        private bool ending;
        private string reason;
        private RaceAddress address;
        // Only for another race on this server; gone with this object.
        private string password;
        private bool joinsAgain;
        private RaceResultLine[] results = Array.Empty<RaceResultLine>();
        private int resultsStandings;
        private int resultsOrder;
        // Null until the connection is over after this racer's finish.
        private string resultsNotice;

        public RaceRoom Room => client.Room;
        public float RoomSecondsLeft => client.RoomSecondsLeft;
        public bool HasSetup => client.Round != 0;
        public RunnerProfile OwnRunner => client.OwnRunner;
        public bool IsAssembled => client.Predictor != null;
        public RaceClient Client => client;

        // Made again only when new standings or a new order have come.
        public IReadOnlyList<RaceResultLine> Results
        {
            get
            {
                if (client.Standings == null || (resultsStandings == client.StandingsReceived && resultsOrder == client.OrderReceived)) return results;
                resultsStandings = client.StandingsReceived;
                resultsOrder = client.OrderReceived;
                results = Array.ConvertAll(RaceStandingsText.Lines(client.Standings, client.Order, client.You, client.RacerNames), line =>
                    new RaceResultLine(line.Place, line.Name, line.Status, line.IsYou,
                        line.Of == RaceStandings.Status.Waiting || line.Of == RaceStandings.Status.Running,
                        line.Of == RaceStandings.Status.Failed || line.Of == RaceStandings.Status.Left));
                return results;
            }
        }

        public string ResultsNotice => resultsNotice ?? "";

        // Not before the server has let go: until the race is over for everybody it takes no one in. A server that was lost
        // may still be at it, and says so to whoever joins.
        public bool CanRaceAgain => client.Finished && (client.LeftRace || client.Faulted);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register() => MultiLaunch.Connector = Connect;

        private static IRaceConnection Connect(RaceCatalog catalog, RaceAddress address, string password)
        {
            var connection = new GameObject(nameof(LobbyRaceConnection)).AddComponent<LobbyRaceConnection>();
            connection.Begin(catalog, address, password);
            return connection;
        }

        private void Begin(RaceCatalog catalog, in RaceAddress address, string password)
        {
            DontDestroyOnLoad(gameObject);
            this.address = address;
            this.password = password;
            client = gameObject.AddComponent<RaceClient>();
            beganAt = Time.realtimeSinceStartup;
            try
            {
                // No last tick of its own: the server says when a race is over.
                client.Configure(catalog, new KeyboardMouseInputSource(), address.Host, address.Port, 0d, 0d, 1, int.MaxValue,
                    showRemote: true, quitWhenDone: false, password: password);
                client.ChoosesByHand = true;
                client.Begin();
            }
            catch (Exception e)
            {
                // Recovered by telling the player and taking down what there is, as for a server that does not answer.
                Debug.LogException(e, this);
                End(TextOf(RaceClient.ConnectFailedReason));
            }
        }

        private void Update()
        {
            if (ending) return;
            // The HUD's results hold everyone's places too.
            if (client.StandingsView != null) client.StandingsView.IsHidden = IsOwnRunOver;
            if (client.LeftRace || client.Faulted)
            {
                string because = client.LeftRace ? client.LeftBecause : RaceClient.ConnectionLostReason;
                if (!client.Finished) End(TextOf(because));
                else if (resultsNotice == null) resultsNotice = IsNoNews(because) ? "" : TextOf(because);
                return;
            }
            if (client.Connected || Time.realtimeSinceStartup - beganAt < ConnectSeconds) return;
            Debug.LogWarning($"RACE-LOBBY no server answered within {ConnectSeconds:F0} s; giving up.", this);
            End(TextOf(RaceClient.ConnectFailedReason));
        }

        public void Choose(RunnerProfile runner, bool ready)
        {
            if (runner == null) throw new ArgumentNullException(nameof(runner));
            client.Choose(runner.name, ready);
        }

        public void Leave() => End("");

        public void RaceAgain()
        {
            if (!CanRaceAgain) throw new InvalidOperationException("LobbyRaceConnection: the race is not over for everybody; ask CanRaceAgain.");
            if (ending) return;
            joinsAgain = true;
            End("");
        }

        // With the race over for everybody no place changes any more, so a lost connection takes nothing from the results; the
        // server's reason may just have been lost on the way (RaceClient.LeaveIfLetGo).
        private bool IsNoNews(string because) =>
            because == RaceServer.OverReason || (client.LeftRace && because == RaceClient.ConnectionLostReason && client.IsRaceOver);

        // As the HUD sees it (ChainRushHud): by this player's own world.
        private bool IsOwnRunOver
        {
            get
            {
                ChainRushGame own = client.You < 0 ? null : client.WorldOf(client.You);
                return own != null && (own.HasFinished || own.HasFailed);
            }
        }

        // What the player is told for why a client is out of the race (RaceClient.LeftBecause).
        public static string TextOf(string because)
        {
            switch (because)
            {
                case RaceClient.ConnectFailedReason: return "서버에 접속하지 못했습니다. 주소와 게임 버전을 확인하세요.";
                case RaceServer.WrongPasswordReason: return "암호가 틀렸습니다.";
                case RaceServer.FullReason: return "자리가 없습니다.";
                case RaceServer.AlreadyStartedReason: return "이미 시작한 레이스입니다.";
                case RaceServer.NotFilledReason: return "인원이 차지 않아 닫혔습니다.";
                case RaceServer.NotReadyReason: return "준비 시간이 지났습니다.";
                case RaceServer.NoInputReason: return "입력이 없어 나왔습니다.";
                case RaceServer.TimeLimitReason: return "제한 시간이 지났습니다.";
                case RaceServer.FinishLimitReason: return "1등이 들어온 뒤 제한 시간이 지나 레이스가 끝났습니다.";
                case RaceServer.OverReason: return "레이스가 끝났습니다.";
                case RaceClient.UnknownContentReason:
                case RaceClient.ContentMismatchReason: return "서버와 게임 내용이 다릅니다. 같은 버전인지 확인하세요.";
                case RaceClient.ConnectionLostReason:
                case RaceClient.LeftReason: return "서버와 연결이 끊겼습니다.";
                case RaceServer.ViolationReason:
                case RaceServer.NoHelloReason:
                case RaceServer.ServerErrorReason:
                case RaceClient.LoadFailedReason: return "레이스를 계속할 수 없습니다 (" + because + ").";
                default:
                    Debug.LogError($"LobbyRaceConnection: no text for the reason '{because}'.");
                    return "레이스를 계속할 수 없습니다 (" + because + ").";
            }
        }

        private void End(string why)
        {
            if (ending) return;
            ending = true;
            reason = why;
            StartCoroutine(Close());
        }

        private IEnumerator Close()
        {
            client.Disconnect();
            // Netcode shuts down in its own next update; a manager destroyed while it still listens logs an exception.
            yield return null;
            // The lobby still stands, and nothing is on its way to replace it. Not asked of the scenes or of RaceLaunch: while
            // the race scene loads the lobby is still up, and a client that was let go has dropped its request already.
            if (!client.HasBegunToLoad)
            {
                Finish();
                yield break;
            }
            // Loads on their way (a race scene the client no longer wants, an opponent's world) come first, and this one
            // takes them all down.
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.LoadScene(RaceLaunch.LobbyScene);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != RaceLaunch.LobbyScene) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Finish();
        }

        private void Finish()
        {
            if (joinsAgain) MultiLaunch.EndToJoinAgain(this, address, password);
            else MultiLaunch.End(this, reason);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            // Destroyed from outside: a connection that is no more must not keep the lobby from making another.
            if (ReferenceEquals(MultiLaunch.Current, this)) MultiLaunch.End(this, "");
        }
    }
}
