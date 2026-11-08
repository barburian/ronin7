using System.Collections.Generic;

namespace Ronin7.Core
{
    /// <summary>P10-01b (A16.1/A16.5/A16.7): which two actives each weapon owns, as stable Art id strings
    /// (<c>Ronin7.Player.ArtId</c> aliases these, so this is the single source). Pure.</summary>
    public static class SkillTable
    {
        public const string ChargedSlash = "art.charged_slash";
        public const string BladeThrow = "art.blade_throw";
        public const string KiaiPalm = "art.kiai_palm";
        public const string ChainHook = "art.chain_hook";
        public const string ElementImbue = "art.element_imbue";
        public const string SpiritBlade = "art.spirit_blade";           // P10-04
        public const string ShieldBashWave = "art.shield_bash_wave";    // P10-04
        public const string RapidLash = "art.rapid_lash";               // P10-04

        /// <summary>A16.5: the weapon's two actives, in card order. Off-roster ids play as the Katana.</summary>
        public static IReadOnlyList<string> ForWeapon(string loadoutId)
        {
            switch (WeaponId.Effective(loadoutId))
            {
                case WeaponId.TwinWakizashi: return new[] { KiaiPalm, SpiritBlade };
                case WeaponId.PolearmShield: return new[] { ChainHook, ShieldBashWave };
                case WeaponId.Whip: return new[] { ElementImbue, RapidLash };
                default: return new[] { ChargedSlash, BladeThrow };
            }
        }

        /// <summary>Whether the skill's controller exists yet; never offer one that doesn't.</summary>
        // ponytail: remove this gate at P10-04 when Spirit Blade, Shield Bash Wave and Rapid Lash are built.
        public static bool Implemented(string skillId) =>
            skillId != SpiritBlade && skillId != ShieldBashWave && skillId != RapidLash;

        public static bool BelongsTo(string loadoutId, string skillId)
        {
            foreach (string s in ForWeapon(loadoutId)) if (s == skillId) return true;
            return false;
        }

        /// <summary>The weapon's actives that can be offered today (in the table and implemented).</summary>
        public static List<string> Offerable(string loadoutId)
        {
            var list = new List<string>();
            foreach (string s in ForWeapon(loadoutId)) if (Implemented(s)) list.Add(s);
            return list;
        }

        /// <summary>A16.7: the extra active shows in normal offers from sector 2 on (<c>RunNode.Sector</c> is 0-based).</summary>
        public const int ExtraActiveFirstSectorIndex = 1;

        /// <summary>Whether a skill card may appear in a NORMAL offer: the weapon's, implemented, not owned, the first
        /// pick already made (that one is the guaranteed offer) and sector 2 reached. Pure.</summary>
        public static bool OfferableInNormalOffer(string loadoutId, string skillId, int ownedCount, bool owned, int sectorIndex) =>
            BelongsTo(loadoutId, skillId) && Implemented(skillId) && !owned && ownedCount > 0 && sectorIndex >= ExtraActiveFirstSectorIndex;
    }
}
