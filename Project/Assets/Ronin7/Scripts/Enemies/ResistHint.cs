using Ronin7.Core;
using TMPro;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P10-00b, 0.18.3: the first time per run an enemy of each weakness kind resists a hit, float a large call-out of what to do
    /// instead ("SWING HARDER") toward the hit for <see cref="Seconds"/>, <see cref="Distance"/> m away, always inside the view and drawn over
    /// the enemies. Static, placed and faced once at spawn (no motion: comfort-safe), then destroys itself. The once-per-run flags live on <see cref="RunState"/> and reset in Begin/ClearRun.
    /// </summary>
    public static class ResistHint
    {
        // FontSize 1.5 measures ~1.0 x 0.5 m: about 28 deg wide at 2 m. At the hit point itself (~1 m) it filled and left the view.
        public const float Seconds = 1.5f, FontSize = 1.5f, Distance = 2f;
        public const float MaxSideDeg = 12f, UpDeg = 9f;
        public static readonly Vector2 Box = new Vector2(1.4f, 0.6f);

        private static GameObject live;

        /// <summary>The call-out for a kind; null for the kinds that never resist a hit.</summary>
        public static string Text(WeaknessKind kind, bool shield = false)
        {
            switch (kind)
            {
                case WeaknessKind.HeavyBreak: return shield ? "SWING HARDER\nTHEN HIT AGAIN" : "ONLY HARD\nSWINGS HURT IT";
                case WeaknessKind.Recovery: return "WAIT FOR THE\nGOLD GLOW";
                case WeaknessKind.Alternating: return "HIT THE\nOTHER SIDE";
                case WeaknessKind.ParryGate: return "PARRY FIRST\nTHEN STRIKE";
                case WeaknessKind.CounterHit: return "HIT IT WHILE\nIT ATTACKS";
                case WeaknessKind.PostureOnly: return "KEEP HITTING\nBREAK ITS GUARD";
                default: return null;
            }
        }

        /// <summary>Pure: a resisted hit on a kind whose call-out has not shown yet this run (<paramref name="shown"/>: one bit per kind).</summary>
        public static bool ShouldShow(WeaknessKind kind, WeaknessResult result, int shown, bool shield = false)
            => result == WeaknessResult.Resisted && Text(kind) != null && (shown & Bit(kind, shield)) == 0;

        /// <summary>A shield and a body that only hard swings hurt say different things, so each has its own flag.</summary>
        internal static int Bit(WeaknessKind kind, bool shield) => 1 << ((int)kind + (shield ? 16 : 0));

        /// <summary>Pure: where the call-out floats. Toward the hit, but at most <see cref="MaxSideDeg"/> off the view direction and
        /// a little above it, so the whole text is in sight.</summary>
        public static Vector3 Place(Vector3 head, Vector3 viewForward, Vector3 point)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(viewForward, Vector3.up);
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            float side = Mathf.Clamp(Vector3.SignedAngle(fwd, Vector3.ProjectOnPlane(point - head, Vector3.up), Vector3.up), -MaxSideDeg, MaxSideDeg);
            float pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(viewForward.normalized.y, -1f, 1f)) * Mathf.Rad2Deg, -25f, 25f) + UpDeg;
            Vector3 flat = Quaternion.AngleAxis(side, Vector3.up) * fwd;
            return head + (flat * Mathf.Cos(pitch * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(pitch * Mathf.Deg2Rad)) * Distance;
        }

        public static void TryShow(WeaknessKind kind, WeaknessResult result, Vector3 point, bool shield = false)
        {
            if (!RunState.InRun || !ShouldShow(kind, result, RunState.ResistHintsShown, shield)) return;
            if (live != null) return; // all call-outs float in the same spot: the second one waits for its next resisted hit
            RunState.ResistHintsShown |= Bit(kind, shield);
            var go = new GameObject("ResistHint") { hideFlags = HideFlags.DontSave };
            live = go;
            go.transform.position = point;
            var cam = Camera.main;
            if (cam != null)
            {
                go.transform.position = Place(cam.transform.position, cam.transform.forward, point);
                Vector3 d = go.transform.position - cam.transform.position; d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) go.transform.rotation = Quaternion.LookRotation(d);
            }
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = Box;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Bold;
            t.fontSize = FontSize;
            t.fontSharedMaterial = VrUiMaterials.OnTopText(t.fontSharedMaterial);
            Color c = MeleeAttacker.OpenColor; // the colour of the mark or glow it talks about
            t.color = GameSettings.Active.ReduceFlashes ? c : c * 1.5f; // HDR blooms
            t.text = Text(kind, shield);
            AddPlate(t);
            Object.Destroy(go, Seconds);
        }

        private static Material plateMaterial;

        /// <summary>N0-5: a dark plate behind the words; gold on a gold shot was unreadable.</summary>
        private static void AddPlate(TextMeshPro t)
        {
            t.ForceMeshUpdate();
            if (plateMaterial == null)
            {
                plateMaterial = VrUiMaterials.CreateTransparentUnlit();
                plateMaterial.renderQueue--; // under the text
                plateMaterial.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.03f, 0.55f));
            }
            var plate = GameObject.CreatePrimitive(PrimitiveType.Quad);
            plate.name = "Plate";
            Object.DestroyImmediate(plate.GetComponent<Collider>()); // at once: a blade must never meet it
            plate.transform.SetParent(t.transform, false);
            plate.transform.localPosition = t.textBounds.center;
            plate.transform.localScale = t.textBounds.size + new Vector3(0.12f, 0.08f, 1f);
            var r = plate.GetComponent<Renderer>();
            r.sharedMaterial = plateMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
