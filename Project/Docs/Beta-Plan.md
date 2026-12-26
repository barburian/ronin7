# Ronin7 Beta Plan

**Date:** 2026-12-24. **Status:** plan only, nothing built yet. Alpha closed with v0.18.6 (`77f82be0`).
**Target release:** 0.19.0 (Android code 30), the first Beta.
**Sources:** the user's four points; the 0.18.6 headset session (`playtests/20261224-083044`: 12:52 of video, log, run log); the code; open items from the 2026-12-24 night shift.

How sure each finding is: **[C]** seen in the video and the cause found in code. **[V]** seen in the video, cause not checked. **[K]** known from earlier work.

---

## 1. Findings

### The user's points

| # | Point | What the code does today |
|---|---|---|
| U1 | Slow-time boons must slow only the enemies | Two boons slow time: **Overdrive** (0.35x, about 3 s) and **Zanshin** (0.3x, 1.5 s). Both slow the whole game through `TimeScaleArbiter`, so walking, dashing and jumping slow down too. Hands already move in real time. |
| U2 | Each ranged weapon + enemy pair attacks its own way | Patterns belong to the weapon only (`EnemyWeaponBuilder.PatternsFor`). Every shooter walks to 7 m, stands, warns, and fires at the chest. A Scavenger and a Trooper with a bow behave the same. |
| U3 | Each ranged weapon has its own bullet | One shared bullet: a gold ball with an orange trail. Only its size, speed and drop change (`Projectile.Launch`). |
| U4 | Achievements | None exist. The game already announces most events they need (kills, parries, guard breaks, room clears, run end). |

### From the video

| # | Time | Finding | Cause / fix | Sure |
|---|---|---|---|---|
| F1 | 10:04 | A bright pink ball floats at the left hand after picking a skill | The "ghost palm" in `GesturePopup.Awake` never gets a material, and default materials are missing on the headset. Use `VrUiMaterials.SharedUnlit` like the other markers | C |
| F2 | 2:51, 6:16 | Door names cannot be read: "THE NINEFOLD MINES" loses its last line behind the door frame; "ELITE" sits on a pink light strip | Label box is 1.1 m high, but long names wrap to 3 lines (`ArenaGeometryBuilder`, gate label). Grow upward, shrink long names, dark plate behind | C |
| F3 | 5:40, 12:23 | You die, the view turns grey, and about 2 s later you are in the menu. Nothing says what killed you | `RunDirector` knows the killer but `RunSummary` never receives it. Show "Killed by Sever" and hold the moment a little longer | C |
| F4 | 10:04, 11:57 | The skill hint lies over the wrist display, runs out of view and repeats the card's text | `GesturePopup` position is marked as a first guess. Move it, shorten it, hide the wrist text while it shows | C |
| F5 | 4:48, 10:36 | The yellow marks above enemies fill the view when the enemy is close | Limit their size by distance (`Enemy.TickWeakMarks`) | V |
| F6 | 0:30, 6:16, 10:24 | The big yellow lessons ("PARRY FIRST THEN STRIKE") are cut off at the edge of view and hidden behind enemies | Smaller, further away, always inside the view (`WeaknessTeach`) | V |
| F7 | 5:04, 10:38 | Enemies end up in your face; the screen is one head | Find out who closes the gap, you or them, then give regular enemies a small step back | V |
| F8 | 2:52 | The CHECKPOINT panel is almost empty and opens beside the doors you want to look at | Make it small, or fill it with run progress | V |
| F9 | all | Many hits land on the wrong spot: 219 resisted against 100 weak-spot hits in run 3; 70 against 51 in run 2 | Weaknesses are not read well in the fight. Re-measure after F5 and F6 | V |
| F10 | 5:28 | Enemies appear in hot pink, which looks like a broken shader | Use the sector's own colour | V |
| F11 | 12:01, 12:21 | Red floor circles mean "enemy arrives here". Check that no attack uses the same red circle | Check first, then give one of them another colour | V |
| F12 | 5:43 | All three relic slots were empty, with over 1,000 Echoes banked | Check that the Shrine explains relics. Its prices show the Shard sign although they cost Echoes | C (sign) |
| F13 | 0:21 | The menu says RONIN 7 twice | Replace the small one with "BETA 0.19.0" | C |

Good news from the same session: no crashes, no game errors, no freezes in the video, and doors took about a second or less.

### Still open from before

| # | Item | Sure |
|---|---|---|
| K1 | Too many material switches in some fights (limit 50): Maelgorn 52, Rust and Bone Canyon up to 57 to 59 when last measured | K |
| K2 | Bomb looks like a grey striped ball (solved by phase B2) | K |
| K3 | Shooters with a staff walk up close (solved by phase B3) | K |
| K4 | Loose thumbs on Kerrax and the Ronin-7 Edition; the Monk's axe handle pokes through his fist | K |
| K5 | Left-handed play, and the Forge, Treasure, Event and Double Elite rooms, are not fully tested | K |

---

## 2. Phases

Each phase ends the same way: EditMode gate green, a played before/after check, one commit per topic. PlayMode gate and Quest render check at the end of B2, B4 and B7. Shipped scenes are patched, never rebuilt. Old saves must load.

### B0. Quick fixes from the video
- [x] B0-1 Pink ball (F1), plus a test that no player object made in code keeps the default material
- [x] B0-2 Door labels (F2); check all 9 sector names and every room type in a picture
- [x] B0-3 "Killed by ..." on the death screen (F3)
- [x] B0-4 Skill hint position and text (F4)
- [x] B0-5 Yellow marks and lesson texts (F5, F6)
- [x] B0-6 Checkpoint panel (F8), spawn colour (F10), floor circle check (F11: spawn circles are violet now; the brazier's safe ring is still dim orange), Echo sign in the Shrine (F12)
- [x] B0-7 "BETA 0.19.0" in the menu (F13). It shows the real version, so it reads "BETA 0.18.6" until B7 raises it

**Done when:** every item has a before/after picture at Quest settings.

### B1. Slow time only for enemies (U1)
- [x] B1-1 `TimeScaleArbiter` also reports a **player clock**: real time, still stopped by pause, still slowed by the skill panel, not slowed by Overdrive or Zanshin
- [x] B1-2 Walking, running, dashing, jumping, falling, turning, climbing and the player's timers use that clock (about 40 places in `Scripts/Player` and `Scripts/Combat`; enemies and bullets stay as they are)
- [x] B1-3 The short slow-down after a parry follows the same rule. It fires together with Zanshin, so without this the boon would start with a hitch
- [x] B1-4 Boon texts: "Enemies slow down for 1.5 s"
- [x] B1-5 Tests: same walking distance and jump height with and without each boon; pause still stops everything; two slow effects at once

**Why this way:** changing about 40 player places is much smaller than giving every enemy, bullet and hazard its own clock (129 places).
**Watch:** walking at normal speed in a slow world must feel comfortable. Balance: both boons get stronger.
**Done when:** you cover the same distance in 1.5 s with Zanshin on and off, while enemies move at 30 %.

### B2. A bullet for every ranged weapon (U3)
| Weapon | Bullet | Flight | On impact |
|---|---|---|---|
| Bow | Long arrow with feathers | Arc, turns with its path | Sticks for a moment |
| Crossbow | Short, thick steel bolt | Flat and fast, thin straight streak | Hard spark |
| Blaster | Stretched energy bolt; charged shot is a big crackling one | Straight | Small burst |
| Staff | Slow swirling orb with a tail | Curves gently toward you | Ripple |
| Bomb | Round grenade with a blinking fuse | High lob, tumbles | Blast with a ground ring |

- [x] B2-1 The weapon's data names its bullet: mesh, trail, spin, impact, sound
- [x] B2-2 Five models made in code like the new enemy weapons (no paid tools); this also replaces the grey bomb (K2)
- [x] B2-3 Keep one shared rule: a **gold glow means "you can hit it back"**; after a hit-back it takes the player's blue
- [x] B2-4 One shared material for all five, still pooled

**Done when:** you can name the weapon from a picture of the bullet alone, and material switches do not go up.

### B3. Each ranged weapon fights its own way (U2, part 1)
| Weapon | How it attacks | How you beat it |
|---|---|---|
| Bow | Stops, draws, the string glows, one arcing arrow | Step aside or bat it back |
| Crossbow | Thin aiming line locks on, one very fast bolt, then a long reload | Move when the line locks, rush during the reload |
| Blaster | Walks sideways while firing short bursts | Block the rhythm, cut off its path |
| Staff | Plants the staff and sends slow orbs that follow you; no more walking up close (K3) | Cut the orb or break the cast |
| Bomb | Lobs to where you will be, always 1.1 s in the air; a ring shows the blast; explodes on the first thing it touches (user, 2026-12-24) | Bat it back or leave the ring |

- [x] B3-1 Attack data gains: movement while attacking, number and spread of shots, aim (at you, ahead of you, at the floor), distance, reload
- [x] B3-2 The five base styles above
- [x] B3-3 A different warning pose and sound per weapon
- [x] B3-4 Tests for each new aim and spread rule

### B4. Weapon + enemy pairs (U2, part 2)
Three enemies can roll any of four ranged weapons (12 pairs) and four more have a fixed one: **16 pairs**. Since 2026-12-24 two enemies (Scavenger, Trooper): **12 pairs**, the Grunt left the game (B6-9).
The Coil Ganger can also roll them, but no sector uses it, so it is left out (see D8).

| | Bow | Crossbow | Blaster | Staff |
|---|---|---|---|---|
| **Scavenger** (sneaky) | Shoots, then runs to a new spot | Hides behind cover to reload | Wild spray, then retreats | Orb, then backs away |
| **Trooper** (disciplined) | Slow, fully drawn, strong shot | Kneels; two Troopers take turns | Three clean shots, sidestep, repeat | One big orb that holds the lane |
| **Grunt** (machine-like) | Two arrows, left and right of you | Aims ahead of your movement | Fan of three | Ring of small orbs |

| Fixed pair | Attack |
|---|---|
| Warden-Cadre + staff | Slams the staff, orbs rise around him and fire one by one |
| Bone Caller + staff | Bone orbs, and one while raising the dead |
| Sapper + bomb | Two lobs: one at you, one where you would dodge |
| Broker + blaster (boss) | Volley pattern that changes with his phase |

- [x] B4-1 to B4-3 One enemy at a time, all four weapons
- [x] B4-4 The four fixed pairs
- [x] B4-5 A limit on shooters firing at the same moment, so five patterns in one room stay readable
- [x] Added by the user (2026-12-24): bullets and bombs batted back at the enemy hit twice as hard, and ignore the "not my weak point" cut
- [x] B4-6 Scripted fights for all 16 pairs: hits on a standing and on a moving player, compared with 0.18.6. No single shot of the 12 rolled pairs hits harder than 24 now (was up to 30), same damage per second. Still open: the video of the 12 pairs left after B6-9 (made in B7)
- [x] B6-10 Two new non-human enemies (user, 2026-12-24, Unity AI credits approved), working names Scrap Mantis (melee, two blade arms grown into the body, weakness: hit it from alternating sides) and Void Jelly (floats, no arms or legs, fires the orb ring and the fan the Grunt had). Pictures go to the user before the 3D step. In the sectors since `563c1d83`; most material switches in a full room 35 of 50 (Quest)
- [x] B6-11 Training: the pedestal sign stands in front of the weapon panel and is seen from behind, text mirrored (playtest video 2026-12-24 19:30, about 0:50 to 1:40). Fixed: the sign goes away while the weapon panel is open and turns to the player

**Watch:** this is the biggest phase and the easiest to make unfair. Damage per second per shooter stays at today's level unless the user wants otherwise.
**Done when:** no two pairs in the tables play the same, and a video shows all 16.

### B5. Achievements (U4)
- [x] B5-1 Save them in `meta.json` as added fields, so old saves still load
- [x] B5-2 One listener on the existing game events; no Training or editor kills
- [x] B5-3 Count what is already saved (wins, best depth, weapons, relics), so past runs are not lost
- [x] B5-4 A small notice after the room, never in front of your eyes mid-fight
- [x] B5-5 A board in the menu with progress ("67 / 500")
- [x] B5-6 Stable names, so Meta or Steam achievements can be connected later

First list (24):

| Group | Achievements |
|---|---|
| Progress | First room cleared · First boss beaten · First run won · Win 5 runs · Win on Normal · Win on Hard |
| Skill | 10 perfect parries in one run · Clear a room without being hit · Beat a boss without being hit · Win with 3 hits or fewer · Hit 25 shots back · Kill a shooter with its own bullet |
| Weapons | Win with the Katana · with the Double Katana · with the Polearm and Shield · Use every active skill once |
| World | Visit all 9 sectors · Beat all 9 bosses · Beat every elite type · Open 10 treasures |
| Collection | Buy a relic · Fill all relic slots · Own every weapon on sale · Defeat 500 enemies |

### B6. Readability and speed
- [x] B6-1 Enemies in your face (F7): measured, closed without a change. User decision 2026-12-24: no step back, no aiming at the head
- [x] B6-2 Measure weak-spot hits again (F9). If they are still under half, improve the marks. Result: 48, 42 and 31 % on 0.18.6. Backstab was the hole: Juggernaut and Warden had no mark at all. Now arrows lead round the body to a gold core. The run log counts weak and resisted hits per kind, guard blocks apart; judge the other kinds on the next playtest
- [x] B6-3 Bring Maelgorn, Rust and Bone Canyon under 50 material switches (K1). Done 2026-12-24: worst moment with four enemies on Quest settings Rust 48 -> 40, Bone Canyon 51 -> 45, Maelgorn 44 -> 40, same picture (draw order only: Tools/Space Samurai/Perf/Apply Fight Draw Order). Headset not measured
- [x] B6-4 Thumbs and the axe handle (K4)
- [x] B6-5 Test left-handed play and the untested rooms (K5). Double Elite on Hard: a scripted fighter with a typical build won 6 of 8 rooms, lost 1 and ran out the 100 s clock alive in 1; room health and damage are about the same as in 0.18.6
- [x] B6-6 Weird poses (user, 2026-12-24, with a picture): one body stands with its elbows out and its hands dangling. Check every enemy, boss and weapon pair standing, walking, warning, attacking, reloading, staggered and dying, front and side, and fix each odd pose. A test measures the arm angle of every body at rest, so it cannot come back. Status 2026-12-24: every pair checked; Grunt, Redaction Construct, Dream Ghost, Ronin-7 Edition, Kerrax and the blaster aim are fixed and the test is in. The Grunt himself left the game (B6-9), so he needs no new model
- [x] B6-7 Walking like wooden puppets (user, 2026-12-24, "again"). Check every enemy and boss walking, running, sidestepping, backing off, starting, stopping and turning, as film strips and measured (knee and elbow bend, hip and chest turn, foot sliding, weight shift). Compare with 0.18.6, fix the cause in the shared walk code first, then the bodies that still look stiff. Status 2026-12-24: fixed in the shared walk code (side steps no longer cross, real back steps, weight, late chest and arms, own stride per body). Kerrax and Voll keep stiff legs, the Warden and the Grave Guardian have no legs to walk with: all four need a new model for more. Headset verdict open
- [x] B6-8 Full bow draw and release (user, 2026-12-24): the archer raises the bow, the free hand takes the arrow and pulls the string back to the cheek, holds, lets go, the string snaps forward and the arms follow through, then he lowers the bow. The hand stays on the string, the arrow sits on it until the shot. Same timing and damage. Done 2026-12-24 (`80333cd4`, `a80acc0e`, `efe7c0cc`): both archers (Scavenger, Trooper), same muzzle, timing and damage, real and Training rooms. The string's own renderer costs one material switch: worst Bone Canyon fights 42 and 44 (limit 50). Headset not looked at
- [x] B6-9 Take the Program Grunt out of every sector, Training and the Edition fight (user, 2026-12-24). His files stay. Done 2026-12-24: the Dominion Trooper took his place in Rust and Silent Garden, the Ash Scavenger in Program, Iron Dojo and Obsidian Throne; Troopers shoot in the Edition fight. Still three kinds of enemy in every first room

### B7. Release 0.19.0
- [x] Both test gates, Quest render check, 12-pair video. Done 2026-12-25: gates green on `65eabe8c` (EditMode 3081/0/0, PlayMode 26/26), Quest render check of all nine sectors done, video in `Backups/beta-b7/attacks.mp4` (12 pairs, Mantis, Jelly; not in it: the Broker's later phases, the Jelly's zap, the Bone Caller raising the dead, Troopers taking turns). Known look flaw: the Bone Caller's bone is one flat yellow shape
- [x] Update the design doc (Amendment 22), the playtest checklist (`Beta-Playtest-Checklist.md`) and the test baseline
- [x] One signed Quest build, installed only on the user's word. Built 2026-12-25 on the user's word: `Builds/Quest/Ronin7_0.19.0.apk` (Android code 30, 0 errors, same signature as 0.18.6). Installed on the Quest the same day, first playtest `playtests/20261225-092859`

### After 0.19.0

**N0 Fixes from the first 0.19.0 headset test (user, 2026-12-25), for 0.19.1.** Recording: `playtests/20261225-092859`. Good as it is: no sickness, slow time, and seeing shots coming (except the drone's).
- [x] N0-1 Enemy shield, look: take the yellow strip off the shield and give the shield's edges a white highlight instead (today the strip is `weakSpot` in `Enemy.Equip`, tinted `OpenMarkColor`) **Done 2026-12-25: strip gone, a thin white frame runs round the shield (Quest and PC pictures).**
- [x] N0-2 Enemy shield, rule: a swing that hits the shield never kills the enemy in that same swing. Cause: a hard swing on the shield, or a hit on the strip, counts as a weak-spot hit with bonus damage (`GrantShieldGuard`, HeavyBreak), and nothing stops it from killing. The player must need a second swing. To settle when we build it: what the first swing does (proposal: it knocks the shield aside and opens the enemy), and that tips, Training and the weak-spot counters match the new rule **Done 2026-12-25: a hit on a raised shield never kills, whatever comes 0.3 s after it included. A hard swing knocks the shield aside, the enemy glows gold and takes x1.5; light swings wear it down.**
- [x] N0-3 Hunter Drone: the player could not see its bullet coming. Check the warning before the shot, the bullet's size, colour and speed, and where it leaves the drone; before/after pictures at Quest settings in every sector it appears in **Done 2026-12-25: three causes: the hull glowed orange behind a gold shot, the shot left from the roof, and it hid its own tail. Now it grows at the nose for the whole 1.6 s warning and leaves from there, the hull goes dark, the shot is 30 instead of 24 cm with a soft glow. Pictures in both sectors with drones (Program, Tide).**
- N0-4 (dropped 2026-12-25, replaced by N0-11: with no bonus from behind, The Warden needs no "go round" sign)
- [x] N0-5 Small things seen in our own checks, not reported by the user: the Bone Caller's flat yellow bone, a big gold shot covering the gold hint text, plain orange blocks in the Ninefold Mines (not looked into yet) **Done 2026-12-25: the bone is shaded ivory with knuckles, the hint text has a dark see-through plate, the orange blocks were the explosive crystals and are now a crystal cluster (same solid part, same blast). Pictures at Quest settings before and after.**
- [x] N0-6 Holsters on the body (user, 2026-12-25: "they are staying at a weird area in front of the player", the sword is grabbed from in front, never from the hip). Cause: the anchors (`HipAnchor`, `OffhandHolster`, `PolearmAnchor`, `ShieldAnchor`, `WhipAnchor`) are fixed to the rig at 0.9 m, so they stay at the middle of the play space when the player steps or turns in the room; the swords also point straight ahead instead of hanging. Wanted: every weapon hangs at the player's real hip, follows body position and turning, fits the player's height, and is grabbed by reaching to the hip. It must not swing along with every look to the side. Both hands, all weapons, RunArena and Training, patch only. Blade Throw recall, Quick Draw and the holster skills keep working **Done 2026-12-25: a belt carries all five anchors at the hips (55 % of eye height, so it fits the height and sinks when crouching), follows every step and turns with the body, not with a glance under 30 degrees. Swords hang down and back. Bench: before, after one step the sword hung 65 cm away and reaching to the hip held nothing; now both hands grab the right weapon, left-handed too; Blade Throw and Spirit Blade still work. A blade at the hip never counts as a swing. The feel is for the headset.**
- [x] N0-7 Bug: the red blade of the Double Katana does not bat bullets back; they go through it and hit the player (user, 2026-12-25), so the red blade never touches the bullet at all. Cause not found yet: both blades use the same weapon data and the same bullet code, so reproduce it first with a held red blade and a real bullet, both hands, left-handed too. Then fix it, with a test per blade; bombs as well **Done 2026-12-25: every blade was affected, not only the red one: the trigger looks 50 times a second, a 16 m/s bolt jumped over the 5 cm blade (bench: 5 of 40 bolts at a blade in their way went through, no difference between the two blades, now 0 of 72, both hands). Each bolt and bomb is now checked against every blade every frame.**
- [x] N0-8 Player shield grip (user, 2026-12-25: the hand has to be held in a weird position). Today the shield sits 12 cm in front of the fist and faces where the fist points, like a punch. Wanted: it sits like a real shield strapped to the forearm, facing outward with the arm held naturally across the body. Blocking, Shield Bash Wave, batting and absorbing shots must follow the new angle. Left-handed too; before/after pictures, then the user judges in the headset **Done 2026-12-25: strapped to the outside of the forearm, facing where the back of the hand faces, for either hand. Arm across the chest: the shield faces the enemy (before: straight up), 5 of 5 bolts from -40 to 40 degrees stopped, Shield Bash Wave still casts. The feel is for the headset.**
- [x] N0-9 Enemies and bosses still walk like robots (user, 2026-12-25, third time: B6-7 was not enough). The user suggested more frames; the walk is already calculated new on every frame, so the stiffness comes from the calculated motion itself, not from missing frames. Do not tune the same code a third time without proof: first a trial on two bodies (Trooper and one boss) with real walk animation (walk, run, sidestep, back, start, stop, turn) under the current attack and aim code, next to today's walk, as a video at Quest settings. The user picks, then the rest follows. Check cost per enemy on Quest, foot sliding, and that blades, muzzles and hit boxes stay where they are. Sources and licences for the animations: ask the user before anything is bought, downloaded or generated with credits **2026-12-25: the project holds no walk animation at all; three free sources (Quaternius CC0, Mixamo, 100STYLE) sent to the user, trial waits for a yes to download.** **Done **Done 2026-12-25: the user watched the video ("Looks much better"). Legs, hips and chest follow the measured angles of a human walk; the hip joints and the skin of the upper thighs were too low on all 24 legged bodies, which made the hips look locked. Weapon grips and elbows are unchanged. A planted foot slides more than before (6 to 14 cm/s, at most 1.8 cm in a frame), and it costs about 4 us more per enemy and frame in the editor; the Quest is not measured.****
- [x] N0-10 Bosses that appear behind the player keep their distance (user, 2026-12-25). Today Vane and Sever in phase 2 (`blinkBehind`) appear 1.7 m behind the player, exactly in striking reach, and attack at once. Wanted: they appear farther away (proposal: 4 to 5 m) and must walk up before they can strike, so nothing hits from the back without a chance to turn. Still a warning sound and mark where they appear. Check the Dream Ghost (appears at the side) for the same problem **Done 2026-12-25: lands 4.5 m away, sound 0.5 s before from that spot, 2.1 to 2.3 s of walking up before its strike even starts (before: 1.7 m and at once). Also with the player's back to a wall. Gold window again when it strikes. Dream Ghost: lands 3 m to the side, out of reach, so left alone.**
- [x] N0-11 No extra damage from behind (user, 2026-12-25). Only The Warden uses it in runs (x2 from behind, 15 % from the front); no enemy deals extra damage to the player from behind. Remove the rule, the gold side arrows, the gold back square and the "strike its back" tip. The Warden then needs another weakness, otherwise only 15 % hits are left: the user decides later what (2026-12-25: "for the warden we will think at a later stage"), so ask before this item is built. Measure the fight length before and after. Juggernaut and Automaton have the same weakness but are in no sector: change them too **2026-12-25: correction, elites with the Armored affix get the same rule (`EliteAffixes.cs`), so it is not only The Warden. Three ideas for his new weakness sent, waiting for the user.** **Done 2026-12-25: the user chose "only hard swings hit him". The Warden: a steady hard-swing fight lasts 52 s (before: 41 s from behind, not dead after 60 s from the front), 11 attacks in that time, 6 s staggered; with light swings he is not dead after 60 s. Armored elites: 1.5x health instead. Automaton and Juggernaut (retired): no weakness. Gate 3139/0/0.**
- [x] N0-12 Rooms feel the same (user, 2026-12-25). Today a sector has only three room shapes per size, picked at random, so a run repeats them. Wanted: random things placed around the room so that it looks different each time: per sector a set of props, wall and floor details, light accents and a few cover pieces, mixed and placed anew for every room, plus a few rarer eye-catchers. Same run seed = same rooms (Daily Fracture, saved runs). Free walking space, doors, spawn points, enemy paths and sector dangers stay clear; simple colliders only; Quest limits measured per sector (material switches at most 50). First one sector as a trial with pictures of five rooms in a row, then the rest **Done **Done 2026-12-25 in all nine sectors: each room gets one or two big pieces, wall and hanging props and small ones, placed anew from the run seed. Checked in 90 rooms with 30 seeds each: never in the way of a gate, nobody fenced in. Worst view 29 material switches (limit 50).****
- [x] N0-13 Music (user, 2026-12-25). Today every sector has a calm, a fight and a boss loop, but all three are made by code from the same chords, calm and fight even at the same speed, so they sound like one constant chill track. Wanted: fight music = a mix of rock and techno, with energy; when the last enemy falls it goes over into something chill; every boss has different music of its own. Changes on the beat, no hard cuts, no calm gaps in the middle of a fight, and no single loop for a whole sector: at least two fight tracks per sector or shared between sectors (one new track per sector exists, so share them: proposal, a room plays its own sector's track or a fitting one from another sector). First one fight track, one chill track and one boss track as a trial the user can listen to on the PC, then the rest. Source (user, 2026-12-25): first AI with the Unity credits, licensed tracks if that is not good enough. Trial made 2026-12-25 with Google Lyria 4 (18 credits per track, about 90 s each, `Backups/music-trial`): the user likes them. Decided 2026-12-25: a fight track per sector and a boss track per boss, no new chill tracks (the calm explore music already in the game plays after a fight). The user listened to all 18 and approved them (2026-12-25). They are in (`Audio/Generated/AITrial`, listening copies in `Backups/music-trial/bosses` and `fights`), not in the game yet: they still need clean loop points (most fade out over the last 2 to 5 s), the same loudness, compressed import settings and wiring into the 18 combat and boss slots. Before AI music ships: find a clear statement that Lyria music made through Unity may be sold in a game (Unity says the outputs are ours, but its partner list does not name Lyria), and answer the stores' AI questions truthfully. Watch app size and memory on Quest, and keep warning sounds audible over the music **Done 2026-12-25: 9 fight and 9 boss tracks cut into loops of 32 to 48 bars on the bar line, all within 1 LUFS, as loud as the old fight loops; the calm loops evened out 4 dB under them. Each change waits for the next beat (under 0.5 s), a fight comes in over 0.4 s, calm over 1.5 s. A fight lasts until the last enemy is down, a boss room too. Every second fight plays a fitting track from another sector. Tracks load in the background; 34 MB of source files, app size to be measured at the build. OPEN: the licence statement, the ear test of the loop joins (loops_check.mp3) and warning sounds over the music in the headset.**
- [x] N0-14 Two more rooms per sector (user, 2026-12-25). Today each sector has three room designs, each in a small (8 m) and a large (11 m) version: 54 scenes. Wanted: two new designs per sector, so five each, in both sizes = 36 new scenes. New layouts, not copies with moved props: different cover, height, wall shape or centre piece, in the sector's own style, built from the kit pieces we have. Only add: new scene files, Build Settings and the room list; the shipped rooms are not rebuilt. Also: never the same design twice in a row in a run. Check per new room: doors, spawn points, enemy paths, boss space, sector dangers and N0-12 dressing fit, simple colliders only, Quest limits (at most 50 material switches), old saves and runs in progress load, build size before and after. First the two rooms of one sector, together with the N0-12 trial, with pictures for the user; then the other eight sectors **Trial in the Rust sector built 2026-12-25 (`4cb49933`): bridge between two molten pits (04) and eight-sided silo (05), small and large, plus the random dressing of N0-12. Pictures sent; the other eight sectors wait for the user.** **Done **Done 2026-12-25: two new designs (the bridge with the falls, the two-storey silo) in all nine sectors, small and large: 36 new scenes, 90 in total. The Garden's bridge room has its low wall elsewhere, away from the pollen. Quest frame rate not measured.****
- [x] N0-15 Never three doors with the same kind of room (user, 2026-12-25). When a choice would show the same room kind three times (say Combat, Combat, Combat), one of them is rolled again until it is another kind. Goes into `RunMapGenerator.GenerateGraph`. The new roll must come from the seed but not from the main random stream (extra draws there would shift every later room of the map), and must keep the limits on Treasure and Shop per sector and every node id and edge. The map is built again from the seed when a saved run is loaded, so a run in progress may show one changed door, but must still load. Test over some thousand seeds: no choice with three of a kind, same seed = same map **Done 2026-12-25: tested over 5000 seeds; same ids and edges, so runs in progress load.**
- [x] N0-16 Bug: the gates after a boss jump to another wall on CONTINUE (user, 2026-12-25). Seen twice in the 0.19.0 video (about 4:43 and 13:26 in `screen.mkv`). Cause: `RunDirector.ShowSectorPanel` already raises the gates together with the CHECKPOINT panel (BUG-52), and CONTINUE calls `LeaveRoom`, which calls `AdvanceNode` a second time; that publishes `PathChoiceOffered` again, so `RunArenaController` destroys the gates and builds them on the wall the player faces at that moment. Fix: CONTINUE only closes the panel and leaves the gates where they are; the seated player still gets the path panel, and the standing-still timer still starts. Check that walking through without CONTINUE, SAVE & QUIT and a resumed checkpoint work as before. Test: gates are offered once per boss **Done 2026-12-25: CONTINUE only closes the panel; the gates are offered once. In the running game the old way moved them from the north to the east wall when the player looked east, now they stay, and the path panel still comes up when standing still.**

**N4 The killing blow cuts the enemy apart (user, 2026-12-25).** When a blade hit kills, the enemy is cut through where the blade hit and in the direction of the swing: a sideways swing at the neck takes the head off, a slanted one splits the body, a low one takes the legs. Only the lethal hit does this. It must not look ugly. (Replaces the user's first idea of the same day: two hits on the same area cut a part off and the enemy crawls or fights on without it.)
What is there already (checked 2026-12-25): `DamageInfo` carries point, direction and speed of the lethal hit, but not the blade's own direction, which the cut plane needs as well; `BladeDamager` knows it. The bodies are one hollow skin. The death effect (`DeathDissolve`, `EnemyDissolve.shader`) already hides parts of the body, draws both sides of the skin and gets the hit point.
- [x] N4-1 Trial on ONE enemy (Dominion Trooper). Proposal, the cheapest way that allows every direction: show the dead body twice with the dissolve shader, each copy hides one side of the cut plane, and the inside of the hollow skin glows like hot metal, so the cut looks closed without cutting the mesh. The two halves slide apart along the cut and fall, then dissolve as today. No gore: glowing hot cuts and sparks (user, 2026-12-25). Try a sideways, a slanted, a straight down and a low cut, and one at the neck; check that the inside does not look hollow, that the weapon goes with the right half or drops, and that nothing floats. Pictures and a video from the player's eyes at Quest settings: **the user decides whether it goes on** **Trial built 2026-12-25 (Troopers only), video sent; approved by the user 2026-12-25 ("keep like that, amazing").** One cut costs 1.5 ms on the PC, so a possible dropped frame on Quest: N4-5.
- [x] N4-2 Which kills cut: every blade in the player's hand, the killing blow on a boss too. A sideways polearm swing cuts like a sword; a polearm thrust that kills skewers instead (N4-7). A reflected bullet, a bomb, bleeding and other effects without a swing keep today's death. Blade waves and thrown blades: cut along their own direction if it looks good. Tests for the plane from point, swing and blade direction, with fallbacks when the swing is too slow or missing **Done 2026-12-25: every blade in the player's hand cuts, bosses too; a polearm thrust skewers; bullets, bombs, bleeding and blade waves keep today's death.**
- [x] N4-3 All other enemies and the bosses, with pictures per body. Robots, drones and the jelly get their own inside colour. A body that cuts badly keeps today's death **Done 2026-12-25: all 37 bodies cut on a slant and straight down, pictures checked; blue current in drones and robots, violet in the jelly, pale green in ghosts, ice in the Glass Knight.**
- [x] N4-4 Nothing else changes: the kill counts at the same moment, the room clears, the Bone Caller's revived bodies come back whole, and the halves have no colliders that block the player or blades **Done 2026-12-25: a live Bone Caller raises a cut body whole, both hands; no colliders.**
- [ ] N4-5 Cost on Quest: several kills at once measured against the frame budget and at most 50 material switches, with a small limit on cut bodies at the same time (the rest die as today) **2026-12-25: at most three cut bodies at once, the mesh is read ahead on the first hit, 1.5 ms per cut on the PC. Open: measure on the Quest itself.**
- [x] N4-6 Switch in the settings to turn it off. Store: the age rating answers in Store-Meta.md must mention it, and the rating may go up **Done 2026-12-25: Dismemberment switch, last row of the second settings column, on by default; checked by killing with it off and on. Still open: the store note in Store-Meta.md (other session).**
- [x] N4-7 Polearm: skewered enemies (user, 2026-12-25). An enemy killed by a thrust stays stuck on the polearm, up to three at the same time, and the player wiggles the polearm to shake them off. Trial with Troopers first: one, two and three on the shaft, video from the player's eyes, the user decides. The body hangs limp where the point went in and slides down the shaft to make room for the next; it moves with the weapon without shaking or stretching. The wiggle is a few quick changes of direction of the hand, not a normal swing, thrust or parry; bodies fly off one after another in the direction of the shake, then dissolve; a small buzz in the hand per body. To confirm with the user after the trial (proposals): the polearm still hits, parries and skewers with bodies on it; a fourth kill with a full shaft dies as today; bosses and very big enemies do not stick **Trial built 2026-12-25 (Troopers only), video sent; approved by the user 2026-12-25, three bodies.**
- [x] N4-8 Skewer safety: the kill counts at once, so the room clears and the gates open with bodies still on the shaft; everything drops off when the player lets go of the polearm, holsters it, leaves the room, dies or quits. No colliders on stuck bodies, they never push the player, block blades or bullets, or fill the view when the polearm is held close (they turn see-through near the head). The Bone Caller cannot raise a body that is stuck. Left-handed, two-handed grip, shield in the other hand and all polearm skills still work. Cost on Quest measured with three bodies on the shaft and a full fight around it. The off switch (N4-6) covers this too. Tests for the wiggle, the limit of three and every way of dropping **Done 2026-12-25: letting go empties the shaft (36 bodies), the next room too; a run end drops them; the Bone Caller leaves a stuck body alone; giants and bosses do not stick. Not tried on the headset: two-handed grip, shield, skills with bodies on it.**

- [x] N1 Controls page (user, 2026-12-24): swap actions between buttons, with a reset to default. A swap never leaves an action without a button, tap and hold pairs keep working, and every tip shows the new button. Works left-handed too **Done 2026-12-25: CONTROLS button on the settings panel; a tap and hold pair moves as one, so nothing loses its button; tips and left-handed follow. Not yet tried on real controllers.**

**N2 Tutorial: a sequence of gates (user, 2026-12-25).** A special set of rooms, each one teaches one important thing and its gate opens once the player has done it. Gates confirmed by the user 2026-12-25:
- [x] N2-1 Move: walk, turn, dash **Done 2026-12-25: every step completed in the running game by the bench, right- and left-handed; not yet tried on the headset. Teleport and swapped buttons too.**
- [x] N2-2 Cut: draw the katana, real swings count, weak ones do not **Done 2026-12-25: every step completed in the running game by the bench, right- and left-handed; not yet tried on the headset. Coming in with the katana drawn counts as drawn.**
- [x] N2-3 Parry: a slow enemy, parry it and punish the stagger **Done 2026-12-25: every step completed in the running game by the bench, right- and left-handed; not yet tried on the headset.**
- [x] N2-4 Bullets: bat one back, dodge what is red **Done 2026-12-25: every step completed in the running game by the bench, right- and left-handed; not yet tried on the headset.**
- [x] N2-5 Weak spots: gold means "hit here or now", one enemy to hit from side to side and one with a weak moment after its attack **Done 2026-12-25: every step completed in the running game by the bench, right- and left-handed; not yet tried on the headset.**
- [x] N2-6 Boons and skills: pick a boon, use one skill by its gesture **Done 2026-12-25: every step completed in the running game by the bench, right- and left-handed; not yet tried on the headset. Panels are clicked with GRIP, so the sword has to be let go first; the sign says so.**
- [x] N2-7 A small final fight that uses everything. No path choice: the tutorial is a straight path, one gate per room (user, 2026-12-25) **Done 2026-12-25: every step completed in the running game by the bench, right- and left-handed; not yet tried on the headset.**
- [x] N2-8 Starts by itself for a new player, can be skipped, starts again at any time with the TUTORIAL button in the main menu (a saved run stays), works left-handed, saves nothing from its fights. It replaces the first-run prompts (P2-08) and the Replay Tutorial switch in the settings **Done 2026-12-25: all seven rooms in one go, right-handed; saves unchanged; frame rate on the Quest not measured.**
- [x] N2-9 First headset verdict on the tutorial (user, 0.19.1): lame, no button shown for moving and looking, more buttons wanted, some enemies not cut, the stand is in the way. **Done 2026-12-25 for 0.19.2: floating controllers with the button lit, run and crouch taught, lesson enemies die from the cut, thrusts on giants and flying slashes cut too, the stand is a screen in the corner (Training too). All seven rooms completed by the bench, right-handed; left-handed only the skills room. Not yet on the headset.**
- [ ] N2-10 Jump: its button (left stick click) names a control the Quest controllers do not have, so it has most likely never worked there. Left off: user decision (comfort).
- [x] N2-11 0.19.2 headset verdict (user, 2026-12-25): tutorial much better, drones never fire. **Done 2026-12-25: the claws from the spawn table had replaced the Hunter Drone's gun since 0.19.0; it charges and fires again in the running game on the PC. Not yet on the headset.**

**Version names (user, 2026-12-25):** 0.2.x while in beta, starting with 0.2.3 (the build after 0.19.2); 1.0.0 with the demo. The Android build number only ever counts up (0.19.2 = 32, 0.2.3 = 33).

**Next phases (user, 2026-12-25, after the 0.2.3 headset test).** Built in this order: N5, N6, N7, N8. Then five talks with the user, one at a time, in this order: N9 boons, N10 relics, N11 achievements, N12 Daily Fracture, N13 shop. Each has a document with what we have in mind so far, in `Project/Docs/Talks/`. A talk ends with a list the user confirms; nothing from it is built before that. Recording: `playtests/20261225-212512`.

**N5 Blade angle.** The blade lies flat in the hand, so it looks like the player cuts with the wide side.
- [x] N5-1 Find the cause **Done 2026-12-25: the katana is modelled wide along x (4 cm by 1.2 cm), so it lay flat; the grip point was fine.**
- [x] N5-2 Katana and Double Katana: the edge points down, the way a straight cut moves. Both hands **Done 2026-12-25: visual and hitbox turned together, so it is right in the hand and on the hip.**
- [x] N5-3 Look at every other player weapon with an edge for the same fault **Done 2026-12-25: the polearm head pointed sideways too, turned as well. The Whip has no edge.**
- [x] N5-4 Recheck what may lean on the old angle: parries, thrusts, skills, blade throw and return, holsters, the cut direction **2026-12-25: tutorial rooms Cut, Parry and Bullets completed in the running game, right-handed; then Cut left-handed, a Charged Slash, blade throw and its return with both hands. All worked.**
- [ ] N5-5 Before and after pictures in the hand and in the holster; the user judges the feel in the headset **2026-12-25: pictures in the hand (before and after) and on the hip (after only) in `Backups/n5`. Open: the headset verdict.**

**N6 Remove the Redaction Construct.** The white enemy with the bar on his chest that turns gold: the user does not like him. The bar is his guard (`PostureOnly`), and he is the only regular enemy with that rule.
- [ ] N6-1 Send the user his picture and get a yes first: he was matched from the code and the run log (two of them in that run), not from the video
- [x] N6-2 Out of every fight, files stay (as the Program Grunt, B6-9). He is in The Program and Obsidian Throne
- [x] N6-3 He is the only elite-only enemy in both sectors, and A18.8 wants at least one elite per sector: each needs a replacement. Default: one that already exists, no new art **Done 2026-12-25: Iron Warden in The Program, Grave Guardian in Obsidian Throne.**
- [x] N6-4 His hint and lesson no longer show up anywhere; roster tests and `Roguelike-Design.md` follow. Must be done before the demo (N3 has The Program)

**N7 TIPS.** A button on the pause menu that shows the tutorial's texts again.
- [x] N7-1 Same source as the tutorial (`TutorialSteps`), so the two never differ. Grouped: move, fight, colours (red = dodge, gold = hit), skills. No "well done" lines **Done 2026-12-25: tabs MOVE, FIGHT, COLOURS, SKILLS and BUTTONS (every button and what it does; the left stick click says "Nothing", see N2-10). Pictures in `Backups/n7`.**
- [x] N7-2 Shows the player's own buttons: swapped controls, left-handed, teleport or walk **Done 2026-12-25, checked in the running game.**
- [ ] N7-3 Also in the demo **Nothing keeps it out; check once the demo (N3) exists.**

**N8 Encyclopedia.** Opens from the main menu and from the pause menu. Not in the demo.
- [x] N8-1 Pages: enemies, bosses, sectors (one page each, not every room), player weapons, enemy weapons
- [x] N8-2 Pointing at an entry shows a short description; enemies and bosses also show their stats and weakness. Stats as bars, read from the game's own data, not typed in by hand
- [x] N8-3 An entry is a dark shape and "???" until the player meets it. Met = faced in a fight, sector entered, weapon held, enemy weapon used against the player. The tutorial counts. Kept across runs; old saves must load
- [x] N8-4 Big entries, a few per page, pictures and no live 3D models at first
- [ ] N8-5 Write the texts and show them to the user before they go in. Status 2026-12-25: written and built in, all of them in `Backups/n8/texts.md`; open until the user says yes. Changing one = one line in `EncyclopediaText.cs`
- Notes: 57 entries. Claws, mantis blades and the jelly's light have no page of their own (part of the body), the Whip has none while it is COMING SOON, free Training does not count. New models or balance: run Tools/Space Samurai/Roguelike/Build Encyclopedia (a test fails until then). No demo flag exists yet: N3 must leave out both ENCYCLOPEDIA buttons

**N14 Player weapon polish (user, 2026-12-25: "they look very bad").** Proposed place: right after N8, before the talks. Looks only: reach, hitboxes, damage and grip stay as they are.
- [x] N14-1 Katana first, as a trial: a real blade (curve, edge, ridge, pointed tip) instead of today's stretched box, better guard and wrapped handle. Pictures in the hand and on the hip at Quest settings; the user judges them before the other weapons are made. **Look chosen by the user 2026-12-25: real steel, cyan light only along the cutting edge.**
- [x] N14-1b Trial liked (user, 2026-12-25), with two changes: slightly wider blade with a brighter edge, darker aged gold guard
- [x] N14-2 Double Katana: a matching pair, still told apart at a glance (one cyan, one red). Built (`5d7931fe`): cyan right, red left. User: "i like them" (2026-12-26). Optional idea, not asked for: a stronger red with a red light on the left blade
- [x] N14-3 Polearm: a clear blade and a cleaner shaft. Built (`4266efd4`). User: "i like them" (2026-12-26), so it stays slim
- [x] N14-4 Shield: still see-through, less busy, so enemies behind it stay readable. Built (`e22b8423`): 9818 to 1520 triangles, one draw more. User: "i like them" (2026-12-26). Added on the user's yes (`55d974ea`): a faint pattern near the rim and a small steel centre, so it does not look like an empty hoop
- [ ] N14-8 Small bug found on the way: `ResistHint.cs:97` logs "Destroying components immediately is not permitted" when a blade hit shows the hint; its collider may stay and meet blades. Fix with the boon work
- [ ] N14-5 Whip: only its handle, while the weapon is COMING SOON
- [ ] N14-6 The weapon select cards and the encyclopedia pictures show the new models
- [ ] N14-7 Frame cost on the Quest no worse than today, no MeshColliders, render check, headset verdict

**N9 Talk: boons.** Answered by the user 2026-12-25 in `Talks/N9-Boons.md`; built only after the user confirms the new boons of N9-5.
- [ ] N9-1 The "OWNED 5/8" count shows only the picks of this run, not the levels bought in the Shrine (Ironskin, Keen Edge). To settle when built: stacks given by relics (Storm Nail, Leech Fang) follow the same rule, and a boon that is full because of the Shrine must not look as if there were room
- [ ] N9-2 Weakpoint Sight: no red balls, no button; an always-on boon, head hits deal +60%
- [ ] N9-3 Phase Step, Afterimage and Ghost Step can never appear: remove them. Old saves must still load
- [ ] N9-4 No Second Chances also stops Unbroken, and neither Second Wind nor Unbroken is offered while it is on
- [ ] N9-5 Three swaps, confirmed by the user 2026-12-25 (numbers are first guesses, test Shockwave for being too strong): Drovis Bounty becomes **Return to Sender** (Common: shots you hit back deal double damage), Last Stand becomes **Shockwave** (Rare: a kill with a swing staggers every enemy within 3 m), Open Veins becomes **Contagion** (Rare: when a bleeding enemy dies, its bleed jumps to the nearest enemy)
- [ ] N9-6 The user goes through all boons one by one, some may be removed. N9-1 to N9-5 are confirmed and get built together with the result, so the boon list changes once
  - Q1: Heavy Hand and Long Stagger wait for the new posture rules (N15), which decide what they are worth
  - Q2 (user said yes by voice, 2026-12-25): Ironskin only in the Shrine, no longer offered in runs; bought levels stay. Second Skin stays in runs. Values unchanged (+10 and +15 max health)
  - Q3 (user, by voice, 2026-12-25): Keen Edge leaves the Shrine. In runs it gives +10% blade and posture damage per pick, up to 4 picks. Nothing is paid back for bought Shrine levels (user, 2026-12-25); old saves must load
  - Q4 (user, 2026-12-25): Reversal is removed
  - Q5 (user, 2026-12-25): new combo rule. The combo builds as long as an enemy's sword or projectile does not hit you; getting hit breaks it. Today (`ComboMomentumController`): only hits on different enemies within 1.2 s build it, +15% each up to +60%, a second hit on the same enemy resets it, and nothing shows it. Reversal was the only way to build it on one enemy, so its removal ships together with this rule. Settled by the user: +5% damage every 5 hits, no limit; only a sword or shot that really hits breaks it (parry, shield, Lacquered Armor and room hazards do not); it carries over between rooms. Momentum Keeper, new job, 2 picks: getting hit costs 75% of the combo instead of all of it, with the second pick 50%. The x3 cap on parry flow, combo and Overdrive together (`PlayerCombatModifiers.MaxDamageMultiplier`) is removed (user: "the player should be able to do as much damage as he can"). The x2 cap on damage boons (`MaxBoonMultiplier`) is removed too (user: yes). No hard boss limit either, see N15-2c. Also settled (user, 2026-12-25): Crimson Tide starts at 10 combo hits; Follow Through stays at every 5th hit, its strength gets checked in the trial. A small combo counter near the weapon (user: yes)
  - Q6 to Q8 (user, 2026-12-25): Flow Initiate fires on every 2nd perfect parry in a row (back to 3 if too strong); Iron Dojo Wall parries one strike every 10 s without needing the blade close; Quickened is only offered when the player owns something with a cooldown (today it always is)
  - Q9 (user, 2026-12-25): Salvager's Whetstone is removed
  - Q10 (user, 2026-12-25): Bloodletter, Lacquered Armor, Serrated Edge and Static Edge stay as they are. Lacquered Armor and the Paper Ward relic do the same: settle in the relic talk (N10)
  - Rares R1 to R6 (user, 2026-12-25): Coil Tithe, Exsanguinate, Hollow Oath, Reckless Flow and Sunder Beat are removed; Counterweight stays; Quick Draw's window goes from 0.6 s to 1 s; Guillotine becomes "staggered enemies take triple damage instead of double" (needs N15)
  - Lightning is out for now (user, 2026-12-25: does not fit the theme yet, "we have other things to be OP for now"): Static Edge, Conductor, Thunderclap and Thunder Riposte are no longer offered. Replaces the Q10 answer for Static Edge. Parked, not deleted. The Storm Nail relic (starts a run with Static Edge) needs a new job: relic talk (N10)
  - R7 (user, 2026-12-25): Riposte and Whirlwind are removed; Shadow Twin, Glass Edge and Overclock stay
  - Epics and skills (user, 2026-12-26: "yes to all"): Second Wind is merged into Unbroken (Epic, once per run, survive at 50% health); Mirror, Overdrive and Zanshin stay; all six skill cards stay; a skill hit builds the combo, one per enemy hit
  - Posture boons (user, 2026-12-26): Heavy Hand stays (+25% posture damage, max 3), Long Stagger is removed. THE BOON REVIEW IS FINISHED: 26 boons (11 Commons, 9 Rares, 5 Epics, 1 Duo) and 6 skill cards
  - **Build order (user, 2026-12-26: only after all the talks N10 to N13 are done):** 1. posture bar trial on a Trooper and one boss (N15), the user judges it; 2. combo rules, counter, no damage caps; 3. all boon changes in one go, old saves must load; 4. multiple cuts (N16)

**N15 Posture bar (user, by voice, 2026-12-25; plan only, not built).** Replaces how enemies stagger today. Changes the balance of every fight: numbers open, trial on one enemy and one boss first.
- [ ] N15-1 Every enemy, bosses too, has two bars: health and posture. A hit lowers both at once, posture faster, so it runs out before the health does
- [ ] N15-2 Posture empty = staggered: the enemy takes more damage, and that is the moment it is meant to die. The same for bosses. How much: N15-2b
- [ ] N15-2b Numbers set by the user (by voice, 2026-12-25), the same for normal enemies and bosses: health +50%, and a staggered enemy takes double damage. Watch the length of boss fights: the user had boss health cut to 75% in 0.18.5 because they were too long. Measure before and after
- [ ] N15-2c Bosses have NO damage limit per stagger (user, 2026-12-25: "i am willing to take that risk sounds more fun"); today's limit of about 10% (`Enemy.OpeningShare`) goes. About 8 staggers stays the target for a normal run, tuned by measured fights; a strong run may need far fewer. If bosses melt: more health, not a cap. Stagger time today: 1.2 s for most enemies and every boss, 1.4 to 2 s for a few heavies. New: 2 s for everyone, bosses too (user said yes by voice, 2026-12-25)
- [ ] N15-2d The posture bar starts full and drains, like the health bar (user, by voice, 2026-12-25; the transcript said "like hands", read as "like health"). Today's hidden meter fills up instead
- [ ] N15-2e Every weapon gets its own posture damage, next to its normal damage (user, by voice, 2026-12-25). Today posture is 0.9 x the damage dealt for every weapon. Roles confirmed by the user, numbers are starting values for a full swing: Katana 50 (all-round), Double Katana 20 per blade (finisher), Polearm 60 (posture breaker). Weak swings do less. Shield and Whip later
- [ ] N15-3 An enemy that takes no damage for a while gets its posture back. Today it starts after 1 s, 40 a second (`PostureMeter`)
- [ ] N15-4 Enemies take more hits before they stagger. Proposal, not confirmed: light hits no longer cancel an attack (today almost any hit makes a normal enemy flinch and does), parries and hard swings still do
- [ ] N15-5 To settle with it: hits that miss an enemy's weakness lower no posture today; shields; tips, tutorial, encyclopedia and the posture boons (Heavy Hand, Long Stagger, Guillotine, Thunderclap, Keen Edge)

**N16 Multiple cuts (user, 2026-12-26: "if one enemy is cut he can continue to be cut multiple times afterwards. it looks cooler").** For the next building phase. Today (N4) only the killing blow cuts, into two halves, and the halves cannot be hit again.
- [ ] N16-1 A cut enemy can be cut again and again while its pieces are there: each swing splits the piece it hits, along the swing, with the same glowing inside. Trial on the Trooper, video first, the user judges
- [ ] N16-2 Proposals, not confirmed: pieces stay a little longer so there is time for it; a limit on pieces per enemy and in the whole room, and tiny pieces are not cut further; cutting pieces is only for the looks (no damage, combo, healing, kills or skill charge)
- [ ] N16-3 Pieces still never block the player, blades or shots, the room clears on the kill as today, the Bone Caller's revived bodies come back whole, and the Dismemberment switch turns this off too
- [ ] N16-4 Cost on the Quest, together with N4-5: one cut is about 1.5 ms on the PC and is still not measured on the headset

**N10 Talk: relics. FINISHED 2026-12-26.** Relics stay (the user first chose to remove them all, then took that back). Built only after all the talks.
- [ ] N10-1 Removed (user, 2026-12-26): Duelist's Ribbon, First Blood, Storm Nail, Leech Fang, Crowd Drum, Temple Bell. 14 of 20 relics left. Old saves that own or wear one must still load. This also settles the Storm Nail question and the relic part of N9-1
- [ ] N10-2 Settled by the user, 2026-12-26: no other relic idea is open (the idea was cutting the weak ones). Relics come only from the Shrine, never from inside a run. The run log records the relics worn. Nothing is paid back for removed relics
- [ ] N10-3 Paper Ward gets a new job (user, 2026-12-26): in each room, the first hit that would break the combo does not break it; the damage still lands. Needs the new combo rule (N9-6, Q5). Price 200 instead of 300
- [ ] N10-4 Four relic slots instead of three, and each one has to be bought (user, 2026-12-26). Prices 50, 100, 200 and 400 Echoes. Everyone starts with no slot, old saves too: owned relics stay owned but come off until slots are bought. The achievement FULLY LADEN (fill all 3 slots) follows
- [ ] N10-5 The other 13 relics stay as they are (user, 2026-12-26), Spirit Lantern too (1.5 s per kill). Check Third Stroke in the posture trial (N15); Merchant's Seal depends on the shop talk (N13)
- [ ] N10-6 All weapon skill cooldowns double (user, 2026-12-26): Charged Slash 12 s, Blade Throw 16 s, Kiai Palm 16 s, Spirit Blade 40 s, Chain Hook 10 s, Shield Bash 20 s; the Whip's two (Element Imbue 30 s, Rapid Lash 40 s) when it returns. Zanshin goes from 5 s to 10 s. Mirror stays at 30 s. Judge the feel in the headset

**N11 Talk: achievements. FINISHED 2026-12-26.** Idea: one for a full encyclopedia.
- [ ] N11-1 Every achievement unlocks something cosmetic for the weapon (user, 2026-12-26). Replaces the "badges only" default (D1). Two parts per weapon, blade and hilt, each chosen by the player, for every weapon (user, 2026-12-26). Picked under its own entry in the menu, only for weapon customization (user, 2026-12-26). The Whip follows when it returns. A look earned works on every weapon, and every weapon keeps its own choice (user, 2026-12-26). Glowing parts: gold is allowed (user), red is not (it means dodge); the left katana keeps its red until another blade is picked
- [ ] N11-2 Double Elite rooms do not count for First Steps, Untouched and Elite Hunter (confirmed in the code, `AchievementTracker.cs`, `NoteRoom`): fix. Fully Laden becomes "fill all 4 slots" (N10-4)
- [ ] N11-3 Which look belongs to which achievement (user: yes, 2026-12-26): 14 blades and 13 hilts, names and pictures in `Backups/n11/looks_sheet.jpg` (Katana, preview only). Five Times Over gives a golden edge instead of deep blue steel. The user likes the pictures (2026-12-26); two changes when built: Moonlight darker and bluer so it differs from Pure white, the ink writing more like calligraphy
- [ ] N11-4 New achievements (user: yes, 2026-12-26): full encyclopedia, 100-hit combo, 50 staggered enemies killed; 27 together. Three Scratches only counts on Normal or Hard. The achievement Return to Sender becomes Sent Back. Meta and Steam achievements come with the store release
- [ ] N11-5 On the user's own save every achievement is set as reached, so all looks are open (user, 2026-12-26). Done together with the build that has the looks, after a backup of the save

**N12 Talk: Daily Fracture modifications. FINISHED 2026-12-26.** The user's answers are in `Talks/N12-Daily-Fracture.md`.
- [ ] N12-1 Every day has its own twist, only in the Daily, picked by the date (user, 2026-12-26). The 8 twists (user: yes): Glass Day (you and enemies deal double damage), Treasure Day (every offer Rare or Epic), Swarm Day (more enemies per room with half health; same number at once, more waves), Elite Day (an elite in every fight room), Iron Day (no healing, double health at the start), Skill Day (both weapon skills from the start, half cooldowns), Breaker Day (enemies only lose health while staggered, posture drains twice as fast), Combo Day (combo grows twice as fast, damage starts lower)
- [ ] N12-1b The Daily has to be harder than a normal run (user, 2026-12-26), and each day also gives the player one buff: double health, double damage or double posture damage. The hard part: every day has its own combination of the pressure ranks, picked by the date, instead of the same four (user, 2026-12-26). 6 rank steps every day out of the 14 (user: yes, 2026-12-26)
- [ ] N12-1c Custom Fracture run (user, 2026-12-26): the player picks the pressure ranks, mostly for training. It pays Echoes but never counts as the Daily. It gets its own button next to the Daily; the player picks the ranks, plus a twist and a buff if they want (user: yes, 2026-12-26). Only the ranks change the Echoes. Builds on today's Fracture Pressure (HEAT tab). Achievements count in it, but not with a buff on (user: yes, 2026-12-26)
- [ ] N12-1d Normal runs have no modifiers any more (user, 2026-12-26: "we make modifications only for the fracture part"): pressure ranks, twists and buffs exist only in the Daily and the Custom Fracture. Normal runs keep Easy, Normal and Hard. Ranks set in old saves no longer touch a normal run. The Shrine's HEAT tab is removed; the main menu gets a FRACTURE button with Daily and Custom inside (user, 2026-12-26). Locked until the first win, and the button says so
- [ ] N12-2 The day's try is used up by dying or winning (user, 2026-12-26). A crash or quitting keeps the run under CONTINUE in the main menu, in the one save there is today. A player who starts a new run instead of finishing the Daily can start the Daily again that day. A dropped Daily pays no Echoes (user: yes, 2026-12-26)
- [ ] N12-3 The same set for everyone: weapon picked by the date, no relics, no Shrine upgrades (user, 2026-12-26). A weapon the player does not own is lent for that run; a win with it does not count for that weapon's achievement. Echoes x1.5, achievements count
- [ ] N12-4 After the run: today's hits taken and time, and the best Daily ever. A win comes first, then fewest hits, then time. An online leaderboard comes after the release (user, 2026-12-26)
- [ ] N12-5 Still unlocked by the first win; the 8 pressure ranks stay and are judged after some runs (user, 2026-12-26)

**N13 Talk: shop. FINISHED 2026-12-26 (user: yes to all).** Both kinds: the Shop rooms inside a run and the Shrine.
- [ ] N13-1 Shards: 20 per cleared fight instead of 10; elites, treasure rooms and bosses 10 more each (30, 25, 50). First guess, check that two buys are normal
- [ ] N13-2 The Shop room also sells one weapon skill card the player does not have (60 Shards) and a reroll of the shelf (15 Shards)
- [ ] N13-3 MEND heals 50% instead of 25%, still 40 Shards. Merchant's Seal stays (25% cheaper)
- [ ] N13-4 The Shrine sells nothing new for now; it holds about 5,200 Echoes, roughly 16 wins. The run event Kethel-7 Shrine becomes Kethel-7 Altar

**BUILDING ORDER (all talks N9 to N13 finished 2026-12-26).** Steps 1 to 4 are the user's order, 5 to 9 are proposed, not confirmed.
1. Posture bar trial on a Trooper and one boss (N15); the user judges it before it goes on every enemy
2. Combo rules, counter, no damage caps (N9-6, Q5)
3. All boon changes in one go (N9), with the ResistHint bug (N14-8); old saves must load
4. Multiple cuts (N16), Trooper first, video
5. Relics, bought slots, longer skill cooldowns (N10)
6. Shop room and the renamed event (N13)
7. Fracture: main menu button, Daily and Custom (N12)
8. Achievements and weapon looks (N11)
9. New encyclopedia pictures and texts, balance check, build for the headset (only on the user's yes)

**N3 Demo (user, 2026-12-25).** A separate, smaller build: the tutorial plus the first three sectors we made (Rust, The Program, Silent Garden) with their bosses.
- [ ] N3-1 One demo switch in the code that decides everything below, so the full game and the demo stay one project
- [ ] N3-2 Only the Katana. No other weapon is offered, and no boon, skill, relic or tip that needs one
- [ ] N3-3 No achievements, no Daily Fracture, no Shop rooms, no Shrine at all (user, 2026-12-25). Without the Shrine, Echoes have no use: the demo does not show or pay them, and nothing in it mentions them, upgrades or relics
- [ ] N3-4 An end screen after the third boss: thanks, and what the full game has
- [ ] N3-5 Its own app name, package id and save, so it never touches a full-game save. Never submitted under the full game's store app (see Store-Meta.md: the first submission must be Coming Soon)
- [ ] N3-6 Tests for the switch in both positions, full gates, Quest render check, a playtest by somebody who has never played

Order after 0.19.0: N0 (fixes from the headset test, 0.19.1), then N4 (the killing blow cuts the enemy apart, trial first), then N1 and N2, then N5 to N13 in that order, then N3 (the demo needs the tutorial). Whether the demo waits for all of N5 to N13 is the user's call.

---

## 3. Order

B0 and B1 first: small, and felt right away. B2 before B3 because attacks need their bullets. B3 before B4 because the pairs build on the weapon styles. B5 is independent and can move forward. B6 comes after B4 because new shooters change speed and readability.

Suggested extra test build after B2, so slow time and bullets get a headset check before the big attack work.

## 4. Decisions for the user (the plan uses the default)

| # | Question | Default |
|---|---|---|
| D1 | Do achievements give a reward? | No, only the badge. Echo rewards would change the balance |
| D2 | Connect to Meta or Steam achievements now? | Later. It needs the store app and an extra package |
| D3 | Are the slow-time boons too strong once you move normally? | Keep the numbers, judge in the headset |
| D4 | Left-handed: B opens the skill panel and is also Phase Step | Left-handed, Phase Step is a tap on Y (Mirror stays on hold Y). Suggested to the user 2026-12-24 |
| D5 | Headhunter adds nothing when you have Weakpoint Sight | Make them add up |
| D6 | Riposte's +75 % is cut by the shared damage limit | Say so on the card |
| D7 | Should Paper Ward stop the Volatile elite's death blast? | Yes |
| D8 | The Coil Ganger is finished but appears in no sector. Bring it back? | Leave it out of 0.19.0 |
| D9 | The Program Grunt: new 3D model, keep, or remove? | Decided by the user 2026-12-24: removed, files kept (B6-9) |
