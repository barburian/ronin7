# Ronin7

VR "Space Samurai" roguelike. Unity **6000.5.0f1**, URP, OpenXR targeting **Meta Quest + PCVR**.
The story campaign and space-flight layer were removed 2026-11-16 (last commit with them: tag
`story-campaign-final`); the run loop is the only game.
World scale is **1 unit = 1 meter** (VR — never break this). Most editor work runs through the
`ai-game-developer` MCP against the live editor.

## Architecture

C# source lives under `Project/Assets/Ronin7/Scripts/<Area>/`, split into modular assemblies
(`Ronin7.*.csproj` at `Project/` root). Put new gameplay code in the owning assembly.

| Assembly | Folder | Owns |
|---|---|---|
| `Ronin7.Core` | `Scripts/Core` | `SaveSystem` (atomic write, `meta.json` + `run.json` only), `RendererTint` (MaterialPropertyBlock batching), `Roguelike/` (`RunState`, `MetaProgression`, `RunSnapshot`, boons/skills tables) |
| `Ronin7.Combat` | `Scripts/Combat` | `BladeDamager` (EMA swing-speed damage), `Health` (`Scripts/Combat/Health.cs`) |
| `Ronin7.Player` | `Scripts/Player` | `ContinuousLocomotion`, `Haptics`, `CombatFeedbackController`, `ComfortVignette`, weapon/skill controllers (`SkillCooldown`) |
| `Ronin7.Enemies` | `Scripts/Enemies` | `Enemy`/`MeleeAttacker`, `EnemyDefinition`, `Projectile` + `ProjectilePool`, `RangedEnemy` |
| `Ronin7.World` | `Scripts/World` | room hazards, NPC walk/talk rig, `TurntableRotator` |
| `Ronin7.Audio` | `Scripts/Audio` | `AudioDirector`, `SettingsPanel`/`SettingsService` |
| `Ronin7.Flow` | `Scripts/Flow` | `GameFlowManager` (scene transitions), `Roguelike/` (`RunDirector`, panels), `MainMenuController` |
| `Ronin7.Editor` | `Scripts/Editor` | editor tooling: `Roguelike/` builders + additive scene patchers (`RoguelikeEntryPointPatcher`), `Art/`, `Perf/` |

Tests: `Ronin7.Tests.EditMode` and `Ronin7.Tests.PlayMode`. The EditMode suite is the gate.
Scenes (all in Build Settings, nothing else exists): `Phase6_Boot` (main menu + Shrine) →
`RunArena` + `Rooms/<Biome>/Room_<Biome>_NN_{8m,11m}` (18 rooms, 3 biomes) and `Training`.

## Build / Run / Test

EditMode gate (baseline: **2091 tests green, 0 skips** at `roguelike` v0.15.0, commit `5268fdc8`; PlayMode: **22/22 green**; run it via the `test-gate` skill). The drop from 2461 is the deleted campaign/ship tests, not regressions:

```
Unity.exe -runTests -batchmode -projectPath "Project" -testPlatform EditMode -testResults res.xml
```

**Windows gotcha:** `Unity.exe` forks the editor and the launcher returns early. Wait for the
`res.xml` results file, not the launcher's exit code. PlayMode tests need a graphics device.

## Before any Quest build: check what the player will actually see

Tests and `adb logcat` only prove shaders load. They cannot catch a frame that is correctly shaded but wrong (all black, pink, too dark). In 2026-10 a "fixed" build went to the headset all black because nobody rendered the scene at Quest settings first. Whatever the task asks you to check, ALSO do a real pre-build check you can run yourself:

- Render the build's scenes in-editor at the **Mobile quality tier** (`Mobile_RPAsset`), loaded the way the build loads them (`Phase6_Boot` → `RunArena`). Render `Camera.main` → RenderTexture through the full URP post stack (see the memory note on game-view capture), then measure mean luminance and magenta ratio, and look at the PNG.
- For any visual fix, render the **whole scene** (arena + enemies), not just the changed object, at both the PC and Quest tiers.
- If an automated arena render check exists in the test suite or the editor menu, run it before building.
- In-editor there is no HMD pose: Camera.main sits at y=0 inside the floor with hand meshes over the lens and renders ~black. Raise the camera's local Y to ~1.6 m (or hide XR Origin renderers) and freeze time the same tick enemies spawn before measuring.
- Only device-only causes (Vulkan, multiview, HDR on device) should ever need the headset to find. Say so when that's the case.

## Working through the MCP

The `ai-game-developer` MCP is the primary way to inspect and modify the running editor. Reach for
the dedicated Unity skill over `script-execute`-everything:

- Scenes: `scene-open`, `scene-get-data`, `scene-list-opened`, `scene-save`
- Objects: `gameobject-find`, `gameobject-component-get/modify/add`
- Code: `script-read`, `script-update-or-create`; `script-execute` runs arbitrary C# in-editor
- Diagnostics: `console-get-logs`, `screenshot-game-view`/`-camera`, `profiler-*`, `tests-run`

## VR constraints (non-negotiable)

- **90 FPS floor** = 11.11 ms frame budget. A single dropped frame is visible judder.
- **No camera shake** — induces sickness. Combat feel comes from haptics/audio/reticle, not shake.
- Per-tier rendering: Quest drops HQ bloom filtering and motion blur; PCVR keeps them.
- Locomotion: teleport / snap-turn with comfort vignette; respect the `ContinuousLocomotion` posture guard.
- Large, readable UI; everything scaled to real arm reach.

## Known pitfalls / current handoff

- **Never rebuild a shipped scene** (Boot, RunArena, Rooms, Training): the builders are one-shot and
  a rebuild wipes post-build patches. Patch additively through a `RoguelikeEntryPointPatcher` menu
  (open → mutate → save), and fix the builder source as well.
- **Orphan assets:** `Project/Docs/Phase0-Orphan-Report.md` lists `Data/*.asset` and voice clips left
  unreferenced after the campaign purge; ~288 material variants are regenerable via
  `Editor/Art/ArtGenerationMenu`. Reversible cleanup only — **do not auto-delete.**
- **New character bodies: arms must be free (arm-tearing rule, 2026-12-21).** Image→3D welds whatever touches, and a welded
  arm drags the coat or leg along on every attack. No rig, weight or pose fix repairs it. For every new or regenerated body:
  1. **Image:** arms held out about 45 degrees, clear background visible between each arm/hand and the body, down to the hips.
     Nothing may bridge the gap: no holster or pouch at the hand, no coat, cape or sleeve touching the arm, hands empty.
     Look at the image and fix it BEFORE paying for the 3D step.
  2. **Mesh:** look at front, side and back. If an arm is joined to the torso, coat or leg, reject it; don't rig it.
  3. **Attack test before wiring it into the game:** rig it, run the real attack in play mode (live AI, not a posed preview) and
     look at windup, strike and any charge, front and side. Any sheet or panel stretching from the arm = rejected.
  4. A body that fails is never shipped with toned-down poses as the fix. Tell the user, with the picture.
- **MeshColliders:** none in the shipped scenes (all primitive colliders). Reject any import that
  introduces one (e.g. FBX "Generate Colliders").
- **Batch test runs** used to leave a corrupted fixed timestep in `ProjectSettings/TimeManager.asset`;
  `TimeScaleArbiter.ResetForTests` now restores it. If that file shows modified after a gate, do not
  commit it.
- **Combat juice** infra exists (`CombatFeedbackController`, `Haptics`, `AudioDirector`) — needs
  tuning on hardware, no camera shake.
- **Reuse, don't reinvent:** `ProjectilePool` (pooling), `RendererTint` (MPB batching), `SaveSystem`,
  `Health.Active` (static registry — no per-frame `FindObjectsByType`), `SkillCooldown` (skill
  timers), `LightBudget.ShouldAnimate` (Quest-tier decorative-light gating).

## Conventions

- Respect assembly boundaries; new code goes in the owning `Ronin7.*` asmdef.
- Add EditMode tests for pure logic — the suite is the gate that must stay green.
- Follow the global Karpathy guidelines: surgical changes, simplest solution, surface assumptions.

## Skills to reach for

- `code-review` / `simplify` on a diff before committing C# changes; `verify` / `run` to confirm
  a change works in the actual editor/headset, not just tests.
- `quest-render-check` skill before any player build or visual change; `test-gate` skill for the EditMode/PlayMode gate.
- `game-development` skill (`.claude/skills/game-development/`) routes to `vr-ar`, `3d-games`,
  `game-design`, `game-art`, `game-audio` sub-skills with Ronin7-specific notes.
- Day-to-day editor work: the Unity MCP skills listed above.

## Pointers

- `Project/Docs/INDEX.md` — map of design/handoff docs (current vs `Docs/Archive/`)
- `Project/Docs/Roguelike-Design.md` — run-mode API contract + amendments
- `Project/Docs/Roguelike-Roadmap.md` — phase plan, export gates, bug ledger
- `story ouput/00_STORY_BIBLE.md` — narrative lore (note: folder name is misspelled)

## graphify

This project has a knowledge graph at graphify-out/ with god nodes, community structure, and cross-file relationships.

Rules:
- For codebase questions, first run `graphify query "<question>"` when graphify-out/graph.json exists. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts. These return a scoped subgraph, usually much smaller than GRAPH_REPORT.md or raw grep output.
- If graphify-out/wiki/index.md exists, use it for broad navigation instead of raw source browsing.
- Read graphify-out/GRAPH_REPORT.md only for broad architecture review or when query/path/explain do not surface enough context.
- After modifying code, run `graphify update .` to keep the graph current (AST-only, no API cost).

### Model routing
- Opus 5.5: architecture, hard bugs, review
- Sonnet 5.5: edits, tests, docs, refactors
- Haiku 5.5: lookups and summaries
- Pass `model` on every agent call

### Delegation
- One sub-agent per task, plan first
- Run independent sub-agents in parallel
- Read the report, never the files
