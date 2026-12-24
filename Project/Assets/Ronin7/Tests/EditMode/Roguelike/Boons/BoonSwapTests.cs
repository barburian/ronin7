using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.Player;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Boons
{
    /// <summary>0.18.3: the nine reworked boons, each with and without the boon.</summary>
    public class BoonSwapTests
    {
        private const BindingFlags Bf = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        private readonly List<Object> created = new();
        private Health[] activeBefore;
        private GameObject rig;
        private PlayerCombatModifiers mods;
        private RunBoonProcs procs;
        private ComboMomentumController combo;

        [SetUp]
        public void SetUp()
        {
            RunState.Reset();
            EventBus.Clear();
            activeBefore = Health.Active.ToArray();
            Health.Active.Clear();
            rig = New("rig");
            rig.SetActive(false);
            rig.AddComponent<Health>().Configure(100f);
            mods = rig.AddComponent<PlayerCombatModifiers>();
            procs = rig.AddComponent<RunBoonProcs>();
            combo = rig.AddComponent<ComboMomentumController>();
            foreach (var c in new Component[] { procs, combo }) { Invoke(c, "Awake"); Invoke(c, "OnEnable"); }
        }

        [TearDown]
        public void TearDown()
        {
            Invoke(procs, "OnDisable");
            Invoke(combo, "OnDisable");
            SkillCooldown.Credit = 0f;
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            Health.Active.Clear();
            Health.Active.AddRange(activeBefore);
            EventBus.Clear();
            RunState.Reset();
        }

        private GameObject New(string name) { var go = new GameObject(name); created.Add(go); return go; }
        private static void Invoke(object o, string method) => o.GetType().GetMethod(method, Bf).Invoke(o, null);
        private static void Set(System.Type type, object o, string field, object value) => type.GetField(field, Bf).SetValue(o, value);

        /// <summary>An enemy whose Awake ran, with a blade from its chest to 1 m ahead.</summary>
        private Enemy Foe(Vector3 at, bool boss = false)
        {
            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            def.isBoss = boss;
            created.Add(def);
            var go = New("foe");
            go.SetActive(false);
            go.transform.position = at;
            var weapon = new GameObject("weapon").transform;
            weapon.SetParent(go.transform, false);
            weapon.localPosition = Vector3.up;
            var tip = new GameObject("tip").transform;
            tip.SetParent(weapon, false);
            tip.localPosition = Vector3.forward;
            var enemy = go.AddComponent<Enemy>();
            Set(typeof(MeleeAttacker), enemy, "weapon", weapon);
            Set(typeof(Enemy), enemy, "bladeTip", tip);
            enemy.Configure(def);
            go.SetActive(true);
            var h = go.GetComponent<Health>();
            Invoke(h, "Awake");
            typeof(Enemy).GetMethod("Awake", Bf).Invoke(enemy, null);
            h.Configure(100f); // after Awake, which sets the definition's health
            if (!Health.Active.Contains(h)) Health.Active.Add(h);
            return enemy;
        }

        private static void Parry(Enemy by) => EventBus.Publish(new SwordDeflected(by.transform.position, by.gameObject));
        private static void Perfect(Enemy by) { EventBus.Publish(new PerfectParry(by.transform.position, by.gameObject, 1f)); Parry(by); }
        private void Hit(Enemy e, Vector3 velocity, float damage = 1f)
        {
            e.GetComponent<Health>().ApplyDamage(new DamageInfo(damage, e.transform.position, Vector3.forward, rig, DamageType.Melee));
            EventBus.Publish(new SwordImpact(e.transform.position, 5f, e.gameObject, velocity));
        }

        [Test]
        public void FlowInitiate_EveryThirdPerfectInARow_StaggersNearby()
        {
            var by = Foe(Vector3.zero); var near = Foe(new Vector3(2f, 0f, 0f)); var far = Foe(new Vector3(5f, 0f, 0f));
            for (int i = 0; i < 3; i++) Perfect(by);
            Assert.IsFalse(near.IsStaggered, "without the boon");
            mods.SetBoon(BoonEffectKind.ParryRally, 3f);
            Perfect(by); Perfect(by);
            EventBus.Publish(new PlayerHit(1f, Vector3.zero, Vector3.zero));
            Perfect(by);
            Assert.IsFalse(near.IsStaggered, "a hit taken starts the count again");
            Perfect(by); Perfect(by);
            Assert.IsTrue(near.IsStaggered);
            Assert.IsFalse(far.IsStaggered);
        }

        [Test]
        public void SunderBeat_PushesTheAttackerAndStaggersWhereItLands_BossesHold()
        {
            var by = Foe(Vector3.zero); // faces +z, so it is thrown to z = -2
            var atLanding = Foe(new Vector3(0f, 0f, -3f)); var other = Foe(new Vector3(0f, 0f, 2f));
            Perfect(by);
            Assert.IsFalse(atLanding.IsStaggered, "without the boon");
            mods.SetBoon(BoonEffectKind.ParryShove, 2f);
            Perfect(by);
            Assert.AreEqual(-2f, ((Vector3)typeof(Enemy).GetField("displaceEnd", Bf).GetValue(by)).z, 1e-3f);
            Assert.IsTrue(atLanding.IsStaggered);
            Assert.IsFalse(other.IsStaggered);
            var boss = Foe(new Vector3(10f, 0f, 0f), boss: true);
            Perfect(boss);
            Assert.AreEqual(0f, (float)typeof(Enemy).GetField("displaceLeft", Bf).GetValue(boss));
        }

        [Test]
        public void Reversal_CountsTwice()
        {
            var foe = Foe(Vector3.zero);
            mods.SetBoon(BoonEffectKind.ComboReversal, 2f);
            Hit(foe, Vector3.right);
            Hit(foe, Vector3.left);
            Assert.AreEqual(3, mods.ComboCount);
        }

        [Test]
        public void FollowThrough_FifthComboHitSendsAWave_ThatDoesNotFeedTheCombo()
        {
            var cam = Camera.main;
            if (cam == null) { var go = New("cam"); go.tag = "MainCamera"; cam = go.AddComponent<Camera>(); }
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            var a = Foe(new Vector3(50f, 0f, 50f)); var b = Foe(new Vector3(52f, 0f, 50f));
            Vector3 ahead = cam.transform.position + fwd * 0.5f;
            var target = Foe(new Vector3(ahead.x, 0f, ahead.z));
            int waves = 0;
            System.Action<SkillVfx> count = _ => waves++;
            EventBus.Subscribe(count);
            for (int i = 0; i < 5; i++) Hit(i % 2 == 0 ? a : b, Vector3.right, 10f);
            Assert.AreEqual(0, waves, "without the boon");
            mods.SetBoon(BoonEffectKind.ComboWave, 0.6f);
            for (int i = 1; i < 5; i++) Hit(i % 2 == 0 ? a : b, Vector3.right, 10f);
            Assert.AreEqual(0, waves);
            Hit(a, Vector3.right, 10f); // same target twice: resets the combo, so it does not count
            Assert.AreEqual(0, waves);
            Hit(b, Vector3.right, 10f);
            Assert.AreEqual(1, waves);

            var wave = typeof(ComboMomentumController).GetField("wave", Bf).GetValue(combo);
            int before = mods.ComboCount;
            ((BladeWave)wave).Tick(Time.unscaledTime + 1f, rig);
            Assert.AreEqual(94f, target.GetComponent<Health>().Current, 1e-3f, "60% of a 10 damage hit");
            Assert.AreEqual(before, mods.ComboCount);
        }

        [Test]
        public void MomentumKeeper_AKillStretchesTheWindow()
        {
            float Window() => (float)typeof(ComboMomentumController).GetProperty("Window", Bf).GetValue(combo);
            var foe = Foe(Vector3.zero);
            Hit(foe, Vector3.right);
            float normal = Window();
            EventBus.Publish(new EntityDied(foe.gameObject, rig));
            Assert.AreEqual(normal, Window(), 1e-4f, "without the boon");
            mods.SetBoon(BoonEffectKind.ComboKeepOnKill, 5f);
            EventBus.Publish(new EntityDied(foe.gameObject, null));
            Assert.AreEqual(normal, Window(), 1e-4f, "not the player's kill");
            EventBus.Publish(new EntityDied(foe.gameObject, rig));
            Assert.AreEqual(5f, Window(), 1e-3f);
        }

        [TestCase(true, 2)]
        [TestCase(false, 0)]
        public void MomentumKeeper_HittingOneFoeTwiceAfterAKill_HoldsTheCombo(bool boon, int count)
        {
            if (boon) mods.SetBoon(BoonEffectKind.ComboKeepOnKill, 5f);
            var first = Foe(Vector3.zero); var second = Foe(Vector3.right);
            Hit(first, Vector3.right);
            EventBus.Publish(new EntityDied(first.gameObject, rig));
            Hit(second, Vector3.right);
            Assert.AreEqual(2, mods.ComboCount);
            Hit(second, Vector3.right);
            Assert.AreEqual(count, mods.ComboCount);
        }

        [Test]
        public void Whetstone_DoublesTheFirstHit_OnTopOfTheBoonCap_NotOnBosses()
        {
            var foe = Foe(Vector3.zero); var boss = Foe(Vector3.right, boss: true);
            Assert.AreEqual(1f, mods.DamageMultiplierFor(foe.gameObject, out _));
            mods.SetBoon(BoonEffectKind.FirstHitBonus, 1f);
            mods.BoonMultiplier = 5f; // capped at 2
            Assert.AreEqual(4f, mods.DamageMultiplierFor(foe.gameObject, out _), 1e-4f);
            Assert.AreEqual(2f, mods.DamageMultiplierFor(boss.gameObject, out _), 1e-4f);
            foe.GetComponent<Health>().SetCurrent(99f);
            Assert.AreEqual(2f, mods.DamageMultiplierFor(foe.gameObject, out _), 1e-4f);
        }

        [Test]
        public void Quickened_OnlyThePlayersKillsCreditCooldowns()
        {
            var foe = Foe(Vector3.zero);
            EventBus.Publish(new EntityDied(foe.gameObject, rig));
            Assert.AreEqual(0f, SkillCooldown.Credit, "without the boon");
            mods.SetBoon(BoonEffectKind.CooldownOnKill, 3f);
            EventBus.Publish(new EntityDied(foe.gameObject, null));
            Assert.AreEqual(0f, SkillCooldown.Credit);
            EventBus.Publish(new EntityDied(foe.gameObject, rig));
            Assert.AreEqual(3f, SkillCooldown.Credit);
        }

        [Test]
        public void LacqueredArmor_EatsOneHit_TwoTempered_AndStacksWithPaperWard()
        {
            bool Block() => IncomingGuard.TryBlock(null, Vector3.zero, false);
            Assert.IsFalse(Block(), "without the boon");
            mods.SetBoon(BoonEffectKind.RoomWard, 1f);
            Assert.IsTrue(Block());
            Assert.IsFalse(Block());
            mods.SetBoon(BoonEffectKind.RoomWard, 1.5f);
            Assert.IsTrue(Block());
            Assert.IsFalse(Block());

            RunState.SetRelics(new[] { RelicId.PaperWard });
            var relics = rig.AddComponent<RelicProcs>();
            relics.Init();
            relics.OnEnable();
            Set(typeof(RunBoonProcs), procs, "wardsUsed", 1);
            Assert.IsTrue(Block());
            Assert.IsTrue(Block());
            Assert.IsFalse(Block());
            relics.OnDisable();
        }

        [Test]
        public void IronDojoWall_ParriesOneStrikeEveryTenSeconds_BladeCloseOnly_NotRed()
        {
            rig.SetActive(true); // the enemy looks the boons up in its target's parents, active ones only
            var foe = Foe(new Vector3(200f, 0f, 200f));
            Set(typeof(MeleeAttacker), foe, "target", rig.GetComponent<Health>());
            var strike = new Strike();
            Set(typeof(MeleeAttacker), foe, "strike", strike);
            var bladeGo = New("blade");
            bladeGo.AddComponent<BoxCollider>().size = Vector3.one * 0.1f;
            bladeGo.AddComponent<BladeDamager>();
            bool Auto() { Physics.SyncTransforms(); return (bool)typeof(Enemy).GetMethod("TryAutoParry", Bf).Invoke(foe, null); }

            bladeGo.transform.position = foe.transform.position + new Vector3(0.45f, 1f, 0.5f); // too far for a normal parry
            Assert.IsFalse(Auto(), "without the boon");
            mods.SetBoon(BoonEffectKind.AutoParry, 1f);
            bladeGo.transform.position += Vector3.right;
            Assert.IsFalse(Auto(), "blade far away");
            bladeGo.transform.position -= Vector3.right;
            strike.unparryable = true;
            Set(typeof(MeleeAttacker), foe, "strike", strike);
            Assert.IsFalse(Auto(), "red strike");
            strike.unparryable = false;
            Set(typeof(MeleeAttacker), foe, "strike", strike);
            Assert.IsTrue(Auto());
            Assert.IsTrue(foe.IsStaggered);
            Assert.AreEqual(Time.time + 10f, mods.AutoParryReadyAt, 1e-3f);
            Assert.IsFalse(Auto(), "on cooldown");
        }

        [Test]
        public void ShippedCatalog_CarriesTheNewEffects_OneStackEach()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BoonCatalog>("Assets/Ronin7/Data/Boons/BoonCatalog.asset");
            foreach (var (id, kind) in new[] {
                (BoonId.FlowInitiate, BoonEffectKind.ParryRally), (BoonId.SunderBeat, BoonEffectKind.ParryShove),
                (BoonId.ComboInitiate, BoonEffectKind.ComboReversal), (BoonId.FollowThrough, BoonEffectKind.ComboWave),
                (BoonId.MomentumKeeper, BoonEffectKind.ComboKeepOnKill), (BoonId.Whetstone, BoonEffectKind.FirstHitBonus),
                (BoonId.Quickened, BoonEffectKind.CooldownOnKill), (BoonId.LacqueredArmor, BoonEffectKind.RoomWard),
                (BoonId.IronWall, BoonEffectKind.AutoParry) })
            {
                var b = catalog.Find(id);
                Assert.AreEqual(kind, b.effect, id);
                Assert.AreEqual(1, b.maxStacks, id);
                Assert.IsFalse(b.hasSecondary, id);
                Assert.Greater(b.magnitude, 0f, id);
            }
            Assert.AreEqual(50, (int)BoonEffectKind.AutoParry, "append-only: assets store the number");
        }
    }
}
