using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P13-09 Bone Caller (A18.6, Bone Canyon). A staff caster (fixed Staff kit: it kites and casts) that, while it has no living raised
    /// enemy, picks the nearest fallen regular within <see cref="RaiseRadius"/> whose body is still on the floor, raises both
    /// arms for <see cref="ChannelSeconds"/> (the tell: kill or stagger it to stop the raise), then revives that body in place
    /// at <see cref="HealthFraction"/> of its health. One raised enemy at a time, never a boss or another caller, and never past
    /// the concurrency cap (A18.6: raised ones count). The arena re-counts the body through <see cref="Raised"/>.
    /// </summary>
    public class BoneCaller : Enemy
    {
        public const float RaiseRadius = 8f, ChannelSeconds = 1.5f, HealthFraction = 0.5f, ScanSeconds = 0.25f;
        private static readonly Vector3 RaiseEuler = new Vector3(-150f, 0f, 20f); // weapon arm straight up
        /// <summary>A body was revived: the arena counts it alive again (its activation Died handler still balances the next death).</summary>
        public static event System.Action<Health> Raised;

        private Enemy raising, raised;
        private float raiseAt, nextScan;
        private bool orbSent;
        /// <summary>Beta B4: with a staff the raise replaces an attack: one orb leaves this long before the body stands up.</summary>
        public const float OrbBeforeRaise = 0.4f;
        private bool Casts => WeaponKit != null && WeaponKit.ranged;

        internal bool Channeling => raising != null;
        internal override bool HoldsShot => base.HoldsShot || (raising != null && !orbSent);

        /// <summary>Pure: may a body be raised now?</summary>
        public static bool CanRaise(bool bodyDead, bool bodyOnFloor, bool isBoss, bool isCaller, float sqrDistance, int aliveEnemies) =>
            bodyDead && bodyOnFloor && !isBoss && !isCaller && sqrDistance <= RaiseRadius * RaiseRadius
            && aliveEnemies < RunScaling.MaxConcurrentEnemies;

        protected override void Update()
        {
            base.Update();
            if (state == State.Dead || state == State.Stagger) { raising = null; return; } // killing or staggering it stops the raise
            if (raising != null) { if (Time.time >= raiseAt) FinishRaise(); return; }
            if (Time.time < nextScan || (raised != null && raised.GetComponent<Health>().IsAlive)) return;
            if (Casts && state != State.Chase) return; // never in the middle of a cast
            nextScan = Time.time + ScanSeconds;
            raising = PickBody();
            if (raising == null) return;
            raiseAt = Time.time + ChannelSeconds;
            EndMove();
            orbSent = !Casts || !TakeSlot(Strikes.Patterns[0].strikes[0]); // too many shooting already: this raise comes without its orb
        }

        protected override void OnChaseTick()
        {
            if (raising == null || !Casts) { base.OnChaseTick(); return; }
            chaseSpeed = 0f; // stands still with the arms up
            if (orbSent || Time.time < raiseAt - OrbBeforeRaise) return;
            orbSent = true;
            Strike s = Strikes.Patterns[0].strikes[0]; // the rolled patterns come before the jab
            s.shots = 1;
            FireStrike(s);
            nextAttackTime = Mathf.Max(nextAttackTime, Time.time + NextCooldown() * (1f + s.reload));
        }

        protected override void BeforeStateTick()
        {
            base.BeforeStateTick();
            if (raising != null && (state == State.Idle || state == State.Chase)) PoseWeapon(restEuler, RaiseEuler, 1f);
        }

        public override bool IsPosingWeapon => base.IsPosingWeapon || raising != null;

        private Enemy PickBody()
        {
            int alive = 0;
            foreach (var h in Health.Active) if (h.IsAlive && h.GetComponent<Enemy>() != null) alive++;
            Enemy best = null;
            float bestSqr = float.MaxValue;
            foreach (var h in Health.Active)
            {
                if (!h.TryGetComponent(out Enemy e) || e.Definition == null || e.Skewered) continue; // a destroyed runtime clone cannot be raised
                float sqr = (e.transform.position - transform.position).sqrMagnitude;
                if (sqr >= bestSqr || !CanRaise(!h.IsAlive, h.gameObject.activeInHierarchy, e.Definition.isBoss, e is BoneCaller, sqr, alive)) continue;
                if (e.CorpseLeft < ChannelSeconds + 0.1f) continue; // it would be gone before the raise ends
                best = e; bestSqr = sqr;
            }
            return best;
        }

        private void FinishRaise()
        {
            Enemy body = raising;
            raising = null;
            Health hp = body != null ? body.GetComponent<Health>() : null;
            if (hp == null || hp.IsAlive || !body.gameObject.activeInHierarchy || body.Definition == null) return;
            Vector3 p = body.transform.position;
            p.y = transform.position.y; // a sinking corpse stands back up on the floor
            body.Respawn(p);
            hp.Configure(body.Definition.maxHealth * HealthFraction);
            raised = body;
            Raised?.Invoke(hp);
        }

        public override void Respawn(Vector3 position)
        {
            base.Respawn(position);
            raising = raised = null;
        }
    }
}
