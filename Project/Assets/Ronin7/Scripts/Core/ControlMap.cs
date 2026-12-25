using UnityEngine.InputSystem;

namespace Ronin7.Core
{
    /// <summary>What sits on one button: its tap and its hold move together, so they stay told apart.</summary>
    public enum ControlPair { DashOverdrive, PhaseStepMirror, CrouchWeakpoints, SkillPanel, Jump, Run }

    /// <summary>
    /// N1: which button each action pair sits on. <see cref="GameSettings.Buttons"/> holds one letter per pair, every button exactly
    /// once, so a swap can never leave an action without a button. Left-handed, the skill panel and Phase Step/Mirror trade
    /// places (the panel belongs to the off hand), on top of the player's own swaps.
    /// </summary>
    public static class ControlMap
    {
        /// <summary>A, B: right controller; X, Y: left; L, R: a push on the left or right stick.</summary>
        public const string Default = "ABXYLR";

        /// <summary>The map itself, or the default when it is missing or damaged.</summary>
        public static string Valid(string map)
        {
            if (map == null || map.Length != Default.Length) return Default;
            foreach (char c in Default) if (map.IndexOf(c) < 0) return Default;
            return map;
        }

        private static int Seat(ControlPair pair, bool leftHanded) => (int)(!leftHanded ? pair
            : pair == ControlPair.SkillPanel ? ControlPair.PhaseStepMirror
            : pair == ControlPair.PhaseStepMirror ? ControlPair.SkillPanel : pair);

        public static char Button(ControlPair pair, bool leftHanded) => Valid(GameSettings.Active.Buttons)[Seat(pair, leftHanded)];

        /// <summary>The map with the buttons of two pairs exchanged.</summary>
        public static string Swap(string map, ControlPair a, ControlPair b, bool leftHanded)
        {
            var c = Valid(map).ToCharArray();
            int i = Seat(a, leftHanded), j = Seat(b, leftHanded);
            (c[i], c[j]) = (c[j], c[i]);
            return new string(c);
        }

        /// <summary>As the player reads it: "Hold X", "Tap LEFT STICK IN".</summary>
        public static string Name(ControlPair pair, bool leftHanded)
        {
            char c = Button(pair, leftHanded);
            return c == 'L' ? "LEFT STICK IN" : c == 'R' ? "RIGHT STICK IN" : c.ToString();
        }

        public static string Path(ControlPair pair, bool leftHanded) => Button(pair, leftHanded) switch
        {
            'A' => "<XRController>{RightHand}/primaryButton",
            'B' => "<XRController>{RightHand}/secondaryButton",
            'X' => "<XRController>{LeftHand}/primaryButton",
            'Y' => "<XRController>{LeftHand}/secondaryButton",
            'L' => "<XRController>{LeftHand}/primary2DAxisClick",
            _ => "<XRController>{RightHand}/primary2DAxisClick",
        };

        /// <summary>Puts an action on its pair's button, cheap to call every frame. Only the button moves: the asset's Tap or Hold stays.</summary>
        public static void Bind(InputAction action, ControlPair pair, ref string bound)
        {
            if (action == null) return;
            bool lh = GameSettings.Active.LeftHanded;
            string path = Path(pair, lh);
            if (ReferenceEquals(path, bound)) return; // the literals above
            bound = path;
            bool own = Button(pair, lh) == Default[(int)pair]; // the asset's own button
            for (int i = 0; i < action.bindings.Count; i++)
                if (own) action.RemoveBindingOverride(i); else action.ApplyBindingOverride(i, path);
        }
    }
}
