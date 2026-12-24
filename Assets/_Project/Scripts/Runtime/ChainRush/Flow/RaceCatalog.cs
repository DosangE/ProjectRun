using System;
using System.Collections.Generic;
using System.Text;
using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.ChainRush.Flow
{
    // Built-in multiplayer choices. Each list uses its assets' names as the ids sent in race.setup.
    [CreateAssetMenu(menuName = "ProtoHarness/ChainRush/Race Catalog")]
    public sealed class RaceCatalog : ScriptableObject
    {
        public const int MaxIdBytes = 40;

        [Serializable]
        private struct TrackEntry
        {
            [SerializeField] private string title;
            [SerializeField] private TrackDefinition definition;

            public string Title => title;
            public TrackDefinition Definition => definition;
        }

        [SerializeField] private TrackEntry[] tracks;
        [SerializeField] private RunnerProfile[] runners;

        public int TrackCount => tracks?.Length ?? 0;
        public int RunnerCount => runners?.Length ?? 0;
        public TrackDefinition TrackAt(int index) => tracks[index].Definition;
        public string TitleAt(int index) => tracks[index].Title;
        public RunnerProfile RunnerAt(int index) => runners[index];

        public bool TryFindTrack(string id, out TrackDefinition track, out string title)
        {
            for (int i = 0; i < TrackCount; i++)
            {
                TrackDefinition candidate = TrackAt(i);
                if (candidate == null || !string.Equals(candidate.name, id, StringComparison.Ordinal)) continue;
                track = candidate;
                title = TitleAt(i);
                return true;
            }
            track = null;
            title = null;
            return false;
        }

        public bool TryFindRunner(string id, out RunnerProfile runner)
        {
            for (int i = 0; i < RunnerCount; i++)
            {
                RunnerProfile candidate = RunnerAt(i);
                if (candidate == null || !string.Equals(candidate.name, id, StringComparison.Ordinal)) continue;
                runner = candidate;
                return true;
            }
            runner = null;
            return false;
        }

        public bool TryValidate(out string error)
        {
            if (TrackCount == 0) return Fail("at least one track is required.", out error);
            if (RunnerCount == 0) return Fail("at least one runner is required.", out error);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < TrackCount; i++)
            {
                TrackDefinition track = TrackAt(i);
                if (!CheckId(track, $"track {i}", ids, out error)) return false;
                if (string.IsNullOrWhiteSpace(TitleAt(i))) return Fail($"track {i} has no title.", out error);
                if (!track.TryValidate(out error)) return false;
            }
            ids.Clear();
            for (int i = 0; i < RunnerCount; i++)
            {
                RunnerProfile runner = RunnerAt(i);
                if (!CheckId(runner, $"runner {i}", ids, out error)) return false;
                if (!runner.TryValidate(out error)) return false;
            }
            error = null;
            return true;
        }

        private static bool CheckId(ScriptableObject asset, string entry, HashSet<string> ids, out string error)
        {
            if (asset == null) return Fail($"{entry} is missing.", out error);
            string id = asset.name;
            if (string.IsNullOrWhiteSpace(id) || Encoding.UTF8.GetByteCount(id) > MaxIdBytes)
                return Fail($"{entry} needs an asset name of 1 to {MaxIdBytes} UTF-8 bytes.", out error);
            if (!ids.Add(id)) return Fail($"{entry} repeats id '{id}'.", out error);
            error = null;
            return true;
        }

        private static bool Fail(string reason, out string error)
        {
            error = "RaceCatalog: " + reason;
            return false;
        }

        private void OnValidate()
        {
            if (!TryValidate(out string error)) Debug.LogError(error, this);
        }
    }
}
