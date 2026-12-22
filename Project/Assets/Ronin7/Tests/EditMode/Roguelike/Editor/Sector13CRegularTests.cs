using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-13: the 13C regulars' rules (A18.6).</summary>
    public class Sector13CRegularTests
    {
        private GameObject go;

        [SetUp] public void SetUp() => RunState.Begin(1u);

        [TearDown]
        public void TearDown()
        {
            if (go != null) Object.DestroyImmediate(go);
            RunState.End();
        }

        private CollectorEnemy NewCollector()
        {
            go = new GameObject("Collector");
            go.AddComponent<Health>();
            return go.AddComponent<CollectorEnemy>();
        }

        [TestCase(100, 0, 5)]
        [TestCase(3, 0, 3)]    // never below 0
        [TestCase(0, 0, 0)]
        [TestCase(100, 13, 2)] // tops up to the cap
        [TestCase(100, 15, 0)]
        public void Collector_StealAmount(int shards, int held, int expected) =>
            Assert.AreEqual(expected, CollectorEnemy.StealAmount(shards, held));

        [Test]
        public void Collector_ReturnsEverythingOnce()
        {
            var c = NewCollector();
            RunState.AddShards(12);
            c.Steal(); c.Steal(); c.Steal(); c.Steal();
            Assert.AreEqual(0, RunState.Shards);
            Assert.AreEqual(12, c.Held);
            c.ReturnShards(); c.ReturnShards();
            Assert.AreEqual(12, RunState.Shards);
            Assert.AreEqual(0, c.Held);
        }

        [Test]
        public void Collector_RunEndsWhileItHoldsShards_NothingLeaksIntoTheNextRun()
        {
            var c = NewCollector();
            RunState.AddShards(12);
            c.Steal();
            RunState.End();
            Object.DestroyImmediate(go); // the arena unloads with it alive
            RunState.Begin(2u);
            Assert.AreEqual(0, RunState.Shards);
        }

        private DiverEnemy NewDiver(out Health hp)
        {
            go = new GameObject("Diver");
            hp = go.AddComponent<Health>();
            go.AddComponent<CapsuleCollider>();
            var rig = new GameObject("Rig_Root").transform;
            rig.SetParent(go.transform, false);
            var d = go.AddComponent<DiverEnemy>();
            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            def.maxHealth = 60f; def.weakness = WeaknessKind.Blink; def.exploitMultiplier = 2f;
            d.Configure(def, 8f);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("bladeTip not wired"));
            Call(hp, "Awake"); Call(d, "Awake");
            return d;
        }

        private static void Call(object o, string method)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var m = t.GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly);
                if (m != null) { m.Invoke(o, null); return; }
            }
        }

        [TestCase(0f, 0f, 5f, 0f)]
        [TestCase(0f, 0f, 0f, 0f)]     // right on top of the player
        [TestCase(7.4f, 0f, 7.5f, 0f)] // between the player and the wall
        [TestCase(7.4f, 7.4f, 7.5f, 7.5f)]
        [TestCase(-7.4f, 3f, -7.5f, 3f)]
        public void Diver_NeverSurfacesInsideTheComfortRadius(float px, float pz, float dx, float dz)
        {
            var player = new Vector3(px, 0f, pz);
            Vector3 p = DiverEnemy.SurfacePoint(new Vector3(dx, 0f, dz), player, 1.8f, 8f);
            Assert.GreaterOrEqual(Vector3.Distance(p, player), DiverEnemy.ComfortRadius);
            Assert.AreEqual(p, Enemy.ClampToArena(p, 8f));
        }

        [Test]
        public void Diver_Under_IsUntouchableExceptByStatusTicks()
        {
            var d = NewDiver(out Health hp);
            d.SetPhase(DiverEnemy.Phase.Track, 1f);
            Assert.IsTrue(d.Submerged);
            Assert.IsTrue(d.IsEliteOrBoss); // the lasso skips it
            Assert.IsFalse(go.GetComponent<Collider>().enabled);
            hp.ApplyDamage(new DamageInfo(20f, Vector3.zero, Vector3.forward, null, DamageType.Melee));
            Assert.AreEqual(60f, hp.Current);
            hp.ApplyDamage(new DamageInfo(20f, Vector3.zero, Vector3.forward, null, DamageType.Status));
            Assert.AreEqual(40f, hp.Current);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Diver_KilledUnder_DiesOnTheFloor(bool failsafe)
        {
            var d = NewDiver(out Health hp);
            hp.Died += () => Assert.IsFalse(d.Submerged); // subscribed after the enemy, like the arena
            Transform rig = go.transform.Find("Rig_Root");
            d.SetPhase(DiverEnemy.Phase.Lock, 1f);
            rig.localPosition = Vector3.down;
            if (failsafe) hp.KillSilently();
            else hp.ApplyDamage(new DamageInfo(100f, Vector3.zero, Vector3.forward, null, DamageType.Status));
            Assert.IsFalse(hp.IsAlive);
            Assert.AreEqual(DiverEnemy.Phase.None, d.Dive);
            Assert.AreEqual(Vector3.zero, rig.localPosition);
            Assert.AreEqual(0f, go.transform.position.y);
            Assert.IsTrue(go.GetComponent<Collider>().enabled);
        }
    }
}
