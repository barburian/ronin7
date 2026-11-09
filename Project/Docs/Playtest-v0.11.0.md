# Playtest checklist: v0.11.0 (Phase 10 "Player skills and the skill panel"), Quest 3S

Nothing in Phase 10 has been tried on a headset: the panel, every gesture, the proc pulse and the new icons are all unplayed. Design: Amendment 16 in `Roguelike-Design.md`. Sign off here before the user tags `roguelike-phase10`.

## Session

- Date:
- Build: 0.11.0 (versionCode 13), Quest dev APK + release, Windows
- Device: Quest 3S. Handedness tested: right / left
- Recording / logs: `playtests/<stamp>/` (screen.mkv, logcat-unity.txt)
- Failed gestures log a line: `adb logcat -s Unity | grep "\[Arts\]"` says why (too slow, wrong hand, cooldown, no target).

Notes style: `[mm:ss] KIND SEVERITY: ...`.

## 1. Y panel (A16.2-A16.4)

- [ ] Y (B when left-handed) opens the wrist panel; world slows to about 0.15x with a 0.2 s ramp.
- [ ] **Wrist position** of the panel: never seen in a headset. Readable, in reach, not hidden behind the hand?
- [ ] Stick highlight moves between skills; trigger picks. Passives are listed too (A16.8).
- [ ] 5 s browse cap closes the panel; after a pick the 3 s gesture window runs; a missed gesture **fizzles** (no cooldown charge, slow-mo ramps out).
- [ ] Pick, then cast: the panel closes and slow-mo ends at once on the cast.
- [ ] No skills owned at run start: panel shows empty state; first offer (sector 1) gives a pick of the weapon's 2 actives.
- [ ] Menu button while the panel is open.

## 2. Skills per weapon (gesture alone casts, no trigger)

Record per row: did it cast, how many tries, felt natural y/n.

| Weapon | Skill | Gesture | Cast | Notes |
|---|---|---|---|---|
| Katana | Charged Slash | blade overhead 0.5 s, then downswing | | |
| Katana | Blade Throw | grip release while swinging fast | | |
| Double Katana | Kiai Palm | open-hand forward shove at head-forward | | |
| Double Katana | Spirit Blade | open-hand tap on the hilt | | |
| Polearm + Shield | Chain Hook | aim at one enemy 0.3 s, then yank | | |
| Polearm + Shield | Shield Bash Wave | shield punch | | |
| Whip | Element Imbue | sweep along the whip | | |
| Whip | Rapid Lash | two snaps in the air | | |

- [ ] Cooldown starts when the effect ENDS (A16.5); the icon shows time left.
- [ ] **Charged Slash and Blade Throw on device** (the two that never cast before): if they fail, paste the `[Arts]` lines.
- [ ] Hand needs: casting with the wrong hand state shows the hand-need prompt, not silence.
- [ ] **Gesture pop-up** (looping hint at the hand): shows on pick; the settings toggle turns it off and stays off after restart.

## 3. Left-handed pass (one room per weapon)

- [ ] Y becomes B; every gesture above works mirrored on the swapped hands.
- [ ] Panel sits on the off hand; QuickDraw and Riposte use the main hand (P10-00b).

## 4. Comfort (user felt nauseous 2026-11-06)

- [ ] Open and close the panel 10 times during a fight: slow-mo ramp comfortable? Any nausea after 10 minutes?
- [ ] Skill effects: no camera shake, nothing moves the player (Chain Hook pulls the enemy, not you).
- [ ] If uncomfortable, write which: ramp, 0.15 scale, panel motion.

## 5. Visible passives (P10-05)

- [ ] A passive proc plays a small pulse and a chime; no spam (min gap 0.25 s).
- [ ] Wrist hint appears. **It may overwrite the BUG-39 Automaton weakness teach text**: check the Automaton's back-hit hint still shows.

## 6. Phase 9 carry-overs (P10-00b)

- [ ] **Automaton:** back core is visible and hittable; first-hit hint shows.
- [ ] **Juggernaut `EW_Club`:** dodge-only (parry marker dropped); the club is fairly dodgeable.
- [ ] **QuickDraw** works on the main hand, left and right.

## 7. Fixes and art

- [ ] **Floor fall (e56f427):** start a run; the rig stays at y 0, you do not fall through the floor.
- [ ] **New skill icons** (generated): readable at panel size, distinct per skill.
- [ ] Ownership: second active arrives as a Rare card from sector 2; resume a run with skills owned (G7 fixture covers load).

## 8. Gate items

- [ ] G1 EditMode 2461/0/0 (2026-11-09). G2 PlayMode 17/17.
- [ ] G7 `TestData/saves_phase10` loads (EditMode test `SavesPhase10FixtureTests`).
- [ ] Render check 2026-11-09 (editor, Phase6_Boot > RunArena, seed 2026, `p10exit`): Mobile 58 draws / 33 SetPass / luma 0.153 / magenta 0; PC 80 / 46 / 0.151 / 0. Both PASS.
- [ ] G3 PCVR and G4 Quest builds at 0.11.0; G5 smoke run (15 nodes, win, summary, menu; second run dying at node 1); logcat has no exceptions.
- [ ] G6 frame budget (Quest 3 90 Hz, at most 1% stale over 2 min). Open since P3/P4: the worst-case profile (boss P2 + 2 adds + Volatile ring + 8 bolts, both sticks held 2 s on a dev build). Also try skills during it: panel slow-mo + skill VFX.
- [ ] G5 carry-overs (P2): Treasure TAKE card; sector card and CHECKPOINT; Forge MEND/TEMPER; onboarding prompts; no green scene-name label in release; drone and boss smoothness.
- [ ] G8: Quest menu button pauses; headset off pauses; tracking lost gives no phantom swings or gesture casts; resume works (also with the panel open).

## 9. Gesture constants to tune (all first guesses)

| Constant | Value | File (`Project/Assets/Ronin7/Scripts/...`) |
|---|---|---|
| `PanelTimeScale`, `BrowseTimeoutSeconds` | 0.15, 5 s (3 s gesture window) | `Core/Roguelike/SkillPanelLogic.cs` |
| Charged Slash `OverheadSeconds`, `OverheadMargin`, `MinDownSwingSpeed`, `DownswingWindow` | 0.5 s, 0.1 m, 4 m/s, 0.6 s | `Player/ChargedSlashController.cs` |
| Blade Throw `MinReleaseSpeed`, `MinThrowSpeed` | 4, 8 m/s | `Player/BladeThrowController.cs` |
| Kiai Palm `MinSpeed`, `MinForwardDot` | 4 m/s, 0.5 | `Player/KiaiPalmController.cs` |
| Spirit Blade `TapRadius` | 0.15 m | `Player/SpiritBladeController.cs` |
| Chain Hook `AimHoldSeconds`, `AimRadius`, `MinYankSpeed` | 0.3 s, 0.2 m, 2.5 m/s | `Player/ChainHookController.cs` |
| Shield Bash Wave `MinSpeed`, `HalfAngleDeg` | 3.5 m/s, 45 deg | `Player/ShieldBashWaveController.cs` |
| Element Imbue `SweepSeconds`, `NearDistance`, `BaseEnd`, `TipStart` | 0.5 s, 0.15, 0.25, 0.85 | `Player/ElementImbueController.cs` |
| Rapid Lash `Window`, `SnapSpeed`, `RearmSpeed` | 1 s, 4, 1.5 m/s | `Player/RapidLashController.cs` |
| Passive proc `MinGap`, `PulseSeconds` | 0.25 s, 0.3 s | `Core/PassiveProc.cs` |
| Gesture pop-up `LoopSeconds` | 1.5 s | `Player/GesturePopup.cs` |

## Results and sign-off

- Overall notes:
- [ ] Phase 10 signed off by the user on build ______ (date ______). Then the user tags `roguelike-phase10`.
