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
            Assert.AreEqual(SectorMechanic.Cold, Rules.For(SectorId.IronDojo));
            for (SectorId sector = SectorId.IronDojo; sector <= SectorId.ObsidianThrone; sector++)
                if (Rules.For(sector) != SectorMechanic.None)
                {
                    Assert.IsTrue(Rules.IsActive(sector, RoomKind.Combat, Rules.MinDepth), sector.ToString());
                    Assert.IsFalse(Rules.IsActive(sector, RoomKind.Boss, 9), sector.ToString());
                }
        }

        private static void AssertAllMaterialsLoaded(SectorHazards h)
        {
            foreach (Renderer r in h.GetComponentsInChildren<Renderer>(true))
                Assert.IsNotNull(r.sharedMaterial, $"{r.name}: run Tools/Space Samurai/Roguelike/P13-09 Make Sector Hazard Materials");
            Assert.IsEmpty(h.GetComponentsInChildren<MeshCollider>(true));
        }

        [Test]
        public void Tide_WarnsFirst_AndTheSidesTakeTurns()
        {
            Assert.GreaterOrEqual(Rules.TideWarn, 2f);
            Assert.AreEqual(VentPhase.Idle, Rules.Tide(Rules.TideStartDelay - 0.01f, out _, out _));
            const float length = Rules.TideWarn + Rules.TideFlood + Rules.TideCalm;
            for (int c = 0; c < 4; c++)
            {
                float start = Rules.TideStartDelay + c * length + 0.01f;
                Assert.AreEqual(VentPhase.Warn, Rules.Tide(start, out int cycle, out int shock));
                Assert.AreEqual(c, cycle);
                Assert.AreEqual(0, shock);
                Assert.AreEqual(VentPhase.Burst, Rules.Tide(start + Rules.TideWarn, out _, out shock));
                Assert.AreEqual(0, shock, "a last beat to step out");
                Assert.AreEqual(VentPhase.Burst, Rules.Tide(start + Rules.TideWarn + Rules.TideFlood - 0.02f, out _, out shock));
                Assert.AreEqual(5, shock);
                Assert.AreEqual(VentPhase.Idle, Rules.Tide(start + Rules.TideWarn + Rules.TideFlood, out _, out _));
            }
        }

        [Test]
        public void Tide_ShocksPlayerAndEnemies_OnTheWetHalfOnly()
        {
            SectorHazards h = Spawn(SectorId.Tide);
            AssertAllMaterialsLoaded(h);
            Health player = Body<CharacterController>("Player");
            Health wet = Body<Enemy>("Wet"), dry = Body<Enemy>("Dry");
            wet.transform.position = new Vector3(-2f, 0f, 1f);
            dry.transform.position = new Vector3(2f, 0f, 1f);
            var head = new Vector3(-1f, 1.6f, 0f); // the left half floods first
            float flood = Rules.TideStartDelay + Rules.TideWarn;
            float t = 0f;
            for (; t < flood + Rules.TideFirstShock - 0.05f; t += 0.05f) h.Tick(t, head, targets);
            Assert.AreEqual(100f, player.Current, "nothing before the first shock");
            for (; t < flood + Rules.TideFlood + Rules.TideCalm; t += 0.05f) h.Tick(t, head, targets);
            float one = 100f - 5 * Rules.TideDamage;
            Assert.AreEqual(one, player.Current, "a whole flood is five shocks");
            Assert.AreEqual(one, wet.Current);
            Assert.AreEqual(100f, dry.Current);
            for (; t < flood + Rules.TideWarn + 2 * Rules.TideFlood + Rules.TideCalm; t += 0.05f) h.Tick(t, head, targets);
            Assert.AreEqual(one, player.Current, "the other half's turn");
            Assert.AreEqual(one, dry.Current);
        }

        private static int Count(ulong mask) { int n = 0; for (; mask != 0; mask &= mask - 1) n++; return n; }

        [Test]
        public void MoltenPlates_StayUnder40Percent_OffTheKeptSpots_AndNeverCutTheFloor([Values(5.5f, 8f, 11f)] float half)
        {
            int n = Rules.MoltenGrid(half);
            float size = 2f * half / n;
            ulong kept = Rules.MoltenKept(n, half);
            Assert.AreEqual(0.4f * n * n, Mathf.Max(0.4f * n * n, Rules.MoltenCap(n)));
            for (uint seed = 1; seed <= 200; seed++)
            {
                var rng = new RunRng(seed);
                ulong props = seed % 4 == 0 ? 1UL << (n + 1) | 1UL << (2 * n - 2) : 0; // pillars in two corners
                ulong taken = 0;
                for (int i = 0; i < Rules.MoltenCap(n); i++)
                {
                    int cell = Rules.MoltenPick(kept, props | taken, n, ref rng);
                    if (cell < 0) break;
                    ulong bit = 1UL << cell;
                    Assert.AreEqual(0UL, (kept | props | taken) & bit);
                    taken |= bit;
                    Assert.AreEqual(1, Rules.Regions(~(taken | props), n), $"seed {seed}: the free floor is one piece");
                    var c = new Vector2((cell % n + 0.5f) * size - half, (cell / n + 0.5f) * size - half);
                    Assert.Less(c.y + size * 0.5f, half - ArenaGeometryBuilder.GateDepth, "clear of the gates");
                    Assert.Greater(c.magnitude, Rules.MoltenSpawnRadius);
                }
                Assert.GreaterOrEqual(Count(taken), half > 6f ? Rules.MoltenCap(n) : 3, $"seed {seed}");
            }
        }

        [Test]
        public void MoltenRegions_CountsSeparateAreas()
        {
            Assert.AreEqual(1, Rules.Regions(~0UL, 8));
            Assert.AreEqual(2, Rules.Regions(~(0xFFUL << 24), 8), "a full row of lava cuts it in two");
            Assert.AreEqual(2, Rules.Regions(0b10_01UL, 2), "corners do not connect");
        }

        [Test]
        public void Molten_CracksFirst_ThenBurnsWhoeverStandsOnIt_ForGood()
        {
            SectorHazards h = Spawn(SectorId.ObsidianThrone);
            AssertAllMaterialsLoaded(h);
            Health player = Body<CharacterController>("Player");
            Health on = Body<Enemy>("On"), off = Body<Enemy>("Off");
            var head = new Vector3(0f, 1.6f, 0f);
            h.Tick(Rules.MoltenStartDelay - 0.1f, head, targets);
            Assert.AreEqual(0UL, h.CrackedPlates);
            h.Tick(Rules.MoltenStartDelay, head, targets);
            Assert.AreEqual(Rules.MoltenPerWave, Count(h.CrackedPlates));
            int n = Rules.MoltenGrid(Half), cell = 0;
            while ((h.CrackedPlates >> cell & 1) == 0) cell++;
            float size = 2f * Half / n;
            on.transform.position = new Vector3((cell % n + 0.5f) * size - Half, 0f, (cell / n + 0.5f) * size - Half);
            head = on.transform.position + Vector3.up * 1.6f;

            Assert.GreaterOrEqual(Rules.MoltenWarn, 2f);
            float t = Rules.MoltenStartDelay, hot = t + Rules.MoltenWarn;
            for (; t < hot - 0.05f; t += 0.05f) h.Tick(t, head, targets);
            Assert.AreEqual(100f, player.Current, "only cracks so far");
            for (; t < hot + 1.6f; t += 0.05f) h.Tick(t, head, targets);
            Assert.Less(player.Current, 100f);
            Assert.GreaterOrEqual(player.Current, 100f - 3 * Rules.MoltenDamage);
            Assert.AreEqual(player.Current, on.Current);
            Assert.AreEqual(100f, off.Current, "the middle never turns");
            ulong first = h.LavaPlates;
            for (; t < 60f; t += 0.05f) h.Tick(t, new Vector3(0f, 1.6f, 0f), targets);
            Assert.AreEqual(first, h.LavaPlates & first, "lava stays");
            Assert.LessOrEqual(Count(h.LavaPlates), 0.4f * n * n);
        }

        [Test]
        public void PlayerDeath_StopsTheHazards_AnEnemyDeathDoesNot()
        {
            for (SectorId sector = SectorId.IronDojo; sector <= SectorId.ObsidianThrone; sector++)
            {
                if (Rules.For(sector) == SectorMechanic.None) continue;
                SectorHazards h = Spawn(sector);
                h.OnEntityDied(new EntityDied(Body<Enemy>("Enemy").gameObject));
                Assert.IsTrue(h.gameObject.activeSelf, sector.ToString());
                h.OnEntityDied(new EntityDied(Body<CharacterController>("Player").gameObject));
                Assert.IsFalse(h.gameObject.activeSelf, sector.ToString());
            }
        }

        [Test]
        public void Bounty_KilledInTime_PaysOnce_ThenTheNextIsLitAfterTheGap()
        {
            RunState.Begin(1u);
            try
            {
                SectorHazards h = Spawn(SectorId.Velorum);
                AssertAllMaterialsLoaded(h);
                Body<CharacterController>("Player");
                Health a = Body<Enemy>("A"), b = Body<Enemy>("B");
                h.Tick(Rules.BountyStartDelay - 0.1f, Vector3.zero, targets);
                Assert.IsNull(h.BountyTarget);
                h.Tick(Rules.BountyStartDelay, Vector3.zero, targets);
                Health first = h.BountyTarget, other = first == a ? b : a;
                Assert.IsTrue(first == a || first == b, "an enemy, never the player");
                int shards = RunState.Shards;
                other.ApplyDamage(new DamageInfo(1000f, Vector3.zero, Vector3.up, null));
                Assert.AreEqual(shards, RunState.Shards, "only the lit enemy pays");
                first.ApplyDamage(new DamageInfo(1000f, Vector3.zero, Vector3.up, null));
                Assert.AreEqual(shards + Rules.BountyShards, RunState.Shards);

                Health c = Body<Enemy>("C");
                h.Tick(5f, Vector3.zero, targets);
                h.Tick(5f + Rules.BountyGap - 0.1f, Vector3.zero, targets);
                Assert.IsNull(h.BountyTarget);
                h.Tick(5f + Rules.BountyGap, Vector3.zero, targets);
                Assert.AreSame(c, h.BountyTarget);
            }
            finally { RunState.End(); }
        }

        [Test]
        public void Bounty_TimeOut_Enrages_AndPaysNothing()
        {
            RunState.Begin(1u);
            try
            {
                SectorHazards h = Spawn(SectorId.Velorum);
                Health e = Body<Enemy>("Enemy");
                h.Tick(Rules.BountyStartDelay, Vector3.zero, targets);
                h.Tick(Rules.BountyStartDelay + Rules.BountySeconds - 0.1f, Vector3.zero, targets);
                Assert.IsFalse(e.GetComponent<Enemy>().Enraged);
                h.Tick(Rules.BountyStartDelay + Rules.BountySeconds, Vector3.zero, targets);
                Assert.IsTrue(e.GetComponent<Enemy>().Enraged);
                Assert.AreEqual(Rules.HasteWindupScale, e.GetComponent<Enemy>().WindupScale);
                int shards = RunState.Shards;
                e.ApplyDamage(new DamageInfo(1000f, Vector3.zero, Vector3.up, null));
                Assert.AreEqual(shards, RunState.Shards);
            }
            finally { RunState.End(); }
        }

        [Test]
        public void Bounty_FailsafeKill_OrRoomOver_PaysNothing()
        {
            RunState.Begin(1u);
            try
            {
                SectorHazards h = Spawn(SectorId.Velorum);
                Health e = Body<Enemy>("Enemy");
                h.Tick(Rules.BountyStartDelay, Vector3.zero, targets);
                int shards = RunState.Shards;
                e.KillSilently();
                h.Tick(5f, Vector3.zero, targets);
                Assert.IsNull(h.BountyTarget);
                Health late = Body<Enemy>("Late");
                h.Tick(5f + Rules.BountyGap, Vector3.zero, targets);
                Assert.AreSame(late, h.BountyTarget);
                h.UnmarkBounty(); // what OnDisable runs (not raised in edit mode)
                late.ApplyDamage(new DamageInfo(1000f, Vector3.zero, Vector3.up, null));
                Assert.AreEqual(shards, RunState.Shards);
            }
            finally { RunState.End(); }
        }

        [Test]
        public void Chill_FillsAwayFromBraziers_DrainsBesideOne_BitesWhenFull()
        {
            float c = Rules.Chill(0f, Rules.ChillFill * 0.5f, false, out bool bite);
            Assert.AreEqual(0.5f, c, 1e-4f);
            Assert.IsFalse(bite);
            Assert.AreEqual(0f, Rules.Chill(0.5f, 10f, true, out bite), "never below zero");
            Assert.IsFalse(bite);
            Assert.AreEqual(0.5f - Rules.ChillWarmRate, Rules.Chill(0.5f, 1f, true, out _), 1e-4f);
            Assert.AreEqual(0f, Rules.Chill(0.99f, 1f, false, out bite), "full empties");
            Assert.IsTrue(bite);
            Assert.Less(Rules.ChillWarnAt, 1f);
        }

        [Test]
        public void Cold_FarFromBraziers_WarnsOnce_ThenBitesThePlayerOnly()
        {
            SectorHazards h = Spawn(SectorId.IronDojo);
            AssertAllMaterialsLoaded(h);
            Health player = Body<CharacterController>("Player");
            Health enemy = Body<Enemy>("Enemy");
            var head = new Vector3(0f, 1.6f, 0f); // centre: braziers stand in the corners
            for (int i = 0; i < 2; i++) Assert.Greater(Vector3.Distance(head, h.Centre(i)), Rules.BrazierRadius + 1.6f);
            int warns = 0;
            System.Action<HazardCaught> count = _ => warns++;
            EventBus.Subscribe(count);
            try
            {
                float t = 0f;
                for (; t < Rules.ChillFill - 0.2f; t += 0.1f) h.Tick(t, head, targets);
                Assert.AreEqual(1, warns, "one tick when the chill gets high");
                Assert.AreEqual(100f, player.Current);
                for (; t < Rules.ChillFill + 0.3f; t += 0.1f) h.Tick(t, head, targets);
                Assert.AreEqual(100f - Rules.ChillDamage, player.Current);
                Assert.AreEqual(100f, enemy.Current);
                Assert.Less(h.ChillLevel, 0.1f, "starts over after the bite");
            }
            finally { EventBus.Unsubscribe(count); }
        }

        [Test]
        public void Fuse_CueThenHitThenSpent()
        {
            Assert.AreEqual(VentPhase.Warn, Rules.Fuse(0f, 2f, 0.5f));
            Assert.AreEqual(VentPhase.Warn, Rules.Fuse(1.99f, 2f, 0.5f));
            Assert.AreEqual(VentPhase.Burst, Rules.Fuse(2f, 2f, 0.5f));
            Assert.AreEqual(VentPhase.Idle, Rules.Fuse(2.5f, 2f, 0.5f));
        }

        [Test]
        public void Bones_SnapUp2sAfterADeath_HittingPlayerAndEnemiesOnce()
        {
            SectorHazards h = Spawn(SectorId.BoneCanyon);
            AssertAllMaterialsLoaded(h);
            Health player = Body<CharacterController>("Player");
            Health enemy = Body<Enemy>("Enemy");
            var spot = new Vector3(1f, 0f, -1f);
            enemy.transform.position = spot + new Vector3(0.5f, 0f, 0f);
            Vector3 head = spot + new Vector3(-0.5f, 1.6f, 0f);

            h.Tick(0f, head, targets);
            h.OnEnemyDied(spot);
            for (float t = 0.1f; t < Rules.BoneDelay - 0.05f; t += 0.1f) h.Tick(t, head, targets);
            Assert.AreEqual(100f, player.Current, "only the mark for 2 s");
            Assert.AreEqual(100f, enemy.Current);
            for (float t = Rules.BoneDelay; t < Rules.BoneDelay + Rules.BoneShow + 0.2f; t += 0.05f) h.Tick(t, head, targets);
            Assert.AreEqual(100f - Rules.BoneDamage, player.Current);
            Assert.AreEqual(100f - Rules.BoneDamage, enemy.Current);
            Assert.AreEqual(0, h.LiveBoneSites, "spent after the ribs show");
        }

        [Test]
        public void Bones_PoolIsCapped_AndMissesOutsideTheRadius()
        {
            SectorHazards h = Spawn(SectorId.BoneCanyon);
            Health player = Body<CharacterController>("Player");
            for (int i = 0; i <= Rules.BoneSites; i++) h.OnEnemyDied(new Vector3(-2f, 0f, i * 0.1f));
            Assert.AreEqual(Rules.BoneSites, h.LiveBoneSites);
            var head = new Vector3(-2f + Rules.BoneRadius + 0.2f, 1.6f, 0f);
            for (float t = 0f; t < 4f; t += 0.05f) h.Tick(t, head, targets);
            Assert.AreEqual(100f, player.Current);
        }

        [Test]
        public void Crystals_StrikeLightsTheFuse_BlastHitsEveryoneNear_ThenRegrows()
        {
            SectorHazards h = Spawn(SectorId.NinefoldMines);
            AssertAllMaterialsLoaded(h);
            Assert.AreEqual(Rules.CrystalCount, h.GetComponentsInChildren<BoxCollider>(true).Length, "primitive colliders only");
            Health player = Body<CharacterController>("Player");
            Health near = Body<Enemy>("Near"), far = Body<Enemy>("Far");
            Vector3 c = h.Centre(0);
            near.transform.position = c + new Vector3(1.2f, 0f, 0f);
            far.transform.position = c + new Vector3(Rules.CrystalBlastRadius + 0.5f, 0f, 0f);
            Vector3 head = c + new Vector3(0f, 1.6f, -1f);

            h.Tick(0f, head, targets);
            h.OnSwordHit(c + new Vector3(0.6f, 2f, 0f)); // over the top: not a strike
            h.OnSwordHit(c + new Vector3(3f, 0.8f, 0f)); // nowhere near
            Assert.IsTrue(h.CrystalIntact(0));
            h.OnSwordHit(c + new Vector3(0.15f, 0.8f, 0.1f));
            Assert.IsFalse(h.CrystalIntact(0));

            for (float t = 0.1f; t < Rules.CrystalFuse - 0.05f; t += 0.05f) h.Tick(t, head, targets);
            Assert.AreEqual(100f, player.Current, "a beat before it blows");
            float end = Rules.CrystalFuse + Rules.CrystalFlash + 0.2f;
            for (float t = Rules.CrystalFuse; t < end; t += 0.05f) h.Tick(t, head, targets);
            Assert.AreEqual(100f - Rules.CrystalDamage, player.Current);
            Assert.AreEqual(100f - Rules.CrystalDamage, near.Current);
            Assert.AreEqual(100f, far.Current);
            Assert.IsTrue(h.CrystalIntact(1), "the others stay");

            h.Tick(Rules.CrystalFuse + Rules.CrystalFlash + Rules.CrystalRegrow + 0.1f, head, targets);
            Assert.IsTrue(h.CrystalIntact(0), "grown back");
            Assert.AreEqual(100f - Rules.CrystalDamage, player.Current);
        }

        [Test]
        public void Cold_BesideABrazier_NeverBites()
        {
            SectorHazards h = Spawn(SectorId.IronDojo);
            Health player = Body<CharacterController>("Player");
            Vector3 head = h.Centre(0) + new Vector3(Rules.BrazierRadius * 0.7f, 1.6f, 0f);
            for (float t = 0f; t < Rules.ChillFill * 3f; t += 0.1f) h.Tick(t, head, targets);
            Assert.AreEqual(100f, player.Current);
            Assert.AreEqual(0f, h.ChillLevel);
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

        /// <summary>N0-5: a crystal cluster, not a block, and it stays about where the solid part and the blast mark say it is.</summary>
        [Test]
        public void Crystal_StandsOnTheFloorAroundItsSolidPart()
        {
            var scale = new Vector3(0.35f, 1.1f, 0.35f);
            Bounds b = SectorHazards.CrystalMesh(scale).bounds;
            Vector3 min = Vector3.Scale(b.min, scale), max = Vector3.Scale(b.max, scale);
            Assert.AreEqual(-0.55f, min.y, 0.06f, "foot on the floor");
            Assert.That(max.y, Is.InRange(0.55f, 0.7f));
            Assert.Less(Mathf.Max(-min.x, -min.z, max.x, max.z), 0.4f, "sticks out past what the blade can hit");
        }
    }
}
