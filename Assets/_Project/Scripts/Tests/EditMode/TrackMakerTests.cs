using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ProtoHarness.ChainRush.Track;
using UnityEditor;
using UnityEngine;

namespace ProtoHarness.Tests.EditMode
{
    // The Circuit Maker's core (docs/PROPOSAL_CIRCUIT_MAKER.md 2-1, 2-2, 2-4): track text, content hash, closure solver
    // and the plain-text report, without the editor window.
    public sealed class TrackMakerTests
    {
        private static readonly string[] BuiltIn = { "Stadium", "Skyway", "FingerLanes", "PalmCoast", "SummitDrop" };

        private readonly List<TrackDefinition> made = new List<TrackDefinition>();

        [TearDown]
        public void TearDown()
        {
            foreach (TrackDefinition track in made)
                if (track != null) UnityEngine.Object.DestroyImmediate(track);
            made.Clear();
        }

        private TrackDefinition Keep(TrackDefinition track)
        {
            made.Add(track);
            return track;
        }

        private static TrackDefinition LoadBuiltIn(string suffix)
        {
            var track = AssetDatabase.LoadAssetAtPath<TrackDefinition>("Assets/_Project/Data/Circuit_" + suffix + ".asset");
            Assert.That(track, Is.Not.Null, "no built-in track " + suffix);
            return track;
        }

        private static TrackData Draft(params TrackDefinition.Segment[] segments)
        {
            TrackData data = TrackData.NewDraft("test-track", "Test");
            data.Segments = new List<TrackDefinition.Segment>(segments);
            data.CheckpointFractions = new float[0];
            return data;
        }

        private static string Compact(TrackData data) => TrackCodec.ToJson(data, false);

        private static string Value(string report, string key)
        {
            Match match = Regex.Match(report, "^" + Regex.Escape(key) + ": (.*)$", RegexOptions.Multiline);
            Assert.That(match.Success, Is.True, $"no '{key}' line in:\n{report}");
            return match.Groups[1].Value;
        }

        [Test]
        public void RoundTrip_EveryBuiltInTrack_KeepsItsHashThroughJson([ValueSource(nameof(BuiltIn))] string suffix)
        {
            TrackDefinition original = LoadBuiltIn(suffix);
            ulong hash = TrackHash.Compute(original);
            TrackData data = TrackCodec.FromDefinition(original, suffix, suffix.ToUpperInvariant());
            string json = TrackCodec.ToJson(data);
            TrackData parsed = TrackCodec.ParseJson(json);
            Assert.That(TrackHash.Compute(parsed), Is.EqualTo(hash), "the hash changed through JSON:\n" + json);
            TrackDefinition rebuilt = Keep(TrackDefinition.FromData(parsed));
            Assert.That(TrackHash.Compute(rebuilt), Is.EqualTo(hash));
            Assert.That(rebuilt.LapLength, Is.EqualTo(original.LapLength));
            Assert.That(rebuilt.name, Is.EqualTo(TrackHash.CustomKey(suffix, hash)));
            Assert.That(TrackCodec.ToJson(parsed), Is.EqualTo(json), "a second write differs from the first");
        }

        [Test]
        public void RoundTrip_EdgeFloats_KeepTheirBits()
        {
            TrackData data = Draft(TrackDefinition.Segment.Straight(0.1f + 0.2f, 0.123456789f), TrackDefinition.Segment.Straight(1e-7f),
                TrackDefinition.Segment.Arc(20.000002f, -179.99998f, -0.19999999f), TrackDefinition.Segment.Straight(float.MaxValue / 3f));
            data.StartSlots = new[] { 1f / 3f, 39.99999f };
            TrackData parsed = TrackCodec.ParseJson(TrackCodec.ToJson(data));
            for (int i = 0; i < data.Segments.Count; i++)
            {
                Assert.That(BitConverter.SingleToInt32Bits(parsed.Segments[i].RawLength), Is.EqualTo(BitConverter.SingleToInt32Bits(data.Segments[i].RawLength)), $"length {i}");
                Assert.That(BitConverter.SingleToInt32Bits(parsed.Segments[i].Radius), Is.EqualTo(BitConverter.SingleToInt32Bits(data.Segments[i].Radius)), $"radius {i}");
                Assert.That(BitConverter.SingleToInt32Bits(parsed.Segments[i].Degrees), Is.EqualTo(BitConverter.SingleToInt32Bits(data.Segments[i].Degrees)), $"degrees {i}");
                Assert.That(BitConverter.SingleToInt32Bits(parsed.Segments[i].EndGrade), Is.EqualTo(BitConverter.SingleToInt32Bits(data.Segments[i].EndGrade)), $"grade {i}");
            }
            Assert.That(TrackHash.Compute(parsed), Is.EqualTo(TrackHash.Compute(data)));
        }

        [TestCase("formatVersion")]
        [TestCase("lapCount")]
        [TestCase("finishRunout")]
        [TestCase("anchors")]
        [TestCase("segments")]
        public void ParseJson_AKeyLeftOut_IsRejectedByName(string key)
        {
            string json = Compact(TrackData.NewDraft("test-track", "Test"));
            string cut = Regex.Replace(json, "\"" + key + "\":(\\[[^\\]]*\\]|\\{[^}]*\\}|[^,\\[\\{}]*),?", "");
            Assert.That(cut, Is.Not.EqualTo(json), "the key was not cut out");
            var e = Assert.Throws<InvalidDataException>(() => TrackCodec.ParseJson(cut));
            Assert.That(e.Message, Does.Contain(key));
        }

        [Test]
        public void ParseJson_WrongVersionIdHashOrTurn_IsRejected()
        {
            string json = Compact(TrackData.NewDraft("test-track", "Test"));
            Assert.Throws<InvalidDataException>(() => TrackCodec.ParseJson(json.Replace("\"formatVersion\":1", "\"formatVersion\":2")));
            Assert.Throws<InvalidDataException>(() => TrackCodec.ParseJson(json.Replace("\"id\":\"test-track\"", "\"id\":\"no spaces\"")));
            Assert.Throws<InvalidDataException>(() => TrackCodec.ParseJson(json.Replace("\"verifiedHash\":\"\"", "\"verifiedHash\":\"XYZ\"")));
            TrackData turn = Draft(TrackDefinition.Segment.Straight(30f));
            string turning = Regex.Replace(Compact(turn), "\"degrees\":[^,]*", "\"degrees\":90.0");
            var e = Assert.Throws<InvalidDataException>(() => TrackCodec.ParseJson(turning));
            Assert.That(e.Message, Does.Contain("no radius"));
            Assert.Throws<ArgumentException>(() => TrackCodec.ParseJson("  "));
        }

        [Test]
        public void ParseJson_UnfinishedDraft_ReadsButFromJsonRefusesIt()
        {
            string json = TrackCodec.ToJson(TrackData.NewDraft("draft", "Draft"));
            TrackData draft = TrackCodec.ParseJson(json);
            Assert.That(draft.Segments.Count, Is.EqualTo(1));
            var e = Assert.Throws<ArgumentException>(() => TrackCodec.FromJson(json));
            Assert.That(e.Message, Does.Contain("TrackDefinition:"));
        }

        [Test]
        public void Hash_IgnoresTitleAndLook_ButSeesPiecesAndMinusZero()
        {
            TrackData a = Draft(TrackDefinition.Segment.Straight(30f), TrackDefinition.Segment.Arc(25f, 90f));
            TrackData b = a.Clone();
            b.Title = "Another name";
            b.LookPreset = "TrackLook_Stadium";
            b.AuthorVerified = true;
            Assert.That(TrackHash.Compute(b), Is.EqualTo(TrackHash.Compute(a)));
            b.Segments[0] = TrackDefinition.Segment.Straight(30.5f);
            Assert.That(TrackHash.Compute(b), Is.Not.EqualTo(TrackHash.Compute(a)));
            TrackData zero = Draft(TrackDefinition.Segment.Straight(30f, 0f)), minusZero = Draft(TrackDefinition.Segment.Straight(30f, -0f));
            Assert.That(TrackHash.Compute(minusZero), Is.EqualTo(TrackHash.Compute(zero)));
            Assert.That(a.Segments[0].RawLength, Is.EqualTo(30f), "Clone must not share the list");
        }

        [Test]
        public void CustomKey_IsPrefixIdAndSixteenLowerHexDigits()
        {
            Assert.That(TrackHash.CustomKey("ab_C-1", 0xABCUL), Is.EqualTo("Custom_ab_C-1_0000000000000abc"));
            string longest = TrackHash.CustomKey(new string('x', TrackData.MaxIdLength), ulong.MaxValue);
            Assert.That(longest.Length, Is.EqualTo(64));
            Assert.That(longest, Does.EndWith("_ffffffffffffffff"));
            Assert.Throws<ArgumentException>(() => TrackHash.CustomKey(new string('x', TrackData.MaxIdLength + 1), 1UL));
            Assert.Throws<ArgumentException>(() => TrackHash.CustomKey("a/b", 1UL));
            Assert.Throws<ArgumentException>(() => TrackHash.CustomKey("", 1UL));
        }

        private static IEnumerable<TestCaseData> Openings()
        {
            yield return new TestCaseData((object)new[] { TrackDefinition.Segment.Straight(100f) }).SetName("Solve_OneStraight_Closes");
            yield return new TestCaseData((object)new[] { TrackDefinition.Segment.Straight(60f), TrackDefinition.Segment.Arc(40f, -120f) }).SetName("Solve_LeftBend_Closes");
            yield return new TestCaseData((object)new[] { TrackDefinition.Segment.Straight(50f, 0.1f), TrackDefinition.Segment.Straight(50f, 0.1f) }).SetName("Solve_Climbing_ComesBackDown");
            yield return new TestCaseData((object)new[]
            {
                TrackDefinition.Segment.Straight(20f), TrackDefinition.Segment.Gap(6f), TrackDefinition.Segment.Straight(20f),
                TrackDefinition.Segment.Arc(30f, 60f, 0f, 9f),
            }).SetName("Solve_GapAndWidening_ClosesAndNarrows");
        }

        [TestCaseSource(nameof(Openings))]
        public void Solve(TrackDefinition.Segment[] opening)
        {
            TrackData data = Draft(opening);
            var warnings = new List<string>();
            Assert.That(TrackClosureSolver.TrySolve(data, TrackClosureSolver.DefaultRadius, out List<TrackDefinition.Segment> closing, out string error, warnings), Is.True, error);
            Assert.That(closing, Is.Not.Empty);
            foreach (TrackDefinition.Segment piece in closing)
            {
                Assert.That(Mathf.Abs(piece.EndGrade), Is.LessThanOrEqualTo(TrackDefinition.MaxGrade));
                if (piece.IsArc) Assert.That(Mathf.Abs(piece.Degrees), Is.LessThanOrEqualTo(180f));
            }
            Assert.That(closing[closing.Count - 1].EndGrade, Is.EqualTo(0f));
            data.Segments.AddRange(closing);
            Assert.That(TrackDefinition.TryFromData(data, "closed", out TrackDefinition closed, out string invalid), Is.True,
                invalid + "\nwarnings: " + string.Join(" | ", warnings));
            Keep(closed);
        }

        [Test]
        public void Solve_ClosedAlready_AddsNothing()
        {
            TrackData data = TrackCodec.FromDefinition(LoadBuiltIn("Stadium"), "stadium", "STADIUM");
            Assert.That(TrackClosureSolver.TrySolve(data, TrackClosureSolver.DefaultRadius, out List<TrackDefinition.Segment> closing, out string error), Is.True, error);
            Assert.That(closing, Is.Empty);
        }

        [Test]
        public void Solve_TooHighToComeDown_FailsWithTheGrade()
        {
            var spiral = new TrackDefinition.Segment[8];
            for (int i = 0; i < spiral.Length; i++) spiral[i] = TrackDefinition.Segment.Arc(20f, 180f, 0.2f);
            Assert.That(TrackClosureSolver.TrySolve(Draft(spiral), 20f, out List<TrackDefinition.Segment> closing, out string error), Is.False);
            Assert.That(closing, Is.Null);
            Assert.That(error, Does.Contain("grade"));
        }

        [Test]
        public void Solve_OneWayCourseOrSmallRadius_IsRefused()
        {
            TrackData data = Draft(TrackDefinition.Segment.Straight(100f));
            Assert.That(TrackClosureSolver.TrySolve(data, TrackDefinition.MinRadius - 1f, out _, out string small), Is.False);
            Assert.That(small, Does.Contain("radius"));
            data.OpenCourse = true;
            Assert.That(TrackClosureSolver.TrySolve(data, TrackClosureSolver.DefaultRadius, out _, out string open), Is.False);
            Assert.That(open, Does.Contain("one-way"));
        }

        [Test]
        public void Polygon_RoundedSquare_IsAValidCircuit()
        {
            var corners = new[] { new Vector2(0f, 0f), new Vector2(0f, 200f), new Vector2(150f, 200f), new Vector2(150f, 0f) };
            var radii = new[] { 30f, 30f, 40f, 30f };
            Assert.That(TrackClosureSolver.TryFromPolygon(corners, radii, out List<TrackDefinition.Segment> segments, out string error), Is.True, error);
            TrackData data = Draft(segments.ToArray());
            Assert.That(TrackDefinition.TryFromData(data, "square", out TrackDefinition square, out string invalid), Is.True, invalid);
            Keep(square);
            double expected = 2 * 200 + 2 * 150 - 2 * (30 + 30 + 40 + 30) + Math.PI / 2 * (30 + 30 + 40 + 30);
            Assert.That(square.LapLength, Is.EqualTo(expected).Within(0.01));
        }

        [Test]
        public void Polygon_EdgeShorterThanItsArcs_Fails()
        {
            var corners = new[] { new Vector2(0f, 0f), new Vector2(0f, 40f), new Vector2(150f, 40f), new Vector2(150f, 0f) };
            var radii = new[] { 30f, 30f, 30f, 30f };
            Assert.That(TrackClosureSolver.TryFromPolygon(corners, radii, out _, out string error), Is.False);
            Assert.That(error, Does.Contain("too short"));
        }

        [Test]
        public void Report_ClosedTrack_IsOkAndLaunchReady()
        {
            string report = TrackReport.Describe(TrackCodec.ToJson(TrackCodec.FromDefinition(LoadBuiltIn("Stadium"), "stadium", "STADIUM")));
            Assert.That(Value(report, "status"), Is.EqualTo("ok"), report);
            Assert.That(Value(report, "launchReady"), Is.EqualTo("yes"), report);
            Assert.That(Value(report, "hash"), Does.Match("^[0-9a-f]{16}$"));
            Assert.That(Value(report, "closure"), Does.StartWith("closed"));
        }

        [Test]
        public void Report_DraftAndBrokenText_SayWhy()
        {
            // Two pieces and a 147 m lap, so TryValidate gets past its piece count and lap length to the closure
            // (NewDraft alone has one 30 m piece).
            string draft = TrackReport.Describe(TrackCodec.ToJson(Draft(TrackDefinition.Segment.Straight(100f), TrackDefinition.Segment.Arc(30f, 90f))));
            Assert.That(Value(draft, "status"), Is.EqualTo("draft"), draft);
            Assert.That(Value(draft, "closure"), Does.StartWith("open"));
            Assert.That(Value(draft, "error"), Does.Contain("does not close"));
            Assert.That(Value(draft, "launchReady"), Is.EqualTo("no"));
            string broken = TrackReport.Describe("{\"id\":");
            Assert.That(Value(broken, "status"), Is.EqualTo("invalid"), broken);
            Assert.That(Value(broken, "launchReady"), Is.EqualTo("no"));
        }

        [Test]
        public void Report_VeryLongLap_SkipsTheCrossingCheckAndSaysSo()
        {
            // 13 km of flat one-way road: valid, but past the pairwise crossing check's budget (Codex review 2026-12-10).
            TrackData data = Draft(TrackDefinition.Segment.Straight(7000f), TrackDefinition.Segment.Straight(6000f));
            data.OpenCourse = true;
            data.LapCount = 1;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string report = TrackReport.Describe(TrackCodec.ToJson(data));
            watch.Stop();
            Assert.That(Value(report, "status"), Is.EqualTo("ok"), report);
            Assert.That(report, Does.Contain("warning: road crossings were not checked: a lap of 13000 m"));
            Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(5d), "The report must not stall on a long lap.");
        }

        [TestCase(4, true)]
        [TestCase(5, false)]
        public void Report_AnchorsBeyondTheScenePool_AreNotLaunchReady(int anchors, bool ready)
        {
            TrackDefinition stadium = LoadBuiltIn("Stadium");
            (double start, double end) = stadium.Gaps()[stadium.Gaps().Count - 1];
            TrackData data = TrackCodec.FromDefinition(stadium, "stadium", "STADIUM");
            data.Anchors.Clear();
            for (int i = 0; i < anchors; i++) data.Anchors.Add(new TrackDefinition.Anchor((float)((start + end) * 0.5d), i - 2f, 10f));
            string report = TrackReport.Describe(TrackCodec.ToJson(data));
            Assert.That(Value(report, "status"), Is.EqualTo("ok"), report);
            Assert.That(Value(report, "launchReady"), Is.EqualTo(ready ? "yes" : "no"), report);
            if (!ready) Assert.That(Value(report, "error"), Does.Contain("pool holds " + TrackReport.SceneAnchorPool));
        }

        [Test]
        public void SuggestClosure_GivesPiecesThatCloseTheDraft()
        {
            TrackData data = Draft(TrackDefinition.Segment.Straight(80f), TrackDefinition.Segment.Arc(30f, 45f));
            string report = TrackReport.SuggestClosure(TrackCodec.ToJson(data));
            Assert.That(Value(report, "status"), Is.EqualTo("ok"), report);
            List<TrackDefinition.Segment> closing = TrackCodec.SegmentsFromJson(Value(report, "closing"));
            data.Segments.AddRange(closing);
            Assert.That(Value(TrackReport.Describe(TrackCodec.ToJson(data)), "status"), Is.EqualTo("ok"));
        }
    }
}
