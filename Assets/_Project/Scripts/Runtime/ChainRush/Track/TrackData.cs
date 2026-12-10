using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProtoHarness.ChainRush.Track
{
    // A track as text (docs/PROPOSAL_CIRCUIT_MAKER.md 2-1): what TrackDefinition holds, plus who made it and whether a run
    // finished it, in the shape JsonUtility writes and reads. The pieces are TrackDefinition's own serializable structs, so
    // their JSON fields are the raw factory fields (length, radius, degrees, endGrade, endHalfWidth, gap, launch,
    // boostZone, boostAt); a field left out of a piece reads as 0 / false, the same as a factory's default argument.
    // The constructor fills every top-level value with one that no valid track has (version 0, no laps, no width, -1 m
    // runouts, no lists), so a value the JSON leaves out cannot pass as a default; TrackCodec also requires every
    // top-level key by name. NewDraft gives a valid starting point for an editor or an AI to build on.
    [Serializable]
    public sealed class TrackData
    {
        public const int FormatVersion = 1;
        public const int MaxIdLength = 40;

        [SerializeField] private int formatVersion;
        [SerializeField] private string id;
        [SerializeField] private string title;
        [SerializeField] private string lookPreset;
        [SerializeField] private bool authorVerified;
        [SerializeField] private string verifiedHash;
        [SerializeField] private bool openCourse;
        [SerializeField] private int lapCount;
        [SerializeField] private float roadHalfWidth;
        [SerializeField] private float roadThickness;
        [SerializeField] private float finishRunout = -1f;
        [SerializeField] private float startRunway = -1f;
        [SerializeField] private float[] checkpointFractions;
        [SerializeField] private float[] startSlots;
        [SerializeField] private List<TrackDefinition.Segment> segments;
        [SerializeField] private List<TrackDefinition.Anchor> anchors;
        [SerializeField] private List<TrackDefinition.Pole> poles;
        [SerializeField] private List<TrackDefinition.Shortcut> shortcuts;
        [SerializeField] private List<TrackDefinition.Bay> bays;
        [SerializeField] private List<TrackDefinition.OpenEdge> openEdges;

        // The keys every track JSON must name at its top level (TrackCodec.ParseJson checks them before reading).
        public static readonly string[] RequiredKeys =
        {
            "formatVersion", "id", "title", "lookPreset", "authorVerified", "verifiedHash", "openCourse", "lapCount",
            "roadHalfWidth", "roadThickness", "finishRunout", "startRunway", "checkpointFractions", "startSlots",
            "segments", "anchors", "poles", "shortcuts", "bays", "openEdges",
        };

        // A three-lap circuit of the stadium's width with one 30 m straight from the start line: not closed yet, so it is
        // a draft until more pieces (or TrackClosureSolver) bring it round.
        public static TrackData NewDraft(string id, string title)
        {
            CheckId(id);
            return new TrackData
            {
                formatVersion = FormatVersion,
                id = id,
                title = title ?? "",
                lookPreset = "",
                verifiedHash = "",
                lapCount = 3,
                roadHalfWidth = RoadProfile.DeckHalfWidth,
                roadThickness = RoadProfile.DeckThickness,
                finishRunout = 40f,
                startRunway = 10f,
                checkpointFractions = new[] { 0.25f, 0.5f, 0.75f },
                startSlots = new[] { 0f },
                segments = new List<TrackDefinition.Segment> { TrackDefinition.Segment.Straight(30f) },
                anchors = new List<TrackDefinition.Anchor>(),
                poles = new List<TrackDefinition.Pole>(),
                shortcuts = new List<TrackDefinition.Shortcut>(),
                bays = new List<TrackDefinition.Bay>(),
                openEdges = new List<TrackDefinition.OpenEdge>(),
            };
        }

        // Ids name record and ghost keys and files (TrackHash.CustomKey), so they keep to letters, digits, '_' and '-'.
        public static bool IsValidId(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length > MaxIdLength) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                if (!ok) return false;
            }
            return true;
        }

        public static void CheckId(string value)
        {
            if (!IsValidId(value))
                throw new ArgumentException($"TrackData: the id '{value}' must be 1 to {MaxIdLength} letters, digits, '_' or '-'.", nameof(value));
        }

        public int Version { get => formatVersion; set => formatVersion = value; }
        public string Id { get => id; set { CheckId(value); id = value; } }
        public string Title { get => title; set => title = value ?? ""; }
        public string LookPreset { get => lookPreset; set => lookPreset = value ?? ""; }
        public bool AuthorVerified { get => authorVerified; set => authorVerified = value; }
        public string VerifiedHash { get => verifiedHash; set => verifiedHash = value ?? ""; }
        public bool OpenCourse { get => openCourse; set => openCourse = value; }
        public int LapCount { get => lapCount; set => lapCount = value; }
        public float RoadHalfWidth { get => roadHalfWidth; set => roadHalfWidth = value; }
        public float RoadThickness { get => roadThickness; set => roadThickness = value; }
        public float FinishRunout { get => finishRunout; set => finishRunout = value; }
        public float StartRunway { get => startRunway; set => startRunway = value; }
        public float[] CheckpointFractions { get => checkpointFractions; set => checkpointFractions = value; }
        public float[] StartSlots { get => startSlots; set => startSlots = value; }
        public List<TrackDefinition.Segment> Segments { get => segments; set => segments = value; }
        public List<TrackDefinition.Anchor> Anchors { get => anchors; set => anchors = value; }
        public List<TrackDefinition.Pole> Poles { get => poles; set => poles = value; }
        public List<TrackDefinition.Shortcut> Shortcuts { get => shortcuts; set => shortcuts = value; }
        public List<TrackDefinition.Bay> Bays { get => bays; set => bays = value; }
        public List<TrackDefinition.OpenEdge> OpenEdges { get => openEdges; set => openEdges = value; }

        // A deep copy (lists and arrays too), so an edit to the copy never reaches the original.
        public TrackData Clone()
        {
            var copy = (TrackData)MemberwiseClone();
            copy.checkpointFractions = checkpointFractions == null ? null : (float[])checkpointFractions.Clone();
            copy.startSlots = startSlots == null ? null : (float[])startSlots.Clone();
            copy.segments = segments == null ? null : new List<TrackDefinition.Segment>(segments);
            copy.anchors = anchors == null ? null : new List<TrackDefinition.Anchor>(anchors);
            copy.poles = poles == null ? null : new List<TrackDefinition.Pole>(poles);
            copy.shortcuts = shortcuts == null ? null : new List<TrackDefinition.Shortcut>(shortcuts);
            copy.bays = bays == null ? null : new List<TrackDefinition.Bay>(bays);
            copy.openEdges = openEdges == null ? null : new List<TrackDefinition.OpenEdge>(openEdges);
            return copy;
        }
    }
}
