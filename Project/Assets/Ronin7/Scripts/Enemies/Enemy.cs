using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// Ground-melee enemy. Approaches the player on flat ground (Chase state), then runs the
    /// shared Windup → Active → Recover chop from <see cref="MeleeAttacker"/>. Parry probe is
    /// a capsule between <c>weapon</c> and <c>bladeTip</c>; the parry window also covers the
    /// late part of Windup (≥ 0.75 of telegraphTime) so a brave swing can interrupt the chop.
    /// </summary>
    public class Enemy : MeleeAttacker
    {
        [Header("Refs (Enemy)")]
        [SerializeField] private EnemyDefinition definition;
        [SerializeField] protected Transform bladeTip;
        private Transform offTip, offBase; // B6-10: the off-hand blade of an offHand strike
        private Transform Tip => CurrentStrike.offHand && offTip != null ? offTip : bladeTip;
        private Transform Base => CurrentStrike.offHand && offTip != null ? offBase : bladeBase;
        private Transform bladeBase; // P8-03: composed weapon's edgeBase; the parry capsule runs bladeBase..bladeTip

        // Radius (m) of the capsule around the enemy blade that the player's blade must touch to parry. Was 0.12.
        internal const float ParryRadius = 0.2f;
        public const float AutoParryRadius = 0.6f, AutoParrySeconds = 10f; // Iron Dojo Wall

        [SerializeField] private bool debugLogs = false;

        [Header("BUG-39 weak-point markers (baked by EnemyPrefabBaker)")]
        [Tooltip("Alternating: [0] left, [1] right shoulder. Backstab: [0] back plate. PostureOnly: [0] crack bar.")]
        [SerializeField] private Renderer[] weakMarks;
        [Tooltip("Baked: the body mesh was modelled with its arms held out (ArmsOut folder), so its bounds are wider than the body.")]
        [SerializeField] private bool armsOutBody;
        internal bool ArmsOutBody => armsOutBody;

        private static readonly Collider[] _bladeHits = new Collider[16]; // BladeMask is ~0: gear adds colliders, keep ShieldFace in range

        private float groundY;
        protected float nextAttackTime;
        protected float chaseSpeed; // P2-11: ramped walk speed, m/s (0 outside Chase)

        // P3-02 weakness wiring
        private PostureMeter posture;
        private int lastHitSide; // 0 = no previous hit
        private float lastHitTime = float.NegativeInfinity;
        private float lastBlinkTime = float.NegativeInfinity;
        // ponytail: per-hit latch; move to a DamageInfo flag if a 2nd consumer appears
        private bool resistedThisHit;

        // P3-04 displacement + attack chain
        private float arenaHalfExtent; // 0 = unbounded (set via Configure(def, halfExtent))
        private Vector3 displaceVel;
        private float displaceLeft;
        /// <summary>A timed <see cref="Displace"/> is running; an instant step would cancel it.</summary>
        protected bool Sliding => displaceLeft > 0f;
        private bool displaceForced; // a player skill's pull or push: runs on through a stagger, and the enemy can't walk against it
        private Vector3 displaceEnd;
        private int chainDone;
        private float chainDeadline = float.NegativeInfinity;
        private float comboCut; // P13-18: hold time the earlier strikes of a combo saved; paid back as cooldown after the last one
        private const float ChainGrace = 0.5f; // s after Recover begins in which the next chain hit may start
        internal const float ArenaWallMargin = 0.5f;

        public float ArenaHalfExtent => arenaHalfExtent;

        protected internal EnemyDefinition Definition => definition;

        /// <summary>P5-03: drives the hit-spark look (EnemyDefinition.materialClass).</summary>
        public MaterialClass VfxClass => definition != null ? definition.materialClass : MaterialClass.Organic;

        // P3-07 feints: read once per windup (BeginAttack), so each draw advances the seeded stream.
        protected override float TelegraphTime => (definition.telegraphMaxTime > definition.telegraphTime
            ? Mathf.Lerp(definition.telegraphTime, definition.telegraphMaxTime, telegraphRng.NextFloat())
            : definition.telegraphTime) * WindupScale;

        /// <summary>P8-06: the Banner Commander rallying this enemy (one at a time, so never stacked); null = none.</summary>
        internal BannerCommander RalliedBy;
        /// <summary>P8-06: the small pennant shown above the head while rallied (made once, then toggled).</summary>
        internal GameObject RallyCue;
        /// <summary>P8-06: windup multiplier from a living commander's banner (read at each windup start).</summary>
        public float WindupScale => RalliedBy != null ? BannerCommander.RallyWindupScale
            : Hasted ? SectorMechanicRules.HasteWindupScale : 1f; // never stacked

        /// <summary>A18.7 scan beam: every enemy attacks faster until this Time.time (set and cleared by SectorHazards).</summary>
        public static float HasteUntil;
        /// <summary>A18.7 bounty light: its time ran out, so this enemy attacks at the scan-beam haste until it dies.</summary>
        [System.NonSerialized] public bool Enraged;
        private bool Hasted => Enraged || Time.time < HasteUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHaste() => HasteUntil = 0f;

        /// <summary>Seconds until the next attack, after the scan-beam haste and the P6-03 assist.</summary>
        internal float NextCooldown() => AccessibilityOptions.Cooldown(
            definition.attackCooldown * (Hasted ? SectorMechanicRules.HasteCooldownScale : 1f), GameSettings.Active.EnemyCooldownScale);

        /// <summary>P8-06: where Chase stops walking. Melee still only swings within attackRange (Leaper waits at
        /// leap range, Banner Commander hangs back behind its allies).</summary>
        protected internal virtual float HoldRange => definition.attackRange;
        private RunRng telegraphRng = new RunRng(1);

        /// <summary>P3-07: seeds the randomized-telegraph stream from the run (deterministic per node).</summary>
        public void SeedTelegraph(uint seed) => telegraphRng = new RunRng(seed);
        protected override float ActiveTime => definition.activeTime;
        protected override float RecoverTime => definition.recoverTime;
        protected override float StaggerTime => definition.staggerTime;
        protected override Color EliteRim => definition.eliteRim;
        protected override float LifestealFraction => definition.vampiric ? 0.5f : 0f;
        protected override float AttackDamage => definition.damage;

        // After Recover/Stagger, drop back into Chase rather than Idle — the Idle state's
        // 0.2s settle gate is meant for the very first spawn only.
        // P3-02 / D-07: super-armor types never flinch; a resisted hit never flinches either.
        protected override bool FlinchEnabled => !definition.superArmor && !ConsumeResisted();
        protected override bool FlinchCancelsWindup => !definition.superArmor && !definition.hyperArmourWindup && base.FlinchCancelsWindup;

        protected override float PoseArmScale => definition.poseArmScale;
        protected override float PoseTwistDegrees => definition.poseTwistDegrees;
        protected override float PoseLeanDegrees => definition.poseLeanDegrees;
        protected override bool PoseWholeBody => definition.poseWholeBody;
        protected override float MaxTurnDegreesPerSecond => definition.turnRateDegrees;

        // BUG-39 tells: gold rim while the state-based weakness is open, blue-grey rest rim for guarded kinds.
        protected override bool WeakOpen => definition != null && !BossGuarded && (shieldGuard && state == State.Stagger && !IsFlinching
            || WeaknessRules.IsOpen(definition.weakness, state == State.Stagger && !IsFlinching, AttackOpen,
            state == State.Recover, Time.time - lastBlinkTime < WeaknessRules.BlinkWindow, WeaponId.ParryAvailable(RunState.LoadoutId)));
        protected override bool WeakGuarded => definition != null && (BossGuarded || WeaknessRules.RestsGuarded(definition.weakness, WeaponId.ParryAvailable(RunState.LoadoutId)));

        /// <summary>BUG-39: this enemy's current weakness rule (first-encounter teach key).</summary>
        public WeaknessKind Weakness => definition != null ? definition.weakness : WeaknessKind.None;

        protected override State StateAfterRecover => State.Chase;
        protected override State StateAfterStagger => State.Chase;

        // Parry window includes late Windup so a player can pre-empt the chop.
        protected override bool IsInParryWindow()
            => state == State.Active
            || (state == State.Windup && timer >= CurrentTelegraph * 0.75f);

        // bladeTip is the point that actually sweeps through the chop (weapon is the static pivot) —
        // the same point already used for the parry capsule below, so it doubles as the G4 Blade
        // Clash swing-speed tracker's sample point.
        protected override Transform SwingTrackPoint => bladeTip != null ? Tip : weapon;
        // P8-04: ranged kits author edgeBase == tip, so their edge runs from the weapon root (barrel / bow) to the tip.
        protected override Transform EdgeBase
        {
            get
            {
                if (bladeTip == null || bladeBase == null) return weapon;
                bool flat = (Base.position - Tip.position).sqrMagnitude < 1e-4f;
                return flat && Tip.parent != null ? Tip.parent : Base;
            }
        }

        protected override void Awake()
        {
            if (definition == null)
            {
                Debug.LogWarning("[Enemy] No EnemyDefinition assigned — using default stats.", this);
                definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            }
            base.Awake();
            posture = GetComponent<PostureMeter>();
            GrantShieldGuard();
            ApplyDefinition();
            if (bladeTip == null)
                Debug.LogError("[Enemy] bladeTip not wired — parry detection disabled.", this);
            groundY = transform.position.y;
            InitWeakMarks();
        }

        // ---- BUG-39 weak-point markers ----
        private const float SlabFlickerSeconds = 0.12f, FlareSeconds = 0.2f;
        private static readonly Color OpenMarkColor = OpenColor * 2f;   // HDR: reads at 3-8 m in the dark arena
        private static readonly Color GuardMarkColor = GuardColor * 1.5f;
        private Vector3[] markBaseScale; // [i] = weakMarks[i]; [Length] = ArchetypeMark
        private float slabFlickerUntil = -1f;
        private float fxStart, fxEnd = -1f;
        private bool fxPulse; // true: first-encounter pulse, false: exploit flare
        private bool crackGold;

        private static Mesh sideArrow;
        private bool sideMarks;

        /// <summary>Backstab (B6-2): a gold arrow beside each hip, pointing round the body to the core on its back; from the front nothing else says "go behind".
        /// Alternating: a gold arrow over each shoulder, pointing down at the side to hit. Replaces the baked slabs (too small to
        /// notice in a fight) and gives the bosses, which never had any, the same mark.</summary>
        private void BuildSideArrows()
        {
            if (sideArrow == null)
            {
                sideArrow = new Mesh { name = "Ronin7_SideArrow", hideFlags = HideFlags.DontSave,
                    vertices = new[] { new Vector3(0f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f) },
                    triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1, 1, 4, 3, 1, 3, 2 } };
                sideArrow.RecalculateBounds();
            }
            if (weakMarks != null) foreach (Renderer old in weakMarks) if (old != null) old.enabled = false;
            float h = 1.8f;
            if (bodyRenderer != null) { DodgeEyes.RootBounds(transform, bodyRenderer, out Vector3 c, out Vector3 size); h = c.y + size.y * 0.5f; }
            weakMarks = new Renderer[2];
            sideMarks = true;
            bool round = definition.weakness == WeaknessKind.Backstab;
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("SideArrow" + i) { hideFlags = HideFlags.DontSave };
                go.AddComponent<MeshFilter>().sharedMesh = sideArrow;
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3((i == 0 ? -0.15f : 0.15f) * h, 0.96f * h, 0f);
                if (round) go.transform.SetLocalPositionAndRotation(new Vector3((i == 0 ? -0.34f : 0.34f) * h, 0.6f * h, 0f), Quaternion.Euler(0f, i == 0 ? -30f : 30f, i == 0 ? -90f : 90f));
                go.transform.localScale = new Vector3(0.12f, 0.14f, 0.12f) * h;
                if (round) go.transform.localScale = new Vector3(0.1f, 0.2f, 0.1f) * h; // slimmer: seen from the side it must still read as an arrow
                weakMarks[i] = r;
            }
        }

        private void InitWeakMarks()
        {
            if (definition.weakness == WeaknessKind.Alternating || definition.weakness == WeaknessKind.Backstab) BuildSideArrows();
            int n = weakMarks != null ? weakMarks.Length : 0;
            markBaseScale = new Vector3[n + 1];
            for (int i = 0; i < n; i++)
            {
                if (weakMarks[i] == null) continue;
                weakMarks[i].sharedMaterial = VrUiMaterials.SharedUnlit;
                markBaseScale[i] = weakMarks[i].transform.localScale;
                RendererTint.Apply(weakMarks[i], definition.weakness == WeaknessKind.PostureOnly ? GuardMarkColor : OpenMarkColor);
                // The side arrows are switched by TickWeakMarks; the Construct crack is always on.
                weakMarks[i].enabled = !sideMarks;
            }
            if (ArchetypeMark != null) markBaseScale[n] = ArchetypeMark.transform.localScale;
        }

        /// <summary>BUG-39 first-encounter cue: pulse the weak-point marker (the archetype mark when there
        /// is none) for <paramref name="seconds"/> real time.</summary>
        public void PulseWeakPoint(float seconds) { fxPulse = true; fxStart = Time.unscaledTime; fxEnd = fxStart + seconds; }

        private void FlareWeakPoint() { fxPulse = false; fxStart = Time.unscaledTime; fxEnd = fxStart + FlareSeconds; }

        /// <summary>Per frame, allocation-free: slab guard state, shoulder side, crack growth, pulse/flare scale.</summary>
        private void TickWeakMarks()
        {
            if (state == State.Dead || markBaseScale == null) return;
            var kind = definition.weakness;
            bool broken = state == State.Stagger && !IsFlinching;
            Renderer slab = ArchetypeMark;

            // HeavyBreak: the archetype slab IS the guard arc. Up (archetype cyan) = guarded; a resisted
            // slow hit flickers it blue-grey; a heavy-break stagger hides it ("shattered") until recovery.
            if (kind == WeaknessKind.HeavyBreak && slab != null)
            {
                if (slab.enabled == broken) slab.enabled = !broken;
                if (shieldEdge != null && shieldEdge.enabled == broken) shieldEdge.enabled = !broken;
                if (slabFlickerUntil > 0f && Time.unscaledTime >= slabFlickerUntil)
                {
                    slabFlickerUntil = -1f;
                    if (shieldEdge != null) RendererTint.Apply(shieldEdge, ShieldEdgeColor);
                    else RendererTint.Apply(slab, ArchetypeColor);
                }
            }

            int n = weakMarks != null ? weakMarks.Length : 0;
            float fx = MarkFxScale();
            if (kind == WeaknessKind.Backstab && sideMarks)
            {
                // Only while the player stands where a hit is resisted: behind it the core takes over, staggered the gold edge does.
                Camera cam = Camera.main;
                bool on = cam != null && IsAggro && !broken && !WeaknessRules.IsBehind(transform.position, transform.forward, cam.transform.position);
                SetMark(0, on);
                SetMark(1, on);
                if (on) fx *= SideMarkScale(Vector3.Distance(cam.transform.position, transform.position + Vector3.up));
                ScaleMark(weakMarks[0], markBaseScale[0], fx);
                ScaleMark(weakMarks[1], markBaseScale[1], fx);
            }
            else if (sideMarks && kind != WeaknessKind.Alternating) { SetMark(0, false); SetMark(1, false); } // a boss phase with another rule
            if (kind == WeaknessKind.Alternating && n >= 2)
            {
                // Gold on the shoulder opposite the last hit while the alternating window is live.
                int open = lastHitSide != 0 && Time.time - lastHitTime < WeaknessRules.AlternatingWindow ? -lastHitSide : 0;
                bool pulsing = fxEnd > 0f && fxPulse;
                SetMark(0, open < 0 || pulsing);
                SetMark(1, open > 0 || pulsing);
                if (open != 0 || pulsing)
                {
                    Camera cam = Camera.main;
                    if (cam != null) fx *= SideMarkScale(Vector3.Distance(cam.transform.position, weakMarks[open > 0 ? 1 : 0].transform.position));
                    ScaleMark(weakMarks[0], markBaseScale[0], fx);
                    ScaleMark(weakMarks[1], markBaseScale[1], fx);
                }
            }
            else if (kind == WeaknessKind.PostureOnly && n >= 1 && weakMarks[0] != null)
            {
                // Crack grows with posture; flares gold at the break (stagger).
                if (broken != crackGold) { crackGold = broken; RendererTint.Apply(weakMarks[0], broken ? OpenMarkColor : GuardMarkColor); }
                float f = posture != null ? posture.Fraction : 0f;
                Vector3 b = markBaseScale[0];
                weakMarks[0].transform.localScale = new Vector3(b.x * Mathf.Lerp(0.15f, 1f, broken ? 1f : f) * fx, b.y * fx, b.z * fx);
                if (fxEnd > 0f && Time.unscaledTime >= fxEnd) fxEnd = -1f;
                return;
            }

            if (fxEnd < 0f) return;
            if (n > 0) for (int i = 0; i < n; i++) ScaleMark(weakMarks[i], markBaseScale[i], fx);
            else ScaleMark(slab, markBaseScale[n], fx);
            if (Time.unscaledTime >= fxEnd) fxEnd = -1f; // fx was 1 this frame: scales are back at rest
        }

        /// <summary>Pure: the side arrows keep their size from <see cref="SideMarkFull"/> m outward and shrink with the distance
        /// closer in, so they never look bigger than they do at that range.</summary>
        internal static float SideMarkScale(float distance) => Mathf.Clamp(distance / SideMarkFull, 0.2f, 1f);
        internal const float SideMarkFull = 2.2f;

        private float MarkFxScale()
        {
            if (fxEnd < 0f) return 1f;
            float now = Time.unscaledTime;
            if (now >= fxEnd) return 1f;
            float t = now - fxStart;
            return fxPulse ? 1f + 0.4f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * AccessibilityOptions.WeakPointBeatHz(GameSettings.Active.ReduceFlashes))) // 3 beats a second (1.5 with Reduce Flashes)
                           : 1f + 0.5f * (1f - t / (fxEnd - fxStart));         // pop, then settle
        }

        private void SetMark(int i, bool on)
        {
            var r = weakMarks[i];
            if (r != null && r.enabled != on) r.enabled = on;
        }

        private static void ScaleMark(Renderer r, Vector3 baseScale, float k)
        {
            if (r != null) r.transform.localScale = baseScale * k;
        }

        /// <summary>Health, posture and weakness filter from <see cref="definition"/>. Awake, and again on
        /// every boss phase swap (P3-07), so the per-hit weakness latches start fresh for the new rule.</summary>
        private void ApplyDefinition()
        {
            health.Configure(definition.maxHealth);
            if (definition.postureMaxFraction > 0f && posture != null)
                posture.Configure(definition.PostureMax(), definition.postureGainMultiplier);
            if (definition.postureBreakBonusFraction > 0f && posture != null)
                posture.BreakBonusDamage = health.Max * definition.postureBreakBonusFraction; // FilterDamage passes ApplyingBonus through unchanged
            health.DamageFilter = IsBoss ? FilterBossDamage : definition.weakness != WeaknessKind.None ? FilterDamage : null; // one delegate per spawn/phase
            resistedThisHit = false;
            lastHitSide = 0;
            lastHitTime = float.NegativeInfinity;
            lastBlinkTime = float.NegativeInfinity;
            if (posture != null) posture.NextHitGainScale = 1f;
        }

        // ---- P3-07 boss phases ----
        private EnemyDefinition[] nextPhases;
        private int phase; // 0 = first phase; also the count of phases consumed from nextPhases

        /// <summary>P3-07: queue the definitions that replace this one, in order, each time health hits 0.
        /// The boss only dies (Died/EntityDied) after the last one is spent.</summary>
        public void ConfigurePhases(EnemyDefinition[] next)
        {
            nextPhases = next;
            phase = 0;
            bossTotalHealth = definition != null ? definition.maxHealth : 0f;
            foreach (EnemyDefinition d in next) bossTotalHealth += d.maxHealth;
            openingLeft = bossTotalHealth * OpeningShare;
            Health h = GetComponent<Health>(); // may run before Awake (A3.1 inactive spawn)
            h.DeathInterceptor = AdvancePhase;
            h.ReviveFraction = 1f;
        }

        /// <summary>P3-07 death interceptor: false once no phases remain (the blow kills); otherwise swaps to
        /// the next definition, refills health/posture, re-arms the weakness filter, blinks away from the player and
        /// publishes <see cref="BossPhaseChanged"/> (adds are the arena's job, never the boss's — A5.1).</summary>
        internal virtual bool AdvancePhase()
        {
            if (nextPhases == null || phase >= nextPhases.Length) return false;
            definition = nextPhases[phase++];
            ApplyDefinition();
            BlinkAway();
            EventBus.Publish(new BossPhaseChanged(gameObject, phase));
            return true;
        }

        // ---- 0.18.3 boss openings: bosses were staggered again and again until they died (4 to 22 s) ----
        /// <summary>Most of a boss's total health (all phases) that one of its attack cycles can cost it.</summary>
        internal const float OpeningShare = 1f / 10.5f; // 0.18.5: boss health went to 75%, so this keeps the damage per opening and drops a quarter of the openings
        /// <summary>Damage that still gets through while it guards.</summary>
        internal const float GuardedScale = 0.1f;
        /// <summary>The guard drops by itself after this long, in case the boss cannot reach the player to strike.</summary>
        internal const float GuardSeconds = 6f;
        internal const float BlinkAwayDistance = 5f;
        private const float StepBackDistance = 2f, StepBackSeconds = 0.3f, StepBackPause = 0.5f, BlinkAwayPause = 1f;
        private float bossTotalHealth, openingLeft;
        private float guardUntil = -1f;
        private bool guardArmed; // the boss has begun an attack since it raised the guard

        /// <summary>The opening is spent: hits barely count until the boss's next strike goes live or is parried.</summary>
        internal bool BossGuarded => guardUntil > 0f;

        /// <summary>Boss damage filter: the weakness rule, then the per-opening limit. A sourceless hit is scripted (dev tools, tests) and never limited.</summary>
        private float FilterBossDamage(DamageInfo info)
        {
            if (BossGuarded && info.Source != null)
            {
                bool quiet = info.Type == DamageType.Status || (posture != null && posture.ApplyingBonus);
                if (!quiet) EventBus.Publish(new HitResisted(info.Point, gameObject));
                return info.Amount * GuardedScale;
            }
            float amount = definition.weakness != WeaknessKind.None ? FilterDamage(info) : info.Amount;
            if (info.Source == null) return amount;
            if (amount < openingLeft) { openingLeft -= Mathf.Max(0f, amount); return amount; }
            amount = openingLeft;
            RaiseGuard();
            // A strike already on its way still comes (same warning time); otherwise break free and step back.
            if (state != State.Windup && state != State.Active) BreakFree(StepBackPause);
            return amount;
        }

        private void RaiseGuard()
        {
            openingLeft = 0f;
            guardUntil = Time.time + GuardSeconds;
            guardArmed = false;
            if (posture != null) posture.Locked = true;
        }

        private void BreakFree(float pause)
        {
            Strikes?.BreakCombo();
            chainDone = 0; comboCut = 0f; chainDeadline = float.NegativeInfinity;
            ResetWeaponRest();
            Enter(State.Chase);
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + pause);
            if (target == null) return;
            Vector3 away = transform.position - target.transform.position; away.y = 0f;
            Displace(away.normalized * StepBackDistance, StepBackSeconds, forced: true);
        }

        private void BlinkAway()
        {
            RaiseGuard();
            BreakFree(BlinkAwayPause);
            if (target == null) return;
            Camera cam = Camera.main; // the head, not the rig root: they can be metres apart in roomscale
            Vector3 from = cam != null ? cam.transform.position : target.transform.position;
            Vector3 fwd = cam != null ? cam.transform.forward : target.transform.forward;
            from.y = transform.position.y;
            Displace(AwaySpot(from, fwd, BlinkAwayDistance, arenaHalfExtent) - transform.position, 0f);
            EventBus.Publish(new EnemyActivated(gameObject)); // violet beam + reverse dissolve, like a fresh spawn
        }

        private static readonly float[] AwayAngles = { 0f, 40f, -40f, 80f, -80f, 130f, -130f, 180f };

        /// <summary>Pure: a point about <paramref name="distance"/> m from the player, as close to where they look as the walls allow.</summary>
        internal static Vector3 AwaySpot(Vector3 player, Vector3 fwd, float distance, float halfExtent)
        {
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude < 1e-6f ? Vector3.forward : fwd.normalized;
            Vector3 best = player;
            float bestDist = -1f;
            foreach (float a in AwayAngles)
            {
                Vector3 p = ClampToArena(player + Quaternion.Euler(0f, a, 0f) * fwd * distance, halfExtent);
                float d = Vector3.Distance(p, player);
                if (d >= distance * 0.8f) return p;
                if (d > bestDist) { bestDist = d; best = p; }
            }
            return best;
        }

        private void TickBossGuard()
        {
            if (BossGuarded && (Time.time >= guardUntil || (guardArmed && (state == State.Active || state == State.Stagger))))
            {
                guardUntil = -1f;
                openingLeft = bossTotalHealth * OpeningShare;
            }
            // Hits on a staggered boss must not build the next stagger.
            if (posture != null) posture.Locked = BossGuarded || state == State.Stagger;
        }

        // FacePlayer every frame while engaging or telegraphing — NOT during Active/Recover/
        // Stagger, so the body locks orientation during the chop animation. Matches the
        // original per-case FacePlayer placement.
        protected override void BeforeStateTick()
        {
            if (state == State.Idle || state == State.Chase || state == State.Windup || (CurrentStrike.strafe > 0f && (state == State.Active || state == State.Recover)) || (move != ShotMove.None && state == State.Recover))
                FacePlayer();
            StrafeTick();
            MoveTick();
            aroundCover = false; // the chase tick sets it again while a piece stands in the way
            if (state != State.Chase && move == ShotMove.None)
            {
                hoverWant = Vector3.zero;
                CoastOrStop(); // every Chase entry ramps up from a standstill
            }
        }

        // Room cover: bodies are not physics, so they steer and slide around it here.
        protected const float BodyRadius = 0.4f;
        private const float CoverPushSpeed = 12f; // faster than any walk; a spawn or blink that lands inside eases out
        private bool aroundCover;
        private Vector3 wayPoint;
        protected override Vector3 FacePoint => (aroundCover && state == State.Chase) || (ShotMoves.Turns(move) && !arrived) ? wayPoint : base.FacePoint;

        // ---- P3-09 (BUG-38) ----
        private Vector3 hoverVel, hoverWant;
        private float hoverBank, bobPhase;
        private bool hovering;
        private bool IsBoss => nextPhases != null;

        /// <summary>A15.9: the Whip lasso cannot grab this. Later boss phases are unflagged clones, so the phase list counts too.</summary>
        public bool IsEliteOrBoss => Submerged || IsBoss || (definition != null && (definition.isElite || definition.isBoss));
        /// <summary>P12-02: a boss in any phase (Headsman's Cord spares it).</summary>
        public bool IsBossBody => IsBoss || (definition != null && definition.isBoss);
        /// <summary>P13-13 Diver: under the floor, so no aimed skill (lasso, homing, hook, spirit blade) may pick it.</summary>
        public virtual bool Submerged => false;

        /// <summary>First-encounter HUD line (at most 18 chars) when the weakness kind's own line does not fit this enemy.</summary>
        public virtual string TeachHint => null;
        /// <summary>A15.9: the spawn-height latch the lasso lands the body back on.</summary>
        public float GroundY => groundY;

        /// <summary>Drones: ask to move along <paramref name="dir"/> (flat, unit or zero) at moveSpeed. The velocity
        /// eases toward it (no instant reversals) and the rig banks/bobs; the root stays on the ground latch.</summary>
        protected void Hover(Vector3 dir)
        {
            if (!hovering) { hovering = true; bobPhase = (transform.position.x * 7.3f + transform.position.z * 3.1f); }
            hoverWant = dir * definition.moveSpeed;
        }

        private void HoverTick(float dt)
        {
            Vector3 prev = hoverVel;
            hoverVel = MovementSmoothing.StepVelocity(hoverVel, hoverWant, definition.acceleration, definition.deceleration, dt);
            if (hoverVel.sqrMagnitude > 1e-6f && displaceLeft <= 0f) Displace(hoverVel * dt, 0f); // arena-clamped, ground-latched; an instant step would cancel a running slide (Chain Hook pull)
            float lateral = dt > 0f ? Vector3.Dot((hoverVel - prev) / dt, transform.right) : 0f;
            hoverBank = MovementSmoothing.StepEase(hoverBank, MovementSmoothing.BankTarget(lateral), MovementSmoothing.BankEase, dt);
            PoseHover(hoverBank, MovementSmoothing.HoverBob(Time.time, bobPhase));
        }

        // Bosses carry momentum into the windup (braking at a heavy decel) instead of stopping dead;
        // stagger and death still stop at once. Everyone else keeps the old "ramp up from a standstill".
        /// <summary>Regulars that run into their windup as bosses do.</summary>
        protected virtual bool CoastsIntoWindup => false;

        private void CoastOrStop()
        {
            if (!(IsBoss || CoastsIntoWindup || (CurrentStrike.move != ShotMove.None && state == State.Windup)) || chaseSpeed <= 0f || state == State.Stagger || state == State.Dead) { chaseSpeed = 0f; return; }
            float dt = Time.deltaTime;
            chaseSpeed = MovementSmoothing.StepSpeed(chaseSpeed, 0f, definition.acceleration,
                definition.deceleration * MovementSmoothing.BossBrakeScale, dt);
            if (displaceLeft <= 0f) Displace(transform.forward * (chaseSpeed * dt), 0f); // never cancels a running slide
        }

        // Beta B3: walks sideways through a Strike.strafe attack; turns round at a wall or a piece of cover.
        private float strafeSpeed;
        protected float strafeSide;
        private const float StrafeProbe = 0.7f;
        private void StrafeTick()
        {
            if (CurrentStrike.strafe <= 0f || (state != State.Windup && state != State.Active && state != State.Recover)) { strafeSpeed = 0f; return; }
            if (strafeSide == 0f) strafeSide = Random.value < 0.5f ? -1f : 1f;
            Vector3 p = transform.position, probe = p + transform.right * (strafeSide * StrafeProbe);
            if (ClampToArena(probe, arenaHalfExtent) != probe || Cover.PushOut(probe, BodyRadius) != probe) { strafeSide = -strafeSide; strafeSpeed = 0f; return; }
            strafeSpeed = MovementSmoothing.StepSpeed(strafeSpeed, CurrentStrike.strafe * definition.moveSpeed, definition.acceleration, definition.deceleration, Time.deltaTime);
            if (displaceLeft <= 0f) transform.position = p + transform.right * (strafeSide * strafeSpeed * Time.deltaTime);
        }

        // Beta B4: the way to the ShotMove goal while the weapon reloads. Turning moves walk where the body faces, as the chase does.
        private ShotMove move;
        private Vector3 moveGoal;
        private float moveUntil;
        private bool arrived;

        private void StartMove(Strike s)
        {
            move = s.move;
            arrived = roaming = false;
            if (move == ShotMove.None) return;
            moveGoal = ShotMoves.Goal(ref move, transform.position, target.transform.position, Random.value < 0.5f ? -1f : 1f, s.KiteMin, s.KiteMax, arenaHalfExtent, BodyRadius);
            wayPoint = moveGoal;
            moveUntil = Time.time + (nextAttackTime - Time.time) * ShotMoves.Share(move);
            chaseSpeed = 0f;
        }

        // Beta B4-5: a shooter that has to wait walks to and fro round the player at its own range.
        private const float RoamSeconds = 1.5f;
        private bool roaming;

        private void StartRoam(Strike s)
        {
            var cam = Camera.main;
            float off = cam != null ? Vector3.SignedAngle(Vector3.ProjectOnPlane(transform.position - target.transform.position, Vector3.up), Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up), Vector3.up) : 0f;
            strafeSide = RoamSide(off, strafeSide != 0f ? strafeSide : Random.value < 0.5f ? -1f : 1f);
            move = ShotMove.NewSpot;
            arrived = false;
            roaming = true;
            moveGoal = ShotMoves.Goal(ref move, transform.position, target.transform.position, strafeSide, s.KiteMin, s.KiteMax, arenaHalfExtent, BodyRadius);
            wayPoint = moveGoal;
            moveUntil = Time.time + RoamSeconds;
        }

        /// <summary>Pure: to and fro, but back towards where the player looks from <paramref name="offView"/> degrees out: a shot from the flank cannot be sidestepped.</summary>
        internal static float RoamSide(float offView, float lastSide) => Mathf.Abs(offView) > 30f ? Mathf.Sign(offView) : -lastSide;

        protected void EndMove() => move = ShotMove.None;

        private void MoveTick()
        {
            if (move == ShotMove.None) return;
            float left = moveUntil - Time.time;
            if ((state != State.Recover && state != State.Chase) || left <= 0f)
            {
                if (!ShotMoves.Turns(move) || arrived) chaseSpeed = 0f; // it was not walking forwards
                move = ShotMove.None;
                if (state == State.Recover && timer >= SettleTime) Enter(State.Chase); // walks back into range while the reload runs out
                return;
            }
            Vector3 p = transform.position, to = moveGoal - p;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.12f)
            {
                chaseSpeed = 0f;
                arrived = true; // stays there, facing the player, until the time is up
            }
            if (arrived) return;
            wayPoint = Cover.Way(p, moveGoal, BodyRadius);
            Vector3 dir = wayPoint - p;
            dir.y = 0f;
            dir.Normalize();
            float align = 1f;
            if (ShotMoves.Turns(move))
            {
                Vector3 fwd = transform.forward;
                align = Mathf.Clamp01(Vector3.Dot(fwd, dir));
                dir = fwd;
            }
            float want = Mathf.Min(MovementSmoothing.ArrivalSpeed(definition.moveSpeed, dist - chaseSpeed * Time.deltaTime, definition.deceleration), definition.deceleration * left);
            chaseSpeed = MovementSmoothing.StepSpeed(chaseSpeed, align * want, definition.acceleration, definition.deceleration, Time.deltaTime);
            if (displaceLeft <= 0f) transform.position = p + dir * Mathf.Min(chaseSpeed * Time.deltaTime, dist);
        }

        protected override bool WantsKneel => (arrived && move == ShotMove.Cover) || base.WantsKneel;

        /// <summary>Another turn-taker is mid-attack. Read live, never stored: one that dies, staggers or walks off frees the turn at once.
        /// Who goes next is up to <see cref="TakeSlot"/>.</summary>
        internal bool PartnerShooting()
        {
            for (int i = 0; i < Health.Active.Count; i++)
                if (Health.Active[i] != health && Health.Active[i].TryGetComponent(out Enemy e) && e.HoldsTurn) return true;
            return false;
        }
        internal bool HoldsTurn => CurrentStrike.takeTurns && (state == State.Windup || state == State.Active);

        // ---- Beta B4-5: at most ShotRules.MaxShooters attack at once ----
        /// <summary>Off only for measuring.</summary>
        internal static bool limitShooters = true;
        private float waitingSince = -1f;
        private int waitSeen = -2; // last frame it could have shot but had to wait
        private bool waitsTurn;
        /// <summary>More shooters in the room than may attack at once (set by <see cref="TakeSlot"/>).</summary>
        protected bool crowded;

        protected virtual bool Shoots => WeaponKit != null && WeaponKit.ranged;

        /// <summary>From the start of the warning to the last shot, and on between two shots of a combo. Read live, so anything that ends the attack frees the slot.</summary>
        internal virtual bool HoldsShot => ((state == State.Windup || state == State.Active) && CurrentStrike.Ranged)
            || ((state == State.Recover || state == State.Chase) && Time.time <= chainDeadline && ComboPending && NextStrike().Ranged);

        /// <summary>A lob goes over a piece of cover; every other shot needs a free line.</summary>
        private bool Sees(Strike s) => s.airTime > 0f || target == null || !Cover.Between(transform.position, target.transform.position);

        /// <summary>May the ranged attack <paramref name="next"/> start now? Otherwise it queues: the longest wait goes first, and one that cannot
        /// shoot right now holds nobody up. A boss never waits, but his volley takes a slot from his helpers.</summary>
        internal bool TakeSlot(Strike next)
        {
            crowded = false;
            if (!limitShooters) return !(next.takeTurns && PartnerShooting());
            if (IsBossBody) return true;
            bool sees = Sees(next), turnTaken = false;
            int shooters = 1, taken = 0, limit = ShotRules.MaxShooters(RunState.CurrentNode.Sector);
            for (int i = 0; i < Health.Active.Count; i++)
            {
                if (Health.Active[i] == health || !Health.Active[i].TryGetComponent(out Enemy e) || e.state == State.Dead) continue;
                if (e.Shoots) shooters++;
                if (e.HoldsShot && (!sees || e.Sees(e.CurrentStrike))) taken++; // one that lost its line frees its slot, but only for a shooter that has one
                turnTaken |= e.HoldsTurn;
            }
            float since = waitingSince >= 0f ? waitingSince : Time.time;
            bool olderTurn = false;
            for (int i = 0; i < Health.Active.Count; i++)
            {
                if (Health.Active[i] == health || !Health.Active[i].TryGetComponent(out Enemy e) || e.state != State.Chase
                    || e.waitSeen < Time.frameCount - 1 || e.waitingSince >= since) continue;
                olderTurn |= e.waitsTurn;
                if (!(e.waitsTurn && turnTaken)) taken++;
            }
            crowded = shooters > limit;
            if (taken < limit && !(next.takeTurns && (turnTaken || olderTurn))) { waitingSince = -1f; waitSeen = -2; return true; }
            if (sees)
            {
                waitingSince = since;
                waitSeen = Time.frameCount;
                waitsTurn = next.takeTurns;
            }
            return false;
        }

        protected override void OnIdleTick()
        {
            // Brief settle on spawn before chasing (original used a dedicated Idle→Chase
            // transition gated on timer > 0.2s; same effect here).
            if (timer > 0.2f) Enter(State.Chase);
        }

        protected override void Update()
        {
            base.Update();
            if (IsBoss && state != State.Dead) TickBossGuard();
            TickWeakMarks();
            TickOrbs();
            if ((CurrentStrike.aimAhead || CurrentStrike.forked) && (state == State.Windup || state == State.Active)) TrackHead(Time.deltaTime);
            if (hovering && state != State.Dead) HoverTick(Time.deltaTime);
            if (displaceLeft <= 0f) return;
            if (state == State.Dead || (state == State.Stagger && !displaceForced)) { displaceLeft = 0f; return; } // a deflected lunge stops
            float dt = Mathf.Min(Time.deltaTime, displaceLeft);
            displaceLeft -= dt;
            Vector3 pos = displaceForced ? displaceEnd - displaceVel * displaceLeft : transform.position + displaceVel * dt;
            pos.y = groundY;
            transform.position = pos;
        }

        protected override void OnBeginAttack()
        {
            shotsFired = 0; dodgeSide = Random.value < 0.5f ? -1f : 1f; aimLocked = false; headVelocity = Vector3.zero; headSeen = false;
            if (Time.time > chainDeadline) { chainDone = 0; comboCut = 0f; } // a broken chain (parry/flinch) starts fresh
            if (BossGuarded) guardArmed = true;
            else openingLeft = bossTotalHealth * OpeningShare;
        }

        private bool FollowUpBlocked => !NextStrike().Ranged && Cover.Between(transform.position, target.transform.position);

        /// <summary>Ends a chain or combo early, with the cooldown its last hit would have started.</summary>
        internal void DropChain()
        {
            Strikes?.BreakCombo();
            nextAttackTime = Time.time + NextCooldown() + comboCut;
            chainDone = 0; comboCut = 0f; chainDeadline = float.NegativeInfinity;
        }

        /// <summary>A waiting shooter on its walk: shoots as soon as it may. True = back to the normal chase (the player came into reach or walked off).</summary>
        private bool RoamEnds()
        {
            Vector3 to = target.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            useCloseStrikes = dist <= definition.attackRange;
            Strike next = NextStrike();
            if (!next.Ranged || dist > next.KiteMax + ShotMoves.Slack(next.move)) { EndMove(); return true; }
            if (Sees(next) && TakeSlot(next)) { EndMove(); BeginAttack(); }
            return false;
        }

        protected override void OnChaseTick()
        {
            if (move != ShotMove.None && !(roaming && RoamEnds())) return; // MoveTick walks
            if (Time.time <= chainDeadline && FollowUpBlocked) DropChain(); // the player got behind a piece between two hits: walk round
            else if (Time.time <= chainDeadline) { BeginAttack(); chainDeadline = float.NegativeInfinity; return; } // next hit of a chain (clear AFTER: OnBeginAttack keeps chainDone while the deadline is live)
            Vector3 to = target.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            useCloseStrikes = dist <= definition.attackRange && Time.time >= nextAttackTime; // not ready yet = back away as a shooter
            Strike next = NextStrike();
            bool ranged = next.Ranged;
            float range = ranged ? next.KiteMax : HoldRange; // P8-02c: shooters hold off at KiteMax
            if (ranged && dist < next.KiteMin && Time.time >= nextBackstep && state == State.Chase)
            {
                nextBackstep = Time.time + 1.5f;
                Displace(-to / Mathf.Max(dist, 1e-3f) * 1.5f, 0.35f);
            }

            // In reach is not enough: with a pillar in between it used to stop there and swing through it.
            bool blocked = (!ranged || next.move == ShotMove.Cover) && Cover.Between(transform.position, target.transform.position);
            bool fromAfar = ranged && !blocked && dist > range && dist <= range + ShotMoves.Slack(next.move) && Time.time >= nextAttackTime;
            if ((dist > range && !fromAfar) || blocked)
            {
                // P2-11: walk where the body faces (turn first, no sideways/backwards slide), ramp the
                // speed up and brake into attackRange instead of jumping between full speed and zero.
                wayPoint = Cover.Way(transform.position, target.transform.position, BodyRadius);
                aroundCover = wayPoint != target.transform.position;
                if (aroundCover) { to = wayPoint - transform.position; to.y = 0f; to = to.normalized * dist; }
                Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
                float align = IsBoss // P3-09: bosses turn in place before travelling
                    ? MovementSmoothing.TurnGate(Mathf.DeltaAngle(transform.eulerAngles.y, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg))
                    : Mathf.Clamp01(Vector3.Dot(fwd, to / dist));
                float decel = IsBoss ? definition.deceleration * MovementSmoothing.BossBrakeScale : definition.deceleration;
                // Brake for the gap left after this frame's step, or the discrete ramp lags and stops hard.
                // Round a piece the straight gap says nothing about the way left, so no braking there.
                float want = align * (aroundCover ? definition.moveSpeed : MovementSmoothing.ArrivalSpeed(definition.moveSpeed,
                    dist - range - chaseSpeed * Time.deltaTime, decel));
                chaseSpeed = MovementSmoothing.StepSpeed(chaseSpeed, want,
                    definition.acceleration, decel, Time.deltaTime);
                Vector3 pos = transform.position + fwd * (chaseSpeed * Time.deltaTime);
                pos.y = groundY;
                transform.position = pos;
            }
            else
            {
                if (!fromAfar) chaseSpeed = 0f; // arrival braking already brought it to ~0 here
                if (Time.time < nextAttackTime || !(ranged || dist <= definition.attackRange)) return;
                if (!ranged || TakeSlot(next)) BeginAttack();
                else if (crowded) StartRoam(next);
            }
        }

        // P10-00b, B6-2: back core of every Backstab enemy (Juggernaut and Warden had no mark at all). Lazy, then only toggled.
        private BackCore backCore;
        internal bool WantsBackCore => definition != null && definition.weakness == WeaknessKind.Backstab;

        protected override void TickMarkers()
        {
            if (WantsBackCore)
            {
                if (backCore == null) backCore = BackCore.Create(transform, bodyRenderer);
                backCore.Tick(true, Time.time, GameSettings.Active.ReduceFlashes);
            }
        }

        protected override void OnDied()
        {
            backCore?.Tick(false, 0f, true);
            base.OnDied();
        }

        protected override void TryDetectParry()
        {
            var blade = PlayerBladeWithin(ParryRadius);
            if (blade != null) Deflect(Tip.position, blade);
        }

        protected override bool TryAutoParry()
        {
            var mods = TargetMods();
            float power = mods != null ? mods.Boon(BoonEffectKind.AutoParry) : 0f;
            if (power <= 0f || Time.time < mods.AutoParryReadyAt) return false;
            var blade = PlayerBladeWithin(AutoParryRadius);
            if (blade == null) return false;
            mods.AutoParryReadyAt = Time.time + AutoParrySeconds / power;
            Deflect(Tip.position, blade);
            return true;
        }

        private BladeDamager PlayerBladeWithin(float radius)
        {
            if (!CurrentStrike.Parryable) return null; // P8-03: ranged and DODGE strikes ignore a blade parry
            if (bladeTip == null || weapon == null) return null;

            int n = Physics.OverlapCapsuleNonAlloc(ParryCapsuleStart, Tip.position,
                radius, _bladeHits, Layers.BladeMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var blade = _bladeHits[i].GetComponentInParent<BladeDamager>();
                if (blade != null && blade.CanParry) return blade; // A15.4: a non-parrying blade is skipped, keep looking
            }
            return null;
        }

        /// <summary>P8-03: blade only - the composed weapon's edgeBase (the arm pivot for prefab-baked kits).</summary>
        internal Vector3 ParryCapsuleStart => bladeBase != null ? Base.position : weapon.position;

        // +0.4 slop so a player who's just slipped out of range during Active still eats the hit.
        protected override bool IsInLandHitRange()
        {
            if (target == null || CurrentStrike.Ranged) return false;
            float r = LandHitRadius(CurrentStrike, definition.attackRange);
            return (target.transform.position - transform.position).sqrMagnitude <= r * r;
        }

        /// <summary>Pure (P8-06): how far a strike lands - its AoE radius, else attackRange + 0.4 m slop.</summary>
        internal static float LandHitRadius(Strike s, float attackRange) => s.aoeRadius > 0f ? s.aoeRadius : attackRange + 0.4f;

        public const string GroundSlamName = "Ground slam";

        /// <summary>P8-06 Juggernaut: a long, exaggerated (unparryable) overhead that lands on everything within
        /// <paramref name="radius"/>. Reads by the 1.5x heavy pose + Windup_Heavy sound, no colour needed.</summary>
        internal static AttackPattern GroundSlamPattern(float radius) => new AttackPattern
        {
            name = GroundSlamName, weight = 1,
            strikes = new System.Collections.Generic.List<Strike> { new Strike {
                direction = StrikeDirection.Overhead, windup = 1.8f, active = 1f, recovery = 1.6f, unparryable = true, aoeRadius = radius } },
        };

        /// <summary>P8-02c: wired by ProjectilePool (Enemies cannot see Ship): owner, muzzle, rotation, speed, damage, life, radius, colour, gravity, shape, blast radius.</summary>
        public static System.Action<GameObject, Vector3, Quaternion, float, float, float, float, Color, float, BulletShape, float> FireProjectile;
        public const float KiteMin = 5f, KiteMax = 7f;
        /// <summary>Bolts aim at the upper chest: the body capsule ends at the eyes, so one aimed there slid over a standing player.</summary>
        internal const float AimBelowEyes = 0.3f;
        private float nextBackstep;

        /// <summary>Pure: unit launch direction from <paramref name="from"/> that lands on <paramref name="to"/> at
        /// <paramref name="speed"/> under <paramref name="gravity"/> (low-angle arc; 45 degrees when out of range).</summary>
        public static Vector3 BallisticDirection(Vector3 from, Vector3 to, float speed, float gravity)
        {
            Vector3 d = to - from;
            if (gravity <= 0f) return d.normalized;
            Vector3 flat = new Vector3(d.x, 0f, d.z);
            float x = flat.magnitude;
            if (x < 1e-3f) return d.y >= 0f ? Vector3.up : Vector3.down;
            float v2 = speed * speed, disc = v2 * v2 - gravity * (gravity * x * x + 2f * d.y * v2);
            float theta = disc < 0f ? Mathf.PI / 4f : Mathf.Atan((v2 - Mathf.Sqrt(disc)) / (gravity * x));
            return flat / x * Mathf.Cos(theta) + Vector3.up * Mathf.Sin(theta);
        }

        private int shotsFired;
        private float dodgeSide = 1f;

        // Beta B4: the orbs that wait around a Strike.risen shooter. Shown from the live state only, so they are gone the frame it dies or staggers.
        private Renderer[] orbs;
        private bool orbsShown;
        private void BuildOrbs()
        {
            int n = 0;
            foreach (var p in Strikes.Patterns) foreach (var s in p.strikes) if (s.risen) n = Mathf.Max(n, s.Shots);
            if (n == 0) return;
            orbs = new Renderer[n];
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("WaitingOrb", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = BulletModels.MeshFor(WeaponKit.bullet);
                orbs[i] = go.GetComponent<Renderer>();
                orbs[i].sharedMaterial = Resources.Load<Material>("Vfx/BoltOrb");
                orbs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                orbs[i].enabled = false;
                RendererTint.Apply(orbs[i], OpenColor);
            }
        }

        private void TickOrbs()
        {
            if (orbs == null) return;
            bool show = state == State.Active && CurrentStrike.risen;
            if (!show && !orbsShown) return;
            if (show && !orbsShown) EventBus.Publish(new ProjectileImpact(transform.position + transform.forward * 0.5f, WeaponKit.bullet)); // the slam: the staff's own ripple and sound
            orbsShown = show;
            for (int i = 0; i < orbs.Length; i++)
            {
                orbs[i].enabled = show && i >= shotsFired && i < CurrentStrike.Shots;
                if (!orbs[i].enabled) continue;
                orbs[i].transform.position = OrbSpot(i);
                orbs[i].transform.localScale = Vector3.one * (CurrentStrike.boltRadius * 2f / transform.lossyScale.x);
            }
        }

        private Vector3 OrbSpot(int i) => transform.position + transform.rotation * ShotRules.OrbSpot(i, CurrentStrike.Shots, timer);

        private bool aimLocked, headSeen;
        private Vector3 lockedAim, headAt, headVelocity;

        /// <summary>The player's upper chest right now.</summary>
        private Vector3 AimPoint(Vector3 muzzle)
        {
            var cam = Camera.main;
            return cam != null ? cam.transform.position + Vector3.down * AimBelowEyes
                : target != null ? target.transform.position + Vector3.up * (1.6f - AimBelowEyes) : muzzle + transform.forward * 5f;
        }

        // World seconds on purpose: in slow time the player really covers more ground per second of flight.
        private void TrackHead(float dt)
        {
            Vector3 p = AimPoint(transform.position);
            if (headSeen && dt > 0f) headVelocity = Vector3.Lerp(headVelocity, Vector3.ClampMagnitude((p - headAt) / dt, ShotRules.MaxLeadSpeed), 1f - Mathf.Exp(-8f * dt));
            headAt = p;
            headSeen = true;
        }

        /// <summary>Launch direction (the whole velocity for a timed lob) for <paramref name="s"/>: at <paramref name="chest"/>, ahead of it, or at the floor under either.</summary>
        internal Vector3 AimDirection(Strike s, Vector3 muzzle, Vector3 chest)
        {
            Vector3 aim = chest;
            if (s.blastRadius > 0f) aim.y = groundY;
            if (s.airTime > 0f && s.forked)
                return ShotRules.LobVelocity(muzzle, shotsFired == 0 ? aim : ShotRules.DodgeSpot(aim, headVelocity, transform.position, dodgeSide, s.blastRadius, s.airTime, arenaHalfExtent), s.boltGravity, s.airTime);
            if (s.airTime > 0f)
                return ShotRules.LobVelocity(muzzle, s.aimAhead ? ClampToArena(ShotRules.Lead(aim, headVelocity, s.airTime), arenaHalfExtent) : aim, s.boltGravity, s.airTime);
            Vector3 dir = BallisticDirection(muzzle, aim, s.boltSpeed, s.boltGravity);
            if (!s.aimAhead || aimLocked) return dir; // a locked aim already holds the lead
            Vector3 still = aim;
            for (int i = 0; i < 3; i++) // the lead changes the flight time a little, so settle it
            {
                aim = ClampToArena(ShotRules.Lead(still, headVelocity, Vector3.Distance(muzzle, aim) / s.boltSpeed), arenaHalfExtent);
                dir = BallisticDirection(muzzle, aim, s.boltSpeed, s.boltGravity);
            }
            return dir;
        }

        /// <summary>Where a locked aim points: the chest, or with a lead where it will be once the bolt gets there, <paramref name="wait"/> s before it leaves.</summary>
        private Vector3 LockPoint(Strike s, Vector3 muzzle, float wait) => s.aimAhead
            ? ClampToArena(LockLead(muzzle, AimPoint(muzzle), headVelocity, s.boltSpeed, wait), arenaHalfExtent) : AimPoint(muzzle);

        internal static Vector3 LockLead(Vector3 muzzle, Vector3 chest, Vector3 velocity, float speed, float wait)
        {
            Vector3 aim = chest;
            for (int i = 0; i < 3; i++) aim = ShotRules.Lead(chest, velocity, wait + Vector3.Distance(muzzle, aim) / speed);
            return aim;
        }

        protected override float ReloadTime => CurrentStrike.reload > 0f ? NextCooldown() * CurrentStrike.reload : 0f;

        protected override Vector3 AimLineEnd
        {
            get
            {
                Vector3 from = SwingTrackPoint.position;
                if (!aimLocked) return LockPoint(CurrentStrike, from, ActiveTime * CurrentStrike.active);
                return lockedAim + (lockedAim - from).normalized * 4f; // past the player: it shows the path to stay out of
            }
        }

        internal override Vector3 ShotDirection
        {
            get { Vector3 from = SwingTrackPoint.position; return AimDirection(CurrentStrike, from, AimPoint(from)).normalized; }
        }

        protected override Color ArrowColor => OpenColor;

        protected override void OnShotTick()
        {
            Strike s = CurrentStrike;
            if (s.lockAim && !aimLocked) { lockedAim = LockPoint(s, bladeTip != null ? bladeTip.position : transform.position, ActiveTime * s.active - timer); aimLocked = true; }
            while (shotsFired < s.Shots - 1 && s.shotGap > 0f && timer >= ShotRules.FireAt(shotsFired, s.Shots, s.shotGap, ActiveTime * s.active)) FireStrike(s);
        }

        protected virtual Vector3 Muzzle => bladeTip != null ? bladeTip.position : weapon != null ? weapon.position : transform.position + Vector3.up;

        /// <summary>Fires <paramref name="s"/> as a bolt at the player's upper chest from the weapon tip; no-op for melee or without a pool.</summary>
        internal void FireStrike(Strike s)
        {
            if (!s.Ranged || FireProjectile == null) return;
            Vector3 muzzle = Muzzle;
            if (s.risen) muzzle = OrbSpot(shotsFired);
            Vector3 dir = AimDirection(s, muzzle, aimLocked ? lockedAim : AimPoint(muzzle));
            float speed = s.airTime > 0f ? dir.magnitude : s.boltSpeed;
            float yaw = ShotRules.Yaw(shotsFired++, s.Shots, s.spread, s.wild);
            if (yaw != 0f) dir = Quaternion.AngleAxis(yaw, Vector3.up) * dir;
            BulletShape shape = s.bone ? BulletShape.Bone : s.charged ? BulletShape.Charged : WeaponKit != null ? WeaponKit.bullet : BulletShape.Orb;
            FireProjectile(gameObject, muzzle, Quaternion.LookRotation(dir), speed, AttackDamage * s.Power, 4f, s.boltRadius, OpenColor, s.boltGravity, shape, s.blastRadius); // BUG-39: gold = "send it back" (Reflect)
            EventBus.Publish(new BoltFired(muzzle, WeaponKit != null && WeaponKit.loosed, shape));
        }

        protected override void OnActiveEnd()
        {
            if (CurrentStrike.Ranged) do FireStrike(CurrentStrike); while (shotsFired < CurrentStrike.Shots);
            if (ComboPending) { comboCut += StrikeCut; chainDeadline = Time.time + StrikeRecover + ChainGrace; return; } // P8-03: next strike of the pattern
            if (CurrentStrike.Ranged) { nextAttackTime = Time.time + NextCooldown() + ReloadTime; StartMove(CurrentStrike); return; }
            if (++chainDone < definition.chainHits) { comboCut += StrikeCut; chainDeadline = Time.time + RecoverTime + ChainGrace; return; }
            chainDone = 0;
            nextAttackTime = Time.time + NextCooldown() + comboCut;
            comboCut = 0f;
        }

        /// <summary>Every movement write (chase, leap, flinch, anything later) lands before this, so the
        /// room's walls and floor are enforced in one place. Before base: the blade edge tracks the final pose.</summary>
        protected override void LateUpdate()
        {
            if (arenaHalfExtent > 0f && state != State.Dead)
            {
                Vector3 p = transform.position;
                Vector3 kept = KeepInRoom(p, arenaHalfExtent, groundY);
                if (TakesSpace) kept = KeepInRoom(kept + SpacingPush(kept), arenaHalfExtent, groundY); // before the cover, which has the last word
                // Drones hover above it; a leap, a pull (forced slide) or a dive passes over or under it.
                if (!hovering && TakesSpace)
                    kept = Vector3.MoveTowards(kept, Cover.PushOut(kept, BodyRadius), CoverPushSpeed * Time.deltaTime);
                if (kept != p) transform.position = kept;
            }
            base.LateUpdate();
        }

        // Body spacing. Bosses and the Juggernaut look wider than their capsule, which is the same on every body.
        private const float WideBodyRadius = 0.6f, SpacingEase = 10f, MaxSpacingSpeed = 3f;
        internal float SpacingRadius => IsBossBody || (definition != null && definition.groundSlamRadius > 0f) ? WideBodyRadius : BodyRadius;
        // The higher one stands its ground: a boss never yields to an add, an attacker keeps its reach.
        private int SpacingRank => IsBossBody ? 2 : state == State.Windup || state == State.Active ? 1 : 0;
        /// <summary>Alive and on its feet: not in a leap, a pull or a dive.</summary>
        internal bool TakesSpace => state != State.Dead && !Submerged && transform.position.y < groundY + 0.5f && !(displaceForced && displaceLeft > 0f);

        private Vector3 SpacingPush(Vector3 p)
        {
            Vector3 push = Vector3.zero;
            float r = SpacingRadius;
            bool passedSelf = false;
            for (int i = 0; i < Health.Active.Count; i++)
            {
                Health h = Health.Active[i];
                if (h == health) { passedSelf = true; continue; }
                if (!h.TryGetComponent(out Enemy other) || other.hovering != hovering || !other.TakesSpace) continue;
                push += PushApart(p, other.transform.position, r, other.SpacingRadius, SpacingRank - other.SpacingRank, passedSelf);
            }
            float dt = Time.deltaTime;
            return Vector3.ClampMagnitude(push * Mathf.Min(1f, SpacingEase * dt), MaxSpacingSpeed * dt);
        }

        /// <summary>Pure: this body's flat share of the way out of <paramref name="other"/>: nothing when it outranks it, all when
        /// outranked, else the wider one moves less. <paramref name="first"/> gives two bodies on one spot opposite ways.</summary>
        internal static Vector3 PushApart(Vector3 p, Vector3 other, float r, float otherR, int rank, bool first)
        {
            float x = p.x - other.x, z = p.z - other.z, d = Mathf.Sqrt(x * x + z * z), overlap = r + otherR - d;
            if (overlap <= 0f || rank > 0) return Vector3.zero;
            if (d < 1e-4f) { x = first ? 1f : -1f; z = 0f; d = 1f; }
            float share = rank < 0 ? 1f : otherR * otherR / (r * r + otherR * otherR);
            return new Vector3(x / d, 0f, z / d) * (overlap * share);
        }

        /// <summary>Pure: x/z clamped by <see cref="ClampToArena"/>, y never below the floor. Height above
        /// the floor is untouched, so a leap keeps its arc.</summary>
        internal static Vector3 KeepInRoom(Vector3 p, float halfExtent, float groundY)
        {
            p = ClampToArena(p, halfExtent);
            p.y = Mathf.Max(p.y, groundY);
            return p;
        }

        /// <summary>P3-04: slide the body by <paramref name="delta"/> (flattened) over <paramref name="seconds"/>
        /// (0 = instant), on the spawn-height latch and clamped to the arena (halfExtent - 0.5 m).
        /// A stagger or death cancels a timed slide. Arena is assumed centred on the world origin (A5.3).</summary>
        public void Displace(Vector3 delta, float seconds, bool forced = false)
        {
            delta.y = 0f;
            Vector3 start = transform.position;
            Vector3 end = ClampToArena(start + delta, arenaHalfExtent);
            end.y = groundY;
            if (seconds <= 0f) { transform.position = end; displaceLeft = 0f; return; }
            displaceVel = (end - start) / seconds;
            displaceVel.y = 0f;
            displaceLeft = seconds;
            displaceForced = forced;
            displaceEnd = end;
        }

        /// <summary>Pure: clamp x/z into +-(halfExtent - 0.5). halfExtent &lt;= 0 means unbounded.</summary>
        public static Vector3 ClampToArena(Vector3 p, float halfExtent)
        {
            if (halfExtent <= 0f) return p;
            float lim = Mathf.Max(0f, halfExtent - ArenaWallMargin);
            p.x = Mathf.Clamp(p.x, -lim, lim);
            p.z = Mathf.Clamp(p.z, -lim, lim);
            return p;
        }

        private bool ConsumeResisted()
        {
            bool r = resistedThisHit;
            resistedThisHit = false;
            return r;
        }

        /// <summary>Hook for the Blink archetype (P3-04): call right after teleporting.</summary>
        protected void MarkBlinked() => lastBlinkTime = Time.time;

        /// <summary>P3-02: Health.DamageFilter. Applies the definition's weakness rule to one hit.</summary>
        protected virtual float FilterDamage(DamageInfo info)
        {
            if (posture != null && posture.ApplyingBonus) return SpareBehindShield(info.Amount); // posture-break bonus: not a new hit
            if (info.Type == DamageType.Status) return SpareBehindShield(info.Amount); // P4-05 procs ignore facing (no resist/exploit events)
            if (info.Type == DamageType.Collision) return info.Amount; // A15.9 lasso collisions are a flat 30: no resist, no exploit

            Transform t = transform;
            GameObject src = info.Source;
            PlayerCombatModifiers mods = null;
            bool isPlayer = src != null && src.TryGetComponent(out mods);
            bool sight = isPlayer && mods.WeakpointSightActive;
            bool isAlly = src != null && src.TryGetComponent<AllyCombatant>(out _);
            int side = WeaknessRules.Side(t.position, t.forward, info.Point);
            float now = Time.time;
            bool staggered = state == State.Stagger && !IsFlinching;
            // Melee: hit point, not the source (player rig root can be metres from the body under roomscale); others: source position.
            Vector3 srcPos = info.Type == DamageType.Melee || src == null ? info.Point : src.transform.position;
            var ctx = new WeaknessContext(t.position, t.forward, srcPos,
                info.Point, info.Speed, info.Type, isPlayer, isAlly, sight,
                staggered: staggered,
                attacking: AttackOpen,
                recovering: state == State.Recover,
                recentlyBlinked: now - lastBlinkTime < WeaknessRules.BlinkWindow,
                side, lastHitSide, now - lastHitTime,
                parryAvailable: WeaponId.ParryAvailable(RunState.LoadoutId));
            lastHitSide = side;
            lastHitTime = now;

            var kind = definition.weakness;
            var result = shieldGuard && staggered ? WeaknessResult.Exploited // the shield is knocked aside
                : WeaknessRules.Evaluate(kind, ctx, definition.heavySwingSpeed);
            bool onShield = shieldGuard && !staggered && result != WeaknessResult.Neutral;
            resistedThisHit = result == WeaknessResult.Resisted;
            if (posture != null)
                posture.NextHitGainScale = kind == WeaknessKind.PostureOnly ? WeaknessRules.PostureOnlyPostureMultiplier
                    : onShield ? 1f / WeaknessRules.ShieldResist // the full blow wears the shield arm down: light swings open it too
                    : resistedThisHit ? 0f : 1f;

            // A shot batted back (the only Projectile hit a player causes) is never cut for missing the weakness. It still builds no posture then.
            if (resistedThisHit && isPlayer && info.Type == DamageType.Projectile && kind != WeaknessKind.PostureOnly)
            {
                resistedThisHit = false;
                return info.Amount;
            }

            if (onShield) shieldHitUntil = TimeScaleArbiter.PlayerTime + ShieldSwingSeconds;
            if (result == WeaknessResult.Resisted)
            {
                EventBus.Publish(new HitResisted(info.Point, gameObject, (int)kind));
                ResistHint.TryShow(kind, result, info.Point);
                if (kind == WeaknessKind.HeavyBreak && ArchetypeMark != null
                    && !(shieldEdge != null && GameSettings.Active.ReduceFlashes)) // the shield's edge stays steady
                {
                    // slab flicker: "too slow". A shield keeps its armour material, so its white edge flickers instead.
                    RendererTint.Apply(shieldEdge != null ? shieldEdge : ArchetypeMark, GuardMarkColor);
                    slabFlickerUntil = Time.unscaledTime + SlabFlickerSeconds;
                }
                float resist = kind == WeaknessKind.PostureOnly ? WeaknessRules.PostureOnlyHpMultiplier : definition.resistMultiplier;
                return SpareBehindShield(info.Amount * resist);
            }
            if (result == WeaknessResult.Neutral) return SpareBehindShield(info.Amount);

            EventBus.Publish(new WeaknessExploited(info.Point, gameObject, (int)kind));
            FlareWeakPoint();
            if (!staggered && (kind == WeaknessKind.HeavyBreak || kind == WeaknessKind.ParryGate)) ForceStagger(); // not while staggered: prevents stunlock
            if (onShield) return SpareBehindShield(info.Amount * definition.resistMultiplier); // the hard swing only opens it: the next one cuts
            return kind == WeaknessKind.Reflect ? health.Max * definition.exploitMultiplier
                : SpareBehindShield(info.Amount * definition.exploitMultiplier);
        }

        /// <summary>N0-2: a swing that hit the shield never kills in that same swing, also not through the posture-break bonus or a proc.</summary>
        private float SpareBehindShield(float amount) => TimeScaleArbiter.PlayerTime < shieldHitUntil
            ? Mathf.Min(amount, (health.Current - 1f) / Mathf.Max(1f, health.IncomingDamageMultiplier)) : amount;

        private const float ShieldSwingSeconds = 0.3f; // the longest hit cooldown of a weapon: until then the same swing may touch twice
        private float shieldHitUntil = float.NegativeInfinity;

        protected override void Log(string msg)
        {
            if (debugLogs) Debug.Log($"[Enemy] {msg}", this);
        }

        /// <summary>A3.1: assigns this enemy's definition. The roguelike spawner instantiates
        /// prefabs baked inactive (Unity skips Awake on an inactive instantiate), calls this, then
        /// activates — so Awake's one-time Health/PostureMeter configuration reads the scaled
        /// runtime copy instead of the shared asset, with no reflection into a private field.</summary>
        public void Configure(EnemyDefinition def) => definition = def;

        /// <summary>P3-04: as <see cref="Configure(EnemyDefinition)"/>, plus the arena half-extent that
        /// bounds <see cref="Displace"/> (Enemies cannot see World).</summary>
        public void Configure(EnemyDefinition def, float halfExtent) { definition = def; arenaHalfExtent = halfExtent; }

        /// <summary>P8-02 (D-17): compose the spawn's weapons onto the body's sockets, before activation (like
        /// <see cref="Configure(EnemyDefinition)"/>). The main hand's tip becomes <c>bladeTip</c>; an off-hand
        /// renderer named "Shield" becomes the HeavyBreak guard mark; a <c>forearm</c> off-hand straps to Socket_Shield
        /// (P8-02c). <c>weapon</c> stays the arm bone the chop
        /// swings. Null main = keep the prefab's own kit (bosses). P8-05: a shield grants HeavyBreak (on the per-spawn
        /// definition) and wears the body's own armour material; its white edge is the prefab's "ShieldEdge" frame (N0-1).</summary>
        public void Equip(EnemyWeaponDefinition main, EnemyWeaponDefinition off = null)
        {
            if (main == null) return;
            Transform root = main.Attach(FindChild(EnemyWeaponDefinition.MainSocket) ?? weapon);
            bladeTip = root.Find(EnemyWeaponDefinition.TipName);
            bladeBase = root.Find(EnemyWeaponDefinition.EdgeBaseName);
            Renderer shield = null;
            if (off != null)
            {
                Transform offRoot = off.Attach((off.forearm ? FindChild(EnemyWeaponDefinition.ShieldSocket) : null)
                                               ?? FindChild(EnemyWeaponDefinition.OffSocket) ?? transform);
                foreach (var r in offRoot.GetComponentsInChildren<Renderer>(true))
                    if (r.name == "Shield") shield = r;
                    else if (r.name == ShieldEdgeName) shieldEdge = r;
                if (TryGetComponent<TwinArms>(out _))
                {
                    offTip = offRoot.Find(EnemyWeaponDefinition.TipName);
                    offBase = offRoot.Find(EnemyWeaponDefinition.EdgeBaseName);
                    foreach (var t in new[] { offTip, offBase }) t.localPosition = Vector3.Scale(t.localPosition, new Vector3(-1f, 1f, 1f)); // the left socket mirrors the right
                }
            }
            SetWeaponKit(main, off, shield, definition != null ? definition.PatternsFor(main) : main.patterns);
            if (definition != null && definition.groundSlamRadius > 0f) Strikes.Patterns.Add(GroundSlamPattern(definition.groundSlamRadius)); // P8-06: per-enemy list
            BuildOrbs();
            if (shield == null) { shieldEdge = null; return; }
            if (bodyRenderer != null) shield.sharedMaterial = bodyRenderer.sharedMaterial; // shared: no new material/SetPass
            if (shieldEdge != null)
            {
                shieldEdge.sharedMaterial = VrUiMaterials.SharedUnlit;
                RendererTint.Apply(shieldEdge, ShieldEdgeColor);
            }
            shieldGuard = true;
            GrantShieldGuard();
            if (health != null && definition != null) health.DamageFilter = FilterDamage; // equipped after Awake
        }

        /// <summary>P13-13: attaches a second main-hand weapon hidden, for a later <see cref="DrawWeapon"/>. First sibling, so the
        /// blade's parry-timing tint (cached at Awake) finds this one.</summary>
        protected Transform StowWeapon(EnemyWeaponDefinition kit)
        {
            Transform root = kit.Attach(FindChild(EnemyWeaponDefinition.MainSocket) ?? weapon);
            root.SetAsFirstSibling();
            root.gameObject.SetActive(false);
            return root;
        }

        /// <summary>P13-13: hides the held weapon and fights with a stowed one. Instantiates nothing: safe inside the hit that ends a phase.</summary>
        protected void DrawWeapon(EnemyWeaponDefinition kit, Transform root)
        {
            if (WeaponKit != null) bladeTip.parent.gameObject.SetActive(false);
            root.gameObject.SetActive(true);
            bladeTip = root.Find(EnemyWeaponDefinition.TipName);
            bladeBase = root.Find(EnemyWeaponDefinition.EdgeBaseName);
            SetWeaponKit(kit, null, null, definition != null ? definition.PatternsFor(kit) : kit.patterns);
        }

        /// <summary>N0-1: the white frame round the shield (EW_Shield prefab).</summary>
        public const string ShieldEdgeName = "ShieldEdge";
        internal static readonly Color ShieldEdgeColor = new Color(1.5f, 1.5f, 1.5f, 1f);
        private Renderer shieldEdge;
        private bool shieldGuard;

        /// <summary>P8-05: HeavyBreak follows the shield. <c>definition</c> is the spawner's per-spawn copy (A3.1
        /// Configure), so this never touches the shared asset.</summary>
        private void GrantShieldGuard()
        {
            if (!shieldGuard || definition == null) return;
            definition.weakness = WeaknessKind.HeavyBreak;
            definition.resistMultiplier = WeaknessRules.ShieldResist;
            definition.exploitMultiplier = WeaknessRules.ShieldExploit;
        }

        private Transform FindChild(string childName)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == childName) return t;
            return null;
        }

        /// <summary>Revive and reposition for a fresh duel.</summary>
        public virtual void Respawn(Vector3 position)
        {
            if (definition != null) health.Configure(definition.maxHealth);
            transform.SetPositionAndRotation(position, Quaternion.identity);
            groundY = position.y;
            SetBodySolid(true);
            currentEuler = restEuler;
            ResetWeaponRest();
            PoseBody(0f, 0f, 0f);
            Tint(IdleColor);
            deflectedThisSwing = false;
            nextAttackTime = 0f;
            waitingSince = -1f;
            Enter(State.Idle);
        }

        private void OnDrawGizmos()
        {
            if (!Application.isPlaying) return;
            if (weapon == null || bladeTip == null) return;
            bool lateWindup = state == State.Windup && definition != null
                && timer >= definition.telegraphTime * 0.75f;
            if (state != State.Active && !lateWindup) return;
            Gizmos.color = deflectedThisSwing ? Color.green : Color.yellow;
            Gizmos.DrawWireSphere(ParryCapsuleStart, ParryRadius);
            Gizmos.DrawWireSphere(bladeTip.position, ParryRadius);
            Gizmos.DrawLine(ParryCapsuleStart, bladeTip.position);
        }
    }
}
