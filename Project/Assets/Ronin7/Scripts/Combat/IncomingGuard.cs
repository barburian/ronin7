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

        /// <summary>Unparryable strikes (Juggernaut slam, EW_Club) are never blocked.</summary>
        public static bool TryBlock(GameObject attacker, Vector3 point, bool unparryable) =>
            !unparryable && Handler != null && Handler(attacker, point);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReload() => Handler = null;
    }
}
