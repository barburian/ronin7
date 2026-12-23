using System.Collections.Generic;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Flow
{
    public enum KesslerOutcome { FirstRun, DiedRust, DiedProgram, DiedGarden, Won, WonHeat, DiedIronDojo, DiedBoneCanyon, DiedNinefold, DiedVelorum, DiedTide, DiedObsidianThrone } // append-only

    /// <summary>One spoken line. <see cref="Clip"/> is the Resources/RunVoice clip name (see RunVoiceManifest).</summary>
    public readonly struct RunVoiceLine
    {
        public readonly string Speaker, Text, Clip;
        public RunVoiceLine(string speaker, string text, string clip) { Speaker = speaker; Text = text; Clip = clip; }
    }

    /// <summary>
    /// P6-04: Kessler's run-end lines (menu, after the summary) and the boss intro / phase-change lines.
    /// Mirrors the ChNNLines shape (static bank, clip names derived from keys) but lives in Flow because
    /// DialoguePlayer sits in World, which Flow cannot see; <see cref="RunVoice"/> publishes the same
    /// <see cref="SubtitleLine"/> event, so SubtitleDisplay shows these identically. Content is drawn from
    /// the story bible: Kessler the salvager (The Cairn, "the rig", Iris, the six-year mercy debt), the Rustfang
    /// free-hold, the Program, the Silent Garden, the Coil, the Obsidian Synod and Maelgorn.
    /// </summary>
    public static class KesslerRunLines
    {
        private const string K = "Kessler";

        private static readonly string[][] Kessler =
        {
            // FirstRun
            new[]
            {
                "First dive's always the ugliest, Cipher. You're back, and that counts.",
                "Easy. I pulled you out of the dark once. I'll do it again.",
                "Breathe. Everybody dies the first time down there. Most don't get a second.",
            },
            // DiedRust
            new[]
            {
                "The Rustfang chews up better fighters than you. Not many, but some.",
                "Coil blades in the dark. Watch your flanks, the front takes care of itself.",
                "Rust took you. Fine. Sit down, drink something, go again.",
            },
            // DiedProgram
            new[]
            {
                "The Program built that place to erase you. Don't walk it like you belong.",
                "Their guards swing like they were taught. Find the rhythm, then break it.",
                "Cold rooms, clean lines, no mercy. Answer it at your own pace.",
            },
            // DiedGarden
            new[]
            {
                "The Garden gets in your head. Next time, keep your head.",
                "Quiet down there, isn't it. Hear the bloom before it hears you.",
                "The Garden doesn't hate you. It doesn't care. Make it care.",
            },
            // Won
            new[]
            {
                "You closed it, Cipher. I'm not ashamed to say I held my breath.",
                "Clean through the Fracture. Come aboard, the rig's lit like a festival.",
                "Iris wants to know why you cut it so close. So do I.",
                "Mercy as rebellion looks good on you. The Cairn has your back.",
            },
            // WonHeat
            new[]
            {
                "With the heat turned up? Somebody's ledger just caught fire.",
                "Harder than it had to be, and you walked off it. Show-off.",
                "You paid extra and came out standing. Don't make it a habit.",
            },
            // DiedIronDojo
            new[]
            {
                "The Dojo teaches patience. You skipped the lesson.",
                "They guard high, they guard low. Hit the half they left open.",
                "You fought like a brawler in a house of masters. Slow down. Then cut.",
            },
            // DiedBoneCanyon
            new[]
            {
                "The canyon doesn't keep its dead down. Cut the Callers first.",
                "Keep the wall behind you and the Callers in front.",
                "You can't outlast bones. They've got all the time there is.",
            },
            // DiedNinefold
            new[]
            {
                "Violet glow means walk away. I know you hate walking away.",
                "Sappers throw slow. Bat the bombs back, and mind the crystals.",
                "Nine shafts, nine ways to die. Let's not find the other eight.",
            },
            // DiedVelorum
            new[]
            {
                "Velorum sells everything. Tonight it sold you.",
                "Gold lights, soft music, a price on your head. Never trust a polite city.",
                "Collectors fight for a cut. Give them one.",
            },
            // DiedTide
            new[]
            {
                "The water carries a charge. Mind where you stand, not just who you hit.",
                "Divers don't come head on. Watch the wet floor. Watch it twice.",
                "The Tide always comes back. So do you. See who tires first.",
            },
            // DiedObsidianThrone
            new[]
            {
                "The Throne has watched better swords than yours break. Disagree with it.",
                "If the floor's glowing, you should already be somewhere else.",
                "Glass knights are sharp, pretty, and they break. Keep hitting till they do.",
            },
        };

        private static readonly string[] OutcomeKeys = { "first", "rust", "program", "garden", "won", "wonheat", "irondojo", "bonecanyon", "ninefold", "velorum", "tide", "obsidianthrone" };

        // Boss lines by SectorId (A18.5: Rust = Kerrax, Program = the Ronin Edition, Silent Garden = the Warden; P13-09: Iron Dojo = Kaelen, Bone Canyon = Aldric, Ninefold Mines = Sever; P13-13: Velorum = the Broker, The Tide = Vane, Obsidian Throne = Maelgorn).
        // Clip names key on the speaker, so an old sector-numbered clip can never play the wrong line.
        private static readonly string[] BossSpeaker = { "Kerrax", "Edition", "Warden", "Kaelen", "Aldric", "Sever", "Broker", "Vane", "Maelgorn" };
        private static readonly string[][] BossIntroText =
        {
            // Kerrax
            new[]
            {
                "Everything on Drovis has a price, and yours is overdue.",
                "You owe the Coil, operative. I've come to collect.",
            },
            // Edition
            new[]
            {
                "Same blade. Same face. The asset stays on the network.",
                "Asset located. You were not built to leave.",
            },
            // Warden
            new[]
            {
                "The gate holds, operative. The Garden keeps what it grows.",
                "Nothing leaves this soil. Not root. Not you.",
            },
            // Kaelen
            new[]
            {
                "Bow when you enter my dojo. Then show me what you can break.",
                "High guard, low guard. You will learn which one kills you.",
            },
            // Aldric
            new[]
            {
                "The canyon remembers every knight who fell. I call them back.",
                "I swore to hold this pass. Death did not release me.",
            },
            // Sever
            new[]
            {
                "Nine shafts, one way out, and I am standing in it.",
                "Strike where I stand, operative. I will not be there.",
            },
            // Broker
            new[]
            {
                "Welcome to the auction. Lot one is you.",
                "I had excellent odds on your arrival. Do disappoint me slowly.",
            },
            // Vane
            new[]
            {
                "The water took my name and left me the blade. Come down.",
                "It is quiet below, operative. You will like it.",
            },
            // Maelgorn
            new[]
            {
                "Kneel or shatter. This throne has outlasted every sword.",
                "Another blade come to end the war. The war thanks you.",
            },
        };
        private static readonly string[][] BossPhaseText =
        {
            // Kerrax
            new[]
            {
                "You bruise my pride, not my business. The Coil collects.",
            },
            // Edition
            new[]
            {
                "You hesitate where I do not. They printed me without the mercy.",
            },
            // Warden
            new[]
            {
                "Roots do not break. Neither do I.",
            },
            // Kaelen
            new[]
            {
                "Enough forms. Students, to me. The lesson is speed.",
            },
            // Aldric
            new[]
            {
                "Rise, brothers. Stand with me once more.",
            },
            // Sever
            new[]
            {
                "You read my feints. Now read the dark behind you.",
            },
            // Broker
            new[]
            {
                "Bidding is closed. Collectors, take what we are owed.",
            },
            // Vane
            new[]
            {
                "Still breathing? Then the Tide goes where you are not looking.",
            },
            // Maelgorn
            new[]
            {
                "You cracked the glass. Now see what burns underneath.",
                "No more servants. No more patience. Meet my blade.",
            },
        };

        // P14: indexed by SectorId.
        private static readonly string[][] SectorIntroText =
        {
            // Rust
            new[]
            {
                "The Rustfang. Tight caves, Coil steel. Check your corners.",
                "Old pirate tunnels, new pirates. If a floor grate hisses, move.",
            },
            // Program
            new[]
            {
                "Program halls. They know your face in there. Don't stop to chat.",
                "The Program's house. Wipe your feet on whoever you like.",
            },
            // SilentGarden
            new[]
            {
                "The Silent Garden. If something blooms, don't admire it.",
                "Garden. Pretty, quiet, wants you dead. Stay moving.",
            },
            // IronDojo
            new[]
            {
                "The Iron Dojo. Let them swing first. Then teach them something.",
                "The Dojo runs cold. Stay close to the braziers.",
            },
            // BoneCanyon
            new[]
            {
                "The Bone Canyon. Whatever you drop may get back up.",
                "Bones underfoot, Callers somewhere behind them. Find the Callers.",
            },
            // NinefoldMines
            new[]
            {
                "Ninefold Mines. The crystals explode. Don't ask how I know.",
                "Down the shaft. If it glows violet, leave it alone.",
            },
            // Velorum
            new[]
            {
                "Velorum. Everyone here has a price, and they've guessed yours.",
                "The auction world. Smile at nobody.",
            },
            // Tide
            new[]
            {
                "The Tide. Water and live current. Pick dry footing.",
                "Deep water down there. Watch the floor before you watch the blade.",
            },
            // ObsidianThrone
            new[]
            {
                "The Obsidian Throne. Black glass. It cracks, you move.",
                "You're at the Throne. Nobody here is friendly, floor included.",
            },
        };

        // P14: keyed on the SkillTable id ("art.x"); one line, spoken on the first pick.
        private static readonly Dictionary<string, string> SkillLines = new Dictionary<string, string>
        {
            { SkillTable.ChargedSlash, "Charged Slash. Blade overhead, then all of it, downward." },
            { SkillTable.BladeThrow, "Blade Throw: let go mid-swing. Yes, it comes back." },
            { SkillTable.KiaiPalm, "Kiai Palm. Shove the air hard enough and it shoves them." },
            { SkillTable.ChainHook, "Chain Hook. If they won't come to you, insist." },
            { SkillTable.ElementImbue, "Element Imbue. Run your free hand from hilt to tip. Be quick." },
            { SkillTable.SpiritBlade, "Spirit Blade. Tap the hilt and you've got company." },
            { SkillTable.ShieldBashWave, "Shield Bash Wave. Punch with the shield. Mean it." },
            { SkillTable.RapidLash, "Rapid Lash. Crack it twice, quick. Keep it off your own ears." },
        };

        private static readonly string[] ShrineText =
        {
            "The Shrine of Echoes. You bring back echoes, it gives back something useful.",
        };

        private static readonly string[] RelicBoughtText =
        {
            "It's yours. No refunds, the Shrine doesn't do them.",
            "Old thing, good thing. Don't drop it.",
            "Bought. Now equip it, or it's just a very dear ornament.",
        };

        private static readonly string[] RelicEquippedText =
        {
            "It's on. Let's see if it earns its keep.",
            "Good pick. I'd have argued, but good pick.",
            "That one stays close. Make it count.",
        };

        public static RunVoiceLine[] Variants(KesslerOutcome o)
        {
            string[] t = Kessler[(int)o];
            var r = new RunVoiceLine[t.Length];
            for (int i = 0; i < t.Length; i++)
                r[i] = new RunVoiceLine(K, t[i], $"runvoice_kessler_{OutcomeKeys[(int)o]}_{i:00}");
            return r;
        }

        public static int BossIntroCount(int sector) => BossIntroText[Mathf.Clamp(sector, 0, BossSpeaker.Length - 1)].Length;

        public static RunVoiceLine BossIntro(int sector, int variant = 0)
        {
            int s = Mathf.Clamp(sector, 0, BossSpeaker.Length - 1);
            int v = Mathf.Clamp(variant, 0, BossIntroText[s].Length - 1);
            string suffix = v == 0 ? "" : $"_{v:00}";
            return new RunVoiceLine(BossSpeaker[s], BossIntroText[s][v], $"runvoice_boss_{BossSpeaker[s].ToLowerInvariant()}_intro{suffix}");
        }

        public static RunVoiceLine[] SectorIntros(SectorId sector) =>
            Bank(SectorIntroText[(int)sector], "runvoice_sector_" + sector.ToString().ToLowerInvariant());

        /// <summary>Null if the id has no line.</summary>
        public static RunVoiceLine? SkillPicked(string skillId) =>
            SkillLines.TryGetValue(skillId, out var t) ? new RunVoiceLine(K, t, "runvoice_skill_" + skillId.Replace("art.", "")) : (RunVoiceLine?)null;

        public static RunVoiceLine[] ShrineFirstVisit() => Bank(ShrineText, "runvoice_shrine");
        public static RunVoiceLine[] RelicBought() => Bank(RelicBoughtText, "runvoice_relic_bought");
        public static RunVoiceLine[] RelicEquipped() => Bank(RelicEquippedText, "runvoice_relic_equipped");

        private static RunVoiceLine[] Bank(string[] t, string key)
        {
            var r = new RunVoiceLine[t.Length];
            for (int i = 0; i < t.Length; i++) r[i] = new RunVoiceLine(K, t[i], $"{key}_{i:00}");
            return r;
        }

        /// <summary>Line for the boss entering its <paramref name="phase"/>-th phase (BossPhaseChanged.Phase: 1 = second phase). Null if it has none.</summary>
        public static RunVoiceLine? BossPhase(int sector, int phase)
        {
            if ((uint)sector >= BossSpeaker.Length || phase < 1 || phase > BossPhaseText[sector].Length) return null;
            return new RunVoiceLine(BossSpeaker[sector], BossPhaseText[sector][phase - 1], $"runvoice_boss_{BossSpeaker[sector].ToLowerInvariant()}_phase{phase}");
        }

        /// <summary>Every line in the bank, for the VO manifest export and tests.</summary>
        public static IEnumerable<RunVoiceLine> AllLines()
        {
            foreach (KesslerOutcome o in System.Enum.GetValues(typeof(KesslerOutcome)))
                foreach (var l in Variants(o)) yield return l;
            for (int s = 0; s < BossSpeaker.Length; s++)
            {
                for (int v = 0; v < BossIntroCount(s); v++) yield return BossIntro(s, v);
                for (int p = 1; BossPhase(s, p) is RunVoiceLine l; p++) yield return l;
            }
            foreach (SectorId s in System.Enum.GetValues(typeof(SectorId)))
                foreach (var l in SectorIntros(s)) yield return l;
            foreach (var id in SkillLines.Keys) yield return SkillPicked(id).Value;
            foreach (var bank in new[] { ShrineFirstVisit(), RelicBought(), RelicEquipped() })
                foreach (var l in bank) yield return l;
        }

        /// <summary>Win with Heat beats win; first-ever run beats the per-sector loss lines; else the sector the run died in.</summary>
        public static KesslerOutcome Outcome(bool won, SectorId sector, bool firstRun, int heat)
        {
            if (won) return heat > 0 ? KesslerOutcome.WonHeat : KesslerOutcome.Won;
            if (firstRun) return KesslerOutcome.FirstRun;
            return sector < SectorId.IronDojo ? KesslerOutcome.DiedRust + (int)sector : KesslerOutcome.DiedIronDojo + (sector - SectorId.IronDojo);
        }

        /// <summary>Random variant that never equals <paramref name="last"/> (-1 = none yet). <paramref name="rand"/> is any non-negative int.</summary>
        public static int NextVariant(int count, int last, int rand)
        {
            if (count <= 1) return 0;
            if (last < 0 || last >= count) return rand % count;
            int v = rand % (count - 1);
            return v >= last ? v + 1 : v;
        }
    }
}
