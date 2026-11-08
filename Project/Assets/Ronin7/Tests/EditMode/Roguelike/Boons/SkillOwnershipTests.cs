using System.Collections.Generic;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Player;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Boons
{
    /// <summary>P10-01b (A16.1/A16.5/A16.7): run-scoped skill ownership, the guaranteed first pick, the sector-2 extra, snapshots.</summary>
    public class SkillOwnershipTests
    {
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
            ArtSlots.Equip(ArtSlot.Weapon, "");
            ArtSlots.Equip(ArtSlot.Offhand, "");
            MetaProgression.DevUnlockAllWeapons = false;
            MetaProgression.ResetForTests();
            RunState.Reset();
        }

        private static void StartRun(string loadout)
        {
            MetaProgression.DevUnlockAllWeapons = true;
            Assert.IsTrue(MetaProgression.TrySelectLoadout(loadout));
            RunState.Begin(7u);
        }

        private static void AdvanceToSector(int sector)
        {
            while (RunState.CurrentNode.Sector < sector && RunState.NextChoices.Count > 0) RunState.Advance(RunState.NextChoices[0]);
            Assert.GreaterOrEqual(RunState.CurrentNode.Sector, sector);
        }

        private List<BoonDefinition> Pool()
        {
            var pool = new List<BoonDefinition>();
            foreach (string id in new[] { SkillTable.ChargedSlash, SkillTable.BladeThrow, SkillTable.KiaiPalm, SkillTable.ChainHook, SkillTable.ElementImbue })
            {
                var b = ScriptableObject.CreateInstance<BoonDefinition>();
                b.id = "boon_" + id; b.rarity = BoonRarity.Rare; b.maxStacks = 1; b.effect = BoonEffectKind.GrantSkill; b.abilityId = id;
                made.Add(b);
                pool.Add(b);
            }
            return pool;
        }

        private static List<string> Ids(List<BoonDefinition> cards) => cards.ConvertAll(b => b.abilityId);

        [Test]
        public void Table_TwoActivesPerWeapon_UnbuiltOnesNeverOffered()
        {
            CollectionAssert.AreEqual(new[] { SkillTable.ChargedSlash, SkillTable.BladeThrow }, SkillTable.ForWeapon(WeaponId.Katana));
            CollectionAssert.AreEqual(new[] { SkillTable.KiaiPalm, SkillTable.SpiritBlade }, SkillTable.ForWeapon(WeaponId.TwinWakizashi));
            CollectionAssert.AreEqual(new[] { SkillTable.ChainHook, SkillTable.ShieldBashWave }, SkillTable.ForWeapon(WeaponId.PolearmShield));
            CollectionAssert.AreEqual(new[] { SkillTable.ElementImbue, SkillTable.RapidLash }, SkillTable.ForWeapon(WeaponId.Whip));
            CollectionAssert.AreEqual(new[] { SkillTable.ChargedSlash, SkillTable.BladeThrow }, SkillTable.ForWeapon(WeaponId.Tanto), "off-roster plays as Katana");
            CollectionAssert.AreEqual(new[] { SkillTable.KiaiPalm }, SkillTable.Offerable(WeaponId.TwinWakizashi));
            CollectionAssert.AreEqual(new[] { SkillTable.ChainHook }, SkillTable.Offerable(WeaponId.PolearmShield));
            CollectionAssert.AreEqual(new[] { SkillTable.ElementImbue }, SkillTable.Offerable(WeaponId.Whip));
        }

        [Test]
        public void ArtIds_AreTheTableIds()
        {
            Assert.AreEqual(SkillTable.ChargedSlash, ArtId.ChargedSlash);
            Assert.AreEqual(SkillTable.RapidLash, ArtId.RapidLash);
        }

        [Test]
        public void FirstOffer_IsTheWeaponsActives_DeterministicAndOnlyWhenNoneOwned()
        {
            var pool = Pool();
            CollectionAssert.AreEqual(new[] { SkillTable.ChargedSlash, SkillTable.BladeThrow }, Ids(BoonOfferPicker.PickFirstSkill(pool, WeaponId.Katana, 0)));
            CollectionAssert.AreEqual(new[] { SkillTable.KiaiPalm }, Ids(BoonOfferPicker.PickFirstSkill(pool, WeaponId.TwinWakizashi, 0)));
            CollectionAssert.AreEqual(new[] { SkillTable.ChainHook }, Ids(BoonOfferPicker.PickFirstSkill(pool, WeaponId.PolearmShield, 0)));
            CollectionAssert.AreEqual(new[] { SkillTable.ElementImbue }, Ids(BoonOfferPicker.PickFirstSkill(pool, WeaponId.Whip, 0)));
            CollectionAssert.AreEqual(Ids(BoonOfferPicker.PickFirstSkill(pool, WeaponId.Katana, 0)), Ids(BoonOfferPicker.PickFirstSkill(pool, WeaponId.Katana, 0)));
            Assert.IsEmpty(BoonOfferPicker.PickFirstSkill(pool, WeaponId.Katana, 1));
        }

        [Test]
        public void NormalOffers_NoSkillCardBeforeAFirstPick_OrBeforeSector2_OrOnceOwned()
        {
            StartRun(WeaponId.Katana);
            var pool = Pool();
            var rng = new RunRng(3);

            AdvanceToSector(1);
            Assert.IsEmpty(BoonOfferPicker.Pick(pool, RunState.BoonCount, RoomKind.Combat, ref rng, 10, allowSkills: true), "nothing owned: only the guaranteed offer shows skills");

            RunState.GrantActive(SkillTable.ChargedSlash);
            rng = new RunRng(3);
            var offer = BoonOfferPicker.Pick(pool, RunState.BoonCount, RoomKind.Combat, ref rng, 10, allowSkills: true);
            CollectionAssert.AreEqual(new[] { SkillTable.BladeThrow }, Ids(offer), "the other active only, as a Rare card, from sector 2");
            Assert.AreEqual(BoonRarity.Rare, offer[0].rarity);
            rng = new RunRng(3);
            Assert.IsEmpty(BoonOfferPicker.Pick(pool, RunState.BoonCount, RoomKind.Shop, ref rng, 10), "room rewards only: never in the Shop (user 2026-11-08)");

            RunState.GrantActive(SkillTable.BladeThrow);
            rng = new RunRng(3);
            Assert.IsEmpty(BoonOfferPicker.Pick(pool, RunState.BoonCount, RoomKind.Combat, ref rng, 10, allowSkills: true), "not re-offered once owned");
        }

        [Test]
        public void NormalOffers_SectorOneHoldsTheExtraActiveBack()
        {
            StartRun(WeaponId.Katana);
            RunState.GrantActive(SkillTable.ChargedSlash);
            Assert.AreEqual(0, RunState.CurrentNode.Sector);
            var rng = new RunRng(3);
            Assert.IsEmpty(BoonOfferPicker.Pick(Pool(), RunState.BoonCount, RoomKind.Combat, ref rng, 10, allowSkills: true));
        }

        [Test]
        public void NormalOffers_OtherWeaponsSkillsNeverShow()
        {
            StartRun(WeaponId.Whip);
            RunState.GrantActive(SkillTable.ElementImbue);
            AdvanceToSector(1);
            var rng = new RunRng(3);
            Assert.IsEmpty(BoonOfferPicker.Pick(Pool(), RunState.BoonCount, RoomKind.Combat, ref rng, 10, allowSkills: true), "the Whip second active is unbuilt; Katana cards are not its own");
        }

        [Test]
        public void RunEnd_WipesOwnedActives_BeginStartsEmpty()
        {
            StartRun(WeaponId.Katana);
            Assert.IsEmpty(RunState.OwnedActives);
            RunState.GrantActive(SkillTable.BladeThrow);
            RunState.GrantActive(SkillTable.BladeThrow);
            Assert.AreEqual(1, RunState.OwnedActives.Count);
            RunState.End();
            Assert.IsEmpty(RunState.OwnedActives);
            RunState.Begin(8u);
            Assert.IsEmpty(RunState.OwnedActives);
        }

        [Test]
        public void Snapshot_RoundTripsOwnedActives()
        {
            StartRun(WeaponId.Katana);
            RunState.GrantActive(SkillTable.BladeThrow);
            ArtSlots.EquipOwned(SkillTable.BladeThrow);
            string json = JsonUtility.ToJson(RunState.ToSnapshot());
            RunState.Reset();
            Assert.IsTrue(RunState.Restore(JsonUtility.FromJson<RunSnapshot>(json)));
            CollectionAssert.AreEqual(new[] { SkillTable.BladeThrow }, RunState.OwnedActives);
            Assert.AreEqual(SkillTable.BladeThrow, RunState.WeaponArtId);
        }

        // G7-style fixture: a pre-P10 run.json has equipped Arts but no ownedActives field.
        private static RunSnapshot PreP10Snapshot(string loadout, string weaponArt, string offhandArt)
        {
            StartRun(loadout);
            var snap = RunState.ToSnapshot();
            snap.weaponArtId = weaponArt;
            snap.offhandArtId = offhandArt;
            snap.ownedActives = null;
            RunState.Reset();
            return JsonUtility.FromJson<RunSnapshot>(JsonUtility.ToJson(snap));
        }

        [Test]
        public void PreP10Snapshot_EquippedArtsOfItsWeaponBecomeOwned()
        {
            Assert.IsTrue(RunState.Restore(PreP10Snapshot(WeaponId.Katana, SkillTable.ChargedSlash, SkillTable.KiaiPalm)));
            CollectionAssert.AreEqual(new[] { SkillTable.ChargedSlash }, RunState.OwnedActives);
            Assert.AreEqual(SkillTable.ChargedSlash, RunState.WeaponArtId);
            Assert.AreEqual("", RunState.OffhandArtId, "Kiai Palm is not a Katana skill");
            Assert.IsEmpty(BoonOfferPicker.PickFirstSkill(Pool(), RunState.LoadoutId, RunState.OwnedActives.Count), "one is owned, so no guaranteed pick");
        }

        [Test]
        public void PreP10Snapshot_ArtsOfAnotherWeaponAreDropped_GuaranteedPickComesNext()
        {
            Assert.IsTrue(RunState.Restore(PreP10Snapshot(WeaponId.Whip, SkillTable.ChargedSlash, SkillTable.KiaiPalm)));
            Assert.IsEmpty(RunState.OwnedActives);
            Assert.AreEqual("", RunState.WeaponArtId);
            Assert.AreEqual("", RunState.OffhandArtId);
            CollectionAssert.AreEqual(new[] { SkillTable.ElementImbue }, Ids(BoonOfferPicker.PickFirstSkill(Pool(), RunState.LoadoutId, 0)));
        }

        [Test]
        public void InterimEquip_ChargedSlashAndBladeThrowGoWeapon_RestGoOffhand()
        {
            foreach (string id in new[] { SkillTable.ChargedSlash, SkillTable.BladeThrow })
                Assert.AreEqual(ArtSlot.Weapon, ArtSlots.SlotOf(id));
            foreach (string id in new[] { SkillTable.KiaiPalm, SkillTable.ChainHook, SkillTable.ElementImbue, SkillTable.SpiritBlade, SkillTable.ShieldBashWave, SkillTable.RapidLash })
                Assert.AreEqual(ArtSlot.Offhand, ArtSlots.SlotOf(id));
            ArtSlots.EquipOwned(SkillTable.BladeThrow);
            ArtSlots.EquipOwned(SkillTable.ChainHook);
            Assert.AreEqual(SkillTable.BladeThrow, ArtSlots.Equipped(ArtSlot.Weapon));
            Assert.AreEqual(SkillTable.ChainHook, ArtSlots.Equipped(ArtSlot.Offhand));
        }
    }
}
