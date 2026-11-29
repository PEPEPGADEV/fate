# Status

Snapshot of the project; history is in git. Last update: 2026-11-29.

## Where we are

Step 6: Ikki and Zenitsu full kits, rebuilt & batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `.agents/rules/map.md`), all 4 Masters & Seals
(`Loadouts`), Rounds & Economy (`RoundState`, Grail, Relics), 9 Base Shop items, Kiritsugu's Black Market
(`BlackMarketState`, `BlackMarketPanel`), `fate-standalone` MOBA HUD (`HudChrome.cs`, `HudMinimap.cs`,
`HeroPanel`, `DuelTopBar`, `MatchMenu`), hardware cursors & hover outline (`GameCursor`,
`HoverOutlineRenderFeature`), and optimized CPU/GPU VFX runtime (`VfxPlayer`) work across Core, Net, VFX,
and View (`Assets/Scenes/SampleScene.unity` remains flat fallback).

## Last session (2026-11-29)

- Optimized Fuyuki map, URP, and shaders (`FuyukiMapOptimizer`, `Assets/Fbt/View/Map/Shaders/FbtMapCommon.hlsl`,
  `Assets/Fbt/View/Map/Shaders/FuyukiBuilding.shader`, `MapWorld`, `MapSky`, `Assets/Settings/PC_RPAsset.asset`,
  `Assets/Settings/PC_Renderer.asset`): fixed Forward+/SSAO screen-UV bug, 12/12 SRP Batcher shaders, Early-Z on
  `Assets/Fbt/View/Map/Shaders/Tinted.shader`, half-res Depth SSAO, 2 shadow cascades (42 m), merged untextured
  building submeshes + chunked mega-meshes/trees (`3,612 -> 1,338` draw calls, `4,757 -> 732` renderers,
  `3,687 -> 0` MPBs, night CityEast CPU `4.39 -> 1.38` ms), and OBB + 4x4 Bayer dither building fade.
- Cut Core/Net/View/VFX allocations & spikes: O(1) `Ikki*.Of` & `AbilityVisual.BoostOf` slot lookups,
  `Simulation.IssueMove` 1-segment fast-path + held-RMB throttle + `MapNavGrid.TraceSegment` fast-path,
  scissored `HoverOutlineRenderFeature` composite, cached HUD timer strings, and `VfxPlayer` thread threshold.
- Added MOBA hardware cursors (`GameCursor`), R8 silhouette hover outline + 3D capsule picking
  (`HoverOutlineRenderFeature`, `PlayerInput`), and terrain-projected ground click indicators (`GameHud`).
- Rejected: `isReadable = false` on source `.asset` map meshes (breaks Editor `FuyukiNavBaker` /
  `FuyukiStairsBuilder` / `FuyukiGroundBaker`) and R8 format on `tex_066.png` (swizzles `.g = 0` in
  `Assets/Fbt/View/Map/Shaders/FuyukiGround.shader`).

## Not committed

None.

## Open threads, in order

1. User verifies Fuyuki dither building fade, Day/Sunset/Night lighting + SSAO, cursors/hover outline, and Shop/Rounds/Masters in Play Mode.
2. Port third hero (Nanaya) or hook Ikki F/book particles; tune `MapMetadata.SecretShop` and 1280x720 HUD spacing if needed.
