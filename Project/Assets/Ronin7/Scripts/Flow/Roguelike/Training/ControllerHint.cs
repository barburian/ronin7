using System.Collections.Generic;
using Ronin7.Core;
using TMPro;
using UnityEngine;

namespace Ronin7.Flow
{
    /// <summary>N2: big controllers floating in front of the player, with the button to press glowing and moving, and its name below.
    /// They ride on the rig, so walking and turning bring them along, and stay put when only the head moves.</summary>
    public sealed class ControllerHint : MonoBehaviour
    {
        private const float Distance = 1.5f, Below = 0.12f, ModelScale = 6.5f, Apart = 0.42f;
        private const float PlateWidth = 0.78f, LineHeight = 0.2f, PlateTop = -0.17f, PlateFront = -0.2f; // in front of the handle
        private const float BesideAngle = -33f;                // with an enemy or a panel in front: off to the left
        private const float LostAngle = 65f, LostSeconds = 1.2f; // looked away this long: comes along
        private static readonly Color BodyColor = new Color(0.2f, 0.22f, 0.26f), PartColor = new Color(0.5f, 0.53f, 0.58f),
            GlowLow = new Color(0.75f, 0.45f, 0.05f), GlowHigh = new Color(1f, 0.85f, 0.3f);

        private sealed class Side
        {
            public Transform root, model;
            public TextMeshPro label;
            public Transform plate;
            public Material plain;
            public readonly Dictionary<string, Renderer> parts = new Dictionary<string, Renderer>();
            public readonly Dictionary<Renderer, Pose> rest = new Dictionary<Renderer, Pose>();
        }

        private readonly Side[] sides = new Side[2]; // left, right
        private readonly List<(Renderer part, char button)> lit = new List<(Renderer, char)>();
        private float angle, lostFor;

        public static ControllerHint Create(Transform rig)
        {
            var hint = new GameObject("ControllerHint").AddComponent<ControllerHint>();
            hint.transform.SetParent(rig, false);
            var prefab = Resources.Load<GameObject>("Tutorial/ControllerHint");
            for (int i = 0; i < 2; i++) hint.sides[i] = hint.Build(prefab, i == 0);
            return hint;
        }

        private Side Build(GameObject prefab, bool left)
        {
            var s = new Side { root = new GameObject(left ? "Left" : "Right").transform };
            s.root.SetParent(transform, false);
            s.model = Instantiate(prefab, s.root).transform;
            s.model.localScale = new Vector3(left ? -ModelScale : ModelScale, ModelScale, ModelScale); // the model is a right hand's
            foreach (var r in s.model.GetComponentsInChildren<Renderer>())
            {
                s.parts[r.name] = r;
                s.rest[r] = new Pose(r.transform.localPosition, r.transform.localRotation);
                s.plain = r.sharedMaterial;
            }
            s.label = new GameObject("Label").AddComponent<TextMeshPro>();
            s.label.transform.SetParent(s.root, false);
            s.label.transform.localPosition = new Vector3(0f, PlateTop - 0.015f, PlateFront - 0.012f);
            s.label.rectTransform.sizeDelta = new Vector2(PlateWidth, 0.6f);
            s.label.rectTransform.pivot = new Vector2(0.5f, 1f);
            s.label.alignment = TextAlignmentOptions.Top;
            s.label.fontStyle = FontStyles.Bold;
            s.label.fontSize = 0.85f;
            s.label.color = GlowHigh;
            s.plate = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Destroy(s.plate.GetComponent<Collider>());
            s.plate.SetParent(s.root, false);
            var plate = s.plate.GetComponent<Renderer>();
            plate.sharedMaterial = VrUiMaterials.SharedUnlit;
            RendererTint.Apply(plate, new Color(0.015f, 0.017f, 0.022f));
            return s;
        }

        /// <summary>Shows these buttons; none hides it all. <paramref name="beside"/>: something else needs the middle.</summary>
        public void Show(TutorialSteps.Press[] presses, bool beside)
        {
            gameObject.SetActive(presses.Length > 0);
            if (presses.Length == 0) return;
            lit.Clear();
            for (int i = 0; i < 2; i++)
            {
                Side s = sides[i];
                foreach (var pair in s.rest)
                {
                    Renderer r = pair.Key;
                    r.sharedMaterial = s.plain;
                    RendererTint.Apply(r, r.name == "Controller_Base" ? BodyColor : PartColor);
                    r.transform.SetLocalPositionAndRotation(pair.Value.position, pair.Value.rotation);
                }
                string text = "";
                bool grip = false;
                int lines = 0;
                foreach (var p in presses)
                {
                    if (p.OnLeft != (i == 0)) continue;
                    Renderer r = s.parts[PartOf(p.Button)];
                    r.sharedMaterial = VrUiMaterials.SharedUnlit;
                    lit.Add((r, p.Button));
                    lines++;
                    grip |= p.Button is 'g' or 'h';
                    text += (text == "" ? "" : "\n") + p.Name + "\n<size=70%>" + p.Do + "</size>";
                }
                s.root.gameObject.SetActive(text != "");
                s.label.text = text;
                s.plate.localScale = new Vector3(PlateWidth, LineHeight * lines + 0.02f, 0.01f);
                s.plate.localPosition = new Vector3(0f, PlateTop - s.plate.localScale.y * 0.5f, PlateFront);
                // Buttons to the player, the front end up and leaning away; for the grip it turns its flank.
                s.model.localPosition = new Vector3(0f, grip ? 0.14f : 0f, 0f); // the grip sits lower, the plate would hide it
                s.model.localRotation = Quaternion.AngleAxis(grip ? (i == 0 ? -70f : 70f) : 0f, Vector3.up) * Quaternion.AngleAxis(20f, Vector3.right) * Quaternion.LookRotation(Vector3.down, Vector3.back);
            }
            bool both = sides[0].root.gameObject.activeSelf && sides[1].root.gameObject.activeSelf;
            sides[0].root.localPosition = new Vector3(both ? -Apart : 0f, 0f, 0f);
            sides[1].root.localPosition = new Vector3(both ? Apart : 0f, 0f, 0f);
            angle = beside ? BesideAngle : 0f;
            transform.localScale = Vector3.one * (both && beside ? 0.7f : 1f); // two must fit in view next to the enemy
            Place();
        }

        /// <summary>The model's part for a button.</summary>
        internal static string PartOf(char button) => button switch
        {
            'A' or 'X' => "Button_A",
            'B' or 'Y' => "Button_B",
            'g' or 'h' => "Bumper",
            't' or 'u' => "Trigger",
            _ => "ThumbStick",
        };

        private Vector3 Ahead()
        {
            Vector3 f = Camera.main.transform.forward;
            f.y = 0f;
            return Quaternion.AngleAxis(angle, Vector3.up) * (f.sqrMagnitude > 1e-4f ? f.normalized : transform.parent.forward);
        }

        private void Place()
        {
            Vector3 dir = Ahead();
            transform.SetPositionAndRotation(Camera.main.transform.position + dir * Distance + Vector3.down * Below, Quaternion.LookRotation(dir));
            lostFor = 0f;
        }

        private void Update()
        {
            Vector3 to = transform.position - Camera.main.transform.position;
            to.y = 0f;
            bool lost = Vector3.Angle(to, Ahead()) > LostAngle || to.magnitude < 0.6f || to.magnitude > 2.5f;
            lostFor = lost ? lostFor + Time.unscaledDeltaTime : 0f;
            if (lostFor > LostSeconds) Place();

            float push = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 5f); // a slow press, under one a second
            foreach (var (part, button) in lit)
            {
                RendererTint.Apply(part, Color.Lerp(GlowLow, GlowHigh, push));
                Transform t = part.transform;
                if (button == 'l') t.localRotation = Quaternion.Euler(-28f * push, 0f, 0f);
                else if (button == 'r') t.localRotation = Quaternion.Euler(0f, 0f, 28f * Mathf.Sin(Time.unscaledTime * 2.5f));
                else if (button is 'A' or 'B' or 'X' or 'Y' or 'L' or 'R')
                    t.localPosition = sides[IsLeft(button) ? 0 : 1].rest[part].position + Vector3.up * (0.004f * (1f - push));
            }
        }

        private static bool IsLeft(char button) => button is 'X' or 'Y' or 'L';
    }
}
