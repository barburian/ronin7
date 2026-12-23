using System.Collections.Generic;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>P13-04 (P7-05 leftover): where the exit arches stand, and which way an opaque head-height panel can sit
    /// without covering one. World raises the arches and Flow places the panel, so the positions meet here.</summary>
    public static class ArchSightline
    {
        /// <summary>World positions of the raised arches.</summary>
        public static readonly List<Vector3> Arches = new List<Vector3>(3);

        /// <summary>World direction the arch row runs along (set with <see cref="Arches"/>).</summary>
        public static Vector3 Row = Vector3.right;

        /// <summary>Half the arch label's width: the widest part of an arch.</summary>
        public const float ArchHalfWidth = 1.4f;
        public const float MarginDeg = 8f;

        /// <summary>Flat direction from <paramref name="head"/> just right of the whole arch row, clear of it by
        /// <see cref="MarginDeg"/> for a panel of half-width <paramref name="panelHalfAngle"/> degrees.
        /// <paramref name="fallback"/> when there are no arches.</summary>
        public static Vector3 ClearDirection(Vector3 head, IReadOnlyList<Vector3> arches, Vector3 row, float panelHalfAngle, Vector3 fallback)
        {
            if (arches.Count == 0) return fallback;
            Vector3 centre = Vector3.zero;
            for (int i = 0; i < arches.Count; i++) centre += arches[i];
            Vector3 toCentre = Vector3.ProjectOnPlane(centre / arches.Count - head, Vector3.up);
            if (toCentre.sqrMagnitude < 1e-4f) return fallback;

            float right = -180f;
            for (int i = 0; i < arches.Count; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 edge = arches[i] + row * (side * ArchHalfWidth) - head;
                    right = Mathf.Max(right, Vector3.SignedAngle(toCentre, Vector3.ProjectOnPlane(edge, Vector3.up), Vector3.up));
                }
            return Quaternion.AngleAxis(right + panelHalfAngle + MarginDeg, Vector3.up) * toCentre.normalized;
        }
    }
}
