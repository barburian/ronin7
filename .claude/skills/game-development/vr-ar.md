# VR/AR Development

## Ronin7 specifics

- **Targets:** Meta Quest (standalone) + PCVR via OpenXR. Hold the **90 FPS floor / 11.11 ms** budget.
- **Per-tier rendering:** Quest drops HQ bloom filtering and motion blur; PCVR keeps them. Don't
  re-enable blur in VR.
- **No camera shake** — it causes judder/sickness. Combat impact comes from `Haptics`,
  `AudioDirector` stingers, and reticle hit-confirm in `CombatFeedbackController`, never shake.
- **Locomotion:** `Player/ContinuousLocomotion.cs` with teleport/snap-turn + comfort vignette;
  respect its posture state guard.
- **Quest refresh:** 90 Hz. Snap turn is the first-launch default; comfort rating is Moderate.
- **Head tracking:** never save a scene with the head camera's `PoseFollower` disabled or moved
  (that shipped a broken build once; guarded by `HeadTrackingSceneTests`).
- World scale is **1 unit = 1 m**: enemies, blades and props must measure true to life.

