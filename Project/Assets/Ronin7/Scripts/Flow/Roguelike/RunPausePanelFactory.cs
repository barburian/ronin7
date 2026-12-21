using Ronin7.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Ronin7.Flow
{
    /// <summary>
    /// Builds the in-run pause panel from primitives, mirroring <see cref="RunSummaryPanelFactory"/>'s
    /// runtime-built idiom. Placed once in front of the head (level, at eye height) when the pause
    /// begins; it does not follow the head. Returns null without a camera or an
    /// <see cref="EventSystem"/>, since the panel would be unclickable — the caller retries later.
    /// </summary>
    public static class RunPausePanelFactory
    {
        private const float Distance = 1.2f; // metres; arm's-length reading distance

        public static RunPausePanel Build(Camera targetCamera)
        {
            if (targetCamera == null) return null;
            if (EventSystem.current == null) return null;

            var rt = UiKit.WorldCanvas("Run Pause Canvas", new Vector2(620f, 860f));
            var canvasGo = rt.gameObject;

            var camT = targetCamera.transform;
            Vector3 fwd = camT.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
            fwd.Normalize();
            rt.SetPositionAndRotation(camT.position + fwd * LazyFollow.ClearDistance(camT.position, fwd, Distance, camT.root), Quaternion.LookRotation(fwd, Vector3.up));

            UiKit.Frame(canvasGo.AddComponent<Image>(), UiKit.Cyan, 0.88f);

            AddLabel(rt, "PAUSED", 60, new Vector2(0f, 350f), new Vector2(560f, 90f));

            var panel = canvasGo.AddComponent<RunPausePanel>();
            panel.resumeButton = AddButton(rt, "RESUME", 230f);
            panel.settingsButton = AddButton(rt, "SETTINGS", 120f);
            panel.recalibrateButton = AddButton(rt, "RECALIBRATE HEIGHT", 10f);
            panel.saveAndQuitButton = AddButton(rt, "SAVE & QUIT", -100f);
            // Destructive, so it sits apart (>= 15 cm below the rest) and needs a 1 s hold.
            panel.abandonButton = AddHoldButton(rt, "HOLD TO ABANDON RUN", -320f);
            // Must follow the assignments above: AddComponent already ran Awake.
            panel.WireButtons();
            return panel;
        }

        private static void AddLabel(RectTransform parent, string text, int size, Vector2 pos, Vector2 box)
        {
            var go = new GameObject("Title");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = box;
            rt.anchoredPosition = pos;
            UiKit.Text(go, text, size, Color.white, TextAlignmentOptions.Center, bold: true, title: true);
        }

        private static HoldToConfirmButton AddHoldButton(RectTransform parent, string label, float y)
        {
            var button = AddButton(parent, label, y);
            var img = (Image)button.targetGraphic;
            img.color = new Color(0.35f, 0.1f, 0.1f, 1f);

            // Fill bar behind the label: grows left to right while held.
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(button.transform, false);
            fillGo.transform.SetSiblingIndex(0);
            var frt = fillGo.AddComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            var fill = fillGo.AddComponent<Image>();
            fill.color = new Color(0.85f, 0.2f, 0.2f, 1f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 0f;
            fill.raycastTarget = false;

            var hold = button.gameObject.AddComponent<HoldToConfirmButton>();
            hold.fill = fill;
            hold.holdSeconds = 1f;
            return hold;
        }

        /// <summary>A large button (480 x 90 mm) — pressed at arm's length with a controller ray.</summary>
        internal static Button AddButton(RectTransform parent, string label, float y) =>
            UiKit.Button(parent, "Btn_" + label.Replace(' ', '_'), label, new Vector2(480f, 90f), new Vector2(0f, y), 34);
    }
}
