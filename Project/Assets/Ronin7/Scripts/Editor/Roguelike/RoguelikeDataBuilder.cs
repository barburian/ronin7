using System.Collections.Generic;
using System.Text;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.EditorTools
{
    /// <summary>
    /// Module 5a — authors the <see cref="EnemySpawnTable"/> (Appendix A's exact prefab -> definition
    /// mapping) and the <see cref="ArenaRoomLibrary"/> (3 biomes: rust/program/garden) at
    /// <c>Assets/Ronin7/Data/Roguelike/</c>. Points at the prefabs <see cref="EnemyPrefabBaker"/> bakes —
    /// run that menu item first, or every entry referencing a missing prefab is skipped with a loud
    /// error rather than shipping a null reference (A5.1 treats a null prefab/definition as ineligible
    /// anyway, so a partially-baked run degrades gracefully instead of crashing this builder).
    ///
    /// Idempotent: re-running finds the existing assets by path and overwrites their fields in place.
    /// </summary>
    public static class RoguelikeDataBuilder
    {
        private const string EnemyPrefabFolder = "Assets/Ronin7/Prefabs/Roguelike/Enemies";
        private const string DataFolder = "Assets/Ronin7/Data";
        private const string RoguelikeDataFolder = DataFolder + "/Roguelike";
        private const string SpawnTablePath = RoguelikeDataFolder + "/EnemySpawnTable.asset";
        private const string RoomLibraryPath = RoguelikeDataFolder + "/ArenaRoomLibrary.asset";
        private const string SurfaceMaterialPath = RoguelikeDataFolder + "/ArenaSurface.mat";
        private const string RoguelikeEnemyFolder = RoguelikeDataFolder + "/Enemies";

        private struct TrashSpec
        {
            public string PrefabName;
            public string DefinitionName; // story source asset (cloned into RL_<RlName>)
            public string RlName;
            public int Weight;
            public int MinDepth;
            public bool EliteOnly;
            public int MaxPerRoom; // 0 = unlimited
        }

        private struct BossSpec
        {
            public string PrefabName;
            public string DefinitionName; // story source asset (cloned into RL_<RlName>)
            public string RlName;
            public int Sector;
            public string[] Phases;  // P3-07: RL names of the later phases, in order
            public string ShooterRl; // trash RL name that shoots during the fight (start + every phase change)
            public string AddRl;     // P3-07: trash RL name called at the first phase change (null = none)
            public int AddCount;
            public string MainHand;  // P13-09: held kit composed onto the fitted socket at spawn (null = baked kit)
        }

        // Appendix A's exact prefab -> definition -> minDepth mapping. Weight favors the lighter/
        // earlier tiers so easy trash stays the common case at low depth while heavy/elite mobs stay
        // rare even once they become eligible (matches the suggested tier column: light > medium/fast
        // > heavy > elite). Weight 0 = retired from every draw (2026-12-22 playtest); keep the entry: boss adds are trash[] indices.
        private static readonly TrashSpec[] TrashSpecs =
        {
            new TrashSpec { PrefabName = "Ash-World_Scavenger",       DefinitionName = "Ch7Scavenger", RlName = "AshScavenger",          Weight = 18, MinDepth = 0, EliteOnly = false },
            new TrashSpec { PrefabName = "Coil_Syndicate_Ganger",     DefinitionName = "Ch9CoilRaider", RlName = "CoilGanger",         Weight = 0, MinDepth = 0, EliteOnly = false },
            new TrashSpec { PrefabName = "Dominion_Trooper",          DefinitionName = "Ch10SyndicateGuard", RlName = "DominionTrooper",    Weight = 12, MinDepth = 0, EliteOnly = false },
            new TrashSpec { PrefabName = "Program_Operative_Grunt",   DefinitionName = "Bandit", RlName = "ProgramGrunt",                Weight = 0, MinDepth = 2, EliteOnly = false },
            new TrashSpec { PrefabName = "Hunter_Drone",              DefinitionName = "Ch11GhostManifestation", RlName = "HunterDrone", Weight = 10, MinDepth = 2, EliteOnly = false },
            new TrashSpec { PrefabName = "Dominion_Scan-Drone",       DefinitionName = "Ch13LabSecurity", RlName = "ScanDrone",       Weight = 6, MinDepth = 4, EliteOnly = false, MaxPerRoom = 1 },
            new TrashSpec { PrefabName = "Humanoid_Automaton",        DefinitionName = "Ch10MineAutomaton", RlName = "HumanoidAutomaton",     Weight = 0,  MinDepth = 2, EliteOnly = true },
            new TrashSpec { PrefabName = "Iron_Dojo_Warden-Cadre",    DefinitionName = "Ch6Caradoc", RlName = "IronWarden",            Weight = 8,  MinDepth = 2, EliteOnly = true },
            new TrashSpec { PrefabName = "Spectral_Grave-Guardian",   DefinitionName = "Ch8Buried", RlName = "GraveGuardian", Weight = 6,  MinDepth = 6, EliteOnly = true },
            new TrashSpec { PrefabName = "Redaction_Construct",       DefinitionName = "Ch13Redactor", RlName = "RedactionConstruct",          Weight = 6,  MinDepth = 7, EliteOnly = true },
            new TrashSpec { PrefabName = "Dream_Ghost_Manifestation", DefinitionName = "Ch11GhostManifestation", RlName = "DreamGhost", Weight = 6,  MinDepth = 8, EliteOnly = true },
        };

        // Appendix A's boss table. Sector = the SectorId the boss caps (A18.4/A18.5, P13-03): Kerrax Rust, the Edition Program,
        // the Warden Silent Garden; P13-13: Vane The Tide, Maelgorn the Obsidian Throne.
        private static readonly BossSpec[] BossSpecs =
        {
            new BossSpec { PrefabName = "The-Warden",    DefinitionName = "Ch8Warden", RlName = "Warden",          Sector = (int)SectorId.SilentGarden, ShooterRl = "AshScavenger",
                           Phases = new[] { "Warden_P2" }, AddRl = "AshScavenger", AddCount = 2 },   // P2 at 50%: 2 Scavengers (a Silent Garden roster type)
            new BossSpec { PrefabName = "Vane",           DefinitionName = "Ch9Vane", RlName = "VaneWraith",        Sector = (int)SectorId.Tide, ShooterRl = "DominionTrooper",
                           Phases = new[] { "VaneWraith_P2" }, MainHand = "Sword" },                                     // P2 blinks behind the player
            new BossSpec { PrefabName = EnemyPrefabBaker.MaelgornBody, DefinitionName = "Ch16MaelgornPhase1", RlName = "Maelgorn", Sector = (int)SectorId.ObsidianThrone, ShooterRl = "DominionTrooper",
                           Phases = new[] { "Maelgorn_P2", "Maelgorn_P3" }, AddRl = "GlassKnight", AddCount = 1, MainHand = "Sword" }, // P2 + 1 Glass Knight (his roster)
            new BossSpec { PrefabName = "Kerrax",         DefinitionName = "Ch4Kerrax", RlName = "Kerrax",             Sector = (int)SectorId.Rust, ShooterRl = "AshScavenger",
                           Phases = new[] { "Kerrax_P2" }, AddRl = "AshScavenger", AddCount = 2 },   // charger; P2 enrages and calls 2 Ash Scavengers
            new BossSpec { PrefabName = "Ronin-7_Edition_Clone", DefinitionName = "Ch12Edition", RlName = "Edition", Sector = (int)SectorId.Program, ShooterRl = "DominionTrooper",
                           Phases = new[] { "Edition_P2" } },                                        // guarding duelist; P2 strikes twice
            // P13-09 (13B): arms-out bodies baked like the regulars (sockets fitted), so the sword is a held kit.
            new BossSpec { PrefabName = "Kaelen",         DefinitionName = "Ch6Kaelen", RlName = "Kaelen",            Sector = (int)SectorId.IronDojo, ShooterRl = "DominionTrooper",
                           Phases = new[] { "Kaelen_P2" }, AddRl = "StanceMonk", AddCount = 2, MainHand = "Sword" }, // stance guard; P2 two-strike chains + 2 Stance Monks
            new BossSpec { PrefabName = "Aldric",         DefinitionName = "Ch11Aldric", RlName = "Aldric",           Sector = (int)SectorId.BoneCanyon, ShooterRl = "AshScavenger",
                           Phases = new[] { "Aldric_P2" }, AddRl = "AshScavenger", AddCount = 2, MainHand = "Sword" }, // bone caller; P2 faster swings + 2 Ash Scavengers he can raise
            new BossSpec { PrefabName = "Sever",          DefinitionName = "Ch10Sever", RlName = "Sever",             Sector = (int)SectorId.NinefoldMines, ShooterRl = "Sapper",
                           Phases = new[] { "Sever_P2" }, AddRl = "Sapper", AddCount = 2, MainHand = "Sword" }, // feinting blinker; P2 blinks behind + 2 Sappers
            new BossSpec { PrefabName = "Broker",         DefinitionName = "Ch2Bodyguard", RlName = "Broker",         Sector = (int)SectorId.Velorum, ShooterRl = "DominionTrooper",
                           Phases = new[] { "Broker_P2" }, AddRl = "Collector", AddCount = 2, MainHand = "Blaster" }, // shoots from 5-7 m; P2 draws a baton (BrokerEnemy) + 2 Collectors
        };

        // P3-04: per-phase boss definitions, wired by BossSpec.Phases (P3-07). Their maxHealth is only a
        // weight: RunArenaController splits BossTargetHealth by maxHealth / sum over all phases.
        private static readonly (string source, string rlName)[] PhaseSpecs =
        {
            ("Ch8Warden", "Warden_P2"),
            ("Ch9Vane", "VaneWraith_P2"),
            ("Ch16MaelgornPhase2", "Maelgorn_P2"),
            ("Ch16MaelgornPhase3", "Maelgorn_P3"),
            ("Ch4Kerrax", "Kerrax_P2"),
            ("Ch12Edition", "Edition_P2"),
            ("Ch6Kaelen", "Kaelen_P2"),
            ("Ch11Aldric", "Aldric_P2"),
            ("Ch10Sever", "Sever_P2"),
            ("Ch2Bodyguard", "Broker_P2"),
        };

        /// <summary>A18.2: one base damage for every boss and phase (RunScaling.BossDamageMultiplier then scales it by position),
        /// so none out-damages another when it comes first.</summary>
        internal const float BossBaseDamage = 20f;

        private static bool IsBoss(string rlName)
        {
            foreach (var b in BossSpecs) if (b.RlName == rlName) return true;
            foreach (var p in PhaseSpecs) if (p.rlName == rlName) return true;
            return false;
        }

        [MenuItem("Tools/Space Samurai/Roguelike/Build Spawn Table + Room Library")]
        public static void BuildSpawnTableAndRoomLibrary()
        {
            EditorUtil.EnsureFolder(RoguelikeDataFolder);
            BuildRoguelikeDefinitions();
            BuildSpawnTable();
            BuildRoomLibrary();
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// P1-02: every spawn-table enemy gets its own RL_ clone of its story definition, so the
        /// roguelike can tune without touching chapter assets. BUG-08: the Dream Ghost and Grave
        /// Guardian sources are not real fighters (Ch11DreamingArchive-style stubs), so they carry
        /// overrides. Re-running re-derives each clone from its source and re-applies the overrides.
        /// </summary>
        private static void BuildRoguelikeDefinitions()
        {
            EditorUtil.EnsureFolder(RoguelikeEnemyFolder);
            foreach (var t in TrashSpecs) EnsureClone(t.DefinitionName, "RL_" + t.RlName, Overrides(t.RlName));
            foreach (var b in BossSpecs) EnsureClone(b.DefinitionName, "RL_" + b.RlName, Overrides(b.RlName));
            foreach (var (source, rlName) in PhaseSpecs) EnsureClone(source, "RL_" + rlName, Overrides(rlName));
        }

        // P1-05 (BUG-18): posture-break threshold as a fraction of max HP.
        private static float PostureFraction(string rlName)
        {
            switch (rlName.Split('_')[0])
            {
                case "Warden": case "VaneWraith": case "Maelgorn": case "Kerrax": case "Edition": case "Kaelen": case "Aldric": case "Sever": case "Broker": return 0.35f; // bosses
                case "HumanoidAutomaton": case "IronWarden":
                case "GraveGuardian": case "RedactionConstruct": return 0.5f;    // heavies
                default: return 0.6f;                                            // trash
            }
        }

        internal static System.Action<EnemyDefinition> Overrides(string rlName)
        {
            var inner = OverridesCore(rlName);
            return d => { inner(d); if (IsBoss(rlName)) d.damage = BossBaseDamage; d.postureMaxFraction = PostureFraction(rlName); MovementAndPose(d, rlName); d.naturalWeapon = IsNatural(rlName); EnemyWeaponBuilder.SetPairStyles(d, "RL_" + rlName); };
        }

        internal static bool IsNaturalPrefab(string prefabName)
        {
            foreach (var t in TrashSpecs) if (t.PrefabName == prefabName) return IsNatural(t.RlName);
            foreach (var b in BossSpecs) if (b.PrefabName == prefabName) return IsNatural(b.RlName);
            return true; // not spawnable: leave alone
        }

        // P8-01 (BUG-54): beasts, wraiths and drones attack with their bodies; every other enemy holds a weapon.
        private static bool IsNatural(string rlName)
        {
            switch (rlName.Split('_')[0])
            {
                case "HunterDrone": case "ScanDrone": case "RedactionConstruct":
                case "GraveGuardian": case "DreamGhost": return true;
                default: return false;
            }
        }

        /// <summary>Test seam: (story source definition, RL name) for every clone this builder makes.</summary>
        internal static IEnumerable<(string source, string rlName)> DefinitionSources()
        {
            foreach (var t in TrashSpecs) yield return (t.DefinitionName, t.RlName);
            foreach (var b in BossSpecs) yield return (b.DefinitionName, b.RlName);
            foreach (var p in PhaseSpecs) yield return p;
        }

        // P1-15 attack-pose data and P2-11 movement tuning per class (unlisted types keep the defaults).
        private static void MovementAndPose(EnemyDefinition d, string rlName)
        {
            switch (rlName.Split('_')[0])
            {
                case "HunterDrone":
                case "ScanDrone": // rigid hulls: whole-rig lunge, floaty glide
                    d.poseArmScale = 0f; d.poseTwistDegrees = 10f; d.poseLeanDegrees = 30f; d.poseWholeBody = true;
                    d.turnRateDegrees = 300f; d.acceleration = 3f; d.deceleration = 3f;
                    break;
                case "Warden":
                case "Maelgorn":
                case "Kerrax":
                case "Edition":
                case "Kaelen":
                case "Aldric":
                case "Sever":
                case "Broker":
                    d.poseTwistDegrees = 35f; d.poseLeanDegrees = 15f;
                    goto case "VaneWraith";
                case "VaneWraith": // bosses: heavier turn and speed ramp
                    d.turnRateDegrees = 150f; d.acceleration = 2.5f; d.deceleration = 4f;
                    break;
            }
        }

        private static System.Action<EnemyDefinition> OverridesCore(string rlName)
        {
            switch (rlName)
            {
                // P3-04 roster (Roguelike-Roadmap.md): HP / speed / timings / weakness straight from the spec table.
                case "AshScavenger": // Swarmer: the teaching enemy, no weakness
                    return d => { d.maxHealth = 30f; d.moveSpeed = 2.7f; d.telegraphTime = 0.6f; d.activeTime = 0.35f; d.attackCooldown = 0.6f; d.weakness = WeaknessKind.None; };
                case "CoilGanger": // Charger: resisted mid-charge, exploited in recovery
                    return d => { d.maxHealth = 70f; d.telegraphTime = 1f; Weak(d, WeaknessKind.Recovery, 0.5f, 2.5f); };
                case "DominionTrooper": // Shield trooper
                    return d => { d.maxHealth = 80f; d.moveSpeed = 2f; d.weakness = WeaknessKind.None; d.heavySwingSpeed = 5.5f; }; // P8-05: HeavyBreak comes from a shield kit (Enemy.Equip)
                case "ProgramGrunt": // Pattern duelist
                    return d => { d.maxHealth = 70f; d.moveSpeed = 1.9f; Weak(d, WeaknessKind.Alternating, 0.2f, 1.5f); };
                case "HunterDrone": // Ranged gunner (RangedEnemy); a deflected bolt kills (Max x exploit)
                    return d => { d.maxHealth = 35f; Weak(d, WeaknessKind.Reflect, 0.15f, 2f); };
                case "ScanDrone": // Support (SupportDrone)
                    return d => { d.maxHealth = 25f; d.weakness = WeaknessKind.Linchpin; };
                case "HumanoidAutomaton": // Armored heavy
                    return d => { d.maxHealth = 160f; d.damage = 18f; d.telegraphTime = 1.2f; d.superArmor = true; Weak(d, WeaknessKind.Backstab, 0.3f, 2.5f); };
                case "IronWarden": // Parry master (BUG-11 keeps super-armor)
                    return d => { d.maxHealth = 120f; d.moveSpeed = 2.15f; d.superArmor = true; d.staggerTime = 2f; d.chainHits = 2; Weak(d, WeaknessKind.ParryGate, 0.1f, 2f); };
                case "GraveGuardian": // Phaser (BUG-08 stub source)
                    return d => { d.maxHealth = 120f; d.moveSpeed = 1.75f; d.weakness = WeaknessKind.CounterHit; d.resistMultiplier = 0f; }; // spec: Resisted Idle/Chase (x0)
                case "RedactionConstruct": // Construct
                    return d => { d.maxHealth = 180f; d.moveSpeed = 1.75f; d.weakness = WeaknessKind.PostureOnly; d.postureBreakBonusFraction = 0.25f; };
                case "DreamGhost": // Teleporter (BUG-08 stub source)
                    return d => { d.maxHealth = 90f; d.damage = 12f; d.moveSpeed = 1.9f; d.attackCooldown = 1.0f; Weak(d, WeaknessKind.Blink, 0.15f, 1.75f); };
                // Bosses. BUG-11: super-armor keeps their windups when hit. Base damage is BossBaseDamage for all (see Overrides).
                case "Warden":
                    return d => { d.maxHealth = 450f; d.moveSpeed = 1.2f; d.superArmor = true; d.telegraphTime = 1f; d.weakness = WeaknessKind.Backstab; };
                case "Warden_P2": // P3-07 adds 2 Scan-Drones at the swap
                    return d => { d.maxHealth = 450f; d.moveSpeed = 1.2f; d.superArmor = true; d.telegraphTime = 1f; d.weakness = WeaknessKind.Backstab; };
                case "VaneWraith": // P3-07 feints: telegraph drawn from 0.6-1.0 s per windup (seeded by the node)
                    return d => { d.maxHealth = 650f; d.moveSpeed = 2f; d.superArmor = true; d.weakness = WeaknessKind.Alternating; d.telegraphTime = 0.6f; d.telegraphMaxTime = 1f; };
                case "VaneWraith_P2": // BlinkEnemy: blinks only under the Blink weakness; behind the player
                    return d => { d.maxHealth = 650f; d.moveSpeed = 2f; d.superArmor = true; Weak(d, WeaknessKind.Blink, 0.15f, 1.75f); d.blinkBehind = true; };
                case "Maelgorn":
                    return d => { d.maxHealth = 300f; d.moveSpeed = 1.8f; d.superArmor = true; d.weakness = WeaknessKind.HeavyBreak; };
                case "Maelgorn_P2":
                    return d => { d.maxHealth = 300f; d.moveSpeed = 1.8f; d.superArmor = true; d.weakness = WeaknessKind.CounterHit; d.resistMultiplier = 0f; };
                case "Maelgorn_P3":
                    return d => { d.maxHealth = 300f; d.moveSpeed = 1.85f; d.superArmor = true; d.chainHits = 2; d.weakness = WeaknessKind.ParryGate; };
                // P13-03. Full arm swing on both (arms-out bodies, P13-03c).
                // Kerrax is a ChargerEnemy: the crouch is the telegraph (red = dodge sideways), the recovery after the lunge is the opening.
                case "Kerrax":
                    return d => { d.maxHealth = 300f; d.moveSpeed = 1.35f; d.superArmor = true; d.telegraphTime = 1f; Weak(d, WeaknessKind.Recovery, 0.3f, 2.5f); };
                case "Kerrax_P2": // enraged: shorter crouch, shorter pause, faster
                    return d => { d.maxHealth = 300f; d.superArmor = true; d.telegraphTime = 0.75f; d.attackCooldown = 0.7f; d.moveSpeed = 1.75f; Weak(d, WeaknessKind.Recovery, 0.3f, 2.5f); };
                // The Edition is a DuelistEnemy: it guards between swings and ripostes, so parry it or punish the recovery.
                case "Edition":
                    return d => { d.maxHealth = 300f; d.superArmor = true; d.telegraphTime = 0.65f; d.moveSpeed = 2f; Weak(d, WeaknessKind.Recovery, 0.3f, 2.5f); };
                case "Edition_P2": // the same blade twice: a two-strike chain only a parry opens
                    return d => { d.maxHealth = 300f; d.superArmor = true; d.telegraphTime = 0.55f; d.moveSpeed = 2f; d.chainHits = 2; Weak(d, WeaknessKind.ParryGate, 0.1f, 2f); };
                // P13-09. Kaelen is a StanceMonk: guards high or low between swings (hit the open half); punish the recovery.
                case "Kaelen":
                    return d => { d.maxHealth = 300f; d.superArmor = true; d.telegraphTime = 0.8f; d.moveSpeed = 2f; Weak(d, WeaknessKind.Recovery, 0.3f, 2.5f); };
                case "Kaelen_P2": // the master's flurry: same guard, two strikes per swing, quicker tell; 2 Stance Monks join
                    return d => { d.maxHealth = 300f; d.superArmor = true; d.telegraphTime = 0.65f; d.moveSpeed = 2f; d.chainHits = 2; Weak(d, WeaknessKind.Recovery, 0.3f, 2.5f); };
                // P13-09. Aldric is a BoneCaller with a sword: he revives a fallen add at half health (the arms-up channel is the opening); punish the recovery.
                case "Aldric":
                    return d => { d.maxHealth = 300f; d.superArmor = true; d.telegraphTime = 1.1f; d.moveSpeed = 1.5f; Weak(d, WeaknessKind.Recovery, 0.3f, 2.5f); };
                case "Aldric_P2": // the knight presses: shorter pause between swings; 2 Ash Scavengers join for him to raise
                    return d => { d.maxHealth = 300f; d.superArmor = true; d.telegraphTime = 1.1f; d.moveSpeed = 1.5f; d.attackCooldown = 0.8f; Weak(d, WeaknessKind.Recovery, 0.3f, 2.5f); };
                // P13-09. Sever is a BlinkEnemy: phase 1 feints like the Vane Wraith (telegraph drawn 0.6-1.0 s, alternating weakness),
                case "Sever":
                    return d => { d.maxHealth = 300f; d.moveSpeed = 2.3f; d.superArmor = true; d.weakness = WeaknessKind.Alternating; d.telegraphTime = 0.6f; d.telegraphMaxTime = 1f; };
                case "Sever_P2": // phase 2 blinks behind the player under the Blink weakness; 2 Sappers join
                    return d => { d.maxHealth = 300f; d.moveSpeed = 2.3f; d.superArmor = true; Weak(d, WeaknessKind.Blink, 0.15f, 1.75f); d.blinkBehind = true; };
                // P13-13. The Broker: a volley opens after 1 s (Blaster burst windup x0.8); five bolts batted back empty the phase, melee works too.
                case "Broker":
                    return d => { d.maxHealth = 300f; d.moveSpeed = 1.5f; d.superArmor = true; d.telegraphTime = 1.25f; d.attackCooldown = 1.5f; Weak(d, WeaknessKind.Reflect, 1f, 0.2f); };
                case "Broker_P2": // the gun is gone: baton at close range, punish the recovery; 2 Collectors join
                    return d => { d.maxHealth = 300f; d.superArmor = true; d.telegraphTime = 1f; d.moveSpeed = 1.9f; Weak(d, WeaknessKind.Recovery, 0.3f, 2.5f); };
                default:
                    return d => { };
            }
        }

        private static void Weak(EnemyDefinition d, WeaknessKind kind, float resist, float exploit)
        {
            d.weakness = kind; d.resistMultiplier = resist; d.exploitMultiplier = exploit;
        }

        private static void EnsureClone(string sourceName, string cloneName, System.Action<EnemyDefinition> tune)
        {
            var source = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DataFolder + "/" + sourceName + ".asset");
            if (source == null)
            {
                Debug.LogError($"[RoguelikeDataBuilder] Source definition '{sourceName}' missing; cannot build {cloneName}.");
                return;
            }
            string path = RoguelikeEnemyFolder + "/" + cloneName + ".asset";
            var clone = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
            if (clone == null)
            {
                clone = Object.Instantiate(source);
                tune(clone);
                AssetDatabase.CreateAsset(clone, path);
            }
            else
            {
                EditorUtility.CopySerialized(source, clone);
                tune(clone);
                EditorUtility.SetDirty(clone);
            }
            clone.name = cloneName;
        }

        /// <summary>One spawn-table boss entry from its spec; null (logged) when the prefab or definition is missing.
        /// <paramref name="trashIndexOf"/> maps a trash RL name to its trash[] index (-1 = absent).</summary>
        private static EnemySpawnTable.BossEntry BossEntryFor(BossSpec spec, System.Func<string, int> trashIndexOf, StringBuilder report)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabFolder + "/" + spec.PrefabName + ".prefab");
            var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(RoguelikeEnemyFolder + "/RL_" + spec.RlName + ".asset");
            if (prefab == null || def == null)
            {
                Debug.LogError($"[RoguelikeDataBuilder] Boss entry '{spec.PrefabName}' (sector {spec.Sector}) skipped — " +
                    (prefab == null ? "baked prefab missing (run Bake Enemy Prefabs first). " : "") +
                    (def == null ? $"EnemyDefinition 'RL_{spec.RlName}' missing." : ""));
                return null;
            }
            var phases = new List<EnemyDefinition>();
            foreach (string rl in spec.Phases ?? new string[0])
            {
                var phase = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(RoguelikeEnemyFolder + "/RL_" + rl + ".asset");
                if (phase != null) phases.Add(phase);
                else Debug.LogError($"[RoguelikeDataBuilder] Boss '{spec.PrefabName}' phase 'RL_{rl}' missing — skipped.");
            }
            int addEntry = spec.AddRl != null ? trashIndexOf(spec.AddRl) : -1;
            if (spec.AddRl != null && addEntry < 0)
                Debug.LogError($"[RoguelikeDataBuilder] Boss '{spec.PrefabName}' adds '{spec.AddRl}' not in the trash table — no adds.");
            report.Append("Boss sector ").Append(spec.Sector).Append(": ").Append(spec.PrefabName)
                  .Append(" -> RL_").Append(spec.RlName).Append(" phases=").Append(phases.Count + 1)
                  .Append(addEntry >= 0 ? $" adds={spec.AddCount}x{spec.AddRl}" : "").Append('\n');
            return new EnemySpawnTable.BossEntry
            {
                prefab = prefab, definition = def, sector = spec.Sector,
                mainHand = spec.MainHand != null ? EnemyWeaponBuilder.Load(spec.MainHand)
                         : spec.PrefabName == EnemyPrefabBaker.ClawedBoss ? EnemyWeaponBuilder.Load("Claws") : null,
                phases = phases.ToArray(), addEntry = addEntry, addCount = addEntry >= 0 ? spec.AddCount : 0,
                shooterEntry = spec.ShooterRl != null ? trashIndexOf(spec.ShooterRl) : -1,
            };
        }

        /// <summary>P13-03 (additive, idempotent): the Kerrax and Ronin Edition bodies, the boss definitions (every boss now shares
        /// <see cref="BossBaseDamage"/>) and the table's boss entries. Existing entries are updated in place and the two new ones
        /// appended, so no boss or trash index moves. Never runs the full spawn-table build.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Sector Bosses (additive)")]
        public static void PatchSectorBosses()
        {
            EnemyPrefabBaker.BakeSectorBosses();
            EditorUtil.EnsureFolder(RoguelikeEnemyFolder);
            foreach (var spec in BossSpecs) EnsureClone(spec.DefinitionName, "RL_" + spec.RlName, Overrides(spec.RlName)); // boss clones only: trash definitions stay as shipped
            foreach (var (source, rlName) in PhaseSpecs) EnsureClone(source, "RL_" + rlName, Overrides(rlName));
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
            var report = new StringBuilder();
            var bosses = new List<EnemySpawnTable.BossEntry>(table.bosses);
            foreach (var spec in BossSpecs)
            {
                var entry = BossEntryFor(spec, rl => System.Array.FindIndex(table.trash, t => t.definition != null && t.definition.name == "RL_" + rl), report);
                if (entry == null) continue;
                int at = bosses.FindIndex(b => b.definition == entry.definition);
                if (at >= 0) bosses[at] = entry; else bosses.Add(entry);
            }
            table.bosses = bosses.ToArray();
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log("[RoguelikeDataBuilder] Sector bosses patched.\n" + report);
        }

        /// <summary>P13-09 (additive, idempotent): ONE 13B boss by RL name: bakes its arms-out body, clones its definition and phases,
        /// and updates or appends its boss entry. No other definition, prefab or entry is touched (indices never move).</summary>
        public static void PatchSector13BBoss(string rlName)
        {
            var spec = System.Array.Find(BossSpecs, b => b.RlName == rlName);
            if (spec.RlName == null) { Debug.LogError("[RoguelikeDataBuilder] No boss spec " + rlName); return; }
            EnemyPrefabBaker.BakeSector13BBoss(spec.PrefabName);
            EnsureClone(spec.DefinitionName, "RL_" + spec.RlName, Overrides(spec.RlName));
            foreach (string phase in spec.Phases) EnsureClone(System.Array.Find(PhaseSpecs, p => p.rlName == phase).source, "RL_" + phase, Overrides(phase));
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
            var report = new StringBuilder();
            var entry = BossEntryFor(spec, rl => System.Array.FindIndex(table.trash, t => t.definition != null && t.definition.name == "RL_" + rl), report);
            if (entry == null) return;
            var bosses = new List<EnemySpawnTable.BossEntry>(table.bosses);
            int at = bosses.FindIndex(b => b.definition == entry.definition);
            if (at >= 0) bosses[at] = entry; else bosses.Add(entry);
            table.bosses = bosses.ToArray();
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log("[RoguelikeDataBuilder] 13B boss patched.\n" + report);
        }

        private static void BuildSpawnTable()
        {
            var report = new StringBuilder();

            var trash = new List<EnemySpawnTable.Entry>();
            var trashIndex = new Dictionary<string, int>(); // RL name -> trash[] index (P3-07 boss adds)
            foreach (var spec in TrashSpecs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabFolder + "/" + spec.PrefabName + ".prefab");
                var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(RoguelikeEnemyFolder + "/RL_" + spec.RlName + ".asset");
                if (prefab == null || def == null)
                {
                    Debug.LogError($"[RoguelikeDataBuilder] Trash entry '{spec.PrefabName}' skipped — " +
                        (prefab == null ? "baked prefab missing (run Bake Enemy Prefabs first). " : "") +
                        (def == null ? $"EnemyDefinition 'RL_{spec.RlName}' missing." : ""));
                    continue;
                }
                trashIndex[spec.RlName] = trash.Count;
                trash.Add(new EnemySpawnTable.Entry
                {
                    prefab = prefab,
                    definition = def,
                    weight = spec.Weight,
                    minDepth = spec.MinDepth,
                    eliteOnly = spec.EliteOnly,
                    maxPerRoom = spec.MaxPerRoom,
                });
                EnemyWeaponBuilder.Assign(trash[trash.Count - 1]); // P8-02 (D-17): default kit
                report.Append(spec.PrefabName).Append(" -> RL_").Append(spec.RlName)
                      .Append(" weight=").Append(spec.Weight).Append(" minDepth=").Append(spec.MinDepth)
                      .Append(spec.EliteOnly ? " eliteOnly" : "").Append('\n');
            }

            var bosses = new List<EnemySpawnTable.BossEntry>();
            foreach (var spec in BossSpecs)
            {
                var entry = BossEntryFor(spec, rl => trashIndex.TryGetValue(rl, out int i) ? i : -1, report);
                if (entry != null) bosses.Add(entry);
            }

            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
            bool isNew = table == null;
            if (isNew) table = ScriptableObject.CreateInstance<EnemySpawnTable>();
            // Keep entries other builders appended (P8-06 Duelist, Juggernaut, Leaper, Banner Commander): TrashSpecs does not list them.
            if (table.trash != null)
                foreach (var old in table.trash)
                    if (old != null && old.definition != null && !trash.Exists(t => t.definition == old.definition)) trash.Add(old);
            table.trash = trash.ToArray();
            EnemyWeaponBuilder.AssignKits(table); // P8-02b: rollable loadouts
            table.bosses = bosses.ToArray();
            if (isNew) AssetDatabase.CreateAsset(table, SpawnTablePath);
            else EditorUtility.SetDirty(table);

            Debug.Log($"[RoguelikeDataBuilder] Spawn table: {trash.Count}/{TrashSpecs.Length} trash entrie(s), " +
                      $"{bosses.Count}/{BossSpecs.Length} boss entrie(s) at {SpawnTablePath}.\n{report}");
        }

        private static void BuildRoomLibrary()
        {
            var library = AssetDatabase.LoadAssetAtPath<ArenaRoomLibrary>(RoomLibraryPath);
            bool isNew = library == null;
            if (isNew) library = ScriptableObject.CreateInstance<ArenaRoomLibrary>();
            library.surfaceMaterial = EnsureSurfaceMaterial();

            // Distinct floor/ceiling/accent per biome; propPrefabs deliberately left empty — the
            // runtime greyboxes when empty (ArenaRoomLibrary.Biome doc), and A5.7 strips MeshColliders
            // from any prop instantiated there regardless, so there's nothing this builder needs to add.
            library.biomes = new[]
            {
                new ArenaRoomLibrary.Biome
                {
                    id = "rust",
                    floorColor = new Color(0.32f, 0.19f, 0.12f),
                    ceilColor = new Color(0.14f, 0.08f, 0.05f),
                    accentColor = new Color(0.95f, 0.45f, 0.15f),
                    propPrefabs = null,
                },
                new ArenaRoomLibrary.Biome
                {
                    id = "program",
                    floorColor = new Color(0.10f, 0.13f, 0.20f),
                    ceilColor = new Color(0.04f, 0.05f, 0.09f),
                    accentColor = new Color(0.25f, 0.75f, 0.95f),
                    propPrefabs = null,
                },
                new ArenaRoomLibrary.Biome
                {
                    id = "garden",
                    floorColor = new Color(0.12f, 0.22f, 0.14f),
                    ceilColor = new Color(0.05f, 0.10f, 0.07f),
                    accentColor = new Color(0.55f, 0.90f, 0.55f),
                    propPrefabs = null,
                },
                // P13-08: 13B biomes, by SectorId (accents mirror SectorText).
                new ArenaRoomLibrary.Biome
                {
                    id = "irondojo",
                    floorColor = new Color(0.20f, 0.10f, 0.09f),
                    ceilColor = new Color(0.08f, 0.05f, 0.05f),
                    accentColor = new Color(0.90f, 0.20f, 0.20f),
                    propPrefabs = null,
                },
                new ArenaRoomLibrary.Biome
                {
                    id = "bonecanyon",
                    floorColor = new Color(0.30f, 0.27f, 0.22f),
                    ceilColor = new Color(0.12f, 0.11f, 0.09f),
                    accentColor = new Color(0.92f, 0.86f, 0.70f),
                    propPrefabs = null,
                },
                new ArenaRoomLibrary.Biome
                {
                    id = "ninefold",
                    floorColor = new Color(0.14f, 0.10f, 0.20f),
                    ceilColor = new Color(0.06f, 0.04f, 0.09f),
                    accentColor = new Color(0.65f, 0.35f, 0.95f),
                    propPrefabs = null,
                },
                // P13-12: 13C biomes.
                new ArenaRoomLibrary.Biome
                {
                    id = "velorum",
                    floorColor = new Color(0.20f, 0.15f, 0.10f),
                    ceilColor = new Color(0.09f, 0.05f, 0.08f),
                    accentColor = new Color(1.00f, 0.78f, 0.25f),
                    propPrefabs = null,
                },
                new ArenaRoomLibrary.Biome
                {
                    id = "tide",
                    floorColor = new Color(0.08f, 0.13f, 0.20f),
                    ceilColor = new Color(0.03f, 0.06f, 0.10f),
                    accentColor = new Color(0.20f, 0.40f, 1.00f),
                    propPrefabs = null,
                },
                new ArenaRoomLibrary.Biome
                {
                    id = "obsidianthrone",
                    floorColor = new Color(0.12f, 0.07f, 0.08f),
                    ceilColor = new Color(0.06f, 0.03f, 0.04f),
                    accentColor = new Color(0.75f, 0.05f, 0.18f),
                    propPrefabs = null,
                },
            };

            if (isNew) AssetDatabase.CreateAsset(library, RoomLibraryPath);
            else EditorUtility.SetDirty(library);

            Debug.Log($"[RoguelikeDataBuilder] Room library: 9 biomes (rust/program/garden/irondojo/bonecanyon/ninefold/velorum/tide/obsidianthrone) at {RoomLibraryPath}.");
        }

        /// <summary>Shipped URP material for the runtime-built room (a player build has no default
        /// primitive material -> magenta). Editor-time Shader.Find is fine; the asset keeps the shader
        /// referenced in the build. Idempotent: an existing asset is reused untouched.</summary>
        private static Material EnsureSurfaceMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SurfaceMaterialPath);
            if (mat != null) return mat;

            var shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null)
            {
                Debug.LogError("[RoguelikeDataBuilder] 'Universal Render Pipeline/Simple Lit' shader not found; ArenaSurface.mat not created.");
                return null;
            }
            mat = new Material(shader) { name = "ArenaSurface" };
            mat.SetColor("_BaseColor", Color.white); // RendererTint MPB overrides per renderer
            AssetDatabase.CreateAsset(mat, SurfaceMaterialPath);
            return mat;
        }

    }
}
