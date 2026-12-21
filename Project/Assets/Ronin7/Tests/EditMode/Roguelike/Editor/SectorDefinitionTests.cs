using System;
using NUnit.Framework;
using Ronin7.Core;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-01: every sector a run can draw is fully wired in the shipped assets.</summary>
    public class SectorDefinitionTests
    {
        private static readonly string[] BiomeIds = { "rust", "program", "garden" }; // by SectorId

        [Test]
        public void EverySector_HasBiomeRoomsAndItsOwnBoss()
        {
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset");
            var library = AssetDatabase.LoadAssetAtPath<ArenaRoomLibrary>("Assets/Ronin7/Data/Roguelike/ArenaRoomLibrary.asset");
            Assert.AreEqual(SectorDraw.Count, library.biomes.Length, "one biome per sector, or ForSector wraps");
            foreach (SectorId id in Enum.GetValues(typeof(SectorId)))
            {
                Assert.AreEqual(BiomeIds[(int)id], library.ForSector((int)id).id);
                Assert.IsNotEmpty(library.ForSector((int)id).roomScenes, id + " rooms");
                SectorDefinition sheet = table.SectorFor(id);
                Assert.IsNotNull(sheet, id + " sheet");
                Assert.IsNotNull(sheet.boss, id + " boss");
                // Any position: the boss follows the sector, not the slot.
                for (int position = 0; position < RunMapGenerator.SectorCount; position++)
                {
                    var rng = new RunRng(1);
                    var spawn = WaveComposer.Compose(table, new RunNode(position * 5 + 4, position, 4, RoomKind.Boss), 11f, Vector3.zero, ref rng, sector: sheet);
                    Assert.AreEqual(1, spawn.Count);
                    Assert.AreSame(sheet.boss, table.bosses[spawn[0].EntryIndex].definition, id + " boss at position " + position);
                }
            }
        }
    }
}
