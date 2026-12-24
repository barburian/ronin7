using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>One finished run, as a single JSON line in <c>runlog.jsonl</c>.</summary>
    [Serializable]
    public struct RunLogEntry
    {
        public string utc;
        public uint seed;
        public bool won;
        public int depth;
        public int kills;
        public int boons;
        public int echoes;
        public float seconds;
        public string[] boonIds;
        public string deathBy;
        public string build;
        // P4-00a / BUG-41 (append-only): old lines simply lack these. evt: "start" | "end" (empty on old lines).
        public string evt;
        public string outcome;      // "won" | "died" | "abandoned" (end lines)
        public int sector;          // run position of the sector the run ended in (0-based)
        public string sectorId;     // P13: which sector that was (SectorId name)
        public int elites;          // elite spawns
        public int resistedHits;
        public int weaknessHits;
        public string[] spawnCounts; // "Archetype:n"
        public string[] killCounts;  // "Archetype:n"
        public string[] affixCounts; // "Volatile:n"
        public string[] boonOffers;  // one per boon pick screen: "offeredA,offeredB,offeredC>picked" (picked empty = none)
        public int[] path;           // P5-08 (append-only): node ids walked, start..end (end lines; the boot map table reads it)
        public bool assisted;        // P6-03 (append-only): an assist (damage taken < 100% or enemy cooldown > x1) was on at any point
        public int hitsTaken;        // P9-03 (append-only): PlayerHits this run (A15.12); old lines read 0
        public string difficulty;    // R13 (append-only): "Easy" | "Normal" | "Hard"; old lines are empty (played as Normal)
        public string[] sectors;     // 0.18.3 (append-only): every sector the run entered, in order (SectorId names)
        // B6-2 (append-only): the two hit counters per weakness kind, "Recovery:12"; "Guard" = blocked by a raised guard, no weakness to find
        public string[] weakByKind;
        public string[] resistedByKind;
    }

    /// <summary>P4-00a: per-run counters behind the extra <see cref="RunLogEntry"/> fields. Reset at run start.</summary>
    public static class RunTally
    {
        private static readonly Dictionary<string, int> spawns = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> kills = new Dictionary<string, int>();
        private static readonly List<string> offers = new List<string>();
        private static readonly Dictionary<string, int> affixes = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> weakKinds = new Dictionary<string, int>();
        private static readonly Dictionary<string, int> resistedKinds = new Dictionary<string, int>();
        public static int Elites, Resisted, Exploited;
        /// <summary>P6-03: sticks once any assist was on during the run, even if the player turns it off again.</summary>
        public static bool Assisted;

        public static void Reset()
        {
            spawns.Clear(); kills.Clear(); weakKinds.Clear(); resistedKinds.Clear(); affixes.Clear(); RoomAffixes.Clear(); offers.Clear();
            Elites = Resisted = Exploited = 0;
            Assisted = false;
        }

        /// <summary>Called at run start, on each node entry and at run end.</summary>
        public static void SampleAssist() => Assisted |= AccessibilityOptions.IsAssisted(GameSettings.Active);

        public static void NoteSpawn(string archetype, bool elite = false)
        {
            Bump(spawns, archetype);
            if (elite) Elites++;
        }

        public static void NoteOffer(IEnumerable<string> offeredIds, string pickedId) =>
            offers.Add(string.Join(",", offeredIds) + ">" + pickedId);

        public static string[] Offers() => offers.ToArray();

        /// <summary>B5: the elite affixes of the room being fought (the run-wide counts go to the log).</summary>
        public static readonly HashSet<string> RoomAffixes = new HashSet<string>();
        private static int affixNode = -1;

        public static void NoteAffix(string affix)
        {
            if (affixNode != RunState.NodeIndex) RoomAffixes.Clear();
            affixNode = RunState.NodeIndex;
            RoomAffixes.Add(affix);
            Bump(affixes, affix);
        }

        /// <summary>Counts only archetypes that were spawned this run, so the player, allies and props are ignored.</summary>
        public static void NoteKill(string archetype)
        {
            if (spawns.ContainsKey(archetype)) Bump(kills, archetype);
        }

        public static void NoteWeak(string kind) { Exploited++; Bump(weakKinds, kind); }
        public static void NoteResisted(string kind) { Resisted++; Bump(resistedKinds, kind); }
        public static string[] WeakByKind() => Format(weakKinds);
        public static string[] ResistedByKind() => Format(resistedKinds);

        public static string[] Spawns() => Format(spawns);
        public static string[] Kills() => Format(kills);
        public static string[] Affixes() => Format(affixes);

        private static void Bump(Dictionary<string, int> d, string key)
        {
            d.TryGetValue(key, out int n);
            d[key] = n + 1;
        }

        private static string[] Format(Dictionary<string, int> d)
        {
            var list = new List<string>(d.Count);
            foreach (var kv in d) list.Add(kv.Key + ":" + kv.Value);
            list.Sort(StringComparer.Ordinal);
            return list.ToArray();
        }
    }

    /// <summary>
    /// P0-11: local run telemetry. Every finished run (all builds) appends one line to
    /// <c>persistentDataPath/runlog.jsonl</c>; nothing leaves the device. On Quest, pull it with
    /// <c>adb pull /sdcard/Android/data/&lt;package&gt;/files/runlog.jsonl</c>.
    /// </summary>
    public static class RunLog
    {
        public const string FileName = "runlog.jsonl";
        public const string AbandonedMarker = "abandoned";

        /// <summary>Pure: an abandon is told apart from a death by the deathBy marker AbandonRun sets.</summary>
        public static string Outcome(bool won, string deathBy) =>
            won ? "won" : deathBy == AbandonedMarker ? AbandonedMarker : "died";

        /// <summary>Null = <see cref="Application.persistentDataPath"/>. Tests point this at a temp dir.</summary>
        internal static string DirectoryOverride;

        public static string FilePath => Path.Combine(DirectoryOverride ?? Application.persistentDataPath, FileName);

        public static void Append(RunLogEntry entry)
        {
            try
            {
                File.AppendAllText(FilePath, ToLine(entry));
            }
            catch (Exception ex)
            {
                // Telemetry must never break a run's end.
                Debug.LogWarning($"[RunLog] Could not append to {FileName}: {ex.Message}");
            }
        }

        /// <summary>Compact JSON plus one newline. JsonUtility escapes any newline inside a string, so
        /// a line is always exactly one record. Pure. P0-11 test seam.</summary>
        internal static string ToLine(RunLogEntry entry) => JsonUtility.ToJson(entry) + "\n";
    }
}
