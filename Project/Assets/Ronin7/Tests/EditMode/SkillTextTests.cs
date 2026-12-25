using System.Linq;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Player;
using UnityEditor;
using UnityEngine.InputSystem;

namespace Ronin7.Tests.EditMode
{
    public class SkillTextTests
    {
        private static readonly string[] AllActives =
        {
            SkillTable.ChargedSlash, SkillTable.BladeThrow, SkillTable.KiaiPalm, SkillTable.SpiritBlade,
            SkillTable.ChainHook, SkillTable.ShieldBashWave, SkillTable.ElementImbue, SkillTable.RapidLash,
        };

        [Test]
        public void EveryTableActiveHasNameAndGesture()
        {
            foreach (string w in new[] { WeaponId.Katana, WeaponId.TwinWakizashi, WeaponId.PolearmShield, WeaponId.Whip })
                foreach (string id in SkillTable.ForWeapon(w))
                {
                    Assert.AreNotEqual(id, SkillText.Name(id), id);
                    Assert.IsNotEmpty(SkillText.Gesture(id), id);
                }
            foreach (string id in AllActives)
            {
                string g = SkillText.Gesture(id);
                Assert.IsNotNull(g, id);
                StringAssert.StartsWith("1. ", g, id);
                Assert.IsTrue(g.Contains("GRIP") || g.EndsWith("No button"), id + " names its button, or says there is none");
            }
        }

        /// <summary>0.18.5: both hands hold a blade, so both skills first say which one to put away.</summary>
        [Test]
        public void DoubleKatanaSkills_NameTheBladeToPutAway()
        {
            foreach (string id in SkillTable.ForWeapon(WeaponId.TwinWakizashi))
            {
                StringAssert.Contains("your left blade", SkillText.Gesture(id, false), id);
                StringAssert.Contains("your right blade", SkillText.Gesture(id, true), id);
            }
        }

        /// <summary>P13-15: a card that gives an ability or skill must say what fires it, for both hands.</summary>
        [Test]
        public void EveryAbilityCardNamesItsTrigger()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BoonCatalog>("Assets/Ronin7/Data/Boons/BoonCatalog.asset");
            var cards = catalog.boons.Where(b => b.effect == BoonEffectKind.GrantAbility || b.effect == BoonEffectKind.GrantSkill).ToArray();
            Assert.IsNotEmpty(cards);
            foreach (var b in cards)
                foreach (bool leftHanded in new[] { false, true })
                {
                    string trigger = SkillText.Trigger(b.abilityId, leftHanded);
                    Assert.IsNotNull(trigger, b.id);
                    string card = SkillText.Resolve(b.description, b.abilityId, leftHanded);
                    StringAssert.Contains(trigger, card, b.id);
                    StringAssert.DoesNotContain("{", card, b.id);
                }
        }

        [TestCase("Summon Mirror", AbilityId.Mirror, "<XRController>{RightHand}/secondaryButton", "Hold")]
        [TestCase("Activate Overdrive", AbilityId.Overdrive, "<XRController>{RightHand}/primaryButton", "Hold")]
        [TestCase("Toggle Weakpoint Sight", AbilityId.WeakpointSight, "<XRController>{LeftHand}/primaryButton", "Hold")]
        [TestCase("Phase Step", AbilityId.PhaseStep, "<XRController>{RightHand}/secondaryButton", "Tap")]
        public void TriggerMatchesTheInputBinding(string action, string abilityId, string path, string press)
        {
            var input = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Ronin7/Settings/Ronin7Input.inputactions");
            var binding = input.FindAction(action, true).bindings[0];
            Assert.AreEqual(path, binding.path);
            StringAssert.StartsWith(press, binding.interactions);
            string button = path.Contains("RightHand") ? (path.EndsWith("primaryButton") ? "A" : "B") : (path.EndsWith("primaryButton") ? "X" : "Y");
            Assert.AreEqual(press + " " + button, SkillText.Trigger(abilityId, false));
        }

        [Test]
        public void LeftHandedMirrorAvoidsThePanelButton()
        {
            StringAssert.Contains("B: close", SkillText.Controls(true));
            Assert.AreEqual("Hold Y", SkillText.Trigger(AbilityId.Mirror, true));
            Assert.AreEqual("<XRController>{LeftHand}/secondaryButton", ControlMap.Path(ControlPair.PhaseStepMirror, true));
        }

        // B6-5: Phase Step left the panel's B button too; both sit on Y there, told apart by tap and hold as on B.
        [Test]
        public void LeftHandedPhaseStep_TapsY_AndGoesBackToB()
        {
            Assert.AreEqual("Tap Y", SkillText.Trigger(AbilityId.PhaseStep, true));
            var input = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Ronin7/Settings/Ronin7Input.inputactions"));
            var saved = GameSettings.Active;
            try
            {
                foreach (string name in new[] { "Phase Step", "Summon Mirror" })
                {
                    var action = input.FindAction(name, true);
                    string press = action.bindings[0].effectiveInteractions;
                    string bound = null;
                    foreach (bool left in new[] { true, false })
                    {
                        var s = saved; s.LeftHanded = left; GameSettings.Active = s;
                        ControlMap.Bind(action, ControlPair.PhaseStepMirror, ref bound);
                        Assert.AreEqual(left ? "<XRController>{LeftHand}/secondaryButton" : "<XRController>{RightHand}/secondaryButton", action.bindings[0].effectivePath);
                        Assert.AreEqual(press, action.bindings[0].effectiveInteractions, "tap and hold stay apart");
                    }
                }
            }
            finally { GameSettings.Active = saved; UnityEngine.Object.DestroyImmediate(input); }
        }

        [Test]
        public void ControlsNameTheOffHandButtons()
        {
            StringAssert.Contains("Y: close", SkillText.Controls(false));
            StringAssert.Contains("LEFT TRIGGER", SkillText.Controls(false));
            StringAssert.Contains("B: close", SkillText.Controls(true));
            StringAssert.Contains("RIGHT TRIGGER", SkillText.Controls(true));
        }

        [Test]
        public void CooldownLabelRoundsUp()
        {
            Assert.IsNull(SkillText.CooldownLabel(0f));
            Assert.AreEqual("1s", SkillText.CooldownLabel(0.2f));
            Assert.AreEqual("3s", SkillText.CooldownLabel(2.1f));
            Assert.AreEqual("99s", SkillText.CooldownLabel(500f));
        }
    }
}
