using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P3-05 ranged gunner (Hunter_Drone). Reuses Enemy's Windup/Active/Recover machine: the Windup is the
    /// charge telegraph and the bolt leaves at the end of Active through the shared <see cref="Enemy.FireProjectile"/>
    /// path (P8-02c). No melee hit or parry. Kites to <see cref="KiteMin"/>..<see cref="KiteMax"/> metres.
    /// The bolt is reflectable (see Projectile).
    /// </summary>
    public class RangedEnemy : Enemy
    {
        public new const float KiteMin = Enemy.KiteMin, KiteMax = Enemy.KiteMax;
        private static readonly Strike Bolt = new Strike
        {
            direction = StrikeDirection.Overhead, windup = 1f, active = 1f, recovery = 1f, boltSpeed = 4f, boltRadius = 0.15f,
        };

        // N0-3: the shot grows at the nose during the warning and leaves from there. The hull goes dark meanwhile: orange like the
        // other warnings, it hid the gold shot in front of it.
        private const float NoseLength = 0.16f;
        private static readonly Color ChargingHull = new Color(0.25f, 0.26f, 0.3f);
        private Transform nose;
        private Renderer charge;
        protected override Color StrikeColor => charge != null ? ChargingHull : base.StrikeColor;
        protected override Vector3 Muzzle => charge != null ? charge.transform.position : base.Muzzle;

        // The spawn table gives the Hunter Drone claws: only a kit that shoots takes the place of its own gun.
        private bool KitShoots => WeaponKit != null && WeaponKit.ranged;

        protected override void Awake()
        {
            base.Awake();
            if (KitShoots) return;
            foreach (Transform t in GetComponentsInChildren<Transform>()) if (t.name == EnemyWeaponDefinition.MainSocket) nose = t;
            if (nose == null) return;
            var go = new GameObject("Charge", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(nose, false);
            go.transform.position = nose.position + transform.forward * NoseLength;
            go.GetComponent<MeshFilter>().sharedMesh = BulletModels.MeshFor(BulletShape.Orb);
            charge = go.GetComponent<Renderer>();
            charge.sharedMaterial = Resources.Load<Material>("Vfx/BoltOrb");
            charge.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            charge.enabled = false;
            RendererTint.Apply(charge, OpenColor);
        }

        protected override void TickMarkers()
        {
            base.TickMarkers();
            if (charge == null) return;
            charge.enabled = state == State.Windup || state == State.Active;
            if (!charge.enabled) return;
            float grown = Mathf.Lerp(0.25f, 1f, state == State.Active ? 1f : timer / CurrentTelegraph);
            charge.transform.localScale = Vector3.one * (Bolt.boltRadius * 2f * grown / nose.lossyScale.x);
        }

        protected override void OnDied()
        {
            if (charge != null) charge.enabled = false;
            base.OnDied();
        }

        protected internal override Strike NextStrike() => KitShoots ? base.NextStrike() : Bolt;
        protected override bool Shoots => true;

        protected override void OnChaseTick()
        {
            Vector3 to = target.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            // Step toward the middle of the band (away when too close); Hover eases it (P3-09).
            bool outOfBand = dist > KiteMax || dist < KiteMin;
            Hover(outOfBand ? to / Mathf.Max(dist, 1e-3f) * (dist > KiteMax ? 1f : -1f) : Vector3.zero);
            if (dist > KiteMax || Time.time < nextAttackTime) return;
            if (TakeSlot(NextStrike())) BeginAttack();
            else if (crowded && !outOfBand) // waits its turn on the move
            {
                if (strafeSide == 0f) strafeSide = Random.value < 0.5f ? -1f : 1f;
                Vector3 probe = transform.position + transform.right * strafeSide;
                if (ClampToArena(probe, ArenaHalfExtent) != probe) strafeSide = -strafeSide;
                Hover(transform.right * strafeSide);
            }
        }
    }
}
