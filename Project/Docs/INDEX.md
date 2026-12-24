# Ronin7 — Documentation Index

A map of the project's design, engineering, and narrative docs. Paths are relative to the repo root
(`D:\ronin7`). Ronin7 is a roguelike only: the story campaign, its chapter scenes and the space-flight
layer were removed on 2026-11-16 (Phase 0 of the archived transition plan; the last commit with that
code is tagged `story-campaign-final`).

## Engineering & design (current)

| Doc | What it covers |
|---|---|
| `Project/Docs/Roguelike-Design.md` | Authoritative API contract + amendments for the seeded run mode (rooms, boons, weapons, skills, meta-progression, Training). Read before changing run flow or balance. |
| `Project/Docs/Beta-Plan.md` | **Current plan.** Beta phases B0 to B7 for 0.19.0: 0.18.6 video findings, slow time, ranged attacks and bullets, achievements. |
| `Project/Docs/Beta-Playtest-Checklist.md` | **Headset checklist for 0.19.0.** Short, plain words, most important first. |
| `Project/Docs/Roguelike-Roadmap.md` | Phase plan P0→P14 with per-phase export gates, bug ledger and decisions. The current test baseline lives here and in `CLAUDE.md`. |
| `Project/Docs/Relic-Check-P12.md` | Phase 12: each of the 20 relics measured with and without it, caps, edge cases. |
| `Project/Docs/Playtest-relics.md` | Older relic checklist, merged into `Playtest-v0.18.1.md`. |
| `Project/Docs/Playtest-v0.18.1.md` | **The one open playtest checklist.** Merges everything still owed from v0.16.0, v0.17.0 and the relics. |
| `Project/Docs/Playtest-v0.10.0.md` … `v0.17.0.md` | Older playtest checklists. |
| `Project/Docs/Phase0-Orphan-Report.md` | 2026-11-16 list of `Data/*.asset` and voice clips left unreferenced after the campaign purge. List only; nothing auto-deleted. |
| `Project/Docs/GraphicsRoadmap-GrittyCyber.md` | "Gritty Cyber-Fantasy" graphics direction — VR pipeline settings, the lit-PBR + animated-neon shader family, VFX reuse. Read before adding shaders or re-skinning hero assets. |
| `Project/Docs/ArtDirection-Spec.md` | Art direction brief. |
| `Project/Docs/Store-Prep.md` (+ `StoreShots/`) | Store listing prep and capture notes. |
| `Project/Assets/Ronin7/SETUP_Phase0.md` | Initial project setup guide. |

## Archive (removed systems, closed checklists)

`Project/Docs/Archive/` holds docs that describe systems no longer in the project or checklists that
are closed. Kept for history; do not treat as current.

| Doc | Why archived |
|---|---|
| `Roguelike-Transition-Plan.md` | The story→roguelike plan. Phase 0 (campaign removal) completed 2026-11-16; later phases superseded by `Roguelike-Roadmap.md`. |
| `CHAPTER-BUILD-LEDGER.md` | Chapter scene build ledger; the scenes and builders are gone. |
| `SunNavigation-Design.md` | Space sun-navigation spec; the Ship assembly is gone. |
| `IMPROVEMENT-SUMMARY.md` | July 2026 "Space Samurai" audit pass and handoff checklist. |
| `OrphanMaterials-Report.md` | July 2026 one-off orphan material audit. |
| `Playtest-v0.5.0.md` … `v0.9.0.md` | Closed playtest checklists. |
| `Phase5_Flight_Debug.md`, `Phase6_Loop.md`, `Phase7_Hitbox_Debug.md` | Early-phase debug notes (flight, loop, hitboxes). |

## Narrative

The campaign prose lives in `story ouput/` (note: the folder name is misspelled — left as-is to
avoid breaking references). It is lore reference now; no scene or code consumes it. The in-run
dialogue phase (P14) may draw on it; the removed `ChNNLines.cs` tables can be restored from tag
`story-campaign-final` if needed.

| Doc | What it covers |
|---|---|
| `story ouput/00_STORY_BIBLE.md` | Narrative backbone / canon. |
| `story ouput/STORY_TIMELINE.md` | Chronology across chapters. |
| `story ouput/GAME_STORY_SO_FAR.md` | Running summary of story state. |
| `story ouput/00b_SWORD_AI_RECON.md` | The sword-AI character concept. |
| `story ouput/17_THE_HUB_Kesslers_Ship.md` | Hub location (Kessler's ship) writeup. |
| `story ouput/Ch01..Ch16_*.md` | Chapter prose + matching `*_Dialogue_Script.md` files. |
| `story ouput/README.md` | Narrative folder's own readme. |
| `Project/Assets/Ronin7/Docs/Ronin7_StoryBible.md` | In-project story bible (mirror of the narrative canon). |

> Note: the story bible exists in two places (`story ouput/00_STORY_BIBLE.md` and
> `Project/Assets/Ronin7/Docs/Ronin7_StoryBible.md`). Confirm which is authoritative before editing.
