using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Tests
{
    /// <summary>P12-01: relic table, purchase and equip rules, persistence, and the relics that live in RunState.</summary>
    public class RelicCoreTests
    {
        private string dir;
        private bool whipComingSoon;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "relic-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.DirectoryOverride = dir;
            whipComingSoon = WeaponId.WhipComingSoon;
            MetaProgression.ResetForTests();
            MetaProgression.Load();
            RunState.Reset();
        }

        [TearDown]
        public void TearDown()
        {
            RunState.Reset();
            MetaProgression.ResetForTests();
            WeaponId.WhipComingSoon = whipComingSoon;
            TrainingMode.Active = false;
            SaveSystem.DirectoryOverride = null;
            Directory.Delete(dir, true);
        }

        /// <summary>Buys them and takes them off again: owned, nothing equipped.</summary>
        private static void Own(params string[] ids)
        {
            foreach (string id in ids)
            {
                MetaProgression.AddEchoes(RelicTable.Find(id).Price);
                Assert.IsTrue(MetaProgression.TryBuyRelic(id), id);
                if (MetaProgression.IsRelicEquipped(id)) MetaProgression.TryToggleRelic(id);
            }
        }

        private static int NextSectorNode()
        {
            int sector = RunState.CurrentNode.Sector;
            while (RunState.Graph.Nodes[RunState.NextChoices[0]].Sector == sector) RunState.Advance(RunState.NextChoices[0]);
            return RunState.NextChoices[0];
        }

        // ---- table ----

        [Test]
        public void Table_Has20DistinctRelics_CostingTheRoadmapTotal()
        {
            Assert.AreEqual(20, RelicTable.All.Count);
            Assert.AreEqual(20, RelicTable.All.Select(r => r.Id).Distinct().Count());
            Assert.AreEqual(20, RelicTable.All.Select(r => r.Name).Distinct().Count());
            Assert.AreEqual(3850, RelicTable.All.Sum(r => r.Price));
            foreach (var r in RelicTable.All) StringAssert.DoesNotContain("{", r.Text, r.Id);
        }

        [Test]
        public void Text_IsBuiltFromTheNumbers()
        {
            Assert.AreEqual("Heal 8% of your max HP on entering a room.", RelicTable.Find(RelicId.RiceBowl).Text);
            Assert.AreEqual("+30 max HP, but Shop prices are 20% higher.", RelicTable.Find(RelicId.RustHeart).Text);
            Assert.AreEqual("The perfect-parry window is 0.04 s longer.", RelicTable.Find(RelicId.PolishedTsuba).Text);
        }

        // ---- buy / equip ----

        [Test]
        public void Buy_NeedsTheEchoes_AndHappensOnce()
        {
            MetaProgression.AddEchoes(149);
            Assert.IsFalse(MetaProgression.TryBuyRelic(RelicId.RiceBowl));
            Assert.AreEqual(149, MetaProgression.Echoes, "nothing is spent on a refusal");
            MetaProgression.AddEchoes(151);
            Assert.IsTrue(MetaProgression.TryBuyRelic(RelicId.RiceBowl));
            Assert.IsFalse(MetaProgression.TryBuyRelic(RelicId.RiceBowl), "owned forever, never bought twice");
            Assert.AreEqual(150, MetaProgression.Echoes);
            Assert.IsFalse(MetaProgression.TryBuyRelic("relic_nope"));
        }

        [Test]
        public void Buy_EquipsWhileASlotIsFree_AndLeftBehindCountsTheRest()
        {
            Assert.AreEqual(0, MetaProgression.RelicsLeftBehind);
            Own(RelicId.EchoJar);
            Assert.AreEqual(1, MetaProgression.RelicsLeftBehind);
            MetaProgression.TryToggleRelic(RelicId.EchoJar);
            Assert.AreEqual(0, MetaProgression.RelicsLeftBehind);
            MetaProgression.AddEchoes(5000);
            foreach (string id in new[] { RelicId.StormNail, RelicId.LeechFang, RelicId.LoadedDice }) Assert.IsTrue(MetaProgression.TryBuyRelic(id));
            CollectionAssert.AreEqual(new[] { RelicId.EchoJar, RelicId.StormNail, RelicId.LeechFang }, MetaProgression.EquippedRelics);
            Assert.IsTrue(MetaProgression.IsRelicOwned(RelicId.LoadedDice), "bought, but the slots are full");
            Assert.AreEqual(0, MetaProgression.RelicsLeftBehind, "nothing to warn about with three equipped");
        }

        [Test]
        public void Equip_NeedsOwnership_AndStopsAtThree()
        {
            Assert.IsFalse(MetaProgression.TryToggleRelic(RelicId.EchoJar), "not owned");
            Own(RelicId.EchoJar, RelicId.StormNail, RelicId.LeechFang, RelicId.LoadedDice);
            Assert.IsTrue(MetaProgression.TryToggleRelic(RelicId.EchoJar));
            Assert.IsTrue(MetaProgression.TryToggleRelic(RelicId.StormNail));
            Assert.IsTrue(MetaProgression.TryToggleRelic(RelicId.LeechFang));
            Assert.IsFalse(MetaProgression.TryToggleRelic(RelicId.LoadedDice), "3 slots");
            Assert.IsTrue(MetaProgression.TryToggleRelic(RelicId.EchoJar), "a second click takes it off");
            Assert.IsTrue(MetaProgression.TryToggleRelic(RelicId.LoadedDice));
            CollectionAssert.AreEqual(new[] { RelicId.StormNail, RelicId.LeechFang, RelicId.LoadedDice }, MetaProgression.EquippedRelics);
        }

        [Test]
        public void ParryRelics_AreNotOffered_OnAWeaponWithoutAParry()
        {
            WeaponId.WhipComingSoon = false;
            MetaProgression.AddEchoes(1000);
            MetaProgression.UnlockWeapon(WeaponId.Whip);
            Assert.IsTrue(MetaProgression.TrySelectLoadout(WeaponId.Whip));
            foreach (var r in RelicTable.All) Assert.AreEqual(!r.NeedsParry, MetaProgression.RelicOffered(r.Id), r.Id);
            Assert.IsFalse(MetaProgression.TryBuyRelic(RelicId.RedThread));

            // Equipped with the Katana, then the weapon is swapped: the run drops it.
            MetaProgression.TrySelectLoadout(WeaponId.Katana);
            Own(RelicId.RedThread, RelicId.EchoJar);
            MetaProgression.TryToggleRelic(RelicId.RedThread);
            MetaProgression.TryToggleRelic(RelicId.EchoJar);
            MetaProgression.TrySelectLoadout(WeaponId.Whip);
            RunState.Begin(7);
            CollectionAssert.AreEqual(new[] { RelicId.EchoJar }, RunState.Relics);
        }

        // ---- persistence ----

        [Test]
        public void Meta_RoundTrips_AndTrainingSavesNothing()
        {
            Own(RelicId.EchoJar, RelicId.StormNail);
            MetaProgression.TryToggleRelic(RelicId.StormNail);
            MetaProgression.Load();
            Assert.IsTrue(MetaProgression.IsRelicOwned(RelicId.EchoJar));
            CollectionAssert.AreEqual(new[] { RelicId.StormNail }, MetaProgression.EquippedRelics);

            string before = File.ReadAllText(SaveSystem.MetaPath);
            TrainingMode.Active = true;
            MetaProgression.TryToggleRelic(RelicId.EchoJar);
            Assert.AreEqual(before, File.ReadAllText(SaveSystem.MetaPath));
        }

        [Test]
        public void Meta_OldFileLoadsNone_BadIdsAreIgnored()
        {
            MetaProgression.ApplyFrom(JsonUtility.FromJson<MetaSaveData>("{\"version\":1,\"metaEchoes\":5}"));
            Assert.AreEqual(5, MetaProgression.Echoes);
            Assert.AreEqual(0, MetaProgression.EquippedRelics.Count);

            MetaProgression.ApplyFrom(new MetaSaveData
            {
                ownedRelics = new List<string> { "junk", RelicId.EchoJar, RelicId.EchoJar, null, RelicId.StormNail, RelicId.LeechFang, RelicId.RiceBowl },
                equippedRelics = new List<string> { "junk", RelicId.EchoJar, RelicId.EchoJar, RelicId.PaperWard, RelicId.StormNail, RelicId.LeechFang, RelicId.RiceBowl },
            });
            CollectionAssert.AreEqual(new[] { RelicId.EchoJar, RelicId.StormNail, RelicId.LeechFang }, MetaProgression.EquippedRelics,
                "unknown, repeated, unowned and 4th relics are dropped");
            var back = new MetaSaveData();
            MetaProgression.WriteTo(back);
            Assert.AreEqual(4, back.ownedRelics.Count);
        }

        [Test]
        public void Run_KeepsItsLoadout_WhenTheShrinePickChanges()
        {
            Own(RelicId.EchoJar, RelicId.StormNail);
            MetaProgression.TryToggleRelic(RelicId.EchoJar);
            RunState.Begin(7);
            var snapshot = JsonUtility.FromJson<RunSnapshot>(JsonUtility.ToJson(RunState.ToSnapshot()));
            MetaProgression.TryToggleRelic(RelicId.EchoJar);
            MetaProgression.TryToggleRelic(RelicId.StormNail);
            Assert.IsTrue(RunState.HasRelic(RelicId.EchoJar), "locked at run start");
            RunState.Reset();
            Assert.AreEqual(0, RunState.Relics.Count);
            Assert.IsTrue(RunState.Restore(snapshot));
            CollectionAssert.AreEqual(new[] { RelicId.EchoJar }, RunState.Relics);
        }

        [Test]
        public void Run_OldSnapshotLoadsNone_BadIdsAreIgnored()
        {
            Own(RelicId.EchoJar);
            MetaProgression.TryToggleRelic(RelicId.EchoJar);
            RunState.Begin(7);
            string json = JsonUtility.ToJson(RunState.ToSnapshot());
            string field = ",\"relics\":[\"" + RelicId.EchoJar + "\"]";
            StringAssert.Contains(field, json);
            Assert.IsTrue(RunState.Restore(JsonUtility.FromJson<RunSnapshot>(json.Replace(field, ""))));
            Assert.AreEqual(0, RunState.Relics.Count, "a run saved before P12 stays without relics");

            var snapshot = JsonUtility.FromJson<RunSnapshot>(json);
            snapshot.relics = new List<string> { "junk", RelicId.EchoJar, RelicId.EchoJar, RelicId.StormNail, RelicId.LeechFang, RelicId.RiceBowl };
            Assert.IsTrue(RunState.Restore(snapshot));
            CollectionAssert.AreEqual(new[] { RelicId.EchoJar, RelicId.StormNail, RelicId.LeechFang }, RunState.Relics);
        }

        // ---- relics that live in RunState ----

        [TestCase(RelicId.StormNail, BoonId.StaticEdge)]
        [TestCase(RelicId.LeechFang, BoonId.SerratedEdge)]
        public void StartingBoonRelics_GrantOneStack_OnceEvenAfterAResume(string relic, string boon)
        {
            RunState.Begin(7);
            RunState.GrantRelicStart();
            Assert.AreEqual(0, RunState.BoonCount(boon), "without");

            Own(relic);
            MetaProgression.TryToggleRelic(relic);
            RunState.Begin(7);
            RunState.GrantRelicStart();
            Assert.AreEqual(1, RunState.BoonCount(boon), "with");
            Assert.IsTrue(RunState.Restore(RunState.ToSnapshot()));
            Assert.AreEqual(1, RunState.BoonCount(boon), "after a resume");
        }

        [Test]
        public void RustHeart_AddsMaxHealth_OnceEvenAfterAResume()
        {
            RunState.Begin(7);
            RunState.GrantRelicStart();
            Assert.AreEqual(0f, RunState.MaxHealthBonus);
            RunState.SetRelics(new[] { RelicId.RustHeart });
            RunState.GrantRelicStart();
            Assert.AreEqual(30f, RunState.MaxHealthBonus);
            Assert.IsTrue(RunState.Restore(RunState.ToSnapshot()));
            Assert.AreEqual(30f, RunState.MaxHealthBonus);
        }

        [Test]
        public void LoadedDice_OneRerollPerSector_NotPerRoomOrResume()
        {
            RunState.Begin(7);
            RunState.GrantRelicStart();
            RunState.Advance(NextSectorNode());
            Assert.AreEqual(0, RunState.RerollTokens, "without");

            Own(RelicId.LoadedDice);
            MetaProgression.TryToggleRelic(RelicId.LoadedDice);
            RunState.Begin(7);
            RunState.GrantRelicStart();
            Assert.AreEqual(1, RunState.RerollTokens, "first sector");
            int next = NextSectorNode();
            Assert.AreEqual(1, RunState.RerollTokens, "rooms of the same sector give nothing");
            RunState.Advance(next);
            Assert.AreEqual(2, RunState.RerollTokens, "second sector");
            Assert.IsTrue(RunState.TrySpendRerollToken());
            Assert.IsTrue(RunState.Restore(RunState.ToSnapshot()));
            Assert.AreEqual(1, RunState.RerollTokens, "the replay of the path gives nothing back");
        }

        // Shop prices are 30 / 60 / 120 and MEND 40.
        [TestCase(new string[0], 30, 60, 120, 40)]
        [TestCase(new[] { RelicId.RustHeart }, 36, 72, 144, 48)]
        [TestCase(new[] { RelicId.MerchantsSeal }, 22, 45, 90, 30)]
        [TestCase(new[] { RelicId.RustHeart, RelicId.MerchantsSeal }, 27, 54, 108, 36)]
        public void ShopPrices(string[] relics, int common, int rare, int epic, int mend)
        {
            RunState.SetRelics(relics);
            Assert.AreEqual(common, RelicTable.ShopPrice(30));
            Assert.AreEqual(rare, RelicTable.ShopPrice(60));
            Assert.AreEqual(epic, RelicTable.ShopPrice(120));
            Assert.AreEqual(mend, RelicTable.ShopPrice(40));
        }
    }
}
