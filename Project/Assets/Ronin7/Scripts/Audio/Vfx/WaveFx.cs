using UnityEngine;

namespace Ronin7.Audio.Vfx
{
    /// <summary>
    /// The blue energy wave of Charged Slash and Shield Bash, and Kiai Palm's pale wind wall: one reused curved sheet (built by VfxPrefabBuilder, unit
    /// half-width and height, convex toward +Z) that flies forward level, widening and fading. Starts ahead of the
    /// player, so it never covers the eyes. The object is inactive when idle.
    /// </summary>
    public class WaveFx
    {
        public const float StartAhead = 0.5f;
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        internal static readonly Color Blue = new Color(0.55f, 0.75f, 3.8f, 1f); // HDR: blooms on both tiers

        internal static readonly Color Wind = new Color(1.1f, 1.5f, 1.6f, 1f);

        private readonly Color tint;
        private readonly GameObject go;
        private readonly Renderer rend;
        private readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        private Vector3 origin, dir;
        private float fromHalf, toHalf, height, range, seconds, brightness, startedAt = -1f;

        public WaveFx(Transform parent, GameObject prefab, Color tint)
        {
            this.tint = tint;
            go = Object.Instantiate(prefab, parent);
            rend = go.GetComponent<Renderer>();
            go.SetActive(false);
        }

        public bool Visible => startedAt >= 0f;

        public void Play(Vector3 from, Vector3 direction, float fromHalfWidth, float toHalfWidth, float waveHeight,
            float distance, float duration, float now, bool reduceFlashes)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 1e-4f) return;
            origin = from; dir = direction.normalized;
            fromHalf = fromHalfWidth; toHalf = toHalfWidth; height = waveHeight; range = distance; seconds = duration;
            brightness = reduceFlashes ? 0.35f : 1f;
            startedAt = now;
            Place(0f);
            go.SetActive(true);
        }

        /// <summary>Animates the wave; returns whether it is still visible.</summary>
        public bool Tick(float now)
        {
            if (startedAt < 0f) return false;
            float t = (now - startedAt) / seconds;
            if (t >= 1f) { go.SetActive(false); startedAt = -1f; return false; }
            Place(t);
            return true;
        }

        private void Place(float t)
        {
            float half = Mathf.Lerp(fromHalf, toHalf, t);
            go.transform.SetPositionAndRotation(origin + dir * Mathf.Max(StartAhead, range * t), Quaternion.LookRotation(dir));
            go.transform.localScale = new Vector3(half, height, half);
            Color c = tint * (brightness * (1f - t * t)); // stays bright for most of the flight
            c.a = 1f;
            mpb.SetColor(ColorId, c);
            rend.SetPropertyBlock(mpb);
        }
    }
}
