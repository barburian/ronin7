using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P13-13 Collector (A18.6, Velorum). A strike that hurts the player also takes up to <see cref="StealPerHit"/> of this run's
    /// Shards (holding at most <see cref="MaxHeld"/>), then it backs off <see cref="BackOffDistance"/> m and keeps away for a
    /// moment, rimmed magenta while it carries any. Any death (kill, status tick, arena failsafe) returns them all, before the
    /// room clears. If the run ends first they are lost with the rest of the run's Shards; a room left by quitting replays from
    /// the node-entry save, taken before the theft. Banked Echoes are never touched.
    /// </summary>
    public class CollectorEnemy : Enemy
    {
        public const int StealPerHit = 5, MaxHeld = 15; // a Combat room pays 10 + depth
        public const float BackOffDistance = 4f, BackOffSeconds = 1.1f, KeepAwaySeconds = 2f;
        public const string ReturnCue = "ShardsReturned";
        private static readonly Color CarryRim = new Color(1f, 0.15f, 0.8f) * 1.6f;

        private float hpBeforeHit = float.NegativeInfinity, awayUntil;
        private bool backOff;
        internal int Held { get; private set; }

        protected override Color EliteRim => Held > 0 ? CarryRim : base.EliteRim;

        /// <summary>Pure: Shards one hit takes: never more than the player has or it can still hold.</summary>
        public static int StealAmount(int shards, int held) =>
            Mathf.Max(0, Mathf.Min(StealPerHit, Mathf.Min(shards, MaxHeld - held)));

        internal void Steal()
        {
            int amount = StealAmount(RunState.Shards, Held);
            if (amount > 0 && RunState.TrySpendShards(amount)) Held += amount;
        }

        internal void ReturnShards()
        {
            if (Held == 0) return;
            RunState.AddShards(Held);
            Held = 0;
            EventBus.Publish(new PassiveProc(ReturnCue)); // the existing chime
        }

        // MeleeAttacker lands the hit right after this check; OnActiveEnd compares the HP. Parry chip damage never gets here.
        protected override bool IsInLandHitRange()
        {
            hpBeforeHit = target.Current;
            return base.IsInLandHitRange();
        }

        protected override void OnActiveEnd()
        {
            base.OnActiveEnd();
            if (target != null && target.Current < hpBeforeHit) { Steal(); backOff = true; } // broke or full: it still backs off
            hpBeforeHit = float.NegativeInfinity;
        }

        protected override void OnChaseTick()
        {
            if (backOff)
            {
                backOff = false;
                Vector3 away = transform.position - target.transform.position;
                away.y = 0f;
                away = away.sqrMagnitude > 1e-4f ? away.normalized : -transform.forward;
                Displace(away * BackOffDistance, BackOffSeconds); // arena-clamped; a stagger cancels it
                awayUntil = Time.time + KeepAwaySeconds;
            }
            if (Time.time >= awayUntil) base.OnChaseTick();
        }

        protected override void OnDied()
        {
            ReturnShards();
            base.OnDied();
        }

        public override void Respawn(Vector3 position)
        {
            backOff = false;
            awayUntil = 0f;
            hpBeforeHit = float.NegativeInfinity;
            base.Respawn(position);
        }
    }
}
