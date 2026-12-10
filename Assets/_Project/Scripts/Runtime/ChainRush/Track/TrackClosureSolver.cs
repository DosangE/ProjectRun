using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProtoHarness.ChainRush.Track
{
    // Brings an unfinished circuit back to its start line (docs/PROPOSAL_CIRCUIT_MAKER.md 2-2).
    // Level: the six Dubins paths (two arcs and a straight, or three arcs) of one radius from the last piece's end and
    // heading to the start line heading +z; a turn over 180 degrees is split in two (TryValidate's limit). Every candidate
    // is appended for real and kept only if Centerline.TryClose accepts it; the shortest wins.
    // Height: every joint inside the closing pieces gets one grade g, the last ends flat, so the height the pieces gain,
    // (g0 + g) L1 / 2 + g (L2 + ... + Ln-1) + g Ln / 2 (Centerline.HeightOn per piece), is linear in g and has one answer.
    // Width: the last piece's end width eases linearly to the road's over the closing length.
    // Nothing is forced: a grade over TrackDefinition.MaxGrade or a width change over MaxWidthChange is a failure with
    // its reason. The Dubins formulas are the standard ones (Shkel and Lumelsky 2001, as in A. Walker's dubins.c) written
    // for a frame whose x is the track's z and whose y is the track's x, so that their left (counter-clockwise) turn is a
    // right turn here.
    public static class TrackClosureSolver
    {
        public const float DefaultRadius = 30f;
        private const float Degenerate = 1e-3f;

        private enum Turn { Right, Left, Straight }

        private static readonly Turn[][] Words =
        {
            // In the Dubins frame L, S, R; here L is a right turn.
            new[] { Turn.Right, Turn.Straight, Turn.Right },  // LSL
            new[] { Turn.Left, Turn.Straight, Turn.Left },    // RSR
            new[] { Turn.Right, Turn.Straight, Turn.Left },   // LSR
            new[] { Turn.Left, Turn.Straight, Turn.Right },   // RSL
            new[] { Turn.Left, Turn.Right, Turn.Left },       // RLR
            new[] { Turn.Right, Turn.Left, Turn.Right },      // LRL
        };

        // The pieces that close `data`'s circuit at `radius`, to append after its own; warnings (crossings, the start
        // area, a validation the closed track still fails) go into `warnings` when given.
        public static bool TrySolve(TrackData data, float radius, out List<TrackDefinition.Segment> closing, out string error,
            List<string> warnings = null)
        {
            closing = null;
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.Segments == null || data.Segments.Count == 0) return Fail("there are no pieces to close.", out error);
            if (data.OpenCourse) return Fail("a one-way course is not closed (openCourse is true).", out error);
            if (!(radius >= TrackDefinition.MinRadius) || float.IsInfinity(radius))
                return Fail($"the closing radius {radius} must be at least {TrackDefinition.MinRadius} m.", out error);
            if (!TryBuild(data.Segments, out Centerline line, out error)) return false;
            if (line.TryClose(out _))
            {
                closing = new List<TrackDefinition.Segment>();
                error = null;
                return true;
            }

            TrackFrame end = line.FrameAt(line.EndS);
            float startGrade = line.EndGrade;
            float startWidth = EndHalfWidth(data, data.Segments.Count - 1);
            double x0 = end.Position.z, y0 = end.Position.x;
            double heading0 = Math.Atan2(end.Forward.x, end.Forward.z);

            List<TrackDefinition.Segment> best = null;
            double bestLength = double.MaxValue;
            string lastReason = "no Dubins path reached the start line within the closing limits.";
            for (int w = 0; w < Words.Length; w++)
            {
                if (!TryDubins(w, x0, y0, heading0, radius, out double t, out double p, out double q)) continue;
                List<(float Length, float Degrees)> level = Level(Words[w], radius, t, p, q);
                if (level.Count == 0) continue;
                if (!TryShape(level, radius, startGrade, -end.Position.y, startWidth, data.RoadHalfWidth, out List<TrackDefinition.Segment> pieces, out string reason))
                {
                    lastReason = reason;
                    continue;
                }
                var all = new List<TrackDefinition.Segment>(data.Segments);
                all.AddRange(pieces);
                if (!TryBuild(all, out Centerline closed, out reason) || !closed.TryClose(out reason))
                {
                    lastReason = "a candidate did not close: " + reason;
                    continue;
                }
                double length = 0d;
                foreach (TrackDefinition.Segment piece in pieces) length += piece.Length;
                if (length < bestLength)
                {
                    bestLength = length;
                    best = pieces;
                }
            }
            if (best == null) return Fail(lastReason, out error);
            closing = best;
            if (warnings != null) Inspect(data, best, warnings);
            error = null;
            return true;
        }

        // A closed loop from a polygon on the ground (x, z), each corner rounded by its radius (PalmCoastSegments in the
        // circuit builder, made general). The lap starts halfway along the first edge's straight, heading along it; all
        // pieces are flat and of the road's width. Fails when an edge is too short for the arcs at its two ends.
        public static bool TryFromPolygon(IReadOnlyList<Vector2> vertices, IReadOnlyList<float> radii,
            out List<TrackDefinition.Segment> segments, out string error)
        {
            segments = null;
            if (vertices == null) throw new ArgumentNullException(nameof(vertices));
            if (radii == null) throw new ArgumentNullException(nameof(radii));
            int n = vertices.Count;
            if (n < 3) return Fail("a polygon needs at least three corners.", out error);
            if (radii.Count != n) return Fail($"there are {n} corners but {radii.Count} radii.", out error);
            var turns = new float[n];
            var tangents = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 before = vertices[(i + n - 1) % n], at = vertices[i], after = vertices[(i + 1) % n];
                if ((at - before).sqrMagnitude < Degenerate || (after - at).sqrMagnitude < Degenerate)
                    return Fail($"corner {i} repeats its neighbour.", out error);
                float turn = Mathf.DeltaAngle(Yaw(at - before), Yaw(after - at));
                turns[i] = Mathf.Abs(turn) < Degenerate ? 0f : turn;
                if (turns[i] == 0f) continue;
                if (!(radii[i] >= TrackDefinition.MinRadius) || float.IsInfinity(radii[i]))
                    return Fail($"corner {i}: the radius {radii[i]} must be at least {TrackDefinition.MinRadius} m.", out error);
                if (Mathf.Abs(turns[i]) >= 180f) return Fail($"corner {i} turns straight back.", out error);
                tangents[i] = radii[i] * Mathf.Tan(Mathf.Abs(turns[i]) * 0.5f * Mathf.Deg2Rad);
            }
            var straights = new float[n];
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                straights[i] = (vertices[next] - vertices[i]).magnitude - tangents[i] - tangents[next];
                if (straights[i] < -Degenerate)
                    return Fail($"edge {i} ({(vertices[next] - vertices[i]).magnitude:F1} m) is too short for the arcs at its ends ({tangents[i] + tangents[next]:F1} m).", out error);
            }
            var result = new List<TrackDefinition.Segment>(2 * n + 1);
            AddStraight(result, straights[0] * 0.5f);
            for (int k = 1; k <= n; k++)
            {
                int i = k % n;
                if (turns[i] != 0f) result.Add(TrackDefinition.Segment.Arc(radii[i], turns[i]));
                AddStraight(result, k == n ? straights[0] * 0.5f : straights[i]);
            }
            if (!TryBuild(result, out Centerline line, out error)) return false;
            if (!line.TryClose(out string closeError)) return Fail("the rounded polygon does not close: " + closeError, out error);
            segments = result;
            error = null;
            return true;
        }

        private static void AddStraight(List<TrackDefinition.Segment> list, float length)
        {
            if (length > Degenerate) list.Add(TrackDefinition.Segment.Straight(length));
        }

        private static float Yaw(Vector2 direction) => Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;

        // Warnings about the closed track: what TrackReport says of any track, or the validation it still fails.
        private static void Inspect(TrackData data, List<TrackDefinition.Segment> closing, List<string> warnings)
        {
            TrackData closed = data.Clone();
            closed.Segments.AddRange(closing);
            if (!TrackDefinition.TryFromData(closed, "closure", out TrackDefinition definition, out string invalid))
            {
                warnings.Add("closed, but the track still fails validation: " + invalid);
                return;
            }
            try
            {
                TrackReport.CollectWarnings(definition, warnings);
            }
            finally
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(definition);
                else UnityEngine.Object.DestroyImmediate(definition);
            }
        }

        // The level path as pieces: (length, 0) for a straight, (arc length, signed degrees) for a turn, turns over a half
        // turn split in two, near-zero pieces dropped.
        private static List<(float Length, float Degrees)> Level(Turn[] word, float radius, double t, double p, double q)
        {
            var pieces = new List<(float Length, float Degrees)>(5);
            double[] amounts = { t, p, q };
            for (int k = 0; k < 3; k++)
            {
                if (word[k] == Turn.Straight)
                {
                    float length = (float)(amounts[k] * radius);
                    if (length > Degenerate) pieces.Add((length, 0f));
                    continue;
                }
                float degrees = (float)(amounts[k] * 180d / Math.PI);
                if (degrees <= Degenerate || degrees * Mathf.Deg2Rad * radius <= Degenerate) continue;
                float sign = word[k] == Turn.Right ? 1f : -1f;
                if (degrees > 180f)
                {
                    pieces.Add((0f, sign * degrees * 0.5f));
                    pieces.Add((0f, sign * degrees * 0.5f));
                }
                else pieces.Add((0f, sign * degrees));
            }
            return pieces;
        }

        // Grades and widths for the level pieces (see the class comment); splits a lone piece so the height has a grade
        // to use.
        private static bool TryShape(List<(float Length, float Degrees)> level, float radius, float startGrade, float rise,
            float startWidth, float roadWidth, out List<TrackDefinition.Segment> pieces, out string error)
        {
            pieces = null;
            if (level.Count == 1)
            {
                (float length, float degrees) = level[0];
                level = new List<(float Length, float Degrees)> { (length * 0.5f, degrees * 0.5f), (length * 0.5f, degrees * 0.5f) };
            }
            int n = level.Count;
            var lengths = new double[n];
            double total = 0d;
            for (int i = 0; i < n; i++)
            {
                lengths[i] = level[i].Degrees != 0f ? radius * Mathf.Abs(level[i].Degrees) * Mathf.Deg2Rad : level[i].Length;
                total += lengths[i];
            }
            double weight = lengths[0] * 0.5d + lengths[n - 1] * 0.5d;
            for (int i = 1; i < n - 1; i++) weight += lengths[i];
            double grade = (rise - startGrade * lengths[0] * 0.5d) / weight;
            if (!(Math.Abs(grade) <= TrackDefinition.MaxGrade))
                return Fail($"the height difference ({rise:F2} m over {total:F1} m) needs a {grade * 100d:F1}% grade, steeper than {TrackDefinition.MaxGrade * 100f:F0}%.", out error);
            if (Math.Abs(roadWidth - startWidth) > TrackDefinition.MaxWidthChange * total)
                return Fail($"the half width cannot go from {startWidth:F2} m back to {roadWidth:F2} m within {total:F1} m (at most {TrackDefinition.MaxWidthChange} a metre).", out error);
            pieces = new List<TrackDefinition.Segment>(n);
            double along = 0d;
            for (int i = 0; i < n; i++)
            {
                along += lengths[i];
                float endGrade = i == n - 1 ? 0f : (float)grade;
                float width = i == n - 1 ? 0f : (float)(startWidth + (roadWidth - startWidth) * (along / total));
                if (Mathf.Abs(width - roadWidth) < 1e-4f) width = 0f;
                pieces.Add(level[i].Degrees != 0f
                    ? TrackDefinition.Segment.Arc(radius, level[i].Degrees, endGrade, width)
                    : TrackDefinition.Segment.Straight(level[i].Length, endGrade, width));
            }
            error = null;
            return true;
        }

        // One Dubins word from (x0, y0, heading0) to the origin heading 0, in units of the radius: the first turn t, the
        // middle p (a straight's length or a turn's angle) and the last turn q, angles in radians.
        private static bool TryDubins(int word, double x0, double y0, double heading0, double radius, out double t, out double p, out double q)
        {
            t = p = q = 0d;
            double dx = -x0, dy = -y0;
            double d = Math.Sqrt(dx * dx + dy * dy) / radius;
            double theta = d > 1e-9 ? Mod2Pi(Math.Atan2(dy, dx)) : 0d;
            double alpha = Mod2Pi(heading0 - theta), beta = Mod2Pi(0d - theta);
            double sa = Math.Sin(alpha), sb = Math.Sin(beta), ca = Math.Cos(alpha), cb = Math.Cos(beta), cab = Math.Cos(alpha - beta);
            switch (word)
            {
                case 0: // LSL
                {
                    double pSq = 2d + d * d - 2d * cab + 2d * d * (sa - sb);
                    if (pSq < 0d) return false;
                    double tmp = Math.Atan2(cb - ca, d + sa - sb);
                    t = Mod2Pi(tmp - alpha);
                    p = Math.Sqrt(pSq);
                    q = Mod2Pi(beta - tmp);
                    return true;
                }
                case 1: // RSR
                {
                    double pSq = 2d + d * d - 2d * cab + 2d * d * (sb - sa);
                    if (pSq < 0d) return false;
                    double tmp = Math.Atan2(ca - cb, d - sa + sb);
                    t = Mod2Pi(alpha - tmp);
                    p = Math.Sqrt(pSq);
                    q = Mod2Pi(tmp - beta);
                    return true;
                }
                case 2: // LSR
                {
                    double pSq = -2d + d * d + 2d * cab + 2d * d * (sa + sb);
                    if (pSq < 0d) return false;
                    p = Math.Sqrt(pSq);
                    double tmp = Math.Atan2(-ca - cb, d + sa + sb) - Math.Atan2(-2d, p);
                    t = Mod2Pi(tmp - alpha);
                    q = Mod2Pi(tmp - Mod2Pi(beta));
                    return true;
                }
                case 3: // RSL
                {
                    double pSq = -2d + d * d + 2d * cab - 2d * d * (sa + sb);
                    if (pSq < 0d) return false;
                    p = Math.Sqrt(pSq);
                    double tmp = Math.Atan2(ca + cb, d - sa - sb) - Math.Atan2(2d, p);
                    t = Mod2Pi(alpha - tmp);
                    q = Mod2Pi(beta - tmp);
                    return true;
                }
                case 4: // RLR
                {
                    double tmp = (6d - d * d + 2d * cab + 2d * d * (sa - sb)) / 8d;
                    if (Math.Abs(tmp) > 1d) return false;
                    p = Mod2Pi(2d * Math.PI - Math.Acos(tmp));
                    t = Mod2Pi(alpha - Math.Atan2(ca - cb, d - sa + sb) + p * 0.5d);
                    q = Mod2Pi(alpha - beta - t + p);
                    return true;
                }
                default: // LRL
                {
                    double tmp = (6d - d * d + 2d * cab + 2d * d * (sb - sa)) / 8d;
                    if (Math.Abs(tmp) > 1d) return false;
                    p = Mod2Pi(2d * Math.PI - Math.Acos(tmp));
                    t = Mod2Pi(-alpha - Math.Atan2(ca - cb, d + sa - sb) + p * 0.5d);
                    q = Mod2Pi(Mod2Pi(beta) - alpha - t + p);
                    return true;
                }
            }
        }

        private static double Mod2Pi(double angle)
        {
            double twoPi = 2d * Math.PI;
            angle -= twoPi * Math.Floor(angle / twoPi);
            return angle >= twoPi ? 0d : angle;
        }

        // The open centerline of the pieces from the origin heading +z; a piece Centerline refuses is a reason, not a throw.
        internal static bool TryBuild(IReadOnlyList<TrackDefinition.Segment> segments, out Centerline line, out string error)
        {
            line = new Centerline(Vector3.zero, 0f);
            for (int i = 0; i < segments.Count; i++)
            {
                try
                {
                    segments[i].AppendTo(line);
                }
                catch (ArgumentOutOfRangeException e)
                {
                    line = null;
                    return Fail($"segment {i} cannot be laid: {e.Message}", out error);
                }
            }
            error = null;
            return true;
        }

        private static float EndHalfWidth(TrackData data, int index)
        {
            float own = data.Segments[index].EndHalfWidth;
            return own > 0f ? own : data.RoadHalfWidth;
        }

        private static bool Fail(string message, out string error)
        {
            error = "TrackClosureSolver: " + message;
            return false;
        }
    }
}
