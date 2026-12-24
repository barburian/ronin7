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

        // A18.5 / A18.8. Roster entries are RL_ names; "Name:0" lowers that type's minDepth for this sector so any sector can come
        // first (2+ regulars and 1+ elite at depth 0). Each needs two or more regulars with no maxPerRoom at depth 0, or one of them fills the room (WaveComposer.ShareCap). Other types keep the table's minDepth and unlock with depth.
        private static readonly (SectorId id, string boss, string[] roster)[] Specs =
        {
            (SectorId.Rust, "RL_Kerrax", new[] { "AshScavenger", "RustJackal", "SlagHauler", "ChainMarshal:0", "DominionTrooper", "ScrapMantis:1" }), // not in a new player's very first room
            (SectorId.Program, "RL_Edition", new[] { "DominionTrooper", "HunterDrone:0", "ScanDrone", "RedactionConstruct:0", "AshScavenger", "VoidJelly" }),
            (SectorId.SilentGarden, "RL_Warden", new[] { "AshScavenger", "Leaper:0", "Duelist", "GraveGuardian:0", "DreamGhost", "DominionTrooper", "VoidJelly" }),
            // P13-09: 13B rosters.
            (SectorId.IronDojo, "RL_Kaelen", new[] { "StanceMonk:0", "Duelist", "BannerCommander", "IronWarden:0", "DominionTrooper", "AshScavenger", "ScrapMantis" }),
            (SectorId.BoneCanyon, "RL_Aldric", new[] { "BoneCaller", "AshScavenger:0", "Leaper:0", "GraveGuardian:0", "DreamGhost", "RustJackal" }),
            (SectorId.NinefoldMines, "RL_Sever", new[] { "Sapper:0", "AshScavenger:0", "DominionTrooper", "SlagHauler", "ChainMarshal:0" }),
            // P13-13: 13C rosters, added with their regular; a boss slot stays empty until that boss is built.
            (SectorId.Velorum, "RL_Broker", new[] { "Collector:0", "RustJackal", "DominionTrooper", "BannerCommander", "ChainMarshal:0" }),
            (SectorId.Tide, "RL_VaneWraith", new[] { "Diver:0", "RustJackal", "Leaper", "HunterDrone", "GraveGuardian:0", "DominionTrooper" }),
            (SectorId.ObsidianThrone, "RL_Maelgorn", new[] { "GlassKnight:0", "Leaper:0", "DominionTrooper", "Duelist", "BannerCommander", "RedactionConstruct:0", "AshScavenger", "VoidJelly" }),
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
                sheet.boss = Specs[i].boss == null ? null : AssetDatabase.LoadAssetAtPath<EnemyDefinition>(Data + "/Enemies/" + Specs[i].boss + ".asset");
                if (sheet.boss == null && Specs[i].boss != null) Debug.LogError("[SectorDefinitionBuilder] Missing boss definition " + Specs[i].boss);
                sheet.roster = Roster(Specs[i].roster);
                EditorUtility.SetDirty(sheet);
                sheets[i] = sheet;
            }
            table.sectors = sheets;
            EditorUtility.SetDirty(table);
            foreach (var s in sheets) AssetDatabase.SaveAssetIfDirty(s);
            AssetDatabase.SaveAssetIfDirty(table);
            Debug.Log("[SectorDefinitionBuilder] " + sheets.Length + " sector sheet(s) in the spawn table.");
        }

        private static SectorDefinition.RosterEntry[] Roster(string[] specs)
        {
            var list = new SectorDefinition.RosterEntry[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                string[] parts = specs[i].Split(':');
                var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(Data + "/Enemies/RL_" + parts[0] + ".asset");
                if (def == null) Debug.LogError("[SectorDefinitionBuilder] Missing roster definition RL_" + parts[0]);
                list[i] = new SectorDefinition.RosterEntry { definition = def, minDepth = parts.Length > 1 ? int.Parse(parts[1]) : -1 };
            }
            return list;
        }
    }
}
