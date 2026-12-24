using System.Globalization;
using System.Text;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Player;
using UnityEngine;

namespace Ronin7.Flow
{
    /// <summary>P13-15b: body texts of the <see cref="InfoPopup"/>. Pure. Numbers come from the controllers' own constants and the
    /// boon assets; the few that live in weapon assets are pinned by InfoTextTests.</summary>
    public static class InfoText
    {
        private const string How = "<color=#FFE680>HOW:</color> ", With = "<color=#80D8FF>WORKS WITH:</color> ";
        private const string Auto = How + "Automatic. ";

        private static bool Left => GameSettings.Active.LeftHanded;
        private static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";
        private static string Signed(float v, string unit) => (v < 0f ? "" : "+") + N(v) + unit;

        // ---- boons ----

        /// <summary>The one big line on a boon card; null for an unknown id. The full text is in <see cref="Boon"/>.</summary>
        internal static string Headline(string id)
        {
            switch (id)
            {
                case BoonId.KeenEdge: return "+5% blade and posture damage";
                case BoonId.Whetstone: return "First hit deals double";
                case BoonId.Ironskin: return "+10 max HP";
                case BoonId.SecondSkin: return "+15 max HP";
                case BoonId.Bloodletter: return "Heal 3 HP per kill";
                case BoonId.FlowInitiate: return "Every 3rd perfect parry staggers all nearby";
                case BoonId.ComboInitiate: return "Reversed swings count twice";
                case BoonId.SunderBeat: return "Perfect parries throw enemies back";
                case BoonId.FollowThrough: return "Every 5th combo hit sends a wave";
                case BoonId.SecondWind: return "A killing blow leaves you at 30% HP";
                case BoonId.GrantWeakpointSight: return "Head hits deal +60%";
                case BoonId.GrantOverdrive: return "Slow enemies and hit 50% harder";
                case BoonId.GrantPhaseStep: return "Blink up to 4 m";
                case BoonId.GrantUnbroken: return "A killing blow leaves you at 1 HP";
                case BoonId.GrantMirror: return "A ghost fights beside you";
                case BoonId.IronWall: return "Blocks one strike every 10 s";
                case BoonId.LongStagger: return "Enemies stagger 20% longer";
                case BoonId.Riposte: return "Parry, then hit: +75%. All boons: x2 at most";
                case BoonId.Counterweight: return "Heal 4 HP per perfect parry";
                case BoonId.Zanshin: return "Enemies slow down for 1.5 s";
                case BoonId.RecklessFlow: return "Stronger parry streaks, easier to break";
                case BoonId.ThunderRiposte: return "Ripostes arc to nearby enemies";
                case BoonId.MomentumKeeper: return "Kills keep your combo alive";
                case BoonId.Whirlwind: return "Hit two at once: +30% to both";
                case BoonId.CrimsonTide: return "Combo 3+: bleeds twice as strong";
                case BoonId.SerratedEdge: return "Hits make enemies bleed";
                case BoonId.OpenVeins: return "+20% on bleeding enemies";
                case BoonId.Exsanguinate: return "Heal 6 HP per bleeding kill";
                case BoonId.StaticEdge: return "Every 4th hit arcs lightning";
                case BoonId.Conductor: return "Lightning jumps one enemy further";
                case BoonId.Thunderclap: return "Blade clashes shock nearby enemies";
                case BoonId.QuickDraw: return "First hit from the hip: x2.5";
                case BoonId.HeavyHand: return "+25% posture damage";
                case BoonId.Guillotine: return "Posture breaks hit for triple";
                case BoonId.Headhunter: return "+25% precision damage";
                case BoonId.Quickened: return "Kills cut cooldowns by 3 s";
                case BoonId.Afterimage: return "+1 Phase Step charge";
                case BoonId.Overclock: return "Overdrive charges 50% faster";
                case BoonId.EchoTwin: return "Mirror lasts 10 s longer";
                case BoonId.GhostStep: return "Phase Step can perfect parry";
                case BoonId.LacqueredArmor: return "First enemy hit each room does nothing";
                case BoonId.LastStand: return "Below 30% HP: hit harder, take less";
                case BoonId.GlassEdge: return "+35% damage, -25 max HP";
                case BoonId.BloodPrice: return "Heal 8 HP per kill, no Forge mending";
                case BoonId.HollowOath: return "Double Epic boons, -20% max HP";
                case BoonId.SkillChargedSlash: return "One heavy overhead cut";
                case BoonId.SkillBladeThrow: return "Throw your blade, then recall it";
                case BoonId.SkillKiaiPalm: return "A wind wall pushes enemies and bolts back";
                case BoonId.SkillSpiritBlade: return "Your sheathed blade flies out and fights";
                case BoonId.SkillShieldBashWave: return "Shield punch sends a shockwave";
                case BoonId.SkillRapidLash: return "The whip cracks by itself for 5 s";
                case BoonId.SkillChainHook: return "Yank an enemy to you";
                case BoonId.SkillElementImbue: return "Add your element to the whip";
                default: return null;
            }
        }

        /// <param name="temper">The Forge's TEMPER picker: "next" is the tempered value, not another stack.</param>
        public static string Boon(BoonDefinition b, int stacks, int temperLevel, bool temper = false)
        {
            var sb = new StringBuilder(256);
            bool gives = b.effect == BoonEffectKind.GrantAbility || b.effect == BoonEffectKind.GrantSkill;
            if (gives) sb.Append(Skill(b.abilityId));
            else
            {
                sb.Append(b.description).Append('\n').Append(Auto).Append(When(b.effect));
                string with = Pairs(b);
                if (with != null) sb.Append('\n').Append(With).Append(with);
            }
            sb.Append("\n<color=#FFD966>OWNED ").Append(stacks).Append('/').Append(b.maxStacks).Append("</color>");
            float scale = 1f + 0.5f * temperLevel; // BoonInventory.TemperScale
            if (stacks > 0) AppendTotal(sb, "\nNow: ", b, stacks, scale);
            if (temper) AppendTotal(sb, "\nTempered: ", b, stacks, scale + 0.5f);
            else if (stacks < b.maxStacks) AppendTotal(sb, stacks > 0 ? "\nWith one more: " : "\nGives: ", b, stacks + 1, scale);
            return sb.ToString();
        }

        private static void AppendTotal(StringBuilder sb, string label, BoonDefinition b, int n, float scale)
        {
            string first = Total(b.effect, b.magnitude * scale, n);
            string second = b.hasSecondary ? Total(b.secondaryEffect, b.secondaryMagnitude * scale, n) : null;
            if (first == null && second == null) return;
            sb.Append(label).Append(first);
            if (first != null && second != null) sb.Append(", ");
            sb.Append(second);
        }

        /// <summary>What <paramref name="n"/> stacks add up to, clamped like the consumer; null when a stack count says nothing.</summary>
        internal static string Total(BoonEffectKind kind, float m, int n)
        {
            float sum = m * n;
            switch (kind)
            {
                case BoonEffectKind.BladeDamageMultiplier: return "+" + Pct(Mathf.Pow(1f + m, n) - 1f) + " blade damage";
                case BoonEffectKind.MaxHealthAdd: return Signed(sum, " max HP");
                case BoonEffectKind.HealOnKill: return Signed(sum, " HP per kill");
                case BoonEffectKind.ParryFlowBonus: return "+" + Pct(sum) + " parry flow";
                case BoonEffectKind.ComboBonus: return "+" + Pct(sum) + " combo bonus";
                case BoonEffectKind.PostureDamage: return "+" + Pct(Mathf.Min(sum, 1f)) + " posture damage";
                case BoonEffectKind.Precision: return "+" + Pct(sum) + " on precision hits";
                case BoonEffectKind.ParryWindow: return "+" + N(Mathf.Min(sum * 0.12f, 0.04f)) + " s perfect window";
                case BoonEffectKind.StaggerDuration: return "+" + Pct(Mathf.Min(sum, 0.5f)) + " stagger time";
                case BoonEffectKind.DamageReduction: return "-" + Pct(Mathf.Min(sum, 0.4f)) + " damage taken";
                case BoonEffectKind.AbilityHaste: return "-" + Pct(Mathf.Min(sum, PlayerCombatModifiers.MaxAbilityHaste)) + " cooldowns";
                case BoonEffectKind.HealOnPerfectParry: return Signed(sum, " HP per perfect parry");
                case BoonEffectKind.ComboWindow: return Signed(sum, " s combo window");
                case BoonEffectKind.MultiHitBonus: return "+" + Pct(sum) + " to both";
                case BoonEffectKind.Bleed: return Pct(0.05f + sum) + " of the hit as bleed";
                case BoonEffectKind.BleedVulnerability: return "+" + Pct(sum) + " on bleeding enemies";
                case BoonEffectKind.HealOnBleedKill: return Signed(sum, " HP per bleeding kill");
                case BoonEffectKind.StaticChain: return N(sum) + " lightning damage";
                case BoonEffectKind.ChainJumps: return "+" + N(sum) + " jumps, +" + N(1.5f * sum) + " m";
                case BoonEffectKind.ClashShock: return N(sum) + " shock damage";
                case BoonEffectKind.PostureBreakBonus: return "x" + N(1f + sum) + " break bonus";
                case BoonEffectKind.OverdriveCharge: return "+" + Pct(sum) + " charge per hit";
                case BoonEffectKind.OverdriveLifesteal: return Signed(sum, " HP per Overdrive hit");
                case BoonEffectKind.MirrorDuration: return Signed(sum, " s ghost");
                case BoonEffectKind.LastStand: return "+" + Pct(sum) + " damage when low";
                case BoonEffectKind.MaxHealthPercent: return "-" + Pct(-sum) + " max HP";
                case BoonEffectKind.RiposteDamage: return "riposte +" + Pct(RiposteLogic.DamageScale - 1.25f + Mathf.Max(0.25f, sum));
                case BoonEffectKind.PhaseCharges: return Signed(sum, " Phase Step charge");
                case BoonEffectKind.ParryStreakTimeout: return Signed(sum, " s streak time");
                case BoonEffectKind.ParryRally: return N(sum) + " m stagger ring";
                case BoonEffectKind.ParryShove: return N(sum) + " m push";
                case BoonEffectKind.ComboReversal: return N(Mathf.Round(sum)) + " combo hits per reversed swing";
                case BoonEffectKind.ComboWave: return "a wave for " + Pct(sum) + " of the hit";
                case BoonEffectKind.ComboKeepOnKill: return N(sum) + " s of combo per kill";
                case BoonEffectKind.FirstHitBonus: return "x" + N(1f + sum) + " on the first hit";
                case BoonEffectKind.CooldownOnKill: return "-" + N(sum) + " s per kill";
                case BoonEffectKind.RoomWard: return Mathf.CeilToInt(sum) + " free hit(s) per room";
                case BoonEffectKind.AutoParry: return "one parry every " + N(Enemies.Enemy.AutoParrySeconds / sum) + " s";
                default: return null;
            }
        }

        private static string When(BoonEffectKind kind)
        {
            switch (kind)
            {
                case BoonEffectKind.HealOnKill: return "Fires on every kill.";
                case BoonEffectKind.ParryFlowBonus: return "Each parry in a row makes your hits stronger.";
                case BoonEffectKind.ComboBonus:
                case BoonEffectKind.ComboWindow: return "Keep landing hits to build the combo.";
                case BoonEffectKind.ComboReversal: return "Cut back the way you came. Hits on different enemies build the combo too.";
                case BoonEffectKind.ComboWave: return "Hits on different enemies count, and so do reversed swings with Reversal.";
                case BoonEffectKind.ComboKeepOnKill: return "Fires on every kill.";
                case BoonEffectKind.ParryRally: return "Getting hit or a parry that is not perfect starts the count again.";
                case BoonEffectKind.ParryShove: return "Fires on a perfect parry. Bosses are not pushed.";
                case BoonEffectKind.FirstHitBonus: return "Fires on blade hits.";
                case BoonEffectKind.CooldownOnKill: return "Fires on every kill.";
                case BoonEffectKind.RoomWard: return "Fires on the first strike or bolt that gets through.";
                case BoonEffectKind.AutoParry: return "Keep your blade up between you and the enemy.";
                case BoonEffectKind.ReviveOnce: return "Fires on the first killing blow.";
                case BoonEffectKind.PostureDamage: return "Fires on every blade hit; fills the enemy's posture bar faster.";
                case BoonEffectKind.Precision: return "Fires on hits to the head or a weak point.";
                case BoonEffectKind.ParryWindow: return "Meet the strike with your blade at the last moment.";
                case BoonEffectKind.StaggerDuration: return "Fires when you parry an enemy.";
                case BoonEffectKind.DamageReduction: return "Fires on every hit you take.";
                case BoonEffectKind.HealOnPerfectParry: return "Fires on a perfect parry.";
                case BoonEffectKind.MultiHitBonus: return "Cut through two enemies in one swing.";
                case BoonEffectKind.Bleed: return "Fires on every blade hit.";
                case BoonEffectKind.BleedVulnerability: return "Fires while the enemy bleeds.";
                case BoonEffectKind.HealOnBleedKill: return "Fires when an enemy dies while bleeding.";
                case BoonEffectKind.StaticChain: return "Fires on every 4th hit.";
                case BoonEffectKind.ChainJumps: return "Fires whenever your lightning arcs.";
                case BoonEffectKind.ClashShock: return "Fires when your blade stops an enemy blade.";
                case BoonEffectKind.PostureBreakBonus: return "Fires when an enemy's posture bar breaks.";
                case BoonEffectKind.OverdriveCharge: return "Counts while you own Overdrive.";
                case BoonEffectKind.MirrorDuration: return "Counts on every Mirror summon.";
                case BoonEffectKind.LastStand: return "On while you are below " + Pct(PlayerCombatModifiers.LastStandThreshold) + " HP.";
                case BoonEffectKind.RiposteChain: return "Fires when a riposte lands.";
                case BoonEffectKind.ComboBleed: return "On at combo 3 or higher. Hits on different enemies build the combo.";
                case BoonEffectKind.GhostStep: return "Fires when you Phase Step just before a strike lands.";
                case BoonEffectKind.EpicWeight: return "Counts in every boon offer.";
                default: return "Always on.";
            }
        }

        private static string Pairs(BoonDefinition b)
        {
            if (b.requiresTags != null && b.requiresTags.Length > 0) return "needs a " + string.Join(" boon and a ", b.requiresTags) + " boon.";
            switch (b.effect)
            {
                case BoonEffectKind.OverdriveCharge: return "needs Overdrive.";
                case BoonEffectKind.MirrorDuration: return "needs Mirror.";
                case BoonEffectKind.PhaseCharges: return "needs Phase Step.";
                case BoonEffectKind.ChainJumps: return "needs lightning: Static Edge or Thunderclap.";
                case BoonEffectKind.BleedVulnerability:
                case BoonEffectKind.HealOnBleedKill: return "needs a bleed, like Serrated Edge.";
                case BoonEffectKind.Bleed: return "Open Veins, Exsanguinate, Crimson Tide.";
                case BoonEffectKind.StaticChain: return "Conductor.";
                case BoonEffectKind.AbilityHaste: return "Mirror and every skill on the skill panel.";
                case BoonEffectKind.HealOnPerfectParry:
                case BoonEffectKind.ParryWindow: return "Riposte and Zanshin.";
                case BoonEffectKind.PostureDamage: return "Guillotine.";
                case BoonEffectKind.PostureBreakBonus: return "posture damage, like Heavy Hand.";
                case BoonEffectKind.Precision: return "Weakpoint Sight.";
                case BoonEffectKind.ComboReversal: return "Follow Through and Momentum Keeper.";
                case BoonEffectKind.ComboWave: return "Reversal and Momentum Keeper.";
                case BoonEffectKind.ComboKeepOnKill: return "Follow Through and Reversal.";
                case BoonEffectKind.CooldownOnKill: return "Zanshin and every skill on the skill panel.";
                case BoonEffectKind.ParryRally:
                case BoonEffectKind.ParryShove: return "other parry boons.";
                case BoonEffectKind.ParryFlowBonus: return "other parry boons.";
                default: return null;
            }
        }

        // ---- abilities and skills ----

        public static string SkillName(string id)
        {
            foreach (var p in SkillText.Passives) if (p.Id == id) return p.Label;
            return SkillText.Name(id);
        }

        /// <summary>Effect, activation and pairings of an ability or active skill.</summary>
        public static string Skill(string id)
        {
            string trigger = SkillText.Trigger(id, Left);
            switch (id)
            {
                case AbilityId.Mirror:
                    return "A ghost fights beside you for " + N(MirrorSummonController.ActiveSeconds) + " s.\nCooldown: " + N(MirrorSummonController.CooldownSeconds)
                        + " s\n" + How + trigger + " for 0.4 s.\n" + With + "Shadow Twin.";
                case AbilityId.Overdrive:
                    return "Enemies slow down and your hits deal +50% for about 3 s.\nCharge: 5 hits\n" + How + trigger + " for 0.4 s once charged.\n" + With + "Overclock.";
                case AbilityId.WeakpointSight:
                    return "Marks enemies within 15 m. Head hits deal +60%.\nNo cooldown\n" + How + trigger + " for 0.6 s to turn it on or off.\n" + With + "Drovis Bounty.";
                case AbilityId.PhaseStep:
                    return "Blink up to 4 m.\nCooldown: 2.5 s\n" + How + trigger + ".";
                case AbilityId.Unbroken:
                    return "A killing blow leaves you at 1 HP.\nOnce per run\n" + Auto + "Fires on the killing blow.";
                case AbilityId.Zanshin:
                    return "Enemies slow to " + Pct(ZanshinLogic.Scale) + " for " + N(ZanshinLogic.RealSeconds) + " s.\nCooldown: " + N(ZanshinLogic.Cooldown)
                        + " s\n" + Auto + trigger + ": meet the strike at the last moment.\n" + With + "Riposte.";
                case AbilityId.Riposte:
                    return "Your next hit deals +" + Pct(RiposteLogic.DamageScale - 1f) + " and x" + N(RiposteLogic.PostureScale) + " posture damage.\n" + Auto + trigger
                        + ", then hit within " + N(RiposteLogic.Window) + " s.\nAll damage boons together stop at x" + N(PlayerCombatModifiers.MaxBoonMultiplier) + ".\n" + With + "Thunder Riposte.";
                case AbilityId.QuickDraw:
                    return "The first hit within " + N(QuickDrawLogic.HitWindow) + " s of a fast draw deals x" + N(QuickDrawLogic.DamageScale) + ".\n" + Auto
                        + trigger + ": pull the sheathed weapon out quickly. Sheathe it to re-arm.";
            }
            string gesture = SkillText.Gesture(id, Left);
            if (gesture == null) return null;
            string what;
            float cooldown;
            switch (id)
            {
                case SkillTable.ChargedSlash: what = "A wave flies " + N(ChargeLogic.Range) + " m and deals " + Pct(ChargeLogic.DamageFraction) + " of a full hit."; cooldown = ChargeLogic.Cooldown; break;
                case SkillTable.BladeThrow: what = "The blade flies at an enemy within " + N(ThrowLogic.HomingRange) + " m and cuts through."; cooldown = ThrowLogic.Cooldown; break;
                case SkillTable.KiaiPalm: what = "A wind wall goes " + N(KiaiLogic.Range) + " m: " + N(KiaiLogic.Posture) + " posture damage, pushes enemies " + N(KiaiLogic.Shove) + " m, turns bolts back."; cooldown = KiaiLogic.Cooldown; break;
                case SkillTable.SpiritBlade: what = "The blade on your hip flies out and fights by itself for " + N(SpiritBladeLogic.GuardSeconds) + " s, " + Pct(SpiritBladeLogic.DamageFraction) + " of a full hit per cut, and it parries one strike."; cooldown = SpiritBladeLogic.Cooldown; break;
                case SkillTable.ChainHook: what = "Pulls the nearest enemy to " + N(ChainLogic.Standoff) + " m in front of you."; cooldown = ChainHookController.CooldownSeconds; break;
                case SkillTable.ShieldBashWave: what = "Staggers every enemy within " + N(ShieldBashLogic.Range) + " m in front of you. No damage."; cooldown = ShieldBashLogic.Cooldown; break;
                case SkillTable.ElementImbue: what = "Your weapon carries an element for " + N(ImbueLogic.Duration) + " s."; cooldown = ImbueLogic.Cooldown; break;
                default: what = "The whip cracks by itself for " + N(RapidLashLogic.Duration) + " s."; cooldown = RapidLashLogic.Cooldown; break;
            }
            return what + "\nCooldown: " + N(cooldown) + " s\n" + How + trigger + ", pick it, then:\n" + gesture + "\n" + With + "Quickened.";
        }

        // ---- weapons, Shrine, Forge ----

        public static string Weapon(string id)
        {
            string draw = How + "Pick it after START RUN. ";
            switch (id)
            {
                case WeaponId.Katana: return "8 to 40 damage per cut; faster swings hit harder. Can parry.\n" + draw + "Hold GRIP to draw it, then swing." + SkillsOf(id);
                case WeaponId.TwinWakizashi: return "4.8 to 24 damage per cut, one blade in each hand. Can parry.\n" + draw + "Hold GRIP with each hand to draw, then swing. Let go to put a blade away: both skills need your " + (Left ? "right" : "left") + " hand empty." + SkillsOf(id);
                case WeaponId.PolearmShield: return "30 damage per thrust, 6 to 20 per swing. The shield blocks.\n" + draw + "Thrust with one hand, raise the shield with the other." + SkillsOf(id);
                case WeaponId.Whip: return "25 damage per crack at range. Cannot parry.\n" + draw + "Flick to crack it." + SkillsOf(id);
                default: return null;
            }
        }

        private static string SkillsOf(string id)
        {
            var s = SkillTable.ForWeapon(id);
            return "\n" + With + SkillText.Name(s[0]) + ", " + SkillText.Name(s[1]) + ".";
        }

        internal const float HealthPerLevel = 10f, DamagePerLevel = 0.05f; // one Ironskin / Keen Edge stack each; pinned by InfoTextTests

        public static string Upgrade(string id, int level, int max)
        {
            string what, unit;
            switch (id)
            {
                case MetaUpgradeId.StartingHealth: what = "Start each run with more max HP."; break;
                case MetaUpgradeId.StartingDamage: what = "Start each run with more blade damage."; break;
                case MetaUpgradeId.StartingBoon: what = "Start each run with random Common boons."; break;
                case MetaUpgradeId.RerollTokens: what = "Start each run with extra rerolls for boon offers."; break;
                default: return null;
            }
            string At(int n)
            {
                if (id == MetaUpgradeId.StartingHealth) return Total(BoonEffectKind.MaxHealthAdd, HealthPerLevel, n);
                if (id == MetaUpgradeId.StartingDamage) return Total(BoonEffectKind.BladeDamageMultiplier, DamagePerLevel, n);
                unit = id == MetaUpgradeId.StartingBoon ? " boon" : " reroll";
                return "+" + n + unit + (n == 1 ? "" : "s");
            }
            return what + "\n" + Auto + "Counts from the start of every run once bought.\n<color=#FFD966>LEVEL " + level + "/" + max + "</color>"
                + (level > 0 ? "\nNow: " + At(level) : "") + (level < max ? "\nNext level: " + At(level + 1) : "");
        }

        /// <summary>P12-03: a relic's effect, with its state when shown at the Shrine.</summary>
        public static string Relic(Relic relic, string state = null) =>
            relic.Text + "\n" + Auto + "Counts from the start of a run while equipped; carry up to " + RelicTable.MaxEquipped + "."
            + (state != null ? "\n<color=#FFD966>" + state + "</color>" : "");

        public static string HeatInfo(HeatRank r, int rank)
        {
            string what;
            switch (r)
            {
                case HeatRank.SharpenedProgram: what = "Enemies deal +" + Pct(Heat.DamageFactor(1) - 1f) + " damage per rank."; break;
                case HeatRank.HardenedShells: what = "Enemies have +" + Pct(Heat.HealthFactor(1) - 1f) + " HP per rank."; break;
                case HeatRank.QuickTelegraph: what = "Enemy warnings are 10% shorter per rank, never under " + N(Heat.TelegraphFloor) + " s."; break;
                case HeatRank.SwarmProtocol: what = "One more enemy in each combat room per rank."; break;
                case HeatRank.RustedForge: what = "The Forge mends " + Pct(Heat.ForgeMendFraction(1)) + " of missing health instead of " + Pct(Heat.ForgeMendFraction(0)) + "."; break;
                case HeatRank.NoSecondChances: what = "Nothing can revive you."; break;
                case HeatRank.UnforgivingGuard: what = "A parry that is not perfect lets " + Pct(Heat.ChipFraction) + " of the damage through."; break;
                default: what = "Bosses that call helpers call one more."; break;
            }
            return what + "\nEach rank pays more Echoes.\n" + How + "Press to change the rank. It counts from your next run.\n<color=#FFD966>RANK " + rank + "/" + Heat.Max(r) + "</color>";
        }

        public const string Daily = "One run a day with the same rooms for everyone and 4 pressure ranks.\n" + How + "Press to start it now with your last weapon.";
        public const string Temper = "One boon you own becomes 50% stronger. Each boon can be tempered once.\n" + How + "Press, then pick the boon.";

        public static string Mend() => "Heals " + Pct(Heat.ForgeMendFraction(RunState.HeatRankOf(HeatRank.RustedForge)))
            + " of your missing health.\n" + How + "Press to heal now. This uses up the Forge.";
    }
}
