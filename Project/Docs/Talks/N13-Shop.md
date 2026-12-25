# N13 Talk: shop

Checked 2026-12-25 against the code. Not run in the game. Nothing here is decided. The game has two "shops".

**First question: which one did you mean?** (see section 4, question 1)

## 1. In the game today

### A. Shop room inside a run (pays with Shards, lost when the run ends)
One per sector, always the other choice next to the Forge in the fourth room (`RunMapGenerator.cs:49-54`).

| Item | What | Price | Limit |
|---|---|---|---|
| 3 random boons | Common / Rare / Epic; no skill cards (`RunDirector.cs:1147-1151`) | 30 / 60 / 120 | Each once per visit, no reroll |
| MEND | Heals 25% of max health | 40 | Once per visit, off at full health |
| Relic effects | Rust Heart +20%, Merchant's Seal -25% | | |

Shards per cleared room: fight 10, treasure 15, elite 20, boss 40, each plus the number of rooms behind you (`RunScaling.cs:77-90`). Forge, Shop and Event rooms pay none.

Compare the **Forge**: free; heals 60% of missing health (30% with Rusted Forge) or makes one boon 50% stronger.

### B. The Shrine in the main menu (pays with Echoes, kept)
| Item | What | Price per step | Limit |
|---|---|---|---|
| Starting Health | +10 max HP per step (given as Ironskin) | 40, 60, 80, 100, 120 | 5 |
| Starting Damage | +5% damage per step (given as Keen Edge) | 40, 60, 80, 100, 120 | 5 |
| Starting Boon | Random Common boon at run start | 80, 150, 250 | 3 |
| Reroll Tokens | +1 reroll at run start | 50, 100, 150 | 3 |
| Double Katana | Weapon | 300 + 1 win | once |
| Polearm + Shield | Weapon | 450 + 2 wins | once |
| Whip | COMING SOON; earned by a clean win, not bought | - | - |
| 20 relics | See N10 | 100 to 300 (3850 together) | 3 equipped |
| Fracture Pressure, Daily | Not for sale; see N12 | free | after first win |

Everything together: 6180 Echoes. A win pays 320; a loss 60 plus 6 per room cleared, up to 144 (`RunScaling.cs:95`). That is about 20 wins (our arithmetic, without bonuses).

## 2. What we already have in mind
- **You:** make a talk for "shop stuff" (N13). Both kinds are covered until you say otherwise (Beta-Plan N13).
- User decision recorded as D-12: one Shop per sector.
- D-11 / BUG-33: two separate currencies, after you could not use a Shop because you had spent Echoes at the Shrine.
- Beta-Plan F12: you had over 1,000 Echoes banked and no relic; the Shrine may not explain relics. The wrong Shard sign is fixed.
- Demo: no Shop rooms and no Shrine (Beta-Plan N3-3).
- The run log does not record shop visits or purchases, so **no usage data**.

## 3. Problems found
1. **The first Shop may afford only one Common boon.** If the three rooms before it are normal fights they pay 10 + 11 + 12 = 33 Shards (arithmetic from `RunScaling.cs:77-90`; an elite or treasure room pays more).
2. **MEND is weak next to the Forge** next door: 25% of max for 40 Shards against 60% of missing, free (`RunDirector.cs:126`, `1139-1140`, `RunState.cs:488`). At half health that is 25 HP against 30 per 100. Opinion on the balance.
3. **Choosing Shop means giving up the Forge's boon upgrade** too, so the Shop needs a strong reason (opinion).
4. **Shrine upgrades show up as boons "OWNED 5/8"** (`RunDirector.cs:393-399`, `BoonOfferPanel.cs:189`), and the Shop can still sell you more of the same. See N9.
5. **Two things are called Shrine:** the menu shop and the in-run event "Kethel-7 Shrine" (`ForgottenShrine.asset:15`).
6. **Little to buy once you own things:** the upgrades and two weapons cost 2330; after that only relics remain.

## 4. Questions for you (our suggestions, not decisions)
1. Which shop did you want to talk about?
   a) both (**our pick**) · b) only the Shop room in a run · c) only the Shrine
2. Shop room prices?
   a) more Shards per fight, so two buys are normal (**our pick**) · b) lower prices · c) keep
3. What should the Shop room sell besides boons and MEND?
   a) rerolls and one skill card (**our pick**) · b) relics for one run only · c) nothing more
4. MEND in the Shop?
   a) heal more, e.g. 40% (**our pick**) · b) cheaper · c) keep
5. Shrine upgrades: keep giving them as boons?
   a) keep, but label them "from the Shrine" (**our pick**) · b) make them plain stats, not boons
6. Something for the late game?
   a) looks (blade colours) for Echoes (**our pick**) · b) more weapons · c) nothing
