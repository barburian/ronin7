using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Editor
{
    /// <summary>B6-3: the draw order that keeps a full fight under the Quest SetPass limit. Same-queue renderers are drawn by
    /// distance, so an enemy's weapon between two walls, or a floor tile between two others, cuts a batch in two. One queue per
    /// group keeps each group together; depth testing keeps the picture the same.</summary>
    public static class FightDrawOrder
    {
        private const string Root = "Assets/Ronin7/";

        /// <summary>Material path -> render queue. Floors after the walls (2000) and before the neon trim (2002); weapon models and floor
        /// hazards with the other weapon parts (1995); fight effects before the other see-through things, bullets after their trails.</summary>
        public static IEnumerable<KeyValuePair<string, int>> Queues()
        {
            foreach (string guid in AssetDatabase.FindAssets("Floor t:Material", new[] { Root + "Art/Biomes" }))
                yield return new KeyValuePair<string, int>(AssetDatabase.GUIDToAssetPath(guid), 2001);
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Root + "Art/Generated/AI/Weapons", Root + "Resources/SectorHazards" }))
                yield return new KeyValuePair<string, int>(AssetDatabase.GUIDToAssetPath(guid), 1995);
            yield return new KeyValuePair<string, int>(Root + "Resources/Vfx/BlobShadow.mat", 2990);
            yield return new KeyValuePair<string, int>(Root + "Art/Materials/VfxNeon_Additive.mat", 2991);
            yield return new KeyValuePair<string, int>(Root + "Resources/Vfx/BoltTrail.mat", 2992);
            yield return new KeyValuePair<string, int>(Root + "Resources/Vfx/BoltOrb.mat", 2993);
        }

        [MenuItem("Tools/Space Samurai/Perf/Apply Fight Draw Order")]
        public static void Apply()
        {
            foreach (var q in Queues())
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(q.Key);
                // URP resets the queue to its base + offset on import, so both have to say the same.
                if (m.HasProperty("_QueueOffset")) m.SetFloat("_QueueOffset", q.Value - (q.Value < 2500 ? 2000 : 3000));
                m.renderQueue = q.Value;
                EditorUtility.SetDirty(m);
                AssetDatabase.SaveAssetIfDirty(m);
            }
        }
    }
}
