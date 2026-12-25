using NUnit.Framework;
using Ronin7.Audio;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Ronin7.Tests.EditMode
{
    /// <summary>The settings slider fills once stuck out 60 px past both ends of their track.</summary>
    public class SettingsPanelLayoutTests
    {
        [TestCase("Phase6_Boot")]
        [TestCase("RunArena")]
        [TestCase("Training")]
        public void FillsStayInsideTheTrackAndOffTogglesShow(string sceneName)
        {
            var scene = EditorSceneManager.OpenScene($"Assets/Ronin7/Scenes/{sceneName}.unity", OpenSceneMode.Additive);
            try
            {
                SettingsPanel panel = null;
                foreach (var root in scene.GetRootGameObjects())
                    panel = panel != null ? panel : root.GetComponentInChildren<SettingsPanel>(true);
                Assert.IsNotNull(panel, "No SettingsPanel.");
                panel.gameObject.SetActive(true); // Slider only lays out while enabled; the scene is never saved

                var sliders = panel.GetComponentsInChildren<Slider>(true);
                Assert.IsNotEmpty(sliders);
                var corners = new Vector3[4];
                foreach (var slider in sliders)
                {
                    var track = (RectTransform)slider.transform.Find("Background");
                    foreach (var t in new[] { 0f, 0.5f, 1f })
                    {
                        slider.SetValueWithoutNotify(Mathf.Lerp(slider.minValue, slider.maxValue, t));
                        slider.fillRect.GetWorldCorners(corners);
                        Vector3 min = track.InverseTransformPoint(corners[0]), max = track.InverseTransformPoint(corners[2]);
                        string at = $"{slider.transform.parent.GetChild(0).GetComponent<Text>().text} at {t}";
                        Assert.AreEqual(track.rect.xMin, min.x, 0.5f, at + ": fill start");
                        Assert.AreEqual(Mathf.Lerp(track.rect.xMin, track.rect.xMax, t), max.x, 0.5f, at + ": fill end");
                        Assert.GreaterOrEqual(min.y, track.rect.yMin - 0.5f, at + ": fill bottom");
                        Assert.LessOrEqual(max.y, track.rect.yMax + 0.5f, at + ": fill top");
                    }
                }

                var box = ((RectTransform)panel.transform).rect;
                var spots = new System.Collections.Generic.HashSet<Vector2Int>();
                bool cutSwitch = false;
                foreach (RectTransform row in panel.transform)
                {
                    if (row.gameObject.activeSelf && row.GetComponentInChildren<Toggle>(true) != null)
                    {
                        Assert.IsTrue(spots.Add(Vector2Int.RoundToInt(row.anchoredPosition)), row.anchoredPosition + ": two switches in one place");
                        Assert.GreaterOrEqual(row.anchoredPosition.y - 35f, box.yMin, "a switch hangs below the panel");
                    }
                    var label = row.GetComponentInChildren<Text>(true);
                    if (label != null && label.text == "Subtitles") Assert.IsFalse(row.gameObject.activeSelf, "nothing shows subtitles, so no switch for them");
                    if (label != null && label.text == "Dismemberment") cutSwitch = row.gameObject.activeSelf;
                    Assert.AreNotEqual("Replay Tutorial", label != null ? label.text : "", "the menu's TUTORIAL button replaced it");
                }
                Assert.IsNotNull(panel.GetComponent<ControlsPage>(), "no controls page (N1)");
                var buttons = new System.Collections.Generic.List<RectTransform>();
                foreach (RectTransform row in panel.transform)
                    if (row.gameObject.activeSelf && row.GetComponent<Button>() != null)
                    {
                        foreach (var other in buttons)
                            Assert.GreaterOrEqual(Mathf.Abs(other.anchoredPosition.y - row.anchoredPosition.y) + 1000f * (Mathf.Abs(other.anchoredPosition.x - row.anchoredPosition.x) > 100f ? 1 : 0),
                                (other.rect.height + row.rect.height) * 0.5f, "two buttons on top of each other");
                        Assert.GreaterOrEqual(row.anchoredPosition.y - row.rect.height * 0.5f, box.yMin, "a button hangs below the panel");
                        buttons.Add(row);
                    }
                Assert.IsTrue(cutSwitch, "no Dismemberment switch (N4)");
                foreach (var toggle in panel.GetComponentsInChildren<Toggle>(true))
                    Assert.Greater(toggle.targetGraphic.color.grayscale, 0.4f, toggle.transform.parent.name + " OFF box is too dark.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
