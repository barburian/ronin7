# P13-18 Tempo: old and new numbers

Generated from the `RL_*.asset` files (old = commit `a0326b1c`), for one ordinary swing with windup x1, before Heat, difficulty and affixes. Seconds and m/s, `old > new`.

- **Active** ends 0.2 s after the hit lands (`MeleeAttacker.StrikeHold`); it used to stand still for the last 0.65 x Active. The data field `activeTime` is unchanged, so the hit time (0.35 x Active), the parry window and the telegraph are too. The hit is decided once, when the strike lands, and nothing can land or be parried after it.
- **Ranged strikes** are not cut: their shot leaves at the end of Active.
- **Recover is unchanged**, so the Recovery weakness window is as long as before (tolerance 0). The time from the hit to the end of Recover is shorter by the cut, because the hold before Recover was never part of that window.
- **CounterHit** (Grave Guardian, Maelgorn P2) counted Active as open. Its window runs on into Recover for the time that was cut, so it keeps its length.
- **Combos and chains:** the time saved on every strike but the last is added to the cooldown after the last one, so a cycle never loses more than one cut. No cycle shrinks by more than 15%, so no `attackCooldown` changed.
- **Walk speed** +35%, rounded to 0.05, capped at 2.8. Not changed: the two drones, and the bodies out of the draw (Juggernaut, HumanoidAutomaton, CoilGanger). A Swift elite is capped at 3.2 (was up to 2.97).
- **Old-legs bodies** (Voll, Kerrax, Warden, Grave Guardian): `strideLength` 0.65 > 0.88, which keeps the old step rate.
- Cycle = telegraph + Active + the longer of Recover and cooldown, enemy in range. Feints use the mean telegraph.

| Enemy | Speed | Telegraph | Active | Recover | Cooldown | Hit to end of Recover | Cycle | Attacks/min | Weakness |
|---|---|---|---|---|---|---|---|---|---|
| Aldric | 1.10 > 1.50 | 1.10 | 0.80 > 0.48 | 0.60 > 0.60 | 1.50 > 1.50 | 1.12 > 0.80 | 3.40 > 3.08 (-9%) | 17.6 > 19.5 | Recovery |
| Aldric_P2 | 1.10 > 1.50 | 1.10 | 0.80 > 0.48 | 0.60 > 0.60 | 0.80 > 0.80 | 1.12 > 0.80 | 2.70 > 2.38 (-12%) | 22.2 > 25.2 | Recovery |
| AshScavenger | 2.00 > 2.70 | 0.60 | 0.35 > 0.32 | 0.60 > 0.60 | 0.60 > 0.60 | 0.83 > 0.80 | 1.55 > 1.52 (-2%) | 38.7 > 39.4 | None |
| BannerCommander | 1.20 > 1.60 | 1.00 | 0.70 > 0.44 | 1.00 > 1.00 | 1.60 > 1.60 | 1.46 > 1.20 | 3.30 > 3.04 (-8%) | 18.2 > 19.7 | Recovery |
| BoneCaller | 1.20 > 1.60 | 1.00 | 0.70 > 0.44 | 1.00 > 1.00 | 1.50 > 1.50 | 1.46 > 1.20 | 3.20 > 2.94 (-8%) | 18.8 > 20.4 | Recovery |
| Broker | 1.10 > 1.50 | 1.25 | 0.80 > 0.80 | 0.60 > 0.60 | 1.50 > 1.50 | 0.60 > 0.60 | 3.55 > 3.55 (0%) | 16.9 > 16.9 | Reflect |
| Broker_P2 | 1.40 > 1.90 | 1.00 | 0.80 > 0.48 | 0.60 > 0.60 | 1.00 > 1.00 | 1.12 > 0.80 | 2.80 > 2.48 (-11%) | 21.4 > 24.2 | Recovery |
| ChainMarshal | 1.60 > 2.15 | 0.90 | 0.60 > 0.41 | 1.00 > 1.00 | 1.10 > 1.10 | 1.39 > 1.20 | 2.60 > 2.41 (-7%) | 23.1 > 24.9 | Alternating |
| CoilGanger | 1.50 > 1.50 | 1.00 | 0.80 > 0.48 | 0.60 > 0.60 | 0.90 > 0.90 | 1.12 > 0.80 | 2.70 > 2.38 (-12%) | 22.2 > 25.2 | Recovery |
| Collector | 2.00 > 2.70 | 0.80 | 0.60 > 0.41 | 0.80 > 0.80 | 1.00 > 1.00 | 1.19 > 1.00 | 2.40 > 2.21 (-8%) | 25.0 > 27.1 | Recovery |
| Diver | 1.80 > 2.45 | 0.90 | 0.60 > 0.41 | 1.00 > 1.00 | 1.20 > 1.20 | 1.39 > 1.20 | 2.70 > 2.51 (-7%) | 22.2 > 23.9 | Blink |
| DominionTrooper | 1.50 > 2.00 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.90 > 0.90 | 1.12 > 0.80 | 2.50 > 2.18 (-13%) | 24.0 > 27.5 | None |
| DreamGhost | 1.40 > 1.90 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 1.00 > 1.00 | 1.12 > 0.80 | 2.60 > 2.28 (-12%) | 23.1 > 26.3 | Blink |
| Duelist | 1.90 > 2.55 | 0.65 | 0.60 > 0.41 | 0.70 > 0.70 | 0.90 > 0.90 | 1.09 > 0.90 | 2.15 > 1.96 (-9%) | 27.9 > 30.6 | Recovery |
| Edition | 1.50 > 2.00 | 0.65 | 0.80 > 0.48 | 0.60 > 0.60 | 0.80 > 0.80 | 1.12 > 0.80 | 2.25 > 1.93 (-14%) | 26.7 > 31.1 | Recovery |
| Edition_P2 | 1.50 > 2.00 | 0.55 | 0.80 > 0.48 | 0.60 > 0.60 | 0.80 > 0.80 | 1.12 > 0.80 | 2.15 > 1.83 (-15%) | 27.9 > 32.8 | ParryGate |
| GlassKnight | 1.60 > 2.15 | 0.90 | 0.60 > 0.41 | 1.00 > 1.00 | 1.20 > 1.20 | 1.39 > 1.20 | 2.70 > 2.51 (-7%) | 22.2 > 23.9 | Recovery |
| GraveGuardian | 1.30 > 1.75 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.85 > 0.85 | 1.12 > 0.80 | 2.45 > 2.13 (-13%) | 24.5 > 28.2 | CounterHit |
| HumanoidAutomaton | 1.00 > 1.00 | 1.20 | 0.80 > 0.48 | 0.60 > 0.60 | 1.10 > 1.10 | 1.12 > 0.80 | 3.10 > 2.78 (-10%) | 19.4 > 21.6 | Backstab |
| HunterDrone | 1.30 > 1.30 | 0.80 | 0.80 > 0.80 | 0.60 > 0.60 | 1.00 > 1.00 | 0.60 > 0.60 | 2.60 > 2.60 (0%) | 23.1 > 23.1 | Reflect |
| IronWarden | 1.60 > 2.15 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.70 > 0.70 | 1.12 > 0.80 | 2.30 > 1.98 (-14%) | 26.1 > 30.3 | ParryGate |
| Juggernaut | 0.80 > 0.80 | 1.20 | 0.80 > 0.48 | 0.90 > 0.90 | 1.30 > 1.30 | 1.42 > 1.10 | 3.30 > 2.98 (-10%) | 18.2 > 20.1 | Backstab |
| Kaelen | 1.50 > 2.00 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.90 > 0.90 | 1.12 > 0.80 | 2.50 > 2.18 (-13%) | 24.0 > 27.5 | Recovery |
| Kaelen_P2 | 1.50 > 2.00 | 0.65 | 0.80 > 0.48 | 0.60 > 0.60 | 0.90 > 0.90 | 1.12 > 0.80 | 2.35 > 2.03 (-14%) | 25.5 > 29.6 | Recovery |
| Kerrax | 1.00 > 1.35 | 1.00 | 0.80 > 0.48 | 0.60 > 0.60 | 1.00 > 1.00 | 1.12 > 0.80 | 2.80 > 2.48 (-11%) | 21.4 > 24.2 | Recovery |
| Kerrax_P2 | 1.30 > 1.75 | 0.75 | 0.80 > 0.48 | 0.60 > 0.60 | 0.70 > 0.70 | 1.12 > 0.80 | 2.25 > 1.93 (-14%) | 26.7 > 31.1 | Recovery |
| Leaper | 2.20 > 2.80 | 0.55 | 0.60 > 0.41 | 0.90 > 0.90 | 1.00 > 1.00 | 1.29 > 1.10 | 2.15 > 1.96 (-9%) | 27.9 > 30.6 | Recovery |
| Maelgorn | 1.32 > 1.80 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.85 > 0.85 | 1.12 > 0.80 | 2.45 > 2.13 (-13%) | 24.5 > 28.2 | HeavyBreak |
| Maelgorn_P2 | 1.34 > 1.80 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.80 > 0.80 | 1.12 > 0.80 | 2.40 > 2.08 (-13%) | 25.0 > 28.8 | CounterHit |
| Maelgorn_P3 | 1.36 > 1.85 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.75 > 0.75 | 1.12 > 0.80 | 2.35 > 2.03 (-14%) | 25.5 > 29.6 | ParryGate |
| ProgramGrunt | 1.40 > 1.90 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.80 > 0.80 | 1.12 > 0.80 | 2.40 > 2.08 (-13%) | 25.0 > 28.8 | Alternating |
| RedactionConstruct | 1.30 > 1.75 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 1.00 > 1.00 | 1.12 > 0.80 | 2.60 > 2.28 (-12%) | 23.1 > 26.3 | PostureOnly |
| RustJackal | 2.20 > 2.80 | 0.90 | 0.60 > 0.41 | 0.90 > 0.90 | 0.90 > 0.90 | 1.29 > 1.10 | 2.40 > 2.21 (-8%) | 25.0 > 27.1 | Recovery |
| Sapper | 1.40 > 1.90 | 1.00 | 0.50 > 0.50 | 1.00 > 1.00 | 1.80 > 1.80 | 1.00 > 1.00 | 3.30 > 3.30 (0%) | 18.2 > 18.2 | Reflect |
| ScanDrone | 1.40 > 1.40 | 0.80 | 0.80 > 0.80 | 0.60 > 0.60 | 0.90 > 0.90 | 0.60 > 0.60 | 2.50 > 2.50 (0%) | 24.0 > 24.0 | Linchpin |
| Sever | 1.70 > 2.30 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.75 > 0.75 | 1.12 > 0.80 | 2.35 > 2.03 (-14%) | 25.5 > 29.6 | Alternating |
| Sever_P2 | 1.70 > 2.30 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.75 > 0.75 | 1.12 > 0.80 | 2.35 > 2.03 (-14%) | 25.5 > 29.6 | Blink |
| SlagHauler | 1.30 > 1.75 | 1.00 | 0.70 > 0.44 | 1.10 > 1.10 | 1.30 > 1.30 | 1.56 > 1.30 | 3.00 > 2.75 (-8%) | 20.0 > 21.9 | Recovery |
| StanceMonk | 1.60 > 2.15 | 0.80 | 0.60 > 0.41 | 0.80 > 0.80 | 1.00 > 1.00 | 1.19 > 1.00 | 2.40 > 2.21 (-8%) | 25.0 > 27.1 | Recovery |
| VaneWraith | 1.50 > 2.00 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.85 > 0.85 | 1.12 > 0.80 | 2.45 > 2.13 (-13%) | 24.5 > 28.2 | Alternating |
| VaneWraith_P2 | 1.50 > 2.00 | 0.80 | 0.80 > 0.48 | 0.60 > 0.60 | 0.85 > 0.85 | 1.12 > 0.80 | 2.45 > 2.13 (-13%) | 24.5 > 28.2 | Blink |
| Warden | 0.90 > 1.20 | 1.00 | 0.80 > 0.48 | 0.60 > 0.60 | 1.10 > 1.10 | 1.12 > 0.80 | 2.90 > 2.58 (-11%) | 20.7 > 23.3 | Backstab |
| Warden_P2 | 0.90 > 1.20 | 1.00 | 0.80 > 0.48 | 0.60 > 0.60 | 1.10 > 1.10 | 1.12 > 0.80 | 2.90 > 2.58 (-11%) | 20.7 > 23.3 | Backstab |

## Measured live (editor, 180 simulated seconds, 10 enemies in two waves of 5)

Foot slide of the planted foot, as a share of the distance walked:

| Body | Old | New |
|---|---|---|
| Stance Monk | 2% at 1.60 m/s | 2% at 2.15 m/s |
| Program Grunt | 2% at 1.40 | 3% at 1.90 |
| Ash Scavenger | 1% at 2.00 | 2% at 2.70 |
| Rust Jackal | 4% at 2.20 | 5% at 2.80 |
| Banner Commander (Voll, old legs) | 74% at 1.20, 88 cm/s, 2.0 steps/s | 48% at 1.60, 77 cm/s, 2.0 steps/s. **Fixed 2026-12-23 (`d3826deb`): under 10%, same for Kerrax (calculated, unit-tested)** |

Kerrax charges instead of walking in the probe, so his stride was not measured. The Warden and the Grave Guardian stand on a base that does not step.

RunArena, new walk speed in both runs, long hold against 0.2 s hold: hits on the player 172 > 186 (+8%). A hit in Recover, early or 0.42 s in, does x2.0 (Kaelen x2.5) in both runs. No errors, no push on the rig. Training: 184 hits, no errors.
