using NUnit.Framework;
using System.Reflection;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Player;
using UnityEngine;
using UnityEngine.XR;

namespace Ronin7.Tests.EditMode
{
    /// <summary>BUG-34 guard: the shared off-hand lookup follows GameSettings.LeftHanded.</summary>
    public class HapticHandTests
    {
        private GameSettings _saved;

        [SetUp] public void SetUp() => _saved = GameSettings.Active;
        [TearDown] public void TearDown() => GameSettings.Active = _saved;

        [Test]
        public void HapticHand_FollowsLeftHanded()
        {
            var s = GameSettings.Default;
            s.LeftHanded = false;
            GameSettings.Active = s;
            Assert.AreEqual(XRNode.LeftHand, HandednessRig.OffHand(GameSettings.Active.LeftHanded));

            s.LeftHanded = true;
            GameSettings.Active = s;
            Assert.AreEqual(XRNode.RightHand, HandednessRig.OffHand(GameSettings.Active.LeftHanded));
        }

        /// <summary>B6-5: Double Katana cuts with both hands; the buzz goes to the hand holding the blade that hit.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void StrikeHand_IsTheHandHoldingTheBladeThatHit(bool leftHanded)
        {
            var s = GameSettings.Default;
            s.LeftHanded = leftHanded;
            GameSettings.Active = s;
            var instance = typeof(VRRig).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public);
            var before = VRRig.Instance;
            var root = new GameObject("Rig");
            try
            {
                var rig = root.AddComponent<VRRig>();
                rig.LeftHand = new GameObject("L").transform;
                rig.RightHand = new GameObject("R").transform;
                rig.LeftHand.SetParent(root.transform);
                rig.RightHand.SetParent(root.transform);
                instance.SetValue(null, rig);
                foreach (var node in new[] { XRNode.LeftHand, XRNode.RightHand })
                {
                    var blade = new GameObject("Blade", typeof(BoxCollider)).AddComponent<BladeDamager>();
                    blade.transform.SetParent(node == XRNode.LeftHand ? rig.LeftHand : rig.RightHand);
                    BladeDamager.Striking = blade;
                    Assert.AreEqual(node, HandednessRig.StrikeHand());
                }
                BladeDamager.Striking = null;
                Assert.AreEqual(HandednessRig.MainHand(leftHanded), HandednessRig.StrikeHand(), "no blade hit: main hand");
            }
            finally
            {
                BladeDamager.Striking = null;
                instance.SetValue(null, before);
                Object.DestroyImmediate(root);
            }
        }
    }
}
