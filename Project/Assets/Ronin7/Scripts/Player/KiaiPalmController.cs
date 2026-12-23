using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;
using UnityEngine.XR;

namespace Ronin7.Player
{
    /// <summary>P10-03b Kiai Palm (pure): the empty off hand shoved forward (relative to the head) at least
    /// <see cref="MinSpeed"/> m/s sends a wind wall <see cref="Range"/> m out in front of the player: every enemy
    /// it reaches takes <see cref="Posture"/> posture and is pushed back <see cref="Shove"/> m, and while it is out every enemy bolt
    /// coming at the player is deflected. <see cref="Cooldown"/> s
    /// (AbilityHaste scales it).</summary>
    public class KiaiLogic
    {
        public const float MinSpeed = 2f, Posture = 25f, Cooldown = 8f;
        // User 2026-12-21: a force push. First guesses, tune on headset.
        public const float Range = 6f, WallHalfWidth = 2f, WallSeconds = 0.5f, Shove = 3f, ShoveSeconds = 0.35f;
        public const float MinForwardDot = 0.5f; // first guess, tune on headset: cos of max angle off head-forward

        /// <summary>Hand velocity points forward (horizontal head forward) within <see cref="MinForwardDot"/>. Pure.</summary>
        public static bool IsForward(Vector3 handVelocity, Vector3 headForward)
        {
            headForward.y = 0f;
            if (handVelocity.sqrMagnitude < 1e-6f || headForward.sqrMagnitude < 1e-6f) return false;
            return Vector3.Dot(handVelocity.normalized, headForward.normalized) >= MinForwardDot;
        }

        private SkillCooldown cooldown;

        public float ReadyIn(float now) => cooldown.ReadyIn(now);

        public bool TryFire(float handSpeed, float now, float cooldownScale)
        {
            if (handSpeed < MinSpeed || !cooldown.IsReady(now)) return false;
            cooldown.Start(now, Cooldown * cooldownScale);
            return true;
        }

        /// <summary>The wall, now <paramref name="front"/> m out, has reached the target. Pure.</summary>
        public static bool InWall(Vector3 origin, Vector3 dir, Vector3 target, float front) =>
            ChargeLogic.InWave(origin, dir, target, front, WallHalfWidth);
    }

    /// <summary>
    /// P4-04 S6 Kiai Palm (Off-hand Art <see cref="ArtId.KiaiPalm"/>, forward shove, no trigger). Iterates <see cref="Health.Active"/>
    /// only while the wall is out (0.5 s), adds posture via <see cref="PostureMeter.AddPosture"/>, shoves through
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
        private readonly HashSet<Health> struck = new HashSet<Health>();
        private Vector3 wallOrigin, wallDir;
        private float wallStart = -1f; // < 0 = no wall out
        private int deflected;

        private void OnEnable()
        {
            ArtSlots.RegisterCooldown(ArtId.KiaiPalm, () => logic.ReadyIn(Time.unscaledTime));
        }
        private void OnDisable() { wasArmed = false; wallStart = -1f; }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (wallStart >= 0f) TickWall(now); // outlives the cast, which disarms the skill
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
            if (!logic.TryFire(v.magnitude, now, SkillRig.CastCooldownScale(mods))) return;
            fired = true;
            Fire(head, now);
        }

        private void Fire(Transform head, float now)
        {
            wallDir = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            wallOrigin = head.position + Vector3.down * 0.5f;
            wallStart = now;
            deflected = 0;
            struck.Clear();
            Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 1f, 0.15f);
            EventBus.Publish(new SkillVfx(SkillVfx.WindWall, wallOrigin, wallDir));
            EventBus.Publish(new AbilityActivated(ArtId.KiaiPalm));
            TickWall(now);
        }

        /// <summary>Pushes each enemy once, when the wall reaches it, and turns back every bolt coming at the player.</summary>
        private void TickWall(float now)
        {
            GameObject source = transform.root.gameObject;
            deflected += Projectile.ReflectIncoming(wallOrigin, source);
            float t = (now - wallStart) / KiaiLogic.WallSeconds;
            float front = KiaiLogic.Range * Mathf.Clamp01(t);
            var all = Health.Active;
            for (int i = all.Count - 1; i >= 0; i--) // backwards: a break can kill and unregister
            {
                if (i >= all.Count) continue;
                var h = all[i];
                if (h == null || !h.IsAlive || h.transform.root == transform.root) continue;
                if (!KiaiLogic.InWall(wallOrigin, wallDir, h.transform.position, front) || !h.TryGetComponent(out Enemy enemy) || !struck.Add(h)) continue;
                enemy.Displace(wallDir * KiaiLogic.Shove, KiaiLogic.ShoveSeconds, forced: true);
                if (h.TryGetComponent(out PostureMeter meter))
                {
                    meter.AddPosture(KiaiLogic.Posture, source);
                    if (h.IsAlive && meter.Fraction >= NearBreakFraction) enemy.ForceStagger();
                }
            }
            if (t < 1f) return;
            wallStart = -1f; // that was the last sweep, at full range
            Debug.Log($"[Arts] {ArtId.KiaiPalm} pushed {struck.Count}, deflected {deflected}");
        }
    }
}
