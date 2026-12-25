# N11 Talk: achievements

Checked 2026-12-25 against the code. Not run in the game. Nothing here is decided.

## 1. In the game today: 24 achievements
Badges only, no reward. The board opens from the main menu (not from the pause menu). Training and editor play do not count. Progress is saved with your permanent save. Source: `Core/Roguelike/Achievements.cs`, `Flow/Roguelike/AchievementTracker.cs`.

| Group | Name | Condition | Count |
|---|---|---|---|
| PROGRESS | FIRST STEPS | Clear your first room | 1 |
| PROGRESS | BOSS DOWN | Beat your first boss | 1 |
| PROGRESS | FRACTURE CLOSED | Win a run | 1 |
| PROGRESS | FIVE TIMES OVER | Win 5 runs | 5 |
| PROGRESS | THE INTENDED FIGHT | Win a run on Normal or Hard | 1 |
| PROGRESS | HARD WAY HOME | Win a run on Hard | 1 |
| SKILL | PERFECT TEN | 10 perfect parries in one run | 10 |
| SKILL | UNTOUCHED | Clear a fight room without being hit | 1 |
| SKILL | FLAWLESS DUEL | Beat a boss without being hit | 1 |
| SKILL | THREE SCRATCHES | Win a run with 3 hits or fewer | 1 |
| SKILL | RETURN TO SENDER | Hit 25 shots back | 25 |
| SKILL | TASTE OF YOUR OWN | Kill a shooter with its own shot | 1 |
| WEAPONS | WAY OF THE KATANA | Win a run with the Katana | 1 |
| WEAPONS | TWO HEAVENS | Win a run with the Double Katana | 1 |
| WEAPONS | REACH AND WALL | Win a run with the Polearm + Shield | 1 |
| WEAPONS | FULL REPERTOIRE | Use every active skill once | 6 |
| WORLD | CARTOGRAPHER | Visit all 9 sectors | 9 |
| WORLD | NINE HEADS | Beat all 9 bosses | 9 |
| WORLD | ELITE HUNTER | Beat all 5 elite types | 5 |
| WORLD | GIFTS OF THE FRACTURE | Open 10 treasures | 10 |
| COLLECTION | KEEPSAKE | Buy a relic | 1 |
| COLLECTION | FULLY LADEN | Fill all 3 relic slots | 3 |
| COLLECTION | ARMORY COMPLETE | Own every weapon on sale | 2 |
| COLLECTION | FIVE HUNDRED | Defeat 500 enemies | 500 |

"Every active skill" = the 6 skills of Katana, Double Katana and Polearm + Shield (the Whip is on hold). Elite types: Armored, Swift, Unflinching, Vampiric, Volatile.

## 2. What we already have in mind
- Idea: one achievement for a full encyclopedia (Beta-Plan N11, builds on N8).
- Beta-Plan D1: rewards? Default: no, badge only (Echo rewards would change the balance).
- Beta-Plan D2: connect to Meta or Steam achievements? Default: later, needs the store app and an extra package.
- Demo: no achievements (your decision, Beta-Plan N3-3).

## 3. Problems found
1. **Double Elite rooms do not count** for First Steps, Untouched or Elite Hunter: only Combat, Elite and Boss rooms are accepted (`AchievementTracker.cs:61`), and Double Elite is its own kind. Read from code, not tried.
2. **Three Scratches can be won on Easy** (`AchievementTracker.cs:82` has no difficulty check), while the Whip unlock, which uses the same "3 hits" number, counts Normal and up only (`Achievements.cs:78-84`). May be on purpose; the text does not say.
3. **First Win, Five Times Over and Way of the Katana count Easy wins**; Easy is the default for new players. Probably fine, but "Five Times Over" is then easy.
4. **The Echo/relic goals:** Fully Laden only needs relics equipped, not used in a run (`Achievements.cs`, progress = equipped count).
5. **No hidden or long-term goal** beyond Defeat 500 and Win 5 (opinion, not a fault).

## 4. Questions for you (our suggestions, not decisions)
1. Rewards?
   a) badges only (**our pick**) · b) a looks reward (e.g. a blade colour) · c) Echoes
2. Add the encyclopedia achievement once N8 is in?
   a) one, "full encyclopedia" (**our pick**) · b) several, per page · c) none
3. Should some need Normal or harder?
   a) only Three Scratches, and say so on it (**our pick**) · b) all win goals · c) none
4. Double Elite rooms?
   a) count them as elite rooms (**our pick**) · b) leave
5. Meta / Steam achievements?
   a) with the store release (**our pick**) · b) now · c) never
6. What is missing for you? New goals could be: Daily Fracture won, high Fracture Pressure win, each boss on Hard.
   a) add the two or three you like (**our pick**) · b) keep 24
