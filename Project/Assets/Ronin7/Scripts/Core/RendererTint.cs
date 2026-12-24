using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>
    /// Per-renderer colour tint via a shared <see cref="MaterialPropertyBlock"/>.
    ///
    /// Why this exists: assigning to <c>Renderer.material</c> (or reading <c>.material.color</c>)
    /// clones the shared material on first access. That defeats the SRP batcher and, on Quest,
    /// leaks a material instance per renderer for the lifetime of the GameObject. Routing the
    /// colour through an MPB keeps everyone on the original shared material while still letting
    /// each renderer show its own tint.
    ///
    /// Both <c>_BaseColor</c> (URP) and <c>_Color</c> (legacy / Unlit) are set so the helper
    /// works regardless of which shader the renderer happens to use.
    /// </summary>
    public static class RendererTint
    {
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseColorFactorId = Shader.PropertyToID("baseColorFactor"); // glTFast stop-gap
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
        private const float RimPower = 4f; // an outline: the materials' 2.5 spreads the colour over the whole body
        private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int FresnelColorId = Shader.PropertyToID("_FresnelColor");
        private static MaterialPropertyBlock _mpb;

        /// <summary>Tint <paramref name="r"/> to <paramref name="c"/> without cloning its material.</summary>
        public static void Apply(Renderer r, Color c)
        {
            if (r == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(ColorId, c);
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(BaseColorFactorId, c);
            r.SetPropertyBlock(_mpb);
        }

        /// <summary>Dim a renderer fully: base colour plus the HDR glow properties CyberNeon (_EmissionColor, _FresnelColor)
        /// and CyberSword (_EmissionColor) output, all on the MPB (no material clone).</summary>
        public static void ApplyLocked(Renderer r, Color c)
        {
            if (r == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(ColorId, c);
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(BaseColorFactorId, c);
            _mpb.SetColor(EmissionColorId, Color.black);
            _mpb.SetColor(FresnelColorId, Color.black);
            r.SetPropertyBlock(_mpb);
        }

        /// <summary>As <see cref="Apply(Renderer, Color)"/>, plus the HDR GrittyCyber fresnel <c>_RimColor</c>.
        /// Pass black to clear it. Only for rim-owning materials: SamuraiToon has its own material _RimColor.</summary>
        public static void Apply(Renderer r, Color c, Color rim)
        {
            if (r == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(ColorId, c);
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(BaseColorFactorId, c);
            _mpb.SetColor(RimColorId, ComfortOptions.Rim(rim, GameSettings.Active.ReduceFlashes)); // P6-02: steady, capped rim
            _mpb.SetFloat(RimPowerId, RimPower);
            r.SetPropertyBlock(_mpb);
        }

        /// <summary>Sets the live strength of a glow mask (GrittyCyber _EmissionColor) on the same MPB.</summary>
        public static void Glow(Renderer r, Color c)
        {
            if (r == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetColor(EmissionColorId, c);
            r.SetPropertyBlock(_mpb);
        }

        /// <summary>Peak hit flash: bright enough to confirm the hit, low enough that the body stays a body and not a white cut-out.</summary>
        public const float HitFlash = 0.4f;

        /// <summary>GrittyCyber hit flash: <c>_FlashAmount</c> 0..1 (lerp to white + emission) on the same MPB.</summary>
        public static void Flash(Renderer r, float amount)
        {
            if (r == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(_mpb);
            _mpb.SetFloat(FlashAmountId, ComfortOptions.FlashAmount(amount, GameSettings.Active.ReduceFlashes)); // P6-02
            r.SetPropertyBlock(_mpb);
        }
    }
}
