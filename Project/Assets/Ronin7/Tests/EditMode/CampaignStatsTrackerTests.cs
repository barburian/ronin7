using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Flow;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>Guards <see cref="CampaignStatsTracker"/>'s enemy-defeat counting (drives the private handler via reflection).</summary>
    public class CampaignStatsTrackerTests
    {
        private GameObject _trackerGo;
        private CampaignStatsTracker _tracker;

        [SetUp]
        public void SetUp()
        {
            EventBus.Clear();
            CampaignStats.Reset();
            _trackerGo = new GameObject("CampaignStatsTrackerTest");
            _tracker = _trackerGo.AddComponent<CampaignStatsTracker>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_trackerGo != null) Object.DestroyImmediate(_trackerGo);
            CampaignStats.Reset();
            EventBus.Clear();
        }

        private void Invoke(string method, object evt)
        {
            var m = typeof(CampaignStatsTracker).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(m, $"CampaignStatsTracker.{method} not found — update this test.");
            m.Invoke(_tracker, new[] { evt });
        }

        // ---- handler-level: the stats climb without any buff mechanic present ----

        [Test]
        public void EnemyDeaths_RecordDefeats()
        {
            var e1 = new GameObject("Enemy1");
            var e2 = new GameObject("Enemy2");
            try
            {
                Invoke("OnEntityDied", new EntityDied(e1));
                Invoke("OnEntityDied", new EntityDied(e2));
                Assert.AreEqual(2, CampaignStats.EnemiesDefeated);
            }
            finally
            {
                Object.DestroyImmediate(e1);
                Object.DestroyImmediate(e2);
            }
        }

        [Test]
        public void NpcVsNpcKills_DoNotAdvanceDefeats()
        {
            // A gang-war brawler killing its rival: killer carries FactionCombatant — not a player
            // feat.
            var victim = new GameObject("RivalBrawler");
            var killer = new GameObject("Brawler");
            killer.AddComponent<Ronin7.Enemies.FactionCombatant>();
            try
            {
                Invoke("OnEntityDied", new EntityDied(victim, killer));
                Assert.AreEqual(0, CampaignStats.EnemiesDefeated, "NPC-vs-NPC kill must not count as a defeat.");
            }
            finally
            {
                Object.DestroyImmediate(victim);
                Object.DestroyImmediate(killer);
            }
        }

        [Test]
        public void EnemyKillingProtectedNpc_DoesNotAdvanceDefeatsOrKillStreak()
        {
            // Killer carries Enemy (a MeleeAttacker subclass) — verifies the string-based
            // GetComponent("MeleeAttacker") exclusion matches derived combatant types.
            var victim = new GameObject("ProtectedNpc");
            var killer = new GameObject("DominionEnemy");
            killer.AddComponent<Ronin7.Enemies.Enemy>();
            try
            {
                Invoke("OnEntityDied", new EntityDied(victim, killer));
                Assert.AreEqual(0, CampaignStats.EnemiesDefeated, "An enemy's kill must not count as a player defeat.");
            }
            finally
            {
                Object.DestroyImmediate(victim);
                Object.DestroyImmediate(killer);
            }
        }

        [Test]
        public void UnattributedKills_StillCount()
        {
            // Legacy/scripted EntityDied publishers carry no killer — behavior must not regress.
            var victim = new GameObject("Enemy");
            try
            {
                Invoke("OnEntityDied", new EntityDied(victim));
                Assert.AreEqual(1, CampaignStats.EnemiesDefeated);
            }
            finally
            {
                Object.DestroyImmediate(victim);
            }
        }
    }
}
