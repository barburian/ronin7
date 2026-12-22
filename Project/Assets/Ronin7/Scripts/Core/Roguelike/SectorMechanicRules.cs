namespace Ronin7.Core
{
    public enum SectorMechanic { None, SteamVents, ScanBeam, Pollen, Cold }

    public enum VentPhase { Idle, Warn, Burst }

    /// <summary>A18.7: which sector mechanic a room runs, and every number it uses. Pure.</summary>
    public static class SectorMechanicRules
    {
        public const int MinDepth = 5;

        // Steam vents: a grate glows for VentWarn s, then bursts for one hit on everything over it.
        public const int VentCount = 4;
        public const float VentStartDelay = 3f, VentIdle = 4f, VentWarn = 1.5f, VentBurst = 0.4f;
        public const float VentRadius = 1f, VentDamage = 15f;

        // Scan beam: waits at the north wall for BeamWarn s, then sweeps half the room's width.
        public const float BeamStartDelay = 3f, BeamInterval = 6f, BeamWarn = 2f, BeamSpeed = 2.5f, BeamHalfWidth = 0.25f;
        public const float HasteSeconds = 5f, HasteCooldownScale = 0.5f, HasteWindupScale = 0.8f;

        // Pollen clouds: drift, harmless for PollenWarmup s, then tick everyone inside.
        public const int CloudCount = 3;
        public const float PollenWarmup = 2f, PollenTick = 1f, CloudRadius = 1.2f, CloudSpeed = 0.4f;
        public const float PollenDamage = 4f, PollenHeal = 6f;

        // Cold and braziers: chill fills in ChillFill s away from a brazier, drains ChillWarmRate/s beside one,
        // ticks the haptic once at ChillWarnAt, bites for ChillDamage when full and starts over.
        public const int BrazierCount = 2;
        public const float BrazierRadius = 1.5f, ChillFill = 8f, ChillWarmRate = 0.5f, ChillWarnAt = 0.75f, ChillDamage = 8f;

        public static SectorMechanic For(SectorId sector) => sector switch
        {
            SectorId.Rust => SectorMechanic.SteamVents,
            SectorId.Program => SectorMechanic.ScanBeam,
            SectorId.SilentGarden => SectorMechanic.Pollen,
            SectorId.IronDojo => SectorMechanic.Cold,
            _ => SectorMechanic.None,
        };

        /// <summary>Combat and Elite rooms only (never boss rooms), from depth <see cref="MinDepth"/>.</summary>
        public static bool IsActive(SectorId sector, RoomKind kind, int depth) =>
            depth >= MinDepth && (kind == RoomKind.Combat || kind.Base() == RoomKind.Elite) && For(sector) != SectorMechanic.None;

        /// <summary>Phase of vent <paramref name="index"/> at <paramref name="t"/> s into the room; vents are staggered
        /// evenly over one cycle. <paramref name="cycle"/> numbers the burst, so each one hits once.</summary>
        public static VentPhase Vent(float t, int index, out int cycle)
        {
            const float length = VentIdle + VentWarn + VentBurst;
            float local = t - VentStartDelay - index * length / VentCount;
            cycle = 0;
            if (local < 0f) return VentPhase.Idle;
            cycle = (int)(local / length);
            float p = local - cycle * length;
            // warn, burst, then idle: the first cue shows as soon as the start delay ends
            return p < VentWarn ? VentPhase.Warn : p < VentWarn + VentBurst ? VentPhase.Burst : VentPhase.Idle;
        }

        /// <summary>Chill after <paramref name="dt"/> s, warm or not. <paramref name="bite"/> when it reaches full, which empties it.</summary>
        public static float Chill(float chill, float dt, bool warm, out bool bite)
        {
            chill = warm ? chill - dt * ChillWarmRate : chill + dt / ChillFill;
            bite = chill >= 1f;
            return bite || chill < 0f ? 0f : chill;
        }
    }
}
