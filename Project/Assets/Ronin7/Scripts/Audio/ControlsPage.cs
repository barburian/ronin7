using Ronin7.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Ronin7.Audio
{
    /// <summary>N1: the page over the settings panel that shows what every button does. Pick two rows and they trade buttons.
    /// Sits on the panel itself, the page is its child.</summary>
    public class ControlsPage : MonoBehaviour
    {
        [SerializeField] private GameObject page;
        [SerializeField] private Button openButton, resetButton, backButton;
        [SerializeField] private Button[] rows; // one per ControlPair, in its order
        [SerializeField] private Text[] keys;   // the button's name on each row
        [SerializeField] private Text hint;

        public static readonly Color RowColor = new(0.14f, 0.18f, 0.26f, 1f), PickedColor = new(0.1f, 0.45f, 0.65f, 1f);
        private int picked = -1;

        private void Awake()
        {
            openButton.onClick.AddListener(() => Show(true));
            backButton.onClick.AddListener(() => Show(false));
            resetButton.onClick.AddListener(() => Save(ControlMap.Default));
            for (int i = 0; i < rows.Length; i++) { int row = i; rows[i].onClick.AddListener(() => Pick(row)); }
        }

        private void OnEnable() => Show(false); // the panel always opens on the settings

        private void Show(bool on)
        {
            page.SetActive(on);
            picked = -1;
            Refresh();
        }

        private void Pick(int row)
        {
            if (picked < 0 || picked == row) { picked = picked == row ? -1 : row; Refresh(); return; }
            Save(ControlMap.Swap(GameSettings.Active.Buttons, (ControlPair)picked, (ControlPair)row, GameSettings.Active.LeftHanded));
        }

        private void Save(string map)
        {
            picked = -1;
            if (SettingsService.Instance != null) SettingsService.Instance.SetButtons(map);
            Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < rows.Length; i++)
            {
                keys[i].text = ControlMap.Name((ControlPair)i, GameSettings.Active.LeftHanded);
                rows[i].targetGraphic.color = i == picked ? PickedColor : RowColor;
            }
            hint.text = picked < 0 ? "Pick two rows to swap their buttons" : "Now pick the row to swap it with";
        }
    }
}
