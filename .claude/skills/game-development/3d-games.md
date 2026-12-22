# 3D Game Development

## Ronin7 specifics

- **Pipeline:** URP on Unity 6000.5.x. Two quality tiers: `Mobile_RPAsset` (quality 0, Quest) and
  `PC_RPAsset` (quality 1, PCVR). 4x MSAA on both. Far clip 300 m in boot/arena.
- **Budgets:** `Editor/Perf/PerfBudget.cs` holds the limits (Quest 3: 175 draws / 50 SetPass /
  800k tris / 200 particles; PCVR 600 / 150 / 3M / 800). Measure with `PerfBudgetProbe`, see the
  `quest-render-check` skill.
- **Batching:** runtime tinting goes through `Core/RendererTint.cs` (MaterialPropertyBlock), so
  instances stay batched. Never create per-instance material clones.
- **Materials reality:** ~288 orphaned material variants exist; regenerable via
  `Editor/Art/ArtGenerationMenu`. Don't auto-delete them.
- **Pooling:** use `ProjectilePool` (O(1) double-return guard); never `Instantiate`/`Destroy` in
  combat hot loops. Quest-tier decorative lights gate on `LightBudget.ShouldAnimate`.
- **Colliders:** zero MeshColliders in the project (all primitive). Reject any import that adds one
  (e.g. FBX "Generate Colliders").
