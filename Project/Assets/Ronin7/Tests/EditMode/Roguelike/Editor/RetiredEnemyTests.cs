using System;
using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>2026-12-22 playtest: enemies leave the game (assets kept), and the two rules that made them a problem.</summary>
    public class RetiredEnemyTests
    {
        internal static readonly string[] Retired = { "RL_Juggernaut", "RL_HumanoidAutomaton", "RL_CoilGanger", "RL_ProgramGrunt" /* user, 2026-12-24 */,
            "RL_ScrapMantis" /* B6-10: not retired, waits here until he enters the sectors together with the Void Jelly */, "RL_VoidJelly" /* the same */ };

        private static EnemySpawnTable Table() => AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset");

        [Test]
        public void Retired_NotInAnySector_BossAdd_OrTraining()
        {
            var table = Table();
            foreach (string name in Retired)
            {
                Assert.IsTrue(Array.Exists(table.trash, e => e.definition.name == name), name + " keeps its entry (boss adds are trash[] indices)");
                foreach (var s in table.sectors) Assert.IsFalse(Array.Exists(s.roster, r => r.definition.name == name), s.id + " still lists " + name);
                foreach (var b in table.bosses)
                    if (b.addEntry >= 0) Assert.AreNotEqual(name, table.trash[b.addEntry].definition.name, b.definition.name + " adds");
                foreach (var b in table.bosses)
                    if (b.shooterEntry >= 0) Assert.AreNotEqual(name, table.trash[b.shooterEntry].definition.name, b.definition.name + " shooters");
                Assert.IsFalse(Array.Exists(TrainingSpawner.Pool(table), e => e.definition.name == name), "Training draws " + name);
            }
            Assert.AreEqual(table.trash.Length - Retired.Length, TrainingSpawner.Pool(table).Length);
        }

        [Test]
        public void NoActiveEnemy_HasOnlyUnparryableAttacks_WithAnyKit()
        {
            var table = Table();
            foreach (var e in table.trash)
            {
                if (e.weight <= 0) continue;
                var kits = e.fixedKit || e.definition.naturalWeapon ? new[] { new EnemySpawnTable.Kit { main = e.mainHand, off = e.offHand } } : table.kits;
                foreach (var k in kits)
                    Assert.IsTrue(k.main.patterns.Exists(p => p.strikes.Exists(s => s.Parryable || s.Ranged)), // bolts can be batted back
                        e.definition.name + " + " + k.main.name + ": every attack is dodge-only");
            }
        }

        [Test]
        public void EverySector_FillsItsRooms_FromTheFirstRoom()
        {
            var table = Table();
            foreach (var sheet in table.sectors)
                for (int depth = 0; depth < RunMapGenerator.TotalNodes; depth++)
                    for (uint seed = 1; seed <= 10; seed++)
                    {
                        var node = new RunNode(depth, depth / RunMapGenerator.NodesPerSector, 0, RoomKind.Combat);
                        var rng = new RunRng(seed);
                        var countRng = new RunRng(seed);
                        int want = RunScaling.EnemyCount(depth, RoomKind.Combat, ref countRng);
                        Assert.AreEqual(want, WaveComposer.Compose(table, node, 11f, Vector3.zero, ref rng, sector: sheet).Count, sheet.id + " depth " + depth);
                        rng = new RunRng(seed);
                        var elite = WaveComposer.Compose(table, new RunNode(depth, node.Sector, 0, RoomKind.Elite), 11f, Vector3.zero, ref rng, sector: sheet);
                        Assert.IsTrue(table.trash[elite[0].EntryIndex].eliteOnly, sheet.id + " elite lead at depth " + depth);
                    }
        }
    }
}
