using System;
using System.Collections.Generic;

namespace ProtoHarness.Net.Protocol
{
    // Holds messages back before they reach the real sender, to stand in for a slow network (the transport's
    // own debug simulator does nothing in this Netcode version). A message is one item here: its name, whether it is
    // reliable, and its payload, so the three always come out together. Each message waits `delay` plus a seeded random
    // 0..jitter seconds. A reliable one never overtakes an earlier reliable one and is never lost, as on a reliable
    // ordered channel. An unreliable one keeps its own time, so it can overtake and be overtaken, and is lost with the
    // seeded chance `lossRate` (counted in Lost). The clock is passed in, so a test can drive it. It delays and loses at
    // the application level only.
    public sealed class DelayedSender
    {
        private struct Item
        {
            public double Due;
            public long Sequence;
            public string Name;
            public bool Reliable;
            public byte[] Payload;
        }

        // Keeps the losses from following the jitter's random numbers.
        private const int LossSeed = 0x2545F491;

        // A binary heap: the next message to go out is at 0, and the children of i are at 2i + 1 and 2i + 2.
        private readonly List<Item> heap = new List<Item>(64);
        private readonly Action<string, bool, byte[]> sink;
        private readonly double delay;
        private readonly double jitter;
        private readonly double lossRate;
        private readonly Random random;
        private readonly Random lossRandom;
        // When the last reliable message is due; the next one is due no earlier.
        private double lastDue;
        private long sequence;

        // sink: takes each message's name, whether it is reliable, and its payload.
        public DelayedSender(Action<string, bool, byte[]> sink, double delaySeconds, double jitterSeconds, double lossRate, int seed)
        {
            if (delaySeconds < 0d || double.IsNaN(delaySeconds)) throw new ArgumentOutOfRangeException(nameof(delaySeconds), delaySeconds, "Delay must be zero or more.");
            if (jitterSeconds < 0d || double.IsNaN(jitterSeconds)) throw new ArgumentOutOfRangeException(nameof(jitterSeconds), jitterSeconds, "Jitter must be zero or more.");
            if (!(lossRate >= 0d && lossRate <= 1d)) throw new ArgumentOutOfRangeException(nameof(lossRate), lossRate, "The loss rate must be 0 to 1.");
            this.sink = sink ?? throw new ArgumentNullException(nameof(sink));
            delay = delaySeconds;
            jitter = jitterSeconds;
            this.lossRate = lossRate;
            random = new Random(seed);
            lossRandom = new Random(seed ^ LossSeed);
        }

        public int Pending => heap.Count;
        // How many unreliable messages were lost instead of queued.
        public int Lost { get; private set; }

        public void Send(string name, bool reliable, byte[] payload, double now)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("A message needs a name.", nameof(name));
            if (payload == null) throw new ArgumentNullException(nameof(payload));
            // A message that is lost has drawn its jitter too, so the loss rate does not change when the others arrive.
            double due = now + delay + (jitter > 0d ? random.NextDouble() * jitter : 0d);
            if (reliable)
            {
                if (due < lastDue) due = lastDue;
                lastDue = due;
            }
            else if (lossRate > 0d && lossRandom.NextDouble() < lossRate)
            {
                Lost++;
                return;
            }
            Push(new Item { Due = due, Sequence = sequence++, Name = name, Reliable = reliable, Payload = payload });
        }

        // Forgets every message that has not gone out: whoever they were for is gone. They do not count as Lost.
        public void Clear() => heap.Clear();

        // Hands every message that is due by `now` to the sink, in the order they are due; those due at the same time go in
        // the order they were sent. Each is off the queue before the sink is called, so the sink may send more.
        public void Pump(double now)
        {
            while (heap.Count > 0 && heap[0].Due <= now)
            {
                Item next = Pop();
                sink(next.Name, next.Reliable, next.Payload);
            }
        }

        private static bool Before(in Item a, in Item b) => a.Due < b.Due || (a.Due == b.Due && a.Sequence < b.Sequence);

        private void Push(Item item)
        {
            int i = heap.Count;
            heap.Add(item);
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (!Before(item, heap[parent])) break;
                heap[i] = heap[parent];
                i = parent;
            }
            heap[i] = item;
        }

        private Item Pop()
        {
            Item top = heap[0];
            int count = heap.Count - 1;
            Item last = heap[count];
            heap.RemoveAt(count);
            if (count == 0) return top;
            // `last` goes down from the root until neither child is before it.
            int i = 0;
            while (true)
            {
                int child = 2 * i + 1;
                if (child >= count) break;
                if (child + 1 < count && Before(heap[child + 1], heap[child])) child++;
                if (!Before(heap[child], last)) break;
                heap[i] = heap[child];
                i = child;
            }
            heap[i] = last;
            return top;
        }
    }
}
