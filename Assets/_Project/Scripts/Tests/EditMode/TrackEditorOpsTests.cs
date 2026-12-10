using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProtoHarness.ChainRush;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Flow.Maker;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.Tests.EditMode
{
    // Pure editing operations and session verification state for the in-game track maker (2-B).
    public sealed class TrackEditorOpsTests
    {
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            TrackEditorSession.Clear();
            RaceLaunch.Clear();
            foreach (Object o in made)
                if (o != null) Object.DestroyImmediate(o);
            made.Clear();
        }

        [Test]
        public void CreateDefaultOval_ValidatesAndIsLaunchReady()
        {
            TrackData oval = TrackEditorOps.CreateDefaultOval("oval_1", "Oval One");
            Assert.That(TrackDefinition.TryFromData(oval, "oval_test", out TrackDefinition def, out string error), Is.True, error);
            made.Add(def);
            Assert.That(TrackReport.IsLaunchReady(def, out string reason), Is.True, reason);
            Assert.That(TrackEditorOps.IsVerified(oval), Is.False);
        }

        [Test]
        public void ReplaceSegment_WithShiftEnabled_MovesFollowingAnchorsAndPoles()
        {
            TrackData data = TrackEditorOps.CreateDefaultOval("shift_test", "Shift");
            data.Poles.Add(new TrackDefinition.Pole(50f, 0f, 12f));
            data.Poles.Add(new TrackDefinition.Pole(150f, 0f, 12f));
            data.Anchors.Add(new TrackDefinition.Anchor(120f, 0f, 6f));

            // Segment 0 is Straight(100); expand it to 130 (+30 m).
            TrackEditorOps.ReplaceSegment(data, 0, TrackDefinition.Segment.Straight(130f), shiftFollowingElements: true);

            Assert.That(data.Poles[0].S, Is.EqualTo(50f).Within(1e-3f), "Pole inside segment 0 stays.");
            Assert.That(data.Poles[1].S, Is.EqualTo(180f).Within(1e-3f), "Pole after segment 0 shifts by +30.");
            Assert.That(data.Anchors[0].S, Is.EqualTo(150f).Within(1e-3f), "Anchor after segment 0 shifts by +30.");
        }

        [Test]
        public void InsertAndRemoveSegment_WithShiftEnabled_AdjustFollowingElements()
        {
            TrackData data = TrackEditorOps.CreateDefaultOval("ins_rem", "InsertRemove");
            data.Poles.Add(new TrackDefinition.Pole(120f, 0f, 10f));

            TrackEditorOps.InsertSegment(data, 1, TrackDefinition.Segment.Straight(25f), shiftFollowingElements: true);
            Assert.That(data.Poles[0].S, Is.EqualTo(145f).Within(1e-3f));

            TrackEditorOps.RemoveSegment(data, 1, shiftFollowingElements: true);
            Assert.That(data.Poles[0].S, Is.EqualTo(120f).Within(1e-3f));
        }

        [Test]
        public void MoveSegment_SwapsAdjacentAndRejectsOutOfBounds()
        {
            TrackData data = TrackEditorOps.CreateDefaultOval("move_test", "Move");
            Assert.That(TrackEditorOps.MoveSegment(data, 0, -1), Is.False);
            Assert.That(TrackEditorOps.MoveSegment(data, 0, 1), Is.True);
            Assert.That(data.Segments[0].IsArc, Is.True);
            Assert.That(data.Segments[1].IsArc, Is.False);
        }

        [Test]
        public void ApplyClosure_ClosesOpenDraftIntoValidTrack()
        {
            TrackData draft = TrackEditorOps.CreateStarterDraft("open_1", "Open");
            draft.Segments.Add(TrackDefinition.Segment.Arc(35f, 180f));
            draft.Segments.Add(TrackDefinition.Segment.Straight(30f));

            Assert.That(TrackEditorOps.ApplyClosure(draft, TrackClosureSolver.DefaultRadius, out int added, out string error), Is.True, error);
            Assert.That(added, Is.GreaterThan(0));
            Assert.That(TrackDefinition.TryFromData(draft, "closed_test", out TrackDefinition def, out string valError), Is.True, valError);
            made.Add(def);
        }

        [Test]
        public void TryBuildOpenCenterline_BuildsUnclosedDraftForWireframePreview()
        {
            TrackData draft = TrackEditorOps.CreateStarterDraft("wire_1", "Wire");
            Assert.That(TrackEditorOps.TryBuildOpenCenterline(draft, out Centerline line, out string error), Is.True, error);
            Assert.That(line.EndS, Is.EqualTo(30d).Within(1e-3d));
        }

        [Test]
        public void Session_MarkTestDriveFinished_VerifiesExactHashAndInvalidatesOnEdit()
        {
            RunnerProfile runner = ScriptableObject.CreateInstance<RunnerProfile>();
            runner.name = "MakerTestRunner";
            made.Add(runner);

            TrackData oval = TrackEditorOps.CreateDefaultOval("verify_1", "Verify");
            Assert.That(TrackDefinition.TryFromData(oval, null, out TrackDefinition def, out string error), Is.True, error);
            made.Add(def);

            var store = new CustomTrackFiles(Path.Combine(Path.GetTempPath(), "ProtoHarnessTests", "MakerSessionEdit"));
            TrackEditorSession.Enter(new TrackLook[0], runner, store, oval);
            TrackEditorSession.BeginTestDrive(oval, def, null, SpeedClass.Fast);

            Assert.That(TrackEditorSession.IsTestDrive, Is.True);
            Assert.That(TrackEditorSession.MarkTestDriveFinished(), Is.True);
            Assert.That(TrackEditorOps.IsVerified(oval), Is.True);

            // Editing the geometry changes the hash, so IsVerified immediately becomes false.
            TrackEditorOps.ReplaceSegment(oval, 0, TrackDefinition.Segment.Straight(110f), shiftFollowingElements: false);
            Assert.That(TrackEditorOps.IsVerified(oval), Is.False);
        }
    }
}
