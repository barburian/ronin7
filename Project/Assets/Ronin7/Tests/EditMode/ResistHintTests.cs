using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P10-00b: resist call-out gate, shoulder arrows.</summary>
    public class ResistHintTests
    {
        [Test]
        public void Hint_FirstResistedHitOfEachKind_ShowsOnce()
        {
            Assert.IsTrue(ResistHint.ShouldShow(WeaknessKind.Recovery, WeaknessResult.Resisted, 0));
            Assert.IsFalse(ResistHint.ShouldShow(WeaknessKind.Recovery, WeaknessResult.Resisted, 1 << (int)WeaknessKind.Recovery), "not twice");
            Assert.IsFalse(ResistHint.ShouldShow(WeaknessKind.Recovery, WeaknessResult.Exploited, 0), "a good hit never shows it");
            Assert.IsTrue(ResistHint.ShouldShow(WeaknessKind.HeavyBreak, WeaknessResult.Resisted, 1 << (int)WeaknessKind.Recovery), "each kind has its own");
            Assert.IsFalse(ResistHint.ShouldShow(WeaknessKind.None, WeaknessResult.Resisted, 0), "nothing to say");
            Assert.IsTrue(ResistHint.ShouldShow(WeaknessKind.HeavyBreak, WeaknessResult.Resisted, ResistHint.Bit(WeaknessKind.HeavyBreak, true)), "a shield seen earlier does not eat The Warden's tip");
        }

        [Test]
        public void Hint_FlagResetsOnRunStart()
        {
            RunState.ResistHintsShown = 6;
            RunState.Begin(123u);
            Assert.AreEqual(0, RunState.ResistHintsShown);
            RunState.ResistHintsShown = 6;
            RunState.Reset();
            Assert.AreEqual(0, RunState.ResistHintsShown);
        }

        [Test]
        public void Hint_TryShow_OutsideRunDoesNothing()
        {
            RunState.Reset();
            ResistHint.TryShow(WeaknessKind.Recovery, WeaknessResult.Resisted, Vector3.zero);
            Assert.AreEqual(0, RunState.ResistHintsShown);
        }

        [Test]
        public void Hint_TwoKindsAtOnce_TheSecondWaitsForTheFirst()
        {
            RunState.Begin(1u);
            try
            {
                UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Destroy may not be called from edit mode"));
                UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Destroy may not be called from edit mode"));
                ResistHint.TryShow(WeaknessKind.HeavyBreak, WeaknessResult.Resisted, Vector3.zero);
                ResistHint.TryShow(WeaknessKind.PostureOnly, WeaknessResult.Resisted, Vector3.zero);
                Assert.AreEqual(1 << (int)WeaknessKind.HeavyBreak, RunState.ResistHintsShown);
                Object.DestroyImmediate(GameObject.Find("ResistHint"));
                ResistHint.TryShow(WeaknessKind.PostureOnly, WeaknessResult.Resisted, Vector3.zero);
                Assert.AreNotEqual(0, RunState.ResistHintsShown & (1 << (int)WeaknessKind.PostureOnly));
            }
            finally
            {
                Object.DestroyImmediate(GameObject.Find("ResistHint"));
                RunState.Reset();
            }
        }

        [TestCase(WeaknessKind.HeavyBreak)]
        [TestCase(WeaknessKind.HeavyBreak, true)]
        [TestCase(WeaknessKind.Recovery)]
        [TestCase(WeaknessKind.Alternating)]
        [TestCase(WeaknessKind.ParryGate)]
        [TestCase(WeaknessKind.CounterHit)]
        [TestCase(WeaknessKind.PostureOnly)]
        public void Hint_TextFitsItsBox_AndTheView(WeaknessKind kind, bool shield = false)
        {
            var go = new GameObject("HintMeasure");
            try
            {
                var t = go.AddComponent<TMPro.TextMeshPro>();
                t.rectTransform.sizeDelta = ResistHint.Box;
                t.fontStyle = TMPro.FontStyles.Bold;
                t.fontSize = ResistHint.FontSize;
                t.text = ResistHint.Text(kind, shield);
                t.ForceMeshUpdate();
                Assert.IsFalse(t.isTextOverflowing, "fits its box");
                // Half the text plus the largest side offset must stay inside the ~45 deg half view of a Quest.
                float deg = 2f * Mathf.Atan(t.textBounds.size.x * 0.5f / ResistHint.Distance) * Mathf.Rad2Deg;
                Assert.Less(deg * 0.5f + ResistHint.MaxSideDeg, 35f);
                Assert.Greater(deg, 15f, "still a big, readable call-out");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase(0f, 0f)]
        [TestCase(80f, 0f)]
        [TestCase(-170f, 20f)]
        [TestCase(5f, -40f)]
        [TestCase(0f, 88f)]
        public void Hint_Place_StaysInViewAtItsDistance(float hitYaw, float lookPitch)
        {
            Vector3 head = new Vector3(1f, 1.6f, -2f);
            Vector3 view = Quaternion.Euler(-lookPitch, 0f, 0f) * Vector3.forward;
            Vector3 hit = head + Quaternion.Euler(0f, hitYaw, 0f) * Vector3.forward * 0.8f + Vector3.down * 0.3f;
            Vector3 p = ResistHint.Place(head, view, hit) - head;
            Assert.AreEqual(ResistHint.Distance, p.magnitude, 1e-3f);
            float side = Vector3.SignedAngle(Vector3.forward, Vector3.ProjectOnPlane(p, Vector3.up), Vector3.up);
            Assert.LessOrEqual(Mathf.Abs(side), ResistHint.MaxSideDeg + 0.01f);
            if (Mathf.Abs(hitYaw) > 1f) Assert.AreEqual(Mathf.Sign(hitYaw), Mathf.Sign(side), "leans toward the hit");
        }

        [Test]
        public void SideArrows_ShrinkUpClose_UnchangedAtRange()
        {
            Assert.AreEqual(1f, Enemy.SideMarkScale(2.2f), 1e-4f);
            Assert.AreEqual(1f, Enemy.SideMarkScale(6f));
            Assert.AreEqual(0.5f, Enemy.SideMarkScale(1.1f), 1e-4f);
            Assert.Greater(Enemy.SideMarkScale(0f), 0f, "never vanishes");
        }
    }
}
