using Ronin7.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ronin7.Flow
{
    /// <summary>P13-15b: the one info pop-up every panel shares. <see cref="Set"/> gives an item its text; pointing at the item
    /// for <see cref="Delay"/> s opens the pop-up beside the PANEL (never over another choice). It has no raycaster and no raycast
    /// targets, so it cannot catch the laser or a click. Unscaled time: works while paused or slowed.</summary>
    public class InfoPopup : MonoBehaviour
    {
        public const float Delay = 0.3f;
        internal const float Width = 460f, Gap = 20f, Pad = 24f, Yaw = 20f;

        private static InfoPopup instance;
        internal InfoHover owner;
        internal TMP_Text title, body;

        internal static bool IsOpen => instance != null && instance.owner != null;
        internal static InfoPopup Instance => instance;

        /// <summary>Gives <paramref name="item"/> (a raycast target) its pop-up text; an open pop-up of that item updates.</summary>
        public static void Set(GameObject item, string title, string body)
        {
            if (!item.TryGetComponent(out InfoHover hover)) hover = item.AddComponent<InfoHover>();
            hover.title = title;
            hover.body = body;
            if (IsOpen && instance.owner == hover) Show(hover);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            SkillPanelView.Highlighted -= OnSkillHighlighted;
            SkillPanelView.Highlighted += OnSkillHighlighted;
        }

        private static void OnSkillHighlighted(Transform panel, string id)
        {
            if (panel.TryGetComponent(out InfoHover hover)) hover.End();
            if (id == null) return;
            Set(panel.gameObject, InfoText.SkillName(id), InfoText.Skill(id));
            panel.GetComponent<InfoHover>().Begin();
        }

        internal static void Show(InfoHover hover)
        {
            if (instance == null) instance = Build(); // it dies with the panel it hangs on
            instance.owner = hover;
            instance.title.text = hover.title;
            instance.body.text = hover.body;
            var rt = (RectTransform)instance.transform;
            float inner = Width - 2f * Pad;
            float titleH = instance.title.GetPreferredValues(hover.title, inner, 0f).y, bodyH = instance.body.GetPreferredValues(hover.body, inner, 0f).y;
            rt.sizeDelta = new Vector2(Width, titleH + bodyH + 2f * Pad + 10f);
            instance.title.rectTransform.sizeDelta = new Vector2(inner, titleH);
            instance.title.rectTransform.anchoredPosition = new Vector2(0f, -Pad);
            instance.body.rectTransform.sizeDelta = new Vector2(inner, bodyH);
            instance.body.rectTransform.anchoredPosition = new Vector2(0f, -Pad - titleH - 10f);

            var canvas = hover.GetComponentInParent<Canvas>();
            var panel = (RectTransform)(canvas != null ? canvas.rootCanvas.transform : hover.transform);
            Vector3 at = panel.InverseTransformPoint(hover.transform.position);
            bool wrist = canvas == null; // the skill panel: bare text at 0.004 scale, already tilted, read from a third of the distance
            float scale = wrist ? 0.1f : 1f, tilt = wrist ? 0f : Yaw, edge = wrist ? 24f : panel.rect.width * 0.5f; // 24: its text is narrower than its 70-wide rect
            float side = at.x < -1f ? -1f : 1f;
            if (wrist && Core.GameSettings.Active.LeftHanded) side = -1f; // toward the body, off the outer edge of view
            float half = Width * 0.5f * scale, yaw = tilt * Mathf.Deg2Rad;
            float room = Mathf.Max(0f, (panel.rect.height - rt.sizeDelta.y * scale) * 0.5f);
            rt.SetParent(panel, false);
            rt.localScale = Vector3.one * scale;
            rt.localRotation = Quaternion.Euler(0f, side * tilt, 0f);
            rt.localPosition = new Vector3(side * (edge + Gap * scale + half * Mathf.Cos(yaw)),
                Mathf.Clamp(at.y, -room, room), -half * Mathf.Sin(yaw)); // inner edge level with the panel, turned to the player
            instance.gameObject.SetActive(true);
        }

        internal static void Hide(InfoHover hover)
        {
            if (!IsOpen || instance.owner != hover) return;
            instance.owner = null;
            instance.gameObject.SetActive(false);
        }

        private static InfoPopup Build()
        {
            var go = new GameObject("Info Popup");
            go.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            UiKit.Frame(go.AddComponent<Image>(), UiKit.Cyan, 1f).raycastTarget = false;
            var popup = go.AddComponent<InfoPopup>();
            popup.title = Label(go.transform, 38f, Color.white, true);
            popup.body = Label(go.transform, UiKit.MinBody, new Color(0.9f, 0.92f, 0.95f), false);
            return popup;
        }

        private static TMP_Text Label(Transform parent, float size, Color color, bool bold)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            var t = UiKit.Text(go, "", size, color, TextAlignmentOptions.TopLeft, bold);
            t.raycastTarget = false;
            return t;
        }
    }

    /// <summary>Opens the shared <see cref="InfoPopup"/> while pointed at. Added by <see cref="InfoPopup.Set"/>.</summary>
    public class InfoHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal string title, body;
        private float since = -1f; // unscaled time the pointer arrived; -1 = away or already open

        public void OnPointerEnter(PointerEventData _) => Begin();
        public void OnPointerExit(PointerEventData _) => End();

        internal void Begin() => since = Time.unscaledTime;
        internal void End() { since = -1f; InfoPopup.Hide(this); }

        private void OnDisable() => End();
        private void Update() => Tick(Time.unscaledTime);

        internal void Tick(float now)
        {
            if (since < 0f || now - since < InfoPopup.Delay) return;
            since = -1f;
            InfoPopup.Show(this);
        }
    }
}
