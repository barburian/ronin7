using System.Collections.Generic;
using Ronin7.Editor.Art;
using UnityEditor;
using UnityEngine;

namespace Ronin7.EditorTools
{
    /// <summary>Additive patch for shipped rooms: calm walls at head height, one feature wall per room. Rewrites the wall trims, lifts
    /// the low glowing wall parts in place (lightmap UVs stay, no re-bake) and swaps the hero wall's material. Idempotent.</summary>
    public static partial class XRRigBuilder
    {
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Calm Walls (additive)", priority = 518)]
        public static void RoguePatchCalmWalls()
        {
            foreach (var kit in new[] { BiomeKitBuilder.BoneCanyon, BiomeKitBuilder.NinefoldMines, BiomeKitBuilder.ObsidianThrone })
            {
                BiomeKitBuilder.SaveTrim(kit);
                bool mines = kit == BiomeKitBuilder.NinefoldMines;
                // Wall_Corner stands in no room; a kit rebuild updates it.
                foreach (var piece in new[] { "Wall_Straight", "Wall_Door" })
                    if (mines) LiftNeon(kit, piece, p => p.y < 1.7f ? p + new Vector3(0.85f, 1.85f) : p.y < 2.9f ? p + new Vector3(0, 0.9f) : p);
                    else if (kit == BiomeKitBuilder.ObsidianThrone) LiftNeon(kit, piece, p => new Vector3(p.x, Mathf.Max(p.y, 2.4f), p.z));
                if (mines) LiftNeon(kit, "Pillar", p => p + new Vector3(0, 1.6f));
                AssetDatabase.SaveAssets();

                foreach (int half in RoomShellBuilder.Footprints)
                    for (int layout = 1; layout <= 3; layout++)
                    {
                        int l = layout, n = 0;
                        PatchScene(RoomShellBuilder.ScenePath(kit, l, half), () =>
                            (n = RoomShellBuilder.ApplyFeatureWall(kit, l, half, GameObject.Find("Shell").transform)) > 0);
                        Debug.Log($"[CalmWalls] {RoomShellBuilder.SceneName(kit, l, half)}: {n} feature wall piece(s)");
                    }
            }
        }

        /// <summary>Additive patch for shipped rooms: writes the kits' low cover pieces and stands them where <see cref="RoomShellBuilder.CoverSpots"/>
        /// says. Nothing else in a room changes, no re-bake. Idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Room Cover (additive)", priority = 519)]
        public static void RoguePatchRoomCover()
        {
            var kits = new HashSet<BiomeKit>();
            foreach (var spot in RoomShellBuilder.CoverSpots) if (kits.Add(spot.kit)) BiomeKitBuilder.SaveCover(spot.kit);
            AssetDatabase.SaveAssets();
            foreach (var kit in kits)
                for (int layout = 1; layout <= RoomShellBuilder.Layouts(kit); layout++)
                {
                    int l = layout, n = 0;
                    PatchScene(RoomShellBuilder.ScenePath(kit, l, 8), () => (n = RoomShellBuilder.ApplyCover(kit, l, 8, GameObject.Find("Shell").transform)) > 0);
                    if (n > 0) Debug.Log($"[RoomCover] {RoomShellBuilder.SceneName(kit, l, 8)}: {n} piece(s)");
                }
        }

        /// <summary>Moves a shipped kit mesh's neon vertices up, once: skipped when nothing glows below 1.7 m.</summary>
        private static void LiftNeon(BiomeKit kit, string piece, System.Func<Vector3, Vector3> lift)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{kit.PrefabDir}/{kit.Name}_{piece}.prefab");
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            var neon = AssetDatabase.LoadAssetAtPath<Material>(kit.SlotMaterials[(int)KitSlot.Neon]);
            var glowing = new HashSet<int>(mesh.GetIndices(System.Array.IndexOf(go.GetComponent<MeshRenderer>().sharedMaterials, neon)));
            var v = mesh.vertices;
            float min = float.MaxValue;
            foreach (int i in glowing) min = Mathf.Min(min, v[i].y);
            if (min >= 1.7f) return;
            foreach (int i in glowing) v[i] = lift(v[i]);
            mesh.vertices = v;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
        }
    }
}
