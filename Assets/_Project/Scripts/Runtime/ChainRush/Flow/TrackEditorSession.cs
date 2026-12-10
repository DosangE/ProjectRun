using System;
using ProtoHarness.ChainRush.Race;
using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.ChainRush.Flow
{
    // Hand-off between the lobby, the in-game track maker (circuit maker 2-B, docs/PROPOSAL_CIRCUIT_MAKER_2B.md) and
    // its test-drive runs on ChainRushCircuit. Like RaceLaunch, it survives scene loads in static fields and clears
    // itself when Play starts without a domain reload.
    public static class TrackEditorSession
    {
        private static bool pendingEditor;
        private static bool testDrive;
        private static string testDriveHash = "";
        private static TrackDefinition testDriveTrack;
        private static TrackData draft;
        private static TrackLook[] looks = Array.Empty<TrackLook>();
        private static RunnerProfile runner;
        private static CustomTrackFiles store;
        private static string pendingNotice = "";

        public static bool HasPendingEditor => pendingEditor;
        public static bool IsTestDrive => testDrive;
        public static TrackData Draft => draft;
        public static TrackLook[] Looks => looks;
        public static RunnerProfile Runner => runner;
        public static CustomTrackFiles Store => store ?? CustomTrackFiles.Player;

        // Opens the in-game maker from the lobby, carrying the lobby's look presets (Q4-a, no Resources), the chosen
        // runner for test drives, and the custom-track folder (isolated in tests).
        public static void Enter(TrackLook[] lobbyLooks, RunnerProfile defaultRunner, CustomTrackFiles customTracks, TrackData initialDraft = null)
        {
            if (defaultRunner == null) throw new ArgumentNullException(nameof(defaultRunner));
            if (customTracks == null) throw new ArgumentNullException(nameof(customTracks));
            looks = lobbyLooks ?? Array.Empty<TrackLook>();
            runner = defaultRunner;
            store = customTracks;
            draft = initialDraft;
            pendingNotice = "";
            testDrive = false;
            testDriveHash = "";
            pendingEditor = true;
        }

        // Consumes a pending editor-mode entry in RaceAssembler.Awake.
        public static bool TryTakeEditorEntry(out TrackData currentDraft, out TrackLook[] availableLooks,
            out RunnerProfile defaultRunner, out CustomTrackFiles customTracks, out string notice)
        {
            if (!pendingEditor)
            {
                currentDraft = null;
                availableLooks = null;
                defaultRunner = null;
                customTracks = null;
                notice = "";
                return false;
            }
            pendingEditor = false;
            testDrive = false;
            testDriveHash = "";
            ReleaseTestDriveTrack();
            currentDraft = draft;
            availableLooks = looks;
            defaultRunner = runner;
            customTracks = Store;
            notice = pendingNotice;
            pendingNotice = "";
            return true;
        }

        // Keeps the latest edited draft in session memory (survives test-drive round-trips).
        public static void SetDraft(TrackData currentDraft) => draft = currentDraft;

        // Requests a non-recording Single test drive of the current draft on ChainRushCircuit.
        public static void BeginTestDrive(TrackData currentDraft, TrackDefinition runtimeTrack, TrackLook look, SpeedClass speed)
        {
            if (currentDraft == null) throw new ArgumentNullException(nameof(currentDraft));
            if (runtimeTrack == null) throw new ArgumentNullException(nameof(runtimeTrack));
            if (runner == null) throw new InvalidOperationException("TrackEditorSession: no runner was set when entering the maker.");
            draft = currentDraft;
            ReleaseTestDriveTrack();
            testDriveTrack = runtimeTrack;
            testDriveHash = TrackHash.ToHex(TrackHash.Compute(currentDraft));
            testDrive = true;
            pendingEditor = false;
            pendingNotice = "";
            string title = currentDraft.Title.Length > 0 ? currentDraft.Title : currentDraft.Id;
            RaceLaunch.Request(new RaceSetup(runtimeTrack, title, "", RaceMode.Single, speed, runner, look, keepRecord: false));
        }

        // Called by RaceAssembler.KeepFinish when a test drive finishes: marks the draft verified for its exact content hash.
        public static bool MarkTestDriveFinished()
        {
            // Once the return to the maker is requested, the drive is over: a finish after it verifies nothing, even
            // though IsTestDrive stays on for the HUD until the maker takes the entry (Codex 2026-12-10).
            if (!testDrive || pendingEditor || draft == null) return false;
            string currentHash = TrackHash.ToHex(TrackHash.Compute(draft));
            if (!string.Equals(currentHash, testDriveHash, StringComparison.Ordinal)) return false;
            draft.AuthorVerified = true;
            draft.VerifiedHash = currentHash;
            pendingNotice = "완주 검증 완료! 저장하면 봇전에서도 달릴 수 있습니다.";
            return true;
        }

        // Prepares the next load of ChainRushCircuit to re-open the maker with the current draft. The test drive stays
        // on until the maker takes the entry (TryTakeEditorEntry): the race HUD draws again before the scene load
        // lands and must keep saying "제작기로", not flash "로비로" (user 2026-12-10).
        public static void ReturnToEditor()
        {
            pendingEditor = true;
        }

        // Clears all session state when leaving the maker back to the lobby (or between tests).
        public static void Clear()
        {
            pendingEditor = false;
            testDrive = false;
            testDriveHash = "";
            ReleaseTestDriveTrack();
            draft = null;
            looks = Array.Empty<TrackLook>();
            runner = null;
            store = null;
            pendingNotice = "";
        }

        private static void ReleaseTestDriveTrack()
        {
            if (testDriveTrack == null) return;
            CustomTrackFiles.Release(testDriveTrack);
            testDriveTrack = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay() => Clear();
    }
}
