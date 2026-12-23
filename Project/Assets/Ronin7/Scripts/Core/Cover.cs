using System.Collections.Generic;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>A low solid piece on the combat floor. Enemies move by transform writes and never touch physics, so they
    /// walk around it with this maths instead; bolts stop on its colliders. World XZ, no allocations; a room without cover is untouched.</summary>
    public sealed class Cover : MonoBehaviour
    {
        public static readonly List<Cover> Active = new List<Cover>();
        private const float SteerGap = 0.15f; // the detour keeps this much off the push-out circle, so a walker never rubs along it

        // shortcut: every piece is a circle around its colliders, fine up to ~2 m long; a longer wall needs a box.
        [SerializeField] private float radius = 0.7f;
        public float Radius { get => radius; set => radius = value; }

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        /// <summary><paramref name="p"/> moved out of every piece, <paramref name="bodyRadius"/> clear of it. Height is kept.</summary>
        public static Vector3 PushOut(Vector3 p, float bodyRadius)
        {
            for (int i = 0; i < Active.Count; i++) p = PushOut(p, Active[i].transform.position, Active[i].radius + bodyRadius);
            return p;
        }

        /// <summary>Where to head from <paramref name="from"/> to reach <paramref name="to"/>: <paramref name="to"/> itself
        /// while the straight line is free, else a point along the shorter way round the first piece on it.</summary>
        public static Vector3 Way(Vector3 from, Vector3 to, float bodyRadius)
        {
            Vector3 way = to;
            float nearest = float.MaxValue;
            for (int i = 0; i < Active.Count; i++)
            {
                Vector3 c = Active[i].transform.position;
                float d = new Vector2(c.x - from.x, c.z - from.z).sqrMagnitude;
                if (d < nearest && Blocks(from, to, c, Active[i].radius + bodyRadius + SteerGap, out Vector3 round)) { nearest = d; way = round; }
            }
            return way;
        }

        /// <summary>True while a piece itself stands on the line: a strike from here would go through it.</summary>
        public static bool Between(Vector3 from, Vector3 to)
        {
            for (int i = 0; i < Active.Count; i++)
                if (Blocks(from, to, Active[i].transform.position, Active[i].radius, out _)) return true;
            return false;
        }

        /// <summary>Pure: out of one circle, radially (+X from its exact centre).</summary>
        public static Vector3 PushOut(Vector3 p, Vector3 centre, float r)
        {
            float x = p.x - centre.x, z = p.z - centre.z, d = Mathf.Sqrt(x * x + z * z);
            if (d >= r) return p;
            if (d < 1e-4f) { x = 1f; z = 0f; d = 1f; }
            return new Vector3(centre.x + x / d * r, p.y, centre.z + z / d * r);
        }

        /// <summary>Pure: true when the line crosses the circle between its ends; <paramref name="round"/> is then a point along the tangent.</summary>
        public static bool Blocks(Vector3 from, Vector3 to, Vector3 centre, float r, out Vector3 round)
        {
            round = to;
            Vector2 line = new Vector2(to.x - from.x, to.z - from.z), c = new Vector2(centre.x - from.x, centre.z - from.z);
            float walk = r; // the detour always clears the whole circle; with the shortened one below walkers rubbed along the piece
            r = Mathf.Min(r, new Vector2(to.x - centre.x, to.z - centre.z).magnitude - 0.05f); // a target hugging the piece is still reached
            float len = line.magnitude, d = c.magnitude;
            if (r <= 0f || len < 1e-4f || d < 1e-4f) return false;
            line /= len;
            float along = Vector2.Dot(c, line), side = line.x * c.y - line.y * c.x; // side > 0: the piece is left of the line, pass on its right
            if (along <= 0f || along >= len || Mathf.Abs(side) >= r) return false;
            float a = Mathf.Asin(Mathf.Min(1f, walk / d)) * (side > 0f ? -1f : 1f), cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            c /= d;
            round = new Vector3(from.x + (c.x * cos - c.y * sin) * len, to.y, from.z + (c.x * sin + c.y * cos) * len);
            return true;
        }
    }
}
