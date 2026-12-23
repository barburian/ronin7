using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;
using UnityEngine.XR;

namespace Ronin7.Player
{
    /// <summary>P4-04 S5 / P10-03a Blade Throw and Recall (pure): letting go of the grip mid-swing while armed, with the hand
    /// having moved at least <see cref="MinReleaseSpeed"/> m/s just before (<see cref="PeakVelocity"/>; tune on headset), throws the blade; otherwise it
    /// resheathes as usual. <see cref="Cooldown"/> s starts when the throw ENDS. Recall flies it back to the hand over <see cref="RecallSeconds"/>.</summary>
    public static class ThrowLogic
    {
        public const float MinReleaseSpeed = 2.5f, Cooldown = 8f, RecallSeconds = 0.35f, FlightSeconds = 0.8f;
        public const float ThrowSpeedScale = 1.5f, MinThrowSpeed = 14f, SpinDegPerSec = 900f;
        // User 2026-12-21: the blade homes on the enemy around the throw. First guesses, tune on headset.
        public const float HomingHalfAngleDeg = 50f, HomingRange = 20f, HomingSeconds = 2f, ThroughSeconds = 0.08f;

        public static bool ShouldThrow(float handSpeed) => handSpeed >= MinReleaseSpeed;

        /// <summary>Level flight: a downward swing used to throw the blade into the floor. A straight up or down swing
        /// goes where the player looks.</summary>
        public static Vector3 ThrowVelocity(Vector3 handVelocity, Vector3 headForward)
        {
            Vector3 flat = handVelocity;
            flat.y = headForward.y = 0f;
            Vector3 dir = flat.magnitude >= 0.5f * handVelocity.magnitude ? flat : headForward;
            return dir.normalized * Mathf.Max(handVelocity.magnitude * ThrowSpeedScale, MinThrowSpeed);
        }

        public static Vector3 RecallPosition(Vector3 from, Vector3 hand, float elapsed) =>
            Vector3.Lerp(from, hand, Mathf.Clamp01(elapsed / RecallSeconds));

        public static bool RecallDone(float elapsed) => elapsed >= RecallSeconds;
    }

    /// <summary>
    /// P4-04 S5 Blade Throw and Recall (Weapon Art <see cref="ArtId.BladeThrow"/>, the alternative to S4). The
    /// thrown blade flies kinematically into the nearest enemy around the throw direction, or level for 0.8 s with none there
    /// (spinning, stopping on level geometry), cutting through enemies with its own <see cref="BladeDamager"/> (which keeps the wielder as Source), then hangs. Squeeze
    /// the right grip on an empty hand to recall it into the hand. Holds <see cref="KatanaHolster.SuppressResheathe"/>
    /// while armed or away.
    /// </summary>
    public class BladeThrowController : MonoBehaviour
    {
        private enum Phase { Idle, Flying, Hanging, Recalling }

        private Phase phase;
        private KatanaHolster holster;
        private Grabbable sword;
        private Rigidbody swordBody;
        private Grabber rightGrabber;
        private HandVelocityTracker rightVelocity;
        private Vector3 flightVelocity, recallFrom, swing;
        private PeakVelocity peak;
        private float phaseStart, flightSeconds;
        private Enemy target; // the blade homes on it; null = straight flight
        private SkillCooldown cooldown;
        private PlayerCombatModifiers mods;
        private static readonly RaycastHit[] stepHits = new RaycastHit[4];

        private void OnEnable()
        {
            ArtSlots.RegisterCooldown(ArtId.BladeThrow, CooldownLeft);
        }

        // Away = the full cooldown is still ahead of us (it starts when the throw ends).
        private float CooldownLeft() => phase != Phase.Idle ? ThrowLogic.Cooldown : cooldown.ReadyIn(Time.unscaledTime);

        private void OnDisable()
        {
            if (sword != null) sword.Released -= OnReleased;
            sword = null;
            phase = Phase.Idle;
            if (holster != null) holster.SuppressResheathe = false; // its safety net brings the blade home
        }


        private bool Resolve()
        {
            if (holster == null) holster = GetComponentInParent<KatanaHolster>();
            if (phase == Phase.Idle && holster != null && holster.Sword != null && sword != holster.Sword) // re-resolve after a loadout swap
            {
                if (sword != null) sword.Released -= OnReleased;
                sword = holster.Sword;
                swordBody = sword.GetComponent<Rigidbody>();
                sword.Released += OnReleased;
            }
            var rig = VRRig.Instance;
            Transform main = rig != null ? HandednessRig.MainHand(rig, GameSettings.Active.LeftHanded) : null;
            if (main != null && (rightGrabber == null || rightGrabber.transform != main)) // re-resolve after a live handedness flip
            {
                rightGrabber = main.GetComponent<Grabber>();
                rightVelocity = main.GetComponent<HandVelocityTracker>();
            }
            return sword != null && rightGrabber != null;
        }

        private void Update()
        {
            if (!Resolve()) return;
            float now = Time.unscaledTime;
            switch (phase)
            {
                case Phase.Idle:
                    swing = peak.Sample(SkillRig.RealVelocity(rightVelocity), now);
                    holster.SuppressResheathe = ArtSlots.IsEquipped(ArtSlot.Weapon, ArtId.BladeThrow) && !ArtSlots.Blocked
                        && rightGrabber.IsHolding && CooldownLeft() <= 0f && ThrowLogic.ShouldThrow(swing.magnitude);
                    break;
                case Phase.Flying:
                    if (sword.IsHeld) { EndThrow(); break; } // caught by a hand
                    if (TryStartRecall(now)) break;
                    Fly(now);
                    break;
                case Phase.Hanging:
                    if (sword.IsHeld) { EndThrow(); break; }
                    TryStartRecall(now);
                    break;
                case Phase.Recalling:
                    Recall(now);
                    break;
            }
        }

        private void OnReleased()
        {
            if (phase != Phase.Idle) return;
            if (!holster.SuppressResheathe)
            {
                if (ArtSlots.IsEquipped(ArtSlot.Weapon, ArtId.BladeThrow))
                    Debug.Log($"[Arts] {ArtId.BladeThrow} grip released without a throw: "
                        + (CooldownLeft() > 0f ? $"on cooldown {CooldownLeft():0.0}s" : ArtSlots.Blocked ? "menu open"
                        : $"hand too slow ({swing.magnitude:0.0} of {ThrowLogic.MinReleaseSpeed} m/s)"));
                return;
            }
            sword.transform.SetParent(null, true);
            if (swordBody != null) swordBody.isKinematic = true;
            Transform head = VRRig.Instance != null && VRRig.Instance.Head != null ? VRRig.Instance.Head : transform;
            flightVelocity = ThrowLogic.ThrowVelocity(swing, head.forward);
            target = SkillRig.NearestEnemy(head.position, flightVelocity, ThrowLogic.HomingHalfAngleDeg, ThrowLogic.HomingRange);
            flightSeconds = target != null ? ThrowLogic.HomingSeconds : ThrowLogic.FlightSeconds;
            phase = Phase.Flying;
            phaseStart = Time.unscaledTime;
            EventBus.Publish(new AbilityActivated(ArtId.BladeThrow));
        }

        private void Fly(float now)
        {
            Vector3 pos = sword.transform.position;
            if (target != null)
            {
                Vector3 to = (target.TryGetComponent(out Collider body) ? body.bounds.center : target.transform.position + Vector3.up) - pos;
                bool there = to.magnitude <= flightVelocity.magnitude * Time.unscaledDeltaTime;
                if (!there) flightVelocity = to.normalized * flightVelocity.magnitude;
                if (there || !target.gameObject.activeInHierarchy) { target = null; phaseStart = now; flightSeconds = ThrowLogic.ThroughSeconds; } // cut through, then hang just behind
            }
            Vector3 step = flightVelocity * Time.unscaledDeltaTime;
            float dist = step.magnitude;
            if (dist > 1e-5f)
            {
                int n = Physics.RaycastNonAlloc(pos, step / dist, stepHits, dist, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = stepHits[i].collider;
                    // Level geometry stops it; bodies (enemies, the rig) and the blade itself do not.
                    if (c.GetComponentInParent<Health>() != null || c.transform.root == sword.transform.root
                        || c.transform.root == transform.root) continue;
                    sword.transform.position = stepHits[i].point - step / dist * 0.05f;
                    phase = Phase.Hanging;
                    return;
                }
            }
            sword.transform.position = pos + step;
            sword.transform.Rotate(Vector3.right, ThrowLogic.SpinDegPerSec * Time.unscaledDeltaTime, Space.Self);
            if (now - phaseStart >= flightSeconds) phase = Phase.Hanging;
        }

        private bool TryStartRecall(float now)
        {
            if (!rightGrabber.GripHeld || rightGrabber.IsHolding) return false;
            recallFrom = sword.transform.position;
            phase = Phase.Recalling;
            phaseStart = now;
            Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 0.5f, 0.05f);
            return true;
        }

        private void Recall(float now)
        {
            if (sword.IsHeld) { EndThrow(); return; }
            float t = now - phaseStart;
            Transform hand = rightGrabber.transform;
            sword.transform.position = ThrowLogic.RecallPosition(recallFrom, hand.position, t);
            if (!ThrowLogic.RecallDone(t)) return;
            if (rightGrabber.GripHeld) rightGrabber.GrabDirect(sword); // let go mid-recall = it resheathes instead
            EndThrow();
            Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 0.8f, 0.08f);
        }

        private void EndThrow()
        {
            phase = Phase.Idle;
            holster.SuppressResheathe = false;
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            cooldown.Start(Time.unscaledTime, ThrowLogic.Cooldown * SkillRig.CastCooldownScale(mods)); // A16.5: cooldown starts when the throw ends
        }
    }
}
