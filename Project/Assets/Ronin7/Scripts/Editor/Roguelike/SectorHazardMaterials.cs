using UnityEditor;
using UnityEngine;

namespace Ronin7.EditorTools
{
    /// <summary>P13-09 / P13-13 (A18.7): writes the 13B and 13C sector-hazard materials as assets under Resources/SectorHazards, which
    /// <c>SectorHazards</c> loads by name. One opaque URP/Unlit material per colour: they batch, no MPB. Idempotent.</summary>
    public static class SectorHazardMaterials
    {
        private const string Folder = "Assets/Ronin7/Resources/SectorHazards";

        private static readonly (string name, Color colour)[] Specs =
        {
            // Iron Dojo: cold and braziers (the room is red and white, so frost is pale blue)
            ("BrazierStone", new Color(0.12f, 0.1f, 0.1f)),
            ("BrazierFlame", new Color(3f, 1.2f, 0.2f)),
            ("WarmRing", new Color(0.6f, 0.22f, 0.04f)),
            ("Frost", new Color(0.45f, 0.75f, 1.3f)),
            ("FrostWarn", new Color(1.6f, 2.2f, 3f)),
            // Bone Canyon: restless bones
            ("BoneMark", new Color(0.5f, 0.42f, 0.3f)),
            ("Rib", new Color(1.5f, 1.4f, 1.1f)),
            // Ninefold Mines: explosive crystals (amber: the room is all violet)
            ("Crystal", new Color(2.2f, 0.9f, 0.2f)),
            ("CrystalHot", new Color(3f, 2.6f, 1.6f)),
            ("BlastRing", new Color(0.9f, 0.3f, 0.05f)),
            // Velorum: bounty light (cyan: the room is gold and magenta)
            ("Bounty", new Color(0.4f, 2.6f, 3f)),
            ("BountyPaid", new Color(3f, 3f, 2.6f)),
            ("BountyRage", new Color(3f, 0.15f, 0.05f)),
            // The Tide: charged tide (amber warning on the blue floor)
            ("TideWarn", new Color(1.8f, 0.62f, 0.04f)),
            ("Tide", new Color(0.03f, 0.5f, 0.6f)),
            ("TideArc", new Color(2.6f, 3f, 3f)),
            // Obsidian Throne: molten cracks (orange-yellow on a black crust: the room is crimson)
            ("LavaCrust", new Color(0.075f, 0.035f, 0.025f)),
            ("LavaWarn", new Color(2.2f, 1f, 0.06f)),
            ("Lava", new Color(1.5f, 0.38f, 0.02f)),
        };

        [MenuItem("Tools/Space Samurai/Roguelike/P13-09 Make Sector Hazard Materials")]
        public static void Make()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Ronin7/Resources", "SectorHazards");
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            foreach ((string name, Color colour) in Specs)
            {
                string path = $"{Folder}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) AssetDatabase.CreateAsset(m = new Material(shader), path);
                m.shader = shader;
                m.SetColor("_BaseColor", colour);
                m.SetColor("_Color", colour);
                EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[SectorHazardMaterials] {Specs.Length} materials in {Folder}");
        }
    }
}
