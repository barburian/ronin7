using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P13-13 Diver (A18.6, The Tide). Sinks into the floor (still hittable, a flinch cancels it), then an amber ripple follows
    /// the player for <see cref="TrackSeconds"/>, stops and brightens for <see cref="LockSeconds"/>, and it surfaces there with a
    /// slash, open to a bonus hit (the Blink weakness window). Under the floor it is harmless and only status ticks reach it.
    /// Only the rig sinks: the root stays on the floor (the arena kills anything below it), so any death, stagger or respawn
    /// just puts the rig back. It never surfaces within <see cref="ComfortRadius"/> of the player.
    /// </summary>
    public class DiverEnemy : Enemy
    {
        public const float SinkSeconds = 0.5f, TrackSeconds = 1.4f, LockSeconds = 0.5f, RiseSeconds = 0.35f;
        public const float DiveCooldown = 4f, FirstDive = 1f, TrackSpeed = 5f, ComfortRadius = 1.5f;
        private const float RigDepth = 1.5f; // rig-local, x1.8 body scale = 2.7 m: clears the raised sword
        private const float CuePitch = 0.75f, RipplesPerSecond = 1.5f;
        private static readonly Color TrackColor = new Color(1f, 0.4f, 0.05f) * 2.5f, LockColor = new Color(1f, 0.6f, 0.2f) * 4f; // HDR: reads on the blue floor

        [Tooltip("Baked floor ring (child of the root).")]
        [SerializeField] private LineRenderer ripple;

        internal enum Phase { None, Sink, Track, Lock, Rise }
        internal Phase Dive { get; private set; }
        private float phaseEnd, nextDive;
        private Transform rig;
        private Vector3 rigRest;
        private Collider body;

        public override string TeachHint => "Hit as it surfaces";
        public override bool Submerged => Dive == Phase.Track || Dive == Phase.Lock;

        /// <summary>Pure: a floor point <paramref name="distance"/> m from the player on the diver's side; toward the arena
        /// centre when a wall would push that point closer.</summary>
        public static Vector3 SurfacePoint(Vector3 from, Vector3 player, float distance, float halfExtent)
        {
            Vector3 d = from - player; d.y = 0f;
            Vector3 p = player + (d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward) * distance;
            p.y = from.y;
            if (ClampToArena(p, halfExtent) == p) return p;
            d = -player; d.y = 0f;
            p = player + (d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward) * distance;
            p.y = from.y;
            return ClampToArena(p, halfExtent);
        }

        /// <summary><see cref="SurfacePoint"/>, turned round the player in 30 degree steps (nearest side first) until no cover
        /// stands on it or between it and the player. The plain point when every side is blocked.</summary>
        public static Vector3 ClearSurfacePoint(Vector3 from, Vector3 player, float distance, float halfExtent)
        {
            Vector3 plain = SurfacePoint(from, player, distance, halfExtent);
            for (int i = 0; i < 12; i++)
            {
                float turn = (i + 1) / 2 * (i % 2 == 0 ? -30f : 30f);
                Vector3 p = player + Quaternion.Euler(0f, turn, 0f) * (plain - player);
                p.y = from.y;
                if (ClampToArena(p, halfExtent) == p && Cover.PushOut(p, BodyRadius) == p && !Cover.Between(p, player)) return p;
            }
            return plain;
        }

        protected override void Awake()
        {
            base.Awake();
            body = GetComponent<Collider>();
            rig = transform.Find("Rig_Root");
            if (rig != null) rigRest = rig.localPosition;
            if (ripple != null) ripple.enabled = false;
            nextDive = Time.time + FirstDive;
        }

        protected override void OnChaseTick()
        {
            if (Dive == Phase.None)
            {
                if (Time.time < nextDive) { base.OnChaseTick(); return; }
                SetPhase(Phase.Sink, SinkSeconds);
            }
            TickDive(Time.time);
        }

        private void TickDive(float now)
        {
            bool done = now >= phaseEnd;
            switch (Dive)
            {
                case Phase.Sink:
                    Sink(1f - (phaseEnd - now) / SinkSeconds);
                    if (done) SetPhase(Phase.Track, TrackSeconds);
                    break;
                case Phase.Track:
                    Vector3 to = ClearSurfacePoint(transform.position, target.transform.position, Definition.attackRange, ArenaHalfExtent);
                    Displace(Vector3.MoveTowards(transform.position, to, TrackSpeed * Time.deltaTime) - transform.position, 0f);
                    if (!done) break;
                    SetPhase(Phase.Lock, LockSeconds);
                    // The heavy windup cue (spatial sound), so a ripple behind the player is heard.
                    EventBus.Publish(new AttackWindupStarted(transform.position + Vector3.up, gameObject, CuePitch, true));
                    break;
                case Phase.Lock:
                    if (!done) break;
                    KeepClear();
                    SetPhase(Phase.Rise, RiseSeconds);
                    MarkBlinked();
                    SnapFacePlayer();
                    // Its own telegraph runs while it rises; parryable. Behind a piece it only comes up.
                    if (!Cover.Between(transform.position, target.transform.position)) BeginAttack();
                    break;
            }
        }

        internal void SetPhase(Phase next, float seconds)
        {
            Dive = next;
            phaseEnd = Time.time + seconds;
            if (body != null) body.enabled = !Submerged;
            if (ripple == null) return;
            ripple.enabled = next != Phase.None;
            bool locked = next == Phase.Lock || next == Phase.Rise;
            RendererTint.Apply(ripple, locked ? LockColor : TrackColor);
            ripple.widthMultiplier = locked ? 0.18f : 0.12f;
        }

        /// <summary>Rig depth, 0 (standing) to 1 (under).</summary>
        private void Sink(float k)
        {
            if (rig != null) rig.localPosition = rigRest + Vector3.down * (RigDepth * Mathf.SmoothStep(0f, 1f, k));
        }

        // The player may have walked onto the ripple after it locked.
        private void KeepClear()
        {
            if (target == null) return;
            Vector3 d = transform.position - target.transform.position; d.y = 0f;
            if (d.sqrMagnitude < ComfortRadius * ComfortRadius)
                Displace(ClearSurfacePoint(transform.position, target.transform.position, Definition.attackRange, ArenaHalfExtent) - transform.position, 0f);
        }

        /// <summary>Stands it on the floor again; every way out of a dive ends here.</summary>
        private void EndDive()
        {
            if (Dive == Phase.None) return;
            if (Submerged) KeepClear();
            SetPhase(Phase.None, 0f);
            Sink(0f);
            nextDive = Time.time + DiveCooldown;
        }

        protected override void BeforeStateTick()
        {
            base.BeforeStateTick();
            if (Dive == Phase.None) return;
            if (Dive == Phase.Rise && (state == State.Windup || state == State.Chase))
            {
                Sink((phaseEnd - Time.time) / RiseSeconds);
                if (Time.time >= phaseEnd) EndDive();
            }
            else if (state != State.Chase) EndDive(); // staggered (or the player died): back up at once
        }

        protected override void TickMarkers()
        {
            base.TickMarkers();
            if (ripple == null || Dive == Phase.None) return;
            float r = Dive == Phase.Track || Dive == Phase.Sink ? 0.35f + 0.65f * (Time.time * RipplesPerSecond % 1f) : 1f; // spreads, then holds
            ripple.transform.localScale = new Vector3(r, r, 1f);
        }

        protected override float FilterDamage(DamageInfo info) =>
            Submerged && info.Type != DamageType.Status ? 0f : base.FilterDamage(info);

        protected override void OnDied()
        {
            EndDive();
            base.OnDied();
        }

        public override void Respawn(Vector3 position)
        {
            EndDive();
            base.Respawn(position);
            nextDive = Time.time + FirstDive;
        }
    }
}
