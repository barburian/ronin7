using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Editor
{
    /// <summary>P3-04 Part B: the shipped RL_ definitions, spawn table and prefabs match the roster spec.</summary>
    public class ArchetypeRosterTests
    {
        private const string Folder = "Assets/Ronin7/Data/Roguelike/Enemies/RL_";

        // (rlName, hp, weakness) from the P3-04 table; Swarmer and (P8-05) the Trooper body are None.
        private static readonly object[][] Roster =
        {
            new object[] { "AshScavenger", 30f, WeaknessKind.None },
            new object[] { "CoilGanger", 70f, WeaknessKind.Recovery },
            new object[] { "DominionTrooper", 80f, WeaknessKind.None }, // P8-05: HeavyBreak follows the shield kit
            new object[] { "ProgramGrunt", 70f, WeaknessKind.Alternating },
            new object[] { "HunterDrone", 35f, WeaknessKind.Reflect },
            new object[] { "ScanDrone", 25f, WeaknessKind.Linchpin },
            new object[] { "HumanoidAutomaton", 160f, WeaknessKind.Backstab },
            new object[] { "IronWarden", 120f, WeaknessKind.ParryGate },
            new object[] { "GraveGuardian", 120f, WeaknessKind.CounterHit },
            new object[] { "RedactionConstruct", 180f, WeaknessKind.PostureOnly },
            new object[] { "DreamGhost", 90f, WeaknessKind.Blink },
            new object[] { "RustJackal", 45f, WeaknessKind.Recovery },
            new object[] { "SlagHauler", 110f, WeaknessKind.Recovery },
            new object[] { "ChainMarshal", 120f, WeaknessKind.Alternating },
            new object[] { "Warden", 450f, WeaknessKind.Backstab },
            new object[] { "Warden_P2", 450f, WeaknessKind.Backstab },
            new object[] { "VaneWraith", 650f, WeaknessKind.Alternating },
            new object[] { "VaneWraith_P2", 650f, WeaknessKind.Blink },
            new object[] { "Maelgorn", 300f, WeaknessKind.HeavyBreak },
            new object[] { "Maelgorn_P2", 300f, WeaknessKind.CounterHit },
            new object[] { "Maelgorn_P3", 300f, WeaknessKind.ParryGate },
            new object[] { "Kerrax", 300f, WeaknessKind.Recovery },
            new object[] { "Kerrax_P2", 300f, WeaknessKind.Recovery },
            new object[] { "Edition", 300f, WeaknessKind.Recovery },
            new object[] { "Edition_P2", 300f, WeaknessKind.ParryGate },
            new object[] { "Kaelen", 300f, WeaknessKind.Recovery },
            new object[] { "Kaelen_P2", 300f, WeaknessKind.Recovery },
            new object[] { "Aldric", 300f, WeaknessKind.Recovery },
            new object[] { "Aldric_P2", 300f, WeaknessKind.Recovery },
            new object[] { "Sever", 300f, WeaknessKind.Alternating },
            new object[] { "Sever_P2", 300f, WeaknessKind.Blink },
            new object[] { "Broker", 300f, WeaknessKind.Reflect },
            new object[] { "Broker_P2", 300f, WeaknessKind.Recovery },
        };

        private static EnemyDefinition L(string n) => AssetDatabase.LoadAssetAtPath<EnemyDefinition>(Folder + n + ".asset");

        [TestCaseSource(nameof(Roster))]
        public void Definition_MatchesSpec(string rlName, float hp, WeaknessKind weakness)
        {
            var d = L(rlName);
            Assert.IsNotNull(d, rlName);
            Assert.AreEqual(hp, d.maxHealth, rlName + " HP");
            Assert.AreEqual(weakness, d.weakness, rlName + " weakness");
            Assert.GreaterOrEqual(d.telegraphTime, 0.55f, rlName + " telegraph");
        }

        [Test]
        public void ArchetypeNumbers_MatchSpec()
        {
            var swarmer = L("AshScavenger");
            Assert.AreEqual(2.7f, swarmer.moveSpeed);
            Assert.AreEqual(0.6f, swarmer.telegraphTime);
            Assert.AreEqual(0.35f, swarmer.activeTime);
            Assert.AreEqual(0.6f, swarmer.attackCooldown);
            Assert.AreEqual(1f, L("CoilGanger").telegraphTime);
            Assert.AreEqual(0.5f, L("CoilGanger").resistMultiplier);
            Assert.AreEqual(2.5f, L("CoilGanger").exploitMultiplier);
            Assert.AreEqual(5.5f, L("DominionTrooper").heavySwingSpeed);
            Assert.AreEqual(0.2f, L("ProgramGrunt").resistMultiplier);
            Assert.AreEqual(0f, L("GraveGuardian").resistMultiplier); // CounterHit: Resisted Idle/Chase (x0)
            Assert.AreEqual(0f, L("Maelgorn_P2").resistMultiplier);
            Assert.AreEqual(1.5f, L("ProgramGrunt").exploitMultiplier);
            var heavy = L("HumanoidAutomaton");
            Assert.AreEqual(18f, heavy.damage);
            Assert.AreEqual(1.2f, heavy.telegraphTime);
            Assert.IsTrue(heavy.superArmor);
            Assert.AreEqual(0.3f, heavy.resistMultiplier);
            Assert.AreEqual(2.5f, heavy.exploitMultiplier);
            var parry = L("IronWarden");
            Assert.AreEqual(2, parry.chainHits);
            Assert.AreEqual(2f, parry.staggerTime);
            Assert.AreEqual(0.1f, parry.resistMultiplier);
            Assert.AreEqual(2f, parry.exploitMultiplier);
            Assert.AreEqual(0.25f, L("RedactionConstruct").postureBreakBonusFraction);
            Assert.AreEqual(1.75f, L("DreamGhost").exploitMultiplier);
            Assert.AreEqual(1f, L("Warden").telegraphTime);
            Assert.AreEqual(2, L("Maelgorn_P3").chainHits);
            Assert.IsTrue(L("Maelgorn_P3").superArmor);
        }

        [Test]
        public void EveryRlArchetype_ExceptSwarmer_HasWeakness()
        {
            var guids = AssetDatabase.FindAssets("t:EnemyDefinition", new[] { "Assets/Ronin7/Data/Roguelike/Enemies" });
            Assert.AreEqual(45, guids.Length); // B6-10 ScrapMantis, VoidJelly; + RustJackal, SlagHauler, ChainMarshal; P13-13: + Broker (+P2), Collector, Diver, GlassKnight; P13-09 bosses: + Kaelen, Aldric, Sever (+P2 each); P8-06: + Duelist, Juggernaut, Leaper, BannerCommander; P13-03: + Kerrax, Edition (+ P2 each); P13-09: + StanceMonk, BoneCaller, Sapper
            foreach (var guid in guids)
            {
                var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                // P8-05: the Trooper body is unweaknessed; its HeavyBreak comes from a rolled shield kit.
                if (d.name == "RL_AshScavenger" || d.name == "RL_DominionTrooper") Assert.AreEqual(WeaknessKind.None, d.weakness, d.name);
                else Assert.AreNotEqual(WeaknessKind.None, d.weakness, d.name);
            }
        }

        [Test]
        public void SpawnTable_WeightsDepthsAndCaps_MatchSpec()
        {
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset");
            Assert.IsNotNull(table);
            void Check(string rl, int weight, int minDepth, int max)
            {
                var e = System.Array.Find(table.trash, t => t.definition.name == "RL_" + rl);
                Assert.IsNotNull(e, rl);
                Assert.AreEqual(weight, e.weight, rl + " weight");
                Assert.AreEqual(minDepth, e.minDepth, rl + " minDepth");
                Assert.AreEqual(max, e.maxPerRoom, rl + " maxPerRoom");
                Assert.IsFalse(e.eliteOnly, rl);
            }
            Check("AshScavenger", 18, 0, 0);
            Check("CoilGanger", 0, 0, 0); // retired 2026-12-22
            Check("DominionTrooper", 12, 0, 0);
            Check("ProgramGrunt", 0, 2, 0); // retired 2026-12-24
            Check("HunterDrone", 10, 2, 0);
            Check("ScanDrone", 6, 4, 1);
            foreach (var n in new[] { "HumanoidAutomaton", "IronWarden", "GraveGuardian", "RedactionConstruct", "DreamGhost" })
                Assert.IsTrue(System.Array.Find(table.trash, t => t.definition.name == "RL_" + n).eliteOnly, n);
        }

        [Test]
        public void ArchetypePrefabs_UseTheirSubclass()
        {
            const string F = "Assets/Ronin7/Prefabs/Roguelike/Enemies/";
            T P<T>(string n) where T : Enemy => AssetDatabase.LoadAssetAtPath<GameObject>(F + n + ".prefab").GetComponent<T>();
            Assert.IsNotNull(P<ChargerEnemy>("Coil_Syndicate_Ganger"));
            Assert.IsNotNull(P<Ronin7.Enemies.RangedEnemy>("Hunter_Drone"));
            Assert.IsNotNull(P<SupportDrone>("Dominion_Scan-Drone"));
            Assert.IsNotNull(P<BlinkEnemy>("Dream_Ghost_Manifestation"));
            Assert.IsNotNull(P<BlinkEnemy>("Vane")); // P3-07: blinks in phase 2 only
        }

        [Test]
        public void BossEntries_WirePhasesAndAdds()
        {
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset");
            EnemySpawnTable.BossEntry B(int sector) => System.Array.Find(table.bosses, b => b.sector == sector);
            string[] Names(EnemySpawnTable.BossEntry b) => System.Array.ConvertAll(b.phases, p => p.name);
            string AddName(EnemySpawnTable.BossEntry b) => table.trash[b.addEntry].definition.name;

            // P13-03: boss.sector = the SectorId it caps.
            CollectionAssert.AreEqual(new[] { "RL_Warden_P2" }, Names(B(2)));
            Assert.AreEqual("RL_AshScavenger", AddName(B(2))); Assert.AreEqual(2, B(2).addCount);
            CollectionAssert.AreEqual(new[] { "RL_Maelgorn_P2", "RL_Maelgorn_P3" }, Names(B(8)));
            Assert.AreEqual("RL_GlassKnight", AddName(B(8))); Assert.AreEqual(1, B(8).addCount);
            CollectionAssert.AreEqual(new[] { "RL_Kerrax_P2" }, Names(B(0)));
            Assert.AreEqual("RL_AshScavenger", AddName(B(0))); Assert.AreEqual(2, B(0).addCount);
            CollectionAssert.AreEqual(new[] { "RL_Edition_P2" }, Names(B(1)));
            Assert.AreEqual(-1, B(1).addEntry);
            // P13-09 13B bosses: arms-out bodies with a held Sword, archetype component, and their sector sheet points at them.
            void Boss13B(SectorId id, string rl, string add, System.Type type)
            {
                var b = B((int)id);
                Assert.IsNotNull(b, rl);
                CollectionAssert.AreEqual(new[] { "RL_" + rl + "_P2" }, Names(b));
                if (add == null) Assert.AreEqual(-1, b.addEntry);
                else { Assert.AreEqual("RL_" + add, AddName(b)); Assert.AreEqual(2, b.addCount); }
                Assert.AreEqual("EW_Sword", b.mainHand.name);
                Assert.AreEqual(type, b.prefab.GetComponent<Enemy>().GetType());
                Assert.AreSame(b.definition, System.Array.Find(table.sectors, s => s.id == id).boss);
            }
            Boss13B(SectorId.IronDojo, "Kaelen", "StanceMonk", typeof(StanceMonk));
            Assert.AreEqual(2, L("Kaelen_P2").chainHits);
            Boss13B(SectorId.BoneCanyon, "Aldric", "AshScavenger", typeof(BoneCaller));
            Assert.AreEqual(0.8f, L("Aldric_P2").attackCooldown);
            Boss13B(SectorId.NinefoldMines, "Sever", "Sapper", typeof(BlinkEnemy));
            Assert.AreEqual(1f, L("Sever").telegraphMaxTime); Assert.IsTrue(L("Sever_P2").blinkBehind);

            var maelgorn = B((int)SectorId.ObsidianThrone); // P13-13: new body, same three phases, still a katana
            Assert.AreEqual("Maelgorn_Boss", maelgorn.prefab.name);
            Assert.AreEqual("EW_Sword", maelgorn.mainHand.name);
            Assert.AreSame(maelgorn.definition, System.Array.Find(table.sectors, s => s.id == SectorId.ObsidianThrone).boss);
            Assert.Greater(maelgorn.prefab.GetComponent<Enemy>().BodyRenderer.sharedMaterial.GetColor("_EmissionColor").r, 1f, "veins glow in the dark Throne");
            Boss13B(SectorId.Tide, "VaneWraith", null, typeof(BlinkEnemy)); // P13-13
            var vane = L("VaneWraith");
            Assert.AreEqual(0.6f, vane.telegraphTime); Assert.AreEqual(1f, vane.telegraphMaxTime);
            Assert.IsTrue(L("VaneWraith_P2").blinkBehind);

            var broker = B((int)SectorId.Velorum); // P13-13: shoots, then draws a baton
            CollectionAssert.AreEqual(new[] { "RL_Broker_P2" }, Names(broker));
            Assert.AreEqual("RL_Collector", AddName(broker)); Assert.AreEqual(2, broker.addCount);
            Assert.AreEqual("EW_Blaster", broker.mainHand.name);
            Assert.IsInstanceOf<BrokerEnemy>(broker.prefab.GetComponent<Enemy>());
            Assert.AreSame(broker.definition, System.Array.Find(table.sectors, s => s.id == SectorId.Velorum).boss);
            Assert.AreEqual(1f, L("Broker").telegraphTime * broker.mainHand.patterns[0].strikes[0].windup, 0.01f, "volley tell");
            Assert.AreEqual(1f, L("Broker_P2").telegraphTime);
        }
    }
}
