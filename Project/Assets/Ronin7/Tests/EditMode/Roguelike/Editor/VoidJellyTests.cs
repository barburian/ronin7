using System.Linq;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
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

        // ---- the zap ----

        private readonly System.Collections.Generic.List<GameObject> made = new System.Collections.Generic.List<GameObject>();
        private Health player;
        private Camera cam;

        private static object Field(object o, string name) => FieldOf(o, name).GetValue(o);
        private static System.Reflection.FieldInfo FieldOf(object o, string name)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                if (f != null) return f;
            }
            throw new System.MissingFieldException(name);
        }
        private static object Call(object o, string name)
        {
            for (var t = o.GetType(); t != null; t = t.BaseType)
            {
                var m = t.GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly, null, System.Type.EmptyTypes, null);
                if (m != null) return m.Invoke(o, null);
            }
            throw new System.MissingMethodException(name);
        }
        private static void State(JellyEnemy j, string state) => FieldOf(j, "state").SetValue(j, System.Enum.Parse(FieldOf(j, "state").FieldType, state));

        /// <summary>An awake Jelly in Chase with the player's head <paramref name="distance"/> away. The rig root stands far off on purpose.</summary>
        private JellyEnemy Ready(GameObject body, float distance)
        {
            if (player == null)
            {
                foreach (var c in Camera.allCameras) if (c.CompareTag("MainCamera")) c.enabled = false;
                var p = new GameObject("Player") { transform = { position = new Vector3(30f, 0f, 0f) } };
                player = p.AddComponent<Health>();
                cam = new GameObject("Head") { tag = "MainCamera" }.AddComponent<Camera>();
                made.Add(p); made.Add(cam.gameObject);
            }
            var jelly = body.GetComponent<JellyEnemy>();
            jelly.Configure(Def());
            jelly.Equip(EnemyWeaponBuilder.Load("JellyCore"));
            if (Field(jelly, "health") == null) Call(jelly, "Awake");
            FieldOf(jelly, "target").SetValue(jelly, player);
            State(jelly, "Chase");
            FieldOf(jelly, "nextZap").SetValue(jelly, 0f);
            cam.transform.position = body.transform.position + new Vector3(distance, 1.6f, 0f);
            return jelly;
        }

        [TearDown]
        public void ZapTearDown()
        {
            foreach (var g in made) if (g != null) Object.DestroyImmediate(g);
            made.Clear();
            player = null;
        }

        [Test]
        public void Zap_StartsInsideTheRing_AndHitsExactlyInsideIt()
        {
            var jelly = Ready(go, JellyEnemy.ZapRadius + 0.02f);
            Call(jelly, "BeforeStateTick");
            Assert.IsFalse(jelly.Zapping, "outside: no zap");
            cam.transform.position = new Vector3(JellyEnemy.ZapRadius - 0.02f, 1.6f, 0f);
            Call(jelly, "BeforeStateTick");
            Assert.IsTrue(jelly.Zapping);
            Assert.IsFalse(jelly.NextStrike().aoeRadius > 0f, "the kit's shots come next");

            Call(jelly, "TickRing");
            var ring = go.GetComponentsInChildren<LineRenderer>().Single(l => l.enabled && l.name == "BlastRing");
            for (int i = 0; i < ring.positionCount; i++)
            {
                Vector3 d = ring.GetPosition(i) - go.transform.position;
                Assert.AreEqual(JellyEnemy.ZapRadius, new Vector2(d.x, d.z).magnitude, 0.001f, "the ring shows the reach");
            }
            foreach (var (r, hit) in new[] { (JellyEnemy.ZapRadius - 0.01f, true), (JellyEnemy.ZapRadius + 0.01f, false) })
                for (int a = 0; a < 360; a += 45)
                {
                    cam.transform.position = Quaternion.Euler(0f, a, 0f) * Vector3.forward * r + Vector3.up * 1.6f;
                    Assert.AreEqual(hit, (bool)Call(jelly, "IsInLandHitRange"), r + " m, " + a);
                }
            Call(jelly, "TickRing");
            Assert.IsFalse(ring.enabled, "gone at the discharge");
        }

        [Test]
        public void Zap_ReplacesAShotThatIsStillCharging_AndNoShotStartsThatClose()
        {
            var jelly = Ready(go, 3f);
            Call(jelly, "BeginAttack");
            Assert.IsFalse(jelly.Zapping);
            Call(jelly, "BeforeStateTick");
            Assert.AreEqual("Windup", jelly.StateName, "3 m: it shoots");
            cam.transform.position = new Vector3(1f, 1.6f, 0f);
            Call(jelly, "BeforeStateTick");
            Assert.IsTrue(jelly.Zapping);

            Ready(go, 3f);
            Call(jelly, "BeginAttack");
            FieldOf(jelly, "nextZap").SetValue(jelly, float.MaxValue);
            cam.transform.position = new Vector3(1f, 1.6f, 0f);
            Call(jelly, "BeforeStateTick");
            Assert.AreEqual("Chase", jelly.StateName, "zap not ready: the shot is dropped");
            Assert.Greater((float)Field(jelly, "nextAttackTime"), Time.time);
        }

        [Test]
        public void TwoJellies_NeverZapAtOnce()
        {
            var second = Object.Instantiate(go);
            made.Add(second);
            JellyEnemy a = Ready(go, 1f), b = Ready(second, 1f);
            foreach (var j in new[] { a, b }) if (!Health.Active.Contains(j.GetComponent<Health>())) Health.Active.Add(j.GetComponent<Health>());
            try
            {
                Call(a, "BeforeStateTick"); Call(b, "BeforeStateTick");
                Assert.IsTrue(a.Zapping); Assert.IsFalse(b.Zapping);
                State(a, "Recover");
                Call(b, "BeforeStateTick");
                Assert.IsTrue(b.Zapping, "its turn once the first is done");
            }
            finally { Health.Active.Remove(a.GetComponent<Health>()); Health.Active.Remove(b.GetComponent<Health>()); }
        }

        [Test]
        public void Zap_CancelledByStaggerOrDeath_WithItsRingAndArcs([Values("Stagger", "Dead")] string state)
        {
            var jelly = Ready(go, 1f);
            Call(jelly, "BeforeStateTick");
            Call(jelly, "TickRing");
            var ring = go.GetComponentsInChildren<LineRenderer>().Single(l => l.name == "BlastRing");
            Assert.IsTrue(ring.enabled);
            State(jelly, state);
            Call(jelly, "TickRing");
            Assert.IsFalse(ring.enabled);
            Assert.IsFalse(jelly.Zapping);
            Assert.AreEqual(0, JellyArcs.Count(jelly.Phase, 1f));
            State(jelly, "Chase");
            Call(jelly, "BeforeStateTick");
            Assert.IsFalse(jelly.Zapping, "the cooldown runs after a cancel too");
        }

        /// <summary>From the middle of the ring at 2.4 m/s after 0.3 s, also on Hard.</summary>
        [Test]
        public void Zap_CanBeWalkedOutOf([Values(DifficultyMode.Normal, DifficultyMode.Hard)] DifficultyMode mode)
        {
            var d = Def();
            Strike z = JellyEnemy.Zap;
            float warning = Difficulty.Telegraph(d.telegraphTime * z.windup, mode) + d.activeTime * z.active * MeleeAttacker.StrikeFraction;
            Assert.GreaterOrEqual(warning, 0.8f);
            Assert.GreaterOrEqual((warning - 0.3f) * 2.4f, JellyEnemy.ZapRadius);
            Assert.IsFalse(z.Parryable);
            Assert.IsFalse(z.Ranged);
            Assert.GreaterOrEqual(d.recoverTime * z.recovery + d.attackCooldown * z.reload, 1.5f, "the weak window");
            Assert.LessOrEqual(d.damage, JellyEnemy.MaxZapDamage);
        }

        [Test]
        public void Arcs_GrowWithTheCharge_AndAreGoneWhileItIsWeak()
        {
            Assert.AreEqual(JellyArcs.Idle, JellyArcs.Count(MeleeAttacker.PosePhase.None, 0f));
            Assert.Greater(JellyArcs.Count(MeleeAttacker.PosePhase.Windup, 0.6f), JellyArcs.Count(MeleeAttacker.PosePhase.Windup, 0.1f));
            foreach (var p in new[] { MeleeAttacker.PosePhase.Recover, MeleeAttacker.PosePhase.Stagger, MeleeAttacker.PosePhase.Flinch, MeleeAttacker.PosePhase.Dead })
                Assert.AreEqual(0, JellyArcs.Count(p, 1f), p.ToString());
            for (int i = 0; i < 3; i++) Assert.AreEqual(BulletModels.ArcLength, BulletModels.ArcMesh(i).vertices.Max(v => v.z) - BulletModels.ArcMesh(i).vertices.Min(v => v.z), 0.01f);
        }

        [Test]
        public void Arcs_WaitUntilTheBodyHasFadedIn()
        {
            var sway = go.GetComponent<TendrilSway>();
            sway.Bind();
            Assert.IsFalse(sway.FadingIn, "at rest");
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            Ronin7.Audio.Vfx.DeathDissolve.BeginReverse(go, mat);
            Assert.IsTrue(sway.FadingIn, "spawning");
            var fade = go.GetComponent<Ronin7.Audio.Vfx.DeathDissolve>();
            FieldOf(fade, "t").SetValue(fade, 10f);
            // Update ends in Destroy, which edit mode refuses with an error
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Destroy may not be called from edit mode"));
            Call(fade, "Update");
            Assert.IsFalse(sway.FadingIn, "faded in");
            Object.DestroyImmediate(mat);
        }
    }
}
