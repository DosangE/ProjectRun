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
    // Maker exports); the test fixtures that open the lobby give it their own folder (LobbyMenu.DefaultCustomTracks), as
    // GhostFiles does — the Explicit benches and probes do not. A file that cannot race is not skipped: List returns it
    // with its problem, logged, and the lobby shows it locked with that problem (Q3-a). That includes a track the race
    // scene would refuse (TrackReport.IsLaunchReady: its anchors must fit the scene's pool). A track races under its
    // record key (TrackHash.CustomKey), so its records and ghosts are its own and start over when it changes (D5).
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
        public const string SignatureExtension = ".sig";
        public const int MaxJsonBytes = 1024 * 1024;
        private const string SignDomain = "PH.CustomTrack.v1";

        private enum SignatureStatus
        {
            Valid,
            Missing,
            Invalid,
        }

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

        // Writes the track as <id>.json and its HMAC signature as <id>.json.sig, replacing ones of the same id, and
        // returns the JSON path. Both serialize once from the same byte[] and go through temporary files first so a
        // failed write never leaves a mismatched verified track behind (docs/PROPOSAL_SECURITY_2.md 2-3). An id that
        // differs from a listed file's name only in case is refused: on a case-blind file system the old name would stay
        // and List would then refuse the file for not matching its id.
        public string Save(TrackData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            string path = PathOf(data.Id);
            string fileName = data.Id + Extension;
            Directory.CreateDirectory(folder);
            foreach (string existing in Directory.GetFiles(folder, "*" + Extension))
            {
                string name = Path.GetFileName(existing);
                if (string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase) && !string.Equals(name, fileName, StringComparison.Ordinal))
                    throw new InvalidOperationException($"CustomTrackFiles: '{name}' is already there; the id '{data.Id}' differs from it only in case. Use the same id or another one.");
            }
            byte[] jsonBytes = new UTF8Encoding(false).GetBytes(TrackCodec.ToJson(data));
            if (jsonBytes.Length > MaxJsonBytes)
                throw new InvalidOperationException($"CustomTrackFiles: '{fileName}' is {jsonBytes.Length} bytes, over the {MaxJsonBytes}-byte limit; the previous file was left unchanged.");
            byte[] signature = Sign(fileName, jsonBytes);
            WriteAtomic(path, jsonBytes);
            WriteAtomic(path + SignatureExtension, signature);
            return path;
        }

        public void Delete(string id)
        {
            string path = PathOf(id);
            if (File.Exists(path)) File.Delete(path);
            string sigPath = path + SignatureExtension;
            if (File.Exists(sigPath)) File.Delete(sigPath);
        }

        // Deletes an exact listed *.json file (and its .sig companion) inside this folder (never by embedded id, so a
        // mismatched file name cannot erase another track). Rejects any path separator or traversal outside the folder.
        public void DeleteFile(string fileName)
        {
            if (string.IsNullOrEmpty(fileName))
                throw new ArgumentException("CustomTrackFiles: a file name is required.", nameof(fileName));
            if (!fileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal) ||
                fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                fileName.Contains(".."))
                throw new ArgumentException($"CustomTrackFiles: '{fileName}' is not a valid track file name.", nameof(fileName));
            string fullFolder = Path.GetFullPath(folder);
            string prefix = fullFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(Path.Combine(fullFolder, fileName));
            if (!fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"CustomTrackFiles: '{fileName}' resolves outside the tracks folder.", nameof(fileName));
            if (File.Exists(fullPath)) File.Delete(fullPath);
            string fullSigPath = fullPath + SignatureExtension;
            if (File.Exists(fullSigPath)) File.Delete(fullSigPath);
        }

        // Returns the existing file name in this folder that matches <id>.json (case-insensitively), or empty if none.
        public string FindFileNameForId(string id)
        {
            TrackData.CheckId(id);
            if (!Directory.Exists(folder)) return "";
            string wanted = id + Extension;
            foreach (string existing in Directory.GetFiles(folder, "*" + Extension))
            {
                string name = Path.GetFileName(existing);
                if (string.Equals(name, wanted, StringComparison.OrdinalIgnoreCase)) return name;
            }
            return "";
        }

        public string PathOf(string id)
        {
            TrackData.CheckId(id);
            return Path.Combine(folder, id + Extension);
        }

        private static Entry Read(string path)
        {
            string fileName = Path.GetFileName(path);
            byte[] jsonBytes;
            TrackData data;
            try
            {
                jsonBytes = ReadBoundedBytes(path, MaxJsonBytes, out bool exceeded);
                if (exceeded)
                    return Broken(path, fileName, null, $"파일 크기가 상한({MaxJsonBytes}바이트)을 넘습니다.");
                using var reader = new StreamReader(new MemoryStream(jsonBytes, false), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                data = TrackCodec.ParseJson(reader.ReadToEnd());
            }
            catch (Exception e) when (e is InvalidDataException || e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            {
                // Recovered by listing the file as one that cannot race, with this message.
                return Broken(path, fileName, null, e.Message);
            }
            SignatureStatus sigStatus = VerifySignature(path + SignatureExtension, fileName, jsonBytes, out string sigError);
            bool claimedVerified = data.AuthorVerified;
            // Clear author verification before any Broken/normal return when the signature did not check out, so opening
            // even a locked unsigned draft in the maker and re-saving it can never launder a forged verified flag.
            if (sigStatus != SignatureStatus.Valid)
            {
                data.AuthorVerified = false;
                data.VerifiedHash = "";
            }
            string name = Path.GetFileNameWithoutExtension(path);
            if (!string.Equals(name, data.Id, StringComparison.Ordinal))
                return Broken(path, fileName, data, $"파일 이름 '{name}' 과 트랙 id '{data.Id}' 가 다릅니다. 파일 이름을 <id>.json 으로 맞추세요.");
            if (!TrackDefinition.TryFromData(data, null, out TrackDefinition definition, out string error))
                return Broken(path, fileName, data, "트랙 검증 실패: " + error);
            if (!TrackReport.IsLaunchReady(definition, out string reason))
            {
                Release(definition);
                return Broken(path, fileName, data, "레이스 씬이 받지 않는 트랙: " + reason);
            }
            if (sigStatus == SignatureStatus.Missing && claimedVerified)
                Debug.LogError($"CustomTrackFiles: {path} has no signature; raced as unverified until the maker saves it again.");
            else if (sigStatus == SignatureStatus.Invalid)
                Debug.LogError($"CustomTrackFiles: {path} {sigError}; raced as unverified until the maker saves it again.");
            bool verified = sigStatus == SignatureStatus.Valid && data.AuthorVerified && data.VerifiedHash == TrackHash.ToHex(TrackHash.Compute(data));
            return new Entry(fileName, data, definition, verified, "");
        }

        private static byte[] Sign(string fileName, byte[] jsonBytes)
        {
            using var stream = new MemoryStream(8 + fileName.Length + jsonBytes.Length);
            using (var writer = new BinaryWriter(stream, new UTF8Encoding(false), true))
            {
                RecordIntegrity.WriteString(writer, fileName);
                writer.Write(jsonBytes);
            }
            return RecordIntegrity.ComputeTag(SignDomain, stream.ToArray());
        }

        private static SignatureStatus VerifySignature(string sigPath, string fileName, byte[] jsonBytes, out string error)
        {
            error = "";
            byte[] stored;
            bool exceeded;
            try
            {
                stored = ReadBoundedBytes(sigPath, RecordIntegrity.TagBytes, out exceeded);
            }
            catch (FileNotFoundException)
            {
                return SignatureStatus.Missing;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Recovered by downgrading this track to unverified; the caller logs the message loudly.
                error = $"could not read its signature ({e.Message})";
                return SignatureStatus.Invalid;
            }
            if (exceeded || stored.Length != RecordIntegrity.TagBytes)
            {
                error = $"has a signature that is not {RecordIntegrity.TagBytes} bytes";
                return SignatureStatus.Invalid;
            }
            if (!RecordIntegrity.EqualsConstantTime(Sign(fileName, jsonBytes), stored))
            {
                error = "does not match its signature";
                return SignatureStatus.Invalid;
            }
            return SignatureStatus.Valid;
        }

        // Reads a file through a single open stream up to maxBytes (reads at most maxBytes + 1 to detect overflow with no
        // separate FileInfo.Length TOCTOU check and no unbounded allocation on huge external files).
        private static byte[] ReadBoundedBytes(string path, int maxBytes, out bool exceeded)
        {
            exceeded = false;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var buffer = new MemoryStream();
            var chunk = new byte[Math.Min(8192, maxBytes + 1)];
            int total = 0;
            while (true)
            {
                int want = Math.Min(chunk.Length, (maxBytes + 1) - total);
                int read = stream.Read(chunk, 0, want);
                if (read == 0) break;
                total += read;
                if (total > maxBytes)
                {
                    exceeded = true;
                    return null;
                }
                buffer.Write(chunk, 0, read);
            }
            return buffer.ToArray();
        }

        private static void WriteAtomic(string path, byte[] bytes)
        {
            string temp = path + ".tmp";
            try
            {
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        // Frees a track made here that will not race: Destroy in play mode, DestroyImmediate in the editor's tests.
        public static void Release(TrackDefinition definition)
        {
            if (definition == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(definition);
            else UnityEngine.Object.DestroyImmediate(definition);
        }

        private static Entry Broken(string path, string fileName, TrackData data, string problem)
        {
            Debug.LogError($"CustomTrackFiles: {path} cannot race: {problem}");
            return new Entry(fileName, data, null, false, problem);
        }
    }
}
