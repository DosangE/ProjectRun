using ProtoHarness.ChainRush.Bots;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.Net.Client;
using ProtoHarness.Net.Protocol;
using ProtoHarness.Net.Server;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace ProtoHarness.Tests.PlayMode
{
    // The two-racer race over real connections (DESIGN.md P3 C1): a standalone build of the circuit scene is the server
    // (two racer worlds) and, in a second process, a scripted client; the editor is the other client. All three play
    // the runs recorded for their own grid slots. Real time:
    // a run of N ticks takes N / 50 seconds. The last tests are about a client that falls silent or leaves, which the others race on
    // without, about one server that gives several races, and about four racers that touch, draft and catch up (race P). Needs the build (ServerExe), so it is Explicit: it never runs with a group
    // or the merge gate, only when selected by name.
    [Explicit("Needs the race build at NetworkRaceTests.RaceBuildExe and takes several minutes; select it by name.")]
    [Category("NetRace")]
    public sealed class NetworkRaceTests
    {
        private const string CircuitScene = "Assets/_Project/Scenes/ChainRushCircuit.unity";
        private const int BotTicks = 1700;
        private const int GridSeed = 0;
        // RaceClient.OnConnected logs it with the id Netcode gave the client (its LocalClientId). The test assembly does not
        // reference Netcode, so for the editor client this line is where its id is read.
        private const string ConnectedPattern = @"RACE-CLIENT connected as (\d+);";
        // RaceClient.OnOrder logs every order it takes; for the editor client this line is where the sequence is read.
        private const string ClientOrderPattern = @"RACE-CLIENT-ORDER tick=(-?\d+) ([^\r\n]+)";
        // RaceServer.OrderMarginMetres (private there): how far ahead a racer must be to pass another.
        private const double OrderMarginMetres = 1d;
        // How long the player client of a scenario stays after it is done (-raceStaySeconds): long enough for the editor client
        // to be done too and to hear the last standings and orders while both are still in the race.
        private const int StaySeconds = 8;
        // For a server: no end of a race for everybody, so that its clients leave in their own time (M7 6-c).
        private const string ClientsStay = " -raceFinishTimeout 0 -raceResultSeconds 0";
        // More than the bot's run to the finish takes (NetReconcileTests.RaceTicksLimit).
        private const int RaceTicksLimit = 12000;
        // Ticks the clients of a race to the finish get past the recorded one, should an input come late on the way.
        private const int SpareTicks = 500;

        private ChainRushGame game;
        // Listens to the editor's log for the editor client's ConnectedPattern line while a scenario runs; let go in TearDown
        // too, in case the scenario stopped early.
        private Application.LogCallback editorLogWatch;
        // Every process a test started and every client host it made: TearDown ends what is left of them, wherever the test stopped.
        private readonly List<Process> processes = new List<Process>();
        private readonly List<GameObject> hosts = new List<GameObject>();
        private readonly List<Scene> editorOpponentScenes = new List<Scene>();
        private ChainRushGame[] editorWorlds;
        private RunnerMotor player;
        private GrappleController grapple;
        private CircuitRace circuit;
        private float timeScale;

        // Where the build goes and is looked for. Built by hand from the editor, outside the project.
        public static string RaceBuildExe => Path.Combine(Path.GetTempPath(), "ProtoHarnessRaceBuild", "RaceBuild.exe");

        private struct Outcome
        {
            public bool Finished;
            public int Corrections;
            public int OwnCorrections;
            public int StatesCompared;
            public int RemoteSamples;
            public int RemoteMismatches;
            public int RemoteChecked;
            public int RemoteOutOfOrder;
            public float GhostLargestStep;
            public int GhostJumps;
            public int GhostFrames;
            public string ClientB;
            public int BCorrections;
            public int BOwnCorrections;
            public int BCompared;
            public int BRemote;
            public string ServerLog;
            public int[] Ticks;
            public int[] Received;
            public int[] Missed;
            public int[] Late;
            // What the server held against racer i's client (its DONE line's violations= field; -1 when the line has none, which is
            // a build from before the field), and how many "RACE-SERVER-GUARD" lines it logged: one for a client's first
            // violation and one for sending a client away.
            public int[] Violations;
            public int ServerGuardLines;
            // How many input messages each client lost on purpose (lossPct); for the player client its DONE line's inputsLost=
            // field, -1 when the line has none.
            public int EditorInputsLost;
            public int BInputsLost;
            // What each client made of the server's checkpoint for its last tick (RaceClient.Checkpoint: match, mismatch, end, waiting),
            // the server states it ignored, its resynchronizations and the ticks they skipped; for the player client the fields of
            // its DONE line (checkpoint null and the numbers -1 when it has none, which is a build from before them).
            public string EditorCheckpoint;
            public string BCheckpoint;
            public int EditorStatesIgnored;
            public int BStatesIgnored;
            public int EditorResyncs;
            public int BResyncs;
            public int EditorSkipped;
            public int BSkipped;
            // What the editor client's resynchronizations took, all together (ms).
            public double EditorResyncMs;
            // The editor client's fault, or null, and how many "RACE-CLIENT-FAULT" lines the player client logged.
            public string EditorFault;
            public int BFaultLines;
            // The states and positions the server lost on purpose (serverLossPct), both racers' (its DONE lines' lost= field; -1 when
            // they have none, which is a build from before the field).
            public int ServerLost;
            // The client's tick when the editor was held still (stallMs), or -1; and the newest tick of the server's that had come
            // by the frame after it, or -1.
            public int StalledAt;
            public int ServerTickAfterStall;
            // Every state that came to the editor client: its tick, and the input slack the server had for it then.
            public List<(int Tick, int Slack)> EditorSlacks;
            // The ticks the editor client owed and never ran (RaceClient.DroppedTicks).
            public double EditorDropped;
            // The server's count of racer i's missed inputs so far, every 100 ticks (RACE-SERVER-MISSED), by tick.
            public Dictionary<int, int>[] MissedByTick;
            // Whether the server logged that racer i's run ended (a fall or a finish) before its client left.
            public bool[] ServerRunEnded;
            // The end the server sent racer i's client (RACE-SERVER-END), as "<reason>@<tick>"; "none" when there was none within
            // the clients' ticks. ServerEndLines counts every RACE-SERVER-END line for racer i, within the ticks or not.
            public string[] ServerEndOf;
            public int[] ServerEndLines;
            // Which client the server made racer i ("RACE-SERVER client <id> is racer <i>."), and how many such lines it logged.
            public ulong[] RacerClient;
            public int[] RacerClientLines;
            // Server lines (racer assignments or ends) for a racer other than 0 and 1.
            public int StrayRacerLines;
            // The editor client's id, from its "RACE-CLIENT connected as <id>;" line (RaceClient.OnConnected), and how many of
            // those lines it logged.
            public ulong EditorId;
            public int EditorIdLines;
            // The player client's id, from the same line in its log.
            public ulong BId;
            public int BIdLines;
            // The end the editor client took, as "<reason>@<tick>", or "none".
            public string EditorEnded;
            // The player client's DONE line was logged; its ended= field ("<reason>@<tick>" or "none"; null when the line has none,
            // which is a build from before race.end); and whether it logged RACE-CLIENT-TIMEOUT.
            public bool BDone;
            public string BEnded;
            public bool BTimedOut;
            // The newest standings each client holds before anyone leaves (RaceStandings.Describe), which racer
            // each says it is, and how many it took. For the player client, its last "RACE-CLIENT-STANDINGS you=<i> <lines>"
            // line; BStandingsRefused is its log holding a standings message the client threw on.
            public string EditorStandings;
            public int EditorYou;
            public int EditorStandingsCount;
            // The editor client's standings once the player client has left (null when the other racer's line said neither that it
            // left nor that it had ended within a few seconds).
            public string EditorStandingsAfterLeaving;
            public string BStandings;
            public int BYou;
            public int BStandingsLines;
            public bool BStandingsRefused;
            // How many "RACE-SERVER-STANDINGS" lines the server logged before anyone left, and the last of those.
            public int ServerStandingsLines;
            public string ServerLastStandings;
            // Read with EditorStandings: whether the editor client's ghost is still shown, and whether it has a standings panel.
            // BGhostHidden counts the player client's "RACE-CLIENT-GHOST hidden" lines.
            public bool EditorGhostVisible;
            public bool EditorHasStandingsView;
            public int BGhostHidden;
            // The editor's frames while its client is connected: the longest (ms, and the client's tick after it), how many
            // went over 50 ms, the first of those (as "tick:ms"), and the client's tick in the frame its first standings arrived.
            // Only measured, not judged: they tell whether a stall in the editor made its inputs late.
            public float LongestFrameMs;
            public int LongestFrameTick;
            public int SlowFrames;
            public string SlowFrameList;
            public int FirstStandingsTick;
            // The other racer's positions at the editor, as the editor's own clock sees them: its tick when the first arrived
            // and when it finished, the other racer's first tick received, and how many times a tick did not follow the one
            // before by one (a gap, a repeat or a step back). The two racers start together (race.go), so the first arrives a
            // round trip and the input slack after this run started (before the joint start it came later by however long the other
            // process took to start: DECISIONS 2026-10-12 "네트워크 레이스 A").
            public int FirstRemoteAt;
            public int EndAt;
            public int FirstRemoteTick;
            public int RemoteBreaks;
            // The newest order of the running racers each client holds before anyone leaves (RaceOrder.Describe),
            // and how many it took; for the player client its last "RACE-CLIENT-ORDER tick=<t> <places>" line, and
            // BOrderRefused is its log holding an order message the client threw on. The server's "RACE-SERVER-ORDER" lines:
            // how many before anyone left, and the places in the last of those.
            public string EditorOrder;
            public int EditorOrderCount;
            public string BOrder;
            public int BOrderLines;
            public bool BOrderRefused;
            public int ServerOrderLines;
            public string ServerLastOrder;
            // Every order with a place for both racers, as (compared tick, places): the server's "RACE-SERVER-ORDER" lines, the
            // editor client's "RACE-CLIENT-ORDER" lines (from its log as they happen, until the player client leaves) and the
            // player client's. An order with a racer still unplaced comes only between the two racers' first states, in the
            // order the server hands them out, so those are left out.
            public List<(int Tick, string Places)> ServerOrders;
            public List<(int Tick, string Places)> EditorOrders;
            public List<(int Tick, string Places)> BOrders;
            // The other racer's positions as they arrived at the editor, by its tick.
            public List<(int Tick, Vector3 Position)> RemotePositions;
            // The joint start: the server's "RACE-SERVER-GO" lines, the frame each racer started on ("RACE-SERVER racer <i>
            // started on frame <f>", -1 for none) and how many such lines; whether the editor client took the go; the player
            // client's "RACE-CLIENT-GO" and "RACE-CLIENT-COUNTDOWN done" lines.
            public int ServerGoLines;
            public int[] ServerStartFrame;
            public int[] ServerStartLines;
            public bool EditorGo;
            public int BGoLines;
            public int BCountdownLines;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            timeScale = Time.timeScale;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (editorLogWatch != null)
            {
                Application.logMessageReceived -= editorLogWatch;
                editorLogWatch = null;
            }
            foreach (Process process in processes)
            {
                Kill(process);
                process.Dispose();
            }
            processes.Clear();
            if (game != null) game.SetInputSource(new InputReplay(new InputLog()));
            Time.timeScale = timeScale;
            yield return null;
            try
            {
                TestLogs.AssertNoUnexpected();
            }
            finally
            {
                foreach (GameObject host in hosts) if (host != null) UnityEngine.Object.Destroy(host);
                hosts.Clear();
            }
            yield return UnloadEditorOpponentWorlds();
        }

        private IEnumerator UnloadEditorOpponentWorlds()
        {
            for (int i = 0; i < editorOpponentScenes.Count; i++)
                if (editorOpponentScenes[i].IsValid() && editorOpponentScenes[i].isLoaded)
                    yield return SceneManager.UnloadSceneAsync(editorOpponentScenes[i]);
            editorOpponentScenes.Clear();
            editorWorlds = null;
        }

        private IEnumerator LoadEditorWorlds(int count)
        {
            yield return UnloadEditorOpponentWorlds();
            editorWorlds = new ChainRushGame[count];
            editorWorlds[0] = game;
            for (int i = 1; i < count; i++)
            {
#if UNITY_EDITOR
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, RaceWorld.IsolatedLoad);
#endif
                Scene copy = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
                editorOpponentScenes.Add(copy);
                RaceWorld world = RaceWorld.FromScene(copy);
                HideOpponentWorld(copy, world);
                world.Player.Configure(player.Profile);
                editorWorlds[i] = world.Game;
            }
        }

        // Matches RaceAssembler.HideAllButTheRunner for opponent scenes loaded directly in editor tests so opponent HUDs,
        // lights, audio and duplicate roads never overlap the editor client's game view.
        private static void HideOpponentWorld(Scene scene, RaceWorld world)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                foreach (Light lamp in root.GetComponentsInChildren<Light>(true)) lamp.enabled = false;
                foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>(true)) source.mute = true;
                foreach (Renderer shown in root.GetComponentsInChildren<Renderer>(true))
                    if (!shown.transform.IsChildOf(world.Player.transform)) shown.enabled = false;
                foreach (MonoBehaviour behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null || behaviour.transform.IsChildOf(world.Player.transform)) continue;
                    if (behaviour is ChainRushGame || behaviour is CircuitRace || behaviour is RaceAssembler) continue;
                    behaviour.enabled = false;
                }
            }
        }

        // 100 ms round trip (50 ms each way), no jitter, an input slack of 10 ticks (200 ms, more than a slow frame of a busy
        // machine takes; D to H run on 3): nothing arrives late, so the server's
        // two worlds and both clients must agree to the bit, and the other racer is drawn without jumps.
        [UnityTest, Timeout(300000)]
        public IEnumerator TwoClients_FixedDelay_AgreeBitForBitAndTheGhostMovesSmoothly()
        {
            const int ticks = 1000;
            Outcome o = default;
            InputLog editor = null, other = null;
            yield return Scenario(7793, ticks, 10, 50, 0, r => o = r, () =>
            {
                editor = RecordBot(0, BotTicks);
                other = RecordBot(1, BotTicks);
                return (editor, other);
            });
            Debug.Log($"Net race A (rtt 100 ms, buffer 10): {Describe(o)}");
            Assert.That(o.Finished, Is.True, "The editor client did not get to compare the server's last state. " + o.ServerLog);
            AssertStartedTogether(o);
            AssertCheckpointsMatch(o);
            Assert.That(o.OwnCorrections, Is.EqualTo(0), "The editor client's own racer had to be corrected.");
            Assert.That(o.StatesCompared, Is.GreaterThan(900));
            Assert.That(o.BOwnCorrections, Is.EqualTo(0), "The player client's own racer had to be corrected. " + o.ClientB);
            Assert.That(o.BCompared, Is.GreaterThan(900), o.ClientB);
            for (int i = 0; i < 2; i++)
            {
                Assert.That(o.Late[i], Is.EqualTo(0), $"racer {i}: an input came late.");
                Assert.That(o.Missed[i], Is.EqualTo(o.Ticks[i] - o.Received[i]), $"racer {i}: an input was missing in the middle of the run (ticks {o.Ticks[i]}, received {o.Received[i]}, missed {o.Missed[i]}).");
            }
            // The other racer's positions keep arriving: from its first tick, with none missing or out of order (no jitter and no
            // loss on one machine; the channel itself is unreliable and promises neither), for as long as both ran. This run
            // starts half a round trip, the slack and 2 ticks before the server's, so the first arrives a round trip, the slack
            // and 2 ticks after it did (here about 17 ticks, and the frames each message waits for); 25 ticks (0.5 s) leave
            // room for those. The count is judged against the editor's own ticks since the first
            // arrived; 5 ticks cover frames.
            Assert.That(o.FirstRemoteAt, Is.InRange(0, 25), "The other racer must start with this one.");
            Assert.That(o.FirstRemoteTick, Is.EqualTo(0), "The other racer's positions must arrive from its first tick.");
            Assert.That(o.RemoteOutOfOrder, Is.EqualTo(0), "The other racer's applied field ticks must be strictly increasing.");
            Assert.That(o.RemoteBreaks, Is.LessThanOrEqualTo(o.EditorStatesIgnored), "Any gap in applied field ticks must only be from frame coalescing (statesIgnored).");
            Assert.That(o.RemoteSamples + o.EditorStatesIgnored, Is.GreaterThanOrEqualTo(o.EndAt - o.FirstRemoteAt - 5), "The other racer's positions must keep arriving.");
            Assert.That(o.BRemote, Is.GreaterThan(900), o.ClientB);
            // The independent replay includes tick zero.
            int remoteWithin = o.RemotePositions.FindAll(r => r.Tick <= ticks).Count;
            Assert.That(o.RemoteChecked, Is.GreaterThanOrEqualTo(remoteWithin));
            Assert.That(o.RemoteMismatches, Is.EqualTo(0), "Remote positions must match the other grid slot's recording bit for bit.");
            Assert.That(o.GhostJumps, Is.EqualTo(0), $"The ghost jumped (largest step {o.GhostLargestStep:F2} m in a frame).");
            Assert.That(o.ServerRunEnded[0] || o.ServerRunEnded[1], Is.False, "A server run ended with nothing late.");
            // Nobody ended, so both clients' newest standings have both racers running, and each knows which racer it is.
            string standings = Standings(o);
            TestContext.WriteLine("Net race A standings: " + standings);
            Assert.That(o.EditorStandings, Is.EqualTo("0=Running 1=Running"), standings);
            Assert.That(o.BStandings, Is.EqualTo("0=Running 1=Running"), standings + " " + o.ClientB);
            Assert.That(o.EditorYou, Is.EqualTo(RacerOf(o, o.EditorId)), standings);
            Assert.That(o.BYou, Is.EqualTo(RacerOf(o, o.BId)), standings);
            Assert.That(o.BStandingsRefused, Is.False, "The player client refused a standings message. " + o.ClientB);
            // Nobody ended, so neither ghost is hidden; the editor client draws its standings.
            Assert.That(o.EditorHasStandingsView, Is.True, "The editor client has no standings panel.");
            Assert.That(o.EditorGhostVisible, Is.True, "The editor client hid its ghost though the other racer is running. " + standings);
            Assert.That(o.BGhostHidden, Is.EqualTo(0), "The player client hid its ghost though the other racer is running. " + o.ClientB);
            // Different grid slots can produce different progress even under the same bot policy.
            string orders = Orders(o);
            TestContext.WriteLine("Net race A orders: " + orders);
            // The server continues on held controls until the first disconnect. Check that last
            // order independently as well as every change through the checkpoint.
            int together = Math.Min(o.Ticks[0], o.Ticks[1]);
            Assert.That(together, Is.GreaterThanOrEqualTo(ticks));
            List<SimSnapshot> UntilDeparture(int racer, InputLog log)
            {
                var controls = new InputLog();
                for (int t = 0; t < ticks; t++) controls.Add(log[t]);
                TickInput held = ServerInputBuffer.HeldOnly(log[ticks - 1]);
                for (int t = ticks; t < together; t++) controls.Add(held);
                return Play(racer, controls, together);
            }
            var expected = ExpectedOrders(UntilDeparture(0, editor), UntilDeparture(1, other), together);
            Assert.That(expected, Is.Not.Empty);
            string changes = Join(Within(expected, ticks));
            Assert.That(Join(Within(o.ServerOrders, ticks)), Is.EqualTo(changes), orders);
            Assert.That(Join(Within(o.EditorOrders, ticks)), Is.EqualTo(changes), orders);
            Assert.That(Join(Within(o.BOrders, ticks)), Is.EqualTo(changes), orders + " " + o.ClientB);
            string last = expected[expected.Count - 1].Places;
            Assert.That(o.ServerLastOrder, Is.EqualTo(last), orders);
            Assert.That(o.EditorOrder, Is.EqualTo(last), orders);
            Assert.That(o.BOrder, Is.EqualTo(last), orders + " " + o.ClientB);
            Assert.That(o.BOrderRefused, Is.False, "The player client refused an order message. " + o.ClientB);
            // The player client left while its racer ran, and the editor client was still there to hear of it.
            string afterLeaving = $"the editor client's standings after the player client left: \"{o.EditorStandingsAfterLeaving}\".";
            TestContext.WriteLine("Net race A leaving: " + afterLeaving);
            Assert.That(LineOf(o.EditorStandingsAfterLeaving, 1 - o.EditorYou), Is.EqualTo("Left"), afterLeaving);
            Assert.That(LineOf(o.EditorStandingsAfterLeaving, o.EditorYou), Is.EqualTo("Running"), afterLeaving);
        }

        // Jitter of up to 120 ms against a 1-tick slack: inputs arrive late and the server goes on with what was held. A missed jump
        // can make the server's run fall, which since 2026-10-14 puts it back on the track instead of ending it (RunnerMotor
        // .RespawnOnTrack), so within these ticks a run ends only by a finish. When a run does end, the server tells that racer's client (race.end), which ends its own run
        // on the same tick. So each client finishes, with no timeout: by comparing the checkpoint for its last tick, or by taking the
        // end of a server run that ended within its ticks. Each client takes exactly the end of its own racer, at the same tick
        // and for the same reason, and none ("none") when its racer's run did not end within the ticks. Every correction still
        // needs a missed input on the server to come from.
        // Judged from the logs: the server's "RACE-SERVER client <id> is racer <i>." and "RACE-SERVER-END racer=<i> reason=<r>
        // tick=<t>" lines (t <= the clients' ticks), each client's own "RACE-CLIENT connected as <id>;" line (the editor's read
        // from its log as it happens, the player client's from its log file), the player client's "RACE-CLIENT-DONE ...
        // ended=<r>@<t>|none" line and the absence of "RACE-CLIENT-TIMEOUT" in it, and the editor client's predictor
        // (ServerEnded, EndReason, EndTick). The pairing is written to the test's output on every run.
        [UnityTest, Timeout(300000)]
        public IEnumerator TwoClients_WithJitterBeyondTheBuffer_EachFinishesWithoutTimeoutAndIsToldOfItsServerRunsEnd_AndCorrectionsHaveACause()
        {
            const int ticks = 1000;
            Outcome o = default;
            yield return Scenario(7794, ticks, 1, 30, 120, r => o = r);
            int editorRacer = RacerOf(o, o.EditorId);
            int bRacer = RacerOf(o, o.BId);
            // Written for every run, before any judgement, so the result XML holds which client was which racer and what each was told.
            string pairing = $"server ends within {ticks} ticks: racer 0 {o.ServerEndOf[0]} ({o.ServerEndLines[0]} END lines), racer 1 {o.ServerEndOf[1]} ({o.ServerEndLines[1]} END lines); " +
                             $"racers: 0 = client {o.RacerClient[0]} ({o.RacerClientLines[0]} lines), 1 = client {o.RacerClient[1]} ({o.RacerClientLines[1]} lines), stray racer lines {o.StrayRacerLines}; " +
                             $"editor client {o.EditorId} ({o.EditorIdLines} connected lines) is racer {editorRacer}, ended {o.EditorEnded}; " +
                             $"player client {o.BId} ({o.BIdLines} connected lines) is racer {bRacer}, ended {o.BEnded ?? "(no ended= field)"}.";
            TestContext.WriteLine("Net race B pairing: " + pairing);
            Debug.Log($"Net race B (30 ms + 0..120 ms jitter, buffer 1): {Describe(o)}; {pairing}");
            TestContext.WriteLine("Net race B states: " + States(o));
            Assert.That(o.Finished, Is.True, "The editor client neither compared the state for its last tick nor took the server's end. " + o.ServerLog);
            AssertStartedTogether(o);
            Assert.That(o.BTimedOut, Is.False, "The player client timed out. " + o.ClientB);
            Assert.That(o.BDone, Is.True, "The player client did not finish. " + o.ClientB);
            Assert.That(o.BEnded, Is.Not.Null, "The player client's DONE line has no ended= field: the race build predates race.end. Rebuild it. " + o.ClientB);
            // Each client is matched to its racer by its id: its own connected line, and the server's assignment line.
            Assert.That(o.EditorIdLines, Is.EqualTo(1), "The editor client must log exactly one 'RACE-CLIENT connected as' line. " + pairing);
            Assert.That(o.BIdLines, Is.EqualTo(1), "The player client must log exactly one 'RACE-CLIENT connected as' line. " + pairing + " " + o.ClientB);
            Assert.That(o.StrayRacerLines, Is.EqualTo(0), "The server logged a racer other than 0 and 1. " + pairing + " " + o.ServerLog);
            for (int i = 0; i < 2; i++)
            {
                Assert.That(o.RacerClientLines[i], Is.EqualTo(1), $"racer {i} must be given to exactly one client. " + pairing + " " + o.ServerLog);
                Assert.That(o.ServerEndLines[i], Is.LessThanOrEqualTo(1), $"racer {i}'s run can end only once. " + pairing + " " + o.ServerLog);
            }
            Assert.That(o.EditorId, Is.Not.EqualTo(o.BId), "The two clients must have different ids. " + pairing);
            Assert.That(editorRacer, Is.GreaterThanOrEqualTo(0), "The server made no racer of the editor client. " + pairing + " " + o.ServerLog);
            Assert.That(bRacer, Is.GreaterThanOrEqualTo(0), "The server made no racer of the player client. " + pairing + " " + o.ServerLog);
            // Each client takes exactly its own racer's end ("none" for a racer whose run did not end within the ticks).
            Assert.That(o.EditorEnded, Is.EqualTo(o.ServerEndOf[editorRacer]), $"The editor client (racer {editorRacer}) must take its own racer's end and no other. " + pairing + " " + o.ServerLog);
            Assert.That(o.BEnded, Is.EqualTo(o.ServerEndOf[bRacer]), $"The player client (racer {bRacer}) must take its own racer's end and no other. " + pairing + " " + o.ClientB);
            Assert.That(o.Missed[0] + o.Missed[1], Is.GreaterThan(0), "The jitter should have made some inputs late.");
            Assert.That(o.Corrections + o.BCorrections, Is.LessThanOrEqualTo(o.Missed[0] + o.Missed[1]), "A correction without a missed input on the server has no cause.");
            // Both clients, the other racer's too, hear of every end within the ticks as the server had it; a racer whose run
            // did not end within them is running, or ended after them.
            string standings = Standings(o);
            TestContext.WriteLine("Net race B standings: " + standings);
            Assert.That(o.BStandingsRefused, Is.False, "The player client refused a standings message. " + o.ClientB);
            Assert.That(o.EditorYou, Is.EqualTo(editorRacer), standings);
            Assert.That(o.BYou, Is.EqualTo(bRacer), standings);
            for (int i = 0; i < 2; i++)
            {
                Assert.That(FitsTheServersEnd(LineOf(o.EditorStandings, i), o.ServerEndOf[i], ticks), Is.True, $"The editor client's standings for racer {i} against the server's end {o.ServerEndOf[i]}. " + standings + " " + pairing);
                Assert.That(FitsTheServersEnd(LineOf(o.BStandings, i), o.ServerEndOf[i], ticks), Is.True, $"The player client's standings for racer {i} against the server's end {o.ServerEndOf[i]}. " + standings + " " + pairing);
            }
            // Each client's ghost is hidden exactly when its newest standings say the other racer's run has ended.
            bool editorOtherEnded = HasEnded(LineOf(o.EditorStandings, 1 - editorRacer));
            bool bOtherEnded = HasEnded(LineOf(o.BStandings, 1 - bRacer));
            TestContext.WriteLine($"Net race B ghosts: editor client visible {o.EditorGhostVisible} (other ended {editorOtherEnded}), player client hidden lines {o.BGhostHidden} (other ended {bOtherEnded}).");
            Assert.That(o.EditorHasStandingsView, Is.True, "The editor client has no standings panel.");
            Assert.That(o.EditorGhostVisible, Is.EqualTo(!editorOtherEnded), "The editor client's ghost against its standings. " + standings);
            Assert.That(o.BGhostHidden, Is.EqualTo(bOtherEnded ? 1 : 0), "The player client's ghost against its standings. " + standings + " " + o.ClientB);
            // With jitter the runs differ, so the order is only recorded; every order message must still be taken.
            string orders = Orders(o);
            TestContext.WriteLine("Net race B orders: " + orders);
            Assert.That(o.EditorOrderCount, Is.GreaterThan(0), "The editor client took no order. " + orders);
            Assert.That(o.BOrderLines, Is.GreaterThan(0), "The player client took no order. " + orders + " " + o.ClientB);
            Assert.That(o.BOrderRefused, Is.False, "The player client refused an order message. " + o.ClientB);
        }

        // Two different runs: the same bot, but the player client's racer weaves (a longer, slower line) early and the editor
        // client's racer later and for longer, so the editor's racer leads first and the other passes it. Both runs are first
        // played offline here; the order the server must reach is what RaceOrder makes of those two runs tick by tick. Then
        // over 100 ms round trip with no jitter (nothing late): both clients are never corrected, the other racer's positions
        // at the editor are its offline run's to the bit, and the server and both clients go through exactly that order.
        [UnityTest, Timeout(300000)]
        public IEnumerator TwoClients_DifferentRuns_TheOrderSwapsAsTheRunsSay_AndEveryoneAgrees()
        {
            const int ticks = 1000;
            const int playerWeaveFrom = 100, playerWeaveTo = 300, editorWeaveFrom = 400, editorWeaveTo = 800;
            Outcome o = default;
            List<SimSnapshot> editorRun = null, playerRun = null;
            List<(int Tick, string Places)> expected = null;
            yield return Scenario(7795, ticks, 10, 50, 0, r => o = r, () =>
            {
                InputLog editorLog = RecordBot(0, BotTicks, editorWeaveFrom, editorWeaveTo);
                InputLog playerLog = RecordBot(1, BotTicks, playerWeaveFrom, playerWeaveTo);
                editorRun = Play(0, editorLog, ticks);
                playerRun = Play(1, playerLog, ticks);
                // Offline the editor's racer is 0. The premise: it leads, then the other passes it.
                expected = ExpectedOrders(editorRun, playerRun, ticks);
                string offline = string.Join(", ", expected.ConvertAll(e => $"{e.Tick}:{e.Places}"));
                TestContext.WriteLine($"Net race C offline orders (0 = editor): {offline}; progress at tick {ticks}: editor {editorRun[ticks].Circuit.Laps.Progress:F2} m, player {playerRun[ticks].Circuit.Laps.Progress:F2} m.");
                int led = expected.FindIndex(e => e.Places == "0=1 1=2");
                Assert.That(led, Is.GreaterThanOrEqualTo(0), "Premise: offline, the editor's racer must lead at some point. " + offline);
                Assert.That(expected.FindIndex(led, e => e.Places == "0=2 1=1"), Is.GreaterThan(led), "Premise: offline, the other racer must pass the editor's racer after it led. " + offline);
                return (editorLog, playerLog);
            });
            int editorRacer = RacerOf(o, o.EditorId);
            int bRacer = RacerOf(o, o.BId);
            Debug.Log($"Net race C (rtt 100 ms, buffer 10, different runs): {Describe(o)}; editor client is racer {editorRacer}, player client is racer {bRacer}.");
            Assert.That(o.Finished, Is.True, "The editor client did not get to compare the server's last state. " + o.ServerLog);
            Assert.That(o.BDone, Is.True, "The player client did not finish. " + o.ClientB);
            AssertStartedTogether(o);
            AssertCheckpointsMatch(o);
            Assert.That(editorRacer, Is.GreaterThanOrEqualTo(0), "The server made no racer of the editor client. " + o.ServerLog);
            Assert.That(bRacer, Is.EqualTo(1 - editorRacer), "The player client must be the other racer. " + o.ServerLog);
            Assert.That(o.OwnCorrections, Is.EqualTo(0), "The editor client's own racer had to be corrected.");
            Assert.That(o.StatesCompared, Is.GreaterThan(900));
            Assert.That(o.BOwnCorrections, Is.EqualTo(0), "The player client's own racer had to be corrected. " + o.ClientB);
            Assert.That(o.BCompared, Is.GreaterThan(900), o.ClientB);
            for (int i = 0; i < 2; i++) Assert.That(o.Late[i], Is.EqualTo(0), $"racer {i}: an input came late.");
            Assert.That(o.ServerEndOf[0] == "none" && o.ServerEndOf[1] == "none", Is.True, $"No run may end within {ticks} ticks: racer 0 {o.ServerEndOf[0]}, racer 1 {o.ServerEndOf[1]}. " + o.ServerLog);

            // The other racer's positions at the editor are the player's offline run, to the bit, from its first tick.
            int remoteChecked = 0, remoteMismatches = 0;
            string firstMismatch = "";
            foreach ((int tick, Vector3 position) in o.RemotePositions)
            {
                if (tick > ticks) continue;
                remoteChecked++;
                Vector3 offline = playerRun[tick].Position;
                if (BitConverter.SingleToInt32Bits(offline.x) == BitConverter.SingleToInt32Bits(position.x)
                    && BitConverter.SingleToInt32Bits(offline.y) == BitConverter.SingleToInt32Bits(position.y)
                    && BitConverter.SingleToInt32Bits(offline.z) == BitConverter.SingleToInt32Bits(position.z)) continue;
                if (remoteMismatches == 0) firstMismatch = $" first at tick {tick}: received {position:F4}, offline {offline:F4}.";
                remoteMismatches++;
            }
            TestContext.WriteLine($"Net race C remote positions: {o.RemotePositions.Count} received, {remoteChecked} within {ticks} ticks checked against the player's offline run, {remoteMismatches} differ.{firstMismatch}");
            Assert.That(o.FirstRemoteTick, Is.EqualTo(0), "The other racer's positions must arrive from its first tick.");
            Assert.That(o.RemoteBreaks, Is.EqualTo(0), "The other racer's positions must arrive one tick after another.");
            Assert.That(remoteChecked, Is.GreaterThan(ticks / 2), "Too few of the other racer's positions to judge.");
            Assert.That(remoteMismatches, Is.EqualTo(0), "The other racer's positions must be its offline run's." + firstMismatch);

            // The server's order, and each client's, is the offline one (with the server's racer numbers) within the ticks.
            List<(int Tick, string Places)> want = editorRacer == 0 ? expected : expected.ConvertAll(e => (e.Tick, Swapped(e.Places)));
            string sequences = $"expected {Join(want)}; server {Join(Within(o.ServerOrders, ticks))}; editor client {Join(Within(o.EditorOrders, ticks))}; player client {Join(Within(o.BOrders, ticks))}.";
            TestContext.WriteLine("Net race C orders: " + sequences);
            Assert.That(Join(Within(o.ServerOrders, ticks)), Is.EqualTo(Join(want)), "The server's order must be what the two runs make of it. " + sequences);
            Assert.That(Join(Within(o.EditorOrders, ticks)), Is.EqualTo(Join(want)), "The editor client must take every order the server made. " + sequences);
            Assert.That(Join(Within(o.BOrders, ticks)), Is.EqualTo(Join(want)), "The player client must take every order the server made. " + sequences + " " + o.ClientB);
            Assert.That(o.BOrderRefused, Is.False, "The player client refused an order message. " + o.ClientB);
        }

        // 5 % of the clients' input messages are lost, over 100 ms round trip with no jitter and an input slack of 3 ticks. A
        // tick's controls go out in 8 messages, a tick apart, so nearly every lost message is made up for before the server
        // needs what it carried; the honest clients finish, and the server holds nothing against either.
        [UnityTest, Timeout(300000)]
        public IEnumerator TwoClients_WithInputLoss_BothFinishAndHardlyAnInputIsMissed()
        {
            const int ticks = 1000;
            Outcome o = default;
            yield return Scenario(7796, ticks, 3, 50, 0, r => o = r, lossPct: 5);
            // The server runs on without inputs until the clients have left; those ticks are not the loss's doing.
            int missed = 0;
            for (int i = 0; i < 2; i++) missed += o.Missed[i] - Math.Max(0, o.Ticks[i] - ticks);
            int lost = o.EditorInputsLost + o.BInputsLost;
            string loss = $"input messages lost: editor client {o.EditorInputsLost}, player client {o.BInputsLost}; inputs missed within {ticks} ticks: {missed} on both racers; violations: racer 0 {o.Violations[0]}, racer 1 {o.Violations[1]}, {o.ServerGuardLines} guard lines.";
            TestContext.WriteLine("Net race D loss: " + loss);
            TestContext.WriteLine("Net race D states: " + States(o));
            Debug.Log($"Net race D (rtt 100 ms, buffer 3, 5 % of the inputs lost): {Describe(o)}; {loss}");
            Assert.That(o.Finished, Is.True, "The editor client did not get to compare the server's last state. " + o.ServerLog);
            Assert.That(o.BTimedOut, Is.False, "The player client timed out. " + o.ClientB);
            Assert.That(o.BDone, Is.True, "The player client did not finish. " + o.ClientB);
            AssertStartedTogether(o);
            Assert.That(o.StatesCompared, Is.GreaterThan(900));
            Assert.That(o.BCompared, Is.GreaterThan(900), o.ClientB);
            for (int i = 0; i < 2; i++)
            {
                Assert.That(o.Violations[i], Is.EqualTo(0), $"racer {i}: the server held something against an honest client (-1: the race build is too old, rebuild it). " + loss + " " + o.ServerLog);
                Assert.That(o.Ticks[i], Is.GreaterThanOrEqualTo(ticks), $"racer {i}: the server's run must have gone past the clients' ticks. " + o.ServerLog);
            }
            Assert.That(o.ServerGuardLines, Is.EqualTo(0), "The server warned about a client or sent one away. " + o.ServerLog);
            Assert.That(o.EditorInputsLost, Is.GreaterThan(0), "The editor client lost no message, so this says nothing about loss. " + loss);
            Assert.That(o.BInputsLost, Is.GreaterThan(0), "The player client lost no message, so this says nothing about loss (-1: the race build is too old, rebuild it). " + loss);
            // Sent once, every lost message would be a missed input: about 50 a client. Sent again a tick later, and again a tick
            // after that, a tick is missed only when every message that could still come in time is lost: with 3
            // ticks of slack that is 3 in a row (0.05^3, one tick in 8000), with one tick of it gone to frame timing 2 in a row
            // (0.05^2, about 5 in both runs). A quarter of the lost messages (about 25) leaves room for that and for a slow
            // frame or two, and is far below what sending once would give.
            Assert.That(missed, Is.LessThanOrEqualTo(lost / 4), "Sending the inputs again must make up for nearly every lost message. " + loss);
        }

        // What the race has to stand (PROPOSAL_M7 5, step 1): 100 ms round trip, up to 30 ms of jitter each way, and 2 % of the
        // unreliable messages lost both ways, so inputs, states and positions are lost and overtake each other. Neither client's
        // prediction breaks, both finish, and the server holds nothing against either. A missed input shortly before the last
        // tick can make an honest client's state for it differ, so the checkpoints are only recorded.
        [UnityTest, Timeout(300000)]
        public IEnumerator TwoClients_WithJitterAndLossBothWays_BothFinishWithoutAFault()
        {
            const int ticks = 1000;
            Outcome o = default;
            yield return Scenario(7797, ticks, 3, 50, 30, r => o = r, lossPct: 2, serverLossPct: 2);
            string states = States(o);
            TestContext.WriteLine("Net race E states: " + states);
            Debug.Log($"Net race E (rtt 100 ms + 0..30 ms jitter each way, buffer 3, 2 % lost both ways): {Describe(o)}; {states}");
            AssertBothFinishedWithoutAFault(o, states);
            Assert.That(o.EditorInputsLost + o.BInputsLost, Is.GreaterThan(0), "The clients lost no message, so this says nothing about loss. " + states);
            Assert.That(o.ServerLost, Is.GreaterThan(0), "The server lost no message, so this says nothing about loss (-1: the race build is too old, rebuild it). " + states + " " + o.ServerLog);
        }

        // Far worse than what the race has to stand: up to 120 ms of jitter each way and 5 % of the unreliable messages lost both
        // ways (PROPOSAL_M7_SECURITY 8, rate and violations). Inputs may come late and correct the clients, but none of it is their
        // doing, so the server holds nothing against either and sends neither away.
        [UnityTest, Timeout(300000)]
        public IEnumerator TwoClients_WithHeavyJitterAndLoss_AreNotTakenForAttackers()
        {
            const int ticks = 1000;
            Outcome o = default;
            yield return Scenario(7814, ticks, 3, 50, 120, r => o = r, lossPct: 5, serverLossPct: 5);
            string states = States(o);
            TestContext.WriteLine("Net race L states: " + states);
            Debug.Log($"Net race L (rtt 100 ms + 0..120 ms jitter each way, buffer 3, 5 % lost both ways): {Describe(o)}; {states}");
            AssertBothFinishedWithoutAFault(o, states);
            Assert.That(o.EditorInputsLost, Is.GreaterThan(0), "The editor client lost no message, so this says nothing about loss. " + states);
            Assert.That(o.BInputsLost, Is.GreaterThan(0), "The player client lost no message, so this says nothing about loss. " + states);
            Assert.That(o.ServerLost, Is.GreaterThan(0), "The server lost no message, so this says nothing about loss. " + states + " " + o.ServerLog);
        }

        // The editor's main thread stands still once for 600 ms in the middle of the race, over 100 ms round trip: the server
        // runs on and gets ahead of the editor client, which on waking runs the ticks it owes before it looks at the server's
        // newest state, and is ahead again without a resynchronization. The server missed the inputs of the standstill, so the
        // client is corrected, and the checkpoints are only recorded.
        [UnityTest, Timeout(300000)]
        public IEnumerator TwoClients_WhenTheEditorStandsStillFor600Ms_ItCatchesUpWithoutAResynchronizationAndBothFinish()
        {
            const int ticks = 1000;
            const int stallTick = 400;
            Outcome o = default;
            yield return Scenario(7798, ticks, 3, 50, 0, r => o = r, stallTick: stallTick, stallMs: 600);
            string states = States(o);
            TestContext.WriteLine("Net race F states: " + states);
            Debug.Log($"Net race F (rtt 100 ms, buffer 3, the editor held still for 600 ms): {Describe(o)}; {states}");
            Assert.That(o.StalledAt, Is.GreaterThanOrEqualTo(stallTick).And.LessThan(ticks), "Premise: the editor must have stood still in the middle of the race. " + states);
            AssertBothFinishedWithoutAFault(o, states);
            Assert.That(o.EditorResyncs, Is.EqualTo(0), "The ticks the editor client owed must have put it ahead of the server again. " + states);
        }

        // All of what the race has to stand at once (PROPOSAL_M7 5, step 1): the jitter and the loss of E and the standstill of F.
        // The input slack is what tells whether the inputs come in time: it must be there from the start, be back within two
        // seconds of the standstill and stay, and then hardly an input may be missed. A lost message makes a gap, and the slack
        // at that moment 0, so it is judged by medians of half a second: the one that ends when the two seconds are over, and
        // every one after it up to the end. The smallest values are recorded. The slack is the editor client's, which stood still.
        [UnityTest, Timeout(300000)]
        public IEnumerator TwoClients_WithJitterLossAndAStandstill_KeepTheirInputSlack()
        {
            const int ticks = 1000;
            const int stallTick = 400;
            const int firstSecond = 50, twoSeconds = 100, medianOf = 25;
            Outcome o = default;
            yield return Scenario(7799, ticks, 3, 50, 30, r => o = r, lossPct: 2, serverLossPct: 2, stallTick: stallTick, stallMs: 600);
            string states = States(o);
            TestContext.WriteLine("Net race G states: " + states);
            Debug.Log($"Net race G (rtt 100 ms + 0..30 ms jitter each way, buffer 3, 2 % lost both ways, the editor held still for 600 ms): {Describe(o)}; {states}");

            // Written before any judgement. By the server's ticks, whatever order the states came in.
            var slacks = new List<(int Tick, int Slack)>(o.EditorSlacks);
            slacks.Sort((a, b) => a.Tick.CompareTo(b.Tick));
            List<int> atFirst = slacks.FindAll(s => s.Tick < firstSecond).ConvertAll(s => s.Slack);
            int recovered = o.ServerTickAfterStall + twoSeconds;
            List<(int Tick, int Slack)> later = slacks.FindAll(s => s.Tick >= recovered && s.Tick <= ticks);
            List<int> afterTwoSeconds = later.GetRange(0, Math.Min(medianOf, later.Count)).ConvertAll(s => s.Slack);
            // The newest tick the editor client had heard of is a little behind the server's own, so the deadline is, if anything, early.
            List<int> byTheDeadline = slacks.FindAll(s => s.Tick > recovered - medianOf && s.Tick <= recovered).ConvertAll(s => s.Slack);
            // Every half second from that one on, one state further each time: two medians alone would not see it leave between them.
            List<int> fromTheDeadline = slacks.FindAll(s => s.Tick > recovered - medianOf && s.Tick <= ticks).ConvertAll(s => s.Slack);
            double lowest = double.PositiveInfinity, highest = double.NegativeInfinity;
            for (int i = 0; i + medianOf <= fromTheDeadline.Count; i++)
            {
                double median = Median(fromTheDeadline.GetRange(i, medianOf));
                lowest = Math.Min(lowest, median);
                highest = Math.Max(highest, median);
            }
            int editorRacer = RacerOf(o, o.EditorId);
            // The server's counts come every 100 ticks: from the last one within those two seconds, so that no tick after them
            // goes uncounted. It is after the standstill, and what is missed between it and the deadline counts as well.
            int countedFrom = recovered / 100 * 100;
            // And from the first one after them, by its own number of ticks: the longer count alone would allow more in this part.
            int countedFromAfter = (recovered + 99) / 100 * 100;
            string slack = $"slack in the first {firstSecond} ticks: {atFirst.Count} states, median {Median(atFirst)}, smallest {Smallest(atFirst)}; " +
                           $"the server was at tick {o.ServerTickAfterStall} after the standstill; the {medianOf} ticks up to tick {recovered}: median of {byTheDeadline.Count} states {Median(byTheDeadline)}, smallest {Smallest(byTheDeadline)}; from there on: median of {afterTwoSeconds.Count} states {Median(afterTwoSeconds)}, smallest {Smallest(afterTwoSeconds)}, smallest up to tick {ticks} {Smallest(later.ConvertAll(s => s.Slack))}, medians of every {medianOf} states up to there {lowest}..{highest}; " +
                           $"the editor client is racer {editorRacer}.";
            TestContext.WriteLine("Net race G slack: " + slack);

            Assert.That(o.StalledAt, Is.GreaterThanOrEqualTo(stallTick).And.LessThan(ticks), "Premise: the editor must have stood still in the middle of the race. " + states);
            AssertBothFinishedWithoutAFault(o, states);
            Assert.That(o.EditorInputsLost + o.BInputsLost, Is.GreaterThan(0), "The clients lost no message, so this says nothing about loss. " + states);
            Assert.That(o.ServerLost, Is.GreaterThan(0), "The server lost no message, so this says nothing about loss (-1: the race build is too old, rebuild it). " + states + " " + o.ServerLog);
            Assert.That(atFirst.Count, Is.GreaterThan(firstSecond / 2), "Too few states of the first second to judge. " + slack);
            Assert.That(Median(atFirst), Is.GreaterThanOrEqualTo(1d), "The inputs must have come in time from the start. " + slack);
            Assert.That(o.ServerTickAfterStall, Is.GreaterThan(stallTick / 2), "Premise: the server's tick after the standstill must be known. " + slack);
            Assert.That(byTheDeadline.Count, Is.GreaterThan(medianOf / 2), "Too few states before the two seconds were over to judge. " + slack);
            Assert.That(Median(byTheDeadline), Is.InRange(1d, 6d), "The slack must be back within two seconds of the standstill. " + slack);
            Assert.That(afterTwoSeconds.Count, Is.EqualTo(medianOf), "Too few states after the standstill to judge. " + slack);
            Assert.That(Median(afterTwoSeconds), Is.InRange(1d, 6d), "The slack must stay once it is back. " + slack);
            Assert.That(lowest, Is.InRange(1d, 6d), "The slack must stay to the end, not run out again. " + slack);
            Assert.That(highest, Is.InRange(1d, 6d), "The slack must stay to the end, not grow again. " + slack);

            Assert.That(editorRacer, Is.GreaterThanOrEqualTo(0), "The server made no racer of the editor client. " + slack + " " + o.ServerLog);
            Assert.That(countedFromAfter, Is.LessThan(ticks), "The standstill came too late to judge what follows it. " + slack);
            // The other client's too, which never stood still.
            for (int i = 0; i < 2; i++)
            {
                Dictionary<int, int> missedBy = o.MissedByTick[i];
                Assert.That(missedBy.ContainsKey(countedFrom) && missedBy.ContainsKey(countedFromAfter) && missedBy.ContainsKey(ticks), Is.True, $"The server logged no count of racer {i}'s missed inputs at ticks {countedFrom}, {countedFromAfter} and {ticks} (the race build may be too old, rebuild it). " + slack + " " + o.ServerLog);
                int missed = missedBy[ticks] - missedBy[countedFrom];
                int missedAfter = missedBy[ticks] - missedBy[countedFromAfter];
                string missedText = $"racer {i}'s inputs ({(i == editorRacer ? "editor" : "player")} client) missed from tick {countedFrom} to {ticks}: {missed} (before: {missedBy[countedFrom]}), from tick {countedFromAfter}: {missedAfter}.";
                TestContext.WriteLine("Net race G missed: " + missedText);
                Assert.That(missedAfter, Is.LessThan((ticks - countedFromAfter) * 0.01d), "Fewer than 1 % of the inputs may be missed once the slack is back. " + missedText + " " + slack);
                // Of the ticks after the deadline, though those before it are counted too.
                Assert.That(missed, Is.LessThan((ticks - recovered) * 0.01d), "Fewer than 1 % of the inputs may be missed from the two seconds on. " + missedText + " " + slack);
            }
        }

        // The editor stands still for 2 s: more than the 64 ticks it can make up for (RaceClock.MaxOwedTicks). The server is
        // still ahead when they have been run, so the editor client goes to the server's state and on from there instead of
        // breaking. The controls after that are not those of the recorded run (InputReplay plays its log in order), so
        // nothing is held against a recording, and the checkpoints are only recorded.
        [UnityTest, Timeout(300000)]
        public IEnumerator TwoClients_WhenTheEditorStandsStillForTwoSeconds_ItResynchronizesAndBothFinish()
        {
            const int ticks = 1000;
            const int stallTick = 400;
            Outcome o = default;
            yield return Scenario(7800, ticks, 3, 50, 0, r => o = r, stallTick: stallTick, stallMs: 2000);
            string states = States(o);
            TestContext.WriteLine("Net race H states: " + states);
            Debug.Log($"Net race H (rtt 100 ms, buffer 3, the editor held still for 2000 ms): {Describe(o)}; {states}");
            Assert.That(o.StalledAt, Is.GreaterThanOrEqualTo(stallTick).And.LessThan(ticks), "Premise: the editor must have stood still in the middle of the race. " + states);
            AssertBothFinishedWithoutAFault(o, states);
            Assert.That(o.EditorResyncs, Is.GreaterThanOrEqualTo(1), "The server must have got ahead of the editor client. " + states);
        }

        // ---- one is not there any more ---------------------------------------------------------------------

        // The player client loses everything it sends, so the server hears no input from it once the race is on. It is sent
        // away and told why, without a fault of its own, and the editor client races on to the finish: it hears its end and a
        // place that is final. Nobody broke a rule, so nothing is held against either.
        [UnityTest, Timeout(600000)]
        public IEnumerator TwoClients_WhenOneSendsNoInput_ItIsSentAway_AndTheOtherFinishesWithAFinalPlace()
        {
            const ushort port = 7811;
            RequireBuild();
            yield return Load();
            InputLog log = RecordBotToFinish(0);
            InputLog otherLog = RecordBotToFinish(1);
            int ticks = Math.Max(log.Count, otherLog.Count) + SpareTicks;
            string logFile = LogPath($"input-{port}.bin"), serverLog = FreshLog($"server-{port}.log"), clientLog = FreshLog($"client-{port}.log");
            InputLogFile.Save(logFile, otherLog);
            Process server = Start(ServerArguments(port, serverLog) + " -raceInputTimeout 5 -raceQuitWhenEmpty");
            yield return UntilListening(server, serverLog);
            yield return LoadEditorWorlds(2);
            RaceClient client = EditorClient(port, log, ticks);
            yield return FirstReservation(server, serverLog);
            Process silent = Start(ClientArguments(port, clientLog, logFile, ticks) + " -raceLossPct 100");
            yield return Until(() => HasAFinalPlace(client) || client.LeftRace || (client.Predictor != null && client.Predictor.Faulted) || server.HasExited, ticks * 0.02f + 90f);

            string standings = client.Standings == null ? "none" : RaceStandings.Describe(client.Standings);
            string outcome = $"recorded finish at tick {log.Count}; editor client: racer {client.You}, finished {client.Finished}, ended {(client.Predictor.ServerEnded ? $"{client.Predictor.EndReason}@{client.Predictor.EndTick}" : "no")}, left {client.LeftBecause ?? "no"}, fault {client.Predictor.FaultReason ?? "none"}, {client.Predictor.Corrections} corrections, {client.Predictor.Resyncs} resyncs, standings \"{standings}\".";
            TestContext.WriteLine("Net race I: " + outcome);
            int you = client.You;
            bool hasAFinalPlace = HasAFinalPlace(client);
            bool ended = client.Predictor.ServerEnded && client.Predictor.EndReason == RaceWire.EndReason.Finished;
            string fault = client.Predictor.FaultReason;
            client.Disconnect();
            yield return Until(() => silent.HasExited && server.HasExited, 20f);
            Outcome o = default;
            ReadLogs(serverLog, clientLog, ticks, ref o);

            Assert.That(fault, Is.Null, outcome);
            Assert.That(ended, Is.True, "The editor client must be told that its run finished. " + outcome + " " + o.ServerLog);
            Assert.That(hasAFinalPlace, Is.True, "Nobody is left who could still take its place. " + outcome);
            Assert.That(LineOf(standings, you), Does.Match(@"^Finished@\d+#1$"), outcome);
            Assert.That(LineOf(standings, 1 - you), Is.EqualTo("Left"), outcome);
            string serverText = ReadShared(serverLog), silentText = ReadShared(clientLog);
            MatchCollection sentAway = Regex.Matches(serverText, @"RACE-SERVER-TIMEOUT client \d+ \(racer (\d+)\) sent no new input");
            Assert.That(sentAway.Count, Is.EqualTo(1), "Exactly one client was silent. " + o.ServerLog);
            Assert.That(int.Parse(sentAway[0].Groups[1].Value), Is.EqualTo(1 - you), "The silent one must go, not the editor client. " + outcome);
            Assert.That(silentText, Does.Contain($"RACE-CLIENT-LEFT reason={RaceServer.NoInputReason} "), "The silent client must be told why. " + o.ClientB);
            Assert.That(o.BFaultLines, Is.EqualTo(0), "Being sent away is no fault. " + o.ClientB);
            Assert.That(o.Violations, Is.EqualTo(new[] { 0, 0 }), "Silence is no violation. " + o.ServerLog);
            Assert.That(o.ServerGuardLines, Is.EqualTo(0), o.ServerLog);
            Assert.That((silent.HasExited, server.HasExited), Is.EqualTo((true, true)), "Both processes must end by themselves.");
        }

        // The editor client leaves in the middle of the race. Its racer's run stops there, and the player client races on to the
        // finish, with its end and a final place.
        [UnityTest, Timeout(600000)]
        public IEnumerator TwoClients_WhenOneLeavesInTheMiddle_TheOtherFinishesWithAFinalPlace()
        {
            const ushort port = 7812;
            const int leaveTick = 300;
            RequireBuild();
            yield return Load();
            InputLog log = RecordBotToFinish(0);
            InputLog otherLog = RecordBotToFinish(1);
            int ticks = Math.Max(log.Count, otherLog.Count) + SpareTicks;
            string logFile = LogPath($"input-{port}.bin"), serverLog = FreshLog($"server-{port}.log"), clientLog = FreshLog($"client-{port}.log");
            InputLogFile.Save(logFile, otherLog);
            Process server = Start(ServerArguments(port, serverLog) + " -raceQuitWhenEmpty");
            yield return UntilListening(server, serverLog);
            yield return LoadEditorWorlds(2);
            RaceClient client = EditorClient(port, log, ticks);
            yield return FirstReservation(server, serverLog);
            Process staying = Start(ClientArguments(port, clientLog, logFile, ticks));
            // The go puts the tick back to 0 from wherever the recording left it.
            yield return Until(() => (client.GoReceived && game.Tick >= leaveTick) || server.HasExited, 90f);
            Assert.That((client.GoReceived, client.Finished, client.Predictor.Faulted), Is.EqualTo((true, false, false)), "Premise: the editor client is in the middle of its run. " + Tail(serverLog));
            Assert.That(game.Tick, Is.InRange(leaveTick, log.Count - 1), "Premise: the same.");
            int left = client.You;
            Assert.That(left, Is.InRange(0, 1), "Premise: the editor client knows its racer.");
            client.Disconnect();
            yield return Until(() => staying.HasExited && server.HasExited, ticks * 0.02f + 90f);
            Outcome o = default;
            ReadLogs(serverLog, clientLog, ticks, ref o);
            string outcome = $"recorded finish at tick {log.Count}; the editor client was racer {left} and left at tick {game.Tick}; player client: racer {o.BYou}, done {o.BDone}, ended {o.BEnded}, {o.BCorrections} corrections, {o.BResyncs} resyncs, standings \"{o.BStandings}\"; server ran {o.Ticks[0]} and {o.Ticks[1]} ticks.";
            TestContext.WriteLine("Net race J: " + outcome);

            Assert.That((client.LeftRace, client.Predictor.Faulted), Is.EqualTo((false, false)), "Whoever leaves of its own accord needs no telling, and nothing is broken.");
            Assert.That(o.BFaultLines, Is.EqualTo(0), outcome + " " + o.ClientB);
            Assert.That(o.BDone, Is.True, outcome + " " + o.ClientB);
            Assert.That(o.BEnded, Does.StartWith("Finished@"), "The player client must be told that its run finished. " + outcome + " " + o.ServerLog);
            Assert.That(o.BYou, Is.EqualTo(1 - left), outcome);
            Assert.That(LineOf(o.BStandings.TrimEnd(), o.BYou), Does.Match(@"^Finished@\d+#1$"), "Nobody is left who could still take its place. " + outcome);
            Assert.That(LineOf(o.BStandings.TrimEnd(), left), Is.EqualTo("Left"), outcome);
            Assert.That(o.Ticks[left], Is.LessThan(log.Count), "The run of the racer that left must not go on. " + outcome);
            Assert.That(o.ServerRunEnded[left], Is.False, "It left; its run did not end. " + o.ServerLog);
            Assert.That(o.Violations, Is.EqualTo(new[] { 0, 0 }), "Leaving is no violation. " + o.ServerLog);
            Assert.That(o.ServerGuardLines, Is.EqualTo(0), o.ServerLog);
            Assert.That((staying.HasExited, server.HasExited), Is.EqualTo((true, true)), "Both processes must end by themselves.");
        }

        // One server, three rooms: the first client leaves before there is a go; two others then get a race and leave when it is
        // over; and two more get another race on the same server, which starts from nothing.
        [UnityTest, Timeout(600000)]
        public IEnumerator OneServer_AfterTheRoomEmpties_RacesAgainWithTheNextClients()
        {
            const ushort port = 7813;
            const int ticks = 300;
            const string roomEmpty = "RACE-SERVER-ROOM empty";
            RequireBuild();
            yield return Load();
            // Another run for each race, so that an input kept from the first would show in the second one's states.
            InputLog[] logs = { RecordBot(0, BotTicks, 50, 250), RecordBot(0, BotTicks, round: 2) };
            InputLog[] otherLogs = { RecordBot(1, BotTicks, 50, 250), RecordBot(1, BotTicks, round: 2) };
            foreach (InputLog recorded in new[] { logs[0], logs[1], otherLogs[0], otherLogs[1] })
                Assert.That(recorded.Count, Is.EqualTo(BotTicks), "Premise: the recording is still there.");
            string serverLog = FreshLog($"server-{port}.log");
            var ends = new Vector3[logs.Length];
            // The clients stop sending at their last tick and stay a little.
            Process server = Start(ServerArguments(port, serverLog) + $" -raceCheckpointTick {ticks} -raceInputTimeout 60");
            yield return UntilListening(server, serverLog);
            yield return LoadEditorWorlds(2);

            RaceClient early = EditorClient(port, logs[0], ticks);
            yield return Until(() => early.Connected && Regex.IsMatch(ReadShared(serverLog), @"RACE-SERVER client \d+ is racer 0\."), 20f);
            Assert.That(early.Connected, Is.True, "Premise: the first client is in the room. " + Tail(serverLog));
            early.Disconnect();
            yield return Until(() => LogHas(serverLog, roomEmpty), 10f);
            Assert.That(LinesWith(serverLog, roomEmpty), Is.EqualTo(1), "The room must be free again. " + Tail(serverLog));
            Assert.That(early.GoReceived, Is.False, "Premise: it left before the go.");
            UnityEngine.Object.Destroy(early.gameObject);
            yield return null;

            for (int race = 1; race <= 2; race++)
            {
                InputLog log = logs[race - 1];
                string logFile = LogPath($"input-{port}-{race}.bin");
                InputLogFile.Save(logFile, otherLogs[race - 1]);
                string clientLog = FreshLog($"client-{port}-{race}.log");
                RaceClient client = EditorClient(port, log, ticks);
                yield return FirstReservation(server, serverLog, race + 1);
                Process other = Start(ClientArguments(port, clientLog, logFile, ticks) + " -raceStaySeconds 3");
                int firstState = -1;
                client.SlackReceived += (tick, slack) => { if (firstState < 0) firstState = tick; };
                yield return Until(() => (client.Finished && IsOver(clientLog)) || client.LeftRace || (client.Predictor != null && client.Predictor.Faulted) || server.HasExited, ticks * 0.02f + 90f);
                string standings = client.Standings == null ? "none" : RaceStandings.Describe(client.Standings);
                string outcome = $"race {race}: editor client: racer {client.You}, finished {client.Finished}, checkpoint {client.Checkpoint}, first state for tick {firstState}, left {client.LeftBecause ?? "no"}, fault {client.Predictor.FaultReason ?? "none"}, standings \"{standings}\".";
                TestContext.WriteLine("Net race K " + outcome);
                Assert.That(client.Predictor.Faulted, Is.False, outcome);
                Assert.That((client.Finished, client.LeftRace), Is.EqualTo((true, false)), outcome + " " + Tail(serverLog));
                Assert.That(client.Round, Is.EqualTo((uint)race));
                Assert.That(firstState, Is.EqualTo(0), "The race must start from its first tick. " + outcome);
                Assert.That(client.Checkpoint, Is.EqualTo("match"), "The server must have run this race's inputs. " + outcome);
                ends[race - 1] = game.Player.transform.position;
                Assert.That(standings, Is.EqualTo("0=Running 1=Running"), "Nothing of an earlier race may be in the standings. " + outcome);
                client.Disconnect();
                yield return Until(() => other.HasExited, 25f);
                Assert.That(other.HasExited, Is.True, "The player client must end by itself. " + outcome);
                string done = ReadShared(clientLog);
                Assert.That(done, Does.Contain("RACE-CLIENT-DONE"), outcome + " " + Tail(clientLog));
                Assert.That(done, Does.Not.Contain("RACE-CLIENT-FAULT"), outcome + " " + Tail(clientLog));
                Assert.That(done, Does.Contain(" checkpoint=match "), "The server must have run this race's inputs. " + outcome + " " + Tail(clientLog));
                int emptied = race + 1;
                yield return Until(() => LinesWith(serverLog, roomEmpty) >= emptied, 10f);
                Assert.That(LinesWith(serverLog, roomEmpty), Is.EqualTo(emptied), "The room must be free again. " + outcome + " " + Tail(serverLog));
                UnityEngine.Object.Destroy(client.gameObject);
                yield return null;
            }

            Assert.That(Vector3.Distance(ends[0], ends[1]), Is.GreaterThan(0.1f), "Premise: the two races were not the same run.");
            Assert.That(server.HasExited, Is.False, "The server must wait for the next clients. " + Tail(serverLog));
            string text = ReadShared(serverLog);
            Assert.That(Regex.Matches(text, "RACE-SERVER-GO ").Count, Is.EqualTo(2), Tail(serverLog));
            Assert.That(Regex.Matches(text, @"RACE-SERVER racer \d+ started on frame").Count, Is.EqualTo(4), Tail(serverLog));
            // The standings of each race count their changes from the start.
            Assert.That(Regex.Matches(text, "RACE-SERVER-STANDINGS v=2 0=Running 1=Running").Count, Is.EqualTo(2), Tail(serverLog));
            MatchCollection reports = Regex.Matches(text, @"RACE-SERVER-DONE racer=\d+ [^\r\n]* violations=(\d+)");
            Assert.That(reports.Count, Is.EqualTo(5), "One for every client that left. " + Tail(serverLog));
            foreach (Match report in reports) Assert.That(report.Groups[1].Value, Is.EqualTo("0"), report.Value);
            Assert.That(Regex.Matches(text, "RACE-SERVER-GUARD ").Count, Is.EqualTo(0), Tail(serverLog));
            // It would wait for ever.
            Kill(server);
        }

        // M: the refused client must leave both places free. Both admitted clients run to the actual finish.
        [UnityTest, Timeout(600000)]
        public IEnumerator OneServer_WithAPassword_RefusesTheWrongOneAndBothWithTheRightOneFinish()
        {
            const ushort port = 7815;
            const string password = "M7RoomTest8429";
            const string wrong = "M7OtherTest3591";
            RequireBuild();
            yield return Load();
            InputLog log = RecordBotToFinish(0);
            InputLog otherLog = RecordBotToFinish(1);
            int ticks = Math.Max(log.Count, otherLog.Count) + SpareTicks;
            string input = LogPath($"input-{port}.bin");
            InputLogFile.Save(input, otherLog);
            string serverLog = FreshLog($"server-{port}.log");
            string clientLog = FreshLog($"client-{port}.log");
            bool leaked = false;
            bool HasPassword(string line) => line != null && (line.Contains(password) || line.Contains(wrong));
            editorLogWatch = (line, stack, type) => leaked |= HasPassword(line) || HasPassword(stack);
            Application.logMessageReceived += editorLogWatch;
            Process server = Start(ServerArguments(port, serverLog) + $" -racePassword {password} -raceQuitWhenEmpty");
            yield return Until(() => server.HasExited || LogHas(serverLog, "RACE-SERVER listening"), 60f);
            Assert.That(LogHas(serverLog, "RACE-SERVER listening"), Is.True);
            yield return LoadEditorWorlds(2);
            RaceClient refused = EditorClient(port, log, ticks, wrong);
            yield return Until(() => refused.LeftRace || server.HasExited, 20f);
            Assert.That((refused.Connected, refused.LeftBecause, refused.GoReceived), Is.EqualTo((true, RaceServer.WrongPasswordReason, false)));
            Assert.That(LogHas(serverLog, " is racer "), Is.False);
            Assert.That(server.HasExited, Is.False);
            UnityEngine.Object.Destroy(refused.gameObject);
            yield return null;

            RaceClient client = EditorClient(port, log, ticks, password);
            yield return FirstReservation(server, serverLog);
            Process other = Start(ClientArguments(port, clientLog, input, ticks) + $" -racePassword {password} -raceStaySeconds {StaySeconds}");
            yield return Until(() => (HasAFinalPlace(client) && IsOver(clientLog)) || client.LeftRace || (client.Predictor != null && client.Predictor.Faulted) || server.HasExited,
                ticks * 0.02f + 90f);
            Assert.That((client.Finished, client.LeftRace, client.Predictor.Faulted), Is.EqualTo((true, false, false)));
            Assert.That(client.Predictor.EndReason, Is.EqualTo(RaceWire.EndReason.Finished));
            Assert.That(HasAFinalPlace(client), Is.True);
            client.Disconnect();
            yield return Until(() => other.HasExited && server.HasExited, 30f);
            Assert.That(other.HasExited && server.HasExited, Is.True, "Both players must end by themselves.");
            Assert.That((other.ExitCode, server.ExitCode), Is.EqualTo((0, 0)));
            string serverText = ReadShared(serverLog);
            string clientText = ReadShared(clientLog);
            // Only assert booleans: even a failure must not copy the offending line to another log.
            Assert.That(leaked || HasPassword(serverText) || HasPassword(clientText), Is.False, "A password appears in a log.");
            Assert.That(Regex.Matches(serverText, @"RACE-SERVER-END racer=\d+ reason=Finished ").Count, Is.EqualTo(2));
            Assert.That(Regex.IsMatch(clientText, @"RACE-CLIENT-DONE [^\r\n]* ended=Finished@\d+"), Is.True);
            Assert.That(clientText.Contains("RACE-CLIENT-FAULT") || clientText.Contains("RACE-CLIENT-TIMEOUT"), Is.False);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwoPlayers_PalmCoastVeryFast_UseDifferentRunnersWithoutCorrections()
        {
            const ushort port = 7816;
            const int ticks = 300;
            RequireBuild();
            string serverLog = FreshLog($"server-{port}.log");
            string[] logs = { FreshLog($"client-{port}-0.log"), FreshLog($"client-{port}-1.log") };
            string[] runners = { "RunnerProfile_Alpha", "RunnerProfile_Beta" };
            string[] inputs = new string[2];
            // Both clients are standalone players, so both must replace their opening scene.
            for (int i = 0; i < 2; i++)
            {
                var controls = new InputLog();
                for (int t = 0; t < ticks; t++) controls.Add(new TickInput(i == 0 ? 0.05f : -0.05f, false, false, false));
                inputs[i] = LogPath($"input-{port}-{i}.bin");
                InputLogFile.Save(inputs[i], controls);
            }
            Process server = Start(ServerArguments(port, serverLog) + $" -raceTrack Circuit_PalmCoast -raceSpeed VeryFast -raceRunners {string.Join(",", runners)} -raceCheckpointTick {ticks} -raceQuitWhenEmpty");
            yield return UntilListening(server, serverLog);
            Process first = Start(ClientArguments(port, logs[0], inputs[0], ticks) + " -raceStaySeconds 3");
            yield return FirstReservation(server, serverLog);
            Process second = Start(ClientArguments(port, logs[1], inputs[1], ticks) + " -raceStaySeconds 3");
            yield return Until(() => first.HasExited && second.HasExited && server.HasExited, 120f);
            Assert.That(first.HasExited && second.HasExited && server.HasExited, Is.True, Tail(serverLog));
            Assert.That((first.ExitCode, second.ExitCode, server.ExitCode), Is.EqualTo((0, 0, 0)));
            string report = ReadShared(serverLog);
            int[] grid = StartGrid.Assign(2, GridSeed + 1);
            Assert.That(report, Does.Contain($"RACE-SERVER-SETUP round=1 track=Circuit_PalmCoast speed=VeryFast seed={GridSeed + 1} slots={string.Join(",", grid)}"));
            for (int i = 0; i < 2; i++)
            {
                Match ready = Regex.Match(report, $@"RACE-SERVER-READY racer={i} after=\d+[.]\d+");
                Assert.That(ready.Success, Is.True, Tail(serverLog));
                TestContext.WriteLine("Net race N " + ready.Value);
                string client = ReadShared(logs[i]);
                Assert.That(client, Does.Contain($"RACE-CLIENT-SETUP round=1 racer={i} track=Circuit_PalmCoast speed=VeryFast runner={runners[i]} slot={grid[i]}"));
                Assert.That(client, Does.Contain($"RACE-CLIENT-REMOTE racer={1 - i} runner={runners[1 - i]}"), "The other is drawn as its own runner.");
                Assert.That(client, Does.Contain("RACE-CLIENT-COUNTDOWN done"));
                AssertPredicted(client, i);
                // Nothing the other does reaches this racer here, so a wrong guess of it is no excuse for its own.
                Assert.That(client, Does.Match(@"RACE-CLIENT-DONE [^\r\n]* ownCorrections=0 [^\r\n]*checkpoint=match "));
                Assert.That(client, Does.Not.Contain("RACE-CLIENT-FAULT"));
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TwoClients_OneNeverReady_TheOnlyStarterFinishesWithAFinalPlace()
        {
            const ushort port = 7817;
            RequireBuild();
            yield return Load();
            InputLog log = RecordBotToFinish(0);
            int ticks = log.Count + SpareTicks;
            string path = LogPath($"input-{port}.bin");
            InputLogFile.Save(path, RecordBot(1, BotTicks));
            string serverLog = FreshLog($"server-{port}.log"), otherLog = FreshLog($"client-{port}.log");
            Process server = Start(ServerArguments(port, serverLog) + " -raceReadyTimeout 5 -raceQuitWhenEmpty");
            yield return UntilListening(server, serverLog);
            yield return LoadEditorWorlds(2);
            RaceClient client = EditorClient(port, log, ticks);
            yield return FirstReservation(server, serverLog);
            Process other = Start(ClientArguments(port, otherLog, path, ticks) + " -raceNeverReady");
            yield return Until(() => HasAFinalPlace(client) || client.LeftRace || server.HasExited, ticks * 0.02f + 90f);
            Assert.That((client.You, client.RunningMask, client.Finished, HasAFinalPlace(client)), Is.EqualTo((0, 1, true, true)), Tail(serverLog));
            Assert.That(client.Standings[0].Place, Is.EqualTo(1));
            Assert.That(client.Standings[1].Status, Is.EqualTo(RaceStandings.Status.Left));
            Assert.That(client.Predictor.EndReason, Is.EqualTo(RaceWire.EndReason.Finished));
            client.Disconnect();
            yield return Until(() => other.HasExited && server.HasExited, 30f);
            Assert.That(other.HasExited && server.HasExited, Is.True);
            Assert.That((other.ExitCode, server.ExitCode), Is.EqualTo((0, 0)));
            Assert.That(ReadShared(otherLog), Does.Contain("RACE-CLIENT-LEFT reason=race.not-ready").And.Not.Contain("RACE-CLIENT-GO"));
            Assert.That(ReadShared(serverLog), Does.Not.Contain("racer 1 started on frame").And.Not.Contain("RACE-SERVER-READY racer=1"));
            TestContext.WriteLine("Net race O " + RaceStandings.Describe(client.Standings));
        }

        private const int FieldRacers = 4;

        // One race of four recorded in the editor, as the server's field runs it.
        private sealed class RecordedField
        {
            public readonly InputLog[] Logs = new InputLog[FieldRacers];
            // By racer, then by tick, while it runs (tick 0 is the start).
            public readonly List<Vector3>[] Positions = new List<Vector3>[FieldRacers];
            public readonly int[] Finish = new int[FieldRacers];
            public uint Contacts;
            public int DraftTicks;
            public int CatchupTicks;
        }

        // Four bots in this scene and three copies, from the server's grid, with contact, draft and catch-up on, to the last finish.
        // When idleRacer0 is true, racer 0 holds zero input while racers 1..3 race to the finish (for the mid-race leaver test).
        private IEnumerator RecordField(RecordedField field, bool idleRacer0 = false)
        {
            var worlds = new RaceWorld[FieldRacers];
            worlds[0] = RaceWorld.FromScene(game.gameObject.scene);
            for (int i = 1; i < worlds.Length; i++)
            {
#if UNITY_EDITOR
                yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, RaceWorld.IsolatedLoad);
#endif
                Scene copy = SceneManager.GetSceneAt(SceneManager.sceneCount - 1);
                worlds[i] = RaceWorld.FromScene(copy);
                HideOpponentWorld(copy, worlds[i]);
                worlds[i].Player.Configure(player.Profile);
            }
            Time.timeScale = 0f;
            int[] grid = StartGrid.Assign(FieldRacers, GridSeed + 1);
            var games = new ChainRushGame[FieldRacers];
            for (int i = 0; i < FieldRacers; i++)
            {
                RaceWorld world = worlds[i];
                games[i] = world.Game;
                world.Game.SelfStepping = false;
                world.Game.ReturnToStart();
                world.Circuit.UseStartSlot(FieldRacers, grid[i]);
                world.Game.ReturnToStart();
                field.Logs[i] = new InputLog();
                field.Positions[i] = new List<Vector3>(RaceTicksLimit);
                field.Finish[i] = -1;
                IInputSource source = idleRacer0 && i == 0
                    ? (IInputSource)new InputReplay(new InputLog())
                    : new InputRecorder(new CircuitBot(world.Game, world.Player, world.Grapple, world.Circuit), field.Logs[i]);
                world.Game.SetInputSource(source);
            }
            var core = new RaceFieldCore(games);
            for (int i = 0; i < FieldRacers; i++)
            {
                games[i].StartRun();
                field.Positions[i].Add(games[i].CaptureSnapshot().Position);
            }
            bool AnyActive()
            {
                for (int i = idleRacer0 ? 1 : 0; i < FieldRacers; i++) if (games[i].IsRunning) return true;
                return false;
            }
            for (int t = 1; t <= RaceTicksLimit && AnyActive(); t++)
            {
                core.StepTick();
                for (int i = 0; i < FieldRacers; i++)
                {
                    core.UpdateProgress(i);
                    if (field.Finish[i] >= 0) continue;
                    if (idleRacer0 && i == 0) continue;
                    if (games[i].Player.DraftCharge > 0f) field.DraftTicks++;
                    if (games[i].Player.AppliedCatchupShare > 0f) field.CatchupTicks++;
                    if (games[i].IsRunning) field.Positions[i].Add(games[i].CaptureSnapshot().Position);
                    else if (games[i].HasFinished) field.Finish[i] = games[i].Tick;
                    else Assert.Fail($"Premise: bot {i} must finish; it fell at tick {games[i].Tick}.");
                }
            }
            for (int i = 0; i < FieldRacers; i++)
            {
                field.Contacts += core.ContactSequence(i);
                if (!(idleRacer0 && i == 0))
                {
                    Assert.That(field.Finish[i], Is.GreaterThan(0), $"Premise: bot {i} must finish within {RaceTicksLimit} ticks.");
                    Assert.That(field.Logs[i].Count, Is.EqualTo(field.Finish[i]));
                }
                // A reset clears the recorder's log (KeepRecording).
                games[i].SetInputSource(new InputReplay(new InputLog()));
            }
            game.SelfStepping = true;
            for (int i = 1; i < worlds.Length; i++) yield return SceneManager.UnloadSceneAsync(worlds[i].Scene);
        }

        // Race P. Four racers with contact, draft and catch-up on: three players and the editor send the inputs of a race
        // recorded in the editor. When no input is missed the server's race is the recorded one: every position that comes is
        // its position bit for bit, and so are the finish ticks and the places. A client predicts the whole field, and is
        // corrected when it guessed an input it had not been told of; that is counted here, not judged (AssertPredicted).
        [UnityTest, Timeout(900000)]
        public IEnumerator FourClients_WithInteraction_TheServersRaceIsTheRecordedOneBitForBit()
        {
            const ushort port = 7818;
            RequireBuild();
            yield return Load();
            var field = new RecordedField();
            yield return RecordField(field);
            string recorded = $"recorded: finishes {string.Join(", ", field.Finish)}, contacts {field.Contacts}, draft ticks {field.DraftTicks}, catch-up ticks {field.CatchupTicks}";
            TestContext.WriteLine("Net race P " + recorded);
            Assert.That(field.Contacts, Is.GreaterThan(0u), "Premise: they touched. " + recorded);
            Assert.That(field.DraftTicks, Is.GreaterThan(0), "Premise: one ran behind another. " + recorded);
            Assert.That(field.CatchupTicks, Is.GreaterThan(0), "Premise: one was pulled along. " + recorded);

            string serverLog = FreshLog($"server-{port}.log");
            var logs = new string[FieldRacers];
            Process server = Start(ServerArguments(port, serverLog, FieldRacers, interaction: true) + " -raceQuitWhenEmpty");
            yield return UntilListening(server, serverLog);
            yield return LoadEditorWorlds(FieldRacers);
            RaceClient client = EditorClient(port, field.Logs[0], field.Finish[0]);
            var taken = new int[FieldRacers];
            int differ = 0;
            string firstDifference = "none";
            bool subscribed = false;
            var clients = new Process[FieldRacers];
            for (int i = 0; i < FieldRacers; i++)
            {
                if (i > 0)
                {
                    logs[i] = FreshLog($"client-{port}-{i}.log");
                    string path = LogPath($"input-{port}-{i}.bin");
                    InputLogFile.Save(path, field.Logs[i]);
                    clients[i] = Start(ClientArguments(port, logs[i], path, field.Finish[i]) + $" -raceStaySeconds {StaySeconds}");
                }
                string place = $" is racer {i}.";
                yield return Until(() => server.HasExited || LinesWith(serverLog, place) > 0, 40f);
                Assert.That(LinesWith(serverLog, place), Is.EqualTo(1), $"Premise: client {i} is racer {i}. " + Tail(serverLog));
            }
            int last = Math.Max(Math.Max(field.Finish[0], field.Finish[1]), Math.Max(field.Finish[2], field.Finish[3]));
            bool AllFinal() => client.Standings != null && Array.TrueForAll(new[] { 0, 1, 2, 3 }, i => client.Standings[i].Final);
            float waitDeadline = Time.realtimeSinceStartup + last * 0.02f + 60f;
            while (!((client.Finished && AllFinal()) || client.LeftRace || (client.Predictor != null && client.Predictor.Faulted) || server.HasExited)
                && Time.realtimeSinceStartup < waitDeadline)
            {
                if (!subscribed && client.Predictor != null)
                {
                    subscribed = true;
                    client.Predictor.StateReceived += (racer, tick, position) =>
                    {
                        if (tick >= field.Positions[racer].Count) return;
                        taken[racer]++;
                        bool same = SameBits(field.Positions[racer][tick], position);
                        if (!same && differ++ == 0) firstDifference = $"racer {racer} at tick {tick}";
                    };
                }
                yield return null;
            }
            string standings = client.Standings == null ? "none" : RaceStandings.Describe(client.Standings);
            FieldPredictor p = client.Predictor;
            string editor = $"editor: corrections {p.Corrections}, ownCorrections {p.OwnCorrections}, guessCorrections {p.GuessCorrections}, knownInputCorrections {p.KnownInputCorrections}, compared {p.KnownInputComparisons} of {p.StatesCompared} with every input known, firstMismatch {p.FirstMismatchTick}, resyncs {p.Resyncs}, largest jolt {p.LargestJolt:F4} m, noContactJolt p99={p.NoContactJoltP99:F4} max={p.NoContactJoltMax:F4}, replays {p.ReplayMilliseconds:F1} ms (p99 {p.ReplayP99Milliseconds:F3} ms), positions {string.Join(", ", taken)}, {differ} differ (first: {firstDifference}), fault {p.FaultReason ?? "none"}, left {client.LeftBecause ?? "no"}";
            TestContext.WriteLine("Net race P " + editor + "; standings " + standings);
            client.Disconnect();
            yield return Until(() => server.HasExited && clients[1].HasExited && clients[2].HasExited && clients[3].HasExited, 40f);

            string report = ReadShared(serverLog);
            foreach (Match m in Regex.Matches(report, @"RACE-SERVER-DONE [^\r\n]*")) TestContext.WriteLine("Net race P " + m.Value);
            for (int i = 1; i < FieldRacers; i++) TestContext.WriteLine($"Net race P client {i}: " + Regex.Match(ReadShared(logs[i]), @"RACE-CLIENT-DONE [^\r\n]*").Value);
            // First: with an input missed, the server ran another race than the recorded one, and nothing below means anything.
            for (int i = 0; i < FieldRacers; i++)
                Assert.That(report, Does.Match($@"RACE-SERVER-DONE racer={i} [^\r\n]*missed=0 "), $"Premise: the server must not miss an input of racer {i}. " + Tail(serverLog));
            Assert.That(differ, Is.Zero, editor);
            for (int i = 0; i < FieldRacers; i++)
            {
                RaceStandings.Entry entry = client.Standings[i];
                int place = 1 + Array.FindAll(field.Finish, f => f < field.Finish[i]).Length;
                Assert.That((entry.Status, entry.EndTick, entry.Place, entry.Final), Is.EqualTo((RaceStandings.Status.Finished, field.Finish[i], place, true)), $"racer {i}: {standings}; {recorded}");
                if (i > 0) Assert.That(taken[i], Is.GreaterThan(field.Finish[i] * 9 / 10), "Too few positions to judge. " + editor);
            }
            Assert.That((client.Finished, p.Faulted, p.Resyncs, client.LeftRace), Is.EqualTo((true, false, 0, false)), editor);
            AssertPredicted(p.StatesCompared, p.KnownInputCorrections, p.KnownInputComparisons, editor);
            Assert.That(server.HasExited, Is.True, "The server must end by itself.");
            Assert.That(server.ExitCode, Is.Zero);
            Assert.That(report, Does.Not.Match(ExceptionLine).And.Not.Contain("RACE-SERVER-GUARD "));
            for (int i = 1; i < FieldRacers; i++)
            {
                Assert.That(clients[i].HasExited, Is.True, $"client {i} must end by itself.");
                Assert.That(clients[i].ExitCode, Is.Zero);
                string text = ReadShared(logs[i]);
                Assert.That(text, Does.Match($@"RACE-CLIENT the server's run ended: Finished at tick {field.Finish[i]} \(corrected False\)\."), Tail(logs[i]));
                Assert.That(text, Does.Match($@"RACE-CLIENT-DONE compared=\d+ remote=\d+ [^\r\n]*ended=Finished@{field.Finish[i]} [^\r\n]*resyncs=0 "), Tail(logs[i]));
                AssertPredicted(text, i);
                Assert.That(text, Does.Not.Contain("RACE-CLIENT-FAULT").And.Not.Contain("RACE-CLIENT-TIMEOUT").And.Not.Match(ExceptionLine));
            }
        }

        // A frame long enough puts a client past the inputs it was told of, at any time in the race. A wrong guess is then
        // corrected, its own racer too when the two touched or drafted meanwhile, and that is no fault. A correction with every
        // input known is one. That there were none says something only when nearly all fields were compared that way.
        private static void AssertPredicted(int compared, int knownCorrections, int knownCompared, string what)
        {
            Assert.That(knownCorrections, Is.Zero, "A tick with every input known did not come out as the server's. " + what);
            Assert.That(knownCompared, Is.GreaterThanOrEqualTo(compared * 0.9d).And.Positive, $"Too few fields compared with every input known ({knownCompared} of {compared}) to judge. " + what);
        }

        private static void AssertPredicted(string clientLog, int racer)
        {
            Match done = Regex.Match(clientLog, @"RACE-CLIENT-DONE compared=(\d+) [^\r\n]*knownInputCorrections=(\d+) knownInputCompared=(\d+) [^\r\n]*");
            Assert.That(done.Success, Is.True, $"client {racer} did not report its prediction.");
            AssertPredicted(int.Parse(done.Groups[1].Value), int.Parse(done.Groups[2].Value), int.Parse(done.Groups[3].Value), $"client {racer}: {done.Value}");
        }

        // Race P-checkpoint (M7 4-b gate): 4 racers with interaction ON on a lossless connection verify bit-exact
        // race.checkpoint comparison (checkpoint=match) on all four clients, and that no known input was run wrong (AssertPredicted).
        [UnityTest, Timeout(600000)]
        public IEnumerator FourClients_WithInteraction_LosslessCheckpoint_MatchesBitForBitOnAllFour()
        {
            const ushort port = 7822;
            const int ticks = 800;
            RequireBuild();
            yield return Load();
            var field = new RecordedField();
            yield return RecordField(field);
            string serverLog = FreshLog($"server-{port}.log");
            var logs = new string[FieldRacers];
            Process server = Start(ServerArguments(port, serverLog, FieldRacers, interaction: true) + $" -raceCheckpointTick {ticks} -raceQuitWhenEmpty");
            yield return UntilListening(server, serverLog);
            yield return LoadEditorWorlds(FieldRacers);
            RaceClient client = EditorClient(port, field.Logs[0], ticks);
            var clients = new Process[FieldRacers];
            for (int i = 0; i < FieldRacers; i++)
            {
                if (i > 0)
                {
                    logs[i] = FreshLog($"client-{port}-{i}.log");
                    string path = LogPath($"input-{port}-{i}.bin");
                    InputLogFile.Save(path, field.Logs[i]);
                    clients[i] = Start(ClientArguments(port, logs[i], path, ticks) + " -raceStaySeconds 2");
                }
                string place = $" is racer {i}.";
                yield return Until(() => server.HasExited || LinesWith(serverLog, place) > 0, 40f);
                Assert.That(LinesWith(serverLog, place), Is.EqualTo(1), $"Premise: client {i} is racer {i}. " + Tail(serverLog));
            }
            yield return Until(() => client.Finished || client.LeftRace || (client.Predictor != null && client.Predictor.Faulted) || server.HasExited, ticks * 0.02f + 60f);
            FieldPredictor p = client.Predictor;
            string editor = $"editor: finished {client.Finished}, checkpoint {client.Checkpoint}, corrections {p.Corrections}, ownCorrections {p.OwnCorrections}, knownInputCorrections {p.KnownInputCorrections}, compared {p.KnownInputComparisons} of {p.StatesCompared} with every input known, firstMismatch {p.FirstMismatchTick}, resyncs {p.Resyncs}, fault {p.FaultReason ?? "none"}";
            TestContext.WriteLine("Net race P-checkpoint " + editor);
            yield return Until(() => clients[1].HasExited && clients[2].HasExited && clients[3].HasExited, 40f);
            client.Disconnect();
            yield return Until(() => server.HasExited, 40f);
            Assert.That((client.Finished, client.Checkpoint, p.Faulted, p.Resyncs, client.LeftRace), Is.EqualTo((true, "match", false, 0, false)), editor);
            AssertPredicted(p.StatesCompared, p.KnownInputCorrections, p.KnownInputComparisons, editor);
            Assert.That(server.HasExited && server.ExitCode == 0, Is.True, Tail(serverLog));
            for (int i = 1; i < FieldRacers; i++)
            {
                Assert.That(clients[i].HasExited && clients[i].ExitCode == 0, Is.True, Tail(logs[i]));
                string text = ReadShared(logs[i]);
                Assert.That(text, Does.Match(@"RACE-CLIENT-DONE compared=\d+ remote=\d+ [^\r\n]*resyncs=0 [^\r\n]*checkpoint=match "), Tail(logs[i]));
                AssertPredicted(text, i);
                Assert.That(text, Does.Not.Contain("RACE-CLIENT-FAULT").And.Not.Contain("RACE-CLIENT-TIMEOUT").And.Not.Match(ExceptionLine), Tail(logs[i]));
            }
        }

        // Race Q (M7 4-b gate): 4 racers with interaction ON, 100 ms RTT + 30 ms jitter + 2 % loss both ways.
        // Zero faults, all four finish with final places, and no-contact jolt stays within p99 <= 0.1 m, max <= 0.5 m.
        [UnityTest, Timeout(900000)]
        public IEnumerator FourClients_WithInteractionAndImpairedNetwork_FinishWithZeroFaultsAndBoundedJolt()
        {
            const ushort port = 7820;
            RequireBuild();
            yield return Load();
            var field = new RecordedField();
            yield return RecordField(field);
            int last = Math.Max(Math.Max(field.Finish[0], field.Finish[1]), Math.Max(field.Finish[2], field.Finish[3]));
            int ticks = last + SpareTicks;

            string serverLog = FreshLog($"server-{port}.log");
            var logs = new string[FieldRacers];
            Process server = Start($"-batchmode -nographics -logFile \"{serverLog}\" -raceServer -raceGridSeed {GridSeed} -racePort {port} -raceRacers {FieldRacers} -raceBuffer 6 -raceDelayMs 50 -raceJitterMs 15 -raceLossPct 2 -raceSeed 7 -raceConnectTimeout 90 -raceQuitWhenEmpty" + ClientsStay);
            yield return UntilListening(server, serverLog);
            yield return LoadEditorWorlds(FieldRacers);

            game.ReturnToStart();
            Time.timeScale = 1f;
            var host = new GameObject("RaceClient");
            hosts.Add(host);
            host.SetActive(false);
            RaceClient client = host.AddComponent<RaceClient>();
            client.Configure(editorWorlds, new InputReplay(field.Logs[0]), "127.0.0.1", port, 0.05d, 0.015d, 11, ticks, showRemote: true, quitWhenDone: false, lossRate: 0.02d);
            host.SetActive(true);
            client.Begin();

            var clients = new Process[FieldRacers];
            for (int i = 0; i < FieldRacers; i++)
            {
                if (i > 0)
                {
                    logs[i] = FreshLog($"client-{port}-{i}.log");
                    string path = LogPath($"input-{port}-{i}.bin");
                    InputLogFile.Save(path, field.Logs[i]);
                    clients[i] = Start($"-batchmode -nographics -logFile \"{logs[i]}\" -raceClient -racePort {port} -raceInputLog \"{path}\" -raceTicks {ticks} -raceDelayMs 50 -raceJitterMs 15 -raceLossPct 2 -raceSeed {13 + i} -raceTimeout {(int)(ticks * 0.02f * 1.6f + 40f)} -raceStaySeconds {StaySeconds}");
                }
                string place = $" is racer {i}.";
                yield return Until(() => server.HasExited || LinesWith(serverLog, place) > 0, 40f);
                Assert.That(LinesWith(serverLog, place), Is.EqualTo(1), $"Premise: client {i} is racer {i}. " + Tail(serverLog));
            }

            bool AllFinished() => client.Standings != null && Array.TrueForAll(new[] { 0, 1, 2, 3 }, i =>
                client.Standings[i].Status == RaceStandings.Status.Finished && client.Standings[i].Place > 0 && client.Standings[i].Final);
            yield return Until(() => (client.Finished && AllFinished()) || client.LeftRace || (client.Predictor != null && client.Predictor.Faulted) || server.HasExited, ticks * 0.02f + 90f);
            FieldPredictor p = client.Predictor;
            string standings = client.Standings == null ? "none" : RaceStandings.Describe(client.Standings);
            string summary = $"editor: finished {client.Finished}, fault {p.FaultReason ?? "none"}, left {client.LeftBecause ?? "no"}, corrections {p.Corrections}, resyncs {p.Resyncs}, replayP99 {p.ReplayP99Milliseconds:F3} ms, noContactJolt p99={p.NoContactJoltP99:F4} m max={p.NoContactJoltMax:F4} m (n={p.NoContactJoltSamples}), standings {standings}";
            TestContext.WriteLine("Net race Q " + summary);
            client.Disconnect();
            yield return Until(() => server.HasExited && clients[1].HasExited && clients[2].HasExited && clients[3].HasExited, 40f);

            string report = ReadShared(serverLog);
            MatchCollection serverStandings = Regex.Matches(report, @"RACE-SERVER-STANDINGS v=\d+ ([^\r\n]+)");
            string finalServerStandings = serverStandings.Count > 0 ? serverStandings[serverStandings.Count - 1].Groups[1].Value.TrimEnd() : "";
            for (int i = 1; i < FieldRacers; i++) TestContext.WriteLine($"Net race Q client {i}: " + Regex.Match(ReadShared(logs[i]), @"RACE-CLIENT-DONE [^\r\n]*").Value);
            Assert.That((client.Finished, p.Faulted, client.LeftRace), Is.EqualTo((true, false, false)), summary);
            Assert.That(AllFinished(), Is.True, summary);
            Assert.That(standings, Is.EqualTo(finalServerStandings), summary);
            Assert.That(p.NoContactJoltP99, Is.LessThanOrEqualTo(0.1f), summary);
            Assert.That(p.NoContactJoltMax, Is.LessThanOrEqualTo(0.5f), summary);
            Assert.That(report, Does.Not.Match(ExceptionLine).And.Not.Contain("RACE-SERVER-GUARD "));
            for (int i = 1; i < FieldRacers; i++)
            {
                Assert.That(clients[i].HasExited && clients[i].ExitCode == 0, Is.True, Tail(logs[i]));
                string text = ReadShared(logs[i]);
                Assert.That(text, Does.Match(@"RACE-CLIENT-DONE [^\r\n]*ended=Finished@\d+ ").And.Not.Contain("RACE-CLIENT-FAULT").And.Not.Contain("RACE-CLIENT-TIMEOUT").And.Not.Match(ExceptionLine), Tail(logs[i]));
                MatchCollection cStandings = Regex.Matches(text, @"RACE-CLIENT-STANDINGS you=\d+ ([^\r\n]+)");
                Assert.That(cStandings.Count, Is.GreaterThan(0), Tail(logs[i]));
                Assert.That(cStandings[cStandings.Count - 1].Groups[1].Value.TrimEnd(), Is.EqualTo(finalServerStandings), $"client {i} final standings mismatch. " + Tail(logs[i]));
                Match m = Regex.Match(text, @"noContactJoltP99=([0-9.]+) noContactJoltMax=([0-9.]+)");
                Assert.That(m.Success, Is.True, Tail(logs[i]));
                Assert.That(float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), Is.LessThanOrEqualTo(0.1f), $"client {i}: " + m.Value);
                Assert.That(float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), Is.LessThanOrEqualTo(0.5f), $"client {i}: " + m.Value);
            }
        }

        // Race S (M7 6-b): four players, each with a runner of its own choosing on a server that would give all of them the same.
        // Every process races the four runners chosen, and all finish.
        [UnityTest, Timeout(600000)]
        public IEnumerator FourPlayers_EachWithTheRunnerTheyChose_FinishTheRace()
        {
            const ushort port = 7823;
            RequireBuild();
            string[] runners = { "RunnerProfile_Omega", "RunnerProfile_Beta", "RunnerProfile_Theta", "RunnerProfile_Delta" };
            string serverLog = FreshLog($"server-{port}.log");
            var logs = new string[runners.Length];
            var clients = new Process[runners.Length];
            Process server = Start(ServerArguments(port, serverLog, runners.Length, interaction: true) + " -raceQuitWhenEmpty");
            yield return UntilListening(server, serverLog);
            for (int i = 0; i < runners.Length; i++)
            {
                logs[i] = FreshLog($"client-{port}-{i}.log");
                clients[i] = Start($"-batchmode -nographics -logFile \"{logs[i]}\" -raceClient -racePort {port} -raceBot Hard -raceRunner {runners[i]} -raceDelayMs 20 -raceSeed {13 + i} -raceStaySeconds {StaySeconds}");
                string place = $" is racer {i}.";
                yield return Until(() => server.HasExited || LinesWith(serverLog, place) > 0, 40f);
                Assert.That(LinesWith(serverLog, place), Is.EqualTo(1), $"Premise: client {i} is racer {i}. " + Tail(serverLog));
            }
            yield return Until(() => server.HasExited && Array.TrueForAll(clients, client => client.HasExited), 300f);
            Assert.That(server.HasExited && server.ExitCode == 0, Is.True, Tail(serverLog));
            string report = ReadShared(serverLog);
            Assert.That(report, Does.Match($@"RACE-SERVER-SETUP round=1 [^\r\n]* runners={string.Join(",", runners)}"));
            Assert.That(report, Does.Not.Match(ExceptionLine).And.Not.Contain("RACE-SERVER-GUARD "));
            for (int i = 0; i < runners.Length; i++)
            {
                Assert.That(clients[i].ExitCode, Is.Zero, Tail(logs[i]));
                string text = ReadShared(logs[i]);
                TestContext.WriteLine($"Net race S client {i}: " + Regex.Match(text, @"RACE-CLIENT-DONE [^\r\n]*").Value);
                Assert.That(text, Does.Match($@"RACE-CLIENT-SETUP round=1 racer={i} [^\r\n]*runner={runners[i]} "));
                for (int other = 0; other < runners.Length; other++)
                    if (other != i) Assert.That(text, Does.Match($@"RACE-CLIENT-REMOTE racer={other} runner={runners[other]}\b"));
                Assert.That(text, Does.Match(@"RACE-CLIENT-DONE [^\r\n]*ended=Finished@\d+ "), Tail(logs[i]));
                Assert.That(text, Does.Not.Contain("RACE-CLIENT-FAULT").And.Not.Match(ExceptionLine));
                AssertPredicted(text, i);
            }
        }

        // Race T (M7 6-c): one server with a player's limits. Four players finish; the server lets them go and takes the next four,
        // who race on it from the start.
        [UnityTest, Timeout(900000)]
        public IEnumerator FourPlayers_TwoRacesOnOneServer_BothFinish()
        {
            const ushort port = 7770;
            RequireBuild();
            string[] runners = { "RunnerProfile_Omega", "RunnerProfile_Beta", "RunnerProfile_Theta", "RunnerProfile_Delta" };
            string serverLog = FreshLog($"server-{port}.log");
            Process server = Start(ServerArguments(port, serverLog, runners.Length, interaction: true, endsRaces: true));
            yield return UntilListening(server, serverLog);
            for (int race = 1; race <= 2; race++)
            {
                var logs = new string[runners.Length];
                var clients = new Process[runners.Length];
                for (int i = 0; i < runners.Length; i++)
                {
                    logs[i] = FreshLog($"client-{port}-{race}-{i}.log");
                    clients[i] = Start($"-batchmode -nographics -logFile \"{logs[i]}\" -raceClient -racePort {port} -raceBot Hard -raceRunner {runners[i]} -raceDelayMs 20 -raceSeed {13 + i} -raceStaySeconds {StaySeconds}");
                    string place = $" is racer {i}.";
                    int seated = race;
                    yield return Until(() => server.HasExited || LinesWith(serverLog, place) >= seated, 40f);
                    Assert.That(LinesWith(serverLog, place), Is.EqualTo(race), $"Premise: client {i} of race {race} is racer {i}. " + Tail(serverLog));
                }
                yield return Until(() => server.HasExited || Array.TrueForAll(clients, client => client.HasExited), 300f);
                Assert.That(server.HasExited, Is.False, "The server waits for the next race. " + Tail(serverLog));
                string report = ReadShared(serverLog);
                Match over = Regex.Match(report, $@"RACE-SERVER-OVER round={race} [^\r\n]*");
                TestContext.WriteLine($"Net race T {race}: " + over.Value);
                Assert.That(over.Value, Does.Match(@"the 4 clients still here .* 0=Finished@\d+#\d 1=Finished@\d+#\d 2=Finished@\d+#\d 3=Finished@\d+#\d$"), Tail(serverLog));
                Assert.That(LinesWith(serverLog, "RACE-SERVER-ROOM empty"), Is.EqualTo(race), Tail(serverLog));
                string standings = Regex.Match(over.Value, "0=.*$").Value;
                for (int i = 0; i < runners.Length; i++)
                {
                    Assert.That(clients[i].HasExited && clients[i].ExitCode == 0, Is.True, Tail(logs[i]));
                    string text = ReadShared(logs[i]);
                    Assert.That(text, Does.Contain($"RACE-CLIENT-SETUP round={race} racer={i} "));
                    Assert.That(text, Does.Match(@"RACE-CLIENT-DONE [^\r\n]*ended=Finished@\d+ "), Tail(logs[i]));
                    Assert.That(text, Does.Contain($"RACE-CLIENT-STANDINGS you={i} {standings}"), "It must hear of the final places before the end. " + Tail(logs[i]));
                    Assert.That(text, Does.Match(@"RACE-CLIENT-LEFT reason=race\.over [^\r\n]*finished=True"), Tail(logs[i]));
                    Assert.That(text, Does.Not.Contain("RACE-CLIENT-FAULT").And.Not.Match(ExceptionLine));
                    AssertPredicted(text, i);
                }
            }
            Assert.That(ReadShared(serverLog), Does.Not.Match(ExceptionLine).And.Not.Contain("RACE-SERVER-GUARD ").And.Not.Contain("RACE-SERVER-TIMEOUT"));
            Kill(server);
        }

        // Race R (M7 4-b gate): 4 racers with interaction ON; racer 0 leaves mid-race and the remaining 3 finish with final standings.
        [UnityTest, Timeout(900000)]
        public IEnumerator FourClients_WithInteraction_OneLeavesMidRace_OthersFinishWithFinalPlaces()
        {
            const ushort port = 7821;
            const int leaveTick = 300;
            RequireBuild();
            yield return Load();
            var field = new RecordedField();
            yield return RecordField(field, idleRacer0: true);
            int last = Math.Max(field.Finish[1], Math.Max(field.Finish[2], field.Finish[3]));
            int ticks = last + SpareTicks;

            string serverLog = FreshLog($"server-{port}.log");
            var logs = new string[FieldRacers];
            Process server = Start(ServerArguments(port, serverLog, FieldRacers, interaction: true) + " -raceQuitWhenEmpty");
            yield return UntilListening(server, serverLog);
            yield return LoadEditorWorlds(FieldRacers);
            RaceClient client = EditorClient(port, field.Logs[0], ticks);
            var clients = new Process[FieldRacers];
            for (int i = 0; i < FieldRacers; i++)
            {
                if (i > 0)
                {
                    logs[i] = FreshLog($"client-{port}-{i}.log");
                    string path = LogPath($"input-{port}-{i}.bin");
                    InputLogFile.Save(path, field.Logs[i]);
                    clients[i] = Start(ClientArguments(port, logs[i], path, ticks) + $" -raceStaySeconds {StaySeconds}");
                }
                string place = $" is racer {i}.";
                yield return Until(() => server.HasExited || LinesWith(serverLog, place) > 0, 40f);
                Assert.That(LinesWith(serverLog, place), Is.EqualTo(1), $"Premise: client {i} is racer {i}. " + Tail(serverLog));
            }
            yield return Until(() => (client.GoReceived && game.Tick >= leaveTick) || server.HasExited, 90f);
            Assert.That((client.GoReceived, client.Finished, client.Predictor.Faulted), Is.EqualTo((true, false, false)), Tail(serverLog));
            client.Disconnect();
            yield return Until(() => server.HasExited && clients[1].HasExited && clients[2].HasExited && clients[3].HasExited, ticks * 0.02f + 90f);
            Assert.That(server.HasExited && server.ExitCode == 0, Is.True, Tail(serverLog));
            for (int i = 1; i < FieldRacers; i++)
            {
                Assert.That(clients[i].HasExited && clients[i].ExitCode == 0, Is.True, Tail(logs[i]));
                string text = ReadShared(logs[i]);
                Assert.That(text, Does.Contain("RACE-CLIENT-DONE").And.Not.Contain("RACE-CLIENT-FAULT").And.Not.Contain("RACE-CLIENT-TIMEOUT").And.Not.Match(ExceptionLine), Tail(logs[i]));
                Assert.That(text, Does.Match(@"RACE-CLIENT-STANDINGS you=\d+ 0=Left "), Tail(logs[i]));
                Assert.That(text, Does.Match(@"RACE-CLIENT-DONE [^\r\n]*ended=Finished@\d+ "), Tail(logs[i]));
            }
        }

        private const string ExceptionLine = @"(?m)^\w*Exception: ";

        private static bool SameBits(Vector3 a, Vector3 b) =>
            BitConverter.SingleToInt32Bits(a.x) == BitConverter.SingleToInt32Bits(b.x)
            && BitConverter.SingleToInt32Bits(a.y) == BitConverter.SingleToInt32Bits(b.y)
            && BitConverter.SingleToInt32Bits(a.z) == BitConverter.SingleToInt32Bits(b.z);

        // Whether the one other racer's visual model is currently visible in a race of two.
        private static bool OtherVisible(RaceClient client)
        {
            if (client.You < 0) return false;
            var tilt = client.TiltOf(1 - client.You);
            return tilt != null && tilt.Body != null && tilt.Body.gameObject.activeSelf;
        }

        // Tie each recording to its racer independently of process startup and simulated latency.
        private static IEnumerator FirstReservation(Process server, string serverLog, int occurrence = 1)
        {
            yield return Until(() => server.HasExited || LinesWith(serverLog, " is racer 0.") >= occurrence, 30f);
            Assert.That(LinesWith(serverLog, " is racer 0."), Is.EqualTo(occurrence), Tail(serverLog));
        }

        private static void RequireBuild()
        {
            if (!File.Exists(RaceBuildExe)) Assert.Inconclusive($"No race build at {RaceBuildExe}. Build the circuit scene as a Windows standalone player there first.");
        }

        private static string LogPath(string name) => Path.Combine(Path.GetDirectoryName(RaceBuildExe), name);

        // A log file's path, with what an earlier run left there gone.
        private static string FreshLog(string name)
        {
            string path = LogPath(name);
            if (File.Exists(path)) File.Delete(path);
            return path;
        }

        private static int LinesWith(string path, string text) => Regex.Matches(ReadShared(path), Regex.Escape(text)).Count;

        // For the races above: two racers, 40 ms round trip, and a slack of 15 ticks (300 ms). The clients play a recorded run,
        // which does not steer back when the server had to run a tick without its input, so there is more slack than in A.
        // interaction: contact, draft and catch-up. Off, every world is the run its client predicts.
        // endsRaces: the server ends a race as it does for players (M7 6-c); else its clients stay for as long as they like.
        private static string ServerArguments(ushort port, string log, int racers = 2, bool interaction = false, bool endsRaces = false) =>
            $"-batchmode -nographics -logFile \"{log}\" -raceServer -raceGridSeed {GridSeed} -racePort {port} -raceRacers {racers} -raceBuffer 15 -raceDelayMs 20 -raceSeed 7 -raceConnectTimeout 90" + (interaction ? "" : " -raceNoInteraction") + (endsRaces ? "" : ClientsStay);

        private static string ClientArguments(ushort port, string log, string inputLog, int ticks) =>
            $"-batchmode -nographics -logFile \"{log}\" -raceClient -racePort {port} -raceInputLog \"{inputLog}\" -raceTicks {ticks} -raceDelayMs 20 -raceSeed 13 -raceTimeout {(int)(ticks * 0.02f * 1.5f + 20f)}";

        // The editor's client in those races, on the preloaded editor worlds (LoadEditorWorlds).
        private RaceClient EditorClient(ushort port, InputLog log, int ticks, string password = null)
        {
            game.ReturnToStart();
            Time.timeScale = 1f;
            var host = new GameObject("RaceClient");
            hosts.Add(host);
            host.SetActive(false);
            RaceClient client = host.AddComponent<RaceClient>();
            client.Configure(editorWorlds, new InputReplay(log), "127.0.0.1", port, 0.02d, 0d, 11, ticks, showRemote: true, quitWhenDone: false, password: password);
            host.SetActive(true);
            client.Begin();
            return client;
        }

        // Whether the client's newest standings give its own racer a place that nobody can take any more.
        private static bool HasAFinalPlace(RaceClient client)
        {
            if (client.Standings == null || client.You < 0) return false;
            RaceStandings.Entry own = client.Standings[client.You];
            return own.Status == RaceStandings.Status.Finished && own.Final;
        }

        // NaN for no values, which no range takes.
        private static double Median(List<int> values)
        {
            if (values.Count == 0) return double.NaN;
            var sorted = new List<int>(values);
            sorted.Sort();
            int middle = sorted.Count / 2;
            return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2d;
        }

        private static string Smallest(List<int> values)
        {
            if (values.Count == 0) return "(none)";
            int smallest = values[0];
            foreach (int value in values) if (value < smallest) smallest = value;
            return smallest.ToString();
        }

        private static void AssertBothFinishedWithoutAFault(Outcome o, string states)
        {
            Assert.That(o.EditorFault, Is.Null, "The editor client's prediction broke. " + states);
            Assert.That(o.BFaultLines, Is.EqualTo(0), "The player client's prediction broke. " + states + " " + o.ClientB);
            Assert.That(o.Finished, Is.True, "The editor client did not finish. " + states + " " + o.ServerLog);
            Assert.That(o.BTimedOut, Is.False, "The player client timed out. " + o.ClientB);
            Assert.That(o.BDone, Is.True, "The player client did not finish. " + o.ClientB);
            AssertStartedTogether(o);
            for (int i = 0; i < 2; i++)
                Assert.That(o.Violations[i], Is.EqualTo(0), $"racer {i}: the server held something against an honest client (-1: the race build is too old, rebuild it). " + states + " " + o.ServerLog);
            Assert.That(o.ServerGuardLines, Is.EqualTo(0), "The server warned about a client or sent one away. " + o.ServerLog);
        }

        // With no input missed, each client's own state for its last tick is the server's, bit for bit.
        private static void AssertCheckpointsMatch(Outcome o)
        {
            string states = States(o);
            TestContext.WriteLine("States: " + states);
            Assert.That(o.EditorCheckpoint, Is.EqualTo("match"), "The editor client's state for its last tick against the server's. " + states);
            Assert.That(o.BCheckpoint, Is.EqualTo("match"), "The player client's state for its last tick against the server's (null: the race build is too old, rebuild it). " + states + " " + o.ClientB);
        }

        private static string States(Outcome o) =>
            $"editor client: checkpoint {o.EditorCheckpoint}, {o.StatesCompared} states compared, {o.EditorStatesIgnored} ignored, {o.Corrections} corrections, {o.EditorResyncs} resyncs over {o.EditorSkipped} ticks in {o.EditorResyncMs:F3} ms, {o.EditorDropped:F1} owed ticks dropped, {o.EditorInputsLost} inputs lost, fault {o.EditorFault ?? "none"}; " +
            $"player client: checkpoint {o.BCheckpoint ?? "(no field)"}, {o.BCompared} compared, {o.BStatesIgnored} ignored, {o.BCorrections} corrections, {o.BResyncs} resyncs over {o.BSkipped} ticks, {o.BInputsLost} inputs lost, {o.BFaultLines} fault lines; " +
            $"server: {o.ServerLost} messages lost, missed {o.Missed[0]} and {o.Missed[1]}, violations {o.Violations[0]} and {o.Violations[1]}, {o.ServerGuardLines} guard lines; the editor stood still at tick {o.StalledAt}.";

        // Both clients were told to go once, counted down, and the server started both racers in one frame.
        private static void AssertStartedTogether(Outcome o)
        {
            string start = $"server: {o.ServerGoLines} go lines, racer 0 started on frame {o.ServerStartFrame[0]} ({o.ServerStartLines[0]} lines), racer 1 on frame {o.ServerStartFrame[1]} ({o.ServerStartLines[1]} lines); " +
                           $"editor client took the go {o.EditorGo}; player client: {o.BGoLines} go lines, {o.BCountdownLines} countdown lines.";
            TestContext.WriteLine("Start: " + start);
            Assert.That(o.ServerGoLines, Is.EqualTo(1), "The server must tell the racers to go exactly once. " + start + " " + o.ServerLog);
            Assert.That(o.EditorGo, Is.True, "The editor client never took the go. " + start);
            Assert.That(o.BGoLines, Is.EqualTo(1), "The player client must take the go exactly once. " + start + " " + o.ClientB);
            Assert.That(o.BCountdownLines, Is.EqualTo(1), "The player client must count down and start once. " + start + " " + o.ClientB);
            for (int i = 0; i < 2; i++) Assert.That(o.ServerStartLines[i], Is.EqualTo(1), $"racer {i} must start exactly once. " + start + " " + o.ServerLog);
            Assert.That(o.ServerStartFrame[0], Is.EqualTo(o.ServerStartFrame[1]), "Both racers must start in the same server frame. " + start);
        }

        private static List<(int Tick, string Places)> Within(List<(int Tick, string Places)> orders, int ticks) =>
            orders.FindAll(e => e.Tick <= ticks);

        private static string Join(List<(int Tick, string Places)> orders) =>
            string.Join(", ", orders.ConvertAll(e => $"{e.Tick}:{e.Places}"));

        // "0=1 1=2" with the two racers' numbers exchanged: "0=2 1=1".
        private static string Swapped(string places)
        {
            string[] parts = places.Split(' ');
            Assert.That(parts.Length, Is.EqualTo(2), $"Not a two-racer order: \"{places}\".");
            return $"0={parts[1].Substring(2)} 1={parts[0].Substring(2)}";
        }

        // Plays a log offline and keeps the state after every tick (index = tick; tick 0 is the state StartRun leaves), the
        // way the server hands states out (ServerInputBuffer.AfterTick). The run must still be going after `ticks`.
        private List<SimSnapshot> Play(int racer, InputLog log, int ticks)
        {
            Grid(racer, 1);
            var replay = new InputReplay(log);
            Time.timeScale = 0f;
            game.SetInputSource(replay);
            game.StartRun();
            var states = new List<SimSnapshot>(ticks + 1) { game.CaptureSnapshot() };
            while (game.IsRunning && game.Tick < ticks)
            {
                game.StepTick(replay);
                if (game.IsRunning) states.Add(game.CaptureSnapshot());
            }
            Assert.That(game.IsRunning, Is.True, $"Premise: the run must still be going after {ticks} ticks; it ended at tick {game.Tick} (failed {game.HasFailed}, finished {game.HasFinished}).");
            Assert.That(states[ticks].Tick, Is.EqualTo(ticks));
            return states;
        }

        // The orders the server's RaceOrder goes through for these two runs (racer 0, racer 1), each when it changes, as
        // (compared tick, places), only those that place both racers, within the ticks.
        private static List<(int Tick, string Places)> ExpectedOrders(List<SimSnapshot> run0, List<SimSnapshot> run1, int ticks)
        {
            var order = new RaceOrder(2, OrderMarginMetres);
            var orders = new List<(int Tick, string Places)>();
            order.Start(0);
            order.Start(1);
            for (int t = 0; t <= ticks; t++)
            {
                for (int racer = 0; racer < 2; racer++)
                {
                    if (!order.Advance(racer, t, (racer == 0 ? run0 : run1)[t].Circuit.Laps.Progress)) continue;
                    if (order[0] > 0 && order[1] > 0) orders.Add((order.ComparedTick, RaceOrder.Describe(order.ToArray())));
                }
            }
            return orders;
        }

        private static string Orders(Outcome o) =>
            $"editor client \"{o.EditorOrder}\" ({o.EditorOrderCount} taken); player client \"{o.BOrder}\" ({o.BOrderLines} lines, refused {o.BOrderRefused}); " +
            $"server: {o.ServerOrderLines} lines, last \"{o.ServerLastOrder}\".";

        // A line of RaceStandings.Describe for a fall or a finish.
        private static bool HasEnded(string line) =>
            line != null && (line.StartsWith("Failed", StringComparison.Ordinal) || line.StartsWith("Finished", StringComparison.Ordinal));

        private static string Standings(Outcome o) =>
            $"editor client: you={o.EditorYou} \"{o.EditorStandings}\" ({o.EditorStandingsCount} taken); player client: you={o.BYou} \"{o.BStandings}\" ({o.BStandingsLines} lines, refused {o.BStandingsRefused}); " +
            $"server: {o.ServerStandingsLines} lines, last \"{o.ServerLastStandings}\".";

        // Racer i's line in RaceStandings.Describe's text ("0=Running 1=Failed@657"), or null.
        private static string LineOf(string standings, int racer)
        {
            if (standings == null) return null;
            string prefix = racer + "=";
            foreach (string part in standings.Split(' ')) if (part.StartsWith(prefix, StringComparison.Ordinal)) return part.Substring(prefix.Length);
            return null;
        }

        // serverEnd: "<reason>@<tick>" within the ticks, or "none". A line fits it when it is that end (a finish with any
        // place), or, for "none", when the racer is running or ended after the ticks.
        private static bool FitsTheServersEnd(string line, string serverEnd, int ticks)
        {
            if (line == null) return false;
            if (serverEnd != "none") return line == serverEnd || line.StartsWith(serverEnd + "#", StringComparison.Ordinal);
            if (line == "Running") return true;
            Match m = Regex.Match(line, @"^(?:Failed|Finished)@(\d+)");
            return m.Success && int.Parse(m.Groups[1].Value) > ticks;
        }

        // The racer the server gave this client, or -1.
        private static int RacerOf(Outcome o, ulong clientId)
        {
            for (int i = 0; i < 2; i++) if (o.RacerClientLines[i] > 0 && o.RacerClient[i] == clientId) return i;
            return -1;
        }

        private static string Describe(Outcome o) =>
            $"editor client: finished {o.Finished}, {o.StatesCompared} states compared, {o.Corrections} corrections; player client: {o.BCompared} compared, {o.BCorrections} corrections, {o.BRemote} remote positions; " +
            $"remote positions at the editor: {o.RemoteSamples} ({o.RemoteChecked} checked against the other racer's offline run, {o.RemoteMismatches} differ; from its tick {o.FirstRemoteTick}, {o.RemoteBreaks} breaks; first at the editor's tick {o.FirstRemoteAt}, the editor ended at tick {o.EndAt}); ghost: {o.GhostFrames} frames, largest step {o.GhostLargestStep:F3} m, jumps {o.GhostJumps}; " +
            $"server racer 0: ran {o.Ticks?[0]}, received {o.Received?[0]}, missed {o.Missed?[0]}, late {o.Late?[0]}; racer 1: ran {o.Ticks?[1]}, received {o.Received?[1]}, missed {o.Missed?[1]}, late {o.Late?[1]}; " +
            $"editor frames: longest {o.LongestFrameMs:F1} ms after tick {o.LongestFrameTick}, over 50 ms {o.SlowFrames} [{o.SlowFrameList}], first standings at tick {o.FirstStandingsTick}.";

        // record: the editor client's and the player client's logs, made once the circuit is loaded; without it both play the
        // same bot policy from different slots. bufferTicks: target input slack. lossPct: the share of input messages
        // and time requests each client loses; serverLossPct: how many percent of its states, positions and time answers the
        // server loses. stallMs: how long the editor's main thread stands still, once, when its client
        // has run stallTick ticks (0: never).
        private IEnumerator Scenario(ushort port, int ticks, int bufferTicks, int delayMs, int jitterMs, Action<Outcome> done,
            Func<(InputLog Editor, InputLog Player)> record = null, int lossPct = 0, int serverLossPct = 0, int stallTick = 0, int stallMs = 0)
        {
            RequireBuild();
            yield return Load();
            InputLog log, playerLog;
            if (record != null) (log, playerLog) = record();
            else (log, playerLog) = (RecordBot(0, BotTicks), RecordBot(1, BotTicks));
            Assert.That(Math.Min(log.Count, playerLog.Count), Is.GreaterThanOrEqualTo(ticks), "Premise: both recordings cover the race.");
            List<SimSnapshot> otherRun = Play(1, playerLog, ticks);
            game.ReturnToStart();
            string dir = Path.GetDirectoryName(RaceBuildExe);
            string logFile = Path.Combine(dir, $"input-{port}.bin");
            InputLogFile.Save(logFile, playerLog);
            string serverLog = Path.Combine(dir, $"server-{port}.log");
            string clientLog = Path.Combine(dir, $"client-{port}.log");
            foreach (string stale in new[] { serverLog, clientLog }) if (File.Exists(stale)) File.Delete(stale);

            // Past their last tick the clients send no input and stay all the same: the server must not take that for silence.
            Process server = Start($"-batchmode -nographics -logFile \"{serverLog}\" -raceServer -raceGridSeed {GridSeed} -racePort {port} -raceRacers 2 -raceBuffer {bufferTicks} " +
                                   $"-raceDelayMs {delayMs} -raceJitterMs {jitterMs} -raceSeed 7 -raceConnectTimeout 90 -raceCheckpointTick {ticks} -raceLossPct {serverLossPct} " +
                                   "-raceInputTimeout 120 -raceQuitWhenEmpty -raceNoInteraction" + ClientsStay);
            yield return UntilListening(server, serverLog);

            // Record all incoming opponent field positions, including tick zero.
            yield return LoadEditorWorlds(2);
            var received = new List<(int Tick, Vector3 Position)>(ticks + 64);
            int firstRemoteAt = -1;
            bool stateSubscribed = false;
            Time.timeScale = 1f;
            var host = new GameObject("RaceClient");
            hosts.Add(host);
            host.SetActive(false);
            RaceClient client = host.AddComponent<RaceClient>();
            client.Configure(editorWorlds, new InputReplay(log), "127.0.0.1", port, delayMs / 1000d, jitterMs / 1000d, 11, ticks, showRemote: true, quitWhenDone: false, lossRate: lossPct / 100d);
            var slacks = new List<(int Tick, int Slack)>(ticks + 64);
            int newestServerTick = -1;
            client.SlackReceived += (tick, slack) =>
            {
                slacks.Add((tick, slack));
                if (tick > newestServerTick) newestServerTick = tick;
            };
            ulong editorId = 0;
            int editorIdLines = 0;
            var editorOrders = new List<(int Tick, string Places)>();
            editorLogWatch = (message, stackTrace, type) =>
            {
                Match order = Regex.Match(message, ClientOrderPattern);
                if (order.Success)
                {
                    AddIfBothPlaced(editorOrders, order);
                    return;
                }
                Match m = Regex.Match(message, ConnectedPattern);
                if (!m.Success) return;
                editorIdLines++;
                editorId = ulong.Parse(m.Groups[1].Value);
            };
            Application.logMessageReceived += editorLogWatch;
            host.SetActive(true);
            client.Begin();
            yield return FirstReservation(server, serverLog);
            Process playerClient = Start($"-batchmode -nographics -logFile \"{clientLog}\" -raceClient -racePort {port} -raceInputLog \"{logFile}\" -raceTicks {ticks} " +
                                         $"-raceDelayMs {delayMs} -raceJitterMs {jitterMs} -raceSeed 13 -raceTimeout {(int)(ticks * 0.02f * 1.5f + 20f)} -raceLossPct {lossPct} -raceStaySeconds {StaySeconds}");

            var outcome = new Outcome { FirstStandingsTick = -1, LongestFrameTick = -1, StalledAt = -1, ServerTickAfterStall = -1 };
            var slowFrames = new List<string>();
            bool havePrevious = false;
            Vector3 previous = default;
            float deadline = Time.realtimeSinceStartup + ticks * 0.02f * 1.6f + 60f;
            while (!client.Finished && Time.realtimeSinceStartup < deadline && !server.HasExited)
            {
                if (!stateSubscribed && client.Predictor != null)
                {
                    stateSubscribed = true;
                    client.Predictor.StateReceived += (racer, tick, position) =>
                    {
                        if (racer == client.Predictor.You) return;
                        if (firstRemoteAt < 0) firstRemoteAt = game.Tick;
                        received.Add((tick, position));
                    };
                }
                yield return null;
                // The frame after the standstill: what the server sent meanwhile has been read.
                if (outcome.StalledAt >= 0 && outcome.ServerTickAfterStall < 0) outcome.ServerTickAfterStall = newestServerTick;
                // The go starts the countdown, which puts the tick back to 0 from wherever the recording left it.
                if (stallMs > 0 && outcome.StalledAt < 0 && client.GoReceived && game.Tick >= stallTick)
                {
                    outcome.StalledAt = game.Tick;
                    System.Threading.Thread.Sleep(stallMs);
                }
                if (client.Connected)
                {
                    float frameMs = Time.unscaledDeltaTime * 1000f;
                    if (frameMs > outcome.LongestFrameMs)
                    {
                        outcome.LongestFrameMs = frameMs;
                        outcome.LongestFrameTick = game.Tick;
                    }
                    if (frameMs > 50f)
                    {
                        outcome.SlowFrames++;
                        if (slowFrames.Count < 10) slowFrames.Add($"{game.Tick}:{frameMs:F0}");
                    }
                    if (outcome.FirstStandingsTick < 0 && client.StandingsReceived > 0) outcome.FirstStandingsTick = game.Tick;
                }
                if (client.You >= 0 && client.GoReceived && client.WorldOf(1 - client.You) != null && client.WorldOf(1 - client.You).IsRunning)
                {
                    Vector3 pos = client.TiltOf(1 - client.You).Body.position;
                    if (havePrevious)
                    {
                        float step = Vector3.Distance(previous, pos);
                        outcome.GhostFrames++;
                        if (step > outcome.GhostLargestStep) outcome.GhostLargestStep = step;
                        // At 30 m/s a frame of 0.1 s is 3 m; more than 6 m in one frame is a jump, not a run.
                        if (step > 6f) outcome.GhostJumps++;
                    }
                    previous = pos;
                    havePrevious = true;
                }
            }
            outcome.SlowFrameList = string.Join(" ", slowFrames);

            outcome.Finished = client.Finished;
            outcome.EditorGo = client.GoReceived;
            FieldPredictor p = client.Predictor;
            outcome.EditorEnded = "none";
            if (p != null)
            {
                outcome.Corrections = p.Corrections;
                outcome.OwnCorrections = p.OwnCorrections;
                outcome.StatesCompared = p.StatesCompared;
                if (p.ServerEnded) outcome.EditorEnded = $"{p.EndReason}@{p.EndTick}";
                outcome.EditorStatesIgnored = p.StatesIgnored;
                outcome.EditorResyncs = p.Resyncs;
                outcome.EditorSkipped = p.ResyncSkippedTicks;
                outcome.EditorResyncMs = p.ResyncMilliseconds;
                outcome.EditorFault = p.FaultReason;
            }
            outcome.RemoteSamples = received.Count;
            outcome.EditorInputsLost = client.InputsLost;
            outcome.EditorDropped = client.DroppedTicks;
            outcome.EditorSlacks = slacks;
            outcome.EditorCheckpoint = client.Checkpoint;
            outcome.RemotePositions = received;
            outcome.EndAt = game.Tick;
            outcome.FirstRemoteAt = firstRemoteAt;
            outcome.FirstRemoteTick = received.Count > 0 ? received[0].Tick : -1;
            for (int i = 1; i < received.Count; i++)
            {
                if (received[i].Tick <= received[i - 1].Tick) outcome.RemoteOutOfOrder++;
                if (received[i].Tick != received[i - 1].Tick + 1) outcome.RemoteBreaks++;
            }
            foreach ((int tick, Vector3 position) in received)
            {
                if (tick > ticks) continue;
                Vector3 offline = otherRun[tick].Position;
                outcome.RemoteChecked++;
                if (BitConverter.SingleToInt32Bits(offline.x) != BitConverter.SingleToInt32Bits(position.x)
                    || BitConverter.SingleToInt32Bits(offline.y) != BitConverter.SingleToInt32Bits(position.y)
                    || BitConverter.SingleToInt32Bits(offline.z) != BitConverter.SingleToInt32Bits(position.z)) outcome.RemoteMismatches++;
            }

            // Both clients stay in the race until everything about it has been read: the player client leaves by itself
            // StaySeconds after it is done, then the editor leaves, then the server has no client and quits.
            // Until the player client is done too the editor client still takes standings and orders (an end of the other racer,
            // or an order for a tick it reaches, can come after this client finished), and the last are on their way for
            // as long as a message takes.
            float exitDeadline = Time.realtimeSinceStartup + 25f;
            while (!playerClient.HasExited && !IsOver(clientLog) && Time.realtimeSinceStartup < exitDeadline) yield return null;
            yield return new WaitForSecondsRealtime(1f + 2f * (delayMs + jitterMs) / 1000f);
            outcome.EditorStandings = client.Standings == null ? null : RaceStandings.Describe(client.Standings);
            outcome.EditorYou = client.You;
            outcome.EditorStandingsCount = client.StandingsReceived;
            outcome.EditorGhostVisible = OtherVisible(client);
            outcome.EditorHasStandingsView = client.StandingsView != null;
            outcome.EditorOrder = client.Order == null ? null : RaceOrder.Describe(client.Order);
            outcome.EditorOrderCount = client.OrderReceived;
            // Watched until here: once the player client leaves, there are orders without it.
            Application.logMessageReceived -= editorLogWatch;
            editorLogWatch = null;
            outcome.EditorId = editorId;
            outcome.EditorIdLines = editorIdLines;
            outcome.EditorOrders = editorOrders;

            exitDeadline = Time.realtimeSinceStartup + 25f;
            while (!playerClient.HasExited && Time.realtimeSinceStartup < exitDeadline) yield return null;
            Kill(playerClient);
            // A racer whose run is over does not leave the standings any more.
            yield return Until(() => HasLeftOrEnded(client, 1 - client.You), 5f);
            if (HasLeftOrEnded(client, 1 - client.You)) outcome.EditorStandingsAfterLeaving = RaceStandings.Describe(client.Standings);
            client.Disconnect();
            exitDeadline = Time.realtimeSinceStartup + 15f;
            while (!server.HasExited && Time.realtimeSinceStartup < exitDeadline) yield return null;
            Kill(server);
            UnityEngine.Object.Destroy(host);
            yield return null;

            ReadLogs(serverLog, clientLog, ticks, ref outcome);
            done(outcome);
        }

        private static bool HasLeftOrEnded(RaceClient client, int racer)
        {
            if (client.Standings == null || racer < 0 || racer >= client.Standings.Count) return false;
            RaceStandings.Status status = client.Standings[racer].Status;
            return status != RaceStandings.Status.Waiting && status != RaceStandings.Status.Running;
        }

        // Starts the race build; TearDown ends it if the test did not get to.
        private Process Start(string arguments)
        {
            var start = new ProcessStartInfo(RaceBuildExe, arguments) { UseShellExecute = false, CreateNoWindow = true };
            Process process = Process.Start(start);
            Assert.That(process, Is.Not.Null);
            processes.Add(process);
            return process;
        }

        private static void Kill(Process process)
        {
            if (process.HasExited) return;
            process.Kill();
            process.WaitForExit(5000);
        }

        private static IEnumerator UntilListening(Process server, string serverLog)
        {
            yield return Until(() => server.HasExited || LogHas(serverLog, "RACE-SERVER listening"), 60f);
            Assert.That(LogHas(serverLog, "RACE-SERVER listening"), Is.True, "The server did not start listening. " + Tail(serverLog));
        }

        // Waits until it is so, or that many seconds; the caller asserts which.
        private static IEnumerator Until(Func<bool> done, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        // Whether the player client with this log is done, one way or another (it then stays a while or quits).
        private static bool IsOver(string clientLog)
        {
            string text = ReadShared(clientLog);
            return text.Contains("RACE-CLIENT-DONE") || text.Contains("RACE-CLIENT-FAULT") || text.Contains("RACE-CLIENT-TIMEOUT") || text.Contains("RACE-CLIENT-LEFT");
        }

        // The processes may still hold their log files open, so they are opened for sharing.
        private static string ReadShared(string path)
        {
            if (!File.Exists(path)) return "";
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        private static bool LogHas(string path, string text) => ReadShared(path).Contains(text);

        private static string Tail(string path)
        {
            string text = ReadShared(path);
            return text.Length == 0 ? $"(no log at {path})" : "log tail: " + text.Substring(Math.Max(0, text.Length - 1500));
        }

        // ticks: the clients' last tick; a server end after it is one the clients ignore (it ran on controls they never sent).
        private static void ReadLogs(string serverLog, string clientLog, int ticks, ref Outcome outcome)
        {
            string server = ReadShared(serverLog);
            outcome.ServerLog = Tail(serverLog);
            outcome.Ticks = new int[2];
            outcome.Received = new int[2];
            outcome.Missed = new int[2];
            outcome.Late = new int[2];
            outcome.ServerRunEnded = new bool[2];
            foreach (Match m in Regex.Matches(server, @"RACE-SERVER racer (\d+): the run is no longer going"))
            {
                int racer = int.Parse(m.Groups[1].Value);
                if (racer >= 0 && racer <= 1) outcome.ServerRunEnded[racer] = true;
            }
            outcome.ServerEndOf = new[] { "none", "none" };
            outcome.ServerEndLines = new int[2];
            foreach (Match m in Regex.Matches(server, @"RACE-SERVER-END racer=(\d+) reason=(\w+) tick=(\d+)"))
            {
                int racer = int.Parse(m.Groups[1].Value);
                if (racer < 0 || racer > 1)
                {
                    outcome.StrayRacerLines++;
                    continue;
                }
                outcome.ServerEndLines[racer]++;
                if (int.Parse(m.Groups[3].Value) <= ticks) outcome.ServerEndOf[racer] = $"{m.Groups[2].Value}@{m.Groups[3].Value}";
            }
            outcome.RacerClient = new ulong[2];
            outcome.RacerClientLines = new int[2];
            foreach (Match m in Regex.Matches(server, @"RACE-SERVER client (\d+) is racer (\d+)\."))
            {
                int racer = int.Parse(m.Groups[2].Value);
                if (racer < 0 || racer > 1)
                {
                    outcome.StrayRacerLines++;
                    continue;
                }
                outcome.RacerClientLines[racer]++;
                outcome.RacerClient[racer] = ulong.Parse(m.Groups[1].Value);
            }
            foreach (Match m in Regex.Matches(server, @"RACE-SERVER-DONE racer=(\d+) ticks=(\d+) received=(\d+) missed=(\d+) late=(\d+)"))
            {
                int racer = int.Parse(m.Groups[1].Value);
                if (racer < 0 || racer > 1) continue;
                outcome.Ticks[racer] = int.Parse(m.Groups[2].Value);
                outcome.Received[racer] = int.Parse(m.Groups[3].Value);
                outcome.Missed[racer] = int.Parse(m.Groups[4].Value);
                outcome.Late[racer] = int.Parse(m.Groups[5].Value);
            }
            outcome.Violations = new[] { -1, -1 };
            foreach (Match m in Regex.Matches(server, @"RACE-SERVER-DONE racer=(\d+) [^\r\n]* violations=(\d+)"))
            {
                int racer = int.Parse(m.Groups[1].Value);
                if (racer >= 0 && racer <= 1) outcome.Violations[racer] = int.Parse(m.Groups[2].Value);
            }
            outcome.MissedByTick = new[] { new Dictionary<int, int>(), new Dictionary<int, int>() };
            foreach (Match m in Regex.Matches(server, @"RACE-SERVER-MISSED racer=(\d+) tick=(\d+) missed=(\d+)"))
            {
                int racer = int.Parse(m.Groups[1].Value);
                if (racer >= 0 && racer <= 1) outcome.MissedByTick[racer][int.Parse(m.Groups[2].Value)] = int.Parse(m.Groups[3].Value);
            }
            outcome.ServerLost = -1;
            foreach (Match m in Regex.Matches(server, @"RACE-SERVER-DONE racer=\d+ [^\r\n]* lost=(\d+)"))
                outcome.ServerLost = Math.Max(outcome.ServerLost, 0) + int.Parse(m.Groups[1].Value);
            outcome.ServerGuardLines = Regex.Matches(server, @"RACE-SERVER-GUARD ").Count;
            // The race as it was while both were in it: from the first leaving on the server tells of that.
            Match leaving = Regex.Match(server, @"RACE-SERVER client \d+ \(racer \d+\) disconnected\.");
            string together = leaving.Success ? server.Substring(0, leaving.Index) : server;
            foreach (Match m in Regex.Matches(together, @"RACE-SERVER-STANDINGS v=\d+ ([^\r\n]+)"))
            {
                outcome.ServerStandingsLines++;
                outcome.ServerLastStandings = m.Groups[1].Value;
            }
            string client = ReadShared(clientLog);
            outcome.BYou = -1;
            foreach (Match m in Regex.Matches(client, @"RACE-CLIENT-STANDINGS you=(\d+) ([^\r\n]+)"))
            {
                outcome.BStandingsLines++;
                outcome.BYou = int.Parse(m.Groups[1].Value);
                outcome.BStandings = m.Groups[2].Value;
            }
            outcome.ServerOrders = new List<(int Tick, string Places)>();
            foreach (Match m in Regex.Matches(together, @"RACE-SERVER-ORDER v=\d+ tick=(-?\d+) ([^\r\n]+)"))
            {
                outcome.ServerOrderLines++;
                outcome.ServerLastOrder = m.Groups[2].Value;
                AddIfBothPlaced(outcome.ServerOrders, m);
            }
            outcome.BOrders = new List<(int Tick, string Places)>();
            foreach (Match m in Regex.Matches(client, ClientOrderPattern))
            {
                outcome.BOrderLines++;
                outcome.BOrder = m.Groups[2].Value;
                AddIfBothPlaced(outcome.BOrders, m);
            }
            outcome.BOrderRefused = client.Contains("RaceClient: an order for");
            outcome.BGhostHidden = Regex.Matches(client, @"RACE-CLIENT-GHOST hidden").Count;
            outcome.BStandingsRefused = client.Contains("RaceClient: standings for racer") || client.Contains("RaceClient: the standings say");
            Match done = Regex.Match(client, @"RACE-CLIENT-DONE compared=(\d+) remote=(\d+) corrections=(\d+) ownCorrections=(\d+) [^\r\n]*ended=(\S+)");
            outcome.ClientB = done.Success ? done.Value : Tail(clientLog);
            outcome.BDone = done.Success;
            Match lost = Regex.Match(client, @"RACE-CLIENT-DONE [^\r\n]* inputsLost=(\d+)");
            outcome.BInputsLost = lost.Success ? int.Parse(lost.Groups[1].Value) : -1;
            Match held = Regex.Match(client, @"RACE-CLIENT-DONE [^\r\n]* resyncs=(\d+) skipped=(\d+) [^\r\n]*statesIgnored=(\d+) checkpoint=(\S+)");
            outcome.BResyncs = held.Success ? int.Parse(held.Groups[1].Value) : -1;
            outcome.BSkipped = held.Success ? int.Parse(held.Groups[2].Value) : -1;
            outcome.BStatesIgnored = held.Success ? int.Parse(held.Groups[3].Value) : -1;
            outcome.BCheckpoint = held.Success ? held.Groups[4].Value : null;
            outcome.BFaultLines = Regex.Matches(client, "RACE-CLIENT-FAULT").Count;
            outcome.BTimedOut = client.Contains("RACE-CLIENT-TIMEOUT");
            foreach (Match m in Regex.Matches(client, ConnectedPattern))
            {
                outcome.BIdLines++;
                outcome.BId = ulong.Parse(m.Groups[1].Value);
            }
            outcome.ServerGoLines = Regex.Matches(server, @"RACE-SERVER-GO ").Count;
            outcome.ServerStartFrame = new[] { -1, -1 };
            outcome.ServerStartLines = new int[2];
            foreach (Match m in Regex.Matches(server, @"RACE-SERVER racer (\d+) started on frame (\d+)"))
            {
                int racer = int.Parse(m.Groups[1].Value);
                if (racer < 0 || racer > 1)
                {
                    outcome.StrayRacerLines++;
                    continue;
                }
                outcome.ServerStartLines[racer]++;
                outcome.ServerStartFrame[racer] = int.Parse(m.Groups[2].Value);
            }
            outcome.BGoLines = Regex.Matches(client, @"RACE-CLIENT-GO ").Count;
            outcome.BCountdownLines = Regex.Matches(client, @"RACE-CLIENT-COUNTDOWN done").Count;
            if (done.Success)
            {
                outcome.BCompared = int.Parse(done.Groups[1].Value);
                outcome.BRemote = int.Parse(done.Groups[2].Value);
                outcome.BCorrections = int.Parse(done.Groups[3].Value);
                outcome.BOwnCorrections = int.Parse(done.Groups[4].Value);
                outcome.BEnded = done.Groups[5].Value;
            }
        }

        // An order line matched with (tick, places) groups; kept when it places every racer (RaceOrder.Describe writes "-" for none).
        private static void AddIfBothPlaced(List<(int Tick, string Places)> orders, Match m)
        {
            string places = m.Groups[2].Value.TrimEnd();
            if (!places.Contains("-")) orders.Add((int.Parse(m.Groups[1].Value), places));
        }

        private IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(CircuitScene, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Fail("Network race tests require the Unity Editor.");
            yield break;
#endif
            RaceWorld world = RaceWorld.FromScene(SceneManager.GetActiveScene());
            game = world.Game;
            player = world.Player;
            grapple = world.Grapple;
            circuit = world.Circuit;
            RaceAssembler assembler = null;
            foreach (GameObject root in world.Scene.GetRootGameObjects())
            {
                assembler = root.GetComponentInChildren<RaceAssembler>(true);
                if (assembler != null) break;
            }
            Assert.That(assembler, Is.Not.Null);
            Assert.That(assembler.Catalog.TryFindRunner("RunnerProfile_Alpha", out var alpha), Is.True);
            player.Configure(alpha);
            yield return null;
        }

        private void Grid(int racer, int round)
        {
            game.ReturnToStart();
            circuit.UseStartSlot(2, StartGrid.Assign(2, GridSeed + round)[racer]);
            game.ReturnToStart();
        }

        // weaveFrom..weaveTo: ticks of the run (from inclusive) on which the bot's steering is overridden by a weave; none
        // by default.
        private InputLog RecordBot(int racer, int ticks, int weaveFrom = 0, int weaveTo = 0, int round = 1)
        {
            Grid(racer, round);
            var log = new InputLog();
            IInputSource bot = new CircuitBot(game, player, grapple, circuit);
            if (weaveTo > weaveFrom) bot = new WeaveWindow(bot, game, weaveFrom, weaveTo);
            var recorder = new InputRecorder(bot, log);
            Time.timeScale = 0f;
            game.SetInputSource(recorder);
            game.StartRun();
            while (game.IsRunning && game.Tick < ticks) game.StepTick(recorder);
            Assert.That(game.IsRunning, Is.True, $"The bot's run ended at tick {game.Tick}.");
            Assert.That(log.Count, Is.EqualTo(ticks));
            KeepRecording();
            return log;
        }

        // The bot's run to the finish of the race; the log is as long as that run.
        private InputLog RecordBotToFinish(int racer)
        {
            Grid(racer, 1);
            var log = new InputLog();
            var recorder = new InputRecorder(new CircuitBot(game, player, grapple, circuit), log);
            Time.timeScale = 0f;
            game.SetInputSource(recorder);
            game.StartRun();
            while (game.IsRunning && game.Tick < RaceTicksLimit) game.StepTick(recorder);
            Assert.That(game.HasFinished, Is.True, $"Premise: the bot's run must finish within {RaceTicksLimit} ticks: tick {game.Tick}, failed {game.HasFailed}.");
            Assert.That(log.Count, Is.EqualTo(game.Tick));
            KeepRecording();
            return log;
        }

        // The game clears its input source on every reset, and a recorder clears its log with it: take the recorder off
        // before the next one (Grid), or the recording is gone.
        private void KeepRecording() => game.SetInputSource(new InputReplay(new InputLog()));

        // Another source's input with the steering replaced by a weave (full right, then full left, WeavePeriod ticks each)
        // on ticks from..to (from inclusive) of the run. Weaving runs a longer line than the bot's, so two runs that weave on
        // different ticks gain and lose ground on each other. (Until R4b this held drift, which no longer exists.)
        private sealed class WeaveWindow : IInputSource
        {
            private const int WeavePeriod = 10;
            private readonly IInputSource inner;
            private readonly ChainRushGame game;
            private readonly int from;
            private readonly int to;

            public WeaveWindow(IInputSource inner, ChainRushGame game, int from, int to)
            {
                if (from < 0 || to <= from) throw new ArgumentOutOfRangeException(nameof(to), to, $"WeaveWindow: ticks {from}..{to} is not a window.");
                this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
                this.game = game ?? throw new ArgumentNullException(nameof(game));
                this.from = from;
                this.to = to;
            }

            public void Poll() => inner.Poll();
            public void Clear() => inner.Clear();

            // Read while the tick runs: game.Tick is the tick being run.
            public TickInput Consume()
            {
                TickInput input = inner.Consume();
                int tick = game.Tick;
                if (tick < from || tick >= to) return input;
                float steer = (tick - from) / WeavePeriod % 2 == 0 ? 1f : -1f;
                return new TickInput(steer, input.PrimaryPressed, input.ReleasePressed, input.SwingHeld, input.ChainActionPressed, input.SwingPressed);
            }
        }
    }
}
