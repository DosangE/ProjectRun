using System;
using NUnit.Framework;
using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.Tests.EditMode
{
    public sealed class TrackTourMathTests
    {
        private const float Tolerance = 1e-3f;

        [Test]
        public void WrapS_Loop_WrapsNegativeAndOverflow()
        {
            Assert.That(TrackTourMath.WrapS(-10d, 500d, true), Is.EqualTo(490d).Within(1e-6));
            Assert.That(TrackTourMath.WrapS(510d, 500d, true), Is.EqualTo(10d).Within(1e-6));
            Assert.That(TrackTourMath.WrapS(500d, 500d, true), Is.EqualTo(0d).Within(1e-6));
            Assert.That(TrackTourMath.WrapS(0d, 500d, true), Is.EqualTo(0d).Within(1e-6));
        }

        [Test]
        public void WrapS_OpenCourse_ClampsToBounds()
        {
            Assert.That(TrackTourMath.WrapS(-10d, 300d, false), Is.EqualTo(0d).Within(1e-6));
            Assert.That(TrackTourMath.WrapS(350d, 300d, false), Is.EqualTo(300d).Within(1e-6));
            Assert.That(TrackTourMath.WrapS(125d, 300d, false), Is.EqualTo(125d).Within(1e-6));
        }

        [Test]
        public void WrapS_InvalidArguments_ThrowsArgumentOutOfRange()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => TrackTourMath.WrapS(double.NaN, 100d, true));
            Assert.Throws<ArgumentOutOfRangeException>(() => TrackTourMath.WrapS(0d, 0d, true));
            Assert.Throws<ArgumentOutOfRangeException>(() => TrackTourMath.WrapS(0d, -50d, false));
        }

        [Test]
        public void CameraPoseAt_DriverPreset_MatchesFollowCameraOffsetOnStraight()
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(100f);

            TrackTourMath.CameraPose pose = TrackTourMath.CameraPoseAt(line, 30d, TrackTourMath.ViewPreset.Driver, 6f);

            Assert.That(pose.Position, Is.EqualTo(new Vector3(0f, 5.5f, 20f)).Using(Vector3Comparer));
            Assert.That(pose.Pivot, Is.EqualTo(new Vector3(0f, 1.5f, 39f)).Using(Vector3Comparer));
            Vector3 forward = pose.Rotation * Vector3.forward;
            Assert.That(forward.z, Is.GreaterThan(0.9f));
            Assert.That(pose.Distance, Is.EqualTo(Vector3.Distance(pose.Position, pose.Pivot)).Within(Tolerance));
        }

        [TestCase(TrackTourMath.ViewPreset.Driver)]
        [TestCase(TrackTourMath.ViewPreset.BirdsEye)]
        [TestCase(TrackTourMath.ViewPreset.SideLeft)]
        [TestCase(TrackTourMath.ViewPreset.SideRight)]
        public void CameraPoseAt_AllPresets_LookTowardPivotWithFinitePose(TrackTourMath.ViewPreset preset)
        {
            var line = new Centerline(Vector3.zero, 90f);
            line.AppendStraight(120f);

            TrackTourMath.CameraPose pose = TrackTourMath.CameraPoseAt(line, 40d, preset, 8f);

            Assert.That(float.IsFinite(pose.Position.x) && float.IsFinite(pose.Position.y) && float.IsFinite(pose.Position.z), Is.True);
            Assert.That(pose.Distance, Is.GreaterThan(1f));
            Vector3 expectedDir = (pose.Pivot - pose.Position).normalized;
            Vector3 actualDir = pose.Rotation * Vector3.forward;
            Assert.That(Vector3.Dot(expectedDir, actualDir), Is.GreaterThan(0.999f));
        }

        [Test]
        public void CameraPoseAt_SidePresets_PlaceCameraOutsideRoadHalfWidth()
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(100f);

            TrackTourMath.CameraPose left = TrackTourMath.CameraPoseAt(line, 20d, TrackTourMath.ViewPreset.SideLeft, 10f);
            TrackTourMath.CameraPose right = TrackTourMath.CameraPoseAt(line, 20d, TrackTourMath.ViewPreset.SideRight, 10f);

            Assert.That(left.Position.x, Is.LessThan(-20f));
            Assert.That(right.Position.x, Is.GreaterThan(20f));
        }

        [Test]
        public void SegmentStepping_LoopTrack_StepsForwardBackwardAndWraps()
        {
            TrackDefinition def = TrackDefinition.Ring("TestRing", 30f);
            try
            {
                double seg1Start = def.Segments[0].Length;

                Assert.That(TrackTourMath.SegmentIndexAt(def, 0d), Is.EqualTo(0));
                Assert.That(TrackTourMath.SegmentIndexAt(def, seg1Start + 1d), Is.EqualTo(1));
                Assert.That(TrackTourMath.AdjacentSegmentS(def, 0d, 1), Is.EqualTo(seg1Start).Within(Tolerance));
                Assert.That(TrackTourMath.AdjacentSegmentS(def, seg1Start + 5d, 1), Is.EqualTo(0d).Within(Tolerance));
                Assert.That(TrackTourMath.AdjacentSegmentS(def, 0d, -1), Is.EqualTo(seg1Start).Within(Tolerance));
                Assert.That(TrackTourMath.AdjacentSegmentS(def, seg1Start, -1), Is.EqualTo(0d).Within(Tolerance));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(def);
            }
        }

        [Test]
        public void SegmentStepping_OpenCourse_ClampsAtEnds()
        {
            TrackDefinition def = TrackDefinition.OpenCourse(
                "TestOpen",
                new[]
                {
                    TrackDefinition.Segment.Straight(50f),
                    TrackDefinition.Segment.Straight(70f),
                });
            try
            {
                Assert.That(TrackTourMath.AdjacentSegmentS(def, 0d, -1), Is.EqualTo(0d).Within(Tolerance));
                Assert.That(TrackTourMath.AdjacentSegmentS(def, 0d, 1), Is.EqualTo(50d).Within(Tolerance));
                Assert.That(TrackTourMath.AdjacentSegmentS(def, 60d, 1), Is.EqualTo(50d).Within(Tolerance));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(def);
            }
        }

        [Test]
        public void FormatCoord_AndCopySnippet_UseInvariantFormatting()
        {
            var coord = new TrackCoord(123.45d, -4.5f, 2.25f);

            Assert.That(TrackTourMath.FormatCoord(coord, 3), Is.EqualTo("S=123.5m  D=-4.5m  H=+2.3m  seg#3"));
            Assert.That(TrackTourMath.FormatCopySnippet(coord), Is.EqualTo("s: 123.5f, offset: -4.5f, height: 2.3f"));
            Assert.That(TrackTourMath.FormatCoord(coord, 3, 0), Is.EqualTo("S=123.5m  D=-4.5m  H=+2.3m  seg#3  [shortcut#0]"));
            Assert.That(TrackTourMath.FormatCopySnippet(coord, 0), Is.EqualTo("s: 123.5f, offset: -4.5f, height: 2.3f /* shortcut#0 */"));
        }

        [Test]
        public void SegmentStepping_EmptyDefinition_ThrowsArgumentException()
        {
            TrackDefinition empty = ScriptableObject.CreateInstance<TrackDefinition>();
            try
            {
                var so = new UnityEditor.SerializedObject(empty);
                so.FindProperty("segments").ClearArray();
                UnityEngine.TestTools.LogAssert.Expect(LogType.Error, "TrackDefinition: a circuit needs at least two segments.");
                so.ApplyModifiedPropertiesWithoutUndo();

                Assert.Throws<ArgumentException>(() => TrackTourMath.SegmentIndexAt(empty, 0d));
                Assert.Throws<ArgumentException>(() => TrackTourMath.AdjacentSegmentS(empty, 0d, 1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(empty);
            }
        }

        private static readonly System.Collections.Generic.IEqualityComparer<Vector3> Vector3Comparer =
            new Vector3WithinComparer(Tolerance);

        private sealed class Vector3WithinComparer : System.Collections.Generic.IEqualityComparer<Vector3>
        {
            private readonly float epsilon;

            public Vector3WithinComparer(float epsilon) => this.epsilon = epsilon;

            public bool Equals(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= epsilon;

            public int GetHashCode(Vector3 v) => 0;
        }
    }
}
