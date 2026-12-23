using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ronin7.Tests.EditMode
{
    /// <summary>Renders the comfort ring over a white view. It was wound backwards until 0.18.2 and never drew.</summary>
    public class ComfortVignetteRenderTests
    {
        private const int Size = 128;
        private const float Fov = 100f; // about a Quest 3 eye
        private Scene scene;
        private Camera cam;
        private ComfortVignette ring;
        private RenderTexture rt;
        private GameSettings saved;

        [SetUp]
        public void SetUp()
        {
            saved = GameSettings.Active;
            GameSettings.Active = GameSettings.Default;
            scene = EditorSceneManager.NewPreviewScene();
            var camGo = new GameObject("Cam");
            SceneManager.MoveGameObjectToScene(camGo, scene);
            cam = camGo.AddComponent<Camera>();
            cam.scene = scene;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.white;
            cam.fieldOfView = Fov;
            cam.nearClipPlane = 0.05f;
            rt = new RenderTexture(Size, Size, 24);
            cam.targetTexture = rt;
            var go = new GameObject("Ring");
            go.transform.SetParent(camGo.transform, false);
            ring = go.AddComponent<ComfortVignette>();
            ring.Build();
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.Active = saved;
            cam.targetTexture = null;
            EditorSceneManager.ClosePreviewScene(scene);
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        [Test]
        public void FullRequest_DarkensTheEdge_NotTheCentre()
        {
            ring.SetIntensity(1f);
            ring.Tick(1f);
            var (edge, centre) = Render();
            Assert.Less(edge.grayscale, 0.05f, "the ring is invisible");
            Assert.Greater(centre.grayscale, 0.95f, "the hole is covered");
        }

        [Test]
        public void SmallRequest_DoesNotPopIntoView()
        {
            ring.SetIntensity(0.02f);
            ring.Tick(1f);
            Assert.Greater(Render().edge.grayscale, 0.95f);
        }

        [Test]
        public void HitFlash_ShowsRedAtTheEdge_NotTheCentre()
        {
            ring.Flash(new Color(0.8f, 0f, 0f, 0.4f), 0.65f, 100f);
            ring.Tick(0f);
            var (edge, centre) = Render();
            Assert.Greater(edge.r, edge.g + 0.1f, $"no red at the edge: {edge}");
            Assert.Greater(centre.grayscale, 0.95f);
        }

        [Test]
        public void StrengthZero_ShowsNothing()
        {
            var off = GameSettings.Default;
            off.VignetteStrength = 0f;
            GameSettings.Active = off;
            ring.SetIntensity(1f);
            ring.Tick(1f);
            Assert.Greater(Render().edge.grayscale, 0.95f);
        }

        private (Color edge, Color centre) Render()
        {
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            RenderTexture.active = prev;
            var result = (tex.GetPixel(2, Size / 2), tex.GetPixel(Size / 2, Size / 2));
            Object.DestroyImmediate(tex);
            return result;
        }
    }
}
