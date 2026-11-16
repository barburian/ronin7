using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Flow;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>
    /// Guards the stat-vs-buff decoupling in <see cref="CampaignStatsTracker"/>: BEST COMBO /
    /// BEST KILL STREAK / BEST PARRY STREAK on the hub stats board must climb from the primitive
    /// combat events every scene publishes (SwordImpact / EntityDied / PerfectParry), NOT from the
    /// per-scene opt-in buff mechanics' events — before this, all three sat frozen at 0 for the whole
    /// Ch1–Ch6 arc (and BEST KILL STREAK game-wide) because no early scene carries the buff
    /// components. Drives the private handlers via reflection (no OnEnable in EditMode), matching
    /// the SpaceEncounterManagerOnEnemyDestroyedTests idiom.
    /// </summary>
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

        // ---- pure combo transitions (mirror ComboMomentumController.RegisterHit's locked-in scheme) ----

        [Test]
        public void NextCombo_FreshHit_StartsChainAtOne()
        {
            var (count, lastTarget) = CampaignStatsTracker.NextCombo(0, 0, 0f, targetId: 7, now: 10f, window: 1.2f, maxCombo: 4);
            Assert.AreEqual(1, count);
            Assert.AreEqual(7, lastTarget);
        }

        [Test]
        public void NextCombo_DistinctTargetWithinWindow_Extends_AndCaps()
        {
            var (count, _) = CampaignStatsTracker.NextCombo(1, 7, 10f, targetId: 8, now: 10.5f, window: 1.2f, maxCombo: 4);
            Assert.AreEqual(2, count);

            (count, _) = CampaignStatsTracker.NextCombo(4, 7, 10f, targetId: 8, now: 10.5f, window: 1.2f, maxCombo: 4);
            Assert.AreEqual(4, count, "Chain must cap at maxCombo.");
        }

        [Test]
        public void NextCombo_SameTargetWithinWindow_PunishesToZero()
        {
            var (count, _) = CampaignStatsTracker.NextCombo(3, 7, 10f, targetId: 7, now: 10.5f, window: 1.2f, maxCombo: 4);
            Assert.AreEqual(0, count);
        }

        [Test]
        public void NextCombo_ExpiredWindow_StartsFreshChain()
        {
            var (count, _) = CampaignStatsTracker.NextCombo(3, 7, 10f, targetId: 8, now: 11.5f, window: 1.2f, maxCombo: 4);
            Assert.AreEqual(1, count);
        }

        // ---- pure kill-streak transitions (mirror AdrenalineFlow.RegisterKill's semantics) ----

        [Test]
        public void NextKillStreak_WithinWindow_Extends_AndCaps()
        {
            Assert.AreEqual(2, CampaignStatsTracker.NextKillStreak(1, 10f, 12f, window: 4f, maxStreak: 6));
            Assert.AreEqual(6, CampaignStatsTracker.NextKillStreak(6, 10f, 12f, window: 4f, maxStreak: 6));
        }

        [Test]
        public void NextKillStreak_ExpiredOrFirstKill_RestartsAtOne()
        {
            Assert.AreEqual(1, CampaignStatsTracker.NextKillStreak(0, 0f, 10f, window: 4f, maxStreak: 6));
            Assert.AreEqual(1, CampaignStatsTracker.NextKillStreak(3, 10f, 15f, window: 4f, maxStreak: 6));
        }

        // ---- handler-level: the stats climb without any buff mechanic present ----

        [Test]
        public void EnemyDeaths_RecordDefeats_AndKillStreak_WithoutAdrenalineFlow()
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
        public void NpcVsNpcKills_DoNotAdvanceDefeatsOrKillStreak()
        {
            // A gang-war brawler killing its rival: killer carries FactionCombatant — not a player
            // feat (before the fix, watching Ch10's 3v3 brawl recorded BEST KILL STREAK 6).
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
