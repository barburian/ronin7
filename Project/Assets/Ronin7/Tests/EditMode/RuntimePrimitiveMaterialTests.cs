using System.IO;
using System.Linq;
using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Flow;
using Ronin7.Player;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>Beta B0: a primitive built in code keeps Unity's default material, which a player build does not have, so it
    /// renders bright pink on the headset while the editor looks fine (the ball at the left hand in 0.18.6).</summary>
    public class RuntimePrimitiveMaterialTests
    {
        [Test]
        public void EveryRuntimeCreatePrimitive_SetsAMaterial()
        {
            string root = Path.Combine(Application.dataPath, "Ronin7/Scripts");
            int found = 0;
            foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Replace('\\', '/').Contains("/Scripts/Editor/")) continue;
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!lines[i].Contains("GameObject.CreatePrimitive(")) continue;
                    found++;
                    Assert.IsTrue(lines.Skip(i).Take(32).Any(l => l.Contains("sharedMaterial =") || l.Contains("ApplyMaterial(")),
                        Path.GetFileName(file) + ":" + (i + 1) + " builds a primitive without a material: pink on the headset. Use VrUiMaterials.SharedUnlit.");
                }
            }
            Assert.Greater(found, 5, "the scan still finds the primitives");
        }

        [Test]
        public void GestureSteps_KeepTheSteps_DropNameAndNoButton()
        {
            foreach (string id in new[] { SkillTable.KiaiPalm, SkillTable.ChargedSlash, SkillTable.BladeThrow })
            {
                string s = GesturePopup.Steps(id, false);
                StringAssert.StartsWith("1. ", s);
                StringAssert.DoesNotContain("No button", s);
                StringAssert.DoesNotContain(SkillText.Name(id), s);
            }
        }

        [Test]
        public void CheckpointLine_CountsTheBeatenBossRoom()
        {
            StringAssert.EndsWith("Rooms cleared: " + RunSummary.FormatDepth(5, false), RunDirector.CheckpointLine(false, 4));
            StringAssert.StartsWith("Choose your next sector.", RunDirector.CheckpointLine(true, 4));
        }
    }
}
