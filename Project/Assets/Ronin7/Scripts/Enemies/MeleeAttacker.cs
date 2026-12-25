using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// Shared FSM for melee enemies. Subclasses provide tuning, the engagement decision,
    /// and the parry geometry; this base owns the Windup → Active → Recover → Stagger
    /// pose-lerp, tinting, deflect/land-hit/died publishing on the <see cref="EventBus"/>,
    /// and FindPlayer / Tint / Enter helpers.
    ///
    /// FSM:  Idle ──┐
    ///              ├── (subclass enters) ── Chase ──┐
    ///              │                                │
    ///              └─ Windup → Active → Recover ────┴─→ StateAfterRecover (default Idle)
    ///                         │
    ///                         └─ deflect → Stagger ───→ StateAfterStagger (default Idle)
    ///
    /// Dead is terminal. Chase exists in the enum because Enemy uses it; TrainingDummy
    /// goes Idle → Windup directly and never enters Chase.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public abstract class MeleeAttacker : MonoBehaviour
    {
        protected enum State { Idle, Chase, Windup, Active, Recover, Stagger, Dead }

        /// <summary>The FSM state's name, for diagnostics.</summary>
        internal string StateName => state.ToString();

        [Header("Refs (MeleeAttacker)")]
        [SerializeField] protected Transform weapon;
        [SerializeField] protected Renderer bodyRenderer;
        /// <summary>P3-03: lets feedback code flash the body without a Find*.</summary>
        public Renderer BodyRenderer => bodyRenderer;
        [SerializeField] protected Health target;
        [SerializeField] protected bool nonLethalDisable = false;
        [Tooltip("P1-14: 2-point LineRenderer from the weapon hand to the blade tip; shown only in Windup/Active.")]
        [SerializeField] private LineRenderer bladeEdge;
        [Tooltip("P4-00b (BUG-40): baked per-archetype accent primitive; gets the shared unlit material + archetypeColor in Awake.")]
        [SerializeField] private Renderer archetypeMark;
        [SerializeField, ColorUsage(false, true)] private Color archetypeColor = Color.white;
        /// <summary>BUG-39: the Shield Trooper's slab doubles as its guard arc (Enemy hides/flickers it).</summary>
        protected Renderer ArchetypeMark => archetypeMark;
        protected Color ArchetypeColor => archetypeColor;

        [Header("Weapon poses (local euler) — overhead downward chop")]
        [SerializeField] protected Vector3 restEuler = new Vector3(15f, 0f, 0f);
        [SerializeField] protected Vector3 windupEuler = new Vector3(-140f, 0f, 0f);
        [SerializeField] protected Vector3 strikeEuler = new Vector3(55f, 0f, 0f);
        [SerializeField] protected Vector3 recoilEuler = new Vector3(-120f, 0f, 0f);

        [Tooltip("BUG-44: when the weapon is the auto-rigged Rig_ArmR bone, the strike pose ends this many degrees forward-down of the hanging arm.")]
        [SerializeField] private float rigStrikeDegrees = 60f;
        [Tooltip("How much farther a dodge-only (unparryable) strike draws the arm back. 1.5 = default; 1 on rigs whose arm tears past the normal windup (Ash, Ganger: 232 deg went behind the back).")]
        [SerializeField] private float heavyArmScale = HeavyPoseScale;

        [Header("Flinch (light stagger on any hit)")]
        [Tooltip("Seconds of recoil interrupt after taking damage (0.15-0.3 feels right).")]
        [SerializeField] private float flinchTime = 0.2f;
        [Tooltip("Seconds, measured from flinch start, during which further hits do not re-flinch " +
                 "(prevents perma-stunlock). Should be >= flinchTime.")]
        [SerializeField] private float reflinchImmunity = 0.4f;
        [Tooltip("Metres the enemy is shoved away from the hit over the flinch.")]
        [SerializeField] private float flinchPush = 0.12f;
        [Tooltip("Peak lean (degrees) of the whole body away from the hit. Visual only; no camera motion.")]
        [SerializeField] private float flinchTiltDegrees = 12f;
        [Tooltip("If true a hit during Windup cancels the attack (flinch then StateAfterStagger). If false " +
                 "the enemy ignores hits mid-windup (bosses / heavies). Hits during Active never flinch.")]
        [SerializeField] private bool flinchCancelsWindup = true;

        // Sunder Beat: a deflect landing within this many seconds of entering State.Active counts as
        // "perfect" (see Deflect / ParryTiming.ParryQuality).
        private const float PerfectParryWindow = 0.12f;

        // G4 Blade Clash: both blades must be at/above this speed (m/s) for a deflect to also publish
        // BladeClash. WeaponDefinition.referenceSwingSpeed defaults to 6 (max-damage swing); 4.5 sits
        // below that so a committed swing — not necessarily a maxed one — still counts on both sides.
        private const float ClashThreshold = 4.5f;

        [Tooltip("Exponential smoothing on this enemy's tracked swing speed — same idiom as " +
                 "BladeDamager's speedSmoothing.")]
        [SerializeField, Range(0f, 1f)] private float swingSmoothing = 0.5f;

        protected static readonly Color IdleColor = Color.white;
        protected static readonly Color TelegraphColor = new Color(1f, 0.4f, 0.25f);
        protected static readonly Color StaggerColor = new Color(0.4f, 0.6f, 1f);
        // HDR fresnel rim (GrittyCyber _RimColor): >1 pushes through Bloom so the windup reads on
        // textured art bodies, where a _BaseColor tint alone is barely visible.
        // Rim priority (P1-11): telegraph/stagger > Weakpoint Sight gold > faction idle. There is no
        // faction colour on MeleeAttacker yet, so idle rim is off.
        protected static readonly Color TelegraphRim = TelegraphColor * 2.5f;
        protected static readonly Color StaggerRim = StaggerColor * 2f;
        protected static readonly Color IdleRim = Color.black;
        // BUG-39 colour rule: gold = "open now" (Sight, open weakness, Reflect bolts, Linchpin beam),
        // blue-grey = "guarded" (same hue as CombatVfxController's resisted deflect).
        protected internal static readonly Color OpenColor = new Color(1f, 0.75f, 0.2f);
        protected static readonly Color SightRim = OpenColor * 1.5f;
        protected static readonly Color GuardColor = new Color(0.47f, 0.55f, 0.67f);
        protected static readonly Color GuardRim = GuardColor * 1.6f; // below TelegraphRim (2.5x) so the windup still wins
        private const float FlashTime = 0.08f;

        // P1-14 telegraph grace: an attacker outside the player's +-ConeHalfAngle yaw cone gets +Grace s of warning.
        private const float ConeHalfAngle = 50f;
        private const float OffscreenGrace = 0.25f;

        /// <summary>Pure: telegraph length for an attacker <paramref name="angleDeg"/> off the player's forward.</summary>
        public static float TelegraphFor(float baseTime, float angleDeg)
            => Mathf.Abs(Mathf.DeltaAngle(0f, angleDeg)) > ConeHalfAngle ? baseTime + OffscreenGrace : baseTime;

        // P1-15 attack poses. Full draw-back lands at FullDrawFraction x telegraph, ahead of the parry
        // window (0.75 x telegraph); the strike covers its arc in the first StrikeFraction of Active.
        private const float FullDrawFraction = 0.7f;
        internal const float StrikeFraction = 0.35f;
        private const float StrikeLunge = 0.6f; // torso follow-through past rest, as a fraction of the draw-back
        private const string RigArmRName = "Rig_ArmR"; // NpcWalkAnimator.ArmRBoneName
        private const string NpcRootBone = "Rig_Root", TorsoBoneName = "Rig_Body"; // NpcWalkAnimator.BodyBoneName (World is not referenced here)

        /// <summary>Pure (P1-15): eased windup draw-back 0..1, scaled from this attack's telegraph and
        /// reaching 1 at <see cref="FullDrawFraction"/> x telegraph (before the parry window opens).</summary>
        public static float WindupPoseProgress(float elapsed, float telegraph)
        {
            float t = Mathf.Clamp01(elapsed / (telegraph * FullDrawFraction));
            return t * t * (3f - 2f * t);
        }

        /// <summary>P6-03: the windup rim pulses (2 Hz rising to 6 Hz) so the telegraph is not colour-only. With Reduce
        /// Flashes the rim is capped first and the pulse is a slow shallow sine inside that cap (A14.5).</summary>
        private Color PulsedTelegraphRim(Color rim, float progress)
        {
            bool reduce = GameSettings.Active.ReduceFlashes;
            pulsePhase = AccessibilityOptions.AdvancePhase(pulsePhase, progress, Time.deltaTime, reduce);
            return ComfortOptions.Rim(rim, reduce) * AccessibilityOptions.TelegraphPulse(pulsePhase, reduce);
        }

        /// <summary>Pure (P1-15): ease-out strike 0..1, done after <see cref="StrikeFraction"/> of Active.</summary>
        public static float StrikePoseProgress(float elapsed, float activeTime)
        {
            float t = Mathf.Clamp01(elapsed / (activeTime * StrikeFraction));
            return 1f - (1f - t) * (1f - t);
        }

        // Blade renderer under weapon, resolved once in Awake (see EnemySwordVisual.FindBladeRenderer).
        // Null for TrainingDummy/art-prefab rigs with no "Blade"-named child — RendererTint.Apply is
        // null-safe so Tint() stays a no-op for the blade in that case.
        private Renderer bladeRenderer;
        // P8-02: the composed main-hand weapon (null = prefab-baked kit) and the strike in progress.
        private EnemyWeaponDefinition weaponKit;
        private Strike strike = Strike.Chop;
        public EnemyWeaponDefinition WeaponKit => weaponKit;
        /// <summary>P8-02c: a shield is held, so the left arm keeps its guard instead of copying the swing.</summary>
        public bool HasShield { get; private set; }
        /// <summary>P8-02: the strike in progress (set by <see cref="BeginAttack"/>).</summary>
        protected Strike CurrentStrike => strike;
        /// <summary>P8-03: this enemy's pattern cursor over the merged main + off-hand patterns (null = no composed kit).</summary>
        internal StrikeSequencer Strikes { get; private set; }
        /// <summary>P8-03: true between strikes of a multi-strike pattern; Enemy chains the next one.</summary>
        protected bool ComboPending => Strikes != null && Strikes.ComboPending;
        /// <summary>P8-02c: an Aim strike holds the arm level toward the player for both windup and strike (rig: -75 = ~level forward).</summary>
        private static readonly Vector3 AimEuler = new Vector3(-75f, 0f, 0f);
        // P8-03 direction poses (windup, strike) in the windupEuler/strikeEuler space: x = swing (through RigArmAngle on
        // rig arms; 15 = the hanging rest), y = yaw about the parent's up (+ = toward the body's right), z = roll about
        // its forward (+ = right arm out sideways). The blade sits across the fist (forward at rest), so the side slashes
        // lift the arm out (roll) and sweep it (yaw) with the blade level. Overhead keeps the body's own tuned pair.
        // ponytail: one shared set for every body; P8-04 refines the look.
        private static readonly Vector3 LeftWind = new Vector3(15f, 45f, 70f), LeftHit = new Vector3(15f, -100f, 70f);
        private static readonly Vector3 RightWind = new Vector3(15f, -130f, 70f), RightHit = new Vector3(15f, 50f, 50f);
        private static readonly Vector3 ThrustWind = new Vector3(15f, 70f, 45f), ThrustHit = new Vector3(-25f, -5f, 0f);
        private static readonly Vector3 LowWind = new Vector3(5f, 110f, 0f), LowHit = new Vector3(5f, -80f, 0f);
        private static readonly Vector3 PlantWind = new Vector3(-130f, 0f, 0f), PlantHit = AimEuler;
        private Vector3 WindEuler => WindupPose(restEuler, strike.direction switch
        {
            StrikeDirection.Aim => AimEuler, StrikeDirection.Left => LeftWind, StrikeDirection.Right => RightWind,
            StrikeDirection.Thrust => ThrustWind, StrikeDirection.Low => LowWind,
            StrikeDirection.Draw => AimEuler, StrikeDirection.Level => AimEuler, StrikeDirection.Kneel => AimEuler, StrikeDirection.Plant => PlantWind, _ => windupEuler,
        }, strike.unparryable, heavyArmScale);
        // P8-04: a dodge-only strike draws back 1.5x as far (arm and torso), so it reads without colour.
        private const float HeavyPoseScale = 1.5f;
        /// <summary>Beta B6-6: a gun held out at the player. A torso twist would swing the barrel 25 to 45 degrees off them.</summary>
        private bool HeldLevel => strike.direction is StrikeDirection.Aim or StrikeDirection.Level or StrikeDirection.Kneel;
        private float StrikeBody => HeldLevel ? 0f : -StrikeLunge;
        private float WindBody => strike.unparryable ? HeavyPoseScale
            : HeldLevel ? 0f : strike.direction == StrikeDirection.Draw ? -0.4f : 1f; // square behind the gun, bow shoulder forward
        /// <summary>Pure (P8-04): the windup pose, exaggerated from rest for a dodge-only (unparryable) strike.</summary>
        public static Vector3 WindupPose(Vector3 rest, Vector3 wind, bool unparryable, float scale = HeavyPoseScale)
            => unparryable ? rest + (wind - rest) * scale : wind;

        /// <summary>Pure (P8-04): weapon-edge glow 0..1. Steady ramp over the windup; the pulse (dip to 0.7) is skipped
        /// under Reduce Flashes so the line never flickers (A14.5).</summary>
        public static float EdgeIntensity(float elapsed, float telegraph, float pulsePhase, bool reduceFlashes)
        {
            float ramp = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, telegraph));
            return reduceFlashes ? ramp : ramp * Mathf.Lerp(0.7f, 1f, 0.5f + 0.5f * Mathf.Sin(pulsePhase * 2f * Mathf.PI));
        }

        /// <summary>Pure (P8-04): windup-sound pitch by weapon length (m): short blades chirp, polearms growl.</summary>
        public static float WindupPitch(float tipLength) => Mathf.Clamp(1.4f - 0.45f * tipLength, 0.7f, 1.4f);

        private bool HasString => weaponKit != null && weaponKit.stringTop != weaponKit.stringBottom;

        // ---- Beta B6-8: the bow's string and the arrow on it; RigMotion poses both with the hands ----
        /// <summary>Child of the bow prefab: the string alone, with one blend shape that pulls its middle back 1 m.</summary>
        public const string BowStringName = "String";
        private SkinnedMeshRenderer bowString;
        private Renderer nocked;
        /// <summary>The bow is being drawn or held; false from the frame the arrow flies.</summary>
        internal bool DrawsBow => HasString && strike.direction == StrikeDirection.Draw && (state == State.Windup || state == State.Active);
        internal float ArrowLength => BulletModels.ArrowLength * 2f * strike.boltRadius;
        /// <summary>The string's middle in the bow's space.</summary>
        internal Vector3 StringPoint(float pull) => (weaponKit.stringTop + weaponKit.stringBottom) * 0.5f + Vector3.up * pull;
        internal float BowPull { get; private set; }
        /// <summary>Unit direction the next shot leaves in.</summary>
        internal virtual Vector3 ShotDirection => transform.forward;

        private void FitBow()
        {
            Transform bow = SwingTrackPoint.parent;
            bowString = bow.Find(BowStringName)?.GetComponent<SkinnedMeshRenderer>();
            var go = new GameObject("NockedArrow", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(bow, false);
            go.GetComponent<MeshFilter>().sharedMesh = BulletModels.MeshFor(weaponKit.bullet);
            nocked = go.GetComponent<Renderer>();
            nocked.sharedMaterial = Resources.Load<Material>("Vfx/BoltOrb"); // the flying arrow's own look
            nocked.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            nocked.enabled = false;
            RendererTint.Apply(nocked, ArrowColor);
        }

        protected virtual Color ArrowColor => Color.white;

        internal void PullString(float metres)
        {
            BowPull = metres;
            if (bowString != null) bowString.SetBlendShapeWeight(0, metres * 100f);
        }

        /// <summary>Shows the arrow with its tail at <paramref name="tail"/>; <paramref name="size"/> 0..1.</summary>
        internal void NockArrow(Vector3 tail, Vector3 direction, float size)
        {
            if (nocked == null) return;
            nocked.enabled = size > 0f;
            nocked.transform.SetPositionAndRotation(tail + direction * (ArrowLength * size), Quaternion.LookRotation(direction));
            nocked.transform.localScale = Vector3.one * (2f * strike.boltRadius * size);
        }

        private int loosedAt = -1;

        /// <summary>A loosed arrow stays for the frame of the shot: the real one still lies at the muzzle then, and arrives where this one was in the next.</summary>
        private void LetGo(bool loosed)
        {
            if (nocked == null) return;
            loosedAt = loosed ? Time.frameCount : -1;
            nocked.enabled &= loosed;
            PullString(0f);
        }

        private void UpdateEdge()
        {
            if (bladeEdge == null) return;
            bool set = state == State.Active; // a shot keeps its glow until it leaves
            float i = set ? 1f : EdgeIntensity(timer, telegraph, pulsePhase, GameSettings.Active.ReduceFlashes);
            bladeEdge.enabled = true;
            if (strike.lockAim) // thin and dim while it follows you, thick and white once it is fixed
            {
                bladeEdge.startColor = bladeEdge.endColor = set ? Color.white : new Color(1f, 0.4f, 0.1f, 1f);
                bladeEdge.widthMultiplier = set ? 0.035f : 0.015f;
                return;
            }
            if (HasString) // brighter than a blade's edge: most of it is behind the archer
            {
                bladeEdge.startColor = bladeEdge.endColor = new Color(i, 0.8f * i, 0.4f * i, i);
                bladeEdge.widthMultiplier = Mathf.Lerp(0.03f, 0.1f, i);
                return;
            }
            bladeEdge.startColor = bladeEdge.endColor = new Color(i, 0.55f * i, 0.2f * i, i);
            bladeEdge.widthMultiplier = Mathf.Lerp(0.04f, 0.14f, i); // peak ~3x a sword blade so a halo shows around white steel (additive orange on white saturates)
        }
        private Vector3 StrikeEuler => strike.direction switch
        {
            StrikeDirection.Aim => AimEuler, StrikeDirection.Left => LeftHit, StrikeDirection.Right => RightHit,
            StrikeDirection.Thrust => ThrustHit, StrikeDirection.Low => LowHit,
            StrikeDirection.Draw => AimEuler, StrikeDirection.Level => AimEuler, StrikeDirection.Kneel => AimEuler, StrikeDirection.Lob => AimEuler, StrikeDirection.Plant => PlantHit, _ => strikeEuler,
        };
        /// <summary>P8-03 preview hook (editor captures, P8-04 telegraph tuning): hold a direction's full windup or landed
        /// strike pose without touching the state machine.</summary>
        public void HoldPose(StrikeDirection direction, bool landed, bool unparryable = false)
        {
            strike.direction = direction;
            strike.unparryable = unparryable;
            if (landed) PoseWeapon(WindEuler, StrikeEuler, 1f); else PoseWeapon(restEuler, WindEuler, 1f);
        }
        /// <summary>The strike the next attack uses: a held peek, consumed by <see cref="BeginAttack"/>.</summary>
        protected internal virtual Strike NextStrike() => Picker != null ? Picker.Peek : Strike.Chop;
        private StrikeSequencer closeStrikes;
        /// <summary>Beta B3: the player is in reach, so an <see cref="AttackPattern.inReachOnly"/> pattern takes over (Enemy sets it while chasing).</summary>
        protected bool useCloseStrikes;
        private StrikeSequencer Picker => useCloseStrikes && closeStrikes != null ? closeStrikes : Strikes;
        private float StrikeActive => ActiveTime * strike.active;
        /// <summary>P13-18: seconds the landed strike is held before Recover starts (it used to stand still for 0.65 x Active).</summary>
        internal const float StrikeHold = 0.2f;
        /// <summary>A slam that raises orbs (<see cref="Strike.risen"/>) comes down this fast; the rest of Active is the orbs firing.</summary>
        internal const float SlamSeconds = 0.7f;
        internal static float StrikeEndAt(float active) => Mathf.Min(active, active * StrikeFraction + StrikeHold);
        // A shot leaves at the end of Active, so ranged strikes keep all of it.
        private float StrikeEnd => strike.Ranged ? StrikeActive : StrikeEndAt(StrikeActive);
        /// <summary>P13-18: seconds the shorter hold takes off this strike.</summary>
        protected float StrikeCut => StrikeActive - StrikeEnd;
        /// <summary>Windup or Active, plus the part of Recover that was Active before P13-18: the CounterHit window keeps its length.</summary>
        protected bool AttackOpen => state == State.Windup || state == State.Active || (state == State.Recover && timer < StrikeCut);
        protected float StrikeRecover => RecoverTime * strike.recovery + ReloadTime;
        /// <summary>Beta B3: extra seconds of Recover after this strike.</summary>
        protected virtual float ReloadTime => 0f;
        /// <summary>A shooter lowers its weapon at the usual speed and keeps it down for the rest of a long reload.</summary>
        protected float SettleTime => strike.Ranged && weaponKit != null ? Mathf.Min(RecoverTime, StrikeRecover) : StrikeRecover;

        // Beta B4: one knee down. The whole rig sinks in the game pose, so the muzzle and the aiming line sink with it; RigMotion's legs do the rest.
        private const float KneelDepth = 0.38f, KneelRate = 2.6f;
        private Transform kneelRoot;
        private float kneelRestY, kneel;
        /// <summary>0 = standing, 1 = one knee on the floor.</summary>
        internal float Kneel => Mathf.SmoothStep(0f, 1f, kneel);
        /// <summary>Enemy: also crouched behind cover.</summary>
        protected virtual bool WantsKneel => strike.direction == StrikeDirection.Kneel
            && (state == State.Windup || state == State.Active || (state == State.Recover && timer < StrikeRecover * 0.6f));

        private void TickKneel()
        {
            bool want = RestoreGamePose != null && WantsKneel; // without the leg solver the feet would go through the floor
            if (kneel <= 0f && !want) return;
            if (kneelRoot == null)
            {
                if (torso == null || torso.parent == null) return;
                kneelRoot = torso;
                while (kneelRoot.parent != null && kneelRoot.name != NpcRootBone) kneelRoot = kneelRoot.parent;
                kneelRestY = kneelRoot.localPosition.y;
            }
            kneel = Mathf.MoveTowards(kneel, want ? 1f : 0f, KneelRate * Time.deltaTime);
            Vector3 p = kneelRoot.localPosition;
            p.y = kneelRestY - KneelDepth * Kneel / Mathf.Max(0.01f, kneelRoot.lossyScale.y);
            kneelRoot.localPosition = p;
        }

        /// <summary>P8-02: bind the composed kit. A guard renderer (the shield) becomes the archetype mark. P8-03: the
        /// off-hand's patterns (Shield bash) join the main hand's for picking, in a per-enemy copy (the assets are shared);
        /// the same asset in both hands (twin daggers) is not doubled.</summary>
        protected void SetWeaponKit(EnemyWeaponDefinition main, EnemyWeaponDefinition off, Renderer guardMark, System.Collections.Generic.List<AttackPattern> patterns)
        {
            weaponKit = main;
            HasShield = guardMark != null;
            if (guardMark != null) archetypeMark = guardMark;
            var all = new System.Collections.Generic.List<AttackPattern>(patterns);
            if (off != null && off != main) all.AddRange(off.patterns);
            var near = all.FindAll(p => p.inReachOnly);
            all.RemoveAll(p => p.inReachOnly);
            Strikes = new StrikeSequencer(all, new System.Random(Random.Range(0, int.MaxValue)));
            closeStrikes = near.Count > 0 ? new StrikeSequencer(near, new System.Random(Random.Range(0, int.MaxValue))) : null;
            if (HasString) FitBow();
        }
        // Body material reads _RimColor/_FlashAmount (GrittyCyber). False for e.g. SamuraiToon bodies, whose
        // own material _RimColor must not be overridden by an MPB black.
        private bool bodyHasRim;
        private PlayerCombatModifiers playerMods; // resolved with target; read for the Sight gold rim
        private Color lastRim; // last rim actually applied (Idle/Chase only re-tint when it would change)
        private float flashTimer;
        private float pulsePhase; // P6-03: windup rim pulse phase, in cycles
        private float telegraph; // this attack's telegraph (base + off-cone grace), set in BeginAttack

        protected Health health;
        protected State state = State.Idle;
        protected float timer;
        private float realTimer; // unscaled time in state: the perfect-parry window stays real-time under Overdrive
        protected bool deflectedThisSwing;
        private bool strikeResolved; // P2-10: the hit (or miss) was decided at strike contact; no parry after it
        protected Vector3 currentEuler;
        protected Vector3 staggerFromEuler;
        // P1-15 torso layer: Rig_Body, the parent of the Rig_ArmR weapon bone on art rigs (Rig_Root when
        // PoseWholeBody; null on greybox rigs).
        // bodyDraw is 1 at full draw-back, 0 at guard, negative on the strike follow-through.
        private Transform torso;
        private Quaternion torsoRest;
        private Vector3 torsoRestPos; // P3-09
        private float hoverBank;      // P3-09: drone bank, degrees (+ = right)
        private float bodyDraw, staggerFromDraw;
        private bool aggroCounted;

        // Stagger duration in use: StaggerTime for a deflect/posture break, flinchTime for a flinch.
        private float staggerLen;
        private bool flinching;
        /// <summary>In State.Stagger because of a light flinch, not a deflect/posture break.</summary>
        protected bool IsFlinching => flinching;
        private float flinchImmuneUntil;
        private Vector3 flinchDir, flinchStartPos;
        private Quaternion flinchBaseRot;

        // G4 Blade Clash: EMA-smoothed speed of SwingTrackPoint, using BladeDamager's exact math.
        private Vector3 lastSwingPos;
        private float swingSpeed;

        // ---- Per-subclass tuning (sourced from SO or inline fields) ----
        protected abstract float TelegraphTime { get; }
        /// <summary>Telegraph of the attack in progress (parry window = 0.75 x this).</summary>
        protected float CurrentTelegraph => telegraph;
        protected abstract float ActiveTime { get; }
        protected abstract float RecoverTime { get; }
        protected abstract float StaggerTime { get; }
        protected abstract float AttackDamage { get; }

        // ---- Hooks the subclass MUST implement ----
        /// <summary>FixedUpdate callback during the parry window. Run a physics query
        /// (capsule for a moving blade, sphere for a fixed guard zone) and invoke
        /// <see cref="Deflect"/> if a blade is in zone.</summary>
        protected abstract void TryDetectParry();

        /// <summary>True if the player is still in landing-hit range when Active ends.</summary>
        protected abstract bool IsInLandHitRange();

        // ---- Hooks the subclass MAY override ----
        /// <summary>Per-state per-frame hook called BEFORE the case switch. Used by
        /// subclasses that want to face the player every frame regardless of state.</summary>
        protected virtual void BeforeStateTick() { }

        /// <summary>Called every Update tick while in <see cref="State.Idle"/>.
        /// Subclass decides when to <see cref="BeginAttack"/> or <c>Enter(State.Chase)</c>.</summary>
        protected virtual void OnIdleTick() { }

        /// <summary>Called every Update tick while in <see cref="State.Chase"/>.
        /// Subclass moves the body and decides when to <see cref="BeginAttack"/>. Default
        /// is no-op — TrainingDummy never enters Chase.</summary>
        protected virtual void OnChaseTick() { }

        /// <summary>Pre-attack hook (e.g. snap-face the player). Runs inside
        /// <see cref="BeginAttack"/> before the Windup transition.</summary>
        protected virtual void OnBeginAttack() { }

        /// <summary>Runs at the end of Active, after the LandHit check, before the Recover transition.</summary>
        protected virtual void OnActiveEnd() { }
        /// <summary>Beta B3: every Active frame of a shot from a held weapon (the lock and the earlier shots of a burst).</summary>
        protected virtual void OnShotTick() { }

        /// <summary>Extra death pose (e.g. lock the weapon at strike before the body topples).</summary>
        protected virtual void OnDeathPose() { }

        /// <summary>True when this frame is inside the parry window. Default: <see cref="State.Active"/>.
        /// Subclasses may widen — e.g. Enemy also lets late Windup parry.</summary>
        protected virtual bool IsInParryWindow() => state == State.Active;

        /// <summary>
        /// Point whose world-space velocity approximates this enemy's blade-tip speed (G4 Blade
        /// Clash). Default is <see cref="weapon"/> itself, but that transform only rotates in these
        /// rigs (the chop is animated via <see cref="PoseWeapon"/> changing localRotation, not
        /// position) so its own position barely moves. Subclasses with a real swinging tip at a fixed
        /// offset from the pivot — e.g. Enemy's bladeTip, the same point used for its parry capsule —
        /// should override this to return that point instead.
        /// </summary>
        protected virtual Transform SwingTrackPoint => weapon;
        /// <summary>P8-04: where the telegraph edge line starts (Enemy: the held weapon's BladeEdgeBase).</summary>
        protected virtual Transform EdgeBase => weapon;

        /// <summary>Smoothed enemy blade-tip speed (m/s); 0 outside Windup/Active. Feeds
        /// <see cref="ParryTiming.IsClash"/> via the <see cref="Deflect(Vector3, BladeDamager)"/> overload.</summary>
        protected float SwingSpeed => swingSpeed;

        /// <summary>True while Update is driving <see cref="weapon"/> (Windup..Stagger). NpcWalkAnimator
        /// reads this so it doesn't overwrite the shared Rig_ArmR bone in LateUpdate.</summary>
        public virtual bool IsPosingWeapon =>
            state == State.Windup || state == State.Active || state == State.Recover || state == State.Stagger;

        /// <summary>BUG-44: weapon is the procedural Rig_ArmR bone, posed relative to <see cref="RigArmBase"/> instead of absolute euler.</summary>
        protected bool UsesRigArm => weapon != null && weapon.name == RigArmRName;
        /// <summary>BUG-44: arms-down rest of Rig_ArmR (set by NpcWalkAnimator, which owns the idle/walk pose).</summary>
        public Quaternion RigArmBase { get; set; } = Quaternion.identity;
        /// <summary>BUG-44: current weapon-arm swing (deg about the parent's X; negative = raised forward). 0 at rest.</summary>
        public float ArmPoseAngle { get; private set; }

        // ---- P13-16: read-only view for RigMotion, the visual layer on split rigs ----
        internal enum PosePhase { None, Windup, Strike, Recover, Flinch, Stagger, Dead }
        internal PosePhase Phase => state switch
        {
            State.Windup => PosePhase.Windup, State.Active => PosePhase.Strike, State.Recover => PosePhase.Recover,
            State.Stagger => flinching ? PosePhase.Flinch : PosePhase.Stagger, State.Dead => PosePhase.Dead, _ => PosePhase.None,
        };
        /// <summary>0..1 through <see cref="Phase"/> (0 in None and Dead).</summary>
        internal float PhaseProgress => state switch
        {
            State.Windup => Mathf.Clamp01(timer / telegraph), State.Active => StrikeProgress(timer),
            State.Recover => Mathf.Clamp01(timer / SettleTime), State.Stagger => Mathf.Clamp01(timer / staggerLen), _ => 0f,
        };
        // 0..StrikeFraction up to the hit as before; the shorter hold then runs through the rest, so the follow-through is not cut off.
        private float StrikeProgress(float t)
        {
            float contact = StrikeActive * StrikeFraction;
            return t <= contact ? Mathf.Clamp01(t / StrikeActive) : Mathf.Lerp(StrikeFraction, 1f, (t - contact) / (StrikeEnd - contact));
        }
        internal StrikeDirection PoseDirection => strike.direction;
        internal float TorsoTwist => PoseTwistDegrees * (strike.offHand ? -bodyDraw : bodyDraw);
        /// <summary>B6-10: the body's own arm poser; null on every body that swings one arm.</summary>
        public TwinArms TwinArms { get; private set; }
        internal bool OffHandCuts => strike.offHand;
        private void PoseTwinArms() { if (TwinArms != null) TwinArms.Pose(Phase, PhaseProgress, strike.offHand, ComboPending, RigArmBase, Time.deltaTime); }
        internal Transform PoseTip => SwingTrackPoint;
        /// <summary>Puts the bones back in the game pose. Called before every game read of them (Update, FixedUpdate), so the
        /// parry capsule, swing speed and muzzle never see the visual layer. Null on bodies without one.</summary>
        internal System.Action RestoreGamePose;

        /// <summary>State to land in once Recover completes.</summary>
        protected virtual State StateAfterRecover => State.Idle;

        /// <summary>State to land in once Stagger completes.</summary>
        protected virtual State StateAfterStagger => State.Idle;

        /// <summary>Slerp-toward-player rate for <see cref="FacePlayer"/>. Default 8 (Enemy);
        /// TrainingDummy overrides to 5 for a slower, less twitchy track.</summary>
        protected virtual float FaceTurnRate => 8f;

        /// <summary>P2-11: cap on <see cref="FacePlayer"/>'s turn speed, deg/s. Unlimited by default
        /// (TrainingDummy keeps its old track); Enemy reads EnemyDefinition.turnRateDegrees.</summary>
        protected virtual float MaxTurnDegreesPerSecond => float.PositiveInfinity;

        /// <summary>P1-15 per-type pose data (Enemy reads EnemyDefinition). Arm scale multiplies the weapon
        /// arc away from rest; twist/lean are the torso yaw / backward lean at full draw-back.</summary>
        protected virtual float PoseArmScale => 1f;
        protected virtual float PoseTwistDegrees => 0f;
        protected virtual float PoseLeanDegrees => 0f;
        /// <summary>True: pose the whole rig (Rig_Root) instead of the torso, so a rigid drone hull lunges without creasing.</summary>
        protected virtual bool PoseWholeBody => false;
        /// <summary>P2-11: rigid hull (drone). NpcWalkAnimator skips the limb swing and bob, which would crease it.</summary>
        public bool RigidHull => PoseWholeBody;

        /// <summary>Whether this enemy flinches on damage. Off by default (TrainingDummy stays put);
        /// <see cref="Enemy"/> turns it on.</summary>
        protected virtual bool FlinchEnabled => false;
        /// <summary>Whether a Windup hit cancels the attack. Super-armor enemies override to false.</summary>
        protected virtual bool FlinchCancelsWindup => flinchCancelsWindup;

        /// <summary>Optional per-subclass debug log. Default is silent.</summary>
        protected virtual void Log(string msg) { }

        // ---- Combat activity tracking ----
        /// <summary>Keeps the global on-foot aggro count in sync with this enemy's FSM (save gating).</summary>
        private void SetAggroCounted(bool aggro)
        {
            if (aggro == aggroCounted) return;
            aggroCounted = aggro;
            if (aggro) CombatActivity.Add();
            else CombatActivity.Remove();
        }

        // ---- Unity lifecycle ----
        protected virtual void Awake()
        {
            health = GetComponent<Health>();
            health.Died += OnDied;
            health.Damaged += OnDamagedFlinch;
            if (target == null) target = FindPlayer();
            if (target != null) playerMods = target.GetComponentInParent<PlayerCombatModifiers>();
            var bodyMat = bodyRenderer != null ? bodyRenderer.sharedMaterial : null;
            bodyHasRim = bodyMat != null && bodyMat.HasProperty("_RimColor") && bodyMat.HasProperty("_FlashAmount");
            ResetWeaponRest();
            if (weapon != null && weapon.parent != null && weapon.parent.name == TorsoBoneName)
            {
                torso = PoseWholeBody && weapon.parent.parent != null ? weapon.parent.parent : weapon.parent;
                torsoRest = torso.localRotation;
                torsoRestPos = torso.localPosition;
            }
            TwinArms = GetComponent<TwinArms>();
            EnemySwordVisual.EnsureVisible(weapon, transform); // placeholder katana so the chop has something to swing
            bladeRenderer = EnemySwordVisual.FindBladeRenderer(weapon);
            telegraph = TelegraphTime;
            if (bladeEdge != null) bladeEdge.enabled = false;
            Tint(IdleColor);
            if (archetypeMark != null && !HasShield) // P8-05: a shield keeps the body's armour material (Enemy.Equip)
            {
                archetypeMark.sharedMaterial = VrUiMaterials.SharedUnlit;
                RendererTint.Apply(archetypeMark, archetypeColor);
            }
        }

        protected virtual void OnDisable()
        {
            SetAggroCounted(false);
        }

        protected virtual void OnDestroy()
        {
            if (health != null) { health.Died -= OnDied; health.Damaged -= OnDamagedFlinch; }
            SetAggroCounted(false);
        }

        protected virtual void Update()
        {
            RestoreGamePose?.Invoke();
            if (loosedAt >= 0 && Time.frameCount > loosedAt) LetGo(false);
            TickKneel();
            // Hit flash 1 -> 0 over FlashTime; ticks before the Dead return so a killing blow still fades.
            if (flashTimer > 0f)
            {
                flashTimer = Mathf.Max(0f, flashTimer - Time.deltaTime);
                if (bodyHasRim) RendererTint.Flash(bodyRenderer, RendererTint.HitFlash * flashTimer / FlashTime);
            }

            if (state == State.Dead) { TickTopple(); TickCorpse(); return; }
            if (target == null)
            {
                target = FindPlayer();
                if (target == null) return;
                playerMods = target.GetComponentInParent<PlayerCombatModifiers>();
            }
            // User 2026-12-22: the player's 1.2 s death beat — stand down instead of swinging at the body.
            if (!target.IsAlive)
            {
                if (state != State.Idle) { ResetWeaponRest(); Enter(State.Idle); }
                PoseTwinArms();
                return;
            }

            timer += Time.deltaTime;
            realTimer += Time.unscaledDeltaTime;
            BeforeStateTick();

            switch (state)
            {
                case State.Idle:
                    RefreshSightRim();
                    OnIdleTick();
                    break;

                case State.Chase:
                    RefreshSightRim();
                    OnChaseTick();
                    break;

                case State.Windup:
                    float draw = WindupPoseProgress(timer, telegraph);
                    PoseWeapon(restEuler, WindEuler, draw);
                    PoseBody(0f, WindBody, draw);
                    Tint(Color.Lerp(IdleColor, StrikeColor, timer / telegraph),
                         PulsedTelegraphRim(Color.Lerp(RestRim, StrikeColor * 2.5f, timer / telegraph), timer / telegraph));
                    UpdateEdge();
                    if (timer >= telegraph)
                    {
                        Log("STRIKE");
                        Enter(State.Active);
                    }
                    break;

                case State.Active:
                    float strikeT = StrikePoseProgress(timer, strike.risen ? Mathf.Min(StrikeActive, SlamSeconds) : StrikeActive);
                    PoseWeapon(WindEuler, StrikeEuler, strikeT);
                    PoseBody(WindBody, StrikeBody, strikeT);
                    if (strike.Ranged && weaponKit != null) { UpdateEdge(); OnShotTick(); }
                    // P2-10 (BUG-29): land the hit when the strike pose lands (end of its ease-out arc),
                    // not 0.65 x Active later; the rest of Active is follow-through.
                    if (!strikeResolved && strikeT >= 1f)
                    {
                        strikeResolved = true;
                        if (!deflectedThisSwing && IsInLandHitRange()) LandHit();
                    }
                    if (timer >= StrikeEnd)
                    {
                        OnActiveEnd();
                        Enter(State.Recover);
                    }
                    break;

                case State.Recover:
                    // P2-11: eased (not linear) settle so the pose doesn't kink into the walk; same duration.
                    float settle = Mathf.SmoothStep(0f, 1f, timer / SettleTime);
                    PoseWeapon(StrikeEuler, restEuler, settle);
                    PoseBody(StrikeBody, 0f, settle);
                    Tint(Color.Lerp(StrikeColor, IdleColor, timer / SettleTime),
                         Color.Lerp(StrikeColor * 2.5f, RestRim, timer / SettleTime));
                    if (timer >= StrikeRecover) Enter(StateAfterRecover);
                    break;

                case State.Stagger:
                    // P2-11: each leg eased so the recoil starts/ends at rest instead of kinking.
                    if (timer < staggerLen * 0.35f)
                        PoseWeapon(staggerFromEuler, recoilEuler, Mathf.SmoothStep(0f, 1f, timer / (staggerLen * 0.35f)));
                    else
                        PoseWeapon(recoilEuler, restEuler,
                            Mathf.SmoothStep(0f, 1f, (timer - staggerLen * 0.35f) / (staggerLen * 0.65f)));
                    PoseBody(staggerFromDraw, 0f, Mathf.SmoothStep(0f, 1f, timer / (staggerLen * 0.35f))); // cancel: torso back to guard
                    Tint(Color.Lerp(StaggerColor, IdleColor, timer / staggerLen),
                         Color.Lerp(StaggerRim, RestRim, timer / staggerLen));
                    if (flinching) PoseFlinch(timer / staggerLen);
                    if (timer >= staggerLen) Enter(StateAfterStagger);
                    break;
            }
            PoseTwinArms();
            TickEyes();
            TickMarkers();
        }

        // R12: red blinking eyes for strikes that must be dodged. Created lazily on the first one; afterwards only toggled.
        private DodgeEyes eyes;
        protected virtual Color StrikeColor => DodgeEyes.TintFor(DodgeEyes.IsDodge(strike), TelegraphColor);

        protected virtual bool HasEyes => true;
        private void TickEyes()
        {
            bool dodge = HasEyes && DodgeEyes.ShouldShow(state == State.Windup || state == State.Active, strike);
            if (eyes == null)
            {
                if (!dodge) return;
                eyes = DodgeEyes.Create(transform, DodgeEyes.HeadBone(bodyRenderer) ?? (torso != null ? torso : transform), bodyRenderer);
            }
            float elapsed = state == State.Windup ? timer : telegraph + timer;
            eyes.Set(dodge && DodgeEyes.BlinkOn(elapsed, GameSettings.Active.ReduceFlashes));
        }

        /// <summary>P10-00b: per-tick hook (alive, after the state tick) for Enemy's back core.</summary>
        protected virtual void TickMarkers() { }
        protected Transform TorsoOrRoot => torso != null ? torso : transform;

        // After all pose/animator writes, so the edge tracks the real blade tip. Only runs the work while visible.
        protected virtual void LateUpdate() => DrawEdge();

        /// <summary>Beta B3: far end of a <see cref="Strike.lockAim"/> strike's aiming line.</summary>
        protected virtual Vector3 AimLineEnd => SwingTrackPoint.position;

        internal void DrawEdge()
        {
            if (bladeEdge == null || !bladeEdge.enabled) return;
            Transform tip = SwingTrackPoint;
            Transform from = EdgeBase;
            if (from == null || tip == null) return;
            if (strike.lockAim) { bladeEdge.SetPosition(0, tip.position); bladeEdge.SetPosition(1, AimLineEnd); return; }
            bool bow = HasString && tip.parent != null;
            if (bladeEdge.positionCount != (bow ? 3 : 2)) bladeEdge.positionCount = bow ? 3 : 2;
            if (bow)
            {
                bladeEdge.SetPosition(0, tip.parent.TransformPoint(weaponKit.stringTop));
                bladeEdge.SetPosition(1, tip.parent.TransformPoint(StringPoint(BowPull)));
                bladeEdge.SetPosition(2, tip.parent.TransformPoint(weaponKit.stringBottom));
                return;
            }
            bladeEdge.SetPosition(0, from.position);
            bladeEdge.SetPosition(1, tip.position);
        }

        protected virtual void FixedUpdate()
        {
            RestoreGamePose?.Invoke();
            if (state == State.Dead) return;
            UpdateSwingSpeed();
            if (deflectedThisSwing || strikeResolved) return;
            if (!IsInParryWindow()) return;
            TryDetectParry();
        }

        /// <summary>
        /// G4 Blade Clash: one EMA step (BladeDamager.SmoothSpeed) over SwingTrackPoint while
        /// Windup/Active, so <see cref="SwingSpeed"/> reflects how hard this enemy is actually
        /// swinging. Zeroed outside those states — cheap, and a clash can't be measured against a
        /// weapon that isn't mid-swing.
        /// </summary>
        private void UpdateSwingSpeed()
        {
            Transform tip = SwingTrackPoint;
            if (tip == null) { swingSpeed = 0f; return; }

            bool tracking = state == State.Windup || state == State.Active;
            swingSpeed = tracking
                ? BladeDamager.SmoothSpeed(lastSwingPos, tip.position, BladeDamager.RealFixedDt(Time.fixedDeltaTime, Time.timeScale), swingSpeed, swingSmoothing)
                : 0f;
            lastSwingPos = tip.position;
        }

        // ---- Shared helpers ----
        /// <summary>Begin a Windup. Resets the deflect-latch and runs the pre-attack hook.</summary>
        protected void BeginAttack()
        {
            OnBeginAttack();
            // P4-09 Quick Telegraph shortens the base (floor 0.6 s) before the off-cone grace is added.
            strike = NextStrike();
            if (TwinArms != null) lastSwingPos = SwingTrackPoint.position; // the other blade: no jump in the swing speed
            Picker?.Consume(); // P8-03: advance the held peek (combo strike or next pattern)
            telegraph = TelegraphFor(Heat.Telegraph(Difficulty.Telegraph(TelegraphTime * strike.windup, RunState.Difficulty), RunState.HeatRankOf(HeatRank.QuickTelegraph)), AngleFromPlayerForward()); // R13 mode first, then Heat (its 0.6 s floor wins)
            Log("telegraph");
            deflectedThisSwing = false;
            strikeResolved = false;
            Enter(State.Windup);
            EventBus.Publish(new AttackWindupStarted(weapon != null ? weapon.position : transform.position, gameObject,
                weaponKit != null ? WindupPitch(weaponKit.tip.magnitude) : 1f, strike.unparryable, strike.Ranged,
                strike.charged ? BulletShape.Charged : weaponKit != null ? weaponKit.bullet : BulletShape.Orb));
        }

        /// <summary>Yaw angle between the player's view direction and this enemy (0 when unknown).</summary>
        private float AngleFromPlayerForward()
        {
            if (target == null) return 0f;
            var cam = Camera.main;
            Vector3 fwd = cam != null ? cam.transform.forward : target.transform.forward;
            Vector3 to = transform.position - target.transform.position;
            fwd.y = 0f; to.y = 0f;
            return fwd.sqrMagnitude < 1e-4f || to.sqrMagnitude < 1e-4f ? 0f : Vector3.SignedAngle(fwd, to, Vector3.up);
        }

        protected void Deflect(Vector3 point) => Deflect(point, null);

        /// <summary>
        /// Overload used when the incoming attack's <see cref="BladeDamager"/> is known — the normal
        /// parry path (Enemy/TrainingDummy resolve it while probing for a deflect). Same
        /// deflect/PerfectParry flow as <see cref="Deflect(Vector3)"/>, plus: if the attacker's blade
        /// was known and both blades were genuinely moving hard (see <see cref="ParryTiming.IsClash"/>),
        /// also publishes <see cref="BladeClash"/> — a true mutual clash, not just a well-timed parry
        /// against a slow swing. <paramref name="attackerBlade"/> null (e.g. <see cref="ForceStagger"/>'s
        /// posture-break path) skips the clash check entirely.
        /// </summary>
        protected void Deflect(Vector3 point, BladeDamager attackerBlade) => Stagger(point, attackerBlade, true);

        /// <summary>P4-09 Unforgiving Guard chip on a non-perfect deflect: damage plus <see cref="GuardChipped"/>
        /// (light haptic), never <see cref="PlayerHit"/>. Static test seam.</summary>
        internal static bool TryGuardChip(Health target, float attackDamage, GameObject source)
        {
            if (RunState.HeatRankOf(HeatRank.UnforgivingGuard) <= 0 || target == null || !target.IsAlive || target.IsInvulnerable)
                return false;
            float chip = attackDamage * Heat.ChipFraction;
            Vector3 from = source != null ? source.transform.position : target.transform.position;
            target.ApplyDamage(new DamageInfo(chip, target.transform.position, (target.transform.position - from).normalized, source));
            EventBus.Publish(new GuardChipped(chip));
            return true;
        }

        private void Stagger(Vector3 point, BladeDamager attackerBlade, bool asParry)
        {
            // Sunder Beat: only a deflect that lands while this enemy is actually Active (mid-swing) can
            // be "perfect" — Enemy also widens the parry window into late Windup, but pre-empting a
            // telegraph isn't a timing feat and shouldn't feed the streak.
            float quality = 0f;
            if (asParry && state == State.Active)
            {
                quality = ParryTiming.ParryQuality(realTimer,
                    ParryTiming.PerfectWindow(PerfectParryWindow, TargetBoon(BoonEffectKind.ParryWindow)));
                if (quality > 0f) EventBus.Publish(new PerfectParry(point, gameObject, quality));
            }
            // P4-09 Unforgiving Guard: a non-perfect deflect still lets 30% through. No PlayerHit: it was a deflect.
            if (asParry && quality <= 0f) TryGuardChip(target, AttackDamage, gameObject);

            if (asParry && attackerBlade != null && ParryTiming.IsClash(attackerBlade.Speed, swingSpeed, ClashThreshold))
                EventBus.Publish(new BladeClash(point, gameObject));

            deflectedThisSwing = true;
            EndFlinchPose();
            staggerLen = asParry ? StaggerTime * ParryTiming.StaggerScale(TargetBoon(BoonEffectKind.StaggerDuration)) : StaggerTime;
            if (asParry && attackerBlade != null) staggerLen *= ParryTiming.WeaponStaggerScale(quality, attackerBlade.ParryStagger); // A15.4
            staggerFromEuler = currentEuler;
            staggerFromDraw = bodyDraw;
            Tint(StaggerColor, StaggerRim);
            Log("DEFLECTED");
            if (asParry) EventBus.Publish(new SwordDeflected(point, gameObject));
            Enter(State.Stagger);
        }

        /// <summary>P4-05 Ghost Step: seconds until this enemy's strike goes Active (0 while Active and the
        /// strike has not landed yet); +infinity in any other state.</summary>
        public float TimeToActive =>
            state == State.Windup ? Mathf.Max(0f, telegraph - timer)
            : state == State.Active && !strikeResolved && !deflectedThisSwing ? 0f
            : float.PositiveInfinity;

        /// <summary>P4-05: who this enemy is attacking (null before it finds the player).</summary>
        public Health Target => target;

        // P4-02: the player's boon stats, resolved from the current target (cached per target).
        private Health modsTarget;
        private PlayerCombatModifiers targetMods;

        private float TargetBoon(BoonEffectKind kind)
        {
            var mods = TargetMods();
            return mods != null ? mods.Boon(kind) : 0f;
        }

        protected PlayerCombatModifiers TargetMods()
        {
            if (target != modsTarget || targetMods == null)
            {
                modsTarget = target;
                targetMods = target != null ? target.GetComponentInParent<PlayerCombatModifiers>() : null;
            }
            return targetMods;
        }

        /// <summary>Test/system hook: force this enemy into Stagger as if its swing had just been
        /// deflected (e.g. a posture-meter break). Mirrors DuelYield's Force* hooks.</summary>
        public void ForceStagger() => Stagger(transform.position, null, false);

        /// <summary>P3-07: <see cref="ForceStagger()"/> held for <paramref name="seconds"/> instead of StaggerTime (boss phase swap).</summary>
        public void ForceStagger(float seconds) { Stagger(transform.position, null, false); staggerLen = seconds; }

        /// <summary>A15.9: a posture break or drone death can shorten a held stagger; the lasso re-applies it when this drops.</summary>
        public bool IsStaggered => state == State.Stagger;

        /// <summary>Iron Dojo Wall: parries a strike that is about to land; true when it did.</summary>
        protected virtual bool TryAutoParry() => false;

        protected void LandHit()
        {
            // i-frames (Phase Step): no damage lands, so no PlayerHit (haptics, parry-streak reset).
            if (target == null || !target.IsAlive || target.IsInvulnerable) return;
            if (TryAutoParry()) return; // Iron Dojo Wall
            // P10-04a Spirit Blade: a guard eats one parryable strike; a raised shield stops the red ones (no damage, no PlayerHit).
            if (IncomingGuard.TryBlock(gameObject, target.transform.position, DodgeEyes.IsDodge(strike))) return;
            Vector3 dir = (target.transform.position - transform.position).normalized;
            float hpBefore = target.Current;
            target.ApplyDamage(new DamageInfo(AttackDamage, target.transform.position, dir, gameObject));
            Log("hit player");
            if (LifestealFraction > 0f) health.Heal((hpBefore - target.Current) * LifestealFraction); // heal off the HP actually taken
            EventBus.Publish(new PlayerHit(AttackDamage, target.transform.position, transform.position));
        }

        /// <summary>
        /// Light stagger on any damage: reuses State.Stagger with flinchTime, shoves the body away
        /// from the hit and leans it back. A Windup hit cancels the attack (-> StateAfterStagger)
        /// unless flinchCancelsWindup is off; Active is never interrupted. See <see cref="FlinchTiming"/>.
        /// </summary>
        private void OnDamagedFlinch(DamageInfo info)
        {
            if (info.Type == DamageType.Status) return; // P4-05: a DoT tick must never stun-lock
            flashTimer = FlashTime; // P1-11 hit flash, every damaging hit (also on non-flinching enemies)
            if (!FlinchEnabled) return;
            if (!FlinchTiming.ShouldFlinch(health.IsAlive, state == State.Stagger, state == State.Active,
                    state == State.Windup, FlinchCancelsWindup, Time.time, flinchImmuneUntil)) return;

            BeginFlinch(info.Direction);
        }

        /// <summary>
        /// A15.8 / R2: a Whip crack cancels the attack while it is still in Windup, even when the hit was Resisted (which
        /// skips the damage flinch). Same cancel as a Windup hit, and the same gate: super-armor and hyperArmourWindup
        /// hold. Never during Active. Call after the damage lands: if the hit already flinched, the state is Stagger and
        /// this is a no-op, so it never double-enters. Returns whether it cancelled.
        /// </summary>
        public bool CancelWindup(Vector3 hitDirection)
        {
            if (state != State.Windup || !health.IsAlive || !FlinchCancelsWindup) return false;
            BeginFlinch(hitDirection);
            return true;
        }

        private void BeginFlinch(Vector3 direction)
        {
            flinchImmuneUntil = Time.time + reflinchImmunity;

            Vector3 dir = direction; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f && target != null)
            {
                dir = transform.position - target.transform.position; dir.y = 0f;
            }
            flinchDir = dir.sqrMagnitude < 1e-4f ? -transform.forward : dir.normalized;
            flinchStartPos = transform.position;
            flinchBaseRot = transform.rotation;
            flinching = true;

            staggerLen = Mathf.Max(0.01f, flinchTime);
            staggerFromEuler = currentEuler;
            staggerFromDraw = bodyDraw;
            Tint(StaggerColor, StaggerRim);
            Enter(State.Stagger);
        }

        private void PoseFlinch(float t)
        {
            t = Mathf.Clamp01(t);
            transform.position = flinchStartPos + flinchDir * (flinchPush * (1f - (1f - t) * (1f - t)));
            // Lean the body toward flinchDir; sine envelope returns to the base rotation at t = 1.
            transform.rotation = Quaternion.AngleAxis(flinchTiltDegrees * FlinchTiming.TiltEnvelope(t),
                Vector3.Cross(Vector3.up, flinchDir)) * flinchBaseRot;
        }

        private void EndFlinchPose()
        {
            if (!flinching) return;
            flinching = false;
            transform.rotation = flinchBaseRot;
        }

        protected virtual void OnDied()
        {
            flinching = false;
            eyes?.Set(false);
            // Route through Enter so the global aggro count is released the moment the enemy
            // dies (a dead-but-not-destroyed enemy must not keep the save gate locked).
            Enter(State.Dead);
            diedAt = Time.unscaledTime;
            corpseSunk = 0f;
            OnDeathPose();
            SetBodySolid(false); // the topple would shove the player's rig

            // P2-11: topple/slump eases in over ToppleTime (TickTopple) instead of popping in one frame.
            toppleFrom = transform.rotation;
            toppleT = 0f;
            if (nonLethalDisable)
            {
                // Non-lethal: slumped/pinned pose with slate-blue tint.
                Tint(new Color(0.45f, 0.5f, 0.62f));
                toppleTo = Quaternion.Euler(0f, transform.eulerAngles.y, 70f);
            }
            else
            {
                // Lethal: gray tint with topple pose.
                Tint(Color.gray);
                toppleTo = Quaternion.Euler(ToppleDegrees, transform.eulerAngles.y, 0f);
            }
        }

        /// <summary>A trigger body blocks nobody, and unlike a disabled one keeps the bounds thrown blades and reflected bolts aim at.</summary>
        protected void SetBodySolid(bool solid) { if (TryGetComponent(out Collider c)) c.isTrigger = !solid; }

        /// <summary>How far a killed body tips forward about its feet.</summary>
        protected virtual float ToppleDegrees => 85f;
        private const float ToppleTime = 0.35f;
        private Quaternion toppleFrom, toppleTo;
        private float toppleT = 1f;

        /// <summary>Playtest 1: a body is deactivated this long (real seconds) after death so corpses do not clutter the map.</summary>
        internal const float CorpseSeconds = 3f;
        private const float CorpseSinkSeconds = 1f; // the last second sinks the body into the floor
        private const float CorpseSinkDepth = 1f;   // m
        private float diedAt, corpseSunk;
        /// <summary>Real seconds until this dead body is gone from the map.</summary>
        internal float CorpseLeft => CorpseSeconds - (Time.unscaledTime - diedAt);

        /// <summary>How far (m) a corpse of the given age (s) has sunk: 0 until the last <c>CorpseSinkSeconds</c>, then a linear ramp. Pure.</summary>
        internal static float CorpseSunkAt(float age) =>
            CorpseSinkDepth * Mathf.Clamp01((age - (CorpseSeconds - CorpseSinkSeconds)) / CorpseSinkSeconds);

        // Real time (not scaled): hit-stop / slow-mo must not keep a body on the map. A respawned body leaves State.Dead and is never ticked here.
        private void TickCorpse()
        {
            float age = Time.unscaledTime - diedAt;
            float sunk = CorpseSunkAt(age);
            if (sunk > corpseSunk) { transform.position += Vector3.down * (sunk - corpseSunk); corpseSunk = sunk; }
            if (age >= CorpseSeconds) gameObject.SetActive(false); // Health.OnDisable drops it from Health.Active
        }

        private void TickTopple()
        {
            if (toppleT >= 1f) return;
            toppleT = Mathf.Min(1f, toppleT + Time.deltaTime / ToppleTime);
            transform.rotation = Quaternion.Slerp(toppleFrom, toppleTo, Mathf.SmoothStep(0f, 1f, toppleT));
        }

        protected void Enter(State next)
        {
            // P8-04: the edge line is hidden outside Windup (the Windup tick turns it on).
            bool holds = next == State.Active && DrawsBow; // string and arrow must not blink between the draw and the hold
            if (bladeEdge != null && !holds) bladeEdge.enabled = false;
            if (!holds) LetGo(loosed: DrawsBow && next == State.Recover);
            if (next == State.Stagger) Strikes?.BreakCombo(); // P8-03: a parried/flinched combo starts fresh
            EnterCore(next);
        }

        private void EnterCore(State next) { state = next; timer = 0f; realTimer = 0f; SetAggroCounted(next != State.Idle && next != State.Dead); }

        /// <summary>Back to the rest pose. Rig arms are left to NpcWalkAnimator (it owns the lowered rest).</summary>
        protected void ResetWeaponRest()
        {
            currentEuler = restEuler;
            ArmPoseAngle = 0f;
            if (weapon != null && !UsesRigArm) weapon.localRotation = Quaternion.Euler(restEuler);
        }

        /// <summary>Pure (BUG-44): euler.x -> swing degrees from the hanging arm. Rest = 0, toward strike = forward-down
        /// (-<paramref name="strikeDeg"/> at strike), windup/recoil (below rest) keep their raw offset (negative = overhead).</summary>
        public static float RigArmAngle(float x, float restX, float strikeX, float strikeDeg)
        {
            float d = x - restX;
            if (d <= 0f) return d;
            float span = strikeX - restX;
            return span <= 0f ? 0f : -d / span * strikeDeg;
        }

        protected void PoseWeapon(Vector3 fromEuler, Vector3 toEuler, float t)
        {
            // Interpolate the angle directly so the blade always travels the intended arc
            // (overhead → forward → down) instead of Slerp's shortest path over the back.
            if (UsesRigArm)
            {
                // Lerp swing ANGLES (rest = 0, overhead < 0, strike = forward-down) so windup -> strike never
                // passes back through the hanging pose; currentEuler stays a (restX + angle) stand-in for stagger.
                float a = Mathf.Lerp(RigArmAngle(fromEuler.x, restEuler.x, strikeEuler.x, rigStrikeDegrees),
                                     RigArmAngle(toEuler.x, restEuler.x, strikeEuler.x, rigStrikeDegrees), Mathf.Clamp01(t));
                float t01 = Mathf.Clamp01(t);
                currentEuler = new Vector3(restEuler.x + a, Mathf.Lerp(fromEuler.y, toEuler.y, t01), Mathf.Lerp(fromEuler.z, toEuler.z, t01));
                ArmPoseAngle = a * PoseArmScale;
                // Swing about the parent's X on top of the lowered rest; local-X would only spin the arm. P8-03: then
                // yaw/roll in the parent frame for the side/low/thrust directions (0 for Overhead/Aim).
                if (weapon != null)
                    weapon.localRotation = Quaternion.Euler(0f, currentEuler.y * PoseArmScale, currentEuler.z * PoseArmScale)
                                         * Quaternion.AngleAxis(ArmPoseAngle, Vector3.right) * RigArmBase;
                return;
            }
            currentEuler = Vector3.Lerp(fromEuler, toEuler, Mathf.Clamp01(t));
            if (weapon == null) return;
            weapon.localRotation = Quaternion.Euler(restEuler + (currentEuler - restEuler) * PoseArmScale);
        }

        /// <summary>P1-15 torso (or whole-rig) layer: twist (right shoulder back) + backward lean, scaled by bodyDraw.</summary>
        protected void PoseBody(float fromDraw, float toDraw, float t)
        {
            bodyDraw = Mathf.Lerp(fromDraw, toDraw, Mathf.Clamp01(t));
            if (torso != null)
                torso.localRotation = torsoRest * Quaternion.Euler(-PoseLeanDegrees * bodyDraw, TorsoTwist, -hoverBank);
        }

        /// <summary>P3-09: bank + bob a hover drone's rig (visual child only, never the root) on top of the attack pose.</summary>
        protected void PoseHover(float bankDeg, float bobY)
        {
            hoverBank = bankDeg;
            if (torso == null || !PoseWholeBody) return;
            torso.localPosition = torsoRestPos + Vector3.up * bobY;
            PoseBody(bodyDraw, bodyDraw, 0f);
        }

        /// <summary>What <see cref="FacePlayer"/> turns toward (Enemy: a point round the cover while one is in the way).</summary>
        protected virtual Vector3 FacePoint => target.transform.position;

        protected void FacePlayer()
        {
            if (target == null) return;
            Vector3 to = FacePoint - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
            {
                // P2-11: yaw-only, eased like the old Slerp for small errors but rate-capped for big swings.
                float yaw = MovementSmoothing.StepYaw(transform.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg,
                    MaxTurnDegreesPerSecond, FaceTurnRate, Time.deltaTime);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        protected void SnapFacePlayer()
        {
            if (target == null) return;
            Vector3 to = target.transform.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(to);
        }

        protected void Tint(Color c) => Tint(c, state == State.Dead ? IdleRim : RestRim);

        /// <summary>A living body with a rim keeps its own texture and lets the rim carry the colour; one without a rim takes the tint,
        /// or it would lose its warning. The blade always takes the tint.</summary>
        protected void Tint(Color c, Color rim)
        {
            if (state != State.Dead && WeakOpen) rim = SightRim; // BUG-39: open beats the telegraph rim
            lastRim = rim;
            if (bodyHasRim) RendererTint.Apply(bodyRenderer, state == State.Dead ? c : IdleColor, rim);
            else RendererTint.Apply(bodyRenderer, c);
            RendererTint.Apply(bladeRenderer, EnemySwordVisual.BladeTint(c));
        }

        private bool SightOn => playerMods != null && playerMods.WeakpointSightActive;

        /// <summary>Rim when no telegraph/stagger owns it: Sight gold, else the idle rim.</summary>
        // BUG-39: an elite affix rim beats the guarded rim (it is the rarer, run-specific tell).
        private Color RestRim => SightOn ? SightRim : EliteRim != IdleRim ? EliteRim : WeakGuarded ? GuardRim : IdleRim;

        /// <summary>P3-06: idle rim marking an elite affix. Black = none.</summary>
        protected virtual Color EliteRim => IdleRim;

        /// <summary>P3-06: fraction of landed damage healed back (Vampiric). 0 = none.</summary>
        protected virtual float LifestealFraction => 0f;

        /// <summary>Idle/Chase: re-tint only when Weakpoint Sight flips, not every frame.</summary>
        private void RefreshSightRim()
        {
            Color want = WeakOpen ? SightRim : RestRim;
            if (want == lastRim) return;
            Tint(IdleColor, want);
        }

        /// <summary>BUG-39: the state-based weakness is open right now: the rim shows gold over telegraph/stagger.</summary>
        protected virtual bool WeakOpen => false;

        /// <summary>BUG-39: the rest rim is blue-grey "guarded" (see WeaknessRules.RestsGuarded).</summary>
        protected virtual bool WeakGuarded => false;

        /// <summary>BUG-39: counted toward CombatActivity (chasing/attacking/staggered), for the first-encounter teach.</summary>
        public bool IsAggro => aggroCounted;

        protected static Health FindPlayer() => FindPlayer(Health.Active);

        // ponytail: player = the Health with a CharacterController; if a second player-like
        // Health ever appears, tag it instead of widening this check.
        internal static Health FindPlayer(IReadOnlyList<Health> candidates)
        {
            for (int i = 0; i < candidates.Count; i++)
                if (candidates[i].TryGetComponent<CharacterController>(out _)) return candidates[i];
            return null;
        }
    }
}
