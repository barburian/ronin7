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

        [SetUp] public void SetUp() { l = new SpiritBladeLogic(); IncomingGuard.Handler = null; IncomingGuard.RedShield = null; }
        [TearDown] public void TearDown() { IncomingGuard.Handler = null; IncomingGuard.RedShield = null; }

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
            Assert.IsFalse(l.TryConsume(1.1f));
            Assert.IsTrue(l.TryCut(new object(), Vector3.zero, Vector3.zero, 1.2f), "it keeps attacking after the block");
            Assert.IsTrue(l.Tick(5f), "and still ends on time");
            l.Sample(Far, false, 30f, 1f);
            l.Sample(Near, false, 30.1f, 1f);
            Assert.IsTrue(l.TryConsume(31f), "a new cast can block again");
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
            l.End(3f);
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
            l.End(1f);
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

        [Test] public void IncomingGuard_RaisedShieldStopsRedStrikesOnly()
        {
            IncomingGuard.RedShield = a => true;
            Assert.IsTrue(IncomingGuard.TryBlock(null, Vector3.zero, true));
            Assert.IsFalse(IncomingGuard.TryBlock(null, Vector3.zero, false), "normal strikes keep the parry rules");
        }

        [Test] public void Shield_CoversOnlyTowardTheAttacker_AndOnlyWhenRaised()
        {
            Vector3 head = new Vector3(0f, 1.6f, 0f), front = new Vector3(0f, 0f, 2f);
            Assert.IsTrue(ShieldBashLogic.Covers(head, new Vector3(-0.15f, 1.2f, 0.35f), front));
            Assert.IsFalse(ShieldBashLogic.Covers(head, new Vector3(-0.15f, 0.8f, 0.35f), front), "hanging low");
            Assert.IsFalse(ShieldBashLogic.Covers(head, new Vector3(-0.15f, 1.2f, 0.35f), -front), "attacked from behind");
        }

        [Test] public void Tap_CountsAlongTheWholeHandle()
        {
            Assert.AreEqual(0.05f, SpiritBladeLogic.HiltDistance(new Vector3(0.05f, 0f, 0.16f), Vector3.zero, Vector3.forward), 1e-4f, "at the guard");
            Assert.AreEqual(0.14f, SpiritBladeLogic.HiltDistance(new Vector3(0f, 0f, 0.3f), Vector3.zero, Vector3.forward), 1e-4f, "up the blade");
        }

        [Test] public void Orbit_StaysOnTheCircle_AndLaps()
        {
            Assert.AreEqual(SpiritBladeLogic.OrbitRadius, SpiritBladeLogic.OrbitOffset(0.37f).magnitude, 1e-4f);
            Assert.AreEqual(0f, Vector3.Distance(SpiritBladeLogic.OrbitOffset(0f), SpiritBladeLogic.OrbitOffset(SpiritBladeLogic.LapSeconds)), 1e-4f);
        }

        [Test] public void Strike_CutsTheEnemy_AndStaysOffThePlayer()
        {
            Vector3 enemy = new Vector3(0f, 0f, 1.2f);
            l.Sample(Near, false, 0f, 1f);
            for (float t = 0f; t < 0.8f; t += 0.05f)
            {
                Vector3 off = SpiritBladeLogic.StrikeOffset(-enemy, t);
                Assert.GreaterOrEqual((enemy + off).magnitude, 0.7f, "hilt clear of the player at " + t);
                Assert.IsTrue(l.TryCut(new object(), enemy + off - off.normalized * SpiritBladeLogic.MidBlade, enemy, 0.5f), "in reach at " + t);
            }
        }

        [Test] public void Cut_EveryHalfSecondPerEnemy_OnlyInReach_OnlyWhileGuarding()
        {
            object a = new object(), b = new object();
            Assert.IsFalse(l.TryCut(a, Vector3.zero, Vector3.zero, 0f), "no guard up");
            l.Sample(Near, false, 0f, 1f);
            Assert.IsTrue(l.TryCut(a, Vector3.zero, new Vector3(0.5f, 9f, 0f), 0.1f), "height ignored");
            Assert.IsFalse(l.TryCut(a, Vector3.zero, Vector3.zero, 0.5f), "same enemy too soon");
            Assert.IsTrue(l.TryCut(b, Vector3.zero, Vector3.zero, 1f), "another enemy");
            Assert.IsFalse(l.TryCut(b, Vector3.zero, new Vector3(0.7f, 0f, 0f), 3f), "out of reach");
            Assert.IsTrue(l.TryCut(a, Vector3.zero, Vector3.zero, 0.7f));
        }

        [Test] public void SpiritBlade_IsImplementedAndOffered()
        {
            CollectionAssert.Contains(SkillTable.Offerable(WeaponId.TwinWakizashi), SkillTable.SpiritBlade);
        }

        [Test]
        public void ReadyIn_WhileGuarding_IsHasteScaled()
        {
            Assert.AreEqual(SpiritBladeLogic.Tap.Cast, l.Sample(Near, false, 0f, 0.5f));
            Assert.AreEqual(10f, l.ReadyIn(1f), 1e-4f, "AbilityHaste 0.5: the readout shows the 10 s that will run, not 20");
            l.End(1f);
            Assert.AreEqual(10f, l.ReadyIn(1f), 1e-4f, "no jump when the guard ends");
        }
    }
}
