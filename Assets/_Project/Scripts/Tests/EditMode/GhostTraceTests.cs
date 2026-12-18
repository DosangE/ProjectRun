using System;
using System.IO;
using NUnit.Framework;
using ProtoHarness.ChainRush.Flow;
using UnityEngine;

namespace ProtoHarness.Tests.EditMode
{
    // A run's path for its ghost (M4, DECISIONS 2026-10-29 "M4 기록 키·고스트 형식"): bytes that come back bit for bit and
    // refuse anything else, and the files that keep one per track and speed class (in a folder of the tests' own).
    // Version 2 (docs/PROPOSAL_SECURITY.md 2-3): signed with its track and speed, 1 to MaxTicks ticks, version 1 refused.
    public sealed class GhostTraceTests
    {
        private const string Track = "TestTrack";
        // The 12-byte header and the 32-byte signature around the ticks.
        private const int Frame = 12 + 32;
        private static readonly byte[] Context = GhostFiles.Context(Track, SpeedClass.Fast);
        private GhostFiles files;

        [SetUp]
        public void SetUp()
        {
            files = new GhostFiles(Path.Combine(Path.GetTempPath(), "ProtoHarnessTests", "GhostTraceTests"));
            DeleteFolder();
        }

        [TearDown]
        public void TearDown() => DeleteFolder();

        private void DeleteFolder()
        {
            if (Directory.Exists(files.Folder)) Directory.Delete(files.Folder, true);
        }

        // The file with one float replaced and signed again the way GhostTrace signs (its domain, the context's length and
        // bytes, then the file up to the signature): an edit that only the checks after the signature can refuse.
        private static byte[] Resigned(byte[] file, int offset, float value)
        {
            byte[] edited = (byte[])file.Clone();
            BitConverter.GetBytes(value).CopyTo(edited, offset);
            int signed = edited.Length - RecordIntegrity.TagBytes;
            using var payload = new MemoryStream();
            using (var writer = new BinaryWriter(payload, System.Text.Encoding.UTF8, true))
            {
                RecordIntegrity.WriteInt32(writer, Context.Length);
                writer.Write(Context);
                writer.Write(edited, 0, signed);
            }
            RecordIntegrity.ComputeTag("PH.GhostTrace.v2", payload.ToArray()).CopyTo(edited, signed);
            return edited;
        }

        private static GhostTrace ThreeTicks()
        {
            var trace = new GhostTrace();
            trace.Add(new Vector3(1.5f, 0.25f, -3f), 0f);
            trace.Add(new Vector3(1.75f, 0.3f, -2.6f), 12.5f);
            trace.Add(new Vector3(-1e-7f, 12f, 1482.8f), -179.99f);
            return trace;
        }

        [Test]
        public void EncodeDecode_RoundTripsEveryValueExactly()
        {
            GhostTrace trace = ThreeTicks();
            GhostTrace back = GhostTrace.Decode(GhostTrace.Encode(trace, Context), Context);
            Assert.That(back.Count, Is.EqualTo(trace.Count));
            for (int i = 0; i < trace.Count; i++)
            {
                Assert.That(back[i].Position, Is.EqualTo(trace[i].Position), "tick " + (i + 1));
                Assert.That(back[i].Heading, Is.EqualTo(trace[i].Heading), "tick " + (i + 1));
            }
        }

        [Test]
        public void Encode_IsTheHeaderSixteenPerTickAndTheSignature()
        {
            Assert.That(GhostTrace.Encode(ThreeTicks(), Context).Length, Is.EqualTo(Frame + 3 * 16));
            Assert.That(GhostTrace.MinFileBytes, Is.EqualTo(Frame + 16));
            Assert.That(GhostTrace.MaxFileBytes, Is.EqualTo(Frame + 16L * GhostTrace.MaxTicks));
        }

        [Test]
        public void Encode_NoTicksOrPastMaxTicks_Throws()
        {
            Assert.Throws<ArgumentException>(() => GhostTrace.Encode(new GhostTrace(), Context), "A ghost holds at least one tick.");
            var tooLong = new GhostTrace();
            for (int i = 0; i <= GhostTrace.MaxTicks; i++) tooLong.Add(Vector3.zero, 0f);
            Assert.Throws<ArgumentException>(() => GhostTrace.Encode(tooLong, Context));
            Assert.Throws<ArgumentNullException>(() => GhostTrace.Encode(null, Context));
            Assert.Throws<ArgumentNullException>(() => GhostTrace.Encode(ThreeTicks(), null));
        }

        [Test]
        public void Decode_AnythingElse_Throws()
        {
            byte[] good = GhostTrace.Encode(ThreeTicks(), Context);
            Assert.Throws<ArgumentNullException>(() => GhostTrace.Decode(null, Context));
            Assert.Throws<ArgumentNullException>(() => GhostTrace.Decode(good, null));
            Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(new byte[11], Context), "shorter than the header");

            byte[] header = (byte[])good.Clone();
            header[0] = (byte)'X';
            Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(header, Context), "wrong header");

            byte[] version = (byte[])good.Clone();
            version[4] = 9;
            Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(version, Context), "another version");

            byte[] unsigned = (byte[])good.Clone();
            unsigned[4] = 1;
            Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(unsigned, Context), "version 1, from before signing");

            byte[] none = (byte[])good.Clone();
            BitConverter.GetBytes(0).CopyTo(none, 8);
            Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(none, Context), "no ticks");

            byte[] tooMany = (byte[])good.Clone();
            BitConverter.GetBytes(GhostTrace.MaxTicks + 1).CopyTo(tooMany, 8);
            Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(tooMany, Context), "past MaxTicks");

            var cut = new byte[good.Length - 1];
            Array.Copy(good, cut, cut.Length);
            Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(cut, Context), "a cut-off file");

            byte[] moved = (byte[])good.Clone();
            BitConverter.GetBytes(99f).CopyTo(moved, 12);
            Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(moved, Context), "an edited tick");

            // Re-signed after the edit, so only the finite check can refuse them (the signature check comes first).
            Assert.That(Resigned(good, 12, 1.5f), Is.EqualTo(good),
                "Re-signing an unchanged value keeps a readable ghost: the helper signs as Encode does.");
            foreach ((int offset, float value, string what) in new[]
            {
                (12, float.NaN, "a NaN position"), (20, float.PositiveInfinity, "an infinite position"),
                (24, float.NaN, "a NaN heading"), (24, float.NegativeInfinity, "an infinite heading"),
            })
            {
                byte[] bad = Resigned(good, offset, value);
                var refused = Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(bad, Context), what);
                Assert.That(refused.Message, Does.Contain("is not finite"), what);
            }

            byte[] tag = (byte[])good.Clone();
            tag[tag.Length - 1] ^= 1;
            Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(tag, Context), "an edited signature");

            Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(good, GhostFiles.Context("OtherTrack", SpeedClass.Fast)), "another track");
            Assert.Throws<InvalidDataException>(() => GhostTrace.Decode(good, GhostFiles.Context(Track, SpeedClass.Normal)), "another speed");
            Assert.That(GhostTrace.Decode(good, Context).Count, Is.EqualTo(3), "The untouched bytes still decode.");
        }

        [Test]
        public void Add_NonFinite_Throws()
        {
            var trace = new GhostTrace();
            Assert.Throws<ArgumentException>(() => trace.Add(new Vector3(float.PositiveInfinity, 0f, 0f), 0f));
            Assert.Throws<ArgumentException>(() => trace.Add(Vector3.zero, float.NaN));
            Assert.That(trace.Count, Is.Zero);
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = trace[0]);
        }

        [Test]
        public void Files_SaveLoadDelete_PerTrackAndSpeed()
        {
            Assert.That(files.TryLoad(Track, SpeedClass.Fast, out _), Is.False, "No ghost yet.");
            files.Save(Track, SpeedClass.Fast, ThreeTicks());
            Assert.That(files.TryLoad(Track, SpeedClass.Fast, out GhostTrace loaded), Is.True);
            Assert.That(loaded.Count, Is.EqualTo(3));
            Assert.That(loaded[2].Position, Is.EqualTo(new Vector3(-1e-7f, 12f, 1482.8f)));
            Assert.That(files.TryLoad(Track, SpeedClass.Normal, out _), Is.False);
            Assert.That(files.TryLoad("OtherTrack", SpeedClass.Fast, out _), Is.False);
            Assert.That(File.Exists(Path.Combine(files.Folder, "TestTrack.Fast.ghost")), Is.True, "Named by track and speed.");
            files.Delete(Track, SpeedClass.Fast);
            Assert.That(files.TryLoad(Track, SpeedClass.Fast, out _), Is.False);
        }

        [Test]
        public void Files_ABrokenFile_ThrowsRatherThanReadingAsNone()
        {
            files.Save(Track, SpeedClass.Fast, ThreeTicks());
            string path = Directory.GetFiles(files.Folder)[0];
            File.WriteAllBytes(path, new byte[] { 1, 2, 3 });
            Assert.Throws<InvalidDataException>(() => files.TryLoad(Track, SpeedClass.Fast, out _));
        }

        [Test]
        public void Files_AGhostCopiedUnderAnotherTrackOrSpeed_Throws()
        {
            files.Save(Track, SpeedClass.Fast, ThreeTicks());
            string from = Path.Combine(files.Folder, "TestTrack.Fast.ghost");
            File.Copy(from, Path.Combine(files.Folder, "OtherTrack.Fast.ghost"));
            File.Copy(from, Path.Combine(files.Folder, "TestTrack.Normal.ghost"));
            Assert.Throws<InvalidDataException>(() => files.TryLoad("OtherTrack", SpeedClass.Fast, out _));
            Assert.Throws<InvalidDataException>(() => files.TryLoad(Track, SpeedClass.Normal, out _));
            Assert.That(files.TryLoad(Track, SpeedClass.Fast, out _), Is.True);
        }

        [Test]
        public void Files_AFileOfNoGhostsSize_IsRefusedUnread()
        {
            Directory.CreateDirectory(files.Folder);
            string path = Path.Combine(files.Folder, "TestTrack.Fast.ghost");
            using (var stream = new FileStream(path, FileMode.Create)) stream.SetLength(GhostTrace.MaxFileBytes + 1);
            var e = Assert.Throws<InvalidDataException>(() => files.TryLoad(Track, SpeedClass.Fast, out _));
            Assert.That(e.Message, Does.Contain("bytes; a ghost is"), "Refused by its size, before it is read.");
        }

        [Test]
        public void Files_Arguments_Invalid_Throw()
        {
            Assert.Throws<ArgumentException>(() => new GhostFiles(""));
            Assert.Throws<ArgumentException>(() => files.TryLoad("", SpeedClass.Fast, out _));
            Assert.Throws<ArgumentException>(() => files.TryLoad("a/b", SpeedClass.Fast, out _));
            Assert.Throws<ArgumentOutOfRangeException>(() => files.TryLoad(Track, (SpeedClass)7, out _));
            Assert.Throws<ArgumentException>(() => files.Save(Track, SpeedClass.Fast, new GhostTrace()), "an empty ghost");
            Assert.Throws<ArgumentNullException>(() => files.Save(Track, SpeedClass.Fast, null));
        }
    }
}
