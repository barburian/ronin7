using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Flow;
using UnityEngine;

namespace Ronin7.Tests
{
    /// <summary>P12-03: the Shrine's RELICS page buys, equips and stops at three; the pause panel lists the run's relics.</summary>
    public class RelicShrineTests
    {
        private string dir;
        private GameObject cam;
        private MetaShopPanel panel;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "relic-shrine-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.DirectoryOverride = dir;
            MetaProgression.ResetForTests();
            MetaProgression.Load();
            cam = new GameObject("cam", typeof(Camera));
            panel = MetaShopPanelFactory.Build(cam.GetComponent<Camera>(), false);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(panel.gameObject);
            Object.DestroyImmediate(cam);
            MetaProgression.ResetForTests();
            SaveSystem.DirectoryOverride = null;
            Directory.Delete(dir, true);
        }

        [Test]
        public void States_LockedOwnedEquipped_AndTheFourthIsRefused()
        {
            Assert.AreEqual(20, panel.relics.Length);
            Assert.IsFalse(panel.relics[0].button.interactable, "no Echoes");
            StringAssert.Contains("150 ECHOES", panel.relics[0].label.text);

            foreach (var t in panel.GetComponentsInChildren<TMPro.TMP_Text>(true)) StringAssert.DoesNotContain("♦", t.text, "Shrine prices are Echoes, not Shards");

            MetaProgression.AddEchoes(5000);
            for (int i = 0; i < 4; i++) panel.ClickRelic(panel.relics[i].relic.Id);
            StringAssert.Contains("EQUIPPED", panel.relics[0].label.text, "buying equips while a slot is free");
            StringAssert.Contains("EQUIPPED", panel.relics[2].label.text);
            StringAssert.Contains("OWNED", panel.relics[3].label.text);
            Assert.IsFalse(panel.relics[3].button.interactable, "three slots");
            Assert.IsTrue(panel.relics[4].button.interactable, "buying is still allowed");
            StringAssert.StartsWith("3 OF 3 EQUIPPED", panel.relicTitle.text);
        }

        [Test]
        public void Pages_ShowTenEach_AndWrap()
        {
            Assert.AreEqual(2, panel.relicPages.Length);
            Assert.IsTrue(panel.relicPages[0].activeSelf);
            panel.ShowRelicPage(panel.relicPage + 1);
            Assert.IsFalse(panel.relicPages[0].activeSelf);
            Assert.IsTrue(panel.relicPages[1].activeSelf);
            panel.ShowRelicPage(panel.relicPage + 1);
            Assert.IsTrue(panel.relicPages[0].activeSelf);
        }

        [Test]
        public void PausePanel_ListsRelicsWithTheirInfo()
        {
            var go = new GameObject("pause", typeof(RectTransform));
            try
            {
                RunState.SetRelics(new[] { RelicId.EchoJar, RelicId.PaperWard });
                RunPausePanelFactory.BuildOwnedBoons((RectTransform)go.transform);
                var titles = new List<string>();
                foreach (var hover in go.GetComponentsInChildren<InfoHover>()) titles.Add(hover.title);
                CollectionAssert.AreEqual(new[] { "Echo Jar", "Paper Ward" }, titles);
            }
            finally
            {
                RunState.Reset();
                Object.DestroyImmediate(go);
            }
        }
    }
}
