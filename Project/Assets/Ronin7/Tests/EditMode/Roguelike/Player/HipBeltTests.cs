using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Player;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Player
{
    /// <summary>N0-6: the holsters stay at the player's hips.</summary>
    public class HipBeltTests
    {
        [Test]
        public void LookingDownAtTheHip_DoesNotPushItAway()
        {
            Vector3 neck = new Vector3(0.6f, 1.55f, -0.4f), eye = new Vector3(0f, 0.12f, 0.1f);
            Vector3 ahead = HipBelt.Hips(neck + eye, Quaternion.identity);
            Quaternion down = Quaternion.Euler(70f, 0f, 0f);
            Vector3 looking = HipBelt.Hips(neck + down * eye, down);
            Assert.Less(new Vector2(ahead.x - looking.x, ahead.z - looking.z).magnitude, 0.01f);
            Assert.AreEqual(0.6f, ahead.x, 1e-4f, "it went along with the step to the side");
        }

        [TestCase(1.9f)] [TestCase(1.65f)] [TestCase(1.4f)] [TestCase(1f, Description = "crouched")]
        public void HangsAtHipHeight(float eyes) =>
            Assert.AreEqual(eyes * 0.55f, HipBelt.Hips(new Vector3(0f, eyes, 0f), Quaternion.identity).y, 1e-4f);

        [Test]
        public void HeadYaw_HoldsWhileLookingStraightDownOrUp([Values(-89f, -50f, 0f, 50f, 89f)] float pitch) =>
            Assert.AreEqual(0f, Mathf.DeltaAngle(70f, HipBelt.HeadYaw(Quaternion.Euler(pitch, 70f, 0f))), 0.1f);

        [Test]
        public void AGlanceLeavesIt_ATurnTakesItAlong()
        {
            Assert.AreEqual(0f, HipBelt.StepYaw(0f, 29f, 1f), "a look to the side");
            float belt = 0f;
            for (int i = 0; i < 36; i++) belt = HipBelt.StepYaw(belt, 60f, 1f / 72f);
            Assert.Less(belt, 22f, "half a second over the shoulder");
            belt = 170f;
            for (int i = 0; i < 108; i++) belt = HipBelt.StepYaw(belt, -90f, 1f / 72f);
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(belt, -90f)), 40f, "1.5 s after a real turn, the short way round");
        }

        [Test]
        public void ABladeAtTheHip_IsNoSwing_AThrownOneIs([Values] bool holstered)
        {
            var hip = new GameObject("hip");
            var go = new GameObject("Sword", typeof(Rigidbody), typeof(Grabbable), typeof(BoxCollider), typeof(BladeDamager));
            try
            {
                if (holstered) go.transform.SetParent(hip.transform, false);
                var blade = go.GetComponent<BladeDamager>();
                const System.Reflection.BindingFlags f = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(BladeDamager).GetMethod("Awake", f).Invoke(blade, null);
                go.transform.position += Vector3.right * 0.2f; // 10 m/s in one physics step
                typeof(BladeDamager).GetMethod("FixedUpdate", f).Invoke(blade, null);
                Assert.AreEqual(holstered, blade.Speed == 0f, blade.Speed.ToString());
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(hip); }
        }

        [TestCase("RunArena")] [TestCase("Training")]
        public void EveryHolsterHangsOnTheBelt(string scene)
        {
            var s = EditorSceneManager.OpenPreviewScene($"Assets/Ronin7/Scenes/{scene}.unity");
            try
            {
                Transform rig = null;
                foreach (var root in s.GetRootGameObjects())
                    if (root.GetComponentInChildren<VRRig>(true) is VRRig r) rig = r.transform;
                var belt = rig.Find(HipBelt.BeltName);
                Assert.IsNotNull(belt.GetComponent<HipBelt>());
                foreach (var name in new[] { "HipAnchor", KatanaHolster.OffhandAnchorName, "PolearmAnchor", "ShieldAnchor", "WhipAnchor" })
                {
                    var a = belt.Find(name);
                    Assert.IsNotNull(a, name);
                    Assert.AreEqual(0f, a.localPosition.y, 1e-4f, name + " at hip height");
                    Assert.That(Mathf.Abs(a.localPosition.x), Is.InRange(0.18f, 0.25f), name + " beside the body, not in it");
                }
                foreach (var name in new[] { "HipAnchor", KatanaHolster.OffhandAnchorName })
                {
                    Vector3 blade = belt.Find(name).localRotation * Vector3.forward;
                    Assert.Less(blade.y, -0.3f, name + ": the blade hangs down");
                    Assert.Less(blade.z, -0.3f, name + ": and back");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(s); }
        }
    }
}
