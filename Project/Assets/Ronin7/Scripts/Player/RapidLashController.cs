using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>P10-04c Rapid Lash (pure): while armed, two fast snaps of the whip hand in the air (real hand speed) within <see cref="Window"/> s (real time) cast it. The
    /// whip's crack cooldown then drops to <see cref="CrackCooldown"/> s for <see cref="Duration"/> s (game time); the
    /// <see cref="Cooldown"/> s skill cooldown counts in real time from the buff's end (Element Imbue's ruling).</summary>
    public class RapidLashLogic
    {
        // first guesses, tune on headset
        public const float Window = 1.0f, Duration = 5f, Cooldown = 20f, CrackCooldown = 0.2f, SnapSpeed = 4f, RearmSpeed = 1.5f;

        private float firstCrack = float.NegativeInfinity, until = -1f, readyAt = float.NegativeInfinity, cdScale = 1f;
        private bool snapped;

        public int Cracks { get; private set; }

        public float ReadyIn(float now) => float.IsPositiveInfinity(readyAt) ? Cooldown * cdScale : Mathf.Max(0f, readyAt - now - SkillCooldown.Credit);

        /// <summary>Feed the main-hand real speed (m/s) every frame (unscaled <paramref name="now"/>). A snap is a peak above
        /// <see cref="SnapSpeed"/>; it re-arms only after speed drops below <see cref="RearmSpeed"/>. True on the second snap inside the window while armed and ready.</summary>
        public bool Tick(float speed, float now, bool armed)
        {
            if (!armed || ReadyIn(now) > 0f) { Cracks = 0; snapped = false; return false; }
            if (snapped) { if (speed < RearmSpeed) snapped = false; return false; }
            if (speed < SnapSpeed) return false;
            snapped = true;
            if (Cracks > 0 && now - firstCrack <= Window) { Cracks = 0; return true; }
            firstCrack = now; Cracks = 1;
            return false;
        }

        public void Reset() { Cracks = 0; snapped = false; }

        /// <summary>Start the buff; <paramref name="gameNow"/> is game time.</summary>
        public void Begin(float gameNow, float cooldownScale = 1f) { until = gameNow + Duration; cdScale = cooldownScale; readyAt = float.PositiveInfinity; }

        public bool Active(float gameNow) => until >= 0f && gameNow < until;

        /// <summary>True on the first call after the buff ran out; the cooldown then counts from <paramref name="unscaledNow"/>.</summary>
        public bool Expired(float gameNow, float unscaledNow)
        {
            if (until < 0f || gameNow < until) return false;
            until = -1f;
            readyAt = unscaledNow + Cooldown * cdScale + SkillCooldown.Credit;
            return true;
        }
    }

    /// <summary>P10-04c Rapid Lash (<see cref="ArtId.RapidLash"/>): two air snaps of the whip hand while armed drop the whip's crack cooldown for a few seconds.
    /// Reads the main-hand velocity tracker; no player movement, no camera effect.</summary>
    public class RapidLashController : MonoBehaviour
    {
        private readonly RapidLashLogic logic = new RapidLashLogic();
        private PlayerCombatModifiers mods;
        private bool wasArmed, fired;
        private HandVelocityTracker hand;

        private void OnEnable()
        {
            ArtSlots.RegisterCooldown(ArtId.RapidLash, () => logic.ReadyIn(Time.unscaledTime));
        }

        private void OnDisable()
        {
            wasArmed = false;
            WhipController.CrackCooldownOverride = -1f;
        }

        private void Fire()
        {
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            logic.Begin(TimeScaleArbiter.PlayerTime, SkillRig.CastCooldownScale(mods));
            WhipController.CrackCooldownOverride = RapidLashLogic.CrackCooldown;
            fired = true;
            EventBus.Publish(new AbilityActivated(ArtId.RapidLash));
        }

        private void Update()
        {
            if (logic.Expired(TimeScaleArbiter.PlayerTime, Time.unscaledTime)) WhipController.CrackCooldownOverride = -1f;
            bool armed = ArtSlots.Armed == ArtId.RapidLash && !ArtSlots.Blocked;
            if (armed)
            {
                if (!wasArmed) { wasArmed = true; fired = false; logic.Reset(); }
                var main = VRRig.Instance != null ? HandednessRig.MainHand(VRRig.Instance, GameSettings.Active.LeftHanded) : null;
                if (main != null && (hand == null || hand.transform != main)) hand = main.GetComponent<HandVelocityTracker>();
                if (hand != null && logic.Tick(SkillRig.RealVelocity(hand).magnitude, Time.unscaledTime, true)) Fire();
                return;
            }
            if (wasArmed && !fired)
            {
                float now = Time.unscaledTime;
                Debug.Log($"[Arts] {ArtId.RapidLash} failed: " + (logic.ReadyIn(now) > 0f ? $"on cooldown {logic.ReadyIn(now):0.0}s"
                    : logic.Cracks == 1 ? $"only one snap, second not within {RapidLashLogic.Window}s"
                    : $"no snap above {RapidLashLogic.SnapSpeed} m/s (snap the whip hand twice, in the air is fine)"));
            }
            wasArmed = false;
            logic.Reset();
        }
    }
}
