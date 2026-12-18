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
                double seconds = track.LapLength * track.LapCount / BestRecords.MaxPlausibleSpeed;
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
    }
}
