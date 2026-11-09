namespace Ronin7.Core
{
    /// <summary>
    /// P11-04 (A17.8): true while the Training area is live. Persistent writers read it (Core can't see Flow):
    /// <see cref="SaveSystem.WriteAtomic"/> is the single disk sink for meta/run/slot saves, so one guard there
    /// blocks them all; in-memory counters (CampaignStats, tutorial flag) are guarded at their entry points.
    /// </summary>
    public static class TrainingMode
    {
        public static bool Active { get; set; }
    }
}
