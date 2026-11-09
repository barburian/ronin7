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
            AssetDatabase.DeleteAsset(TrainingScenePath); // rebuild over an existing scene without a prompt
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
            var spawner = training.AddComponent<Ronin7.World.TrainingSpawner>();
            var so = new SerializedObject(spawner);
            so.FindProperty("spawnTable").objectReferenceValue = table;
            so.ApplyModifiedPropertiesWithoutUndo();
            BuildLectern(training.GetComponent<TrainingController>(), spawner);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EnsureScenesInBuild(TrainingScenePath);
            Debug.Log("[Training] Built " + TrainingScenePath);
        }

        /// <summary>A17.6: centred lectern 1.8 m behind the start (rig at z=2 facing +Z), canvas turned to face the player. One primitive box.</summary>
        private static void BuildLectern(TrainingController controller, Ronin7.World.TrainingSpawner spawner)
        {
            var root = new GameObject("Lectern");
            root.transform.position = new Vector3(0f, 0f, 0.2f);
            root.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var stand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stand.name = "Stand";
            Object.DestroyImmediate(stand.GetComponent<Collider>());
            stand.transform.SetParent(root.transform, false);
            stand.transform.localPosition = new Vector3(0f, 0.5f, 0.1f);
            stand.transform.localScale = new Vector3(0.9f, 1f, 0.3f);
            stand.GetComponent<Renderer>().sharedMaterial = LecternMaterial();

            var canvasGo = new GameObject("Lectern Canvas");
            canvasGo.transform.SetParent(root.transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasGo.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
            var rt = canvas.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(900f, 500f);
            rt.localScale = Vector3.one * 0.001f;
            rt.localPosition = new Vector3(0f, 1.2f, -0.06f); // just in front of the stand, tilted back like a lectern top
            rt.localRotation = Quaternion.Euler(20f, 0f, 0f);
            canvasGo.AddComponent<Ronin7.Core.UiScaleFollower>();
            UiKit.Frame(canvasGo.AddComponent<Image>(), UiKit.Cyan);

            LecternText(rt, "TRAINING - nothing here is saved", new Vector2(0f, 200f), new Vector2(860f, 70f), 44);
            var spawn = LecternButton(rt, "SPAWN", new Vector2(-300f, -20f));
            var weapon = LecternButton(rt, "WEAPON", new Vector2(0f, -20f));
            var exit = LecternButton(rt, "EXIT", new Vector2(300f, -20f));

            var lectern = root.AddComponent<TrainingLectern>();
            var so = new SerializedObject(lectern);
            so.FindProperty("spawn").objectReferenceValue = spawn;
            so.FindProperty("weapon").objectReferenceValue = weapon;
            so.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddPersistentListener(spawn.onClick, new UnityEngine.Events.UnityAction(spawner.Spawn));
            UnityEventTools.AddPersistentListener(weapon.onClick, new UnityEngine.Events.UnityAction(controller.OpenWeaponSelect));
            UnityEventTools.AddPersistentListener(exit.onClick, new UnityEngine.Events.UnityAction(controller.ExitToMenu));
            var aliveEvent = (UnityEngine.Events.UnityEvent<bool>)typeof(Ronin7.World.TrainingSpawner)
                .GetField("aliveChanged", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(spawner);
            UnityEventTools.AddPersistentListener(aliveEvent, new UnityEngine.Events.UnityAction<bool>(lectern.SetEnemyAlive));
        }

        private static Material LecternMaterial()
        {
            const string path = "Assets/Ronin7/Art/TrainingLectern.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.08f, 0.1f, 0.14f) };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static TMPro.TMP_Text LecternText(RectTransform parent, string s, Vector2 pos, Vector2 size, float fontSize)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            var r = go.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.sizeDelta = size;
            r.anchoredPosition = pos;
            return UiKit.Text(go, s, fontSize, Color.white, TMPro.TextAlignmentOptions.Center, bold: true, title: false);
        }

        private static Button LecternButton(RectTransform parent, string label, Vector2 pos)
        {
            var go = new GameObject(label, typeof(RectTransform));
            var r = go.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.sizeDelta = new Vector2(260f, 200f);
            r.anchoredPosition = pos;
            var img = go.AddComponent<Image>();
            UiKit.Frame(img, UiKit.Cyan, 0.95f);
            var b = go.AddComponent<Button>();
            b.targetGraphic = img;
            var t = LecternText(r, label, Vector2.zero, r.sizeDelta, 60);
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            return b;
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
