using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.EditorTools
{
    /// <summary>P13-01 (A18.4): creates or updates one <see cref="SectorDefinition"/> per <see cref="SectorId"/> and lists them in
    /// the shipped spawn table. Additive: touches nothing else in the table. Idempotent.</summary>
    public static class SectorDefinitionBuilder
    {
        private const string Data = "Assets/Ronin7/Data/Roguelike";

        // A18.5: until P13-03 each sector keeps the boss it has today.
        private static readonly (SectorId id, string boss)[] Specs =
        {
            (SectorId.Rust, "RL_Warden"),
            (SectorId.Program, "RL_VaneWraith"),
            (SectorId.SilentGarden, "RL_Maelgorn"),
        };

        [MenuItem("Tools/Space Samurai/Roguelike/Build Sector Definitions (additive)")]
        public static void Build()
        {
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(Data + "/EnemySpawnTable.asset");
            if (table == null) { Debug.LogError("[SectorDefinitionBuilder] No spawn table."); return; }
            EditorUtil.EnsureFolder(Data + "/Sectors");
            var sheets = new SectorDefinition[Specs.Length];
            for (int i = 0; i < Specs.Length; i++)
            {
                string path = Data + "/Sectors/Sector_" + Specs[i].id + ".asset";
                var sheet = AssetDatabase.LoadAssetAtPath<SectorDefinition>(path);
                if (sheet == null) AssetDatabase.CreateAsset(sheet = ScriptableObject.CreateInstance<SectorDefinition>(), path);
                sheet.id = Specs[i].id;
                sheet.boss = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(Data + "/Enemies/" + Specs[i].boss + ".asset");
                if (sheet.boss == null) Debug.LogError("[SectorDefinitionBuilder] Missing boss definition " + Specs[i].boss);
                EditorUtility.SetDirty(sheet);
                sheets[i] = sheet;
            }
            table.sectors = sheets;
            EditorUtility.SetDirty(table);
            foreach (var s in sheets) AssetDatabase.SaveAssetIfDirty(s);
            AssetDatabase.SaveAssetIfDirty(table);
            Debug.Log("[SectorDefinitionBuilder] " + sheets.Length + " sector sheet(s) in the spawn table.");
        }
    }
}
