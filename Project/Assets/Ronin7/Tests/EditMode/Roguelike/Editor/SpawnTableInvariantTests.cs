using System.Collections.Generic;
using NUnit.Framework;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Editor
{
    /// <summary>
    /// Invariants over the SHIPPED <see cref="EnemySpawnTable"/> asset and the baked enemy prefabs it
    /// (and <c>EnemyPrefabBaker</c>) produce. Both are authored by menu items that need a live editor
    /// ("Tools/Space Samurai/Roguelike/Bake Enemy Prefabs" then ".../Build Spawn Table + Room Library"),
    /// so every test here skips gracefully via <see cref="Assert.Ignore"/> when the relevant asset(s)
    /// don't exist yet rather than failing the 842-green baseline on a fresh checkout.
    /// </summary>
    public class SpawnTableInvariantTests
    {
        private const string SpawnTablePath = "Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset";
        private const string BakedEnemyFolder = "Assets/Ronin7/Prefabs/Roguelike/Enemies";

        private static EnemySpawnTable LoadTableOrSkip()
        {
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
            if (table == null || table.trash == null || table.trash.Length == 0)
            {
                Assert.Ignore($"{SpawnTablePath} not built yet — run 'Tools/Space Samurai/Roguelike/" +
                              "Build Spawn Table + Room Library' in a live editor first.");
            }
            return table;
        }

        [Test]
        public void EveryTrashEntry_HasNonNullPrefabAndDefinition_AndPositiveWeightUnlessRetired()
        {
            var table = LoadTableOrSkip();
            foreach (var entry in table.trash)
            {
                Assert.IsNotNull(entry, "EnemySpawnTable.trash contains a null entry.");
                Assert.IsNotNull(entry.prefab, "A trash entry has a null prefab.");
                Assert.IsNotNull(entry.definition, $"Trash entry '{entry.prefab.name}' has a null definition.");
                if (System.Array.IndexOf(RetiredEnemyTests.Retired, entry.definition.name) >= 0) Assert.AreEqual(0, entry.weight, entry.definition.name + " is retired");
                else Assert.Greater(entry.weight, 0, $"Trash entry '{entry.prefab.name}' has weight <= 0.");
            }
        }

        [Test]
        public void EveryBossEntry_HasNonNullPrefabAndDefinition()
        {
            var table = LoadTableOrSkip();
            if (table.bosses == null || table.bosses.Length == 0)
                Assert.Ignore($"{SpawnTablePath} has no boss entries yet.");

            foreach (var entry in table.bosses)
            {
                Assert.IsNotNull(entry, "EnemySpawnTable.bosses contains a null entry.");
                Assert.IsNotNull(entry.prefab, $"Boss entry for sector {entry?.sector} has a null prefab.");
                Assert.IsNotNull(entry.definition, $"Boss entry '{entry.prefab.name}' has a null definition.");
            }
        }

        [Test]
        public void EverySectorZeroToTwo_HasAtLeastOneBoss()
        {
            var table = LoadTableOrSkip();
            if (table.bosses == null || table.bosses.Length == 0)
                Assert.Ignore($"{SpawnTablePath} has no boss entries yet.");

            var sectorsPresent = new HashSet<int>();
            foreach (var entry in table.bosses)
            {
                if (entry != null && entry.prefab != null) sectorsPresent.Add(entry.sector);
            }

            for (int sector = 0; sector <= 2; sector++)
            {
                Assert.IsTrue(sectorsPresent.Contains(sector), $"Sector {sector} has no usable boss entry.");
            }
        }

        [Test]
        public void EveryReferencedPrefab_HasHealthAndEnemyComponents()
        {
            var table = LoadTableOrSkip();
            var checked_ = new HashSet<GameObject>();

            foreach (var entry in table.trash)
            {
                if (entry?.prefab == null || !checked_.Add(entry.prefab)) continue;
                AssertHasHealthAndEnemy(entry.prefab);
            }

            if (table.bosses != null)
            {
                foreach (var entry in table.bosses)
                {
                    if (entry?.prefab == null || !checked_.Add(entry.prefab)) continue;
                    AssertHasHealthAndEnemy(entry.prefab);
                }
            }
        }

        private static void AssertHasHealthAndEnemy(GameObject prefab)
        {
            Assert.IsNotNull(prefab.GetComponent<Ronin7.Combat.Health>(), $"'{prefab.name}' is missing a Health component.");
            Assert.IsNotNull(prefab.GetComponent<Enemy>(), $"'{prefab.name}' is missing an Enemy component.");
        }

        [Test]
        public void EveryBakedEnemyPrefab_RootIsInactive()
        {
            if (!AssetDatabase.IsValidFolder(BakedEnemyFolder))
            {
                Assert.Ignore($"{BakedEnemyFolder} not built yet — run 'Tools/Space Samurai/Roguelike/" +
                              "Bake Enemy Prefabs' in a live editor first.");
            }

            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { BakedEnemyFolder });
            if (guids.Length == 0)
                Assert.Ignore($"{BakedEnemyFolder} contains no baked prefabs yet.");

            // A3.1, load-bearing: Unity skips Awake on an instantiated inactive root, which is the
            // window the roguelike spawner needs to call Enemy.Configure(def) before Awake reads it.
            // A root saved active would silently revert difficulty scaling and posture thresholds to
            // unscaled base stats at every depth — assert it, don't just document it.
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, $"Could not load prefab at {path}.");
                Assert.IsFalse(prefab.activeSelf, $"'{prefab.name}' root must be saved INACTIVE (A3.1) but is active.");
            }
        }

        [Test]
        public void EveryBakedEnemyPrefab_StandsOnItsOwnPivot_AtHumanHeight()
        {
            if (!AssetDatabase.IsValidFolder(BakedEnemyFolder))
            {
                Assert.Ignore($"{BakedEnemyFolder} not built yet — run 'Tools/Space Samurai/Roguelike/" +
                              "Bake Enemy Prefabs' in a live editor first.");
            }

            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { BakedEnemyFolder });
            if (guids.Length == 0)
                Assert.Ignore($"{BakedEnemyFolder} contains no baked prefabs yet.");

            // The regression this guards: EnemyPrefabBaker used to ground the art by lifting the
            // prefab ROOT (~half the body height, because the Tripo meshes pivot at their bounds
            // centre). RunArenaController assigns the root's localPosition wholesale at spawn
            // (arena-local, y=0), so that lift was discarded and every enemy stood half-sunk through
            // the floor with its capsule floating above the visible body. Root pivot = feet, and the
            // body is TargetEnemyHeight (1.8 m) tall — the capsule baked at centre 0.9 assumes both.
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, $"Could not load prefab at {path}.");
                Assert.AreEqual(0f, prefab.transform.localPosition.y, 0.001f,
                    $"'{prefab.name}' root is offset in y — the spawner overwrites that, so the " +
                    "grounding offset belongs on the children, not the root.");

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                try
                {
                    instance.SetActive(true); // baked inactive (A3.1); renderers need to be live to measure
                    instance.transform.position = Vector3.zero;

                    // P4-00b: the real mesh extents - the SMR's padded bounds read 1.8 m around 1.28 m art.
                    Bounds b = Ronin7.EditorTools.EnemyPrefabBaker.ArtBounds(instance);

                    // P3-04: hover drones are 0.8 m art floating 1.4 m above the (still y=0) root pivot.
                    bool drone = prefab.name == "Hunter_Drone" || prefab.name == "Dominion_Scan-Drone";
                    bool jelly = prefab.name == Ronin7.EditorTools.EnemyPrefabBaker.JellyBody; // B6-10: floats too, 1.2 m wide
                    Assert.AreEqual(drone ? 1.4f : jelly ? 0.6f : 0f, b.min.y, 0.02f,
                        $"'{prefab.name}' feet must sit on the root's pivot (y=0), but bounds.min.y is {b.min.y:F3}.");
                    float tall = prefab.name == Ronin7.EditorTools.EnemyPrefabBaker.JuggernautBody ? 1.8f * Ronin7.EditorTools.EnemyPrefabBaker.JuggernautScale // P8-06: huge on purpose
                        : prefab.name == Ronin7.EditorTools.EnemyPrefabBaker.JackalBody ? 1.8f * 1.06f // his ears count in the height
                        : prefab.name == Ronin7.EditorTools.EnemyPrefabBaker.MantisBody ? 1.9f : 1.8f; // his crest
                    Assert.AreEqual(drone ? 0.8f : jelly ? 1.1f : tall, b.size.y, 0.05f,
                        $"'{prefab.name}' must be normalised to adult human height, but is {b.size.y:F3} m tall.");
                }
                finally
                {
                    Object.DestroyImmediate(instance); // A5.2: Destroy is illegal in edit mode
                }
            }
        }

        // ---- BUG-08: every spawnable definition must actually be able to fight ----

        [Test]
        public void EveryDefinition_IsCombatViable()
        {
            var table = LoadTableOrSkip();
            var definitions = new List<(string name, EnemyDefinition def)>();
            foreach (var e in table.trash) if (e != null) definitions.Add((e.prefab != null ? e.prefab.name : "?", e.definition));
            if (table.bosses != null)
                foreach (var b in table.bosses) if (b != null) definitions.Add((b.prefab != null ? b.prefab.name : "?", b.definition));

            foreach (var (name, def) in definitions)
            {
                Assert.IsNotNull(def, $"'{name}' has no definition.");
                Assert.Greater(def.damage, 0f, $"'{name}' ({def.name}) deals no damage.");
                Assert.Greater(def.moveSpeed, 0f, $"'{name}' ({def.name}) cannot move.");
                Assert.GreaterOrEqual(def.maxHealth, 20f, $"'{name}' ({def.name}) is a free kill.");
                Assert.Less(def.attackCooldown, 5f, $"'{name}' ({def.name}) effectively never attacks.");
            }
        }

        [Test]
        public void EveryEliteOnlyEntry_IsTougherThanDepth0Trash()
        {
            var table = LoadTableOrSkip();
            float toughestDepth0 = 0f;
            foreach (var e in table.trash)
                if (e != null && e.definition != null && !e.eliteOnly && e.minDepth == 0)
                    toughestDepth0 = Mathf.Max(toughestDepth0, e.definition.maxHealth);
            if (toughestDepth0 <= 0f) Assert.Ignore("No depth-0 trash in the table.");

            foreach (var e in table.trash)
            {
                if (e == null || e.definition == null || !e.eliteOnly) continue;
                Assert.Greater(e.definition.maxHealth, toughestDepth0,
                    $"Elite-only '{e.prefab.name}' ({e.definition.name}, {e.definition.maxHealth} HP) is no tougher than depth-0 trash ({toughestDepth0} HP).");
            }
        }

        // ---- BUG-10 / P1-10: boss total HP and damage must rise by sector ----

        [Test]
        public void BossTotalHealth_IsMonotonicBySector()
        {
            var table = LoadTableOrSkip();
            if (table.bosses == null || table.bosses.Length < 3) Assert.Ignore("Spawn table lacks 3 boss entries.");

            float prevHp = 0f, prevDmg = 0f;
            for (int sector = 0; sector <= 2; sector++)
            {
                EnemySpawnTable.BossEntry boss = System.Array.Find(table.bosses, b => b != null && b.sector == sector);
                Assert.IsNotNull(boss, $"No boss for sector {sector}.");
                // Boss node = last node of its sector, exactly as RunMapGenerator lays it out.
                int depth = sector * Ronin7.Core.RunMapGenerator.NodesPerSector + Ronin7.Core.RunMapGenerator.NodesPerSector - 1;
                RunArenaController.ScaledStats(boss.definition.maxHealth, boss.definition.damage, depth,
                    Ronin7.Core.RoomKind.Boss, sector, out float hp, out float dmg);

                Assert.Greater(hp, prevHp, $"Boss HP not increasing: sector {sector} ({boss.definition.name}) = {hp:F0} <= previous {prevHp:F0}.");
                Assert.Greater(dmg, prevDmg, $"Boss damage not increasing: sector {sector} ({boss.definition.name}) = {dmg:F1} <= previous {prevDmg:F1}.");
                prevHp = hp;
                prevDmg = dmg;
            }
        }

        private static IEnumerable<EnemyDefinition> TableDefinitions(EnemySpawnTable table)
        {
            foreach (var e in table.trash) yield return e.definition;
            if (table.bosses != null) foreach (var b in table.bosses) yield return b.definition;
        }

        [Test]
        public void EveryDefinition_TelegraphAtLeast055()
        {
            foreach (var d in TableDefinitions(LoadTableOrSkip()))
                Assert.GreaterOrEqual(d.telegraphTime, 0.55f, $"{d.name} telegraph is unreadable in VR.");
        }

        [Test]
        public void RL_Definitions_DoNotReferenceStoryAssets()
        {
            const string Folder = "Assets/Ronin7/Data/Roguelike/Enemies";
            var table = LoadTableOrSkip();
            int count = 0;
            foreach (var d in TableDefinitions(table))
            {
                string path = AssetDatabase.GetAssetPath(d);
                Assert.IsTrue(path.StartsWith(Folder + "/RL_"), $"Spawn table points at non-RL asset {path}.");
                count++;
            }
            Assert.AreEqual(35, count, "Expected 26 trash + 9 boss definitions."); // B6-10 ScrapMantis, VoidJelly; + RustJackal, SlagHauler, ChainMarshal; P13-13: + Broker, Collector, Diver, GlassKnight; P8-06: + Duelist, Juggernaut, Leaper, BannerCommander; P13-09: + StanceMonk, BoneCaller, Sapper; + Kaelen, Aldric, Sever

            foreach (var guid in AssetDatabase.FindAssets("t:EnemyDefinition", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var dep in AssetDatabase.GetDependencies(path, true))
                    Assert.IsFalse(System.IO.Path.GetFileName(dep).StartsWith("Ch"), $"{path} depends on story asset {dep}.");
            }
        }

        // ---- P4-00b (BUG-40): spawn audit + archetype marks ----

        [Test]
        public void EveryTrashArchetype_HasOwnPrefabMeshAndMaterial()
        {
            var table = LoadTableOrSkip();
            var prefabs = new HashSet<GameObject>();
            var meshes = new HashSet<Mesh>();
            var materials = new HashSet<Material>();
            foreach (var e in table.trash)
            {
                var body = e.prefab.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Assert.IsNotNull(body, $"'{e.prefab.name}' has no skinned body.");
                Assert.IsTrue(prefabs.Add(e.prefab), $"'{e.prefab.name}' is used by two trash entries.");
                Assert.IsTrue(meshes.Add(body.sharedMesh), $"'{e.prefab.name}' shares its body mesh with another archetype.");
                Assert.IsTrue(materials.Add(body.sharedMaterial), $"'{e.prefab.name}' shares its body material with another archetype.");
            }
        }

        [Test]
        public void ShippedTable_EveryTrashArchetype_SpawnsOverRealRunMaps()
        {
            var table = LoadTableOrSkip();
            var tally = new int[table.trash.Length];
            for (uint seed = 1; seed <= 200; seed++)
            {
                var map = Ronin7.Core.RunMapGenerator.GenerateGraph(seed);
                foreach (var node in map.Nodes)
                {
                    if (node.Kind != Ronin7.Core.RoomKind.Combat && node.Kind != Ronin7.Core.RoomKind.Elite) continue;
                    var rng = Ronin7.Core.RunRng.ForNode(seed, node.Index); // exactly as RunArenaController seeds it
                    foreach (var r in WaveComposer.Compose(table, node, 6f, Vector3.zero, ref rng)) tally[r.EntryIndex]++;
                }
            }
            var report = new System.Text.StringBuilder("Trash spawns over 200 seeds x every Combat/Elite node:\n");
            for (int i = 0; i < tally.Length; i++) report.Append(table.trash[i].prefab.name).Append(": ").Append(tally[i]).Append('\n');
            TestContext.WriteLine(report);
            for (int i = 0; i < tally.Length; i++)
                if (table.trash[i].weight == 0) Assert.AreEqual(0, tally[i], $"retired '{table.trash[i].prefab.name}' spawned.");
                else Assert.Greater(tally[i], 0, $"'{table.trash[i].prefab.name}' never spawned.\n{report}");
        }

        [Test]
        public void NoBakedMarks_ExceptTrooperColour_A13_9()
        {
            var table = LoadTableOrSkip();
            var colours = new HashSet<Color>();
            foreach (var e in table.trash)
            {
                var so = new SerializedObject(e.prefab.GetComponent<Enemy>());
                var mark = so.FindProperty("archetypeMark").objectReferenceValue as Renderer;
                // P8-05: HeavyBreak follows the shield kit (Enemy.Equip), never a trash body's own definition.
                Assert.AreNotEqual(WeaknessKind.HeavyBreak, e.definition.weakness, $"'{e.prefab.name}' body carries HeavyBreak (P8-05).");
                if (e.prefab.name != "Dominion_Trooper")
                {
                    // A13.8 / A13.9: unmarked - no reference and no ArchetypeMark child left behind.
                    Assert.IsNull(mark, $"'{e.prefab.name}' must be unmarked (A13.9) - run Patch Archetype Prefabs.");
                    foreach (var t in e.prefab.GetComponentsInChildren<Transform>(true))
                        Assert.AreNotEqual(Ronin7.EditorTools.EnemyPrefabBaker.MarkName, t.name, $"'{e.prefab.name}' still has an ArchetypeMark child (A13.9).");
                    continue;
                }
                // P8-02/02b: the slab is no longer baked; only the shield kit (off-hand "Shield") is a guard mark (Enemy.Equip).
                Assert.IsNull(mark, $"'{e.prefab.name}' still has a baked slab - run Compose Enemy Weapons (additive).");
                Assert.IsTrue(colours.Add(so.FindProperty("archetypeColor").colorValue), $"'{e.prefab.name}' mark colour is not unique.");
            }
        }

        // BUG-39: gold (~41 deg) means "open now", so no saturated archetype mark may sit in the yellow band;
        // the weak-point markers are wired on the three archetypes whose tell is a marker.
        [Test]
        public void ArchetypeMarks_AvoidGoldHue_AndWeakPointMarkersWired()
        {
            var table = LoadTableOrSkip();
            foreach (var e in table.trash)
            {
                var so = new SerializedObject(e.prefab.GetComponent<Enemy>());
                if (e.prefab.name == "Coil_Syndicate_Ganger")
                {
                    // A13.8: the Ganger waist ring is removed - no mark reference and no ArchetypeMark child left behind.
                    Assert.IsNull(so.FindProperty("archetypeMark").objectReferenceValue, "Ganger must be unmarked (A13.8).");
                    foreach (var t in e.prefab.GetComponentsInChildren<Transform>(true))
                        Assert.AreNotEqual(Ronin7.EditorTools.EnemyPrefabBaker.MarkName, t.name, "Ganger still has an ArchetypeMark child (A13.8).");
                }
                Color.RGBToHSV(so.FindProperty("archetypeColor").colorValue, out float h, out float sat, out _);
                float deg = h * 360f;
                if (sat > 0.3f) Assert.IsFalse(deg > 25f && deg < 95f, $"'{e.prefab.name}' mark hue {deg:0} deg reads as gold 'open'.");
                // P5-07c: green-less red+blue renders as the missing-shader magenta (and trips the perf probe).
                var c = so.FindProperty("archetypeColor").colorValue; float mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                Assert.IsFalse(mx > 0f && c.g / mx < 0.2f && c.r / mx > 0.5f && c.b / mx > 0.5f, $"'{e.prefab.name}' mark {c} reads as error-shader magenta.");

                int want = e.prefab.name == "Program_Operative_Grunt" || e.prefab.name == Ronin7.EditorTools.EnemyPrefabBaker.MantisBody || e.prefab.name == Ronin7.EditorTools.EnemyPrefabBaker.MarshalBody ? 2
                    : e.prefab.name == "Humanoid_Automaton" || e.prefab.name == "Redaction_Construct" ? 1 : 0;
                var weak = so.FindProperty("weakMarks");
                Assert.AreEqual(want, weak.arraySize, $"'{e.prefab.name}' weak-point markers - run Patch Archetype Prefabs.");
                for (int i = 0; i < weak.arraySize; i++)
                {
                    var r = weak.GetArrayElementAtIndex(i).objectReferenceValue as Renderer;
                    Assert.IsNotNull(r, e.prefab.name);
                    Assert.IsNull(r.GetComponent<Collider>(), e.prefab.name);
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, e.prefab.name);
                }
            }
        }
    }
}
