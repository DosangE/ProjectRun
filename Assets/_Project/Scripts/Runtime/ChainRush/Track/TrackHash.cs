using System;
using System.Collections.Generic;

namespace ProtoHarness.ChainRush.Track
{
    // A 64-bit content hash of everything about a track that changes a race (docs/PROPOSAL_CIRCUIT_MAKER.md 2-1): the
    // pieces, anchors, poles, shortcuts, bays, open edges, checkpoints, start slots, laps, one-way flag, runouts and road
    // size. The title, look and verification fields are left out, so renaming a track keeps its records and editing a
    // piece starts new ones. Floats go in by their bits (with -0 made +0) and every list by its length first, through
    // SeedHash.SplitMix64 only, so the same track gives the same hash on every machine.
    public static class TrackHash
    {
        public const string CustomPrefix = "Custom_";
        // "TRACKv1" in ASCII: a different starting state from SeedHash's other users.
        private const ulong Domain = 0x0031764B43415254UL;

        public static ulong Compute(TrackData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.Segments == null || data.Anchors == null || data.Poles == null || data.Shortcuts == null || data.Bays == null ||
                data.OpenEdges == null || data.CheckpointFractions == null || data.StartSlots == null)
                throw new ArgumentException("TrackHash: the track data is missing a list.", nameof(data));
            ulong h = SeedHash.SplitMix64(Domain);
            h = Mix(h, data.OpenCourse);
            h = Mix(h, data.LapCount);
            h = Mix(h, data.RoadHalfWidth);
            h = Mix(h, data.RoadThickness);
            h = Mix(h, data.FinishRunout);
            h = Mix(h, data.StartRunway);
            h = Mix(h, data.CheckpointFractions);
            h = Mix(h, data.StartSlots);
            h = Mix(h, data.Segments.Count);
            foreach (TrackDefinition.Segment s in data.Segments)
            {
                h = Mix(h, s.RawLength);
                h = Mix(h, s.Radius);
                h = Mix(h, s.Degrees);
                h = Mix(h, s.EndGrade);
                h = Mix(h, s.EndHalfWidth);
                h = Mix(h, s.IsGap);
                h = Mix(h, s.Launch);
                h = Mix(h, s.HasBoostZone);
                h = Mix(h, s.BoostAt);
            }
            h = Mix(h, data.Anchors.Count);
            foreach (TrackDefinition.Anchor a in data.Anchors)
            {
                h = Mix(h, a.S);
                h = Mix(h, a.Offset);
                h = Mix(h, a.Height);
            }
            h = Mix(h, data.Poles.Count);
            foreach (TrackDefinition.Pole p in data.Poles)
            {
                h = Mix(h, p.S);
                h = Mix(h, p.Offset);
                h = Mix(h, p.Reach);
            }
            h = Mix(h, data.Shortcuts.Count);
            foreach (TrackDefinition.Shortcut c in data.Shortcuts)
            {
                h = Mix(h, c.FromS);
                h = Mix(h, c.ToS);
                h = Mix(h, c.Radius);
                h = Mix(h, c.Straight);
                h = Mix(h, c.HalfWidth);
            }
            h = Mix(h, data.Bays.Count);
            foreach (TrackDefinition.Bay b in data.Bays)
            {
                h = Mix(h, b.FromS);
                h = Mix(h, b.ToS);
                h = Mix(h, b.Width);
                h = Mix(h, b.Taper);
                h = Mix(h, b.Left);
                h = Mix(h, b.StraightDeck);
                h = Mix(h, b.Extension);
            }
            h = Mix(h, data.OpenEdges.Count);
            foreach (TrackDefinition.OpenEdge e in data.OpenEdges)
            {
                h = Mix(h, e.FromS);
                h = Mix(h, e.ToS);
                h = Mix(h, e.Left);
            }
            return h;
        }

        // The same hash for a definition (its editor-side fields do not count, so any id and title do).
        public static ulong Compute(TrackDefinition definition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            return Compute(definition.ToData("hash", ""));
        }

        // The record and ghost key of a custom track: "Custom_" + id + "_" + the full hash as 16 lower-case hex digits, at
        // most 64 characters, safe as a file name (GhostFiles.PathOf) and a PlayerPrefs key (BestRecords).
        public static string CustomKey(string id, ulong hash)
        {
            TrackData.CheckId(id);
            return CustomPrefix + id + "_" + hash.ToString("x16");
        }

        // 16 lower-case hex digits, as TrackData.VerifiedHash keeps it.
        public static string ToHex(ulong hash) => hash.ToString("x16");

        private static ulong Mix(ulong h, ulong value) => SeedHash.SplitMix64(h ^ value);

        private static ulong Mix(ulong h, int value) => Mix(h, (ulong)(uint)value);

        private static ulong Mix(ulong h, bool value) => Mix(h, value ? 1UL : 0UL);

        private static ulong Mix(ulong h, float value)
        {
            if (value == 0f) value = 0f; // -0 and +0 are the same track.
            return Mix(h, (ulong)(uint)BitConverter.SingleToInt32Bits(value));
        }

        private static ulong Mix(ulong h, IReadOnlyList<float> values)
        {
            h = Mix(h, values.Count);
            for (int i = 0; i < values.Count; i++) h = Mix(h, values[i]);
            return h;
        }
    }
}
