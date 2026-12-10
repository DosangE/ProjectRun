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
        public void ReplaceSegment_WithShiftEnabled_MovesEachEndOfShortcutsBaysAndOpenEdges()
        {
            TrackData data = TrackEditorOps.CreateDefaultOval("shift_more", "ShiftMore");
            data.Shortcuts.Add(new TrackDefinition.Shortcut(20f, 290f, 16f, 38f, 4f));
            data.Bays.Add(new TrackDefinition.Bay(230f, 280f, 6f, 15f, true));
            data.Bays.Add(TrackDefinition.Bay.Highway(120f, 160f, 8f, 25f));
            data.OpenEdges.Add(new TrackDefinition.OpenEdge(40f, 150f, false));

            // Segment 0 is Straight(100); expand it to 130 (+30 m).
            TrackEditorOps.ReplaceSegment(data, 0, TrackDefinition.Segment.Straight(130f), shiftFollowingElements: true);

            Assert.That(data.Shortcuts[0].FromS, Is.EqualTo(20f).Within(1e-3f), "A shortcut end inside segment 0 stays.");
            Assert.That(data.Shortcuts[0].ToS, Is.EqualTo(320f).Within(1e-3f), "A shortcut end after segment 0 shifts by +30.");
            Assert.That(data.Shortcuts[0].Straight, Is.EqualTo(38f), "The shortcut's shape is kept.");
            Assert.That(data.Bays[0].FromS, Is.EqualTo(260f).Within(1e-3f));
            Assert.That(data.Bays[0].ToS, Is.EqualTo(310f).Within(1e-3f));
            Assert.That(data.Bays[0].Left, Is.True);
            Assert.That(data.Bays[0].Taper, Is.EqualTo(15f));
            Assert.That(data.Bays[1].StraightDeck, Is.True, "A straight deck stays a straight deck.");
            Assert.That(data.Bays[1].Extension, Is.EqualTo(25f));
            Assert.That(data.Bays[1].FromS, Is.EqualTo(150f).Within(1e-3f));
            Assert.That(data.OpenEdges[0].FromS, Is.EqualTo(40f).Within(1e-3f));
            Assert.That(data.OpenEdges[0].ToS, Is.EqualTo(180f).Within(1e-3f));
        }

        [Test]
        public void TryFitShortcut_OnTheDefaultOval_LandsOnTheOppositeStraightAndValidates()
        {
            TrackData data = TrackEditorOps.CreateDefaultOval("fit_1", "Fit");
            // The oval: Straight(100) up +z, a right half turn of 35 m, Straight(100) back down 70 m to the right.
            Assert.That(TrackEditorOps.TryFitShortcut(data, 20f, 16f, 4f, out TrackDefinition.Shortcut fitted, out string error), Is.True, error);

            float expectedTo = 100f + Mathf.PI * 35f + 80f;
            Assert.That(fitted.FromS, Is.EqualTo(20f));
            Assert.That(fitted.ToS, Is.EqualTo(expectedTo).Within(0.05f), "It lands straight across, 80 m into the second straight.");
            Assert.That(fitted.Straight, Is.EqualTo(70f - 2f * 16f).Within(0.05f), "2 radius + straight spans the 70 m between the straights.");

            data.Shortcuts.Add(fitted);
            Assert.That(TrackDefinition.TryFromData(data, "fit_test", out TrackDefinition def, out string valError), Is.True, valError);
            made.Add(def);
        }

        [Test]
        public void ReplaceSegment_ShrinkThenRestore_NeverTurnsARangeInsideOut()
        {
            TrackData data = TrackEditorOps.CreateDefaultOval("shrink_back", "ShrinkBack");
            data.OpenEdges.Add(new TrackDefinition.OpenEdge(98f, 102f, false));

            TrackEditorOps.ReplaceSegment(data, 0, TrackDefinition.Segment.Straight(95f), shiftFollowingElements: true);
            Assert.That(data.OpenEdges[0].FromS, Is.EqualTo(95f).Within(1e-3f), "An end inside the removed stretch goes to the new end.");
            Assert.That(data.OpenEdges[0].ToS, Is.EqualTo(97f).Within(1e-3f), "An end past the old end moves back with it.");

            TrackEditorOps.ReplaceSegment(data, 0, TrackDefinition.Segment.Straight(100f), shiftFollowingElements: true);
            Assert.That(data.OpenEdges[0].FromS, Is.LessThan(data.OpenEdges[0].ToS), "The range keeps its order after the length is restored.");
        }

        [Test]
        public void FindOverlappingBay_FindsTheSameStretchOnTheSameSide_ButNotItselfOrTheOtherSide()
        {
            TrackData data = TrackEditorOps.CreateDefaultOval("bay_dup", "BayDup");
            var bay = new TrackDefinition.Bay(10f, 60f, 6f, 15f, false);
            data.Bays.Add(bay);

            Assert.That(TrackEditorOps.FindOverlappingBay(data, bay, -1), Is.EqualTo(0), "A second bay at the same place clashes.");
            Assert.That(TrackEditorOps.FindOverlappingBay(data, bay, 0), Is.EqualTo(-1), "A bay does not clash with itself.");
            Assert.That(TrackEditorOps.FindOverlappingBay(data, new TrackDefinition.Bay(10f, 60f, 6f, 15f, true), -1), Is.EqualTo(-1),
                "The other side is free.");
        }

        [Test]
        public void TryFitShortcut_ReturnRoadAtAnotherHeight_Fails()
        {
            // The road climbs through the half turn, so the straight coming back is metres above where the shortcut leaves:
            // on the ground plan it crosses, in 3D the shortcut would end in the air.
            TrackData draft = TrackEditorOps.CreateStarterDraft("fit_high", "FitHigh");
            draft.Segments.Clear();
            draft.Segments.Add(TrackDefinition.Segment.Straight(100f));
            draft.Segments.Add(TrackDefinition.Segment.Arc(35f, 180f, 0.15f));
            draft.Segments.Add(TrackDefinition.Segment.Straight(100f, 0.15f));

            Assert.That(TrackEditorOps.TryFitShortcut(draft, 20f, 16f, 4f, out _, out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
        }

        [Test]
        public void TryFitShortcut_NonPositiveRadius_Throws()
        {
            TrackData data = TrackEditorOps.CreateDefaultOval("fit_bad", "FitBad");
            Assert.Throws<System.ArgumentOutOfRangeException>(() => TrackEditorOps.TryFitShortcut(data, 20f, -16f, 4f, out _, out _));
        }

        [Test]
        public void Session_ReturnToEditor_KeepsTheHudLabelButVerifiesNoLaterFinish()
        {
            RunnerProfile runner = ScriptableObject.CreateInstance<RunnerProfile>();
            runner.name = "MakerReturnRunner";
            made.Add(runner);
            TrackData oval = TrackEditorOps.CreateDefaultOval("return_1", "Return");
            Assert.That(TrackDefinition.TryFromData(oval, null, out TrackDefinition def, out string error), Is.True, error);
            made.Add(def);
            var store = new CustomTrackFiles(Path.Combine(Path.GetTempPath(), "ProtoHarnessTests", "MakerSessionReturn"));
            TrackEditorSession.Enter(new TrackLook[0], runner, store, oval);
            TrackEditorSession.BeginTestDrive(oval, def, null, SpeedClass.Fast);

            TrackEditorSession.ReturnToEditor();
            Assert.That(TrackEditorSession.IsTestDrive, Is.True, "The race HUD still reads the test drive until the maker opens.");
            Assert.That(TrackEditorSession.MarkTestDriveFinished(), Is.False, "A finish after leaving verifies nothing.");
            Assert.That(TrackEditorOps.IsVerified(oval), Is.False);

            Assert.That(TrackEditorSession.TryTakeEditorEntry(out _, out _, out _, out _, out _), Is.True);
            Assert.That(TrackEditorSession.IsTestDrive, Is.False, "The maker taking the entry ends the test drive.");
        }

        [Test]
        public void TryFitShortcut_WithNoRoadComingBack_Fails()
        {
            TrackData draft = TrackEditorOps.CreateStarterDraft("fit_open", "FitOpen");
            Assert.That(TrackEditorOps.TryFitShortcut(draft, 10f, 16f, 4f, out _, out string error), Is.False);
            Assert.That(error, Is.Not.Empty);
        }

        [Test]
        public void TryApplyPolygon_ReplacesThePiecesWithAValidCircuit_AndRefusesTwoCorners()
        {
            TrackData data = TrackEditorOps.CreateStarterDraft("poly_1", "Poly");
            data.OpenCourse = true;
            var corners = new List<Vector2> { new Vector2(-60f, -100f), new Vector2(-60f, 100f), new Vector2(60f, 100f), new Vector2(60f, -100f) };
            var radii = new List<float> { 30f, 30f, 30f, 30f };

            Assert.That(TrackEditorOps.TryApplyPolygon(data, corners, radii, out string error), Is.True, error);
            Assert.That(data.OpenCourse, Is.False, "A polygon is a circuit.");
            Assert.That(TrackDefinition.TryFromData(data, "poly_test", out TrackDefinition def, out string valError), Is.True, valError);
            made.Add(def);

            int before = data.Segments.Count;
            Assert.That(TrackEditorOps.TryApplyPolygon(data, corners.GetRange(0, 2), radii.GetRange(0, 2), out string refused), Is.False);
            Assert.That(refused, Is.Not.Empty);
            Assert.That(data.Segments.Count, Is.EqualTo(before), "A refused polygon leaves the pieces as they were.");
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
