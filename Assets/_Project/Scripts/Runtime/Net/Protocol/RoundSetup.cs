using System;
using System.IO;
using System.Text;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Flow.Multi;

namespace ProtoHarness.Net.Protocol
{
    // Asset names are catalog keys only. Each key has a one-byte UTF-8 length.
    public readonly struct RoundSetup
    {
        public const int MaxRacers = RaceRoom.MaxSeats;
        public const int MaxBytes = 12 + (1 + MaxRacers) * (1 + RaceCatalog.MaxIdBytes + 8);
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private readonly (string Id, ulong StatsHash)[] runners;

        public uint Round { get; }
        public string TrackId { get; }
        public ulong TrackHash { get; }
        public SpeedClass Speed { get; }
        public int GridSeed { get; }
        public int Count => runners?.Length ?? 0;
        public int You { get; }
        public bool Interaction { get; }
        public (string Id, ulong StatsHash) Runner(int racer) => runners[racer];

        public RoundSetup(uint round, string trackId, ulong trackHash, SpeedClass speed, int gridSeed,
            (string Id, ulong StatsHash)[] runners, int you, bool interaction = true)
        {
            if (round == 0) throw new ArgumentOutOfRangeException(nameof(round));
            if (!Known(speed)) throw new ArgumentOutOfRangeException(nameof(speed));
            if (runners == null || runners.Length < 1 || runners.Length > MaxRacers)
                throw new ArgumentException("A round needs one to eight runners.", nameof(runners));
            if (you < 0 || you >= runners.Length) throw new ArgumentOutOfRangeException(nameof(you));
            CheckId(trackId);
            foreach (var runner in runners) CheckId(runner.Id);
            Round = round;
            TrackId = trackId;
            TrackHash = trackHash;
            Speed = speed;
            GridSeed = gridSeed;
            this.runners = ((string, ulong)[])runners.Clone();
            You = you;
            Interaction = interaction;
        }

        internal static bool Known(SpeedClass speed) =>
            speed == SpeedClass.Normal || speed == SpeedClass.Fast || speed == SpeedClass.VeryFast;

        internal static void CheckId(string id)
        {
            if (string.IsNullOrEmpty(id) || Utf8.GetByteCount(id) > RaceCatalog.MaxIdBytes)
                throw new ArgumentException("Invalid catalog key length.", nameof(id));
        }

        public byte[] Encode()
        {
            if (Round == 0) throw new InvalidOperationException("Empty round setup.");
            using var stream = new MemoryStream(MaxBytes);
            using var writer = new BinaryWriter(stream);
            writer.Write(Round);
            WriteId(writer, TrackId);
            writer.Write(TrackHash);
            writer.Write((byte)Speed);
            writer.Write(GridSeed);
            writer.Write((byte)Count);
            foreach (var runner in runners)
            {
                WriteId(writer, runner.Id);
                writer.Write(runner.StatsHash);
            }
            writer.Write((byte)You);
            writer.Write(Interaction ? (byte)1 : (byte)0);
            return stream.ToArray();
        }

        internal static void WriteId(BinaryWriter writer, string id)
        {
            byte[] bytes = Utf8.GetBytes(id);
            writer.Write((byte)bytes.Length);
            writer.Write(bytes);
        }

        public static RoundSetup Decode(byte[] bytes)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));
            if (bytes.Length > MaxBytes) throw new InvalidDataException("Oversized setup.");
            using var stream = new MemoryStream(bytes, false);
            using var reader = new BinaryReader(stream);
            uint round = reader.ReadUInt32();
            if (round == 0) throw new InvalidDataException("Missing round.");
            string track = ReadId(reader);
            ulong hash = reader.ReadUInt64();
            var speed = (SpeedClass)reader.ReadByte();
            if (!Known(speed)) throw new InvalidDataException("Unknown speed class.");
            int seed = reader.ReadInt32();
            int count = reader.ReadByte();
            if (count < 1 || count > MaxRacers || stream.Length - stream.Position < 10 * count + 2)
                throw new InvalidDataException("Invalid setup lineup.");
            var lineup = new (string, ulong)[count];
            for (int i = 0; i < count; i++) lineup[i] = (ReadId(reader), reader.ReadUInt64());
            int you = reader.ReadByte();
            byte interaction = reader.ReadByte();
            if (you >= count || interaction > 1 || stream.Position != stream.Length) throw new InvalidDataException("Invalid setup trailer.");
            return new RoundSetup(round, track, hash, speed, seed, lineup, you, interaction == 1);
        }

        internal static string ReadId(BinaryReader reader)
        {
            int length = reader.ReadByte();
            if (length < 1 || length > RaceCatalog.MaxIdBytes || length > reader.BaseStream.Length - reader.BaseStream.Position)
                throw new InvalidDataException("Invalid catalog key length.");
            return Utf8.GetString(reader.ReadBytes(length));
        }
    }
}
