using NUnit.Framework;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>Enemies do not stand inside each other.</summary>
    public class BodySpacingTests
    {
        const float Body = 0.4f, Boss = 0.6f;

        [Test] public void ApartBodies_AreLeftAlone() =>
            Assert.AreEqual(Vector3.zero, Enemy.PushApart(Vector3.zero, new Vector3(0.81f, 0f, 0f), Body, Body, 0, true));

        [Test] public void EqualBodies_ShareTheWayOut_Flat()
        {
            Vector3 a = new Vector3(0f, 0f, 0f), b = new Vector3(0.3f, 0.2f, 0.4f);
            Vector3 pa = Enemy.PushApart(a, b, Body, Body, 0, true), pb = Enemy.PushApart(b, a, Body, Body, 0, false);
            Assert.AreEqual(0f, (pa + pb).magnitude, 1e-5f);
            Assert.AreEqual(0f, pa.y);
            Vector3 gap = a + pa - b - pb; gap.y = 0f;
            Assert.AreEqual(Body + Body, gap.magnitude, 1e-4f);
        }

        [Test] public void ABoss_NeverYieldsToAnAdd()
        {
            Vector3 add = new Vector3(0.5f, 0f, 0f);
            Assert.AreEqual(Vector3.zero, Enemy.PushApart(Vector3.zero, add, Boss, Body, 2, true));
            Assert.AreEqual(Boss + Body, (add + Enemy.PushApart(add, Vector3.zero, Body, Boss, -2, false)).x, 1e-4f);
        }

        [Test] public void TheWiderOne_MovesLess() =>
            Assert.Less(Enemy.PushApart(Vector3.zero, Vector3.right * 0.5f, Boss, Body, 0, true).magnitude,
                Enemy.PushApart(Vector3.zero, Vector3.right * 0.5f, Body, Boss, 0, true).magnitude);

        [Test] public void OnTheSameSpot_TheyPartOppositeWays() =>
            Assert.Less(Vector3.Dot(Enemy.PushApart(Vector3.one, Vector3.one, Body, Body, 0, true),
                Enemy.PushApart(Vector3.one, Vector3.one, Body, Body, 0, false)), 0f);
    }
}
