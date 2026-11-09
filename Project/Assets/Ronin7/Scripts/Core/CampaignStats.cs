using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>
    /// Session-lifetime combat/campaign counters (mirrors <see cref="CampaignState"/>'s static-class
    /// pattern). Gameplay code reports into this via the Record* methods; <see cref="SaveData"/> /
    /// <see cref="CampaignState"/> carry the counters across saves (see <see cref="LoadFrom"/>).
    /// </summary>
    public static class CampaignStats
    {
        public static int EnemiesDefeated { get; private set; }
        public static int PerfectParries { get; private set; }
        public static int PostureBreaks { get; private set; }
        public static int BestCombo { get; private set; }
        public static int BestKillStreak { get; private set; }
        public static int BestNearMissStreak { get; private set; }
        public static int BestParryStreak { get; private set; }
        public static int FlawlessEncounters { get; private set; }

        public static void RecordEnemyDefeated() { if (!TrainingMode.Active) EnemiesDefeated++; }
        public static void RecordPerfectParry() { if (!TrainingMode.Active) PerfectParries++; }
        public static void RecordPostureBreak() { if (!TrainingMode.Active) PostureBreaks++; }

        /// <summary>Records a finite space encounter cleared with zero player-ship damage
        /// (see <c>Ronin7.Ship.SpaceEncounterManager</c>).</summary>
        public static void RecordFlawlessEncounter() { if (!TrainingMode.Active) FlawlessEncounters++; }

        /// <summary>Records a combo chain reaching <paramref name="reached"/>; BestCombo only ever climbs.</summary>
        public static void RecordCombo(int reached) { if (!TrainingMode.Active) BestCombo = NextBestCombo(BestCombo, reached); }

        /// <summary>Records a kill streak (see <c>Ronin7.Player.AdrenalineFlow</c>) reaching
        /// <paramref name="reached"/>; BestKillStreak only ever climbs.</summary>
        public static void RecordKillStreak(int reached) { if (!TrainingMode.Active) BestKillStreak = NextBestKillStreak(BestKillStreak, reached); }

        /// <summary>Records a near-miss streak (see <c>Ronin7.Ship.TrickBoostController</c>) reaching
        /// <paramref name="reached"/>; BestNearMissStreak only ever climbs.</summary>
        public static void RecordNearMissStreak(int reached) { if (!TrainingMode.Active) BestNearMissStreak = NextBestNearMissStreak(BestNearMissStreak, reached); }

        /// <summary>Records a perfect-parry streak (see <c>Ronin7.Player.ParryFlowController</c>) reaching
        /// <paramref name="reached"/>; BestParryStreak only ever climbs.</summary>
        public static void RecordParryStreak(int reached) { if (!TrainingMode.Active) BestParryStreak = NextBestParryStreak(BestParryStreak, reached); }

        /// <summary>Pure Max — the highest combo ever reached never decreases. Internal + unit-tested.</summary>
        internal static int NextBestCombo(int current, int reached) => Mathf.Max(current, reached);

        /// <summary>Pure Max — the highest kill streak ever reached never decreases. Internal + unit-tested.</summary>
        internal static int NextBestKillStreak(int current, int reached) => Mathf.Max(current, reached);

        /// <summary>Pure Max — the highest near-miss streak ever reached never decreases. Internal + unit-tested.</summary>
        internal static int NextBestNearMissStreak(int current, int reached) => Mathf.Max(current, reached);

        /// <summary>Pure Max — the highest parry streak ever reached never decreases. Internal + unit-tested.</summary>
        internal static int NextBestParryStreak(int current, int reached) => Mathf.Max(current, reached);

        /// <summary>Restores counters from a loaded save file. Internal: a SaveData round-trip detail,
        /// not a gameplay-facing "record" action, so it stays out of the public API.</summary>
        internal static void LoadFrom(int enemiesDefeated, int perfectParries, int postureBreaks, int bestCombo,
            int bestKillStreak, int bestNearMissStreak, int bestParryStreak, int flawlessEncounters)
        {
            EnemiesDefeated = enemiesDefeated;
            PerfectParries = perfectParries;
            PostureBreaks = postureBreaks;
            BestCombo = bestCombo;
            BestKillStreak = bestKillStreak;
            BestNearMissStreak = bestNearMissStreak;
            BestParryStreak = bestParryStreak;
            FlawlessEncounters = flawlessEncounters;
        }

        public static void Reset()
        {
            EnemiesDefeated = 0;
            PerfectParries = 0;
            PostureBreaks = 0;
            BestCombo = 0;
            BestKillStreak = 0;
            BestNearMissStreak = 0;
            BestParryStreak = 0;
            FlawlessEncounters = 0;
        }

        // Editor sessions with "Enter Play Mode (no domain reload)" keep static state across Play
        // cycles, which would leak stats from a previous run into the next (mirrors EventBus's reset).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainReload() => Reset();
    }
}
