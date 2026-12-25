using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>One achievement. <see cref="Id"/> is saved and will be the store id: never rename.</summary>
    public sealed class Achievement
    {
        public readonly string Id, Group, Name, Text;
        public readonly int Target;
        private readonly Func<int> progress;

        internal Achievement(string id, string group, string name, string text, int target, Func<int> progress)
        { Id = id; Group = group; Name = name; Text = text; Target = target; this.progress = progress; }

        public bool Unlocked => Achievements.IsUnlocked(Id);
        public int Progress => Unlocked ? Target : Mathf.Clamp(progress(), 0, Target);
    }

    /// <summary>
    /// B5: the 24 achievements, badges only. Conditions read <see cref="MetaProgression"/> where the save already knows the answer
    /// (so past runs count) and the counts and marks below otherwise. Saved with meta.json; what happens in a run is reported by
    /// Ronin7.Flow.AchievementTracker.
    /// </summary>
    public static class Achievements
    {
        // Saved keys: never rename.
        public const string Kills = "kills", ShotsReturned = "shots_returned", Treasures = "treasures", BestParries = "best_parries";
        public const string Room = "room", CleanRoom = "clean_room", CleanBoss = "clean_boss", OwnShot = "own_shot",
            NormalWin = "win_normal", HardWin = "win_hard", FewHitsWin = "win_few_hits";

        public const int FewHits = MetaProgression.WhipMaxHits;

        public static string SectorMark(SectorId s) => "sector." + s;
        public static string BossMark(SectorId s) => "boss." + s;
        public static string EliteMark(string affix) => "elite." + affix;
        public static string SkillMark(string skillId) => "skill." + skillId;
        public static string WeaponMark(string weaponId) => "win." + weaponId;

        /// <summary>N8: what the encyclopedia knows. Saved for good, so these keys never change: definition, weapon and kit names.</summary>
        public const string MetPrefix = "met.";
        public static string MetEnemyMark(string definition) => MetPrefix + "enemy." + definition;
        public static string MetWeaponMark(string weaponId) => MetPrefix + "weapon." + weaponId;
        public static string MetKitMark(string kit) => MetPrefix + "kit." + kit;
        public static bool IsMarked(string mark) => marks.Contains(mark);
        public static List<string> MarksWith(string prefix)
        {
            var found = new List<string>();
            foreach (string m in marks) if (m.StartsWith(prefix, StringComparison.Ordinal)) found.Add(m);
            return found;
        }

        private static readonly Dictionary<string, int> counts = new();
        private static readonly HashSet<string> marks = new();
        private static readonly List<string> unlocked = new();
        private static readonly List<Achievement> fresh = new();

        /// <summary>Something here is not in meta.json yet. Written at the moments the game saves, never per kill.</summary>
        public static bool Dirty { get; private set; }

        /// <summary>Unlocked but not announced yet.</summary>
        public static IReadOnlyList<Achievement> Fresh => fresh;
        public static void ClearFresh() => fresh.Clear();

        public static bool IsUnlocked(string id) => unlocked.Contains(id);
        public static int UnlockedCount { get { int n = 0; foreach (var a in All) if (a.Unlocked) n++; return n; } }

        private static int Count(string key) => counts.TryGetValue(key, out int n) ? n : 0;
        private static int Marked(string mark) => marks.Contains(mark) ? 1 : 0;
        private static int MarkedAny(string prefix)
        {
            int n = 0;
            foreach (string m in marks) if (m.StartsWith(prefix, StringComparison.Ordinal)) n++;
            return n;
        }
        private static int Skills(params string[] weapons) // the Whip is COMING SOON, so its two never count
        {
            int n = 0;
            foreach (string w in weapons) foreach (string s in SkillTable.ForWeapon(w)) n += Marked(SkillMark(s));
            return n;
        }
        private static int If(bool b) => b ? 1 : 0;

        public static readonly IReadOnlyList<Achievement> All = new[]
        {
            new Achievement("first_room", "PROGRESS", "FIRST STEPS", "Clear your first room", 1, () => Mathf.Max(MetaProgression.BestDepth, Marked(Room))),
            new Achievement("first_boss", "PROGRESS", "BOSS DOWN", "Beat your first boss", 1, () => Mathf.Max(If(MetaProgression.BestDepth >= RunMapGenerator.NodesPerSector), MarkedAny("boss."))),
            new Achievement("first_win", "PROGRESS", "FRACTURE CLOSED", "Win a run", 1, () => MetaProgression.RunsWon),
            new Achievement("win_5", "PROGRESS", "FIVE TIMES OVER", "Win 5 runs", 5, () => MetaProgression.RunsWon),
            new Achievement("win_normal", "PROGRESS", "THE INTENDED FIGHT", "Win a run on Normal or Hard", 1, () => Mathf.Max(If(MetaProgression.BestHits >= 0), Marked(NormalWin))), // BEST is only kept on Normal and up
            new Achievement("win_hard", "PROGRESS", "HARD WAY HOME", "Win a run on Hard", 1, () => Marked(HardWin)),

            new Achievement("parries_10", "SKILL", "PERFECT TEN", "10 perfect parries in one run", 10, () => Count(BestParries)),
            new Achievement("clean_room", "SKILL", "UNTOUCHED", "Clear a fight room without being hit", 1, () => Marked(CleanRoom)),
            new Achievement("clean_boss", "SKILL", "FLAWLESS DUEL", "Beat a boss without being hit", 1, () => Marked(CleanBoss)),
            new Achievement("win_3_hits", "SKILL", "THREE SCRATCHES", "Win a run with 3 hits or fewer", 1, () => Mathf.Max(If(MetaProgression.BestHits >= 0 && MetaProgression.BestHits <= FewHits), Marked(FewHitsWin))),
            new Achievement("return_25", "SKILL", "RETURN TO SENDER", "Hit 25 shots back", 25, () => Count(ShotsReturned)),
            new Achievement("own_shot", "SKILL", "TASTE OF YOUR OWN", "Kill a shooter with its own shot", 1, () => Marked(OwnShot)),

            // Past wins do not say which weapon, but the other two are only sold after a win: the first one was the Katana's.
            new Achievement("win_katana", "WEAPONS", "WAY OF THE KATANA", "Win a run with the Katana", 1, () => Mathf.Max(MetaProgression.RunsWon, Marked(WeaponMark(WeaponId.Katana)))),
            new Achievement("win_twin", "WEAPONS", "TWO HEAVENS", "Win a run with the Double Katana", 1, () => Marked(WeaponMark(WeaponId.TwinWakizashi))),
            new Achievement("win_polearm", "WEAPONS", "REACH AND WALL", "Win a run with the Polearm + Shield", 1, () => Marked(WeaponMark(WeaponId.PolearmShield))),
            new Achievement("all_skills", "WEAPONS", "FULL REPERTOIRE", "Use every active skill once", 6, () => Skills(WeaponId.Katana, WeaponId.TwinWakizashi, WeaponId.PolearmShield)),

            new Achievement("all_sectors", "WORLD", "CARTOGRAPHER", "Visit all 9 sectors", 9, () => MarkedAny("sector.")),
            new Achievement("all_bosses", "WORLD", "NINE HEADS", "Beat all 9 bosses", 9, () => MarkedAny("boss.")),
            new Achievement("all_elites", "WORLD", "ELITE HUNTER", "Beat all 5 elite types", 5, () => MarkedAny("elite.")),
            new Achievement("treasures_10", "WORLD", "GIFTS OF THE FRACTURE", "Open 10 treasures", 10, () => Count(Treasures)),

            new Achievement("first_relic", "COLLECTION", "KEEPSAKE", "Buy a relic", 1, () => MetaProgression.RelicsOwned),
            new Achievement("full_relics", "COLLECTION", "FULLY LADEN", "Fill all 3 relic slots", RelicTable.MaxEquipped, () => MetaProgression.EquippedRelics.Count),
            new Achievement("all_weapons", "COLLECTION", "ARMORY COMPLETE", "Own every weapon on sale", 2, () => If(MetaProgression.OwnsWeapon(WeaponId.TwinWakizashi)) + If(MetaProgression.OwnsWeapon(WeaponId.PolearmShield))),
            new Achievement("kills_500", "COLLECTION", "FIVE HUNDRED", "Defeat 500 enemies", 500, () => Count(Kills)),
        };

        public static void Add(string count) => Raise(count, Count(count) + 1);

        /// <summary>Keeps the higher of the two.</summary>
        public static void Raise(string count, int value)
        {
            if (value <= Count(count)) return;
            counts[count] = value;
            Dirty = true;
            Check();
        }

        public static void Mark(string mark)
        {
            if (!marks.Add(mark)) return;
            Dirty = true;
            Check();
        }

        /// <summary>Unlocks whatever is reached now. An unlock is for good, also if a relic comes off again.</summary>
        internal static void Check()
        {
            foreach (var a in All)
            {
                if (a.Unlocked || a.Progress < a.Target) continue;
                unlocked.Add(a.Id);
                fresh.Add(a);
                Dirty = true;
            }
        }

        internal static void ApplyFrom(MetaSaveData data)
        {
            Reset();
            if (data.achievements != null)
                foreach (string id in data.achievements) if (!string.IsNullOrEmpty(id) && !unlocked.Contains(id)) unlocked.Add(id);
            if (data.achievementMarks != null)
                foreach (string m in data.achievementMarks) if (!string.IsNullOrEmpty(m)) marks.Add(m);
            if (data.achievementCounts != null)
                foreach (var c in data.achievementCounts) if (c != null && !string.IsNullOrEmpty(c.id)) counts[c.id] = Mathf.Max(0, c.level);
            Check(); // past runs count
        }

        internal static void WriteTo(MetaSaveData data)
        {
            data.achievements = new List<string>(unlocked);
            data.achievementMarks = new List<string>(marks);
            data.achievementMarks.Sort(StringComparer.Ordinal);
            data.achievementCounts = new List<MetaUpgradeEntry>();
            foreach (var c in counts) data.achievementCounts.Add(new MetaUpgradeEntry { id = c.Key, level = c.Value });
            data.achievementCounts.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
        }

        internal static void Saved() => Dirty = false;

        internal static void Reset()
        {
            counts.Clear();
            marks.Clear();
            unlocked.Clear();
            fresh.Clear();
            Dirty = false;
        }
    }
}
