using Ronin7.Combat;
using Ronin7.Core;
using Ronin7.Player;
using UnityEngine;

namespace Ronin7.Flow
{
    /// <summary>P11-01a: the per-rig combat wiring shared by RunDirector (post-scene-load) and the Training area:
    /// equips the loadout and adds the Y skill panel + the three weapon-active controllers. Idempotent.
    /// Run-only setup (boons, death interceptor, snapshot) stays in RunDirector.</summary>
    public static class RigCombatSetup
    {
        public static void Wire(GameObject rig, WeaponDefinition[] weapons, string loadoutId)
        {
            RunDirector.ApplyLoadout(rig.transform, weapons, loadoutId);
            // P10-02c1: the Y skill panel (+ its views, which find it on the same object) lives on the rig.
            if (!rig.TryGetComponent<SkillPanelController>(out _))
            {
                rig.AddComponent<SkillPanelController>();
                rig.AddComponent<SkillPanelView>();
                rig.AddComponent<GesturePopup>();
            }
            if (!rig.TryGetComponent<SpiritBladeController>(out _)) rig.AddComponent<SpiritBladeController>(); // P10-04a
            if (!rig.TryGetComponent<ShieldBashWaveController>(out _)) rig.AddComponent<ShieldBashWaveController>(); // P10-04b
            if (!rig.TryGetComponent<RapidLashController>(out _)) rig.AddComponent<RapidLashController>(); // P10-04c
            HeldGearCarry.Restore(rig.transform);
        }
    }
}
