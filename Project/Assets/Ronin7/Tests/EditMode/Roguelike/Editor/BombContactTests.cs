using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike
{
    /// <summary>User rule (Beta B4): a bomb goes off on whatever it touches first and hurts everyone inside its ring once.</summary>
    public class BombContactTests
    {
        private const float Radius = 0.16f, Ring = 1.3f;
        private static readonly Vector3 Far = new Vector3(500f, 0f, 500f); // clear of the open scene
        private readonly System.Collections.Generic.List<GameObject> made = new System.Collections.Generic.List<GameObject>();
        private readonly System.Collections.Generic.List<Vector3> bursts = new System.Collections.Generic.List<Vector3>();

        [SetUp] public void SetUp() => EventBus.Subscribe<ProjectileImpact>(OnImpact);

        [TearDown]
        public void TearDown()
        {
            EventBus.Unsubscribe<ProjectileImpact>(OnImpact);
            foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
            made.Clear();
            bursts.Clear();
        }

        private void OnImpact(ProjectileImpact e) => bursts.Add(e.WorldPoint);

        private GameObject Block(Vector3 at, Vector3 size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.transform.position = Far + at;
            g.transform.localScale = size;
            made.Add(g);
            Physics.SyncTransforms();
            return g;
        }

        private Projectile Bomb(GameObject owner)
        {
            var g = new GameObject("Bomb", typeof(Rigidbody), typeof(SphereCollider), typeof(TrailRenderer));
            made.Add(g);
            var p = g.AddComponent<Projectile>();
            typeof(Projectile).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(p, null);
            p.Launch(null, owner, Far + Vector3.up * 2f, Quaternion.LookRotation(Vector3.forward), 7f, 10f, 4f, Radius, Color.yellow, null, 9f, BulletShape.Grenade, Ring);
            return p;
        }

        [Test]
        public void ThinWall_IsNotTunnelled_AndTheBlastIsAtTheContact()
        {
            Block(new Vector3(0f, 2f, 5f), new Vector3(4f, 4f, 0.02f));
            Bomb(null).FlyBomb(Vector3.forward * 10f, Radius);
            Assert.AreEqual(1, bursts.Count, "once per bomb");
            Assert.AreEqual(Far.z + 4.99f, bursts[0].z, 0.02f);
        }

        [Test]
        public void NearestContactWins()
        {
            Block(new Vector3(0f, 2f, 8f), new Vector3(4f, 4f, 0.1f));
            Block(new Vector3(0f, 2f, 4f), new Vector3(4f, 4f, 0.1f));
            Bomb(null).FlyBomb(Vector3.forward * 10f, Radius);
            Assert.AreEqual(Far.z + 3.95f, bursts[0].z, 0.02f);
        }

        [Test]
        public void ThrowerAndTriggerZones_DoNotSetItOff()
        {
            var thrower = Block(Vector3.up * 2f, Vector3.one);
            Block(new Vector3(0f, 2f, 2f), Vector3.one).GetComponent<Collider>().isTrigger = true;
            Bomb(thrower).FlyBomb(Vector3.forward * 4f, Radius);
            Assert.AreEqual(0, bursts.Count);
        }

        [Test]
        public void FloorWithoutACollider_StillSetsItOff()
        {
            Bomb(null).FlyBomb(Vector3.down * 1.9f, Radius); // no firer = no floor height
            Assert.AreEqual(0, bursts.Count);
            var thrower = Block(new Vector3(0f, 0f, -5f), Vector3.one);
            Bomb(thrower).FlyBomb(Vector3.down * 1.9f, Radius);
            Assert.AreEqual(1, bursts.Count);
            Assert.AreEqual(0f, bursts[0].y, 1e-4f);
        }

        [Test]
        public void EnemyBomb_SparesEnemies_BattedBomb_HitsAllInsideTheRingOnce()
        {
            Health Foe(float x)
            {
                var g = Block(new Vector3(x, 2f, 5f), Vector3.one * 0.4f);
                var h = g.AddComponent<Health>();
                typeof(Health).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(h, null);
                if (!Health.Active.Contains(h)) Health.Active.Add(h); // OnEnable does not run in edit mode
                return h;
            }
            Health hit = Foe(0f), near = Foe(1.1f), outside = Foe(1.6f);
            float full = hit.Current;
            try
            {
                Bomb(null).FlyBomb(Vector3.forward * 10f, Radius);
                Assert.AreEqual(1, bursts.Count);
                Assert.AreEqual(full, hit.Current, "an enemy's own bomb hurts only the player");

                var player = new GameObject("Player");
                made.Add(player);
                var b = Bomb(null);
                b.Reflect(player);
                b.transform.rotation = Quaternion.identity;
                b.FlyBomb(Vector3.forward * 10f, Radius);
                Assert.AreEqual(2, bursts.Count);
                Assert.AreEqual(full - 10f * Projectile.ReflectDamage, hit.Current, 1e-3f);
                Assert.AreEqual(full - 10f * Projectile.ReflectDamage, near.Current, 1e-3f);
                Assert.AreEqual(full, outside.Current, 1e-3f);
            }
            finally { foreach (var h in new[] { hit, near, outside }) Health.Active.Remove(h); }
        }
    }
}
