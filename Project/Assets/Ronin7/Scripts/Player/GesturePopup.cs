using System.Text;
using Ronin7.Core;
using TMPro;
using UnityEngine;

namespace Ronin7.Player
{
    /// <summary>
    /// P10-02b2 (A16.5/A16.6): while a picked skill awaits its gesture, shows the hand-mismatch prompt (always) and, when
    /// <see cref="GameSettings.GestureTips"/> is on, the gesture line plus a looping ghost hand. Self-building; AddComponent
    /// next to <see cref="SkillPanelController"/>. Hand state is polled each frame from the off-hand <see cref="Grabber"/>.
    /// </summary>
    public class GesturePopup : MonoBehaviour
    {
        private const float LoopSeconds = 1.5f;
        [SerializeField] private SkillPanelController controller;

        // In front of the player and below eye level, clear of the wrist HUD. First guess, tune in the headset.
        private const float Distance = 1.1f, Drop = 0.2f;

        /// <summary>The wrist HUD (Flow) hides its text while the tip is up.</summary>
        public static bool Showing { get; private set; }
        public static event System.Action ShowingChanged;

        private TextMeshPro text;
        private Transform root, ghost;
        private readonly StringBuilder sb = new StringBuilder(128);
        private string gesture, lastPrompt;
        private HandNeed need;
        private bool showing, tips;
        private Vector3[] poses;
        private Grabber offGrabber;
        private PolearmShieldGear gear;

        private void Awake()
        {
            if (controller == null) controller = GetComponent<SkillPanelController>();
            root = new GameObject("GesturePopup").transform;
            root.SetParent(transform, false);
            var t = new GameObject("Text");
            t.transform.SetParent(root, false);
            t.transform.localScale = Vector3.one * 0.009f;
            text = t.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(80f, 30f);
            text.fontSize = 36f;
            text.alignment = TextAlignmentOptions.Bottom; // grows upward, clear of the ghost palm below
            text.rectTransform.pivot = new Vector2(0.5f, 0f);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.richText = true;
            text.fontSharedMaterial = VrUiMaterials.OnTopText(text.fontSharedMaterial);
            t.AddComponent<UiScaleFollower>();
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(root, false);
            g.transform.localScale = Vector3.one * 0.05f; // 5 cm ghost palm
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = VrUiMaterials.SharedUnlit; // no default material on player builds
            RendererTint.Apply(r, new Color(0.4f, 0.9f, 1f));
            ghost = g.transform;
            root.gameObject.SetActive(false);
        }

        private void OnEnable() { if (controller != null) controller.SkillPicked += OnPicked; }

        private void OnDisable()
        {
            if (controller != null) controller.SkillPicked -= OnPicked;
            Hide();
        }

        private void OnPicked(string id)
        {
            var cam = Camera.main;
            if (cam == null) return;
            need = SkillPanelLogic.HandNeedOf(id);
            tips = GameSettings.Active.GestureTips;
            gesture = tips ? Steps(id, GameSettings.Active.LeftHanded) : null;
            poses = PosesFor(id);
            lastPrompt = "?"; // sentinel: forces the first text build
            // Hand state sources: off-hand Grabber (held item) and the rig's PolearmShieldGear (which item is the shield).
            offGrabber = null;
            bool lh = GameSettings.Active.LeftHanded;
            foreach (var gb in FindObjectsByType<Grabber>(FindObjectsSortMode.None))
                if (gb.IsLeftHand != lh) { offGrabber = gb; break; }
            gear = FindFirstObjectByType<PolearmShieldGear>();
            // Placed once per pick (it lasts 3 s at most); it moves with the rig, never with the head.
            Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : transform.forward;
            root.SetPositionAndRotation(cam.transform.position + fwd * Distance + Vector3.down * Drop, Quaternion.LookRotation(fwd));
            ghost.gameObject.SetActive(tips);
            root.gameObject.SetActive(true);
            showing = true;
            SetShowing(true);
        }

        /// <summary>The numbered steps alone: the player just read the skill's name and "No button" on its card.</summary>
        internal static string Steps(string id, bool leftHanded) => SkillText.Gesture(id, leftHanded)?.Replace("\nNo button", string.Empty);

        private static void SetShowing(bool on)
        {
            if (Showing == on) return;
            Showing = on;
            ShowingChanged?.Invoke();
        }

        private void Hide()
        {
            showing = false;
            if (root != null) root.gameObject.SetActive(false);
            SetShowing(false);
        }

        private void Update()
        {
            if (!showing) return;
            if (controller.Logic.State != SkillPanelLogic.PanelState.AwaitingGesture) { Hide(); return; }
            var held = offGrabber != null ? offGrabber.Held : null;
            bool shield = held != null && gear != null && held == gear.shield;
            string prompt = SkillPanelLogic.HandPrompt(need, held != null && !shield, shield);
            if (!ReferenceEquals(prompt, lastPrompt))
            {
                lastPrompt = prompt;
                sb.Clear();
                if (prompt != null) sb.Append("<color=#FF5050>").Append(prompt).Append("</color>\n");
                if (gesture != null) sb.Append(gesture);
                text.SetText(sb);
            }
            if (!tips) return;
            float p = Time.unscaledTime % LoopSeconds / LoopSeconds * poses.Length; // unscaled: time is slowed
            int i = (int)p;
            ghost.localPosition = Vector3.Lerp(poses[i % poses.Length], poses[(i + 1) % poses.Length], p - i);
        }

        // ponytail: shared 3-pose loops (popup-local metres, below the text); per-skill poses if feel demands.
        private static readonly Vector3[] Overhead = { new Vector3(0f, -0.04f, 0f), new Vector3(0f, -0.14f, 0f), new Vector3(0f, -0.24f, 0.04f) };
        private static readonly Vector3[] Forward = { new Vector3(0f, -0.14f, 0f), new Vector3(0f, -0.14f, 0f), new Vector3(0f, -0.14f, 0.12f) };
        private static readonly Vector3[] Sweep = { new Vector3(-0.08f, -0.14f, 0f), new Vector3(0f, -0.14f, 0f), new Vector3(0.08f, -0.14f, 0f) };
        private static readonly Vector3[] Yank = { new Vector3(0f, -0.14f, 0.1f), new Vector3(0f, -0.14f, 0.1f), new Vector3(0f, -0.14f, 0f) };

        private static Vector3[] PosesFor(string id)
        {
            switch (id)
            {
                case SkillTable.ChargedSlash: return Overhead;
                case SkillTable.ElementImbue: case SkillTable.SpiritBlade: case SkillTable.RapidLash: return Sweep;
                case SkillTable.ChainHook: return Yank;
                default: return Forward;
            }
        }
    }
}
