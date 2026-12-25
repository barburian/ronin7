using System.Collections.Generic;
using Ronin7.Combat;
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
    /// runtime-built idiom. Placed in front of the head when the pause begins and
    /// lazy-follows it like the other panels. Returns null without a camera or an
    /// <see cref="EventSystem"/>, since the panel would be unclickable — the caller retries later.
    /// </summary>
    public static class RunPausePanelFactory
    {
        private const float ButtonX = -290f, ListX = 285f;

        public static RunPausePanel Build(Camera targetCamera)
        {
            if (targetCamera == null) return null;
            if (EventSystem.current == null) return null;

            var rt = UiKit.WorldCanvas("Run Pause Canvas", new Vector2(1160f, 860f));
            var canvasGo = rt.gameObject;

            var camT = targetCamera.transform;
            new LazyFollow(RunPausePanel.Distance).Snap(rt, camT);

            UiKit.Frame(canvasGo.AddComponent<Image>(), UiKit.Cyan, 1f); // opaque: the small boon list must not fight the HUD text behind it

            AddLabel(rt, "PAUSED", 60, new Vector2(0f, 350f), new Vector2(560f, 90f));

            canvasGo.AddComponent<Ronin7.Player.HeldWeaponHider>();
            var panel = canvasGo.AddComponent<RunPausePanel>();
            panel.resumeButton = AddButton(rt, "RESUME", 245f);
            panel.settingsButton = AddButton(rt, "SETTINGS", 152f);
            // The column is full: these two share a row.
            panel.tipsButton = UiKit.Button(rt, "Btn_TIPS", "TIPS", new Vector2(150f, 80f), new Vector2(ButtonX - 165f, 59f), 34);
            panel.encyclopediaButton = UiKit.Button(rt, "Btn_ENCYCLOPEDIA", "ENCYCLOPEDIA", new Vector2(315f, 80f), new Vector2(ButtonX + 82.5f, 59f), 34);
            panel.recalibrateButton = AddButton(rt, "RECALIBRATE HEIGHT", -34f);
            panel.saveAndQuitButton = AddButton(rt, "SAVE & QUIT", -127f);
            // Destructive, so it sits apart (>= 15 cm below the rest) and needs a 1 s hold.
            panel.abandonButton = AddHoldButton(rt, "HOLD TO ABANDON RUN", -365f);
            BuildOwnedBoons(rt);
            // Must follow the assignments above: AddComponent already ran Awake.
            panel.WireButtons();
            return panel;
        }

        /// <summary>P13-15b: the boons held this run, two columns right of the buttons; point at one for its info pop-up.
        /// P12-03: the run's relics sit above them.</summary>
        internal static void BuildOwnedBoons(RectTransform parent)
        {
            var catalog = RunDirector.Instance != null ? RunDirector.Instance.Catalog : null;
            var owned = new List<BoonDefinition>();
            if (catalog != null)
                foreach (string id in RunState.Boons)
                {
                    var def = catalog.Find(id);
                    if (def != null) owned.Add(def);
                }
            float relicHeight = 0f;
            if (RunState.Relics.Count > 0)
            {
                AddRow(parent, "YOUR RELICS", UiKit.Cyan, new Vector2(ListX, 285f), new Vector2(540f, 44f), TextAlignmentOptions.Center);
                for (int i = 0; i < RunState.Relics.Count; i++)
                {
                    var relic = RelicTable.Find(RunState.Relics[i]);
                    var row = AddRow(parent, relic.Name, new Color(1f, 0.85f, 0.4f), new Vector2(ListX + (i % 2 == 0 ? -135f : 135f), 235f - i / 2 * 48f),
                        new Vector2(262f, 48f), TextAlignmentOptions.Left);
                    InfoPopup.Set(row, relic.Name, InfoText.Relic(relic));
                }
                relicHeight = 60f + (RunState.Relics.Count + 1) / 2 * 48f;
            }
            AddRow(parent, owned.Count > 0 ? "YOUR BOONS" : "NO BOONS YET", UiKit.Cyan, new Vector2(ListX, 285f - relicHeight), new Vector2(540f, 44f), TextAlignmentOptions.Center);
            int rows = Mathf.CeilToInt(owned.Count / 2f);
            float pitch = Mathf.Min(48f, (660f - relicHeight) / Mathf.Max(1, rows)); // shrinks past 26 boons (20 with three relics), so every boon fits
            for (int i = 0; i < owned.Count; i++)
            {
                var b = owned[i];
                int n = RunState.BoonCount(b.id);
                var row = AddRow(parent, n > 1 ? b.displayName + " x" + n : b.displayName, BoonOfferPanel.RarityColor(b.rarity),
                    new Vector2(ListX + (i % 2 == 0 ? -135f : 135f), 235f - relicHeight - i / 2 * pitch), new Vector2(262f, pitch), TextAlignmentOptions.Left);
                InfoPopup.Set(row, b.displayName, InfoText.Boon(b, n, RunState.TemperLevel(b.id)));
            }
        }

        private static GameObject AddRow(RectTransform parent, string text, Color color, Vector2 pos, Vector2 box, TextAlignmentOptions align)
        {
            var go = new GameObject("Boon");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = box;
            rt.anchoredPosition = pos;
            var t = UiKit.Text(go, text, UiKit.MinBody, color, align);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return go;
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

        /// <summary>A large button (480 x 80 mm) — pressed at arm's length with a controller ray.</summary>
        internal static Button AddButton(RectTransform parent, string label, float y) =>
            UiKit.Button(parent, "Btn_" + label.Replace(' ', '_'), label, new Vector2(480f, 80f), new Vector2(ButtonX, y), 34);
    }
}
