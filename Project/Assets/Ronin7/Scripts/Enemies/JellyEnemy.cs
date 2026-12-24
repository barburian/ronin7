using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// B6-10 Void Jelly: a floating shooter whose attacks (orb ring, fan of three) come from its meshless kit. Core and tendril lines
    /// brighten while a shot charges and go dark once it is out: that is the Recovery weakness window. It never shoots at a player inside
    /// <see cref="ZapRadius"/>: there it hangs still and zaps everything in the ring it shows on the floor.
    /// </summary>
    public class JellyEnemy : RangedEnemy
    {
        private const float ChargedGlow = 3.5f, DarkGlow = 0.04f, RelightSeconds = 0.35f, FallDepth = 0.55f;
        private Color restGlow;
        private float glow = 1f, fallen, fallSpeed;

        /// <summary>Reach (m, head to body, flat). Starts, ring and hit all use it.</summary>
        public const float ZapRadius = 1.8f;
        /// <summary>Seconds after the weak window before it may zap again.</summary>
        internal const float ZapCooldown = 0.7f;
        internal const float MaxZapDamage = 24f;
        private const float CloseShotDelay = 0.4f; // it does not shoot the moment the player steps out
        /// <summary>The windup is long enough to walk out from its middle on Hard (VoidJellyTests).</summary>
        internal static readonly Strike Zap = new Strike
        { direction = StrikeDirection.Aim, windup = 1.4f, active = 1f, recovery = 1f, reload = 0.8f, unparryable = true, aoeRadius = ZapRadius };
        private bool zapNext, discharged;
        private float nextZap;
        private LineRenderer ring;

        protected override void Awake()
        {
            base.Awake();
            restGlow = BodyRenderer.sharedMaterial.GetColor("_EmissionColor");
        }

        /// <summary>Pure: glow as a multiple of the resting one. Reduce Flashes keeps the charge steady; the dark window stays, it is no flash.</summary>
        internal static float GlowFor(PosePhase phase, float seconds, float length, bool reduceFlashes) => phase switch
        {
            PosePhase.Windup => reduceFlashes ? 1f : Mathf.Lerp(1f, ChargedGlow, Mathf.Pow(Mathf.Clamp01(seconds / length), 1.5f)),
            PosePhase.Strike => reduceFlashes ? 1f : ChargedGlow,
            PosePhase.Recover => Mathf.Lerp(DarkGlow, 1f, Mathf.InverseLerp(length - RelightSeconds, length, seconds)),
            PosePhase.Stagger => DarkGlow,
            _ => 1f,
        };

        internal bool Zapping => (state == State.Windup || state == State.Active) && CurrentStrike.aoeRadius > 0f;
        /// <summary>0..1 through the zap's warning, -1 without one.</summary>
        internal float ZapCharge => !Zapping || discharged ? -1f : state == State.Active ? 1f : Mathf.Clamp01(timer / CurrentTelegraph);
        /// <summary>From the discharge to the start of the weak window.</summary>
        internal bool Discharging => Zapping && discharged;

        protected override bool HasEyes => false; // no face: they hung in the air above the bell
        protected internal override Strike NextStrike() => zapNext ? Zap : base.NextStrike();
        protected override float AttackDamage => Zapping ? Mathf.Min(MaxZapDamage, base.AttackDamage) : base.AttackDamage;

        private bool HeadInRing()
        {
            var cam = Camera.main;
            return ShotRules.InBlast(transform.position, cam != null ? cam.transform.position : target.transform.position, ZapRadius); // the head: the rig root can be metres off
        }

        private static bool AnyZapping()
        {
            for (int i = 0; i < Health.Active.Count; i++)
                if (Health.Active[i].TryGetComponent(out JellyEnemy j) && j.Zapping) return true;
            return false;
        }

        protected override void BeforeStateTick()
        {
            base.BeforeStateTick();
            bool shooting = (state == State.Windup || state == State.Active) && CurrentStrike.Ranged; // nothing has left yet: its shots go at the end of Active
            if ((!shooting && state != State.Chase) || !HeadInRing()) return;
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + CloseShotDelay);
            if (Time.time >= nextZap && !AnyZapping()) BeginZap();
            else if (shooting) Enter(State.Chase);
        }

        private void BeginZap()
        {
            zapNext = true;
            BeginAttack();
            zapNext = discharged = false;
            Hover(Vector3.zero);
            nextZap = Time.time + CurrentTelegraph + ActiveTime + StrikeRecover + ZapCooldown; // also after a cancelled one
        }

        /// <summary>Asked once, when the strike lands: that is the discharge.</summary>
        protected override bool IsInLandHitRange()
        {
            if (!Zapping) return base.IsInLandHitRange();
            discharged = true;
            EventBus.Publish(new BoltFired(SwingTrackPoint.position, false, BulletShape.Charged));
            return HeadInRing();
        }

        protected override void OnActiveEnd()
        {
            base.OnActiveEnd();
            if (!CurrentStrike.Ranged) nextAttackTime += ReloadTime;
        }

        private void TickRing()
        {
            float charge = ZapCharge;
            if (ring == null)
            {
                if (charge < 0f) return;
                ring = Projectile.NewRing(transform, Resources.Load<Material>("Vfx/BoltTrail"), DodgeEyes.DodgeColor);
            }
            ring.enabled = charge >= 0f;
            if (!ring.enabled) return;
            ring.widthMultiplier = Projectile.RingWidth(charge);
            Projectile.PlaceRing(ring, new Vector3(transform.position.x, GroundY, transform.position.z), ZapRadius); // every frame: the body still glides and leans
        }

        protected override float ToppleDegrees => -15f; // a full topple swung the floating bell through the player

        protected override void Update()
        {
            base.Update();
            TickRing();
            if (state != State.Dead) { fallen = fallSpeed = 0f; return; }
            fallSpeed += 9.8f * Time.deltaTime; // drops until its tendrils touch the floor
            float step = Mathf.Min(fallSpeed * Time.deltaTime, FallDepth - fallen);
            fallen += step;
            transform.position += Vector3.down * step;
        }

        protected override void TickMarkers()
        {
            base.TickMarkers();
            if (state == State.Recover) Hover(Vector3.zero); // hangs still while it is weak
            float want = GlowFor(Phase, timer, state == State.Recover ? StrikeRecover : CurrentTelegraph, GameSettings.Active.ReduceFlashes);
            want = Mathf.MoveTowards(glow, want, Time.deltaTime * 25f); // no hard cut from full to dark
            if (want == glow) return;
            glow = want;
            RendererTint.Glow(BodyRenderer, restGlow * glow);
        }
    }
}
