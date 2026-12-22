using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ronin7.Core
{
    /// <summary>What a skill needs in the hands to cast (A16.6).</summary>
    public enum HandNeed { WeaponOnly, EmptyOffHand, SecondKatanaHolstered, ShieldHeld }

    /// <summary>One owned active as the panel sees it: id plus seconds of cooldown left (0 = ready).</summary>
    public readonly struct PanelSkill
    {
        public readonly string Id;
        public readonly float CooldownRemaining;
        public PanelSkill(string id, float cooldownRemaining) { Id = id; CooldownRemaining = cooldownRemaining; }
    }

    /// <summary>P10-02 (A16.2/A16.3/A16.6): the Y skill panel's state machine. Pure; the caller feeds real-time
    /// deltas to <see cref="Tick"/> and applies <see cref="CurrentTimeScaleRequest"/> to
    /// <c>TimeScaleArbiter</c> channel <c>SkillPanel</c> (SetRequest when non-null, ClearRequest when null).</summary>
    public sealed class SkillPanelLogic
    {
        public enum PanelState { Closed, Browsing, AwaitingGesture, RampingOut }

        public const float PanelTimeScale = 0.15f;
        public const float BrowseTimeoutSeconds = 5f;
        public const float GestureCapSeconds = 5f; // user 2026-12-21, was 3: holstering plus the gesture did not fit
        public const float RampSeconds = 0.2f;
        public const string HolsterPrompt = "HOLSTER YOUR BLADE";
        public const string ShieldPrompt = "DRAW YOUR SHIELD";
        public const string StowShieldPrompt = "STOW YOUR SHIELD";

        private IReadOnlyList<PanelSkill> skills = Array.Empty<PanelSkill>();
        private float timer;
        private int rows; // actives + info rows

        /// <summary>Slow-mo scale while open; the caller sets it to the comfort-floored value
        /// (<c>ComfortOptions.SlowMoScale(PanelTimeScale, floor)</c>) before <see cref="Toggle"/>.</summary>
        public float SlowScale = PanelTimeScale;

        public PanelState State { get; private set; }
        public int HighlightIndex { get; private set; }
        public string PickedSkill { get; private set; }

        /// <summary>Raised once when the gesture cap expires; the argument is the skill that fizzled.</summary>
        public event Action<string> Fizzled;

        public bool IsOpen => State != PanelState.Closed;
        /// <summary>Off-stick locomotion is suspended only while browsing.</summary>
        public bool LocomotionSuspended => State == PanelState.Browsing;
        public IReadOnlyList<PanelSkill> Skills => skills;

        /// <summary>Scale to request on the SkillPanel channel, or null for no request.</summary>
        public float? CurrentTimeScaleRequest
        {
            get
            {
                switch (State)
                {
                    case PanelState.Browsing:
                    case PanelState.AwaitingGesture: return SlowScale;
                    case PanelState.RampingOut: return Mathf.Lerp(SlowScale, 1f, Mathf.Clamp01(timer / RampSeconds));
                    default: return null;
                }
            }
        }

        /// <summary>Y: opens with the owned actives (may be empty) or closes with no pick. Ignored once a pick is in flight.</summary>
        /// <param name="infoRows">P13-15b: read-only rows after the actives (passives) the stick can highlight but not pick.</param>
        public void Toggle(IReadOnlyList<PanelSkill> ownedActives, int infoRows = 0)
        {
            if (State == PanelState.Closed)
            {
                skills = ownedActives ?? Array.Empty<PanelSkill>();
                rows = skills.Count + infoRows;
                HighlightIndex = 0;
                PickedSkill = null;
                timer = 0f;
                State = PanelState.Browsing;
            }
            else if (State == PanelState.Browsing) BeginRamp();
        }

        /// <summary>Stick flick: wraps through the owned actives, then the info rows.</summary>
        public void MoveHighlight(int dir)
        {
            if (State != PanelState.Browsing || rows == 0) return;
            HighlightIndex = ((HighlightIndex + dir) % rows + rows) % rows;
        }

        /// <summary>Trigger: picks the highlighted active unless none or still cooling down.</summary>
        public bool Pick()
        {
            if (State != PanelState.Browsing || HighlightIndex >= skills.Count) return false;
            PanelSkill s = skills[HighlightIndex];
            if (s.CooldownRemaining > 0f) return false;
            PickedSkill = s.Id;
            timer = 0f;
            State = PanelState.AwaitingGesture;
            return true;
        }

        /// <summary>The gesture finished (cast success): start the ramp back to full speed.</summary>
        public void NotifyGestureDone()
        {
            if (State == PanelState.AwaitingGesture) BeginRamp();
        }

        /// <summary>Advance by REAL (unscaled) seconds.</summary>
        public void Tick(float unscaledDt)
        {
            timer += unscaledDt;
            switch (State)
            {
                case PanelState.Browsing:
                    if (timer >= BrowseTimeoutSeconds) BeginRamp();
                    break;
                case PanelState.AwaitingGesture:
                    if (timer >= GestureCapSeconds)
                    {
                        string id = PickedSkill;
                        BeginRamp();
                        Fizzled?.Invoke(id);
                    }
                    break;
                case PanelState.RampingOut:
                    if (timer >= RampSeconds) State = PanelState.Closed;
                    break;
            }
        }

        private void BeginRamp() { timer = 0f; State = PanelState.RampingOut; }

        /// <summary>A16.6 hand need per skill id. Unknown ids need only the weapon.</summary>
        public static HandNeed HandNeedOf(string skillId)
        {
            switch (skillId)
            {
                case SkillTable.KiaiPalm:
                case SkillTable.ElementImbue: return HandNeed.EmptyOffHand;
                case SkillTable.SpiritBlade: return HandNeed.SecondKatanaHolstered;
                case SkillTable.ShieldBashWave: return HandNeed.ShieldHeld;
                default: return HandNeed.WeaponOnly;
            }
        }

        /// <summary>The pop-up prompt for the current hands, or null when they already match.</summary>
        public static string HandPrompt(HandNeed need, bool offHandHoldsBlade, bool shieldHeld)
        {
            switch (need)
            {
                case HandNeed.EmptyOffHand: return offHandHoldsBlade ? HolsterPrompt : shieldHeld ? StowShieldPrompt : null;
                case HandNeed.SecondKatanaHolstered: return offHandHoldsBlade ? HolsterPrompt : null;
                case HandNeed.ShieldHeld: return shieldHeld ? null : ShieldPrompt;
                default: return null;
            }
        }
    }
}
