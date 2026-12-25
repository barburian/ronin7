using System;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;
using UnityEngine.Events;

namespace Ronin7.World
{
    /// <summary>
    /// P11-03 (A17.5-A17.7): Training's one-enemy-at-a-time spawner. Trash entries only, base (unscaled, heat 0) stats,
    /// front-arc placement + floor-disc telegraph like <see cref="RunArenaController"/>. Independent of RunState; the
    /// kill refills the player's HP (the player can't die in Training) and publishes nothing run-related.
    /// </summary>
    public class TrainingSpawner : MonoBehaviour
    {
        [SerializeField] private EnemySpawnTable spawnTable;
        [SerializeField] private float halfExtent = 11f;

        private const float SpawnDelay = 1.2f;
        private RunRng rng;
        private int last = -1;
        private Health pendingEnemy, liveEnemy;
        private EnemyDefinition clone;
        private float startTime;
        private Transform disc;

        /// <summary>True from TrySpawn until the enemy dies (telegraph included).</summary>
        public bool IsAlive => pendingEnemy != null || (liveEnemy != null && liveEnemy.IsAlive);
        /// <summary>The enemy standing in the room; null before it appears and once it is dead.</summary>
        public Health Live => liveEnemy;
        /// <summary>Raised when the enemy dies (player HP already refilled).</summary>
        public event Action EnemyDied;

        [Tooltip("True when an enemy is spawned, false when it dies (drives the lectern buttons).")]
        [SerializeField] private UnityEvent<bool> aliveChanged = new UnityEvent<bool>();

        private void Awake() => rng = new RunRng((uint)Environment.TickCount | 1u);

        /// <summary>Button entry point (UnityEvents need a void return).</summary>
        public void Spawn() => TrySpawn();

        /// <summary>Pure: the entries Training can draw. Weight 0 = retired, as in <see cref="WaveComposer"/>.</summary>
        internal static EnemySpawnTable.Entry[] Pool(EnemySpawnTable table) => table == null || table.trash == null
            ? Array.Empty<EnemySpawnTable.Entry>()
            : Array.FindAll(table.trash, e => e != null && e.prefab != null && e.weight > 0);

        [ContextMenu("TrySpawn")]
        public bool TrySpawn()
        {
            EnemySpawnTable.Entry[] pool = Pool(spawnTable);
            int index = TrainingSpawnLogic.Next(pool.Length, ref rng, last, IsAlive);
            if (index < 0) return false;
            last = index;
            return Place(pool[index], spawnTable.RollKit(pool[index], ref rng), null);
        }

        public float HalfExtent { set => halfExtent = value; }

        /// <summary>N2: another spawner with the same table, for a second enemy at once.</summary>
        public TrainingSpawner Second()
        {
            var s = new GameObject("TrainingSpawner2").AddComponent<TrainingSpawner>();
            s.spawnTable = spawnTable;
            return s;
        }

        /// <summary>N2: takes the enemy away, dead or alive: its lesson is over.</summary>
        public void Clear()
        {
            Health h = pendingEnemy != null ? pendingEnemy : liveEnemy;
            pendingEnemy = liveEnemy = null;
            if (disc != null) disc.gameObject.SetActive(false);
            if (h == null) return;
            h.Died -= OnDied;
            Destroy(h.gameObject);
            Destroy(clone);
            clone = null;
        }

        /// <summary>N2: one given enemy with one given weapon; <paramref name="tweak"/> changes this spawn's own copy of the definition.</summary>
        public bool TrySpawn(string definition, string weapon, Action<EnemyDefinition, EnemyWeaponDefinition> tweak)
        {
            if (IsAlive) return false;
            EnemySpawnTable.Entry entry = Array.Find(spawnTable.trash, e => e.definition != null && e.definition.name == definition);
            EnemyWeaponDefinition main = Array.Find(spawnTable.kits, k => k.main != null && k.main.name == weapon).main;
            if (entry == null || main == null) { Debug.LogError($"[TrainingSpawner] No {definition} with {weapon} in the spawn table.", this); return false; }
            return Place(entry, new EnemySpawnTable.Kit { main = main }, tweak);
        }

        private bool Place(EnemySpawnTable.Entry entry, EnemySpawnTable.Kit kit, Action<EnemyDefinition, EnemyWeaponDefinition> tweak)
        {
            GameObject go = Instantiate(entry.prefab); // baked inactive: Awake waits for the SetActive after the telegraph
            go.transform.SetParent(transform, false);
            Enemy enemy = go.GetComponent<Enemy>();
            clone = entry.definition != null ? Instantiate(entry.definition) : null;
            if (clone != null) tweak?.Invoke(clone, kit.main);
            if (clone != null && enemy != null) enemy.Configure(clone, halfExtent);
            if (enemy != null)
            {
                if (kit.main != null)
                {
                    if (clone != null) kit.main.ApplyTo(clone);
                    enemy.Equip(kit.main, kit.off);
                }
                enemy.SeedTelegraph(rng.NextUInt());
            }
            Health health = go.GetComponent<Health>();
            if (health == null) { Debug.LogError("[TrainingSpawner] Spawned prefab has no Health.", this); Destroy(go); return false; }

            Camera cam = Camera.main;
            Vector3 hp = cam != null ? cam.transform.position : Vector3.zero;
            Vector3 hf = cam != null ? cam.transform.forward : Vector3.forward;
            var head = new Vector2(hp.x, hp.z);
            var fwd = new Vector2(hf.x, hf.z);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector2.up;
            fwd.Normalize();
            if (!WaveComposer.FrontArcPosition(head, fwd, 4f, 7f, 70f, halfExtent, ref rng, out Vector3 p))
                p = new Vector3(head.x + fwd.x * 5f, 0f, head.y + fwd.y * 5f);
            p = RunArenaController.SpawnFloorPoint(p, halfExtent);
            go.transform.localPosition = p;
            go.transform.localRotation = Quaternion.Euler(0f, WaveComposer.YawToward(new Vector2(p.x, p.z), head), 0f);

            ShowDisc(p);
            pendingEnemy = health;
            startTime = Time.time;
            aliveChanged.Invoke(true);
            return true;
        }

        private void Update()
        {
            if (pendingEnemy == null) return;
            float t = Time.time - startTime;
            if (t < SpawnDelay)
            {
                float d = Mathf.Lerp(0.3f, 1.6f, t / SpawnDelay);
                disc.localScale = new Vector3(d, 0.01f, d);
                return;
            }
            disc.gameObject.SetActive(false);
            Health h = pendingEnemy;
            pendingEnemy = null;
            liveEnemy = h;
            h.gameObject.SetActive(true);
            h.Died += OnDied;
        }

        private void OnDied()
        {
            liveEnemy = null;
            if (clone != null) Destroy(clone);
            clone = null;
            Camera cam = Camera.main;
            Health player = cam != null ? cam.GetComponentInParent<Health>() : null;
            if (player != null) player.ResetHealth();
            EnemyDied?.Invoke();
            aliveChanged.Invoke(false);
        }

        private void ShowDisc(Vector3 p)
        {
            if (disc == null)
            {
                GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "SpawnTelegraph";
                Destroy(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                Renderer r = go.GetComponent<Renderer>();
                r.sharedMaterial = VrUiMaterials.SharedUnlit;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                RendererTint.Apply(r, RunArenaController.SpawnDiscColor);
                disc = go.transform;
            }
            disc.localPosition = new Vector3(p.x, 0.02f, p.z);
            disc.localScale = new Vector3(0.3f, 0.01f, 0.3f);
            disc.gameObject.SetActive(true);
        }
    }
}
