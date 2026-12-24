using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>
    /// Shared factory for the unlit, transparent, always-on-top overlay material used by the
    /// screen fader and the comfort vignette. Both overlays need the same shader setup — pulling
    /// the factory here keeps them in sync.
    /// </summary>
    public static class VrUiMaterials
    {
        private static Material sharedUnlit;

        /// <summary>
        /// One opaque URP/Unlit material shared by the whole session, for runtime-built primitives.
        /// CreatePrimitive renderers with no material render magenta on player builds (URP has no
        /// default material outside the editor). Tint via RendererTint (MaterialPropertyBlock) — never
        /// write .material on a renderer using this, which would clone it per object.
        /// </summary>
        public static Material SharedUnlit
        {
            get
            {
                if (sharedUnlit == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                    sharedUnlit = new Material(shader) { name = "Ronin7_SharedUnlit", hideFlags = HideFlags.DontSave, renderQueue = 1995 }; // before the room shell, so it does not split its batches
                }
                return sharedUnlit;
            }
        }

        private static readonly System.Collections.Generic.Dictionary<Material, Material> onTopTexts = new(); // one per font: the copy carries its atlas

        /// <summary>One shared copy of a TextMeshPro font material that draws over the scene, for floating texts that an
        /// enemy would otherwise hide. Assign to <c>fontSharedMaterial</c>.</summary>
        public static Material OnTopText(Material font)
        {
            if (font == null) return null;
            if (!onTopTexts.TryGetValue(font, out Material onTopText) || onTopText == null)
            {
                // Resources material: keeps TextMeshPro's ZTest-Always shader in player builds.
                var overlay = Resources.Load<Material>("Vfx/OnTopText");
                if (overlay == null) return font;
                onTopText = new Material(font) { name = "Ronin7_OnTopText", hideFlags = HideFlags.DontSave, shader = overlay.shader };
                onTopText.renderQueue = overlay.shader.renderQueue;
                onTopTexts[font] = onTopText;
            }
            return onTopText;
        }

        /// <summary>Unlit, transparent, always-on-top material so nothing pokes through the overlay.</summary>
        public static Material CreateTransparentUnlit()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent (URP)
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);     // alpha blend
            // Setting _Surface alone doesn't reconfigure blend state at runtime (that's done by the
            // shader's editor GUI), so the material would stay opaque. Set the blend modes explicitly.
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Overlay; // draw last
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            // A fresh URP/Unlit material's _BaseColor defaults to white. Callers override it via a
            // MaterialPropertyBlock, but default to fully transparent so it never flashes opaque white
            // before/without that override.
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0f, 0f, 0f, 0f));
            return mat;
        }
    }
}
