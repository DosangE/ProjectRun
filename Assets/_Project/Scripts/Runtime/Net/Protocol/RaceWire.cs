using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.Net.Client;
using UnityEngine;

namespace ProtoHarness.Net.Protocol
{
    // What goes over the wire. Hello (client to server): the format, password length and password bytes.
    // Input (client to server): the controls of the client's newest ticks. Time (client to server
    // and back): what the client's clock said, and in the answer what the server's says (RaceClock). State (server to
    // the racer it belongs to): how many inputs the server had waiting for that racer (ServerInputBuffer.Slack), and an
    // encoded SimSnapshot (SimSnapshotCodec), which carries its own tick. A checkpoint (tests
    // only) is one of those snapshots sent once more, reliably and by itself. End (server to the racer it belongs to): why the run ended and
    // the state its last tick left, an encoded SimSnapshot too, so that a client needs nothing else to end where the server
    // did. Remote (server to the other racer): where a racer was after a tick, for drawing it. Standings (server to every
    // racer, each time they change): every racer's line in the race (RaceStandings) and which of them the message is for.
    // Order (server to every racer, each time it changes): each running racer's place among those running (RaceOrder).
    // Go (server to every racer, once, when every racer has a client): the number of racers, the input slack the clients are
    // to keep, and when the race starts by the server's clock; the client counts down to that and starts.
    // Decoding is strict: a short or long message, an end reason or status this build does not know, or a standings line
    // RaceStandings or an order RaceOrder cannot make, throws. Hello, inputs and time requests are all the server takes from
    // clients, so they are refused with a reason instead (TryDecodeHello, TryDecodeInputs, TryDecodeTimeRequest): no bytes a client sends
    // make it throw. Inputs delegate flags to TickInputCodec (bit 2 reserved,
    // incompatible with older builds that set the retired attack bit).
    public static class RaceWire
    {
        // Raise this when a message format changes (the fixed bytes tests catch that), or the simulation rules change
        // (a change in the circuit fingerprint is the signal). Netcode compares it before either side sends race messages.
        public const ushort ProtocolVersion = 1;
        private const byte HelloFormat = 1;
        private const int HelloHeaderBytes = 2;
        public const int MaxHelloBytes = HelloHeaderBytes + 32;

        // Both ends configure their hello here. Only null means that no password was given.
        public static byte[] EncodeHello(string password)
        {
            int count = password == null ? 0 : Encoding.UTF8.GetByteCount(password);
            if (password != null && (count == 0 || count > MaxHelloBytes - HelloHeaderBytes))
                throw new ArgumentException("A race password needs 1 to 32 UTF-8 bytes.", nameof(password));
            var bytes = new byte[HelloHeaderBytes + count];
            bytes[0] = HelloFormat;
            bytes[1] = (byte)count;
            if (password != null) Encoding.UTF8.GetBytes(password, 0, password.Length, bytes, HelloHeaderBytes);
            return bytes;
        }

        // The caller keeps the bytes. Compare them as sent: decoding bad UTF-8 could turn it into a real password.
        public static bool TryDecodeHello(byte[] bytes, int length, out string problem)
        {
            if (bytes == null || length < HelloHeaderBytes || length > MaxHelloBytes || length > bytes.Length)
                problem = "invalid hello size";
            else if (bytes[0] != HelloFormat) problem = "unknown hello format";
            else if (length != HelloHeaderBytes + bytes[1]) problem = "wrong hello length";
            else problem = null;
            return problem == null;
        }

        // Why a run ended. The values are the bytes on the wire.
        public enum EndReason : byte
        {
            Failed = 1,
            Finished = 2,
        }

        // The most bytes a state message may have, the slack in front of the snapshot included. It goes out unreliably, which is one packet: Netcode takes about 1260 bytes there and
        // checks that in debug builds only (CustomMessageManager), so RaceServer checks this at the start of every race. A
        // snapshot is 181 + 4 x laps x (1 + checkpoints) bytes and does not grow during a run.
        public const int MaxStateBytes = 1200;
        private const int StateHeaderBytes = 1;

        // A time message, either way. The request is as long as the answer, so that nobody gets more out of the server than
        // it was sent.
        public const int TimeBytes = 16;

        private const int GoBytes = 10;

        // The most ticks one input message carries. The channel is unreliable, so a client sends its newest ticks again with
        // every new one, and a tick is lost only when this many messages in a row are.
        public const int MaxInputs = 8;
        private const int InputHeaderBytes = 5;
        private const int InputBytes = 5;
        public const int MaxInputBytes = InputHeaderBytes + MaxInputs * InputBytes;
        // The flag bit TickInputCodec refuses with an exception (the retired attack button); looked at here before it is asked.
        private const byte ReservedInputFlag = 4;

        // Inputs: the newest tick (4 bytes), how many ticks there are (1 byte, 1 to MaxInputs), then each tick's steer and
        // buttons (5 bytes). The ticks follow one another, the oldest first: inputs[i] is for newestTick - count + 1 + i.
        public static byte[] EncodeInputs(int newestTick, TickInput[] inputs, int count)
        {
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
            if (count < 1 || count > MaxInputs || count > inputs.Length) throw new ArgumentOutOfRangeException(nameof(count), count, $"RaceWire: 1 to {MaxInputs} inputs, of the {inputs.Length} given.");
            if (newestTick < count) throw new ArgumentOutOfRangeException(nameof(newestTick), newestTick, $"RaceWire: ticks count from 1, so {count} inputs cannot end on this one.");
            var bytes = new byte[InputHeaderBytes + count * InputBytes];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, newestTick);
            bytes[4] = (byte)count;
            for (int i = 0; i < count; i++)
            {
                int at = InputHeaderBytes + i * InputBytes;
                BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(at), BitConverter.SingleToInt32Bits(inputs[i].Steer));
                bytes[at + 4] = TickInputCodec.ToFlags(inputs[i]);
            }
            return bytes;
        }

        // Reads the first `length` bytes into `inputs`, which the caller keeps for the next message (at least MaxInputs long),
        // so an ordinary message allocates nothing. No bytes make it throw: when they are not a message EncodeInputs could
        // have made it returns false and says why, and `inputs` holds nothing to use. A tick far in the future is not a fault
        // of the message; ServerInputBuffer.Receive refuses it.
        public static bool TryDecodeInputs(byte[] bytes, int length, TickInput[] inputs, out int newestTick, out int count, out string problem)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (length < 0 || length > bytes.Length) throw new ArgumentOutOfRangeException(nameof(length), length, $"RaceWire: there are {bytes.Length} bytes.");
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
            if (inputs.Length < MaxInputs) throw new ArgumentException($"RaceWire: room for {MaxInputs} inputs is needed, not {inputs.Length}.", nameof(inputs));
            newestTick = 0;
            count = 0;
            if (length < InputHeaderBytes)
            {
                problem = $"{length} bytes are too few for inputs";
                return false;
            }
            int tick = BinaryPrimitives.ReadInt32LittleEndian(bytes);
            int said = bytes[4];
            if (said < 1 || said > MaxInputs)
            {
                problem = $"it says it has {said} inputs, not 1 to {MaxInputs}";
                return false;
            }
            if (length != InputHeaderBytes + said * InputBytes)
            {
                problem = $"{length} bytes are not {said} inputs";
                return false;
            }
            // As long: int.MinValue must not wrap around to a large tick.
            long oldest = (long)tick - said + 1;
            if (oldest < 1)
            {
                problem = $"{said} inputs up to tick {tick} start before tick 1";
                return false;
            }
            for (int i = 0; i < said; i++)
            {
                int at = InputHeaderBytes + i * InputBytes;
                float steer = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at)));
                byte flags = bytes[at + 4];
                if ((flags & ReservedInputFlag) != 0)
                {
                    problem = $"tick {oldest + i} has the unknown input flags 0x{flags:X2}";
                    return false;
                }
                // NaN fails both comparisons.
                if (!(steer >= -1f && steer <= 1f))
                {
                    problem = $"tick {oldest + i} has the steer {steer}, not within [-1, 1]";
                    return false;
                }
                inputs[i] = TickInputCodec.FromFlags(steer, flags);
            }
            newestTick = tick;
            count = said;
            problem = null;
            return true;
        }

        // Time request: the client's clock (8 bytes), then zeros up to the answer's length.
        public static byte[] EncodeTimeRequest(double clientTime)
        {
            if (!IsFinite(clientTime)) throw new ArgumentOutOfRangeException(nameof(clientTime), clientTime, "RaceWire: a clock reads a finite number of seconds.");
            var bytes = new byte[TimeBytes];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, BitConverter.DoubleToInt64Bits(clientTime));
            return bytes;
        }

        // The server's side: the first `length` bytes are a request when there are exactly TimeBytes of them. `echo` is what
        // goes back in the answer, bit for bit; what it means is the client's business, so nothing in it can be wrong. No
        // bytes make it throw: anything else returns false and says why.
        public static bool TryDecodeTimeRequest(byte[] bytes, int length, out long echo, out string problem)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (length < 0 || length > bytes.Length) throw new ArgumentOutOfRangeException(nameof(length), length, $"RaceWire: there are {bytes.Length} bytes.");
            if (length != TimeBytes)
            {
                echo = 0L;
                problem = $"{length} bytes are not a time request of {TimeBytes}";
                return false;
            }
            echo = BinaryPrimitives.ReadInt64LittleEndian(bytes);
            problem = null;
            return true;
        }

        // Time answer: the request's first 8 bytes as they came, then the server's clock (8 bytes).
        public static byte[] EncodeTimeAnswer(long echo, double serverTime)
        {
            if (!IsFinite(serverTime)) throw new ArgumentOutOfRangeException(nameof(serverTime), serverTime, "RaceWire: a clock reads a finite number of seconds.");
            var bytes = new byte[TimeBytes];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, echo);
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(8), BitConverter.DoubleToInt64Bits(serverTime));
            return bytes;
        }

        public static void DecodeTimeAnswer(byte[] bytes, out double clientTime, out double serverTime)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length != TimeBytes) throw new InvalidDataException($"RaceWire: a time answer is {TimeBytes} bytes, not {bytes.Length}.");
            clientTime = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(bytes));
            serverTime = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(8)));
            if (!IsFinite(clientTime) || !IsFinite(serverTime)) throw new InvalidDataException($"RaceWire: a time answer with the clocks {clientTime} and {serverTime}.");
        }

        // State: the slack (1 byte; 255 stands for that many or more), then the encoded snapshot.
        public static byte[] EncodeState(int slack, byte[] snapshot)
        {
            if (slack < 0) throw new ArgumentOutOfRangeException(nameof(slack), slack, "RaceWire: a slack is a number of inputs.");
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            var bytes = new byte[StateHeaderBytes + snapshot.Length];
            bytes[0] = (byte)Math.Min(slack, byte.MaxValue);
            snapshot.CopyTo(bytes, StateHeaderBytes);
            return bytes;
        }

        // Returns the encoded snapshot. It is decoded here too, so that a short or long state throws here and not later.
        public static byte[] DecodeState(byte[] bytes, out int slack)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length < StateHeaderBytes) throw new InvalidDataException("RaceWire: an empty state.");
            slack = bytes[0];
            byte[] snapshot = bytes.AsSpan(StateHeaderBytes).ToArray();
            SimSnapshotCodec.Decode(snapshot);
            return snapshot;
        }

        // End: the reason (1 byte), then the encoded state the run's last tick left (SimSnapshotCodec), which has the tick.
        public static byte[] EncodeEnd(EndReason reason, byte[] endedState)
        {
            if (!IsKnown(reason)) throw new ArgumentOutOfRangeException(nameof(reason), reason, "RaceWire: not an end reason.");
            if (endedState == null) throw new ArgumentNullException(nameof(endedState));
            var bytes = new byte[1 + endedState.Length];
            bytes[0] = (byte)reason;
            endedState.CopyTo(bytes, 1);
            return bytes;
        }

        // Returns the encoded state. It is decoded here too, so that a short or long end throws here and not later.
        public static byte[] DecodeEnd(byte[] bytes, out EndReason reason)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length < 1) throw new InvalidDataException("RaceWire: an empty end.");
            reason = (EndReason)bytes[0];
            if (!IsKnown(reason)) throw new InvalidDataException($"RaceWire: unknown end reason {bytes[0]}.");
            byte[] state = bytes.AsSpan(1).ToArray();
            SimSnapshotCodec.Decode(state);
            return state;
        }

        // Whether this build knows the end reason (ClientPredictor checks with it too).
        internal static bool IsKnown(EndReason reason) => reason == EndReason.Failed || reason == EndReason.Finished;

        public static byte[] EncodeRemote(int tick, Vector3 position)
        {
            using var stream = new MemoryStream(16);
            using var writer = new BinaryWriter(stream);
            writer.Write(tick);
            writer.Write(position.x);
            writer.Write(position.y);
            writer.Write(position.z);
            writer.Flush();
            return stream.ToArray();
        }

        public static Vector3 DecodeRemote(byte[] bytes, out int tick)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            using var stream = new MemoryStream(bytes, false);
            using var reader = new BinaryReader(stream);
            tick = reader.ReadInt32();
            var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            if (stream.Position != stream.Length) throw new InvalidDataException("RaceWire: unread bytes after a remote position.");
            return position;
        }

        // Standings: the racer the message is for, the number of racers, then for each racer its status, end tick, place and
        // whether the place is final (7 bytes).
        public static byte[] EncodeStandings(int you, IReadOnlyList<RaceStandings.Entry> entries)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            if (entries.Count < 1 || entries.Count > byte.MaxValue) throw new ArgumentOutOfRangeException(nameof(entries), entries.Count, "RaceWire: 1 to 255 racers.");
            if (you < 0 || you >= entries.Count) throw new ArgumentOutOfRangeException(nameof(you), you, $"RaceWire: there are {entries.Count} racers.");
            using var stream = new MemoryStream(5 + entries.Count * 7);
            using var writer = new BinaryWriter(stream);
            writer.Write(you);
            writer.Write((byte)entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                RaceStandings.Entry e = entries[i];
                string problem = Problem(e, entries.Count, i);
                if (problem != null) throw new ArgumentException(problem, nameof(entries));
                writer.Write((byte)e.Status);
                writer.Write(e.EndTick);
                writer.Write((byte)e.Place);
                writer.Write(e.Final ? (byte)1 : (byte)0);
            }
            writer.Flush();
            return stream.ToArray();
        }

        public static RaceStandings.Entry[] DecodeStandings(byte[] bytes, out int you)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            using var stream = new MemoryStream(bytes, false);
            using var reader = new BinaryReader(stream);
            you = reader.ReadInt32();
            int count = reader.ReadByte();
            if (count < 1) throw new InvalidDataException("RaceWire: standings with no racers.");
            if (you < 0 || you >= count) throw new InvalidDataException($"RaceWire: standings for racer {you} of {count}.");
            var entries = new RaceStandings.Entry[count];
            for (int i = 0; i < count; i++)
            {
                var status = (RaceStandings.Status)reader.ReadByte();
                int endTick = reader.ReadInt32();
                int place = reader.ReadByte();
                byte final = reader.ReadByte();
                if (final > 1) throw new InvalidDataException($"RaceWire: racer {i}'s final flag is {final}.");
                entries[i] = new RaceStandings.Entry(status, endTick, place, final == 1);
                string problem = Problem(entries[i], count, i);
                if (problem != null) throw new InvalidDataException(problem);
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("RaceWire: unread bytes after the standings.");
            return entries;
        }

        // Order: the tick of their own runs the running racers were compared on (-1 for none), the number of racers, then each
        // racer's place among those running (RaceOrder, 0 = none; 1 byte).
        public static byte[] EncodeOrder(int tick, IReadOnlyList<int> places)
        {
            if (places == null) throw new ArgumentNullException(nameof(places));
            if (places.Count < 1 || places.Count > byte.MaxValue) throw new ArgumentOutOfRangeException(nameof(places), places.Count, "RaceWire: 1 to 255 racers.");
            string problem = OrderProblem(tick, places);
            if (problem != null) throw new ArgumentException(problem, nameof(places));
            using var stream = new MemoryStream(5 + places.Count);
            using var writer = new BinaryWriter(stream);
            writer.Write(tick);
            writer.Write((byte)places.Count);
            for (int i = 0; i < places.Count; i++) writer.Write((byte)places[i]);
            writer.Flush();
            return stream.ToArray();
        }

        public static int[] DecodeOrder(byte[] bytes, out int tick)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            using var stream = new MemoryStream(bytes, false);
            using var reader = new BinaryReader(stream);
            tick = reader.ReadInt32();
            int count = reader.ReadByte();
            if (count < 1) throw new InvalidDataException("RaceWire: an order with no racers.");
            var places = new int[count];
            for (int i = 0; i < count; i++) places[i] = reader.ReadByte();
            if (stream.Position != stream.Length) throw new InvalidDataException("RaceWire: unread bytes after an order.");
            string problem = OrderProblem(tick, places);
            if (problem != null) throw new InvalidDataException(problem);
            return places;
        }

        // Go: the number of racers in the race (1 byte), the input slack to keep in ticks (1 byte, 1 to ClientPredictor.MaxLead),
        // and when the race starts, by the server's clock (8 bytes).
        public static byte[] EncodeGo(int racers, int slackTarget, double startsAt)
        {
            if (racers < 1 || racers > byte.MaxValue) throw new ArgumentOutOfRangeException(nameof(racers), racers, "RaceWire: 1 to 255 racers.");
            if (slackTarget < 1 || slackTarget > ClientPredictor.MaxLead) throw new ArgumentOutOfRangeException(nameof(slackTarget), slackTarget, $"RaceWire: an input slack of 1 to {ClientPredictor.MaxLead} ticks.");
            if (!IsFinite(startsAt)) throw new ArgumentOutOfRangeException(nameof(startsAt), startsAt, "RaceWire: a race starts at a finite time.");
            var bytes = new byte[GoBytes];
            bytes[0] = (byte)racers;
            bytes[1] = (byte)slackTarget;
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(2), BitConverter.DoubleToInt64Bits(startsAt));
            return bytes;
        }

        // Returns the number of racers.
        public static int DecodeGo(byte[] bytes, out int slackTarget, out double startsAt)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length != GoBytes) throw new InvalidDataException($"RaceWire: a go is {GoBytes} bytes, not {bytes.Length}.");
            if (bytes[0] < 1) throw new InvalidDataException("RaceWire: a go for no racers.");
            slackTarget = bytes[1];
            if (slackTarget < 1 || slackTarget > ClientPredictor.MaxLead) throw new InvalidDataException($"RaceWire: a go with an input slack of {slackTarget} ticks, not 1 to {ClientPredictor.MaxLead}.");
            startsAt = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(2)));
            if (!IsFinite(startsAt)) throw new InvalidDataException($"RaceWire: a go for the time {startsAt}.");
            return bytes[0];
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        // What is wrong with an order RaceOrder cannot make, or null: places run 0 to the number of racers, and racers are
        // placed only once they have been compared on a tick.
        private static string OrderProblem(int tick, IReadOnlyList<int> places)
        {
            if (tick < -1) return $"RaceWire: an order compared on tick {tick}.";
            for (int i = 0; i < places.Count; i++)
            {
                if (places[i] < 0 || places[i] > places.Count) return $"RaceWire: racer {i}'s place is {places[i]} of {places.Count}.";
                if (places[i] > 0 && tick < 0) return $"RaceWire: racer {i} has place {places[i]}, but nobody was compared.";
            }
            return null;
        }

        // What is wrong with a line RaceStandings cannot make, or null. A racer still going has no end, no place and nothing
        // final; a fall has an end, no place and is final; a racer that left has no end, no place and is final; a finish has an
        // end and a place among the racers.
        private static string Problem(RaceStandings.Entry e, int count, int racer)
        {
            bool ok;
            switch (e.Status)
            {
                case RaceStandings.Status.Waiting:
                case RaceStandings.Status.Running:
                    ok = e.EndTick == -1 && e.Place == 0 && !e.Final;
                    break;
                case RaceStandings.Status.Failed:
                    ok = e.EndTick >= 1 && e.Place == 0 && e.Final;
                    break;
                case RaceStandings.Status.Left:
                    ok = e.EndTick == -1 && e.Place == 0 && e.Final;
                    break;
                case RaceStandings.Status.Finished:
                    ok = e.EndTick >= 1 && e.Place >= 1 && e.Place <= count;
                    break;
                default:
                    return $"RaceWire: racer {racer} has unknown status {(byte)e.Status}.";
            }
            return ok ? null : $"RaceWire: racer {racer}'s line cannot be (status {e.Status}, end tick {e.EndTick}, place {e.Place}, final {e.Final}).";
        }
    }
}
