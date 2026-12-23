using NUnit.Framework;
using Ronin7.Audio.Vfx;
using Ronin7.Combat;
using Ronin7.Core;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>
    /// Phase 3 combat-VFX tests: the pool recycles instead of instantiating per call, the controller
    /// subscribes/unsubscribes cleanly with no leaked handlers, and the built prefabs honour the Quest
    /// caps (maxParticles + playOnAwake=false).
    /// </summary>
    public class CombatVfxTests
    {
        [SetUp] public void SetUp() => EventBus.Clear();
        [TearDown] public void TearDown() => EventBus.Clear();

        [Test]
        public void VfxPool_Prewarm_AllocatesOnce_PlayThenAddsNothing()
        {
            var parent = new GameObject("PoolParent").transform;
            var prefab = new GameObject("Fx").AddComponent<ParticleSystem>();
            try
            {
                var pool = new VfxPool(parent, 4);
                pool.Prewarm(null);
                Assert.AreEqual(0, pool.Instantiations);
                pool.Prewarm(prefab);
                pool.Prewarm(prefab);
                Assert.AreEqual(4, pool.Instantiations, "one ring, built at prewarm");
                pool.Play(prefab, Vector3.zero, 5);
                Assert.AreEqual(4, pool.Instantiations, "the first Play mid-fight instantiates nothing");
            }
            finally
            {
                Object.DestroyImmediate(prefab.gameObject);
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        [Test]
        public void VfxPool_ReusesInstances_DoesNotInstantiatePerCall()
        {
            var parent = new GameObject("PoolParent").transform;
            var prefab = new GameObject("Fx").AddComponent<ParticleSystem>();
            try
            {
                const int capacity = 4;
                var pool = new VfxPool(parent, capacity);

                for (int i = 0; i < 12; i++) // 3× the capacity
                    pool.Play(prefab, Vector3.zero, 5);

                // One ring of `capacity` instances was allocated once and reused — never 12.
                Assert.AreEqual(capacity, pool.Instantiations,
                    "VfxPool should allocate exactly `capacity` instances per prefab and recycle them.");
            }
            finally
            {
                Object.DestroyImmediate(prefab.gameObject);
                Object.DestroyImmediate(parent.gameObject);
            }
        }

        [Test]
        public void Controller_SubscribesOnSubscribe_AndUnsubscribesWithNoLeaks()
        {
            var go = new GameObject("CombatVfx");
            var controller = go.AddComponent<CombatVfxController>();
            try
            {
                controller.Subscribe();
                EventBus.Publish(new SwordImpact(Vector3.zero, 5f, null));
                Assert.AreEqual(1, controller.HandledCount, "Handler should fire while subscribed.");

                controller.Unsubscribe();
                EventBus.Publish(new SwordImpact(Vector3.zero, 5f, null));
                Assert.AreEqual(1, controller.HandledCount, "Handler must not fire after Unsubscribe (no leaked delegate).");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Controller_HandlesHitResistedAndWeaknessExploited()
        {
            var go = new GameObject("CombatVfx");
            var controller = go.AddComponent<CombatVfxController>();
            try
            {
                controller.Subscribe();
                EventBus.Publish(new HitResisted(Vector3.zero, null));
                Assert.AreEqual(1, controller.HandledCount);
                EventBus.Publish(new WeaknessExploited(Vector3.zero, null, 1));
                Assert.AreEqual(2, controller.HandledCount);

                controller.Unsubscribe();
                EventBus.Publish(new HitResisted(Vector3.zero, null));
                EventBus.Publish(new WeaknessExploited(Vector3.zero, null, 1));
                Assert.AreEqual(2, controller.HandledCount, "No leaked handlers after Unsubscribe.");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AllVfxPrefabs_AreQuestCapped_AdditiveAndZWriteOff()
        {
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Ronin7/Resources/Vfx" });
            if (guids.Length == 0) Assert.Inconclusive("VFX prefabs not built yet.");
            foreach (var g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var ps = go.GetComponent<ParticleSystem>();
                Assert.LessOrEqual(ps.main.maxParticles, 30, path);
                Assert.IsFalse(ps.collision.enabled || ps.lights.enabled || ps.subEmitters.enabled || ps.trails.enabled, path);
                var mat = go.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                Assert.IsNotNull(mat, path);
                Assert.AreEqual(0f, mat.GetFloat("_ZWrite"), path + " must be ZWrite Off");
            }
        }

        [Test]
        public void DeathDissolve_Progress_WaitsForTopple_ThenRamps()
        {
            Assert.AreEqual(0f, DeathDissolve.Progress(0.2f));
            Assert.AreEqual(0.5f, DeathDissolve.Progress(DeathDissolve.Delay + DeathDissolve.Duration * 0.5f), 1e-4f);
            Assert.AreEqual(1f, DeathDissolve.Progress(5f));
        }

        [Test]
        public void SavedEffectMaterials_Exist()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>("Assets/Ronin7/Resources/Vfx/MirrorGhost.mat") == null)
                Assert.Inconclusive("Run Build Combat VFX Prefabs.");
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Material>("Assets/Ronin7/Resources/Vfx/EnemyPBR_Dissolve.mat"));
        }

        [Test]
        public void EmitCount_ScalesWithParticleScale()
        {
            float old = GraphicsRuntime.ParticleScale;
            try
            {
                GraphicsRuntime.ParticleScale = 1f;
                Assert.AreEqual(20, CombatVfxController.ScaledCount(20));
                GraphicsRuntime.ParticleScale = 0.4f;
                Assert.AreEqual(8, CombatVfxController.ScaledCount(20));
                Assert.AreEqual(1, CombatVfxController.ScaledCount(1));
            }
            finally { GraphicsRuntime.ParticleScale = old; }
        }

        [Test]
        public void BuiltPrefab_IsQuestCapped_AndNotPlayOnAwake()
        {
            const string path = "Assets/Ronin7/Resources/Vfx/SwordSpark.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
                Assert.Inconclusive("VFX prefabs not built yet — run Tools/Space Samurai/Art/Build Combat VFX Prefabs.");

            var ps = prefab.GetComponent<ParticleSystem>();
            Assert.IsNotNull(ps, "Built VFX prefab must carry a ParticleSystem.");
            var main = ps.main;
            Assert.LessOrEqual(main.maxParticles, 30, "maxParticles must stay within the Quest budget (≤30).");
            Assert.IsFalse(main.playOnAwake, "VFX prefab must not play on awake (the pool drives it).");
            Assert.LessOrEqual(main.startLifetime.constantMax, 0.4f, "Lifetime must be short (≤0.4s).");
        }

        [Test]
        public void BladeTrail_EmitsOnlyAbove2ms_AndStaysUnder60Vertices()
        {
            Assert.IsFalse(Ronin7.Player.BladeTrailDriver.ShouldEmit(2f));
            Assert.IsTrue(Ronin7.Player.BladeTrailDriver.ShouldEmit(2.1f));
            // vertices = speed * time / minVertexDistance, at the fastest swing
            float verts = Ronin7.Player.BladeTrailDriver.TopSpeed * Ronin7.Player.BladeTrailDriver.TrailTime / Ronin7.Player.BladeTrailDriver.MinVertexDistance;
            Assert.LessOrEqual(verts, 60.01f);
        }

        [Test]
        public void VfxPool_SharedBursts_ReuseTheLiveInstance()
        {
            var parent = new GameObject("PoolParent").transform;
            var prefab = new GameObject("Fx").AddComponent<ParticleSystem>();
            try
            {
                var pool = new VfxPool(parent, 4);
                for (int i = 0; i < 3; i++) pool.Play(prefab, new Vector3(i, 0, 0), 3, shared: true);
                int busy = 0;
                foreach (Transform c in parent) if (c.GetComponent<ParticleSystem>().particleCount > 0) busy++;
                Assert.AreEqual(1, busy, "Simultaneous shared bursts (G6 spawn beams) must be one draw, not one per enemy.");
            }
            finally { Object.DestroyImmediate(prefab.gameObject); Object.DestroyImmediate(parent.gameObject); }
        }

        [Test]
        public void DeathDissolve_BeginReverse_UntexturedEnemy_DoesNotThrow()
        {
            var enemy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var bodyMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); // _BaseMap with no texture (drones)
            var dissolve = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            try
            {
                var r = enemy.GetComponent<Renderer>();
                r.sharedMaterial = bodyMat;
                Assert.DoesNotThrow(() => DeathDissolve.BeginReverse(enemy, dissolve),
                    "A throw here escapes EventBus.Publish and aborts RunArenaController.Activate.");
                Assert.AreSame(dissolve, r.sharedMaterial);
            }
            finally { Object.DestroyImmediate(enemy); Object.DestroyImmediate(bodyMat); Object.DestroyImmediate(dissolve); }
        }

        [Test]
        public void DeathDissolve_KilledDuringSpawnFade_DeathDissolveTakesOver()
        {
            var enemy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var bodyMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var dissolve = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            try
            {
                var r = enemy.GetComponent<Renderer>();
                r.sharedMaterial = bodyMat;
                DeathDissolve.BeginReverse(enemy, dissolve);
                DeathDissolve.Begin(enemy, dissolve);

                var all = enemy.GetComponents<DeathDissolve>();
                Assert.AreEqual(1, all.Length, "the spawn fade is gone");
                Assert.IsFalse(all[0].IsReverse, "the death dissolve runs instead of being skipped");
                Assert.AreSame(dissolve, r.sharedMaterial);

                DeathDissolve.BeginReverse(enemy, dissolve); // a spawn fade never replaces a death
                Assert.IsFalse(enemy.GetComponent<DeathDissolve>().IsReverse);
            }
            finally { Object.DestroyImmediate(enemy); Object.DestroyImmediate(bodyMat); Object.DestroyImmediate(dissolve); }
        }

        [Test]
        public void DeathDissolve_BodyRaisedAfterItEnded_IsSeenAgain()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var enemy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var bodyMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            var dissolve = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            try
            {
                var r = enemy.GetComponent<Renderer>();
                r.sharedMaterial = bodyMat;
                void Finish() // one Update past the end
                {
                    var d = enemy.GetComponent<DeathDissolve>();
                    typeof(DeathDissolve).GetField("t", F).SetValue(d, 5f);
                    typeof(DeathDissolve).GetMethod("Update", F).Invoke(d, null);
                }
                for (int life = 0; life < 2; life++) // raised, killed and raised again
                {
                    DeathDissolve.Begin(enemy, dissolve);
                    Finish();
                    Assert.IsFalse(r.enabled, "a dissolved corpse is hidden");

                    DeathDissolve.BeginReverse(enemy, dissolve);
                    Assert.IsTrue(r.enabled, "a raised body is drawn");
                    var fade = enemy.GetComponent<DeathDissolve>();
                    Assert.IsTrue(fade.IsReverse);
                    typeof(DeathDissolve).GetMethod("RestoreOriginals", F).Invoke(fade, null); // the fade's end; Destroy needs play mode
                    Object.DestroyImmediate(fade);
                    Assert.AreSame(bodyMat, r.sharedMaterial, "and wears its own material");
                }
            }
            finally { Object.DestroyImmediate(enemy); Object.DestroyImmediate(bodyMat); Object.DestroyImmediate(dissolve); }
        }

        [Test]
        public void DeathDissolve_BurnsFromTheCut_AndARaisedBodyDropsIt()
        {
            var enemy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var dissolve = new Material(Shader.Find("Ronin7/EnemyDissolve"));
            var mpb = new MaterialPropertyBlock();
            Vector4 Cut() { enemy.GetComponent<Renderer>().GetPropertyBlock(mpb); return mpb.GetVector("_Cut"); }
            try
            {
                var at = new Vector3(0.2f, 1.4f, 0.1f);
                DeathDissolve.Begin(enemy, dissolve, false, at);
                Assert.Less(Vector4.Distance(new Vector4(at.x, at.y, at.z, 1f), Cut()), 1e-4f);

                enemy.GetComponent<DeathDissolve>().enabled = false; // the burn ended
                DeathDissolve.BeginReverse(enemy, dissolve);
                Assert.AreEqual(0f, Cut().w, "a raise is the violet spawn fade, not a burn");

                Object.DestroyImmediate(enemy.GetComponent<DeathDissolve>());
                DeathDissolve.Begin(enemy, dissolve, false, new Vector3(50f, 0f, 0f));
                Assert.Less(Cut().x, 1f, "a hit point far off the body falls back to the chest");
            }
            finally { Object.DestroyImmediate(enemy); Object.DestroyImmediate(dissolve); }
        }

        [Test]
        public void ImpactDecals_NeverExceedSixteenLive_AndExpire()
        {
            var parent = new GameObject("Decals").transform;
            var mat = new Material(Shader.Find("Hidden/InternalErrorShader"));
            try
            {
                var d = new ImpactDecals(parent, mat);
                for (int i = 0; i < 40; i++) d.Place(new Vector3(i, 0, 0), Vector3.up, 0f);
                Assert.AreEqual(16, d.Live);
                Assert.AreEqual(16, parent.childCount, "Pooled: 16 quads, never one per hit.");
                Assert.IsFalse(d.Tick(ImpactDecals.Life + 0.1f));
                Assert.AreEqual(0, d.Live);
            }
            finally { Object.DestroyImmediate(parent.gameObject); Object.DestroyImmediate(mat); }
        }

        [Test]
        public void Afterimage_CapturesMeshes_FadesOutAfterPointThreeSeconds()
        {
            var parent = new GameObject("Ghosts").transform;
            var src = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mat = new Material(Shader.Find("Hidden/InternalErrorShader"));
            try
            {
                var a = new Afterimage(parent, mat);
                a.Capture(new[] { src.transform });
                Assert.AreEqual(1, a.PartCount);
                Assert.IsFalse(a.Visible, "Hidden until the rig lands.");
                a.Show(0f);
                Assert.IsTrue(a.Tick(0.1f));
                Assert.IsFalse(a.Tick(Afterimage.FadeTime + 0.01f));
                Assert.IsFalse(a.Visible);
            }
            finally { Object.DestroyImmediate(parent.gameObject); Object.DestroyImmediate(src); Object.DestroyImmediate(mat); }
        }

        [Test]
        public void BoonTint_EpicIsMagenta_AndShellSpecMatchesRoadmap()
        {
            var epic = CombatVfxController.BoonTint(BoonRarity.Epic);
            Assert.Greater(epic.r, 200); Assert.Less(epic.g, 100); Assert.Greater(epic.b, 140);
            Assert.AreEqual(1.2f, UnbrokenShell.Radius);
            Assert.AreEqual(0.4f, UnbrokenShell.Duration);
        }

        [Test]
        public void Controller_HandlesPhaseStepSkillWorldHitSpawnAndBoon()
        {
            var go = new GameObject("CombatVfx");
            var c = go.AddComponent<CombatVfxController>();
            try
            {
                c.Subscribe();
                EventBus.Publish(new PhaseStepStarted(Vector3.zero));
                EventBus.Publish(new SkillVfx(SkillVfx.ChargedSlash, Vector3.zero, Vector3.forward));
                EventBus.Publish(new SwordWorldHit(Vector3.zero, Vector3.up));
                EventBus.Publish(new EnemyActivated(null));
                EventBus.Publish(new BoonChosen("none"));
                Assert.AreEqual(5, c.HandledCount);
                c.Unsubscribe();
                EventBus.Publish(new SwordWorldHit(Vector3.zero, Vector3.up));
                Assert.AreEqual(5, c.HandledCount);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void EnergyWave_FliesForward_NeverStartsOnTheEyes_ThenHides()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Resources/VfxShell/EnergyWave.prefab");
            Assert.IsNotNull(prefab, "Run Build Energy Wave.");
            var parent = new GameObject("Waves").transform;
            try
            {
                var w = new WaveFx(parent, prefab, WaveFx.Blue);
                var t = parent.GetChild(0);
                w.Play(Vector3.up, Vector3.forward, 1f, 1f, 1.3f, 6f, 0.4f, 0f, false);
                Assert.AreEqual(WaveFx.StartAhead, t.position.z, 1e-4f);
                Assert.IsTrue(w.Tick(0.2f));
                Assert.AreEqual(3f, t.position.z, 1e-3f);
                Assert.IsFalse(w.Tick(0.41f));
                Assert.IsFalse(t.gameObject.activeSelf);
            }
            finally { Object.DestroyImmediate(parent.gameObject); }
        }

        [Test]
        public void ShellPrefabAndCrescent_AreBuilt()
        {
            var shell = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Resources/VfxShell/UnbrokenShell.prefab");
            if (shell == null) Assert.Inconclusive("Run Build Combat VFX Prefabs.");
            Assert.IsNotNull(shell.GetComponent<MeshFilter>().sharedMesh);
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ronin7/Resources/Vfx/SlashCrescent.prefab"));
        }

        [Test]
        public void Parry_ReduceFlashes_DropsHdrFlash_KeepsLdrRing()
        {
            Assert.AreEqual(0, CombatVfxController.DeflectFlashCount(true));
            Assert.Greater(CombatVfxController.DeflectFlashCount(false), 0);
            Assert.IsFalse(CombatVfxController.ParryRingTint(false).HasValue, "normal: prefab colour");
            Color32 c = CombatVfxController.ParryRingTint(true).Value;
            Assert.IsTrue(c.g < 255 && c.b < 255, "reduced: a plain LDR tint replaces the HDR start colour");
        }
    }
}
