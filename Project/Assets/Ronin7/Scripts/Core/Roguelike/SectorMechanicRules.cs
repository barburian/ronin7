namespace Ronin7.Core
{
    public enum SectorMechanic { None, SteamVents, ScanBeam, Pollen, Cold, Bones, Crystals, Bounty, Tide, Molten }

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

        // Restless bones: where an enemy dies a mark shows at once, and BoneDelay s later ribs snap up for one hit on
        // everyone (enemies too) inside BoneRadius, shown BoneShow s. BoneSites marks at a time; a new death takes the oldest.
        public const int BoneSites = 6;
        public const float BoneDelay = 2f, BoneShow = 0.6f, BoneRadius = 1f, BoneDamage = 12f;

        // Explosive crystals: a sword strike glows the crystal and shows its blast ring for CrystalFuse s, then it blows for
        // one hit on everyone inside CrystalBlastRadius (flash CrystalFlash s) and grows back CrystalRegrow s later.
        public const int CrystalCount = 4;
        public const float CrystalFuse = 1f, CrystalFlash = 0.3f, CrystalRegrow = 8f;
        public const float CrystalHitRadius = 0.6f, CrystalBlastRadius = 2f, CrystalDamage = 20f;

        // Bounty light: one enemy at a time is lit for BountySeconds. Killed in time it pays BountyShards, otherwise it is
        // enraged (the scan-beam haste, until it dies). The next one is lit BountyGap s after that enemy is dead.
        public const int BountyShards = 8;
        public const float BountyStartDelay = 4f, BountySeconds = 15f, BountyGap = 6f;

        // Charged tide: half the room (split at x = 0, so both halves reach the north doors) is marked for TideWarn s, floods
        // for TideFlood s and shocks everyone in it every TideShock s, then dries for TideCalm s before the other half's turn.
        public const float TideStartDelay = 4f, TideWarn = 2.5f, TideFlood = 5f, TideCalm = 2f;
        public const float TideFirstShock = 0.5f, TideShock = 1f, TideDamage = 5f;

        // Molten cracks: MoltenPerWave floor plates crack for MoltenWarn s, then stay lava for the rest of the fight. A body on
        // lava burns every MoltenTick s. At most MoltenShare of the floor, and never more than MoltenMax plates (draw count).
        public const int MoltenPerWave = 2, MoltenMax = 16;
        public const float MoltenStartDelay = 5f, MoltenInterval = 8f, MoltenWarn = 2.5f, MoltenShare = 0.4f, MoltenPlate = 2.7f;
        public const float MoltenTick = 0.75f, MoltenDamage = 6f, MoltenSpawnRadius = 2f;

        public static SectorMechanic For(SectorId sector) => sector switch
        {
            SectorId.Rust => SectorMechanic.SteamVents,
            SectorId.Program => SectorMechanic.ScanBeam,
            SectorId.SilentGarden => SectorMechanic.Pollen,
            SectorId.IronDojo => SectorMechanic.Cold,
            SectorId.BoneCanyon => SectorMechanic.Bones,
            SectorId.NinefoldMines => SectorMechanic.Crystals,
            SectorId.Velorum => SectorMechanic.Bounty,
            SectorId.Tide => SectorMechanic.Tide,
            SectorId.ObsidianThrone => SectorMechanic.Molten,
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

        /// <summary>Phase of the tide at <paramref name="t"/> s into the room (Burst = flooded). Even cycles take the left
        /// half, odd ones the right. <paramref name="shock"/> counts the shocks of this flood so far.</summary>
        public static VentPhase Tide(float t, out int cycle, out int shock)
        {
            const float length = TideWarn + TideFlood + TideCalm;
            cycle = shock = 0;
            t -= TideStartDelay;
            if (t < 0f) return VentPhase.Idle;
            cycle = (int)(t / length);
            t -= cycle * length;
            VentPhase phase = Fuse(t, TideWarn, TideFlood);
            float wet = t - TideWarn - TideFirstShock;
            if (phase == VentPhase.Burst && wet >= 0f) shock = 1 + (int)(wet / TideShock);
            return phase;
        }

        /// <summary>A one-shot hazard <paramref name="since"/> s after it was set off: the cue for <paramref name="warn"/> s,
        /// the hit for <paramref name="burst"/> s, then Idle (spent).</summary>
        public static VentPhase Fuse(float since, float warn, float burst) =>
            since < warn ? VentPhase.Warn : since < warn + burst ? VentPhase.Burst : VentPhase.Idle;

        // The molten floor is an n x n grid of plates (n <= 8) held as one bit per plate: bit z * n + x, row 0 in the south.
        public static int MoltenGrid(float half) => System.Math.Min(8, (int)(2f * half / MoltenPlate + 0.5f));

        public static int MoltenCap(int n) => System.Math.Min(MoltenMax, (int)(MoltenShare * n * n));

        /// <summary>Plates that never turn: the north row (the exit gates) and those within MoltenSpawnRadius of the centre,
        /// where the player arrives. The reward panel needs none: it opens in front of the player once the hazards are gone.</summary>
        public static ulong MoltenKept(int n, float half)
        {
            ulong kept = 0;
            float size = 2f * half / n;
            for (int i = 0; i < n * n; i++)
            {
                float x = System.Math.Max(0f, System.Math.Abs((i % n + 0.5f) * size - half) - size * 0.5f);
                float z = System.Math.Max(0f, System.Math.Abs((i / n + 0.5f) * size - half) - size * 0.5f);
                if (i / n == n - 1 || x * x + z * z < MoltenSpawnRadius * MoltenSpawnRadius) kept |= 1UL << i;
            }
            return kept;
        }

        /// <summary>A random plate that may turn next, or -1. Never a kept or blocked one (lava or a solid prop), nor one that
        /// would cut the free floor in two (plates touching at a corner do not count as connected).</summary>
        public static int MoltenPick(ulong kept, ulong blocked, int n, ref RunRng rng)
        {
            int count = n * n, start = (int)(rng.NextFloat() * count), regions = Regions(~blocked, n);
            for (int i = 0; i < count; i++)
            {
                int cell = (start + i) % count;
                ulong bit = 1UL << cell;
                if (((kept | blocked) & bit) == 0 && Regions(~(blocked | bit), n) == regions) return cell;
            }
            return -1;
        }

        /// <summary>How many separate areas the free plates form.</summary>
        internal static int Regions(ulong free, int n)
        {
            ulong all = n == 8 ? ulong.MaxValue : (1UL << (n * n)) - 1, west = 0;
            for (int z = 0; z < n; z++) west |= 1UL << (z * n);
            ulong east = west << (n - 1);
            free &= all;
            int regions = 0;
            for (; free != 0; regions++)
            {
                ulong area = free & (~free + 1), last = 0; // lowest free plate, grown until it stops
                while (area != last)
                {
                    last = area;
                    area |= ((area & ~east) << 1 | (area & ~west) >> 1 | area << n | area >> n) & free;
                }
                free &= ~area;
            }
            return regions;
        }

        /// <summary>True once a crystal struck <paramref name="since"/> s ago has blown and grown back.</summary>
        public static bool CrystalBack(float since) => since >= CrystalFuse + CrystalFlash + CrystalRegrow;

        /// <summary>Chill after <paramref name="dt"/> s, warm or not. <paramref name="bite"/> when it reaches full, which empties it.</summary>
        public static float Chill(float chill, float dt, bool warm, out bool bite)
        {
            chill = warm ? chill - dt * ChillWarmRate : chill + dt / ChillFill;
            bite = chill >= 1f;
            return bite || chill < 0f ? 0f : chill;
        }
    }
}
