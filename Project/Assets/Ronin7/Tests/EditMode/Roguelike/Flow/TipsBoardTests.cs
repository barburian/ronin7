using System;
using System.Linq;
using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Flow;
using TMPro;
using UnityEngine;

namespace Ronin7.Tests.EditMode
{
    /// <summary>N7: TIPS repeats the tutorial's own lines and answers for every button.</summary>
    public class TipsBoardTests
    {
        private GameSettings saved;
        private GameObject cam;
        private TipsBoard board;

        [SetUp] public void SetUp() => saved = GameSettings.Active;

        [TearDown]
        public void TearDown()
        {
            GameSettings.Active = saved;
            if (board != null) UnityEngine.Object.DestroyImmediate(board.gameObject);
            if (cam != null) UnityEngine.Object.DestroyImmediate(cam);
        }

        [Test]
        public void EveryTutorialLesson_IsInTips_Once() =>
            CollectionAssert.AreEquivalent(
                Enum.GetValues(typeof(TutorialAct)).Cast<TutorialAct>().Except(new[] { TutorialAct.Win, TutorialAct.WeakSwing }),
                TipsBoard.Groups.SelectMany(g => g.Acts));

        [Test]
        public void Tips_FollowTheHandTheSwapsAndTeleport([Values] bool leftHanded, [Values] bool teleport)
        {
            var s = GameSettings.Active;
            s.LeftHanded = leftHanded;
            s.Locomotion = teleport ? LocomotionMode.Teleport : LocomotionMode.Smooth;
            s.Buttons = ControlMap.Swap(ControlMap.Default, ControlPair.DashOverdrive, ControlPair.Jump, leftHanded);
            GameSettings.Active = s;
            cam = new GameObject("cam");
            board = TipsBoard.Build(cam.AddComponent<Camera>(), false);
            var texts = board.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text).ToArray();
            foreach (var act in TipsBoard.Groups.SelectMany(g => g.Acts))
                foreach (string line in TutorialSteps.Text(act, leftHanded, teleport).Split('\n')) CollectionAssert.Contains(texts, line);
            var rows = TipsBoard.Buttons(leftHanded, teleport).ToDictionary(r => r.Button, r => r.Does);
            Assert.AreEqual(12, rows.Count, "one row per button");
            Assert.AreEqual("Jump", rows["A"]);
            StringAssert.Contains("dash", rows["LEFT STICK IN"]);
            StringAssert.Contains("skills", rows[leftHanded ? "B" : "Y"]);
        }

        [Test]
        public void JumpOnItsOwnStickClick_SaysNothing()
        {
            var s = GameSettings.Active;
            s.Buttons = ControlMap.Default;
            GameSettings.Active = s;
            Assert.AreEqual("Nothing", TipsBoard.Buttons(false, false).First(r => r.Button == "LEFT STICK IN").Does);
        }
    }
}
