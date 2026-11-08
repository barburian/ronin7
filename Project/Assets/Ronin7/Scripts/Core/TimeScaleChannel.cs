namespace Ronin7.Core
{
    /// <summary>
    /// Stable owner keys for a <see cref="TimeScaleArbiter"/> request. Add a new entry whenever a new
    /// effect wants to slow time instead of writing <c>Time.timeScale</c>/<c>Time.fixedDeltaTime</c>
    /// directly — see the arbiter's class doc for why that direct-write pattern corrupts overlapping
    /// effects.
    /// </summary>
    public enum TimeScaleChannel
    {
        /// <summary><c>Ronin7.Player.OverdriveController</c>'s Ch9 hyper-reflex burst.</summary>
        Overdrive,

        /// <summary><c>Ronin7.Player.CombatFeedbackController</c>'s brief deflect slow-mo.</summary>
        DeflectSlowMo,

        /// <summary><c>Ronin7.Flow.RunPauseController</c>: scale 0 while the run is paused (focus loss,
        /// headset off, Menu button). Appended — this enum is append-only.</summary>
        Pause,

        /// <summary><c>Ronin7.Flow.WeaknessTeach</c> (BUG-39): 0.5x for 0.4 s real time on the first exploit of
        /// each weakness kind in a save. Appended.</summary>
        WeaknessTeach,

        /// <summary><c>Ronin7.Player.ZanshinController</c> (P4-04 S3): 0.4x for 0.6 s real time after a
        /// perfect parry. Appended.</summary>
        Zanshin,

        /// <summary><c>Ronin7.Core.SkillPanelLogic</c> (P10-02): 0.15x while the Y skill panel is open and until the
        /// picked gesture finishes, then a 0.2 s real-time ramp back. Appended.</summary>
        SkillPanel,
    }
}
