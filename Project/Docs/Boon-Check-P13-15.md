# Boon check (P13-15, 2026-12-22)

Every boon in the catalog, with and without it. **No boon in the offer pool did nothing.** Mirror and Zanshin worked but were too weak to notice; both are stronger now. The other cause was card text that never named the button.

**How it was measured:** play mode in `Training` in the editor, real rig components, real katana hitbox against a real `Stance_Monk`. Buttons were simulated controller input. Parry rows are real enemy attacks met by the real blade. No headset was used, so how each one *feels* is still to be checked.

"Live" = measured this way. "Partly live" and "Not measured live" say what is missing.

| Boon | Expected | Without | With | Verdict | Source |
|---|---|---|---|---|---|
| Keen Edge | more blade damage | hit 30.7 | 32.2 | worked, small per stack | live |
| Whetstone | more blade damage | hit 30.7 | 33.1 | worked | live |
| Glass Edge | +35% damage, -25 max HP | 30.7 / 100 HP | 41.4 / 75 HP | worked | live |
| Heavy Hand | +25% posture damage | 27.6 | 34.5 | worked | live |
| Drovis Bounty | +25% precision hits | head 38.3 | 46 | worked | live |
| Guillotine | triple break bonus | 12 | 36 | worked | live |
| Last Stand | below 30% HP: +35% damage, -15% taken | 30.7 / 10 taken | 41.4 / 8.5 taken | worked | live |
| Serrated Edge | bleed | total 61.3 | 70.5 | worked | live |
| Open Veins | +20% on bleeding enemies | 70.5 | 76.7 | worked | live |
| Exsanguinate | heal 6 on a bleeding kill | 0 | +6 HP | worked | live |
| Bloodletter | heal on kill | 0 | +3 HP | worked | live |
| Coil Tithe | heal 8 on kill; Forge cannot mend | 0 | +8 HP | worked | heal live; Forge half **not measured live** |
| Crimson Tide | double bleed at combo 3+ | total 286 | 336 | worked | live |
| Reversal | reversed swing keeps the combo | combo 1 | 4 | worked | live |
| Follow Through | bigger combo bonus | x1.6 | x1.92 | worked | live |
| Momentum Keeper | combo window +0.4 s | 0.96 s | 1.36 s | worked | live |
| Whirlwind | +30% to both enemies | 40 / 46 | 52 / 59.8 | worked | live |
| Static Edge | 12 lightning every 4th hit | 0 | +12 to two enemies | worked | live |
| Conductor | one more jump | third enemy 0 | +12 | worked | live |
| Thunderclap | shock on a blade clash | 0 | 20 damage | worked | **partly live**: the clash event was sent by hand |
| Ironskin | more max HP | 100 | 110 | worked | live |
| Second Skin | more max HP | 100 | 115 | worked | live |
| Lacquered Armor | -8% damage taken | 20 taken | 18.4 | worked, small per stack | live |
| Hollow Oath | Epics twice as likely, -20% max HP | 100 | 80 | worked | HP live; Epic odds **not measured live** |
| Second Wind | survive a killing blow | died | saved at 30 HP | worked | live |
| Flow Initiate | +3% parry flow | x1.08 | x1.11 | worked, small per stack | live |
| Sunder Beat | +8% parry flow | x1.08 | x1.16 | worked | live |
| Reckless Flow | +12% parry flow | x1.08 | x1.20 | worked | live; the streak break on an imperfect parry **not measured live** |
| Long Stagger | +20% stagger | 1.20 s | 1.44 s | worked | live |
| Counterweight | heal 4 on a perfect parry | 50 HP | 54 HP | worked | live |
| Iron Dojo Wall | longer perfect window | late parry: not perfect | same parry: perfect | worked | live |
| Riposte | next hit +75% | 33.1 | 62.3 | worked | live |
| Thunder Riposte | riposte arcs for half | other enemy 0 | 35.4 | worked | live |
| Quick Draw | first hit after a fast draw x2.5 | 35.7, then 35.6 | 76.8, then 30.7 | worked | live (scripted hand at 6 m/s) |
| Overclock | faster charge, heal per hit | 4 hits to fire | 3 hits, +1 HP per hit | worked | live |
| Shadow Twin | ghost +10 s | 14.8 s | 24.8 s | worked | live |
| Quickened | -12% cooldowns | next Mirror 30.0 s after the summon | 26.3 s | worked, small per stack | live |
| Afterimage, Ghost Step | extra Phase Step charge / parry | - | - | out of the offer pool | **not measured live** |

## Epic (purple) cards

| Card | Trigger | Without | With | Can the player see it? |
|---|---|---|---|---|
| Weakpoint Sight | Hold X | head hit 38.3 | 61.3 | yes: markers on enemies |
| Overdrive | Hold A | time 1, x1 | time 0.35, x1.5 after about 5 hits | yes: slow motion, magenta ring |
| Unbroken | Automatic | died | saved at 1 HP | yes: shell around the player |
| Mirror | Hold B (left-handed: Hold Y) | - | see below | was too weak; now yes |
| Zanshin | Perfect parry | see below | see below | was too easy to miss; now yes |
| Phase Step | Tap B | - | - | kept out of the offer pool (`WeaponId.AbilityOffered`); not measured live |

## Mirror and Zanshin, old and new

| | Old | New |
|---|---|---|
| Mirror, first hit (enemy 6 m away) | 2.6 s | 0.54 s |
| Mirror, damage in 15 s (one still enemy) | 72 | 210 |
| Mirror settings | 8 damage every 1.4 s, walks 1.4 m/s | 14 damage every 1.0 s, moves 3.5 m/s |
| Mirror look | plain capsule | straw-hat swordsman, sword chops on each hit, ring and wisps when it appears and leaves, sparks per hit |
| Zanshin slow motion | time x0.4 for 0.6 s (0.596 s measured) | time x0.3 for 1.5 s (1.498 s measured) |
| Zanshin cue | wrist text and chime | also a blue burst at the parry and a buzz in both hands |

Without Zanshin a parry slows time for about 0.15 s. Durations (15 s), cooldowns (30 s and 5 s), the parry window and the telegraphs are unchanged.

## Skill cards (Charged Slash, Blade Throw, Kiai Palm, Spirit Blade, Chain Hook, Shield Bash Wave, Rapid Lash, Element Imbue)

**Not measured live here.** The check only proved that each card gives its skill to the player; the gestures were not performed.

## Left-handed fix

Left-handed, B both opened the skill panel and summoned the Mirror ghost (confirmed live). Mirror is now Hold Y when left-handed: Hold B opens only the panel, Hold Y only summons, and switching back restores Hold B (all three confirmed live). Phase Step (Tap B) has the same clash, but it is not offered.

## Text

Cards use a `{trigger}` token. `SkillText.Trigger(abilityId, leftHanded)` names the button and `SkillText.Resolve(text, abilityId, leftHanded)` fills it in (`Scripts/Core/Roguelike/SkillText.cs`). The skill panel shows the trigger next to each ability. A test fails if an ability or skill card does not name its trigger.
