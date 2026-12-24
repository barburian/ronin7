using System.Collections.Generic;
using Ronin7.Combat;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// A fixed-capacity pool of grey-box <see cref="Projectile"/> bolts. Both the player guns and
    /// every enemy ship share a single pool so the whole dogfight has ONE bounded allocation of
    /// projectiles — no per-shot Instantiate/Destroy, which is the Quest perf killer this exists
    /// to avoid. Bolts are built from primitives at startup and recycled on hit/expiry.
    ///
    /// The pool itself is frame-agnostic: the firer passes a parent transform to
    /// <see cref="Projectile.Launch"/> deciding whether a bolt lives in world/real space (player
    /// fire) or under the moving <c>universe</c> transform (enemy fire). See <see cref="Projectile"/>.
    /// </summary>
    public class ProjectilePool : MonoBehaviour
    {
        [Header("Pool")]
        [Tooltip("Number of bolts pre-spawned. Sized for the worst-case simultaneous bolts in flight " +
                 "across the player + all enemies. If exceeded, the oldest live bolt is recycled.")]
        [SerializeField, Range(8, 128)] private int capacity = 64;

        [Tooltip("Optional prefab. If null, the pool builds primitive sphere bolts at runtime so the " +
                 "scene needs no art to function (matches the grey-box builder style).")]
        [SerializeField] private Projectile projectilePrefab;

        private readonly Queue<Projectile> available = new();
        private readonly List<Projectile> liveOrder = new(); // FIFO so we can evict the oldest if starved
        private bool warnedStarvation; // one-shot guard so a starved pool warns once, not every frame

        private System.Action<GameObject, Vector3, Quaternion, float, float, float, float, Color, float, BulletShape, float> hook;

        // P8-02c: armed enemies (Ronin7.Enemies, which cannot see Ship) fire through this static hook.
        private void OnEnable()
        {
            hook = (o, pos, rot, spd, dmg, life, rad, col, grav, shape, blast) => Fire(o, pos, rot, spd, dmg, life, rad, col, null, grav, shape, blast);
            Ronin7.Enemies.Enemy.FireProjectile = hook;
        }

        private void OnDisable()
        {
            if (Ronin7.Enemies.Enemy.FireProjectile == hook) Ronin7.Enemies.Enemy.FireProjectile = null;
        }

        private void Awake()
        {
            foreach (BulletShape s in System.Enum.GetValues(typeof(BulletShape))) BulletModels.MeshFor(s); // built here, never on a shot
            for (int i = 0; i < capacity; i++)
            {
                var p = CreateBolt(i);
                p.gameObject.SetActive(false);
                p.IsPooled = true;
                available.Enqueue(p);
            }
        }

        /// <summary>
        /// Fire a bolt. Returns null only if the pool genuinely cannot serve one (should not happen
        /// once <see cref="capacity"/> is sized sensibly — we evict the oldest live bolt first).
        /// <paramref name="parent"/> selects the frame: null = world/real space (player), the
        /// universe transform = moving-world space (enemies).
        /// </summary>
        public Projectile Fire(GameObject owner, Vector3 worldPosition, Quaternion worldRotation,
            float speed, float damage, float lifetime, float radius, Color color, Transform parent, float gravity = 0f, BulletShape shape = BulletShape.Orb, float blastRadius = 0f)
        {
            Projectile bolt = available.Count > 0 ? available.Dequeue() : EvictOldest();
            // Defensive: EvictOldest only returns null when no bolt is live, which can't happen while
            // `available` is empty (every bolt would then be live) — so this branch is effectively unreachable.
            if (bolt == null) return null;

            bolt.IsPooled = false;
            liveOrder.Add(bolt);
            bolt.Launch(this, owner, worldPosition, worldRotation, speed, damage, lifetime, radius, color, parent, gravity, shape, blastRadius);
            return bolt;
        }

        /// <summary>Called by a <see cref="Projectile"/> when it expires or hits something.</summary>
        public void Return(Projectile bolt)
        {
            // O(1) double-return guard: a bolt already idle in `available` carries IsPooled == true, so a
            // second Return (e.g. expiry and a hit resolving in the same frame) is a no-op instead of an
            // O(n) Queue.Contains scan.
            if (bolt == null || bolt.IsPooled) return;
            liveOrder.Remove(bolt);
            bolt.IsPooled = true;
            available.Enqueue(bolt);
        }

        /// <summary>Recycle the oldest live bolt to make room when the pool is fully in flight.</summary>
        private Projectile EvictOldest()
        {
            if (liveOrder.Count == 0) return null;
            var oldest = liveOrder[0];
            liveOrder.RemoveAt(0);

            // Reaching here means every bolt is in flight, so we're about to pop a still-live bolt out of
            // the world mid-travel. Cosmetic, but a sign capacity is too low — warn once (not every shot)
            // so QA can see the pop. LogWarning, not Core.Log, so it survives into release builds.
            if (!oldest.IsPooled && !warnedStarvation)
            {
                warnedStarvation = true;
                Debug.LogWarning(
                    $"[ProjectilePool] Pool starved (capacity {capacity}): recycling a live bolt mid-flight. " +
                    "Raise capacity if these pops are visible.", this);
            }

            oldest.gameObject.SetActive(false);
            oldest.transform.SetParent(transform, false);
            return oldest;
        }

        private Projectile CreateBolt(int index)
        {
            if (projectilePrefab != null)
            {
                var inst = Instantiate(projectilePrefab, transform);
                inst.name = $"Bolt {index:00}";
                return inst;
            }

            // Bolt: a glowing orb at the hit size with a SphereCollider trigger + Rigidbody and a short trail.
            // Projectile.Awake() configures the Rigidbody/collider; we only build the GameObject.
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = $"Bolt {index:00}";
            go.transform.SetParent(transform, false);
            go.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("Vfx/BoltOrb");
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = Resources.Load<Material>("Vfx/BoltTrail");
            trail.time = 0.2f;
            trail.minVertexDistance = 0.08f;
            trail.sortingOrder = -1; // under the bullets, which write depth; also keeps all trails together, then all bullets
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Replace the auto SphereCollider's role is fine, but ensure exactly the components
            // Projectile requires exist (CreatePrimitive already adds a SphereCollider).
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) go.AddComponent<Rigidbody>();

            return go.AddComponent<Projectile>();
        }
    }
}
