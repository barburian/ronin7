using System.Linq;
using NUnit.Framework;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike
{
    /// <summary>Beta B6-6: every body that can spawn lets its arms hang at rest. The Grunt stood with his elbows out and his hands dangling.</summary>
    public class EnemyArmRestTests
    {
        // Degrees of shoulder-to-hand and of the upper arm, 0 = straight out, -90 = straight down.
        private const float HandHangs = -65f, HandCrosses = -115f, UpperHangs = -45.5f;
        /// <summary>Elbow joint from the body's middle, as a share of the body height: elbows out read as "weird arms" at any angle.</summary>
        private static float ElbowOut(string body) => body switch
        {
            "Spectral_Grave-Guardian" => 0.33f, "The-Warden" => 0.3f, "Voll_variant_01" => 0.28f, "Kerrax" => 0.26f, "Obsidian-Synod_variant_03" => 0.25f, // hulks and beasts, wide by build
            _ => 0.24f,
        };

        private static readonly string[] Retired = { "Coil_Syndicate_Ganger", "Humanoid_Automaton", "Gravelkin_variant_02" };

        private static GameObject[] Bodies()
        {
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset");
            return table.trash.Select(t => t.prefab).Concat(table.bosses.Select(b => b.prefab)).Distinct()
                .Where(p => p != null && !Retired.Contains(p.name) && p.GetComponent<RigMotion>() != null // drones have no arms
                    && p.name != EditorTools.EnemyPrefabBaker.MantisBody).ToArray(); // carries his folded: Sector13CRegularTests.MantisCarriesHisBlades_InFrontOfHisBody
        }

        /// <summary>Elevation of the upper arm and of the line from shoulder to hand in the rest pose; <paramref name="down"/> = the arms-down roll.</summary>
        internal static (float upper, float hand, float elbowOut) Rest(GameObject prefab, bool right, float down)
        {
            var smr = (SkinnedMeshRenderer)prefab.GetComponent<Enemy>().BodyRenderer;
            string bone = right ? NpcWalkAnimator.ArmRBoneName : NpcWalkAnimator.ArmLBoneName;
            Assert.IsTrue(EditorTools.EnemyPrefabBaker.MeasureArm(smr, bone, out Vector3 dir, out var arm), prefab.name + " " + bone);
            Transform forearm = smr.bones.First(b => b.name == bone.Replace("Arm", "Forearm"));
            float reach = arm.Max(p => Vector3.Dot(p, dir));
            Vector3[] tip = arm.Where(p => Vector3.Dot(p, dir) > reach * 0.85f).ToArray();
            Vector3 hand = tip.Aggregate(Vector3.zero, (a, p) => a + p) / tip.Length, elbow = forearm.localPosition;
            Quaternion roll = Quaternion.AngleAxis(right ? -down : down, Vector3.forward);
            int b = System.Array.FindIndex(smr.bones, t => t.name == bone);
            float shoulder = Mathf.Abs(smr.sharedMesh.bindposes[b].inverse.GetColumn(3).x), side = right ? 1f : -1f;
            return (NpcWalkAnimator.ArmElevation(roll * elbow, right), Elevation(roll * (elbow + forearm.localRotation * (hand - elbow)), right),
                (shoulder + side * (roll * elbow).x) / smr.sharedMesh.bounds.size.y);
        }

        // Past straight down reads -100, not 260.
        private static float Elevation(Vector3 v, bool right) { float e = NpcWalkAnimator.ArmElevation(v, right); return e > 90f ? e - 360f : e; }

        internal static float Down(GameObject prefab) => new SerializedObject(prefab.GetComponent<NpcWalkAnimator>()).FindProperty("armsDownDegrees").floatValue;

        [TestCaseSource(nameof(Bodies))]
        public void ArmsHangAtRest(GameObject prefab)
        {
            foreach (bool right in new[] { false, true })
            {
                var (upper, hand, elbow) = Rest(prefab, right, Down(prefab));
                TestContext.WriteLine($"{prefab.name} {(right ? "R" : "L")} upper {upper:F0} hand {hand:F0} elbow {elbow:F3}");
                Assert.That(hand, Is.InRange(HandCrosses, HandHangs), prefab.name + (right ? " right" : " left") + " hand");
                Assert.Less(upper, UpperHangs, prefab.name + (right ? " right" : " left") + " upper arm");
                Assert.Less(elbow, ElbowOut(prefab.name), prefab.name + (right ? " right" : " left") + " elbow");
            }
        }
    }
}
