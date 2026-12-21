using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Track;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProtoHarness.Tests.EditMode
{
    // The game's custom track files (circuit maker 2-A, docs/PROPOSAL_CIRCUIT_MAKER_2.md): what the lobby lists, read
    // from a folder of the tests' own so the player's tracks are never touched.
    public sealed class CustomTrackFilesTests
    {
        private static readonly string Folder = Path.Combine(Path.GetTempPath(), "ProtoHarnessTests", "CustomTracks");

        private CustomTrackFiles files;
        private readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            files = new CustomTrackFiles(Folder);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object o in made)
                if (o != null) UnityEngine.Object.DestroyImmediate(o);
            made.Clear();
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        }

        // A closed track that passes TryValidate: the 40 m ring, as text.
        private TrackData RingData(string id, string title = "Ring")
        {
            TrackDefinition ring = TrackDefinition.Ring("ring", 40f);
            made.Add(ring);
            return TrackCodec.FromDefinition(ring, id, title);
        }

        private List<CustomTrackFiles.Entry> List()
        {
            List<CustomTrackFiles.Entry> entries = files.List();
            foreach (CustomTrackFiles.Entry entry in entries)
                if (entry.Definition != null) made.Add(entry.Definition);
            return entries;
        }

        [Test]
        public void List_WithNoFolder_IsEmpty()
        {
            Assert.That(Directory.Exists(Folder), Is.False);
            Assert.That(List(), Is.Empty);
        }

        [Test]
        public void Save_ThenList_ReadsTheTrackUnderItsRecordKey()
        {
            TrackData data = RingData("ring-a", "RING A");
            string path = files.Save(data);
            Assert.That(path, Is.EqualTo(Path.Combine(Folder, "ring-a.json")));
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries.Count, Is.EqualTo(1));
            CustomTrackFiles.Entry entry = entries[0];
            Assert.That(entry.Problem, Is.Empty);
            Assert.That(entry.Title, Is.EqualTo("RING A"));
            Assert.That(entry.Definition, Is.Not.Null);
            Assert.That(entry.Definition.name, Is.EqualTo(TrackHash.CustomKey("ring-a", TrackHash.Compute(data))));
            Assert.That(entry.Verified, Is.False, "Not finished by its author.");
        }

        [Test]
        public void List_IsVerified_OnlyWhenTheVerifiedHashIsThisContents()
        {
            TrackData current = RingData("current");
            current.AuthorVerified = true;
            current.VerifiedHash = TrackHash.ToHex(TrackHash.Compute(current));
            files.Save(current);
            TrackData stale = RingData("stale");
            stale.AuthorVerified = true;
            stale.VerifiedHash = "0123456789abcdef";
            files.Save(stale);
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries.Count, Is.EqualTo(2));
            Assert.That(entries[0].Data.Id, Is.EqualTo("current"));
            Assert.That(entries[0].Verified, Is.True);
            Assert.That(entries[1].Data.Id, Is.EqualTo("stale"));
            Assert.That(entries[1].Verified, Is.False, "Changed after it was finished.");
            Assert.That(entries[1].Problem, Is.Empty, "Still races, for time attack.");
        }

        [Test]
        public void List_AFileThatDoesNotRead_IsListedWithItsProblemAndLogged()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "broken.json"), "not a track");
            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*broken\\.json cannot race"));
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries.Count, Is.EqualTo(1));
            Assert.That(entries[0].Definition, Is.Null);
            Assert.That(entries[0].Data, Is.Null);
            Assert.That(entries[0].Problem, Is.Not.Empty);
            Assert.That(entries[0].Title, Is.EqualTo("broken.json"));
        }

        [Test]
        public void List_AFileNamedOtherThanItsId_IsListedWithItsProblem()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "renamed.json"), TrackCodec.ToJson(RingData("ring-a")));
            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*renamed\\.json cannot race"));
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries[0].Definition, Is.Null);
            Assert.That(entries[0].Problem, Does.Contain("ring-a"));
        }

        [Test]
        public void List_ATrackThatDoesNotValidate_IsListedWithItsProblem()
        {
            files.Save(TrackData.NewDraft("draft", "Draft"));
            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*draft\\.json cannot race"));
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries[0].Definition, Is.Null);
            Assert.That(entries[0].Data, Is.Not.Null);
            Assert.That(entries[0].Title, Is.EqualTo("Draft"));
            Assert.That(entries[0].Problem, Does.StartWith("트랙 검증 실패"));
        }

        // Codex review 2026-12-10: a track that validates but has more anchors than the race scene's pool would be refused
        // by the race (CircuitRace); it is listed as one that cannot race, not offered.
        [Test]
        public void List_ATrackTheRaceSceneRefuses_IsListedWithItsProblem()
        {
            var stadium = UnityEditor.AssetDatabase.LoadAssetAtPath<TrackDefinition>("Assets/_Project/Data/Circuit_Stadium.asset");
            Assert.That(stadium, Is.Not.Null);
            Assert.That(stadium.Anchors.Count, Is.EqualTo(1), "The stadium's one anchor is copied past the pool.");
            TrackData data = TrackCodec.FromDefinition(stadium, "many-anchors", "Many");
            while (data.Anchors.Count <= TrackReport.SceneAnchorPool) data.Anchors.Add(data.Anchors[0]);
            files.Save(data);
            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*many-anchors\\.json cannot race"));
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries[0].Definition, Is.Null);
            Assert.That(entries[0].Problem, Does.StartWith("레이스 씬이 받지 않는 트랙"));
        }

        [Test]
        public void Save_Again_ReplacesTheFileAndLeavesNoTemporary()
        {
            files.Save(RingData("ring-a", "FIRST"));
            files.Save(RingData("ring-a", "SECOND"));
            Assert.That(Directory.GetFiles(Folder), Is.EquivalentTo(new[]
            {
                Path.Combine(Folder, "ring-a.json"),
                Path.Combine(Folder, "ring-a.json" + CustomTrackFiles.SignatureExtension),
            }));
            Assert.That(List()[0].Title, Is.EqualTo("SECOND"));
        }

        // Codex review 2026-12-10: on a case-blind file system the old name would stay and List would refuse the file.
        [Test]
        public void Save_AnIdDifferingOnlyInCase_IsRefusedAndKeepsTheOldFile()
        {
            files.Save(RingData("ring", "OLD"));
            Assert.Throws<InvalidOperationException>(() => files.Save(RingData("Ring", "NEW")));
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries.Count, Is.EqualTo(1));
            Assert.That(entries[0].Data.Id, Is.EqualTo("ring"));
            Assert.That(entries[0].Title, Is.EqualTo("OLD"));
        }

        [Test]
        public void List_IsInFileNameOrder_AndDeleteRemovesOne()
        {
            files.Save(RingData("b-track"));
            files.Save(RingData("a-track"));
            files.Save(RingData("c-track"));
            files.Delete("b-track");
            files.Delete("not-there");
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries.Count, Is.EqualTo(2));
            Assert.That(entries[0].Data.Id, Is.EqualTo("a-track"));
            Assert.That(entries[1].Data.Id, Is.EqualTo("c-track"));
        }

        [Test]
        public void PathOf_AnIdThatCannotNameAFile_Throws()
        {
            Assert.Throws<ArgumentException>(() => files.PathOf("../escape"));
            Assert.Throws<ArgumentException>(() => files.PathOf(""));
            Assert.Throws<ArgumentException>(() => new CustomTrackFiles(""));
        }

        [Test]
        public void DeleteFile_DeletesOnlyExactFile_AndRejectsTraversal()
        {
            files.Save(RingData("oval", "Real Oval"));
            string mismatched = Path.Combine(Folder, "copy.json");
            File.WriteAllText(mismatched, TrackCodec.ToJson(RingData("oval", "Copy")));

            files.DeleteFile("copy.json");

            Assert.That(File.Exists(mismatched), Is.False, "Exact listed file is removed.");
            Assert.That(File.Exists(files.PathOf("oval")), Is.True, "Real oval.json with the same embedded id stays.");
            Assert.Throws<ArgumentException>(() => files.DeleteFile("../escape.json"));
            Assert.Throws<ArgumentException>(() => files.DeleteFile("sub/a.json"));
            Assert.Throws<ArgumentException>(() => files.DeleteFile("oval.txt"));
            Assert.Throws<ArgumentException>(() => files.DeleteFile(""));
        }

        [Test]
        public void Save_WritesSignatureFile_AndTamperedJsonOrSignatureDowngradesLoudly()
        {
            TrackData data = RingData("signed-ring", "SIGNED");
            data.AuthorVerified = true;
            data.VerifiedHash = TrackHash.ToHex(TrackHash.Compute(data));
            string jsonPath = files.Save(data);
            string sigPath = jsonPath + CustomTrackFiles.SignatureExtension;
            Assert.That(File.Exists(sigPath), Is.True);
            Assert.That(File.ReadAllBytes(sigPath).Length, Is.EqualTo(RecordIntegrity.TagBytes));

            List<CustomTrackFiles.Entry> clean = List();
            Assert.That(clean.Count, Is.EqualTo(1));
            Assert.That(clean[0].Problem, Is.Empty);
            Assert.That(clean[0].Verified, Is.True);
            Assert.That(clean[0].Data.AuthorVerified, Is.True);

            // Flip 1 byte in JSON (title text): still valid JSON and same TrackHash, but HMAC fails.
            byte[] original = File.ReadAllBytes(jsonPath);
            byte[] edited = (byte[])original.Clone();
            int idx = Array.IndexOf(edited, (byte)'S');
            Assert.That(idx, Is.GreaterThanOrEqualTo(0));
            edited[idx] = (byte)'X';
            File.WriteAllBytes(jsonPath, edited);

            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*signed-ring\\.json does not match its signature"));
            List<CustomTrackFiles.Entry> tampered = List();
            Assert.That(tampered.Count, Is.EqualTo(1));
            Assert.That(tampered[0].Problem, Is.Empty, "Downgraded to unverified, not locked.");
            Assert.That(tampered[0].Verified, Is.False);
            Assert.That(tampered[0].Data.AuthorVerified, Is.False, "Verification fields cleared in memory.");
            Assert.That(tampered[0].Data.VerifiedHash, Is.Empty);

            // Restore JSON, then test bad signature lengths (short and > 32 bytes) and deleted .sig.
            File.WriteAllBytes(jsonPath, original);
            File.WriteAllBytes(sigPath, new byte[16]);
            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*signed-ring\\.json has a signature that is not 32 bytes"));
            Assert.That(List()[0].Verified, Is.False);

            File.WriteAllBytes(sigPath, new byte[40]);
            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*signed-ring\\.json has a signature that is not 32 bytes"));
            Assert.That(List()[0].Verified, Is.False);

            File.Delete(sigPath);
            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*signed-ring\\.json has no signature"));
            List<CustomTrackFiles.Entry> unsignedClaim = List();
            Assert.That(unsignedClaim[0].Problem, Is.Empty);
            Assert.That(unsignedClaim[0].Verified, Is.False);
            Assert.That(unsignedClaim[0].Data.AuthorVerified, Is.False);
        }

        [Test]
        public void List_SignatureCopiedFromAnotherFile_IsRefusedLoudly()
        {
            TrackData a = RingData("track-a", "A");
            a.AuthorVerified = true;
            a.VerifiedHash = TrackHash.ToHex(TrackHash.Compute(a));
            string pathA = files.Save(a);
            TrackData b = RingData("track-b", "B");
            b.AuthorVerified = true;
            b.VerifiedHash = TrackHash.ToHex(TrackHash.Compute(b));
            string pathB = files.Save(b);

            File.Copy(pathA + CustomTrackFiles.SignatureExtension, pathB + CustomTrackFiles.SignatureExtension, true);

            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*track-b\\.json does not match its signature"));
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries[0].Verified, Is.True);
            Assert.That(entries[1].Verified, Is.False);
            Assert.That(entries[1].Data.AuthorVerified, Is.False);
        }

        [Test]
        public void List_UnsignedUnverifiedJson_AndBomJson_AreAcceptedWithoutError()
        {
            Directory.CreateDirectory(Folder);
            TrackData hand = RingData("hand-made", "Hand Made");
            string path = Path.Combine(Folder, "hand-made.json");
            File.WriteAllText(path, TrackCodec.ToJson(hand), new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries.Count, Is.EqualTo(1));
            Assert.That(entries[0].Problem, Is.Empty);
            Assert.That(entries[0].Verified, Is.False);
            Assert.That(entries[0].Title, Is.EqualTo("Hand Made"));
        }

        [Test]
        public void DeleteAndDeleteFile_RemoveSignatureCompanionToo()
        {
            string p1 = files.Save(RingData("del-one"));
            string p2 = files.Save(RingData("del-two"));
            Assert.That(File.Exists(p1 + CustomTrackFiles.SignatureExtension), Is.True);
            Assert.That(File.Exists(p2 + CustomTrackFiles.SignatureExtension), Is.True);

            files.Delete("del-one");
            files.DeleteFile("del-two.json");

            Assert.That(File.Exists(p1), Is.False);
            Assert.That(File.Exists(p1 + CustomTrackFiles.SignatureExtension), Is.False);
            Assert.That(File.Exists(p2), Is.False);
            Assert.That(File.Exists(p2 + CustomTrackFiles.SignatureExtension), Is.False);
        }

        [Test]
        public void List_BrokenUnsignedFiles_ClearVerificationFields_SoResavingCannotLaunderThem()
        {
            Directory.CreateDirectory(Folder);
            // Case 1: filename mismatch (Broken row with non-null Data) claiming verified.
            TrackData forgedMismatch = RingData("forged-id", "Forged");
            forgedMismatch.AuthorVerified = true;
            forgedMismatch.VerifiedHash = TrackHash.ToHex(TrackHash.Compute(forgedMismatch));
            File.WriteAllText(Path.Combine(Folder, "mismatch.json"), TrackCodec.ToJson(forgedMismatch));

            // Case 2: invalid draft (Broken row with non-null Data) claiming verified.
            TrackData forgedInvalid = TrackData.NewDraft("forged-draft", "Bad Draft");
            forgedInvalid.AuthorVerified = true;
            forgedInvalid.VerifiedHash = TrackHash.ToHex(TrackHash.Compute(forgedInvalid));
            File.WriteAllText(Path.Combine(Folder, "forged-draft.json"), TrackCodec.ToJson(forgedInvalid));

            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*forged-draft\\.json cannot race"));
            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*mismatch\\.json cannot race"));
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries.Count, Is.EqualTo(2));
            foreach (CustomTrackFiles.Entry entry in entries)
            {
                Assert.That(entry.Definition, Is.Null);
                Assert.That(entry.Data, Is.Not.Null);
                Assert.That(entry.Verified, Is.False);
                Assert.That(entry.Data.AuthorVerified, Is.False, "Broken unsigned entry must strip AuthorVerified.");
                Assert.That(entry.Data.VerifiedHash, Is.Empty, "Broken unsigned entry must strip VerifiedHash.");
            }

            // Re-saving the Data returned from the mismatched Broken row must NOT produce a verified entry.
            CustomTrackFiles.Entry mismatchEntry = entries.Find(e => e.FileName == "mismatch.json");
            files.Save(mismatchEntry.Data);
            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*forged-draft\\.json cannot race"));
            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*mismatch\\.json cannot race"));
            CustomTrackFiles.Entry resaved = List().Find(e => e.FileName == "forged-id.json");
            Assert.That(resaved.Problem, Is.Empty);
            Assert.That(resaved.Verified, Is.False, "Re-saving stripped data cannot launder verification.");
        }

        [Test]
        public void List_FileExceedingMaxJsonBytes_IsRejectedAsBroken()
        {
            Directory.CreateDirectory(Folder);
            string hugePath = Path.Combine(Folder, "huge.json");
            File.WriteAllBytes(hugePath, new byte[CustomTrackFiles.MaxJsonBytes + 1]);

            LogAssert.Expect(LogType.Error, new Regex("CustomTrackFiles: .*huge\\.json cannot race"));
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries.Count, Is.EqualTo(1));
            Assert.That(entries[0].Definition, Is.Null);
            Assert.That(entries[0].Data, Is.Null);
            Assert.That(entries[0].Problem, Does.Contain("상한"));
        }

        [Test]
        public void Save_OversizedTrack_ThrowsAndKeepsPreviousJsonAndSignatureIntact()
        {
            TrackData original = RingData("ring-keep", "Original");
            original.AuthorVerified = true;
            original.VerifiedHash = TrackHash.ToHex(TrackHash.Compute(original));
            string jsonPath = files.Save(original);
            string sigPath = jsonPath + CustomTrackFiles.SignatureExtension;
            byte[] beforeJson = File.ReadAllBytes(jsonPath);
            byte[] beforeSig = File.ReadAllBytes(sigPath);

            TrackData oversized = RingData("ring-keep", new string('A', CustomTrackFiles.MaxJsonBytes + 1024));
            Assert.Throws<InvalidOperationException>(() => files.Save(oversized));

            Assert.That(File.ReadAllBytes(jsonPath), Is.EqualTo(beforeJson), "Existing JSON must stay intact.");
            Assert.That(File.ReadAllBytes(sigPath), Is.EqualTo(beforeSig), "Existing signature must stay intact.");
            Assert.That(Directory.GetFiles(Folder), Is.EquivalentTo(new[] { jsonPath, sigPath }), "No temporary files left behind.");
            List<CustomTrackFiles.Entry> entries = List();
            Assert.That(entries.Count, Is.EqualTo(1));
            Assert.That(entries[0].Problem, Is.Empty);
            Assert.That(entries[0].Verified, Is.True);
            Assert.That(entries[0].Title, Is.EqualTo("Original"));
        }
    }
}
