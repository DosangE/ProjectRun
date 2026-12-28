using System;
using System.Collections.Generic;
using ProtoHarness.ChainRush.Bots;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Motion;
using UnityEngine;

namespace ProtoHarness.ChainRush.Race
{
    // A race of several runners, each in a world of its own (RaceWorld; DECISIONS 2026-11-12 "MP1 구조"): the player's
    // game and one isolated copy of the race scene for every opponent. No game steps itself here (SelfStepping off);
    // RaceFieldCore steps all worlds together. This field decides when to step them and publishes their standings.
    // The opponents follow the player's game: they stand on the start line while it is ready or counting down, start
    // on the tick it starts, and are paused while it is paused. Once the player's run has ended nobody is stepped.
    // RaceAssembler adds the field when the opponents' worlds are loaded.
    public sealed class RaceField : MonoBehaviour
    {
        private ChainRushGame game;
        private RaceWorld[] opponents;
        private bool staged;
        private ChainRushGame[] games;
        private IInputSource[] inputs;
        private RaceOrder order;
        private int[] places;
        private int[] finishTicks;
        private bool[] ended;
        private RaceFieldCore core;
        private bool stopped;
        // Match the existing running-order hysteresis (RaceServer); finishers are ranked separately below.
        private const double OrderMarginMetres = 1d;

        // Assembly can configure the field before the worlds are ready. Once initialized the core owns the switches.
        private bool initialContact = true;
        private bool initialDraft = true;
        private bool initialCatchup = true;

        public bool ContactEnabled
        {
            get => core?.ContactEnabled ?? initialContact;
            set
            {
                if (core == null) initialContact = value;
                else core.ContactEnabled = value;
            }
        }

        public bool DraftEnabled
        {
            get => core?.DraftEnabled ?? initialDraft;
            set
            {
                if (core == null) initialDraft = value;
                else core.DraftEnabled = value;
            }
        }

        public bool CatchupEnabled
        {
            get => core?.CatchupEnabled ?? initialCatchup;
            set
            {
                if (core == null) initialCatchup = value;
                else core.CatchupEnabled = value;
            }
        }

        // The opponents' worlds, in the order they are stepped; empty until Initialize.
        public IReadOnlyList<RaceWorld> Opponents => opponents ?? Array.Empty<RaceWorld>();
        public int RacerCount => opponents == null ? 0 : opponents.Length + 1;
        public bool HasResult { get; private set; }
        // A common snapshot captured once immediately before input. No live motor references escape this API.
        public int ObservedRacerCount => core?.ObservedRacerCount ?? 0;
        public Vector3 ObservedPosition(int racer) => core.ObservedPosition(CheckedObservation(racer));
        public Vector3 ObservedVelocity(int racer) => core.ObservedVelocity(CheckedObservation(racer));
        public bool ObservedActive(int racer) => core.ObservedActive(CheckedObservation(racer));
        public int ContactSwingBreaks(int racer) => core.ContactSwingBreaks(Checked(racer));
        // Counts the contacts with other runners that began for this racer: one more on a tick on which the solve moved
        // it or changed its velocity after a tick on which it did not, so a shove counts once however long the runners
        // stay pressed together. At most one a tick. Zero again on a restart. Presentation only, as ContactSwingBreaks.
        public uint ContactSequence(int racer) => core.ContactSequence(Checked(racer));
        // The underlying multi-world simulation core shared with RunnerAnimation contact bindings.
        public RaceFieldCore Core => core;
        // The share of its running speed this racer was pulled along by on the latest tick (Motion.Catchup): 0 for the
        // leader, within Catchup.NoneWithin of it, before the first tick and with CatchupEnabled off.
        public float CatchupShare(int racer) => core.CatchupShare(Checked(racer));
        // A runner's input threw and the field stopped the race (Stop): nobody steps again. The HUD clears what it showed.
        public bool IsStopped => stopped;

        private int CheckedObservation(int racer)
        {
            if (ObservedRacerCount == 0) throw new InvalidOperationException("RaceField: no input snapshot has been captured.");
            return Checked(racer);
        }
        // Raised only after every world has completed this tick and the standings are coherent.
        public event Action StandingsChanged;
        public int Place(int racer) => places[Checked(racer)];
        public int FinishTick(int racer) => finishTicks[Checked(racer)];
        public double Progress(int racer) => core.Progress(Checked(racer));
        public string RunnerName(int racer) => games[Checked(racer)].Player.Profile.DisplayName;
        public IInputSource OpponentInput(int opponent)
        {
            if (inputs == null || opponent < 0 || opponent >= inputs.Length) throw new ArgumentOutOfRangeException(nameof(opponent));
            return inputs[opponent];
        }

        private int Checked(int racer)
        {
            if (racer < 0 || racer >= RacerCount) throw new ArgumentOutOfRangeException(nameof(racer));
            return racer;
        }

        public void Initialize(ChainRushGame playerGame, IReadOnlyList<RaceWorld> opponentWorlds, IReadOnlyList<IInputSource> opponentInputs)
        {
            if (playerGame == null) throw new ArgumentNullException(nameof(playerGame));
            if (opponentWorlds == null) throw new ArgumentNullException(nameof(opponentWorlds));
            if (opponentWorlds.Count == 0) throw new ArgumentException("A field needs at least one opponent's world.", nameof(opponentWorlds));
            if (opponentInputs == null) throw new ArgumentNullException(nameof(opponentInputs));
            if (opponentInputs.Count != opponentWorlds.Count) throw new ArgumentException("Each opponent needs one input source.", nameof(opponentInputs));
            if (playerGame.Circuit == null) throw new ArgumentException("The player's world needs a circuit.", nameof(playerGame));
            // Contact weighs every runner by its profile (RunnerProfile.Weight), on every tick.
            if (playerGame.Player.Profile == null) throw new ArgumentException("The player's runner needs a profile (RunnerMotor.Configure).", nameof(playerGame));
            // The catch-up runs on every tick of the race; a speed class it has no line for would stop the race on its first.
            if (!Catchup.Supports(playerGame.Player.SpeedClassScale))
                throw new ArgumentException($"The player's speed class scale {playerGame.Player.SpeedClassScale} has no catch-up (Catchup.Supports).", nameof(playerGame));
            if (opponents != null) throw new InvalidOperationException("RaceField: the field is already set up.");
            PhysicsScene playerPhysics = playerGame.gameObject.scene.GetPhysicsScene();
            var worlds = new RaceWorld[opponentWorlds.Count];
            for (int i = 0; i < worlds.Length; i++)
            {
                RaceWorld world = opponentWorlds[i];
                if (world == null) throw new ArgumentException($"Opponent world {i} is missing.", nameof(opponentWorlds));
                if (opponentInputs[i] == null || opponentInputs[i] is KeyboardMouseInputSource)
                    throw new ArgumentException($"Opponent {i} needs an input source of its own, never the keyboard.", nameof(opponentInputs));
                if (world.Game == playerGame) throw new ArgumentException($"Opponent world {i} is the player's own world.", nameof(opponentWorlds));
                if (world.Game.Circuit == null) throw new ArgumentException($"Opponent world {i} needs a circuit.", nameof(opponentWorlds));
                if (world.Player.Profile == null) throw new ArgumentException($"Opponent world {i}'s runner needs a profile (RunnerMotor.Configure).", nameof(opponentWorlds));
                if (!Catchup.Supports(world.Player.SpeedClassScale))
                    throw new ArgumentException($"Opponent world {i}'s speed class scale {world.Player.SpeedClassScale} has no catch-up (Catchup.Supports).", nameof(opponentWorlds));
                if (world.PhysicsWorld == playerPhysics)
                    throw new ArgumentException($"Opponent world {i} shares the player's physics scene; load it with RaceWorld.IsolatedLoad.", nameof(opponentWorlds));
                for (int k = 0; k < i; k++)
                    if (worlds[k].Game == world.Game) throw new ArgumentException($"Opponent worlds {k} and {i} are the same world.", nameof(opponentWorlds));
                worlds[i] = world;
            }
            var runners = new ChainRushGame[worlds.Length + 1];
            runners[0] = playerGame;
            for (int i = 0; i < worlds.Length; i++) runners[i + 1] = worlds[i].Game;
            var field = new RaceFieldCore(runners)
            {
                ContactEnabled = initialContact,
                DraftEnabled = initialDraft,
                CatchupEnabled = initialCatchup
            };
            game = playerGame;
            opponents = worlds;
            games = runners;
            core = field;
            inputs = new IInputSource[opponents.Length];
            places = new int[RacerCount];
            finishTicks = new int[RacerCount];
            ended = new bool[RacerCount];
            game.SelfStepping = false;
            for (int i = 0; i < opponents.Length; i++)
            {
                opponents[i].Game.SelfStepping = false;
                // The keyboard starts the player's run only; the field starts the others with it.
                opponents[i].Game.ManualStart = false;
                inputs[i] = opponentInputs[i];
                games[i + 1].SetInputSource(inputs[i]);
                if (inputs[i] is RaceBot bot) bot.Observe(this, i + 1);
            }
            if (game.InputSource is RaceBot playerBot) playerBot.Observe(this, 0);
            Stage();
        }

        private void Start()
        {
            if (opponents != null) return;
            Debug.LogError("RaceField: Initialize was not called; the field has no worlds to run.", this);
            enabled = false;
        }

        private void Update()
        {
            if (opponents == null) return;
            MirrorPause();
            if ((game.IsReady || game.IsCountingDown) && !staged) Stage();
        }

        private void FixedUpdate()
        {
            if (opponents == null || stopped || !game.IsRunning) return;
            MirrorPause();
            if (game.Tick == 0)
            {
                // The player's run starts on this tick (a countdown ran out, or StartRun): every opponent's does too.
                for (int i = 0; i < opponents.Length; i++) opponents[i].Game.StartRun();
                ResetStandings();
                for (int i = 0; i < RacerCount; i++)
                {
                    order.Start(i);
                    order.Advance(i, 0, games[i].Circuit.Laps.Progress);
                }
                staged = false;
            }
            try
            {
                core.StepTick();
            }
            catch (Exception e)
            {
                // The field runs the stages itself, past StepTick's own clean-up: a stage that threw leaves the other runners
                // between stages, and no later tick of this race can be trusted. It stops once, loudly.
                Debug.LogException(e, this);
                Stop($"a runner's tick threw {e.GetType().Name}; the worlds are left mid-tick and the race stops.");
                return;
            }
            int tick = game.Tick;
            for (int i = 0; i < opponents.Length; i++)
            {
                ChainRushGame other = opponents[i].Game;
                // A run that has ended keeps the tick it ended on.
                if (!other.IsRunning || other.Tick == tick) continue;
                Stop($"opponent {i} is at tick {other.Tick} and the player at tick {tick}; the worlds are out of step and the race stops.");
                return;
            }
            CollectStandings();
        }

        // A stopped field steps nobody again, even when its tick is called directly.
        private void Stop(string why)
        {
            Debug.LogError("RaceField: " + why, this);
            stopped = true;
            enabled = false;
        }

        private void ResetStandings()
        {
            order = new RaceOrder(RacerCount, OrderMarginMetres);
            Array.Clear(places, 0, places.Length);
            Array.Clear(finishTicks, 0, finishTicks.Length);
            core.Reset();
            Array.Clear(ended, 0, ended.Length);
            HasResult = false;
            StandingsChanged?.Invoke();
        }

        private void CollectStandings()
        {
            // In particular, the player's finish does not freeze out an opponent finishing on this same tick.
            for (int r = 0; r < RacerCount; r++)
            {
                if (ended[r]) continue;
                ChainRushGame runner = games[r];
                double distance = core.UpdateProgress(r);
                // A failed runner stays at its frozen distance until the player's race ends.
                order.Advance(r, game.Tick, distance);
                if (!runner.HasFinished) continue;
                finishTicks[r] = runner.Tick;
                ended[r] = true;
                order.End(r);
            }
            int finishers = 0;
            for (int r = 0; r < RacerCount; r++) if (finishTicks[r] > 0) finishers++;
            bool result = game.HasFinished || game.HasFailed;
            for (int r = 0; r < RacerCount; r++)
            {
                if (finishTicks[r] > 0)
                {
                    int place = 1;
                    for (int o = 0; o < RacerCount; o++)
                        if (finishTicks[o] > 0 && finishTicks[o] < finishTicks[r]) place++;
                    places[r] = place;
                }
                // While the race runs, the running order's margin keeps runners side by side from swapping places on every
                // tick. The result is final, so those still out go by the distance they reached (D7 (a)): the margin would
                // keep the order of a tick before.
                else places[r] = finishers + (result ? 1 + RunnersFurtherThan(r) : order[r]);
            }
            HasResult = result;
            StandingsChanged?.Invoke();
        }

        // How many runners who have not finished got further than this one; equal distance shares a place.
        private int RunnersFurtherThan(int racer)
        {
            int further = 0;
            for (int o = 0; o < RacerCount; o++)
                if (o != racer && finishTicks[o] == 0 && core.Progress(o) > core.Progress(racer)) further++;
            return further;
        }

        // Puts every opponent on the start line, at rest, as the player's game is before its run.
        private void Stage()
        {
            for (int i = 0; i < opponents.Length; i++) opponents[i].Game.ReturnToStart();
            ResetStandings();
            staged = true;
        }

        // An opponent is paused exactly while the player's game is.
        private void MirrorPause()
        {
            bool paused = game.IsPaused;
            for (int i = 0; i < opponents.Length; i++)
            {
                ChainRushGame other = opponents[i].Game;
                if (paused ? other.IsRunning : other.IsPaused) other.TogglePause();
            }
        }

        private void OnDestroy()
        {
            if (game != null) game.SelfStepping = true;
        }
    }
}
