using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>P10-03a Charged Slash gesture (pure, A16.5): hold the blade overhead <see cref="OverheadSeconds"/>, then
    /// swing it down at >= <see cref="MinDownSwingSpeed"/> m/s within <see cref="DownswingWindow"/> s of leaving overhead.
    /// <see cref="Cooldown"/> s after a fire (AbilityHaste scales it). A failed attempt costs no cooldown.
    /// All thresholds are first guesses: tune on headset.</summary>
    public class ChargeLogic
    {
        public const float OverheadSeconds = 0.4f, MinDownSwingSpeed = 4f, DownswingWindow = 0.6f, Cooldown = 6f;
        public const float OverheadMargin = 0.1f; // tip this far above the head counts as overhead
        public const float DamageFraction = 0.6f, Range = 6f;
        /// <summary>The wave: half its width (m), the flight time over <see cref="Range"/>, and a body's width added at its edges.</summary>
        public const float WaveHalfWidth = 1f, WaveSeconds = 0.4f, BodyRadius = 0.3f;

        public enum Result { None, Fired, LeftOverheadEarly, WindowExpired }

        private enum Phase { Idle, Charging, Ready, Window }

        private Phase phase;
        private float phaseStart, peakDown;
        private SkillCooldown cooldown;

        /// <summary>Seconds spent overhead on the aborted attempt, and best downswing speed seen; for the failure log.</summary>
        public float LastHeld { get; private set; }
        public float PeakDownSpeed => peakDown;

        public bool Charging => phase == Phase.Charging || phase == Phase.Ready;
        public bool Active => phase != Phase.Idle;

        public float Charge01(float now) => phase == Phase.Ready || phase == Phase.Window ? 1f
            : phase == Phase.Charging ? Mathf.Clamp01((now - phaseStart) / OverheadSeconds) : 0f;

        public float ReadyIn(float now) => cooldown.ReadyIn(now);

        public void Reset() => phase = Phase.Idle;

        /// <summary>Tip above the head by <see cref="OverheadMargin"/> and not below the blade base. Pure.</summary>
        public static bool IsOverhead(float headY, float baseY, float tipY) => tipY >= headY + OverheadMargin && tipY >= baseY;

        /// <summary>One tick. <paramref name="downSpeed"/> = real m/s of the blade moving down (0 when rising).</summary>
        public Result Tick(float now, bool overhead, float downSpeed, float cooldownScale)
        {
            switch (phase)
            {
                case Phase.Idle:
                    if (overhead && cooldown.IsReady(now)) { phase = Phase.Charging; phaseStart = now; peakDown = 0f; }
                    return Result.None;
                case Phase.Charging:
                    if (!overhead) { LastHeld = now - phaseStart; phase = Phase.Idle; return Result.LeftOverheadEarly; }
                    if (now - phaseStart >= OverheadSeconds) phase = Phase.Ready;
                    return Result.None;
                case Phase.Ready:
                    if (overhead) return Result.None;
                    phase = Phase.Window;
                    phaseStart = now;
                    return Window(now, overhead, downSpeed, cooldownScale);
                default:
                    return Window(now, overhead, downSpeed, cooldownScale);
            }
        }

        private Result Window(float now, bool overhead, float downSpeed, float cooldownScale)
        {
            peakDown = Mathf.Max(peakDown, downSpeed);
            if (downSpeed >= MinDownSwingSpeed)
            {
                phase = Phase.Idle;
                cooldown.Start(now, Cooldown * cooldownScale);
                return Result.Fired;
            }
            if (overhead) { phase = Phase.Ready; return Result.None; } // raised again: keep waiting
            if (now - phaseStart > DownswingWindow) { phase = Phase.Idle; return Result.WindowExpired; }
            return Result.None;
        }

        /// <summary>Horizontal: has the wave, now <paramref name="front"/> m out along <paramref name="dir"/>, passed over the target? Pure.</summary>
        public static bool InWave(Vector3 origin, Vector3 dir, Vector3 target, float front, float halfWidth = WaveHalfWidth)
        {
            dir.y = 0f;
            Vector3 d = target - origin;
            d.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) return false;
            float along = Vector3.Dot(d, dir.normalized);
            if (along < -BodyRadius || along > front) return false;
            return (d - dir.normalized * along).magnitude <= halfWidth + BodyRadius;
        }

        /// <summary>Cast direction: where the player looks, laid into the swing plane (blade axis x velocity).</summary>
        public static Vector3 SlashDirection(Vector3 headForward, Vector3 bladeAxis, Vector3 bladeVelocity)
        {
            Vector3 normal = Vector3.Cross(bladeAxis, bladeVelocity);
            Vector3 d = normal.sqrMagnitude > 1e-6f ? Vector3.ProjectOnPlane(headForward, normal.normalized) : headForward;
            return d.sqrMagnitude > 1e-6f ? d.normalized : headForward.normalized;
        }
    }

    /// <summary>
    /// P4-04 S4 / P10-03a Charged Slash (Weapon Art <see cref="ArtId.ChargedSlash"/>). While armed with the sword in the
    /// main hand: blade overhead 0.4 s (haptic ramp), then a fast downswing sends a wave (2 m wide, 6 m, 0.4 s)
    /// dealing 60% of the swing's damage to each enemy as it reaches them. No trigger.
    /// </summary>
    public class ChargedSlashController : MonoBehaviour
    {
        private const float RampPulseInterval = 0.05f;

        private readonly ChargeLogic logic = new ChargeLogic();
        private readonly HashSet<Health> struck = new HashSet<Health>();
        private Vector3 waveOrigin, waveDir, waveBladeVelocity;
        private float waveStart = -1f, waveDamage, waveSpeed; // waveStart < 0 = no wave out
        private PlayerCombatModifiers mods;
        private KatanaHolster holster;
        private BladeDamager blade;
        private Grabbable boundSword; // the holster sword blade was read from (a loadout swap changes it)
        private float nextPulse;
        private bool cooldownLogged;

        private void OnEnable()
        {
            ArtSlots.RegisterCooldown(ArtId.ChargedSlash, () => logic.ReadyIn(Time.unscaledTime));
        }

        private void OnDisable() { logic.Reset(); waveStart = -1f; }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (waveStart >= 0f) TickWave(now); // outlives the cast, which disarms the skill
            if (ArtSlots.Armed != ArtId.ChargedSlash) { logic.Reset(); cooldownLogged = false; return; }
            if (!Resolve() || ArtSlots.Blocked || !SwordInMainHand())
            {
                if (logic.Active) Debug.Log($"[Arts] {ArtId.ChargedSlash} aborted: sword not in main hand, loadout disallows, or menu open");
                logic.Reset();
                return;
            }
            blade.WorldEndpoints(out Vector3 b, out Vector3 tip);
            Transform head = VRRig.Instance.Head;
            bool overhead = head != null && ChargeLogic.IsOverhead(head.position.y, b.y, tip.y);
            float down = Mathf.Max(0f, -blade.Velocity.y);

            if (overhead && !logic.Active && logic.ReadyIn(now) > 0f)
            {
                if (!cooldownLogged) Debug.Log($"[Arts] {ArtId.ChargedSlash} on cooldown {logic.ReadyIn(now):0.0}s");
                cooldownLogged = true;
            }
            else if (!overhead) cooldownLogged = false;

            switch (logic.Tick(now, overhead, down, SkillRig.CastCooldownScale(mods)))
            {
                case ChargeLogic.Result.Fired:
                    Fire();
                    return;
                case ChargeLogic.Result.LeftOverheadEarly:
                    Debug.Log($"[Arts] {ArtId.ChargedSlash} left overhead too early ({logic.LastHeld:0.00}s of {ChargeLogic.OverheadSeconds}s)");
                    return;
                case ChargeLogic.Result.WindowExpired:
                    Debug.Log($"[Arts] {ArtId.ChargedSlash} downswing too slow or late (peak {logic.PeakDownSpeed:0.0} of {ChargeLogic.MinDownSwingSpeed} m/s within {ChargeLogic.DownswingWindow}s)");
                    return;
            }
            if (logic.Charging && now >= nextPulse)
            {
                nextPulse = now + RampPulseInterval;
                Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 0.1f + 0.5f * logic.Charge01(now), RampPulseInterval);
            }
        }

        private bool SwordInMainHand()
        {
            var g = HandednessRig.MainHand(VRRig.Instance, GameSettings.Active.LeftHanded).GetComponent<Grabber>();
            return g != null && g.Held == holster.Sword && ArtSlots.CanFire(ArtSlot.Weapon, true, false);
        }

        private bool Resolve()
        {
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            if (holster == null) holster = GetComponentInParent<KatanaHolster>();
            if (holster != null && holster.Sword != null && (blade == null || boundSword != holster.Sword))
            {
                boundSword = holster.Sword;
                blade = boundSword.GetComponentInChildren<BladeDamager>(true);
            }
            return blade != null && VRRig.Instance != null;
        }

        private void Fire()
        {
            blade.WorldEndpoints(out Vector3 bladeBase, out Vector3 tip);
            Transform head = VRRig.Instance != null && VRRig.Instance.Head != null ? VRRig.Instance.Head : transform;
            Vector3 dir = ChargeLogic.SlashDirection(head.forward, tip - bladeBase, blade.Velocity);
            dir.y = 0f; // the wave runs level at chest height, whatever the swing's pitch
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.ProjectOnPlane(head.up, Vector3.up); // looking straight down
            waveDir = dir.normalized;
            waveOrigin = head.position + Vector3.down * 0.4f;
            waveDamage = ChargeLogic.DamageFraction * blade.SwingDamageNow();
            waveSpeed = blade.Speed;
            waveBladeVelocity = blade.Velocity;
            waveStart = Time.unscaledTime;
            struck.Clear();
            Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 1f, 0.15f);
            EventBus.Publish(new SkillVfx(SkillVfx.ChargedSlash, waveOrigin, waveDir));
            EventBus.Publish(new AbilityActivated(ArtId.ChargedSlash)); // like every other Art: the panel cast flow listens
        }

        /// <summary>Hits each living enemy once, when the wave front passes over it.</summary>
        private void TickWave(float now)
        {
            float t = (now - waveStart) / ChargeLogic.WaveSeconds;
            if (t >= 1f) waveStart = -1f; // this is the last sweep, at full range
            if (waveDamage <= 0f) return;
            float front = ChargeLogic.Range * Mathf.Clamp01(t);
            var all = Health.Active;
            for (int i = all.Count - 1; i >= 0; i--) // backwards: a hit can kill and unregister
            {
                if (i >= all.Count) continue;
                var h = all[i];
                if (h == null || !h.IsAlive || h.transform.root == transform.root) continue;
                Vector3 at = h.transform.position;
                if (!ChargeLogic.InWave(waveOrigin, waveDir, at, front) || !struck.Add(h)) continue;
                Vector3 point = new Vector3(at.x, waveOrigin.y, at.z);
                h.ApplyDamage(new DamageInfo(waveDamage, point, waveDir, transform.root.gameObject, DamageType.Melee, waveSpeed));
                EventBus.Publish(new SwordImpact(point, waveSpeed, h.gameObject, waveBladeVelocity));
            }
        }
    }
}
