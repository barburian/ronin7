using System.Collections.Generic;
using Ronin7.Combat;
using UnityEngine;

namespace Ronin7.Enemies
{
    /// <summary>
    /// One look per <see cref="BulletShape"/>, meshes made in code and shared by every pooled bolt. All of them draw with the one
    /// BoltOrb material: the vertex colour's alpha picks how a part is shaded and UV0/UV1 carry its halo corner and spin, so a new
    /// shape is never a new material. Mesh units: the bolt's scale is its hit diameter, so 0.5 = the hit radius.
    /// </summary>
    public static class BulletModels
    {
        public readonly struct Look
        {
            /// <summary>Trail start width (x hit radius) and life (s).</summary>
            public readonly float TrailWidth, TrailTime;
            /// <summary>Most the flight bends toward the player: degrees per second, and in total.</summary>
            public readonly float TurnRate, TurnMax;
            /// <summary>Seconds it stays stuck in cover or floor.</summary>
            public readonly float Stick;
            public Look(float trailWidth, float trailTime, float turnRate = 0f, float turnMax = 0f, float stick = 0f)
            { TrailWidth = trailWidth; TrailTime = trailTime; TurnRate = turnRate; TurnMax = turnMax; Stick = stick; }
        }

        public static Look LookFor(BulletShape shape) => shape switch
        {
            BulletShape.Arrow => new Look(0.4f, 0.12f, stick: 0.8f),
            BulletShape.Bolt => new Look(0.7f, 0.3f),
            BulletShape.Energy => new Look(1f, 0.1f),
            BulletShape.Charged => new Look(1.2f, 0.25f),
            BulletShape.Swirl => new Look(1.1f, 0.6f, turnRate: 12f, turnMax: 15f),
            BulletShape.Bone => new Look(1.1f, 0.6f, turnRate: 12f, turnMax: 15f), // flies like the staff's orb
            BulletShape.Grenade => new Look(0.35f, 0.35f),
            _ => new Look(1.7f, 0.2f),
        };

        // Shading modes, read by BoltOrb.shader from the vertex alpha. A mesh without colours reads as 1 = Orb.
        private const float Orb = 1f, Halo = 0.75f, Solid = 0.5f, Glow = 0.25f;

        /// <summary>From the arrow's middle (the hit point) back to its tail, in mesh units.</summary>
        internal const float ArrowLength = 3.4f;

        private static readonly Dictionary<BulletShape, Mesh> cache = new Dictionary<BulletShape, Mesh>();

        /// <summary>The shared mesh.</summary>
        public static Mesh MeshFor(BulletShape shape)
        {
            if (!cache.TryGetValue(shape, out Mesh m) || m == null) cache[shape] = m = Build(shape);
            return m;
        }

        /// <summary>From end to end of an <see cref="ArcMesh"/> along Z, in mesh units.</summary>
        public const float ArcLength = 1.046f;
        private static readonly Mesh[] arcs = new Mesh[3];

        /// <summary>One of the charged shot's sparks on its own, not turning.</summary>
        public static Mesh ArcMesh(int seed)
        {
            if (arcs[seed] != null) return arcs[seed];
            var b = new Builder();
            b.Paint(new Color(1.6f, 1.6f, 1.6f), Glow);
            b.Arc(seed);
            return arcs[seed] = b.ToMesh("Arc_" + seed);
        }

        private static Mesh Build(BulletShape shape)
        {
            var b = new Builder();
            Color steel = new Color(0.3f, 0.34f, 0.4f), dark = new Color(0.03f, 0.03f, 0.04f), wood = new Color(0.62f, 0.42f, 0.22f), feather = new Color(0.95f, 0.92f, 0.85f);
            switch (shape)
            {
                case BulletShape.Orb: // N0-3: the glow makes the drone's shot twice as big to the eye, not to the body
                    b.Paint(Color.white, Orb);
                    b.Ellipsoid(0.5f, 0.5f, 0f, 28);
                    b.Paint(Color.white, Halo);
                    b.Quad(1.1f);
                    break;
                case BulletShape.Arrow:
                    b.Paint(feather, Solid);
                    for (int i = 0; i < 3; i++) b.Vane(90f + i * 120f, -3.3f, -2.4f, 0.42f);
                    b.Paint(wood, Solid);
                    b.Lathe(6, (-ArrowLength, 0f), (-ArrowLength, 0.07f), (0f, 0.07f));
                    b.Paint(steel, Solid);
                    b.Lathe(4, (-0.12f, 0f), (-0.1f, 0.2f), (0.5f, 0f));
                    b.Paint(Color.white, Halo);
                    b.Quad(0.75f);
                    break;
                case BulletShape.Bolt:
                    b.Paint(dark * 2f, Solid);
                    b.Lathe(6, (-2.2f, 0f), (-2.2f, 0.24f), (-0.3f, 0.24f));
                    b.Paint(steel, Solid);
                    b.Vane(35f, -2.2f, -1.1f, 0.6f); b.Vane(145f, -2.2f, -1.1f, 0.6f);
                    b.Lathe(4, (-0.4f, 0f), (-0.4f, 0.45f), (0.5f, 0f));
                    b.Paint(Color.white, Halo);
                    b.Quad(0.9f);
                    break;
                case BulletShape.Energy:
                    b.Paint(Color.white, Orb);
                    b.Ellipsoid(0.32f, 1.5f, -1f);
                    b.Paint(Color.white, Halo);
                    b.Quad(0.8f);
                    break;
                case BulletShape.Charged:
                    b.Paint(Color.white, Orb);
                    b.Ellipsoid(0.4f, 0.55f, 0f);
                    b.Paint(new Color(1.6f, 1.6f, 1.6f), Glow);
                    for (int i = 0; i < 6; i++) { b.Spin(i % 2 == 0 ? 1.7f : -2.3f, i % 3 == 0 ? 1.1f : 0f, 0f); b.Arc(i); }
                    b.Spin(0f, 0f, 0f);
                    b.Paint(Color.white, Halo);
                    b.Quad(0.8f);
                    break;
                case BulletShape.Swirl:
                    b.Paint(Color.white, Orb);
                    b.Ellipsoid(0.22f, 0.22f, 0f);
                    b.Paint(new Color(1.3f, 1.3f, 1.3f), Glow);
                    b.Spin(0.9f, 0f, 0f);
                    for (int i = 0; i < 3; i++) b.Spiral(i * 120f);
                    b.Spin(0f, 0f, 0f);
                    b.Paint(Color.white, Halo);
                    b.Quad(0.6f);
                    break;
                case BulletShape.Bone: // a tumbling bone inside the glow
                    b.Spin(0.3f, 0.8f, 0f);
                    b.Paint(new Color(0.78f, 0.7f, 0.52f), Solid); // N0-5: shaded ivory with two knuckles per end; flat gold read as a blob
                    b.Ellipsoid(0.1f, 0.5f, 0f);
                    foreach (float end in new[] { -0.4f, 0.4f })
                        foreach (float side in new[] { -0.12f, 0.12f }) b.Ellipsoid(0.15f, 0.15f, end, 14, side);
                    b.Spin(0f, 0f, 0f);
                    b.Paint(Color.white, Halo);
                    b.Quad(0.6f);
                    break;
                case BulletShape.Grenade:
                    b.Spin(0f, 0.7f, 0f);
                    b.Paint(dark, Solid);
                    b.Ellipsoid(0.44f, 0.44f, 0f);
                    b.Paint(steel, Solid);
                    b.Lathe(8, (0.38f, 0f), (0.38f, 0.17f), (0.56f, 0.17f), (0.56f, 0f));
                    b.Paint(Color.white, Glow);
                    b.Lathe(16, (-0.05f, 0.43f), (-0.05f, 0.47f), (0.05f, 0.47f), (0.05f, 0.43f)); // two lit straps, one across the tumble, one along it
                    b.Strap(0.46f, 0.045f);
                    b.Spin(0f, 0.7f, 2f); // under 3 blinks a second (P6-02)
                    b.Paint(new Color(2.5f, 2.5f, 2.5f), Glow);
                    b.Lathe(6, (0.52f, 0f), (0.68f, 0.17f), (0.84f, 0f));
                    b.Spin(0f, 0f, 0f);
                    b.Paint(Color.white, Halo);
                    b.Quad(0.8f);
                    break;
            }
            return b.ToMesh("Bullet_" + shape);
        }

        /// <summary>Tiny mesh writer: +Z is the way it flies.</summary>
        private sealed class Builder
        {
            private readonly List<Vector3> pos = new List<Vector3>(), nor = new List<Vector3>();
            private readonly List<Color> col = new List<Color>();
            private readonly List<Vector2> corner = new List<Vector2>();
            private readonly List<Vector3> spins = new List<Vector3>();
            private readonly List<int> tris = new List<int>();
            private Color paint;
            private Vector3 spin;

            public void Paint(Color rgb, float mode) => paint = new Color(rgb.r, rgb.g, rgb.b, mode);
            /// <summary>Turns per second round Z (roll) and X (tumble), and blinks per second.</summary>
            public void Spin(float roll, float tumble, float blink) => spin = new Vector3(roll, tumble, blink);

            private int Add(Vector3 p, Vector3 n, Vector2 c = default)
            {
                pos.Add(p); nor.Add(n); col.Add(paint); corner.Add(c); spins.Add(spin);
                return pos.Count - 1;
            }

            private void Tri(int a, int b, int c) { tris.Add(a); tris.Add(b); tris.Add(c); }

            /// <summary>Flat face, wound so it shows on the side <paramref name="n"/> points to.</summary>
            private void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), n) < 0f) (b, d) = (d, b);
                int i = Add(a, n); Add(b, n); Add(c, n); Add(d, n);
                Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3);
            }

            private void TwoSided(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                Face(a, b, c, d, n); Face(a, b, c, d, -n);
            }

            /// <summary>Flat-shaded ring stack round Z.</summary>
            public void Lathe(int sides, params (float z, float r)[] rings)
            {
                for (int k = 0; k + 1 < rings.Length; k++)
                    for (int s = 0; s < sides; s++)
                    {
                        float a = s * 360f / sides, e = (s + 1) * 360f / sides, mid = (a + e) * 0.5f;
                        var (z0, r0) = rings[k];
                        var (z1, r1) = rings[k + 1];
                        Vector3 n = (Polar(mid, z1 - z0) + Vector3.forward * (r0 - r1)).normalized;
                        Face(Polar(a, r0, z0), Polar(e, r0, z0), Polar(e, r1, z1), Polar(a, r1, z1), n);
                    }
            }

            public void Ellipsoid(float r, float halfLength, float z, int sides = 14, float x = 0f)
            {
                const int Rings = 10;
                int start = pos.Count;
                for (int k = 0; k <= Rings; k++)
                    for (int s = 0; s <= sides; s++)
                    {
                        float v = Mathf.PI * k / Rings;
                        Vector3 u = Polar(s * 360f / sides, Mathf.Sin(v), Mathf.Cos(v));
                        Add(new Vector3(x + u.x * r, u.y * r, z + u.z * halfLength), new Vector3(u.x / r, u.y / r, u.z / halfLength).normalized);
                    }
                for (int k = 0; k < Rings; k++)
                    for (int s = 0; s < sides; s++)
                    {
                        int i = start + k * (sides + 1) + s, j = i + sides + 1;
                        Tri(i, j, i + 1); Tri(i + 1, j, j + 1);
                    }
            }

            /// <summary>A band round X.</summary>
            public void Strap(float r, float half)
            {
                const int Steps = 20;
                Vector3 At(int k, float x) => new Vector3(x, Mathf.Sin(k * Mathf.PI * 2f / Steps) * r, Mathf.Cos(k * Mathf.PI * 2f / Steps) * r);
                for (int k = 0; k < Steps; k++)
                    Face(At(k, -half), At(k, half), At(k + 1, half), At(k + 1, -half), At(k, 0f) + At(k + 1, 0f));
            }

            /// <summary>One feather: swept back, seen from both sides.</summary>
            public void Vane(float angle, float back, float front, float height) =>
                TwoSided(Polar(angle, 0.05f, back), Polar(angle, height, back - 0.1f), Polar(angle, height, front - 0.35f), Polar(angle, 0.05f, front));

            /// <summary>Jagged spark over the charged orb, from pole to pole.</summary>
            public void Arc(int seed)
            {
                var rng = new System.Random(seed + 7);
                const int Steps = 7;
                float turn = seed * 60f;
                Vector3 Point(int k, float width)
                {
                    float v = Mathf.PI * (0.1f + 0.8f * k / Steps);
                    return Polar(turn + width, 0.5f * Mathf.Sin(v), 0.55f * Mathf.Cos(v));
                }
                Vector3 a = Point(0, -2f), b = Point(0, 2f);
                for (int k = 1; k <= Steps; k++)
                {
                    turn += (float)(rng.NextDouble() - 0.5) * 60f;
                    Vector3 c = Point(k, 4f), d = Point(k, -4f);
                    TwoSided(a, b, c, d);
                    a = d; b = c;
                }
            }

            /// <summary>One arm of the staff orb: winds out from the core and trails behind it.</summary>
            public void Spiral(float angle)
            {
                const int Steps = 14;
                Vector3 In(float t) => Polar(angle + 260f * t, 0.16f + 0.3f * t, 0.1f - 0.9f * t * t);
                Vector3 Out(float t) => Polar(angle + 260f * t, 0.16f + 0.3f * t + 0.11f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t + 0.15f)), 0.1f - 0.9f * t * t);
                for (int k = 0; k < Steps; k++)
                    TwoSided(In(k / (float)Steps), Out(k / (float)Steps), Out((k + 1f) / Steps), In((k + 1f) / Steps));
            }

            /// <summary>Soft glow that always faces the camera (the shader spreads the corners).</summary>
            public void Quad(float radius)
            {
                int i = Add(Vector3.zero, Vector3.forward, new Vector2(-radius, -radius));
                Add(Vector3.zero, Vector3.forward, new Vector2(-radius, radius));
                Add(Vector3.zero, Vector3.forward, new Vector2(radius, radius));
                Add(Vector3.zero, Vector3.forward, new Vector2(radius, -radius));
                Tri(i, i + 1, i + 2); Tri(i, i + 2, i + 3);
            }

            private static Vector3 Polar(float degrees, float r, float z = 0f) =>
                new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad) * r, Mathf.Sin(degrees * Mathf.Deg2Rad) * r, z);

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                m.SetVertices(pos);
                m.SetNormals(nor);
                m.SetColors(col);
                m.SetUVs(0, corner);
                m.SetUVs(1, spins);
                m.SetTriangles(tris, 0);
                Bounds b = m.bounds; // the shader spins parts and spreads the halo past the written corners
                float r = 0.85f;
                foreach (Vector3 p in pos) r = Mathf.Max(r, new Vector2(p.x, p.y).magnitude);
                b.Encapsulate(new Bounds(Vector3.zero, Vector3.one * (2f * r)));
                m.bounds = b;
                m.UploadMeshData(true);
                return m;
            }
        }
    }
}
