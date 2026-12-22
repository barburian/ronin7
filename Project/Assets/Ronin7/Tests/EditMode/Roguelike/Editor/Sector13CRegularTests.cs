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
    }
}
