using System;
using System.Collections.Generic;
using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.ChainRush.Visuals
{
    // The race's minimap (user 2026-12-02, docs/PROPOSAL_UI_MINIMAP.md): a round map at the middle of the screen's left
    // or right edge, centred on the player and turned so the camera's view points up. Positions are XZ only (heights are
    // dropped: a deck over a road is drawn as one more line). HUD units, y down. No clock or state of its own.
    public static class MinimapLook
    {
        // M1: metres from the centre to the rim, the map's diameter and its gap from the screen's edge (HUD px).
        public const float DefaultRadius = 120f;
        public const float DefaultDiameter = 260f;
        public const float DefaultMargin = 64f;
        // M2: how far the map's turn lags the camera's (Mathf.SmoothDampAngle's smooth time); 0 follows the camera exactly.
        public const float DefaultTurnLag = 0.25f;
        // M3: the dark disc under the map, faint so the scenery still shows through.
        public static readonly Color Backdrop = new Color(0f, 0f, 0f, 0.35f);
        // The track is a run of round dots this far apart along each line and this wide, overlapping into a thick line
        // (10 px: the user's play check 2026-12-04 found 7 px "너무 얇아 보여서 … 좀더 굵게").
        public const float TrackSpacing = 2f;
        public const float TrackDot = 10f;
        // M8: across a gap the line goes thin and dotted (a GapDot every other sample), and the road's dots stop where
        // their rim would reach into the gap, so even STADIUM's 6 m gap (about 6.5 px at the default scale, less than one
        // TrackDot) shows the road breaking off (Codex review 2026-12-04).
        public const float GapDot = 3f;
        // M4 (user 2026-12-04): the player a white triangle, the ghost grey, each opponent its own colour; every mark has
        // an ink outline MarkEdge wide, so the white triangle still reads on the white track line.
        public const float RacerDot = 12f;
        public const float MarkEdge = 2f;
        public static readonly Color TrackColor = Color.white;
        public static readonly Color PlayerColor = Color.white;
        public static readonly Color GhostColor = new Color(0.62f, 0.62f, 0.62f);
        // By opponent index, then round again (M7's races may have more racers than colours).
        private static readonly Color[] OpponentColors =
        {
            new Color(1f, 0.42f, 0.36f),   // coral
            new Color(1f, 0.84f, 0.22f),   // yellow
            new Color(0.36f, 0.72f, 1f),   // sky
            new Color(0.78f, 0.5f, 1f),    // violet
            new Color(0.5f, 0.92f, 0.42f), // green
            new Color(0.2f, 0.9f, 0.75f),  // teal
        };
        // The player's triangle: TriangleColumns columns TriangleColumn wide, the first TriangleBase tall and each next
        // TriangleStep shorter, pointing up from the map's centre.
        public const int TriangleColumns = 9;
        public const float TriangleColumn = 2.5f, TriangleBase = 18f, TriangleStep = 2f;
        // Baked player-triangle texture square in HUD pixels (centred on the map centre) and its 2x supersampled texel size.
        public const float PlayerTriangleHudSize = 32f;
        public const int PlayerTriangleTextureSize = 64;

        public static int OpponentColorCount => OpponentColors.Length;

        public static Color OpponentColor(int index)
        {
            if (index < 0) throw new ArgumentOutOfRangeException(nameof(index), index, "An opponent index is 0 or more.");
            return OpponentColors[index % OpponentColors.Length];
        }

        // The heading a forward vector points in, degrees about +y with 0 = +z, as RunnerMotor.Heading.
        public static float Yaw(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        // Where a world point lies on the map, from the map's centre (the player at centre), turned so yawDegrees points
        // up: ahead is up (-y), to the right is +x.
        public static Vector2 ToMap(Vector3 world, Vector3 centre, float yawDegrees, float pixelsPerMetre) =>
            ToMap(new Vector2(world.x, world.z), new Vector2(centre.x, centre.z), yawDegrees, pixelsPerMetre);

        // The same with both points already on the ground plane (x, z), as AddLine keeps the track's dots.
        public static Vector2 ToMap(Vector2 worldXZ, Vector2 centreXZ, float yawDegrees, float pixelsPerMetre)
        {
            float dx = worldXZ.x - centreXZ.x, dz = worldXZ.y - centreXZ.y;
            float radians = yawDegrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);
            float ahead = dx * sin + dz * cos;
            float right = dx * cos - dz * sin;
            return new Vector2(right * pixelsPerMetre, -ahead * pixelsPerMetre);
        }

        // Same as ToMap, using precomputed sin/cos of yawDegrees and rejecting points outside worldReach before rotating.
        // Returns false when the point lies past worldReach; true with onMap in HUD pixels (y down) when inside.
        public static bool TryToMap(Vector2 worldXZ, Vector2 centreXZ, float sin, float cos, float perMetre,
            float worldReach, float worldReachSq, out Vector2 onMap)
        {
            float dx = worldXZ.x - centreXZ.x;
            if (dx > worldReach || dx < -worldReach)
            {
                onMap = default;
                return false;
            }
            float dz = worldXZ.y - centreXZ.y;
            if (dz > worldReach || dz < -worldReach)
            {
                onMap = default;
                return false;
            }
            if (dx * dx + dz * dz > worldReachSq)
            {
                onMap = default;
                return false;
            }
            float ahead = dx * sin + dz * cos;
            float right = dx * cos - dz * sin;
            onMap = new Vector2(right * perMetre, -ahead * perMetre);
            return true;
        }

        // Whether a point on the map (ToMap) is within radius px of its centre.
        public static bool IsWithin(Vector2 onMap, float radius) => onMap.sqrMagnitude <= radius * radius;

        // The map's turn one frame on: toward the camera's yaw the short way round, lagSeconds behind it; at 0 exactly the
        // camera's (SmoothDampAngle would turn a 0 smooth time into its smallest positive one).
        public static float FollowYaw(float shown, float cameraYaw, ref float velocity, float lagSeconds, float deltaTime)
        {
            if (lagSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(lagSeconds), lagSeconds, "A lag is 0 or more.");
            if (lagSeconds == 0f)
            {
                velocity = 0f;
                return cameraYaw;
            }
            return Mathf.SmoothDampAngle(shown, cameraYaw, ref velocity, lagSeconds, Mathf.Infinity, deltaTime);
        }

        // The map's square on the HUD: vertically centred, margin in from the left or the right edge.
        public static Rect Frame(bool left, float width, float height, float diameter, float margin)
        {
            if (diameter <= 0f) throw new ArgumentOutOfRangeException(nameof(diameter), diameter, "A diameter is positive.");
            if (margin < 0f) throw new ArgumentOutOfRangeException(nameof(margin), margin, "A margin is 0 or more.");
            float x = left ? margin : width - margin - diameter;
            return new Rect(x, (height - diameter) * 0.5f, diameter, diameter);
        }

        // Adds the track's samples between from and to on a line (XZ, TrackSpacing apart, both ends included): road samples
        // to road, and inside a gap (gaps: S ranges on this line, or null) every other sample to gapDots. Road samples within
        // edgeClear metres of a gap's edge are left out, so a road dot's rim ends at the gap (the HUD passes half a TrackDot
        // in metres at its scale).
        public static void AddLine(Centerline line, double from, double to, IReadOnlyList<(double Start, double End)> gaps,
            float edgeClear, List<Vector2> road, List<Vector2> gapDots)
        {
            if (line == null) throw new ArgumentNullException(nameof(line));
            if (road == null) throw new ArgumentNullException(nameof(road));
            if (gapDots == null) throw new ArgumentNullException(nameof(gapDots));
            if (!(to > from)) throw new ArgumentOutOfRangeException(nameof(to), to, "A line's end is after its start.");
            if (!(edgeClear >= 0f)) throw new ArgumentOutOfRangeException(nameof(edgeClear), edgeClear, "An edge clearance is 0 or more.");
            int count = Math.Max(1, (int)Math.Ceiling((to - from) / TrackSpacing));
            for (int i = 0; i <= count; i++)
            {
                double s = from + (to - from) * i / count;
                int inGap = GapAt(s, gaps);
                List<Vector2> into;
                if (inGap >= 0)
                {
                    if ((int)Math.Floor((s - gaps[inGap].Start) / TrackSpacing) % 2 == 1) continue;
                    into = gapDots;
                }
                else
                {
                    if (NearGapEdge(s, gaps, edgeClear)) continue;
                    into = road;
                }
                Vector3 point = line.FrameAt(s).Position;
                into.Add(new Vector2(point.x, point.z));
            }
        }

        private static int GapAt(double s, IReadOnlyList<(double Start, double End)> gaps)
        {
            if (gaps == null) return -1;
            for (int i = 0; i < gaps.Count; i++)
                if (s > gaps[i].Start && s < gaps[i].End) return i;
            return -1;
        }

        private static bool NearGapEdge(double s, IReadOnlyList<(double Start, double End)> gaps, float edgeClear)
        {
            if (gaps == null) return false;
            for (int i = 0; i < gaps.Count; i++)
                if (Math.Abs(s - gaps[i].Start) < edgeClear || Math.Abs(s - gaps[i].End) < edgeClear) return true;
            return false;
        }

        // A white disc on a clear square, its rim smoothed over one pixel, to tint and stretch for every round mark. The
        // caller owns (and destroys) it.
        public static Texture2D BuildDisc(int size)
        {
            if (size < 4) throw new ArgumentOutOfRangeException(nameof(size), size, "A disc is at least 4 px.");
            var pixels = new Color32[size * size];
            float centre = (size - 1) * 0.5f, rim = size * 0.5f - 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x - centre, dy = y - centre;
                    float alpha = Mathf.Clamp01(rim - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Minimap Disc",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        // Pre-baked player triangle pixels (centred in PlayerTriangleHudSize, pointing up, y=0 bottom).
        public static Color32[] BuildPlayerTrianglePixels(Color ink, Color fill)
        {
            const int Size = PlayerTriangleTextureSize;
            float scale = Size / PlayerTriangleHudSize;
            float centre = (Size - 1) * 0.5f;
            var pixels = new Color32[Size * Size];
            Color32 ink32 = ink;
            Color32 fill32 = fill;
            float bottomHud = TriangleColumns * TriangleColumn * 0.5f;

            for (int i = 0; i <= TriangleColumns; i++)
            {
                float wide = TriangleBase + MarkEdge * 2f - i * TriangleStep;
                float topHud = bottomHud + MarkEdge - (i + 1) * TriangleColumn;
                FillHudRect(pixels, Size, centre, scale, -wide * 0.5f, topHud, wide, TriangleColumn, ink32);
            }
            for (int i = 0; i < TriangleColumns; i++)
            {
                float wide = TriangleBase - i * TriangleStep;
                float topHud = bottomHud - (i + 1) * TriangleColumn;
                FillHudRect(pixels, Size, centre, scale, -wide * 0.5f, topHud, wide, TriangleColumn, fill32);
            }
            return pixels;
        }

        // Pre-baked player triangle (centred in PlayerTriangleHudSize, pointing up) so the HUD draws it in 1 call instead
        // of 19 stacked rows. Caller owns (and destroys) the returned texture.
        public static Texture2D BuildPlayerTriangle(Color ink, Color fill)
        {
            const int Size = PlayerTriangleTextureSize;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "Minimap Player Triangle",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            texture.SetPixels32(BuildPlayerTrianglePixels(ink, fill));
            texture.Apply(false, true);
            return texture;
        }

        // Paints a HUD-relative rect (origin at centre, y down) into a Texture2D pixel buffer (y up).
        private static void FillHudRect(Color32[] pixels, int size, float centre, float scale,
            float xHud, float yTopHud, float widthHud, float heightHud, Color32 color)
        {
            int xMin = Mathf.Max(0, Mathf.FloorToInt(centre + xHud * scale));
            int xMax = Mathf.Min(size, Mathf.CeilToInt(centre + (xHud + widthHud) * scale));
            // HUD y runs down; Texture2D y runs up.
            int yMin = Mathf.Max(0, Mathf.FloorToInt(centre - (yTopHud + heightHud) * scale));
            int yMax = Mathf.Min(size, Mathf.CeilToInt(centre - yTopHud * scale));
            for (int y = yMin; y < yMax; y++)
            {
                int row = y * size;
                for (int x = xMin; x < xMax; x++) pixels[row + x] = color;
            }
        }
    }
}
