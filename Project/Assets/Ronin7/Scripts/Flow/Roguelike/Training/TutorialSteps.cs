using Ronin7.Core;

namespace Ronin7.Flow
{
    /// <summary>N2: the tutorial's rooms in order. Each one's gate opens once its steps are done.</summary>
    public enum TutorialRoom { Move, Cut, Parry, Bullets, WeakSpots, Skills, Doors, Fight }

    /// <summary>One thing to do. WeakSwing is reported by the room but is no step: it never counts.</summary>
    public enum TutorialAct { Walk, Turn, Dash, Draw, Cut, Parry, Punish, ReturnBullet, DodgeRed, HitOtherSide, HitAfterAttack, PickBoon, UseSkill, PickPath, Win, WeakSwing }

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
            TutorialRoom.Move => new[] { TutorialAct.Walk, TutorialAct.Turn, TutorialAct.Dash },
            TutorialRoom.Cut => new[] { TutorialAct.Draw, TutorialAct.Cut },
            TutorialRoom.Parry => new[] { TutorialAct.Parry, TutorialAct.Punish },
            TutorialRoom.Bullets => new[] { TutorialAct.ReturnBullet, TutorialAct.DodgeRed },
            TutorialRoom.WeakSpots => new[] { TutorialAct.HitOtherSide, TutorialAct.HitAfterAttack },
            TutorialRoom.Skills => new[] { TutorialAct.PickBoon, TutorialAct.UseSkill },
            TutorialRoom.Doors => new[] { TutorialAct.PickPath },
            _ => new[] { TutorialAct.Win },
        };

        /// <summary>The sign for one act. The move and turn sticks stay put for a left-handed player (HandednessRig).</summary>
        public static string Text(TutorialAct act, bool leftHanded, bool teleport) => act switch
        {
            TutorialAct.Walk => teleport ? "MOVE\nPush the LEFT STICK, aim, let go" : "WALK\nPush the LEFT STICK",
            TutorialAct.Turn => "TURN\nPush the RIGHT STICK to the side",
            TutorialAct.Dash => "DASH\nTap " + ControlMap.Name(ControlPair.DashOverdrive, leftHanded),
            TutorialAct.Draw => "DRAW YOUR KATANA\nReach to your hip, hold GRIP",
            TutorialAct.Cut => "CUT\nSwing fast. Slow swings do nothing",
            TutorialAct.Parry => "PARRY\nMeet the strike with your blade",
            TutorialAct.Punish => "NOW HIT IT\nParry, then cut while it staggers",
            TutorialAct.ReturnBullet => "SEND IT BACK\nHit the bullet with your blade",
            TutorialAct.DodgeRed => "RED = DODGE\nYou can not parry it. Move away",
            TutorialAct.HitOtherSide => "GOLD = HIT HERE\nCut one side, then the other",
            TutorialAct.HitAfterAttack => "GOLD = HIT NOW\nLet it attack, then cut",
            TutorialAct.PickBoon => "PICK A BOON\nPoint and pull the TRIGGER",
            TutorialAct.UseSkill => "USE A SKILL\n" + SkillText.Trigger(SkillTable.ChargedSlash, leftHanded) + ", pick one, make its move",
            TutorialAct.PickPath => "CHOOSE A PATH\nWalk through a door",
            TutorialAct.Win => "LAST FIGHT\nUse everything",
            _ => "TOO SLOW\nSwing faster",
        };
    }
}
