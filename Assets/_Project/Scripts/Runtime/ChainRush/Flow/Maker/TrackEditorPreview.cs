using System;
using System.Collections.Generic;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ProtoHarness.ChainRush.Flow.Maker
{
    // Real-time 3D preview for the in-game track maker (circuit maker 2-B): lays full CircuitScenery + TrackLook
    // when the draft validates, and falls back to an open Centerline wireframe when the loop is unfinished or invalid,
    // plus overlays for the selected segment, poles/anchors, closure error and auto-closure preview.
    public sealed class TrackEditorPreview : IDisposable
    {
        private const float SampleStep = 4f;
        private const float OverlayLift = 0.35f;
        private const float MaxPieceLength = 50f;
        private const float MinViewDistance = 3000f;
        private const float ViewDistanceTrackRadii = 8f;

        private readonly Transform root;
        private readonly Scene ownerScene;
        private readonly Camera viewCamera;
        private readonly Material defaultRoad;
        private readonly Material defaultRail;
        private readonly Material defaultLight;
        private readonly Material lineMaterial;
        private readonly List<GameObject> overlays = new List<GameObject>(32);

        private CircuitScenery scenery;
        private TrackDefinition builtDefinition;
        private GameObject sceneryRoot;
        private bool savedRenderSettings;
        private Material origSkybox;
        private bool origFog;
        private FogMode origFogMode;
        private Color origFogColor;
        private float origFogStart;
        private float origFogEnd;
        private CameraClearFlags origClearFlags;
        private float origFarClip;
        private AmbientMode origAmbientMode;
        private Color origAmbientSky;
        private Color origAmbientEquator;
        private Color origAmbientGround;
        private Light origSun;
        private Color origSunColor;
        private float origSunIntensity;

        public Bounds TrackBounds { get; private set; } = new Bounds(Vector3.zero, new Vector3(100f, 20f, 100f));
        public Vector3 SelectedFocusPoint { get; private set; }
        public bool HasFullScenery => scenery != null;

        public TrackEditorPreview(Transform parent, Camera viewCamera, Material defaultRoad, Material defaultRail, Material defaultLight)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            this.viewCamera = viewCamera ?? throw new ArgumentNullException(nameof(viewCamera));
            this.defaultRoad = defaultRoad ?? throw new ArgumentNullException(nameof(defaultRoad));
            this.defaultRail = defaultRail ?? throw new ArgumentNullException(nameof(defaultRail));
            this.defaultLight = defaultLight ?? throw new ArgumentNullException(nameof(defaultLight));

            var go = new GameObject("TrackEditorPreview");
            go.transform.SetParent(parent, false);
            root = go.transform;
            ownerScene = parent.gameObject.scene;

            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null) lineMaterial = new Material(shader) { name = "M_TrackEditorLine" };
            SaveRenderSettings();
        }

        public void Rebuild(TrackData data, TrackLook look, int selectedSegment, List<TrackDefinition.Segment> closurePreview)
        {
            ClearGeometry();
            ApplyLookEnvironment(look);
            if (data == null || data.Segments == null || data.Segments.Count == 0)
            {
                TrackBounds = new Bounds(Vector3.zero, new Vector3(80f, 10f, 80f));
                SelectedFocusPoint = Vector3.zero;
                ApplyViewDistance();
                return;
            }

            if (TrackDefinition.TryFromData(data, "maker_preview", out TrackDefinition def, out _))
            {
                builtDefinition = def;
                Centerline closed = def.BuildCenterline(Vector3.zero, 0f);
                BuildFullScenery(def, closed, look);
                UpdateBoundsAndFocus(data, closed, selectedSegment);
                DrawSelectedHighlight(data, closed, selectedSegment);
                DrawElementMarkers(data, closed);
            }
            else if (TrackEditorOps.TryBuildOpenCenterline(data, out Centerline open, out _))
            {
                UpdateBoundsAndFocus(data, open, selectedSegment);
                DrawDraftWireframe(data, open, selectedSegment);
                DrawElementMarkers(data, open);
                if (!data.OpenCourse)
                {
                    TrackFrame end = open.FrameAt(open.EndS);
                    AddLine("ClosureGap", new[] { end.Position + Vector3.up * OverlayLift, Vector3.up * OverlayLift }, Color.white, 0.45f);
                }
            }
            else
            {
                TrackBounds = new Bounds(Vector3.zero, new Vector3(80f, 10f, 80f));
                SelectedFocusPoint = Vector3.zero;
            }

            if (closurePreview != null && closurePreview.Count > 0)
                DrawClosurePreview(data, closurePreview);
            ApplyViewDistance();
        }

        // The camera draws the whole track from any of its presets and well past it, never less than the scene's own.
        private void ApplyViewDistance()
        {
            if (SceneManager.GetActiveScene() != ownerScene) return;
            float reach = TrackBounds.extents.magnitude * ViewDistanceTrackRadii;
            viewCamera.farClipPlane = Mathf.Max(origFarClip, MinViewDistance, reach);
        }

        public void Dispose()
        {
            ClearGeometry();
            RestoreRenderSettings();
            if (lineMaterial != null) Object.Destroy(lineMaterial);
            if (root != null) Object.Destroy(root.gameObject);
        }

        private void BuildFullScenery(TrackDefinition def, Centerline line, TrackLook look)
        {
            sceneryRoot = new GameObject("Scenery");
            sceneryRoot.transform.SetParent(root, false);
            Material road = look != null && look.Road != null ? look.Road : defaultRoad;
            Material rail = look != null && look.Rail != null ? look.Rail : defaultRail;
            scenery = new CircuitScenery(def, line, sceneryRoot.transform, road, rail, defaultLight, MaxPieceLength);
            scenery.LayRoad();
            if (look != null && look.Markings != null) scenery.PaintMarkings(look);
            var checkpoints = new double[def.CheckpointCount];
            for (int i = 0; i < checkpoints.Length; i++) checkpoints[i] = def.CheckpointS(i);
            scenery.PlaceMarkers(checkpoints);
            scenery.PlacePoles();
            scenery.PlaceBoostZones();
        }

        private void UpdateBoundsAndFocus(TrackData data, Centerline line, int selectedSegment)
        {
            double endS = line.EndS;
            if (endS <= 0d)
            {
                TrackBounds = new Bounds(Vector3.zero, new Vector3(80f, 10f, 80f));
                SelectedFocusPoint = Vector3.zero;
                return;
            }
            var bounds = new Bounds(line.FrameAt(0d).Position, Vector3.zero);
            int samples = Mathf.Clamp(Mathf.CeilToInt((float)(endS / 8d)), 8, 600);
            for (int i = 1; i <= samples; i++)
            {
                double s = endS * i / samples;
                bounds.Encapsulate(line.FrameAt(s).Position);
            }
            TrackBounds = bounds;

            if (selectedSegment >= 0 && selectedSegment < data.Segments.Count)
            {
                double midS = TrackEditorOps.SegmentStartS(data, selectedSegment) + data.Segments[selectedSegment].Length * 0.5d;
                midS = Math.Max(0d, Math.Min(endS, midS));
                SelectedFocusPoint = line.FrameAt(midS).Position;
            }
            else
            {
                SelectedFocusPoint = bounds.center;
            }
        }

        private void DrawSelectedHighlight(TrackData data, Centerline line, int selectedSegment)
        {
            if (selectedSegment < 0 || selectedSegment >= data.Segments.Count) return;
            double fromS = TrackEditorOps.SegmentStartS(data, selectedSegment);
            double toS = Math.Min(line.EndS, fromS + data.Segments[selectedSegment].Length);
            if (toS <= fromS + 1e-3d) return;
            Vector3[] pts = SampleCenter(line, fromS, toS, OverlayLift + 0.3f);
            AddLine("SelectedSegment", pts, new Color(0.95f, 0.87f, 0.33f, 1f), 0.7f);
        }

        private void DrawDraftWireframe(TrackData data, Centerline line, int selectedSegment)
        {
            double cursor = 0d;
            for (int i = 0; i < data.Segments.Count; i++)
            {
                TrackDefinition.Segment seg = data.Segments[i];
                double next = Math.Min(line.EndS, cursor + seg.Length);
                if (next <= cursor + 1e-3d) { cursor = next; continue; }

                Color color = seg.IsGap ? new Color(0.95f, 0.3f, 0.3f)
                    : seg.Launch > 0f ? new Color(1f, 0.55f, 0.15f)
                    : seg.HasBoostZone ? new Color(0.25f, 0.92f, 0.45f)
                    : new Color(0.35f, 0.88f, 0.95f);
                if (i == selectedSegment) color = new Color(0.95f, 0.87f, 0.33f);

                SampleEdges(data, line, cursor, next, out Vector3[] center, out Vector3[] left, out Vector3[] right);
                AddLine($"Seg_{i}_C", center, color, i == selectedSegment ? 0.65f : 0.35f);
                AddLine($"Seg_{i}_L", left, color * 0.8f, 0.25f);
                AddLine($"Seg_{i}_R", right, color * 0.8f, 0.25f);
                cursor = next;
            }
        }

        private void DrawClosurePreview(TrackData data, List<TrackDefinition.Segment> closing)
        {
            var combined = new TrackData
            {
                Version = data.Version,
                Id = data.Id,
                Title = data.Title,
                RoadHalfWidth = data.RoadHalfWidth,
                Segments = new List<TrackDefinition.Segment>(data.Segments.Count + closing.Count),
            };
            combined.Segments.AddRange(data.Segments);
            combined.Segments.AddRange(closing);
            if (!TrackEditorOps.TryBuildOpenCenterline(combined, out Centerline line, out _)) return;
            double startS = TrackEditorOps.TotalLength(data);
            if (line.EndS <= startS + 1e-3d) return;
            Vector3[] pts = SampleCenter(line, startS, line.EndS, OverlayLift + 0.5f);
            AddLine("ClosurePreview", pts, new Color(0.3f, 1f, 0.9f, 1f), 0.6f);
        }

        private void DrawElementMarkers(TrackData data, Centerline line)
        {
            double endS = line.EndS;
            if (endS <= 0d) return;
            Color poleColor = new Color(1f, 0.92f, 0.25f);
            Color anchorColor = new Color(0.25f, 0.95f, 1f);
            for (int i = 0; i < data.Poles.Count; i++)
            {
                TrackDefinition.Pole p = data.Poles[i];
                double s = Math.Max(0d, Math.Min(endS, p.S));
                TrackFrame f = line.FrameAt(s);
                Vector3 basePos = f.Position + f.Right * p.Offset;
                AddLine($"Pole_{i}", new[] { basePos, basePos + Vector3.up * 6f }, poleColor, 0.45f);
            }
            for (int i = 0; i < data.Anchors.Count; i++)
            {
                TrackDefinition.Anchor a = data.Anchors[i];
                double s = Math.Max(0d, Math.Min(endS, a.S));
                TrackFrame f = line.FrameAt(s);
                Vector3 pos = f.Position + f.Right * a.Offset + Vector3.up * a.Height;
                AddLine($"Anchor_{i}", new[] { pos - f.Right * 1.4f, pos + f.Right * 1.4f }, anchorColor, 0.55f);
                AddLine($"AnchorDrop_{i}", new[] { pos, f.Position + f.Right * a.Offset }, anchorColor * 0.6f, 0.2f);
            }

            // Circuit maker 2-C: shortcuts along their own line, bays along their outer edge, open edges along the road edge.
            Color shortcutColor = new Color(0.75f, 0.45f, 1f);
            for (int i = 0; i < data.Shortcuts.Count; i++)
            {
                TrackDefinition.Shortcut c = data.Shortcuts[i];
                if (!(c.FromS >= 0f && c.FromS < endS && c.Radius > 0f && c.Straight > 0f)) continue;
                Centerline own = TrackDefinition.ShortcutLine(line, c);
                AddLine($"Shortcut_{i}", SampleCenter(own, 0d, own.EndS, OverlayLift + 0.2f), shortcutColor, 0.5f);
            }
            Color bayColor = new Color(0.4f, 0.7f, 1f);
            for (int i = 0; i < data.Bays.Count; i++)
            {
                TrackDefinition.Bay b = data.Bays[i];
                double from = Math.Max(0d, Math.Min(endS, b.FromS)), to = Math.Max(0d, Math.Min(endS, b.ToS));
                if (to <= from + 1e-3d) continue;
                float side = b.Left ? -1f : 1f;
                AddLine($"Bay_{i}", SampleEdge(data, line, from, to, side, b.Width), bayColor, 0.4f);
            }
            Color openColor = new Color(1f, 0.35f, 0.35f);
            for (int i = 0; i < data.OpenEdges.Count; i++)
            {
                TrackDefinition.OpenEdge e = data.OpenEdges[i];
                double from = Math.Max(0d, Math.Min(endS, e.FromS)), to = Math.Max(0d, Math.Min(endS, e.ToS));
                if (to <= from + 1e-3d) continue;
                AddLine($"OpenEdge_{i}", SampleEdge(data, line, from, to, e.Left ? -1f : 1f, 0f), openColor, 0.45f);
            }
        }

        // Points along one road edge (side -1 left, +1 right), pushed beyond it by extra metres.
        private static Vector3[] SampleEdge(TrackData data, Centerline line, double fromS, double toS, float side, float extra)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt((float)((toS - fromS) / SampleStep)), 2, 256);
            var pts = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                double s = fromS + (toS - fromS) * i / steps;
                TrackFrame f = line.FrameAt(s);
                float half = TrackEditorOps.DraftHalfWidthAt(data, s);
                pts[i] = f.Position + f.Right * (side * (half + extra)) + Vector3.up * (OverlayLift + 0.2f);
            }
            return pts;
        }

        private static Vector3[] SampleCenter(Centerline line, double fromS, double toS, float lift)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt((float)((toS - fromS) / SampleStep)), 2, 256);
            var pts = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                double s = fromS + (toS - fromS) * i / steps;
                pts[i] = line.FrameAt(s).Position + Vector3.up * lift;
            }
            return pts;
        }

        private static void SampleEdges(TrackData data, Centerline line, double fromS, double toS,
            out Vector3[] center, out Vector3[] left, out Vector3[] right)
        {
            int steps = Mathf.Clamp(Mathf.CeilToInt((float)((toS - fromS) / SampleStep)), 2, 256);
            center = new Vector3[steps + 1];
            left = new Vector3[steps + 1];
            right = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                double s = fromS + (toS - fromS) * i / steps;
                TrackFrame f = line.FrameAt(s);
                float half = TrackEditorOps.DraftHalfWidthAt(data, s);
                Vector3 p = f.Position + Vector3.up * OverlayLift;
                center[i] = p;
                left[i] = p - f.Right * half;
                right[i] = p + f.Right * half;
            }
        }

        private void AddLine(string name, Vector3[] points, Color color, float width)
        {
            if (lineMaterial == null || points == null || points.Length < 2) return;
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = points.Length;
            lr.SetPositions(points);
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sharedMaterial = lineMaterial;
            lr.startColor = color;
            lr.endColor = color;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            overlays.Add(go);
        }

        private void ClearGeometry()
        {
            scenery?.Destroy();
            scenery = null;
            if (sceneryRoot != null)
            {
                Object.Destroy(sceneryRoot);
                sceneryRoot = null;
            }
            if (builtDefinition != null)
            {
                CustomTrackFiles.Release(builtDefinition);
                builtDefinition = null;
            }
            for (int i = 0; i < overlays.Count; i++)
                if (overlays[i] != null) Object.Destroy(overlays[i]);
            overlays.Clear();
        }

        private void SaveRenderSettings()
        {
            if (savedRenderSettings || SceneManager.GetActiveScene() != ownerScene) return;
            origSkybox = RenderSettings.skybox;
            origFog = RenderSettings.fog;
            origFogMode = RenderSettings.fogMode;
            origFogColor = RenderSettings.fogColor;
            origFogStart = RenderSettings.fogStartDistance;
            origFogEnd = RenderSettings.fogEndDistance;
            origClearFlags = viewCamera.clearFlags;
            origFarClip = viewCamera.farClipPlane;
            origAmbientMode = RenderSettings.ambientMode;
            origAmbientSky = RenderSettings.ambientSkyColor;
            origAmbientEquator = RenderSettings.ambientEquatorColor;
            origAmbientGround = RenderSettings.ambientGroundColor;
            origSun = RenderSettings.sun;
            if (origSun != null)
            {
                origSunColor = origSun.color;
                origSunIntensity = origSun.intensity;
            }
            savedRenderSettings = true;
        }

        private void ApplyLookEnvironment(TrackLook look)
        {
            if (SceneManager.GetActiveScene() != ownerScene) return;
            if (!savedRenderSettings) SaveRenderSettings();
            RestoreRenderSettings();
            // No fog in the maker (user 2026-12-10, "제작기에선 없었으면 한다"): the whole track stays clear however far
            // the camera flies, unlike the race (RaceAssembler) whose fog and far clip end at the look's FogEnd.
            RenderSettings.fog = false;
            if (look == null) return;
            if (look.Sky != null)
            {
                RenderSettings.skybox = look.Sky;
                viewCamera.clearFlags = CameraClearFlags.Skybox;
            }
            Light sun = origSun != null ? origSun : RenderSettings.sun;
            if (look.OwnLight && sun != null)
            {
                sun.color = look.SunColor;
                sun.intensity = look.SunIntensity;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = look.AmbientSky;
                RenderSettings.ambientEquatorColor = look.AmbientEquator;
                RenderSettings.ambientGroundColor = look.AmbientGround;
                DynamicGI.UpdateEnvironment();
            }
        }

        private void RestoreRenderSettings()
        {
            if (!savedRenderSettings || SceneManager.GetActiveScene() != ownerScene) return;
            RenderSettings.skybox = origSkybox;
            RenderSettings.fog = origFog;
            RenderSettings.fogMode = origFogMode;
            RenderSettings.fogColor = origFogColor;
            RenderSettings.fogStartDistance = origFogStart;
            RenderSettings.fogEndDistance = origFogEnd;
            if (viewCamera != null)
            {
                viewCamera.clearFlags = origClearFlags;
                viewCamera.farClipPlane = origFarClip;
            }
            RenderSettings.ambientMode = origAmbientMode;
            RenderSettings.ambientSkyColor = origAmbientSky;
            RenderSettings.ambientEquatorColor = origAmbientEquator;
            RenderSettings.ambientGroundColor = origAmbientGround;
            if (origSun != null)
            {
                origSun.color = origSunColor;
                origSun.intensity = origSunIntensity;
            }
            DynamicGI.UpdateEnvironment();
        }
    }
}
