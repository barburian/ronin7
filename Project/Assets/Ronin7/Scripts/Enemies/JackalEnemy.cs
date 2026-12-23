using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// Rust Jackal, the common rusher that replaced the Coil Ganger (2026-12-22 playtest: its dash read as clunky).
    /// From <see cref="MinRange"/>..<see cref="MaxRange"/> it runs into the windup without stopping, and an eased dash
    /// carries it into reach as the first cut lands. The line is fixed when the dash starts, it stops short of the
    /// player, and any flinch, parry or stagger ends it. Pair with the Recovery weakness.
    /// </summary>
    public class JackalEnemy : Enemy
    {
        public const float MinRange = 2.4f, MaxRange = 3.6f;
        public const float StopGap = 1.4f;       // m left to the player: inside attackRange, outside their face
        public const float MaxDash = 2.2f;       // under 1.5 leg cycles at his stride
        public const float DashLead = 0.35f;     // s of the windup spent dashing; the rest of the dash is the strike

        private bool dashQueued, dashing;
        private float dashTime, dashDone, dashLength;
        private Vector3 dashDir;

        public static bool InDashBand(float playerDist) => playerDist >= MinRange && playerDist <= MaxRange;
        public static float DashLength(float playerDist) => Mathf.Clamp(playerDist - StopGap, 0f, MaxDash);
        /// <summary>Pure: share of the dash covered, 0..1. Zero speed at both ends.</summary>
        public static float DashProgress(float elapsed, float seconds) => Mathf.SmoothStep(0f, 1f, elapsed / seconds);

        protected override bool CoastsIntoWindup => true;

        private Vector3 ToPlayer()
        {
            Vector3 to = target.transform.position - transform.position;
            to.y = 0f;
            return to;
        }

        protected override void OnChaseTick()
        {
            if (!ComboPending && Time.time >= nextAttackTime && InDashBand(ToPlayer().magnitude) && !Cover.Between(transform.position, target.transform.position)) { BeginAttack(); return; }
            base.OnChaseTick();
        }

        protected override void OnBeginAttack()
        {
            base.OnBeginAttack();
            dashing = false;
            dashQueued = InDashBand(ToPlayer().magnitude);
        }

        protected override void Update()
        {
            base.Update();
            if (!dashQueued && !dashing) return;
            if ((state != State.Windup && state != State.Active) || target == null) { dashQueued = dashing = false; return; }
            if (dashQueued)
            {
                if (state == State.Windup && timer < CurrentTelegraph - DashLead) return;
                Vector3 to = ToPlayer();
                dashQueued = false;
                dashing = true;
                dashTime = dashDone = 0f;
                dashLength = DashLength(to.magnitude);
                dashDir = to.normalized;
            }
            float seconds = DashLead + ActiveTime * ChargerEnemy.LungeFraction;
            dashTime += Time.deltaTime;
            float done = DashProgress(dashTime, seconds);
            // A player walking into the dash is never run over.
            float step = Mathf.Min((done - dashDone) * dashLength, Mathf.Max(0f, ToPlayer().magnitude - StopGap));
            dashDone = done;
            if (step > 0f && !Sliding) Displace(dashDir * step, 0f);
            if (dashTime >= seconds) dashing = false;
        }
    }
}
