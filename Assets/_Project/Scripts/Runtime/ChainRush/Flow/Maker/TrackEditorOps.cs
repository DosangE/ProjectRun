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

        // The limits TrackDefinition's shortcut check holds the shortcut's end to against the main road at ToS
        // (TrackDefinition.cs TryValidateShortcut: 0.50 m and 1.00 degrees).
        private const float ShortcutMissLimit = 0.5f;
        private const float ShortcutYawLimit = 1f;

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
        // old segment's end shifts by (newLength - oldLength), clamped to >= 0; so does each end of a shortcut, bay or
        // open edge (circuit maker 2-C), each end on its own. When the segment shrinks, points inside the removed stretch
        // go to its new end (Shifted), so no range turns inside out.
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

        // Replaces every piece with a closed loop round a polygon on the ground (TrackClosureSolver.TryFromPolygon), as a
        // circuit. Poles, anchors, shortcuts, bays and open edges stay as they were: the report shows any that no longer fit.
        public static bool TryApplyPolygon(TrackData data, IReadOnlyList<Vector2> corners, IReadOnlyList<float> radii, out string error)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (!TrackClosureSolver.TryFromPolygon(corners, radii, out List<TrackDefinition.Segment> segments, out error))
                return false;
            data.Segments.Clear();
            data.Segments.AddRange(segments);
            data.OpenCourse = false;
            return true;
        }

        // A shortcut leaving the main road's right side at fromS: a right quarter turn, a straight and another right
        // quarter turn end (2 radius + straight) metres to the right of where it left, heading back the other way
        // (TrackDefinition.ShortcutLine). This finds the first later S where the main road passes that line heading back,
        // and sets ToS and Straight so the shortcut lands on it. Fails when no such S exists or the straight would be <= 0.
        public static bool TryFitShortcut(TrackData data, float fromS, float radius, float halfWidth,
            out TrackDefinition.Shortcut shortcut, out string error)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (!(radius > 0f) || float.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "TrackEditorOps: a shortcut's radius must be positive and finite.");
            if (!(halfWidth > 0f) || float.IsInfinity(halfWidth))
                throw new ArgumentOutOfRangeException(nameof(halfWidth), halfWidth, "TrackEditorOps: a shortcut's half width must be positive and finite.");
            shortcut = default;
            if (!TryBuildOpenCenterline(data, out Centerline line, out error)) return false;
            if (!(fromS >= 0f) || !(fromS < line.EndS))
            {
                error = $"출발 S {fromS:F1} m 가 코스 [0, {line.EndS:F1}) 밖입니다.";
                return false;
            }
            TrackFrame leave = line.FrameAt(fromS);
            Vector3 origin = Flat(leave.Position), forward = Flat(leave.Forward).normalized, right = Flat(leave.Right).normalized;
            const double Step = 0.5d;
            const float HeadingBack = 0.995f;
            double prevS = fromS + Step;
            float prevAcross = Vector3.Dot(Flat(line.FrameAt(prevS).Position) - origin, forward);
            for (double s = prevS + Step; s <= line.EndS; s += Step)
            {
                TrackFrame f = line.FrameAt(s);
                float across = Vector3.Dot(Flat(f.Position) - origin, forward);
                bool crossed = (prevAcross > 0f) != (across > 0f) || across == 0f;
                if (crossed && Vector3.Dot(Flat(f.Forward).normalized, -forward) >= HeadingBack)
                {
                    double lo = prevS, hi = s;
                    for (int k = 0; k < 40; k++)
                    {
                        double mid = (lo + hi) * 0.5d;
                        float m = Vector3.Dot(Flat(line.FrameAt(mid).Position) - origin, forward);
                        if ((m > 0f) == (prevAcross > 0f)) lo = mid; else hi = mid;
                    }
                    double toS = (lo + hi) * 0.5d;
                    float along = Vector3.Dot(Flat(line.FrameAt(toS).Position) - origin, right);
                    float straight = along - 2f * radius;
                    if (along > 0f && straight > 0f)
                    {
                        var candidate = new TrackDefinition.Shortcut(fromS, (float)toS, radius, straight, halfWidth);
                        // The same end check TrackDefinition validates with, in 3D: a road crossed on the ground plan
                        // at another height (or angle) is no landing, so the search goes on past it.
                        Centerline own = TrackDefinition.ShortcutLine(line, candidate);
                        TrackFrame end = own.FrameAt(own.EndS), join = line.FrameAt(candidate.ToS);
                        if ((end.Position - join.Position).magnitude <= ShortcutMissLimit &&
                            Vector3.Angle(end.Forward, join.Forward) <= ShortcutYawLimit)
                        {
                            shortcut = candidate;
                            error = null;
                            return true;
                        }
                    }
                }
                prevS = s;
                prevAcross = across;
            }
            error = $"출발 S {fromS:F1} m 에서 오른쪽으로 반지름 {radius:F0} m 지름길이 돌아올 반대 방향 도로를 찾지 못했습니다.";
            return false;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // Where a point at s goes when the road at boundaryS (an old segment end) grows or shrinks by delta: points at or
        // past it move with it; when it shrinks, points inside the removed stretch go to its new end. The map never
        // reorders two points, so a range's ends cannot cross (Codex 2026-12-10: 98-102 m became 98-97 m).
        private static float Shifted(float s, float boundaryS, float delta)
        {
            if (s >= boundaryS - 1e-4f) return Mathf.Max(0f, s + delta);
            float newEnd = boundaryS + delta;
            return delta < 0f && s > newEnd ? Mathf.Max(0f, newEnd) : s;
        }

        // The index of another bay on the same side whose stretch overlaps [bay.FromS, bay.ToS], or -1. The maker refuses
        // such a bay: TrackDefinition's overlap check skips a bay with exactly the same ends as itself, so a second bay
        // added at the same place would be laid twice (Codex 2026-12-10).
        public static int FindOverlappingBay(TrackData data, in TrackDefinition.Bay bay, int ignoreIndex)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            for (int i = 0; i < data.Bays.Count; i++)
            {
                if (i == ignoreIndex) continue;
                TrackDefinition.Bay other = data.Bays[i];
                if (other.Left == bay.Left && other.ToS > bay.FromS && other.FromS < bay.ToS) return i;
            }
            return -1;
        }

        private static void ShiftElementsAfter(TrackData data, float boundaryS, float delta)
        {
            for (int i = 0; i < data.Shortcuts.Count; i++)
            {
                TrackDefinition.Shortcut c = data.Shortcuts[i];
                data.Shortcuts[i] = new TrackDefinition.Shortcut(Shifted(c.FromS, boundaryS, delta), Shifted(c.ToS, boundaryS, delta),
                    c.Radius, c.Straight, c.HalfWidth);
            }
            for (int i = 0; i < data.Bays.Count; i++)
            {
                TrackDefinition.Bay b = data.Bays[i];
                float from = Shifted(b.FromS, boundaryS, delta), to = Shifted(b.ToS, boundaryS, delta);
                data.Bays[i] = b.StraightDeck
                    ? TrackDefinition.Bay.Highway(from, to, b.Width, b.Extension)
                    : new TrackDefinition.Bay(from, to, b.Width, b.Taper, b.Left);
            }
            for (int i = 0; i < data.OpenEdges.Count; i++)
            {
                TrackDefinition.OpenEdge e = data.OpenEdges[i];
                data.OpenEdges[i] = new TrackDefinition.OpenEdge(Shifted(e.FromS, boundaryS, delta), Shifted(e.ToS, boundaryS, delta), e.Left);
            }
            for (int i = 0; i < data.Anchors.Count; i++)
            {
                TrackDefinition.Anchor a = data.Anchors[i];
                data.Anchors[i] = new TrackDefinition.Anchor(Shifted(a.S, boundaryS, delta), a.Offset, a.Height);
            }
            for (int i = 0; i < data.Poles.Count; i++)
            {
                TrackDefinition.Pole p = data.Poles[i];
                data.Poles[i] = new TrackDefinition.Pole(Shifted(p.S, boundaryS, delta), p.Offset, p.Reach);
            }
        }
    }
}
