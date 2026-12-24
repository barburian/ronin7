using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Player;
using UnityEngine;

namespace Ronin7.Flow
{
    /// <summary>
    /// Bridges combat EventBus events into <see cref="CampaignStats"/> (enemy-defeat counter; the
    /// roguelike run summary reads it). Presence-in-scene is the switch — drop one instance anywhere
    /// persistent (e.g. alongside <see cref="GameFlowManager"/>).
    ///
    /// Player-death exclusion mirrors <see cref="GameFlowManager.OnEntityDied"/>'s own test:
    /// <c>EntityDied</c> fires for both the on-foot player rig and enemies through the same Health
    /// component, so a death only counts as an enemy kill when it is NOT the VRRig instance.
    /// </summary>
    public class CampaignStatsTracker : MonoBehaviour
    {
        private void OnEnable() => EventBus.Subscribe<EntityDied>(OnEntityDied);

        private void OnDisable() => EventBus.Unsubscribe<EntityDied>(OnEntityDied);

        private void OnEntityDied(EntityDied evt)
        {
            if (VRRig.Instance != null && evt.Entity == VRRig.Instance.gameObject) return;
            // NPC-vs-NPC kills are not player feats: a gang-war brawler downing its rival, hive
            // friendly fire, or an enemy killing a protected NPC must not advance career defeats (the player can just stand and watch Ch10's tier-4 brawl). The killer
            // is the lethal DamageInfo's Source; combatant sources carry MeleeAttacker (enemies,
            // dummies) or FactionCombatant. Same string-GetComponent decoupling idiom as above.
            if (KilledByCombatant(evt)) return;
            CampaignStats.RecordEnemyDefeated();
        }

        internal static bool KilledByCombatant(EntityDied evt) => evt.Killer != null &&
            (evt.Killer.GetComponent("MeleeAttacker") != null || evt.Killer.GetComponent("FactionCombatant") != null);
    }
}
