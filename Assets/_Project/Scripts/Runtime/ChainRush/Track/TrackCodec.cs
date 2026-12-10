using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ProtoHarness.ChainRush.Track
{
    // Track text in and out (docs/PROPOSAL_CIRCUIT_MAKER.md 2-1), with Unity's JsonUtility (no package). Reading is in two
    // steps: ParseJson checks only the form (every top-level key present, version, id, lists, finite numbers) and so also
    // opens an unfinished draft; FromJson then builds the TrackDefinition, which must pass TryValidate. Nothing here
    // quietly fills in a value: a key left out, a NaN or an unknown version is an exception naming it.
    public static class TrackCodec
    {
        public static TrackData ParseJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("TrackCodec: the track text is empty.", nameof(json));
            List<string> keys = TopLevelKeys(json);
            var missing = new List<string>();
            foreach (string key in TrackData.RequiredKeys)
                if (!keys.Contains(key)) missing.Add(key);
            if (missing.Count > 0) throw new InvalidDataException("TrackCodec: the track text has no " + string.Join(", ", missing) + ".");
            var data = new TrackData();
            JsonUtility.FromJsonOverwrite(json, data);
            if (data.Version != TrackData.FormatVersion)
                throw new InvalidDataException($"TrackCodec: format version {data.Version} is not the one this build reads ({TrackData.FormatVersion}).");
            if (!TrackData.IsValidId(data.Id))
                throw new InvalidDataException($"TrackCodec: the id '{data.Id}' must be 1 to {TrackData.MaxIdLength} letters, digits, '_' or '-'.");
            if (data.Title == null || data.LookPreset == null || data.VerifiedHash == null)
                throw new InvalidDataException("TrackCodec: title, lookPreset and verifiedHash must be strings (\"\" when empty).");
            if (data.VerifiedHash.Length != 0 && !IsHex16(data.VerifiedHash))
                throw new InvalidDataException($"TrackCodec: verifiedHash '{data.VerifiedHash}' must be empty or 16 lower-case hex digits.");
            if (data.Segments == null || data.Anchors == null || data.Poles == null || data.Shortcuts == null || data.Bays == null ||
                data.OpenEdges == null || data.CheckpointFractions == null || data.StartSlots == null)
                throw new InvalidDataException("TrackCodec: a list did not read (each must be a JSON array, [] when empty).");
            CheckFinite(data);
            for (int i = 0; i < data.Segments.Count; i++)
            {
                TrackDefinition.Segment s = data.Segments[i];
                if (!s.IsArc && s.Degrees != 0f)
                    throw new InvalidDataException($"TrackCodec: segment {i} turns {s.Degrees} degrees with no radius; an arc needs \"radius\".");
            }
            return data;
        }

        // The checked definition, named runtimeName or by its record key (TrackDefinition.FromData).
        public static TrackDefinition FromJson(string json, string runtimeName = null) => TrackDefinition.FromData(ParseJson(json), runtimeName);

        public static string ToJson(TrackData data, bool prettyPrint = true)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            return JsonUtility.ToJson(data, prettyPrint);
        }

        public static TrackData FromDefinition(TrackDefinition definition, string id, string title, string lookPreset = "")
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            return definition.ToData(id, title, lookPreset);
        }

        // The pieces alone as text, {"segments":[...]} (JsonUtility writes no bare arrays): what the closure solver
        // suggests, for a caller to append.
        public static string SegmentsToJson(IReadOnlyList<TrackDefinition.Segment> segments)
        {
            if (segments == null) throw new ArgumentNullException(nameof(segments));
            return JsonUtility.ToJson(new SegmentList(new List<TrackDefinition.Segment>(segments)), false);
        }

        public static List<TrackDefinition.Segment> SegmentsFromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("TrackCodec: the segment text is empty.", nameof(json));
            if (!TopLevelKeys(json).Contains("segments")) throw new InvalidDataException("TrackCodec: the segment text has no segments.");
            var list = new SegmentList();
            JsonUtility.FromJsonOverwrite(json, list);
            if (list.Segments == null) throw new InvalidDataException("TrackCodec: segments did not read as an array.");
            return list.Segments;
        }

        [Serializable]
        private sealed class SegmentList
        {
            [SerializeField] private List<TrackDefinition.Segment> segments;

            public SegmentList() { }

            public SegmentList(List<TrackDefinition.Segment> segments) => this.segments = segments;

            public List<TrackDefinition.Segment> Segments => segments;
        }

        private static bool IsHex16(string value)
        {
            if (value.Length != 16) return false;
            foreach (char c in value)
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            return true;
        }

        private static void CheckFinite(TrackData d)
        {
            Finite(d.RoadHalfWidth, "roadHalfWidth");
            Finite(d.RoadThickness, "roadThickness");
            Finite(d.FinishRunout, "finishRunout");
            Finite(d.StartRunway, "startRunway");
            for (int i = 0; i < d.CheckpointFractions.Length; i++) Finite(d.CheckpointFractions[i], $"checkpointFractions[{i}]");
            for (int i = 0; i < d.StartSlots.Length; i++) Finite(d.StartSlots[i], $"startSlots[{i}]");
            for (int i = 0; i < d.Segments.Count; i++)
            {
                TrackDefinition.Segment s = d.Segments[i];
                string at = $"segments[{i}]";
                Finite(s.RawLength, at + ".length");
                Finite(s.Radius, at + ".radius");
                Finite(s.Degrees, at + ".degrees");
                Finite(s.EndGrade, at + ".endGrade");
                Finite(s.EndHalfWidth, at + ".endHalfWidth");
                Finite(s.Launch, at + ".launch");
                Finite(s.BoostAt, at + ".boostAt");
            }
            for (int i = 0; i < d.Anchors.Count; i++)
            {
                Finite(d.Anchors[i].S, $"anchors[{i}].s");
                Finite(d.Anchors[i].Offset, $"anchors[{i}].offset");
                Finite(d.Anchors[i].Height, $"anchors[{i}].height");
            }
            for (int i = 0; i < d.Poles.Count; i++)
            {
                Finite(d.Poles[i].S, $"poles[{i}].s");
                Finite(d.Poles[i].Offset, $"poles[{i}].offset");
                Finite(d.Poles[i].Reach, $"poles[{i}].reach");
            }
            for (int i = 0; i < d.Shortcuts.Count; i++)
            {
                TrackDefinition.Shortcut c = d.Shortcuts[i];
                Finite(c.FromS, $"shortcuts[{i}].fromS");
                Finite(c.ToS, $"shortcuts[{i}].toS");
                Finite(c.Radius, $"shortcuts[{i}].radius");
                Finite(c.Straight, $"shortcuts[{i}].straight");
                Finite(c.HalfWidth, $"shortcuts[{i}].halfWidth");
            }
            for (int i = 0; i < d.Bays.Count; i++)
            {
                TrackDefinition.Bay b = d.Bays[i];
                Finite(b.FromS, $"bays[{i}].fromS");
                Finite(b.ToS, $"bays[{i}].toS");
                Finite(b.Width, $"bays[{i}].width");
                Finite(b.Taper, $"bays[{i}].taper");
                Finite(b.Extension, $"bays[{i}].extension");
            }
            for (int i = 0; i < d.OpenEdges.Count; i++)
            {
                Finite(d.OpenEdges[i].FromS, $"openEdges[{i}].fromS");
                Finite(d.OpenEdges[i].ToS, $"openEdges[{i}].toS");
            }
        }

        private static void Finite(float value, string name)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new InvalidDataException($"TrackCodec: {name} is {value}; every number must be finite.");
        }

        // The keys of the outermost JSON object, read by a small scanner that skips strings and nested values. It only
        // finds names: JsonUtility reads the values, and throws on text that is not JSON.
        private static List<string> TopLevelKeys(string json)
        {
            var keys = new List<string>();
            int depth = 0;
            bool expectKey = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"')
                {
                    int start = i + 1;
                    i = start;
                    while (i < json.Length && json[i] != '"')
                    {
                        if (json[i] == '\\') i++;
                        i++;
                    }
                    if (i >= json.Length) throw new InvalidDataException("TrackCodec: the track text has an unclosed string.");
                    if (depth == 1 && expectKey) keys.Add(json.Substring(start, i - start));
                    expectKey = false;
                }
                else if (c == '{' || c == '[')
                {
                    depth++;
                    expectKey = depth == 1 && c == '{';
                }
                else if (c == '}' || c == ']') depth--;
                else if (c == ',' && depth == 1) expectKey = true;
            }
            if (depth != 0) throw new InvalidDataException("TrackCodec: the track text has unbalanced brackets.");
            return keys;
        }
    }
}
