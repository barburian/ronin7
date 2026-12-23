using System;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P3-07: <see cref="Enemy.ConfigurePhases"/> / <see cref="Enemy.AdvancePhase"/> and the Vane
    /// feint telegraph. EditMode GameObject, lifecycle invoked by reflection (WeaknessRulesTests pattern).</summary>
    public class BossPhaseTests
    {
        const BindingFlags Bf = BindingFlags.NonPublic | BindingFlags.Instance;

        static EnemyDefinition Def(string name, float hp, WeaknessKind weakness = WeaknessKind.None)
        {
            var d = ScriptableObject.CreateInstance<EnemyDefinition>();
            d.name = name; d.maxHealth = hp; d.weakness = weakness; d.superArmor = true;
            d.resistMultiplier = 0.5f; d.exploitMultiplier = 2f;
            return d;
        }

        static Enemy Spawn(EnemyDefinition first, params EnemyDefinition[] next)
        {
            var go = new GameObject("boss-phase-test");
            go.SetActive(false);
            var enemy = go.AddComponent<Enemy>();
            enemy.Configure(first);
            if (next.Length > 0) enemy.ConfigurePhases(next); // before Awake, as RunArenaController does (A3.1)
            go.SetActive(true);
            typeof(Health).GetMethod("Awake", Bf).Invoke(go.GetComponent<Health>(), null);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("bladeTip not wired"));
            typeof(Enemy).GetMethod("Awake", Bf).Invoke(enemy, null);
            return enemy;
        }

        static EnemyDefinition DefOf(Enemy e) => (EnemyDefinition)typeof(Enemy).GetField("definition", Bf).GetValue(e);
        static string StateOf(Enemy e) => typeof(MeleeAttacker).GetField("state", Bf).GetValue(e).ToString();

        static void Destroy(params UnityEngine.Object[] objs) { foreach (var o in objs) if (o != null) UnityEngine.Object.DestroyImmediate(o); }

        [Test] public void Advance_TrueWhilePhasesRemain_FalseAfter()
        {
            EnemyDefinition p1 = Def("P1", 100f), p2 = Def("P2", 100f), p3 = Def("P3", 100f);
            var e = Spawn(p1, p2, p3);
            try
            {
                Assert.IsTrue(e.AdvancePhase());
                Assert.IsTrue(e.AdvancePhase());
                Assert.IsFalse(e.AdvancePhase());
                Assert.IsFalse(e.AdvancePhase());
            }
            finally { Destroy(e.gameObject, p1, p2, p3); }
        }

        [Test] public void Advance_SwapsDefinitionInOrder()
        {
            EnemyDefinition p1 = Def("P1", 100f), p2 = Def("P2", 200f), p3 = Def("P3", 300f);
            var e = Spawn(p1, p2, p3);
            var phases = new System.Collections.Generic.List<int>();
            Action<BossPhaseChanged> onPhase = c => { if (c.Boss == e.gameObject) phases.Add(c.Phase); };
            EventBus.Subscribe(onPhase);
            try
            {
                Health h = e.GetComponent<Health>();
                Assert.AreSame(p1, DefOf(e));
                e.AdvancePhase();
                Assert.AreSame(p2, DefOf(e));
                Assert.AreEqual(200f, h.Max); Assert.AreEqual(200f, h.Current);
                e.AdvancePhase();
                Assert.AreSame(p3, DefOf(e));
                Assert.AreEqual(300f, h.Max);
                CollectionAssert.AreEqual(new[] { 1, 2 }, phases);
            }
            finally { EventBus.Unsubscribe(onPhase); Destroy(e.gameObject, p1, p2, p3); }
        }

        [Test] public void LethalHit_AdvancesPhase_RefillsAndBreaksFree_DiesOnlyAfterLast()
        {
            EnemyDefinition p1 = Def("P1", 100f), p2 = Def("P2", 150f);
            var e = Spawn(p1, p2);
            Health h = e.GetComponent<Health>();
            int died = 0;
            h.Died += () => died++;
            try
            {
                h.ApplyDamage(new DamageInfo(500f, e.transform.position, Vector3.forward, null));
                Assert.AreEqual(0, died, "phase 1 must not die");
                Assert.AreEqual(150f, h.Current, 1e-4f, "refilled to phase 2's max (ReviveFraction 1)");
                Assert.AreEqual("Chase", StateOf(e), "no free stagger at the swap");
                Assert.IsTrue(e.BossGuarded);

                h.ApplyDamage(new DamageInfo(500f, e.transform.position, Vector3.forward, null));
                Assert.AreEqual(1, died, "last phase dies");
                Assert.IsFalse(h.IsAlive);
            }
            finally { Destroy(e.gameObject, p1, p2); }
        }

        [Test] public void PhaseSwap_ResetsWeaknessFilter()
        {
            EnemyDefinition p1 = Def("P1", 100f, WeaknessKind.Alternating), p2 = Def("P2", 100f),
                p3 = Def("P3", 100f, WeaknessKind.Alternating);
            var e = Spawn(p1, p2, p3);
            Health h = e.GetComponent<Health>();
            var src = new GameObject("src");
            try
            {
                Assert.IsNotNull(h.DamageFilter);
                // Same-side hit primes the Alternating latch (lastHitSide) in phase 1.
                Vector3 right = e.transform.position + Vector3.right * 0.5f + Vector3.up;
                h.ApplyDamage(new DamageInfo(10f, right, Vector3.left, src));

                e.AdvancePhase(); // None: only the boss's opening limit is left

                e.AdvancePhase(); // Alternating again: filter back, latch fresh
                Assert.IsNotNull(h.DamageFilter);
                typeof(Enemy).GetField("guardUntil", Bf).SetValue(e, -1f);
                typeof(Enemy).GetField("openingLeft", Bf).SetValue(e, 25f);
                int resisted = 0;
                Action<HitResisted> onResisted = r => { if (r.Victim == e.gameObject) resisted++; };
                EventBus.Subscribe(onResisted);
                try { h.ApplyDamage(new DamageInfo(10f, right, Vector3.left, src)); }
                finally { EventBus.Unsubscribe(onResisted); }
                Assert.AreEqual(0, resisted, "a stale phase-1 latch must not make the first phase-3 hit a repeat");
                Assert.AreEqual(90f, h.Current, 1e-4f, "neutral first hit");
            }
            finally { Destroy(e.gameObject, src, p1, p2, p3); }
        }

        [Test] public void OneOpening_CostsAtMostItsShare_ThenGuardsUntilTheNextStrike()
        {
            EnemyDefinition p1 = Def("P1", 700f), p2 = Def("P2", 175f), p3 = Def("P3", 175f);
            var e = Spawn(p1, p2, p3);
            Health h = e.GetComponent<Health>();
            var src = new GameObject("src");
            void Set(string f, object v) => typeof(MeleeAttacker).GetField(f, Bf).SetValue(e, v);
            void Tick() => typeof(Enemy).GetMethod("TickBossGuard", Bf).Invoke(e, null);
            var stateType = typeof(MeleeAttacker).GetField("state", Bf).FieldType;
            try
            {
                e.ForceStagger();
                h.ApplyDamage(new DamageInfo(60f, Vector3.zero, Vector3.forward, src));
                Assert.AreEqual(640f, h.Current, 1e-3f);
                Assert.AreEqual("Stagger", StateOf(e));
                h.ApplyDamage(new DamageInfo(500f, Vector3.zero, Vector3.forward, src));
                Assert.AreEqual(600f, h.Current, 1e-3f, "1/10.5 of 1050 per opening");
                Assert.IsTrue(e.BossGuarded);
                Assert.AreEqual("Chase", StateOf(e), "breaks out of the stagger");
                h.ApplyDamage(new DamageInfo(10f, Vector3.zero, Vector3.forward, src));
                Assert.AreEqual(599f, h.Current, 1e-3f, "guarded: a tenth");

                Set("state", Enum.Parse(stateType, "Active")); Tick();
                Assert.IsTrue(e.BossGuarded, "a strike that began before the guard does not drop it");
                typeof(Enemy).GetMethod("OnBeginAttack", Bf).Invoke(e, null); Tick();
                Assert.IsFalse(e.BossGuarded, "its next strike opens it again");
                h.ApplyDamage(new DamageInfo(500f, Vector3.zero, Vector3.forward, src));
                Assert.AreEqual(499f, h.Current, 1e-3f);
                Assert.AreEqual("Active", StateOf(e), "a live strike is never cancelled");
            }
            finally { Destroy(e.gameObject, src, p1, p2, p3); }
        }

        [Test] public void AwaySpot_StaysInTheRoom_AndAwayFromThePlayer()
        {
            for (float x = -10f; x <= 10f; x += 2.5f)
                for (float z = -10f; z <= 10f; z += 2.5f)
                    for (int yaw = 0; yaw < 360; yaw += 30)
                    {
                        var player = new Vector3(x, 0f, z);
                        Vector3 p = Enemy.AwaySpot(player, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, 5f, 11f);
                        Assert.LessOrEqual(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)), 10.5f);
                        Assert.GreaterOrEqual(Vector3.Distance(p, player), 4f);
                    }
            Assert.AreEqual(5f, Enemy.AwaySpot(Vector3.zero, Vector3.forward, 5f, 11f).z, 1e-3f, "in front of the player when there is room");
        }

        [Test] public void FeintTelegraph_InRangeAndSeeded()
        {
            EnemyDefinition d = Def("Vane", 100f);
            d.telegraphTime = 0.6f; d.telegraphMaxTime = 1f;
            var a = Spawn(d);
            var b = Spawn(d);
            try
            {
                PropertyInfo tele = typeof(Enemy).GetProperty("TelegraphTime", Bf);
                a.SeedTelegraph(42u); b.SeedTelegraph(42u);
                bool varied = false;
                float first = (float)tele.GetValue(a);
                Assert.AreEqual(first, (float)tele.GetValue(b), "same seed, same draw");
                for (int i = 0; i < 50; i++)
                {
                    float t = (float)tele.GetValue(a);
                    Assert.GreaterOrEqual(t, 0.6f); Assert.LessOrEqual(t, 1f);
                    varied |= !Mathf.Approximately(t, first);
                }
                Assert.IsTrue(varied);
            }
            finally { Destroy(a.gameObject, b.gameObject, d); }
        }
    }
}
