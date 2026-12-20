# Status

Snapshot of the project; history is in git. Last update: 2026-12-20.

## Where we are

Steps 1–7 done: 11 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (`HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), **Bruno Bucciarati**
`Loadouts.Bruno` (`Loadouts.BrunoStand`, `ItemId.BrunoRelic`, `TalentCatalog.BrunoTree`), and **Kishibe Rohan**
`Loadouts.Rohan` (`Loadouts.RohanStand`, `CommandBookPanel`, `ItemId.RohanRelic`, `TalentCatalog.RohanTree`)) + sandbox
**Tohno Shiki** (`Loadouts.TohnoShiki`) + contributed hero **Valencina** (`Loadouts.Valencina`, 14 talents, `TalentVisuals.ValencinaSwords.cs`); all 11 playable Servants have 14-node custom emblem trees via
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

## Last session (2026-12-21)

- **Valencina merged onto `0.6.17`** (kit in `docs/ABILITIES.md`, choices in `docs/DECISIONS.md`): shared hooks `CombatHooks.cs`,
  `SimulationHits.cs`, `StatusEffects.cs` (`BurnModifier`), `RhythmScale.cs`; her views in `Assets/Fbt/View/Heroes/Valencina/`.
  Contrappunto: a read inside a series takes E off cooldown and loads the drum (`ValencinaCue.Reload`).

- **Codebase audit fixes, shared abstractions & agent guardrails** (`StandControllerAbility.cs`, `ChargePool.cs`,
  `SharedStatusModifiers.cs`, `ViewRuntimeUtils.cs`, `HudAssets.cs`, `RasterEmblemCompositor.cs`,
  `MeshClusterUtils.cs`, `RohanSharedVfxAssets.cs`, `TohnoQteChoreographyShared.cs`, `SimTest.cs`,
  `AuditRefactorRegressionTests.cs`, `ApiIndexGenerator.cs`, `DocsFreshnessTests.cs`):
  fixed Core/Net P0 bugs (Bruno `Simulation.CanGrabEnemy`/clash guards, `Simulation.HasBlockingDefense`, `HeiW`/`HeiDaggerNetwork`
  `IChargeAbility.RefillCharges`, `HeiF` shield, `StandControllerAbility` stunned-leash cap, `VespaW` CDR, Duel item stacking,
  `GameNet` session reset & test spawns), View/HUD/Map GPU leaks (`GameHud` `IHudModal`, `HudModifiers`, `UnitViews` disposal,
  `UnitViews.LeiHengFx.cs`, `UnitViews.Billy3pKnife.cs`, `DuelZoneView`, `MapWorld` raycast dedup), expanded `API_INDEX.md` coverage,
  and added zero-impl interface + `UnitViews` partial-count guardrails in `DocsFreshnessTests`.
- **Kishibe Rohan & Bruno (`0.6.17`)** (`RohanR.cs`, `RohanT.cs`, `RohanStand.cs`, `RohanBookCommand.cs`, `CommandBookPanel.cs`,
  `DuelTopBar.cs`, `GameSettings.cs`, `PlayerInput.cs`, `BrunoD.cs`, `UnitViews.BrunoQ.cs`, `PatchNotesPanel.cs`):
  non-targeted LVL 2 `RohanR` Stand dash, `RohanT.CancelDelay` (`0.5` s), weighted Command Book hand, `RohanTalents.HarmfulArt`
  15 s global top-bar D casting, `RohanTalents.BeneficialArtDuration` (`15` s) self-cast, `GameSettings.LockCommandBookWhenFull`;
  reverted `BrunoD.EnterDuration` `0.50` s, removed enter stun immunity, fixed `UnitViews.BrunoQ.cs` round-reset ring cache.
- **Counter thresholds, Hei, Kiritsugu & items (`0.6.17`)** (`LiShuwenF.cs`, `MetalBatT.cs`, `RicardoF.cs`,
  `MasterKiritsugu.cs`, `HitogamiRat.cs`, `SimulationItems.cs`, `PatchNotesPanel.cs`):
  cumulative counter triggers (`>= 150` total), Kiritsugu kill gold gated to upgraded Master, `ItemId.HitogamiRat` (`4500` g / `5` s poison),
  and `ItemId.BigBob` team `60` s CD + `30` s lifetime.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
