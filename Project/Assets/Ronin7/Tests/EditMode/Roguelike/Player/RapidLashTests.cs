using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Player;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P10-04c Rapid Lash: two-crack gesture, buff on game time, cooldown from buff end.</summary>
    public class RapidLashTests
    {
        [Test] public void TwoCracksInWindow_Cast()
        {
            var l = new RapidLashLogic();
            Assert.IsFalse(l.OnCrack(10f, true));
            Assert.IsTrue(l.OnCrack(10.8f, true));
        }

        [Test] public void SecondCrackTooLate_RestartsCount()
        {
            var l = new RapidLashLogic();
            l.OnCrack(10f, true);
            Assert.IsFalse(l.OnCrack(11.5f, true));
            Assert.IsTrue(l.OnCrack(12f, true));
        }

        [Test] public void CrackBeforeArming_DoesNotCount()
        {
            var l = new RapidLashLogic();
            Assert.IsFalse(l.OnCrack(10f, false));
            Assert.IsFalse(l.OnCrack(10.4f, true));
        }

        [Test] public void Buff_GameTime_CooldownFromBuffEnd_Scaled()
        {
            var l = new RapidLashLogic();
            l.Begin(100f, 0.5f);
            Assert.IsTrue(l.Active(104.9f));
            Assert.IsFalse(l.Expired(104.9f, 50f));
            Assert.AreEqual(10f, l.ReadyIn(50f), 1e-4f, "full (scaled) cooldown while the buff runs");
            Assert.IsTrue(l.Expired(105f, 200f));
            Assert.AreEqual(10f, l.ReadyIn(200f), 1e-4f);
            Assert.IsFalse(l.OnCrack(205f, true), "still cooling");
            Assert.AreEqual(0f, l.ReadyIn(210f), 1e-4f);
        }

        [Test] public void IsOffered_AndCrackOverride()
        {
            CollectionAssert.Contains(SkillTable.Offerable(WeaponId.Whip), SkillTable.RapidLash);
            Assert.Less(RapidLashLogic.CrackCooldown, WhipController.CrackCooldown);
        }
    }
}
