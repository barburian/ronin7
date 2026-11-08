using Ronin7.Core;
using TMPro;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P10-00b: the first time per run a Backstab enemy resists a hit from the front, float a large "STRIKE ITS BACK" and a down
    /// arrow at the hit point for <see cref="Seconds"/>. Static, faces the camera once at spawn (no motion: comfort-safe), then
    /// destroys itself. The once-per-run flag lives on <see cref="RunState"/> and resets in Begin/ClearRun.
    /// </summary>
    public static class StrikeBackHint
    {
        public const float Seconds = 1.5f, Lift = 0.45f, FontSize = 4f;
        public const string Text = "STRIKE ITS BACK\n<size=160%>V</size>";

        /// <summary>Pure: a resisted front hit on a Backstab enemy, not shown yet this run.</summary>
        public static bool ShouldShow(WeaknessKind kind, WeaknessResult result, bool alreadyShown)
            => kind == WeaknessKind.Backstab && result == WeaknessResult.Resisted && !alreadyShown;

        public static void TryShow(WeaknessKind kind, WeaknessResult result, Vector3 point)
        {
            if (!RunState.InRun || !ShouldShow(kind, result, RunState.BackHintShown)) return;
            RunState.BackHintShown = true;
            var go = new GameObject("StrikeBackHint") { hideFlags = HideFlags.DontSave };
            go.transform.position = point + Vector3.up * Lift;
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 d = go.transform.position - cam.transform.position; d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) go.transform.rotation = Quaternion.LookRotation(d);
            }
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = new Vector2(3f, 1.2f);
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Bold;
            t.fontSize = FontSize;
            t.color = BackCore.CoreColor * 1.5f;
            t.text = Text;
            Object.Destroy(go, Seconds);
        }
    }
}
