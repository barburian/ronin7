using System.Text;
using Ronin7.Core;
using Ronin7.World;
using TMPro;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>
    /// P10-02b2 (A16): world-space skill list over the off-hand wrist, shown while the panel is Browsing. One TextMeshPro
    /// (one draw call), text rebuilt only on open / highlight change. Self-building: AddComponent next to
    /// <see cref="SkillPanelController"/> (or set <see cref="controller"/>). Hidden by disabling, never destroyed.
    /// </summary>
    public class SkillPanelView : MonoBehaviour
    {
        [SerializeField] private SkillPanelController controller;

        /// <summary>P13-15b: the panel text and the highlighted skill or ability id (null = nothing). The info pop-up lives in Flow.</summary>
        public static event System.Action<Transform, string> Highlighted;

        internal static int PassiveCount()
        {
            int n = 0;
            foreach (var p in SkillText.Passives) if (RunState.HasGrantedAbility(p.Id)) n++;
            return n;
        }

        private TextMeshPro text;
        private readonly StringBuilder sb = new StringBuilder(256);
        private int lastHighlight = -1;
        private bool shown;
        private string procId;      // P10-05: the passive row pulsing now
        private float procAt = -10f;
        private bool wasPulsing;
        private string highlightedId;

        /// <summary>The off-hand controller transform, or null before the rig exists.</summary>
        internal static Transform OffHand()
        {
            var rig = VRRig.Instance;
            return rig == null || rig.LeftHand == null || rig.RightHand == null ? null
                : HandednessRig.OffHand(rig, GameSettings.Active.LeftHanded);
        }

        private void Awake()
        {
            if (controller == null) controller = GetComponent<SkillPanelController>();
            var go = new GameObject("SkillPanelText");
            go.transform.SetParent(transform, false);
            // ponytail: pose/size are first-guess calibration knobs (above the 0.05/-0.12 wrist HUD) - tune in-headset.
            go.transform.localScale = Vector3.one * 0.004f;
            text = go.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(70f, 40f);
            text.fontSize = 40f;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.richText = true;
            go.AddComponent<UiScaleFollower>();
            go.SetActive(false);
        }

        private void OnEnable() => EventBus.Subscribe<PassiveProc>(OnProc);
        private void OnProc(PassiveProc e) { procId = e.Id; procAt = Time.unscaledTime; }

        private void OnDisable() { EventBus.Unsubscribe<PassiveProc>(OnProc); if (text != null) text.gameObject.SetActive(false); shown = false; }

        private void Update()
        {
            bool want = controller != null && controller.Logic.State == SkillPanelLogic.PanelState.Browsing;
            if (want != shown)
            {
                shown = want;
                lastHighlight = -1;
                if (want && !Mount()) shown = false;
                text.gameObject.SetActive(shown);
                if (!shown) Highlighted?.Invoke(text.transform, null);
            }
            bool pulsing = shown && PassiveProcLogic.Envelope(Time.unscaledTime - procAt) > 0f;
            if (!shown || (controller.Logic.HighlightIndex == lastHighlight && !pulsing && !wasPulsing)) return;
            wasPulsing = pulsing; // one extra rebuild after the pulse ends restores the resting row
            bool moved = controller.Logic.HighlightIndex != lastHighlight;
            lastHighlight = controller.Logic.HighlightIndex;
            highlightedId = null;
            Rebuild();
            if (moved) Highlighted?.Invoke(text.transform, highlightedId);
        }

        private bool Mount()
        {
            var hand = OffHand();
            if (hand == null) return false;
            var t = text.transform;
            t.SetParent(hand, false);
            t.localPosition = new Vector3(0f, 0.22f, -0.10f); // 0.12 overlapped the wrist HUD in the P10-02c2 render
            t.localRotation = Quaternion.Euler(45f, 0f, 0f);
            return true;
        }

        private void Rebuild()
        {
            var logic = controller.Logic;
            sb.Clear();
            if (logic.Skills.Count == 0) sb.Append("NO SKILLS YET\n");
            for (int i = 0; i < logic.Skills.Count; i++)
            {
                var s = logic.Skills[i];
                string cd = SkillText.CooldownLabel(s.CooldownRemaining);
                bool hi = i == logic.HighlightIndex;
                if (hi) highlightedId = s.Id;
                sb.Append(cd != null ? "<color=#777777>" : hi ? "<color=#FFE680>" : "<color=#FFFFFF>");
                sb.Append(hi ? "> " : "  ").Append(SkillText.Name(s.Id));
                if (cd != null) sb.Append("  ").Append(cd);
                sb.Append("</color>\n");
            }
            if (logic.HighlightIndex >= 0 && logic.HighlightIndex < logic.Skills.Count) // what the highlighted skill asks for, before it is picked
                sb.Append("<size=50%><color=#FFE680>").Append(SkillText.Gesture(logic.Skills[logic.HighlightIndex].Id, GameSettings.Active.LeftHanded)).Append("</color></size>\n");
            sb.Append("<size=50%><color=#80D8FF>").Append(SkillText.Controls(GameSettings.Active.LeftHanded)).Append("</color></size>\n");
            sb.Append("<size=60%><color=#B8A878>");
            int row = logic.Skills.Count;
            foreach (var p in SkillText.Passives)
            {
                if (!RunState.HasGrantedAbility(p.Id)) continue;
                bool hi = row++ == logic.HighlightIndex;
                if (hi) { highlightedId = p.Id; sb.Append("<color=#FFE680>> "); }
                float k = p.Id == procId ? PassiveProcLogic.Envelope(Time.unscaledTime - procAt) : 0f;
                if (k > 0f) sb.Append("<color=#FFFFFF><size=").Append(Mathf.RoundToInt(60f + 24f * k)).Append("%>");
                sb.Append(p.Label).Append(": ").Append(SkillText.Trigger(p.Id, GameSettings.Active.LeftHanded));
                if (k > 0f) sb.Append("</size></color>");
                if (hi) sb.Append("</color>");
                sb.Append('\n');
            }
            sb.Append("</color></size>");
            text.SetText(sb);
        }
    }
}
