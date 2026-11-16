using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>Ready-at timestamp shared by the skill controllers. Starts ready.</summary>
    public struct SkillCooldown
    {
        private float readyAt;
        private bool started;

        public bool IsReady(float now) => !started || now >= readyAt;
        public float ReadyIn(float now) => started ? Mathf.Max(0f, readyAt - now) : 0f;
        public void Start(float now, float seconds) { readyAt = now + seconds; started = true; }
        public void Reset() => started = false;
    }
}
