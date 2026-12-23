using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>P10-04b Shield Bash Wave (pure): the shield hand punched forward (head yaw) at least
    /// <see cref="MinSpeed"/> m/s sends a <see cref="Range"/> m cone shockwave, half-angle <see cref="HalfAngleDeg"/>,
    /// that staggers (no damage). <see cref="Cooldown"/> s (AbilityHaste scales it) starts at the cast (instant effect).</summary>
    public class ShieldBashLogic
    {
        // first guesses, tune on headset
        public const float MinSpeed = 2.2f, Range = 3f, HalfAngleDeg = 45f, Cooldown = 10f;

        /// <summary>Hand velocity points forward of the head (same dot threshold as Kiai Palm).</summary>
        public static bool IsForward(Vector3 handVelocity, Vector3 headForward) => KiaiLogic.IsForward(handVelocity, headForward);

        /// <summary>Horizontal cone test from the shield, around the yaw-flattened forward. Pure.</summary>
        public static bool InCone(Vector3 origin, Vector3 forward, Vector3 target)
        {
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-6f) return false;
            Vector3 d = target - origin;
            d.y = 0f;
            float r = d.magnitude;
            if (r < 1e-3f) return true; // standing on the shield
            return r <= Range && Vector3.Angle(forward, d) <= HalfAngleDeg;
        }

        /// <summary>The shield is raised between the player and the attacker: chest height or higher, held out, within
        /// <see cref="GuardHalfAngleDeg"/> of the attacker's direction. Pure.</summary>
        public static bool Covers(Vector3 head, Vector3 shield, Vector3 attacker)
        {
            if (shield.y < head.y - GuardDrop) return false;
            Vector3 to = attacker - head, out_ = shield - head;
            to.y = out_.y = 0f;
            return out_.magnitude >= GuardReach && Vector3.Angle(out_, to) <= GuardHalfAngleDeg;
        }
        public const float GuardDrop = 0.7f, GuardReach = 0.15f, GuardHalfAngleDeg = 60f; // first guesses, tune on headset

        private SkillCooldown cooldown;

        public float ReadyIn(float now) => cooldown.ReadyIn(now);

        public bool TryFire(float handSpeed, float now, float cooldownScale)
        {
            if (handSpeed < MinSpeed || !cooldown.IsReady(now)) return false;
            cooldown.Start(now, Cooldown * cooldownScale);
            return true;
        }
    }

    /// <summary>
    /// P10-04b Shield Bash Wave (<see cref="ArtId.ShieldBashWave"/>). While armed, a forward punch of the off hand
    /// holding the shield staggers every enemy in the cone (iterates <see cref="Health.Active"/> once per cast, never per
    /// frame). No HP damage, no shove, never moves the player.
    /// </summary>
    public class ShieldBashWaveController : MonoBehaviour
    {
        private readonly ShieldBashLogic logic = new ShieldBashLogic();
        private PlayerCombatModifiers mods;
        private PolearmShieldGear gear;
        private HandVelocityTracker velocity;

        private bool wasArmed, fired, noShield, sideways;
        private float peak;

        private void OnEnable()
        {
            ArtSlots.RegisterCooldown(ArtId.ShieldBashWave, () => logic.ReadyIn(Time.unscaledTime));
            IncomingGuard.RedShield = BlockRed;
        }
        private void OnDisable()
        {
            wasArmed = false;
            if (IncomingGuard.RedShield != null && IncomingGuard.RedShield.Target == (object)this) IncomingGuard.RedShield = null;
        }

        /// <summary>A held shield raised toward the attacker stops a red strike. Always on, not part of the skill.</summary>
        private bool BlockRed(GameObject attacker)
        {
            var rig = VRRig.Instance;
            if (rig == null || rig.Head == null || attacker == null) return false;
            if (gear == null) gear = rig.GetComponent<PolearmShieldGear>();
            if (gear == null || gear.shield == null || !gear.shield.IsHeld) return false;
            Vector3 at = gear.shield.transform.position;
            if (!ShieldBashLogic.Covers(rig.Head.position, at, attacker.transform.position)) return false;
            EventBus.Publish(new SwordDeflected(at, attacker)); // same sound + slow-mo as a normal parry
            Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 1f, 0.2f);
            Debug.Log("[Arts] shield blocked a red attack");
            return true;
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (ArtSlots.Armed != ArtId.ShieldBashWave || ArtSlots.Blocked)
            {
                if (wasArmed && !fired)
                    Debug.Log($"[Arts] {ArtId.ShieldBashWave} failed: " + (noShield ? "shield not held in the off hand"
                        : logic.ReadyIn(now) > 0f ? $"on cooldown {logic.ReadyIn(now):0.0}s"
                        : sideways ? "punch not forward of the head"
                        : $"punch too slow (peak {peak:0.0} of {ShieldBashLogic.MinSpeed} m/s)"));
                wasArmed = false;
                return;
            }
            if (!wasArmed) { wasArmed = true; fired = noShield = sideways = false; peak = 0f; }
            if (fired) return;
            var rig = VRRig.Instance;
            if (rig == null) return;
            Transform offHand = HandednessRig.OffHand(rig, GameSettings.Active.LeftHanded);
            if (offHand == null) return;
            if (gear == null) gear = rig.GetComponent<PolearmShieldGear>();
            var grabber = offHand.GetComponent<Grabber>();
            if (gear == null || grabber == null || grabber.Held == null || grabber.Held != gear.shield) { noShield = true; return; }
            noShield = false;
            if (velocity == null || velocity.transform != offHand) velocity = offHand.GetComponent<HandVelocityTracker>();
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            Vector3 v = SkillRig.RealVelocity(velocity);
            peak = Mathf.Max(peak, v.magnitude);
            if (v.magnitude < ShieldBashLogic.MinSpeed) return;
            Transform head = rig.Head != null ? rig.Head : transform;
            if (!ShieldBashLogic.IsForward(v, head.forward)) { sideways = true; return; }
            if (!logic.TryFire(v.magnitude, now, SkillRig.CastCooldownScale(mods))) return;
            fired = true;
            Fire(offHand, head.forward);
        }

        private void Fire(Transform offHand, Vector3 forward)
        {
            Vector3 origin = offHand.position;
            var all = Health.Active;
            for (int i = all.Count - 1; i >= 0; i--) // backwards: a stagger can kill and unregister
            {
                if (i >= all.Count) continue;
                var h = all[i];
                if (h == null || !h.IsAlive || h.transform.root == transform.root) continue;
                if (ShieldBashLogic.InCone(origin, forward, h.transform.position) && h.TryGetComponent(out Enemy enemy)) enemy.ForceStagger();
            }
            Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 1f, 0.2f);
            forward.y = 0f;
            EventBus.Publish(new SkillVfx(SkillVfx.ShieldBash, origin, forward.normalized));
            EventBus.Publish(new AbilityActivated(ArtId.ShieldBashWave));
        }
    }
}
