using Ronin7.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Ronin7.Flow
{
    /// <summary>Builds the worldspace Shrine of Echoes panel from primitives (same idiom as
    /// <see cref="BoonOfferPanelFactory"/>). Returns null without a camera or EventSystem.</summary>
    public static class MetaShopPanelFactory
    {
        private static readonly (string id, string name)[] Upgrades =
        {
            (MetaUpgradeId.StartingHealth, "STARTING HEALTH"),
            (MetaUpgradeId.StartingDamage, "STARTING DAMAGE"),
            (MetaUpgradeId.StartingBoon, "STARTING BOON"),
            (MetaUpgradeId.RerollTokens, "REROLL TOKENS"),
        };

        // P4-08 LOADOUT rack. P4-10 prices come from MetaProgression.UpgradeCost.
        private static readonly (string id, string name)[] Loadouts =
        {
            (WeaponId.Katana, "KATANA"),
            (WeaponId.TwinWakizashi, "DOUBLE KATANA"), // A15.1; id stays twin_wakizashi
            (WeaponId.PolearmShield, "POLEARM + SHIELD"), // P9-02c
            (WeaponId.Whip, "WHIP"), // P9-02d: no price; the A15.12 challenge unlocks it
        };

        // P4-09 heat selector, in HeatRank order.
        private static readonly string[] HeatNames =
        {
            "SHARPENED PROGRAM", "HARDENED SHELLS", "QUICK TELEGRAPH", "SWARM PROTOCOL",
            "RUSTED FORGE", "NO SECOND CHANCES", "UNFORGIVING GUARD", "ESCORTED BOSSES",
        };

        private static readonly string[] TabNames = { "UPGRADES", "ARMORY", "HEAT", "RELICS" };
        private const int RelicsPerPage = 10;

        /// <param name="requireEventSystem">Tests pass false: an EventSystem cannot register itself in edit mode.</param>
        public static MetaShopPanel Build(Camera targetCamera, bool requireEventSystem = true)
        {
            if (targetCamera == null || (requireEventSystem && EventSystem.current == null)) return null;

            // P4-10: back to the P2-01 1000x800 footprint (arm reach); the sections now live on tabbed pages.
            var rt = UiKit.WorldCanvas("Meta Shop Canvas", new Vector2(1000f, 800f));
            var canvasGo = rt.gameObject;
            BoonOfferPanel.Place(rt, targetCamera.transform);
            UiKit.Frame(canvasGo.AddComponent<Image>(), UiKit.Cyan, 1f); // opaque: the menu scene glows right behind it
            var accent = new Color(0.5f, 0.9f, 1f);

            var panel = canvasGo.AddComponent<MetaShopPanel>();
            MakeText(rt, "SHRINE OF ECHOES", 48, TextAlignmentOptions.Center, new Vector2(-150f, 345f), new Vector2(600f, 80f), Color.white);
            panel.echoesLabel = MakeText(rt, "", 34, TextAlignmentOptions.Right, new Vector2(330f, 345f), new Vector2(320f, 80f), new Color(1f, 0.85f, 0.4f));

            panel.tabs = new Button[TabNames.Length];
            panel.pages = new GameObject[TabNames.Length];
            for (int i = 0; i < TabNames.Length; i++)
            {
                panel.tabs[i] = MakeButton(rt, TabNames[i], new Vector2(-360f + i * 240f, 260f), new Vector2(225f, 70f)); // four tabs
                panel.tabs[i].GetComponentInChildren<TMP_Text>().fontSize = UiKit.MinBody; // P5-07b: was 22/28 — clamped to the 28 px body minimum
                panel.pages[i] = MakePage(rt, TabNames[i]);
            }
            var upgrades = (RectTransform)panel.pages[0].transform;
            var armory = (RectTransform)panel.pages[1].transform;
            var heatPage = (RectTransform)panel.pages[2].transform;
            BuildRelics(panel, (RectTransform)panel.pages[3].transform, accent);

            // UPGRADES (P2-01 rows)
            panel.rows = new MetaShopPanel.Row[Upgrades.Length];
            for (int i = 0; i < Upgrades.Length; i++)
            {
                float y = 160f - i * 100f;
                var r = new MetaShopPanel.Row { id = Upgrades[i].id };
                r.nameText = MakeText(upgrades, Upgrades[i].name, 30, TextAlignmentOptions.Left, new Vector2(-300f, y), new Vector2(380f, 80f), Color.white);
                r.pipsText = MakeText(upgrades, "", 34, TextAlignmentOptions.Center, new Vector2(10f, y), new Vector2(240f, 80f), accent);
                r.costText = MakeText(upgrades, "", 30, TextAlignmentOptions.Center, new Vector2(220f, y), new Vector2(180f, 80f), new Color(1f, 0.85f, 0.4f));
                r.buy = MakeButton(upgrades, "BUY", new Vector2(390f, y), new Vector2(160f, 80f));
                panel.rows[i] = r;
            }

            // ARMORY: P4-08 LOADOUT rack (locked = buy on click)
            MakeText(armory, "LOADOUT", 34, TextAlignmentOptions.Center, new Vector2(0f, 175f), new Vector2(400f, 50f), accent);
            panel.loadouts = new MetaShopPanel.Loadout[Loadouts.Length];
            for (int i = 0; i < Loadouts.Length; i++)
            {
                var b = MakeButton(armory, Loadouts[i].name, new Vector2(-345f + i * 230f, 85f), new Vector2(224f, 120f));
                var label = b.GetComponentInChildren<TMP_Text>();
                label.fontSize = UiKit.MinBody; // P5-07b: was 24
                panel.loadouts[i] = new MetaShopPanel.Loadout { id = Loadouts[i].id, name = Loadouts[i].name, cost = MetaProgression.UpgradeCost(Loadouts[i].id, 1), label = label, button = b };
            }

            // HEAT (P4-09; unlocks after the first win)
            if (MetaProgression.HeatUnlocked)
            {
                panel.heatTitle = MakeText(heatPage, "", 30, TextAlignmentOptions.Center, new Vector2(0f, 175f), new Vector2(900f, 50f), new Color(1f, 0.5f, 0.35f));
                panel.heat = new MetaShopPanel.HeatSlot[Heat.Count];
                for (int i = 0; i < Heat.Count; i++)
                {
                    var b = MakeButton(heatPage, HeatNames[i], new Vector2(-345f + (i % 4) * 230f, 90f - (i / 4) * 118f), new Vector2(210f, 108f));
                    var label = b.GetComponentInChildren<TMP_Text>();
                    label.fontSize = UiKit.MinBody; // P5-07b: was 20
                    panel.heat[i] = new MetaShopPanel.HeatSlot { rank = (HeatRank)i, name = HeatNames[i], label = label, button = b };
                }
                panel.dailyButton = MakeButton(heatPage, "DAILY FRACTURE", new Vector2(0f, -150f), new Vector2(360f, 80f));
            }
            else
                MakeText(heatPage, "FRACTURE PRESSURE UNLOCKS\nAFTER YOUR FIRST WIN", 34, TextAlignmentOptions.Center, new Vector2(0f, 40f), new Vector2(900f, 120f), new Color(1f, 0.5f, 0.35f));

            panel.closeButton = MakeButton(rt, "CLOSE", new Vector2(0f, -345f), new Vector2(320f, 70f));
            panel.Wire();
            return panel;
        }

        /// <summary>P12-03 RELICS: two columns of five per page, so name and state stay on one readable line.</summary>
        private static void BuildRelics(MetaShopPanel panel, RectTransform page, Color accent)
        {
            panel.relicTitle = MakeText(page, "", 28, TextAlignmentOptions.Left, new Vector2(-120f, 185f), new Vector2(700f, 76f), accent);
            panel.relicPageButton = MakeButton(page, "PAGE", new Vector2(365f, 185f), new Vector2(210f, 56f));
            panel.relicPages = new GameObject[Mathf.CeilToInt(RelicTable.All.Count / (float)RelicsPerPage)];
            panel.relics = new MetaShopPanel.RelicSlot[RelicTable.All.Count];
            for (int i = 0; i < panel.relics.Length; i++)
            {
                int p = i / RelicsPerPage, cell = i % RelicsPerPage;
                if (cell == 0) panel.relicPages[p] = MakePage(page, "Relics " + (p + 1));
                var relic = RelicTable.All[i];
                var b = MakeButton((RectTransform)panel.relicPages[p].transform, relic.Name,
                    new Vector2(cell % 2 == 0 ? -238f : 238f, 105f - cell / 2 * 88f), new Vector2(466f, 80f));
                var label = b.GetComponentInChildren<TMP_Text>();
                label.fontSize = UiKit.MinBody;
                panel.relics[i] = new MetaShopPanel.RelicSlot { relic = relic, label = label, button = b };
            }
        }

        internal static GameObject MakePage(RectTransform parent, string name)
        {
            var go = new GameObject(name + " Page");
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>().sizeDelta = parent.sizeDelta;
            return go;
        }

        internal static TMP_Text MakeText(RectTransform parent, string s, int size, TextAlignmentOptions anchor, Vector2 pos, Vector2 dim, Color color)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = dim;
            rt.anchoredPosition = pos;
            return UiKit.Text(go, s, size, color, anchor, bold: true, title: size >= UiKit.MinTitle);
        }

        internal static Button MakeButton(RectTransform parent, string label, Vector2 pos, Vector2 dim)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = dim;
            rt.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            UiKit.Frame(img, UiKit.Cyan, 0.95f);
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.25f); // unaffordable / maxed reads as dimmed
            b.colors = colors;
            var lt = MakeText(rt, label, 30, TextAlignmentOptions.Center, Vector2.zero, dim, Color.white);
            lt.rectTransform.anchorMin = Vector2.zero;
            lt.rectTransform.anchorMax = Vector2.one;
            lt.rectTransform.offsetMin = lt.rectTransform.offsetMax = Vector2.zero;
            return b;
        }
    }
}
