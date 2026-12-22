---
name: quest-render-check
description: "Ronin7 pre-build render check: render the real arena at Quest (Mobile_RPAsset) and PCVR tiers through full URP post-FX, measure luminance, magenta and draw budgets, and look at the PNGs. Use before ANY Quest/PC player build, after any visual/shader/material/lighting change, or when asked to check what the player will see."
---

# Quest render check

Tests and logcat only prove shaders load. This proves the frame is not black, pink or over budget.
The tool already exists: `Ronin7.Editor.PerfBudgetProbe` (`Scripts/Editor/Perf/`). Don't write a new one.

## Steps

1. **Editor up.** Agents may launch it: `"C:\Program Files\Unity\Hub\Editor\6000.5.0f1\Editor\Unity.exe" -projectPath "D:\ronin7\Project"`, then wait for the MCP.
   Use `ai-game-developer` `script-execute`; if it shows no engine, use `unity-mcp` `Unity_RunCommand`.
2. **Load it the way the build does:** open `Assets/Ronin7/Scenes/Phase6_Boot.unity`, enter play mode,
   wait until `RunDirector.Instance != null`, then `RunDirector.Instance.StartRun(2026u)` (fixed seed
   so runs compare). `RunArena` loads.
3. **Run the probe:** `PerfBudgetProbe.Run("<label>", minEnemies: 1)`. It returns at once. It waits for
   enemies, makes the player invulnerable, freezes time, raises the camera to 1.6 m and captures both tiers.
4. **Poll** `Project/Logs/PerfProbe/report.md` for the line `done: <label>` (hard time limit ~3 min;
   `aborted:` means play mode exited).
5. **Read the verdict row per tier** and **Read both PNGs** (`Logs/PerfProbe/<label>_Mobile.png`, `_PC.png`).
   Thresholds live in `PerfBudget.cs`: luma >= 0.03, magenta <= 0.001, Quest 3 175 draws / 50 SetPass,
   PCVR 600 / 150. Look at the image even when the numbers pass.
6. **Exit play mode.** Then `git checkout` the churn play mode leaves behind:
   `Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset` and the
   `antiAliasing` change in `ProjectSettings/QualitySettings.asset`. Only revert those if this run made them.

**Boss / worst case (G6):** `PerfBudgetProbe.SetDevDefine(true)`, recompile, reach the boss node,
call `DevRunTools.SpawnG6WorstCase()`, probe with a new label, then **always** `SetDevDefine(false)`.

## Known false alarms

- **Pink-blotched enemies** right after spawn: the 0.6 s spawn-in dissolve (`EnemyPBR_Dissolve.mat`)
  got frozen mid-effect. Re-capture about 1 s later. If it's still pink, it's a real shader failure.
- **White boss**: phase-change hit flash (`_FlashAmount` 1) frozen by the probe. Not a bug.

## Never

- Never save a scene or bake lighting while the camera is posed. The probe disables `PoseFollower`
  and moves Camera.main, which is only safe because it runs in play mode and reverts on exit. An
  edit-mode setup that did this then saved shipped a build where the world followed the head.
  Exit play mode first; in edit mode, restore `PoseFollower.enabled` and local (0,0,0) before any save.
- Never call it clean on numbers alone. And say so when a remaining risk is device-only
  (Vulkan, multiview, HDR on device): only the headset can rule those out.

## Report

One table: tier | draws | SetPass | luma | magenta | verdict, plus both PNG paths and anything odd you saw.
