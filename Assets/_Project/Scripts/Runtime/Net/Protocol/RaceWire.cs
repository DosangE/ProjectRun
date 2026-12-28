using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ProtoHarness.ChainRush.Control;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Flow.Multi;
using ProtoHarness.Net.Client;
using UnityEngine;

namespace ProtoHarness.Net.Protocol
{
    // What goes over the wire. Hello (client to server): the format, password length and password bytes.
    // Room (server to everyone with a place, before the setup): the waiting room (RaceRoom). Choice (client to server): the
    // runner it wants and whether it is ready.
    // Input (client to server): the controls of the client's newest ticks. Time (client to server
    // and back): what the client's clock said, and in the answer what the server's says (RaceClock). Field (server to
    // every connected racer): how many inputs the server had waiting for that receiver (ServerInputBuffer.Slack), and each
    // racer's status, encoded SimSnapshot (SimSnapshotCodec), used input and up to MaxEarly buffered upcoming inputs.
    // A checkpoint (tests only) is one racer's snapshot sent once more, reliably and by itself. End (server to the racer it
    // belongs to): why the run ended and the state its last tick left, an encoded SimSnapshot too, so that a client needs
    // nothing else to end where the server did. Legacy State/Remote codecs remain for existing unit tests. Standings (server
    // to every racer, each time they change): every racer's line in the race (RaceStandings) and which of them the message is
    // for. Order (server to every racer, each time it changes): each running racer's place among those running (RaceOrder).
    // Setup locks the roster (including whether interaction is on). Ready acknowledges assembly. Go selects the ready racers
    // and gives their start time. Every message except hello, time, room and choice begins with a nonzero little-endian round number.
    // Client requests are decoded into caller-owned storage and refused with a constant reason on malformed input.
    public static class RaceWire
    {
        // Raise this when a message format changes (the fixed bytes tests catch that), or the simulation rules change
        // (a change in the circuit fingerprint is the signal). Netcode compares it before either side sends race messages.
        public const ushort ProtocolVersion = 5;
        public const int ReadyBytes = 4;

        private static void WriteRound(byte[] bytes, uint round)
        {
            if (round == 0) throw new ArgumentOutOfRangeException(nameof(round));
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, round);
        }

        public static uint RoundOf(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length < 4) throw new InvalidDataException("Missing round number.");
            uint round = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            if (round == 0) throw new InvalidDataException("Invalid round number.");
            return round;
        }

        public static byte[] EncodeReady(uint round)
        {
            var bytes = new byte[ReadyBytes];
            WriteRound(bytes, round);
            return bytes;
        }

        public static bool TryDecodeReady(byte[] bytes, int length, out uint round, out string problem)
        {
            round = 0;
            CheckStorage(bytes, length);
            if (length != ReadyBytes) problem = "invalid ready size";
            else if ((round = BinaryPrimitives.ReadUInt32LittleEndian(bytes)) == 0) problem = "invalid round";
            else problem = null;
            return problem == null;
        }

        public static byte[] EncodeCheckpoint(uint round, byte[] snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            var bytes = new byte[4 + snapshot.Length];
            WriteRound(bytes, round);
            snapshot.CopyTo(bytes, 4);
            return bytes;
        }

        public static byte[] DecodeCheckpoint(byte[] bytes, out uint round)
        {
            round = RoundOf(bytes);
            byte[] snapshot = bytes.AsSpan(4).ToArray();
            SimSnapshotCodec.Decode(snapshot);
            return snapshot;
        }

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

        // Seats, you, the taken and the ready seats (a bit for each), the speed class, the seconds left (2 bytes), the
        // track's id and each seat's runner's id (a length byte, then UTF-8).
        private const int RoomHeaderBytes = 7;
        private const ushort NoTimeLimit = ushort.MaxValue;
        public const int MaxRoomBytes = RoomHeaderBytes + (1 + RoundSetup.MaxRacers) * (1 + RaceCatalog.MaxIdBytes);

        public static byte[] EncodeRoom(RaceRoom room)
        {
            if (room == null) throw new ArgumentNullException(nameof(room));
            if (!RoundSetup.Known(room.Speed)) throw new ArgumentException("Unknown speed class.", nameof(room));
            if (room.SecondsLeft >= NoTimeLimit) throw new ArgumentException("That much time does not fit.", nameof(room));
            int taken = 0;
            int ready = 0;
            RoundSetup.CheckId(room.TrackId);
            for (int i = 0; i < room.Count; i++)
            {
                RoundSetup.CheckId(room[i].RunnerId);
                if (room[i].Taken) taken |= 1 << i;
                if (room[i].Ready) ready |= 1 << i;
            }
            using var stream = new MemoryStream(MaxRoomBytes);
            using var writer = new BinaryWriter(stream);
            writer.Write((byte)room.Count);
            writer.Write((byte)room.You);
            writer.Write((byte)taken);
            writer.Write((byte)ready);
            writer.Write((byte)room.Speed);
            writer.Write(room.SecondsLeft < 0 ? NoTimeLimit : (ushort)room.SecondsLeft);
            RoundSetup.WriteId(writer, room.TrackId);
            for (int i = 0; i < room.Count; i++) RoundSetup.WriteId(writer, room[i].RunnerId);
            return stream.ToArray();
        }

        public static RaceRoom DecodeRoom(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length < RoomHeaderBytes || bytes.Length > MaxRoomBytes) throw new InvalidDataException("Invalid room size.");
            int count = bytes[0];
            int you = bytes[1];
            int taken = bytes[2];
            int ready = bytes[3];
            var speed = (SpeedClass)bytes[4];
            if (count < 1 || count > RoundSetup.MaxRacers || you >= count) throw new InvalidDataException("Invalid room seats.");
            if (taken >> count != 0 || (ready & ~taken) != 0 || (taken & (1 << you)) == 0) throw new InvalidDataException("Invalid room masks.");
            if (!RoundSetup.Known(speed)) throw new InvalidDataException("Unknown speed class.");
            ushort seconds = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(5));
            using var stream = new MemoryStream(bytes, false);
            using var reader = new BinaryReader(stream);
            stream.Position = RoomHeaderBytes;
            string track = RoundSetup.ReadId(reader);
            var seats = new RaceRoom.Seat[count];
            for (int i = 0; i < count; i++) seats[i] = new RaceRoom.Seat((taken & (1 << i)) != 0, (ready & (1 << i)) != 0, RoundSetup.ReadId(reader));
            if (stream.Position != stream.Length) throw new InvalidDataException("Invalid room trailer.");
            return new RaceRoom(track, speed, seats, you, seconds == NoTimeLimit ? -1 : seconds);
        }

        // Ready (0 or 1), then the runner's id (a length byte, then UTF-8); an empty one keeps the runner the server gives.
        public const int MaxChoiceBytes = 2 + RaceCatalog.MaxIdBytes;

        public static byte[] EncodeChoice(string runnerId, bool ready)
        {
            if (runnerId == null) throw new ArgumentNullException(nameof(runnerId));
            if (runnerId.Length > 0) RoundSetup.CheckId(runnerId);
            byte[] id = Encoding.UTF8.GetBytes(runnerId);
            var bytes = new byte[2 + id.Length];
            bytes[0] = ready ? (byte)1 : (byte)0;
            bytes[1] = (byte)id.Length;
            id.CopyTo(bytes, 2);
            return bytes;
        }

        public static bool TryDecodeChoice(byte[] bytes, int length, out string runnerId, out bool ready, out string problem)
        {
            runnerId = null;
            ready = false;
            CheckStorage(bytes, length);
            if (length < 2 || length > MaxChoiceBytes) problem = "invalid choice size";
            else if (bytes[0] > 1) problem = "invalid choice flag";
            else if (length != 2 + bytes[1]) problem = "wrong choice length";
            else
            {
                string id = Encoding.UTF8.GetString(bytes, 2, length - 2);
                // What is not UTF-8 decodes to this character, which no id has.
                if (id.IndexOf('\uFFFD') >= 0) problem = "invalid runner id";
                else
                {
                    runnerId = id;
                    ready = bytes[0] == 1;
                    problem = null;
                }
            }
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
        private const int StateHeaderBytes = 5;

        // A time message, either way. The request is as long as the answer, so that nobody gets more out of the server than
        // it was sent.
        public const int TimeBytes = 16;

        private const int GoBytes = 15;

        // The most ticks one input message carries. The channel is unreliable, so a client sends its newest ticks again with
        // every new one, and a tick is lost only when this many messages in a row are.
        public const int MaxInputs = 8;
        private const int InputHeaderBytes = 9;
        private const int InputBytes = 5;
        public const int MaxInputBytes = InputHeaderBytes + MaxInputs * InputBytes;
        // The flag bit TickInputCodec refuses with an exception (the retired attack button); looked at here before it is asked.
        private const byte ReservedInputFlag = 4;

        // Inputs: the newest tick (4 bytes), how many ticks there are (1 byte, 1 to MaxInputs), then each tick's steer and
        // buttons (5 bytes). The ticks follow one another, the oldest first: inputs[i] is for newestTick - count + 1 + i.
        public static byte[] EncodeInputs(uint round, int newestTick, TickInput[] inputs, int count)
        {
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
            if (count < 1 || count > MaxInputs || count > inputs.Length) throw new ArgumentOutOfRangeException(nameof(count), count, $"RaceWire: 1 to {MaxInputs} inputs, of the {inputs.Length} given.");
            if (newestTick < count) throw new ArgumentOutOfRangeException(nameof(newestTick), newestTick, $"RaceWire: ticks count from 1, so {count} inputs cannot end on this one.");
            var bytes = new byte[InputHeaderBytes + count * InputBytes];
            WriteRound(bytes, round);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), newestTick);
            bytes[8] = (byte)count;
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
        public static bool TryDecodeInputs(byte[] bytes, int length, TickInput[] inputs, out uint round, out int newestTick, out int count, out string problem)
        {
            round = 0;
            newestTick = 0;
            count = 0;
            CheckStorage(bytes, length);
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
            if (inputs.Length < MaxInputs) throw new ArgumentException($"RaceWire: room for {MaxInputs} inputs is needed, not {inputs.Length}.", nameof(inputs));
            if (length < InputHeaderBytes)
            {
                problem = "invalid input size";
                return false;
            }
            uint number = BinaryPrimitives.ReadUInt32LittleEndian(bytes);
            if (number == 0)
            {
                problem = "invalid round";
                return false;
            }
            int tick = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4));
            int said = bytes[8];
            if (said < 1 || said > MaxInputs)
            {
                problem = "invalid input count";
                return false;
            }
            if (length != InputHeaderBytes + said * InputBytes)
            {
                problem = "wrong input length";
                return false;
            }
            // As long: int.MinValue must not wrap around to a large tick.
            long oldest = (long)tick - said + 1;
            if (oldest < 1)
            {
                problem = "inputs start before tick 1";
                return false;
            }
            for (int i = 0; i < said; i++)
            {
                int at = InputHeaderBytes + i * InputBytes;
                float steer = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at)));
                byte flags = bytes[at + 4];
                if ((flags & ReservedInputFlag) != 0)
                {
                    problem = "unknown input flags";
                    return false;
                }
                // NaN fails both comparisons.
                if (!(steer >= -1f && steer <= 1f))
                {
                    problem = "invalid steer";
                    return false;
                }
                inputs[i] = TickInputCodec.FromFlags(steer, flags);
            }
            round = number;
            newestTick = tick;
            count = said;
            problem = null;
            return true;
        }

        // The caller's own storage, not what a client sent: getting it wrong is a bug here and throws.
        private static void CheckStorage(byte[] bytes, int length)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (length < 0 || length > bytes.Length) throw new ArgumentOutOfRangeException(nameof(length), length, $"RaceWire: there are {bytes.Length} bytes.");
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
            CheckStorage(bytes, length);
            if (length != TimeBytes)
            {
                echo = 0L;
                problem = "invalid time request size";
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
        public static byte[] EncodeState(uint round, int slack, byte[] snapshot)
        {
            if (slack < 0) throw new ArgumentOutOfRangeException(nameof(slack), slack, "RaceWire: a slack is a number of inputs.");
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            var bytes = new byte[StateHeaderBytes + snapshot.Length];
            WriteRound(bytes, round);
            bytes[4] = (byte)Math.Min(slack, byte.MaxValue);
            snapshot.CopyTo(bytes, StateHeaderBytes);
            return bytes;
        }

        // Returns the encoded snapshot. It is decoded here too, so that a short or long state throws here and not later.
        public static byte[] DecodeState(byte[] bytes, out uint round, out int slack)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length < StateHeaderBytes) throw new InvalidDataException("RaceWire: an empty state.");
            round = RoundOf(bytes);
            slack = bytes[4];
            byte[] snapshot = bytes.AsSpan(StateHeaderBytes).ToArray();
            SimSnapshotCodec.Decode(snapshot);
            return snapshot;
        }

        // End: the reason (1 byte), then the encoded state the run's last tick left (SimSnapshotCodec), which has the tick.
        public static byte[] EncodeEnd(uint round, EndReason reason, byte[] endedState)
        {
            if (!IsKnown(reason)) throw new ArgumentOutOfRangeException(nameof(reason), reason, "RaceWire: not an end reason.");
            if (endedState == null) throw new ArgumentNullException(nameof(endedState));
            var bytes = new byte[StateHeaderBytes + endedState.Length];
            WriteRound(bytes, round);
            bytes[4] = (byte)reason;
            endedState.CopyTo(bytes, StateHeaderBytes);
            return bytes;
        }

        // Returns the encoded state. It is decoded here too, so that a short or long end throws here and not later.
        public static byte[] DecodeEnd(byte[] bytes, out uint round, out EndReason reason)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length < StateHeaderBytes) throw new InvalidDataException("RaceWire: an empty end.");
            round = RoundOf(bytes);
            reason = (EndReason)bytes[4];
            if (!IsKnown(reason)) throw new InvalidDataException($"RaceWire: unknown end reason {bytes[4]}.");
            byte[] state = bytes.AsSpan(StateHeaderBytes).ToArray();
            SimSnapshotCodec.Decode(state);
            return state;
        }

        // Whether this build knows the end reason (ClientPredictor checks with it too).
        internal static bool IsKnown(EndReason reason) => reason == EndReason.Failed || reason == EndReason.Finished;

        // How a racer stands in a field message. The values are the bytes on the wire.
        public enum FieldStatus : byte
        {
            Running = 0,
            Failed = 1,
            Finished = 2,
            // Not in the race: it was not started, or its client left. It takes no part from this tick on.
            Left = 3,
        }

        // One racer in a field message, kept by the caller and filled again with every message.
        public sealed class FieldRacer
        {
            public FieldStatus Status { get; set; }
            // Running only: the input its tick ran on, and the `Known` inputs already with the server for the ticks after it.
            public TickInput Used { get; set; }
            public int Known { get; set; }
            public TickInput[] Early { get; } = new TickInput[MaxEarly];
            // Its encoded state after the message's tick, or the one its run ended in (SimSnapshotCodec); nothing once it Left.
            // Decoding writes into this array, whose length says how many bytes a state has: the same all race long.
            public byte[] State { get; set; }
        }

        // The most inputs a field message gives away before their tick, for each racer. A client keeps about three with the
        // server (RaceClock), and what it is not told it has to guess; without a limit the message could outgrow a packet.
        public const int MaxEarly = 6;
        private const int FieldHeaderBytes = 9;

        // The most bytes a field message can have. It goes out unreliably, so it has to fit in MaxStateBytes: the server checks
        // that at the start of a race, not here.
        public static int MaxFieldBytes(int racers, int snapshotBytes) =>
            FieldHeaderBytes + racers * (1 + InputBytes + snapshotBytes + 1 + MaxEarly * InputBytes);

        // Field: the tick (4 bytes), the receiver's slack (1 byte, as in a state), then each racer in field order: its status
        // (1 byte) and, unless it left, for a running one the input its tick ran on (5 bytes), its state, and for a running one
        // the number of early inputs (1 byte) and those (5 bytes each).
        public static byte[] EncodeField(uint round, int tick, int slack, FieldRacer[] racers)
        {
            if (racers == null) throw new ArgumentNullException(nameof(racers));
            if (racers.Length < 1 || racers.Length > RoundSetup.MaxRacers) throw new ArgumentException($"RaceWire: a field of {racers.Length} racers.", nameof(racers));
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick), tick, "RaceWire: a field's tick is 0 or more.");
            int length = FieldHeaderBytes;
            foreach (FieldRacer racer in racers)
            {
                if (racer.Status > FieldStatus.Left) throw new ArgumentException($"RaceWire: unknown status {racer.Status}.", nameof(racers));
                length++;
                if (racer.Status == FieldStatus.Left) continue;
                if (racer.State == null) throw new ArgumentException("RaceWire: a racer in the race has a state.", nameof(racers));
                length += racer.State.Length;
                // What DecodeField refuses is this end's mistake: better here than as a fault at every client.
                int stateTick = SimSnapshotCodec.TickOf(racer.State);
                if (racer.Status == FieldStatus.Running ? stateTick != tick : stateTick < 1 || stateTick > tick)
                    throw new ArgumentException($"RaceWire: a {racer.Status} state for tick {stateTick} in the field of tick {tick}.", nameof(racers));
                if (racer.Status != FieldStatus.Running) continue;
                if (racer.Known < 0 || racer.Known > MaxEarly) throw new ArgumentException($"RaceWire: {racer.Known} early inputs, 0 to {MaxEarly} fit.", nameof(racers));
                length += InputBytes + 1 + racer.Known * InputBytes;
            }
            var bytes = new byte[length];
            WriteRound(bytes, round);
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), tick);
            WriteFieldSlack(bytes, slack);
            int at = FieldHeaderBytes;
            foreach (FieldRacer racer in racers)
            {
                bytes[at++] = (byte)racer.Status;
                if (racer.Status == FieldStatus.Left) continue;
                bool running = racer.Status == FieldStatus.Running;
                if (running) WriteInput(bytes, ref at, racer.Used);
                racer.State.CopyTo(bytes, at);
                at += racer.State.Length;
                if (!running) continue;
                bytes[at++] = (byte)racer.Known;
                for (int k = 0; k < racer.Known; k++) WriteInput(bytes, ref at, racer.Early[k]);
            }
            return bytes;
        }

        // The slack is all that differs between the receivers of one tick's field: the rest is encoded once and copied.
        public static void WriteFieldSlack(byte[] field, int slack)
        {
            if (field == null) throw new ArgumentNullException(nameof(field));
            if (slack < 0) throw new ArgumentOutOfRangeException(nameof(slack), slack, "RaceWire: a slack is a number of inputs.");
            field[8] = (byte)Math.Min(slack, byte.MaxValue);
        }

        // The tick and the slack of a field message, without reading the racers.
        public static int FieldTickOf(byte[] bytes, out int slack)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length < FieldHeaderBytes) throw new InvalidDataException("RaceWire: a field without its header.");
            int tick = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4));
            if (tick < 0) throw new InvalidDataException($"RaceWire: a field for tick {tick}.");
            slack = bytes[8];
            return tick;
        }

        // Fills `racers`, which the caller keeps: as many as the race has, each with a State of the length a state has in it.
        // Anything EncodeField could not have made for them throws InvalidDataException, and `racers` then holds nothing to
        // use. What is inside a state is SimSnapshotCodec's to check.
        public static void DecodeField(byte[] bytes, FieldRacer[] racers, out uint round, out int tick, out int slack)
        {
            if (racers == null) throw new ArgumentNullException(nameof(racers));
            tick = FieldTickOf(bytes, out slack);
            round = RoundOf(bytes);
            int at = FieldHeaderBytes;
            foreach (FieldRacer racer in racers)
            {
                Need(bytes, at, 1);
                byte status = bytes[at++];
                if (status > (byte)FieldStatus.Left) throw new InvalidDataException($"RaceWire: unknown status {status} in a field.");
                racer.Status = (FieldStatus)status;
                racer.Used = default;
                racer.Known = 0;
                if (racer.Status == FieldStatus.Left) continue;
                bool running = racer.Status == FieldStatus.Running;
                if (running) racer.Used = ReadInput(bytes, ref at);
                Need(bytes, at, racer.State.Length);
                Buffer.BlockCopy(bytes, at, racer.State, 0, racer.State.Length);
                at += racer.State.Length;
                int stateTick = SimSnapshotCodec.TickOf(racer.State);
                if (running ? stateTick != tick : stateTick < 1 || stateTick > tick)
                    throw new InvalidDataException($"RaceWire: a {racer.Status} state for tick {stateTick} in the field of tick {tick}.");
                if (!running) continue;
                Need(bytes, at, 1);
                int known = bytes[at++];
                if (known > MaxEarly) throw new InvalidDataException($"RaceWire: {known} early inputs in a field.");
                for (int k = 0; k < known; k++) racer.Early[k] = ReadInput(bytes, ref at);
                racer.Known = known;
            }
            if (at != bytes.Length) throw new InvalidDataException($"RaceWire: {bytes.Length - at} bytes after a field.");
        }

        private static void Need(byte[] bytes, int at, int count)
        {
            if (bytes.Length - at < count) throw new InvalidDataException("RaceWire: a field that ends too soon.");
        }

        private static void WriteInput(byte[] bytes, ref int at, in TickInput input)
        {
            WriteFloat(bytes, at, input.Steer);
            bytes[at + 4] = TickInputCodec.ToFlags(input);
            at += InputBytes;
        }

        private static TickInput ReadInput(byte[] bytes, ref int at)
        {
            Need(bytes, at, InputBytes);
            float steer = ReadFloat(bytes, at);
            // NaN fails both comparisons.
            if (!(steer >= -1f && steer <= 1f)) throw new InvalidDataException($"RaceWire: a steer of {steer} in a field.");
            byte flags = bytes[at + 4];
            at += InputBytes;
            return TickInputCodec.FromFlags(steer, flags);
        }

        private const int RemoteBytes = 28;
        private const double HeadingUnits = 65536d / 360d;
        private const float SpeedStep = 0.25f;
        // Signed byte, -64 to +63.5 m/s. Steering uses -127..127 for -1..1.
        private const float VerticalStep = 0.5f;
        private const byte UnknownFlags = 0xc0;

        private static bool FinitePosition(Vector3 p) => IsFinite(p.x) && IsFinite(p.y) && IsFinite(p.z);

        private static void WriteFloat(byte[] bytes, int offset, float value) =>
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(offset), BitConverter.SingleToInt32Bits(value));

        private static float ReadFloat(byte[] bytes, int offset) =>
            BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(offset)));

        public static byte[] EncodeRemote(uint round, int racer, int tick, RemoteState state)
        {
            if (racer < 0 || racer >= RoundSetup.MaxRacers) throw new ArgumentOutOfRangeException(nameof(racer));
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
            if (!FinitePosition(state.Position) || !IsFinite(state.Heading) || !IsFinite(state.ForwardSpeed)
                || !IsFinite(state.Steer) || !IsFinite(state.VerticalSpeed) || ((byte)state.Status & UnknownFlags) != 0)
                throw new ArgumentException("Invalid remote state.", nameof(state));

            var bytes = new byte[RemoteBytes];
            WriteRound(bytes, round);
            bytes[4] = (byte)racer;
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(5), tick);
            WriteFloat(bytes, 9, state.Position.x);
            WriteFloat(bytes, 13, state.Position.y);
            WriteFloat(bytes, 17, state.Position.z);
            double degrees = state.Heading % 360d;
            if (degrees < 0d) degrees += 360d;
            int heading = (int)Math.Round(degrees * HeadingUnits);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(21), (ushort)(heading & 0xffff));
            bytes[23] = (byte)Mathf.RoundToInt(Mathf.Clamp(state.ForwardSpeed, 0f, 255 * SpeedStep) / SpeedStep);
            bytes[24] = unchecked((byte)Mathf.RoundToInt(Mathf.Clamp(state.Steer, -1f, 1f) * 127f));
            bytes[25] = unchecked((byte)Mathf.RoundToInt(Mathf.Clamp(state.VerticalSpeed, -128 * VerticalStep, 127 * VerticalStep) / VerticalStep));
            bytes[26] = (byte)state.Status;
            bytes[27] = state.Bump;
            return bytes;
        }

        public static RemoteState DecodeRemote(byte[] bytes, out uint round, out int racer, out int tick)
        {
            if (bytes == null || bytes.Length != RemoteBytes) throw new InvalidDataException("Invalid remote length.");
            round = RoundOf(bytes);
            racer = bytes[4];
            tick = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(5));
            var position = new Vector3(ReadFloat(bytes, 9), ReadFloat(bytes, 13), ReadFloat(bytes, 17));
            if (racer >= RoundSetup.MaxRacers || tick < 0 || !FinitePosition(position) || (bytes[26] & UnknownFlags) != 0)
                throw new InvalidDataException("Invalid remote state.");
            float heading = (float)(BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(21)) / HeadingUnits);
            return new RemoteState(position, heading, bytes[23] * SpeedStep,
                Mathf.Max(-1f, unchecked((sbyte)bytes[24]) / 127f), unchecked((sbyte)bytes[25]) * VerticalStep,
                (RemoteState.Flags)bytes[26], bytes[27]);
        }

        // Standings: the racer the message is for, the number of racers, then for each racer its status, end tick, place and
        // whether the place is final (7 bytes).
        public static byte[] EncodeStandings(uint round, int you, IReadOnlyList<RaceStandings.Entry> entries)
        {
            if (entries == null) throw new ArgumentNullException(nameof(entries));
            if (entries.Count < 1 || entries.Count > RoundSetup.MaxRacers) throw new ArgumentOutOfRangeException(nameof(entries), entries.Count, "RaceWire: 1 to 8 racers.");
            if (you < 0 || you >= entries.Count) throw new ArgumentOutOfRangeException(nameof(you), you, $"RaceWire: there are {entries.Count} racers.");
            using var stream = new MemoryStream(9 + entries.Count * 7);
            using var writer = new BinaryWriter(stream);
            if (round == 0) throw new ArgumentOutOfRangeException(nameof(round));
            writer.Write(round);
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

        public static RaceStandings.Entry[] DecodeStandings(byte[] bytes, out uint round, out int you)
        {
            round = RoundOf(bytes);
            using var stream = new MemoryStream(bytes, 4, bytes.Length - 4, false);
            using var reader = new BinaryReader(stream);
            you = reader.ReadInt32();
            int count = reader.ReadByte();
            if (count < 1 || count > RoundSetup.MaxRacers) throw new InvalidDataException("RaceWire: standings with invalid racer count.");
            if (stream.Length - stream.Position < count * 7) throw new EndOfStreamException();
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
        public static byte[] EncodeOrder(uint round, int tick, IReadOnlyList<int> places)
        {
            if (places == null) throw new ArgumentNullException(nameof(places));
            if (places.Count < 1 || places.Count > RoundSetup.MaxRacers) throw new ArgumentOutOfRangeException(nameof(places), places.Count, "RaceWire: 1 to 8 racers.");
            string problem = OrderProblem(tick, places);
            if (problem != null) throw new ArgumentException(problem, nameof(places));
            using var stream = new MemoryStream(9 + places.Count);
            using var writer = new BinaryWriter(stream);
            if (round == 0) throw new ArgumentOutOfRangeException(nameof(round));
            writer.Write(round);
            writer.Write(tick);
            writer.Write((byte)places.Count);
            for (int i = 0; i < places.Count; i++) writer.Write((byte)places[i]);
            writer.Flush();
            return stream.ToArray();
        }

        public static int[] DecodeOrder(byte[] bytes, out uint round, out int tick)
        {
            round = RoundOf(bytes);
            using var stream = new MemoryStream(bytes, 4, bytes.Length - 4, false);
            using var reader = new BinaryReader(stream);
            tick = reader.ReadInt32();
            int count = reader.ReadByte();
            if (count < 1 || count > RoundSetup.MaxRacers) throw new InvalidDataException("RaceWire: an order with invalid racer count.");
            if (stream.Length - stream.Position < count) throw new EndOfStreamException();
            var places = new int[count];
            for (int i = 0; i < count; i++) places[i] = reader.ReadByte();
            if (stream.Position != stream.Length) throw new InvalidDataException("RaceWire: unread bytes after an order.");
            string problem = OrderProblem(tick, places);
            if (problem != null) throw new InvalidDataException(problem);
            return places;
        }

        // Go: the number of racers in the race (1 byte), the running mask (1 byte), the input slack to keep in ticks (1 byte, 1 to ClientPredictor.MaxLead),
        // and when the race starts, by the server's clock (8 bytes).
        public static byte[] EncodeGo(uint round, int racers, int mask, int slackTarget, double startsAt)
        {
            if (racers < 1 || racers > RoundSetup.MaxRacers) throw new ArgumentOutOfRangeException(nameof(racers), racers, "RaceWire: 1 to 8 racers.");
            if (slackTarget < 1 || slackTarget > ClientPredictor.MaxLead) throw new ArgumentOutOfRangeException(nameof(slackTarget), slackTarget, $"RaceWire: an input slack of 1 to {ClientPredictor.MaxLead} ticks.");
            if (!IsFinite(startsAt)) throw new ArgumentOutOfRangeException(nameof(startsAt), startsAt, "RaceWire: a race starts at a finite time.");
            if (mask <= 0 || (mask >> racers) != 0) throw new ArgumentOutOfRangeException(nameof(mask));
            var bytes = new byte[GoBytes];
            WriteRound(bytes, round);
            bytes[4] = (byte)racers;
            bytes[5] = (byte)mask;
            bytes[6] = (byte)slackTarget;
            BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(7), BitConverter.DoubleToInt64Bits(startsAt));
            return bytes;
        }

        // Returns the number of racers.
        public static int DecodeGo(byte[] bytes, out uint round, out int mask, out int slackTarget, out double startsAt)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length != GoBytes) throw new InvalidDataException($"RaceWire: a go is {GoBytes} bytes, not {bytes.Length}.");
            round = RoundOf(bytes);
            if (bytes[4] < 1 || bytes[4] > RoundSetup.MaxRacers) throw new InvalidDataException("RaceWire: invalid go count.");
            mask = bytes[5];
            if (mask == 0 || (mask >> bytes[4]) != 0) throw new InvalidDataException("RaceWire: invalid go mask.");
            slackTarget = bytes[6];
            if (slackTarget < 1 || slackTarget > ClientPredictor.MaxLead) throw new InvalidDataException($"RaceWire: a go with an input slack of {slackTarget} ticks, not 1 to {ClientPredictor.MaxLead}.");
            startsAt = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(bytes.AsSpan(7)));
            if (!IsFinite(startsAt)) throw new InvalidDataException($"RaceWire: a go for the time {startsAt}.");
            return bytes[4];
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
