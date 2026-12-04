using System;
using System.Collections.Generic;
using NUnit.Framework;
using ProtoHarness.ChainRush.Visuals;
using UnityEngine;

namespace ProtoHarness.Tests.EditMode
{
    public sealed class FeedbackLookTests
    {
        // The HUD's screen is 1600 x 900 at least, wider or higher with the window's shape (ChainRushHud.OnGUI).
        private static readonly Vector2[] Screens = { new Vector2(1600f, 900f), new Vector2(1600f, 1200f), new Vector2(2100f, 900f) };

        // Every half the HUD draws a pinned pole at: waiting (pulsing, or grey at the pulse's smallest), just offered, hooked.
        private static IEnumerable<float> PoleHalves()
        {
            float edge = FeedbackLook.PoleMarkHalf * FeedbackLook.PoleTargetScale * FeedbackLook.EdgeTargetScale;
            yield return FeedbackLook.PolePulseMin * edge;
            yield return FeedbackLook.PolePulseMax * edge;
            yield return FeedbackLook.PoleEnterScale * edge;
            yield return FeedbackLook.BracketStartScale * edge;
        }

        // Off the screen toward every side and corner, and every 5° between, far and just past the edge; a target behind
        // the camera comes in mirrored through the center, which is one of these too.
        private static IEnumerable<Vector2> OffScreenPoints(Vector2 screen)
        {
            Vector2 center = screen * 0.5f;
            for (int degrees = 0; degrees < 360; degrees += 5)
            {
                float radians = degrees * Mathf.Deg2Rad;
                var toward = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
                yield return center + toward * 5000f;
                yield return center + toward * (screen.magnitude * 0.5f + 1f);
            }
            yield return new Vector2(-1f, -1f);
            yield return new Vector2(screen.x + 1f, -1f);
            yield return new Vector2(-1f, screen.y + 1f);
            yield return new Vector2(screen.x + 1f, screen.y + 1f);
        }

        [Test]
        public void PinToEdge_PoleAtEverySize_KeepsTheMarkAndItsArrowOnTheScreen()
        {
            foreach (Vector2 screen in Screens)
                foreach (Vector2 point in OffScreenPoints(screen))
                    foreach (float half in PoleHalves())
                        AssertOnScreen(screen, point, FeedbackLook.EdgeShape.Diamond, FeedbackLook.PoleEdgeRoom, half);
        }

        [Test]
        public void PinToEdge_TutorialGoal_KeepsTheSquareAndItsArrowOnTheScreen()
        {
            foreach (Vector2 screen in Screens)
                foreach (Vector2 point in OffScreenPoints(screen))
                    AssertOnScreen(screen, point, FeedbackLook.EdgeShape.Square, FeedbackLook.GoalEdgeRoom, FeedbackLook.GoalEdgeRoom);
        }

        [Test]
        public void PinToEdge_AnySize_StaysAtLeastEdgeInsetInside()
        {
            var screen = new Vector2(1600f, 900f);
            foreach (Vector2 point in OffScreenPoints(screen))
            {
                Vector2 pinned = FeedbackLook.PinToEdge(point, screen.x, screen.y, FeedbackLook.EdgeShape.Square, 0f, 0f, out _);
                Assert.That(pinned.x, Is.InRange(FeedbackLook.EdgeInset - 0.01f, screen.x - FeedbackLook.EdgeInset + 0.01f), $"toward {point}");
                Assert.That(pinned.y, Is.InRange(FeedbackLook.EdgeInset - 0.01f, screen.y - FeedbackLook.EdgeInset + 0.01f), $"toward {point}");
            }
        }

        [Test]
        public void PoleEdgeRoom_CoversEverySizeThePoleTakesOverTime()
        {
            float edge = FeedbackLook.PoleMarkHalf * FeedbackLook.PoleTargetScale * FeedbackLook.EdgeTargetScale;
            for (float since = 0f; since < 3f; since += 0.005f)
            {
                Assert.That(FeedbackLook.PoleScale(since) * edge, Is.LessThanOrEqualTo(FeedbackLook.PoleEdgeRoom + 1e-4f), $"waiting, {since} s");
                Assert.That(FeedbackLook.BracketScale(since) * edge, Is.LessThanOrEqualTo(FeedbackLook.PoleEdgeRoom + 1e-4f), $"hooked, {since} s");
            }
        }

        [Test]
        public void PoleReadyRadius_StaysOutsideBiteBandAcrossPulseAndEntry()
        {
            float halfWidth = FeedbackLook.PoleReadyWidth * 0.5f;
            for (float since = 0f; since <= 2f; since += 0.005f)
            {
                float radius = FeedbackLook.PoleReadyRadius(since);
                Assert.That(radius - halfWidth, Is.GreaterThan(SwingLook.BiteBandRadius), $"since {since} s");
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => FeedbackLook.PoleReadyRadius(float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => FeedbackLook.PoleReadyRadius(float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => FeedbackLook.PoleReadyRadius(float.NegativeInfinity));
        }

        [Test]
        public void PinToEdge_MarkTooLargeForTheScreen_Throws()
            => Assert.Throws<ArgumentOutOfRangeException>(() =>
                FeedbackLook.PinToEdge(new Vector2(5000f, 450f), 1600f, 900f, FeedbackLook.EdgeShape.Square, 500f, 500f, out _));

        [Test]
        public void PinToEdge_DrawnLargerThanItsRoom_Throws()
            => Assert.Throws<ArgumentOutOfRangeException>(() =>
                FeedbackLook.PinToEdge(new Vector2(5000f, 450f), 1600f, 900f, FeedbackLook.EdgeShape.Diamond,
                    FeedbackLook.PoleEdgeRoom, FeedbackLook.PoleEdgeRoom + 1f, out _));

        // The bounds PinToEdge plans with must cover what is drawn, worked out here from the drawing itself.
        [Test]
        public void EdgePinBounds_CoversWhatTheHudDraws()
        {
            var screen = new Vector2(1600f, 900f);
            foreach (Vector2 point in OffScreenPoints(screen))
                foreach (float half in PoleHalves())
                {
                    Vector2 pinned = FeedbackLook.PinToEdge(point, screen.x, screen.y, FeedbackLook.EdgeShape.Diamond, FeedbackLook.PoleEdgeRoom, half, out Vector2 direction);
                    Rect planned = FeedbackLook.EdgePinBounds(pinned, direction, FeedbackLook.EdgeShape.Diamond, half);
                    Rect drawn = Drawn(pinned, direction, FeedbackLook.EdgeShape.Diamond, half);
                    Assert.That(planned.xMin <= drawn.xMin + 0.01f && planned.yMin <= drawn.yMin + 0.01f
                        && planned.xMax >= drawn.xMax - 0.01f && planned.yMax >= drawn.yMax - 0.01f, $"planned {planned}, drawn {drawn}");
                }
        }

        private static void AssertOnScreen(Vector2 screen, Vector2 point, FeedbackLook.EdgeShape shape, float room, float half)
        {
            Vector2 pinned = FeedbackLook.PinToEdge(point, screen.x, screen.y, shape, room, half, out Vector2 direction);
            Rect bounds = Drawn(pinned, direction, shape, half);
            const float Slack = 0.01f;
            Assert.That(bounds.xMin >= -Slack && bounds.yMin >= -Slack && bounds.xMax <= screen.x + Slack && bounds.yMax <= screen.y + Slack,
                $"{shape} of half {half:F2} toward {point} on {screen.x} x {screen.y}: drawn over {bounds}");
        }

        // What ChainRushHud draws for a pinned mark, from its drawing code rather than FeedbackLook's own extent: the
        // mark's ink outline (DrawTarget's corners MarkEdge outside the square, DrawPoleMark's square turned 45° with
        // MarkEdge round each side) and every ink column of DrawArrow, turned to direction at EdgeArrowAt.
        private static Rect Drawn(Vector2 pinned, Vector2 direction, FeedbackLook.EdgeShape shape, float half)
        {
            float mark = shape == FeedbackLook.EdgeShape.Square
                ? half + FeedbackLook.MarkEdge
                : (half * Mathf.Sqrt(2f) * 0.5f + FeedbackLook.MarkEdge) * Mathf.Sqrt(2f);
            Vector2 min = pinned - new Vector2(mark, mark), max = pinned + new Vector2(mark, mark);
            Vector2 at = FeedbackLook.EdgeArrowAt(pinned, direction, shape, half);
            var across = new Vector2(-direction.y, direction.x);
            for (int i = 0; i <= FeedbackLook.ArrowColumns; i++)
            {
                float tall = FeedbackLook.ArrowBase + FeedbackLook.ArrowEdge * 2f - i * FeedbackLook.ArrowStep;
                float left = i * FeedbackLook.ArrowColumn - FeedbackLook.ArrowEdge;
                foreach (float along in new[] { left, left + FeedbackLook.ArrowColumn })
                    foreach (float side in new[] { -tall * 0.5f, tall * 0.5f })
                    {
                        Vector2 corner = at + direction * along + across * side;
                        min = Vector2.Min(min, corner);
                        max = Vector2.Max(max, corner);
                    }
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
