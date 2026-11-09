using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Player;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P10-04b Shield Bash Wave: forward-punch gesture, cone test, cooldown from the cast.</summary>
    public class ShieldBashWaveTests
    {
        private static readonly Vector3 Fwd = Vector3.forward;

        [Test] public void Gesture_SlowPunchDoesNotCast()
        {
            var l = new ShieldBashLogic();
            Assert.IsFalse(l.TryFire(ShieldBashLogic.MinSpeed - 0.1f, 0f, 1f));
            Assert.IsTrue(l.TryFire(ShieldBashLogic.MinSpeed, 0f, 1f));
        }

        [Test] public void Gesture_MustBeForwardOfTheHead()
        {
            Assert.IsTrue(ShieldBashLogic.IsForward(new Vector3(0f, 0f, 4f), Fwd));
            Assert.IsFalse(ShieldBashLogic.IsForward(new Vector3(4f, 0f, 0f), Fwd));
            Assert.IsFalse(ShieldBashLogic.IsForward(new Vector3(0f, 0f, -4f), Fwd));
        }

        [Test] public void Cone_RangeAndAngle()
        {
            Vector3 o = new Vector3(1f, 1f, 1f);
            Assert.IsTrue(ShieldBashLogic.InCone(o, Fwd, o + new Vector3(0f, -1f, 2.9f)), "ahead, height ignored");
            Assert.IsFalse(ShieldBashLogic.InCone(o, Fwd, o + new Vector3(0f, 0f, 3.1f)), "past range");
            Assert.IsTrue(ShieldBashLogic.InCone(o, Fwd, o + new Vector3(2f, 0f, 2.1f)), "just inside 45 deg");
            Assert.IsFalse(ShieldBashLogic.InCone(o, Fwd, o + new Vector3(2.1f, 0f, 2f)), "just outside 45 deg");
            Assert.IsFalse(ShieldBashLogic.InCone(o, Fwd, o + new Vector3(0f, 0f, -1f)), "behind");
        }

        [Test] public void Cone_UsesYawOnlyForward()
        {
            Assert.IsTrue(ShieldBashLogic.InCone(Vector3.zero, new Vector3(0f, -0.9f, 1f), new Vector3(0f, 0f, 2f)));
        }

        [Test] public void Cooldown_StartsAtCast_AbilityHasteScalesIt()
        {
            var l = new ShieldBashLogic();
            l.TryFire(5f, 100f, 0.5f);
            Assert.AreEqual(5f, l.ReadyIn(100f), 1e-4f);
            Assert.IsFalse(l.TryFire(5f, 104f, 0.5f));
            Assert.IsTrue(l.TryFire(5f, 105f, 0.5f));
        }

        [Test] public void IsImplementedAndOffered()
        {
            Assert.IsTrue(SkillTable.Implemented(SkillTable.ShieldBashWave));
            CollectionAssert.Contains(SkillTable.Offerable(WeaponId.PolearmShield), SkillTable.ShieldBashWave);
        }
    }
}
