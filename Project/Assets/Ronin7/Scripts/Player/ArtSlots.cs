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
    /// P4-03: P10-02c1: only the skill armed from the panel counts as equipped; P10-03: Arts cast on their gesture alone while armed.
    /// </summary>
    public static class ArtSlots
    {
        /// <summary>P4-04 modal gate: true while a boon/choice panel, the pause menu or the run summary is up.
        /// Set by RunDirector (Flow), which owns those panels. Null = never blocked.</summary>
        public static Func<bool> ModalOpen;

        public static bool Blocked => ModalOpen != null && ModalOpen();

        /// <summary>True when <paramref name="id"/> is the Art equipped in <paramref name="slot"/>.</summary>
        public static bool IsEquipped(ArtSlot slot, string id) => Equipped(slot) == id;

        /// <summary>P10-02c1: the one skill picked from the Y panel, castable once; "" when nothing is armed.</summary>
        public static string Armed { get; private set; } = "";

        public static void Arm(string id) => Armed = id ?? "";
        public static void Disarm() => Armed = "";

        /// <summary>The armed skill when it belongs to <paramref name="slot"/>, else "".</summary>
        public static string Equipped(ArtSlot slot) => Armed != "" && SlotOf(Armed) == slot ? Armed : "";

        /// <summary>Weapon Art skills (Katana only) vs Off-hand Art skills; decides which hand's gate applies.</summary>
        public static ArtSlot SlotOf(string id) => id == ArtId.ChargedSlash || id == ArtId.BladeThrow ? ArtSlot.Weapon : ArtSlot.Offhand;

        private static readonly Dictionary<string, Func<float>> cooldowns = new();

        /// <summary>Optional read-only cooldown source for the panel (seconds left); Arts without a cooldown omit it.</summary>
        public static void RegisterCooldown(string id, Func<float> remaining) => cooldowns[id] = remaining;
        public static float CooldownRemaining(string id) => cooldowns.TryGetValue(id, out var f) ? f() : 0f;

        /// <summary>Weapon Art needs the sword in the main hand and a Katana or Double Katana loadout (A15.18);
        /// Off-hand Art needs an empty off hand, on any weapon. Pure.</summary>
        public static bool CanFire(ArtSlot slot, bool mainHolding, bool offHolding) =>
            slot == ArtSlot.Weapon ? mainHolding && WeaponId.AllowsWeaponArt(RunState.LoadoutId) : !offHolding;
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
