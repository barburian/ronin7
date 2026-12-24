using System.Linq;
using NUnit.Framework;
using Ronin7.EditorTools;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>B6-10: the Void Jelly's body, attacks, glow and weak window.</summary>
    public class VoidJellyTests
    {
        private GameObject go;

        [SetUp]
        public void SetUp()
        {
            go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Prefabs/Roguelike/Enemies/" + EnemyPrefabBaker.JellyBody + ".prefab"));
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Assert.IsNotInstanceOf<MeshCollider>(c);
        }

        [TearDown] public void TearDown() => Object.DestroyImmediate(go);

        private static EnemyDefinition Def() => AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/Ronin7/Data/Roguelike/Enemies/RL_VoidJelly.asset");

        [Test]
        public void Kit_IsAFanAndARing_FromTheCore()
        {
            var kit = EnemyWeaponBuilder.Load("JellyCore");
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>("Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset");
            Assert.IsFalse(table.kits.Any(k => k.main == kit || k.off == kit), "never rolled");
            var strikes = kit.patterns.SelectMany(p => p.strikes).ToArray();
            CollectionAssert.AreEqual(new[] { (3, 28f), (6, 360f) }, strikes.Select(s => (s.Shots, s.spread)).ToArray());
            Assert.IsTrue(strikes.All(s => s.Ranged && s.reload > 0f));

            var enemy = go.GetComponent<JellyEnemy>();
            enemy.Configure(Def());
            enemy.Equip(kit);
            Assert.IsTrue(enemy.NextStrike().Shots > 1, "the kit's shots, not the drone's bolt");
            Vector3 core = SettingsPanelBuilder.FindChildByName(go.transform, EnemyWeaponDefinition.TipName).position;
            Assert.That(core.y, Is.InRange(1.25f, 1.6f));
            Assert.Greater(core.z, 0.35f, "in front");
        }

        [Test]
        public void EveryTendril_HasItsBones_AndTheCapsuleCoversTheBell()
        {
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.AreEqual(1 + 2 * 14, smr.bones.Length);
            Assert.AreEqual(14, go.GetComponentsInChildren<Transform>(true).Count(t => t.name == TendrilSway.TipName));
            Bounds art = EnemyPrefabBaker.ArtBounds(go);
            Assert.AreEqual(1.2f, Mathf.Max(art.size.x, art.size.z), 0.02f);
            Assert.AreEqual(0.6f, art.min.y, 0.02f);
            var cap = go.GetComponent<CapsuleCollider>();
            float s = go.transform.localScale.y, top = (cap.center.y + cap.height * 0.5f) * s, bottom = (cap.center.y - cap.height * 0.5f) * s;
            Assert.AreEqual(art.max.y, top, 0.03f);
            Assert.Less(bottom, 0.85f, "upper tendrils too");
        }

        [Test]
        public void Tendrils_TrailBehindTheFlight_AndSwayAtRest()
        {
            var sway = go.GetComponent<TendrilSway>();
            go.GetComponent<HoverMotion>().Bind();
            sway.Bind();
            var tips = go.GetComponentsInChildren<Transform>(true).Where(t => t.name == TendrilSway.TipName).ToArray();
            float Behind() => tips.Average(t => go.transform.InverseTransformPoint(t.position).z);
            sway.Tick(1f / 72f);
            float rest = Behind();
            Vector3 first = tips[0].position;
            for (int i = 0; i < 60; i++) sway.Tick(1f / 72f);
            Assert.Greater((tips[0].position - first).magnitude, 0.005f, "alive at rest");
            for (int i = 0; i < 72; i++) { go.transform.position += Vector3.forward * (1.6f / 72f); sway.Tick(1f / 72f); }
            Assert.Less(Behind(), rest - 0.08f);
        }

        [Test]
        public void Glow_ChargesThenGoesDark_AndIsSteadyWithReduceFlashes()
        {
            float G(MeleeAttacker.PosePhase p, float t, bool reduce = false) => JellyEnemy.GlowFor(p, t, 1.6f, reduce);
            Assert.AreEqual(1f, G(MeleeAttacker.PosePhase.None, 0f));
            Assert.Less(G(MeleeAttacker.PosePhase.Windup, 0.8f), G(MeleeAttacker.PosePhase.Windup, 1.5f));
            Assert.Greater(G(MeleeAttacker.PosePhase.Strike, 0f), 3f);
            foreach (bool reduce in new[] { false, true })
            {
                Assert.Less(G(MeleeAttacker.PosePhase.Recover, 0.1f, reduce), 0.1f, "dark");
                Assert.Less(G(MeleeAttacker.PosePhase.Recover, 1.2f, reduce), 0.1f, "still dark");
                Assert.AreEqual(1f, G(MeleeAttacker.PosePhase.Recover, 1.6f, reduce), 0.01f);
            }
            for (float t = 0f; t <= 1.6f; t += 0.1f) Assert.AreEqual(1f, G(MeleeAttacker.PosePhase.Windup, t, true));
            Assert.AreEqual(1f, G(MeleeAttacker.PosePhase.Strike, 0f, true));
        }

        /// <summary>Long enough to run in from its shooting distance and cut, and no attack starts inside it.</summary>
        [Test]
        public void WeakWindow_IsLongEnoughToUse()
        {
            var d = Def();
            Assert.AreEqual(WeaknessKind.Recovery, d.weakness);
            Assert.Greater(d.exploitMultiplier, 1f);
            foreach (var s in EnemyWeaponBuilder.Load("JellyCore").patterns.SelectMany(p => p.strikes))
                Assert.GreaterOrEqual(d.recoverTime * s.recovery + d.attackCooldown * s.reload, 1.5f);
        }
    }
}
