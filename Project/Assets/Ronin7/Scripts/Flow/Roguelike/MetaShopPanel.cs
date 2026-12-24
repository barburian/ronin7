using Ronin7.Core;
using Ronin7.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ronin7.Flow
{
    /// <summary>P2-01: the Shrine of Echoes over <see cref="MetaProgression"/>. P4-10: four tabbed pages
    /// (UPGRADES / ARMORY / HEAT) so it stays in the 1000x800 arm-reach footprint.
    /// Locked items buy on click. Built by <see cref="MetaShopPanelFactory"/>.</summary>
    public class MetaShopPanel : MonoBehaviour
    {
        internal struct Row
        {
            public string id;
            public TMP_Text nameText, pipsText, costText;
            public Button buy;
        }

        /// <summary>P4-08 LOADOUT rack slot: one button per weapon.</summary>
        internal struct Loadout
        {
            public string id, name;
            public int cost; // P4-10 Shrine unlock price, shown while locked
            public TMP_Text label;
            public Button button;
        }

        /// <summary>P4-09 heat selector slot: one button per <see cref="HeatRank"/>; a click cycles 0..max.</summary>
        internal struct HeatSlot
        {
            public HeatRank rank;
            public string name;
            public TMP_Text label;
            public Button button;
        }

        /// <summary>P12-03: one relic button; a click buys it, then equips it or takes it off.</summary>
        internal struct RelicSlot
        {
            public Relic relic;
            public TMP_Text label;
            public Button button;
        }

        internal Row[] rows;
        internal RelicSlot[] relics = System.Array.Empty<RelicSlot>();
        internal GameObject[] relicPages = System.Array.Empty<GameObject>();
        internal int relicPage;
        internal TMP_Text relicTitle;
        internal Button relicPageButton;
        internal HeatSlot[] heat = System.Array.Empty<HeatSlot>(); // empty until heat unlocks (first win)
        internal TMP_Text heatTitle;
        internal Button dailyButton;
        internal Loadout[] loadouts = System.Array.Empty<Loadout>();
        internal GameObject[] pages = System.Array.Empty<GameObject>(); // P4-10 tabs
        internal Button[] tabs = System.Array.Empty<Button>();
        internal int tab;
        internal static readonly Color TabIdle = new Color(0.2f, 0.2f, 0.28f, 0.95f), TabActive = new Color(0.25f, 0.45f, 0.6f, 0.95f);
        internal TMP_Text echoesLabel;
        internal Button closeButton;
        internal System.Action onClosed;
        private readonly LazyFollow follow = new LazyFollow(1.3f);

        internal void Wire()
        {
            for (int i = 0; i < rows.Length; i++)
            {
                string id = rows[i].id;
                rows[i].buy.onClick.AddListener(() => Buy(id));
            }
            foreach (var l in loadouts)
            {
                string id = l.id;
                l.button.onClick.AddListener(() => Buy(id)); // A15.13: buy-only, WeaponSelectPanel picks
            }
            foreach (var s in relics)
            {
                string id = s.relic.Id;
                s.button.onClick.AddListener(() => ClickRelic(id));
            }
            if (relicPageButton != null) relicPageButton.onClick.AddListener(() => ShowRelicPage(relicPage + 1));
            ShowRelicPage(0);
            foreach (var h in heat)
            {
                HeatRank r = h.rank;
                h.button.onClick.AddListener(() => CycleHeat(r));
            }
            for (int i = 0; i < tabs.Length; i++)
            {
                int t = i;
                tabs[i].onClick.AddListener(() => SelectTab(t));
            }
            SelectTab(tab);
            if (dailyButton != null) dailyButton.onClick.AddListener(StartDaily);
            closeButton.onClick.AddListener(() => Destroy(gameObject));
            Refresh();
        }

        internal void Buy(string id) => AfterBuy(MetaProgression.TryPurchase(id), id);

        private void AfterBuy(bool bought, string id)
        {
            if (bought)
            {
                Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 0.6f, 0.1f);
                // AudioDirector (which references Flow, so we can't call it) plays its boonChosen cue on this event.
                EventBus.Publish(new BoonChosen(id));
            }
            Refresh();
        }

        internal void SelectTab(int t)
        {
            tab = t;
            for (int i = 0; i < pages.Length; i++) pages[i].SetActive(i == t);
            for (int i = 0; i < tabs.Length; i++) tabs[i].image.color = i == t ? TabActive : TabIdle;
        }

        internal void ClickRelic(string id)
        {
            if (!MetaProgression.IsRelicOwned(id)) { AfterBuy(MetaProgression.TryBuyRelic(id), id); return; }
            if (MetaProgression.TryToggleRelic(id)) Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 0.4f, 0.06f);
            Refresh();
        }

        internal void ShowRelicPage(int page)
        {
            if (relicPages.Length == 0) return;
            relicPage = page % relicPages.Length;
            for (int i = 0; i < relicPages.Length; i++) relicPages[i].SetActive(i == relicPage);
            relicPageButton.GetComponentInChildren<TMP_Text>().text = "PAGE " + (relicPage + 1) + "/" + relicPages.Length;
        }

        internal static string RelicState(Relic relic) =>
            MetaProgression.IsRelicEquipped(relic.Id) ? "● EQUIPPED"
            : !MetaProgression.RelicOffered(relic.Id) ? "NEEDS A PARRY"
            : MetaProgression.IsRelicOwned(relic.Id) ? "OWNED" : PriceText(relic.Price);

        /// <summary>An equipped relic can always come off; the rest need a free slot (owned) or the Echoes (locked).</summary>
        internal static bool RelicInteractable(Relic relic) =>
            MetaProgression.IsRelicEquipped(relic.Id)
            || MetaProgression.RelicOffered(relic.Id) && (MetaProgression.IsRelicOwned(relic.Id)
                ? MetaProgression.EquippedRelics.Count < RelicTable.MaxEquipped : MetaProgression.Echoes >= relic.Price);

        internal static string OwnedText(string name, bool owned, bool selected, int cost) =>
            name + "\n" + (!owned ? PriceText(cost) : selected ? "● EQUIPPED" : "OWNED");

        /// <summary>P4-09: next rank on a click, wrapping max -> 0.</summary>
        internal static int NextHeatRank(int current, int max) => current >= max ? 0 : current + 1;

        internal void CycleHeat(HeatRank r)
        {
            // Locked while a saved run exists: RunState re-reads the pick on resume until P4-11 snapshots it.
            if (RunEntryOptions.HasSavedRun()) { Refresh(); return; }
            if (MetaProgression.TrySetHeatRank(r, NextHeatRank(MetaProgression.HeatRankOf(r), Heat.Max(r))))
            {
                Haptics.Pulse(HandednessRig.MainHand(GameSettings.Active.LeftHanded), 0.4f, 0.06f);
                MetaProgression.Save();
            }
            Refresh();
        }

        /// <summary>P4-09 DAILY FRACTURE: today's UTC seed with the fixed daily heat set and the last weapon pick
        /// (A15.13: skips the select screen). Not offered while a run is saved.</summary>
        internal void StartDaily()
        {
            if (RunState.InRun || RunEntryOptions.HasSavedRun() || RunDirector.Instance == null) return;
            Destroy(gameObject);
            RunDirector.Instance.StartRun(Heat.DailySeed(System.DateTime.UtcNow));
        }

        internal static string HeatTitleText(int totalRanks) =>
            "FRACTURE PRESSURE  ECHOES x" + RunDirector.HeatEchoMultiplier(totalRanks).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Armory-sized requirement (the 210 px button fits two short lines); the select card spells it out.</summary>
        internal static string LockedShort(string id)
        {
            if (WeaponId.ComingSoon(id)) return "COMING SOON";
            if (id == WeaponId.Whip) return "NORMAL+ WIN, " + MetaProgression.WhipMaxHits + " HITS MAX";
            int cost = MetaProgression.UpgradeCost(id, 1), wins = MetaProgression.WinsRequired(id);
            return (cost > 0 ? PriceText(cost) : "") + (wins > 0 ? " + " + wins + "W" : "");
        }

        /// <summary>A15.13: a loadout button only buys. Cost 0 is not for sale (A15.12, the Whip); an owned weapon is done.</summary>
        internal static bool LoadoutInteractable(bool unlocked, int echoes, int cost) => !unlocked && cost > 0 && echoes >= cost;

        internal void Refresh()
        {
            echoesLabel.text = EchoesText(MetaProgression.Echoes);
            foreach (var r in rows)
            {
                int level = MetaProgression.UpgradeLevel(r.id), max = MetaProgression.MaxLevel(r.id);
                int cost = MetaProgression.UpgradeCost(r.id, level + 1);
                r.pipsText.text = Pips(level, max);
                r.costText.text = level >= max ? "MAX" : PriceText(cost);
                r.buy.interactable = level < max && MetaProgression.Echoes >= cost;
                string info = InfoText.Upgrade(r.id, level, max);
                foreach (var part in new Component[] { r.nameText, r.pipsText, r.costText, r.buy }) InfoPopup.Set(part.gameObject, r.nameText.text, info);
            }
            foreach (var l in loadouts)
            {
                bool unlocked = MetaProgression.IsWeaponUnlocked(l.id);
                l.label.text = l.name + "\n" + (unlocked ? "OWNED" : LockedShort(l.id));
                l.button.interactable = LoadoutInteractable(unlocked, MetaProgression.Echoes, l.cost) && MetaProgression.RunsWon >= MetaProgression.WinsRequired(l.id);
                InfoPopup.Set(l.button.gameObject, l.name, InfoText.Weapon(l.id));
            }
            foreach (var s in relics)
            {
                string state = RelicState(s.relic);
                s.label.text = s.relic.Name + "  <color=" + (MetaProgression.IsRelicEquipped(s.relic.Id) ? "#80FFB0" : "#FFD966") + ">" + state + "</color>";
                s.button.interactable = RelicInteractable(s.relic);
                InfoPopup.Set(s.button.gameObject, s.relic.Name, InfoText.Relic(s.relic, state));
            }
            if (relicTitle != null) relicTitle.text = MetaProgression.EquippedRelics.Count + " OF " + RelicTable.MaxEquipped + " EQUIPPED FOR THE NEXT RUN\nRelics give a bonus for the whole run.";
            if (heat.Length == 0) return;
            bool saved = RunEntryOptions.HasSavedRun();
            int total = 0;
            foreach (var h in heat)
            {
                int n = MetaProgression.HeatRankOf(h.rank);
                total += n;
                h.label.text = h.name + "\n" + Pips(n, Heat.Max(h.rank));
                h.button.interactable = !saved;
                InfoPopup.Set(h.button.gameObject, h.name, InfoText.HeatInfo(h.rank, n));
            }
            heatTitle.text = saved ? "FRACTURE PRESSURE  LOCKED: RUN SAVED" : HeatTitleText(total);
            if (dailyButton == null) return;
            dailyButton.interactable = !saved;
            InfoPopup.Set(dailyButton.gameObject, "DAILY FRACTURE", InfoText.Daily);
        }

        internal static string EchoesText(int n) => "ECHOES " + n; // P4-11: ♦ is the Shard glyph now

        /// <summary>A Shrine price: always in Echoes, never with the Shard glyph.</summary>
        internal static string PriceText(int n) => n + " ECHOES";

        internal static string Pips(int level, int max) =>
            new string('●', Mathf.Clamp(level, 0, max)) + new string('○', Mathf.Max(0, max - level));

        private void OnDestroy() => onClosed?.Invoke();

        private void Update()
        {
            var cam = Camera.main;
            if (cam != null) follow.Tick(transform, cam.transform, Time.unscaledDeltaTime);
        }
    }
}
