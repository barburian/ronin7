using System;
using System.Linq;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Flow;
using UnityEditor;

namespace Ronin7.Tests.EditMode
{
    /// <summary>P13-15b: everything with an info pop-up has text and says how to activate it.</summary>
    public class InfoTextTests
    {
        private static BoonCatalog Catalog => AssetDatabase.LoadAssetAtPath<BoonCatalog>("Assets/Ronin7/Data/Boons/BoonCatalog.asset");

        [Test]
        public void EveryBoonCardHasAShortLineWithItsOwnNumbers()
        {
            foreach (var b in Catalog.boons.Where(b => b != null))
            {
                string line = InfoText.Headline(b.id);
                Assert.IsNotNull(line, b.id);
                Assert.LessOrEqual(line.Length, 44, b.id);
                foreach (System.Text.RegularExpressions.Match n in System.Text.RegularExpressions.Regex.Matches(line, @"\d+(\.\d+)?"))
                    StringAssert.Contains(n.Value, b.description, b.id);
            }
        }

        [Test]
        public void RiposteCard_NamesTheSharedDamageLimit()
        {
            string limit = "x" + Ronin7.Combat.PlayerCombatModifiers.MaxBoonMultiplier.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            StringAssert.Contains(limit, InfoText.Headline(BoonId.Riposte));
            StringAssert.Contains("stop at " + limit, Catalog.boons.First(b => b != null && b.id == BoonId.Riposte).description);
        }

        [Test]
        public void NoTwoBoonCardsReadTheSame()
        {
            var lines = Catalog.boons.Where(b => b != null).Select(b => InfoText.Headline(b.id)).ToArray();
            CollectionAssert.AllItemsAreUnique(lines);
        }

        private static void HasActivation(string text, string id)
        {
            Assert.IsNotNull(text, id);
            StringAssert.Contains("HOW:", text, id);
            StringAssert.DoesNotContain("{", text, id);
        }

        [Test]
        public void EveryBoonNamesItsActivationAndStacks()
        {
            var catalog = Catalog;
            foreach (var b in catalog.boons.Where(b => b != null))
            {
                string none = InfoText.Boon(b, 0, 0), full = InfoText.Boon(b, b.maxStacks, 0);
                HasActivation(none, b.id);
                StringAssert.Contains("OWNED 0/" + b.maxStacks, none, b.id);
                StringAssert.DoesNotContain("Now:", none, b.id);
                StringAssert.DoesNotContain("With one more:", full, b.id);
            }
        }

        [Test]
        public void EveryAbilityAndSkillNamesItsTriggerForBothHands()
        {
            var was = GameSettings.Active;
            try
            {
                foreach (bool left in new[] { false, true })
                {
                    var settings = was;
                    settings.LeftHanded = left;
                    GameSettings.Active = settings;
                    foreach (var b in Catalog.boons.Where(b => b.effect == BoonEffectKind.GrantAbility || b.effect == BoonEffectKind.GrantSkill))
                    {
                        HasActivation(InfoText.Skill(b.abilityId), b.id);
                        StringAssert.Contains(SkillText.Trigger(b.abilityId, left), InfoText.Skill(b.abilityId), b.id);
                    }
                }
            }
            finally { GameSettings.Active = was; }
        }

        [Test]
        public void StacksShowNowNextAndTempered()
        {
            var b = Catalog.Find(BoonId.KeenEdge);
            string text = InfoText.Boon(b, 1, 0);
            StringAssert.Contains("Now: +5% blade damage, +5% posture damage", text);
            StringAssert.Contains("With one more: +10% blade damage, +10% posture damage", text);
            StringAssert.Contains("Tempered: +8% blade damage", InfoText.Boon(b, 1, 0, temper: true));
        }

        [Test]
        public void EveryShrineItemAndWeaponNamesItsActivation()
        {
            foreach (string id in new[] { MetaUpgradeId.StartingHealth, MetaUpgradeId.StartingDamage, MetaUpgradeId.StartingBoon, MetaUpgradeId.RerollTokens })
                HasActivation(InfoText.Upgrade(id, 1, MetaProgression.MaxLevel(id)), id);
            foreach (HeatRank r in Enum.GetValues(typeof(HeatRank))) HasActivation(InfoText.HeatInfo(r, 0), r.ToString());
            foreach (var c in WeaponSelectPanel.Cards) HasActivation(InfoText.Weapon(c.id), c.id);
            HasActivation(InfoText.Daily, "daily");
            HasActivation(InfoText.Mend(), "mend");
            HasActivation(InfoText.Temper, "temper");
        }

        /// <summary>The numbers that are typed into the text rather than read from code match their assets.</summary>
        [Test]
        public void TypedNumbersMatchTheAssets()
        {
            Assert.AreEqual(InfoText.HealthPerLevel, Catalog.Find(BoonId.Ironskin).magnitude);
            Assert.AreEqual(InfoText.DamagePerLevel, Catalog.Find(BoonId.KeenEdge).magnitude);
            string N(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            WeaponDefinition W(string name) => AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/Ronin7/Data/" + name + ".asset");
            var k = W("Katana"); var t = W("TwinWakizashi"); var p = W("Polearm");
            StringAssert.StartsWith(N(k.minDamage) + " to " + N(k.maxDamage), InfoText.Weapon(WeaponId.Katana));
            StringAssert.StartsWith(N(t.minDamage) + " to " + N(t.maxDamage), InfoText.Weapon(WeaponId.TwinWakizashi));
            StringAssert.StartsWith(N(p.thrustDamage) + " damage per thrust, " + N(p.minDamage) + " to " + N(p.maxDamage), InfoText.Weapon(WeaponId.PolearmShield));
            StringAssert.StartsWith(N(Ronin7.Player.WhipController.CrackDamage) + " damage", InfoText.Weapon(WeaponId.Whip));
        }

        [Test]
        public void SkillPanelStickReachesInfoRowsButCannotPickThem()
        {
            var logic = new SkillPanelLogic();
            logic.Toggle(new[] { new PanelSkill(SkillTable.ChargedSlash, 0f) }, 1);
            logic.MoveHighlight(1);
            Assert.AreEqual(1, logic.HighlightIndex);
            Assert.IsFalse(logic.Pick());
            logic.MoveHighlight(1);
            Assert.AreEqual(0, logic.HighlightIndex);
            Assert.IsTrue(logic.Pick());
        }
    }
}
