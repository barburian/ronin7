using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>P10-04c Rapid Lash (pure): while armed, two whip cracks within <see cref="Window"/> s (real time) cast it. The
    /// whip's crack cooldown then drops to <see cref="CrackCooldown"/> s for <see cref="Duration"/> s (game time); the
    /// <see cref="Cooldown"/> s skill cooldown counts in real time from the buff's end (Element Imbue's ruling).</summary>
    public class RapidLashLogic
    {
        // first guesses, tune on headset
        public const float Window = 1.0f, Duration = 5f, Cooldown = 20f, CrackCooldown = 0.2f;

        private float firstCrack = float.NegativeInfinity, until = -1f, readyAt = float.NegativeInfinity, cdScale = 1f;

        public int Cracks { get; private set; }

        public float ReadyIn(float now) => float.IsPositiveInfinity(readyAt) ? Cooldown * cdScale : Mathf.Max(0f, readyAt - now);

        /// <summary>A crack landed (unscaled <paramref name="now"/>). True on the second one inside the window while armed and ready.</summary>
        public bool OnCrack(float now, bool armed)
        {
            if (!armed || ReadyIn(now) > 0f) { Cracks = 0; return false; }
            if (Cracks > 0 && now - firstCrack <= Window) { Cracks = 0; return true; }
            firstCrack = now; Cracks = 1;
            return false;
        }

        public void Reset() { Cracks = 0; }

        /// <summary>Start the buff; <paramref name="gameNow"/> is game time.</summary>
        public void Begin(float gameNow, float cooldownScale = 1f) { until = gameNow + Duration; cdScale = cooldownScale; readyAt = float.PositiveInfinity; }

        public bool Active(float gameNow) => until >= 0f && gameNow < until;

        /// <summary>True on the first call after the buff ran out; the cooldown then counts from <paramref name="unscaledNow"/>.</summary>
        public bool Expired(float gameNow, float unscaledNow)
        {
            if (until < 0f || gameNow < until) return false;
            until = -1f;
            readyAt = unscaledNow + Cooldown * cdScale;
            return true;
        }
    }

    /// <summary>P10-04c Rapid Lash (<see cref="ArtId.RapidLash"/>): two whip cracks while armed drop the whip's crack cooldown for a few seconds.
    /// Reads <see cref="WhipController.CrackLanded"/>; no player movement, no camera effect.</summary>
    public class RapidLashController : MonoBehaviour
    {
        private readonly RapidLashLogic logic = new RapidLashLogic();
        private PlayerCombatModifiers mods;
        private bool wasArmed, fired;

        private void OnEnable()
        {
            ArtSlots.RegisterCooldown(ArtId.RapidLash, () => logic.ReadyIn(Time.unscaledTime));
            WhipController.CrackLanded += OnCrack;
        }

        private void OnDisable()
        {
            WhipController.CrackLanded -= OnCrack;
            wasArmed = false;
            WhipController.CrackCooldownOverride = -1f;
        }

        private void OnCrack()
        {
            bool armed = ArtSlots.Armed == ArtId.RapidLash && !ArtSlots.Blocked;
            if (!logic.OnCrack(Time.unscaledTime, armed)) return;
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            logic.Begin(Time.time, SkillRig.CooldownScale(mods));
            WhipController.CrackCooldownOverride = RapidLashLogic.CrackCooldown;
            fired = true;
            EventBus.Publish(new AbilityActivated(ArtId.RapidLash));
        }

        private void Update()
        {
            if (logic.Expired(Time.time, Time.unscaledTime)) WhipController.CrackCooldownOverride = -1f;
            bool armed = ArtSlots.Armed == ArtId.RapidLash && !ArtSlots.Blocked;
            if (armed)
            {
                if (!wasArmed) { wasArmed = true; fired = false; logic.Reset(); }
                return;
            }
            if (wasArmed && !fired)
            {
                float now = Time.unscaledTime;
                Debug.Log($"[Arts] {ArtId.RapidLash} failed: " + (logic.ReadyIn(now) > 0f ? $"on cooldown {logic.ReadyIn(now):0.0}s"
                    : logic.Cracks == 1 ? $"only one crack, second not within {RapidLashLogic.Window}s"
                    : "no whip crack landed (whip must be held and hit an enemy at crack speed)"));
            }
            wasArmed = false;
            logic.Reset();
        }
    }
}
