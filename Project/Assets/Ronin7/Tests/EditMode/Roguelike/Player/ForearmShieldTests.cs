using NUnit.Framework;
using Ronin7.Player;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Player
{
    /// <summary>N0-8: with the arm held across the body the shield covers the chest.</summary>
    public class ForearmShieldTests
    {
        [Test]
        public void ArmAcrossTheChest_FacesTheEnemy([Values] bool left)
        {
            // Thumb up, palm to the own chest: the left fist points right, the right fist left.
            float elbowSide = left ? -1f : 1f;
            Quaternion hand = Quaternion.LookRotation(Vector3.up, new Vector3(elbowSide, 0f, 0f));
            Pose p = ForearmShield.InHand(left);
            Assert.Greater(Vector3.Dot(hand * p.rotation * Vector3.forward, Vector3.forward), 0.99f);
            Vector3 centre = hand * (p.position + p.rotation * new Vector3(0f, 0f, ForearmShield.FaceZ));
            Assert.Greater(centre.x * elbowSide, 0.05f, "over the forearm, not the fist");
            Assert.That(centre.z, Is.InRange(0.04f, 0.1f), "in front of the arm");
        }

        [TestCase("RunArena")] [TestCase("Training")]
        public void TheSceneShieldIsStrapped(string scene)
        {
            var s = EditorSceneManager.OpenPreviewScene($"Assets/Ronin7/Scenes/{scene}.unity");
            try
            {
                PolearmShieldGear gear = null;
                foreach (var root in s.GetRootGameObjects())
                    if (root.GetComponentInChildren<PolearmShieldGear>(true) is PolearmShieldGear g) gear = g;
                Assert.IsNotNull(gear.shield.GetComponent<ForearmShield>());
            }
            finally { EditorSceneManager.ClosePreviewScene(s); }
        }
    }
}
