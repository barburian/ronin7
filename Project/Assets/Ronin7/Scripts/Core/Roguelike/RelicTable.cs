using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>P12-01 stable relic ids (saved in meta.json and run.json; never rename).</summary>
    public static class RelicId
    {
        public const string RiceBowl = "relic_rice_bowl";
        public const string PaperWard = "relic_paper_ward";
        public const string RustHeart = "relic_rust_heart";
        public const string RedThread = "relic_red_thread";
        public const string TempleBell = "relic_temple_bell";
        public const string PolishedTsuba = "relic_polished_tsuba";
        public const string DuelistsRibbon = "relic_duelists_ribbon";
        public const string ThirdStroke = "relic_third_stroke";
        public const string FirstBlood = "relic_first_blood";
        public const string HeadsmansCord = "relic_headsmans_cord";
        public const string StormNail = "relic_storm_nail";
        public const string LeechFang = "relic_leech_fang";
        public const string GiantsKnuckle = "relic_giants_knuckle";
        public const string CrowdDrum = "relic_crowd_drum";
        public const string QuicksilverVial = "relic_quicksilver_vial";
        public const string EchoingScroll = "relic_echoing_scroll";
        public const string SpiritLantern = "relic_spirit_lantern";
        public const string LoadedDice = "relic_loaded_dice";
        public const string MerchantsSeal = "relic_merchants_seal";
        public const string EchoJar = "relic_echo_jar";
    }

    /// <summary>One relic. <see cref="A"/> and <see cref="B"/> are its effect numbers; the text is built from them.</summary>
    public sealed class Relic
    {
        public readonly string Id, Name;
        public readonly int Price;
        public readonly float A, B;
        /// <summary>Useless without a parry, so not offered on a weapon that has none.</summary>
        public readonly bool NeedsParry;
        private readonly string template;

        /// <param name="template">{a} / {b} = the number, {a%} / {b%} = it as a percentage.</param>
        internal Relic(string id, string name, int price, float a, float b, bool needsParry, string template)
        {
            Id = id; Name = name; Price = price; A = a; B = b; NeedsParry = needsParry; this.template = template;
        }

        public string Text => template.Replace("{a%}", Pct(A)).Replace("{b%}", Pct(B)).Replace("{a}", N(A)).Replace("{b}", N(B));

        private static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";
    }

    /// <summary>P12-01: the single source for the 20 relics (id, name, Echo price, effect numbers).</summary>
    public static class RelicTable
    {
        /// <summary>Relics carried per run.</summary>
        public const int MaxEquipped = 3;

        public static readonly IReadOnlyList<Relic> All = new[]
        {
            new Relic(RelicId.RiceBowl, "Rice Bowl", 150, 0.08f, 0f, false, "Heal {a%} of your max HP on entering a room."),
            new Relic(RelicId.PaperWard, "Paper Ward", 300, 0f, 0f, false, "The first enemy hit in each room deals no damage."),
            new Relic(RelicId.RustHeart, "Rust Heart", 150, 30f, 0.2f, false, "+{a} max HP, but Shop prices are {b%} higher."),
            new Relic(RelicId.RedThread, "Red Thread", 200, 5f, 0.3f, true, "Below {b%} HP, every parry heals {a} HP."),
            new Relic(RelicId.TempleBell, "Temple Bell", 300, 3f, 0f, true, "A perfect parry staggers other enemies within {a} m."),
            new Relic(RelicId.PolishedTsuba, "Polished Tsuba", 150, 0.02f, 0f, true, "The perfect-parry window is {a} s longer."),
            new Relic(RelicId.DuelistsRibbon, "Duelist's Ribbon", 200, 0.4f, 2f, true, "After a parry, your next weapon hit within {b} s deals +{a%} damage."),
            new Relic(RelicId.ThirdStroke, "Third Stroke", 200, 3f, 3f, true, "After {a} perfect parries in a row, your next weapon hit deals {b} times the posture damage."),
            new Relic(RelicId.FirstBlood, "First Blood", 200, 0.5f, 0f, false, "Your first weapon hit on each enemy deals +{a%} damage."),
            new Relic(RelicId.HeadsmansCord, "Headsman's Cord", 250, 0.15f, 0f, false, "A hit that leaves an enemy under {a%} HP kills it. Not bosses."),
            new Relic(RelicId.StormNail, "Storm Nail", 150, 1f, 0f, false, "Start every run with {a} Static Edge."),
            new Relic(RelicId.LeechFang, "Leech Fang", 150, 1f, 0f, false, "Start every run with {a} Serrated Edge."),
            new Relic(RelicId.GiantsKnuckle, "Giant's Knuckle", 250, 0.25f, 0f, false, "Weapon hits deal +{a%} damage to elites and bosses."),
            new Relic(RelicId.CrowdDrum, "Crowd Drum", 200, 0.12f, 0.32f, false, "Weapon hits deal +{a%} damage per living enemy after the first, up to +{b%}."),
            new Relic(RelicId.QuicksilverVial, "Quicksilver Vial", 200, 0.15f, 0f, false, "Skill and ability cooldowns are {a%} shorter. Not Phase Step."),
            new Relic(RelicId.EchoingScroll, "Echoing Scroll", 200, 0.25f, 0f, false, "{a%} chance that a skill does not go on cooldown."),
            new Relic(RelicId.SpiritLantern, "Spirit Lantern", 200, 1.5f, 0f, false, "Each kill takes {a} s off your skill cooldowns."),
            new Relic(RelicId.LoadedDice, "Loaded Dice", 150, 1f, 0f, false, "+{a} reroll at the start of each sector."),
            new Relic(RelicId.MerchantsSeal, "Merchant's Seal", 150, 0.25f, 0f, false, "Shop prices are {a%} lower."),
            new Relic(RelicId.EchoJar, "Echo Jar", 100, 0.2f, 0f, false, "+{a%} Echoes at the end of a run."),
        };

        /// <summary>The relic, or null for an unknown id.</summary>
        public static Relic Find(string id)
        {
            for (int i = 0; i < All.Count; i++) if (All[i].Id == id) return All[i]; // indexed: read per frame, no enumerator
            return null;
        }

        public static bool AllowedOn(Relic relic, string weaponId) => !relic.NeedsParry || WeaponId.ParryAvailable(weaponId);

        /// <summary>Replaces <paramref name="into"/> with the known, distinct ids of <paramref name="ids"/> in order, at most
        /// <paramref name="max"/>. Null = none (an old save).</summary>
        internal static void CopyValid(IEnumerable<string> ids, List<string> into, int max = int.MaxValue)
        {
            into.Clear();
            if (ids == null) return;
            foreach (string id in ids)
                if (into.Count < max && Find(id) != null && !into.Contains(id)) into.Add(id);
        }

        /// <summary>Shard price after Rust Heart and Merchant's Seal. Together they multiply (x1.2 x0.75 = x0.9), then the
        /// result is rounded once to the nearest Shard (a half goes to the even one: 22.5 = 22).</summary>
        public static int ShopPrice(int basePrice)
        {
            float scale = 1f;
            if (RunState.HasRelic(RelicId.RustHeart)) scale *= 1f + Find(RelicId.RustHeart).B;
            if (RunState.HasRelic(RelicId.MerchantsSeal)) scale *= 1f - Find(RelicId.MerchantsSeal).A;
            return Mathf.RoundToInt(basePrice * scale);
        }
    }
}
