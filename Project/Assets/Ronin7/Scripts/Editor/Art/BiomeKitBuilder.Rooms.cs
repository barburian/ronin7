using System;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Editor.Art
{
    /// <summary>N0-14 pieces only the room layouts 4 and 5 use, and the N0-12 dressing that is placed anew in every room.</summary>
    public static partial class BiomeKitBuilder
    {
        /// <summary>Layouts 4 and 5. The silo's girders are Rust's gantry, which only Rust's own kit has.</summary>
        public static KitPiece[] RoomPieces(BiomeKit kit) => kit == Rust ? NewPieces(kit) : System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Append(NewPieces(kit),
            new KitPiece { Name = "Gantry_Beam", Size = V(4, 0.6f, 0.4f), MaxTris = 200, Build = GantryBeam }));

        private static KitPiece[] NewPieces(BiomeKit kit) => new[]
        {
            new KitPiece { Name = "Rail", Size = V(4, 1.95f, 0.25f), MaxTris = 300, Build = m =>
            {
                m.Box(V(-2, -0.8f, -0.25f), V(2, 0.14f, 0), KitSlot.Trim, BulkTile);                       // kerb and the slab edge below it
                m.Box(V(-2, 1.05f, -0.17f), V(2, 1.15f, -0.07f), KitSlot.Trim, BulkTile);
                m.Box(V(-2, 0.58f, -0.145f), V(2, 0.64f, -0.095f), KitSlot.Trim, BulkTile);
                foreach (float x in new[] { -1.97f, -0.67f, 0.67f, 1.97f })
                    m.Box(V(Mathf.Max(-2, x - 0.04f), 0.14f, -0.16f), V(Mathf.Min(2, x + 0.04f), 1.05f, -0.08f), KitSlot.Trim, BulkTile);
            } },
            new KitPiece { Name = "PitFloor", Size = V(4, 0.3f, 5), MaxTris = 600, Build = m => // dark crust plates drifting on the glow
            {
                m.Box(V(-2, -0.3f, -2.5f), V(2, -0.2f, 2.5f), KitSlot.Flow, new Vector2(4, 5));
                var rng = new System.Random(7);
                float z = -2.5f;
                foreach (float dz in new[] { 1.1f, 1.45f, 0.95f, 1.5f })
                {
                    float x = -2;
                    while (x < 1.99f)
                    {
                        float dx = Mathf.Min(0.7f + 0.9f * (float)rng.NextDouble(), 2 - x);
                        if (2 - x - dx < 0.5f) dx = 2 - x;
                        float g = 0.03f + 0.05f * (float)rng.NextDouble(), top = -0.12f * (float)rng.NextDouble();
                        m.Box(V(x + g, -0.25f, z + g), V(x + dx - g, x < -1.9f && dz == 1.1f ? 0 : top, z + dz - g), KitSlot.Floor, FloorTile);
                        x += dx;
                    }
                    z += dz;
                }
            } },
            new KitPiece { Name = "Walkway", Size = V(4, 1.45f, 1.2f), MaxTris = 300, Build = m => // on a wall top: deck, brackets, railing
            {
                m.Box(V(-2, -0.12f, 0.1f), V(2, 0, 1.3f), KitSlot.Floor, FloorTile);
                m.Box(V(-2, 0.9f, 1.22f), V(2, 0.98f, 1.3f), KitSlot.Trim, BulkTile);
                m.Box(V(-2, 0.46f, 1.24f), V(2, 0.51f, 1.28f), KitSlot.Trim, BulkTile);
                foreach (float x in new[] { -1.96f, 0f, 1.96f })
                {
                    m.Box(V(x - 0.04f, 0, 1.22f), V(x + 0.04f, 0.9f, 1.3f), KitSlot.Trim, BulkTile);
                    m.Box(V(x - 0.04f, -0.47f, 0.1f), V(x + 0.04f, -0.12f, 0.6f), KitSlot.Trim, BulkTile);
                }
            } },
            new KitPiece { Name = "Fall", Size = V(1.7f, 6.9f, 1.05f), MaxTris = 300, Build = m => // the flow pours from a spout down the far wall; back at z = 0
            {
                var tile = new Vector2(1.24f, 6.6f);
                m.Box(V(-0.85f, 6.35f, 0), V(0.85f, 6.5f, 0.9f), KitSlot.Trim, BulkTile);
                foreach (float x in new[] { -0.85f, 0.7f }) m.Box(V(x, 6.5f, 0), V(x + 0.15f, 6.9f, 0.9f), KitSlot.Trim, BulkTile);
                m.Box(V(-0.7f, 6.5f, 0), V(0.7f, 6.66f, 0.95f), KitSlot.Flow, tile);
                m.Box(V(-0.62f, 0, 0.9f), V(0.62f, 6.62f, 1.02f), KitSlot.Flow, tile);
                m.Box(V(-0.3f, 0, 1.02f), V(0.22f, 6.6f, 1.05f), KitSlot.Flow, tile, new Vector2(0.4f, 0.3f));
            } },
            new KitPiece { Name = "Centre", Size = kit == Rust ? V(2.6f, 3.9f, 2.6f) : Measure(Sharp(m => KitCentre(kit, m))), MaxTris = 4000, Build = m => { m.Fine = kit != Rust; if (kit == Rust) Ladle(m); else KitCentre(kit, m); } },
        };

        /// <summary>Rust: a foundry ladle on two hangers, molten metal at the rim and glowing seams low on its sides. Pivot = bottom centre.</summary>
        private static void Ladle(KitMesh m)
        {
            var t = KitSlot.Trim;
            m.Prism(Chamfered(0.75f, 0.3f), 0, 0.12f, t, 3);
            m.Prism(Chamfered(0.95f, 0.38f), 0.12f, 0.3f, KitSlot.Floor, 2);
            m.Prism(Chamfered(0.97f, 0.39f), 0.3f, 0.36f, KitSlot.Neon, 2);
            m.Prism(Chamfered(1.05f, 0.42f), 0.36f, 1.5f, t, 3);
            foreach (float y in new[] { 0.7f, 1.2f }) m.Prism(Chamfered(1.12f, 0.45f), y, y + 0.1f, KitSlot.Floor, 2);
            m.Prism(Chamfered(1.18f, 0.47f), 1.5f, 1.62f, t, 3);
            m.Prism(Chamfered(1f, 0.4f), 1.62f, 1.66f, KitSlot.Flow, 2);
            foreach (float x in new[] { -1f, 1f })
            {
                m.Box(V(x < 0 ? -1.3f : 1.05f, 0.85f, -0.15f), V(x < 0 ? -1.05f : 1.3f, 1.15f, 0.15f), t, BulkTile); // trunnion
                m.Box(V(x * 1.22f - 0.06f, 1.15f, -0.06f), V(x * 1.22f + 0.06f, 3.1f, 0.06f), t, BulkTile);
            }
            m.Box(V(-1.3f, 3.1f, -0.15f), V(1.3f, 3.35f, 0.15f), t, BulkTile);
            m.Box(V(-0.2f, 3.35f, -0.85f), V(0.2f, 3.6f, 0.85f), t, BulkTile);
            foreach (float z in new[] { -0.7f, 0.7f }) m.Box(V(-0.12f, 3.6f, z - 0.12f), V(0.12f, 3.9f, z + 0.12f), t, BulkTile);
            m.Box(V(-0.02f, 3.4f, -1.3f), V(0.02f, 3.44f, 1.3f), t, BulkTile); // stay rod
        }

        /// <summary>N0-12. Wall = stands on the floor against a wall (0.9 m deep, front +Z). Eye = the rare big one. Hang = from the roof frame down.</summary>
        public static KitPiece[] DressingPieces(BiomeKit kit) => KitDressing(kit);

        private static KitPiece Dress(string name, Vector3 size, Action<KitMesh> build) => new KitPiece { Name = name, Size = size, MaxTris = 2600, Build = m => { m.Fine = true; build(m); } };

        private static void Drum(KitMesh m, float x, float y, float z, float r, float h, KitSlot s, float tilt = 0)
        {
            var keep = m.Xf;
            m.Xf = keep * Matrix4x4.TRS(V(x, y, z), Quaternion.Euler(0, x * 70, tilt), Vector3.one);
            m.Prism(Chamfered(r, r * 0.55f), 0.03f, h - 0.03f, s, 2);
            foreach (float b in new[] { 0f, h * 0.33f, h * 0.66f, h - 0.05f }) m.Prism(Chamfered(r + 0.02f, r * 0.57f), b, b + 0.05f, KitSlot.Trim, 2);
            m.Xf = keep;
        }

        private static readonly KitPiece[] RustDressing =
        {
            Dress("Wall_Barrels", V(1.24f, 1.72f, 0.92f), m =>
            {
                Drum(m, -0.36f, 0, -0.1f, 0.27f, 0.88f, KitSlot.PaintA); Drum(m, 0.24f, 0, -0.16f, 0.27f, 0.88f, KitSlot.PaintB);
                Drum(m, 0.02f, 0, 0.17f, 0.25f, 0.8f, KitSlot.PaintA); Drum(m, -0.08f, 0.88f, -0.14f, 0.26f, 0.84f, KitSlot.PaintC);
            }),
            Dress("Wall_Crates", V(1.4f, 2.35f, 0.8f), m =>
            {
                void Crate(float x, float y, float z, float w, float h, float d, KitSlot paint)
                {
                    m.Box(V(x - w / 2 + 0.03f, y + 0.03f, z - d / 2 + 0.03f), V(x + w / 2 - 0.03f, y + h - 0.03f, z + d / 2 - 0.03f), paint, FloorTile);
                    foreach (float a in new[] { -1f, 1f }) foreach (float b in new[] { -1f, 1f })
                    {
                        m.Box(V(x + a * (w / 2 - 0.05f) - 0.05f, y, z + b * (d / 2 - 0.05f) - 0.05f), V(x + a * (w / 2 - 0.05f) + 0.05f, y + h, z + b * (d / 2 - 0.05f) + 0.05f), KitSlot.Trim, BulkTile);
                        m.Box(V(x - w / 2, y + (a > 0 ? h - 0.08f : 0), z + b * (d / 2 - 0.04f) - 0.04f), V(x + w / 2, y + (a > 0 ? h : 0.08f), z + b * (d / 2 - 0.04f) + 0.04f), KitSlot.Trim, BulkTile);
                    }
                }
                Crate(-0.25f, 0, -0.03f, 0.9f, 0.85f, 0.8f, KitSlot.PaintC); Crate(0.45f, 0, 0.05f, 0.5f, 0.5f, 0.6f, KitSlot.PaintA);
                Crate(-0.15f, 0.85f, -0.08f, 0.85f, 0.85f, 0.7f, KitSlot.PaintB); Crate(-0.25f, 1.7f, -0.1f, 0.6f, 0.65f, 0.6f, KitSlot.PaintA);
            }),
            Dress("Wall_Tank", V(1.3f, 3.3f, 0.9f), m => // a tall painted pressure tank on legs
            {
                m.Box(V(-0.65f, 0, -0.45f), V(0.65f, 0.06f, 0.45f), KitSlot.Floor, FloorTile);
                foreach (float x in new[] { -0.32f, 0.32f }) foreach (float z in new[] { -0.32f, 0.2f }) m.Box(V(x - 0.05f, 0, z - 0.05f), V(x + 0.05f, 0.5f, z + 0.05f), KitSlot.Trim, BulkTile);
                m.Xf = Matrix4x4.Translate(V(0, 0, -0.03f));
                m.Prism(Chamfered(0.4f, 0.2f), 0.42f, 2.75f, KitSlot.PaintA, 2); m.Prism(Chamfered(0.3f, 0.14f), 2.75f, 2.95f, KitSlot.PaintA, 2); m.Prism(Chamfered(0.12f, 0.05f), 2.95f, 3.3f, KitSlot.Trim, 2);
                m.Prism(Chamfered(0.405f, 0.202f), 1.5f, 1.85f, KitSlot.PaintB, 2);
                foreach (float y in new[] { 0.42f, 1.2f, 2.2f, 2.68f }) m.Prism(Chamfered(0.42f, 0.21f), y, y + 0.07f, KitSlot.Trim, 2);
                m.Xf = Matrix4x4.identity;
                m.Box(V(0.45f, 0, -0.3f), V(0.65f, 2.5f, -0.1f), KitSlot.PaintC, FloorTile); m.Box(V(0.2f, 2.4f, -0.28f), V(0.6f, 2.55f, -0.12f), KitSlot.PaintC, FloorTile);
            }),
            Dress("Wall_Sign", V(1.5f, 2.9f, 0.5f), m => // hazard board on two posts
            {
                foreach (float x in new[] { -0.6f, 0.6f }) { m.Box(V(x - 0.05f, 0, -0.1f), V(x + 0.05f, 2.9f, 0), KitSlot.Trim, BulkTile); m.Box(V(x - 0.15f, 0, -0.3f), V(x + 0.15f, 0.08f, 0.2f), KitSlot.Trim, BulkTile); }
                m.Box(V(-0.75f, 1.55f, 0), V(0.75f, 2.75f, 0.05f), KitSlot.PaintA, FloorTile);
                m.Box(V(-0.67f, 1.63f, 0.05f), V(0.67f, 2.67f, 0.06f), KitSlot.PaintB, FloorTile);
                foreach (float x in new[] { -0.42f, 0f, 0.42f }) { m.Xf = Matrix4x4.TRS(V(x, 2.15f, 0.06f), Quaternion.Euler(0, 0, -28), Vector3.one); m.Box(V(-0.07f, -0.42f, 0), V(0.07f, 0.42f, 0.02f), KitSlot.PaintA, FloorTile); }
                m.Xf = Matrix4x4.identity;
                m.Box(V(-0.6f, 0.9f, -0.08f), V(0.6f, 0.98f, -0.02f), KitSlot.Trim, BulkTile);
            }),
            Dress("Wall_Valves", V(1.5f, 3.4f, 0.7f), m =>
            {
                m.Box(V(-0.75f, 0, -0.42f), V(0.75f, 0.15f, 0.2f), KitSlot.Trim, BulkTile);
                foreach (var (x, r, h) in new[] { (-0.5f, 0.15f, 3.4f), (-0.1f, 0.1f, 2f), (0.4f, 0.19f, 3.4f) })
                {
                    m.Xf = Matrix4x4.Translate(V(x, 0, -0.2f));
                    m.Prism(Chamfered(r, r * 0.5f), 0.15f, h, x < -0.3f ? KitSlot.PaintC : x > 0 ? KitSlot.PaintB : KitSlot.PaintA, 2);
                    foreach (float y in new[] { 0.45f, 1.05f, h - 0.12f }) m.Prism(Chamfered(r + 0.04f, r * 0.6f), y, y + 0.08f, KitSlot.Floor, 2);
                    m.Xf = Matrix4x4.identity;
                }
                m.Box(V(-0.5f, 1.35f, -0.28f), V(0.4f, 1.49f, -0.14f), KitSlot.Trim, BulkTile);
                m.Xf = Matrix4x4.TRS(V(-0.1f, 0.95f, -0.12f), Quaternion.Euler(90, 0, 0), Vector3.one); // hand wheel on its stem
                m.Prism(Chamfered(0.22f, 0.1f), 0.22f, 0.27f, KitSlot.PaintB, 1); m.Prism(Chamfered(0.03f, 0.01f), 0, 0.4f, KitSlot.Trim, 1);
                m.Xf = Matrix4x4.identity;
                m.Box(V(0.28f, 1.12f, -0.05f), V(0.52f, 1.36f, 0), KitSlot.Trim, BulkTile); m.Box(V(0.32f, 1.16f, 0), V(0.48f, 1.2f, 0.01f), KitSlot.Neon, FloorTile); // gauge
            }),
            Dress("Wall_Scrap", V(1.5f, 1.19f, 0.8f), m =>
            {
                m.Box(V(-0.75f, 0, -0.45f), V(0.75f, 0.12f, 0.3f), KitSlot.Floor, FloorTile);
                var rng = new System.Random(3);
                for (int i = 0; i < 11; i++)
                {
                    float x = -0.45f + 0.09f * i, s = 0.16f + 0.14f * (float)rng.NextDouble(), h = 0.62f - Mathf.Abs(x) * 0.6f;
                    m.Xf = Matrix4x4.TRS(V(x, 0.12f + h * (float)rng.NextDouble(), -0.12f + 0.2f * ((float)rng.NextDouble() - 0.5f)), Quaternion.Euler(rng.Next(-35, 35), rng.Next(180), rng.Next(-35, 35)), Vector3.one);
                    m.Box(V(-s, -0.05f, -s * 0.7f), V(s, 0.05f, s * 0.7f), new[] { KitSlot.Trim, KitSlot.PaintA, KitSlot.Floor, KitSlot.PaintB, KitSlot.PaintC }[i % 5], BulkTile);
                }
                m.Xf = Matrix4x4.TRS(V(0.1f, 0.1f, -0.2f), Quaternion.Euler(-12, 0, 18), Vector3.one);
                m.Box(V(-0.05f, 0, -0.05f), V(0.05f, 1.05f, 0.05f), KitSlot.Trim, BulkTile);
                m.Xf = Matrix4x4.identity;
            }),
            Dress("Wall_Locker", V(1.24f, 2.05f, 0.76f), m =>
            {
                m.Box(V(-0.6f, 0, -0.45f), V(0.6f, 0.1f, 0.1f), KitSlot.Trim, BulkTile); m.Box(V(-0.6f, 1.95f, -0.45f), V(0.6f, 2.05f, 0.1f), KitSlot.Trim, BulkTile);
                m.Box(V(-0.6f, 0.1f, -0.45f), V(0.6f, 1.95f, -0.4f), KitSlot.Floor, FloorTile);
                foreach (float x in new[] { -0.6f, -0.03f, 0.54f }) m.Box(V(x, 0.1f, -0.4f), V(x + 0.06f, 1.95f, 0.1f), KitSlot.Trim, BulkTile);
                foreach (float y in new[] { 0.7f, 1.3f }) m.Box(V(-0.54f, y, -0.4f), V(-0.03f, y + 0.04f, 0.05f), KitSlot.Floor, FloorTile);
                Drum(m, -0.4f, 0.74f, -0.2f, 0.1f, 0.35f, KitSlot.PaintB); Drum(m, -0.18f, 0.74f, -0.2f, 0.08f, 0.28f, KitSlot.PaintA); Drum(m, -0.3f, 0.1f, -0.18f, 0.17f, 0.45f, KitSlot.PaintA);
                m.Box(V(0.03f, 0.1f, 0.05f), V(0.54f, 1.95f, 0.1f), KitSlot.PaintC, new Vector2(1.2f, 2.2f));      // closed door
                m.Xf = Matrix4x4.TRS(V(-0.6f, 0, 0.1f), Quaternion.Euler(0, -62, 0), Vector3.one);                // the other one hangs open
                m.Box(V(0, 0.1f, 0), V(0.22f, 1.95f, 0.04f), KitSlot.PaintC, new Vector2(1.2f, 2.2f));
                m.Xf = Matrix4x4.identity;
                m.Box(V(0.44f, 1.02f, 0.1f), V(0.48f, 1.12f, 0.115f), KitSlot.Neon, FloorTile);
            }),
            Dress("Eye_Furnace", V(1.9f, 3f, 0.95f), m =>
            {
                m.Box(V(-0.95f, 0, -0.45f), V(0.95f, 0.25f, 0.45f), KitSlot.Trim, BulkTile);
                m.Box(V(-0.85f, 0.25f, -0.45f), V(0.85f, 1.75f, 0.25f), KitSlot.PaintB, FloorTile);
                m.Box(V(-0.95f, 1.75f, -0.45f), V(0.95f, 1.95f, 0.35f), KitSlot.Floor, FloorTile);
                m.Box(V(-0.5f, 0.45f, 0.25f), V(0.5f, 1.2f, 0.27f), KitSlot.Flow, FloorTile);                      // the fire behind the grate
                foreach (float x in new[] { -0.5f, -0.3f, -0.1f, 0.1f, 0.3f, 0.5f }) m.Box(V(x - 0.035f, 0.4f, 0.27f), V(x + 0.035f, 1.25f, 0.34f), KitSlot.Trim, BulkTile);
                foreach (float y in new[] { 0.36f, 0.78f, 1.2f }) m.Box(V(-0.58f, y, 0.27f), V(0.58f, y + 0.09f, 0.36f), KitSlot.Trim, BulkTile);
                foreach (float x in new[] { -0.55f, 0.55f }) { m.Xf = Matrix4x4.Translate(V(x, 0, -0.15f)); m.Prism(Chamfered(0.2f, 0.1f), 1.95f, 3, KitSlot.Trim, 2); m.Prism(Chamfered(0.25f, 0.12f), 2.4f, 2.5f, KitSlot.Floor, 2); m.Xf = Matrix4x4.identity; }
                m.Box(V(0.65f, 0.25f, 0.25f), V(0.9f, 0.6f, 0.5f), KitSlot.Floor, FloorTile);
            }),
            Dress("Eye_Gear", V(2.26f, 2.25f, 0.55f), m =>
            {
                m.Xf = Matrix4x4.TRS(V(0, 1.12f, -0.1f), Quaternion.Euler(80, 0, 0), Vector3.one);                  // leans on the wall
                m.Prism(Chamfered(0.92f, 0.38f), -0.09f, 0.09f, KitSlot.PaintA, 3); m.Prism(Chamfered(0.7f, 0.29f), 0.09f, 0.13f, KitSlot.Floor, 2); m.Prism(Chamfered(0.24f, 0.1f), 0.13f, 0.22f, KitSlot.Trim, 2);
                var at = m.Xf;
                for (int i = 0; i < 12; i++) { m.Xf = at * Matrix4x4.Rotate(Quaternion.Euler(0, 30 * i + 15, 0)); m.Box(V(-0.14f, -0.08f, 0.86f), V(0.14f, 0.08f, 1.13f), KitSlot.PaintA, BulkTile); }
                m.Xf = Matrix4x4.identity;
            }),
            Dress("Hang_Chains", V(1.1f, 1.4f, 0.16f), m =>
            {
                foreach (var (x, links) in new[] { (-0.5f, 11), (-0.1f, 7), (0.5f, 9) })
                    for (int i = 0; i < links; i++) { float hw = i % 2 == 0 ? 0.05f : 0.015f, hz = i % 2 == 0 ? 0.015f : 0.05f, y = -i * 0.12f; m.Box(V(x - hw, y - 0.14f, -hz), V(x + hw, y, hz), KitSlot.Trim, BulkTile); }
                m.Box(V(0.44f, -1.3f, -0.08f), V(0.56f, -1.2f, 0.08f), KitSlot.Trim, BulkTile); m.Box(V(-0.55f, -1.4f, -0.03f), V(-0.45f, -1.32f, 0.03f), KitSlot.Trim, BulkTile);
            }),
            Dress("Hang_Lamp", V(0.64f, 1.3f, 0.64f), m =>
            {
                m.Box(V(-0.012f, -0.95f, -0.012f), V(0.012f, 0, 0.012f), KitSlot.Trim, BulkTile);
                m.Prism(Chamfered(0.1f, 0.04f), -1.05f, -0.92f, KitSlot.Trim, 1); m.Prism(Chamfered(0.32f, 0.13f), -1.12f, -1.05f, KitSlot.PaintB, 1);
                m.Prism(Chamfered(0.13f, 0.05f), -1.3f, -1.12f, KitSlot.Flow, 1);
            }),
        };

        /// <summary>Three worn paints and the glowing flow. Same shader as the shell, so they batch with it.</summary>
        private static void SaveExtraMaterials(BiomeKit kit)
        {
            for (int i = 0; i < 4; i++)
            {
                var slot = KitSlot.PaintA + i;
                bool flow = slot == KitSlot.Flow;
                string png = $"{kit.Root}/Textures/{kit.Name}_{(flow ? "Flow" : "Paint")}.png", path = kit.SlotMat(slot);
                if (i == 0 || flow)
                {
                    System.IO.File.WriteAllBytes(png, flow ? FlowPng(kit.Extra[i]) : PaintPng());
                    AssetDatabase.ImportAsset(png);
                    if (!flow && AssetImporter.GetAtPath(png) is TextureImporter ti && ti.wrapMode != TextureWrapMode.Mirror) { ti.wrapMode = TextureWrapMode.Mirror; ti.anisoLevel = 4; ti.SaveAndReimport(); }
                }
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
                mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", flow ? (kit == Rust ? new Color(0.25f, 0.12f, 0.08f) : kit.Extra[i] * (0.25f / kit.Extra[i].maxColorComponent)) : kit.Extra[i]);
                mat.SetFloat("_Metallic", 0);
                mat.SetFloat("_Smoothness", 0.3f);
                if (flow)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", tex);
                    mat.SetColor("_EmissionColor", Color.white * Mathf.Max(kit.Extra[i].r, kit.Extra[i].g, kit.Extra[i].b));
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
                }
                EditorUtility.SetDirty(mat);
            }
        }

        private static float Fbm(float x, float y) => (Mathf.PerlinNoise(x, y) + 0.5f * Mathf.PerlinNoise(x * 2.1f + 7, y * 2.1f + 3) + 0.25f * Mathf.PerlinNoise(x * 4.3f + 1, y * 4.3f + 9)) / 1.75f;

        private static byte[] Png(int size, Func<float, float, Color> at)
        {
            var t = new Texture2D(size, size, TextureFormat.RGB24, false);
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) t.SetPixel(x, y, at(x / (float)size, y / (float)size));
            var png = t.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(t);
            return png;
        }

        /// <summary>Worn paint, near white so the material colour shows: grain, streaks, scratches, and chips with a hard bright rim. Mirrored, so it has no seams.</summary>
        private static byte[] PaintPng()
        {
            const int N = 1024;
            var rng = new System.Random(3);
            float Rnd(float a, float b) => a + (b - a) * (float)rng.NextDouble();
            var scratch = new float[N * N];
            for (int i = 0; i < 260; i++)
            {
                float x = Rnd(0, N), y = Rnd(0, N), a = Rnd(0, 6.283f), len = Rnd(12, i % 9 == 0 ? 220 : 70), k = rng.Next(3) == 0 ? -0.3f : Rnd(0.1f, 0.28f);
                for (float t = 0; t < len; t += 0.5f)
                {
                    int px = (int)(x + Mathf.Cos(a) * t), py = (int)(y + Mathf.Sin(a) * t);
                    if (px >= 0 && py >= 0 && px < N && py < N) scratch[py * N + px] = k * Mathf.Sin(Mathf.PI * t / len);
                }
            }
            return Png(N, (u, v) =>
            {
                float chip = Fbm(u * 26 + 20, v * 26 + 5) + 0.05f * Mathf.PerlinNoise(u * 210, v * 210);
                float tone = Mathf.Lerp(0.78f, 0.95f, Mathf.InverseLerp(0.3f, 0.65f, Fbm(u * 5, v * 5))) - 0.1f * Mathf.InverseLerp(0.6f, 0.8f, Mathf.PerlinNoise(u * 70, v * 3));
                tone += 0.07f * (Mathf.PerlinNoise(u * 330, v * 330) - 0.5f) + 0.05f * Rnd(-0.5f, 0.5f) + scratch[(int)(v * N) * N + (int)(u * N)];
                if (chip > 0.735f) return new Color(0.3f, 0.27f, 0.26f) * (0.85f + 0.5f * Mathf.PerlinNoise(u * 150, v * 150));
                return Color.white * Mathf.Clamp01(chip > 0.722f ? tone + 0.22f : tone);
            });
        }

        /// <summary>A slow flow from top to bottom: bright veins between darker crust, drawn out along V.</summary>
        private static byte[] FlowPng(Color glow) => Png(512, (u, v) =>
        {
            float n = Fbm(u * 7, v * 5), heat = Mathf.Pow(1 - Mathf.Abs(n * 2 - 1), 3);
            Color hot = glow / Mathf.Max(glow.r, glow.g, glow.b);
            return Color.Lerp(hot * 0.12f, Color.Lerp(hot * 0.7f, hot, heat), Mathf.InverseLerp(0.35f, 0.75f, heat));
        });

        /// <summary>Writes the layout 4 and 5 pieces and the dressing from the kit's existing materials: no shipped mesh is touched.</summary>
        public static void SaveRoomPieces(BiomeKit kit)
        {
            SaveExtraMaterials(kit);
            foreach (var (pieces, dressing) in new[] { (RoomPieces(kit), false), (DressingPieces(kit), true) })
                foreach (var piece in pieces)
                {
                    var km = new KitMesh();
                    piece.Build(km);
                    var mesh = SaveMesh($"{kit.MeshDir}/{kit.Name}_{piece.Name}.asset", km, out var slots);
                    SavePrefab(kit, piece, mesh, Array.ConvertAll(slots, s => AssetDatabase.LoadAssetAtPath<Material>(kit.SlotMat(s))));
                    if (dressing) MakeDressing(kit.PrefabPath(piece), piece);
                }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Dressing is placed at run time: not static, probe-lit, no shadow pass; what stands on the floor keeps enemies off.</summary>
        private static void MakeDressing(string path, KitPiece piece)
        {
            var go = PrefabUtility.LoadPrefabContents(path);
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            var mr = go.GetComponent<MeshRenderer>();
            mr.receiveGI = ReceiveGI.LightProbes;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (piece.Name.StartsWith("Hang_") || piece.Name.StartsWith("Small_")) UnityEngine.Object.DestroyImmediate(go.GetComponent<BoxCollider>());
            else go.AddComponent<Ronin7.Core.Cover>().Radius = new Vector2(piece.Size.x, piece.Size.z).magnitude / 2;
            PrefabUtility.SaveAsPrefabAsset(go, path);
            PrefabUtility.UnloadPrefabContents(go);
        }
    }
}
