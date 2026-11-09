using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;
using UnityEngine.XR;

namespace Ronin7.Player
{
    /// <summary>P4-04 S7 Chain Hook (pure): aim the left hand at an enemy within <see cref="AimRange"/> m, then
    /// yank the hand toward the body at least <see cref="MinYankSpeed"/> m/s to pull the ENEMY up to
    /// <see cref="PullDistance"/> m toward the player over <see cref="PullSeconds"/> s, never closer than
    /// <see cref="Standoff"/> m. The player is never moved.</summary>
    public static class ChainLogic
    {
        public const float AimRange = 8f, AimRadius = 0.2f, MinYankSpeed = 2.5f;
        public const float AimHoldSeconds = 0.3f; // aim must rest on one enemy this long (first guess, tune on headset)
        public const float PullDistance = 3f, PullSeconds = 0.25f, Standoff = 1f;

        /// <summary>Speed of the hand toward the body (horizontal) is at least <see cref="MinYankSpeed"/>.
        /// <paramref name="bodyForward"/> stands in when the hand is right at the body.</summary>
        public static bool IsYank(Vector3 handVelocity, Vector3 hand, Vector3 body, Vector3 bodyForward)
        {
            Vector3 toBody = body - hand;
            toBody.y = 0f;
            if (toBody.sqrMagnitude < 0.01f) { toBody = -bodyForward; toBody.y = 0f; }
            if (toBody.sqrMagnitude < 1e-6f) return false;
            return Vector3.Dot(handVelocity, toBody.normalized) >= MinYankSpeed;
        }

        /// <summary>Horizontal pull for the enemy at <paramref name="enemy"/> toward <paramref name="player"/>.</summary>
        public static Vector3 PullDelta(Vector3 player, Vector3 enemy)
        {
            Vector3 d = player - enemy;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist < 1e-4f) return Vector3.zero;
            return d / dist * Mathf.Min(PullDistance, Mathf.Max(0f, dist - Standoff));
        }
    }

    /// <summary>
    /// P4-04 S7 Chain Hook (Off-hand Art <see cref="ArtId.ChainHook"/>). While armed with an empty off hand, a sphere cast (r 0.2, 8 m)
    /// along the hand held on one enemy for 0.3 s latches it and shows a 2-point <see cref="LineRenderer"/> (builder
    /// wires it with the shared additive VFX material; no line is drawn when it is unset). A yank pulls the enemy via <see cref="Enemy.Displace"/>, then staggers it when the slide ends
    /// (a stagger cancels a timed slide). No trigger (P10-03b).
    /// </summary>
    public class ChainHookController : MonoBehaviour
    {
        [SerializeField] private LineRenderer chainLine;
        [Tooltip("Not in the roadmap table: stops a stagger-lock by spamming the chain. Tune on device.")]
        [SerializeField] private float cooldownSeconds = 5f;

        private static readonly RaycastHit[] hits = new RaycastHit[8];
        private PlayerCombatModifiers mods;
        private HandVelocityTracker leftVelocity;
        private Enemy latched, pulling;
        private float staggerAt = -1f, readyAt = float.NegativeInfinity;

        private bool wasArmed, fired, handBusy, onCooldown;
        private float peakYank, aimSince;
        private Enemy aimTarget;

        private void OnEnable()
        {
            ArtSlots.Register(ArtId.ChainHook, () => { }); // P10-03: no trigger activation; registration keeps ArtSlots/panel code happy
            ArtSlots.RegisterCooldown(ArtId.ChainHook, () => Mathf.Max(0f, readyAt - Time.unscaledTime));
        }

        private void OnDisable()
        {
            ArtSlots.Unregister(ArtId.ChainHook);
            Drop();
            pulling = null;
            wasArmed = false;
        }

        private Enemy FindTarget(Transform hand)
        {
            int n = Physics.SphereCastNonAlloc(hand.position, ChainLogic.AimRadius, hand.forward, hits, ChainLogic.AimRange,
                ~0, QueryTriggerInteraction.Ignore);
            Enemy best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                var e = hits[i].collider.GetComponentInParent<Enemy>();
                if (e == null || hits[i].distance >= bestDist) continue;
                var h = e.GetComponent<Health>();
                if (h == null || !h.IsAlive) continue;
                best = e;
                bestDist = hits[i].distance;
            }
            return best;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (pulling != null && staggerAt >= 0f && now >= staggerAt)
            {
                if (pulling.TryGetComponent(out Health ph) && ph.IsAlive) pulling.ForceStagger();
                pulling = null;
                staggerAt = -1f;
            }
            if (ArtSlots.Armed != ArtId.ChainHook || ArtSlots.Blocked)
            {
                if (wasArmed && !fired)
                    Debug.Log($"[Arts] {ArtId.ChainHook} failed: " + (handBusy ? "off hand not empty"
                        : onCooldown ? $"on cooldown {Mathf.Max(0f, readyAt - now):0.0}s"
                        : latched == null ? $"no target held in aim ({ChainLogic.AimHoldSeconds}s on one enemy needed)"
                        : $"yank too weak (peak {peakYank:0.0} of {ChainLogic.MinYankSpeed} m/s toward body)"));
                wasArmed = false;
                Drop();
                return;
            }
            if (!wasArmed) { wasArmed = true; fired = false; handBusy = onCooldown = false; peakYank = 0f; aimTarget = null; }
            if (fired) return;
            var rig = VRRig.Instance;
            if (rig == null) return;
            Transform hand = HandednessRig.OffHand(rig, GameSettings.Active.LeftHanded);
            if (hand == null) return;
            var grabber = hand.GetComponent<Grabber>();
            if (grabber != null && grabber.Held != null) { handBusy = true; Drop(); return; }
            if (now < readyAt) { onCooldown = true; return; }
            if (latched == null)
            {
                Enemy e = FindTarget(hand);
                if (e != aimTarget) { aimTarget = e; aimSince = now; }
                if (e == null || now - aimSince < ChainLogic.AimHoldSeconds) return;
                latched = e;
                if (chainLine != null) chainLine.enabled = true;
                Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 0.4f, 0.05f);
            }
            var health = latched.GetComponent<Health>();
            if (health == null || !health.IsAlive) { Drop(); aimTarget = null; return; }
            Vector3 target = latched.transform.position + Vector3.up;
            if (chainLine != null) { chainLine.SetPosition(0, hand.position); chainLine.SetPosition(1, target); }

            if (leftVelocity == null || leftVelocity.transform != hand) leftVelocity = hand.GetComponent<HandVelocityTracker>();
            Transform head = rig.Head != null ? rig.Head : transform;
            Vector3 v = SkillRig.RealVelocity(leftVelocity);
            peakYank = Mathf.Max(peakYank, v.magnitude);
            if (!ChainLogic.IsYank(v, hand.position, head.position, head.forward)) return;

            latched.Displace(ChainLogic.PullDelta(head.position, latched.transform.position), ChainLogic.PullSeconds);
            pulling = latched;
            staggerAt = now + ChainLogic.PullSeconds;
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            readyAt = staggerAt + cooldownSeconds * SkillRig.CooldownScale(mods); // A16.5: cooldown starts when the pull ends
            fired = true;
            Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 1f, 0.12f);
            EventBus.Publish(new AbilityActivated(ArtId.ChainHook));
            Drop();
        }

        private void Drop()
        {
            latched = null;
            if (chainLine != null) chainLine.enabled = false;
        }
    }
}
