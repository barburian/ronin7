using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;
using Rules = Ronin7.Core.SectorMechanicRules;

namespace Ronin7.World
{
    /// <summary>The 13C mechanics (P13-13): bounty light. Same rules as the rest of the class.</summary>
    public partial class SectorHazards
    {
        // bounty: one marker that follows the lit enemy
        private const float BeamHeight = 1.6f, PaidSeconds = 0.8f; // tops out at 4.4 m, under the ceiling
        private Transform marker, column;
        private Renderer[] markerParts;
        private Health bounty;
        private bool marked, raging;
        private float bountyEnd, nextBounty = Rules.BountyStartDelay, paidAt = -1f;
        private RunRng bountyRng;

        internal Health BountyTarget => bounty;

        private void BuildBounty(RunRng rng)
        {
            bountyRng = rng;
            marker = new GameObject("BountyLight").transform;
            marker.SetParent(transform, false);
            column = new GameObject("Column").transform; // shrinks as the time runs out
            column.SetParent(marker, false);
            column.localPosition = Vector3.up * 2.8f;
            markerParts = new[]
            {
                Part(PrimitiveType.Cylinder, marker, Vector3.up * 0.014f, new Vector3(1.4f, 0.008f, 1.4f), Res("Bounty")),
                Part(PrimitiveType.Cube, marker, Vector3.up * 2.55f, Vector3.one * 0.2f, Res("Bounty")),
                Part(PrimitiveType.Cylinder, column, Vector3.up * 0.5f, new Vector3(0.12f, 0.5f, 0.12f), Res("Bounty")),
            };
            markerParts[1].transform.localRotation = Quaternion.Euler(45f, 0f, 35.26f); // stands on a corner
            marker.gameObject.SetActive(false);
        }

        private void TickBounty(float t, IReadOnlyList<Health> targets)
        {
            if (marked && (bounty == null || !bounty.IsAlive || !bounty.isActiveAndEnabled))
            {
                bool paid = paidAt >= 0f;
                UnmarkBounty();
                nextBounty = t + Rules.BountyGap;
                paidAt = paid ? t : -1f; // a white flash of the full column where it fell
                marker.gameObject.SetActive(paid);
            }
            if (!marked)
            {
                if (paidAt >= 0f && t >= paidAt + PaidSeconds) { paidAt = -1f; marker.gameObject.SetActive(false); }
                if (t >= nextBounty) LightNext(t, targets);
                if (!marked) return;
            }
            Vector3 at = transform.InverseTransformPoint(bounty.transform.position);
            marker.localPosition = new Vector3(at.x, 0f, at.z);
            if (raging) return;
            float left = Mathf.Clamp01((bountyEnd - t) / Rules.BountySeconds);
            column.localScale = new Vector3(1f, BeamHeight * left, 1f);
            if (left > 0f) return;
            raging = true;
            if (bounty.TryGetComponent(out Enemy e)) e.Enraged = true;
            TintMarker("BountyRage");
            column.gameObject.SetActive(false);
        }

        private void LightNext(float t, IReadOnlyList<Health> targets)
        {
            int start = targets.Count > 0 ? (int)(bountyRng.NextFloat() * targets.Count) : 0;
            for (int i = 0; i < targets.Count; i++)
            {
                Health hp = targets[(start + i) % targets.Count];
                if (hp == null || !hp.IsAlive || !hp.TryGetComponent(out Enemy e) || e.Submerged) continue;
                bounty = hp;
                marked = true;
                paidAt = -1f;
                bountyEnd = t + Rules.BountySeconds;
                hp.Damaged += OnBountyDamaged;
                TintMarker("Bounty");
                column.gameObject.SetActive(true);
                marker.gameObject.SetActive(true);
                return;
            }
        }

        /// <summary>Paid on the killing hit, not on EntityDied: that comes after the room clear when the lit enemy is the last
        /// one. A failsafe kill (KillSilently) raises no Damaged, so it never pays.</summary>
        private void OnBountyDamaged(DamageInfo info)
        {
            if (raging || paidAt >= 0f || bounty.Current > 0f) return;
            paidAt = lastT;
            RunState.AddShards(Rules.BountyShards);
            TintMarker("BountyPaid");
            column.localScale = new Vector3(1f, BeamHeight, 1f);
        }

        internal void UnmarkBounty()
        {
            if (!ReferenceEquals(bounty, null)) bounty.Damaged -= OnBountyDamaged;
            bounty = null;
            marked = raging = false;
        }

        private void TintMarker(string material)
        {
            foreach (Renderer r in markerParts) r.sharedMaterial = Res(material);
        }
    }
}
