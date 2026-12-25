using System.Collections.Generic;
using System.Linq;
using Ronin7.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ronin7.Editor.Art
{
    /// <summary>N14-1: the player's katana as real steel: curved blade with a ridge line and a point, cyan light only on the
    /// cutting edge, openwork guard, cord-wrapped grip. Meshes and materials only: box, tip, trail, light and grip stay.</summary>
    public static partial class ArtPrefabBuilder
    {
        private const string CardFolder = PrefabFolder + "/WeaponCards/";

        [MenuItem("Tools/Space Samurai/Art/Patch Katana Look", priority = 55)]
        public static void PatchKatanaLook()
        {
            Material steel = KatanaSteel(), red = KatanaRed(steel), cord = KatanaCord(), gold = KatanaGold();
            Mesh blade = SaveMesh(KatanaBladeMesh(), "PlayerKatana_Blade"), grip = SaveMesh(KatanaGripMesh(), "PlayerKatana_Grip"), guard = SaveMesh(KatanaGuardMesh(), "PlayerKatana_Guard");
            void Look(Transform sword, bool offhand)
            {
                Set(sword.Find("Blade"), blade, offhand ? red : steel);
                Set(sword.Find("Handle"), grip, cord);
                Set(sword.Find("Guard"), guard, GearPlate(), gold);
            }

            foreach (var path in new[] { SwordPrefabPath, CardFolder + "Card_DoubleKatana.prefab" }) // the card overrides one blade's material
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Sword_Katana" || t == root.transform && path == SwordPrefabPath)) Look(t, t.parent != null && t.parent.localPosition.x < 0f);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();

            foreach (var name in new[] { "RunArena", "Training" })
            {
                var scene = EditorSceneManager.OpenScene($"Assets/Ronin7/Scenes/{name}.unity");
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                    if (t.name == "Sword_Katana" && !PrefabUtility.IsPartOfPrefabInstance(t)) Look(t, true); // the unpacked SwordLeft
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        private static void Set(Transform part, Mesh mesh, params Material[] mats)
        {
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterials = mats;
        }

        // ---------------- materials ----------------

        // u = 0.5 on the cutting edge, 0 and 1 at the spine; v runs from the guard to the point
        private static Color SteelPixel(float u, float v)
        {
            float d = Mathf.Abs(u - 0.5f) * 2f; // 0 edge, 1 spine
            float temper = 0.30f + 0.035f * Mathf.Sin(v * 75f) + 0.02f * Mathf.Sin(v * 173f + 1f);
            float grain = 0.93f + 0.07f * Mathf.PerlinNoise(d * 34f, v * 9f);
            float grey = Mathf.Lerp(0.95f, 0.50f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(temper - 0.03f, temper + 0.04f, d)));
            if (d > Ridge) grey = 0.27f;
            if (Mathf.Abs(d - Ridge) < 0.018f) grey = 0.85f; // the ridge line catches the light
            if (d < 0.21f) grey *= 0.35f; // under the light, so it stays cyan instead of white
            return new Color(grey * 0.95f, grey * 0.98f, grey * 1.04f) * grain;
        }

        private static Material KatanaSteel()
        {
            var map = EnemySwordModel.Tex("PlayerKatana_Steel", 128, 512, SteelPixel);
            var m = EnemySwordModel.Mat("PlayerKatana_Blade", "Ronin7/CyberSword", map);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0.6f); m.SetFloat("_Smoothness", 0.72f);
            m.SetColor("_EmissionColor", new Color(0f, 2.9f, 4.1f, 1f)); // deeper than the old blade: a thin line washes out to white
            m.SetFloat("_EdgeWidth", 0.08f); m.SetFloat("_EdgeFresnel", 16f); m.SetFloat("_EdgePulse", 0.12f);
            m.SetFloat("_Sheen", 0.6f);
            return m;
        }

        /// <summary>The Double Katana's left blade: the same steel with a red edge (A15.5). Keeps the old crimson asset, which the
        /// arena and card builders already use.</summary>
        private static Material KatanaRed(Material steel)
        {
            var m = LoadMaterial(MatFolder + "/HeroVariants/CyberSword_Blade_Crimson.mat");
            m.CopyPropertiesFromMaterial(steel);
            m.SetColor("_EmissionColor", new Color(2.7f, 0.004f, 0.02f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material KatanaGold()
        {
            var m = EnemySwordModel.Mat("PlayerKatana_Gold", "Ronin7/GrittyCyber", null);
            m.SetColor("_BaseColor", new Color(0.48f, 0.33f, 0.13f));
            m.SetFloat("_Metallic", 0.5f); m.SetFloat("_Smoothness", 0.4f);
            m.SetColor("_EmissionColor", Color.black);
            return m;
        }

        /// <summary>One diamond of the wrap per unit.</summary>
        private static Color CordPixel(float a, float b)
        {
            float x = Mathf.Abs(Mathf.Repeat(a, 1f) - 0.5f), y = Mathf.Abs(Mathf.Repeat(b, 1f) - 0.5f), d = x + y;
            if (d < 0.2f) return new Color(0.62f, 0.58f, 0.48f) * (0.85f + 0.3f * Mathf.PerlinNoise(a * 21.43f, b * 20f)); // ray skin
            if (d < 0.26f) return new Color(0.02f, 0.02f, 0.03f);
            float round = Mathf.Sin(Mathf.InverseLerp(0.26f, 0.74f, d) * Mathf.PI); // each cord crossing is rounded
            float thread = 0.9f + 0.1f * Mathf.Sin((a - b) * 60f);
            return new Color(0.10f, 0.13f, 0.21f) * (0.45f + 0.9f * round) * thread;
        }

        private static Material KatanaCord()
        {
            var map = EnemySwordModel.Tex("PlayerKatana_Cord", 512, 128, (u, v) => CordPixel(u * 7f, v * 2f));
            var m = EnemySwordModel.Mat("PlayerKatana_Cord", "Ronin7/GrittyCyber", map);
            m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.35f);
            m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Ronin7/Art/Textures/Black4.png")); // fresnel edge only, as GearLeather
            m.SetColor("_EmissionColor", new Color(0.05f, 0.065f, 0.08f)); m.SetFloat("_EdgeFresnel", 2.5f);
            return m;
        }

        // ---------------- meshes ----------------

        private const float Ridge = 0.64f; // edge 0, spine 1
        private const float HalfGuard = 0.0158f, HalfPoint = 0.0132f; // half the blade's width, metres

        /// <summary>In the Blade's own scaled space (a unit box: 0.04 x 0.012 x 0.62 m in the prefab), so it stays inside the box
        /// collider. The edge is at -x: the visual is turned 90 degrees under the sword (N5).</summary>
        private static Mesh KatanaBladeMesh()
        {
            const int N = 24;
            const float Point = 0.94f; // where the edge starts sweeping up to the spine
            var size = new Vector3(0.04f, 0.012f, 0.62f);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();

            // x is measured from the edge side to the spine side, in metres
            (float edge, float spine, float thick) At(float s)
            {
                float mid = 0.0015f - 0.024f * s * (1f - s) - 0.001f * s, half = Mathf.Lerp(HalfGuard, HalfPoint, s), k = Mathf.InverseLerp(Point, 1f, s);
                return (Mathf.Lerp(mid - half, mid + half, k * k), mid + half, Mathf.Lerp(0.0100f, 0.0074f, s) * (1f - 0.92f * k * k));
            }
            float S(int i) => i <= N - 8 ? Point * i / (N - 8) : Mathf.Lerp(Point, 1f, (i - N + 8) / 8f);

            // One strip per face, vertices shared along the length only: smooth curve, hard ridge.
            void Strip(System.Func<float, (Vector2 p, float d)> a, System.Func<float, (Vector2 p, float d)> b, float side)
            {
                int start = v.Count;
                for (int i = 0; i <= N; i++)
                    foreach (var (p, d) in new[] { a(S(i)), b(S(i)) })
                    {
                        v.Add(new Vector3(p.x / size.x, p.y / size.y, S(i) - 0.5f));
                        uv.Add(new Vector2(0.5f + side * 0.5f * d, S(i)));
                    }
                for (int i = 0; i < N; i++)
                {
                    int q = start + i * 2;
                    tris.AddRange(side > 0f ? new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 } : new[] { q, q + 1, q + 2, q + 1, q + 3, q + 2 });
                }
            }
            foreach (float side in new[] { 1f, -1f })
            {
                // distance from the edge in metres over the full width, so the light keeps its width in the point
                (Vector2, float) P(float s, float t, float y)
                {
                    var (edge, spine, thick) = At(s);
                    float x = Mathf.Lerp(edge, spine, t), full = 2f * Mathf.Lerp(HalfGuard, HalfPoint, s);
                    return (new Vector2(x, side * y * thick * 0.5f), Mathf.Min(1f, (x - edge) / full));
                }
                Strip(s => P(s, 0f, 0f), s => P(s, Ridge, 1f), side);
                Strip(s => P(s, Ridge, 1f), s => P(s, 0.95f, 0.62f), side);
                Strip(s => P(s, 0.95f, 0.62f), s => P(s, 1f, 0f), side);
            }
            var mesh = new Mesh();
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Unit handle: an oval grip, waisted in the middle, with UVs for the cord texture.</summary>
        private static Mesh KatanaGripMesh()
        {
            var b = new EnemySwordModel.MB();
            EnemySwordModel.Tube(b, 16, new[] { (-0.5f, 0f, 0f), (-0.5f, 0.49f, 0.40f), (-0.3f, 0.465f, 0.375f), (0f, 0.45f, 0.36f), (0.3f, 0.465f, 0.375f), (0.5f, 0.5f, 0.41f), (0.5f, 0f, 0f) }, 0f, 1f, 0f, 1f);
            var mesh = b.Build("grip");
            var p = mesh.vertices; // u by length, not by ring
            mesh.uv = mesh.uv.Select((q, i) => new Vector2(p[i].z + 0.5f, q.y)).ToArray();
            return mesh;
        }

        /// <summary>Openwork guard, axis Z: a four-lobed iron ring on four spokes; brass rim, washers and the blade's collar.</summary>
        private static Mesh KatanaGuardMesh()
        {
            Mesh R(int sides, float lobe, float squash, params float[] rz) =>
                Lathe(sides, lobe, squash, Enumerable.Range(0, rz.Length / 2).Select(i => new Vector2(rz[i * 2], rz[i * 2 + 1])).ToArray());
            var ring = R(32, 0.09f, 1f, 0.0245f, -0.002f, 0.0315f, -0.002f, 0.0315f, 0.002f, 0.0245f, 0.002f);
            var hub = R(16, 0f, 0.85f, 0f, -0.002f, 0.0175f, -0.002f, 0.0175f, 0.002f, 0f, 0.002f);
            var rim = R(32, 0.09f, 1f, 0.031f, -0.0029f, 0.0342f, -0.0029f, 0.035f, -0.0015f, 0.035f, 0.0015f, 0.0342f, 0.0029f, 0.031f, 0.0029f);
            var washer = R(16, 0f, 0.8f, 0f, -0.0055f, 0.0185f, -0.0055f, 0.0195f, -0.003f, 0.0165f, 0.0035f, 0.0155f, 0.0042f, 0f, 0.0042f);
            CombineInstance Put(Mesh m, Matrix4x4 t) => new CombineInstance { mesh = m, transform = t };
            var iron = new List<CombineInstance> { Put(ring, Matrix4x4.identity), Put(hub, Matrix4x4.identity) };
            for (int i = 0; i < 4; i++)
            {
                var turn = Quaternion.Euler(0f, 0f, i * 90f);
                iron.Add(Put(LowPolyMeshes.ChamferCube(), Matrix4x4.TRS(turn * new Vector3(0.022f, 0f, 0f), turn, new Vector3(0.014f, 0.007f, 0.0036f))));
            }
            var mesh = Merge(iron, new List<CombineInstance>
            {
                Put(rim, Matrix4x4.identity), Put(washer, Matrix4x4.identity),
                Put(LowPolyMeshes.ChamferCube(), Matrix4x4.TRS(new Vector3(0.001f, 0f, 0.0135f), Quaternion.identity, new Vector3(0.0345f, 0.0122f, 0.021f))),
            });
            foreach (var m in new[] { ring, hub, rim, washer }) Object.DestroyImmediate(m);
            return mesh;
        }
    }
}
