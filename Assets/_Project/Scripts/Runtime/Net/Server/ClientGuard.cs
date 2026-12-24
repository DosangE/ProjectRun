using System;

namespace ProtoHarness.Net.Server
{
    // How one client behaves toward the server: how fast its messages come, and what it sent that an honest client would
    // not. The server asks TryTake before it reads a message, tells the guard of every violation, and sends the client away
    // once ShouldDisconnect. A message that cannot be decoded is enough by itself (Malformed). Anything else is a point,
    // and Limit points within WindowSeconds are enough. Every message past the rate is a point of its own: an honest client
    // never has as many under way as Burst allows, even to a server that stood still. The other kinds give one point at most
    // for one clock value, because what piled up comes in a single frame, and that is not the client's doing.
    // The clock is passed in: the caller gives the same value for a whole frame. What is remembered has a fixed size. It
    // writes no log itself; the first violation (the return values), DisconnectReason and Summary are for the caller's.
    public sealed class ClientGuard
    {
        public enum Violation
        {
            // More messages than the rate allows.
            TooFast,
            // An input before the server said go.
            BeforeGo,
            // An input for a tick too far ahead (ServerInputBuffer.Window).
            OutsideWindow,
            UnexpectedReady,
        }

        // Messages a second, and how many may come at once. An honest client sends 50 inputs and 4 time requests a second. The
        // most it can have under way is 143: the ticks it owes after a standstill (RaceClock.MaxOwedTicks, 64), those of a
        // resynchronization (ClientPredictor.MaxLead, 32), the 7 times it sends its last inputs again, and the time requests of
        // the 10 s a server may stand still before the client gives it up (40).
        public const double RefillPerSecond = 100d;
        public const int Burst = 200;
        // This many points within this long is enough to be sent away.
        public const int Limit = 50;
        public const double WindowSeconds = 10d;

        // When the last Limit points were given, in turn: more of them could not change the answer.
        private readonly double[] pointTimes = new double[Limit];
        private readonly long[] seen = new long[4];
        private int points;
        private double lastPointAt;
        private double tokens = Burst;
        private double refilledAt;
        private bool clockStarted;
        private bool anyViolation;

        // Points given so far, and one for a malformed message.
        public int Violations { get; private set; }
        // Why the client has to go, or null while it may stay.
        public string DisconnectReason { get; private set; }
        public bool ShouldDisconnect => DisconnectReason != null;

        // How many violations of a kind there were, also those that gave no point.
        public long Seen(Violation kind) => seen[(int)kind];

        // Whether one more message may be read now. When not, the caller drops it unread and tells Violate (TooFast).
        public bool TryTake(double now)
        {
            if (!clockStarted)
            {
                clockStarted = true;
                refilledAt = now;
            }
            else if (now > refilledAt)
            {
                tokens = Math.Min(Burst, tokens + (now - refilledAt) * RefillPerSecond);
                refilledAt = now;
            }
            if (tokens < 1d) return false;
            tokens -= 1d;
            return true;
        }

        // The points of the last WindowSeconds.
        public int Score(double now)
        {
            int count = 0;
            int kept = Math.Min(points, Limit);
            for (int i = 0; i < kept; i++) if (now - pointTimes[i] < WindowSeconds) count++;
            return count;
        }

        // Counts a violation. Returns whether it is this client's first of any kind.
        public bool Violate(double now, Violation kind)
        {
            seen[(int)kind]++;
            bool first = !anyViolation;
            anyViolation = true;
            if (kind != Violation.TooFast && points > 0 && now == lastPointAt) return first;
            pointTimes[points % Limit] = now;
            lastPointAt = now;
            points++;
            Violations++;
            if (!ShouldDisconnect && Score(now) >= Limit) DisconnectReason = $"{Limit} violations within {WindowSeconds:F0} s, the last {kind}";
            return first;
        }

        // A message that could not be decoded: the client has to go. Returns whether it is this client's first violation.
        public bool Malformed(string problem)
        {
            if (string.IsNullOrEmpty(problem)) throw new ArgumentException("Say what is wrong with the message.", nameof(problem));
            bool first = !anyViolation;
            anyViolation = true;
            Violations++;
            if (!ShouldDisconnect) DisconnectReason = $"malformed message: {problem}";
            return first;
        }

        // What was counted, for the line the caller logs when the client is sent away.
        public string Summary() =>
            $"{Violations} violations; messages too fast {Seen(Violation.TooFast)}, before the go {Seen(Violation.BeforeGo)}, outside the input window {Seen(Violation.OutsideWindow)}, unexpected ready {Seen(Violation.UnexpectedReady)}";
    }
}
