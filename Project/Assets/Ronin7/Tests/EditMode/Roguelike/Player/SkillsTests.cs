using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Player;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P4-04: pure logic of the eight skills (S1-S8), the Phase Step / Mirror fixes and the Art modal gate.</summary>
    public class SkillsTests
    {
        private GameObject a, b;

        [SetUp]
        public void SetUp()
        {
            a = new GameObject("A");
            b = new GameObject("B");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
            ArtSlots.ModalOpen = null;
            TimeScaleArbiter.ResetForTests();
            Time.timeScale = 1f;
        }

        // ---- S1 Riposte ----
        [Test]
        public void Riposte_MatchingTargetInWindow()
        {
            var r = new RiposteLogic();
            r.Arm(a, 10f);
            Assert.AreEqual(1.75f, r.Consume(a, 11f, out float posture), 1e-5f);
            Assert.AreEqual(2f, posture, 1e-5f);
        }

        [Test]
        public void Riposte_OtherTarget_None_AndKeepsTheRiposte()
        {
            var r = new RiposteLogic();
            r.Arm(a, 10f);
            Assert.AreEqual(1f, r.Consume(b, 10.5f, out _));
            Assert.AreEqual(1.75f, r.Consume(a, 10.6f, out _), 1e-5f);
        }

        [Test]
        public void Riposte_AfterWindow_None()
        {
            var r = new RiposteLogic();
            r.Arm(a, 10f);
            Assert.AreEqual(1f, r.Consume(a, 11.3f, out float posture));
            Assert.AreEqual(1f, posture);
        }

        [Test]
        public void Riposte_ConsumedOnFirstHit()
        {
            var r = new RiposteLogic();
            r.Arm(a, 10f);
            r.Consume(a, 10.1f, out _);
            Assert.AreEqual(1f, r.Consume(a, 10.2f, out _));
        }

        [Test]
        public void Riposte_AppliesInsideBoonGroup_UnderItsCap()
        {
            var mods = a.AddComponent<PlayerCombatModifiers>();
            mods.BoonMultiplier = 1.5f;
            var r = new RiposteLogic();
            r.Arm(b, 0f);
            mods.RiposteBonus = (GameObject v, out float p) => r.Consume(v, 0.1f, out p);
            Assert.AreEqual(2f, mods.DamageMultiplierFor(b, out float posture), 1e-5f, "1.5 x 1.75 capped at the 2x boon cap");
            Assert.AreEqual(2f, posture, 1e-5f);
            Assert.AreEqual(1.5f, mods.DamageMultiplierFor(b, out _), 1e-5f, "consumed");
        }

        // ---- S2 Quick Draw ----
        [Test]
        public void QuickDraw_FastDraw_Primes()
        {
            var q = new QuickDrawLogic();
            q.BeginDraw(0f);
            Assert.IsTrue(q.Tick(5f, 0.2f));
            Assert.AreEqual(2.5f, q.Consume(0.4f), 1e-5f);
        }

        [Test]
        public void QuickDraw_SlowDraw_No()
        {
            var q = new QuickDrawLogic();
            q.BeginDraw(0f);
            q.Tick(3f, 0.1f);
            Assert.IsFalse(q.Tick(6f, 0.3f), "fast too late");
            Assert.AreEqual(1f, q.Consume(0.35f));
        }

        [Test]
        public void QuickDraw_Spent_NeedsResheathe()
        {
            var q = new QuickDrawLogic();
            q.BeginDraw(0f);
            q.Tick(5f, 0.1f);
            q.Consume(0.2f);
            q.BeginDraw(1f); // still drawn: no re-arm
            Assert.AreEqual(QuickDrawState.Spent, q.State);
            q.Resheathe();
            q.BeginDraw(2f);
            Assert.IsTrue(q.Tick(5f, 2.1f));
        }

        [Test]
        public void QuickDraw_Expires_0_6()
        {
            var q = new QuickDrawLogic();
            q.BeginDraw(0f);
            q.Tick(5f, 0.1f);
            Assert.AreEqual(1f, q.Consume(0.61f));
            Assert.AreEqual(QuickDrawState.Spent, q.State);
        }

        // ---- S3 Zanshin ----
        [Test]
        public void Zanshin_CooldownBlocks_AndHasteShortensIt()
        {
            var z = new ZanshinLogic();
            Assert.IsTrue(z.TryTrigger(0f, 1f));
            Assert.IsFalse(z.TryTrigger(4.9f, 1f));
            Assert.IsTrue(z.TryTrigger(5f, 1f));
            var h = new ZanshinLogic();
            h.TryTrigger(0f, PlayerCombatModifiers.CooldownScale(0.4f));
            Assert.IsTrue(h.TryTrigger(3f, 1f), "40% haste: 3 s cooldown");
        }

        [Test]
        public void Zanshin_ExpiresAfter0_6Real()
        {
            var z = new ZanshinLogic();
            z.TryTrigger(0f, 1f);
            Assert.IsFalse(z.Expired(0.59f));
            Assert.IsTrue(z.Expired(0.6f));
        }

        [Test]
        public void Zanshin_ArbitratesWithDeflectAndWeaknessTeach()
        {
            var c = new TimeScaleComposition();
            c.SetRequest(TimeScaleChannel.WeaknessTeach, 0.5f);
            c.SetRequest(TimeScaleChannel.Zanshin, ZanshinLogic.Scale);
            c.SetRequest(TimeScaleChannel.DeflectSlowMo, 0.25f);
            Assert.AreEqual(0.25f, c.EffectiveScale, 1e-5f);
            c.ClearRequest(TimeScaleChannel.DeflectSlowMo); // deflect ends first: Zanshin keeps holding
            Assert.AreEqual(0.4f, c.EffectiveScale, 1e-5f);
            c.ClearRequest(TimeScaleChannel.Zanshin);
            Assert.AreEqual(0.5f, c.EffectiveScale, 1e-5f);
        }

        [Test]
        public void Zanshin_ReleasesOnDisable()
        {
            TimeScaleArbiter.ResetForTests();
            var z = a.AddComponent<ZanshinController>(); // EditMode: no lifecycle callbacks run on their own
            z.OnPerfectParry(new PerfectParry(Vector3.zero, b, 1f));
            Assert.AreEqual(0.4f, TimeScaleArbiter.EffectiveScale, 1e-5f);
            typeof(ZanshinController).GetMethod("OnDisable", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(z, null);
            Assert.AreEqual(1f, TimeScaleArbiter.EffectiveScale, 1e-5f);
        }

        // ---- S4 Charged Slash (P10-03a: overhead hold + downswing) ----
        private static ChargeLogic Overhead(float from, float to)
        {
            var c = new ChargeLogic();
            for (float t = from; t <= to; t += 0.1f) c.Tick(t, true, 0f, 1f);
            return c;
        }

        [Test]
        public void Charge_LeftOverheadEarly_Fails()
        {
            var c = Overhead(0f, 0.3f);
            Assert.AreEqual(ChargeLogic.Result.LeftOverheadEarly, c.Tick(0.4f, false, 9f, 1f));
            Assert.IsFalse(c.Active);
            Assert.AreEqual(0f, c.ReadyIn(0.4f)); // no cooldown spent
        }

        [Test]
        public void Charge_SlowDownswing_WindowExpires()
        {
            var c = Overhead(0f, 0.6f);
            Assert.AreEqual(ChargeLogic.Result.None, c.Tick(0.7f, false, 1f, 1f));
            Assert.AreEqual(ChargeLogic.Result.WindowExpired, c.Tick(0.7f + ChargeLogic.DownswingWindow + 0.01f, false, 1f, 1f));
            Assert.AreEqual(1f, c.PeakDownSpeed, 1e-5f);
        }

        [Test]
        public void Charge_FastDownswing_Fires_Cooldown()
        {
            var c = Overhead(0f, 0.6f);
            Assert.AreEqual(ChargeLogic.Result.Fired, c.Tick(0.7f, false, ChargeLogic.MinDownSwingSpeed, 1f));
            c.Tick(6.6f, true, 0f, 1f);
            Assert.IsFalse(c.Active, "still on cooldown");
            c.Tick(6.8f, true, 0f, 1f);
            Assert.IsTrue(c.Active);
        }

        [Test]
        public void Charge_ReRaisedInWindow_KeepsWaiting()
        {
            var c = Overhead(0f, 0.6f);
            c.Tick(0.7f, false, 0f, 1f);
            Assert.AreEqual(ChargeLogic.Result.None, c.Tick(0.8f, true, 0f, 1f));
            Assert.AreEqual(ChargeLogic.Result.Fired, c.Tick(2f, false, 6f, 1f));
        }

        [Test]
        public void Charge_Haste()
        {
            var c = Overhead(0f, 0.6f);
            c.Tick(0.7f, false, 6f, PlayerCombatModifiers.CooldownScale(0.4f)); // 6 s -> 3.6 s
            Assert.AreEqual(3.6f, c.ReadyIn(0.7f), 1e-4f);
        }

        [Test]
        public void Charge_IsOverhead_NeedsTipAboveHead()
        {
            Assert.IsTrue(ChargeLogic.IsOverhead(1.6f, 1.7f, 2.2f));
            Assert.IsFalse(ChargeLogic.IsOverhead(1.6f, 1.2f, 1.65f), "tip within margin");
            Assert.IsFalse(ChargeLogic.IsOverhead(1.6f, 2.5f, 2.0f), "pointing down");
        }

        [Test]
        public void Charge_DirectionLiesInSwingPlane()
        {
            Vector3 d = ChargeLogic.SlashDirection(new Vector3(0f, 0.5f, 1f), Vector3.forward, Vector3.right);
            Assert.AreEqual(0f, d.y, 1e-4f, "horizontal swing -> horizontal wave");
            Assert.Greater(d.z, 0.99f);
        }

        // ---- S5 Blade Throw ----
        [Test]
        public void Throw_SlowRelease_Resheathes()
        {
            Assert.IsFalse(ThrowLogic.ShouldThrow(3.9f));
        }

        [Test]
        public void Throw_FastRelease_Throws()
        {
            Assert.IsTrue(ThrowLogic.ShouldThrow(4f));
            Assert.AreEqual(9f, ThrowLogic.ThrowVelocity(new Vector3(6f, 0f, 0f)).magnitude, 1e-4f);
        }

        [Test]
        public void Throw_Recall_WithinDuration()
        {
            Vector3 from = new Vector3(0f, 0f, 5f), hand = Vector3.zero;
            Assert.IsFalse(ThrowLogic.RecallDone(0.3f));
            Assert.AreEqual(2.5f, ThrowLogic.RecallPosition(from, hand, 0.175f).z, 1e-4f);
            Assert.IsTrue(ThrowLogic.RecallDone(0.35f));
            Assert.AreEqual(hand, ThrowLogic.RecallPosition(from, hand, 0.5f));
        }

        // ---- S6 Kiai Palm ----
        [Test]
        public void Kiai_BelowSpeed_No()
        {
            Assert.IsFalse(new KiaiLogic().TryFire(3.9f, 0f, 1f));
        }

        [Test]
        public void Kiai_RadiusOnly()
        {
            Assert.IsTrue(KiaiLogic.InRadius(Vector3.zero, new Vector3(2.5f, 0f, 0f)));
            Assert.IsFalse(KiaiLogic.InRadius(Vector3.zero, new Vector3(2.6f, 0f, 0f)));
            Assert.AreEqual(0.4f, KiaiLogic.ShoveDelta(Vector3.zero, new Vector3(1f, 1f, 0f)).magnitude, 1e-5f);
        }

        [Test]
        public void Kiai_Cooldown()
        {
            var k = new KiaiLogic();
            Assert.IsTrue(k.TryFire(5f, 0f, 1f));
            Assert.IsFalse(k.TryFire(5f, 7.9f, 1f));
            Assert.IsTrue(k.TryFire(5f, 8f, 1f));
        }

        [Test]
        public void Kiai_ForwardOnly()
        {
            Assert.IsTrue(KiaiLogic.IsForward(new Vector3(0f, 0f, 5f), Vector3.forward));
            Assert.IsTrue(KiaiLogic.IsForward(new Vector3(1f, 5f, 5f), new Vector3(0f, -0.5f, 1f)), "head pitch ignored");
            Assert.IsFalse(KiaiLogic.IsForward(new Vector3(5f, 0f, 0f), Vector3.forward), "sideways");
            Assert.IsFalse(KiaiLogic.IsForward(new Vector3(0f, 0f, -5f), Vector3.forward), "backward");
        }

        // ---- S7 Chain Hook ----
        [Test]
        public void Chain_YankSlow_No()
        {
            Vector3 hand = new Vector3(0f, 1.2f, 0.6f), head = new Vector3(0f, 1.6f, 0f);
            Assert.IsFalse(ChainLogic.IsYank(new Vector3(0f, 0f, -2f), hand, head, Vector3.forward));
            Assert.IsTrue(ChainLogic.IsYank(new Vector3(0f, 0f, -3f), hand, head, Vector3.forward));
            Assert.IsFalse(ChainLogic.IsYank(new Vector3(3f, 0f, 0f), hand, head, Vector3.forward), "sideways is not a yank");
        }

        [Test]
        public void Chain_PullClampedToStandoff()
        {
            Assert.AreEqual(3f, ChainLogic.PullDelta(Vector3.zero, new Vector3(0f, 0f, 7f)).magnitude, 1e-4f);
            Vector3 near = ChainLogic.PullDelta(Vector3.zero, new Vector3(0f, 0f, 2.5f));
            Assert.AreEqual(1.5f, near.magnitude, 1e-4f, "stops at 1 m");
            Assert.AreEqual(Vector3.zero, ChainLogic.PullDelta(Vector3.zero, new Vector3(0f, 0f, 0.8f)));
        }

        // ---- S8 Element Imbue ----
        [Test]
        public void Imbue_BaseToTip_Triggers()
        {
            var i = new ImbueLogic();
            Assert.IsFalse(i.Tick(0.1f, 0.05f, true, 0f));
            Assert.IsFalse(i.Tick(0.5f, 0.05f, true, 0.2f));
            Assert.IsTrue(i.Tick(0.9f, 0.05f, true, 0.4f));
        }

        [Test]
        public void Imbue_TipToBase_No_AndTooSlow_No()
        {
            var i = new ImbueLogic();
            Assert.IsFalse(i.Tick(0.9f, 0.05f, true, 0f));
            Assert.IsFalse(i.Tick(0.1f, 0.05f, true, 0.2f));
            var slow = new ImbueLogic();
            slow.Tick(0.1f, 0.05f, true, 0f);
            Assert.IsFalse(slow.Tick(0.9f, 0.05f, true, 0.6f));
            Assert.AreEqual(0.5f, ImbueLogic.Along(new Vector3(0.1f, 0f, 0.5f), Vector3.zero, Vector3.forward, out float d), 1e-5f);
            Assert.AreEqual(0.1f, d, 1e-5f);
        }

        [Test]
        public void Imbue_CooldownStartsWhenBuffEnds()
        {
            var i = new ImbueLogic();
            i.Begin(10f);
            Assert.AreEqual(15f, i.ReadyIn(18f), 1e-4f, "8 s buff (to 18) then 15 s cooldown: ready at 33");
            Assert.AreEqual(0f, i.ReadyIn(33f));
        }

        [Test]
        public void Imbue_Expires_AndPicksOwnedElement()
        {
            var i = new ImbueLogic();
            i.Begin(0f);
            Assert.IsTrue(i.Active(7.9f));
            Assert.IsFalse(i.Expired(7.9f));
            Assert.IsTrue(i.Expired(8f));
            Assert.IsFalse(i.Active(8f));
            Assert.AreEqual(ImbueElement.None, ImbueLogic.Pick(ImbueElement.None, ImbueElement.None));
            Assert.AreEqual(ImbueElement.Storm, ImbueLogic.Pick(ImbueElement.Storm, ImbueElement.Storm));
            Assert.AreEqual(ImbueElement.Storm, ImbueLogic.Pick(ImbueElement.Bleed | ImbueElement.Storm, ImbueElement.Bleed));
            var mods = a.AddComponent<PlayerCombatModifiers>();
            Assert.AreEqual(1f, mods.ProcRateScale);
            mods.Imbued = ImbueElement.Bleed;
            Assert.AreEqual(2f, mods.ProcRateScale);
        }

        // ---- Fixes and gate ----
        [Test]
        public void PhaseStep_StickPastDeadzone_ElseHeadForward()
        {
            Vector3 fwd = new Vector3(0f, -0.3f, 1f), right = Vector3.right;
            Assert.AreEqual(Vector3.forward, PhaseStepSolver.BlinkDirection(new Vector2(0.2f, 0f), fwd, right, 0.3f));
            Vector3 d = PhaseStepSolver.BlinkDirection(new Vector2(1f, 0f), fwd, right, 0.3f);
            Assert.AreEqual(1f, d.x, 1e-5f);
        }

        [Test]
        public void PhaseStep_IFrames_0_2s()
        {
            Assert.IsFalse(PhaseStepSolver.IsInvulnerable(1f, -1f));
            Assert.IsTrue(PhaseStepSolver.IsInvulnerable(1.19f, 1f));
            Assert.IsFalse(PhaseStepSolver.IsInvulnerable(1.2f, 1f));
        }

        [Test]
        public void Mirror_AllyDamage_ScalesWithDepthAndBoons()
        {
            Assert.AreEqual(8f, MirrorSummonController.AllyDamage(1f, 1f), 1e-5f);
            Assert.AreEqual(8f * 1.5f * 1.2f, MirrorSummonController.AllyDamage(1.5f, 1.2f), 1e-4f);
        }

        [Test]
        public void ArtSlots_ModalGate_BlocksFire()
        {
            RunState.Reset();
            int fired = 0;
            ArtSlots.Register(ArtId.ChargedSlash, () => fired++);
            ArtSlots.Arm(ArtId.ChargedSlash);
            try
            {
                ArtSlots.ModalOpen = () => true;
                Assert.IsFalse(ArtSlots.TryFire(ArtSlot.Weapon, true, false));
                ArtSlots.ModalOpen = () => false;
                Assert.IsTrue(ArtSlots.TryFire(ArtSlot.Weapon, true, false));
                Assert.AreEqual(1, fired);
            }
            finally
            {
                ArtSlots.Unregister(ArtId.ChargedSlash);
                ArtSlots.Disarm();
                RunState.Reset();
            }
        }

        // ---- P7-02 (BUG-49): a passive granted mid-room turns on at once, not from the next room's Awake ----
        [Test]
        public void GrantAbility_MidScene_EnablesGatedController()
        {
            try
            {
                RunState.Begin(3u);
                var riposte = a.AddComponent<RiposteController>(); // Awake doesn't run in EditMode; call the gate directly
                AbilityAccess.EnableWhenGranted(riposte, AbilityId.Riposte);
                Assert.IsFalse(riposte.enabled, "not held yet");

                RunState.GrantAbility(AbilityId.Zanshin);
                Assert.IsFalse(riposte.enabled, "another ability's grant leaves it off");

                RunState.GrantAbility(AbilityId.Riposte);
                Assert.IsTrue(riposte.enabled, "the mid-room grant enables it");

                var held = b.AddComponent<ZanshinController>();
                AbilityAccess.EnableWhenGranted(held, AbilityId.Zanshin);
                Assert.IsTrue(held.enabled, "an already-held ability stays on");
            }
            finally
            {
                RunState.Reset();
            }
        }
    }
}
