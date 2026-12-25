using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ronin7.Editor.Art;
using UnityEditor;
using UnityEngine;

namespace Ronin7.Tests.EditMode.Art
{
    /// <summary>
    /// P5-05 biome kits (Program, Rust; A13.6): the built prefabs stay inside the kit-table triangle budgets,
    /// use BoxColliders only, match their spec footprint, and the whole kit draws with at most 4 materials.
    /// The hero prop (AI eye core) is the one exception: its own material, its own tri target (MaxTris 12k for the
    /// raw image->3D mesh; the pending retopo lowers it), and probe-lit instead of lightmapped.
    /// The hero's bounds are checked by max dimension (= HeroDiameter), so swapping placeholder -> AI mesh keeps passing.
    /// Rebuild with Tools/Space Samurai/Art/Build Biome Kit/&lt;biome&gt; if these fail after a builder change.
    /// </summary>
    public class BiomeKitTests
    {
        private static readonly string[] Kits = { "Program", "Rust", "Garden", "IronDojo", "BoneCanyon", "NinefoldMines", "Velorum", "Tide", "ObsidianThrone" };
        private static BiomeKit Kit(string name) =>
            name == "Rust" ? BiomeKitBuilder.Rust : name == "Garden" ? BiomeKitBuilder.Garden
            : name == "IronDojo" ? BiomeKitBuilder.IronDojo : name == "BoneCanyon" ? BiomeKitBuilder.BoneCanyon
            : name == "NinefoldMines" ? BiomeKitBuilder.NinefoldMines
            : name == "Velorum" ? BiomeKitBuilder.Velorum
            : name == "Tide" ? BiomeKitBuilder.Tide
            : name == "ObsidianThrone" ? BiomeKitBuilder.ObsidianThrone
            : BiomeKitBuilder.Program;

        private static IEnumerable<(KitPiece piece, GameObject prefab)> Prefabs(BiomeKit kit)
        {
            foreach (var p in kit.Pieces.Concat(BiomeKitBuilder.CoverPieces(kit)).Concat(RoomShellBuilder.Layouts(kit) > RoomShellBuilder.LayoutCount ? BiomeKitBuilder.RoomPieces(kit) : new KitPiece[0]))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(kit.PrefabPath(p));
                Assert.IsNotNull(go, $"missing prefab {kit.PrefabPath(p)}");
                yield return (p, go);
            }
        }

        [TestCaseSource(nameof(Kits))]
        public void BiomeKit_PrefabsWithinTriBudget(string kit)
        {
            foreach (var (piece, go) in Prefabs(Kit(kit)).Concat(BiomeKitBuilder.DressingPieces(Kit(kit)).Select(p => (p, AssetDatabase.LoadAssetAtPath<GameObject>(Kit(kit).PrefabPath(p))))))
            {
                int tris = 0;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) tris += mf.sharedMesh.triangles.Length / 3;
                Assert.Greater(tris, 0, piece.Name);
                Assert.LessOrEqual(tris, piece.MaxTris, piece.Name);
            }
        }

        [TestCaseSource(nameof(Kits))]
        public void BiomeKit_BoxCollidersOnly_AndStatic(string kit)
        {
            foreach (var (piece, go) in Prefabs(Kit(kit)))
            {
                Assert.IsEmpty(go.GetComponentsInChildren<MeshCollider>(true), piece.Name);
                Assert.IsNotEmpty(go.GetComponents<BoxCollider>(), piece.Name);
                var flags = GameObjectUtility.GetStaticEditorFlags(go);
                bool hero = piece.SourceModel != null || piece.CoverRadius > 0; // probe-lit
                Assert.AreEqual(!hero, (flags & StaticEditorFlags.ContributeGI) != 0, piece.Name);
                Assert.IsTrue((flags & StaticEditorFlags.BatchingStatic) != 0, piece.Name);
                if (hero) Assert.AreEqual(ReceiveGI.LightProbes, go.GetComponent<MeshRenderer>().receiveGI, piece.Name);
            }
        }

        [TestCaseSource(nameof(Kits))]
        public void BiomeKit_BoundsMatchSpec(string kit)
        {
            foreach (var (piece, go) in Prefabs(Kit(kit)))
            {
                var size = go.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                if (piece.SourceModel != null)
                {
                    Assert.AreEqual(piece.HeroDiameter, Mathf.Max(size.x, size.y, size.z), 0.05f, piece.Name);
                    continue;
                }
                Assert.Less((size - piece.Size).magnitude, 0.05f, $"{piece.Name}: {size} vs spec {piece.Size}");
            }
        }

        [TestCaseSource(nameof(Kits))]
        public void BiomeKit_AtMostFourMaterials(string kit)
        {
            var mats = new HashSet<Material>();
            foreach (var (piece, go) in Prefabs(Kit(kit)))
            {
                if (piece.SourceModel != null)
                {
                    Assert.AreEqual(1, go.GetComponent<Renderer>().sharedMaterials.Length, piece.Name);
                    continue; // the hero's own material is the single allowed exception
                }
                foreach (var r in go.GetComponents<Renderer>()) // a cover's contact shadow uses the enemies' blob material
                    foreach (var m in r.sharedMaterials)
                    {
                        Assert.IsNotNull(m, $"{piece.Name} has an empty material slot");
                        mats.Add(m);
                    }
            }
            Assert.LessOrEqual(mats.Count, Kit(kit).Extra != null ? 8 : 4); // N0-12/14: plus three paints and the flow; what one view costs is measured in play (limit 50)
        }

        /// <summary>P5-05 spawn fix: WaveComposer spawns anywhere inside (halfExtent - WallMargin), so no hero collider in
        /// any shell layout may reach into that square below the wall top (floating heroes above 4.5 m are fine).</summary>
        [TestCaseSource(nameof(Kits))]
        public void BiomeShells_HeroCollidersOutsideSpawnArea(string kit)
        {
            var k = Kit(kit);
            var hero = System.Array.Find(k.Pieces, p => p.SourceModel != null);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(k.PrefabPath(hero));
            for (int layout = 1; layout <= RoomShellBuilder.Layouts(k); layout++)
                foreach (int half in RoomShellBuilder.Footprints)
                {
                    var (pos, yaw) = RoomShellBuilder.HeroPose(k, layout, half);
                    var xf = Matrix4x4.TRS(pos, Quaternion.Euler(0, yaw, 0), Vector3.one);
                    float spawn = half - Ronin7.World.WaveComposer.WallMargin;
                    foreach (var bc in prefab.GetComponents<BoxCollider>())
                    {
                        var min = Vector3.positiveInfinity; var max = Vector3.negativeInfinity;
                        for (int c = 0; c < 8; c++)
                        {
                            var corner = bc.center + Vector3.Scale(bc.size / 2, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2f - 1));
                            var w = xf.MultiplyPoint3x4(corner);
                            min = Vector3.Min(min, w); max = Vector3.Max(max, w);
                        }
                        bool above = min.y >= 4.5f;
                        bool outside = min.x >= spawn || max.x <= -spawn || min.z >= spawn || max.z <= -spawn;
                        Assert.IsTrue(above || outside, $"{kit} layout {layout} {half} m: hero collider {min}..{max} inside spawn square +/-{spawn}");
                    }
                }
        }

        /// <summary>P13-08 Iron Dojo base maps are generated in code (no AI credits): the shoji paper passes the emission
        /// mask (the wall glow), the plank floor never does.</summary>
        [Test]
        public void IronDojo_ProceduralBaseMaps_PaperGlowsFloorDoesNot()
        {
            float Lit(byte[] png)
            {
                var t = new Texture2D(2, 2);
                Assert.IsTrue(t.LoadImage(png));
                Assert.AreEqual(512, t.width);
                var px = t.GetPixels();
                int hit = 0;
                foreach (var c in px) if (BiomeKitBuilder.LampMask(c).maxColorComponent > 0) hit++;
                Object.DestroyImmediate(t);
                return hit / (float)px.Length;
            }
            Assert.AreEqual(0f, Lit(BiomeKitBuilder.IronDojoFloorPng()));
            Assert.That(Lit(BiomeKitBuilder.IronDojoTrimPng()), Is.InRange(0.4f, 0.85f));
        }

        /// <summary>P13-08 Bone Canyon base maps: only the lantern niches pass the emission mask (a small share of the
        /// strata wall); the dust floor never glows.</summary>
        [Test]
        public void BoneCanyon_ProceduralBaseMaps_OnlyLanternsGlow()
        {
            Assert.AreEqual(0f, LitShare(BiomeKitBuilder.BoneCanyonFloorPng()));
            Assert.That(LitShare(BiomeKitBuilder.BoneCanyonTrimPng()), Is.InRange(0.005f, 0.05f));
        }

        /// <summary>Walls stay calm behind the fighters: no glow below 2.3 m in either trim, on any shipped wall or mine pillar.</summary>
        [Test]
        public void CalmWalls_NothingGlowsAtHeadHeight()
        {
            foreach (var kit in new[] { BiomeKitBuilder.BoneCanyon, BiomeKitBuilder.NinefoldMines, BiomeKitBuilder.ObsidianThrone })
            {
                foreach (bool feature in new[] { false, true })
                {
                    var tex = new Texture2D(2, 2);
                    tex.LoadImage(kit.TrimPng(feature));
                    int calm = (int)(BiomeKitBuilder.CalmTop * tex.height);
                    foreach (var c in tex.GetPixels(0, 0, tex.width, calm))
                        Assert.AreEqual(0f, (kit.TrimMask ?? BiomeKitBuilder.LampMask)(c).maxColorComponent, kit.Name);
                    Object.DestroyImmediate(tex);
                }
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Material>(kit.FeatureMat), kit.FeatureMat);
                var neon = AssetDatabase.LoadAssetAtPath<Material>(kit.SlotMaterials[(int)KitSlot.Neon]);
                foreach (var piece in new[] { "Wall_Straight", "Wall_Door", "Pillar" })
                {
                    if (kit == BiomeKitBuilder.BoneCanyon || (piece == "Pillar" && kit != BiomeKitBuilder.NinefoldMines)) continue;
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{kit.PrefabDir}/{kit.Name}_{piece}.prefab");
                    var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                    var v = mesh.vertices;
                    foreach (int i in mesh.GetIndices(System.Array.IndexOf(go.GetComponent<MeshRenderer>().sharedMaterials, neon)))
                        Assert.GreaterOrEqual(v[i].y, 2.19f, $"{kit.Name} {piece}");
                }
            }
        }

        /// <summary>P13-08 Ninefold Mines base maps: only the violet crystal veins pass the crystal mask; the granite floor
        /// never glows, and the warm lamp mask finds nothing (the veins are violet, not amber).</summary>
        [Test]
        public void NinefoldMines_ProceduralBaseMaps_OnlyCrystalVeinsGlow()
        {
            Assert.AreEqual(0f, LitShare(BiomeKitBuilder.NinefoldFloorPng(), BiomeKitBuilder.CrystalMask));
            Assert.That(LitShare(BiomeKitBuilder.NinefoldTrimPng(), BiomeKitBuilder.CrystalMask), Is.InRange(0.005f, 0.06f));
            Assert.AreEqual(0f, LitShare(BiomeKitBuilder.NinefoldTrimPng()));
        }

        /// <summary>P13-12 Velorum base maps: only the magenta inlay lines glow; the marble floor and the gold never do.</summary>
        [Test]
        public void Velorum_ProceduralBaseMaps_OnlyMagentaInlayGlows()
        {
            Assert.AreEqual(0f, LitShare(BiomeKitBuilder.VelorumFloorPng(), BiomeKitBuilder.MagentaMask));
            Assert.That(LitShare(BiomeKitBuilder.VelorumTrimPng(), BiomeKitBuilder.MagentaMask), Is.InRange(0.005f, 0.06f));
            Assert.AreEqual(0f, LitShare(BiomeKitBuilder.VelorumTrimPng()));
        }

        /// <summary>P13-12 The Tide base maps: only the porthole glass glows; the deck floor never does.</summary>
        [Test]
        public void Tide_ProceduralBaseMaps_OnlyPortholesGlow()
        {
            Assert.AreEqual(0f, LitShare(BiomeKitBuilder.TideFloorPng(), BiomeKitBuilder.PortholeMask));
            Assert.That(LitShare(BiomeKitBuilder.TideTrimPng(), BiomeKitBuilder.PortholeMask), Is.InRange(0.005f, 0.06f));
            Assert.AreEqual(0f, LitShare(BiomeKitBuilder.TideTrimPng()));
        }

        /// <summary>P13-12 Obsidian Throne base maps: only the crimson cracks glow; the glass floor (dark red veins) never does.</summary>
        [Test]
        public void ObsidianThrone_ProceduralBaseMaps_OnlyCrimsonCracksGlow()
        {
            Assert.AreEqual(0f, LitShare(BiomeKitBuilder.ObsidianFloorPng(), BiomeKitBuilder.CrimsonMask));
            Assert.That(LitShare(BiomeKitBuilder.ObsidianTrimPng(), BiomeKitBuilder.CrimsonMask), Is.InRange(0.003f, 0.06f));
            Assert.AreEqual(0f, LitShare(BiomeKitBuilder.ObsidianTrimPng()));
        }

        private static float LitShare(byte[] png, System.Func<Color, Color> mask = null)
        {
            mask ??= BiomeKitBuilder.LampMask;
            var t = new Texture2D(2, 2);
            Assert.IsTrue(t.LoadImage(png));
            Assert.AreEqual(512, t.width);
            var px = t.GetPixels();
            int hit = 0;
            foreach (var c in px) if (mask(c).maxColorComponent > 0) hit++;
            Object.DestroyImmediate(t);
            return hit / (float)px.Length;
        }

        /// <summary>The kit light fields replaced RoomShellBuilder's hard-coded Program values; Program must keep them.</summary>
        [Test]
        public void ProgramKit_ShellLightDefaultsUnchanged()
        {
            var k = BiomeKitBuilder.Program;
            Assert.AreEqual(new Color(0.25f, 0.85f, 1f), k.Light);
            Assert.AreEqual(new Color(0.7f, 0.8f, 1f), k.Sun);
            Assert.AreEqual(0.6f, k.SunIntensity);
        }
    }
}
