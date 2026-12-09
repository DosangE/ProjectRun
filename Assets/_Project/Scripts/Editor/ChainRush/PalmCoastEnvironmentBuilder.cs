using System;
using System.Collections.Generic;
using System.IO;
using ProtoHarness.ChainRush.Track;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static ProtoHarness.Editor.ChainRush.ExteriorKit;

namespace ProtoHarness.Editor.ChainRush
{
    // Like FingerLanesEnvironmentBuilder: persistent decoration, no road, physics or runtime behaviour, plus Palm Coast's
    // own road and wall materials as a TrackLook (user 2026-10-30, "카트라이더 비치 해변 드라이브 참고"). The scenes follow
    // the record video's lap in order, by share of the lap: a pastel city start, the climb beside the sea with yachts, the
    // palm beach road, a red steel bridge, a pink stone town, the harbour corners, the umbrella beach, the bridge again,
    // the stair corners and the city straight home. Only the mood is taken: no original names, signs or assets. It builds
    // and saves the prefab, the materials and the look; saving the decoration scene, the build's scene list and the lobby
    // entry are left to the user (as for Finger Lanes).
    public static class PalmCoastEnvironmentBuilder
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/PalmCoastExterior.prefab";
        public const string ScenePath = "Assets/_Project/Scenes/ChainRushTrackPalmCoast.unity";
        public const string LookPath = "Assets/_Project/Data/TrackLook_PalmCoast.asset";
        // The land's top, below the lowest road (the finish hill's -2 m), and the sea's surface.
        private const float Ground = -2.6f;
        private const float Sea = -4.2f;
        // Where things stand: 0.3 m into the ground, below every kind of land (each lies a little lower, LandDrop), so
        // nothing floats over the lowest.
        private const float Footing = Ground - 0.3f;

        [MenuItem("ProtoHarness/Chain Rush/장식 · 룩/팜 코스트 장식 생성 (Create Palm Coast Exterior)")]
        public static void CreateExterior()
        {
            ExteriorAssets.RequireIdle();
            if (File.Exists(PrefabPath) || File.Exists(ScenePath))
                throw new InvalidOperationException("Palm Coast exterior already exists; use Rebuild Palm Coast Exterior.");
            BuildLook();
            BuildPrefab();
            GameObject instance = ExteriorAssets.OpenDecorationScene(PrefabPath, "ChainRushTrackPalmCoast");
            Debug.Log($"Palm Coast exterior created. Save the decoration scene as {ScenePath}, register it in Build Profiles, and give the lobby's PALM COAST entry the scene name and {LookPath}.", instance);
        }

        [MenuItem("ProtoHarness/Chain Rush/장식 · 룩/팜 코스트 장식 재생성 (Rebuild Palm Coast Exterior)")]
        public static void RebuildExterior()
        {
            ExteriorAssets.RequireIdle();
            if (!File.Exists(PrefabPath)) throw new InvalidOperationException("Create Palm Coast Exterior first.");
            BuildLook();
            BuildPrefab();
        }

        // Warm dark asphalt (the reference's road; textured since user 2026-11-02, "아스팔트 기반 실제 도로 느낌"),
        // lavender walls (its low walls by the sea and through the town), white lane markings (CircuitScenery.PaintMarkings):
        // a dashed middle line and a lane either side; yellow take-off boards at the sea jump.
        // The look and its sky only, the decoration left as it is (user 2026-11-02, the track skies).
        [MenuItem("ProtoHarness/Chain Rush/장식 · 룩/팜 코스트 룩 재생성 (Rebuild Palm Coast Look)")]
        public static void BuildLook()
            => ExteriorAssets.BuildLook(LookPath,
                ExteriorAssets.Surface("Palm", "Road", new Color(0.30f, 0.29f, 0.28f), ExteriorAssets.Grain.Asphalt, 4f, 0.12f),
                ExteriorAssets.Surface("Palm", "Wall", new Color(0.66f, 0.60f, 0.82f), ExteriorAssets.Grain.Concrete, 3f, 0.08f),
                Palette("Marking", new Color(0.93f, 0.93f, 0.90f), 0.05f), Palette("Accent", new Color(0.96f, 0.78f, 0.18f), 0.05f),
                new ExteriorAssets.Lanes(3.6f, 0f, false, false),
                // The reference's bright beach day: deep blue overhead, a few clouds, a pale sea haze at the horizon.
                ExteriorAssets.BuildSky("Palm", new Color(0.22f, 0.56f, 0.92f), new Color(0.84f, 0.89f, 0.93f), Color.white, 0.3f, false, 170f, 560f),
                // A warm beach sun and a soft trilight ambient (user 2026-11-19, candidate B of three compared renders): the
                // race scene's cold sun and flat violet ambient turned the town's and the towers' colours lilac and slate.
                new ExteriorAssets.Lighting(new Color(1f, 0.95f, 0.86f), 1.5f,
                    new Color(0.74f, 0.80f, 0.88f), new Color(0.70f, 0.69f, 0.65f), new Color(0.46f, 0.42f, 0.36f)));

        private static void BuildPrefab()
        {
            var layout = new Layout(ExteriorAssets.RequireDefinition(ChainRushCircuitSceneBuilder.PalmCoastPath));
            ExteriorAssets.SavePrefab(PrefabPath, layout.Build, layout.ValidateClearance);
        }

        private static Material Palette(string name, Color color, float glow = 0f) => ExteriorAssets.Palette("Palm", name, color, glow);

        private enum Scenery { City, Climb, Beach, Bridge, Town, Harbour, Umbrellas, Stairs }

        private sealed class Layout
        {
            private const float PalmCrown = 5.2f;
            // How far the land reaches beyond the road's edge (the city's second row of towers stands on it), and how much
            // lower each kind of ground lies than the one before.
            private const float LandReach = 52f;
            private const float LandDrop = 0.08f;
            private readonly TrackDefinition definition;
            private readonly Centerline line;
            private readonly double lap;
            private readonly List<(double Start, double End)> gaps;
            private readonly RoadCorridor corridor;
            // Soft, sun-faded colours (user 2026-10-30): no glow except the glass.
            // The ground (user 2026-11-30, "바다나 모래같은 바닥 재질같은것도 잘 표현해보자"): grained on world metres like the
            // road (RoadPiece). The land's floors are drawn on both faces: on a tight bend the land's inner edge folds back
            // past the bend's centre, and the folded part faces down (Land).
            private readonly Material sand = TwoSided(ExteriorAssets.Surface("Palm", "Sand", new Color(0.90f, 0.82f, 0.64f), ExteriorAssets.Grain.Sand, 10f, 0.05f));
            private readonly Material wetSand = ExteriorAssets.Surface("Palm", "WetSand", new Color(0.70f, 0.62f, 0.47f), ExteriorAssets.Grain.Sand, 10f, 0.35f);
            // The town's floor: the roofs' terracotta was too red on the ground (DECISIONS 2026-11-19, seen in the
            // 2026-11-30 survey), so a paler stone of the same hue.
            private readonly Material townGround = TwoSided(ExteriorAssets.Surface("Palm", "TownGround", new Color(0.76f, 0.60f, 0.52f), ExteriorAssets.Grain.Concrete, 3f, 0.08f));
            private readonly Material pavingGround = TwoSided(Palette("PavingGround", new Color(0.74f, 0.74f, 0.72f)));
            private static readonly Color SeaColor = new Color(0.22f, 0.62f, 0.72f);
            private static readonly Color ShallowColor = new Color(0.38f, 0.78f, 0.78f);
            private const float WaterTile = 36f;
            private const float WaterSmoothness = 0.55f;
            private readonly Material sea = ExteriorAssets.Surface("Palm", "Sea", SeaColor, ExteriorAssets.Grain.Water, WaterTile, WaterSmoothness);
            // The shallows in ShallowBands bands, from the shallow colour toward the sea's, on the sea's own grain and
            // tile so the water's pattern runs on across them and only the colour steps, each step under the grain's own
            // light and dark (user 2026-11-30, "얕은물과 깊은물의 경계선이 너무 직각이다": one flat band ended on a hard line).
            private readonly Material[] shallows = ShallowMaterials();
            private readonly Material foam = Palette("Foam", new Color(0.93f, 0.96f, 0.95f));
            private readonly Material paving = Palette("Paving", new Color(0.74f, 0.74f, 0.72f));
            private readonly Material trunk = Palette("Trunk", new Color(0.50f, 0.37f, 0.25f));
            private readonly Material leaf = Palette("Leaf", new Color(0.27f, 0.52f, 0.30f));
            // The palm from the decoration kit (docs/ART_REQUEST_PROPS.md K3), loaded when the build starts. The frond is
            // used at its real size; its stalk end sits at (0, 0.56, -2) from its centre: measured 2026-11-11 on the
            // vertices at z -2, whose top is at y 0.58, less half the 0.04 leaf. Build checks the size it was measured on.
            private Mesh palmTrunk, palmFrond;
            // The corner chevron board from the roadside kit (docs/ART_REQUEST_PROPS.md K1).
            private Mesh chevronPanel, chevronArrow;
            // The board's front (0.071) plus half the arrow's thickness (0.057).
            private const float ArrowOut = 0.128f;
            // The town house kit (docs/ART_REQUEST_PROPS.md K8, shared with FINGER LANES and SKYWAY: TownHouseAssembly),
            // loaded when the build starts.
            private TownHouseAssembly.Kit townKit;
            // The merged districts' meshes: PalmCoastExterior_<district>_<material>.asset.
            private const string MeshPrefix = "PalmCoastExterior";
            // The city tower kit (docs/ART_REQUEST_PROPS.md K9, shared with SKYWAY's flats by the viaduct:
            // CityTowerAssembly), loaded when the build starts.
            private CityTowerAssembly.Kit towerKit;
            // The town's and the stairs' houses, and the city's and the harbour's towers, each district merged into one
            // mesh per material once built (user 2026-11-19): they stand either side of the road, so ValidateClearance
            // checks them vertex by vertex.
            private readonly List<Transform> townDistricts = new List<Transform>();
            private readonly List<Transform> towerDistricts = new List<Transform>();
            // The coast kit (docs/ART_REQUEST_PROPS.md K13, user 2026-12-01 "PALM 2단계"): yachts, harbour boats and things,
            // and a lifeguard tower, loaded when the build starts. A prop's pieces share its first piece's origin, the
            // centre of that piece's bounds (K13), so the first is read by KitMesh and the rest by KitPiece, all placed at
            // one origin. The roadside plants and stones (K12) and the rocks (K4) come from their own kits.
            private const string CoastKitName = "CoastKit";
            private Mesh yachtHull, yachtStripe, yachtCabin, yachtGlass, yachtMast, yachtSail, boatHull, boatCabin;
            private Mesh bollard, crate, buoyFloat, buoyTop, lifeguardFrame, lifeguardCabin;
            private Mesh[] bushes, tufts, stones, crags;
            // The yachts and the coast props, each merged into one mesh per material once built: they spread round the
            // road, so ValidateClearance checks them vertex by vertex like the districts.
            private Transform yachtGroup, coastGroup;
            private readonly Material bushLeaf = ExteriorAssets.Surface("Palm", "BushLeaf", new Color(0.30f, 0.50f, 0.28f), ExteriorAssets.Grain.Leaf, 1f, 0.05f);
            private readonly Material dryGrass = Palette("DryGrass", new Color(0.66f, 0.64f, 0.40f));
            private readonly Material beachStone = Palette("BeachStone", new Color(0.72f, 0.68f, 0.60f));
            private readonly Material rock = Palette("Rock", new Color(0.52f, 0.50f, 0.46f));
            private const float FrondTilt = 10f;
            private static readonly Vector3 FrondSize = new Vector3(1.2f, 1.2f, 4f);
            private static readonly Vector3 FrondStalk = new Vector3(0f, 0.56f, -2f);
            private readonly Material red = Palette("BridgeRed", new Color(0.74f, 0.22f, 0.18f));
            private readonly Material cyan = Palette("Cyan", new Color(0.62f, 0.78f, 0.82f));
            private readonly Material white = Palette("White", new Color(0.94f, 0.93f, 0.90f));
            private readonly Material pink = Palette("Pink", new Color(0.88f, 0.70f, 0.68f));
            private readonly Material terracotta = Palette("Terracotta", new Color(0.74f, 0.47f, 0.40f));
            private readonly Material violet = Palette("Violet", new Color(0.48f, 0.40f, 0.68f));
            private readonly Material glass = Palette("Glass", new Color(0.36f, 0.50f, 0.60f), 0.06f);
            private readonly Material yellow = Palette("Yellow", new Color(0.92f, 0.78f, 0.30f));
            private readonly Material cream = Palette("Cream", new Color(0.92f, 0.88f, 0.78f));
            private readonly Material stone = Palette("Stone", new Color(0.80f, 0.78f, 0.74f));
            private readonly Material apricot = Palette("Apricot", new Color(0.93f, 0.76f, 0.58f));
            private readonly Material mint = Palette("Mint", new Color(0.68f, 0.82f, 0.74f));
            private readonly Material concrete = Palette("Concrete", new Color(0.62f, 0.62f, 0.60f));
            private readonly Material metal = Palette("Metal", new Color(0.52f, 0.54f, 0.56f));
            private readonly Material wood = Palette("Wood", new Color(0.55f, 0.40f, 0.28f));
            private readonly Material tire = Palette("Tire", new Color(0.12f, 0.12f, 0.13f));
            // The towers' walls (user 2026-11-19, "분홍 살구 민트라는 색이 그대로면 원천적으로 색을 바꾸자 빌딩에 어울릴만한 색으로"):
            // a city's building colours, apart from the town houses' pastels, which stay.
            private readonly Material towerLimestone = Palette("TowerLimestone", new Color(0.82f, 0.76f, 0.64f));
            private readonly Material towerConcrete = Palette("TowerConcrete", new Color(0.70f, 0.70f, 0.68f));
            private readonly Material towerSlate = Palette("TowerSlate", new Color(0.48f, 0.53f, 0.58f));
            private readonly Material towerBrick = Palette("TowerBrick", new Color(0.62f, 0.40f, 0.31f));
            private readonly Material towerSandstone = Palette("TowerSandstone", new Color(0.76f, 0.66f, 0.50f));
            private readonly Material towerWarmGrey = Palette("TowerWarmGrey", new Color(0.58f, 0.56f, 0.52f));
            private readonly Material towerOffWhite = Palette("TowerOffWhite", new Color(0.90f, 0.88f, 0.83f));
            private readonly Material dark = ExteriorAssets.Require<Material>(ExteriorAssets.MaterialFolder + "M_ArtStadiumInk.mat");

            internal Layout(TrackDefinition definition)
            {
                this.definition = definition;
                line = definition.BuildCenterline(Vector3.zero, 0f);
                lap = definition.LapLength;
                gaps = definition.Gaps();
                if (gaps.Count != 1) throw new InvalidOperationException("Palm Coast layout changed: one sea gap expected; review the sea and the yachts.");
                corridor = new RoadCorridor(definition, line, 0.5d, 1.5f);
            }

            // Every renderer outside the road corridor, except the land and sea below it and what spans the road above
            // the runner: the start arch's beam and lettering and the bridges' top beams.
            internal void ValidateClearance(GameObject root)
            {
                if (townDistricts.Count == 0) throw new InvalidOperationException("Palm Coast built no town houses; check the town's scenery shares.");
                if (towerDistricts.Count == 0) throw new InvalidOperationException("Palm Coast built no city towers; check the city's scenery shares.");
                // A merged group with nothing placed has no parts left (MergeByMaterial).
                if (yachtGroup == null || yachtGroup.childCount == 0) throw new InvalidOperationException("Palm Coast built no yachts; check the sea gap's and the bridges' open water.");
                if (coastGroup == null || coastGroup.childCount == 0) throw new InvalidOperationException("Palm Coast built no coast props; check the harbour, the beaches and the climb.");
                var merged = new List<Transform>(townDistricts);
                merged.AddRange(towerDistricts);
                merged.Add(yachtGroup);
                merged.Add(coastGroup);
                corridor.ValidateClearance(root, Ground + 0.01f, null, merged);
            }

            // The record video's lap (7.0 .. 60.0 s, DECISIONS "PALM COAST") read as shares of the lap.
            private Scenery SceneryAt(double s)
            {
                double f = s / lap;
                return f < 0.11d ? Scenery.City : f < 0.23d ? Scenery.Climb : f < 0.34d ? Scenery.Beach : f < 0.40d ? Scenery.Bridge
                    : f < 0.53d ? Scenery.Town : f < 0.60d ? Scenery.Harbour : f < 0.68d ? Scenery.Umbrellas : f < 0.75d ? Scenery.Bridge
                    : f < 0.87d ? Scenery.Stairs : Scenery.City;
            }

            internal GameObject Build(Scene scene)
            {
                var root = new GameObject("Palm Coast Exterior");
                SceneManager.MoveGameObjectToScene(root, scene);
                palmTrunk = KitMesh("TreeKit", "PalmTrunk"); palmFrond = KitMesh("TreeKit", "PalmFrond");
                chevronPanel = KitMesh("RoadsideKit", "ChevronPanel"); chevronArrow = KitMesh("RoadsideKit", "ChevronArrow");
                // A re-exported frond of another size would leave FrondStalk off its stalk and the fronds off the coconuts.
                if ((palmFrond.bounds.size - FrondSize).sqrMagnitude > 1e-4f)
                    throw new InvalidOperationException($"Kit mesh PalmFrond is {palmFrond.bounds.size}, not {FrondSize}; measure its stalk end again and update FrondSize and FrondStalk.");
                townKit = TownHouseAssembly.Kit.Load();
                towerKit = CityTowerAssembly.Kit.Load();
                LoadCoastKits();
                Land(Group("01 Sea and land below road", root.transform));
                StartArch(Group("02 Start arch", root.transform));
                Bridges(Group("03 Red steel bridges", root.transform));
                Yachts(Group("04 Yachts", root.transform));
                Buildings(Group("05 City towers and town houses", root.transform));
                // Street life before the umbrellas and palms, and umbrellas before palms: each keeps its places, the palms
                // fill what is left.
                StreetLife(Group("06 Street life", root.transform));
                Umbrellas(Group("07 Beach umbrellas", root.transform));
                Palms(Group("08 Palms", root.transform));
                CornerBoards(Group("09 Corner chevrons", root.transform));
                // Last: the coast props take what the buildings, street life, umbrellas, palms and boards left.
                CoastProps(Group("10 Coast props", root.transform));
                return root;
            }

            private void LoadCoastKits()
            {
                yachtHull = KitMesh(CoastKitName, "YachtHull");
                yachtStripe = KitPiece(CoastKitName, "YachtStripe");
                yachtCabin = KitPiece(CoastKitName, "YachtCabin");
                yachtGlass = KitPiece(CoastKitName, "YachtGlass");
                yachtMast = KitPiece(CoastKitName, "YachtMast");
                yachtSail = KitPiece(CoastKitName, "YachtSail");
                boatHull = KitMesh(CoastKitName, "BoatHull");
                boatCabin = KitPiece(CoastKitName, "BoatCabin");
                bollard = KitMesh(CoastKitName, "Bollard");
                crate = KitMesh(CoastKitName, "Crate");
                buoyFloat = KitMesh(CoastKitName, "BuoyFloat");
                buoyTop = KitPiece(CoastKitName, "BuoyTop");
                lifeguardFrame = KitMesh(CoastKitName, "LifeguardFrame");
                lifeguardCabin = KitPiece(CoastKitName, "LifeguardCabin");
                // The pieces placed by their first piece's origin: one exported from its own bounds centre would sit
                // sunk into the hull or the frame with no check catching it (review 2026-12-01). Each stands where K13
                // puts it: centred across, the stripe below the hull's middle, the rest on the deck, float or platform.
                foreach (Mesh piece in new[] { yachtStripe, yachtCabin, yachtGlass, yachtMast, yachtSail, boatCabin, buoyTop, lifeguardCabin })
                    if (Mathf.Abs(piece.bounds.center.x) > 0.05f)
                        throw new InvalidOperationException($"Kit mesh {piece.name} in {CoastKitName}.fbx is off its prop's middle ({piece.bounds.center}); export it from its first piece's origin (K13).");
                PieceAbove(yachtCabin, yachtHull.bounds.max.y);
                PieceAbove(yachtGlass, yachtHull.bounds.max.y);
                PieceAbove(yachtMast, yachtHull.bounds.max.y);
                PieceAbove(yachtSail, yachtHull.bounds.max.y);
                PieceAbove(boatCabin, boatHull.bounds.max.y);
                PieceAbove(buoyTop, buoyFloat.bounds.max.y);
                PieceAbove(lifeguardCabin, lifeguardFrame.bounds.min.y + 2f);
                if (yachtStripe.bounds.max.y > yachtHull.bounds.center.y)
                    throw new InvalidOperationException($"Kit mesh {yachtStripe.name} in {CoastKitName}.fbx reaches above the hull's middle ({yachtStripe.bounds}); export it from the hull's origin (K13).");
                const string nature = "RoadsideNatureKit";
                bushes = new[] { KitMesh(nature, "BushA"), KitMesh(nature, "BushB") };
                tufts = new[] { KitMesh(nature, "GrassTuftA"), KitMesh(nature, "GrassTuftB") };
                stones = new[] { KitMesh(nature, "StoneA"), KitMesh(nature, "StoneB"), KitMesh(nature, "StoneC") };
                crags = new[] { KitMesh("RockKit", "CragA"), KitMesh("RockKit", "CragB"), KitMesh("RockKit", "CragC") };
            }

            // A piece that stands on another (the deck, the float, the platform at floor) starts no lower than it.
            private static void PieceAbove(Mesh piece, float floor)
            {
                if (piece.bounds.min.y < floor - 0.1f)
                    throw new InvalidOperationException($"Kit mesh {piece.name} in {CoastKitName}.fbx starts at {piece.bounds.min.y:F2}, below {floor:F2} where it stands; export it from its first piece's origin (K13).");
            }

            // The sea and the land under the road as built meshes (user 2026-11-30): the 2026-11-30 survey found the old
            // 8 m land boxes fanning into a comb on every bend's outside and floating over the sea with nothing down to
            // the water. Now each run of land is one strip along the road, closed all round by a shore: a beach sloping
            // into the sea from the sand, a quay wall from the town and the city, foam where it meets the water and a band
            // of shallow water off a beach.
            private void Land(Transform parent)
            {
                var ground = new GroundMeshes();
                Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
                for (double s = 0d; s <= lap; s += 0.5d)
                {
                    Vector3 p = line.FrameAt(s).Position;
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                // As far out as the old sea box (the track's bounds and 450 m), its top where the box's was.
                min -= new Vector3(450f, 0f, 450f);
                max += new Vector3(450f, 0f, 450f);
                ground.For("Sea", sea).Quad(new Vector3(min.x, SeaTop, min.z), new Vector3(min.x, SeaTop, max.z),
                    new Vector3(max.x, SeaTop, max.z), new Vector3(max.x, SeaTop, min.z), Vector3.up);
                // Land is left out over the sea gap so the jump flies over open water, and under the bridges so they cross
                // it. Samples LandStep apart, the lap split evenly; the walk starts at a sample without land so every run
                // has two ends.
                int count = (int)Math.Ceiling(lap / LandStep);
                double step = lap / count;
                int first = -1;
                for (int k = 0; k < count && first < 0; k++)
                    if (!LandAt(k * step)) first = k;
                if (first < 0) throw new InvalidOperationException("Palm Coast's land runs round the whole lap; its shore needs an end (a bridge or the sea gap).");
                var run = new List<double>();
                for (int j = 1; j <= count; j++)
                {
                    double s = (first + j) % count * step;
                    if (LandAt(s)) { run.Add(s); continue; }
                    if (run.Count > 0) LandRun(run, step, ground);
                    run.Clear();
                }
                ground.Build(parent);
            }

            private const double LandStep = 2d;
            // The old sea box's top, which the yachts and the bridge piers were set by, and the sea bed the shore runs
            // down to.
            private const float SeaTop = Sea + 0.1f;
            private const float SeaBed = SeaTop - 0.6f;
            // Foam just above the sea, the shallows between, each band ShallowStep below the one inside it: where a bend's
            // inside or a neighbouring run lays one band over another, the one nearer the shore shows, not a flicker.
            private const float FoamTop = SeaTop + 0.1f;
            private const float ShallowsTop = SeaTop + 0.065f;
            private const float ShallowStep = 0.015f;
            private const int ShallowBands = 4;
            // The shallows' outer edge wanders between ShallowsOut ± ShallowsWander along the shore (it ran parallel to the
            // road before), and a corner jutting into the sea is rounded in steps of at most CornerStep degrees.
            private const float ShallowsWander = 6f;
            private const float CornerStep = 15f;

            private static Material[] ShallowMaterials()
            {
                var bands = new Material[ShallowBands];
                for (int k = 0; k < ShallowBands; k++)
                {
                    // The innermost band keeps the old material (M_PalmShallows) and its GUID.
                    string name = k == 0 ? "Shallows" : "Shallows" + k;
                    Color color = Color.Lerp(ShallowColor, SeaColor, (float)k / ShallowBands);
                    bands[k] = ExteriorAssets.Surface("Palm", name, color, ExteriorAssets.Grain.Water, WaterTile, WaterSmoothness);
                }
                return bands;
            }

            // The land's floors, each LandDrop lower than the one before, so two overlapping never share a plane and
            // flicker (user 2026-10-30).
            private enum Floor { Sand, Town, Paving }

            private Floor FloorAt(double s)
            {
                Scenery here = SceneryAt(s);
                switch (here)
                {
                    case Scenery.Climb: case Scenery.Beach: case Scenery.Umbrellas: return Floor.Sand;
                    case Scenery.Town: case Scenery.Stairs: return Floor.Town;
                    case Scenery.City: case Scenery.Harbour: return Floor.Paving;
                    default: throw new InvalidOperationException($"Palm Coast has no land at S {s:F1} ({here}).");
                }
            }

            private static float FloorTop(Floor floor) => Ground - (int)floor * LandDrop;

            private Material FloorMaterial(Floor floor) => floor == Floor.Sand ? sand : floor == Floor.Town ? townGround : pavingGround;

            private bool LandAt(double s) => !NearGap(s, 14d) && SceneryAt(s) != Scenery.Bridge;

            // How a floor meets the sea, in metres out from the land's edge: the shore's foot (0: a wall), how far its
            // top stays dry, the foam band, and the shallows beyond.
            private readonly struct Shore
            {
                internal readonly float Foot, Dry, FoamIn, FoamOut, ShallowsIn, ShallowsOut;

                internal Shore(float foot, float dry, float foamIn, float foamOut, float shallowsIn, float shallowsOut)
                {
                    Foot = foot; Dry = dry; FoamIn = foamIn; FoamOut = foamOut; ShallowsIn = shallowsIn; ShallowsOut = shallowsOut;
                }
            }

            // A beach: 10 m down to the bed, the first 4 m dry; the water line (SeaTop) about 7.1 m out, the foam over it.
            private static readonly Shore Beach = new Shore(10f, 4f, 6.4f, 8.2f, 7f, 20f);
            private static readonly Shore Quay = new Shore(0f, 0f, 0f, 0.9f, 0f, 0f);

            private static Shore ShoreOf(Floor floor) => floor == Floor.Sand ? Beach : Quay;

            // One run of land (samples in order along the lap): its floors, then its shore all the way round.
            private void LandRun(List<double> samples, double step, GroundMeshes ground)
            {
                int n = samples.Count;
                if (n < 2) throw new InvalidOperationException($"Palm Coast has a run of land one sample long at S {samples[0]:F1}; check the land's ends.");
                var left = new Vector3[n];
                var right = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    TrackFrame frame = line.FrameAt(samples[i]);
                    Vector3 across = frame.Right;
                    across.y = 0f;
                    across.Normalize();
                    float reach = definition.HalfWidthAt(samples[i]) + LandReach;
                    Vector3 centre = new Vector3(frame.Position.x, 0f, frame.Position.z);
                    left[i] = centre - across * reach;
                    right[i] = centre + across * reach;
                }
                // Each stretch between two samples takes the floor at its middle; a lower floor runs one stretch on under
                // a higher one beside it, so no slit opens where they meet.
                var floors = new Floor[n - 1];
                for (int i = 0; i < n - 1; i++) floors[i] = FloorAt((samples[i] + step * 0.5d) % lap);
                for (int i = 0; i < n - 1; i++)
                {
                    DrawFloor(floors[i], i);
                    if (i > 0 && floors[i - 1] > floors[i]) DrawFloor(floors[i - 1], i);
                    if (i < n - 2 && floors[i + 1] > floors[i]) DrawFloor(floors[i + 1], i);
                }

                void DrawFloor(Floor floor, int i)
                {
                    float y = FloorTop(floor);
                    ground.For(floor + "Ground", FloorMaterial(floor)).Quad(At(left[i], y), At(left[i + 1], y), At(right[i + 1], y), At(right[i], y), Vector3.up);
                }

                // The outline, anticlockwise from above (x right, z up) so the sea lies to the right of each step: up the right edge, across
                // the far end, back down the left edge, across the near end. A corner takes the higher floor beside it.
                var outline = new List<(Vector3 Point, Floor Floor)>(2 * n);
                for (int i = 0; i < n; i++) outline.Add((right[i], Higher(i)));
                for (int i = n - 1; i >= 0; i--) outline.Add((left[i], Higher(i)));
                Floor Higher(int i) => i == 0 ? floors[0] : i == n - 1 ? floors[n - 2] : (Floor)Math.Min((int)floors[i - 1], (int)floors[i]);
                ShoreRound(outline, ground, (int)Math.Round(samples[0] / step));
            }

            private static Vector3 At(Vector3 flat, float y) => new Vector3(flat.x, y, flat.z);

            // The shore along a closed outline: the slope or wall (dry top in the floor's material, the rest wet sand or
            // stone), the foam and the shallows, each offset out along its rim point's outward direction. A corner jutting
            // into the sea (a run's end at a bridge or the gap) turns into a fan of rim points at that one place, their
            // directions turning CornerStep at most apart, so every band goes round it in an arc (user 2026-11-30: the
            // bands met there at a right angle); the other corners keep the mitre. seed varies the shallows' edge from one
            // run of land to the next.
            private void ShoreRound(List<(Vector3 Point, Floor Floor)> outline, GroundMeshes ground, int seed)
            {
                int count = outline.Count;
                var normals = new Vector3[count];
                for (int i = 0; i < count; i++)
                {
                    Vector3 d = outline[(i + 1) % count].Point - outline[i].Point;
                    var normal = new Vector3(d.z, 0f, -d.x);
                    // Two samples at one place (a fold on a tight bend's inside) keep the step before's normal.
                    normals[i] = normal.sqrMagnitude > 1e-8f ? normal.normalized : normals[(i + count - 1) % count];
                }
                if (normals[0] == Vector3.zero) normals[0] = normals[count - 1];
                var rim = new List<(Vector3 Point, Floor Floor, Vector3 Out)>(count);
                for (int i = 0; i < count; i++)
                {
                    Vector3 before = normals[(i + count - 1) % count], after = normals[i];
                    // The sea on the right of each step means the land on the left: the walk turns left at a corner into
                    // the sea, and the normal with it, a negative angle about up (measured 2026-12-01: the fan on the
                    // positive side rounded the bends' insides and left the runs' ends square).
                    float turn = Vector3.SignedAngle(before, after, Vector3.up);
                    if (turn < -CornerStep)
                    {
                        int steps = Mathf.CeilToInt(-turn / CornerStep);
                        for (int k = 0; k <= steps; k++)
                            rim.Add((outline[i].Point, outline[i].Floor, Quaternion.AngleAxis(turn * k / steps, Vector3.up) * before));
                        continue;
                    }
                    Vector3 mitre = before + after;
                    mitre = mitre.sqrMagnitude > 1e-4f ? mitre.normalized : after;
                    // The mitre keeps each side's band its width round a corner; a sharp corner is capped at about 3 times.
                    rim.Add((outline[i].Point, outline[i].Floor, mitre / Mathf.Max(0.35f, Vector3.Dot(mitre, after))));
                }
                int n = rim.Count;
                // The shallows' outer edge at each rim point, wandering with the distance round the shore.
                var along = new float[n + 1];
                for (int i = 0; i < n; i++) along[i + 1] = along[i] + Vector3.Distance(rim[i].Point, rim[(i + 1) % n].Point);
                var reach = new float[n];
                for (int i = 0; i < n; i++)
                {
                    Shore shore = ShoreOf(rim[i].Floor);
                    reach[i] = shore.ShallowsOut > shore.ShallowsIn ? shore.ShallowsOut + ShallowsWander * Wander(along[i], along[n], seed) : shore.ShallowsOut;
                }
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    Floor floor = rim[i].Floor;
                    Shore a = ShoreOf(floor), b = ShoreOf(rim[j].Floor);
                    float topA = FloorTop(floor), topB = FloorTop(rim[j].Floor);
                    Vector3 pa = rim[i].Point, pb = rim[j].Point, oa = rim[i].Out, ob = rim[j].Out;
                    Vector3 dryA = At(pa + oa * a.Dry, Slope(topA, a, a.Dry)), dryB = At(pb + ob * b.Dry, Slope(topB, b, b.Dry));
                    if (a.Dry > 0f || b.Dry > 0f)
                        ground.For(floor + "Ground", FloorMaterial(floor)).Quad(At(pa, topA), At(pb, topB), dryB, dryA, null);
                    if (floor == Floor.Sand) ground.For("WetSand", wetSand).Quad(dryA, dryB, At(pb + ob * b.Foot, SeaBed), At(pa + oa * a.Foot, SeaBed), null);
                    // A wall's fan has no width at the wall: nothing to draw there.
                    else if (pa != pb) ground.For("Quay", stone).Quad(dryA, dryB, At(pb + ob * b.Foot, SeaBed), At(pa + oa * a.Foot, SeaBed), null);
                    ground.For("Foam", foam).Quad(At(pa + oa * a.FoamIn, FoamTop), At(pb + ob * b.FoamIn, FoamTop),
                        At(pb + ob * b.FoamOut, FoamTop), At(pa + oa * a.FoamOut, FoamTop), Vector3.up);
                    if (!(reach[i] > a.ShallowsIn || reach[j] > b.ShallowsIn)) continue;
                    for (int k = 0; k < ShallowBands; k++)
                    {
                        float inner = (float)k / ShallowBands, outer = (float)(k + 1) / ShallowBands, y = ShallowsTop - k * ShallowStep;
                        float inA = Mathf.Lerp(a.ShallowsIn, reach[i], inner), outA = Mathf.Lerp(a.ShallowsIn, reach[i], outer);
                        float inB = Mathf.Lerp(b.ShallowsIn, reach[j], inner), outB = Mathf.Lerp(b.ShallowsIn, reach[j], outer);
                        ground.For(k == 0 ? "Shallows" : "Shallows" + k, shallows[k]).Quad(At(pa + oa * inA, y), At(pb + ob * inB, y),
                            At(pb + ob * outB, y), At(pa + oa * outA, y), Vector3.up);
                    }
                }
            }

            // Smooth noise in [-1, 1] round a closed shore perimeter long: two octaves of value noise on lattices that
            // divide the perimeter, so the edge meets itself where the outline closes.
            private static float Wander(float distance, float perimeter, int seed)
                => 0.7f * Lattice(distance, perimeter, 36f, seed) + 0.3f * Lattice(distance, perimeter, 12f, seed + 7919);

            private static float Lattice(float distance, float perimeter, float cell, int seed)
            {
                int cells = Mathf.Max(3, Mathf.RoundToInt(perimeter / cell));
                float x = distance / perimeter * cells;
                int k = Mathf.FloorToInt(x);
                float t = x - k;
                t = t * t * (3f - 2f * t);
                float a = Hash(seed * 131 + k % cells), b = Hash(seed * 131 + (k + 1) % cells);
                return Mathf.Lerp(a, b, t) * 2f - 1f;
            }

            // The shore's height out from the edge: straight from the floor's top down to the bed at its foot (a wall's foot
            // is at the edge, so its dry top stays at the floor).
            private static float Slope(float top, Shore shore, float distance) => shore.Foot > 0f ? Mathf.Lerp(top, SeaBed, distance / shore.Foot) : top;

            // Built ground meshes by name (PalmCoastGround_<name>, saved by ExteriorAssets.SavePrefab), in the order first
            // asked for so a rebuild makes the same objects.
            private sealed class GroundMeshes
            {
                private readonly List<(string Name, Material Material, GroundMesh Mesh)> meshes = new List<(string, Material, GroundMesh)>();

                internal GroundMesh For(string name, Material material)
                {
                    foreach ((string Name, Material Material, GroundMesh Mesh) entry in meshes)
                        if (entry.Name == name)
                        {
                            if (entry.Material != material) throw new InvalidOperationException($"Ground mesh {name} asked for with two materials.");
                            return entry.Mesh;
                        }
                    var mesh = new GroundMesh();
                    meshes.Add((name, material, mesh));
                    return mesh;
                }

                internal void Build(Transform parent)
                {
                    foreach ((string name, Material material, GroundMesh mesh) in meshes)
                    {
                        var part = new GameObject(name);
                        part.transform.SetParent(parent, false);
                        part.AddComponent<MeshFilter>().sharedMesh = mesh.ToMesh("PalmCoastGround_" + name);
                        MeshRenderer renderer = part.AddComponent<MeshRenderer>();
                        renderer.sharedMaterial = material;
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = false;
                        GameObjectUtility.SetStaticEditorFlags(part, StaticEditorFlags.BatchingStatic);
                    }
                }
            }

            // Quads with world-metre UVs (x, z), as the road's grain is laid; a quad's corners go clockwise seen from its
            // front, and a quad without a normal takes its face's.
            private sealed class GroundMesh
            {
                private readonly List<Vector3> vertices = new List<Vector3>();
                private readonly List<Vector3> normals = new List<Vector3>();
                private readonly List<Vector2> uvs = new List<Vector2>();
                private readonly List<int> triangles = new List<int>();

                internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3? normal)
                {
                    Vector3 face = Vector3.Cross(b - a, c - a);
                    if (face.sqrMagnitude < 1e-10f) face = Vector3.Cross(c - a, d - a);
                    Vector3 n = normal ?? (face.sqrMagnitude > 1e-10f ? face.normalized : Vector3.up);
                    int first = vertices.Count;
                    foreach (Vector3 corner in new[] { a, b, c, d })
                    {
                        vertices.Add(corner);
                        normals.Add(n);
                        uvs.Add(new Vector2(corner.x, corner.z));
                    }
                    triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
                    triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
                }

                internal Mesh ToMesh(string name)
                {
                    if (vertices.Count == 0) throw new InvalidOperationException($"Ground mesh {name} is empty.");
                    var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                    mesh.SetVertices(vertices);
                    mesh.SetNormals(normals);
                    mesh.SetUVs(0, uvs);
                    mesh.SetTriangles(triangles, 0);
                    mesh.RecalculateTangents();
                    mesh.RecalculateBounds();
                    return mesh;
                }
            }

            // Both faces drawn (URP Lit's Render Face: Both); the builder's normals face up either way.
            private static Material TwoSided(Material material)
            {
                material.SetFloat("_Cull", (float)CullMode.Off);
                EditorUtility.SetDirty(material);
                return material;
            }

            private bool NearGap(double s, double margin)
            {
                foreach ((double start, double end) in gaps)
                    if (s > start - margin && s < end + margin) return true;
                return false;
            }

            private void StartArch(Transform parent)
            {
                TrackFrame frame = line.FrameAt(0d);
                Transform arch = Group("Checkered start arch", parent);
                arch.SetPositionAndRotation(new Vector3(frame.Position.x, frame.Position.y, frame.Position.z), Flat(frame.Forward));
                float half = definition.HalfWidthAt(0d) + 1.8f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Box("Arch post", arch, new Vector3(side * half, 5.4f, 0f), new Vector3(1.4f, 11.6f, 1.4f), white);
                    for (int band = 0; band < 6; band++)
                        Box("Arch post stripe", arch, new Vector3(side * half, 1f + band * 1.9f, 0f), new Vector3(1.5f, 0.6f, 1.5f), band % 2 == 0 ? violet : cyan);
                }
                Box("Arch beam", arch, new Vector3(0f, 11.4f, 0f), new Vector3(half * 2f + 1.4f, 2.6f, 1.2f), white);
                int squares = Mathf.CeilToInt(half * 2f / 1.2f);
                for (int i = 0; i < squares; i++)
                    for (int row = 0; row < 2; row++)
                        Box("Checker", arch, new Vector3(-half + 0.6f + i * 1.2f, 10.75f + row * 1.3f, 0.66f), new Vector3(1.2f, 1.3f, 0.1f), (i + row) % 2 == 0 ? dark : white);
                // The name faces the runners coming to the line (and on the grid), the checkers the ones leaving it.
                Lettering(arch, "PALM COAST", 14f, -0.68f);
                corridor.Reserve(arch.position, half + 2f);
            }

            private void Bridges(Transform parent)
            {
                int index = 0;
                for (double s = 4d; s < lap; s += 12d)
                {
                    if (SceneryAt(s) != Scenery.Bridge) continue;
                    TrackFrame frame = line.FrameAt(s);
                    // Below the runner only upright posts, 3 m out: the clearance check measures world-aligned bounds, and a
                    // diagonal brace on a diagonal stretch of road swells them in toward the road. The truss is overhead.
                    float half = definition.HalfWidthAt(s) + 3f;
                    Transform portal = Group("Bridge portal " + index++, parent);
                    portal.SetPositionAndRotation(frame.Position, Flat(frame.Forward));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Box("Truss post", portal, new Vector3(side * half, 5.2f, 0f), new Vector3(0.7f, 11.4f, 0.7f), red);
                        // The bridges cross open water (no land under them): a pier from the post down into the sea.
                        float drop = frame.Position.y - Sea;
                        Box("Bridge pier", portal, new Vector3(side * half, -drop * 0.5f - 0.5f, 0f), new Vector3(1.4f, drop, 1.4f), white);
                        Box("Truss lower chord", portal, new Vector3(side * half, 9.6f, 0f), new Vector3(0.5f, 0.4f, 12f), red);
                        Box("Truss upper chord", portal, new Vector3(side * half, 10.7f, 0f), new Vector3(0.6f, 0.6f, 12f), red);
                        Beam("Truss brace", portal, new Vector3(side * half, 9.6f, -6f), new Vector3(side * half, 10.7f, 0f), 0.3f, red);
                        Beam("Truss brace", portal, new Vector3(side * half, 10.7f, 0f), new Vector3(side * half, 9.6f, 6f), 0.3f, red);
                    }
                    Box("Truss top beam", portal, new Vector3(0f, 10.7f, 0f), new Vector3(half * 2f + 0.7f, 0.6f, 0.6f), red);
                    // Overhead X bracing to the next portal, so the bridge reads as one steel truss (all above 9 m).
                    Beam("Truss roof brace", portal, new Vector3(-half, 10.7f, 0f), new Vector3(half, 10.7f, 12f), 0.3f, red);
                    Beam("Truss roof brace", portal, new Vector3(half, 10.7f, 0f), new Vector3(-half, 10.7f, 12f), 0.3f, red);
                }
            }

            // Yachts out on the water beside the jump, both sides of the climb, clear of the road.
            // The yachts (K13, user 2026-12-01): round the sea gap as before, and now also out on the open water off both
            // bridges and the harbour, where the 2026-12-01 survey found only empty sea. One mesh per material.
            private void Yachts(Transform parent)
            {
                yachtGroup = parent;
                double gapMiddle = (gaps[0].Start + gaps[0].End) * 0.5d;
                int index = 0, offshore = 0;
                for (int k = -2; k <= 2; k++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        TrackFrame frame = line.FrameAt(gapMiddle + k * 24d);
                        // Beyond the land under the road (its half width is the road's plus LandReach).
                        Vector3 position = frame.Position + frame.Right * side * (definition.HalfWidthAt(gapMiddle) + LandReach + 12f + (k + 2) % 3 * 14f);
                        // Past the next run's beach too: one of the old spots put the hull into its sand (Codex 2026-12-01).
                        if (!OpenSea(position, GapYachtClear) || !corridor.Available(position, YachtRadius)) continue;
                        Yacht(parent, position, Quaternion.Euler(0f, 30f * k + (side < 0 ? 0f : 180f), 0f), index++);
                    }
                int seed = 300;
                for (double s = 13d; s < lap; s += 26d)
                {
                    Scenery here = SceneryAt(s);
                    if (here != Scenery.Bridge && here != Scenery.Harbour || NearGap(s, 40d)) continue;
                    TrackFrame frame = line.FrameAt(s);
                    for (int side = -1; side <= 1; side += 2, seed++)
                    {
                        float outward = definition.HalfWidthAt(s) + LandReach + 30f + Hash(seed * 7) * 90f;
                        Vector3 position = frame.Position + Across(frame) * side * outward + Along(frame) * (Hash(seed * 11) - 0.5f) * 20f;
                        if (!OpenSea(position, ShoreBand) || !corridor.Available(position, YachtRadius)) continue;
                        Yacht(parent, position, Quaternion.Euler(0f, Hash(seed * 13) * 360f, 0f), index++);
                        offshore++;
                    }
                }
                if (offshore == 0) throw new InvalidOperationException("Palm Coast put no yachts off its bridges or harbour; check the open-water test.");
                MergeByMaterial(parent, MeshPrefix, "Yachts");
                Debug.Log($"Palm Coast yachts ({CoastKitName}): {index - offshore} round the sea gap, {offshore} off the bridges and the harbour.", parent);
            }

            // K13: a yacht's hull goes this far under the water, so its stripe (0.5 .. 0.85 m up) shows (the kit's 1.0 m
            // hid it); a harbour boat a little deeper, its deck lower.
            private const float YachtSink = 0.3f, BoatSink = 0.45f;
            private const float YachtRadius = 8f;
            // How far past the land's edge the shore and its shallows reach (Beach: the shallows out to 26 m; a concave
            // corner's mitre can push them further, so an offshore yacht may still float over shallow water there).
            private const float ShoreBand = 30f;
            // A yacht by the sea gap stays past every run's beach slope (Beach: 10 m) by its half length (6 m).
            private const float GapYachtClear = 16f;

            private void Yacht(Transform parent, Vector3 position, Quaternion turn, int index)
            {
                position.y = SeaTop - YachtSink + yachtHull.bounds.extents.y;
                Transform yacht = Group("Yacht " + index, parent);
                yacht.SetPositionAndRotation(position, turn);
                Piece("Hull", yacht, Vector3.zero, white, yachtHull);
                Piece("Stripe", yacht, Vector3.zero, cyan, yachtStripe);
                Piece("Cabin", yacht, Vector3.zero, white, yachtCabin);
                Piece("Glass", yacht, Vector3.zero, glass, yachtGlass);
                Piece("Mast", yacht, Vector3.zero, metal, yachtMast);
                Piece("Sail", yacht, Vector3.zero, white, yachtSail);
                corridor.Reserve(position, YachtRadius);
            }

            private static Vector3 Across(TrackFrame frame)
            {
                Vector3 across = frame.Right;
                across.y = 0f;
                return across.normalized;
            }

            private static Vector3 Along(TrackFrame frame)
            {
                Vector3 along = frame.Forward;
                along.y = 0f;
                return along.normalized;
            }

            // The land's sample points and reaches, made the first time: every LandAt sample's disc of the road's half
            // width plus LandReach (LandRun lays its edges that far out). The discs cover a run's square-cut ends and a
            // reach beyond them too, so the test errs toward leaving water empty, never toward a prop on land.
            private List<(Vector3 Centre, float Reach)> landDiscs;

            // Whether position (x, z) lies beyond every run of land by clearance: out on the water.
            private bool OpenSea(Vector3 position, float clearance)
            {
                if (landDiscs == null)
                {
                    landDiscs = new List<(Vector3, float)>();
                    for (double s = 0d; s < lap; s += LandStep)
                        if (LandAt(s)) landDiscs.Add((line.FrameAt(s).Position, definition.HalfWidthAt(s) + LandReach));
                }
                foreach ((Vector3 centre, float reach) in landDiscs)
                {
                    float limit = reach + clearance, dx = position.x - centre.x, dz = position.z - centre.z;
                    if (dx * dx + dz * dz < limit * limit) return false;
                }
                return true;
            }

            private void Buildings(Transform parent)
            {
                int index = 0, front = 0, behind = 0, houses = 0;
                for (double s = 10d; s < lap; s += 24d)
                {
                    Scenery here = SceneryAt(s);
                    bool city = here == Scenery.City || here == Scenery.Harbour;
                    bool town = here == Scenery.Town || here == Scenery.Stairs;
                    if (!city && !town) continue;
                    TrackFrame frame = line.FrameAt(s);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // A tower of 4 or 5 bays (13.2 or 16.2 m) and 5 to 11 floors above its shops (20.8 .. 40 m), the
                        // row behind one bay wider and 9 to 15 floors (33.6 .. 52.8 m): the old towers' 12 .. 16 m and
                        // 20 .. 41 m, 34 .. 52 m behind, in whole bays and floors (docs/ART_REQUEST_PROPS.md K9 C1, C2).
                        int bays = city ? 4 + (int)(Hash(index * 29 + 9) * 2f) : 3 + index % 2;
                        float width = city ? CityTowerAssembly.Width(bays) : TownHouseAssembly.Width(bays);
                        float depth = city ? 12f : 9f;
                        float radius = new Vector2(width, depth).magnitude * 0.5f + 1f;
                        Vector3 position = frame.Position + frame.Right * side * (definition.HalfWidthAt(s) + 6f + radius);
                        position.y = Footing;
                        Quaternion facing = Flat(-frame.Right * side);
                        if (corridor.Available(position, radius))
                        {
                            if (city) { Tower(District(parent, here), position, facing, bays, depth, 5 + index % 4 * 2, index); front++; }
                            else { TownHouse(District(parent, here), position, facing, bays, depth, 2 + index % 3, index); houses++; }
                            corridor.Reserve(position, radius);
                        }
                        // The city's skyline: a taller tower behind, half a step along, as dense as the reference's high-rises.
                        if (city)
                        {
                            TrackFrame rear = line.FrameAt(s + 12d);
                            Vector3 back = rear.Position + rear.Right * side * (definition.HalfWidthAt(s) + 6f + radius * 3f + 4f);
                            back.y = Footing;
                            if (corridor.Available(back, radius))
                            {
                                Tower(District(parent, here), back, Flat(-rear.Right * side), bays + 1, depth + 2f, 9 + index % 3 * 3, index + 1000);
                                corridor.Reserve(back, radius);
                                behind++;
                            }
                        }
                        index++;
                    }
                }
                foreach (Transform district in townDistricts) MergeByMaterial(district, MeshPrefix, district.name.Split(' ')[0]);
                foreach (Transform district in towerDistricts) MergeByMaterial(district, MeshPrefix, district.name.Split(' ')[0]);
                // The counts the merge hides (the merged districts keep no building groups).
                Debug.Log($"Palm Coast buildings: {front} city towers along the road and {behind} behind ({CityTowerAssembly.KitName}), {houses} town houses ({TownHouseAssembly.KitName}).");
            }

            // The group a building of this scenery goes in, made the first time: "Town houses", "Stairs houses",
            // "City towers" or "Harbour towers".
            private Transform District(Transform parent, Scenery here)
            {
                bool towers = here == Scenery.City || here == Scenery.Harbour;
                string name = towers ? (here == Scenery.City ? "City" : "Harbour") + " towers" : (here == Scenery.Town ? "Town" : "Stairs") + " houses";
                List<Transform> districts = towers ? towerDistricts : townDistricts;
                foreach (Transform district in districts)
                    if (district.name == name) return district;
                Transform made = Group(name, parent);
                districts.Add(made);
                return made;
            }

            // A city tower of the city tower kit's façade bays (CityTowerAssembly) in the city's building colours (user
            // 2026-11-19, "빌딩에 어울릴만한 색으로").
            private void Tower(Transform parent, Vector3 position, Quaternion facing, int bays, float depth, int floors, int index)
                => CityTowerAssembly.Tower(towerKit, parent, "City tower " + index, position, facing, bays, depth, floors, index,
                    new CityTowerAssembly.Colours(
                        Pick(index * 3 + 1, towerLimestone, towerConcrete, towerSlate, towerBrick, towerSandstone, towerWarmGrey, towerOffWhite),
                        Pick(index * 5 + 2, white, concrete, stone), glass, dark, metal, Pick(index * 19 + 7, white, yellow, cyan, pink),
                        Pick(index * 17 + 6, violet, terracotta, mint, apricot, cyan), concrete));

            // A house of the pink town, two to four storeys of the town house kit's façade bays (docs/ART_REQUEST_PROPS.md
            // K8, user 2026-11-19): on the ground floor a door bay and shop or shuttered-window bays, above one kind of bay
            // per floor (shuttered, tall with a railing, or a narrow pair), a cornice under the roof and on some a band
            // between floors. The plastered body, the plinth and the roof stay boxes; a pitched roof gets the kit's gable and
            // on some a chimney. An upper balcony or a striped awning on some, as before.
            private void TownHouse(Transform parent, Vector3 position, Quaternion facing, int bays, float depth, int storeys, int index)
            {
                float width = TownHouseAssembly.Width(bays);
                float height = TownHouseAssembly.Height(storeys);
                Transform house = Group("Town house " + index, parent);
                house.SetPositionAndRotation(position, facing);
                Material walls = Pick(index * 3 + 11, pink, apricot, cream, white, mint);
                Material shutters = Pick(index * 5 + 12, cyan, mint, white, terracotta);
                Material trim = walls == white ? cream : white;
                Box("Plaster walls", house, new Vector3(0f, height * 0.5f, 0f), new Vector3(width, height, depth), walls);
                Box("Plinth", house, new Vector3(0f, 0.4f, 0f), new Vector3(width + 0.2f, 0.8f, depth + 0.2f), stone);
                float wall = depth * 0.5f;
                if (Hash(index * 7 + 13) > 0.45f)
                {
                    float rise = width * 0.22f;
                    float slope = Mathf.Atan2(rise, width * 0.5f) * Mathf.Rad2Deg;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        GameObject panel = Box("Tiled roof", house, new Vector3(side * width * 0.25f, height + rise * 0.5f, 0f),
                            new Vector3(new Vector2(width * 0.5f, rise).magnitude + 0.4f, 0.3f, depth + 0.6f), terracotta);
                        panel.transform.localRotation = Quaternion.Euler(0f, 0f, -side * slope);
                    }
                    TownHouseAssembly.Gable(townKit, house, width, depth, height, rise, walls);
                    if (Hash(index * 47 + 18) > 0.5f)
                        TownHouseAssembly.Chimney(townKit, house, width, depth, height, rise, Hash(index * 53 + 19) > 0.5f ? 1f : -1f, stone);
                }
                else
                {
                    Box("Flat roof", house, new Vector3(0f, height + 0.2f, 0f), new Vector3(width + 0.3f, 0.4f, depth + 0.3f), stone);
                    Box("Parapet", house, new Vector3(0f, height + 0.7f, wall), new Vector3(width + 0.3f, 0.6f, 0.25f), walls);
                }
                TownHouseAssembly.Facade(townKit, house, bays, depth, storeys, index,
                    new TownHouseAssembly.Colours(trim, glass, shutters, Pick(index * 37 + 15, wood, cyan, terracotta), metal, wood, pink, leaf, yellow, violet));
                float extra = Hash(index * 41 + 16);
                if (extra < 0.4f)
                {
                    Box("Balcony slab", house, new Vector3(0f, TownHouseAssembly.GroundStorey + 0.2f, wall + 0.66f), new Vector3(width * 0.5f, 0.2f, 1.2f), stone);
                    Box("Balcony rail", house, new Vector3(0f, TownHouseAssembly.GroundStorey + 0.75f, wall + 1.21f), new Vector3(width * 0.5f, 0.9f, 0.08f), white);
                }
                else if (extra < 0.75f)
                {
                    Material stripe = Pick(index * 43 + 17, violet, terracotta, cyan, mint);
                    for (int s = 0; s < 5; s++)
                        Box("Striped awning", house, new Vector3((s - 2) * width * 0.17f, 3.1f, wall + 1f), new Vector3(width * 0.17f, 0.25f, 2f), s % 2 == 0 ? stripe : white);
                }
            }

            // Street life along the city and the town, just outside the road: lamp posts, benches, planters, flag poles
            // and parked cars, chosen by place (user 2026-10-30, "유령도시같은 느낌").
            private void StreetLife(Transform parent)
            {
                int index = 0;
                for (double s = 5d; s < lap; s += 9d)
                {
                    Scenery here = SceneryAt(s);
                    if (here != Scenery.City && here != Scenery.Harbour && here != Scenery.Town && here != Scenery.Stairs) continue;
                    TrackFrame frame = line.FrameAt(s);
                    int side = index % 2 == 0 ? -1 : 1;
                    float pick = Hash(index * 7 + 101);
                    float radius = pick < 0.3f ? 2.5f : pick < 0.5f ? 1.3f : 0.8f;
                    // 1.5 radii out: the square kerb turned with a diagonal road grows its world-aligned bounds by up to 1.41.
                    Vector3 position = frame.Position + frame.Right * side * (definition.HalfWidthAt(s) + 2.4f + radius * 1.5f);
                    position.y = Footing;
                    index++;
                    if (!corridor.Available(position, radius)) continue;
                    Transform spot = Group("Street " + index, parent);
                    spot.SetPositionAndRotation(position, Flat(frame.Forward));
                    // The land is 2.6 m below the road: a paved kerb block from the footing brings the props up to the road.
                    float top = frame.Position.y - Footing;
                    Box("Kerb", spot, new Vector3(0f, top * 0.5f, 0f), new Vector3(radius * 2f, top, radius * 2f), paving);
                    if (pick < 0.3f) Car(spot, top, index);
                    else if (pick < 0.5f)
                    {
                        Box("Bench seat", spot, new Vector3(0f, top + 0.45f, 0f), new Vector3(0.5f, 0.12f, 1.8f), wood);
                        Box("Bench back", spot, new Vector3(side * 0.22f, top + 0.8f, 0f), new Vector3(0.1f, 0.5f, 1.8f), wood);
                        for (int leg = -1; leg <= 1; leg += 2)
                            Box("Bench leg", spot, new Vector3(0f, top + 0.2f, leg * 0.75f), new Vector3(0.45f, 0.4f, 0.1f), metal);
                    }
                    else if (pick < 0.7f)
                    {
                        Box("Lamp post", spot, new Vector3(0f, top + 2.6f, 0f), new Vector3(0.16f, 5.2f, 0.16f), metal);
                        Box("Lamp arm", spot, new Vector3(-side * 0.5f, top + 5.1f, 0f), new Vector3(1f, 0.12f, 0.12f), metal);
                        Box("Lamp head", spot, new Vector3(-side * 0.9f, top + 5f, 0f), new Vector3(0.45f, 0.2f, 0.3f), white);
                    }
                    else if (pick < 0.85f)
                    {
                        Box("Planter", spot, new Vector3(0f, top + 0.4f, 0f), new Vector3(1.2f, 0.8f, 1.2f), stone);
                        Shape("Shrub", spot, new Vector3(0f, top + 1.2f, 0f), new Vector3(1.3f, 1.1f, 1.3f), leaf, Sphere);
                    }
                    else
                    {
                        Box("Flag pole", spot, new Vector3(0f, top + 3.5f, 0f), new Vector3(0.12f, 7f, 0.12f), white);
                        Box("Flag", spot, new Vector3(0f, top + 6.2f, 0.7f), new Vector3(0.05f, 1.2f, 1.4f), Pick(index * 13 + 102, cyan, violet, yellow, red, mint));
                    }
                    corridor.Reserve(position, radius);
                }
            }

            private void Car(Transform spot, float top, int index)
            {
                Material paint = Pick(index * 29 + 103, red, cyan, white, yellow, mint, concrete);
                Box("Car body", spot, new Vector3(0f, top + 0.6f, 0f), new Vector3(1.8f, 0.7f, 4.2f), paint);
                Box("Car cabin", spot, new Vector3(0f, top + 1.2f, -0.2f), new Vector3(1.6f, 0.6f, 2.2f), paint);
                Box("Car windows", spot, new Vector3(0f, top + 1.2f, -0.2f), new Vector3(1.65f, 0.4f, 2.1f), dark);
                for (int x = -1; x <= 1; x += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        GameObject wheel = Shape("Wheel", spot, new Vector3(x * 0.85f, top + 0.33f, z * 1.35f), new Vector3(0.66f, 0.25f, 0.66f), tire, Cylinder);
                        wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    }
            }

            private void Palms(Transform parent)
            {
                // Both sides every 12 m (user 2026-10-30, denser); the crowns' spacing keeps them apart where they would touch.
                for (double s = 6d; s < lap; s += 12d)
                {
                    Scenery here = SceneryAt(s);
                    if (here == Scenery.Bridge || NearGap(s, 6d)) continue;
                    TrackFrame frame = line.FrameAt(s);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // A palm's radius is its crown's; Clear wants the road's half width + 1.5 m + that radius between
                        // the trunk and the road's middle. PalmCrown under-counts the crown: with the trunk's lean the frond
                        // tips reach about 5.7 m from the foot (5.6 m with the old boards; Codex 2026-11-11). The clearance
                        // check measures the real bounds against the road.
                        Vector3 position = frame.Position + frame.Right * side * (definition.HalfWidthAt(s) + 7f);
                        position.y = Footing;
                        if (!corridor.Available(position, PalmCrown)) continue;
                        Palm(parent, position, 9f + (int)(s + side) % 4, (float)((s + side * 90d) * 37d % 360d));
                        corridor.Reserve(position, PalmCrown);
                    }
                }
            }

            // A gently leaning trunk of stacked rings and seven drooping fronds round a coconut cluster.
            private void Palm(Transform parent, Vector3 position, float height, float turn)
            {
                Transform palm = Group("Palm tree", parent);
                palm.SetPositionAndRotation(position, Quaternion.Euler(0f, turn, 0f));
                const int Rings = 6;
                Vector3 top = Vector3.zero;
                for (int i = 0; i < Rings; i++)
                {
                    float t = (i + 0.5f) / Rings;
                    Vector3 at = new Vector3(Mathf.Sin(t * 1.2f) * 1.4f, height * t, 0f);
                    Shape("Trunk ring", palm, at, new Vector3(0.75f - t * 0.2f, height / Rings + 0.1f, 0.75f - t * 0.2f), trunk, palmTrunk);
                    top = at + Vector3.up * height / Rings * 0.5f;
                }
                Shape("Coconuts", palm, top + Vector3.down * 0.3f, Vector3.one * 1f, trunk, Sphere);
                for (int f = 0; f < 7; f++)
                {
                    float angle = f * 360f / 7f;
                    Vector3 out1 = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 1f);
                    // The kit frond droops 1.2 m by itself, so it tips down only 10 degrees, not the old flat board's 22
                    // (user 2026-11-11, K3 PALM). Its stalk end is pinned at the coconuts, just out from the trunk.
                    Quaternion tilt = Quaternion.LookRotation(out1) * Quaternion.Euler(FrondTilt, 0f, 0f);
                    Vector3 stalk = top + out1 * 0.35f + Vector3.down * 0.3f;
                    GameObject frond = Shape("Frond", palm, stalk - tilt * FrondStalk, FrondSize, leaf, palmFrond);
                    frond.transform.localRotation = tilt;
                }
            }

            // A beach parasol (user 2026-11-30, "파라솔도 너무 직각이다": it was a flat cylinder with a smaller one on top):
            // a round pole and an eight-panel canopy peaked at the pole, its ribs drooping to the rim and each panel's edge
            // dipping in between them, the panels alternately violet and white (two meshes of four panels, one material
            // each). Each stands tilted a little, turned its own way.
            private const float CanopyRadius = 2.1f;
            private const float CanopyRim = 3.0f;
            private const float CanopyPeak = 3.6f;
            private const float PoleTop = 3.7f;
            private const float ParasolTilt = 6f;

            private void Umbrellas(Transform parent)
            {
                // Made at the first parasol placed: a mesh no filter points at would be neither saved nor destroyed
                // (ExteriorAssets.SavePrefab goes by the filters).
                Mesh canopyA = null, canopyB = null;
                int index = 0;
                for (double s = 3d; s < lap; s += 11d)
                {
                    Scenery here = SceneryAt(s);
                    if (here != Scenery.Umbrellas && here != Scenery.Beach) continue;
                    TrackFrame frame = line.FrameAt(s);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 position = frame.Position + frame.Right * side * (definition.HalfWidthAt(s) + 11f + index % 3 * 3f);
                        position.y = Footing;
                        if (!corridor.Available(position, 2.6f)) continue;
                        Transform spot = Group("Beach umbrella " + index, parent);
                        spot.SetPositionAndRotation(position, Flat(frame.Forward));
                        if (canopyA == null)
                        {
                            canopyA = Canopy("PalmCoastParasol_CanopyA", 0);
                            canopyB = Canopy("PalmCoastParasol_CanopyB", 1);
                        }
                        Transform parasol = Group("Parasol", spot);
                        Vector3 lean = Quaternion.Euler(0f, 360f * Hash(index * 3 + 1), 0f) * Vector3.right;
                        parasol.localRotation = Quaternion.AngleAxis(ParasolTilt * Hash(index * 3 + 2), lean) * Quaternion.Euler(0f, 45f * Hash(index * 3 + 3), 0f);
                        Shape("Umbrella pole", parasol, new Vector3(0f, PoleTop * 0.5f, 0f), new Vector3(0.1f, PoleTop, 0.1f), white, Cylinder);
                        Piece("Umbrella canopy", parasol, Vector3.zero, violet, canopyA);
                        Piece("Umbrella canopy white", parasol, Vector3.zero, white, canopyB);
                        Box("Sun lounger", spot, new Vector3(1.6f, 0.35f, 0.6f), new Vector3(0.9f, 0.25f, 2.2f), white);
                        Box("Lounger back", spot, new Vector3(1.6f, 0.65f, -0.4f), new Vector3(0.9f, 0.6f, 0.2f), white);
                        corridor.Reserve(position, 2.6f);
                        index++;
                    }
                }
            }

            // Every other one of the canopy's eight panels, from first (0 or 1), both faces (seen from below by the runner
            // too), flat-shaded; its origin at the pole's foot. Each panel is two triangles from the peak: to one rib's end,
            // to the dip halfway along the rim, to the next rib's end.
            private static Mesh Canopy(string name, int first)
            {
                const int panels = 8;
                var vertices = new List<Vector3>();
                var normals = new List<Vector3>();
                var triangles = new List<int>();
                var peak = new Vector3(0f, CanopyPeak, 0f);
                for (int p = first; p < panels; p += 2)
                {
                    Vector3 rib0 = Rib(p), rib1 = Rib(p + 1);
                    float middle = (p + 0.5f) / panels * 360f;
                    // The cloth between two ribs sags in from the rim and up a little.
                    Vector3 dip = Quaternion.Euler(0f, middle, 0f) * new Vector3(0f, CanopyRim + 0.08f, CanopyRadius * 0.9f);
                    Face(peak, rib0, dip);
                    Face(peak, dip, rib1);
                }
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;

                Vector3 Rib(int r) => Quaternion.Euler(0f, (float)r / panels * 360f, 0f) * new Vector3(0f, CanopyRim, CanopyRadius);

                // One triangle, its top clockwise seen from above (Unity's front face), and its underside.
                void Face(Vector3 a, Vector3 b, Vector3 c)
                {
                    Vector3 up = Vector3.Cross(b - a, c - a).normalized;
                    if (up.y < 0f) { (b, c) = (c, b); up = -up; }
                    Add(a, b, c, up);
                    Add(a, c, b, -up);
                }

                void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
                {
                    int start = vertices.Count;
                    vertices.Add(a); vertices.Add(b); vertices.Add(c);
                    normals.Add(normal); normals.Add(normal); normals.Add(normal);
                    triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                }
            }

            // PALM stage 2 (user 2026-12-01; the 2026-12-01 survey found the harbour no different from the city, the climb
            // bare sand and the sea off the bridges empty): the harbour's boats, bollards, crates and buoys, lifeguard
            // towers on the beaches, plants and stones on the climb's sand with rocks at its water line, and rock islets off
            // the bridges. One mesh per material.
            private void CoastProps(Transform parent)
            {
                coastGroup = parent;
                Harbour(parent);
                Lifeguards(parent);
                Climb(parent);
                Islets(parent);
                MergeByMaterial(parent, MeshPrefix, "Coast");
            }

            // Along the harbour's quay walls: a boat moored a few metres off the wall every HarbourStep where open water
            // lies beyond, a bollard on the wall's edge, and every third step a stack of crates set back from the edge and
            // a buoy out in the basin.
            private const double HarbourStep = 10d;

            private void Harbour(Transform parent)
            {
                int boats = 0, bollards = 0, crates = 0, buoys = 0, seed = 700, step = 0;
                float quay = FloorTop(Floor.Paving);
                for (double s = 5d; s < lap; s += HarbourStep, step++)
                {
                    if (SceneryAt(s) != Scenery.Harbour || !LandAt(s)) continue;
                    TrackFrame frame = line.FrameAt(s);
                    Vector3 centre = new Vector3(frame.Position.x, 0f, frame.Position.z), across = Across(frame), along = Along(frame);
                    float edge = definition.HalfWidthAt(s) + LandReach;
                    for (int side = -1; side <= 1; side += 2, seed++)
                    {
                        Vector3 boat = centre + across * side * (edge + boatHull.bounds.extents.x + 2f + Hash(seed * 7) * 3f);
                        if (OpenSea(boat, boatHull.bounds.extents.x) && corridor.Available(boat, boatHull.bounds.extents.z))
                        {
                            boat.y = SeaTop - BoatSink + boatHull.bounds.extents.y;
                            Transform moored = Group("Moored boat " + seed, parent);
                            moored.SetPositionAndRotation(boat, Flat(along * (Hash(seed * 11) < 0.5f ? 1f : -1f)));
                            Piece("Hull", moored, Vector3.zero, white, boatHull);
                            Piece("Cabin", moored, Vector3.zero, Hash(seed * 13) < 0.5f ? red : cyan, boatCabin);
                            corridor.Reserve(boat, boatHull.bounds.extents.z);
                            boats++;
                        }
                        // Bollards, crates and the buoy only where water lies just past this edge: where the next run's land
                        // overlaps it, the edge is inside a square, not on the water (2026-12-01 render). The boat above
                        // has its own open-water test, so now and then one is moored with no bollard beside it.
                        if (!OpenSea(centre + across * side * (edge + 1.5f) + along * 2f, 0.5f)) continue;
                        Vector3 post = centre + across * side * (edge - 0.6f) + along * 2f;
                        if (corridor.Available(post, 0.4f))
                        {
                            post.y = quay + bollard.bounds.extents.y - 0.02f;
                            Piece("Bollard", Group("Bollard " + seed, parent), post, metal, bollard);
                            corridor.Reserve(post, 0.4f);
                            bollards++;
                        }
                        if (step % 3 != 0) continue;
                        Vector3 stack = centre + across * side * (edge - 4f) - along * 3f;
                        if (corridor.Available(stack, 2f))
                        {
                            Transform pile = Group("Crates " + seed, parent);
                            pile.SetPositionAndRotation(new Vector3(stack.x, quay, stack.z), Flat(along));
                            int count = 2 + (int)(Hash(seed * 17) * 3f);
                            float pitch = crate.bounds.size.x + 0.05f;
                            int ground = count > 2 ? count - 1 : count;
                            for (int c = 0; c < count; c++)
                            {
                                // Side by side along the quay round the pile's middle; with three or more, the last sits
                                // across the first two.
                                bool top = c == count - 1 && count > 2;
                                float x = ((top ? 0.5f : c) - (ground - 1) * 0.5f) * pitch;
                                var at = new Vector3(x, crate.bounds.extents.y + (top ? crate.bounds.size.y : 0f), (Hash(seed * 19 + c) - 0.5f) * 0.3f);
                                Piece("Crate", pile, at, wood, crate).transform.localRotation = Quaternion.Euler(0f, (Hash(seed * 23 + c) - 0.5f) * 20f, 0f);
                                crates++;
                            }
                            corridor.Reserve(stack, 2f);
                        }
                        Vector3 buoy = centre + across * side * (edge + 16f + Hash(seed * 29) * 12f);
                        if (OpenSea(buoy, 3f) && corridor.Available(buoy, 1f))
                        {
                            // K13: the float's centre is its water line.
                            buoy.y = SeaTop;
                            Transform marker = Group("Buoy " + seed, parent);
                            marker.SetPositionAndRotation(buoy, Quaternion.Euler(0f, Hash(seed * 31) * 360f, 0f));
                            Piece("Float", marker, Vector3.zero, red, buoyFloat);
                            Piece("Top", marker, Vector3.zero, yellow, buoyTop);
                            corridor.Reserve(buoy, 1f);
                            buoys++;
                        }
                    }
                }
                if (boats == 0) throw new InvalidOperationException("Palm Coast moored no boats along its harbour; check the harbour's share and the open-water test.");
                Debug.Log($"Palm Coast harbour ({CoastKitName}): {boats} moored boats, {bollards} bollards, {crates} crates, {buoys} buoys.", parent);
            }

            // A lifeguard tower every LifeguardStep along the beaches, on alternate sides, facing the water (its cabin's
            // open front is the kit's +Z): 26 .. 34 m past the road's edge, among the umbrellas (11 .. 17 m) and palms
            // (7 m) on the way to the water (the land ends at 52 m), so it reads from the road and not only from the sea.
            private const double LifeguardStep = 90d;

            private void Lifeguards(Transform parent)
            {
                int placed = 0, side = 1, seed = 900;
                float sand = FloorTop(Floor.Sand);
                for (double s = 30d; s < lap; s += LifeguardStep, side = -side, seed++)
                {
                    Scenery here = SceneryAt(s);
                    if (here != Scenery.Beach && here != Scenery.Umbrellas || !LandAt(s)) continue;
                    TrackFrame frame = line.FrameAt(s);
                    Vector3 across = Across(frame);
                    Vector3 position = frame.Position + across * side * (definition.HalfWidthAt(s) + 26f + Hash(seed * 7) * 8f);
                    // The frame's corner from its middle (the square's half diagonal, √2 ≈ 1.5 times its half width).
                    float radius = lifeguardFrame.bounds.extents.x * 1.5f;
                    if (!corridor.Available(position, radius)) continue;
                    // The legs a little into the sand.
                    position.y = sand + lifeguardFrame.bounds.extents.y - 0.15f;
                    Transform tower = Group("Lifeguard tower " + seed, parent);
                    tower.SetPositionAndRotation(position, Flat(across * side));
                    Piece("Frame", tower, Vector3.zero, wood, lifeguardFrame);
                    Piece("Cabin", tower, Vector3.zero, red, lifeguardCabin);
                    corridor.Reserve(position, radius);
                    placed++;
                }
                if (placed == 0) throw new InvalidOperationException("Palm Coast placed no lifeguard towers; check the beaches' shares.");
                Debug.Log($"Palm Coast lifeguard towers ({CoastKitName}): {placed}.", parent);
            }

            // The climb's sand (user 2026-12-01; agy 2026-11-30: bare sand and one row of palms): clumps of grass, bushes
            // and stones (K12) every ClimbStep on both sides out to ClimbSpread past the road's edge, and rocks (K4) at
            // the water line, partly in the sea. The offset and scale follow SUMMIT's roadside props (RoadsideProp); the
            // corridor (keep-out 1.5 m here) has the last word through Available.
            private const double ClimbStep = 6d;
            private const float ClimbSpread = 22f, ClimbEdge = 1.8f;
            // K12: a plant's or stone's base this far into the sand (the bushes' bottoms are open).
            private static readonly float[] ClimbSink = { 0.06f, 0.12f, 0.08f };

            private void Climb(Transform parent)
            {
                var placed = new int[4];
                int tried = 0, seed = 1100;
                float sand = FloorTop(Floor.Sand);
                for (double s = 0d; s < lap; s += ClimbStep)
                {
                    if (SceneryAt(s) != Scenery.Climb || !LandAt(s)) continue;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int clump = 1 + Mathf.Min(2, (int)(Hash(seed * 3) * 3f));
                        for (int k = 0; k < clump; k++, seed++)
                        {
                            tried++;
                            double at = s + (Hash(seed * 5) - 0.5f) * ClimbStep;
                            // Where it goes, not only s: near a run's end (the sea gap, the city) it would stand on the
                            // shore's slope or a lower floor at the sand's height (review 2026-12-01).
                            double wrapped = (at % lap + lap) % lap;
                            if (SceneryAt(wrapped) != Scenery.Climb || !LandAt(wrapped)) continue;
                            TrackFrame frame = line.FrameAt(at);
                            float pick = Hash(seed * 7);
                            int kind = pick < 0.45f ? 0 : pick < 0.80f ? 1 : 2;
                            Mesh[] choices = kind == 0 ? tufts : kind == 1 ? bushes : stones;
                            Mesh mesh = choices[Mathf.Min(choices.Length - 1, (int)(Hash(seed * 11) * choices.Length))];
                            float scale = 0.7f + Hash(seed * 13) * 0.6f;
                            Vector3 size = mesh.bounds.size * scale;
                            float radius = Mathf.Max(size.x, size.z) * 0.5f;
                            float offset = definition.HalfWidthAt(at) + ClimbEdge + radius * 1.45f + 0.2f + Hash(seed * 17) * ClimbSpread;
                            Vector3 position = frame.Position + Across(frame) * side * offset;
                            if (!corridor.Available(position, radius)) continue;
                            position.y = sand + size.y * 0.5f - ClimbSink[kind] * scale;
                            Transform prop = Group((kind == 0 ? "Grass tuft " : kind == 1 ? "Bush " : "Stone ") + seed, parent);
                            prop.SetPositionAndRotation(position, Quaternion.Euler(0f, Hash(seed * 19) * 360f, 0f));
                            prop.localScale = Vector3.one * scale;
                            Piece(kind == 0 ? "Tuft" : kind == 1 ? "Bush" : "Stone", prop, Vector3.zero, kind == 0 ? dryGrass : kind == 1 ? bushLeaf : beachStone, mesh);
                            corridor.Reserve(position, radius);
                            placed[kind]++;
                        }
                    }
                    // A rock at the water line on each side every other step (Beach: the line about 7.1 m out).
                    if ((int)(s / ClimbStep) % 2 != 0) continue;
                    TrackFrame here = line.FrameAt(s);
                    for (int side = -1; side <= 1; side += 2, seed++)
                    {
                        Mesh crag = crags[Mathf.Min(crags.Length - 1, (int)(Hash(seed * 23) * crags.Length))];
                        float scale = 0.6f + Hash(seed * 29) * 0.8f;
                        Vector3 position = here.Position + Across(here) * side * (definition.HalfWidthAt(s) + LandReach + 6.5f + Hash(seed * 31) * 2f);
                        float radius = Mathf.Max(crag.bounds.size.x, crag.bounds.size.z) * scale * 0.5f;
                        // Not under another run's land (Codex 2026-12-01: five were buried under the town's floor): past
                        // every disc but this edge's own, which it sits 6.5 .. 8.5 m beyond.
                        if (!OpenSea(position, 5.5f) || !corridor.Available(position, radius)) continue;
                        // About a third of its height in the water.
                        position.y = SeaTop + crag.bounds.extents.y * scale * 0.3f;
                        Transform stone = Group("Shore rock " + seed, parent);
                        stone.SetPositionAndRotation(position, Quaternion.Euler((Hash(seed * 37) - 0.5f) * 20f, Hash(seed * 41) * 360f, 0f));
                        stone.localScale = Vector3.one * scale;
                        Piece("Rock", stone, Vector3.zero, rock, crag);
                        corridor.Reserve(position, radius);
                        placed[3]++;
                    }
                }
                if (placed[0] + placed[1] + placed[2] == 0 || placed[3] == 0)
                    throw new InvalidOperationException($"Palm Coast's climb got {placed[0] + placed[1] + placed[2]} plants and stones and {placed[3]} shore rocks; check the climb's share and the corridor.");
                Debug.Log($"Palm Coast climb: {placed[0]} grass tufts, {placed[1]} bushes, {placed[2]} stones (RoadsideNatureKit), {placed[3]} shore rocks (RockKit) from {tried} plant tries.", parent);
            }

            // A few rock islets out on the water off each bridge (K4 crags at 5 .. 12 times), about two fifths sunk.
            private void Islets(Transform parent)
            {
                int placed = 0, seed = 1500;
                for (double s = 20d; s < lap; s += 40d)
                {
                    if (SceneryAt(s) != Scenery.Bridge || NearGap(s, 40d)) continue;
                    TrackFrame frame = line.FrameAt(s);
                    for (int side = -1; side <= 1; side += 2, seed++)
                    {
                        if (Hash(seed * 7) < 0.4f) continue;
                        Mesh crag = crags[Mathf.Min(crags.Length - 1, (int)(Hash(seed * 11) * crags.Length))];
                        float scale = 5f + Hash(seed * 13) * 7f;
                        float radius = Mathf.Max(crag.bounds.size.x, crag.bounds.size.z) * scale * 0.5f;
                        Vector3 position = frame.Position + Across(frame) * side * (definition.HalfWidthAt(s) + 90f + Hash(seed * 17) * 120f);
                        if (!OpenSea(position, radius + ShoreBand) || !corridor.Available(position, radius)) continue;
                        position.y = SeaTop + crag.bounds.extents.y * scale * 0.2f;
                        Transform islet = Group("Rock islet " + seed, parent);
                        islet.SetPositionAndRotation(position, Quaternion.Euler(0f, Hash(seed * 19) * 360f, 0f));
                        islet.localScale = Vector3.one * scale;
                        Piece("Rock", islet, Vector3.zero, rock, crag);
                        corridor.Reserve(position, radius);
                        placed++;
                    }
                }
                if (placed == 0) throw new InvalidOperationException("Palm Coast put no rock islets off its bridges; check the open-water test.");
                Debug.Log($"Palm Coast rock islets (RockKit): {placed}.", parent);
            }

            // A yellow and dark chevron board on the outside of every corner, as on the reference's sharp turns.
            private void CornerBoards(Transform parent)
            {
                double s = 0d;
                int index = 0;
                foreach (TrackDefinition.Segment segment in definition.Segments)
                {
                    double start = s;
                    s += segment.Length;
                    if (!segment.IsArc || Mathf.Abs(segment.Degrees) < 30f) continue;
                    double middle = start + segment.Length * 0.5d;
                    TrackFrame frame = line.FrameAt(middle);
                    // The outside of a right turn (positive degrees) is the left.
                    float outside = segment.Degrees > 0f ? -1f : 1f;
                    Vector3 position = frame.Position + frame.Right * outside * (definition.HalfWidthAt(middle) + 3.4f);
                    if (!corridor.Clear(position, 1.6f)) continue;
                    Transform board = Group("Corner chevrons " + index++, parent);
                    board.SetPositionAndRotation(position, Flat(-frame.Right * outside));
                    for (int side = -1; side <= 1; side += 2)
                        Box("Board leg", board, new Vector3(side * 1.4f, 0.4f, 0f), new Vector3(0.18f, 2.4f, 0.18f), dark);
                    Shape("Board", board, new Vector3(0f, 1.9f, 0f), new Vector3(3.6f, 1.326f, 0.142f), dark, chevronPanel);
                    // Seen from the road the board's +x runs back along the track on the left, forward on the right: the
                    // chevrons point the way the runner goes.
                    float point = segment.Degrees > 0f ? -1f : 1f;
                    // The kit arrow's tip is +x and is the same upside down: reverse it around the board's normal.
                    Quaternion turn = point > 0f ? Quaternion.identity : Quaternion.Euler(0f, 0f, 180f);
                    for (int c = -1; c <= 1; c++)
                        Shape("Chevron", board, new Vector3(c * 1f, 1.9f, ArrowOut), new Vector3(0.852f, 0.947f, 0.114f), yellow, chevronArrow).transform.localRotation = turn;
                    corridor.Reserve(position, 2f);
                }
            }

            private void Lettering(Transform parent, string words, float width, float z)
            {
                // Solid 3x5 glyphs, so lettering obeys depth and needs no font/texture dependencies (as Finger Lanes').
                var glyphs = new Dictionary<char, string>
                {
                    { 'P', "110101110100100" }, { 'A', "010101111101101" }, { 'L', "100100100100111" },
                    { 'M', "101111111101101" }, { 'C', "111100100100111" }, { 'O', "111101101101111" },
                    { 'S', "111100111001111" }, { 'T', "111010010010010" }, { ' ', "000000000000000" }
                };
                float step = width / words.Length;
                float cell = step / 4f;
                for (int i = 0; i < words.Length; i++)
                    for (int row = 0; row < 5; row++)
                        for (int col = 0; col < 3; col++)
                            if (glyphs[words[i]][row * 3 + col] == '1')
                                Box("Solid letter " + words[i], parent, new Vector3(-width * 0.5f + i * step + (col + 0.5f) * cell, 11.4f + (2 - row) * cell * 0.9f, z),
                                    new Vector3(cell * 0.9f, cell * 0.8f, 0.14f), violet);
            }
        }
    }
}
