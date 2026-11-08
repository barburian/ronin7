using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P10-00b: Automaton back core, STRIKE ITS BACK hint gate, Juggernaut club parry-tip marker.</summary>
    public class BackCoreAndHintTests
    {
        [Test]
        public void Hint_FirstResistedBackstabHit_ShowsOnce()
        {
            Assert.IsTrue(StrikeBackHint.ShouldShow(WeaknessKind.Backstab, WeaknessResult.Resisted, false));
            Assert.IsFalse(StrikeBackHint.ShouldShow(WeaknessKind.Backstab, WeaknessResult.Resisted, true), "not twice");
            Assert.IsFalse(StrikeBackHint.ShouldShow(WeaknessKind.Backstab, WeaknessResult.Exploited, false), "back hits never show it");
            Assert.IsFalse(StrikeBackHint.ShouldShow(WeaknessKind.HeavyBreak, WeaknessResult.Resisted, false), "other kinds");
        }

        [Test]
        public void Hint_FlagResetsOnRunStart()
        {
            RunState.BackHintShown = true;
            RunState.Begin(123u);
            Assert.IsFalse(RunState.BackHintShown);
            RunState.BackHintShown = true;
            RunState.Reset();
            Assert.IsFalse(RunState.BackHintShown);
        }

        [Test]
        public void Hint_TryShow_OutsideRunDoesNothing()
        {
            RunState.Reset();
            StrikeBackHint.TryShow(WeaknessKind.Backstab, WeaknessResult.Resisted, Vector3.zero);
            Assert.IsFalse(RunState.BackHintShown);
        }

        [Test]
        public void Core_PulseSteadyWhenReduceFlashes_AndBounded()
        {
            for (float t = 0f; t < 2f; t += 0.07f)
            {
                Assert.AreEqual(1f, BackCore.Pulse(t, true));
                float p = BackCore.Pulse(t, false);
                Assert.GreaterOrEqual(p, BackCore.PulseMin - 1e-4f);
                Assert.LessOrEqual(p, BackCore.PulseMax + 1e-4f);
            }
        }

        [Test]
        public void Core_SitsBehindTheBody_FacingBack()
        {
            Vector3 pos = BackCore.Layout(new Vector3(0f, 1f, 0f), new Vector3(1f, 2f, 0.6f));
            Assert.Less(pos.z, -0.3f, "behind the rear face");
            var t = BackCore.Triangles;
            var v = new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f) };
            Assert.Less(Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]).z, 0f, "faces -Z");
        }

        [Test]
        public void TipMarker_LitOnlyInParryableWindup()
        {
            var parry = Strike.Chop;
            var dodge = parry; dodge.unparryable = true;
            var slam = parry; slam.aoeRadius = 2.6f; slam.unparryable = true;
            Assert.IsTrue(ParryTipMarker.ShouldGlow(true, parry));
            Assert.IsFalse(ParryTipMarker.ShouldGlow(false, parry), "off outside windup");
            Assert.IsFalse(ParryTipMarker.ShouldGlow(true, dodge), "unparryable keeps the red eyes");
            Assert.IsFalse(ParryTipMarker.ShouldGlow(true, slam), "ground slam keeps the red eyes");
        }
    }
}
