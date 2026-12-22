using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>2026-12-22 playtest: the Duelist's arm bones owned her hips and holsters, so every swing dragged them along.
    /// Bodies cleaned with ArmWeightCleaner must not stretch in the big attack poses at Quest's 2 bones per vertex.</summary>
    public class ArmTearingTests
    {
        [TestCase("Samurai-4", 0)]
        [TestCase("Stance_Monk", 0)]
        [TestCase("Obsidian-Synod_variant_03", 40)] // small hip stretches mid-stride; the torn body had hundreds
        public void AttackPoses_DoNotStretchTheBody(string prefab, int allowed)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/" + prefab + ".prefab"));
            try
            {
                var smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Transform Bone(string n) => smr.bones.First(b => b.name == n);
                Transform armR = Bone("Rig_ArmR"), armL = Bone("Rig_ArmL"), legL = Bone("Rig_LegL"), legR = Bone("Rig_LegR");
                Quaternion ar = armR.localRotation, al = armL.localRotation, ll = legL.localRotation, lr = legR.localRotation;
                Vector3[] rest = Skin(smr);
                int[] tris = smr.sharedMesh.triangles;

                // MeleeAttacker's overhead, side and thrust poses (angle, yaw, roll), standing and mid-stride.
                foreach (var p in new[] { new Vector3(-155, 0, 0), new Vector3(15, -130, 70), new Vector3(15, 45, 70), new Vector3(15, 70, 45) })
                    foreach (float leg in new[] { 0f, 30f, -30f })
                    {
                        armR.localRotation = Quaternion.Euler(0, p.y, p.z) * Quaternion.AngleAxis(p.x, Vector3.right) * ar;
                        armL.localRotation = Quaternion.AngleAxis(p.x * 0.4f, Vector3.right) * al;
                        legL.localRotation = Quaternion.AngleAxis(leg, Vector3.right) * ll;
                        legR.localRotation = Quaternion.AngleAxis(-leg, Vector3.right) * lr;
                        Assert.LessOrEqual(Torn(tris, rest, Skin(smr)), allowed, prefab + " stretched edges, arm " + p + ", leg " + leg);
                    }
            }
            finally { Object.DestroyImmediate(go); }
        }

        internal static int Torn(int[] tris, Vector3[] rest, Vector3[] now)
        {
            int torn = 0;
            for (int i = 0; i < tris.Length; i++)
            {
                int a = tris[i], b = tris[i % 3 == 2 ? i - 2 : i + 1];
                float d = (now[a] - now[b]).magnitude;
                if (d > 0.06f && d > 3f * Mathf.Max((rest[a] - rest[b]).magnitude, 0.004f)) torn++;
            }
            return torn;
        }

        internal static Vector3[] Skin(SkinnedMeshRenderer smr)
        {
            Matrix4x4[] bind = smr.sharedMesh.bindposes;
            Matrix4x4[] m = smr.bones.Select((b, i) => b.localToWorldMatrix * bind[i]).ToArray();
            BoneWeight[] w = smr.sharedMesh.boneWeights;
            return smr.sharedMesh.vertices.Select((v, i) =>
                (m[w[i].boneIndex0].MultiplyPoint3x4(v) * w[i].weight0 + m[w[i].boneIndex1].MultiplyPoint3x4(v) * w[i].weight1)
                / Mathf.Max(w[i].weight0 + w[i].weight1, 1e-5f)).ToArray();
        }
    }
}
