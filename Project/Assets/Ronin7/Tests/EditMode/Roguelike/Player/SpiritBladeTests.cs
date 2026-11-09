using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Player;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P10-04a Spirit Blade: tap gesture, one-hit guard, cooldown-from-end, and the IncomingGuard slot.</summary>
    public class SpiritBladeTests
    {
        private SpiritBladeLogic l;
        private const float Near = 0.05f, Far = 0.5f;

        [SetUp] public void SetUp() { l = new SpiritBladeLogic(); IncomingGuard.Handler = null; }
        [TearDown] public void TearDown() { IncomingGuard.Handler = null; }

        [Test] public void Tap_EnteringRadiusWithOpenGrip_Casts()
        {
            Assert.AreEqual(SpiritBladeLogic.Tap.None, l.Sample(Far, false, 0f, 1f));
            Assert.AreEqual(SpiritBladeLogic.Tap.Cast, l.Sample(Near, false, 0.1f, 1f));
            Assert.IsTrue(l.Guarding);
        }

        [Test] public void Tap_GripSqueezed_IsADrawNotACast()
        {
            Assert.AreEqual(SpiritBladeLogic.Tap.Gripped, l.Sample(Near, true, 0f, 1f));
            Assert.IsFalse(l.Guarding);
        }

        [Test] public void Tap_HandStayingInsideRadius_DoesNotRetrigger()
        {
            l.Sample(Near, true, 0f, 1f);
            Assert.AreEqual(SpiritBladeLogic.Tap.None, l.Sample(Near, false, 0.1f, 1f));
        }

        [Test] public void Rearm_HandAlreadyAtHip_CountsAsEntry()
        {
            l.Sample(Near, true, 0f, 1f);
            l.Rearm();
            Assert.AreEqual(SpiritBladeLogic.Tap.Cast, l.Sample(Near, false, 0.1f, 1f));
        }

        [Test] public void Guard_EatsExactlyOneHit()
        {
            l.Sample(Near, false, 0f, 1f);
            Assert.IsTrue(l.TryConsume(1f));
            Assert.IsFalse(l.Guarding);
            Assert.IsFalse(l.TryConsume(1.1f));
        }

        [Test] public void Guard_UnusedExpiresAfterFiveSeconds()
        {
            l.Sample(Near, false, 10f, 1f);
            Assert.IsFalse(l.Tick(14.9f));
            Assert.IsTrue(l.Tick(15f));
            Assert.IsFalse(l.Guarding);
            Assert.IsFalse(l.TryConsume(15.1f));
        }

        [Test] public void Cooldown_StartsWhenGuardEnds_NotAtCast()
        {
            l.Sample(Near, false, 0f, 1f);
            Assert.AreEqual(SpiritBladeLogic.Cooldown, l.ReadyIn(3f), "full cooldown shown while the guard is up");
            l.TryConsume(3f);
            Assert.AreEqual(20f, l.ReadyIn(3f), 1e-4f);
            Assert.AreEqual(10f, l.ReadyIn(13f), 1e-4f);
            l.Sample(Far, false, 13f, 1f);
            Assert.AreEqual(SpiritBladeLogic.Tap.Cooldown, l.Sample(Near, false, 13.1f, 1f));
            l.Sample(Far, false, 23f, 1f);
            Assert.AreEqual(SpiritBladeLogic.Tap.Cast, l.Sample(Near, false, 23f, 1f));
        }

        [Test] public void Cooldown_AbilityHasteScalesIt()
        {
            l.Sample(Near, false, 0f, 0.5f);
            l.TryConsume(1f);
            Assert.AreEqual(10f, l.ReadyIn(1f), 1e-4f);
        }

        [Test] public void End_Early_StillStartsCooldown()
        {
            l.Sample(Near, false, 0f, 1f);
            l.End(2f);
            Assert.AreEqual(20f, l.ReadyIn(2f), 1e-4f);
        }

        [Test] public void IncomingGuard_UnparryableNeverBlocked_NoHandlerNeverBlocks()
        {
            Assert.IsFalse(IncomingGuard.TryBlock(null, Vector3.zero, false));
            int calls = 0;
            IncomingGuard.Handler = (a, p) => { calls++; return true; };
            Assert.IsFalse(IncomingGuard.TryBlock(null, Vector3.zero, true));
            Assert.AreEqual(0, calls);
            Assert.IsTrue(IncomingGuard.TryBlock(null, Vector3.zero, false));
            Assert.AreEqual(1, calls);
        }

        [Test] public void SpiritBlade_IsImplementedAndOffered()
        {
            Assert.IsTrue(SkillTable.Implemented(SkillTable.SpiritBlade));
            CollectionAssert.Contains(SkillTable.Offerable(WeaponId.TwinWakizashi), SkillTable.SpiritBlade);
        }
    }
}
