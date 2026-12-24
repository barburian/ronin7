using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.Flow;
using Ronin7.Player;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ronin7.Tests
{
    /// <summary>P12-02: every combat, cooldown and payout relic with and without it, plus the P12-04 edge cases. The run-state relics
    /// (Rust Heart, Storm Nail, Leech Fang, Loaded Dice, Merchant's Seal) are in RelicCoreTests.</summary>
    public class RelicEffectTests
    {
        private const BindingFlags Bf = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        private readonly List<Object> created = new();
        private Health[] activeBefore;
        private RelicProcs procs;
        private PlayerCombatModifiers mods;
        private Health player;

        [SetUp]
        public void SetUp()
        {
            RunState.Reset();
            activeBefore = Health.Active.ToArray();
            Health.Active.Clear();
            var rig = new GameObject("relic-rig");
            created.Add(rig);
            rig.SetActive(false);
            player = rig.AddComponent<Health>();
            player.Configure(100f);
            mods = rig.AddComponent<PlayerCombatModifiers>();
            procs = rig.AddComponent<RelicProcs>();
            procs.Init();
            procs.OnEnable();
        }

        [TearDown]
        public void TearDown()
        {
            procs.OnDisable();
            SkillCooldown.Credit = 0f;
            RunState.Reset();
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            Health.Active.Clear();
            Health.Active.AddRange(activeBefore);
        }

        private static void Carry(params string[] ids) => RunState.SetRelics(ids);

        private Health Foe(float hp = 100f, bool boss = false, bool elite = false)
        {
            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            def.isBoss = boss;
            def.isElite = elite;
            created.Add(def);
            var go = new GameObject("relic-foe");
            created.Add(go);
            go.SetActive(false); // no Enemy Awake: only the component and its definition matter
            go.AddComponent<Enemy>().Configure(def);
            var h = go.GetComponent<Health>();
            h.Configure(hp);
            Health.Active.Add(h);
            return h;
        }

        /// <summary>An enemy whose Awake ran, for the tests that stagger it.</summary>
        private Enemy LiveFoe(Vector3 at)
        {
            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            created.Add(def);
            var go = new GameObject("relic-live-foe");
            created.Add(go);
            go.SetActive(false);
            go.transform.position = at;
            var enemy = go.AddComponent<Enemy>();
            enemy.Configure(def);
            go.SetActive(true);
            typeof(Health).GetMethod("Awake", Bf).Invoke(go.GetComponent<Health>(), null);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("bladeTip not wired"));
            typeof(Enemy).GetMethod("Awake", Bf).Invoke(enemy, null);
            var h = go.GetComponent<Health>();
            if (!Health.Active.Contains(h)) Health.Active.Add(h);
            return enemy;
        }

        private float Damage(Health victim) => mods.DamageMultiplierFor(victim.gameObject, out _);
        private float Posture(Health victim) { mods.DamageMultiplierFor(victim.gameObject, out float p); return p; }
        private void Strike(Health victim, float amount, DamageType type = DamageType.Melee) =>
            victim.ApplyDamage(new DamageInfo(amount, Vector3.zero, Vector3.forward, procs.gameObject, type));
        private static void Parry(GameObject by) => EventBus.Publish(new SwordDeflected(Vector3.zero, by));
        private static void Perfect(GameObject by) { EventBus.Publish(new PerfectParry(Vector3.zero, by, 1f)); Parry(by); }

        // ---- Rice Bowl, Paper Ward ----

        [Test]
        public void RiceBowl_HealsEightPercentOnEntry()
        {
            player.SetCurrent(50f);
            RunDirector.HealOnRoomEntry(player);
            Assert.AreEqual(50f, player.Current);
            Carry(RelicId.RiceBowl);
            RunDirector.HealOnRoomEntry(player);
            Assert.AreEqual(58f, player.Current, 1e-3f);
            player.SetCurrent(97f);
            RunDirector.HealOnRoomEntry(player);
            Assert.AreEqual(100f, player.Current, "never over max");
        }

        [Test]
        public void PaperWard_EatsTheFirstStrikeOfTheRoom_RedOnesToo()
        {
            Assert.IsFalse(IncomingGuard.TryBlock(null, Vector3.zero, false), "without");
            Carry(RelicId.PaperWard);
            Assert.IsTrue(IncomingGuard.TryBlock(null, Vector3.zero, true));
            Assert.IsFalse(IncomingGuard.TryBlock(null, Vector3.zero, false), "one per room");

            // A room change loads a fresh rig, so a fresh component.
            procs.OnDisable();
            Object.DestroyImmediate(procs);
            procs = mods.gameObject.AddComponent<RelicProcs>();
            procs.Init();
            procs.OnEnable();
            Assert.IsTrue(IncomingGuard.TryBlock(null, Vector3.zero, false), "back in the next room");
        }

        [Test]
        public void PaperWard_IsNotUsedUp_ByGuardChipsDamageOverTimeOrAnotherGuard()
        {
            Carry(RelicId.PaperWard);
            EventBus.Publish(new GuardChipped(3f));
            player.ApplyDamage(new DamageInfo(3f, Vector3.zero, Vector3.up, null, DamageType.Status));
            Assert.AreEqual(97f, player.Current, 1e-3f, "damage over time still hurts");
            IncomingGuard.Handler = (_, __) => true;
            try { Assert.IsTrue(IncomingGuard.TryBlock(null, Vector3.zero, false)); }
            finally { IncomingGuard.Handler = null; }
            Assert.IsTrue(IncomingGuard.TryBlock(null, Vector3.zero, false), "the ward is still there");
            Assert.IsFalse(IncomingGuard.TryBlock(null, Vector3.zero, false));
        }

        [Test]
        public void PaperWard_StopsTheVolatileBlast_Once_AndNeverForAnEnemy()
        {
            if (!player.TryGetComponent<CharacterController>(out _)) player.gameObject.AddComponent<CharacterController>();
            var foe = Foe();
            var foeHealth = foe.GetComponent<Health>();
            float full = foeHealth.Current;
            Carry(RelicId.PaperWard);
            Ronin7.World.RunArenaController.BlastHit(foeHealth, 5f);
            Assert.AreEqual(full - 5f, foeHealth.Current, 1e-3f, "an enemy in the ring is hit and leaves the ward alone");
            Ronin7.World.RunArenaController.BlastHit(player, 25f);
            Assert.AreEqual(100f, player.Current, 1e-3f, "the ward eats the blast");
            Ronin7.World.RunArenaController.BlastHit(player, 25f);
            Assert.AreEqual(75f, player.Current, 1e-3f, "one per room");
        }

        // ---- parry relics ----

        [Test]
        public void RedThread_HealsOnAnyParry_OnlyBelowThirtyPercent()
        {
            var foe = Foe();
            player.SetCurrent(20f);
            Parry(foe.gameObject);
            Assert.AreEqual(20f, player.Current, "without");
            Carry(RelicId.RedThread);
            Parry(foe.gameObject);
            Assert.AreEqual(25f, player.Current);
            Perfect(foe.gameObject);
            Assert.AreEqual(30f, player.Current, "a perfect parry heals once, not twice");
            Parry(foe.gameObject);
            Assert.AreEqual(30f, player.Current, "30% is not below 30%");
        }

        [Test]
        public void TempleBell_StaggersOthersWithinThreeMetres()
        {
            Enemy parried = LiveFoe(Vector3.zero), near = LiveFoe(new Vector3(2.9f, 0f, 0f)), far = LiveFoe(new Vector3(3.1f, 0f, 0f));
            EventBus.Publish(new PerfectParry(Vector3.up, parried.gameObject, 1f));
            Assert.IsFalse(near.IsStaggered, "without");
            Carry(RelicId.TempleBell);
            Parry(parried.gameObject);
            Assert.IsFalse(near.IsStaggered, "a normal parry does not ring it");
            EventBus.Publish(new PerfectParry(Vector3.up, parried.gameObject, 1f));
            Assert.IsTrue(near.IsStaggered);
            Assert.IsFalse(far.IsStaggered);
            Assert.IsFalse(parried.IsStaggered, "its own parry staggers that one");
        }

        [Test]
        public void PolishedTsuba_WidensOnlyThePerfectWindow_OnlyWhileCarried()
        {
            Assert.AreEqual(RunDirector.PerfectParryWindow,
                (float)typeof(MeleeAttacker).GetField("PerfectParryWindow", BindingFlags.NonPublic | BindingFlags.Static).GetRawConstantValue());
            float Window() { RunDirector.PushBoonStats(mods, new BoonInventory()); return ParryTiming.PerfectWindow(RunDirector.PerfectParryWindow, mods.Boon(BoonEffectKind.ParryWindow)); }
            Assert.AreEqual(0.12f, Window(), 1e-5f);
            Carry(RelicId.PolishedTsuba);
            Assert.AreEqual(0.16f, Window(), 1e-5f);
            Assert.AreEqual(0f, mods.Boon(BoonEffectKind.StaggerDuration), "no other parry stat moves");
            Carry();
            Assert.AreEqual(0.12f, Window(), 1e-5f);
        }

        [Test]
        public void DuelistsRibbon_BoostsOneHit_WithinTwoSeconds()
        {
            var foe = Foe();
            Parry(foe.gameObject);
            Assert.AreEqual(1f, Damage(foe), "without");
            Carry(RelicId.DuelistsRibbon);
            Assert.AreEqual(1f, Damage(foe), "no parry yet");
            Parry(foe.gameObject);
            Assert.AreEqual(1.4f, Damage(foe), 1e-4f);
            Assert.AreEqual(1f, Damage(foe), "one hit only");

            Parry(foe.gameObject);
            var until = typeof(RelicProcs).GetField("ribbonUntil", Bf);
            Assert.AreEqual(Time.time + 2f, (float)until.GetValue(procs), 1e-3f);
            until.SetValue(procs, Time.time - 0.01f);
            Assert.AreEqual(1f, Damage(foe), "too late");
        }

        [Test]
        public void ThirdStroke_TriplesPosture_AfterThreePerfectParriesInARow()
        {
            var foe = Foe();
            for (int i = 0; i < 3; i++) Perfect(foe.gameObject);
            Assert.AreEqual(1f, Posture(foe), "without");
            Carry(RelicId.ThirdStroke);
            Perfect(foe.gameObject);
            Perfect(foe.gameObject);
            Assert.AreEqual(1f, Posture(foe), "two are not enough");
            Parry(foe.gameObject); // a normal parry breaks the row
            Perfect(foe.gameObject);
            Assert.AreEqual(1f, Posture(foe));
            Perfect(foe.gameObject);
            EventBus.Publish(new PlayerHit(1f, Vector3.zero, Vector3.zero)); // so does taking a hit
            Perfect(foe.gameObject);
            Assert.AreEqual(1f, Posture(foe));
            Perfect(foe.gameObject);
            Perfect(foe.gameObject);
            Assert.AreEqual(3f, Posture(foe));
            Assert.AreEqual(1f, Posture(foe), "one hit only");
        }

        // ---- hit relics ----

        [Test]
        public void FirstBlood_FirstHitOnEachEnemy()
        {
            Health a = Foe(), b = Foe();
            Assert.AreEqual(1f, Damage(a), "without");
            Carry(RelicId.FirstBlood);
            Assert.AreEqual(1.5f, Damage(a), 1e-4f);
            Assert.AreEqual(1f, Damage(a));
            Assert.AreEqual(1.5f, Damage(b), 1e-4f);
            Assert.AreEqual(1f, mods.DamageMultiplierFor(procs.gameObject, out _), "only enemies count");
        }

        [Test]
        public void GiantsKnuckle_ElitesAndBossesOnly()
        {
            Health plain = Foe(), elite = Foe(elite: true), boss = Foe(boss: true);
            Assert.AreEqual(1f, Damage(boss), "without");
            Carry(RelicId.GiantsKnuckle);
            Assert.AreEqual(1f, Damage(plain));
            Assert.AreEqual(1.25f, Damage(elite), 1e-4f);
            Assert.AreEqual(1.25f, Damage(boss), 1e-4f);
        }

        [Test]
        public void CrowdDrum_CountsLivingEnemies_UpToTheCap()
        {
            Health a = Foe(), b = Foe(), c = Foe();
            Assert.AreEqual(1f, Damage(a), "without");
            Carry(RelicId.CrowdDrum);
            Assert.AreEqual(1.24f, Damage(a), 1e-4f, "two others");
            b.KillSilently();
            Assert.AreEqual(1.12f, Damage(a), 1e-4f, "the dead do not count");
            c.KillSilently();
            Assert.AreEqual(1f, Damage(a), 1e-4f);
            Assert.AreEqual(0.32f, RelicProcs.DrumBonus(RunScaling.MaxConcurrentEnemies), 1e-4f, "the cap is within reach of a full room");
            Assert.AreEqual(0.32f, RelicProcs.DrumBonus(12), 1e-4f);
            Assert.AreEqual(0f, RelicProcs.DrumBonus(0));
        }

        [Test]
        public void TwoRelicsOnTheSameHit_Multiply_UnderTheBoonCap()
        {
            var boss = Foe(boss: true);
            Carry(RelicId.FirstBlood, RelicId.GiantsKnuckle);
            Assert.AreEqual(1.875f, Damage(boss), 1e-4f, "1.5 x 1.25");
            Carry(RelicId.FirstBlood, RelicId.DuelistsRibbon);
            var foe = Foe();
            Parry(foe.gameObject);
            Assert.AreEqual(2f, Damage(foe), 1e-4f, "1.5 x 1.4 = 2.1, held at the 2x cap");
            mods.BoonMultiplier = 2f;
            Assert.AreEqual(2f, Damage(Foe()), 1e-4f, "boons already at the cap swallow a damage relic");
        }

        [Test]
        public void HeadsmansCord_KillsUnderFifteenPercent_NotBossesOrDamageOverTime()
        {
            var foe = Foe();
            Strike(foe, 90f);
            Assert.AreEqual(10f, foe.Current, "without");
            Carry(RelicId.HeadsmansCord);
            var over = Foe();
            Strike(over, 85f);
            Assert.AreEqual(15f, over.Current, 1e-3f, "15% is not under 15%");
            var tick = Foe();
            Strike(tick, 90f, DamageType.Status);
            Assert.IsTrue(tick.IsAlive, "damage over time does not execute");
            var boss = Foe(boss: true);
            Strike(boss, 90f);
            Assert.AreEqual(10f, boss.Current, 1e-3f, "bosses are exempt");

            int deaths = 0;
            GameObject killer = null;
            System.Action<EntityDied> onDied = e => { deaths++; killer = e.Killer; };
            EventBus.Subscribe(onDied);
            try
            {
                var weak = Foe();
                Strike(weak, 86f);
                Assert.IsFalse(weak.IsAlive);
                Assert.AreEqual(1, deaths, "one death, no matter that it lands inside the hit");
                Assert.AreEqual(procs.gameObject, killer, "the kill is the player's");
            }
            finally { EventBus.Unsubscribe(onDied); }
        }

        // ---- cooldown relics ----

        [Test]
        public void QuicksilverVial_ShortensCooldowns_UnderTheHasteCap()
        {
            var inventory = new BoonInventory();
            RunDirector.PushBoonStats(mods, inventory);
            Assert.AreEqual(1f, SkillRig.CooldownScale(mods), "without");
            Carry(RelicId.QuicksilverVial);
            RunDirector.PushBoonStats(mods, inventory);
            Assert.AreEqual(0.85f, SkillRig.CooldownScale(mods), 1e-4f);
            mods.SetBoon(BoonEffectKind.AbilityHaste, 0.4f + 0.15f);
            Assert.AreEqual(0.6f, SkillRig.CooldownScale(mods), 1e-4f, "boons at the 40% cap swallow it");
        }

        [Test]
        public void EchoingScroll_SparesAQuarterOfTheCasts()
        {
            Assert.AreEqual(1f, SkillRig.CastCooldownScale(mods, 0f), "without");
            Carry(RelicId.EchoingScroll);
            Assert.AreEqual(0f, SkillRig.CastCooldownScale(mods, 0.249f));
            Assert.AreEqual(1f, SkillRig.CastCooldownScale(mods, 0.25f));
            var kiai = new KiaiLogic();
            Assert.IsTrue(kiai.TryFire(KiaiLogic.MinSpeed, 10f, SkillRig.CastCooldownScale(mods, 0f)));
            Assert.AreEqual(0f, kiai.ReadyIn(10f), "castable again at once");
        }

        [Test]
        public void SpiritLantern_AKillTakesTimeOffRunningCooldownsOnly()
        {
            var kiai = new KiaiLogic();
            kiai.TryFire(KiaiLogic.MinSpeed, 10f, 1f);
            var imbue = new ImbueLogic();
            imbue.Begin(0f);
            Assert.IsTrue(imbue.Expired(ImbueLogic.Duration + 1f, 10f));
            Strike(Foe(), 100f);
            Assert.AreEqual(KiaiLogic.Cooldown, kiai.ReadyIn(10f), 1e-3f, "without");
            Carry(RelicId.SpiritLantern);
            Strike(Foe(), 100f);
            Assert.AreEqual(KiaiLogic.Cooldown - 1.5f, kiai.ReadyIn(10f), 1e-3f);
            Assert.AreEqual(ImbueLogic.Cooldown - 1.5f, imbue.ReadyIn(10f), 1e-3f);
            Foe().ApplyDamage(new DamageInfo(100f, Vector3.zero, Vector3.zero, null));
            Assert.AreEqual(KiaiLogic.Cooldown - 1.5f, kiai.ReadyIn(10f), 1e-3f, "someone else's kill does not count");
            var later = new KiaiLogic();
            later.TryFire(KiaiLogic.MinSpeed, 10f, 1f);
            Assert.AreEqual(KiaiLogic.Cooldown, later.ReadyIn(10f), 1e-3f, "a cooldown started after the kill is whole");
        }

        // ---- payout ----

        [Test]
        public void EchoJar_AddsAFifth_RoundedToWholeEchoes()
        {
            Assert.AreEqual(0f, RunState.RelicValue(RelicId.EchoJar));
            Carry(RelicId.EchoJar);
            float jar = RunState.RelicValue(RelicId.EchoJar);
            Assert.AreEqual(384, RunDirector.RunEchoResult(true, 0, jar, 0), "a win: 320 x 1.2");
            Assert.AreEqual(94, RunDirector.RunEchoResult(false, 3, jar, 0), "78 x 1.2 = 93.6");
            Assert.AreEqual(480, RunDirector.RunEchoResult(true, 0, 0.5f + jar, 0), "EchoGain at its x1.5 cap swallows it");

            var snapshot = new RunSnapshot { version = RunSnapshot.CurrentVersion, depth = 3 };
            Assert.AreEqual(78, RunDirector.SavedRunEchoes(snapshot));
            snapshot.relics.Add(RelicId.EchoJar);
            Assert.AreEqual(94, RunDirector.SavedRunEchoes(snapshot), "abandoning a saved run pays the same");
        }
    }
}
