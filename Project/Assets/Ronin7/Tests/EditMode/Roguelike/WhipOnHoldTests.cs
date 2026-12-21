using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Flow;

namespace Ronin7.Tests.EditMode
{
    /// <summary>The Whip ships on hold (user 2026-12-21). Its own tests keep covering the code, so the suite runs with it available.</summary>
    [SetUpFixture]
    public class WhipAvailableForSuite
    {
        internal static bool Shipped;

        [OneTimeSetUp] public void On() { Shipped = WeaponId.WhipComingSoon; WeaponId.WhipComingSoon = false; }
        [OneTimeTearDown] public void Off() => WeaponId.WhipComingSoon = Shipped;
    }

    public class WhipOnHoldTests
    {
        [SetUp]
        public void SetUp()
        {
            MetaProgression.ResetForTests();
            RunState.Reset();
            WeaponId.WhipComingSoon = true;
        }

        [TearDown]
        public void TearDown()
        {
            WeaponId.WhipComingSoon = false;
            MetaProgression.ResetForTests();
            RunState.Reset();
        }

        [Test]
        public void ShipsOnHold() => Assert.IsTrue(WhipAvailableForSuite.Shipped);

        [Test]
        public void Locked_EvenWhenEarnedOrDevUnlocked_OthersUntouched()
        {
            MetaProgression.UnlockWeapon(WeaponId.Whip);
            MetaProgression.DevUnlockAllWeapons = true;
            Assert.IsFalse(MetaProgression.IsWeaponUnlocked(WeaponId.Whip));
            Assert.IsFalse(MetaProgression.TrySelectLoadout(WeaponId.Whip));
            foreach (string id in new[] { WeaponId.Katana, WeaponId.TwinWakizashi, WeaponId.PolearmShield })
                Assert.IsTrue(MetaProgression.IsWeaponUnlocked(id), id);
        }

        [Test]
        public void SavedPick_PlaysAsKatana_AndTheEarnedUnlockStaysInTheSave()
        {
            var data = new MetaSaveData { selectedLoadout = WeaponId.Whip };
            data.unlockedWeapons.Add(WeaponId.Whip);
            MetaProgression.ApplyFrom(data);
            Assert.AreEqual(WeaponId.Katana, MetaProgression.SelectedLoadout);
            var saved = new MetaSaveData();
            MetaProgression.WriteTo(saved);
            CollectionAssert.Contains(saved.unlockedWeapons, WeaponId.Whip);
        }

        [Test]
        public void CardAndArmory_SayComingSoon()
        {
            Assert.AreEqual("COMING SOON", WeaponSelectPanel.StateText(WeaponId.Whip, false, false, 7));
            Assert.AreEqual("COMING SOON", MetaShopPanel.LockedShort(WeaponId.Whip));
        }

        [Test]
        public void SavedWhipRun_ResumesAsKatana_WithoutWhipSkills()
        {
            RunState.Begin(31);
            RunSnapshot s = RunState.ToSnapshot();
            s.loadoutId = WeaponId.Whip;
            s.ownedActives.Add(SkillTable.RapidLash);
            RunState.Reset();
            Assert.IsTrue(RunState.Restore(s));
            Assert.AreEqual(WeaponId.Katana, RunState.LoadoutId);
            Assert.IsEmpty(RunState.OwnedActives);
        }
    }
}
