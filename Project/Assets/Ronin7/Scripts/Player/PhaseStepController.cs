using System.Collections;
using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ronin7.Player
{
    /// <summary>
    /// Ch10 ("The Ledger of Rust") permanent ability: Sever/Ninja-2's freed blade-shadow, inherited by
    /// Echo on the kill, lets Echo blink Cipher a short distance through solid matter and enemy bodies.
    /// Self-disables in <see cref="Awake"/> unless <c>AbilityAccess.Has(AbilityId.PhaseStep)</c> (run-scoped boon grant) —
    /// mirrors <see cref="WeakpointSight"/>/<see cref="OverdriveController"/> — so it is harmless to place
    /// on the rig in every scene, locked or not.
    ///
    /// INPUT: <see cref="activateAction"/> is wired at build time to a dedicated "Phase Step" action on
    /// the right controller's secondary button with a Tap interaction. That same physical button also
    /// hosts "Recenter" (now a Hold(0.35s) — see <c>Ronin7Input.inputactions</c>/
    /// <c>XRRigBuilder.RewireOpenScene</c>) and the contextual "Hack" action (an unconditional press,
    /// only ever consumed while standing at a <c>HackTerminal</c>) — a quick tap blinks, a held press
    /// recenters, matching the project's existing tap/hold-on-one-button convention (Dash+Overdrive on
    /// right A, Crouch+WeakpointSight on left X). Read via <c>WasPerformedThisFrame</c> so the Tap
    /// interaction is respected. A rare near-terminal tap-blink co-fire against Hack is accepted greybox
    /// (Hack requires a 1.5s hold to complete, so a Tap-length press is harmless to it).
    /// LEFT-HANDED (B6-5): B then opens the skill panel, so the tap moves to the left Y button
    /// (<see cref="MirrorSummonController.BindToHand"/>), under Mirror's hold as on B.
    ///
    /// DIRECTION: horizontal-only, taken from the head's forward look direction (yaw only, pitch
    /// stripped) — mirrors <c>ContinuousLocomotion</c>'s own forward-vector idiom exactly. A simpler
    /// design than mirroring Dash's stick-blended direction: Phase-step needs only ONE
    /// InputActionReference to rewire (the activate action itself), and "blink forward through whatever's
    /// in front of you" matches the source script's staging ("takes a step toward a filed rack and
    /// PHASES") more directly than a joystick-aimed blink would.
    ///
    /// TELEPORT (VR-comfort, non-negotiable): the ONLY safe way to relocate the rig without inducing
    /// sickness is to hide the cut behind a full screen fade — no camera shake, no lerp/slide of the
    /// camera between origin and destination. Mirrors the exact idiom <c>MemoryDiveController</c> uses
    /// for its dive teleports: <c>ScreenFader.FadeOut</c> -> disable the CharacterController -> set the
    /// rig's position -> re-enable the CharacterController -> <c>ScreenFader.FadeIn</c>. The blink is
    /// horizontal, so before teleporting a downward ground probe at the destination snaps the rig onto
    /// the floor there and REFUSES the blink outright if there is no landable ground beneath it — a
    /// horizontal blink past a tier edge must never strand the rig over the shaft and drop it (a fall is
    /// a sickness trigger). A missing camera (no way to hide the cut) likewise refuses the blink.
    ///
    /// COOLDOWN: a trivial float timer, not extracted to a pure class — there is no branching/edge-case
    /// logic here worth unit-testing apart from the MonoBehaviour (unlike the destination math in
    /// <see cref="PhaseStepSolver"/>, which is genuinely worth isolating).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PhaseStepController : MonoBehaviour
    {
        [SerializeField] private InputActionReference activateAction;
        [Tooltip("P4-04: left-stick Move; past the deadzone it aims the blink, otherwise head-forward.")]
        [SerializeField] private InputActionReference moveAction;
        [SerializeField] private float stickDeadzone = 0.3f;
        [Tooltip("Head/camera transform whose horizontal forward is the blink direction. Falls back to this transform's forward if unset.")]
        [SerializeField] private Transform headTransform;
        [SerializeField] private float maxDistance = 4f;
        [SerializeField] private float cooldownSeconds = 2.5f;
        [SerializeField] private float fadeDuration = 0.12f;
        [Tooltip("Ground probe: how far above the destination the downward floor-check starts.")]
        [SerializeField] private float groundProbeUp = 1.5f;
        [Tooltip("Ground probe: max drop below the destination that still counts as landable ground. " +
                 "No ground within this range => the blink is refused (never drop the rig into a pit).")]
        [SerializeField] private float groundProbeDown = 6f;

        private CharacterController controller;
        // P4-02 PhaseCharges: charges held (-1 = fill to max on first Update) and the one-at-a-time
        // recharge timer. With no boons this is exactly the old single cooldown.
        private int charges = -1;
        private float rechargeRemaining;
        private PlayerCombatModifiers mods;
        private bool blinking;
        private bool? boundLeft;
        // P4-04 i-frames: the player's Health, its multiplier before the blink, and the window start (-1 = none).
        private Health health;
        private float savedIncoming = 1f;
        private float invulnStart = -1f;
        private static readonly RaycastHit[] _probeHits = new RaycastHit[16];

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            AbilityAccess.EnableWhenGranted(this, AbilityId.PhaseStep);
        }

        private void OnEnable() => activateAction?.action?.Enable();

        private void OnDisable()
        {
            activateAction?.action?.Disable();
            EndInvulnerability();
        }

        private void EndInvulnerability()
        {
            if (invulnStart < 0f) return;
            invulnStart = -1f;
            if (health != null) health.IncomingDamageMultiplier = savedIncoming;
        }

        private void Update()
        {
            var action = activateAction != null ? activateAction.action : null;
            MirrorSummonController.BindToHand(action, ref boundLeft);
            // Read at use time (onLoaded pushes boons after Awake).
            float cooldown = cooldownSeconds * PlayerCombatModifiers.CooldownScale(Boon(BoonEffectKind.AbilityHaste)
                - RunState.RelicValue(RelicId.QuicksilverVial)); // P12-02: no relic changes the dash
            int max = MaxCharges(Boon(BoonEffectKind.PhaseCharges));
            if (charges < 0) charges = max;
            TickCharges(ref charges, ref rechargeRemaining, Time.unscaledDeltaTime, max, cooldown);
            if (invulnStart >= 0f && !PhaseStepSolver.IsInvulnerable(Time.unscaledTime, invulnStart)) EndInvulnerability();
            if (blinking || charges <= 0) return;

            if (action == null || !action.WasPerformedThisFrame()) return;

            StartCoroutine(BlinkRoutine(cooldown, max));
        }

        private float Boon(BoonEffectKind kind)
        {
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            return mods != null ? mods.Boon(kind) : 0f;
        }

        /// <summary>P4-02: 1 base charge + the PhaseCharges bonus, capped at 3.</summary>
        internal static int MaxCharges(float chargeBonus) => 1 + Mathf.Clamp(Mathf.FloorToInt(chargeBonus + 1e-4f), 0, 2);

        /// <summary>Refills one charge per <paramref name="cooldown"/> until <paramref name="max"/>.</summary>
        internal static void TickCharges(ref int charges, ref float recharge, float dt, int max, float cooldown)
        {
            if (charges >= max) { charges = max; recharge = 0f; return; }
            recharge -= dt;
            if (recharge > 0f) return;
            charges++;
            recharge = charges < max ? cooldown : 0f;
        }

        /// <summary>Spends a charge, starting the recharge timer if it isn't already running.</summary>
        internal static bool TryConsumeCharge(ref int charges, ref float recharge, float cooldown)
        {
            if (charges <= 0) return false;
            charges--;
            if (recharge <= 0f) recharge = cooldown;
            return true;
        }

        /// <summary>A refused blink gives its charge back (the old full cooldown refund).</summary>
        internal static void RefundCharge(ref int charges, ref float recharge, int max)
        {
            charges = Mathf.Min(charges + 1, max);
            if (charges >= max) recharge = 0f;
        }

        private IEnumerator BlinkRoutine(float cooldown, int max)
        {
            blinking = true;
            TryConsumeCharge(ref charges, ref rechargeRemaining, cooldown);

            Transform head = headTransform != null ? headTransform : transform;
            Vector2 stick = moveAction != null && moveAction.action != null ? moveAction.action.ReadValue<Vector2>() : Vector2.zero;
            Vector3 forward = PhaseStepSolver.BlinkDirection(stick, head.forward, head.right, stickDeadzone);
            Vector3 destination = PhaseStepSolver.ComputeDestination(transform.position, forward, maxDistance);
            destination = Cover.PushOut(destination, controller.radius + 0.1f); // beside a low piece, never on top of it

            // Ground validation (VR comfort): the blink is horizontal, so a destination past a tier edge
            // would strand the rig over the shaft and drop it — a fall is a sickness trigger. Probe
            // straight down at the destination; snap to the floor if found, REFUSE the blink (refund the
            // charge so the player can re-aim) if there is no landable ground beneath it.
            // The project defines no gameplay layers (Tags & Layers holds only Unity defaults, so every
            // Layers.*Mask falls back to ~0) — the probe discriminates by component instead: skip hits
            // that are not landable ground (enemies, loose physics props — see IsLandableGround) and
            // land on the nearest remaining hit.
            Vector3 probeStart = destination + Vector3.up * groundProbeUp;
            int hitCount = Physics.RaycastNonAlloc(probeStart, Vector3.down, _probeHits,
                groundProbeUp + groundProbeDown, ~0, QueryTriggerInteraction.Ignore);
            int ground = -1;
            for (int i = 0; i < hitCount; i++)
            {
                if (!IsLandableGround(_probeHits[i].collider)) continue;
                if (ground < 0 || _probeHits[i].distance < _probeHits[ground].distance) ground = i;
            }

            if (ground >= 0)
            {
                destination.y = _probeHits[ground].point.y;
            }
            else
            {
                RefundCharge(ref charges, ref rechargeRemaining, max);
                blinking = false;
                yield break;
            }

            // No camera => no way to hide the cut behind a fade; refuse rather than show a raw jump.
            var fader = ScreenFader.Ensure();
            if (fader == null)
            {
                RefundCharge(ref charges, ref rechargeRemaining, max);
                blinking = false;
                yield break;
            }

            // P4-04: 0.2 s of i-frames from the start of the fade.
            if (health == null) health = GetComponent<Health>();
            if (health != null && invulnStart < 0f)
            {
                savedIncoming = health.IncomingDamageMultiplier;
                health.IncomingDamageMultiplier = 0f;
            }
            invulnStart = Time.unscaledTime;

            EventBus.Publish(new PhaseStepStarted(transform.position));
            yield return fader.FadeOut(fadeDuration);

            // CharacterController overrides direct transform writes while enabled (same idiom as
            // MemoryDiveController.TeleportRig / ZoneBounds' fall-reset teleport) — toggle it around
            // the position set.
            controller.enabled = false;
            transform.position = destination;
            controller.enabled = true;

            EventBus.Publish(new AbilityActivated(AbilityId.PhaseStep));

            yield return fader.FadeIn(fadeDuration);
            blinking = false;
        }

        /// <summary>
        /// Is this probe hit a floor the rig may land on? Living entities (anything with a
        /// <see cref="Health"/> in its hierarchy — the ability's fantasy is phasing THROUGH enemies,
        /// not perching on their heads) and loose non-kinematic physics props (they topple underfoot)
        /// are not ground. Kinematic movers (platforms/elevators) remain landable.
        /// </summary>
        internal static bool IsLandableGround(Collider collider)
        {
            if (collider == null) return false;
            var body = collider.attachedRigidbody;
            if (body != null && !body.isKinematic) return false;
            return collider.GetComponentInParent<Health>() == null;
        }
    }
}
