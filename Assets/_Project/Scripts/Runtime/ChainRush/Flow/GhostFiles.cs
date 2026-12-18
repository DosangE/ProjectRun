using System;
using System.IO;
using UnityEngine;

namespace ProtoHarness.ChainRush.Flow
{
    // The ghost of the best finish per track and speed class (M4; one per track and speed, whichever runner set it — user
    // 2026-10-29 "트랙별 최고기록만 남기고 싶다"), one GhostTrace file each, kept beside that best in BestRecords. Files,
    // not PlayerPrefs: a three-lap trace is tens of kilobytes. The game uses Player (under Application.persistentDataPath),
    // tests their own folder so they never touch the player's ghosts. A missing file is no ghost; a file that does not
    // decode throws (GhostTrace.Decode), it is not passed off as none. Each file is signed for its track and speed
    // (Context), so one copied under another name does not decode; a file of a size no ghost has is not even read.
    public sealed class GhostFiles
    {
        private static GhostFiles player;

        // Made on first use: Application.persistentDataPath cannot be read from a MonoBehaviour's field initializer.
        public static GhostFiles Player => player ??= new GhostFiles(Path.Combine(Application.persistentDataPath, "Ghosts"));

        private readonly string folder;

        public GhostFiles(string folder)
        {
            if (string.IsNullOrEmpty(folder)) throw new ArgumentException("A folder is required.", nameof(folder));
            this.folder = folder;
        }

        public string Folder => folder;

        public bool TryLoad(string track, SpeedClass speed, out GhostTrace trace)
        {
            string path = PathOf(track, speed);
            trace = null;
            if (!File.Exists(path)) return false;
            // One open file for the size check and the read: a file replaced or grown in between cannot pass the check.
            byte[] bytes;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                long length = stream.Length;
                if (length < GhostTrace.MinFileBytes || length > GhostTrace.MaxFileBytes)
                    throw new InvalidDataException($"GhostFiles: {path} is {length} bytes; a ghost is {GhostTrace.MinFileBytes} to {GhostTrace.MaxFileBytes}.");
                bytes = new byte[length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int got = stream.Read(bytes, read, bytes.Length - read);
                    if (got == 0) throw new InvalidDataException($"GhostFiles: {path} ended after {read} of {length} bytes.");
                    read += got;
                }
                if (stream.ReadByte() != -1) throw new InvalidDataException($"GhostFiles: {path} grew past {length} bytes while it was read.");
            }
            trace = GhostTrace.Decode(bytes, Context(track, speed));
            return true;
        }

        // Replaces the ghost kept for this track and speed class.
        public void Save(string track, SpeedClass speed, GhostTrace trace)
        {
            if (trace == null) throw new ArgumentNullException(nameof(trace));
            if (trace.Count == 0) throw new ArgumentException("A ghost needs at least one tick.", nameof(trace));
            string path = PathOf(track, speed);
            byte[] bytes = GhostTrace.Encode(trace, Context(track, speed));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(path, bytes);
        }

        public void Delete(string track, SpeedClass speed)
        {
            string path = PathOf(track, speed);
            if (File.Exists(path)) File.Delete(path);
        }

        // What a ghost file is signed for: the track and speed it is kept under, written as RecordIntegrity writes fields.
        public static byte[] Context(string track, SpeedClass speed)
        {
            if (string.IsNullOrEmpty(track)) throw new ArgumentException("A track is required.", nameof(track));
            if (!Enum.IsDefined(typeof(SpeedClass), speed)) throw new ArgumentOutOfRangeException(nameof(speed), speed, "Unknown speed class.");
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream))
            {
                RecordIntegrity.WriteString(writer, track);
                RecordIntegrity.WriteInt32(writer, (int)speed);
            }
            return stream.ToArray();
        }

        // Named like the record keys, by the track's definition asset (Circuit_Stadium.Fast.ghost).
        private string PathOf(string track, SpeedClass speed)
        {
            if (string.IsNullOrEmpty(track)) throw new ArgumentException("A track is required.", nameof(track));
            if (track.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new ArgumentException($"'{track}' cannot be part of a file name.", nameof(track));
            if (!Enum.IsDefined(typeof(SpeedClass), speed)) throw new ArgumentOutOfRangeException(nameof(speed), speed, "Unknown speed class.");
            return Path.Combine(folder, track + "." + speed + ".ghost");
        }
    }
}
