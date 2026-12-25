using System.Collections;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace Ronin7.Flow
{
    /// <summary>
    /// P11-01b (A17.11): the Training area's scene controller. Loads one fixed baked room shell additively, wires the
    /// rig exactly like a run does (<see cref="RigCombatSetup"/>), makes the player unkillable (A17.7) and exposes
    /// <see cref="ExitToMenu"/>. <see cref="RunState.InRun"/> stays false, so nothing here can reach RunSnapshot/EndRun.
    /// </summary>
    public class TrainingController : MonoBehaviour
    {
        public const string SceneName = "Training";

        /// <summary>True while a Training scene is live. P11-04 uses it to gate persistent writers.</summary>
        public static bool Active => TrainingMode.Active;

        [Tooltip("Baked room-shell scene (see RunArenaController.LoadShell contract); must be in Build Settings.")]
        [SerializeField] private string shellScene = "Room_Program_01_11m";
        [Tooltip("Half-extent of the shell in metres (matches the _Nm suffix / 2).")]
        [SerializeField] private float halfExtent = 11f;

        // ponytail: shell/floor-guard copied from RunArenaController.LoadShell (World asm is not referenced by Flow);
        // extract to Core if a third caller appears. Teleport layer mask = ArenaGeometryBuilder.TeleportLayerMask.
        private const int TeleportLayerMask = 1 << 31;

        private static TrainingController live; // one tutorial room loads over the last: only the newest may switch the mode off
        private TutorialRoom? tutorial;

        private void Awake()
        {
            live = this;
            TrainingMode.Active = true;
            tutorial = TutorialController.Room;
            if (tutorial == null) return;
            shellScene = TutorialController.Shell(tutorial.Value);
            halfExtent = TutorialController.HalfExtent;
        }

        private void OnApplicationQuit() => TutorialController.Room = null; // quitting is no skip

        private void OnDestroy()
        {
            if (live == this) TrainingMode.Active = false;
            // N2-8: finished or skipped, by the gate, the lectern or the settings panel: Room still names this room.
            if (tutorial == null || TutorialController.Room != tutorial) return;
            TutorialController.Room = null;
            RunState.Reset();
            var met = Achievements.MarksWith(Achievements.MetPrefix);
            MetaProgression.Load(); // only the flag and what the encyclopedia learned are saved, nothing else the tutorial's fights touched
            foreach (string m in met) Achievements.Mark(m);
            MetaProgression.CompleteTutorial();
            if (Achievements.Dirty) MetaProgression.Save(); // a repeat saves no flag
        }

        private void Start()
        {
            FindAnyObjectByType<TrainingLectern>()?.Place(halfExtent);
            if (RunState.InRun)
            {
                Debug.LogError("[TrainingController] Started during a run; Training is not reachable from a run.", this);
                return;
            }
            if (Application.CanStreamedLevelBeLoaded(shellScene)) LoadShell();
            else Debug.LogError($"[TrainingController] Room scene '{shellScene}' is not in Build Settings.", this);

            var rig = VRRig.Instance;
            if (rig == null) { Debug.LogWarning("[TrainingController] No VRRig in the scene.", this); return; }

            MetaProgression.EnsureLoaded();
            rigGo = rig.gameObject;
            var go = rigGo;
            if (!go.TryGetComponent<PlayerCombatModifiers>(out _)) go.AddComponent<PlayerCombatModifiers>();
            ArmLoadout(tutorial != null ? WeaponId.Katana : MetaProgression.SelectedLoadout); // default; BACK on the first panel keeps it
            HandednessRig.Apply(GameSettings.Active.LeftHanded);

            // A17.7: the player can't die; hit flash and haptics still play (damage still applies down to 1 HP).
            if (go.TryGetComponent<Health>(out var health)) health.DeathInterceptor = () => true;
            if (tutorial != null) new GameObject("Tutorial").AddComponent<TutorialController>();
            else OpenWeaponSelect();
        }

        private GameObject rigGo;

        /// <summary>Sets the in-memory loadout (+ both actives, replacing the old weapon's) and re-equips the rig.</summary>
        private void ArmLoadout(string id)
        {
            RunState.SetTrainingLoadout(id);
            if (rigGo != null)
                RigCombatSetup.Wire(rigGo, RunDirector.Instance != null ? RunDirector.Instance.Weapons : null, RunState.LoadoutId);
        }

        /// <summary>P11-02 (A17.3): opens the weapon panel (non-persisting). START swaps weapon; BACK keeps the current one.
        /// Also the lectern WEAPON button's entry point (P11-03).</summary>
        public void OpenWeaponSelect()
        {
            if (rigGo == null || FindAnyObjectByType<WeaponSelectPanel>() != null) return;
            MetaProgression.EnsureLoaded();
            var panel = WeaponSelectPanelFactory.Build(Camera.main);
            if (panel == null) return;
            panel.UseInMemory(RunState.LoadoutId);
            panel.startRun = () => { if (panel.picked != RunState.LoadoutId) ArmLoadout(panel.picked); };
            // B6-11: the panel follows the player and the lectern stands still, so only one of them is up at a time.
            var lectern = FindAnyObjectByType<TrainingLectern>();
            if (lectern == null) return;
            lectern.gameObject.SetActive(false);
            panel.onClosed = () => { if (lectern != null) lectern.gameObject.SetActive(true); };
        }

        private void LoadShell()
        {
            Scene scene = SceneManager.LoadScene(shellScene, new LoadSceneParameters(LoadSceneMode.Additive));
            // Same guard as the arena: stand-in floor until the shell's own floor exists (e56f427).
            var bridge = new GameObject("ShellLoadFloor").AddComponent<BoxCollider>();
            bridge.size = new Vector3(halfExtent * 2f, 0.1f, halfExtent * 2f);
            bridge.center = new Vector3(0f, -0.05f, 0f);
            bridge.transform.SetParent(transform, true);
            StartCoroutine(FinishShell(scene, bridge.gameObject));
        }

        private IEnumerator FinishShell(Scene scene, GameObject bridge)
        {
            while (scene.IsValid() && !scene.isLoaded) yield return null;
            if (!scene.IsValid()) yield break; // keep the stand-in
            Destroy(bridge);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                Transform floor = root.name == "Floor" ? root.transform : root.transform.Find("Floor");
                if (floor != null && floor.GetComponent<TeleportationArea>() == null)
                    floor.gameObject.AddComponent<TeleportationArea>().interactionLayers = TeleportLayerMask;
            }
            LightProbes.TetrahedralizeAsync();
        }

        /// <summary>EXIT (button comes in P11-03): clears the in-memory Training loadout/actives (A17 default) and fades back to Phase6_Boot.</summary>
        public void ExitToMenu()
        {
            RunState.Reset();
            GameFlowManager.Instance?.ReturnToMainMenu();
        }
    }
}
