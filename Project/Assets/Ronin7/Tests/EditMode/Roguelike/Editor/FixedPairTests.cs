using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.EditorTools;
using Ronin7.Enemies;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests
{
    /// <summary>Beta B4-4: Warden-Cadre + staff, Bone Caller + staff, Sapper + bomb, Broker + blaster.</summary>
    public class FixedPairTests
    {
        private const float Walk = 2.4f, React = 0.3f, Half = 11f;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private GameObject go;
        private EnemyDefinition clone;

        [TearDown]
        public void Clean() { Object.DestroyImmediate(go); Object.DestroyImmediate(clone); }

        private static EnemyDefinition Definition(string body) => AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Ronin7/Data/Roguelike/Enemies/" + body + ".asset");
        private static Strike One(string body, string weapon) => EnemyWeaponBuilder.PairFor(body, weapon).Single().strikes.Single();
        private static float Cycle(EnemyDefinition d, Strike s) => d.telegraphTime * s.windup + d.activeTime * s.active + Mathf.Max(d.recoverTime * s.recovery, d.attackCooldown) + d.attackCooldown * s.reload;

        [Test]
        public void Assets_MatchTheBuilder()
        {
            foreach (var (body, weapon) in EnemyWeaponBuilder.FixedPairs)
            {
                var have = Definition(body).styles.Single(s => s.weapon == EnemyWeaponBuilder.Load(weapon)).patterns;
                Assert.AreEqual(EnemyWeaponBuilder.PairFor(body, weapon).Select(JsonUtility.ToJson), have.Select(JsonUtility.ToJson), body);
            }
        }

        // Before: the numbers RangedStyleTests pins. The Sapper's second bomb is meant for someone who dodges, so one counts.
        [TestCase("RL_IronWarden", "Staff", 16.26f, 3)] [TestCase("RL_BoneCaller", "Staff", 4.71f, 2)] [TestCase("RL_Sapper", "Bomb", 3.33f, 1)]
        public void DamagePerSecond_StaysWithinTenPercent(string body, string weapon, float before, int hits)
        {
            var d = Definition(body);
            var s = One(body, weapon);
            float now = d.damage * EnemyWeaponBuilder.Load(weapon).damage * s.Power * hits / Cycle(d, s);
            TestContext.WriteLine($"DPS {body} {before} {now:0.00}");
            Assert.AreEqual(1f, now / before, 0.1f);
        }

        /// <summary>The arena scales the first phase by the gun's damage, not the second, so the volleys are compared after that.</summary>
        [Test]
        public void BrokersSecondVolley_IsNotWorthMoreThanTheFirst()
        {
            var first = EnemyWeaponBuilder.PatternsFor("Blaster")[0].strikes[0];
            var second = One("RL_Broker_P2", "Blaster");
            float before = Definition("RL_Broker").damage * EnemyWeaponBuilder.Load("Blaster").damage * first.Power * first.Shots;
            Assert.AreEqual(1f, Definition("RL_Broker_P2").damage * second.Power * second.Shots / before, 0.1f);
            Assert.AreNotEqual(first.Shots, second.Shots);
        }

        [Test]
        public void EveryVolley_CanBeWalkedOutOf([Values(0, 1, 3)] int pair, [Values(3f, 5f, 8f)] float distance, [Values(false, true)] bool walkingBefore, [Values(-1f, 1f)] float way)
        {
            var (body, weapon) = EnemyWeaponBuilder.FixedPairs[pair];
            var d = Definition(body);
            var s = One(body, weapon);
            var near = PairStyleTests.Volley(s, weapon, distance, Mathf.Max(0.6f, d.telegraphTime * s.windup * 0.85f), d.activeTime * s.active, walkingBefore ? Walk * way : 0f, Walk * way);
            for (int i = 0; i < near.Length; i++) Assert.Greater(near[i], 0.3f + s.boltRadius, $"shot {i}");
        }

        /// <summary>Anywhere in the room, standing, walking or starting out the wrong way: 0.3 s after the second ring shows there is still a walk out of both.</summary>
        [Test]
        public void TwoLobs_AlwaysLeaveAWayOut([Values(3f, 5f, 8f)] float distance)
        {
            var s = One("RL_Sapper", "Bomb");
            float gap = s.shotGap, r = s.blastRadius, free = gap + React;
            Assert.LessOrEqual(gap, Definition("RL_Sapper").activeTime * s.active, "the gap fits into Active");
            for (float x = -Half + 0.5f; x < Half; x += 1.75f)
                for (float z = -Half + 0.5f; z < Half; z += 1.75f)
                    for (int from = 0; from < 8; from++)
                    {
                        Vector3 p = Enemy.ClampToArena(new Vector3(x, 0f, z), Half), thrower = p + Dir(from, 8) * distance;
                        if (Enemy.ClampToArena(thrower, Half) != thrower) continue;
                        for (int walk = 0; walk < 9; walk++)
                            foreach (float side in new[] { -1f, 1f })
                            {
                                Vector3 v = walk == 8 ? Vector3.zero : Dir(walk, 8) * Walk;
                                Vector3 atSecond = Go(p, v, gap), second = ShotRules.DodgeSpot(atSecond, v, thrower, side, r, s.airTime, Half);
                                Vector3 there = Go(p, v, free);
                                Assert.IsTrue(Escapes(there), $"player {p} walk {v} thrower {thrower} side {side} second {second}");
                                if (walk == 8) Assert.IsTrue(Escapes(Go(p, (second - p).normalized * Walk, gap)), $"the wrong way: player {p} thrower {thrower} second {second}");

                                bool Escapes(Vector3 q)
                                {
                                    for (int way = 0; way < 17; way++)
                                    {
                                        Vector3 go = way == 16 ? Vector3.zero : Dir(way, 16) * Walk, a = Go(q, go, s.airTime - free), b = Go(a, go, gap);
                                        if (!ShotRules.InBlast(p, a, r) && !ShotRules.InBlast(second, b, r)) return true;
                                    }
                                    return false;
                                }
                            }
                    }
        }
        private static Vector3 Dir(int i, int n) => Quaternion.Euler(0f, 360f * i / n, 0f) * Vector3.forward;
        private static Vector3 Go(Vector3 p, Vector3 v, float t) => Enemy.ClampToArena(p + v * t, Half);

        [Test]
        public void DodgeSpot_LeadsAWalker_AndNeverOverlapsTheFirstRing()
        {
            Vector3 thrower = new Vector3(0f, 0f, 6f);
            Assert.AreEqual(Walk * 1.1f, ShotRules.DodgeSpot(Vector3.zero, Vector3.left * Walk, thrower, 1f, 1.3f, 1.1f, Half).magnitude, 0.01f);
            Assert.Less(ShotRules.DodgeSpot(Vector3.zero, Vector3.left * Walk, thrower, 1f, 1.3f, 1.1f, Half).x, 0f, "ahead of the walk");
            foreach (float side in new[] { -1f, 1f }) Assert.AreEqual(2.6f, Mathf.Abs(ShotRules.DodgeSpot(Vector3.zero, Vector3.zero, thrower, side, 1.3f, 1.1f, Half).x), 1e-3f);
        }

        [Test]
        public void WaitingOrbs_CountDown_AndVanishWithTheAttack()
        {
            var e = Make(new GameObject("Warden").AddComponent<Enemy>(), "RL_IronWarden", "Staff");
            Set(e, "strike", One("RL_IronWarden", "Staff"));
            var orbs = (Renderer[])Field(typeof(Enemy), "orbs").GetValue(e);
            int Seen(string state, int fired)
            {
                var f = Field(typeof(MeleeAttacker), "state");
                f.SetValue(e, System.Enum.Parse(f.FieldType, state));
                Set(e, "shotsFired", fired);
                typeof(Enemy).GetMethod("TickOrbs", Private).Invoke(e, null);
                return orbs.Count(o => o.enabled);
            }
            Assert.AreEqual(0, Seen("Windup", 0));
            Assert.AreEqual(3, Seen("Active", 0));
            Assert.AreEqual(2, Seen("Active", 1));
            Assert.AreEqual(0, Seen("Stagger", 1));
            Assert.AreEqual(2, Seen("Active", 1));
            Assert.AreEqual(0, Seen("Dead", 1));
            foreach (var o in orbs) { Assert.IsNull(o.GetComponent<Collider>()); Assert.AreEqual("BoltOrb", o.sharedMaterial.name, "no new material"); }
        }

        [Test]
        public void Raise_SendsExactlyOneBoneOrb_AndNoAttack()
        {
            var e = (BoneCaller)Make(new GameObject("Caller").AddComponent<BoneCaller>(), "RL_BoneCaller", "Staff");
            var was = Enemy.FireProjectile;
            int shots = 0; BulletShape shape = default;
            Enemy.FireProjectile = (o, m, r, sp, dmg, l, rad, c, g, sh, b) => { shots++; shape = sh; };
            try
            {
                typeof(BoneCaller).GetField("raising", Private).SetValue(e, e);
                typeof(BoneCaller).GetField("raiseAt", Private).SetValue(e, Time.time + BoneCaller.ChannelSeconds);
                var tick = typeof(BoneCaller).GetMethod("OnChaseTick", Private);
                tick.Invoke(e, null);
                Assert.AreEqual(0, shots, "the raised arms warn first");
                typeof(BoneCaller).GetField("raiseAt", Private).SetValue(e, Time.time);
                tick.Invoke(e, null); tick.Invoke(e, null);
                Assert.AreEqual(1, shots);
                Assert.AreEqual(BulletShape.Bone, shape);
                Assert.Greater((float)Field(typeof(Enemy), "nextAttackTime").GetValue(e), Time.time, "it stands for an attack");
                Assert.GreaterOrEqual(BoneCaller.ChannelSeconds - BoneCaller.OrbBeforeRaise, 0.6f);
            }
            finally { Enemy.FireProjectile = was; }
        }

        [TestCase(false, false, 5f, true, true)] [TestCase(false, false, 5f, false, false)] [TestCase(false, false, 3.5f, true, false)]
        [TestCase(true, false, 5f, false, true)] [TestCase(true, true, 5f, false, false)] [TestCase(true, false, 2f, false, false)]
        public void Broker_TakesTheGunOnlyForAFarPlayer(bool holds, bool done, float distance, bool due, bool gun) =>
            Assert.AreEqual(gun, BrokerEnemy.HoldsGun(holds, done, distance, due));

        private Enemy Make(Enemy e, string body, string weapon)
        {
            go = e.gameObject;
            clone = Object.Instantiate(Definition(body));
            e.Configure(clone, Half);
            e.Equip(EnemyWeaponBuilder.Load(weapon));
            return e;
        }
        private static FieldInfo Field(System.Type t, string name) => t.GetField(name, Private);
        private static void Set(Enemy e, string field, object value) => (Field(typeof(Enemy), field) ?? Field(typeof(MeleeAttacker), field)).SetValue(e, value);
    }
}
