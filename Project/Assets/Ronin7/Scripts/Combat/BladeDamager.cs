using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Ronin7.Core;
using UnityEngine;

[assembly: InternalsVisibleTo("Ronin7.Tests.EditMode")]
// P4-01: RunDirector (Ronin7.Flow) is the sole writer of PlayerCombatModifiers.SetBoon.
[assembly: InternalsVisibleTo("Ronin7.Flow")]

namespace Ronin7.Combat
{
    /// <summary>
    /// Sits on the blade collider (a trigger). Samples its own speed and, on contact with a
    /// <see cref="Health"/>, deals damage scaled by swing speed. Ignores the wielder so you
    /// can't cut yourself, and hits each target at most once per swing (until the blade slows
    /// below minSwingSpeed, or hitCooldown elapses), while still landing on every other target
    /// it touches in that swing.
    ///
    /// The blade is a trigger on a kinematic hand-parented body, so it passes through enemies.
    /// Because a fast swing can jump past a thin target between steps, LateUpdate also sweeps a
    /// few points along the blade from last frame's pose to this frame's (covers rotation arcs).
    /// The trigger and the sweep share the same per-swing dedup, so nothing is double-damaged.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class BladeDamager : MonoBehaviour
    {
        [Tooltip("Optional explicit definition; otherwise taken from a Sword on a parent.")]
        [SerializeField] private WeaponDefinition definitionOverride;

        [Tooltip("Exponential smoothing on the measured blade speed (0 = raw/spike-prone, 1 = frozen). " +
                 "Rejects single-frame tracking spikes so a stutter can't inflate damage.")]
        [SerializeField, Range(0f, 1f)] private float speedSmoothing = 0.5f;

        [Header("Swept hits")]
        [Tooltip("Points sampled base→tip along the blade and swept each frame. Each costs one SphereCast per frame while swinging.")]
        [SerializeField, Range(2, 5)] private int sweepSamples = 4;
        [Tooltip("World radius (m) of each swept sample — roughly half the blade width.")]
        [SerializeField] private float sweepRadius = 0.02f;
        [Tooltip("A sample moving further than this (m) in one frame is a teleport (grab, respawn), not a swing: skip the sweep.")]
        [SerializeField] private float maxSweepPerFrame = 1f;

        private const int MaxSamples = 5;
        private const int HitBufferSize = 8;

        private WeaponDefinition definition;
        private Vector3 lastPos;
        private Vector3 lastSpeedPos; // A15.6: where the swing speed was last sampled (mid damage zone for thrust weapons)
        private float speed;
        private Vector3 bladeVel; // raw world velocity (real time), for the thrust test
        // Per-swing dedup shared by OnTriggerEnter and the sweep. Cleared when the swing ends
        // (speed < minSwingSpeed), so it never accumulates stale/destroyed Health refs.
        private readonly Dictionary<Health, float> lastHitTimes = new();
        private PlayerCombatModifiers wielderMods;

        private BoxCollider box;
        private int sweepMask;
        private bool havePrevSamples;
        private readonly Vector3[] prevSamples = new Vector3[MaxSamples];
        private readonly Vector3[] curSamples = new Vector3[MaxSamples];
        private static readonly RaycastHit[] sweepHits = new RaycastHit[HitBufferSize];

        /// <summary>P4-08: the weapon stats this blade reads at hit time.</summary>
        public WeaponDefinition Definition => definition;

        /// <summary>A15.4: false for a weapon that cannot parry (Whip, Polearm). No definition = parries.</summary>
        public bool CanParry => definition == null || definition.canParry;

        /// <summary>A15.4: stagger scale for a normal parry with this blade (1 with no definition).</summary>
        public float ParryStagger => definition != null ? definition.parryStagger : 1f;

        /// <summary>A15.7: the player's shield: parries but deals no damage. A slow one absorbs bolts (Projectile.TryHit).</summary>
        public bool IsShield => definition != null && definition.canParry && definition.maxDamage <= 0f;

        /// <summary>P4-08: swaps the loadout in after scene load. Awake resolves <see cref="Sword.Definition"/>
        /// before RunDirector knows the run's loadout, so RunDirector.ApplyBoonInventoryToRig calls this. Null is ignored.</summary>
        public void SetDefinition(WeaponDefinition def)
        {
            if (def != null) definition = def;
        }

        /// <summary>A13.5: world length of the blade box (the swept hit reach).</summary>
        public float WorldLength
        {
            get
            {
                var b = box != null ? box : GetComponent<BoxCollider>();
                return b == null ? 0f : b.size.z * Mathf.Abs(transform.lossyScale.z);
            }
        }

        /// <summary>A13.5: rescales this blade (visual cube + trigger + sweep, they share the transform) to
        /// <paramref name="worldLength"/> metres, keeping the base end fixed. Z-along-blade, unrotated cube only.</summary>
        public void SetBladeLength(float worldLength)
        {
            var b = box != null ? box : GetComponent<BoxCollider>();
            float parentScale = transform.parent != null ? Mathf.Abs(transform.parent.lossyScale.z) : 1f;
            if (b == null || worldLength <= 0f || parentScale <= 0f) return;
            ScaleBlade(transform.localPosition.z, transform.localScale.z, b.center.z, b.size.z, parentScale, worldLength,
                out float pz, out float sz);
            transform.localScale = new Vector3(transform.localScale.x, transform.localScale.y, sz);
            transform.localPosition = new Vector3(transform.localPosition.x, transform.localPosition.y, pz);
            havePrevSamples = false; // the sweep must not span the resize
        }

        /// <summary>Pure: new local z position / scale that give the blade <paramref name="worldLength"/> with its base fixed.</summary>
        internal static void ScaleBlade(float posZ, float scaleZ, float centerZ, float sizeZ, float parentScaleZ,
            float worldLength, out float newPosZ, out float newScaleZ)
        {
            float f = worldLength / (sizeZ * scaleZ * parentScaleZ);
            newScaleZ = scaleZ * f;
            float baseOffset = centerZ - sizeZ * 0.5f; // base face in blade-local space
            newPosZ = posZ + (scaleZ - newScaleZ) * baseOffset;
        }

        /// <summary>Current blade speed in m/s (world), exponentially smoothed.</summary>
        public float Speed => speed;

        /// <summary>Every blade that can hit or bat right now.</summary>
        public static readonly List<BladeDamager> Active = new();
        private Matrix4x4 lastWorldToLocal = Matrix4x4.identity; // the blade's pose at the end of the last frame

        private void OnDisable() => Active.Remove(this);

        private Grabbable grabbable;
        /// <summary>N0-6: hangs at the hip. It turns with the player there, which is no swing. A thrown blade has no parent.</summary>
        private bool Holstered => grabbable != null && !grabbable.IsHeld && grabbable.transform.parent != null;

        /// <summary>N0-7: did a ball flying <paramref name="from"/> to <paramref name="to"/> this frame meet the blade, which moved too?
        /// The trigger alone only looks 50 times a second: a 16 m/s bolt jumps over a 5 cm blade between two looks.</summary>
        public bool Meets(Vector3 from, Vector3 to, float radius, out Vector3 point)
        {
            point = to;
            if (box == null || !box.enabled) return false;
            Vector3 a = lastWorldToLocal.MultiplyPoint3x4(from), b = transform.InverseTransformPoint(to), s = transform.lossyScale;
            var grown = new Bounds(box.center, box.size + 2f * radius * new Vector3(1f / Mathf.Abs(s.x), 1f / Mathf.Abs(s.y), 1f / Mathf.Abs(s.z)));
            float length = (b - a).magnitude, at = 0f;
            if (!grown.Contains(a) && (length < 1e-5f || !grown.IntersectRay(new Ray(a, b - a), out at) || at > length)) return false;
            point = Vector3.Lerp(from, to, length < 1e-5f ? 1f : at / length);
            return true;
        }

        /// <summary>P4-04: raw world blade velocity (real time).</summary>
        public Vector3 Velocity => bladeVel;

        /// <summary>N4: a polearm pushed forward more than sideways runs its enemy through instead of cutting it.</summary>
        public bool Thrusting
        {
            get
            {
                WorldEndpoints(out Vector3 a, out Vector3 b);
                float along = Vector3.Dot(bladeVel, (b - a).normalized);
                return definition != null && IsThrust(definition.thrustDamage, along) && along > 0.7f * bladeVel.magnitude;
            }
        }

        /// <summary>N4: where the tip went in the last frame (world metres).</summary>
        public Vector3 Swing { get; private set; }

        /// <summary>P4-04 S5: the rig that last grabbed this sword. Kept while thrown, so a thrown blade still
        /// skips its owner and credits him as <see cref="DamageInfo.Source"/>.</summary>
        public Transform WielderRoot { get; private set; }

        /// <summary>P4-04: world base and tip of the blade (box ends along its longest axis).</summary>
        public void WorldEndpoints(out Vector3 baseWorld, out Vector3 tipWorld)
        {
            if (box == null) { baseWorld = tipWorld = transform.position; return; }
            BladeEndpoints(box.center, box.size, out Vector3 a, out Vector3 b);
            baseWorld = transform.TransformPoint(a);
            tipWorld = transform.TransformPoint(b);
        }

        /// <summary>P4-04 S4: what a full-speed swing would deal, whatever the speed now (maxDamage x the wielder's
        /// <see cref="PlayerCombatModifiers.DamageMultiplier"/>), without consuming any skill bonus.</summary>
        public float FullHitDamage()
        {
            if (definition == null) return 0f;
            var mods = Mods();
            return definition.maxDamage * (mods != null ? mods.DamageMultiplier : 1f);
        }

        private void Awake()
        {
            definition = definitionOverride != null
                ? definitionOverride
                : GetComponentInParent<Sword>()?.Definition;
            lastPos = transform.position;
            box = GetComponent<BoxCollider>();
            // Same layers the blade's trigger can touch, so the sweep and OnTriggerEnter agree.
            for (int l = 0; l < 32; l++)
                if (!Physics.GetIgnoreLayerCollision(gameObject.layer, l)) sweepMask |= 1 << l;
            grabbable = GetComponentInParent<Grabbable>();
            if (grabbable != null) grabbable.Grabbed += OnGrabbed;
            // NOTE: the wielder's PlayerCombatModifiers is resolved lazily in OnTriggerEnter, not here.
            // At Awake the sword is an unparented world Grabbable (transform.root == the sword itself),
            // so there is no rig above it to find yet; it is only reparented under the hand on grab.
        }

        private void OnGrabbed(Transform hand)
        {
            if (hand.root == WielderRoot) return;
            WielderRoot = hand.root;
            wielderMods = null; // re-resolve against the new wielder
        }

        // While held the rig is transform.root; while thrown (S5) the stored wielder stands in for it.
        private Transform OwnerRoot => WielderRoot != null ? WielderRoot : transform.root;

        private void FixedUpdate()
        {
            Vector3 speedPos = SpeedPoint();
            speed = SmoothSpeed(lastSpeedPos, speedPos, RealFixedDt(Time.fixedDeltaTime, Time.timeScale), speed, speedSmoothing);
            if (Holstered) speed = 0f;
            lastSpeedPos = speedPos;
            float realDt = RealFixedDt(Time.fixedDeltaTime, Time.timeScale);
            if (realDt > 0f) bladeVel = (transform.position - lastPos) / realDt;
            lastPos = transform.position;
            if (definition != null) ResetIfSwingEnded(lastHitTimes, speed, definition.minSwingSpeed);
        }

        /// <summary>A15.6: swing speed is read at the middle of the damage zone for a thrust weapon (leverage along the
        /// pole, like the katana's mid-blade pivot); everything else, and bladeVel, reads the transform (the hand).</summary>
        private Vector3 SpeedPoint()
            => box != null && definition != null && definition.thrustDamage > 0f
                ? transform.TransformPoint(box.center) : transform.position;

        /// <summary>A15.6: what a hit reports as <see cref="DamageInfo.Speed"/>: a thrust reports real hand speed
        /// (HeavyBreak resists it), a swing the smoothed swing speed.</summary>
        internal static float HitSpeed(bool thrust, float swingSpeed, Vector3 handVelocity)
            => thrust ? handVelocity.magnitude : swingSpeed;

        // Re-enabling (tracking regained, pause ended) must start a fresh swing: the pose may have
        // jumped while disabled, and a stale lastPos would read that jump as a max-speed flick.
        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            lastWorldToLocal = transform.worldToLocalMatrix;
            havePrevSamples = false;
            Swing = Vector3.zero;
            lastPos = transform.position;
            lastSpeedPos = SpeedPoint();
            speed = 0f;
            lastHitTimes.Clear();
        }

        // LateUpdate, not FixedUpdate: the tracked hand pose is written at render rate (Update /
        // before-render), and 50 Hz physics only sees every ~1.5th frame of it. Sweeping the final
        // per-frame pose means hits line up with the blade the player actually sees.
        private void LateUpdate()
        {
            lastWorldToLocal = transform.worldToLocalMatrix;
            if (box == null || definition == null || definition.maxDamage <= 0f) return; // A15.7: a shield casts nothing

            int n = Mathf.Clamp(sweepSamples, 2, MaxSamples);
            BladeEndpoints(box.center, box.size, out Vector3 a, out Vector3 b);
            Vector3 wa = transform.TransformPoint(a), wb = transform.TransformPoint(b);
            for (int i = 0; i < n; i++) curSamples[i] = SamplePoint(wa, wb, i, n);

            if (havePrevSamples) Swing = curSamples[n - 1] - prevSamples[n - 1];

            // Below swing speed nothing can deal damage, so don't pay for casts. P4-02: same effective
            // (EdgeSensitivity-scaled) minimum as DamageForSpeed.
            if (havePrevSamples && speed >= definition.minSwingSpeed * ThresholdScale())
            {
                for (int i = 0; i < n; i++) Sweep(prevSamples[i], curSamples[i]);
            }

            for (int i = 0; i < n; i++) prevSamples[i] = curSamples[i];
            havePrevSamples = true;
        }

        private float nextWorldHitAt;

        // P5-03: the sweep already casts against everything; a static, Health-less hit becomes a decal cue (no extra queries).
        private void TryWorldHit(in RaycastHit hit)
        {
            if (Time.unscaledTime < nextWorldHitAt) return;
            var col = hit.collider;
            if (col.isTrigger || col.attachedRigidbody != null || col.transform.root == OwnerRoot
                || col.GetComponentInParent<Health>() != null) return;
            nextWorldHitAt = Time.unscaledTime + 0.15f;
            EventBus.Publish(new SwordWorldHit(hit.point, hit.normal));
        }

        private void Sweep(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 1e-4f || dist > maxSweepPerFrame) return;

            int hits = Physics.SphereCastNonAlloc(from, sweepRadius, delta / dist, sweepHits, dist,
                sweepMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < hits; i++)
            {
                // distance 0 = already overlapping at the sweep start: OnTriggerEnter owns entry
                // contacts, and skipping these stops a blade resting inside a body from re-hitting.
                if (sweepHits[i].distance <= 0f) continue;
                TryWorldHit(sweepHits[i]);
                TryHit(sweepHits[i].collider, sweepHits[i].point);
            }
        }

        /// <summary>
        /// Local-space ends of a box blade: the two face centres along its longest axis. Pure so the
        /// sample geometry is unit-testable without a collider.
        /// </summary>
        internal static void BladeEndpoints(Vector3 center, Vector3 size, out Vector3 a, out Vector3 b)
        {
            Vector3 axis = size.z >= size.x && size.z >= size.y ? new Vector3(0f, 0f, size.z)
                         : size.y >= size.x ? new Vector3(0f, size.y, 0f)
                         : new Vector3(size.x, 0f, 0f);
            a = center - axis * 0.5f;
            b = center + axis * 0.5f;
        }

        /// <summary>Sample <paramref name="i"/> of <paramref name="count"/>, evenly spaced from a to b inclusive.</summary>
        internal static Vector3 SamplePoint(Vector3 a, Vector3 b, int i, int count)
            => count <= 1 ? b : Vector3.Lerp(a, b, (float)i / (count - 1));

        /// <summary>
        /// Ends the swing (clearing the per-swing hit set so every target can be hit again) once the
        /// blade has slowed below <paramref name="minSwingSpeed"/>. Returns whether it reset.
        /// </summary>
        internal static bool ResetIfSwingEnded(Dictionary<Health, float> lastHitTimes, float speed, float minSwingSpeed)
        {
            if (speed >= minSwingSpeed) return false;
            if (lastHitTimes.Count > 0) lastHitTimes.Clear();
            return true;
        }

        /// <summary>
        /// One exponential-moving-average step over the raw frame-to-frame blade speed. Pure and
        /// stateless so it can be unit-tested without the physics loop. A single spurious tracking
        /// spike only contributes (1 - <paramref name="smoothing"/>) to the result, so a stutter
        /// frame can't inflate the speed (and therefore the damage) it feeds.
        ///
        /// DEVIATION: public rather than internal (unlike this class's other pure helpers) so
        /// <c>Ronin7.Enemies.MeleeAttacker</c>'s enemy-side swing-speed tracker (G4 Blade Clash) can
        /// reuse the exact same math instead of duplicating it — Enemies cannot see Combat internals.
        /// </summary>
        public static float RealFixedDt(float fixedDt, float timeScale) => timeScale > 0f ? fixedDt / timeScale : 0f;

        /// <summary>
        /// Real (unscaled) seconds between physics steps: TimeScaleArbiter shrinks fixedDeltaTime by
        /// timeScale, so dividing it back out keeps swing speed independent of Overdrive (BUG-21).
        /// 0 when paused, which <see cref="SmoothSpeed"/> treats as "keep previous speed".
        /// </summary>
        public static float SmoothSpeed(Vector3 from, Vector3 to, float dt, float previousSpeed, float smoothing)
        {
            if (dt <= 0f) return previousSpeed;
            float instantaneous = (to - from).magnitude / dt;
            return Mathf.Lerp(instantaneous, previousSpeed, smoothing);
        }

        /// <summary>
        /// Applies the wielder's <see cref="PlayerCombatModifiers.DamageMultiplier"/> to a base damage
        /// amount. Pure/stateless so the multiplier math (e.g. Ch7's weakpoint-sight 2x) is
        /// unit-testable without a physics trigger, mirroring <see cref="SmoothSpeed"/>.
        /// </summary>
        internal const float PrecisionBaseMultiplier = 1.25f;
        internal const float PrecisionSightMultiplier = 2f;

        /// <summary>Head = hit point in the top 20% of the victim's bounds; thrust = blade velocity within ~46 deg of its axis.</summary>
        internal static bool IsPrecisionHit(float hitY, Bounds victimBounds, Vector3 bladeVel, Vector3 bladeAxis, bool directionBonus = true)
        {
            if (hitY >= victimBounds.max.y - 0.2f * victimBounds.size.y) return true;
            return directionBonus && Vector3.Dot(bladeVel.normalized, bladeAxis) > 0.7f; // zero velocity normalizes to zero -> false
        }

        /// <summary>A15.6: speed (m/s) along the pole at which a thrust weapon's flat thrust damage applies.</summary>
        internal const float ThrustMinSpeed = 2f;

        /// <summary>A15.6 / R3: a weapon with thrustDamage &gt; 0 thrusts when pushed forward along its axis at
        /// least <see cref="ThrustMinSpeed"/>. Only a forward push counts (dot &gt;= 2, never its absolute value).</summary>
        internal static bool IsThrust(float thrustDamage, float speedAlongAxis) => thrustDamage > 0f && speedAlongAxis >= ThrustMinSpeed;

        /// <summary>Damage before the wielder multiplier and precision: flat thrust damage, else the swing curve.</summary>
        internal static float BaseDamage(WeaponDefinition def, float speed, float thresholdScale, float speedAlongAxis)
            => IsThrust(def.thrustDamage, speedAlongAxis) ? def.thrustDamage : def.DamageForSpeed(speed, thresholdScale);

        /// <summary>Precision hits get 1.25x (2x with Weakpoint Sight); body hits are untouched.</summary>
        internal static float PrecisionMultiplier(bool precision, bool sightActive)
            => PrecisionMultiplier(precision, sightActive, 0f);

        /// <summary>P4-02 Precision: the boon bonus (0.75 at most) adds to the base 1.25x, or to Sight's 2x (B6-5: it added nothing there).</summary>
        internal static float PrecisionMultiplier(bool precision, bool sightActive, float precisionBonus)
            => !precision ? 1f : (sightActive ? PrecisionSightMultiplier : PrecisionBaseMultiplier)
                + Mathf.Clamp(precisionBonus, 0f, PrecisionSightMultiplier - PrecisionBaseMultiplier);

        // Resolved lazily: at Awake the sword is unparented, the rig only sits above it once grabbed.
        private PlayerCombatModifiers Mods()
        {
            if (wielderMods == null) wielderMods = OwnerRoot.GetComponentInParent<PlayerCombatModifiers>();
            return wielderMods;
        }

        private float ThresholdScale()
        {
            var mods = Mods();
            return mods != null ? WeaponDefinition.EdgeThresholdScale(mods.Boon(BoonEffectKind.EdgeSensitivity)) : 1f;
        }

        internal static float ApplyWielderMultiplier(float baseDamage, float multiplier) => baseDamage * multiplier;

        /// <summary>
        /// Per-target hit debounce: registers a hit for <paramref name="target"/> at <paramref name="now"/>
        /// if its last hit was at least <paramref name="cooldown"/> ago (or never), returning whether the
        /// hit should land. Keyed per target so one swing can hit multiple enemies while still rate-limiting
        /// repeat hits on the same one. Pure/stateless over the passed-in map, mirroring <see cref="SmoothSpeed"/>.
        /// </summary>
        internal static bool TryRegisterHit(Dictionary<Health, float> lastHitTimes, Health target, float now, float cooldown)
        {
            if (lastHitTimes.TryGetValue(target, out float last) && now - last < cooldown) return false;
            lastHitTimes[target] = now;
            return true;
        }

        // A15.6: a thrust weapon's pivot is the grip, 0.85 m behind its damage zone: measure from the zone centre.
        private void OnTriggerEnter(Collider other)
            => TryHit(other, other.ClosestPoint(box != null && definition != null && definition.thrustDamage > 0f
                ? transform.TransformPoint(box.center) : transform.position));

        /// <summary>The blade whose hit is being applied right now (null otherwise): tells the haptics which hand struck.</summary>
        public static BladeDamager Striking { get; internal set; }

        // Shared by the trigger and the sweep so both go through the same per-swing dedup.
        private void TryHit(Collider other, Vector3 point)
        {
            Striking = this;
            try { Hit(other, point); }
            finally { Striking = null; }
        }

        private void Hit(Collider other, Vector3 point)
        {
            if (definition == null || definition.maxDamage <= 0f) return; // A15.7: a shield deals nothing (and must not spend a Riposte)

            var health = other.GetComponentInParent<Health>();
            if (health == null || !health.IsAlive) return;

            // Don't damage whoever is holding the sword (sword is parented under them).
            if (((Component)health).transform.root == OwnerRoot) return;

            if (!TryRegisterHit(lastHitTimes, health, TimeScaleArbiter.PlayerTime, definition.hitCooldown)) return;

            // Resolve the wielder's modifiers at hit time: while held, transform.root is the rig, so its
            // PlayerCombatModifiers (e.g. Ch7 weakpoint-sight) is reachable. Null (unheld / no rig) => 1x.
            Mods();
            Vector3 axis = Vector3.forward;
            if (box != null)
            {
                BladeEndpoints(box.center, box.size, out Vector3 la, out Vector3 lb);
                axis = (transform.TransformPoint(lb) - transform.TransformPoint(la)).normalized;
            }
            float along = box != null ? Vector3.Dot(bladeVel, axis) : 0f;
            float dmg = BaseDamage(definition, speed, ThresholdScale(), along);
            if (dmg <= 0f) return; // a slow touch: DamageMultiplierFor below spends one-time bonuses (Riposte, Quick Draw, relics)
            float hitSpeed = HitSpeed(IsThrust(definition.thrustDamage, along), speed, bladeVel);
            float postureScale = 1f;
            dmg = ApplyWielderMultiplier(dmg, wielderMods != null ? wielderMods.DamageMultiplierFor(health.gameObject, out postureScale) : 1f);
            if (box != null)
            {
                // R3: a thrust weapon (thrustDamage > 0) has no direction bonus, but the head still counts.
                bool precision = IsPrecisionHit(point.y, other.bounds, bladeVel, axis, definition.thrustDamage <= 0f);
                dmg *= PrecisionMultiplier(precision, wielderMods != null && wielderMods.WeakpointSightActive,
                    wielderMods != null ? wielderMods.Boon(BoonEffectKind.Precision) : 0f);
            }
            if (dmg <= 0f) return;

            Vector3 dir = (other.transform.position - transform.position).normalized;
            if (wielderMods != null) wielderMods.HitPostureScale = postureScale;
            health.ApplyDamage(new DamageInfo(dmg, point, dir, OwnerRoot.gameObject, DamageType.Melee, hitSpeed));
            if (wielderMods != null) wielderMods.HitPostureScale = 1f;
            EventBus.Publish(new SwordImpact(point, speed, health.gameObject, bladeVel));
        }
    }
}
