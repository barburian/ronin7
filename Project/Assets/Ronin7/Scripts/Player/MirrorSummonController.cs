using Ronin7.Core;
using Ronin7.Enemies;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ronin7.Player
{
    /// <summary>
    /// Ch12 ("The Fracture") permanent ability, the FINAL unlock: the Ronin-7 Edition's freed
    /// blade-shadow, inherited by Echo on the kill, lets Echo summon a ghost-tinted phantom double of
    /// Cipher that fights alongside him for a limited duration. Self-disables in <see cref="Awake"/>
    /// unless <c>AbilityAccess.Has(AbilityId.Mirror)</c> (run-scoped boon grant) — mirrors <see cref="WeakpointSight"/>/
    /// <see cref="OverdriveController"/>/<see cref="PhaseStepController"/>/<see cref="UnbrokenWard"/> —
    /// so it is harmless to place on the rig in every scene, locked or not.
    ///
    /// INPUT: <see cref="activateAction"/> is wired at build time to a dedicated "Summon Mirror" action
    /// on the right controller's secondary button (B) with a Hold(0.4s) interaction. That same physical
    /// button already hosts "Phase Step" (a Tap, Ch10) and the "Recenter" action (a Hold(0.35s) whose
    /// <c>ContinuousLocomotion.recenterAction</c> wiring has no runtime consumer — confirmed dead in
    /// Ch10) — a quick tap still blinks, and a held press now summons Mirror instead of doing nothing,
    /// so the overlap with the inert Recenter binding is harmless. Read via <c>WasPerformedThisFrame</c>
    /// so the Hold interaction is respected.
    ///
    /// LEFT-HANDED (P13-15): B then opens the skill panel, so the hold moves to the left Y button (a binding
    /// override, see <see cref="BindToHand"/>); <see cref="SkillText.Trigger"/> names the same button.
    ///
    /// PHANTOM: a ghost-tinted greybox swordsman (via <c>MemoryFlashbackController.MakeGhostMaterial</c>,
    /// the same translucent treatment Ch11 uses for its dreamscape ghosts) carrying an
    /// <see cref="AllyCombatant"/>, spawned a short distance in front of the rig along the head's
    /// horizontal forward (mirrors <see cref="PhaseStepController"/>'s own forward-vector idiom).
    /// <see cref="AllyCombatant"/> already retargets the nearest live enemy on its own, so the phantom
    /// needs no bespoke AI here. The colliders are stripped — it reads as a ghost, not a
    /// physical body, and must never block the player's own movement.
    ///
    /// DESPAWN: the phantom is destroyed the instant <see cref="MirrorSummonLogic"/>'s active window
    /// ends (natural timeout) AND, as a failsafe, in <see cref="OnDisable"/> (component disable or scene
    /// teardown) — belt-and-suspenders, because a lingering phantom surviving a chapter transition would
    /// be a leaked GameObject haunting the next scene's ally/enemy targeting.
    ///
    /// COOLDOWN: extracted to <see cref="MirrorSummonLogic"/> (mirrors <c>OverdriveLogic</c>'s "pure
    /// state machine behind the MonoBehaviour" idiom) because, unlike Phase-step's trivial float timer,
    /// Mirror's active-window-then-cooldown sequencing has real branching worth isolating and
    /// unit-testing.
    /// </summary>
    public class MirrorSummonController : MonoBehaviour
    {
        [SerializeField] private InputActionReference activateAction;
        [Tooltip("Head/camera transform whose horizontal forward is the spawn direction. Falls back to this transform's forward if unset.")]
        [SerializeField] private Transform headTransform;
        [SerializeField] private float spawnDistance = 2f;
        public const float ActiveSeconds = 15f, CooldownSeconds = 30f; // also read by the info pop-up
        [SerializeField] private float activeDuration = ActiveSeconds;
        [SerializeField] private float cooldownSeconds = CooldownSeconds;

        private MirrorSummonLogic logic;
        private GameObject phantomInstance;

        private void Awake()
        {
            logic = new MirrorSummonLogic(activeDuration, cooldownSeconds);
            AbilityAccess.EnableWhenGranted(this, AbilityId.Mirror);
        }

        // P4-02: read AbilityHaste at use time; mods are resolved lazily (added after Awake).
        private Ronin7.Combat.PlayerCombatModifiers mods;

        private float HasteBonus()
        {
            if (mods == null) mods = GetComponentInParent<Ronin7.Combat.PlayerCombatModifiers>();
            return mods != null ? mods.Boon(Ronin7.Combat.BoonEffectKind.AbilityHaste) : 0f;
        }

        private void OnEnable() => activateAction?.action?.Enable();

        private void OnDisable()
        {
            activateAction?.action?.Disable();
            // Failsafe: never leak a phantom across a component disable or scene transition.
            DespawnPhantom();
            logic?.ForceEnd();
        }

        private bool? boundLeft;

        /// <summary>Left-handed: Y (left), because B toggles the skill panel there. Right-handed goes back to the asset's B.
        /// Only the button moves: the asset's Hold (Mirror) or Tap (<see cref="PhaseStepController"/>) stays.</summary>
        internal static void BindToHand(InputAction action, ref bool? boundLeft)
        {
            bool lh = GameSettings.Active.LeftHanded;
            if (action == null || boundLeft == lh) return;
            boundLeft = lh;
            if (lh) action.ApplyBindingOverride(0, LeftHandedPath);
            else action.RemoveBindingOverride(0);
        }

        internal const string LeftHandedPath = "<XRController>{LeftHand}/secondaryButton";

        private void Update()
        {
            if (logic == null) return;

            var action = activateAction != null ? activateAction.action : null;
            BindToHand(action, ref boundLeft);
            if (!logic.IsActive && action != null && action.WasPerformedThisFrame())
            {
                if (logic.TrySummon(Ronin7.Combat.PlayerCombatModifiers.CooldownScale(HasteBonus()), // also resolves mods
                        mods != null ? mods.Boon(Ronin7.Combat.BoonEffectKind.MirrorDuration) : 0f)) // P4-05 Echo Twin
                {
                    phantomInstance = SpawnPhantom();
                    EventBus.Publish(new AbilityActivated(AbilityId.Mirror));
                    PassiveProcs.Notify(AbilityId.Mirror);
                }
            }

            if (logic.Tick(Time.deltaTime))
            {
                DespawnPhantom();
            }
        }

        private GameObject SpawnPhantom()
        {
            Vector3 forward = headTransform != null ? headTransform.forward : transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();

            var go = new GameObject("MirrorPhantom");
            go.transform.SetPositionAndRotation(transform.position + forward * spawnDistance, Quaternion.LookRotation(forward));

            // P5-03: saved asset (Resources/Vfx/MirrorGhost.mat, built by VfxPrefabBuilder); the runtime build is only a fallback.
            var ghost = Resources.Load<Material>("Vfx/MirrorGhost");
            if (ghost == null) ghost = MakeGhostMaterial();
            Part(PrimitiveType.Capsule, go.transform, new Vector3(0f, 1.12f, 0f), new Vector3(0.4f, 0.36f, 0.24f), ghost, BodyTint);
            foreach (float side in new[] { -1f, 1f })
                Part(PrimitiveType.Capsule, go.transform, new Vector3(0.12f * side, 0.4f, 0f), new Vector3(0.17f, 0.4f, 0.19f), ghost, BodyTint);
            Part(PrimitiveType.Capsule, go.transform, new Vector3(-0.27f, 1.1f, 0f), new Vector3(0.11f, 0.3f, 0.11f), ghost, BodyTint).localRotation = Quaternion.Euler(0f, 0f, -12f);
            Part(PrimitiveType.Sphere, go.transform, new Vector3(0f, 1.6f, 0f), new Vector3(0.22f, 0.27f, 0.23f), ghost, BodyTint);
            for (int i = 0; i < 4; i++) // straw hat: a stepped cone
                Part(PrimitiveType.Cylinder, go.transform, new Vector3(0f, 1.69f + 0.035f * i, 0f), new Vector3(0.52f - 0.13f * i, 0.018f, 0.52f - 0.13f * i), ghost, BladeTint);
            var arm = new GameObject("SwordArm").transform;
            arm.SetParent(go.transform, false);
            arm.localPosition = new Vector3(0.28f, 1.35f, 0f);
            Part(PrimitiveType.Capsule, arm, new Vector3(0f, 0f, 0.25f), new Vector3(0.12f, 0.3f, 0.12f), ghost, BodyTint).localRotation = Quaternion.Euler(90f, 0f, 0f);
            Part(PrimitiveType.Cube, arm, new Vector3(0f, 0f, 1.05f), new Vector3(0.03f, 0.07f, 1.05f), ghost, BladeTint);

            go.AddComponent<AllyCombatant>().Configure(AllyDamage(
                RunState.InRun ? RunScaling.HealthMultiplier(RunState.Depth, RunState.CurrentNode.Kind) : 1f,
                mods != null ? mods.BoonMultiplier : 1f), arm);
            EventBus.Publish(new SkillVfx(SkillVfx.GhostSummon, go.transform.position, forward));
            return go;
        }

        private static readonly Color BodyTint = new Color(0.35f, 0.8f, 1f, 0.6f), BladeTint = new Color(0.85f, 1f, 1f, 0.95f);

        private static Transform Part(PrimitiveType shape, Transform parent, Vector3 position, Vector3 scale, Material mat, Color tint)
        {
            var part = GameObject.CreatePrimitive(shape);
            Destroy(part.GetComponent<Collider>()); // a ghost double, not a physical body: never blocks the player
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            var r = part.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            RendererTint.Apply(r, tint);
            return part.transform;
        }

        /// <summary>P4-04: base (14 since P13-15, was 8) x depth health scaling x the boon damage multiplier (not flat late in a run).</summary>
        internal static float AllyDamage(float depthScale, float boonMultiplier) => BaseAllyDamage * depthScale * boonMultiplier;

        internal const float BaseAllyDamage = 14f;

        private static Material MakeGhostMaterial()
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            Color ghostColor = new Color(0.75f, 0.85f, 1.0f, 0.35f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", ghostColor);
            if (mat.HasProperty("_Color")) mat.color = ghostColor;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        private void DespawnPhantom()
        {
            if (phantomInstance == null) return;
            EventBus.Publish(new SkillVfx(SkillVfx.GhostSummon, phantomInstance.transform.position, Vector3.up));
            Destroy(phantomInstance);
            phantomInstance = null;
        }
    }
}
