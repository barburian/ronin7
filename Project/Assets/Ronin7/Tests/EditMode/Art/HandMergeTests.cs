using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Art
{
    /// <summary>P5-02 + review 3.6: each hand prefab is one merged renderer (leather + plates = 2 draws), and the hands and
    /// katanas the player holds are lit like the enemies, with no toon shader or outline hull.</summary>
    public class HandMergeTests
    {
        [TestCase("Hand_L", -1f)]
        [TestCase("Hand_R", 1f)]
        public void HandPrefab_IsSingleMergedRenderer(string name, float outer)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Ronin7/Prefabs/Art/{name}.prefab");
            Assert.IsNotNull(prefab, name);
            var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            Assert.AreEqual(1, renderers.Length, "hand parts must be merged into one mesh");
            Assert.AreEqual(2, renderers[0].sharedMaterials.Length, "leather + plates only");
            var mesh = renderers[0].GetComponent<MeshFilter>().sharedMesh;
            Assert.AreEqual(2, mesh.subMeshCount);
            Assert.Greater(mesh.bounds.center.x * outer, 0.01f, "the forearm is on the outer side: the hands are not swapped");
            Vector3[] v = mesh.vertices, n = mesh.normals;
            int[] t = mesh.triangles;
            Assert.Greater(Vector3.Dot(Vector3.Cross(v[t[1]] - v[t[0]], v[t[2]] - v[t[0]]), n[t[0]]), 0f, "not inside out");
            // RunWristHud: at (0, 0.05, -0.12) on the hand, pitched 45 degrees, so its reader's side is y - z > 0.17.
            Assert.Less(v.Max(p => p.y - p.z), 0.17f, "the forearm would cover the wrist HUD text");
        }

        [TestCase("RunArena")]
        [TestCase("Training")]
        [TestCase("Phase6_Boot")]
        public void PlayerGear_HasNoToonLook(string scene)
        {
            var opened = EditorSceneManager.OpenScene($"Assets/Ronin7/Scenes/{scene}.unity", OpenSceneMode.Additive);
            try
            {
                var gear = opened.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true))
                    .Where(r => r.name == "Hand_L" || r.name == "Hand_R" || (r.transform.parent != null && r.transform.parent.name == "Sword_Katana")).ToList();
                Assert.AreEqual(scene == "Phase6_Boot" ? 2 : 10, gear.Count, "two hands, and two swords of four parts");
                foreach (var r in gear)
                    foreach (var m in r.sharedMaterials)
                        StringAssert.DoesNotContain("Samurai", m.shader.name, r.name);
                foreach (var guard in gear.Where(r => r.name == "Guard"))
                    Assert.Less(guard.localBounds.size.z * guard.transform.lossyScale.z, 0.06f, "a thin tsuba and its collar, not a block");
            }
            finally { EditorSceneManager.CloseScene(opened, true); }
        }
    }
}
