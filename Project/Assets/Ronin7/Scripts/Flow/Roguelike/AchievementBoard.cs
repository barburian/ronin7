using System.Collections.Generic;
using Ronin7.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ronin7.Flow
{
    /// <summary>B5: the achievements board, one tab per group, in the Shrine's look and size.</summary>
    public class AchievementBoard : MonoBehaviour
    {
        private static readonly Color Gold = new Color(1f, 0.85f, 0.4f), Grey = new Color(0.78f, 0.78f, 0.82f);
        internal const float RowHeight = 88f;

        internal readonly List<Button> tabs = new List<Button>();
        internal readonly List<GameObject> pages = new List<GameObject>();
        internal Button closeButton;
        internal System.Action onClosed;

        /// <param name="requireEventSystem">Tests pass false: an EventSystem cannot register itself in edit mode.</param>
        public static AchievementBoard Build(Camera cam, bool requireEventSystem = true)
        {
            if (cam == null || (requireEventSystem && EventSystem.current == null)) return null;
            MetaProgression.EnsureLoaded();
            var rt = UiKit.WorldCanvas("Achievements Canvas", new Vector2(1000f, 800f));
            BoonOfferPanel.Place(rt, cam.transform);
            UiKit.Frame(rt.gameObject.AddComponent<Image>(), UiKit.Cyan, 1f);
            var board = rt.gameObject.AddComponent<AchievementBoard>();
            MetaShopPanelFactory.MakeText(rt, "ACHIEVEMENTS", 48, TextAlignmentOptions.Center, new Vector2(-150f, 345f), new Vector2(600f, 80f), Color.white);
            MetaShopPanelFactory.MakeText(rt, Achievements.UnlockedCount + " / " + Achievements.All.Count, 40, TextAlignmentOptions.Right, new Vector2(330f, 345f), new Vector2(260f, 80f), Gold);

            RectTransform page = null;
            string group = null;
            int row = 0;
            foreach (var a in Achievements.All)
            {
                if (a.Group != group)
                {
                    group = a.Group;
                    row = 0;
                    int t = board.tabs.Count;
                    var tab = MetaShopPanelFactory.MakeButton(rt, group, new Vector2(-384f + t * 192f, 260f), new Vector2(186f, 70f));
                    tab.GetComponentInChildren<TMP_Text>().fontSize = UiKit.MinBody;
                    tab.onClick.AddListener(() => board.SelectTab(t));
                    board.tabs.Add(tab);
                    var go = MetaShopPanelFactory.MakePage(rt, group);
                    board.pages.Add(go);
                    page = (RectTransform)go.transform;
                }
                float y = 178f - row++ * RowHeight;
                MetaShopPanelFactory.MakeText(page, a.Name, 32, TextAlignmentOptions.Left, new Vector2(-130f, y + 19f), new Vector2(680f, 42f), a.Unlocked ? Gold : Color.white);
                MetaShopPanelFactory.MakeText(page, a.Text, 28, TextAlignmentOptions.Left, new Vector2(-130f, y - 19f), new Vector2(680f, 40f), Grey);
                MetaShopPanelFactory.MakeText(page, State(a), 32, TextAlignmentOptions.Right, new Vector2(345f, y), new Vector2(230f, 60f), a.Unlocked ? Gold : Color.white);
            }
            board.closeButton = MetaShopPanelFactory.MakeButton(rt, "CLOSE", new Vector2(0f, -350f), new Vector2(320f, 70f));
            board.closeButton.onClick.AddListener(() => Destroy(board.gameObject));
            board.SelectTab(0);
            return board;
        }

        /// <summary>"67 / 500", or a word: never told by colour alone.</summary>
        internal static string State(Achievement a) => a.Unlocked ? "UNLOCKED" : a.Target == 1 ? "LOCKED" : a.Progress + " / " + a.Target;

        internal void SelectTab(int t)
        {
            for (int i = 0; i < pages.Count; i++)
            {
                pages[i].SetActive(i == t);
                tabs[i].image.color = i == t ? MetaShopPanel.TabActive : MetaShopPanel.TabIdle;
            }
        }

        private readonly LazyFollow follow = new LazyFollow(BoonOfferPanel.FollowDistance);

        private void Update()
        {
            if (Camera.main != null) follow.Tick(transform, Camera.main.transform, Time.unscaledDeltaTime);
        }

        private void OnDestroy() => onClosed?.Invoke();
    }
}
