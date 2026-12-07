using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.Tests.EditMode
{
    public sealed class CenterlineTests
    {
        private const float Tolerance = 1e-4f;

        [TestCase(false)]
        [TestCase(true)]
        public void Centerline_OpenCourseEnds_ExtendTheirOwnTangentsWithoutWrapping(bool focused)
        {
            var line = new Centerline(new Vector3(0f, 20f, 0f), 0f);
            line.AppendStraight(60f, -0.2f);
            line.AppendArc(30f, 90f, 0f);
            line.AppendStraight(40f, 0f);
            foreach (double s in new[] { -8d, line.EndS + 8d })
            {
                if (focused) line.SetFocus(s);
                TrackFrame frame = line.FrameAt(s);
                TrackCoord projected = line.Project(frame.Position + frame.Right * 2f + Vector3.up * 3f);
                Assert.That(frame.S, Is.EqualTo(s).Within(1e-4));
                Assert.That(projected.S, Is.EqualTo(s).Within(1e-4));
                Assert.That(projected.D, Is.EqualTo(2f).Within(1e-4));
                Assert.That(projected.H, Is.EqualTo(3f).Within(1e-4));
                Assert.That(line.Frame(frame.Position).S, Is.EqualTo(s).Within(1e-4));
            }
        }

        private static Centerline StraightAlongZ(float length)
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(length);
            return line;
        }

        [Test]
        public void Project_AlongPlusZ_MatchesWorldAxesExactly()
        {
            Centerline line = StraightAlongZ(496f);
            TrackCoord coord = line.Project(new Vector3(-2.75f, 1.3f, 123.456f));
            Assert.That(coord.S, Is.EqualTo((double)123.456f));
            Assert.That(coord.D, Is.EqualTo(-2.75f));
            Assert.That(coord.H, Is.EqualTo(1.3f));
        }

        [Test]
        public void Frame_AlongPlusZ_HasWorldAxesExactly()
        {
            TrackFrame frame = StraightAlongZ(100f).Frame(new Vector3(3f, 2f, 40f));
            Assert.That(frame.Forward, Is.EqualTo(Vector3.forward));
            Assert.That(frame.Right, Is.EqualTo(Vector3.right));
            Assert.That(frame.Position, Is.EqualTo(new Vector3(0f, 0f, 40f)));
            Assert.That(frame.S, Is.EqualTo(40d));
        }

        [Test]
        public void TransformDirection_AlongPlusZ_ReturnsSameVector()
        {
            TrackFrame frame = StraightAlongZ(100f).FrameAt(10d);
            var local = new Vector3(0.3f, -7.1f, 12.9f);
            Assert.That(frame.TransformDirection(local), Is.EqualTo(local));
            Assert.That(frame.InverseTransformDirection(local), Is.EqualTo(local));
        }

        [Test]
        public void Project_YawNinety_ForwardIsPlusXAndRightIsMinusZ()
        {
            var line = new Centerline(new Vector3(10f, 0f, 5f), 90f);
            line.AppendStraight(50f);
            TrackCoord coord = line.Project(new Vector3(30f, 2f, 1f));
            Assert.That(coord.S, Is.EqualTo(20d).Within(Tolerance));
            Assert.That(coord.D, Is.EqualTo(4f).Within(Tolerance));
            Assert.That(coord.H, Is.EqualTo(2f).Within(Tolerance));
        }

        [Test]
        public void TransformPoint_YawNinety_RoundTripsThroughInverse()
        {
            var line = new Centerline(new Vector3(10f, 0f, 5f), 90f);
            line.AppendStraight(50f);
            TrackFrame frame = line.FrameAt(12d);
            var local = new Vector3(-1.5f, 2.5f, 3f);
            Vector3 world = frame.TransformPoint(local);
            Assert.That(Vector3.Distance(frame.InverseTransformPoint(world), local), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(world, new Vector3(25f, 2.5f, 6.5f)), Is.LessThan(Tolerance));
        }

        [Test]
        public void Project_BeforeStartAndPastEnd_ExtendsAlongEndTangents()
        {
            Centerline line = StraightAlongZ(56f);
            line.AppendStraight(56f);
            Assert.That(line.Project(new Vector3(0f, 0f, -8f)).S, Is.EqualTo(-8d).Within(Tolerance));
            Assert.That(line.Project(new Vector3(0f, 0f, 130f)).S, Is.EqualTo(130d).Within(Tolerance));
        }

        [Test]
        public void AppendStraight_SecondPiece_ContinuesFromFirstEnd()
        {
            Centerline line = StraightAlongZ(56f);
            line.AppendStraight(56f);
            Assert.That(line.PieceCount, Is.EqualTo(2));
            Assert.That(line.EndS, Is.EqualTo(112d));
            TrackFrame frame = line.FrameAt(84d);
            Assert.That(frame.Position, Is.EqualTo(new Vector3(0f, 0f, 84f)));
            Assert.That(line.Project(new Vector3(0f, 0f, 84f)).S, Is.EqualTo(84d).Within(Tolerance));
        }

        [Test]
        public void TrimBefore_PassedPieces_KeepsSAndDropsThem()
        {
            Centerline line = StraightAlongZ(56f);
            line.AppendStraight(56f);
            line.AppendStraight(56f);
            line.TrimBefore(120d);
            Assert.That(line.PieceCount, Is.EqualTo(1));
            Assert.That(line.StartS, Is.EqualTo(112d));
            Assert.That(line.Project(new Vector3(0f, 0f, 150f)).S, Is.EqualTo(150d).Within(Tolerance));
        }

        [Test]
        public void TrimBefore_PastEverything_KeepsLastPiece()
        {
            Centerline line = StraightAlongZ(56f);
            line.AppendStraight(56f);
            line.TrimBefore(1000d);
            Assert.That(line.PieceCount, Is.EqualTo(1));
        }

        [Test]
        public void ShiftOrigin_MovedWorldPoint_KeepsSameS()
        {
            Centerline line = StraightAlongZ(56f);
            for (int i = 0; i < 8; i++) line.AppendStraight(56f);
            var point = new Vector3(1f, 0.5f, 450f);
            double before = line.Project(point).S;
            var shift = new Vector3(0f, 0f, -448f);
            line.ShiftOrigin(shift);
            line.AppendStraight(56f);
            Assert.That(line.Project(point + shift).S, Is.EqualTo(before).Within(Tolerance));
            Assert.That(line.EndS, Is.EqualTo(560d));
            Assert.That(line.FrameAt(line.EndS).Position.z, Is.EqualTo(560f - 448f).Within(Tolerance));
        }

        [Test]
        public void Clear_AfterShift_RestartsAtConstructionOrigin()
        {
            Centerline line = StraightAlongZ(56f);
            line.ShiftOrigin(new Vector3(0f, 0f, -448f));
            line.Clear();
            line.AppendStraight(56f);
            Assert.That(line.StartS, Is.EqualTo(0d));
            Assert.That(line.Project(new Vector3(0f, 0f, 10f)).S, Is.EqualTo(10d));
        }

        [Test]
        public void Project_NoPieces_Throws()
        {
            var line = new Centerline(Vector3.zero, 0f);
            Assert.Throws<InvalidOperationException>(() => line.Project(Vector3.zero));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void AppendStraight_InvalidLength_Throws(float length)
        {
            var line = new Centerline(Vector3.zero, 0f);
            Assert.Throws<ArgumentOutOfRangeException>(() => line.AppendStraight(length));
        }

        [Test]
        public void Project_NaNPosition_Throws()
        {
            Centerline line = StraightAlongZ(10f);
            Assert.Throws<ArgumentOutOfRangeException>(() => line.Project(new Vector3(float.NaN, 0f, 0f)));
        }

        [Test]
        public void FrameAt_NaN_Throws()
        {
            Centerline line = StraightAlongZ(10f);
            Assert.Throws<ArgumentOutOfRangeException>(() => line.FrameAt(double.NaN));
        }

        [Test]
        public void FrameAt_FlatLine_KeepsStartHeightExactly()
        {
            var line = new Centerline(new Vector3(0f, 1.25f, 0f), 0f);
            line.AppendStraight(56f);
            line.AppendStraight(56f);
            TrackFrame frame = line.FrameAt(80d);
            Assert.That(frame.Position.y, Is.EqualTo(1.25f));
            Assert.That(frame.Grade, Is.EqualTo(0f));
            Assert.That(line.Project(new Vector3(0f, 3f, 80f)).H, Is.EqualTo(3f - 1.25f));
        }

        [Test]
        public void FrameAt_VerticalCurve_FollowsParabola()
        {
            Centerline line = StraightAlongZ(40f, 0.1f);
            TrackFrame middle = line.FrameAt(20d);
            Assert.That(middle.Position.y, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(middle.Grade, Is.EqualTo(0.05f).Within(Tolerance));
            TrackFrame end = line.FrameAt(40d);
            Assert.That(end.Position.y, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(end.Grade, Is.EqualTo(0.1f).Within(Tolerance));
        }

        [Test]
        public void AppendStraight_AfterCurve_KeepsGradeAndHeightContinuous()
        {
            Centerline line = StraightAlongZ(40f, 0.1f);
            line.AppendStraight(20f);
            Assert.That(line.EndGrade, Is.EqualTo(0.1f));
            Assert.That(line.FrameAt(40d).Position.y, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(line.FrameAt(50d).Position.y, Is.EqualTo(3f).Within(Tolerance));
            Assert.That(line.FrameAt(50d).Grade, Is.EqualTo(0.1f).Within(Tolerance));
            Assert.That(line.FrameAt(60d).Position.y, Is.EqualTo(4f).Within(Tolerance));
        }

        [Test]
        public void FrameAt_PastEnd_ExtendsAlongEndGrade()
        {
            Centerline line = StraightAlongZ(40f, -0.2f);
            TrackFrame frame = line.FrameAt(50d);
            Assert.That(frame.Position.y, Is.EqualTo(-4f - 2f).Within(Tolerance));
            Assert.That(frame.Grade, Is.EqualTo(-0.2f).Within(Tolerance));
        }

        [Test]
        public void Project_OnSlope_HeightIsAboveCenterline()
        {
            Centerline line = StraightAlongZ(40f, 0.1f);
            TrackCoord coord = line.Project(new Vector3(0.5f, 1.5f, 20f));
            Assert.That(coord.S, Is.EqualTo(20d).Within(Tolerance));
            Assert.That(coord.H, Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void Clear_AfterSlope_RestartsFlat()
        {
            Centerline line = StraightAlongZ(40f, 0.2f);
            line.Clear();
            line.AppendStraight(10f);
            Assert.That(line.EndGrade, Is.EqualTo(0f));
            Assert.That(line.FrameAt(10d).Position.y, Is.EqualTo(0f));
        }

        [TestCase(1.01f)]
        [TestCase(-1.01f)]
        [TestCase(float.NaN)]
        [TestCase(float.NegativeInfinity)]
        public void AppendStraight_InvalidGrade_Throws(float grade)
        {
            var line = new Centerline(Vector3.zero, 0f);
            Assert.Throws<ArgumentOutOfRangeException>(() => line.AppendStraight(10f, grade));
        }

        private static readonly float QuarterR30 = 30f * Mathf.PI / 2f;

        private static Centerline ArcR30(float degrees)
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendArc(30f, degrees);
            return line;
        }

        [Test]
        public void AppendArc_RightQuarterR30_EndsTurnedRight()
        {
            Centerline line = ArcR30(90f);
            Assert.That(line.EndS, Is.EqualTo((double)QuarterR30).Within(Tolerance));
            TrackFrame end = line.FrameAt(line.EndS);
            Assert.That(Vector3.Distance(end.Position, new Vector3(30f, 0f, 30f)), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(end.Forward, Vector3.right), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(end.Right, Vector3.back), Is.LessThan(Tolerance));
        }

        [Test]
        public void FrameAt_MidArc_LiesOnCircleWithCurvature()
        {
            TrackFrame middle = ArcR30(90f).FrameAt(QuarterR30 / 2f);
            float half = 30f * Mathf.Sqrt(0.5f);
            Assert.That(Vector3.Distance(middle.Position, new Vector3(30f - half, 0f, half)), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(middle.Forward, new Vector3(Mathf.Sqrt(0.5f), 0f, Mathf.Sqrt(0.5f))), Is.LessThan(Tolerance));
            Assert.That(middle.Curvature, Is.EqualTo(1f / 30f).Within(Tolerance));
        }

        [Test]
        public void AppendArc_LeftQuarter_MirrorsRight()
        {
            Centerline line = ArcR30(-90f);
            TrackFrame end = line.FrameAt(line.EndS);
            Assert.That(Vector3.Distance(end.Position, new Vector3(-30f, 0f, 30f)), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(end.Forward, Vector3.left), Is.LessThan(Tolerance));
            Assert.That(line.FrameAt(10d).Curvature, Is.EqualTo(-1f / 30f).Within(Tolerance));
        }

        [TestCase(90f, 2f)]
        [TestCase(90f, -2f)]
        [TestCase(-90f, 2f)]
        [TestCase(-90f, -2f)]
        public void Project_OnArc_RoundTripsThroughFrame(float degrees, float right)
        {
            Centerline line = ArcR30(degrees);
            double s = QuarterR30 * 0.3f;
            Vector3 world = line.FrameAt(s).TransformPoint(new Vector3(right, 1.5f, 0f));
            TrackCoord coord = line.Project(world);
            Assert.That(coord.S, Is.EqualTo(s).Within(Tolerance));
            Assert.That(coord.D, Is.EqualTo(right).Within(Tolerance));
            Assert.That(coord.H, Is.EqualTo(1.5f).Within(Tolerance));
        }

        [Test]
        public void Chain_StraightArcStraight_StaysContinuous()
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(20f);
            line.AppendArc(30f, 90f);
            line.AppendStraight(40f);
            double exitS = 20d + QuarterR30;
            Assert.That(Vector3.Distance(line.FrameAt(exitS).Position, new Vector3(30f, 0f, 50f)), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(line.FrameAt(exitS + 10d).Position, new Vector3(40f, 0f, 50f)), Is.LessThan(Tolerance));
            Assert.That(line.FrameAt(exitS + 10d).Curvature, Is.Zero);
            Assert.That(line.Project(new Vector3(40f, 0f, 49f)).S, Is.EqualTo(exitS + 10d).Within(Tolerance));
            Assert.That(line.Project(new Vector3(40f, 0f, 49f)).D, Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void Project_PastArcEnd_ExtendsAlongEndTangent()
        {
            Centerline line = ArcR30(90f);
            TrackCoord coord = line.Project(new Vector3(35f, 0f, 29f));
            Assert.That(coord.S, Is.EqualTo(QuarterR30 + 5d).Within(Tolerance));
            Assert.That(coord.D, Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void AppendArc_WithGrade_RisesAlongArcLength()
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendArc(30f, 90f, 0.1f);
            Assert.That(line.FrameAt(line.EndS).Position.y, Is.EqualTo(0.05f * QuarterR30).Within(Tolerance));
        }

        [Test]
        public void ShiftOrigin_OnArc_KeepsSameS()
        {
            Centerline line = ArcR30(90f);
            var point = new Vector3(10f, 0f, 20f);
            double before = line.Project(point).S;
            var shift = new Vector3(-448f, 0f, 12f);
            line.ShiftOrigin(shift);
            Assert.That(line.Project(point + shift).S, Is.EqualTo(before).Within(Tolerance));
        }

        [Test]
        public void CurveCenter_OnArcs_IsTheCircleCenter()
        {
            Assert.That(Vector3.Distance(ArcR30(90f).FrameAt(10d).CurveCenter, new Vector3(30f, 0f, 0f)), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(ArcR30(90f).FrameAt(40d).CurveCenter, new Vector3(30f, 0f, 0f)), Is.LessThan(Tolerance));
            Assert.That(Vector3.Distance(ArcR30(-90f).FrameAt(25d).CurveCenter, new Vector3(-30f, 0f, 0f)), Is.LessThan(Tolerance));
        }

        [Test]
        public void CurveCenter_OnStraight_Throws()
        {
            TrackFrame frame = StraightAlongZ(10f).FrameAt(5d);
            Assert.Throws<InvalidOperationException>(() => { Vector3 unused = frame.CurveCenter; });
        }

        [TestCase(0f, 90f)]
        [TestCase(-5f, 90f)]
        [TestCase(float.NaN, 90f)]
        [TestCase(30f, 0f)]
        [TestCase(30f, 181f)]
        [TestCase(30f, float.NaN)]
        public void AppendArc_InvalidRadiusOrTurn_Throws(float radius, float degrees)
        {
            var line = new Centerline(Vector3.zero, 0f);
            Assert.Throws<ArgumentOutOfRangeException>(() => line.AppendArc(radius, degrees));
        }

        // ---- corner poles (PROPOSAL_CORNER_POLE.md 2-1, 2-2) ---------------------------------------------

        // Straight 30 m along +z, an R30 right quarter arc (its pole at (30, 0, 30)), straight 40 m along +x.
        private static Centerline QuarterTurn()
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(30f);
            line.AppendArc(30f, 90f);
            line.AppendStraight(40f);
            return line;
        }

        [Test]
        public void TryFindPole_RunnerBeyondTheShaftsHeight_FindsNone()
        {
            Centerline line = QuarterTurn();
            Assert.That(line.TryFindPole(new Vector3(0f, Centerline.PoleVerticalReach, 16f), 0f, 75f, 5f, out _), Is.True, "At the top of the shaft.");
            Assert.That(line.TryFindPole(new Vector3(0f, -Centerline.PoleVerticalReach, 16f), 0f, 75f, 5f, out _), Is.True, "At its foot.");
            Assert.That(line.TryFindPole(new Vector3(0f, Centerline.PoleVerticalReach + 1f, 16f), 0f, 75f, 5f, out _), Is.False, "Above it.");
            Assert.That(line.TryFindPole(new Vector3(0f, -Centerline.PoleVerticalReach - 1f, 16f), 0f, 75f, 5f, out _), Is.False, "Below it.");
        }

        [Test]
        public void TryFindPole_OnTheStraightBeforeAnArc_FindsItsCenter()
        {
            Assert.That(QuarterTurn().TryFindPole(new Vector3(0f, 0f, 16f), 0f, 75f, 5f, out Vector3 pole), Is.True);
            Assert.That(Vector3.Distance(pole, new Vector3(30f, 0f, 30f)), Is.LessThan(1e-3f));
        }

        [Test]
        public void TryFindPole_InsideTheArc_ThePoleIsAside_FindsNone()
        {
            Centerline line = QuarterTurn();
            TrackFrame frame = line.FrameAt(30d + 30d * Math.PI / 4d);
            float heading = Mathf.Atan2(frame.Forward.x, frame.Forward.z) * Mathf.Rad2Deg;
            Assert.That(line.TryFindPole(frame.Position, heading, 75f, 5f, out _), Is.False, "Inside its arc the pole is 90 degrees aside.");
            Assert.That(line.TryFindPole(frame.Position, heading, 91f, 5f, out _), Is.True, "Only the angle keeps it out.");
        }

        // A corner already passed is not offered (user 2026-10-30): an arc's pole up to the share of the arc asked for,
        // none past it and none past the arc's end, though the pole there is still inside the angle.
        [Test]
        public void TryFindPole_PastTheShareOfItsArc_FindsNone()
        {
            Centerline line = QuarterTurn();
            double arcLength = 30d * Math.PI / 2d;
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 16f), 0f, 95f, 5f, out _, 0.5f), Is.True, "Before the arc.");
            TrackFrame early = line.FrameAt(30d + 0.4d * arcLength);
            Assert.That(line.TryFindPole(early.Position, Heading(early), 95f, 5f, out _, 0.5f), Is.True, "40% round, within half.");
            TrackFrame late = line.FrameAt(30d + 0.6d * arcLength);
            Assert.That(line.TryFindPole(late.Position, Heading(late), 95f, 5f, out _, 0.5f), Is.False, "60% round, past half.");
            Assert.That(line.TryFindPole(late.Position, Heading(late), 95f, 5f, out _), Is.True, "The whole arc when no share is asked.");
            TrackFrame past = line.FrameAt(30d + arcLength + 2d);
            Assert.That(line.TryFindPole(past.Position, Heading(past), 95f, 5f, out _), Is.False, "2 m past the arc's end: 93.8 degrees aside, inside 95, but passed.");
        }

        // An added pole is not offered once it is behind, though inside a wider angle (user 2026-10-30).
        [Test]
        public void AddPole_JustPassed_FindsNone()
        {
            Centerline line = StraightAlongZ(200f);
            line.AddPole(new Vector3(-5f, 0f, 50f), 8f);
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 50.3f), 0f, 95f, 2f, out _), Is.False, "0.3 m past abeam: 93.4 degrees, inside 95, but behind.");
        }

        private static float Heading(TrackFrame frame) => Mathf.Atan2(frame.Forward.x, frame.Forward.z) * Mathf.Rad2Deg;

        [Test]
        public void TryFindPole_PastRadiusPlusReach_FindsNone()
        {
            Centerline line = QuarterTurn();
            // 24 m before the arc: sqrt(30^2 + 24^2) = 38.4 m from the pole, past 30 + 5.
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 6f), 0f, 75f, 5f, out _), Is.False);
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 6f), 0f, 75f, 9f, out _), Is.True, "Only the distance keeps it out.");
        }

        [Test]
        public void TryFindPole_AngleLimit_IsMeasuredFromTheHeading()
        {
            Centerline line = QuarterTurn();
            // From (0, 0, 16) the pole is atan2(30, 14) = 65.0 degrees right of +z.
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 16f), 0f, 64f, 5f, out _), Is.False);
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 16f), 0f, 66f, 5f, out _), Is.True);
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 16f), 60f, 10f, 5f, out _), Is.True, "Facing toward it, a narrow angle is enough.");
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 16f), -60f, 75f, 5f, out _), Is.False, "Facing away from it, none.");
        }

        [Test]
        public void TryFindPole_TwoPolesInReach_TakesTheNearest()
        {
            // An R20 right quarter (pole (20, 0, 10)) then an R20 left quarter (pole (20, 0, 50)).
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(10f);
            line.AppendArc(20f, 90f);
            line.AppendArc(20f, -90f);
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 40f), 90f, 75f, 100f, out Vector3 pole), Is.True);
            Assert.That(Vector3.Distance(pole, new Vector3(20f, 0f, 50f)), Is.LessThan(1e-3f), "22.4 m beats 36.1 m.");
        }

        [Test]
        public void TryFindPole_StraightTrack_FindsNone()
        {
            Assert.That(StraightAlongZ(200f).TryFindPole(new Vector3(0f, 0f, 50f), 0f, 180f, 1000f, out _), Is.False);
        }

        // A pole beside a straight (user 2026-10-22, the Skyway): offered within its own reach plus the extra reach, by the
        // same angle and nearest rule as a corner pole.
        [Test]
        public void AddPole_BesideAStraight_IsFoundWithinItsReachPlusTheExtra()
        {
            Centerline line = StraightAlongZ(200f);
            line.AddPole(new Vector3(-5f, 0f, 50f), 8f);
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 45f), 0f, 95f, 2f, out Vector3 pole), Is.True, "7.1 m away, within 8 + 2.");
            Assert.That(pole, Is.EqualTo(new Vector3(-5f, 0f, 50f)));
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 50f), 0f, 95f, 2f, out _), Is.True, "Abeam it is 90 degrees aside, within 95.");
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 38f), 0f, 95f, 2f, out _), Is.False, "13 m away, past 8 + 2.");
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 38f), 0f, 95f, 6f, out _), Is.True, "Only the distance keeps it out.");
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 60f), 0f, 95f, 6f, out _), Is.False, "Passed: 11.2 m, within 8 + 6, but 117 degrees behind.");
        }

        [Test]
        public void AddPole_TheNearestInTheAngleWins_WhetherAnArcsOrAnAddedOne()
        {
            Centerline line = QuarterTurn();
            line.AddPole(new Vector3(10f, 0f, 20f), 30f);
            line.AddPole(new Vector3(-8f, 0f, 16f), 30f);
            // From (0, 0, 16) facing +x: the arc's pole (30, 0, 30) is 33.1 m, (10, 0, 20) 10.8 m, (-8, 0, 16) is behind.
            Assert.That(line.TryFindPole(new Vector3(0f, 0f, 16f), 90f, 95f, 5f, out Vector3 pole), Is.True);
            Assert.That(pole, Is.EqualTo(new Vector3(10f, 0f, 20f)));
            Assert.That(line.TryFindPole(new Vector3(26f, 0f, 30f), 90f, 95f, 5f, out pole), Is.True);
            Assert.That(Vector3.Distance(pole, new Vector3(30f, 0f, 30f)), Is.LessThan(1e-3f), "4 m ahead, the arc's pole; the added one at (10, 0, 20) is behind.");
        }

        [Test]
        public void AddPole_ListedAfterTheArcs_MovesWithTheOrigin_AndClearRemovesIt()
        {
            Centerline line = QuarterTurn();
            line.AddPole(new Vector3(-5f, 0f, 10f), 8f);
            var poles = new List<Vector3>();
            line.GetPoles(poles);
            Assert.That(poles.Count, Is.EqualTo(2));
            Assert.That(poles[1], Is.EqualTo(new Vector3(-5f, 0f, 10f)), "Added poles come after the arcs' centers.");
            line.ShiftOrigin(new Vector3(100f, 0f, 0f));
            poles.Clear();
            line.GetPoles(poles);
            Assert.That(poles[1], Is.EqualTo(new Vector3(95f, 0f, 10f)));
            line.Clear();
            poles.Clear();
            line.GetPoles(poles);
            Assert.That(poles, Is.Empty);
            Assert.Throws<ArgumentOutOfRangeException>(() => line.AddPole(Vector3.zero, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => line.AddPole(new Vector3(float.NaN, 0f, 0f), 5f));
        }

        [Test]
        public void GetPoles_EveryArcInOrder_StraightsHaveNone()
        {
            // Same track as TwoPolesInReach: poles (20, 0, 10) and (20, 0, 50), then a straight with none.
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(10f);
            line.AppendArc(20f, 90f);
            line.AppendArc(20f, -90f);
            line.AppendStraight(30f);
            var poles = new List<Vector3> { Vector3.one };
            line.GetPoles(poles);
            Assert.That(poles.Count, Is.EqualTo(3), "It appends, keeping what the list held.");
            Assert.That(poles[0], Is.EqualTo(Vector3.one));
            Assert.That(Vector3.Distance(poles[1], new Vector3(20f, 0f, 10f)), Is.LessThan(1e-3f));
            Assert.That(Vector3.Distance(poles[2], new Vector3(20f, 0f, 50f)), Is.LessThan(1e-3f));
            var none = new List<Vector3>();
            StraightAlongZ(200f).GetPoles(none);
            Assert.That(none, Is.Empty);
            Assert.Throws<ArgumentNullException>(() => line.GetPoles(null));
        }

        [TestCase(-1f, 5f)]
        [TestCase(181f, 5f)]
        [TestCase(float.NaN, 5f)]
        [TestCase(75f, -1f)]
        [TestCase(75f, float.NaN)]
        [TestCase(75f, float.PositiveInfinity)]
        public void TryFindPole_InvalidAngleOrReach_Throws(float maxAngle, float reach)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => QuarterTurn().TryFindPole(Vector3.zero, 0f, maxAngle, reach, out _));
        }

        [TestCase(0f)]
        [TestCase(1.1f)]
        [TestCase(float.NaN)]
        public void TryFindPole_InvalidArcShare_Throws(float share)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => QuarterTurn().TryFindPole(Vector3.zero, 0f, 75f, 5f, out _, share));
        }

        [Test]
        public void Locate_OpenLoopBranchesAndFocus_MatchesProjectFrameAndBranchAtBitForBit()
        {
            // 1) Open course ends (negative S and past EndS), unfocused and focused.
            var open = new Centerline(new Vector3(0f, 20f, 0f), 0f);
            open.AppendStraight(60f, -0.2f);
            open.AppendArc(30f, 90f, 0f);
            open.AppendStraight(40f, 0f);
            Vector3 openBefore = open.FrameAt(-8d).Position + open.FrameAt(-8d).Right * 2f + Vector3.up * 3f;
            Vector3 openMid = open.FrameAt(30d).Position + Vector3.right * -1.5f + Vector3.up * 1.1f;
            Vector3 openAfter = open.FrameAt(open.EndS + 8d).Position + open.FrameAt(open.EndS + 8d).Right * -2.5f + Vector3.up * 0.5f;
            Vector3[] openPoints = { openBefore, openMid, openAfter };
            foreach (Vector3 p in openPoints) AssertLocateMatches(open, p, "open unfocused");
            // Independent geometric checks so a shared piece-selection regression cannot pass by self-comparison.
            open.Locate(openBefore, out TrackCoord cBefore, out TrackFrame fBefore, out int bBefore);
            Assert.That(bBefore, Is.EqualTo(-1));
            Assert.That(cBefore.S, Is.EqualTo(-8d).Within(Tolerance));
            Assert.That(cBefore.D, Is.EqualTo(2f).Within(Tolerance));
            Assert.That(cBefore.H, Is.EqualTo(3f).Within(Tolerance));
            Assert.That(fBefore.S, Is.EqualTo(-8d).Within(Tolerance));
            open.Locate(openAfter, out TrackCoord cAfter, out TrackFrame fAfter, out int bAfter);
            Assert.That(bAfter, Is.EqualTo(-1));
            Assert.That(cAfter.S, Is.EqualTo(open.EndS + 8d).Within(Tolerance));
            Assert.That(cAfter.D, Is.EqualTo(-2.5f).Within(Tolerance));
            Assert.That(cAfter.H, Is.EqualTo(0.5f).Within(Tolerance));
            Assert.That(fAfter.S, Is.EqualTo(open.EndS + 8d).Within(Tolerance));
            open.SetFocus(open.EndS + 8d);
            foreach (Vector3 p in openPoints) AssertLocateMatches(open, p, "open focused");

            // 2) Loop seam (both sides of 0 / EndS) + two branches (main-branch boundary, main-branch tie, branch-branch tie).
            var loop = new Centerline(Vector3.zero, 0f);
            loop.AppendStraight(120f);
            loop.AppendArc(40f, 180f);
            loop.AppendStraight(120f);
            loop.AppendArc(40f, 180f);
            loop.Close();

            var branchA = new Centerline(new Vector3(12f, 0f, 20f), 0f);
            branchA.AppendStraight(60f);
            var branchB = new Centerline(new Vector3(12f, 0f, 20f), 0f);
            branchB.AppendStraight(60f);
            loop.AddBranch(20d, 80d, branchA, 5f);
            loop.AddBranch(20d, 80d, branchB, 5f);

            Vector3[] loopPoints =
            {
                new Vector3(0.5f, 1f, 0.25f),      // just past loop seam
                new Vector3(-0.5f, 1f, -0.25f),    // just before loop seam (wraps near EndS)
                new Vector3(5f, 1f, 50f),          // abs(mainRight) == MainHalfWidth -> stays on main (-1)
                new Vector3(6f, 1f, 50f),          // exact main-branch score tie (dist 6 to both) -> stays on main (-1)
                new Vector3(7f, 1f, 50f),          // branchA vs branchB exact tie -> earlier branch (0)
                new Vector3(12f, 1.5f, 50f),       // on branch centerline -> branch 0
            };
            loop.Locate(new Vector3(-0.5f, 1f, -0.25f), out TrackCoord seamCoord, out int seamBranch);
            Assert.That(seamBranch, Is.EqualTo(-1));
            Assert.That(seamCoord.S, Is.EqualTo(loop.EndS - 0.25d).Within(1e-2d), "just before seam wraps near EndS.");
            loop.Locate(new Vector3(5f, 1f, 50f), out TrackCoord boundCoord, out int boundBranch);
            Assert.That(boundBranch, Is.EqualTo(-1), "MainHalfWidth boundary stays on main.");
            Assert.That(boundCoord.D, Is.EqualTo(5f).Within(Tolerance));
            loop.Locate(new Vector3(6f, 1f, 50f), out _, out int mainTieBranch);
            Assert.That(mainTieBranch, Is.EqualTo(-1), "main-branch score tie stays on main.");
            loop.Locate(new Vector3(7f, 1f, 50f), out TrackCoord bTieCoord, out int bTieBranch);
            Assert.That(bTieBranch, Is.EqualTo(0), "branch-branch tie picks earlier branch.");
            Assert.That(bTieCoord.D, Is.EqualTo(-5f).Within(Tolerance));
            Assert.That(bTieCoord.S, Is.EqualTo(50d).Within(Tolerance));
            foreach (Vector3 p in loopPoints) AssertLocateMatches(loop, p, "loop + branches");

            // 3) Overlapping road in XZ separated by > 300 m in S so the 150 m focus window actually filters candidates.
            var overpass = new Centerline(Vector3.zero, 0f);
            overpass.AppendStraight(200f, 0f);                     // piece 0: S [0, 200], z = 0..200 at x = 0, y = 0
            overpass.AppendArc(50f, 90f, 0f);                      // piece 1
            overpass.AppendArc(50f, 90f, 0.04f);                   // piece 2: climbs
            overpass.AppendArc(50f, 90f, 0f);                      // piece 3
            overpass.AppendStraight(200f, 0f);                     // piece 4: crosses x = 0 around z = 100, S > 435
            Vector3 crossing = new Vector3(0f, 2f, 100f);

            overpass.SetFocus(100d);
            overpass.Locate(crossing, out TrackCoord lowerCoord, out TrackFrame lowerFrame, out int lowerBranch);
            Assert.That(lowerBranch, Is.EqualTo(-1));
            Assert.That(lowerCoord.S, Is.EqualTo(100d).Within(Tolerance), "lower focus selects piece 0.");
            Assert.That(lowerFrame.Forward, Is.EqualTo(Vector3.forward));
            AssertLocateMatches(overpass, crossing, "overpass focus lower");

            overpass.SetFocus(overpass.EndS - 100d);
            overpass.Locate(crossing, out TrackCoord upperCoord, out TrackFrame upperFrame, out int upperBranch);
            Assert.That(upperBranch, Is.EqualTo(-1));
            Assert.That(upperCoord.S, Is.GreaterThan(400d), "upper focus filters out piece 0 and selects the crossing deck.");
            Assert.That(Mathf.Abs(Vector3.Dot(upperFrame.Forward, Vector3.forward)), Is.LessThan(0.1f), "upper deck crosses perpendicular to piece 0.");
            AssertLocateMatches(overpass, crossing, "overpass focus upper");
        }

        private static void AssertLocateMatches(Centerline line, Vector3 world, string label)
        {
            TrackCoord expectedCoord = line.Project(world);
            TrackFrame expectedFrame = line.Frame(world);
            int expectedBranch = line.BranchAt(world);

            line.Locate(world, out TrackCoord coord2, out int branch2);
            line.Locate(world, out TrackCoord coord3, out TrackFrame frame3, out int branch3);

            Assert.That(branch2, Is.EqualTo(expectedBranch), $"{label}: branch (2-out) at {world}");
            Assert.That(branch3, Is.EqualTo(expectedBranch), $"{label}: branch (3-out) at {world}");
            AssertCoordBits(coord2, expectedCoord, $"{label}: coord (2-out) at {world}");
            AssertCoordBits(coord3, expectedCoord, $"{label}: coord (3-out) at {world}");
            AssertFrameBits(frame3, expectedFrame, $"{label}: frame (3-out) at {world}");
        }

        private static void AssertCoordBits(TrackCoord actual, TrackCoord expected, string label)
        {
            Assert.That(BitConverter.DoubleToInt64Bits(actual.S), Is.EqualTo(BitConverter.DoubleToInt64Bits(expected.S)), label + " S");
            Assert.That(BitConverter.SingleToInt32Bits(actual.D), Is.EqualTo(BitConverter.SingleToInt32Bits(expected.D)), label + " D");
            Assert.That(BitConverter.SingleToInt32Bits(actual.H), Is.EqualTo(BitConverter.SingleToInt32Bits(expected.H)), label + " H");
        }

        private static void AssertFrameBits(TrackFrame actual, TrackFrame expected, string label)
        {
            Assert.That(BitConverter.DoubleToInt64Bits(actual.S), Is.EqualTo(BitConverter.DoubleToInt64Bits(expected.S)), label + " S");
            AssertVectorBits(actual.Position, expected.Position, label + " Position");
            AssertVectorBits(actual.Forward, expected.Forward, label + " Forward");
            AssertVectorBits(actual.Right, expected.Right, label + " Right");
            Assert.That(BitConverter.SingleToInt32Bits(actual.Grade), Is.EqualTo(BitConverter.SingleToInt32Bits(expected.Grade)), label + " Grade");
            Assert.That(BitConverter.SingleToInt32Bits(actual.Curvature), Is.EqualTo(BitConverter.SingleToInt32Bits(expected.Curvature)), label + " Curvature");
        }

        private static void AssertVectorBits(Vector3 actual, Vector3 expected, string label)
        {
            Assert.That(BitConverter.SingleToInt32Bits(actual.x), Is.EqualTo(BitConverter.SingleToInt32Bits(expected.x)), label + ".x");
            Assert.That(BitConverter.SingleToInt32Bits(actual.y), Is.EqualTo(BitConverter.SingleToInt32Bits(expected.y)), label + ".y");
            Assert.That(BitConverter.SingleToInt32Bits(actual.z), Is.EqualTo(BitConverter.SingleToInt32Bits(expected.z)), label + ".z");
        }

        private static Centerline StraightAlongZ(float length, float toGrade)
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(length, toGrade);
            return line;
        }
    }
}
