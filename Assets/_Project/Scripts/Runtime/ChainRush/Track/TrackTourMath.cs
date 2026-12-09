using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ProtoHarness.ChainRush.Track
{
    // Pure camera pose, S wrapping, segment stepping and coordinate formatting for the read-only Track Tour editor tool
    // (docs/PROPOSAL_TRACK_TOUR.md). Lives in Runtime only so EditMode tests can exercise it without referencing Editor;
    // the simulation never calls this class.
    public static class TrackTourMath
    {
        public enum ViewPreset
        {
            Driver,
            BirdsEye,
            SideLeft,
            SideRight
        }

        public readonly struct CameraPose
        {
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;
            public readonly Vector3 Pivot;
            public readonly float Distance;

            public CameraPose(Vector3 position, Quaternion rotation, Vector3 pivot, float distance)
            {
                Position = position;
                Rotation = rotation;
                Pivot = pivot;
                Distance = distance;
            }
        }

        // Matches FollowCamera's default offset (0, 5.5, -10) and LookAhead (0, 1.5, 9).
        private static readonly Vector3 DriverOffset = new Vector3(0f, 5.5f, -10f);
        private static readonly Vector3 DriverLookAhead = new Vector3(0f, 1.5f, 9f);
        private static readonly Vector3 BirdsEyeOffset = new Vector3(0f, 45f, -25f);
        private static readonly Vector3 BirdsEyeLookAhead = new Vector3(0f, 0f, 15f);
        private const float SideExtraClearance = 14f;
        private const float SideCameraHeight = 7f;
        private const float SideLookHeight = 2f;
        private const double SegmentStepEpsilon = 0.05d;

        public static double WrapS(double s, double lapLength, bool isLoop)
        {
            if (!double.IsFinite(s))
                throw new ArgumentOutOfRangeException(nameof(s), s, "S must be finite.");
            if (!(lapLength > 0d) || !double.IsFinite(lapLength))
                throw new ArgumentOutOfRangeException(nameof(lapLength), lapLength, "Lap length must be positive and finite.");

            if (!isLoop)
            {
                if (s <= 0d) return 0d;
                if (s >= lapLength) return lapLength;
                return s;
            }

            double wrapped = s % lapLength;
            if (wrapped < 0d) wrapped += lapLength;
            if (wrapped >= lapLength) wrapped = 0d;
            return wrapped;
        }

        public static CameraPose CameraPoseAt(Centerline line, double s, ViewPreset preset, float halfWidth)
        {
            if (line == null) throw new ArgumentNullException(nameof(line));
            if (!double.IsFinite(s))
                throw new ArgumentOutOfRangeException(nameof(s), s, "S must be finite.");

            return CameraPoseFromFrame(line.FrameAt(s), preset, halfWidth);
        }

        public static CameraPose CameraPoseFromFrame(TrackFrame frame, ViewPreset preset, float halfWidth)
        {
            if (!(halfWidth > 0f) || !float.IsFinite(halfWidth))
                throw new ArgumentOutOfRangeException(nameof(halfWidth), halfWidth, "Half width must be positive and finite.");

            Vector3 position;
            Vector3 pivot;
            switch (preset)
            {
                case ViewPreset.Driver:
                    position = frame.TransformPoint(DriverOffset);
                    pivot = frame.TransformPoint(DriverLookAhead);
                    break;
                case ViewPreset.BirdsEye:
                    position = frame.TransformPoint(BirdsEyeOffset);
                    pivot = frame.TransformPoint(BirdsEyeLookAhead);
                    break;
                case ViewPreset.SideLeft:
                    position = frame.TransformPoint(new Vector3(-(halfWidth + SideExtraClearance), SideCameraHeight, 0f));
                    pivot = frame.TransformPoint(new Vector3(0f, SideLookHeight, 0f));
                    break;
                case ViewPreset.SideRight:
                    position = frame.TransformPoint(new Vector3(halfWidth + SideExtraClearance, SideCameraHeight, 0f));
                    pivot = frame.TransformPoint(new Vector3(0f, SideLookHeight, 0f));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(preset), preset, "Unknown view preset.");
            }

            Vector3 delta = pivot - position;
            float distance = delta.magnitude;
            if (!(distance > 1e-4f))
                throw new InvalidOperationException("Tour camera position and pivot coincide.");

            Quaternion rotation = Quaternion.LookRotation(delta / distance, Vector3.up);
            return new CameraPose(position, rotation, pivot, distance);
        }

        public static int SegmentIndexAt(TrackDefinition definition, double s)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (!double.IsFinite(s))
                throw new ArgumentOutOfRangeException(nameof(s), s, "S must be finite.");

            IReadOnlyList<TrackDefinition.Segment> segments = definition.Segments;
            if (segments.Count == 0)
                throw new ArgumentException("TrackDefinition has no segments.", nameof(definition));

            double lap = definition.LapLength;
            if (!(lap > 0d) || !double.IsFinite(lap))
                throw new ArgumentException("TrackDefinition lap length must be positive and finite.", nameof(definition));

            double wrapped = WrapS(s, lap, !definition.IsOpenCourse);
            double acc = 0d;
            for (int i = 0; i < segments.Count; i++)
            {
                acc += segments[i].Length;
                if (wrapped < acc) return i;
            }

            return segments.Count - 1;
        }

        public static double AdjacentSegmentS(TrackDefinition definition, double currentS, int direction)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (!double.IsFinite(currentS))
                throw new ArgumentOutOfRangeException(nameof(currentS), currentS, "Current S must be finite.");
            if (direction == 0)
                throw new ArgumentOutOfRangeException(nameof(direction), direction, "Direction must be non-zero.");

            IReadOnlyList<TrackDefinition.Segment> segments = definition.Segments;
            if (segments.Count == 0)
                throw new ArgumentException("TrackDefinition has no segments.", nameof(definition));

            double lap = definition.LapLength;
            if (!(lap > 0d) || !double.IsFinite(lap))
                throw new ArgumentException("TrackDefinition lap length must be positive and finite.", nameof(definition));

            bool isLoop = !definition.IsOpenCourse;
            double wrapped = WrapS(currentS, lap, isLoop);

            var starts = new double[segments.Count];
            double acc = 0d;
            for (int i = 0; i < segments.Count; i++)
            {
                starts[i] = acc;
                acc += segments[i].Length;
            }

            if (direction > 0)
            {
                for (int i = 0; i < starts.Length; i++)
                {
                    if (starts[i] > wrapped + SegmentStepEpsilon) return starts[i];
                }
                return isLoop ? starts[0] : starts[starts.Length - 1];
            }

            for (int i = starts.Length - 1; i >= 0; i--)
            {
                if (starts[i] < wrapped - SegmentStepEpsilon) return starts[i];
            }
            return isLoop ? starts[starts.Length - 1] : starts[0];
        }

        public static string FormatCoord(TrackCoord coord, int segmentIndex, int branch = -1)
        {
            string baseText = string.Format(
                CultureInfo.InvariantCulture,
                "S={0:F1}m  D={1:+0.0;-0.0;0.0}m  H={2:+0.0;-0.0;0.0}m  seg#{3}",
                coord.S,
                coord.D,
                coord.H,
                segmentIndex);
            return branch >= 0
                ? string.Format(CultureInfo.InvariantCulture, "{0}  [shortcut#{1}]", baseText, branch)
                : baseText;
        }

        public static string FormatCopySnippet(TrackCoord coord, int branch = -1)
        {
            string baseText = string.Format(
                CultureInfo.InvariantCulture,
                "s: {0:F1}f, offset: {1:F1}f, height: {2:F1}f",
                coord.S,
                coord.D,
                coord.H);
            return branch >= 0
                ? string.Format(CultureInfo.InvariantCulture, "{0} /* shortcut#{1} */", baseText, branch)
                : baseText;
        }
    }
}
