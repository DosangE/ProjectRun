using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ProtoHarness.ChainRush.Track;
using UnityEngine;

namespace ProtoHarness.ChainRush.Flow
{
    // The custom tracks the game lists (circuit maker 2-A, docs/PROPOSAL_CIRCUIT_MAKER_2.md): one track JSON per file,
    // <id>.json, in a folder. The game uses Player (under Application.persistentDataPath, where the editor's Circuit
    // Maker exports), tests their own folder so they never touch the player's tracks — as GhostFiles does. A file that
    // does not read is not skipped: List returns it with its problem, logged, and the lobby shows it locked with that
    // problem (Q3-a). A track races under its record key (TrackHash.CustomKey), so its records and ghosts are its own
    // and start over when it changes (D5).
    public sealed class CustomTrackFiles
    {
        // One file in the folder: the track it holds, or why it cannot race.
        public readonly struct Entry
        {
            public Entry(string fileName, TrackData data, TrackDefinition definition, bool verified, string problem)
            {
                FileName = fileName;
                Data = data;
                Definition = definition;
                Verified = verified;
                Problem = problem ?? "";
            }

            public string FileName { get; }
            // The track as read; null when the file did not read.
            public TrackData Data { get; }
            // The checked track, named by its record key; null when Problem says why not.
            public TrackDefinition Definition { get; }
            // Whether its author finished this very track (authorVerified with this content's hash), which opens bot
            // races on it (Q1-a). Only a hand edit can forge it; signing is the security work's (Q2-a).
            public bool Verified { get; }
            // Why it cannot race; empty when it can.
            public string Problem { get; }
            // Its title, else its id, else its file name: what the lobby lists.
            public string Title => Data != null && Data.Title.Length > 0 ? Data.Title : Data != null ? Data.Id : FileName;
        }

        public const string Extension = ".json";

        private static CustomTrackFiles player;

        // Made on first use: Application.persistentDataPath cannot be read from a MonoBehaviour's field initializer.
        public static CustomTrackFiles Player => player ??= new CustomTrackFiles(Path.Combine(Application.persistentDataPath, "Tracks"));

        private readonly string folder;

        public CustomTrackFiles(string folder)
        {
            if (string.IsNullOrEmpty(folder)) throw new ArgumentException("A folder is required.", nameof(folder));
            this.folder = folder;
        }

        public string Folder => folder;

        // Every *.json in the folder, by file name; none when there is no folder yet.
        public List<Entry> List()
        {
            var entries = new List<Entry>();
            if (!Directory.Exists(folder)) return entries;
            string[] paths = Directory.GetFiles(folder, "*" + Extension);
            Array.Sort(paths, StringComparer.Ordinal);
            foreach (string path in paths) entries.Add(Read(path));
            return entries;
        }

        // Writes the track as <id>.json, replacing one of the same id, and returns the path.
        public string Save(TrackData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            string path = PathOf(data.Id);
            Directory.CreateDirectory(folder);
            File.WriteAllText(path, TrackCodec.ToJson(data), new UTF8Encoding(false));
            return path;
        }

        public void Delete(string id)
        {
            string path = PathOf(id);
            if (File.Exists(path)) File.Delete(path);
        }

        public string PathOf(string id)
        {
            TrackData.CheckId(id);
            return Path.Combine(folder, id + Extension);
        }

        private static Entry Read(string path)
        {
            string fileName = Path.GetFileName(path);
            TrackData data;
            try
            {
                data = TrackCodec.ParseJson(File.ReadAllText(path));
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException || e is IOException)
            {
                // Recovered by listing the file as one that cannot race, with this message.
                return Broken(path, fileName, null, e.Message);
            }
            string name = Path.GetFileNameWithoutExtension(path);
            if (!string.Equals(name, data.Id, StringComparison.Ordinal))
                return Broken(path, fileName, data, $"파일 이름 '{name}' 과 트랙 id '{data.Id}' 가 다릅니다. 파일 이름을 <id>.json 으로 맞추세요.");
            if (!TrackDefinition.TryFromData(data, null, out TrackDefinition definition, out string error))
                return Broken(path, fileName, data, "트랙 검증 실패: " + error);
            bool verified = data.AuthorVerified && data.VerifiedHash == TrackHash.ToHex(TrackHash.Compute(data));
            return new Entry(fileName, data, definition, verified, "");
        }

        private static Entry Broken(string path, string fileName, TrackData data, string problem)
        {
            Debug.LogError($"CustomTrackFiles: {path} cannot race: {problem}");
            return new Entry(fileName, data, null, false, problem);
        }
    }
}
