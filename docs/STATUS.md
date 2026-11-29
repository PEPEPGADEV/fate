# Status

Snapshot of the project; history is in git. Last update: 2026-11-29.

## Where we are

Step 6: Ikki and Zenitsu full kits, rebuilt Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiNavBaker`,
`MapNavGrid`, `.agents/rules/map.md`), all 4 Masters & Seals (`Loadouts`), Rounds & Economy (`RoundState`,
Grail, Relics), 9 Base Shop items, Kiritsugu's Black Market (`BlackMarketState`, `BlackMarketPanel`),
`fate-standalone` procedural MOBA HUD (`HudChrome.cs`, `HudMinimap.cs`, `HeroPanel`, `DuelTopBar`,
`MatchMenu`), and optimized CPU/GPU VFX runtime (`VfxPlayer`, `VfxPlayer.Workers.cs`) work in Core, Net,
VFX and View (`Assets/Scenes/SampleScene.unity` remains flat fallback).

## Last session (2026-11-29)

- Ported `fate-standalone` HUD & lobby layout (`HudChrome.cs`, `HudMinimap.cs`, `DuelTopBar.cs`,
  `HeroPanel*.cs`, `MatchMenu.cs`, `GameHud.uxml`/`GameHud.uss`, `HudAndInputTests`), keeping circular
  radial-sweep buff icons and 2D portraits (`ikki_portrait.png`).
- Optimized VFX runtime & Zenitsu W/G (`Ribbons.cs`, `SpriteCard.cs`, `Noise.cs`, `ParticleBuffer.cs`,
  `ParticleSystem.cs`, `VfxPlayer.cs`, `VfxPlayer.Collect.cs`, `VfxPlayer.Workers.cs`, `VfxModelDrawer.cs`,
  `VfxRenderFeature.cs`, `ParticleSpritecard.shader`, `UnitViews.Zenitsu.cs`, `RendererTests`):
  invisible/zero-radius ribbon culling, `RenderRopes.TryShareGeometry`, persistent zero-alloc worker pool
  with per-worker fill buffers, `SpriteCard.UpdateDynamicUniforms` partial property blocks, conditional
  RenderGraph depth/color inputs, single-tap sheetless sampling, and 42-instance Zenitsu G pool/audio
  prewarm (Zenitsu W: 146 -> 276 FPS; Zenitsu G flight: 49 -> 75 FPS in dual-camera editor, ramp GC -95%).
- Rejected: `.NET` Parallel.For on Mono (Task GC + wakeup stalls), per-node fill pool (745-slot bloat),
  and cross-effect ALPHA batching / vertex-color overbright (breaks `m_flDepthSortBias` and gamma shading).

## Not committed

None.

## Open threads, in order

1. User verifies the new HUD/minimap, Zenitsu W/G performance, Shop/Black Market, Rounds, Masters, and rebuilt Fuyuki districts in Play Mode.
2. Tune `MapMetadata.SecretShop` and 1280x720 HUD spacing if needed; port Nanaya or hook Ikki F/book particles.
