using Ronin7.Core;
using TMPro;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// P10-00b, 0.18.3: the first time per run an enemy of each weakness kind resists a hit, float a large call-out of what to do
    /// instead ("STRIKE ITS BACK") at the hit point for <see cref="Seconds"/>. Static, faces the camera once at spawn (no motion: comfort-safe), then
    /// destroys itself. The once-per-run flags live on <see cref="RunState"/> and reset in Begin/ClearRun.
    /// </summary>
    public static class ResistHint
    {
        // FontSize 1.5 measures ~1.0 x 0.5 m (about 42 deg wide at a 1.3 m hit). It was 4: 2.7 m, wider than the Quest view.
        public const float Seconds = 1.5f, Lift = 0.45f, FontSize = 1.5f;
        public static readonly Vector2 Box = new Vector2(1.4f, 0.6f);

        /// <summary>The call-out for a kind; null for the kinds that never resist a hit.</summary>
        public static string Text(WeaknessKind kind)
        {
            switch (kind)
            {
                case WeaknessKind.Backstab: return "STRIKE ITS BACK\n<size=160%>V</size>";
                case WeaknessKind.HeavyBreak: return "SWING HARDER\nOR HIT THE GOLD";
                case WeaknessKind.Recovery: return "WAIT FOR THE\nGOLD GLOW";
                case WeaknessKind.Alternating: return "HIT THE\nOTHER SIDE";
                case WeaknessKind.ParryGate: return "PARRY FIRST\nTHEN STRIKE";
                case WeaknessKind.CounterHit: return "HIT IT WHILE\nIT ATTACKS";
                case WeaknessKind.PostureOnly: return "KEEP HITTING\nBREAK ITS GUARD";
                default: return null;
            }
        }

        /// <summary>Pure: a resisted hit on a kind whose call-out has not shown yet this run (<paramref name="shown"/>: one bit per kind).</summary>
        public static bool ShouldShow(WeaknessKind kind, WeaknessResult result, int shown)
            => result == WeaknessResult.Resisted && Text(kind) != null && (shown & (1 << (int)kind)) == 0;

        public static void TryShow(WeaknessKind kind, WeaknessResult result, Vector3 point)
        {
            if (!RunState.InRun || !ShouldShow(kind, result, RunState.ResistHintsShown)) return;
            RunState.ResistHintsShown |= 1 << (int)kind;
            var go = new GameObject("ResistHint") { hideFlags = HideFlags.DontSave };
            go.transform.position = point + Vector3.up * Lift;
            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 d = go.transform.position - cam.transform.position; d.y = 0f;
                if (d.sqrMagnitude > 1e-4f) go.transform.rotation = Quaternion.LookRotation(d);
            }
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = Box;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Bold;
            t.fontSize = FontSize;
            Color c = kind == WeaknessKind.Backstab ? BackCore.CoreColor : MeleeAttacker.OpenColor; // the colour of the mark or glow it talks about
            t.color = GameSettings.Active.ReduceFlashes ? c : c * 1.5f; // HDR blooms
            t.text = Text(kind);
            Object.Destroy(go, Seconds);
        }
    }
}
