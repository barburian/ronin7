using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ronin7.Editor.Art
{
    /// <summary>N0-12/14 for the sectors after Rust: each kit's paints, the piece that hangs in its silo, and its dressing. Wall_ = against a wall,
    /// Eye_ = the big ones, Small_ = odds and ends without a collider, Hang_ = from the roof frame. Paint A and B are the sector's
    /// colours, C its dark wood / metal / stone, Flow its glow. Backs stand at z = -0.45, nothing is deeper than 0.92 m.</summary>
    public static partial class BiomeKitBuilder
    {
        private const KitSlot PA = KitSlot.PaintA, PB = KitSlot.PaintB, PC = KitSlot.PaintC, NE = KitSlot.Neon, GL = KitSlot.Flow;
        private static readonly Dictionary<BiomeKit, KitPiece[]> Dressings = new();

        private static KitPiece[] KitDressing(BiomeKit kit)
        {
            if (Dressings.TryGetValue(kit, out var set)) return set;
            var l = new List<KitPiece>();
            void Add(string name, Action<KitMesh> build) => l.Add(new KitPiece { Name = name, Size = Measure(Sharp(build)), MaxTris = 2600, Build = Sharp(build) });
            void Shared(string name) { var p = Array.Find(RustDressing, r => r.Name == name); Add(name, m => { m.Swap = Painted; p.Build(m); m.Swap = null; }); }

            if (kit == Rust)
            {
                l.AddRange(RustDressing);
                Add("Small_Cans", m => { Pr(m, PA, -0.14f, 0, -0.3f, 0.12f, 0.32f); Pr(m, PB, 0.14f, 0, -0.26f, 0.1f, 0.22f); Pr(m, PC, 0.02f, 0, -0.1f, 0.08f, 0.16f); });
                Add("Small_Toolbox", m => { Bx(m, PB, 0, 0, -0.25f, 0.5f, 0.2f, 0.24f); Bx(m, KitSlot.Trim, 0, 0.2f, -0.25f, 0.52f, 0.05f, 0.26f); Bx(m, KitSlot.Trim, 0, 0.3f, -0.25f, 0.26f, 0.03f, 0.04f); foreach (float x in new[] { -0.12f, 0.12f }) Bx(m, KitSlot.Trim, x, 0.25f, -0.25f, 0.03f, 0.06f, 0.04f); });
                Add("Small_Plates", m => { for (int i = 0; i < 4; i++) Bx(m, i % 2 == 0 ? KitSlot.Floor : PC, 0.02f * i, 0.05f * i, -0.24f, 0.55f - 0.07f * i, 0.045f, 0.34f, 0, i * 11); Pr(m, KitSlot.Trim, 0.05f, 0.2f, -0.24f, 0.09f, 0.1f); });
            }
            else if (kit == Program)
            {
                Add("Wall_Server", m =>
                {
                    Bx(m, PC, 0, 0, -0.08f, 1.3f, 2.5f, 0.7f);
                    for (int i = 0; i < 9; i++) { Bx(m, i % 3 == 1 ? PA : PB, 0, 0.2f + i * 0.25f, 0.28f, 1.12f, 0.19f, 0.05f); Bx(m, i % 2 == 0 ? NE : GL, -0.4f + 0.13f * (i * 5 % 7), 0.27f + i * 0.25f, 0.31f, 0.16f, 0.04f, 0.02f); }
                });
                Add("Wall_Console", m =>
                {
                    foreach (float x in new[] { -0.62f, 0.62f }) Bx(m, PC, x, 0, -0.1f, 0.1f, 0.85f, 0.6f);
                    Bx(m, PB, 0, 0.82f, -0.05f, 1.5f, 0.08f, 0.75f); Bx(m, PA, 0, 0.9f, 0.14f, 0.8f, 0.03f, 0.25f, 8);
                    foreach (float x in new[] { -0.4f, 0.4f }) { Bx(m, PC, x, 0.9f, -0.25f, 0.06f, 0.3f, 0.06f); Bx(m, PC, x, 1.15f, -0.22f, 0.72f, 0.5f, 0.05f, 0, -x * 25); Bx(m, GL, x, 1.19f, -0.19f, 0.64f, 0.42f, 0.02f, 0, -x * 25); }
                });
                Add("Wall_Reel", m =>
                {
                    Bx(m, PC, 0, 0, -0.05f, 1.1f, 0.1f, 0.7f);
                    foreach (float z in new[] { -0.32f, 0.22f }) Disc(m, PA, 0, 0.65f, z, 0.55f, 0.06f);
                    Disc(m, PC, 0, 0.65f, -0.05f, 0.4f, 0.5f); foreach (float z in new[] { -0.2f, 0f, 0.14f }) Disc(m, NE, 0, 0.65f, z, 0.42f, 0.03f);
                });
                Shared("Wall_Crates"); Shared("Wall_Tank"); Shared("Wall_Locker");
                Add("Eye_DataCore", m =>
                {
                    Pr(m, PC, 0, 0, 0, 0.45f, 0.35f); Pr(m, PB, 0, 0.35f, 0, 0.38f, 0.12f); Pr(m, GL, 0, 0.47f, 0, 0.27f, 2.1f);
                    foreach (float y in new[] { 0.9f, 1.45f, 2f }) Pr(m, PC, 0, y, 0, 0.33f, 0.08f);
                    Pr(m, PB, 0, 2.55f, 0, 0.38f, 0.12f); Pr(m, PC, 0, 2.67f, 0, 0.45f, 0.4f);
                    foreach (float x in new[] { -0.75f, 0.75f }) { Bx(m, PC, x, 0, -0.15f, 0.4f, 1.6f, 0.5f); Bx(m, NE, x, 1.2f, 0.1f, 0.26f, 0.05f, 0.02f); Bx(m, NE, x, 1f, 0.1f, 0.26f, 0.05f, 0.02f); Bx(m, PA, x, 0.3f, 0.1f, 0.3f, 0.5f, 0.02f); }
                });
                Add("Eye_RobotArm", m =>
                {
                    Pr(m, PC, 0, 0, 0, 0.45f, 0.25f); Pr(m, PA, 0, 0.25f, 0, 0.32f, 0.35f);
                    Bx(m, PA, 0, 0.5f, 0, 0.28f, 1.5f, 0.28f, 0, 0, 28); Disc(m, PC, -0.7f, 1.82f, -0.02f, 0.24f, 0.4f);
                    Bx(m, PA, -0.7f, 1.82f, 0, 0.22f, 1.35f, 0.24f, 0, 0, -68); Disc(m, PC, 0.55f, 2.32f, 0, 0.17f, 0.34f);
                    Bx(m, PC, 0.55f, 1.75f, 0, 0.12f, 0.55f, 0.12f); Bx(m, PB, 0.55f, 1.68f, 0, 0.4f, 0.1f, 0.14f);
                    foreach (float x in new[] { 0.39f, 0.71f }) Bx(m, PB, x, 1.4f, 0, 0.07f, 0.3f, 0.12f); Bx(m, NE, 0.55f, 1.63f, 0, 0.1f, 0.05f, 0.1f);
                });
                Cables(Add); Add("Hang_Screen", m => { foreach (float x in new[] { -0.35f, 0.35f }) Bx(m, PC, x, -0.6f, 0, 0.03f, 0.6f, 0.03f); Bx(m, PC, 0, -1.2f, 0, 0.95f, 0.6f, 0.07f); Bx(m, GL, 0, -1.14f, 0.04f, 0.85f, 0.48f, 0.02f); });
                Add("Small_Cube", m => { Bx(m, PC, 0, 0, -0.24f, 0.36f, 0.36f, 0.36f, 0, 14); Bx(m, NE, 0, 0.12f, -0.24f, 0.38f, 0.04f, 0.38f, 0, 14); });
                Add("Small_Coil", m => { foreach (float y in new[] { 0f, 0.09f, 0.18f }) Pr(m, y == 0.09f ? PB : PC, 0, y, -0.22f, 0.21f - y * 0.2f, 0.085f); Bx(m, PA, 0.24f, 0, -0.14f, 0.1f, 0.06f, 0.2f, 0, 30); });
                Add("Small_Cell", m => { foreach (float x in new[] { -0.15f, 0.15f }) { Pr(m, PC, x, 0, -0.25f, 0.12f, 0.08f); Pr(m, GL, x, 0.08f, -0.25f, 0.08f, 0.26f); Pr(m, PC, x, 0.34f, -0.25f, 0.12f, 0.07f); } });
            }
            else if (kit == Garden)
            {
                Add("Wall_Planter", m => { Bx(m, PC, 0, 0, -0.08f, 1.5f, 0.5f, 0.7f); Bx(m, PA, 0, 0.5f, -0.08f, 1.54f, 0.06f, 0.74f); foreach (var (x, k) in new[] { (-0.45f, 1f), (0.02f, 1.35f), (0.47f, 0.85f) }) Bush(m, x, 0.56f, -0.08f, k * 0.3f); });
                Add("Wall_Urns", m => { Urn(m, PA, -0.42f, -0.12f, 1f); Urn(m, PC, 0.35f, -0.15f, 1.3f); Urn(m, PA, 0.02f, 0.2f, 0.6f); Bush(m, 0.35f, 0.98f, -0.15f, 0.22f); });
                Add("Wall_Bamboo", m =>
                {
                    Bx(m, PC, 0, 0, -0.1f, 1.4f, 0.28f, 0.6f);
                    var r = new System.Random(5);
                    for (int i = 0; i < 7; i++)
                    {
                        float x = -0.6f + 0.2f * i, z = -0.24f + 0.3f * (float)r.NextDouble(), h = 2.1f + 1.1f * (float)r.NextDouble();
                        Pr(m, PB, x, 0.25f, z, 0.036f, h - 0.25f);
                        for (float y = 0.7f; y < h; y += 0.5f) Pr(m, PA, x, y, z, 0.043f, 0.025f);
                        for (int k = 0; k < 3; k++) Kn(m, PB, x, h - 0.35f * k - 0.2f, z, 0.1f, 0.45f, 0.1f, 0, 0, k % 2 == 0 ? 50 : -50, 0.02f);
                    }
                });
                Add("Wall_Bench", m => { foreach (float x in new[] { -0.55f, 0.55f }) Bx(m, PA, x, 0, -0.12f, 0.2f, 0.42f, 0.45f); Bx(m, PC, 0, 0.42f, -0.12f, 1.5f, 0.09f, 0.52f); Urn(m, PB, 0.5f, -0.15f, 0.42f, 0.51f); Bush(m, -0.5f, 0.51f, -0.15f, 0.16f); });
                Add("Wall_Steles", m => { foreach (var (x, h, t) in new[] { (-0.5f, 1.5f, 3f), (0f, 2.1f, -2f), (0.5f, 1.2f, 5f) }) { Bx(m, PA, x, 0, -0.2f, 0.36f, h, 0.2f, 0, 0, t); Bx(m, GL, x, h * 0.55f, -0.095f, 0.1f, h * 0.28f, 0.02f, 0, 0, t); Bx(m, PB, x, 0, -0.1f, 0.46f, 0.12f, 0.36f); } });
                Add("Eye_Bonsai", m =>
                {
                    Kn(m, PC, 0, 0, 0, 0.32f, 0.5f, 1.35f); Pr(m, PC, 0, 0.5f, 0, 0.45f, 0.06f);
                    Bx(m, PC, 0, 0.5f, 0, 0.2f, 0.9f, 0.18f, 0, 0, 22); Bx(m, PC, -0.33f, 1.28f, 0, 0.15f, 0.9f, 0.14f, 0, 0, -28); Bx(m, PC, -0.1f, 1.15f, 0, 0.1f, 0.8f, 0.1f, 0, 0, -65); Bx(m, PC, -0.35f, 1.35f, 0, 0.09f, 0.6f, 0.09f, 0, 0, 60);
                    Bush(m, 0.1f, 2.05f, 0, 0.46f); Bush(m, 0.68f, 1.5f, 0, 0.34f); Bush(m, -0.8f, 1.65f, 0, 0.32f); Bush(m, -0.35f, 2.35f, 0, 0.3f);
                });
                Add("Eye_StoneLantern", m =>
                {
                    Pr(m, PA, 0, 0, 0, 0.45f, 0.18f); Kn(m, PA, 0, 0.18f, 0, 0.3f, 0.2f, 0.7f); Pr(m, PA, 0, 0.38f, 0, 0.18f, 0.85f); Kn(m, PA, 0, 1.23f, 0, 0.2f, 0.22f, 2.1f);
                    Bx(m, GL, 0, 1.45f, 0, 0.42f, 0.42f, 0.42f); foreach (float x in new[] { -0.25f, 0.25f }) foreach (float z in new[] { -0.25f, 0.25f }) Bx(m, PA, x, 1.45f, z, 0.1f, 0.42f, 0.1f);
                    Kn(m, PA, 0, 1.87f, 0, 0.45f, 0.38f, 0.3f); Ball(m, PA, 0, 2.35f, 0, 0.14f); foreach (float x in new[] { -0.62f, 0.62f }) { Rock(m, PB, x, 0, -0.1f, 0.24f, 3); Bush(m, x * 1.15f, 0.1f, -0.2f, 0.18f); }
                });
                Add("Hang_Vines", m => { var r = new System.Random(2); for (int i = 0; i < 6; i++) { float x = -0.5f + 0.2f * i, h = 0.7f + 0.8f * (float)r.NextDouble(); Bx(m, PB, x, -h, 0, 0.03f, h, 0.03f); for (float y = 0.15f; y < h; y += 0.2f) Bx(m, PB, x + 0.05f * Mathf.Sign(Mathf.Sin(y * 40)), -y - 0.1f, 0, 0.13f, 0.05f, 0.09f, 0, y * 300, 30); } });
                Lantern(Add, false);
                Add("Small_Mushrooms", m => { foreach (var (x, z, k) in new[] { (-0.15f, -0.3f, 1f), (0.08f, -0.22f, 0.7f), (0.2f, -0.33f, 0.5f), (-0.02f, -0.1f, 0.4f) }) { Pr(m, PA, x, 0, z, 0.04f * k, 0.26f * k); Kn(m, GL, x, 0.24f * k, z, 0.15f * k, 0.12f * k, 0.35f); } });
                Add("Small_Rocks", m => { Rock(m, PA, -0.12f, 0, -0.27f, 0.17f, 1); Rock(m, PC, 0.14f, 0, -0.25f, 0.13f, 2); Bush(m, 0.02f, 0, -0.12f, 0.1f); });
                Add("Small_Pot", m => { Urn(m, PA, 0, -0.22f, 0.42f); Bush(m, 0, 0.3f, -0.22f, 0.15f); });
            }
            else if (kit == IronDojo)
            {
                Add("Wall_WeaponRack", m =>
                {
                    foreach (float x in new[] { -0.65f, 0.65f }) { Bx(m, PC, x, 0, -0.2f, 0.09f, 1.6f, 0.12f); Bx(m, PC, x, 0, -0.2f, 0.12f, 0.08f, 0.5f); }
                    foreach (float y in new[] { 0.55f, 1f, 1.45f }) { Bx(m, PC, 0, y - 0.07f, -0.2f, 1.3f, 0.06f, 0.09f); Bx(m, y == 1f ? PA : PB, 0.1f, y, -0.1f, 0.95f, 0.05f, 0.05f, 0, 0, 1.5f); Bx(m, y == 1f ? PB : PA, -0.5f, y, -0.1f, 0.28f, 0.055f, 0.055f, 0, 0, 1.5f); Pr(m, PC, -0.36f, y - 0.03f, -0.1f, 0.055f, 0.11f); }
                });
                Add("Wall_Dummy", m => { Pr(m, PC, 0, 0, -0.05f, 0.3f, 0.14f); Pr(m, PC, 0, 0.14f, -0.05f, 0.08f, 1.75f); Pr(m, PB, 0, 0.75f, -0.05f, 0.21f, 0.75f); foreach (float y in new[] { 0.8f, 1.1f, 1.4f }) Pr(m, PA, 0, y, -0.05f, 0.225f, 0.05f); Bx(m, PC, 0, 1.3f, -0.05f, 1.2f, 0.09f, 0.09f); Ball(m, PB, 0, 1.78f, -0.05f, 0.17f); });
                Add("Wall_Barrels", m => { foreach (var (x, y, z) in new[] { (-0.36f, 0f, -0.1f), (0.32f, 0f, -0.1f), (-0.02f, 0.62f, -0.12f) }) { Pr(m, PB, x, y, z, 0.31f, 0.6f); foreach (float b in new[] { 0.06f, 0.48f }) Pr(m, PC, x, y + b, z, 0.325f, 0.06f); Disc(m, PA, x, y + 0.31f, z + 0.31f, 0.15f, 0.03f); } });
                Add("Wall_Chest", m => { Bx(m, PC, 0, 0, -0.1f, 1.3f, 1.15f, 0.62f); for (int i = 0; i < 3; i++) for (int k = -1; k < 2; k += 2) { Bx(m, PA, k * 0.31f, 0.1f + 0.34f * i, 0.21f, 0.56f, 0.29f, 0.03f); Bx(m, PC, k * 0.31f, 0.22f + 0.34f * i, 0.23f, 0.14f, 0.04f, 0.04f); } Urn(m, PB, -0.35f, -0.1f, 0.4f, 1.15f); Bx(m, PB, 0.3f, 1.15f, -0.1f, 0.5f, 0.12f, 0.3f, 0, 9); });
                Standard(Add, "Wall_Standard"); Add("Wall_Screen", m => { foreach (var (x, a) in new[] { (-0.5f, 24f), (0f, -24f), (0.5f, 24f) }) { Bx(m, PC, x, 0, -0.12f, 0.56f, 1.85f, 0.05f, 0, a); Bx(m, PB, x, 0.12f, -0.12f, 0.48f, 1.62f, 0.07f, 0, a); Disc(m, PA, x, 1.1f, -0.12f, 0.15f, 0.1f, a); } });
                Add("Eye_Taiko", m => { foreach (float x in new[] { -0.62f, 0.62f }) { Bx(m, PC, x, 0, 0, 0.14f, 1.5f, 0.2f); Bx(m, PC, x, 0, 0, 0.2f, 0.12f, 0.85f); } Bx(m, PC, 0, 0.3f, 0, 1.3f, 0.12f, 0.16f); Disc(m, PA, 0, 1.3f, 0, 0.72f, 0.7f); foreach (float z in new[] { -0.37f, 0.37f }) { Disc(m, PC, 0, 1.3f, z * 0.9f, 0.76f, 0.06f); Disc(m, PB, 0, 1.3f, z, 0.68f, 0.05f); } Disc(m, PA, 0, 1.3f, 0.4f, 0.2f, 0.02f); });
                Add("Eye_Armour", m =>
                {
                    Bx(m, PC, 0, 0, 0, 1f, 0.45f, 0.75f); foreach (float x in new[] { -0.2f, 0.2f }) Bx(m, PA, x, 0.45f, 0.02f, 0.26f, 0.75f, 0.3f); Kn(m, PA, 0, 1.1f, 0, 0.42f, 0.4f, 0.7f); Kn(m, PB, 0, 1.45f, 0, 0.27f, 0.65f, 1.4f); Bx(m, PA, 0, 1.7f, 0.27f, 0.4f, 0.06f, 0.08f);
                    foreach (float x in new[] { -0.52f, 0.52f }) { for (int i = 0; i < 4; i++) Bx(m, i % 2 == 0 ? PA : PB, x, 1.5f + 0.13f * i, 0, 0.28f, 0.115f, 0.42f, 0, 0, x * 20); Bx(m, PC, x * 1.05f, 0.95f, 0.05f, 0.14f, 0.6f, 0.16f); }
                    Bx(m, PC, 0, 2.15f, 0.02f, 0.26f, 0.28f, 0.26f); Kn(m, PA, 0, 2.36f, 0, 0.27f, 0.24f, 0.45f); foreach (float x in new[] { -1f, 1f }) Bx(m, GL, x * 0.13f, 2.42f, 0.2f, 0.06f, 0.5f, 0.04f, 0, 0, -x * 28); foreach (float x in new[] { -0.06f, 0.06f }) Bx(m, GL, x, 2.29f, 0.15f, 0.06f, 0.025f, 0.02f);
                });
                Lantern(Add, true); Banner(Add);
                Add("Small_Jars", m => { Urn(m, PB, -0.14f, -0.27f, 0.36f); Urn(m, PA, 0.13f, -0.25f, 0.28f); });
                Add("Small_Bucket", m => { Kn(m, PC, 0, 0, -0.24f, 0.15f, 0.3f, 1.2f); foreach (float y in new[] { 0.05f, 0.21f }) Pr(m, PA, 0, y, -0.24f, 0.165f + y * 0.09f, 0.03f); Bx(m, PB, 0.1f, 0.05f, -0.2f, 0.04f, 0.5f, 0.04f, 10, 0, -24); });
                Add("Small_Candles", m => Candles(m, PB));
            }
            else if (kit == BoneCanyon)
            {
                Add("Wall_BonePile", m => { var r = new System.Random(4); for (int i = 0; i < 8; i++) Bone(m, i % 3 == 0 ? PB : PA, -0.35f + 0.1f * i, 0.13f + 0.05f * (i % 5), -0.12f + 0.12f * ((float)r.NextDouble() - 0.5f), r.Next(-20, 20), r.Next(-35, 35), 70 + r.Next(40), 0.75f); Skull(m, 0.1f, 0.35f, -0.05f, 0.17f, 15); Skull(m, -0.4f, 0.02f, 0.18f, 0.15f, -20); });
                Add("Wall_Urns", m => { Urn(m, PB, -0.4f, -0.12f, 1.15f); Urn(m, PA, 0.32f, -0.15f, 0.9f); Urn(m, PB, 0f, 0.2f, 0.55f); });
                Add("Wall_Totem", m => { Rock(m, PC, 0, 0, -0.1f, 0.3f, 8); Pr(m, PC, 0, 0, -0.1f, 0.07f, 2.5f); for (int i = 0; i < 3; i++) Skull(m, 0, 0.75f + 0.55f * i, -0.02f, 0.22f - 0.02f * i, (i - 1) * 14); Bone(m, PA, 0, 2.42f, -0.1f, 0, 0, 90, 1f); foreach (float x in new[] { -0.4f, 0.4f }) { Bx(m, PB, x, 1.98f, -0.1f, 0.13f, 0.4f, 0.02f, 0, 0, x * 12); } });
                Add("Wall_Rocks", m => { Rock(m, PB, -0.4f, 0, -0.1f, 0.33f, 1); Rock(m, PC, 0.3f, 0, -0.08f, 0.38f, 2); Rock(m, PB, -0.05f, 0.42f, -0.14f, 0.27f, 3); Rock(m, PC, 0.02f, 0, 0.24f, 0.17f, 4); });
                Shared("Wall_Crates"); Standard(Add, "Wall_Standard");
                Add("Eye_GiantSkull", m => { Skull(m, 0, 0.02f, 0, 0.72f, 0, 0.55f); foreach (float x in new[] { -1f, 1f }) { Kn(m, PA, x * 0.55f, 1.35f, -0.05f, 0.17f, 0.52f, 0.65f, 0, 0, -x * 62); Ball(m, PA, x * 0.99f, 1.59f, -0.05f, 0.112f); Kn(m, PA, x * 0.98f, 1.6f, -0.05f, 0.11f, 0.7f, 0.05f, 0, 0, -x * 4); } Rock(m, PC, -0.72f, 0, 0.05f, 0.2f, 5); Rock(m, PC, 0.74f, 0, 0, 0.22f, 6); });
                Add("Eye_Ribcage", m =>
                {
                    Rock(m, PC, -0.75f, 0, -0.2f, 0.22f, 7); Rock(m, PC, 0.5f, 0, -0.22f, 0.26f, 3);
                    for (int i = 0; i < 7; i++) { float x = -0.9f + 0.3f * i, y = 1.75f + 0.18f * Mathf.Sin(i * 0.5f); Disc(m, PA, x, y, -0.33f, 0.1f, 0.2f, 90); if (i < 6) Rod(m, PA, V(x, y, -0.33f), V(x + 0.3f, 1.75f + 0.18f * Mathf.Sin((i + 1) * 0.5f), -0.33f), 0.055f, 0.055f); }
                    for (int i = 0; i < 6; i++) // each rib one arch from the spine to the floor
                    {
                        float x = -0.75f + 0.3f * i, k = 1 - 0.07f * Mathf.Abs(i - 2.5f);
                        var p = new Vector3[6]; for (int n = 0; n < 6; n++) { float a = Mathf.Lerp(100, -35, n / 5f) * Mathf.Deg2Rad; p[n] = V(x, 0.95f + 0.95f * k * Mathf.Sin(a) - (n == 5 ? 0.38f : 0), -0.25f + 0.62f * k * Mathf.Cos(a)); }
                        for (int n = 0; n < 5; n++) Rod(m, PA, p[n], p[n + 1], Mathf.Lerp(0.055f, 0.03f, n / 5f), Mathf.Lerp(0.055f, 0.03f, (n + 1) / 5f));
                    }
                });
                Lantern(Add, false); Add("Hang_Bones", m => { foreach (var (x, h) in new[] { (-0.45f, 0.9f), (0f, 0.55f), (0.42f, 1.05f) }) { Bx(m, PC, x, -h, 0, 0.02f, h, 0.02f); Bone(m, PA, x, -h - 0.2f, 0, 0, 0, x * 20, 0.4f); } });
                Add("Small_Skull", m => { Skull(m, 0, 0.02f, -0.24f, 0.16f, 25); Bone(m, PB, 0.2f, 0.04f, -0.16f, 0, 25, 88, 0.36f); });
                Add("Small_Bones", m => { Bone(m, PA, 0, 0.04f, -0.26f, 0, 12, 90, 0.5f); Bone(m, PB, 0.02f, 0.11f, -0.24f, 0, -28, 88, 0.42f); Bone(m, PA, 0, 0.17f, -0.27f, 0, 5, 92, 0.34f); });
                Add("Small_Candles", m => Candles(m, PA));
            }
            else if (kit == NinefoldMines)
            {
                Add("Wall_Crystals", m => { Rock(m, PC, 0, 0, -0.12f, 0.36f, 9); Shards(m, PA, 3, 8, 0.5f, 1.5f); Shards(m, GL, 8, 3, 0.3f, 1.05f); });
                Add("Wall_Timber", m => { foreach (float x in new[] { -0.6f, 0.6f }) Bx(m, PC, x, 0, -0.2f, 0.18f, 2.5f, 0.18f); Bx(m, PC, 0, 2.5f, -0.2f, 1.6f, 0.2f, 0.22f); foreach (float x in new[] { -1f, 1f }) Bx(m, PC, x * 0.58f, 1.95f, -0.2f, 0.1f, 0.6f, 0.1f, 0, 0, x * 42); Rock(m, PB, -0.15f, 0, -0.12f, 0.36f, 1); Rock(m, PB, 0.32f, 0, -0.05f, 0.24f, 2); Shards(m, PA, 5, 4, 0.2f, 0.9f); });
                Add("Wall_Tools", m => { Bx(m, PC, 0, 0, -0.32f, 1.3f, 1.4f, 0.08f); Bx(m, PB, 0, 1.4f, -0.32f, 1.36f, 0.08f, 0.14f); foreach (var (x, a) in new[] { (-0.35f, 6f), (0.1f, -8f) }) { Bx(m, PB, x, 0.02f, -0.16f, 0.05f, 1.2f, 0.05f, -4, 0, a); Kn(m, PA, x + 0.02f, 1.12f, -0.2f, 0.05f, 0.36f, 0.1f, 0, 0, 75 + a); Kn(m, PA, x + 0.02f, 1.12f, -0.2f, 0.05f, 0.36f, 0.1f, 0, 0, -75 + a); } Drum(m, 0.42f, 0, 0, 0.19f, 0.45f, PB); });
                m_Mine();
                Shared("Wall_Crates"); Shared("Wall_Barrels");
                Add("Eye_Geode", m => { Rock(m, PC, -0.55f, 0, -0.05f, 0.42f, 3); Rock(m, PC, 0.6f, 0, -0.05f, 0.38f, 4); Shards(m, PA, 11, 11, 0.55f, 2.5f); Shards(m, GL, 21, 4, 0.35f, 1.7f); });
                Lantern(Add, false); Shared("Hang_Chains");
                Add("Small_Crystals", m => { m.Xf = Matrix4x4.TRS(V(0, 0, -0.16f), Quaternion.identity, Vector3.one * 0.32f); var k = m.Xf; Shards(m, PA, 6, 6, 0.4f, 1.5f); m.Xf = k; Shards(m, GL, 9, 2, 0.2f, 1f); m.Xf = Matrix4x4.identity; });
                Add("Small_Rocks", m => { Rock(m, PB, -0.13f, 0, -0.25f, 0.17f, 5); Rock(m, PC, 0.13f, 0, -0.27f, 0.14f, 6); Shards(m, PA, 2, 1, 0.02f, 0.3f); });
                Add("Small_Bucket", m => { Kn(m, PC, 0, 0, -0.24f, 0.14f, 0.28f, 1.25f); Rock(m, PA, 0, 0.2f, -0.24f, 0.13f, 7); });
            }
            else if (kit == Velorum)
            {
                Add("Wall_Pedestal", m => { Pr(m, PC, 0, 0, -0.08f, 0.36f, 0.12f); Pr(m, PB, 0, 0.12f, -0.08f, 0.27f, 0.85f); Pr(m, PA, 0, 0.97f, -0.08f, 0.35f, 0.09f); Urn(m, PA, 0, -0.08f, 0.95f, 1.06f); });
                Add("Wall_Painting", m => { foreach (float x in new[] { -0.45f, 0.45f }) Bx(m, PC, x, 0, -0.1f, 0.06f, 2.05f, 0.06f, -5, 0, -x * 6); Bx(m, PC, 0, 0.62f, -0.06f, 1.2f, 0.07f, 0.16f); Bx(m, PA, 0, 0.7f, -0.12f, 1.25f, 1.15f, 0.07f, -5); Bx(m, PB, 0, 0.79f, -0.075f, 1.05f, 0.95f, 0.05f, -5); Disc(m, GL, 0.18f, 1.4f, -0.08f, 0.17f, 0.04f); Kn(m, PC, -0.2f, 0.83f, -0.045f, 0.32f, 0.5f, 0.1f, 0, 0, 0, 0.06f); });
                Add("Wall_Chest", m => { foreach (float x in new[] { -0.33f, 0.33f }) { Bx(m, PB, x, 0, -0.1f, 0.6f, 0.45f, 0.5f); foreach (float o in new[] { -0.24f, 0.24f }) Bx(m, PA, x + o, 0, -0.1f, 0.06f, 0.47f, 0.53f); } Bx(m, PB, -0.33f, 0.45f, -0.34f, 0.6f, 0.4f, 0.12f, -12); var r = new System.Random(1); for (int i = 0; i < 14; i++) Pr(m, PA, -0.52f + 0.38f * (float)r.NextDouble(), 0.42f + 0.1f * (float)r.NextDouble(), -0.28f + 0.35f * (float)r.NextDouble(), 0.06f, 0.025f); Bx(m, PC, 0.33f, 0.47f, -0.1f, 0.6f, 0.38f, 0.45f, 0, 8); Bx(m, PA, 0.33f, 0.63f, -0.1f, 0.62f, 0.06f, 0.47f, 0, 8); });
                Add("Wall_Vitrine", m => { Bx(m, PC, 0, 0, -0.08f, 1.1f, 0.8f, 0.65f); Bx(m, PA, 0, 0.8f, -0.08f, 1.16f, 0.07f, 0.7f); foreach (float x in new[] { -0.5f, 0.5f }) foreach (float z in new[] { -0.35f, 0.19f }) Bx(m, PA, x, 0.87f, z, 0.05f, 0.85f, 0.05f); Bx(m, PA, 0, 1.72f, -0.08f, 1.16f, 0.07f, 0.7f); Bx(m, PB, 0, 0.87f, -0.08f, 0.5f, 0.12f, 0.35f); Kn(m, GL, 0, 1.02f, -0.08f, 0.05f, 0.18f, 3.6f); Kn(m, GL, 0, 1.2f, -0.08f, 0.18f, 0.12f, 0.5f); });
                Shared("Wall_Crates"); Standard(Add, "Wall_Standard");
                Add("Eye_Statue", m => { Pr(m, PC, 0, 0, 0, 0.45f, 0.4f); Pr(m, PB, 0, 0.4f, 0, 0.4f, 0.1f); Kn(m, PA, 0, 0.5f, 0, 0.34f, 1.1f, 0.55f); Kn(m, PA, 0, 1.6f, 0, 0.17f, 0.55f, 1.6f); Ball(m, PA, 0, 2.38f, 0.02f, 0.17f); foreach (float x in new[] { -1f, 1f }) { Bx(m, PA, x * 0.22f, 2f, 0.04f, 0.11f, 0.65f, 0.11f, 0, 0, -x * 58); Bx(m, PA, x * 0.75f, 2.3f, 0.04f, 0.1f, 0.5f, 0.1f, 0, 0, -x * 8); Kn(m, PA, x * 0.78f, 2.78f, 0.04f, 0.07f, 0.1f, 3f); Kn(m, GL, x * 0.78f, 2.88f, 0.04f, 0.15f, 0.2f, 0.1f); } });
                Add("Eye_Vault", m => { Bx(m, PC, 0, 0, -0.1f, 1.9f, 2.3f, 0.7f); Bx(m, PA, 0, 2.3f, -0.1f, 2f, 0.1f, 0.75f); Bx(m, PA, 0, 0, -0.1f, 2f, 0.1f, 0.75f); Disc(m, PB, 0, 1.2f, 0.28f, 0.85f, 0.1f); Disc(m, PA, 0, 1.2f, 0.33f, 0.62f, 0.05f); Disc(m, PC, 0, 1.2f, 0.36f, 0.46f, 0.04f); for (int i = 0; i < 3; i++) Bx(m, PA, -Mathf.Sin(i * 60 * Mathf.Deg2Rad) * -0.4f, 1.2f - 0.4f * Mathf.Cos(i * 60 * Mathf.Deg2Rad), 0.41f, 0.07f, 0.8f, 0.05f, 0, 0, i * 60); Disc(m, GL, 0, 1.2f, 0.42f, 0.12f, 0.06f); });
                Add("Hang_Chandelier", m => { Bx(m, PC, 0, -0.7f, 0, 0.03f, 0.7f, 0.03f); Kn(m, PA, 0, -1f, 0, 0.12f, 0.32f, 0.4f); for (int i = 0; i < 8; i++) { float a = i * 45 * Mathf.Deg2Rad, x = 0.46f * Mathf.Cos(a), z = 0.46f * Mathf.Sin(a); Bx(m, PA, x / 2, -0.96f, z / 2, 0.46f, 0.04f, 0.04f, 0, -i * 45); Pr(m, PA, x, -0.98f, z, 0.06f, 0.04f); Pr(m, GL, x, -0.94f, z, 0.03f, 0.15f); } });
                Banner(Add);
                Add("Small_Coins", m => { var r = new System.Random(3); for (int i = 0; i < 16; i++) { float d = 0.2f * (float)r.NextDouble(), a = 6.28f * (float)r.NextDouble(); Pr(m, PA, d * Mathf.Cos(a), (0.2f - d) * 0.7f * (float)r.NextDouble(), -0.23f + d * Mathf.Sin(a), 0.055f, 0.025f); } });
                Add("Small_Vase", m => { Urn(m, PB, -0.08f, -0.24f, 0.5f); Urn(m, PA, 0.17f, -0.2f, 0.27f); });
                Add("Small_Rolls", m => { foreach (var (x, y, s) in new[] { (-0.1f, 0.09f, PB), (0.1f, 0.09f, PA), (0f, 0.25f, PB) }) { Disc(m, s, x, y, -0.23f, 0.09f, 0.42f); Disc(m, PC, x, y, -0.23f, 0.03f, 0.44f); } });
            }
            else if (kit == Tide)
            {
                Shared("Wall_Crates"); Shared("Wall_Valves"); Shared("Wall_Locker"); Shared("Wall_Barrels");
                Add("Wall_Coral", m => { Rock(m, PC, 0, 0, -0.12f, 0.34f, 2); foreach (var (x, h, a, s) in new[] { (-0.4f, 1f, 16f, PA), (-0.12f, 1.4f, 4f, PB), (0.2f, 1.15f, -9f, PA), (0.45f, 0.8f, -22f, PB) }) { Kn(m, s, x, 0, -0.12f, 0.09f, h, 0.45f, 0, 0, a); foreach (float u in new[] { 0.45f, 0.7f }) foreach (float g in new[] { -1f, 1f }) Kn(m, s, x - h * u * Mathf.Sin(a * Mathf.Deg2Rad), h * u, -0.12f, 0.05f, 0.35f, 0.4f, g * 14, 0, g * 48); } foreach (float x in new[] { -0.25f, 0.33f }) Ball(m, GL, x, 0.3f, 0.18f, 0.07f); });
                Add("Wall_Suit", m => { Bx(m, PC, 0, 0, -0.1f, 0.9f, 0.12f, 0.7f); foreach (float x in new[] { -0.15f, 0.15f }) { Bx(m, PC, x, 0.12f, 0, 0.2f, 0.14f, 0.36f); Pr(m, PA, x, 0.26f, -0.05f, 0.12f, 0.65f); } Kn(m, PA, 0, 0.9f, -0.05f, 0.24f, 0.65f, 1.15f); foreach (float x in new[] { -1f, 1f }) { Bx(m, PA, x * 0.38f, 0.85f, -0.05f, 0.17f, 0.68f, 0.17f, 0, 0, x * 9); Ball(m, PC, x * 0.42f, 0.8f, -0.05f, 0.1f); } Pr(m, PB, 0, 1.53f, -0.05f, 0.24f, 0.1f); Ball(m, PB, 0, 1.82f, -0.03f, 0.25f); Disc(m, GL, 0, 1.83f, 0.2f, 0.12f, 0.04f); Disc(m, PB, 0, 1.83f, 0.17f, 0.16f, 0.04f); });
                Add("Eye_Anchor", m => { m.Xf = Matrix4x4.Rotate(Quaternion.Euler(0, 0, 0)); Bx(m, PB, 0, 0.35f, 0, 0.18f, 2.1f, 0.16f); Bx(m, PB, 0, 2f, 0, 1.1f, 0.14f, 0.14f); Disc(m, PB, 0, 2.6f, 0, 0.2f, 0.09f); Disc(m, PC, 0, 2.6f, 0, 0.11f, 0.11f); foreach (float x in new[] { -1f, 1f }) { Bx(m, PB, x * 0.06f, 0.33f, 0, 0.17f, 0.75f, 0.15f, 0, 0, -x * 72); Bx(m, PB, x * 0.7f, 0.5f, 0, 0.15f, 0.5f, 0.14f, 0, 0, -x * 30); Kn(m, PB, x * 0.93f, 0.85f, 0, 0.17f, 0.35f, 0.1f, 0, 0, -x * 10); } for (int i = 0; i < 9; i++) Bx(m, PC, 0.2f + 0.03f * i, 2.45f - 0.27f * i, 0.17f, 0.12f, 0.24f, 0.06f, 0, i % 2 * 80, -8); Rock(m, PC, 0, 0, 0, 0.36f, 4); });
                Add("Eye_Aquarium", m => { Bx(m, PC, 0, 0, -0.05f, 1.9f, 0.6f, 0.8f); Bx(m, PC, 0, 1.95f, -0.05f, 1.9f, 0.2f, 0.8f); Bx(m, GL, 0, 0.6f, -0.12f, 1.72f, 1.35f, 0.5f); foreach (float x in new[] { -0.9f, -0.3f, 0.3f, 0.9f }) Bx(m, PB, x, 0.6f, 0.2f, 0.08f, 1.35f, 0.12f); foreach (var (x, h) in new[] { (-0.62f, 0.8f), (0.05f, 1.05f), (0.6f, 0.65f) }) Kn(m, PA, x, 0.6f, 0.17f, 0.07f, h, 0.2f, 0, 0, x * 12); Bx(m, PB, 0, 0.55f, -0.05f, 1.94f, 0.08f, 0.84f); });
                Shared("Hang_Chains"); Shared("Hang_Lamp");
                Add("Small_Rope", m => { foreach (float y in new[] { 0f, 0.075f, 0.15f }) Pr(m, PA, 0, y, -0.23f, 0.21f - y * 0.25f, 0.07f); Pr(m, PC, 0, 0.21f, -0.23f, 0.09f, 0.02f); });
                Add("Small_Buoy", m => { Ball(m, PA, 0, 0.2f, -0.24f, 0.2f); Pr(m, PB, 0, 0.17f, -0.24f, 0.208f, 0.07f); Pr(m, PC, 0, 0.38f, -0.24f, 0.04f, 0.14f); });
                Add("Small_Coral", m => { Rock(m, PC, 0, 0, -0.24f, 0.13f, 3); foreach (var (x, h) in new[] { (-0.12f, 0.35f), (0.02f, 0.5f), (0.14f, 0.3f) }) Kn(m, h > 0.4f ? PA : PB, x, 0.02f, -0.24f, 0.04f, h, 0.5f, 0, 0, -x * 120); Ball(m, GL, 0.08f, 0.17f, -0.14f, 0.04f); });
            }
            else if (kit == ObsidianThrone)
            {
                Add("Wall_Shards", m => { Rock(m, PC, 0, 0, -0.12f, 0.36f, 2); Shards(m, PB, 4, 9, 0.5f, 1.9f); Shards(m, GL, 13, 2, 0.2f, 1f); });
                Add("Wall_Brazier", m => { Pr(m, PC, 0, 0, -0.05f, 0.33f, 0.12f); Kn(m, PB, 0, 0.12f, -0.05f, 0.14f, 0.85f, 0.7f); Kn(m, PC, 0, 0.95f, -0.05f, 0.16f, 0.3f, 2.5f); foreach (var (x, z, h) in new[] { (0f, 0f, 0.62f), (-0.15f, 0.06f, 0.4f), (0.16f, -0.03f, 0.45f), (0.03f, 0.16f, 0.33f) }) Kn(m, GL, x, 1.2f, z - 0.05f, 0.12f, h, 0.05f); });
                Add("Wall_Guard", m => { Bx(m, PC, 0, 0, -0.08f, 0.85f, 0.3f, 0.7f); Kn(m, PB, 0, 0.3f, -0.08f, 0.32f, 1.15f, 0.7f); Bx(m, PB, 0, 1.4f, -0.08f, 0.85f, 0.3f, 0.36f); Kn(m, PB, 0, 1.7f, -0.08f, 0.16f, 0.45f, 0.6f); Bx(m, GL, 0, 1.88f, 0.045f, 0.2f, 0.035f, 0.04f); foreach (float x in new[] { -1f, 1f }) Kn(m, PB, x * 0.14f, 2.05f, -0.08f, 0.06f, 0.4f, 0.05f, 0, 0, -x * 18); Bx(m, PC, 0, 0.35f, 0.27f, 0.12f, 1.25f, 0.05f); Bx(m, PA, 0, 1.45f, 0.27f, 0.42f, 0.07f, 0.07f); Bx(m, PC, 0, 1.52f, 0.27f, 0.07f, 0.22f, 0.06f); });
                Standard(Add, "Wall_Standard"); Add("Wall_Candles", m => { foreach (var (x, h) in new[] { (-0.42f, 1.15f), (0f, 1.5f), (0.42f, 0.9f) }) { Pr(m, PC, x, 0, -0.1f, 0.19f, 0.07f); Pr(m, PC, x, 0.07f, -0.1f, 0.035f, h); Pr(m, PA, x, h + 0.05f, -0.1f, 0.13f, 0.05f); Pr(m, PA, x, h + 0.1f, -0.1f, 0.055f, 0.24f); Kn(m, GL, x, h + 0.34f, -0.1f, 0.04f, 0.13f, 0.1f); } });
                Add("Wall_Urns", m => { Urn(m, PB, -0.38f, -0.12f, 1.2f); Urn(m, PA, 0.32f, -0.12f, 0.95f); Skull(m, 0.02f, 0.02f, 0.22f, 0.14f, 12); });
                Add("Eye_Idol", m => { Bx(m, PC, 0, 0, 0, 1.7f, 0.35f, 0.88f); Bx(m, PC, 0, 0.35f, 0, 1.3f, 0.2f, 0.75f); Skull(m, 0, 0.75f, 0, 0.52f, 0, 0.7f); foreach (float x in new[] { -1f, 1f }) { Kn(m, PB, x * 0.42f, 1.6f, 0, 0.17f, 1.2f, 0.05f, 0, 0, -x * 24); Kn(m, PB, x * 0.2f, 1.75f, 0, 0.1f, 0.95f, 0.05f, 0, 0, -x * 8); Pr(m, PA, x * 0.72f, 0.35f, 0.2f, 0.06f, 0.22f); Kn(m, GL, x * 0.72f, 0.57f, 0.2f, 0.045f, 0.14f, 0.1f); } });
                Add("Eye_SwordStone", m => { Rock(m, PC, 0, 0, 0, 0.45f, 6); Rock(m, PC, -0.6f, 0, -0.1f, 0.28f, 7); Rock(m, PC, 0.62f, 0, -0.08f, 0.32f, 8); Bx(m, PB, 0.05f, 0.5f, 0, 0.32f, 1.6f, 0.08f, 0, 0, -6); Bx(m, GL, 0.05f, 0.52f, 0, 0.07f, 1.5f, 0.1f, 0, 0, -6); Bx(m, PA, 0.22f, 2.08f, 0, 0.95f, 0.13f, 0.16f, 0, 0, -6); Bx(m, PC, 0.235f, 2.2f, 0, 0.12f, 0.5f, 0.12f, 0, 0, -6); Ball(m, PA, 0.3f, 2.76f, 0, 0.11f); });
                Shared("Hang_Chains"); Add("Hang_Brazier", m => { foreach (float x in new[] { -0.26f, 0.26f }) Bx(m, PC, x, -0.85f, 0, 0.03f, 0.88f, 0.03f, 0, 0, x * 30); Kn(m, PC, 0, -1.1f, 0, 0.16f, 0.26f, 2f); foreach (float x in new[] { -0.12f, 0.02f, 0.13f }) Kn(m, GL, x, -0.88f, x * 0.4f, 0.1f, 0.3f - Mathf.Abs(x), 0.08f); }); Banner(Add);
                Add("Small_Candles", m => Candles(m, PA));
                Add("Small_Shards", m => { m.Xf = Matrix4x4.TRS(V(0, 0, -0.18f), Quaternion.identity, Vector3.one * 0.3f); Shards(m, PB, 7, 6, 0.4f, 1.7f); m.Xf = Matrix4x4.identity; });
                Add("Small_Skull", m => { Skull(m, -0.05f, 0.02f, -0.24f, 0.15f, -18); Bone(m, PA, 0.17f, 0.04f, -0.18f, 0, 20, 88, 0.34f); });
            }
            return Dressings[kit] = l.ToArray();

            void m_Mine() => Add("Eye_OreCart", m =>
            {
                foreach (float z in new[] { -0.3f, 0.3f }) { Bx(m, PC, 0, 0, z, 2.1f, 0.07f, 0.07f); foreach (float x in new[] { -0.5f, 0.5f }) Disc(m, PC, x, 0.25f, z, 0.19f, 0.08f); }
                foreach (float x in new[] { -0.85f, 0f, 0.85f }) Bx(m, PB, x, 0, 0, 0.16f, 0.04f, 0.85f);
                Bx(m, PC, 0, 0.4f, 0, 1.45f, 0.1f, 0.6f); Bx(m, PB, 0, 0.5f, 0, 1.4f, 0.7f, 0.72f); foreach (float y in new[] { 0.55f, 1.12f }) Bx(m, PC, 0, y, 0, 1.5f, 0.09f, 0.8f); foreach (float x in new[] { -0.7f, 0f, 0.7f }) Bx(m, PC, x, 0.5f, 0, 0.08f, 0.7f, 0.79f);
                m.Xf = Matrix4x4.Translate(V(0, 1.12f, 0.1f)); Shards(m, PA, 15, 9, 0.5f, 0.95f); m.Xf = Matrix4x4.Translate(V(0, 1.12f, 0.1f)); Shards(m, GL, 16, 3, 0.35f, 0.7f); m.Xf = Matrix4x4.identity;
            });
        }

        /// <summary>What hangs over the middle of the silo (layout 5). Pivot = bottom centre, the top at 3.9 m meets the girders.</summary>
        private static void KitCentre(BiomeKit kit, KitMesh m)
        {
            foreach (float x in new[] { -0.5f, 0.5f }) foreach (float z in new[] { -0.7f, 0.7f }) Bx(m, PC, x, 2.5f, z, 0.07f, 1.4f, 0.07f);
            Bx(m, PC, 0, 2.45f, 0, 1.3f, 0.14f, 1.6f);
            if (kit == Program) { foreach (var (y, r) in new[] { (0f, 0.5f), (0.35f, 0.8f), (0.7f, 1f), (1.05f, 1f), (1.4f, 0.8f), (1.75f, 0.5f) }) { Pr(m, PC, 0, y, 0, r, 0.22f); Pr(m, y % 0.7f < 0.1f ? PA : PB, 0, y + 0.22f, 0, r * 0.94f, 0.06f); } Pr(m, GL, 0, 0.1f, 0, 0.42f, 2.35f); }
            else if (kit == Garden) { Kn(m, PC, 0, 0.75f, 0, 0.6f, 0.6f, 1.75f); Pr(m, PA, 0, 1.35f, 0, 1.1f, 0.12f); for (int i = 0; i < 8; i++) { float a = i * 45 * Mathf.Deg2Rad; Bush(m, 0.75f * Mathf.Cos(a), 1.45f, 0.75f * Mathf.Sin(a), 0.32f + 0.06f * (i % 3)); Bx(m, PB, 1.08f * Mathf.Cos(a), 1.4f - 0.5f - 0.18f * (i % 3), 1.08f * Mathf.Sin(a), 0.07f, 0.5f + 0.18f * (i % 3), 0.07f); } Ball(m, GL, 0, 0.55f, 0, 0.35f); foreach (float x in new[] { -0.5f, 0.5f }) Bx(m, PC, x, 1.4f, 0, 0.05f, 1.1f, 0.05f); }
            else if (kit == IronDojo) { Pr(m, PC, 0, 0, 0, 0.5f, 0.12f); foreach (var (y, r, t) in new[] { (0.12f, 0.55f, 1.6f), (0.62f, 0.9f, 1.15f), (1.1f, 1.04f, 0.9f), (1.6f, 0.93f, 0.6f) }) { Kn(m, y == 0.62f || y == 1.1f ? GL : PA, 0, y, 0, r, 0.48f, t); Pr(m, PC, 0, y - 0.02f, 0, r + 0.03f, 0.04f); } Pr(m, PC, 0, 2.08f, 0, 0.6f, 0.4f); }
            else if (kit == BoneCanyon) { Skull(m, 0, 0.45f, 0, 0.85f, 0, 1f); foreach (float x in new[] { -1f, 1f }) { Kn(m, PA, x * 0.7f, 1.55f, 0, 0.2f, 0.65f, 0.6f, 0, 0, -x * 50); } Ball(m, GL, 0, 1.15f, 0, 0.45f); }
            else if (kit == NinefoldMines || kit == ObsidianThrone)
            {
                bool mine = kit == NinefoldMines; Rock(m, PC, 0, 1.75f, 0, 0.75f, 5); Pr(m, PC, 0, 2.2f, 0, 0.5f, 0.3f);
                for (int i = 0; i < 13; i++) { float a = i * 137.5f, d = 0.13f * Mathf.Sqrt(i) * 1.9f; Kn(m, i % 4 == 0 ? GL : mine ? PA : PB, d * Mathf.Cos(a * Mathf.Deg2Rad), 2f, d * Mathf.Sin(a * Mathf.Deg2Rad), 0.26f - 0.008f * i, 1.95f - 0.09f * i, 0.04f, 180 + 16 * d * Mathf.Sin(-a * Mathf.Deg2Rad), 0, 16 * d * Mathf.Cos(a * Mathf.Deg2Rad)); }
            }
            else if (kit == Velorum) { foreach (var (y, r, n) in new[] { (0.35f, 1.15f, 12), (1.15f, 0.75f, 8) }) { Pr(m, PA, 0, y, 0, r * 0.45f, 0.1f); for (int i = 0; i < n; i++) { float a = i * 360f / n, x = r * Mathf.Cos(a * Mathf.Deg2Rad), z = r * Mathf.Sin(a * Mathf.Deg2Rad); Bx(m, PA, x / 2, y + 0.02f, z / 2, r, 0.06f, 0.06f, 0, -a); Pr(m, PA, x, y, z, 0.1f, 0.07f); Pr(m, GL, x, y + 0.07f, z, 0.05f, 0.27f); Kn(m, PB, x, y - 0.22f, z, 0.02f, 0.22f, 3f); } } Pr(m, PA, 0, 0.2f, 0, 0.13f, 2.25f); Ball(m, GL, 0, 0.18f, 0, 0.18f); }
            else { Kn(m, PB, 0, 0, 0, 1.05f, 0.25f, 0.95f); Pr(m, PA, 0, 0.25f, 0, 0.98f, 1.1f); foreach (float y in new[] { 0.3f, 1.2f }) Pr(m, PB, 0, y, 0, 1.02f, 0.1f); Kn(m, PA, 0, 1.35f, 0, 0.98f, 0.6f, 0.45f); Pr(m, PB, 0, 1.95f, 0, 0.4f, 0.55f); for (int i = 0; i < 4; i++) { m.Xf = Matrix4x4.Rotate(Quaternion.Euler(0, 90 * i, 0)); var k = m.Xf; Disc(m, PB, 0, 0.82f, 0.99f, 0.34f, 0.1f); m.Xf = k; Disc(m, GL, 0, 0.82f, 1.02f, 0.25f, 0.1f); m.Xf = Matrix4x4.identity; } }
        }

        // ---- shapes; every one multiplies the mesh's own transform and leaves it as it was ----

        private static KitSlot Painted(KitSlot s) => s == KitSlot.Trim || s == KitSlot.Floor ? PC : s;

        private static Action<KitMesh> Sharp(Action<KitMesh> build) => m => { m.Fine = true; build(m); };

        /// <summary>Crystals, rocks and leaves keep their facets.</summary>
        private static void Rough(KitMesh m, Action draw) { bool keep = m.Fine; m.Fine = false; draw(); m.Fine = keep; }

        private static Vector3 Measure(Action<KitMesh> build) { var m = new KitMesh(); build(m); return m.Bounds.size; }

        private static void At(KitMesh m, Vector3 p, Quaternion r, Action draw) { var keep = m.Xf; m.Xf = keep * Matrix4x4.TRS(p, r, Vector3.one); draw(); m.Xf = keep; }

        /// <summary>Box by its bottom centre, turned about it.</summary>
        private static void Bx(KitMesh m, KitSlot s, float x, float y, float z, float w, float h, float d, float rx = 0, float ry = 0, float rz = 0) =>
            At(m, V(x, y, z), Quaternion.Euler(rx, ry, rz), () => m.Box(V(-w / 2, 0, -d / 2), V(w / 2, h, d / 2), s, FloorTile));

        private static void Pr(KitMesh m, KitSlot s, float x, float y, float z, float r, float h) => At(m, V(x, y, z), Quaternion.identity, () => m.Prism(Chamfered(r, r * 0.55f), 0, h, s, 2));

        /// <summary>Cone or cup: the top is <paramref name="top"/> times as wide as the foot; <paramref name="flat"/> > 0 presses it to that depth.</summary>
        private static void Kn(KitMesh m, KitSlot s, float x, float y, float z, float r, float h, float top, float rx = 0, float ry = 0, float rz = 0, float flat = 0) =>
            At(m, V(x, y, z), Quaternion.Euler(rx, ry, rz), () => { if (flat > 0) m.Xf *= Matrix4x4.Scale(V(1, 1, flat / r)); m.Taper(Chamfered(r, r * 0.55f), 0, h, top, s, 2); });

        /// <summary>Flat round thing standing up, facing +Z (turned by <paramref name="yaw"/>), <paramref name="d"/> thick around z.</summary>
        private static void Disc(KitMesh m, KitSlot s, float x, float y, float z, float r, float d, float yaw = 0) =>
            At(m, V(x, y, z), Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(90, 0, 0), () => m.Prism(Chamfered(r, r * 0.55f), -d / 2, d / 2, s, 2));

        private static void Ball(KitMesh m, KitSlot s, float x, float y, float z, float r)
        {
var rings = new (float, float)[r < 0.1f ? 6 : 9];
            for (int i = 0; i < rings.Length; i++) { float a = Mathf.PI * i / (rings.Length - 1); rings[i] = (r * Mathf.Sin(a), -r * Mathf.Cos(a)); }
            At(m, V(x, y, z), Quaternion.identity, () => m.Lathe(s, 2, rings));
        }

        private static void Rod(KitMesh m, KitSlot s, Vector3 a, Vector3 b, float ra, float rb) => At(m, a, Quaternion.FromToRotation(Vector3.up, b - a), () => m.Lathe(s, 2, (ra, 0), (rb, (b - a).magnitude)));

        private static void Rock(KitMesh m, KitSlot s, float x, float y, float z, float r, int seed) => At(m, V(x, y, z), Quaternion.Euler(0, seed * 53, 0), () => Rough(m, () =>
        {
            Kn(m, s, 0, 0, 0, r * 0.95f, r * 0.75f, 0.85f); Kn(m, s, r * 0.06f, r * 0.75f, 0, r * 0.8f, r * 0.45f, 0.5f);
        }));

        private static void Bush(KitMesh m, float x, float y, float z, float r)
        {
Rough(m, () =>
            {
                var g = new System.Random((int)(x * 100) + 7); // a heap of leaf clumps
                Kn(m, PB, x, y, z, r * 0.7f, r * 0.6f, 1.35f, 0, x * 90);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 2.4f, d = r * (i < 1 ? 0f : i < 5 ? 0.42f : 0.68f), k = r * (0.42f + 0.2f * (float)g.NextDouble());
                    float up = y + r * (i < 1 ? 1f : i < 5 ? 0.75f : 0.35f);
                    Kn(m, PB, x + d * Mathf.Cos(a), up, z + d * Mathf.Sin(a), k * 0.95f, k, 0.4f, 25 * Mathf.Sin(a), i * 40, -25 * Mathf.Cos(a));
                }
            });
        }

        private static void Urn(KitMesh m, KitSlot s, float x, float z, float k, float y = 0)
        {
            At(m, V(x, y, z), Quaternion.identity, () => m.Lathe(s, 2, (0.15f * k, 0), (0.22f * k, 0.1f * k), (0.275f * k, 0.26f * k), (0.285f * k, 0.4f * k), (0.24f * k, 0.55f * k), (0.15f * k, 0.67f * k), (0.13f * k, 0.72f * k), (0.18f * k, 0.8f * k)));
            Pr(m, PC, x, y + 0.4f * k, z, 0.292f * k, 0.04f * k);
        }

        private static Vector2[] Hex(float r) { var o = new Vector2[6]; for (int i = 0; i < 6; i++) o[i] = new Vector2(Mathf.Cos(i * Mathf.PI / 3), Mathf.Sin(i * Mathf.PI / 3)) * r; return o; }

        /// <summary>Tilted spikes fanning out from one spot.</summary>
        private static void Shards(KitMesh m, KitSlot s, int seed, int n, float spread, float tall)
        {
            var r = new System.Random(seed);
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0 : spread * (2f * i / (n - 1) - 1), h = tall * (1 - 0.55f * Mathf.Abs(x) / Mathf.Max(0.01f, spread)) * (0.7f + 0.3f * (float)r.NextDouble());
                Rough(m, () => At(m, V(x, 0, -0.16f + 0.14f * (float)r.NextDouble()), Quaternion.Euler(12 * (float)r.NextDouble() - 3, 0, -x * 26) * Quaternion.Euler(0, r.Next(90), 0), () =>
                {
                    float w = 0.05f + 0.055f * h; // a crystal: a shaft that widens a little, then the point
                    m.Taper(Hex(w * 0.8f), 0, h * 0.72f, 1.25f, s, 2); m.Taper(Hex(w), h * 0.72f, h, 0.08f, s, 2);
                }));
            }
        }

        private static void Bone(KitMesh m, KitSlot s, float x, float y, float z, float rx, float ry, float rz, float len) => At(m, V(x, y, z), Quaternion.Euler(0, ry, 0) * Quaternion.Euler(rx, 0, rz), () =>
        {
            Pr(m, s, 0, -len / 2, 0, 0.028f, len);
            foreach (float e in new[] { -1f, 1f }) foreach (float o in new[] { -0.03f, 0.03f }) Bx(m, s, o, e * len / 2 - 0.03f, 0, 0.06f, 0.06f, 0.055f);
        });

        /// <summary>Bottom of the jaw at y, half as wide as r says; <paramref name="depth"/> times as deep as wide.</summary>
        private static void Skull(KitMesh m, float x, float y, float z, float r, float yaw, float depth = 1f) => At(m, V(x, y, z), Quaternion.Euler(0, yaw, 0), () =>
        {
            m.Xf *= Matrix4x4.Scale(V(1, 1, depth));
            Ball(m, PA, 0, r * 1.3f, -r * 0.1f, r); Bx(m, PA, 0, r * 0.35f, r * 0.35f, r * 1.05f, r * 0.75f, r * 0.75f); Bx(m, PA, 0, 0, r * 0.3f, r * 0.95f, r * 0.27f, r * 0.7f, 6);
            foreach (float e in new[] { -1f, 1f }) Bx(m, PC, e * r * 0.38f, r * 1.02f, r * 0.72f, r * 0.42f, r * 0.4f, r * 0.42f, 0, 0, e * 10);
            Kn(m, PC, 0, r * 0.7f, r * 0.68f, r * 0.12f, r * 0.27f, 0.3f); foreach (float t in new[] { -0.3f, -0.1f, 0.1f, 0.3f }) Bx(m, PC, t * r, r * 0.33f, r * 0.7f, r * 0.05f, r * 0.24f, r * 0.08f);
        });

        private static void Candles(KitMesh m, KitSlot wax) { foreach (var (x, z, h) in new[] { (-0.14f, -0.28f, 0.3f), (0.02f, -0.22f, 0.44f), (0.15f, -0.3f, 0.22f), (0.12f, -0.14f, 0.14f) }) { Pr(m, wax, x, 0, z, 0.05f, h); Pr(m, wax, x, 0, z, 0.085f, 0.03f); Kn(m, GL, x, h, z, 0.03f, 0.09f, 0.1f); } }

        private static void Cables(Action<string, Action<KitMesh>> add) => add("Hang_Cables", m =>
        {
            foreach (var (x, h, s) in new[] { (-0.45f, 1.3f, PC), (-0.28f, 0.8f, PA), (0f, 1.05f, PC), (0.2f, 0.65f, PB), (0.42f, 1.4f, PC) }) { Bx(m, s, x, -h, 0, 0.04f, h, 0.04f); Bx(m, PC, x, -h - 0.08f, 0, 0.09f, 0.1f, 0.09f); Bx(m, NE, x, -h - 0.1f, 0, 0.05f, 0.03f, 0.05f); }
        });

        private static void Lantern(Action<string, Action<KitMesh>> add, bool paper) => add("Hang_Lantern", m =>
        {
            Bx(m, PC, 0, -0.65f, 0, 0.025f, 0.65f, 0.025f);
            if (paper) { Pr(m, PC, 0, -0.7f, 0, 0.14f, 0.06f); Kn(m, GL, 0, -0.95f, 0, 0.27f, 0.25f, 0.5f); Kn(m, GL, 0, -1.2f, 0, 0.135f, 0.25f, 2f); foreach (float y in new[] { -1.08f, -0.96f, -0.84f }) Pr(m, PA, 0, y, 0, y == -0.96f ? 0.28f : 0.225f, 0.02f); Pr(m, PC, 0, -1.26f, 0, 0.14f, 0.06f); Bx(m, PA, 0, -1.5f, 0, 0.04f, 0.24f, 0.04f); return; }
            Kn(m, PC, 0, -0.8f, 0, 0.21f, 0.17f, 0.3f); Pr(m, GL, 0, -1.1f, 0, 0.1f, 0.3f); foreach (float x in new[] { -0.13f, 0.13f }) foreach (float z in new[] { -0.13f, 0.13f }) Bx(m, PC, x, -1.12f, z, 0.03f, 0.34f, 0.03f); Pr(m, PC, 0, -1.17f, 0, 0.19f, 0.06f);
        });

        /// <summary>Cloth on a pole in a stone foot.</summary>
        private static void Standard(Action<string, Action<KitMesh>> add, string name) => add(name, m =>
        {
            Pr(m, PC, 0, 0, -0.15f, 0.26f, 0.16f); Pr(m, PC, 0, 0.16f, -0.15f, 0.04f, 2.85f); Bx(m, PC, 0, 2.72f, -0.12f, 0.95f, 0.06f, 0.06f); Kn(m, PB, 0, 3f, -0.15f, 0.07f, 0.25f, 0.1f);
            Bx(m, PA, 0, 1f, -0.08f, 0.8f, 1.72f, 0.03f); foreach (float x in new[] { -0.2f, 0.2f }) Bx(m, PA, x, 0.8f, -0.08f, 0.38f, 0.22f, 0.03f); Bx(m, PB, 0, 1.55f, -0.065f, 0.4f, 0.4f, 0.03f, 0, 0, 45); Bx(m, PA, 0, 1.62f, -0.055f, 0.2f, 0.2f, 0.03f, 0, 0, 45); Bx(m, PB, 0, 2.58f, -0.075f, 0.82f, 0.05f, 0.04f);
        });

        private static void Banner(Action<string, Action<KitMesh>> add) => add("Hang_Banner", m =>
        {
            Bx(m, PC, 0, -0.12f, 0, 0.8f, 0.06f, 0.06f); foreach (float x in new[] { -0.3f, 0.3f }) Bx(m, PC, x, -0.1f, 0, 0.03f, 0.1f, 0.03f);
            Bx(m, PA, 0, -1.2f, 0, 0.68f, 1.1f, 0.025f); Bx(m, PB, 0, -0.8f, 0, 0.26f, 0.26f, 0.045f, 0, 0, 45); foreach (float y in new[] { -0.22f, -1.16f }) Bx(m, PB, 0, y, 0, 0.7f, 0.05f, 0.035f);
        });
    }
}
