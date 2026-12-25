using System.Collections.Generic;
using Ronin7.Core;

namespace Ronin7.Flow
{
    /// <summary>N8: every name and description in the encyclopedia, by data name. Stats and weaknesses come from the game's data;
    /// the player's own weapons use <see cref="InfoText.Weapon"/>.</summary>
    public static class EncyclopediaText
    {
        public const string Shield = "EW_Shield";

        internal static readonly Dictionary<string, (string Name, string Body)> All = new Dictionary<string, (string, string)>
        {
            ["RL_AshScavenger"] = ("ASH SCAVENGER", "Picks up whatever weapon it finds. Weak alone, bad in a pack."),
            ["RL_DominionTrooper"] = ("DOMINION TROOPER", "A trained soldier. Any weapon, sometimes a shield."),
            ["RL_HunterDrone"] = ("HUNTER DRONE", "Flies at range and shoots. Its bolts can be sent back."),
            ["RL_ScanDrone"] = ("SCAN DRONE", "Never attacks. Its beam halves the damage an ally takes. Destroy it and that ally staggers."),
            ["RL_IronWarden"] = ("IRON WARDEN", "Heavy armour and a staff. Your hits do not stop its attack."),
            ["RL_GraveGuardian"] = ("GRAVE GUARDIAN", "A ghost that guards the dead. It is open only while it attacks."),
            ["RL_DreamGhost"] = ("DREAM GHOST", "Vanishes and appears at your side. Watch the floor for the mark."),
            ["RL_Duelist"] = ("DUELIST", "Holds up a guard, blocks from the front and strikes back."),
            ["RL_Leaper"] = ("LEAPER", "Keeps away, crouches, then jumps at you with its claws."),
            ["RL_BannerCommander"] = ("BANNER COMMANDER", "Its flag makes allies attack faster. Take it down first."),
            ["RL_StanceMonk"] = ("STANCE MONK", "Guards high or low and keeps switching. Hit the open half."),
            ["RL_BoneCaller"] = ("BONE CALLER", "Raises both arms to bring a fallen enemy back. Hurry to stop it."),
            ["RL_Sapper"] = ("SAPPER", "Throws two bombs: one at you, one where you would dodge. Hit a bomb to send it back."),
            ["RL_Collector"] = ("COLLECTOR", "Its hits steal Shards, then it runs. Defeat it to get them back."),
            ["RL_Diver"] = ("DIVER", "Sinks into the floor and comes up under you. Leave the ripple."),
            ["RL_GlassKnight"] = ("GLASS KNIGHT", "Its glass armour stops most damage. Break it and every hit counts more."),
            ["RL_RustJackal"] = ("RUST JACKAL", "Runs straight at you and cuts with two blades. Step out of its line."),
            ["RL_SlagHauler"] = ("SLAG HAULER", "Slow, with a huge hammer. Dodge the slam from above."),
            ["RL_ChainMarshal"] = ("CHAIN MARSHAL", "Three glaive cuts in a row, then a low sweep to dodge."),
            ["RL_ScrapMantis"] = ("SCRAP MANTIS", "A machine with blades for arms. Both cut at once."),
            ["RL_VoidJelly"] = ("VOID JELLY", "Floats and shoots rings and fans of light. Too close, it shocks everything around it."),

            ["RL_Kerrax"] = ("KERRAX", "Lord of the Rustfang. Crouches, then charges in a straight line."),
            ["RL_Edition"] = ("THE EDITION", "A copy of you. It guards, blocks and strikes back."),
            ["RL_Warden"] = ("THE WARDEN", "Keeper of the Silent Garden. Heavy claws, and hits do not stop it."),
            ["RL_Kaelen"] = ("MASTER KAELEN", "Head of the Iron Dojo. Guards high or low. Hit the open half."),
            ["RL_Aldric"] = ("ALDRIC", "A knight of the Bone Canyon. The fallen rise again for him."),
            ["RL_Sever"] = ("SEVER", "A ninja who vanishes. Later he appears behind you: listen for him."),
            ["RL_Broker"] = ("THE BROKER", "Shoots from far away. Later he puts the gun down and comes to you."),
            ["RL_VaneWraith"] = ("VANE", "A wraith from the Tide. Vanishes, and later appears behind you."),
            ["RL_Maelgorn"] = ("MAELGORN", "He sits on the Obsidian Throne. Three fights in one, each with its own answer."),

            ["Rust"] = ("THE RUSTFANG", "Scrap yards and old engines. Steam bursts from the floor grates after a hiss."),
            ["Program"] = ("THE PROGRAM", "A cold machine world. If the scan beam finds you, enemies attack faster for a while."),
            ["SilentGarden"] = ("THE SILENT GARDEN", "Quiet and green. The drifting pollen poisons you and heals enemies."),
            ["IronDojo"] = ("THE IRON DOJO", "A frozen school of war. Stand near a brazier before the cold hurts you."),
            ["BoneCanyon"] = ("THE BONE CANYON", "Dust and old bones. Ribs snap up where an enemy fell."),
            ["NinefoldMines"] = ("THE NINEFOLD MINES", "Violet crystals. Hit one and it explodes after a moment, on anyone near it."),
            ["Velorum"] = ("VELORUM", "Gold and gambling. Defeat the marked enemy in time for extra Shards, or it goes wild."),
            ["Tide"] = ("THE TIDE", "Half the floor floods and shocks, then the other half."),
            ["ObsidianThrone"] = ("THE OBSIDIAN THRONE", "Black stone and lava. Floor plates melt and stay hot for the whole fight."),

            [WeaponId.Katana] = ("KATANA", null),
            [WeaponId.TwinWakizashi] = ("DOUBLE KATANA", null),
            [WeaponId.PolearmShield] = ("POLEARM + SHIELD", null),

            ["EW_Sword"] = ("SWORD", "Cuts from above, or left then right. Easy to parry."),
            ["EW_Spear"] = ("SPEAR", "Long reach. One or two thrusts, or a low sweep you must dodge."),
            ["EW_HeavyAxe"] = ("HEAVY AXE", "Slow. The slam from above cannot be parried: dodge it."),
            ["EW_Dagger"] = ("DAGGERS", "Two short blades and quick cuts, one after another."),
            ["EW_Baton"] = ("BATON", "One plain strike. Good to learn the parry on."),
            [Shield] = ("SHIELD", "Stops most of your damage. Swing hard to get through. Its bash cannot be parried."),
            ["EW_Staff"] = ("STAFF", "Slow orbs that bend toward you. Up close, a short jab."),
            ["EW_Bow"] = ("BOW", "A long draw, then an arrow in an arc. Hit it to send it back."),
            ["EW_Crossbow"] = ("CROSSBOW", "A line shows the aim, then a very fast bolt. Long reload."),
            ["EW_Blaster"] = ("BLASTER", "Three quick shots, or one big slow one. All can be sent back."),
            ["EW_Banner"] = ("BANNER", "A flag on a pole. The jab is weak, the flag helps the others."),
            ["EW_Bomb"] = ("BOMB", "Thrown high. The ring shows the blast. Hit it to send it back."),
            ["EW_TwinBlade"] = ("TWIN BLADES", "Two cuts at the end of a run."),
            ["EW_Hammer"] = ("HAMMER", "Wide swings, and a slam from above you must dodge."),
            ["EW_Glaive"] = ("GLAIVE", "Three cuts in a row, or a low sweep you must dodge."),
        };

        internal static (string Name, string Body) Of(string id) => All.TryGetValue(id, out var t) ? t : (id, "");

        internal static SectorId Sector(string id) => (SectorId)System.Enum.Parse(typeof(SectorId), id);

        internal static SectorId BossSector(string id) => id switch
        {
            "RL_Kerrax" => SectorId.Rust,
            "RL_Edition" => SectorId.Program,
            "RL_Kaelen" => SectorId.IronDojo,
            "RL_Aldric" => SectorId.BoneCanyon,
            "RL_Sever" => SectorId.NinefoldMines,
            "RL_Broker" => SectorId.Velorum,
            "RL_VaneWraith" => SectorId.Tide,
            "RL_Maelgorn" => SectorId.ObsidianThrone,
            _ => SectorId.SilentGarden,
        };
    }
}
