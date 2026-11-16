using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>
    /// Session-lifetime enemy-defeat counter. <c>Ronin7.Flow.CampaignStatsTracker</c> reports kills here;
    /// <c>RunDirector</c> snapshots it at run start to count a run's kills.
    /// </summary>
    public static class CampaignStats
    {
        public static int EnemiesDefeated { get; private set; }

        public static void RecordEnemyDefeated() { if (!TrainingMode.Active) EnemiesDefeated++; }

        public static void Reset() => EnemiesDefeated = 0;

        // Editor sessions with "Enter Play Mode (no domain reload)" keep static state across Play
        // cycles, which would leak stats from a previous run into the next (mirrors EventBus's reset).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReload() => Reset();
    }
}
