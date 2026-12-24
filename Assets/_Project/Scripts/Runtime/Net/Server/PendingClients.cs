using System;

namespace ProtoHarness.Net.Server
{
    // Connections wait for a hello, independently of who is racing. Keep them in arrival order so that two answers
    // in one frame compete fairly for the last place. A silent connection never holds up one that answered.
    public sealed class PendingClients
    {
        public const int Capacity = 8;
        public const double TimeoutSeconds = 3d;
        public const double MaxFrameSeconds = 0.5d;

        public enum Result { Waiting, Accepted, WrongPassword, Malformed, TimedOut }

        // Also used for arrivals before the server's next Update, so a message in the connection frame is remembered.
        public struct Entry
        {
            public ulong Id { get; }
            public Result Answer { get; private set; }
            public string Problem { get; private set; }
            private double waited;

            public Entry(ulong id) : this() => Id = id;

            public void Record(Result answer, string problem)
            {
                if (answer == Result.Malformed && string.IsNullOrEmpty(problem))
                    throw new ArgumentException("Say what was wrong before admission.", nameof(problem));
                if (answer != Result.Accepted && answer != Result.WrongPassword && answer != Result.Malformed)
                    throw new ArgumentOutOfRangeException(nameof(answer));
                if (Answer != Result.Waiting) return;
                Answer = answer;
                Problem = problem;
            }

            internal void Advance(double passed)
            {
                if (Answer != Result.Waiting) return;
                waited += passed;
                if (waited >= TimeoutSeconds) Answer = Result.TimedOut;
            }
        }

        private readonly Entry[] entries = new Entry[Capacity];
        public int Count { get; private set; }

        public int IndexOf(ulong id)
        {
            for (int i = 0; i < Count; i++) if (entries[i].Id == id) return i;
            return -1;
        }

        public bool TryAdd(Entry entry)
        {
            if (IndexOf(entry.Id) >= 0) throw new ArgumentException("Already waiting.", nameof(entry));
            if (Count == Capacity) return false;
            entries[Count++] = entry;
            return true;
        }

        public Entry this[int index] => (uint)index < (uint)Count ? entries[index] : throw new ArgumentOutOfRangeException(nameof(index));

        public void Record(int index, Result answer, string problem = null)
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            entries[index].Record(answer, problem);
        }

        // The server may have stood still. A hello already heard takes precedence over the timeout in this frame.
        public void Advance(double passed)
        {
            if (!(passed >= 0d)) throw new ArgumentOutOfRangeException(nameof(passed));
            double heard = Math.Min(passed, MaxFrameSeconds);
            for (int i = 0; i < Count; i++) entries[i].Advance(heard);
        }

        public void RemoveAt(int index)
        {
            if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
            Count--;
            for (int i = index; i < Count; i++) entries[i] = entries[i + 1];
            entries[Count] = default;
        }
    }
}
