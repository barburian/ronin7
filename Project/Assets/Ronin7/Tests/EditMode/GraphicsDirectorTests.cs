using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Flow;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>
    /// Verifies the one place the look dials up/down: <see cref="GraphicsDirector.SetQuality"/> must
    /// push the matching <see cref="GraphicsRuntime"/> snapshot that the combat VFX storm and the
    /// plasma-blade lights read. (Bloom itself lives on a runtime Volume built in Awake, which the
    /// editor test harness doesn't run — that part is the owed in-headset/play-mode check.)
    /// </summary>
    public class GraphicsDirectorTests
    {
        private GraphicsDirector director;

        [SetUp]
        public void SetUp()
        {
            director = new GameObject("GraphicsDirector (test)").AddComponent<GraphicsDirector>();
        }

        [TearDown]
        public void TearDown()
        {
            if (director != null) Object.DestroyImmediate(director.gameObject);
        }

        [Test]
        public void SetQuality_Low_DampensParticlesAndDisablesBladeLights()
        {
            director.SetQuality(GraphicsQuality.Low);

            Assert.AreEqual(GraphicsQuality.Low, GraphicsRuntime.Quality);
            Assert.Less(GraphicsRuntime.ParticleScale, 1f, "Low tier should thin the particle storm.");
            Assert.IsFalse(GraphicsRuntime.BladeLightsEnabled, "Low tier should drop blade point-lights.");
        }

        [Test]
        public void SetQuality_High_FullParticlesAndBladeLights()
        {
            director.SetQuality(GraphicsQuality.High);

            Assert.AreEqual(GraphicsQuality.High, GraphicsRuntime.Quality);
            Assert.AreEqual(1f, GraphicsRuntime.ParticleScale, 1e-4f);
            Assert.IsTrue(GraphicsRuntime.BladeLightsEnabled);
        }

        /// <summary>Quest SetPass budget: enemies and weapons draw before the room shell, the neon trim after it.
        /// Interleaved, each switch splits the shell's SRP batches.</summary>
        [Test]
        public void OpaqueQueues_KeepTheRoomShellInOneRun()
        {
            string pipeline = Shader.globalRenderPipeline;
            Shader.globalRenderPipeline = "UniversalPipeline"; // empty in batch mode until the first render: shaders then report their fallback's queue
            try
            {
                int shell = Shader.Find("Universal Render Pipeline/Lit").renderQueue;
                Assert.Less(Shader.Find("Ronin7/GrittyCyber").renderQueue, shell);
                Assert.Less(VrUiMaterials.SharedUnlit.renderQueue, shell);
                Assert.Greater(Shader.Find("Ronin7/CyberNeon").renderQueue, shell);
                foreach (string part in new[] { "Brass", "Grip", "Steel" })
                {
                    var mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>($"Assets/Ronin7/Art/Materials/EnemyWeapons/EnemyWeapon_{part}.mat");
                    Assert.Less(mat.renderQueue, shell, part);
                    Assert.Less(mat.GetFloat("_QueueOffset"), 0f, part + ": URP resets the queue to 2000 + offset on import");
                }
            }
            finally { Shader.globalRenderPipeline = pipeline; }
        }

        [TestCase(GraphicsDirector.DeviceTier.PCVR, true)]
        [TestCase(GraphicsDirector.DeviceTier.Quest3, true)]
        [TestCase(GraphicsDirector.DeviceTier.Quest2, false)]
        public void PostEnabledFor_Tier(GraphicsDirector.DeviceTier tier, bool expected)
        {
            Assert.AreEqual(expected, GraphicsDirector.PostEnabledFor(tier));
        }

        [TestCase(false, "anything", GraphicsDirector.DeviceTier.PCVR)]
        [TestCase(true, "Oculus Quest 3", GraphicsDirector.DeviceTier.Quest3)]
        [TestCase(true, "Meta Quest 3S", GraphicsDirector.DeviceTier.Quest3)]
        [TestCase(true, "Oculus Quest Pro", GraphicsDirector.DeviceTier.Quest3)]
        [TestCase(true, "Oculus Quest 2", GraphicsDirector.DeviceTier.Quest2)]
        [TestCase(true, null, GraphicsDirector.DeviceTier.Quest2)]
        public void DetectTier_FromDeviceModel(bool isMobile, string model, GraphicsDirector.DeviceTier expected)
        {
            Assert.AreEqual(expected, GraphicsDirector.DetectTier(isMobile, model));
        }
    }
}
