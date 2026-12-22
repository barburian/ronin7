using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>P2-02: player-facing sector names and colours for the sector card. The colours mirror
    /// the biome accents RoguelikeDataBuilder authors into the ArenaRoomLibrary (rust / program / garden);
    /// Flow cannot see World, so they are repeated here — keep the two in step.</summary>
    public static class SectorText
    {
        public static string Name(SectorId sector) => sector switch
        {
            SectorId.Rust => "THE RUSTFANG",
            SectorId.Program => "THE PROGRAM",
            SectorId.IronDojo => "THE IRON DOJO",
            SectorId.BoneCanyon => "THE BONE CANYON",
            SectorId.NinefoldMines => "THE NINEFOLD MINES",
            SectorId.Velorum => "VELORUM",
            SectorId.Tide => "THE TIDE",
            SectorId.ObsidianThrone => "THE OBSIDIAN THRONE",
            _ => "THE SILENT GARDEN",
        };

        /// <summary>"SECTOR 2 — THE PROGRAM" for the 0-based run position 1.</summary>
        public static string Title(int position, SectorId sector) => "SECTOR " + (position + 1) + " — " + Name(sector);

        public static Color Color(SectorId sector) => sector switch
        {
            SectorId.Rust => new Color(0.95f, 0.45f, 0.15f),
            SectorId.Program => new Color(0.25f, 0.75f, 0.95f),
            SectorId.IronDojo => new Color(0.90f, 0.20f, 0.20f),
            SectorId.BoneCanyon => new Color(0.92f, 0.86f, 0.70f),
            SectorId.NinefoldMines => new Color(0.65f, 0.35f, 0.95f),
            SectorId.Velorum => new Color(1.00f, 0.78f, 0.25f),
            SectorId.Tide => new Color(0.20f, 0.40f, 1.00f),
            SectorId.ObsidianThrone => new Color(0.75f, 0.05f, 0.18f),
            _ => new Color(0.55f, 0.90f, 0.55f),
        };
    }
}
