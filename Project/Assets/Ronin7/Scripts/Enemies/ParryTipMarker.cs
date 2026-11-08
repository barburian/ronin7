using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P10-00b: a small orange glow at the parry tip of a meshless kit (the Juggernaut's sculpted club has no weapon mesh for the
    /// orange telegraph or the parry point to show on). Lit only during a PARRYABLE windup; dodge strikes (unparryable, ground slam)
    /// keep the red <see cref="DodgeEyes"/>. One shared octahedron + one shared unlit Resources material = 1 draw, no collider.
    /// </summary>
    public static class ParryTipMarker
    {
        public const float Size = 0.2f;
        public static readonly Color GlowColor = new Color(1f, 0.4f, 0.25f); // == MeleeAttacker.TelegraphColor
        public const string MaterialResource = "ParryTip";

        /// <summary>Pure: lit only in a windup whose strike can be parried (not a dodge strike).</summary>
        public static bool ShouldGlow(bool windup, Strike s) => windup && s.Parryable && !DodgeEyes.IsDodge(s);

        private static Mesh mesh;
        private static Material mat;

        private static Mesh Octa()
        {
            if (mesh != null) return mesh;
            var v = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            // clockwise-from-outside faces
            var t = new[] { 2,4,0, 2,1,4, 2,5,1, 2,0,5, 3,0,4, 3,4,1, 3,1,5, 3,5,0 };
            for (int i = 0; i < v.Length; i++) v[i] *= 0.5f;
            mesh = new Mesh { name = "Ronin7_ParryTip", hideFlags = HideFlags.DontSave, vertices = v, triangles = t };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Marker under <paramref name="tip"/> (the weapon's tip transform, which moves with the swing). Starts hidden.</summary>
        public static MeshRenderer Create(Transform tip)
        {
            var go = new GameObject("ParryTipMarker") { hideFlags = HideFlags.DontSave };
            go.AddComponent<MeshFilter>().sharedMesh = Octa();
            var mr = go.AddComponent<MeshRenderer>();
            if (mat == null) mat = Resources.Load<Material>(MaterialResource); // real asset so the shader ships on Quest
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.transform.SetParent(tip, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = Vector3.one * Size / Mathf.Max(tip.lossyScale.x, 1e-3f);
            mr.enabled = false;
            return mr;
        }
    }
}
