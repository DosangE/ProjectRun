using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Audio;
using ProtoHarness.ChainRush.Bots;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Motion;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace ProtoHarness.Tests.PlayMode
{
    // Explicit on both suite and leaves: only a name selection may run these measurements.
    [Explicit]
    public sealed class BotLapBenchTests
    {
        private const int TickLimit = 60000;
        // 0.5 s (user 2026-11-16): the simulation's wait, whose 25th tick may hook again (Phase C-2 B1 — bots read it now).
        private static readonly int RehookTicks = RunnerMotor.ContactRehookTicks;
        private static readonly string[] Tracks = { "Stadium", "Skyway", "FingerLanes", "PalmCoast", "SummitDrop" };
        private static readonly string RaceGhostFolder = Path.Combine(Path.GetTempPath(), "ProtoHarnessTests", "BotBenchRaceGhosts");
        private float scale, volume;
        private string commit;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            scale = Time.timeScale;
            volume = AudioListener.volume;
            Time.timeScale = 0f; // Synchronous fixed ticks, as in the existing SummitDrop measurements.
            AudioListener.volume = 0f;
            RaceLaunch.Clear();
            // A solo race reads its record and ghost in Start: stores of the tests' own, never the player's. (Trace_SummitDropVsGhost
            // reads the player's ghost file on purpose, straight from disk.)
            RaceAssembler.DefaultRecords = new BestRecords("ChainRush.Test.BotBenchRace.");
            if (Directory.Exists(RaceGhostFolder)) Directory.Delete(RaceGhostFolder, true);
            RaceAssembler.DefaultGhosts = new GhostFiles(RaceGhostFolder);
            var info = new ProcessStartInfo("git", "rev-parse HEAD")
            {
                WorkingDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            };
            using (Process process = Process.Start(info))
            {
                commit = process.StandardOutput.ReadToEnd().Trim();
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0 || commit.Length != 40) throw new InvalidOperationException("BotBench git rev-parse HEAD failed: " + error);
            }
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            RaceLaunch.Clear();
            Time.timeScale = scale;
            AudioListener.volume = volume;
            RaceAssembler.DefaultRecords = null;
            RaceAssembler.DefaultGhosts = null;
            if (Directory.Exists(RaceGhostFolder)) Directory.Delete(RaceGhostFolder, true);
            yield return null;
            TestLogs.AssertNoUnexpected();
        }

        // Select the generated case name (e.g. Solo_FiveTracks(Normal)) to measure just a changed difficulty.
        [UnityTest, Explicit, Timeout(1800000)]
        public IEnumerator Solo_FiveTracks([Values(BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard)] BotDifficulty difficulty)
        {
            var suiteClock = Stopwatch.StartNew();
            foreach (string track in Tracks)
            {
                var clock = Stopwatch.StartNew();
                RaceWorld world = null;
                yield return RaceBotTests.LoadRace(track, difficulty, false, 0, (w, _) => world = w);
                int falls = 0;
                Action<RaceCue> cue = value => { if (value == RaceCue.Respawn) falls++; };
                world.Game.CuePlayed += cue;
                IInputSource source = RaceBotTests.InputFor(world, difficulty);
                world.Game.SetInputSource(source);
                world.Game.StartRun();
                for (int tick = 0; tick < TickLimit && world.Game.IsRunning; tick++)
                {
                    world.Game.StepTick(source);
                    if (tick % 200 == 0) yield return null;
                }
                world.Game.CuePlayed -= cue;
                int unfinished = world.Game.HasFinished ? 0 : 1;
                double seconds = unfinished == 0 ? world.Game.Tick * (double)Ticks.Seconds : double.NaN;
                Append("Solo", track, difficulty, 0, seconds, 0, falls, unfinished);
                Debug.Log($"BotBench Solo {track} {difficulty}: ticks={world.Game.Tick}, seconds={Number(seconds)}, falls={falls}, unfinished={unfinished}, wallMinutes={clock.Elapsed.TotalMinutes:F6}.");
            }
            Debug.Log($"BotBench Solo suite {difficulty}: 5 tracks, wallMinutes={suiteClock.Elapsed.TotalMinutes:F6}.");
        }

        [UnityTest, Explicit, Timeout(3600000)]
        public IEnumerator Race_FourSeedsTwoTracks([Values(BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard)] BotDifficulty difficulty)
            => RaceFourSeedsTwoTracks(difficulty, true, true);

        // The same races with drafting and catch-up off (RaceField.DraftEnabled, CatchupEnabled), the baseline drafting is
        // compared with.
        [UnityTest, Explicit, Timeout(3600000)]
        public IEnumerator Race_FourSeedsTwoTracks_WithoutDrafts([Values(BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard)] BotDifficulty difficulty)
            => RaceFourSeedsTwoTracks(difficulty, false, false);

        // Drafting on and catch-up off (RaceField.CatchupEnabled), the baseline catch-up is compared with.
        [UnityTest, Explicit, Timeout(3600000)]
        public IEnumerator Race_FourSeedsTwoTracks_WithoutCatchup([Values(BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard)] BotDifficulty difficulty)
            => RaceFourSeedsTwoTracks(difficulty, true, false);

        private IEnumerator RaceFourSeedsTwoTracks(BotDifficulty difficulty, bool drafts, bool catchups)
        {
            // The labels the earlier runs were logged with stay theirs: "RaceDraft" is drafting without catch-up.
            string label = !drafts ? "Race" : catchups ? "RaceCatchup" : "RaceDraft";
            var suiteClock = Stopwatch.StartNew();
            int earlyRehooks = 0;
            foreach (string track in new[] { "SummitDrop", "Stadium" })
            {
                var times = new double[4];
                int allBreaks = 0, allFalls = 0, allUnfinished = 0;
                for (int seed = 1; seed <= 4; seed++)
                {
                    var clock = Stopwatch.StartNew();
                    RaceWorld player = null;
                    RaceField field = null;
                    yield return RaceBotTests.LoadRace(track, difficulty, true, seed, (w, f) => { player = w; field = f; });
                    Assert.That(field.ContactEnabled, Is.True);
                    field.DraftEnabled = drafts;
                    field.CatchupEnabled = catchups;
                    int draftsStarted = 0, leadChanges = 0, leader = -1, longestCharge = 0, chargesLost = 0;
                    var charged = new int[4];
                    Action<RaceCue> draftCue = value => { if (value == RaceCue.Draft) draftsStarted++; };
                    var worlds = new[] { player, field.Opponents[0], field.Opponents[1], field.Opponents[2] };
                    int falls = 0, hooks = 0, boosts = 0;
                    // Pole hooks and gauge boosts of all four (RaceCue.PoleHook, Boost): Easy uses them since Phase C-4.
                    Action<RaceCue> cue = value =>
                    {
                        if (value == RaceCue.Respawn) falls++;
                        else if (value == RaceCue.PoleHook) hooks++;
                        else if (value == RaceCue.Boost) boosts++;
                    };
                    for (int i = 0; i < 4; i++)
                    {
                        IInputSource source = RaceBotTests.InputFor(worlds[i], difficulty);
                        worlds[i].Game.SetInputSource(source);
                        if (source is RaceBot bot) bot.Observe(field, i);
                        worlds[i].Game.CuePlayed += cue;
                        worlds[i].Game.CuePlayed += draftCue;
                    }
                    player.Game.StartRun();
                    // A contact-broken bot waits before hooking again (user 2026-11-16, "다시 스윙을 거는 속도는 0.5초로"):
                    // the ticks from each break to that runner's next new hook.
                    var seenBreaks = new int[4];
                    var lastBreak = new[] { -1, -1, -1, -1 };
                    var wasSwinging = new bool[4];
                    int minGap = int.MaxValue;
                    for (int tick = 0; tick < TickLimit && player.Game.IsRunning; tick++)
                    {
                        RaceBotTests.StepField(field);
                        Assert.That(player.Game.Tick, Is.EqualTo(tick + 1), "The field stopped before this benchmark tick.");
                        for (int i = 0; i < 4; i++)
                        {
                            int charge = worlds[i].Game.Racer.DraftChargeTicks;
                            longestCharge = Math.Max(longestCharge, charge);
                            // Half a second or more behind, then out of it without a boost.
                            if (charge == 0 && charged[i] >= 25 && !worlds[i].Player.IsDrafting) chargesLost++;
                            charged[i] = charge;
                            if (field.Place(i) == 1 && leader != i && (leader < 0 || field.Place(leader) > 1)) { if (leader >= 0) leadChanges++; leader = i; }
                            int now = field.ContactSwingBreaks(i);
                            if (now > seenBreaks[i]) { seenBreaks[i] = now; lastBreak[i] = tick + 1; }
                            bool swinging = worlds[i].Game.Racer.SwingTicks > 0;
                            if (swinging && !wasSwinging[i] && lastBreak[i] >= 0)
                            {
                                int gap = tick + 1 - lastBreak[i];
                                minGap = Math.Min(minGap, gap);
                                if (gap < RehookTicks) earlyRehooks++;
                                Debug.Log($"BotBench Race {track} {difficulty} seed={seed}: racer {i} hooked {gap} ticks after a contact break.");
                                lastBreak[i] = -1;
                            }
                            wasSwinging[i] = swinging;
                        }
                        if (tick % 200 == 0) yield return null;
                    }
                    Debug.Log($"BotBench Race {track} {difficulty} seed={seed}: shortest break-to-hook {(minGap == int.MaxValue ? "none" : minGap + " ticks")}.");
                    int breaks = 0;
                    for (int i = 0; i < 4; i++)
                    {
                        breaks += field.ContactSwingBreaks(i);
                        worlds[i].Game.CuePlayed -= cue;
                        worlds[i].Game.CuePlayed -= draftCue;
                    }
                    double front = double.MinValue, back = double.MaxValue;
                    for (int i = 0; i < 4; i++) { front = Math.Max(front, field.Progress(i)); back = Math.Min(back, field.Progress(i)); }
                    Debug.Log($"BotBench Draft {track} {difficulty} seed={seed} on={drafts} catchup={catchups}: drafts={draftsStarted}, leadChanges={leadChanges}, longestCharge={longestCharge}, lost={chargesLost}, spread={Number(front - back)} m.");
                    // MP2's real race ends on the player's finish (D7 a), so the other three are still out by rule and
                    // are not counted. Unfinished is the measured runner (the player's slot) not finishing by TickLimit.
                    int unfinished = player.Game.HasFinished ? 0 : 1;
                    double seconds = player.Game.HasFinished ? player.Game.Tick * (double)Ticks.Seconds : double.NaN;
                    times[seed - 1] = seconds;
                    allBreaks += breaks; allFalls += falls; allUnfinished += unfinished;
                    Append(label, track, difficulty, seed, seconds, breaks, falls, unfinished);
                    Debug.Log($"BotBench Race {track} {difficulty} seed={seed}: ticks={player.Game.Tick}, seconds={Number(seconds)}, breaks={breaks}, falls={falls}, unfinished={unfinished}, hooks={hooks}, boosts={boosts}, wallMinutes={clock.Elapsed.TotalMinutes:F6}.");
                }
                // A missing player finish makes the aggregate explicitly NA, rather than dropping the slow run.
                bool complete = true;
                foreach (double time in times) if (double.IsNaN(time)) complete = false;
                Array.Sort(times);
                double median = complete ? (times[1] + times[2]) * 0.5d : double.NaN;
                double worst = complete ? times[3] : double.NaN;
                Debug.Log($"BotBench Race summary {track} {difficulty}: median={Number(median)}, worst={Number(worst)}, breaks={allBreaks}, falls={allFalls}, unfinished={allUnfinished}.");
            }
            Debug.Log($"BotBench Race suite {difficulty}: 8 races, wallMinutes={suiteClock.Elapsed.TotalMinutes:F6}.");
            Assert.That(earlyRehooks, Is.EqualTo(0), $"A bot hooked again sooner than the {RehookTicks}th tick after a contact break.");
        }

        // Diagnosis, not a gate (user 2026-11-27: "달릴때 속도는 견인에따라 잘 되는데 스윙속도에대해서 추가가 잘 안되었다"): in
        // a four-bot race with catch-up on, how much of the pull a swing without a booster or a draft gets. Per swing: the
        // share on the tick before the hook and the mean share during it (the gap is by S, which runs faster than the ground
        // round a corner's inside), and how far the hook's speed rose toward the throttle swing's speed plus the pull.
        [UnityTest, Explicit, Timeout(1800000)]
        public IEnumerator Trace_CatchupOnSwings([Values("Stadium", "SummitDrop")] string track)
        {
            const BotDifficulty difficulty = BotDifficulty.Normal;
            RaceWorld player = null;
            RaceField field = null;
            yield return RaceBotTests.LoadRace(track, difficulty, true, 1, (w, f) => { player = w; field = f; });
            var worlds = new[] { player, field.Opponents[0], field.Opponents[1], field.Opponents[2] };
            for (int i = 0; i < 4; i++)
            {
                IInputSource source = RaceBotTests.InputFor(worlds[i], difficulty);
                worlds[i].Game.SetInputSource(source);
                if (source is RaceBot bot) bot.Observe(field, i);
            }
            player.Game.StartRun();
            var runShare = new float[4];
            var inSwing = new bool[4];
            var swingTicks = new int[4];
            var swingShareSum = new double[4];
            var swingEntry = new float[4];
            int swings = 0, pulledSwings = 0, swingTickCount = 0, reached = 0, runTicks = 0;
            double entryShareSum = 0d, meanShareSum = 0d, lengthSum = 0d, risePulled = 0d, wantedPulled = 0d, runShareSum = 0d, runGain = 0d;
            for (int tick = 0; tick < TickLimit && player.Game.IsRunning; tick++)
            {
                RaceBotTests.StepField(field);
                for (int i = 0; i < 4; i++)
                {
                    RacerState racer = worlds[i].Game.Racer;
                    RunnerMotor motor = worlds[i].Player;
                    float share = field.CatchupShare(i);
                    bool plain = racer.SlingTicks == 0 && racer.DraftBoostTicks == 0;
                    bool swinging = racer.SwingTicks > 0;
                    if (swinging && plain)
                    {
                        if (!inSwing[i]) { inSwing[i] = true; swingTicks[i] = 0; swingShareSum[i] = 0d; swingEntry[i] = runShare[i]; }
                        swingTicks[i]++;
                        swingShareSum[i] += share;
                        swingTickCount++;
                        float throttle = motor.RunSpeed * 1.2f;
                        float pull = share * motor.RunSpeed;
                        if (pull > 0.5f)
                        {
                            float swung = racer.SwingHookSpeed + pull; // the swing goes its own speed plus the pull (PoleSwing.Step)
                            risePulled += swung - throttle;
                            wantedPulled += pull;
                            if (swung >= throttle + pull - 0.1f) reached++;
                        }
                    }
                    else
                    {
                        if (inSwing[i])
                        {
                            inSwing[i] = false;
                            swings++;
                            lengthSum += swingTicks[i];
                            if (swingEntry[i] > 0.02f)
                            {
                                pulledSwings++;
                                entryShareSum += swingEntry[i];
                                meanShareSum += swingShareSum[i] / swingTicks[i];
                            }
                        }
                        if (!swinging && plain && racer.Grounded && racer.SwingCarrySpeed <= 0f && racer.BoostZoneCarrySpeed <= 0f && share > 0.02f)
                        {
                            runTicks++;
                            runShareSum += share;
                            runGain += motor.ForwardSpeed - motor.RunSpeed;
                        }
                        runShare[i] = share;
                    }
                }
                if (tick % 200 == 0) yield return null;
            }
            Debug.Log($"BotBench CatchupSwing {track} {difficulty}: swings={swings}, meanLength={Number(swings > 0 ? lengthSum / swings : double.NaN)} ticks, "
                + $"pulledSwings={pulledSwings}, entryShare={Number(pulledSwings > 0 ? entryShareSum / pulledSwings : double.NaN)}, "
                + $"duringShare={Number(pulledSwings > 0 ? meanShareSum / pulledSwings : double.NaN)}, swingTicks={swingTickCount}, "
                + $"pulledSwingRise={Number(wantedPulled > 0d ? risePulled / wantedPulled : double.NaN)} of the pull, reachedTicks={reached}, "
                + $"runTicks={runTicks}, runShare={Number(runTicks > 0 ? runShareSum / runTicks : double.NaN)}, runGain={Number(runTicks > 0 ? runGain / runTicks : double.NaN)} m/s.");
        }

        // Diagnosis, not a gate: one SummitDrop Fast solo bot run beside this PC's player ghost. Line the two up by 3D
        // position, not S: before StartRun the centerline's focus sits at S 0 and far ghost points project onto the wrong
        // piece (Centerline.PieceAt, CircuitRace.PrepareTick). DECISIONS 2026-11-15 "MP2 ④".
        [UnityTest, Explicit, Timeout(1800000)]
        public IEnumerator Trace_SummitDropVsGhost([Values(BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard)] BotDifficulty difficulty)
        {
            string ghostPath = Path.Combine(Application.persistentDataPath, "Ghosts", "Circuit_SummitDrop.Fast.ghost");
            Assert.That(File.Exists(ghostPath), Is.True, "BotBench trace needs the player's SummitDrop Fast ghost at " + ghostPath);
            GhostTrace ghost = GhostTrace.Decode(File.ReadAllBytes(ghostPath), GhostFiles.Context("Circuit_SummitDrop", SpeedClass.Fast));
            yield return Trace("SummitDrop", difficulty, ghost, Path.Combine(Path.GetTempPath(), "ChainRush-GhostCompare.tsv"));
        }

        // The same per-tick trace on any track, without a ghost, to see what a preset's swings do there.
        [UnityTest, Explicit, Timeout(1800000)]
        public IEnumerator Trace_Solo([Values("Stadium", "Skyway", "FingerLanes", "PalmCoast", "SummitDrop")] string track,
            [Values(BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard)] BotDifficulty difficulty)
        {
            yield return Trace(track, difficulty, null, Path.Combine(Path.GetTempPath(), $"ChainRush-Trace-{track}-{difficulty}.tsv"));
        }

        private static IEnumerator Trace(string track, BotDifficulty difficulty, GhostTrace ghost, string path)
        {
            RaceWorld world = null;
            yield return RaceBotTests.LoadRace(track, difficulty, false, 0, (w, _) => world = w);
            var source = new LastInputSpy(RaceBotTests.InputFor(world, difficulty));
            world.Game.SetInputSource(source);
            using (var writer = new StreamWriter(path, false))
            {
                writer.WriteLine("kind	tick	x	y	z	s	d	h	speed	heading	grounded	attached	swingTicks	slingTicks	gauge	steer	primary	swingPress	swingHeld	chain	curvature	pole");
                for (int i = 0; ghost != null && i < ghost.Count; i++)
                {
                    GhostTrace.Sample sample = ghost[i];
                    TrackCoord coord = world.Game.Track.Project(sample.Position);
                    float speed = i == 0 ? 0f : Vector3.Distance(new Vector3(sample.Position.x, 0f, sample.Position.z),
                        new Vector3(ghost[i - 1].Position.x, 0f, ghost[i - 1].Position.z)) / Ticks.Seconds;
                    writer.WriteLine(string.Join("	", "ghost", (i + 1).ToString(CultureInfo.InvariantCulture),
                        Number(sample.Position.x), Number(sample.Position.y), Number(sample.Position.z), Number(coord.S),
                        Number(coord.D), Number(coord.H), Number(speed), Number(sample.Heading), "", "", "", "", "", "", "", "", "", "", "", ""));
                }
                world.Game.StartRun();
                for (int tick = 0; tick < TickLimit && world.Game.IsRunning; tick++)
                {
                    world.Game.StepTick(source);
                    TickInput input = source.Last;
                    Vector3 position = world.Player.transform.position;
                    TrackCoord coord = world.Game.Track.Project(position);
                    // Read-only queries; the bot makes the same ones (RaceBot.Consume), and the race sets the focus each tick.
                    float curvature = world.Game.Track.Frame(position).Curvature;
                    bool pole = world.Player.TryFindPole(out _);
                    writer.WriteLine(string.Join("	", "bot", world.Game.Tick.ToString(CultureInfo.InvariantCulture),
                        Number(position.x), Number(position.y), Number(position.z), Number(coord.S),
                        Number(coord.D), Number(coord.H), Number(world.Player.HorizontalSpeed), Number(world.Player.Heading),
                        Flag(world.Player.IsGrounded), Flag(world.Grapple.IsAttached),
                        world.Game.Racer.SwingTicks.ToString(CultureInfo.InvariantCulture), world.Game.Racer.SlingTicks.ToString(CultureInfo.InvariantCulture),
                        Number(world.Player.Gauge), Number(input.Steer), Flag(input.PrimaryPressed), Flag(input.SwingPressed),
                        Flag(input.SwingHeld), Flag(input.ChainActionPressed), Number(curvature), Flag(pole)));
                    if (tick % 200 == 0) yield return null;
                }
            }
            Assert.That(world.Game.HasFinished, Is.True, $"The traced bot did not finish {track}.");
            Debug.Log($"BotBench Trace {track} {difficulty}: botTicks={world.Game.Tick}, ghostTicks={(ghost == null ? 0 : ghost.Count)}, file={path}.");
        }

        // Phase B diagnosis: classify every contact swing break in the 16 Normal/Hard races (draft boost, draft charge,
        // mutual swing, or other no-draft; main road vs shortcut) and check shortcut usage including ShortcutBot solo.
        [UnityTest, Explicit, Timeout(1800000)]
        public IEnumerator Diagnose_RaceBreaksAndShortcuts()
        {
            var difficulties = new[] { BotDifficulty.Normal, BotDifficulty.Hard };
            var tracks = new[] { "SummitDrop", "Stadium" };
            int totalBreaks = 0, totalDraftBoost = 0, totalDraftCharge = 0, totalMutualSwing = 0, totalOther = 0;
            int totalOnShortcut = 0, totalOnMain = 0;
            foreach (BotDifficulty difficulty in difficulties)
            {
                foreach (string track in tracks)
                {
                    int cBreaks = 0, cDraftBoost = 0, cDraftCharge = 0, cMutualSwing = 0, cOther = 0, cShortcut = 0, cMain = 0;
                    int shortcutEntries = 0, shortcutSecondSwings = 0, shortcutExitsWithoutSecond = 0;
                    for (int seed = 1; seed <= 4; seed++)
                    {
                        RaceWorld player = null;
                        RaceField field = null;
                        yield return RaceBotTests.LoadRace(track, difficulty, true, seed, (w, f) => { player = w; field = f; });
                        field.DraftEnabled = true;
                        field.CatchupEnabled = true;
                        var worlds = new[] { player, field.Opponents[0], field.Opponents[1], field.Opponents[2] };
                        for (int i = 0; i < 4; i++)
                        {
                            IInputSource source = RaceBotTests.InputFor(worlds[i], difficulty);
                            worlds[i].Game.SetInputSource(source);
                            if (source is RaceBot bot) bot.Observe(field, i);
                        }
                        player.Game.StartRun();
                        var seenBreaks = new int[4];
                        var prePos = new Vector3[4];
                        var preBranch = new int[4];
                        var preS = new double[4];
                        var preDraftBoost = new int[4];
                        var preDraftCharge = new int[4];
                        var preSwing = new int[4];
                        var inShortcut = new bool[4];
                        var sawSecondSwing = new bool[4];
                        var prevBranch = new[] { -1, -1, -1, -1 };
                        var shortcutBreakBuckets = new System.Collections.Generic.Dictionary<int, int>();
                        var draftBoostBuckets = new System.Collections.Generic.Dictionary<int, int>();
                        for (int tick = 0; tick < TickLimit && player.Game.IsRunning; tick++)
                        {
                            for (int i = 0; i < 4; i++)
                            {
                                prePos[i] = worlds[i].Player.transform.position;
                                worlds[i].Game.Track.Locate(prePos[i], out TrackCoord c, out int b);
                                preS[i] = c.S;
                                preBranch[i] = b;
                                RacerState r = worlds[i].Game.Racer;
                                preDraftBoost[i] = r.DraftBoostTicks;
                                preDraftCharge[i] = r.DraftChargeTicks;
                                preSwing[i] = r.SwingTicks;
                            }
                            RaceBotTests.StepField(field);
                            for (int i = 0; i < 4; i++)
                            {
                                Vector3 postPos = worlds[i].Player.transform.position;
                                int now = field.ContactSwingBreaks(i);
                                if (now > seenBreaks[i])
                                {
                                    int delta = now - seenBreaks[i];
                                    seenBreaks[i] = now;
                                    // Contact resolves after movement (RaceField.cs:218); use post-tick nearest racer as heuristic.
                                    int partner = -1;
                                    float bestDist = float.MaxValue;
                                    for (int j = 0; j < 4; j++)
                                    {
                                        if (j == i) continue;
                                        float dist = Vector3.Distance(postPos, worlds[j].Player.transform.position);
                                        if (dist < bestDist) { bestDist = dist; partner = j; }
                                    }
                                    bool boost = preDraftBoost[i] > 0 || (partner >= 0 && preDraftBoost[partner] > 0);
                                    bool charge = !boost && (preDraftCharge[i] > 0 || (partner >= 0 && preDraftCharge[partner] > 0));
                                    bool mutual = !boost && !charge && partner >= 0 && preSwing[partner] > 0;
                                    cBreaks += delta;
                                    if (boost) cDraftBoost += delta;
                                    else if (charge) cDraftCharge += delta;
                                    else if (mutual) cMutualSwing += delta;
                                    else cOther += delta;
                                    if (preBranch[i] >= 0) cShortcut += delta; else cMain += delta;
                                    int bucket = (int)(Math.Floor(preS[i] / 50d) * 50d);
                                    shortcutBreakBuckets[bucket] = (shortcutBreakBuckets.TryGetValue(bucket, out int cnt) ? cnt : 0) + delta;
                                    if (boost) draftBoostBuckets[bucket] = (draftBoostBuckets.TryGetValue(bucket, out int bcnt) ? bcnt : 0) + delta;
                                }
                                worlds[i].Game.Track.Locate(postPos, out TrackCoord postC, out int postB);
                                if (postB >= 0 && prevBranch[i] < 0)
                                {
                                    shortcutEntries++;
                                    inShortcut[i] = true;
                                    sawSecondSwing[i] = false;
                                }
                                else if (inShortcut[i] && postB >= 0)
                                {
                                    if (worlds[i].Game.Racer.SwingTicks > 0 && preSwing[i] == 0) sawSecondSwing[i] = true;
                                }
                                else if (inShortcut[i] && postB < 0)
                                {
                                    if (worlds[i].Game.Racer.SwingTicks > 0 && preSwing[i] == 0) sawSecondSwing[i] = true;
                                    if (sawSecondSwing[i]) shortcutSecondSwings++;
                                    else shortcutExitsWithoutSecond++;
                                    inShortcut[i] = false;
                                }
                                prevBranch[i] = postB;
                            }
                            if (tick % 200 == 0) yield return null;
                        }
                        Assert.That(player.Game.HasFinished, Is.True, $"Diagnose_RaceBreaksAndShortcuts did not finish {track} {difficulty} seed={seed}.");
                        var buckets = new System.Text.StringBuilder();
                        foreach (var kv in shortcutBreakBuckets) buckets.Append($"s{kv.Key}:{kv.Value} ");
                        var dbBuckets = new System.Text.StringBuilder();
                        foreach (var kv in draftBoostBuckets) dbBuckets.Append($"s{kv.Key}:{kv.Value} ");
                        if (buckets.Length > 0)
                            Debug.Log($"BotDiag Breaks {track} {difficulty} seed={seed}: all=[{buckets.ToString().Trim()}], draftBoost=[{dbBuckets.ToString().Trim()}]");
                    }
                    totalBreaks += cBreaks; totalDraftBoost += cDraftBoost; totalDraftCharge += cDraftCharge;
                    totalMutualSwing += cMutualSwing; totalOther += cOther;
                    totalOnShortcut += cShortcut; totalOnMain += cMain;
                    Debug.Log($"BotDiag BreaksSummary {track} {difficulty}: total={cBreaks}, draftBoost={cDraftBoost}, draftCharge={cDraftCharge}, mutualSwing={cMutualSwing}, otherNoDraft={cOther}, onShortcut={cShortcut}, onMain={cMain}, shortcutEntries={shortcutEntries}, extraSwingStarts={shortcutSecondSwings}, exitsNoExtraSwing={shortcutExitsWithoutSecond}.");
                }
            }
            Debug.Log($"BotDiag BreaksGrandTotal (16 races): total={totalBreaks}, draftBoost={totalDraftBoost}, draftCharge={totalDraftCharge}, mutualSwing={totalMutualSwing}, otherNoDraft={totalOther}, onShortcut={totalOnShortcut}, onMain={totalOnMain}.");

            // ShortcutBot solo check on tracks with shortcuts.
            foreach (string track in new[] { "SummitDrop", "FingerLanes" })
            {
                RaceWorld world = null;
                yield return RaceBotTests.LoadRace(track, BotDifficulty.Normal, false, 0, (w, _) => world = w);
                var sbot = new ShortcutBot(world.Game, world.Player, world.Circuit.Definition);
                world.Game.SetInputSource(sbot);
                world.Game.StartRun();
                for (int tick = 0; tick < TickLimit && world.Game.IsRunning; tick++)
                {
                    world.Game.StepTick(sbot);
                    if (tick % 200 == 0) yield return null;
                }
                Assert.That(world.Game.HasFinished, Is.True, $"ShortcutBot did not finish {track}.");
                Debug.Log($"BotDiag ShortcutBot {track}: finished={world.Game.HasFinished}, ticks={world.Game.Tick}, taken={sbot.Taken}, missed={sbot.Missed}.");
            }
        }

        // Phase C-4 diagnosis: the same 16 races as Race_FourSeedsTwoTracks(Normal|Hard), each contact break sorted by how
        // the broken swing began — the first hook after the same runner's previous break (a rebreak, with the gap from that
        // break to the hook), the first hook after a respawn hold, or any other hook — to tell whether C-3's faster rehook
        // is where its extra breaks come from (DECISIONS 2026-12-08 "Phase C-3", hypothesis).
        [UnityTest, Explicit, Timeout(3600000)]
        public IEnumerator Diagnose_RaceRebreaks()
        {
            const int Other = 0, Rebreak = 1, AfterRespawn = 2;
            foreach (BotDifficulty difficulty in new[] { BotDifficulty.Normal, BotDifficulty.Hard })
            {
                foreach (string track in new[] { "SummitDrop", "Stadium" })
                {
                    var byOrigin = new int[3];
                    // Rehooks after a break by the gap (25-40, 41-76, 77+ ticks), and how many of each were broken again.
                    var rehooks = new int[3];
                    var rebroken = new int[3];
                    int otherPartner = 0, samePartner = 0;
                    for (int seed = 1; seed <= 4; seed++)
                    {
                        RaceWorld player = null;
                        RaceField field = null;
                        yield return RaceBotTests.LoadRace(track, difficulty, true, seed, (w, f) => { player = w; field = f; });
                        Assert.That(field.ContactEnabled, Is.True);
                        field.DraftEnabled = true;
                        field.CatchupEnabled = true;
                        var worlds = new[] { player, field.Opponents[0], field.Opponents[1], field.Opponents[2] };
                        for (int i = 0; i < 4; i++)
                        {
                            IInputSource source = RaceBotTests.InputFor(worlds[i], difficulty);
                            worlds[i].Game.SetInputSource(source);
                            if (source is RaceBot bot) bot.Observe(field, i);
                        }
                        player.Game.StartRun();
                        var seenBreaks = new int[4];
                        var preSwing = new int[4];
                        var lastBreak = new[] { -1, -1, -1, -1 };
                        var lastPartner = new[] { -1, -1, -1, -1 };
                        var respawned = new bool[4];
                        var origin = new int[4];
                        var originGapBucket = new[] { -1, -1, -1, -1 };
                        var originPartner = new[] { -1, -1, -1, -1 };
                        for (int tick = 0; tick < TickLimit && player.Game.IsRunning; tick++)
                        {
                            for (int i = 0; i < 4; i++) preSwing[i] = worlds[i].Game.Racer.SwingTicks;
                            RaceBotTests.StepField(field);
                            Assert.That(player.Game.Tick, Is.EqualTo(tick + 1), "The field stopped before this diagnosis tick.");
                            for (int i = 0; i < 4; i++)
                            {
                                RacerState r = worlds[i].Game.Racer;
                                int now = field.ContactSwingBreaks(i);
                                if (now > seenBreaks[i])
                                {
                                    int delta = now - seenBreaks[i];
                                    seenBreaks[i] = now;
                                    // Contact resolves after movement (RaceField.cs:218): the nearest racer after the tick is the partner.
                                    int partner = -1;
                                    float bestDist = float.MaxValue;
                                    Vector3 pos = worlds[i].Player.transform.position;
                                    for (int j = 0; j < 4; j++)
                                    {
                                        if (j == i) continue;
                                        float dist = Vector3.Distance(pos, worlds[j].Player.transform.position);
                                        if (dist < bestDist) { bestDist = dist; partner = j; }
                                    }
                                    byOrigin[origin[i]] += delta;
                                    if (origin[i] == Rebreak)
                                    {
                                        rebroken[originGapBucket[i]] += delta;
                                        if (partner == originPartner[i]) samePartner += delta; else otherPartner += delta;
                                    }
                                    string kind = origin[i] == Rebreak ? "rebreak" : origin[i] == AfterRespawn ? "afterRespawn" : "other";
                                    Debug.Log($"BotDiag Rebreak {track} {difficulty} seed={seed} tick={tick + 1}: racer {i} broken ({kind}), partner {partner}.");
                                    lastBreak[i] = tick + 1;
                                    lastPartner[i] = partner;
                                    respawned[i] = false;
                                    origin[i] = Other;
                                }
                                if (r.RespawnHoldTicks > 0)
                                {
                                    // A fall after a break: the next hook is the respawn's, not the break's.
                                    respawned[i] = true;
                                    lastBreak[i] = -1;
                                }
                                if (r.SwingTicks > 0 && preSwing[i] == 0)
                                {
                                    origin[i] = Other;
                                    if (respawned[i]) origin[i] = AfterRespawn;
                                    else if (lastBreak[i] >= 0)
                                    {
                                        int gap = tick + 1 - lastBreak[i];
                                        int bucket = gap <= 40 ? 0 : gap <= 76 ? 1 : 2;
                                        rehooks[bucket]++;
                                        origin[i] = Rebreak;
                                        originGapBucket[i] = bucket;
                                        originPartner[i] = lastPartner[i];
                                    }
                                    respawned[i] = false;
                                    lastBreak[i] = -1;
                                }
                            }
                            if (tick % 200 == 0) yield return null;
                        }
                        Assert.That(player.Game.HasFinished, Is.True, $"Diagnose_RaceRebreaks did not finish {track} {difficulty} seed={seed}.");
                    }
                    int total = byOrigin[Other] + byOrigin[Rebreak] + byOrigin[AfterRespawn];
                    Debug.Log($"BotDiag RebreakSummary {track} {difficulty}: breaks={total}, rebreak={byOrigin[Rebreak]} (samePartner={samePartner}, otherPartner={otherPartner}), afterRespawn={byOrigin[AfterRespawn]}, other={byOrigin[Other]}; "
                        + $"rehooks by gap 25-40/41-76/77+ = {rehooks[0]}/{rehooks[1]}/{rehooks[2]}, broken again {rebroken[0]}/{rebroken[1]}/{rebroken[2]}.");
                }
            }
        }

        // Draft pass diagnosis (user 2026-12-08, "계속 부딫히면서 추월이 안되는거같은데"): for each draft boost, the runner in
        // line ahead as it starts, and over the boost and a second after it whether the boosted runner got ahead of it, how
        // many contacts it began, how far it moved out beside it, and how often it came back into its line (out beyond
        // Slipstream.HalfWidth, then within a metre while still behind) — the bot dropping its pass once out of line.
        [UnityTest, Explicit, Timeout(3600000)]
        public IEnumerator Diagnose_DraftPasses()
        {
            int window = Slipstream.BoostTicks + Ticks.FromSeconds(1f);
            foreach (BotDifficulty difficulty in new[] { BotDifficulty.Easy, BotDifficulty.Normal, BotDifficulty.Hard })
            {
                foreach (string track in new[] { "SummitDrop", "Stadium" })
                {
                    int boosts = 0, withAhead = 0, passed = 0, contactEpisodes = 0, contacts = 0, wentWide = 0, cameBack = 0, passedAfterBack = 0;
                    double sideSum = 0d;
                    for (int seed = 1; seed <= 4; seed++)
                    {
                        RaceWorld player = null;
                        RaceField field = null;
                        yield return RaceBotTests.LoadRace(track, difficulty, true, seed, (w, f) => { player = w; field = f; });
                        Assert.That(field.ContactEnabled, Is.True);
                        field.DraftEnabled = true;
                        field.CatchupEnabled = true;
                        var worlds = new[] { player, field.Opponents[0], field.Opponents[1], field.Opponents[2] };
                        for (int i = 0; i < 4; i++)
                        {
                            IInputSource source = RaceBotTests.InputFor(worlds[i], difficulty);
                            worlds[i].Game.SetInputSource(source);
                            if (source is RaceBot bot) bot.Observe(field, i);
                        }
                        player.Game.StartRun();
                        var wasBoosting = new bool[4];
                        var ahead = new[] { -1, -1, -1, -1 };
                        var left = new int[4];
                        var startContacts = new uint[4];
                        var maxSide = new float[4];
                        var wide = new bool[4];
                        var back = new int[4];
                        var done = new bool[4];
                        for (int tick = 0; tick < TickLimit && player.Game.IsRunning; tick++)
                        {
                            RaceBotTests.StepField(field);
                            Assert.That(player.Game.Tick, Is.EqualTo(tick + 1), "The field stopped before this diagnosis tick.");
                            for (int i = 0; i < 4; i++)
                            {
                                Centerline line = worlds[i].Game.Track;
                                line.Locate(worlds[i].Player.transform.position, out TrackCoord own, out int road);
                                bool boosting = worlds[i].Game.Racer.DraftBoostTicks > 0;
                                if (boosting && !wasBoosting[i])
                                {
                                    boosts++;
                                    // The nearest runner ahead in line on the same road, as the draft judged it.
                                    int best = -1;
                                    double bestGap = double.MaxValue;
                                    for (int j = 0; j < 4; j++)
                                    {
                                        if (j == i) continue;
                                        line.Locate(worlds[j].Player.transform.position, out TrackCoord at, out int otherRoad);
                                        if (otherRoad != road) continue;
                                        double gap = field.Progress(j) - field.Progress(i);
                                        if (gap < Slipstream.MinRoadGap || gap > Slipstream.Range * 2d) continue;
                                        if (Mathf.Abs(at.D - own.D) >= Slipstream.HalfWidth) continue;
                                        if (gap < bestGap) { bestGap = gap; best = j; }
                                    }
                                    if (best >= 0 && ahead[i] < 0)
                                    {
                                        withAhead++;
                                        ahead[i] = best;
                                        left[i] = window;
                                        startContacts[i] = field.ContactSequence(i);
                                        maxSide[i] = 0f;
                                        wide[i] = false;
                                        back[i] = 0;
                                        done[i] = false;
                                    }
                                }
                                wasBoosting[i] = boosting;
                                if (ahead[i] < 0) continue;
                                int k = ahead[i];
                                line.Locate(worlds[k].Player.transform.position, out TrackCoord them, out int theirRoad);
                                bool behind = field.Progress(i) < field.Progress(k);
                                if (!behind && !done[i]) { done[i] = true; passed++; if (back[i] > 0) passedAfterBack++; }
                                if (theirRoad == road && !done[i])
                                {
                                    float side = Mathf.Abs(them.D - own.D);
                                    maxSide[i] = Mathf.Max(maxSide[i], side);
                                    if (side >= Slipstream.HalfWidth) wide[i] = true;
                                    else if (wide[i] && side < 1f) { back[i]++; wide[i] = false; }
                                }
                                if (--left[i] > 0) continue;
                                uint began = field.ContactSequence(i) - startContacts[i];
                                contacts += (int)began;
                                if (began > 0) contactEpisodes++;
                                if (maxSide[i] >= Slipstream.HalfWidth) wentWide++;
                                if (back[i] > 0) cameBack++;
                                sideSum += maxSide[i];
                                Debug.Log($"BotDiag DraftPass {track} {difficulty} seed={seed} tick={tick + 1}: racer {i} behind {k}, passed={done[i]}, contacts={began}, maxSide={maxSide[i]:F2} m, cameBack={back[i]}.");
                                ahead[i] = -1;
                            }
                            if (tick % 200 == 0) yield return null;
                        }
                        Assert.That(player.Game.HasFinished, Is.True, $"Diagnose_DraftPasses did not finish {track} {difficulty} seed={seed}.");
                    }
                    Debug.Log($"BotDiag DraftPassSummary {track} {difficulty}: boosts={boosts}, withRunnerAhead={withAhead}, passed={passed}, "
                        + $"episodesWithContact={contactEpisodes}, contacts={contacts}, wentOutBeyond{Slipstream.HalfWidth:F1}m={wentWide}, cameBackIntoLine={cameBack}, "
                        + $"passedAfterComingBack={passedAfterBack}, meanMaxSide={(withAhead > 0 ? sideSum / withAhead : 0d):F2} m.");
                }
            }
        }

        // Phase B diagnosis: trace SummitDrop Hard 4-bot spread on high-spread seeds (seed 2 and seed 4).
        [UnityTest, Explicit, Timeout(1800000)]
        public IEnumerator Diagnose_SummitHardSpread([Values(2, 4)] int seed)
        {
            RaceWorld player = null;
            RaceField field = null;
            yield return RaceBotTests.LoadRace("SummitDrop", BotDifficulty.Hard, true, seed, (w, f) => { player = w; field = f; });
            field.DraftEnabled = true;
            field.CatchupEnabled = true;
            var worlds = new[] { player, field.Opponents[0], field.Opponents[1], field.Opponents[2] };
            for (int i = 0; i < 4; i++)
            {
                IInputSource source = RaceBotTests.InputFor(worlds[i], BotDifficulty.Hard);
                worlds[i].Game.SetInputSource(source);
                if (source is RaceBot bot) bot.Observe(field, i);
            }
            player.Game.StartRun();
            double lastLoggedSpread = 0d;
            var prevBranch = new[] { -1, -1, -1, -1 };
            for (int tick = 0; tick < TickLimit && player.Game.IsRunning; tick++)
            {
                RaceBotTests.StepField(field);
                double front = double.MinValue, back = double.MaxValue;
                bool branchChanged = false;
                var branches = new int[4];
                var sVals = new double[4];
                for (int i = 0; i < 4; i++)
                {
                    double p = field.Progress(i);
                    if (p > front) front = p;
                    if (p < back) back = p;
                    worlds[i].Game.Track.Locate(worlds[i].Player.transform.position, out TrackCoord c, out int b);
                    branches[i] = b;
                    sVals[i] = c.S;
                    if (b != prevBranch[i]) { branchChanged = true; prevBranch[i] = b; }
                }
                double spread = front - back;
                bool bigJump = spread - lastLoggedSpread >= 25d;
                if (bigJump || branchChanged || (tick + 1) % 300 == 0 || !player.Game.IsRunning)
                {
                    if (bigJump) lastLoggedSpread = spread;
                    var sb = new System.Text.StringBuilder();
                    sb.Append($"BotDiag Spread SummitDrop Hard seed={seed} tick={tick + 1} spread={Number(spread)}m{(bigJump ? " [JUMP]" : "")}: ");
                    for (int i = 0; i < 4; i++)
                    {
                        RacerState r = worlds[i].Game.Racer;
                        sb.Append($"R{i}(prog={field.Progress(i):F1},s={sVals[i]:F1},br={branches[i]},spd={worlds[i].Player.HorizontalSpeed:F1},sw={r.SwingTicks},brk={field.ContactSwingBreaks(i)},hc={r.HookCooldownTicks},cu={field.CatchupShare(i):F2},db={r.DraftBoostTicks}) ");
                    }
                    Debug.Log(sb.ToString().Trim());
                }
                if (tick % 200 == 0) yield return null;
            }
            Assert.That(player.Game.HasFinished, Is.True, $"Diagnose_SummitHardSpread did not finish seed={seed}.");
        }

        // Phase B diagnosis: steering anomalies (actualYawRate > TurnLimit, SUMMIT s452/s708, PALM s1775),
        // booster end-tick TurnLimit jump (36.7 -> 59.6 deg/s), Stadium Hard corner entries, PalmCoast Normal pacing.
        [UnityTest, Explicit, Timeout(1800000)]
        public IEnumerator Diagnose_SteeringAndBoosterJump()
        {
            var cases = new[]
            {
                ("SummitDrop", BotDifficulty.Hard),
                ("SummitDrop", BotDifficulty.Normal),
                ("PalmCoast", BotDifficulty.Normal),
                ("Stadium", BotDifficulty.Hard),
            };
            foreach (var (track, difficulty) in cases)
            {
                RaceWorld world = null;
                yield return RaceBotTests.LoadRace(track, difficulty, false, 0, (w, _) => world = w);
                var spy = new LastInputSpy(RaceBotTests.InputFor(world, difficulty));
                world.Game.SetInputSource(spy);
                world.Game.StartRun();
                int excessLogged = 0, excessCount = 0, excessWithBoost = 0, excessNearEdge = 0, excessCarryover = 0, jumpLogged = 0, jumpCount = 0;
                float maxExcessYaw = 0f, maxJump = 0f;
                int prevSwing = 0, cornerEntries = 0, carryDecayTicks = 0, boostZoneTicks = 0, totalSwings = 0, boostedSwings = 0;
                float prevCurv = 0f;
                bool checkPostJump = false;
                int postJumpTick = 0;
                float postJumpPreLimit = 0f, postJumpPostLimit = 0f, postJumpPreYaw = 0f, postJumpSpeed = 0f;
                double postJumpS = 0d;
                for (int tick = 0; tick < TickLimit && world.Game.IsRunning; tick++)
                {
                    RunnerMotor motor = world.Player;
                    RacerState racer = world.Game.Racer;
                    float preHeading = motor.Heading;
                    float preSpeed = motor.HorizontalSpeed;
                    float preTurnLimit = motor.TurnLimit;
                    float preTurnRate = Mathf.Abs(racer.TurnRate);
                    bool preGrounded = motor.IsGrounded;
                    int preSlingTicks = racer.SlingTicks;
                    int preDraftTicks = racer.DraftBoostTicks;
                    int preSwingTicks = racer.SwingTicks;
                    Vector3 prePos = motor.transform.position;
                    world.Game.Track.Locate(prePos, out TrackCoord preCoord, out TrackFrame preFrame, out int preBranch);
                    float halfWidth = preBranch >= 0
                        ? world.Circuit.Definition.Shortcuts[preBranch].HalfWidth
                        : world.Circuit.Definition.HalfWidthAt(preCoord.S);

                    world.Game.StepTick(spy);

                    float actualYawRate = Mathf.Abs(Mathf.DeltaAngle(preHeading, motor.Heading)) / Ticks.Seconds;
                    if (checkPostJump)
                    {
                        if (jumpLogged < 8)
                        {
                            Debug.Log($"BotDiag BoosterJump {track} {difficulty} tick={postJumpTick} s={postJumpS:F1} spd={postJumpSpeed:F2}: preLimit={postJumpPreLimit:F2} -> postLimit={postJumpPostLimit:F2} (jump={postJumpPostLimit - postJumpPreLimit:F2}), preYaw={postJumpPreYaw:F2} -> nextYaw={actualYawRate:F2}, steer={spy.Last.Steer:F3}");
                            jumpLogged++;
                        }
                        checkPostJump = false;
                    }

                    // 1) Excess yaw rate while grounded and not swinging
                    bool groundRun = preGrounded && preSwingTicks == 0 && racer.SwingTicks == 0 && !world.Grapple.IsAttached;
                    bool inProbeWindow = (track == "SummitDrop" && ((preCoord.S >= 440d && preCoord.S <= 465d) || (preCoord.S >= 695d && preCoord.S <= 720d)))
                        || (track == "PalmCoast" && preCoord.S >= 1760d && preCoord.S <= 1790d);
                    if (groundRun && (actualYawRate > preTurnLimit + 0.5f || (inProbeWindow && actualYawRate > 45f)))
                    {
                        if (actualYawRate > preTurnLimit + 0.5f)
                        {
                            excessCount++;
                            if (preSlingTicks > 0 || preDraftTicks > 0) excessWithBoost++;
                            if (Mathf.Abs(preCoord.D) >= halfWidth - 0.6f) excessNearEdge++;
                            if (preTurnRate > preTurnLimit + 0.5f) excessCarryover++;
                            if (actualYawRate > maxExcessYaw) maxExcessYaw = actualYawRate;
                        }
                        if (excessLogged < 15)
                        {
                            Debug.Log($"BotDiag ExcessYaw {track} {difficulty} tick={world.Game.Tick} s={preCoord.S:F1} d={preCoord.D:F2}/{halfWidth:F2} spd={preSpeed:F2} preLimit={preTurnLimit:F2} preRate={preTurnRate:F2} actualYaw={actualYawRate:F2} sling={preSlingTicks} draft={preDraftTicks} steer={spy.Last.Steer:F3} curv={preFrame.Curvature:F4}{(inProbeWindow ? " [WINDOW]" : "")}");
                            excessLogged++;
                        }
                    }

                    // 2) Exact booster end tick
                    if (preSlingTicks == 1 && racer.SlingTicks == 0 && groundRun)
                    {
                        float postLimit = motor.TurnLimit;
                        float jump = postLimit - preTurnLimit;
                        jumpCount++;
                        if (jump > maxJump) maxJump = jump;
                        checkPostJump = true;
                        postJumpTick = world.Game.Tick;
                        postJumpS = preCoord.S;
                        postJumpSpeed = preSpeed;
                        postJumpPreLimit = preTurnLimit;
                        postJumpPostLimit = postLimit;
                        postJumpPreYaw = actualYawRate;
                    }

                    // 3) Stadium Hard corner entry & PalmCoast Normal pacing stats
                    if (racer.SwingTicks > 0 && prevSwing == 0)
                    {
                        totalSwings++;
                        if (racer.SlingTicks > 0) boostedSwings++;
                    }
                    if (racer.SwingCarrySpeed > 0f) carryDecayTicks++;
                    if (racer.BoostZoneCarrySpeed > 0f) boostZoneTicks++;
                    if (track == "Stadium" && difficulty == BotDifficulty.Hard && prevCurv == 0f && preFrame.Curvature != 0f && cornerEntries < 12)
                    {
                        cornerEntries++;
                        Debug.Log($"BotDiag StadiumCorner tick={world.Game.Tick} s={preCoord.S:F1} d={preCoord.D:F2} spd={preSpeed:F2} sling={preSlingTicks} gauge={motor.Gauge:F2} curv={preFrame.Curvature:F4}");
                    }
                    prevCurv = preFrame.Curvature;
                    prevSwing = racer.SwingTicks;
                    if (tick % 200 == 0) yield return null;
                }
                Assert.That(world.Game.HasFinished, Is.True, $"Diagnose_SteeringAndBoosterJump did not finish {track} {difficulty}.");
                Debug.Log($"BotDiag SteeringSummary {track} {difficulty}: ticks={world.Game.Tick} ({Number(world.Game.Tick * (double)Ticks.Seconds)}s), excessCount={excessCount} (withBoost={excessWithBoost}, nearEdge={excessNearEdge}, carryover={excessCarryover}, maxYaw={maxExcessYaw:F2}), boosterJumps={jumpCount} (maxJump={maxJump:F2}), swings={totalSwings} (boosted={boostedSwings}), carryTicks={carryDecayTicks}, boostZoneTicks={boostZoneTicks}.");
            }
        }

        private sealed class LastInputSpy : IInputSource
        {
            private readonly IInputSource inner;
            public TickInput Last { get; private set; }
            public LastInputSpy(IInputSource inner) => this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
            public void Poll() => inner.Poll();
            public void Clear() => inner.Clear();
            public TickInput Consume() => Last = inner.Consume();
        }

        private static string Flag(bool value) => value ? "1" : "0";

        private static string Number(double value) => double.IsNaN(value) ? "NA" : value.ToString("F4", CultureInfo.InvariantCulture);

        private void Append(string kind, string track, BotDifficulty difficulty, int seed, double seconds, int breaks, int falls, int unfinished)
        {
            string path = Path.Combine(Path.GetTempPath(), "ChainRush-BotBench.tsv");
            bool header = !File.Exists(path) || new FileInfo(path).Length == 0;
            using (var writer = new StreamWriter(path, true))
            {
                if (header) writer.WriteLine("timestamp\tcommit\tkind\ttrack\tdifficulty\tseed\tseconds\tbreaks\tfalls\tunfinished");
                writer.WriteLine(string.Join("\t", DateTime.UtcNow.ToString("O"), commit, kind, track, difficulty.ToString(),
                    seed.ToString(CultureInfo.InvariantCulture), Number(seconds), breaks.ToString(CultureInfo.InvariantCulture),
                    falls.ToString(CultureInfo.InvariantCulture), unfinished.ToString(CultureInfo.InvariantCulture)));
            }
        }
    }
}
