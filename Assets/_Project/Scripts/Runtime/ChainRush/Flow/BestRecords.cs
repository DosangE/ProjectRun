using System;
using System.IO;
using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.ChainRush.Flow
{
    // The best finish time per track and speed class, with the runner that set it (user 2026-10-19: shown on the lobby's
    // track page, "기록 없음" until there is one), whose run is also the ghost there (GhostFiles; user 2026-10-29 "트랙별
    // 최고기록만 남기고 싶다" — the per-runner bests of M4-1 are gone, their keys are left unread). Kept in PlayerPrefs under a key prefix; the game uses Player, tests
    // their own prefix so they never touch the player's records. Each record is signed (RecordIntegrity, ".sig") and read
    // back only if it checks out (docs/PROPOSAL_SECURITY.md, DECISIONS 2026-12-11 "보안 1단계").
    public sealed class BestRecords
    {
        public readonly struct Record
        {
            public int Ticks { get; }
            public string Runner { get; }

            public Record(int ticks, string runner)
            {
                Ticks = ticks;
                Runner = runner;
            }
        }

        public static BestRecords Player { get; } = new BestRecords("ChainRush.Best.");

        private readonly string prefix;

        public BestRecords(string prefix)
        {
            if (string.IsNullOrEmpty(prefix)) throw new ArgumentException("A key prefix is required.", nameof(prefix));
            this.prefix = prefix;
        }

        // What Read found in a slot: nothing, a record whose signature and values check out, or keys that do not (hand
        // edits, a slot copied from another track or speed, a record from before signing — docs/PROPOSAL_SECURITY.md S3).
        public enum ReadStatus
        {
            Missing,
            Valid,
            Tampered,
        }

        // Faster than any run can go, boost pads, draft and tow included: a finish quicker than the whole race at this
        // speed did not happen (docs/PROPOSAL_SECURITY.md 2-2).
        public const float MaxPlausibleSpeed = 120f;

        private const string SignDomain = "PH.BestRecord.v2";

        // The fewest ticks a finish on this track can take: its laps at MaxPlausibleSpeed, at least one.
        public static int MinPlausibleTicks(TrackDefinition track)
        {
            if (track == null) throw new ArgumentNullException(nameof(track));
            double seconds = track.LapLength * track.LapCount / MaxPlausibleSpeed;
            return Math.Max(1, (int)Math.Floor(seconds / Ticks.Seconds));
        }

        // Reads the slot without logging. A record is Valid only with all three keys, a signature over (track, speed,
        // ticks, runner), at least minTicks and a runner; any key without the rest is Tampered, with the reason in error.
        public ReadStatus Read(string track, SpeedClass speed, out Record record, out string error, int minTicks = 1)
        {
            if (minTicks < 1) throw new ArgumentOutOfRangeException(nameof(minTicks), minTicks, "A finish takes at least one tick.");
            string key = Key(track, speed);
            record = default;
            error = "";
            bool hasTicks = PlayerPrefs.HasKey(key + ".ticks");
            bool hasRunner = PlayerPrefs.HasKey(key + ".runner");
            bool hasSig = PlayerPrefs.HasKey(key + ".sig");
            if (!hasTicks && !hasRunner && !hasSig) return ReadStatus.Missing;
            string where = $"the record on {track} at {speed}";
            if (!hasSig)
            {
                error = $"{where} has no signature (kept before records were signed, or its signature was removed); it is ignored until a finish replaces it.";
                return ReadStatus.Tampered;
            }
            if (!hasTicks || !hasRunner)
            {
                error = $"{where} is missing its {(hasTicks ? "runner" : "ticks")}; it is ignored until a finish replaces it.";
                return ReadStatus.Tampered;
            }
            int ticks = PlayerPrefs.GetInt(key + ".ticks", 0);
            string runner = PlayerPrefs.GetString(key + ".runner", "");
            byte[] stored;
            try
            {
                stored = Convert.FromBase64String(PlayerPrefs.GetString(key + ".sig", ""));
            }
            catch (FormatException)
            {
                // Not base64 is a broken signature like any other: reported, the record ignored.
                error = $"{where} has a signature that is not base64; it is ignored until a finish replaces it.";
                return ReadStatus.Tampered;
            }
            if (stored.Length != RecordIntegrity.TagBytes || !RecordIntegrity.EqualsConstantTime(Sign(track, speed, ticks, runner), stored))
            {
                error = $"{where} does not match its signature ({ticks} ticks, '{runner}'); it is ignored until a finish replaces it.";
                return ReadStatus.Tampered;
            }
            if (ticks < minTicks)
            {
                error = $"{where} is {ticks} ticks, under the {minTicks} any finish there takes; it is ignored until a finish replaces it.";
                return ReadStatus.Tampered;
            }
            if (string.IsNullOrEmpty(runner))
            {
                error = $"{where} has no runner; it is ignored until a finish replaces it.";
                return ReadStatus.Tampered;
            }
            record = new Record(ticks, runner);
            return ReadStatus.Valid;
        }

        // The record if it is Valid. One that is not is said loudly and taken as none (the keys stay until a finish
        // replaces them, S4).
        public bool TryGet(string track, SpeedClass speed, out Record record, int minTicks = 1)
        {
            ReadStatus status = Read(track, speed, out record, out string error, minTicks);
            if (status == ReadStatus.Tampered) Debug.LogError($"BestRecords: {error}");
            return status == ReadStatus.Valid;
        }

        // Keeps the finish if it beats the stored one (or there is none) and says whether it did. A tie keeps the older.
        // A stored record that is not Valid is replaced without a word here: whoever read it for the comparison said why.
        public bool Submit(string track, SpeedClass speed, int ticks, string runner, int minTicks = 1)
        {
            if (minTicks < 1) throw new ArgumentOutOfRangeException(nameof(minTicks), minTicks, "A finish takes at least one tick.");
            if (ticks < minTicks) throw new ArgumentOutOfRangeException(nameof(ticks), ticks, $"A finish here takes at least {minTicks} ticks.");
            if (string.IsNullOrEmpty(runner)) throw new ArgumentException("A runner is required.", nameof(runner));
            if (Read(track, speed, out Record best, out _, minTicks) == ReadStatus.Valid && best.Ticks <= ticks) return false;
            string key = Key(track, speed);
            PlayerPrefs.SetInt(key + ".ticks", ticks);
            PlayerPrefs.SetString(key + ".runner", runner);
            PlayerPrefs.SetString(key + ".sig", Convert.ToBase64String(Sign(track, speed, ticks, runner)));
            PlayerPrefs.Save();
            return true;
        }

        public void Clear(string track, SpeedClass speed)
        {
            string key = Key(track, speed);
            PlayerPrefs.DeleteKey(key + ".ticks");
            PlayerPrefs.DeleteKey(key + ".runner");
            PlayerPrefs.DeleteKey(key + ".sig");
        }

        // The signature binds the track and speed too: a slot copied under another track or speed does not check out.
        private static byte[] Sign(string track, SpeedClass speed, int ticks, string runner)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            {
                RecordIntegrity.WriteString(writer, track);
                RecordIntegrity.WriteInt32(writer, (int)speed);
                RecordIntegrity.WriteInt32(writer, ticks);
                RecordIntegrity.WriteString(writer, runner);
            }
            return RecordIntegrity.ComputeTag(SignDomain, stream.ToArray());
        }

        // A track is named by its definition asset (Circuit_Stadium); renaming the asset starts its records over.
        private string Key(string track, SpeedClass speed)
        {
            if (string.IsNullOrEmpty(track)) throw new ArgumentException("A track is required.", nameof(track));
            if (!Enum.IsDefined(typeof(SpeedClass), speed)) throw new ArgumentOutOfRangeException(nameof(speed), speed, "Unknown speed class.");
            return prefix + track + "." + speed;
        }
    }
}
