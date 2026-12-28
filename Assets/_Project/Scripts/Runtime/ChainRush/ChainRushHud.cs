using System;
using System.Collections.Generic;
using ProtoHarness.ChainRush.Audio;
using ProtoHarness.ChainRush.Flow;
using ProtoHarness.ChainRush.Flow.Multi;
using ProtoHarness.ChainRush.Motion;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using ProtoHarness.ChainRush.Tutorial;
using ProtoHarness.ChainRush.Visuals;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ProtoHarness.ChainRush
{
    public sealed class ChainRushHud : MonoBehaviour
    {
        // The pause menu's entries (ESC during a run, user 2026-10-20). Restart only where a run can be restarted
        // (ManualStart), back to the lobby only in a race the lobby launched.
        public enum PauseChoice { Continue, Restart, Lobby }

        [SerializeField] private ChainRushGame game;
        [SerializeField] private RunnerMotor player;
        [SerializeField] private GrappleController grapple;
        [SerializeField] private Camera viewCamera;
        [Tooltip("Optional: only the race scene the lobby loads has one. Without it the HUD shows its own start panel.")]
        [SerializeField] private Flow.RaceAssembler assembler;
        [SerializeField] private Texture2D nightBackground;
        [Header("Minimap (docs/PROPOSAL_UI_MINIMAP.md)")]
        [Tooltip("Off only to compare frame times with and without the minimap.")]
        [SerializeField] private bool showMinimap = true;
        [Tooltip("Metres from the player to the map's rim.")]
        [SerializeField] private float minimapRadius = MinimapLook.DefaultRadius;
        [Tooltip("The map's diameter in HUD pixels (1600 x 900).")]
        [SerializeField] private float minimapDiameter = MinimapLook.DefaultDiameter;
        [Tooltip("HUD pixels between the map and the screen's edge.")]
        [SerializeField] private float minimapMargin = MinimapLook.DefaultMargin;
        [Tooltip("Seconds the map's turn lags the camera's; 0 turns with it.")]
        [SerializeField] private float minimapTurnLag = MinimapLook.DefaultTurnLag;
        private GUIStyle small;
        private GUIStyle body;
        private GUIStyle heading;
        private GUIStyle number;
        private GUIStyle button;
        private GUIStyle waiting;
        private GUIStyle poleKey;
        private GUIStyle goalLabel;
        private GUIStyle goalLabelShadow;
        private GUIStyle cue;
        private GUIStyle pauseItem;
        private Font font;
        private Font displayFont;
        private GUIStyle speedNumber;
        private GUIStyle raceWord;
        private GUIStyle accentWord;
        private GUIStyle totalTime;
        private GUIStyle compare;
        private GUIStyle compareDelta;
        private GUIStyle compareNew;
        private GUIStyle resultYou;
        private GUIStyle resultOut;
        private GUIStyle clearWord;
        private GUIStyle placeNumber;
        private RaceField botField;
        // A race stepped from outside this scene (BindRace): every racer's world in field order, null outside one.
        private IReadOnlyList<ChainRushGame> raceWorlds;
        private int raceYou;
        private Func<int, bool> raceShown;
        private Func<int> racePlace;
        private string botPlace = "";
        private string[] botRows;
        private int[] botPlaces;
        private int[] botTicks;
        private int[] botMetres;
        private int[] botRowOrder;
        private string[] botNames;
        private int cachedPlace = -1;
        private float catchupShare, catchupShown; // The player's catch-up pull on the latest tick, and how much of its mark shows.
        private int cachedSpeed = -1;
        private int cachedTenths = -1;
        private int cachedLap = -1;
        private string botSpeed = "", botTime = "", botLap = "";
        // The player's place as drawn, in a bot race or a bound one (BindRace); empty while it has none.
        public string BotPlaceText => botPlace;
        public int BotResultCount => botField != null && botField.HasResult ? botRows.Length : 0;
        public string BotResultRow(int row)
        {
            if (row < 0 || row >= BotResultCount) throw new ArgumentOutOfRangeException(nameof(row));
            return botRows[botRowOrder[row]];
        }
        // The connection a player from the lobby races over (MultiLaunch), null in every other race. Kept once seen: it is
        // over a moment before this scene is.
        private IRaceConnection connection;
        private bool asksToLeave;
        // Whether the question to leave the race is up. The race goes on under it.
        public bool AsksToLeave => asksToLeave && !IsOver;
        private bool IsOver => game.HasFinished || game.HasFailed;
        private int pauseCursor;
        private StateEdge respawn;
        // Notices the control moments for both the world effects and this HUD, so the two never disagree (review
        // 2026-10-29); it runs after GrappleController, and OnGUI after every LateUpdate, so the HUD draws this frame's.
        private ControlFeedback feedback;
        private static readonly string[] PauseLabels = { "계속", "재시작", "로비로" };
        // A cue rests at CueSize but is drawn from glyphs of CueDrawSize, so it stays sharp while it is larger (FeedbackLook.CueScale).
        private const int CueSize = 160;
        private const int CueDrawSize = 320;
        private const float CueBoxWidth = 800f;
        private const float CueBoxHeight = 440f;
        private const float CueShadow = 6f;
        private const string CueGlyphs = "321GO!";
        private const int PlaceDrawSize = 96;
        // Every glyph a place is written with (Ordinal).
        private const string PlaceGlyphs = "0123456789stndrh";
        // How long each number and "GO!" stay up.
        private const float CueSeconds = 1f;
        private static readonly Color Ink = NightUi.Panel;
        private static readonly Color Mint = NightUi.Accent;
        private static readonly Color Muted = NightUi.Muted;
        private static readonly Color Coral = new Color(1f, 0.36f, 0.3f);
        // The tutorial's goal, the same colour as its beacon in the world (TutorialDirector).
        private static readonly Color GoalColor = TutorialDirector.GoalColor;
        // Over the game while paused: dims it without hiding it.
        private static readonly Color Dim = new Color(0f, 0f, 0f, 0.72f);
        private static readonly Color Row = NightUi.Border;

        // The highlighted pause entry; back on Continue whenever the game is not paused.
        public PauseChoice PauseCursor => (PauseChoice)pauseCursor;

        // The title at the top left: the lobby's track name, or what the scene is when it was opened directly.
        public string Heading => FromLobby ? assembler.Setup.Title : game.IsCircuit ? "CIRCUIT" : "CHAIN RUSH";
        // The result screen's line under FINISH. A new best says it was kept only when it was (an editor test drive — Quick Start or the Circuit Maker — may keep none).
        public string FinishLine => FinishMessage(game.HasFinished && FromLobby && assembler.HasLastFinish);

        // The caption under the title outside bot races and the tutorial: a network race, a circuit's single race, or the test bench's
        // straight course, which has no circuit (user 2026-12-02: it read like a track's name).
        public string RaceCaption => IsMultiRace ? "MULTI RACE / CIRCUIT" : game.IsCircuit ? "SINGLE RACE / CIRCUIT" : "TEST BENCH";

        // The speed at the bottom right, in km/h.
        public string SpeedText => FeedbackLook.Kmh(player.HorizontalSpeed).ToString("0");

        // Public so the displayed spelling, including the teens, is covered without driving IMGUI.
        public static string Ordinal(int place)
        {
            if (place < 1) throw new ArgumentOutOfRangeException(nameof(place));
            int teen = place % 100;
            string suffix = teen >= 11 && teen <= 13 ? "th"
                : place % 10 == 1 ? "st" : place % 10 == 2 ? "nd" : place % 10 == 3 ? "rd" : "th";
            return place.ToString() + suffix;
        }

        private bool IsMultiRace => FromLobby && assembler.Setup.Mode == RaceMode.Multi;
        private bool IsBotRace => FromLobby && assembler.Setup.Mode == RaceMode.Bots;

        // Whether the player races others here: its place, the others on the map and the catch-up mark are drawn.
        private bool HasOpponents => IsBotRace || raceWorlds != null;

        // Shows a race that something outside this scene steps (a network race): `worlds` holds every racer's world in field
        // order, `you` is this HUD's own. `shown` says whether an opponent is on screen (a racer that has left or finished
        // is off the map too), `place` is the player's place, 0 while it has none. Both are asked every frame.
        public void BindRace(IReadOnlyList<ChainRushGame> worlds, int you, Func<int, bool> shown, Func<int> place)
        {
            if (worlds == null) throw new ArgumentNullException(nameof(worlds));
            if (you < 0 || you >= worlds.Count) throw new ArgumentOutOfRangeException(nameof(you), you, $"ChainRushHud: the race has {worlds.Count} racers.");
            if (worlds[you] != game) throw new ArgumentException($"ChainRushHud: racer {you}'s world is not this HUD's.", nameof(worlds));
            if (shown == null) throw new ArgumentNullException(nameof(shown));
            if (place == null) throw new ArgumentNullException(nameof(place));
            if (IsBotRace) throw new InvalidOperationException("ChainRushHud: a bot race shows its own field.");
            if (raceWorlds != null) throw new InvalidOperationException("ChainRushHud: it already shows a race; let that one go first (UnbindRace).");
            raceWorlds = worlds;
            raceYou = you;
            raceShown = shown;
            racePlace = place;
            cachedPlace = -1;
            catchupShare = catchupShown = 0f;
        }

        // Back to a HUD without opponents.
        public void UnbindRace()
        {
            raceWorlds = null;
            raceShown = null;
            racePlace = null;
            cachedPlace = -1;
            botPlace = "";
            catchupShare = catchupShown = 0f;
        }

        private void LateUpdate()
        {
            if (raceWorlds != null)
            {
                CachePlace(racePlace());
                ShowCatchup(player.AppliedCatchupShare);
                return;
            }
            if (!IsBotRace) return;
            RaceField field = assembler.Field;
            if (field != null && field != botField) BindBotField(field);
            CacheBotClock();
            // What the motor actually applied, not the standings' share: none coasting, backing up or held after a respawn,
            // none once a restart resets the runner (RunnerMotor.ResetAtSpawn) and none on a field that stopped the race.
            ShowCatchup(botField != null && !botField.IsStopped ? player.AppliedCatchupShare : 0f);
        }

        private void ShowCatchup(float share)
        {
            catchupShare = share;
            catchupShown = Mathf.MoveTowards(catchupShown, catchupShare > 0f ? 1f : 0f, FeedbackLook.CatchupFade * Time.unscaledDeltaTime);
        }

        private void BindBotField(RaceField field)
        {
            if (botField != null) botField.StandingsChanged -= CacheBotStandings;
            botField = field;
            int count = field.RacerCount;
            botRows = new string[count];
            botNames = new string[count];
            botPlaces = new int[count];
            botTicks = new int[count];
            botMetres = new int[count];
            botRowOrder = new int[count];
            for (int i = 0; i < count; i++)
            {
                botNames[i] = field.RunnerName(i);
                botPlaces[i] = botTicks[i] = botMetres[i] = -1;
            }
            cachedPlace = -1;
            catchupShare = catchupShown = 0f;
            field.StandingsChanged += CacheBotStandings;
            CacheBotStandings();
        }

        private void CacheBotClock()
        {
            int speed = Mathf.RoundToInt(FeedbackLook.Kmh(player.HorizontalSpeed));
            if (cachedSpeed != speed) { cachedSpeed = speed; botSpeed = speed.ToString(); }
            int tenths = Mathf.FloorToInt(game.Elapsed * 10f);
            if (cachedTenths != tenths) { cachedTenths = tenths; botTime = FormatTime(game.Elapsed); }
            int lap = game.Circuit.Laps.CurrentLap;
            if (cachedLap != lap) { cachedLap = lap; botLap = lap + " / " + game.Circuit.Laps.LapCount + " LAP"; }
        }

        private void CachePlace(int place)
        {
            if (cachedPlace == place) return;
            cachedPlace = place;
            botPlace = place > 0 ? Ordinal(place) : "";
        }

        private void CacheBotStandings()
        {
            CachePlace(botField.Place(0));
            // The rows are shown only on the result screen; building them every tick before then would be waste.
            if (!botField.HasResult) return;
            for (int i = 0; i < botRows.Length; i++)
            {
                int rank = botField.Place(i), ticks = botField.FinishTick(i);
                int metres = (int)Math.Floor(botField.Progress(i));
                if (botPlaces[i] != rank || botTicks[i] != ticks || (ticks == 0 && botMetres[i] != metres))
                {
                    botPlaces[i] = rank;
                    botTicks[i] = ticks;
                    botMetres[i] = metres;
                    botRows[i] = (rank > 0 ? Ordinal(rank) : "—") + "   " + botNames[i] + "   "
                        + (ticks > 0 ? FormatTime(Ticks.ToSeconds(ticks)) : "진행 중 " + metres.ToString("N0") + " m");
                }
                // Stable ordering of tied finishers: same displayed place, original runner order.
                int at = i;
                while (at > 0 && botPlaces[botRowOrder[at - 1]] > rank)
                {
                    botRowOrder[at] = botRowOrder[at - 1];
                    at--;
                }
                botRowOrder[at] = i;
            }
        }

        private const float PlaceShineSpeed = 4f;
        private static readonly Color Gold = new Color(1f, 0.8f, 0.26f);
        private static readonly Color Silver = new Color(0.78f, 0.82f, 0.88f);
        private static readonly Color Bronze = new Color(0.8f, 0.5f, 0.27f);

        // The place's colour in the bot race's corner: gold, silver, bronze, then white.
        public static Color PlaceTint(int place)
        {
            if (place < 1) throw new ArgumentOutOfRangeException(nameof(place));
            return place == 1 ? Gold : place == 2 ? Silver : place == 3 ? Bronze : Color.white;
        }

        // How far the place's colour pulses toward white at the top of its shine: 1st most, 3rd least, 4th on not at all.
        public static float PlaceShine(int place)
        {
            if (place < 1) throw new ArgumentOutOfRangeException(nameof(place));
            return place == 1 ? 0.55f : place == 2 ? 0.32f : place == 3 ? 0.16f : 0f;
        }

        private void Awake()
        {
            if (game == null || player == null || grapple == null || viewCamera == null)
            {
                Debug.LogError("ChainRushHud: game, player, grapple and camera are required.", this);
                enabled = false;
                return;
            }
            feedback = gameObject.AddComponent<ControlFeedback>();
            feedback.Initialize(game, player, grapple);
            if (settings == null) settings = GameSettings.Player;
            mapDisc = MinimapLook.BuildDisc(MapDiscSize);
            dotDisc = MinimapLook.BuildDisc(DotDiscSize);
            playerTriangle = MinimapLook.BuildPlayerTriangle(Ink, MinimapLook.PlayerColor);
            Shader dotShader = Shader.Find("Sprites/Default");
            if (dotShader == null)
            {
                Debug.LogError("ChainRushHud: Sprites/Default shader not found. The minimap is off.", this);
                showMinimap = false;
            }
            else
            {
                dotMaterial = new Material(dotShader)
                {
                    name = "Minimap Dot Material",
                    mainTexture = dotDisc,
                    hideFlags = HideFlags.DontSave,
                };
            }
            // A zero or negative radius would draw nothing or a mirrored map without a word (review 2026-12-04): the
            // minimap goes off, loudly, and the rest of the HUD runs.
            if (!MinimapValuesValid)
            {
                Debug.LogError("ChainRushHud: the minimap's radius and diameter must be positive, its margin and turn lag 0 or more. The minimap is off.", this);
                showMinimap = false;
            }
        }

        private bool MinimapValuesValid => minimapRadius > 0f && minimapDiameter > 0f && minimapMargin >= 0f && minimapTurnLag >= 0f;

        // Every Awake has run (the lobby's definition is in, RaceAssembler.Awake): the track's dots are ready before the
        // map first shows, so its first repaint allocates nothing (Codex review 2026-12-04).
        private void Start()
        {
            if (showMinimap && game.IsCircuit && !game.Circuit.IsArena) BuildTrackDots(game.Circuit);
        }

        private void OnValidate()
        {
            if (!MinimapValuesValid)
                Debug.LogError("ChainRushHud: the minimap's radius and diameter must be positive, its margin and turn lag 0 or more.", this);
        }

        // ---- minimap (docs/PROPOSAL_UI_MINIMAP.md) ----------------------------------------------------------------

        // Which side the minimap sits on comes from here (the player's settings; a test gives its own).
        public GameSettings Settings
        {
            get => settings;
            set => settings = value ?? throw new ArgumentNullException(nameof(value));
        }

        // M9: from the countdown to the end of the run, on a circuit that is not the tutorial's arena.
        public bool ShowsMinimap => showMinimap && game.IsCircuit && !game.Circuit.IsArena && (game.IsCountingDown || game.IsRunning);

        // What the last repainted frame drew, for tests: whether the map was up, and how many track dots, opponents and
        // ghosts were inside it.
        public bool MinimapShown { get; private set; }
        public int MinimapTrackDots { get; private set; }
        public int MinimapOpponents { get; private set; }
        public int MinimapGhosts { get; private set; }
        // Where on the HUD (1600 x 900 units) the map was last drawn.
        public Rect MinimapFrame { get; private set; }
        // The map's turn as last drawn, degrees (0 = +z up).
        public float MinimapYaw => mapYaw;

        // Tab: moves the minimap to the other side. Only while it is up, so it never moves unseen.
        public void ToggleMinimapSide()
        {
            if (!ShowsMinimap) throw new InvalidOperationException("ChainRushHud: the minimap is not shown.");
            settings.SetMinimapLeft(!settings.MinimapLeft);
            minimapSideUnsaved = true;
        }

        private void SaveMinimapSide()
        {
            if (!minimapSideUnsaved || settings == null) return;
            settings.Save();
            minimapSideUnsaved = false;
        }

        // The minimap's parts as profiler markers (GUI category), so a bench can split its cost
        // (docs/DECISIONS.md 2026-12-06 "미니맵 IMGUI 드로우 최적화", PALM 잔여 비용). One sample of each per repaint.
        public const string MarkerBackdrop = "ChainRushHud.Minimap.Backdrop";
        public const string MarkerTrackDots = "ChainRushHud.Minimap.TrackDots";
        public const string MarkerRacerDots = "ChainRushHud.Minimap.RacerDots";
        public const string MarkerPlayer = "ChainRushHud.Minimap.Player";
        private static readonly ProfilerMarker BackdropMarker = new ProfilerMarker(ProfilerCategory.Gui, MarkerBackdrop);
        private static readonly ProfilerMarker TrackDotsMarker = new ProfilerMarker(ProfilerCategory.Gui, MarkerTrackDots);
        private static readonly ProfilerMarker RacerDotsMarker = new ProfilerMarker(ProfilerCategory.Gui, MarkerRacerDots);
        private static readonly ProfilerMarker PlayerMarker = new ProfilerMarker(ProfilerCategory.Gui, MarkerPlayer);

        private const int MapDiscSize = 256;
        private const int DotDiscSize = 16;
        private GameSettings settings;
        private Texture2D mapDisc;
        private Texture2D dotDisc;
        private Material dotMaterial;
        private bool dotPassErrorLogged;
        private Texture2D playerTriangle;
        private bool minimapSideUnsaved;
        // The track's dots (MinimapLook.AddLine) for the centerline and scale they were sampled at.
        private Vector2[] trackDots;
        private Vector2[] gapDots;
        private Centerline trackDotsFor;
        private float trackDotsPerMetre;
        // The game's state at the last repaint: a new countdown or the tick going back is a new run, whose camera has cut
        // to the start, even with no repaint in between to see the map go down (Codex review 2026-12-04).
        private bool mapWasCounting;
        private int mapLastTick;
        private float mapYaw;
        private float mapYawVelocity;
        private int mapYawFrame = -1;
        // Cleared whenever a repaint finds the map down, and on a respawn's cut: the next time it is up, it starts at the
        // camera's yaw instead of turning to it from where it last was.
        private bool mapFollowing;

        private float MapPerMetre => minimapDiameter * 0.5f / minimapRadius;

        private void BuildTrackDots(CircuitRace circuit)
        {
            Centerline track = circuit.Track;
            TrackDefinition definition = circuit.Definition;
            float perMetre = MapPerMetre;
            float edgeClear = MinimapLook.TrackDot * 0.5f / perMetre;
            var road = new List<Vector2>();
            var gaps = new List<Vector2>();
            MinimapLook.AddLine(track, 0d, track.EndS, definition.Gaps(), edgeClear, road, gaps);
            IReadOnlyList<TrackDefinition.Shortcut> shortcuts = definition.Shortcuts;
            for (int i = 0; i < shortcuts.Count; i++)
            {
                Centerline line = TrackDefinition.ShortcutLine(track, shortcuts[i]);
                MinimapLook.AddLine(line, 0d, line.EndS, null, 0f, road, gaps);
            }
            // A widening bay is the main road's own width; only a straight deck (SKYWAY's highway) has a line of its own.
            IReadOnlyList<TrackDefinition.Bay> bays = definition.Bays;
            for (int i = 0; i < bays.Count; i++)
            {
                if (!bays[i].StraightDeck) continue;
                Centerline line = bays[i].DeckLine(track);
                MinimapLook.AddLine(line, 0d, line.EndS, null, 0f, road, gaps);
            }
            trackDots = road.ToArray();
            gapDots = gaps.ToArray();
            trackDotsFor = track;
            trackDotsPerMetre = perMetre;
        }

        // Once a frame, on its first repaint, which comes after every LateUpdate (the camera's turn and snaps included).
        private void UpdateMapYaw()
        {
            if (mapYawFrame == Time.frameCount) return;
            mapYawFrame = Time.frameCount;
            float cameraYaw = MinimapLook.Yaw(viewCamera.transform.forward);
            if (!mapFollowing)
            {
                mapYaw = cameraYaw;
                mapYawVelocity = 0f;
                mapFollowing = true;
                return;
            }
            mapYaw = MinimapLook.FollowYaw(mapYaw, cameraYaw, ref mapYawVelocity, minimapTurnLag, Time.deltaTime);
        }

        // M4 (user 2026-12-04): a faint dark disc, the track in white dots, the ghost grey, each opponent its own colour and
        // the player a white triangle at the centre pointing where the camera looks; every mark outlined in ink.
        // M5 (b): all track/gap dots render in one GL.QUADS batch with dotDisc on Sprites/Default (1 draw call, 0 uploads).
        private void DrawMinimap(float width, float height)
        {
            if (Event.current.type != EventType.Repaint || dotMaterial == null) return;
            CircuitRace circuit = game.Circuit;
            float perMetre = MapPerMetre;
            // Built in Start; again only if the track or the scale changed since (an inspector edit in play mode).
            if (trackDotsFor != circuit.Track || trackDotsPerMetre != perMetre) BuildTrackDots(circuit);
            UpdateMapYaw();
            Rect frame = MinimapLook.Frame(settings.MinimapLeft, width, height, minimapDiameter, minimapMargin);
            MinimapFrame = frame;
            Vector2 centre = frame.center;
            float half = minimapDiameter * 0.5f;

            Color previous = GUI.color;
            using (BackdropMarker.Auto())
            {
                GUI.color = MinimapLook.Backdrop;
                GUI.DrawTexture(frame, mapDisc);
            }

            Vector3 at = player.transform.position;
            var me = new Vector2(at.x, at.z);
            using (TrackDotsMarker.Auto())
                MinimapTrackDots = DrawTrackDotsGl(width, height, centre, half, me, perMetre);

            using (RacerDotsMarker.Auto())
            {
                float racerReach = half - MinimapLook.RacerDot * 0.5f - MinimapLook.MarkEdge;
                GhostRunner ghost = assembler != null ? assembler.Ghost : null;
                if (ghost != null && ghost.Visible
                    && DrawRacerDot(centre, MinimapLook.ToMap(ghost.Position, at, mapYaw, perMetre), racerReach, MinimapLook.GhostColor))
                    MinimapGhosts = 1;
                if (botField != null)
                {
                    IReadOnlyList<RaceWorld> opponents = botField.Opponents;
                    int shown = 0;
                    for (int i = 0; i < opponents.Count; i++)
                    {
                        Vector2 onMap = MinimapLook.ToMap(opponents[i].Player.transform.position, at, mapYaw, perMetre);
                        if (DrawRacerDot(centre, onMap, racerReach, MinimapLook.OpponentColor(i))) shown++;
                    }
                    MinimapOpponents = shown;
                }
                else if (raceWorlds != null)
                {
                    int shown = 0;
                    for (int i = 0; i < raceWorlds.Count; i++)
                    {
                        if (i == raceYou || !raceShown(i)) continue;
                        Vector2 onMap = MinimapLook.ToMap(raceWorlds[i].Player.transform.position, at, mapYaw, perMetre);
                        // Coloured by opponent, in field order without the player.
                        if (DrawRacerDot(centre, onMap, racerReach, MinimapLook.OpponentColor(i < raceYou ? i : i - 1))) shown++;
                    }
                    MinimapOpponents = shown;
                }
            }
            using (PlayerMarker.Auto())
            {
                GUI.color = Color.white;
                DrawPlayerTriangle(centre);
            }
            GUI.color = previous;
            MinimapShown = true;
        }

        private int DrawTrackDotsGl(float width, float height, Vector2 centre, float half, Vector2 me, float perMetre)
        {
            float radians = mapYaw * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);
            float halfDot = MinimapLook.TrackDot * 0.5f;
            float trackWorldReach = (half - halfDot) / perMetre;
            float halfGap = MinimapLook.GapDot * 0.5f;
            float gapWorldReach = (half - halfGap) / perMetre;
            int drawn = 0;

            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, width, height, 0f);
            if (!dotMaterial.SetPass(0))
            {
                GL.PopMatrix();
                if (!dotPassErrorLogged)
                {
                    dotPassErrorLogged = true;
                    Debug.LogError("ChainRushHud: dotMaterial.SetPass(0) failed; skipping minimap track batch.", this);
                }
                return 0;
            }
            GL.Begin(GL.QUADS);
            GL.Color(MinimapLook.TrackColor);

            if (trackWorldReach > 0f)
            {
                float reachSq = trackWorldReach * trackWorldReach;
                for (int i = 0; i < trackDots.Length; i++)
                {
                    if (!MinimapLook.TryToMap(trackDots[i], me, sin, cos, perMetre, trackWorldReach, reachSq, out Vector2 onMap)) continue;
                    EmitQuad(centre.x + onMap.x, centre.y + onMap.y, halfDot);
                    drawn++;
                }
            }
            if (gapWorldReach > 0f)
            {
                float reachSq = gapWorldReach * gapWorldReach;
                for (int i = 0; i < gapDots.Length; i++)
                {
                    if (!MinimapLook.TryToMap(gapDots[i], me, sin, cos, perMetre, gapWorldReach, reachSq, out Vector2 onMap)) continue;
                    EmitQuad(centre.x + onMap.x, centre.y + onMap.y, halfGap);
                    drawn++;
                }
            }

            GL.End();
            GL.PopMatrix();
            return drawn;
        }

        private static void EmitQuad(float x, float y, float halfSize)
        {
            GL.TexCoord2(0f, 0f); GL.Vertex3(x - halfSize, y - halfSize, 0f);
            GL.TexCoord2(1f, 0f); GL.Vertex3(x + halfSize, y - halfSize, 0f);
            GL.TexCoord2(1f, 1f); GL.Vertex3(x + halfSize, y + halfSize, 0f);
            GL.TexCoord2(0f, 1f); GL.Vertex3(x - halfSize, y + halfSize, 0f);
        }

        // A racer's round mark over a slightly larger one in ink; false (nothing drawn) outside reach of the centre.
        private bool DrawRacerDot(Vector2 centre, Vector2 onMap, float reach, Color color)
        {
            if (!MinimapLook.IsWithin(onMap, reach)) return false;
            float size = MinimapLook.RacerDot, outer = size + MinimapLook.MarkEdge * 2f;
            Vector2 at = centre + onMap;
            GUI.color = Ink;
            GUI.DrawTexture(new Rect(at.x - outer * 0.5f, at.y - outer * 0.5f, outer, outer), dotDisc);
            GUI.color = color;
            GUI.DrawTexture(new Rect(at.x - size * 0.5f, at.y - size * 0.5f, size, size), dotDisc);
            return true;
        }

        // The player's triangle, pre-baked in Awake so it draws in 1 call instead of 19 stacked rows.
        private void DrawPlayerTriangle(Vector2 centre)
        {
            const float Size = MinimapLook.PlayerTriangleHudSize;
            GUI.DrawTexture(new Rect(centre.x - Size * 0.5f, centre.y - Size * 0.5f, Size, Size), playerTriangle);
        }

        // How dark the respawn fade has the screen right now (RespawnLook): 1 the moment a fallen runner is put back.
        public float RespawnFade => RespawnLook.FadeAlpha(respawn.Since(Time.time));

        // These envelopes belong to rendered frames, not ticks, and never feed back into the simulation.
        // The mint edges: a burst as a booster fires, held while it lasts, gone shortly after (FeedbackLook.BoostEdge).
        public float BoostFlash => game.IsRunning
            ? FeedbackLook.BoostEdge(feedback.SinceBoost(Time.time), feedback.Boosting, feedback.SinceBoostEnd(Time.time)) : 0f;
        public float HookFlash => game.IsRunning ? Mathf.Max(
            FeedbackLook.Fade(feedback.SinceHook(Time.time), FeedbackLook.HookRingTime),
            FeedbackLook.Fade(feedback.SinceSwing(Time.time), FeedbackLook.HookRingTime)) : 0f;
        // 1 at a boost pad, then as strong as the pad's speed still is above running speed, 0 once it is gone.
        public float PadWind => game.IsRunning ? Mathf.Max(FeedbackLook.Fade(feedback.SincePad(Time.time), FeedbackLook.PadBurstTime),
            FeedbackLook.PadShare(game.Racer.BoostZoneCarrySpeed, player.RunSpeed, player.BoostZoneSpeed)) : 0f;
        // How open the air parting for a draft is, 0 without one and 1 under its boost.
        public float DraftWind => game.IsRunning ? feedback.DraftWind : 0f;
        private bool PoleAllowed => Tutorial == null || Tutorial.CurrentStage.UsesThePole;
        // Whether the HUD marks a pole to hook: one is in reach, unless a tutorial stage before the pole is taught.
        public bool OffersPole => grapple.HasPoleCandidate && PoleAllowed;
        // 1 the moment a grapple misses, 0 once the shake is over.
        public float MissShake => game.IsRunning ? FeedbackLook.Fade(feedback.SinceMiss(Time.time), FeedbackLook.MissShakeTime) : 0f;

        private void Update()
        {
            // The camera cuts behind a runner put back after a fall (FollowCamera); the map turns with it at once.
            if (respawn.Update(player.IsRespawning, Time.time)) mapFollowing = false;
            feedback.AllowPoleReady = PoleAllowed;
            if (ShowsMinimap)
            {
                var tab = Keyboard.current;
                if (tab != null && tab.tabKey.wasPressedThisFrame) ToggleMinimapSide();
            }
            else SaveMinimapSide();
            if (connection == null && IsMultiRace) connection = MultiLaunch.Current;
            if (connection != null)
            {
                ReadLeavingKeys();
                return;
            }
            if (Tutorial != null && Tutorial.IsBriefing)
            {
                var keys = Keyboard.current;
                if (keys == null) return;
                if (keys.escapeKey.wasPressedThisFrame) LeaveTutorial();
                else if (keys.leftArrowKey.wasPressedThisFrame) Tutorial.PreviousPage();
                else if (keys.rightArrowKey.wasPressedThisFrame) Tutorial.NextPage();
                else if (keys.enterKey.wasPressedThisFrame)
                {
                    if (Tutorial.PageIndex + 1 < Tutorial.PageCount) Tutorial.NextPage();
                    else Tutorial.CloseBriefing();
                }
                return;
            }
            if (Tutorial != null && Tutorial.IsComplete)
            {
                // ESC is RaceAssembler's, as after a race.
                var keys = Keyboard.current;
                if (keys != null && keys.enterKey.wasPressedThisFrame) LeaveTutorial();
                return;
            }
            if (!game.IsPaused)
            {
                pauseCursor = (int)PauseChoice.Continue;
                return;
            }
            // ESC (continue) is the game's own key; the game ignores Enter while paused.
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.upArrowKey.wasPressedThisFrame) MovePause(-1);
            else if (keyboard.downArrowKey.wasPressedThisFrame) MovePause(1);
            else if (keyboard.enterKey.wasPressedThisFrame) ChoosePause(PauseCursor);
        }

        // A race over a connection cannot pause. ESC asks whether to leave while the race goes on, and leaves at once when
        // this racer's run is over; then Enter joins the server for another race.
        private void ReadLeavingKeys()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (IsOver) LeaveRace();
                else ToggleLeaveQuestion();
            }
            else if (keys.enterKey.wasPressedThisFrame)
            {
                if (AsksToLeave) LeaveRace();
                else if (OffersRaceAgain) RaceAgain();
            }
        }

        // Whether the results of a race over a connection can be left for another race on the same server.
        public bool OffersRaceAgain => connection != null && IsOver && connection.CanRaceAgain;
        // What the button for it says: also why it is locked.
        public string RaceAgainText
        {
            get
            {
                if (OffersRaceAgain) return "한 판 더   ENTER";
                IReadOnlyList<RaceResultLine> lines = connection?.Results;
                for (int i = 0; lines != null && i < lines.Count; i++)
                    if (lines[i].IsRacing && !lines[i].IsYou) return "다른 참가자가 달리는 중";
                return "잠시만 기다리세요";
            }
        }

        // Goes back to the lobby, which joins the same server again (IRaceConnection.RaceAgain).
        public void RaceAgain()
        {
            if (!OffersRaceAgain) throw new InvalidOperationException("ChainRushHud: there is no other race to join yet.");
            UiSound.Play(UiSound.Cue.Confirm);
            connection.RaceAgain();
        }

        // Puts the question to leave the race up, or takes it down.
        public void ToggleLeaveQuestion()
        {
            if (connection == null) throw new InvalidOperationException("ChainRushHud: only a race over a connection asks this; others have the pause menu.");
            asksToLeave = !asksToLeave;
            UiSound.Play(asksToLeave ? UiSound.Cue.Move : UiSound.Cue.Confirm);
        }

        // Gives up the race over a connection. The connection brings the lobby back; this scene's assembler must not, or the
        // client would stay behind (LobbyRaceConnection).
        public void LeaveRace()
        {
            if (connection == null) throw new InvalidOperationException("ChainRushHud: there is no connection to leave.");
            UiSound.Play(UiSound.Cue.Back);
            connection.Leave();
        }

        // Whether this race's pause menu has that entry.
        public bool Offers(PauseChoice choice) =>
            choice == PauseChoice.Continue || (choice == PauseChoice.Restart && game.ManualStart) || (choice == PauseChoice.Lobby && FromLobby);

        // Moves the pause highlight, wrapping and skipping entries this race does not offer (Continue always is).
        public void MovePause(int delta)
        {
            if (!game.IsPaused) throw new InvalidOperationException("ChainRushHud: the pause menu is not open.");
            int count = PauseLabels.Length;
            int was = pauseCursor;
            do pauseCursor = ((pauseCursor + delta) % count + count) % count;
            while (!Offers((PauseChoice)pauseCursor));
            if (pauseCursor != was) UiSound.Play(UiSound.Cue.Move);
        }

        // Does what a pause entry says: go on, count in a new run from the start line, or leave for the lobby.
        public void ChoosePause(PauseChoice choice)
        {
            if (!game.IsPaused) throw new InvalidOperationException("ChainRushHud: the pause menu is not open.");
            if (!Offers(choice)) throw new InvalidOperationException($"ChainRushHud: this race's pause menu has no {choice}.");
            UiSound.Play(choice == PauseChoice.Lobby ? UiSound.Cue.Back : UiSound.Cue.Confirm);
            switch (choice)
            {
                case PauseChoice.Continue: game.TogglePause(); break;
                case PauseChoice.Restart:
                    if (Tutorial != null) Tutorial.RestartStage();
                    else game.StartCountdown();
                    break;
                case PauseChoice.Lobby: assembler.ReturnToLobby(); break;
            }
        }

        private GUIStyle Style(int size, Color color, FontStyle weight = FontStyle.Normal) => NightUi.Style(font, size, color, weight);

        private void InitializeStyles()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Arial" }, 24);
            displayFont = NightUi.DisplayFont();
            if (font == null || displayFont == null)
            {
                Debug.LogError("ChainRushHud: could not create the HUD font.", this);
                enabled = false;
                return;
            }
            small = Style(15, Muted);
            body = Style(21, Color.white);
            heading = NightUi.Style(displayFont, 36, Color.white, FontStyle.BoldAndItalic);
            number = NightUi.Style(displayFont, 44, Color.white, FontStyle.BoldAndItalic);
            speedNumber = NightUi.Style(displayFont, 94, Color.white, FontStyle.BoldAndItalic);
            speedNumber.alignment = TextAnchor.MiddleRight;
            placeNumber = NightUi.Style(displayFont, PlaceDrawSize, Color.white, FontStyle.BoldAndItalic);
            placeNumber.alignment = TextAnchor.MiddleLeft;
            raceWord = NightUi.Style(displayFont, 112, Color.white, FontStyle.BoldAndItalic);
            accentWord = NightUi.Style(displayFont, 112, Mint, FontStyle.BoldAndItalic);
            totalTime = NightUi.Style(displayFont, 84, Color.white, FontStyle.BoldAndItalic);
            compare = Style(18, Color.white);
            compareDelta = Style(18, Color.white, FontStyle.Bold);
            compareDelta.alignment = TextAnchor.UpperRight;
            compareNew = Style(18, Mint, FontStyle.Bold);
            compareNew.alignment = TextAnchor.UpperRight;
            resultYou = Style(21, Mint, FontStyle.Bold);
            resultOut = Style(21, Coral);
            clearWord = NightUi.Style(displayFont, 72, Mint, FontStyle.BoldAndItalic);
            clearWord.alignment = TextAnchor.MiddleCenter;
            button = Style(22, Ink, FontStyle.Bold);
            button.alignment = TextAnchor.MiddleCenter;
            waiting = Style(22, Color.white, FontStyle.Bold);
            waiting.alignment = TextAnchor.MiddleCenter;
            poleKey = NightUi.Style(displayFont, 17, Ink, FontStyle.Bold);
            poleKey.alignment = TextAnchor.MiddleCenter;
            goalLabel = NightUi.Style(displayFont, 15, GoalColor, FontStyle.Bold);
            goalLabel.alignment = TextAnchor.MiddleCenter;
            goalLabelShadow = NightUi.Style(displayFont, 15, Ink, FontStyle.Bold);
            goalLabelShadow.alignment = TextAnchor.MiddleCenter;
            pauseItem = Style(22, Color.white, FontStyle.Bold);
            pauseItem.alignment = TextAnchor.MiddleCenter;
            cue = NightUi.Style(displayFont, CueDrawSize, Mint, FontStyle.BoldAndItalic);
            cue.alignment = TextAnchor.MiddleCenter;
            cue.wordWrap = false;
            cue.clipping = TextClipping.Overflow;
            // The first draw of new glyphs can stall a frame (DECISIONS P3 C1c-2b), and "GO!" is drawn on a run's first frame.
            displayFont.RequestCharactersInTexture(CueGlyphs, CueDrawSize, FontStyle.BoldAndItalic);
            // The same for the place, first drawn while a race runs.
            displayFont.RequestCharactersInTexture(PlaceGlyphs, PlaceDrawSize, FontStyle.BoldAndItalic);
        }

        private void OnGUI()
        {
            if (small == null) InitializeStyles();
            if (!enabled) return;
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 1600f, Screen.height / 900f);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            if (Event.current.type == EventType.Repaint)
            {
                MinimapShown = false;
                MinimapTrackDots = MinimapOpponents = MinimapGhosts = 0;
                bool counting = game.IsCountingDown;
                if (!ShowsMinimap || (counting && !mapWasCounting) || game.Tick < mapLastTick) mapFollowing = false;
                mapWasCounting = counting;
                mapLastTick = game.Tick;
            }
            DrawHeader(width);
            DrawControls(width, height);
            // A race from the lobby skips the start panel: it counts in once its environment has loaded.
            if (Tutorial != null && Tutorial.IsBriefing) DrawBriefing(Tutorial, width, height);
            else if (game.IsReady && FromLobby) DrawLoading(width, height);
            else if (game.IsReady) DrawReady(width, height);
            else if (game.IsCountingDown)
            {
                // M9: the map is up from the countdown, so the course ahead shows before the start.
                if (ShowsMinimap) DrawMinimap(width, height);
                DrawCue(width, height, game.CountdownNumber.ToString(), game.CountdownNumberAge);
            }
            else if (game.IsPaused)
            {
                // A lost race stands still for the moment until the lobby is back; there is nothing to choose.
                if (connection == null) DrawPause(width, height);
            }
            else if (Tutorial != null && Tutorial.IsComplete) DrawTutorialComplete(width, height);
            else if (game.HasFailed || game.HasFinished) DrawResult(width, height);
            else
            {
                DrawPlay(width, height, scale);
                if (Tutorial == null && game.Elapsed < CueSeconds) DrawCue(width, height, "GO!", game.Elapsed);
                // Over everything, the screen coming up from black after a fall hides the camera's cut.
                float fade = RespawnFade;
                if (fade > 0f) NightUi.Block(new Rect(0, 0, width, height), new Color(0f, 0f, 0f, fade));
            }
            if (AsksToLeave) DrawLeaveQuestion(width, height);
            GUI.matrix = previous;
        }

        private bool FromLobby => assembler != null && assembler.IsLaunched;

        // The tutorial's stages in a tutorial; null in a race.
        private TutorialDirector Tutorial => assembler != null ? assembler.Tutorial : null;

        private void DrawLoading(float width, float height)
        {
            Rect panel = new Rect(width / 2f - 210, height / 2f - 40, 420, 80);
            NightUi.Block(panel, Ink);
            GUI.Label(panel, connection != null && connection.IsAssembled ? "다른 참가자를 기다리는 중" : "트랙을 불러오는 중", waiting);
        }

        // Above the runner and with nothing dimmed: the player drives on while it is up.
        private void DrawLeaveQuestion(float width, float height)
        {
            var panel = new Rect(width / 2f - 260, height * .14f, 520, 170);
            NightUi.Block(panel, Ink);
            NightUi.Block(new Rect(panel.x, panel.y, panel.width, 5), Mint);
            GUI.Label(new Rect(panel.x, panel.y + 22, panel.width, 44), "레이스에서 나갈까요?", waiting);
            bool leave = NightUi.CardButton(new Rect(panel.x + 30, panel.y + 82, 222, 62), "ENTER   나가기", button, NightUi.CardLook.Action);
            bool stay = NightUi.CardButton(new Rect(panel.x + 268, panel.y + 82, 222, 62), "ESC   계속", pauseItem);
            if (leave) LeaveRace();
            else if (stay) ToggleLeaveQuestion();
        }

        // The countdown's 3, 2, 1 and the "GO!" after it, large in the middle of the screen, since seconds after it appeared.
        private void DrawCue(float width, float height, string text, float since)
        {
            Vector3 center = new Vector3(width / 2f, height / 2f - 20f, 0f);
            float size = FeedbackLook.CueScale(since, CueSeconds) * CueSize / CueDrawSize;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.TRS(center, Quaternion.identity, new Vector3(size, size, 1f)) * Matrix4x4.Translate(-center);
            NightUi.ShadowLabel(new Rect(center.x - CueBoxWidth / 2f, center.y - CueBoxHeight / 2f, CueBoxWidth, CueBoxHeight), text, cue, CueShadow);
            GUI.matrix = previous;
        }

        // The race HUD's small captions sit over bright scenery too (agy 2026-12-01: SINGLE RACE, KM / H hard to read), so
        // they get a shadow like the numbers beside them, smaller as they are.
        private const float SmallShadow = 2f;

        private void DrawHeader(float width)
        {
            NightUi.ShadowLabel(new Rect(64, 38, 410, 54), Heading, heading);
            if (IsBotRace)
            {
                NightUi.ShadowLabel(new Rect(66, 97, 350, 28), "BOT RACE / CIRCUIT", small, SmallShadow);
                NightUi.ShadowLabel(new Rect(width - 330, 31, 266, 72), botLap, number);
                NightUi.ShadowLabel(new Rect(width - 330, 118, 100, 26), "TIME", small, SmallShadow);
                NightUi.ShadowLabel(new Rect(width - 226, 100, 190, 58), botTime, heading);
                return;
            }
            // A mission map: no health, laps or clock to show.
            if (Tutorial != null)
            {
                NightUi.ShadowLabel(new Rect(66, 97, 350, 28), "STAGE " + (Tutorial.StageIndex + 1) + " / " + Tutorial.StageCount, small, SmallShadow);
                return;
            }
            NightUi.ShadowLabel(new Rect(66, 97, 350, 28), RaceCaption, small, SmallShadow);
            if (game.IsCircuit && game.Circuit.Laps != null)
                NightUi.ShadowLabel(new Rect(width - 330, 31, 266, 72), game.Circuit.Laps.CurrentLap + " / " + game.Circuit.Laps.LapCount + " LAP", number);
            NightUi.ShadowLabel(new Rect(width - 330, 118, 100, 26), "TIME", small, SmallShadow);
            NightUi.ShadowLabel(new Rect(width - 226, 100, 190, 58), FormatTime(game.Elapsed), heading);
        }

        private const string MultiControls = "↑ 가속   ↓ 후진   ← / → 조향     ALT 점프 · 그래플     SHIFT 스윙     CTRL 부스터     ESC 나가기     M 음소거";

        private void DrawControls(float width, float height)
        {
            NightUi.Block(new Rect(0, height - 72, width, 72), new Color(.025f, .04f, .065f, .85f));
            GUI.Label(new Rect(64, height - 48, width - 128, 30), connection != null ? MultiControls : game.HasPresentation
                ? "↑ 가속   ↓ 후진   ← / → 조향     ALT 점프 · 그래플     SHIFT 스윙     CTRL 부스터     ESC 일시정지     M 음소거"
                : "↑ 가속   ↓ 후진   ← / → 조향     ALT 점프 · 그래플     SHIFT 스윙     CTRL 부스터     ESC 일시정지", small);
        }

        private void DrawReady(float width, float height)
        {
            NightUi.Block(new Rect(32, 178, 750, height - 298), Ink);
            NightUi.Block(new Rect(70, 470, 65, 4), Mint);
            GUI.Label(new Rect(70, 551, 655, 35), game.IsCircuit ? "서킷을 " + game.Circuit.LapCount + "랩 달려 가장 빠른 기록을 세우세요." : "코스를 달려 결승선에 도달하세요.", body);
            GUI.Label(new Rect(70, 590, 655, 30), "노란 선에서 ALT 점프 → 공중에서 다시 ALT 누르고 유지", body);
            Rect start = new Rect(70, height - 240, 370, 68);
            if (game.ManualStart)
            {
                if (NightUi.CardButton(start, "ENTER   /   START RUN  →", button, NightUi.CardLook.Action))
                {
                    UiSound.Play(UiSound.Cue.Confirm);
                    game.StartCountdown();
                }
            }
            else
            {
                NightUi.Block(start, new Color(0.2f, 0.3f, 0.33f));
                GUI.Label(start, "출발 신호를 기다리는 중", waiting);
            }
            GUI.Label(new Rect(470, height - 218, 240, 24), game.IsCircuit ? game.Circuit.LapCount + "랩  ·  타임어택" : "타임어택", small);
        }

        private void DrawPlay(float width, float height, float scale)
        {
            // Under the rest, so the place, the gauge and the speed stay readable.
            DrawDraftWind(width, height);
            if (HasOpponents && cachedPlace > 0)
            {
                // Bottom left (user 2026-11-13): gold, silver and bronze shine, each less than the one above; 4th on is plain white.
                float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * PlaceShineSpeed);
                placeNumber.normal.textColor = Color.Lerp(PlaceTint(cachedPlace), Color.white, PlaceShine(cachedPlace) * wave);
                NightUi.ShadowLabel(new Rect(64, height - 236, 320, 120), botPlace, placeNumber);
            }
            NightUi.Block(new Rect(66, 163, 300, 4), Row);
            NightUi.Block(new Rect(66, 163, 300 * (Tutorial != null ? Tutorial.StageProgress : game.Progress), 4), Mint);
            if (!game.IsCircuit) NightUi.ShadowLabel(new Rect(66, 185, 460, 26), "ROUTE / " + Mathf.FloorToInt(game.Progress * 496f) + " M", small, SmallShadow);
            NightUi.ShadowLabel(new Rect(width - 346, height - 302, 274, 124), IsBotRace ? botSpeed : SpeedText, speedNumber);
            NightUi.ShadowLabel(new Rect(width - 150, height - 169, 90, 26), "KM / H", small, SmallShadow);
            int speedMarks = Mathf.CeilToInt(20 * Mathf.Clamp01(player.HorizontalSpeed / Mathf.Max(player.RunSpeed, player.SlingTopSpeed)));
            for (int i = 0; i < 20; i++) NightUi.Block(new Rect(width - 332 + i * 13, height - 125, 9, 5), i < speedMarks ? Mint : Row);
            if (HasOpponents) DrawCatchup(width, height);
            DrawBoost(width, height);
            // M6: under every mark on the world (anchor brackets, the pole's target) and the booster's edges.
            if (ShowsMinimap) DrawMinimap(width, height);
            Transform anchor = grapple.Candidate;
            if (grapple.IsAttached || anchor != null)
            {
                Vector3 point = grapple.IsAttached ? grapple.AnchorPosition : anchor.position;
                float sinceHook = feedback.SinceHook(Time.time);
                Color color = Color.Lerp(Mint, Color.white, FeedbackLook.Fade(sinceHook, FeedbackLook.HookRingTime));
                DrawWorldBracket(point, scale, FeedbackLook.BracketScale(sinceHook), color);
            }
            // A swing always shows its bracket.
            if (player.IsSwinging || OffersPole) DrawPoleCandidate(width, height, scale);
            DrawMiss(scale);
            if (Tutorial != null) DrawTutorial(Tutorial, width, height, scale);
            DrawPadWind(width, height);
            DrawBoostFlash(width, height);
            DrawDraftPulse(width, height);
        }

        // The offered pole pulses at its bite band; hooking it tightens the same bracket around the actual swing center.
        // A pole off the screen (to the side, or behind the camera) keeps its target pinned at the screen's edge toward
        // it, smaller, with an arrow pointing at it.
        private void DrawPoleCandidate(float width, float height, float scale)
        {
            bool swinging = player.IsSwinging;
            Vector3 pole = swinging ? game.Racer.SwingCenter : grapple.PoleCandidate;
            float since = swinging ? feedback.SinceSwing(Time.time) : feedback.SincePoleReady(Time.time);
            float size = (swinging ? FeedbackLook.BracketScale(since) : FeedbackLook.PoleScale(since)) * FeedbackLook.PoleTargetScale;
            float flash = FeedbackLook.Fade(since, swinging ? FeedbackLook.HookRingTime : FeedbackLook.PoleEnterTime);
            Color color = Color.Lerp(NightUi.Action, Color.white, flash);
            // Just after a contact broke the swing the pole cannot be hooked yet (RunnerMotor.ContactRehookTicks): its mark
            // goes grey and stops pulsing, so a press that hooks nothing does not read as a lost key (user 2026-11-21, S5).
            if (!swinging && player.IsHookCoolingDown)
            {
                color = Muted;
                size = FeedbackLook.PolePulseMin * FeedbackLook.PoleTargetScale;
            }
            DrawPinnedTarget(SwingLook.PoleBite(pole), size, color, swinging ? Mark.PoleHooked : Mark.Pole, width, height, scale);
        }

        // The tutorial's stage and goal, and where the goal is when it has a place.
        private void DrawTutorial(TutorialDirector tutorial, float width, float height, float scale)
        {
            DrawTutorialPanel(tutorial);
            if (tutorial.IsStageCleared)
            {
                NightUi.ShadowLabel(new Rect(width / 2f - 400, height / 2f - 140, 800, 110), "STAGE CLEAR", clearWord);
                return;
            }
            TutorialCourse.Goal goal = tutorial.CurrentGoal;
            if (goal.HasZone) DrawPinnedTarget(goal.Point + Vector3.up * GoalMarkHeight, 1f, GoalColor, Mark.Goal, width, height, scale);
        }

        private const float GoalMarkHeight = 3f;

        private void DrawBriefing(TutorialDirector tutorial, float width, float height)
        {
            NightUi.Block(new Rect(0, 0, width, height), Dim);
            float x = (width - 1120f) * 0.5f, y = (height - 740f) * 0.5f;
            NightUi.PanelCard(new Rect(x, y, 1120, 740));
            GUI.Label(new Rect(x + 48, y + 26, 1024, 28),
                "STAGE " + (tutorial.StageIndex + 1) + " / " + tutorial.StageCount + "   ·   " + tutorial.CurrentStage.Name, small);
            TutorialCourse.Page page = tutorial.CurrentPage;
            TutorialFigures.Draw(page.Figure, new Rect(x + 48, y + 72, 1024, 280), waiting, small, poleKey, GoalColor);
            NightUi.Block(new Rect(x + 48, y + 376, 1024, 1), Row);
            GUI.Label(new Rect(x + 48, y + 400, 1024, 54), page.Title, heading);
            GUI.Label(new Rect(x + 48, y + 468, 1024, 96), page.Body, body);
            for (int i = 0; i < tutorial.PageCount; i++)
                NightUi.Block(new Rect(x + 48 + i * 24, y + 580, 12, 12), i == tutorial.PageIndex ? Mint : Row);
            GUI.Label(new Rect(x + 48 + tutorial.PageCount * 24, y + 574, 160, 28),
                (tutorial.PageIndex + 1) + " / " + tutorial.PageCount, small);
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && tutorial.PageIndex > 0;
            bool previous = NightUi.CardButton(new Rect(x + 48, y + 620, 220, 60), "←   이전", pauseItem);
            GUI.enabled = wasEnabled && tutorial.PageIndex + 1 < tutorial.PageCount;
            bool next = NightUi.CardButton(new Rect(x + 288, y + 620, 220, 60), "다음   →", pauseItem);
            GUI.enabled = wasEnabled;
            bool close = NightUi.CardButton(new Rect(x + 724, y + 620, 348, 60), "닫기 · 시작", button, NightUi.CardLook.Action);
            GUI.Label(new Rect(x + 48, y + 702, 1024, 26),
                "← / → 페이지 이동     ENTER 다음 · 마지막 쪽에서 시작     ESC 로비로", small);
            // Apply after drawing so a click cannot mix two pages in one OnGUI pass.
            if (previous) tutorial.PreviousPage();
            else if (next) tutorial.NextPage();
            else if (close) tutorial.CloseBriefing();
        }

        private void DrawTutorialPanel(TutorialDirector tutorial)
        {
            var panel = new Rect(66, 184, 560, 138);
            NightUi.Block(panel, Ink);
            NightUi.Block(new Rect(panel.x, panel.y, panel.width, 3), GoalColor);
            GUI.Label(new Rect(panel.x + 22, panel.y + 14, 516, 26), tutorial.CurrentStage.Name, small);
            GUI.Label(new Rect(panel.x + 22, panel.y + 44, 516, 66), tutorial.IsStageCleared ? "잘했습니다." : tutorial.GoalText, body);
            int goals = tutorial.CurrentStage.Goals.Count;
            int done = tutorial.IsStageCleared ? goals : tutorial.GoalIndex;
            for (int i = 0; i < goals; i++)
                NightUi.Block(new Rect(panel.x + 22 + i * 30, panel.yMax - 16, 24, 4), i < done ? Mint : Row);
        }

        // The end of the tutorial (user 2026-11-06): a popup over the stopped game, whose button goes back to the lobby.
        private void DrawTutorialComplete(float width, float height)
        {
            NightUi.Block(new Rect(0, 0, width, height), Dim);
            float x = width / 2f - 300, y = height / 2f - 180;
            NightUi.Block(new Rect(x, y, 600, 340), Ink);
            NightUi.Block(new Rect(x, y, 600, 5), Mint);
            GUI.Label(new Rect(x + 44, y + 44, 512, 60), "튜토리얼 완료", heading);
            GUI.Label(new Rect(x + 44, y + 118, 512, 70), "모든 과제를 마쳤습니다.\n이제 싱글 레이스에서 기록에 도전해 보세요.", body);
            if (NightUi.CardButton(new Rect(x + 44, y + 234, 512, 68), "ENTER   /   로비로", button, NightUi.CardLook.Action)) LeaveTutorial();
        }

        private void LeaveTutorial()
        {
            UiSound.Play(UiSound.Cue.Confirm);
            assembler.ReturnToLobby();
        }

        // A target on a world point; off the screen (to the side, or behind the camera) it stays pinned at the screen's
        // edge toward it, smaller, with an arrow pointing at it.
        private void DrawPinnedTarget(Vector3 world, float size, Color color, Mark mark, float width, float height, float scale)
        {
            Vector3 screen = viewCamera.WorldToScreenPoint(world);
            var point = new Vector2(screen.x / scale, (Screen.height - screen.y) / scale);
            // Behind the camera the projection comes out mirrored through the screen's center.
            if (screen.z < 0f) point = new Vector2(width - point.x, height - point.y);
            if (screen.z > 0f && FeedbackLook.IsOnScreen(point, width, height))
            {
                DrawMark(mark, point.x, point.y, size, color);
                return;
            }
            float edgeSize = size * FeedbackLook.EdgeTargetScale;
            FeedbackLook.EdgeShape shape;
            float half, room;
            if (mark == Mark.Goal)
            {
                shape = FeedbackLook.EdgeShape.Square;
                half = FeedbackLook.TargetHalf * edgeSize;
                room = FeedbackLook.GoalEdgeRoom;
            }
            else
            {
                shape = FeedbackLook.EdgeShape.Diamond;
                half = FeedbackLook.PoleMarkHalf * edgeSize;
                room = FeedbackLook.PoleEdgeRoom;
            }
            Vector2 pinned = FeedbackLook.PinToEdge(point, width, height, shape, room, half, out Vector2 direction);
            DrawMark(mark, pinned.x, pinned.y, edgeSize, color);
            DrawArrow(FeedbackLook.EdgeArrowAt(pinned, direction, shape, half), direction, color);
        }

        // What a pinned target draws: the tutorial's goal square, the pole offered to hook, or the pole hooked.
        private enum Mark { Goal, Pole, PoleHooked }

        private const string GoalMarkLabel = "GOAL";

        private void DrawMark(Mark mark, float x, float y, float size, Color color)
        {
            if (mark == Mark.Goal)
            {
                DrawTarget(x, y, size, color, 0f);
                float half = FeedbackLook.TargetHalf * size;
                GUI.Label(new Rect(x - half + 1f, y - half + 1f, half * 2f, half * 2f), GoalMarkLabel, goalLabelShadow);
                GUI.Label(new Rect(x - half, y - half, half * 2f, half * 2f), GoalMarkLabel, goalLabel);
            }
            else DrawPoleMark(x, y, size, color, mark == Mark.Pole ? poleKey : null);
        }

        // The key the pole's mark names (KeyboardMouseInputSource: left shift swings).
        private const string PoleKeyLabel = "SHIFT";

        // The pole's mark (user 2026-11-23 "봉 표시가 제대로 안보이는거같다"): a solid diamond in the action yellow, apart from
        // the booster's mint, outlined in ink, naming the key to press, like a button prompt. Hooked (key null) it is the
        // same diamond's outline only, tightening round the swing's center.
        internal static void DrawPoleMark(float x, float y, float size, Color color, GUIStyle key)
        {
            const float Thick = 6f, Edge = FeedbackLook.MarkEdge;
            float half = FeedbackLook.PoleMarkHalf * size;
            float side = half * Mathf.Sqrt(2f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.TRS(new Vector3(x, y, 0f), Quaternion.Euler(0f, 0f, 45f), Vector3.one);
            if (key != null)
            {
                NightUi.Block(new Rect(-side * 0.5f - Edge, -side * 0.5f - Edge, side + Edge * 2f, side + Edge * 2f), Ink);
                NightUi.Block(new Rect(-side * 0.5f, -side * 0.5f, side, side), color);
            }
            else
            {
                DrawSquareFrame(side + Edge * 2f, Thick + Edge * 2f, Ink);
                DrawSquareFrame(side, Thick, color);
            }
            GUI.matrix = previous;
            if (key != null) GUI.Label(new Rect(x - half, y - half, half * 2f, half * 2f), PoleKeyLabel, key);
        }

        // A square frame side wide around the origin, its edges thick wide, reaching inward.
        private static void DrawSquareFrame(float side, float thick, Color color)
        {
            float s = side * 0.5f;
            NightUi.Block(new Rect(-s, -s, side, thick), color);
            NightUi.Block(new Rect(-s, s - thick, side, thick), color);
            NightUi.Block(new Rect(-s, -s + thick, thick, side - thick * 2f), color);
            NightUi.Block(new Rect(s - thick, -s + thick, thick, side - thick * 2f), color);
        }

        // The pole's target is bolder than an anchor's bracket (user 2026-10-29 "사각형 타겟 … 잘 보이게"): all four
        // corners, thicker, outlined in ink so it reads against bright scenery, over a faint fill that breathes with the
        // ring on the pole.
        internal static void DrawTarget(float x, float y, float size, Color color, float fill)
        {
            const float Arm = 18f, Thick = 5f, Edge = FeedbackLook.MarkEdge;
            float half = FeedbackLook.TargetHalf * size, arm = Arm * size;
            Color inside = color;
            inside.a = fill;
            if (fill > 0f) NightUi.Block(new Rect(x - half, y - half, half * 2f, half * 2f), inside);
            DrawCorners(x, y, half + Edge, arm + Edge * 2f, Thick + Edge * 2f, Ink);
            DrawCorners(x, y, half, arm, Thick, color);
        }

        // An L at each corner of the square half from (x, y): arms arm long and thick wide, reaching inward.
        private static void DrawCorners(float x, float y, float half, float arm, float thick, Color color)
        {
            float left = x - half, top = y - half, right = x + half, bottom = y + half;
            NightUi.Block(new Rect(left, top, arm, thick), color);
            NightUi.Block(new Rect(left, top, thick, arm), color);
            NightUi.Block(new Rect(right - arm, top, arm, thick), color);
            NightUi.Block(new Rect(right - thick, top, thick, arm), color);
            NightUi.Block(new Rect(left, bottom - thick, arm, thick), color);
            NightUi.Block(new Rect(left, bottom - arm, thick, arm), color);
            NightUi.Block(new Rect(right - arm, bottom - thick, arm, thick), color);
            NightUi.Block(new Rect(right - thick, bottom - arm, thick, arm), color);
        }

        // A small triangle whose base is centered on at, pointing along direction (HUD coordinates, y down): columns of
        // blocks narrowing to the tip over a slightly larger one in ink, like the target's outline. Drawn in a turned
        // GUI matrix and put back after.
        internal static void DrawArrow(Vector2 at, Vector2 direction, Color color)
        {
            const int Columns = FeedbackLook.ArrowColumns;
            const float Column = FeedbackLook.ArrowColumn, Base = FeedbackLook.ArrowBase, Step = FeedbackLook.ArrowStep, Edge = FeedbackLook.ArrowEdge;
            Matrix4x4 previous = GUI.matrix;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            GUI.matrix = previous * Matrix4x4.TRS(new Vector3(at.x, at.y, 0f), Quaternion.Euler(0f, 0f, angle), Vector3.one);
            for (int i = 0; i <= Columns; i++)
            {
                float tall = Base + Edge * 2f - i * Step;
                NightUi.Block(new Rect(i * Column - Edge, -tall * 0.5f, Column, tall), Ink);
            }
            for (int i = 0; i < Columns; i++)
            {
                float tall = Base - i * Step;
                NightUi.Block(new Rect(i * Column, -tall * 0.5f, Column, tall), color);
            }
            GUI.matrix = previous;
        }

        private void DrawWorldBracket(Vector3 point, float scale, float size, Color color)
        {
            Vector3 screen = viewCamera.WorldToScreenPoint(point);
            if (screen.z <= 0f) return;
            DrawBracket(screen.x / scale, (Screen.height - screen.y) / scale, size, color);
        }

        // Keep the four corner blocks, scaling their offsets and lengths together as a hook draws them inward.
        private static void DrawBracket(float x, float y, float size, Color color)
        {
            NightUi.Block(new Rect(x - 26 * size, y - 26 * size, 15 * size, 3), color);
            NightUi.Block(new Rect(x - 26 * size, y - 26 * size, 3, 15 * size), color);
            NightUi.Block(new Rect(x + 11 * size, y + 23 * size, 15 * size, 3), color);
            NightUi.Block(new Rect(x + 23 * size, y + 11 * size, 3, 15 * size), color);
        }

        private void DrawMiss(float scale)
        {
            float since = feedback.SinceMiss(Time.time);
            float fade = FeedbackLook.Fade(since, FeedbackLook.MissShakeTime);
            if (fade <= 0f) return;
            Vector3 screen = grapple.Candidate != null ? viewCamera.WorldToScreenPoint(grapple.Candidate.position)
                : new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 1f);
            if (screen.z <= 0f) return;
            Color color = Coral;
            color.a = fade;
            DrawBracket(screen.x / scale + FeedbackLook.ShakeOffset(since), (Screen.height - screen.y) / scale, 1f, color);
        }

        // Boost pad wind: thin white streaks on the screen's own ellipse, each running out from 62% of the way to the rim to
        // past the edge and starting again, longer and brighter with PadWind. Each streak's angle, phase and length are a
        // fixed scatter of its index, so nothing is allocated.
        private void DrawPadWind(float width, float height)
        {
            float wind = PadWind;
            if (wind <= 0f) return;
            var middle = new Vector2(width * 0.5f, height * 0.5f);
            Matrix4x4 previous = GUI.matrix;
            for (int i = 0; i < FeedbackLook.PadWindStreaks; i++)
            {
                float around = (i + 0.4f * Mathf.Sin(i * 12.9898f)) * (Mathf.PI * 2f / FeedbackLook.PadWindStreaks);
                float phase = Mathf.Repeat(Time.time / FeedbackLook.PadWindCycle + i * 0.618f, 1f);
                Vector2 rim = new Vector2(Mathf.Cos(around) * middle.x, Mathf.Sin(around) * middle.y);
                Vector2 at = middle + rim * Mathf.Lerp(0.62f, 1.08f, phase);
                float length = (60f + 70f * Mathf.Repeat(i * 0.37f, 1f)) * (0.5f + 0.5f * wind);
                Color color = Color.white;
                color.a = wind * 0.55f * Mathf.Sin(phase * Mathf.PI);
                float angle = Mathf.Atan2(rim.y, rim.x) * Mathf.Rad2Deg;
                GUI.matrix = previous * Matrix4x4.TRS(new Vector3(at.x, at.y, 0f), Quaternion.Euler(0f, 0f, angle), Vector3.one);
                NightUi.Block(new Rect(0f, -1f, length, 2f), color);
            }
            GUI.matrix = previous;
        }

        // Layered edge strips on the left and right fall off toward the view, the middle left clear; short lines keep
        // running inward from them for as long as the edges show.
        private void DrawBoostFlash(float width, float height)
        {
            float fade = BoostFlash;
            if (fade <= 0f) return;
            const int Layers = FeedbackLook.BoostEdgeLayers;
            const float LayerWidth = FeedbackLook.BoostEdgeLayerWidth;
            for (int layer = 0; layer < Layers; layer++)
            {
                Color color = Mint;
                color.a = fade * FeedbackLook.BoostEdgeAlpha * (1f - layer / (float)Layers);
                float x = layer * LayerWidth;
                NightUi.Block(new Rect(x, 0f, LayerWidth, height), color);
                NightUi.Block(new Rect(width - x - LayerWidth, 0f, LayerWidth, height), color);
            }
            const int Streaks = FeedbackLook.BoostEdgeStreaks;
            float reach = Layers * LayerWidth * 1.8f;
            for (int i = 0; i < Streaks; i++)
            {
                float phase = Mathf.Repeat(Time.time / FeedbackLook.BoostEdgeStreakCycle + i * 0.618f, 1f);
                Color color = Color.Lerp(Color.white, Mint, phase);
                color.a = Mathf.Min(1f, fade * 1.2f) * Mathf.Sin(phase * Mathf.PI);
                float length = (70f + (i % 3) * 30f) * (0.6f + 0.4f * fade);
                float x = phase * reach;
                float y = height * (0.08f + i * (0.84f / (Streaks - 1)));
                NightUi.Block(new Rect(x, y - 1.5f, length, 3f), color);
                NightUi.Block(new Rect(width - x - length, y - 1.5f, length, 3f), color);
            }
        }

        // While the field pulls the player along to catch up (Motion.Catchup, Phase C-2 B3), a "TOW" mark under the speed
        // marks with a bar as full as the pull is of its most. Fades in and out (FeedbackLook.CatchupFade).
        private void DrawCatchup(float width, float height)
        {
            if (catchupShown <= 0f) return;
            float left = width - 332f, top = height - 112f;
            // NightUi.Block sets GUI.color itself, so the fade goes into each block's colour; the label takes it from GUI.color.
            Color previous = GUI.color;
            GUI.color = new Color(previous.r, previous.g, previous.b, previous.a * catchupShown);
            NightUi.ShadowLabel(new Rect(left, top - 9f, 60f, 24f), "TOW", small, SmallShadow);
            GUI.color = previous;
            Color track = Row, fill = FeedbackLook.CatchupPink;
            track.a *= catchupShown;
            fill.a *= catchupShown;
            float barLeft = left + 56f;
            NightUi.Block(new Rect(barLeft, top, FeedbackLook.CatchupBarWidth, 5f), track);
            NightUi.Block(new Rect(barLeft, top, FeedbackLook.CatchupBarWidth * Mathf.Clamp01(catchupShare / Catchup.MaxShare), 5f), fill);
        }

        // Booster gauge at the bottom middle (KartRider style): the bar fills toward the next booster
        // as the runner swings, and each whole gauge slot is a booster waiting in an item box beside it, spent by Ctrl.
        // Only how the gauge is shown: the slots are still RacerState.Gauge's whole part, its fraction the bar.
        private void DrawBoost(float width, float height)
        {
            float now = Time.time;
            DrawBoostGauge(width / 2f - (GaugeBarWidth + (int)RacerState.MaxGauge * (GaugeGap + GaugeBox)) / 2f, height - 196f,
                player.Gauge, FeedbackLook.Fade(feedback.SinceBoost(now), FeedbackLook.GaugeBurstTime), feedback.SpentBoostSlot,
                FeedbackLook.Fade(feedback.SinceSlotGained(now), FeedbackLook.SlotGainTime), feedback.GainedSlot,
                SlotBreath(now), small);
        }

        // Air parting over the screen while a draft charges and its boost runs (user 2026-11-26, in place of a gauge): straight
        // streaks run out from the middle, and they reach farther, thicken and brighten with DraftWind.
        private void DrawDraftWind(float width, float height)
        {
            float wind = DraftWind;
            if (wind <= 0f) return;
            var middle = new Vector2(width * 0.5f, height * 0.5f);
            float reach = Mathf.Lerp(FeedbackLook.DraftWindReachMin, FeedbackLook.DraftWindReachMax, wind);
            float thick = Mathf.Lerp(FeedbackLook.DraftWindThickMin, FeedbackLook.DraftWindThickMax, wind);
            float span = 0.1f + 0.22f * wind;
            Matrix4x4 previous = GUI.matrix;
            for (int i = 0; i < FeedbackLook.DraftWindStreaks; i++)
            {
                float around = (i + 0.4f * Mathf.Sin(i * 12.9898f)) * (Mathf.PI * 2f / FeedbackLook.DraftWindStreaks);
                float phase = Mathf.Repeat(Time.time / FeedbackLook.DraftWindCycle + i * 0.618f, 1f);
                Color color = Color.Lerp(FeedbackLook.DraftBlue, Color.white, FeedbackLook.DraftWindWhiteMin
                    + (FeedbackLook.DraftWindWhiteMax - FeedbackLook.DraftWindWhiteMin) * Mathf.Repeat(i * 0.37f, 1f));
                color.a = Mathf.Lerp(FeedbackLook.DraftWindAlphaMin, FeedbackLook.DraftWindAlphaMax, wind) * Mathf.Min(1f, wind * 8f) * Mathf.Sin(phase * Mathf.PI);
                Color edge = Ink;
                edge.a = color.a * FeedbackLook.DraftWindEdgeAlpha;
                // One straight line out from the middle, drawn in pieces that are fullest in the middle, pointed at both ends.
                var out01 = new Vector2(Mathf.Cos(around) * middle.x, Mathf.Sin(around) * middle.y);
                float start = Mathf.Lerp(FeedbackLook.DraftWindInner, reach, phase);
                float length = (Mathf.Lerp(FeedbackLook.DraftWindInner, reach, phase + span) - start) * out01.magnitude;
                Vector2 from = middle + out01 * start;
                float angle = Mathf.Atan2(out01.y, out01.x) * Mathf.Rad2Deg;
                GUI.matrix = previous * Matrix4x4.TRS(new Vector3(from.x, from.y, 0f), Quaternion.Euler(0f, 0f, angle), Vector3.one);
                float piece = length / FeedbackLook.DraftWindSegments;
                for (int part = 0; part < FeedbackLook.DraftWindSegments; part++)
                {
                    float body = Mathf.Max(1f, thick * Mathf.Sin((part + 0.5f) / FeedbackLook.DraftWindSegments * Mathf.PI));
                    // A thin dark rim under the streak keeps it apart from a bright sky or road (agy 2026-12-01, PALM).
                    float rim = body + FeedbackLook.DraftWindEdge * 2f;
                    NightUi.Block(new Rect(part * piece, -rim * 0.5f, piece, rim), edge);
                    NightUi.Block(new Rect(part * piece, -body * 0.5f, piece, body), color);
                }
            }
            GUI.matrix = previous;
        }

        // As a draft's boost starts, thin strips along the top and bottom edges, falling off toward the view.
        private void DrawDraftPulse(float width, float height)
        {
            float fade = game.IsRunning ? FeedbackLook.Fade(feedback.SinceDraft(Time.time), FeedbackLook.DraftPulseTime) : 0f;
            if (fade <= 0f) return;
            const int Layers = FeedbackLook.DraftPulseLayers;
            const float LayerHeight = FeedbackLook.DraftPulseLayerHeight;
            for (int layer = 0; layer < Layers; layer++)
            {
                Color color = FeedbackLook.DraftBlue;
                color.a = fade * FeedbackLook.DraftPulseAlpha * (1f - layer / (float)Layers);
                float y = layer * LayerHeight;
                NightUi.Block(new Rect(0f, y, width, LayerHeight), color);
                NightUi.Block(new Rect(0f, height - y - LayerHeight, width, LayerHeight), color);
            }
        }

        // A ready slot's mark, two triangles pointing right like a fast-forward. Drawn from column blocks as DrawArrow is:
        // the "▶▶" glyphs of the OS font broke up after a while (user 2026-11-22 "이 모양이 추후에 깨진다").
        internal static void DrawBoostMark(Rect item, Color color)
        {
            const float Column = 1f;
            float tall = item.height * 0.46f;
            float wide = tall * 0.78f;
            float overlap = wide * 0.18f;
            float x = item.center.x - (wide * 2f - overlap) * 0.5f;
            float mid = item.center.y;
            int columns = Mathf.Max(1, Mathf.RoundToInt(wide / Column));
            for (int t = 0; t < 2; t++)
            {
                float start = x + t * (wide - overlap);
                for (int i = 0; i < columns; i++)
                {
                    float height = tall * (1f - (i + 0.5f) / columns);
                    NightUi.Block(new Rect(start + i * Column, mid - height * 0.5f, Column, height), color);
                }
            }
        }

        private const float GaugeBarWidth = 300f, GaugeBox = 64f, GaugeGap = 8f;

        // 0..1 and back every FeedbackLook.SlotBreathPeriod seconds: how far a filled slot has brightened.
        internal static float SlotBreath(float time) => 0.5f - 0.5f * Mathf.Cos(time * (Mathf.PI * 2f / FeedbackLook.SlotBreathPeriod));

        // Shared by the live HUD and briefing figures; values and styles come from the caller. spend and gain run 1 to 0
        // after a slot was spent or filled (spentSlot, gainedSlot); breath is SlotBreath.
        internal static void DrawBoostGauge(float left, float top, float gauge, float spend, int spentSlot, float gain,
            int gainedSlot, float breath, GUIStyle labelStyle)
        {
            const float BarWidth = GaugeBarWidth, Box = GaugeBox, Gap = GaugeGap, Inset = 7f, Rim = 3f;
            int boxes = (int)RacerState.MaxGauge;
            int boosters = Mathf.Min(boxes, Mathf.FloorToInt(gauge));
            bool full = boosters >= boxes;
            float fill = full ? 1f : gauge - boosters;
            NightUi.Block(new Rect(left, top, BarWidth, Box), Ink);
            GUI.Label(new Rect(left + 18, top + 12, 220, 20), "BOOST  /  CTRL", labelStyle);
            GUI.Label(new Rect(left + BarWidth - 78, top + 12, 60, 20), full ? "MAX" : Mathf.FloorToInt(fill * 100f) + "%", labelStyle);
            var bar = new Rect(left + 18, top + 42, BarWidth - 36, 10);
            NightUi.Block(bar, Row);
            bar.width *= fill;
            NightUi.Block(bar, Mint);
            for (int i = 0; i < boxes; i++)
            {
                var slot = new Rect(left + BarWidth + Gap + i * (Gap + Box), top, Box, Box);
                bool ready = i < boosters;
                if (ready)
                {
                    // A glowing rim that breathes; every slot ready (MAX) breathes toward white.
                    Color rim = Color.Lerp(Mint, Color.white, full ? 0.5f * breath : 0f);
                    rim.a = 0.45f + 0.45f * breath;
                    NightUi.Block(new Rect(slot.x - Rim, slot.y - Rim, slot.width + Rim * 2f, slot.height + Rim * 2f), rim);
                }
                NightUi.Block(slot, Ink);
                var item = new Rect(slot.x + Inset, slot.y + Inset, Box - Inset * 2f, Box - Inset * 2f);
                Color face = ready ? Color.Lerp(Mint, Color.white, 0.2f * breath) : Row;
                if (ready && i == gainedSlot && gain > 0f)
                {
                    // Just filled: in larger and white, settling to its place.
                    float grow = (FeedbackLook.SlotGainScale - 1f) * gain * item.width * 0.5f;
                    item = new Rect(item.x - grow, item.y - grow, item.width + grow * 2f, item.height + grow * 2f);
                    face = Color.Lerp(face, Color.white, gain);
                }
                NightUi.Block(item, face);
                if (ready) DrawBoostMark(item, Ink);
                if (i == spentSlot && spend > 0f)
                {
                    Color color = Color.Lerp(Mint, Color.white, spend);
                    color.a = spend;
                    float spread = (1f - spend) * FeedbackLook.SlotSpendSpread;
                    NightUi.Block(new Rect(item.x - spread, item.y - spread, item.width + spread * 2f, item.height + spread * 2f), color);
                }
            }
        }

        public static string FinishMessageFor(bool compared, bool isNewBest, bool keepRecord, bool kept, bool ghostKept)
        {
            if (!compared || !isNewBest) return "결승선 도착. 다음 기록에 도전하세요.";
            if (!keepRecord) return "새 기록! (저장하지 않음)";
            // Faster than the store compared does not mean kept: a finish under the track's plausible minimum is refused.
            if (!kept) return "새 기록이지만 저장하지 않았습니다 (기록 검사 실패).";
            return ghostKept ? "새 기록! 고스트로 저장했습니다." : "새 기록! (고스트는 저장하지 못했습니다)";
        }

        private string FinishMessage(bool compared) =>
            FinishMessageFor(compared, assembler.LastFinish.IsNewBest, assembler.Setup.KeepRecord, assembler.LastFinishWasBest, assembler.LastFinishKeptGhost);

        private void DrawResult(float width, float height)
        {
            if (IsBotRace) { DrawBotResult(width, height); return; }
            if (connection != null) { DrawMultiResult(width, height); return; }
            NightUi.Backdrop(nightBackground, width, height);
            GUI.Label(new Rect(64, 35, 500, 56), "CHAIN RUSH", heading);
            float left = width * .06f, x = width * .53f, y = height * .22f;
            float panelWidth = width * .41f;
            GUI.Label(new Rect(left, y + 10, width * .45f, 142), "RACE", raceWord);
            GUI.Label(new Rect(left, y + 128, width * .45f, 142), game.HasFinished ? "FINISH" : "LOST", accentWord);
            bool compared = game.HasFinished && FromLobby && assembler.HasLastFinish;
            if (game.HasFinished)
                GUI.Label(new Rect(left + 4, y + 294, width * .40f, 80), FinishMessage(compared), small);
            NightUi.Surface(new Rect(x, y, panelWidth, 520));
            NightUi.Block(new Rect(x, y, panelWidth, 3), game.HasFailed ? Coral : Mint);
            GUI.Label(new Rect(x + 34, y + 30, panelWidth - 68, 30), "TOTAL TIME / RACE RESULT", small);
            GUI.Label(new Rect(x + 30, y + 76, panelWidth - 60, 112), FormatTime(RaceSeconds), totalTime);
            if (game.IsCircuit)
            {
                var laps = game.Circuit.Laps;
                for (int lap = 1; lap <= laps.CompletedLaps; lap++)
                {
                    float row = y + 210 + (lap - 1) * 50;
                    NightUi.Block(new Rect(x + 34, row - 7, panelWidth - 68, 1), Row);
                    GUI.Label(new Rect(x + 34, row, 180, 34), "LAP 0" + lap, body);
                    GUI.Label(new Rect(x + panelWidth - 200, row, 166, 34), FormatTime(Ticks.ToSeconds(laps.LapTicks(lap))), body);
                }
            }
            else GUI.Label(new Rect(x + 34, y + 222, panelWidth - 68, 38), "LINKS " + game.Grapples, body);
            if (compared) DrawComparison(assembler.LastFinish, x + 34, y + 340, panelWidth - 68);
            bool again = false, lobby = false;
            if (game.ManualStart)
            {
                float actionWidth = FromLobby ? (panelWidth - 82) / 2 : panelWidth - 68;
                Rect action = new Rect(x + 34, y + 405, actionWidth, 72);
                again = NightUi.CardButton(action, "다시 달리기", button, NightUi.CardLook.Action);
                if (FromLobby)
                {
                    var back = new Rect(action.xMax + 14, action.y, actionWidth, action.height);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    string backLabel = Flow.TrackEditorSession.IsTestDrive ? "ESC / 제작기로" : "ESC / 로비로";
#else
                    const string backLabel = "ESC / 로비로";
#endif
                    lobby = NightUi.CardButton(back, backLabel, pauseItem);
                }
            }
            DrawControls(width, height);
            if (lobby)
            {
                UiSound.Play(UiSound.Cue.Back);
                assembler.ReturnToLobby();
            }
            else if (again)
            {
                UiSound.Play(UiSound.Cue.Confirm);
                game.StartCountdown();
            }
        }

        // The run's time: the laps' once they are done, else the clock's.
        private float RaceSeconds => game.IsCircuit && game.Circuit.Laps.IsFinished ? Ticks.ToSeconds(game.Circuit.Laps.TotalTicks) : game.Elapsed;

        // A race over a connection: this player's time and laps on the left, everyone's places as the server has them on the
        // right. The others may still be racing, and the lines change under it.
        private void DrawMultiResult(float width, float height)
        {
            NightUi.Backdrop(nightBackground, width, height);
            GUI.Label(new Rect(64, 35, 500, 56), "CHAIN RUSH", heading);
            float left = width * .06f, x = width * .49f, y = height * .20f, panelWidth = width * .45f;
            GUI.Label(new Rect(left, y, width * .40f, 142), "RACE", raceWord);
            GUI.Label(new Rect(left, y + 118, width * .40f, 142), game.HasFinished ? "FINISH" : "LOST", accentWord);
            GUI.Label(new Rect(left, y + 266, width * .40f, 112), FormatTime(RaceSeconds), totalTime);
            if (game.IsCircuit)
            {
                LapCounter laps = game.Circuit.Laps;
                for (int lap = 1; lap <= laps.CompletedLaps; lap++)
                    GUI.Label(new Rect(left + 4, y + 378 + (lap - 1) * 28, width * .40f, 26), "LAP 0" + lap + "   " + FormatTime(Ticks.ToSeconds(laps.LapTicks(lap))), small);
            }
            NightUi.Surface(new Rect(x, y, panelWidth, 520));
            NightUi.Block(new Rect(x, y, panelWidth, 3), game.HasFailed ? Coral : Mint);
            GUI.Label(new Rect(x + 34, y + 26, panelWidth - 68, 32), "MULTI RACE / RESULTS", small);
            // Eight racers at most (RaceRoom), so the last line ends above the buttons.
            IReadOnlyList<RaceResultLine> lines = connection.Results;
            for (int i = 0; i < lines.Count; i++)
            {
                RaceResultLine line = lines[i];
                GUIStyle style = line.IsYou ? resultYou : line.IsOut ? resultOut : body;
                float row = y + 66 + i * 41;
                GUI.Label(new Rect(x + 34, row, 46, 34), line.Place, style);
                GUI.Label(new Rect(x + 84, row, panelWidth * .5f - 84, 34), line.Name, style);
                GUI.Label(new Rect(x + panelWidth * .5f, row, panelWidth * .5f - 34, 34), line.Status, style);
            }
            float actionWidth = (panelWidth - 82) / 2f;
            bool offered = OffersRaceAgain;
            bool again = NightUi.CardButton(new Rect(x + 34, y + 405, actionWidth, 72), RaceAgainText, offered ? button : pauseItem,
                offered ? NightUi.CardLook.Action : NightUi.CardLook.Locked);
            bool lobby = NightUi.CardButton(new Rect(x + 48 + actionWidth, y + 405, actionWidth, 72), "ESC / 로비로", pauseItem);
            GUI.Label(new Rect(x + 34, y + 484, panelWidth - 68, 30), connection.ResultsNotice, resultOut);
            DrawControls(width, height);
            if (lobby) LeaveRace();
            else if (again && offered) RaceAgain();
        }

        private void DrawBotResult(float width, float height)
        {
            NightUi.Backdrop(nightBackground, width, height);
            GUI.Label(new Rect(64, 35, 500, 56), "CHAIN RUSH", heading);
            float left = width * .06f, x = width * .49f, y = height * .20f, panelWidth = width * .45f;
            GUI.Label(new Rect(left, y, width * .40f, 142), "RACE", raceWord);
            GUI.Label(new Rect(left, y + 118, width * .40f, 142), game.HasFinished ? "FINISH" : "LOST", accentWord);
            GUI.Label(new Rect(left + 4, y + 280, width * .38f, 40), "봇전 · 기록과 고스트는 남지 않습니다.", small);
            NightUi.Surface(new Rect(x, y, panelWidth, 520));
            NightUi.Block(new Rect(x, y, panelWidth, 3), Mint);
            GUI.Label(new Rect(x + 34, y + 26, panelWidth - 68, 32), "BOT RACE / RESULTS", small);
            if (botField != null && botField.HasResult)
                for (int i = 0; i < botRows.Length; i++)
                    GUI.Label(new Rect(x + 34, y + 88 + i * 62, panelWidth - 68, 38), botRows[botRowOrder[i]], body);
            float actionWidth = (panelWidth - 82) / 2f;
            bool again = game.ManualStart && NightUi.CardButton(new Rect(x + 34, y + 405, actionWidth, 72), "다시 달리기", button, NightUi.CardLook.Action);
            bool lobby = NightUi.CardButton(new Rect(x + 48 + actionWidth, y + 405, actionWidth, 72), "ESC / 로비로", pauseItem);
            DrawControls(width, height);
            if (lobby) { UiSound.Play(UiSound.Cue.Back); assembler.ReturnToLobby(); }
            else if (again) { UiSound.Play(UiSound.Cue.Confirm); game.StartCountdown(); }
        }

        // Below the laps (three at most end at y + 344 of the panel) and above the buttons: this finish against the
        // track's best at this speed as it was before it, the difference in mint when it beat it (M4-2).
        private void DrawComparison(Flow.FinishComparison finish, float x, float y, float width)
        {
            NightUi.Block(new Rect(x, y - 2, width, 1), Row);
            GUI.Label(new Rect(x, y + 4, width, 26), finish.BestLine, compare);
            GUI.Label(new Rect(x, y + 4, width, 26), finish.BestDelta, finish.IsNewBest ? compareNew : compareDelta);
        }

        // The pause menu over the dimmed game: the race so far and the entries this race offers, the highlighted one in
        // mint. A click chooses after the rows are drawn, as the lobby does (choosing changes what is drawn).
        private void DrawPause(float width, float height)
        {
            NightUi.Block(new Rect(0, 0, width, height), Dim);
            float x = width / 2f - 260;
            float y = height / 2f - 230;
            NightUi.Block(new Rect(x, y, 520, 460), Ink);
            NightUi.Block(new Rect(x, y, 520, 5), Mint);
            GUI.Label(new Rect(x + 42, y + 34, 440, 25), "ESC  계속      ↑ / ↓  선택      ENTER  결정", small);
            GUI.Label(new Rect(x + 40, y + 70, 440, 54), "PAUSED", number);
            if (game.IsCircuit) GUI.Label(new Rect(x + 42, y + 130, 440, 30), CircuitLine(), body);
            int clicked = -1;
            float rowY = y + 186;
            for (int i = 0; i < PauseLabels.Length; i++)
            {
                if (!Offers((PauseChoice)i)) continue;
                var row = new Rect(x + 42, rowY, 436, 66);
                bool highlighted = i == pauseCursor;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                string label = i == (int)PauseChoice.Lobby && Flow.TrackEditorSession.IsTestDrive ? "제작기로" : PauseLabels[i];
#else
                string label = PauseLabels[i];
#endif
                if (NightUi.CardButton(row, label, highlighted ? button : pauseItem,
                    highlighted ? NightUi.CardLook.Action : NightUi.CardLook.Plain)) clicked = i;
                rowY += 84;
            }
            if (clicked >= 0) ChoosePause((PauseChoice)clicked);
        }

        // "LAP 2 / 3   01:23.4": the lap being run and the whole race time so far.
        private string CircuitLine()
        {
            if (Tutorial != null) return "STAGE  " + (Tutorial.StageIndex + 1) + " / " + Tutorial.StageCount + "     " + Tutorial.CurrentStage.Name;
            LapCounter laps = game.Circuit.Laps;
            return "LAP  " + laps.CurrentLap + " / " + laps.LapCount + "     " + FormatTime(game.Elapsed);
        }

        // Lap times (completed laps only) and the total.
        private string CircuitResult()
        {
            LapCounter laps = game.Circuit.Laps;
            var text = new System.Text.StringBuilder();
            for (int lap = 1; lap <= laps.CompletedLaps; lap++) text.Append("L").Append(lap).Append(" ").Append(FormatTime(Ticks.ToSeconds(laps.LapTicks(lap)))).Append("   ");
            text.Append(laps.IsFinished ? "TOTAL " + FormatTime(Ticks.ToSeconds(laps.TotalTicks)) : "TIME " + FormatTime(game.Elapsed));
            return text.ToString();
        }

        // "01:23.4". The lobby shows best records the same way.
        internal static string FormatTime(float seconds)
        {
            int minutes = Mathf.FloorToInt(seconds / 60f);
            return minutes.ToString("00") + ":" + (seconds - minutes * 60f).ToString("00.0");
        }

        private void OnDestroy()
        {
            if (botField != null) botField.StandingsChanged -= CacheBotStandings;
            if (font != null) Destroy(font);
            if (displayFont != null) Destroy(displayFont);
            if (mapDisc != null) Destroy(mapDisc);
            if (dotDisc != null) Destroy(dotDisc);
            if (dotMaterial != null) Destroy(dotMaterial);
            if (playerTriangle != null) Destroy(playerTriangle);
            // Leaving the race (to the lobby, or quitting) is off the running frames: a moved minimap goes to disk now.
            SaveMinimapSide();
        }
    }
}
