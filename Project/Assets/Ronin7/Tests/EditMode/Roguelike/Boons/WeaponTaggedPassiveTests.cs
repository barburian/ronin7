using System.Collections.Generic;
using NUnit.Framework;
using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Roguelike.Boons
{
    /// <summary>P10-01a (A16.8/A16.9): passive ability boons are only offered where they work; PhaseStep is never offered.</summary>
    public class WeaponTaggedPassiveTests
    {
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
            made.Clear();
            MetaProgression.DevUnlockAllWeapons = false;
            MetaProgression.ResetForTests();
            RunState.Reset();
        }

        private BoonDefinition Ability(string id, string ability, BoonTag tags)
        {
            var b = ScriptableObject.CreateInstance<BoonDefinition>();
            b.id = id; b.rarity = BoonRarity.Common; b.maxStacks = 1; b.effect = BoonEffectKind.GrantAbility; b.abilityId = ability; b.tags = tags;
            made.Add(b);
            return b;
        }

        private static void StartRun(string loadout)
        {
            MetaProgression.DevUnlockAllWeapons = true;
            Assert.IsTrue(MetaProgression.TrySelectLoadout(loadout));
            RunState.Begin(1u);
        }

        // Every boon is offered when it is the only one left, so count=10 over a Common-only pool lists the whole eligible set.
        private HashSet<string> Offered(string loadout)
        {
            StartRun(loadout);
            var pool = new List<BoonDefinition>
            {
                Ability("riposte", AbilityId.Riposte, BoonTag.Parry), Ability("zanshin", AbilityId.Zanshin, BoonTag.Parry),
                Ability("quickdraw", AbilityId.QuickDraw, BoonTag.Executioner), Ability("weakpoint", AbilityId.WeakpointSight, BoonTag.None),
                Ability("mirror", AbilityId.Mirror, BoonTag.Ability), Ability("phase", AbilityId.PhaseStep, BoonTag.Ability),
            };
            var rng = new RunRng(5);
            var set = new HashSet<string>();
            foreach (var b in BoonOfferPicker.Pick(pool, _ => 0, RoomKind.Combat, ref rng, 10)) set.Add(b.id);
            return set;
        }

        [Test]
        public void Whip_NoParryNoQuickDraw()
        {
            var o = Offered(WeaponId.Whip);
            CollectionAssert.AreEquivalent(new[] { "weakpoint", "mirror" }, o);
        }

        [Test]
        public void Polearm_NoQuickDraw()
        {
            CollectionAssert.AreEquivalent(new[] { "riposte", "zanshin", "weakpoint", "mirror" }, Offered(WeaponId.PolearmShield));
        }

        [Test]
        public void Katana_AndDouble_KeepAllPassives_NoPhaseStep()
        {
            var all = new[] { "riposte", "zanshin", "quickdraw", "weakpoint", "mirror" };
            CollectionAssert.AreEquivalent(all, Offered(WeaponId.Katana));
            RunState.Reset();
            CollectionAssert.AreEquivalent(all, Offered(WeaponId.TwinWakizashi));
        }
    }
}
