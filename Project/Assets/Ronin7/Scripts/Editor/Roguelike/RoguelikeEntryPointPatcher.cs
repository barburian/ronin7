using Ronin7.Flow;
using Ronin7.Player;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Ronin7.EditorTools
{
    /// <summary>
    /// Adds the roguelike's ENTRY POINTS to the shipped scenes. Without this the mode is unreachable:
    /// <see cref="MainMenuController.OnStartRunClicked"/> existed but no button called it, so a player
    /// could never start a run.
    ///
    /// ADDITIVE, like <c>ChapterVoiceWirer</c>/<c>EnemyArtWirer</c>: opens each shipped scene and
    /// patches it in place. It never rebuilds them — the chapter/boot scenes carry hand-wired
    /// post-build work that a rebuild would wipe.
    ///
    /// Idempotent: re-running finds the existing button/launcher by name and leaves them alone.
    ///
    /// Lives in the <see cref="XRRigBuilder"/> partial so it can reuse that class's private
    /// <c>MenuMakeButton</c> helper and keep the new button visually identical to the existing four.
    /// </summary>
    public static partial class XRRigBuilder
    {
        private const string RogueBootScenePath = SceneFolder + "/Phase6_Boot.unity";
        private const string RogueRunButtonName = "Btn_EnterTheFracture";
        private const string RogueAbandonButtonName = "Btn_AbandonRun"; // legacy: removed by the patcher
        private const string RogueContinueRunButtonName = "Btn_ContinueRun";
        private const string RogueShrineButtonName = "Btn_Shrine";
        private const string RogueEchoesLabelName = "Txt_Echoes";
        private const string RogueSettingsButtonName = "Btn_Settings";

        [MenuItem("Tools/Space Samurai/Roguelike/Patch Entry Points (additive)", priority = 510)]
        public static void PatchRoguelikeEntryPoints()
        {
            RoguePatchBootMenu();
            RoguePatchRunArenaWristHud();
            RoguePatchRunArenaComfortRows();
            RoguePatchComfortOptionRows();
            RoguePatchAccessibility();
            RoguePatchRemoveSeatedRow();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Opens <paramref name="scenePath"/> and runs <paramref name="change"/>; marks dirty + saves only if it returns true.</summary>
        private static bool PatchScene(string scenePath, System.Func<bool> change)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            if (!change()) return false;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return true;
        }

        /// <summary>A15.15 (standing only): removes the shipped "Seated Play" row from the boot and RunArena settings
        /// panels and closes the gap in its column. Additive-safe and idempotent (no row = no change).</summary>
        public static void RoguePatchRemoveSeatedRow()
        {
            foreach (var path in new[] { RogueBootScenePath, RogueRunArenaScenePath })
            {
                PatchScene(path, () =>
                {
                    bool changed = false;
                    foreach (var panel in Object.FindObjectsByType<Ronin7.Audio.SettingsPanel>(FindObjectsInactive.Include))
                    {
                        var rt = panel.GetComponent<RectTransform>();
                        RectTransform seated = null;
                        foreach (RectTransform row in rt)
                            foreach (var t in row.GetComponentsInChildren<Text>(true))
                                if (t.text == "Seated Play") { seated = row; break; }
                        if (seated == null) continue;
                        Vector2 at = seated.anchoredPosition;
                        foreach (RectTransform row in rt) // rows below it in the same column move up one row
                            if (row != seated && Mathf.Abs(row.anchoredPosition.x - at.x) < 1f && row.anchoredPosition.y < at.y && row.name == "Row")
                                row.anchoredPosition += new Vector2(0f, 70f);
                        Object.DestroyImmediate(seated.gameObject);
                        changed = true;
                    }
                    if (!changed) { Debug.Log("[RogueEntry] No Seated row in " + path); return false; }
                    Debug.Log("[RogueEntry] Removed the Seated row from " + path);
                    return true;
                });
            }
        }

        /// <summary>Phase 0 step 1b-ii: removes the dead campaign UI from the shipped scenes — the boot menu's
        /// START NEW GAME / CONTINUE buttons and each settings panel's SAVE GAME section (title, three slots, status
        /// line) — and closes both gaps. Buttons are matched by their persistent onClick method, so it is exact.
        /// Additive-safe and idempotent (nothing left to remove = no change).</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Remove Campaign Buttons (Phase 0)", priority = 516)]
        public static void RoguePatchRemoveCampaignButtons()
        {
            foreach (var path in new[] { RogueBootScenePath, RogueRunArenaScenePath, TrainingScenePath })
            {
                PatchScene(path, () =>
                {
                    int removed = 0;
                    foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include))
                    {
                        if (!RogueHasCall(b, "OnStartCampaignClicked") && !RogueHasCall(b, "OnContinueClicked")) continue;
                        Debug.Log("[RogueEntry] Removing boot button " + b.name + " from " + path);
                        Object.DestroyImmediate(b.gameObject);
                        removed++;
                    }
                    var menu = Object.FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Include);
                    if (removed > 0 && menu != null) RogueStack(menu.GetComponent<RectTransform>(), "EXIT GAME", -230f); // into START NEW GAME's slot
                    foreach (var panel in Object.FindObjectsByType<Ronin7.Audio.SettingsPanel>(FindObjectsInactive.Include))
                        removed += RogueRemoveSaveSection(panel.GetComponent<RectTransform>(), path);
                    if (removed == 0) { Debug.Log("[RogueEntry] No campaign buttons in " + path); return false; }
                    Debug.Log("[RogueEntry] Removed " + removed + " campaign objects from " + path);
                    return true;
                });
            }
        }

        private static bool RogueHasCall(Button b, string method)
        {
            for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                if (b.onClick.GetPersistentMethodName(i) == method) return true;
            return false;
        }

        /// <summary>The section SettingsPanelBuilder used to lay out: "SAVE GAME" title at y, the three slot buttons
        /// at y-80 and an empty status line at y-160; the column below it then moves up its 220 px.</summary>
        private static int RogueRemoveSaveSection(RectTransform panelRt, string path)
        {
            RectTransform title = null;
            foreach (RectTransform c in panelRt)
            {
                var t = c.GetComponent<Text>();
                if (t != null && t.text == "SAVE GAME") { title = c; break; }
            }
            if (title == null) return 0;
            Vector2 at = title.anchoredPosition;
            var doomed = new System.Collections.Generic.List<GameObject> { title.gameObject };
            foreach (RectTransform c in panelRt)
            {
                var b = c.GetComponent<Button>();
                var t = c.GetComponent<Text>();
                if (b != null && RogueHasCall(b, "OnSaveSlotClicked")) doomed.Add(c.gameObject);
                else if (t != null && t.text == "" && Vector2.Distance(c.anchoredPosition, at + new Vector2(0f, -160f)) < 1f) doomed.Add(c.gameObject);
            }
            int lifted = 0;
            foreach (RectTransform c in panelRt)
                if (!doomed.Contains(c.gameObject) && Mathf.Abs(c.anchoredPosition.x - at.x) < 1f && c.anchoredPosition.y < at.y - 160f)
                { c.anchoredPosition += new Vector2(0f, 220f); lifted++; }
            foreach (var go in doomed) Object.DestroyImmediate(go);
            Debug.Log("[RogueEntry] Removed SAVE GAME section (" + doomed.Count + " objects, " + lifted + " lifted) from " + path);
            return doomed.Count;
        }

        /// <summary>N0-6: holster anchors onto a belt that follows the player's hips. Additive and idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Hip Belt In RunArena And Training (additive)")]
        public static void RoguePatchHipBelt()
        {
            foreach (var path in new[] { RogueRunArenaScenePath, SceneFolder + "/Training.unity" })
                PatchScene(path, () => EnsureHipBelt(Object.FindAnyObjectByType<VRRig>(FindObjectsInactive.Include).transform));
        }

        /// <summary>N0-8: the player's shield straps to the forearm. Additive and idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Forearm Shield In RunArena And Training (additive)")]
        public static void RoguePatchForearmShield()
        {
            foreach (var path in new[] { RogueRunArenaScenePath, SceneFolder + "/Training.unity" })
                PatchScene(path, () =>
                {
                    var shield = Object.FindAnyObjectByType<PolearmShieldGear>(FindObjectsInactive.Include).shield.gameObject;
                    if (shield.GetComponent<ForearmShield>() != null) return false;
                    shield.AddComponent<ForearmShield>();
                    return true;
                });
        }

        /// <summary>N5: both katanas and the polearm are held with the edge down instead of flat. Additive and idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Blade Edge Down In RunArena And Training (additive)")]
        public static void RoguePatchBladeEdge()
        {
            foreach (var path in new[] { RogueRunArenaScenePath, SceneFolder + "/Training.unity" })
                PatchScene(path, () =>
                {
                    bool changed = false;
                    foreach (var holster in Object.FindObjectsByType<KatanaHolster>(FindObjectsInactive.Include))
                        changed |= XRRigBuilder.TurnEdgeDown(holster.Sword.transform);
                    var pole = Object.FindAnyObjectByType<PolearmShieldGear>(FindObjectsInactive.Include).polearm.transform.Find("PolearmVisual");
                    if (Quaternion.Angle(pole.localRotation, WeaponMeshFit.EdgeDown) < 1f) return changed;
                    pole.localRotation = WeaponMeshFit.EdgeDown;
                    return true;
                });
        }

        /// <summary>P2-09: add the Left-Handed / Teleport rows to RunArena's shipped settings
        /// panel(s). Additive and idempotent (see <see cref="SettingsPanelBuilder.AddComfortRows"/>).</summary>
        private static void RoguePatchRunArenaComfortRows()
        {
            PatchScene(RogueRunArenaScenePath, () =>
            {
                bool changed = false;
                foreach (var panel in Object.FindObjectsByType<Ronin7.Audio.SettingsPanel>(FindObjectsInactive.Include))
                    changed |= SettingsPanelBuilder.AddComfortRows(panel);
                if (!changed)
                {
                    Debug.Log("[RogueEntry] RunArena comfort rows already present (or no panel) — left as-is.");
                    return false;
                }
                Debug.Log("[RogueEntry] Added Left-Handed / Teleport rows to RunArena's settings panel.");
                return true;
            });
        }

        /// <summary>P6-02: add the Haptics / Reduce Flashes / Slow-mo / Vignette rows to the boot and RunArena
        /// settings panels. Additive and idempotent (see <see cref="SettingsPanelBuilder.AddComfortOptionRows"/>).</summary>
        public static void RoguePatchComfortOptionRows()
        {
            foreach (var path in new[] { RogueBootScenePath, RogueRunArenaScenePath })
            {
                PatchScene(path, () =>
                {
                    bool changed = false;
                    foreach (var panel in Object.FindObjectsByType<Ronin7.Audio.SettingsPanel>(FindObjectsInactive.Include))
                        changed |= SettingsPanelBuilder.AddComfortOptionRows(panel);
                    if (!changed) { Debug.Log("[RogueEntry] Comfort option rows already present in " + path); return false; }
                    Debug.Log("[RogueEntry] Added P6-02 comfort option rows to " + path);
                    return true;
                });
            }
        }

        /// <summary>P6-03: second settings column (UI scale, assists, subtitles), UiScaleFollower on the wrist HUD and
        /// main menu, and a SubtitleDisplay, in Phase6_Boot and RunArena. Additive and idempotent.</summary>
        public static void RoguePatchAccessibility()
        {
            foreach (var path in new[] { RogueBootScenePath, RogueRunArenaScenePath })
            {
                PatchScene(path, () =>
                {
                    bool changed = false;
                    foreach (var panel in Object.FindObjectsByType<Ronin7.Audio.SettingsPanel>(FindObjectsInactive.Include))
                        changed |= SettingsPanelBuilder.AddAccessibilityColumn(panel);
                    foreach (var hud in Object.FindObjectsByType<Ronin7.Flow.RunHudPanel>(FindObjectsInactive.Include))
                        if (hud.GetComponent<Ronin7.Core.UiScaleFollower>() == null) { hud.gameObject.AddComponent<Ronin7.Core.UiScaleFollower>(); changed = true; }
                    foreach (var menu in Object.FindObjectsByType<Ronin7.Flow.MainMenuController>(FindObjectsInactive.Include))
                        if (menu.GetComponent<Ronin7.Core.UiScaleFollower>() == null) { menu.gameObject.AddComponent<Ronin7.Core.UiScaleFollower>(); changed = true; }
                    if (Object.FindAnyObjectByType<Ronin7.Flow.SubtitleDisplay>(FindObjectsInactive.Include) == null)
                    {
                        new GameObject("Subtitles").AddComponent<Ronin7.Flow.SubtitleDisplay>();
                        changed = true;
                    }
                    if (!changed) { Debug.Log("[RogueEntry] Accessibility already present in " + path); return false; }
                    Debug.Log("[RogueEntry] Added P6-03 accessibility to " + path);
                    return true;
                });
            }
        }

        /// <summary>Settings panel: slider fills stay inside their track and OFF toggles are visible. Additive and idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Settings Slider Fills + Toggles", priority = 517)]
        public static void RoguePatchSettingsLayout()
        {
            foreach (var path in new[] { RogueBootScenePath, RogueRunArenaScenePath, SceneFolder + "/Training.unity" })
            {
                PatchScene(path, () =>
                {
                    bool changed = false;
                    foreach (var panel in Object.FindObjectsByType<Ronin7.Audio.SettingsPanel>(FindObjectsInactive.Include))
                    {
                        foreach (var slider in panel.GetComponentsInChildren<Slider>(true))
                        {
                            if (slider.fillRect.sizeDelta == Vector2.zero) continue;
                            slider.fillRect.sizeDelta = Vector2.zero;
                            EditorUtility.SetDirty(slider.fillRect);
                            changed = true;
                        }
                        foreach (var toggle in panel.GetComponentsInChildren<Toggle>(true))
                        {
                            var box = toggle.targetGraphic;
                            if (box.color == SettingsPanelBuilder.ToggleBoxColor) continue;
                            box.color = SettingsPanelBuilder.ToggleBoxColor;
                            EditorUtility.SetDirty(box);
                            changed = true;
                        }
                    }
                    Debug.Log("[RogueEntry] Settings layout " + (changed ? "patched in " : "already fine in ") + path);
                    return changed;
                });
            }
        }

        /// <summary>Settings panel: hides the Subtitles switch, which did nothing. Additive and idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Settings Hide Subtitles", priority = 518)]
        public static void RoguePatchHideSubtitles()
        {
            foreach (var path in new[] { RogueBootScenePath, RogueRunArenaScenePath, SceneFolder + "/Training.unity" })
            {
                PatchScene(path, () =>
                {
                    bool changed = false;
                    foreach (var panel in Object.FindObjectsByType<Ronin7.Audio.SettingsPanel>(FindObjectsInactive.Include))
                        changed |= SettingsPanelBuilder.HideSubtitlesRow(panel);
                    Debug.Log("[RogueEntry] Subtitles row " + (changed ? "hidden in " : "already hidden in ") + path);
                    return changed;
                });
            }
        }

        /// <summary>N4: the Dismemberment switch on every settings panel. Additive and idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Settings Dismemberment", priority = 519)]
        public static void RoguePatchDismemberment()
        {
            foreach (var path in new[] { RogueBootScenePath, RogueRunArenaScenePath, SceneFolder + "/Training.unity" })
            {
                PatchScene(path, () =>
                {
                    bool changed = false;
                    foreach (var panel in Object.FindObjectsByType<Ronin7.Audio.SettingsPanel>(FindObjectsInactive.Include))
                        changed |= SettingsPanelBuilder.AddDismembermentRow(panel);
                    Debug.Log("[RogueEntry] Dismemberment row " + (changed ? "added to " : "already in ") + path);
                    return changed;
                });
            }
        }

        /// <summary>N1: the controls page on every settings panel. Additive and idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Settings Controls Page", priority = 520)]
        public static void RoguePatchControlsPage()
        {
            foreach (var path in new[] { RogueBootScenePath, RogueRunArenaScenePath, SceneFolder + "/Training.unity" })
            {
                PatchScene(path, () =>
                {
                    bool changed = false;
                    foreach (var panel in Object.FindObjectsByType<Ronin7.Audio.SettingsPanel>(FindObjectsInactive.Include))
                        changed |= SettingsPanelBuilder.AddControlsPage(panel);
                    Debug.Log("[RogueEntry] Controls page " + (changed ? "added to " : "already in ") + path);
                    return changed;
                });
            }
        }

        /// <summary>N1 fix: CONTROLS covered BACK in the main menu's settings. Idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Settings Controls Below Back", priority = 522)]
        public static void RoguePatchControlsBelowBack() => PatchScene(RogueBootScenePath, () =>
        {
            bool changed = false;
            foreach (var panel in Object.FindObjectsByType<Ronin7.Audio.SettingsPanel>(FindObjectsInactive.Include))
                changed |= SettingsPanelBuilder.MoveControlsBelowBack(panel);
            Debug.Log("[RogueEntry] CONTROLS " + (changed ? "moved below BACK" : "already below BACK"));
            return changed;
        });

        /// <summary>N2-8: takes the Replay Tutorial switch off every settings panel. Idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Settings Remove Replay Tutorial", priority = 521)]
        public static void RoguePatchRemoveReplayTutorial()
        {
            foreach (var path in new[] { RogueBootScenePath, RogueRunArenaScenePath, SceneFolder + "/Training.unity" })
            {
                PatchScene(path, () =>
                {
                    bool changed = false;
                    foreach (var panel in Object.FindObjectsByType<Ronin7.Audio.SettingsPanel>(FindObjectsInactive.Include))
                        changed |= SettingsPanelBuilder.RemoveReplayTutorialRow(panel);
                    Debug.Log("[RogueEntry] Replay Tutorial row " + (changed ? "removed from " : "not in ") + path);
                    return changed;
                });
            }
        }

        private const string RogueRunArenaScenePath = SceneFolder + "/RunArena.unity";
        private const string RogueWristHudName = Ronin7.Player.HandednessRig.WristHudName;

        /// <summary>RunArena: mount a world-space <see cref="RunHudPanel"/> on the left controller so
        /// depth/boons/echoes are visible mid-run. Sits above and behind the controller (over the
        /// wrist, clear of the hand mesh), tilted toward the face when the wrist is raised.</summary>
        private static void RoguePatchRunArenaWristHud()
        {
            var scene = EditorSceneManager.OpenScene(RogueRunArenaScenePath, OpenSceneMode.Single);

            var leftHand = GameObject.Find("Left Hand Controller");
            if (leftHand == null)
            {
                Debug.LogError("[RogueEntry] No 'Left Hand Controller' in RunArena — cannot mount the wrist HUD.");
                return;
            }
            var existing = leftHand.transform.Find(RogueWristHudName);
            if (existing != null)
            {
                // P5-07b: migrate a legacy TextMesh HUD to TextMeshPro (Rajdhani) in place; pose/scale untouched.
                var legacy = existing.GetComponent<TextMesh>();
                if (legacy == null)
                {
                    Debug.Log("[RogueEntry] RunArena wrist HUD already present — left as-is.");
                    return;
                }
                Object.DestroyImmediate(legacy);
                var mr = existing.GetComponent<MeshRenderer>();
                if (mr != null) Object.DestroyImmediate(mr);
                var hud = existing.GetComponent<RunHudPanel>();
                if (hud == null) hud = existing.gameObject.AddComponent<RunHudPanel>();
                BindHud(hud, AddHudText(existing.gameObject));
                Debug.Log("[RogueEntry] Migrated the RunArena wrist HUD from TextMesh to TextMeshPro.");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return;
            }

            var go = new GameObject(RogueWristHudName);
            go.transform.SetParent(leftHand.transform, false);
            // ponytail: placement/size are first-guess calibration knobs — tune in-headset.
            go.transform.localPosition = new Vector3(0f, 0.05f, -0.12f); // 5 cm up, 12 cm back toward the forearm
            go.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
            go.transform.localScale = Vector3.one * 0.004f; // ~1.5 cm glyphs at TMP fontSize 40

            BindHud(go.AddComponent<RunHudPanel>(), AddHudText(go));

            Debug.Log("[RogueEntry] Mounted RunHudPanel wrist HUD on the left controller in RunArena.");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>P5-07b: world-space TextMeshPro (TMP default font = Rajdhani-SemiBold) for the wrist HUD.</summary>
        private static TMPro.TextMeshPro AddHudText(GameObject go)
        {
            var tm = go.AddComponent<TMPro.TextMeshPro>();
            tm.rectTransform.sizeDelta = new Vector2(60f, 30f); // 24 x 12 cm at 0.004 scale; text may overflow vertically
            tm.fontSize = 40f;
            tm.alignment = TMPro.TextAlignmentOptions.Center;
            tm.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            tm.color = new Color(0.95f, 0.85f, 0.55f);
            return tm;
        }

        private static void BindHud(RunHudPanel hud, TMPro.TMP_Text text)
        {
            var so = new SerializedObject(hud);
            so.FindProperty("target").objectReferenceValue = text;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Boot menu: NEW RUN (OnStartRunClicked) + CONTINUE RUN (OnContinueRunClicked) buttons,
        /// restacked to fit the canvas under the title. Additive and idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Boot Menu Run Buttons", priority = 515)]
        private static void RoguePatchBootMenu()
        {
            var scene = EditorSceneManager.OpenScene(RogueBootScenePath, OpenSceneMode.Single);

            var controller = Object.FindAnyObjectByType<MainMenuController>();
            if (controller == null)
            {
                Debug.LogError("[RogueEntry] No MainMenuController in Phase6_Boot — cannot add the run button.");
                return;
            }

            var canvasRt = controller.GetComponent<RectTransform>();
            if (canvasRt == null)
            {
                Debug.LogError("[RogueEntry] MainMenuController is not on the menu canvas — cannot place the button.");
                return;
            }

            var existing = canvasRt.Find(RogueRunButtonName);
            if (existing == null)
            {
                var runBtn = MenuMakeButton(canvasRt, RunEntryOptions.NewRunLabel, new Vector2(0f, 170f));
                runBtn.gameObject.name = RogueRunButtonName;
                UnityEventTools.AddPersistentListener(runBtn.onClick,
                    new UnityEngine.Events.UnityAction(controller.OnStartRunClicked));
                Debug.Log("[RogueEntry] Added ENTER THE FRACTURE button to the boot menu.");
            }
            else
            {
                // Playtest 1: the baked label (ENTER THE FRACTURE) becomes NEW RUN.
                var baked = existing.GetComponentInChildren<Text>(true);
                if (baked != null) baked.text = RunEntryOptions.NewRunLabel;
            }

            // Playtest 1: NEW RUN now asks ABANDON SAVED RUN? itself, so the separate ABANDON RUN button goes.
            var abandon = canvasRt.Find(RogueAbandonButtonName);
            if (abandon != null)
            {
                Object.DestroyImmediate(abandon.gameObject);
                Debug.Log("[RogueEntry] Removed the ABANDON RUN button (replaced by NEW RUN's confirm).");
            }

            // CONTINUE RUN: runtime-shown only when a saved run exists (MainMenuController.RefreshRunButtons).
            var continueRun = canvasRt.Find(RogueContinueRunButtonName);
            if (continueRun == null)
            {
                var continueBtn = MenuMakeButton(canvasRt, RunEntryOptions.ContinueLabel, new Vector2(0f, 100f));
                continueBtn.gameObject.name = RogueContinueRunButtonName;
                UnityEventTools.AddPersistentListener(continueBtn.onClick,
                    new UnityEngine.Events.UnityAction(controller.OnContinueRunClicked));
                continueRun = continueBtn.transform;
                Debug.Log("[RogueEntry] Added CONTINUE RUN button to the boot menu.");
            }

            // P2-01: SHRINE (opens the Echo shop) + the "ECHOES n" balance label.
            var shrine = canvasRt.Find(RogueShrineButtonName);
            if (shrine == null)
            {
                var shrineBtn = MenuMakeButton(canvasRt, "SHRINE", new Vector2(0f, 120f));
                shrineBtn.gameObject.name = RogueShrineButtonName;
                UnityEventTools.AddPersistentListener(shrineBtn.onClick,
                    new UnityEngine.Events.UnityAction(controller.OnShrineClicked));
                Debug.Log("[RogueEntry] Added SHRINE button to the boot menu.");
            }
            var echoes = canvasRt.Find(RogueEchoesLabelName);
            if (echoes == null)
            {
                var t = SettingsPanelBuilder.NewText(canvasRt, "ECHOES 0", new Vector2(0f, 232f), new Vector2(480f, 40f), 28, TextAnchor.MiddleCenter);
                t.gameObject.name = RogueEchoesLabelName;
                t.color = new Color(1f, 0.85f, 0.4f);
                echoes = t.transform;
            }

            // P2-09: a seated / left-handed player must set comfort options BEFORE the first run.
            var settingsToggle = RogueEnsureBootSettingsPanel();
            if (canvasRt.Find(RogueSettingsButtonName) == null)
            {
                var settingsBtn = MenuMakeButton(canvasRt, "SETTINGS", new Vector2(0f, 16f));
                settingsBtn.gameObject.name = RogueSettingsButtonName;
                UnityEventTools.AddPersistentListener(settingsBtn.onClick,
                    new UnityEngine.Events.UnityAction(controller.OnSettingsClicked));
                Debug.Log("[RogueEntry] Added SETTINGS button to the boot menu.");
            }

            var so = new SerializedObject(controller);
            so.FindProperty("settings").objectReferenceValue = settingsToggle;
            so.FindProperty("runButton").objectReferenceValue = canvasRt.Find(RogueRunButtonName).GetComponent<Button>();
            so.FindProperty("continueRunButton").objectReferenceValue = continueRun.GetComponent<Button>();
            so.FindProperty("echoesLabel").objectReferenceValue = echoes.GetComponent<Text>();
            so.ApplyModifiedPropertiesWithoutUndo();

            // Restack: eight buttons at 82px spacing (80px tall) stay clear of the title (y=270); the
            // canvas grows to 900 (+/-450) so EXIT (bottom edge -434) stays inside it. Matching by the
            // label each button carries.
            // BUG-27: ABANDON RUN sits 20+ cm (1 px = 1 mm) below ENTER THE FRACTURE / RESUME RUN —
            // it used to be 9 cm under it, one slip from discarding the run (now 41 cm).
            canvasRt.sizeDelta = new Vector2(canvasRt.sizeDelta.x, Mathf.Max(canvasRt.sizeDelta.y, 900f));
            RogueStack(canvasRt, RunEntryOptions.NewRunLabel, 180f);
            RogueStack(canvasRt, RunEntryOptions.ContinueLabel, 98f);
            RogueStack(canvasRt, "SHRINE", 16f);
            RogueStack(canvasRt, "SETTINGS", -66f);
            RogueStack(canvasRt, "RECALIBRATE HEIGHT", -148f);
            RogueStack(canvasRt, "EXIT GAME", -230f); // Phase 0: START NEW GAME / CONTINUE removed

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>P2-09: the boot scene had no settings panel. Adds the standard one (comfort rows
        /// included), hidden, with its <see cref="Ronin7.Player.SettingsMenuToggle"/>. "Return to Main
        /// Menu" becomes BACK (we're already in it), wired to the toggle's Hide. Save slots stay but
        /// are non-interactable here (the boot menu is non-interactive in GameMode.Boot). Idempotent.</summary>
        private static Ronin7.Player.SettingsMenuToggle RogueEnsureBootSettingsPanel()
        {
            var toggle = Object.FindAnyObjectByType<Ronin7.Player.SettingsMenuToggle>(FindObjectsInactive.Include);
            if (toggle != null && toggle.HasPanel) return toggle;

            var panel = SettingsPanelBuilder.BuildCanvas();
            SettingsPanelBuilder.EnsureMenuToggle(panel.gameObject);
            toggle = Object.FindAnyObjectByType<Ronin7.Player.SettingsMenuToggle>(FindObjectsInactive.Include);

            var so = new SerializedObject(panel);
            var ret = so.FindProperty("returnToMenuButton");
            var back = ret.objectReferenceValue as Button;
            ret.objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (back != null)
            {
                var label = back.GetComponentInChildren<Text>(true);
                if (label != null) label.text = "BACK";
                UnityEventTools.AddPersistentListener(back.onClick, new UnityEngine.Events.UnityAction(toggle.Hide));
            }
            panel.gameObject.SetActive(false);
            Debug.Log("[RogueEntry] Added a hidden settings panel (with comfort options) to the boot scene.");
            return toggle;
        }

        /// <summary>Move whichever button carries <paramref name="label"/> to <paramref name="y"/>.</summary>
        private static void RogueStack(RectTransform canvasRt, string label, float y)
        {
            var buttons = canvasRt.GetComponentsInChildren<Button>(true);
            foreach (var b in buttons)
            {
                var text = b.GetComponentInChildren<Text>(true);
                if (text == null || text.text != label) continue;
                var rt = b.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
                return;
            }
        }
    }
}
