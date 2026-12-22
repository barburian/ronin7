# Game Art Principles

## Ronin7 specifics

- **Locations:** source art under `Assets/Ronin7/Art/`; prefabs under `Assets/Ronin7/Prefabs/`
  (roguelike enemies in `Prefabs/Roguelike/Enemies/`); runtime-loaded assets under `Resources/`.
- **Editor tooling first:** menu `Tools/Space Samurai/Art/` builds biome kits, room shells, skies,
  boon icons, UI fonts, combat VFX and characters. Reuse these before writing new generators.
- **Characters:** AI image to 3D mesh (Tripo), then the rig menus for walk/talk. Not the old
  primitive-block generator.
- **UI:** roguelike panels are TextMeshPro Rajdhani via `UiKit`.
- **VR scale:** 1 unit = 1 m, always. Silhouettes must read at in-headset distance.
- **Batching-friendly:** shared materials tinted via `RendererTint` (MPB), not per-object instances.
- **Visual changes need a render:** run the `quest-render-check` skill on the whole arena at both tiers.
