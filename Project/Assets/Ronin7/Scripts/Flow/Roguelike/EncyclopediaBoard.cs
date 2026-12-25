using System;
using System.Collections.Generic;
using Ronin7.Core;
using Ronin7.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ronin7.Flow
{
    /// <summary>N8: ENCYCLOPEDIA on the main menu and the pause menu. Six big tiles a sheet; point at one to read about it. What the
    /// player has not met is a dark shape and "???".</summary>
    public class EncyclopediaBoard : TabbedBoard
    {
        internal const int Columns = 3, PerSheet = 6, Bars = 10;
        internal const string Unknown = "???";
        private static readonly Color Shape = new Color(0.02f, 0.03f, 0.05f), Backing = new Color(0.2f, 0.27f, 0.36f),
            DarkRoom = new Color(0.16f, 0.18f, 0.22f); // a sector fills its picture: a black one would show no shape at all

        internal readonly List<List<GameObject>> sheets = new List<List<GameObject>>(); // per tab
        private readonly List<int> at = new List<int>();
        internal Button previous, next;
        private TMP_Text sheetText;
        private int tab;

        public static EncyclopediaBoard Build(Camera cam, bool requireEventSystem = true)
        {
            var data = Resources.Load<EncyclopediaData>(EncyclopediaData.ResourcePath);
            var board = Open<EncyclopediaBoard>(cam, requireEventSystem, "ENCYCLOPEDIA", 0f);
            if (board == null) return null;
            board.gameObject.AddComponent<HeldWeaponHider>();
            MetaProgression.EnsureLoaded();
            board.previous = MetaShopPanelFactory.MakeButton(board.Rt, "<", new Vector2(-230f, -350f), new Vector2(110f, 70f));
            board.next = MetaShopPanelFactory.MakeButton(board.Rt, ">", new Vector2(230f, -350f), new Vector2(110f, 70f));
            board.previous.onClick.AddListener(() => board.Turn(-1));
            board.next.onClick.AddListener(() => board.Turn(1));
            board.sheetText = MetaShopPanelFactory.MakeText(board.Rt, "", 30, TextAlignmentOptions.Center, new Vector2(390f, -350f), new Vector2(180f, 60f), Grey);

            board.AddEntries("ENEMIES", data.enemies, MetEnemy, EnemyBody, "Face it in a fight to learn more.");
            board.AddEntries("BOSSES", data.bosses, MetBoss, EnemyBody, "Face it in a fight to learn more.");
            board.AddEntries("SECTORS", data.sectors, MetSector, e => EncyclopediaText.Of(e.id).Body, "Enter it on a run to learn more.", DarkRoom);
            board.AddEntries("YOUR WEAPONS", data.weapons, e => Achievements.IsMarked(Achievements.MetWeaponMark(e.id)), e => InfoText.Weapon(e.id), "Take it on a run to learn more.");
            board.AddEntries("ENEMY WEAPONS", data.enemyWeapons, e => Achievements.IsMarked(Achievements.MetKitMark(e.id)), e => EncyclopediaText.Of(e.id).Body, "Be attacked with it to learn more.");
            board.SelectTab(0);
            return board;
        }

        internal static bool MetEnemy(EncyclopediaData.Entry e) => Achievements.IsMarked(Achievements.MetEnemyMark(e.id));
        internal static bool MetSector(EncyclopediaData.Entry e) => Achievements.IsMarked(Achievements.SectorMark(EncyclopediaText.Sector(e.id)));

        /// <summary>Or beaten before the encyclopedia existed.</summary>
        internal static bool MetBoss(EncyclopediaData.Entry e) => MetEnemy(e) || Achievements.IsMarked(Achievements.BossMark(EncyclopediaText.BossSector(e.id)));

        private void AddEntries(string label, EncyclopediaData.Entry[] entries, Func<EncyclopediaData.Entry, bool> met, Func<EncyclopediaData.Entry, string> body, string how, Color? shape = null)
        {
            var page = AddTab(label, 5);
            var mine = new List<GameObject>();
            for (int i = 0; i < entries.Length; i++)
            {
                if (i % PerSheet == 0)
                {
                    mine.Add(MetaShopPanelFactory.MakePage(page, "Sheet " + (mine.Count + 1)));
                    mine[mine.Count - 1].SetActive(i == 0);
                }
                int slot = i % PerSheet;
                var pos = new Vector2((slot % Columns - 1) * 318f, 88f - slot / Columns * 258f);
                AddTile((RectTransform)mine[mine.Count - 1].transform, pos, entries[i], met(entries[i]), body, how, shape ?? Shape);
            }
            sheets.Add(mine);
            at.Add(0);
        }

        private static void AddTile(RectTransform sheet, Vector2 pos, EncyclopediaData.Entry e, bool met, Func<EncyclopediaData.Entry, string> body, string how, Color shape)
        {
            string name = met ? EncyclopediaText.Of(e.id).Name : Unknown;
            var tile = Box(sheet, "Tile " + e.id, pos, new Vector2(308f, 250f));
            UiKit.Frame(tile, UiKit.Cyan, 0.95f);
            var back = Box(tile.rectTransform, "Back", new Vector2(0f, 30f), new Vector2(276f, 168f));
            back.color = Backing;
            back.raycastTarget = false;
            var picture = Box(tile.rectTransform, "Picture", new Vector2(0f, 30f), new Vector2(276f, 168f));
            picture.sprite = e.picture;
            picture.preserveAspect = true;
            picture.color = met ? Color.white : shape;
            picture.raycastTarget = false;
            MetaShopPanelFactory.MakeText(tile.rectTransform, name, 28, TextAlignmentOptions.Center, new Vector2(0f, -88f), new Vector2(290f, 62f), met ? Gold : Grey);
            InfoPopup.Set(tile.gameObject, name, met ? body(e) : how);
        }

        private static Image Box(RectTransform parent, string name, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = pos;
            return image;
        }

        internal static string EnemyBody(EncyclopediaData.Entry e) =>
            EncyclopediaText.Of(e.id).Body + "\n" + Bar("HEALTH", e.health) + Bar("SPEED", e.speed) + Bar("DAMAGE", e.damage)
            + "\n\n<color=#FFD966>WEAKNESS</color>\n" + (string.IsNullOrEmpty(e.weakness) ? "None. Any hit counts." : e.weakness);

        internal static string Bar(string label, float value)
        {
            int full = value <= 0f ? 0 : Mathf.Clamp(Mathf.RoundToInt(value * Bars), 1, Bars);
            return "\n" + label + "<pos=42%><b><color=#FFD966>" + new string('|', full * 2) + "</color><color=#46505F>" + new string('|', (Bars - full) * 2) + "</color></b>";
        }

        internal override void SelectTab(int t)
        {
            base.SelectTab(t);
            tab = t;
            Turn(0);
        }

        internal void Turn(int by)
        {
            var mine = sheets[tab];
            mine[at[tab]].SetActive(false);
            at[tab] = Mathf.Clamp(at[tab] + by, 0, mine.Count - 1);
            mine[at[tab]].SetActive(true);
            previous.gameObject.SetActive(mine.Count > 1);
            next.gameObject.SetActive(mine.Count > 1);
            previous.interactable = at[tab] > 0;
            next.interactable = at[tab] < mine.Count - 1;
            sheetText.text = mine.Count > 1 ? (at[tab] + 1) + " / " + mine.Count : "";
        }
    }
}
