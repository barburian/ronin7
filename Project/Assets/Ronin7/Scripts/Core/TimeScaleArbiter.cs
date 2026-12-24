using System.Collections.Generic;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>
    /// Sole owner of <c>Time.timeScale</c>/<c>Time.fixedDeltaTime</c> writes in the codebase. Effects
    /// that want to slow time (the Overdrive burst, the deflect slow-mo) register a scale request keyed
    /// by a <see cref="TimeScaleChannel"/> instead of snapshotting "the original" globals and writing
    /// them directly — two independent snapshot/restore cycles corrupt each other the moment the effects
    /// overlap: a short effect ending mid-burst snaps timeScale back to 1 early, or a second effect
    /// activating mid-slow-mo snapshots the already-scaled fixedDeltaTime as its "original" and later
    /// restores that corrupted value permanently (it is a global static, so the corruption bleeds across
    /// scenes).
    ///
    /// The effective scale applied to Unity is always <see cref="EffectiveScale"/>
    /// (MIN of active requests), and <c>Time.fixedDeltaTime</c> is always <c>baseline * effective</c> —
    /// derived from a baseline captured exactly once on first use, never re-derived from the (possibly
    /// already scaled) current value.
    /// </summary>
    public static class TimeScaleArbiter
    {
        private static readonly Dictionary<TimeScaleChannel, float> requests = new Dictionary<TimeScaleChannel, float>();
        private static float? baselineFixedDeltaTime;

        /// <summary>The scale currently applied to <c>Time.timeScale</c> (1f when no requests are active).</summary>
        public static float EffectiveScale
        {
            get
            {
                if (requests.Count == 0) return 1f;
                float min = float.PositiveInfinity;
                foreach (float scale in requests.Values) if (scale < min) min = scale;
                return min;
            }
        }

        // ---- Player clock: slow-motion slows the world, never the player's own body. ----

        private static float lead;                     // how far PlayerTime ran ahead of Time.time in past enemy-only slows
        private static float anchorPlayer, anchorReal; // where the current enemy-only slow started
        private static int changedFrame = -1;

        /// <summary>The scale of the player's own movement and timers: only the pause and the skill panel hold the player.
        /// Overdrive, Zanshin, the parry slow-mo and the weakness lesson slow the enemies alone.</summary>
        public static float PlayerScale
        {
            get
            {
                float min = 1f;
                if (requests.TryGetValue(TimeScaleChannel.Pause, out float pause)) min = Mathf.Min(min, pause);
                if (requests.TryGetValue(TimeScaleChannel.SkillPanel, out float panel)) min = Mathf.Min(min, panel);
                return min;
            }
        }

        private static bool EnemyOnlySlow => PlayerScale != EffectiveScale;

        /// <summary><c>Time.deltaTime</c> for the player's own movement. Identical to it unless an enemy-only slow runs; then real
        /// time, capped like Unity caps deltaTime so a hitch cannot throw the player. In the frame a slow ends,
        /// <c>Time.deltaTime</c> is still the slowed one, so that frame counts as real time too.</summary>
        public static float PlayerDeltaTime => EnemyOnlySlow || changedFrame == Time.frameCount
            ? Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime) * PlayerScale
            : Time.deltaTime;

        /// <summary><c>Time.time</c> for the player's own timers (dash, hit cooldown, combo and buff windows): keeps real pace
        /// through an enemy-only slow. Compare it only with other PlayerTime values, never with <c>Time.time</c>.</summary>
        public static float PlayerTime => EnemyOnlySlow
            ? anchorPlayer + (Time.unscaledTime - anchorReal) * PlayerScale
            : Time.time + lead;

        /// <summary>The active requests as "Channel=scale" pairs, for a diagnostic log line.</summary>
        public static string Describe()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var r in requests) sb.Append(r.Key).Append('=').Append(r.Value.ToString("0.00")).Append(' ');
            return sb.ToString();
        }

        /// <summary>
        /// Registers (or replaces — never stacks) <paramref name="channel"/>'s
        /// requested scale and immediately re-applies the composed result to <c>Time.*</c>.
        /// </summary>
        public static void SetRequest(TimeScaleChannel channel, float scale)
        {
            CaptureBaselineIfNeeded();
            float before = EffectiveScale, playerBefore = PlayerScale, now = PlayerTime;
            requests[channel] = scale;
            Reanchor(before, playerBefore, now);
            Apply();
        }

        /// <summary>
        /// Releases <paramref name="channel"/>'s request, if any, and re-applies the remaining
        /// composition (falling back to 1f / baseline once no requests remain).
        /// </summary>
        public static void ClearRequest(TimeScaleChannel channel)
        {
            float before = EffectiveScale, playerBefore = PlayerScale, now = PlayerTime;
            requests.Remove(channel);
            Reanchor(before, playerBefore, now);
            Apply();
        }

        // Keeps PlayerTime continuous when a scale changes. No change, no re-anchor: the skill panel re-requests every frame.
        private static void Reanchor(float before, float playerBefore, float now)
        {
            if (before == EffectiveScale && playerBefore == PlayerScale) return;
            changedFrame = Time.frameCount;
            lead = now - Time.time;
            anchorPlayer = now;
            anchorReal = Time.unscaledTime;
        }

        private static void CaptureBaselineIfNeeded()
        {
            // Lazy first-touch capture rather than [RuntimeInitializeOnLoadMethod]: EditMode tests never
            // run that callback, and the first SetRequest is always the earliest safe point to read
            // Time.fixedDeltaTime before any effect has scaled it.
            if (!baselineFixedDeltaTime.HasValue) baselineFixedDeltaTime = Time.fixedDeltaTime;
        }

        private static void Apply()
        {
            float scale = EffectiveScale;
            Time.timeScale = scale;
            if (baselineFixedDeltaTime.HasValue) Time.fixedDeltaTime = FixedDeltaFor(baselineFixedDeltaTime.Value, scale);
        }

        /// <summary><c>baseline * scale</c>, except a non-positive scale (a pause) keeps the baseline:
        /// <c>Time.fixedDeltaTime = 0</c> is invalid, and physics does not step at timeScale 0 anyway.
        /// Pure. P0-03 test seam.</summary>
        internal static float FixedDeltaFor(float baseline, float scale) => scale > 0f ? baseline * scale : baseline;

        /// <summary>Test-only: forgets every active request and the captured baseline, so the next
        /// <see cref="SetRequest"/> re-captures <c>Time.fixedDeltaTime</c> fresh. Mirrors this codebase's
        /// static-registry teardown idiom (e.g. <c>EventBus.Clear()</c>).</summary>
        internal static void ResetForTests()
        {
            requests.Clear();
            lead = 0f;
            changedFrame = -1;
            if (baselineFixedDeltaTime.HasValue)
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = baselineFixedDeltaTime.Value;
            }
            baselineFixedDeltaTime = null;
        }
    }
}
