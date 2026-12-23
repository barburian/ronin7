using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>
    /// Pure difficulty curve read by Module 3 (arena assembly) when it spawns/configures enemies
    /// for a node. depth is the global node index 0..14 (<see cref="RunNode.Index"/>).
    /// </summary>
    public static class RunScaling
    {
        private const int MaxDepth = RunMapGenerator.TotalNodes - 1; // 14

        /// <summary>A2.2/A5.5: hard cap on enemies active in the arena at once. Room-scale VR melee
        /// caps out around what this project's own hand-tuned content already uses (Ch2: 3
        /// enforcers + 1 bodyguard; Ch10: 3 guards then 2 automatons) — a player with a physical
        /// sword can only address ~120° of arc, and there is no off-screen hit feedback (no camera
        /// shake). Module 3 spawns the node's full <see cref="EnemyCount"/> but only ever activates
        /// up to this many at once, drip-releasing one more per death.</summary>
        public const int MaxConcurrentEnemies = 4;

        /// <summary>1.0 .. ~2.6. Linear depth curve, boosted further for Elite/Boss nodes.</summary>
        public static float HealthMultiplier(int depth, RoomKind kind)
        {
            float t = Mathf.Clamp01(depth / (float)MaxDepth);
            float baseMultiplier = Mathf.Lerp(1f, 2f, t);
            return baseMultiplier * KindHealthFactor(kind);
        }

        /// <summary>1.0 .. ~1.9. Linear depth curve, boosted further for Elite/Boss nodes.</summary>
        public static float DamageMultiplier(int depth, RoomKind kind)
        {
            float t = Mathf.Clamp01(depth / (float)MaxDepth);
            float baseMultiplier = Mathf.Lerp(1f, 1.5f, t);
            return baseMultiplier * KindDamageFactor(kind);
        }

        private static readonly float[] BossHealthBySector = { 900f, 1350f, 2250f }; // the length comes from Enemy.OpeningShare, so change both together
        private static readonly float[] BossDamageBySector = { 0.9f, 1.1f, 1.3f };

        /// <summary>P1-10 (BUG-10): total boss HP by sector (replaces the depth multiplier for Boss
        /// nodes). Out-of-range sectors clamp to the nearest band. Until Maelgorn's phases land
        /// (P3-07) the whole total sits on his single definition.</summary>
        public static float BossTargetHealth(int sector) => BossHealthBySector[Mathf.Clamp(sector, 0, BossHealthBySector.Length - 1)];

        /// <summary>Ranged enemies that join a boss fight at its start and again at every phase change.</summary>
        public static int BossShooters(int sector) => sector <= 0 ? 1 : 2;

        /// <summary>P1-10: damage multiplier on the boss's base damage, by sector (clamped).</summary>
        public static float BossDamageMultiplier(int sector) => BossDamageBySector[Mathf.Clamp(sector, 0, BossDamageBySector.Length - 1)];

        /// <summary>Trash count for Combat, elite count for Elite, always 1 for Boss. Forge/Treasure
        /// have no fight, so they always return 0 without touching rng.</summary>
        public static int EnemyCount(int depth, RoomKind kind, ref RunRng rng)
        {
            switch (kind.Base()) // P8-03b: DoubleElite counts as Elite
            {
                case RoomKind.Forge:
                case RoomKind.Treasure:
                case RoomKind.Shop:
                case RoomKind.Event:
                    return 0;
                case RoomKind.Boss:
                    return 1;
                case RoomKind.Elite:
                    // Not used for real rooms: WaveComposer routes Elite/DoubleElite to ComposeElite (1 or 2 leads by kind).
                    // Only tests and the release-cap simulation read this value.
                    return depth >= NodesPerSectorBoundary(2) ? 2 : 1;
                default: // Combat
                    int perSectorBonus = depth / RunMapGenerator.NodesPerSector; // +1 trash per sector reached
                    rng.NextInt(2); // P8-02c: draw discarded so downstream rng streams (positions, picks) stay stable
                    return 10 + perSectorBonus; // 10/11/12 by sector; MaxConcurrentEnemies still drips them 4 at a time
            }
        }

        /// <summary>A2.3: Forge is a no-fight heal room and must always pay 0, regardless of depth —
        /// the depth bonus below is for nodes that were actually fought.</summary>
        public static int ShardReward(int depth, RoomKind kind)
        {
            kind = kind.Base(); // P8-03b: DoubleElite pays as Elite
            if (kind == RoomKind.Forge || kind == RoomKind.Shop || kind == RoomKind.Event) return 0; // P2-04: no fight

            int baseReward = kind switch
            {
                RoomKind.Treasure => 15,
                RoomKind.Elite => 20,
                RoomKind.Boss => 40,
                _ => 10, // Combat
            };
            return baseReward + depth; // deeper nodes pay a little more regardless of kind
        }

        /// <summary>P4-11 (D-11): the run's Echoes, paid ONCE at run end (before EchoGain / heat). Win = 320; a loss
        /// pays 60 + 6 per row cleared, so 60 at depth 0 up to 144 at depth 14 (dying to the final boss; clearing it is a win) — the roadmap's "~320 win, 60-150
        /// loss" anchors (P4-11 item 2, no formula given). Discarded/abandoned saves bank the loss value.</summary>
        public static int EchoResult(int depth, bool won) => won ? 320 : 60 + 6 * Mathf.Clamp(depth, 0, RunMapGenerator.TotalNodes);

        /// <summary>P2-05: comfort-sized room half-extent (m) by node kind. Shells exist only as _8m/_11m
        /// scenes (BUG-42), so Elite and the default (Forge/Treasure/Shop/Event) use 8 m.</summary>
        public static float ArenaHalfExtent(RoomKind kind) => kind.Base() switch
        {
            RoomKind.Combat => 8f,
            RoomKind.Elite => 8f,
            RoomKind.Boss => 11f,
            _ => 8f,
        };

        private static int NodesPerSectorBoundary(int sector) => sector * RunMapGenerator.NodesPerSector;

        private static float KindHealthFactor(RoomKind kind) => kind.Base() switch
        {
            RoomKind.Elite => 1.8f, // 1 elite + 4 escorts must out-threaten a 10+ Combat room (worst depth needs 1.784)
            RoomKind.Boss => 1.3f,
            _ => 1f,
        };

        private static float KindDamageFactor(RoomKind kind) => kind.Base() switch
        {
            RoomKind.Elite => 1.15f,
            RoomKind.Boss => 1.25f,
            _ => 1f,
        };
    }
}
