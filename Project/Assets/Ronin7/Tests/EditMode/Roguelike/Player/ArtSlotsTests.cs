using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Player;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P4-03: Weapon Art / Off-hand Art slot model, dispatch gates and snapshot fields.</summary>
    public class ArtSlotsTests
    {
        [SetUp]
        public void SetUp()
        {
            RunState.Reset();
            ArtSlots.Disarm();
        }

        [TearDown]
        public void TearDown()
        {
            ArtSlots.Disarm();
            RunState.Reset();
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
        public void HandednessRig_MainHandNode_FollowsHandedness()
        {
            Assert.AreEqual(UnityEngine.XR.XRNode.RightHand, HandednessRig.MainHand(false));
            Assert.AreEqual(UnityEngine.XR.XRNode.LeftHand, HandednessRig.MainHand(true));
        }
    }
}
