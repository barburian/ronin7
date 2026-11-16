using System;
using System.IO;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>
    /// Atomic JSON persistence for the roguelike meta.json / run.json files.
    /// </summary>
    public static class SaveSystem
    {
        /// <summary>
        /// Null = default Path.Combine(Application.persistentDataPath, "saves").
        /// Tests point this at a temp dir (EditMode tests can't touch persistentDataPath safely).
        /// </summary>
        public static string DirectoryOverride;

        private static string Directory
        {
            get
            {
                if (DirectoryOverride != null)
                    return DirectoryOverride;
                return Path.Combine(Application.persistentDataPath, "saves");
            }
        }

        /// <summary>
        /// Path to the account-wide meta-progression file (Echoes, upgrades).
        /// See <see cref="MetaSaveData"/> / <c>MetaProgression.Save/Load</c>.
        /// </summary>
        internal static string MetaPath => Path.Combine(Directory, "meta.json");

        /// <summary>Mid-run autosave (<see cref="RunSnapshot"/>), beside meta.json.</summary>
        internal static string RunSnapshotPath => Path.Combine(Directory, "run.json");

        /// <summary>
        /// Atomically writes <paramref name="json"/> to <paramref name="path"/>: stage to a
        /// "<paramref name="path"/>.tmp" file in the same directory and flush it to disk, then swap
        /// it into place. A crash/power-loss mid-write leaves the previous file intact instead of
        /// truncating the only copy. Shared by <c>MetaProgression.Save</c> (<see cref="MetaPath"/>) and run snapshots so there is exactly one
        /// write-temp-then-move implementation in the project — callers are responsible for their
        /// own try/catch.
        /// </summary>
        internal static void WriteAtomic(string path, string json)
        {
            if (TrainingMode.Active)
            {
                Debug.LogWarning($"[Training] blocked save {Path.GetFileName(path)} (A17.8).");
                return;
            }
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                System.IO.Directory.CreateDirectory(dir);
            string tempPath = path + ".tmp";

            using (FileStream stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (StreamWriter writer = new StreamWriter(stream))
            {
                writer.Write(json);
                writer.Flush();
                stream.Flush(true);
            }

            // Keep the previous good copy as "<path>.bak" so a corrupt main file can still be recovered
            // by ReadJson. The first-ever write has nothing to back up yet.
            if (File.Exists(path))
                ReplaceWithBackup(tempPath, path, path + ".bak");
            else
                File.Move(tempPath, path);
        }

        /// <summary>
        /// <see cref="File.Replace(string,string,string)"/>, falling back to copy-then-delete where the
        /// platform's filesystem does not support it (BUG-25: unverified on Quest's scoped storage —
        /// the on-device check is still owed). The fallback is not atomic, but it keeps the .bak.
        /// </summary>
        private static void ReplaceWithBackup(string tempPath, string path, string backupPath)
        {
            try
            {
                File.Replace(tempPath, path, backupPath);
            }
            catch (Exception ex) when (ex is PlatformNotSupportedException || ex is IOException)
            {
                Debug.LogWarning($"SaveSystem: File.Replace failed ({ex.GetType().Name}); using copy fallback.");
                File.Copy(path, backupPath, overwrite: true);
                File.Copy(tempPath, path, overwrite: true);
                File.Delete(tempPath);
            }
        }

        /// <summary>
        /// Parses <paramref name="path"/> as JSON; if it is missing or unparseable, falls back to the
        /// "<paramref name="path"/>.bak" copy <see cref="WriteAtomic"/> keeps. Null when neither parses.
        /// Never throws. Shared by meta and run-snapshot loads so recovery lives in one place.
        /// </summary>
        internal static T ReadJson<T>(string path) where T : class
            => TryReadJson<T>(path) ?? TryReadJson<T>(path + ".bak");

        private static T TryReadJson<T>(string path) where T : class
        {
            if (!File.Exists(path)) return null;
            try
            {
                return JsonUtility.FromJson<T>(File.ReadAllText(path));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"SaveSystem: could not parse {Path.GetFileName(path)}: {ex.Message}");
                return null;
            }
        }

        /// <summary>Deletes a file written by <see cref="WriteAtomic"/> along with its .bak, so
        /// <see cref="ReadJson{T}"/> can't resurrect it.</summary>
        internal static void DeleteWithBackup(string path)
        {
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
        }
    }
}
