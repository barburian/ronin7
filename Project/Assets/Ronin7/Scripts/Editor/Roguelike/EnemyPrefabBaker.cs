using System.Text;
using Ronin7.Combat;
using Ronin7.Enemies;
using Ronin7.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace Ronin7.EditorTools
{
    /// <summary>
    /// Module 5a — bakes the 11 trash-mob art prefabs (<c>Art/Generated/Characters3D/Enemies/</c>)
    /// plus the 3 sector-boss Named prefabs (Appendix A of Roguelike-Design.md) into combat-ready,
    /// spawnable prefabs at <c>Assets/Ronin7/Prefabs/Roguelike/Enemies/</c>. The roguelike's
    /// <c>EnemySpawnTable</c> (see <see cref="RoguelikeDataBuilder"/>) points at these exact paths —
    /// another agent's runtime spawner depends on them, so do not rename or relocate.
    ///
    /// Component recipe mirrors <c>XRRigBuilder.BuildEnemy</c> and <see cref="EnemyArtWirer"/>:
    /// <see cref="Health"/> + <see cref="Enemy"/> on the root, the weapon rig bound at
    /// <c>Rig_ArmR/Sword/Blade/BladeTip</c> (built if the source art prefab doesn't already carry
    /// it), <c>bodyRenderer</c> pointed at <c>Visual_Skinned</c>'s renderer, a <see cref="NpcWalkAnimator"/>,
    /// and a capsule collider on the root (never a MeshCollider — CLAUDE.md forbids introducing one).
    /// <c>target</c> and <c>definition</c> are left null on purpose: <c>MeleeAttacker.Awake</c>'s
    /// <c>FindPlayer()</c> resolves <c>target</c> at spawn, and the roguelike spawner calls
    /// <c>Enemy.Configure(def)</c> before activation to set <c>definition</c>.
    ///
    /// <para><b>CRITICAL (A3.1) — every baked prefab's ROOT GAMEOBJECT IS SAVED INACTIVE.</b> Unity does
    /// not run <c>Awake</c> on a component added to (or already present on) an inactive GameObject, and
    /// it does not run <c>Awake</c> on an instantiated copy of one either — that inactive window is what
    /// lets the roguelike spawner call <c>Instantiate(prefab)</c> → <c>Enemy.Configure(scaledDef)</c> →
    /// position → <c>SetActive(true)</c>, so <c>Enemy.Awake</c> (which one-time-configures both
    /// <c>Health</c> and <c>PostureMeter</c> from <c>definition</c>) runs exactly once, after the scaled
    /// definition is in place. If this prefab is ever "fixed" by re-enabling the root, difficulty
    /// scaling and posture-break thresholds silently revert to the unscaled base stats at every depth —
    /// do not re-enable it.</para>
    ///
    /// Idempotent: re-running overwrites the baked prefab cleanly (matches every other builder in this
    /// project — <c>PrefabUtility.SaveAsPrefabAsset</c> replaces the asset at the same path in place).
    /// This class cannot be exercised without a live editor (AssetDatabase, PrefabUtility); it fails
    /// loudly per-prefab (log + skip) rather than throwing, so one missing source asset never aborts
    /// the whole bake.
    /// </summary>
    public static class EnemyPrefabBaker
    {
        private const string EnemySourceFolder = "Assets/Ronin7/Art/Generated/Characters3D/Enemies";
        private const string BossSourceFolder = "Assets/Ronin7/Art/Generated/Characters3D/Named";
        private const string OutputFolder = "Assets/Ronin7/Prefabs/Roguelike/Enemies";
        private const string MaterialFolder = OutputFolder + "/Materials";
        private const string BodyShaderName = "Ronin7/GrittyCyber";
        private const string EdgeMaterialPath = "Assets/Ronin7/Art/Materials/VfxNeon_Additive.mat"; // shared URP Particles/Unlit additive (already used by shipped VFX)
        private const string EdgeObjectName = "BladeEdge";
        private const string BlackMaskPath = "Assets/Ronin7/Art/Textures/Black4.png";

        /// <summary>Adult human height (metres) every spawnable enemy is normalised to. 1 unit = 1 m
        /// is a hard VR rule: an enemy that is 0.4 m short reads as a child at room scale.</summary>
        private const float TargetEnemyHeight = 1.8f;

        /// <summary>World bounds of the visible art. P4-00b: a SkinnedMeshRenderer's bounds carry the rig's ~0.2-unit
        /// padding per side, so sizing against them left humanoids 1.28 m tall with feet 0.26 m off the floor and the
        /// drones ~0.4 m (the padded box read 1.8 m / 0.8 m). Skinned art is measured from its mesh instead; telegraph
        /// lines, the blink glyph and the archetype mark are not body art.</summary>
        internal static Bounds ArtBounds(GameObject go)
        {
            Bounds b = default;
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is LineRenderer || r.name == "BlinkGlyph" || r.name == MarkName || r.name.StartsWith(WeakMarkName)) continue;
                Bounds rb = r.bounds;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    var m = smr.transform.localToWorldMatrix;
                    var mb = smr.sharedMesh.bounds;
                    rb = new Bounds(m.MultiplyPoint3x4(mb.center), Vector3.zero);
                    for (int i = 0; i < 8; i++)
                        rb.Encapsulate(m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents,
                            new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f))));
                }
                if (first) { b = rb; first = false; } else b.Encapsulate(rb);
            }
            return b;
        }

        /// <summary>Idempotent: uniformly scales the root so the art is <paramref name="height"/> tall, lifts
        /// Visual_Skinned and Rig_Root so the art's bottom sits <paramref name="bottom"/> above the root pivot (the
        /// ROOT stays at y=0: RunArenaController overwrites its localPosition at spawn), and refits the capsule.</summary>
        private static void FitArt(GameObject root, float height, float bottom, float radius)
        {
            Bounds m = ArtBounds(root);
            if (m.size.y > 0.01f) root.transform.localScale *= height / m.size.y;
            m = ArtBounds(root);
            float s = root.transform.localScale.y;
            Vector3 lift = root.transform.InverseTransformVector(Vector3.up * (root.transform.position.y + bottom - m.min.y));
            foreach (var n in new[] { "Visual_Skinned", "Rig_Root" })
            {
                var c = SettingsPanelBuilder.FindChildByName(root.transform, n);
                if (c != null) c.localPosition += lift;
            }
            var cap = root.GetComponent<CapsuleCollider>();
            if (cap == null) cap = root.AddComponent<CapsuleCollider>();
            cap.height = height / s;
            cap.radius = radius / s;
            cap.center = new Vector3(0f, (bottom + height * 0.5f) / s, 0f);
        }

        // The 11 trash-mob prefabs (Appendix A).
        private static readonly string[] TrashMobNames =
        {
            "Ash-World_Scavenger",
            "Coil_Syndicate_Ganger",
            "Dominion_Trooper",
            "Program_Operative_Grunt",
            "Hunter_Drone",
            "Dominion_Scan-Drone",
            "Humanoid_Automaton",
            "Iron_Dojo_Warden-Cadre",
            "Spectral_Grave-Guardian",
            "Redaction_Construct",
            "Dream_Ghost_Manifestation",
        };

        // The sector-boss Named prefabs (Appendix A; P13-03 adds Kerrax and the Ronin Edition). Samurai-4 and
        // Sever_Ninja-2 are not baked as bosses.
        private static readonly string[] BossNames =
        {
            "The-Warden",
            "Vane_Wraith-6",
            "Maelgorn",
            "Kerrax",
            "Ronin-7_Edition_Clone",
        };

        [MenuItem("Tools/Space Samurai/Roguelike/Bake Enemy Prefabs")]
        public static void BakeEnemyPrefabs()
        {
            EditorUtil.EnsureFolder(OutputFolder);
            var report = new StringBuilder();
            int baked = 0, failed = 0;

            foreach (var name in TrashMobNames)
            {
                if (BakeOne(EnemySourceFolder, name, report)) baked++; else failed++;
            }
            foreach (var name in BossNames)
            {
                if (BakeOne(BossSourceFolder, name, report)) baked++; else failed++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[EnemyPrefabBaker] Baked {baked} prefab(s) to {OutputFolder}, {failed} failed.\n{report}");
        }

        private static bool BakeOne(string sourceFolder, string name, StringBuilder report, float height = TargetEnemyHeight, string outName = null)
        {
            string sourcePath = sourceFolder + "/" + name + ".prefab";
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (source == null)
            {
                Debug.LogError($"[EnemyPrefabBaker] Source prefab not found: {sourcePath} — skipped.");
                report.Append(name).Append(": MISSING SOURCE (").Append(sourcePath).Append(")\n");
                return false;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            // Inactive from the moment it exists: no Awake fires on any component added below, and
            // none will fire on a future Instantiate() of the saved prefab either — see the class doc.
            instance.SetActive(false);

            var armR = SettingsPanelBuilder.FindChildByName(instance.transform, "Rig_ArmR");
            if (armR == null)
            {
                Debug.LogError($"[EnemyPrefabBaker] '{name}': no Rig_ArmR bone found in the source rig — " +
                               "cannot wire the weapon; skipped.");
                report.Append(name).Append(": NO Rig_ArmR\n");
                Object.DestroyImmediate(instance);
                return false;
            }

            // P8-02 (D-17): trash bodies carry no weapon; it is composed onto the sockets at spawn
            // (Enemy.Equip). Bosses keep their bespoke baked kit.
            bool boss = System.Array.IndexOf(BossNames, name) >= 0; // P8-06: Named bodies can be trash too
            var bladeTip = armR.Find("Sword/Blade/BladeTip");
            if (bladeTip == null && boss)
            {
                // Matches XRRigBuilder.BuildEnemy's greybox convention (Sword/Blade/BladeTip, tip offset
                // 0.5m along local +Z) so the parry-capsule geometry behaves identically to shipped enemies.
                var sword = new GameObject("Sword").transform;
                sword.SetParent(armR, false);
                var blade = new GameObject("Blade").transform;
                blade.SetParent(sword, false);
                var tip = new GameObject("BladeTip").transform;
                tip.SetParent(blade, false);
                tip.localPosition = new Vector3(0f, 0f, 0.5f);
                bladeTip = tip;
            }

            if (boss && name != ClawedBoss) { FitWeapon(name, bladeTip); EnemyWeaponBuilder.PaintKatana(bladeTip.parent); }

            var visual = SettingsPanelBuilder.FindChildByName(instance.transform, "Visual_Skinned");
            var bodyRenderer = visual != null ? visual.GetComponent<Renderer>() : null;
            if (bodyRenderer == null)
            {
                bodyRenderer = instance.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (bodyRenderer == null)
                    Debug.LogWarning($"[EnemyPrefabBaker] '{name}': no Visual_Skinned renderer found — " +
                                      "combat hit-flash tint will be a no-op for this enemy.");
            }

            // BUG-17: glTFast's material reads baseColorFactor, so RendererTint's _BaseColor/_EmissionColor
            // MPB (the windup telegraph) did nothing. Swap onto one shared GrittyCyber material per type.
            if (bodyRenderer != null) SwapToEnemyMaterial(instance, bodyRenderer, name, sourceFolder);

            instance.AddComponent<Health>();
            // Posture/stagger: Enemy.Awake configures it from definition.postureMaxFraction when present
            // (0 = keep PostureMeter's serialized postureMax). Without it, only a deflect ever staggers.
            instance.AddComponent<PostureMeter>();
            var enemy = instance.AddComponent<Enemy>();
            var so = new SerializedObject(enemy);
            SettingsPanelBuilder.SetRef(so, "weapon", armR);
            SettingsPanelBuilder.SetRef(so, "bladeTip", bladeTip);
            SettingsPanelBuilder.SetRef(so, "bodyRenderer", bodyRenderer);
            so.FindProperty("armsOutBody").boolValue = sourceFolder == ArmsOutFolder;
            // "target" and "definition" are deliberately left null — see the class doc.
            so.ApplyModifiedPropertiesWithoutUndo();
            EnsureBladeEdge(instance);

            NpcWalkAnimator.EnsureOn(instance);
            FitArmRest(instance);

            // Normalise to adult human height. The Tripo source meshes measure ~1.40 m, which reads as
            // child-sized next to a 1.6 m player in VR — confirmed in-headset. EnemyArtWirer.FitAndGround
            // only rescales outside [1.2, 2.4] m, so 1.40 m slips through it untouched; here we always
            // normalise, because at room scale a 0.4 m height error is glaring.
            FitArt(instance, height, 0f, 0.35f);
            float scale = instance.transform.localScale.y;
            if (!boss) FitSockets(instance);

            string outputPath = OutputFolder + "/" + (outName ?? name) + ".prefab";
            // P1-12: drop the variant link to the source art prefab, or its glTFast material (and the
            // 2048 px embedded textures) stays a build dependency of every enemy.
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            // P13-16: the source art keeps the 6-bone rig; bodies listed in the splitter get theirs split on every bake.
            if (Ronin7.Editor.Art.EnemyRigSplitter.Bodies.ContainsKey(outName ?? name)) Ronin7.Editor.Art.EnemyRigSplitter.Split(instance, outName ?? name);
            PrefabUtility.SaveAsPrefabAsset(instance, outputPath);
            Object.DestroyImmediate(instance);

            report.Append(name).Append(": OK (x").Append(scale.ToString("F2"))
                  .Append(" -> ").Append(height.ToString("F2")).Append("m) -> ")
                  .Append(outputPath).Append('\n');
            return true;
        }

        /// <summary>Creates/updates <c>&lt;name&gt;_Enemy.mat</c> on GrittyCyber from the body's glTF material
        /// and puts it on every body slot plus any other glTFast slot on the enemy. Emission is rim-only
        /// (black mask) and black at rest; MeleeAttacker drives the P1-11 _RimColor/_FlashAmount per renderer
        /// via MPB. The glTF textures are extracted by <see cref="ExtractTextures"/> (P1-12).</summary>
        private static void SwapToEnemyMaterial(GameObject instance, Renderer bodyRenderer, string name, string sourceFolder)
        {
            var shader = Shader.Find(BodyShaderName);
            if (shader == null)
            {
                Debug.LogError($"[EnemyPrefabBaker] '{name}': shader {BodyShaderName} not found — body material left as-is.");
                return;
            }

            EditorUtil.EnsureFolder(MaterialFolder);
            string path = MaterialFolder + "/" + name + "_Enemy.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = shader;

            // Source = the body's original glTF material (a re-bake starts from the source art prefab).
            var src = bodyRenderer.sharedMaterial;
            if (src != null && src.shader != shader)
            {
                if (src.HasProperty("baseColorTexture")) mat.SetTexture("_BaseMap", src.GetTexture("baseColorTexture"));
                if (src.HasProperty("normalTexture")) mat.SetTexture("_BumpMap", src.GetTexture("normalTexture"));
                if (src.HasProperty("roughnessFactor")) mat.SetFloat("_Smoothness", 1f - src.GetFloat("roughnessFactor"));
            }
            // glTF metallicFactor only scales the ORM map's B channel, and every Tripo export ships
            // factor 1. GrittyCyber can't read ORM (it wants R=metal, A=smooth), so copying the bare
            // factor made every enemy full metal: no diffuse, and with no reflection probe on Quest, black.
            mat.SetFloat("_Metallic", 0f);
            mat.SetTexture("_MetallicGlossMap", null); // shader default white: scalars above drive it
            mat.SetColor("_EmissionColor", Color.black);
            mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(BlackMaskPath));
            mat.SetFloat("_EdgeFresnel", 2.5f);
            mat.SetFloat("_RimPower", 2.5f);
            if (src != null && src.shader != shader) ExtractTextures(sourceFolder, name, mat, src);
            EditorUtility.SetDirty(mat);

            var bodySlots = bodyRenderer.sharedMaterials;
            for (int i = 0; i < bodySlots.Length; i++) bodySlots[i] = mat;
            bodyRenderer.sharedMaterials = bodySlots;

            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (r == bodyRenderer) continue;
                var slots = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == null || !slots[i].shader.name.Contains("glTF")) continue;
                    slots[i] = mat;
                    changed = true;
                }
                if (changed) r.sharedMaterials = slots;
            }
        }


        // ---- P8-06: new archetype bodies (additive; never re-bakes the existing roster) ----

        /// <summary>P8-06: the Juggernaut stands 1.25x the 1.8 m roster (2.25 m) so it reads as huge at a glance.</summary>
        internal const float JuggernautScale = 1.25f;
        internal const string DuelistBody = "Samurai-4", JuggernautBody = "Gravelkin_variant_02";
        internal const string LeaperBody = "Obsidian-Synod_variant_03", BannerBody = "Voll_variant_01"; // P8-06 part 2
        private const string RlEnemyFolder = "Assets/Ronin7/Data/Roguelike/Enemies";
        private const string SpawnTablePath = "Assets/Ronin7/Data/Roguelike/EnemySpawnTable.asset";

        /// <summary>P8-06 (additive, idempotent): bakes ONLY the Duelist (lean Samurai-4) and Juggernaut (armoured
        /// Gravelkin brute, 1.25x) bodies, plus (part 2) the Leaper (Obsidian-Synod demon) and Banner Commander (Voll, EW_Banner), through the per-prefab <see cref="BakeOne"/> path (Health, PostureMeter,
        /// sockets, own material), writes their RL_ definitions and adds/updates their spawn-table entries. Touches no
        /// other prefab or entry.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Bake Archetype Bodies (additive)")]
        public static void BakeArchetypeBodies()
        {
            var report = new StringBuilder();
            BakeOne(BossSourceFolder, DuelistBody, report);
            BakeOne("Assets/Ronin7/Art/Generated/Characters3D/Diversity/Gravelkin", JuggernautBody, report, TargetEnemyHeight * JuggernautScale);
            PatchOne(DuelistBody, typeof(DuelistEnemy), false);

            var duelist = RlDef("Duelist", d =>
            {
                d.maxHealth = 70f; d.moveSpeed = 2.55f; d.acceleration = 6f; d.deceleration = 8f; d.turnRateDegrees = 360f;
                d.attackRange = 1.7f; d.telegraphTime = 0.65f; d.activeTime = 0.6f; d.recoverTime = 0.7f;
                d.staggerTime = 1.2f; d.attackCooldown = 0.9f; d.damage = 10f;
                d.weakness = WeaknessKind.Recovery; d.resistMultiplier = 0.3f; d.exploitMultiplier = 2f;
                d.postureMaxFraction = 0.6f; d.materialClass = MaterialClass.Organic;
            });
            var juggernaut = RlDef("Juggernaut", d =>
            {
                d.maxHealth = 150f; d.moveSpeed = 0.8f; // under the elite Automaton (160); 180 tipped combat-room threat over elite
                d.acceleration = 2f; d.deceleration = 4f; d.turnRateDegrees = 90f; // slow turn: get behind it
                d.attackRange = 2f; d.telegraphTime = 1.2f; d.activeTime = 0.8f; d.recoverTime = 0.9f;
                d.staggerTime = 1.2f; d.attackCooldown = 1.3f; d.damage = 20f;
                d.weakness = WeaknessKind.Backstab; d.resistMultiplier = 0.3f; d.exploitMultiplier = 2f;
                d.postureMaxFraction = 0.5f; d.materialClass = MaterialClass.Armored;
                d.hyperArmourWindup = true; d.groundSlamRadius = 2.6f;
                d.poseTwistDegrees = 35f; d.poseLeanDegrees = 18f; // big body, big draw-back
            });

            // P8-06 part 2: Leaper (spiky clawed demon, natural claws) and Banner Commander (big-coat Voll + banner).
            BakeOne("Assets/Ronin7/Art/Generated/Characters3D/Diversity/Obsidian-Synod", LeaperBody, report);
            BakeOne("Assets/Ronin7/Art/Generated/Characters3D/Diversity/Voll", BannerBody, report);
            PatchOne(LeaperBody, typeof(LeaperEnemy), false);
            PatchOne(BannerBody, typeof(BannerCommander), false);
            EnemyWeaponBuilder.BuildWeapons("Banner"); // only the banner: the other weapon prefabs stay untouched
            var leaper = RlDef("Leaper", d =>
            {
                d.maxHealth = 55f; d.moveSpeed = 2.8f; d.acceleration = 6f; d.deceleration = 8f; d.turnRateDegrees = 360f;
                d.attackRange = 1.6f; d.telegraphTime = 0.55f; d.activeTime = 0.6f; d.recoverTime = 0.9f; // the leap is the warning; recovery is the punish
                d.staggerTime = 1.2f; d.attackCooldown = 1f; d.damage = 12f;
                d.weakness = WeaknessKind.Recovery; d.resistMultiplier = 0.3f; d.exploitMultiplier = 2f;
                d.postureMaxFraction = 0.6f; d.materialClass = MaterialClass.Organic; d.naturalWeapon = true;
                d.poseTwistDegrees = 4f; d.poseLeanDegrees = 15f; // the crouch hunches forward, almost no twist
            });
            var banner = RlDef("BannerCommander", d =>
            {
                d.maxHealth = 45f; d.moveSpeed = 1.6f; d.acceleration = 3f; d.deceleration = 6f; d.turnRateDegrees = 180f;
                d.attackRange = 1.8f; d.telegraphTime = 1f; d.activeTime = 0.7f; d.recoverTime = 1f; // weak in melee: slow jab, long recovery
                d.staggerTime = 1.4f; d.attackCooldown = 1.6f; d.damage = 6f;
                d.weakness = WeaknessKind.Recovery; d.resistMultiplier = 0.6f; d.exploitMultiplier = 2f;
                d.postureMaxFraction = 0.5f; d.materialClass = MaterialClass.Organic;
            });

            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
            UpsertEntry(table, DuelistBody, duelist, 8, 3, 2, null);
            UpsertEntry(table, JuggernautBody, juggernaut, 0, 4, 1, null); // weight 0: retired (2026-12-22 playtest)
            UpsertEntry(table, LeaperBody, leaper, 6, 3, 2, null);
            UpsertEntry(table, BannerBody, banner, 4, 4, 1, null);
            ApplyArchetypeKits(table);
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyPrefabBaker] Archetype bodies baked\n" + report);
        }

        // ---- P13-09: the 13B regulars (A18.6), from the arms-out rigged bodies ----
        internal const string MonkBody = "Stance_Monk", CallerBody = "Bone_Caller", SapperBody = "Sapper";
        private const string ArmsOutFolder = "Assets/Ronin7/Art/Generated/AI/ArmsOut";

        /// <summary>P13-09 (additive, idempotent): bakes ONLY the Stance Monk, Bone Caller and Sapper bodies (ArmsOut/*_Rigged) into new
        /// prefabs through <see cref="BakeOne"/>, swaps in their archetype, writes their RL_ definitions, builds only EW_Bomb and
        /// adds/updates their spawn-table entries. Touches no other prefab or entry. Sector rosters: <see cref="SectorDefinitionBuilder"/>.</summary>
        internal static void BakeSector13BRegulars()
        {
            var report = new StringBuilder();
            foreach (var body in new[] { MonkBody, CallerBody, SapperBody }) BakeOne(ArmsOutFolder, body + "_Rigged", report, outName: body);
            PatchOne(MonkBody, typeof(StanceMonk), false);
            PatchOne(CallerBody, typeof(BoneCaller), false);
            EnemyWeaponBuilder.BuildWeapons("Bomb");
            var monk = RlDef("StanceMonk", d =>
            {
                d.maxHealth = 65f; d.moveSpeed = 2.15f; d.acceleration = 5f; d.deceleration = 8f; d.turnRateDegrees = 300f;
                d.attackRange = 1.7f; d.telegraphTime = 0.8f; d.activeTime = 0.6f; d.recoverTime = 0.8f;
                d.staggerTime = 1.2f; d.attackCooldown = 1f; d.damage = 11f;
                d.weakness = WeaknessKind.Recovery; d.resistMultiplier = 0.3f; d.exploitMultiplier = 2f;
                d.postureMaxFraction = 0.6f; d.materialClass = MaterialClass.Organic;
            });
            var caller = RlDef("BoneCaller", d =>
            {
                d.maxHealth = 50f; d.moveSpeed = 1.6f; d.acceleration = 3f; d.deceleration = 6f; d.turnRateDegrees = 200f;
                d.attackRange = 1.7f; d.telegraphTime = 1f; d.activeTime = 0.7f; d.recoverTime = 1f;
                d.staggerTime = 1.4f; d.attackCooldown = 1.5f; d.damage = 8f; // a weak caster: the raise is the threat
                d.weakness = WeaknessKind.Recovery; d.resistMultiplier = 0.5f; d.exploitMultiplier = 2f;
                d.postureMaxFraction = 0.5f; d.materialClass = MaterialClass.Organic;
            });
            var sapper = RlDef("Sapper", d =>
            {
                d.maxHealth = 50f; d.moveSpeed = 1.9f; d.acceleration = 4f; d.deceleration = 6f; d.turnRateDegrees = 240f;
                d.attackRange = 1.7f; d.telegraphTime = 1f; d.activeTime = 0.5f; d.recoverTime = 1f;
                d.staggerTime = 1.2f; d.attackCooldown = 1.8f; d.damage = 12f;
                d.weakness = WeaknessKind.Reflect; d.resistMultiplier = 0.5f; d.exploitMultiplier = 2f; // a batted-back bomb hits it hard
                d.postureMaxFraction = 0.5f; d.materialClass = MaterialClass.Organic;
            });
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
            UpsertEntry(table, MonkBody, monk, 6, 2, 2, e => { e.meleeOnly = true; e.fixedKit = false; e.mainHand = EnemyWeaponBuilder.Load("Sword"); e.offHand = null; });
            UpsertEntry(table, CallerBody, caller, 4, 2, 1, e => { e.fixedKit = true; e.mainHand = EnemyWeaponBuilder.Load("Staff"); e.offHand = null; });
            UpsertEntry(table, SapperBody, sapper, 5, 2, 2, e => { e.fixedKit = true; e.mainHand = EnemyWeaponBuilder.Load("Bomb"); e.offHand = null; });
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyPrefabBaker] 13B regulars baked\n" + report);
        }

        // ---- P13-13: the 13C regulars (A18.6), one additive bake each ----
        internal const string CollectorBody = "Collector";

        /// <summary>P13-13 (additive, idempotent): the Collector only: body, archetype, RL_ definition, spawn-table entry.</summary>
        public static void BakeCollector() => BakeSector13CRegular(CollectorBody, typeof(CollectorEnemy), RlDef("Collector", d =>
        {
            d.maxHealth = 55f; d.moveSpeed = 2.7f; d.acceleration = 6f; d.deceleration = 8f; d.turnRateDegrees = 300f;
            d.attackRange = 1.7f; d.telegraphTime = 0.8f; d.activeTime = 0.6f; d.recoverTime = 0.8f;
            d.staggerTime = 1.2f; d.attackCooldown = 1f; d.damage = 8f; // light hit: the theft is the threat
            d.weakness = WeaknessKind.Recovery; d.resistMultiplier = 0.5f; d.exploitMultiplier = 2f;
            d.postureMaxFraction = 0.5f; d.materialClass = MaterialClass.Organic;
        }), "Baton", 6, 2, 2);

        internal const string DiverBody = "Diver";

        // Diver, Glass Knight, Vane, Maelgorn, Broker: spread fingers, so the fitted socket sits at their tips: pull the hilt into the palm (arm-local; BakeOne refits first).
        private static readonly Vector3 SpreadHandGrip = new Vector3(-0.024f, 0.022f, 0f);

        /// <summary>P13-13 (additive, idempotent): the Diver only.</summary>
        public static void BakeDiver() => BakeSector13CRegular(DiverBody, typeof(DiverEnemy), RlDef("Diver", d =>
        {
            d.maxHealth = 60f; d.moveSpeed = 2.45f; d.acceleration = 6f; d.deceleration = 8f; d.turnRateDegrees = 300f;
            d.attackRange = 1.8f; d.telegraphTime = 0.9f; d.activeTime = 0.6f; d.recoverTime = 1f;
            d.staggerTime = 1.2f; d.attackCooldown = 1.2f; d.damage = 14f;
            d.weakness = WeaknessKind.Blink; d.exploitMultiplier = 2f; // open for 1 s as it surfaces
            d.postureMaxFraction = 0.5f; d.materialClass = MaterialClass.Organic;
        }), "Sword", 6, 2, 2);

        internal const string GlassKnightBody = "Glass_Knight";

        /// <summary>P13-13 (additive, idempotent): the Glass Knight only.</summary>
        public static void BakeGlassKnight() => BakeSector13CRegular(GlassKnightBody, typeof(GlassKnightEnemy), RlDef("GlassKnight", d =>
        {
            d.maxHealth = 75f; d.moveSpeed = 2.15f; d.acceleration = 5f; d.deceleration = 8f; d.turnRateDegrees = 240f;
            d.attackRange = 1.8f; d.telegraphTime = 0.9f; d.activeTime = 0.6f; d.recoverTime = 1f;
            d.staggerTime = 1.6f; d.attackCooldown = 1.2f; d.damage = 14f;
            d.weakness = WeaknessKind.Recovery; // the armour rule replaces it; this only picks the teach line
            d.postureMaxFraction = 0.5f; d.materialClass = MaterialClass.Armored;
        }), "Sword", 6, 2, 2);

        // ---- 2026-12-22 playtest: the three replacements for the Coil Ganger, Juggernaut and Humanoid Automaton ----
        internal const string JackalBody = "Rust_Jackal", HaulerBody = "Slag_Hauler", MarshalBody = "Chain_Marshal";

        /// <summary>Additive, idempotent: the common rusher. His ears count in the mesh height, so he is baked 6% taller.</summary>
        public static void BakeRustJackal()
        {
            EnemyWeaponBuilder.BuildWeapons("TwinBlade");
            BakeSector13CRegular(JackalBody, typeof(JackalEnemy), RlDef("RustJackal", d =>
            {
                d.maxHealth = 45f; d.moveSpeed = 2.8f; d.acceleration = 6f; d.deceleration = 8f; d.turnRateDegrees = 300f;
                d.attackRange = 1.7f; d.telegraphTime = 0.9f; d.activeTime = 0.6f; d.recoverTime = 0.9f;
                d.staggerTime = 1.2f; d.attackCooldown = 0.9f; d.damage = 10f;
                d.weakness = WeaknessKind.Recovery; d.resistMultiplier = 0.5f; d.exploitMultiplier = 2f;
                d.postureMaxFraction = 0.5f; d.materialClass = MaterialClass.Organic;
            }), "TwinBlade", 12, 0, 0, source: "Rust_Jackal_B_Rigged", off: "TwinBlade", height: TargetEnemyHeight * 1.06f);
        }

        /// <summary>Additive, idempotent: the heavy.</summary>
        public static void BakeSlagHauler()
        {
            EnemyWeaponBuilder.BuildWeapons("Hammer");
            BakeSector13CRegular(HaulerBody, typeof(Enemy), RlDef("SlagHauler", d =>
            {
                d.maxHealth = 110f; d.moveSpeed = 1.75f; d.acceleration = 3f; d.deceleration = 5f; d.turnRateDegrees = 180f;
                d.attackRange = 1.8f; d.telegraphTime = 1f; d.activeTime = 0.7f; d.recoverTime = 1.1f;
                d.staggerTime = 1.6f; d.attackCooldown = 1.3f; d.damage = 16f;
                d.weakness = WeaknessKind.Recovery; d.resistMultiplier = 0.5f; d.exploitMultiplier = 2f;
                d.postureMaxFraction = 0.6f; d.materialClass = MaterialClass.Organic;
            }), "Hammer", 6, 2, 2);
        }

        /// <summary>Additive, idempotent: the elite.</summary>
        public static void BakeChainMarshal()
        {
            EnemyWeaponBuilder.BuildWeapons("Glaive");
            BakeSector13CRegular(MarshalBody, typeof(Enemy), RlDef("ChainMarshal", d =>
            {
                d.maxHealth = 120f; d.moveSpeed = 2.15f; d.acceleration = 5f; d.deceleration = 8f; d.turnRateDegrees = 240f;
                d.attackRange = 2f; d.telegraphTime = 0.9f; d.activeTime = 0.6f; d.recoverTime = 1f;
                d.staggerTime = 1.6f; d.attackCooldown = 1.1f; d.damage = 14f;
                d.weakness = WeaknessKind.Alternating; d.resistMultiplier = 0.4f; d.exploitMultiplier = 1.5f;
                d.postureMaxFraction = 0.6f; d.materialClass = MaterialClass.Armored;
            }), "Glaive", 8, 2, 0, elite: true);
        }

        /// <summary>B6-10: the insect machine. Its two blades are its forearms: nothing held, no fists.</summary>
        internal const string JellyBody = "Void_Jelly";
        private const float JellyWidth = 1.2f, JellyBottom = 0.6f; // tendril tips 0.6 m up, bell centre near 1.45 m
        private static readonly Color JellyGlow = new Color(0.8f, 0.75f, 1.6f);

        /// <summary>B6-10: weight 0 and in no sector until its zap is in.</summary>
        public static void BakeVoidJelly()
        {
            EnemyWeaponBuilder.BuildWeapons("JellyCore");
            Ronin7.Editor.Art.JellyRigger.Build();
            BakeSector13CRegular(JellyBody, typeof(JellyEnemy), RlDef("VoidJelly", d =>
            {
                d.maxHealth = 55f; d.moveSpeed = 1.6f; d.acceleration = 3f; d.deceleration = 3f; d.turnRateDegrees = 240f;
                d.attackRange = 1.7f; d.telegraphTime = 0.9f; d.activeTime = 0.5f; d.recoverTime = 0.8f;
                d.staggerTime = 1.4f; d.attackCooldown = 1f; d.damage = 15f;
                d.weakness = WeaknessKind.Recovery; d.resistMultiplier = 0.5f; d.exploitMultiplier = 1.5f;
                d.postureMaxFraction = 0.6f; d.naturalWeapon = true;
                d.poseWholeBody = true; d.poseArmScale = 0f; d.poseTwistDegrees = 0f; d.poseLeanDegrees = 14f;
            }), "JellyCore", 0, 0, 2);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Void_Jelly_Rigged_Enemy.mat"); // BakeOne wrote a black mask
            mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ArmsOutFolder + "/Void_Jelly_Tex/Glow.png"));
            mat.SetColor("_EmissionColor", JellyGlow);
            mat.SetFloat("_EdgeFresnel", 16f);
            mat.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
        }

        internal const string MantisBody = "Scrap_Mantis";

        /// <summary>His rest pose, right side (left mirrored), as turns of upper arm, forearm and blade: elbow in front, forearm folded up, blade forward and down.
        /// The arm's is what the player sees, NpcWalkAnimator's arms-down roll included.</summary>
        internal static readonly (Vector3 arm, Vector3 forearm, Vector3 blade) MantisRest = (new Vector3(329f, 334.7f, 356.1f), new Vector3(297f, 239.3f, 94.1f), new Vector3(74.2f, 133.3f, 100.9f));

        private static TwinArms.ArmPose Arms(float a, float b, float c, float d, float e, float f, float g, float h, float i) =>
            new TwinArms.ArmPose { arm = new Vector3(a, b, c), forearm = new Vector3(d, e, f), blade = new Vector3(g, h, i) };
        /// <summary>The cut, same turns: both blades high and out, arm straight at the player, low across the body; and thrown open by a parry.</summary>
        internal static readonly TwinArms.ArmPose MantisRaised = Arms(330, 359, 85, 356, 152, 236, 66, 348, 351), MantisContact = Arms(309, 284, 32, 353, 30, 343, 15, 345, 14),
            MantisThrough = Arms(305, 309, 341, 23, 360, 347, 358, 8, 359), MantisRecoil = Arms(335, 3, 62, 349, 129, 244, 46, 292, 1);

        private static void FoldMantisArms(GameObject root)
        {
            float down = new SerializedObject(root.GetComponent<NpcWalkAnimator>()).FindProperty("armsDownDegrees").floatValue;
            foreach (var (arm, side) in new[] { (NpcWalkAnimator.ArmLBoneName, -1f), (NpcWalkAnimator.ArmRBoneName, 1f) })
            {
                Quaternion Turn(Vector3 e) => Quaternion.Euler(e.x, e.y * side, e.z * side);
                SettingsPanelBuilder.FindChildByName(root.transform, arm).localRotation = Quaternion.AngleAxis(side * down, Vector3.forward) * Turn(MantisRest.arm);
                SettingsPanelBuilder.FindChildByName(root.transform, ForearmOf(arm)).localRotation = Turn(MantisRest.forearm);
                SettingsPanelBuilder.FindChildByName(root.transform, BladeOf(arm)).localRotation = Turn(MantisRest.blade);
            }
            Transform[] Arm(string arm) => System.Array.ConvertAll(new[] { arm, ForearmOf(arm), BladeOf(arm) }, n => SettingsPanelBuilder.FindChildByName(root.transform, n));
            var twin = root.AddComponent<TwinArms>();
            (twin.right, twin.left) = (Arm(NpcWalkAnimator.ArmRBoneName), Arm(NpcWalkAnimator.ArmLBoneName));
            (twin.raised, twin.contact, twin.through, twin.recoil) = (MantisRaised, MantisContact, MantisThrough, MantisRecoil);
        }

        /// <summary>Additive, idempotent. Weight 0 and in no sector until the round that adds it together with the Void Jelly.</summary>
        public static void BakeScrapMantis()
        {
            EnemyWeaponBuilder.BuildWeapons("MantisBlades");
            BakeSector13CRegular(MantisBody, typeof(Enemy), RlDef("ScrapMantis", d =>
            {
                d.maxHealth = 65f; d.moveSpeed = 2.4f; d.acceleration = 6f; d.deceleration = 8f; d.turnRateDegrees = 270f;
                d.attackRange = 1.5f; d.telegraphTime = 0.9f; d.activeTime = 0.6f; d.recoverTime = 1f;
                d.staggerTime = 1.4f; d.attackCooldown = 1.1f; d.damage = 10f;
                d.weakness = WeaknessKind.Alternating; d.resistMultiplier = 0.5f; d.exploitMultiplier = 1.5f;
                d.postureMaxFraction = 0.5f; d.materialClass = MaterialClass.Armored; d.naturalWeapon = true;
            }), "MantisBlades", 0, 0, 2, off: "MantisBlades", height: 1.9f);
            LightMantis(AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/Scrap_Mantis_Rigged_Enemy.mat"));
            AssetDatabase.SaveAssets();
        }

        /// <summary>Steps as long as the straight legs really sweep, so planted feet stay put (the 0.65 m default slides them).</summary>
        private static void FitStride(GameObject root)
        {
            var so = new SerializedObject(root.GetComponent<NpcWalkAnimator>());
            float leg = SettingsPanelBuilder.FindChildByName(root.transform, NpcWalkAnimator.LegLBoneName).position.y - root.transform.position.y;
            so.FindProperty("strideLength").floatValue = 2f * leg * Mathf.Sin(so.FindProperty("legSwingDegrees").floatValue * Mathf.Deg2Rad);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Glass Knight after the shatter: its own material with the red glass burnt to dark grey (glow lines kept).</summary>
        private static Material EnsureExposedMaterial(Material glass)
        {
            string path = MaterialFolder + "/" + GlassKnightBody + "_Exposed.mat";
            string src = AssetDatabase.GetAssetPath(glass.GetTexture("_BaseMap")), png = System.IO.Path.GetDirectoryName(src).Replace('\\', '/') + "/Exposed.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(png) == null) AssetDatabase.CopyAsset(src, png); // keeps the Quest import settings
            var tex = new Texture2D(2, 2);
            tex.LoadImage(System.IO.File.ReadAllBytes(src));
            var px = tex.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                if (c.r > 0.85f && c.g > 0.35f) continue; // glow lines, eyes
                float v = 0.08f + 0.3f * c.grayscale;
                px[i] = new Color(v * 1.05f, v, v, c.a);
            }
            tex.SetPixels(px);
            System.IO.File.WriteAllBytes(png, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) AssetDatabase.CreateAsset(mat = new Material(glass), path);
            else mat.CopyPropertiesFromMaterial(glass);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Diver's floor ring: 1 m radius at scale 1, flat on the floor, shared additive material, hidden until it dives.</summary>
        private static LineRenderer EnsureRipple(GameObject root)
        {
            var lr = EnsureLine(root, "Ripple", 0.07f);
            float s = Mathf.Max(root.transform.localScale.x, 1e-4f);
            lr.transform.localPosition = Vector3.up * (0.03f / s);
            lr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            lr.useWorldSpace = false;
            lr.loop = true;
            const int n = 32;
            var pts = new Vector3[n];
            for (int i = 0; i < n; i++) pts[i] = new Vector3(Mathf.Cos(i * 2f * Mathf.PI / n), Mathf.Sin(i * 2f * Mathf.PI / n), 0f) / s;
            lr.positionCount = n;
            lr.SetPositions(pts);
            return lr;
        }

        private static void BakeSector13CRegular(string body, System.Type type, EnemyDefinition def, string weapon, int weight, int minDepth, int maxPerRoom,
                                                 string source = null, string off = null, float height = TargetEnemyHeight, bool elite = false)
        {
            var report = new StringBuilder();
            BakeOne(ArmsOutFolder, source ?? body + "_Rigged", report, height, body);
            PatchOne(body, type, false);
            var table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
            UpsertEntry(table, body, def, weight, minDepth, maxPerRoom, e => { e.fixedKit = true; e.mainHand = EnemyWeaponBuilder.Load(weapon); e.offHand = EnemyWeaponBuilder.Load(off); e.eliteOnly = elite; });
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyPrefabBaker] 13C regular baked\n" + report);
        }

        /// <summary>P13-13: the new Maelgorn body; "Maelgorn" is the old prefab.</summary>
        internal const string MaelgornBody = "Maelgorn_Boss";

        /// <summary>Maelgorn is black glass in a black room: his painted lava veins glow, with a thin edge light. Orange only: grey glass stays dark.</summary>
        private static void LightVeins(Material mat) => BakeGlow(mat, c => (c.r - c.b - 0.25f) * 2f, new Color(1.8f, 0.45f, 0.08f), 4f);

        /// <summary>The Scrap Mantis vanished into the Rust wall: amber eyes, and the bright worn metal lifted a little.</summary>
        private static void LightMantis(Material mat) => BakeGlow(mat, c => Mathf.Max((c.r - c.b - 0.35f) * 4f, c.grayscale * MantisLift), MantisGlow, 16f);
        private const float MantisLift = 1.15f;
        private static readonly Color MantisGlow = new Color(0.65f, 0.41f, 0.24f);

        /// <summary>Writes a glow mask from the painted texture (after BakeOne, which writes a black mask).</summary>
        private static void BakeGlow(Material mat, System.Func<Color, float> mask, Color glow, float edge)
        {
            string src = AssetDatabase.GetAssetPath(mat.GetTexture("_BaseMap")), png = System.IO.Path.GetDirectoryName(src).Replace('\\', '/') + "/Glow.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(png) == null) AssetDatabase.CopyAsset(src, png); // keeps the Quest import settings
            var tex = new Texture2D(2, 2);
            tex.LoadImage(System.IO.File.ReadAllBytes(src));
            var px = tex.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                float v = Mathf.Clamp01(mask(px[i]));
                px[i] = new Color(v, v, v, 1f);
            }
            tex.SetPixels(px);
            System.IO.File.WriteAllBytes(png, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
            mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
            mat.SetColor("_EmissionColor", glow);
            mat.SetFloat("_EdgeFresnel", edge);
            EditorUtility.SetDirty(mat);
        }

        // P13-09: 13B boss prefab name -> (ArmsOut rigged source, archetype). Baked like the regulars (fitted sockets, held kit).
        private static readonly (string body, string source, System.Type type)[] Sector13BBosses =
        {
            ("Kaelen", "Kaelen_Rigged", typeof(StanceMonk)),
            ("Aldric", "Aldric_Rigged", typeof(BoneCaller)),
            ("Sever", "Sever2_Rigged", typeof(BlinkEnemy)),
            ("Vane", "Vane_Rigged", typeof(BlinkEnemy)), // P13-13 (13C)
            (MaelgornBody, "Maelgorn_Rigged", typeof(Enemy)),
            ("Broker", "Broker_Rigged", typeof(BrokerEnemy)),
        };

        /// <summary>P13-09 (additive, idempotent): bakes ONLY this 13B boss body into its own new prefab and swaps in its archetype.</summary>
        internal static void BakeSector13BBoss(string body)
        {
            var b = System.Array.Find(Sector13BBosses, x => x.body == body);
            var report = new StringBuilder();
            BakeOne(ArmsOutFolder, b.source, report, outName: b.body);
            PatchOne(b.body, b.type, false);
            if (body == MaelgornBody) LightVeins(AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/" + b.source + "_Enemy.mat"));
            Debug.Log("[EnemyPrefabBaker] 13B boss baked\n" + report);
        }

        /// <summary>P13-03 (additive, idempotent): bakes ONLY the Kerrax and Ronin Edition bodies (same <see cref="BakeOne"/> path as every boss),
        /// then swaps in their archetype component: Kerrax charges (<see cref="ChargerEnemy"/>), the Edition guards and ripostes
        /// (<see cref="DuelistEnemy"/>). Touches no other prefab.</summary>
        internal static void BakeSectorBosses()
        {
            var report = new StringBuilder();
            BakeOne(BossSourceFolder, "Kerrax", report);
            BakeOne(BossSourceFolder, "Ronin-7_Edition_Clone", report);
            PatchOne("Kerrax", typeof(ChargerEnemy), false);
            PatchOne("Ronin-7_Edition_Clone", typeof(DuelistEnemy), false);
            SeatKatana("Kerrax");
            SeatKatana("Ronin-7_Edition_Clone");
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyPrefabBaker] Sector bosses baked\n" + report);
        }

        /// <summary>P13-03b: the baked placeholder katana sits at the shoulder bone, so it reads as a slab floating at the chest. Move it to the
        /// fitted main-hand socket (the hand end of the arm, body-aligned at rest) so it follows the arm. Only for the two sector bosses.</summary>
        private static void SeatKatana(string name)
        {
            string path = OutputFolder + "/" + name + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                FitSockets(root);
                var arm = SettingsPanelBuilder.FindChildByName(root.transform, NpcWalkAnimator.ArmRBoneName);
                var sword = SettingsPanelBuilder.FindChildByName(arm, "Sword");
                var socket = SettingsPanelBuilder.FindChildByName(arm, EnemyWeaponDefinition.MainSocket);
                if (sword == null || socket == null) { Debug.LogError($"[EnemyPrefabBaker] {name}: no Sword or main socket to seat the katana."); return; }
                sword.SetLocalPositionAndRotation(socket.localPosition, socket.localRotation);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>P8-06 archetype kits on the spawn table (idempotent). The Juggernaut's club is sculpted into its mesh, so its kit is the
        /// meshless "Club" (same moveset as the axe): no second, held weapon.</summary>
        internal static void ApplyArchetypeKits(EnemySpawnTable table)
        {
            foreach (var e in table.trash)
            {
                if (e.prefab == null) continue;
                switch (e.prefab.name)
                {
                    case DuelistBody: e.meleeOnly = true; e.mainHand = EnemyWeaponBuilder.Load("Sword"); e.offHand = null; e.fixedKit = false; break;
                    case JuggernautBody: e.fixedKit = true; e.mainHand = EnemyWeaponBuilder.Load("Club"); e.offHand = null; break;
                    case LeaperBody: e.fixedKit = false; e.mainHand = EnemyWeaponBuilder.Load("Claws"); e.offHand = null; break;
                    case BannerBody: e.fixedKit = true; e.mainHand = EnemyWeaponBuilder.Load("Banner"); e.offHand = null; break;
                }
            }
            EditorUtility.SetDirty(table);
        }

        private static EnemyDefinition RlDef(string rlName, System.Action<EnemyDefinition> set)
        {
            string path = RlEnemyFolder + "/RL_" + rlName + ".asset";
            var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
            if (d == null) { d = ScriptableObject.CreateInstance<EnemyDefinition>(); AssetDatabase.CreateAsset(d, path); }
            set(d);
            EditorUtility.SetDirty(d);
            return d;
        }

        private static void UpsertEntry(EnemySpawnTable table, string prefabName, EnemyDefinition def, int weight, int minDepth, int maxPerRoom,
                                        System.Action<EnemySpawnTable.Entry> extra)
        {
            var e = System.Array.Find(table.trash, t => t.definition == def);
            if (e == null)
            {
                e = new EnemySpawnTable.Entry();
                var list = new System.Collections.Generic.List<EnemySpawnTable.Entry>(table.trash) { e };
                table.trash = list.ToArray(); // appended: existing trash indices (boss addEntry) stay valid
            }
            e.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(OutputFolder + "/" + prefabName + ".prefab");
            e.definition = def; e.weight = weight; e.minDepth = minDepth; e.maxPerRoom = maxPerRoom; e.eliteOnly = false;
            extra?.Invoke(e);
        }

        /// <summary>P8-01 (BUG-54): every non-natural enemy holds a visible katana on its Blade chain (the shared
        /// EnemySwordVisual placeholder, tip at BladeTip). Idempotent. P8-02 replaces this with socketed weapon prefabs.</summary>
        private static void FitWeapon(string prefabName, Transform bladeTip)
        {
            if (!RoguelikeDataBuilder.IsNaturalPrefab(prefabName)) EnemySwordVisual.EnsureVisible(bladeTip.parent, null);
        }

        /// <summary>P8-02 (D-17): empty <see cref="EnemyWeaponDefinition.MainSocket"/> under Rig_ArmR and
        /// <see cref="EnemyWeaponDefinition.OffSocket"/> under Rig_ArmL at the hand end of each measured arm (the BUG-47
        /// arm vertices: centroid of the farthest 15% along the arm), rotated so the socket frame matches the body frame
        /// (+Z forward, +Y up) in the lowered arm rest, and unscaled so weapons are true metres. Idempotent.</summary>
        internal static void FitSockets(GameObject root)
        {
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var walk = root.GetComponent<NpcWalkAnimator>();
            float down = walk != null ? new SerializedObject(walk).FindProperty("armsDownDegrees").floatValue : 0f;
            foreach (var (bone, socket, sign) in new[] { (NpcWalkAnimator.ArmRBoneName, EnemyWeaponDefinition.MainSocket, -1f),
                                                          (NpcWalkAnimator.ArmLBoneName, EnemyWeaponDefinition.OffSocket, 1f) })
            {
                var arm = SettingsPanelBuilder.FindChildByName(root.transform, bone);
                if (arm == null) continue;
                var lowerArm = arm.Find(ForearmOf(bone)); // P13-16 split rig: fitted on the arm, held by the forearm
                var s = SettingsPanelBuilder.FindChildByName(arm, socket);
                if (s == null) s = new GameObject(socket).transform;
                s.SetParent(arm, false);
                Vector3 hand = Vector3.zero;
                if (smr != null && MeasureArm(smr, bone, out Vector3 dir, out var pts))
                {
                    float max = float.MinValue;
                    foreach (var p in pts) max = Mathf.Max(max, Vector3.Dot(p, dir));
                    int n = 0;
                    foreach (var p in pts) if (Vector3.Dot(p, dir) >= max * 0.85f) { hand += p; n++; }
                    hand /= Mathf.Max(n, 1);
                    // ponytail: never behind the shoulder plane (the Ganger's hand verts sit 0.46 m back, burying the
                    // daggers in the body). Per-rig socket overrides if a rig needs more.
                    hand.z = Mathf.Max(hand.z, 0f);
                }
                s.localPosition = hand;
                // NpcWalkAnimator rest: ArmL rolls +down, ArmR -down about forward; undo it so the socket is body-aligned at rest.
                Quaternion elbow = lowerArm != null ? lowerArm.localRotation : Quaternion.identity; // an elbow opened at rest (HungByEye)
                s.localRotation = Quaternion.Inverse(Quaternion.AngleAxis(sign * down, Vector3.forward) * elbow);
                s.localScale = Vector3.one / Mathf.Max(arm.lossyScale.x, 1e-4f);
                if (lowerArm != null) HoldByForearm(s, lowerArm);
            }
            // P8-02c: Socket_Shield on the outer left forearm (not the hand), facing out-forward, scaled so a shield
            // authored for a 0.25 m forearm fits this one.
            var armL = SettingsPanelBuilder.FindChildByName(root.transform, NpcWalkAnimator.ArmLBoneName);
            if (armL == null) return;
            var strap = SettingsPanelBuilder.FindChildByName(armL, EnemyWeaponDefinition.ShieldSocket);
            if (strap == null) strap = new GameObject(EnemyWeaponDefinition.ShieldSocket).transform;
            strap.SetParent(armL, false);
            float forearm = SeatOnForearm(root, strap, 0f) * armL.lossyScale.x;
            strap.localScale = Vector3.one * (forearm > 0f ? forearm / 0.25f : 1f) / Mathf.Max(armL.lossyScale.x, 1e-4f);
            var lower = armL.Find(ForearmOf(armL.name));
            if (lower != null) HoldByForearm(strap, lower);
        }

        /// <summary>Hands a child fitted on the arm in its modelled pose to the forearm, whose rest may be turned.</summary>
        private static void HoldByForearm(Transform child, Transform forearm)
        {
            Quaternion elbow = forearm.localRotation;
            forearm.localRotation = Quaternion.identity;
            child.SetParent(forearm, true);
            forearm.localRotation = elbow;
        }

        /// <summary>The Warden is a clawed creature: no held weapon, the Claws kit is composed at spawn (BossEntry.mainHand).</summary>
        internal const string ClawedBoss = "The-Warden";

        /// <summary>The baked katana anywhere under the weapon arm: a split rig holds it on Rig_ForearmR.</summary>
        private static Transform BakedSword(GameObject root)
        {
            var arm = SettingsPanelBuilder.FindChildByName(root.transform, NpcWalkAnimator.ArmRBoneName);
            return arm != null ? SettingsPanelBuilder.FindChildByName(arm, "Sword") : null;
        }

        /// <summary>Idempotent: strips the baked katana from the clawed boss, clears bladeTip (Equip wires the claw tip) and fits the sockets.</summary>
        internal static void ComposeClawedBoss()
        {
            string path = OutputFolder + "/" + ClawedBoss + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var sword = BakedSword(root);
                if (sword != null) Object.DestroyImmediate(sword.gameObject);
                var so = new SerializedObject(root.GetComponent<Enemy>());
                SettingsPanelBuilder.SetRef(so, "bladeTip", null);
                so.ApplyModifiedPropertiesWithoutUndo();
                FitSockets(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>P8-02 (additive, idempotent): fits the sockets on every baked trash body and strips the P8-01
        /// baked Rig_ArmR/Sword (bladeTip is composed at spawn), then rebuilds the archetype marks (drops the
        /// Trooper slab). Bosses are untouched.</summary>
        internal static void ComposeBakedBodies()
        {
            foreach (var name in TrashMobNames)
            {
                string path = OutputFolder + "/" + name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning("[EnemyPrefabBaker] missing " + path); continue; }
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var sword = BakedSword(root);
                    if (sword != null) Object.DestroyImmediate(sword.gameObject);
                    var so = new SerializedObject(root.GetComponent<Enemy>());
                    SettingsPanelBuilder.SetRef(so, "bladeTip", null);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    FitSockets(root);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            ApplyArchetypeMarks();
        }

        /// <summary>P8-01 (additive, idempotent): fits the held weapon to every already-baked enemy prefab.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Fit Enemy Weapons (additive)")]
        public static void FitAllWeapons()
        {
            foreach (var name in System.Linq.Enumerable.Concat(TrashMobNames, BossNames))
            {
                string path = OutputFolder + "/" + name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning("[EnemyPrefabBaker] missing " + path); continue; }
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var tip = SettingsPanelBuilder.FindChildByName(root.transform, "BladeTip");
                    if (tip != null) { FitWeapon(name, tip); PrefabUtility.SaveAsPrefabAsset(root, path); }
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>P1-14: idempotently adds the 2-point blade-edge LineRenderer (shared additive material, 3 cm,
        /// no shadows / probes, world space) and wires <c>MeleeAttacker.bladeEdge</c>. MeleeAttacker enables it
        /// only in Windup/Active and writes the endpoints, so the positions here are placeholders.</summary>
        private static void EnsureBladeEdge(GameObject root)
        {
            var enemy = root.GetComponent<Enemy>();
            if (enemy == null) return;
            var child = root.transform.Find(EdgeObjectName);
            if (child == null)
            {
                child = new GameObject(EdgeObjectName).transform;
                child.SetParent(root.transform, false);
            }
            var lr = child.GetComponent<LineRenderer>();
            if (lr == null) lr = child.gameObject.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.03f;
            lr.numCapVertices = 0;
            lr.alignment = LineAlignment.View;
            lr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(EdgeMaterialPath);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            lr.enabled = false;
            var so = new SerializedObject(enemy);
            SettingsPanelBuilder.SetRef(so, "bladeEdge", lr);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>P1-14: additive entry point. Adds the blade edge to every existing baked enemy prefab
        /// without re-baking (post-bake edits survive).</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Add Enemy Blade Edge (additive)")]
        public static void AddBladeEdgeToBaked()
        {
            foreach (var name in System.Linq.Enumerable.Concat(TrashMobNames, BossNames))
            {
                string path = OutputFolder + "/" + name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning("[EnemyPrefabBaker] missing " + path); continue; }
                var root = PrefabUtility.LoadPrefabContents(path);
                EnsureBladeEdge(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyPrefabBaker] Added blade edge to baked enemies.");
        }

        // P3-04: baked prefab name -> archetype class, plus hover bottom height (0 = grounded).
        private const float DroneArtHeight = 0.8f, DroneHoverBottom = 1.4f; // centre ~1.8 m, inside the 1.6-2.0 m band

        /// <summary>P3-04 (additive, idempotent): swaps <c>Enemy</c> for the archetype subclass on the baked
        /// Charger / Hunter / Scan-Drone / Teleporter prefabs (serialized fields survive via m_Script),
        /// wires their optional streak / beam / glyph, and rebakes the two drones as ~0.8 m hover art:
        /// Visual_Skinned and Rig_Root lifted by the hover height, root pivot untouched at y=0.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Archetype Prefabs (additive)")]
        public static void PatchArchetypePrefabs()
        {
            PatchOne("Coil_Syndicate_Ganger", typeof(ChargerEnemy), false);
            PatchOne("Hunter_Drone", typeof(Ronin7.Enemies.RangedEnemy), true);
            PatchOne("Dominion_Scan-Drone", typeof(SupportDrone), true);
            PatchOne("Dream_Ghost_Manifestation", typeof(BlinkEnemy), false);
            PatchOne("Vane_Wraith-6", typeof(BlinkEnemy), false); // P3-07: blinks only in its Blink-weakness phase 2
            ApplyArchetypeMarks(); // P4-00b: after BakeHover, so the drone marks sit on the lifted art
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyPrefabBaker] Archetype prefabs patched.");
        }

        private static void PatchOne(string name, System.Type type, bool hover)
        {
            string path = OutputFolder + "/" + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning("[EnemyPrefabBaker] missing " + path); return; }
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var enemy = root.GetComponent<Enemy>();
                if (enemy.GetType() != type)
                {
                    var script = System.Array.Find(
                        System.Array.ConvertAll(AssetDatabase.FindAssets("t:MonoScript " + type.Name), g => AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(g))),
                        m => m != null && m.GetClass() == type);
                    var so = new SerializedObject(enemy);
                    so.FindProperty("m_Script").objectReferenceValue = script;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    enemy = root.GetComponent<Enemy>();
                }
                var eso = new SerializedObject(enemy);
                if (type == typeof(ChargerEnemy)) SettingsPanelBuilder.SetRef(eso, "streak", EnsureLine(root, "ChargeStreak", 0.12f));
                else if (type == typeof(SupportDrone)) SettingsPanelBuilder.SetRef(eso, "beam", EnsureLine(root, "BuffBeam", 0.05f));
                else if (type == typeof(BlinkEnemy)) SettingsPanelBuilder.SetRef(eso, "glyph", EnsureGlyph(root));
                else if (type == typeof(DiverEnemy)) SettingsPanelBuilder.SetRef(eso, "ripple", EnsureRipple(root));
                else if (type == typeof(GlassKnightEnemy)) SettingsPanelBuilder.SetRef(eso, "exposedMaterial", EnsureExposedMaterial(enemy.BodyRenderer.sharedMaterial));
                else if (type == typeof(BrokerEnemy)) SettingsPanelBuilder.SetRef(eso, "meleeKit", AssetDatabase.LoadAssetAtPath<EnemyWeaponDefinition>("Assets/Ronin7/Data/Roguelike/Weapons/EW_Baton.asset"));
                if (name == DiverBody || name == GlassKnightBody || name == "Vane" || name == MaelgornBody || name == "Broker"
                    || name == JackalBody || name == HaulerBody || name == MarshalBody) SettingsPanelBuilder.FindChildByName(root.transform, EnemyWeaponDefinition.MainSocket).localPosition += SpreadHandGrip;
                if (name == JackalBody) SettingsPanelBuilder.FindChildByName(root.transform, EnemyWeaponDefinition.OffSocket).localPosition += Vector3.Scale(SpreadHandGrip, new Vector3(-1f, 1f, 1f)); // his second blade
                if (name == JackalBody || name == HaulerBody || name == MarshalBody) FitStride(root);
                if (name == MarshalBody || name == MantisBody) WireWeakMarks(root, eso, ArtBounds(root), name); // BakeOne just rebuilt the prefab: no old marks
                if (name == MantisBody) FoldMantisArms(root); // last: sockets and arms-down roll are measured on the open arms
                eso.ApplyModifiedPropertiesWithoutUndo();
                if (hover) BakeHover(root);
                if (name == JellyBody) FloatJelly(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static LineRenderer EnsureLine(GameObject root, string childName, float width)
        {
            var child = root.transform.Find(childName);
            if (child == null) { child = new GameObject(childName).transform; child.SetParent(root.transform, false); }
            var lr = child.GetComponent<LineRenderer>();
            if (lr == null) lr = child.gameObject.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.widthMultiplier = width;
            lr.SetPositions(new[] { Vector3.up * (width * 0.5f), Vector3.up * (width * 0.5f) }); // placeholder bounds stay above the floor
            lr.alignment = LineAlignment.TransformZ; // streak lies flat on the floor; beam is thin enough not to care
            lr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(EdgeMaterialPath);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            lr.enabled = false;
            return lr;
        }

        /// <summary>1 m floor quad (shared additive material, no collider) the Teleporter parks on its destination.
        /// World-sized: the root scale is divided out.</summary>
        private static Transform EnsureGlyph(GameObject root)
        {
            var t = root.transform.Find("BlinkGlyph");
            if (t == null)
            {
                t = new GameObject("BlinkGlyph").transform;
                t.SetParent(root.transform, false);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var mr = t.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(EdgeMaterialPath);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            t.localRotation = Quaternion.Euler(90f, 0f, 0f);
            t.localPosition = new Vector3(0f, 0.02f / root.transform.localScale.y, 0f);
            t.localScale = Vector3.one / root.transform.localScale.y;
            t.gameObject.SetActive(false);
            return t;
        }

        /// <summary>Idempotent: rescales the root so the art is DroneArtHeight tall, lifts Visual_Skinned and
        /// Rig_Root so it floats DroneHoverBottom above the root pivot, and refits the capsule to it.</summary>
        private static void BakeHover(GameObject root)
        {
            if (root.name == "Hunter_Drone") TurnNoseForward(root);
            FitArt(root, DroneArtHeight, DroneHoverBottom, 0.3f);
            if (root.GetComponent<HoverMotion>() == null) root.AddComponent<HoverMotion>(); // P13-17
        }

        /// <summary>The body capsule covers the bell and the upper tendrils: a cut that looks like a hit is one.</summary>
        private static void FloatJelly(GameObject root)
        {
            Bounds art = ArtBounds(root);
            FitArt(root, JellyWidth * art.size.y / Mathf.Max(art.size.x, art.size.z), JellyBottom, 0.45f);
            var cap = root.GetComponent<CapsuleCollider>();
            float s = root.transform.localScale.y, top = (cap.center.y + cap.height * 0.5f) * s;
            cap.height = 0.9f / s;
            cap.center = new Vector3(0f, (top - 0.45f) / s, 0f);
            var socket = SettingsPanelBuilder.FindChildByName(root.transform, EnemyWeaponDefinition.MainSocket);
            socket.localPosition = Vector3.zero; // the arm bone sits in the core
            socket.localRotation = Quaternion.identity;
            root.AddComponent<HoverMotion>();
            root.AddComponent<TendrilSway>();
        }

        /// <summary>The Hunter Drone mesh was made nose along +X. Turns the bones under Rig_Root, so the game's lean and bank keep their axes.</summary>
        internal static void TurnNoseForward(GameObject root)
        {
            var rig = SettingsPanelBuilder.FindChildByName(root.transform, "Rig_Root");
            if (rig.Find("Rig_Body").localRotation != Quaternion.identity) return; // already turned
            var turn = Quaternion.Euler(0f, -90f, 0f);
            foreach (Transform bone in rig)
            {
                bone.localPosition = turn * bone.localPosition;
                bone.localRotation = turn * bone.localRotation;
            }
        }

        // P4-00b (BUG-40): one unlit accent primitive + HDR colour per trash archetype, so each reads at 3-8 m
        // in a dark arena. MeleeAttacker.Awake gives it VrUiMaterials.SharedUnlit and the colour via
        // RendererTint (MPB): no new material, no light, opaque, no shadows, +1 draw per enemy. The Scavenger
        // (the baseline swarmer) stays unmarked; bosses are unique art and fight alone, so are left as-is.
        // pos: x/z metres from the body-mesh centre (+z = facing), y = fraction of mesh height above its bottom
        // (metres above the root pivot when bone is null); size = world extents in metres. Marks overlap the (padded) SMR bounds, never the body.
        internal const string MarkName = "ArchetypeMark";
        internal static readonly (string prefab, string mesh, string bone, Vector3 pos, Vector3 size, Vector3 euler, Color color)[] MarkSpecs =
        {
            // A13.8 (user, 2026-10-24): Ganger waist ring removed - unmarked like the Scavenger (its magenta read as an error shader).
            // A13.9 (user, 2026-10-24 playtest): every other mark read as a glitch and is removed (mesh null = no mark; the row
            // stays so the patch still strips the old child and rebuilds weak marks). The trooper slab stays: it IS the HeavyBreak guard tell.
            // P6-00 (user, 2026-10-24): the slab is re-seated on the left forearm (SeatOnForearm), so pos/euler are unused.
            // P8-02 (D-17): the slab is no longer baked - the composed shield (Socket_OffHand) is the guard tell; the row keeps its colour.
            ("Dominion_Trooper",          null,       "Rig_ArmL", Vector3.zero,                     new Vector3(0.32f, 0.45f, 0.03f),   Vector3.zero,             new Color(0.1f, 0.75f, 1f) * 2f),  // shield trooper: cyan forearm shield
            ("Program_Operative_Grunt",    null,       null,       Vector3.zero, Vector3.zero, Vector3.zero, Color.black),  // duelist: mark removed (A13.9)
            ("Hunter_Drone",               null,       null,       Vector3.zero, Vector3.zero, Vector3.zero, Color.black),  // gunner: mark removed (A13.9)
            ("Dominion_Scan-Drone",        null,       null,       Vector3.zero, Vector3.zero, Vector3.zero, Color.black),  // support: mark removed (A13.9)
            ("Humanoid_Automaton",         null,       null,       Vector3.zero, Vector3.zero, Vector3.zero, Color.black),  // heavy: mark removed (A13.9)
            ("Iron_Dojo_Warden-Cadre",     null,       null,       Vector3.zero, Vector3.zero, Vector3.zero, Color.black),  // parry master: mark removed (A13.9)
            ("Spectral_Grave-Guardian",    null,       null,       Vector3.zero, Vector3.zero, Vector3.zero, Color.black),  // phaser: mark removed (A13.9)
            ("Redaction_Construct",        null,       null,       Vector3.zero, Vector3.zero, Vector3.zero, Color.black),  // construct: mark removed (A13.9)
            ("Dream_Ghost_Manifestation",  null,       null,       Vector3.zero, Vector3.zero, Vector3.zero, Color.black),  // teleporter: mark removed (A13.9)
        };

        // BUG-39: weak-point markers (wired into Enemy.weakMarks in order; same placement rules as MarkSpecs).
        // Colour/visibility is runtime (Enemy.InitWeakMarks): gold = open, blue-grey = guarded.
        internal const string WeakMarkName = "WeakMark";
        internal static readonly (string prefab, string mesh, string bone, Vector3 pos, Vector3 size)[] WeakMarkSpecs =
        {
            ("Program_Operative_Grunt", "Cube", "Rig_Body", new Vector3(-0.22f, 0.8f, 0f),   new Vector3(0.2f, 0.07f, 0.2f)),   // [0] left shoulder (Alternating)
            ("Program_Operative_Grunt", "Cube", "Rig_Body", new Vector3(0.22f, 0.8f, 0f),    new Vector3(0.2f, 0.07f, 0.2f)),   // [1] right shoulder
            ("Humanoid_Automaton",      "Cube", "Rig_Body", new Vector3(0f, 0.62f, -0.32f),  new Vector3(0.4f, 0.45f, 0.04f)),  // back plate (Backstab): body hides it from the front
            (MarshalBody,               "Cube", "Rig_Body", new Vector3(-0.25f, 0.84f, 0f),  new Vector3(0.2f, 0.06f, 0.2f)),   // shoulders (Alternating), wired by PatchOne
            (MarshalBody,               "Cube", "Rig_Body", new Vector3(0.25f, 0.84f, 0f),   new Vector3(0.2f, 0.06f, 0.2f)),
            (MantisBody,                "Cube", "Rig_Body", new Vector3(-0.2f, 0.83f, 0f),  new Vector3(0.16f, 0.05f, 0.16f)), // shoulders (Alternating), wired by PatchOne
            (MantisBody,                "Cube", "Rig_Body", new Vector3(0.2f, 0.83f, 0f),   new Vector3(0.16f, 0.05f, 0.16f)),
            ("Redaction_Construct",     "Cube", "Rig_Body", new Vector3(0f, 0.6f, 0.3f),     new Vector3(0.6f, 0.05f, 0.04f)),  // chest crack (PostureOnly): grows with posture
        };

        /// <summary>P4-00b (additive, idempotent): re-sizes every baked enemy against its real mesh (see
        /// <see cref="ArtBounds"/>) - 1.8 m grounded, drones 0.8 m hovering - then re-places the archetype marks.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Refit Enemy Art Height (additive)")]
        public static void RefitBakedArt()
        {
            foreach (var name in System.Linq.Enumerable.Concat(TrashMobNames, BossNames))
            {
                string path = OutputFolder + "/" + name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning("[EnemyPrefabBaker] missing " + path); continue; }
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (name == "Hunter_Drone" || name == "Dominion_Scan-Drone") BakeHover(root);
                    else FitArt(root, TargetEnemyHeight, 0f, 0.35f);
                    if (root.transform.Find("BlinkGlyph") != null) EnsureGlyph(root); // re-derive its world size
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            ApplyArchetypeMarks();
        }

        private static void WireWeakMarks(GameObject root, SerializedObject enemy, Bounds b, string prefab)
        {
            var weak = enemy.FindProperty("weakMarks");
            weak.arraySize = 0;
            foreach (var w in WeakMarkSpecs)
            {
                if (w.prefab != prefab) continue;
                int i = weak.arraySize++;
                weak.GetArrayElementAtIndex(i).objectReferenceValue = BuildMark(root, b, WeakMarkName + i, w.mesh, w.bone, w.pos, w.size, Vector3.zero);
            }
        }

        /// <summary>P4-00b (additive, idempotent): (re)builds each archetype's <see cref="MarkName"/> child on the
        /// baked prefab from <see cref="MarkSpecs"/>, placed from the body mesh bounds and parented to a bone so it
        /// follows the walk/attack poses, and wires <c>MeleeAttacker.archetypeMark/archetypeColor</c>.</summary>
        public static void ApplyArchetypeMarks()
        {
            foreach (var m in MarkSpecs)
            {
                string path = OutputFolder + "/" + m.prefab + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning("[EnemyPrefabBaker] missing " + path); continue; }
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Transform old;
                    while ((old = SettingsPanelBuilder.FindChildByName(root.transform, MarkName)) != null) Object.DestroyImmediate(old.gameObject);
                    while ((old = FindDeepPrefix(root.transform, WeakMarkName)) != null) Object.DestroyImmediate(old.gameObject);
                    var enemy = root.GetComponent<Enemy>();
                    var so = new SerializedObject(enemy);
                    Bounds b = ArtBounds(root);

                    var mark = m.mesh == null ? null : BuildMark(root, b, MarkName, m.mesh, m.bone, m.pos, m.size, m.euler);
                    if (mark != null && m.bone == NpcWalkAnimator.ArmLBoneName) SeatOnForearm(root, mark.transform, mark.transform.localScale.z * 0.5f + 0.005f);
                    SettingsPanelBuilder.SetRef(so, "archetypeMark", mark);
                    so.FindProperty("archetypeColor").colorValue = m.color;

                    // BUG-39 weak-point markers for this prefab (empty array for the rest).
                    WireWeakMarks(root, so, b, m.prefab);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>BUG-47 (additive, idempotent): re-fits every baked enemy's arms-down roll to its measured rig.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Fit Enemy Arm Rest (additive)")]
        public static void FitAllArmRests()
        {
            foreach (var name in System.Linq.Enumerable.Concat(TrashMobNames, BossNames))
            {
                string path = OutputFolder + "/" + name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning("[EnemyPrefabBaker] missing " + path); continue; }
                var root = PrefabUtility.LoadPrefabContents(path);
                try { FitArmRest(root); PrefabUtility.SaveAsPrefabAsset(root, path); }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        /// <summary>BUG-47: the boss meshes were generated with their arms already at their sides, the trash ones in a
        /// T/A-pose. Measure the rig's arms and bake the roll (full T-pose roll, or 0 when they already hang).</summary>
        internal static void FitArmRest(GameObject root)
        {
            var walk = root.GetComponent<NpcWalkAnimator>();
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (walk == null || smr == null) return;
            float elev = 0f; int n = 0;
            if (MeasureArm(smr, NpcWalkAnimator.ArmLBoneName, out Vector3 l, out _)) { elev += NpcWalkAnimator.ArmElevation(l, false); n++; }
            if (MeasureArm(smr, NpcWalkAnimator.ArmRBoneName, out Vector3 r, out _)) { elev += NpcWalkAnimator.ArmElevation(r, true); n++; }
            if (n == 0) return;
            var so = new SerializedObject(walk);
            var enemy = root.GetComponent<Enemy>();
            bool armsOut = enemy != null && new SerializedObject(enemy).FindProperty("armsOutBody").boolValue;
            so.FindProperty("armsDownDegrees").floatValue = HungByEye.TryGetValue(root.name, out var hang) ? hang.roll : armsOut
                ? ArmsOutRoll(elev / n)
                : NpcWalkAnimator.ArmsDownFor(elev / n, NpcWalkAnimator.DefaultArmsDownDegrees);
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[EnemyPrefabBaker] {root.name}: arm elevation {elev / n:F0} deg -> arms-down {so.FindProperty("armsDownDegrees").floatValue}");
        }

        /// <summary>P13-13: arms-out bodies (CLAUDE.md arm-tearing rule) are modelled with the arms held clear of the body, yet measure at or
        /// below HangingArmElevation, so ArmsDownFor left them out like a scarecrow's. Rolls them to a natural hang; past -80 the hands enter the hips.</summary>
        internal const float ArmsOutHangElevation = -80f;
        internal static float ArmsOutRoll(float elevation) => Mathf.Round(Mathf.Clamp(elevation - ArmsOutHangElevation, 0f, 30f));

        /// <summary>Beta B6-6: rolls set by eye where the measured rule leaves the arms out: true T-poses (they also need EnemyRigSplitter's <c>shoulder</c>) and two
        /// bosses whose half-lowered arms count as hanging. More puts the hands in the hips, or drags Kerrax's coat. <c>elbow</c> opens a bend that was modelled
        /// in, or the hands end up on the hips.</summary>
        internal static readonly System.Collections.Generic.Dictionary<string, (float roll, float elbow)> HungByEye = new System.Collections.Generic.Dictionary<string, (float, float)>
        {
            ["Program_Operative_Grunt"] = (96f, 16f), ["Redaction_Construct"] = (86f, 0f), ["Dream_Ghost_Manifestation"] = (84f, 8f),
            ["Ronin-7_Edition_Clone"] = (25f, 0f), ["Kerrax"] = (15f, 0f),
        };

        /// <summary>Beta B6-6 (additive, idempotent): lowers the <see cref="HungByEye"/> arms, then refits the sockets and fists, so weapons keep pointing where they did.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Hang Enemy Arms (additive)")]
        public static void HangArms()
        {
            foreach (var name in HungByEye.Keys)
            {
                string path = OutputFolder + "/" + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    smr.sharedMesh = EnemyFistBuilder.Original(smr.sharedMesh); // the open hand: sockets are fitted to it
                    FitArmRest(root);
                    foreach (var (bone, sign) in new[] { ("Rig_ForearmL", -1f), ("Rig_ForearmR", 1f) })
                        SettingsPanelBuilder.FindChildByName(root.transform, bone).localRotation = Quaternion.AngleAxis(sign * HungByEye[name].elbow, Vector3.forward);
                    FitSockets(root);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                if (System.Array.IndexOf(EnemyFistBuilder.Bodies, name) >= 0) EnemyFistBuilder.Apply(name);
            }
            AssetDatabase.SaveAssets();
        }

        private static string ForearmOf(string armBone) => armBone.Replace("Arm", "Forearm");
        private static string BladeOf(string armBone) => armBone.Replace("Arm", "Blade");

        /// <summary>Direction (unit) of an arm and the vertices it mostly drives (with its forearm and blade on a split rig), in its bone's space.
        /// Rig bones are unrotated, so bone space has the same axes as the body.</summary>
        internal static bool MeasureArm(SkinnedMeshRenderer smr, string boneName, out Vector3 dir, out System.Collections.Generic.List<Vector3> pts)
        {
            dir = Vector3.zero; pts = null;
            int bi = System.Array.FindIndex(smr.bones, t => t != null && t.name == boneName);
            int fi = System.Array.FindIndex(smr.bones, t => t != null && t.name == ForearmOf(boneName));
            int li = System.Array.FindIndex(smr.bones, t => t != null && t.name == BladeOf(boneName));
            Mesh mesh = smr.sharedMesh;
            if (bi < 0 || mesh == null) return false;
            Vector3[] verts = mesh.vertices;
            BoneWeight[] w = mesh.boneWeights;
            Matrix4x4 bind = mesh.bindposes[bi];
            pts = new System.Collections.Generic.List<Vector3>();
            for (int i = 0; i < verts.Length; i++)
            {
                bool Own(int b) => b == bi || b == fi || b == li;
                float wt = (Own(w[i].boneIndex0) ? w[i].weight0 : 0f) + (Own(w[i].boneIndex1) ? w[i].weight1 : 0f);
                if (wt > 0.6f) pts.Add(bind.MultiplyPoint3x4(verts[i]));
            }
            if (pts.Count == 0) return false;
            Vector3 c = Vector3.zero;
            foreach (var p in pts) c += p;
            dir = (c / pts.Count).normalized;
            return true;
        }

        /// <summary>P6-00 (user decision): seat the Shield Trooper slab on the outside of the left forearm, upright and
        /// facing out-and-forward in the lowered rest, parented to Rig_ArmL so it follows the rest and the swing.
        /// Placed from the arm's own vertices in that rest (the lower half of the arm = forearm/hand), <paramref name="halfDepth"/>
        /// proud of the arm surface. Returns the forearm length in bone units (0 = no rig, left untouched).</summary>
        private static float SeatOnForearm(GameObject root, Transform mark, float halfDepth)
        {
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var walk = root.GetComponent<NpcWalkAnimator>();
            if (smr == null || walk == null || !MeasureArm(smr, mark.parent.name, out _, out var pts)) return 0f;
            // Rig_ArmL's lowered rest (NpcWalkAnimator.Awake): a roll of +armsDownDegrees about the body's forward axis.
            Quaternion rest = Quaternion.AngleAxis(new SerializedObject(walk).FindProperty("armsDownDegrees").floatValue, Vector3.forward);
            var lower = mark.parent.Find(ForearmOf(mark.parent.name));
            if (lower != null) rest *= lower.localRotation;
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in pts) { float y = (rest * p).y; minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
            float cut = (minY + maxY) * 0.5f;
            Vector3 c = Vector3.zero; int n = 0;
            foreach (var p in pts) { Vector3 q = rest * p; if (q.y < cut) { c += q; n++; } }
            c /= Mathf.Max(n, 1);
            Vector3 face = new Vector3(-1f, 0f, 1f).normalized; // left arm: outward (-X) and forward (+Z)
            float proud = 0f;
            foreach (var p in pts) { Vector3 q = rest * p; if (q.y < cut) proud = Mathf.Max(proud, Vector3.Dot(q - c, face)); }
            Quaternion toBone = Quaternion.Inverse(rest);
            mark.localPosition = toBone * (c + face * (proud + halfDepth));
            mark.localRotation = toBone * Quaternion.LookRotation(face, Vector3.up);
            return cut - minY;
        }

        /// <summary>P1-12 (BUG-23): additive entry point. Re-extracts the textures from each existing baked
        /// enemy's source art material onto its existing <c>_Enemy.mat</c>, without touching the prefabs.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Extract Enemy Textures (additive)")]
        public static void ExtractAllEnemyTextures()
        {
            var report = new StringBuilder();
            foreach (var (folder, names) in new[] { (EnemySourceFolder, TrashMobNames), (BossSourceFolder, BossNames) })
            foreach (var name in names)
            {
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/" + name + ".prefab");
                var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialFolder + "/" + name + "_Enemy.mat");
                var r = source != null ? SettingsPanelBuilder.FindChildByName(source.transform, "Visual_Skinned")?.GetComponent<Renderer>() : null;
                var src = r != null ? r.sharedMaterial : null;
                if (mat == null || src == null) { report.Append(name).Append(": SKIPPED (missing mat/source)\n"); continue; }
                ExtractTextures(folder, name, mat, src);
                EditorUtility.SetDirty(mat);
                UnpackBaked(name);
                report.Append(name).Append(": OK\n");
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[EnemyPrefabBaker] ExtractEnemyTextures\n" + report);
        }

        /// <summary>Unpacks an already-baked enemy prefab (no-op if already unpacked) so the source art
        /// prefab's glTFast material stops being a build dependency. Root stays inactive (A3.1).</summary>
        private static void UnpackBaked(string name)
        {
            string path = OutputFolder + "/" + name + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            if (PrefabUtility.IsOutermostPrefabInstanceRoot(root))
            {
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            PrefabUtility.UnloadPrefabContents(root);
        }

        /// <summary>Writes the glTFast albedo/MR/normal sub-asset textures of <paramref name="src"/> out as
        /// readable PNGs (capped at 1024) under <c>&lt;folder&gt;/&lt;name&gt;_Tex/</c>, imports them with Quest
        /// ASTC settings and assigns them to <paramref name="mat"/> with <c>_MRGltf = 1</c>.</summary>
        public static void ExtractTextures(string folder, string name, Material mat, Material src)
        {
            string dir = folder + "/" + name + "_Tex";
            EditorUtil.EnsureFolder(dir);
            // Arms-out AI bodies (P13-03c) come as URP Lit with only _BaseMap: take that, and clear the old glTF normal/MR so they do not stay on the new UVs.
            bool gltf = src.HasProperty("baseColorTexture");
            var albedo = ExtractOne(src, gltf ? "baseColorTexture" : "_BaseMap", dir + "/Albedo.png", true, false);
            var mr = gltf ? ExtractOne(src, "metallicRoughnessTexture", dir + "/MR.png", false, false) : null;
            var normal = gltf ? ExtractOne(src, "normalTexture", dir + "/Normal.png", false, true) : null;
            if (!gltf)
            {
                mat.SetTexture("_BumpMap", null);
                mat.SetTexture("_MetallicGlossMap", null);
                mat.SetFloat("_MRGltf", 0f);
                mat.SetFloat("_Metallic", 0f);
            }
            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            if (normal != null) mat.SetTexture("_BumpMap", normal);
            if (mr != null)
            {
                mat.SetTexture("_MetallicGlossMap", mr);
                mat.SetFloat("_MRGltf", 1f);
                // Capped at 0.2 (EnemyBodyMaterialTests): full metal has no diffuse and no reflection
                // probe on Quest renders black. The B channel still varies it per texel.
                mat.SetFloat("_Metallic", 0.2f);
                mat.SetFloat("_Smoothness", 1f);
            }
        }

        private static Texture2D ExtractOne(Material src, string prop, string path, bool srgb, bool normal)
        {
            var tex = src.HasProperty(prop) ? src.GetTexture(prop) as Texture2D : null;
            if (tex == null) { Debug.LogWarning($"[EnemyPrefabBaker] '{src.name}' has no {prop} - {path} not written."); return null; }
            if (GraphicsFormatUtility.IsSRGBFormat(tex.graphicsFormat) != srgb)
                Debug.LogWarning($"[EnemyPrefabBaker] {path}: source sRGB={!srgb}, expected {srgb}; bytes copied as-is.");

            int w = Mathf.Min(tex.width, 1024), h = Mathf.Min(tex.height, 1024);
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32,
                srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
            var prev = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false, !srgb);
            copy.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            System.IO.File.WriteAllBytes(path, copy.EncodeToPNG());
            Object.DestroyImmediate(copy);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (!normal) imp.sRGBTexture = srgb;
            imp.mipmapEnabled = true;
            imp.maxTextureSize = 1024;
            imp.alphaSource = TextureImporterAlphaSource.None;
            var a = imp.GetPlatformTextureSettings("Android");
            a.overridden = true;
            a.maxTextureSize = 1024;
            a.format = normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
            imp.SetPlatformTextureSettings(a);
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>One unlit-ready accent primitive (no collider, no shadows/probes), placed from the art bounds
        /// (see <see cref="MarkSpecs"/> for the pos/size convention) and parented to <paramref name="boneName"/>.</summary>
        private static MeshRenderer BuildMark(GameObject root, Bounds b, string name, string meshName, string boneName,
            Vector3 pos, Vector3 size, Vector3 euler)
        {
            var go = new GameObject(name); // no CreatePrimitive: no collider to strip
            var mesh = Resources.GetBuiltinResource<Mesh>(meshName + ".fbx");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = EnemyWeaponBuilder.MarkMaterial; // P8-05: a saved URP material (was none = magenta in edit mode; runtime swaps to SharedUnlit)
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            go.transform.SetPositionAndRotation(
                new Vector3(b.center.x + pos.x, boneName == null ? pos.y : b.min.y + pos.y * b.size.y, b.center.z + pos.z),
                Quaternion.Euler(euler));
            go.transform.localScale = new Vector3(size.x / mesh.bounds.size.x, size.y / mesh.bounds.size.y, size.z / mesh.bounds.size.z); // no parent yet
            var bone = boneName != null ? SettingsPanelBuilder.FindChildByName(root.transform, boneName) : null;
            go.transform.SetParent(bone != null ? bone : root.transform, true);
            return mr;
        }

        private static Transform FindDeepPrefix(Transform t, string prefix)
        {
            if (t.name.StartsWith(prefix)) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var found = FindDeepPrefix(t.GetChild(i), prefix);
                if (found != null) return found;
            }
            return null;
        }

    }
}
