using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using ProtoHarness.ChainRush.Control;
using UnityEngine;

namespace ProtoHarness.Net
{
    // What goes over the wire. Input (client to server): the controls of the client's newest ticks. State (server to
    // the racer it belongs to): an encoded SimSnapshot (SimSnapshotCodec), which carries its own tick. A checkpoint (tests
    // only) is one of those states sent once more, reliably. End (server to the racer it belongs to): why the run ended and
    // the state its last tick left, an encoded SimSnapshot too, so that a client needs nothing else to end where the server
    // did. Remote (server to the other racer): where a racer was after a tick, for drawing it. Standings (server to every
    // racer, each time they change): every racer's line in the race (RaceStandings) and which of them the message is for.
    // Order (server to every racer, each time it changes): each running racer's place among those running (RaceOrder).
    // Go (server to every racer, once, when every racer has a client): the number of racers; the client counts down and starts.
    // Decoding is strict: a short or long message, an end reason or status this build does not know, or a standings line
    // RaceStandings or an order RaceOrder cannot make, throws. Inputs are the one thing the server takes from clients, so
    // they are refused with a reason instead (TryDecodeInputs): no bytes a client sends make it throw. Inputs delegate flags to TickInputCodec (bit 2 reserved,
    // incompatible with older builds that set the retired attack bit; multiplayer stays frozen until M7).
    public static class RaceWire
    {
        // Why a run ended. The values are the bytes on the wire.
        public enum EndReason : byte
        {
            Failed = 1,
            Finished = 2,
        }

        // The most bytes a state may have. It goes out unreliably, which is one packet: Netcode takes about 1260 bytes there and
        // checks that in debug builds only (CustomMessageManager), so RaceServer checks this at the start of every race. A
        // state is 181 + 4 x laps x (1 + checkpoints) bytes and does not grow during a run.
        public const int MaxStateBytes = 1200;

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

        // Go: the number of racers in the race (1 byte).
        public static byte[] EncodeGo(int racers)
        {
            if (racers < 1 || racers > byte.MaxValue) throw new ArgumentOutOfRangeException(nameof(racers), racers, "RaceWire: 1 to 255 racers.");
            return new[] { (byte)racers };
        }

        public static int DecodeGo(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length != 1) throw new InvalidDataException($"RaceWire: a go is 1 byte, not {bytes.Length}.");
            if (bytes[0] < 1) throw new InvalidDataException("RaceWire: a go for no racers.");
            return bytes[0];
        }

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
