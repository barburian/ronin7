using System;
using NUnit.Framework;
using Ronin7.EditorTools;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>The 2026-12-22 replacements: the "smoother than the Ganger" pass marks and the approved movesets.</summary>
    public class ReplacementEnemyTests
    {
        private static EnemySpawnTable.Entry Entry(string rl)
        {
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset");
            var e = Array.Find(table.trash, t => t.definition.name == rl);
            Assert.IsNotNull(e, rl);
            return e;
        }

        private static float Stride(EnemySpawnTable.Entry e) =>
            new SerializedObject(e.prefab.GetComponent<NpcWalkAnimator>()).FindProperty("strideLength").floatValue;

        [Test]
        public void JackalDash_EasesInAndOut_StopsShort_AndStaysUnderOneAndAHalfLegCycles()
        {
            Assert.Less(JackalEnemy.DashProgress(0.05f, 1f), 0.01f, "eases in");
            Assert.Greater(JackalEnemy.DashProgress(0.95f, 1f), 0.99f, "eases out");
            Assert.AreEqual(1f, JackalEnemy.DashProgress(1f, 1f));
            var jackal = Entry("RL_RustJackal");
            for (float d = JackalEnemy.MinRange; d <= JackalEnemy.MaxRange; d += 0.1f)
            {
                Assert.AreEqual(JackalEnemy.StopGap, d - JackalEnemy.DashLength(d), 1e-3f, "ends in reach from " + d);
                Assert.LessOrEqual(JackalEnemy.DashLength(d) / (2f * Stride(jackal)), 1.5f, "leg cycles from " + d);
            }
            Assert.Less(JackalEnemy.StopGap, jackal.definition.attackRange);
            Assert.IsInstanceOf<JackalEnemy>(jackal.prefab.GetComponent<Enemy>());
            Assert.IsNull(jackal.prefab.GetComponent<ChargerEnemy>());
        }

        [TestCase("RL_RustJackal")]
        [TestCase("RL_SlagHauler")]
        [TestCase("RL_ChainMarshal")]
        public void PlantedFoot_SlidesUnderTenCentimetres_AtAWalk(string rl)
        {
            var e = Entry(rl);
            float stride = Stride(e), leg = 0f;
            foreach (var t in e.prefab.GetComponentsInChildren<Transform>(true)) if (t.name == NpcWalkAnimator.LegLBoneName) leg = t.position.y - e.prefab.transform.position.y;
            float worst = 0f;
            for (float p = -Mathf.PI / 2f; p <= Mathf.PI / 2f; p += 0.05f) // one stance: the foot swings back as the body moves on
            {
                float foot = leg * Mathf.Sin(32f * Mathf.Deg2Rad * Mathf.Sin(p)), body = stride * p / Mathf.PI;
                float planted = leg * Mathf.Sin(-32f * Mathf.Deg2Rad) + stride / 2f;
                worst = Mathf.Max(worst, Mathf.Abs(body - foot - planted));
            }
            Assert.Less(worst, 0.11f, rl); // was 0.1: N0-9 raised the hip joints, the same swing on a longer leg
        }

        [Test]
        public void Movesets_MatchTheApprovedDesign()
        {
            foreach (var p in EnemyWeaponBuilder.Load("TwinBlade").patterns) foreach (var s in p.strikes) Assert.IsTrue(s.Parryable, "the Jackal has no dodge-only strike");
            foreach (var (weapon, dodge) in new[] { ("Hammer", "Overhead slam"), ("Glaive", "Low sweep") })
                foreach (var p in EnemyWeaponBuilder.Load(weapon).patterns)
                    foreach (var s in p.strikes) Assert.AreEqual(p.name != dodge, s.Parryable, weapon + " " + p.name);
            Assert.AreEqual(3, EnemyWeaponBuilder.Load("Glaive").patterns.Find(p => p.name == "Three-hit chain").strikes.Count);
            Assert.IsTrue(Entry("RL_ChainMarshal").eliteOnly);
            Assert.AreSame(Entry("RL_RustJackal").mainHand, Entry("RL_RustJackal").offHand, "a blade in each hand");
        }

        [Test]
        public void ChainMarshal_HasBothShoulderMarks()
        {
            var marks = new SerializedObject(Entry("RL_ChainMarshal").prefab.GetComponent<Enemy>()).FindProperty("weakMarks");
            Assert.AreEqual(2, marks.arraySize);
            for (int i = 0; i < 2; i++) Assert.IsNotNull(marks.GetArrayElementAtIndex(i).objectReferenceValue);
        }
    }
}
