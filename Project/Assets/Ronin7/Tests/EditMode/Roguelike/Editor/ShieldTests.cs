using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Editor
{
    /// <summary>P8-05: HeavyBreak follows the shield, the shield wears the body's armour material with a white edge, and a swing
    /// that hits it only opens the enemy, it never kills (N0-2). Plus the no-magenta prefab audit.</summary>
    public class ShieldTests
    {
        private const string SpawnTablePath = "Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset";
        private const string Weapons = "Assets/Ronin7/Data/Roguelike/Weapons/EW_";

        private GameObject go;
        private EnemyDefinition copy;
        private GameSettings savedSettings;

        [SetUp] public void SetUp() => savedSettings = GameSettings.Active;

        [TearDown]
        public void TearDown()
        {
            GameSettings.Active = savedSettings;
            if (go != null) Object.DestroyImmediate(go);
            if (copy != null) Object.DestroyImmediate(copy);
        }

        private static EnemyWeaponDefinition W(string n) => AssetDatabase.LoadAssetAtPath<EnemyWeaponDefinition>(Weapons + n + ".asset");

        private static EnemySpawnTable.Entry Entry(string prefab)
        {
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
            if (table == null) Assert.Ignore("Spawn table not built.");
            foreach (var e in table.trash) if (e.prefab.name == prefab) return e;
            Assert.Fail(prefab + " not in the spawn table");
            return null;
        }

        // The spawner's order (A3.1): instantiate inactive -> Configure(per-spawn copy) -> Equip -> activate.
        private Enemy Spawn(string prefab, string main, string off)
        {
            var e = Entry(prefab);
            go = Object.Instantiate(e.prefab);
            copy = Object.Instantiate(e.definition);
            var enemy = go.GetComponent<Enemy>();
            enemy.Configure(copy);
            enemy.Equip(W(main), off != null ? W(off) : null);
            go.SetActive(true);
            // Edit mode skips Awake: run it by hand, as WeaknessRulesTests.Spawn does.
            const System.Reflection.BindingFlags Bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(Health).GetMethod("Awake", Bf).Invoke(go.GetComponent<Health>(), null);
            var posture = go.GetComponent<PostureMeter>();
            if (posture != null)
            {
                typeof(PostureMeter).GetMethod("Awake", Bf).Invoke(posture, null);
                typeof(PostureMeter).GetMethod("OnEnable", Bf).Invoke(posture, null);
            }
            typeof(Enemy).GetMethod("Awake", Bf).Invoke(enemy, null);
            return enemy;
        }

        private Renderer Find(string name)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r.name == name) return r;
            return null;
        }

        [Test]
        public void HeavyBreak_FollowsShield()
        {
            var trooper = Entry("Dominion_Trooper").definition;
            Assert.AreNotEqual(WeaknessKind.HeavyBreak, trooper.weakness, "the Trooper body must not carry HeavyBreak itself");

            Assert.AreEqual(WeaknessKind.HeavyBreak, Spawn("Dominion_Trooper", "Baton", "Shield").Weakness);
            Assert.IsNotNull(go.GetComponent<Health>().DamageFilter, "the shield guard needs the weakness filter");
            TearDown();

            Assert.AreEqual(WeaknessKind.HeavyBreak, Spawn("Ash-World_Scavenger", "Spear", "Shield").Weakness, "any shield-kit body");
            TearDown();

            Assert.AreEqual(WeaknessKind.None, Spawn("Dominion_Trooper", "Sword", null).Weakness, "no shield, no HeavyBreak");
            Assert.AreNotEqual(WeaknessKind.HeavyBreak, trooper.weakness, "Equip must not touch the shared asset");
        }

        [Test]
        public void Shield_UsesWearerArmourFamily()
        {
            var enemy = Spawn("Dominion_Trooper", "Baton", "Shield");
            var shield = Find("Shield");
            Assert.IsNotNull(shield);
            Assert.IsNotNull(enemy.BodyRenderer);
            Assert.AreSame(enemy.BodyRenderer.sharedMaterial, shield.sharedMaterial, "shield must share the body's armour material");
            Assert.IsTrue(AssetDatabase.Contains(shield.sharedMaterial), "a shared asset, not a runtime instance");
            Assert.IsFalse(shield.HasPropertyBlock(), "no MPB tint on the shield (keeps it SRP-batched with the body)");
        }

        private static Color BaseColor(Renderer r)
        {
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            return mpb.GetColor("_BaseColor");
        }

        private static DamageInfo Swing(GameObject on, float damage, float speed) =>
            new DamageInfo(damage, on.transform.position + on.transform.forward * 0.3f + Vector3.up * 1.3f, Vector3.back, null, DamageType.Melee, speed);

        private static void EndSwing(Enemy enemy) => typeof(Enemy).GetField("shieldHitUntil",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(enemy, float.NegativeInfinity);

        [Test]
        public void Shield_HasAWhiteEdge_AndNoStrip()
        {
            Spawn("Dominion_Trooper", "Baton", "Shield");
            Assert.IsNull(Find("WeakSpot"));
            var edge = Find(Enemy.ShieldEdgeName);
            Assert.IsNotNull(edge);
            Bounds shield = Find("Shield").bounds;
            shield.Expand(0.05f);
            Assert.IsTrue(shield.Contains(edge.bounds.min) && shield.Contains(edge.bounds.max), "it sits on the shield's own rim");
            Color c = BaseColor(edge);
            Assert.AreEqual(c.r, c.g, 1e-4f);
            Assert.AreEqual(c.r, c.b, 1e-4f);
            Assert.Greater(c.r, 1f);
        }

        [Test]
        public void HardSwingOnTheShield_OpensIt_NeverKills_TheNextOneDoes()
        {
            var enemy = Spawn("Dominion_Trooper", "Baton", "Shield");
            var health = go.GetComponent<Health>();
            health.ApplyDamage(Swing(go, 9999f, 9f));
            Assert.AreEqual(1f, health.Current, 1e-3f, "a swing on the shield never kills");
            Assert.IsTrue(enemy.IsStaggered, "it knocks the shield aside");
            health.ApplyDamage(Swing(go, 9999f, 9f));
            Assert.IsTrue(health.IsAlive, "the same swing touching twice still does not kill");
            health.ApplyDamage(new DamageInfo(9999f, go.transform.position, Vector3.back, null, DamageType.Status));
            Assert.IsTrue(health.IsAlive, "nor what that swing sets off");
            EndSwing(enemy);
            health.ApplyDamage(Swing(go, 1f, 2f));
            Assert.IsFalse(health.IsAlive, "the second swing cuts, also a light one");
        }

        [Test]
        public void LightSwingOnTheShield_IsCut_ButWearsItDown()
        {
            var enemy = Spawn("Dominion_Trooper", "Baton", "Shield");
            var health = go.GetComponent<Health>();
            float before = health.Current;
            health.ApplyDamage(Swing(go, 10f, 0.5f));
            Assert.AreEqual(10f * WeaknessRules.ShieldResist, before - health.Current, 1e-3f);
            Assert.IsFalse(enemy.IsStaggered);
            int swings = 1;
            while (!enemy.IsStaggered && swings < 30) { EndSwing(enemy); health.ApplyDamage(Swing(go, 10f, 0.5f)); swings++; }
            Assert.That(swings, Is.InRange(3, 15), "light swings open the shield too, just later");
            Assert.IsTrue(health.IsAlive);
        }

        [Test]
        public void ShieldAside_ASwingIsExploited()
        {
            var enemy = Spawn("Dominion_Trooper", "Baton", "Shield");
            var health = go.GetComponent<Health>();
            health.ApplyDamage(Swing(go, 10f, 9f));
            EndSwing(enemy);
            float before = health.Current;
            health.ApplyDamage(Swing(go, 10f, 2f));
            Assert.AreEqual(10f * WeaknessRules.ShieldExploit, before - health.Current, 1e-3f);
        }

        [Test]
        public void ShieldEdge_ReduceFlashes_StaysSteady([Values(false, true)] bool reduce)
        {
            var s = GameSettings.Active; s.ReduceFlashes = reduce; GameSettings.Active = s;
            Spawn("Dominion_Trooper", "Baton", "Shield");
            Color rest = BaseColor(Find(Enemy.ShieldEdgeName));
            go.GetComponent<Health>().ApplyDamage(Swing(go, 1f, 0.5f)); // resisted: "too slow" flickers the edge
            Assert.AreEqual(reduce, rest == BaseColor(Find(Enemy.ShieldEdgeName)));
        }

        [Test]
        public void NoMagentaMaterials_OnEnemyPrefabs()
        {
            var bad = new System.Collections.Generic.List<string>();
            foreach (var folder in new[] { "Assets/Ronin7/Prefabs/Roguelike/Enemies", "Assets/Ronin7/Prefabs/Roguelike/Weapons" })
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials)
                        {
                            string sh = m != null && m.shader != null ? m.shader.name : null;
                            bool ok = sh != null && m.shader.isSupported
                                && (sh.StartsWith("Universal Render Pipeline/") || sh.StartsWith("Ronin7/") || sh.StartsWith("Shader Graphs/"));
                            if (!ok) bad.Add($"{prefab.name}/{r.name}: {(m == null ? "null material" : m.name + " (" + sh + ")")}");
                        }
                }
            Assert.IsEmpty(bad, "magenta (missing/non-URP) materials - run Compose Enemy Weapons (additive):\n" + string.Join("\n", bad));
        }
    }
}
