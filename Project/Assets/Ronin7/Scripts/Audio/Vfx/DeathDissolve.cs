using System.Collections.Generic;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Audio.Vfx
{
    /// <summary>
    /// P5-03 death dissolve. Added to a dying enemy by <see cref="CombatVfxController"/>: after the topple
    /// it swaps the body renderers to the saved <c>EnemyPBR_Dissolve.mat</c> (so only dying enemies pay
    /// the alpha-clip cost), copies the original albedo/tint into a MaterialPropertyBlock (no material
    /// clone, SRP batcher untouched for everyone else), drives <c>_Dissolve</c> 0 -> 1 over
    /// <see cref="Duration"/>, then hides the renderers and stays on the body, disabled, so a raise can undo it. Pure time curve is <see cref="Progress"/>.
    /// </summary>
    public class DeathDissolve : MonoBehaviour
    {
        public const float Delay = 0.2f;     // the topple starts, then the cut catches fire
        public const float Duration = 0.75f; // the body is gone 0.95 s after death
        private const float SpawnDuration = 0.6f;
        private const float MaxCutDistance = 3f; // a "cut" further away than this is not on the body (burn ticks, blasts)

        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int CutId = Shader.PropertyToID("_Cut");
        private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
        private const float SpawnEdgeGlow = 3f; // HDR
        private static MaterialPropertyBlock mpb;

        private readonly List<Renderer> renderers = new();
        private readonly List<Material[]> originals = new(); // to put the enemy's own materials back
        private readonly List<UnityEngine.Rendering.ShadowCastingMode> shadowModes = new();
        private readonly List<bool> hadBlock = new(); // on restore: drop our MPB afterwards so the enemy rejoins the SRP batcher
        private bool reverse;
        private GameObject pieces; // N4: what shows instead of the body: its pieces, or its likeness on a polearm
        private float t;
        private Vector3 cutLocal; // on the body, so the burn follows the topple

        private Vector4 CutPoint { get { Vector4 v = transform.TransformPoint(cutLocal); v.w = 1f; return v; } }

        /// <summary>0..1 dissolve amount after <paramref name="elapsed"/> seconds since death.</summary>
        public static float Progress(float elapsed) => Mathf.Clamp01((elapsed - Delay) / Duration);

        /// <summary>P5-03 spawn: the same shader run backwards (<c>_Dissolve</c> 1 -> 0 over <c>SpawnDuration</c>),
        /// then the enemy's own materials are restored.</summary>
        public static void BeginReverse(GameObject enemy, Material dissolve) => Begin(enemy, dissolve, true);

        /// <summary><paramref name="cut"/>: world point of the killing hit, where the burn starts (chest height when unknown).</summary>
        public static void Begin(GameObject enemy, Material dissolve, bool reverse = false, Vector3? cut = null)
        {
            if (enemy == null || dissolve == null) return;
            var existing = enemy.GetComponent<DeathDissolve>();
            if (existing != null)
            {
                // Killed during the 0.6 s spawn fade: finish the fade now so the death dissolve can take over
                // (before, the fade restored the body and the full corpse lay there until CorpseSeconds).
                // A Bone Caller raised the body after its death dissolve ended: undo that one, or the raised enemy fights unseen.
                bool raised = reverse && !existing.reverse && !existing.enabled;
                if (!raised && (reverse || !existing.reverse)) return;
                if (existing.pieces != null) Destroy(existing.pieces); // raised: whole again
                existing.RestoreOriginals();
                existing.enabled = false; // no Update before the deferred Destroy
                if (Application.isPlaying) Destroy(existing); else DestroyImmediate(existing);
            }
            var d = enemy.AddComponent<DeathDissolve>();
            d.reverse = reverse;
            Vector3 chest = enemy.transform.position + Vector3.up * 1.2f;
            d.cutLocal = enemy.transform.InverseTransformPoint(cut.HasValue && Vector3.Distance(cut.Value, chest) <= MaxCutDistance ? cut.Value : chest);
            mpb ??= new MaterialPropertyBlock();
            foreach (var r in enemy.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || !r.enabled) continue;
                var src = r.sharedMaterial;
                d.hadBlock.Add(r.HasPropertyBlock());
                r.GetPropertyBlock(mpb); // keeps the death tint if one was applied
                if (src != null)
                {
                    var tex = src.HasProperty(BaseMapId) ? src.GetTexture(BaseMapId) : null;
                    if (tex != null) mpb.SetTexture(BaseMapId, tex); // SetTexture(null) throws (untextured enemies, e.g. drones)
                    if (src.HasProperty(BaseColorId) && !mpb.HasColor(BaseColorId)) mpb.SetColor(BaseColorId, src.GetColor(BaseColorId));
                }
                if (reverse) mpb.SetColor(EdgeColorId, SectorText.Color(RunState.CurrentSector) * SpawnEdgeGlow); // the material's own hot pink read as a broken shader
                mpb.SetFloat(DissolveId, reverse ? 1f : 0f);
                mpb.SetVector(CutId, reverse ? Vector4.zero : d.CutPoint); // zeroed on spawn: a raised body still carries its death block
                r.SetPropertyBlock(mpb);
                var slots = r.sharedMaterials;
                d.originals.Add((Material[])slots.Clone());
                d.shadowModes.Add(r.shadowCastingMode);
                for (int i = 0; i < slots.Length; i++) slots[i] = dissolve;
                r.sharedMaterials = slots;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                d.renderers.Add(r);
            }
            if (d.renderers.Count == 0) Destroy(d);
        }

        /// <summary>N4: the pieces of <paramref name="instead"/> take over from the body, which stays hidden until a raise.</summary>
        public static void HideBehind(GameObject enemy, GameObject instead)
        {
            var d = enemy.GetComponent<DeathDissolve>();
            if (d == null || d.reverse) return;
            d.pieces = instead;
            foreach (var r in d.renderers) if (r != null) r.enabled = false;
            d.enabled = false;
        }

        private void RestoreOriginals()
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].sharedMaterials = originals[i];
                renderers[i].shadowCastingMode = shadowModes[i];
                if (!hadBlock[i]) renderers[i].SetPropertyBlock(null);
                if (!reverse) renderers[i].enabled = true;
            }
        }

        internal bool IsReverse => reverse;

        private void Update()
        {
            t += reverse ? Time.unscaledDeltaTime : Time.deltaTime; // spawn fade ignores slow-mo so enemies are never left half-clipped
            float p = reverse ? 1f - Mathf.Clamp01(t / SpawnDuration) : Progress(t);
            Vector4 cut = reverse ? Vector4.zero : CutPoint;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(DissolveId, p);
                mpb.SetVector(CutId, cut);
                r.SetPropertyBlock(mpb);
            }
            if (reverse && p <= 0f)
            {
                RestoreOriginals();
                Destroy(this);
            }
            else if (!reverse && p >= 1f)
            {
                foreach (var r in renderers) if (r != null) r.enabled = false;
                enabled = false;
            }
        }
    }
}
