using Ronin7.Flow;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Ronin7.EditorTools
{
    /// <summary>P11-01b (A17.1/A17.11): authors Training.unity and its boot-menu entry. Lives in the <see cref="XRRigBuilder"/>
    /// partial for MenuMakeButton / EnsureScenesInBuild.</summary>
    public static partial class XRRigBuilder
    {
        private const string TrainingScenePath = SceneFolder + "/Training.unity";
        private const string TrainingButtonName = "Btn_Training";

        /// <summary>Copies the shipped RunArena (same rig, HUD, EventSystem, lighting; all its additive patches come along),
        /// swaps its RunArenaController for a TrainingController and registers the scene. RunArena itself is not touched.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Build Training Scene (P11-01)", priority = 520)]
        public static void BuildTrainingScene()
        {
            if (!AssetDatabase.CopyAsset(RogueRunArenaScenePath, TrainingScenePath))
            {
                Debug.LogError("[Training] Could not copy RunArena to " + TrainingScenePath);
                return;
            }
            var scene = EditorSceneManager.OpenScene(TrainingScenePath, OpenSceneMode.Single);
            var arena = Object.FindFirstObjectByType<Ronin7.World.RunArenaController>();
            var table = arena != null ? new SerializedObject(arena).FindProperty("spawnTable").objectReferenceValue : null;
            if (arena != null) Object.DestroyImmediate(arena.gameObject);
            var training = new GameObject("Training");
            training.AddComponent<TrainingController>();
            var so = new SerializedObject(training.AddComponent<Ronin7.World.TrainingSpawner>());
            so.FindProperty("spawnTable").objectReferenceValue = table;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EnsureScenesInBuild(TrainingScenePath);
            Debug.Log("[Training] Built " + TrainingScenePath);
        }

        /// <summary>Adds the TRAINING button beside NEW RUN on the Phase6_Boot menu. Additive and idempotent.</summary>
        [MenuItem("Tools/Space Samurai/Roguelike/Patch Boot Training Button (P11-01)", priority = 521)]
        public static void PatchBootTrainingButton()
        {
            var scene = EditorSceneManager.OpenScene(RogueBootScenePath, OpenSceneMode.Single);
            var controller = Object.FindFirstObjectByType<MainMenuController>();
            if (controller == null) { Debug.LogError("[Training] No MainMenuController in Phase6_Boot."); return; }
            var canvasRt = controller.GetComponent<RectTransform>();
            if (canvasRt.Find(TrainingButtonName) != null) { Debug.Log("[Training] Boot menu already has TRAINING."); return; }
            // Canvas is 600 wide with 480 buttons: widen it (centred, so nothing else moves) and park a narrower button right of NEW RUN.
            canvasRt.sizeDelta = new Vector2(Mathf.Max(canvasRt.sizeDelta.x, 1100f), canvasRt.sizeDelta.y);
            var btn = MenuMakeButton(canvasRt, "TRAINING", new Vector2(405f, 180f));
            btn.gameObject.name = TrainingButtonName;
            btn.GetComponent<RectTransform>().sizeDelta = new Vector2(290f, 80f);
            UnityEventTools.AddPersistentListener(btn.onClick, new UnityEngine.Events.UnityAction(controller.OnTrainingClicked));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Training] Added TRAINING to the boot menu.");
        }
    }
}
