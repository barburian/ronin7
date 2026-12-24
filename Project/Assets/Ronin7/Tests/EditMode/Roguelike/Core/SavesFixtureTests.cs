using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Ronin7.Core;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ronin7.Tests.EditMode.Roguelike.Core
{
    /// <summary>G7: saves written by each shipped phase still load through the current code. Fixtures in Project/TestData/saves_phaseN/.</summary>
    public class SavesFixtureTests
    {
        private string testDirectory;

        private static string Fixture(string sub, string file) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestData", sub, file));

        private void Install(string sub, string file) =>
            File.Copy(Fixture(sub, file), Path.Combine(testDirectory, file));

        [SetUp]
        public void SetUp()
        {
            RunState.Reset();
            MetaProgression.ResetForTests();
            testDirectory = TempSaveDir.Create();
        }

        [TearDown]
        public void TearDown()
        {
            RunState.Reset();
            MetaProgression.ResetForTests();
            TempSaveDir.Delete(testDirectory);
        }

        // ---- Phase 1 ----

        [Test]
        public void P1_MetaJson_Loads()
        {
            Install("saves_phase1", "meta.json");

            MetaProgression.Load();

            Assert.AreEqual(310, MetaProgression.Echoes);
            Assert.AreEqual(11, MetaProgression.BestDepth);
            Assert.AreEqual(9, MetaProgression.RunsCompleted);
            Assert.AreEqual(2, MetaProgression.RunsWon);
            Assert.AreEqual(3, MetaProgression.UpgradeLevel(MetaUpgradeId.StartingDamage));
            Assert.AreEqual(4, MetaProgression.UpgradeLevel(MetaUpgradeId.StartingHealth));
            Assert.AreEqual(1, MetaProgression.UpgradeLevel(MetaUpgradeId.StartingBoon));
        }

        /// <summary>P2-04: v1 run.json can no longer resume (branching map, snapshot v2). The P0-09
        /// migration banks its 88 Echoes on top of the phase-1 meta as a loss at depth 9.</summary>
        [Test]
        public void P1_RunJson_V1_IsDiscardedAndBankedIntoMeta()
        {
            Assert.IsFalse(File.ReadAllText(Fixture("saves_phase1", "run.json")).Contains("unbrokenUsed"), "fixture must predate P1-07");
            Install("saves_phase1", "meta.json");
            Install("saves_phase1", "run.json");

            LogAssert.Expect(LogType.Warning, new Regex("discarding version 1"));
            Assert.IsNull(RunSnapshot.Read());

            Assert.AreEqual(310 + 88, MetaProgression.Echoes);
            Assert.AreEqual(11, MetaProgression.BestDepth, "depth 9 does not beat the saved best of 11");
            Assert.AreEqual(10, MetaProgression.RunsCompleted);
            Assert.AreEqual(3, MetaProgression.UpgradeLevel(MetaUpgradeId.StartingDamage), "banking must keep the upgrades");
            Assert.IsFalse(File.Exists(Path.Combine(testDirectory, "run.json")));
        }

        // ---- Phase 2 ----

        [Test]
        public void P2_V1RunJson_IsDiscarded_AndItsEchoesBankedIntoMeta()
        {
            StringAssert.Contains("\"version\":1", File.ReadAllText(Fixture("saves_phase2/v1", "run.json")));
            Install("saves_phase2/v1", "meta.json");
            Install("saves_phase2/v1", "run.json");

            LogAssert.Expect(LogType.Warning, new Regex("discarding version 1 .*banking its 64 Echoes"));
            Assert.IsNull(RunSnapshot.Read(), "a v1 run cannot resume on the branching map");

            Assert.IsFalse(File.Exists(SaveSystem.RunSnapshotPath), "discarded, so it never prompts RESUME again");
            Assert.AreEqual(205 + 64, MetaProgression.Echoes);
            Assert.AreEqual(9, MetaProgression.BestDepth, "depth 7 does not beat 9");
            Assert.AreEqual(7, MetaProgression.RunsCompleted);
            Assert.AreEqual(1, MetaProgression.RunsWon);
            Assert.AreEqual(2, MetaProgression.UpgradeLevel(MetaUpgradeId.StartingDamage));

            // ...and persisted, not just in memory.
            MetaProgression.ResetForTests();
            MetaProgression.Load();
            Assert.AreEqual(205 + 64, MetaProgression.Echoes);
        }

        [Test]
        public void P2_V1Meta_Loads()
        {
            Install("saves_phase2/v1", "meta.json");
            MetaProgression.Load();
            Assert.AreEqual(205, MetaProgression.Echoes);
            Assert.AreEqual(1, MetaProgression.UpgradeLevel(MetaUpgradeId.StartingHealth));
        }

        /// <summary>P4-11: snapshot v3 (Shards split, BUG-35 seed mix) can no longer resume a v2 run. Its stored
        /// echoesEarned (73) is banked as a loss at depth 6, like the v1 migration above.</summary>
        [Test]
        public void P2_V2RunJson_IsDiscarded_AndItsEchoesBankedIntoMeta()
        {
            StringAssert.Contains("\"version\":2", File.ReadAllText(Fixture("saves_phase2/v2", "run.json")));
            Install("saves_phase2/v2", "meta.json");
            Install("saves_phase2/v2", "run.json");

            MetaProgression.Load();
            Assert.AreEqual(455, MetaProgression.Echoes);
            Assert.AreEqual(1, MetaProgression.UpgradeLevel(MetaUpgradeId.RerollTokens));

            LogAssert.Expect(LogType.Warning, new Regex("discarding version 2 .*banking its 73 Echoes"));
            Assert.IsNull(RunSnapshot.Read());
            Assert.IsFalse(File.Exists(SaveSystem.RunSnapshotPath), "discarded, so it never prompts RESUME again");
            Assert.AreEqual(455 + 73, MetaProgression.Echoes);
            Assert.AreEqual(15, MetaProgression.RunsCompleted);
            Assert.AreEqual(12, MetaProgression.BestDepth, "depth 6 does not beat 12");

            MetaProgression.ResetForTests();
            MetaProgression.Load();
            Assert.AreEqual(455 + 73, MetaProgression.Echoes);
        }

        [Test]
        public void P2_Phase1Fixture_MetaStillLoads()
        {
            Install("saves_phase1", "meta.json");
            MetaProgression.Load();
            Assert.AreEqual(310, MetaProgression.Echoes);
            Assert.AreEqual(4, MetaProgression.UpgradeLevel(MetaUpgradeId.StartingHealth));
        }

        // ---- Phase 3 ----

        /// <summary>P4-11: snapshot v3 discards the Phase 3 (v2) run.json and banks its stored 88 Echoes as a
        /// loss at depth 4. The Phase 3 meta.json still loads unchanged (MetaSaveData stays v1).</summary>
        [Test]
        public void P3_Phase3Pair_MetaLoads_RunDiscardedAndBanked()
        {
            Install("saves_phase3", "meta.json");
            Install("saves_phase3", "run.json");

            MetaProgression.Load();
            Assert.AreEqual(612, MetaProgression.Echoes);
            Assert.AreEqual(3, MetaProgression.UpgradeLevel(MetaUpgradeId.StartingHealth));
            Assert.IsTrue(MetaProgression.TutorialDone);

            LogAssert.Expect(LogType.Warning,
                new Regex("discarding version 2 .*banking its 88 Echoes"));
            Assert.IsNull(RunSnapshot.Read());
            Assert.IsFalse(File.Exists(SaveSystem.RunSnapshotPath));
            Assert.AreEqual(612 + 88, MetaProgression.Echoes);
            Assert.AreEqual(22, MetaProgression.RunsCompleted);
            Assert.AreEqual(14, MetaProgression.BestDepth);
        }

        /// <summary>P4-11: a Phase-3-era meta.json lacks every Phase 4 field; each must read as its default.</summary>
        [Test]
        public void P3_MetaSave_V1WithoutNewFields_LoadsDefaults()
        {
            string json = File.ReadAllText(Fixture("saves_phase3", "meta.json"));
            foreach (string f in new[] { "seenWeaknesses", "unlockedWeapons", "selectedLoadout", "heatRanks" })
                StringAssert.DoesNotContain(f, json, "fixture must predate Phase 4");

            MetaSaveData data = JsonUtility.FromJson<MetaSaveData>(json);
            Assert.AreEqual(1, data.version);
            Assert.AreEqual(612, data.metaEchoes);
            CollectionAssert.IsEmpty(data.seenWeaknesses);
            CollectionAssert.IsEmpty(data.unlockedWeapons);
            Assert.AreEqual(WeaponId.Katana, data.selectedLoadout);
            CollectionAssert.IsEmpty(data.heatRanks);

            Install("saves_phase3", "meta.json");
            MetaProgression.Load();
            Assert.AreEqual(WeaponId.Katana, MetaProgression.SelectedLoadout);
            for (int i = 0; i < Heat.Count; i++) Assert.AreEqual(0, MetaProgression.HeatRankOf((HeatRank)i));
        }

        // ---- Phase 4 ----

        [Test]
        public void P4_Phase4Meta_LoadsEveryNewField()
        {
            Install("saves_phase4", "meta.json");
            MetaProgression.Load();

            Assert.AreEqual(940, MetaProgression.Echoes);
            Assert.IsTrue(MetaProgression.HasSeen(1) && MetaProgression.HasSeen(2) && MetaProgression.HasSeen(6));
            Assert.IsFalse(MetaProgression.HasSeen(3));
            Assert.IsTrue(MetaProgression.IsWeaponUnlocked(WeaponId.Nodachi));
            Assert.IsTrue(MetaProgression.IsWeaponUnlocked(WeaponId.Tanto));
            Assert.IsFalse(MetaProgression.IsWeaponUnlocked(WeaponId.TwinWakizashi));
            Assert.AreEqual(WeaponId.Katana, MetaProgression.SelectedLoadout, "A15.1: an owned Nodachi pick plays as the Katana");
            Assert.AreEqual(2, MetaProgression.HeatRankOf(HeatRank.SharpenedProgram));
            Assert.AreEqual(1, MetaProgression.HeatRankOf(HeatRank.HardenedShells));
            Assert.AreEqual(1, MetaProgression.HeatRankOf(HeatRank.RustedForge));
        }

        [Test]
        public void P4_Phase4Pair_ResumesAndRoundTripsExactly()
        {
            Install("saves_phase4", "meta.json");
            Install("saves_phase4", "run.json");
            MetaProgression.Load();

            RunSnapshot snapshot = RunSnapshot.Read();
            Assert.IsNotNull(snapshot);
            Assert.AreEqual(4, snapshot.version, "P13-02: v3 is migrated, not discarded");
            Assert.IsTrue(RunState.Restore(snapshot));
            Assert.AreEqual(2026u, RunState.Seed);
            Assert.AreEqual(4, RunState.Depth);
            CollectionAssert.AreEqual(new[] { 0, 2, 5, 7, 8 }, RunState.Path);
            Assert.AreEqual(95, RunState.Shards);
            Assert.AreEqual(940, MetaProgression.Echoes, "resuming banks nothing");
            Assert.AreEqual(2, RunState.TemperLevel(BoonId.KeenEdge));
            CollectionAssert.AreEqual(new[] { "art.charged_slash" }, RunState.OwnedActives, "P10-01b: Kiai Palm is not a Katana skill (Tanto plays as Katana), so the pre-P10 equip is dropped");
            Assert.AreEqual(WeaponId.Tanto, RunState.LoadoutId, "the run's own weapon, not today's meta pick (Nodachi)");
            Assert.AreEqual(4, RunState.HeatTotal);

            RunSnapshot again = RunState.ToSnapshot();
            again.runKills = snapshot.runKills;
            Assert.AreEqual(File.ReadAllText(Fixture("saves_phase4", "run.json")), JsonUtility.ToJson(again).Replace("\"version\":4", "\"version\":3").Replace(",\"sectorOrder\":[0,1,2],\"checkpoint\":false", "").Replace(",\"perfectParries\":0", "").Replace("\"shrineBoons\":[],", "").Replace(",\"hitsTaken\":0", "").Replace(",\"assisted\":false", "").Replace(",\"difficulty\":1", "").Replace(",\"ownedActives\":[\"art.charged_slash\"]", "").Replace("\"weaponArtId\":\"\"", "\"weaponArtId\":\"art.charged_slash\"").Replace("\"offhandArtId\":\"\"", "\"offhandArtId\":\"art.kiai_palm\"").Replace(",\"relics\":[]", ""), "v3 must round-trip byte-for-byte");
        }

        // ---- Phase 9 ----

        [Test]
        public void P9_PreP9Pair_LoadsAndResumes()
        {
            Install("saves_phase9", "meta.json");
            Install("saves_phase9", "run.json");
            MetaProgression.Load();

            Assert.AreEqual(-1, MetaProgression.BestHits, "no best score");
            Assert.IsFalse(MetaProgression.IsWeaponUnlocked(WeaponId.Whip));
            Assert.AreEqual(1, MetaProgression.RunsWon);
            Assert.AreEqual(940, MetaProgression.Echoes);
            Assert.IsTrue(MetaProgression.IsWeaponUnlocked(WeaponId.TwinWakizashi), "owned Twin stays unlocked");
            Assert.IsTrue(MetaProgression.IsWeaponUnlocked(WeaponId.Nodachi));
            Assert.AreEqual(WeaponId.Katana, MetaProgression.SelectedLoadout, "owned Nodachi plays as the Katana");

            RunSnapshot snapshot = RunSnapshot.Read();
            Assert.IsNotNull(snapshot);
            Assert.AreEqual(0, snapshot.hitsTaken);
            Assert.IsTrue(RunState.Restore(snapshot));
            Assert.AreEqual(0, RunState.HitsTaken);
            Assert.AreEqual(940, MetaProgression.Echoes, "resuming banks nothing");
        }

        [Test]
        public void P9_NewFields_RoundTrip()
        {
            Install("saves_phase9", "meta.json");
            MetaProgression.Load();
            MetaProgression.NoteRunEnded(15, true, 3);
            MetaProgression.Save();
            MetaProgression.ResetForTests();
            MetaProgression.Load();
            Assert.AreEqual(3, MetaProgression.BestHits);
            Assert.IsTrue(MetaProgression.IsWeaponUnlocked(WeaponId.Whip));
            Assert.AreEqual(2, MetaProgression.RunsWon);
        }

        // ---- Phase 10 ----

        [Test]
        public void P10_P10Pair_LoadsAndResumesOwnedActives()
        {
            Install("saves_phase10", "meta.json");
            Install("saves_phase10", "run.json");
            MetaProgression.Load();
            Assert.AreEqual(940, MetaProgression.Echoes);

            RunSnapshot snapshot = RunSnapshot.Read();
            Assert.IsNotNull(snapshot);
            Assert.AreEqual(2, snapshot.ownedActives.Count);
            Assert.IsTrue(RunState.Restore(snapshot));
            Assert.IsTrue(RunState.HasActive("art.charged_slash"));
            Assert.IsTrue(RunState.HasActive("art.blade_throw"));
            Assert.AreEqual(2, RunState.HitsTaken);
            Assert.AreEqual(940, MetaProgression.Echoes, "resuming banks nothing");
        }

        // ---- Phase 13 ----

        /// <summary>A v3 run in its second sector resumes in place as Rust, Program, Garden, with nothing banked.</summary>
        [Test]
        public void P13_V3Run_MigratesAndResumes()
        {
            StringAssert.Contains("\"version\":3", File.ReadAllText(Fixture("saves_phase13", "run.json")));
            Install("saves_phase13", "meta.json");
            Install("saves_phase13", "run.json");
            MetaProgression.Load();
            int echoes = MetaProgression.Echoes;

            RunSnapshot snapshot = RunSnapshot.Read();
            Assert.IsNotNull(snapshot);
            Assert.IsTrue(RunState.Restore(snapshot));
            Assert.AreEqual(11, RunState.NodeIndex);
            Assert.AreEqual(6, RunState.Depth);
            Assert.AreEqual(1, RunState.CurrentNode.Sector);
            Assert.AreEqual(SectorId.Program, RunState.CurrentSector);
            CollectionAssert.AreEqual(new[] { SectorId.SilentGarden }, RunState.SectorOffers);
            Assert.AreEqual(83, RunState.Shards);
            Assert.AreEqual(echoes, MetaProgression.Echoes, "resuming banks nothing");
            while (RunState.CurrentNode.Kind != RoomKind.Boss) Assert.IsTrue(RunState.Advance(RunState.NextChoices[0]));
            Assert.IsTrue(RunState.Advance(RunState.NextChoices[0]));
            Assert.AreEqual(SectorId.SilentGarden, RunState.CurrentSector);
        }
    }
}
