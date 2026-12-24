using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;
using UnityEngine.XR;

namespace Ronin7.Player
{
    /// <summary>P4-04 S8 Element Imbue (pure): while armed, sweep the empty off hand along the blade from base to
    /// tip within <see cref="SweepSeconds"/> to imbue it for <see cref="Duration"/> s, then <see cref="Cooldown"/> s
    /// after the buff ends (A16.5).</summary>
    public class ImbueLogic
    {
        public const float SweepSeconds = 0.5f, Duration = 8f, Cooldown = 15f, NearDistance = 0.15f, BaseEnd = 0.25f, TipStart = 0.85f;

        private float baseTouch = -1f;
        private float until = -1f, readyAt = float.NegativeInfinity, cdScale = 1f; // until: game time; readyAt: unscaled time

        /// <summary>Seconds until castable (<paramref name="now"/> unscaled): the full cooldown while the buff runs.</summary>
        public float ReadyIn(float now) => float.IsPositiveInfinity(readyAt) ? Cooldown * cdScale : Mathf.Max(0f, readyAt - now - SkillCooldown.Credit);

        /// <summary>Where <paramref name="p"/> projects onto the blade (0 = base, 1 = tip) and its distance to it.</summary>
        public static float Along(Vector3 p, Vector3 bladeBase, Vector3 tip, out float distance)
        {
            Vector3 ab = tip - bladeBase;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - bladeBase, ab) / ab.sqrMagnitude) : 0f;
            distance = Vector3.Distance(p, bladeBase + ab * t);
            return t;
        }

        /// <summary>One sample of the sweep. True when the hand reaches the tip after touching the base in time.</summary>
        public bool Tick(float along, float distance, bool armed, float now)
        {
            if (!armed) { baseTouch = -1f; return false; }
            if (distance > NearDistance) return false;
            if (along <= BaseEnd) { baseTouch = now; return false; }
            if (along < TipStart || baseTouch < 0f || now - baseTouch > SweepSeconds) return false;
            baseTouch = -1f;
            return true;
        }

        /// <summary>Start the buff; <paramref name="gameNow"/> is game time (slow-mo stretches the buff).</summary>
        public void Begin(float gameNow, float cooldownScale = 1f) { until = gameNow + Duration; cdScale = cooldownScale; readyAt = float.PositiveInfinity; }

        public bool Active(float now) => until >= 0f && now < until;

        /// <summary>True on the first call after the imbue ran out (game time); the cooldown then counts from <paramref name="unscaledNow"/>.</summary>
        public bool Expired(float now, float unscaledNow = 0f)
        {
            if (until < 0f || now < until) return false;
            until = -1f;
            readyAt = unscaledNow + Cooldown * cdScale + SkillCooldown.Credit;
            return true;
        }

        /// <summary>The element to imbue: the only one owned, or (both owned) the one not used last time.</summary>
        public static ImbueElement Pick(ImbueElement owned, ImbueElement last)
        {
            bool bleed = (owned & ImbueElement.Bleed) != 0, storm = (owned & ImbueElement.Storm) != 0;
            if (bleed && storm) return last == ImbueElement.Bleed ? ImbueElement.Storm : ImbueElement.Bleed;
            return bleed ? ImbueElement.Bleed : storm ? ImbueElement.Storm : ImbueElement.None;
        }
    }

    /// <summary>
    /// P4-04 S8 Element Imbue (Off-hand Art <see cref="ArtId.ElementImbue"/>). Sets
    /// <see cref="PlayerCombatModifiers.Imbued"/> (doubling <see cref="PlayerCombatModifiers.ProcRateScale"/>
    /// for the P4-05 procs) and tints the sword's rim through <see cref="RendererTint"/> (MPB, no point light,
    /// no new material). Needs an owned element (<see cref="PlayerCombatModifiers.OwnedElements"/>, set by
    /// P4-05's Bleed/Storm boons); with none the sweep only gives a short "no" tick.
    /// </summary>
    public class ElementImbueController : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color BleedRim = new Color(2.5f, 0.15f, 0.1f), StormRim = new Color(0.3f, 0.9f, 2.5f);

        private readonly ImbueLogic logic = new ImbueLogic();
        private PlayerCombatModifiers mods;
        private KatanaHolster holster;
        private BladeDamager blade;
        private Grabbable boundSword; // the holster sword blade/swordRenderers were read from (RunDirector swaps it after load)
        private Renderer[] swordRenderers;
        private ImbueElement last;
        private bool wasArmed, fired, handBusy, onCooldown, noElement, touchedBase;

        private void OnEnable()
        {
            ArtSlots.RegisterCooldown(ArtId.ElementImbue, () => logic.ReadyIn(Time.unscaledTime));
        }

        private void OnDisable()
        {
            if (logic.Active(TimeScaleArbiter.PlayerTime) || (mods != null && mods.Imbued != ImbueElement.None)) Clear();
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (logic.Expired(TimeScaleArbiter.PlayerTime, now)) Clear();
            if (ArtSlots.Armed != ArtId.ElementImbue || ArtSlots.Blocked)
            {
                if (wasArmed && !fired)
                    Debug.Log($"[Arts] {ArtId.ElementImbue} failed: " + (handBusy ? "off hand not empty"
                        : onCooldown ? $"on cooldown {logic.ReadyIn(now):0.0}s"
                        : noElement ? "no element owned"
                        : touchedBase ? $"sweep did not reach the tip within {ImbueLogic.SweepSeconds}s"
                        : "off hand never touched the blade base"));
                wasArmed = false;
                logic.Tick(0f, 0f, false, now);
                return;
            }
            if (!wasArmed) { wasArmed = true; fired = false; handBusy = onCooldown = noElement = touchedBase = false; }
            if (fired || !Resolve()) return;
            var rig = VRRig.Instance;
            Transform offHand = rig != null ? HandednessRig.OffHand(rig, GameSettings.Active.LeftHanded) : null;
            if (offHand == null) return;
            var grabber = offHand.GetComponent<Grabber>();
            if (grabber != null && grabber.Held != null) { handBusy = true; return; }
            if (logic.ReadyIn(now) > 0f) { onCooldown = true; return; }
            blade.WorldEndpoints(out Vector3 bladeBase, out Vector3 tip);
            float along = ImbueLogic.Along(offHand.position, bladeBase, tip, out float dist);
            if (dist <= ImbueLogic.NearDistance && along <= ImbueLogic.BaseEnd) touchedBase = true;
            if (!logic.Tick(along, dist, true, now)) return;

            ImbueElement element = ImbueLogic.Pick(mods.OwnedElements, last);
            if (element == ImbueElement.None) { noElement = true; Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 0.15f, 0.03f); return; }
            last = element;
            mods.Imbued = element;
            logic.Begin(TimeScaleArbiter.PlayerTime, SkillRig.CastCooldownScale(mods));
            fired = true;
            Color rim = element == ImbueElement.Bleed ? BleedRim : StormRim;
            for (int i = 0; i < swordRenderers.Length; i++)
            {
                var r = swordRenderers[i];
                if (r == null) continue;
                var m = r.sharedMaterial;
                Color baseColor = m != null && m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
                RendererTint.Apply(r, baseColor, rim);
            }
            Haptics.Pulse(HandednessRig.OffHand(GameSettings.Active.LeftHanded), 0.8f, 0.1f);
            Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 0.8f, 0.1f);
            EventBus.Publish(new AbilityActivated(ArtId.ElementImbue));
        }

        private bool Resolve()
        {
            if (mods == null) mods = GetComponentInParent<PlayerCombatModifiers>();
            if (holster == null) holster = GetComponentInParent<KatanaHolster>();
            if (holster != null && holster.Sword != null && (blade == null || boundSword != holster.Sword))
            {
                boundSword = holster.Sword;
                blade = boundSword.GetComponentInChildren<BladeDamager>(true);
                swordRenderers = boundSword.GetComponentsInChildren<Renderer>(true); // once per sword
            }
            return mods != null && blade != null;
        }

        private void Clear()
        {
            if (mods != null) mods.Imbued = ImbueElement.None;
            if (swordRenderers == null) return;
            for (int i = 0; i < swordRenderers.Length; i++)
                if (swordRenderers[i] != null) swordRenderers[i].SetPropertyBlock(null);
        }
    }
}
