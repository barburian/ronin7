# Playtest v0.17.0 (Phase 13D: enemy animation, boons, tempo)

**Use `Playtest-v0.18.1.md` instead: this list is merged into it.**

Quest APK: `Builds/Quest/Ronin7_0.17.0.apk` (Android code 22, same signing key as 0.16.2, not installed yet).
Windows: `Builds/Windows/Ronin7_0.17.0.exe` (built, never launched).
The version lines in `ProjectSettings.asset` are not committed: that file also holds your keystore path. Commit them yourself.
Everything below was only seen in the editor. Most important first.

## 1. Must pass
- [ ] App starts, version 0.17.0, your older save still loads
- [ ] Frame rate holds in late rooms and boss fights (OVR Metrics: 90 FPS, at most 1% stale frames, GPU 10 ms or less)
- [ ] No nausea after a full run
- [ ] Parry feels right against the new arm motion, above all **early in an overhead swing** (drawn blade and game blade differ most there)
- [ ] No arm, coat or leg stretches on any attack

## 2. How the enemies move
- [ ] They no longer move like puppets: knees, elbows, head, breathing
- [ ] Walk is 35% faster: better, or too much with 3 or 4 around you?
- [ ] After a hit they recover sooner (0.2 s hold). Still enough time to punish?
- [ ] Feet do not slide much (Voll and Kerrax slide the most)
- [ ] Faces and jaws look alive, not odd, up close
- [ ] Bone Caller: the enemy it raises is visible
- [ ] Bosses at the new speed: Kerrax, Aldric, Sever, Broker, Vane, Maelgorn, Edition, the Warden (only Kaelen was measured)

## 3. Boons and pop-ups
- [ ] Mirror (hold B; left-handed: hold Y) is clearly worth taking
- [ ] Zanshin slow motion on a perfect parry is noticeable
- [ ] Pointing at a card, shop item, Forge, Shrine, weapon or pause-menu boon opens a readable pop-up that does not cover the card
- [ ] Left-handed: pop-up texts name the right buttons, wrist pop-up sits right
- [ ] Skill panel: stick reaches the passives; closing after 5 s is long enough to read
- [ ] The 8 skill gestures; Coil Tithe at the Forge; Hollow Oath gives Epics; Reckless Flow breaks the streak
- [ ] Comfort vignette ring shows while moving (it did not show in editor captures)

## 4. Your decisions
- [ ] Hunter Drone flies and shoots side-on, muzzle 0.9 m to the side: turn the mesh?
- [ ] Sever's and Vane's phase 2 blink strike lands behind you and misses if you stand still: intended?

## 5. Device checks
- [ ] Menu button pauses; headset off pauses; losing a controller gives no phantom swings; resume works
- [ ] PC over Link: the Windows build starts, one room plays
- [ ] Older open lists still count: `Playtest-v0.16.0.md` (sectors, bosses, music)

## Notes
