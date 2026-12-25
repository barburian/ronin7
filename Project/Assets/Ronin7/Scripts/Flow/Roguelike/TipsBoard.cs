using Ronin7.Core;
using Ronin7.Player;
using TMPro;
using UnityEngine;

namespace Ronin7.Flow
{
    /// <summary>N7: TIPS on the pause menu. The tutorial's own lines (<see cref="TutorialSteps.Text"/>), and what every button does,
    /// for the hand, swapped buttons and walk or teleport of this player.</summary>
    public class TipsBoard : TabbedBoard
    {
        /// <summary>Every act but LAST FIGHT and the "too slow" remark: those teach nothing here.</summary>
        internal static readonly (string Tab, TutorialAct[] Acts)[] Groups =
        {
            ("MOVE", new[] { TutorialAct.Walk, TutorialAct.Turn, TutorialAct.Run, TutorialAct.Crouch, TutorialAct.Dash }),
            ("FIGHT", new[] { TutorialAct.Draw, TutorialAct.Cut, TutorialAct.Parry, TutorialAct.Punish, TutorialAct.ReturnBullet }),
            ("COLOURS", new[] { TutorialAct.DodgeRed, TutorialAct.HitOtherSide, TutorialAct.HitAfterAttack }),
            ("SKILLS", new[] { TutorialAct.PickBoon, TutorialAct.UseSkill }),
        };

        public static TipsBoard Build(Camera cam, bool requireEventSystem = true)
        {
            var board = Open<TipsBoard>(cam, requireEventSystem, "TIPS", 0f);
            if (board == null) return null;
            board.gameObject.AddComponent<HeldWeaponHider>();
            bool lh = GameSettings.Active.LeftHanded, teleport = GameSettings.Active.Locomotion == LocomotionMode.Teleport;
            foreach (var (tab, acts) in Groups)
            {
                var page = board.AddTab(tab, Groups.Length + 1);
                for (int i = 0; i < acts.Length; i++)
                {
                    var line = TutorialSteps.Text(acts[i], lh, teleport).Split('\n');
                    float y = 170f - i * 96f;
                    MetaShopPanelFactory.MakeText(page, line[0], 36, TextAlignmentOptions.Left, new Vector2(0f, y + 21f), new Vector2(900f, 46f), Gold);
                    MetaShopPanelFactory.MakeText(page, line[1], 30, TextAlignmentOptions.Left, new Vector2(0f, y - 21f), new Vector2(900f, 42f), Color.white);
                }
            }
            var buttons = board.AddTab("BUTTONS", Groups.Length + 1);
            var rows = Buttons(lh, teleport);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = 188f - i * 43f;
                MetaShopPanelFactory.MakeText(buttons, rows[i].Button, 28, TextAlignmentOptions.Left, new Vector2(-315f, y), new Vector2(270f, 42f), Gold);
                MetaShopPanelFactory.MakeText(buttons, rows[i].Does, 28, TextAlignmentOptions.Left, new Vector2(145f, y), new Vector2(630f, 42f), Color.white);
            }
            board.SelectTab(0);
            return board;
        }

        /// <summary>Every button, stick and trigger on the two controllers, and what it does: "nothing" is an answer too.</summary>
        internal static (string Button, string Does)[] Buttons(bool leftHanded, bool teleport)
        {
            var rows = new (string, string)[12];
            for (int i = 0; i < ControlMap.Default.Length; i++)
                foreach (ControlPair pair in System.Enum.GetValues(typeof(ControlPair)))
                    if (ControlMap.Button(pair, leftHanded) == ControlMap.Default[i])
                        rows[i] = (ControlMap.Name(pair, leftHanded), Does(pair, leftHanded));
            string off = leftHanded ? "RIGHT" : "LEFT";
            rows[6] = ("LEFT STICK", teleport ? "Aim, let go to move" : "Walk");
            rows[7] = ("RIGHT STICK", "Turn");
            rows[8] = ("GRIP", "Hold a weapon. Choose on a panel");
            rows[9] = (off + " TRIGGER", "Use the skill picked on the skill panel");
            rows[10] = ((leftHanded ? "LEFT" : "RIGHT") + " TRIGGER", "Nothing");
            rows[11] = ("MENU", "Pause");
            return rows;
        }

        private static string Does(ControlPair pair, bool lh) => pair switch
        {
            ControlPair.DashOverdrive => "Tap: dash. Hold: Overdrive (boon)",
            ControlPair.PhaseStepMirror => "Tap: Phase Step (boon). Hold: Mirror (boon)",
            ControlPair.CrouchWeakpoints => "Tap: crouch. Hold: Weakpoint Sight (boon)",
            ControlPair.SkillPanel => "Open and close your skills",
            ControlPair.Run => "Run, again to walk",
            // N2-10: the asset binds jump to a stick click Quest controllers do not report; on any other button it works.
            _ => ControlMap.Button(pair, lh) == 'L' ? "Nothing" : "Jump",
        };
    }
}
