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

        /// <summary>What to do, as numbered steps, ending with the button to press or "No button" (user, 2026-11-11: the old one-liners were not clear); null for an unknown id.</summary>
        public static string Gesture(string skillId, bool leftHanded = false)
        {
            switch (skillId)
            {
                case SkillTable.ChargedSlash: return "1. Hold the blade above your head\n2. Cut down hard\nNo button";
                case SkillTable.BladeThrow: return "1. Swing the blade\n2. Let go of GRIP mid-swing\n3. Squeeze GRIP to call it back";
                case SkillTable.KiaiPalm: return PutAway(leftHanded) + "2. Shove that open hand forward\nNo button";
                case SkillTable.SpiritBlade: return PutAway(leftHanded) + "2. Tap its handle on your hip, hand open\nNo button";
                case SkillTable.ChainHook: return "1. Hold your other hand out\n2. The chain pins the nearest enemy\n3. Yank the hand back\nNo button";
                case SkillTable.ShieldBashWave: return "1. Hold the shield\n2. Punch it forward hard\nNo button";
                case SkillTable.ElementImbue: return "1. Empty your other hand\n2. Sweep it along the blade, hilt to tip\nNo button";
                case SkillTable.RapidLash: return "1. Snap the whip in the air\n2. Snap it again within a second\nNo button";
                default: return null;
            }
        }

        // Both Double Katana skills need the off hand empty; a released blade goes back to the hip by itself (KatanaHolster).
        private static string PutAway(bool leftHanded) => "1. Let go of GRIP: your " + (leftHanded ? "right" : "left") + " blade goes back to your hip\n";

        /// <summary>P13-15: the button or moment that fires an ability or skill, as the player reads it. The one place
        /// that names it (cards, skill panel, P13-15b pop-up). Null for an unknown id.</summary>
        public static string Trigger(string abilityId, bool leftHanded)
        {
            switch (abilityId)
            {
                case AbilityId.Mirror: return "Hold " + ControlMap.Name(ControlPair.PhaseStepMirror, leftHanded);
                case AbilityId.Overdrive: return "Hold " + ControlMap.Name(ControlPair.DashOverdrive, leftHanded);
                case AbilityId.WeakpointSight: return "Hold " + ControlMap.Name(ControlPair.CrouchWeakpoints, leftHanded);
                case AbilityId.PhaseStep: return "Tap " + ControlMap.Name(ControlPair.PhaseStepMirror, leftHanded);
                case AbilityId.Unbroken: return "Automatic";
                case AbilityId.Zanshin:
                case AbilityId.Riposte: return "Perfect parry";
                case AbilityId.QuickDraw: return "Fast draw";
                default: return Gesture(abilityId) == null ? null : "Press " + ControlMap.Name(ControlPair.SkillPanel, leftHanded); // skills are picked on the panel
            }
        }

        /// <summary>P13-15: fills the <c>{trigger}</c> token of a card text for the current hand.</summary>
        public static string Resolve(string text, string abilityId, bool leftHanded) =>
            text?.Replace("{trigger}", Trigger(abilityId, leftHanded));

        /// <summary>The panel's buttons, on the hand that wears it (the off hand).</summary>
        public static string Controls(bool leftHanded) =>
            (leftHanded ? "RIGHT STICK: choose\nRIGHT TRIGGER: use it\n" : "LEFT STICK: choose\nLEFT TRIGGER: use it\n")
            + ControlMap.Name(ControlPair.SkillPanel, leftHanded) + ": close";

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

        /// <summary>Granted passive and hold-button abilities shown read-only under the actives.</summary>
        public static readonly (string Id, string Label)[] Passives =
        {
            (AbilityId.Riposte, "Riposte"), (AbilityId.QuickDraw, "Quick Draw"), (AbilityId.Zanshin, "Zanshin"),
            (AbilityId.WeakpointSight, "Weakpoint Sight"), (AbilityId.Mirror, "Mirror Summon"),
            (AbilityId.Overdrive, "Overdrive"), (AbilityId.Unbroken, "Unbroken"),
        };
    }
}
