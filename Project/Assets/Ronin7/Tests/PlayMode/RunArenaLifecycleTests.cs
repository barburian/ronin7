using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ronin7.Tests.PlayMode
{
    /// <summary>
    /// PlayMode lifecycle harness for <see cref="RunArenaController"/> (A5.8, P2-06/P2-07): telegraphed
    /// waves (10+ queued in waves of &lt;= 3, each wave activates after the spawn delay, the next releases once
    /// at most 1 is alive, never more than the cap live, all dead clears the room and publishes <see cref="RoomCleared"/> exactly
    /// once) and the null-prefab-table soft-lock
    /// guard (A5.1 — the node must still clear rather than trap the player).
    /// </summary>
    public class RunArenaLifecycleTests
    {
        private readonly List<GameObject> _spawned = new();
        private readonly List<Object> _created = new();
        private DifficultyMode _priorDifficulty;

        /// <summary>R13 (9dab72c): RunState.Begin locks MetaProgression.SelectedDifficulty, which defaults to Easy
        /// (-1 enemy per Combat room) for a save with no runs. Pin Normal so room sizes are the RunScaling counts.</summary>
        [SetUp]
        public void SetUp()
        {
            _priorDifficulty = MetaProgression.SelectedDifficulty;
            MetaProgression.SelectDifficulty(DifficultyMode.Normal);
        }

        [TearDown]
        public void TearDown()
        {
            MetaProgression.SelectDifficulty(_priorDifficulty);
            foreach (var go in _spawned)
                if (go != null) Object.Destroy(go);
            _spawned.Clear();

            foreach (var obj in _created)
                if (obj != null) Object.DestroyImmediate(obj);
            _created.Clear();

            RunState.Reset();
            EventBus.Clear();
        }

        // ---- Test fixture builders ----

        private void AddMainCamera()
        {
            var camGo = new GameObject("Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>();
            _spawned.Add(camGo);
        }

        private EnemyDefinition MakeDefinition()
        {
            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            def.maxHealth = 50f;
            def.damage = 5f;
            _created.Add(def);
            return def;
        }

        /// <summary>A minimal but real spawnable-enemy source: Health + Enemy with weapon/bladeTip
        /// wired via reflection (both are private/protected serialized fields with no public setter —
        /// mirrors this suite's established KatanaHolsterTests/PostureMeterTests convention for
        /// injecting refs before Awake runs). Created inactive, mirroring A3.1's "prefab root baked
        /// inactive" contract so Awake only fires once <see cref="RunArenaController"/> activates a
        /// clone of it.</summary>
        private GameObject BuildEnemyPrefabSource(string name)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            _spawned.Add(go);

            go.AddComponent<Health>();

            var weapon = new GameObject("Weapon").transform;
            weapon.SetParent(go.transform, false);
            var bladeTip = new GameObject("BladeTip").transform;
            bladeTip.SetParent(weapon, false);

            var enemy = go.AddComponent<Enemy>();
            typeof(MeleeAttacker).GetField("weapon", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(enemy, weapon);
            typeof(Enemy).GetField("bladeTip", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(enemy, bladeTip);

            return go;
        }

        private ArenaRoomLibrary MakeEmptyRoomLibrary()
        {
            var library = ScriptableObject.CreateInstance<ArenaRoomLibrary>();
            library.biomes = new ArenaRoomLibrary.Biome[0]; // ForSector -> null -> greybox, no props, no rng draws
            var surface = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default")); // ArenaGeometryBuilder logs an error without one
            library.surfaceMaterial = surface;
            _created.Add(surface);
            _created.Add(library);
            return library;
        }

        private RunArenaController CreateController(ArenaRoomLibrary roomLibrary, EnemySpawnTable spawnTable)
        {
            var arenaGo = new GameObject("RunArena");
            arenaGo.SetActive(false); // inject fields before Awake/Start run
            _spawned.Add(arenaGo);

            var controller = arenaGo.AddComponent<RunArenaController>();
            var type = typeof(RunArenaController);
            type.GetField("roomLibrary", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(controller, roomLibrary);
            type.GetField("spawnTable", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(controller, spawnTable);

            arenaGo.SetActive(true); // Awake runs now; Start runs next frame
            return controller;
        }

        // ---- Tests ----

        [UnityTest]
        public IEnumerator TenPlusQueued_TelegraphedWavesNeverExceedConcurrencyCap_AllDeadClearsRoom()
        {
            AddMainCamera();

            // Combat rooms are 10 + 1 per sector (RunScaling.EnemyCount); pick seed 1's first sector-2 Combat node (12).
            RunState.Begin(1);
            int target = -1, total = 0;
            for (int id = 0; id < RunState.Map.Count && target < 0; id++)
            {
                RunNode n = RunState.Map[id];
                if (n.Sector != 2 || n.Kind != RoomKind.Combat) continue;
                RunRng probe = RunRng.ForNode(1, id);
                total = RunScaling.EnemyCount(n.Depth, n.Kind, ref probe);
                target = id;
            }
            Assert.GreaterOrEqual(target, 0, "seed 1 has no sector-2 Combat node");
            Assert.GreaterOrEqual(total, 10, "Combat rooms are at least 10 enemies");
            var walk = RunState.Graph.PathTo(target);
            for (int i = 1; i < walk.Count; i++) RunState.Advance(walk[i]);
            Assert.AreEqual(target, RunState.NodeIndex);
            Assert.AreEqual(RoomKind.Combat, RunState.CurrentNode.Kind);

            var table = ScriptableObject.CreateInstance<EnemySpawnTable>();
            _created.Add(table);
            table.trash = new[]
            {
                new EnemySpawnTable.Entry
                {
                    prefab = BuildEnemyPrefabSource("EnemyPrefab"),
                    definition = MakeDefinition(),
                    weight = 10,
                    minDepth = 0,
                    eliteOnly = false,
                },
            };

            int roomClearedCount = 0;
            System.Action<RoomCleared> onCleared = _ => roomClearedCount++;
            EventBus.Subscribe(onCleared);

            RunArenaController controller = CreateController(MakeEmptyRoomLibrary(), table);
            yield return null; // Start() runs

            Health[] all = controller.GetComponentsInChildren<Health>(true);
            Assert.AreEqual(total, all.Length, "Expected every enemy instantiated up front (queued + pending).");

            int Live() => System.Array.FindAll(all, h => h.gameObject.activeSelf && h.IsAlive).Length;
            void Kill(Health h) => h.ApplyDamage(new DamageInfo(9999f, Vector3.zero, Vector3.forward, null));

            // P2-06: the first wave telegraphs before activating.
            Assert.AreEqual(0, controller.GetComponentsInChildren<Health>(false).Length, "Wave 1 must still be telegraphing on the first frame.");
            yield return new WaitForSeconds(1.4f); // > RunArenaController.SpawnDelay (1.2 s)

            // P2-07: waves of 3.
            Assert.AreEqual(3, Live(), "Wave 1 = 3 enemies.");
            Assert.IsFalse(controller.IsCleared);

            // Two alive after one kill: the next wave is not due yet.
            Kill(System.Array.Find(all, h => h.gameObject.activeSelf && h.IsAlive));
            yield return new WaitForSeconds(1.4f);
            Assert.AreEqual(2, Live(), "Wave 2 must not release while 2 enemies are alive.");

            // One alive after the second kill: wave 2 (3 enemies) telegraphs, then activates.
            Kill(System.Array.Find(all, h => h.gameObject.activeSelf && h.IsAlive));
            Assert.IsFalse(controller.IsCleared, "Wave 2 is pending.");
            yield return new WaitForSeconds(1.4f);
            Assert.AreEqual(4, Live(), "1 survivor + wave 2's 3 enemies = the concurrency cap.");

            // Drip the rest: kill one live enemy at a time; live count must never exceed the cap.
            int maxLive = Live();
            for (int guard = 0; guard < total * 3 && !controller.IsCleared; guard++)
            {
                Health victim = System.Array.Find(all, h => h.gameObject.activeSelf && h.IsAlive);
                if (victim != null) Kill(victim);
                yield return new WaitForSeconds(1.4f);
                maxLive = Mathf.Max(maxLive, Live());
            }

            Assert.LessOrEqual(maxLive, RunScaling.MaxConcurrentEnemies, "Never more than the cap live at once.");
            Assert.IsTrue(controller.IsCleared, $"All {total} enemies are dead — the room must be cleared.");
            Assert.AreEqual(1, roomClearedCount, "RoomCleared must publish exactly once.");

            EventBus.Unsubscribe(onCleared);
        }

        [UnityTest]
        public IEnumerator CombatNode_AllNullPrefabTrashEntries_StillClearsInsteadOfSoftLocking()
        {
            AddMainCamera();

            // Seed 2026, node 0 is Combat (A2.5 golden vector: "C C E F B ..." — index 0 is 'C').
            RunState.Begin(2026);
            Assert.AreEqual(RoomKind.Combat, RunState.CurrentNode.Kind);

            var table = ScriptableObject.CreateInstance<EnemySpawnTable>();
            _created.Add(table);
            table.trash = new[]
            {
                new EnemySpawnTable.Entry { prefab = null, definition = MakeDefinition(), weight = 10 },
                new EnemySpawnTable.Entry { prefab = null, definition = MakeDefinition(), weight = 10 },
            };

            int roomClearedCount = 0;
            System.Action<RoomCleared> onCleared = _ => roomClearedCount++;
            EventBus.Subscribe(onCleared);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("composed/spawned zero enemies"));
            RunArenaController controller = CreateController(MakeEmptyRoomLibrary(), table);
            yield return null; // Start() runs

            Assert.IsTrue(controller.IsCleared, "A Combat node with only null-prefab entries must still clear, not soft-lock.");
            Assert.AreEqual(1, roomClearedCount);

            EventBus.Unsubscribe(onCleared);
        }

        /// <summary>P3-07: a two-phase boss. Lethal damage in phase 1 swaps to phase 2 (no death), the arena
        /// releases the pre-instantiated adds through the capped wave path, and the final death destroys
        /// every runtime phase clone (A5.7) and clears the room.</summary>
        [UnityTest]
        public IEnumerator BossNode_PhaseChangeReleasesAdds_DeathDestroysPhaseClones()
        {
            AddMainCamera();

            RunState.Begin(1);
            int target = -1;
            for (int id = 0; id < RunState.Map.Count && target < 0; id++)
                if (RunState.Map[id].Kind == RoomKind.Boss) target = id;
            Assert.GreaterOrEqual(target, 0, "seed 1 has no Boss node");
            var walk = RunState.Graph.PathTo(target);
            for (int i = 1; i < walk.Count; i++) RunState.Advance(walk[i]);
            int sector = RunState.CurrentNode.Sector;

            var table = ScriptableObject.CreateInstance<EnemySpawnTable>();
            _created.Add(table);
            table.trash = new[]
            {
                new EnemySpawnTable.Entry { prefab = BuildEnemyPrefabSource("AddPrefab"), definition = MakeDefinition(), weight = 10 },
            };
            table.bosses = new[]
            {
                new EnemySpawnTable.BossEntry
                {
                    prefab = BuildEnemyPrefabSource("BossPrefab"), definition = MakeDefinition(), sector = sector,
                    phases = new[] { MakeDefinition() }, addEntry = 0, addCount = 2, shooterEntry = 0,
                },
            };

            int roomClearedCount = 0;
            System.Action<RoomCleared> onCleared = _ => roomClearedCount++;
            EventBus.Subscribe(onCleared);

            RunArenaController controller = CreateController(MakeEmptyRoomLibrary(), table);
            yield return null; // Start(): boss + first shooters queued, the rest reserved, all inactive
            int s = RunScaling.BossShooters(sector);

            Health[] all = controller.GetComponentsInChildren<Health>(true);
            Assert.AreEqual(1 + 3 * s + 2, all.Length, "boss, shooters for the start and both phase changes, 2 adds");
            int ActiveAlive() => System.Array.FindAll(all, h => h != null && h.gameObject.activeSelf && h.IsAlive).Length;
            void Kill(Health h) => h.ApplyDamage(new DamageInfo(9999f, Vector3.zero, Vector3.forward, null));

            yield return new WaitForSeconds(1.4f);
            Assert.AreEqual(1 + s, ActiveAlive(), "the boss and its first shooters; the rest wait for the phase changes");
            Health boss = System.Array.Find(all, h => h.gameObject.activeSelf && h.name.StartsWith("BossPrefab"));
            FieldInfo defField = typeof(Enemy).GetField("definition", BindingFlags.NonPublic | BindingFlags.Instance);
            var phase1 = (EnemyDefinition)defField.GetValue(boss.GetComponent<Enemy>());
            Assert.AreEqual(RunScaling.BossTargetHealth(sector) / 3f, boss.Max, 1e-3f, "two authored phases become three equal acts");

            Kill(boss);
            Assert.IsTrue(boss.IsAlive, "phase 1 'death' advances to phase 2");
            var phase2 = (EnemyDefinition)defField.GetValue(boss.GetComponent<Enemy>());
            Assert.AreNotSame(phase1, phase2);

            yield return new WaitForSeconds(1.4f);
            Assert.AreEqual(RunScaling.MaxConcurrentEnemies, ActiveAlive(), "adds fill the room up to the cap");
            Assert.LessOrEqual(ActiveAlive(), RunScaling.MaxConcurrentEnemies);

            Kill(boss);
            Assert.IsTrue(boss.IsAlive, "the second act ends in a third");
            Kill(boss);
            Assert.IsFalse(boss.IsAlive);
            Assert.IsFalse(controller.IsCleared, "adds on the floor still fight");
            yield return new WaitForSeconds(1.4f);
            Assert.AreEqual(RunScaling.MaxConcurrentEnemies - 1, ActiveAlive(), "nobody new comes once the boss is dead");
            foreach (Health h in all) if (h != null && h.gameObject.activeSelf && h.IsAlive) Kill(h);
            Assert.IsTrue(controller.IsCleared);
            Assert.AreEqual(1, roomClearedCount);

            yield return null; // Object.Destroy is end-of-frame
            Assert.IsTrue(phase1 == null && phase2 == null, "every runtime phase clone is destroyed with the boss (A5.7)");

            EventBus.Unsubscribe(onCleared);
        }

        /// <summary>The v0.9.0 soft-lock: a seeded full room, kills alternating between plain blows and lethal
        /// posture breaks (the bonus lands from inside Damaged), reaches RoomCleared with one EntityDied per enemy.</summary>
        [UnityTest]
        public IEnumerator FullRoom_MixedNormalAndPostureBreakKills_ClearsWithOneDeathEach()
        {
            AddMainCamera();
            RunState.Begin(2026); // node 0 is Combat (A2.5 golden vector)
            Assert.AreEqual(RoomKind.Combat, RunState.CurrentNode.Kind);

            GameObject prefab = BuildEnemyPrefabSource("PostureEnemy");
            prefab.AddComponent<PostureMeter>();
            EnemyDefinition def = MakeDefinition();
            def.postureMaxFraction = 0.01f;
            def.postureBreakBonusFraction = 5f; // any break is lethal
            var table = ScriptableObject.CreateInstance<EnemySpawnTable>();
            _created.Add(table);
            table.trash = new[] { new EnemySpawnTable.Entry { prefab = prefab, definition = def, weight = 10 } };

            int cleared = 0, deaths = 0;
            System.Action<RoomCleared> onCleared = _ => cleared++;
            System.Action<EntityDied> onDied = _ => deaths++;
            EventBus.Subscribe(onCleared);
            EventBus.Subscribe(onDied);

            RunArenaController controller = CreateController(MakeEmptyRoomLibrary(), table);
            yield return null; // Start() runs
            Health[] all = controller.GetComponentsInChildren<Health>(true);
            Assert.GreaterOrEqual(all.Length, 10);

            bool postureKill = false;
            for (int guard = 0; guard < all.Length * 3 && !controller.IsCleared; guard++)
            {
                yield return new WaitForSeconds(1.3f); // > SpawnDelay
                foreach (Health h in all)
                {
                    if (!h.gameObject.activeSelf || !h.IsAlive) continue;
                    h.ApplyDamage(new DamageInfo(postureKill ? 1f : 9999f, Vector3.zero, Vector3.forward, null));
                    Assert.IsFalse(h.IsAlive, postureKill ? "the posture break must be lethal" : "plain blow");
                    postureKill = !postureKill;
                }
            }

            Assert.IsTrue(controller.IsCleared, $"All {all.Length} enemies are dead: the room must clear.");
            Assert.AreEqual(1, cleared);
            Assert.AreEqual(all.Length, deaths, "One EntityDied per enemy.");

            EventBus.Unsubscribe(onCleared);
            EventBus.Unsubscribe(onDied);
        }

        /// <summary>P13-09 Bone Caller: a killed regular raised back (Respawn + <see cref="BoneCaller.Raised"/>, as FinishRaise does)
        /// counts as alive again. Its second death balances the raise: the room holds while it stands, then clears exactly once.</summary>
        [UnityTest]
        public IEnumerator RaisedEnemy_HoldsTheClearUntilKilledAgain_ClearsOnce()
        {
            AddMainCamera();
            RunState.Begin(2026);
            var table = ScriptableObject.CreateInstance<EnemySpawnTable>();
            _created.Add(table);
            table.trash = new[] { new EnemySpawnTable.Entry { prefab = BuildEnemyPrefabSource("RaiseEnemy"), definition = MakeDefinition(), weight = 10 } };

            int cleared = 0;
            System.Action<RoomCleared> onCleared = _ => cleared++;
            EventBus.Subscribe(onCleared);
            RunArenaController controller = CreateController(MakeEmptyRoomLibrary(), table);
            yield return null;
            Health[] all = controller.GetComponentsInChildren<Health>(true);
            void Kill(Health h) => h.ApplyDamage(new DamageInfo(9999f, Vector3.zero, Vector3.forward, null));

            yield return new WaitForSeconds(1.3f); // first wave live
            Health raised = System.Array.Find(all, h => h.gameObject.activeSelf && h.IsAlive);
            Assert.IsNotNull(raised);
            Kill(raised);
            Assert.IsFalse(controller.IsCleared);
            raised.GetComponent<Enemy>().Respawn(raised.transform.position);
            var raise = (System.Action<Health>)typeof(BoneCaller).GetField("Raised", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Assert.IsNotNull(raise, "the arena subscribes to BoneCaller.Raised");
            raise(raised);
            Assert.IsTrue(raised.IsAlive);

            // Track kills: a queued/pending enemy has not run Awake yet, so its IsAlive reads false before it ever spawns.
            var killed = new System.Collections.Generic.HashSet<Health> { raised };
            for (int guard = 0; guard < all.Length * 3 && killed.Count < all.Length; guard++)
            {
                yield return new WaitForSeconds(1.3f);
                foreach (Health h in all) if (!killed.Contains(h) && h.gameObject.activeSelf && h.IsAlive) { Kill(h); killed.Add(h); }
            }
            Assert.AreEqual(all.Length, killed.Count, "every other enemy spawned and was killed");
            Assert.IsFalse(controller.IsCleared, "the raised enemy still stands: no early clear");
            Assert.AreEqual(0, cleared);

            Kill(raised);
            yield return null;
            Assert.IsTrue(controller.IsCleared, "the raised enemy's second death must clear the room (no soft-lock)");
            Assert.AreEqual(1, cleared, "RoomCleared exactly once");
            EventBus.Unsubscribe(onCleared);
        }
    }
}
