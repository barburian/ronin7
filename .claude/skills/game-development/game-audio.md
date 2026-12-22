# Game Audio Principles

## Ronin7 specifics

- **Routing:** everything goes through `Audio/AudioDirector.cs` and the `Audio/Ronin7.mixer` groups
  (Master/Music/SFX/Ambience/UI, exposed dB params, -6 dB / 0.3 s music duck). No raw
  `AudioSource.Play` scattered in gameplay code.
- **Music:** explore/combat/boss crossfade per sector, chosen by the pure `MusicFor(kind, sector)`.
  All 9 loops and 15 cues are synthesized by `ProceduralMusicSynth` (user decision: synth
  placeholders, no licensing yet).
- **Combat juice:** impact reads through audio + `Haptics` + reticle hit-confirm, never camera shake.
  Tune timing and mix levels in-headset.
- **Quest import settings** apply to all clips. Use 3-5 variations per recurring combat sound.
- **Spatialization:** enemy and projectile sounds are 3D; music/UI stay non-diegetic.
