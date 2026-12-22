using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Editor.Art;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-16: the motion layer moves the picture only. Timing, limits, planted feet, and no effect on 6-bone bodies.</summary>
    public class RigMotionTests
    {
        private const string Folder = "Assets/Ronin7/Prefabs/Roguelike/Enemies/";
        private const float Contact = MeleeAttacker.StrikeFraction;
        private GameObject go;

        [TearDown] public void TearDown() { if (go != null) Object.DestroyImmediate(go); }

        private RigMotion Make(string body, bool add = false)
        {
            go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + body + ".prefab"));
            go.GetComponent<Enemy>().Configure(AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Ronin7/Data/Roguelike/Enemies/RL_StanceMonk.asset"));
            typeof(NpcWalkAnimator).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(go.GetComponent<NpcWalkAnimator>(), null);
            var motion = add ? go.AddComponent<RigMotion>() : go.GetComponent<RigMotion>();
            motion.Bind();
            return motion;
        }

        [Test]
        public void ArmIsAtTheGameReach_WhenTheHitLands_AndFollowThroughStartsAfterIt()
        {
            Assert.AreEqual(1f, RigMotionCurves.ElbowHold(0f, Contact));
            Assert.AreEqual(0f, RigMotionCurves.ElbowHold(Contact, Contact));
            for (float p = 0f; p <= Contact; p += 0.01f) Assert.AreEqual(0f, RigMotionCurves.Follow(p, Contact));
            Assert.AreEqual(1f, RigMotionCurves.Follow(1f, Contact), 1e-5f);
        }

        [Test]
        public void Windup_NeverFreezes_AndHipsLeadTheChest()
        {
            for (float p = 0.05f; p < 0.99f; p += 0.01f)
                Assert.Greater(RigMotionCurves.ChestCoil(p + 0.01f), RigMotionCurves.ChestCoil(p), "chest stands still at " + p);
            Assert.Greater(RigMotionCurves.HipCoil(0.3f), RigMotionCurves.ChestCoil(0.3f));
            Assert.Less(RigMotionCurves.HipCoil(1f), RigMotionCurves.HipCoil(0.86f), "hips unwind before the strike");
            Assert.LessOrEqual(RigMotionCurves.ElbowCock(1f), RigMotionCurves.ElbowCockDegrees + 1e-3f);
        }

        [TestCase(0.55f)] [TestCase(0.8f)] [TestCase(0.97f)]
        public void KneeFlex_PutsTheAnkleAtTheDistance(float share)
        {
            Vector3 thigh = new Vector3(0.01f, -0.15f, 0.001f), shin = new Vector3(0.03f, -0.2f, -0.014f);
            float distance = (thigh + shin).magnitude * share;
            float flex = RigMotionCurves.KneeFlex(thigh, shin, distance);
            Assert.Greater(flex, 0f);
            Assert.AreEqual(distance, (thigh + Quaternion.AngleAxis(flex, Vector3.right) * shin).magnitude, 1e-4f);
        }

        [Test]
        public void Walk_StepsWithPlantedFeet_AndRestoreGivesBackTheGamePose()
        {
            RigMotion motion = Make("Stance_Monk");
            var bones = go.GetComponentInChildren<SkinnedMeshRenderer>(true).bones;
            var pose = bones.Select(b => (b.localPosition, b.localRotation)).ToArray();
            int steps = 0;
            var last = new Vector3[2];
            var planted = new bool[2];
            for (int i = 0; i < 144; i++)
            {
                go.transform.position += go.transform.forward * (1.6f / 72f);
                motion.Tick(1f / 72f);
                for (int f = 0; f < 2; f++)
                {
                    bool now = motion.FootPlanted(f);
                    if (now && planted[f]) Assert.AreEqual(0f, (motion.FootPosition(f) - last[f]).magnitude, 1e-4f, "planted foot slid");
                    if (!now && planted[f]) steps++;
                    planted[f] = now;
                    last[f] = motion.FootPosition(f);
                }
            }
            Assert.That(steps, Is.InRange(4, 10));
            Assert.Greater(Quaternion.Angle(motion.Bone("Rig_ShinL").localRotation, Quaternion.identity), 1f);
            motion.Restore();
            for (int i = 0; i < bones.Length; i++)
            {
                Assert.AreEqual(pose[i].localPosition, bones[i].localPosition, bones[i].name);
                Assert.AreEqual(pose[i].localRotation, bones[i].localRotation, bones[i].name);
            }
        }

        [Test]
        public void SixBoneBody_IsLeftAlone()
        {
            RigMotion motion = Make("Bone_Caller", add: true);
            Assert.IsFalse(motion.enabled);
            Assert.IsFalse(go.GetComponent<NpcWalkAnimator>().GaitOwned);
            Assert.IsNull(go.GetComponent<MeleeAttacker>().RestoreGamePose);
        }

        [Test]
        public void OnlySplitBodies_CarryTheComponent()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { Folder.TrimEnd('/') }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.AreEqual(EnemyRigSplitter.Bodies.ContainsKey(prefab.name), prefab.GetComponent<RigMotion>() != null, prefab.name);
            }
        }
    }
}
