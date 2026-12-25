using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Flow;
using Ronin7.Player;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Ronin7.Tests.EditMode
{
    /// <summary>An open panel must not share the view with held weapons, the big title or the run summary.</summary>
    public class MenuClutterTests
    {
        [Test]
        public void HeldWeaponsAreHiddenOnlyWhileHeldAtAPanel()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var other = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var a = go.AddComponent<Grabbable>();
                var b = other.AddComponent<Grabbable>();
                HeldWeaponHider.Apply(a, b);
                Assert.IsTrue(go.GetComponent<Renderer>().forceRenderingOff);
                Assert.IsTrue(other.GetComponent<Renderer>().forceRenderingOff);
                HeldWeaponHider.Apply(a, null); // let go of one: it is back on the hip and drawn
                Assert.IsTrue(go.GetComponent<Renderer>().forceRenderingOff);
                Assert.IsFalse(other.GetComponent<Renderer>().forceRenderingOff);
                HeldWeaponHider.Apply(null, null);
                Assert.IsFalse(go.GetComponent<Renderer>().forceRenderingOff);
            }
            finally
            {
                HeldWeaponHider.Apply(null, null);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(other);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MenuHasATutorialButtonAndNoTwoButtonsOverlap(bool savedRun)
        {
            var scene = EditorSceneManager.OpenScene("Assets/Ronin7/Scenes/Phase6_Boot.unity", OpenSceneMode.Additive);
            try
            {
                MainMenuController menu = null;
                foreach (var root in scene.GetRootGameObjects())
                    menu = menu != null ? menu : root.GetComponentInChildren<MainMenuController>(true);
                Call(menu, "RefreshAchievementsButton");
                menu.transform.Find("Btn_ContinueRun").gameObject.SetActive(savedRun);
                Call(menu, "CloseContinueGap", !savedRun);
                Assert.AreEqual("TUTORIAL", menu.transform.Find("Btn_Tutorial").GetComponentInChildren<Text>(true).text);

                var seen = new System.Collections.Generic.List<Rect>();
                foreach (RectTransform row in menu.transform)
                {
                    if (!row.gameObject.activeSelf || row.GetComponent<Button>() == null) continue;
                    var box = new Rect(row.anchoredPosition - row.sizeDelta / 2f, row.sizeDelta);
                    foreach (var other in seen) Assert.IsFalse(box.Overlaps(other), row.name + " overlaps another button");
                    seen.Add(box);
                }
                Assert.AreEqual(savedRun ? 10 : 9, seen.Count);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void Call(MainMenuController menu, string method, params object[] args) =>
            typeof(MainMenuController).GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(menu, args);

        [Test]
        public void TitleAndSummaryHideAndReturnWithTheMenu()
        {
            var menuGo = new GameObject("menu", typeof(Canvas));
            var title = GameObject.Find("Ronin7 Backdrop Title");
            bool own = title == null;
            if (own) title = new GameObject("Ronin7 Backdrop Title");
            var summary = new GameObject("summary", typeof(RunSummaryPanel));
            try
            {
                var menu = menuGo.AddComponent<MainMenuController>();
                menu.ShowMenu(false);
                Assert.IsFalse(menuGo.GetComponent<Canvas>().enabled || title.activeSelf || summary.activeSelf);
                menu.ShowMenu(true);
                Assert.IsTrue(menuGo.GetComponent<Canvas>().enabled && title.activeSelf && summary.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(menuGo);
                Object.DestroyImmediate(summary);
                if (own) Object.DestroyImmediate(title);
            }
        }
    }
}
