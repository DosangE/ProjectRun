using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.ChainRush.Visuals;
using UnityEngine;

namespace ProtoHarness.Tests.EditMode
{
    // The race's minimap (docs/PROPOSAL_UI_MINIMAP.md): turned so the camera looks up, centred on the player.
    public sealed class MinimapLookTests
    {
        // The HUD's screen is 1600 x 900 at least, wider or higher with the window's shape (ChainRushHud.OnGUI).
        private static readonly Vector2[] Screens = { new Vector2(1600f, 900f), new Vector2(1600f, 1200f), new Vector2(2100f, 900f) };

        [TestCase(0f)]
        [TestCase(90f)]
        [TestCase(-135f)]
        [TestCase(359f)]
        public void ToMap_CameraYaw_AheadIsUpAndRightIsRight(float yaw)
        {
            var centre = new Vector3(40f, 7f, -12f);
            float radians = yaw * Mathf.Deg2Rad;
            var forward = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
            var right = new Vector3(Mathf.Cos(radians), 0f, -Mathf.Sin(radians));

            Vector2 ahead = MinimapLook.ToMap(centre + forward * 10f, centre, yaw, 2f);
            Vector2 side = MinimapLook.ToMap(centre + right * 10f + Vector3.up * 30f, centre, yaw, 2f);

            Assert.That(ahead.x, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(ahead.y, Is.EqualTo(-20f).Within(1e-3f), "Ahead is up (HUD y runs down), at 2 px a metre.");
            Assert.That(side.x, Is.EqualTo(20f).Within(1e-3f), "Right is right; the height is dropped.");
            Assert.That(side.y, Is.EqualTo(0f).Within(1e-3f));
        }

        [Test]
        public void ToMap_GroundPlaneOverload_MatchesTheWorldOne()
        {
            Vector2 fromWorld = MinimapLook.ToMap(new Vector3(3f, 50f, 8f), new Vector3(-1f, 0f, 2f), 33f, 1.5f);
            Vector2 fromGround = MinimapLook.ToMap(new Vector2(3f, 8f), new Vector2(-1f, 2f), 33f, 1.5f);
            Assert.That(Vector2.Distance(fromWorld, fromGround), Is.LessThan(1e-4f));
        }

        [Test]
        public void IsWithin_OnTheRim_IsInside_PastItIsNot()
        {
            Assert.That(MinimapLook.IsWithin(new Vector2(0f, -130f), 130f), Is.True);
            Assert.That(MinimapLook.IsWithin(new Vector2(92f, 92f), 130f), Is.False, "130.1 px from the centre.");
            Assert.That(MinimapLook.IsWithin(Vector2.zero, 130f), Is.True);
        }

        [Test]
        public void Yaw_OfAForwardVector_IsItsHeading()
        {
            Assert.That(MinimapLook.Yaw(Vector3.forward), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(MinimapLook.Yaw(Vector3.right), Is.EqualTo(90f).Within(1e-4f));
            Assert.That(MinimapLook.Yaw(new Vector3(-1f, -0.4f, 0f)), Is.EqualTo(-90f).Within(1e-4f), "A camera looking down still has its heading.");
        }

        [Test]
        public void FollowYaw_NoLag_IsTheCameraYawAndStopsTheTurn()
        {
            float velocity = 50f;
            Assert.That(MinimapLook.FollowYaw(10f, 70f, ref velocity, 0f, 1f / 60f), Is.EqualTo(70f));
            Assert.That(velocity, Is.EqualTo(0f));
        }

        [Test]
        public void FollowYaw_Lag_TrailsTheCameraThenReachesIt()
        {
            float velocity = 0f, shown = 0f;
            shown = MinimapLook.FollowYaw(shown, 60f, ref velocity, MinimapLook.DefaultTurnLag, 1f / 60f);
            Assert.That(shown, Is.GreaterThan(0f).And.LessThan(60f), "One frame on it has started to turn, not arrived.");
            for (int frame = 0; frame < 120; frame++) shown = MinimapLook.FollowYaw(shown, 60f, ref velocity, MinimapLook.DefaultTurnLag, 1f / 60f);
            Assert.That(shown, Is.EqualTo(60f).Within(0.5f), "Two seconds on it has caught up.");
        }

        [Test]
        public void FollowYaw_AcrossNorth_TurnsTheShortWay()
        {
            float velocity = 0f;
            float shown = MinimapLook.FollowYaw(359f, 1f, ref velocity, MinimapLook.DefaultTurnLag, 1f / 60f);
            float turned = Mathf.DeltaAngle(359f, shown);
            Assert.That(turned, Is.GreaterThan(0f).And.LessThanOrEqualTo(2f), "Two degrees forward, not 358 back.");
        }

        [Test]
        public void FollowYaw_NegativeLag_Throws()
        {
            float velocity = 0f;
            Assert.Throws<ArgumentOutOfRangeException>(() => MinimapLook.FollowYaw(0f, 10f, ref velocity, -0.1f, 1f / 60f));
        }

        [Test]
        public void Frame_RightOrLeft_SitsAtTheMiddleOfThatEdge()
        {
            Rect right = MinimapLook.Frame(false, 1600f, 900f, 260f, 64f);
            Rect left = MinimapLook.Frame(true, 1600f, 900f, 260f, 64f);
            Assert.That(right, Is.EqualTo(new Rect(1276f, 320f, 260f, 260f)));
            Assert.That(left, Is.EqualTo(new Rect(64f, 320f, 260f, 260f)));
            Assert.Throws<ArgumentOutOfRangeException>(() => MinimapLook.Frame(false, 1600f, 900f, 0f, 64f));
            Assert.Throws<ArgumentOutOfRangeException>(() => MinimapLook.Frame(false, 1600f, 900f, 260f, -1f));
        }

        // The race HUD's corners as ChainRushHud draws them (copied from DrawHeader and DrawPlay; change both together):
        // the progress bar, the lap and clock, the speed with its marks, and the bot race's place.
        private static IEnumerable<Rect> HudCorners(float width, float height)
        {
            yield return new Rect(66f, 163f, 300f, 4f);
            yield return new Rect(width - 330f, 31f, 266f, 72f);
            yield return new Rect(width - 226f, 100f, 190f, 58f);
            yield return new Rect(width - 346f, height - 302f, 274f, 124f);
            yield return new Rect(width - 150f, height - 169f, 90f, 26f);
            yield return new Rect(width - 332f, height - 125f, 20 * 13f, 5f);
            yield return new Rect(64f, height - 236f, 320f, 120f);
        }

        [Test]
        public void Frame_DefaultSize_ClearsTheHudCornersOnEveryScreen()
        {
            foreach (Vector2 screen in Screens)
                foreach (bool left in new[] { false, true })
                {
                    Rect map = MinimapLook.Frame(left, screen.x, screen.y, MinimapLook.DefaultDiameter, MinimapLook.DefaultMargin);
                    Assert.That(map.xMin, Is.GreaterThanOrEqualTo(0f));
                    Assert.That(map.xMax, Is.LessThanOrEqualTo(screen.x));
                    foreach (Rect corner in HudCorners(screen.x, screen.y))
                        Assert.That(map.Overlaps(corner), Is.False, $"{screen} {(left ? "left" : "right")}: the map over {corner}.");
                }
        }

        [Test]
        public void OpponentColor_EachApartFromTheOthersThePlayerAndTheGhost()
        {
            int count = MinimapLook.OpponentColorCount;
            Assert.That(count, Is.GreaterThanOrEqualTo(3), "A bot race has three opponents.");
            for (int i = 0; i < count; i++)
            {
                Color color = MinimapLook.OpponentColor(i);
                Assert.That(Distance(color, MinimapLook.PlayerColor), Is.GreaterThan(0.3f), $"Opponent {i} against the player.");
                Assert.That(Distance(color, MinimapLook.GhostColor), Is.GreaterThan(0.3f), $"Opponent {i} against the ghost.");
                for (int k = 0; k < i; k++)
                    Assert.That(Distance(color, MinimapLook.OpponentColor(k)), Is.GreaterThan(0.3f), $"Opponents {k} and {i}.");
            }
            Assert.That(MinimapLook.OpponentColor(count), Is.EqualTo(MinimapLook.OpponentColor(0)), "Past the last colour it goes round.");
            Assert.Throws<ArgumentOutOfRangeException>(() => MinimapLook.OpponentColor(-1));
        }

        private static float Distance(Color a, Color b) =>
            Mathf.Sqrt((a.r - b.r) * (a.r - b.r) + (a.g - b.g) * (a.g - b.g) + (a.b - b.b) * (a.b - b.b));

        [Test]
        public void AddLine_Straight_DotsEveryTwoMetresBothEndsIncluded()
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(10f);
            var road = new List<Vector2>();
            var gapDots = new List<Vector2>();
            MinimapLook.AddLine(line, 0d, 10d, null, 0f, road, gapDots);
            Assert.That(road.Count, Is.EqualTo(6));
            Assert.That(gapDots, Is.Empty);
            for (int i = 0; i < road.Count; i++)
                Assert.That(Vector2.Distance(road[i], new Vector2(0f, i * 2f)), Is.LessThan(1e-3f), $"Dot {i}.");
        }

        private static bool HasDotAt(List<Vector2> dots, float z) => dots.Exists(d => Mathf.Abs(d.y - z) < 1e-3f);

        [Test]
        public void AddLine_AcrossAGap_StopsTheRoadClearOfItAndDotsItThinly()
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(40f);
            var road = new List<Vector2>();
            var gapDots = new List<Vector2>();
            var gaps = new List<(double Start, double End)> { (10d, 30d) };
            MinimapLook.AddLine(line, 0d, 40d, gaps, 3f, road, gapDots);
            // Road: 0..6 and 34..40; 8, 10, 30 and 32 are within 3 m of an edge. Gap: every other 2 m step from its start.
            Assert.That(road.Count, Is.EqualTo(8));
            foreach (float z in new[] { 8f, 10f, 30f, 32f })
                Assert.That(HasDotAt(road, z), Is.False, $"No road dot at {z} m, within the edge clearance.");
            foreach (float z in new[] { 6f, 34f })
                Assert.That(HasDotAt(road, z), Is.True, $"A road dot at {z} m.");
            Assert.That(gapDots.Count, Is.EqualTo(4));
            foreach (float z in new[] { 14f, 18f, 22f, 26f })
                Assert.That(HasDotAt(gapDots, z), Is.True, $"A gap dot at {z} m.");
        }

        // STADIUM's gap is 6 m (Circuit_Stadium.asset), less than one road dot across at the default scale: without the
        // clearance the two road ends overlapped and the map showed no gap (Codex review 2026-12-04).
        [Test]
        public void AddLine_ShortGapAtTheDefaultScale_LeavesTheRoadEndsApart()
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(40f);
            var road = new List<Vector2>();
            var gapDots = new List<Vector2>();
            float perMetre = MinimapLook.DefaultDiameter * 0.5f / MinimapLook.DefaultRadius;
            float clear = MinimapLook.TrackDot * 0.5f / perMetre;
            MinimapLook.AddLine(line, 0d, 40d, new List<(double Start, double End)> { (17d, 23d) }, clear, road, gapDots);
            float before = float.MinValue, after = float.MaxValue;
            foreach (Vector2 dot in road)
            {
                if (dot.y < 20f) before = Mathf.Max(before, dot.y);
                else after = Mathf.Min(after, dot.y);
            }
            // The road dots' rims (half a TrackDot each) end at or before the gap's edges.
            Assert.That((17f - before) * perMetre, Is.GreaterThanOrEqualTo(MinimapLook.TrackDot * 0.5f - 1e-3f));
            Assert.That((after - 23f) * perMetre, Is.GreaterThanOrEqualTo(MinimapLook.TrackDot * 0.5f - 1e-3f));
        }

        [Test]
        public void AddLine_BadArguments_Throw()
        {
            var line = new Centerline(Vector3.zero, 0f);
            line.AppendStraight(10f);
            var road = new List<Vector2>();
            var gapDots = new List<Vector2>();
            Assert.Throws<ArgumentOutOfRangeException>(() => MinimapLook.AddLine(line, 5d, 5d, null, 0f, road, gapDots));
            Assert.Throws<ArgumentOutOfRangeException>(() => MinimapLook.AddLine(line, 0d, 10d, null, -1f, road, gapDots));
            Assert.Throws<ArgumentNullException>(() => MinimapLook.AddLine(null, 0d, 10d, null, 0f, road, gapDots));
            Assert.Throws<ArgumentNullException>(() => MinimapLook.AddLine(line, 0d, 10d, null, 0f, null, gapDots));
            Assert.Throws<ArgumentNullException>(() => MinimapLook.AddLine(line, 0d, 10d, null, 0f, road, null));
        }

        [Test]
        public void BuildDisc_IsTheSizeAsked_TooSmallThrows()
        {
            Texture2D disc = MinimapLook.BuildDisc(16);
            try
            {
                Assert.That(disc.width, Is.EqualTo(16));
                Assert.That(disc.height, Is.EqualTo(16));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(disc);
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => MinimapLook.BuildDisc(3));
        }

        [Test]
        public void TryToMap_MatchesToMapWithinReach_AndRejectsPastReach()
        {
            const float Yaw = 37f, PerMetre = 1.5f, Reach = 100f;
            float rad = Yaw * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad), cos = Mathf.Cos(rad);
            var centre = new Vector2(12f, -8f);
            var inside = new Vector2(52f, 22f); // distance 50 m <= 100 m
            var outsideAxis = new Vector2(120f, -8f); // dx 108 m > 100 m
            var outsideDiag = new Vector2(92f, 72f); // dx 80, dz 80 -> dist 113.1 m > 100 m

            Assert.That(MinimapLook.TryToMap(inside, centre, sin, cos, PerMetre, Reach, Reach * Reach, out Vector2 onMap), Is.True);
            Vector2 expected = MinimapLook.ToMap(inside, centre, Yaw, PerMetre);
            Assert.That(Vector2.Distance(onMap, expected), Is.LessThan(1e-4f));

            Assert.That(MinimapLook.TryToMap(outsideAxis, centre, sin, cos, PerMetre, Reach, Reach * Reach, out _), Is.False);
            Assert.That(MinimapLook.TryToMap(outsideDiag, centre, sin, cos, PerMetre, Reach, Reach * Reach, out _), Is.False);
        }

        [Test]
        public void BuildPlayerTriangle_PointsUpWithInkOutline()
        {
            const int Size = MinimapLook.PlayerTriangleTextureSize;
            var ink = new Color(0.05f, 0.05f, 0.1f, 1f);
            Color32 ink32 = ink;
            Color32 fill32 = MinimapLook.PlayerColor;

            Color32[] pixels = MinimapLook.BuildPlayerTrianglePixels(ink, MinimapLook.PlayerColor);
            Assert.That(pixels.Length, Is.EqualTo(Size * Size));
            // Centre is white fill; corners are clear.
            Assert.That(pixels[32 * Size + 32], Is.EqualTo(fill32), "Centre is white fill.");
            Assert.That(pixels[0].a, Is.EqualTo(0), "Bottom-left corner is clear.");
            Assert.That(pixels[(Size - 1) * Size + (Size - 1)].a, Is.EqualTo(0), "Top-right corner is clear.");
            // Orientation: wide base in the lower half (y=11), narrow tip in the upper half (y=51).
            Assert.That(pixels[11 * Size + 20], Is.EqualTo(fill32), "Wide base fills left side of lower half.");
            Assert.That(pixels[11 * Size + 43], Is.EqualTo(fill32), "Wide base fills right side of lower half.");
            Assert.That(pixels[51 * Size + 32], Is.EqualTo(fill32), "Narrow tip fills centre of upper half.");
            Assert.That(pixels[51 * Size + 20].a, Is.EqualTo(0), "Upper half left of tip is clear.");
            Assert.That(pixels[51 * Size + 43].a, Is.EqualTo(0), "Upper half right of tip is clear.");
            // Ink outline above the tip and below the base.
            Assert.That(pixels[54 * Size + 32], Is.EqualTo(ink32), "Ink outline caps the upward tip.");
            Assert.That(pixels[6 * Size + 32], Is.EqualTo(ink32), "Ink outline borders the bottom base.");

            Texture2D tri = MinimapLook.BuildPlayerTriangle(ink, MinimapLook.PlayerColor);
            try
            {
                Assert.That(tri.width, Is.EqualTo(Size));
                Assert.That(tri.height, Is.EqualTo(Size));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tri);
            }
        }
    }
}
