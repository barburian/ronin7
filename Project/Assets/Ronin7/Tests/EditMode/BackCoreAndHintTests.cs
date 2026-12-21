using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P10-00b: Automaton back core, STRIKE ITS BACK hint gate.</summary>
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
        public void Hint_TextFitsItsBox_AndTheView()
        {
            var go = new GameObject("HintMeasure");
            try
            {
                var t = go.AddComponent<TMPro.TextMeshPro>();
                t.rectTransform.sizeDelta = StrikeBackHint.Box;
                t.fontStyle = TMPro.FontStyles.Bold;
                t.fontSize = StrikeBackHint.FontSize;
                t.text = StrikeBackHint.Text;
                t.ForceMeshUpdate();
                Assert.IsFalse(t.isTextOverflowing, "fits its box");
                // A resisted hit lands ~1.3 m from the eyes: keep the line under ~50 deg of a ~90 deg Quest view.
                float deg = 2f * Mathf.Atan(t.textBounds.size.x * 0.5f / 1.3f) * Mathf.Rad2Deg;
                Assert.Less(deg, 50f);
                Assert.Greater(deg, 25f, "still a big, readable call-out");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void WantsBackCore_CachedPerDefinition_NoPerFrameAlloc()
        {
            var go = new GameObject("BackCoreEnemy");
            var automaton = ScriptableObject.CreateInstance<EnemyDefinition>();
            automaton.name = "RL_HumanoidAutomaton"; automaton.weakness = WeaknessKind.Backstab;
            var other = ScriptableObject.CreateInstance<EnemyDefinition>();
            other.name = "RL_HumanoidAutomaton"; other.weakness = WeaknessKind.HeavyBreak;
            try
            {
                var enemy = go.AddComponent<Enemy>();
                enemy.Configure(automaton);
                Assert.IsTrue(enemy.WantsBackCore);
                bool sink = false;
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 1000; i++) sink ^= enemy.WantsBackCore;
                Assert.AreEqual(0, System.GC.GetAllocatedBytesForCurrentThread() - before);
                enemy.Configure(other);
                Assert.IsFalse(enemy.WantsBackCore, "cache resets when the definition changes");
                Assert.IsNotNull(sink.ToString());
            }
            finally
            {
                Object.DestroyImmediate(go); Object.DestroyImmediate(automaton); Object.DestroyImmediate(other);
            }
        }
    }
}
