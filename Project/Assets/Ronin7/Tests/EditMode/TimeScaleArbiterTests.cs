using NUnit.Framework;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>
    /// Covers the thin <c>Time.*</c>-facing applier in <see cref="TimeScaleArbiter"/>: baseline capture
    /// on first use and that <c>Time.timeScale</c>/<c>Time.fixedDeltaTime</c> track the composed
    /// <see cref="TimeScaleArbiter.EffectiveScale"/>. The pure MIN-composition logic itself (replace-not-
    /// stack, the Overdrive/deflect regression scenarios) is covered here too
    /// without touching real Time state; this class only verifies the arbiter's wiring on top of it.
    /// </summary>
    public class TimeScaleArbiterTests
    {
        private float originalFixedDeltaTime;

        [SetUp]
        public void SetUp()
        {
            // Reset BEFORE each test too: a baseline captured earlier in the session (another
            // fixture, or an editor play-mode run) differs from the current Time.fixedDeltaTime by
            // float32 write-back rounding (~5e-9), which failed RestoresBaselineExactly's 1e-9
            // assert only in full-suite order. Fresh capture per test makes the fixture
            // order-independent.
            TimeScaleArbiter.ResetForTests();
            originalFixedDeltaTime = Time.fixedDeltaTime;
        }

        [TearDown]
        public void TearDown()
        {
            TimeScaleArbiter.ResetForTests();
            Time.timeScale = 1f;
            Time.fixedDeltaTime = originalFixedDeltaTime;
        }

        [Test]
        public void ResetForTests_RestoresFixedDeltaTime()
        {
            float baseline = Time.fixedDeltaTime;
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.35f);

            TimeScaleArbiter.ResetForTests();

            Assert.AreEqual(baseline, Time.fixedDeltaTime, 1.5e-8f);
            Assert.AreEqual(1f, Time.timeScale, 1e-6f);
        }

        [Test]
        public void SetRequest_AppliesScaleToTimeTimeScale()
        {
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.35f);

            Assert.AreEqual(0.35f, Time.timeScale, 1e-6f);
            Assert.AreEqual(0.35f, TimeScaleArbiter.EffectiveScale, 1e-6f);
        }

        [Test]
        public void SetRequest_DerivesFixedDeltaTimeFromCapturedBaseline()
        {
            float baseline = Time.fixedDeltaTime;

            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.35f);

            Assert.AreEqual(baseline * 0.35f, Time.fixedDeltaTime, 1e-6f);
        }

        [Test]
        public void ClearRequest_AfterOnlyRequest_RestoresBaselineExactly()
        {
            float baseline = Time.fixedDeltaTime;
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.35f);

            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Overdrive);

            Assert.AreEqual(1f, Time.timeScale);
            // Within one Fixed Timestep quantum, not exact: Unity's fixedDeltaTime setter converts
            // the float to a rational tick count (1/141120000s units), so a write-then-read never
            // round-trips bit-exactly — each restore may land one ~7.1e-9 tick away. Asserting
            // tighter than the quantum made this test fail whenever the session's timestep sat on
            // a rounding boundary (reliably after any editor play session).
            Assert.AreEqual(baseline, Time.fixedDeltaTime, 1.5e-8f);
        }

        [Test]
        public void ClearRequest_OneOfTwoOverlapping_LeavesTheOtherApplied()
        {
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.35f);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.DeflectSlowMo, 0.25f);

            TimeScaleArbiter.ClearRequest(TimeScaleChannel.DeflectSlowMo);

            Assert.AreEqual(0.35f, Time.timeScale, 1e-6f,
                "Releasing deflect's request while Overdrive is still active must not snap timeScale to 1 (regression a).");
        }

        [Test]
        public void ClearRequest_BaselineNeverCorruptedByOverlappingActivation_RestoresExactlyRegardlessOfOrder()
        {
            float baseline = Time.fixedDeltaTime;
            // Deflect slow-mo first (as in regression b), Overdrive activates while it's still scaled.
            TimeScaleArbiter.SetRequest(TimeScaleChannel.DeflectSlowMo, 0.25f);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.35f);

            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Overdrive);
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.DeflectSlowMo);

            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(baseline, Time.fixedDeltaTime, 1e-9f,
                "fixedDeltaTime must return to the original baseline, not one derived from an already-scaled snapshot (regression b).");
        }

        [Test]
        public void ZeroScale_KeepsBaselineFixedDelta()
        {
            float baseline = Time.fixedDeltaTime;
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Pause, 0f);

            Assert.AreEqual(0f, Time.timeScale);
            Assert.AreEqual(baseline, Time.fixedDeltaTime, 1e-9f, "fixedDeltaTime = 0 is invalid; a pause keeps the baseline.");

            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Pause);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.AreEqual(baseline, Time.fixedDeltaTime, 1e-9f);
        }

        [Test]
        public void TwoOverlappingRequests_MinWins_AndReleasingOneRestoresTheOther()
        {
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.35f);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.DeflectSlowMo, 0.25f);
            Assert.AreEqual(0.25f, TimeScaleArbiter.EffectiveScale, 1e-6f);

            TimeScaleArbiter.ClearRequest(TimeScaleChannel.DeflectSlowMo);
            Assert.AreEqual(0.35f, TimeScaleArbiter.EffectiveScale, 1e-6f);
        }

        [Test]
        public void SameChannelUpdate_ReplacesNotStacks()
        {
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.35f);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.5f);
            Assert.AreEqual(0.5f, TimeScaleArbiter.EffectiveScale, 1e-6f);

            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Overdrive);
            Assert.AreEqual(1f, TimeScaleArbiter.EffectiveScale, "one ClearRequest fully releases the channel");
        }

        [Test]
        public void ClearRequest_UnknownChannel_IsNoOp()
        {
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.35f);
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.DeflectSlowMo);
            Assert.AreEqual(0.35f, TimeScaleArbiter.EffectiveScale, 1e-6f);
        }

        [Test]
        public void Pause_ZeroWins()
        {
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.35f);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Pause, 0f);
            Assert.AreEqual(0f, TimeScaleArbiter.EffectiveScale, 1e-6f);

            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Pause);
            Assert.AreEqual(0.35f, TimeScaleArbiter.EffectiveScale, 1e-6f);
        }

        // ---- Player clock (Beta B1) ----

        [TestCase(TimeScaleChannel.Overdrive)]
        [TestCase(TimeScaleChannel.Zanshin)]
        [TestCase(TimeScaleChannel.DeflectSlowMo)]
        [TestCase(TimeScaleChannel.WeaknessTeach)]
        public void EnemySlow_LeavesThePlayerAtFullSpeed(TimeScaleChannel channel)
        {
            TimeScaleArbiter.SetRequest(channel, 0.3f);
            Assert.AreEqual(0.3f, Time.timeScale, 1e-6f, "the world slows");
            Assert.AreEqual(1f, TimeScaleArbiter.PlayerScale);
            Assert.AreEqual(Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime), TimeScaleArbiter.PlayerDeltaTime);
        }

        [Test]
        public void PauseAndSkillPanel_HoldThePlayerToo_EvenDuringASlow()
        {
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.3f);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Zanshin, 0.2f);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.SkillPanel, 0.5f);
            Assert.AreEqual(0.5f, TimeScaleArbiter.PlayerScale, "the panel's own scale, not the stronger enemy slow");
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Pause, 0f);
            Assert.AreEqual(0f, TimeScaleArbiter.PlayerDeltaTime);
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Pause);
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.SkillPanel);
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Overdrive);
            Assert.AreEqual(1f, TimeScaleArbiter.PlayerScale);
            Assert.AreEqual(0.2f, TimeScaleArbiter.EffectiveScale, 1e-6f, "the other slow still runs");
        }

        [Test]
        public void PlayerClock_IsUnityTime_WhileNothingSlows()
        {
            Assert.AreEqual(Time.time, TimeScaleArbiter.PlayerTime);
            Assert.AreEqual(Time.deltaTime, TimeScaleArbiter.PlayerDeltaTime);
        }

        [Test]
        public void PlayerTime_NeverJumps_WhenSlowsStartOverlapAndEnd()
        {
            float t = TimeScaleArbiter.PlayerTime;
            void Same(string step) => Assert.AreEqual(t, TimeScaleArbiter.PlayerTime, 1e-3f, step);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.3f); Same("slow starts");
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Zanshin, 0.2f); Same("second slow");
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Pause, 0f); Same("paused");
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Overdrive); Same("one ends while paused");
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Pause); Same("unpaused");
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Zanshin); Same("all over");
        }

        [TestCase(0.02f, 0.5f, 0.01f)]
        [TestCase(0.02f, 0f, 0.02f)]
        [TestCase(0.02f, -1f, 0.02f)]
        public void FixedDeltaFor_NonPositiveScaleKeepsBaseline(float baseline, float scale, float expected)
        {
            Assert.AreEqual(expected, TimeScaleArbiter.FixedDeltaFor(baseline, scale), 1e-7f);
        }
    }
}
