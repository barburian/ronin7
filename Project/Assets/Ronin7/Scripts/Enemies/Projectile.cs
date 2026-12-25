using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// A pooled energy bolt. Travels in a straight line along its own +Z at a fixed speed,
    /// applies a single <see cref="DamageType.Projectile"/> hit to the first
    /// <see cref="Health"/> it touches, and returns itself to its owning
    /// <see cref="ProjectilePool"/> on hit or when its lifetime expires. No per-shot
    /// instantiate/destroy — that allocation churn is exactly what we cannot afford on Quest.
    ///
    /// FRAME OF REFERENCE (important): a projectile simply integrates position along its local
    /// forward in <b>whatever space its transform lives in</b>. The pool/firer decides that:
    /// <list type="bullet">
    /// <item><b>Player bolts</b> are launched parented to nothing (world/real space) from the
    /// cockpit near the origin, so they fly out into rendered space and hit the rendered enemy
    /// ship colliders directly.</item>
    /// <item><b>Enemy bolts</b> are launched parented under the <c>universe</c> transform, so they
    /// share the moving-world frame with the enemy ships and travel toward the player's virtual
    /// position; their collider sweep still resolves correctly because Unity physics runs in world
    /// space and we move via <see cref="Rigidbody"/>.</item>
    /// </list>
    /// Movement uses a per-frame SphereCast sweep so fast bolts don't tunnel through thin targets.
    /// </summary>
    [DefaultExecutionOrder(50)] // after the hands took this frame's pose
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(SphereCollider))]
    public class Projectile : MonoBehaviour
    {
        private ProjectilePool pool;
        private Rigidbody body;
        private SphereCollider sphere;
        private TrailRenderer trail;
        private MeshFilter filter;
        private Mesh orbMesh;              // the pool's sphere: drones and anything without a weapon

        private GameObject owner;          // the firer, so a bolt can't damage its own shooter
        private GameObject shooter;        // the firer of a reflected bolt
        private float damage;
        private float gravity;             // P8-02c: m/s^2 downward arc (0 = straight)
        private float speed;               // units/sec along transform.forward
        private float lifeRemaining;
        private bool live;
        private BulletShape shape;
        private Transform homing;          // the player's head while the staff orb still curves, else null
        private float turnLeft;            // degrees it may still curve
        private float stuckLeft;           // seconds an arrow stays where it hit
        private float floorY;

        /// <summary>The player's own blue: the colour of a bolt that was sent back.</summary>
        internal static readonly Color ReflectedColor = new Color(0.2f, 0.7f, 1f);
        /// <summary>The staff orb flies straight from here on (m), so a late sidestep always beats it.</summary>
        internal const float CurveStop = 2.5f;
        private bool reflected;            // P3-05: already deflected by the player's blade (once per bolt)

        /// <summary>P3-05: minimum blade speed (m/s) that deflects a bolt instead of letting it through.</summary>
        public const float ReflectMinSpeed = 2.5f;
        /// <summary>A bolt or bomb blast that was batted back hits this much harder (user, Beta B4).</summary>
        public const float ReflectDamage = 2f;
        internal bool Reflected => reflected;

        private static readonly System.Collections.Generic.List<Projectile> flying = new System.Collections.Generic.List<Projectile>();

        /// <summary>Kiai Palm: deflects every enemy bolt in flight that is closing on <paramref name="player"/>. Returns how many.</summary>
        public static int ReflectIncoming(Vector3 at, GameObject player)
        {
            int n = 0;
            foreach (var p in flying)
            {
                if (!p.live || p.reflected || p.owner == player || !IsIncoming(p.transform.position, p.transform.forward, at)) continue;
                p.Reflect(player);
                n++;
            }
            return n;
        }

        /// <summary>Pure: heading toward <paramref name="target"/>, height ignored (lobbed bolts count too).</summary>
        public static bool IsIncoming(Vector3 pos, Vector3 dir, Vector3 target)
        {
            Vector3 to = target - pos;
            return to.x * dir.x + to.z * dir.z > 0f;
        }

        /// <summary>Room cleared: every bolt still in flight goes back to its pool, so a last shot can't land after the clear.
        /// Backwards because Recycle disables the bolt and OnDisable removes it from the list. Returns how many.</summary>
        public static int RecycleAll()
        {
            int n = flying.Count;
            for (int i = flying.Count - 1; i >= 0; i--) flying[i].Recycle();
            return n;
        }

        private void OnEnable() => flying.Add(this);
        private void OnDisable() => flying.Remove(this);

        /// <summary>
        /// True while this bolt sits idle in its <see cref="ProjectilePool"/>'s available queue. The
        /// pool flips it (true on enqueue, false on launch) and reads it as an O(1) guard so a
        /// double-return — e.g. lifetime expiry and a contact resolving in the same frame — can't
        /// enqueue the same bolt twice. Owned by the pool; nothing else writes it.
        /// </summary>
        public bool IsPooled { get; internal set; }

        // Reused per-frame buffer for OverlapSphereNonAlloc so the initial-overlap check costs no GC.
        private static readonly Collider[] _overlapBuf = new Collider[8];

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = true;            // we drive motion explicitly; no physics forces
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;

            sphere = GetComponent<SphereCollider>();
            sphere.isTrigger = true;            // overlap detection; we resolve damage ourselves
            trail = GetComponent<TrailRenderer>();
            filter = GetComponent<MeshFilter>();
            if (filter != null) orbMesh = filter.sharedMesh;
        }

        /// <summary>
        /// Called by the pool the moment a bolt is fired. Positions/orients the bolt, stamps its
        /// payload, and arms it. <paramref name="parent"/> selects the frame the bolt lives in
        /// (null = world/real space for player fire; the universe transform for enemy fire).
        /// </summary>
        public void Launch(ProjectilePool owningPool, GameObject firer, Vector3 worldPosition,
            Quaternion worldRotation, float boltSpeed, float boltDamage, float lifetime,
            float radius, Color color, Transform parent, float boltGravity = 0f,
            BulletShape boltShape = BulletShape.Orb, float blast = 0f)
        {
            gravity = boltGravity;
            pool = owningPool;
            owner = firer;
            speed = boltSpeed;
            damage = boltDamage;
            lifeRemaining = lifetime;
            reflected = false;
            shape = boltShape;
            BulletModels.Look look = BulletModels.LookFor(shape);
            stuckLeft = 0f;
            turnLeft = look.TurnMax;
            var cam = look.TurnRate > 0f ? Camera.main : null;
            homing = cam != null ? cam.transform : null;
            floorY = firer != null ? Mathf.Min(0f, firer.transform.position.y) : float.NegativeInfinity;
            if (filter != null) filter.sharedMesh = shape == BulletShape.Orb ? orbMesh : BulletModels.MeshFor(shape);

            transform.SetParent(parent, worldPositionStays: true);
            transform.SetPositionAndRotation(worldPosition, worldRotation);
            transform.localScale = Vector3.one * (radius * 2f);
            sphere.radius = 0.5f; // unit sphere scaled by localScale → world radius == radius

            gameObject.SetActive(true);
            if (trail != null)
            {
                trail.time = look.TrailTime;
                trail.startWidth = radius * look.TrailWidth;
                trail.endWidth = 0f;
                trail.Clear(); // pooled: no streak from where the last bolt died
            }
            SetColor(color, new Color(color.r, color.g * 0.65f, color.b * 0.5f), new Color(color.r, color.g * 0.4f, 0f, 0f)); // additive: pure gold reads green
            live = true;
            ArmBlast(blast);
            OnLaunched();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (!live)
            {
                if (stuckLeft > 0f && (stuckLeft -= dt) <= 0f) Recycle();
                return;
            }

            lifeRemaining -= dt;
            if (lifeRemaining <= 0f)
            {
                Recycle();
                return;
            }

            if (blastRadius > 0f && !reflected)
            {
                ring.widthMultiplier = RingWidth(1f - (landsIn -= dt) / flightTime);
                ring.transform.rotation = FlatRing; // the bomb tumbles, its ring does not
            }

            if (gravity > 0f)
            {
                Vector3 v = transform.forward * speed + Vector3.down * (gravity * dt);
                speed = v.magnitude;
                transform.rotation = Quaternion.LookRotation(v);
            }

            if (homing != null)
            {
                Vector3 to = homing.position + Vector3.down * Enemy.AimBelowEyes - transform.position;
                transform.rotation = Quaternion.LookRotation(Curve(transform.forward, to, BulletModels.LookFor(shape).TurnRate * dt, ref turnLeft));
            }

            float worldRadius = sphere.radius * MaxAbsScale();
            Vector3 ahead = transform.position + transform.forward * (speed * dt);
            for (int i = 0; i < BladeDamager.Active.Count; i++)
                if (MeetBlade(BladeDamager.Active[i], transform.position, ahead, worldRadius)) return;

            if (blastRadius > 0f) { FlyBomb(transform.forward * (speed * dt), worldRadius); return; }

            // Physics.SphereCast does NOT report colliders the sphere already overlaps at its origin,
            // so a bolt launched inside a target (point-blank / sudden swerve) would silently pass through.
            // Catch that case explicitly before the sweep.
            int overlapCount = Physics.OverlapSphereNonAlloc(transform.position, worldRadius, _overlapBuf, Layers.HittableMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlapCount; i++)
            {
                if (TryHit(_overlapBuf[i], transform.position, transform.forward)) return;
            }

            // Sweep from current position along forward by this frame's travel. A raycast catches
            // thin/fast hits that a pure trigger overlap could tunnel through between frames.
            Vector3 step = transform.forward * (speed * dt);
            float dist = step.magnitude;
            if (dist > 0f &&
                Physics.SphereCast(transform.position, worldRadius, transform.forward,
                    out RaycastHit hit, dist, Layers.HittableMask, QueryTriggerInteraction.Ignore))
            {
                if (TryHit(hit.collider, hit.point, transform.forward)) return;
            }

            transform.position += step;
            if (gravity > 0f && transform.position.y < floorY) // a lob that missed: it used to sink through the floor
            {
                transform.position += Vector3.up * (floorY - transform.position.y);
                Land(transform.position);
            }
        }

        /// <summary>N0-7: bats, eats or sets off this bolt when the blade crossed its path this frame. True = nothing more to do.</summary>
        internal bool MeetBlade(BladeDamager blade, Vector3 from, Vector3 to, float radius)
        {
            if (reflected || IsHolsteredBlade(blade) || !blade.Meets(from, to, radius, out Vector3 point)) return false;
            if (blastRadius > 0f)
            {
                transform.position = point;
                return TouchBomb(blade.GetComponent<Collider>(), point);
            }
            return TryHit(blade.GetComponent<Collider>(), point, transform.forward) || reflected;
        }

        private const int RingPoints = 80; // two laps: the trail texture fades out at both ends, one lap left a piece of the ring invisible
        private static readonly Quaternion FlatRing = Quaternion.LookRotation(Vector3.down, Vector3.forward); // a TransformZ line shows its face against Z
        private float blastRadius, landsIn, flightTime;
        private LineRenderer ring; // made on this pooled bolt's first bomb, then reused

        /// <summary>The floor ring of everything that hits an area.</summary>
        internal static LineRenderer NewRing(Transform parent, Material trailMaterial, Color color)
        {
            var r = new GameObject("BlastRing").AddComponent<LineRenderer>();
            r.transform.SetParent(parent, false);
            r.sharedMaterial = trailMaterial;
            r.loop = true;
            r.positionCount = RingPoints;
            r.alignment = LineAlignment.TransformZ;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.startColor = r.endColor = color;
            return r;
        }
        internal static void PlaceRing(LineRenderer r, Vector3 at, float radius)
        {
            r.transform.rotation = FlatRing;
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i * 4f * Mathf.PI / RingPoints;
                r.SetPosition(i, at + new Vector3(Mathf.Cos(a) * radius, 0.03f, Mathf.Sin(a) * radius));
            }
        }
        /// <summary>Thicker = sooner. <paramref name="t"/> 0..1 through the warning.</summary>
        internal static float RingWidth(float t) => Mathf.Lerp(0.07f, 0.16f, t);

        /// <summary>Marks where this lob really comes down (from its launch, not from what it was aimed at).</summary>
        private void ArmBlast(float radius)
        {
            blastRadius = gravity > 0f && trail != null ? radius : 0f;
            if (ring != null) ring.enabled = blastRadius > 0f;
            if (blastRadius <= 0f) return;
            float time = ShotRules.FlightTime(transform.forward, speed, gravity, transform.position.y - floorY - sphere.radius * MaxAbsScale()); // its underside touches first
            Vector3 at = transform.position + Vector3.ProjectOnPlane(transform.forward, Vector3.up) * (speed * time);
            at.y = floorY;
            landsIn = flightTime = time;
            if (ring == null)
            {
                ring = NewRing(transform, trail.sharedMaterial, Enemy.OpenColor);
            }
            PlaceRing(ring, at, radius);
        }

        private static readonly RaycastHit[] _sweepBuf = new RaycastHit[16];

        /// <summary>One frame of a bomb: it goes off on the nearest thing in its way, also on what an ordinary bolt flies through (walls, floor).</summary>
        internal void FlyBomb(Vector3 step, float radius)
        {
            Vector3 from = transform.position;
            int n = Physics.OverlapSphereNonAlloc(from, radius, _overlapBuf, Layers.HittableMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (TouchBomb(_overlapBuf[i], _overlapBuf[i].ClosestPoint(from))) return;

            n = Physics.SphereCastNonAlloc(from, radius, step.normalized, _sweepBuf, step.magnitude, Layers.HittableMask, QueryTriggerInteraction.Ignore);
            int first = -1;
            for (int i = 0; i < n; i++)
                if (_sweepBuf[i].distance > 0f && (first < 0 || _sweepBuf[i].distance < _sweepBuf[first].distance) && SetsOff(_sweepBuf[i].collider)) first = i;
            if (first >= 0 && TouchBomb(_sweepBuf[first].collider, _sweepBuf[first].point)) return;

            transform.position = from + step;
            if (transform.position.y - radius < floorY) Blast(new Vector3(transform.position.x, floorY, transform.position.z)); // a floor without a collider
        }

        /// <summary>Everything solid sets a bomb off, and blades and bodies even as triggers. Not whoever threw or batted it, nor what that player holds.</summary>
        private bool SetsOff(Collider c)
        {
            if (owner != null && c.transform.IsChildOf(owner.transform)) return false;
            bool blade = c.GetComponentInParent<BladeDamager>() != null;
            if (reflected && (blade || c.GetComponentInParent<Grabbable>() != null)) return false;
            return !c.isTrigger || blade || c.GetComponentInParent<Health>() != null;
        }

        /// <summary>A fast swing bats the bomb back, any other contact sets it off. True = nothing more to do this frame.</summary>
        private bool TouchBomb(Collider c, Vector3 point)
        {
            if (!SetsOff(c)) return false;
            var blade = c.GetComponentInParent<BladeDamager>();
            if (blade != null && blade.CanParry && blade.Speed >= ReflectMinSpeed && !IsHolsteredBlade(blade))
            {
                var mods = blade.GetComponentInParent<PlayerCombatModifiers>();
                Reflect(mods != null ? mods.gameObject : blade.transform.root.gameObject);
            }
            else Blast(point);
            return true;
        }

        /// <summary>One hit on everyone inside the ring round <paramref name="at"/>: the player, or the enemies once it was batted back.
        /// Cover does not shelter anyone: the ring is the whole truth.</summary>
        private void Blast(Vector3 at)
        {
            live = false; // before any damage: a kill can clear the room
            Health player = MeleeAttacker.FindPlayer(Health.Active);
            if (reflected)
            {
                for (int i = Health.Active.Count - 1; i >= 0; i--)
                {
                    if (i >= Health.Active.Count) continue; // a death took more than one off the list
                    Health h = Health.Active[i];
                    if (h == player || !h.IsAlive || !ShotRules.InBlast(at, h.transform.position, blastRadius)) continue;
                    Hurt(h, at, (h.transform.position - at).normalized);
                    OnHit(at, h);
                }
            }
            else if (player != null && player.IsAlive)
            {
                var cam = Camera.main;
                Vector3 p = cam != null ? cam.transform.position : player.transform.position; // the head: the rig root can be metres off
                if (ShotRules.InBlast(at, p, blastRadius) && !IncomingGuard.TryBlock(owner, at, false))
                {
                    player.ApplyDamage(new DamageInfo(damage, at, Vector3.up, owner, DamageType.Projectile));
                    OnHit(at, player);
                    if (!player.IsInvulnerable) EventBus.Publish(new PlayerHit(damage, at, owner != null ? owner.transform.position : at));
                }
            }
            Land(at);
        }

        /// <summary>Pure: <paramref name="dir"/> bent toward <paramref name="to"/> by at most <paramref name="step"/> degrees and what is
        /// <paramref name="left"/> of the total. Straight once closer than <see cref="CurveStop"/> or flown past.</summary>
        internal static Vector3 Curve(Vector3 dir, Vector3 to, float step, ref float left)
        {
            if (to.sqrMagnitude < CurveStop * CurveStop || Vector3.Dot(dir, to) <= 0f) left = 0f;
            if (left <= 0f) return dir;
            Vector3 bent = Vector3.RotateTowards(dir, to.normalized, Mathf.Min(step, left) * Mathf.Deg2Rad, 0f);
            left -= Vector3.Angle(dir, bent);
            return bent;
        }

        /// <summary>Ends on something solid: an arrow stays stuck for a moment, the rest go straight back to the pool.</summary>
        private void Land(Vector3 point)
        {
            EventBus.Publish(new ProjectileImpact(point, shape, reflected));
            stuckLeft = BulletModels.LookFor(shape).Stick;
            if (stuckLeft > 0f) live = false; else Recycle();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!live) return;
            if (blastRadius > 0f) TouchBomb(other, other.ClosestPoint(transform.position));
            else TryHit(other, transform.position, transform.forward);
        }

        /// <summary>
        /// Pure decision: should this bolt damage <paramref name="hitRoot"/>? False if the firer is
        /// shooting itself (or its own children), if the target is already dead, or if no target exists.
        /// </summary>
        public static bool ShouldDamage(GameObject owner, Transform hitRoot, bool targetAlive)
        {
            if (hitRoot == null) return false;
            if (owner != null && hitRoot.IsChildOf(owner.transform)) return false;
            return targetAlive;
        }

        /// <summary>R10: any HELD parrying blade moving slower than <see cref="ReflectMinSpeed"/> blocks the bolt harmlessly
        /// (a holstered blade does not shield the player: it takes the old path). A shield absorbs held or not (A15.7).</summary>
        internal static bool BladeAbsorbs(bool isShield, float bladeSpeed, bool held) =>
            bladeSpeed < ReflectMinSpeed && (isShield || held);

        // Blades with no Grabbable (no holster/hand semantics) count as held.
        /// <summary>A holstered katana (unheld, still parented to the rig) must not reflect when the player moves fast;
        /// a thrown blade (unheld, unparented) still can.</summary>
        internal static bool BladeCanReflect(bool held, bool parented) => held || !parented;

        private static bool IsHolsteredBlade(BladeDamager blade)
        {
            var grab = blade.GetComponentInParent<Grabbable>();
            return grab != null && !BladeCanReflect(grab.IsHeld, grab.transform.parent != null);
        }

        private static bool IsHeld(BladeDamager blade)
        {
            var grab = blade.GetComponentInParent<Grabbable>();
            return grab == null || grab.IsHeld;
        }

        /// <summary>
        /// Resolve a contact: ignore the firer (and its children), apply damage to the first
        /// <see cref="Health"/> found up the hierarchy, then recycle. Returns true if the bolt
        /// was consumed (so the caller stops moving it this frame).
        /// </summary>
        private bool TryHit(Collider other, Vector3 point, Vector3 dir)
        {
            if (other == null) return false;
            if (other.GetComponentInParent<Cover>() != null) // cover stops every bolt, sent back or not
            {
                Land(point);
                return true;
            }

            var blade = other.GetComponentInParent<BladeDamager>();
            if (blade != null && !blade.CanParry) return false; // A15.4: passes through a non-parrying blade, keeps flying
            if (blade == null)
            {
                // P9-02c: the polearm / shield grip is not a face: the bolt flies on instead of hurting the wielder.
                var gear = other.GetComponentInParent<Grabbable>();
                if (gear != null && gear.GetComponentInChildren<HeldOnlyBlade>(true) != null) return false;
            }
            if (!reflected)
            {
                if (blade != null && BladeAbsorbs(blade.IsShield, blade.Speed, IsHeld(blade)))
                {
                    EventBus.Publish(new ProjectileImpact(point, shape, reflected)); // A15.7 / R10: a slow shield or held blade eats the bolt, no damage, no PlayerHit
                    Recycle();
                    return true;
                }
                if (blade != null && blade.Speed >= ReflectMinSpeed && !IsHolsteredBlade(blade))
                {
                    var mods = blade.GetComponentInParent<PlayerCombatModifiers>();
                    Reflect(mods != null ? mods.gameObject : blade.transform.root.gameObject);
                    return false; // deflected, not consumed: keep flying
                }
            }

            var damageable = other.GetComponentInParent<Health>();
            if (!ShouldDamage(owner, other.transform, damageable?.IsAlive ?? false)) return false;
            if (other.GetComponentInParent<CharacterController>() != null && IncomingGuard.TryBlock(owner, point, false))
            {
                EventBus.Publish(new ProjectileImpact(point, shape, reflected)); // P10-04a Spirit Blade guard eats the bolt: no damage, no PlayerHit
                Recycle();
                return true;
            }

            Hurt(damageable, point, dir);
            OnHit(point, damageable);
            if (other.GetComponentInParent<CharacterController>() != null && !(damageable is Health h && h.IsInvulnerable))
                EventBus.Publish(new PlayerHit(damage, point, owner != null ? owner.transform.position : point));
            EventBus.Publish(new ProjectileImpact(point, shape, reflected));
            Recycle();
            return true;
        }

        /// <summary>B5: who fired the shot that is doing damage right now, if the player had sent it back. Read while a death is announced.</summary>
        public static GameObject ReturnedTo { get; private set; }

        private void Hurt(Health h, Vector3 point, Vector3 dir)
        {
            ReturnedTo = reflected ? shooter : null;
            try { h.ApplyDamage(new DamageInfo(damage, point, dir, owner, DamageType.Projectile)); }
            finally { ReturnedTo = null; }
        }

        /// <summary>Pure (P3-05): unit direction from the bolt to its target; zero distance reverses the current direction.</summary>
        public static Vector3 ReflectDirection(Vector3 boltPos, Vector3 targetPos, Vector3 currentDir)
        {
            Vector3 d = targetPos - boltPos;
            return d.sqrMagnitude < 1e-8f ? -currentDir : d.normalized;
        }

        /// <summary>
        /// P3-05: the player's blade deflects this bolt. Ownership passes to <paramref name="playerRoot"/>
        /// (so the hit reaches Health as a player-sourced Projectile hit, which Reflect weakness exploits),
        /// it re-aims at the original firer, flies at double speed and hits for <see cref="ReflectDamage"/>. Once per bolt.
        /// </summary>
        internal void Reflect(GameObject playerRoot)
        {
            GameObject firer = owner;
            Vector3 aim = firer == null ? transform.position
                : firer.TryGetComponent(out Collider c) ? c.bounds.center : firer.transform.position + Vector3.up;
            transform.rotation = Quaternion.LookRotation(ReflectDirection(transform.position, aim, transform.forward));
            owner = playerRoot;
            shooter = firer;
            if (ring != null) ring.enabled = false;
            speed *= 2f;
            damage *= ReflectDamage;
            gravity = 0f;
            homing = null;
            reflected = true;
            EventBus.Publish(new ShotReflected());
            SetColor(ReflectedColor, ReflectedColor, new Color(ReflectedColor.r, ReflectedColor.g, ReflectedColor.b, 0f));
        }

        private void Recycle()
        {
            live = false;
            gameObject.SetActive(false);
            transform.SetParent(pool != null ? pool.transform : null, worldPositionStays: false);
            if (pool != null) pool.Return(this);
        }

        /// <summary>Largest absolute axis scale, so the SphereCast radius matches the rendered size under any parent scaling.</summary>
        private float MaxAbsScale()
        {
            Vector3 s = transform.lossyScale;
            return Mathf.Max(Mathf.Abs(s.x), Mathf.Max(Mathf.Abs(s.y), Mathf.Abs(s.z)));
        }

        private void SetColor(Color color, Color trailStart, Color trailEnd)
        {
            if (trail != null) { trail.startColor = trailStart; trail.endColor = trailEnd; }
            var r = GetComponentInChildren<Renderer>();
            if (r == null) return;
            RendererTint.Apply(r, color);
        }

        // --- FX/SFX hooks: overridable so art/audio can extend without touching the core loop. ---

        /// <summary>Called once the bolt is positioned and armed. Hook muzzle flash / fire SFX here.</summary>
        protected virtual void OnLaunched() { }

        /// <summary>Called when the bolt strikes a damageable. Hook impact VFX / hit SFX here.</summary>
        protected virtual void OnHit(Vector3 point, Health target) { }
    }

    /// <summary>B5: the player sent an enemy shot back.</summary>
    public readonly struct ShotReflected { }

    /// <summary>Published when any bolt (player or enemy) strikes a damageable. For impact SFX + VFX.</summary>
    public readonly struct ProjectileImpact
    {
        public readonly Vector3 WorldPoint;
        public readonly BulletShape Shape;
        /// <summary>The player had sent it back.</summary>
        public readonly bool Reflected;
        public ProjectileImpact(Vector3 worldPoint, BulletShape shape = BulletShape.Orb, bool reflected = false)
        { WorldPoint = worldPoint; Shape = shape; Reflected = reflected; }
    }
}
