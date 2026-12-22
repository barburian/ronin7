using NUnit.Framework;
using Ronin7.Core;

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
