using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Ronin7.EditorTools;

namespace Ronin7.Editor.Art
{
    /// <summary>Review 3.6: the player's hands (dark armoured gauntlets closed around a grip) and the katana hilt (thin
    /// tsuba, wrapped handle, pommel cap), all on the enemies' lit GrittyCyber shader with no toon outline. Visual only:
    /// nothing here touches the blade box, the grip point or any gameplay transform.</summary>
    public static partial class ArtPrefabBuilder
    {
        private const string LeatherMatPath = MatFolder + "/HeroVariants/PlayerGear_Leather.mat";
        private const string PlateMatPath   = MatFolder + "/HeroVariants/PlayerGear_Plate.mat";
        private const string BrassMatPath   = MatFolder + "/HeroVariants/Gritty_199_140_46_m.mat";

        /// <summary>The player's own leather and steel, created if missing (tuning on disk survives). A faint cool fresnel
        /// edge keeps the dark shapes readable in the darkest rooms, where plain dark metal went solid black.</summary>
        private static Material EnsureGearMaterial(string path, Color tint, float metallic, float smoothness, Color edge)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Ronin7/GrittyCyber"));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Ronin7/Art/Textures/Black4.png")); // edge only
            m.SetColor("_EmissionColor", edge);
            m.SetFloat("_EdgeFresnel", 2.5f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Material GearLeather() =>
            EnsureGearMaterial(LeatherMatPath, new Color(0.13f, 0.12f, 0.13f), 0f, 0.35f, new Color(0.05f, 0.065f, 0.08f));

        private static Material GearPlate() =>
            EnsureGearMaterial(PlateMatPath, new Color(0.23f, 0.24f, 0.27f), 0.35f, 0.5f, new Color(0.09f, 0.12f, 0.15f));

        // ---------------- Hands ----------------

        /// <summary>One mesh, two submeshes (leather, plates) = 2 draws, the same as the old toon + outline hand.</summary>
        internal static bool BuildHandPrefab(bool isLeft)
        {
            Material leather = GearLeather(), plate = GearPlate();
            string name = isLeft ? "Hand_L" : "Hand_R";
            var root = new GameObject(name);
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = SaveMesh(GauntletMesh(isLeft), name + "_Combined");
                root.AddComponent<MeshRenderer>().sharedMaterials = new[] { leather, plate };
                PrefabUtility.SaveAsPrefabAsset(root, isLeft ? HandLeftPrefabPath : HandRightPrefabPath);
                return true;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        /// <summary>A right fist around the grip axis (+Z, where every held weapon's handle runs); the left is its mirror.
        /// Parts sit at (angle around Z, radius, z): the back of the hand faces up and out, the fingers wrap underneath.</summary>
        private static Mesh GauntletMesh(bool isLeft)
        {
            List<CombineInstance> leather = new List<CombineInstance>(), plates = new List<CombineInstance>();
            Mesh box = LowPolyMeshes.ChamferCube(), tube = LowPolyMeshes.Cylinder8();

            // size = (around the grip, outward, along the grip)
            void Part(List<CombineInstance> to, Mesh m, float angle, float radius, float z, Vector3 size, Quaternion? tilt = null)
            {
                float a = angle * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                to.Add(new CombineInstance
                {
                    mesh = m,
                    transform = Matrix4x4.TRS(outward * radius + Vector3.forward * z,
                        Quaternion.LookRotation(Vector3.forward, outward) * (tilt ?? Quaternion.identity), size),
                });
            }

            const float Back = 55f;
            Part(leather, box, Back, 0.041f, 0f, new Vector3(0.062f, 0.024f, 0.084f));
            Part(plates, box, Back + 4f, 0.055f, -0.004f, new Vector3(0.050f, 0.010f, 0.066f));
            Part(plates, box, Back + 4f, 0.061f, -0.004f, new Vector3(0.026f, 0.008f, 0.050f));

            for (int i = 0; i < 4; i++)
            {
                float z = 0.031f - i * 0.0205f, thick = i == 3 ? 0.016f : 0.018f;
                Part(leather, box, -10f, 0.036f, z, new Vector3(0.042f, thick, thick));
                Part(leather, box, -72f, 0.036f, z, new Vector3(0.036f, thick, thick));
                Part(leather, box, -130f, 0.035f, z, new Vector3(0.034f, thick, thick));
                Part(plates, box, 14f, 0.047f, z, new Vector3(0.018f, 0.012f, 0.018f)); // knuckle
                Part(plates, box, -18f, 0.046f, z, new Vector3(0.024f, 0.006f, 0.016f));
                Part(plates, box, -72f, 0.046f, z, new Vector3(0.022f, 0.006f, 0.016f));
            }

            Part(leather, box, 112f, 0.038f, 0.006f, new Vector3(0.026f, 0.022f, 0.056f));
            Part(leather, box, 140f, 0.037f, 0.034f, new Vector3(0.032f, 0.019f, 0.020f));
            Part(leather, box, 180f, 0.036f, 0.038f, new Vector3(0.030f, 0.017f, 0.018f));
            Part(plates, box, 114f, 0.050f, 0.010f, new Vector3(0.018f, 0.007f, 0.036f));
            Part(plates, box, 142f, 0.048f, 0.034f, new Vector3(0.022f, 0.006f, 0.017f));

            // Wrist and cuff sit outside the grip line, so a pommel or pole shaft passes beside the forearm, and low enough
            // to stay under the RunWristHud text (HandMergeTests checks that).
            const float Arm = 8f;
            var flare = Quaternion.Euler(-82f, 0f, 0f);
            Part(leather, tube, 34f, 0.054f, -0.052f, new Vector3(0.050f, 0.022f, 0.044f), flare);
            Part(leather, tube, Arm, 0.066f, -0.095f, new Vector3(0.053f, 0.031f, 0.045f), flare);
            for (int i = 0; i < 3; i++) // three overlapping plates, each a little wider than the last
                Part(plates, tube, Arm, 0.062f + i * 0.004f, -0.076f - i * 0.0165f,
                    new Vector3(0.056f + i * 0.004f, 0.0105f, 0.048f + i * 0.004f), flare * Quaternion.Euler(-4f, 0f, 0f));

            var mesh = Merge(leather, plates);
            if (!isLeft) return mesh;
            Vector3[] v = mesh.vertices, n = mesh.normals;
            for (int i = 0; i < v.Length; i++) { v[i].x = -v[i].x; n[i].x = -n[i].x; }
            mesh.vertices = v;
            mesh.normals = n;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var t = mesh.GetTriangles(s);
                Array.Reverse(t); // mirrored: flip the winding back
                mesh.SetTriangles(t, s);
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------- Katana hilt ----------------

        /// <summary>Restyles a Sword_* visual in place: tsuba, handle, pommel cap, and the outline hull off the blade.
        /// The Handle / Blade transforms and the blade's own material stay. Idempotent.</summary>
        internal static bool StyleKatana(Transform sword)
        {
            Transform handle = sword.Find("Handle"), guard = sword.Find("Guard"), cap = sword.Find("Kashira"), blade = sword.Find("Blade");
            Material leather = GearLeather(), plate = GearPlate(), brass = LoadMaterial(BrassMatPath);
            if (handle == null || guard == null || cap == null || blade == null || brass == null) return false;

            void Set(Transform t, Mesh m, params Material[] mats)
            {
                t.GetComponent<MeshFilter>().sharedMesh = m;
                t.GetComponent<MeshRenderer>().sharedMaterials = mats;
            }

            if (guard.localRotation != Quaternion.identity) // still the old cylinder on its side: x is its diameter
            {
                guard.localRotation = Quaternion.identity;
                guard.localScale = Vector3.one * (guard.localScale.x / 0.07f);
            }
            Set(guard, SaveMesh(TsubaMesh(), "Katana_Tsuba"), plate, brass);
            Set(handle, SaveMesh(TsukaMesh(), "Katana_Tsuka"), leather);
            Set(cap, SaveMesh(Lathe(12, 0f, 0.8f, new Vector2(0f, -0.5f), new Vector2(0.36f, -0.42f), new Vector2(0.5f, -0.15f),
                new Vector2(0.5f, 0.35f), new Vector2(0f, 0.35f)), "Katana_Kashira"), plate);
            var r = blade.GetComponent<MeshRenderer>();
            r.sharedMaterials = new[] { r.sharedMaterials[0] };
            return true;
        }

        /// <summary>7 cm four-lobed iron disc, 4 mm thick, axis Z, with a raised brass rim, collars and the blade's habaki.</summary>
        private static Mesh TsubaMesh()
        {
            var iron = Lathe(48, 0.07f, 1f, new Vector2(0f, -0.002f), new Vector2(0.031f, -0.002f), new Vector2(0.031f, 0.002f), new Vector2(0f, 0.002f));
            var rim = Lathe(48, 0.07f, 1f, new Vector2(0.0295f, -0.0022f), new Vector2(0.0305f, -0.0034f), new Vector2(0.0335f, -0.0034f), new Vector2(0.035f, -0.002f),
                new Vector2(0.035f, 0.002f), new Vector2(0.0335f, 0.0034f), new Vector2(0.0305f, 0.0034f), new Vector2(0.0295f, 0.0022f));
            var collar = Lathe(24, 0f, 0.8f, new Vector2(0f, -0.005f), new Vector2(0.0195f, -0.005f), new Vector2(0.021f, -0.002f),
                new Vector2(0.021f, 0.002f), new Vector2(0.0195f, 0.005f), new Vector2(0f, 0.005f));
            CombineInstance At(Mesh m, Matrix4x4 t) => new CombineInstance { mesh = m, transform = t };
            var mesh = Merge(new List<CombineInstance> { At(iron, Matrix4x4.identity) }, new List<CombineInstance>
            {
                At(rim, Matrix4x4.identity),
                At(collar, Matrix4x4.identity),
                At(LowPolyMeshes.ChamferCube(), Matrix4x4.TRS(new Vector3(0f, 0f, 0.016f), Quaternion.identity, new Vector3(0.043f, 0.016f, 0.026f))),
            });
            foreach (var m in new[] { iron, rim, collar }) UnityEngine.Object.DestroyImmediate(m);
            return mesh;
        }

        /// <summary>Unit handle (scaled by the Handle transform): an oval grip with nine wrap ridges.</summary>
        private static Mesh TsukaMesh()
        {
            const int Wraps = 9;
            var p = new List<Vector2> { new Vector2(0f, -0.5f) };
            for (int i = 0; i < Wraps; i++)
            {
                float z = -0.5f + i / (float)Wraps, step = 1f / Wraps;
                p.Add(new Vector2(0.42f, z));
                p.Add(new Vector2(0.5f, z + step * 0.25f));
                p.Add(new Vector2(0.5f, z + step * 0.75f));
            }
            p.Add(new Vector2(0.42f, 0.5f));
            p.Add(new Vector2(0f, 0.5f));
            return Lathe(12, 0f, 0.8f, p.ToArray());
        }

        // ---------------- mesh helpers ----------------

        /// <summary>Flat-shaded solid of revolution about Z. Points are (radius, z), outer wall running towards +z.
        /// lobe pushes the radius out and in four times a turn; squash scales y (oval grips).</summary>
        private static Mesh Lathe(int sides, float lobe, float squash, params Vector2[] profile)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Vector3 P(int side, Vector2 p)
            {
                float a = side * 2f * Mathf.PI / sides, r = p.x * (1f + lobe * (Mathf.Cos(4f * a) - 1f) * 0.5f);
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * squash, p.y);
            }
            for (int i = 0; i < sides; i++)
                for (int k = 0; k < profile.Length; k++)
                {
                    Vector2 lo = profile[k], hi = profile[(k + 1) % profile.Length];
                    if (lo.x == 0f && hi.x == 0f) continue; // the closing edge on the axis
                    int b = verts.Count;
                    verts.AddRange(new[] { P(i, lo), P(i + 1, lo), P(i + 1, hi), P(i, hi) });
                    if (lo.x > 0f) tris.AddRange(new[] { b, b + 1, b + 2 });
                    if (hi.x > 0f) tris.AddRange(new[] { b, b + 2, b + 3 });
                }
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        /// <summary>One mesh, one submesh per list. Keeps only what the hero shader reads (no UVs: its maps are flat).</summary>
        private static Mesh Merge(params List<CombineInstance>[] groups)
        {
            var parts = new CombineInstance[groups.Length];
            for (int i = 0; i < groups.Length; i++)
            {
                parts[i].mesh = new Mesh();
                parts[i].mesh.CombineMeshes(groups[i].ToArray(), mergeSubMeshes: true, useMatrices: true);
            }
            var mesh = new Mesh();
            mesh.CombineMeshes(parts, mergeSubMeshes: false, useMatrices: false);
            foreach (var p in parts) UnityEngine.Object.DestroyImmediate(p.mesh);
            mesh.uv = null;
            mesh.uv2 = null;
            return mesh;
        }

        /// <summary>Writes the mesh asset, in place if it exists so prefab references survive re-runs.</summary>
        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            mesh.name = name;
            string path = $"{ArtMeshFolder}/{name}.asset";
            EditorUtil.EnsureFolder(ArtMeshFolder);
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (asset == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
            EditorUtility.CopySerialized(mesh, asset);
            UnityEngine.Object.DestroyImmediate(mesh);
            return asset;
        }

        // ---------------- shipped assets ----------------

        /// <summary>Additive and idempotent: the two hand prefabs, the katana prefab (its weapon cards follow), the unpacked
        /// second Double Katana blade in both arena scenes, and the greybox hands the boot scene still had.</summary>
        [MenuItem("Tools/Space Samurai/Art/Patch Player Hands And Guards", priority = 54)]
        public static void PatchHandsAndGuards()
        {
            BuildHandPrefab(isLeft: true);
            BuildHandPrefab(isLeft: false);

            // Edited in place, not rebuilt: the scenes override this prefab's children by file id.
            var katana = PrefabUtility.LoadPrefabContents(SwordPrefabPath);
            try { if (StyleKatana(katana.transform)) PrefabUtility.SaveAsPrefabAsset(katana, SwordPrefabPath); }
            finally { PrefabUtility.UnloadPrefabContents(katana); }
            AssetDatabase.SaveAssets();

            foreach (var name in new[] { "RunArena", "Training", "Phase6_Boot" })
            {
                var scene = EditorSceneManager.OpenScene($"Assets/Ronin7/Scenes/{name}.unity");
                bool changed = false;
                foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                {
                    if (t == null) continue;
                    if (t.name == "Sword_Katana" && !PrefabUtility.IsPartOfPrefabInstance(t)) changed |= StyleKatana(t);
                    if (t.name == "Visual" && t.Find("Palm") != null) changed |= SwapGreyboxHand(t);
                }
                if (!changed) continue;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            PatchKatanaLook(); // StyleKatana above put the older hilt back
        }

        private static bool SwapGreyboxHand(Transform greybox)
        {
            var hand = greybox.parent;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(hand.name.StartsWith("Left") ? HandLeftPrefabPath : HandRightPrefabPath);
            if (prefab == null) return false;
            PrefabUtility.InstantiatePrefab(prefab, hand);
            UnityEngine.Object.DestroyImmediate(greybox.gameObject);
            return true;
        }
    }
}
