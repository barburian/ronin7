using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.Flow;
using Ronin7.World;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ronin7.Tests.EditMode
{
    /// <summary>B5: every achievement just below and at its condition, through the real events; saving, past runs, what must not count.</summary>
    public class AchievementTests
    {
        private string dir;
        private static readonly List<GameObject> spawned = new();
        private static GameObject player, enemy;

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            RunState.Reset();
            RunTally.Reset();
            MetaProgression.ResetForTests();
            dir = TempSaveDir.Create();
            MetaProgression.Load();
            AchievementTracker.Init();
            AchievementTracker.CountInEditor = true;
            player = New("player");
            enemy = New("enemy");
            enemy.AddComponent<Enemy>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawned) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            spawned.Clear();
            AchievementTracker.CountInEditor = false;
            TrainingMode.Active = false;
            EventBus.Clear();
            RunState.Reset();
            RunTally.Reset();
            MetaProgression.ResetForTests();
            TempSaveDir.Delete(dir);
        }

        private static GameObject New(string name) { var go = new GameObject(name); spawned.Add(go); return go; }

        // ---- the events a run publishes ----

        private static void Begin(uint seed = 1, string weapon = WeaponId.Katana, DifficultyMode mode = DifficultyMode.Easy)
        {
            RunState.Reset();
            if (weapon != WeaponId.Katana) MetaProgression.UnlockWeapon(weapon);
            MetaProgression.TrySelectLoadout(weapon);
            MetaProgression.SelectDifficulty(mode);
            RunState.Begin(seed);
            Assert.AreEqual(weapon, RunState.LoadoutId);
            Assert.AreEqual(mode, RunState.Difficulty);
            EventBus.Publish(new RunStarted(seed));
        }

        private static void Enter() => EventBus.Publish(new RunNodeEntered(RunState.CurrentSector, RunState.CurrentNode.Kind));
        private static void Clear() => EventBus.Publish(new RoomCleared(RunState.NodeIndex));
        private static void Hit() => RunState.NoteHitTaken(); // what RunDirector does on PlayerHit
        private static void Win(int hits = 9) { for (int i = 0; i < hits; i++) Hit(); EventBus.Publish(new RunEnded(15, true)); }
        private static void Times(int n, Action a) { for (int i = 0; i < n; i++) a(); }
        private static void Kill(GameObject killer = null) => EventBus.Publish(new EntityDied(enemy, killer != null ? killer : player));
        private static void Parry() => EventBus.Publish(new PerfectParry(Vector3.zero, null, 1f));
        private static void Skill(string id) => EventBus.Publish(new AbilityActivated(id));

        /// <summary>Walks a run to its first room of this kind; false when the seed's map has none on the way.</summary>
        private static bool WalkTo(RoomKind kind, uint seed)
        {
            Begin(seed);
            while (RunState.CurrentNode.Kind != kind)
            {
                if (RunState.NextChoices.Count == 0) return false;
                int next = RunState.NextChoices.FirstOrDefault(id => RunState.Map[id].Kind == kind);
                RunState.Advance(next != 0 ? next : RunState.NextChoices[0]);
            }
            return true;
        }

        private static void ClearBoss(bool clean) { WalkTo(RoomKind.Boss, 1); Enter(); if (!clean) Hit(); Clear(); }

        /// <summary>Beats the first boss of ever new runs until <paramref name="n"/> different sectors were done: all nine can really be drawn.</summary>
        private static void BeatBosses(int n)
        {
            var seen = new HashSet<SectorId>();
            for (uint seed = 1; seen.Count < n; seed++)
            {
                Assert.Less(seed, 500u);
                if (!seen.Add(SectorDraw.Start(seed))) continue;
                WalkTo(RoomKind.Boss, seed);
                Enter();
                Clear();
            }
        }

        private static void ClearElites(int n)
        {
            var seen = new HashSet<EliteAffix>();
            for (uint seed = 1; seen.Count < n; seed++)
            {
                Assert.Less(seed, 5000u);
                if (!WalkTo(RoomKind.Elite, seed)) continue;
                RunRng rng = EliteAffixes.Stream(seed, RunState.NodeIndex);
                EliteAffix[] drawn = EliteAffixes.Pick(RunState.CurrentNode.Sector, ref rng);
                if (seen.Union(drawn).Count() > n) continue;
                Enter();
                foreach (var a in drawn) { seen.Add(a); RunTally.NoteAffix(a.ToString()); }
                Clear();
            }
        }

        private static readonly string[] ActiveSkills =
        {
            SkillTable.ChargedSlash, SkillTable.BladeThrow, SkillTable.KiaiPalm, SkillTable.SpiritBlade, SkillTable.ChainHook, SkillTable.ShieldBashWave,
        };

        private static void BuyRelics(int n)
        {
            MetaProgression.AddEchoes(100000);
            Times(n, () => Assert.IsTrue(MetaProgression.TryBuyRelic(RelicTable.All.First(r => MetaProgression.RelicOffered(r.Id) && !MetaProgression.IsRelicOwned(r.Id)).Id)));
        }

        private static void EndRun(int depth, bool won, int hits = -1, DifficultyMode mode = DifficultyMode.Normal)
        {
            MetaProgression.NoteRunEnded(depth, won, hits, mode);
            MetaProgression.Save();
        }

        private static void OwnShot(GameObject shooter, GameObject victim)
        {
            victim.AddComponent<BoxCollider>();
            var h = victim.GetComponent<Health>() != null ? victim.GetComponent<Health>() : victim.AddComponent<Health>();
            h.Configure(1f);
            var go = New("bolt");
            var bolt = go.AddComponent<Projectile>();
            var f = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(Projectile).GetField("owner", f).SetValue(bolt, shooter);
            typeof(Projectile).GetField("damage", f).SetValue(bolt, 50f);
            bolt.Reflect(player);
            typeof(Projectile).GetMethod("Hurt", f).Invoke(bolt, new object[] { h, Vector3.zero, Vector3.forward });
            Assert.IsFalse(h.IsAlive);
        }

        private static GameObject OtherEnemy() { var go = New("other"); go.AddComponent<Enemy>(); return go; }

        /// <summary>id, what is not enough, what is.</summary>
        private static readonly (string id, Action below, Action reach)[] Cases =
        {
            ("first_room", () => { Begin(); Enter(); }, Clear),
            ("first_boss", () => { Begin(); Enter(); Clear(); }, () => ClearBoss(false)),
            ("first_win", () => EndRun(14, false), () => EndRun(15, true)),
            ("win_5", () => Times(4, () => EndRun(15, true)), () => EndRun(15, true)),
            ("win_normal", () => { Begin(); Win(); }, () => { Begin(1, WeaponId.Katana, DifficultyMode.Normal); Win(); }),
            ("win_hard", () => { Begin(1, WeaponId.Katana, DifficultyMode.Normal); Win(); }, () => { Begin(1, WeaponId.Katana, DifficultyMode.Hard); Win(); }),
            ("parries_10", () => { Begin(); Times(9, Parry); Begin(2); Times(9, Parry); }, Parry),
            ("clean_room", () => { Begin(); Hit(); Enter(); Hit(); Clear(); }, () => { Begin(2); Hit(); Enter(); Clear(); }), // a hit in an earlier room does not matter
            ("clean_boss", () => { Begin(); Enter(); Clear(); ClearBoss(false); }, () => ClearBoss(true)),
            ("win_3_hits", () => { Begin(); Win(4); }, () => { Begin(); Win(3); }),
            ("return_25", () => { Begin(); Times(24, () => EventBus.Publish(new ShotReflected())); }, () => EventBus.Publish(new ShotReflected())),
            ("own_shot", () => { Begin(); Kill(); OwnShot(enemy, OtherEnemy()); }, () => OwnShot(enemy, enemy)),
            ("win_katana", () => { Begin(1, WeaponId.TwinWakizashi); Win(); }, () => { Begin(); Win(); }),
            ("win_twin", () => { Begin(); Win(); }, () => { Begin(1, WeaponId.TwinWakizashi); Win(); }),
            ("win_polearm", () => { Begin(); Win(); }, () => { Begin(1, WeaponId.PolearmShield); Win(); }),
            ("all_skills", () => { Begin(); foreach (string s in ActiveSkills.Skip(1)) Times(2, () => Skill(s)); Skill(SkillTable.RapidLash); Skill(SkillTable.ElementImbue); }, () => Skill(ActiveSkills[0])),
            ("all_sectors", () => { Begin(); for (int i = 0; i < 8; i++) EventBus.Publish(new RunNodeEntered((SectorId)i, RoomKind.Combat)); }, () => EventBus.Publish(new RunNodeEntered((SectorId)8, RoomKind.Combat))),
            ("all_bosses", () => BeatBosses(8), () => BeatBosses(9)),
            ("all_elites", () => ClearElites(4), () => ClearElites(5)),
            ("treasures_10", () => { Begin(); Times(9, () => EventBus.Publish(new TreasureOpened(Vector3.zero, Color.white))); }, () => EventBus.Publish(new TreasureOpened(Vector3.zero, Color.white))),
            ("first_relic", () => MetaProgression.Save(), () => BuyRelics(1)),
            ("full_relics", () => BuyRelics(2), () => BuyRelics(1)),
            ("all_weapons", () => { MetaProgression.UnlockWeapon(WeaponId.TwinWakizashi); MetaProgression.Save(); }, () => { MetaProgression.UnlockWeapon(WeaponId.PolearmShield); MetaProgression.Save(); }),
            ("kills_500", () => { Begin(); Times(499, () => Kill()); }, () => Kill()),
        };

        private static IEnumerable<string> Ids => Cases.Select(c => c.id);

        [Test]
        public void Unlocks_AtTheCondition_NotBefore([ValueSource(nameof(Ids))] string id)
        {
            var c = Cases.First(x => x.id == id);
            c.below();
            Assert.IsFalse(Achievements.IsUnlocked(id), "just below");
            c.reach();
            Assert.IsTrue(Achievements.IsUnlocked(id), "reached");
            Assert.AreEqual(1, Achievements.Fresh.Count(a => a.Id == id), "announced once");
        }

        /// <summary>These ids are in players' saves and will be the store ids. A new one may be added; none may change or go.</summary>
        [Test]
        public void Ids_NeverChange()
        {
            CollectionAssert.AreEqual(new[]
            {
                "first_room", "first_boss", "first_win", "win_5", "win_normal", "win_hard",
                "parries_10", "clean_room", "clean_boss", "win_3_hits", "return_25", "own_shot",
                "win_katana", "win_twin", "win_polearm", "all_skills",
                "all_sectors", "all_bosses", "all_elites", "treasures_10",
                "first_relic", "full_relics", "all_weapons", "kills_500",
            }, Achievements.All.Select(a => a.Id).ToArray());
            CollectionAssert.AreEquivalent(Achievements.All.Select(a => a.Id), Ids, "every achievement has a case above");
        }

        /// <summary>The saved marks are built from these names.</summary>
        [Test]
        public void SavedNames_NeverChange_AndTargetsMatchTheGame()
        {
            CollectionAssert.AreEqual(new[] { "Rust", "Program", "SilentGarden", "IronDojo", "BoneCanyon", "NinefoldMines", "Velorum", "Tide", "ObsidianThrone" }, Enum.GetNames(typeof(SectorId)));
            CollectionAssert.AreEqual(new[] { "Armored", "Swift", "Unflinching", "Vampiric", "Volatile" }, Enum.GetNames(typeof(EliteAffix)));
            Assert.AreEqual("sector.Rust boss.Rust elite.Swift skill.art.kiai_palm win.katana",
                string.Join(" ", Achievements.SectorMark(SectorId.Rust), Achievements.BossMark(SectorId.Rust), Achievements.EliteMark("Swift"), Achievements.SkillMark(SkillTable.KiaiPalm), Achievements.WeaponMark(WeaponId.Katana)));
            Assert.AreEqual(SectorDraw.Count, Achievements.All.First(a => a.Id == "all_sectors").Target);
            Assert.AreEqual(SectorDraw.Count, Achievements.All.First(a => a.Id == "all_bosses").Target);
            Assert.AreEqual(5, Achievements.All.First(a => a.Id == "all_elites").Target);
        }

        // ---- what must not count ----

        private static void PlayEverything()
        {
            Enter(); Kill(); Parry(); Skill(SkillTable.KiaiPalm);
            EventBus.Publish(new ShotReflected());
            EventBus.Publish(new TreasureOpened(Vector3.zero, Color.white));
            Clear(); Win(0);
        }

        [Test]
        public void Training_TheEditor_AndNoRun_CountNothing()
        {
            Begin();
            TrainingMode.Active = true;
            PlayEverything();
            TrainingMode.Active = false;
            AchievementTracker.CountInEditor = false;
            PlayEverything();
            AchievementTracker.CountInEditor = true;
            RunState.Reset();
            PlayEverything();
            Assert.IsFalse(Achievements.Dirty);
            Assert.AreEqual(0, Achievements.UnlockedCount);
        }

        private static int Progress(string id) => Achievements.All.First(a => a.Id == id).Progress;

        [Test]
        public void Kills_ByEnemies_Blasts_AndOfNonEnemies_DoNotCount()
        {
            Begin();
            Kill(OtherEnemy());
            EventBus.Publish(new EntityDied(enemy, null)); // Volatile blast, sector hazard
            EventBus.Publish(new EntityDied(New("ghost"), player));
            Assert.AreEqual(0, Progress("kills_500"));
            Kill();
            Assert.AreEqual(1, Progress("kills_500"));
        }

        [Test]
        public void ResumedCheckpoint_AndAForeignClear_AreNoFight()
        {
            WalkTo(RoomKind.Boss, 1);
            RunState.MarkCheckpoint();
            Enter();
            Clear();
            EventBus.Publish(new RoomCleared(RunState.NodeIndex + 1));
            Assert.IsFalse(Achievements.IsUnlocked("clean_boss") || Achievements.IsUnlocked("first_boss") || Achievements.IsUnlocked("first_room"));
        }

        [Test]
        public void ShopsAndForges_AreNoFightRooms()
        {
            Assert.IsTrue(WalkTo(RoomKind.Forge, 1));
            Enter();
            Clear();
            Assert.IsFalse(Achievements.IsUnlocked("clean_room"));
        }

        // ---- saving ----

        private string MetaFile => Path.Combine(dir, "meta.json");

        [Test]
        public void Counting_WritesNothing_RunEndDoes()
        {
            Begin();
            Enter();
            Times(20, () => Kill());
            Clear();
            Assert.IsFalse(File.Exists(MetaFile));
            Assert.IsTrue(Achievements.Dirty);
            EventBus.Publish(new RunEnded(1, false));
            Assert.IsTrue(File.Exists(MetaFile));
            Kill(); // the last enemy's death is announced after the end it causes
            Assert.IsFalse(Achievements.Dirty);

            MetaProgression.Load();
            Assert.AreEqual(21, Progress("kills_500"));
            Assert.IsTrue(Achievements.IsUnlocked("first_room"));
            Assert.AreEqual(0, Achievements.Fresh.Count, "not announced again");
        }

        [Test]
        public void AnUnlock_Stays_WhenTheRelicComesOff()
        {
            BuyRelics(3);
            MetaProgression.TryToggleRelic(MetaProgression.EquippedRelics[0]);
            MetaProgression.Load();
            Assert.AreEqual(2, MetaProgression.EquippedRelics.Count);
            Assert.IsTrue(Achievements.IsUnlocked("full_relics"));
        }

        /// <summary>The user's own meta.json of 2026-12-24 (0.18.6), word for word in what matters.</summary>
        private const string UserMeta = "{\"version\":1,\"metaEchoes\":744,\"metaBestDepth\":14,\"metaRunsCompleted\":21,\"metaRunsWon\":0,\"metaUpgrades\":[],\"tutorialDone\":true,"
            + "\"seenWeaknesses\":[1,2,3,4,5],\"unlockedWeapons\":[],\"selectedLoadout\":\"katana\",\"heatRanks\":[0,0,0,0,0,0,0,0],\"metaBestHits\":-1,\"difficulty\":1,\"ownedRelics\":[],\"equippedRelics\":[]}";

        private const string VeteranMeta = "{\"version\":1,\"metaEchoes\":10,\"metaBestDepth\":15,\"metaRunsCompleted\":30,\"metaRunsWon\":6,"
            + "\"metaUpgrades\":[{\"id\":\"meta_starting_health\",\"level\":3}],\"tutorialDone\":true,\"seenWeaknesses\":[2],\"unlockedWeapons\":[\"polearm_shield\",\"twin_wakizashi\"],"
            + "\"selectedLoadout\":\"polearm_shield\",\"heatRanks\":[1,0,0,0,0,0,0,0],\"metaBestHits\":2,\"difficulty\":2,"
            + "\"ownedRelics\":[\"relic_rice_bowl\",\"relic_rust_heart\",\"relic_red_thread\"],\"equippedRelics\":[\"relic_rice_bowl\",\"relic_rust_heart\",\"relic_red_thread\"]}";

        private static string[] Unlocked => Achievements.All.Where(a => a.Unlocked).Select(a => a.Id).ToArray();

        [Test]
        public void PastRuns_Count()
        {
            File.WriteAllText(MetaFile, UserMeta);
            MetaProgression.Load();
            CollectionAssert.AreEqual(new[] { "first_room", "first_boss" }, Unlocked);

            File.WriteAllText(MetaFile, VeteranMeta);
            MetaProgression.Load();
            CollectionAssert.AreEqual(new[] { "first_room", "first_boss", "first_win", "win_5", "win_normal", "win_3_hits", "win_katana", "first_relic", "full_relics", "all_weapons" }, Unlocked);
            Assert.AreEqual(10, Achievements.Fresh.Count);
            EventBus.Publish(new RunStarted(1)); // the menu's one line was the notice
            Assert.AreEqual(0, Achievements.Fresh.Count);
        }

        [Test]
        public void OldSave_KeepsEverything_WhenWrittenAgain([Values(UserMeta, VeteranMeta)] string json)
        {
            File.WriteAllText(MetaFile, json);
            MetaProgression.Load();
            MetaProgression.Save();
            var before = JsonUtility.FromJson<MetaSaveData>(json);
            var after = JsonUtility.FromJson<MetaSaveData>(File.ReadAllText(MetaFile));
            foreach (var d in new[] { before, after }) { d.achievements = null; d.achievementMarks = null; d.achievementCounts = null; }
            Assert.AreEqual(JsonUtility.ToJson(before), JsonUtility.ToJson(after));
        }

        [Test]
        public void EmptyAndDamagedFiles_StartAtZero([Values("", "{", "{}", "{\"achievements\":[null,\"\",\"gone\"],\"achievementCounts\":[{\"id\":\"kills\",\"level\":-5}]}")] string json)
        {
            LogAssert.ignoreFailingMessages = true;
            File.WriteAllText(MetaFile, json);
            Assert.DoesNotThrow(MetaProgression.Load);
            Assert.AreEqual(0, Achievements.UnlockedCount);
            Assert.AreEqual(0, Progress("kills_500"));
        }

        [Test]
        public void SaveAndQuit_KeepsTheRunsCounts_AndOldRunFilesLoad()
        {
            Begin();
            Times(7, Parry);
            Times(2, Hit);
            string json = JsonUtility.ToJson(RunState.ToSnapshot());
            RunState.Reset();
            Assert.IsTrue(RunState.Restore(JsonUtility.FromJson<RunSnapshot>(json)));
            Assert.AreEqual(7, RunState.PerfectParries);
            Assert.AreEqual(2, RunState.HitsTaken);
            Times(3, Parry);
            Assert.IsTrue(Achievements.IsUnlocked("parries_10"));

            string old = json.Replace(",\"perfectParries\":7", "");
            Assert.AreNotEqual(json, old);
            Assert.IsTrue(RunState.Restore(JsonUtility.FromJson<RunSnapshot>(old)));
            Assert.AreEqual(0, RunState.PerfectParries);
            Assert.AreEqual(2, RunState.HitsTaken);
        }

        // ---- what the player reads ----

        [Test]
        public void Notice_NamesOneOrTwo_ThenCounts()
        {
            Assert.AreEqual("ACHIEVEMENT\nBOSS DOWN", AchievementTracker.NoticeText(new[] { "BOSS DOWN" }));
            Assert.AreEqual("2 ACHIEVEMENTS\nA + B", AchievementTracker.NoticeText(new[] { "A", "B" }));
            Assert.AreEqual("3 ACHIEVEMENTS\nSEE THE MENU", AchievementTracker.NoticeText(new[] { "A", "B", "C" }));
        }

        [Test]
        public void Board_ShowsAll24_WithProgress_AndEveryTabWorks()
        {
            Begin();
            Times(67, () => Kill());
            BuyRelics(1);
            var board = AchievementBoard.Build(New("cam").AddComponent<Camera>(), false);
            spawned.Add(board.gameObject);
            var texts = board.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text).ToArray();
            foreach (var a in Achievements.All)
            {
                Assert.Contains(a.Name, texts);
                Assert.Contains(a.Text, texts);
            }
            Assert.Contains("67 / 500", texts);
            Assert.Contains("UNLOCKED", texts);
            Assert.Contains("LOCKED", texts);
            Assert.Contains("1 / 24", texts);
            Assert.AreEqual(5, board.tabs.Count);
            for (int i = 0; i < board.tabs.Count; i++)
            {
                board.tabs[i].onClick.Invoke();
                Assert.AreEqual(i, board.pages.FindIndex(p => p.activeSelf));
                Assert.AreEqual(1, board.pages.Count(p => p.activeSelf));
            }
        }
    }
}
