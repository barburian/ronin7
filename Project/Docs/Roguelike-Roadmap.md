# Ronin7 Roguelike — Review & Phased Implementation Roadmap

**Date:** 2026-10-11 · **Branch:** `roguelike` (never `main`) · **Targets:** Meta Quest 2/3/3S/Pro (Android, IL2CPP, Vulkan) + PCVR (Win64, OpenXR)
**Source:** five parallel read-only reviews of the working tree (enemies & weaknesses; skills, boons & stats; run flow & UX; graphics & performance; export, audio, comfort & everything else).
**Contract:** `Roguelike-Design.md` (incl. Amendments 1–10) stays authoritative. Where this roadmap changes behaviour it says so and the amendment must be appended when the change lands.

Paths are relative to `Project/Assets/Ronin7/` unless they start with `Project/`.

---

## How to read this

- **Part A** is the review: what exists today, with the bugs found.
- **Part B** defines the **Export Gate**. Every phase ends by passing it, so the game is shippable after each phase.
- **Part C** has the phases. Each task has an ID, the files it touches, step-by-step instructions, the tests to add, and acceptance criteria.
- **Part D** lists the decisions only you can make. Each has a recommended default, and the plan assumes that default.

Phase order and why:

| Phase | Theme | Why this order |
|---|---|---|
| **0** | Ship-safe: export blockers and data-loss bugs | Nothing else counts if a run erases the campaign save or the Quest build fails store checks |
| **1** | Combat foundation and balance | Every later feature (weaknesses, stats, boons) hooks into the damage pipeline, so it has to be correct first |
| **2** | Run flow and the meta loop | Completes the core roguelike loop: spend Echoes, branching map, readable rooms |
| **3** | Enemy diversity and weaknesses | Built on the Phase 1 damage filter |
| **4** | Player stats, skills and boon expansion | Built on the Phase 1 stat slots and the Phase 3 events |
| **5** | Graphics: "details everywhere" | Art is spent on a stable game, and the perf budget is measured on what will actually ship |
| **6** | Audio, comfort, accessibility, narrative, store submission | Release polish |
| **7** | v0.7.0 playtest bug fixes (BUG-48..53) | Cheap, and later phases build on skills, boons and room clear working |
| **8** | Enemy combat language: weapons, attack patterns, telegraphs, shields | Sectors need the rosters |
| **9** | Player weapons + select: Katana, Double Katana, Polearm + Shield, Whip | Skills are per weapon (D-18), so the weapons come first (user 2026-11-05) |
| **10** | Player skills + left-hand skill panel (Y) | Co-designed with the user; each weapon carries 2 actives, so it needs P9 |
| **11** | Permanent Relics vs in-run boons | Independent; can run alongside P10 |
| **12** | 9 sectors (1 unique biome each), branching sector choice | Biggest, art-bound; needs P8 rosters |
| **13** | Dialogue and robot-with-soul voice | Slots in anywhere |

Effort in engineer-days (rough, one person with agents): P0 ≈ 4–5, P1 ≈ 6–8, P2 ≈ 8–10, P3 ≈ 10–12, P4 ≈ 10–14, P5 ≈ 15–25 (art-bound), P6 ≈ 6–8.

---

# PART A — Review: the current state

## A1. What exists and works

- **Run structure:**
  - 3 sectors × 5 nodes, linear: `[Combat, roll, roll, Forge, Boss]`.
  - Deterministic from a seed (`RunRng`, golden vectors).
  - Permadeath.
  - Echoes are persisted in `meta.json`, separate from the campaign `SaveData`.
- **Save:**
  - `SaveSystem` writes atomically and keeps a `.bak` fallback.
  - `RunSnapshot` (`run.json`) is written on every node entry.
  - The boot menu offers RESUME RUN / ABANDON RUN.
- **Combat:**
  - `BladeDamager`: EMA swing-speed damage, swept pass-through, once per enemy per swing.
  - Parry, perfect parry and blade clash.
  - `PostureMeter` (break → stagger).
  - Per-hit flinch (`FlinchTiming`).
  - Directional hit haptics and a vignette flash. These are scripted, but see the bugs below: they are not active in RunArena.
- **Abilities:** 5 abilities (Weakpoint Sight, Overdrive, Phase Step, Unbroken, Mirror), granted by Epic boons.
- **Boons:** 15 boons (7 Common, 3 Rare, 5 Epic), a 3-choice world panel, reroll tokens, and a 60 s auto-pick fallback.
- **Content:** 14 baked Tripo enemy prefabs plus a wrist HUD on the left controller.
- **Tests:** EditMode baseline **1281/1281**, PlayMode 70/70. Both need re-running against the uncommitted working tree.

## A2. Bugs found (ranked)

| ID | Sev | Bug | Where | Fixed in |
|---|---|---|---|---|
| BUG-01 | CRITICAL | Starting a run autosaves a **blank `CampaignState` over the player's campaign slot** on every node arrival (15× per run). The `.bak` rolls to blank as well. | `Flow/GameFlowManager.cs:361` (`ShouldAutosaveOnArrival`) | P0-01 |
| BUG-02 | CRITICAL | **Forge and Treasure fully heal** the player. `RunArenaController.Start` clears zero-enemy rooms *before* `onLoaded` restores the carried HP, so the reward reads the rig's prefab HP. | `RunDirector.cs:323-332, 551-555`; `RunArenaController.cs:83-94` | P0-02 |
| BUG-03 | CRITICAL | **No pause and no focus-loss handling.** With the Quest menu open or the headset off, enemies keep attacking, and the 60 s boon fallback auto-picks while suspended. This is a Meta VRC failure. | none exists | P0-03 |
| BUG-04 | HIGH | **No way out of a run** except death, a win, or killing the app. `AbandonRun()` has no caller. An enemy stuck out of bounds soft-locks the run. A future Return-to-Menu would leave `InRun == true` and dead-lock ENTER THE FRACTURE. | `RunDirector.cs:146,162,188` | P0-04 |
| BUG-05 | HIGH | **`CombatFeedbackController`, `HeartbeatHaptics`, `BladeClashFeedback` and `SettingsPanel` are missing from RunArena.** That removes hit haptics, the deflect slow-mo, the hit flash (the only off-screen hit cue) and in-run settings. | `Editor/Roguelike/RoguelikeArenaBuilder.cs:69-108` | P0-05 |
| BUG-06 | HIGH | **Post-processing never renders** in RunArena or the boot menu. The cameras have no `UniversalAdditionalCameraData`. Quest still pays for HDR and MSAA intermediates but gets no bloom or grade. | `Scenes/RunArena.unity`, `Phase6_Boot.unity`, `Editor/XRRigBuilder.BuildRig` | P0-06 |
| BUG-07 | HIGH | **Quest 90 Hz and foveation calls are no-ops.** They use `Unity.XR.Oculus` APIs while only the OpenXR loader is active. The `shadowDistance` clamp also does nothing, because URP reads the pipeline asset. | `Flow/QualityBootstrap.cs` | P0-07 |
| BUG-08 | HIGH | `Dream_Ghost_Manifestation` (elite) uses `Ch11DreamingArchive`: **1 HP, 0 dmg, 0 speed, cooldown 999**. It is an inert free kill. | `Data/Roguelike/EnemySpawnTable.asset:~67`; `Editor/Roguelike/RoguelikeDataBuilder.cs` | P0-08 |
| BUG-09 | HIGH | **Elite rooms are easier than Combat rooms in sector 0**: one trash mob at ×1.15, versus 3–4 trash mobs. Elite also pays more. | `RunScaling.EnemyCount`, `WaveComposer.Compose` | P1-09 |
| BUG-10 | HIGH | **Inverted boss curve.** Final boss Maelgorn ≈ 572 HP / 30 dmg; sector-0 Warden ≈ 568 HP / 37 dmg. Maelgorn phases 2 and 3 are never used. | `RunScaling`, `EnemySpawnTable.BossEntry` | P1-10 |
| BUG-11 | HIGH | **Universal attack lockout.** Any hit during Windup cancels the attack, and re-flinch immunity is only 0.4 s. Waggling the blade every 0.5 s stops *every* enemy, bosses included, from ever attacking. (You deferred the general fix; P1-04 fixes it per type only.) | `MeleeAttacker.cs:353-375`, `Enemy.cs:37` | P1-04 |
| BUG-12 | HIGH | **Weakpoint Sight is a free, permanent 2× damage toggle**: no cost, no duration, no cooldown. | `Player/WeakpointSight.cs:41,79-92` | P1-06 |
| BUG-13 | HIGH | **Unbroken resets every node**: about 14 lethal saves per run. The interceptor also spends Second Wind *before* the free Unbroken, and `ReviveFraction` stays at 0.3 after Second Wind is spent. | `Player/UnbrokenWard.cs:45`; `RunDirector.cs:741-743` | P1-07 |
| BUG-14 | HIGH | **Epic "Grant ability" boons can be dead picks.** `AbilityAccess.Has` also returns true for abilities unlocked by the campaign. | `Core/Roguelike/AbilityAccess.cs:15`; `BoonOfferPicker.Pick` | P1-08 |
| BUG-15 | HIGH | **Echoes cannot be spent.** `TrySpend` and `SetUpgradeLevel` have no callers, so meta-progression does not exist yet. | `Core/Roguelike/MetaProgression.cs` | P2-01 |
| BUG-16 | HIGH | **The boon panel follows head position but never rotation.** Turn >90° and it ends up behind you, mirrored and unclickable. Looking down pushes it into the floor. | `Flow/Roguelike/BoonOfferPanel.cs:94` | P1-13 |
| BUG-17 | MED | **The enemy telegraph tint is a no-op on art enemies.** `RendererTint` writes `_BaseColor`/`_Color`; the glTFast shader reads `baseColorFactor`. **Status:** the colour/rim, haptic and audio telegraph landed in this fix; the attack animation part is tracked by P1-15. | `Core/RendererTint.cs` | P1-11 |
| BUG-18 | MED | **Posture does not scale.** `postureMaxFraction = 0` everywhere, so posture breaks at a flat 100: trivial on bosses, irrelevant on trash. | all `EnemyDefinition` assets; `Enemy.cs:61-65` | P1-05 |
| BUG-19 | MED | The heal-it-back "weakness" pattern (story `DreamPhantom` etc.) cannot block a lethal hit, because `Current = 0` is set before `Damaged` fires. | `Combat/Health.cs:86-108` | P1-01 (pre-filter) |
| BUG-20 | MED | Combo boons do nothing against single targets, because a same-target hit resets the chain. That makes them dead on every boss. | `Player/ComboMomentumController.cs:93` | P4-05 (Reversal). **Fixed in code `eeeacdc` (Reversal); device check pending.** |
| BUG-21 | MED | **Overdrive inflates blade speed** by 2.86×, because `SmoothSpeed` divides by the slowed `fixedDeltaTime`. Any flick reaches max damage, and the perfect-parry window grows to 0.34 s. | `Combat/BladeDamager.cs:78`, `Core/TimeScaleArbiter.cs:61` | P1-06 |
| BUG-22 | MED | **Rarity weights apply per boon, not per tier**, so adding boons silently changes the tier odds. Epics would vanish once the planned boons are added. | `Combat/Boons/BoonOfferPicker.cs:53-58` | P1-08 |
| BUG-23 | MED | Tripo enemy textures are probably **uncompressed RGBA32**: 3 × 2048² per enemy, roughly 64 MB per type. glTFast sub-assets bypass the TextureImporter. | `Art/Generated/Characters3D/**` | P1-12 |
| BUG-24 | MED | Reinforcement activation runs `FindObjectsByType<Health>()` in the killing-blow frame, which breaks the `Health.Active` rule. Reinforcements also appear at pre-rolled spots, often behind you, with no telegraph. | `Enemies/MeleeAttacker.cs:186,450-455`; `RunArenaController.ActivateFront` | P1-03, P2-08 |
| BUG-25 | MED | **Save edge cases:** discarding an old-version `run.json` loses unbanked Echoes; `MetaSaveData.version` is never checked; `Save()` before `Load()` zeroes `meta.json`; dying during the fade-in loses the run summary. | `RunSnapshot.Read`, `MetaProgression`, `RunDirector.SceneLoadRoutine:670` | P0-09, P2-03 |
| BUG-26 | LOW | Summary off-by-one: "ROOMS CLEARED" counts the room you died in, and BEST DEPTH is 0-based. | `Core/Roguelike/RunSummary.cs:61`; `MetaProgression.cs:76` | P2-03 |
| BUG-27 | LOW | ABANDON RUN sits 9 cm under RESUME RUN with no confirmation, and it immediately starts a new run. | `RoguelikeEntryPointPatcher.cs:89-153` | P0-04 |
| BUG-28 | LOW | The sword lost its roadmap `CyberSword` shader: "Build All Art Prefabs" reverts it to SamuraiToon. On PC (Forward+), custom shaders lack `_CLUSTER_LIGHT_LOOP`, so they get no point lights. | `Prefabs/Art/Sword_Katana.prefab`, `Art/Shaders/*` | P5-04 |
| BUG-29 | MED | Player feels a slight **delay receiving damage** (hit lands, damage/feedback feels late). Investigate only: enemy hit timing vs Active window, Health -> CombatFeedbackController/Haptics/audio path, any frame-delayed event. | `Enemies/MeleeAttacker.cs`, `Combat/Health.cs`, `Player/CombatFeedbackController.cs` | P2-10 |
| BUG-30 | HIGH | **Forge "no effect"** (Phase 2 headset playtest, 2026-10-14): the MEND/TEMPER panel appeared and was clicked, but no effect was visible. Cause unconfirmed. Suspects: MEND heals 60% of *missing* HP (0 at full HP) and shows no amount; TEMPER's +1 reroll is displayed nowhere; or the effect is not applied. | `Flow/Roguelike/` Forge panel; `RunDirector.cs` | P3-00 (TEMPER card: P4-07) (device-confirmed fixed, Phase 3 playtest 2026-10-18: Forge effect visible) |
| BUG-31 | MED | `SceneDebugOverlay` shows a green scene-name label ~0.6 m in front of the player in **release builds** (no `RONIN7_DEV` gate). Still visible to the user. | `Flow/SceneDebugOverlay.cs` | P3-00 |
| BUG-32 | LOW | **Onboarding cannot be re-verified**: the tutorial is skipped when `runsCompleted > 0` (by design, P2-08), so the Phase 2 prompts were never seen in the headset. | `Flow/Roguelike/` onboarding; `MetaProgression` | **Fixed (P6-06)**, pending headset (prompts on a non-first run with Replay Tutorial on). P3-00 (dev reset), P6-06 (Settings toggle) |
| BUG-33 | MED | **One currency name for two things**: the user could not use the Shop because they had spent their Echoes at the Shrine. Design decision D-11: fully separate currencies. | `MetaProgression.cs`, `RunState`, Shop/Shrine/HUD | P4-11. **Fixed in code `549da4c`, `979be03` (Shards / Echoes split, v3 snapshot); device check pending (G5).** |
| BUG-34 | LOW | Hard-coded `LeftHand` haptics ignore `GameSettings.LeftHanded` (P2-09 fixed only `ParryFlowController`). | `Player/CombatFeedbackController.cs`, `AdrenalineFlow`, `BladeClashFeedback`, `HeartbeatHaptics` | P3-00 | Resolved P3-00: not reproducible — all four pulse both hands (side-weighted for hits), handedness-neutral; no code change. Guard test `HapticHand_FollowsLeftHanded` covers the shared `HandednessRig.OffHand` lookup.
| BUG-35 | LOW | `RunRng.ForNode` first draw barely varies across low seeds (seeds 1..64 gave the same Gamble outcome). Needs a seed mix; this changes goldens. | `Core/Roguelike/RunRng.cs` | P4-11 (same snapshot version bump). **Fixed in code `979be03` (fmix32 seed mix, `ForNode_LowSeeds_VaryFirstDraw`); goldens moved with the v3 bump.** |
| BUG-36 | LOW | `BuildMenu`: release and dev Windows builds share `Builds/Windows`; a dev build overwrites `UnityPlayer.dll`. | `Editor/BuildMenu.cs` | P3-00 |
| BUG-37 | LOW | Quest logcat on every RunArena load: "Main Camera does not use a Tracked Pose Driver (Input System)". | `Editor/XRRigBuilder.BuildRig`; RunArena camera | P3-00 (resolved: harmless, camera driven by `PoseFollower`; see P3-00 item 6) |
| BUG-38 | LOW | Drones and bosses still move unsmoothly after P2-11 (humanoids are fine). User report, Phase 2 headset playtest. | `Enemies/MovementSmoothing.cs`, drone/boss behaviours | P3-09 (device-confirmed fixed, Phase 3 playtest 2026-10-18: drone/boss smoothness good) |
| BUG-39 | HIGH | **Weaknesses not discoverable** (Phase 3 headset playtest, 2026-10-18): the user "just swung the sword", noticed occasional higher damage but could not tell why. The diegetic-only tells (glow, cracks, audio, gold sparks vs blue-grey) do not communicate. | `Enemies/WeaknessRules.cs`, P3-03 weakness feedback | P4-00 item 1. **Fixed in code `1c07695`; on-device accept (a fresh player can say why a hit did more damage) pending.** |
| BUG-40 | MED | **Archetypes not visually distinct**: the user never saw a Shield Trooper or Scan Drone, yet Trooper is weight 12 / minDepth 0 (`RoguelikeDataBuilder.cs:60`) and Scan Drone weight 6 / minDepth 4 (`:63`) over a depth-10 run, so they almost certainly appeared unrecognised. Small chance of a spawn bug; unverifiable with the current log. Dream Ghost (minDepth 8, eliteOnly, `:68`) plausibly never rolled; not a finding. Scan Drone design (support enemy buffing others) confirmed unchanged by the user. | `Editor/RoguelikeDataBuilder.cs:60-68`, archetype prefabs/tints | P4-00 item 2. **Fixed in code `1c07695` (marks + art-height fix); on-device accept (user names each archetype) pending.** |
| BUG-41 | MED | `RunLog` is too thin for playtest analysis: only finished runs, total kills only. | `Core/Roguelike/RunLog.cs` | P4-00 item 3. **Done `1c07695`** (`RunLog_RecordsAbandonedRun_AndArchetypeCounts`). |
| BUG-42 | MED | Elite (9 m) and Forge/Shop/Treasure/Event (5 m) rooms showed the greybox: shells exist only at `_8m` / `_11m`, so `PickRoomScene` returned null silently. | `Core/Roguelike/RunScaling.cs`, `World/Roguelike/RunArenaController.cs` | P5-09. **Fixed**: those kinds are 8 m, null pick logs a warning. Verified v0.6.1 on device. |
| BUG-43 | MED | Forge TEMPER max HP only landed on the next node load; every load flashed base 100 HP on the HUD. | `Flow/Roguelike/RunDirector.cs`, `Combat/Health.cs`, `Flow/Roguelike/RunHudPanel.cs` | P5-09. **Fixed**: `RefreshRigMaxHealth` on every grant/temper, `Health.Changed` drives the HUD. |
| BUG-44 | MED | Enemies T-posed; attack arm twisted instead of swinging (absolute Euler on the T-pose bone). | `Enemies/MeleeAttacker.cs`, `World/NpcWalkAnimator.cs` | P5-09. **Fixed** for trash enemies (arms-down idle, rest-relative eased swing, left-arm follow). Bosses: see BUG-47. |
| BUG-45 | LOW | XRI UI ray (red invalid gradient) visible while the sword is held. | `Player/UiRayVisibility.cs`, `Editor/XRRigBuilder.cs` | P5-09. **Fixed**: line hidden while any Grabber holds; invalid gradient cyan. |
| BUG-46 | MED | Elite blown out to white (white archetype yoke + HDR x2 rim), read as strobing. | `World/Roguelike/EliteAffixes.cs` | P5-09. **Fixed**: marks removed (A13.9), rim x1.2, Unflinching pale ice. |
| BUG-47 | MED | **Boss arms reversed**: in every boss fight (v0.6.1 playtest 2026-10-24) the boss's hands/arms swing the wrong way and feel wrong. Likely the BUG-44 arms-down / swing sign or axis does not match the boss rigs (different bone orientation or mirrored mesh). | `World/NpcWalkAnimator.cs`, `Enemies/MeleeAttacker.cs` (`RigArmAngle`), boss prefabs | **Fixed (P6-00)**, pending device retest. Root cause: the boss meshes were generated with arms already at their sides (measured arm elevation -61/-67/-73 deg vs trash -44..+18), so the T-pose arms-down roll swung them across the body. Roll now baked per rig. |
| BUG-48 | HIGH | **Boon offer while an enemy is still alive** (v0.7.0 video ~2:29): the offer opened, an enemy behind the player kept attacking and killed them. Room clear fires when `Remaining` (`alive + pending + queued`) hits 0, so any enemy spawned outside that ledger (boss adds, drone summons, a late wave) can trigger it. | `World/Roguelike/RunArenaController.cs:501`, `:779` | P7-01 | **Status: Fixed in code (`2e9178e`; guard, root cause not reproduced), device accept pending.**
| BUG-49 | HIGH | **Skills and passives never activate.** Wiring is present: `ArtInputDispatcher` + every skill controller are in `RunArena.unity` with both input refs set (checked 2026-11-02). Suspect the unlock gating (Arts = Epic boons only after the shrine slot unlock, passives only from the S1-S3 boons) or a runtime fault. | `Player/ArtInputDispatcher.cs`, `Player/ArtSlots.cs`, skill controllers | P7-02 | **Status: Fixed in code (`ecd9b0f`), device accept pending.**
| BUG-50 | MED | Boot menu not in front of the player on load; Meta-button recenter needed. Likely placed before the first valid HMD pose. | `Flow/MainMenuController.cs`, `Player/XRRecenterUtility.cs` | P7-03 | **Status: Fixed in code (`2e6f900`), device accept pending.**
| BUG-51 | HIGH | **Boons from a previous run present at a fresh run start** (user saw a 3/8 selection they had picked in an earlier run). | `Flow/Roguelike/RunDirector.cs`, `Core/Roguelike/RunState.cs` / `RunSnapshot` | P7-04 | **Status: Fixed in code (`14e2832`), device accept pending.**
| BUG-52 | MED | Sector finish shows the pop-up but the doors never open. | `World/ProximityDoor.cs`, room shells, `RunDirector` sector advance | P7-05 | **Status: Fixed in code (`2e4f0e8`), device accept pending.**
| BUG-53 | MED | The enemy attack line (P1-14 blade-edge `LineRenderer`) is visible. User wants it gone, replaced by a clear attack pattern. | `Enemies/MeleeAttacker.cs:37` | P7-06, replaced in P8-04 | **Status: Fixed in code (`dcb48ae`), device accept pending.**
| BUG-54 | MED | Some humanoid enemies have no weapon. Beasts and wraiths may stay unarmed (claws). | enemy prefabs, `Editor/Roguelike/EnemyPrefabBaker` | P8-01 | **Status: Fixed in code (P8-01/02, composed weapons; real Tripo meshes `9784ffe`), device accept pending.**

## A3. Domain findings in brief

**Enemy diversity.**
- **All 14 enemies are the same enemy.** They share `Enemy : MeleeAttacker`, use one overhead chop, and have identical telegraph (0.8 s), range, posture and stagger. Only HP, speed, damage and mesh differ.
- The missing archetypes are: ranged, flying, shielded, charger, support, summoner, teleporter, armored, bomber, elite affixes and multi-phase bosses.
- Art enemies have **no visible blade**. The parry target is an invisible 0.5 m segment.
- "Drones" walk on the floor and stand 1.8 m tall.
- There is no damage-type or weakness system at all.

**Skills, boons and stats.**
- About half the boons are strictly dominated or numerically irrelevant: Keen Edge < Whetstone; Ironskin < Second Skin; Flow/Combo Initiate give +0–6%.
- Two Epics are overtuned (Weakpoint Sight, Unbroken) and one is weak late (Mirror: 8 dmg/1.4 s, unscaled).
- No damage-reduction hook exists.
- Every ability resets per node, because the rig is rebuilt each scene load.
- The free inputs on foot are **both triggers** and gestures. A/B/X are already overloaded with 2–4 interactions each.

**Run flow.**
- The map is linear and its next node is never shown.
- Forge and Treasure are granted in the dark (`skipReveal`).
- There is no sector transition beat, no death or victory beat, and no HP display.
- There is no onboarding.
- The 24 × 24 m greybox room is identical every node.
- Enemies spawn as a rolling drip, not readable waves.
- A run lasts about 25–35 min, which is long for a single Quest session; it needs a mid-run checkpoint.

**Graphics.**
- The arena is 6 runtime cubes plus 2 point lights, with no props (`propPrefabs: []`) and a ceiling that hides the sky.
- Nothing is baked, and there are no probes.
- Particles are untextured squares.
- UI uses legacy `Text`/Arial at 16 px with no icons.
- The hands cost **52 draw calls** (13 renderers × 2 materials × 2 hands).
- The custom shaders are SRP-Batcher-compatible and a decent base.

**Export and everything else.**
- The bundle ID is the Unity template default, there is no keystore, and the splash is the default.
- 30 scenes are in the build; only 2–3 are needed.
- AR OpenXR features are enabled on Android, which adds manifest permissions and review risk.
- There is no build script and no `link.xml`.
- The MCP NuGet DLLs may ship to Android.
- Audio:
  - It has no `AudioMixer`.
  - Most clip slots are empty: only 3 ambiences, 2 hits and footsteps exist.
  - It does not subscribe to `RoomCleared`, `RunStarted` or `RunEnded`.
  - There is no boss music.
- Accessibility covers only snap turn and the vignette. There is no seated mode, no left-handed mode and no "reduce flashes" option.
- There is no run telemetry.
- The roguelike does not use the story (Kessler and the bible are unused).

---

# PART B — The Export Gate (run at the end of every phase)

A phase is **done** only when all of the following pass. Add these to a checklist in the phase's PR or commit message.

| # | Check | How |
|---|---|---|
| G1 | **EditMode green**, 0 failures, 0 skips. Record the new count as the baseline in memory and `CLAUDE.md`. | Editor closed: `Unity.exe -runTests -batchmode -projectPath "D:\ronin7\Project" -testPlatform EditMode -testResults D:\ronin7\res.xml -logFile D:\ronin7\Logs\gate.log`, then wait for `res.xml` (the launcher returns early). Editor open: run via the `tests-run` MCP and read `Logs/Editor.log`. |
| G2 | **PlayMode green.** | Same command with `-testPlatform PlayMode`; it needs a GPU. |
| G3 | **PCVR build** succeeds. | `Tools/Ronin7/Build/Windows (PCVR)` (P0-12), or batchmode `-executeMethod Ronin7.Editor.BuildMenu.BuildWindows`. Exit code ≠ 0 on failure. |
| G4 | **Quest build** succeeds (Android, IL2CPP, ARM64) and installs. | `Tools/Ronin7/Build/Quest (APK)`, then `adb install -r`. Do this **after** any in-headset PCVR session, because switching target reimports. |
| G5 | **Device smoke run.** Full run on seed 2026, using the dev skip (P0-11) for speed: boot → 15 nodes → win → summary → menu. Then a second run that dies at node 1. | Quest + PCVR Link. `adb logcat -s Unity` shows no exceptions or `couldn't be loaded`. |
| G6 | **Frame budget.** Reference room with 4 enemies: Quest 3 at **90 Hz** with **≤ 1% stale frames over 2 min**; Quest 2 at 72–90 Hz. GPU ≤ 10 ms. | OVR Metrics Tool overlay; the Unity Profiler over ADB on a Development build. |
| G7 | **Save compatibility.** A `meta.json` and `run.json` written by the previous phase's build load correctly. Never bump `RunSnapshot.CurrentVersion` without the banking migration (P0-09). | Keep a `TestData/saves_phaseN/` fixture and add an EditMode test that loads it. |
| G8 | **VRC sanity:** Quest menu button → pause; headset off → pause; controller tracking lost → no phantom swings; resume works. | Manual on device. |
| G9 | **Ship it.** Bump `bundleVersion` (`0.N.0`) and `AndroidBundleVersionCode` (+1). Commit on `roguelike` with exact-path staging (no `.mcp.json` or NuGet noise). Tag it `roguelike-phaseN`. | `git tag roguelike-phase0` and so on |

**G5 carry-over checks (Phase 2 playtest, 2026-10-14; not observed in the headset, verify at the next gate):** Treasure TAKE card; sector card and CHECKPOINT; Forge MEND/TEMPER visible effect (BUG-30); onboarding prompts via the dev reset (BUG-32); no green scene-name label in a release build (BUG-31); drone and boss smoothness (BUG-38).

**G5/G6 carry-over (Phase 3 playtest, 2026-10-18; open, not done):** the G6 worst-case profile (boss P2 + 2 adds + Volatile ring + 8 bolts) and the Mobile-tier (`Mobile_RPAsset`) in-editor render check were **not run**; comfort and performance were judged "fine" by the user, which is subjective and not profiled. Run both at the Phase 4 gate.

**G6 carry-over (Phase 4, in-editor proxy; device numbers still owed).** Mobile tier (`Mobile_RPAsset`), boss P2 worst case in-editor: **~82 draw calls, 32 SetPass, 20.7k triangles, 0 B/frame gameplay GC**. This is a proxy only; it is not an OVR Metrics frame-time measurement. **Device procedure:** build a Development APK (`RONIN7_DEV` set), hold **both stick clicks for 2 s** to jump to the boss, hold again to spawn the worst case (boss P2 + 2 adds + Volatile ring + 8 bolts), then record **2 min under OVR Metrics**. **The device numbers (stale frames <= 1%, GPU <= 10 ms) are still owed.**

The **dev skip** used in G5 and all debug tooling sit behind the `RONIN7_DEV` scripting define, which is set only in Development builds, so release builds never contain them.

---

# PART C — Phases

Conventions for every task:
- **Assemblies:** respect the asmdef boundaries (`Ronin7.Core` ← `Combat` ← `Enemies` ← `World`/`Player`/`Ship` ← `Flow`). **Ship must never reference Player.**
- **Pure logic** goes in a static or plain class marked `internal`, with `InternalsVisibleTo("Ronin7.Tests.EditMode")`. MonoBehaviours stay thin.
- **Enums that are serialized** (`BoonEffectKind`, `BoonRarity`, `DamageType`, `TimeScaleChannel`, `RoomKind`, `WeaknessKind`) are **append-only**.
- **Save formats:** append fields with initializers (JsonUtility is forward-compatible). Do not bump versions without a migration.
- **Scenes:** never re-run destructive builders on polished scenes. Patch additively **and** mirror the change in the builder source. RunArena is builder-owned with no hand polish, so rebuilding it is allowed; the patcher re-adds the HUD.
- **No camera shake. No per-frame `Find*`.** Use `Health.Active`. No runtime `Shader.Find` or `new Material`; use serialized `.mat` assets.
- **Reuse first:** `ProjectilePool`, `RendererTint`, `SaveSystem`, `VfxPrefabBuilder`/`VfxPool`, `LightBudget.ShouldAnimate`, `ProceduralAudioSynth`, the panel-factory idiom (`RunSummaryPanelFactory`).

---

## PHASE 0 — Ship-safe (export blockers and data loss)

**Goal:** the current game, with no new features, is safe to put on a Quest and a PC. It loses no data, survives focus loss, has an exit, carries correct identity, and runs at 90 Hz with post-processing working.

### P0-00 Baseline the working tree
1. Run G1 and G2 against the current uncommitted tree (47 modified files). Fix anything red before touching anything else.
2. Commit the in-progress work (run-summary panel, `.bak`, `RunSnapshot`, flinch, swept damage) as `feat(roguelike): WIP baseline before roadmap`. Stage exact paths only, and leave out `Project/.mcp.json`, `Assets/Plugins/NuGet/*` and `CLAUDE.md` unless they are intended.
3. Add `.gitattributes`: `* text=auto` and `*.cs text eol=lf`, to stop the CRLF churn.

### P0-01 Stop the campaign autosave during runs (BUG-01)
- **File:** `Flow/GameFlowManager.cs`.
- **Steps:**
  1. Change the signature to `internal static bool ShouldAutosaveOnArrival(GameMode mode, bool quickBoot, bool inRun) => !quickBoot && mode != GameMode.Boot && !inRun;`.
  2. At the call site (line ~361), pass `RunState.InRun`. `GameFlowManager` lives in Flow, which can see Core.
  3. Update all existing call sites and tests to the new arity.
- **Tests:** `GameFlowManagerTests.ShouldAutosaveOnArrival_InRun_ReturnsFalse`; `..._NotInRun_OnFoot_ReturnsTrue` (regression).
- **Accept:** load campaign slot 1, note its contents, go to the menu, play 3 run nodes, quit. Slot 1 and its `.bak` are byte-identical to before.

### P0-02 Defer zero-enemy room clears until the rig is restored (BUG-02)
- **File:** `Flow/Roguelike/RunDirector.cs`.
- **Steps:**
  1. Add `private RoomCleared? deferredClear;`.
  2. Rename the body of `OnRoomCleared` to `OnRoomClearedNow(RoomCleared evt)`. The new `OnRoomCleared` begins with `if (transitioning && evt.NodeIndex == RunState.NodeIndex) { deferredClear = evt; return; }` and otherwise calls `OnRoomClearedNow`.
  3. Replace the `onLoaded` delegate passed to `LoadSceneFaded` (line ~660) with `OnArenaLoaded()`, which calls `ApplyBoonInventoryToRig();` and then `if (deferredClear is RoomCleared c) { deferredClear = null; OnRoomClearedNow(c); }`.
  4. Clear `deferredClear` in `StartRun`, `TryResumeRun` and `EndRun`.
  5. Extract `internal static float ForgeResultHealth(float stored, float max)` (carry-over plus 60% of missing, clamped) and `internal static bool ShouldDeferClear(bool transitioning, bool sameNode)`. Use them in the real code paths.
  6. `skipReveal` still works: `AdvanceNode` → `StartSceneLoad` latches `pendingScene` while `transitioning` is true.
- **Tests:**
  - EditMode: `ForgeResultHealth(40,100)==76`, `(100,100)==100`, plus a `ShouldDeferClear` truth table.
  - PlayMode (extend `Tests/PlayMode/RunArenaLifecycleTests.cs`): choose a seed whose node 3 is a Forge, `NotePlayerHealth(40)`, load node 3, assert `RunState.PlayerHealth ≈ 76`. Do the same for Treasure and assert HP stays 40.
- **Accept:** on device, entering a Forge at 40/100 HP leaves you at 76.

### P0-03 Pause and focus-loss handling (BUG-03, VRC)
- **New:** `Flow/Roguelike/RunPauseController.cs` on the persistent "Game" GameObject in `Phase6_Boot`. Add it via `RoguelikeEntryPointPatcher`, additively.
- **New enum value:** append `Pause` to `Core/TimeScaleChannel.cs`.
- **Steps:**
  1. Trigger `Pause()` from `OnApplicationFocus(false)`, `OnApplicationPause(true)`, and the left-controller **menu button**. For the menu button, add an `InputActionReference` to the action `UI/Pause` in `Settings/Ronin7Input.inputactions`, bound to `<XRController>{LeftHand}/menuButton`.
  2. `Pause()` does four things:
     - `TimeScaleArbiter.SetRequest(TimeScaleChannel.Pause, 0f)`
     - `RunDirector.Instance?.FreezeOfferTimer(true)`
     - `AudioListener.pause = true`
     - shows the pause panel
  3. `TimeScaleArbiter`: when the effective scale is ≤ 0, keep `fixedDeltaTime = baseline`. A value of 0 is invalid.
  4. `RunDirector.FreezeOfferTimer(bool)`: on freeze, store `remaining = offerFallbackDeadline - Time.unscaledTime`. On thaw, `offerFallbackDeadline = Time.unscaledTime + remaining`. Extract `internal static float RemainingOfferSeconds(float deadline, float now)`.
  5. **Pause panel:**
     - Build it with `RunPausePanelFactory`, using the same idiom as `RunSummaryPanelFactory`: head-anchored, `TrackedDeviceGraphicRaycaster`, Select-based press.
     - Buttons: **RESUME**, **SETTINGS** (instantiates the existing `Audio/SettingsPanel`), **RECALIBRATE HEIGHT**, **SAVE & QUIT** (P0-04 `SuspendRun`), **ABANDON RUN** (hold 1 s to confirm).
     - Resume happens **only on an explicit RESUME press**, never automatically when focus returns.
  6. On resume: clear the Pause channel, thaw the timer, `AudioListener.pause = false`.
  7. Also call `PlayerPrefs.Save()` on pause: Quest kills backgrounded apps without a quit callback.
  8. **Tracking loss:**
     - In the blade controller (the `Sword` grab follow), read `InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.isTracked, out bool t)`.
     - When it is false, set `BladeDamager.enabled = false` and reset the EMA. Re-enable after 3 consecutive tracked frames. This prevents phantom swings from pose jumps.
     - Extract `internal static bool BladeArmed(int trackedFrames)`.
- **Tests:**
  - `TimeScaleCompositionTests.Pause_ZeroWins` (Pause=0 with Overdrive=0.35 gives 0; clearing Pause gives 0.35)
  - `TimeScaleArbiterTests.ZeroScale_KeepsBaselineFixedDelta`
  - `RunDirectorTests.RemainingOfferSeconds_FreezeThaw`
  - `BladeTrackingTests.BladeArmed_RequiresThreeTrackedFrames`
- **Accept:** in a fight, press the Quest home button and wait 90 s. You take no damage, no boon is auto-picked, and RESUME continues the fight.

### P0-04 Exit paths, abandon safety, out-of-bounds kill (BUG-04, BUG-27)
- **Steps:**
  1. Add `RunDirector.SuspendRun()`. It calls `DismissOfferPanel()`, keeps the existing node-entry snapshot, calls `RunState.Reset()`, and runs `StartSceneLoad(runEndScene)` in `GameMode.Boot`. The menu then shows RESUME RUN.
  2. In `GameFlowManager.ReturnToMainMenu`, add `if (RunState.InRun && RunDirector.Instance != null) { RunDirector.Instance.SuspendRun(); return; }`.
  3. Wire the pause panel's ABANDON RUN to the existing `AbandonRun()`, behind a **1 s hold**. The boot-menu ABANDON gets a second-click "CONFIRM ABANDON?" state.
     - Abandon now **only** banks Echoes and returns to the menu. It no longer auto-starts a new run.
     - Move the menu ABANDON button to 25 cm below RESUME in `RoguelikeEntryPointPatcher` (it is currently 9 cm).
  4. In `RunArenaController`, maintain `List<Health> alive` (add on activate, remove on death) and run `InvokeRepeating(nameof(CheckBounds), 1f, 1f)`. Any enemy with `OutOfArena(localPos, halfExtent)` is killed by `ApplyDamage(Max)` so the normal clear path runs. Extract `internal static bool OutOfArena(Vector3 local, float halfExtent)` (|x| or |z| > halfExtent + 0.5, or y < −2).
- **Tests:**
  - `RunArenaControllerTests.OutOfArena_*` (table)
  - `RunDirectorTests.SuspendRun_LeavesSnapshot_ClearsInRun` (uses the SaveSystem `DirectoryOverride` temp-dir pattern)
  - `MainMenu_Abandon_DoesNotStartRun`
- **Accept:** SAVE & QUIT mid-run, then RESUME from the menu, puts you back at the node-entry state. ENTER THE FRACTURE always works afterwards.

### P0-05 Combat feedback components in RunArena (BUG-05)
- **Steps:**
  1. In `Editor/Roguelike/RoguelikeArenaBuilder.cs`, add `CombatFeedbackController` to a scene "Feedback" GameObject (the same way `Chapter16Builder.cs:246` does it), plus `HeartbeatHaptics` and `BladeClashFeedback` on the rig.
  2. Rebuild `RunArena.unity` with `Tools/Space Samurai/Roguelike/Build Run Arena Scene` (it is builder-owned), then run `RoguelikeEntryPointPatcher` again for the HUD.
  3. Add an EditMode scene-content test, `RunArenaSceneTests.ContainsRequiredFeedbackComponents`. It opens the scene via `EditorSceneManager.OpenScene(..., OpenSceneMode.Additive)` and asserts each component type exists, so this regression cannot return.
- **Accept:** blade hits pulse the controller, a deflect gives a short slow-mo, and taking a hit flashes the vignette edge.

### P0-06 Turn post-processing on (BUG-06)
- **Steps:**
  1. In `Editor/XRRigBuilder.BuildRig`, ensure the main camera has `UniversalAdditionalCameraData` with `renderPostProcessing = true`. Patch `RunArena.unity` and `Phase6_Boot.unity` additively, or rebuild RunArena.
  2. In `Flow/GraphicsDirector.SetQuality`, decide post per tier by toggling `cameraData.renderPostProcessing`:
     - PCVR on, with the full grade.
     - Quest 3 on, **bloom only** (intensity 0.35, HQ off, `skipIterations` 2), kept only if it measures ≤ 1.5 ms GPU.
     - Quest 2 off.
     - Tier detection: `SystemInfo.deviceModel` contains "Quest 3" (or 3S/Pro); `GraphicsRuntime.Quality` already exists.
  3. In `Mobile_RPAsset`: if Quest 2 runs without post, set HDR to follow the same tier switch at runtime (`UniversalRenderPipelineAsset.supportsHDR`). Otherwise set `m_SupportsHDR: 0`.
  4. Remove the leftover sample components from `Settings/DefaultVolumeProfile.asset`: CopyPasteTestComponent2, TestAnimationCurveVolumeComponent, OasisFog, Panini, FilmGrain.
- **Test:** `GraphicsDirectorTests.PostEnabledFor(Tier)` truth table, as a pure static.
- **Accept:** the Frame Debugger shows an `UberPost` pass on PC.

### P0-07 OpenXR refresh rate and foveation, real shadow distance (BUG-07)
- **File:** `Flow/QualityBootstrap.cs`, plus `Project/Assets/XR/Settings/OpenXR Package Settings.asset`.
- **Steps:**
  1. Delete the `Unity.XR.Oculus.Performance` and `Utils` calls. Get the display with `var d = XRGeneralSettings.Instance?.Manager?.activeLoader?.GetLoadedSubsystem<XRDisplaySubsystem>();`.
  2. Refresh: `d.TryRequestDisplayRefreshRate(90f)` (meta-openxr `MetaOpenXRDisplaySubsystemExtensions`; `DisplayUtilitiesFeature Android` is enabled). Log the actual rate.
  3. Foveation: `d.foveatedRenderingLevel = isQuest3 ? 0.75f : 0.5f; d.foveatedRenderingFlags = XRDisplaySubsystem.FoveatedRenderingFlags.None;`.
  4. In XR Plug-in Management > OpenXR > Android:
     - Enable **Foveated Rendering** and set API to **SRP Foveation** (`m_foveatedRenderingApi: 1`).
     - Enable **Automatic Dynamic Resolution**, range 0.7–1.0.
     - Keep **SpaceWarp off**: it smears fast blade motion.
  5. Disable the unneeded features on Android and Standalone: ARSession, ARCamera, ARPlane, ARMesh, AROcclusion, ARRaycast, ARAnchor, ARBoundingBox, ColocationDiscovery. Confirm the Meta Quest feature targets Quest 2, Pro, 3 and 3S, and that the Touch Plus and Touch Pro interaction profiles are **enabled**.
  6. Shadow distance: delete the `QualitySettings.shadowDistance` line. Set `Mobile_RPAsset.m_ShadowDistance` to `0` (no realtime shadows on Quest; blob shadows come in P5) and `PC_RPAsset` to 20 with 2 cascades.
  7. Once there are no remaining uses, drop the `Unity.XR.Oculus` reference from `Ronin7.Flow.asmdef`.
- **Accept:** OVR Metrics shows 90 Hz and foveation active. The logcat has no `[QualityBootstrap] Could not set` lines. `aapt dump permissions` lists no camera or scene permissions.

### P0-08 Fix the broken spawn data (BUG-08)
- **Source of truth:** `Editor/Roguelike/RoguelikeDataBuilder.cs`. Fix the builder, then re-run it. Do not hand-edit only the asset.
- **Steps:**
  1. Point `Dream_Ghost_Manifestation` at a combat-viable definition. Create `Data/Roguelike/Enemies/RL_DreamGhost.asset` as a clone of `Ch11GhostManifestation` with 90 HP, 12 dmg, speed 1.4, cooldown 1.0. **Do not edit the story `Ch*` assets**, because the chapters use them.
  2. Raise `Spectral_Grave-Guardian` to 120 HP via its own `RL_` clone.
- **Tests:** in `SpawnTableInvariantTests`, add:
  - `EveryDefinition_IsCombatViable` (damage > 0, moveSpeed > 0, maxHealth ≥ 20, cooldown < 5)
  - `EveryEliteOnlyEntry_IsTougherThanDepth0Trash`

### P0-09 Save hardening (BUG-25)
1. **Bank on discard:**
   - `RunSnapshot.Read`: when the version mismatches, call `MetaProgression.AddEchoes(s.echoesEarned); MetaProgression.NoteRunEnded(s.nodeIndex, false); MetaProgression.Save();` before deleting.
   - Test: `VersionMismatch_BanksEchoes`.
2. **Newer meta is read-only:**
   - In `MetaProgression.Load`, set a `saveBlocked` flag when `data.version > CurrentVersion`; `Save()` then logs and no-ops.
   - Test: `NewerVersion_SaveLeavesFileByteIdentical`.
3. **Save before Load:**
   - Add a `static bool loaded` flag; `Save()` returns with an error if it is not set.
   - Test: `SaveBeforeLoad_NoOp`.
4. **Summary lost during fade-in:**
   - In `RunDirector.SceneLoadRoutine`, gate `RunState.End()` and `ShowRunSummary()` on `ShouldFinalizeRunEnd(EndingRun, loadedScene, runEndScene)`.
   - Test: a table test.
5. **Unknown boon on resume:**
   - Log `Debug.LogWarning` once per unknown id.
   - Test: `LogAssert`.
6. **Quest `File.Replace` with backup:**
   - Verify once on device that writing `meta.json` twice leaves `meta.json.bak` in place.
   - If it doesn't, fall back to `File.Copy` + `File.Delete`, guarded by `#if UNITY_ANDROID`.
   - **Verified on device 2026-10-14:** `File.Replace` on Quest external storage logs an SELinux `link` denial, but the runtime falls back to copy; `meta.json.bak` is kept and saves are current. The fallback is not needed. The code comment on `SaveSystem.ReplaceWithBackup` is stale (docs-only change; fix it with the next code touch).
7. **Map drift:** next to the `RunMapGenerator` golden vectors, add the comment `// if these change, bump RunSnapshot.CurrentVersion (banking migration in Read handles old runs)`.

### P0-10 Identity, scene list, packaging (export)
1. **Player settings:**
   - Company `<YourStudio>`; Package `com.<studio>.ronin7` (see D-01); Version `0.1.0`; Bundle Version Code `1`, +1 on every upload.
   - **Keystore:** create it in Publishing Settings and store it outside the repo. Add `*.keystore` to `.gitignore`.
   - Icons: 512² store icon plus adaptive Android icons, generated with Unity AI. Splash: a custom logo, or hide the Unity splash if the license allows.
2. **Scene list** (`ProjectSettings/EditorBuildSettings.asset`):
   - Enable only `Phase6_Boot` (index 0) and `RunArena`, plus `Galaxy1_Ch1_Hub` only if D-02 = keep.
   - Disable every `Ch*`, `ChNN_Prologue` and `ParkourGrounds` scene. Leave the stray `1.unity` in place but unlisted.
   - Then grep `MissionLauncher`, `CampaignDirector`, `PrologueSceneNames` and `MainMenuController` for `LoadScene` calls to disabled scenes. Hide the campaign menu entries (CAMPAIGN / CONTINUE) when their scene isn't in the build: check `SceneUtility.GetBuildIndexByScenePath(path) >= 0`.
   - Change the menu copy "begin the campaign in Kessler's ship hub" to the roguelike pitch.
   - Test: `BuildSettingsTests.RoguelikeScenesPresent_AndBootIsIndex0`.
3. **Plugins:** in the import settings for `Assets/Plugins/NuGet/{McpPlugin,McpPlugin.Common,ReflectorNet}.dll`, set them to **Editor only**, excluding Android and Standalone. Verify the MCP packages' asmdefs are Editor-only.
4. **`Assets/link.xml`:** preserve `Ronin7.Core`, `Ronin7.Combat` and `Ronin7.Flow` (the JsonUtility serializable types). Keep the stripping level at **Low**.
5. **Texture compression:** Build Settings > Android > **ASTC**.

### P0-11 Dev tooling (behind `RONIN7_DEV`)
- **New:** `Flow/Roguelike/DevRunTools.cs` (compiled only with `#if RONIN7_DEV`).
  - Right-stick click held for 2 s **kills all enemies in the room**, which drives the G5 smoke run.
  - Left-stick click held for 2 s **grants a random boon**.
  - Wrist HUD prints the frame ms.
- **New:** `Core/Roguelike/RunLog.cs`.
  - `[Serializable] struct RunLogEntry { string utc; uint seed; bool won; int depth; int kills; int boons; int echoes; float seconds; string[] boonIds; string deathBy; string build; }`.
  - `RunLog.Append(entry)` → `File.AppendAllText(Path.Combine(Application.persistentDataPath,"runlog.jsonl"), JsonUtility.ToJson(e)+"\n")`.
  - Called from `RunDirector.EndRun` next to `RunSummary.Capture`. `deathBy` is the last `PlayerHit` source name.
  - This runs in **all** builds; it is local only and the file is tiny.
  - Pull it with `adb pull /sdcard/Android/data/<id>/files/runlog.jsonl`.
  - Test: `RunLogTests.Roundtrip_SingleLine_NoEmbeddedNewline`.

### P0-12 Build script
- **New:** `Scripts/Editor/BuildMenu.cs` (`Ronin7.Editor`).
- `[MenuItem("Tools/Ronin7/Build/Quest (APK)")]` and `[MenuItem("Tools/Ronin7/Build/Windows (PCVR)")]`, plus static `BuildQuest()` and `BuildWindows()` methods for `-executeMethod`.
- Each one:
  - reads the scenes from `EditorBuildSettings.scenes` where enabled;
  - for Quest, sets `EditorUserBuildSettings.selectedBuildTargetGroup = Android` and `buildAppBundle = false`;
  - outputs to `D:\ronin7\Builds\<target>\Ronin7_<version>.<apk|exe>`;
  - writes `BuildReport.summary` to `Builds/<target>/report.txt`;
  - calls `EditorApplication.Exit(1)` in batchmode when the result ≠ Succeeded.
- `Development` and `RONIN7_DEV` are toggled by a `-dev` command-line argument.
- Memory gotchas apply: wait for `!EditorApplication.isCompiling` after switching target, keep minSdk at 32, and never run CleanBuildCache.

### P0 exit
- Run the Export Gate G1–G9.
- **First Quest IL2CPP build of the roguelike branch.** This finally proves `RunRng`'s `Span`/`stackalloc` under IL2CPP.
- Tag `roguelike-phase0`, version `0.1.0`.

---

## PHASE 1 — Combat foundation and balance

**Goal:**
- Correct, extensible damage pipeline.
- No degenerate strategies.
- Readable enemies.
- Fair numbers.

Every later phase plugs into the hooks added here.

### P1-01 Damage context and pre-damage filter (the weakness/stat hook)
1. **`Core/IDamageable.cs`, `DamageInfo`:**
   - Add `public readonly float Speed;` as an optional constructor parameter `float speed = 0f`.
   - Add `public DamageInfo WithAmount(float a)`.
   - Existing `new DamageInfo(...)` calls still compile.
2. **`Combat/Health.cs`:**
   - Add `public Func<DamageInfo,float> DamageFilter { get; set; }`, the same single-slot idiom as `DeathInterceptor`.
   - Add `public float IncomingDamageMultiplier { get; set; } = 1f;`.
   - In `ApplyDamage`:
     ```csharp
     if (!IsAlive) return;
     float amount = (DamageFilter != null ? DamageFilter(info) : info.Amount) * IncomingDamageMultiplier;
     if (!(amount > 0f)) return;              // also rejects NaN; fully resisted = no events
     var applied = amount == info.Amount ? info : info.WithAmount(amount);
     // existing body uses `applied`
     ```
3. **`Combat/BladeDamager.cs:~341`:** pass the blade `speed` into `DamageInfo`.
4. **Overdrive speed inflation (BUG-21):**
   - Compute `SmoothSpeed` from **unscaled** dt (`Time.unscaledDeltaTime`, or `fixedDeltaTime / Time.timeScale`, guarded for 0).
   - Give Overdrive an explicit, documented damage bonus instead: `mods.OverdriveMultiplier = 1.5f` while active, inside the temporary group.
   - Keep the perfect-parry window in real time, using unscaled timing in `MeleeAttacker` for the parry window only.
- **Tests:**
  - `HealthDamageFilterTests`:
    - `Filter_Null_AppliesUnchanged`
    - `Filter_Zero_NoDamagedNoDied`
    - `Filter_NaN_Rejected`
    - `Filter_Scales_EventCarriesFilteredAmount`
    - `Filter_Lethal_StillRespectsDeathInterceptor`
    - `IncomingMultiplier_ScalesDamage`
  - `BladeDamagerTests.Speed_IndependentOfTimeScale`

### P1-02 Data foundation: roguelike-owned enemy definitions
- Create `Data/Roguelike/Enemies/RL_<Name>.asset` for all 14 enemies, cloning the current `Ch*` definitions. Repoint `EnemySpawnTable` via `RoguelikeDataBuilder`. From now on, story assets are never touched.
- **`Enemies/EnemyDefinition.cs`: new fields** with defaults that keep current behaviour:
  ```csharp
  [Header("Timing")] public float telegraphTime = 0.8f, activeTime = 0.8f, recoverTime = 0.6f, staggerTime = 1.2f;
  [Header("Poise")]  public bool superArmor; public float postureGainMultiplier = 1f;
  [Header("Weakness")] public WeaknessKind weakness; public float resistMultiplier = 0.15f, exploitMultiplier = 2f, heavySwingSpeed = 5.5f;
  public MaterialClass materialClass; // Organic, Mech, Spectral, Armored (VFX + audio)
  ```
  Move the hard-coded `MeleeAttacker` timings onto these fields (read in `Configure`).
- **Tests:** `EveryDefinition_TelegraphAtLeast055`; `RL_Definitions_DoNotReferenceStoryAssets`.

### P1-03 `FindPlayer` → `Health.Active`
- In `Enemies/MeleeAttacker.cs:450-455`, replace `FindObjectsByType<Health>()` with a loop over `Health.Active` that picks the entry with a `CharacterController`. Add a `// ponytail:` note: if a second player-like Health appears, tag it instead.
- Test: `FindPlayer_UsesActiveRegistry` (a pure helper over a list).

### P1-04 Super-armor (per-type fix for the lockout, BUG-11)
- In `MeleeAttacker`, add `protected virtual bool FlinchCancelsWindup => flinchCancelsWindup;` and use it in `OnDamagedFlinch`. `Enemy` overrides it with `=> !definition.superArmor && base.FlinchCancelsWindup`.
- Set `superArmor = true` on: Humanoid_Automaton, Iron_Dojo_Warden-Cadre, all bosses, and the Unflinching elite affix (P3).
- Trash keeps the flinch-cancel (your call to defer the global fix stands).
- Test: `FlinchTimingTests.SuperArmor_WindupHit_DoesNotCancel`.

### P1-05 Posture scaling (BUG-18)
- Set `postureMaxFraction` on every `RL_` definition: trash 0.6, heavies 0.5, bosses 0.35 of max HP.
- Add `PostureMeter.Configure(float max, float gainMultiplier)` and a settable `breakBonusDamage`.
- Tests: `PostureMeterTests.Accumulate_WithGainMultiplier`; `Boss_PostureMax_ScalesWithHealth`.

### P1-06 Ability rebalance: Weakpoint Sight and Overdrive (BUG-12)
- **Weakpoint Sight** becomes the precision ability (default, D-04).
  - It now **only multiplies the precision zone**, from 1.25 to 2.0×. That is a head hit (top 20% of the victim's collider bounds) or a thrust (`Dot(bladeVelocity.normalized, bladeAxis) > 0.7`).
  - It shows a gold rim on enemies, which is free once P1-11 adds `_RimColor`.
  - The markers sit on the precision zones.
  - Add `PlayerCombatModifiers.WeakpointSightActive` (read by P3 weaknesses).
  - Remove the flat 2× `WeakpointMultiplier` from `DamageMultiplier`.
  - Implement precision in `BladeDamager.TryHit` via a pure `internal static bool IsPrecisionHit(float hitY, Bounds victimBounds, Vector3 bladeVel, Vector3 bladeAxis)`.
- **Overdrive:** see P1-01 step 4.
- **Tests:** `IsPrecisionHit_*` table; `WeakpointSight_DoesNotChangeBodyHitDamage`.

### P1-07 Unbroken and the revive chain (BUG-13)
- **Unbroken is once per run in the roguelike.** Add `RunState.UnbrokenUsed` and snapshot it as an appended field.
- `UnbrokenWard` checks `RunState.InRun ? !RunState.UnbrokenUsed : !used`.
- Interceptor order: `Unbroken() || SecondWind()`. Set `ReviveFraction` **inside** each branch: Unbroken gives 1 HP (0), Second Wind gives 0.3.
- **Tests:**
  - `DeathInterceptorChain_UnbrokenFiresBeforeSecondWind`
  - `ReviveFraction_PerSource` (Unbroken → 1 HP, Second Wind → 30%)
  - `Unbroken_OncePerRun_SurvivesNodeReload`

### P1-08 Boon picker: tier-first, no dead Epics (BUG-14, BUG-22)
- `BoonOfferPicker.Pick`:
  1. Pick the **tier** with the existing per-node weights.
  2. Pick **uniformly within the tier**.
  3. Fall back to the next tier down if the tier is empty. Keep the A1.6 contract that an offer may return 0–3 boons.
  4. Filter out `GrantAbility` boons whose ability `RunState.HasGrantedAbility` already has.
  5. **Roguelike abilities come only from `RunState`.** `AbilityAccess.Has` returns `RunState.InRun ? RunState.HasGrantedAbility(id) : CampaignState.HasAbility(id)`. Default D-05.
- **Tests:**
  - `TierFirst_TierOddsIndependentOfPoolSize` (statistical over 10k seeded draws, ±2%)
  - `OwnedAbility_NeverOffered`
  - `AbilityAccess_InRun_IgnoresCampaign`

### P1-09 Elite rooms that are actually elite (BUG-09)
- `WaveComposer.Compose`, Elite branch:
  - **1 elite**: an eliteOnly pick when one is eligible, otherwise the strongest eligible trash.
  - **plus escorts**: 2 trash in sectors 0–1, 3 in sector 2.
  - Add `bool IsElite` to `SpawnRequest`.
- Make Caradoc (Warden-Cadre) and the Automaton **eliteOnly**, lowering minDepth to 2 so sector-0 elites exist.
- **Tests:** `Elite_FirstRequestIsElite`; `EliteThreat_GreaterOrEqualCombatThreat_SameDepth` (sum of maxHealth × multiplier).

### P1-10 Boss target bands (BUG-10)
- Add `RunScaling.BossTargetHealth(sector)` = {450, 650, 900} and `BossDamageMultiplier(sector)` = {0.9, 1.1, 1.3}. `RunArenaController.BuildScaledDefinition` uses them for Boss nodes, replacing the depth multipliers.
- Maelgorn's 3 phases arrive in P3-07. Until then its 900 sits on P1.
- **Test:** `BossTotalHealth_IsMonotonicBySector`.

### P1-11 Enemy readability shader: `Ronin7/EnemyPBR` (BUG-17)
This comes early because weakness tells (P3) depend on it.
1. **Shader:** new `Art/Shaders/EnemyPBR.shader`.
   - Copy the `GrittyCyber` skeleton.
   - Maps: base, normal, metallic-roughness.
   - Lighting: SH and probe lighting; `multi_compile_fog`; `multi_compile_instancing`; single-pass instanced; `#pragma multi_compile _ _CLUSTER_LIGHT_LOOP`.
   - Properties: `_RimColor` (HDR), `_RimPower`, `_FlashAmount` (lerps to white plus emission).
   - CBUFFER `UnityPerMaterial`.
2. **`Core/RendererTint.cs`:**
   - `Apply` also writes `_RimColor`, and `baseColorFactor` as a stop-gap.
   - Add `Flash(Renderer r, float amount)`, which writes `_FlashAmount` on the same shared MPB.
3. **`MeleeAttacker.Tint()`:**
   - Drives `_RimColor`: faction idle colour → orange (1, 0.4, 0.25) on windup → blue on stagger.
   - On `EntityDamaged`, flash 1 → 0 over 0.08 s.
4. **`EnemyPrefabBaker`:** swap `Visual_Skinned.sharedMaterial` to `<Name>_EnemyPBR.mat`. Texture extraction is in P1-12.
- **Test:** `RendererTintTests.Apply_WritesRimAndBaseColorFactor`.

### P1-12 Compress enemy textures (BUG-23)
- In `EnemyPrefabBaker`, add `ExtractTextures`:
  1. For each glTFast sub-asset texture, `EncodeToPNG` → `Art/Generated/Characters3D/<Group>/<Name>_Tex/{Albedo,MR,Normal}.png`.
  2. Set the TextureImporter: Normal = NormalMap; MR = sRGB off; max 1024; Android **ASTC 6×6** (normals ASTC 5×5); mipmaps on.
  3. Assign these maps to the `EnemyPBR` material.
- Re-bake all 14 enemies.
- **Accept:** the Memory Profiler shows ≤ 4 MB per enemy type.

### P1-13 Boon panel lazy follow (BUG-16) and HUD with HP
1. **`BoonOfferPanel`:**
   - Flatten forward: `f = ProjectOnPlane(cam.forward, up).normalized`.
   - Recenter only when `Angle(f, toPanelFlat) > 35°`. Lerp position **and** `LookRotation(panel − head)` over 0.25 s. Keep the panel at head height − 0.1 m.
   - Apply the same to `RunSummaryPanel`.
   - Pure helpers: `ShouldRecenter(...)`, `FollowPose(...)`.
   - Update the test `Reposition_MovesPositionOnly_NeverTouchesRotation`, since its intent changes.
2. **Boon panel content:**
   - Description ≥ 22 px.
   - Rarity colour: Common grey #B8C0CC, Rare blue #3FA9FF, Epic violet #B66BFF. Colour-blind-safe: also prefix the tier word.
   - Show "OWNED n/max" and "REROLL (n)", plus a countdown label for the last 10 s of the fallback.
3. **`RunHudPanel.Format`** becomes multi-line, with no line over 18 characters:
   ```
   HP 72/110
   NODE 6/15 · S2
   FOES 3 LEFT
   BOONS 4 · ◈ 85
   ```
   - HP comes from the player `Health` event, or a 0.25 s `InvokeRepeating` on `VRRig.Instance`.
   - FOES comes from a new `RoomProgress(int remaining)` event published by `RunArenaController` on activate and death.
   - It also refreshes on `RunNodeEntered`.
- **Tests:** `ShouldRecenter_20_40_180`; `FollowPose_LookingDown_KeepsHeadHeight`; `RunHudPanelFormatTests.FourLines_MaxWidth18`.

### P1-14 Visible enemy blade edge (parry target)
- `EnemyPrefabBaker` adds one 2-point `LineRenderer` (shared unlit additive `.mat`, width 0.03) from `Rig_ArmR`/`weapon` to `BladeTip`.
- `MeleeAttacker` enables it only during Windup and Active, coloured by `Tint`.
- Telegraph from outside the field of view: if the attacker is outside the player's ±50° yaw cone at `BeginAttack`, extend `telegraphTime` by +0.25 s. This uses pure `TelegraphFor(baseTime, angleDeg)`.
  - This is **not** an attack-slot cap. You rejected caps; this only lengthens the warning.
- **Test:** `TelegraphFor_OutsideCone_AddsGrace`.

### P1-15 Enemy attack animation (art enemies; follow-up to BUG-17)
Today the Tripo/glTF enemies show **no** attack animation. The windup is carried only by the P1-11 rim tint, the directional haptic tick (`CombatFeedbackController` on `AttackWindupStarted`) and the windup audio cue (`AudioDirector`). This item adds the body language.
1. **State sync:** windup, active and recover poses/clips driven from `MeleeAttacker` states (read the state; do not add timers).
   - Windup must have a readable silhouette: weapon and arm raise and draw back, so the swing direction is telegraphed before the strike.
   - Active is the strike; recover is the return to guard.
2. **Approach decision (do first, record in the PR):** procedural pose vs authored clips.
   - Tripo meshes use the procedural 6-bone NPC rig (`NpcWalkAnimator`, see `Rig NPC Characters For Walk`). Default is a procedural pose layer on those bones (arm/weapon bones, torso lean); authored clips only if the 6-bone rig cannot sell the windup.
   - Any new per-type pose data goes in the `EnemyDefinition`/baker, not in scene objects.
3. **Timing contract:** telegraph is 0.8 s (0.85 s for `Ch12SentinelDuelist` and `TrainingDummy`); the parry window opens at 0.75 × telegraph. The windup pose must reach full draw-back **before** the parry window opens, so the animation leads it. Scale pose speed from the actual `telegraphTime` (incl. the P1-14 +0.25 s grace), never a fixed clip length.
4. **Constraints:** no camera shake (animate the enemy, never the camera); Quest 90 FPS (11.11 ms), so no per-frame allocations, no new `FindObjectsByType`, and a small bone count only; MPB tint writes stay on `RendererTint`.
- **Dependencies:** P1-11 (rim tint is the colour half of the telegraph), P1-14 (blade edge, extended telegraph), P1-04 (windup stays uninterruptible only where super-armor says so; a flinch must cleanly cancel the pose).
- **Test (EditMode, pure logic):** `WindupPoseProgress_ReachesFullBeforeParryWindow`: for telegraph 0.8 and 0.85, pose progress is 1.0 at or before `0.75 × telegraph`. Rig and visual checks are not unit-testable.
- **Accept:** in-headset readability check on at least 3 enemy types (one humanoid, one drone, one boss): an unfamiliar tester can name the attack direction from the windup alone with the rim tint and audio muted. Profiler shows no added frame cost over the 11.11 ms budget on Quest.
- **Export Gate:** run it before closing the item; confirm no Quest regression and that the tag/versions below still hold.

### P1 exit
- Export Gate.
- Write the new numbers into `Roguelike-Design.md` as Amendment 8: Unbroken per-run, Weakpoint Sight as precision, tier-first picker, boss bands, abilities come only from `RunState`.
- Tag `roguelike-phase1`, version `0.2.0`.
- **Phase 1 sign-off (2026-10-14):** user signed off after Quest headset runs. **G5 PCVR/Link half deferred by user choice**; it moves to the Phase 2 Export Gate and is run on the Phase 2 build directly. Headset notes slotted: BUG-29 -> P2-10 (damage-receive latency), P2-11 (enemy movement smoothness).

---

## PHASE 2 — Run flow and the meta loop

**Goal:** a complete roguelike loop:
- spend Echoes between runs;
- choose a path;
- readable rooms, waves and transitions;
- a first-run tutorial;
- a mid-run checkpoint.

### P2-01 Echo shop: the "Shrine of Echoes" (BUG-15)
1. **`MetaProgression`:**
   - `public static int UpgradeCost(string id, int nextLevel)` with the price table below.
   - `public static bool TryPurchase(string id)`:
     ```
     level >= MaxLevel(id) → false
     !TrySpend(cost) → false
     SetUpgradeLevel(id, level+1); Save(); return true
     ```

   | Upgrade | Levels | Costs |
   |---|---|---|
   | Starting Health | 5 | 40 / 60 / 80 / 100 / 120 |
   | Starting Damage | 5 | 40 / 60 / 80 / 100 / 120 |
   | Starting Boon | 3 | 80 / 150 / 250 |
   | Reroll Tokens | 3 | 50 / 100 / 150 |

   Income is about 320 Echoes per win and 60–150 per loss. Power upgrades total about 1,580 Echoes, roughly 5 wins or 15 mixed runs. Variety unlocks come in P4-10.
2. **UI:**
   - Add a **SHRINE** button on the boot menu via `RoguelikeEntryPointPatcher`, additive.
   - It opens `MetaShopPanelFactory` (same idiom): 4 rows with name, level pips, cost and BUY. BUY is non-interactable when unaffordable.
   - Show "◈ ECHOES n" on the menu.
3. **Feedback:** a purchase triggers a haptic pulse (0.6, 0.1) and the `boonChosen` audio cue.
- **Tests:**
  - `TryPurchase_Insufficient_NoChange`
  - `TryPurchase_AtMax_False`
  - `TryPurchase_Success_DeductsLevelsPersists` (Save → Reset → Load round trip with `DirectoryOverride`)
  - `UpgradeCost_Table`

### P2-02 Reveal Forge and Treasure, sector cards, death and victory beats
1. **Forge** is no longer `skipReveal`. Load a small room and show a 2-card panel:
   - **MEND**: heal 60% of missing.
   - **TEMPER**: P4-07; until then, +1 reroll.
   - The P0-02 deferral already orders this correctly.
2. **Treasure** shows a single "TAKE" card with the boon (rarity-coloured burst VFX).
3. **Sector card:** after the sector-0/1 boss boon, show a 2.5 s world title "SECTOR 2 — THE PROGRAM" with the biome colour, heal 20% of missing, and offer **CONTINUE / SAVE & QUIT** (`SuspendRun`). This is the session-comfort checkpoint.
4. **Death beat:**
   - `EndRun(false)` latches `EndingRun` first (per A7.1).
   - It then waits 1.2 s unscaled with a desaturating vignette, a heartbeat haptic, and the `runLost` audio cue. **No shake.**
   - Implement as `StartCoroutine(DelayThen(1.2f, () => StartSceneLoad(runEndScene)))`.
5. **Victory beat:** 2 s "FRACTURE CLOSED" title plus the `runWon` cue.
- **Tests:** `RunDirectorTests.EndRun_LatchesBeforeDelay` (no double EndRun); `SectorHeal_20PercentOfMissing`.

### P2-03 Summary correctness (BUG-26)
- `RunSummary.RoomsClearedFor(depth, won)` returns `won ? 15 : depth`.
- `MetaProgression.NoteRunEnded(won ? TotalNodes : depth, won)`; display BEST as `n/15`.
- Update `RunSummaryTests` and `MetaProgressionTests`.

### P2-04 Branching map (replaces the linear map)
1. **Data, in `Core/Roguelike/`:**
   - Append `Shop` and `Event` to `RoomKind`.
   - `RunNode` gets `Lane`.
   - New `RunMap { RunNode[] Nodes; int[][] Next; int StartId; int Depth(int id); }`.
2. **Generator:** `RunMapGenerator.GenerateGraph(uint seed)`. Per sector, 5 rows:

   | row | lanes | kinds |
   |---|---|---|
   | 0 | 1 | Combat |
   | 1 | 2–3 | Combat 40 / Elite 25 / Event 15 / Treasure 10 / Shop 10 |
   | 2 | 2–3 | same; ≤1 Treasure and ≤1 Shop per sector |
   | 3 | 2 | {Forge, Shop} |
   | 4 | 1 | Boss |

   - Edges run from lane l to lanes l−1..l+1 of the next row.
   - Repair orphans by connecting to the nearest lane.
   - Depth = sector × 5 + row, so `RunScaling` is unchanged.
3. **`RunState`:**
   - `NodeIndex` becomes the node **id**; add `Depth`.
   - `Advance(int nextId)` validates the edge.
   - Add `List<int> Path`.
4. **`RunSnapshot`:** bump to v2 and add `path`. The P0-09 banking migration handles v1 runs. Update the G7 fixture.
5. **Path choice, two UIs:**
   - **Diegetic exit gates (default):**
     - `ArenaGeometryBuilder.BuildExitGates(parent, choices)` raises 1–3 arches on the north wall after the boon is picked.
     - Each arch has a big `TextMeshPro` label (kind plus a one-line hint, e.g. "ELITE — rarer boons") and a kind colour.
     - Walking into the arch's trigger box picks it.
   - **Panel fallback:** "CHOOSE YOUR PATH" with 2–3 big buttons, the same lazy-follow as P1-13. Used when `GameSettings.Seated` is on or the player hasn't moved for 6 s.
   - The wrist HUD gains a `NEXT:` line.
6. **Shop node:**
   - Spend **this run's unbanked Echoes** (bank-or-spend tension).
   - Offers: 3 boons priced by rarity (30 / 60 / 120) plus "MEND 25%" for 40.
   - Reuse `BoonOfferPanelFactory` with a price sub-label.
7. **Event node:** pure-data events with a 2-option panel. Each lives in `Data/Roguelike/Events/*.asset`: `RunEventDefinition { title, body, optionA{label, effects[]}, optionB{...} }`. Effects reuse boon effect kinds plus HP delta.
   - **Blood Pact:** −15 max HP → gain a Rare boon.
   - **Gamble:** 50% Epic / 50% take 25 damage.
   - **Meditate:** heal 30%.
   - **Forgotten Shrine:** spend 40 run-Echoes → +1 reroll and heal 15%.
- **Tests (`RunMapGraphTests`):**
  - golden kinds and edges for seeds 1 and 2026
  - BFS reaches every node
  - every non-final node has an out-edge, and the final node has none
  - exactly one Boss per sector, at row 4
  - row 3 contains Forge or Shop
  - per-sector caps on Treasure and Shop
  - `Advance(invalid)` returns false and does not move
  - snapshot v2 round-trip
  - v1 discard banks Echoes

### P2-05 Arena sizing by node kind (comfort)
- `RunScaling.ArenaHalfExtent(RoomKind)`: Combat 8, Elite 9, Boss 11, Forge/Treasure/Shop/Event 5 metres.
- `RunArenaController` uses it; the serialized field becomes a debug override when > 0.
- **Tests:** values per kind; `WaveComposer.Positions` stays in bounds at 5 and 8 m (extend the A5.8 test).

### P2-06 Front-arc spawning, telegraphed and deferred
- On `ActivateFront`, re-place each enemy with `WaveComposer.FrontArcPosition(headLocalXZ, headYawFwd, 4f, 7f, 70f, halfExtent, ref rng)`.
  - Use the substream `RunRng.ForNode(seed, nodeId*31+k)` so it stays deterministic.
  - Fall back to the pre-rolled point if no arc point fits.
- Activation is **queued**, not done inside the death callback:
  1. At `t + 1.2 s`, spawn a pooled emissive floor disc plus a spatial audio one-shot.
  2. Then `SetActive(true)`.
  - Pure helper: `ReleaseSchedule(now, deathTime, delay)`.
- **Tests:** `FrontArc_WithinCone_WithinRadius_InBounds_Y0`; `FrontArc_Deterministic`; `ReleaseSchedule_*`.

### P2-07 Explicit waves
- `WaveComposer.SplitWaves(N, cap 3)`. The next wave triggers when alive ≤ 1. The concurrency cap of 4 still holds by construction.
- **Tests:** sum == N, each wave ≤ 3, deterministic; the A5.8 gate still passes.

### P2-08 Onboarding (first run)
- Append `bool tutorialDone` to `MetaSaveData`.
- When it is false at node 0:
  - Compose 2 Scavengers.
  - Show a north-wall TMP sequence driven by events: "DRAW YOUR BLADE (grip at hip)" → `Grabbed`; "SWING TO CUT" → `SwordImpact`; "MEET THEIR STRIKE TO PARRY" → `SwordDeflected`; "POINT AND PULL TRIGGER TO CHOOSE" → `BoonChosen`.
- Set it to true on the first `RoomCleared`.
- **Tests:** `MetaSaveData_MissingTutorialField_DefaultsFalse`; `EnemyCount_FirstRun_Node0_IsTwo`.

### P2-09 Seated mode, handedness, teleport (comfort settings needed by the flow above)
Add to `GameSettings` and `SettingsPanel`:
- **Seated:** height offset via `XREyeHeightCalibrator.ApplyOffset(+0.45 m)`; relax the `ContinuousLocomotion` posture guard; gates fall back to the panel.
- **LeftHanded:**
  - swap the HUD mount to the right controller;
  - mirror the ray interactor and the katana holster side (`KatanaHolster`/`VRRig`);
  - `ParryFlowController.cs:24`'s hard-coded LeftHand reads the setting.
- **Locomotion: Smooth / Teleport.** Reuse the XRI teleport provider on the left stick, and keep snap-turn on the right. The arenas are small (P2-05), so teleport is cheap to support.
- **Tests:** `GameSettings_Roundtrip_NewFields`; `HudMountFor(LeftHanded)`.

### P2-10 Player damage-receive latency (BUG-29)
User report (Phase 1 headset runs): "a bit of delay in how the player receives damage". Investigate before changing anything; measure hit-lands to feedback in frames.
1. Check enemy hit timing vs the Active window: is damage applied at Active start, or only on a later overlap/physics tick (`MeleeAttacker`, `FixedUpdate` vs `Update`)?
2. Trace `Health.Damage` -> `Damaged` -> `CombatFeedbackController` / `Haptics` / `AudioDirector` for frame-delayed events (coroutines, queued events, pooled VFX warm-up, audio start latency).
3. Check the P1-01 pre-damage filter / `TimeScaleArbiter` hit-stop does not defer the player's feedback.
4. Fix only the confirmed cause; no camera shake, no per-frame allocs.
- **Test:** `PlayerHit_FeedbackFiresSameFrameAsDamage` (EditMode/PlayMode, event ordering).
- **Accept:** headset: hit, haptic and audio feel simultaneous with the blade connecting.

### P2-11 Enemy movement smoothness (visual polish)
User report: movement is functionally fine but visually ugly; needs to be much smoother.
1. Audit the current path: steering/turning (snap vs rate-limited), accel/decel, root motion vs procedural pose (`NpcWalkAnimator` 6-bone rig), foot sliding, sudden snaps on state change (windup/flinch/recover).
2. Pure-logic `MovementSmoothing` (internal): rate-limited yaw turn (deg/s), speed ramp with accel/decel limits, and walk-cycle phase driven by actual travelled distance to stop foot sliding.
3. Blend pose layers on state changes (walk -> windup -> recover) with a short ease instead of hard cuts; a flinch cancels cleanly (P1-04).
4. Constraints: Quest 90 FPS (11.11 ms), no per-frame allocations, no new `FindObjectsByType`, small bone count, no camera shake.
- **Tests:** `Smoothing_TurnRate_NeverExceedsLimit`; `Smoothing_SpeedRamp_NoStepChange`.
- **Accept:** headset: 3 enemy types (humanoid, drone, boss) move without visible snapping or foot sliding; Profiler shows no added frame cost or GC allocs on Quest.

### P2 exit
- Export Gate. G7 must cover the v1 → v2 snapshot migration.
- **G5 PCVR/Link smoke run (deferred from Phase 1):** run the full G5 on PCVR via Link on the Phase 2 build, in addition to the Quest run.
- Update `Roguelike-Design.md` §1/§4: runs return to `Phase6_Boot`, and the map is branching.
- Delete `RunLauncher` and the hub patch (default D-02). Remove its EditMode tests at the same time.
- Tag `roguelike-phase2`, version `0.3.0`.

---

## PHASE 3 — Enemy diversity and unique weaknesses

**Goal:**
- 11 distinct trash/elite archetypes and 3 multi-phase bosses on the **existing 14 Tripo prefabs**.
- Each has a unique, readable weakness, and every weakness also has a damage path that needs no ability.
- Elite affixes.

### P3-00 Phase 2 playtest carry-overs (do first)
Source: Phase 2 headset playtest, 2026-10-14. Items 1-2 are must-fix before any new Phase 3 work.
1. **Forge no-effect (BUG-30):** reproduce on device/PCVR and measure before changing anything. Check MEND amount at full vs missing HP, whether `Health.Current` actually changes, and whether TEMPER's +1 reroll is applied. Fix the confirmed cause, and make both effects visible (the healed amount, e.g. "+38 HP" or "HP FULL", and the reroll count on the HUD/panel).
2. **Gate `SceneDebugOverlay` behind `RONIN7_DEV` (BUG-31).** Test: `SceneDebugOverlay_AbsentInRelease` (define check).
3. **Dev tutorial reset (BUG-32), `RONIN7_DEV` only:** a dev action that sets `runsCompleted = 0` in memory so the P2-08 prompts can be verified in the headset.
4. **Handedness haptics (BUG-34):** route `CombatFeedbackController`, `AdrenalineFlow`, `BladeClashFeedback`, `HeartbeatHaptics` through the same handedness lookup as `ParryFlowController`. Test: `HapticHand_FollowsLeftHanded`. Resolved P3-00: not reproducible — all four pulse both hands (side-weighted for hits), handedness-neutral; no code change. Guard test `HapticHand_FollowsLeftHanded` covers the shared `HandednessRig.OffHand` lookup.
5. **Build output folders (BUG-36):** separate `Builds/Windows` (release) from `Builds/Windows-Dev`.
6. **Tracked Pose Driver warning (BUG-37):** investigate; add the Input System `TrackedPoseDriver` to the RunArena camera rig, or silence it with a note if it is harmless under OpenXR. Resolved P3-00: harmless, documented, no code change. The warning is a hardcoded type check in `XROrigin.Awake` (com.unity.xr.core-utils) for `UnityEngine.InputSystem.XR.TrackedPoseDriver`. Our rig tracks the camera with `Player/PoseFollower` (Input System Head actions, applied in Update + onBeforeRender, see `XRRigBuilder`); adding a TrackedPoseDriver would double-drive the head pose, so it is deliberately not added.
7. **Tuning knob to revisit (P2-10):** the parry window was shortened from ~1.0 s to ~0.48 s (`StrikeFraction` 0.35); the user said damage feels better. Re-check with the P3-02/P3-05 weakness and parry work; do not change it blind.
- **Accept:** Forge effect visible and confirmed on device; release build shows no debug label; EditMode green.

### P3-01 The weakness system (pure core)
- **New:** `Enemies/WeaknessRules.cs` (`Ronin7.Enemies`, pure static).
  ```csharp
  public enum WeaknessKind { None, Backstab, HeavyBreak, Recovery, Alternating, Reflect,
                             Linchpin, ParryGate, CounterHit, PostureOnly, Blink }   // append-only
  public enum WeaknessResult { Neutral, Resisted, Exploited }
  public readonly struct WeaknessContext {
      public readonly Vector3 EnemyPos, EnemyForward, SourcePos, HitPoint;
      public readonly float Speed; public readonly DamageType Type;
      public readonly bool SourceIsPlayer, SourceIsAlly, SightActive;
      public readonly bool Staggered, Attacking, Recovering, RecentlyBlinked;
      public readonly int HitSide, LastHitSide; public readonly float SinceLastHit; }
  public static class WeaknessRules {
      public static WeaknessResult Evaluate(WeaknessKind k, in WeaknessContext c, float heavySwingSpeed);
      public static float Multiplier(WeaknessResult r, float resist, float exploit);
      internal static bool IsBehind(Vector3 pos, Vector3 fwd, Vector3 src, float minAngleDeg = 110f);
      internal static int Side(Vector3 pos, Vector3 fwd, Vector3 hit); // reuse EchoHunter side math
  }
  ```
- **Rule table** (implement exactly this):

| Kind | Resisted when | Exploited when | Neutral otherwise |
|---|---|---|---|
| Backstab | from the front (< 110° off forward) and not staggered | from behind, or while staggered | — |
| HeavyBreak | front hit with `Speed < heavySwingSpeed` | front hit with `Speed ≥ heavySwingSpeed` (also force-staggers) | hit from behind |
| Recovery | during the charge (Attacking) | Recovering or Staggered | Chase/Idle |
| Alternating | same side as the last hit, within 4 s | opposite side within 4 s | after 4 s |
| Reflect | — | `Type == Projectile && SourceIsPlayer` (deflected bolt) | blade hits |
| Linchpin | — | — | always neutral; its death staggers buffed allies |
| ParryGate | not staggered | staggered | — |
| CounterHit | Idle/Chase (×0) | Attacking or Staggered, **or** `SightActive`, **or** `SourceIsAlly` | — |
| PostureOnly | always for HP (×0.2), but posture gain ×5 | — | — |
| Blink | — | within 1 s after a blink | otherwise |

### P3-02 Wiring into `Enemy`
1. In `Enemy.Awake`: `if (definition.weakness != WeaknessKind.None) health.DamageFilter = FilterDamage;`. This allocates one delegate per spawn and nothing per hit.
2. `FilterDamage(DamageInfo info)`:
   - Build the context from `state`, `transform`, `info`, `lastHitSide` and `lastHitTime`.
   - `SightActive` comes from `info.Source.TryGetComponent(out PlayerCombatModifiers m) && m.WeakpointSightActive`.
   - `SourceIsAlly` comes from `info.Source.TryGetComponent<AllyCombatant>(out _)`.
   - Evaluate the rule. Publish `HitResisted` or `WeaknessExploited`.
   - Set a `resistedThisHit` latch: `// ponytail: per-hit latch; move to a DamageInfo flag if a 2nd consumer appears`.
   - Return `Amount × Multiplier`. For `Reflect`, return `health.Max * exploitMultiplier`.
3. `Enemy.FlinchEnabled => !definition.superArmor && !ConsumeResisted();`. Resisted hits do not flinch and add no posture.
4. A HeavyBreak or ParryGate exploit calls the existing `ForceStagger()`.
   - Deviation: exploit force-staggers only if not already staggered - prevents stunlock. Melee backstab direction uses the hit point (not the player rig root).
5. **Events** (`Combat/CombatEvents.cs`, append): `HitResisted { Point, Victim }`, `WeaknessExploited { Point, Victim, Kind }`, `BossPhaseChanged { Boss, Phase }`, `EnemySpawning { Position }`, `RoomProgress { Remaining }` (if not added in P1).
- **Tests (`WeaknessRulesTests`):**
  - one test per table row, at both boundaries
  - `IsBehind_Boundary110`
  - `Side_Symmetry`
  - **`EveryWeaknessKind_HasAbilityFreeDamagePath`**: with `SightActive = false` and `SourceIsAlly = false`, some context must give a multiplier ≥ 1. This is the soft-lock gate.
  - `FilterDamage_Resisted_NoFlinchNoPosture` (EditMode with a GameObject; `Enemy` is testable through `InternalsVisibleTo`)

### P3-03 Weakness feedback (VR-safe)

| Event | Haptics (`CombatFeedbackController`) | Audio (`AudioDirector`; new slots `weaknessHit`, `hitResisted`) | VFX (`CombatVfxController`) |
|---|---|---|---|
| `HitResisted` | `PulseBoth(0.15, 0.03)`, a dull thud | low metallic clank, spatial | `DeflectFlash` at ¼ burst, blue-grey |
| `WeaknessExploited` | `PulseBoth(0.8, 0.12)` | bright "shing" plus a rising tone | gold `SwordSpark` max burst plus `RendererTint.Flash(1)` |

- Generate the clips with `ProceduralAudioSynth`.
- **Discoverability is in the world**: shield arc glow, emissive cracks, ghost opacity, floor glyph. No floating text.
- Tests: extend `CombatFeedbackControllerTests` and `CombatVfxTests` so each new event's `HandledCount` is incremented.

### P3-04 The archetype roster (data and behaviour)

All of these are `RL_` definitions plus at most one small `Enemy` subclass each. **No new state machine**: subclasses override `OnChaseTick`, `OnBeginAttack` and `OnActiveEnd`.

| # | Prefab | Archetype | Behaviour | Telegraph | Weakness | Key numbers |
|---|---|---|---|---|---|---|
| 1 | Ash-World_Scavenger | **Swarmer** | fast jab; the teaching enemy | 0.6 s, shrill cue | None (flinch on) | 30 HP, 2.0 m/s, active 0.35, cd 0.6, weight ↑ |
| 2 | Coil_Syndicate_Ganger | **Charger** (`ChargerEnemy`) | at 3–5 m: crouch, then a 4 m straight lunge, clamped to `dist + 1 m`; overshoots | 1.0 s + a ground streak `LineRenderer` | Recovery ×2.5 / ×0.5 while charging | 70 HP |
| 3 | Dominion_Trooper | **Shield trooper** | slow advance, 120° frontal guard (an emissive arc quad) | standard | HeavyBreak (5.5 m/s) ×0.15 / ×1.5 + guard break | 80 HP |
| 4 | Program_Operative_Grunt | **Pattern duelist** | reads your side | standard | Alternating ×0.2 / ×1.5 | 70 HP |
| 5 | Hunter_Drone | **Ranged gunner, flying** (`RangedEnemy`, P3-05) | hovers 1.6–2.0 m, kites to 5–7 m, slow bolt (4 m/s, r 0.12) | 0.8 s charge glow + rising tone | Reflect: a deflected bolt kills | 35 HP |
| 6 | Dominion_Scan-Drone | **Support** (`SupportDrone`) | hovers at the back; a beam to one ally gives it ×0.5 damage taken; flees at 4 m | visible beam `LineRenderer` | Linchpin: its death staggers the buffed ally | 25 HP |
| 7 | Humanoid_Automaton | **Armored heavy** (elite) | super-armor, big overhead | 1.2 s, deep cue | Backstab ×0.3 / ×2.5 | 160 HP, 18 dmg |
| 8 | Iron_Dojo_Warden-Cadre | **Parry master** (elite) | 2-hit chain from alternating sides | standard | ParryGate ×0.1 / ×2, stagger 2.0 s | 120 HP |
| 9 | Spectral_Grave-Guardian | **Phaser** (elite) | translucent drift; opaque during its own attack | it solidifies | CounterHit (Sight and Mirror always land) | 120 HP |
| 10 | Redaction_Construct | **Construct** (elite) | slow sweeping chop; emissive cracks grow on `PostureNearBreak` | cracks | PostureOnly; break bonus = 25% of max HP | 180 HP |
| 11 | Dream_Ghost_Manifestation | **Teleporter** (`BlinkEnemy`, elite) | blinks to a flank point 3 m away; cue plays 0.5 s before, *from the destination*, plus a floor glyph | glyph + positional audio | Blink ×1.75 within 1 s | 90 HP |
| B0 | The-Warden | **Gatekeeper** | P1 armored + super-armor; P2 at 50% calls 2 Scan-Drones | 1.0 s | Backstab, then Backstab + Linchpin adds | 450 |
| B1 | Vane_Wraith-6 | **Duelist** | P1 Alternating + feints (telegraph randomized 0.6–1.0 s, node RNG); P2 blinks behind the player | variable | Alternating → Blink | 650 |
| B2 | Maelgorn | **Final, 3 phases** | P1 HeavyBreak; P2 CounterHit + 2 Scavengers; P3 ParryGate 2-hit chain, super-armor | per phase | per phase | 300 / 300 / 300 |

Implementation notes:
- **Charger:**
  - Uses `Enemy.Displace(Vector3 delta, float seconds)` (new, in Enemies), which respects the `groundY` latch.
  - Clamp the lunge to player distance + 1 m and to `halfExtent − 0.5`. Pass the extent via `Enemy.Configure(def, arenaHalfExtent)`, because Enemies cannot see World.
- **Blink:** sets the transform with no fade. An enemy teleporting is comfort-safe; it is not camera motion. A pure `BlinkTarget(playerPos, playerFwd, side, 3f, halfExtent)` is tested for bounds.
- **Support beam:** keeps its single target reference, with no per-frame search. It re-targets on target death through `Health.Active`, at most once per second.
- **Hover drones:**
  - The baker offsets the `Visual_Skinned` and `Rig_Root` children and the capsule centre by `hoverHeight`.
  - The **root stays at y=0**, because the spawn math and A5.4 assume that.
  - Drones skip the 1.8 m normalisation and target about 0.8 m instead.
- **Spawn table:**
  - Update `RoguelikeDataBuilder` with the new weights: Swarmer 18, Charger 12, Trooper 12, Duelist 10, Gunner 10 (minDepth 2), Support 6 (minDepth 4, max 1 per room); the elites are eliteOnly.
  - Add the invariant `SupportDrone_AtMostOnePerRoom`.
- **Design review flag:** Construct `PostureOnly` net posture gain is x1.0 (the x5 posture multiplier is applied to the x0.2 HP damage). Unchanged; flagged for design review.

### P3-05 Ranged enemies and reflectable bolts
1. Add `"Ronin7.Enemies"` to `Scripts/Ship/Ronin7.Ship.asmdef`. There is no cycle: Enemies → Core and Combat only. **Ship still must not reference Player.**
2. **`Ship/RangedEnemy.cs : Enemy`:**
   - `IsInLandHitRange() => false`
   - `TryDetectParry() {}`
   - `OnChaseTick`: kite to 5–7 m
   - `OnActiveEnd`: `pool.Fire(gameObject, muzzle, LookRotation(head − muzzle), 4f, AttackDamage, 4f, 0.12f, color, null)`
   - The pool is found once in `Awake` with `FindAnyObjectByType<ProjectilePool>()` (ponytail note).
3. **`RoguelikeArenaBuilder`** bakes one `ProjectilePool` (capacity 8) into RunArena.
4. **`Ship/Projectile.cs` `TryHit`:**
   - Before the `IDamageable` lookup: if `other.GetComponentInParent<BladeDamager>()` has `Speed ≥ 2.5` and the bolt is not already reflected → `Reflect(playerRoot)`.
   - `Reflect` swaps the owner to the player, aims at the original firer, doubles the speed and sets `reflected = true`.
   - Pure helper: `ReflectDirection(boltPos, targetPos)`.
5. **Player feedback:** when the bolt hits a `CharacterController`, publish `PlayerHit(damage, point, ownerPos)`. That provides directional haptics and the vignette.
- **Tests:** `ReflectDirection_PointsAtTarget`, `ReflectDirection_ZeroDistance_Reverse`, `Reflect_PlayerProjectile_Exploits`.

### P3-06 Elite affixes
- **New:** `World/Roguelike/EliteAffixes.cs` (pure).
  - `enum EliteAffix { Armored, Swift, Unflinching, Vampiric, Volatile }` (append-only).
  - `Pick(int sector, ref RunRng rng)` uses a **separate stream**, `RunRng.ForNode(seed, nodeId ^ 0x0E117E)`, so the golden vectors don't move.
  - `Apply(EnemyDefinition clone, EliteAffix a)`.

| Affix | Effect | Tell (rim colour via MPB) |
|---|---|---|
| Armored | weakness None → Backstab; otherwise resist ×0.5 | steel blue |
| Swift | moveSpeed ×1.35, cooldown ×0.7; **telegraph unchanged** | yellow |
| Unflinching | superArmor, postureMaxFraction ×1.5 | white |
| Vampiric | heals 50% of landed damage (one line in `LandHit` behind `definition.vampiric`) | red |
| Volatile (bomber) | on death: a 1.2 s growing floor ring (pooled quad), then a 2 m blast via a `Health.Active` distance check | orange pulse |

- Count: 1 affix in sectors 0–1, 2 in sector 2. Never Swift together with Volatile.
- Applied in `RunArenaController.BuildScaledDefinition` when `request.IsElite`.
- **Tests:** `Pick_Deterministic` (golden), `Pick_Sector0_One`, `Apply_Swift_TelegraphUnchanged`, `Pick_NeverSwiftPlusVolatile`, `Volatile_BlastRadius` (pure).

### P3-07 Boss phases and adds
- `EnemySpawnTable.BossEntry` gains `EnemyDefinition[] phases`. Each phase is cloned and scaled to its share of `BossTargetHealth`.
- `Enemy.ConfigurePhases(EnemyDefinition[] next)`: sets `health.DeathInterceptor = AdvancePhase; health.ReviveFraction = 1f`.
- `AdvancePhase()`:
  - returns false when no phases remain;
  - otherwise: `definition = next[i++]`, `health.Configure(definition.maxHealth)`, re-configure posture and the weakness filter, `ForceStagger()` with a 2 s stagger, publish `BossPhaseChanged`, return true.
- **Adds:** `RunArenaController` subscribes to `BossPhaseChanged` → `SpawnAdds(entryIndex, count)` through its normal `SpawnEnemy` + `ActivateFront` path. This keeps the 4-alive cap and the clear logic. **The boss never instantiates adds itself** (A5.1).
- `OnEnemyDied` destroys every phase clone (A5.7).
- Boss bar: a diegetic bar on the north wall. A quad scaled by `HealthBarFill(current, max)` (clamped 0..1) via MPB. Segment markers at the phase thresholds.
- **Tests:** `Advance_TrueWhilePhasesRemain_FalseAfter`, `Advance_SwapsDefinitionInOrder`, `BossAdds_RespectConcurrentCap`, `HealthBarFill_Clamps`.

### P3-08 Enemy health bars (non-boss)
- Shown only after the first hit; hidden 4 s after the last.
- A yaw-billboard quad 0.25 m above the head, with the fill driven by MPB. No Canvas per enemy.
- **No damage numbers** (VR clutter).

### P3-09 Drone and boss movement smoothness (BUG-38)
User report, Phase 2 headset playtest: after P2-11 humanoids are fine, drones and bosses are not. Builds on `MovementSmoothing` (`Enemies/MovementSmoothing.cs`; per-definition `turnRate`/`accel`/`decel`; drones 300/3/3, bosses 150/2.5/4).
1. **Drones:** hover/bank/strafe feel instead of walking logic: bob and bank into the direction of travel, ease strafe direction changes, no instant reversals.
2. **Bosses:** weight: turn in place before travelling, anticipation before a charge, heavier decel; blend between phases and attack states (ties into P3-07 `ForceStagger`).
3. Tune per-definition values; keep it in `MovementSmoothing` plus thin per-type pose code. No new `Find*`, no per-frame allocations.
- **Tests:** `Smoothing_Drone_BankFollowsLateralAccel`; `Smoothing_Boss_TurnInPlaceBeforeMove`.
- **Accept:** headset confirms drones and bosses look smooth; no added frame cost or GC allocs (Profiler on Quest).

### P3 exit
- Export Gate.
- G6 perf check with the **worst case**: a boss in phase 2 with 2 adds, 1 Volatile ring, 8 bolts and VFX.
- Amendment 11 (the weakness contract and the soft-lock gate). (9 and 10 were already used by Phase 1/2 numbers.)
- Tag `roguelike-phase3`, version `0.4.0`.

**Phase 3 signed off 2026-10-18** (Quest 3S, `Ronin7_0.4.0-dev.apk`, versionCode 4). Logged run: depth 10, 27 kills, 274.9 s, died to Ash-World_Scavenger, seed 1535681662 (`Backups/playtest_0.4.0_20261018_160159/runlog.jsonl`).
- **PASS (user report):** bosses okay (phases, adds, boss bar); Forge effect visible, green scene label gone, onboarding reset works, drone and boss smoothness good. This closes the device-confirm parts of BUG-30 and BUG-38.
- **Not verified, carried forward:** G6 worst-case profiling and the Mobile-tier in-editor render check (see the G5/G6 carry-over note in Part B). Comfort and performance "fine" is subjective only.
- **New findings** BUG-39..41, handled in P4-00.

---

## PHASE 4 — Player stats, skills and boon expansion

**Goal:**
- A stat sheet where every stat changes physical play.
- 8 new VR-native skills in input-safe slots.
- About 30 new boons forming 7 build archetypes.
- Forge tempering, curses and duos.
- Meta unlocks that add variety: loadouts, heat.

### P4-00 Phase 3 playtest carry-overs (do first)
Source: Phase 3 headset playtest, 2026-10-18. Item 1 needs a design pass before any code.
1. **Weakness readability (BUG-39), HIGH:** write a short design first (strengthen per-archetype tells and/or a first-encounter cue, e.g. one-time prompt or slow-mo hint on the first weakness hit, plus a clear hit-confirm distinction between resisted and weakness-exploit). Then implement. Must stay VR-safe: no camera shake, no damage numbers. **Accept:** a fresh player can say why a hit did more damage, confirmed on device.
2. **Archetype distinctness (BUG-40):** per-archetype silhouette/tint/telegraph pass so Shield Trooper and Scan Drone are recognisable at a glance. First use item 3 logging to confirm they spawn (rule out a spawn bug). Scan Drone design unchanged. **Accept:** user names each archetype in a playtest.
3. **RunLog expansion (BUG-41):** add per-archetype spawn and kill counts, elite and affix spawns, resisted vs weakness-exploit hit counts, sector, and abandoned runs (not only finished). Keep `runlog.jsonl` backward-readable (append fields only). **Test:** `RunLog_RecordsAbandonedRun_AndArchetypeCounts`.
4. **Wifi playtest recording for v0.5.0:** adb over tcpip plus headset screen capture so sessions can be reviewed. Tooling/docs only (can sit behind `RONIN7_DEV`).
5. **Carried-forward verification:** G6 worst-case profile (boss P2 + 2 adds + Volatile ring + 8 bolts) and the Mobile-tier in-editor render check, both not run at Phase 3.
- **Accept:** items 1-3 verified on device; item 5 recorded in the gate; EditMode green.

### P4-01 Generic stat slots (no class per stat)
1. **`BoonEffectKind` is append-only.** Add the comment and the test `BoonEffectKind_ExistingValues_ArePinned` (BladeDamageMultiplier=0 … GrantAbility=6).
2. In `BoonInventory`, make `Sum(kind)` and `Product(kind)` public. The named properties stay.
3. In `PlayerCombatModifiers`, add `float[] boonStats` with `Boon(kind)` and `internal SetBoon(kind, v)`. Each value is a **bonus fraction**, and 0 is neutral.
4. `RunDirector.ApplyBoonInventoryToRig` loops over the kinds once per load and once per pick.
5. **Rule:** consumers read their stat **at use time**, never cached in `Awake`. `onLoaded` runs after `Awake`, and `ParryFlowController:92` shows the correct pattern.

### P4-02 The stat sheet (append these `BoonEffectKind`s)

| Stat (kind) | Base | Cap | Consumer (exact site) | Physical meaning |
|---|---|---|---|---|
| Max HP (exists) | 100 | 220 | `RunDirector` → `Health.Configure` | buffer for unseen hits |
| Blade damage (exists) | 1.0 | 2.0 | `PlayerCombatModifiers.DamageMultiplier` → `BladeDamager.TryHit` | power curve |
| **EdgeSensitivity** | 1.0 | thresholds ×0.70 | `WeaponDefinition.DamageForSpeed(speed, thresholdScale)` overload; the sweep gate at `BladeDamager:98` uses the same effective min; swing-end dedup stays on the raw threshold | less arm fatigue; helps seated play; **does not** raise max damage |
| **PostureDamage** | 1.0 | 2.0 | `PostureMeter.OnDamaged:83`, resolving mods from `info.Source` (cached per meter) | rewards committed heavy strikes |
| **Precision** | ×1.25 | ×2.0 | `BladeDamager.IsPrecisionHit` (P1-06) | aim and technique instead of random crits |
| **ParryWindow** | 0.12 s | +0.04 s | `MeleeAttacker.Deflect:318` | covers controller latency |
| **StaggerDuration** | per-enemy | ×1.5 | `MeleeAttacker.Deflect:327` | time to step in and cut |
| **DamageReduction** | 0% | 40% | `Health.IncomingDamageMultiplier` (P1-01) | survive hits from behind without inflating HP |
| Heal on kill (exists) | 0 | 10 | `RunDirector.OnEntityDied`; **also check that the victim has an `Enemy`** (no healing from Mirror allies) | sustain through aggression |
| **AbilityHaste** | 0 | 40% | `PhaseStepController.BlinkRoutine:97`, `MirrorSummonLogic.TrySummon`, `OverdriveLogic.AddCharge(1+h)` | enables ability builds |
| **PhaseCharges** | 1 | 3 | `PhaseStepController.Update`: charges + recharge timer | dodge rhythm |
| **EchoGain** | 1.0 | 1.5 | `RunDirector.OnRoomCleared:290` | meta economy |
| **Luck** | 0 | 3 | `BoonOfferPicker.Pick(luck)`: +4 Rare / +2 Epic tier weight per point | build steering |

**Excluded on purpose:**
- move speed (comfort, A1.3)
- attack speed (it's the player's arm)
- blade reach or hitbox size (breaks proprioception)
- random crit
- flat armor

**Tests:** one per consumer, through pure helpers, e.g. `DamageForSpeed_ThresholdScale_ReachesMaxEarlier_SameMax`, `ParryQuality_WindowBonus`, `IncomingDamage_Capped40`, `PhaseCharges_RechargeSequence`.

### P4-03 Input slots (no binding collisions)
- **Weapon Art:** right trigger while the sword is held. One at a time; a new one replaces the old.
- **Off-hand Art:** left trigger with an empty left hand. One at a time.
- **Passives:** no input.
- **A, B and X get no new holds.** They already carry 2–4 interactions each.
- `RunState.WeaponArtId` and `OffhandArtId` are appended snapshot fields.
- Add `Ronin7Input` actions `Gameplay/WeaponArt` (`<XRController>{RightHand}/triggerPressed`) and `Gameplay/OffhandArt` (left). First verify that nothing on foot enables `Right/Activate` (see the note at `XRRigBuilder.cs:1136`).

### P4-04 New skills (`Ronin7.Player`; pure logic class + thin MonoBehaviour each)

| ID | Skill | Slot / input | Mechanic | Pure logic and tests |
|---|---|---|---|---|
| S1 | **Riposte** | passive | after a `PerfectParry`, the next hit on **that attacker** within 1.2 s does ×1.75 damage and +100% posture. Applied inside the **boon** group via `mods.DamageMultiplierFor(victim)` | `RiposteLogic`: `MatchingTargetInWindow`, `OtherTarget_None`, `AfterWindow_None`, `ConsumedOnFirstHit` |
| S2 | **Iaido quick-draw** | passive gesture | grab from `KatanaHolster` and reach ≥ 4.5 m/s within 0.25 s → the first hit within 0.6 s does ×2.5. Re-arms only after re-sheathing | `QuickDrawLogic` (Armed → Drawing → Primed → Spent): `FastDraw_Primes`, `SlowDraw_No`, `Spent_NeedsResheathe`, `Expires_0_6` |
| S3 | **Zanshin** | passive | perfect parry → time scale 0.4 for 0.6 s real; 5 s cooldown; appended `TimeScaleChannel.Zanshin`; `OnApplicationPause` failsafe | `CooldownBlocks`, `ReleasesOnDisable` |
| S4 | **Charged Slash** | Weapon Art: hold 0.8 s (haptic ramp), release during a ≥ 5 m/s swing | one `SphereCastNonAlloc` (r 0.4, 6 m) along the swing plane; 60% of `DamageForSpeed` × mods to each hit; 6 s cooldown (haste applies) | `ChargeLogic`: `EarlyRelease_No`, `SlowSwing_No`, `Fire_Cooldown`, `Haste` |
| S5 | **Blade Throw & Recall** | Weapon Art (alternative to S4): release grip while holding the trigger at ≥ 4 m/s; squeeze grip on an empty hand to recall over 0.35 s | `KatanaHolster.SuppressNextResheathe`; `BladeDamager` stores the **wielder root** on grab and uses it as `DamageInfo.Source` while thrown | `ThrowLogic`: `ReleaseNoTrigger_Resheathes`, `FastWithTrigger_Throws`, `Recall_WithinDuration` |
| S6 | **Kiai Palm** | Off-hand Art: left trigger + left hand moving ≥ 4 m/s | within 2.5 m: 25 posture, 0.4 m shove; staggers enemies near breaking; 8 s cooldown; iterates `Health.Active`; new `PostureMeter.AddPosture(float)` | `BelowSpeed_No`, `RadiusOnly`, `Cooldown` |
| S7 | **Chain Hook** | Off-hand Art: aim (ray, 8 m), then yank toward the body at ≥ 2.5 m/s | pulls the **enemy** 3 m toward the player over 0.25 s and staggers it; never inside 1.0 m. **Never pulls the player** (sickness) | `YankSlow_No`, `PullClampedToStandoff` |
| S8 | **Element Imbue** | Off-hand Art: hold the trigger and sweep the empty left hand from blade base to tip within 0.5 s | 8 s imbue with an owned element (Bleed/Storm); doubles proc rate; emissive tint via `RendererTint`, **no point light** | `BaseToTip_Triggers`, `TipToBase_No`, `Expires` |

**Fixes to the existing abilities:**
- **Phase Step:** direction = left stick when past the deadzone, otherwise head-forward. Add 0.2 s of invulnerability during the fade (`IncomingDamageMultiplier = 0`).
- **Mirror:** `AllyCombatant.Configure(float dmg)`, with damage = 8 × `RunScaling.HealthMultiplier(depth)` × `BoonMultiplier`.

**Unlock path:**
- S1, S2 and S3 come from boons (P4-05).
- S4–S8 are Weapon or Off-hand Arts, offered as Epic boons **only after** the matching slot is unlocked in the shrine (P4-10).

### P4-05 Boon system expansion
1. **`BoonDefinition`** (additive):
   - `[Flags] BoonTag tags` (Parry, Flow, Bleed, Storm, Executioner, Ability, Bulwark, Curse)
   - `string[] requiresTags`
   - `bool hasSecondary; BoonEffectKind secondaryEffect; float secondaryMagnitude`
   - `Sprite icon` (filled in P5)
2. Append `BoonRarity.Duo = 3`.
3. **Picker** (on top of P1-08):
   - ×1.5 weight within a tier for boons that share a tag with owned boons;
   - Duo boons are eligible only when every required tag is owned.
4. **One proc host:** `Player/RunBoonProcs.cs`, added by `RoguelikeArenaBuilder`.
   - Subscribes to `EntityDamaged` (Source == rig), `EntityDied`, `PerfectParry`, `BladeClash`, `PostureBroken` and `PlayerHit`.
   - Runs one DoT list (≤ 5 entries) ticking at 4 Hz.
5. **Status damage:**
   - Append `DamageType.Status`.
   - `MeleeAttacker.OnDamagedFlinch` and `PostureMeter.OnDamaged` early-return on `Status`; otherwise DoT would stun-lock.
   - `RunBoonProcs` ignores Status damage for its own procs, so they don't loop.
6. **Retunes:**
   - Keen Edge: +5% damage **and** +5% posture.
   - Ironskin: +10 max HP and heal 10.
   - Flow Initiate: streak idle timeout 6 → 9 s, +3%.
   - Combo Initiate becomes **Reversal**: combo also advances on a swing-direction reversal against the same target. This fixes single-target fights (BUG-20). `SwordImpact` gets an appended velocity field.
7. **New boons:** create them as assets via `BoonCatalogBuilder`.

| # | Name | Rarity | Tags | Effect |
|---|---|---|---|---|
| 1 | Iron Wall | C | Parry | +0.02 s perfect window (max 2) |
| 2 | Long Stagger | C | Parry | +20% stagger duration (max 2) |
| 3 | Riposte | R | Parry | grants S1 (×1.75; +0.25 per extra stack, max 2) |
| 4 | Counterweight | R | Parry | perfect parry heals 4 (max 2) |
| 5 | Zanshin | E | Parry | grants S3 |
| 6 | Quick Draw | R | Executioner | grants S2 |
| 7 | Momentum Keeper | C | Flow | combo window +0.4 s (max 2) |
| 8 | Whirlwind | R | Flow | a swing hitting ≥ 2 enemies does +30% to each |
| 9 | Serrated Edge | C | Bleed | bleed = 15% of the hit over 3 s (+10% per stack, max 3) |
| 10 | Open Veins | R | Bleed | bleeding targets take +20% blade damage |
| 11 | Exsanguinate | R | Bleed | killing a bleeding enemy heals 6 |
| 12 | Static Edge | C | Storm | every 4th hit chains to the nearest enemy within 4 m for 12 × BoonMult (one pooled `LineRenderer`) |
| 13 | Conductor | R | Storm | +1 chain jump, +1.5 m |
| 14 | Thunderclap | R | Storm | `BladeClash` → 2.5 m shock: 20 damage + 25 posture |
| 15 | Heavy Hand | C | Executioner | +25% posture damage (max 3) |
| 16 | Guillotine | R | Executioner | posture-break bonus ×3 |
| 17 | Headhunter | C | Executioner | precision +0.25 (max 3) |
| 18 | Quickened | C | Ability | 12% haste (max 3) |
| 19 | Afterimage | R | Ability | +1 Phase Step charge |
| 20 | Overclock | R | Ability | Overdrive charge +50%; heal 1 per hit during Overdrive |
| 21 | Echo Twin | R | Ability | Mirror +10 s; ally scales with depth |
| 22 | Lacquered Armor | C | Bulwark | −8% incoming damage (max 3) |
| 23 | Last Stand | R | Bulwark | below 30% HP: +35% damage, −15% incoming |
| 24 | Glass Edge | R | Curse | +35% damage, −25 max HP |
| 25 | Blood Price | R | Curse | heal on kill +8; Forge MEND disabled |
| 26 | Reckless Flow | R | Curse, Parry | +12% per streak stack, but a non-perfect deflect breaks the streak |
| 27 | Hollow Oath | R | Curse | Epic tier weight ×2 for the run, −20% max HP |
| 28 | Thunder Riposte | Duo | Parry + Storm | riposte hits chain to everything within 4 m |
| 29 | Crimson Tide | Duo | Bleed + Flow | combo ≥ 3 → bleed ×2 |
| 30 | Ghost Step | Duo | Ability + Parry | a Phase Step within 0.25 s before an enemy's Active phase counts as a perfect parry (needs public `MeleeAttacker.TimeToActive`) |

**Archetypes:**
- **Kensei** (parry): 1–5, 26, 28
- **Dancer** (flow): 7–8, Reversal, 29
- **Hemorrhage** (bleed): 9–11, 29
- **Storm**: 12–14, 28
- **Executioner**: 6, 15–17
- **Shadow** (ability): 18–21, 30
- **Bulwark**: 22–23

**Tests (`BoonCatalogInvariantTests` and others):**
- `Duo_RequiresTwoValidTags`
- `Curse_HasNegativeSecondary`
- `EveryId_Unique`
- `DuoIneligibleWithoutTags`
- `TagAffinity_RaisesWeight`
- `StatusDamage_DoesNotReproc`
- `FlinchTiming_StatusNeverFlinches`
- `LastStand_TogglesAt30Percent`

### P4-06 Phase Step and Overdrive tuning pass
Use `runlog.jsonl` (P0-11) to check pick rates: no boon should be picked under 5% or over 40% when offered. Adjust the magnitudes in the builder and re-bake.

### P4-07 Forge Tempering
- The Forge's TEMPER card raises one owned non-Epic boon's magnitude by ×1.5.
- Stored in `RunState.TemperLevels` (snapshotted as a list).
- `BoonInventory` multiplies by `1 + 0.5 × temper`.
- **Test:** `BoonInventory_Temper_ScalesMagnitude`.

### P4-08 Weapon loadouts
New `WeaponDefinition` assets:

| Weapon | Min / reference speed | Damage | Cooldown | Style |
|---|---|---|---|---|
| **Nodachi** | 2.0 / 7 m/s | 14–60 | 0.35 s | big committed swings |
| **Tanto** | 1.0 / 4.5 m/s | 6–28 | 0.18 s | flicks; seated-friendly |
| **Twin Wakizashi** | — | 6–26 each | — | a second `Sword` in the left hand: parry with one, cut with the other |

- `BladeDamager.SetDefinition(WeaponDefinition)` is called from `ApplyBoonInventoryToRig`, because `Awake` caches `definition` too early.
- `RunState.LoadoutId` is snapshotted. The visual meshes come from `ArtPrefabBuilder` variants (P5).
- The loadout is picked on a "LOADOUT" rack in the boot menu.
- **Test:** `Loadout_AppliesDefinitionAfterLoad`.

### P4-09 Fracture Pressure (heat), unlocked after the first win
- `MetaSaveData.heatRanks` (a list) is snapshotted into `RunSnapshot`.

| Rank | Effect | Max ranks |
|---|---|---|
| Sharpened Program | enemy damage +15% | 3 |
| Hardened Shells | enemy HP +15% | 3 |
| Quick Telegraph | telegraph ×0.9, **hard floor 0.6 s** | 2 |
| Swarm Protocol | +1 **total** enemies per Combat room (never raises max concurrent) | 2 |
| Rusted Forge | MEND 30% | 1 |
| No Second Chances | revives disabled | 1 |
| Unforgiving Guard | non-perfect deflects take 30% chip damage | 1 |
| Escorted Bosses | +1 trash add | 1 |

- Echo multiplier = 1 + 0.1 × total ranks.
- **Daily Fracture:** a fixed date-seed plus a fixed heat set. It is cheap because `RunRng` is deterministic.
- **Tests:** `Heat_TelegraphFloor_0_6`, `Heat_Swarm_NeverExceedsMaxConcurrent`, `Heat_EchoMultiplier_Linear`, `DailySeed_StableForDate`.

### P4-10 Shrine variety unlocks
Extend the P2-01 table:

| Unlock | Cost (Echoes) |
|---|---|
| Nodachi / Tanto | 150 each |
| Twin Wakizashi | 300 |
| Weapon Art slot | 250 |
| Off-hand Art slot | 250 |
| Archetype packs (Bleed / Storm / Executioner boons enter the pool only once bought) | 120 each |
| **Keepsake**: start the run with one Epic you have picked in a past run | 200 each |

### P4-11 Split currencies: Shards vs Echoes (BUG-33, BUG-35, D-11)
Decision D-11 (user, 2026-10-14): **fully separate**. Source: Phase 2 headset playtest.
1. **Shards** (working name): in-run currency, earned per room, spent at the Shop and in events (Forgotten Shrine), shown live on the wrist HUD, **lost when the run ends** and never converted to Echoes.
2. **Echoes:** only from the end-of-run result (keep totals near current: ~320 win, 60-150 loss), spent only at the Shrine.
3. Add shard fields to `RunState`/`RunSnapshot`. **Bump `RunSnapshot.CurrentVersion` together with the P0-09 banking migration** (v2 runs bank their unbanked echoes on discard). Add the `RunRng.ForNode` seed mix (BUG-35) in the same bump, because it changes the golden vectors (map-drift rule, P0-09 step 7).
4. Relabel Shop, events, HUD and summary so the two names never overlap.
- **Tests:** `Shards_LostOnRunEnd_NeverBanked`; `Echoes_FromResultOnly`; `VersionMismatch_BanksEchoes_V2`; `ForNode_LowSeeds_VaryFirstDraw`. Add a `TestData/saves_phase4/` fixture (G7).
- **Accept:** Shop usable regardless of Shrine spending; HUD shows live Shards; G7 loads the v2 fixture.

### P4 exit
- Export Gate.
- `MetaSaveData` stays v1, with appended fields only. Add the test `MetaSave_V1WithoutNewFields_LoadsDefaults`.
- Amendment 10 (stat sheet, input slots, Status damage).
- Tag `roguelike-phase4`, version `0.5.0`.

**Phase 4 signed off 2026-10-23** (user: v0.5.0 "played fine" on Quest 3S; tag `roguelike-phase4`). Version `0.5.0` / versionCode 5, EditMode 1785/0/0. Gates G2/G6/G8 were not run separately; the user waived them and moved on to Phase 5. Remaining open bugs carry forward to Phase 5.
- [x] P4-00 a-e Phase 3 carry-overs: BUG-39 weakness tells/teach, BUG-40 marks + art height, BUG-41 RunLog, RONIN7_DEV G6 worst-case hook, wifi playtest script (`1c07695`)
- [x] P4-01 generic stat slots (`1e133e0`)
- [x] P4-02 stat sheet, 10 stats + consumers (`e09a8b9`)
- [x] P4-03 Weapon Art / Off-hand Art input slots (`393743a`)
- [x] P4-04 eight skills S1-S8 (`76bf835`), plus no PlayerHit during Phase Step i-frames (`1f792a6`)
- [x] P4-05 boon expansion, 30 boons / 7 archetypes (`eeeacdc`)
- [x] P4-06 offer-rate tuning + runlog analysis (`1df6695`)
- [x] P4-07 Forge Tempering (`5e3cd64`)
- [x] P4-08 loadouts: Nodachi, Tanto, Twin Wakizashi (`226cc97`)
- [x] P4-09 heat ranks + Daily Fracture (`520e1eb`)
- [x] P4-10 Shrine unlocks: weapons, Art slots, packs, Keepsakes (`2a1a5b7`)
- [x] P4-11 Shards / Echoes split (`549da4c`); RunSnapshot v3 migration, seed mix, `saves_phase4` fixture (`979be03`)
- Amendment 12 recorded in `Roguelike-Design.md`.

**Phase 4 Export Gate**
- [x] G1 EditMode green: 1785/0/0
- [~] G2 PlayMode green: not run, waived by user 2026-10-23
- [x] G3 PCVR build (`Builds/Windows`, 2026-10-19)
- [x] G4 Quest build + install: `Ronin7_0.5.0.apk`, 0 errors; versionCode 5 installed on Quest 3S 2026-10-19
- [x] G5 device smoke run: user playtest, "played fine" (2026-10-23)
- [~] G6 frame budget on device: not profiled, waived by user; carried to P5-00
- [x] G7 save compatibility: `TestData/saves_phase4` fixture + tests green
- [~] G8 VRC sanity: not run, waived by user
- [x] G9 ship: tag `roguelike-phase4`

---

## PHASE 5 — Graphics: "details everywhere"

**Goal:** three distinct, baked, detailed biomes with a visible space vista, readable VFX for every combat event and ability, a hero blade and hands, and polished diegetic UI, all inside the Quest budget.

### P5-00 The performance budget (enforced at every step)

| Metric | Quest 2 | Quest 3 | PCVR |
|---|---|---|---|
| GPU frame | ≤ 10 ms @90 (12.5 ms @72) | ≤ 10 ms | ≤ 8 ms on min-spec |
| CPU main + render | ≤ 8 ms | ≤ 8 ms | ≤ 6 ms |
| Draw calls | ≤ 120 | ≤ 175 | ≤ 600 |
| SetPass | ≤ 35 | ≤ 50 | ≤ 150 |
| Triangles | ≤ 500k | ≤ 800k | ≤ 3M |
| Texture memory | ≤ 350 MB | ≤ 600 MB | ≤ 2 GB |
| Live particles | ≤ 120 | ≤ 200 | ≤ 800 |
| Realtime lights per object | ≤ 2 | ≤ 2 | ≤ 8 |
| Shader variants (Android) | ≤ 3k | ≤ 3k | — |

**Per-frame allocation on Quest 3:**

| Item | Draw calls | Triangles |
|---|---|---|
| Room shell (static-batched) | ≤ 60 | ≤ 150k |
| Props | ≤ 20 | ≤ 30k |
| Sky + vista | 3 | — |
| 4 enemies + blob shadows | 8 | ≤ 25k |
| Hands + sword | **≤ 6** | — |
| VFX | ≤ 15 | — |
| UI | ≤ 10 | — |
| **Total** | **≈ 130** | — |

**Measurement (repeatable, in-editor proxy):** `Ronin7.Editor.PerfBudgetProbe` (`Scripts/Editor/Perf/`). Enter play mode on `Phase6_Boot`, `RunDirector.Instance.StartRun(2026)`, then `PerfBudgetProbe.Run(label, minEnemies)`. It waits for the enemies and the load fade, makes the player invulnerable, samples GC for 30 frames with time running, freezes time, raises Camera.main to 1.6 m, poses both hands in a guard stance in view, and then for Mobile_RPAsset (quality 0, Low knobs, post on = Quest 3 path) and PC_RPAsset samples draws (sum of the Unity 6.5 split draw-call counters), SetPass, tris, live particles and texture memory, renders a post-processed PNG and checks luma ≥ 0.03 and magenta ≤ 0.1 %. Output: `Project/Logs/PerfProbe/report.md` + PNGs. **G6 worst case:** `PerfBudgetProbe.SetDevDefine(true)` (recompile), start the run, `DevJumpToBoss()`, then `DevRunTools.SpawnG6WorstCase()` and `Run(..., 3)`; always `SetDevDefine(false)` afterwards. Caveats: GC includes ~9 KB/frame of editor/MCP noise (device profiling owns the gameplay GC number); texture memory is the editor total; the sword lies loose (no controllers in the editor), so it is not in view.

**P5-00 baseline (2026-10-23, v0.5.0 content, greybox arena):**

| Scene | Tier | Draws | SetPass | Tris | Particles | Luma | Magenta | Quest 3 |
|---|---|---|---|---|---|---|---|---|
| Node 1, 3 enemies | Mobile | 88 | 32 | 34.5k | 0 | 0.087 | 0 | PASS |
| Node 1, 3 enemies | PC | 94 | 38 | 34.5k | 0 | 0.087 | 0 | PASS |
| G6 worst case | Mobile | 107 | 44 | 37.7k | 16 | 0.205 | 0 | PASS |
| G6 worst case | PC | 113 | 50 | 37.8k | 16 | 0.221 | 0 | PASS |

The hands are about 53 of the 88 node-1 draws (35 draws with them out of view), so P5-02 is the biggest single win. SetPass 44 in the G6 case is close to the Quest 3 limit of 50; watch it in P5-03 (VFX). Device frame time (OVR Metrics, ≤ 1 % stale frames at 90 Hz) is still owed at the P5 exit.

**Probe tier caveat (fixed in P5-05 Rust):** Standalone play mode excludes the "Mobile" quality level, so every probe run before the fix measured PC_RPAsset (with Low knobs) under the "Mobile" label, including the baseline above. The probe now forces the tier's URP asset through `QualitySettings.renderPipeline` for each pass and clears the override when it finishes.

### P5-01 URP and Quest settings trims
In `Project/Assets/Settings/Mobile_RPAsset.asset`, set:
- `m_SupportsLightCookies 0`, `m_SupportsLightLayers 0`, `m_SupportDataDrivenLensFlare 0`, `m_SupportsTerrainHoles 0`
- `m_EnableLODCrossFade 0`, `m_ReflectionProbeBlending 0`
- `m_AdditionalLightsPerObjectLimit 2`
- keep SRP Batcher on, depth and opaque textures off, MSAA 4
- render scale 1.0 with foveation and dynamic resolution on Quest 3; 0.85 via `XRSettings.eyeTextureResolutionScale` on Quest 2
- try `m_StoreActionsOptimization` = Store

Remove GLES3 from Android once Vulkan is proven on device; that halves the shader variants.

### P5-02 Hands: merge meshes (52 → ≤ 4 draws)
In `ArtPrefabBuilder`:
- `Mesh.CombineMeshes` all rigid parts of each hand into one mesh, with one SamuraiToon material plus one outline material.
- Make the builder **idempotent**, so it preserves custom sword materials.

### P5-03 VFX upgrade
1. Extend `VfxPrefabBuilder.Spec` with `texture`, `renderMode` (Billboard/Stretched), `lengthScale`, `sizeCurve` and `colorCurve`.
2. Generate `Art/Textures/Vfx/{SoftDot,SparkStreak,Ring,Glyph}.png` (64–128 px) **procedurally in editor code** (radial gradients; no AI needed). Assign them to `VfxNeon_Additive.mat` and `PlasmaTrail_Additive.mat`.
3. Effects. All are pooled through `VfxPool`, additive, `ZWrite Off`, with no soft particles, lights, collision or sub-emitters.

| Effect | Trigger | Budget | Look |
|---|---|---|---|
| Blade trail | existing `TrailRenderer` | ≤ 60 verts | gradient texture; `minVertexDistance` 0.03; emit only above 2 m/s |
| Hit sparks × `MaterialClass` | `SwordImpact` | ≤ 16 | Organic: red + amber; Mech: amber streaks + white flash; Spectral: cyan/violet upward wisps; Armored: white-gold, short |
| Weakness exploited | `WeaknessExploited` | ≤ 20 | gold burst + `_FlashAmount` 1 |
| Hit resisted | `HitResisted` | ≤ 8 | blue-grey dull puff |
| Parry flash | `SwordDeflected` | ≤ 28 + ring | 0.12 s expanding ring quad ≤ 0.5 m; **no screen flash** |
| Posture break | `PostureBroken` | ≤ 24 | white shatter shards + blue rim |
| Death dissolve | `EntityDied` | shader + ≤ 30 embers | swap to `EnemyPBR_Dissolve.mat` (alpha clip + noise + emissive edge); `_Dissolve` 0 → 1 over 0.6 s via MPB, then pool. Only dying enemies pay the clip cost. |
| Spawn portal | `EnemySpawning` (P2-06) | ring + ≤ 20 | floor disc + beam; reverse dissolve |
| Boon pickup | `BoonChosen` | ≤ 30 | rarity-coloured burst; Epic is magenta |
| Overdrive | active | aura + trail swap | trail turns magenta; PC adds +0.2 bloom; **no full-screen tint on Quest** |
| Phase Step | start and end | ≤ 20 + afterimage | frozen hands-and-sword ghost from a saved `.mat`, fading over 0.3 s |
| Weakpoint Sight | active | MPB rim only | gold `_RimColor` pulse; reticle billboard on precision zones |
| Unbroken | proc | 1 shell | fresnel open-front hemisphere, r 1.2 m, 0.4 s; never covers the eyes |
| Mirror | summon | ghost body | replace runtime `MakeGhostMaterial()` (`Shader.Find`; the transparent variant can be stripped) with a saved `MirrorGhost.mat` |
| Skills S1–S8 | per skill | ≤ 20 each | Riposte: red edge glint; Iaido: white flash line; Charged Slash: travelling crescent mesh; Kiai: ground ring; Chain: `LineRenderer`; Imbue: element emissive |
| Impact decals | `SwordImpact` on world | ≤ 16 live | pooled quads (`ProjectilePool` pattern), **not** the URP Decal feature |

4. **Tests:** extend `CombatVfxTests`: every prefab has `maxParticles ≤ 30`; emit counts scale with `ParticleScale`.

### P5-04 Hero blade and shader fixes (BUG-28)
- Re-apply `CyberSword` to `Sword_Katana` from the builder source, so a rebuild keeps it.
- Add `#pragma multi_compile _ _CLUSTER_LIGHT_LOOP` to `GrittyCyber`, `CyberSword` and `EnemyPBR` (PC Forward+).
- Add `multi_compile_fog` to `SamuraiToon`.
- Loadout meshes for Nodachi, Tanto and Wakizashi come from `ArtPrefabBuilder` variants.

### P5-05 Biomes as baked room-shell scenes
- **Code (small):**
  - Add `string[] roomScenes; Material skybox;` to `ArenaRoomLibrary.Biome`.
  - `RunArenaController.Start` picks a scene with `RunRng` and loads it additively under the black fade, then calls `LightProbes.TetrahedralizeAsync()` and sets `RenderSettings.skybox = biome.skybox`.
  - If `roomScenes` is empty, it falls back to `ArenaGeometryBuilder` (the greybox stays as the fallback and the existing tests stay valid).
  - Room roots sit at world identity (A5.3).
  - Room footprints match `ArenaHalfExtent` (P2-05). Author the 8 m and 11 m variants.
- **Test:** `Biome_EmptyRoomScenes_UsesGreybox`; `AllRoomScenes_InBuildSettings` (otherwise lightmap stripping renders them unlit).

**Kit per biome:** one 1024² trim sheet, one tiling material, `CyberNeon` emissive, plus alpha-clip foliage for the Garden only. Target ≤ 4 materials per room.

| Piece | Rust: Ash-World foundry | Program: Dominion data-vault | Garden: Silent Garden bio-dome |
|---|---|---|---|
| Floor 2×2 m, 3 variants | grated steel, oil stains (200 tris) | black hex panels, cyan seams (150) | moss-cracked stone, roots (300) |
| Wall 4×4.5 m (straight, corner, door) | riveted bulkheads, pipes (≤ 1.5k) | server racks, emissive strips (1k) | overgrown lattice, vine cards (1.2k) |
| Pillars | I-beams, chains (600) | monolith data pillars, glyphs (400) | trellis arches, bonsai trunk (1.5k) |
| Roof (open to the sky) | gantry crane + skylight | holo-grid ring | glass dome panes |
| Hero prop (1 per room) | broken mech / forge crucible (3k) | floating AI eye core (2k) | bioluminescent tree (4k) |
| Fixtures (emissive mesh, baked light) | amber sodium cages | cyan light bars | green glow pods |
| Decals | scorch, rust drips, hazard stripes | glyph markings, scan lines | petals, puddles, lichen |
| Animated (gated by `LightBudget.ShouldAnimate`) | rotating vent fans | slow holo glyphs | vertex-sway vines (vertex colour mask) |
| Hazard (P2, depth ≥ 5) | `HeatVent` | `ShockMine` | `PollenHazeController` (verify no story coupling first) |

**"Details everywhere": the five layers in every room:**
1. Baked kit.
2. 6–10 seeded props from `propPrefabs`, with BoxColliders only.
3. 8–12 static decals from one atlas per biome, 1 cm floor offset.
4. 2–4 animated pieces.
5. Sky vista.

**Lighting recipe, per room scene:**
- **Lightmaps:**
  - Lighting Settings asset: GPU progressive, 12–16 texels/m, max 1024, **Non-Directional**, compressed, ≤ 2 lightmaps.
  - Mixed mode **Baked Indirect** (not Shadowmask).
  - 1 baked directional + 6–12 baked point/area lights at the fixtures. Emissive GI = Baked.
- **Light probes:** 2 m grid at 0.3 / 1.5 / 3.0 m (about 150).
- **Reflection probe:** 1 baked box probe (128 Quest / 256 PC).
- **Realtime:**
  - Remove the 2 runtime accent points from `ArenaGeometryBuilder` when a shell is used.
  - Keep **one** realtime point light for gameplay signals (Overdrive, boss telegraph), gated by `LightBudget.ShouldAnimate(tier, isGameplaySignal: true)`.
- **Shadows:**
  - Quest: realtime off. Enemies get a GPU-instanced blob-shadow quad (1 draw each).
  - PC: mixed directional, dynamic casters, 20 m.

**Order:** build **Program** end-to-end first (the cleanest emissive look), measure, then Rust, then Garden. Aim for 3–4 shells per biome.

### P5-06 Sky and vista
- Use `Skybox/Cubemap` per sector.
- **Asset pipeline:**
  - Unity AI GenerateImage, 4096×2048 equirectangular: "seamless 360 space panorama, <palette> nebula, distant ringed gas giant, stars, no horizon objects".
  - Import as Cube, Lat-Long, PC 2048 / Android 1024 **ASTC 8×8**, mipmaps off.
- **Vista:** 2–3 unlit far objects (gas giant on `LowPoly_PlanetSphere`, fleet silhouette, orbital ring), ≤ 2k tris, no lights or shadows.
- Camera far clip 6000 → **300 m**.
- Fix the boot menu's `SpaceNeonNebulaSkybox.mat` the same way.

### P5-07 Diegetic UI
- Move every roguelike panel (`BoonOfferPanelFactory`, `RunSummaryPanelFactory`, `RunHudPanel`, the shrine, pause, events, gates) from legacy `Text` to **TextMeshProUGUI**.
  - Font: one OFL display font (Rajdhani or Orbitron), SDF 1024, padding 9, with LiberationSans as fallback.
  - Sizes at 0.001 scale: titles ≥ 48 px, body ≥ 28 px; targets ≥ 280 × 120.
- **Frame:** 9-slice dark glass (0.85 alpha) plus a thin `CyberNeon` edge mesh in the rarity colour. Boon cards curve at ±12° yaw.
- **Icons:**
  - `BoonDefinition.icon` for all 45 boons: 256², neon line-art on transparent, made with Unity AI GenerateImage.
  - One SpriteAtlas, ASTC 4×4.
  - Assigned by `BoonCatalogBuilder`.
- Test: `BoonCatalog_EveryBoonHasIcon`.

### P5-08 Boot menu dressing
- Replace the 28 primitive renderers with Program-biome kit pieces and a baked lightmap.
- Move the 9 embedded scene materials to assets.
- Add a holo "map table" that shows the last run's path, using `runlog.jsonl` data.
- Show the loadout rack (P4-08).

### P5 exit
- [~] Export Gate. **G6 is the critical one:** measure every biome on Quest 2 and Quest 3. *(Part A, 2026-10-24: G1 EditMode 1860/0/0, G2 PlayMode 16/16, in-editor G6 proxy (node 1 + worst case, Mobile + PC) and the Mobile whole-arena render check done; G3/G4 builds + device install done in part B (0 errors, v0.6.0 / 6 installed); G5/G6 device numbers/G8 on device still owed. Every biome was probed at its own P5-05 step; this exit re-probe is Rust.)*
- [ ] Use a Memory Profiler snapshot for texture memory, and RenderDoc Meta for overdraw (≤ 2 full-screen layers). *(device, owed)*
- [~] Tag `roguelike-phase5`, version `0.6.0`. *(Version done: `bundleVersion` 0.6.0, `AndroidBundleVersionCode` 6. Not tagged yet: tag after part B + device sign-off.)*

**Phase 5 progress** (design decisions: Amendment 13 in `Roguelike-Design.md`)
- [x] P5-00 perf-budget probe + baseline (`847c9c1`)
- [x] P5-01 Mobile_RPAsset trims: cookies, light layers, lens flare, terrain holes, LOD cross-fade and probe blending off; 2 lights per object; render scale 0.8 → 1.0; Quest 2 eye scale 0.85 (`QualityBootstrap.EyeResolutionScaleFor`). BUG-06/07 were already fixed in P0-06/P0-07. Not changed: `m_StoreActionsOptimization` stays Auto, and GLES3 stays until Vulkan is proven on device (both need device GPU numbers). Probe: node 1 88 draws / 32 SetPass (unchanged; these trims cut variants and GPU cost, not draws).
- [x] P5-02 Hands merged: `ArtPrefabBuilder.BuildHandPrefab` bakes all rigid parts into one mesh per hand (`Art/Meshes/Hand_{L,R}_Combined.asset`, colours in vertex colours, white `SamuraiToon_Hand` variant + outline), idempotent (mesh overwritten in place, sword untouched), `HandMergeTests` added. Nothing animates the parts. Probe node 1: Mobile 88 -> 40 draws, PC 94 -> 46 draws; SetPass unchanged (32 / 38, same shader); luma 0.084, magenta 0. (`cc71666`)
- [x] P5-03 VFX upgrade (`23ee3cd`, `e607046`, `70e9979`, `4212722`): Spec gained texture/stretched/lengthScale/sizeCurve/colorCurve; procedural SoftDot/SparkStreak/Ring/Glyph PNGs; hit sparks per MaterialClass, parry ring (no screen flash), posture shards + blue ring, spawn embers, Phase Step glyph puff, Overdrive and Kiai rings, death dissolve (`EnemyDissolve` shader, saved `EnemyPBR_Dissolve.mat`, MPB `_Dissolve`, dying enemies only), saved `MirrorGhost.mat`. Part 2 (`4212722`): blade trail (`BladeTrailDriver`: emit only above 2 m/s, minVertexDistance 0.03, <= 60 verts, Overdrive magenta gradient swap, +0.2 bloom on PC via `GraphicsDirector`), Unbroken fresnel hemisphere shell (open toward the view, r 1.2 m, 0.4 s, `Ronin7/VfxFresnelShell`, active only while playing), Phase Step start puff + frozen hands/sword afterimage (`MirrorGhost.mat`, 0.3 s), boon burst tinted by catalog rarity (Epic magenta), spawn beam + reverse dissolve on enemy activation (the floor disc is the existing P2-06 telegraph), Riposte red glint, Iaido white line, Charged Slash travelling crescent, 16-quad pooled impact decals from the blade sweep's own hits (new `SwordWorldHit` event, no new queries). Already existed, no change: Weakpoint Sight gold rim (`MeleeAttacker.SightRim` via MPB on GrittyCyber `_RimColor`), Imbue element rim emissive, Chain `LineRenderer`, Kiai ring. Skipped: Weakpoint Sight reticle billboard, Overdrive aura (ring + magenta trail only). Probe with every new effect live on node 1: Mobile 56 draws / 47 SetPass / 34 particles. G6 regression fixed in `4359cd6`: the reverse dissolve threw on untextured enemies (`MaterialPropertyBlock.SetTexture(null)`), escaping `EventBus.Publish` and aborting `RunArenaController.Activate`, and left its MPB on every spawned enemy (now dropped when the renderer had none); simultaneous spawn beams were one pooled particle system per enemy (+1 SetPass each), now one shared live instance (`VfxPool.Play(shared)`); the offhand `SwordLeft` gained `BladeTrailDriver` (builder `EnsureSwordTrailDrivers` + additive RunArena patch). A/B on the same procedure (Mobile / PC SetPass): G6 49 / 55 -> **44 / 50** (56 / 62 draws), steady state after the spawn fade 49 -> 46 Mobile, 52 PC; node 1 34 / 40 -> 32 / 38 (40 / 46 draws). Luma 0.097 Mobile, magenta 0. EditMode 1806/0/0. Probe (Mobile / PC): node 1 40 draws / 33 SetPass / 0 particles / 34.5k tris, 46 / 39; G6 worst case 59 / 45 / 16 particles, 65 / 51 (Mobile inside Quest 3: draws <= 175, SetPass <= 50). Luma 0.084 / 0.199 Mobile, magenta 0. EditMode 1798/0/0.
- [x] P5-04 Hero blade + shader fixes, BUG-28 (`8d1354b`): `ArtPrefabBuilder.BuildSwordPrefab` now assigns the authored `CyberSword_Blade.mat` (`Ronin7/CyberSword`, new `EnsureCyberSwordMaterial`) after `ApplyPlasmaBlade`, so Build All Art Prefabs keeps it; trail, `BladeTrailDriver` and light stay. RunArena `Sword` and `SwordLeft` blades patched additively (Phase6_Boot has no sword). `_CLUSTER_LIGHT_LOOP` multi_compile added to `CyberSword` (`GrittyCyber` already had it; both light through `UniversalFragmentPBR`, which runs URP's cluster loop; PC_Renderer is Forward+, Mobile_Renderer is Forward, so Mobile just compiles the unused variant). No `EnemyPBR` shader exists and `EnemyDissolve` is main-light-only, so left alone. `multi_compile_fog` + `MixFog` added to `SamuraiToon`. All three shaders: 0 compile messages (editor target; Android target not built, no switch). Test `CyberSwordTests`. Loadout meshes (`156d394`, A13.5): `Sword_Nodachi` / `Sword_Tanto` / `Sword_Wakizashi` prefab variants (`ArtPrefabBuilder.BuildSwordVariants`, 1.14 / 0.34 / 0.54 m blade (scaled to the 0.84 m in-game Katana), own hilt + guard, same CyberSword + trail); `WeaponDefinition.bladeLength` (appended; Katana 0.837 so applying it resets the length, 0 = leave as built) is applied by `RunDirector.EquipBlade` via `BladeDamager.SetBladeLength`, which rescales the Blade transform (visual, trigger and swept samples share it, base fixed), Twin on both hands; damage and speed stats untouched. Tests in `LoadoutTests`; EditMode 1812/0/0; node 1 Nodachi run Mobile 49 draws / 37 SetPass, PC 55 / 43 (PASS); posed Mobile renders show the three lengths. The Katana stays as built (0.84 m in game); the others are scaled by 0.837/0.70. EditMode 1807/0/0. Probe (Mobile / PC): node 1 38 draws / 31 SetPass, 44 / 37; G6 56 / 45, 62 / 51 (Mobile inside Quest 3). Luma 0.086 / 0.196, magenta 0; posed-sword render at both tiers shows the cyan neon blade.
- [~] P5-05 loader (`4eeda47`): `Biome.roomScenes/skybox`, `ArenaRoomLibrary.PickRoomScene` (footprint = scene name ends `_<halfExtent>m`, e.g. `Room_Program_01_8m`; no match = greybox), `RunArenaController.LoadShell` (additive, under the fade, probes + skybox), `ArenaGeometryBuilder.BuildShellSupport` (props + one gated signal light); shell contract documented on `LoadShell`; no room scenes yet; EditMode 1817/0/0, node 1 greybox unchanged (38 / 31 Mobile)
- [~] P5-05 Program kit + shells (`af7fb82`, `bb79d64`) and step b2: the AI eye core replaces the hero placeholder (`BiomeKitBuilder` reads `Raw/Program_Hero_EyeCore_AI_Assets/selected.glb` by path on every build, so the pending retopo is picked up by re-running Build Biome Kit + Build Room Shells; 11,833 tris, 1.42 x 1.5 x 1.31 m, pivot bottom-centre, glTF maps extracted to `Textures/Program_Hero_EyeCore_*.png` + URP/Lit `Program_Hero_EyeCore.mat`, the one allowed exception to the 4-material cap; BoxCollider, BatchingStatic only, probe-lit (no ContributeGI), so swaps need no rebake; shells keep its old centre height, 6-6.5 m). Shells rebaked (1/2 lightmaps per 8/11 m, unchanged). Quest blob shadows: `World/Roguelike/BlobShadow` attached in `RunArenaController.Activate`, one shared instanced `Resources/Vfx/BlobShadow.mat` (URP Particles/Unlit, alpha, ZWrite off, SoftDot), flat quad at floor +2 cm following the enemy's XZ, diameter = 1.3 x collider footprint (0.4-4 m), shown only on `GraphicsQuality.Low` (Mobile_RPAsset already has shadow distance 0; PC shadows untouched). Tests: BiomeKitTests hero exception, `BlobShadowTests` (3). EditMode 1825/0/0. Probe in a Program shell (sector 0 temporarily borrowed the Program list in memory; Standalone play mode only has the PC quality level, so Mobile_RPAsset was forced via `QualitySettings.renderPipeline` for the Quest numbers): node 1 (03_8m, 3 enemies) Mobile 69 draws / 27 SetPass / 22.6k tris / 0 particles, High knobs 75 / 33; G6 worst case (boss in 01_11m) Mobile 102 / 37 / 25.9k / 22 particles, High knobs 106 / 41; all inside Quest 3 (175 / 50 / 800k). Shells are static-batched on additive load (185 / 186 renderers). On PC_RPAsset (realtime shadows on): node 1 102 / 42, G6 154 / 55 (PCVR budget 600 / 150). Luma 0.30 / 0.40, magenta 0. Blobs are subtle on the dark emissive floor; tune alpha on device. Still to do: animate HoloGlyphs, P5-06 skybox, Rust + Garden.
- [~] P5-05 Rust kit + shells: `BiomeKitBuilder.Rust` (menu Build Biome Kit/Rust) skins editor-built pieces with the AI `Rust_GrateFloor` (not emissive) and `Rust_BulkheadTrim` (emission = derived mask of its amber lamp slits, `Textures/Rust_TrimEmissionMask.png`), `Mat_CyberNeon_Amber` (CyberNeon copy) and a procedural `Rust_Decals` atlas (scorch / rust drips / hazard stripes, not emissive); 15 pieces: floors 12-60 tris, bulkhead walls 140-280 (ribs + 2 octagonal pipe runs), I-beam pillar with chains 336, skylight-frame roof 72, `Gantry_Beam` 132 + `CraneHoist` 84, `SodiumCage` 124 (LightMount), `VentFan` 172 (mesh only; rotor needs its own transform before it can spin), hero `Hero_BrokenMech` = 180-tri kneeling placeholder until `Raw/Rust_Hero_BrokenMech_AI_Assets/selected.glb` exists (then re-run the kit menu: scaled to 2.5 m max dimension, own material, same prefab path, probe-lit). 6 baked shells `Scenes/Rooms/Rust/Room_Rust_0{1,2,3}_{8,11}m` (menu Build Room Shells/Rust; 01 foundry hall with an I-beam colonnade, 02 crane bay with the gantry + mech in the SW corner, 03 door-recess corridor sides), amber sodium point lights + dim orange sun, `Rust_Lighting` (fixed-size atlases), wired to the **rust** biome (sector 0, so node 1 and the first boss now use them) + Build Settings. Lightmaps: 01/02 at 8 m bake to 3 x 512 (packer quirk, open), the rest 1-2. EditMode 1830/0/0 (BiomeKitTests + shell-name test now cover both biomes). Probe with the fixed Mobile tier (true Mobile_RPAsset): node 1 (Rust 03_8m, 3 enemies) Mobile 47 draws / 28 SetPass / 22.0k tris, PC 72 / 38 / 24.7k; G6 worst case (boss in Rust 01_11m) Mobile 79 / 37 / 25.0k / 22 particles, PC 120 / 55 / 36.1k; all inside Quest 3 (175 / 50 / 800k). Luma 0.17 / 0.32, magenta 0.
- [x] P5-05 biomes as baked room shells (`af7fb82`, `bb79d64`, `e4b09a6`, `1ec680a` + the Garden commit): Program, Rust and Garden kits (A13.6 hybrid source: editor-built pieces skinned with Unity AI materials) with 6 baked shells each (`Room_<Biome>_0{1,2,3}_{8,11}m`), wired to program / rust / garden + Build Settings. Garden (`BiomeKitBuilder.Garden`, menu Build Biome Kit/Garden): MossStone (lichen-dot emission mask) + LatticeTrim (pod emission mask), `Mat_CyberNeon_Green` pods, alpha-clip `Garden_Foliage` (AI vine card + procedural petal / puddle / lichen decals in one atlas, so 4 materials), vine vertex colour R = sway weight, trellis arches, dome ribs, `Hero_BioTree` placeholder (3.5 m). Pod emission lowered (neon 1.6 g, trim/floor tint x0.8) so pods read as green glows, not a white bloom; Garden shells rebaked. Also: Quest blob shadows, probe Mobile-tier fix (true Mobile_RPAsset), hero-in-alcove spawn fix (Rust / Garden heroes sit in a 4 m alcove outside the combat footprint; `BiomeShells_HeroCollidersOutsideSpawnArea`), lightmap repack off (`m_XAtlasRepackUnderutilizedLightmaps = false`; 8 m shells = 1 map, 11 m = 2). EditMode 1838/0/0. Probe (Quest 3 budget 175 draws / 50 SetPass / 800k tris, Mobile_RPAsset): Program node 1 69 / 27, G6 102 / 37; Rust node 1 47 / 28, G6 79 / 37; Garden node 1 (Garden 03_8m, 3 enemies) 76 / 27 / 22.5k tris, G6 worst case (boss in Garden 01_11m) 113 / 37 / 26.1k / 22 particles (PC 127 / 37 and 194 / 56); all PASS, magenta 0, foliage alpha-clips. AI hero meshes for mech + tree **done** (P5-05 hero swap: `Rust_Hero_BrokenMech` 10,497 tris / 2.5 x 2.36 x 2.04 m, `Garden_Hero_BioTree` 7,948 tris / 2.92 x 3.5 x 3.2 m, glTF maps extracted + own URP/Lit material, probe-lit, MaxTris 11.6k / 8.8k, inside their alcoves; shells rebaked, lightmap counts unchanged; EditMode 1860/0/0). Pending: eye-core retopo (Unity AI RetopologyMesh glTFast bug), HoloGlyph / fan / vine animation.
- [x] P5-06 sky and vista (`a3b1639`): AI equirect skies per biome + boot (`Sky_{Rust,Program,Garden,BootNebula}.png`) imported by `SkyBuilder` (menu Tools/Space Samurai/Art/Build Skies, idempotent) as Cube / Lat-Long, no mips, PC 2048 / Android 1024 ASTC 8x8, `Skybox/Cubemap` materials `Art/Sky/Sky_<Name>.mat` (exposure 0.55-0.8) assigned to each biome's `skybox`; Phase6_Boot uses `Sky_BootNebula.mat` (`SpaceNeonNebulaSkybox.mat` untouched for the story scenes). Vista: `Vista_Far` is one mesh / one draw, 472 tris (ringed gas giant at 200 m, az -35, plus a 6-sliver fleet at 190 m, az +40) on the new `VistaUnlit` shader (vertex colour, no fog, so RunArena's exp fog doesn't erase it), spawned by `ArenaGeometryBuilder.BuildShellSupport` and tinted per biome via `RendererTint` (`Biome.vista`). Far clip 6000 -> 300 m on the Phase6_Boot + RunArena cameras and their builders (story chapters keep 6000: their sun sits at 4000 m). Tests `SkyVistaTests` (8); EditMode 1846/0/0. Probe (Mobile / PC, Rust): node 1 52 / 29 SetPass / 22.5k tris, PC 74 / 39; G6 worst case (boss in Rust 01_11m) 86 / 39 / 25.5k / 22 particles, PC 131 / 56; all PASS, luma 0.151 / 0.212, magenta 0. Tex MB in the report rose to ~1.1 GB, but the four sky cubemaps are only 6 MB each (DXT1 1024 in-editor); the rest is editor RTs (GUI views, game view MSAA). Renders: sky shows above the walls, the vista planet and fleet are visible, boot nebula renders at both tiers, no pink. Note: the sky source PNGs are only 1536x768 (cube faces upscale to 1024), so they may look soft in the headset; regenerate larger if so.
- [x] P5-07 diegetic UI (`07235d7` fonts + 45 boon icons/atlas, `1e83964` panels): Rajdhani SDF (SemiBold body, Bold via the SemiBold weight-700 slot) is the TMP default font, so the runtime factories need no font loading; `UiFontBuilder` now keeps existing assets (stable GUIDs). Boon offer / choice (path, shop, event, forge, treasure, checkpoint) / summary / pause / meta shop / title card moved from legacy `Text` to `TextMeshProUGUI` via `UiKit` (titles >= 48 px, body >= 28 px), procedural 9-slice dark glass (0.85 alpha) + thin neon edge (rarity colour on boon cards, cyan elsewhere); boon cards show the rarity-tinted icon above the title and sit on a curved row (±12° yaw on the arc). RunArena wrist HUD migrated additively TextMesh -> TextMeshPro; Shard glyph ◈ -> ♦ (◈ is in neither Rajdhani nor LiberationSans). Tests: `DiegeticUiTests` (6); EditMode 1853/0/0, PlayMode 16/16. Look (Mobile + PC): luma 0.14-0.19, readable, icons tinted. Probe Rust node 1 Mobile: 54 draws / 31 SetPass without a panel, 76 / 50 with the boon offer up -> ~~the offer costs ~22 draws~~ -> **P5-07d (A13.7): offer slimmed to +9 draws / +9 SetPass on Mobile with the ±12° curve kept** (nested Canvas per card, one baked glass+edge frame sprite packed into the BoonIcons atlas with the icons, no Bold on cards, card canvases last in sibling order). Probe Rust node 1 Mobile 49 / 28 without a panel, 58 / 37 with the offer (PC 72 / 38 -> 83 / 49), magenta 0.0000. Ganger waist ring removed (A13.8). MetaShop tabs widened to 242 px (no 28 px label wrap).
- [x] P5-08 boot menu dressing: `BootDressingBuilder` (menu `Tools/Space Samurai/Art/Dress And Bake Boot Menu`, also called by `XRRigBuilder.BuildBootDressing`) patches Phase6_Boot additively: the 22 primitive dressing renderers (planet, deck, rim, 4 pillars + strips, 12-mote holo ring) are disabled, not deleted; Program kit under `Boot Zone Dressing/Program Kit` (16 hex floor tiles, 4 monolith pillars, 6 floor-edge light bars, 2 holo glyphs, eye core above the title; north stays open to Sky_BootNebula). Baked: `Boot_Lighting.lighting` (non-directional, Baked Indirect, 14 texel/m, kit lightmap scale 0.4), sun + 8 baked points, 75 probes, 1 baked box reflection probe 128, **1 lightmap**; no realtime light (none was a gameplay signal). 9 scene-embedded materials moved to `Art/Materials/Boot/` (same objects, no visual change). Holo map table (`HoloMapTable`, Flow): map regenerated from the last run's seed, 1-draw marker mesh, TMP Rajdhani caption (seed / depth / outcome), "NO RUNS YET" when empty; pure parsing in `LastRunReader` (Core), read-only. `RunLogEntry.path` added (append-only) so new end lines carry the walked path; older lines light the rows reached. Loadout rack (`LoadoutRackDisplay`): the 4 P4-08 blades (stripped to visuals) on light-bar shelves on a west rack wall, locked ones dimmed via `RendererTint` from `MetaProgression.IsWeaponUnlocked`. Starfield 800 -> 200 particles (was a Quest 3 particle FAIL). Probe at boot (Mobile / PC): before 30 / 19 and 54 / 33 draws / SetPass (800 particles, FAIL); after **38 / 23** and 65 / 39, 200 particles, PASS; luma 0.219 / 0.228, magenta 0. Renders luma 0.23-0.30, magenta 0. MetaShop re-render: "PACKS & KEEPSAKES" on one line, no TMP wrap/overflow. EditMode **1860/0/0** (+7 `LastRunReaderTests`), PlayMode 16/16.
- [~] **P5 exit, part A** (2026-10-24): v0.6.0 / bundle 6; the 2 XR preloaded assets (`OpenXR Package Settings`, `XRGeneralSettingsPerBuildTarget`) restored in `ProjectSettings.asset` (an unrelated local settings change had dropped them; they are what starts OpenXR in a player build). G1 EditMode **1860/0/0**, G2 PlayMode **16/16**. Final probes (true Mobile_RPAsset; Quest 3 budget 175 draws / 50 SetPass / 800k tris / 200 particles):

  | Run | Tier | Draws | SetPass | Tris | Particles | Luma | Magenta | Verdict |
  |---|---|---|---|---|---|---|---|---|
  | Node 1, Rust 01_8m, 2 enemies (seed 12345) | Mobile | 46 | 27 | 17.3k | 0 | 0.173 | 0 | PASS |
  | Node 1 | PC | 75 | 42 | 29.9k | 0 | 0.171 | 0 | PASS |
  | G6 worst case, boss in Rust 02_11m | Mobile | 85 | 40 | 25.2k | 22 | 0.180 | 0 | PASS |
  | G6 worst case | PC | 139 | 60 | 36.1k | 22 | 0.187 | 0 | PASS (PCVR) |

  Mobile whole-arena render check (Phase6_Boot -> StartRun -> RunArena, time frozen on the spawn tick, Camera.main at 1.6 m in the SW corner looking across the arena, FOV 90, XR-rig renderers hidden, full URP post): node 1 Rust 01_8m with 2 enemies, Mobile luma **0.143** / PC 0.135, magenta 0; G6 boss room Rust 02_11m with boss + adds + Volatile ring, Mobile **0.158** / PC 0.150, magenta 0. Both read correctly: walls, amber lamp strips, grate floor, sky above the walls, enemies lit, no pink or black. Device-only risks this cannot show: Vulkan vs GLES3, multiview / single-pass instancing, HDR / tonemapping on the Quest compositor. GC ~10 KB/frame in both probes. **Builds + device install: part B.** AI hero meshes for mech + tree **done** (P5-05 hero swap: `Rust_Hero_BrokenMech` 10,497 tris / 2.5 x 2.36 x 2.04 m, `Garden_Hero_BioTree` 7,948 tris / 2.92 x 3.5 x 3.2 m, glTF maps extracted + own URP/Lit material, probe-lit, MaxTris 11.6k / 8.8k, inside their alcoves; shells rebaked, lightmap counts unchanged; EditMode 1860/0/0). Pending: eye-core retopo (blocked by the Unity AI RetopologyMesh glTFast bug); HoloGlyph / fan / vine animation not done; skies are 1536x768 sources and may look soft in the headset; device frame time (OVR Metrics), Memory Profiler snapshot and RenderDoc overdraw still owed on device. Not tagged `roguelike-phase5`.
- [~] **P5 exit, part B** (2026-10-24): G3 PCVR build (StandaloneWindows64, `BuildMenu.Build`, 20 scenes) **Succeeded, 0 errors**, 272 MB (285,210,735 B report size), 9 min 54 s -> `Builds/Windows/Ronin7_0.6.0.exe`. G4 Quest build (Android IL2CPP ARM64) **Succeeded, 0 errors**, APK 145 MB (151,988,908 B on disk), 9 min 03 s -> `Builds/Quest/Ronin7_0.6.0.apk`; aapt: `com.cookingwithbobistudios.ronin7` versionName **0.6.0** / versionCode **6**; apksigner: release keystore (DN O=CookingWithBobi Studios), `androidUseCustomKeystore` still 1. Installed on device: **yes** (Quest 3S, `adb install -r` Success, dumpsys versionName 0.6.0 / versionCode 6); headset was asleep, so no launch / logcat smoke test. **STOP for user playtest; tag `roguelike-phase5` NOT applied.**
- [x] **P5-09 playtest fixes** (v0.6.0 playtest 2026-10-24, notes `Docs/Playtest-v0.6.0.md`): BUG-42 non-Combat/Boss rooms show the greybox (Elite + 5 m kinds -> 8 m so every room gets a shell); BUG-43 TEMPER max HP only lands on the next load and the HUD flashes base 100 (apply live + `Health.Changed`); BUG-44 enemies T-posed with a twisting arm swing (arms-down idle, rest-relative eased pose, left arm swing); BUG-45 UI ray shown while the sword is held; BUG-46 elite blown out to white (rim clamp); A13.9 remove all archetype marks; Ganger opening dash 2 s after spawn (full distance). Then re-render at both tiers, rebuild and re-playtest before sign-off. **Done**: EditMode 1867/0/0, PlayMode 16/16; renders Forge (Rust 02_8m) Mobile 46 / 29, Elite (Program 03_8m) Mobile 72 / 31, magenta 0; Quest build v0.6.1 / code 7 (0 errors) installed; retest 2026-10-24 (`playtests/20261024-170551`, win at depth 14) successful except BUG-47. **Phase 5 signed off by the user 2026-10-24.**

---

## PHASE 6 — Audio, accessibility, narrative, store submission

**Goal:** release candidate.

**Phase 6 progress**
- [x] **P6-00 BUG-47 boss arms** (2026-10-24): measured every baked enemy rig's arm (centroid of the Rig_ArmL/R-weighted vertices in bone space). Bone axes are identical on all 14 rigs (unrotated, +X out, +Z forward), and so are the pose eulers and `poseArmScale`. The difference is the mesh: the 3 boss meshes have their arms already hanging (mean elevation The-Warden -61, Vane_Wraith-6 -67, Maelgorn -73 deg); every trash mesh is T/A-posed (-44..+18). The fixed 75 deg arms-down roll therefore pushed boss arms across the body, so the windup lifted the wrong arm across and behind. Fix: `NpcWalkAnimator.ArmElevation`/`ArmsDownFor` (pure; hanging below -52 deg -> no roll) and `EnemyPrefabBaker.FitArmRest` (called by the bake, plus menu *Fit Enemy Arm Rest (additive)*) bake `armsDownDegrees` per prefab: bosses 0, all 11 trash 75 (unchanged). EditMode 1875/0/0 (baseline 1867 + 8 new `NpcWalkAnimatorAttackArmTests` cases). Mobile-tier renders (RunArena via Phase6_Boot, Main Camera through URP post) in the session scratchpad `p6-00/`: each boss idle / mid-windup front + side / full windup, plus `The-Warden_OLD75_*` (the old roll, arm crosses the body) and `Dominion_Trooper_*` (trash regression). Pending: device retest.
- [x] **P6-00 Shield Trooper slab** (2026-10-24, user decision: re-seat on the left forearm): `EnemyPrefabBaker.SeatOnForearm` places the slab (now 0.32 x 0.45 x 0.03 m) under Rig_ArmL, upright and facing out-and-forward on the outside of the forearm in the lowered rest, so it follows the idle and the swing. Rendered in `p6-00/Dominion_Trooper_idle_front.png` and `_midwindup_front/_side.png`. Pending: device retest.
- [x] **P6-02 Haptics and comfort options** (2026-10-24): `SettingsPanel` rows Haptics %, Reduce Flashes, Slow-mo Speed (floor 25-50%), Vignette %, persisted through `SettingsService`/`GameSettings` (defaults reproduce old behaviour; loads clamp). Reduce Flashes covers vignette hit flash, enemy hit/weakness flash, hitFlash particles, Overdrive bloom boost and caps enemy rims at the steady 1.2 elite level (design A14.1-A14.4). EditMode 1896/0/0 (baseline 1875 + 21 `ComfortOptionsTests`). Renders in scratchpad `p6-02/` (RunArena via Phase6_Boot, 1 elite Vampiric + mid hit-flash frozen, time frozen): off Mobile luma 0.188 (white-out silhouette) / on 0.153 (red steady rim), PC 0.189 / 0.145, magenta 0; 46 draws / 26 SetPass Mobile, 73 / 41 PC. Pending: device feel check of haptic levels.
- [x] **P6-03 Accessibility** (2026-10-24): windup rim pulses 2 to 6 Hz (smooth, 2 Hz shallow inside the 1.2 cap with Reduce Flashes; weak-point beat slowed to 1.5/s), blue/amber run summary headline (no red/green), UI Scale 1-1.5x (`UiScaleFollower` on every world panel), Damage Taken 50-100% (player Health only) and Enemy Cooldown x1-1.5 assists with sticky `assisted` runlog flag + ASSISTED RUN on the summary (Echoes bank normally), Subtitles toggle with head-locked `SubtitleDisplay` fed by `DialoguePlayer` (`SubtitleLine`), settings panel now two columns (1200x980 px). Design A14.5-A14.11. EditMode 1934/0/0 (baseline 1896 + 38 `AccessibilityOptionsTests`). Renders in scratchpad `p6-03/` (RunArena via Phase6_Boot, enemy frozen at 75% windup): UI 1.0 Mobile luma 0.150 / PC 0.156, UI 1.5 Mobile 0.156 / PC 0.153, Reduce Flashes Mobile 0.150 / PC 0.146, magenta 0; 50-51 draws / 29 SetPass Mobile, 74-75 / 40-42 PC (Quest budget 175/50); settings panel at 1.0x and 1.5x in `settings_ui*.png`. Pending: device feel check of pulse rates and subtitle legibility.
- [x] **P6-06 Replay tutorial (BUG-32)** (2026-10-24): `GameSettings.ReplayTutorial` + "Replay Tutorial" toggle at the bottom of settings column 2 (`SettingsPanelBuilder.AddReplayTutorialRow`, patched by *Roguelike/Patch Replay Tutorial (P6-06)* into Phase6_Boot and RunArena); `MetaProgression.ShouldShowTutorial(loaded, done, replay)` drives `RunArenaController`; `runsCompleted` untouched; one-shot (A14.12). Tests `Settings_ReplayTutorial_Roundtrip`, `ShouldShowTutorial_Decision`; panel render in scratchpad `p6-06/settings.png`. No arena visuals changed. Pending: headset check.
- [x] **P6-04 Light-touch narrative** (2026-10-24): `Flow/Roguelike/KesslerRunLines` (6 outcomes x 4 variants, boss intro + phase lines for Warden / Vane / Maelgorn), `RunVoice` plays them + publishes `SubtitleLine`; outcome keying, no-repeat rule and display renames in A14.13-A14.16. EditMode 1955/0/0 (+16). Subtitle band with Maelgorn intro rendered at Mobile tier in RunArena (scratchpad `p6-04/subtitle_boss_mobile.png`; no run spawned, so no enemies). **VO generated (31 clips, edge-tts 7.3.1)** in `Resources/RunVoice`; Resources.Load resolves them. Pending: headset check.
- [x] **P6-01 Audio** (2026-10-24): `Audio/Ronin7.mixer` (Master/Music/SFX/Ambience/UI, exposed dB params) with `SettingsService.VolumeToDb` and a -6 dB / 0.3 s music duck; `AudioDirector` gained `RunStarted`, `RoomCleared`, new `BoonOffered`, `BossPhaseChanged`, `PostureBroken` handling, a <25% HP heartbeat loop, a menu ambience bed (closes the `XRRigBuilder` TODO), per-archetype windup voices, and a two-source explore/combat/boss crossfade chosen by the pure `MusicFor(kind, sector)`. All 9 music loops (3 sectors x explore/combat/boss, 30 to 48 s) and 15 cues are synthesized by `ProceduralMusicSynth` (nothing licensed; the 9 slots to license are in A14.23), baked to `Audio/Generated/Music` and `Cues`, wired into Phase6_Boot additively and via `XRRigBuilder`. Quest import settings applied to 67 clips incl. RunVoice (A14.22). EditMode 1996/0/0 (+41). Verified in play mode: every director source routed to a group, `SetMusicVolume(0.5)` gives -6.02 dB, a boss phase duck reads -6 dB on top and recovers. Pending: headset listen and mix levels. No visuals touched, so no arena render.
- [x] **P6-05 Store and submission: PREP ONLY** (2026-10-24, no submission, nothing uploaded or created in any dashboard): `Docs/Store-Prep.md` holds the VRC pass (code evidence per item), build-config audit, privacy statement + store-form answers and the asset shot list. One GAP fixed: `GameSettings.Default.SnapTurn` was false (first launch used continuous turn, against D-10), now true + test `GameSettings_Default_IsSmoothLocomotionWithSnapTurn`; comfort rating Moderate (A14.24). Bigger GAPs listed for the exit step: Android stripping Minimal (want Low), `INTERNET` and required eye-tracking permission/feature in the v0.6.1 APK manifest, Unity-MCP/SignalR DLLs compiled into players (dormant), Index/Vive profiles not enabled for PC, PC backend Mono. 8 PC-tier 2560x1440 renders in `Docs/StoreShots/` (Rust/Program/Garden combat, 3 bosses, Rust elite, boon panel), magenta 0.0000 on all, path-choice shot rejected. EditMode 1997/0/0 (baseline 1996 + 1). Pending: device checks, art assets, trailer, IARC, upload.
- [x] **P6 exit (A), pre-build** (2026-10-24, v0.7.0 code 8; no player built, headset untouched): store-readiness settings (`fded53f`): `MetaQuestFeature Android` `forceRemoveInternetPermission: 1`; Quest Pro untargeted, because the OpenXR Foveated Rendering feature hard-codes `XR_META_foveation_eye_tracked` and `ModifyAndroidManifestMeta` then adds a *required* `oculus.software.eye_tracking` + `EYE_TRACKING` for Quest Pro targets (no setting turns either off; fixed foveation kept). The OpenXR manifest requirement read in-editor now lists supportedDevices `quest2|eureka|quest3s`, no eye-tracking entries, and removes INTERNET (aapt on the APK is part B). Valve Index + HTC Vive profiles on for Standalone. Android stripping Minimal and PC Mono2x kept as RC deviations (A14.25, A14.26). Bump (`c4d4e76`): 0.7.0 / versionCode 8; keystore path/alias not committed, `androidUseCustomKeystore: 1`. **Gates:** EditMode **1997/0/0**, PlayMode **16/16** (open editor, TestRunnerApi). **Render check** (Phase6_Boot -> StartRun(2026) -> RunArena, PerfBudgetProbe): combat node Rust_03_8m, 3 Scavengers: Mobile 54 draws / 31 SetPass, luma 0.148, magenta 0; PC 80 / 44, 0.143, 0. Boss Warden P2 + 2 Scan-Drone adds (G6 path): Mobile 83 / 39, luma 0.245, magenta 0; PC 128 / 59, 0.255, 0. Quest 3 budget (175/50) PASS. **Pink enemies explained:** the first combat capture showed pink-blotched enemies on both tiers; they are mid P5-03 spawn-in reverse dissolve (`EnemyPBR_Dissolve.mat`, `_EdgeColor` (4, 0.6, 2.2) HDR, 0.6 s on unscaled time) caught because the probe freezes ~35 fast editor frames after spawn. Same frozen frame re-rendered 1 s later is clean, base materials/MPB are correct (GrittyCyber, `_Dissolve` 0); the settled re-capture above is clean. Not a shader failure; on device the effect lasts 0.6 s. The boss is white in the boss PNG: `_FlashAmount` 1, the phase-change hit flash frozen by the probe. **Keystore readiness:** passwords present in the editor session, custom keystore on, file exists (all true). Left for part B: build both players, aapt-check the manifest (no INTERNET, no eye tracking), device smoke, SteamVR Index/Vive bindings.
- [x] **P6 exit (B), builds** (2026-10-24, v0.7.0 code 8): **Quest** `Builds/Quest/Ronin7_0.7.0.apk` (IL2CPP ARM64, `BuildMenu.Build(Android)` called directly, not via delayCall): Succeeded, 0 errors, 1022 warnings, 5 min 07 s, APK 141.1 MB (134.6 MiB). aapt: `com.cookingwithbobistudios.ronin7` 0.7.0 / versionCode 8, minSdk 32, target 36, arm64-v8a only; permissions are only `org.khronos.openxr.permission.OPENXR`, `OPENXR_SYSTEM` and the app's `DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION`: **no INTERNET, no EYE_TRACKING, no `oculus.software.eye_tracking`**; features: `android.hardware.vr.headtracking` required, touchscreen (x3) and vulkan.version not required. apksigner: release cert `O=CookingWithBobi Studios` (SHA-256 34a04be1...850c78), not debug. Installed on the Quest 3S with `adb install -r` (Success, no uninstall); `dumpsys package` reads 0.7.0 / 8, updated 23:12. Launch logcat smoke **not run**: headset asleep (`mWakefulness=Asleep`), left for the playtest. **PCVR** `Builds/Windows/Ronin7_0.7.0.exe` (Mono2x, built 22:32): Succeeded, 0 errors, 247 warnings, 13 min 23 s, 305.8 MB build size (exe + `_Data` 252.2 MB on disk); 0 compile errors in the live Editor.log build window. Editor switched back to StandaloneWindows64, `androidUseCustomKeystore: 1` kept. Playtest checklist: `Docs/Playtest-v0.7.0.md`.

### P6-00 Carry-over from Phase 5
- **BUG-47** boss arms reversed (see the bug table). Check the boss rigs' arm bone axes against `NpcWalkAnimator`'s arms-down roll and `RigArmAngle` swing sign; fix per rig (or per definition flag), render a boss mid-windup, retest on device.
- Shield Trooper slab (A13.9 exception) floats as a flat cyan plane once the arm is lowered: re-seat it on the forearm or drop it. **User decision: re-seat on the left forearm. Done** (see Phase 6 progress).


### P6-01 Audio
1. **Mixer:** create `Audio/Ronin7.mixer` with Master / Music / SFX / Ambience / UI groups.
   - Expose dB parameters.
   - `SettingsService` maps its 0–1 sliders to dB (`20*log10(max(v,0.0001))`).
   - Duck Music −6 dB for 0.3 s on `WeaknessExploited`, `PostureBroken` and `BossPhaseChanged`.
2. **New `AudioDirector` slots and subscriptions:**
   - `RunStarted`, `RoomCleared`, `RunEnded` (won/lost), `BoonOffered`, `HitResisted`, `WeaknessExploited`, `BossPhaseChanged`, `EnemySpawning`
   - a low-health loop below 25% HP, driven by the existing `Health` event and `HeartbeatHaptics`
   - a menu ambience (closes `XRRigBuilder.cs:882` TODO)
3. **Music:**
   - 3 sector explore/combat pairs plus 1 boss track per sector.
   - `OnRunNodeEntered` selects the boss track when the node kind is Boss; add `Kind` to the event if it is missing.
   - Source: licensed or commissioned tracks. Fill gaps with `ProceduralAudioSynth`.
4. **Enemy voice:** a per-archetype windup cue (distinct pitch and timbre). Telegraphs must work **without colour** (accessibility).
5. **Import settings for Quest:**
   - Vorbis, quality 0.5.
   - Mono for 3D one-shots.
   - Decompress On Load under 200 KB; Compressed In Memory for music and ambience.
   - Preload off for loops.
6. **Placeholders to replace:** `boonChosen`, `runLost`, `runWon`, `enemySpawning` are noise-burst procedural stand-ins (Phase 2 playtest, 2026-10-14); give them real or properly synthesised cues.
- **Tests:** `AudioDirector.MusicFor(kind, sector)` selector; `VolumeToDb_*`. Add a dev log on null clips in `PlayAt`.

### P6-02 Haptics and comfort options
Add these to `SettingsPanel`:
- **Haptic intensity** 0–100%: one multiplier inside `Haptics.Pulse`. Also cache the device per node.
- **Reduce flashes:** turns off the vignette flash and the bloom spikes.
- **Slow-mo strength:** 0.25–0.5, applied to deflect, Zanshin and Overdrive.
- **Vignette strength.**

### P6-03 Accessibility
- **Colour-blind-safe telegraphs:**
  - Every windup also has a shape or motion cue: the rim **pulses** 2 Hz → 6 Hz plus the edge line.
  - Never use a red/green pair for good/bad.
  - Rarity shows its text label as well as its colour.
- **UI scale:** a 1.0–1.5× multiplier on world-space panels.
- **Assist:** a "Damage taken" slider (50–100%) and "Enemy aggression" (cooldown ×1–1.5) in `GameSettings`.
  - When either is below default, the run is tagged "Assisted" in `runlog` and the summary.
  - Assisted runs bank Echoes normally (default D-06).
- **Subtitles** for any VO (P6-04): a head-locked lower band, 28 px, toggle.
- **Tests:** `Settings_Roundtrip`, `AssistMultipliers_Clamp`.

### P6-04 Light-touch narrative
- **`Flow/Roguelike/KesslerRunLines.cs`**: a static line bank, following the `ChNNLines` pattern, keyed by outcome (first run / died in sector N / won / won with heat), 3–4 variants each.
  - Spoken on the menu after the summary, using the existing `DialoguePlayer` and the VO pipeline (`generate_voice.py`, edge-tts; Davis and Jason voices are retired).
- **Boss intros:** one line per boss when its node is entered, plus one per phase change.
- **Naming:** boon, event and sector names drawn from the story bible's factions and items (content only).

### P6-05 Store and submission (Meta Quest Store / App Lab, plus Steam for PCVR)
1. **VRC checklist pass:**
   - focus loss and pause (P0-03)
   - system menu, guardian/boundary (`BoundaryVisibilityFeature`), tracking loss (P0-03)
   - 90 Hz and no stale-frame spikes
   - no camera shake
   - controller models
   - first-launch comfort rating (**Moderate**; Comfortable if teleport is the default)
   - age rating via IARC
2. **Store assets:**
   - Quest: icon, cover art (2560×1440), hero, 5+ screenshots via the RenderTexture capture recipe, trailer.
   - Steam: capsule images.
3. **Privacy:** `runlog` is local-only. State "no data collected" in the store form.
4. **Build:**
   - Release IL2CPP, stripping Low, `RONIN7_DEV` off.
   - Upload with `ovr-platform-util upload-quest-build`.
   - PC: SteamVR + OpenXR, with Index/Vive bindings checked in the OpenXR interaction profiles.
5. **Final soak:** 5 complete runs per platform, plus 10 runs with heat and the Daily seed. Read `runlog.jsonl`: no crash and no soft-lock.

### P6-06 Replay tutorial (BUG-32)
The tutorial is skipped when `runsCompleted > 0` (P2-08). Add a "Replay tutorial" toggle in `SettingsPanel` that forces the next run to show the prompts without touching `runsCompleted`. Placed in P6 (accessibility/onboarding) because players need it; the earlier verification need is covered by the dev reset in P3-00.
- **Test:** `Settings_ReplayTutorial_Roundtrip`. **Accept:** headset: prompts show on a non-first run with the toggle on.

### P6 exit
- Export Gate plus store submission.
- Tag `roguelike-1.0.0`, version `1.0.0`.

---

> **Phases 7-13 added 2026-11-02** from the user's v0.7.0 gameplay-video findings. Each phase ends with the Part B Export Gate and a `Docs/Playtest-v<x>.md` checklist. Decisions D-13..D-17 in Part D. **Reordered 2026-11-05 (user): weapons → skills → the rest.** Old P11 (weapons) is now P9, old P9 (skills) is now P10, old P10 (Relics) is now P11; P12 and P13 keep their numbers. **Renumbered again 2026-11-09 (user): new P11 Training area; Relics → P12, sectors → P13, dialogue → P14.** Older docs and commits use the old numbers. Rough effort: P7 ≈ 3-4, P8 ≈ 10-14, P9 ≈ 12-18, P10 ≈ 6-10, P11 ≈ 3-5, P12 ≈ 5-7 structure + ≈ 3-5 per new biome (x6, art-bound), P13 ≈ 3-5.

## PHASE 7 — v0.7.0 playtest fixes (v0.8.0)

Every fix starts with a failing test that reproduces it, then fixes the shared code path (not just the reported caller).

### P7-01 Boon offer with enemies alive (BUG-48)
- [x] DONE `2e9178e`. No root cause reproduced in play mode (ledger counted boss adds correctly). Shipped a defense-in-depth guard: `ShouldClear(remaining, liveUnderArena)` counts live `Health.Active` under the arena on both `MarkCleared` paths and the Update fallback; logs `BUG-48: ledger empty but N enemy(s)...` if it ever holds a clear. Test `RoomClear_NotWhileAddAlive`.

Find every spawn path that adds a live enemy (waves, deferred/telegraphed spawns, boss adds, drone or summoner spawns, elite affixes) and make sure each goes through the `Remaining` ledger. Guard `MarkCleared` so it never fires while any arena enemy in `Health.Active` is alive. **Test:** `RoomClear_NotWhileAddAlive`. **Accept:** the boon panel only opens with zero living enemies.

### P7-02 Skills and passives dead (BUG-49)
- [x] DONE `ecd9b0f`. Confirmed fault: buying a Shrine Art slot left it on NONE, so Arts never fired (dispatch itself works when equipped). Buying the slot now auto-equips the first Art (ChargedSlash / KiaiPalm); later clicks cycle incl. NONE. Second fault: passives granted mid-room stayed disabled until the next room; `RunState.AbilityGranted` + `AbilityAccess.EnableWhenGranted` now enable all 8 immediately. Dev: `DevGrantPassives` on key P (RONIN7_DEV). Caveat: an existing save that already owns a slot showing NONE must click the slot once to equip an Art.

Play mode in RunArena: grant each skill with DevRunTools, press the inputs, log `ArtSlots` state. Find the real fault (gating, slot unlock, controller ownership check, input map not enabled) before P10 (skills) builds on it. **Test:** one per fault found. **Accept:** with each skill owned, Weapon Art, Off-hand Art and each passive fires.

### P7-03 Boot menu in front on load (BUG-50)
- [x] DONE `2e6f900`. `MainMenuController` waits up to 5 s for the first tracked head pose, then `XRRecenterUtility.RecenterRig()` once; canvas at (0,0,1), 1.2 m up. Untested on device.

Place / recenter the menu on the first valid HMD pose (reuse `XRRecenterUtility`, `LazyFollow`), not on frame 1. **Accept:** headset: menu is in front at any starting yaw, no Meta-button press.

### P7-04 Fresh run starts with no run boons (BUG-51)
- [x] DONE `14e2832`. No leak found: the "old" boons were Shrine StartingBoon (lvl 3) plus Ironskin / KeenEdge / Keepsake starting grants. They are now tagged via `RunState.AddShrineBoon`, persisted in `RunSnapshot.shrineBoons` (no version bump); the HUD BOONS line counts only run boons and a SHRINE BOONS n line shows shrine ones. 9 tests (FreshRunBoonTests etc.). P10 still splits Relics from run boons.

Trace where the boon inventory survives `StartRun` (stale `RunSnapshot`, static state, meta-shrine buys shown as boons). **Test:** `StartRun_Fresh_HasNoRunBoons` (and abandon / death / win paths). P10 then splits permanent Relics from run boons properly.

### P7-05 Sector-end doors (BUG-52)
- [x] DONE `2e4f0e8`. The flow worked but exit gates only rose after CONTINUE on the CHECKPOINT panel, with no cue. Gates now rise when the CHECKPOINT panel opens (walk through = next sector; CONTINUE / SAVE & QUIT still work). The opaque panel can hide an arch directly behind it; tracked in P13-04.

Doors open on sector clear and lead to the next node. The full transition is P13-04.

### P7-06 Hide the attack line (BUG-53)
- [x] DONE `dcb48ae`. `bladeEdge` LineRenderer never enabled; rim pulse stays. Roguelike-Design.md A9.10 updated, A14.27 added.

Disable the `bladeEdge` LineRenderer. Heads-up: P6-03's colourless telegraph listed the edge line; the rim pulse stays, and P8-04 brings the replacement. Update A14 accordingly.

### Phase 7 progress / exit (2026-11-02, v0.8.0 / versionCode 9, `7e33978`)
Code-complete. Export Gate status, honestly:
- **Done:** EditMode 2013/0/0 (baseline 1997). Pre-build render check passed (seed 2026, Phase6_Boot -> RunArena): Mobile 49 draws / 28 SetPass / 22.5k tris / luma 0.165 / magenta 0; PC 78 / 44 / 40.3k / 0.159 / 0 (`Project/Logs/PerfProbe/p7gate_Mobile.png`, `p7gate_PC.png`). Version bump 0.8.0 / 9. `Docs/Playtest-v0.8.0.md` written.
- **Owed:** PlayMode run (blocked). G3/G4 Quest and PCVR builds NOT run: blocked by compile errors in the uncommitted `Packages/manifest.json` upgrade (`com.ivanmurzak.unity.mcp` 1.0.1 -> 1.6.0, `com.unity.ai.assistant` 2.9.0-pre.1 -> 2.21.0-pre.1; the mcp sub-packages fail CS0103/CS0234) and empty keystore passwords. G5 smoke, G6, G8 and the headset sign-off (BUG-48..53 device accept) follow once a build exists.
- No tag at exit; the user tags after headset sign-off.
- P7 changed no controls.

## PHASE 8 — Enemy combat language (v0.9.0)

### P8-01 Weapon audit (BUG-54)
Every humanoid enemy holds a weapon. Beasts and wraiths keep natural attacks (flag on `EnemyDefinition`).

### P8-02 Enemy weapon types, composed not baked (D-17)
**Composition rule (user, 2026-11-02):** a weapon is a separate prefab, never baked into an enemy. One body prefab per enemy type; an enemy at spawn = body + main-hand weapon (+ optional off-hand: shield, second dagger). No two prefabs for the same unit holding different weapons.
- **Body prefab:** rig, `Health`, AI, base stats, and empty `Socket_MainHand` (under `Rig_ArmR`) / `Socket_OffHand` (under `Rig_ArmL`). The baker fits the sockets per rig once (reuse the BUG-47 arm measurement). Remove the baked `Rig_ArmR/Sword` and the baked Trooper slab.
- **Weapon prefab + `EnemyWeaponDefinition`:** mesh, blade tip/edge points, reach, damage, and **its own attack patterns** (the weapon owns the moveset, P8-03).
- **Spawn entry:** body + weapon(s) + sector stat mods. Sector rosters (P13-03) are lists of combos.
- **Natural weapons:** beasts and wraiths use a meshless "claws" definition, same path.
- `MeleeAttacker` reads the tip and patterns from the attached weapon, not a baked child. Bosses keep their bespoke kit.
- **Tests:** `Compose_AttachesToSocket`, `Compose_PatternsComeFromWeapon`, `Natural_HasNoMesh`. Render check: draws/SetPass per enemy stay inside the Quest budget.

Weapon data: `EnemyWeaponDefinition`: mesh, reach, damage, and a list of attack patterns. Initial set: sword, spear (thrust, long reach), heavy axe/hammer (slow overhead, dodge not parry), twin daggers (fast 3-hit combo), shield + baton (guard, bash), staff (ranged caster, reuses the P3-05 bolts).

### P8-03 Attack patterns
A pattern is a sequence of strikes (direction, windup, active, recovery). The picker is weighted with no immediate repeat. Extends `MeleeAttacker` (today: one overhead chop). Pure logic + tests (`Pattern_NoImmediateRepeat`, `Combo_TimingsInOrder`, `Heavy_NotParryable`).

- P8-03b Double-elite room (final sector, optional branch; future secret room). `RoomKind.DoubleElite`, 2 distinct elites + 4 escorts, paid/scaled as Elite. See Roguelike-Design.md section 1.

### P8-04 Clear telegraphs (replaces the line)
Readable anticipation pose per strike direction, weapon-edge glow via `RendererTint` (no point lights), per-weapon windup sound, readable combo count. Must still read without colour (P6-03) and respect Reduce Flashes. **No camera shake.**

### P8-05 Shields redesign
Shields share the wearer's armor material family so they read as part of the kit, with a contrasting weak spot (exposed flank / glowing seam) that tells the player where to strike. Hooks into the P3-01 weakness system.

### P8-06 First new enemy types
2-3 new archetypes built on P8-02/03. The per-sector rosters land in P13.

**Part 1 done (2026-11-04):** Duelist (guard deflects frontal melee, riposte, sidestep, melee kits only) and Juggernaut (1.25x body, hyper-armour windup, unparryable ground slam, fixed HeavyAxe) are in the spawn table (see Design A14.28). 6 named tests + a guard-frontal test in `NewArchetypeTests`. Elite escorts now scale 4/5/6 by sector (user decision), so Elite threat >= Combat threat at every depth in sectors 1-2. Part 2 (Leaper, Banner Commander) remains.

**Part 2 done (2026-11-04), P8-06 DONE:** Leaper (6-8 m telegraphed leap: 0.7 s crouch + growl, 0.6 s scripted arc landing at strike range in front of the player, strike, retreat to 7 m) and Banner Commander (EW_Banner stand-in; allies within 6 m wind up x0.8, non-stacking, ends on death; hangs back at 4 m; 45 HP, slow 6-damage jab) are in the spawn table (see Design A14.28). 8 named tests in `NewArchetypeTests`; EditMode 2078/0/0. Headset: tune leap readability/fairness and whether x0.8 windups under a banner stay parryable on the fastest kits (dagger flurry).

### Phase 8 progress / exit (2026-11-04, v0.9.0 / versionCode 10, `b04cdad`)
**[x] Phase 8 code-complete** (P8-01..P8-06, double-elite room, elite escort scaling 4/5/6, Tripo weapon meshes; BUG-54 fixed in code). EditMode 2084/0/0, PlayMode 16/16 (`e501c95`). Pre-build render check (seed 2026, Phase6_Boot -> RunArena, after spawn dissolve): Mobile 55 draws / 34 SetPass / luma 0.146 / magenta 0; PC 86 / 52 / 0.137 / 0 (`Project/Logs/PerfProbe/exitB3_Mobile.png`, `exitB3_PC.png`). Windows dev and release player builds Succeeded; Quest build waits for keystore passwords. Headset sign-off: `Docs/Playtest-v0.9.0.md`. No tag; the user tags `roguelike-phase8` after sign-off.

**[x] Phase 8 closed 2026-11-05:** the user signed off on the headset on Quest 0.9.1 (includes the 0.2 m parry radius), nothing to fix. Tag `roguelike-phase8` is the user's.

## PHASE 9 — Player weapons and select (v0.10.0)

Design: **Amendment 15** in `Roguelike-Design.md` (binding, numbers there). Roster: Katana, Double Katana, Polearm + Shield, Whip. **Build order is the list order below; P9-01 is built near the end because it shows unlock state and models.** Each weapon must be complete and fun with no skills: P9 ships before they exist.

### [x] P9-00 Archetype design session with the user (blocking)
Done 2026-11-05, recorded as Amendment 15. The P9 task list below still needs the user's approval before any build.

### [x] P9-02 Weapons, cheapest first (done 2026-11-06; EditMode 2327/0/0; headset stops deferred, see below)
- **a. [x] d969825. Foundations:** run the EditMode gate first (not re-run since `ac08629`). `canParry`, parry-stagger and `thrustDamage` on `WeaponDefinition`; roster and save fallback (A15.1); off-hand and left-handed input (A15.3); Weapon Art rule (A15.18); `ParryGate` rule (A15.10); standing only (A15.15).
- **b. [x] 7cbcb6b. Double Katana** (A15.5), including the crimson material.
- **c. [x] 20d73a6. Polearm + Shield** (A15.6, A15.7), on placeholders, with holsters (A15.14) and the `Projectile.TryHit` check.
- **d. [x] 085a962 (code only, NOT proven on device). Whip prototype + 90 FPS proof (A15.11). Stops for the user's headset test** (chain feel and numbers).
- **e. [x] 5b8a02d + 05a4baa (code only, NOT proven on device). Whip complete:** crack, boon hiding (A15.8), then **lasso** (A15.9). Headset check after the crack, before the lasso.

### [x] P9-03 Shrine unlocks (D-18) (done 2026-11-06, 78c46fc)
Prices and the Whip challenge (A15.12), extending P2-01, don't rebuild. Hits-taken logging and best score. Persisted in `meta.json`, `MetaSaveData` appended fields only, G7 fixture of older saves.

### [x] P9-01 Selection screen (done 2026-11-06, 39a71f1)
A15.13: replaces the LOADOUT rack (P4-08). `RunState.LoadoutId` and `TrySelectLoadout` reused.

### [x] P9-04 Hero meshes (done 2026-11-06, e282df9)
A15.16: Shield, Polearm, Whip handle, coiled Whip. Agent reminds the user when P9-02c and P9-02d start; hard deadline is before the exit build.

**P9 status 2026-11-06 (honest record).** P9-01 to P9-04 are code-complete and committed on `roguelike`; EditMode baseline 2327/0/0. The P9-02d and P9-02e headset stops (A15.11 90 FPS proof, whip crack check, then the lasso) were deferred to the exit playtest at the user's say on 2026-11-05/06. **Nothing in P9 has been proven on device**: the Whip numbers, the crack, the lasso and the Polearm/Shield feel are all unplayed. P9-05 is NOT done. Pre-build render check and `Playtest-v0.10.0.md` are prepared; the player builds, the version bump and the sign-off are still to do. User-only gate: the user tags `roguelike-phase9` after sign-off.

### P9-05 Exit
Render check, Export Gate, v0.10.0 builds, `Playtest-v0.10.0.md` covering: each weapon with no skills, holsters standing, a left-handed pass (one room per weapon), Whip against Iron Warden and Maelgorn's final phase, Whip challenge counting, old-save fallback. The user tags after sign-off.

**Built 2026-11-06 at `9185e7c`:** Windows 0.10.0, Quest 0.10.0 (versionCode 12, release keystore), Quest 0.10.0-dev (on the headset). EditMode 2327/0/0, PlayMode 17/17. Render check passed at both tiers on Whip and Polearm + Shield. **Not signed off: the A15.11 proof and the whole playtest are still owed, on the dev APK. Not tagged.**

**[x] Phase 9 closed 2026-11-08:** the user played the 0.10.0 dev APK (fixes through `c483a2f`, EditMode 2403/0/0) and signed off. Carried to Phase 10: teach the Automaton's back weakness better, the unseen Juggernaut `EW_Club` parry tip, the QuickDraw right-hand bug. The release and Windows 0.10.0 builds predate the playtest fixes and need rebuilding before they are shipped. Tag `roguelike-phase9` is the user's.

## PHASE 10 — Player skills and the skill panel (v0.11.0)

Design: **Amendment 16** in `Roguelike-Design.md` (binding, numbers there). Skills are the existing Arts re-cut per weapon; Y opens a slow-mo panel, one pick = one gesture cast. **Build order is the list order below.** Baseline at start: EditMode 2403/0/0, PlayMode 17/17.

### [x] P10-00 Design session with the user (blocking)
Done 2026-11-08, recorded as Amendment 16. The P10 task list below needs the user's approval before any build.

### [x] P10-00b Phase 9 carry-overs (A16.11) (done 2026-11-08: 553db57, d8d46c6, 99064cd; EditMode 2411/0/0; Juggernaut marker dropped, dodge-only)
Automaton back core + first-hit hint; Juggernaut `EW_Club` parry-tip marker and collider check; QuickDraw, Riposte and right-hand haptics on the `HandednessRig` main hand; Art refusals logged. Own commit and gate run.

### [x] P10-01 Skill ownership and offers (A16.7, A16.8, A16.9) (done 2026-11-08: f304567, c4b4f22, 2603868; EditMode 2425/0/0; skill icons are placeholders)
Runs start with no actives; guaranteed first offer = pick 1 of the weapon's 2 actives; the other is a Rare card from sector 2. Passives weapon-tagged in `BoonOfferPicker`; PhaseStep out of the pool. Owned actives as an appended `RunSnapshot` field + resume fixture (A16 default b).

### [x] P10-02 Skill panel on Y (D-14, A16.2-A16.4, A16.6) (done 2026-11-09: 0e343ad, aac711d, 2bc7b61, 832cd11, 63db28f, 5dc0428; EditMode 2436/0/0, -7 from removed slot/Armory-Art tests; render-checked both tiers, panel never seen in the headset)
`Gameplay/SkillPanel` on the off-hand secondary button (Y, or B left-handed). Wrist panel, slow-mo 0.15, stick highlight + off trigger pick, 5 s browse / 3 s gesture caps, 0.2 s ramp. Gesture pop-up with a settings toggle; hand-need prompts. Replaces slot casting in `ArtInputDispatcher`; removes the Armory Art row and the R9 slot defaults. Large readable UI, `UiScaleFollower`.

### [x] P10-03 Re-gesture the existing Arts (A16.5) (done 2026-11-09: d52f82c, 6e4aa6e, 968e8eb; EditMode 2432/0/0; ArtInputDispatcher removed; gestures never tried on the headset; PlayMode 15/17, 2 RunArenaLifecycle enemy-count failures, also on 6e4aa6e without 03c, origin not bisected)
The five Arts cast by gesture alone (no trigger); Charged Slash gets its overhead-then-downswing gesture. Pure logic + tests (P4-04 pattern).

### [x] P10-04 New skills (A16.5) (done 2026-11-09: 2aedcd7, 0cd7cc6, db33fbc, 450e98c; EditMode 2456/0/0, PlayMode 17/17 at db33fbc; SkillTable.Implemented removed; new card icons are placeholders; never tried on the headset)
Spirit Blade, Shield Bash Wave, Rapid Lash. Pure logic class + thin MonoBehaviour each, tests per skill.

### [x] P10-05 Visible passives (done 2026-11-09, 1a3564a; skill card icons 7e0a187; panel lists passives, procs pulse and chime)
Passives listed in the panel, plus a small pulse + sound on each proc.

### P10-06 Exit
**Progress 2026-11-09 (P10-06a):** render check PASS both tiers (Mobile 58 draws / luma 0.153, PC 80 / 0.151, rig y 0), EditMode 2461/0/0, PlayMode 17/17, G7 `saves_phase10` fixture + test, `Playtest-v0.11.0.md` written, version bumped to 0.11.0 / code 13. **Still to do:** Windows + Quest builds, G5/G6/G8 on device, playtest, user sign-off and tag.

Render check at both tiers, Export Gate, v0.11.0 builds, `Playtest-v0.11.0.md` covering: each weapon's 2 skills, a left-handed pass, the pop-up toggle, panel slow-mo comfort, the Automaton/club/QuickDraw fixes, Charged Slash and Blade Throw working on device. The user tags after sign-off.

**[x] Phase 10 closed 2026-12-21 by the user**, after three headset rounds on the skills (0.12.0 to 0.12.2, fixes through `3b8ff9d4`, v0.12.3). All six skills of the three playable weapons cast first try on 0.12.2. The Whip (and Rapid Lash) is on hold as COMING SOON until the rest of the game is done. Open items: see the carry-over list under Phase 11. Tag `roguelike-phase10` is the user's.

## PHASE 11 — Training area (v0.12.0)

Added 2026-11-09 (user): a safe room where the player picks their weapon and fights one random enemy at a time. Rulings: **Amendment 17** (P11-00, user 2026-11-09). Reuse: the P9-01 select screen, the P10 skill panel, `EnemySpawnTable`, front-arc spawn + telegraph (P2-06), a baked room shell (P5-05), `ShellLoadFloor` (e56f427).

- [x] **P11-00** Design session → A17 (entry on the boot menu, unlocked weapons in-memory pick, both actives, trash-only one-at-a-time, centred lectern SPAWN/WEAPON/EXIT with SPAWN ignored while alive, can't die + refill on kill, nothing written, left-handed honoured + tested, calm reused bed, own scene).
- [x] **P11-00a** Fixes from the skill playtests (done 2026-12-21: `3b8ff9d4`; rulings at the end of A16).
- [x] **P11-01** (done: 036e32e2, 1f785a50) Training scene + entry/exit: `Training.unity` built by an editor builder (rig, HUD, ShellLoadFloor, one additive shell), added to Build Settings; TRAINING button in `MainMenuController`; EXIT via `GameFlowManager`; RunDirector rig wiring extracted into a shared helper (pure refactor, no behaviour change).
- [x] **P11-02** (done: 89924ea3) Weapon + skill select: `WeaponSelectPanel` `persist` flag (Training = false, no `TrySelectLoadout`/`Save`); in-memory `RunState.LoadoutId` + `SkillTable.ForWeapon` actives; rig re-wire on WEAPON swap.
- [x] **P11-03** (done: ab787d1d, 93a53c40) One-enemy spawner: pure `TrainingSpawnLogic` (random trash, no repeat, rejects while alive) + EditMode tests; thin `TrainingSpawner` (Configure, `WaveComposer.FrontArcPosition`, shared telegraph, `Health.Active`); lectern UI; HP floor 1 + refill on kill; no game-over in Training; calm bed via AudioDirector.
- [x] **P11-04** (done: 26e5a5f0) No-save guard: `Training.Active` checked by `CampaignStats.RecordEnemyDefeated`, `TutorialPrompt.CompleteTutorial`, `MetaProgression.Save` (no-op + warning); EditMode tests show a simulated session leaves meta/snapshot bytes and counters unchanged; G7 fixtures still load; one Training PlayMode test.
- [x] **P11-05** (closed by the user; the parts not run are carried over below) Exit: quest-render-check on Training + RunArena at Mobile and PC tiers; Export Gate; 0.12.0 / versionCode 14; Windows dev + release, Quest dev + release APK; dev APK `adb install -r`; `Playtest-v0.12.0.md`; roadmap, CLAUDE.md, memory. The user tags `roguelike-phase11` after sign-off.

**[x] Phase 11 closed 2026-12-21 by the user**, at v0.12.3 / versionCode 17 (`3b8ff9d4`). EditMode 1968/0/0, PlayMode 18/18, render check passed at both tiers, Quest dev APK installed. Tag `roguelike-phase11` is the user's.

**Carried over from Phases 10 and 11 (not run or not confirmed, do not read as passed):**
- 0.12.3 itself has not been played in the headset yet: the shield blocking red attacks and the longer Spirit Blade are proven in the editor only. Kiai Palm has never been seen hitting an enemy or a bolt on device.
- **Enemy bodies push the player.** An enemy capsule that overlaps the player's `CharacterController` moves the whole view (up to ~0.28 m per step in a scripted editor run). Comfort issue, feeds the nausea pass.
- A raised shield stops red attacks by direction, but a normal attack still needs the weapon to touch the shield. Decide whether both should work the same way.
- Skill cast, impact, deflect and player-hit sounds have no clips.
- G5 full run on seed 2026, G6 frame timing (the headset ran 72 Hz, 90 requested) and G8 VRC checks on device; left-handed pass; the rest of the 0.11.0 and 0.12.0 playtest checklists.
- Windows and Quest release builds of 0.12.3 do not exist (only the Quest dev APK).
- The comfort pass the user asked for on 2026-11-06, due after the current phases. Known trigger: circling an enemy with the smooth stick.

## PHASE 12 — Permanent Relics vs in-run boons (v0.13.0)
- **Relics:** bought with Echoes at the Shrine of Echoes (extend P2-01 and the P9-03 unlocks, don't rebuild), persisted in `meta.json`, shown in their own row.
- **Run boons:** last the whole run, wiped at run end.
- `MetaSaveData` appended fields only; G7 fixture of v0.7.0 saves.

**Un-skipped by the user 2026-12-22:** "create 20 relics of your choosing, make them relevant in the game, and test how they work. We will discuss more of them at a later date, but for implementation purposes 20 will be enough." No further input is needed to build them. Version: the next free one after 13D, not v0.13.0.

**Assumptions (Claude's, open to change):** a relic is bought once and owned forever; **3 are equipped per run**, so they are a choice and not a pile of permanent power. The loadout is picked at the Shrine and locked when the run starts. Relics do something a stat upgrade does not. None changes walking, dashing or the camera. Parry relics are not offered on a weapon without a parry. Prices are Echoes; a win pays about 320 and a loss about 100, so all 20 (3,850) take roughly 15 to 20 runs.

| # | Relic | Effect | Echoes |
|---|---|---|---|
| 1 | Rice Bowl | Heal 8% of max HP on entering a room | 150 |
| 2 | Paper Ward | The first enemy hit in each room deals no damage | 300 |
| 3 | Rust Heart | +30 max HP, but Shop prices are 20% higher | 150 |
| 4 | Red Thread | Below 30% HP, every parry heals 5 | 200 |
| 5 | Temple Bell | A perfect parry staggers other enemies within 3 m | 300 |
| 6 | Polished Tsuba | Perfect-parry window +0.02 s | 150 |
| 7 | Duelist's Ribbon | After a parry, your next hit within 2 s deals +40% | 200 |
| 8 | Third Stroke | After 3 perfect parries in a row, the next hit deals triple posture damage | 200 |
| 9 | First Blood | The first hit on each enemy deals +50% | 200 |
| 10 | Headsman's Cord | A hit that leaves an enemy under 15% HP kills it (not bosses) | 250 |
| 11 | Storm Nail | Start every run with one Static Edge stack | 150 |
| 12 | Leech Fang | Start every run with one Serrated Edge stack | 150 |
| 13 | Giant's Knuckle | +25% damage to elites and bosses | 250 |
| 14 | Crowd Drum | +12% damage per living enemy after the first, up to +32% | 200 |
| 15 | Quicksilver Vial | Skill and ability cooldowns 15% shorter | 200 |
| 16 | Echoing Scroll | 25% chance that a skill does not go on cooldown | 200 |
| 17 | Spirit Lantern | Each kill takes 1.5 s off your skill cooldowns | 200 |
| 18 | Loaded Dice | +1 reroll at the start of each sector | 150 |
| 19 | Merchant's Seal | Shop prices 25% lower | 150 |
| 20 | Echo Jar | +20% Echoes at the end of a run | 100 |

- [x] **P12-01 Core:** relic ids and one data table (name, effect numbers, price) as the single source; owned and equipped lists appended to `MetaSaveData`; the equipped 3 stored in the run snapshot so a resumed run keeps them. Old `meta.json` and `run.json` load with no relics. Unknown or duplicate ids are ignored. *Done 2026-12-23: cdf3693a.*
- [x] **P12-02 Effects:** reuse the existing hooks (`BoonEffectKind` stats, `RunBoonProcs`, `HitBonus`, the starting-boon grant, Shop prices, rerolls) before adding any. Respect the damage caps in `PlayerCombatModifiers`; if a cap swallows a relic, say so in the results table. `GuardChipped` and damage over time do not use up Paper Ward. *Done 2026-12-23: 532494d0. Combat relics sit in a runtime `RelicProcs` on the rig; no scene or prefab changed.*
- [x] **P12-03 Shrine:** a relic row or page to buy and equip, with clear LOCKED / OWNED / EQUIPPED states and "2 of 3 equipped", readable at panel distance. Equipped relics are listed with the owned boons on the pause panel. Both use the P13-15b pop-up. *Done 2026-12-23: 9a3d509a. A 4th Shrine tab with two pages of ten. Shrine, pop-up and pause panel (3 relics, 24 boons) rendered at both tiers, nothing clipped (`Backups/phase12/pictures/`).*
- [x] **P12-04 Test every relic:** an EditMode test each with and without it, plus the edge cases (resume mid-run, room change, two relics on the same hit, boss exemption, 3-slot limit, not enough Echoes). Then one live check per relic in the arena or Training, recorded as a table: expected, measured, noticeable yes/no. Training must still save nothing. *Done 2026-12-23: all 20 PASS, table in `Relic-Check-P12.md`. Crowd Drum 8% -> 12% per enemy (2bb8a170): at most 4 enemies live at once, so its 32% cap was out of reach. EditMode 2402/0/0, PlayMode 23/23. Not measured live: Phase Step with Quicksilver Vial. Headset feel open.*
- [ ] **P12-05 Exit:** Export Gate, render check of the Shrine and pause panels at both tiers, playtest checklist. More relics and the final numbers are for a later talk with the user.
  *2026-12-23, code at `08435d55`. **Done:** G1 EditMode 2406/0/0, G2 PlayMode 23/23, G7 only as far as the EditMode save tests cover it, `Playtest-relics.md`. Render check PASS at both tiers, magenta 0, pictures looked at:*

    | Frame | Mobile draws / SetPass / luma | PC draws / SetPass / luma |
    |---|---|---|
    | late wave Velorum (Elite, depth 12, 3 enemies, seed 2026), Temple Bell + Crowd Drum + First Blood | 74 / 33 / 0.267 | 118 / 54 / 0.262 |
    | Shrine relic page and pop-up | luma 0.196-0.250 | 0.195-0.249 |
    | Pause panel, 3 relics + 24 boons, and pop-up | luma 0.202-0.207 | 0.190-0.196 |

    *Same draws and SetPass as the v0.17.0 frame of that room. Panels: the P12-03 pictures (09:19-09:25); since then only Crowd Drum's number changed. Draws were not measured on the panels. GC: 0 allocations in every `RelicProcs` handler over 3 x 240 live frames with 3 enemies (handlers called directly with 9 combat relics, no real sword swings; one-time allocations on the first calls). Pictures: `Backups/phase12/exit/`, `Backups/phase12/pictures/` (local).*
    *G3 and G4: **0.18.0 / Android code 23, with all 20 relics, was built for Windows and Quest and installed on the headset on 2026-12-23.** **OWED by the user:** G5, G6, G7 on the device, G8, and `Playtest-v0.18.1.md`. Box stays open until those pass.*

**Assumptions made while building (open to change):**
- Shop prices with Rust Heart and Merchant's Seal multiply (x0.9) and round once, a half to the even number (22.5 = 22). MEND counts as a Shop price.
- "Hit" means a weapon hit; skill damage gets no relic bonus. Headsman's Cord also triggers on skill hits, not on damage over time.
- Damage relics sit under the 2x boon cap, so they add nothing once damage boons reach it.
- Paper Ward also eats red strikes and bolts, keeps the parry streak, and is not used by hazards.
- Third Stroke's row is broken by a normal parry or by taking a hit. Temple Bell also staggers bosses.
- Quicksilver Vial does not shorten Phase Step. Echoing Scroll covers the 8 cast skills, not Zanshin or Mirror Summon.
- Rice Bowl does not heal when resuming at a CHECKPOINT. Loaded Dice also pays in the first sector. Abandoning a saved run also pays Echo Jar.
- A parry relic is dropped from a run started with a weapon that cannot parry (today only the Whip, on hold). Daily runs keep the relics.
- A relic firing gives a haptic at most, no sound or picture.

## PHASE 13 — 9 sectors, one unique biome each (v0.14.0 +, three sub-phases)

Rulings: **Amendment 18** (P13-00, user 2026-12-21). Phase 12 is skipped for now by the user. Each sub-phase ends with its own Export Gate and headset playtest.

- [x] **P13-00** Design session → A18. Building starts at P13-01 once the user OKs the amendment and this list.

**Traps for every task here**
- **Never run `Build Spawn Table + Room Library`:** `TrashSpecs` has 11 regulars, the shipped table 15, so it would drop the Duelist, Juggernaut, Leaper and Banner Commander. Patch the asset additively and bring the builder source up to date (P13-01).
- New enemies are subclasses in new files; bake only their own prefabs. Never rebuild a shipped scene.
- Unity AI credits only after the user agrees to a listed cost.

### 13A — Structure on the 3 existing biomes (v0.14.0)
- [x] **P13-01 Sector data.** `SectorId` enum in `Ronin7.Core`; `SectorDefinition` asset in `Ronin7.World` (biome, roster, boss, mechanic, music, ambience). Rust, Program and Garden are the first 3, with no gameplay change yet. Identity lookups move to `SectorId`: `SectorText`, `ArenaRoomLibrary.ForSector`, `WaveComposer.SelectBossIndex`, `AudioDirector.MusicFor` / `SectorAmbience`, `KesslerRunLines`, `RunVoice`, the run log. Tests: every sector resolves to a biome, boss and valid roster; `RunScaling` still reads position. *Needs the Track B sounds finished first (both edit `AudioDirector`).* *Done 2026-12-21. Deviation: the sheet holds only id + boss so far. The biome stays in `ArenaRoomLibrary` and music/ambience in `AudioDirector`, both indexed by `SectorId` (Audio cannot reference World); rosters join in P13-03, mechanics in P13-05.*
- [x] **P13-02 Run structure.** `RunState` sector order and seeded offers (A18.9); two arches after a boss plus the panel version; `RunSnapshot` v4 with the v3 migration (A18.10). Tests: same seed gives the same start and offers, no repeats, map golden vectors unchanged, a real v3 `run.json` in `TestData/saves_phase13` resumes, v4 round-trips, SAVE & QUIT mid-choice restores the choice. PlayMode: boss, choose, the next room loads the chosen biome. *Done 2026-12-21: EditMode 1981/0/0, PlayMode 20/20, checkpoint room rendered at both tiers. The v3 fixture was built from `saves_phase10`, not captured on a headset. Sector names on arches and the entry title card are already in; P13-04 keeps the rest.*
- [x] **P13-03 Rosters and bosses** for the 3 sectors (A18.4, A18.5, A18.8): Kerrax and the Ronin Edition as new fights, the Warden moves to Garden. Boss health by position tested for each boss. Attack-pose check of each new body for arm tearing. *Done 2026-12-21. Kerrax (Rust, charger) and Ronin-7 Edition (Program, duelist) bodies regenerated arms-out and Blender-rigged; Vane and Maelgorn sit out until 13C. Boss health 450/650/900 by position. Live-AI attack test clean, boss rooms rendered PASS at both tiers. EditMode 1990/0/0, PlayMode 20/20.*
- [x] **P13-04 Sector transition.** Sector name and colour on each arch, sector card. Fixes the P7-05 leftover (the opaque panel can hide an arch behind it). No forced camera motion. The VO line waits for P14. *Done 2026-12-21. Arch name/colour and the sector card were already in from P13-02. The CHECKPOINT and CHOOSE YOUR SECTOR panels now park just right of the arch row (`ArchSightline`) instead of dead ahead, so no arch is hidden; facing the arches the player turns ~30° to read the panel. EditMode 2000/0/0, PlayMode 20/20, checkpoint room rendered PASS at both tiers. Headset: readability and wall clipping near the east wall unproven.*
- [x] **P13-05 Mechanics:** steam vents, scan beam, pollen clouds. Tests: none in boss rooms or below depth 5. *Done 2026-12-22 (A18.7). `SectorMechanicRules` (Combat/Elite only, depth 5+, never boss) + runtime `SectorHazards`: Rust 4 vents (1.5 s glow, 15 dmg to player and enemies), Program amber scan beam (catching the player hastes all enemies 5 s, cooldown x0.5, windup x0.8, no damage; hook in `Enemy`), Garden 3 pollen clouds (4/s to player, 6/s heal to enemies). One shared material per colour, no MPB. EditMode 2007/0/0, PlayMode 20/20, all 3 rendered PASS at both tiers (Rust warn frame at 50 SetPass, room alone 47). Not done: hazard sound/haptic, kill source for vent kills. Numbers untuned on device.*
- [ ] **P13-06 Exit 13A:** `quest-render-check` at both tiers, Export Gate, APK size recorded, playtest. *2026-12-22: G1 EditMode 2007/0/0, G2 PlayMode 20/20, render checks PASS at both tiers (P13-03/04/05). G3 Windows release 0.14.0 built (353 MB). G4 Quest release APK 0.14.0 (code 18) built, **155.6 MB**, installed on Quest 3S over the old 0.12.3 with `install -r`; launch reached OpenXR/Vulkan init with no load errors (headset asleep, no scene verified). G7 covered by the saves_phase13 v3 fixture test. **Open: G5 device smoke run, G6 OVR Metrics frame budget, G8 VRC checks, headset playtest.** Box stays open until those pass.*

### 13B — Iron Dojo, Bone Canyon, Ninefold Mines (v0.15.0)
- [x] **P13-07 Credit request to the user first:** skies and hero props, with a cost for each. Hero-prop image→3D runs are raised here, not before the build. *Done: skies and bodies approved 2026-12-22; the hero props for all six new biomes approved and made 2026-12-23 (486 credits, `fd0dd219`).*
- [x] **P13-08 Biomes:** per biome a kit (`BiomeKitBuilder`), 6 baked shells (`RoomShellBuilder`), sky (`SkyBuilder`), music trio, Kessler lines as text. *Checked 2026-12-23: kits, 18 rooms, 3 skies and 9 music tracks are in the game (bf99129b, af8427c6, 6de25eb0, 6b6ce4bc, 750cacef), and each sector was rendered live at both tiers. The Kessler lines exist but are not shown (Phase 14 is closed). Nobody has listened to the music yet.*
- [x] **P13-09 Fights:** Stance Monk, Bone Caller, Sapper; Kaelen, Aldric, Sever; cold and braziers, restless bones, explosive crystals.
  - [x] Regulars (Stance Monk, Bone Caller, Sapper): baked + rostered (54818a74), live-checked in play mode 2026-12-22 (grip, chase/attack, Caller raise on the floor, Sapper lob reaches the head at 6.5 m, a batted-back bomb one-shots it). Raised-body room clear covered by `RaisedEnemy_HoldsTheClearUntilKilledAgain_ClearsOnce`.
  - [x] Room mechanics (cold and braziers, restless bones, explosive crystals): 9bb082b4, 651cd9aa, 142953f6. Render-checked 2026-12-22 at both tiers, forced state, enemies in room (Quest SetPass 33-38, draws 69-82, magenta 0, luma 0.18-0.50; PNGs in `Backups/13b-mechanics/`): frost disc reads on the dark plank floor, bone marks + ribs read on sandstone, yellow crystals and the white-hot primed one + orange blast ring read on the violet Mines. No tuning needed.
  - [x] Bosses: Kaelen (Iron Dojo, StanceMonk) b9e8c3d4, Aldric (Bone Canyon, BoneCaller) ea5269bf, Sever (Ninefold Mines, BlinkEnemy) dc274222. Arms-out bodies baked on the regular path with a held EW_Sword (`PatchSector13BBoss`), 2 phases each, 2 adds at the swap, sector boss slots filled, Kessler lines as text. Live-checked 2026-12-22 in a throwaway scene (sword in fist front+side, no tearing, parry staggers, phase 2 swaps, killed; sheets in `Backups/13b-bosses/fights/`). EditMode 2091/0/0. The arena boss bar and add spawns were checked in P13-10. Open: headset feel.
- [x] **P13-10 Exit 13B:** as P13-06. *2026-12-22, v0.15.0: SectorDraw.Count 3 -> 6 (5268fdc8). G1 EditMode 2091/0/0, G2 PlayMode 22/22 (batch, editor closed). Live boss-room checks in the real RunArena boss room (Phase6_Boot -> StartRun, walked to the boss node): Kaelen, Aldric, Sever each PASS: bar full on load and tracks HP over both phases (Sever 5.73/6 after one 20 hit), phase swap at half resets HP 225 + 2 adds (Stance Monks / Ash-World Scavengers / Sappers), bar at half, boss + adds dead -> exactly 1 RoomCleared. PNGs `Backups/13b-exit/boss_<Name>_phase2.png`. quest-render-check, first combat room per 13B sector, 3 enemies: Iron Dojo Mobile 79 draws / 36 SetPass / luma 0.378, PC 128 / 56 / 0.391; Bone Canyon Mobile 61 / 32 / 0.369, PC 94 / 49 / 0.359; Ninefold Mines Mobile 79 / 35 / 0.152, PC 124 / 56 / 0.144; magenta 0 everywhere, all PASS (`Logs/PerfProbe/p13b_*`). No player builds and no device checks here: those wait for the single headset playthrough after 13C (local-only until P13 is done).*

### 13C — Velorum, The Tide, Obsidian Throne (v0.16.0)
Last because Vane and Maelgorn need the arm-tearing mesh work that is on hold.
- [x] **P13-11 Credit request to the user first:** as P13-07, plus the Vane and Maelgorn meshes if the user takes that job off hold. *Done 2026-12-22: 13C bodies, concepts and skies (b5a90a44), Vane and Maelgorn bodies included (910f756f). They get wired into fights in P13-13.*
- [x] **P13-12 Biomes:** as P13-08. *Done 2026-12-22: groundwork 3454546a, Velorum 04b77de2, The Tide 409aa907, Obsidian Throne cc514967, music trio x3 4dd8df81. EditMode 2133/0/0. Quest tier (8 m room, layout 03): 72-74 draws north, 103-106 south, 33-34 SetPass, luma 0.21-0.26, magenta 0; 11 m rooms 146-148 draws, 32-34 SetPass (13B's two checked: 129-160). Hero props were code-built placeholders until `fd0dd219`; music not yet heard by a person; `SectorDraw.Count` stays 6 until P13-14.*
- [x] **P13-13 Fights:** Collector, Diver, Glass Knight; the Broker, with Vane and Maelgorn returning; bounty light, charged tide, molten cracks. *Regulars done 2026-12-22: Collector 5c36762b, Diver 94fac786, Glass Knight 6a1b2b01, plus the red dodge eyes placed on the face for every arms-out body. Mechanics done 2026-12-22: ✅ bounty light 2ab73b48, ✅ charged tide 9fc452ec, ✅ molten cracks e823ffad (rendered at both tiers in their rooms). Bosses done 2026-12-22: ✅ Vane 0b7c2c38, ✅ Maelgorn 955f0927, ✅ the Broker 72664533, each fought in its real boss room at the Mobile tier (36-48 SetPass, 97-109 draws, one room clear). EditMode 2167/0/0.*
- [ ] **P13-14 Exit 13C:** as P13-06, with all 9 sectors in the draw. *2026-12-22, v0.16.0 (Android code 19): SectorDraw.Count 9 (79262d23). G1 EditMode 2169/0/0, G2 PlayMode 22/22. Live runs PASS: Velorum, Tide and Throne combat rooms with their mechanics, the Broker, Vane and Maelgorn each clear once and lead to the next sector. Quest budget trimmed (edf2152d, fbc0ede5): full late wave 44-49 SetPass in the 13C rooms, **Rust boss 51 (limit 50)**, worst draws 173/175, readings vary by about 5. PC renders of 5 rooms PASS, magenta 0. G3 Windows 0.16.0 built (456 MB, not launched). G4 Quest release APK 0.16.0 built, **202.3 MB** (0.14.0: 155.6), same signing key; not installed yet. **Open: G5 device smoke run, G6 OVR Metrics, G8 VRC checks, headset playtest (`Playtest-v0.16.0.md`).** Box stays open until those pass.*

Heads-up (guess): the APK grows with every biome (141 MB at v0.7.0), so track the size per sub-phase.

### 13D — Enemy animation and boon check (v0.17.0) — NEXT
Added 2026-12-22 (user): enemies "move like wood puppets", the movement feels slow, faces and bare muscles need animation; and some boons, mostly the purple (Epic) ones, seem to do nothing. The attack sequences themselves are right and stay as they are.

**Findings (read from code and data, not watched live):**
- Every enemy has the same 6 bones (`Rig_Body`, `LegL/R`, `ArmL/R`, `Jaw`): no knees, elbows, spine, neck or head. Pose tuning alone cannot fix the stiffness.
- The pose freezes mid-attack: the windup is fully drawn at 0.7 x telegraph, and the strike lands at 0.35 x Active, then holds until Active ends. On a typical 0.8 s / 0.8 s enemy that is about 0.24 s and 0.5 s of standing still. Hits and parries are resolved by the time the strike lands, so the hold after it is free to shorten.
- Most enemies walk at 1-2 m/s.
- Bodies are about 5-10k triangles. Quest skins with 2 bones per vertex, PC with 4.

**Rules for this sub-phase**
- Keep the 6 old bone names and their parent chain working: `MeleeAttacker`, `NpcWalkAnimator`, the weapon sockets, `EnemyWeaponAuditTests` and `ArmTearingTests` depend on them. New bones are added below or between them.
- Telegraph lengths and the parry window do not change. No camera shake.
- One commit per body, so a bad one can be reverted alone. A body that tears at 2 bones per vertex keeps its old rig and is listed for the user. Never hide it with toned-down poses.
- An earlier 21-bone re-rig failed on Samurai-4 and Ash (`enemy-mesh-tearing` memory note, `Tools/Blender/RERIG_FORMAT.md`). Read both first.
- No Unity AI credits are needed.

- [x] **P13-15 Boon check.** Traced 2026-12-22: every boon effect has code that reads it and every ability controller is wired in `RunArena` and `Training`, so nothing is a dead leftover on paper. The likely problem is that the cards only say "Unlocks X for this run" and never name the button:
  | Card | What it takes today |
  |---|---|
  | Mirror | **Hold B** 0.4 s: a ghost capsule fights 15 s, 30 s cooldown. It walks 1.4 m/s and hits for 8 (scaled) every 1.4 s. The skill panel lists it as a passive |
  | Overdrive | **Hold A** 0.4 s once charged (about 5 hits) |
  | Weakpoint Sight | **Hold X** 0.6 s to toggle |
  | Phase Step | **Tap B**, but it is out of the offer pool for comfort (A16.9, `WeaponId.AbilityOffered`), so Afterimage and Ghost Step cannot appear either. Confirm, and keep it out |
  | Unbroken | Automatic, one save per run |
  | Zanshin | Automatic, only on a *perfect* parry (first 0.12 s): time at 0.4 for 0.6 s, 5 s cooldown. Every parry already slows time to 0.25 for 0.15 s, so it is easy to miss |

  Do: (a) check **every** boon live, measured with and without it, and record a table of worked / no effect / too weak to notice; (b) short card and panel text that says the button or trigger (the long version goes in the P13-15b pop-up), correct in left-handed mode; (c) fix what has no effect and make Mirror and Zanshin clearly noticeable; (d) a test that fails when an ability card has no trigger in its text.
  **Done 2026-12-22 (8aab5136), EditMode 2189/0/0, PlayMode 22/22.** Table: `Boon-Check-P13-15.md`. No pool boon did nothing. Mirror (72 to 210 damage in 15 s) and Zanshin (0.6 to 1.5 s of slow motion) were too weak to notice. Left-handed Mirror is now Hold Y (B also opened the skill panel). Phase Step stays out of the pool. For P13-15b use `SkillText.Trigger` / `SkillText.Resolve`. Not measured live: the 8 skill gestures, Coil Tithe's Forge half, Hollow Oath's Epic odds, Reckless Flow's streak break, Phase Step and its two boons. Open: the headset feel check, and the comfort vignette ring did not show in editor captures (cause unknown, not changed).
- [x] **P13-15b Info pop-up on hover** (user 2026-12-22). **Done 2026-12-22** (EditMode 2195/0/0, PlayMode 23/23): `InfoPopup.Set(item, title, body)` plus `InfoText`; it opens beside the whole panel, on the side of the item. The pause panel got a YOUR BOONS list. The stick now also reaches the passives on the skill panel (info only, not pickable). Rendered at both tiers in the editor; readability in the headset is still to be checked. Pointing at an item opens a pop-up next to it with more detail than the card:
  - **Content:** name, what it does with real numbers (damage, seconds, cooldown), **how to activate it** (button or trigger, correct for left-handed mode, or "Automatic" plus when it fires), current stacks and what the next one adds, and what it combines with or needs. Mirror example: "Hold B for 0.4 s. A ghost fights beside you for 15 s. Cooldown 30 s."
  - **Where:** boon, Shop, Forge and Treasure cards (`BoonOfferPanel`), the Shrine (`MetaShopPanel`), weapon select (`WeaponSelectPanel`), and the Y skill panel's actives and passives (`SkillPanelView`; it highlights with the stick, not the laser). First check whether owned boons are listed anywhere, for example on the pause panel: if they are, add the pop-up there; if not, add a simple list there so the player can look them up mid-run.
  - **Behaviour:** opens after about 0.3 s of pointing, closes when the pointer leaves, never catches the laser or blocks a click. Beside the card and never over the other choices, no head-locked motion, readable at panel distance. It must work while the game is paused or slowed (unscaled time).
  - **One shared pop-up** for every panel, not one per panel, built with `UiKit`. Numbers and buttons are read from the real values where possible, so the text cannot drift from the code.
  - **Tests:** every boon, skill, weapon and Shrine item has pop-up text with an activation line; hover opens and exit closes; a click still works with the pop-up open. Then render each panel with it open at both tiers.
- [x] **P13-16 Animation pilot on `Stance_Monk`** (clean arms-out body, bare arms, visible face). Add elbows, knees, spine, neck and head. Motion: hips lead, then chest, arm and blade; knee bend and planted feet, weight shift, breathing, head tracking, hit reactions. Replace the two freezes with follow-through. Face: jaw, brows and cheeks for snarl, effort and pain. Arms: muscles that flex (blend shapes, which do not use up the 2-bone limit). Accept only if the live attack test is clean front and side at 2 bones with the legs moving, and a full late wave stays inside the Quest budget.
  - **ACCEPTED 2026-12-23** (rig `5b405aa6`, motion `60f9d6d4`, acceptance P13-16c `a10e3a5b` + follow-up). EditMode 2218/0/0, PlayMode 23/23. Device frame time and the feel in the headset are still OWED.
  - **Drawn blade vs parry blade** (parry window = last 25% of the windup up to the hit; parry radius 0.2 m): max 0.077 m overhead, 0.038 left, 0.058 right in play mode (was 0.26); 0.080 worst over 20 idle-sway phases in the test, limit 0.10. Game pose, hit times and parry results are identical with the layer on or off.
  - **Quest wave** (RunArena room, 8 split monks + hands, Mobile_RPAsset, PerfBudgetProbe): 94 draws, 34 SetPass, 89k tris with motion; 89 / 30 / 89k without (live fight, so telegraph lines differ). Limits Quest 3: 175 / 50 / 800k; Quest 2: 120 / 35 / 500k, so SetPass is 1 under the Quest 2 limit. RigMotion 0.046 ms for 8 bodies and 0 allocations in the EDITOR; that is not a Quest CPU number.
  - **Mesh:** 0 torn edges live in all three swings, hit and stagger, at 2 bones. Pause holds still, death hands over to the death code within 0.28 s, pooled bodies start from rest. Revert + Apply gives the same prefab.
  - **Assumption:** the wave was 8 monks placed in the first room of seed 2026, not a rolled late wave.
- [x] **P13-17 Rollout to every enemy in the draw**, one body at a time, bosses last. Full face: Aldric, Kaelen, Broker, Kerrax, Iron Warden, Program Grunt, Ronin Edition, Samurai-4, Voll; Sever gets eyes and brows only (mask). Bare-arm muscles: Ash Scavenger, Bone Caller. Check Rust Jackal, Slag Hauler and Chain Marshal for skin as well. Drones and the root-legged Grave Guardian get their own motion, not knees. Juggernaut, Automaton and Coil Ganger are out of the draw: skip them.
  - **DONE 2026-12-23**, EditMode 2320/0/0, PlayMode 23/23. Torn = edges over 6 cm and 3x their rest length, live at 2 bones.

    | body | result | hash | note |
    |---|---|---|---|
    | Stance_Monk | PASS | `5b405aa6`, `60f9d6d4`, `a10e3a5b`, `8128382d` | the P13-16 pilot; full face, flex |
    | Collector | PASS | `155f8e49` | helmet; torn 0 |
    | Glass_Knight | PASS | `20649333` | helmet; torn 0 |
    | Diver | PASS | `423c780c` | helmet; torn 14 -> 0 |
    | Sapper | PASS | `05344f44` | gas mask; torn 8 -> 0; throw timing and aim unchanged |
    | Rust_Jackal | PASS | `91a002f5` | mask, flex; only the main blade measured |
    | Slag_Hauler | PASS | `7d2fc8b7` | helmet, flex; bodyMotion 0.6 |
    | Chain_Marshal | PASS | `afcb097c` | helmet; torn 0 |
    | Bone_Caller | PASS | `949e8c05` | skull jaw, flex; shot and raise times unchanged |
    | Samurai-4 | PASS | `35d1a5cd` | full face + jaw |
    | Program_Operative_Grunt | PASS | `86e27c65` | full face + jaw; arms stay wide (T-pose model) |
    | Dominion_Trooper | PASS | `958d2baa` | helmet; baton + shield |
    | Iron_Dojo_Warden-Cadre | PASS | `edab6420` | full face + jaw; left thigh pokes through the apron edge in a lunge |
    | Ash-World_Scavenger | PASS | `a6a465bd` | mask, flex; left arm held still, satchel swings with the thigh |
    | Obsidian-Synod_variant_03 | PASS | `13b9d55e` | mask; leap identical on/off |
    | Dream_Ghost_Manifestation | PASS | `59fbb8bf` | small face + jaw; hit time not compared (its strikes missed the test player on and off) |
    | Redaction_Construct | PASS | `7aec8fb2` | no face; arms stay wide |
    | Voll_variant_01 | PASS, upper body only | `9f58f641` | full face + jaw; torn 264 -> 20, all on the coat hem in the old walk |
    | Hunter_Drone | PASS, own motion | `0260d33c` | shipped bug left alone: flies and shoots side-on, muzzle 0.91 m to the side |
    | Dominion_Scan-Drone | PASS, own motion | `67738f80` | bank and bob; never attacks |
    | Spectral_Grave-Guardian | PASS, own motion | `63d62125` | rooted stump; torn 16 -> 0 |
    | Kaelen | PASS | `db9528b3` | full face + jaw; both phases |
    | Aldric | PASS | `879a8aca` | full face + jaw; raise times unchanged |
    | Sever | PASS | `a0e93e92` | brows and eyes only (mask); P2 blink strike misses a standing player, on and off |
    | Broker | PASS | `676ad76d` | brows, snarl, jaw, no squint (glasses); gun and baton |
    | Ronin-7_Edition_Clone | PASS | `f4eb37a1` | full face + jaw; both phases |
    | Kerrax | PASS, upper body only | `070a8099` | full face + jaw; torn 320 -> 0, charge included |
    | Vane | PASS | `99f9d036` | fox mask, no face shapes; P2 blink strike misses a standing player, on and off |
    | Maelgorn_Boss | PASS | `061535dc` | no mouth, no face shapes; three phases |
    | The-Warden | PASS | `c6fa39ac` | stands on its arms, no legs or head: stiff trunk, claw arm swings, the other arm stays down; torn 130 -> 0; both phases |

  - Known looks: the drawn blade is up to 8.5 cm from the game blade while a parry is possible (limit 10 cm). Early in a windup the game blade itself can differ by up to 3.6 cm (Broker 4.4 cm) from before, because these bodies no longer swing the arms in the game pose; hit times are the same.
  - Assumptions: Vane wears a mask (the plan said a smooth ember face, that is Maelgorn), so neither gets face shapes. Everything was measured in the editor at Quest settings: headset feel and frame time are OWED.
  - Closing checks (live, editor, Mobile_RPAsset): Stance_Monk and Grave Guardian unchanged after the last shared change (`274f2d0e`). Aldric in RunArena with his 2 adds: phase change, one clear, no errors (his sector was forced; the fight itself is the real one, damage was dealt by the check).
  - Found and fixed on the way (`4f1941a5`): an enemy raised by a Bone Caller stayed invisible, because its death dissolve had hidden the renderers. In the game since P13-09.
  - Perf, Quest 3 budget 175 draws / 50 SetPass / 800k tris:

    | RunArena, Mobile tier | draws | SetPass | tris |
    |---|---|---|---|
    | real late wave (Elite, depth 12, 3 mixed bodies) | 69 | 31 | 42k |
    | 4 different bodies (the concurrency cap) | 72 | 27 | 33k |
    | 8 different bodies (stress, twice the cap) | 94 | 32 | 58k |

    Same frozen frame, motion on / off: SetPass 28 / 30, 27 / 27, 34 / 32. Motion script: 0.021 / 0.024 / 0.044 ms editor CPU for 3 / 4 / 8 bodies, 0 GC allocations. Texture memory 379 MB: inside Quest 3 (600), over the Quest 2 line (350); already 422-449 MB in the probes of 2026-12-22/23.
  - Open decisions for the user: (1) Hunter_Drone flies and shoots side-on, turn the mesh? (2) Sever's and Vane's phase 2 blink strike lands behind a player who stands still and misses: intended?
- [x] **P13-18 Tempo.** Walk speed about +35%, stride matched so feet do not slide, shorter hold after the strike. This also shortens the time to punish after a swing: re-check the Recovery weakness, and list old and new numbers per enemy.
  **Done 2026-12-23 (`b9c367b1`), EditMode 2365/0/0, PlayMode 23/23.** Every enemy, old and new: `Tempo-P13-18.md`. Walk +35%, capped at 2.8 m/s (Swift elite 3.2); drones and the three bodies out of the draw unchanged. The strike is held 0.2 s after the hit instead of 0.65 x Active; ranged strikes are not cut. Recover (the Recovery window) is unchanged; hit to end of Recover is up to 0.32 s shorter; cycles shrink by at most 15%, so no cooldown changed. Combos add the saved time to the cooldown at the end. Old-legs stride 0.65 to 0.88: Voll's foot slide 88 to 77 cm/s at the higher speed. Live: hits on the player +8% from the shorter hold alone. Assumptions: the 2.8 and 3.2 caps, the 0.2 s hold, drones left alone. Not measured: Kerrax's stride (he charges), boss fights at the new speed except Kaelen. Headset feel is still to check.
- [ ] **P13-19 Exit 13D:** as P13-14, plus before/after pictures of each body and `Playtest-v0.17.0.md`.
  *2026-12-23, v0.17.0 (Android code 22), code at `b9c367b1`. G1 EditMode 2365/0/0, G2 PlayMode 23/23. G3 Windows release built, 0 errors, 460 MB, not launched. G4 Quest release APK built, 0 errors, **205.1 MB** (0.16.2: 204.9), same signing certificate as 0.16.2, not installed. G7 only as far as the EditMode save tests cover it. Render check PASS at both tiers, magenta 0, no spawn fade active, pictures looked at:*

    | Frame (seed 2026) | Mobile draws / SetPass / luma | PC draws / SetPass / luma |
    |---|---|---|
    | Shrine | 40 / 26 / 0.208 | 70 / 45 / 0.213 |
    | late wave Obsidian Throne | 68 / 29 / 0.227 | 111 / 50 / 0.227 |
    | late wave The Tide | 62 / 25 / 0.228 | 98 / 42 / 0.223 |
    | late wave Velorum | 74 / 33 / 0.268 | 118 / 54 / 0.257 |
    | late wave Silent Garden | 77 / 30 / 0.298 | 140 / 53 / 0.291 |
    | late wave Rust (darkest) | 53 / 32 / 0.152 | 89 / 55 / 0.147 |
    | boss Rust | 70 / 28 / 0.158 | 117 / 48 / 0.126 |
    | boss Velorum | 94 / 34 / 0.269 | 150 / 53 / 0.263 |
    | boss Obsidian Throne | 94 / 32 / 0.256 | 149 / 55 / 0.250 |

    *Limits: Mobile 175 / 50, PC 600 / 150. Late wave = Elite, depth 12, 3 live enemies, sector forced; bosses in phase 1. Texture memory 366-397 MB on Mobile: inside Quest 3 (600), over the Quest 2 line (350). Pictures: `Backups/13d-animation/PICTURES.md` (local). **The 0.17.0 / code 22 lines in `ProjectSettings.asset` are uncommitted, for the user to commit** (the file also holds the local keystore path). **OWED by the user: G5 device smoke run, G6 OVR Metrics, G7 old save on the device, G8 VRC checks, headset playtest (`Playtest-v0.17.0.md`).** Box stays open until those pass.*

**Order after 13D (user 2026-12-22, "finish this phase plan"):** Phase 12 (the user asked for 20 relics), then Phase 14. The open headset checks (P13-06, P13-10, P13-14, P13-19) need the user and stay unticked.

**Playtest decisions, 2026-12-23 (for 0.18.1):**
- One Shop per sector, the Hunter Drone now flies nose-first, Sever's and Vane's blink strike lands within reach (1.7 m behind the player instead of 3 m), Polished Tsuba +0.04 s (`caa44737`).
- The perfect-parry cap went from +0.04 s to +0.08 s, so the Iron Dojo Wall boon still adds something next to the relic. The normal parry window is unchanged.
- Banner Commander and Kerrax: feet no longer slide (`d3826deb`). Live check: the coats swing and do not tear.
- Hero props for the six new biomes (`fd0dd219`).
- Baseline: EditMode **2410/0/0**, PlayMode **23/23** at `fd0dd219`. Quest render check of the six new sectors: 54-79 draws, 26-37 SetPass, luma 0.16-0.39, magenta 0, all PASS. Pictures: `Backups/v0181/` (local).
- **Parked:** proof that the Hunter Drone's bolt hits a player who stands still. In an empty test scene it fired 6 times and hit 0 times, in 3 tries: plain dummy, dummy with the player's collider, dummy plus a projectile pool. Aim, range and hit rules read correctly in the code, so the test scene is suspected but not proven. On the playtest list.
- **Built 2026-12-23: 0.18.1 / Android code 24**, code at `fd0dd219`. Windows 0 errors, not launched. Quest release APK 0 errors, 210.1 MB (0.18.0: 205.1), same signing certificate, installed on the Quest 3S as an update, not launched yet. The version lines in `ProjectSettings.asset` are uncommitted, for the user.
- One checklist for everything still owed: `Playtest-v0.18.1.md`.

**0.18.2 phase 1, comfort (2026-12-23), from the review of the 0.18.1 playtest:**
- [x] The comfort ring draws (`0442bc42`): it was back-face culled since it was written. Opens at 60 degrees, closes to 33. Render tests guard it. It also carries the red hit flash and the grey death beat; Second Wind never had a flash of its own.
- [x] The ring is asked for while moving (`4056be27`): light at a walk, strong at a run, slide or sidestep, held 0.25 s after a snap turn. The Settings switch now holds mid-game.
- [x] Run 4 m/s, 0.25 s ramp up and down (`6e9eb3ed`); slide starts at 6.5 m/s, wall-run minimum 2.6. The scenes hold their own copies of these numbers.
- [x] Exit doors rise on the wall the player faces, when clear, and dim before they can fill the view (`4c79ada9`).
- [x] The refresh rate is logged again after 5 s (`155e815c`).
- **Built 2026-12-23: 0.18.2 / Android code 25.** Quest release APK 0 errors, 209.6 MB, same signing certificate, installed on the Quest 3S as an update, not launched by Claude. Windows 0 errors, not launched. The version lines in `ProjectSettings.asset` are uncommitted, for the user.
- Baseline: EditMode **2424/0/0**, PlayMode **23/23** at `155e815c`. **Played by the user 2026-12-23: no sickness at all.**

**0.18.3 phase 2, fights and progress (2026-12-23), built for Quest (code 26, installed) and Windows:**
- [x] Bosses (`db9d4b77`): one opening takes at most 1/14 of a boss's health, then it guards until its next strike; at each phase change it breaks free, blinks away and changes pattern; two-phase bosses get a third act. Cause: hits on a staggered boss kept re-staggering it. A bot that never misses needed 32-55 s at 1/12; not measured again at 1/14.
- [x] Relics (`7a2537f8`): buying equips into a free slot; the START panel warns about empty slots while relics are owned.
- [x] Variety (`8a932798`): one enemy takes at most about a third of a room (worst case 5 of 12); six sectors got one more regular. A new run's seed is picked to open on sectors not played in the last 3 runs; same seed = same run.
- [x] Weakness (`87a1897a`): gold arrow over the side to hit (Sever and Vane had no mark), and a call-out at the first resisted hit of each kind per run.
- [x] Boons (`05aad1c4`): nine small-percentage boons replaced, one stack each, ids unchanged:
  - Flow Initiate: every 3rd perfect parry in a row staggers enemies within 3 m.
  - Sunder Beat: a perfect parry throws the attacker back 2 m and staggers enemies within 1.5 m of where it lands (bosses hold their ground).
  - Reversal: a reversed swing counts as two combo hits. Follow Through: every 5th combo hit sends a blade wave for 60% of that hit. Momentum Keeper: a kill keeps the combo alive for 5 s.
  - Whetstone: first hit on a full-health enemy x2, not on bosses, on top of the 2x boon cap (like Quick Draw).
  - Quickened: each kill takes 3 s off skill cooldowns. Mirror, Phase Step and Overdrive do not use those cooldowns, so it no longer helps them.
  - Lacquered Armor: first hit in each room does nothing; stacks with Paper Ward. Iron Dojo Wall: every 10 s, one strike is parried if your blade is within 0.6 m of it, not red ones. It is a normal parry; only a very fast strike makes it a perfect one.
- [x] Final Aldric fighting on with an almost empty bar: not a bug. The video shows a thin sliver left while the player fights Scavengers (20:40 to 20:44); the next hits kill him.
- Baseline: EditMode **2518/0/0**, PlayMode **23/23** at `d7556aa0`. Arena render (seed 2026, enemies spawned): Quest 55 draws / 29 SetPass, PC 100 / 52, PASS.
- Playtest fixes after 0.18.4 (`93084672` to `22d227a9`): EditMode **2523/0/0**, PlayMode **23/23** at `22d227a9`.
- Enemy weapons, step 1 (`b6f53b32`, `2e742657`): 20 armed bodies with closed fists, new katana. EditMode **2545/0/0**, PlayMode **23/23** at `2e742657`. Quest 94 draws / 32 SetPass with 4 armed enemies. Open: new models for dagger, spear, baton, hammer, glaive, bomb; Kerrax and Ronin-7 Edition; Stance Monk and Broker grips.

## PHASE 14 — Dialogue and voice (any time)
- Lines written with personality for the existing narrative hooks (P6-04 `KesslerRunLines`, `RunVoice`) and new ones (sector intros, skill unlocks).
- Voice: edge-tts through the existing VO pipeline, then a light robot chain that keeps the prosody. 3 presets, the user picks.

**Closed 2026-12-23 by the user: "no more voices".** No voices and no subtitles, so nothing here is left to do.
- The 98 lines (`08435d55`) stay in `KesslerRunLines`, but the game neither plays nor shows them. `RunDirectorNoVoiceTests` keeps it that way.
- 12 clips that no line used were deleted (`caa44737`). The other 19 old clips in `Resources/RunVoice` are unused too, but still ship inside every build; deleting them needs the user's yes.
- If speech ever comes back: samples, presets and the wiring plan are in `Backups/phase14/` (local). The 19 clips speak old words, and hazard hints in the sector intros are only true from depth 5.

---

# PART D — Decisions for you (the plan assumes the defaults)

| ID | Decision | Default (assumed) | Alternative |
|---|---|---|---|
| D-01 | Package ID and studio name | `com.<studio>.ronin7`; you supply `<studio>` | — |
| D-02 | Keep the story campaign or hub in the roguelike build? | **No.** Ship `Phase6_Boot` + `RunArena` (+ room scenes). Delete `RunLauncher` and the hub patch. Story code stays compiled (size cost only). | Keep the hub as a between-runs space with Kessler (needs `RunLauncher` bound to an interactable, plus the hub in the build) |
| D-03 | Overdrive's hidden blade-speed inflation | **Fix** (unscaled speed), with an explicit ×1.5 damage while active | Keep the "hyper-reflex" fantasy and document it |
| D-04 | Weakpoint Sight rework | **Precision-zone multiplier only** (×2.0 on head and thrust hits) | 6 s burst at ×1.6, 12 s cooldown |
| D-05 | Abilities unlocked in the story apply in runs? | **No.** Roguelike abilities come only from `RunState`. | Yes, and filter the owned ones from offers |
| D-06 | Do assisted runs earn Echoes? | **Yes**, tagged "Assisted" | Reduced or none |
| D-07 | Windup-cancel spam (you deferred the global fix) | **Per-type super-armor only** (heavies, elites, bosses); trash stays cancellable | Global "one cancel per attack" |
| D-08 | Attack concurrency | **No cap** (you rejected one); out-of-view attackers get +0.25 s telegraph only | — |
| D-09 | Mid-run save-scum (resume at node entry) | **Allowed** (Hades-style) | Resume at min(entry HP, 50%) |
| D-10 | Snap vs teleport default | Smooth locomotion + snap turn + vignette; teleport optional | Teleport default (raises the comfort rating) |
| D-11 | Run currency vs Echoes | **Fully separate** (decided by user 2026-10-14): Shards are in-run (Shop, events, live HUD, lost at run end); Echoes come only from the end-of-run result and are spent at the Shrine. See P4-11. | Convert unspent Shards to Echoes at run end |
| D-12 | **Decided 2026-12-23:** how many Shops per sector? | **One** (the row 3 Shop). A Shop rolled in rows 1-2 becomes an Event (`caa44737`), so saved runs and seeds keep their map shape | Two |
| D-13 | Sectors and biomes | **9 sectors, 1 unique biome each** (3 existing + 6 new; user 2026-11-02, revised down from 15) | 15 sectors over 9 biomes (rejected) |
| D-14 | Skill panel button | **Y (left secondary; B in left-handed mode)**, free per the user 2026-11-02. P10-00 (A16.2-A16.3): Y opens a slow-mo wrist panel, off stick highlights, off trigger picks, then the skill's gesture alone casts it once | — |
| D-15 | Sectors per run | **3 for now** (user 2026-11-02) | Longer runs later |
| D-17 | Enemy weapons | **Composed at spawn:** body prefab + separate weapon prefab(s) via sockets; never a baked variant per weapon (user 2026-11-02) | — |
| D-18 | Skills, weapons, Shrine | **Shrine sells Double Katana and Polearm + Shield, plus stats; the Whip is earned by challenge, not bought (revised at P9-00, Amendment 15). Playtest 2026-11-06 (R8, R9): packs, keepsakes and Art-slot purchases are gone; all packs are offered and both Art slots are free.** In-run skills = passives (e.g. WeakpointSight) + 2 active skills per weapon; weapons designed with the user at P9-00, skills at P10-00. P7 changed no controls; the earlier "Y tap = Weapon Art / hold = cycle" idea is superseded, deferred to that design. BUG-51 call: shrine boons stay, labelled; P12 (was P11) splits Relics from run boons (user 2026-11-02; phases renumbered 2026-11-05). **P10-00 (Amendment 16):** skills are the Arts re-cut per weapon; both actives are found in-run (guaranteed first pick), passives are the existing boon abilities, weapon-tagged; the Art slots and Armory Art row go; the Shrine sells nothing skill-related | — **The Whip stays on hold until after the full game is released (user 2026-12-23).** |
| D-19 | Play posture | **Standing only** (user 2026-11-05): seated toggle removed, accepted accessibility cost, store listing says standing (A15.15) | Keep seated mode |
| D-16 | **Open:** store submission | Not started. The user wants a final check that everything is production ready first (2026-12-23) | — |

---

## Appendix — Agent dispatch template per task

The routing in `CLAUDE.md` applies:
- **Sonnet:** edits, tests, data
- **Opus:** P0-02/P0-03 flow ordering, P1-01 damage pipeline, P2-04 map graph, P3-02/P3-07 weakness and phase wiring, and the shader work
- **Haiku:** lookups

Each agent prompt must:
1. Confirm `git branch --show-current` is `roguelike`.
2. Name the task ID and paste its section from this file.
3. List the tests to write **first**, then the implementation.
4. Run the EditMode gate. With the editor open, use the MCP `tests-run` and read `Logs/Editor.log`; with it closed, use batchmode and wait for `res.xml`.
5. Run `graphify update .` after the code changes.
6. Report changed files, the test count delta, and anything left for in-headset tuning.
7. Not commit. Commits happen at the phase exit, after the Export Gate.

**Progress 2026-11-16 (complexity audit → Phase 0 campaign purge):** the story campaign, chapter/prologue scenes, space-flight `Ronin7.Ship` assembly, chapter editor builders and dialogue tables were deleted in 20 commits (tag `story-campaign-final` = last commit with them; `Docs/Archive/Roguelike-Transition-Plan.md` Phase 0 done). Code+tests −39,855/+1,423 lines; 437→289 scripts, 262→186 test files. Small cuts: `SkillCooldown` struct, `UiKit.WorldCanvas/Button` (golden shape tests in `Project/TestData/panel_shapes`), `EditorUtil.EnsureFolder/RenderToPng`, `PatchScene`, `TimeScaleArbiter.ResetForTests` now restores `fixedDeltaTime` (batch gate no longer dirties `TimeManager.asset`). **New baseline: EditMode 1948/0/0, PlayMode 18/18.** Orphan list: `Docs/Phase0-Orphan-Report.md`. Deferred: `MeleeAttacker`/`Enemy` merge, `GeminiClient` → `JsonUtility`, `RunSnapshot` v1/v2 branches, `ArtSlots` alias cleanup, package prune.
