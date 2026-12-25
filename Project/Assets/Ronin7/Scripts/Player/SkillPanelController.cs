using System;
using System.Collections.Generic;
using Ronin7.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ronin7.Player
{
    /// <summary>
    /// P10-02 (A16): input shell over <see cref="SkillPanelLogic"/>. Off-hand secondary button (Y; B when left-handed)
    /// toggles the panel, an off-stick flick moves the highlight, the off-hand trigger picks. Drives the SkillPanel
    /// time-scale channel (comfort-floored) and suspends the walking stick while browsing. Casting is NOT done here:
    /// subscribe to <see cref="SkillPicked"/> / <see cref="Logic"/>.Fizzled and call <c>Logic.NotifyGestureDone()</c>.
    /// Inputs are owned InputActions (no scene wiring).
    /// </summary>
    public class SkillPanelController : MonoBehaviour
    {
        /// <summary>Set by the cast flow: seconds of cooldown left for a skill id (null = all ready). Read at open time only.</summary>
        public static Func<string, float> CooldownOf = ArtSlots.CooldownRemaining;

        public SkillPanelLogic Logic { get; } = new SkillPanelLogic();
        /// <summary>Raised with the skill id when the player pulls the trigger on a ready skill.</summary>
        public event Action<string> SkillPicked;

        private InputAction toggle, stick, pick;
        private string button;
        private bool lh;
        private StickFlick flick;

        private void OnEnable()
        {
            Build(GameSettings.Active.LeftHanded);
            SkillPicked += ArtSlots.Arm; // one pick arms exactly that Art for one cast
            EventBus.Subscribe<AbilityActivated>(OnCast);
            Logic.Fizzled += OnFizzled;
        }

        private void OnFizzled(string id)
        {
            ArtSlots.Disarm();
            Debug.Log($"[Arts] {id} fizzled: no gesture in {SkillPanelLogic.GestureCapSeconds} s");
        }

        private void OnCast(AbilityActivated e)
        {
            if (e.Id != ArtSlots.Armed) return;
            Debug.Log($"[Arts] {e.Id} cast");
            ArtSlots.Disarm();
            Logic.NotifyGestureDone();
        }

        private void Build(bool leftHanded)
        {
            Dispose();
            lh = leftHanded;
            string hand = lh ? "RightHand" : "LeftHand";
            button = ControlMap.Path(ControlPair.SkillPanel, lh);
            toggle = new InputAction("SkillPanel", InputActionType.Button, button);
            stick = new InputAction("SkillPanelStick", InputActionType.Value, $"<XRController>{{{hand}}}/thumbstick");
            pick = new InputAction("SkillPanelPick", InputActionType.Button, $"<XRController>{{{hand}}}/triggerPressed");
            toggle.Enable(); stick.Enable(); pick.Enable();
        }

        private void Dispose()
        {
            foreach (var a in new[] { toggle, stick, pick }) { a?.Disable(); a?.Dispose(); }
            toggle = stick = pick = null;
        }

        private void OnDisable()
        {
            SkillPicked -= ArtSlots.Arm;
            EventBus.Unsubscribe<AbilityActivated>(OnCast);
            Logic.Fizzled -= OnFizzled;
            ArtSlots.Disarm();
            Dispose();
            ContinuousLocomotion.StickSuspended = false;
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.SkillPanel);
        }

        private void Update()
        {
            // Skip while a modal/pause menu is up so the real-time browse timeout can't run behind it.
            if (ArtSlots.Blocked) return;
            if (!Logic.IsOpen && (GameSettings.Active.LeftHanded != lh || button != ControlMap.Path(ControlPair.SkillPanel, lh))) Build(GameSettings.Active.LeftHanded);

            if (toggle.WasPressedThisFrame()) Logic.Toggle(Logic.IsOpen ? null : OwnedActives(), SkillPanelView.PassiveCount());
            int dir = flick.Update(stick.ReadValue<Vector2>().x);
            if (dir != 0) Logic.MoveHighlight(dir);
            if (pick.WasPressedThisFrame() && Logic.Pick()) SkillPicked?.Invoke(Logic.PickedSkill);

            Logic.Tick(Time.unscaledDeltaTime);
            if (Logic.State != SkillPanelLogic.PanelState.AwaitingGesture) ArtSlots.Disarm(); // fizzled or closed: nothing stays armed
            Logic.SlowScale = ComfortOptions.SlowMoScale(SkillPanelLogic.PanelTimeScale, GameSettings.Active.SlowMoFloor);
            float? req = Logic.CurrentTimeScaleRequest;
            if (req.HasValue) TimeScaleArbiter.SetRequest(TimeScaleChannel.SkillPanel, req.Value);
            else TimeScaleArbiter.ClearRequest(TimeScaleChannel.SkillPanel);
            ContinuousLocomotion.StickSuspended = Logic.LocomotionSuspended;
        }

        private static List<PanelSkill> OwnedActives()
        {
            var list = new List<PanelSkill>(RunState.OwnedActives.Count);
            foreach (string id in RunState.OwnedActives)
                list.Add(new PanelSkill(id, CooldownOf != null ? CooldownOf(id) : 0f));
            return list;
        }
    }
}
