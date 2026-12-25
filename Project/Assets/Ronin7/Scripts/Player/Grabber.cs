using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Ronin7.Player
{
    /// <summary>
    /// One per hand. On grip press, grabs the nearest <see cref="Grabbable"/> within reach;
    /// on release, throws it using the hand's tracked velocity. Input is read directly via
    /// the Input System (same reliable path as locomotion / pose).
    /// </summary>
    [RequireComponent(typeof(HandVelocityTracker))]
    public class Grabber : MonoBehaviour
    {
        [SerializeField] private InputActionReference gripAction; // Button (Select)
        [SerializeField] private float grabRadius = 0.12f;
        [SerializeField] private bool leftHand = true;
        [SerializeField] private HandVelocityTracker velocity;

        private Grabbable held;
        private BladeDamager heldBlade;
        private bool wasPressed;
        private int trackedFrames;
        private float carryUntil = -1f; // >= 0: the held gear came in from the last room
        private const float CarryGraceSeconds = 0.5f;

        /// <summary>Consecutive tracked frames needed before a held blade may deal damage again.</summary>
        internal const int ArmAfterTrackedFrames = 3;

        /// <summary>True while this hand holds a <see cref="Grabbable"/> (e.g. the katana) — used by
        /// <see cref="WallClimbLocomotion"/> so a full hand can never also grip a climbing hold.</summary>
        public bool IsHolding => held != null;

        /// <summary>P10-02b2: what this hand holds (null = empty); the skill pop-up compares it to the shield.</summary>
        public Grabbable Held => held;
        public bool IsLeftHand => leftHand;

        /// <summary>P4-04 S5: grip currently squeezed (recall on an empty hand).</summary>
        public bool GripHeld => wasPressed;

        private static readonly Collider[] _grabHits = new Collider[8];

        private XRNode Node => leftHand ? XRNode.LeftHand : XRNode.RightHand;

        private void Awake()
        {
            if (velocity == null) velocity = GetComponent<HandVelocityTracker>();
        }

        private void OnEnable() => gripAction?.action?.Enable();
        private void OnDisable() => gripAction?.action?.Disable();

        private void Update()
        {
            bool pressed = gripAction != null && gripAction.action != null && gripAction.action.IsPressed();
            if (carryUntil >= 0f) pressed = CarriedGrip();

            if (pressed && !wasPressed && held == null) TryGrab();
            else if (!pressed && wasPressed && held != null) ReleaseHeld();

            wasPressed = pressed;
            GuardHeldBlade();
        }

        /// <summary>Puts gear from the last room into this hand (<see cref="HeldGearCarry"/>). It stays while the grip is squeezed;
        /// let go during the load and it goes back to the hip.</summary>
        internal void CarryIn(Grabbable g)
        {
            GrabDirect(g);
            if (held != g) return;
            wasPressed = true;
            carryUntil = Time.unscaledTime + CarryGraceSeconds;
        }

        // The action was switched off and on again with the old rig, so it misses a grip that was squeezed all along: ask the
        // controls themselves. The short grace covers a controller that reports late after a load.
        private bool CarriedGrip()
        {
            bool squeezed = false;
            if (gripAction != null && gripAction.action != null)
                foreach (var control in gripAction.action.controls) squeezed |= control.IsPressed();
            if (squeezed) carryUntil = 0f;
            return squeezed || Time.unscaledTime < carryUntil;
        }

        /// <summary>
        /// P0-03: a tracking dropout makes the hand pose jump when tracking returns, which the blade
        /// would read as a max-speed swing (phantom hits). While the hand is untracked — and while the
        /// game is paused — the held blade cannot deal damage; it re-arms after a few tracked frames,
        /// and BladeDamager.OnEnable starts it on a fresh swing.
        /// </summary>
        private void GuardHeldBlade()
        {
            var device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(Node);
            // No XR device at all (editor without a headset, tests) counts as tracked, so desktop
            // play is unaffected.
            bool tracked = !device.isValid || !device.TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool t) || t;
            trackedFrames = tracked ? trackedFrames + 1 : 0;
            if (heldBlade == null) return;
            bool armed = BladeArmed(trackedFrames) && Time.timeScale > 0f;
            if (heldBlade.enabled != armed) heldBlade.enabled = armed;
        }

        /// <summary>Pure. P0-03 test seam.</summary>
        internal static bool BladeArmed(int trackedFrames) => trackedFrames >= ArmAfterTrackedFrames;

        private void TryGrab()
        {
            int n = Physics.OverlapSphereNonAlloc(transform.position, grabRadius, _grabHits, Layers.GrabbableMask);
            Grabbable best = null;
            float bestSqr = float.MaxValue;

            for (int i = 0; i < n; i++)
            {
                var g = _grabHits[i].GetComponentInParent<Grabbable>();
                if (g == null || g.IsHeld) continue;
                float sqr = (g.transform.position - transform.position).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = g; }
            }

            if (best == null) return;
            GrabDirect(best);
        }

        /// <summary>Grabs <paramref name="g"/> regardless of reach (P4-04 S5 recall lands the blade in the hand).</summary>
        public void GrabDirect(Grabbable g)
        {
            if (g == null || g.IsHeld || held != null) return;
            g.Grab(transform);
            held = g;
            heldBlade = g.GetComponentInChildren<BladeDamager>(true);
            Haptics.Pulse(Node, 0.4f, 0.06f);
        }

        private void ReleaseHeld()
        {
            Vector3 lin = velocity != null ? velocity.LinearVelocity : Vector3.zero;
            Vector3 ang = velocity != null ? velocity.AngularVelocity : Vector3.zero;
            // Before Release: it fires Released, which lets HeldOnlyBlade switch a stowed polearm/shield damager back off.
            if (heldBlade != null) heldBlade.enabled = true; // a thrown/dropped blade is not tracked by this hand
            held.Release(lin, ang);
            heldBlade = null;
            held = null;
            carryUntil = -1f;
        }
    }
}
