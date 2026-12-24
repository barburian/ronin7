using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>
    /// Mid-run autosave (run.json beside meta.json). Written on entering each node so a crash or a
    /// Quest app kill resumes the run at the start of that node instead of losing it and its
    /// unbanked Echoes. The map is NOT stored: it is rebuilt from <see cref="seed"/>
    /// (<see cref="RunMapGenerator"/> is deterministic). See <see cref="RunState.ToSnapshot"/> /
    /// <see cref="RunState.Restore"/>.
    /// </summary>
    [Serializable]
    public class RunSnapshot
    {
        /// <summary>Bump whenever the fields below or the seed→map generation change meaning; a
        /// snapshot with any other version is discarded rather than resumed — its Echoes banked first
        /// (P0-09). v2 (P2-04): branching map; nodeIndex is a node id, plus path/depth/maxHealthBonus.
        /// v3 (P4-11): Shards split from Echoes, the deferred P4-03..P4-09 run fields, and the BUG-35
        /// <see cref="RunRng.ForNode"/> seed mix (a v2 run would resume with different node contents).
        /// v4 (P13-02): the run's sector order; a v3 run is migrated (<see cref="Migrate"/>), not discarded.</summary>
        public const int CurrentVersion = 4;

        public int version; // no initializer: a file missing the field reads as 0 → discarded
        public uint seed;
        public int nodeIndex;
        /// <summary>v1/v2 only: the run's unbanked Echoes (banked on discard). v3 writes 0; see <see cref="shards"/>.</summary>
        public int echoesEarned;
        public int rerollTokens;
        public int revivesSpent;
        public float playerHealth = -1f;
        public List<string> boons = new List<string>(); // one entry per stack
        /// <summary>P7-04: the subset of <see cref="boons"/> stacks granted by the Shrine. APPENDED (no version bump); legacy saves load empty.</summary>
        public List<string> shrineBoons = new List<string>();
        public List<string> grantedAbilities = new List<string>();

        /// <summary>This run's kills so far, so the run summary's kill delta survives a resume.</summary>
        public int runKills;

        /// <summary>P1-07: Unbroken already spent this run. APPENDED field (no version bump): a legacy
        /// run.json without it deserializes to false.</summary>
        public bool unbrokenUsed;

        /// <summary>Assists were on at some point this run, so the summary's ASSISTED RUN label survives a resume.
        /// APPENDED field (no version bump): a legacy run.json without it deserializes to false.</summary>
        public bool assisted;

        /// <summary>v2: node ids walked this run, start first; <see cref="nodeIndex"/> is the last.</summary>
        public List<int> path = new List<int>();

        /// <summary>v2: rows cleared before the current node (0..14). v1 files have no field; their
        /// <see cref="nodeIndex"/> already was the depth (linear map) — see <see cref="DepthOf"/>.</summary>
        public int depth;

        /// <summary>v2: event max-HP change for the run (Blood Pact).</summary>
        public float maxHealthBonus;

        /// <summary>v3 (P4-11): the run's Shards. Never banked: a discarded v3+ run banks its loss Echo result.</summary>
        public int shards;

        /// <summary>v3: legacy equipped Art ids ("" = none); read only to migrate pre-P10 runs to ownedActives, no longer written.</summary>
        public string weaponArtId = "";
        public string offhandArtId = "";

        /// <summary>v3: one boon id per Forge temper level (P4-07).</summary>
        public List<string> temperLevels = new List<string>();

        /// <summary>v3: the run's weapon (WeaponId) (P4-08).</summary>
        public string loadoutId = "";

        /// <summary>v3: the run's Fracture Pressure ranks, indexed by HeatRank (P4-09).</summary>
        public List<int> heatRanks = new List<int>();

        /// <summary>P10-01b (A16.7): the run's owned active skills (Art ids). APPENDED (version stays 3); a legacy save loads empty and
        /// <see cref="RunState.Restore"/> converts its equipped Arts that belong to its weapon.</summary>
        public List<string> ownedActives = new List<string>();

        /// <summary>P9-03: PlayerHits taken this run (A15.12 Whip challenge). APPENDED (version stays 3); legacy saves load 0.</summary>
        public int hitsTaken;

        /// <summary>B5: perfect parries this run. APPENDED (no version bump); legacy saves load 0.</summary>
        public int perfectParries;

        /// <summary>R13: the run's <see cref="DifficultyMode"/>. APPENDED (version stays 3); legacy saves load Normal.</summary>
        public int difficulty = (int)DifficultyMode.Normal;

        /// <summary>v4 (A18.10): the sectors drawn so far, by run position (SectorId values).</summary>
        public List<int> sectorOrder = new List<int>();

        /// <summary>v4: saved from the CHECKPOINT after a beaten Boss, before a sector was picked: resuming reopens the
        /// choice in the emptied boss room instead of refighting it.</summary>
        public bool checkpoint;

        /// <summary>P12-01: the relics locked in at the run's start. APPENDED (no version bump); legacy saves load none.</summary>
        public List<string> relics = new List<string>();

        /// <summary>v3 -> v4: every v3 run was Rust, Program, Garden in that order. Other versions are left alone.</summary>
        public static void Migrate(RunSnapshot s)
        {
            if (s.version != 3) return;
            s.sectorOrder = new List<int> { (int)SectorId.Rust, (int)SectorId.Program, (int)SectorId.SilentGarden };
            s.version = 4;
        }

        /// <summary>Depth reached by a saved run, for banking it as a loss: v1 (linear map) stored the
        /// depth in nodeIndex; v2+ store it in <see cref="depth"/>.</summary>
        public static int DepthOf(RunSnapshot s) => s.version <= 1 ? s.nodeIndex : s.checkpoint ? s.depth + 1 : s.depth;

        public static void Write(RunSnapshot snapshot)
        {
            try
            {
                SaveSystem.WriteAtomic(SaveSystem.RunSnapshotPath, JsonUtility.ToJson(snapshot));
            }
            catch (Exception ex)
            {
                Debug.LogError($"RunSnapshot.Write: IO error: {ex.Message}");
            }
        }

        /// <summary>Echoes a discarded snapshot banks: v1/v2 stored unbanked Echoes (bank them, BUG-25); v3+ hold
        /// Shards, which are never banked, so bank the normal LOSS result for the depth reached (P4-11).</summary>
        public static int DiscardEchoes(RunSnapshot s) =>
            s.version <= 2 ? s.echoesEarned : RunScaling.EchoResult(DepthOf(s), false);

        /// <summary>The saved snapshot, or null if there is none, it can't be parsed, or it is from
        /// another version. A discarded snapshot first banks <see cref="DiscardEchoes"/> as a lost run
        /// (BUG-25: they used to vanish), then is deleted so it never prompts again.</summary>
        public static RunSnapshot Read()
        {
            RunSnapshot snapshot = SaveSystem.ReadJson<RunSnapshot>(SaveSystem.RunSnapshotPath);
            if (snapshot == null) return null;
            Migrate(snapshot);
            if (snapshot.version == CurrentVersion) return snapshot;

            int echoes = DiscardEchoes(snapshot);
            Debug.LogWarning($"RunSnapshot: discarding version {snapshot.version} snapshot (current {CurrentVersion}); banking its {echoes} Echoes.");
            MetaProgression.EnsureLoaded();
            MetaProgression.AddEchoes(echoes);
            MetaProgression.NoteRunEnded(DepthOf(snapshot), false);
            MetaProgression.Save();
            Delete();
            return null;
        }

        public static void Delete()
        {
            try
            {
                SaveSystem.DeleteWithBackup(SaveSystem.RunSnapshotPath);
            }
            catch (Exception ex)
            {
                Debug.LogError($"RunSnapshot.Delete: IO error: {ex.Message}");
            }
        }
    }
}
