using System;
using Ronin7.Core;

namespace Ronin7.Flow
{
    /// <summary>N2: the tutorial's rooms in order. Each one's gate opens once its steps are done.</summary>
    public enum TutorialRoom { Move, Cut, Parry, Bullets, WeakSpots, Skills, Fight }

    /// <summary>One thing to do. WeakSwing is reported by the room but is no step: it never counts.</summary>
    public enum TutorialAct { Walk, Turn, Run, Crouch, Dash, Draw, Cut, Parry, Punish, ReturnBullet, DodgeRed, HitOtherSide, HitAfterAttack, PickBoon, UseSkill, Win, WeakSwing }

    /// <summary>N2: the pure step logic of one tutorial room. Only the act asked for right now counts, so no
    /// order of events can skip a lesson or block one: every act can be done again.</summary>
    public sealed class TutorialSteps
    {
        public const int RealCuts = 3;

        private readonly TutorialAct[] acts;
        private int index, count;

        public TutorialSteps(TutorialRoom room) => acts = ActsOf(room);

        /// <summary>The room's lesson is learned: open the gate.</summary>
        public bool Done => index >= acts.Length;
        /// <summary>The act asked for now; only valid while not <see cref="Done"/>.</summary>
        public TutorialAct Current => acts[index];
        /// <summary>One more of the current act finishes its step.</summary>
        public bool OneLeft => !Done && count + 1 >= Need(Current);

        /// <summary>True when this act finished the current step.</summary>
        public bool Report(TutorialAct act)
        {
            if (Done || act != Current) return false;
            if (++count < Need(act)) return false;
            count = 0;
            index++;
            return true;
        }

        private static int Need(TutorialAct act) => act == TutorialAct.Cut ? RealCuts : 1;

        internal static TutorialAct[] ActsOf(TutorialRoom room) => room switch
        {
            TutorialRoom.Move => new[] { TutorialAct.Walk, TutorialAct.Turn, TutorialAct.Run, TutorialAct.Crouch, TutorialAct.Dash },
            TutorialRoom.Cut => new[] { TutorialAct.Draw, TutorialAct.Cut },
            TutorialRoom.Parry => new[] { TutorialAct.Parry, TutorialAct.Punish },
            TutorialRoom.Bullets => new[] { TutorialAct.ReturnBullet, TutorialAct.DodgeRed },
            TutorialRoom.WeakSpots => new[] { TutorialAct.HitOtherSide, TutorialAct.HitAfterAttack },
            TutorialRoom.Skills => new[] { TutorialAct.PickBoon, TutorialAct.UseSkill },
            _ => new[] { TutorialAct.Win },
        };

        /// <summary>The sign for one act. The move and turn sticks stay put for a left-handed player (HandednessRig).</summary>
        public static string Text(TutorialAct act, bool leftHanded, bool teleport) => act switch
        {
            TutorialAct.Walk => teleport ? "MOVE\nPush the LEFT STICK, aim, let go" : "WALK\nPush the LEFT STICK",
            TutorialAct.Turn => "TURN\nPush the RIGHT STICK to the side",
            TutorialAct.Run => "RUN\nPress " + ControlMap.Name(ControlPair.Run, leftHanded) + ", again to walk",
            TutorialAct.Crouch => "CROUCH\nTap " + ControlMap.Name(ControlPair.CrouchWeakpoints, leftHanded) + ", again to stand up",
            TutorialAct.Dash => "DASH\nTap " + ControlMap.Name(ControlPair.DashOverdrive, leftHanded),
            TutorialAct.Draw => "DRAW YOUR KATANA\nReach to your hip, hold GRIP",
            TutorialAct.Cut => "CUT\nSwing fast. Slow swings do nothing",
            TutorialAct.Parry => "PARRY\nMeet the strike with your blade",
            TutorialAct.Punish => "NOW HIT IT\nParry, then cut while it staggers",
            TutorialAct.ReturnBullet => "SEND IT BACK\nHit the bullet with your blade",
            TutorialAct.DodgeRed => "RED = DODGE\nYou can not parry it. Move away",
            TutorialAct.HitOtherSide => "GOLD = HIT HERE\nCut one side, then the other",
            TutorialAct.HitAfterAttack => "GOLD = HIT NOW\nLet it attack, then cut",
            TutorialAct.PickBoon => "PICK A BOON\nLet go of the sword, point, squeeze GRIP",
            TutorialAct.UseSkill => "USE A SKILL\n" + SkillText.Trigger(SkillTable.ChargedSlash, leftHanded) + ", pick one, make its move",
            TutorialAct.Win => "LAST FIGHT\nUse everything",
            _ => "TOO SLOW\nSwing faster",
        };

        /// <summary>One thing on a controller and what to do with it.</summary>
        public readonly struct Press
        {
            /// <summary>A B X Y; L R: a stick pushed in; l r: a stick pushed to a side; g h: left and right grip; t u: left and right trigger.</summary>
            public readonly char Button;
            public readonly string Do;
            public Press(char button, string what) { Button = button; Do = what; }
            public bool OnLeft => "XYLlgt".IndexOf(Button) >= 0;
            public string Name => Button switch
            {
                'L' or 'l' => "LEFT STICK", 'R' or 'r' => "RIGHT STICK",
                'g' => "LEFT GRIP", 'h' => "RIGHT GRIP", 't' => "LEFT TRIGGER", 'u' => "RIGHT TRIGGER", _ => Button.ToString(),
            };
        }

        /// <summary>The buttons one act needs, for the controllers that float in front of the player. Empty when it needs none.</summary>
        public static Press[] Presses(TutorialAct act, bool leftHanded, bool teleport)
        {
            Press On(ControlPair pair, string what)
            {
                char button = ControlMap.Button(pair, leftHanded);
                return new Press(button, (button is 'L' or 'R' ? "push it in: " : "press: ") + what);
            }
            char grip = leftHanded ? 'g' : 'h';
            return act switch
            {
                TutorialAct.Walk => new[] { new Press('l', teleport ? "push, aim, let go" : "push to walk") },
                TutorialAct.Turn => new[] { new Press('r', "push left or right to turn") },
                TutorialAct.Run => new[] { On(ControlPair.Run, "run") },
                TutorialAct.Crouch => new[] { On(ControlPair.CrouchWeakpoints, "crouch, stand up") },
                TutorialAct.Dash => new[] { On(ControlPair.DashOverdrive, "dash") },
                TutorialAct.Draw => new[] { new Press(grip, "hold it at your hip") },
                TutorialAct.Cut => new[] { new Press(grip, "keep holding, swing fast") },
                TutorialAct.DodgeRed => new[] { new Press('l', "push to the side"), On(ControlPair.DashOverdrive, "dash") },
                TutorialAct.PickBoon => new[] { new Press(grip, "let go, point, squeeze") },
                TutorialAct.UseSkill => new[] { On(ControlPair.SkillPanel, "open your skills"), new Press(leftHanded ? 'r' : 'l', "choose"), new Press(leftHanded ? 'u' : 't', "use it") },
                TutorialAct.Win => new[] { On(ControlPair.SkillPanel, "skills"), On(ControlPair.DashOverdrive, "dash") },
                _ => Array.Empty<Press>(),
            };
        }
    }
}
