using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using ProtoHarness.ChainRush.Flow;

namespace ProtoHarness.Tests.EditMode
{
    // The signature on what the game keeps (docs/PROPOSAL_SECURITY.md 2-1, DECISIONS 2026-12-11 "보안 1단계"): HMAC-SHA256
    // over a length-prefixed domain and payload, so fields cannot slide into each other and domains do not mix.
    public sealed class RecordIntegrityTests
    {
        private static readonly byte[] Key = Encoding.ASCII.GetBytes("a test key, not the game's");

        private static byte[] Fields(params string[] values)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream))
                foreach (string value in values) RecordIntegrity.WriteString(writer, value);
            return stream.ToArray();
        }

        [Test]
        public void ComputeTag_IsTheHmacOfTheLengthPrefixedDomainAndPayload()
        {
            byte[] payload = { 1, 2, 3 };
            // "dom" as 3 then its bytes, the payload as 3 then its bytes: the format this signs, written out by hand.
            byte[] framed = { 3, 0, 0, 0, (byte)'d', (byte)'o', (byte)'m', 3, 0, 0, 0, 1, 2, 3 };
            byte[] expected;
            using (var hmac = new HMACSHA256(Key)) expected = hmac.ComputeHash(framed);
            Assert.That(RecordIntegrity.ComputeTag(Key, "dom", payload), Is.EqualTo(expected));
            Assert.That(expected.Length, Is.EqualTo(RecordIntegrity.TagBytes));
        }

        [Test]
        public void ComputeTag_AnyInputChanged_ChangesTheTag()
        {
            byte[] payload = Fields("Circuit_Stadium");
            byte[] tag = RecordIntegrity.ComputeTag(Key, "PH.Test", payload);
            Assert.That(RecordIntegrity.ComputeTag(Key, "PH.Test", payload), Is.EqualTo(tag), "Same inputs, same tag.");
            Assert.That(RecordIntegrity.ComputeTag(Key, "PH.Other", payload), Is.Not.EqualTo(tag), "Another domain.");
            Assert.That(RecordIntegrity.ComputeTag(Key, "PH.Test", Fields("Circuit_Skyway")), Is.Not.EqualTo(tag), "Another payload.");
            Assert.That(RecordIntegrity.ComputeTag(Encoding.ASCII.GetBytes("another key"), "PH.Test", payload), Is.Not.EqualTo(tag), "Another key.");
            Assert.That(RecordIntegrity.ComputeTag("PH.Test", payload), Is.Not.EqualTo(tag), "The game's key is not the test's.");
            Assert.That(RecordIntegrity.ComputeTag("PH.Test", payload), Is.EqualTo(RecordIntegrity.ComputeTag("PH.Test", payload)), "The game's key is the same each time.");
        }

        [Test]
        public void WriteString_LengthPrefix_KeepsFieldBoundariesApart()
        {
            byte[] first = Fields("a.b", "c");
            byte[] second = Fields("a", "b.c");
            Assert.That(first, Is.Not.EqualTo(second));
            Assert.That(RecordIntegrity.ComputeTag(Key, "PH.Test", first), Is.Not.EqualTo(RecordIntegrity.ComputeTag(Key, "PH.Test", second)));
            Assert.That(Fields("한"), Is.EqualTo(new byte[] { 3, 0, 0, 0, 0xED, 0x95, 0x9C }), "UTF-8 byte count, little-endian, then the bytes.");
        }

        [Test]
        public void EqualsConstantTime_OnlyTwoEqualTagsAreEqual()
        {
            byte[] tag = RecordIntegrity.ComputeTag(Key, "PH.Test", new byte[] { 7 });
            Assert.That(RecordIntegrity.EqualsConstantTime(tag, (byte[])tag.Clone()), Is.True);
            byte[] flipped = (byte[])tag.Clone();
            flipped[RecordIntegrity.TagBytes - 1] ^= 1;
            Assert.That(RecordIntegrity.EqualsConstantTime(tag, flipped), Is.False, "One bit off.");
            Assert.That(RecordIntegrity.EqualsConstantTime(tag, new byte[31]), Is.False, "Too short.");
            Assert.That(RecordIntegrity.EqualsConstantTime(new byte[33], new byte[33]), Is.False, "Not a tag's length.");
            Assert.That(RecordIntegrity.EqualsConstantTime(tag, null), Is.False);
            Assert.That(RecordIntegrity.EqualsConstantTime(null, tag), Is.False);
        }

        [Test]
        public void Arguments_Invalid_Throw()
        {
            Assert.Throws<ArgumentNullException>(() => RecordIntegrity.ComputeTag(null, "PH.Test", new byte[0]));
            Assert.Throws<ArgumentException>(() => RecordIntegrity.ComputeTag(new byte[0], "PH.Test", new byte[0]));
            Assert.Throws<ArgumentException>(() => RecordIntegrity.ComputeTag(Key, "", new byte[0]));
            Assert.Throws<ArgumentNullException>(() => RecordIntegrity.ComputeTag(Key, "PH.Test", null));
            Assert.Throws<ArgumentException>(() => RecordIntegrity.ComputeTag("", new byte[0]));
            using var writer = new BinaryWriter(new MemoryStream());
            Assert.Throws<ArgumentNullException>(() => RecordIntegrity.WriteString(writer, null));
            Assert.Throws<ArgumentNullException>(() => RecordIntegrity.WriteString(null, "a"));
            Assert.Throws<ArgumentNullException>(() => RecordIntegrity.WriteInt32(null, 1));
        }
    }
}
