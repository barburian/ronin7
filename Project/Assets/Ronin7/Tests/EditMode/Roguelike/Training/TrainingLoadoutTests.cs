using NUnit.Framework;
using Ronin7.Core;

namespace Ronin7.Tests.EditMode.Roguelike.Training
{
    /// <summary>P11-01b (A17.3/A17.4): the Training loadout is in memory only and grants both actives.</summary>
    public class TrainingLoadoutTests
    {
        [TearDown] public void TearDown() => RunState.Reset();

        [Test]
        public void SetTrainingLoadout_GrantsBothActives_WithoutStartingARun()
        {
            RunState.SetTrainingLoadout(WeaponId.Whip);
            Assert.AreEqual(WeaponId.Whip, RunState.LoadoutId);
            Assert.IsFalse(RunState.InRun);
            Assert.AreEqual(2, RunState.OwnedActives.Count);
            foreach (string s in SkillTable.ForWeapon(WeaponId.Whip)) Assert.IsTrue(RunState.HasActive(s));
        }

        [Test]
        public void SetTrainingLoadout_SwitchReplacesActives_AndResetClears()
        {
            RunState.SetTrainingLoadout(WeaponId.Whip);
            RunState.SetTrainingLoadout(WeaponId.Katana);
            Assert.AreEqual(2, RunState.OwnedActives.Count);
            Assert.IsTrue(RunState.HasActive(SkillTable.ChargedSlash));
            RunState.Reset();
            Assert.AreEqual(0, RunState.OwnedActives.Count);
            Assert.AreEqual(WeaponId.Katana, RunState.LoadoutId);
        }
    }
}
