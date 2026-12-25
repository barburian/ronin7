using Ronin7.Core;
using TMPro;
using UnityEngine;

namespace Ronin7.Flow
{
    /// <summary>B5: the achievements board, one tab per group.</summary>
    public class AchievementBoard : TabbedBoard
    {
        internal const float RowHeight = 88f;

        public static AchievementBoard Build(Camera cam, bool requireEventSystem = true)
        {
            var board = Open<AchievementBoard>(cam, requireEventSystem, "ACHIEVEMENTS", -150f);
            if (board == null) return null;
            MetaProgression.EnsureLoaded();
            MetaShopPanelFactory.MakeText(board.Rt, Achievements.UnlockedCount + " / " + Achievements.All.Count, 40, TextAlignmentOptions.Right, new Vector2(330f, 345f), new Vector2(260f, 80f), Gold);

            RectTransform page = null;
            string group = null;
            int row = 0;
            foreach (var a in Achievements.All)
            {
                if (a.Group != group)
                {
                    group = a.Group;
                    row = 0;
                    page = board.AddTab(group, 5);
                }
                float y = 178f - row++ * RowHeight;
                MetaShopPanelFactory.MakeText(page, a.Name, 32, TextAlignmentOptions.Left, new Vector2(-130f, y + 19f), new Vector2(680f, 42f), a.Unlocked ? Gold : Color.white);
                MetaShopPanelFactory.MakeText(page, a.Text, 28, TextAlignmentOptions.Left, new Vector2(-130f, y - 19f), new Vector2(680f, 40f), Grey);
                MetaShopPanelFactory.MakeText(page, State(a), 32, TextAlignmentOptions.Right, new Vector2(345f, y), new Vector2(230f, 60f), a.Unlocked ? Gold : Color.white);
            }
            board.SelectTab(0);
            return board;
        }

        /// <summary>"67 / 500", or a word: never told by colour alone.</summary>
        internal static string State(Achievement a) => a.Unlocked ? "UNLOCKED" : a.Target == 1 ? "LOCKED" : a.Progress + " / " + a.Target;
    }
}
