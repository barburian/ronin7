# Playtest checklist: v0.12.3 (skill fixes, round 3), Quest 3S

Follows the 2026-12-21 headset notes. Training is the easiest place to try all of it. Rulings: end of Amendment 16 in `Roguelike-Design.md`.

Record the log while you play. It names every cast, and says why a failed gesture failed: `adb logcat -s Unity | grep "\[Arts\]"`.

| Weapon | Skill | What to do | Casts? | Notes |
|---|---|---|---|---|
| Katana | Charged Slash | blade overhead 0.4 s, cut down: blue wave | | |
| Katana | Blade Throw | swing toward an enemy, open the grip mid-swing: the blade flies into it; squeeze to recall | | |
| Double Katana | Kiai Palm | holster the off-hand blade, shove the palm forward: a wind wall pushes enemies back and turns bolts around | | |
| Double Katana | Spirit Blade | holster the off-hand blade, tap its hilt: it slashes the enemy closest to you again and again for 5 s, also after it blocks a hit | | |
| Polearm + Shield | Chain Hook | hold the hand out (shield or not) until the chain shows, yank: the nearest enemy lands in front of you | | |
| Polearm + Shield | Shield Bash | punch the shield forward: blue wave | | |

- [ ] Shield: raise it toward an enemy with red eyes. The hit does nothing. Lowered or facing away, it still hurts.
- [ ] Kiai Palm with an enemy in front, and once while being shot at (the last run hit nothing).
- [ ] No skill casts by accident. If one does, note which.
- [ ] Spirit Blade: time is normal right after the hilt tap. The log line `0.5 s after the tap` shows the time scale and what holds it.
- [ ] The hunting or circling blade, and an enemy landing 1.2 m in front of you, do not bother you. If they do: too fast or too close?
- [ ] The waves look good and do not hurt the eyes, also with Reduce Flashes on.
- [ ] Whip: COMING SOON on the weapon card and in the Armory, and it cannot be picked.
- [ ] Same skills with Left-handed on.

## Knobs

| Value | Now | File (`Scripts/Player/`) |
|---|---|---|
| Blade Throw speed, flight, homing | 2.5 m/s, 14 m/s, 50 deg | `BladeThrowController.cs` |
| Kiai Palm speed, wall, push | 2 m/s, 4 x 6 m, 3 m | `KiaiPalmController.cs` |
| Chain Hook yank, landing distance | 1.5 m/s, 1.2 m | `ChainHookController.cs` |
| Charged Slash wave | 1 m half-width, 0.4 s | `ChargedSlashController.cs` |
| Spirit Blade hunt range, damage | 6 m, 40% every 0.5 s | `SpiritBladeController.cs` |
| Shield block: drop below head, angle | 0.7 m, 60 deg | `ShieldBashWaveController.cs` |
| Shield Bash speed | 2.2 m/s | `ShieldBashWaveController.cs` |
