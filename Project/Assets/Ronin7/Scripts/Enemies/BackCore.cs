using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P10-00b: a pulsing gold weak-spot core on the BACK of a Backstab enemy, readable from behind.
    /// One shared quad mesh + one shared unlit Resources material = 1 draw per enemy, no collider; created once on
    /// first tick (the <see cref="DodgeEyes"/> pattern), afterwards only toggled / scaled (no allocations).
    /// </summary>
    public sealed class BackCore
    {
        public const float PulseHz = 1.5f;
        public const float PulseMin = 0.8f, PulseMax = 1.2f;
        /// <summary>Core diameter (m) at pulse 1.</summary>
        public const float Size = 0.3f;
        /// <summary>B6-2: gold like every other "hit here" sign; blue means guarded.</summary>
        public static readonly Color CoreColor = MeleeAttacker.OpenColor;
        public const string MaterialResource = "BackCore";

        /// <summary>Pure: pulse scale factor at time t; steady (1) when Reduce Flashes is on.</summary>
        public static float Pulse(float t, bool reduceFlashes)
            => reduceFlashes ? 1f : Mathf.Lerp(PulseMin, PulseMax, 0.5f + 0.5f * Mathf.Sin(t * PulseHz * 2f * Mathf.PI));

        /// <summary>Pure: root-local core position from the body's root-local bounds (+Z = front): mid-upper back, just behind the rear face.</summary>
        public static Vector3 Layout(Vector3 center, Vector3 size)
            => new Vector3(center.x, center.y + size.y * 0.12f, center.z - Mathf.Min(size.x, size.z) * 0.5f - 0.03f);

        /// <summary>Faces -Z (cross product -Z seen from +Z), i.e. visible from behind.</summary>
        public static readonly int[] Triangles = { 0, 1, 2, 0, 2, 3 };

        private static Mesh mesh;
        private static Material mat;

        private static Mesh Quad()
        {
            if (mesh != null) return mesh;
            mesh = new Mesh { name = "Ronin7_BackCore", hideFlags = HideFlags.DontSave,
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                triangles = Triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        private readonly Transform t;
        private readonly MeshRenderer renderer;
        private readonly float baseScale;
        private BackCore(Transform t, MeshRenderer r) { this.t = t; renderer = r; baseScale = t.localScale.x; }

        public static BackCore Create(Transform root, Renderer body)
        {
            var go = new GameObject("BackCore") { hideFlags = HideFlags.DontSave };
            go.AddComponent<MeshFilter>().sharedMesh = Quad();
            var mr = go.AddComponent<MeshRenderer>();
            if (mat == null) mat = Resources.Load<Material>(MaterialResource); // real asset so the shader ships on Quest
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            Vector3 pos = new Vector3(0f, 1.2f, -0.3f);
            if (body != null) { DodgeEyes.RootBounds(root, body, out Vector3 c, out Vector3 size); pos = Layout(c, size); }
            // The bounds of a skinned body reach far past its back; 1.6 hit capsules clears a backpack and a lean.
            if (root.TryGetComponent(out CapsuleCollider cap)) pos.z = Mathf.Max(pos.z, cap.center.z - cap.radius * 1.6f);
            go.transform.SetParent(root, false); // not the torso: a swing turns that sideways, and the core edge-on, just when you are behind it
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * Size / Mathf.Max(root.lossyScale.x, 1e-3f);
            return new BackCore(go.transform, mr);
        }

        /// <summary>Show/hide and pulse (scale only; no allocations).</summary>
        public void Tick(bool on, float time, bool reduceFlashes)
        {
            if (renderer.enabled != on) renderer.enabled = on;
            if (on) t.localScale = Vector3.one * (baseScale * Pulse(time, reduceFlashes));
        }
    }
}
