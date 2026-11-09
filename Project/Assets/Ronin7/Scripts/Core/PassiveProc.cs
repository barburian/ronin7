using System.Collections.Generic;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>P10-05 (A16.8): a boon-granted passive just fired. Id is an <see cref="AbilityId"/>. Publish via
    /// <see cref="PassiveProcs.Notify"/> so identical procs are rate-limited once for every listener.</summary>
    public readonly struct PassiveProc
    {
        public readonly string Id;
        public PassiveProc(string id) => Id = id;
    }

    public static class PassiveProcs
    {
        private static readonly PassiveProcLogic logic = new PassiveProcLogic();
        public static void Notify(string id)
        {
            if (logic.TryProc(id, Time.unscaledTime)) EventBus.Publish(new PassiveProc(id));
        }
    }

    /// <summary>Pure rate limit + pulse envelope for passive procs (unscaled time passed in).</summary>
    public sealed class PassiveProcLogic
    {
        /// <summary>Min seconds between two procs of the same passive (first guess, tune on headset).</summary>
        public const float MinGap = 0.25f;
        /// <summary>Pulse length in seconds.</summary>
        public const float PulseSeconds = 0.3f;

        private readonly Dictionary<string, float> last = new Dictionary<string, float>(8);

        public bool TryProc(string id, float now)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (last.TryGetValue(id, out float t) && now >= t && now - t < MinGap) return false;
            last[id] = now;
            return true;
        }

        /// <summary>1 at the proc, easing to 0 over <see cref="PulseSeconds"/>.</summary>
        public static float Envelope(float age) => age < 0f || age >= PulseSeconds ? 0f : 1f - age / PulseSeconds;

        /// <summary>Mirror Summon and Weakpoint Sight already play the ability-activate cue when they fire.</summary>
        public static bool Chimes(string id) => id != AbilityId.Mirror && id != AbilityId.WeakpointSight;
    }
}
