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

        /// <summary>A18.8: one regular or elite type this sector spawns. <see cref="minDepth"/> -1 = the spawn-table entry's own.</summary>
        [System.Serializable]
        public struct RosterEntry
        {
            [Tooltip("Must match a trash[] entry's definition in the spawn table.")]
            public EnemyDefinition definition;
            [Tooltip("-1 = the table entry's minDepth. Lower it so any sector can come first (2+ regulars and 1+ elite at depth 0).")]
            public int minDepth;
        }

        [Tooltip("A18.8: the only trash this sector spawns. Empty = the whole table (bare test sheets, Training).")]
        public RosterEntry[] roster;

        /// <summary>The minDepth this sector uses for <paramref name="def"/>, or null when it is not on the roster. An empty roster allows everything.</summary>
        public int? RosterMinDepth(EnemyDefinition def, int tableMinDepth)
        {
            if (roster == null || roster.Length == 0) return tableMinDepth;
            foreach (RosterEntry r in roster)
                if (r.definition == def) return r.minDepth >= 0 ? r.minDepth : tableMinDepth;
            return null;
        }
    }
}
