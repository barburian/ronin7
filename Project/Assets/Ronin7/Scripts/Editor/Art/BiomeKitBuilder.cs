using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Ronin7.EditorTools;

namespace Ronin7.Editor.Art
{
    /// <summary>Material slot a kit part is drawn with. Max 4 per room (roadmap P5-05).</summary>
    /// <summary>The first four are the kit's shell materials. N0-12/14 (<see cref="BiomeKit.Extra"/>): three worn paints for the dressing and the
    /// kit's molten / glowing flow.</summary>
    public enum KitSlot { Floor, Trim, Neon, Decal, PaintA, PaintB, PaintC, Flow }

    /// <summary>One modular kit piece: a single multi-submesh mesh + BoxColliders, pivot floor-centre.</summary>
    public sealed class KitPiece
    {
        public string Name;
        public Vector3 Size;          // expected mesh bounds size (test tolerance 5 cm)
        public int MaxTris;
        public bool Occluder;         // walls / pillars get OccluderStatic
        public Bounds[] Colliders;    // null = one box over the mesh bounds
        public float CoverRadius;     // > 0: low cover on the combat floor. Probe-lit (no re-bake), Cover marker, contact shadow
        public Vector3? Mount;        // optional "LightMount" child (baked light anchor for the room shells)
        /// <summary>Hero prop: imported model path (read every build, so a re-imported/retopo'd source is picked up).
        /// Gets its own material (the one exception to the 4-material cap) and is probe-lit, not lightmapped.</summary>
        public string SourceModel;
        public float HeroDiameter;    // hero: target max dimension (m)
        /// <summary>Hero models that come with a base map only: surface, and base-map pixel -> glow (null = no glow) times an HDR tint.</summary>
        public float HeroSmoothness = 0.4f, HeroMetallic;
        public float HeroYaw;         // hero: turns the model so its best side faces the arena (+Z)
        public Func<Color, Color> HeroGlow;
        public Color HeroGlowTint;
        public Action<KitMesh> Build;
    }

    /// <summary>One biome's kit: where it lives, its 4 slot materials, and its pieces.
    /// Rust / Garden get added later as another entry like <see cref="BiomeKitBuilder.Program"/>.</summary>
    public sealed class BiomeKit
    {
        public string Name;
        public string Root;           // Assets/Ronin7/Art/Biomes/<Name>
        public string[] SlotMaterials; // indexed by KitSlot
        public Color EmissionTint;    // HDR, multiplies the AI base map used as emission map
        public Color DecalColor;      // HDR emissive tint of the decal atlas (black = not emissive)
        public Color DecalBase = new Color(0.2f, 0.8f, 1f, 1f); // base colour multiplied over the atlas
        public Func<int, byte[]> DecalAtlas; // seed -> 1024x1024 PNG, 4x4 cells of 256 px
        /// <summary>false: the AI base maps double as emission maps (Program, black-backed). true: the floor is not
        /// emissive and the trim's emission map is a derived mask of its bright amber pixels (Rust lamp slits).</summary>
        public bool MaskedEmission;
        /// <summary>MaskedEmission only: base-map pixel -> emission mask. Trim defaults to the Rust lamp mask; a null
        /// floor mask leaves the floor non-emissive.</summary>
        public Func<Color, Color> TrimMask, FloorMask;
        /// <summary>Procedural wall trim, null = AI base map. The argument picks the hero wall's version (<see cref="FeatureMat"/>).</summary>
        public Func<bool, byte[]> TrimPng;
        public string FeatureMat => SlotMaterials[(int)KitSlot.Trim].Replace(".mat", "_Feature.mat");
        public float Smoothness = 0.6f, Metallic = 0.5f;
        /// <summary>RoomShellBuilder's default (Program-style) path: fixture / alcove light and sun. Defaults = Program's.</summary>
        public Color Light = new Color(0.25f, 0.85f, 1f), Sun = new Color(0.7f, 0.8f, 1f);
        public float SunIntensity = 0.6f;
        public KitPiece[] Pieces;
        /// <summary>N0-12/14: PaintA, PaintB, PaintC, Flow (HDR glow). Null = the kit has no new rooms or dressing yet.</summary>
        public Color[] Extra;
        public string SlotMat(KitSlot s) => s <= KitSlot.Decal ? SlotMaterials[(int)s] : $"{Root}/Materials/{Name}_{s}.mat";
        public string MeshDir => Root + "/Meshes";
        public string PrefabDir => Root + "/Prefabs";
        public string PrefabPath(KitPiece p) => $"{PrefabDir}/{Name}_{p.Name}.prefab";
    }

    /// <summary>
    /// P5-05 biome kit builder (Amendment 13.6, hybrid): structural pieces built here to the kit-table
    /// triangle targets and skinned with the Unity AI materials already in the biome's Materials/ folder.
    /// Idempotent: mesh assets are refilled in place and prefabs overwritten, so GUIDs (and scene refs) survive.
    /// </summary>
    public static partial class BiomeKitBuilder
    {
        private const string NeonMat = "Assets/Ronin7/Art/Materials/Mat_CyberNeon_Cyan.mat";
        private const string ProgramRoot = "Assets/Ronin7/Art/Biomes/Program";

        public static readonly BiomeKit Program = new BiomeKit
        {
            Name = "Program",
            Extra = new[] { new Color(0.12f, 0.5f, 0.62f), new Color(0.5f, 0.55f, 0.62f), new Color(0.12f, 0.15f, 0.2f), new Color(0.4f, 2.6f, 3.4f) },
            Root = ProgramRoot,
            SlotMaterials = new[]
            {
                ProgramRoot + "/Materials/Program_HexFloor.mat",
                ProgramRoot + "/Materials/Program_RackTrim.mat",
                NeonMat,
                ProgramRoot + "/Materials/Program_Decals.mat",
            },
            EmissionTint = new Color(0.9f, 1f, 1f) * 1.2f,
            DecalColor = new Color(0.15f, 0.85f, 1f) * 2f,
            DecalAtlas = DecalAtlasPng,
            Pieces = new[]
            {
                new KitPiece { Name = "Floor_A", Size = new Vector3(2, 0.1f, 2), MaxTris = 150, Build = m => FloorPlain(m) },
                new KitPiece { Name = "Floor_B", Size = new Vector3(2, 0.1f, 2), MaxTris = 150, Build = m => FloorInset(m) },
                new KitPiece { Name = "Floor_C", Size = new Vector3(2, 0.1f, 2), MaxTris = 150, Build = m => FloorQuads(m) },
                new KitPiece { Name = "Wall_Straight", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 1000, Occluder = true,
                    Build = m => RackWall(m, false) },
                new KitPiece { Name = "Wall_Corner", Size = new Vector3(4, 4.5f, 4), MaxTris = 1000, Occluder = true,
                    Colliders = new[] { B(-2, 0, -2, 2, 4.5f, -1.5f), B(-2, 0, -2, -1.5f, 4.5f, 2) },
                    Build = WallCorner },
                new KitPiece { Name = "Wall_Door", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 1000, Occluder = true,
                    Colliders = new[] { B(-2, 0, -0.25f, -1, 4.5f, 0.25f), B(1, 0, -0.25f, 2, 4.5f, 0.25f), B(-1, 3, -0.25f, 1, 4.5f, 0.25f) },
                    Build = m => RackWall(m, true) },
                new KitPiece { Name = "Pillar", Size = new Vector3(0.9f, 4.5f, 0.9f), MaxTris = 400, Occluder = true, Build = Pillar },
                new KitPiece { Name = "RoofRing_Segment", Size = new Vector3(4, 0.15f, 1.5f), MaxTris = 400, Build = RoofSegment },
                new KitPiece { Name = "LightBar", Size = new Vector3(1.5f, 0.06f, 0.11f), MaxTris = 100,
                    Mount = new Vector3(0, 0, 0.2f), Build = LightBar },
                new KitPiece { Name = "HoloGlyph", Size = new Vector3(1, 1.5f, 0.04f), MaxTris = 100, Build = HoloGlyph },
                // HERO: the user's Unity AI image->3D eye core (A13.6). Pivot bottom-centre, ~1.5 m. A pending retopo may
                // replace selected.glb in place; re-run this menu (+ the room shells) to pick it up. MaxTris drops with it.
                new KitPiece { Name = "Hero_EyeCore", Size = new Vector3(1.42f, 1.5f, 1.31f), MaxTris = 12000, HeroDiameter = 1.5f,
                    SourceModel = ProgramRoot + "/Raw/Program_Hero_EyeCore_AI_Assets/selected.glb" },
            },
        };

        private const string RustRoot = "Assets/Ronin7/Art/Biomes/Rust";
        private const string AmberNeonMat = "Assets/Ronin7/Art/Materials/Mat_CyberNeon_Amber.mat";

        /// <summary>Rust: Ash-World foundry (kit table, Rust column). Same slots / pivots / contracts as Program.</summary>
        public static readonly BiomeKit Rust = new BiomeKit
        {
            Name = "Rust",
            Root = RustRoot,
            SlotMaterials = new[]
            {
                RustRoot + "/Materials/Rust_GrateFloor.mat",
                RustRoot + "/Materials/Rust_BulkheadTrim.mat",
                AmberNeonMat,
                RustRoot + "/Materials/Rust_Decals.mat",
            },
            MaskedEmission = true,
            EmissionTint = new Color(1f, 0.85f, 0.7f) * 2.5f,
            DecalColor = Color.black,
            DecalBase = Color.white,
            DecalAtlas = RustDecalAtlasPng,
            Smoothness = 0.35f, Metallic = 0.6f,
            Extra = new[] { new Color(0.95f, 0.62f, 0.1f), new Color(0.72f, 0.17f, 0.1f), new Color(0.16f, 0.5f, 0.5f), new Color(4.2f, 1.7f, 0.5f) },
            Pieces = new[]
            {
                new KitPiece { Name = "Floor_A", Size = new Vector3(2, 0.1f, 2), MaxTris = 200, Build = m => FloorPlain(m) },
                new KitPiece { Name = "Floor_B", Size = new Vector3(2, 0.1f, 2), MaxTris = 200, Build = m => FloorInset(m) },
                new KitPiece { Name = "Floor_C", Size = new Vector3(2, 0.1f, 2), MaxTris = 200, Build = m => FloorQuads(m) },
                new KitPiece { Name = "Wall_Straight", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 1500, Occluder = true,
                    Build = m => BulkheadWall(m, false) },
                new KitPiece { Name = "Wall_Corner", Size = new Vector3(4, 4.5f, 4), MaxTris = 1500, Occluder = true,
                    Colliders = new[] { B(-2, 0, -2, 2, 4.5f, -1.5f), B(-2, 0, -2, -1.5f, 4.5f, 2) },
                    Build = m => Corner(m, k => BulkheadWall(k, false)) },
                new KitPiece { Name = "Wall_Door", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 1500, Occluder = true,
                    Colliders = new[] { B(-2, 0, -0.25f, -1, 4.5f, 0.25f), B(1, 0, -0.25f, 2, 4.5f, 0.25f), B(-1, 3, -0.25f, 1, 4.5f, 0.25f) },
                    Build = m => BulkheadWall(m, true) },
                new KitPiece { Name = "Pillar", Size = new Vector3(0.8f, 4.5f, 0.8f), MaxTris = 600, Occluder = true, Build = IBeam },
                new KitPiece { Name = "RoofRing_Segment", Size = new Vector3(4, 0.2f, 1.5f), MaxTris = 400, Build = SkylightSegment },
                new KitPiece { Name = "Gantry_Beam", Size = new Vector3(4, 0.6f, 0.4f), MaxTris = 200, Build = GantryBeam },
                new KitPiece { Name = "CraneHoist", Size = new Vector3(0.8f, 2.6f, 0.6f), MaxTris = 300, Build = CraneHoist },
                new KitPiece { Name = "SodiumCage", Size = new Vector3(0.24f, 0.4f, 0.31f), MaxTris = 200,
                    Mount = new Vector3(0, 0, 0.45f), Build = SodiumCage },
                // Animated piece (mesh only for now): the rotor needs its own transform before it can spin
                // (gate it with LightBudget.ShouldAnimate).
                new KitPiece { Name = "VentFan", Size = new Vector3(1.2f, 1.2f, 0.25f), MaxTris = 400, Build = VentFan },
                // HERO: the user's image->3D broken mech once Raw/.../selected.glb exists; until then a kneeling block
                // placeholder (Build). Either way probe-lit, max dimension 2.5 m, pivot bottom-centre, same prefab path.
                new KitPiece { Name = "Hero_BrokenMech", Size = new Vector3(2.1f, 2.5f, 2.3f), MaxTris = 11600, HeroDiameter = 2.5f,
                    SourceModel = RustRoot + "/Raw/Rust_Hero_BrokenMech_AI_Assets/selected.glb", Build = BrokenMechPlaceholder },
            },
        };

        private const string GardenRoot = "Assets/Ronin7/Art/Biomes/Garden";
        private const string GreenNeonMat = "Assets/Ronin7/Art/Materials/Mat_CyberNeon_Green.mat";
        /// <summary>Garden atlas column 0 (u 0-0.25, full height) = the AI vine card; columns 1-3 = floor decals.</summary>
        private static readonly Rect VineUV = new Rect(0, 0, 0.25f, 1);

        /// <summary>Garden: Silent Garden bio-dome (kit table, Garden column). Slot 4 is the alpha-clip foliage material;
        /// its atlas also carries the floor decals (petals / puddles / lichen), so the kit stays at 4 materials.</summary>
        public static readonly BiomeKit Garden = new BiomeKit
        {
            Name = "Garden",
            Extra = new[] { new Color(0.55f, 0.57f, 0.52f), new Color(0.2f, 0.5f, 0.2f), new Color(0.3f, 0.2f, 0.13f), new Color(0.7f, 3f, 1.3f) },
            Root = GardenRoot,
            SlotMaterials = new[]
            {
                GardenRoot + "/Materials/Garden_MossStone.mat",
                GardenRoot + "/Materials/Garden_LatticeTrim.mat",
                GreenNeonMat,
                GardenRoot + "/Materials/Garden_Foliage.mat",
            },
            MaskedEmission = true,
            FloorMask = LichenMask,
            TrimMask = PodMask,
            EmissionTint = new Color(0.6f, 1.2f, 0.7f) * 0.8f,
            DecalColor = Color.black,
            DecalBase = Color.white,
            DecalAtlas = GardenAtlasPng,
            Smoothness = 0.3f, Metallic = 0f,
            Pieces = new[]
            {
                new KitPiece { Name = "Floor_A", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => Slabs(m, 0) },
                new KitPiece { Name = "Floor_B", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => Slabs(m, 1) },
                new KitPiece { Name = "Floor_C", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => Slabs(m, 2) },
                new KitPiece { Name = "Wall_Straight", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 1200, Occluder = true,
                    Build = m => LatticeWall(m, false) },
                new KitPiece { Name = "Wall_Corner", Size = new Vector3(4, 4.5f, 4), MaxTris = 1200, Occluder = true,
                    Colliders = new[] { B(-2, 0, -2, 2, 4.5f, -1.5f), B(-2, 0, -2, -1.5f, 4.5f, 2) },
                    Build = m => Corner(m, k => LatticeWall(k, false)) },
                new KitPiece { Name = "Wall_Door", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 1200, Occluder = true,
                    Colliders = new[] { B(-2, 0, -0.25f, -1, 4.5f, 0.25f), B(1, 0, -0.25f, 2, 4.5f, 0.25f), B(-1, 3, -0.25f, 1, 4.5f, 0.25f) },
                    Build = m => LatticeWall(m, true) },
                new KitPiece { Name = "Pillar", Size = new Vector3(2, 4.2f, 0.4f), MaxTris = 1500, Build = TrellisArch },
                new KitPiece { Name = "RoofRing_Segment", Size = new Vector3(4, 1.26f, 1.7f), MaxTris = 400, Build = DomeRibs },
                new KitPiece { Name = "PodCluster", Size = new Vector3(0.37f, 0.75f, 0.21f), MaxTris = 300,
                    Mount = new Vector3(0, 0, 0.4f), Build = PodCluster },
                // Animated piece: vine cards, vertex colour R = sway weight (top 0 -> tip 1) for the later vertex sway
                // (gate it with LightBudget.ShouldAnimate). Pivot = top centre.
                new KitPiece { Name = "VineCards", Size = new Vector3(1.15f, 2.6f, 0.1f), MaxTris = 100, Build = VineCards },
                // HERO: the user's image->3D bioluminescent tree once Raw/.../selected.glb exists; until then a low-poly
                // placeholder (Build). Probe-lit, max dimension 3.5 m, pivot bottom-centre, same prefab path.
                new KitPiece { Name = "Hero_BioTree", Size = new Vector3(2.8f, 3.5f, 2.8f), MaxTris = 8800, HeroDiameter = 3.5f,
                    SourceModel = GardenRoot + "/Raw/Garden_Hero_BioTree_AI_Assets/selected.glb", Build = BioTreePlaceholder },
            },
        };

        private const string IronDojoRoot = "Assets/Ronin7/Art/Biomes/IronDojo";
        private const string RedNeonMat = "Assets/Ronin7/Art/Materials/Mat_CyberNeon_Red.mat";

        /// <summary>Iron Dojo (P13-08, A18.4 red/white): lacquered plank floor, glowing shoji lattice walls, red neon.
        /// Credit-free: both base maps are generated in code (<see cref="IronDojoFloorPng"/>, <see cref="IronDojoTrimPng"/>);
        /// the shoji paper is the trim's emission (LampMask), the floor is not emissive. Hero = procedural torii placeholder.</summary>
        public static readonly BiomeKit IronDojo = new BiomeKit
        {
            Name = "IronDojo",
            Extra = new[] { new Color(0.68f, 0.09f, 0.08f), new Color(0.86f, 0.8f, 0.68f), new Color(0.16f, 0.1f, 0.08f), new Color(4f, 1.5f, 0.5f) },
            Root = IronDojoRoot,
            SlotMaterials = new[]
            {
                IronDojoRoot + "/Materials/IronDojo_PlankFloor.mat",
                IronDojoRoot + "/Materials/IronDojo_ShojiTrim.mat",
                RedNeonMat,
                IronDojoRoot + "/Materials/IronDojo_Decals.mat",
            },
            MaskedEmission = true,
            EmissionTint = new Color(1f, 0.8f, 0.6f) * 0.7f,
            DecalColor = new Color(1f, 0.15f, 0.1f) * 1.5f,
            DecalBase = new Color(1f, 0.3f, 0.25f, 1f),
            DecalAtlas = DecalAtlasPng,
            Smoothness = 0.45f, Metallic = 0.1f,
            Light = new Color(1f, 0.5f, 0.35f), Sun = new Color(1f, 0.93f, 0.85f), SunIntensity = 0.6f,
            Pieces = new[]
            {
                new KitPiece { Name = "Floor_A", Size = new Vector3(2, 0.1f, 2), MaxTris = 150, Build = m => FloorPlain(m) },
                new KitPiece { Name = "Floor_B", Size = new Vector3(2, 0.1f, 2), MaxTris = 150, Build = m => FloorInset(m) },
                new KitPiece { Name = "Floor_C", Size = new Vector3(2, 0.1f, 2), MaxTris = 150, Build = m => FloorQuads(m) },
                new KitPiece { Name = "Wall_Straight", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 1200, Occluder = true,
                    Build = m => LatticeWall(m, false) },
                new KitPiece { Name = "Wall_Corner", Size = new Vector3(4, 4.5f, 4), MaxTris = 1200, Occluder = true,
                    Colliders = new[] { B(-2, 0, -2, 2, 4.5f, -1.5f), B(-2, 0, -2, -1.5f, 4.5f, 2) },
                    Build = m => Corner(m, k => LatticeWall(k, false)) },
                new KitPiece { Name = "Wall_Door", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 1200, Occluder = true,
                    Colliders = new[] { B(-2, 0, -0.25f, -1, 4.5f, 0.25f), B(1, 0, -0.25f, 2, 4.5f, 0.25f), B(-1, 3, -0.25f, 1, 4.5f, 0.25f) },
                    Build = m => LatticeWall(m, true) },
                new KitPiece { Name = "Pillar", Size = new Vector3(0.9f, 4.5f, 0.9f), MaxTris = 400, Occluder = true, Build = DojoPillar },
                new KitPiece { Name = "RoofRing_Segment", Size = new Vector3(4, 0.15f, 1.5f), MaxTris = 400, Build = RoofSegment },
                new KitPiece { Name = "LightBar", Size = new Vector3(1.5f, 0.06f, 0.11f), MaxTris = 100,
                    Mount = new Vector3(0, 0, 0.2f), Build = LightBar },
                new KitPiece { Name = "HoloGlyph", Size = new Vector3(1, 1.5f, 0.04f), MaxTris = 100, Build = HoloGlyph },
                // HERO: AI image->3D model; without it the build falls back to a red-neon torii made of blocks (same prefab path).
                new KitPiece { Name = "Hero_Torii", Size = new Vector3(3.3f, 3.5f, 0.5f), MaxTris = 10000, HeroDiameter = 3.5f, HeroSmoothness = 0.45f, HeroGlow = NeonTubes, HeroGlowTint = new Color(3f, 0.2f, 0.12f),
                    SourceModel = IronDojoRoot + "/Raw/IronDojo_Hero_Torii_AI_Assets/selected.glb", Build = ToriiPlaceholder },
            },
        };

        [MenuItem("Tools/Space Samurai/Art/Build Biome Kit/Iron Dojo", priority = 20)]
        public static void BuildIronDojo()
        {
            EditorUtil.EnsureFolder(IronDojoRoot + "/Materials");
            EditorUtil.EnsureFolder(IronDojoRoot + "/Textures");
            ProceduralLitMat(IronDojo.SlotMaterials[(int)KitSlot.Floor], IronDojoRoot + "/Textures/IronDojo_PlankFloor.png", IronDojoFloorPng());
            ProceduralLitMat(IronDojo.SlotMaterials[(int)KitSlot.Trim], IronDojoRoot + "/Textures/IronDojo_ShojiTrim.png", IronDojoTrimPng());
            // Red neon: a CyberNeon variant (same shader as the cyan strips).
            if (AssetDatabase.LoadAssetAtPath<Material>(RedNeonMat) == null) AssetDatabase.CopyAsset(NeonMat, RedNeonMat);
            var red = AssetDatabase.LoadAssetAtPath<Material>(RedNeonMat);
            red.SetColor("_BaseColor", new Color(0.07f, 0.01f, 0.01f));
            // 2.5 (was 6): at 6 the torii blew out to pale pink under bloom; this reads red.
            red.SetColor("_EmissionColor", new Color(2.5f, 0.19f, 0.15f));
            red.SetColor("_FresnelColor", new Color(1.25f, 0.15f, 0.1f));
            EditorUtility.SetDirty(red);
            Build(IronDojo);
        }

        private const string BoneCanyonRoot = "Assets/Ronin7/Art/Biomes/BoneCanyon";
        private const string IvoryNeonMat = "Assets/Ronin7/Art/Materials/Mat_CyberNeon_Ivory.mat";

        /// <summary>Bone Canyon (P13-08, A18.4 ivory/dust): sandstone flagstones, layered strata walls with amber lantern
        /// niches (the trim's only emission, LampMask), vertebra pillars, ivory neon. Credit-free base maps
        /// (<see cref="BoneCanyonFloorPng"/>, <see cref="BoneCanyonTrimPng"/>). Hero = procedural ribcage placeholder.
        /// Bright sky (exposure 0.35): warm sun, modest neon so bloom doesn't blow it out.</summary>
        public static readonly BiomeKit BoneCanyon = new BiomeKit
        {
            Name = "BoneCanyon",
            Extra = new[] { new Color(0.88f, 0.82f, 0.68f), new Color(0.68f, 0.4f, 0.24f), new Color(0.36f, 0.25f, 0.17f), new Color(3f, 1.7f, 0.6f) },
            TrimPng = BoneCanyonTrimPng,
            Root = BoneCanyonRoot,
            SlotMaterials = new[]
            {
                BoneCanyonRoot + "/Materials/BoneCanyon_DustFloor.mat",
                BoneCanyonRoot + "/Materials/BoneCanyon_StrataTrim.mat",
                IvoryNeonMat,
                BoneCanyonRoot + "/Materials/BoneCanyon_Decals.mat",
            },
            MaskedEmission = true,
            EmissionTint = new Color(1f, 0.8f, 0.55f) * 1.5f,
            DecalColor = new Color(1f, 0.7f, 0.35f) * 1.2f,
            DecalBase = new Color(1f, 0.85f, 0.6f, 1f),
            DecalAtlas = DecalAtlasPng,
            Smoothness = 0.2f, Metallic = 0f,
            Light = new Color(1f, 0.78f, 0.5f), Sun = new Color(1f, 0.92f, 0.78f), SunIntensity = 0.9f,
            Pieces = new[]
            {
                new KitPiece { Name = "Floor_A", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => Slabs(m, 0) },
                new KitPiece { Name = "Floor_B", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => Slabs(m, 1) },
                new KitPiece { Name = "Floor_C", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => Slabs(m, 2) },
                new KitPiece { Name = "Wall_Straight", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 600, Occluder = true,
                    Build = m => StrataWall(m, false) },
                new KitPiece { Name = "Wall_Corner", Size = new Vector3(4, 4.5f, 4), MaxTris = 1200, Occluder = true,
                    Colliders = new[] { B(-2, 0, -2, 2, 4.5f, -1.5f), B(-2, 0, -2, -1.5f, 4.5f, 2) },
                    Build = m => Corner(m, k => StrataWall(k, false)) },
                new KitPiece { Name = "Wall_Door", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 600, Occluder = true,
                    Colliders = new[] { B(-2, 0, -0.25f, -1, 4.5f, 0.25f), B(1, 0, -0.25f, 2, 4.5f, 0.25f), B(-1, 3, -0.25f, 1, 4.5f, 0.25f) },
                    Build = m => StrataWall(m, true) },
                new KitPiece { Name = "Pillar", Size = new Vector3(0.9f, 4.5f, 0.9f), MaxTris = 700, Occluder = true, Build = VertebraPillar },
                new KitPiece { Name = "RoofRing_Segment", Size = new Vector3(4, 0.15f, 1.5f), MaxTris = 400, Build = RoofSegment },
                new KitPiece { Name = "LightBar", Size = new Vector3(1.5f, 0.06f, 0.11f), MaxTris = 100,
                    Mount = new Vector3(0, 0, 0.2f), Build = LightBar },
                new KitPiece { Name = "HoloGlyph", Size = new Vector3(1, 1.5f, 0.04f), MaxTris = 100, Build = HoloGlyph },
                // HERO: AI image->3D model; without it the build falls back to a bone ribcage made of blocks (same prefab path).
                new KitPiece { Name = "Hero_Ribcage", Size = new Vector3(3.5f, 2.5f, 1.8f), MaxTris = 10000, HeroDiameter = 3.5f, HeroSmoothness = 0.2f, HeroYaw = 90f,
                    SourceModel = BoneCanyonRoot + "/Raw/BoneCanyon_Hero_Ribcage_AI_Assets/selected.glb", Build = RibcagePlaceholder },
            },
        };

        [MenuItem("Tools/Space Samurai/Art/Build Biome Kit/Bone Canyon", priority = 20)]
        public static void BuildBoneCanyon()
        {
            EditorUtil.EnsureFolder(BoneCanyonRoot + "/Materials");
            EditorUtil.EnsureFolder(BoneCanyonRoot + "/Textures");
            ProceduralLitMat(BoneCanyon.SlotMaterials[(int)KitSlot.Floor], BoneCanyonRoot + "/Textures/BoneCanyon_DustFloor.png", BoneCanyonFloorPng());
            SaveTrim(BoneCanyon);
            if (AssetDatabase.LoadAssetAtPath<Material>(IvoryNeonMat) == null) AssetDatabase.CopyAsset(NeonMat, IvoryNeonMat);
            var ivory = AssetDatabase.LoadAssetAtPath<Material>(IvoryNeonMat);
            ivory.SetColor("_BaseColor", new Color(0.08f, 0.07f, 0.05f));
            ivory.SetColor("_EmissionColor", new Color(2.2f, 1.9f, 1.4f));
            ivory.SetColor("_FresnelColor", new Color(1.1f, 0.95f, 0.7f));
            EditorUtility.SetDirty(ivory);
            Build(BoneCanyon);
        }

        private const string NinefoldRoot = "Assets/Ronin7/Art/Biomes/NinefoldMines";
        private const string VioletNeonMat = "Assets/Ronin7/Art/Materials/Mat_CyberNeon_Violet.mat";

        /// <summary>Ninefold Mines (P13-08, A18.4 violet crystal mine): dark granite floor, rough-hewn rock walls with glowing
        /// violet crystal veins (the trim's only emission, <see cref="CrystalMask"/>) and protruding violet shards, timber-capped
        /// rock pillars, violet neon. Credit-free base maps (<see cref="NinefoldFloorPng"/>, <see cref="NinefoldTrimPng"/>).
        /// Hero = procedural crystal-cluster placeholder. Underground: dim cool sun, violet fixtures.</summary>
        public static readonly BiomeKit NinefoldMines = new BiomeKit
        {
            Name = "NinefoldMines",
            Extra = new[] { new Color(0.52f, 0.28f, 0.85f), new Color(0.42f, 0.36f, 0.44f), new Color(0.24f, 0.17f, 0.15f), new Color(2.3f, 0.9f, 4f) },
            TrimPng = NinefoldTrimPng,
            Root = NinefoldRoot,
            SlotMaterials = new[]
            {
                NinefoldRoot + "/Materials/NinefoldMines_GraniteFloor.mat",
                NinefoldRoot + "/Materials/NinefoldMines_VeinRock.mat",
                VioletNeonMat,
                NinefoldRoot + "/Materials/NinefoldMines_Decals.mat",
            },
            MaskedEmission = true,
            TrimMask = CrystalMask,
            EmissionTint = Color.white * 2f,
            DecalColor = new Color(0.8f, 0.35f, 1f) * 1.2f,
            DecalBase = new Color(0.75f, 0.5f, 1f, 1f),
            DecalAtlas = DecalAtlasPng,
            Smoothness = 0.3f, Metallic = 0.1f,
            Light = new Color(0.72f, 0.45f, 1f), Sun = new Color(0.62f, 0.58f, 0.85f), SunIntensity = 0.6f,
            Pieces = new[]
            {
                new KitPiece { Name = "Floor_A", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => Slabs(m, 0) },
                new KitPiece { Name = "Floor_B", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => Slabs(m, 1) },
                new KitPiece { Name = "Floor_C", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => Slabs(m, 2) },
                new KitPiece { Name = "Wall_Straight", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 700, Occluder = true,
                    Build = m => MineWall(m, false) },
                new KitPiece { Name = "Wall_Corner", Size = new Vector3(4, 4.5f, 4), MaxTris = 1400, Occluder = true,
                    Colliders = new[] { B(-2, 0, -2, 2, 4.5f, -1.5f), B(-2, 0, -2, -1.5f, 4.5f, 2) },
                    Build = m => Corner(m, k => MineWall(k, false)) },
                new KitPiece { Name = "Wall_Door", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 700, Occluder = true,
                    Colliders = new[] { B(-2, 0, -0.25f, -1, 4.5f, 0.25f), B(1, 0, -0.25f, 2, 4.5f, 0.25f), B(-1, 3, -0.25f, 1, 4.5f, 0.25f) },
                    Build = m => MineWall(m, true) },
                new KitPiece { Name = "Pillar", Size = new Vector3(0.9f, 4.5f, 0.9f), MaxTris = 500, Occluder = true, Build = MinePillar },
                new KitPiece { Name = "RoofRing_Segment", Size = new Vector3(4, 0.15f, 1.5f), MaxTris = 400, Build = RoofSegment },
                new KitPiece { Name = "LightBar", Size = new Vector3(1.5f, 0.06f, 0.11f), MaxTris = 100,
                    Mount = new Vector3(0, 0, 0.2f), Build = LightBar },
                new KitPiece { Name = "HoloGlyph", Size = new Vector3(1, 1.5f, 0.04f), MaxTris = 100, Build = HoloGlyph },
                // HERO: AI image->3D model; without it the build falls back to a violet crystal-cluster made of blocks (same prefab path).
                new KitPiece { Name = "Hero_CrystalCluster", Size = new Vector3(3, 3, 3), MaxTris = 10000, HeroDiameter = 3f, HeroSmoothness = 0.7f, HeroGlow = Violet, HeroGlowTint = Color.white * 0.8f,
                    SourceModel = NinefoldRoot + "/Raw/NinefoldMines_Hero_CrystalCluster_AI_Assets/selected.glb", Build = CrystalClusterPlaceholder },
            },
        };

        [MenuItem("Tools/Space Samurai/Art/Build Biome Kit/Ninefold Mines", priority = 20)]
        public static void BuildNinefoldMines()
        {
            EditorUtil.EnsureFolder(NinefoldRoot + "/Materials");
            EditorUtil.EnsureFolder(NinefoldRoot + "/Textures");
            ProceduralLitMat(NinefoldMines.SlotMaterials[(int)KitSlot.Floor], NinefoldRoot + "/Textures/NinefoldMines_GraniteFloor.png", NinefoldFloorPng());
            SaveTrim(NinefoldMines);
            if (AssetDatabase.LoadAssetAtPath<Material>(VioletNeonMat) == null) AssetDatabase.CopyAsset(NeonMat, VioletNeonMat);
            var violet = AssetDatabase.LoadAssetAtPath<Material>(VioletNeonMat);
            violet.SetColor("_BaseColor", new Color(0.05f, 0.02f, 0.08f));
            violet.SetColor("_EmissionColor", new Color(0.9f, 0.22f, 1.6f)); // brighter blows out to pale lavender under bloom
            violet.SetColor("_FresnelColor", new Color(0.45f, 0.11f, 0.8f));
            EditorUtility.SetDirty(violet);
            Build(NinefoldMines);
        }

        /// <summary>The P13-12 kits' shared piece table: the standard names, sizes and colliders around a biome's own floor,
        /// wall, pillar and hero.</summary>
        private static KitPiece[] StandardPieces(Action<KitMesh, int> floor, Action<KitMesh, bool> wall, Action<KitMesh> pillar, KitPiece hero) => new[]
        {
            new KitPiece { Name = "Floor_A", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => floor(m, 0) },
            new KitPiece { Name = "Floor_B", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => floor(m, 1) },
            new KitPiece { Name = "Floor_C", Size = new Vector3(2, 0.1f, 2), MaxTris = 300, Build = m => floor(m, 2) },
            new KitPiece { Name = "Wall_Straight", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 700, Occluder = true, Build = m => wall(m, false) },
            new KitPiece { Name = "Wall_Corner", Size = new Vector3(4, 4.5f, 4), MaxTris = 1400, Occluder = true,
                Colliders = new[] { B(-2, 0, -2, 2, 4.5f, -1.5f), B(-2, 0, -2, -1.5f, 4.5f, 2) },
                Build = m => Corner(m, k => wall(k, false)) },
            new KitPiece { Name = "Wall_Door", Size = new Vector3(4, 4.5f, 0.5f), MaxTris = 700, Occluder = true,
                Colliders = new[] { B(-2, 0, -0.25f, -1, 4.5f, 0.25f), B(1, 0, -0.25f, 2, 4.5f, 0.25f), B(-1, 3, -0.25f, 1, 4.5f, 0.25f) },
                Build = m => wall(m, true) },
            new KitPiece { Name = "Pillar", Size = new Vector3(0.9f, 4.5f, 0.9f), MaxTris = 500, Occluder = true, Build = pillar },
            new KitPiece { Name = "RoofRing_Segment", Size = new Vector3(4, 0.15f, 1.5f), MaxTris = 400, Build = RoofSegment },
            new KitPiece { Name = "LightBar", Size = new Vector3(1.5f, 0.06f, 0.11f), MaxTris = 100, Mount = new Vector3(0, 0, 0.2f), Build = LightBar },
            new KitPiece { Name = "HoloGlyph", Size = new Vector3(1, 1.5f, 0.04f), MaxTris = 100, Build = HoloGlyph },
            hero,
        };

        /// <summary>CyberNeon colour variant (same shader as the cyan strips), created on first run.</summary>
        private static void NeonVariant(string path, Color baseColor, Color emission)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(path) == null) AssetDatabase.CopyAsset(NeonMat, path);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_EmissionColor", emission);
            mat.SetColor("_FresnelColor", emission * 0.5f);
            EditorUtility.SetDirty(mat);
        }

        private const string VelorumRoot = "Assets/Ronin7/Art/Biomes/Velorum";
        private const string MagentaNeonMat = "Assets/Ronin7/Art/Materials/Mat_CyberNeon_VelorumMagenta.mat";

        /// <summary>Velorum (P13-12, A18.4 gold/magenta auction house): dark marble floor with gold inlay, plum lacquer panels
        /// in gold frames, magenta neon and inlay lines (the trim's only emission, <see cref="MagentaMask"/>). Credit-free base
        /// maps. Hero = golden auction scales placeholder. The sky is dark, so the sun and warm fixtures carry the room.</summary>
        public static readonly BiomeKit Velorum = new BiomeKit
        {
            Name = "Velorum",
            Extra = new[] { new Color(0.9f, 0.65f, 0.22f), new Color(0.42f, 0.08f, 0.3f), new Color(0.15f, 0.08f, 0.14f), new Color(4f, 1.1f, 2.6f) },
            Root = VelorumRoot,
            SlotMaterials = new[]
            {
                VelorumRoot + "/Materials/Velorum_MarbleFloor.mat",
                VelorumRoot + "/Materials/Velorum_GiltPanel.mat",
                MagentaNeonMat,
                VelorumRoot + "/Materials/Velorum_Decals.mat",
            },
            MaskedEmission = true,
            TrimMask = MagentaMask,
            EmissionTint = Color.white * 2f,
            DecalColor = new Color(1f, 0.65f, 0.2f) * 1.3f,
            DecalBase = new Color(1f, 0.75f, 0.35f, 1f),
            DecalAtlas = DecalAtlasPng,
            Smoothness = 0.5f, Metallic = 0.2f,
            Light = new Color(1f, 0.72f, 0.42f), Sun = new Color(1f, 0.9f, 0.78f), SunIntensity = 1f,
            Pieces = StandardPieces((m, i) => { if (i == 0) FloorPlain(m); else if (i == 1) FloorInset(m); else FloorQuads(m); },
                VelorumWall, VelorumPillar,
                // HERO: AI image->3D model; without it the build falls back to a golden scales made of blocks (same prefab path).
                new KitPiece { Name = "Hero_AuctionScales", Size = new Vector3(3, 3, 3), MaxTris = 10000, HeroDiameter = 3f, HeroSmoothness = 0.6f, HeroMetallic = 0.4f, HeroGlow = Magenta, HeroGlowTint = Color.white * 2f,
                    SourceModel = VelorumRoot + "/Raw/Velorum_Hero_AuctionScales_AI_Assets/selected.glb", Build = ScalesPlaceholder }),
        };

        [MenuItem("Tools/Space Samurai/Art/Build Biome Kit/Velorum", priority = 20)]
        public static void BuildVelorum()
        {
            EditorUtil.EnsureFolder(VelorumRoot + "/Materials");
            EditorUtil.EnsureFolder(VelorumRoot + "/Textures");
            ProceduralLitMat(Velorum.SlotMaterials[(int)KitSlot.Floor], VelorumRoot + "/Textures/Velorum_MarbleFloor.png", VelorumFloorPng());
            ProceduralLitMat(Velorum.SlotMaterials[(int)KitSlot.Trim], VelorumRoot + "/Textures/Velorum_GiltPanel.png", VelorumTrimPng());
            NeonVariant(MagentaNeonMat, new Color(0.08f, 0.01f, 0.05f), new Color(2.2f, 0.15f, 0.8f));
            Build(Velorum);
        }

        private const string TideRoot = "Assets/Ronin7/Art/Biomes/Tide";
        private const string BlueNeonMat = "Assets/Ronin7/Art/Materials/Mat_CyberNeon_TideBlue.mat";

        /// <summary>The Tide (P13-12, A18.4 deep blue): wet deck-plate floor, riveted hull walls with glowing portholes (the
        /// trim's only emission, <see cref="PortholeMask"/>), blue neon. Credit-free base maps. Hero = diving-bell placeholder.</summary>
        public static readonly BiomeKit Tide = new BiomeKit
        {
            Name = "Tide",
            Extra = new[] { new Color(0.85f, 0.42f, 0.2f), new Color(0.72f, 0.55f, 0.25f), new Color(0.13f, 0.22f, 0.32f), new Color(0.4f, 1.7f, 3.8f) },
            Root = TideRoot,
            SlotMaterials = new[]
            {
                TideRoot + "/Materials/Tide_DeckFloor.mat",
                TideRoot + "/Materials/Tide_HullPlate.mat",
                BlueNeonMat,
                TideRoot + "/Materials/Tide_Decals.mat",
            },
            MaskedEmission = true,
            TrimMask = PortholeMask,
            EmissionTint = Color.white * 1.2f,
            DecalColor = new Color(0.25f, 0.5f, 1f) * 1.3f,
            DecalBase = new Color(0.4f, 0.75f, 1f, 1f),
            DecalAtlas = DecalAtlasPng,
            Smoothness = 0.65f, Metallic = 0.3f,
            Light = new Color(0.4f, 0.72f, 1f), Sun = new Color(0.72f, 0.86f, 1f), SunIntensity = 0.9f,
            Pieces = StandardPieces((m, i) => { if (i == 0) FloorPlain(m); else if (i == 1) FloorInset(m); else FloorQuads(m); },
                HullWall, HullPillar,
                // HERO: AI image->3D model; without it the build falls back to a diving-bell made of blocks (same prefab path).
                new KitPiece { Name = "Hero_DivingBell", Size = new Vector3(2.6f, 3.2f, 2.6f), MaxTris = 10000, HeroDiameter = 3.2f, HeroSmoothness = 0.5f, HeroMetallic = 0.3f, HeroGlow = Portholes, HeroGlowTint = Color.white * 1.3f,
                    SourceModel = TideRoot + "/Raw/Tide_Hero_DivingBell_AI_Assets/selected.glb", Build = DivingBellPlaceholder }),
        };

        [MenuItem("Tools/Space Samurai/Art/Build Biome Kit/The Tide", priority = 20)]
        public static void BuildTide()
        {
            EditorUtil.EnsureFolder(TideRoot + "/Materials");
            EditorUtil.EnsureFolder(TideRoot + "/Textures");
            ProceduralLitMat(Tide.SlotMaterials[(int)KitSlot.Floor], TideRoot + "/Textures/Tide_DeckFloor.png", TideFloorPng());
            ProceduralLitMat(Tide.SlotMaterials[(int)KitSlot.Trim], TideRoot + "/Textures/Tide_HullPlate.png", TideTrimPng());
            NeonVariant(BlueNeonMat, new Color(0.01f, 0.03f, 0.08f), new Color(0.08f, 0.3f, 2.2f));
            Build(Tide);
        }

        private const string ThroneRoot = "Assets/Ronin7/Art/Biomes/ObsidianThrone";
        private const string CrimsonNeonMat = "Assets/Ronin7/Art/Materials/Mat_CyberNeon_Crimson.mat";

        /// <summary>Obsidian Throne (P13-12, A18.4 crimson/black): polished black-glass slabs, faceted obsidian walls with broken
        /// crimson cracks (the trim's only emission, <see cref="CrimsonMask"/>), crimson neon. Credit-free base maps. Hero = throne
        /// placeholder. The sky is dark: a strong neutral sun and mid-grey facets keep the room readable.</summary>
        public static readonly BiomeKit ObsidianThrone = new BiomeKit
        {
            Name = "ObsidianThrone",
            Extra = new[] { new Color(0.62f, 0.07f, 0.08f), new Color(0.2f, 0.18f, 0.23f), new Color(0.09f, 0.08f, 0.1f), new Color(4.2f, 0.6f, 0.35f) },
            TrimPng = ObsidianTrimPng,
            Root = ThroneRoot,
            SlotMaterials = new[]
            {
                ThroneRoot + "/Materials/ObsidianThrone_GlassFloor.mat",
                ThroneRoot + "/Materials/ObsidianThrone_FacetRock.mat",
                CrimsonNeonMat,
                ThroneRoot + "/Materials/ObsidianThrone_Decals.mat",
            },
            MaskedEmission = true,
            TrimMask = CrimsonMask,
            EmissionTint = Color.white * 2f,
            DecalColor = new Color(1f, 0.12f, 0.12f) * 1.4f,
            DecalBase = new Color(1f, 0.3f, 0.28f, 1f),
            DecalAtlas = DecalAtlasPng,
            Smoothness = 0.7f, Metallic = 0.1f,
            Light = new Color(1f, 0.42f, 0.34f), Sun = new Color(1f, 0.9f, 0.88f), SunIntensity = 1.3f,
            Pieces = StandardPieces(Slabs, ObsidianWall, ObsidianPillar,
                // HERO: AI image->3D model; without it the build falls back to a throne made of blocks (same prefab path).
                new KitPiece { Name = "Hero_Throne", Size = new Vector3(3, 3.4f, 2.6f), MaxTris = 10000, HeroDiameter = 3.4f, HeroSmoothness = 0.75f, HeroGlow = Embers, HeroGlowTint = new Color(3f, 1.5f, 1.2f),
                    SourceModel = ThroneRoot + "/Raw/ObsidianThrone_Hero_Throne_AI_Assets/selected.glb", Build = ThronePlaceholder }),
        };

        [MenuItem("Tools/Space Samurai/Art/Build Biome Kit/Obsidian Throne", priority = 20)]
        public static void BuildObsidianThrone()
        {
            EditorUtil.EnsureFolder(ThroneRoot + "/Materials");
            EditorUtil.EnsureFolder(ThroneRoot + "/Textures");
            ProceduralLitMat(ObsidianThrone.SlotMaterials[(int)KitSlot.Floor], ThroneRoot + "/Textures/ObsidianThrone_GlassFloor.png", ObsidianFloorPng());
            SaveTrim(ObsidianThrone);
            NeonVariant(CrimsonNeonMat, new Color(0.08f, 0.004f, 0.006f), new Color(2.1f, 0.04f, 0.06f));
            Build(ObsidianThrone);
        }

        [MenuItem("Tools/Space Samurai/Art/Build Biome Kit/Garden", priority = 20)]
        public static void BuildGarden()
        {
            // Green glow pods: a CyberNeon variant (same shader as the cyan strips).
            if (AssetDatabase.LoadAssetAtPath<Material>(GreenNeonMat) == null) AssetDatabase.CopyAsset(NeonMat, GreenNeonMat);
            var green = AssetDatabase.LoadAssetAtPath<Material>(GreenNeonMat);
            green.SetColor("_BaseColor", new Color(0.02f, 0.07f, 0.03f));
            green.SetColor("_EmissionColor", new Color(0.25f, 1.6f, 0.45f));
            green.SetColor("_FresnelColor", new Color(0.15f, 0.9f, 0.3f));
            EditorUtility.SetDirty(green);
            Build(Garden);
        }

        [MenuItem("Tools/Space Samurai/Art/Build Biome Kit/Program", priority = 20)]
        public static void BuildProgram() => Build(Program);

        [MenuItem("Tools/Space Samurai/Art/Build Biome Kit/Rust", priority = 20)]
        public static void BuildRust()
        {
            // Amber sodium glow: a CyberNeon variant (same shader as the cyan strips).
            if (AssetDatabase.LoadAssetAtPath<Material>(AmberNeonMat) == null) AssetDatabase.CopyAsset(NeonMat, AmberNeonMat);
            var amber = AssetDatabase.LoadAssetAtPath<Material>(AmberNeonMat);
            amber.SetColor("_BaseColor", new Color(0.07f, 0.035f, 0f));
            amber.SetColor("_EmissionColor", new Color(7.5f, 3.4f, 0.4f));
            amber.SetColor("_FresnelColor", new Color(3.5f, 1.6f, 0.2f));
            EditorUtility.SetDirty(amber);
            Build(Rust);
        }

        public static void Build(BiomeKit kit)
        {
            EditorUtil.EnsureFolder(kit.MeshDir);
            EditorUtil.EnsureFolder(kit.PrefabDir);
            EditorUtil.EnsureFolder(kit.Root + "/Textures");
            PrepareMaterials(kit);
            var mats = new Material[4];
            for (int i = 0; i < 4; i++) mats[i] = AssetDatabase.LoadAssetAtPath<Material>(kit.SlotMaterials[i]);

            int totalTris = 0;
            foreach (var piece in kit.Pieces)
            {
                if (piece.SourceModel != null && (piece.Build == null || AssetDatabase.LoadAssetAtPath<GameObject>(piece.SourceModel) != null))
                {
                    var hero = SaveHeroMesh(kit, piece, out var heroMat);
                    totalTris += hero.triangles.Length / 3;
                    SavePrefab(kit, piece, hero, new[] { heroMat });
                    continue;
                }
                var km = new KitMesh();
                piece.Build(km);
                var mesh = SaveMesh($"{kit.MeshDir}/{kit.Name}_{piece.Name}.asset", km, out var slots);
                totalTris += mesh.triangles.Length / 3;
                SavePrefab(kit, piece, mesh, Array.ConvertAll(slots, s => mats[(int)s]));
            }
            SaveCover(kit);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BiomeKitBuilder] {kit.Name}: {kit.Pieces.Length} prefabs, {totalTris} tris total -> {kit.PrefabDir}");
        }

        /// <summary>Writes the kit's two low cover pieces only, from its existing materials: no shipped mesh is touched.</summary>
        public static void SaveCover(BiomeKit kit)
        {
            foreach (var piece in CoverPieces(kit))
            {
                var km = new KitMesh();
                piece.Build(km);
                var mesh = SaveMesh($"{kit.MeshDir}/{kit.Name}_{piece.Name}.asset", km, out var slots);
                SavePrefab(kit, piece, mesh, Array.ConvertAll(slots, s => AssetDatabase.LoadAssetAtPath<Material>(kit.SlotMaterials[(int)s])));
            }
        }

        /// <summary>Swaps in the six AI hero props of the 13B/13C biomes. Only the hero mesh, material and prefab are written: walls and
        /// floors keep their lightmap UVs, and the rooms pick the prop up through its prefab.</summary>
        [MenuItem("Tools/Space Samurai/Art/Build Biome Kit/AI Hero Props Only", priority = 21)]
        public static void BuildHeroProps()
        {
            foreach (var kit in new[] { IronDojo, BoneCanyon, NinefoldMines, Velorum, Tide, ObsidianThrone })
            {
                var piece = Array.Find(kit.Pieces, p => p.SourceModel != null);
                var mesh = SaveHeroMesh(kit, piece, out var mat);
                SavePrefab(kit, piece, mesh, new[] { mat });
                Debug.Log($"[BiomeKitBuilder] {kit.Name} {piece.Name}: {mesh.triangles.Length / 3} tris");
            }
            AssetDatabase.SaveAssets();
        }

        private static Color Keep(Color c, bool glows) => glows ? new Color(c.r, c.g, c.b, 1) : Color.black;
        private static Color NeonTubes(Color c) => Keep(c, c.r > 0.8f && (c.r - Mathf.Max(c.g, c.b) > 0.35f || Mathf.Min(c.g, c.b) > 0.75f)); // tubes were painted white-hot
        private static Color Violet(Color c) => Keep(c, c.b > 0.6f && c.b - c.g > 0.25f && c.r - c.g > 0.05f);
        private static Color Magenta(Color c) => Keep(c, c.r > 0.7f && c.b > 0.6f && Mathf.Min(c.r, c.b) - c.g > 0.2f);
        private static Color Portholes(Color c) => Keep(c, c.b > 0.65f && c.b - c.r > 0.15f && c.g > 0.45f);
        private static Color Embers(Color c) => Keep(c, c.r > 0.4f && c.r - c.b > 0.22f && c.r - c.g > 0.15f);

        // ---------------- pieces (1 unit = 1 m) ----------------

        private static readonly Vector2 FloorTile = new Vector2(2, 2);
        private static readonly Vector2 RackTile = new Vector2(2, 4.5f);

        private static void FloorPlain(KitMesh m) => m.Box(V(-1, -0.1f, -1), V(1, 0, 1), KitSlot.Floor, FloorTile);

        private static void FloorInset(KitMesh m)
        {
            var off = new Vector2(0.5f, 0);
            m.Box(V(-1, -0.1f, -1), V(1, 0, -0.85f), KitSlot.Floor, FloorTile, off);
            m.Box(V(-1, -0.1f, 0.85f), V(1, 0, 1), KitSlot.Floor, FloorTile, off);
            m.Box(V(-1, -0.1f, -0.85f), V(-0.85f, 0, 0.85f), KitSlot.Floor, FloorTile, off);
            m.Box(V(0.85f, -0.1f, -0.85f), V(1, 0, 0.85f), KitSlot.Floor, FloorTile, off);
            m.Box(V(-0.85f, -0.1f, -0.85f), V(0.85f, -0.02f, 0.85f), KitSlot.Floor, FloorTile, off); // 2 cm inset panel
        }

        private static void FloorQuads(KitMesh m)
        {
            var off = new Vector2(0.25f, 0.5f);
            m.Box(V(-1, -0.1f, -1), V(1, -0.03f, 1), KitSlot.Floor, FloorTile, off);
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) == 0 ? -1 : 0.02f, z = (i & 2) == 0 ? -1 : 0.02f;
                m.Box(V(x, -0.03f, z), V(x + 0.98f, 0, z + 0.98f), KitSlot.Floor, FloorTile, off);
            }
        }

        /// <summary>4 m x 4.5 m server-rack wall, z in [-0.25, 0.25], rack face toward local +Z (the arena side).</summary>
        private static void RackWall(KitMesh m, bool door)
        {
            const float W = 2, H = 4.5f, Z0 = -0.25f, ZB = -0.05f, ZP = 0.22f, ZN = 0.24f;
            var t = KitSlot.Trim;
            if (door)
            {
                m.Box(V(-W, 0, Z0), V(-1, H, ZB), t, RackTile);
                m.Box(V(1, 0, Z0), V(W, H, ZB), t, RackTile);
                m.Box(V(-1, 3, Z0), V(1, H, ZB), t, RackTile);
                m.Box(V(-W, 0, ZB), V(-1.15f, 0.3f, ZP), t, RackTile);
                m.Box(V(1.15f, 0, ZB), V(W, 0.3f, ZP), t, RackTile);
                m.Box(V(-1.15f, 3, ZB), V(1.15f, 3.15f, ZP), t, RackTile);                 // header
                m.Box(V(-1, 3.05f, ZP), V(1, 3.09f, ZN), KitSlot.Neon, RackTile);         // header strip
            }
            else
            {
                m.Box(V(-W, 0, Z0), V(W, H, ZB), t, RackTile);
                m.Box(V(-W, 0, ZB), V(W, 0.3f, ZP), t, RackTile);
            }
            m.Box(V(-W, 4.1f, Z0), V(W, H, 0.25f), t, RackTile);                          // cornice
            m.Box(V(-W, 4.02f, ZP), V(W, 4.06f, ZN), KitSlot.Neon, RackTile);             // under-cornice strip

            float[] posts = door ? new[] { -2f, -1.85f, -1.15f, -1f, 1f, 1.15f, 1.85f, 2f }
                                 : new[] { -2f, -1.85f, -0.075f, 0.075f, 1.85f, 2f };
            float y0 = door ? 0 : 0.3f;
            for (int i = 0; i < posts.Length; i += 2)
            {
                float a = posts[i], b = posts[i + 1], c = (a + b) / 2;
                m.Box(V(a, y0, ZB), V(b, 4.1f, ZP), t, RackTile);
                m.Box(V(c - 0.02f, 0.5f, ZP), V(c + 0.02f, door ? 2.9f : 3.9f, ZN), KitSlot.Neon, RackTile);
            }
            // rack units: 6 slightly proud server blades per bay (skipping the door opening)
            for (int i = 1; i + 1 < posts.Length; i += 2)
            {
                float a = posts[i], b = posts[i + 1];
                if (door && a >= -1f && b <= 1f) continue;
                for (int k = 0; k < 6; k++)
                {
                    float u0 = 0.45f + k * 0.6f;
                    m.Box(V(a + 0.03f, u0, ZB), V(b - 0.03f, u0 + 0.5f, 0.05f), t, RackTile, new Vector2(0, k * 0.13f));
                }
            }
        }

        /// <summary>Inner 90-degree corner on a 4x4 m cell: one run along X (faces +Z), one along Z (faces +X).</summary>
        private static void WallCorner(KitMesh m) => Corner(m, k => RackWall(k, false));

        private static void Corner(KitMesh m, Action<KitMesh> wall)
        {
            m.Xf = Matrix4x4.Translate(V(0, 0, -1.75f));
            wall(m);
            m.Xf = Matrix4x4.TRS(V(-1.75f, 0, 0), Quaternion.Euler(0, 90, 0), Vector3.one);
            wall(m);
            m.Xf = Matrix4x4.identity;
        }

        private static void Pillar(KitMesh m)
        {
            m.Prism(Chamfered(0.45f, 0.12f), 0, 0.3f, KitSlot.Trim, 2);
            m.Prism(Chamfered(0.4f, 0.1f), 0.3f, 4.2f, KitSlot.Trim, 2);
            m.Prism(Chamfered(0.45f, 0.12f), 4.2f, 4.5f, KitSlot.Trim, 2);
            for (int i = 0; i < 4; i++) // glyph strip on each flat face
            {
                m.Xf = Matrix4x4.Rotate(Quaternion.Euler(0, 90 * i, 0));
                m.Box(V(-0.06f, 0.8f, 0.4f), V(0.06f, 3.8f, 0.415f), KitSlot.Neon, RackTile);
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>Holo-grid roof segment sitting on a wall top (y 4.5), overhanging 1.25 m inward; open sky beyond.</summary>
        private static void RoofSegment(KitMesh m)
        {
            const float y0 = 4.5f, y1 = 4.65f;
            m.Box(V(-2, y0, -0.25f), V(2, y1, -0.1f), KitSlot.Trim, RackTile);
            m.Box(V(-2, y0, 1.1f), V(2, y1, 1.25f), KitSlot.Trim, RackTile);
            foreach (float x in new[] { -2f, -0.05f, 1.9f })
                m.Box(V(x, y0, -0.1f), V(x + 0.1f, y1, 1.1f), KitSlot.Trim, RackTile);
            foreach (float z in new[] { 0.3f, 0.7f })
                m.Box(V(-2, y1 - 0.03f, z), V(2, y1, z + 0.02f), KitSlot.Neon, RackTile);
            foreach (float x in new[] { -1f, 1f })
                m.Box(V(x - 0.01f, y1 - 0.03f, -0.1f), V(x + 0.01f, y1, 1.1f), KitSlot.Neon, RackTile);
        }

        /// <summary>1.5 m cyan tube on two brackets; pivot = wall-mount centre, light points along +Z.</summary>
        private static void LightBar(KitMesh m)
        {
            m.Box(V(-0.62f, -0.03f, 0), V(-0.58f, 0.03f, 0.05f), KitSlot.Trim, RackTile);
            m.Box(V(0.58f, -0.03f, 0), V(0.62f, 0.03f, 0.05f), KitSlot.Trim, RackTile);
            m.Box(V(-0.75f, -0.03f, 0.05f), V(0.75f, 0.03f, 0.11f), KitSlot.Neon, RackTile);
        }

        /// <summary>1 x 1.5 m glyph frame (CyberNeon) with a double-sided glyph-atlas pane (animated later).</summary>
        private static void HoloGlyph(KitMesh m)
        {
            m.Box(V(-0.5f, 0, -0.02f), V(-0.46f, 1.5f, 0.02f), KitSlot.Neon, RackTile);
            m.Box(V(0.46f, 0, -0.02f), V(0.5f, 1.5f, 0.02f), KitSlot.Neon, RackTile);
            m.Box(V(-0.46f, 0, -0.02f), V(0.46f, 0.04f, 0.02f), KitSlot.Neon, RackTile);
            m.Box(V(-0.46f, 1.46f, -0.02f), V(0.46f, 1.5f, 0.02f), KitSlot.Neon, RackTile);
            m.Pane(V(-0.46f, 0.04f, 0), V(0.46f, 1.46f, 0), KitSlot.Decal, new Rect(0, 0, 0.5f, 0.75f));
        }

        // ---------------- Rust pieces ----------------

        private static readonly Vector2 BulkTile = new Vector2(4, 4.5f); // one bulkhead base map per 4 m wall (2 rows of lamp slits)

        /// <summary>4 x 4.5 m riveted bulkhead, z in [-0.25, 0.25], face +Z: plinth, ribs, mid band, cornice, two pipe runs.</summary>
        private static void BulkheadWall(KitMesh m, bool door)
        {
            const float W = 2, H = 4.5f, Z0 = -0.25f, ZB = -0.05f;
            var t = KitSlot.Trim;
            if (door)
            {
                m.Box(V(-W, 0, Z0), V(-1, H, ZB), t, BulkTile);
                m.Box(V(1, 0, Z0), V(W, H, ZB), t, BulkTile);
                m.Box(V(-1, 3, Z0), V(1, H, ZB), t, BulkTile);
                m.Box(V(-1.2f, 0, ZB), V(-1, 3.2f, 0.15f), t, BulkTile);                    // jambs + lintel
                m.Box(V(1, 0, ZB), V(1.2f, 3.2f, 0.15f), t, BulkTile);
                m.Box(V(-1, 3, ZB), V(1, 3.2f, 0.15f), t, BulkTile);
                m.Box(V(-1, 3.05f, 0.15f), V(1, 3.1f, 0.18f), KitSlot.Neon, BulkTile);       // amber lintel strip
                foreach (float a in new[] { -W, 1.2f }) m.Box(V(a, 0, ZB), V(a + 0.8f, 0.25f, 0.1f), t, BulkTile);
            }
            else
            {
                m.Box(V(-W, 0, Z0), V(W, H, ZB), t, BulkTile);
                m.Box(V(-W, 0, ZB), V(W, 0.25f, 0.1f), t, BulkTile);                         // plinth
            }
            m.Box(V(-W, 4.1f, Z0), V(W, H, 0.25f), t, BulkTile);                              // cornice
            foreach (float a in new[] { -2f, 1.85f })                                         // edge ribs
                m.Box(V(a, 0.25f, ZB), V(a + 0.15f, 4.1f, 0.15f), t, BulkTile);
            if (!door)
            {
                m.Box(V(-0.075f, 0.25f, ZB), V(0.075f, 4.1f, 0.15f), t, BulkTile);           // centre rib
                m.Box(V(-W, 2.2f, ZB), V(W, 2.3f, 0.05f), t, BulkTile);                       // mid band
            }
            // pipe runs (cheap octagonal cylinders) proud of the ribs, above the door head
            Pipe(m, 3.55f, 0.15f, 0.08f, -W, W);
            Pipe(m, 3.8f, 0.17f, 0.05f, -W, W);
        }

        /// <summary>Octagonal pipe along X at height y, depth z.</summary>
        private static void Pipe(KitMesh m, float y, float z, float r, float x0, float x1)
        {
            var keep = m.Xf;
            m.Xf = keep * Matrix4x4.TRS(V(0, y, z), Quaternion.Euler(0, 0, -90), Vector3.one);
            m.Prism(Chamfered(r, r * 0.3f), x0, x1, KitSlot.Trim, 1);
            m.Xf = keep;
        }

        /// <summary>0.6 m I-beam column on base/top plates with two chains hanging on its arena face.</summary>
        private static void IBeam(KitMesh m)
        {
            var t = KitSlot.Trim;
            m.Box(V(-0.4f, 0, -0.4f), V(0.4f, 0.1f, 0.4f), t, BulkTile);
            m.Box(V(-0.4f, 4.4f, -0.4f), V(0.4f, 4.5f, 0.4f), t, BulkTile);
            m.Box(V(-0.3f, 0.1f, -0.3f), V(0.3f, 4.4f, -0.24f), t, BulkTile);
            m.Box(V(-0.3f, 0.1f, 0.24f), V(0.3f, 4.4f, 0.3f), t, BulkTile);
            m.Box(V(-0.04f, 0.1f, -0.24f), V(0.04f, 4.4f, 0.24f), t, BulkTile);
            foreach (var (x, links) in new[] { (-0.15f, 14), (0.18f, 9) })
                for (int i = 0; i < links; i++)
                {
                    float y = 4.3f - i * 0.1f, hw = i % 2 == 0 ? 0.035f : 0.01f;
                    m.Box(V(x - hw, y - 0.12f, 0.3f), V(x + hw, y, i % 2 == 0 ? 0.32f : 0.36f), t, BulkTile);
                }
        }

        /// <summary>Skylight-frame segment on a wall top (y 4.5-4.7), overhanging 1.25 m toward +Z; open sky between the ribs.</summary>
        private static void SkylightSegment(KitMesh m)
        {
            const float y0 = 4.5f, y1 = 4.7f;
            var t = KitSlot.Trim;
            m.Box(V(-2, y0, -0.25f), V(2, y1, -0.05f), t, BulkTile);
            m.Box(V(-2, y0 + 0.05f, 1.1f), V(2, y1, 1.25f), t, BulkTile);
            foreach (float x in new[] { -2f, -0.06f, 1.88f })
                m.Box(V(x, y0, -0.05f), V(x + 0.12f, y1, 1.1f), t, BulkTile);
            m.Box(V(-2, y1 - 0.04f, 0.55f), V(2, y1, 0.6f), t, BulkTile);                    // mullion
        }

        /// <summary>4 m box girder along X (pivot centre, top at y=0, hangs 0.6 m) for the crane bay; scale X to span.</summary>
        private static void GantryBeam(KitMesh m)
        {
            var t = KitSlot.Trim;
            m.Box(V(-2, -0.08f, -0.2f), V(2, 0, 0.2f), t, BulkTile);
            m.Box(V(-2, -0.6f, -0.2f), V(2, -0.52f, 0.2f), t, BulkTile);
            m.Box(V(-2, -0.52f, -0.04f), V(2, -0.08f, 0.04f), t, BulkTile);
            for (float x = -1.75f; x < 2; x += 0.5f)                                         // web stiffeners
                m.Box(V(x - 0.02f, -0.52f, -0.18f), V(x + 0.02f, -0.08f, 0.18f), t, BulkTile);
        }

        /// <summary>Crane trolley + cables + hook block; pivot = top centre (sits under the gantry beam), hangs 2.6 m.</summary>
        private static void CraneHoist(KitMesh m)
        {
            var t = KitSlot.Trim;
            m.Box(V(-0.4f, -0.4f, -0.3f), V(0.4f, 0, 0.3f), t, BulkTile);                    // trolley
            m.Box(V(-0.15f, -0.48f, -0.1f), V(0.15f, -0.4f, 0.1f), KitSlot.Neon, BulkTile);   // amber warning lamp
            foreach (float x in new[] { -0.08f, 0.08f }) m.Box(V(x - 0.015f, -2.1f, -0.015f), V(x + 0.015f, -0.48f, 0.015f), t, BulkTile);
            m.Box(V(-0.25f, -2.4f, -0.15f), V(0.25f, -2.1f, 0.15f), t, BulkTile);           // block
            m.Box(V(-0.04f, -2.6f, -0.04f), V(0.04f, -2.4f, 0.04f), t, BulkTile);           // hook shank
            m.Box(V(-0.04f, -2.6f, -0.04f), V(0.14f, -2.54f, 0.04f), t, BulkTile);          // hook lip
        }

        /// <summary>Amber sodium cage lamp; pivot = wall-mount back centre, light along +Z (LightMount at 0.45 m).</summary>
        private static void SodiumCage(KitMesh m)
        {
            var t = KitSlot.Trim;
            m.Box(V(-0.12f, -0.2f, 0), V(0.12f, 0.2f, 0.03f), t, BulkTile);                   // back plate
            m.Box(V(-0.03f, -0.03f, 0.03f), V(0.03f, 0.03f, 0.1f), t, BulkTile);              // arm
            m.Box(V(-0.11f, 0.15f, 0.09f), V(0.11f, 0.18f, 0.31f), t, BulkTile);              // caps
            m.Box(V(-0.11f, -0.18f, 0.09f), V(0.11f, -0.15f, 0.31f), t, BulkTile);
            foreach (float x in new[] { -0.1f, 0.1f })
                foreach (float z in new[] { 0.1f, 0.3f })
                    m.Box(V(x - 0.01f, -0.15f, z - 0.01f), V(x + 0.01f, 0.15f, z + 0.01f), t, BulkTile);
            m.Xf = Matrix4x4.Translate(V(0, 0, 0.2f));
            m.Prism(Chamfered(0.06f, 0.02f), -0.15f, 0.15f, KitSlot.Neon, 1);                  // the sodium tube
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>1.2 m wall vent: housing frame, amber furnace glow behind, 5 pitched blades on a hub. Pivot = back centre.</summary>
        private static void VentFan(KitMesh m)
        {
            var t = KitSlot.Trim;
            m.Box(V(-0.5f, -0.5f, 0), V(0.5f, 0.5f, 0.02f), KitSlot.Neon, BulkTile);
            m.Box(V(-0.6f, -0.6f, 0), V(0.6f, -0.5f, 0.25f), t, BulkTile);
            m.Box(V(-0.6f, 0.5f, 0), V(0.6f, 0.6f, 0.25f), t, BulkTile);
            m.Box(V(-0.6f, -0.5f, 0), V(-0.5f, 0.5f, 0.25f), t, BulkTile);
            m.Box(V(0.5f, -0.5f, 0), V(0.6f, 0.5f, 0.25f), t, BulkTile);
            m.Box(V(-0.5f, -0.02f, 0.2f), V(0.5f, 0.02f, 0.23f), t, BulkTile);              // guard bars
            m.Box(V(-0.02f, -0.5f, 0.2f), V(0.02f, 0.5f, 0.23f), t, BulkTile);
            m.Xf = Matrix4x4.TRS(V(0, 0, 0.02f), Quaternion.Euler(90, 0, 0), Vector3.one);
            m.Prism(Chamfered(0.08f, 0.025f), 0, 0.15f, t, 1);                                // hub (along +Z)
            for (int i = 0; i < 5; i++)
            {
                m.Xf = Matrix4x4.TRS(V(0, 0, 0.1f), Quaternion.Euler(0, 0, 72 * i) * Quaternion.Euler(0, 25, 0), Vector3.one);
                m.Box(V(-0.07f, 0.06f, -0.008f), V(0.07f, 0.46f, 0.008f), t, BulkTile);
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>Hero placeholder until the AI mesh lands: a kneeling block mech, 2.5 m tall, one material (Trim).</summary>
        private static void BrokenMechPlaceholder(KitMesh m)
        {
            var t = KitSlot.Trim;
            m.Box(V(-0.5f, 0.9f, -0.35f), V(0.5f, 1.3f, 0.35f), t, BulkTile);                 // hips
            m.Box(V(0.2f, 0.6f, 0), V(0.6f, 1f, 0.8f), t, BulkTile);                          // right thigh (forward)
            m.Box(V(0.22f, 0.1f, 0.6f), V(0.58f, 0.7f, 1f), t, BulkTile);                     // right shin
            m.Box(V(0.2f, 0, 0.6f), V(0.6f, 0.15f, 1.3f), t, BulkTile);                       // right foot
            m.Box(V(-0.6f, 0.25f, -0.1f), V(-0.2f, 1f, 0.3f), t, BulkTile);                   // left thigh (down)
            m.Box(V(-0.62f, 0, 0), V(-0.18f, 0.3f, 0.4f), t, BulkTile);                       // left knee on the floor
            m.Box(V(-0.58f, 0, -1f), V(-0.22f, 0.28f, 0), t, BulkTile);                       // left shin back along the floor
            m.Box(V(-0.7f, 1.3f, -0.5f), V(0.7f, 2.1f, 0.4f), t, BulkTile);                   // torso
            m.Box(V(-0.25f, 2.1f, -0.1f), V(0.25f, 2.5f, 0.35f), t, BulkTile);                // head
            m.Box(V(-1.05f, 1.8f, -0.4f), V(-0.7f, 2.2f, 0.3f), t, BulkTile);                 // shoulders
            m.Box(V(0.7f, 1.8f, -0.4f), V(1.05f, 2.2f, 0.3f), t, BulkTile);
            m.Box(V(-1f, 0.25f, -0.2f), V(-0.75f, 1.8f, 0.1f), t, BulkTile);                  // left arm, hanging
            m.Box(V(-1.05f, 0, -0.25f), V(-0.7f, 0.25f, 0.25f), t, BulkTile);                 // left fist on the floor
            m.Box(V(0.75f, 1.1f, -0.2f), V(1f, 1.8f, 0.1f), t, BulkTile);                     // right upper arm
            m.Box(V(0.7f, 0.9f, 0), V(1f, 1.15f, 0.9f), t, BulkTile);                         // right forearm on the knee
        }

        // ---------------- Garden pieces ----------------

        private static readonly Vector2 LatticeTile = new Vector2(2, 2);

        /// <summary>2 x 2 m tile of slightly uneven stone slabs (tops 0 / -1.5 / -3 cm) on a base, three seeded patterns.</summary>
        private static void Slabs(KitMesh m, int pattern)
        {
            var rng = new System.Random(17 + pattern);
            m.Box(V(-1, -0.1f, -1), V(1, -0.04f, 1), KitSlot.Floor, FloorTile);
            float[] cuts = pattern == 0 ? new[] { -1f, 0f, 1f } : pattern == 1 ? new[] { -1f, -0.3f, 0.45f, 1f } : new[] { -1f, 0.2f, 1f };
            for (int i = 0; i + 1 < cuts.Length; i++)
            {
                // each row splits into two slabs at a seeded x; 1 cm joints; the first slab stays at full height (bounds)
                float x = -0.4f + 0.8f * (float)rng.NextDouble();
                foreach (var (x0, x1) in new[] { (-1f, x), (x, 1f) })
                {
                    float top = i == 0 && x0 < -0.99f ? 0 : -0.015f * rng.Next(3);
                    m.Box(V(x0 + 0.01f, -0.04f, cuts[i] + 0.01f), V(x1 - 0.01f, top, cuts[i + 1] - 0.01f), KitSlot.Floor, FloorTile,
                        new Vector2(pattern * 0.33f, i * 0.5f));
                }
            }
        }

        /// <summary>Hanging vine card (foliage slot): double-sided pane from <paramref name="top"/> down
        /// <paramref name="len"/> m, vertex colour R = sway weight 0 at the top -> 1 at the tip.</summary>
        private static void Vine(KitMesh m, Vector3 top, float width, float len)
        {
            m.SwayWeight = p => Mathf.InverseLerp(top.y, top.y - len, p.y);
            m.Pane(V(top.x - width / 2, top.y - len, top.z), V(top.x + width / 2, top.y, top.z), KitSlot.Decal, VineUV);
            m.SwayWeight = null;
        }

        /// <summary>4 x 4.5 m overgrown lattice wall, z in [-0.25, 0.25], face +Z: lattice panel (trim), stone plinth /
        /// cornice / posts (floor stone), vine cards hanging from the cornice.</summary>
        private static void LatticeWall(KitMesh m, bool door)
        {
            const float W = 2, H = 4.5f, Z0 = -0.25f, ZB = -0.05f;
            var t = KitSlot.Trim; var st = KitSlot.Floor;
            if (door)
            {
                m.Box(V(-W, 0, Z0), V(-1, H, ZB), t, LatticeTile);
                m.Box(V(1, 0, Z0), V(W, H, ZB), t, LatticeTile);
                m.Box(V(-1, 3, Z0), V(1, H, ZB), t, LatticeTile);
                m.Box(V(-1.2f, 0, ZB), V(-1, 3.2f, 0.15f), st, FloorTile);                  // stone jambs + lintel
                m.Box(V(1, 0, ZB), V(1.2f, 3.2f, 0.15f), st, FloorTile);
                m.Box(V(-1.2f, 3, ZB), V(1.2f, 3.25f, 0.15f), st, FloorTile);
            }
            else
            {
                m.Box(V(-W, 0, Z0), V(W, H, ZB), t, LatticeTile);
                m.Box(V(-W, 0, ZB), V(W, 0.3f, 0.1f), st, FloorTile);                       // plinth
                m.Box(V(-0.075f, 0.3f, ZB), V(0.075f, 4.1f, 0.12f), st, FloorTile);        // centre post
            }
            m.Box(V(-W, 4.1f, Z0), V(W, H, 0.25f), st, FloorTile);                          // cornice
            foreach (float a in new[] { -2f, 1.85f })                                         // edge posts
                m.Box(V(a, 0, ZB), V(a + 0.15f, 4.1f, 0.12f), st, FloorTile);
            if (door) { Vine(m, V(-1.55f, 4.1f, 0.2f), 0.5f, 2.2f); Vine(m, V(1.5f, 4.1f, 0.2f), 0.45f, 1.6f); }
            else { Vine(m, V(-1.2f, 4.1f, 0.2f), 0.5f, 2.3f); Vine(m, V(0.5f, 4.1f, 0.2f), 0.45f, 1.5f); Vine(m, V(1.3f, 4.1f, 0.2f), 0.5f, 2.6f); }
        }

        /// <summary>Trellis arch, 2 m wide x 4.2 m, depth 0.3 (stone feet 0.4): two posts + an 8-segment semicircle,
        /// two vine cards. Arena face local +Z; pivot floor-centre.</summary>
        private static void TrellisArch(KitMesh m)
        {
            var t = KitSlot.Trim;
            foreach (float s in new[] { -1f, 1f })
            {
                m.Box(V(s > 0 ? 0.84f : -1, 0, -0.2f), V(s > 0 ? 1 : -0.84f, 0.3f, 0.2f), KitSlot.Floor, FloorTile); // foot
                m.Box(V(s > 0 ? 0.86f : -0.98f, 0.3f, -0.15f), V(s > 0 ? 0.98f : -0.86f, 3.2f, 0.15f), t, LatticeTile);
                for (int k = 0; k < 5; k++)                                                   // lattice rungs on the post face
                    m.Box(V(s * 0.92f - 0.08f, 0.7f + k * 0.55f, 0.15f), V(s * 0.92f + 0.08f, 0.74f + k * 0.55f, 0.18f), t, LatticeTile);
            }
            const int Seg = 8; const float R = 0.92f;
            for (int i = 0; i < Seg; i++)
            {
                float a = Mathf.PI * (i + 0.5f) / Seg, len = 2 * R * Mathf.Sin(Mathf.PI / Seg / 2) + 0.02f;
                m.Xf = Matrix4x4.TRS(V(R * Mathf.Cos(a), 3.2f + R * Mathf.Sin(a), 0), Quaternion.Euler(0, 0, a * Mathf.Rad2Deg), Vector3.one);
                m.Box(V(-0.06f, -len / 2, -0.15f), V(0.06f, len / 2, 0.15f), t, LatticeTile);
            }
            m.Xf = Matrix4x4.identity;
            Vine(m, V(-0.45f, 3.95f, 0.17f), 0.4f, 1.6f);
            Vine(m, V(0.35f, 4.05f, -0.17f), 0.4f, 2f);
        }

        /// <summary>Glass-dome ribs on a wall top (y 4.5): stone ring beam + 3 ribs curving up 1.2 m over 1.5 m inward and
        /// a purlin at their tips. Ribs only (no glass, so no transparent pass); open sky between.</summary>
        private static void DomeRibs(KitMesh m)
        {
            m.Box(V(-2, 4.5f, -0.25f), V(2, 4.65f, 0.25f), KitSlot.Floor, FloorTile);
            const int Seg = 4;
            foreach (float x in new[] { -1.95f, 0f, 1.95f })
                for (int i = 0; i < Seg; i++)
                {
                    // quarter arc: z = 1.45 sin(a), y = 4.5 + 1.2 (1 - cos a), a in [0, 90] deg
                    float a0 = Mathf.PI / 2 * i / Seg, a1 = Mathf.PI / 2 * (i + 1) / Seg;
                    var p0 = V(x, 4.5f + 1.2f * (1 - Mathf.Cos(a0)), 1.45f * Mathf.Sin(a0) - 0.05f);
                    var p1 = V(x, 4.5f + 1.2f * (1 - Mathf.Cos(a1)), 1.45f * Mathf.Sin(a1) - 0.05f);
                    var d = p1 - p0;
                    m.Xf = Matrix4x4.TRS((p0 + p1) / 2, Quaternion.LookRotation(d), Vector3.one);
                    m.Box(V(-0.05f, -0.05f, -d.magnitude / 2 - 0.02f), V(0.05f, 0.05f, d.magnitude / 2), KitSlot.Trim, LatticeTile);
                }
            m.Xf = Matrix4x4.identity;
            m.Box(V(-2, 5.62f, 1.3f), V(2, 5.7f, 1.4f), KitSlot.Trim, LatticeTile);              // purlin
        }

        /// <summary>Green glow pod cluster on a stone bracket; pivot = wall-mount back centre, LightMount at 0.4 m.</summary>
        private static void PodCluster(KitMesh m)
        {
            m.Box(V(-0.12f, -0.15f, 0), V(0.12f, 0.15f, 0.05f), KitSlot.Floor, FloorTile);
            foreach (var (x, y, z, r, len) in new[] { (0f, -0.05f, 0.14f, 0.07f, 0.2f), (-0.1f, 0.05f, 0.12f, 0.05f, 0.16f),
                         (0.11f, 0f, 0.15f, 0.06f, 0.18f), (0.04f, 0.12f, 0.1f, 0.045f, 0.12f) })
            {
                m.Xf = Matrix4x4.Translate(V(x, y, z));
                m.Prism(Chamfered(r, r * 0.4f), -len / 2, len / 2, KitSlot.Neon, 1);
            }
            m.Xf = Matrix4x4.identity;
            Vine(m, V(-0.08f, 0.25f, 0.21f), 0.24f, 0.75f);
        }

        /// <summary>Three hanging vine cards (2.6 m max), pivot top centre.</summary>
        private static void VineCards(KitMesh m)
        {
            Vine(m, V(-0.3f, 0, -0.05f), 0.55f, 2.2f);
            Vine(m, V(0.05f, 0, 0.05f), 0.6f, 2.6f);
            Vine(m, V(0.3f, 0, 0f), 0.55f, 1.8f);
        }

        /// <summary>Hero placeholder until the AI mesh lands: low-poly tree, 3.5 m, one material (Trim: ivy lattice).
        /// Tapered octagonal trunk, 4 boughs, 5 octagonal canopy blobs.</summary>
        private static void BioTreePlaceholder(KitMesh m)
        {
            var t = KitSlot.Trim;
            float[] rs = { 0.3f, 0.22f, 0.17f, 0.13f };
            for (int i = 0; i < rs.Length; i++) m.Prism(Chamfered(rs[i], rs[i] * 0.4f), i * 0.55f, (i + 1) * 0.55f + 0.02f, t, 1);
            for (int i = 0; i < 4; i++)
            {
                m.Xf = Matrix4x4.TRS(V(0, 1.7f, 0), Quaternion.Euler(0, 90 * i + 20, 0) * Quaternion.Euler(50, 0, 0), Vector3.one);
                m.Box(V(-0.07f, 0, -0.07f), V(0.07f, 1.1f, 0.07f), t, LatticeTile);
            }
            foreach (var (x, y, z, r) in new[] { (0f, 2.6f, 0f, 0.9f), (0.75f, 2.35f, 0.3f, 0.65f), (-0.7f, 2.4f, -0.25f, 0.7f),
                         (0.2f, 2.3f, -0.75f, 0.6f), (-0.25f, 2.3f, 0.75f, 0.6f) })
            {
                m.Xf = Matrix4x4.Translate(V(x, 0, z));
                m.Prism(Chamfered(r, r * 0.4f), y - r * 0.5f, Mathf.Min(3.5f, y + r), t, 1.5f);
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>Lichen emission mask (floor): bright pale-green dots only, black elsewhere.</summary>
        private static Color LichenMask(Color c) =>
            c.g > 0.75f && c.g - c.b > 0.2f && c.g - c.r > 0.12f ? new Color(c.r, c.g, c.b, 1) : Color.black;

        /// <summary>Pod emission mask (trim): the saturated near-white green pods; leaves and lattice highlights stay black.</summary>
        private static Color PodMask(Color c) =>
            c.g > 0.92f && c.g - c.r > 0.1f && c.g - c.b > 0.1f ? new Color(c.r, c.g, c.b, 1) : Color.black;

        /// <summary>1024² Garden atlas: column 0 = the AI vine card (Textures/Garden_VineCard.png, its centre 256 px
        /// strip); columns 1-3 cycle petals, puddles and lichen patches. Colour in the atlas; alpha-clipped.</summary>
        private static byte[] GardenAtlasPng(int seed)
        {
            const int S = 1024, C = 256;
            var px = new Color32[S * S];
            var vine = new Texture2D(2, 2);
            vine.LoadImage(File.ReadAllBytes(GardenRoot + "/Textures/Garden_VineCard.png"));
            var vp = vine.GetPixels32();
            int vw = vine.width, vh = vine.height, vx0 = vw / 2 - C / 2;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < C; x++)
                    px[y * S + x] = vp[(y * vh / S) * vw + vx0 + x];
            UnityEngine.Object.DestroyImmediate(vine);

            var rng = new System.Random(seed);
            for (int cell = 0; cell < 16; cell++)
            {
                if (cell % 4 == 0) continue; // vine column
                int ox = (cell % 4) * C, oy = (cell / 4) * C, kind = cell % 3;
                int count = kind == 1 ? 2 : 14; // puddles: two big pools; petals / lichen: scattered blobs
                var blobs = new Vector3[count];
                for (int i = 0; i < count; i++)
                    blobs[i] = new Vector3(60 + rng.Next(136), 60 + rng.Next(136), kind == 0 ? 7 + rng.Next(6) : kind == 1 ? 30 + rng.Next(30) : 5 + rng.Next(14));
                for (int y = 16; y < C - 16; y++)
                for (int x = 16; x < C - 16; x++)
                {
                    Color32? c = null;
                    float n = Mathf.Sin(x * 0.11f + y * 0.07f) * 3;
                    foreach (var b in blobs)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), b) + n;
                        if (d < b.z)
                            c = kind == 0 ? (d < b.z * 0.35f ? new Color32(250, 230, 140, 255) : new Color32(235, 180, 205, 255)) // petals
                              : kind == 1 ? new Color32(38, 52, 50, 255)                                                          // puddle
                              : new Color32(120, 190, 110, 255);                                                                  // lichen
                    }
                    if (c.HasValue) px[(oy + y) * S + ox + x] = c.Value;
                }
            }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            var png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            return png;
        }

        // ---------------- assets ----------------

        // ---------------- Iron Dojo pieces + procedural base maps ----------------

        /// <summary>Program's chamfered pillar in lacquered wood (floor slot) with red neon strips.</summary>
        private static void DojoPillar(KitMesh m)
        {
            m.Prism(Chamfered(0.45f, 0.12f), 0, 0.3f, KitSlot.Floor, 2);
            m.Prism(Chamfered(0.4f, 0.1f), 0.3f, 4.2f, KitSlot.Floor, 2);
            m.Prism(Chamfered(0.45f, 0.12f), 4.2f, 4.5f, KitSlot.Floor, 2);
            for (int i = 0; i < 4; i++)
            {
                m.Xf = Matrix4x4.Rotate(Quaternion.Euler(0, 90 * i, 0));
                m.Box(V(-0.06f, 0.8f, 0.4f), V(0.06f, 3.8f, 0.415f), KitSlot.Neon, RackTile);
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>3.3 x 3.5 m torii, all red neon (one material, as a hero must): posts, nuki tie beam, kasagi lintel.</summary>
        private static void ToriiPlaceholder(KitMesh m)
        {
            var n = KitSlot.Neon;
            foreach (float x in new[] { -1.2f, 1.2f })
            {
                m.Box(V(x - 0.22f, 0, -0.22f), V(x + 0.22f, 0.3f, 0.22f), n, RackTile);       // foot
                m.Box(V(x - 0.14f, 0.3f, -0.14f), V(x + 0.14f, 3.2f, 0.14f), n, RackTile);    // post
            }
            m.Box(V(-1.5f, 2.55f, -0.1f), V(1.5f, 2.75f, 0.1f), n, RackTile);                 // nuki
            m.Box(V(-0.1f, 2.75f, -0.08f), V(0.1f, 3.2f, 0.08f), n, RackTile);               // gakuzuka strut
            m.Box(V(-1.55f, 3.2f, -0.2f), V(1.55f, 3.35f, 0.2f), n, RackTile);                // shimaki
            m.Box(V(-1.65f, 3.35f, -0.25f), V(1.65f, 3.5f, 0.25f), n, RackTile);              // kasagi
        }

        // ---------------- Bone Canyon pieces + procedural base maps ----------------

        /// <summary>4 x 4.5 m canyon wall, z in [-0.25, 0.25], face +Z: back slab + six sandstone strata ledges standing
        /// proud by different depths (door: the lower ledges split around the 2 x 3 m opening).</summary>
        private static void StrataWall(KitMesh m, bool door)
        {
            const float W = 2, H = 4.5f, Z0 = -0.25f, ZB = -0.05f, Band = 0.75f;
            float[] front = { 0.25f, 0.06f, 0.18f, 0.02f, 0.14f, 0.22f };
            var t = KitSlot.Trim;
            for (int k = 0; k < 6; k++)
            {
                float y0 = k * Band, y1 = y0 + Band;
                var off = new Vector2(0.37f * k, 0);
                if (door && y0 < 3f)
                {
                    m.Box(V(-W, y0, Z0), V(-1, y1, front[k]), t, RackTile, off);
                    m.Box(V(1, y0, Z0), V(W, y1, front[k]), t, RackTile, off);
                    if (y1 > 3f) m.Box(V(-1, 3f, Z0), V(1, y1, front[k]), t, RackTile, off);
                }
                else m.Box(V(-W, y0, Z0), V(W, y1, front[k]), t, RackTile, off);
            }
            if (door) m.Box(V(-1, 2.95f, 0.06f), V(1, 3f, 0.1f), KitSlot.Neon, RackTile); // lintel strip
        }

        /// <summary>Stacked vertebrae (floor slot = bone/dust) with thin ivory neon seams: 9 discs on a neck column.</summary>
        private static void VertebraPillar(KitMesh m)
        {
            m.Prism(Chamfered(0.25f, 0.08f), 0, 4.5f, KitSlot.Floor, 2);
            for (int i = 0; i < 9; i++)
                m.Prism(Chamfered(0.45f, 0.14f), i * 0.5f + 0.06f, i * 0.5f + 0.44f, KitSlot.Floor, 2);
            for (int i = 1; i < 9; i++)
                m.Prism(Chamfered(0.27f, 0.08f), i * 0.5f - 0.03f, i * 0.5f + 0.03f, KitSlot.Neon, 2);
        }

        /// <summary>3.5 m giant ribcage lying along X (one material, as a hero must): spine, skull, 7 rib pairs shrinking
        /// toward the tail, each rib = top arc + slanted shoulder + hanging lower rib.</summary>
        private static void RibcagePlaceholder(KitMesh m)
        {
            var b = KitSlot.Floor;
            m.Box(V(-1.75f, 2.3f, -0.12f), V(1.4f, 2.5f, 0.12f), b, RackTile);                // spine
            m.Box(V(1.1f, 1.7f, -0.35f), V(1.75f, 2.4f, 0.35f), b, RackTile);                 // skull
            m.Box(V(1.3f, 1.45f, -0.25f), V(1.75f, 1.7f, 0.25f), b, RackTile);                // jaw
            for (int i = 0; i < 7; i++)
            {
                float x = 0.75f - i * 0.38f, s = 1f - 0.08f * i, top = 2.32f;
                foreach (float side in new[] { -1f, 1f })
                {
                    m.Xf = Matrix4x4.Scale(new Vector3(1, 1, side));
                    m.Box(V(x - 0.06f, top - 0.12f, 0.1f), V(x + 0.06f, top, 0.55f * s), b, RackTile);
                    m.Xf = Matrix4x4.Scale(new Vector3(1, 1, side)) *
                           Matrix4x4.TRS(V(x, top - 0.4f * s, 0.68f * s), Quaternion.Euler(40, 0, 0), Vector3.one);
                    m.Box(V(-0.06f, -0.3f * s, -0.05f), V(0.06f, 0.3f * s, 0.05f), b, RackTile);
                    m.Xf = Matrix4x4.Scale(new Vector3(1, 1, side));
                    m.Box(V(x - 0.06f, top - 2.3f * s, 0.8f * s), V(x + 0.06f, top - 0.6f * s, 0.9f * s), b, RackTile);
                }
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>512² = one 2 m floor tile: pale sandstone dust, soft drifts and dark hairline cracks. Kept below the
        /// lamp mask (r &lt; 0.9) so the floor never glows.</summary>
        public static byte[] BoneCanyonFloorPng() => Png(512, (x, y) =>
        {
            float crack = Mathf.Abs(Mathf.Sin(x * 0.031f + 2.3f * Mathf.Sin(y * 0.017f)) - 0.5f * Mathf.Sin(y * 0.043f + 1f));
            if (crack < 0.012f) return new Color32(96, 78, 60, 255);
            float g = 0.82f + 0.1f * Mathf.Sin(x * 0.013f + y * 0.009f) + 0.08f * Hash(x, y);
            return new Color32((byte)(222 * g), (byte)(198 * g), (byte)(162 * g), 255);
        });

        /// <summary>512² = one 2 x 4.5 m wall tile: wavy sandstone strata (ochre / pale / rust bands, all below the lamp
        /// mask) and four amber lantern niches that pass <see cref="LampMask"/> (the wall's only glow).</summary>
        public static byte[] BoneCanyonTrimPng(bool feature = false) => Png(512, (x, y) =>
        {
            const float Turn = 2 * Mathf.PI / 512;
            if (feature) // fossil spine with ribs, one every 0.25 m (the strata bands' 0.37 offset is three of them, so it stays in one piece)
            {
                float t = (398 - y) / 126f, bone = 0.85f + 0.15f * Hash(x / 3, y / 3);
                float vx = (Mathf.Repeat(x, 64) - 32) / 25f, vy = (y - 402) / 13f, rib = Mathf.Abs(Mathf.Repeat(x - 52f * Mathf.Sin(t * 1.7f), 64) - 32);
                if (vx * vx * vx * vx + vy * vy < 1 || (t >= 0 && t <= 1 && rib < Mathf.Lerp(9, 3, t)))
                    return new Color32((byte)(226 * bone), (byte)(208 * bone), (byte)(172 * bone), 255);
            }
            else if (Mathf.Abs(x - 128) < 16 && Mathf.Abs(y - 385) < 24)
                return Mathf.Abs(x - 128) < 8 && Mathf.Abs(y - 385) < 15 ? new Color32(255, 240, 200, 255) : new Color32(255, 180, 100, 255);
            float v = y + 9f * Mathf.Sin(2 * Turn * x) + 4f * Mathf.Sin(6 * Turn * x + y * 0.01f), rich = Rich(y);
            int band = Mathf.FloorToInt(v / 37f) % 3;
            var c = Mathf.Repeat(v, 37f) < 1.5f ? new Color(0.35f, 0.24f, 0.17f) :
                band == 0 ? new Color(0.71f, 0.51f, 0.35f) : band == 1 ? new Color(0.84f, 0.74f, 0.6f) : new Color(0.63f, 0.37f, 0.27f);
            c = Color.Lerp(new Color(0.66f, 0.47f, 0.35f), c, Mathf.Lerp(0.1f, feature ? 0.35f : 0.8f, rich));
            float g = 0.88f + 0.12f * Hash(x / 2, y);
            if (feature && y > 262 && y < 425) g *= 0.6f; // shadowed bed, so the pale bones read
            return new Color32((byte)(255 * c.r * g), (byte)(255 * c.g * g), (byte)(255 * c.b * g), 255);
        });

        /// <summary>Wall trims (tile 4.5 m, so v is wall height): 0 = the calm part behind the fighters, 1 = full detail above their heads.</summary>
        private static float Rich(int y) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(CalmTop * 512, CalmTop * 512 + 60, y));
        /// <summary>Top of the calm part as a share of the 4.5 m wall (2.3 m). Nothing glows below it.</summary>
        public const float CalmTop = 2.3f / 4.5f;

        // ---------------- Ninefold Mines pieces + procedural base maps ----------------

        /// <summary>4 x 4.5 m hewn mine wall, z in [-0.25, 0.25], face +Z: back slab + five bands of three rock blocks standing
        /// proud by different depths, three slanted violet crystal shards in the seams (door: blocks split around the 2 x 3 m
        /// opening).</summary>
        private static void MineWall(KitMesh m, bool door)
        {
            const float Z0 = -0.25f, Band = 0.9f;
            float[] split = { -0.6f, 0.7f, -1.1f, 0.2f, -0.2f, 1.0f, -0.9f, 0.5f, 0.1f, 1.2f };
            float[] front = { 0.25f, 0.08f, 0.17f, 0.04f, 0.21f, 0.12f, 0.02f, 0.19f, 0.1f, 0.24f, 0.06f, 0.15f, 0.22f, 0.03f, 0.13f };
            var t = KitSlot.Trim;
            void Block(float x0, float x1, float y0, float y1, float z, Vector2 off)
            {
                if (!door || y0 >= 3f) { m.Box(V(x0, y0, Z0), V(x1, y1, z), t, RackTile, off); return; }
                if (x0 < -1) m.Box(V(x0, y0, Z0), V(Mathf.Min(x1, -1), y1, z), t, RackTile, off);
                if (x1 > 1) m.Box(V(Mathf.Max(x0, 1), y0, Z0), V(x1, y1, z), t, RackTile, off);
                if (y1 > 3f && x1 > -1 && x0 < 1) m.Box(V(Mathf.Max(x0, -1), 3f, Z0), V(Mathf.Min(x1, 1), y1, z), t, RackTile, off);
            }
            for (int k = 0; k < 5; k++)
            {
                float y0 = k * Band, y1 = y0 + Band, a = split[2 * k], b = split[2 * k + 1];
                var off = new Vector2(0.29f * k, 0);
                Block(-2, a, y0, y1, front[3 * k], off);
                Block(a, b, y0, y1, front[3 * k + 1], off);
                Block(b, 2, y0, y1, front[3 * k + 2], off);
            }
            // crystal shards above head height, rotated in the wall plane only (z extent stays inside the wall)
            foreach (var (x, y, deg) in new[] { (-0.65f, 2.95f, 25f), (1.45f, 3.2f, -30f), (-0.3f, 3.7f, 15f) })
            {
                m.Xf = Matrix4x4.TRS(V(x, y, 0), Quaternion.Euler(0, 0, deg), Vector3.one);
                m.Box(V(-0.06f, -0.3f, 0.05f), V(0.06f, 0.3f, 0.2f), KitSlot.Neon, RackTile);
                m.Box(V(-0.04f, 0.3f, 0.08f), V(0.04f, 0.42f, 0.17f), KitSlot.Neon, RackTile);
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>Rock pillar: boulder footing, hewn shaft, timber-style cap, violet crystal shards on each face.</summary>
        private static void MinePillar(KitMesh m)
        {
            m.Prism(Chamfered(0.45f, 0.15f), 0, 0.5f, KitSlot.Trim, 2);
            m.Prism(Chamfered(0.28f, 0.06f), 0.5f, 4.2f, KitSlot.Trim, 2);
            m.Prism(Chamfered(0.45f, 0.08f), 4.2f, 4.5f, KitSlot.Floor, 2);
            for (int i = 0; i < 4; i++)
            {
                m.Xf = Matrix4x4.Rotate(Quaternion.Euler(0, 90 * i, 0));
                m.Box(V(-0.05f, 2.2f + 0.4f * i, 0.26f), V(0.05f, 3f + 0.4f * i, 0.36f), KitSlot.Neon, RackTile);
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>3 m violet crystal cluster (one material, as a hero must): nine upright crystals, each a shaft + narrower tip,
        /// the outer ones touching the 3 x 3 m footprint edges.</summary>
        private static void CrystalClusterPlaceholder(KitMesh m)
        {
            var c = KitSlot.Neon;
            foreach (var (x, z, h, H) in new[]
            {
                (0f, 0f, 0.45f, 3f), (0.9f, 0.3f, 0.3f, 2f), (-0.85f, -0.4f, 0.35f, 2.3f), (0.3f, -1f, 0.25f, 1.5f),
                (-0.4f, 1f, 0.28f, 1.7f), (1.25f, -0.6f, 0.25f, 1.2f), (-1.2f, 0.6f, 0.3f, 1.4f), (0.6f, 1.2f, 0.3f, 1.1f),
                (-0.3f, -1.25f, 0.25f, 1f),
            })
            {
                m.Xf = Matrix4x4.Translate(V(x, 0, z));
                m.Prism(Chamfered(h, h * 0.4f), 0, H * 0.75f, c, 1);
                m.Prism(Chamfered(h * 0.55f, h * 0.22f), H * 0.75f, H, c, 1);
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>Ninefold trim emission mask: only the saturated violet crystal pixels (blue-dominant, low green) glow.</summary>
        public static Color CrystalMask(Color c) =>
            c.b > 0.8f && c.r > 0.5f && c.g < 0.5f ? new Color(c.r, c.g, c.b, 1) : Color.black;

        /// <summary>512² = one 2 m floor tile: dark blue-grey granite with mottling and black hairline cracks; no violet, so it
        /// never passes <see cref="CrystalMask"/>.</summary>
        public static byte[] NinefoldFloorPng() => Png(512, (x, y) =>
        {
            float crack = Mathf.Abs(Mathf.Sin(x * 0.027f + 1.9f * Mathf.Sin(y * 0.021f)) - 0.6f * Mathf.Sin(y * 0.037f + 2f));
            if (crack < 0.012f) return new Color32(18, 17, 22, 255);
            float g = 0.75f + 0.15f * Mathf.Sin(x * 0.011f - y * 0.014f) + 0.1f * Hash(x, y);
            return new Color32((byte)(78 * g), (byte)(80 * g), (byte)(92 * g), 255);
        });

        /// <summary>512² = one 2 x 4.5 m wall tile: dark mottled rock with chisel streaks and two slanted, tapering, broken
        /// violet crystal veins that pass <see cref="CrystalMask"/> (the wall's only glow).</summary>
        public static byte[] NinefoldTrimPng(bool feature = false) => Png(512, (x, y) =>
        {
            float rich = Rich(y);
            if (feature) // a fan of crystals per metre, rooted on the 2.7 m ledge and kept inside its 0.9 m block row
            {
                float px = (Mathf.Repeat(x, 256) - 128) / 256f, py = (y - 308) / 113.8f;
                foreach (var (deg, len, w) in new[] { (3f, 0.85f, 0.075f), (-17f, 0.68f, 0.06f), (21f, 0.62f, 0.06f), (-38f, 0.5f, 0.05f), (42f, 0.45f, 0.05f) })
                {
                    float s = Mathf.Sin(deg * Mathf.Deg2Rad), c = Mathf.Cos(deg * Mathf.Deg2Rad), along = px * s + py * c, across = px * c - py * s;
                    if (py < 0 || along > len || Mathf.Abs(across) > w * Mathf.Min(1, (len - along) / 0.15f)) continue;
                    return across < 0 ? new Color32(225, 105, 255, 255) : new Color32(140, 48, 220, 255);
                }
            }
            else if (Hash(x / 48, 8) >= 0.3f) // gaps: the vein breaks up into fractured runs
            {
                float vy = 390 - (x - 256) * 0.15f + 30f * Mathf.Sin(x * 0.011f + 3f) + 6f * Mathf.Sin(x * 0.05f + 1);
                float w = 2.6f + 1.8f * Mathf.Sin(x * 0.03f + 1.7f), d = Mathf.Abs(y - vy);
                if (d < w * 0.4f) return new Color32(245, 120, 255, 255);
                if (d < w) return new Color32(170, 60, 240, 255);
            }
            float streak = 0.92f + 0.08f * Mathf.Sin(x * 0.4f + 3f * Mathf.Sin(y * 0.05f));
            float mottle = 0.12f * Mathf.Sin(x * 0.05f + 2f * Mathf.Sin(y * 0.03f)) * Mathf.Sin(y * 0.045f + x * 0.01f);
            float g = (0.82f + mottle * Mathf.Lerp(0.4f, 1, rich) + 0.12f * Hash(x / 2, y / 2)) * streak * Mathf.Lerp(1.9f, 1, rich); // paler low down: dark bodies stand out
            return new Color32((byte)(70 * g), (byte)(66 * g), (byte)(78 * g), 255);
        });

        // ---------------- Velorum pieces + procedural base maps ----------------

        /// <summary>Wall box that leaves the 2 x 3 m door opening free (door = false: a plain box).</summary>
        private static void WallBox(KitMesh m, bool door, Vector3 a, Vector3 b, KitSlot s, Vector2 off = default)
        {
            if (!door || a.y >= 3f || a.x >= 1 || b.x <= -1) { m.Box(a, b, s, RackTile, off); return; }
            if (a.x < -1) m.Box(a, V(-1, b.y, b.z), s, RackTile, off);
            if (b.x > 1) m.Box(V(1, a.y, a.z), b, s, RackTile, off);
            if (b.y > 3f) m.Box(V(Mathf.Max(a.x, -1), 3f, a.z), V(Mathf.Min(b.x, 1), b.y, b.z), s, RackTile, off);
        }

        private static readonly Vector2 SwatchTile = new Vector2(1000, 1000); // every UV lands on the base map's corner texel

        /// <summary>4 x 4.5 m auction-house wall, z in [-0.25, 0.25], face +Z: gold plinth, posts, dado rail and cornice (the gilt
        /// bands of the base map line up with them), raised plum panels with a gold + magenta lozenge.</summary>
        private static void VelorumWall(KitMesh m, bool door)
        {
            const float Z0 = -0.25f, ZB = -0.05f;
            var t = KitSlot.Trim;
            WallBox(m, door, V(-2, 0, Z0), V(2, 4.5f, ZB), t);
            WallBox(m, door, V(-2, 0, ZB), V(2, 0.3f, 0.2f), t);
            WallBox(m, door, V(-2, 1.1f, ZB), V(2, 1.2f, 0.1f), t);
            m.Box(V(-2, 4.1f, ZB), V(2, 4.5f, 0.25f), t, RackTile);
            m.Box(V(-2, 4.02f, ZB), V(2, 4.07f, 0.16f), KitSlot.Neon, RackTile);
            foreach (var (a, b) in new[] { (-2f, -1.85f), (-0.075f, 0.075f), (1.85f, 2f) })
                WallBox(m, door, V(a, 0.3f, ZB), V(b, 4.02f, 0.18f), t);
            foreach (float x in new[] { -0.96f, 0.96f }) WallBox(m, door, V(x - 0.72f, 1.42f, ZB), V(x + 0.72f, 3.7f, 0.03f), t);
            if (door)
            {
                foreach (float x in new[] { -1.12f, 1f }) m.Box(V(x, 0, ZB), V(x + 0.12f, 3.12f, 0.2f), t, SwatchTile);
                m.Box(V(-1, 3, ZB), V(1, 3.12f, 0.2f), t, SwatchTile);
                m.Box(V(-1, 3.14f, ZB), V(1, 3.18f, 0.1f), KitSlot.Neon, RackTile);
            }
            foreach (float x in door ? new[] { -1.45f, 1.45f } : new[] { -0.96f, 0.96f })
            {
                float r = door ? 0.18f : 0.34f;
                var xf = m.Xf;
                m.Xf = xf * Matrix4x4.TRS(V(x, 2.5f, 0), Quaternion.Euler(0, 0, 45), Vector3.one);
                m.Box(V(-r, -r, 0), V(r, r, 0.08f), t, SwatchTile);
                m.Box(V(-r * 0.4f, -r * 0.4f, 0.08f), V(r * 0.4f, r * 0.4f, 0.12f), KitSlot.Neon, RackTile);
                m.Xf = xf;
            }
        }

        /// <summary>Gold column with a magenta collar at the foot and head.</summary>
        private static void VelorumPillar(KitMesh m)
        {
            const float Gold = 1000f;
            m.Prism(Chamfered(0.45f, 0.12f), 0, 0.35f, KitSlot.Trim, Gold);
            m.Prism(Chamfered(0.36f, 0.1f), 0.35f, 0.42f, KitSlot.Neon, 2);
            m.Prism(Chamfered(0.3f, 0.12f), 0.42f, 4.05f, KitSlot.Floor, 2);
            m.Prism(Chamfered(0.36f, 0.1f), 4.05f, 4.12f, KitSlot.Neon, 2);
            m.Prism(Chamfered(0.45f, 0.12f), 4.12f, 4.5f, KitSlot.Trim, Gold);
            foreach (float y in new[] { 1.4f, 3f }) m.Prism(Chamfered(0.34f, 0.13f), y, y + 0.12f, KitSlot.Trim, Gold);
        }

        /// <summary>3 m golden scales on a round dais (one material, as a hero must): the left pan holds coin stacks and hangs lower.</summary>
        private static void ScalesPlaceholder(KitMesh m)
        {
            const float Gold = 1000f;
            var t = KitSlot.Trim;
            m.Prism(Chamfered(1.5f, 0.45f), 0, 0.2f, t, Gold);
            m.Prism(Chamfered(1.2f, 0.36f), 0.2f, 0.4f, t, Gold);
            m.Prism(Chamfered(0.4f, 0.12f), 0.4f, 0.6f, t, Gold);
            m.Prism(Chamfered(0.12f, 0.04f), 0.6f, 2.8f, t, Gold);
            m.Prism(Chamfered(0.2f, 0.08f), 2.8f, 3f, t, Gold);
            m.Xf = Matrix4x4.TRS(V(0, 2.6f, 0), Quaternion.Euler(0, 0, 6), Vector3.one);
            m.Box(V(-1.2f, -0.06f, -0.06f), V(1.2f, 0.06f, 0.06f), t, SwatchTile);
            foreach (var (x, y, coins) in new[] { (-1f, 1.05f, 4), (1f, 1.3f, 0) })
            {
                m.Xf = Matrix4x4.Translate(V(x, y, 0));
                m.Prism(Chamfered(0.45f, 0.15f), 0, 0.08f, t, Gold);
                float top = 2.6f + x * 0.105f - y;
                foreach (var (dx, dz) in new[] { (-0.38f, 0f), (0.38f, 0f), (0f, -0.38f), (0f, 0.38f) }) // chains lean in to the beam
                {
                    var foot = V(dx, 0.08f, dz); var dir = V(0, top, 0) - foot;
                    m.Xf = Matrix4x4.TRS(V(x, y, 0) + foot, Quaternion.FromToRotation(Vector3.up, dir), Vector3.one);
                    m.Box(V(-0.015f, 0, -0.015f), V(0.015f, dir.magnitude, 0.015f), t, SwatchTile);
                }
                for (int i = 0; i < coins; i++)
                {
                    m.Xf = Matrix4x4.Translate(V(x + 0.16f * ((i & 1) * 2 - 1), y, 0.16f * ((i & 2) - 1)));
                    m.Prism(Chamfered(0.12f, 0.04f), 0.08f, 0.2f + 0.07f * i, t, Gold);
                }
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>Velorum trim emission mask: only the saturated magenta inlay lines glow.</summary>
        public static Color MagentaMask(Color c) => c.r > 0.85f && c.b > 0.5f && c.g < 0.35f ? new Color(c.r, c.g, c.b, 1) : Color.black;

        /// <summary>512² = one 2 m floor tile: dark warm marble with pale broken veins, thin gold inlay on a 1 m grid with a
        /// small gold lozenge at each crossing. Not emissive.</summary>
        public static byte[] VelorumFloorPng() => Png(512, (x, y) =>
        {
            int gx = Mathf.Min(x % 256, 256 - x % 256), gy = Mathf.Min(y % 256, 256 - y % 256);
            float n = 0.9f + 0.1f * Hash(x, y);
            if (gx < 3 || gy < 3 || gx + gy < 30) return new Color32((byte)(200 * n), (byte)(150 * n), (byte)(62 * n), 255);
            float vein = Mathf.Abs(Mathf.Sin(x * 0.019f + 2.1f * Mathf.Sin(y * 0.013f + 1f)) - 0.7f * Mathf.Sin(y * 0.031f + x * 0.007f));
            if (vein < 0.03f && Hash(x / 40, y / 40) > 0.35f) return new Color32((byte)(128 * n), (byte)(108 * n), (byte)(118 * n), 255);
            float g = n * (0.85f + 0.15f * Mathf.Sin(x * 0.009f + 2f * Mathf.Sin(y * 0.012f)));
            return new Color32((byte)(72 * g), (byte)(58 * g), (byte)(70 * g), 255);
        });

        /// <summary>512² = one 2 x 4.5 m wall tile: gilt bands where <see cref="VelorumWall"/> puts its plinth, posts, dado and
        /// cornice (the corner texel is gold too: the swatch), plum lacquer with a faint lozenge damask, two magenta inlay lines.</summary>
        public static byte[] VelorumTrimPng() => Png(512, (x, y) =>
        {
            float u = x / 512f, v = y / 512f * 4.5f, n = 0.92f + 0.08f * Hash(x, y);
            if (u < 0.08f || u > 0.92f || v < 0.31f || v > 4.08f || (v > 1.09f && v < 1.21f))
                return new Color32((byte)(222 * n), (byte)(168 * n), (byte)(72 * n), 255);
            if (u > 0.12f && u < 0.88f && (Mathf.Abs(v - 1.31f) < 0.014f || Mathf.Abs(v - 3.86f) < 0.014f)) return new Color32(255, 80, 150, 255);
            bool damask = (x + y) % 64 < 3 || (x - y + 512) % 64 < 3;
            float g = n * (damask ? 1.45f : 1f);
            return new Color32((byte)(104 * g), (byte)(34 * g), (byte)(76 * g), 255);
        });

        // ---------------- The Tide pieces + procedural base maps ----------------

        /// <summary>4 x 4.5 m ship-hull wall, z in [-0.25, 0.25], face +Z: riveted plate, footing, curved-in frames (two steps),
        /// two stringers, two pipes, a steel ring round each glowing porthole of the base map.</summary>
        private static void HullWall(KitMesh m, bool door)
        {
            const float Z0 = -0.25f, ZB = -0.05f;
            var t = KitSlot.Trim;
            if (door) // shift the base map so each side panel gets its porthole at x = -1.5 / 1.5, clear of the opening
            {
                m.Box(V(-2, 0, Z0), V(-1.02f, 4.5f, ZB), t, RackTile, new Vector2(0.25f, 0));
                m.Box(V(1.02f, 0, Z0), V(2, 4.5f, ZB), t, RackTile, new Vector2(-0.25f, 0));
                m.Box(V(-1.02f, 3, Z0), V(1.02f, 4.5f, ZB), t, RackTile);
            }
            else m.Box(V(-2, 0, Z0), V(2, 4.5f, ZB), t, RackTile);
            WallBox(m, door, V(-2, 0, ZB), V(2, 0.4f, 0.18f), t, HullPlain);
            m.Box(V(-2, 4.1f, ZB), V(2, 4.5f, 0.25f), t, RackTile, HullPlain);
            WallBox(m, door, V(-2, 0.46f, ZB), V(2, 0.5f, 0.1f), KitSlot.Neon);                    // waterline strip
            foreach (var (a, b) in new[] { (-2f, -1.86f), (-0.07f, 0.07f), (1.86f, 2f) })          // frames, deeper at foot and head
            {
                WallBox(m, door, V(a, 0.5f, ZB), V(b, 4.1f, 0.1f), t, HullPlain);
                WallBox(m, door, V(a, 0.5f, 0.1f), V(b, 0.9f, 0.18f), t, HullPlain);
                m.Box(V(a, 3.5f, 0.1f), V(b, 4.1f, 0.2f), t, RackTile, HullPlain);
            }
            foreach (float y in new[] { 1.3f, 3.1f }) WallBox(m, door, V(-2, y, ZB), V(2, y + 0.1f, 0.04f), t, HullPlain);
            Pipe(m, 3.65f, 0.12f, 0.08f, -2, 2);
            Pipe(m, 3.88f, 0.14f, 0.05f, -2, 2);
            if (door)
            {
                foreach (float x in new[] { -1.14f, 1f }) m.Box(V(x, 0, Z0), V(x + 0.14f, 3.14f, 0.2f), t, new Vector2(1000, 4.5f), new Vector2(0.15f, 0)); // one texel column, clear of the portholes
                m.Box(V(-1, 3, ZB), V(1, 3.14f, 0.2f), t, RackTile, HullPlain);
                m.Box(V(-1, 3.18f, ZB), V(1, 3.22f, 0.12f), KitSlot.Neon, RackTile);
            }
            var xf = m.Xf;
            foreach (float x in door ? new[] { -1.5f, 1.5f } : new[] { -1f, 1f })
                for (int i = 0; i < 8; i++) // octagonal ring round the porthole at (x, 2.2)
                {
                    m.Xf = xf * Matrix4x4.TRS(V(x, 2.2f, 0), Quaternion.Euler(0, 0, 45 * i), Vector3.one);
                    m.Box(V(-0.21f, 0.4f, ZB), V(0.21f, 0.5f, 0.06f), t, RackTile, HullPlain);
                }
            m.Xf = xf;
        }

        private static readonly Vector2 HullPlain = new Vector2(0, 0.31f); // shifts proud boxes off the porthole rows' centre

        /// <summary>Bulkhead column: chamfered steel shaft with collars and one blue strip per face.</summary>
        private static void HullPillar(KitMesh m)
        {
            m.Prism(Chamfered(0.45f, 0.15f), 0, 0.4f, KitSlot.Floor, 2);
            m.Prism(Chamfered(0.32f, 0.12f), 0.4f, 4.1f, KitSlot.Floor, 2);
            m.Prism(Chamfered(0.45f, 0.15f), 4.1f, 4.5f, KitSlot.Floor, 2);
            foreach (float y in new[] { 1.2f, 3.1f }) m.Prism(Chamfered(0.38f, 0.14f), y, y + 0.16f, KitSlot.Floor, 2);
            for (int i = 0; i < 4; i++)
            {
                m.Xf = Matrix4x4.Rotate(Quaternion.Euler(0, 90 * i, 0));
                m.Box(V(-0.04f, 1.5f, 0.32f), V(0.04f, 2.9f, 0.345f), KitSlot.Neon, RackTile);
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>3.2 m steel diving bell (one material, as a hero must): stepped dome on a flared skirt, four portholes whose
        /// glass samples the base map's glow, lifting ring on top.</summary>
        private static void DivingBellPlaceholder(KitMesh m)
        {
            var t = KitSlot.Trim;
            foreach (var (h, y0, y1) in new[] { (1.3f, 0f, 0.25f), (1.1f, 0.25f, 0.5f), (1f, 0.5f, 2f), (0.88f, 2f, 2.3f), (0.66f, 2.3f, 2.55f), (0.36f, 2.55f, 2.7f) })
                m.Prism(Chamfered(h, h * 0.55f), y0, y1, t, 1000);
            m.Box(V(-0.22f, 2.7f, -0.05f), V(-0.12f, 3.1f, 0.05f), t, SwatchTile);
            m.Box(V(0.12f, 2.7f, -0.05f), V(0.22f, 3.1f, 0.05f), t, SwatchTile);
            m.Box(V(-0.22f, 3.1f, -0.05f), V(0.22f, 3.2f, 0.05f), t, SwatchTile);
            for (int i = 0; i < 4; i++)
            {
                m.Xf = Matrix4x4.Rotate(Quaternion.Euler(0, 90 * i, 0));
                m.Box(V(-0.36f, 1f, 1f), V(0.36f, 1.72f, 1.06f), t, SwatchTile);
                m.Box(V(-0.26f, 1.1f, 1.06f), V(0.26f, 1.62f, 1.09f), t, SwatchTile, new Vector2(0.5f, 2.2f / 4.5f)); // glass = porthole centre texel
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>The Tide trim emission mask: only the bright blue porthole glass glows.</summary>
        public static Color PortholeMask(Color c) => c.b > 0.9f && c.g > 0.4f && c.r < 0.6f ? new Color(c.r, c.g, c.b, 1) : Color.black;

        /// <summary>512² = one 2 m floor tile: four 1 m dark blue steel deck plates with raised anti-slip dashes, rivets in the
        /// corners and lighter wet patches. Not emissive.</summary>
        public static byte[] TideFloorPng() => Png(512, (x, y) =>
        {
            int px = x % 256, py = y % 256;
            if (px < 3 || py < 3) return new Color32(16, 22, 30, 255);
            float n = 0.9f + 0.1f * Hash(x, y);
            int rx = Mathf.Min(px, 256 - px) - 18, ry = Mathf.Min(py, 256 - py) - 18;
            if (rx * rx + ry * ry < 30) return new Color32((byte)(130 * n), (byte)(150 * n), (byte)(168 * n), 255);
            bool flip = ((px / 32) + (py / 32)) % 2 == 0;                 // tread: short dashes, alternating diagonals
            int dx = px % 32 - 16, dy = (py % 32 - 16) * (flip ? 1 : -1);
            bool tread = Mathf.Abs(dx - dy) < 4 && Mathf.Abs(dx + dy) < 18;
            float wet = Mathf.Sin(x * 0.0123f + 1.7f * Mathf.Sin(y * 0.0123f)) + Mathf.Sin(y * 0.0245f + 1.1f * Mathf.Sin(x * 0.0123f));
            float g = n * (tread ? 1.45f : 1f) * (wet > 0.9f ? 1.25f : 1f);
            return new Color32((byte)(58 * g), (byte)(80 * g), (byte)(104 * g), 255);
        });

        /// <summary>512² = one 2 x 4.5 m wall tile: blue-grey hull plates with seams, rivet rows and faint salt streaks, one round
        /// glowing porthole at (u 0.5, 2.2 m) that passes <see cref="PortholeMask"/>.</summary>
        public static byte[] TideTrimPng() => Png(512, (x, y) =>
        {
            float mx = x / 256f, my = y / 512f * 4.5f, n = 0.92f + 0.08f * Hash(x, y);
            float d = Mathf.Sqrt((mx - 1f) * (mx - 1f) + (my - 2.2f) * (my - 2.2f));
            if (d < 0.34f)
            {
                float w = 0.8f + 0.2f * Mathf.Sin(my * 14f + 2f * Mathf.Sin(mx * 6f)); // caustic bands behind the glass
                return new Color32((byte)(50 * w), (byte)(100 + 40 * w), 255, 255);
            }
            if (d < 0.42f) return new Color32(28, 40, 54, 255);
            float sy = Mathf.Repeat(my, 1.125f), sx = Mathf.Repeat(mx + (Mathf.FloorToInt(my / 1.125f) % 2) * 0.5f, 1f);
            bool swatch = x < 8 && y < 8; // plain plate at the corner texel (SwatchTile)
            if (!swatch && (sy < 0.02f || sx < 0.012f)) return new Color32(24, 34, 46, 255);
            float ry = Mathf.Min(sy, 1.125f - sy) - 0.07f, rx = Mathf.Repeat(mx, 0.125f) - 0.0625f;
            if (rx * rx + ry * ry < 0.0003f) return new Color32((byte)(140 * n), (byte)(164 * n), (byte)(184 * n), 255);
            float streak = Hash(x / 5, 3) > 0.86f ? 1.15f : 1f;
            float g = n * streak * (0.9f + 0.1f * Mathf.Sin(mx * 3.1f + 2f * Mathf.Sin(my * 1.4f)));
            return new Color32((byte)(62 * g), (byte)(90 * g), (byte)(120 * g), 255);
        });

        // ---------------- Obsidian Throne pieces + procedural base maps ----------------

        /// <summary>4 x 4.5 m obsidian wall, z in [-0.25, 0.25], face +Z: back slab, footing, cornice, tall blades of dark glass
        /// turned a few degrees so each catches the light differently, crimson neon in the gaps and under the cornice.</summary>
        private static void ObsidianWall(KitMesh m, bool door)
        {
            const float Z0 = -0.25f, ZB = -0.05f;
            var t = KitSlot.Trim;
            WallBox(m, door, V(-2, 0, Z0), V(2, 4.5f, ZB), t);
            WallBox(m, door, V(-2, 0, ZB), V(2, 0.35f, 0.22f), t);
            m.Box(V(-2, 4.15f, ZB), V(2, 4.5f, 0.25f), t, RackTile);
            m.Box(V(-2, 4.06f, ZB), V(2, 4.1f, 0.14f), KitSlot.Neon, RackTile);
            float[] turn = { 10, -8, 12, -11, 7, -10 }, head = { 3.9f, 3.4f, 3.8f, 3.6f, 3.95f, 3.3f };
            var xf = m.Xf;
            for (int i = 0; i < 6; i++)
            {
                float x = -1.67f + 0.668f * i;
                if (door && Mathf.Abs(x) < 1.3f) continue;
                m.Xf = xf * Matrix4x4.TRS(V(x, 0, 0), Quaternion.Euler(0, turn[i], 0), Vector3.one);
                m.Box(V(-0.29f, 0.35f, -0.1f), V(0.29f, head[i], 0.1f), t, RackTile, new Vector2(0.17f * i, 0));
                m.Box(V(-0.2f, head[i], -0.1f), V(0.2f, head[i] + 0.12f, 0.06f), t, RackTile, new Vector2(0.17f * i, 0)); // stepped tip
            }
            m.Xf = xf;
            foreach (float x in door ? new[] { -1.24f, 1.24f } : new[] { -1.336f, 0f, 1.336f })
                m.Box(V(x - 0.015f, 2.4f, ZB), V(x + 0.015f, 3.2f, 0.02f), KitSlot.Neon, RackTile);
            if (door)
            {
                foreach (float x in new[] { -1.16f, 1f }) m.Box(V(x, 0, ZB), V(x + 0.16f, 3.16f, 0.22f), t, RackTile);
                m.Box(V(-1, 3, ZB), V(1, 3.16f, 0.22f), t, RackTile);
                m.Box(V(-1, 3.2f, ZB), V(1, 3.25f, 0.12f), KitSlot.Neon, RackTile);
            }
        }

        /// <summary>Obsidian obelisk column: wide foot, two crossed shafts (eight sharp edges), crimson strips, wide head.</summary>
        private static void ObsidianPillar(KitMesh m)
        {
            m.Prism(Chamfered(0.45f, 0.1f), 0, 0.4f, KitSlot.Trim, 2);
            m.Prism(Chamfered(0.3f, 0.02f), 0.4f, 4.15f, KitSlot.Trim, 2);
            m.Prism(Chamfered(0.45f, 0.1f), 4.15f, 4.5f, KitSlot.Trim, 2);
            for (int i = 0; i < 4; i++)
            {
                m.Xf = Matrix4x4.Rotate(Quaternion.Euler(0, 90 * i, 0));
                m.Box(V(-0.03f, 0.6f, 0.3f), V(0.03f, 3.9f, 0.32f), KitSlot.Neon, RackTile);
            }
            m.Xf = Matrix4x4.Rotate(Quaternion.Euler(0, 45, 0));
            m.Prism(Chamfered(0.27f, 0.02f), 0.4f, 4.15f, KitSlot.Trim, 2);
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>3.4 m throne on a two-step dais, facing +Z (one material, as a hero must): the crimson cracks of the trim map
        /// run through it; the back is a fan of five blades.</summary>
        private static void ThronePlaceholder(KitMesh m)
        {
            var t = KitSlot.Trim; var tile = new Vector2(1.5f, 2.2f); // denser cracks than the walls
            var crack = new Vector2(0.25f, 0); // puts a crack down the middle of every back blade
            m.Box(V(-1.5f, 0, -1.3f), V(1.5f, 0.2f, 1.3f), t, tile);
            m.Box(V(-1.2f, 0.2f, -1.15f), V(1.2f, 0.4f, 0.9f), t, tile);
            m.Box(V(-0.6f, 0.4f, -0.7f), V(0.6f, 0.95f, 0.5f), t, tile);                       // seat
            foreach (float s in new[] { -1f, 1f })
            {
                m.Box(V(s * 0.72f - 0.14f, 0.4f, -0.7f), V(s * 0.72f + 0.14f, 1.35f, 0.55f), t, tile);   // arm
                m.Box(V(s * 0.72f - 0.18f, 1.35f, -0.7f), V(s * 0.72f + 0.18f, 1.45f, 0.65f), t, tile);
            }
            foreach (var (deg, w, h) in new[] { (0f, 0.3f, 3f), (13f, 0.2f, 2.6f), (-13f, 0.2f, 2.6f), (27f, 0.16f, 2.1f), (-27f, 0.16f, 2.1f) })
            {
                m.Xf = Matrix4x4.TRS(V(0, 0.4f, -0.85f), Quaternion.Euler(0, 0, deg), Vector3.one);
                m.Box(V(-w, 0, -0.12f), V(w, h - 0.3f, 0.12f), t, tile, crack);
                m.Box(V(-w * 0.5f, h - 0.3f, -0.08f), V(w * 0.5f, h, 0.08f), t, tile);
            }
            m.Xf = Matrix4x4.identity;
        }

        /// <summary>Obsidian trim emission mask: only the saturated crimson crack pixels glow.</summary>
        public static Color CrimsonMask(Color c) => c.r > 0.85f && c.g < 0.35f && c.b < 0.35f ? new Color(c.r, c.g, c.b, 1) : Color.black;

        /// <summary>512² = one 2 m floor tile: near-black volcanic glass with soft grey flow bands and thin dark-red veins (too
        /// dark for <see cref="CrimsonMask"/>, so the floor never glows).</summary>
        public static byte[] ObsidianFloorPng() => Png(512, (x, y) =>
        {
            float a = x * Mathf.PI / 256f, b = y * Mathf.PI / 256f, n = 0.92f + 0.08f * Hash(x, y); // whole periods: tiles without a seam
            float vein = Mathf.Abs(Mathf.Sin(2 * a + 1.6f * Mathf.Sin(b)) - 0.7f * Mathf.Sin(3 * b + Mathf.Sin(a)));
            if (vein < 0.025f && Hash(x / 32, y / 32) > 0.4f) return new Color32((byte)(130 * n), (byte)(26 * n), (byte)(30 * n), 255);
            float flow = Mathf.Sin(3 * a + 2 * b + 2f * Mathf.Sin(2 * b + Mathf.Sin(a)));
            float g = n * (1f + 0.3f * Mathf.Max(0, flow));
            return new Color32((byte)(62 * g), (byte)(56 * g), (byte)(62 * g), 255);
        });

        /// <summary>512² = one 2 x 4.5 m wall tile: angular facets of dark glass in four greys, split by two branching crimson
        /// cracks (jagged and broken) that pass <see cref="CrimsonMask"/>.</summary>
        public static byte[] ObsidianTrimPng(bool feature = false) => Png(512, (x, y) =>
        {
            float rich = Rich(y);
            if (feature) // a crown of ember blades, one every 0.25 m
            {
                float tip = 335 + 60 * Hash(x / 64, 3), half = 9 * Mathf.Min(Mathf.InverseLerp(tip, tip - 45, y), Mathf.InverseLerp(285, 300, y)), d = Mathf.Abs(x % 64 - 32);
                if (d < half) return new Color32(255, 46, 40, 255);
                if (half > 0 && d < half + 4f) return new Color32(96, 14, 18, 255);
            }
            for (int k = 0; k < 2 && !feature && y > 285; k++)
            {
                int seg = y / 37, next = seg + 1;
                if (Hash(seg, 31 + k) < 0.3f) continue; // gaps: the crack comes and goes
                float xa = 130 + 250 * k + 70 * (Hash(seg % 14, 11 + 37 * k) - 0.5f), xb = 130 + 250 * k + 70 * (Hash(next % 14, 11 + 37 * k) - 0.5f);
                float d = Mathf.Abs(x - Mathf.Lerp(xa, xb, y % 37 / 37f)), w = 1.8f + 2.2f * Hash(seg, 5 + k);
                if (d < w) return new Color32(255, 46, 40, 255);
                if (d < w + 3f) return new Color32(96, 14, 18, 255);
            }
            // facets: nearest of a jittered 8 x 8 point grid (wraps), each cell one flat grey with a pale bevel at its border
            float d1 = 1e9f, d2 = 1e9f; int id = 0;
            int cx = x / 64, cy = y / 64;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int gx = (cx + i + 8) % 8, gy = (cy + j + 8) % 8;
                    float px = (cx + i + Hash(gx, gy + 50)) * 64, py = (cy + j + Hash(gx + 90, gy)) * 64;
                    float d = (x - px) * (x - px) + (y - py) * (y - py) * 0.4f;
                    if (d < d1) { d2 = d1; d1 = d; id = gx * 8 + gy; } else if (d < d2) d2 = d;
                }
            bool bevel = Mathf.Sqrt(d2) - Mathf.Sqrt(d1) < 2.5f;
            float g = Mathf.Lerp(1, bevel ? 1.5f : 0.75f + 0.5f * Hash(id, 77), Mathf.Lerp(0.35f, 1, rich)) * (0.95f + 0.05f * Hash(x, y));
            return new Color32((byte)(72 * g), (byte)(64 * g), (byte)(72 * g), 255);
        });

        private static byte[] Png(int size, Func<int, int, Color32> px)
        {
            var c = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) c[y * size + x] = px(x, y);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(c);
            var png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            return png;
        }

        /// <summary>Deterministic per-pixel noise in [0, 1).</summary>
        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFF) / 65536f;
            }
        }

        /// <summary>512² = one 2 m floor tile: 8 dark lacquered planks with grain, staggered end joints, dark seams.</summary>
        public static byte[] IronDojoFloorPng() => Png(512, (x, y) =>
        {
            int row = y / 64;
            int joint = (row * 197) % 256;
            if (y % 64 < 2 || (x + joint) % 256 < 2) return new Color32(14, 8, 6, 255);
            float g = 0.78f + 0.14f * Mathf.Sin(x * 0.045f + 3f * Mathf.Sin(y * 0.21f + row)) + 0.08f * Hash(x, y);
            return new Color32((byte)(70 * g), (byte)(36 * g), (byte)(26 * g), 255);
        });

        /// <summary>512² = one 2 m shoji tile: dark lacquer frame + kumiko grid over warm paper (the paper passes
        /// <see cref="LampMask"/>, so it is the trim's glow) and an iron kick band along the bottom.</summary>
        public static byte[] IronDojoTrimPng() => Png(512, (x, y) =>
        {
            if (y < 40) { byte i = (byte)(34 + 8 * Hash(x, y)); return new Color32(i, i, (byte)(i + 4), 255); }
            bool rail = x < 20 || x >= 492 || y < 60 || y >= 492;
            bool bar = (x % 118) < 6 || ((y - 40) % 113) < 6;
            if (rail || bar) { float g = 0.85f + 0.15f * Hash(x, y); return new Color32((byte)(52 * g), (byte)(16 * g), (byte)(12 * g), 255); }
            float f = Hash(x / 2, y / 2);
            return new Color32((byte)(250 + 5 * f), (byte)(228 + 10 * f), (byte)(192 + 12 * f), 255);
        });

        /// <summary>Writes a generated base map and points a URP/Lit material at it (created on first run).</summary>
        /// <summary>Writes a <see cref="BiomeKit.TrimPng"/> kit's wall trim and its feature-wall twin: base map, glow mask, material.</summary>
        public static void SaveTrim(BiomeKit kit)
        {
            foreach (bool feature in new[] { false, true })
            {
                string path = feature ? kit.FeatureMat : kit.SlotMaterials[(int)KitSlot.Trim];
                ProceduralLitMat(path, $"{kit.Root}/Textures/{Path.GetFileNameWithoutExtension(path)}.png", kit.TrimPng(feature));
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                MakeEmissive(mat, ExtractTexture(mat.GetTexture("_BaseMap"), $"{kit.Root}/Textures/{kit.Name}_{(feature ? "Feature" : "Trim")}EmissionMask.png", true,
                    kit.TrimMask ?? LampMask), kit.EmissionTint);
                mat.SetFloat("_Smoothness", kit.Smoothness);
                mat.SetFloat("_Metallic", kit.Metallic);
            }
        }

        private static void ProceduralLitMat(string matPath, string texPath, byte[] png)
        {
            File.WriteAllBytes(texPath, png);
            AssetDatabase.ImportAsset(texPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
        }

        private static Mesh SaveMesh(string path, KitMesh km, out KitSlot[] slots)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            km.Fill(mesh, out slots);
            mesh.name = Path.GetFileNameWithoutExtension(path);
            Unwrapping.GenerateSecondaryUVSet(mesh);
            if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void SavePrefab(BiomeKit kit, KitPiece piece, Mesh mesh, Material[] mats)
        {
            var go = new GameObject($"{kit.Name}_{piece.Name}");
            try
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                bool hero = piece.SourceModel != null || piece.CoverRadius > 0; // probe-lit either way
                mr.receiveGI = hero ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;
                foreach (var b in piece.Colliders ?? new[] { mesh.bounds })
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = b.center; bc.size = b.size;
                }
                if (piece.Mount.HasValue)
                {
                    var mount = new GameObject("LightMount");
                    mount.transform.SetParent(go.transform, false);
                    mount.transform.localPosition = piece.Mount.Value;
                }
                if (piece.CoverRadius > 0)
                {
                    go.AddComponent<Ronin7.Core.Cover>().Radius = piece.CoverRadius;
                    var shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    UnityEngine.Object.DestroyImmediate(shadow.GetComponent<Collider>());
                    shadow.name = "ContactShadow";
                    shadow.transform.SetParent(go.transform, false);
                    shadow.transform.SetLocalPositionAndRotation(V(0, 0.02f, 0), Quaternion.Euler(90, 0, 0));
                    shadow.transform.localScale = V(piece.Size.x * 1.5f, piece.Size.z * 1.7f, 1);
                    var sr = shadow.GetComponent<MeshRenderer>();
                    sr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Ronin7/Resources/Vfx/BlobShadow.mat");
                    sr.shadowCastingMode = ShadowCastingMode.Off;
                    sr.receiveGI = ReceiveGI.LightProbes;
                    sr.lightProbeUsage = LightProbeUsage.Off;
                    sr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                // The hero is probe-lit so its mesh can be swapped / retopo'd without a rebake.
                var flags = hero ? StaticEditorFlags.BatchingStatic : StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic;
                if (piece.Occluder) flags |= StaticEditorFlags.OccluderStatic;
                foreach (var t in go.GetComponentsInChildren<Transform>())
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
                PrefabUtility.SaveAsPrefabAsset(go, kit.PrefabPath(piece));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        /// <summary>Copies the source model's mesh (node transform baked in) into the kit's mesh asset, scaled to
        /// <see cref="KitPiece.HeroDiameter"/> with the pivot at bottom-centre; extracts its glTF textures to PNGs and
        /// builds a URP/Lit material from them.</summary>
        private static Mesh SaveHeroMesh(BiomeKit kit, KitPiece piece, out Material mat)
        {
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(piece.SourceModel);
            if (root == null) throw new FileNotFoundException("Hero source model missing", piece.SourceModel);
            var mf = root.GetComponentInChildren<MeshFilter>();
            var src = mf.sharedMesh;
            var xf = Matrix4x4.Rotate(Quaternion.Euler(0f, piece.HeroYaw, 0f)) * root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            var v = src.vertices; var n = src.normals; var tg = src.tangents;
            for (int i = 0; i < v.Length; i++) v[i] = xf.MultiplyPoint3x4(v[i]);
            var b = GeometryUtility.CalculateBounds(v, Matrix4x4.identity);
            float s = piece.HeroDiameter / Mathf.Max(b.size.x, b.size.y, b.size.z);
            var off = new Vector3(b.center.x, b.min.y, b.center.z);
            for (int i = 0; i < v.Length; i++) v[i] = (v[i] - off) * s;
            for (int i = 0; i < n.Length; i++) n[i] = xf.MultiplyVector(n[i]).normalized;
            for (int i = 0; i < tg.Length; i++) { var t = xf.MultiplyVector(tg[i]).normalized; tg[i] = new Vector4(t.x, t.y, t.z, tg[i].w); }

            string path = $"{kit.MeshDir}/{kit.Name}_{piece.Name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.indexFormat = src.indexFormat;
            mesh.vertices = v; mesh.normals = n; mesh.tangents = tg; mesh.uv = src.uv;
            mesh.triangles = src.triangles;
            mesh.RecalculateBounds();
            mesh.name = Path.GetFileNameWithoutExtension(path);
            if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);

            // glTF material -> URP/Lit. glTF metallicRoughness packs metal in B, roughness in G; URP wants metal R, smoothness A.
            var g = mf.GetComponent<MeshRenderer>().sharedMaterial;
            Texture baseTex = null, normalTex = null, mrTex = null;
            foreach (var name in g.GetTexturePropertyNames())
            {
                var t = g.GetTexture(name);
                string k = name.ToLowerInvariant(); // glTFast: baseColorTexture / metallicRoughnessTexture / normalTexture
                if (t == null) continue;
                if (k.Contains("normal")) normalTex = t;
                else if (k.Contains("metallic")) mrTex = t;
                else if (k.Contains("basecolor") || k == "_maintex") baseTex = t;
            }
            string texBase = $"{kit.Root}/Textures/{kit.Name}_{piece.Name}";
            var albedo = ExtractTexture(baseTex, texBase + "_BaseColor.png", true, null, maxSize: mrTex == null ? 1024 : 2048);
            var normal = ExtractTexture(normalTex, texBase + "_Normal.png", false, null, TextureImporterType.NormalMap);
            var mr = ExtractTexture(mrTex, texBase + "_MetallicSmoothness.png", false, c => new Color(c.b, c.b, c.b, 1 - c.g));

            string matPath = $"{kit.Root}/Materials/{kit.Name}_{piece.Name}.mat";
            mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", normal);
            if (normal != null) mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", mr);
            if (mr != null) mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", mr != null ? 1f : piece.HeroSmoothness);
            mat.SetFloat("_Metallic", piece.HeroMetallic); // unused with a metallic map
            if (piece.HeroGlow != null) MakeEmissive(mat, ExtractTexture(baseTex, texBase + "_Emission.png", true, piece.HeroGlow, maxSize: 512), piece.HeroGlowTint);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mesh;
        }

        /// <summary>Blits a (possibly non-readable, embedded) texture to a PNG asset; optional per-pixel remap.</summary>
        private static Texture2D ExtractTexture(Texture src, string path, bool srgb, Func<Color, Color> remap,
            TextureImporterType type = TextureImporterType.Default, int maxSize = 2048)
        {
            if (src == null) return null;
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32,
                srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, !srgb);
            tex.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            if (remap != null)
            {
                var px = tex.GetPixels();
                for (int i = 0; i < px.Length; i++) px[i] = remap(px[i]);
                tex.SetPixels(px);
            }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = type;
            imp.sRGBTexture = srgb;
            imp.maxTextureSize = maxSize;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>AI base maps double as emission maps (bright seams/strips glow, black stays black); builds the decal atlas + material.</summary>
        private static void PrepareMaterials(BiomeKit kit)
        {
            foreach (var slot in new[] { KitSlot.Floor, KitSlot.Trim })
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(kit.SlotMaterials[(int)slot]);
                if (mat == null) throw new FileNotFoundException("Biome material missing", kit.SlotMaterials[(int)slot]);
                if (!kit.MaskedEmission) MakeEmissive(mat, mat.GetTexture("_BaseMap"), kit.EmissionTint);
                else if (slot == KitSlot.Trim || kit.FloorMask != null)
                    MakeEmissive(mat, ExtractTexture(mat.GetTexture("_BaseMap"), $"{kit.Root}/Textures/{kit.Name}_{slot}EmissionMask.png", true,
                        slot == KitSlot.Trim ? kit.TrimMask ?? LampMask : kit.FloorMask), kit.EmissionTint);
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.black);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                }
                mat.SetFloat("_Smoothness", kit.Smoothness);
                mat.SetFloat("_Metallic", kit.Metallic);
                EditorUtility.SetDirty(mat);
            }

            string texPath = $"{kit.Root}/Textures/{kit.Name}_DecalAtlas.png";
            File.WriteAllBytes(texPath, kit.DecalAtlas(kit.Name.Length * 7919));
            AssetDatabase.ImportAsset(texPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(texPath);
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            string decalPath = kit.SlotMaterials[(int)KitSlot.Decal];
            var decal = AssetDatabase.LoadAssetAtPath<Material>(decalPath);
            if (decal == null)
            {
                decal = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(decal, decalPath);
            }
            decal.SetTexture("_BaseMap", atlas);
            decal.SetColor("_BaseColor", kit.DecalBase);
            decal.SetFloat("_AlphaClip", 1);
            decal.SetFloat("_Cutoff", 0.5f);
            decal.EnableKeyword("_ALPHATEST_ON");
            decal.SetOverrideTag("RenderType", "TransparentCutout");
            decal.renderQueue = (int)RenderQueue.AlphaTest;
            decal.SetFloat("_Smoothness", 0.3f);
            if (kit.DecalColor.maxColorComponent > 0) MakeEmissive(decal, atlas, kit.DecalColor);
            EditorUtility.SetDirty(decal);
        }

        private static void MakeEmissive(Material mat, Texture map, Color hdr)
        {
            mat.SetTexture("_EmissionMap", map);
            mat.SetColor("_EmissionColor", hdr);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }

        /// <summary>Emission mask: keeps only the bright, saturated amber pixels (sodium lamp slits), black elsewhere.</summary>
        public static Color LampMask(Color c)
        {
            float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            // Lamp cores are near-white (255,254,228), their rims saturated amber; rust highlights stay below r 0.9 / lum 0.5.
            return c.r > 0.9f && lum > 0.5f && c.r >= c.g && c.g >= c.b && c.r - c.b > 0.1f ? new Color(c.r, c.g, c.b, 1) : Color.black;
        }

        /// <summary>1024x1024 Rust atlas, 4x4 cells cycling scorch marks, rust drips and hazard stripes
        /// (colour lives in the atlas; alpha-clipped, not emissive).</summary>
        private static byte[] RustDecalAtlasPng(int seed)
        {
            const int S = 1024, C = 256;
            var px = new Color32[S * S];
            var rng = new System.Random(seed);
            for (int cell = 0; cell < 16; cell++)
            {
                int ox = (cell % 4) * C, oy = (cell / 4) * C, kind = cell % 3;
                float phase = (float)rng.NextDouble() * 6.3f, lobes = 3 + rng.Next(3);
                var drips = new int[8];
                for (int i = 0; i < drips.Length; i++) drips[i] = 60 + rng.Next(170);
                for (int y = 16; y < C - 16; y++)
                for (int x = 16; x < C - 16; x++)
                {
                    float dx = x - C / 2f, dy = y - C / 2f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color32? c = null;
                    if (kind == 0) // scorch: lobed dark blot with a brown rim
                    {
                        float edge = 80 + 22 * Mathf.Sin(Mathf.Atan2(dy, dx) * lobes + phase) + 6 * Mathf.Sin(x * 0.09f + y * 0.07f);
                        if (r < edge) c = r < edge - 14 ? new Color32(18, 15, 13, 255) : new Color32(70, 38, 20, 255);
                    }
                    else if (kind == 1) // rust drips: 8 streaks hanging from the top of the cell, tapering
                    {
                        int col = Mathf.Min((x - 16) / 28, 7), lx = (x - 16) % 28, fromTop = C - 16 - y;
                        float w = 9 * (1 - fromTop / (float)drips[col]);
                        if (fromTop < drips[col] && Mathf.Abs(lx - 14) < w) c = new Color32(125, 58, 22, 255);
                    }
                    else if (Mathf.Abs(dx) < 110 && Mathf.Abs(dy) < 40) // hazard stripes
                        c = ((x + y) / 22) % 2 == 0 ? new Color32(235, 165, 25, 255) : new Color32(22, 20, 18, 255);
                    if (c.HasValue) px[(oy + y) * S + ox + x] = c.Value;
                }
            }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            var png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            return png;
        }

        /// <summary>1024² atlas, 4x4 cells: glyph cells (seeded stroke grids) alternate with scan-line cells. Cyan on clear.</summary>
        private static byte[] DecalAtlasPng(int seed)
        {
            const int S = 1024, C = 256;
            var px = new Color32[S * S];
            var on = new Color32(200, 255, 255, 255);
            var rng = new System.Random(seed);
            var masks = new int[32];
            for (int i = 0; i < masks.Length; i++) masks[i] = rng.Next() & 0x1FFFFFF;
            for (int cell = 0; cell < 16; cell++)
            {
                int ox = (cell % 4) * C, oy = (cell / 4) * C;
                bool glyph = ((cell % 4) + (cell / 4)) % 2 == 0;
                for (int y = 24; y < C - 24; y++)
                for (int x = 24; x < C - 24; x++)
                {
                    bool hit;
                    if (glyph)
                    {
                        // 5x5 stroke grid: a cell lights up its row/column bars by a per-glyph random mask
                        int gx = (x - 24) * 5 / (C - 48), gy = (y - 24) * 5 / (C - 48);
                        int lx = (x - 24) * 5 % (C - 48), ly = (y - 24) * 5 % (C - 48);
                        bool hBar = ly < 60, vBar = lx < 60;
                        int bit = gy * 5 + gx;
                        hit = (hBar && ((masks[cell] >> bit) & 1) != 0) || (vBar && ((masks[cell + 16] >> bit) & 1) != 0);
                    }
                    else hit = (y % 12) < 3 && ((x / 32 + y / 12 + cell) % 5 != 0);
                    if (hit) px[(oy + y) * S + ox + x] = on;
                }
            }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.SetPixels32(px);
            var png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            return png;
        }

        // ---------------- low cover ----------------

        /// <summary>A stub pillar and a broken wall, 1.1 m high, wearing what the kit's own pillars wear. No glow in the kits whose
        /// neon is red (it would read as an attack warning) or that already have glowing crystals to stay away from: those dark rooms get
        /// one of their floor glyphs carved in instead, so the piece is seen.</summary>
        public static KitPiece[] CoverPieces(BiomeKit kit)
        {
            bool rock = kit == BoneCanyon || kit == Garden, planks = kit == IronDojo, gold = kit == Velorum;
            var body = rock || planks || gold || kit == Tide ? KitSlot.Floor : KitSlot.Trim;
            var frame = gold ? KitSlot.Trim : body == KitSlot.Floor ? KitSlot.Floor : kit == NinefoldMines || kit == ObsidianThrone ? KitSlot.Floor : KitSlot.Trim;
            var slab = kit == BoneCanyon ? KitSlot.Trim : body; // a piece of the strata wall, not another sand block
            float tile = gold ? 1000 : 2;
            bool glow = kit == Program || kit == Rust || gold || kit == Tide, glyph = !glow && !rock;
            var glyphUV = new Rect(0, 0, 0.25f, 0.25f); // atlas cell 0
            return new[]
            {
                new KitPiece { Name = "Cover_Pillar", Size = V(0.9f, 1.1f, 0.9f), MaxTris = 400, CoverRadius = 0.64f, Build = m =>
                {
                    m.Prism(Chamfered(0.45f, 0.13f), 0, 0.2f, frame, tile);
                    if (kit == BoneCanyon) // two vertebrae, like the tall ones on the rim
                    {
                        m.Prism(Chamfered(0.28f, 0.08f), 0.2f, 1, body, 2);
                        m.Prism(Chamfered(0.42f, 0.14f), 0.28f, 0.6f, body, 2);
                        m.Prism(Chamfered(0.4f, 0.14f), 0.7f, 1, body, 2);
                    }
                    else
                    {
                        m.Prism(Chamfered(0.36f, 0.1f), 0.2f, 0.86f, body, 2);
                        if (glow) m.Prism(Chamfered(0.375f, 0.1f), 0.74f, 0.77f, KitSlot.Neon, 2);
                        m.Prism(Chamfered(0.43f, 0.12f), 0.86f, 1, frame, tile);
                    }
                    m.Box(V(-0.3f, 1, -0.3f), V(0.12f, 1.1f, 0.26f), body, FloorTile); // where the shaft snapped off
                    m.Box(V(0.12f, 1, -0.24f), V(0.27f, 1.05f, 0.1f), body, FloorTile);
                    for (int i = 0; glyph && i < 4; i++)
                    {
                        m.Xf = Matrix4x4.Rotate(Quaternion.Euler(0, 90 * i, 0));
                        m.Pane(V(-0.18f, 0.36f, 0.365f), V(0.18f, 0.72f, 0.365f), KitSlot.Decal, glyphUV);
                    }
                    m.Xf = Matrix4x4.identity;
                    if (kit == Garden) { Vine(m, V(0.05f, 1.02f, 0.45f), 0.4f, 0.8f); Vine(m, V(-0.1f, 1.02f, -0.45f), 0.35f, 0.6f); }
                } },
                new KitPiece { Name = "Cover_Wall", Size = V(1.6f, 1.1f, 0.5f), MaxTris = 400, CoverRadius = 0.84f,
                    Colliders = new[] { B(-0.8f, 0, -0.25f, 0.3f, 1.1f, 0.25f), B(0.3f, 0, -0.25f, 0.8f, 0.75f, 0.25f) },
                    Build = m =>
                {
                    m.Box(V(-0.8f, 0, -0.25f), V(0.8f, 0.14f, 0.25f), frame, V(tile, tile, 0));
                    m.Box(V(-0.74f, 0.14f, -0.17f), V(0.3f, 0.98f, 0.17f), slab, FloorTile);
                    m.Box(V(0.3f, 0.14f, -0.17f), V(0.52f, 0.75f, 0.17f), slab, FloorTile, new Vector2(0.03f, 0.05f)); // the broken end steps down
                    m.Box(V(0.52f, 0.14f, -0.15f), V(0.7f, 0.5f, 0.17f), slab, FloorTile, new Vector2(0.06f, 0.02f));
                    m.Box(V(-0.8f, 0.14f, -0.22f), V(-0.62f, 0.98f, 0.22f), frame, V(tile, tile, 0));
                    m.Box(V(-0.8f, 0.98f, -0.23f), V(0.12f, 1.1f, 0.23f), frame, V(tile, tile, 0));
                    m.Box(V(0.12f, 0.98f, -0.23f), V(0.24f, 1.07f, 0.06f), frame, V(tile, tile, 0));
                    if (glow) foreach (float z in new[] { -0.18f, 0.17f }) m.Box(V(-0.6f, 0.84f, z), V(0.28f, 0.87f, z + 0.01f), KitSlot.Neon, RackTile);
                    m.Xf = Matrix4x4.TRS(V(0.6f, 0.5f, 0.03f), Quaternion.Euler(8, 24, 14), Vector3.one); // a fallen block
                    m.Box(V(-0.1f, 0, -0.09f), V(0.1f, 0.16f, 0.09f), slab, FloorTile);
                    m.Xf = Matrix4x4.identity;
                    if (glyph) foreach (float z in new[] { -0.175f, 0.175f }) m.Pane(V(-0.36f, 0.38f, z), V(0.04f, 0.78f, z), KitSlot.Decal, glyphUV);
                    if (kit == Garden) { Vine(m, V(-0.35f, 1.02f, 0.25f), 0.45f, 0.85f); Vine(m, V(0.02f, 1.02f, 0.25f), 0.35f, 0.5f); Vine(m, V(-0.2f, 1.02f, -0.25f), 0.45f, 0.75f); }
                } },
            };
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Bounds B(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            var b = new Bounds(); b.SetMinMax(V(x0, y0, z0), V(x1, y1, z1)); return b;
        }

        /// <summary>Square outline of half-size h with 45-degree chamfered corners (an octagon), in XZ.</summary>
        private static Vector2[] Chamfered(float h, float c) => new[]
        {
            new Vector2(h - c, -h), new Vector2(h, -h + c), new Vector2(h, h - c), new Vector2(h - c, h),
            new Vector2(-h + c, h), new Vector2(-h, h - c), new Vector2(-h, -h + c), new Vector2(-h + c, -h),
        };
    }

    /// <summary>Tiny mesh accumulator: flat-faced boxes/prisms/panes with world-ish planar UVs,
    /// one submesh per <see cref="KitSlot"/>. Winding is fixed up per triangle against the intended normal.</summary>
    public sealed class KitMesh
    {
        public Matrix4x4 Xf = Matrix4x4.identity;
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Vector3> _n = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<Color> _col = new List<Color>();
        private bool _swayed;
        /// <summary>When set, new vertices get colour R = SwayWeight(local point) (vine cards); the mesh then carries colours.</summary>
        public Func<Vector3, float> SwayWeight;
        private readonly SortedDictionary<KitSlot, List<int>> _tris = new SortedDictionary<KitSlot, List<int>>();

        private int Vert(Vector3 p, Vector3 n, Vector2 uv)
        {
            _v.Add(Xf.MultiplyPoint3x4(p)); _n.Add(Xf.MultiplyVector(n).normalized); _uv.Add(uv);
            _col.Add(new Color(SwayWeight?.Invoke(p) ?? 0, 0, 0, 1));
            _swayed |= SwayWeight != null;
            return _v.Count - 1;
        }

        /// <summary>Set: every slot drawn goes through it (a Rust piece in another sector's colours).</summary>
        public Func<KitSlot, KitSlot> Swap;
        public Bounds Bounds { get { var b = new Bounds(_v[0], Vector3.zero); foreach (var p in _v) b.Encapsulate(p); return b; } }

        private void Tri(int a, int b, int c, KitSlot s)
        {
            if (Swap != null) s = Swap(s);
            if (!_tris.TryGetValue(s, out var list)) _tris[s] = list = new List<int>();
            var want = _n[a] + _n[b] + _n[c];
            if (Vector3.Dot(Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]), want) < 0) (b, c) = (c, b);
            list.Add(a); list.Add(b); list.Add(c);
        }

        private void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n, KitSlot s, Func<Vector3, Vector2> uv)
        {
            int a = Vert(p0, n, uv(p0)), b = Vert(p1, n, uv(p1)), c = Vert(p2, n, uv(p2)), d = Vert(p3, n, uv(p3));
            Tri(a, b, c, s); Tri(a, c, d, s);
        }

        /// <summary>For props seen from close by: boxes get bevelled edges, the kit's 8-sided rounds become smooth ones.</summary>
        public bool Fine;

        private void FineBox(Vector3 c, Vector3 h, float b, KitSlot s, Vector2 tile, Vector2 off)
        {
            for (int axis = 0; axis < 3; axis++)
                foreach (float side in new[] { -1f, 1f })
                {
                    int u = (axis + 1) % 3, w = (axis + 2) % 3;
                    int across = axis == 0 ? 2 : 0, up = axis == 1 ? 2 : 1; // the same planar mapping as Box
                    Vector2 Uv(Vector3 p) => new Vector2(p[across] / tile.x + off.x, p[up] / tile.y + off.y);
                    Vector3 P(float a, float e, float f, int free = -1) { var p = c; p[axis] += side * a; p[u] += e; p[w] += f; return p; }
                    var n = Vector3.zero; n[axis] = side;
                    float hu = h[u] - b, hw = h[w] - b;
                    Quad(P(h[axis], -hu, -hw), P(h[axis], -hu, hw), P(h[axis], hu, hw), P(h[axis], hu, -hw), n, s, Uv);
                    foreach (float e in new[] { -1f, 1f }) // the four edges along w, shared with the next axis
                    {
                        var m = n; m[u] = e;
                        Quad(P(h[axis], e * hu, -hw), P(h[axis], e * hu, hw), P(h[axis] - b, e * h[u], hw), P(h[axis] - b, e * h[u], -hw), m.normalized, s, Uv);
                        if (axis != 0) continue;
                        foreach (float f in new[] { -1f, 1f })
                        {
                            var k = new Vector3(side, e, f).normalized;
                            Vector3 p0 = P(h.x, e * hu, f * hw), p1 = P(h.x - b, e * h.y, f * hw), p2 = P(h.x - b, e * hu, f * h.z);
                            Tri(Vert(p0, k, Uv(p0)), Vert(p1, k, Uv(p1)), Vert(p2, k, Uv(p2)), s);
                        }
                    }
                }
        }

        private static bool IsRound(Vector2[] o) => o.Length == 8 && o[1].x - o[0].x > 0.5f * o[1].x;

        /// <summary>Smooth lathe: (radius, height) rings from the bottom up, both ends closed.</summary>
        public void Lathe(KitSlot s, float tile, params (float r, float y)[] rings)
        {
            float widest = 0; foreach (var g in rings) widest = Mathf.Max(widest, g.r);
            int sides = widest < 0.04f ? 6 : widest < 0.09f ? 8 : widest < 0.3f ? 14 : 20;
            for (int k = 0; k + 1 < rings.Length; k++)
            {
                var (r0, y0) = rings[k]; var (r1, y1) = rings[k + 1];
                Vector2 Slope(int q) => new Vector2(rings[q + 1].y - rings[q].y, rings[q].r - rings[q + 1].r).normalized; // out, up
                Vector2 Bend(int q) => q < 0 || q + 2 > rings.Length || Vector2.Angle(Slope(q), Slope(k)) > 40 ? Slope(k) : (Slope(q) + Slope(k)).normalized; // gentle bends are round, sharp ones stay edges
                Vector2 low = Bend(k - 1), high = Bend(k + 1);
                int first = _v.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * 2 * Mathf.PI / sides, x = Mathf.Cos(a), z = Mathf.Sin(a), run = i * 2 * Mathf.PI / sides * widest / tile;
                    Vert(new Vector3(x * r0, y0, z * r0), new Vector3(x * low.x, low.y, z * low.x), new Vector2(run, y0 / tile)); Vert(new Vector3(x * r1, y1, z * r1), new Vector3(x * high.x, high.y, z * high.x), new Vector2(run, y1 / tile));
                }
                for (int i = 0; i < sides; i++) { int a = first + 2 * i; Tri(a, a + 1, a + 3, s); Tri(a, a + 3, a + 2, s); }
            }
            foreach (var (g, n) in new[] { (rings[0], Vector3.down), (rings[rings.Length - 1], Vector3.up) })
            {
                if (g.r < 0.004f) continue;
                int first = _v.Count;
                for (int i = 0; i < sides; i++) { float a = i * 2 * Mathf.PI / sides; Vert(new Vector3(g.r * Mathf.Cos(a), g.y, g.r * Mathf.Sin(a)), n, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (g.r / tile)); }
                for (int i = 1; i + 1 < sides; i++) Tri(first, first + i, first + i + 1, s);
            }
        }

        /// <summary>Axis-aligned box (12 tris). UV = local planar projection / tile metres + offset.</summary>
        public void Box(Vector3 min, Vector3 max, KitSlot s, Vector2 tile, Vector2 off = default)
        {
            Vector3 c = (min + max) / 2, h = (max - min) / 2;
            float thin = Mathf.Min(h.x, Mathf.Min(h.y, h.z));
            if (Fine && thin > 0.018f) { FineBox(c, h, Mathf.Min(0.016f, thin * 0.3f), s, tile, off); return; }
            foreach (var n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                Vector3 u = n.y != 0 ? Vector3.right : n.x != 0 ? Vector3.forward : Vector3.right;
                Vector3 w = n.y != 0 ? Vector3.forward : Vector3.up;
                Vector3 fc = c + Vector3.Scale(n, h), U = Vector3.Scale(u, h), W = Vector3.Scale(w, h);
                Quad(fc - U - W, fc - U + W, fc + U + W, fc + U - W, n, s,
                    p => new Vector2(Vector3.Dot(p, u) / tile.x + off.x, Vector3.Dot(p, w) / tile.y + off.y));
            }
        }

        /// <summary>Vertical prism from a convex XZ outline, flat-shaded, with capped ends.</summary>
        public void Prism(Vector2[] o, float y0, float y1, KitSlot s, float tile)
        {
            if (Fine && IsRound(o))
            {
                float r = o[1].x, b = Mathf.Min(0.014f, 0.2f * r);
                if (y1 - y0 > 0.08f && r > 0.06f) Lathe(s, tile, (r - b, y0), (r, y0 + b), (r, y1 - b), (r - b, y1)); else Lathe(s, tile, (r, y0), (r, y1));
                return;
            }
            float run = 0;
            for (int i = 0; i < o.Length; i++)
            {
                Vector2 a = o[i], b = o[(i + 1) % o.Length];
                var n = new Vector3(b.y - a.y, 0, a.x - b.x).normalized;
                if (Vector3.Dot(n, new Vector3(a.x + b.x, 0, a.y + b.y)) < 0) n = -n;
                float r0 = run, r1 = run += (b - a).magnitude;
                int p0 = Vert(new Vector3(a.x, y0, a.y), n, new Vector2(r0 / tile, y0 / tile));
                int p1 = Vert(new Vector3(a.x, y1, a.y), n, new Vector2(r0 / tile, y1 / tile));
                int p2 = Vert(new Vector3(b.x, y1, b.y), n, new Vector2(r1 / tile, y1 / tile));
                int p3 = Vert(new Vector3(b.x, y0, b.y), n, new Vector2(r1 / tile, y0 / tile));
                Tri(p0, p1, p2, s); Tri(p0, p2, p3, s);
            }
            foreach (var (y, n) in new[] { (y1, Vector3.up), (y0, Vector3.down) })
            {
                int first = _v.Count;
                foreach (var p in o) Vert(new Vector3(p.x, y, p.y), n, p / tile);
                for (int i = 1; i + 1 < o.Length; i++) Tri(first, first + i, first + i + 1, s);
            }
        }

        /// <summary>A <see cref="Prism"/> whose top outline is <paramref name="top"/> times the bottom one.</summary>
        public void Taper(Vector2[] o, float y0, float y1, float top, KitSlot s, float tile)
        {
            if (Fine && IsRound(o)) { Lathe(s, tile, (o[1].x, y0), (o[1].x * top, y1)); return; }
            float run = 0;
            for (int i = 0; i < o.Length; i++)
            {
                Vector2 a = o[i], b = o[(i + 1) % o.Length];
                Vector3 a0 = new Vector3(a.x, y0, a.y), b0 = new Vector3(b.x, y0, b.y), a1 = new Vector3(a.x * top, y1, a.y * top), b1 = new Vector3(b.x * top, y1, b.y * top);
                var n = Vector3.Cross(b0 - a0, a1 - a0).normalized;
                if (n.x * (a.x + b.x) + n.z * (a.y + b.y) < 0) n = -n;
                float r0 = run, r1 = run += (b - a).magnitude;
                int p0 = Vert(a0, n, new Vector2(r0 / tile, y0 / tile)), p1 = Vert(a1, n, new Vector2(r0 / tile, y1 / tile)), p2 = Vert(b1, n, new Vector2(r1 / tile, y1 / tile)), p3 = Vert(b0, n, new Vector2(r1 / tile, y0 / tile));
                Tri(p0, p1, p2, s); Tri(p0, p2, p3, s);
            }
            foreach (var (y, k, n) in new[] { (y1, top, Vector3.up), (y0, 1f, Vector3.down) })
            {
                int first = _v.Count;
                foreach (var p in o) Vert(new Vector3(p.x * k, y, p.y * k), n, p / tile);
                for (int i = 1; i + 1 < o.Length; i++) Tri(first, first + i, first + i + 1, s);
            }
        }

        /// <summary>Double-sided vertical pane in the XY plane (z = min.z) mapping the given atlas rect.</summary>
        public void Pane(Vector3 min, Vector3 max, KitSlot s, Rect uv)
        {
            foreach (var n in new[] { Vector3.forward, Vector3.back })
                Quad(min, new Vector3(min.x, max.y, min.z), max, new Vector3(max.x, min.y, min.z), n, s,
                    p => new Vector2(uv.x + uv.width * Mathf.InverseLerp(min.x, max.x, p.x), uv.y + uv.height * Mathf.InverseLerp(min.y, max.y, p.y)));
        }

        public void Fill(Mesh mesh, out KitSlot[] slots)
        {
            mesh.Clear();
            mesh.indexFormat = _v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(_v); mesh.SetNormals(_n); mesh.SetUVs(0, _uv);
            if (_swayed) mesh.SetColors(_col);
            slots = new KitSlot[_tris.Count];
            _tris.Keys.CopyTo(slots, 0);
            mesh.subMeshCount = slots.Length;
            for (int i = 0; i < slots.Length; i++) mesh.SetTriangles(_tris[slots[i]], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
        }
    }
}
