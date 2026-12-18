using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ProtoHarness.ChainRush.Flow
{
    // The signature on what the game keeps on the player's machine (best records, ghosts; later custom tracks): an
    // HMAC-SHA256 over a domain name and the bytes signed, both length-prefixed so that no two different (domain,
    // fields) read as the same bytes (docs/PROPOSAL_SECURITY.md 2-1, DECISIONS 2026-12-11 "보안 1단계"). It makes hand
    // edits fail, nothing more: the key is in the build, and whoever takes it from there can sign anything (S1 "어렵게
    // 만들기"). Callers write their fields with WriteString/WriteInt32 so that every signed record follows one rule.
    public static class RecordIntegrity
    {
        public const int TagBytes = 32;

        // The app key, kept as two halves XOR-ed together when it is used so that it is not one literal in the build.
        private static readonly byte[] KeyA =
        {
            0x5B, 0x91, 0x2E, 0xC7, 0x08, 0x7D, 0xE4, 0x33, 0xA6, 0x1F, 0x6C, 0xD2, 0x47, 0xB8, 0x95, 0x0A,
            0xF3, 0x29, 0x64, 0x8E, 0xC1, 0x57, 0x3B, 0xDA, 0x12, 0x7F, 0xA9, 0x46, 0xE0, 0x9C, 0x25, 0x6B,
        };
        private static readonly byte[] KeyB =
        {
            0xA2, 0x3C, 0xF7, 0x18, 0x6E, 0xD4, 0x09, 0x85, 0x51, 0xBA, 0xC3, 0x2F, 0x98, 0x04, 0x6D, 0xE7,
            0x1A, 0x8B, 0xD5, 0x40, 0x7C, 0xF2, 0x96, 0x2D, 0xB3, 0x68, 0x0E, 0xC9, 0x54, 0x31, 0xFA, 0x87,
        };

        // The tag of this game's key over the domain and the payload.
        public static byte[] ComputeTag(string domain, byte[] payload)
        {
            byte[] key = AppKey();
            try
            {
                return ComputeTag(key, domain, payload);
            }
            finally
            {
                Array.Clear(key, 0, key.Length);
            }
        }

        // The same with a key of the caller's (tests): the app key is never handed out.
        public static byte[] ComputeTag(byte[] key, string domain, byte[] payload)
        {
            if (key == null) throw new ArgumentNullException(nameof(key));
            if (key.Length == 0) throw new ArgumentException("A key is required.", nameof(key));
            if (string.IsNullOrEmpty(domain)) throw new ArgumentException("A domain is required.", nameof(domain));
            if (payload == null) throw new ArgumentNullException(nameof(payload));
            using var stream = new MemoryStream(8 + domain.Length + payload.Length);
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                WriteString(writer, domain);
                WriteInt32(writer, payload.Length);
                writer.Write(payload);
            }
            using var hmac = new HMACSHA256(key);
            return hmac.ComputeHash(stream.GetBuffer(), 0, (int)stream.Length);
        }

        // Compares two tags in a time that does not depend on where they differ. Anything but two TagBytes-long tags is
        // unequal.
        public static bool EqualsConstantTime(byte[] expected, byte[] actual)
        {
            if (expected == null || actual == null) return false;
            if (expected.Length != TagBytes || actual.Length != TagBytes) return false;
            int diff = 0;
            for (int i = 0; i < TagBytes; i++) diff |= expected[i] ^ actual[i];
            return diff == 0;
        }

        // A string as its UTF-8 byte count (four bytes, little-endian) and then those bytes. Null is refused: an empty
        // field is written as an empty string.
        public static void WriteString(BinaryWriter writer, string value)
        {
            if (writer == null) throw new ArgumentNullException(nameof(writer));
            if (value == null) throw new ArgumentNullException(nameof(value));
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            WriteInt32(writer, bytes.Length);
            writer.Write(bytes);
        }

        // Four bytes, little-endian (BinaryWriter writes little-endian on every platform).
        public static void WriteInt32(BinaryWriter writer, int value)
        {
            if (writer == null) throw new ArgumentNullException(nameof(writer));
            writer.Write(value);
        }

        private static byte[] AppKey()
        {
            var key = new byte[TagBytes];
            for (int i = 0; i < TagBytes; i++) key[i] = (byte)(KeyA[i] ^ KeyB[i]);
            return key;
        }
    }
}
