using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P13-13 The Broker (A18.5, Velorum's boss). Phase 1 keeps his distance and shoots (bat the bolts back); at the phase swap he
    /// closes in with <see cref="meleeKit"/>, attached hidden at spawn.
    /// Beta B4: a player who keeps away in phase 2 sees the gun again: one volley of that phase's own pattern
    /// (<see cref="EnemyDefinition.styles"/>), then he closes in again.
    /// </summary>
    public class BrokerEnemy : Enemy
    {
        /// <summary>A volley is three bolts, so one bolt hits for half a boss blow.</summary>
        public const float BoltDamage = 0.5f;

        [SerializeField] private EnemyWeaponDefinition meleeKit;
        private Transform melee, gun;
        private EnemyWeaponDefinition gunKit;
        private float nextVolley;
        private bool volleyDone;
        public const float VolleyFrom = 4f, VolleyEvery = 6f, HolsterWithin = 3f;

        protected override float AttackDamage => WeaponKit == meleeKit ? base.AttackDamage : base.AttackDamage * BoltDamage;

        protected override void Awake()
        {
            melee = StowWeapon(meleeKit); // before base: it caches the blade renderer
            base.Awake();
        }

        internal override bool AdvancePhase()
        {
            if (!base.AdvancePhase()) return false;
            if (WeaponKit != meleeKit)
            {
                gunKit = WeaponKit;
                gun = bladeTip.parent;
                DrawWeapon(meleeKit, melee);
                nextVolley = Time.time + VolleyEvery; // he comes closer first
            }
            return true;
        }

        /// <summary>Pure: which weapon he holds in phase 2.</summary>
        internal static bool HoldsGun(bool holds, bool volleyDone, float distance, bool due) =>
            holds ? !volleyDone && distance >= HolsterWithin : due && distance > VolleyFrom;

        protected override void OnChaseTick()
        {
            if (gun != null)
            {
                Vector3 to = target.transform.position - transform.position;
                to.y = 0f;
                bool holds = WeaponKit == gunKit, due = Time.time >= nextVolley && Time.time >= nextAttackTime && !Cover.Between(transform.position, target.transform.position);
                bool want = HoldsGun(holds, volleyDone, to.magnitude, due);
                if (want != holds) { DrawWeapon(want ? gunKit : meleeKit, want ? gun : melee); volleyDone = false; }
            }
            base.OnChaseTick();
        }

        protected override void OnActiveEnd()
        {
            base.OnActiveEnd();
            if (gun == null || WeaponKit != gunKit) return;
            volleyDone = true;
            nextVolley = Time.time + VolleyEvery;
        }
    }
}
