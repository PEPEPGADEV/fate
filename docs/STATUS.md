# Status

Snapshot of the project; history is in git. Last update: 2026-12-14.

## Where we are

Steps 1–7 done: 10 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (full `Q W E D F R T G`, `HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), and
**Bruno Bucciarati** `Loadouts.Bruno` with Sticky Fingers `Loadouts.BrunoStand`, full `Q W E D F R T G` kit & 14-node
`TalentCatalog.BrunoTree`); all 10 Servants have 14-node custom emblem trees via `TalentCatalog`/`TalentTreePanel`/`TalentVisual`,
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNavGrid.DynamicProps.cs`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`,
Rin `RinBoundedField`, Illya upgraded R `HeraclesCharge`, Shirou stages 1–7 + 4 mega-items), Rounds & Economy
(`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics, `Simulation.Rematch`, 13 Base Shop items
incl. `ItemId.Kaleidoscope`, `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` & `ItemId.DoomShroom`, `BlackMarketState`
incl. `ItemId.Squash`, `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline 60 Hz netcode
(`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium (`MatchMenu`,
`LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`, `PatchNotesPanel.Archive.cs`,
`DescriptionBlocks`), FoW (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`,
`DeathRecapPanel`, `MapPingController`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `UnitBars.ChargeBar.cs`,
`UnitBars.RoundRule.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`, `StrictRulesPanel`),
outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`Assets/Fbt/View/Resources/NoirAim.shader`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines (`VmdlModelImporter`,
`BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-14)

- **Merged Bruno Bucciarati, Dynamic Prop Nav & Metal Bat/Ricardo into `origin/main`** (`AbilityRoles.cs`,
  `SimulationCombat.cs`, `SimulationOrders.cs`, `SimulationItems.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`,
  `Loadouts.cs`, `Modifier.cs`, `UnitBars.cs`, `PatchNotesPanel.cs`, `Assets/Scenes/Fuyuki.unity`): integrated full
  Bruno kit (`BrunoQ`, `BrunoW`, `BrunoE`, `BrunoStandBarrier`, `BrunoD`, `BrunoR`, `BrunoT` / `BrunoTArrivederci`,
  `BrunoCombo`, `BrunoTalents`, `MapNavGrid.DynamicProps.cs`, Metal Bat/Ricardo `>= 75` counter threshold) with
  `origin/main` (Hei rework/balance, Rin `RinBoundedField`, Shirou mega-items, `DeathRecapPanel`, pings/transfers,
  `AbilityRoles.cs`).
- **Bruno Arrivederci Interrupt & Kit/Talent Polish** (`Bruno*.cs`, `BrunoStand.cs`, `UnitViews.Bruno*.cs`,
  `Bruno*Tests.cs`): Stand idle/anchor cleanup on Arrivederci/T/R abort, 3 sequential `BrunoE` rifts (`0.10` s
  stagger), `0.50` s `BrunoZipperMarkModifier.DetonateGraceRemaining`, and Metal Bat post-death `mesh_bat_dropped` fix.
- **Hei Rework/Balance, Rin Bounded Field & Shirou Mega-Items** (`Hei*.cs`, `MasterRin.cs`, `Items.cs`,
  `SimulationMatch.cs`, `RinBoundedFieldView.cs`, `DeathRecapPanel.cs`, `MapPingController.cs`): Red 1 Shadow R `1000` u
  outer ring / `450` u auto-electrify, separate `HeiFAirVolley` `30` s CD, `RinBoundedField` breakable sectors & `70/60` s
  CD, 4 Shirou mega-items, Death Recap, and team pings/transfers.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Add **Bruno Bucciarati** relic (when designed) + in-game visual/feel verification of Bruno kit & all 14 talents.
2. Playtest & 2-player MPPM feel/FoW check of **Bruno**, **Hei**, **Rin F**, **Shirou mega-items**, **team pings/transfers**, and Unified Server Timeline.
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
