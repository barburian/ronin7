using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>Ready-at timestamp shared by the skill controllers. Starts ready.</summary>
    public struct SkillCooldown
    {
        /// <summary>P12-02 Spirit Lantern: seconds taken off every running skill cooldown so far. Only ever grows: a cooldown
        /// adds the total at its start, so only later credit shortens it.</summary>
        public static float Credit;

        private float readyAt;
        private bool started;

        public bool IsReady(float now) => !started || now + Credit >= readyAt;
        public float ReadyIn(float now) => started ? Mathf.Max(0f, readyAt - now - Credit) : 0f;
        public void Start(float now, float seconds) { readyAt = now + seconds + Credit; started = true; }
        public void Reset() => started = false;
    }
}
