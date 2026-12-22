using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P13-13 The Broker (A18.5, Velorum's boss). Phase 1 keeps his distance and shoots (bat the bolts back); at the phase swap he
    /// drops the gun and closes in with <see cref="meleeKit"/>, attached hidden at spawn.
    /// </summary>
    public class BrokerEnemy : Enemy
    {
        /// <summary>A volley is three bolts, so one bolt hits for half a boss blow.</summary>
        public const float BoltDamage = 0.5f;

        [SerializeField] private EnemyWeaponDefinition meleeKit;
        private Transform melee;

        protected override float AttackDamage => WeaponKit == meleeKit ? base.AttackDamage : base.AttackDamage * BoltDamage;

        protected override void Awake()
        {
            melee = StowWeapon(meleeKit); // before base: it caches the blade renderer
            base.Awake();
        }

        internal override bool AdvancePhase()
        {
            if (!base.AdvancePhase()) return false;
            if (WeaponKit != meleeKit) DrawWeapon(meleeKit, melee);
            return true;
        }
    }
}
