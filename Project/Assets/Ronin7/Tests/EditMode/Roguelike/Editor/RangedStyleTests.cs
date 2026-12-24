using System.Linq;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Enemies;
using Ronin7.EditorTools;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests
{
    /// <summary>Beta B3: the aim, spread and timing rules of ranged strikes, their fairness, and damage per second as before.</summary>
    public class RangedStyleTests
    {
        private const float Walk = 2.4f, React = 0.3f, PlayerRadius = 0.3f, Dt = 1f / 90f;

        [Test]
        public void Spread_IsEvenAndCentred()
        {
            Assert.AreEqual(0f, ShotRules.Yaw(0, 1, 30f), "a single shot is never turned");
            Assert.AreEqual(new[] { -15f, 0f, 15f }, Enumerable.Range(0, 3).Select(i => ShotRules.Yaw(i, 3, 30f)).ToArray());
            Assert.AreEqual(new[] { -5f, 5f }, Enumerable.Range(0, 2).Select(i => ShotRules.Yaw(i, 2, 10f)).ToArray());
        }

        [Test]
        public void Burst_EndsWithActive_AndNeverStartsBeforeIt()
        {
            Assert.AreEqual(0.8f, ShotRules.FireAt(2, 3, 0.2f, 0.8f), 1e-4f);
            Assert.AreEqual(0.4f, ShotRules.FireAt(0, 3, 0.2f, 0.8f), 1e-4f);
            Assert.AreEqual(0f, ShotRules.FireAt(0, 3, 0.2f, 0.3f), 1e-4f, "a short Active squeezes the burst");
            Assert.AreEqual(0.8f, ShotRules.FireAt(0, 3, 0f, 0.8f), 1e-4f, "no gap = a fan, all at the end");
        }

        [Test]
        public void Lead_FollowsTheWalk_ButNotADash()
        {
            Assert.AreEqual(new Vector3(4.8f, 1f, 0f), ShotRules.Lead(new Vector3(0f, 1f, 0f), new Vector3(Walk, 5f, 0f), 2f), "flat");
            Assert.AreEqual(ShotRules.MaxLeadSpeed, ShotRules.Lead(Vector3.zero, Vector3.right * 20f, 1f).x, 1e-4f);
        }

        [Test]
        public void Blast_IsExactlyTheRing()
        {
            Assert.IsTrue(ShotRules.InBlast(Vector3.zero, new Vector3(1.29f, 1.6f, 0f), 1.3f));
            Assert.IsFalse(ShotRules.InBlast(Vector3.zero, new Vector3(1.31f, 0f, 0f), 1.3f));
        }

        [Test]
        public void FlightTime_MatchesTheLob()
        {
            Vector3 from = new Vector3(0f, 1.5f, 0f), to = new Vector3(6f, 0f, 0f), dir = Enemy.BallisticDirection(from, to, 7f, 5f);
            float t = ShotRules.FlightTime(dir, 7f, 5f, 1.5f);
            Assert.AreEqual(6f, dir.x * 7f * t, 0.01f);
        }

        [Test]
        public void DefaultStrike_KeepsTodaysBehaviour()
        {
            var s = new Strike { boltSpeed = 4f };
            Assert.AreEqual((1, 1f, Enemy.KiteMin, Enemy.KiteMax), (s.Shots, s.Power, s.KiteMin, s.KiteMax));
            Assert.IsFalse(s.lockAim || s.aimAhead || s.strafe > 0f || s.reload > 0f || s.blastRadius > 0f);
        }

        [Test]
        public void EveryRangedWeapon_WarnsWithItsOwnPose()
        {
            var poses = new[] { "Bow", "Crossbow", "Blaster", "Staff", "Bomb" }.Select(w => Load(w).patterns[0].strikes[0].direction).ToArray();
            CollectionAssert.AllItemsAreUnique(poses);
        }

        [Test]
        public void Assets_MatchTheBuilder([Values("Bow", "Crossbow", "Blaster", "Staff", "Bomb")] string weapon)
        {
            var want = EnemyWeaponBuilder.PatternsFor(weapon);
            var have = Load(weapon).patterns;
            Assert.AreEqual(want.Length, have.Count);
            for (int i = 0; i < want.Length; i++) Assert.AreEqual(JsonUtility.ToJson(want[i]), JsonUtility.ToJson(have[i]), want[i].name);
        }

        [Test]
        public void Caster_NeverRollsItsJab()
        {
            var go = new GameObject("Caster");
            go.SetActive(false);
            try
            {
                var e = go.AddComponent<Enemy>();
                e.Configure(ScriptableObject.CreateInstance<EnemyDefinition>());
                e.Equip(Load("Staff"));
                for (int i = 0; i < 6; i++) Assert.IsTrue(e.Strikes.Consume().Ranged, "out of reach it only casts, so it never walks in (K3)");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // Old damage per second per body: damage x shots / full cycle of the patterns before Beta B3 (each pattern once: two never repeat).
        [TestCase("Bow", "RL_AshScavenger", 9.76f)] [TestCase("Bow", "RL_DominionTrooper", 6.11f)] [TestCase("Bow", "RL_ProgramGrunt", 9.52f)]
        [TestCase("Crossbow", "RL_AshScavenger", 7.24f)] [TestCase("Crossbow", "RL_DominionTrooper", 5.76f)] [TestCase("Crossbow", "RL_ProgramGrunt", 8.63f)]
        [TestCase("Blaster", "RL_AshScavenger", 10.76f)] [TestCase("Blaster", "RL_DominionTrooper", 6.52f)] [TestCase("Blaster", "RL_ProgramGrunt", 10.06f)] [TestCase("Blaster", "RL_Broker", 6.2f)]
        [TestCase("Staff", "RL_AshScavenger", 9.58f)] [TestCase("Staff", "RL_DominionTrooper", 6.02f)] [TestCase("Staff", "RL_ProgramGrunt", 9.38f)] [TestCase("Staff", "RL_IronWarden", 16.26f)] [TestCase("Staff", "RL_BoneCaller", 4.71f)]
        [TestCase("Bomb", "RL_Sapper", 3.33f)]
        public void DamagePerSecond_StaysWithinTenPercent(string weapon, string body, float before)
        {
            var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets(body + " t:EnemyDefinition").First(g => AssetDatabase.GUIDToAssetPath(g).EndsWith("/" + body + ".asset"))));
            float tele = d.telegraphMaxTime > d.telegraphTime ? (d.telegraphTime + d.telegraphMaxTime) * 0.5f : d.telegraphTime, damage = 0f, seconds = 0f;
            var w = Load(weapon);
            foreach (var p in w.patterns.Where(p => !p.inReachOnly))
                foreach (var s in p.strikes)
                {
                    damage += d.damage * w.damage * s.Power * s.Shots * (body == "RL_Broker" ? BrokerEnemy.BoltDamage : 1f);
                    seconds += tele * s.windup + d.activeTime * s.active + Mathf.Max(d.recoverTime * s.recovery, d.attackCooldown) + d.attackCooldown * s.reload;
                }
            float now = damage / seconds;
            TestContext.WriteLine($"DPS {weapon} {body} {before} {now:0.00} {now / before - 1f:P0}");
            Assert.AreEqual(1f, now / before, 0.1f, $"{weapon} on {body}: {now:0.00} against {before}");
        }

        /// <summary>A walker who reacts 0.3 s after the warning gets out of the way of every shot, also one aimed ahead of the walk.
        /// Warnings: the windup, the lock of a locked aim, the ring of a bomb.</summary>
        [Test]
        public void EveryShot_CanBeWalkedOutOf([Values("Bow", "Crossbow", "Blaster", "Staff", "Bomb")] string weapon, [Values(3f, 5f, 8f)] float distance, [Values(false, true)] bool walkingBefore)
        {
            const float shortestTelegraph = 0.6f * 0.85f, shortestActive = 0.35f; // the quickest body on Hard
            foreach (var p in Load(weapon).patterns.Where(p => !p.inReachOnly))
                foreach (var s in p.strikes)
                    for (int i = 0; i < s.Shots; i++)
                    {
                        float windup = shortestTelegraph * s.windup, active = shortestActive * s.active, fire = windup + ShotRules.FireAt(i, s.Shots, s.shotGap, active);
                        float lockAt = s.lockAim ? windup : fire, warned = s.blastRadius > 0f ? fire : s.lockAim ? lockAt : 0f;
                        float x = 0f, t = 0f;
                        // Walking before the warning = goes on walking; standing = starts to. For a lead the answer is to turn round.
                        float Speed(float at) => at < warned + React ? (walkingBefore ? Walk : 0f) : s.aimAhead && walkingBefore ? -Walk : Walk;
                        while (t < lockAt) { x += Speed(t) * Dt; t += Dt; }
                        Vector3 muzzle = new Vector3(0f, 1.4f, distance), aim = new Vector3(x, s.blastRadius > 0f ? 0f : 1.3f, 0f);
                        Vector3 dir = Enemy.BallisticDirection(muzzle, aim, s.boltSpeed, s.boltGravity);
                        if (s.blastRadius > 0f)
                        {
                            float fly = 0f;
                            for (int k = 0; k < 3; k++)
                            {
                                fly = ShotRules.FlightTime(dir, s.boltSpeed, s.boltGravity, 1.4f) + Projectile.FuseSeconds;
                                dir = Enemy.BallisticDirection(muzzle, ShotRules.Lead(aim, Vector3.right * Speed(t), fly), s.boltSpeed, s.boltGravity);
                            }
                            Vector3 centre = muzzle + Vector3.ProjectOnPlane(dir, Vector3.up) * (s.boltSpeed * (fly - Projectile.FuseSeconds));
                            for (float end = t + fly; t < end; t += Dt) x += Speed(t) * Dt;
                            Assert.IsFalse(ShotRules.InBlast(centre, new Vector3(x, 0f, 0f), s.blastRadius), $"{weapon} from {distance} m: at {x:0.00}, ring round {centre.x:0.00}");
                            continue;
                        }
                        while (t < fire) { x += Speed(t) * Dt; t += Dt; }
                        dir = Quaternion.AngleAxis(ShotRules.Yaw(i, s.Shots, s.spread), Vector3.up) * dir;
                        var look = BulletModels.LookFor(s.charged ? BulletShape.Charged : Load(weapon).bullet);
                        float left = look.TurnMax, near = float.MaxValue;
                        Vector3 b = muzzle, v = dir * s.boltSpeed;
                        while (b.z > -1f && t < 10f)
                        {
                            v += Vector3.down * (s.boltGravity * Dt);
                            var chest = new Vector3(x, 1.3f, 0f);
                            if (look.TurnRate > 0f) v = Projectile.Curve(v.normalized, chest - b, look.TurnRate * Dt, ref left) * s.boltSpeed;
                            b += v * Dt; x += Speed(t) * Dt; t += Dt;
                            near = Mathf.Min(near, new Vector2(b.x - x, b.z).magnitude);
                        }
                        Assert.Greater(near, PlayerRadius + s.boltRadius, $"{weapon} {p.name} shot {i} from {distance} m");
                    }
        }

        private static EnemyWeaponDefinition Load(string weapon)
        {
            var w = EnemyWeaponBuilder.Load(weapon);
            Assert.IsNotNull(w, weapon);
            return w;
        }
    }
}
