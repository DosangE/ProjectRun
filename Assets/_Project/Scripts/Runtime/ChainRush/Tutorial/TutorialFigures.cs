using System;
using ProtoHarness.ChainRush.Visuals;
using UnityEngine;

namespace ProtoHarness.ChainRush.Tutorial
{
    // Briefing illustrations in a fixed local canvas. Only value types and cached caller styles are used per draw;
    // the target, off-screen arrow and gauge are the live HUD's own drawing functions.
    public static class TutorialFigures
    {
        public enum Kind { Goal, Drive, Turn, Reverse, Pole, Rope, Gauge, Boost }

        public static void Draw(Kind kind, Rect area, GUIStyle keys, GUIStyle small, GUIStyle poleKey, Color goalColor)
        {
            NightUi.Block(area, NightUi.Background);
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Min(area.width / 1000f, area.height / 260f);
            GUI.matrix = previous * Matrix4x4.TRS(
                new Vector3(area.center.x - 500f * scale, area.center.y - 130f * scale, 0f),
                Quaternion.identity, new Vector3(scale, scale, 1f));
            // The briefing can be read while the game waits, so its gauge breathes on the unscaled clock.
            float breath = ChainRushHud.SlotBreath(Time.unscaledTime);
            switch (kind)
            {
                case Kind.Goal:
                    NightUi.Block(new Rect(258, 45, 12, 155), goalColor);
                    Ellipse(new Vector2(264, 204), 80, 20, 0, 360, goalColor);
                    ChainRushHud.DrawTarget(264, 112, 1.5f, goalColor, 0f);
                    CenteredLabel(new Rect(219, 67, 90, 90), "GOAL", small);
                    ChainRushHud.DrawTarget(704, 128, 1f, goalColor, 0f);
                    CenteredLabel(new Rect(674, 98, 60, 60), "GOAL", small);
                    ChainRushHud.DrawArrow(new Vector2(754, 128), Vector2.right, goalColor);
                    GUI.Label(new Rect(170, 226, 280, 28), "빛기둥 · 목표 표시", small);
                    GUI.Label(new Rect(600, 200, 330, 28), "화면 밖 목표의 방향", small);
                    break;
                case Kind.Drive:
                    Key(220, 100, 72, "↑", keys);
                    ChainRushHud.DrawArrow(new Vector2(348, 136), Vector2.right, NightUi.Accent);
                    Runner(new Vector2(450, 136), Vector2.right);
                    Key(640, 100, 72, "↓", keys);
                    NightUi.Block(new Rect(784, 72, 10, 96), goalColor);
                    Ellipse(new Vector2(789, 170), 46, 13, 0, 360, goalColor);
                    GUI.Label(new Rect(220, 200, 250, 28), "누르고 달리기", small);
                    GUI.Label(new Rect(640, 200, 250, 28), "속도 줄이기", small);
                    break;
                case Kind.Turn:
                    Key(130, 110, 72, "←", keys);
                    Key(800, 110, 72, "→", keys);
                    // Seen from above, the runner heads up the canvas: both paths leave its front and bend forward to
                    // the left and to the right, each arrow along its path's end (user 2026-12-02, U2a).
                    Line(new Vector2(500, TurnStartY), new Vector2(500, 40), NightUi.Border);
                    Ellipse(new Vector2(500 - TurnRadius, TurnStartY), TurnRadius, TurnRadius, 360, 360 - TurnSweep, NightUi.Accent);
                    Ellipse(new Vector2(500 + TurnRadius, TurnStartY), TurnRadius, TurnRadius, 180, 180 + TurnSweep, NightUi.Accent);
                    TurnArrow(-1f);
                    TurnArrow(1f);
                    // Its nose points up the canvas (y down), its tip where the paths fork (Codex review 2026-12-02).
                    Runner(new Vector2(500, 210), new Vector2(0f, -1f));
                    CenteredLabel(new Rect(290, 230, 420, 28), "위에서 본 회전 경로", small);
                    break;
                case Kind.Reverse:
                    Key(150, 110, 72, "↓", keys);
                    // Faces up the canvas while backing down along the path.
                    Runner(new Vector2(470, 70), new Vector2(0f, -1f));
                    Line(new Vector2(470, 95), new Vector2(470, 150), NightUi.Accent);
                    Ellipse(new Vector2(580, 150), 110, 80, 90, 180, NightUi.Accent);
                    ChainRushHud.DrawArrow(new Vector2(580, 230), Vector2.right, NightUi.Accent);
                    Key(750, 90, 72, "←", keys);
                    Key(840, 90, 72, "→", keys);
                    GUI.Label(new Rect(730, 190, 250, 28), "후진 중 조향 반대", small);
                    break;
                case Kind.Pole:
                    NightUi.Block(new Rect(328, 34, 14, 180), NightUi.Muted);
                    Ellipse(new Vector2(335, 214), 54, 14, 0, 360, NightUi.Muted);
                    ChainRushHud.DrawPoleMark(335, 118, 1.6f, NightUi.Action, poleKey);
                    Key(610, 90, 150, "SHIFT", keys);
                    GUI.Label(new Rect(590, 190, 320, 28), "누르고 유지하면 줄 연결", small);
                    break;
                case Kind.Rope:
                    Swing(new Vector2(330, 130));
                    Key(560, 34, 150, "SHIFT", keys);
                    Key(560, 136, 72, "←", keys);
                    Key(650, 136, 72, "→", keys);
                    ChainRushHud.DrawArrow(new Vector2(455, 130), Vector2.right, NightUi.Accent);
                    GUI.Label(new Rect(760, 120, 230, 64), "놓으면\n곧장 나가기", small);
                    GUI.Label(new Rect(560, 224, 360, 28), "← / → 줄 길이 조절", small);
                    break;
                case Kind.Gauge:
                    Swing(new Vector2(205, 130));
                    Key(325, 190, 150, "SHIFT", keys);
                    ChainRushHud.DrawArrow(new Vector2(380, 130), Vector2.right, NightUi.Accent);
                    ChainRushHud.DrawBoostGauge(510, 62, 0.65f, 0f, -1, 0f, -1, breath, small);
                    ChainRushHud.DrawBoostGauge(510, 154, 1f, 0f, -1, 0f, -1, breath, small);
                    GUI.Label(new Rect(510, 222, 430, 28), "스윙 → 게이지 → ▶▶ 한 칸", small);
                    break;
                case Kind.Boost:
                    Key(100, 80, 72, "↑", keys);
                    GUI.Label(new Rect(196, 100, 36, 40), "+", keys);
                    Key(252, 80, 130, "CTRL", keys);
                    ChainRushHud.DrawArrow(new Vector2(435, 116), Vector2.right, NightUi.Accent);
                    Runner(new Vector2(630, 100), Vector2.right);
                    for (int i = 0; i < 4; i++)
                        NightUi.Block(new Rect(540, 70 + i * 20, 65, 3), NightUi.Accent);
                    ChainRushHud.DrawBoostGauge(510, 180, 1f, 0f, -1, 0f, -1, breath, small);
                    GUI.Label(new Rect(100, 194, 370, 28), "↑ 를 떼면 부스터 중단", small);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "TutorialFigures: unknown figure.");
            }
            GUI.matrix = previous;
        }

        private static void Key(float x, float y, float width, string text, GUIStyle style)
        {
            NightUi.Block(new Rect(x, y + 5, width, 60), NightUi.Border);
            NightUi.Block(new Rect(x, y, width, 60), NightUi.Selected);
            NightUi.Block(new Rect(x, y + 57, width, 3), NightUi.Accent);
            GUI.Label(new Rect(x, y, width, 60), text, style);
        }

        // The turn figure's paths: circles of TurnRadius, beside the runner's front at TurnStartY, TurnSweep degrees long.
        private const float TurnStartY = 165f, TurnRadius = 160f, TurnSweep = 65f;

        // The arrow at the end of the turn to side (-1 left, 1 right), along the path there.
        private static void TurnArrow(float side)
        {
            float end = TurnSweep * Mathf.Deg2Rad;
            var at = new Vector2(500f + side * TurnRadius * (1f - Mathf.Cos(end)), TurnStartY - TurnRadius * Mathf.Sin(end));
            ChainRushHud.DrawArrow(at, new Vector2(side * Mathf.Sin(end), -Mathf.Cos(end)), NightUi.Accent);
        }

        // A label centered in rect with the caller's cached style, its alignment put back after.
        private static void CenteredLabel(Rect rect, string text, GUIStyle style)
        {
            TextAnchor alignment = style.alignment;
            style.alignment = TextAnchor.MiddleCenter;
            GUI.Label(rect, text, style);
            style.alignment = alignment;
        }

        // A runner seen from above (shoulders, torso, helmet, dark visor) turned toward heading, with its nose arrow
        // 24 px ahead along heading (HUD coordinates, y down; PROPOSAL_TUTORIAL_VISUALS T2a).
        private static void Runner(Vector2 at, Vector2 heading)
        {
            Vector2 dir = heading.sqrMagnitude > 1e-6f ? heading.normalized : Vector2.right;
            Matrix4x4 previous = GUI.matrix;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            GUI.matrix = previous * Matrix4x4.TRS(new Vector3(at.x, at.y, 0f), Quaternion.Euler(0f, 0f, angle), Vector3.one);
            // Ink outline behind the silhouette so it reads cleanly against the dark figure canvas.
            NightUi.Block(new Rect(-14f, -17f, 24f, 34f), NightUi.Panel);
            // Shoulders and tapered torso along +X (heading).
            NightUi.Block(new Rect(-10f, -15f, 14f, 30f), NightUi.Accent);
            NightUi.Block(new Rect(-13f, -10f, 22f, 20f), NightUi.Accent);
            // Helmet and front visor facing +X.
            NightUi.Block(new Rect(-2f, -7f, 13f, 14f), Color.white);
            NightUi.Block(new Rect(6f, -5f, 5f, 10f), NightUi.Panel);
            GUI.matrix = previous;
            ChainRushHud.DrawArrow(at + dir * 24f, dir, NightUi.Accent);
        }

        private static void Swing(Vector2 center)
        {
            Ellipse(center, 90, 90, 0, 360, NightUi.Border);
            Ellipse(center, 60, 60, 0, 270, NightUi.Accent);
            NightUi.Block(new Rect(center.x - 7, center.y - 7, 14, 14), NightUi.Muted);
            Line(center, center + new Vector2(90, 0), NightUi.Accent);
            // Clockwise orbit: at the rightmost point the runner travels down the canvas (+Y).
            Runner(center + new Vector2(90, 0), Vector2.up);
            ChainRushHud.DrawPoleMark(center.x, center.y, 0.6f, NightUi.Action, null);
            ChainRushHud.DrawArrow(center + new Vector2(0, -60), Vector2.right, NightUi.Accent);
        }

        private static void Ellipse(Vector2 center, float xRadius, float yRadius, float start, float end, Color color)
        {
            const int Segments = 48;
            Vector2 last = center + new Vector2(Mathf.Cos(start * Mathf.Deg2Rad) * xRadius, Mathf.Sin(start * Mathf.Deg2Rad) * yRadius);
            for (int i = 1; i <= Segments; i++)
            {
                float angle = Mathf.Lerp(start, end, (float)i / Segments) * Mathf.Deg2Rad;
                Vector2 next = center + new Vector2(Mathf.Cos(angle) * xRadius, Mathf.Sin(angle) * yRadius);
                Line(last, next, color);
                last = next;
            }
        }

        private static void Line(Vector2 from, Vector2 to, Color color)
        {
            Vector2 delta = to - from;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.TRS(new Vector3(from.x, from.y, 0),
                Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg), Vector3.one);
            NightUi.Block(new Rect(0, -1.5f, delta.magnitude, 3), color);
            GUI.matrix = previous;
        }
    }
}
