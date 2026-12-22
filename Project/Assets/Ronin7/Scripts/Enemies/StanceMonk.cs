using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P13-09 Stance Monk (A18.6, Iron Dojo). Between its own attacks it guards HIGH (weapon raised across the head and chest)
    /// or LOW (weapon held across the legs) and visibly switches every <see cref="SwitchMin"/>..<see cref="SwitchMax"/> s: the
    /// weapon drops to rest and comes back up in the other stance. A melee hit on the guarded half (above or below
    /// <see cref="WaistHeight"/>) is blocked (resisted clang, no damage); hit the open half. The guard drops while it attacks,
    /// recovers or staggers, so a parry or a punish lands anywhere. Reads by pose + sound, never colour.
    /// </summary>
    public class StanceMonk : Enemy
    {
        public const float SwitchMin = 1.6f, SwitchMax = 2.6f, WaistHeight = 0.95f;
        // MeleeAttacker pose space (x swing, y yaw, z roll): high = Duelist guard, low = the same blade lowered across the thighs.
        private static readonly Vector3 HighGuard = new Vector3(-60f, -40f, 60f), LowGuard = new Vector3(-10f, -40f, 60f);
        private const float GuardRaiseRate = 4f; // per second: ~0.25 s re-raise, so every switch reads

        private float guardT, nextSwitch;
        internal bool GuardHigh { get; private set; } = true;

        /// <summary>True while a hit on the guarded half would be blocked (Idle/Chase).</summary>
        internal bool Guarding => state == State.Idle || state == State.Chase;

        public override bool IsPosingWeapon => base.IsPosingWeapon || (Guarding && guardT > 0f);

        /// <summary>Pure: a hit <paramref name="hitHeight"/> m above the feet lands on the guarded half.</summary>
        public static bool Blocks(bool guardHigh, float hitHeight) => (hitHeight >= WaistHeight) == guardHigh;

        protected override float FilterDamage(DamageInfo info)
        {
            if (Guarding && info.Type == DamageType.Melee && Blocks(GuardHigh, info.Point.y - transform.position.y))
            {
                EventBus.Publish(new HitResisted(info.Point, gameObject)); // clang + spark + haptic: "blocked"
                return 0f;
            }
            return base.FilterDamage(info);
        }

        protected override void BeforeStateTick()
        {
            base.BeforeStateTick();
            if (!Guarding) { guardT = 0f; return; }
            if (Time.time >= nextSwitch)
            {
                if (nextSwitch > 0f) { GuardHigh = !GuardHigh; guardT = 0f; } // drop to rest, raise into the other stance
                nextSwitch = Time.time + Random.Range(SwitchMin, SwitchMax);
            }
            guardT = Mathf.MoveTowards(guardT, 1f, GuardRaiseRate * Time.deltaTime);
            PoseWeapon(restEuler, GuardHigh ? HighGuard : LowGuard, guardT);
        }

        /// <summary>Editor capture hook: hold the full guard in the given stance.</summary>
        public void HoldGuard(bool high) { GuardHigh = high; guardT = 1f; PoseWeapon(restEuler, high ? HighGuard : LowGuard, 1f); }

        public override void Respawn(Vector3 position)
        {
            base.Respawn(position);
            guardT = 0f;
            nextSwitch = 0f;
            GuardHigh = true;
        }
    }
}
