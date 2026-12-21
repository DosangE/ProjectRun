using System;
using System.Collections.Generic;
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

        // Pure inputs for the shortest-lap lower bound (docs/PROPOSAL_SECURITY_2.md 2-2), so boundary cases blocked by
        // TrackDefinition.TryValidate (non-positive inner radius, total savings >= lap, non-finite values) are testable.
        public readonly struct ShortcutSpan
        {
            public double FromS { get; }
            public double ToS { get; }
            public double Radius { get; }
            public double Straight { get; }
            public double HalfWidth { get; }

            public ShortcutSpan(double fromS, double toS, double radius, double straight, double halfWidth)
            {
                FromS = fromS;
                ToS = toS;
                Radius = radius;
                Straight = straight;
                HalfWidth = halfWidth;
            }
        }

        private readonly struct ShortcutSaving
        {
            public readonly double FromS;
            public readonly double ToS;
            public readonly double Save;

            public ShortcutSaving(double fromS, double toS, double save)
            {
                FromS = fromS;
                ToS = toS;
                Save = save;
            }
        }

        // The fewest ticks a finish on this track can take: its shortest inner-edge lap (main-road inner arcs minus the
        // best non-overlapping combination of shortcuts) across all laps at MaxPlausibleSpeed, at least one.
        public static int MinPlausibleTicks(TrackDefinition track)
        {
            if (track == null) throw new ArgumentNullException(nameof(track));
            return MinPlausibleTicksFor(ShortestLapLength(track), track.LapCount);
        }

        // Pure ticks calculation from a shortest lap length and lap count.
        public static int MinPlausibleTicksFor(double shortestLapLength, int lapCount)
        {
            CheckFiniteNonNegative(shortestLapLength, nameof(shortestLapLength));
            if (lapCount < 1) throw new ArgumentOutOfRangeException(nameof(lapCount), lapCount, "A race needs at least one lap.");
            double seconds = shortestLapLength * lapCount / MaxPlausibleSpeed;
            return Math.Max(1, (int)Math.Floor(seconds / Ticks.Seconds));
        }

        // Shortest possible distance for one lap on track: main-road inner-edge length minus maximum non-overlapping
        // shortcut savings (O(n log n) weighted interval scheduling).
        public static double ShortestLapLength(TrackDefinition track)
        {
            if (track == null) throw new ArgumentNullException(nameof(track));
            IReadOnlyList<TrackDefinition.Segment> segments = track.Segments;
            int n = segments.Count;
            var segStarts = new double[n + 1];
            var innerPrefixes = new double[n + 1];
            for (int i = 0; i < n; i++)
            {
                TrackDefinition.Segment seg = segments[i];
                double len = seg.Length;
                CheckFiniteNonNegative(len, nameof(track));
                double w0 = track.StartHalfWidth(i);
                double w1 = track.EndHalfWidth(i);
                CheckFiniteNonNegative(w0, nameof(track));
                CheckFiniteNonNegative(w1, nameof(track));
                double segInner;
                if (seg.IsArc)
                {
                    double r = seg.Radius;
                    if (!IsFinite(r) || r <= 0d)
                        throw new ArgumentException($"BestRecords: segment {i} has a non-positive or non-finite arc radius ({r}).", nameof(track));
                    segInner = ArcInnerLength(len, r, w0, w1, 0d, 1d);
                }
                else
                {
                    segInner = len;
                }
                segStarts[i + 1] = segStarts[i] + len;
                innerPrefixes[i + 1] = innerPrefixes[i] + segInner;
            }
            double mainInnerLap = innerPrefixes[n];
            IReadOnlyList<TrackDefinition.Shortcut> shortcuts = track.Shortcuts;
            if (shortcuts == null || shortcuts.Count == 0) return mainInnerLap;
            var spans = new ShortcutSpan[shortcuts.Count];
            for (int i = 0; i < shortcuts.Count; i++)
            {
                TrackDefinition.Shortcut sc = shortcuts[i];
                spans[i] = new ShortcutSpan(sc.FromS, sc.ToS, sc.Radius, sc.Straight, sc.HalfWidth);
            }
            return ShortestLapLength(mainInnerLap, spans, (fromS, toS) =>
                MainInnerAt(segments, track, segStarts, innerPrefixes, toS) -
                MainInnerAt(segments, track, segStarts, innerPrefixes, fromS));
        }

        // Pure shortest-lap formula: mainInnerLap minus the maximum total saving of mutually non-overlapping shortcuts
        // (weighted interval scheduling with binary search, O(n log n)). Non-finite values throw loudly.
        public static double ShortestLapLength(double mainInnerLap, IReadOnlyList<ShortcutSpan> shortcuts, Func<double, double, double> mainInnerSpan = null)
        {
            CheckFiniteNonNegative(mainInnerLap, nameof(mainInnerLap));
            if (shortcuts == null || shortcuts.Count == 0) return mainInnerLap;
            var candidates = new List<ShortcutSaving>(shortcuts.Count);
            for (int i = 0; i < shortcuts.Count; i++)
            {
                ShortcutSpan sc = shortcuts[i];
                CheckFinite(sc.FromS, nameof(shortcuts));
                CheckFinite(sc.ToS, nameof(shortcuts));
                CheckFinite(sc.Radius, nameof(shortcuts));
                CheckFiniteNonNegative(sc.Straight, nameof(shortcuts));
                CheckFinite(sc.HalfWidth, nameof(shortcuts));
                if (sc.ToS < sc.FromS)
                    throw new ArgumentException($"BestRecords: shortcut {i} has ToS ({sc.ToS}) before FromS ({sc.FromS}).", nameof(shortcuts));
                if (sc.ToS == sc.FromS) continue;
                double skipped = mainInnerSpan != null ? mainInnerSpan(sc.FromS, sc.ToS) : (sc.ToS - sc.FromS);
                CheckFinite(skipped, nameof(mainInnerSpan));
                double path = Math.PI * Math.Max(0d, sc.Radius - sc.HalfWidth) + sc.Straight;
                double save = skipped - path;
                if (save > 0d) candidates.Add(new ShortcutSaving(sc.FromS, sc.ToS, save));
            }
            if (candidates.Count == 0) return mainInnerLap;
            candidates.Sort((a, b) =>
            {
                int c = a.ToS.CompareTo(b.ToS);
                return c != 0 ? c : a.FromS.CompareTo(b.FromS);
            });
            int m = candidates.Count;
            var best = new double[m + 1];
            for (int i = 0; i < m; i++)
            {
                int lo = 0, hi = i - 1, prev = -1;
                double fromS = candidates[i].FromS;
                while (lo <= hi)
                {
                    int mid = lo + ((hi - lo) >> 1);
                    if (candidates[mid].ToS <= fromS)
                    {
                        prev = mid;
                        lo = mid + 1;
                    }
                    else
                    {
                        hi = mid - 1;
                    }
                }
                double take = candidates[i].Save + (prev >= 0 ? best[prev + 1] : 0d);
                best[i + 1] = Math.Max(best[i], take);
            }
            return Math.Max(0d, mainInnerLap - best[m]);
        }

        private static double MainInnerAt(IReadOnlyList<TrackDefinition.Segment> segments, TrackDefinition track,
            double[] segStarts, double[] innerPrefixes, double s)
        {
            int n = segments.Count;
            if (n == 0 || s <= 0d) return 0d;
            if (s >= segStarts[n]) return innerPrefixes[n];
            int lo = 0, hi = n - 1;
            while (lo < hi)
            {
                int mid = lo + ((hi - lo + 1) >> 1);
                if (segStarts[mid] <= s) lo = mid;
                else hi = mid - 1;
            }
            TrackDefinition.Segment seg = segments[lo];
            double len = seg.Length;
            if (len <= 0d) return innerPrefixes[lo];
            double u = Math.Max(0d, Math.Min(1d, (s - segStarts[lo]) / len));
            double part = seg.IsArc
                ? ArcInnerLength(len, seg.Radius, track.StartHalfWidth(lo), track.EndHalfWidth(lo), 0d, u)
                : len * u;
            return innerPrefixes[lo] + part;
        }

        // Exact integral of max(0, radius - w(u)) / radius * segLen over u in [uA, uB], where w(u) goes linearly from w0 to w1.
        private static double ArcInnerLength(double segLen, double radius, double w0, double w1, double uA, double uB)
        {
            double du = uB - uA;
            if (du <= 0d) return 0d;
            double rA = radius - (w0 + (w1 - w0) * uA);
            double rB = radius - (w0 + (w1 - w0) * uB);
            if (rA <= 0d && rB <= 0d) return 0d;
            if (rA >= 0d && rB >= 0d) return segLen * du * (0.5d * (rA + rB) / radius);
            double pos = rA > 0d ? rA : rB;
            double neg = rA > 0d ? rB : rA;
            double positiveFraction = pos / (pos - neg);
            return segLen * du * positiveFraction * (0.5d * pos / radius);
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        private static void CheckFinite(double value, string paramName)
        {
            if (!IsFinite(value)) throw new ArgumentException("Value must be finite.", paramName);
        }

        private static void CheckFiniteNonNegative(double value, string paramName)
        {
            if (!IsFinite(value) || value < 0d) throw new ArgumentException("Value must be finite and non-negative.", paramName);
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
