using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ProtoHarness.ChainRush.Race;
using UnityEngine;

namespace ProtoHarness.ChainRush.Track
{
    // A track's state as plain "key: value" lines (docs/PROPOSAL_CIRCUIT_MAKER.md 2-4), for whoever cannot press the
    // Circuit Maker's buttons: an AI writing track JSON, a menu, a test. The window's validation panel reads the same
    // lines. Errors are quoted as TrackCodec, TryValidate and the solver word them. A track is launchReady only when the
    // race scene will take it: TryValidate passes and its anchors fit the scene's pool (CircuitRace refuses more,
    // CircuitRace.cs:230-233), the one check the window, the bot lap test and the verified export all use.
    public static class TrackReport
    {
        // The anchor pool saved in ChainRushCircuit.unity (GrappleController and CircuitRace both hold 4, grep 2026-12-08,
        // docs/PROPOSAL_CIRCUIT_MAKER.md 1-3). Change it with the scene.
        public const int SceneAnchorPool = 4;
        // Where the maker and an AI keep track JSON in the repository (docs/PROPOSAL_CIRCUIT_MAKER.md Q5): read by the
        // editor's folder check (CircuitMakerBatch) and the bot lap test (CustomTrackLapTests), never by a player build.
        public const string CustomTracksFolder = "Assets/_Project/Data/CustomTracks";
        private const int RacersOnTheGrid = 4;
        private const double SampleStep = 2d;
        private const float SameLevel = 4f;
        private const int MaxCrossings = 3;
        // The crossing check compares every pair of samples; past this many (a 12 km lap) it is skipped and said so, so a
        // length typo cannot stall the editor that re-checks on every edit (Codex review 2026-12-10).
        private const int MaxCrossingSamples = 6000;

        public static string Describe(string json)
        {
            var report = new StringBuilder();
            TrackData data;
            try
            {
                data = TrackCodec.ParseJson(json);
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException)
            {
                Line(report, "status", "invalid");
                Line(report, "error", e.Message);
                Line(report, "launchReady", "no");
                return report.ToString();
            }
            ulong hash = TrackHash.Compute(data);
            double lap = 0d;
            foreach (TrackDefinition.Segment segment in data.Segments) lap += segment.Length;
            bool valid = TrackDefinition.TryFromData(data, "report", out TrackDefinition definition, out string invalid);
            Line(report, "status", valid ? "ok" : "draft");
            Line(report, "id", data.Id);
            Line(report, "hash", TrackHash.ToHex(hash));
            Line(report, "segments", data.Segments.Count.ToString());
            Line(report, "lapLength", lap.ToString("F1") + " m");
            Line(report, "closure", Closure(data));
            Line(report, "anchors", $"{data.Anchors.Count} / {SceneAnchorPool}");
            Line(report, "verified", !data.AuthorVerified ? "no" : data.VerifiedHash == TrackHash.ToHex(hash) ? "yes" : "no (the track changed after it was verified)");
            if (!valid)
            {
                Line(report, "error", invalid);
                Line(report, "launchReady", "no");
                return report.ToString();
            }
            try
            {
                bool ready = IsLaunchReady(definition, out string reason);
                Line(report, "launchReady", ready ? "yes" : "no");
                if (!ready) Line(report, "error", reason);
                Line(report, "startGrid", FitsTheGrid(definition, out string grid) ? "4 runners fit" : "no: " + grid);
                var warnings = new List<string>();
                CollectWarnings(definition, warnings);
                foreach (string warning in warnings) Line(report, "warning", warning);
            }
            finally
            {
                Release(definition);
            }
            return report.ToString();
        }

        // The pieces that close the track at `radius`, as {"segments":[...]} to append, or why not. Writes nothing.
        public static string SuggestClosure(string json, float radius = TrackClosureSolver.DefaultRadius)
        {
            var report = new StringBuilder();
            TrackData data;
            try
            {
                data = TrackCodec.ParseJson(json);
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException)
            {
                Line(report, "status", "invalid");
                Line(report, "error", e.Message);
                return report.ToString();
            }
            var warnings = new List<string>();
            if (!TrackClosureSolver.TrySolve(data, radius, out List<TrackDefinition.Segment> closing, out string error, warnings))
            {
                Line(report, "status", "failed");
                Line(report, "error", error);
                return report.ToString();
            }
            double length = 0d;
            foreach (TrackDefinition.Segment piece in closing) length += piece.Length;
            Line(report, "status", closing.Count == 0 ? "closed already" : "ok");
            Line(report, "closingLength", length.ToString("F1") + " m");
            Line(report, "closing", TrackCodec.SegmentsToJson(closing));
            foreach (string warning in warnings) Line(report, "warning", warning);
            return report.ToString();
        }

        // Whether the race scene takes this track: it validates and its anchors fit the scene's pool.
        public static bool IsLaunchReady(TrackDefinition definition, out string reason)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (!definition.TryValidate(out reason)) return false;
            if (definition.Anchors.Count > SceneAnchorPool)
            {
                reason = $"TrackReport: the track has {definition.Anchors.Count} anchors but the race scene's pool holds {SceneAnchorPool}.";
                return false;
            }
            reason = null;
            return true;
        }

        // What does not stop a race but is likely a mistake: four runners not fitting the start (a bot race needs them),
        // a bend or slope in the start area (StartGrid's window, S -12 to 4), and road crossing road at the same height.
        public static void CollectWarnings(TrackDefinition definition, List<string> warnings)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (warnings == null) throw new ArgumentNullException(nameof(warnings));
            if (!FitsTheGrid(definition, out string grid)) warnings.Add("a bot race cannot start here: " + grid);
            StartArea(definition, warnings);
            Crossings(definition, warnings);
        }

        private static bool FitsTheGrid(TrackDefinition definition, out string reason)
        {
            try
            {
                StartGrid.Slot(definition, RacersOnTheGrid, 0);
            }
            catch (ArgumentException e)
            {
                reason = e.Message;
                return false;
            }
            reason = null;
            return true;
        }

        private static void StartArea(TrackDefinition definition, List<string> warnings)
        {
            double lap = definition.LapLength, start = 0d;
            float grade = definition.IsOpenCourse ? 0f : definition.Segments[definition.Segments.Count - 1].EndGrade;
            for (int i = 0; i < definition.Segments.Count; i++)
            {
                TrackDefinition.Segment segment = definition.Segments[i];
                double end = start + segment.Length;
                bool beforeLine = !definition.IsOpenCourse && end > lap - 12d;
                bool afterLine = start < 4d;
                if ((beforeLine || afterLine) && (segment.IsArc || segment.IsGap || grade != 0f || segment.EndGrade != 0f))
                    warnings.Add($"segment {i} (S {start:F1} to {end:F1}) is a {(segment.IsArc ? "bend" : segment.IsGap ? "gap" : "slope")} in the start area (12 m before to 4 m after the line).");
                grade = segment.EndGrade;
                start = end;
            }
        }

        // Samples every SampleStep metres; two samples far apart along the road but within both half widths of each other
        // and less than SameLevel metres apart in height are the road crossing itself.
        private static void Crossings(TrackDefinition definition, List<string> warnings)
        {
            Centerline line = definition.BuildCenterline(Vector3.zero, 0f);
            double lap = definition.LapLength;
            int count = Math.Max(2, (int)(lap / SampleStep));
            if (count > MaxCrossingSamples)
            {
                warnings.Add($"road crossings were not checked: a lap of {lap:F0} m is longer than the check covers ({MaxCrossingSamples * SampleStep:F0} m).");
                return;
            }
            var points = new Vector3[count];
            var widths = new float[count];
            var at = new double[count];
            for (int i = 0; i < count; i++)
            {
                at[i] = lap * i / count;
                points[i] = line.FrameAt(at[i]).Position;
                widths[i] = definition.HalfWidthAt(at[i]);
            }
            int found = 0;
            double lastA = double.NegativeInfinity;
            for (int i = 0; i < count && found < MaxCrossings; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    double apart = at[j] - at[i];
                    if (!definition.IsOpenCourse) apart = Math.Min(apart, lap - apart);
                    float near = widths[i] + widths[j];
                    if (apart < Math.Max(30d, 4d * near)) continue;
                    Vector3 d = points[j] - points[i];
                    if (Mathf.Abs(d.y) >= SameLevel) continue;
                    d.y = 0f;
                    if (d.magnitude >= near) continue;
                    if (at[i] - lastA < 20d) break;
                    warnings.Add($"the road at S {at[i]:F0} crosses the road at S {at[j]:F0} ({d.magnitude:F1} m apart, {Mathf.Abs(points[j].y - points[i].y):F1} m in height).");
                    lastA = at[i];
                    found++;
                    break;
                }
            }
        }

        // How far the end of the pieces is from the start line, without validating anything else.
        private static string Closure(TrackData data)
        {
            if (data.OpenCourse) return "open course (not closed)";
            if (!TrackClosureSolver.TryBuild(data.Segments, out Centerline line, out string error)) return "cannot lay the pieces: " + error;
            if (line.PieceCount == 0) return "no pieces";
            TrackFrame end = line.FrameAt(line.EndS);
            Vector3 miss = end.Position;
            float height = Mathf.Abs(miss.y);
            miss.y = 0f;
            float yaw = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(end.Forward.x, end.Forward.z) * Mathf.Rad2Deg, 0f));
            string state = line.TryClose(out _) ? "closed" : "open";
            return $"{state} — end {miss.magnitude:F2} m level, {height:F2} m height, {yaw:F2} deg, end grade {line.EndGrade:F3} from the start (limits 0.50 m, 0.10 m, 1.00 deg, 0.001)";
        }

        private static void Line(StringBuilder report, string key, string value)
        {
            report.Append(key).Append(": ").Append(value.Replace("\n", " ")).Append('\n');
        }

        private static void Release(TrackDefinition definition)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(definition);
            else UnityEngine.Object.DestroyImmediate(definition);
        }
    }
}
