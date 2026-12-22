# Game Design Principles

## Ronin7 specifics

- **Structure:** roguelike only. A run is 3 sectors x 5 nodes
  = 15 nodes (~25 min, sized for VR session comfort). Permadeath, boons between rooms. Boot room is
  `Phase6_Boot` (`RunDirector` on its `Game` object beside `GameFlowManager`); combat is
  `RunArena.unity`, with biome room shells loaded additively by `RunArenaController.LoadShell`.
- **Spec is law:** `Project/Docs/Roguelike-Design.md`, including its numbered Amendments, which
  override the original sections. Phase plan and bug table: `Project/Docs/Roguelike-Roadmap.md`.
  Read the amendments before changing run, boon, currency or save behaviour.
- **Currencies:** Echoes (meta, persisted in `meta.json`, via `MetaSaveData`) and Shards (in-run, `RunSnapshot`). Mid-run resume via `run.json`.
- **Content is data:** boons in `Data/Boons/` (+ catalog), spawn table and room library in
  `Data/Roguelike/`, enemy stat blocks in `EnemyDefinition` assets, baked enemies in
  `Prefabs/Roguelike/Enemies/`. The 5 player abilities (Overdrive, PhaseStep, WeakpointSight,
  Unbroken, Mirror) are the Epic-tier boons.
- **Melee model:** `Combat/BladeDamager.cs` uses EMA-smoothed swing speed (damage saturates around
  6 m/s) plus swept pass-through hits (once per enemy per swing). Enemies have `PostureMeter`
  (break-only stagger) and per-hit flinch (`FlinchTiming`, cancels windup).
- **Standing user decisions:** no cap on simultaneous attacking enemies (attack-slot cap rejected).
  Pacing, density and run length are tuned in-headset, not by editor feel.
