# N10 Talk: relics

Checked 2026-12-25 against the code. Not run in the game. Nothing here is decided.

## 1. In the game today: 20 relics
Bought once with Echoes at the Shrine (RELICS tab), kept for good. Up to 3 equipped; they are locked in when a run starts. No relic is found inside a run.

| Relic | What it does | Echoes | Needs a parry |
|---|---|---|---|
| Rice Bowl | Heal 8% of your max HP on entering a room. | 150 |  |
| Paper Ward | The first enemy hit in each room deals no damage. | 300 |  |
| Rust Heart | +30 max HP, but Shop prices are 20% higher. | 150 |  |
| Red Thread | Below 30% HP, every parry heals 5 HP. | 200 | yes |
| Temple Bell | A perfect parry staggers other enemies within 3 m. | 300 | yes |
| Polished Tsuba | The perfect-parry window is 0.04 s longer. | 150 | yes |
| Duelist's Ribbon | After a parry, your next weapon hit within 2 s deals +40% damage. | 200 | yes |
| Third Stroke | After 3 perfect parries in a row, your next weapon hit deals 3 times the posture damage. | 200 | yes |
| First Blood | Your first weapon hit on each enemy deals +50% damage. | 200 |  |
| Headsman's Cord | A hit that leaves an enemy under 15% HP kills it. Not bosses. | 250 |  |
| Storm Nail | Start every run with 1 Static Edge. | 150 |  |
| Leech Fang | Start every run with 1 Serrated Edge. | 150 |  |
| Giant's Knuckle | Weapon hits deal +25% damage to elites and bosses. | 250 |  |
| Crowd Drum | Weapon hits deal +12% damage per living enemy after the first, up to +32%. | 200 |  |
| Quicksilver Vial | Skill and ability cooldowns are 15% shorter. Not Phase Step. | 200 |  |
| Echoing Scroll | 25% chance that a skill does not go on cooldown. | 200 |  |
| Spirit Lantern | Each kill takes 1.5 s off your skill cooldowns. | 200 |  |
| Loaded Dice | +1 reroll at the start of each sector. | 150 |  |
| Merchant's Seal | Shop prices are 25% lower. | 150 |  |
| Echo Jar | +20% Echoes at the end of a run. | 100 |  |

All 20 together cost 3850 Echoes. A win pays 320, a lost run 60 to 144, before bonuses.

**Limits** (Relic-Check-P12, "Edge cases"): damage relics share the x2 limit with damage boons; skill cooldown cuts stop at 40%; the parry window gain stops at +0.08 s; bonus Echoes stop at x1.5.

## 2. What we already have in mind
- Beta-Plan F12 (from your video): all three slots empty with over 1,000 Echoes banked; check the Shrine explains relics. The wrong Shard sign on prices is fixed (`MetaShopPanel.cs:237` says ECHOES). Whether the explanation is enough: not re-checked.
- Playtest-v0.18.1 open questions: is any relic an automatic pick or never worth a slot? Is 3 slots right? Damage relics add nothing at the x2 limit: fine, or outside it?
- Relic-Check-P12: all 20 worked. Polished Tsuba is "hardly" noticeable, Giant's Knuckle and Crowd Drum only "somewhat"; Duelist's Ribbon and Giant's Knuckle give no cue on the hit. (Tsuba was doubled to +0.04 s afterwards.)
- **Run data: none.** The run log (`playtests/20261225-212512/runlog.jsonl`) does not record relics, so we do not know what you equip.

## 3. Problems found
1. **Paper Ward = Lacquered Armor boon**, word for word (`RelicTable.cs:63`, `BoonCatalogBuilder.cs:197`). Together they block two hits per room (`IncomingGuard.cs:26-27`); neither text says so. Paper Ward costs 300, the joint highest price, and the boon is a Common.
2. **Spirit Lantern overlaps the Quickened boon:** each kill takes 1.5 s off cooldowns against the boon's 3 s (`RelicTable.cs:78`, `Quickened.asset`).
3. **Storm Nail and Leech Fang** show up as boons "OWNED 1/3" you never picked (`RunState.cs:173-174`, `BoonOfferPanel.cs:189`). Same fault as N9 problem 1.
4. **The x2 limit swallows** First Blood, Duelist's Ribbon, Giant's Knuckle and Crowd Drum (`PlayerCombatModifiers.cs:31`, `137`); no relic text warns.
5. **Three parry relics go near each other** (guess, a design opinion): Temple Bell staggers on a perfect parry, like the Flow Initiate and Sunder Beat boons.
6. **The run log misses relics**, so this talk has no usage numbers.

## 4. Questions for you (our suggestions, not decisions)
1. Should relics be able to beat the x2 damage limit?
   a) keep the limit, say it on the relic (**our pick**) · b) relics sit outside it · c) leave as is
2. Paper Ward?
   a) give it another effect (**our pick**) · b) keep it, say it stacks with Lacquered Armor · c) make it cheaper
3. Three slots?
   a) keep 3 (**our pick**, until we have data) · b) 2 · c) unlock a 4th late
4. Log equipped relics with each run so we can judge later?
   a) yes (**our pick**) · b) no
5. Relics only from the Shrine, or also found in a run?
   a) Shrine only (**our pick**, less to build) · b) also as a rare Treasure reward
