using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.EditorTools;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Editor
{
    /// <summary>P8-02c: ranged strikes fire through Enemy.FireProjectile (a pooled, arcing bolt, never hitscan).</summary>
    public class RangedHookTests
    {
        private const string SpawnTablePath = "Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset";
        private int calls; private float lastSpeed, lastGravity;

        [SetUp]
        public void SetUp()
        {
            calls = 0;
            Enemy.FireProjectile = (owner, pos, rot, speed, dmg, life, radius, col, grav, shape, blast) => { calls++; lastSpeed = speed; lastGravity = grav; };
        }

        [TearDown] public void TearDown() => Enemy.FireProjectile = null;

        [Test]
        public void Ranged_FiresViaPoolHook()
        {
            var bow = EnemyWeaponBuilder.Load("Bow");
            if (bow == null) Assert.Fail("EW_Bow missing - run Compose Enemy Weapons (additive).");
            var go = new GameObject("RangedTest");
            go.SetActive(false); // no Awake
            try
            {
                var e = go.AddComponent<Enemy>();
                e.Configure(ScriptableObject.CreateInstance<EnemyDefinition>());
                int shots = 0;
                System.Action<BoltFired> onShot = _ => shots++;
                EventBus.Subscribe(onShot);
                try { e.FireStrike(bow.patterns[0].strikes[0]); e.FireStrike(Strike.Chop); }
                finally { EventBus.Unsubscribe(onShot); }
                Assert.AreEqual(1, shots, "one shot sound event per bolt, none for melee");
                Assert.AreEqual(1, calls);
                Assert.Greater(lastSpeed, 0f);
                Assert.Greater(lastGravity, 0f);
                e.FireStrike(Strike.Chop); // melee never fires
                Assert.AreEqual(1, calls);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TestCase("Bow", true)]
        [TestCase("Crossbow", true)]
        [TestCase("Bomb", true)]
        [TestCase("Blaster", false)]
        [TestCase("Staff", false)]
        public void OnlyArrowsAndThrowsWhoosh(string weapon, bool loosed) => Assert.AreEqual(loosed, EnemyWeaponBuilder.Load(weapon).loosed);

        /// <summary>B6-8: the string that is pulled is the only one; it runs between the points the glow line uses.</summary>
        [Test]
        public void Bow_HasOneString_ThatCanBePulled()
        {
            var bow = EnemyWeaponBuilder.Load("Bow");
            var cord = bow.prefab.transform.Find(MeleeAttacker.BowStringName).GetComponent<SkinnedMeshRenderer>();
            Assert.AreEqual(1, cord.sharedMesh.blendShapeCount);
            Assert.AreEqual(EnemyWeaponBuilder.BowString, bow.stringTop);
            var limbs = bow.prefab.GetComponentInChildren<MeshFilter>();
            Assert.AreSame(limbs.GetComponent<Renderer>().sharedMaterial, cord.sharedMaterial, "no extra material");
            Vector3[] at = limbs.sharedMesh.vertices;
            foreach (int i in limbs.sharedMesh.triangles)
            {
                Vector3 p = bow.prefab.transform.InverseTransformPoint(limbs.transform.TransformPoint(at[i]));
                Assert.IsFalse(Mathf.Abs(p.z) < 0.3f && p.y > 0.2f, "the straight string is gone from the limbs");
            }
        }

        /// <summary>A humanoid with a bow must warn as a shooter: the windup event carries it, not the body's components.</summary>
        [TestCase("Bow", true)]
        [TestCase("Blaster", true)]
        [TestCase("Sword", false)]
        public void WindupEvent_SaysWhetherTheStrikeIsAShot(string weapon, bool ranged)
        {
            var w = EnemyWeaponBuilder.Load(weapon);
            Assert.IsNotNull(w, weapon);
            var go = new GameObject("RangedTest");
            go.SetActive(false); // no Awake
            var seen = new System.Collections.Generic.List<bool>();
            System.Action<AttackWindupStarted> onWindup = a => seen.Add(a.Ranged);
            EventBus.Subscribe(onWindup);
            try
            {
                var e = go.AddComponent<Enemy>();
                e.Configure(ScriptableObject.CreateInstance<EnemyDefinition>());
                e.Equip(w);
                typeof(MeleeAttacker).GetMethod("BeginAttack", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(e, null);
                Assert.AreEqual(new[] { ranged }, seen.ToArray());
            }
            finally { EventBus.Unsubscribe(onWindup); Object.DestroyImmediate(go); }
        }

        [TestCase("Bow", 2f)]
        [TestCase("Crossbow", 2f)]
        [TestCase("Staff", 2f)]
        [TestCase("Blaster", 1.5f)]
        public void RangedKit_DamagePinned(string kit, float expected)
        {
            var w = EnemyWeaponBuilder.Load(kit);
            Assert.IsNotNull(w, kit);
            Assert.IsTrue(w.ranged, kit);
            Assert.AreEqual(expected, w.damage, 0.0001f, kit);
        }

        [Test]
        public void Ranged_ProjectileNotHitscan()
        {
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
            if (table == null) Assert.Ignore("Spawn table not built.");
            int ranged = 0;
            foreach (var kit in table.kits)
                foreach (var p in kit.main.patterns)
                    foreach (var s in p.strikes)
                        if (s.Ranged)
                        {
                            ranged++;
                            Assert.That(s.boltSpeed, Is.GreaterThan(0f).And.LessThanOrEqualTo(s.lockAim ? 16f : 12f), kit.main.name); // a locked aim shows its line first
                            Assert.IsTrue(kit.main.ranged, kit.main.name + " has a ranged strike but the kit flag is off");
                        }
            Assert.Greater(ranged, 0);
        }

        [TestCase(10f, 0f, 8f, 6f)]
        [TestCase(2f, -1f, 4f, 6f)]
        [TestCase(12f, 0.5f, 10f, 3f)]
        public void BallisticDirection_HitsTarget(float dx, float dy, float speed, float gravity)
        {
            var from = Vector3.zero; var to = new Vector3(dx, dy, 0f);
            Vector3 v = Enemy.BallisticDirection(from, to, speed, gravity) * speed, p = from;
            float best = float.MaxValue;
            for (int i = 0; i < 1000 && p.y > -5f; i++)
            {
                v += Vector3.down * (gravity * 0.01f);
                p += v * 0.01f;
                best = Mathf.Min(best, Vector3.Distance(p, to));
            }
            Assert.Less(best, 0.2f);
        }

        /// <summary>0.18.5: bolts aimed at the eyes slid over a standing player (the body capsule ends there). At chest height, straight and
        /// lobbed, the whole bolt must be inside the body.</summary>
        [Test]
        public void Bolts_ReachTheUpperChestOfAStandingPlayer([Values(0f, 9.81f)] float gravity)
        {
            const float eyes = 1.6f, speed = 10f, radius = 0.25f;
            Vector3 muzzle = Vector3.zero;
            Vector3 dir = Vector3.zero;
            Enemy.FireProjectile = (owner, pos, rot, sp, dmg, life, r, col, grav, shape, blast) => { muzzle = pos; dir = rot * Vector3.forward; };
            GameObject shooter = new GameObject("shooter"), camGo = null;
            Camera old = Camera.main;
            shooter.SetActive(false);
            try
            {
                if (old == null) { camGo = new GameObject("cam") { tag = "MainCamera" }; old = camGo.AddComponent<Camera>(); }
                Vector3 was = old.transform.position;
                old.transform.position = new Vector3(0f, eyes, 6f);
                var e = shooter.AddComponent<Enemy>();
                e.Configure(ScriptableObject.CreateInstance<EnemyDefinition>());
                Strike s = Strike.Chop;
                s.boltSpeed = speed; s.boltGravity = gravity; s.boltRadius = radius;
                e.FireStrike(s);
                old.transform.position = was;

                float t = (6f - muzzle.z) / (dir.z * speed);
                float height = muzzle.y + dir.y * speed * t - 0.5f * gravity * t * t;
                Assert.That(height, Is.InRange(1f, eyes - radius), "top of the bolt under the top of the body");
            }
            finally { Object.DestroyImmediate(shooter); if (camGo != null) Object.DestroyImmediate(camGo); }
        }

        [Test]
        public void BallisticDirection_NoGravityIsStraight()
        {
            var d = Enemy.BallisticDirection(Vector3.zero, new Vector3(3f, 1f, 4f), 5f, 0f);
            Assert.That(Vector3.Distance(d, new Vector3(3f, 1f, 4f).normalized), Is.LessThan(1e-4f));
        }
    }
}
