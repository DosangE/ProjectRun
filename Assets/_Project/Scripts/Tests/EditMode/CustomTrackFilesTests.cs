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
            Assert.That(Directory.GetFiles(Folder), Is.EquivalentTo(new[] { Path.Combine(Folder, "ring-a.json") }));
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
    }
}
