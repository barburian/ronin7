using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Player;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P4-03: Weapon Art / Off-hand Art slot model, dispatch gates and snapshot fields.</summary>
    public class ArtSlotsTests
    {
        private int fired;

        [SetUp]
        public void SetUp()
        {
            RunState.Reset();
            fired = 0;
            ArtSlots.Disarm();
            ArtSlots.Register(ArtId.ChargedSlash, () => fired++);
            ArtSlots.Register(ArtId.KiaiPalm, () => fired++);
        }

        [TearDown]
        public void TearDown()
        {
            ArtSlots.Unregister(ArtId.ChargedSlash);
            ArtSlots.Unregister(ArtId.KiaiPalm);
            ArtSlots.Disarm();
            RunState.Reset();
        }

        [Test]
        public void NothingEquipped_DoesNotFire()
        {
            Assert.IsFalse(ArtSlots.TryFire(ArtSlot.Weapon, true, false));
            Assert.AreEqual(0, fired);
        }

        [Test]
        public void Arm_OnlyEquipsTheArmedSkillsSlot_AndDisarmClears()
        {
            ArtSlots.Arm(ArtId.ChargedSlash);
            Assert.AreEqual(ArtId.ChargedSlash, ArtSlots.Equipped(ArtSlot.Weapon));
            Assert.AreEqual("", ArtSlots.Equipped(ArtSlot.Offhand));
            ArtSlots.Arm(ArtId.KiaiPalm); // a new pick replaces the old one
            Assert.AreEqual("", ArtSlots.Equipped(ArtSlot.Weapon));
            Assert.AreEqual(ArtId.KiaiPalm, ArtSlots.Equipped(ArtSlot.Offhand));
            ArtSlots.Disarm();
            Assert.AreEqual("", ArtSlots.Equipped(ArtSlot.Offhand));
        }

        [Test]
        public void CooldownRemaining_ZeroWithoutASource_ElseTheSource()
        {
            Assert.AreEqual(0f, ArtSlots.CooldownRemaining("no.cooldown"));
            ArtSlots.RegisterCooldown("test.cd", () => 2.5f);
            Assert.AreEqual(2.5f, ArtSlots.CooldownRemaining("test.cd"));
        }

        [Test]
        public void WeaponArt_NeedsSwordInRightHand()
        {
            ArtSlots.Arm(ArtId.ChargedSlash);
            Assert.IsFalse(ArtSlots.TryFire(ArtSlot.Weapon, false, false));
            Assert.IsTrue(ArtSlots.TryFire(ArtSlot.Weapon, true, false));
            Assert.AreEqual(1, fired);
        }

        [Test]
        public void OffhandArt_NeedsEmptyLeftHand()
        {
            ArtSlots.Arm(ArtId.KiaiPalm);
            Assert.IsFalse(ArtSlots.TryFire(ArtSlot.Offhand, true, true));
            Assert.IsTrue(ArtSlots.TryFire(ArtSlot.Offhand, true, false));
            Assert.AreEqual(1, fired);
        }

        [TestCase("katana", true)]
        [TestCase("twin_wakizashi", true)]
        [TestCase("polearm_shield", false)]
        [TestCase("whip", false)]
        public void WeaponArt_OnlyOnKatanaAndDoubleKatana_OffhandArtOnAnyWeapon(string loadout, bool weaponArtOk)
        {
            MetaProgression.DevUnlockAllWeapons = true;
            try
            {
                Assert.IsTrue(MetaProgression.TrySelectLoadout(loadout));
                RunState.Begin(1u);
                Assert.AreEqual(loadout, RunState.LoadoutId);
                Assert.AreEqual(weaponArtOk, ArtSlots.CanFire(ArtSlot.Weapon, true, false));
                Assert.IsTrue(ArtSlots.CanFire(ArtSlot.Offhand, true, false));
            }
            finally { MetaProgression.DevUnlockAllWeapons = false; MetaProgression.ResetForTests(); }
        }

        [Test]
        public void LeftHanded_SwapsMainAndOffHand()
        {
            ArtSlots.Hands(false, rightGrab: true, leftGrab: false, out bool main, out bool off);
            Assert.IsTrue(main); Assert.IsFalse(off);
            ArtSlots.Hands(true, rightGrab: true, leftGrab: false, out main, out off);
            Assert.IsFalse(main); Assert.IsTrue(off);
        }

        [Test]
        public void UnregisteredId_DoesNotFire()
        {
            ArtSlots.Unregister(ArtId.ChargedSlash);
            ArtSlots.Arm(ArtId.ChargedSlash);
            Assert.IsFalse(ArtSlots.TryFire(ArtSlot.Weapon, true, false));
        }

        private static string Why(ArtSlot slot, bool main, bool off, bool blocked, string equipped, bool registered) =>
            ArtSlots.RefusalReason(slot, main, off, blocked, equipped, _ => registered);

        [Test]
        public void RefusalReason_NamesEachReason_AndNullWhenFiring()
        {
            RunState.Reset();
            StringAssert.Contains("modal", Why(ArtSlot.Weapon, true, false, true, "x", true));
            StringAssert.Contains("not in main hand", Why(ArtSlot.Weapon, false, false, false, "x", true));
            StringAssert.Contains("off hand not empty", Why(ArtSlot.Offhand, false, true, false, "x", true));
            StringAssert.Contains("no Art equipped", Why(ArtSlot.Weapon, true, false, false, "", true));
            StringAssert.Contains("not registered", Why(ArtSlot.Weapon, true, false, false, "x", false));
            Assert.IsNull(Why(ArtSlot.Weapon, true, false, false, "x", true));
        }

        [Test]
        public void RefusalReason_LoadoutGate_NamesLoadout()
        {
            MetaProgression.DevUnlockAllWeapons = true;
            try
            {
                Assert.IsTrue(MetaProgression.TrySelectLoadout("whip"));
                RunState.Begin(1u);
                StringAssert.Contains("loadout", Why(ArtSlot.Weapon, true, false, false, "x", true));
            }
            finally { MetaProgression.DevUnlockAllWeapons = false; MetaProgression.ResetForTests(); }
        }

        [Test]
        public void HandednessRig_MainHandNode_FollowsHandedness()
        {
            Assert.AreEqual(UnityEngine.XR.XRNode.RightHand, HandednessRig.MainHand(false));
            Assert.AreEqual(UnityEngine.XR.XRNode.LeftHand, HandednessRig.MainHand(true));
        }
    }
}
