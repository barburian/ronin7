# Playtest checklist: v0.12.0 (Phase 11 "Training area"), Quest 3S

Nothing in Phase 11 has been tried on a headset. The Training scene, the lectern, the spawn loop and the no-save guard are proven in the editor only. Design: Amendment 17 in `Roguelike-Design.md`. Phase 10 (0.11.0) is still unplayed, so run `Playtest-v0.11.0.md` too: Training is the easiest place to try its gestures. Sign off here before the user tags `roguelike-phase11`.

## Session

- Date:
- Build: 0.12.0 (versionCode 14), Quest dev APK + release, Windows
- Device: Quest 3S. Handedness tested: right / left
- Recording / logs: `playtests/<stamp>/` (screen.mkv, logcat-unity.txt)
- Failed gestures log a line: `adb logcat -s Unity | grep "\[Arts\]"`. Blocked saves log `[Training] blocked save` (expected, harmless).

Notes style: `[mm:ss] KIND SEVERITY: ...`.

## 0. Before you start (save check)

- [ ] Note Shards / Echoes on the boot menu or Shrine: Shards ____ Echoes ____.
- [ ] Note the NEW RUN default weapon: ____.
- [ ] Optional, exact: `adb shell run-as com.cookingwithbobistudios.ronin7 sha256sum files/meta.json` (or `ls -l`) before and after.

## 1. Entry and exit (A17.1)

- [ ] TRAINING button sits next to NEW RUN on the boot menu, readable, reachable with the ray.
- [ ] Click it: fade, Training room loads, you stand on the floor (no fall-through; the ShellLoadFloor guard).
- [ ] The weapon select panel opens on arrival. BACK keeps your default weapon.
- [ ] Turn around: the lectern is ~1.8 m behind you, centred, with SPAWN / WEAPON / EXIT and "TRAINING - nothing here is saved".
- [ ] EXIT fades back to the boot menu. CONTINUE / NEW RUN still behave as before.
- [ ] Calm music plays in the room (never heard in the editor) and the boot music returns on exit.

## 2. Weapons and skills (A17.2-A17.4)

Only unlocked weapons are pickable (locked cards greyed). Your save has only the Katana unlocked: unlock others at the Shrine first, or test the Katana only.

- [ ] WEAPON reopens the panel (greyed while an enemy is alive). Picking a new weapon swaps it in your hands.
- [ ] After a swap, Y shows exactly that weapon's 2 actives, no passives, no boons.

| Weapon | Skill | Gesture | Cast in Training | Notes |
|---|---|---|---|---|
| Katana | Charged Slash | blade overhead 0.5 s, then downswing | | |
| Katana | Blade Throw | grip release while swinging fast | | |
| Double Katana | Kiai Palm | open-hand forward shove at head-forward | | |
| Double Katana | Spirit Blade | open-hand tap on the hilt | | |
| Polearm + Shield | Chain Hook | aim at one enemy 0.3 s, then yank | | |
| Polearm + Shield | Shield Bash Wave | shield punch | | |
| Whip | Element Imbue | sweep along the whip | | |
| Whip | Rapid Lash | two snaps in the air | | |

## 3. Spawn loop (A17.5, A17.6)

- [ ] SPAWN: an orange floor disc telegraphs in front of you (4-7 m), the enemy appears ~1.2 s later.
- [ ] While it lives, SPAWN and WEAPON are greyed; pressing does nothing; only one enemy ever.
- [ ] After a kill, nothing spawns on its own; SPAWN re-enables.
- [ ] Over ~10 spawns: never the same enemy twice in a row; never an elite or boss.
- [ ] Enemy spawns where you can see it. (In the editor one appeared ~54° to the side; note if that feels off.)

## 4. Death rule (A17.7)

- [ ] Let an enemy beat you down: HP stops at 1, hits still flash and buzz, no game-over, no run-end screen.
- [ ] Kill the enemy: HP refills to full.

## 5. Nothing saved (A17.8)

- [ ] Back on the boot menu: Shards / Echoes unchanged, NEW RUN default weapon unchanged.
- [ ] CONTINUE still offers the same saved run (if you had one) and it resumes normally.
- [ ] Start a NEW RUN after Training: it starts with no skills (first offer gives the pick) and no Training leftovers.
- [ ] Tutorial / onboarding prompts behave as before; Whip challenge progress unchanged.

## 6. Left-handed pass (A17.9)

Settings → Left-handed ON, then repeat sections 1-4 briefly.

- [ ] HUD on the right wrist, ray and holster mirrored, Y panel on B / right wrist.
- [ ] Every gesture in the table above casts with the mirrored hands. Note any that only work right-handed.
- [ ] Lectern still reachable (centred).

## 7. Comfort

- [ ] Nothing moves you; no camera shake; slow-mo panel feels OK in a calm room.
- [ ] Lectern height and tilt are comfortable at arm's reach (untuned).
- [ ] Any nausea after ~10 min? (See the planned nausea comfort pass.)

## Results

| Area | Pass / Fail | Notes |
|---|---|---|
| Entry / exit | | |
| Weapons + skills | | |
| Spawn loop | | |
| Death rule | | |
| Nothing saved | | |
| Left-handed | | |
| Comfort | | |
