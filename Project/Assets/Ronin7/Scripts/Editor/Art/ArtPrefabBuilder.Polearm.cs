using System.Collections.Generic;
using System.Linq;
using Ronin7.EditorTools;
using Ronin7.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ronin7.Editor.Art
{
    /// <summary>N14-3: the player's polearm in the katana's materials: a real glaive blade with cyan light only on the cutting edge,
    /// aged gold fittings, a black lacquered shaft and a cord-wrapped grip. Looks only: hitbox, reach and grip stay.</summary>
    public static partial class ArtPrefabBuilder
    {
        // One texture and one material, so the whole weapon stays a single draw. The blade has the upper half; the rest sits in
        // strips on the right, away from u = 0.5 where the shader puts the light.
        private static readonly Rect Lacquer = new Rect(0.74f, 0.02f, 0.22f, 0.06f), Gold = new Rect(0.74f, 0.13f, 0.22f, 0.06f), Cord = new Rect(0.74f, 0.25f, 0.22f, 0.22f);

        [MenuItem("Tools/Space Samurai/Art/Patch Polearm Look", priority = 56)]
        public static void PatchPolearmLook()
        {
            SetWeaponPrefab("Polearm", SaveMesh(PolearmMesh(), "PlayerPolearm"), ArmsSteel());
            ReplaceWeapon("Polearm", "PolearmVisual", WeaponMeshFit.Polearm());
        }

        private static void SetWeaponPrefab(string kind, Mesh mesh, params Material[] mats)
        {
            string path = AssetDatabase.GetAssetPath(WeaponMeshFit.Prefab(kind));
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    t.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    t.localScale = Vector3.one;
                }
                Set(root.GetComponentInChildren<MeshFilter>(true).transform, mesh, mats);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Swaps the model on the weapon card and on the rig gear of both arena scenes.</summary>
        private static void ReplaceWeapon(string kind, string visual, WeaponMeshFit.Fit fit)
        {
            void Swap(Transform parent)
            {
                int layer = parent.Find(WeaponMeshFit.MeshName).gameObject.layer;
                Object.DestroyImmediate(parent.Find(WeaponMeshFit.MeshName).gameObject);
                foreach (var t in WeaponMeshFit.Place(parent, kind, fit).GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            }
            string card = CardFolder + "Card_Polearm.prefab";
            var root = PrefabUtility.LoadPrefabContents(card);
            try
            {
                Swap(root.transform.Find(kind));
                if (kind == "Shield") root.transform.Find(kind).localRotation = WeaponMeshFit.ShieldCardTurn;
                PrefabUtility.SaveAsPrefabAsset(root, card);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();

            foreach (var name in new[] { "RunArena", "Training" })
            {
                var scene = EditorSceneManager.OpenScene($"Assets/Ronin7/Scenes/{name}.unity");
                var gear = Object.FindObjectsByType<PolearmShieldGear>(FindObjectsInactive.Include).Single();
                var parent = (kind == "Shield" ? gear.shield : gear.polearm).transform.Find(visual);
                Swap(parent);
                var backing = parent.Find("Backing"); // the old shield's hidden back disc
                if (backing != null) Object.DestroyImmediate(backing.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
        }

        private static Material ArmsSteel()
        {
            var map = EnemySwordModel.Tex("PlayerArms_Atlas", 512, 1024, (u, v) =>
            {
                if (v >= 0.5f) return SteelPixel(u, v * 2f - 1f);
                float grain = 0.9f + 0.2f * Mathf.PerlinNoise(u * 60f, v * 60f);
                if (v < 0.105f) return new Color(0.035f, 0.037f, 0.048f) * grain;
                if (v < 0.22f) return new Color(0.27f, 0.175f, 0.065f) * grain; // darker than KatanaGold: this shader adds sheen
                return CordPixel((u - Cord.x) / Cord.width, (v - Cord.y) / Cord.height * 2f);
            });
            var m = EnemySwordModel.Mat("PlayerArms_Steel", "Ronin7/CyberSword", map);
            m.CopyPropertiesFromMaterial(KatanaSteel());
            m.SetTexture("_BaseMap", map);
            m.SetFloat("_EdgeWidth", 0.06f); // a wider blade: the same few millimetres of light
            return m;
        }

        /// <summary>Adds one smooth band of a turned part about Z; <paramref name="uv"/> runs along it in x and around it in y.</summary>
        private static void Turn(EnemySwordModel.MB b, int sides, Rect uv, float z0, float r0, float z1, float r1, float squash = 1f)
        {
            int at = b.v.Count;
            for (int j = 0; j <= sides; j++)
            {
                float a = j * 2f * Mathf.PI / sides, v = Mathf.Lerp(uv.yMin, uv.yMax, j / (float)sides);
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * squash, 0f);
                b.v.Add(dir * r0 + Vector3.forward * z0); b.u.Add(new Vector2(uv.xMin, v));
                b.v.Add(dir * r1 + Vector3.forward * z1); b.u.Add(new Vector2(uv.xMax, v));
                if (j == sides) break;
                int q = at + j * 2;
                b.t.AddRange(new[] { q, q + 2, q + 3, q, q + 3, q + 1 });
            }
        }

        private static void Turn(EnemySwordModel.MB b, int sides, Rect uv, float squash, params (float z, float r)[] p)
        {
            for (int i = 0; i + 1 < p.Length; i++) Turn(b, sides, uv, p[i].z, p[i].r, p[i + 1].z, p[i + 1].r, squash);
        }

        /// <summary>Metres, hand at the origin, head +z, cutting edge +x. Everything stays inside the 6 cm hitbox.</summary>
        private static Mesh PolearmMesh()
        {
            const int Sides = 16;
            const float Shaft = 0.0155f, Grip0 = -0.12f, Grip1 = 0.2f, Guard = 0.98f, Tip = WeaponMeshFit.PolearmTip, Rear = -WeaponMeshFit.PolearmRear;
            var b = new EnemySwordModel.MB();
            void Band(float z, float r, float half) => Turn(b, Sides, Gold, 1f, (z - half, Shaft), (z - half, r - 0.001f), (z - half * 0.6f, r), (z + half * 0.6f, r), (z + half, r - 0.001f), (z + half, Shaft));

            Turn(b, Sides, Gold, 1f, (Rear, 0f), (Rear + 0.004f, 0.007f), (-0.295f, 0.0185f), (-0.28f, 0.0185f), (-0.276f, 0.016f), (-0.255f, 0.0168f), (-0.25f, Shaft));
            Turn(b, Sides, Lacquer, 1f, (-0.25f, Shaft), (Grip0, Shaft));
            for (int i = 0; i < 8; i++) Turn(b, Sides, Cord, 1f, (Mathf.Lerp(Grip0, Grip1, i / 8f), 0.0172f), (Mathf.Lerp(Grip0, Grip1, (i + 1) / 8f), 0.0172f));
            Turn(b, Sides, Lacquer, 1f, (Grip1, Shaft), (0.86f, Shaft));
            foreach (float z in new[] { Grip0, Grip1 }) Band(z, 0.0185f, 0.006f);
            foreach (float z in new[] { 0.52f, 0.54f }) Band(z, 0.0175f, 0.004f);
            // socket, small oval guard, collar of the blade
            Turn(b, Sides, Gold, 1f, (0.85f, Shaft), (0.85f, 0.018f), (0.862f, 0.019f), (0.866f, 0.0172f), (0.955f, 0.0185f), (0.96f, 0.021f), (0.972f, 0.021f), (Guard - 0.004f, 0.018f));
            Turn(b, 24, Gold, 0.75f, (Guard - 0.004f, 0f), (Guard - 0.004f, 0.028f), (Guard - 0.002f, 0.0295f), (Guard + 0.002f, 0.0295f), (Guard + 0.004f, 0.028f), (Guard + 0.004f, 0f));
            Turn(b, Sides, Gold, 0.3f, (Guard + 0.004f, 0.0255f), (Guard + 0.03f, 0.0255f), (Guard + 0.03f, 0f));

            // The blade: one strip per face, vertices shared along the length only (smooth curve, hard ridge), as the katana's.
            const int N = 24;
            const float Point = 0.80f;
            (float edge, float spine, float thick) At(float s)
            {
                float k = Mathf.InverseLerp(Point, 1f, s), belly = Mathf.SmoothStep(0f, 1f, s / Point);
                float edge = Mathf.Lerp(0.0215f, 0.0296f, belly), spine = -0.0225f + 0.004f * Mathf.Sin(s * Mathf.PI * 0.9f) - 0.0065f * s * s;
                return (Mathf.Lerp(edge, spine, k * k), spine, Mathf.Lerp(0.0125f, 0.0085f, s) * (1f - 0.92f * k * k));
            }
            foreach (float side in new[] { 1f, -1f })
                foreach (var (t0, y0, t1, y1) in new[] { (0f, 0f, Ridge, 1f), (Ridge, 1f, 0.95f, 0.62f), (0.95f, 0.62f, 1f, 0f) })
                {
                    int at = b.v.Count;
                    for (int i = 0; i <= N; i++)
                    {
                        float s = i <= N - 12 ? Point * i / (N - 12) : Mathf.Lerp(Point, 1f, (i - N + 12) / 12f);
                        var (edge, spine, thick) = At(s);
                        foreach (var (t, y) in new[] { (t0, y0), (t1, y1) })
                        {
                            float x = Mathf.Lerp(edge, spine, t);
                            b.v.Add(new Vector3(x, side * y * thick * 0.5f, Mathf.Lerp(Guard + 0.01f, Tip, s)));
                            b.u.Add(new Vector2(0.5f + side * 0.5f * Mathf.Min(1f, (edge - x) / 0.052f), 0.51f + 0.48f * s)); // from the edge in metres: the light keeps its width
                        }
                        if (i == N) break;
                        int q = at + i * 2;
                        b.t.AddRange(side > 0f ? new[] { q, q + 1, q + 2, q + 1, q + 3, q + 2 } : new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 });
                    }
                }
            return b.Build("PlayerPolearm");
        }
    }
}
