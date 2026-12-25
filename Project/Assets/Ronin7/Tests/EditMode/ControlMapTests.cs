using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ronin7.Core;
using UnityEditor;
using UnityEngine.InputSystem;

namespace Ronin7.Tests.EditMode
{
    /// <summary>N1: the player may swap buttons, but no action is ever left without one.</summary>
    public class ControlMapTests
    {
        private static readonly ControlPair[] Pairs = (ControlPair[])Enum.GetValues(typeof(ControlPair));
        private GameSettings saved;

        [SetUp] public void Save() { saved = GameSettings.Active; Use(ControlMap.Default, false); }
        [TearDown] public void Restore() => GameSettings.Active = saved;

        private static void Use(string map, bool left) { var s = GameSettings.Default; s.Buttons = map; s.LeftHanded = left; GameSettings.Active = s; }

        [Test]
        public void AnySwap_KeepsEveryActionOnItsOwnButton([Values(false, true)] bool left)
        {
            foreach (var a in Pairs)
                foreach (var b in Pairs)
                {
                    Use(ControlMap.Default, left);
                    char wasA = ControlMap.Button(a, left), wasB = ControlMap.Button(b, left);
                    string map = ControlMap.Swap(GameSettings.Active.Buttons, a, b, left);
                    Assert.AreEqual(map, ControlMap.Valid(map));
                    Use(map, left);
                    Assert.AreEqual(wasB, ControlMap.Button(a, left));
                    Assert.AreEqual(wasA, ControlMap.Button(b, left));
                    Assert.AreEqual(Pairs.Length, Pairs.Select(p => ControlMap.Path(p, left)).Distinct().Count(), map);
                }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("AAXYLR")]
        [TestCase("ABXYLRL")]
        public void DamagedMap_FallsBackToTheDefault(string map) => Assert.AreEqual(ControlMap.Default, ControlMap.Valid(map));

        [Test]
        public void ReboundActions_KeepTapAndHold_AndComeBack()
        {
            var input = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Ronin7/Settings/Ronin7Input.inputactions"));
            var actions = new Dictionary<string, ControlPair>
            {
                ["Dash"] = ControlPair.DashOverdrive, ["Activate Overdrive"] = ControlPair.DashOverdrive,
                ["Phase Step"] = ControlPair.PhaseStepMirror, ["Summon Mirror"] = ControlPair.PhaseStepMirror,
                ["Crouch"] = ControlPair.CrouchWeakpoints, ["Toggle Weakpoint Sight"] = ControlPair.CrouchWeakpoints,
                ["Jump"] = ControlPair.Jump, ["Run"] = ControlPair.Run,
            };
            try
            {
                foreach (var (name, pair) in actions)
                {
                    var action = input.FindAction(name, true);
                    int last = action.bindings.Count - 1;
                    string press = action.bindings[last].effectiveInteractions, home = action.bindings[last].path, bound = null;
                    ControlMap.Bind(action, pair, ref bound);
                    Assert.AreEqual(home, action.bindings[last].effectivePath, name + ": the default map is the asset's own");
                    // Jump's own path is one no Quest controller has, so jump is off until the player moves it: switching it on is a comfort decision.
                    if (pair != ControlPair.Jump) Assert.IsTrue(action.bindings.Any(b => b.path == bound), name + ": the map names the asset's own button");
                    var other = pair == ControlPair.SkillPanel ? ControlPair.Run : ControlPair.SkillPanel;
                    Use(ControlMap.Swap(ControlMap.Default, pair, other, false), false);
                    ControlMap.Bind(action, pair, ref bound);
                    foreach (var b in action.bindings) Assert.AreEqual("<XRController>{LeftHand}/secondaryButton", b.effectivePath, name);
                    Assert.AreEqual(press, action.bindings[last].effectiveInteractions, name + ": tap and hold stay apart");
                    Use(ControlMap.Default, false);
                    ControlMap.Bind(action, pair, ref bound);
                    Assert.AreEqual(home, action.bindings[last].effectivePath, name + ": reset");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(input); }
        }

        /// <summary>0.19.1: an action swapped onto a stick click went dead, the path named a control the Quest controllers do not have.</summary>
        [Test]
        public void EveryButton_ExistsOnTheQuestControllers([ValueSource(nameof(Pairs))] ControlPair pair, [Values("OculusTouchController", "QuestTouchPlusController", "QuestProTouchController")] string layout)
        {
            string path = ControlMap.Path(pair, false), control = path.Substring(path.LastIndexOf('/') + 1);
            Assert.IsTrue(InputSystem.LoadLayout(layout).controls.Any(c => c.name == control), path);
        }

        [Test]
        public void TipsNameTheNewButton()
        {
            Use(ControlMap.Swap(ControlMap.Default, ControlPair.DashOverdrive, ControlPair.CrouchWeakpoints, false), false);
            Assert.AreEqual("Hold X", SkillText.Trigger(AbilityId.Overdrive, false));
            Assert.AreEqual("Hold A", SkillText.Trigger(AbilityId.WeakpointSight, false));
            Use(ControlMap.Swap(ControlMap.Default, ControlPair.SkillPanel, ControlPair.Jump, false), false);
            Assert.AreEqual("Press LEFT STICK IN", SkillText.Trigger(SkillTable.ChargedSlash, false));
            StringAssert.Contains("LEFT STICK IN: close", SkillText.Controls(false));
        }
    }
}
