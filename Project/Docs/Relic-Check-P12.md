# Phase 12 relic check (P12-04)

2026-12-23, editor play mode, scratch save folder. Seed 2026, sectors Tide and Obsidian Throne, Katana. Every row was measured without and with the relic.
Hits were real blade swings (the sword moved through the enemy), parries were real blade contacts against a live attack, room changes and resumes were real scene loads.
Headset feel is not checked.

| # | Relic | Expected | Without | With | Would a player notice? | Result |
|---|---|---|---|---|---|---|
| 1 | Rice Bowl | +8% max HP on room entry | 50 -> 50 / 100 | 50 -> 60.4 / 130 (with Rust Heart) | Yes, on the HP bar | PASS |
| 2 | Paper Ward | first hit per room deals 0 | -7.5, -7.5 | 0, -7.5; again 0 in the next load | Yes, a whole hit gone (haptic only, no sound) | PASS |
| 3 | Rust Heart | +30 max HP, Shop +20% | 100 HP; MEND 40, Common 30 | 130 HP; MEND 48, Common 36 | Yes | PASS |
| 4 | Red Thread | parry heals 5 below 30% HP | 20 -> 20 | 20 -> 25; at 30 no heal | Yes when low, small steps | PASS |
| 5 | Temple Bell | perfect parry staggers others within 3 m | 2 m: no | 2 m: Stagger; 4 m: no | Yes, very visible | PASS |
| 6 | Polished Tsuba (measured at +0.02 s; **+0.04 s since 2026-12-23**, unit-tested only) | perfect window 0.12 -> 0.14 s | parry at 0.121 s: normal, 4 of 4 | PERFECT, 4 of 4 | Hardly: about 1.5 frames at 72 Hz, it only shows as more perfect parries over a run | PASS |
| 7 | Duelist's Ribbon | next hit within 2 s +40% | 4.0 | 5.6; second hit and after 2.2 s: no bonus | Yes in numbers, no cue on the hit | PASS |
| 8 | Third Stroke | 3 perfect parries, next hit x3 posture | boss posture +89 of 105, no break | posture break | Yes on elites and bosses. No on small enemies: one normal hit already breaks a Rust Jackal | PASS |
| 9 | First Blood | first hit +50% | 20 | 30; second hit 20 | Yes, a hit less on small enemies | PASS |
| 10 | Headsman's Cord | under 15% HP dies, not bosses | left at 10%, alive | plain and elite: dead; boss left at 7 of 300: alive | Yes | PASS |
| 11 | Storm Nail | 1 Static Edge at start | 0 stacks; 8 hits 172 damage | 1 stack; 8 hits 220 | Yes, lightning every 4th hit | PASS |
| 12 | Leech Fang | 1 Serrated Edge at start | 0 stacks; 8 hits 172 damage | 1 stack; 8 hits 198 | Yes, bleed ticks | PASS |
| 13 | Giant's Knuckle | +25% on elites and bosses | boss 40, elite 9.2 | boss 50, elite 11.5; plain enemy unchanged | Somewhat: shorter boss fights, no cue | PASS |
| 14 | Crowd Drum | +12% per other enemy, max 32% | 20 | 3 alive 24.8, 2 alive 22.4 | Somewhat. Was 8% (23.2 and 21.6), see below | PASS |
| 15 | Quicksilver Vial | cooldowns -15% | Kiai Palm 8.00 s | 6.80 s | Yes with active skills | PASS |
| 16 | Echoing Scroll | 25% of casts are free | 0 of 40 | 14 of 40 | Yes | PASS |
| 17 | Spirit Lantern | a kill takes 1.5 s off | 0 s | 1.50 s | Yes with active skills | PASS |
| 18 | Loaded Dice | +1 reroll per sector | 0 at start, 0 later | 1 at start, 3 by the third sector | Yes | PASS |
| 19 | Merchant's Seal | Shop -25% | MEND 40, Common 30 | 30, 22 | Yes | PASS |
| 20 | Echo Jar | +20% Echoes | win 320, loss at depth 14: 144 | 384, 173 | Yes, on the summary | PASS |

## Number changed
- Crowd Drum: 8% -> **12%** per enemy. At most 4 enemies are ever alive at once, so 8% stopped at 24% and the promised 32% could not happen.

## Edge cases
- Resume after Save & Quit: loadout, max HP, rerolls and start boons were the same, nothing was granted twice, and the run kept its relics after the Shrine pick was emptied.
- Two relics on one hit: Duelist's Ribbon + First Blood = 2.1, held at x2.0 (4.0 -> 8.0). Crowd Drum + First Blood multiply (20 -> 32.4 at the old 8%).
- **The 2x cap swallows relics:** with damage boons at 2x, First Blood added nothing (40 and 40). The same goes for Duelist's Ribbon, Giant's Knuckle and Crowd Drum. Third Stroke is posture and is not capped. Quicksilver Vial shares the 40% haste cap, Polished Tsuba the +0.08 s cap, Echo Jar the x1.5 cap.
- Rust Heart + Merchant's Seal: MEND 36, Common 27.
- Training: no relics, 100 max HP, save files unchanged.
- Old saves (the Phase 4 meta.json and run.json, real JsonUtility): both load, no relics, the run resumes at depth 4 with 71 of 120 HP.
- A 4th equip click does nothing.

## Set or called directly, not played
Enemies were moved into reach and frozen between swings, and their HP was set or raised. Combat relics were put on a running run with `RunState.SetRelics` and a real reload of the room. Kiai Palm was armed by code and its shove was a moved hand; for Echoing Scroll the cooldown was reset between casts. Rooms were cleared by code damage, the exit was the arch's own event, and the map walk to elite, boss, shop and the next sectors used `RunState.Advance`. Shop purchases, the Shrine clicks, ABANDON and the win called the button handlers or `EndRun`. The 2x boon cap was set as a number.

## Not checked
- Phase Step with Quicksilver Vial: read from code (the relic is subtracted there), not measured.
- NEEDS A PARRY: only the label width was checked. The Whip is on hold, so the state cannot be reached in play.
- A whole played run with relics, balance over many runs, and everything in the headset.
