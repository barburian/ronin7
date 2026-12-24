using System.Collections.Generic;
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
    /// <summary>Beta B4-5: at most <see cref="ShotRules.MaxShooters"/> shooters attack at once. Outside a run the first sector's two apply.</summary>
    public class ShooterLimitTests
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<Object> made = new();
        private List<Health> hiddenBodies;
        private List<Cover> hiddenCover;
        private Health player;

        [SetUp]
        public void SetUp()
        {
            RunState.Reset();
            hiddenBodies = Health.Active.ToList();
            hiddenCover = Cover.Active.ToList();
            ((IList<Health>)Health.Active).Clear();
            Cover.Active.Clear();
            var go = new GameObject("Player");
            made.Add(go);
            player = go.AddComponent<Health>();
            ((IList<Health>)Health.Active).Clear();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in made) Object.DestroyImmediate(o);
            made.Clear();
            var active = (IList<Health>)Health.Active;
            active.Clear();
            foreach (var h in hiddenBodies) active.Add(h);
            Cover.Active.Clear();
            Cover.Active.AddRange(hiddenCover);
        }

        [TestCase(0, 2)]
        [TestCase(1, 3)]
        [TestCase(2, 3)]
        public void TheLimit_GrowsAfterTheFirstSector(int sector, int limit) => Assert.AreEqual(limit, ShotRules.MaxShooters(sector));

        [TestCase("Windup", false)]
        [TestCase("Active", false)]
        [TestCase("Recover", true)]
        [TestCase("Chase", true)]
        [TestCase("Stagger", true)]
        [TestCase("Idle", true)]
        [TestCase("Dead", true)]
        public void ASlot_IsHeldFromTheWarningToTheLastShot(string state, bool free)
        {
            var a = Shooter("Bow", "Windup");
            var b = Shooter("Blaster", state);
            var c = Shooter("Bow", "Chase");
            Assert.AreEqual(free, Asks(c));
            Set(b, "state", State("Active"));
            Assert.IsFalse(Asks(c), "full again");
            ((IList<Health>)Health.Active).Remove(a.GetComponent<Health>());
            Assert.IsTrue(Asks(c), "a body that left the room frees its slot");
        }

        [Test]
        public void LosingSight_FreesTheSlot_ButNotForSomeoneWhoSeesNothingEither()
        {
            var a = Shooter("Bow", "Windup", new Vector3(6f, 0f, 0f));
            Shooter("Bow", "Windup", new Vector3(0f, 0f, 6f));
            var c = Shooter("Bow", "Chase", new Vector3(0f, 0f, -6f));
            Assert.IsFalse(Asks(c));
            Piece(new Vector3(3f, 0f, 0f));
            Assert.IsTrue(Asks(c), "a's line is gone");
            c.transform.position = new Vector3(6f, 0f, 0.1f);
            Assert.IsFalse(Asks(c), "blind itself: it waits for a really free slot");
            Set(a, "strike", Bomb());
            c.transform.position = new Vector3(0f, 0f, -6f);
            Assert.IsFalse(Asks(c), "a lob goes over cover, so it still counts");
        }

        [Test]
        public void ACombo_KeepsItsSlotBetweenTwoShots()
        {
            Shooter("Bow", "Windup");
            var b = Shooter("Blaster", "Recover");
            var c = Shooter("Bow", "Chase");
            var shot = Shot("Blaster");
            var combo = new StrikeSequencer(new List<AttackPattern> { new AttackPattern { weight = 1, strikes = new List<Strike> { shot, shot } } }, new System.Random(1));
            combo.Consume();
            typeof(MeleeAttacker).GetFields(Private).First(f => f.FieldType == typeof(StrikeSequencer) && f.Name != "closeStrikes").SetValue(b, combo);
            Set(b, "chainDeadline", float.PositiveInfinity);
            Assert.IsFalse(Asks(c));
            combo.BreakCombo();
            Assert.IsTrue(Asks(c), "cancelled");
        }

        [Test]
        public void TheLongestWait_GoesFirst_UnlessItCannotShootNow()
        {
            Shooter("Bow", "Windup");
            var old = Waiting("Bow", 1f);
            var young = Waiting("Blaster", 2f);
            Assert.IsFalse(Asks(young));
            Assert.IsTrue(Asks(old));
            Wait(old, 1f, seen: Time.frameCount - 5);
            Assert.IsTrue(Asks(young), "the older one is behind cover or out of range: it holds nobody up");
        }

        [Test]
        public void FourCrossbows_TakeTurns_OldestFirst_AndLeaveTheOtherSlot()
        {
            var t = new[] { 4f, 1f, 3f, 2f }.Select(s => Waiting("Crossbow", s, turns: true)).ToArray();
            var bow = Waiting("Bow", 5f);
            CollectionAssert.AreEqual(new[] { false, true, false, false }, t.Select(Asks));
            Set(t[1], "state", State("Windup"));
            Assert.IsFalse(Asks(t[3]), "one crossbow at a time");
            Assert.IsTrue(Asks(bow), "crossbows that wait for their turn do not queue for the second slot");
            Set(t[1], "state", State("Recover"));
            Wait(t[3], 2f); Wait(t[0], 4f); Wait(t[2], 3f);
            Assert.IsFalse(Asks(t[0]));
            Assert.IsFalse(Asks(t[2]));
            Assert.IsTrue(Asks(t[3]), "the longest wait has the next turn");
        }

        [Test]
        public void ABoss_NeverWaits_ButHisVolleyTakesASlot()
        {
            Shooter("Bow", "Windup");
            var add = Shooter("Bow", "Windup");
            var boss = Shooter("Blaster", "Chase");
            boss.Definition.isBoss = true;
            Assert.IsTrue(Asks(boss));
            Set(add, "state", State("Chase"));
            Set(boss, "state", State("Windup"));
            Assert.IsFalse(Asks(add));
        }

        [Test]
        public void MeleeStrikes_TakeNoSlot()
        {
            Shooter("Bow", "Windup");
            Set(Shooter("Staff", "Windup"), "strike", Strike.Chop);
            Assert.IsTrue(Asks(Shooter("Bow", "Chase")));
        }

        [Test]
        public void Drones_CountLikeAnyShooter()
        {
            Shooter("Bow", "Windup");
            var drone = Body<RangedEnemy>("Active", Vector3.forward * 6f);
            Set(drone, "strike", drone.NextStrike());
            Assert.IsFalse(Asks(Shooter("Bow", "Chase")));
        }

        [Test]
        public void TheRaiseOrb_HoldsASlotUntilItLeft()
        {
            Shooter("Bow", "Windup");
            var caller = Body<BoneCaller>("Chase", Vector3.forward * 6f);
            var bow = Shooter("Bow", "Chase");
            Assert.IsTrue(Asks(bow));
            typeof(BoneCaller).GetField("raising", Private).SetValue(caller, bow);
            Assert.IsFalse(Asks(bow));
            typeof(BoneCaller).GetField("orbSent", Private).SetValue(caller, true);
            Assert.IsTrue(Asks(bow));
        }

        [TestCase(0.5f, true)]
        [TestCase(1.3f, true)]
        [TestCase(1.6f, false)] // a body lies for 3 s, a raise takes 1.5
        [TestCase(2.9f, false)]
        public void ARaise_OnlyStartsOnABodyThatStaysUntilItEnds(float deadFor, bool raises)
        {
            var caller = Body<BoneCaller>("Chase", Vector3.forward * 6f);
            var body = Shooter("Bow", "Dead");
            body.gameObject.SetActive(true);
            body.GetComponent<Health>().SetCurrent(0f);
            Set(body, "diedAt", Time.unscaledTime - deadFor);
            Assert.AreEqual(raises ? body : null, typeof(BoneCaller).GetMethod("PickBody", Private).Invoke(caller, null));
        }

        [Test]
        public void AWaitingShooter_Walks_ButOnlyInARoomOverTheLimit()
        {
            Shooter("Crossbow", "Windup");
            var partner = Shooter("Crossbow", "Chase");
            Tick(partner);
            Assert.AreEqual(ShotMove.None, Get(partner, "move"), "two crossbows: as before");
            Shooter("Bow", "Windup");
            Tick(partner);
            Assert.AreEqual("Chase", Get(partner, "state").ToString());
            Assert.AreEqual(ShotMove.NewSpot, Get(partner, "move"));
            Assert.Greater(Vector3.Distance((Vector3)Get(partner, "moveGoal"), partner.transform.position), 2f);
        }

        [TestCase(10f, 1f, -1f)]
        [TestCase(-10f, -1f, 1f)]
        [TestCase(70f, 1f, 1f)]
        [TestCase(-70f, -1f, -1f)]
        public void Waiting_WalksToAndFro_AndComesBackFromTheFlank(float offView, float last, float side) => Assert.AreEqual(side, Enemy.RoamSide(offView, last));

        // ---- helpers ----
        private static bool Asks(Enemy e) { var keep = (Get(e, "waitingSince"), Get(e, "waitSeen")); bool ok = e.TakeSlot((Strike)Get(e, "strike")); Set(e, "waitingSince", keep.Item1); Set(e, "waitSeen", keep.Item2); return ok; }
        private static void Tick(Enemy e) => typeof(Enemy).GetMethod("OnChaseTick", Private).Invoke(e, null);
        private static Strike Shot(string weapon) => EnemyWeaponBuilder.PairFor("RL_DominionTrooper", weapon).Single().strikes.Single();
        private static Strike Bomb() => EnemyWeaponBuilder.Load("Bomb").patterns[0].strikes[0];
        private static object State(string name) => System.Enum.Parse(Field("state").FieldType, name);
        private static FieldInfo Field(string name) => typeof(Enemy).GetField(name, Private) ?? typeof(MeleeAttacker).GetField(name, Private);
        private static object Get(Enemy e, string name) => Field(name).GetValue(e);
        private static void Set(Enemy e, string name, object value) => Field(name).SetValue(e, value);

        private static void Wait(Enemy e, float since, int? seen = null, bool? turns = null)
        {
            Set(e, "waitingSince", since);
            Set(e, "waitSeen", seen ?? Time.frameCount);
            if (turns != null) Set(e, "waitsTurn", turns.Value);
        }

        private Enemy Waiting(string weapon, float since, bool turns = false)
        {
            var e = Shooter(weapon, "Chase");
            Wait(e, since, turns: turns);
            return e;
        }

        private Enemy Shooter(string weapon, string state, Vector3? at = null)
        {
            var e = Body<Enemy>(state, at ?? Vector3.forward * 6f);
            e.Equip(EnemyWeaponBuilder.Load(weapon));
            Set(e, "strike", Shot(weapon));
            return e;
        }

        private T Body<T>(string state, Vector3 at) where T : Enemy
        {
            var go = new GameObject("Shooter");
            made.Add(go);
            go.SetActive(false);
            go.transform.position = at;
            var e = go.AddComponent<T>();
            var d = Object.Instantiate(AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Ronin7/Data/Roguelike/Enemies/RL_DominionTrooper.asset"));
            made.Add(d);
            e.Configure(d, 11f);
            var h = go.GetComponent<Health>();
            Set(e, "health", h);
            Set(e, "target", player);
            Set(e, "state", State(state));
            ((IList<Health>)Health.Active).Add(h);
            return e;
        }

        private void Piece(Vector3 at)
        {
            var c = new GameObject("Piece").AddComponent<Cover>();
            made.Add(c.gameObject);
            c.transform.position = at;
            if (!Cover.Active.Contains(c)) Cover.Active.Add(c);
        }
    }
}
