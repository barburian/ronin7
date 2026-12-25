# N12 Talk: Daily Fracture modifications

Checked 2026-12-25 against the code. Not run in the game. Nothing here is decided.

## 1. In the game today

**Daily Fracture** is a button on the Shrine's HEAT tab, which appears after your first win (`MetaShopPanelFactory.cs:90-106`).

| Part | Today |
|---|---|
| Map | From today's date (UTC): the same on every device (`Heat.cs:51-56`) |
| Difficulty | Always Normal |
| Pressure ranks | Always 1 each of the first four below, so Echoes x1.4 |
| Weapon | Your last pick; no weapon screen |
| Your upgrades and relics | Still apply |
| Attempts | No limit found; nothing records that today was played |
| Score | None: no daily result, no comparison |
| Saved run | Button is off while a run is saved |

**Fracture Pressure** (the "Heat ranks", chosen by you for normal runs). Each rank adds +10% Echoes; all 14 ranks give x2.4.

| Rank | What one step does | Max steps | In the daily |
|---|---|---|---|
| Sharpened Program | Enemy damage +15% | 3 | 1 |
| Hardened Shells | Enemy health +15% | 3 | 1 |
| Quick Telegraph | Enemy warnings 10% shorter, never under 0.6 s | 2 | 1 |
| Swarm Protocol | One more enemy per combat room (same number at once) | 2 | 1 |
| Rusted Forge | Forge heals 30% of missing health instead of 60% | 1 | 0 |
| No Second Chances | No revives | 1 | 0 |
| Unforgiving Guard | A parry that is not perfect lets 30% through | 1 | 0 |
| Escorted Bosses | Bosses that call helpers call one more | 1 | 0 |

## 2. What we already have in mind
- **You** want to talk about the daily's modifications; the Heat ranks belong in this talk (Beta-Plan N12, task brief).
- Roguelike-Design A12.9: the fixed set of four is as designed. R13: the daily ignores your difficulty, for a shared map.
- Roadmap final soak: 10 runs with pressure and the daily seed (not recorded as done in what we read).
- Demo: no Daily Fracture (Beta-Plan N3-3).
- The run log does not say which runs were dailies or which ranks were on, so we have **no usage data**.

## 3. Problems found
1. **"One run a day" is not true** (`InfoText.cs:357`): the button only checks for a saved run (`MetaShopPanel.cs:167-171`); no date is stored. You can replay it, each time for Echoes.
2. **"Same rooms for everyone" is only half a fair race:** the map matches, but weapon, relics and Shrine upgrades differ (`RunState.cs:231-240`).
3. **Every day has the same four modifications** (`Heat.cs:47`). Only the map changes, so it can feel like any run with pressure on.
4. **Hidden behind a tab:** a player who has not won never sees it (`MetaShopPanelFactory.cs:90-108`).
5. **No Second Chances says "Nothing can revive you" but Unbroken still seems to** (`UnbrokenWard.cs:68-75`, no rank check). Read from code, not tried. Same as N9 problem 3.

## 4. Questions for you (our suggestions, not decisions)
1. Should the modifications change from day to day?
   a) pick 4 ranks by the date (**our pick**, small change) · b) add new daily-only twists ("only Epic boons", "glass day") · c) keep the fixed set
2. Attempts?
   a) unlimited, but Echoes only once a day (**our pick**) · b) truly one try · c) unlimited, change the text
3. Fairness: should the daily use a set loadout?
   a) set weapon by date, no relics, no upgrades (**our pick**, if there is ever a score) · b) keep your own gear
4. A daily result to chase?
   a) your own best time or fewest hits for today (**our pick**) · b) online leaderboard (needs the store) · c) none
5. Unlock?
   a) after the first win, as now (**our pick**) · b) from the start
6. Are the pressure ranks themselves right?
   a) keep, judge after a few played runs (**our pick**) · b) drop or merge some (tell us which)
