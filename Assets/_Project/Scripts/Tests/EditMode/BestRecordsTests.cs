using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Track;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProtoHarness.Tests.EditMode
{
    // Best records per track and speed class (user 2026-10-19). A test prefix keeps the player's records untouched.
    // Signed since 2026-12-11 (docs/PROPOSAL_SECURITY.md 2-2): keys edited by hand, copied to another slot or kept from
    // before signing are refused loudly and taken as no record, until a finish replaces them.
    public sealed class BestRecordsTests
    {
        private const string Prefix = "ChainRush.Test.BestRecordsTests.";
        private const string Track = "TestTrack";
        private const string OtherTrack = "OtherTrack";
        private BestRecords records;

        [SetUp]
        public void SetUp()
        {
            records = new BestRecords(Prefix);
            Clear();
        }

        [TearDown]
        public void TearDown() => Clear();

        private void Clear()
        {
            foreach (SpeedClass speed in Enum.GetValues(typeof(SpeedClass)))
            {
                records.Clear(Track, speed);
                records.Clear(OtherTrack, speed);
            }
        }

        // The PlayerPrefs key of one of a slot's three values, as BestRecords names them.
        private static string KeyOf(string track, SpeedClass speed, string part) => Prefix + track + "." + speed + "." + part;

        private static Regex Refused(string reason) => new Regex("^BestRecords: the record on .* " + reason);

        private void AssertRefused(string track, SpeedClass speed, string reason, int minTicks = 1)
        {
            Assert.That(records.Read(track, speed, out _, out string error, minTicks), Is.EqualTo(BestRecords.ReadStatus.Tampered));
            Assert.That(error, Does.Contain(reason));
            LogAssert.Expect(LogType.Error, Refused(reason));
            Assert.That(records.TryGet(track, speed, out _, minTicks), Is.False, "Refused, it reads as no record.");
        }

        [Test]
        public void TryGet_NoFinishYet_ReturnsFalse()
        {
            Assert.That(records.TryGet(Track, SpeedClass.Fast, out _), Is.False);
        }

        [Test]
        public void Submit_FirstFinish_IsKeptWithItsRunner()
        {
            Assert.That(records.Submit(Track, SpeedClass.Fast, 4000, "BETA"), Is.True);
            Assert.That(records.TryGet(Track, SpeedClass.Fast, out BestRecords.Record best), Is.True);
            Assert.That(best.Ticks, Is.EqualTo(4000));
            Assert.That(best.Runner, Is.EqualTo("BETA"));
        }

        [Test]
        public void Submit_SlowerOrTied_KeepsTheOlder_FasterReplacesIt()
        {
            records.Submit(Track, SpeedClass.Fast, 4000, "BETA");
            Assert.That(records.Submit(Track, SpeedClass.Fast, 4100, "THETA"), Is.False);
            Assert.That(records.Submit(Track, SpeedClass.Fast, 4000, "THETA"), Is.False, "A tie keeps the older record.");
            records.TryGet(Track, SpeedClass.Fast, out BestRecords.Record kept);
            Assert.That(kept.Runner, Is.EqualTo("BETA"));
            Assert.That(records.Submit(Track, SpeedClass.Fast, 3900, "OMEGA"), Is.True);
            records.TryGet(Track, SpeedClass.Fast, out BestRecords.Record faster);
            Assert.That(faster.Ticks, Is.EqualTo(3900));
            Assert.That(faster.Runner, Is.EqualTo("OMEGA"));
        }

        [Test]
        public void Submit_SpeedClasses_AreKeptApart()
        {
            records.Submit(Track, SpeedClass.Fast, 4000, "BETA");
            Assert.That(records.TryGet(Track, SpeedClass.Normal, out _), Is.False);
            Assert.That(records.TryGet(Track, SpeedClass.VeryFast, out _), Is.False);
        }

        [Test]
        public void Read_NoKeys_IsMissing_AndAKeptFinishIsValid()
        {
            Assert.That(records.Read(Track, SpeedClass.Fast, out _, out _), Is.EqualTo(BestRecords.ReadStatus.Missing));
            records.Submit(Track, SpeedClass.Fast, 4000, "BETA");
            Assert.That(records.Read(Track, SpeedClass.Fast, out BestRecords.Record best, out string error), Is.EqualTo(BestRecords.ReadStatus.Valid));
            Assert.That(error, Is.Empty);
            Assert.That(best.Ticks, Is.EqualTo(4000));
            Assert.That(PlayerPrefs.HasKey(KeyOf(Track, SpeedClass.Fast, "sig")), Is.True, "Kept with its signature.");
        }

        [Test]
        public void TryGet_ARecordFromBeforeSigning_IsRefusedLoudly()
        {
            PlayerPrefs.SetInt(KeyOf(Track, SpeedClass.Fast, "ticks"), 4000);
            PlayerPrefs.SetString(KeyOf(Track, SpeedClass.Fast, "runner"), "BETA");
            AssertRefused(Track, SpeedClass.Fast, "has no signature");
        }

        [Test]
        public void TryGet_EditedTicksOrRunner_IsRefusedLoudly()
        {
            records.Submit(Track, SpeedClass.Fast, 4000, "BETA");
            PlayerPrefs.SetInt(KeyOf(Track, SpeedClass.Fast, "ticks"), 1000);
            AssertRefused(Track, SpeedClass.Fast, "does not match its signature");
            PlayerPrefs.SetInt(KeyOf(Track, SpeedClass.Fast, "ticks"), 4000);
            Assert.That(records.TryGet(Track, SpeedClass.Fast, out _), Is.True, "Put back, it checks out again.");
            PlayerPrefs.SetString(KeyOf(Track, SpeedClass.Fast, "runner"), "OMEGA");
            AssertRefused(Track, SpeedClass.Fast, "does not match its signature");
        }

        [Test]
        public void TryGet_ABrokenOrMissingPart_IsRefusedLoudly()
        {
            records.Submit(Track, SpeedClass.Fast, 4000, "BETA");
            string sig = PlayerPrefs.GetString(KeyOf(Track, SpeedClass.Fast, "sig"));
            PlayerPrefs.SetString(KeyOf(Track, SpeedClass.Fast, "sig"), "not base64!");
            AssertRefused(Track, SpeedClass.Fast, "is not base64");
            PlayerPrefs.SetString(KeyOf(Track, SpeedClass.Fast, "sig"), Convert.ToBase64String(new byte[16]));
            AssertRefused(Track, SpeedClass.Fast, "does not match its signature");
            PlayerPrefs.SetString(KeyOf(Track, SpeedClass.Fast, "sig"), sig);
            PlayerPrefs.DeleteKey(KeyOf(Track, SpeedClass.Fast, "runner"));
            AssertRefused(Track, SpeedClass.Fast, "is missing its runner");
        }

        [Test]
        public void TryGet_ASlotCopiedToAnotherTrackOrSpeed_IsRefusedLoudly()
        {
            records.Submit(Track, SpeedClass.Fast, 4000, "BETA");
            foreach (string part in new[] { "ticks", "runner", "sig" })
            {
                string from = KeyOf(Track, SpeedClass.Fast, part);
                if (part == "ticks")
                {
                    PlayerPrefs.SetInt(KeyOf(Track, SpeedClass.Normal, part), PlayerPrefs.GetInt(from));
                    PlayerPrefs.SetInt(KeyOf(OtherTrack, SpeedClass.Fast, part), PlayerPrefs.GetInt(from));
                }
                else
                {
                    PlayerPrefs.SetString(KeyOf(Track, SpeedClass.Normal, part), PlayerPrefs.GetString(from));
                    PlayerPrefs.SetString(KeyOf(OtherTrack, SpeedClass.Fast, part), PlayerPrefs.GetString(from));
                }
            }
            AssertRefused(Track, SpeedClass.Normal, "does not match its signature");
            AssertRefused(OtherTrack, SpeedClass.Fast, "does not match its signature");
            Assert.That(records.TryGet(Track, SpeedClass.Fast, out _), Is.True, "The original still checks out.");
        }

        [Test]
        public void TryGet_UnderTheTracksMinimum_IsRefusedLoudly_AndAFinishReplacesIt()
        {
            records.Submit(Track, SpeedClass.Fast, 400, "BETA");
            AssertRefused(Track, SpeedClass.Fast, "is 400 ticks, under the 500", minTicks: 500);
            Assert.That(records.Submit(Track, SpeedClass.Fast, 4000, "THETA", 500), Is.True, "A refused record does not stand in the way.");
            Assert.That(records.TryGet(Track, SpeedClass.Fast, out BestRecords.Record kept, 500), Is.True);
            Assert.That(kept.Ticks, Is.EqualTo(4000));
            Assert.That(kept.Runner, Is.EqualTo("THETA"));
            Assert.Throws<ArgumentOutOfRangeException>(() => records.Submit(Track, SpeedClass.Fast, 499, "BETA", 500), "No finish under the minimum is kept.");
        }

        [Test]
        public void Submit_OverAnEditedRecord_ReplacesIt()
        {
            records.Submit(Track, SpeedClass.Fast, 4000, "BETA");
            PlayerPrefs.SetInt(KeyOf(Track, SpeedClass.Fast, "ticks"), 1);
            Assert.That(records.Submit(Track, SpeedClass.Fast, 4100, "THETA"), Is.True, "An edited 1-tick record is no record to beat.");
            Assert.That(records.TryGet(Track, SpeedClass.Fast, out BestRecords.Record kept), Is.True);
            Assert.That(kept.Ticks, Is.EqualTo(4100));
        }

        [Test]
        public void Clear_RemovesTheSignatureToo()
        {
            records.Submit(Track, SpeedClass.Fast, 4000, "BETA");
            records.Clear(Track, SpeedClass.Fast);
            Assert.That(PlayerPrefs.HasKey(KeyOf(Track, SpeedClass.Fast, "sig")), Is.False);
            Assert.That(records.Read(Track, SpeedClass.Fast, out _, out _), Is.EqualTo(BestRecords.ReadStatus.Missing));
        }

        [Test]
        public void MinPlausibleTicks_IsTheRaceAtTheTopSpeed_AtLeastOne()
        {
            var track = ScriptableObject.CreateInstance<TrackDefinition>();
            try
            {
                Assert.That(track.TryValidate(out string error), Is.True, error);
                double seconds = BestRecords.ShortestLapLength(track) * track.LapCount / BestRecords.MaxPlausibleSpeed;
                Assert.That(BestRecords.MinPlausibleTicks(track), Is.EqualTo(Math.Max(1, (int)Math.Floor(seconds / 0.02))));
                Assert.That(BestRecords.MinPlausibleTicks(track), Is.GreaterThanOrEqualTo(1));
                Assert.Throws<ArgumentNullException>(() => BestRecords.MinPlausibleTicks(null));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(track);
            }
        }

        [Test]
        public void Arguments_Invalid_Throw()
        {
            Assert.Throws<ArgumentException>(() => new BestRecords(""));
            Assert.Throws<ArgumentException>(() => records.TryGet("", SpeedClass.Fast, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => records.TryGet(Track, (SpeedClass)7, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => records.Submit(Track, SpeedClass.Fast, 0, "BETA"));
            Assert.Throws<ArgumentException>(() => records.Submit(Track, SpeedClass.Fast, 4000, ""));
            Assert.Throws<ArgumentOutOfRangeException>(() => records.Read(Track, SpeedClass.Fast, out _, out _, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => records.Submit(Track, SpeedClass.Fast, 4000, "BETA", 0));
        }

        private static TrackData MakeFingerTrack(int fingers, float arcRadius = 25f, float roadHalfWidth = 6f)
        {
            TrackData data = TrackData.NewDraft("finger-test", "Finger Test");
            data.LapCount = 2;
            data.RoadHalfWidth = roadHalfWidth;
            data.CheckpointFractions = new[] { 0.5f };
            data.StartSlots = new[] { 0f };
            data.Segments.Clear();
            if (fingers == 1)
            {
                data.Segments.Add(TrackDefinition.Segment.Straight(100f));
                data.Segments.Add(TrackDefinition.Segment.Arc(arcRadius, 180f));
                data.Segments.Add(TrackDefinition.Segment.Straight(100f));
                data.Segments.Add(TrackDefinition.Segment.Arc(arcRadius, 180f));
            }
            else
            {
                // Two parallel fingers along +z, closing along bottom with two 90-deg turns.
                data.Segments.Add(TrackDefinition.Segment.Straight(100f));
                data.Segments.Add(TrackDefinition.Segment.Arc(arcRadius, 180f));
                data.Segments.Add(TrackDefinition.Segment.Straight(100f));
                data.Segments.Add(TrackDefinition.Segment.Arc(arcRadius, -180f));
                data.Segments.Add(TrackDefinition.Segment.Straight(100f));
                data.Segments.Add(TrackDefinition.Segment.Arc(arcRadius, 180f));
                data.Segments.Add(TrackDefinition.Segment.Straight(100f));
                data.Segments.Add(TrackDefinition.Segment.Arc(arcRadius, 90f));
                data.Segments.Add(TrackDefinition.Segment.Straight(4f * arcRadius));
                data.Segments.Add(TrackDefinition.Segment.Arc(arcRadius, 90f));
            }
            return data;
        }

        [Test]
        public void ShortestLapLength_StraightOpenCourse_MatchesLapLength_AndArcUsesInnerRadius()
        {
            TrackDefinition straight = TrackDefinition.OpenCourse("straight-open",
                new[] { TrackDefinition.Segment.Straight(120f), TrackDefinition.Segment.Straight(80f) });
            TrackDefinition ring = TrackDefinition.Ring("ring-inner", 20f);
            try
            {
                Assert.That(BestRecords.ShortestLapLength(straight), Is.EqualTo(straight.LapLength).Within(1e-6));
                double expectedRingInner = 2d * Math.PI * (20d - ring.RoadHalfWidth);
                Assert.That(BestRecords.ShortestLapLength(ring), Is.EqualTo(expectedRingInner).Within(1e-3));
                Assert.That(BestRecords.ShortestLapLength(ring), Is.LessThan(ring.LapLength));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(straight);
                UnityEngine.Object.DestroyImmediate(ring);
            }
        }

        [Test]
        public void ShortestLapLength_Shortcuts_HandlesConsecutiveOverlappingNestedDetourAndManyDuplicates()
        {
            // 1) Consecutive shortcuts on 2-finger track: both savings add up.
            TrackData twoFinger = MakeFingerTrack(2, arcRadius: 25f, roadHalfWidth: 6f);
            double arcLen = 25d * Math.PI;
            double f2Start = 200d + 2d * arcLen;
            var sc1 = new TrackDefinition.Shortcut(20f, (float)(180d + arcLen), 12f, 26f, 3.5f);
            var sc2 = new TrackDefinition.Shortcut((float)(f2Start + 20d), (float)(f2Start + 180d + arcLen), 12f, 26f, 3.5f);

            TrackDefinition baseTwo = TrackDefinition.FromData(twoFinger);
            twoFinger.Shortcuts.Add(sc1);
            TrackDefinition oneSc = TrackDefinition.FromData(twoFinger);
            twoFinger.Shortcuts.Add(sc2);
            TrackDefinition bothSc = TrackDefinition.FromData(twoFinger);

            // 2) Nested + partial overlap + 2,000 duplicates on 1-finger track: takes single best without quadratic slowdown.
            TrackData oneFinger = MakeFingerTrack(1, arcRadius: 25f, roadHalfWidth: 6f);
            TrackDefinition baseOne = TrackDefinition.FromData(oneFinger);
            var outerSc = new TrackDefinition.Shortcut(20f, (float)(180d + arcLen), 12f, 26f, 3.5f);
            var nestedSc = new TrackDefinition.Shortcut(50f, (float)(150d + arcLen), 12f, 26f, 3.5f);
            oneFinger.Shortcuts.Add(outerSc);
            TrackDefinition onlyOuter = TrackDefinition.FromData(oneFinger);
            oneFinger.Shortcuts.Add(nestedSc);
            for (int i = 0; i < 2000; i++) oneFinger.Shortcuts.Add(outerSc);
            TrackDefinition manyOverlap = TrackDefinition.FromData(oneFinger);

            // 3) Detour shortcut (save <= 0) on a valid track with R20 arc widened to HalfWidth 20 (inner arc = 0).
            TrackData detourData = TrackData.NewDraft("detour-test", "Detour");
            detourData.LapCount = 1;
            detourData.RoadHalfWidth = 12f;
            detourData.CheckpointFractions = new[] { 0.5f };
            detourData.StartSlots = new[] { 0f };
            detourData.Segments.Clear();
            detourData.Segments.Add(TrackDefinition.Segment.Straight(100f, endHalfWidth: 12f));
            detourData.Segments.Add(TrackDefinition.Segment.Straight(35f, endHalfWidth: 20f));
            detourData.Segments.Add(TrackDefinition.Segment.Arc(20f, 180f, endHalfWidth: 20f));
            detourData.Segments.Add(TrackDefinition.Segment.Straight(35f, endHalfWidth: 12f));
            detourData.Segments.Add(TrackDefinition.Segment.Straight(100f, endHalfWidth: 12f));
            detourData.Segments.Add(TrackDefinition.Segment.Arc(20f, 180f, endHalfWidth: 12f));
            TrackDefinition baseDetour = TrackDefinition.FromData(detourData);
            detourData.Shortcuts.Add(new TrackDefinition.Shortcut(112.5f, (float)(135d + 20d * Math.PI + 22.5d), 19.5f, 1f, 3f));
            TrackDefinition withDetour = TrackDefinition.FromData(detourData);

            try
            {
                double baseTwoLen = BestRecords.ShortestLapLength(baseTwo);
                double oneScLen = BestRecords.ShortestLapLength(oneSc);
                double bothScLen = BestRecords.ShortestLapLength(bothSc);
                double singleSave = baseTwoLen - oneScLen;
                Assert.That(singleSave, Is.GreaterThan(100d));
                Assert.That(baseTwoLen - bothScLen, Is.EqualTo(2d * singleSave).Within(1e-3), "Non-overlapping shortcuts add up.");

                double baseOneLen = BestRecords.ShortestLapLength(baseOne);
                double outerLen = BestRecords.ShortestLapLength(onlyOuter);
                double manyLen = BestRecords.ShortestLapLength(manyOverlap);
                Assert.That(outerLen, Is.LessThan(baseOneLen));
                Assert.That(manyLen, Is.EqualTo(outerLen).Within(1e-6), "Nested and 2,000 duplicate shortcuts pick the single best.");

                Assert.That(BestRecords.ShortestLapLength(withDetour), Is.EqualTo(BestRecords.ShortestLapLength(baseDetour)).Within(1e-6),
                    "A detour shortcut (save <= 0) does not change the shortest lap.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baseTwo);
                UnityEngine.Object.DestroyImmediate(oneSc);
                UnityEngine.Object.DestroyImmediate(bothSc);
                UnityEngine.Object.DestroyImmediate(baseOne);
                UnityEngine.Object.DestroyImmediate(onlyOuter);
                UnityEngine.Object.DestroyImmediate(manyOverlap);
                UnityEngine.Object.DestroyImmediate(baseDetour);
                UnityEngine.Object.DestroyImmediate(withDetour);
            }
        }

        [Test]
        public void MinPlausibleTicks_BuiltInShortcutTracks_AreMonotonicallyAtMostOldFormula()
        {
            foreach (string assetPath in new[] { "Assets/_Project/Data/Circuit_FingerLanes.asset", "Assets/_Project/Data/Circuit_SummitDrop.asset" })
            {
                var track = UnityEditor.AssetDatabase.LoadAssetAtPath<TrackDefinition>(assetPath);
                Assert.That(track, Is.Not.Null, assetPath);
                int oldTicks = Math.Max(1, (int)Math.Floor(track.LapLength * track.LapCount / BestRecords.MaxPlausibleSpeed / 0.02));
                int newTicks = BestRecords.MinPlausibleTicks(track);
                Assert.That(newTicks, Is.GreaterThanOrEqualTo(1));
                Assert.That(newTicks, Is.LessThan(oldTicks), $"{assetPath} has curves and shortcuts so the new lower bound must drop below the old centerline bound.");
            }
        }

        [Test]
        public void ShortestLapLength_PureFormulaBoundaryCases_ClampOrThrowLoudly()
        {
            // Radius - HalfWidth <= 0 clamps inner shortcut arc length to 0 (conservative lower bound).
            double zeroInnerArc = BestRecords.ShortestLapLength(500d, new[] { new BestRecords.ShortcutSpan(100d, 300d, radius: 5d, straight: 10d, halfWidth: 8d) });
            Assert.That(zeroInnerArc, Is.EqualTo(500d - (200d - 10d)).Within(1e-9));

            // maxSave >= mainInnerLap clamps minLap to 0 -> MinPlausibleTicksFor returns 1 tick.
            double clampedZero = BestRecords.ShortestLapLength(100d, new[] { new BestRecords.ShortcutSpan(0d, 200d, radius: 5d, straight: 0d, halfWidth: 5d) });
            Assert.That(clampedZero, Is.EqualTo(0d));
            Assert.That(BestRecords.MinPlausibleTicksFor(clampedZero, 3), Is.EqualTo(1));

            // Partial overlap picks the higher-saving shortcut.
            double partial = BestRecords.ShortestLapLength(500d, new[]
            {
                new BestRecords.ShortcutSpan(0d, 100d, radius: 5d, straight: 20d, halfWidth: 5d),   // save 80
                new BestRecords.ShortcutSpan(50d, 200d, radius: 5d, straight: 20d, halfWidth: 5d),  // save 130
            });
            Assert.That(partial, Is.EqualTo(500d - 130d).Within(1e-9));

            // Non-finite inputs throw loudly (CLAUDE.md §5).
            Assert.Throws<ArgumentException>(() => BestRecords.ShortestLapLength(double.NaN, null));
            Assert.Throws<ArgumentException>(() => BestRecords.ShortestLapLength(double.PositiveInfinity, null));
            Assert.Throws<ArgumentException>(() => BestRecords.MinPlausibleTicksFor(double.NaN, 1));
            Assert.Throws<ArgumentException>(() => BestRecords.ShortestLapLength(500d, new[] { new BestRecords.ShortcutSpan(double.NaN, 100d, 10d, 5d, 3d) }));
            Assert.Throws<ArgumentException>(() => BestRecords.ShortestLapLength(500d, new[] { new BestRecords.ShortcutSpan(0d, 100d, 10d, double.PositiveInfinity, 3d) }));
            Assert.Throws<ArgumentException>(() => BestRecords.ShortestLapLength(500d, new[] { new BestRecords.ShortcutSpan(200d, 100d, 10d, 5d, 3d) }));
        }
    }
}
