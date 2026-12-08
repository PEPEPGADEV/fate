# Status

Snapshot of the project; history is in git. Last update: 2026-12-08.

## Where we are

Steps 1–7 done: all 6 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat) with full `Q W E D F R T G`
kits & 14-node talent trees (`TalentCatalog`, fullscreen `TalentTreePanel`), batch-optimized Fuyuki
(`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`,
`CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics,
`Simulation.Rematch`, 12 Base Shop items incl. `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` &
`ItemId.DoomShroom`, ward stock pools,
`BlackMarketState` incl. `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline
60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage &
podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`,
`DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`,
`ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`, `ContractTargetPanel`), outline/decals/Sumi-E
(`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-08)

- **Customizable Health Bar Colors & Real Top-Bar Team Colors (`GameSettings.cs`, `GameSettings.Storage.cs`,
  `HudBars.cs`, `HudStyleEngine.cs`, `UnitBars.cs`, `DuelTopBar.cs`, `GameHud.Overlays.cs`, `SettingsMenu.cs`,
  `SettingsMenu.Tabs.cs`, `SettingsMenu.HealthBarColors.cs`, `GameHud.uss`, `GameSettingsTests.cs`)**: added per-role
  (`HealthBarTeam.Own` / `HealthBarTeam.Ally` / `HealthBarTeam.Enemy`) healthbar color customization (defaulting to
  active `HudVisualStyle`) + separate `GameSettings.AllyHealthBarMatchesOwn` toggle with 3-bar `GradientBar` preview,
  swatches & HSV/HEX picker wired into `UnitBars`/`DuelTopBar`; switched `DuelHeaderChrome`, top-bar scores/cards, and
  capture-zone labels to real `Unit.Team` colors (`0` Blue / `1` Red).
- **Metal Bat balance & Undying/Clock (`Simulation.cs`, `MetalBatModifiers.cs`, `MetalBatTalents.cs`, `MetalBatD.cs`,
  `MetalBatQ.cs`, `MetalBatW.cs`, `MetalBatR.cs`, `MetalBatT.cs`, `metal_bat_abilities.kv.txt`,
  `TalentVisuals.MetalBat.cs`, `AbilityVisuals.MetalBat.cs`, `HudModifiers.MetalBat.cs`, `ItemVisuals.cs`,
  `CodexCatalog.cs`, `PatchNotesPanel.cs`, `MetalBatTests.cs`, `MetalBatTests.Spirit.cs`)**:
  `Simulation.ForceKill` (`preventRevive: true`) cancels `DanteClockModifier` on `MetalBatUndyingModifier` death;
  removed `+200` Max HP from `MetalBatTalents.HeavyAlloy`; gated W/R airborne LVL 1 shields on
  `MetalBatTalents.PitchKing`; made `MetalBatDHeavyBall` refresh `MetalBatQ` (`1.2×` STR); locked `MetalBatQ`/`MetalBatR`
  aim on cast start.
- **Zenitsu traits/D-toggle, R knockup, Ikki E–E, Doom Mushroom & Black Market Beer** (`PlayerInput*.cs`, `Ability.cs`,
  `Zenitsu*.cs`, `Ikki.cs`, `VespaD.cs`, `LiShuwenD.cs`, `LeiHengD.cs`, `MetalBatD.cs`, `Items.cs`,
  `BlackMarketState.cs`, `SimulationItems.cs`, `ItemVisuals.cs`, `UnitViews.Events.cs`, `PatchNotesPanel.cs`,
  `CraftBeerTests.cs`, `DoomShroomTests.cs`): fixed `IVectorBounceAbility`/`ZenitsuW` drops, added `ZenitsuD.BeaconRightClick`,
  restored `ZenitsuR` knockup, no-CD-on-interrupt trait, `+5` MS/charge, `0.1` s `ZenitsuCombo` stun, removed `IkkiEE`
  enemy defense check, added `ItemId.DoomShroom` (`5000` g) and Purple-tier `ItemId.CraftBeer` (`6000` g,
  `IUniqueResourceRefillAbility`).
- **Low-latency netcode & Fuyuki/HUD/FoW/Core optimization** (`GameNet.cs`, `PlayerInput.cs`, `Order.cs`,
  `RemoteInterpolation.cs`, `FuyukiMapOptimizer.cs`, `HudChrome.cs`, `FogOfWarView.cs`, `HudAndInputTests.cs`):
  pre-tick `GameNet.BeforeNetworkTick` input sampling, immediate discrete sends + LateUpdate transport flush,
  same-tick `ClientOrderQueue` move coalescing, tighter `RemoteInterpolation` margin, and Fuyuki static batching/shadow proxies.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, and `ProjectSettings/` untouched.

## Open threads, in order

1. MPPM / 2-PC feel check of Unified Server Timeline netcode (zero rollback teleports on knockbacks/dashes, click responsiveness at 40–100 ms RTT, honest `0 ms` host / real RTT client ping in HUD, projectile smoothness, and 120–240 FPS reticle tracking).
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; port next hero when requested.
