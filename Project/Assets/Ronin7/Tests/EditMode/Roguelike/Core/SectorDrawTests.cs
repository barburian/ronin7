using System.Linq;
using NUnit.Framework;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-02 (A18.9, A18.10): the seeded sector draw and the run's sector order.</summary>
    public class SectorDrawTests
    {
        [TearDown] public void TearDown() => RunState.Reset();

        private static void WalkToBoss()
        {
            while (RunState.CurrentNode.Kind != RoomKind.Boss) Assert.IsTrue(RunState.Advance(RunState.NextChoices[0]));
        }

        [Test]
        public void EverySeed_OffersTwoThenTheRest_NeverAVisitedSector()
        {
            for (uint seed = 1; seed <= 200; seed++)
            {
                RunState.Begin(seed);
                SectorId first = RunState.CurrentSector;
                WalkToBoss();
                SectorId[] offers = RunState.SectorOffers;
                CollectionAssert.AreEqual(offers, RunState.SectorOffers, "stable");
                Assert.AreEqual(2, offers.Distinct().Count());
                CollectionAssert.DoesNotContain(offers, first);
                Assert.IsFalse(RunState.ChooseSector(first), "not on offer");
                Assert.IsTrue(RunState.ChooseSector(offers[1]));
                Assert.IsTrue(RunState.Advance(RunState.NextChoices[0]));
                Assert.AreEqual(offers[1], RunState.CurrentSector);
                WalkToBoss();
                Assert.AreEqual(Mathf.Min(2, SectorDraw.Count - 2), RunState.SectorOffers.Length);
                CollectionAssert.DoesNotContain(RunState.SectorOffers, first);
                CollectionAssert.DoesNotContain(RunState.SectorOffers, offers[1]);
            }
        }

        [Test]
        public void Start_ReachesEverySector_AndRepeatsPerSeed()
        {
            var seen = Enumerable.Range(1, 200).Select(s => SectorDraw.Start((uint)s)).ToArray();
            Assert.AreEqual(SectorDraw.Count, seen.Distinct().Count());
            CollectionAssert.AreEqual(seen, Enumerable.Range(1, 200).Select(s => SectorDraw.Start((uint)s)));
        }

        [Test]
        public void Draw_YieldsTheSix13ABSectors_NeverThe13COnes()
        {
            Assert.AreEqual(6, SectorDraw.Count);
            var offered = new System.Collections.Generic.HashSet<SectorId>();
            for (uint seed = 1; seed <= 300; seed++)
            {
                offered.Add(SectorDraw.Start(seed));
                foreach (var visited in new[] { new SectorId[0], new[] { SectorId.Rust }, new[] { SectorId.IronDojo, SectorId.SilentGarden } })
                    foreach (SectorId s in SectorDraw.Offers(seed, visited)) { Assert.Less((int)s, 6, seed + " offered " + s); Assert.IsFalse(System.Array.IndexOf(visited, s) >= 0, seed + " re-offered " + s); offered.Add(s); }
            }
            Assert.AreEqual(6, offered.Count);
        }

        [Test]
        public void NewSectors_HaveTheirOwnNameAndColour_OldOnesUnchanged()
        {
            Assert.AreEqual("THE RUSTFANG", SectorText.Name(SectorId.Rust));
            Assert.AreEqual("THE PROGRAM", SectorText.Name(SectorId.Program));
            Assert.AreEqual("THE SILENT GARDEN", SectorText.Name(SectorId.SilentGarden));
            Assert.AreEqual("THE IRON DOJO", SectorText.Name(SectorId.IronDojo));
            Assert.AreEqual("THE BONE CANYON", SectorText.Name(SectorId.BoneCanyon));
            Assert.AreEqual("THE NINEFOLD MINES", SectorText.Name(SectorId.NinefoldMines));
            Assert.AreEqual("VELORUM", SectorText.Name(SectorId.Velorum));
            Assert.AreEqual("THE TIDE", SectorText.Name(SectorId.Tide));
            Assert.AreEqual("THE OBSIDIAN THRONE", SectorText.Name(SectorId.ObsidianThrone));
            Assert.AreEqual(new Color(0.55f, 0.90f, 0.55f), SectorText.Color(SectorId.SilentGarden));
            var colours = System.Enum.GetValues(typeof(SectorId)).Cast<SectorId>().Select(SectorText.Color).ToArray();
            Assert.AreEqual(colours.Length, colours.Distinct().Count(), "every sector has its own colour");
        }

        [Test]
        public void AdvanceWithoutAPick_TakesTheFirstOffer()
        {
            RunState.Begin(9u);
            WalkToBoss();
            SectorId expected = RunState.SectorOffers[0];
            Assert.IsTrue(RunState.Advance(RunState.NextChoices[0]));
            Assert.AreEqual(expected, RunState.CurrentSector);
        }

        [Test]
        public void V4Snapshot_KeepsThePickedOrder()
        {
            RunState.Begin(9u);
            SectorId first = RunState.CurrentSector;
            WalkToBoss();
            SectorId second = RunState.SectorOffers[1];
            RunState.ChooseSector(second);
            RunState.Advance(RunState.NextChoices[0]);
            var snapshot = JsonUtility.FromJson<RunSnapshot>(JsonUtility.ToJson(RunState.ToSnapshot()));
            RunState.Reset();
            Assert.IsTrue(RunState.Restore(snapshot));
            Assert.AreEqual(second, RunState.CurrentSector);
            CollectionAssert.AreEqual(new[] { (int)first, (int)second }, RunState.ToSnapshot().sectorOrder);
        }

        [Test]
        public void DamagedSectorOrder_StillResumesWithAValidOne()
        {
            RunState.Begin(9u);
            WalkToBoss();
            RunState.Advance(RunState.NextChoices[0]);
            var snapshot = RunState.ToSnapshot();
            snapshot.sectorOrder = new System.Collections.Generic.List<int> { 1, 1, 77 };
            Assert.IsTrue(RunState.Restore(snapshot));
            Assert.AreNotEqual(SectorId.Program, RunState.CurrentSector, "the repeated id is replaced");
        }
    }
}
