# Playtest checklist: v0.12.1 (skill fixes, Whip on hold), Quest 3S

Follows the 2026-12-21 headset notes. Training is the easiest place to try all of it. Rulings: end of Amendment 16 in `Roguelike-Design.md`.

Record the log while you play. It says why a failed gesture failed: `adb logcat -s Unity | grep "\[Arts\]"`.

| Weapon | Skill | What to do | Casts? | Notes |
|---|---|---|---|---|
| Katana | Charged Slash | blade overhead 0.5 s, cut down: blue wave | | |
| Katana | Blade Throw | swing, open the grip mid-swing, squeeze to recall | | |
| Double Katana | Kiai Palm | holster the off-hand blade, shove the palm forward | | |
| Double Katana | Spirit Blade | holster the off-hand blade, tap its hilt: it circles you and cuts | | |
| Polearm + Shield | Chain Hook | holster the shield, hold the hand out toward an enemy until the chain shows, yank | | |
| Polearm + Shield | Shield Bash | punch the shield forward: blue wave | | |

- [ ] No skill casts by accident. If one does, note which.
- [ ] Spirit Blade: time is normal right after the hilt tap. If not, look for `time still slow` in the log: it names the cause.
- [ ] The circling blade does not bother you. If it does: too fast, too high or too close?
- [ ] The waves look good and do not hurt the eyes, also with Reduce Flashes on.
- [ ] Whip: COMING SOON on the weapon card and in the Armory, and it cannot be picked.
- [ ] Same skills with Left-handed on.

## Knobs

| Value | Now | File (`Scripts/Player/`) |
|---|---|---|
| Blade Throw speed | 2.5 m/s | `BladeThrowController.cs` |
| Kiai Palm speed | 2 m/s | `KiaiPalmController.cs` |
| Chain Hook aim, yank | 20 degrees, 1.5 m/s | `ChainHookController.cs` |
| Charged Slash wave | 1 m half-width, 0.4 s | `ChargedSlashController.cs` |
| Spirit Blade orbit, lap, damage | 1.5 m, 1.2 s, 40% | `SpiritBladeController.cs` |
