using System;
using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace Ronin7.World
{
    /// <summary>
    /// Scene component on the RunArena scene root. In <see cref="Start"/>: builds the room shell
    /// and instantiates the node's full enemy wave (all inactive, A5.5), then drip-activates up to
    /// <see cref="RunScaling.MaxConcurrentEnemies"/> at once — in waves of &lt;= 3 (P2-07), the next
    /// when &lt;= 1 is alive — so the arena is never assembled or expanded mid-gameplay. Tracks alive enemies purely via each activated
    /// enemy's <see cref="Health.Died"/> (subscribe on activation, never a per-frame scan). Raises
    /// <see cref="Cleared"/> and publishes <see cref="RoomCleared"/> once the node's total is
    /// exhausted and no enemy remains alive; a Forge/Treasure node (zero enemies) clears immediately.
    /// </summary>
    public class RunArenaController : MonoBehaviour
    {
        [SerializeField] private ArenaRoomLibrary roomLibrary;
        [SerializeField] private EnemySpawnTable spawnTable;
        /// <summary>Debug override (m); applies only when &gt; 0. Otherwise <see cref="RunScaling.ArenaHalfExtent"/> by node kind (P2-05).</summary>
        [SerializeField] private float arenaHalfExtent;
        private float halfExtent;
        [SerializeField] private Transform playerSpawn;

        public event Action Cleared;
        public bool IsCleared { get; private set; }

        /// <summary>One instantiated-but-not-yet-activated enemy, paired with its scaled runtime
        /// <see cref="EnemyDefinition"/> clone so it can be destroyed alongside the enemy on death
        /// (A5.7). A plain list, not a <c>Dictionary&lt;Health,...&gt;</c> keyed for later removal —
        /// A5.6 found that Unity's fake-null equality breaks that removal pattern; here entries are
        /// only ever taken from the front, never looked up by key.</summary>
        private readonly struct QueuedEnemy
        {
            public readonly Health Health;
            public readonly EnemyDefinition Definition;
            /// <summary>P3-06: elite carries the Volatile affix (death ring + blast).</summary>
            public readonly bool Volatile;
            /// <summary>P3-07: the boss's later-phase runtime clones (null for everything else).</summary>
            public readonly EnemyDefinition[] Phases;
            public QueuedEnemy(Health health, EnemyDefinition definition, bool isVolatile = false, EnemyDefinition[] phases = null)
            { Health = health; Definition = definition; Volatile = isVolatile; Phases = phases; }
        }

        // P3-07: the boss, its adds (instantiated inactive in Start like every other enemy — A5.5: never
        // Instantiate inside the blade-contact frame that triggers the phase change) and its north-wall bar.
        private Health boss;
        private readonly Queue<List<QueuedEnemy>> reservedAdds = new(); // one group per boss phase change
        private bool bossDown; // not IsAlive: that is false while a phase change is running
        private float[] bossPhaseHealth; // scaled HP per phase, in order
        private int bossPhase;
        private Transform bossBarFill;
        private float bossBarShown = -1f;
        private const float BossBarWidth = 6f, BossBarHeight = 0.2f, BossBarY = 3.7f;

        private readonly List<QueuedEnemy> queued = new();
        private int rangedThisRoom; // P8-02c: ranged kits rolled so far this room (cap EnemySpawnTable.MaxRangedPerRoom)
        private int aliveCount;
        /// <summary>BUG-48: set once Start has built the ledger; gates the <see cref="Update"/> stray re-check.</summary>
        private bool ledgerReady, strayWarned;
        private float strayHeldSince;
        private const int WaveSize = 3;
        private List<int> waves = new();
        private int nextWave;

        /// <summary>Margin (m) past the arena wall, and the floor depth, beyond which an enemy is lost.</summary>
        private const float OutOfArenaMargin = 0.5f;
        private const float StrayGraceSeconds = 5f;
        private const float OutOfArenaFloorY = -2f;
        private int currentNodeIndex;

        // P2-06: dequeued-but-not-yet-active enemies (telegraph showing). Scaled time (Time.time) on
        // purpose: TimeScaleArbiter slow-mo (hit-stop, Overdrive) and pause stretch/suspend the delay
        // together with the enemy AI and animation it gates, so a spawn never "lands" mid-freeze.
        private struct PendingSpawn { public QueuedEnemy Entry; public float StartTime; public int Disc; }
        private readonly List<PendingSpawn> pending = new();
        private readonly HashSet<EnemyDefinition> deadClones = new(); // P13-09: kept until the clear so a Bone Caller can raise the body
        private readonly List<Vector3> pendingSpots = new(4); // reused: telegraphing spots a new spawn keeps clear of
        private const float SpawnDelay = 1.2f, CoverSpawnGap = 0.6f;
        private const int DiscPoolSize = 4; // <= 3 telegraphs at once: a wave is <= 3 and the next waits on pending
        private Renderer[] discs;
        private int placedCount;
        private uint runSeed;

        // P2-04 exit gates: node ids behind each raised arch (null = no gates up) and the gate the
        // head was in last frame, so only stepping/teleporting INTO an arch picks it.
        private int[] gateChoices;
        private SectorId[] gateSectors; // P13-02: the sector behind each arch after a Boss, else null
        private GameObject gatesRoot;
        private int lastGate = -1;
        private int gateWall; // quarter turns from north
        private Renderer[] doorways;
        private readonly List<RoomKind> gateKinds = new(3);

        private void OnEnable()
        {
            EventBus.Subscribe<PathChoiceOffered>(OnPathChoiceOffered);
            EventBus.Subscribe<BossPhaseChanged>(OnBossPhaseChanged);
            BoneCaller.Raised += OnEnemyRaised;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PathChoiceOffered>(OnPathChoiceOffered);
            EventBus.Unsubscribe<BossPhaseChanged>(OnBossPhaseChanged);
            BoneCaller.Raised -= OnEnemyRaised;
        }

        /// <summary>P13-09: a raised body counts as alive again. Its activation-time Died handler is still subscribed, so its
        /// second death balances this.</summary>
        private void OnEnemyRaised(Health health)
        {
            if (IsCleared || health == null || !health.transform.IsChildOf(transform)) return;
            aliveCount++;
            EventBus.Publish(new EnemyActivated(health.gameObject)); // reverse dissolve, like a fresh spawn
            EventBus.Publish(new RoomProgress(Remaining));
        }

        private void OnDestroy() => DestroyDeadClones();

        private void DestroyDeadClones()
        {
            foreach (EnemyDefinition d in deadClones) if (d != null) Destroy(d);
            deadClones.Clear();
        }

        /// <summary>P3-07: every phase change releases its group of adds.</summary>
        private void OnBossPhaseChanged(BossPhaseChanged e)
        {
            if (boss == null || e.Boss != boss.gameObject) return;
            bossPhase = e.Phase;
            SpawnAdds();
        }

        /// <summary>P3-07: moves this phase's pre-instantiated adds into the queue and releases them
        /// via <see cref="ReleaseWaves"/> → <see cref="ActivateFront"/>, so the
        /// <see cref="RunScaling.MaxConcurrentEnemies"/> cap, telegraphs and clear logic all apply.</summary>
        private void SpawnAdds()
        {
            if (reservedAdds.Count == 0) return;
            List<QueuedEnemy> adds = reservedAdds.Dequeue();
            queued.AddRange(adds);
            foreach (QueuedEnemy _ in adds) waves.Add(1);
            ReleaseWaves();
            EventBus.Publish(new RoomProgress(Remaining));
        }

        /// <summary>Boss fight: adds come one by one whenever there is room under the cap, so shooters are always about.
        /// Any other room (or after the boss): the next wave once at most one enemy is left.</summary>
        private void ReleaseWaves()
        {
            if (boss != null && !bossDown)
                while (nextWave < waves.Count && ReleaseCount(aliveCount + pending.Count, queued.Count, RunScaling.MaxConcurrentEnemies) >= waves[nextWave]) ActivateNextWave();
            else if (WaveDue(aliveCount, pending.Count, waves.Count - nextWave)) ActivateNextWave();
        }

        /// <summary>The boss is dead: whoever is on the floor still fights, nobody new comes.</summary>
        private void DropWaitingAdds()
        {
            foreach (QueuedEnemy q in queued)
            {
                if (q.Definition != null) deadClones.Add(q.Definition);
                if (q.Health != null) Destroy(q.Health.gameObject);
            }
            queued.Clear();
            nextWave = waves.Count;
        }

        /// <summary>P2-04: raise one arch per choice on the wall the player faces (after the reward is resolved).</summary>
        private void OnPathChoiceOffered(PathChoiceOffered offer)
        {
            if (offer.Choices == null || offer.Choices.Length == 0 || RunState.Map == null) return;
            if (gatesRoot != null) Destroy(gatesRoot);
            gateKinds.Clear();
            foreach (int id in offer.Choices) gateKinds.Add(RunState.Map[id].Kind);
            if (halfExtent <= 0f) halfExtent = arenaHalfExtent > 0f ? arenaHalfExtent : RunScaling.ArenaHalfExtent(RunState.CurrentNode.Kind);
            GetHeadLocal(out Vector2 head, out Vector2 fwd);
            gateWall = ArenaGeometryBuilder.PickGateWall(head, fwd, halfExtent,
                w => ArenaGeometryBuilder.GateWallClear(transform, gateKinds.Count, halfExtent, w));
            gatesRoot = ArenaGeometryBuilder.BuildExitGates(transform, gateKinds, halfExtent,
                roomLibrary != null ? roomLibrary.surfaceMaterial : null, offer.Sectors, gateWall);
            gateChoices = offer.Choices;
            gateSectors = offer.Sectors;
            doorways = new Renderer[gateKinds.Count];
            for (int i = 0; i < doorways.Length; i++) doorways[i] = gatesRoot.transform.GetChild(i).Find("Doorway").GetComponent<Renderer>();
            lastGate = ArenaGeometryBuilder.GateIndexAt(head, gateChoices.Length, halfExtent, gateWall);
        }

        /// <summary>Head-in-arch poll (no allocation). Fires <see cref="PathChosen"/> once.</summary>
        private void PollGates()
        {
            GetHeadLocal(out Vector2 head, out _);
            for (int i = 0; i < doorways.Length; i++)
            {
                Vector3 door = transform.InverseTransformPoint(doorways[i].transform.position);
                Color c = gateSectors != null ? SectorText.Color(gateSectors[i]) : RoomKindText.Color(gateKinds[i]);
                RendererTint.Apply(doorways[i], c * ArenaGeometryBuilder.DoorwayGlow(Vector2.Distance(head, new Vector2(door.x, door.z))));
            }
            int gate = ArenaGeometryBuilder.GateIndexAt(head, gateChoices.Length, halfExtent, gateWall);
            if (gate >= 0 && gate != lastGate)
            {
                int id = gateChoices[gate];
                gateChoices = null;
                EventBus.Publish(new PathChosen(id, gateSectors != null ? gateSectors[gate] : (SectorId?)null));
                return;
            }
            lastGate = gate;
        }

        private void Start()
        {
            if (roomLibrary == null)
            {
                Debug.LogError("[RunArenaController] No ArenaRoomLibrary assigned.", this);
                return;
            }
            if (spawnTable == null)
            {
                Debug.LogError("[RunArenaController] No EnemySpawnTable assigned.", this);
                return;
            }
            if (!RunState.InRun)
            {
                Debug.LogError("[RunArenaController] Started outside an active run (RunState.InRun is false).", this);
                return;
            }

            var cam = Camera.main;
            if (cam != null)
                Debug.Log($"[RunArena] Rig world y={cam.transform.root.position.y:0.00} m, camera world y={cam.transform.position.y:0.00} m.");

            RunNode node = RunState.CurrentNode;
            currentNodeIndex = node.Index;
            runSeed = RunState.Seed;
            RunRng rng = RunRng.ForNode(RunState.Seed, node.Index);

            // Audio (and anything else) reacts to the node's sector/kind via the EventBus rather than a
            // hard reference into this assembly — see RunNodeEntered's doc comment.
            RunTally.SampleAssist(); // P6-03
            EventBus.Publish(new RunNodeEntered(RunState.CurrentSector, RunState.AtCheckpoint ? RoomKind.Combat : node.Kind));

            halfExtent = arenaHalfExtent > 0f ? arenaHalfExtent : RunScaling.ArenaHalfExtent(node.Kind);
            ArenaRoomLibrary.Biome biome = roomLibrary.ForSector((int)RunState.CurrentSector);
            string shell = biome != null ? ArenaRoomLibrary.PickRoomScene(biome.roomScenes, halfExtent, RunState.Seed, node.Depth) : null;
            if (shell != null && Application.CanStreamedLevelBeLoaded(shell))
            {
                LoadShell(shell, biome);
                ArenaGeometryBuilder.BuildShellSupport(transform, halfExtent, biome, ref rng);
            }
            else
            {
                if (shell == null && biome != null && biome.roomScenes != null && biome.roomScenes.Length > 0)
                    Debug.LogWarning($"[RunArenaController] No room shell for biome '{biome.id}' at halfExtent {halfExtent} m - using the greybox.", this);
                if (shell != null) Debug.LogError($"[RunArenaController] Room scene '{shell}' is not in Build Settings - using the greybox.", this);
                ArenaGeometryBuilder.Build(transform, halfExtent, biome, roomLibrary.surfaceMaterial, ref rng);
            }

            // A5.3: geometry above is built in the controller's own local space; playerSpawn (and the
            // exclusion centre below) are world positions, so convert once here — this only works
            // correctly while the arena root sits at world identity, which every callsite (the
            // RunArena scene root) guarantees.
            Vector3 exclusionCentreLocal = transform.InverseTransformPoint(ResolveExclusionCentre());

            // P2-08: first run only (IsLoaded guard: never touches a save that was not loaded this session).
            bool replay = GameSettings.Active.ReplayTutorial; // P6-06
            bool tutorial = MetaProgression.ShouldShowTutorial(MetaProgression.IsLoaded, MetaProgression.TutorialDone, replay) && node.Depth == 0 && node.Kind == RoomKind.Combat;
            if (tutorial)
            {
                TutorialPrompt.Create(transform, halfExtent);
                if (replay) EventBus.Publish(new TutorialReplayShown());
            }
            // A18.10: resumed at the checkpoint of a beaten boss: an empty room, only the sector choice left.
            List<SpawnRequest> requests = RunState.AtCheckpoint ? new List<SpawnRequest>() : WaveComposer.Compose(spawnTable, node, halfExtent, exclusionCentreLocal, ref rng, tutorial,
                RunState.HeatRankOf(HeatRank.SwarmProtocol), Difficulty.EnemyDelta(RunState.Difficulty), spawnTable.SectorFor(RunState.CurrentSector)); // P4-09 Swarm Protocol: more total, same concurrent cap; R13 mode: -1/+1 per Combat room

            rangedThisRoom = 0;
            foreach (SpawnRequest request in requests)
            {
                SpawnEnemy(request, node);
                if (request.IsBoss) ReserveBossAdds(request, node);
            }

            if (queued.Count == 0)
            {
                // A5.1: only Forge/Treasure may legitimately produce zero enemies. A Combat/Elite/Boss
                // node reaching here (whether WaveComposer composed nothing, or every spawn attempt
                // failed) would otherwise clear silently — a Boss node "winning" the run with no
                // fight, or a Combat/Elite node with a broken table doing the same. Clearing is still
                // the safe failure (a soft-lock is worse), but it must not be silent.
                if (!RunState.AtCheckpoint && (node.Kind == RoomKind.Combat || node.Kind.Base() == RoomKind.Elite || node.Kind == RoomKind.Boss))
                    Debug.LogError($"[RunArenaController] Node {node.Index} ({node.Kind}) composed/spawned zero enemies — clearing rather than soft-locking the run.", this);
                ledgerReady = true;
                CheckStrays();
                return;
            }

            // A18.7: the sector mechanic (depth 5+, never in boss rooms); it stops with the fight.
            SectorHazards hazards = SectorHazards.TrySpawn(transform, RunState.CurrentSector, node.Kind, node.Depth, halfExtent,
                RunRng.ForNode(RunState.Seed ^ 0x4A2Au, node.Index).NextUInt());
            if (hazards != null) Cleared += () => hazards.gameObject.SetActive(false);

            waves = WaveComposer.SplitWaves(queued.Count, WaveSize);
            if (node.Kind.Base() == RoomKind.Elite) BuildBlastPool(); // pre-build the Volatile rings, not in the kill frame
            ActivateNextWave();
            if (boss != null) BuildBossBar();
            ledgerReady = true;
            EventBus.Publish(new RoomProgress(Remaining));
            // Scaled time: a paused run (timeScale 0) suspends the sweep along with everything else.
            InvokeRepeating(nameof(CheckBounds), 1f, 1f);
        }

        /// <summary>
        /// P5-05 room-shell scene contract (everything <see cref="ArenaGeometryBuilder.Build"/> otherwise provides):
        /// root objects at world identity (A5.3); walkable floor top at y = 0 with a BoxCollider on a GameObject
        /// named "Floor" (the controller adds the TeleportationArea at runtime if missing); four wall BoxColliders
        /// at +/- halfExtent, ceiling 4.5 m (the north wall inner face carries the exit gates, which the controller
        /// still builds); primitive colliders only (no MeshCollider); no camera, no lights besides baked ones, no
        /// EventSystem; name ends in _Nm matching the half-extent. Loaded additively during Start, i.e. under the
        /// black fade (the loading Single-mode scene swap unloads it again when the node ends).
        /// </summary>
        private void LoadShell(string sceneName, ArenaRoomLibrary.Biome biome)
        {
            Scene scene = SceneManager.LoadScene(sceneName, new LoadSceneParameters(LoadSceneMode.Additive));
            // The shell lands a frame later, but the rig's first Update runs now, often with a long post-load
            // deltaTime: one 0.33 s gravity step drops it ~1 m, fully under the shell's 0.1 m floor, and it free-falls
            // forever. A stand-in floor (shell contract: top at y = 0) holds it until the real one exists.
            var bridge = new GameObject("ShellLoadFloor").AddComponent<BoxCollider>();
            bridge.size = new Vector3(halfExtent * 2f, 0.1f, halfExtent * 2f);
            bridge.center = new Vector3(0f, -0.05f, 0f);
            bridge.transform.SetParent(transform, true);
            StartCoroutine(FinishShell(scene, biome, bridge.gameObject));
        }

        private System.Collections.IEnumerator FinishShell(Scene scene, ArenaRoomLibrary.Biome biome, GameObject bridge)
        {
            while (scene.IsValid() && !scene.isLoaded) yield return null;
            if (!scene.IsValid()) yield break; // keep the stand-in: standing on it beats falling
            Destroy(bridge);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform t = root.transform;
                if (t.position != Vector3.zero || t.rotation != Quaternion.identity)
                    Debug.LogError($"[RunArenaController] Room shell root '{root.name}' is not at world identity (A5.3).", root);
                Transform floor = t.name == "Floor" ? t : t.Find("Floor");
                if (floor != null && floor.GetComponent<TeleportationArea>() == null)
                    floor.gameObject.AddComponent<TeleportationArea>().interactionLayers = ArenaGeometryBuilder.TeleportLayerMask;
            }
            if (biome != null)
            {
                RunNode node = RunState.CurrentNode;
                RunRng rng = RunRng.ForNode(runSeed ^ 0xD2E55u, node.Index); // N0-12, own stream
                RoomDressing.Place(transform, biome, halfExtent, queued.Count + pending.Count + aliveCount > 0, ref rng);
            }
            foreach (PendingSpawn ps in pending) // the first wave was placed before the shell's cover existed
            {
                if (ps.Entry.Health == null) continue;
                Vector3 at = Cover.PushOut(ps.Entry.Health.transform.localPosition, CoverSpawnGap);
                ps.Entry.Health.transform.localPosition = at;
                if (discs != null && ps.Disc >= 0) discs[ps.Disc].transform.localPosition = new Vector3(at.x, 0.02f, at.z);
            }
            LightProbes.TetrahedralizeAsync();
            if (biome != null && biome.skybox != null) RenderSettings.skybox = biome.skybox;
        }

        /// <summary>
        /// BUG-04: an enemy knocked through a wall or below the floor can never reach the player and
        /// never dies, so the room never clears — a soft-lock. Kill it silently: the ledger and clear
        /// bookkeeping run, no rewards, and no resist filter or interceptor can make it a no-op.
        /// </summary>
        private void CheckBounds()
        {
            // BUG-48: every live Health under the arena (not just the ledger's), so a stray can't soft-lock
            // the clear guard. Backwards + bounds check: a kill may run handlers that mutate Active.
            for (int i = Health.Active.Count - 1; i >= 0; i--)
            {
                if (i >= Health.Active.Count) continue;
                Health h = Health.Active[i];
                if (h == null || !h.IsAlive || !h.transform.IsChildOf(transform)) continue;
                Vector3 local = transform.InverseTransformPoint(h.transform.position);
                if (!OutOfArena(local, halfExtent)) continue;
                Debug.LogWarning($"[RunArenaController] '{h.name}' left the arena at {local}; killing it so the room can clear.", this);
                h.KillSilently();
            }
        }

        /// <summary>True if an arena-local position is past a wall (plus margin) or below the floor.
        /// Pure. BUG-04 test seam.</summary>
        internal static bool OutOfArena(Vector3 local, float halfExtent)
        {
            float limit = halfExtent + OutOfArenaMargin;
            return Mathf.Abs(local.x) > limit || Mathf.Abs(local.z) > limit || local.y < OutOfArenaFloorY;
        }

        /// <summary>No-spawn exclusion centre = where the head ends up: the run recentres the rig so the head sits
        /// over the arena/room centre (XRRecenterUtility.RecenterRig), whereas Camera.main and playerSpawn at
        /// Start are still the authored (0,0,2) pose.</summary>
        public static Vector3 ExclusionCentre(Transform arena)
        {
            Vector3 pos = arena.position;
            pos.y = 0f;
            return pos;
        }

        private Vector3 ResolveExclusionCentre() => ExclusionCentre(transform);

        private void SpawnEnemy(SpawnRequest request, RunNode node, bool shooter = false)
        {
            ResolveEntry(request, out GameObject prefab, out EnemyDefinition definitionAsset);

            if (prefab == null)
            {
                Debug.LogError($"[RunArenaController] Spawn table entry {request.EntryIndex} (boss={request.IsBoss}) has no prefab.", this);
                return;
            }

            // A3.1 spawn order — do not reorder: Instantiate (prefab root baked inactive by Module 5,
            // so Awake does not fire yet) -> Configure(scaledRuntimeCopy) -> position/parent ->
            // SetActive(true). Activation (the last step) is deferred to ActivateFront so at most
            // RunScaling.MaxConcurrentEnemies are ever live at once (A5.5); the first three steps
            // happen here so every queued instance sits fully configured and positioned while still
            // inactive under the black fade.
            GameObject instance = Instantiate(prefab);
            instance.transform.SetParent(transform, false);
            instance.transform.localPosition = request.Position; // arena-local (A5.3)

            EnemyDefinition scaled = BuildScaledDefinition(definitionAsset, node, request.IsElite, request.IsBoss, runSeed, out bool isVolatile);
            Enemy enemy = instance.GetComponent<Enemy>();
            if (scaled != null && enemy != null) enemy.Configure(scaled, halfExtent); // A3.1 (P3-04: halfExtent bounds Displace) — no reflection
            // P8-02b (D-17): body + a rolled weapon kit (own seeded stream, so seed 2026 reproduces) + sector mods.
            // Natural bodies keep claws; bosses keep their prefab kit. ResolveEntry validated the index.
            if (!request.IsBoss && enemy != null)
            {
                RunRng kitRng = RunRng.ForNode(runSeed ^ 0x4B17u, node.Index * 31 + queued.Count);
                EnemySpawnTable.Kit kit = shooter ? spawnTable.RollRangedKit(spawnTable.trash[request.EntryIndex], ref kitRng) : spawnTable.RollKit(spawnTable.trash[request.EntryIndex], ref kitRng, rangedThisRoom);
                if (kit.main != null)
                {
                    if (kit.main.ranged) rangedThisRoom++;
                    if (scaled != null) kit.main.ApplyTo(scaled); // scaled is this spawn's clone: rerolls never stack
                    enemy.Equip(kit.main, kit.off);
                }
            }

            else if (enemy != null && spawnTable.bosses[request.EntryIndex].mainHand != null)
            {
                EnemyWeaponDefinition bossKit = spawnTable.bosses[request.EntryIndex].mainHand; // clawed boss (The-Warden)
                if (scaled != null) bossKit.ApplyTo(scaled);
                enemy.Equip(bossKit);
            }

            Health health = instance.GetComponent<Health>();
            if (health == null)
            {
                // A5.1: an instance with no Health can never die, so it would otherwise sit in the
                // scene forever, chasing and damaging the player, uncounted and unkillable.
                Debug.LogError($"[RunArenaController] Spawned '{prefab.name}' has no Health component — destroying it.", this);
                if (scaled != null) Destroy(scaled);
                Destroy(instance);
                return;
            }

            RunTally.NoteSpawn(prefab.name, request.IsElite);
            if (enemy != null) enemy.SeedTelegraph(RunRng.ForNode(runSeed ^ 0x7E1E6Au, node.Index * 31 + queued.Count).NextUInt()); // P3-07 feints
            EnemyDefinition[] phases = request.IsBoss && scaled != null && enemy != null ? BuildBossPhases(request, node, scaled, enemy) : null;
            if (request.IsBoss) boss = health;
            queued.Add(new QueuedEnemy(health, scaled, isVolatile, phases));
        }

        private const float LastActCooldown = 0.85f;

        /// <summary>P3-07: clones and scales the boss entry's later phases (see <see cref="PhaseHealths"/>),
        /// re-scales the first phase to its share and arms <see cref="Enemy.ConfigurePhases"/>. Null when
        /// the entry has no usable phases (single-phase boss, behaviour unchanged).</summary>
        private EnemyDefinition[] BuildBossPhases(SpawnRequest request, RunNode node, EnemyDefinition first, Enemy enemy)
        {
            EnemySpawnTable.BossEntry entry = spawnTable.bosses[request.EntryIndex];
            if (entry.phases == null) return null;
            var sources = new List<EnemyDefinition>(entry.phases.Length + 1) { entry.definition };
            foreach (EnemyDefinition p in entry.phases) if (p != null) sources.Add(p);
            if (sources.Count == 1) return null;
            bool lastAct = sources.Count == 2;
            if (lastAct) sources.Add(sources[1]); // three acts for every boss: the last repeats the second, faster and with one more hit

            var weights = new float[sources.Count];
            for (int i = 0; i < weights.Length; i++) weights[i] = sources[i].maxHealth;
            bossPhaseHealth = PhaseHealths(first.maxHealth, weights); // first.maxHealth = BossTargetHealth (P1-10)
            first.maxHealth = bossPhaseHealth[0];

            var clones = new EnemyDefinition[sources.Count - 1];
            for (int i = 0; i < clones.Length; i++)
            {
                clones[i] = Instantiate(sources[i + 1]);
                clones[i].maxHealth = bossPhaseHealth[i + 1];
                clones[i].damage = sources[i + 1].damage * RunScaling.BossDamageMultiplier(node.Sector)
                    * Heat.DamageFactor(RunState.HeatRankOf(HeatRank.SharpenedProgram))
                    * Difficulty.DamageFactor(RunState.Difficulty); // R13
            }
            if (lastAct) { clones[1].chainHits++; clones[1].attackCooldown *= LastActCooldown; }
            enemy.ConfigurePhases(clones);
            return clones;
        }

        /// <summary>Pure (P3-07) share rule: phase i gets <paramref name="total"/> x weight_i / sum(weights),
        /// where each weight is that phase asset's own maxHealth (so the authored per-phase numbers only set
        /// proportions — the total is always RunScaling.BossTargetHealth). Any non-positive weight → equal shares.</summary>
        internal static float[] PhaseHealths(float total, float[] weights)
        {
            float sum = 0f;
            bool valid = weights.Length > 0;
            foreach (float w in weights) { if (!(w > 0f)) valid = false; sum += w; }
            var hp = new float[weights.Length];
            for (int i = 0; i < hp.Length; i++) hp[i] = valid ? total * weights[i] / sum : total / hp.Length;
            return hp;
        }

        /// <summary>P3-07: instantiates the whole fight's adds now (inactive, under the fade). The first shooters stay in the
        /// queue and start with the boss; the rest wait, one group per <see cref="BossPhaseChanged"/>: shooters every
        /// time, the entry's own adds with the first.</summary>
        private void ReserveBossAdds(SpawnRequest bossRequest, RunNode node)
        {
            // Only a multi-phase boss that just spawned (a single-phase boss never changes phase, so no adds).
            if (bossPhaseHealth == null || queued.Count == 0 || queued[queued.Count - 1].Health != boss || reservedAdds.Count > 0) return;
            EnemySpawnTable.BossEntry entry = spawnTable.bosses[bossRequest.EntryIndex];
            bool shooters = InTrash(entry.shooterEntry);
            if (shooters) AddShooters();
            for (int phase = 1; phase < bossPhaseHealth.Length; phase++)
            {
                int before = queued.Count;
                if (phase == 1 && InTrash(entry.addEntry))
                {
                    int addCount = entry.addCount + RunState.HeatRankOf(HeatRank.EscortedBosses); // P4-09 Escorted Bosses
                    for (int i = 0; i < addCount; i++)
                        SpawnEnemy(new SpawnRequest(entry.addEntry, bossRequest.Position, isBoss: false), node);
                }
                if (shooters) AddShooters(); // after the entry's own adds: at most 4 are alive, and shooters first kept them out for good
                reservedAdds.Enqueue(queued.GetRange(before, queued.Count - before));
                queued.RemoveRange(before, queued.Count - before);
            }

            bool InTrash(int index) => spawnTable.trash != null && index >= 0 && index < spawnTable.trash.Length;
            void AddShooters()
            {
                for (int i = 0; i < RunScaling.BossShooters(node.Sector); i++)
                    SpawnEnemy(new SpawnRequest(entry.shooterEntry, bossRequest.Position, isBoss: false), node, shooter: true);
            }
        }

        private void ResolveEntry(SpawnRequest request, out GameObject prefab, out EnemyDefinition definitionAsset)
        {
            prefab = null;
            definitionAsset = null;

            if (request.IsBoss)
            {
                if (spawnTable.bosses != null && request.EntryIndex >= 0 && request.EntryIndex < spawnTable.bosses.Length)
                {
                    EnemySpawnTable.BossEntry entry = spawnTable.bosses[request.EntryIndex];
                    prefab = entry?.prefab;
                    definitionAsset = entry?.definition;
                }
            }
            else
            {
                if (spawnTable.trash != null && request.EntryIndex >= 0 && request.EntryIndex < spawnTable.trash.Length)
                {
                    EnemySpawnTable.Entry entry = spawnTable.trash[request.EntryIndex];
                    prefab = entry?.prefab;
                    definitionAsset = entry?.definition;
                }
            }
        }

        /// <summary>Builds a scaled runtime copy of the enemy's definition by RunScaling's
        /// depth/kind multipliers — never mutates the shared asset on disk. A3.1/A5.7: applying it is
        /// left to <see cref="Enemy.Configure"/> + the enemy's own (deferred) <c>Awake</c>, which also
        /// configures Health/PostureMeter from it — calling <c>Health.Configure</c> here too would be
        /// redundant and would hide the definition-swap-timing bug A3.1 fixed.</summary>
        private static EnemyDefinition BuildScaledDefinition(EnemyDefinition source, RunNode node,
            bool isElite, bool isBoss, uint seed, out bool isVolatile)
        {
            isVolatile = false;
            if (source == null) return null;

            ScaledStats(source.maxHealth, source.damage, node.Depth, node.Kind, node.Sector, out float health, out float damage, isBoss);

            EnemyDefinition scaled = Instantiate(source);
            scaled.maxHealth = health;
            scaled.damage = damage;
            scaled.isElite = isElite; // A15.9
            scaled.isBoss = isBoss;

            if (isElite)
            {
                // P3-06: affixes mutate the clone only; own RNG stream so map/spawn goldens never move.
                RunRng affixRng = EliteAffixes.Stream(seed, node.Index);
                foreach (EliteAffix a in EliteAffixes.Pick(node.Sector, ref affixRng))
                {
                    EliteAffixes.Apply(scaled, a);
                    RunTally.NoteAffix(a.ToString());
                    isVolatile |= a == EliteAffix.Volatile;
                }
            }
            return scaled;
        }

        /// <summary>Pure seam for <see cref="BuildScaledDefinition"/> (EditMode never runs Awake).
        /// P1-10: Boss nodes use the per-sector target bands (total HP, not a multiplier on base);
        /// every other kind uses the depth multipliers. Posture follows via Enemy.Awake reading
        /// definition.PostureMax = scaled maxHealth x postureMaxFraction.</summary>
        internal static void ScaledStats(float baseHealth, float baseDamage, int depth, RoomKind kind, int sector,
            out float health, out float damage, bool isBoss = true)
        {
            // P4-09 Hardened Shells / Sharpened Program: on every enemy, boss included (1 with no heat).
            float heatHealth = Heat.HealthFactor(RunState.HeatRankOf(HeatRank.HardenedShells));
            // R13 Easy: enemy damage x0.75 on every enemy (melee, bolts and slams all read definition.damage), stacked with Heat.
            float heatDamage = Heat.DamageFactor(RunState.HeatRankOf(HeatRank.SharpenedProgram)) * Difficulty.DamageFactor(RunState.Difficulty);
            if (kind == RoomKind.Boss && isBoss) // P3-07: boss adds on a Boss node take the depth multipliers instead
            {
                health = RunScaling.BossTargetHealth(sector) * heatHealth;
                damage = baseDamage * RunScaling.BossDamageMultiplier(sector) * heatDamage;
                return;
            }
            health = baseHealth * RunScaling.HealthMultiplier(depth, kind) * heatHealth;
            damage = baseDamage * RunScaling.DamageMultiplier(depth, kind) * heatDamage;
        }

        private int Remaining => aliveCount + pending.Count + queued.Count;

        /// <summary>P2-07: the single wave-activation point. Takes the next wave's size, clamped by the
        /// A5.5 cap via <see cref="ReleaseCount"/>. Pending (telegraphing) enemies count toward the cap.</summary>
        private void ActivateNextWave()
        {
            int size = waves[nextWave++];
            ActivateFront(Mathf.Min(size, ReleaseCount(aliveCount + pending.Count, queued.Count, RunScaling.MaxConcurrentEnemies)));
        }

        /// <summary>P2-06: moves up to <paramref name="count"/> queued enemies (spawn order) into the
        /// pending list: each is re-placed in the player's front arc (substream per enemy, so seeded and
        /// deterministic; falls back to its pre-rolled point) and gets a floor-disc + audio telegraph.
        /// <see cref="Update"/> activates it <see cref="SpawnDelay"/> later. The initial wave takes this
        /// same path, so the first enemies also telegraph (during the fade-in).</summary>
        private void ActivateFront(int count)
        {
            for (int i = 0; i < count && queued.Count > 0; i++)
            {
                QueuedEnemy entry = queued[0];
                queued.RemoveAt(0);

                Transform t = entry.Health.transform;
                RunRng rng = RunRng.ForNode(runSeed, currentNodeIndex * 31 + placedCount++);
                GetHeadLocal(out Vector2 head, out Vector2 fwd);
                pendingSpots.Clear();
                foreach (PendingSpawn ps in pending) if (ps.Entry.Health != null) pendingSpots.Add(ps.Entry.Health.transform.localPosition);
                t.localPosition = WaveComposer.SafeSpawnPosition(head, fwd, halfExtent, t.localPosition, pendingSpots, ref rng);
                Vector3 local = Cover.PushOut(SpawnFloorPoint(t.localPosition, halfExtent), CoverSpawnGap); // also covers the fallback pre-rolled point
                t.localPosition = local;
                t.localRotation = Quaternion.Euler(0f, WaveComposer.YawToward(new Vector2(local.x, local.z), head, t.localEulerAngles.y), 0f); // spawn facing the player

                int disc = ShowTelegraph(local);
                EventBus.Publish(new EnemySpawning(transform.TransformPoint(local)));
                pending.Add(new PendingSpawn { Entry = entry, StartTime = Time.time, Disc = disc });
            }
        }

        /// <summary>Pure seam: a spawn point on the floor, inside the wall margin.</summary>
        internal static Vector3 SpawnFloorPoint(Vector3 local, float halfExtent)
        {
            local = Enemy.ClampToArena(local, halfExtent);
            local.y = 0f;
            return local;
        }

        private void GetHeadLocal(out Vector2 head, out Vector2 fwd)
        {
            head = Vector2.zero;
            fwd = Vector2.up;
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 hp = transform.InverseTransformPoint(cam.transform.position);
            Vector3 hf = transform.InverseTransformDirection(cam.transform.forward);
            head = new Vector2(hp.x, hp.z);
            if (hf.x * hf.x + hf.z * hf.z > 1e-4f) fwd = new Vector2(hf.x, hf.z);
        }

        /// <summary>HDR violet, as the spawn beam: "an enemy arrives here". Red and orange floor marks are left to things that hurt.</summary>
        internal static readonly Color SpawnDiscColor = new Color(0.75f, 0.3f, 2f, 1f);

        private int ShowTelegraph(Vector3 local)
        {
            if (discs == null)
            {
                discs = new Renderer[DiscPoolSize];
                for (int d = 0; d < DiscPoolSize; d++)
                {
                    GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    go.name = "SpawnTelegraph";
                    Destroy(go.GetComponent<Collider>());
                    go.transform.SetParent(transform, false);
                    Renderer r = go.GetComponent<Renderer>();
                    r.sharedMaterial = VrUiMaterials.SharedUnlit;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    RendererTint.Apply(r, SpawnDiscColor);
                    go.SetActive(false);
                    discs[d] = r;
                }
            }
            for (int d = 0; d < discs.Length; d++)
            {
                if (discs[d].gameObject.activeSelf) continue;
                discs[d].transform.localPosition = new Vector3(local.x, 0.02f, local.z);
                discs[d].transform.localScale = new Vector3(0.3f, 0.01f, 0.3f);
                discs[d].gameObject.SetActive(true);
                return d;
            }
            return -1; // pool exhausted (not reachable by the cap maths): spawn untelegraphed rather than fail
        }

        // P3-06 Volatile: tiny fixed pool of floor rings (pre-created on first use, reused; the
        // same SharedUnlit material as the spawn telegraph, tinted via MPB). Blast = Health.Active scan.
        private struct Blast { public Renderer Ring; public Vector3 Centre; public float Start, Damage; public bool Live; }
        private const int BlastPoolSize = 3;
        private Blast[] blasts;

        private void BuildBlastPool()
        {
            blasts = new Blast[BlastPoolSize];
            for (int i = 0; i < BlastPoolSize; i++)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "VolatileRing";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                Renderer r = go.GetComponent<Renderer>();
                r.sharedMaterial = VrUiMaterials.SharedUnlit;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                RendererTint.Apply(r, new Color(3f, 1.1f, 0.1f, 1f)); // HDR orange
                go.SetActive(false);
                blasts[i].Ring = r;
            }
        }

        private void StartBlast(Vector3 centre, float damage)
        {
            if (blasts == null) BuildBlastPool();
            for (int i = 0; i < blasts.Length; i++)
            {
                if (blasts[i].Live) continue;
                blasts[i].Live = true;
                blasts[i].Centre = centre;
                blasts[i].Start = Time.time;
                blasts[i].Damage = damage;
                Transform t = blasts[i].Ring.transform;
                t.position = new Vector3(centre.x, transform.position.y + 0.03f, centre.z);
                t.localScale = new Vector3(0.3f, 0.01f, 0.3f);
                t.gameObject.SetActive(true);
                return;
            }
            // pool exhausted (cap of 4 alive makes this near-unreachable): skip the blast rather than allocate
        }

        private void CancelBlasts()
        {
            if (blasts == null) return;
            for (int i = 0; i < blasts.Length; i++)
            {
                blasts[i].Live = false;
                blasts[i].Ring.gameObject.SetActive(false);
            }
        }

#if RONIN7_DEV
        // P4-00e G6 worst case: DevRunTools (Flow cannot reference World) reaches this via SendMessage.
        private void DevStartVolatileRing(Vector3 centre) => StartBlast(centre, 0f);
#endif

        private void UpdateBlasts(float now)
        {
            for (int i = 0; i < blasts.Length; i++)
            {
                if (!blasts[i].Live) continue;
                float k = (now - blasts[i].Start) / EliteAffixes.RingSeconds;
                if (k < 1f)
                {
                    float d = EliteAffixes.RingDiameter(k);
                    blasts[i].Ring.transform.localScale = new Vector3(d, 0.01f, d);
                    continue;
                }
                blasts[i].Live = false;
                blasts[i].Ring.gameObject.SetActive(false);
                Vector3 c = blasts[i].Centre;
                float blastDamage = blasts[i].Damage; // locals: ApplyDamage can kill a Volatile and reuse this slot
                for (int h = Health.Active.Count - 1; h >= 0; h--) // backwards: ApplyDamage may disable a Health
                {
                    if (h >= Health.Active.Count) continue;
                    Health hp = Health.Active[h];
                    if (hp == null || !hp.IsAlive || !EliteAffixes.InBlast(c, hp.transform.position)) continue;
                    BlastHit(hp, blastDamage);
                }
            }
        }

        /// <summary>B6-5: Paper Ward eats the blast too, but only that ward: guards and Lacquered Armor stay for enemy strikes.</summary>
        internal static void BlastHit(Health hp, float damage)
        {
            if (!hp.IsInvulnerable && hp.TryGetComponent<CharacterController>(out _) && IncomingGuard.Ward != null && IncomingGuard.Ward(null)) return;
            hp.ApplyDamage(new DamageInfo(damage, hp.transform.position, Vector3.up, null));
        }

        private void Update()
        {
            if (gateChoices != null) PollGates();
            if (bossBarFill != null) UpdateBossBar();
            float now = Time.time;
            if (blasts != null) UpdateBlasts(now);
            if (ledgerReady && !IsCleared && Remaining <= 0) CheckStrays(); // BUG-48: only while the ledger is empty (<=: an undercount goes negative and must not skip the only route to clear)
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                PendingSpawn ps = pending[i];
                if (!ReleaseSchedule(now, ps.StartTime, SpawnDelay))
                {
                    if (ps.Disc >= 0)
                    {
                        float k = Mathf.Clamp01((now - ps.StartTime) / SpawnDelay);
                        float d = Mathf.Lerp(0.3f, 1.6f, k);
                        discs[ps.Disc].transform.localScale = new Vector3(d, 0.01f, d);
                    }
                    continue;
                }
                pending.RemoveAt(i);
                if (ps.Disc >= 0) discs[ps.Disc].gameObject.SetActive(false);
                Activate(ps.Entry);
            }
        }

        /// <summary>Activates one enemy, subscribing its <see cref="Health.Died"/> at activation time
        /// (A5.5) so the alive set and the queue/pending sets stay disjoint.</summary>
        private void Activate(QueuedEnemy entry)
        {
            entry.Health.gameObject.SetActive(true); // Awake runs now, reading the Configure'd definition
            Health health = entry.Health;
            EnemyDefinition definition = entry.Definition;
            bool isVolatile = entry.Volatile;
            EnemyDefinition[] phases = entry.Phases;
            health.Died += () => OnEnemyDied(health, definition, isVolatile, phases);
            aliveCount++;
            EventBus.Publish(new EnemyActivated(health.gameObject)); // P5-03 reverse dissolve
            if (EnemyHealthBar.Wants(health, boss)) EnemyHealthBar.Attach(health, transform); // P3-08 (bosses use the north-wall bar)
            BlobShadow.Attach(health, transform); // P5-05 Quest contact shadow
        }

        /// <summary>P3-07: diegetic boss bar on the north wall — a dark backing quad, a fill quad scaled from the
        /// left edge by <see cref="HealthBarFill"/> of the whole fight (all phases), and thin markers at the
        /// phase thresholds. Runtime-built like the spawn discs: shared unlit material, colour via MPB
        /// (<see cref="RendererTint"/>), no Canvas, no new Material.</summary>
        private void BuildBossBar()
        {
            var root = new GameObject("BossBar").transform;
            root.SetParent(transform, false);
            root.localPosition = new Vector3(0f, BossBarY, halfExtent - 0.25f); // just inside the north wall, above the exit arches
            BarQuad(root, "Back", Vector3.zero, new Vector2(BossBarWidth + 0.08f, BossBarHeight + 0.08f), new Color(0.05f, 0.02f, 0.02f, 1f));
            bossBarFill = BarQuad(root, "Fill", new Vector3(0f, 0f, -0.01f), new Vector2(BossBarWidth, BossBarHeight), new Color(2.2f, 0.25f, 0.15f, 1f));
            if (bossPhaseHealth == null) return;
            float total = 0f, acc = 0f;
            foreach (float h in bossPhaseHealth) total += h;
            for (int i = 0; i < bossPhaseHealth.Length - 1; i++)
            {
                acc += bossPhaseHealth[i];
                float x = (0.5f - HealthBarFill(acc, total)) * BossBarWidth; // phase i ends when the bar drains to here
                BarQuad(root, "PhaseMark", new Vector3(x, 0f, -0.02f), new Vector2(0.04f, BossBarHeight + 0.16f), new Color(1.6f, 1.6f, 1.6f, 1f));
            }
        }

        private static Transform BarQuad(Transform parent, string name, Vector3 local, Vector2 size, Color c)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad); // faces -Z: readable from inside the room
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = VrUiMaterials.SharedUnlit;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            RendererTint.Apply(r, c);
            return go.transform;
        }

        private void UpdateBossBar()
        {
            float remaining = boss.Current, total = boss.Max;
            if (bossPhaseHealth != null)
            {
                total = 0f;
                foreach (float h in bossPhaseHealth) total += h;
                for (int i = bossPhase + 1; i < bossPhaseHealth.Length; i++) remaining += bossPhaseHealth[i];
            }
            float fill = boss.gameObject.activeSelf ? HealthBarFill(remaining, total) : 1f; // still telegraphing: Health not configured yet
            if (Mathf.Approximately(fill, bossBarShown)) return;
            bossBarShown = fill;
            bossBarFill.localScale = new Vector3(BossBarWidth * fill, BossBarHeight, 1f);
            bossBarFill.localPosition = new Vector3((fill - 1f) * 0.5f * BossBarWidth, 0f, -0.01f); // drains toward the left edge
        }

        /// <summary>Pure (P3-07): bar fill fraction, clamped to 0..1 (0 when max is not positive).</summary>
        internal static float HealthBarFill(float current, float max) => max > 0f ? Mathf.Clamp01(current / max) : 0f;

        /// <summary>Pure seam (P2-06): true once <paramref name="delay"/> seconds have passed since <paramref name="startTime"/>.</summary>
        internal static bool ReleaseSchedule(float now, float startTime, float delay) => now >= startTime + delay;

        /// <summary>Pure seam (P2-06): the next wave is due on the P2-07 rule counting scheduled-but-inactive enemies as present.</summary>
        internal static bool WaveDue(int alive, int pendingCount, int wavesRemaining) =>
            WaveComposer.NextWaveDue(alive + pendingCount, wavesRemaining);

        /// <summary>Pure seam (BUG-48): the room clears only when the ledger is empty AND no enemy under
        /// the arena is still alive, so a ledger undercount can never open the boon offer mid-fight.</summary>
        internal static bool ShouldClear(int remaining, int liveUnderArena) => remaining == 0 && liveUnderArena == 0;

        /// <summary>BUG-48: live enemies parented under this arena (the player is not), counted from
        /// <see cref="Health.Active"/> without allocating. Dead enemies stay in it with Current 0.</summary>
        private int LiveUnderArena(out Health stray)
        {
            int n = 0;
            stray = null;
            foreach (Health h in Health.Active)
            {
                if (h == null || !h.IsAlive || !h.transform.IsChildOf(transform)) continue;
                n++;
                stray = h;
            }
            return n;
        }

        /// <summary>BUG-48 fallback: a stray's death never reaches <see cref="OnEnemyDied"/>, so while the
        /// ledger is empty but the room is not cleared, re-check each frame (warns once: a ledger leak).
        /// After <see cref="StrayGraceSeconds"/> the strays are killed silently so the room can never soft-lock.</summary>
        private void CheckStrays()
        {
            int live = LiveUnderArena(out Health stray);
            if (ShouldClear(0, live)) { MarkCleared(); return; }
            if (!strayWarned)
            {
                strayWarned = true;
                strayHeldSince = Time.time;
                Debug.LogWarning($"[RunArenaController] BUG-48: ledger empty but {live} enemy(s) under the arena still alive (e.g. '{stray.name}'); holding the clear.", this);
            }
            if (ReleaseSchedule(Time.time, strayHeldSince, StrayGraceSeconds)) KillStrays();
        }

        private void KillStrays()
        {
            // Backwards + bounds check, like CheckBounds: a kill may run handlers that mutate Active.
            for (int i = Health.Active.Count - 1; i >= 0; i--)
            {
                if (i >= Health.Active.Count) continue;
                Health h = Health.Active[i];
                if (h == null || !h.IsAlive || !h.transform.IsChildOf(transform)) continue;
                MeleeAttacker fsm = h.GetComponent<MeleeAttacker>();
                Renderer body = h.GetComponentInChildren<Renderer>();
                Debug.LogWarning($"[RunArenaController] Stray '{h.name}' killed after {StrayGraceSeconds:0} s with an empty ledger: at {transform.InverseTransformPoint(h.transform.position)}, state {(fsm != null ? fsm.StateName : "n/a")}, renderer {(body != null ? (body.enabled ? "on" : "off") : "none")}.", this);
                h.KillSilently();
            }
        }

        /// <summary>A5.5/A5.6: the concurrency-cap drip release. <see cref="Health.Died"/> fires
        /// synchronously inside <see cref="Health.ApplyDamage"/>, so deaths are never actually
        /// simultaneous — this handler always completes before the next one starts, which is what
        /// makes reading <see cref="aliveCount"/> fresh (via <see cref="ReleaseCount"/>) correct.</summary>
        private void OnEnemyDied(Health health, EnemyDefinition definition, bool isVolatile, EnemyDefinition[] phases)
        {
            aliveCount--;
            if (isVolatile) StartBlast(health.transform.position, definition != null ? definition.damage : 0f);
            if (definition != null) deadClones.Add(definition); // A5.7 — no orphaned runtime clone (destroyed at the clear)
            if (phases != null) foreach (EnemyDefinition p in phases) if (p != null) Destroy(p); // P3-07: every phase clone too
            if (health == boss && bossBarFill != null) bossBarFill.parent.gameObject.SetActive(false);
            if (health == boss) { bossDown = true; DropWaitingAdds(); }

            ReleaseWaves();

            EventBus.Publish(new RoomProgress(Remaining));
            if (Remaining <= 0) CheckStrays();
        }

        /// <summary>Pure seam (A3.3/A5.5/A5.8): how many queued enemies to activate right now, given
        /// how many are currently alive and how many remain queued, capped at
        /// <paramref name="maxConcurrent"/>. Never negative, never exceeds
        /// <paramref name="queuedRemaining"/>, and 0 once <paramref name="aliveNow"/> has already
        /// reached the cap.</summary>
        internal static int ReleaseCount(int aliveNow, int queuedRemaining, int maxConcurrent)
        {
            int room = maxConcurrent - aliveNow;
            if (room <= 0) return 0;
            return Mathf.Min(room, Mathf.Max(0, queuedRemaining));
        }

        private void MarkCleared()
        {
            if (IsCleared) return;
            IsCleared = true;
            Projectile.RecycleAll(); // a drone's last bolt (4 s life) must not hit the player after the clear
            CancelBlasts();          // user 2026-12-22: a Volatile ring still expanding at the clear never goes off
            DestroyDeadClones();
            Cleared?.Invoke();
            EventBus.Publish(new RoomCleared(currentNodeIndex));
        }
    }
}
