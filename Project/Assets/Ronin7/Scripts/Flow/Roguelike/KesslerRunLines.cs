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
                "First dive's always the ugliest, Cipher. You're back on the table, and that's the part that counts.",
                "Easy. I pulled you out of the Fracture once, I'll do it again. The rig's still warm, and so am I.",
                "Six years ago you spared me when the book said don't. Least I can do is stitch you up twice.",
                "Breathe. Everybody dies the first time down there. Most just don't wake up on a salvager's table after.",
            },
            // DiedRust
            new[]
            {
                "The Rustfang chews up better fighters than you. Gryph's old hold is carved into those caves. Learn the pits.",
                "Coil blades in the dark, Cipher. Watch your flanks first, the front will take care of itself.",
                "Rust took you. Fine. It takes everybody on the first pass. Sit down, drink something, go again.",
                "You were still counting exits when they closed. Don't count. Listen for the edge.",
            },
            // DiedProgram
            new[]
            {
                "The Program built that place to erase you, Cipher. Don't walk its halls like you belong there.",
                "Cold rooms, clean lines, no mercy. That's the Program talking. Answer it with your own pace.",
                "Their guards swing like they were taught. Because they were. Find the rhythm, then break it.",
                "I've seen what the Program does to operatives. Don't hand it a second sample of you. Go again.",
            },
            // DiedGarden
            new[]
            {
                "The Silent Garden gets in your head. Khall's grief took root in there too. Don't let it take yours.",
                "You made it to the Garden. That's further than most. The last stretch is the one that bites.",
                "Quiet down there, isn't it. Too quiet. Hear the bloom before it hears you.",
                "One more breath, Cipher. The Garden doesn't hate you. It just doesn't care. Make it care.",
            },
            // Won
            new[]
            {
                "You closed it, Cipher. The Fracture's quiet. I'm not ashamed to say I held my breath the whole way.",
                "Maelgorn's machine stalled for a day. The war is the product, and you just broke the line. Good work.",
                "Iris would have loved to see that. Hell, so would I. Come aboard, the rig is lit up like a festival.",
                "Mercy as rebellion. That's what you do, Cipher. Rest now. The Cairn has your back.",
            },
            // WonHeat
            new[]
            {
                "With the heat turned all the way up? The Synod will feel that one in its ledgers, Cipher.",
                "Hardest run I've watched, and you walked off it. The Ten Syndicates can keep their wars. We keep you.",
                "You paid the full price and came out standing. Save some luck for the next dive.",
                "That's not a run, that's a statement. The Cairn is still ringing. Somebody tell Velorum.",
            },
            // DiedIronDojo
            new[]
            {
                "The Iron Dojo trains its students to wait. You didn't. Next time, let them move first.",
                "Cold floors, hot braziers, and every stance a trap. Read the feet, Cipher, not the blade.",
                "Kaelen's pupils don't hate you. They just think you're a lesson. Prove them wrong.",
                "You fought like a brawler in a house of masters. Slow down. Breathe. Then cut.",
            },
            // DiedBoneCanyon
            new[]
            {
                "The Bone Canyon doesn't keep its dead down, Cipher. Finish what you drop, every time.",
                "Dust in your eyes and bones at your back. Keep the wall behind you and the Callers in front.",
                "Aldric's knights rode into that canyon a century ago. Most of them are still out there. Walking.",
                "You can't outlast the bones. They've got all the time in the world. Hit hard, keep moving.",
            },
            // DiedNinefold
            new[]
            {
                "The Ninefold Mines go off like a festival. You were standing in the fireworks, Cipher.",
                "Violet glow means walk away. I know you hate walking away. Do it anyway.",
                "Sever's sappers rig the walls before you walk in. Watch the crystals, not the shadows.",
                "Nine shafts, nine ways to die. You found one. Let's not find the other eight.",
            },
            // DiedVelorum
            new[]
            {
                "Velorum sells everything, Cipher. Tonight it sold you. Go back and haggle with a blade.",
                "Gold lights, soft music, and a price on your head. Never trust a city that smiles.",
                "The Broker had odds on you before you landed. Make somebody lose a fortune next time.",
                "Collectors don't fight for honour, they fight for a cut. Give them one.",
            },
            // DiedTide
            new[]
            {
                "The Tide always comes back, Cipher. So do you. Let's see who gets tired first.",
                "Water carries a charge down there. Mind where you stand, not just who you hit.",
                "Divers don't come at you head on. Watch the wet floor. Watch it twice.",
                "Vane knows those depths better than anyone living. You only have to know them once.",
            },
            // DiedObsidianThrone
            new[]
            {
                "The Obsidian Throne has watched better swords than yours melt. Prove it wrong.",
                "Black glass, red cracks. If the floor starts glowing, you should already be somewhere else.",
                "Maelgorn's knights are glass, Cipher. Sharp, pretty, and they break. Hit them like you mean it.",
                "You got within sight of that chair. Nobody sits down who hasn't been knocked down first.",
            },
        };

        private static readonly string[] OutcomeKeys = { "first", "rust", "program", "garden", "won", "wonheat", "irondojo", "bonecanyon", "ninefold", "velorum", "tide", "obsidianthrone" };

        // Boss lines by SectorId (A18.5: Rust = Kerrax, Program = the Ronin Edition, Silent Garden = the Warden; P13-09: Iron Dojo = Kaelen, Bone Canyon = Aldric, Ninefold Mines = Sever; P13-13: Velorum = the Broker, The Tide = Vane, Obsidian Throne = Maelgorn).
        // Text only until P14 voices them: RunVoice shows the line when no clip exists.
        // Phase 1 = second phase. Clip names key on the speaker, so an old sector-numbered clip can never play the wrong line.
        private static readonly string[] BossSpeaker = { "Kerrax", "Edition", "Warden", "Kaelen", "Aldric", "Sever", "Broker", "Vane", "Maelgorn" };
        private static readonly string[] BossIntroText =
        {
            "Everything on Drovis has a price, operative, and yours is overdue. Come and settle it.",
            "Same blade. Same face. The asset stays on the network.",
            "The gate holds, operative. The Garden keeps what it grows, and it will keep you.",
            "Bow when you enter my dojo. High guard, low guard. Show me which one you can break.",
            "The canyon remembers every knight who fell here. I call them back, operative. Every one.",
            "Nine shafts, one way out, and I am standing in it. Watch the blade, not the shadow.",
            "Welcome to the auction, operative. Lot one is you. Do try not to damage the merchandise.",
            "The water took my name and left me the blade. Come down here, operative. It is quiet.",
            "Kneel or shatter. This throne has outlasted every sword that came to take it.",
        };
        private static readonly string[][] BossPhaseText =
        {
            new[] { "You bruise my pride, not my business. The Coil does not bleed out. It collects." },
            new[] { "You hesitate where I do not. They printed me without the mercy." },
            new[] { "Roots do not break, and neither do I. Come, feel the weight of it." },
            new[] { "Enough forms. Students, to me. The lesson is speed." },
            new[] { "Rise, brothers. The oath outlives the flesh. Stand with me once more." },
            new[] { "You read my feints. Now read the dark behind you." },
            new[] { "Bidding is closed. Collectors, take what we are owed. I will handle this one by hand." },
            new[] { "Still breathing? Then the Tide goes where you are not looking." },
            new[] { "You cracked the glass. Now see what burns underneath. Ash, to your master.", "Enough. No more servants, no more patience. Meet my blade, or be buried by it." },
        };

        public static RunVoiceLine[] Variants(KesslerOutcome o)
        {
            string[] t = Kessler[(int)o];
            var r = new RunVoiceLine[t.Length];
            for (int i = 0; i < t.Length; i++)
                r[i] = new RunVoiceLine(K, t[i], $"runvoice_kessler_{OutcomeKeys[(int)o]}_{i:00}");
            return r;
        }

        public static RunVoiceLine BossIntro(int sector)
        {
            int s = Mathf.Clamp(sector, 0, BossSpeaker.Length - 1);
            return new RunVoiceLine(BossSpeaker[s], BossIntroText[s], $"runvoice_boss_{BossSpeaker[s].ToLowerInvariant()}_intro");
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
                yield return BossIntro(s);
                for (int p = 1; BossPhase(s, p) is RunVoiceLine l; p++) yield return l;
            }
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
