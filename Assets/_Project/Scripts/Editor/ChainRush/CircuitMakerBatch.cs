using System;
using System.IO;
using System.Text;
using ProtoHarness.ChainRush.Track;
using UnityEditor;
using UnityEngine;

namespace ProtoHarness.Editor.ChainRush
{
    // The Circuit Maker without its window (docs/PROPOSAL_CIRCUIT_MAKER.md 2-4): checks every track JSON in the custom
    // track folder and returns TrackReport's lines for each. It only reads, so an AI may call ValidateFolder through
    // Unity_RunCommand as a query (CLAUDE.md §0); a new file still needs AssetDatabase.Refresh only to be imported, not to
    // be read here (this reads the files from disk).
    public static class CircuitMakerBatch
    {
        [MenuItem("ProtoHarness/Chain Rush/커스텀 트랙 폴더 검증 (Validate Custom Tracks)")]
        private static void ValidateFromMenu()
        {
            string report = ValidateFolder();
            if (report.Contains("status: invalid") || report.Contains("status: draft") || report.Contains("launchReady: no"))
                Debug.LogWarning("CircuitMakerBatch: some custom tracks cannot race yet.\n" + report);
            else Debug.Log("CircuitMakerBatch: custom tracks checked.\n" + report);
        }

        // One block per file, "file: <path>" then TrackReport.Describe's lines, in file name order.
        public static string ValidateFolder()
        {
            string[] files = TrackFiles();
            var report = new StringBuilder();
            report.Append("folder: ").Append(TrackReport.CustomTracksFolder).Append('\n');
            report.Append("files: ").Append(files.Length).Append('\n');
            foreach (string file in files)
            {
                report.Append('\n').Append("file: ").Append(file.Replace('\\', '/')).Append('\n');
                report.Append(TrackReport.Describe(File.ReadAllText(file)));
            }
            return report.ToString();
        }

        // The track files, sorted; a missing folder is an error, not an empty list.
        public static string[] TrackFiles()
        {
            if (!Directory.Exists(TrackReport.CustomTracksFolder))
                throw new DirectoryNotFoundException($"CircuitMakerBatch: there is no folder {TrackReport.CustomTracksFolder}.");
            string[] files = Directory.GetFiles(TrackReport.CustomTracksFolder, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            return files;
        }
    }
}
