using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// B6-10 Void Jelly: a floating shooter whose attacks (orb ring, fan of three) come from its meshless kit. Core and tendril lines
    /// brighten while a shot charges and go dark once it is out: that is the Recovery weakness window.
    /// </summary>
    public class JellyEnemy : RangedEnemy
    {
        private const float ChargedGlow = 3.5f, DarkGlow = 0.04f, RelightSeconds = 0.35f, FallDepth = 0.55f;
        private Color restGlow;
        private float glow = 1f, fallen, fallSpeed;

        protected override void Awake()
        {
            base.Awake();
            restGlow = BodyRenderer.sharedMaterial.GetColor("_EmissionColor");
        }

        /// <summary>Pure: glow as a multiple of the resting one. Reduce Flashes keeps the charge steady; the dark window stays, it is no flash.</summary>
        internal static float GlowFor(PosePhase phase, float seconds, float length, bool reduceFlashes) => phase switch
        {
            PosePhase.Windup => reduceFlashes ? 1f : Mathf.Lerp(1f, ChargedGlow, Mathf.Pow(Mathf.Clamp01(seconds / length), 1.5f)),
            PosePhase.Strike => reduceFlashes ? 1f : ChargedGlow,
            PosePhase.Recover => Mathf.Lerp(DarkGlow, 1f, Mathf.InverseLerp(length - RelightSeconds, length, seconds)),
            PosePhase.Stagger => DarkGlow,
            _ => 1f,
        };

        protected override float ToppleDegrees => -15f; // a full topple swung the floating bell through the player

        protected override void Update()
        {
            base.Update();
            if (state != State.Dead) { fallen = fallSpeed = 0f; return; }
            fallSpeed += 9.8f * Time.deltaTime; // drops until its tendrils touch the floor
            float step = Mathf.Min(fallSpeed * Time.deltaTime, FallDepth - fallen);
            fallen += step;
            transform.position += Vector3.down * step;
        }

        protected override void TickMarkers()
        {
            base.TickMarkers();
            if (state == State.Recover) Hover(Vector3.zero); // hangs still while it is weak
            float want = GlowFor(Phase, timer, state == State.Recover ? StrikeRecover : CurrentTelegraph, GameSettings.Active.ReduceFlashes);
            want = Mathf.MoveTowards(glow, want, Time.deltaTime * 25f); // no hard cut from full to dark
            if (want == glow) return;
            glow = want;
            RendererTint.Glow(BodyRenderer, restGlow * glow);
        }
    }
}
