using System;
using System.Collections.Generic;
using ProtoHarness.ChainRush.Track;
using UnityEditor;
using UnityEngine;

namespace ProtoHarness.Editor.ChainRush
{
    // Draws the Circuit Maker's track in the SceneView (docs/PROPOSAL_CIRCUIT_MAKER.md 2-3): centerline, both road edges,
    // gaps (red), boost straights (green), kickers (orange), arc poles and added poles (yellow), grapple anchors (cyan),
    // checkpoints, the start line, the closure error (white dotted) and a proposed closing (dotted). Only through
    // SceneView.duringSceneGui and Handles: no GameObject is made, so no scene changes. The geometry is laid once per
    // Show from the track's own pieces (Segment.AppendTo onto an open Centerline from the origin heading +z, as
    // TrackDefinition does), not per repaint.
    public static class CircuitScenePreview
    {
        private const float Step = 2f;
        private static readonly Color Road = new Color(0.85f, 0.85f, 0.85f);
        private static readonly Color Edge = new Color(0.55f, 0.6f, 0.7f);
        private static readonly Color GapColor = new Color(1f, 0.25f, 0.2f);
        private static readonly Color BoostColor = new Color(0.3f, 1f, 0.35f);
        private static readonly Color KickerColor = new Color(1f, 0.6f, 0.15f);
        private static readonly Color SelectedColor = new Color(1f, 0.95f, 0.2f);
        private static readonly Color PoleColor = new Color(1f, 0.85f, 0.1f);
        private static readonly Color AnchorColor = new Color(0.2f, 0.95f, 1f);
        private static readonly Color CheckpointColor = new Color(0.75f, 0.5f, 1f);
        private static readonly Color ClosingColor = new Color(1f, 1f, 1f, 0.9f);

        private sealed class Stroke
        {
            public Vector3[] Points;
            public Color Color;
            public float Width;
        }

        private static readonly List<Stroke> strokes = new List<Stroke>();
        private static readonly List<Vector3[]> dotted = new List<Vector3[]>();
        private static readonly List<Vector3> poles = new List<Vector3>();
        private static readonly List<Vector3> anchors = new List<Vector3>();
        private static readonly List<(Vector3 left, Vector3 right, string label)> marks = new List<(Vector3, Vector3, string)>();
        private static bool shown;
        private static Bounds bounds;

        // Why the last Show could not lay every piece (null when it could); the window prints it.
        public static string LayoutError { get; private set; }

        // Lays out data's pieces, plus `closing` drawn dotted after them when given, and starts drawing.
        public static void Show(TrackData data, IReadOnlyList<TrackDefinition.Segment> closing, int selected)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            Clear();
            LayoutError = null;
            var line = new Centerline(Vector3.zero, 0f);
            int laid = Lay(line, data.Segments, out string error);
            if (error != null) LayoutError = error;
            if (laid > 0) DrawPieces(line, data, laid, selected);
            if (laid == data.Segments.Count && closing != null && closing.Count > 0) DrawClosing(line, closing);
            else if (laid == data.Segments.Count && laid > 0 && !data.OpenCourse) DrawClosureError(line);
            if (!shown)
            {
                SceneView.duringSceneGui += OnSceneGui;
                shown = true;
            }
            SceneView.RepaintAll();
        }

        public static void Hide()
        {
            Clear();
            if (shown)
            {
                SceneView.duringSceneGui -= OnSceneGui;
                shown = false;
            }
            SceneView.RepaintAll();
        }

        // Points the last active SceneView at the whole track.
        public static void Frame()
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null || bounds.size == Vector3.zero) return;
            view.Frame(bounds, false);
        }

        private static void Clear()
        {
            strokes.Clear();
            dotted.Clear();
            poles.Clear();
            anchors.Clear();
            marks.Clear();
            bounds = new Bounds(Vector3.zero, Vector3.zero);
        }

        // Appends pieces until one is refused; returns how many were laid and the refusal, said as TrackClosureSolver does.
        private static int Lay(Centerline line, IReadOnlyList<TrackDefinition.Segment> segments, out string error)
        {
            error = null;
            for (int i = 0; i < segments.Count; i++)
            {
                try
                {
                    segments[i].AppendTo(line);
                }
                catch (ArgumentOutOfRangeException e)
                {
                    error = $"segment {i} cannot be laid: {e.Message}";
                    return i;
                }
            }
            return segments.Count;
        }

        private static void DrawPieces(Centerline line, TrackData data, int laid, int selected)
        {
            double start = 0d;
            var left = new List<Vector3>();
            var right = new List<Vector3>();
            for (int i = 0; i < laid; i++)
            {
                TrackDefinition.Segment segment = data.Segments[i];
                double length = segment.Length;
                float from = StartHalfWidth(data, i), to = EndHalfWidth(data, i);
                Vector3[] center = Sample(line, start, length, from, to, left, right);
                Color color = i == selected ? SelectedColor : segment.IsGap ? GapColor : segment.HasBoostZone ? BoostColor :
                    segment.Launch > 0f ? KickerColor : Road;
                strokes.Add(new Stroke { Points = center, Color = color, Width = i == selected ? 6f : segment.IsGap ? 2f : 3.5f });
                if (!segment.IsGap)
                {
                    strokes.Add(new Stroke { Points = left.ToArray(), Color = Edge, Width = 2f });
                    strokes.Add(new Stroke { Points = right.ToArray(), Color = Edge, Width = 2f });
                }
                if (segment.HasBoostZone) Mark(line, data, start + segment.BoostAt, "boost");
                if (segment.Launch > 0f) Mark(line, data, start + length, "kicker");
                start += length;
            }
            var arcPoles = new List<Vector3>();
            line.GetPoles(arcPoles);
            poles.AddRange(arcPoles);
            foreach (TrackDefinition.Pole pole in data.Poles)
                if (pole.S <= start) poles.Add(line.FrameAt(pole.S).TransformPoint(new Vector3(pole.Offset, 0f, 0f)));
            foreach (TrackDefinition.Anchor anchor in data.Anchors)
                if (anchor.S <= start) anchors.Add(line.FrameAt(anchor.S).TransformPoint(new Vector3(anchor.Offset, anchor.Height, 0f)));
            Mark(line, data, 0d, "START");
            if (laid == data.Segments.Count && data.CheckpointFractions != null)
                for (int i = 0; i < data.CheckpointFractions.Length; i++)
                    Mark(line, data, data.CheckpointFractions[i] * start, "CP" + (i + 1));
        }

        private static Vector3[] Sample(Centerline line, double start, double length, float from, float to, List<Vector3> left, List<Vector3> right)
        {
            int count = Math.Max(2, (int)Math.Ceiling(length / Step) + 1);
            var center = new Vector3[count];
            left.Clear();
            right.Clear();
            for (int k = 0; k < count; k++)
            {
                double t = (double)k / (count - 1);
                TrackFrame frame = line.FrameAt(start + length * t);
                float half = from + (to - from) * (float)t;
                center[k] = frame.Position;
                left.Add(frame.TransformPoint(new Vector3(-half, 0f, 0f)));
                right.Add(frame.TransformPoint(new Vector3(half, 0f, 0f)));
                bounds.Encapsulate(left[k]);
                bounds.Encapsulate(right[k]);
            }
            return center;
        }

        private static void Mark(Centerline line, TrackData data, double s, string label)
        {
            TrackFrame frame = line.FrameAt(s);
            float half = Mathf.Max(data.RoadHalfWidth, 1f) + 1f;
            marks.Add((frame.TransformPoint(new Vector3(-half, 0.05f, 0f)), frame.TransformPoint(new Vector3(half, 0.05f, 0f)), label));
        }

        private static void DrawClosing(Centerline line, IReadOnlyList<TrackDefinition.Segment> closing)
        {
            double start = line.EndS;
            int laid = Lay(line, closing, out string error);
            if (error != null) LayoutError = "closing " + error;
            for (int i = 0; i < laid; i++)
            {
                double length = closing[i].Length;
                int count = Math.Max(2, (int)Math.Ceiling(length / Step) + 1);
                var points = new Vector3[count];
                for (int k = 0; k < count; k++) points[k] = line.FrameAt(start + length * k / (count - 1)).Position;
                dotted.Add(points);
                start += length;
            }
        }

        private static void DrawClosureError(Centerline line)
        {
            Vector3 end = line.FrameAt(line.EndS).Position;
            if ((end - Vector3.zero).sqrMagnitude > 0.01f) dotted.Add(new[] { end, Vector3.zero });
        }

        private static float EndHalfWidth(TrackData data, int index)
        {
            float own = data.Segments[index].EndHalfWidth;
            return own > 0f ? own : data.RoadHalfWidth;
        }

        // As TrackDefinition.StartHalfWidth: the previous piece's end, the last piece's on a circuit's first piece.
        private static float StartHalfWidth(TrackData data, int index) =>
            data.OpenCourse && index == 0 ? data.RoadHalfWidth : EndHalfWidth(data, index == 0 ? data.Segments.Count - 1 : index - 1);

        private static void OnSceneGui(SceneView view)
        {
            if (Event.current.type != EventType.Repaint) return;
            foreach (Stroke stroke in strokes)
            {
                Handles.color = stroke.Color;
                Handles.DrawAAPolyLine(stroke.Width, stroke.Points);
            }
            Handles.color = ClosingColor;
            foreach (Vector3[] points in dotted)
                for (int i = 1; i < points.Length; i++) Handles.DrawDottedLine(points[i - 1], points[i], 4f);
            Handles.color = PoleColor;
            foreach (Vector3 pole in poles)
            {
                Handles.DrawLine(pole, pole + Vector3.up * 6f, 3f);
                Handles.DrawWireDisc(pole, Vector3.up, 0.6f);
            }
            Handles.color = AnchorColor;
            foreach (Vector3 anchor in anchors)
            {
                Handles.DrawWireDisc(anchor, Vector3.up, 1.2f, 3f);
                Handles.DrawDottedLine(anchor, new Vector3(anchor.x, 0f, anchor.z), 3f);
            }
            foreach ((Vector3 left, Vector3 right, string label) in marks)
            {
                Handles.color = label == "START" ? Color.white : label.StartsWith("CP", StringComparison.Ordinal) ? CheckpointColor :
                    label == "boost" ? BoostColor : KickerColor;
                Handles.DrawLine(left, right, 3f);
                Handles.Label(right, label);
            }
        }
    }
}
