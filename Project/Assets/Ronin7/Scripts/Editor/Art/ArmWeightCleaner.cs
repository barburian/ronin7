using System.Collections.Generic;
using System.Linq;
using Ronin7.EditorTools;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Editor.Art
{
    /// <summary>
    /// Fixes attack tearing on 6-bone bodies whose arm bones also own hip, belly or holster vertices. Cuts the mesh at the
    /// shoulder: what hangs off the cut is arm, the rest is not, and the weights blend smoothly inside the cut. Only works when
    /// the arm mesh is free of the body below the shoulder (throws otherwise).
    /// </summary>
    public static class ArmWeightCleaner
    {
        private const int LooseShell = 50; // welded vertices; smaller parts (buckles, holsters) follow their nearest big part

        /// <summary>New weights; <paramref name="cut"/> is the shoulder cut radius as a share of body height. Vertices the arms
        /// used to own by more than <paramref name="trust"/> get their leg/torso split from their neighbours instead.
        /// <paramref name="stiffShells"/>: every part that is not welded to the main shell (thorns, bands) moves whole with what it sits on.</summary>
        public static BoneWeight[] Solve(Mesh mesh, string[] bones, float cut, float trust, int smooth = 4, bool stiffShells = false)
        {
            Vector3[] v = mesh.vertices;
            BoneWeight[] old = mesh.boneWeights;
            float height = mesh.bounds.size.y;
            var ids = new Dictionary<Vector3Int, int>();
            var map = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3Int key = Vector3Int.RoundToInt(v[i] * 20000f / height);
                if (!ids.TryGetValue(key, out map[i])) { map[i] = ids.Count; ids[key] = map[i]; }
            }
            int n = ids.Count, b = bones.Length;
            var pos = new Vector3[n];
            var rest = new float[n][];
            var hits = new int[n];
            for (int i = 0; i < n; i++) rest[i] = new float[b];
            for (int i = 0; i < v.Length; i++)
            {
                float[] r = rest[map[i]];
                pos[map[i]] = v[i];
                hits[map[i]]++;
                r[old[i].boneIndex0] += old[i].weight0; r[old[i].boneIndex1] += old[i].weight1;
                r[old[i].boneIndex2] += old[i].weight2; r[old[i].boneIndex3] += old[i].weight3;
            }
            var near = new List<int>[n];
            for (int i = 0; i < n; i++) near[i] = new List<int>();
            int[] tris = mesh.triangles;
            for (int i = 0; i < tris.Length; i++)
            {
                int p = map[tris[i]], q = map[tris[i % 3 == 2 ? i - 2 : i + 1]];
                if (p != q && !near[p].Contains(q)) { near[p].Add(q); near[q].Add(p); }
            }

            int[] arms = { System.Array.IndexOf(bones, "Rig_ArmL"), System.Array.IndexOf(bones, "Rig_ArmR") };
            float[][] arm = arms.Select(a => ArmShare(pos, near, mesh.bindposes[a].inverse.GetColumn(3), cut * height, smooth, stiffShells)).ToArray();

            // Torso/leg split: keep it where the arms never reached, spread it from there over the rest.
            var trusted = new bool[n];
            for (int i = 0; i < n; i++)
            {
                float armShare = (rest[i][arms[0]] + rest[i][arms[1]]) / hits[i];
                rest[i][arms[0]] = rest[i][arms[1]] = 0f;
                float sum = rest[i].Sum();
                trusted[i] = armShare < trust && sum > 0f;
                if (trusted[i]) for (int k = 0; k < b; k++) rest[i][k] /= sum;
            }
            int[] known = Enumerable.Range(0, n).Where(i => trusted[i]).ToArray();
            for (int i = 0; i < n; i++) if (!trusted[i]) rest[i] = (float[])rest[Nearest(pos, known, i)].Clone();
            for (int pass = 0; pass < 200; pass++)
                for (int i = 0; i < n; i++)
                    if (!trusted[i] && near[i].Count > 0)
                        for (int k = 0; k < b; k++) rest[i][k] = near[i].Average(j => rest[j][k]);

            var result = new BoneWeight[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float left = arm[0][map[i]], right = arm[1][map[i]], keep = Mathf.Clamp01(1f - left - right);
                float[] w = rest[map[i]].Select(x => x * keep).ToArray();
                w[arms[0]] = left; w[arms[1]] = right;
                int[] top = Enumerable.Range(0, b).OrderByDescending(k => w[k]).Take(4).ToArray();
                float total = top.Sum(k => w[k]);
                result[i] = new BoneWeight
                {
                    boneIndex0 = top[0], weight0 = w[top[0]] / total, boneIndex1 = top[1], weight1 = w[top[1]] / total,
                    boneIndex2 = top[2], weight2 = w[top[2]] / total, boneIndex3 = top[3], weight3 = w[top[3]] / total,
                };
            }
            return result;
        }

        /// <summary>Solves and saves the enemy prefab's skinned mesh asset in place, then re-fits its weapon sockets: they are
        /// measured from the arm vertices, so bad weights also misplace the grip.</summary>
        public static void Apply(string prefabPath, float cut, float trust)
        {
            var smr = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponentInChildren<SkinnedMeshRenderer>(true);
            smr.sharedMesh.boneWeights = Solve(smr.sharedMesh, smr.bones.Select(t => t.name).ToArray(), cut, trust);
            EditorUtility.SetDirty(smr.sharedMesh);
            AssetDatabase.SaveAssetIfDirty(smr.sharedMesh);

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                EnemyPrefabBaker.FitSockets(root);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>0..1 per vertex: 1 past the cut, 0 on the body, harmonic in between.</summary>
        private static float[] ArmShare(Vector3[] pos, List<int>[] near, Vector3 joint, float radius, int smooth, bool stiffShells)
        {
            int n = pos.Length;
            List<List<int>> shells = stiffShells ? Shells(near) : null;
            bool[] inCut = pos.Select(p => (p - joint).magnitude < radius).ToArray();
            var part = new int[n];
            var parts = new List<List<int>> { new List<int>() };
            for (int i = 0; i < n; i++)
            {
                if (inCut[i] || part[i] != 0) continue;
                var members = new List<int> { i };
                part[i] = parts.Count;
                for (int m = 0; m < members.Count; m++)
                    foreach (int j in near[members[m]])
                        if (!inCut[j] && part[j] == 0) { part[j] = parts.Count; members.Add(j); }
                parts.Add(members);
            }
            // The arm: the biggest part, short of a fifth of the body, lying outside its own shoulder.
            int armPart = Enumerable.Range(1, parts.Count - 1)
                .Where(c => (!stiffShells || shells[0].Contains(parts[c][0])) && parts[c].Count > LooseShell && parts[c].Count < n / 5
                            && parts[c].Average(i => pos[i].x) * Mathf.Sign(joint.x) > Mathf.Abs(joint.x) * 1.2f)
                .OrderByDescending(c => parts[c].Count).DefaultIfEmpty(0).First();
            if (armPart == 0) throw new System.InvalidOperationException("[ArmWeightCleaner] The arm does not separate from the body at this cut.");

            int[] big = Enumerable.Range(0, n).Where(i => parts[part[i]].Count > LooseShell).ToArray();
            var share = new float[n];
            for (int c = 1; c < parts.Count; c++)
            {
                bool isArm = c == armPart || (parts[c].Count <= LooseShell
                    && parts[c].Count(i => part[Nearest(pos, big, i)] == armPart) * 2 > parts[c].Count);
                foreach (int i in parts[c]) share[i] = isArm ? 1f : 0f;
            }
            for (int i = 0; i < n; i++) if (inCut[i]) share[i] = 0.5f;
            for (int pass = 0; pass < 400; pass++)
                for (int i = 0; i < n; i++)
                    if (inCut[i] && near[i].Count > 0) share[i] = near[i].Average(j => share[j]);
            for (int pass = 0; pass < smooth; pass++)
                share = share.Select((s, i) => near[i].Count == 0 ? s : 0.5f * s + 0.5f * near[i].Average(j => share[j])).ToArray();
            if (stiffShells)
            {
                int[] main = shells[0].ToArray();
                foreach (List<int> shell in shells.Skip(1))
                {
                    float whole = shell.Average(i => share[Nearest(pos, main, i)]);
                    foreach (int i in shell) share[i] = whole;
                }
            }
            return share;
        }

        /// <summary>Connected parts, the biggest first.</summary>
        private static List<List<int>> Shells(List<int>[] near)
        {
            var seen = new bool[near.Length];
            var shells = new List<List<int>>();
            for (int i = 0; i < near.Length; i++)
            {
                if (seen[i]) continue;
                var members = new List<int> { i };
                seen[i] = true;
                for (int m = 0; m < members.Count; m++)
                    foreach (int j in near[members[m]]) if (!seen[j]) { seen[j] = true; members.Add(j); }
                shells.Add(members);
            }
            return shells.OrderByDescending(x => x.Count).ToList();
        }

        private static int Nearest(Vector3[] pos, int[] among, int i)
        {
            int best = among[0];
            float bestSqr = float.MaxValue;
            foreach (int j in among)
            {
                float d = (pos[j] - pos[i]).sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; best = j; }
            }
            return best;
        }
    }
}
