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
            direction = StrikeDirection.Overhead, windup = 1f, active = 1f, recovery = 1f, boltSpeed = 4f, boltRadius = 0.12f,
        };

        protected internal override Strike NextStrike() => WeaponKit != null ? base.NextStrike() : Bolt;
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
