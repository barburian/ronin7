using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ronin7.Flow
{
    /// <summary>The shared skeleton of ACHIEVEMENTS, TIPS and the encyclopedia: a title, tabs, one page per tab, CLOSE; in the Shrine's look and size.</summary>
    public abstract class TabbedBoard : MonoBehaviour
    {
        protected static readonly Color Gold = new Color(1f, 0.85f, 0.4f), Grey = new Color(0.78f, 0.78f, 0.82f);
        protected const float Width = 1000f;

        internal readonly List<Button> tabs = new List<Button>();
        internal readonly List<GameObject> pages = new List<GameObject>();
        internal Button closeButton;
        internal System.Action onClosed;

        protected RectTransform Rt => (RectTransform)transform;

        /// <summary>Null without a camera or an EventSystem: the board would be unclickable.</summary>
        /// <param name="requireEventSystem">Tests pass false: an EventSystem cannot register itself in edit mode.</param>
        protected static T Open<T>(Camera cam, bool requireEventSystem, string title, float titleX) where T : TabbedBoard
        {
            if (cam == null || (requireEventSystem && EventSystem.current == null)) return null;
            var rt = UiKit.WorldCanvas(typeof(T).Name, new Vector2(Width, 800f));
            BoonOfferPanel.Place(rt, cam.transform);
            UiKit.Frame(rt.gameObject.AddComponent<Image>(), UiKit.Cyan, 1f);
            var board = rt.gameObject.AddComponent<T>();
            MetaShopPanelFactory.MakeText(rt, title, 48, TextAlignmentOptions.Center, new Vector2(titleX, 345f), new Vector2(600f, 80f), Color.white);
            board.closeButton = MetaShopPanelFactory.MakeButton(rt, "CLOSE", new Vector2(0f, -350f), new Vector2(320f, 70f));
            board.closeButton.onClick.AddListener(() => Destroy(board.gameObject));
            return board;
        }

        /// <summary>Adds the next of <paramref name="count"/> tabs and returns its empty page.</summary>
        protected RectTransform AddTab(string label, int count)
        {
            int t = tabs.Count;
            float w = (Width - 40f) / count;
            var tab = MetaShopPanelFactory.MakeButton(Rt, label, new Vector2((t + 0.5f) * w - w * count / 2f, 260f), new Vector2(w - 6f, 70f));
            tab.GetComponentInChildren<TMP_Text>().fontSize = UiKit.MinBody;
            tab.onClick.AddListener(() => SelectTab(t));
            tabs.Add(tab);
            var page = MetaShopPanelFactory.MakePage(Rt, label);
            pages.Add(page);
            return (RectTransform)page.transform;
        }

        internal virtual void SelectTab(int t)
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
