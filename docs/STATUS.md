# Status

Snapshot of the project; history is in git. Last update: 2026-11-30.

## Where we are

Steps 4–7 done (2026-11-29): Ikki & Zenitsu kits, batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`), 4 Masters & Seals (`Loadouts`), Rounds & Economy
(`RoundState`, 5 s `RoundState.InBuyPhase`, Grail, Relics, `Simulation.Rematch`), 9 Base Shop items,
Kiritsugu's Black Market (`BlackMarketState`, `BlackMarketPanel`), lobby & two-stage draft + pause/reconnect
(`GameNet`, `LobbyPhase`, `MatchMenu`), fog of war (`MapNavGrid.HasLineOfSight`, `MapNavGrid.CliffSightHeight`,
`Simulation.IsVisibleToTeam`, `FogOfWarView`), MOBA HUD & inspection (`HeroPanel`, `DuelTopBar`,
`ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`), outline/cursors (`HoverOutlineRenderFeature`,
`Assets/Fbt/View/HoverOutline.shader`, `GameCursor`), F10 dummy & hitboxes (`TrainingDummyState`,
`GameNet.ShowHitboxes`), Source 2 `.vpcf` & WC3 `.mdx` VFX (`VfxPlayer`, `MdxInstance`, `Wc3MdxImporter`),
`ViewClock` time scaling, and split EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-11-30)

- Overhauled Fuyuki South River, SW Miyama / School Campus, and Ryuudou Temple Precinct
  (`FuyukiSouthRiverBuilder`, `FuyukiSWParkBuilder`, `FuyukiRyuudouBuilder`, `FuyukiStairsBuilder`,
  `FuyukiGroundBaker`, `Assets/Scenes/Fuyuki.unity`, `Assets/Data/Resources/Maps/fuyuki.nav.bytes`,
  `MapNavigationTests`): triple-arch canal footbridge & railings/lamps, smoothed SW road/wires & walled
  School athletic court, and `2.56 / 5.12 / 7.68 m` Ryuudou bastions, enclosed stairs, & temple courtyard.
- Completed 20-point codebase audit & cleanup across `Fbt.Core`, `Fbt.Net`, `Fbt.Vfx`, `Fbt.View`,
  `Fbt.Tools`, and `Packages/manifest.json`: polymorphic `Ability`/`Modifier` hooks & `DashTerrainMode`,
  monotonic `Unit.CastSeq`/`SimEventKind.CastCancel` & `Unit.ExecuteSeq`/`Unit.DashEndSeq`,
  `InputBroadcast.MatchEpoch` filtering, `Simulation.Paused` view freeze, fog-of-war leak fixes across
  `UnitViews`/`HeroPanel`/`DuelTopBar`/`ScoreboardPanel`, role-organized `Fbt.Vfx` operators with
  worker-safe `RenderTrails` & `IReusableState` pooling, `IUnitLoadoutView` split, deduplicated
  `FuyukiMeshGen`/`FuyukiDistrictUtils` + `Kv3.ParseValue` + `VfxClosureAuditHelper`, and 3 packages removed.

## Not committed

Nothing.

## Open threads, in order

1. Play Mode visual/feel check of Lobby/Draft, Buy-Time & `ScoreboardPanel`, Fog of War & status FX, and F10 Smart Dummy + Hitboxes.
2. Port third hero (Nanaya) or remaining Ikki book particles when requested; tune `MapMetadata.SecretShop` and 1280×720 HUD spacing if needed.
