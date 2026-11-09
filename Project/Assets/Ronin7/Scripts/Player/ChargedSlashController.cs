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
        public const float OverheadSeconds = 0.5f, MinDownSwingSpeed = 4f, DownswingWindow = 0.6f, Cooldown = 6f;
        public const float OverheadMargin = 0.1f; // tip this far above the head counts as overhead
        public const float DamageFraction = 0.6f, Radius = 0.4f, Range = 6f;

        public enum Result { None, Fired, LeftOverheadEarly, WindowExpired }

        private enum Phase { Idle, Charging, Ready, Window }

        private Phase phase;
        private float phaseStart, peakDown;
        private float readyAt = float.NegativeInfinity;

        /// <summary>Seconds spent overhead on the aborted attempt, and best downswing speed seen; for the failure log.</summary>
        public float LastHeld { get; private set; }
        public float PeakDownSpeed => peakDown;

        public bool Charging => phase == Phase.Charging || phase == Phase.Ready;
        public bool Active => phase != Phase.Idle;

        public float Charge01(float now) => phase == Phase.Ready || phase == Phase.Window ? 1f
            : phase == Phase.Charging ? Mathf.Clamp01((now - phaseStart) / OverheadSeconds) : 0f;

        public float ReadyIn(float now) => Mathf.Max(0f, readyAt - now);

        public void Reset() => phase = Phase.Idle;

        /// <summary>Tip above the head by <see cref="OverheadMargin"/> and not below the blade base. Pure.</summary>
        public static bool IsOverhead(float headY, float baseY, float tipY) => tipY >= headY + OverheadMargin && tipY >= baseY;

        /// <summary>One tick. <paramref name="downSpeed"/> = real m/s of the blade moving down (0 when rising).</summary>
        public Result Tick(float now, bool overhead, float downSpeed, float cooldownScale)
        {
            switch (phase)
            {
                case Phase.Idle:
                    if (overhead && now >= readyAt) { phase = Phase.Charging; phaseStart = now; peakDown = 0f; }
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
                readyAt = now + Cooldown * cooldownScale;
                return Result.Fired;
            }
            if (overhead) { phase = Phase.Ready; return Result.None; } // raised again: keep waiting
            if (now - phaseStart > DownswingWindow) { phase = Phase.Idle; return Result.WindowExpired; }
            return Result.None;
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
    /// main hand: blade overhead 0.5 s (haptic ramp), then a fast downswing fires one <c>SphereCastNonAlloc</c> (r 0.4, 6 m)
    /// dealing 60% of the swing's damage to each enemy along it. No trigger.
    /// </summary>
    public class ChargedSlashController : MonoBehaviour
    {
        private const int MaxHits = 8;
        private const float RampPulseInterval = 0.05f;

        private readonly ChargeLogic logic = new ChargeLogic();
        private static readonly RaycastHit[] hits = new RaycastHit[MaxHits];
        private readonly Health[] struck = new Health[MaxHits];
        private PlayerCombatModifiers mods;
        private KatanaHolster holster;
        private BladeDamager blade;
        private float nextPulse;
        private bool cooldownLogged;

        private void OnEnable()
        {
            ArtSlots.Register(ArtId.ChargedSlash, () => { }); // P10-03: no trigger activation; registration keeps ArtSlots/panel code happy
            ArtSlots.RegisterCooldown(ArtId.ChargedSlash, () => logic.ReadyIn(Time.unscaledTime));
        }

        private void OnDisable() { ArtSlots.Unregister(ArtId.ChargedSlash); logic.Reset(); }

        private void Update()
        {
            float now = Time.unscaledTime;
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

            switch (logic.Tick(now, overhead, down, SkillRig.CooldownScale(mods)))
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
            if (blade == null && holster != null && holster.Sword != null)
                blade = holster.Sword.GetComponentInChildren<BladeDamager>(true);
            return blade != null && VRRig.Instance != null;
        }

        private void Fire()
        {
            blade.WorldEndpoints(out Vector3 bladeBase, out Vector3 tip);
            Transform head = VRRig.Instance != null && VRRig.Instance.Head != null ? VRRig.Instance.Head : transform;
            Vector3 dir = ChargeLogic.SlashDirection(head.forward, tip - bladeBase, blade.Velocity);
            float dmg = ChargeLogic.DamageFraction * blade.SwingDamageNow();
            Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 1f, 0.15f);
            EventBus.Publish(new SkillVfx(SkillVfx.ChargedSlash, tip, dir));
            EventBus.Publish(new AbilityActivated(ArtId.ChargedSlash)); // like every other Art: the panel cast flow listens
            if (dmg <= 0f) return;

            int n = Physics.SphereCastNonAlloc(tip, ChargeLogic.Radius, dir, hits, ChargeLogic.Range, ~0, QueryTriggerInteraction.Collide);
            int count = 0;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i].collider.GetComponentInParent<Health>();
                if (h == null || !h.IsAlive || h.transform.root == transform.root || Contains(count, h)) continue;
                struck[count++] = h;
                Vector3 point = hits[i].distance > 0f ? hits[i].point : h.transform.position;
                h.ApplyDamage(new DamageInfo(dmg, point, dir, transform.root.gameObject, DamageType.Melee, blade.Speed));
                EventBus.Publish(new SwordImpact(point, blade.Speed, h.gameObject, blade.Velocity));
            }
            System.Array.Clear(struck, 0, count);
        }

        private bool Contains(int count, Health h)
        {
            for (int i = 0; i < count; i++) if (struck[i] == h) return true;
            return false;
        }
    }
}
