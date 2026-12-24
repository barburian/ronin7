using System.Collections.Generic;
using System.Linq;
using Ronin7.EditorTools;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Editor.Art
{
    /// <summary>B6-10: turns the raw Void Jelly mesh into a skinned body: a rigid bell and two bones in each tendril. Vertices, UVs and
    /// triangles stay as they are. Rig_ArmR sits in the core and moves no vertex: it is only the muzzle.</summary>
    public static class JellyRigger
    {
        private const string Folder = "Assets/Ronin7/Art/Generated/AI/ArmsOut/";
        internal const string Rigged = "Void_Jelly_Rigged";
        internal const int Tendrils = 14;
        private const float Cut = 0.03f;                  // just under the rim, mesh units (the body is 1 wide, centred on the origin)
        private static readonly Vector3 Core = new Vector3(0f, 0.21f, 0.37f);

        internal static void Build()
        {
            var raw = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Void_Jelly.prefab"));
            var filter = raw.GetComponentInChildren<MeshFilter>();
            var mesh = Object.Instantiate(filter.sharedMesh);
            var toRoot = filter.transform.localToWorldMatrix;
            var normalToRoot = toRoot.inverse.transpose;
            var material = filter.GetComponent<Renderer>().sharedMaterial;
            Object.DestroyImmediate(raw);
            Vector3[] v = mesh.vertices.Select(p => toRoot.MultiplyPoint3x4(p)).ToArray();
            mesh.vertices = v;
            mesh.normals = mesh.normals.Select(n => normalToRoot.MultiplyVector(n).normalized).ToArray();
            mesh.tangents = null;

            var root = new GameObject(Rigged);
            Transform rigRoot = Bone(NpcWalkAnimator.RootBoneName, root.transform, Vector3.zero), body = Bone(NpcWalkAnimator.BodyBoneName, rigRoot, new Vector3(0f, Core.y, 0f));
            Bone(NpcWalkAnimator.ArmRBoneName, body, Core);
            var bones = new List<Transform> { body };
            var weights = Enumerable.Repeat(new BoneWeight { weight0 = 1f }, v.Length).ToArray();
            var parts = Parts(v, mesh.triangles).OrderBy(p => Mathf.Atan2(p.Average(i => v[i].x), p.Average(i => v[i].z))).ToList();
            if (parts.Count != Tendrils) throw new System.InvalidOperationException("tendrils found: " + parts.Count);
            for (int n = 0; n < parts.Count; n++)
            {
                float low = parts[n].Min(i => v[i].y);
                Vector3 At(float t) { float y = Mathf.Lerp(Cut, low, t); return Middle(parts[n].OrderBy(i => Mathf.Abs(v[i].y - y)).Take(16).Select(i => v[i])); }
                Transform a = Bone(TendrilSway.BoneName + n.ToString("00") + "A", body, At(0f)), b = Bone(TendrilSway.BoneName + n.ToString("00") + "B", a, At(0.45f));
                Bone(TendrilSway.TipName, b, At(1f));
                int ia = bones.Count;
                bones.Add(a); bones.Add(b);
                foreach (int i in parts[n])
                {
                    float t = Mathf.InverseLerp(Cut, low, v[i].y), hang = Mathf.SmoothStep(0f, 1f, t / 0.2f), bend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.75f, t));
                    weights[i] = t < 0.2f ? new BoneWeight { boneIndex0 = ia, weight0 = hang, boneIndex1 = 0, weight1 = 1f - hang }
                                          : new BoneWeight { boneIndex0 = ia, weight0 = 1f - bend, boneIndex1 = ia + 1, weight1 = bend };
                }
            }
            mesh.boneWeights = weights;
            mesh.bindposes = bones.Select(b => b.worldToLocalMatrix).ToArray();
            mesh.RecalculateBounds();

            string path = Folder + "Rigged/" + Rigged + "_Skinned.asset";
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = Rigged + "_Skinned";
            if (saved == null) AssetDatabase.CreateAsset(saved = mesh, path);
            else { EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(saved); }

            var smr = new GameObject("Visual_Skinned").AddComponent<SkinnedMeshRenderer>();
            smr.transform.SetParent(root.transform, false);
            smr.sharedMesh = saved;
            smr.bones = bones.ToArray();
            smr.rootBone = body;
            smr.sharedMaterial = material;
            var box = saved.bounds; // room for the sway, in the root bone's frame
            smr.localBounds = new Bounds(box.center - body.position, box.size + Vector3.one * 0.3f);
            PrefabUtility.SaveAsPrefabAsset(root, Folder + Rigged + ".prefab");
            Object.DestroyImmediate(root);
        }

        private static Transform Bone(string name, Transform parent, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = at;
            return t;
        }

        private static Vector3 Middle(IEnumerable<Vector3> pts) => pts.Aggregate(Vector3.zero, (s, p) => s + p) / pts.Count();

        /// <summary>Connected vertex sets under the cut, joined across UV seams by position.</summary>
        private static List<int[]> Parts(Vector3[] v, int[] tris)
        {
            var parent = Enumerable.Range(0, v.Length).ToArray();
            int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            var at = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < v.Length; i++)
            {
                var key = Vector3Int.RoundToInt(v[i] * 20000f);
                if (at.TryGetValue(key, out int first)) parent[Find(i)] = Find(first); else at[key] = i;
            }
            for (int i = 0; i < tris.Length; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    int a = tris[i + k], b = tris[i + (k + 1) % 3];
                    if (v[a].y < Cut && v[b].y < Cut) parent[Find(a)] = Find(b);
                }
            return Enumerable.Range(0, v.Length).Where(i => v[i].y < Cut).GroupBy(Find).Select(g => g.ToArray()).ToList();
        }
    }
}
