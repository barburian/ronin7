using System;
using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using UnityEngine;

namespace Ronin7.Player
{
    public enum ArtSlot { Weapon, Offhand }

    /// <summary>P4-04 stable Art ids (snapshotted in RunState; never rename).</summary>
    public static class ArtId
    {
        public const string ChargedSlash = SkillTable.ChargedSlash; // S4, Weapon
        public const string BladeThrow = SkillTable.BladeThrow;     // S5, Weapon
        public const string KiaiPalm = SkillTable.KiaiPalm;         // S6, Off-hand
        public const string ChainHook = SkillTable.ChainHook;       // S7, Off-hand
        public const string ElementImbue = SkillTable.ElementImbue; // S8, Off-hand
        public const string SpiritBlade = SkillTable.SpiritBlade;           // P10-04
        public const string ShieldBashWave = SkillTable.ShieldBashWave;     // P10-04
        public const string RapidLash = SkillTable.RapidLash;               // P10-04
    }

    /// <summary>
    /// P4-03: the id -> action registry the input dispatcher fires; P10-02c1: only the skill armed from the panel counts as equipped. Skills (P4-04) call <see cref="Register"/>.
    /// </summary>
    public static class ArtSlots
    {
        private static readonly Dictionary<string, Action> skills = new();

        /// <summary>P4-04 modal gate: true while a boon/choice panel, the pause menu or the run summary is up.
        /// Set by RunDirector (Flow), which owns those panels. Null = never blocked.</summary>
        public static Func<bool> ModalOpen;

        public static bool Blocked => ModalOpen != null && ModalOpen();

        /// <summary>P4-04: the slot's trigger is held this frame and its gates pass (written by
        /// <see cref="ArtInputDispatcher"/>). Hold/release Arts poll this.</summary>
        public static bool WeaponHeld, OffhandHeld;

        public static bool Held(ArtSlot slot) => slot == ArtSlot.Weapon ? WeaponHeld : OffhandHeld;

        /// <summary>True when <paramref name="id"/> is the Art equipped in <paramref name="slot"/>.</summary>
        public static bool IsEquipped(ArtSlot slot, string id) => Equipped(slot) == id;

        public static void Register(string id, Action activate) => skills[id] = activate;
        public static void Unregister(string id) => skills.Remove(id);

        /// <summary>P10-02c1: the one skill picked from the Y panel, castable once; "" when nothing is armed.</summary>
        public static string Armed { get; private set; } = "";

        /// <summary>Frame of the last <see cref="Arm"/>: the dispatcher ignores that frame's trigger press (it was the panel pick).</summary>
        public static int ArmedFrame { get; private set; } = -1;

        public static void Arm(string id) { Armed = id ?? ""; ArmedFrame = Time.frameCount; }
        public static void Disarm() => Armed = "";

        /// <summary>The armed skill when it belongs to <paramref name="slot"/>, else "".</summary>
        public static string Equipped(ArtSlot slot) => Armed != "" && SlotOf(Armed) == slot ? Armed : "";

        /// <summary>Weapon Art skills (Katana only) vs Off-hand Art skills; decides which hand's gate applies.</summary>
        public static ArtSlot SlotOf(string id) => id == ArtId.ChargedSlash || id == ArtId.BladeThrow ? ArtSlot.Weapon : ArtSlot.Offhand;

        private static readonly Dictionary<string, Func<float>> cooldowns = new();

        /// <summary>Optional read-only cooldown source for the panel (seconds left); Arts without a cooldown omit it.</summary>
        public static void RegisterCooldown(string id, Func<float> remaining) => cooldowns[id] = remaining;
        public static float CooldownRemaining(string id) => cooldowns.TryGetValue(id, out var f) ? f() : 0f;

        /// <summary>A15.3: maps the physical grabbers to main/off hand (left-handed swaps them). Pure.</summary>
        public static void Hands(bool leftHanded, bool rightGrab, bool leftGrab, out bool main, out bool off)
        {
            main = leftHanded ? leftGrab : rightGrab;
            off = leftHanded ? rightGrab : leftGrab;
        }

        /// <summary>Weapon Art needs the sword in the main hand and a Katana or Double Katana loadout (A15.18);
        /// Off-hand Art needs an empty off hand, on any weapon. Pure.</summary>
        public static bool CanFire(ArtSlot slot, bool mainHolding, bool offHolding) =>
            slot == ArtSlot.Weapon ? mainHolding && WeaponId.AllowsWeaponArt(RunState.LoadoutId) : !offHolding;

        /// <summary>Why a press on <paramref name="slot"/> would be refused, or null when it fires. Pure.</summary>
        public static string RefusalReason(ArtSlot slot, bool mainHolding, bool offHolding, bool blocked, string equipped, Func<string, bool> registered)
        {
            if (blocked) return "modal blocked (menu/boon panel open)";
            if (!CanFire(slot, mainHolding, offHolding))
            {
                if (slot == ArtSlot.Offhand) return "off hand not empty";
                return mainHolding ? "loadout doesn't allow Weapon Art" : "weapon not in main hand";
            }
            if (string.IsNullOrEmpty(equipped)) return "no Art equipped in slot";
            return registered(equipped) ? null : $"Art id '{equipped}' not registered";
        }

        /// <summary>Runs the slot's equipped skill if the hand gate allows and one is registered.</summary>
        public static bool TryFire(ArtSlot slot, bool mainHolding, bool offHolding)
        {
            string refusal = RefusalReason(slot, mainHolding, offHolding, Blocked, Equipped(slot), k => skills.ContainsKey(k));
            if (refusal != null) { Debug.Log($"[Arts] {slot} Art refused: {refusal}"); return false; }
            string id = Equipped(slot);
            var activate = skills[id];
            activate();
            return true;
        }
    }

    /// <summary>P4-04: small shared lookups for the skill components on the rig root.</summary>
    internal static class SkillRig
    {
        /// <summary>AbilityHaste-scaled cooldown factor for <paramref name="mods"/> (1 with no mods).</summary>
        public static float CooldownScale(PlayerCombatModifiers mods) =>
            PlayerCombatModifiers.CooldownScale(mods != null ? mods.Boon(BoonEffectKind.AbilityHaste) : 0f);

        /// <summary>Hand velocity in real m/s. HandVelocityTracker divides by the (slow-mo scaled)
        /// fixedDeltaTime, so it reads 1/timeScale too fast under slow-mo; 0 while paused.</summary>
        public static Vector3 RealVelocity(HandVelocityTracker t) =>
            t != null ? t.LinearVelocity * Mathf.Max(0f, Time.timeScale) : Vector3.zero;
    }
}
