using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Flow;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ronin7.Tests.EditMode
{
    /// <summary>Guards the code-built panels: dumps every descendant's components, rect, colour, button wiring and text
    /// and compares it with Project/TestData/panel_shapes/*.txt. Regenerate goldens by running with the env var
    /// RONIN7_WRITE_PANEL_GOLDEN=1 (then review the diff).</summary>
    public class PanelFactoryShapeTests
    {
        private readonly List<UnityEngine.Object> spawned = new();
        private EventSystem es;
        private string dir;

        private static List<EventSystem> Registry() => (List<EventSystem>)typeof(EventSystem)
            .GetField("m_EventSystems", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
            .GetValue(null);

        [SetUp]
        public void SetUp()
        {
            RunState.Reset();
            MetaProgression.ResetForTests();
            dir = TempSaveDir.Create();
            MetaProgression.Load();
            es = new GameObject("es").AddComponent<EventSystem>();
            spawned.Add(es.gameObject);
            Registry().Insert(0, es);
        }

        [TearDown]
        public void TearDown()
        {
            Registry().Remove(es);
            foreach (var o in spawned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            spawned.Clear();
            RunState.Reset();
            MetaProgression.ResetForTests();
            TempSaveDir.Delete(dir);
        }

        private Camera Cam()
        {
            var cam = new GameObject("cam").AddComponent<Camera>();
            spawned.Add(cam.gameObject);
            return cam;
        }

        [Test] public void RunPause() => Check("RunPausePanelFactory", RunPausePanelFactory.Build(Cam()));
        [Test] public void RunSummary() => Check("RunSummaryPanelFactory", RunSummaryPanelFactory.Build(Cam()));
        [Test] public void MetaShop() => Check("MetaShopPanelFactory", MetaShopPanelFactory.Build(Cam(), false));
        [Test] public void WeaponSelect() => Check("WeaponSelectPanelFactory", WeaponSelectPanelFactory.Build(Cam(), false));
        [Test] public void GameOver() => Check("GameOverPanelFactory", GameOverPanelFactory.Build(Cam()));

        [Test]
        public void BoonOffer()
        {
            var choices = new List<BoonDefinition>();
            foreach (var r in new[] { BoonRarity.Common, BoonRarity.Rare, BoonRarity.Epic })
            {
                var b = ScriptableObject.CreateInstance<BoonDefinition>();
                b.id = "t" + r; b.displayName = "Test " + r; b.rarity = r; b.maxStacks = 1;
                spawned.Add(b);
                choices.Add(b);
            }
            Check("BoonOfferPanelFactory", BoonOfferPanelFactory.Build(Cam(), choices, true));
            Check("BoonOfferPanelFactory_Custom", BoonOfferPanelFactory.BuildCustom(Cam(), "SHOP", "Shards are this run's currency.", 2, "MEND", "LEAVE"));
        }

        private void Check(string name, Component panel)
        {
            Assert.IsNotNull(panel, name);
            spawned.Add(panel.gameObject);
            string actual = Dump(panel.transform);
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestData", "panel_shapes", name + ".txt"));
            if (Environment.GetEnvironmentVariable("RONIN7_WRITE_PANEL_GOLDEN") == "1")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, actual);
                return;
            }
            Assert.AreEqual(File.ReadAllText(path).Replace("\r\n", "\n"), actual, name);
        }

        private static string F(float v) => (Math.Round(v, 3) + 0.0).ToString("0.###", CultureInfo.InvariantCulture);
        private static string V(Vector2 v) => F(v.x) + "," + F(v.y);
        private static string C(Color c) => F(c.r) + "," + F(c.g) + "," + F(c.b) + "," + F(c.a);

        private static string Dump(Transform root)
        {
            var sb = new StringBuilder();
            void Walk(Transform t, string path)
            {
                sb.Append(path).Append(" | ").Append(string.Join(",", t.GetComponents<Component>().Select(c => c == null ? "null" : c.GetType().Name)));
                if (t is RectTransform rt)
                    sb.Append(" | pos ").Append(V(rt.anchoredPosition)).Append(" size ").Append(V(rt.sizeDelta))
                      .Append(" scale ").Append(F(rt.localScale.x)).Append(",").Append(F(rt.localScale.y)).Append(",").Append(F(rt.localScale.z))
                      .Append(" anchors ").Append(V(rt.anchorMin)).Append("-").Append(V(rt.anchorMax)).Append(" pivot ").Append(V(rt.pivot));
                if (t.TryGetComponent<Image>(out var img)) sb.Append(" | img ").Append(C(img.color));
                if (t.TryGetComponent<Button>(out var b)) sb.Append(" | btn target=").Append(b.targetGraphic != null);
                if (t.TryGetComponent<TMP_Text>(out var tmp)) sb.Append(" | tmp '").Append(tmp.text).Append("' ").Append(F(tmp.fontSize));
                if (t.TryGetComponent<Text>(out var txt)) sb.Append(" | text '").Append(txt.text).Append("' ").Append(txt.fontSize);
                sb.Append('\n');
                for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), path + "/" + t.GetChild(i).name + "[" + i + "]");
            }
            Walk(root, root.name);
            return sb.ToString();
        }
    }
}
