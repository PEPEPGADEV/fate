# Status

Snapshot of the project; history is in git. Last update: 2026-12-20.

## Where we are

Steps 1–7 done: 11 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), and **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`)) + sandbox
**Tohno Shiki** (`Loadouts.TohnoShiki`); all 11 playable Servants have 14-node custom emblem trees via
`TalentCatalog`/`TalentTreePanel`/`TalentVisual`,
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNavGrid.DynamicProps.cs`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`,
Rin `RinBoundedField`, Illya `HeraclesCharge`, Len `LenSleepOrb`/`LenSnowstorm`, Shirou stages 1–7 + 4 mega-items),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Round 8/16 `DuelState` event,
Relics, `Simulation.Rematch`, 13 Base Shop items incl. `ItemId.Kaleidoscope`, `ItemId.DustOfAppearance`,
`ItemId.TeterivBeer` & `ItemId.DoomShroom`, `BlackMarketState` incl. `ItemId.Squash`, `ItemId.HitogamiRat`, `ItemId.BlinkDagger`,
`ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline 60 Hz sim / 30 Hz snapshot netcode (`GameNet`, `ClientPrediction`,
`RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium (`MatchMenu`, `LobbyStagePreview`,
`MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`, `PatchNotesPanel.Archive.cs`,
`DescriptionBlocks`), FoW (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`,
`DeathRecapPanel`, `MapPingController`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `UnitBars.ChargeBar.cs`,
`UnitBars.RoundRule.cs`, `UnitBars.ConditionBar.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`,
`StrictRulesPanel`), outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`GameCursor`), F10 dummy (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`),
Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-20)

- **Full codebase audit, P0 bugfixes & deduplication** (`StandControllerAbility.cs`, `ChargePool.cs`,
  `SharedStatusModifiers.cs`, `ViewRuntimeUtils.cs`, `HudAssets.cs`, `RasterEmblemCompositor.cs`,
  `MeshClusterUtils.cs`, `RohanSharedVfxAssets.cs`, `TohnoQteChoreographyShared.cs`, `SimTest.cs`,
  `AuditRefactorRegressionTests.cs`, `PatchNotesPanel.ArchiveLegacy.cs`):
  - Fixed Core/Net bugs: 5× Bruno `Simulation.CanGrabEnemy` LVL checks + `BrunoR` clash guards,
    `LeiHengD`/`MetalBatT.cs`/`RicardoF` `Simulation.HasBlockingDefense`, `HeiW`/`HeiDaggerNetwork`
    `IChargeAbility.RefillCharges` Zelretch CD refund, `HeiF` shield source + removal, `RohanStandController` stunned-leash cap,
    `VespaW` CDR scaling, Duel `Simulation.TryGiveItemToUnit` stacking, `GameNet` session-reset / `GameNet.SpawnTestEnemy` / `GameNet.CanAdjustPreviewSpeed`.
  - Fixed View/HUD/Map leaks & bugs: `GameHud` `IHudModal` registry + OnDisable glass-shatter leak,
    per-frame `Resources.Load` in `HudModifiers`/`GameHud.Overlays.cs`, `UnitViews.LeiHengFx.cs` D-proc cache,
    `UnitViews.Billy3pKnife.cs` mirror-match cache + 10 static GPU disposal hooks in `UnitViews`,
    `DuelZoneView` shader fallback & `DuelZoneView.Dispose`, `TohnoQteChoreographyShared.cs` hit-stop parity, `MapWorld` 5× raycast dedup,
    `FuyukiDistrictUtils.KnownDistrictSuffixes` NE suffix + map builder/VFX/dead-code cleanup, `DocsFreshnessTests` (`Loadouts.SandboxHeroes`).
- **Cumulative counter thresholds (`0.6.16`)** (`LiShuwenF.cs`, `MetalBatT.cs`, `RicardoF.cs`, `PatchNotesPanel.cs`):
  `LiShuwenF` (`>= 50` / `>= 150`), `MetalBatTUnbroken` & `RicardoF` (`>= 75` / `>= 150`) accumulate sub-threshold hits.
- **Kishibe Rohan (`0.6.16`), Billy/Big Bob/Hei/`ItemId.HitogamiRat`, Tohno Shiki QTE & Pure Nanaya F/W/Q2/E2**:
  14 Rohan talents & `MangaDraw.shader`; `ItemId.BigBob` locked in `DuelState`, `ItemId.HitogamiRat`; 12-act QTE & Pure Nanaya kit.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
