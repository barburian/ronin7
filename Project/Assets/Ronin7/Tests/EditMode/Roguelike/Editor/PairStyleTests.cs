using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.EditorTools;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests
{
    /// <summary>Beta B4: each enemy + weapon pair: its own style, damage per second as before, a fair dodge, and the moves between shots.</summary>
    public class PairStyleTests
    {
        private const float Walk = 2.4f, React = 0.3f, PlayerRadius = 0.3f, SureHit = 0.2f /* well inside the body, so a graze does not count */, Dt = 1f / 90f, Half = 11f, Body = 0.4f;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string[] Bodies = EnemyWeaponBuilder.PairBodies, Weapons = EnemyWeaponBuilder.PairWeapons;
        private readonly List<GameObject> made = new List<GameObject>();

        [TearDown]
        public void Clean() { foreach (var g in made) Object.DestroyImmediate(g); made.Clear(); }

        // ---- lookup ----
        [Test]
        public void Assets_MatchTheBuilder([ValueSource(nameof(Bodies))] string body, [ValueSource(nameof(Weapons))] string weapon)
        {
            var want = EnemyWeaponBuilder.PairFor(body, weapon);
            var have = Definition(body).styles.Single(s => s.weapon == EnemyWeaponBuilder.Load(weapon)).patterns;
            Assert.AreEqual(want.Select(JsonUtility.ToJson), have.Select(JsonUtility.ToJson));
        }

        [Test]
        public void SpawnClone_UsesItsOwnStyle_AndKeepsTheJab()
        {
            var clone = Object.Instantiate(Definition("RL_ProgramGrunt")); // both spawners equip a clone
            var staff = EnemyWeaponBuilder.Load("Staff");
            Assert.AreEqual(new[] { "Orb ring", "Jab" }, clone.PatternsFor(staff).Select(p => p.name).ToArray());
            var e = Make(clone, "Staff", Vector3.zero);
            Assert.AreEqual(6, e.Strikes.Peek.Shots);
            Object.DestroyImmediate(clone);
        }

        [Test]
        public void NoOverride_KeepsTheWeaponsBaseStyle()
        {
            var plain = ScriptableObject.CreateInstance<EnemyDefinition>();
            foreach (var w in Weapons) Assert.AreSame(EnemyWeaponBuilder.Load(w).patterns, plain.PatternsFor(EnemyWeaponBuilder.Load(w)));
            var sword = EnemyWeaponBuilder.Load("Sword");
            Assert.AreSame(sword.patterns, Definition("RL_DominionTrooper").PatternsFor(sword));
        }

        // ---- spread ----
        [Test]
        public void WildSpread_HasTheSameShots_InAnotherOrder()
        {
            var sweep = Enumerable.Range(0, 7).Select(i => ShotRules.Yaw(i, 7, 24f, false)).ToArray();
            var wild = Enumerable.Range(0, 7).Select(i => ShotRules.Yaw(i, 7, 24f, true)).ToArray();
            CollectionAssert.AreEquivalent(sweep, wild);
            CollectionAssert.AreNotEqual(sweep, wild);
            foreach (var b in Bodies) foreach (var w in Weapons) { var s = One(b, w); if (s.wild) Assert.AreNotEqual(0, s.Shots % 3, "a multiple of 3 would repeat shots"); }
        }

        [Test]
        public void Ring_IsClosed_AndStartsAtTheAim() =>
            Assert.AreEqual(new[] { 0f, 60f, 120f, 180f, 240f, 300f }, Enumerable.Range(0, 6).Select(i => ShotRules.Yaw(i, 6, 360f, false)).ToArray());

        // ---- damage ----
        // Old damage per second as in RangedStyleTests. Here only the shots that reach a player who stands still at mid range count.
        [TestCase("RL_AshScavenger", "Bow", 9.76f)] [TestCase("RL_AshScavenger", "Crossbow", 7.24f)] [TestCase("RL_AshScavenger", "Blaster", 10.76f)] [TestCase("RL_AshScavenger", "Staff", 9.58f)]
        [TestCase("RL_DominionTrooper", "Bow", 6.11f)] [TestCase("RL_DominionTrooper", "Crossbow", 5.76f)] [TestCase("RL_DominionTrooper", "Blaster", 6.52f)] [TestCase("RL_DominionTrooper", "Staff", 6.02f)]
        [TestCase("RL_ProgramGrunt", "Bow", 9.52f)] [TestCase("RL_ProgramGrunt", "Crossbow", 8.63f)] [TestCase("RL_ProgramGrunt", "Blaster", 10.06f)] [TestCase("RL_ProgramGrunt", "Staff", 9.38f)]
        public void DamagePerSecond_StaysWithinTenPercent(string body, string weapon, float before)
        {
            var d = Definition(body);
            var s = One(body, weapon);
            float mid = (s.KiteMin + s.KiteMax) * 0.5f;
            int hits = Volley(s, weapon, mid, d.telegraphTime * s.windup, d.activeTime * s.active, 0f, 0f).Count(n => n <= SureHit + s.boltRadius);
            float cycle = d.telegraphTime * s.windup + d.activeTime * s.active + Mathf.Max(d.recoverTime * s.recovery, d.attackCooldown) + d.attackCooldown * s.reload;
            float now = d.damage * EnemyWeaponBuilder.Load(weapon).damage * s.Power * hits / cycle;
            TestContext.WriteLine($"DPS {body} {weapon} {before} {now:0.00} {now / before - 1f:P0}, {hits} of {s.Shots} hit at {mid} m, cycle {cycle:0.00} s");
            Assert.AreEqual(1f, now / before, 0.1f);
        }

        /// <summary>B4-6: one shot costs at most half as much again as the heaviest melee blow of the first sectors (Slag Hauler, 16).</summary>
        [Test]
        public void NoSingleShot_HitsHarderThan24([ValueSource(nameof(Bodies))] string body, [ValueSource(nameof(Weapons))] string weapon) =>
            Assert.LessOrEqual(Definition(body).damage * EnemyWeaponBuilder.Load(weapon).damage * One(body, weapon).Power, 24.01f);

        // ---- dodging ----
        /// <summary>One walk (0.3 s after the warning, or for a lead: turning round 0.3 s after the lock) gets clear of the whole volley.</summary>
        [Test]
        public void EveryVolley_CanBeWalkedOutOf([ValueSource(nameof(Bodies))] string body, [ValueSource(nameof(Weapons))] string weapon, [Values(3f, 5f, 8f)] float distance, [Values(false, true)] bool walkingBefore)
        {
            var d = Definition(body);
            var s = One(body, weapon);
            float before = walkingBefore ? Walk : 0f, after = s.aimAhead && walkingBefore ? -Walk : Walk;
            var near = Volley(s, weapon, distance, Mathf.Max(0.6f, d.telegraphTime * s.windup * 0.85f), d.activeTime * s.active, before, after); // Hard mode; Heat has a 0.6 s floor
            for (int i = 0; i < near.Length; i++) Assert.Greater(near[i], PlayerRadius + s.boltRadius, $"shot {i}");
        }

        /// <summary>Closest approach of each shot to a player walking sideways at <paramref name="before"/>, then <paramref name="after"/>.</summary>
        internal static float[] Volley(Strike s, string weapon, float distance, float windup, float active, float before, float after)
        {
            float warned = s.lockAim ? windup : 0f;
            float X(float at) => before * Mathf.Min(at, warned + React) + after * Mathf.Max(0f, at - warned - React);
            Vector3 Chest(float at) => new Vector3(X(at), 1.3f, 0f);
            var near = new float[s.Shots];
            for (int i = 0; i < near.Length; i++)
            {
                float leaves = ShotRules.FireAt(i, s.Shots, s.shotGap, active), fire = windup + leaves;
                Vector3 orb = ShotRules.OrbSpot(i, s.Shots, leaves), muzzle = s.risen ? new Vector3(-orb.x, orb.y, distance - orb.z) : new Vector3(0f, 1.4f, distance);
                Vector3 aim = !s.lockAim ? Chest(fire) : s.aimAhead ? Enemy.LockLead(muzzle, Chest(windup), Vector3.right * before, s.boltSpeed, active) : Chest(windup);
                Vector3 dir = Quaternion.AngleAxis(ShotRules.Yaw(i, s.Shots, s.spread, s.wild), Vector3.up) * Enemy.BallisticDirection(muzzle, aim, s.boltSpeed, s.boltGravity);
                var look = BulletModels.LookFor(EnemyWeaponBuilder.Load(weapon).bullet);
                float left = look.TurnMax;
                Vector3 b = muzzle, v = dir * s.boltSpeed;
                near[i] = float.MaxValue;
                for (float t = fire; t < fire + 4f; t += Dt)
                {
                    v += Vector3.down * (s.boltGravity * Dt);
                    if (look.TurnRate > 0f) v = Projectile.Curve(v.normalized, Chest(t) - b, look.TurnRate * Dt, ref left) * s.boltSpeed;
                    b += v * Dt;
                    near[i] = Mathf.Min(near[i], new Vector2(b.x - X(t + Dt), b.z).magnitude);
                }
            }
            return near;
        }

        /// <summary>The old trap: the line showed the chest while the bolt flew ahead of it.</summary>
        [Test]
        public void LockedLead_MeetsTheWalker_AndTheBoltFollowsTheLine()
        {
            Vector3 muzzle = new Vector3(0f, 1.4f, 7f), chest = new Vector3(0f, 1.3f, 0f);
            const float wait = 0.8f;
            Vector3 aim = Enemy.LockLead(muzzle, chest, Vector3.right * Walk, 16f, wait);
            Assert.AreEqual(Walk * (wait + Vector3.Distance(muzzle, aim) / 16f), aim.x, 0.02f, "a steady walker is met");

            var e = Make(Object.Instantiate(Definition("RL_ProgramGrunt")), "Crossbow", new Vector3(0f, 0f, 7f));
            Set(e, "aimLocked", true); Set(e, "lockedAim", aim); Set(e, "headVelocity", Vector3.right * Walk);
            Vector3 dir = e.AimDirection(One("RL_ProgramGrunt", "Crossbow"), muzzle, aim);
            Assert.Less(Vector3.Angle(dir, aim - muzzle), 0.01f, "no second lead at release");
        }

        // ---- moves ----
        [Test]
        public void Moves_StayInTheRoom_AndOutOfCover([Values(ShotMove.NewSpot, ShotMove.Retreat, ShotMove.BackOff, ShotMove.Cover, ShotMove.Sidestep)] ShotMove move, [Values(false, true)] bool cover)
        {
            var hidden = Cover.Active.ToArray();
            Cover.Active.Clear();
            try
            {
                if (cover) { Piece(new Vector3(3f, 0f, 3f)); Piece(new Vector3(-4f, 0f, 1f)); Piece(new Vector3(9f, 0f, 9f)); }
                Vector3 player = new Vector3(2f, 0f, -3f);
                for (float x = -10.5f; x <= 10.5f; x += 1.5f)
                    for (float z = -10.5f; z <= 10.5f; z += 1.5f)
                        foreach (float side in new[] { -1f, 1f })
                        {
                            Vector3 self = Cover.PushOut(new Vector3(x, 0f, z), Body);
                            var m = move;
                            Vector3 g = ShotMoves.Goal(ref m, self, player, side, 5f, 7f, Half, Body);
                            Assert.AreEqual(Enemy.ClampToArena(g, Half), g, $"{self} {m}");
                            Assert.Less(Vector3.Distance(Cover.PushOut(g, Body), g), 0.35f, $"{self} {m}"); // wedged between wall and piece: the push-out in LateUpdate has the last word
                            if (m == ShotMove.Cover) Assert.IsTrue(Cover.Between(g, player), $"{self} hides in the open");
                            if (!cover) Assert.AreNotEqual(ShotMove.Cover, m, "no piece: it backs off instead");
                        }
            }
            finally { Cover.Active.Clear(); Cover.Active.AddRange(hidden); }
        }

        [Test]
        public void Moves_DoWhatTheirNameSays()
        {
            var hidden = Cover.Active.ToArray();
            Cover.Active.Clear();
            try
            {
                Vector3 player = Vector3.zero, self = new Vector3(0f, 0f, 6f);
                Vector3 Go(ShotMove m, float side) => ShotMoves.Goal(ref m, self, player, side, 5f, 7f, Half, Body);
                Assert.AreEqual(6f, Go(ShotMove.NewSpot, 1f).magnitude, 1e-3f, "same distance");
                Assert.Greater(Vector3.Distance(Go(ShotMove.NewSpot, 1f), self), 2f, "somewhere else");
                Assert.AreEqual(6f + ShotMoves.RetreatStep, Go(ShotMove.Retreat, 1f).z, 1e-3f);
                Assert.AreEqual(6f + ShotMoves.BackStep, Go(ShotMove.BackOff, 1f).z, 1e-3f);
                Assert.AreEqual(ShotMoves.SideStep, Go(ShotMove.Sidestep, 1f).x, 1e-3f);
                self = new Vector3(10.5f, 0f, 0f);
                Vector3 g = Go(ShotMove.Retreat, 1f);
                Assert.Greater(Vector3.Distance(g, self), 1f, "back to the wall: it slips away along it");
            }
            finally { Cover.Active.Clear(); Cover.Active.AddRange(hidden); }
        }

        // ---- turns ----
        [Test]
        public void TurnTakers_WaitOnlyWhileThePartnerAttacks()
        {
            var a = Make(Object.Instantiate(Definition("RL_DominionTrooper")), "Crossbow", Vector3.zero);
            var b = Make(Object.Instantiate(Definition("RL_DominionTrooper")), "Crossbow", Vector3.right * 3f);
            var added = new[] { a.GetComponent<Health>(), b.GetComponent<Health>() }.Where(h => !Health.Active.Contains(h)).ToArray();
            foreach (var h in added) ((IList<Health>)Health.Active).Add(h);
            Set(a, "health", a.GetComponent<Health>()); Set(b, "health", b.GetComponent<Health>());
            try
            {
                Set(b, "strike", One("RL_DominionTrooper", "Crossbow"));
                foreach (var (state, waits) in new[] { ("Idle", false), ("Chase", false), ("Windup", true), ("Active", true), ("Recover", false), ("Stagger", false), ("Dead", false) })
                {
                    var f = typeof(MeleeAttacker).GetField("state", Private);
                    f.SetValue(b, System.Enum.Parse(f.FieldType, state));
                    Assert.AreEqual(waits, a.PartnerShooting(), state);
                    Assert.IsFalse(b.PartnerShooting(), "never waits for itself");
                }
            }
            finally { foreach (var h in added) ((IList<Health>)Health.Active).Remove(h); }
        }

        [Test]
        public void TwoTroopers_FitIntoOneCycle()
        {
            var d = Definition("RL_DominionTrooper");
            var s = One("RL_DominionTrooper", "Crossbow");
            float busy = d.telegraphTime * s.windup + d.activeTime * s.active, rest = d.attackCooldown * (1f + s.reload);
            Assert.GreaterOrEqual(rest, busy, "the partner's shot fits into the reload, so taking turns costs no damage");
        }

        // ---- helpers ----
        private static EnemyDefinition Definition(string body) => AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Ronin7/Data/Roguelike/Enemies/" + body + ".asset");
        private static Strike One(string body, string weapon) => EnemyWeaponBuilder.PairFor(body, weapon).Single().strikes.Single();
        private void Piece(Vector3 at)
        {
            var c = new GameObject("Piece").AddComponent<Cover>();
            made.Add(c.gameObject);
            c.transform.position = at;
            if (!Cover.Active.Contains(c)) Cover.Active.Add(c);
        }
        private static void Set(Enemy e, string field, object value) =>
            (typeof(Enemy).GetField(field, Private) ?? typeof(MeleeAttacker).GetField(field, Private)).SetValue(e, value);
        private Enemy Make(EnemyDefinition d, string weapon, Vector3 at)
        {
            var go = new GameObject("Shooter");
            made.Add(go);
            go.SetActive(false);
            go.transform.position = at;
            var e = go.AddComponent<Enemy>();
            e.Configure(d, Half);
            e.Equip(EnemyWeaponBuilder.Load(weapon));
            return e;
        }
    }
}
