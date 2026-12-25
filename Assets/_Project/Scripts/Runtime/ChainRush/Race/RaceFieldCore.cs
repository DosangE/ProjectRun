using System;
using System.Collections.Generic;
using ProtoHarness.ChainRush.Motion;
using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.ChainRush.Race
{
    // One tick across isolated worlds in field order. The caller owns starts, pauses, tick checks and standings.
    public sealed class RaceFieldCore
    {
        private readonly ChainRushGame[] games;
        private readonly double[] progress;
        private readonly bool[] stepping;
        private readonly RunnerMotor[] contactMotors;
        private readonly Vector3[] contactPositions;
        private readonly Vector3[] contactVelocities;
        private readonly float[] contactRadii;
        private readonly float[] contactHeights;
        private readonly float[] contactWeights;
        private readonly Vector3[] contactMoves;
        private readonly Vector3[] contactChanges;
        private readonly Vector3[] contactWallNormals;
        private readonly Vector3[] observedPositions, observedVelocities;
        private readonly bool[] observedActive;
        private readonly int[] contactSwingBreaks;
        // Presentation only (RunnerAnimation's bump): never in RacerState, a snapshot or the contact solve.
        private readonly int[] contactRacers;
        private readonly uint[] contactSequences;
        private readonly bool[] touchedThisTick, touchedLastTick;
        private bool observationReady;
        // Who is right behind another runner on this tick (FindDrafts), from the same snapshot the bots read.
        private readonly Slipstream.Spot[] spots;
        private readonly bool[] behind;
        // How far each runner is pulled along on this tick (FindCatchups), as a share of its running speed.
        private readonly float[] catchups;

        public RaceFieldCore(IReadOnlyList<ChainRushGame> games)
        {
            if (games == null) throw new ArgumentNullException(nameof(games));
            if (games.Count == 0) throw new ArgumentException("A field needs at least one racer.", nameof(games));
            // Keep field order stable even if the caller reuses its list.
            this.games = new ChainRushGame[games.Count];
            for (int i = 0; i < RacerCount; i++)
            {
                ChainRushGame runner = games[i];
                if (runner == null) throw new ArgumentException($"Game {i} is missing.", nameof(games));
                if (runner.Circuit == null) throw new ArgumentException($"Game {i} needs a circuit.", nameof(games));
                if (runner.Player == null || runner.Player.Profile == null)
                    throw new ArgumentException($"Runner {i} needs a profile (RunnerMotor.Configure).", nameof(games));
                if (!Catchup.Supports(runner.Player.SpeedClassScale))
                    throw new ArgumentException($"Runner {i}'s speed class scale {runner.Player.SpeedClassScale} has no catch-up (Catchup.Supports).", nameof(games));
                for (int k = 0; k < i; k++)
                    if (this.games[k] == runner) throw new ArgumentException($"Games {k} and {i} are the same game.", nameof(games));
                this.games[i] = runner;
            }
            progress = new double[RacerCount];
            stepping = new bool[RacerCount];
            contactMotors = new RunnerMotor[RacerCount];
            contactPositions = new Vector3[RacerCount];
            contactVelocities = new Vector3[RacerCount];
            contactRadii = new float[RacerCount];
            contactHeights = new float[RacerCount];
            contactWeights = new float[RacerCount];
            contactMoves = new Vector3[RacerCount];
            contactChanges = new Vector3[RacerCount];
            contactWallNormals = new Vector3[RacerCount];
            observedPositions = new Vector3[RacerCount];
            observedVelocities = new Vector3[RacerCount];
            observedActive = new bool[RacerCount];
            spots = new Slipstream.Spot[RacerCount];
            behind = new bool[RacerCount];
            catchups = new float[RacerCount];
            contactSwingBreaks = new int[RacerCount];
            contactRacers = new int[RacerCount];
            contactSequences = new uint[RacerCount];
            touchedThisTick = new bool[RacerCount];
            touchedLastTick = new bool[RacerCount];
        }

        public int RacerCount => games.Length;
        public bool ContactEnabled { get; set; } = true;
        // Off, no runner drafts. With contact and catch-up off too the worlds share nothing.
        public bool DraftEnabled { get; set; } = true;
        // Off, nobody is pulled along by the gap to the leader (Motion.Catchup).
        public bool CatchupEnabled { get; set; } = true;

        internal int ObservedRacerCount => observationReady ? RacerCount : 0;
        internal Vector3 ObservedPosition(int racer) => observedPositions[racer];
        internal Vector3 ObservedVelocity(int racer) => observedVelocities[racer];
        internal bool ObservedActive(int racer) => observedActive[racer];
        internal int ContactSwingBreaks(int racer) => contactSwingBreaks[racer];
        public uint ContactSequence(int racer) => contactSequences[racer];
        internal float CatchupShare(int racer) => catchups[racer];
        internal double Progress(int racer) => progress[racer];

        public void Reset()
        {
            Array.Clear(progress, 0, progress.Length);
            Array.Clear(catchups, 0, catchups.Length);
            Array.Clear(contactSwingBreaks, 0, contactSwingBreaks.Length);
            Array.Clear(contactSequences, 0, contactSequences.Length);
            Array.Clear(touchedThisTick, 0, touchedThisTick.Length);
            Array.Clear(touchedLastTick, 0, touchedLastTick.Length);
            observationReady = false;
        }

        // One racer's contacts so far, as they stood after a tick: presentation only, like the counts it holds. A caller that
        // puts the worlds back to an earlier tick calls Reset, UpdateProgress for each racer, and RestoreContacts with what it
        // kept from that tick, so running the same ticks again counts the same contacts and none twice.
        public readonly struct Contacts
        {
            public readonly uint Sequence;
            public readonly int SwingBreaks;
            public readonly bool Touching;

            public Contacts(uint sequence, int swingBreaks, bool touching)
            {
                Sequence = sequence;
                SwingBreaks = swingBreaks;
                Touching = touching;
            }
        }

        public Contacts CaptureContacts(int racer) => new Contacts(contactSequences[racer], contactSwingBreaks[racer], touchedLastTick[racer]);

        public void RestoreContacts(int racer, in Contacts contacts)
        {
            contactSequences[racer] = contacts.Sequence;
            contactSwingBreaks[racer] = contacts.SwingBreaks;
            touchedLastTick[racer] = contacts.Touching;
        }

        // The caller stops this world. Its distance stays out of the lead until Reset.
        public void Exclude(int racer)
        {
            if (racer < 0 || racer >= RacerCount) throw new ArgumentOutOfRangeException(nameof(racer));
            progress[racer] = double.NegativeInfinity;
        }

        // Commit each distance only after the caller has checked the tick, up to and including the finish tick.
        public double UpdateProgress(int racer)
        {
            if (racer < 0 || racer >= RacerCount) throw new ArgumentOutOfRangeException(nameof(racer));
            if (double.IsNegativeInfinity(progress[racer])) throw new InvalidOperationException("Excluded racer: reset the field first.");
            progress[racer] = games[racer].Circuit.Laps.Progress;
            return progress[racer];
        }

        public void StepTick()
        {
            for (int i = 0; i < RacerCount; i++)
            {
                observedPositions[i] = games[i].Player.transform.position;
                observedVelocities[i] = games[i].Player.Velocity;
                observedActive[i] = CanDraft(i);
            }
            observationReady = true;
            FindDrafts();
            FindCatchups();
            for (int i = 0; i < RacerCount; i++) stepping[i] = games[i].InputTick();
            for (int i = 0; i < RacerCount; i++) if (stepping[i]) games[i].MoveTick(behind[i], catchups[i]);
            if (ContactEnabled) ResolveContact();
            for (int i = 0; i < RacerCount; i++) if (stepping[i]) games[i].JudgeTick();
        }

        // Who is right behind whom as this tick begins, before anyone's input or movement, so the order the runners are
        // stepped in does not matter. Each runner is placed on the road by its own world's track (which looks for it near
        // where it was). A runner that has finished or is blinking out its respawn hold is neither behind nor drafted.
        private void FindDrafts()
        {
            Array.Clear(behind, 0, behind.Length);
            if (!DraftEnabled) return;
            for (int i = 0; i < RacerCount; i++)
            {
                if (!CanDraft(i)) continue;
                Centerline track = games[i].Track;
                Vector3 at = observedPositions[i];
                track.Locate(at, out TrackCoord coord, out TrackFrame frame, out int branch);
                spots[i] = new Slipstream.Spot(at, coord, branch, Vector3.Dot(observedVelocities[i], frame.Forward));
            }
            // All worlds share the same course, so any one supplies the loop flag and lap length.
            ChainRushGame game = games[0];
            double lap = game.Track.IsLoop ? game.Circuit.Definition.LapLength : 0d;
            for (int i = 0; i < RacerCount; i++)
            {
                if (!CanDraft(i)) continue;
                for (int ahead = 0; ahead < RacerCount && !behind[i]; ahead++)
                    behind[i] = ahead != i && CanDraft(ahead) && Slipstream.IsBehind(spots[i], spots[ahead], lap);
            }
        }

        private bool CanDraft(int racer) => games[racer].IsRunning && !games[racer].Player.IsRespawning;

        // How far each runner is pulled along as this tick begins (Motion.Catchup): by its distance behind the furthest
        // anyone had gone after the last tick, finishers included. The standings are the field's own, the same whatever order
        // the runners are stepped in, so the pull is too. On the first tick every distance is zero and nobody is pulled.
        private void FindCatchups()
        {
            Array.Clear(catchups, 0, catchups.Length);
            if (!CatchupEnabled) return;
            double leader = progress[0];
            for (int r = 1; r < RacerCount; r++) leader = Math.Max(leader, progress[r]);
            for (int i = 0; i < RacerCount; i++)
                if (games[i].IsRunning && !double.IsNegativeInfinity(progress[i]))
                    catchups[i] = Catchup.Share(leader - progress[i], games[i].Player.SpeedClassScale);
        }

        // Public for tests. StepTick already resolves contact.
        public void ResolveContact()
        {
            // Pack only running racers, preserving their field index order, into a prefix of the cached arrays. A runner
            // blinking out its respawn hold is a ghost (user 2026-11-17, "그 깜빡이는 동안은 유령이다"): left out, it is
            // neither pushed nor pushes, and keeps no velocity change for the end of its hold (DECISIONS "MP2 남은 것").
            Array.Clear(contactWallNormals, 0, contactWallNormals.Length);
            for (int pass = 0; pass < 3; pass++)
            {
                int count = 0;
                for (int i = 0; i < RacerCount; i++)
                {
                    if (!games[i].IsRunning) continue;
                    RunnerMotor motor = games[i].Player;
                    if (motor.IsRespawning) continue;
                    contactRacers[count] = i;
                    contactMotors[count] = motor;
                    contactPositions[count] = motor.ContactCenter;
                    contactVelocities[count] = motor.Velocity;
                    contactRadii[count] = motor.ContactRadius;
                    contactHeights[count] = motor.ContactHeight;
                    contactWeights[count++] = motor.Profile.Weight; // The constructor refused a runner without a profile.
                }
                RunnerContact.Solve(contactPositions, contactVelocities, contactRadii, contactHeights, contactWeights,
                    RunnerContact.Restitution, contactMoves, contactChanges, count, contactWallNormals);
                for (int i = 0; i < count; i++)
                {
                    int racer = contactRacers[i];
                    if (contactMoves[i] != Vector3.zero || contactChanges[i] != Vector3.zero) touchedThisTick[racer] = true;
                    bool swinging = contactMotors[i].IsSwinging;
                    Vector3 wall = contactMotors[i].ApplyContact(contactMoves[i], contactChanges[i]);
                    if (swinging && !contactMotors[i].IsSwinging) contactSwingBreaks[racer]++;
                    if (wall != Vector3.zero) contactWallNormals[i] = wall;
                }
            }
            for (int r = 0; r < RacerCount; r++)
            {
                if (touchedThisTick[r] && !touchedLastTick[r]) contactSequences[r]++;
                touchedLastTick[r] = touchedThisTick[r];
                touchedThisTick[r] = false;
            }
        }
    }
}
