using System;
using System.Collections.Generic;

namespace Ronin7.Core
{
    /// <summary>A18.3: WHICH sector (biome, boss, music, name), as opposed to <see cref="RunNode.Sector"/>, which is the
    /// position in the run (0..2) and drives difficulty. Saved in RunSnapshot, so APPEND-ONLY. Only the first
    /// <see cref="SectorDraw.Count"/> values can be drawn into a run. The value is also the biome's index in ArenaRoomLibrary.</summary>
    public enum SectorId { Rust, Program, SilentGarden, IronDojo, BoneCanyon, NinefoldMines, Velorum, Tide, ObsidianThrone }

    /// <summary>A18.9: the seeded sector draw. Pure, on its own RNG streams, so the map goldens never move and quitting
    /// cannot reroll an offer.</summary>
    public static class SectorDraw
    {
        public const int Count = 9;
        private const int Stream = 0x5EC702; // far above any node id

        /// <summary>The run's first sector.</summary>
        public static SectorId Start(uint seed) => Offers(seed, Array.Empty<SectorId>())[0];

        /// <summary>The candidate seed whose first sector (which counts double) and first choices were played least recently; the
        /// first one wins a tie. History only picks the seed, never the draw, so the same seed is always the same run.</summary>
        public static uint FreshestSeed(IReadOnlyList<uint> candidates, int[] recent)
        {
            uint best = candidates[0];
            int bestScore = int.MaxValue;
            foreach (uint seed in candidates)
            {
                SectorId start = Start(seed);
                int score = 2 * recent[(int)start];
                foreach (SectorId s in Offers(seed, new[] { start })) score += recent[(int)s];
                if (score < bestScore) { bestScore = score; best = seed; }
            }
            return best;
        }

        /// <summary>Up to 2 distinct sectors that are not in <paramref name="visited"/>, for the position after it.</summary>
        public static SectorId[] Offers(uint seed, IReadOnlyList<SectorId> visited)
        {
            var pool = new List<SectorId>(Count);
            for (int i = 0; i < Count; i++)
            {
                bool seen = false;
                for (int v = 0; v < visited.Count; v++) seen |= visited[v] == (SectorId)i;
                if (!seen) pool.Add((SectorId)i);
            }
            RunRng rng = RunRng.ForNode(seed, Stream + visited.Count);
            var offers = new SectorId[Math.Min(2, pool.Count)];
            for (int i = 0; i < offers.Length; i++)
            {
                int pick = rng.NextInt(pool.Count);
                offers[i] = pool[pick];
                pool.RemoveAt(pick);
            }
            return offers;
        }
    }
}
