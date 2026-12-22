using System.Collections.Generic;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEngine;
using Rules = Ronin7.Core.SectorMechanicRules;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-05 / A18.7: where the sector mechanics run and what they do.</summary>
    public class SectorMechanicTests
    {
        private const float Half = 5.5f;
        private readonly List<GameObject> made = new();
        private readonly List<Health> targets = new();
        private Transform arena;

        [SetUp] public void SetUp() { arena = Make("Arena").transform; targets.Clear(); Enemy.HasteUntil = 0f; }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in made) if (go != null) Object.DestroyImmediate(go);
            made.Clear();
            Enemy.HasteUntil = 0f;
        }

        private GameObject Make(string name) { var go = new GameObject(name); made.Add(go); return go; }

        private Health Body<T>(string name) where T : Component
        {
            GameObject go = Make(name);
            go.AddComponent<T>();
            if (!go.TryGetComponent(out Health h)) h = go.AddComponent<Health>();
            h.Configure(100f);
            targets.Add(h);
            return h;
        }

        private SectorHazards Spawn(SectorId sector) => SectorHazards.TrySpawn(arena, sector, RoomKind.Combat, Rules.MinDepth, Half, 1u);

        [Test]
        public void Mechanics_RunOnlyInFightRooms_FromDepth5()
        {
            for (SectorId sector = 0; (int)sector < SectorDraw.Count; sector++)
            foreach (RoomKind kind in (RoomKind[])System.Enum.GetValues(typeof(RoomKind)))
            for (int depth = 0; depth < 15; depth++)
            {
                bool fight = kind == RoomKind.Combat || kind == RoomKind.Elite || kind == RoomKind.DoubleElite;
                Assert.AreEqual(fight && depth >= 5, Rules.IsActive(sector, kind, depth), $"{sector} {kind} {depth}");
            }
            Assert.IsNull(SectorHazards.TrySpawn(arena, SectorId.Rust, RoomKind.Boss, 9, Half, 1u));
            Assert.IsNull(SectorHazards.TrySpawn(arena, SectorId.Rust, RoomKind.Combat, 4, Half, 1u));
        }

        [Test]
        public void EverySectorHasItsOwnMechanic()
        {
            Assert.AreEqual(SectorMechanic.SteamVents, Rules.For(SectorId.Rust));
            Assert.AreEqual(SectorMechanic.ScanBeam, Rules.For(SectorId.Program));
            Assert.AreEqual(SectorMechanic.Pollen, Rules.For(SectorId.SilentGarden));
            Assert.AreEqual(SectorMechanic.None, Rules.For(SectorId.IronDojo), "13B mechanics land in P13-09");
        }

        [Test]
        public void Vents_WarnBeforeTheBurst_AndHitPlayerAndEnemyOnce()
        {
            SectorHazards h = Spawn(SectorId.Rust);
            Health player = Body<CharacterController>("Player");
            Health enemy = Body<Enemy>("Enemy");
            enemy.transform.position = h.Centre(0);
            Vector3 head = h.Centre(0) + Vector3.up * 1.6f;

            Assert.GreaterOrEqual(Rules.VentWarn, 1f);
            Assert.AreEqual(VentPhase.Warn, Rules.Vent(Rules.VentStartDelay, 0, out _));
            h.Tick(Rules.VentStartDelay, head, targets);
            h.Tick(Rules.VentStartDelay + Rules.VentWarn - 0.05f, head, targets);
            Assert.AreEqual(100f, player.Current);
            Assert.AreEqual(100f, enemy.Current);

            h.Tick(Rules.VentStartDelay + Rules.VentWarn + 0.05f, head, targets);
            h.Tick(Rules.VentStartDelay + Rules.VentWarn + 0.1f, head, targets);
            Assert.AreEqual(100f - Rules.VentDamage, player.Current);
            Assert.AreEqual(100f - Rules.VentDamage, enemy.Current);
        }

        [Test]
        public void ScanBeam_CueFirst_ThenHastensEnemiesFor5s_AndDoesNoDamage()
        {
            SectorHazards h = Spawn(SectorId.Program);
            Health player = Body<CharacterController>("Player");
            var head = new Vector3(-Half * 0.5f, 1.6f, 0f); // the first sweep takes the left half
            for (float t = Rules.BeamStartDelay; t < Rules.BeamStartDelay + Rules.BeamWarn; t += 0.1f)
                h.Tick(t, head, targets);
            Assert.AreEqual(0f, Enemy.HasteUntil, "harmless while it only shows");

            for (float t = Rules.BeamStartDelay + Rules.BeamWarn; t < Rules.BeamStartDelay + Rules.BeamWarn + 5f; t += 0.1f)
                h.Tick(t, head, targets);
            Assert.AreEqual(Time.time + Rules.HasteSeconds, Enemy.HasteUntil, 0.5f);
            Assert.AreEqual(100f, player.Current);
        }

        [Test]
        public void ScanBeam_CatchPublishesHazardCaughtOncePerSweep()
        {
            SectorHazards h = Spawn(SectorId.Program);
            Body<CharacterController>("Player");
            int caught = 0;
            System.Action<HazardCaught> count = _ => caught++;
            EventBus.Subscribe(count);
            try
            {
                var head = new Vector3(-Half * 0.5f, 1.6f, 0f);
                for (float t = Rules.BeamStartDelay; t < Rules.BeamStartDelay + Rules.BeamWarn + 5f; t += 0.05f)
                    h.Tick(t, head, targets);
                Assert.AreEqual(1, caught, "one alert per sweep, not one per frame inside the beam");
            }
            finally { EventBus.Unsubscribe(count); }
        }

        [Test]
        public void ScanBeam_MissesTheOtherHalf()
        {
            SectorHazards h = Spawn(SectorId.Program);
            Body<CharacterController>("Player");
            for (float t = 0f; t < 10f; t += 0.1f) h.Tick(t, new Vector3(Half * 0.5f, 1.6f, 0f), targets);
            Assert.AreEqual(0f, Enemy.HasteUntil);
        }

        [Test]
        public void Haste_ShortensCooldownAndWindup_ThenReverts()
        {
            var enemy = Body<Enemy>("Enemy").GetComponent<Enemy>();
            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            def.attackCooldown = 1f;
            enemy.Configure(def);

            Enemy.HasteUntil = Time.time + Rules.HasteSeconds;
            float fast = enemy.NextCooldown();
            Assert.AreEqual(Rules.HasteWindupScale, enemy.WindupScale);
            Enemy.HasteUntil = Time.time - 0.01f;
            Assert.AreEqual(fast / Rules.HasteCooldownScale, enemy.NextCooldown(), 1e-4f);
            Assert.AreEqual(1f, enemy.WindupScale);
            Object.DestroyImmediate(def);
        }

        [Test]
        public void Pollen_PoisonsPlayerAndHealsEnemies_ClampedToMax()
        {
            SectorHazards h = Spawn(SectorId.SilentGarden);
            Health player = Body<CharacterController>("Player");
            Health hurt = Body<Enemy>("Hurt"), full = Body<Enemy>("Full");
            hurt.SetCurrent(50f);
            full.SetCurrent(98f);

            h.Tick(Rules.PollenWarmup - 0.1f, new Vector3(0f, 1.6f, 0f), targets); // still only the cue
            Vector3 c = h.Centre(0);
            hurt.transform.position = full.transform.position = c;
            Assert.AreEqual(100f, player.Current);
            Assert.AreEqual(50f, hurt.Current);

            h.Tick(Rules.PollenWarmup, c + Vector3.up * 1.6f, targets);
            Assert.AreEqual(100f - Rules.PollenDamage, player.Current);
            Assert.AreEqual(50f + Rules.PollenHeal, hurt.Current);
            Assert.AreEqual(100f, full.Current);
        }
    }
}
