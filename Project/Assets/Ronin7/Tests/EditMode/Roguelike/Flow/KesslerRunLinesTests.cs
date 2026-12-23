using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Flow;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P6-04: Kessler run-end line bank, boss intro/phase lines, outcome keying and the no-repeat rule.</summary>
    public class KesslerRunLinesTests
    {
        private static readonly KesslerOutcome[] All =
            (KesslerOutcome[])System.Enum.GetValues(typeof(KesslerOutcome));

        [Test]
        public void EveryOutcome_HasThreeOrMoreNonEmptyDistinctVariants()
        {
            foreach (var o in All)
            {
                var lines = KesslerRunLines.Variants(o);
                Assert.GreaterOrEqual(lines.Length, 3, o.ToString());
                var seen = new System.Collections.Generic.HashSet<string>();
                foreach (var l in lines)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(l.Text), o.ToString());
                    Assert.AreEqual("Kessler", l.Speaker);
                    Assert.IsTrue(seen.Add(l.Clip), "duplicate clip " + l.Clip);
                }
            }
        }

        [Test]
        public void EveryBoss_HasIntro_AndOneLinePerPhaseSwap()
        {
            const int bosses = 9; // P13-13: + the Broker (Velorum), Vane (The Tide), Maelgorn (Obsidian Throne)
            for (int s = 0; s < bosses; s++)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(KesslerRunLines.BossIntro(s).Text), "intro " + s);
                Assert.IsNotNull(KesslerRunLines.BossPhase(s, 1), "phase 1 of sector " + s);
            }
            const int maelgorn = (int)SectorId.ObsidianThrone; // the only three-phase boss
            for (int s = 0; s < bosses; s++) Assert.AreEqual(s == maelgorn, KesslerRunLines.BossPhase(s, 2) != null, "second swap line of sector " + s);
            Assert.IsNull(KesslerRunLines.BossPhase(maelgorn, 3));
            Assert.IsNull(KesslerRunLines.BossPhase(1, 0));
            Assert.IsNull(KesslerRunLines.BossPhase(bosses, 1));
            Assert.AreEqual("Kaelen", KesslerRunLines.BossIntro((int)SectorId.IronDojo).Speaker);
            Assert.AreEqual("Aldric", KesslerRunLines.BossIntro((int)SectorId.BoneCanyon).Speaker);
            Assert.AreEqual("Sever", KesslerRunLines.BossIntro((int)SectorId.NinefoldMines).Speaker);
            Assert.AreEqual("Broker", KesslerRunLines.BossIntro((int)SectorId.Velorum).Speaker);
            Assert.AreEqual("Vane", KesslerRunLines.BossIntro((int)SectorId.Tide).Speaker);
            Assert.AreEqual("Maelgorn", KesslerRunLines.BossIntro(maelgorn).Speaker);
        }

        [Test]
        public void AllClipNames_AreUnique()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var l in KesslerRunLines.AllLines()) Assert.IsTrue(seen.Add(l.Clip), l.Clip);
        }

        [Test]
        public void AllLines_HaveTextAndSpeaker()
        {
            foreach (var l in KesslerRunLines.AllLines())
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(l.Text), l.Clip);
                Assert.IsFalse(string.IsNullOrWhiteSpace(l.Speaker), l.Clip);
            }
        }

        [Test]
        public void EverySector_HasTwoIntros_AndItsOwnBossWithTwoIntros()
        {
            var speakers = new System.Collections.Generic.HashSet<string>();
            foreach (SectorId s in System.Enum.GetValues(typeof(SectorId)))
            {
                Assert.GreaterOrEqual(KesslerRunLines.SectorIntros(s).Length, 2, s.ToString());
                Assert.GreaterOrEqual(KesslerRunLines.BossIntroCount((int)s), 2, s.ToString());
                Assert.AreNotEqual(KesslerRunLines.BossIntro((int)s, 0).Text, KesslerRunLines.BossIntro((int)s, 1).Text, s.ToString());
                Assert.IsTrue(speakers.Add(KesslerRunLines.BossIntro((int)s).Speaker), s + " falls back to another sector's boss");
            }
        }

        [Test]
        public void EverySkill_HasALine()
        {
            foreach (var f in typeof(SkillTable).GetFields())
                if (f.IsLiteral && f.FieldType == typeof(string))
                    Assert.IsNotNull(KesslerRunLines.SkillPicked((string)f.GetRawConstantValue()), f.Name);
            Assert.IsNull(KesslerRunLines.SkillPicked("art.unknown"));
        }

        [Test]
        public void RunVoice_PicksForEveryOutcome_WithoutRepeating()
        {
            var go = new UnityEngine.GameObject("voice");
            try
            {
                var voice = go.AddComponent<RunVoice>();
                foreach (var o in All)
                {
                    string first = voice.PickOutcome(o).Clip;
                    Assert.AreNotEqual(first, voice.PickOutcome(o).Clip, o.ToString());
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [TestCase(true, SectorId.SilentGarden, false, 2, KesslerOutcome.WonHeat)]
        [TestCase(true, SectorId.SilentGarden, true, 0, KesslerOutcome.Won)]
        [TestCase(false, SectorId.Rust, true, 0, KesslerOutcome.FirstRun)]
        [TestCase(false, SectorId.Rust, false, 0, KesslerOutcome.DiedRust)]
        [TestCase(false, SectorId.Program, false, 0, KesslerOutcome.DiedProgram)]
        [TestCase(false, SectorId.SilentGarden, false, 0, KesslerOutcome.DiedGarden)]
        [TestCase(false, SectorId.IronDojo, false, 0, KesslerOutcome.DiedIronDojo)]
        [TestCase(false, SectorId.BoneCanyon, false, 0, KesslerOutcome.DiedBoneCanyon)]
        [TestCase(false, SectorId.NinefoldMines, false, 0, KesslerOutcome.DiedNinefold)]
        [TestCase(false, SectorId.Velorum, false, 0, KesslerOutcome.DiedVelorum)]
        [TestCase(false, SectorId.Tide, false, 0, KesslerOutcome.DiedTide)]
        [TestCase(false, SectorId.ObsidianThrone, false, 0, KesslerOutcome.DiedObsidianThrone)]
        public void Outcome_KeysBySectorWinAndHeat(bool won, SectorId sector, bool first, int heat, KesslerOutcome expected)
        {
            Assert.AreEqual(expected, KesslerRunLines.Outcome(won, sector, first, heat));
        }

        [Test]
        public void NextVariant_NeverRepeatsLast_AndStaysInRange()
        {
            for (int count = 2; count <= 5; count++)
                for (int last = -1; last < count; last++)
                    for (int r = 0; r < 40; r++)
                    {
                        int v = KesslerRunLines.NextVariant(count, last, r);
                        Assert.That(v, Is.InRange(0, count - 1));
                        if (last >= 0) Assert.AreNotEqual(last, v);
                    }
        }

        [Test]
        public void NextVariant_CoversEveryOtherVariant()
        {
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int r = 0; r < 20; r++) seen.Add(KesslerRunLines.NextVariant(4, 2, r));
            CollectionAssert.AreEquivalent(new[] { 0, 1, 3 }, seen);
        }

        [Test]
        public void NextVariant_SingleVariant_ReturnsZero() =>
            Assert.AreEqual(0, KesslerRunLines.NextVariant(1, 0, 7));
    }
}
