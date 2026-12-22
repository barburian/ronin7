using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;
using Rules = Ronin7.Core.SectorMechanicRules;

namespace Ronin7.World
{
    /// <summary>The 13C mechanics (P13-13): bounty light, charged tide, molten cracks. Same rules as the rest of the class.</summary>
    public partial class SectorHazards
    {
        // bounty: one marker that follows the lit enemy
        private const float BeamHeight = 1.25f, PaidSeconds = 0.8f; // from over the tallest enemy (2.7 m) to 4.35 m, under the ceiling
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
            column.localPosition = Vector3.up * 3.1f;
            markerParts = new[]
            {
                Part(PrimitiveType.Cylinder, marker, Vector3.up * 0.014f, new Vector3(1.4f, 0.008f, 1.4f), Res("Bounty")),
                Part(PrimitiveType.Cube, marker, Vector3.up * 2.9f, Vector3.one * 0.2f, Res("Bounty")),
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

        // tide: one set of parts, moved to the half whose turn it is
        private const int Arcs = 6;
        private GameObject tide, tideStripes, tideWater;
        private Transform[] arcs;
        private VentPhase tidePhase;
        private int shocksDone;

        private void BuildTide()
        {
            tide = Group("Tide", transform);
            tideStripes = Group("Stripes", tide.transform);
            tideWater = Group("Water", tide.transform);
            float w = halfExtent, l = halfExtent * 2f;
            for (int s = -1; s <= 1; s += 2) // the border stays up through the flood: the edge of the safe half is always clear
            {
                Part(PrimitiveType.Cube, tide.transform, new Vector3(s * (w * 0.5f - 0.1f), 0.022f, 0f), new Vector3(0.2f, 0.01f, l), Res("TideWarn"));
                Part(PrimitiveType.Cube, tide.transform, new Vector3(0f, 0.022f, s * (halfExtent - 0.4f)), new Vector3(w, 0.01f, 0.2f), Res("TideWarn"));
            }
            for (int i = 0; i < 6; i++)
                Part(PrimitiveType.Cube, tideStripes.transform, new Vector3(0f, 0.02f, ((i + 0.5f) / 6f - 0.5f) * l), new Vector3(w * 0.8f, 0.01f, 0.25f), Res("TideWarn"))
                    .transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
            Part(PrimitiveType.Cube, tideWater.transform, Vector3.up * 0.012f, new Vector3(w, 0.008f, l), Res("Tide")); // thin: telegraph rings stay visible over it
            arcs = new Transform[Arcs];
            for (int i = 0; i < Arcs; i++)
                arcs[i] = Part(PrimitiveType.Cube, tideWater.transform, Vector3.zero, new Vector3(2.2f, 0.01f, 0.12f), Res("TideArc")).transform;
            tide.SetActive(false);
        }

        private void TickTide(float t, Vector3 head, IReadOnlyList<Health> targets)
        {
            VentPhase phase = Rules.Tide(t, out int cycle, out int shock);
            float side = (cycle & 1) == 0 ? -1f : 1f;
            if (phase != tidePhase)
            {
                tidePhase = phase;
                shocksDone = 0;
                tide.transform.localPosition = new Vector3(side * halfExtent * 0.5f, 0f, 0f);
                tide.SetActive(phase != VentPhase.Idle);
                tideStripes.SetActive(phase == VentPhase.Warn);
                tideWater.SetActive(phase == VentPhase.Burst);
                if (phase == VentPhase.Burst) MoveArcs(0);
            }
            if (shock <= shocksDone) return;
            shocksDone = shock; // a long frame costs one shock, never several
            MoveArcs(shock);
            for (int h = targets.Count - 1; h >= 0; h--) // backwards: ApplyDamage may disable a Health
                if (h < targets.Count && Body(targets[h], head, out Vector3 at) && at.x * side > 0f) Damage(targets[h], Rules.TideDamage);
        }

        /// <summary>The arcs jump once per shock (1 Hz): a beat to read, not a strobe.</summary>
        private void MoveArcs(int step)
        {
            for (int i = 0; i < Arcs; i++)
            {
                float a = step * 2.4f + i * 1.7f;
                arcs[i].localPosition = new Vector3(Mathf.Sin(a) * halfExtent * 0.3f, 0.02f, ((i + 0.5f) / Arcs - 0.5f) * halfExtent * 1.8f);
                arcs[i].localRotation = Quaternion.Euler(0f, a * 57f, 0f);
            }
        }

        // molten: a pool of MoltenCap plates, used in order; they never cool
        private Renderer[] slabs;
        private Renderer[][] veins;
        private int grid, livePlates, hotPlates;
        private ulong kept, solid, taken, lava;
        private float nextWave = Rules.MoltenStartDelay, nextBurn;
        private float[] plateHot;
        private int[] plateCell;
        private RunRng moltenRng;

        internal ulong LavaPlates => lava;
        internal ulong CrackedPlates => taken & ~lava;

        private float PlateSize => 2f * halfExtent / grid;

        private Vector3 PlateCentre(int cell) =>
            new((cell % grid + 0.5f) * PlateSize - halfExtent, 0f, (cell / grid + 0.5f) * PlateSize - halfExtent);

        private void BuildMolten(RunRng rng)
        {
            moltenRng = rng;
            grid = Rules.MoltenGrid(halfExtent);
            kept = Rules.MoltenKept(grid, halfExtent);
            int cap = Rules.MoltenCap(grid);
            slabs = new Renderer[cap];
            veins = new Renderer[cap][];
            plateHot = new float[cap];
            plateCell = new int[cap];
            float size = PlateSize;
            for (int i = 0; i < cap; i++)
            {
                slabs[i] = Part(PrimitiveType.Cube, transform, Vector3.zero, new Vector3(size * 0.96f, 0.012f, size * 0.96f), Res("LavaCrust"));
                veins[i] = new Renderer[3];
                for (int v = 0; v < 3; v++) // three cracks from one point off the middle, in plate units
                {
                    Quaternion yaw = Quaternion.Euler(0f, 25f + v * 125f, 0f);
                    veins[i][v] = Part(PrimitiveType.Cube, slabs[i].transform, new Vector3(0.05f, 0.6f, -0.04f) + yaw * new Vector3(0f, 0f, 0.2f),
                        new Vector3(0.08f, 0.6f, 0.44f), Res("LavaWarn"));
                    veins[i][v].transform.localRotation = yaw;
                }
                slabs[i].gameObject.SetActive(false);
            }
        }

        private void TickMolten(float t, Vector3 head, IReadOnlyList<Health> targets)
        {
            if (t >= nextWave && livePlates < slabs.Length)
            {
                if (livePlates == 0) solid = SolidPlates(); // not in Build: the room shell loads a frame later
                nextWave = t + Rules.MoltenInterval;
                for (int i = 0; i < Rules.MoltenPerWave && livePlates < slabs.Length; i++) CrackPlate(t);
            }
            for (; hotPlates < livePlates && t >= plateHot[hotPlates]; hotPlates++) // oldest first
            {
                lava |= 1UL << plateCell[hotPlates];
                slabs[hotPlates].sharedMaterial = Res("Lava");
                foreach (Renderer r in veins[hotPlates]) // the cracks become dark crust floating on the lava
                {
                    r.sharedMaterial = Res("LavaCrust");
                    r.transform.localScale = new Vector3(0.24f, 0.6f, 0.3f);
                }
            }
            if (t < nextBurn) return;
            nextBurn = t + Rules.MoltenTick;
            for (int h = targets.Count - 1; h >= 0; h--) // backwards: ApplyDamage may disable a Health
                if (h < targets.Count && Body(targets[h], head, out Vector3 at) && OnLava(at)) Damage(targets[h], Rules.MoltenDamage);
        }

        private void CrackPlate(float t)
        {
            int cell = Rules.MoltenPick(kept, solid | taken, grid, ref moltenRng);
            if (cell < 0) return;
            taken |= 1UL << cell;
            plateCell[livePlates] = cell;
            plateHot[livePlates] = t + Rules.MoltenWarn;
            slabs[livePlates].transform.localPosition = PlateCentre(cell) + Vector3.up * 0.012f;
            slabs[livePlates].transform.localRotation = Quaternion.Euler(0f, (cell & 3) * 90f, 0f);
            slabs[livePlates].gameObject.SetActive(true);
            livePlates++;
        }

        private bool OnLava(Vector3 at)
        {
            int x = Mathf.FloorToInt((at.x + halfExtent) / PlateSize), z = Mathf.FloorToInt((at.z + halfExtent) / PlateSize);
            return x >= 0 && z >= 0 && x < grid && z < grid && (lava >> (z * grid + x) & 1) != 0;
        }

        /// <summary>Plates with a solid prop on them: the player cannot cross those, so they count as closed floor.</summary>
        private ulong SolidPlates()
        {
            ulong mask = 0;
            float inset = PlateSize * 0.5f - 0.35f; // clear of the walls
            for (int i = 0; i < grid * grid; i++)
                foreach (Collider c in Physics.OverlapBox(transform.TransformPoint(PlateCentre(i) + Vector3.up * 0.8f),
                             new Vector3(inset, 0.5f, inset), transform.rotation, ~0, QueryTriggerInteraction.Ignore))
                    if (c.attachedRigidbody == null && c.GetComponentInParent<Health>() == null) { mask |= 1UL << i; break; }
            return mask;
        }

        /// <summary>A living player or enemy, and where it stands (arena-local; the player by the head).</summary>
        private bool Body(Health hp, Vector3 head, out Vector3 at)
        {
            at = head;
            if (hp == null || !hp.IsAlive) return false;
            if (hp.TryGetComponent(out CharacterController _)) return true;
            if (!hp.TryGetComponent(out Enemy _)) return false;
            at = transform.InverseTransformPoint(hp.transform.position);
            return true;
        }

        private static GameObject Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }
    }
}
