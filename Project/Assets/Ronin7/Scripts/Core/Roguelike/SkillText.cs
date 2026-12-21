namespace Ronin7.Core
{
    /// <summary>P10-02b2: display strings for the skill panel and gesture pop-up (A16.5). Pure.
    /// Names mirror the SkillCard boons in BoonCatalogBuilder.</summary>
    public static class SkillText
    {
        public static string Name(string skillId)
        {
            switch (skillId)
            {
                case SkillTable.ChargedSlash: return "Charged Slash";
                case SkillTable.BladeThrow: return "Blade Throw";
                case SkillTable.KiaiPalm: return "Kiai Palm";
                case SkillTable.SpiritBlade: return "Spirit Blade";
                case SkillTable.ChainHook: return "Chain Hook";
                case SkillTable.ShieldBashWave: return "Shield Bash Wave";
                case SkillTable.ElementImbue: return "Element Imbue";
                case SkillTable.RapidLash: return "Rapid Lash";
                default: return skillId;
            }
        }

        /// <summary>One-line gesture description; null for an unknown id.</summary>
        public static string Gesture(string skillId)
        {
            switch (skillId)
            {
                case SkillTable.ChargedSlash: return "Raise the blade overhead, then swing down fast";
                case SkillTable.BladeThrow: return "Let go mid-swing, squeeze to recall";
                case SkillTable.KiaiPalm: return "Shove your empty palm forward";
                case SkillTable.SpiritBlade: return "Tap the hilt of your holstered katana";
                case SkillTable.ChainHook: return "Hold your other hand out, then yank back";
                case SkillTable.ShieldBashWave: return "Punch the shield forward";
                case SkillTable.ElementImbue: return "Sweep your palm along the handle";
                case SkillTable.RapidLash: return "Snap the whip twice, fast";
                default: return null;
            }
        }

        private static readonly string[] cooldownLabels = BuildLabels();
        private static string[] BuildLabels()
        {
            var a = new string[100];
            for (int i = 0; i < a.Length; i++) a[i] = i + "s";
            return a;
        }

        /// <summary>Whole seconds left, rounded up ("3s"); no allocation. Null when ready.</summary>
        public static string CooldownLabel(float seconds)
        {
            if (seconds <= 0f) return null;
            int s = (int)System.Math.Ceiling(seconds);
            return cooldownLabels[s < 1 ? 1 : s > 99 ? 99 : s];
        }

        /// <summary>Granted passive abilities shown read-only under the actives.</summary>
        public static readonly (string Id, string Label)[] Passives =
        {
            (AbilityId.Riposte, "Riposte"), (AbilityId.QuickDraw, "Quick Draw"), (AbilityId.Zanshin, "Zanshin"),
            (AbilityId.WeakpointSight, "Weakpoint Sight"), (AbilityId.Mirror, "Mirror Summon"),
        };
    }
}
