using System;
using UnityEngine;

namespace Ronin7.Combat
{
    /// <summary>P10-04a: the one place a player-targeted hit asks "does a guard eat this?". Single slot, null when no
    /// guard is up, so the cost is one null check per melee landing / bolt hit (no searches). Set by the Spirit Blade
    /// controller; called from <c>MeleeAttacker.LandHit</c> and <c>Projectile.TryHit</c>.</summary>
    public static class IncomingGuard
    {
        /// <summary>(attacker, point) -> true if the hit was blocked. The owner clears it when its guard ends.</summary>
        public static Func<GameObject, Vector3, bool> Handler;

        /// <summary>(attacker) -> true if a raised shield stops a red (dodge-only) strike. Set by the shield's controller.</summary>
        public static Func<GameObject, bool> RedShield;

        /// <summary>Unparryable strikes (Juggernaut slam, EW_Club) get past every guard but a raised shield (user 2026-12-21).</summary>
        public static bool TryBlock(GameObject attacker, Vector3 point, bool unparryable) =>
            unparryable ? RedShield != null && RedShield(attacker) : Handler != null && Handler(attacker, point);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReload() { Handler = null; RedShield = null; }
    }
}
