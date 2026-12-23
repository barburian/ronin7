using System.Linq;
using NUnit.Framework;
using Ronin7.Editor.Art;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-16: every body in <see cref="EnemyRigSplitter.Bodies"/> carries the split rig, clean at Quest's 2 bones per vertex.</summary>
    public class EnemyRigSplitTests
    {
        private static string[] Names => EnemyRigSplitter.Bodies.Keys.ToArray();

        private static GameObject Load(string name) =>
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/" + name + ".prefab");

        [TestCaseSource(nameof(Names))]
        public void Weights_UseTwoBones_AndRestMatchesTheSourceMesh(string name)
        {
            var smr = Load(name).GetComponentInChildren<SkinnedMeshRenderer>(true);
            foreach (BoneWeight w in smr.sharedMesh.boneWeights)
            {
                Assert.AreEqual(1f, w.weight0 + w.weight1, 1e-4f);
                Assert.AreEqual(0f, w.weight2 + w.weight3);
            }
            Vector3[] source = AssetDatabase.LoadAssetAtPath<Mesh>(EnemyRigSplitter.Bodies[name].mesh).vertices;
            Vector3[] now = ArmTearingTests.Skin(smr);
            Assert.AreEqual(source.Length, now.Length);
            float worst = source.Select((v, i) => (smr.transform.TransformPoint(v) - now[i]).magnitude).Max();
            Assert.Less(worst, 1e-4f, "metres off the 6-bone rest pose");
        }

        [TestCase("Rig_Body", "Rig_Root")]
        [TestCase("Rig_Hips", "Rig_Root")]
        [TestCase("Rig_LegL/Rig_ShinL/Rig_FootL", "Rig_Root")]
        [TestCase("Rig_LegR/Rig_ShinR/Rig_FootR", "Rig_Root")]
        [TestCase("Rig_ArmL/Rig_ForearmL/Socket_OffHand", "Rig_Body")]
        [TestCase("Rig_ArmL/Rig_ForearmL/Socket_Shield", "Rig_Body")]
        [TestCase("Rig_ArmR/Rig_ForearmR/Socket_MainHand", "Rig_Body")]
        [TestCase("Rig_Neck/Rig_Head/Rig_Jaw", "Rig_Body")]
        public void BoneChain(string path, string under)
        {
            foreach (string name in Names)
                Assert.IsNotNull(Load(name).GetComponentsInChildren<Transform>(true).First(t => t.name == under).Find(path), name + ": " + under + "/" + path);
        }

        [TestCaseSource(nameof(Names))]
        public void BentJoints_InAttackPoses_DoNotTear(string name)
        {
            GameObject go = Object.Instantiate(Load(name));
            try
            {
                var smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
                var bones = smr.bones.ToDictionary(b => b.name);
                Vector3[] rest = ArmTearingTests.Skin(smr);
                void Turn(string bone, float x, float y = 0f, float z = 0f) =>
                    bones[bone].localRotation = Quaternion.Euler(0f, y, z) * Quaternion.AngleAxis(x, Vector3.right);

                foreach (var arm in new[] { new Vector3(-155, 0, 0), new Vector3(-232, 0, 0), new Vector3(15, -130, 70), new Vector3(15, 45, 70), new Vector3(15, 70, 45) })
                    foreach (float side in new[] { 1f, -1f })
                    {
                        Turn("Rig_ArmR", arm.x, arm.y, arm.z);
                        Turn("Rig_ArmL", arm.x * 0.4f);
                        bones[EnemyRigSplitter.ForearmR].localRotation = Quaternion.AngleAxis(110f, RigMotion.ElbowAxis(bones[EnemyRigSplitter.ForearmR]));
                        bones[EnemyRigSplitter.ForearmL].localRotation = Quaternion.AngleAxis(90f, RigMotion.ElbowAxis(bones[EnemyRigSplitter.ForearmL]));
                        Turn("Rig_LegL", 40f * side);
                        Turn("Rig_LegR", -40f * side);
                        Turn(EnemyRigSplitter.ShinL, 70f);
                        Turn(EnemyRigSplitter.ShinR, 70f);
                        Turn(EnemyRigSplitter.Hips, 0f, -25f * side);
                        Turn("Rig_Body", 8f, 25f * side);
                        Turn(EnemyRigSplitter.Neck, 0f, 12f * side); // RigMotion looks up to 60 degrees aside, split 0.2 neck, 0.8 head
                        Turn(EnemyRigSplitter.Head, 0f, 48f * side);
                        Assert.AreEqual(0, ArmTearingTests.Torn(smr.sharedMesh.triangles, rest, ArmTearingTests.Skin(smr)), $"{name}: stretched edges, arm {arm}, side {side}");
                    }
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
