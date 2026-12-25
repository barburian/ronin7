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
    }
}
