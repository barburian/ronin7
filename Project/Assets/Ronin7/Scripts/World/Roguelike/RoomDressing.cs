using System.Collections.Generic;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.World
{
    /// <summary>
    /// N0-12: places a biome's props anew in every room, from the run seed (same seed = same rooms). Runs once, under the fade, when the
    /// baked shell's colliders exist: a ray finds the wall, so it fits every shell and skips open sides, alcoves and pillars.
    /// Free by construction: the middle, the three gate places on all walls but one, the hazard spots. Enemies walk around the props by their <see cref="Cover"/>.
    /// </summary>
    public static class RoomDressing
    {
        /// <summary>The gates of a wall end 4 m from its middle (three arches).</summary>
        internal const float GateEnd = 4f;
        internal const float HalfDepth = 0.45f;
        private const float PropGap = 1.7f, WallChance = 0.95f, SecondBigChance = 0.5f, SmallChance = 0.85f, SmallGap = 1.25f, HangChance = 0.6f, CoverChance = 0.5f;
        private static readonly RaycastHit[] Hits = new RaycastHit[8];

        /// <summary>Returns the root with everything placed.</summary>
        public static Transform Place(Transform arena, ArenaRoomLibrary.Biome biome, float half, bool fight, ref RunRng rng)
        {
            var root = new GameObject("Dressing").transform;
            root.SetParent(arena, false);
            Physics.SyncTransforms();
            var taken = new List<Vector3>();
            int big = Any(biome.eyeCatchers) ? rng.NextInt(biome.eyeCatchers.Length) : 0, busy = -1;

            // One busy wall first, east, south or west: the big piece in its middle and props beside it. The gates then rise on
            // another wall; north always stays free, they fall back to it.
            if (Any(biome.wallProps))
            {
                int w = 1 + rng.NextInt(3);
                for (int tries = 0; tries < 2 && !OnWall(arena, w, 0f, half, out _); tries++) w = w % 3 + 1; // not the open side or the alcove
                busy = w;
                bool placed = !Any(biome.eyeCatchers);
                for (int k = 0; k < 3; k++)
                {
                    float t = (k == 0 ? 0f : k == 1 ? 2.4f : -2.4f) + (rng.NextFloat() - 0.5f) * 0.8f;
                    if (!OnWall(arena, w, t, half, out Pose at)) continue;
                    Add(placed ? One(biome.wallProps, ref rng) : biome.eyeCatchers[big], at, 0f);
                    placed = true;
                }
            }

            float end = half - 1.2f;
            int perEnd = end - GateEnd > 4f ? 2 : 1;
            int second = Any(biome.eyeCatchers) && rng.Chance(SecondBigChance) ? rng.NextInt(4) : -1; // the corner with another big one
            int corners = rng.NextInt(16); // which of its two walls each corner's prop stands on: one prop per corner, two would fence an enemy in
            for (int w = 0; w < 4; w++)
                for (int k = 0; k < 2 * perEnd; k++)
                {
                    float from = GateEnd + 0.8f, step = (end - from) / perEnd;
                    float t = (from + step * (k / 2 + rng.NextFloat())) * (k % 2 == 0 ? 1f : -1f); // + = the corner this wall shares with the next one, clockwise
                    bool plus = k % 2 == 0, mine = k / 2 < perEnd - 1 || (corners >> (plus ? w : (w + 3) % 4) & 1) == (plus ? 0 : 1);
                    bool stand = rng.Chance(WallChance) && mine, hang = rng.Chance(HangChance);
                    float turn = (rng.NextFloat() - 0.5f) * 16f;
                    bool two = k / 2 == perEnd - 1 && (plus ? w : (w + 3) % 4) == second;
                    Pose at;
                    if (stand && Any(biome.wallProps))
                    {
                        GameObject prop = two ? biome.eyeCatchers[(big + 1) % biome.eyeCatchers.Length] : One(biome.wallProps, ref rng);
                        float beside = GateEnd + 0.1f + (prop.TryGetComponent(out BoxCollider box) ? box.size.x * 0.5f : 0f); // a wide one must not reach into a gate's place
                        if (OnWall(arena, w, Mathf.Sign(t) * Mathf.Max(Mathf.Abs(t), beside), half, out at)) Add(prop, at, two ? 0f : turn);
                    }
                    if (hang && Any(biome.hangingProps) && UnderRoof(arena, w, t, half, out at)) Add(One(biome.hangingProps, ref rng), at, turn * 4f, 0f);
                }

            // Odds and ends at the foot of the walls: in the corners, and between the props of the busy wall. No collider and no Cover, so they
            // stay off the gates' places on the other walls.
            if (Any(biome.smallProps))
                for (int w = 0; w < 4; w++)
                    for (float t = 1.2f - end; t < end - 1f; t += 1.2f)
                    {
                        float x = t + (rng.NextFloat() - 0.5f) * 0.6f;
                        if (!rng.Chance(SmallChance) || (w != busy && Mathf.Abs(x) < GateEnd + 0.4f)) continue;
                        if (OnWall(arena, w, x, half, out Pose at, 0.3f)) Add(One(biome.smallProps, ref rng), at, (rng.NextFloat() - 0.5f) * 20f, SmallGap);
                    }

            // A low piece to fight around, where the shell has none: beside an axis, off the hazard spots (as RoomShellBuilder.CoverSpots).
            if (fight && half < 9f && Any(biome.coverProps) && !HasLowCover() && rng.Chance(CoverChance))
            {
                Vector3 p = Quaternion.Euler(0f, new[] { 0f, 90f, 270f }[rng.NextInt(3)], 0f) * new Vector3((rng.NextFloat() - 0.5f) * 1.6f, 0f, 3.85f);
                Add(One(biome.coverProps, ref rng), new Pose(p, Quaternion.LookRotation(p)), rng.NextFloat() * 30f - 15f);
            }
            return root;

            void Add(GameObject prefab, Pose at, float turn, float gap = PropGap)
            {
                if (gap > 0f)
                {
                    foreach (Vector3 o in taken) if ((o - at.position).sqrMagnitude < gap * gap) return;
                    taken.Add(at.position);
                }
                Object.Instantiate(prefab, root, false).transform.SetLocalPositionAndRotation(at.position, at.rotation * Quaternion.Euler(0f, turn, 0f));
            }
        }

        private static GameObject One(GameObject[] set, ref RunRng r) => set[r.NextInt(set.Length)];

        private static bool Any(GameObject[] set) => set != null && set.Length > 0;

        private static bool HasLowCover()
        {
            foreach (Cover c in Cover.Active) if (new Vector2(c.transform.position.x, c.transform.position.z).magnitude < 5f) return true;
            return false;
        }

        /// <summary>Where a prop stands with its back to wall <paramref name="w"/> (quarter turns from north), <paramref name="t"/> m along it.
        /// False at an open side, an alcove, a pillar or anything else in the way.</summary>
        private static bool OnWall(Transform arena, int w, float t, float half, out Pose at, float halfWidth = 0.7f)
        {
            Quaternion turn = Quaternion.Euler(0f, 90f * w, 0f);
            Vector3 origin = turn * new Vector3(t, 1.6f, half - 3.4f), dir = turn * Vector3.forward;
            at = default;
            int n = Physics.RaycastNonAlloc(arena.TransformPoint(origin), arena.TransformDirection(dir), Hits, 4.2f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < n; i++)
                if (Hits[i].distance < best && !Hits[i].collider.name.StartsWith("Bound_")) { best = Hits[i].distance; normal = Hits[i].normal; }
            float slant = -Vector3.Dot(normal, dir); // 1 = straight wall, 0.7 = the silo's corner
            if (slant < 0.6f || (slant > 0.8f && slant < 0.99f) || (slant > 0.99f && Mathf.Abs(best - 3.4f) > 0.2f)) return false; // the Garden's hedges have slanted ends
            if (slant > 0.99f) best = 3.4f; // the Garden's hedges stand 10 cm further in: every prop behind the line enemies are held to
            Vector3 p = origin + dir * best + normal * HalfDepth;
            p.y = 0f;
            at = new Pose(p, Quaternion.LookRotation(normal));
            // 1.5 m wide, from ankle to head height, a hand off the wall
            return !Physics.CheckBox(arena.TransformPoint(p + Vector3.up * 1.1f + normal * 0.12f), new Vector3(halfWidth, 0.9f, HalfDepth - 0.05f), arena.rotation * at.rotation, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>A point on the underside of the roof frame above the wall's foot; false where there is none.</summary>
        private static bool UnderRoof(Transform arena, int w, float t, float half, out Pose at)
        {
            Vector3 p = Quaternion.Euler(0f, 90f * w, 0f) * new Vector3(t, 3.6f, half - 0.95f);
            at = default;
            if (!Physics.Raycast(arena.TransformPoint(p), Vector3.up, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore)) return false;
            at = new Pose(p + Vector3.up * hit.distance, Quaternion.Euler(0f, 90f * w, 0f));
            return true;
        }
    }
}
