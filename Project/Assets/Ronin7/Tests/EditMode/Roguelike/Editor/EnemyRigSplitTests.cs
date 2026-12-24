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
            var open = Object.Instantiate(Load(name)); // the rig split is judged on the open hands, before EnemyFistBuilder closed them
            Vector3[] now;
            try
            {
                smr = open.GetComponentInChildren<SkinnedMeshRenderer>(true);
                smr.sharedMesh = EditorTools.EnemyFistBuilder.Original(smr.sharedMesh);
                foreach (var b in smr.bones.Where(b => b.name.StartsWith("Rig_Forearm"))) b.localRotation = Quaternion.identity; // B6-6 opens some elbows at rest
                OpenArms(smr);
                now = ArmTearingTests.Skin(smr);
            }
            finally { Object.DestroyImmediate(open); }
            smr = Load(name).GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (EnemyRigSplitter.Bodies[name].plates) now = now.Take(source.Length).ToArray(); // the copies and domes at the cuts come after the source's
            Assert.AreEqual(source.Length, now.Length);
            float worst = source.Select((v, i) => (smr.transform.TransformPoint(v) - now[i]).magnitude).Max();
            Assert.Less(worst, 1e-4f, "metres off the 6-bone rest pose");
        }

        /// <summary>A body with a blade bone carries its arms folded (B6-10): back to the pose it was modelled in.</summary>
        private static void OpenArms(SkinnedMeshRenderer smr)
        {
            if (!smr.bones.Any(b => b.name == EnemyRigSplitter.BladeR)) return;
            foreach (var b in smr.bones.Where(b => b.name.StartsWith("Rig_Arm") || b.name.StartsWith("Rig_Forearm") || b.name.StartsWith("Rig_Blade"))) b.localRotation = Quaternion.identity;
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
            {
                string own = EnemyRigSplitter.Bodies[name].hock > 0f ? path.Replace("L/Rig_FootL", "L/" + RigMotion.HockL + "/Rig_FootL").Replace("R/Rig_FootR", "R/" + RigMotion.HockR + "/Rig_FootR") : path;
                if (EnemyRigSplitter.Bodies[name].wrist != Vector3.zero) own = own.Replace("L/Socket_OffHand", "L/" + EnemyRigSplitter.BladeL + "/Socket_OffHand").Replace("R/Socket_MainHand", "R/" + EnemyRigSplitter.BladeR + "/Socket_MainHand");
                Assert.IsNotNull(Load(name).GetComponentsInChildren<Transform>(true).First(t => t.name == under).Find(own), name + ": " + under + "/" + own);
            }
        }

        [TestCaseSource(nameof(Names))]
        public void BentJoints_InAttackPoses_DoNotTear(string name)
        {
            GameObject go = Object.Instantiate(Load(name));
            try
            {
                var smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
                var bones = smr.bones.ToDictionary(b => b.name);
                OpenArms(smr);
                Vector3[] rest = ArmTearingTests.Skin(smr);
                int[] tris = smr.sharedMesh.triangles;
                // An upper-body split keeps the shipped legs: NpcWalkAnimator swings them up to 32 degrees each way (legSwingDegrees at full
                // stride), without knees or hip turn. Its welded coat already tore there, so the upper body must be clean and the rest no worse.
                bool oldLegs = EnemyRigSplitter.Bodies[name].oldLegs;
                float thigh = oldLegs ? 32f : 40f, knee = oldLegs ? 0f : 70f, hipTurn = oldLegs ? 0f : 25f;
                Mesh source = AssetDatabase.LoadAssetAtPath<Mesh>(EnemyRigSplitter.Bodies[name].mesh);
                if (oldLegs)
                {
                    BoneWeight[] w = smr.sharedMesh.boneWeights;
                    bool OnLeg(int v) => smr.bones[w[v].boneIndex0].name.StartsWith("Rig_Leg") || w[v].weight1 > 0f && smr.bones[w[v].boneIndex1].name.StartsWith("Rig_Leg");
                    // Every edge that is not on the legs at both ends, as a flat triangle.
                    tris = Enumerable.Range(0, tris.Length).Select(i => (a: tris[i], b: tris[i % 3 == 2 ? i - 2 : i + 1]))
                        .Where(e => !OnLeg(e.a) || !OnLeg(e.b)).SelectMany(e => new[] { e.a, e.b, e.b }).ToArray();
                }
                void Turn(string bone, float x, float y = 0f, float z = 0f) =>
                    bones[bone].localRotation = Quaternion.Euler(0f, y, z) * Quaternion.AngleAxis(x, Vector3.right);

                foreach (var arm in new[] { new Vector3(-155, 0, 0), new Vector3(-232, 0, 0), new Vector3(15, -130, 70), new Vector3(15, 45, 70), new Vector3(15, 70, 45) })
                    foreach (float side in new[] { 1f, -1f })
                    {
                        Turn("Rig_ArmR", arm.x, arm.y, arm.z);
                        Turn("Rig_ArmL", arm.x * 0.4f);
                        bones[EnemyRigSplitter.ForearmR].localRotation = Quaternion.AngleAxis(110f, RigMotion.ElbowAxis(bones[EnemyRigSplitter.ForearmR]));
                        bones[EnemyRigSplitter.ForearmL].localRotation = Quaternion.AngleAxis(90f, RigMotion.ElbowAxis(bones[EnemyRigSplitter.ForearmL]));
                        if (bones.ContainsKey(EnemyRigSplitter.BladeR))
                        {
                            Turn(EnemyRigSplitter.BladeR, 90f * side, 40f);
                            Turn(EnemyRigSplitter.BladeL, 0f, 40f, 90f * side);
                        }
                        Turn("Rig_LegL", thigh * side);
                        Turn("Rig_LegR", -thigh * side);
                        Turn(EnemyRigSplitter.ShinL, knee);
                        Turn(EnemyRigSplitter.ShinR, knee);
                        Turn(EnemyRigSplitter.Hips, 0f, -hipTurn * side);
                        Turn("Rig_Body", 8f, 25f * side);
                        Turn(EnemyRigSplitter.Neck, 0f, 12f * side); // RigMotion looks up to 60 degrees aside, split 0.2 neck, 0.8 head
                        Turn(EnemyRigSplitter.Head, 0f, 48f * side);
                        Vector3[] now = ArmTearingTests.Skin(smr);
                        Assert.AreEqual(0, ArmTearingTests.Torn(tris, rest, now), $"{name}: stretched edges, arm {arm}, side {side}");
                        if (!oldLegs) continue;
                        Mesh split = smr.sharedMesh;
                        Transform[] all = smr.bones;
                        smr.sharedMesh = source;
                        smr.bones = all.Take(source.bindposes.Length).ToArray();
                        int shipped = ArmTearingTests.Torn(source.triangles, rest, ArmTearingTests.Skin(smr));
                        smr.sharedMesh = split;
                        smr.bones = all;
                        Assert.LessOrEqual(ArmTearingTests.Torn(split.triangles, rest, now), shipped, $"{name}: more stretched edges than the 6-bone rig, arm {arm}, side {side}");
                    }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void MachineParts_StayClosedWhenTheJointsBend()
        {
            foreach (string name in Names.Where(n => EnemyRigSplitter.Bodies[n].plates))
            {
                GameObject go = Object.Instantiate(Load(name));
                try
                {
                    var smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    foreach (Transform b in smr.bones.Where(b => b.name.StartsWith("Rig_Arm") || b.name.StartsWith("Rig_Leg") || b.name.StartsWith("Rig_Shin") || b.name.StartsWith("Rig_Blade"))) b.localRotation = Quaternion.Euler(40f, 0f, 0f);
                    Vector3[] at = ArmTearingTests.Skin(smr);
                    int[] tris = smr.sharedMesh.triangles;
                    var open = new System.Collections.Generic.Dictionary<(Vector3, Vector3), int>(); // every edge needs its neighbour going the other way
                    for (int i = 0; i < tris.Length; i++)
                    {
                        Vector3 a = at[tris[i]], b = at[tris[i % 3 == 2 ? i - 2 : i + 1]];
                        open[(a, b)] = open.TryGetValue((a, b), out int n) ? n + 1 : 1;
                        open[(b, a)] = open.TryGetValue((b, a), out n) ? n - 1 : -1;
                    }
                    Assert.AreEqual(0, open.Count(e => e.Value > 0), name + ": open edges, a hole at a joint");
                }
                finally { Object.DestroyImmediate(go); }
            }
        }
    }
}
