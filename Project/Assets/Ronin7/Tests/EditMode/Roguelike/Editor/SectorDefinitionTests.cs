using System;
using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.EditorTools;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-01: every sector a run can draw is fully wired in the shipped assets.</summary>
    public class SectorDefinitionTests
    {
        private static readonly string[] BiomeIds = { "rust", "program", "garden", "irondojo", "bonecanyon", "ninefold", "velorum", "tide", "obsidianthrone" }; // by SectorId

        /// <summary>Every drawable sector needs a boss, rooms and a sky.</summary>
        private static SectorId[] Drawable()
        {
            var ids = new SectorId[SectorDraw.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = (SectorId)i;
            return ids;
        }

        [Test]
        public void EverySector_HasBiomeRoomsAndItsOwnBoss()
        {
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset");
            var library = AssetDatabase.LoadAssetAtPath<ArenaRoomLibrary>("Assets/Ronin7/Data/Roguelike/ArenaRoomLibrary.asset");
            Assert.AreEqual(Enum.GetValues(typeof(SectorId)).Length, library.biomes.Length, "one biome per sector id, or ForSector wraps");
            foreach (SectorId id in Enum.GetValues(typeof(SectorId))) Assert.AreEqual(BiomeIds[(int)id], library.ForSector((int)id).id);
            foreach (SectorId id in Drawable())
            {
                Assert.IsNotEmpty(library.ForSector((int)id).roomScenes, id + " rooms");
                Assert.IsNotNull(library.ForSector((int)id).skybox, id + " sky");
                SectorDefinition sheet = table.SectorFor(id);
                Assert.IsNotNull(sheet, id + " sheet");
                Assert.IsNotNull(sheet.boss, id + " boss");
                // Any position: the boss follows the sector, not the slot.
                for (int position = 0; position < RunMapGenerator.SectorCount; position++)
                {
                    var rng = new RunRng(1);
                    var spawn = WaveComposer.Compose(table, new RunNode(position * 5 + 4, position, 4, RoomKind.Boss), 11f, Vector3.zero, ref rng, sector: sheet);
                    Assert.AreEqual(1, spawn.Count);
                    Assert.AreSame(sheet.boss, table.bosses[spawn[0].EntryIndex].definition, id + " boss at position " + position);
                }
            }
        }
        private static EnemySpawnTable Table() => AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset");

        [Test]
        public void EverySector_RosterHasTwoRegularsAndAnEliteAtDepthZero()
        {
            var table = Table();
            foreach (SectorId id in Enum.GetValues(typeof(SectorId)))
            {
                SectorDefinition sheet = table.SectorFor(id);
                Assert.IsNotEmpty(sheet.roster, id + " roster");
                int regulars = 0, elites = 0;
                foreach (var r in sheet.roster)
                {
                    var entry = Array.Find(table.trash, t => t.definition == r.definition);
                    Assert.IsNotNull(entry, id + ": " + (r.definition != null ? r.definition.name : "null") + " is not a trash entry");
                    if ((sheet.RosterMinDepth(r.definition, entry.minDepth) ?? 99) > 0) continue;
                    if (entry.eliteOnly) elites++; else regulars++;
                }
                Assert.GreaterOrEqual(regulars, 2, id + " regulars at depth 0");
                Assert.GreaterOrEqual(elites, 1, id + " elites at depth 0");
            }
        }

        [Test]
        public void Compose_OnlySpawnsRosterMembers_AtEveryDepthAndKind()
        {
            var table = Table();
            foreach (SectorId id in Drawable())
            {
                SectorDefinition sheet = table.SectorFor(id);
                int spawned = 0;
                for (uint seed = 1; seed <= 4; seed++)
                    for (int depth = 0; depth <= 14; depth++)
                        foreach (RoomKind kind in new[] { RoomKind.Combat, RoomKind.Elite, RoomKind.DoubleElite })
                        {
                            var rng = new RunRng(seed);
                            foreach (var req in WaveComposer.Compose(table, new RunNode(depth, depth / 5, 0, kind), 11f, Vector3.zero, ref rng, firstRun: seed == 1, swarmRanks: 2, sector: sheet))
                            {
                                Assert.IsNotNull(sheet.RosterMinDepth(table.trash[req.EntryIndex].definition, 0), id + " spawned " + table.trash[req.EntryIndex].definition.name + " off its roster");
                                spawned++;
                            }
                        }
                Assert.Greater(spawned, 0, id.ToString());
            }
        }

        [Test]
        public void BossAdds_AreOnTheirSectorsRoster()
        {
            var table = Table();
            foreach (SectorId id in Drawable())
            {
                SectorDefinition sheet = table.SectorFor(id);
                var boss = Array.Find(table.bosses, b => b.definition == sheet.boss);
                Assert.IsNotNull(boss, id + " boss entry");
                Assert.Greater(boss.phases.Length, 0, id + " boss needs a second phase");
                if (boss.addEntry >= 0)
                    Assert.IsNotNull(sheet.RosterMinDepth(table.trash[boss.addEntry].definition, 0), id + " boss adds a type outside its roster");
                EnemySpawnTable.Entry shooter = table.trash[boss.shooterEntry];
                Assert.IsNotNull(sheet.RosterMinDepth(shooter.definition, 0), id + " boss shooters outside its roster");
                var rng = new Ronin7.Core.RunRng(7u);
                for (int i = 0; i < 20; i++) Assert.IsTrue(table.RollRangedKit(shooter, ref rng).main.ranged, id + " shooters shoot");
            }
        }

        [Test]
        public void EveryBoss_AtEveryPosition_HasTargetHealthAndTheSameBaseDamage()
        {
            var table = Table();
            float[] target = { 900f, 1350f, 2250f };
            foreach (var boss in table.bosses)
            {
                var defs = new System.Collections.Generic.List<EnemyDefinition> { boss.definition };
                defs.AddRange(boss.phases);
                for (int position = 0; position < 3; position++)
                {
                    var weights = defs.ConvertAll(d => d.maxHealth).ToArray();
                    float sum = 0f;
                    foreach (float h in RunArenaController.PhaseHealths(RunScaling.BossTargetHealth(position), weights)) sum += h;
                    Assert.AreEqual(target[position], sum, 0.01f, boss.definition.name + " at position " + position);
                }
                foreach (var d in defs) Assert.AreEqual(RoguelikeDataBuilder.BossBaseDamage, d.damage, d.name + " base damage");
            }
        }

        [Test]
        public void VaneAndMaelgorn_CapTheirOwnSector_AndNoOther()
        {
            var table = Table();
            foreach (var (name, home) in new[] { ("RL_VaneWraith", SectorId.Tide), ("RL_Maelgorn", SectorId.ObsidianThrone) })
            {
                Assert.IsTrue(Array.Exists(table.bosses, b => b.definition.name == name), name + " in table");
                foreach (SectorId id in Drawable()) Assert.AreEqual(id == home, table.SectorFor(id).boss.name == name, id.ToString());
            }
        }
    }
}
