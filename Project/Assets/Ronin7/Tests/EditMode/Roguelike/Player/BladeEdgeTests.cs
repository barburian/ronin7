using System.Linq;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Player;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Player
{
    /// <summary>N5: a held katana shows its edge to the cut, not its flat side.</summary>
    public class BladeEdgeTests
    {
        [TestCase("RunArena")] [TestCase("Training")]
        public void BothKatanasAreThinSidewaysInTheHand(string scene)
        {
            var s = EditorSceneManager.OpenPreviewScene($"Assets/Ronin7/Scenes/{scene}.unity");
            try
            {
                var holsters = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<KatanaHolster>(true)).ToList();
                Assert.AreEqual(2, holsters.Count);
                foreach (var h in holsters)
                {
                    var box = h.Sword.GetComponentInChildren<BladeDamager>(true).GetComponent<BoxCollider>();
                    Transform hand = h.Sword.AttachPoint;
                    float Thickness(Vector3 axis)
                    {
                        Vector3 half = box.transform.InverseTransformDirection(axis);
                        return Vector3.Scale(new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z)), Vector3.Scale(box.size, box.transform.lossyScale)).magnitude;
                    }
                    Assert.Less(Thickness(hand.right) * 2f, Thickness(hand.up), h.Sword.name);
                }

                Transform pole = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PolearmShieldGear>(true)).Single().polearm.transform;
                var head = pole.Find("PolearmVisual").GetComponentsInChildren<MeshFilter>(true)
                    .SelectMany(f => f.sharedMesh.vertices.Select(v => pole.InverseTransformPoint(f.transform.TransformPoint(v)))).Where(v => v.z > 1.15f).ToList();
                Assert.Greater(-head.Min(v => v.y), 2f * head.Max(v => Mathf.Abs(v.x)), "the polearm's edge points down");
            }
            finally { EditorSceneManager.ClosePreviewScene(s); }
        }

        /// <summary>N14-1: the steel katana is a pair (the left one with the red edge), stays inside its hitbox and has its lit edge (uv.x 0.5) on the cutting side.</summary>
        [TestCase("RunArena")] [TestCase("Training")]
        public void BothKatanasAreTheSameSteelBladeEdgeDown(string scene)
        {
            var s = EditorSceneManager.OpenPreviewScene($"Assets/Ronin7/Scenes/{scene}.unity");
            try
            {
                var swords = s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<KatanaHolster>(true)).Select(h => h.Sword.transform).ToList();
                Assert.AreEqual(2, swords.Count);
                foreach (var part in new[] { "Blade", "Handle", "Guard", "Kashira" })
                {
                    var pair = swords.Select(w => w.Find("Sword_Katana/" + part)).ToList();
                    Assert.AreSame(pair[0].GetComponent<MeshFilter>().sharedMesh, pair[1].GetComponent<MeshFilter>().sharedMesh, part);
                    if (part == "Blade") continue;
                    CollectionAssert.AreEqual(pair[0].GetComponent<Renderer>().sharedMaterials, pair[1].GetComponent<Renderer>().sharedMaterials, part);
                }
                foreach (var w in swords)
                {
                    var blade = w.Find("Sword_Katana/Blade");
                    var box = blade.GetComponent<BoxCollider>();
                    var mesh = blade.GetComponent<MeshFilter>().sharedMesh;
                    var glow = blade.GetComponent<Renderer>().sharedMaterial.GetColor("_EmissionColor");
                    Assert.AreEqual(w.name == "SwordLeft", glow.r > glow.b, w.name + ": left red, right cyan");
                    var room = new Bounds(box.center, box.size * 1.001f);
                    Assert.IsTrue(room.Contains(mesh.bounds.min) && room.Contains(mesh.bounds.max), "the steel stays inside the hitbox");
                    float Down(int i) => w.InverseTransformPoint(blade.TransformPoint(mesh.vertices[i])).y;
                    var nearGuard = Enumerable.Range(0, mesh.vertexCount).Where(i => mesh.uv[i].y < 0.01f).ToList();
                    float edge = nearGuard.Where(i => Mathf.Abs(mesh.uv[i].x - 0.5f) < 0.001f).Max(Down);
                    Assert.Less(edge, nearGuard.Where(i => Mathf.Abs(mesh.uv[i].x - 0.5f) > 0.1f).Min(Down), w.name + ": the lit edge points down");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(s); }
        }
    }
}
