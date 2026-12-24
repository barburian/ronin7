using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ronin7.EditorTools
{
    /// <summary>The enemy katana as saved mesh, texture and material assets, in the socket frame: +Z out of the fist, cutting edge -Y,
    /// tip at (0, 0, 0.875). The blade is Unlit (its tint is the attack warning) and 2 cm thick: a thin lit one vanishes from the player's view.</summary>
    internal static class EnemySwordModel
    {
        internal const string Folder = "Assets/Ronin7/Art/Generated/EnemyWeapons", MatFolder = "Assets/Ronin7/Art/Materials/EnemyWeapons";

        internal static void Build(Transform parent)
        {
            EditorUtil.EnsureFolder(Folder);
            float Wave(float u) => 0.30f + 0.045f * Mathf.Sin(u * Mathf.PI * 4) + 0.025f * Mathf.Sin(u * Mathf.PI * 10);
            var steel = Tex("EnemySword_Steel", 128, 64, (u, v) =>
            {
                float e = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(Wave(u) - 0.04f, Wave(u) + 0.05f, v));
                return Color.Lerp(v > 0.62f ? new Color(0.5f, 0.53f, 0.6f) : new Color(0.72f, 0.76f, 0.83f), new Color(0.95f, 0.98f, 1f), v < 0.06f ? 1f : e * 0.85f);
            });
            var wrap = Tex("EnemySword_Wrap", 256, 64, (u, v) =>
            {
                if (v < 0.23f) return u < 0.5f ? new Color(0.62f, 0.43f, 0.16f) : new Color(0.55f, 0.38f, 0.14f);
                return Diamonds(u, (v - 0.25f) / 0.75f);
            });
            var blade = Mat("EnemySword_Blade", "Universal Render Pipeline/Unlit", steel);
            var hilt = Lit("EnemySword_Hilt", wrap);
            Part(parent, "Blade", Save(Blade()), blade);
            Part(parent, "Hilt", Save(Hilt()), hilt);
        }

        internal static Color Diamonds(float u, float v) // between the cord wraps
        {
            float d = Mathf.Abs(Mathf.Repeat(u * 7f, 1f) - 0.5f) + Mathf.Abs(Mathf.Repeat(v * 2f, 1f) - 0.5f);
            return d < 0.24f ? new Color(0.55f, 0.5f, 0.42f) : d < 0.3f ? new Color(0.03f, 0.03f, 0.05f) : new Color(0.13f, 0.12f, 0.2f);
        }

        internal static void Part(Transform parent, string name, Mesh mesh, Material mat)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
        internal static Mesh Save(Mesh m)
        {
            string path = Folder + "/" + m.name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(m, path); return m; }
            EditorUtility.CopySerialized(m, old); old.vertices = m.vertices; // the copy alone leaves the old mesh on the graphics card
            UnityEngine.Object.DestroyImmediate(m); return old;
        }
        internal static Material Lit(string name, Texture2D map)
        {
            var m = Mat(name, "Ronin7/GrittyCyber", map);
            m.SetFloat("_Metallic", 0.2f); m.SetFloat("_Smoothness", 0.4f); m.SetColor("_EmissionColor", Color.black); m.SetFloat("_EdgeFresnel", 12f);
            return m;
        }
        internal static Material Mat(string name, string shader, Texture2D map)
        {
            string path = MatFolder + "/" + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", map); if (m.HasProperty("_QueueOffset")) m.SetFloat("_QueueOffset", -5f); // see EnemyWeaponBuilder: before the room shell
            m.renderQueue = 1995; m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
        }
        internal static Texture2D Tex(string name, int w, int h, Func<float, float, Color> f)
        {
            string path = Folder + "/" + name + ".png";
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) t.SetPixel(x, y, f((x + 0.5f) / w, (y + 0.5f) / h));
            File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        internal class MB
        {
            public List<Vector3> v = new(); public List<Vector2> u = new(); public List<int> t = new(); public Matrix4x4 at = Matrix4x4.identity;
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            { int i = v.Count; v.AddRange(new[] { at.MultiplyPoint3x4(a), at.MultiplyPoint3x4(b), at.MultiplyPoint3x4(c), at.MultiplyPoint3x4(d) }); u.AddRange(new[] { ua, ub, uc, ud }); t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); }
            public Mesh Build(string n) { var m = new Mesh { name = n }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); return m; }
        }
        private static Mesh Blade()
        {
            var b = new MB(); const int N = 14; const float z0 = 0.108f, z1 = 0.875f;
            Vector3[] Ring(int i)
            {
                float s = i / (float)N, z = Mathf.Lerp(z0, z1, s), bow = -0.05f * s * (1 - s), h = Mathf.Lerp(0.046f, 0.038f, s), th = Mathf.Lerp(0.022f, 0.018f, s);
                float top = bow + h * 0.5f, edge = bow - h * 0.5f, k = Mathf.InverseLerp(0.93f, 1f, s); // the point: the edge sweeps up to the spine
                edge = Mathf.Lerp(edge, top, k * k); th *= 1 - k * 0.9f; float ridge = Mathf.Lerp(edge, top, 0.6f);
                float drop = s >= 0.999f ? -top : 0f; // tip lands on y = 0
                return new[] { new Vector3(-th * 0.22f, top, z), new Vector3(-th * 0.5f, ridge, z), new Vector3(0, edge, z), new Vector3(th * 0.5f, ridge, z), new Vector3(th * 0.22f, top, z) };
            }
            float[] vv = { 1f, 0.62f, 0f, 0.62f, 1f };
            for (int i = 0; i < N; i++)
            {
                var a = Ring(i); var c = Ring(i + 1); float s0 = i / (float)N * 4, s1 = (i + 1) / (float)N * 4;
                for (int j = 0; j < 4; j++) b.Quad(a[j], a[j + 1], c[j + 1], c[j], new Vector2(s0, vv[j]), new Vector2(s0, vv[j + 1]), new Vector2(s1, vv[j + 1]), new Vector2(s1, vv[j]));
                b.Quad(a[4], a[0], c[0], c[4], new Vector2(s0, 0.97f), new Vector2(s0, 0.99f), new Vector2(s1, 0.99f), new Vector2(s1, 0.97f));
            }
            return b.Build("EW_SwordBlade");
        }
        internal static void Tube(MB b, int sides, (float z, float rx, float ry)[] r, float u0, float u1, float v0, float v1, float[] shade = null)
        {
            for (int i = 0; i + 1 < r.Length; i++) for (int j = 0; j < sides; j++)
            {
                Vector3 Pt((float z, float rx, float ry) q, int k) { float a = k * Mathf.PI * 2 / sides; return new Vector3(Mathf.Cos(a) * q.rx, Mathf.Sin(a) * q.ry, q.z); }
                float ua = Mathf.Lerp(u0, u1, i / (r.Length - 1f)), ub = Mathf.Lerp(u0, u1, (i + 1f) / (r.Length - 1f)), va = Mathf.Lerp(v0, v1, j / (float)sides), vb = Mathf.Lerp(v0, v1, (j + 1f) / sides);
                if (shade != null) va = vb = shade[j % shade.Length]; // one flat texture shade per facet
                b.Quad(Pt(r[i], j), Pt(r[i], j + 1), Pt(r[i + 1], j + 1), Pt(r[i + 1], j), new Vector2(ua, va), new Vector2(ua, vb), new Vector2(ub, vb), new Vector2(ub, va));
            }
        }
        private static Mesh Hilt()
        {
            var b = new MB();
            Tube(b, 8, new[] { (-0.125f, 0.0145f, 0.0185f), (-0.06f, 0.0135f, 0.0175f), (0.02f, 0.0135f, 0.0175f), (0.095f, 0.0148f, 0.0188f) }, 0.02f, 0.98f, 0.27f, 0.98f); // wrapped grip
            Tube(b, 8, new[] { (-0.140f, 0f, 0f), (-0.139f, 0.013f, 0.017f), (-0.124f, 0.0165f, 0.0205f), (-0.118f, 0.0145f, 0.0185f) }, 0.55f, 0.95f, 0.05f, 0.2f); // pommel
            Tube(b, 14, new[] { (0.094f, 0.0145f, 0.018f), (0.094f, 0.034f, 0.038f), (0.097f, 0.037f, 0.041f), (0.101f, 0.034f, 0.038f), (0.101f, 0.0125f, 0.0255f) }, 0.05f, 0.45f, 0.05f, 0.2f); // guard
            Tube(b, 6, new[] { (0.1f, 0.0125f, 0.0255f), (0.124f, 0.0118f, 0.0245f), (0.124f, 0f, 0f) }, 0.05f, 0.45f, 0.05f, 0.2f); // collar
            return b.Build("EW_SwordHilt");
        }
    }
}
