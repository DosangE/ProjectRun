using System;
using System.Collections.Generic;
using ProtoHarness.Net.Protocol;
using UnityEngine;

namespace ProtoHarness.Net.Client
{
    // Draws another racer smoothly from the server's positions, which arrive late and unevenly. A display clock counts
    // in ticks and runs at the tick rate, but never closer than `delayTicks` to the newest position received and never
    // further behind than `maxLagTicks`; between the two positions around the display tick it interpolates linearly. So a
    // late message makes the racer wait on its last position instead of jumping, and a long silence is caught up in one
    // step. It only draws; it knows nothing about the simulation, and the racer's own run does not use it.
    public sealed class RemoteInterpolator
    {
        private struct Sample
        {
            public int Tick;
            public RemoteState State;
        }

        private readonly List<Sample> samples = new List<Sample>(64);
        private readonly float delayTicks;
        private readonly float maxLagTicks;
        private float displayTick;
        private bool started;

        public RemoteInterpolator(float delayTicks = 4f, float maxLagTicks = 25f)
        {
            if (!(delayTicks >= 0f)) throw new ArgumentOutOfRangeException(nameof(delayTicks), delayTicks, "The delay must be zero or more.");
            if (!(maxLagTicks >= delayTicks)) throw new ArgumentOutOfRangeException(nameof(maxLagTicks), maxLagTicks, "The longest lag cannot be shorter than the delay.");
            this.delayTicks = delayTicks;
            this.maxLagTicks = maxLagTicks;
        }

        public int Count => samples.Count;
        public int NewestTick => samples.Count == 0 ? -1 : samples[samples.Count - 1].Tick;
        public float DisplayTick => displayTick;

        // Takes a position newer than every one before it; false for any other, which is dropped. The channel loses, repeats and
        // reorders them, and drawing a runner back where it was would only make it jump. A tick that never comes leaves a gap,
        // and TryEvaluate draws across it.
        public bool Add(int tick, Vector3 position) =>
            Add(tick, new RemoteState(position, 0f, 0f, 0f, 0f, RemoteState.Flags.None, 0));

        public bool Add(int tick, RemoteState state)
        {
            if (samples.Count > 0 && tick <= NewestTick) return false;
            samples.Add(new Sample { Tick = tick, State = state });
            // Only what the display clock can still reach is kept: one sample before it, for the interpolation.
            int drop = 0;
            while (drop + 1 < samples.Count && samples[drop + 1].Tick <= displayTick - maxLagTicks) drop++;
            if (drop > 0) samples.RemoveRange(0, drop);
            return true;
        }

        // Moves the display clock on by `seconds` of real time at `ticksPerSecond`, within the limits above.
        public void Advance(float seconds, float ticksPerSecond)
        {
            if (samples.Count == 0) return;
            float newest = NewestTick;
            float latest = newest - delayTicks;
            if (!started)
            {
                displayTick = latest;
                started = true;
                return;
            }
            displayTick += seconds * ticksPerSecond;
            if (displayTick > latest) displayTick = latest;
            float oldest = newest - maxLagTicks;
            if (displayTick < oldest) displayTick = oldest;
        }

        // The position at the display tick: before the first sample the first sample, after the last the last.
        public bool TryEvaluate(out Vector3 position) => TryEvaluate(out position, out _);

        // Interpolates position linearly and heading along the shortest arc; other pose inputs come from the sample at or
        // before the display tick. Entering respawn skips interpolation and holds the prior sample until the respawn tick.
        public bool TryEvaluate(out Vector3 position, out RemoteState state)
        {
            position = default;
            state = default;
            if (samples.Count == 0) return false;
            if (displayTick <= samples[0].Tick)
            {
                state = samples[0].State;
                position = state.Position;
                return true;
            }
            for (int i = 1; i < samples.Count; i++)
            {
                if (samples[i].Tick < displayTick) continue;
                Sample a = samples[i - 1];
                Sample b = samples[i];
                bool respawned = (a.State.Status & RemoteState.Flags.Respawning) == 0
                    && (b.State.Status & RemoteState.Flags.Respawning) != 0;
                if (respawned)
                {
                    state = displayTick == b.Tick ? b.State : a.State;
                    position = state.Position;
                    return true;
                }
                float t = (displayTick - a.Tick) / (b.Tick - a.Tick);
                position = Vector3.LerpUnclamped(a.State.Position, b.State.Position, t);
                RemoteState held = displayTick == b.Tick ? b.State : a.State;
                float heading = displayTick == b.Tick
                    ? b.State.Heading
                    : Mathf.Repeat(Mathf.LerpAngle(a.State.Heading, b.State.Heading, t), 360f);
                state = new RemoteState(position, heading, held.ForwardSpeed, held.Steer, held.VerticalSpeed, held.Status, held.Bump);
                return true;
            }
            state = samples[samples.Count - 1].State;
            position = state.Position;
            return true;
        }
    }
}
