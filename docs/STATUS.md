# Status

Snapshot of the project; history is in git. Last update: 2026-12-14.

## Where we are

Steps 1–7 done: 10 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (full `Q W E D F R T G`, `HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), and
**Bruno Bucciarati** `Loadouts.Bruno` with Sticky Fingers `Loadouts.BrunoStand`, full `Q W E D F R T G` kit — `BrunoQ`,
`BrunoW`, `BrunoE` / `BrunoEUnzip`, `BrunoStandBarrier`, `BrunoD`, `BrunoR`, `BrunoT` / `BrunoTArrivederci`, `BrunoCombo`,
and all 14 talents: 8 White + 4 Yellow + 2 Red in `BrunoTalents` / `TalentCatalog.BrunoTree`); all 10 Servants have 14-node
custom emblem trees via `TalentCatalog`/`TalentTreePanel`/`TalentVisual`, batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`,
`FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`), 5 Masters & Seals (`Loadouts`, Shirou 1–6),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics, `Simulation.Rematch`,
14 Base Shop items incl. `ItemId.Kaleidoscope`, `ItemId.Squash`, `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` &
`ItemId.DoomShroom`, `BlackMarketState` incl. `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified
server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft +
3D stage & podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`,
`PatchNotesPanel`, `PatchNotesPanel.Archive.cs`, `DescriptionBlocks`), FoW (`FogOfWarView`), 3-style HUD
(`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`,
`UnitBars.ChargeBar.cs`, `UnitBars.RoundRule.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`,
`StrictRulesPanel`), outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`Assets/Fbt/View/Resources/NoirAim.shader`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines (`VmdlModelImporter`,
`BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-14)

- **Bruno Arrivederci Interrupt Stand Cleanup** (`BrunoTArrivederci.cs`, `BrunoStand.cs`, `BrunoT.cs`, `BrunoR.cs`,
  `UnitViews.Bruno.cs`, `UnitViews.BrunoT.cs`, `UnitViews.BrunoR.cs`, `BrunoTTests.cs`): aborting `BrunoTArrivederci`
  (or `BrunoT`/`BrunoR`, or stunning Sticky Fingers) resets `BrunoStandCore.Action` to `BrunoStandAction.Idle` and
  clears `BrunoStandController.AnchorOverrideRemaining`; View clears looping Stand/Bruno action clips on idle/abort.
- **Metal Bat & Ricardo Counter Threshold (`>= 75`) & Metal Bat Red 1 Balance** (`MetalBatT.cs`, `MetalBatTalents.cs`,
  `RicardoF.cs`, `metal_bat_abilities.kv.txt`, `ricardo_abilities.kv.txt`, `PatchNotesPanel.cs`, `MetalBatTests.cs`,
  `RicardoTests.cs`): `>= 75` min damage for `MetalBatTUnbroken.CounterMinDamage` and `RicardoF.CounterMinDamage`
  (incl. `RicardoDFamily`); trimmed `MetalBatTalents.UnbrokenSpirit` max MR (`15% → 10%`) and STR/10 Spirit (`2.5 → 2.0`).
- **Displaced Map-Prop Nav Unblocking & Metal Bat Post-Death Bat Fix** (`MapNavGrid.DynamicProps.cs`, `Simulation.cs`,
  `SimulationProps.cs`, `MapWorld.Obstacles.cs`, `metal_bat.fbtmodel.json`, `Bodygroups.cs`, `UnitViews.StatusFx.cs`,
  `DynamicPropNavTests.cs`): lazy per-`Simulation` nav overlay clears displaced static-prop footprints; fixed
  `mesh_bat_dropped` floating after Metal Bat death/respawn via `Bodygroups.ResetToDefaults`.
- **Bruno E 3-Rift Stagger, `Unzip your ass` Grace & Kit/Talent Audit** (`Bruno*.cs`, `BrunoStand*.cs`,
  `BrunoTalents.cs`, `BrunoTalentModifiers.cs`, `UnitViews.Bruno*.cs`, `Bruno*Tests.cs`): 3 sequential `BrunoE`
  zippers (`0.10` s stagger), `0.50` s `BrunoZipperMarkModifier.DetonateGraceRemaining`, all 14 Bruno talents,
  Magical Q/W damage, `BrunoStandBarrier` shatter fix, and portal/talent edge cases.

## Not committed

- Untracked Bruno assets/VFX/Core/View/tests (`Assets/Art/Heroes/bruno/`, `Assets/Art/Audio/Resources/Audio/Bruno/`,
  `Assets/Data/Resources/npc/heroes/bruno/`, `Assets/Fbt/Core/Heroes/Bruno/`, `BrunoTalents.cs`, `Bruno*Vfx*`,
  `UnitViews.Bruno*.cs`, `UnitBars.ChargeBar.cs`, `HudModifiers.Bruno.cs`, `BrunoStandBarrier.shader`,
  `AbilityVisuals.Bruno.cs`, `TalentVisuals.Bruno.cs`, `Bruno*Tests.cs`), `MapNavGrid.DynamicProps.cs`,
  `DynamicPropNavTests.cs` + Core/View/model/doc edits.
- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, and `ProjectSettings/`.

## Open threads, in order

1. Add **Bruno Bucciarati** relic (when designed) + in-game visual/feel verification of Bruno kit & all 14 talents.
2. 2-player MPPM feel & FoW check of **Bruno**, **Hei**, **Ricardo**, **Billy the Kid**, and Unified Server Timeline.
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
