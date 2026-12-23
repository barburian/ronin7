using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;
using UnityEngine.XR;

namespace Ronin7.Player
{
    /// <summary>P4-04 S7 Chain Hook (pure): hold the off hand out: the chain pins the nearest enemy at any
    /// range (one in front of the player first). Yank the hand back at least <see cref="MinYankSpeed"/> m/s to land the ENEMY
    /// <see cref="Standoff"/> m in front of the player. The player is never moved.</summary>
    public static class ChainLogic
    {
        public const float MinReach = 0.2f, MinYankSpeed = 1.5f, MinYankDot = 0.4f; // dot: within ~66 deg of straight back
        public const float AimHoldSeconds = 0.3f; // hand held out this long (first guess, tune on headset)
        public const float PullSpeed = 25f, MinPullSeconds = 0.25f, Standoff = 1.2f;

        /// <summary>The hand is held out from the head, horizontally.</summary>
        public static bool HeldOut(Vector3 head, Vector3 hand)
        {
            hand.y = head.y;
            return Vector3.Distance(head, hand) >= MinReach;
        }

        /// <summary>The hand moves at least <see cref="MinYankSpeed"/> m/s, roughly toward the body (a pull down to the hip counts).
        /// <paramref name="bodyForward"/> stands in when the hand is right at the body.</summary>
        public static bool IsYank(Vector3 handVelocity, Vector3 hand, Vector3 body, Vector3 bodyForward)
        {
            Vector3 toBody = body - hand;
            toBody.y = 0f;
            if (toBody.sqrMagnitude < 0.01f) { toBody = -bodyForward; toBody.y = 0f; }
            if (toBody.sqrMagnitude < 1e-6f) return false;
            return handVelocity.magnitude >= MinYankSpeed && Vector3.Dot(handVelocity.normalized, toBody.normalized) >= MinYankDot;
        }

        /// <summary>Horizontal pull landing the enemy <see cref="Standoff"/> m in front of the player. One behind the player
        /// stops on its own side, so it never flies through the player's face; one already that close stays put.</summary>
        public static Vector3 PullDelta(Vector3 player, Vector3 forward, Vector3 enemy)
        {
            Vector3 to = enemy - player;
            to.y = forward.y = 0f;
            if (to.magnitude <= Standoff) return Vector3.zero;
            Vector3 side = Vector3.Dot(to, forward) > 0f ? forward : to;
            return side.normalized * Standoff - to;
        }

        public static float PullTime(Vector3 delta) => Mathf.Max(MinPullSeconds, delta.magnitude / PullSpeed);
    }

    /// <summary>
    /// P4-04 S7 Chain Hook (Off-hand Art <see cref="ArtId.ChainHook"/>). While armed, holding the off hand out (empty or with the shield)
    /// for 0.3 s latches the nearest enemy and shows a 2-point <see cref="LineRenderer"/> (builder
    /// wires it with the shared additive VFX material; no line is drawn when it is unset). A yank pulls the enemy via <see cref="Enemy.Displace"/>, and staggers it. No trigger (P10-03b).
    /// </summary>
    public class ChainHookController : MonoBehaviour
    {
        [SerializeField] private LineRenderer chainLine;
        [Tooltip("Not in the roadmap table: stops a stagger-lock by spamming the chain. Tune on device.")]
        public const float CooldownSeconds = 5f; // also read by the info pop-up
        [SerializeField] private float cooldownSeconds = CooldownSeconds;

        private PlayerCombatModifiers mods;
        private HandVelocityTracker leftVelocity;
        private Enemy latched;
        private SkillCooldown cooldown;

        private bool wasArmed, fired, onCooldown;
        private float peakYank, outSince = -1f; // outSince < 0 = hand not held out

        private void OnEnable()
        {
            ArtSlots.RegisterCooldown(ArtId.ChainHook, () => cooldown.ReadyIn(Time.unscaledTime));
        }

        private void OnDisable()
        {
            Drop();
            wasArmed = false;
        }

        // ponytail: no line-of-sight test, rooms are open; add a raycast if it latches through pillars.
        private static Enemy FindTarget(Transform head)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            Enemy ahead = SkillRig.NearestEnemy(head.position, fwd, 90f, float.MaxValue);
            return ahead != null ? ahead : SkillRig.NearestEnemy(head.position, fwd, 180f, float.MaxValue);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (ArtSlots.Armed != ArtId.ChainHook || ArtSlots.Blocked)
            {
                if (wasArmed && !fired)
                    Debug.Log($"[Arts] {ArtId.ChainHook} failed: " + (onCooldown ? $"on cooldown {cooldown.ReadyIn(now):0.0}s"
                        : latched == null ? $"never latched (hand not held out {ChainLogic.AimHoldSeconds}s, or no enemy alive)"
                        : peakYank < ChainLogic.MinYankSpeed ? $"yank too slow (peak {peakYank:0.0} of {ChainLogic.MinYankSpeed} m/s)"
                        : $"yank not toward the body (peak {peakYank:0.0} m/s)"));
                wasArmed = false;
                Drop();
                return;
            }
            if (!wasArmed) { wasArmed = true; fired = false; onCooldown = false; peakYank = 0f; outSince = -1f; }
            if (fired) return;
            var rig = VRRig.Instance;
            if (rig == null) return;
            Transform hand = HandednessRig.OffHand(rig, GameSettings.Active.LeftHanded);
            if (hand == null) return;
            if (!cooldown.IsReady(now)) { onCooldown = true; return; }
            Transform head = rig.Head != null ? rig.Head : transform;
            if (latched == null)
            {
                if (!ChainLogic.HeldOut(head.position, hand.position)) { outSince = -1f; return; }
                if (outSince < 0f) outSince = now;
                if (now - outSince < ChainLogic.AimHoldSeconds) return;
                latched = FindTarget(head);
                if (latched == null) return;
                if (chainLine != null) chainLine.enabled = true;
                Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 0.4f, 0.05f);
            }
            var health = latched.GetComponent<Health>();
            if (health == null || !health.IsAlive) { Drop(); return; }
            Vector3 target = latched.transform.position + Vector3.up;
            if (chainLine != null) { chainLine.SetPosition(0, hand.position); chainLine.SetPosition(1, target); }

            if (leftVelocity == null || leftVelocity.transform != hand) leftVelocity = hand.GetComponent<HandVelocityTracker>();
            Vector3 v = SkillRig.RealVelocity(leftVelocity);
            peakYank = Mathf.Max(peakYank, v.magnitude);
            if (!ChainLogic.IsYank(v, hand.position, head.position, head.forward)) return;

            Vector3 pull = ChainLogic.PullDelta(head.position, Vector3.ProjectOnPlane(head.forward, Vector3.up), latched.transform.position);
            float seconds = ChainLogic.PullTime(pull);
            latched.Displace(pull, seconds, forced: true);
            latched.ForceStagger();
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            cooldown.Start(now + seconds, cooldownSeconds * SkillRig.CastCooldownScale(mods)); // A16.5: cooldown starts when the pull ends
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
