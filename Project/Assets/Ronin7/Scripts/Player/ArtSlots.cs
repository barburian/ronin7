using System;
using System.Collections.Generic;
using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Enemies;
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

        /// <summary><see cref="CooldownScale"/> for a cast skill: 0 when P12-02 Echoing Scroll spares this cast. It rolls on every call,
        /// and only the call of the frame that casts counts, so the chance per cast stays exact.</summary>
        public static float CastCooldownScale(PlayerCombatModifiers mods) => CastCooldownScale(mods, UnityEngine.Random.value);

        internal static float CastCooldownScale(PlayerCombatModifiers mods, float roll) =>
            roll < RunState.RelicValue(RelicId.EchoingScroll) ? 0f : CooldownScale(mods);

        /// <summary>Hand velocity in real m/s. HandVelocityTracker divides by the (slow-mo scaled)
        /// fixedDeltaTime, so it reads 1/timeScale too fast under slow-mo; 0 while paused.</summary>
        public static Vector3 RealVelocity(HandVelocityTracker t) =>
            t != null ? t.LinearVelocity * Mathf.Max(0f, Time.timeScale) : Vector3.zero;

        /// <summary>Horizontal distance from <paramref name="from"/> to <paramref name="target"/>, or -1 when it is farther
        /// than <paramref name="range"/> or more than <paramref name="halfAngleDeg"/> off <paramref name="forward"/>. Pure.</summary>
        public static float FlatReach(Vector3 from, Vector3 forward, Vector3 target, float halfAngleDeg, float range)
        {
            Vector3 to = target - from;
            to.y = forward.y = 0f;
            return to.magnitude <= range && Vector3.Angle(forward, to) <= halfAngleDeg ? to.magnitude : -1f;
        }

        /// <summary>Closest living enemy inside the cone (180 = all around); null when there is none.</summary>
        public static Enemy NearestEnemy(Vector3 from, Vector3 forward, float halfAngleDeg, float range)
        {
            Enemy best = null;
            float bestDist = float.MaxValue;
            var all = Health.Active;
            for (int i = 0; i < all.Count; i++)
            {
                var h = all[i];
                if (h == null || !h.IsAlive) continue;
                float d = FlatReach(from, forward, h.transform.position, halfAngleDeg, range);
                if (d < 0f || d >= bestDist || !h.TryGetComponent(out Enemy e) || e.Submerged) continue;
                best = e;
                bestDist = d;
            }
            return best;
        }
    }

    /// <summary>The fastest velocity seen in the last one to two <see cref="Bucket"/>s: a hand brakes while its grip opens,
    /// so the release instant alone reads too slow. Pure.</summary>
    internal struct PeakVelocity
    {
        public const float Bucket = 0.15f;
        private Vector3 previous, current;
        private float bucketStart;

        public Vector3 Sample(Vector3 v, float now)
        {
            if (now - bucketStart > Bucket)
            {
                previous = now - bucketStart > 2f * Bucket ? Vector3.zero : current;
                current = Vector3.zero;
                bucketStart = now;
            }
            if (v.sqrMagnitude > current.sqrMagnitude) current = v;
            return current.sqrMagnitude > previous.sqrMagnitude ? current : previous;
        }
    }
}
