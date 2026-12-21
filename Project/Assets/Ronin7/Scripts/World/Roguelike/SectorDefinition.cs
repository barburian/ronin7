using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;

namespace Ronin7.World
{
    /// <summary>A18.4: one sector's sheet. Lives in <see cref="EnemySpawnTable.sectors"/>. The biome is
    /// <see cref="ArenaRoomLibrary.biomes"/>[(int)<see cref="id"/>]; music and ambience sit in AudioDirector (Boot), keyed by the same id.</summary>
    [CreateAssetMenu(menuName = "Ronin 7/Sector Definition", fileName = "Sector")]
    public class SectorDefinition : ScriptableObject
    {
        public SectorId id;
        [Tooltip("First-phase definition of the boss that caps this sector: must match a bosses[] entry in the spawn table.")]
        public EnemyDefinition boss;
    }
}
