using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Flow;

namespace Ronin7.Tests.EditMode
{
    /// <summary>N2: which act opens which tutorial gate.</summary>
    public class TutorialStepsTests
    {
        [Test]
        public void EveryRoom_OpensAfterItsOwnActs_InOrder([Values] TutorialRoom room)
        {
            var s = new TutorialSteps(room);
            foreach (TutorialAct act in TutorialSteps.ActsOf(room))
            {
                Assert.IsFalse(s.Done);
                Assert.AreEqual(act, s.Current);
                for (int i = 1; i < (act == TutorialAct.Cut ? TutorialSteps.RealCuts : 1); i++) Assert.IsFalse(s.Report(act));
                Assert.IsTrue(s.Report(act));
            }
            Assert.IsTrue(s.Done);
            Assert.IsFalse(s.Report(TutorialAct.Win), "a late event after the gate opened is ignored");
        }

        [Test]
        public void EveryRoom_HasItsShellInTheBuild([Values] TutorialRoom room)
            => Assert.IsTrue(System.Array.Exists(UnityEditor.EditorBuildSettings.scenes, s => s.enabled && s.path.EndsWith("/" + TutorialController.Shell(room) + ".unity")));

        [Test]
        public void WeakSwings_NeverCount()
        {
            var s = new TutorialSteps(TutorialRoom.Cut);
            s.Report(TutorialAct.Draw);
            for (int i = 0; i < 50; i++) Assert.IsFalse(s.Report(TutorialAct.WeakSwing));
            Assert.AreEqual(TutorialAct.Cut, s.Current);
        }

        [Test]
        public void HitBeforeTheParry_DoesNotCount_AndBlocksNothing()
        {
            var s = new TutorialSteps(TutorialRoom.Parry);
            Assert.IsFalse(s.Report(TutorialAct.Punish));
            Assert.IsTrue(s.Report(TutorialAct.Parry));
            Assert.IsFalse(s.Report(TutorialAct.Parry), "a second parry is harmless");
            Assert.IsTrue(s.Report(TutorialAct.Punish));
            Assert.IsTrue(s.Done);
        }

        [Test]
        public void EveryAct_HasAShortTwoLineSign([Values] TutorialAct act, [Values] bool leftHanded, [Values] bool teleport)
        {
            string[] lines = TutorialSteps.Text(act, leftHanded, teleport).Split('\n');
            Assert.AreEqual(2, lines.Length);
            foreach (string l in lines) Assert.That(l.Length, Is.InRange(1, 48), l);
        }

        /// <summary>User, 0.19.1: "you didn't show what button to use". Every act that needs a button shows it, on a part the model has.</summary>
        [Test]
        public void Buttons_AreShownOnTheController([Values] TutorialAct act, [Values] bool leftHanded, [Values] bool teleport)
        {
            var presses = TutorialSteps.Presses(act, leftHanded, teleport);
            bool bladeOnly = act is TutorialAct.Parry or TutorialAct.Punish or TutorialAct.ReturnBullet or TutorialAct.HitOtherSide or TutorialAct.HitAfterAttack or TutorialAct.WeakSwing;
            Assert.AreEqual(bladeOnly, presses.Length == 0);
            var model = UnityEngine.Resources.Load<UnityEngine.GameObject>("Tutorial/ControllerHint");
            foreach (var p in presses)
            {
                Assert.IsTrue(System.Array.Exists(model.GetComponentsInChildren<UnityEngine.Renderer>(), r => r.name == ControllerHint.PartOf(p.Button)), p.Name);
                Assert.IsNotEmpty(p.Do);
            }
        }

        [Test]
        public void Buttons_FollowTheHand()
        {
            Assert.IsFalse(TutorialSteps.Presses(TutorialAct.Draw, false, false)[0].OnLeft);
            Assert.IsTrue(TutorialSteps.Presses(TutorialAct.Draw, true, false)[0].OnLeft);
            Assert.IsTrue(System.Array.TrueForAll(TutorialSteps.Presses(TutorialAct.UseSkill, false, false), p => p.OnLeft), "the skill panel is the off hand's");
            Assert.IsFalse(System.Array.Exists(TutorialSteps.Presses(TutorialAct.UseSkill, true, false), p => p.OnLeft));
        }

        [Test]
        public void Dash_NamesTheMappedButton()
        {
            GameSettings was = GameSettings.Active, swapped = was;
            try
            {
                swapped.Buttons = ControlMap.Swap(ControlMap.Default, ControlPair.DashOverdrive, ControlPair.PhaseStepMirror, false);
                GameSettings.Active = swapped;
                StringAssert.EndsWith("Tap " + ControlMap.Name(ControlPair.DashOverdrive, false), TutorialSteps.Text(TutorialAct.Dash, false, false));
                Assert.AreNotEqual("A", ControlMap.Name(ControlPair.DashOverdrive, false));
            }
            finally { GameSettings.Active = was; }
        }
    }
}
