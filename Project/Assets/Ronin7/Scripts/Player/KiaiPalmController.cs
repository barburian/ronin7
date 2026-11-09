using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;
using UnityEngine.XR;

namespace Ronin7.Player
{
    /// <summary>P10-03b Kiai Palm (pure): the empty off hand shoved forward (relative to the head) at least
    /// <see cref="MinSpeed"/> m/s releases a palm burst: <see cref="Posture"/> posture and a
    /// <see cref="Shove"/> m shove to every enemy within <see cref="Radius"/> m of the hand. <see cref="Cooldown"/> s
    /// (AbilityHaste scales it).</summary>
    public class KiaiLogic
    {
        public const float MinSpeed = 4f, Radius = 2.5f, Posture = 25f, Shove = 0.4f, Cooldown = 8f;
        public const float MinForwardDot = 0.5f; // first guess, tune on headset: cos of max angle off head-forward

        /// <summary>Hand velocity points forward (horizontal head forward) within <see cref="MinForwardDot"/>. Pure.</summary>
        public static bool IsForward(Vector3 handVelocity, Vector3 headForward)
        {
            headForward.y = 0f;
            if (handVelocity.sqrMagnitude < 1e-6f || headForward.sqrMagnitude < 1e-6f) return false;
            return Vector3.Dot(handVelocity.normalized, headForward.normalized) >= MinForwardDot;
        }

        private float readyAt = float.NegativeInfinity;

        public float ReadyIn(float now) => Mathf.Max(0f, readyAt - now);

        public bool TryFire(float handSpeed, float now, float cooldownScale)
        {
            if (handSpeed < MinSpeed || now < readyAt) return false;
            readyAt = now + Cooldown * cooldownScale;
            return true;
        }

        public static bool InRadius(Vector3 hand, Vector3 target) => (target - hand).sqrMagnitude <= Radius * Radius;

        /// <summary>Horizontal push away from the hand, <see cref="Shove"/> m long.</summary>
        public static Vector3 ShoveDelta(Vector3 hand, Vector3 target)
        {
            Vector3 d = target - hand;
            d.y = 0f;
            return d.sqrMagnitude > 1e-6f ? d.normalized * Shove : Vector3.zero;
        }
    }

    /// <summary>
    /// P4-04 S6 Kiai Palm (Off-hand Art <see cref="ArtId.KiaiPalm"/>, forward shove, no trigger). Iterates <see cref="Health.Active"/>
    /// once per fire (never per frame), adds posture via <see cref="PostureMeter.AddPosture"/>, shoves through
    /// <see cref="Enemy.Displace"/> and staggers any enemy left near breaking (the break itself staggers).
    /// </summary>
    public class KiaiPalmController : MonoBehaviour
    {
        private const float NearBreakFraction = 0.8f;

        private readonly KiaiLogic logic = new KiaiLogic();
        private PlayerCombatModifiers mods;
        private HandVelocityTracker leftVelocity;

        private bool wasArmed, fired, handBusy, sideways;
        private float peak;

        private void OnEnable()
        {
            ArtSlots.Register(ArtId.KiaiPalm, () => { }); // P10-03: no trigger activation; registration keeps ArtSlots/panel code happy
            ArtSlots.RegisterCooldown(ArtId.KiaiPalm, () => logic.ReadyIn(Time.unscaledTime));
        }
        private void OnDisable() { ArtSlots.Unregister(ArtId.KiaiPalm); wasArmed = false; }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (ArtSlots.Armed != ArtId.KiaiPalm || ArtSlots.Blocked)
            {
                if (wasArmed && !fired)
                    Debug.Log($"[Arts] {ArtId.KiaiPalm} failed: " + (handBusy ? "off hand not empty"
                        : logic.ReadyIn(now) > 0f ? $"on cooldown {logic.ReadyIn(now):0.0}s"
                        : sideways ? "shove not forward of the head"
                        : $"shove too slow (peak {peak:0.0} of {KiaiLogic.MinSpeed} m/s)"));
                wasArmed = false;
                return;
            }
            if (!wasArmed) { wasArmed = true; fired = false; handBusy = sideways = false; peak = 0f; }
            if (fired) return;
            var rig = VRRig.Instance;
            if (rig == null) return;
            Transform offHand = HandednessRig.OffHand(rig, GameSettings.Active.LeftHanded);
            if (offHand == null) return;
            var grabber = offHand.GetComponent<Grabber>();
            if (grabber != null && grabber.Held != null) { handBusy = true; return; }
            if (leftVelocity == null || leftVelocity.transform != offHand) leftVelocity = offHand.GetComponent<HandVelocityTracker>();
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            Vector3 v = SkillRig.RealVelocity(leftVelocity);
            peak = Mathf.Max(peak, v.magnitude);
            if (v.magnitude < KiaiLogic.MinSpeed) return;
            Transform head = rig.Head != null ? rig.Head : transform;
            if (!KiaiLogic.IsForward(v, head.forward)) { sideways = true; return; }
            if (!logic.TryFire(v.magnitude, now, SkillRig.CooldownScale(mods))) return;
            fired = true;
            Fire(offHand);
        }

        private void Fire(Transform offHand)
        {
            Vector3 hand = offHand.position;
            GameObject source = transform.root.gameObject;
            var all = Health.Active;
            for (int i = all.Count - 1; i >= 0; i--) // backwards: a break can kill and unregister
            {
                if (i >= all.Count) continue;
                var h = all[i];
                if (h == null || !h.IsAlive || h.transform.root == transform.root) continue;
                if (!KiaiLogic.InRadius(hand, h.transform.position) || !h.TryGetComponent(out Enemy enemy)) continue;
                enemy.Displace(KiaiLogic.ShoveDelta(hand, h.transform.position), 0f);
                if (h.TryGetComponent(out PostureMeter meter))
                {
                    meter.AddPosture(KiaiLogic.Posture, source);
                    if (h.IsAlive && meter.Fraction >= NearBreakFraction) enemy.ForceStagger();
                }
            }
            Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 1f, 0.15f);
            EventBus.Publish(new AbilityActivated(ArtId.KiaiPalm));
        }
    }
}
