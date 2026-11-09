using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Player;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P10-04c Rapid Lash: two-air-snap gesture, buff on game time, cooldown from buff end.</summary>
    public class RapidLashTests
    {
        private const float Fast = 6f, Slow = 0.5f;

        [Test] public void TwoSnapsInWindow_Cast()
        {
            var l = new RapidLashLogic();
            Assert.IsFalse(l.Tick(Fast, 10f, true));
            Assert.IsFalse(l.Tick(Slow, 10.3f, true));
            Assert.IsTrue(l.Tick(Fast, 10.8f, true));
        }

        [Test] public void OneLongSwing_CountsOnce()
        {
            var l = new RapidLashLogic();
            Assert.IsFalse(l.Tick(Fast, 10f, true));
            Assert.IsFalse(l.Tick(Fast, 10.1f, true));
            Assert.IsFalse(l.Tick(RapidLashLogic.RearmSpeed + 0.5f, 10.2f, true), "not slow enough to re-arm");
            Assert.IsFalse(l.Tick(Fast, 10.3f, true));
            Assert.AreEqual(1, l.Cracks);
        }

        [Test] public void SecondSnapTooLate_RestartsCount()
        {
            var l = new RapidLashLogic();
            l.Tick(Fast, 10f, true);
            l.Tick(Slow, 10.5f, true);
            Assert.IsFalse(l.Tick(Fast, 11.5f, true));
            l.Tick(Slow, 11.7f, true);
            Assert.IsTrue(l.Tick(Fast, 12f, true));
        }

        [Test] public void BelowThreshold_DoesNotCount()
        {
            var l = new RapidLashLogic();
            Assert.IsFalse(l.Tick(RapidLashLogic.SnapSpeed - 0.1f, 10f, true));
            Assert.AreEqual(0, l.Cracks);
        }

        [Test] public void SnapBeforeArming_DoesNotCount()
        {
            var l = new RapidLashLogic();
            Assert.IsFalse(l.Tick(Fast, 10f, false));
            l.Tick(Slow, 10.2f, true);
            Assert.IsFalse(l.Tick(Fast, 10.4f, true));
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
            Assert.IsFalse(l.Tick(Fast, 205f, true), "still cooling");
            Assert.AreEqual(0f, l.ReadyIn(210f), 1e-4f);
        }

        [Test] public void IsOffered_AndCrackOverride()
        {
            CollectionAssert.Contains(SkillTable.Offerable(WeaponId.Whip), SkillTable.RapidLash);
            Assert.Less(RapidLashLogic.CrackCooldown, WhipController.CrackCooldown);
        }
    }
}
