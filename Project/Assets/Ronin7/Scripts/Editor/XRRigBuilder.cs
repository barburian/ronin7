using System.Collections.Generic;
using Ronin7.Audio;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
using Ronin7.Flow;
using Ronin7.Player;
using Ronin7.World;
using Ronin7.World.Story;
using Ronin7.Editor.Art;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;
// Disambiguate from UnityEditor.SettingsService (the Editor namespace defines a type of the same name).
using SettingsService = Ronin7.Audio.SettingsService;

namespace Ronin7.EditorTools
{
    /// <summary>
    /// One-click construction of the player XR rig and a Phase 0 smoke-test scene so the
    /// human's only Editor chore is enabling OpenXR in Project Settings and pressing Play.
    /// Everything here is data-wired against Assets/Ronin7/Settings/Ronin7Input.inputactions.
    /// </summary>
    public static partial class XRRigBuilder
    {
        private const string InputAssetPath = "Assets/Ronin7/Settings/Ronin7Input.inputactions";
        private const string PrefabFolder = "Assets/Ronin7/Prefabs";
        private const string PrefabPath = PrefabFolder + "/XR Rig.prefab";
        private const string SceneFolder = "Assets/Ronin7/Scenes";
        private const string BootScenePath = SceneFolder + "/Phase6_Boot.unity";
        private const string OnFootSceneName = "Phase4_Zone";
        private const string DataFolder = "Assets/Ronin7/Data";
        private const string WeaponPath = DataFolder + "/Katana.asset";
        private const string EnemyDefPath = DataFolder + "/Bandit.asset";
        private const string MaterialFolder = "Assets/Ronin7/Art/Materials";
        private const string SpaceSkyboxPath = MaterialFolder + "/SpaceBlackSkybox.mat";
        private const string NeonSkyboxPath = MaterialFolder + "/SpaceNeonNebulaSkybox.mat";

        // Art prefab paths — Agents 1, 3, 4, 5, 6 own the actual prefabs at these paths.
        private const string EnemyFootPrefabPath = "Assets/Ronin7/Prefabs/Art/EnemyFoot.prefab";
        private const string HandLeftPrefabPath = "Assets/Ronin7/Prefabs/Art/Hand_L.prefab";
        private const string HandRightPrefabPath = "Assets/Ronin7/Prefabs/Art/Hand_R.prefab";
        private const string SwordPrefabPath = "Assets/Ronin7/Prefabs/Art/Sword_Katana.prefab";

        [MenuItem("Tools/Space Samurai/Build Phase 6 Boot Scene", priority = 6)]
        public static void BuildBootScene()
        {
            if (!TryLoadInputRefs(out var refs)) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Persistent managers on a "Game" root. GameFlowManager + GameState survive scene
            //    loads (DontDestroyOnLoad) so the menu is the only place we hard-configure scene names.
            var gameGo = new GameObject("Game");

            var gs = gameGo.AddComponent<GameState>();
            var gsSo = new SerializedObject(gs);
            var sm = gsSo.FindProperty("startMode");
            if (sm != null) sm.enumValueIndex = (int)GameMode.Boot;
            gsSo.ApplyModifiedPropertiesWithoutUndo();

            var flow = gameGo.AddComponent<GameFlowManager>();
            var flowSo = new SerializedObject(flow);
            // The menu does NOT auto-load anything — buttons drive the transitions instead.
            var loadOnStartProp = flowSo.FindProperty("loadFlightOnStart");
            if (loadOnStartProp != null) loadOnStartProp.boolValue = false;
            var bootProp = flowSo.FindProperty("bootScene");
            if (bootProp != null) bootProp.stringValue = "";
            var onFootProp = flowSo.FindProperty("onFootScene");
            if (onFootProp != null) onFootProp.stringValue = OnFootSceneName;
            var mainMenuProp = flowSo.FindProperty("mainMenuScene");
            if (mainMenuProp != null) mainMenuProp.stringValue = System.IO.Path.GetFileNameWithoutExtension(BootScenePath);
            // Persistent session hub: Start launches into the Chapter 1 hub (Phase 4 wiring). The
            // GameFlowManager is DontDestroyOnLoad, so this one value governs StartCampaign/StartNewGame
            // for the whole session.
            var shipHubProp = flowSo.FindProperty("shipHubScene");
            if (shipHubProp != null) shipHubProp.stringValue = Ch1HubSceneName;
            flowSo.ApplyModifiedPropertiesWithoutUndo();

            // Persistent audio. Auto-wire any clips sitting in Assets/Ronin7/Audio by name so a
            // fresh build comes with sound already assigned (rebuilds are what null the refs); fields
            // with no matching file just stay silent. Re-runnable via Tools/Space Samurai/Audio.
            var audio = gameGo.AddComponent<AudioDirector>();
            var (audioAssigned, _) = AudioClipWiring.Wire(audio);
            Debug.Log($"[Space Samurai] Auto-wired {audioAssigned} audio clip(s) onto the AudioDirector.");
            Ronin7.Editor.RunAudioBuilder.Wire(audio); // P6-01: run music, cues, mixer and groups (no-op for any asset not yet generated)

            // Persistent settings owner (loads PlayerPrefs, re-applies per scene) and the Quest
            // perf/quality scaffolding. Both no-op gracefully before assets/devices are present.
            gameGo.AddComponent<SettingsService>();
            gameGo.AddComponent<QualityBootstrap>();
            gameGo.AddComponent<GraphicsDirector>(); // resolves the graphics tier (bloom + particle/light gating)
            gameGo.AddComponent<Ronin7.Audio.Vfx.CombatVfxController>(); // pooled combat particle VFX (event-driven)

            // 2. Lighting — the menu is the first thing the player sees, so it needs to be lit.
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // 3. Seated rig — no locomotion (the menu is a single fixed pose).
            BuildRig(refs, addLocomotion: false, farClip: 300f);

            // 4. XR UI plumbing — interaction manager + event system with XRUIInputModule.
            if (Object.FindAnyObjectByType<XRInteractionManager>() == null)
                new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();
            EnsureXRUIEventSystemMenu();

            // 5. Worldspace menu canvas with three buttons.
            var canvasGo = new GameObject("Main Menu Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasGo.AddComponent<TrackedDeviceGraphicRaycaster>(); // makes the canvas hittable by XR rays

            var canvasRt = canvas.GetComponent<RectTransform>();
            canvasRt.sizeDelta = new Vector2(600f, 700f);
            canvasRt.localScale = Vector3.one * 0.001f; // 1px = 1mm → 0.6m wide
            canvasRt.position = new Vector3(0f, 1.2f, 1.0f);

            var bg = canvasGo.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.09f, 0.85f);

            // Title — anchored near the top of the canvas.
            var title = MenuNewText(canvasRt, "RONIN 7", new Vector2(0f, 270f),
                new Vector2(560f, 70f), 44, TextAnchor.MiddleCenter);
            title.fontStyle = FontStyle.Bold;

            // Stacked buttons. ~110 px vertical spacing keeps the action methods on the
            // controller (no fragile per-button wiring beyond the onClick listener).
            var controller = canvasGo.AddComponent<MainMenuController>();
            var recalBtn = MenuMakeButton(canvasRt, "RECALIBRATE HEIGHT", new Vector2(0f, -90f));
            var exitBtn = MenuMakeButton(canvasRt, "EXIT GAME", new Vector2(0f, -200f));

            // Persistent listeners — survive serialization so the buttons actually work at runtime.
            UnityEventTools.AddPersistentListener(recalBtn.onClick,
                new UnityEngine.Events.UnityAction(controller.OnRecalibrateClicked));
            UnityEventTools.AddPersistentListener(exitBtn.onClick,
                new UnityEngine.Events.UnityAction(controller.OnExitGameClicked));

            // 6. Right-hand ray interactor on the rig we just built (UI Press = Right Hand/Select).
            WireRightHandRayInteractorMenu();

            // 6.5. Sci-fi dressing around the boot zone (skybox, glowing RONIN 7 backdrop, props).
            BuildBootDressing();

            // 7. Save the scene and register every scene the flow can swap into.
            EnsureFolder(SceneFolder);
            // Re-bake input action refs before saving (rebuilds null them — see RewireOpenScene).
            RewireOpenScene();
            EditorSceneManager.SaveScene(scene, BootScenePath);
            EnsureScenesInBuild(BootScenePath);

            Debug.Log($"[Space Samurai] Phase 6 main menu built at {BootScenePath} (rig + worldspace " +
                      $"canvas with Start/Continue/Recalibrate/Exit buttons + sci-fi boot-zone dressing). " +
                      "VERIFY in the Inspector: the Right Hand's XR Ray Interactor → UI Press Input → " +
                      "Input Action Reference Performed is set to 'Right Hand/Select' (rebuilds can re-null it). " +
                      "Menu ambience: AudioDirector plays its menuAmbience bed until a run node sets a sector bed (P6-01).");
        }

        // ---- Main-menu helpers. Duplicated from SettingsPanelBuilder per the karpathy guideline:
        // those helpers are `private static` over there and not worth a new shared file for a single
        // sibling caller. Prefixed `Menu*` to keep intent and namespace local. ----

        private static void EnsureXRUIEventSystemMenu()
        {
            var es = Object.FindAnyObjectByType<EventSystem>();
            if (es == null) es = new GameObject("EventSystem").AddComponent<EventSystem>();
            if (es.GetComponent<XRUIInputModule>() == null)
            {
                var legacy = es.GetComponent<StandaloneInputModule>();
                if (legacy != null) Object.DestroyImmediate(legacy);
                es.gameObject.AddComponent<XRUIInputModule>();
            }
        }

        private static Button MenuMakeButton(RectTransform parent, string label, Vector2 anchoredPos)
        {
            var go = new GameObject(label, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            MenuAnchor(rt, anchoredPos, new Vector2(480f, 80f));
            var img = go.AddComponent<Image>();
            img.color = new Color(0.15f, 0.18f, 0.25f, 1f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = img;

            // Label stretched to the button's full rect so the text never drifts when the parent resizes.
            var labelGo = new GameObject("Label", typeof(RectTransform));
            var labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.SetParent(rt, false);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = Vector2.zero;
            labelRt.offsetMax = Vector2.zero;
            var text = labelGo.AddComponent<Text>();
            text.text = label;
            text.font = MenuLegacyFont();
            text.fontSize = 28;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            return button;
        }

        private static Text MenuNewText(RectTransform parent, string text, Vector2 pos, Vector2 size,
            int fontSize, TextAnchor anchor)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            MenuAnchor(rt, pos, size);
            var t = go.AddComponent<Text>();
            t.text = text;
            t.font = MenuLegacyFont();
            t.fontSize = fontSize;
            t.color = Color.white;
            t.alignment = anchor;
            return t;
        }

        private static void MenuAnchor(RectTransform rt, Vector2 anchoredPos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        private static Font MenuLegacyFont()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            return font;
        }

        // ---- Boot-zone sci-fi dressing. Primitives + scene-embedded materials only (no new assets);
        // HDR emissive colors ride the global techno-noir bloom grade (NeonPostFx, threshold 0.9). ----

        private static void BuildBootDressing()
        {
            // The menu floats in open space: nebula skybox + dark cool ambient.
            // P5-06: the AI nebula cubemap (Tools/Space Samurai/Art/Build Skies) when it exists.
            var skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Ronin7/Art/Sky/Sky_BootNebula.mat")
                         ?? AssetDatabase.LoadAssetAtPath<Material>(NeonSkyboxPath)
                         ?? AssetDatabase.LoadAssetAtPath<Material>(SpaceSkyboxPath);
            if (skybox != null) RenderSettings.skybox = skybox;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.11f, 0.16f);

            var root = new GameObject("Boot Zone Dressing");
            var cyan = new Color(0.35f, 0.9f, 1f);

            // Big glowing "RONIN 7" backdrop behind and above the menu canvas. TMP 3D text: 1 font
            // point ≈ 0.1 m, so size 22 → ~2.2 m tall letters at 10 m. HDR face color drives bloom.
            var titleGo = new GameObject("Ronin7 Backdrop Title");
            titleGo.transform.SetParent(root.transform, false);
            titleGo.transform.position = new Vector3(0f, 3.4f, 10f);
            var tmp = titleGo.AddComponent<TMPro.TextMeshPro>();
            tmp.text = "RONIN 7";
            tmp.fontSize = 22;
            tmp.fontStyle = TMPro.FontStyles.Bold;
            tmp.characterSpacing = 8f;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(40f, 8f); // wide enough that nothing wraps
            tmp.color = Color.white;
            var titleMat = new Material(tmp.fontSharedMaterial);
            // 1.6× keeps a visibly cyan core while still clearing the 0.9 bloom threshold for glow.
            titleMat.SetColor("_FaceColor", cyan * 1.6f);
            tmp.fontSharedMaterial = titleMat;

            // Starfield: a static shell of soft dots well outside the boot zone.
            var starsGo = new GameObject("Starfield");
            starsGo.transform.SetParent(root.transform, false);
            var stars = starsGo.AddComponent<ParticleSystem>();
            var main = stars.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = 1000f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(0.7f, 0.85f, 1f));
            main.maxParticles = 800;
            var emission = stars.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 800) });
            var shape = stars.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 60f;
            shape.radiusThickness = 0.15f; // shell, not volume — keeps dots off the boot zone
            var starsRenderer = starsGo.GetComponent<ParticleSystemRenderer>();
            var starMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            var starTex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (starTex != null) starMat.SetTexture("_BaseMap", starTex);
            starsRenderer.material = starMat;

            // Distant planet on the horizon — the directional light gives it a crescent.
            var planet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            planet.name = "Distant Planet";
            planet.transform.SetParent(root.transform, false);
            planet.transform.position = new Vector3(26f, 11f, 55f); // clear of the backdrop title
            planet.transform.localScale = Vector3.one * 18f;
            planet.GetComponent<Renderer>().sharedMaterial =
                MenuDressingMat(new Color(0.16f, 0.22f, 0.34f), Color.black);
            Object.DestroyImmediate(planet.GetComponent<Collider>());

            // Boot deck: dark landing disc under the player with a neon rim.
            var deck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            deck.name = "Boot Deck";
            deck.transform.SetParent(root.transform, false);
            deck.transform.position = new Vector3(0f, -0.06f, 0f);
            deck.transform.localScale = new Vector3(7f, 0.05f, 7f);
            deck.GetComponent<Renderer>().sharedMaterial =
                MenuDressingMat(new Color(0.10f, 0.11f, 0.14f), Color.black);
            Object.DestroyImmediate(deck.GetComponent<Collider>());

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "Deck Rim";
            rim.transform.SetParent(root.transform, false);
            rim.transform.position = new Vector3(0f, -0.09f, 0f);
            rim.transform.localScale = new Vector3(7.4f, 0.02f, 7.4f);
            rim.GetComponent<Renderer>().sharedMaterial =
                MenuDressingMat(Color.black, cyan * 2.5f);
            Object.DestroyImmediate(rim.GetComponent<Collider>());

            // Four pillars flanking the boot zone, each with an emissive strip on the inner face.
            var pillarMat = MenuDressingMat(new Color(0.13f, 0.14f, 0.18f), Color.black);
            var stripMat = MenuDressingMat(Color.black, cyan * 2.2f);
            Vector3[] pillarPos =
            {
                new Vector3(-3f, 1.2f, 3f), new Vector3(3f, 1.2f, 3f),
                new Vector3(-3f, 1.2f, -2f), new Vector3(3f, 1.2f, -2f),
            };
            foreach (var pos in pillarPos)
            {
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = "Pillar";
                pillar.transform.SetParent(root.transform, false);
                pillar.transform.position = pos;
                pillar.transform.localScale = new Vector3(0.35f, 2.4f, 0.35f);
                pillar.GetComponent<Renderer>().sharedMaterial = pillarMat;
                Object.DestroyImmediate(pillar.GetComponent<Collider>());

                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = "Pillar Strip";
                strip.transform.SetParent(root.transform, false);
                // Strip sits just proud of the pillar face that looks at the player.
                var inward = new Vector3(-Mathf.Sign(pos.x), 0f, 0f);
                strip.transform.position = pos + inward * 0.19f;
                strip.transform.localScale = new Vector3(0.06f, 2.0f, 0.08f);
                strip.GetComponent<Renderer>().sharedMaterial = stripMat;
                Object.DestroyImmediate(strip.GetComponent<Collider>());
            }

            // Slow-rotating holographic ring of data motes around the boot zone (reuses the
            // ship-select turntable spinner).
            var holoRing = new GameObject("Holo Ring");
            holoRing.transform.SetParent(root.transform, false);
            holoRing.transform.position = new Vector3(0f, 0.05f, 0f);
            holoRing.AddComponent<TurntableRotator>();
            var moteMat = MenuDressingMat(Color.black, cyan * 2f);
            const int motes = 12;
            for (int i = 0; i < motes; i++)
            {
                float angle = i * Mathf.PI * 2f / motes;
                var mote = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mote.name = "Mote";
                mote.transform.SetParent(holoRing.transform, false);
                mote.transform.localPosition = new Vector3(Mathf.Sin(angle) * 2.6f,
                    i % 2 == 0 ? 0.05f : 0.4f, Mathf.Cos(angle) * 2.6f);
                mote.transform.localScale = Vector3.one * 0.06f;
                mote.GetComponent<Renderer>().sharedMaterial = moteMat;
                Object.DestroyImmediate(mote.GetComponent<Collider>());
            }

            // P5-08: Program-kit dressing over these primitives (disabled, not deleted), holo map table, loadout rack,
            // embedded materials -> Art/Materials/Boot, Boot_Lighting. Bake: Tools/Space Samurai/Art/Dress And Bake Boot Menu.
            BootDressingBuilder.Apply(EditorSceneManager.GetActiveScene());
        }

        /// <summary>URP Lit material (scene-embedded, not an asset). Pass a non-black emission for glow.</summary>
        private static Material MenuDressingMat(Color baseColor, Color emission)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", baseColor);
            if (emission.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
            }
            return m;
        }

        /// <summary>Find the rig's right hand and add an XRRayInteractor wired to fire UI on
        /// Right Hand/Activate (the trigger). NOT Select: that action is the grip, which Grabber
        /// already holds down for the whole time the katana is in hand — leaving no press edge for
        /// the UI, so world-space buttons (the roguelike boon offer, settings panels) can only be
        /// clicked by letting go of the sword.</summary>
        private static void WireRightHandRayInteractorMenu()
        {
            var origin = Object.FindAnyObjectByType<XROrigin>();
            if (origin == null)
            {
                Debug.LogWarning("[Space Samurai] Main menu: no XR Origin found; skipped UI ray interactor.");
                return;
            }
            var hand = MenuFindChildByName(origin.transform, "Right Hand Controller");
            if (hand == null)
            {
                Debug.LogWarning("[Space Samurai] Main menu: 'Right Hand Controller' not found under XR Origin; " +
                                 "skipped UI ray interactor.");
                return;
            }
            if (hand.GetComponent<XRRayInteractor>() != null) return;

            var interactor = hand.gameObject.AddComponent<XRRayInteractor>();
            // MUST be "Select" (grip), not "Activate" (trigger). Nothing enables 'Right Hand/Activate'
            // at runtime — OverdriveController/MirrorSummonController are the only components that
            // enable it and both self-gate on AbilityAccess.Has — so a UI Press bound to Activate is a
            // permanently DISABLED action: the ray hovers the panel, the controller reports the button
            // as physically pressed, and the action never fires. That is the "I pressed every button
            // and nothing happened" boon-panel failure. 'Right Hand/Select' is enabled by Grabber and
            // is what the working Phase6_Boot menu uses (and what this builder's own end-of-build
            // verification note already told us to check for).
            var pressRef = MenuLoadActionRef("Right Hand", "Select");
            var so = new SerializedObject(interactor);
            if (pressRef != null)
            {
                var prop = so.FindProperty("m_UIPressInput.m_InputActionReferencePerformed");
                if (prop != null) prop.objectReferenceValue = pressRef;
            }
            // Force XRI to read XRInputButtonReader fields (UIPressInput) rather than the legacy XR
            // Controller component. In Auto mode without a controller, some XRI 3.x builds fall back
            // to default-input which ignores our UIPressInput → buttons hover but never click.
            var compatProp = so.FindProperty("m_InputCompatibilityMode");
            if (compatProp != null) compatProp.intValue = 2; // NewerOnly
            so.ApplyModifiedPropertiesWithoutUndo();
            EnsureRayLineVisual(hand.gameObject);
        }

        /// <summary>
        /// Adds a LineRenderer + XRInteractorLineVisual to the given XR Ray Interactor's GameObject so
        /// the player can SEE where they're pointing. Without this the ray is invisible and aiming at a
        /// worldspace UI button is guesswork. Idempotent.
        /// </summary>
        private static void EnsureRayLineVisual(GameObject handGo)
        {
            var line = handGo.GetComponent<LineRenderer>();
            if (line == null)
            {
                line = handGo.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.widthMultiplier = 0.005f; // ~5mm thick laser
                line.positionCount = 2;
                line.material = new Material(Shader.Find("Sprites/Default"));
                line.startColor = new Color(0.4f, 0.8f, 1f, 0.9f);
                line.endColor = new Color(0.4f, 0.8f, 1f, 0.2f);
            }
            if (handGo.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals.XRInteractorLineVisual>() == null)
            {
                var visual = handGo.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals.XRInteractorLineVisual>();
                visual.lineLength = 5f;
                visual.lineWidth = 0.005f;
            }
            var vis = handGo.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals.XRInteractorLineVisual>();
            // Default invalid (no UI hit) gradient is red; use the same soft cyan as the valid ray.
            var cyan = new Gradient();
            cyan.SetKeys(new[] { new GradientColorKey(new Color(0.4f, 0.8f, 1f), 0f) },
                         new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.2f, 1f) });
            vis.invalidColorGradient = cyan;
            // BUG-45: laser only while the sword is not held.
            if (handGo.GetComponent<UiRayVisibility>() == null) handGo.AddComponent<UiRayVisibility>();
        }

        /// <summary>BUG-45: add <see cref="UiRayVisibility"/> (+ cyan invalid gradient) to the existing
        /// UI rays in RunArena and Phase6_Boot without rebuilding either scene. Idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch UI Ray Visibility (additive)", priority = 511)]
        public static void PatchUiRayVisibility()
        {
            foreach (var path in new[] { SceneFolder + "/RunArena.unity", SceneFolder + "/Phase6_Boot.unity" })
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = 0;
                foreach (var ray in Object.FindObjectsByType<XRRayInteractor>(FindObjectsInactive.Include))
                {
                    if (ray.GetComponent<LineRenderer>() == null) continue;
                    EnsureRayLineVisual(ray.gameObject);
                    n++;
                }
                Debug.Log($"[UiRay] {scene.name}: patched {n} ray(s).");
                if (n > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
            }
        }

        private static Transform MenuFindChildByName(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                var found = MenuFindChildByName(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private static InputActionReference MenuLoadActionRef(string map, string action)
        {
            var assetRefs = AssetDatabase.LoadAllAssetRepresentationsAtPath(InputAssetPath);
            if (assetRefs == null) return null;
            foreach (var o in assetRefs)
            {
                if (o is InputActionReference r && r.action != null && r.action.actionMap != null
                    && r.action.actionMap.name == map && r.action.name == action)
                    return r;
            }
            Debug.LogWarning($"[Space Samurai] Main menu: input action {map}/{action} not found for the UI ray interactor.");
            return null;
        }

        private static EnemyDefinition EnsureEnemyDefinition()
        {
            var existing = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(EnemyDefPath);
            if (existing != null) return existing;

            EnsureFolder(DataFolder);
            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            AssetDatabase.CreateAsset(def, EnemyDefPath);
            AssetDatabase.SaveAssets();
            return def;
        }

        /// <summary>Builds a melee enemy (capsule body + overhead-chop weapon) and returns it.</summary>
        private static Enemy BuildEnemy(Vector3 position, Health playerHealth, EnemyDefinition def)
        {
            var root = new GameObject("Enemy");
            root.transform.position = position;
            root.AddComponent<Health>();

            // Try Agent 3's prefab body first; on miss, fall back to the greybox capsule.
            System.Func<GameObject> bodyGreybox = () =>
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = "Body";
                go.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                go.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
                return go;
            };
            var bodyGo = ArtPrefabRegistry.TryInstantiateOrFallback(EnemyFootPrefabPath, bodyGreybox, root.transform);
            var bodyRenderer = bodyGo.GetComponent<Renderer>();

            var armR = bodyGo.transform.Find("ArmR");
            var bladeTip = bodyGo.transform.Find("ArmR/Sword/Blade/BladeTip");
            if (armR == null || bladeTip == null)
            {
                var armRGo = new GameObject("ArmR");
                armRGo.transform.SetParent(bodyGo.transform, false);
                armRGo.transform.localPosition = new Vector3(0.28f, 0.95f, 0f);
                var swordGo = new GameObject("Sword");
                swordGo.transform.SetParent(armRGo.transform, false);
                var bladeGo = new GameObject("Blade");
                bladeGo.transform.SetParent(swordGo.transform, false);
                var bladeTipGo = new GameObject("BladeTip");
                bladeTipGo.transform.SetParent(bladeGo.transform, false);
                bladeTipGo.transform.localPosition = new Vector3(0f, 0f, 0.5f);
                armR = armRGo.transform;
                bladeTip = bladeTipGo.transform;
            }

            var enemy = root.AddComponent<Enemy>();
            var so = new SerializedObject(enemy);
            SetObjectRef(so, "definition", def);
            SetObjectRef(so, "weapon", armR);
            SetObjectRef(so, "bladeTip", bladeTip);
            SetObjectRef(so, "bodyRenderer", bodyRenderer);
            SetObjectRef(so, "target", playerHealth);
            so.ApplyModifiedPropertiesWithoutUndo();
            return enemy;
        }

        /// <summary>
        /// Edit-mode-safe tint: reuses one material per (base material, colour) pair via a static
        /// cache instead of cloning a brand-new material per renderer. Cloning per-renderer used to
        /// embed 50-164 unique materials in a single chapter scene and defeat the SRP batcher on
        /// Quest; identical shared materials batch, so keying the cache on the exact colour keeps
        /// the perf win while still giving every distinct tint its own material. Safe: none of the
        /// callers (BuildWall/BuildFloorCeiling/BuildProp/BuildSlidingDoor/etc.) mutate a renderer's
        /// sharedMaterial at runtime — audited, no hits outside this builder file.
        /// </summary>
        private static readonly Dictionary<(Material baseMat, Color32 color), Material> TintCache =
            new Dictionary<(Material, Color32), Material>();

        private static void TintShared(Renderer r, Color color)
        {
            if (r == null || r.sharedMaterial == null) return;
            var baseMat = r.sharedMaterial;
            var key = (baseMat, (Color32)color);
            if (!TintCache.TryGetValue(key, out var mat) || mat == null)
            {
                mat = new Material(baseMat) { name = baseMat.name + "_Tint" };
                // SamuraiToon exposes _BaseColor; legacy/Standard materials use _Color. Set whichever exists.
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.color = color;
                TintCache[key] = mat;
            }
            r.sharedMaterial = mat;
        }

        private static void SetObjectRefList(SerializedObject so, string property, List<Object> values)
        {
            var prop = so.FindProperty(property);
            if (prop == null) return;
            prop.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static WeaponDefinition EnsureWeaponDefinition()
        {
            var existing = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(WeaponPath);
            if (existing != null) return existing;

            EnsureFolder(DataFolder);
            var def = ScriptableObject.CreateInstance<WeaponDefinition>();
            AssetDatabase.CreateAsset(def, WeaponPath);
            AssetDatabase.SaveAssets();
            return def;
        }

        /// <summary>A grabbable katana built from primitives, blade pointing along +Z.</summary>
        private static void BuildSword(Vector3 position, WeaponDefinition weapon)
            => BuildSword(position, Quaternion.Euler(-90f, 0f, 0f), weapon, null);

        /// <summary>
        /// Builds the grabbable katana. The gameplay hitbox (a <c>Blade</c> child carrying the trigger
        /// BoxCollider + <see cref="BladeDamager"/>) always comes from the greybox factory so combat is
        /// identical regardless of the visual. When <paramref name="visualPrefabPath"/> points at an
        /// existing prefab (e.g. <c>Echo</c>, Ronin's named blade), that mesh becomes the visual: the
        /// greybox renderers are disabled (their colliders/damager kept) and the prefab is fitted along
        /// the grip's local +Z. When it is null/missing, the original behaviour is preserved exactly
        /// (Sword_Katana.prefab if present, else the greybox visual).
        /// </summary>
        private static void BuildSword(Vector3 position, Quaternion rotation, WeaponDefinition weapon, string visualPrefabPath)
        {
            var root = new GameObject("Sword");
            root.transform.SetPositionAndRotation(position, rotation);

            var body = root.AddComponent<Rigidbody>();
            body.mass = 1f;
            body.isKinematic = true; // floats on the rack; becomes dynamic once thrown

            // Grip point in the middle of the handle.
            var attach = new GameObject("AttachPoint");
            attach.transform.SetParent(root.transform, false);
            attach.transform.localPosition = new Vector3(0f, 0f, 0.06f);

            // Full sword visual: handle, guard, and blade all live under a single wrapper so the
            // art-pass prefab can replace the entire grip/blade stack as one unit. Without this
            // the greybox Handle/Guard cubes would render alongside the art prefab's tsuka/tsuba.
            // Gameplay-critical: the Blade child carries the trigger BoxCollider + BladeDamager.
            System.Func<GameObject> swordGreybox = () =>
            {
                var wrapper = new GameObject("SwordVisual");

                AddVisual(wrapper.transform, "Handle", new Vector3(0f, 0f, 0.06f),
                    new Vector3(0.035f, 0.035f, 0.12f), PrimitiveType.Cube, removeCollider: true);
                AddVisual(wrapper.transform, "Guard", new Vector3(0f, 0f, 0.13f),
                    new Vector3(0.16f, 0.03f, 0.03f), PrimitiveType.Cube, removeCollider: true);

                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.name = "Blade";
                b.transform.SetParent(wrapper.transform, false);
                b.transform.localPosition = new Vector3(0f, 0f, 0.45f);
                b.transform.localScale = new Vector3(0.04f, 0.012f, 0.62f);
                b.GetComponent<BoxCollider>().isTrigger = true;
                b.AddComponent<BladeDamager>();
                return wrapper;
            };

            var namedVisual = string.IsNullOrEmpty(visualPrefabPath)
                ? null
                : AssetDatabase.LoadAssetAtPath<GameObject>(visualPrefabPath);
            if (namedVisual != null)
            {
                // Hitbox from the greybox (renderers off, collider + damager kept); mesh from the prefab.
                var greybox = swordGreybox();
                greybox.transform.SetParent(root.transform, false);
                foreach (var r in greybox.GetComponentsInChildren<Renderer>()) r.enabled = false;

                var visual = (GameObject)PrefabUtility.InstantiatePrefab(namedVisual, root.transform);
                visual.name = "BladeVisual";
                FitBladeVisual(visual.transform);
            }
            else
            {
                ArtPrefabRegistry.TryInstantiateOrFallback(SwordPrefabPath, swordGreybox, root.transform);
            }

            // Dedicated grab volume over the handle + guard. The Blade trigger starts ~0.19 m past the hilt
            // end, so a natural draw (hand closes on the handle) was >0.12 m from any collider and only a
            // left cross-draw reaching the blade could grab. Trigger only, NO BladeDamager: damage stays
            // exclusive to the Blade child (BladeDamager.TryHit needs a Health, which the sword never has).
            // Parented to the root, not the scaled visual, so RogueUpscaleSword's 1.35x does not affect it.
            var gripGo = new GameObject("GripCollider");
            gripGo.transform.SetParent(root.transform, false);
            var gripBox = gripGo.AddComponent<BoxCollider>();
            gripBox.isTrigger = true;
            gripBox.center = new Vector3(0f, 0f, 0.09f);   // spans z -0.02..0.20: hilt end through guard
            gripBox.size = new Vector3(0.08f, 0.08f, 0.22f);

            var grab = root.AddComponent<Grabbable>();
            var grabSo = new SerializedObject(grab);
            SetObjectRef(grabSo, "attachPoint", attach.transform);
            grabSo.ApplyModifiedPropertiesWithoutUndo();

            var sword = root.AddComponent<Sword>();
            sword.Definition = weapon;

            EnsureKatanaHolster(grab);
        }

        /// <summary>
        /// Orients a named blade mesh (e.g. Echo — a ~1 m katana modelled standing along +Y, centred on
        /// origin) into the sword grip convention: blade along the root's local +Z with the grip near the
        /// origin, so it lines up with the greybox Blade hitbox (z≈0.14–0.76). Rotating +90° about X maps
        /// the mesh's +Y up-axis onto +Z; shifting +0.5 m puts the grip end at the origin.
        /// </summary>
        private static void FitBladeVisual(Transform visual)
        {
            visual.localScale = Vector3.one;                 // Echo already imports ~1 m tall
            visual.localRotation = Quaternion.Euler(90f, 0f, 0f); // blade +Y -> grip +Z
            visual.localPosition = new Vector3(0f, 0f, 0.5f);     // grip end at origin, blade out to +Z
        }

        /// <summary>
        /// Wires a KatanaHolster on the scene's VRRig so the sword always returns to the player's
        /// hip when released. Safe to call repeatedly (rebuilds, rewires): reuses an existing
        /// holster/anchor and only fills in the references.
        /// </summary>
        private static void EnsureKatanaHolster(Grabbable swordGrabbable)
        {
            if (swordGrabbable == null) return;
            var vrRig = Object.FindAnyObjectByType<VRRig>(FindObjectsInactive.Include);
            if (vrRig == null) return;

            var hipAnchor = vrRig.transform.Find("HipAnchor");
            if (hipAnchor == null)
            {
                var anchorGo = new GameObject("HipAnchor");
                anchorGo.transform.SetParent(vrRig.transform, false);
                anchorGo.transform.localPosition = new Vector3(0.15f, 0.9f, 0.05f);
                hipAnchor = anchorGo.transform;
            }

            var holster = vrRig.GetComponent<KatanaHolster>();
            if (holster == null) holster = vrRig.gameObject.AddComponent<KatanaHolster>();

            var so = new SerializedObject(holster);
            SetObjectRef(so, "sword", swordGrabbable);
            SetObjectRef(so, "hipAnchor", hipAnchor);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(holster);
        }

        private static void AddVisual(Transform parent, string name, Vector3 localPos,
            Vector3 localScale, PrimitiveType type, bool removeCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (removeCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
        }

        /// <summary>Builds the XR Origin hierarchy in the active scene and returns the root.</summary>
        private static GameObject BuildRig(Object[] inputRefs, bool addLocomotion = true, float farClip = 6000f)
        {
            // Root / XR Origin
            var rootGo = new GameObject("XR Origin (Space Samurai)");
            var origin = rootGo.AddComponent<XROrigin>();

            // On-foot scenes get a CharacterController + locomotion. Seated flight omits both
            // entirely (no walking, no gravity/fall) so the rig is truly stationary.
            if (addLocomotion)
            {
                var characterController = rootGo.AddComponent<CharacterController>();
                characterController.radius = 0.25f;
                characterController.height = 1.6f;
                characterController.center = new Vector3(0f, 0.8f, 0f);
                characterController.skinWidth = 0.01f;

                // On-foot scenes share a layout convention: a thin front wall + floor lip at z=0 with
                // the room extending into +z. Spawning the rig at world origin straddles that wall, so
                // CharacterController depenetration shoves the player backward off the floor into the
                // void (the spawn-through-floor bug). Nudge on-foot rigs a short distance inside the
                // room so they spawn over solid floor and ZoneBounds captures a valid safe position.
                // Seated/space rigs pass addLocomotion=false and keep the origin.
                const float OnFootSpawnZ = 2f; // clear the z=0 front wall / floor lip
                rootGo.transform.position = new Vector3(0f, 0f, OnFootSpawnZ);
            }

            // Camera offset — OWNED BY XROrigin. In Floor tracking mode XROrigin forces this
            // object's local Y to 0 on every tracking-origin update (a recenter triggers one), so
            // it must NOT be used as the eye-height lever.
            var offsetGo = new GameObject("Camera Offset");
            offsetGo.transform.SetParent(rootGo.transform, false);

            // Eye Height — a transform WE own, between the XROrigin offset and the tracked head.
            // The camera and hands hang off it, so shifting its local Y raises/lowers the whole
            // viewpoint for eye-height calibration without XROrigin clobbering it.
            var eyeHeightGo = new GameObject("Eye Height");
            eyeHeightGo.transform.SetParent(offsetGo.transform, false);

            // Main camera
            var camGo = new GameObject("Main Camera");
            camGo.transform.SetParent(eyeHeightGo.transform, false);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.01f;
            // Space scene places the sun visual at 4000 units and planets/wormholes out to ~1360.
            // The default 1000 far clip clipped all of them away (only near enemies/asteroids and the
            // cockpit rendered → "empty black space"). 6000 covers the sun with margin; reversed-Z
            // depth on Quest keeps 0.01–6000 precise enough to avoid z-fighting.
            // P5-06: the roguelike boot + arena pass 300 m (sky is a skybox, vista sits at <= 250 m).
            cam.farClipPlane = farClip;
            // BUG-06: without this component (renderPostProcessing on) URP never draws the post stack.
            // GraphicsDirector still switches it per headset tier at runtime.
            var camData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camGo.AddComponent<AudioListener>();
            AddPoseDriver(camGo, inputRefs, "Head");

            origin.Camera = cam;
            origin.CameraFloorOffsetObject = offsetGo;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;

            // Hands
            var leftHand = CreateHand(eyeHeightGo.transform, "Left Hand Controller", inputRefs, "Left Hand", true);
            var rightHand = CreateHand(eyeHeightGo.transform, "Right Hand Controller", inputRefs, "Right Hand", false);

            // Locomotion (our own, Input-System-driven)
            if (addLocomotion)
            {
                var loco = rootGo.AddComponent<ContinuousLocomotion>();
                var locoSo = new SerializedObject(loco);
                SetObjectRef(locoSo, "cameraTransform", camGo.transform);
                SetObjectRef(locoSo, "moveAction", FindRef(inputRefs, "Left Hand", "Move"));
                SetObjectRef(locoSo, "turnAction", FindRef(inputRefs, "Right Hand", "Turn"));
                SetObjectRef(locoSo, "dashAction", FindRef(inputRefs, "Right Hand", "Dash"));
                SetObjectRef(locoSo, "runAction", FindRef(inputRefs, "Right Hand", "Run"));
                SetObjectRef(locoSo, "crouchAction", FindRef(inputRefs, "Left Hand", "Crouch"));
                SetObjectRef(locoSo, "recenterAction", FindRef(inputRefs, "Right Hand", "Recenter"));
                SetObjectRef(locoSo, "jumpAction", FindRef(inputRefs, "Left Hand", "Jump"));
                locoSo.ApplyModifiedPropertiesWithoutUndo();

                // Parkour: grip-based wall climbing (hands/grabbers self-resolve from VRRig).
                var climb = rootGo.AddComponent<WallClimbLocomotion>();
                var climbSo = new SerializedObject(climb);
                SetObjectRef(climbSo, "leftGripAction", FindRef(inputRefs, "Left Hand", "Select"));
                SetObjectRef(climbSo, "rightGripAction", FindRef(inputRefs, "Right Hand", "Select"));
                climbSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // VRRig references
            var rig = rootGo.AddComponent<VRRig>();
            rig.Origin = rootGo.transform;
            rig.EyeHeightRoot = eyeHeightGo.transform;
            rig.Head = camGo.transform;
            rig.LeftHand = leftHand.transform;
            rig.RightHand = rightHand.transform;

            // Player health so enemies can damage the samurai later.
            rootGo.AddComponent<Health>();

            return rootGo;
        }

        private static GameObject CreateHand(Transform parent, string name, Object[] refs, string map, bool isLeft)
        {
            var hand = new GameObject(name);
            hand.transform.SetParent(parent, false);
            AddPoseDriver(hand, refs, map);

            // Velocity tracking (throwing + sword swing speed) and grab interaction.
            var vel = hand.AddComponent<HandVelocityTracker>();
            var grabber = hand.AddComponent<Grabber>();
            var grabberSo = new SerializedObject(grabber);
            SetObjectRef(grabberSo, "gripAction", FindRef(refs, map, "Select"));
            var radiusProp = grabberSo.FindProperty("grabRadius");
            if (radiusProp != null) radiusProp.floatValue = 0.15f; // a little forgiveness on both hands
            SetObjectRef(grabberSo, "velocity", vel);
            var leftProp = grabberSo.FindProperty("leftHand");
            if (leftProp != null) leftProp.boolValue = isLeft;
            grabberSo.ApplyModifiedPropertiesWithoutUndo();

            // Visible placeholder for the controller until Agent 4's hand prefab lands. A small
            // sphere (palm) + a short "pointer" cube reads as a hand far better than a thin cube.
            System.Func<GameObject> handVisualGreybox = () =>
            {
                var wrapper = new GameObject("Visual");
                var vis = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                vis.name = "Palm";
                Object.DestroyImmediate(vis.GetComponent<Collider>());
                vis.transform.SetParent(wrapper.transform, false);
                vis.transform.localScale = Vector3.one * 0.05f;

                var fwd = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fwd.name = "Forward";
                Object.DestroyImmediate(fwd.GetComponent<Collider>());
                fwd.transform.SetParent(wrapper.transform, false);
                fwd.transform.localScale = new Vector3(0.012f, 0.012f, 0.08f);
                fwd.transform.localPosition = new Vector3(0f, 0f, 0.05f);
                return wrapper;
            };
            string handPath = isLeft ? HandLeftPrefabPath : HandRightPrefabPath;
            ArtPrefabRegistry.TryInstantiateOrFallback(handPath, handVisualGreybox, hand.transform);
            return hand;
        }

        private static void AddPoseDriver(GameObject go, Object[] refs, string map)
        {
            var follower = go.AddComponent<PoseFollower>();
            var so = new SerializedObject(follower);
            SetObjectRef(so, "positionAction", FindRef(refs, map, "Position"));
            SetObjectRef(so, "rotationAction", FindRef(refs, map, "Rotation"));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Loads the input-action sub-assets, force-importing first and verifying they are fully
        /// resolved. Without this, running a build right after a reimport/domain-reload can return
        /// InputActionReferences whose <c>.action</c> is still null; FindRef then matches nothing and
        /// every binding silently serializes as null (this is what broke Phase5_Flight head tracking).
        /// </summary>
        private static bool TryLoadInputRefs(out Object[] refs)
        {
            AssetDatabase.ImportAsset(InputAssetPath, ImportAssetOptions.ForceUpdate);
            refs = AssetDatabase.LoadAllAssetRepresentationsAtPath(InputAssetPath);

            // Require EVERY reference to resolve, not just one: a half-finished import (typical
            // right after a large reimport/domain reload) resolves the early sub-assets but not
            // the later ones, which slipped past the old any-one-resolved check and silently
            // serialized null bindings (e.g. Galaxy1's CockpitRecenter losing Right Hand/Recenter).
            if (!AllInputRefsResolved(refs, out string detail))
            {
                EditorUtility.DisplayDialog("Space Samurai",
                    "Input action references at:\n" + InputAssetPath +
                    "\n\nare missing or not finished importing (" + detail + "). Open the " +
                    ".inputactions asset once (or wait for the import to complete), then run " +
                    "this menu item again.", "OK");
                refs = null;
                return false;
            }
            return true;
        }

        private static bool AllInputRefsResolved(Object[] refs, out string detail)
        {
            int total = 0, unresolved = 0;
            if (refs != null)
            {
                foreach (var o in refs)
                {
                    if (o is InputActionReference r)
                    {
                        total++;
                        if (r.action == null || r.action.actionMap == null) unresolved++;
                    }
                }
            }
            detail = total == 0 ? "no references found" : $"{unresolved} of {total} unresolved";
            return total > 0 && unresolved == 0;
        }

        private static InputActionReference FindRef(Object[] refs, string map, string action)
        {
            foreach (var o in refs)
            {
                if (o is InputActionReference r && r.action != null && r.action.actionMap != null
                    && r.action.actionMap.name == map && r.action.name == action)
                    return r;
            }
            // Escalated from a warning: a missing binding produces a scene that looks built but is
            // silently broken, so make it loud enough to notice before the scene is saved.
            Debug.LogError($"[Space Samurai] Input action not found: {map}/{action}. " +
                           "Generated scene/prefab will have an unwired binding.");
            return null;
        }

        private static void SetObjectRef(SerializedObject so, string property, Object value)
        {
            var prop = so.FindProperty(property);
            if (prop != null) prop.objectReferenceValue = value;
        }

        /// <summary>
        /// Like <see cref="TryLoadInputRefs"/> but WITHOUT the ForceUpdate reimport. The reimport is what
        /// re-nulls every InputActionReference binding in the open scene (they reserialize as fileID: 0).
        /// Loading the already-imported sub-asset representations preserves their stable IDs, so assigning
        /// them and saving normally (Ctrl+S) keeps the bindings — exactly like hand-wiring in the Inspector.
        /// </summary>
        private static bool TryLoadInputRefsNoReimport(out Object[] refs)
        {
            refs = AssetDatabase.LoadAllAssetRepresentationsAtPath(InputAssetPath);

            // Same all-resolved requirement as TryLoadInputRefs: a partially-imported state must
            // abort instead of wiring some components and silently nulling the rest.
            if (!AllInputRefsResolved(refs, out string detail))
            {
                EditorUtility.DisplayDialog("Space Samurai",
                    "Input action references at:\n" + InputAssetPath +
                    "\n\nare missing or not finished importing (" + detail + "). Open the " +
                    ".inputactions asset once (or wait for the import to complete), then run " +
                    "this menu item again.", "OK");
                refs = null;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Infers which action map a PoseFollower belongs to from its GameObject: the camera is the head,
        /// otherwise the hand is read from "left"/"right" in the object's own name or any ancestor's name.
        /// Returns null (and logs) when it cannot decide, so FindRef isn't called with a bad map.
        /// </summary>
        private static string InferPoseMap(GameObject go)
        {
            if (go.GetComponent<Camera>() != null || go.CompareTag("MainCamera")) return "Head";

            for (var t = go.transform; t != null; t = t.parent)
            {
                string n = t.name.ToLowerInvariant();
                if (n.Contains("left")) return "Left Hand";
                if (n.Contains("right")) return "Right Hand";
            }

            Debug.LogError($"[Space Samurai] Could not infer pose map for '{go.name}' " +
                           "(not a camera, no left/right in its name or ancestors). Skipping its PoseFollower.");
            return null;
        }

        [MenuItem("Tools/Space Samurai/Rewire Input Actions (open scene)", priority = 20)]
        public static void RewireOpenScene()
        {
            if (!TryLoadInputRefsNoReimport(out var refs)) return;

            int components = 0;
            var objects = new HashSet<GameObject>();

            foreach (var follower in Object.FindObjectsByType<PoseFollower>(FindObjectsInactive.Include))
            {
                string map = InferPoseMap(follower.gameObject);
                if (map == null) continue;
                var so = new SerializedObject(follower);
                SetObjectRef(so, "positionAction", FindRef(refs, map, "Position"));
                SetObjectRef(so, "rotationAction", FindRef(refs, map, "Rotation"));
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(follower);
                components++;
                objects.Add(follower.gameObject);
            }

            foreach (var grabber in Object.FindObjectsByType<Grabber>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(grabber);
                string map = so.FindProperty("leftHand").boolValue ? "Left Hand" : "Right Hand";
                SetObjectRef(so, "gripAction", FindRef(refs, map, "Select"));
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(grabber);
                components++;
                objects.Add(grabber.gameObject);
            }

            foreach (var loco in Object.FindObjectsByType<ContinuousLocomotion>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(loco);
                SetObjectRef(so, "moveAction", FindRef(refs, "Left Hand", "Move"));
                SetObjectRef(so, "turnAction", FindRef(refs, "Right Hand", "Turn"));
                SetObjectRef(so, "dashAction", FindRef(refs, "Right Hand", "Dash"));
                SetObjectRef(so, "runAction", FindRef(refs, "Right Hand", "Run"));
                SetObjectRef(so, "crouchAction", FindRef(refs, "Left Hand", "Crouch"));
                SetObjectRef(so, "jumpAction", FindRef(refs, "Left Hand", "Jump"));
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(loco);
                components++;
                objects.Add(loco.gameObject);

                // Parkour retrofit: rigs built before wall climbing existed gain it here (the
                // rewire pass is the standing additive-patch mechanism for rig components).
                var climb = loco.GetComponent<WallClimbLocomotion>();
                if (climb == null) climb = loco.gameObject.AddComponent<WallClimbLocomotion>();
                var climbSo = new SerializedObject(climb);
                SetObjectRef(climbSo, "leftGripAction", FindRef(refs, "Left Hand", "Select"));
                SetObjectRef(climbSo, "rightGripAction", FindRef(refs, "Right Hand", "Select"));
                climbSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(climb);
                components++;
            }

            // Main-menu UI ray: the XRRayInteractor's UI Press action drives Button.onClick. If this
            // was null at build time (asset-import race), buttons feel "frozen" — no hover highlight
            // press, no clicks. Rewire it here, and ensure a visible LineRenderer so the player can
            // see where they're aiming (without the visual, hitting a button is guesswork).
            foreach (var interactor in Object.FindObjectsByType<XRRayInteractor>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(interactor);
                var prop = so.FindProperty("m_UIPressInput.m_InputActionReferencePerformed");
                if (prop != null)
                {
                    // Select (grip), not Activate (trigger) — 'Right Hand/Activate' is never enabled
                    // at runtime, so binding UI Press to it makes every press a no-op. See the long
                    // note in WireRightHandRayInteractorMenu.
                    prop.objectReferenceValue = FindRef(refs, "Right Hand", "Select");
                }
                // Force NewerOnly so XRI reads UIPressInput instead of the legacy XR Controller path.
                var compatProp = so.FindProperty("m_InputCompatibilityMode");
                if (compatProp != null) compatProp.intValue = 2;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(interactor);
                components++;
                objects.Add(interactor.gameObject);
                EnsureRayLineVisual(interactor.gameObject);
            }

            // Dialogue panels are built inactive (hidden until triggered), so the search must include
            // inactive objects or every advanceAction re-nulls silently on rebuild.
            foreach (var dialogue in Object.FindObjectsByType<DialoguePlayer>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(dialogue);
                SetObjectRef(so, "advanceAction", FindRef(refs, "Left Hand", "Talk"));
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(dialogue);
                components++;
                objects.Add(dialogue.gameObject);
            }

            foreach (var toggle in Object.FindObjectsByType<SettingsMenuToggle>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(toggle);
                SetObjectRef(so, "toggleAction", FindRef(refs, "Left Hand", "Menu"));
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(toggle);
                components++;
                objects.Add(toggle.gameObject);
            }

            // Weakpoint-sight (Ch7+ ability): its Hold-toggle InputActionReference is nulled by the same
            // asset-import race, so re-wire it here (WeakpointSight self-disables when locked, so this is
            // a no-op wire on scenes where the ability isn't unlocked yet — harmless).
            foreach (var weakpoint in Object.FindObjectsByType<WeakpointSight>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(weakpoint);
                SetObjectRef(so, "toggleAction", FindRef(refs, "Left Hand", "Toggle Weakpoint Sight"));
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(weakpoint);
                components++;
                objects.Add(weakpoint.gameObject);
            }

            // Overdrive (Ch9+ ability): same asset-import-race null-out as Toggle Weakpoint Sight above
            // (OverdriveController self-disables when locked, so this is a harmless no-op wire on scenes
            // where the ability isn't unlocked yet).
            foreach (var overdrive in Object.FindObjectsByType<OverdriveController>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(overdrive);
                SetObjectRef(so, "activateAction", FindRef(refs, "Right Hand", "Activate Overdrive"));
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(overdrive);
                components++;
                objects.Add(overdrive.gameObject);
            }

            // Phase-step (Ch10+ ability): same asset-import-race null-out as Toggle Weakpoint
            // Sight/Overdrive above (PhaseStepController self-disables when locked, so this is a
            // harmless no-op wire on scenes where the ability isn't unlocked yet — the Ch7 bug).
            foreach (var phaseStep in Object.FindObjectsByType<PhaseStepController>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(phaseStep);
                SetObjectRef(so, "activateAction", FindRef(refs, "Right Hand", "Phase Step"));
                SetObjectRef(so, "moveAction", FindRef(refs, "Left Hand", "Move")); // P4-04
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(phaseStep);
                components++;
                objects.Add(phaseStep.gameObject);
            }

            // Mirror (Ch12+ ability): same asset-import-race null-out as Toggle Weakpoint
            // Sight/Overdrive/Phase Step above (MirrorSummonController self-disables when locked, so
            // this is a harmless no-op wire on scenes where the ability isn't unlocked yet — the Ch7
            // bug).
            foreach (var mirror in Object.FindObjectsByType<MirrorSummonController>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(mirror);
                SetObjectRef(so, "activateAction", FindRef(refs, "Right Hand", "Summon Mirror"));
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(mirror);
                components++;
                objects.Add(mirror.gameObject);
            }

            // P4-03: Weapon/Off-hand Art dispatcher (additive: adds it to scenes built before the actions existed).
            foreach (var vrRig in Object.FindObjectsByType<VRRig>(FindObjectsInactive.Include))
            {
                EnsureSkills(vrRig.gameObject); // P4-04, additive
                EnsureBoonProcs(vrRig.gameObject); // P4-05, additive
                components++;
                objects.Add(vrRig.gameObject);
            }

            // Prompt advancers are built inactive like dialogue panels and share the Talk action.
            foreach (var prompt in Object.FindObjectsByType<PromptInputAdvancer>(FindObjectsInactive.Include))
            {
                var so = new SerializedObject(prompt);
                SetObjectRef(so, "advanceAction", FindRef(refs, "Left Hand", "Talk"));
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(prompt);
                components++;
                objects.Add(prompt.gameObject);
            }

            // Retrofit: older built scenes have a sword but no KatanaHolster, so a released sword
            // stayed wherever it was dropped. Wire the holster here so the sword always returns
            // to the player's hip without a full scene rebuild.
            // Skip when a holster already has its sword: FindAnyObjectByType<Sword> may now return the polearm.
            var existingHolster = Object.FindAnyObjectByType<KatanaHolster>(FindObjectsInactive.Include);
            var sceneSword = Object.FindAnyObjectByType<Sword>(FindObjectsInactive.Include);
            if (sceneSword != null && (existingHolster == null || existingHolster.Sword == null))
            {
                EnsureKatanaHolster(sceneSword.GetComponent<Grabbable>());
            }

            EditorSceneManager.MarkAllScenesDirty();
            Debug.Log($"[Space Samurai] Rewired {components} components across {objects.Count} objects — save the scene (Ctrl+S).");
        }

        /// <summary>
        /// Opens every scene under Assets/Ronin7/Scenes, runs <see cref="RewireOpenScene"/>, and
        /// saves — so a newly-added input action (e.g. Crouch) lands in already-built scenes without a
        /// full rebuild. Also a batchmode entry point (-executeMethod).
        /// </summary>
        [MenuItem("Tools/Space Samurai/Rewire Input Actions (all scenes)", priority = 21)]
        public static void RewireAllScenes()
        {
            string[] guids = AssetDatabase.FindAssets("t:SceneAsset", new[] { "Assets/Ronin7/Scenes" });
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                RewireOpenScene();
                EditorSceneManager.SaveOpenScenes();
                Debug.Log($"[Space Samurai] Rewired + saved {path}");
            }
        }

        /// <summary>
        /// Idempotently registers scenes in EditorBuildSettings so runtime LoadSceneAsync(name) works
        /// without the human hand-editing Build Profiles. Preserves existing entries and their enabled
        /// flags; appends only paths not already present (enabled).
        /// </summary>
        private static void EnsureScenesInBuild(params string[] scenePaths)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool changed = false;
            foreach (var path in scenePaths)
            {
                bool present = false;
                foreach (var s in scenes)
                {
                    if (s.path == path) { present = true; break; }
                }
                if (!present)
                {
                    scenes.Add(new EditorBuildSettingsScene(path, true));
                    changed = true;
                }
            }
            if (changed) EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = System.IO.Path.GetDirectoryName(folder).Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(folder);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
