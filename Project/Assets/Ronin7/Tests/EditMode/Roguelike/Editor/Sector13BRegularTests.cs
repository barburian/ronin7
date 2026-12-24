using NUnit.Framework;
using UnityEngine;
using Ronin7.Core;
using Ronin7.EditorTools;
using Ronin7.Enemies;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-09: the 13B regulars' pure rules (A18.6).</summary>
    public class Sector13BRegularTests
    {
        [TestCase(true, 1.5f, true)]   // high guard blocks a head/chest hit
        [TestCase(true, 0.5f, false)]  // ...and leaves the legs open
        [TestCase(false, 0.5f, true)]  // low guard blocks a leg hit
        [TestCase(false, 1.5f, false)] // ...and leaves the top open
        public void StanceMonk_BlocksOnlyTheGuardedHalf(bool high, float hitHeight, bool blocked) =>
            Assert.AreEqual(blocked, StanceMonk.Blocks(high, hitHeight));

        [Test]
        public void StanceMonk_WaistSplitsTheBodyAtTheHips() =>
            Assert.IsTrue(StanceMonk.Blocks(true, StanceMonk.WaistHeight));

        [Test]
        public void BoneCaller_RaisesOnlyAFallenNearbyRegular_UnderTheCap()
        {
            float near = 4f * 4f, far = (BoneCaller.RaiseRadius + 1f) * (BoneCaller.RaiseRadius + 1f);
            Assert.IsTrue(BoneCaller.CanRaise(true, true, false, false, near, 2));
            Assert.IsFalse(BoneCaller.CanRaise(false, true, false, false, near, 2), "alive");
            Assert.IsFalse(BoneCaller.CanRaise(true, false, false, false, near, 2), "body already gone");
            Assert.IsFalse(BoneCaller.CanRaise(true, true, true, false, near, 2), "boss");
            Assert.IsFalse(BoneCaller.CanRaise(true, true, false, true, near, 2), "another caller");
            Assert.IsFalse(BoneCaller.CanRaise(true, true, false, false, far, 2), "out of range");
            Assert.IsFalse(BoneCaller.CanRaise(true, true, false, false, near, RunScaling.MaxConcurrentEnemies), "raised ones count toward the cap");
            Assert.AreEqual(0.5f, BoneCaller.HealthFraction);
        }

        [Test]
        public void Sapper_Bomb_IsASlowReflectableLobThatReachesTheKiteBand()
        {
            var lob = EnemyWeaponBuilder.PatternsFor("Bomb")[0].strikes[0];
            Assert.IsTrue(lob.Ranged);
            Assert.Greater(lob.boltGravity, 0f, "arcs");
            var v = ShotRules.LobVelocity(Vector3.up * 1.5f, Vector3.forward * (Enemy.KiteMax + 1f), lob.boltGravity, lob.airTime); // timed: any distance is in reach
            Assert.LessOrEqual(v.magnitude, 9f, "slow enough to bat back");
            Assert.AreEqual(("Bomb", (string)null), EnemyWeaponBuilder.KitFor("Sapper"));
        }
    }
}
