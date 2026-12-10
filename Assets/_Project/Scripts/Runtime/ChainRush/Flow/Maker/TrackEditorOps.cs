using System;
using System.Collections.Generic;
using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.ChainRush.Flow.Maker
{
    // Pure editing operations for the in-game track maker (circuit maker 2-B, docs/PROPOSAL_CIRCUIT_MAKER_2B.md).
    // Kept free of MonoBehaviour/scene state so EditMode tests can verify every mutation directly.
    public static class TrackEditorOps
    {
        public enum SegmentKind { Straight, Arc, Gap, Kicker, BoostStraight }

        // A valid closed 3-lap oval ready to preview and test-drive immediately on entering the maker.
        public static TrackData CreateDefaultOval(string id, string title)
        {
            TrackData data = TrackData.NewDraft(id, title);
            data.Segments.Clear();
            data.Segments.Add(TrackDefinition.Segment.Straight(100f));
            data.Segments.Add(TrackDefinition.Segment.Arc(35f, 180f));
            data.Segments.Add(TrackDefinition.Segment.Straight(100f));
            data.Segments.Add(TrackDefinition.Segment.Arc(35f, 180f));
            return data;
        }

        public static TrackData CreateStarterDraft(string id, string title) => TrackData.NewDraft(id, title);

        public static SegmentKind KindOf(in TrackDefinition.Segment segment)
        {
            if (segment.IsArc) return SegmentKind.Arc;
            if (segment.IsGap) return SegmentKind.Gap;
            if (segment.Launch > 0f) return SegmentKind.Kicker;
            if (segment.HasBoostZone) return SegmentKind.BoostStraight;
            return SegmentKind.Straight;
        }

        public static TrackDefinition.Segment DefaultSegment(SegmentKind kind)
        {
            switch (kind)
            {
                case SegmentKind.Straight: return TrackDefinition.Segment.Straight(50f);
                case SegmentKind.Arc: return TrackDefinition.Segment.Arc(35f, 90f);
                case SegmentKind.Gap: return TrackDefinition.Segment.Gap(20f);
                case SegmentKind.Kicker: return TrackDefinition.Segment.Kicker(30f, 0f, 0.2f);
                case SegmentKind.BoostStraight: return TrackDefinition.Segment.BoostStraight(60f, 20f);
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "TrackEditorOps: unknown segment kind.");
            }
        }

        public static float SegmentStartS(TrackData data, int index)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (index < 0 || index > data.Segments.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"TrackEditorOps: index {index} out of range (0..{data.Segments.Count}).");
            double s = 0d;
            for (int i = 0; i < index; i++) s += data.Segments[i].Length;
            return (float)s;
        }

        public static float TotalLength(TrackData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            return SegmentStartS(data, data.Segments.Count);
        }

        // Replaces segment[index]. When shiftFollowingElements is true (Q2-a), every anchor and pole at or after the
        // old segment's end shifts by (newLength - oldLength), clamped to >= 0.
        public static void ReplaceSegment(TrackData data, int index, TrackDefinition.Segment replacement, bool shiftFollowingElements)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (index < 0 || index >= data.Segments.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"TrackEditorOps: index {index} out of range.");
            float oldEndS = SegmentStartS(data, index + 1);
            float delta = replacement.Length - data.Segments[index].Length;
            data.Segments[index] = replacement;
            if (shiftFollowingElements && Mathf.Abs(delta) > 1e-5f) ShiftElementsAfter(data, oldEndS, delta);
        }

        public static void InsertSegment(TrackData data, int index, TrackDefinition.Segment segment, bool shiftFollowingElements)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (index < 0 || index > data.Segments.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"TrackEditorOps: insert index {index} out of range.");
            float boundaryS = SegmentStartS(data, index);
            data.Segments.Insert(index, segment);
            if (shiftFollowingElements && segment.Length > 1e-5f) ShiftElementsAfter(data, boundaryS, segment.Length);
        }

        public static void RemoveSegment(TrackData data, int index, bool shiftFollowingElements)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (index < 0 || index >= data.Segments.Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"TrackEditorOps: remove index {index} out of range.");
            float oldEndS = SegmentStartS(data, index + 1);
            float removedLength = data.Segments[index].Length;
            data.Segments.RemoveAt(index);
            if (shiftFollowingElements && removedLength > 1e-5f) ShiftElementsAfter(data, oldEndS, -removedLength);
        }

        public static bool MoveSegment(TrackData data, int index, int delta)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            int target = index + delta;
            if (index < 0 || index >= data.Segments.Count || target < 0 || target >= data.Segments.Count || target == index)
                return false;
            TrackDefinition.Segment moving = data.Segments[index];
            data.Segments.RemoveAt(index);
            data.Segments.Insert(target, moving);
            return true;
        }

        public static bool ApplyClosure(TrackData data, float radius, out int addedCount, out string error, List<string> warnings = null)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            addedCount = 0;
            if (!TrackClosureSolver.TrySolve(data, radius, out List<TrackDefinition.Segment> closing, out error, warnings))
                return false;
            if (closing.Count == 0) return true;
            data.Segments.AddRange(closing);
            addedCount = closing.Count;
            return true;
        }

        public static bool IsVerified(TrackData data)
        {
            if (data == null || !data.AuthorVerified || string.IsNullOrEmpty(data.VerifiedHash)) return false;
            return string.Equals(data.VerifiedHash, TrackHash.ToHex(TrackHash.Compute(data)), StringComparison.Ordinal);
        }

        // Builds an open Centerline for draft wireframe preview even when the loop is not closed yet.
        public static bool TryBuildOpenCenterline(TrackData data, out Centerline line, out string error)
        {
            line = null;
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.Segments == null || data.Segments.Count == 0)
            {
                error = "조각이 없습니다.";
                return false;
            }
            return TrackClosureSolver.TryBuild(data.Segments, out line, out error);
        }

        // Half-width at distance s along an open draft (mirrors TrackDefinition.HalfWidthAt for preview).
        public static float DraftHalfWidthAt(TrackData data, double s)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            float baseWidth = data.RoadHalfWidth > 0f ? data.RoadHalfWidth : RoadProfile.DeckHalfWidth;
            float prevWidth = baseWidth;
            double cursor = 0d;
            for (int i = 0; i < data.Segments.Count; i++)
            {
                TrackDefinition.Segment seg = data.Segments[i];
                float endWidth = seg.EndHalfWidth > 0f ? seg.EndHalfWidth : baseWidth;
                double end = cursor + seg.Length;
                if (s <= end || i == data.Segments.Count - 1)
                {
                    float t = seg.Length > 1e-4f ? Mathf.Clamp01((float)((s - cursor) / seg.Length)) : 0f;
                    return Mathf.Lerp(prevWidth, endWidth, t);
                }
                prevWidth = endWidth;
                cursor = end;
            }
            return baseWidth;
        }

        private static void ShiftElementsAfter(TrackData data, float boundaryS, float delta)
        {
            for (int i = 0; i < data.Anchors.Count; i++)
            {
                TrackDefinition.Anchor a = data.Anchors[i];
                if (a.S >= boundaryS - 1e-4f)
                    data.Anchors[i] = new TrackDefinition.Anchor(Mathf.Max(0f, a.S + delta), a.Offset, a.Height);
            }
            for (int i = 0; i < data.Poles.Count; i++)
            {
                TrackDefinition.Pole p = data.Poles[i];
                if (p.S >= boundaryS - 1e-4f)
                    data.Poles[i] = new TrackDefinition.Pole(Mathf.Max(0f, p.S + delta), p.Offset, p.Reach);
            }
        }
    }
}
