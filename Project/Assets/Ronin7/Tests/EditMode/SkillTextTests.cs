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
            foreach (string id in AllActives) Assert.IsNotNull(SkillText.Gesture(id), id);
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
