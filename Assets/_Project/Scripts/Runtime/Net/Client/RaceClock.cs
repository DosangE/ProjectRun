using System;
using ProtoHarness.ChainRush;

namespace ProtoHarness.Net.Client
{
    // The client's idea of the server's clock, and how many ticks the client is to run now. Each answer to a time request
    // (race.time) is a sample: of the last EstimateSamples the one that was under way shortest says what the server's clock
    // reads and how long a round trip takes. It takes both ways to be equally long; what that gets wrong the input slack puts
    // right. The slack, which the server sends with every state, is how many ticks it could run on without hearing more
    // (ServerInputBuffer.Slack): while its median is off the target the ticks here come a little faster or slower.
    // Ticks are owed by this clock and not by frames, so a frame that took long is made up for, up to MaxOwedTicks.
    // Every time is passed in, in seconds (as in ClientGuard and DelayedSender), so a test can drive it. An ordinary call
    // allocates nothing.
    public sealed class RaceClock
    {
        // The time samples the estimate is chosen from.
        public const int EstimateSamples = 16;
        // The slack values the median is taken of: half a second of states.
        public const int SlackSamples = 25;
        // The ticks of lead kept for messages that take longer than the quickest.
        public const int JitterTicks = 2;
        // The most ticks owed at once; time beyond them is thrown away (DroppedTicks).
        public const int MaxOwedTicks = 64;
        // A median this many ticks off the target is left alone, unless there is no slack at all: then every input comes late.
        public const int SlackTolerance = 1;
        // How much faster or slower the ticks come for each tick the median is off, and at most.
        public const double RatePerTick = 0.02d;
        public const double MaxRateChange = 0.10d;

        private const double TickSeconds = Ticks.Seconds;
        // As in Ticks.FromSeconds: an exact number of ticks must not round up to one more.
        private const double CeilTolerance = 1e-3d;

        private readonly double[] roundTrips = new double[EstimateSamples];
        private readonly double[] offsets = new double[EstimateSamples];
        private int sampleCount;
        private int nextSample;
        private double roundTrip;
        // What the server's clock reads more than the one here.
        private double offset;
        private readonly int[] slacks = new int[SlackSamples];
        private readonly int[] sortedSlacks = new int[SlackSamples];
        private int slackCount;
        private int nextSlack;
        private int slackTarget;
        private bool running;
        private double owed;
        // The time up to which ticks have been counted.
        private double countedTo;

        // Whether there has been a time sample. Without one nothing can be said about the server's clock (ToLocal,
        // FirstTickAt, RoundTripSeconds and ResyncLead throw).
        public bool HasEstimate => sampleCount > 0;

        public double RoundTripSeconds
        {
            get
            {
                RequireEstimate();
                return roundTrip;
            }
        }

        // The input slack to keep, in ticks. 0 until it is set: the server's go says it.
        public int SlackTarget
        {
            get => slackTarget;
            set
            {
                if (value < 1 || value > ClientPredictor.MaxLead) throw new ArgumentOutOfRangeException(nameof(value), value, $"RaceClock: an input slack of 1 to {ClientPredictor.MaxLead} ticks.");
                slackTarget = value;
                UpdateRate();
            }
        }

        // How far ahead of the server's newest state a resynchronization has to go for the inputs after it to arrive with the
        // target slack; ClientPredictor.MaxLead at most.
        public int ResyncLead => (int)Math.Min(WantedLead, ClientPredictor.MaxLead);
        // The connection is too slow for the target: some inputs will come late, and the client will be corrected.
        public bool LeadIsCapped => WantedLead > ClientPredictor.MaxLead;

        // How fast the ticks come (1: one every tick's time).
        public double Rate { get; private set; } = 1d;
        // The ticks owed and not run yet, with the part of the next one.
        public double OwedTicks => owed;
        public bool TickDue => owed >= 1d;
        // The ticks that were owed and will never be run.
        public double DroppedTicks { get; private set; }

        private double WantedLead
        {
            get
            {
                RequireEstimate();
                return Math.Ceiling(roundTrip / TickSeconds - CeilTolerance) + JitterTicks + slackTarget;
            }
        }

        // A time request that left at `sentAt` came back at `receivedAt`, both by the clock here, with the server's clock.
        public void AddSample(double sentAt, double serverTime, double receivedAt)
        {
            RequireFinite(sentAt, nameof(sentAt));
            RequireFinite(serverTime, nameof(serverTime));
            RequireFinite(receivedAt, nameof(receivedAt));
            if (receivedAt < sentAt) throw new ArgumentOutOfRangeException(nameof(receivedAt), receivedAt, $"RaceClock: an answer before its request, which left at {sentAt}.");
            roundTrips[nextSample] = receivedAt - sentAt;
            offsets[nextSample] = serverTime + (receivedAt - sentAt) * 0.5d - receivedAt;
            nextSample = (nextSample + 1) % EstimateSamples;
            if (sampleCount < EstimateSamples) sampleCount++;
            int best = 0;
            for (int i = 1; i < sampleCount; i++) if (roundTrips[i] < roundTrips[best]) best = i;
            roundTrip = roundTrips[best];
            offset = offsets[best];
        }

        // What the clock here reads when the server's reads `serverTime`.
        public double ToLocal(double serverTime)
        {
            RequireEstimate();
            return serverTime - offset;
        }

        // When the client has to start its run, by the clock here, for its first input to arrive with the jitter margin and the
        // target slack to spare at a server that starts at `serverStart`.
        public double FirstTickAt(double serverStart) =>
            ToLocal(serverStart) - (roundTrip * 0.5d + (JitterTicks + slackTarget) * TickSeconds);

        // Ticks are owed from `localStart` on. When that is past, as many as have gone by since are owed at the next Advance.
        public void Start(double localStart)
        {
            RequireFinite(localStart, nameof(localStart));
            running = true;
            DroppedTicks = 0d;
            Rebase(localStart);
        }

        // Counts the ticks owed by `now`. Call it once a frame.
        public void Advance(double now)
        {
            if (!running) throw new InvalidOperationException("RaceClock: call Start before Advance.");
            RequireFinite(now, nameof(now));
            if (now <= countedTo) return;
            owed += (now - countedTo) / TickSeconds * Rate;
            countedTo = now;
            if (owed <= MaxOwedTicks) return;
            DroppedTicks += owed - MaxOwedTicks;
            owed = MaxOwedTicks;
        }

        // The caller runs one of the ticks owed (TickDue).
        public void TakeTick()
        {
            if (!TickDue) throw new InvalidOperationException($"RaceClock: no tick is due ({owed} owed).");
            owed -= 1d;
        }

        // The caller may not run the ticks that are due: it is as far ahead of the server as it may get. They stay owed, for the
        // server's next states will let it go on. But when the server has more inputs waiting than it should, it is the server
        // that lost time, and there is nothing to catch up with: they are dropped.
        public void HoldBack()
        {
            if (slackCount == 0 || MedianSlack <= slackTarget + SlackTolerance) return;
            double whole = Math.Floor(owed);
            owed -= whole;
            DroppedTicks += whole;
        }

        // The input slack that came with a server state.
        public void AddSlack(int ticks)
        {
            if (ticks < 0) throw new ArgumentOutOfRangeException(nameof(ticks), ticks, "RaceClock: a slack is a number of inputs.");
            slacks[nextSlack] = ticks;
            nextSlack = (nextSlack + 1) % SlackSamples;
            if (slackCount < SlackSamples) slackCount++;
            UpdateRate();
        }

        // Discards accumulated slack samples and restores the clock rate to 1x (e.g. once this racer has finished and the
        // server no longer consumes its inputs, so the reported slack stays frozen).
        public void ClearSlack()
        {
            slackCount = 0;
            nextSlack = 0;
            UpdateRate();
        }

        // A resynchronization put the run where it should be at `now`: nothing is owed, and the slack values so far were about
        // the run before it.
        public void Rebase(double now)
        {
            RequireFinite(now, nameof(now));
            owed = 0d;
            countedTo = now;
            ClearSlack();
        }

        // Of the values there are, however few. Only while there is one.
        private double MedianSlack
        {
            get
            {
                int middle = slackCount / 2;
                return slackCount % 2 == 1 ? sortedSlacks[middle] : (sortedSlacks[middle - 1] + sortedSlacks[middle]) * 0.5d;
            }
        }

        private void UpdateRate()
        {
            // An insertion sort: a few values, and nothing is allocated.
            for (int i = 0; i < slackCount; i++)
            {
                int value = slacks[i];
                int at = i;
                while (at > 0 && sortedSlacks[at - 1] > value)
                {
                    sortedSlacks[at] = sortedSlacks[at - 1];
                    at--;
                }
                sortedSlacks[at] = value;
            }
            double error = slackCount == 0 ? 0d : slackTarget - MedianSlack;
            bool fine = Math.Abs(error) <= SlackTolerance && (slackCount == 0 || MedianSlack > 0d);
            Rate = fine ? 1d : 1d + Math.Max(-MaxRateChange, Math.Min(MaxRateChange, error * RatePerTick));
        }

        private void RequireEstimate()
        {
            if (sampleCount == 0) throw new InvalidOperationException("RaceClock: there is no time sample yet (HasEstimate).");
        }

        private static void RequireFinite(double seconds, string name)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds)) throw new ArgumentOutOfRangeException(name, seconds, "RaceClock: a time is a finite number of seconds.");
        }
    }
}
