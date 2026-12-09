# Status

Snapshot of the project; history is in git. Last update: 2026-12-09.

## Where we are

Steps 1–7 done: all 6 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat) with full `Q W E D F R T G`
kits & 14-node talent trees (`TalentCatalog`, fullscreen `TalentTreePanel`), batch-optimized Fuyuki
(`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`,
`CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics,
`Simulation.Rematch`, 12 Base Shop items incl. `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` &
`ItemId.DoomShroom`, ward stock pools,
`BlackMarketState` incl. `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline
60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage
& podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`,
`PatchNotesPanel`, `DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`,
`DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`, `ContractTargetPanel`), outline/decals/Sumi-E
(`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-09)

- **Pure offline Polygon & verified lobby host bind** (`GameNet.cs`, `GameNet.Lobby.cs`, `GameHud.cs`, `MatchMenu.cs`,
  `MatchPodiumOverlay.cs`, `ScoreboardPanel.cs`, `LayerAuditFixTests.cs`): made `GameNet.StartQuickPlay` run fully
  offline (`GameNet.IsSoloSandbox`, zero FishNet sockets/ports, direct local match/lobby actions, `GameNet.IsSessionActive`
  & `GameNet.IsHostAuthority`, `"ПОЛИГОН"` HUD badge, hidden `"НОВЫЙ ДРАФТ"` button), removed quick-join opponent hijack,
  and verified `GameNet.StartLobbyRoom` server-socket bind before connecting the local client.
- **Balance sweep, real top-bar team colors, spectator perspective & custom HP bar colors** (`Items.cs`,
  `BlackMarketState.cs`, `SimulationItems.cs`, `RoundState.cs`, `MasterIlyasviel.cs`, `Modifier.cs`, `Ikki.cs`,
  `ZenitsuCombo.cs`, `HudChrome.cs`, `HudStyleEngine.cs`, `GameSettings.cs`, `SettingsMenu.HealthBarColors.cs`,
  `DuelTopBar.cs`, `UnitBars.cs`, `GameHud.cs`, `GameHud.Overlays.cs`, `HudMinimap.cs`, `ItemVisuals.cs`,
  `PatchNotesPanel.cs`): tuned `ItemId.DanteClock` (`BlackMarketTier.Purple`, `10000` g, `90` s CD, basic-dispellable),
  added basic buff dispel to targeted `ItemId.PigBrick`, stopped `ItemId.ZelretchSword` self-refresh, doubled
  `ItemId.DoomShroom` damage (`1600`/`500`), set `ItemId.CraftBeer` to `2000` g / `30` s CD, set `ItemId.VanishStep` fade to `1` s, cut
  `RoundState.GrailStatBonus` to `10`, reworked `IlyasvielBlessing` (`15`/`25` s, `+10%`/`+20%`, `+1` LVL upgraded
  only), removed `IkkiTalents.CursedShura` heal lock, capped Zenitsu dash speeds (`3800`), added per-role
  `HealthBarTeam` color customization + `GameSettings.AllyHealthBarMatchesOwn`, switched `DuelHeaderChrome`/top-bar/zone
  labels to real `Unit.Team` colors, and added `HudChrome.SpectatorTeam` switcher.
- **Zenitsu & Metal Bat balance** (`zenitsu_abilities.kv.txt`, `ZenitsuTalents.cs`, `ZenitsuD.cs`, `ZenitsuT.cs`,
  `PlayerInput.Vector.cs`, `Simulation.cs`, `MetalBatModifiers.cs`, `MetalBatTalents.cs`, `MetalBatD.cs`, `MetalBatQ.cs`,
  `MetalBatW.cs`, `MetalBatR.cs`, `MetalBatTests.Spirit.cs`): removed `ZenitsuTalents.EndlessMarkLightningStun`, raised
  Q/W/E CD (`20` s), R/T `LVL 2`, nerfed `ZenitsuD` (`1.3125×`), added `ZenitsuD.BasePassiveChargePerSecond` (`0.1/s`),
  distant `ZenitsuT` pre-windup re-aim; `Simulation.ForceKill` (`preventRevive: true`) cancels `DanteClockModifier` on
  `MetalBatUndyingModifier` death, removed `MetalBatTalents.HeavyAlloy` HP, gated W/R airborne shields on
  `MetalBatTalents.PitchKing`, `MetalBatDHeavyBall` refreshes `MetalBatQ` (`1.2×` STR), locked `MetalBatQ`/`MetalBatR` aim.
- **Fuyuki render optimization & low-latency netcode** (`FuyukiMapOptimizer.cs`, `FogOfWarView.cs`, `Prediction.cs`,
  `RemoteInterpolation.cs`, `SnapshotCompression.cs`, `GameNet.cs`, `PlayerInput.cs`, `DoomShroomTests.cs`): static
  batching/shadow proxies, 60 Hz server timeline, pre-tick `PlayerInput`, immediate discrete sends + LateUpdate flush, LZ4
  `SnapshotCompressor`, `GameSettings.HoldChargeRelease`, `IkkiEE` defense bypass, and `ItemId.DoomShroom`.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, and `ProjectSettings/` untouched.

## Open threads, in order

1. MPPM / 2-PC feel check of Unified Server Timeline netcode (zero rollback teleports on knockbacks/dashes, click responsiveness at 40–100 ms RTT, honest `0 ms` host / real RTT client ping in HUD, projectile smoothness, and 120–240 FPS reticle tracking).
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; port next hero when requested.
