# Status

Snapshot of the project; history is in git. Last update: 2026-12-15.

## Where we are

Steps 1–7 done: 10 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (full `Q W E D F R T G`, `HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), and
**Bruno Bucciarati** `Loadouts.Bruno` with Sticky Fingers `Loadouts.BrunoStand`, full `Q W E D F R T G` kit,
`ItemId.BrunoRelic` & 14-node `TalentCatalog.BrunoTree`); all 10 Servants have 14-node custom emblem trees via `TalentCatalog`/`TalentTreePanel`/`TalentVisual`,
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

## Last session (2026-12-15)

- **Ricardo R invulnerability removal & flight defense** (`RicardoR.cs`, `RicardoModifiers.cs`, `SimulationCombat.cs`,
  `UnitViews.Ricardo.cs`, `UnitViews.RicardoVfx.cs`, `HudModifiers.cs`, `AbilityVisuals.Ricardo.cs`, `CodexCatalog.cs`,
  `PatchNotesPanel.cs`, `RicardoInteractionTests.cs`): removed invulnerability from both Ricardo and the grabbed victim
  during `RicardoR` `RicardoRStage.SkyCarry`/`RicardoRStage.Dive` (replaced with a breakable `360°` LVL 2 `DefenseModifier`
  with `DefenseModifier.BypassedByUnitTarget = true` interrupted by LVL `3+` pierce, unit-targeted stun/knockback,
  displacement, or death), ordered higher-LVL pierce before `DefenseModifier.BypassedByUnitTarget` in
  `SimulationCombat.cs`, and updated `0.6.6`.
- **Bruno `BrunoTalents.FreeTaxi` ally portal interaction fix** (`AbilityRoles.cs`, `BrunoD.Talents.cs`,
  `BrunoTalentModifiers.cs`, `SimulationOrders.cs`, `PlayerInput.cs`, `PlayerInput.Overlays.cs`, `UnitViews.Bruno.cs`,
  `UnitViews.BrunoTalents.cs`, `PatchNotesPanel.cs`, `BrunoTalentTests.cs`): preserved `BrunoAllyPortalPhase.Approaching`
  across repeated RMB/A-clicks, wired `IAllyGroundZoneInteractAbility.AcceptsAllyAttackMoveFallback` so A-click enters
  portals for allies like Bruno, added ally portal hover/approach/A-armed hint rings, and updated `0.6.6`.
- **Bruno F (`BrunoD`) portal-count cast charges & Ricardo F cooldown** (`BrunoD.cs`, `BrunoD.Talents.cs`,
  `bruno_abilities.kv.txt`, `BrunoTalents.cs`, `RicardoF.cs`, `ricardo_abilities.kv.txt`, `UnitViews.Bruno.cs`,
  `AbilityVisuals.Bruno.cs`, `TalentVisuals.Bruno.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `BrunoTests.cs`,
  `BrunoTalentTests.cs`, `RicardoTests.cs`): gave `BrunoD` cast charges equal to `BrunoD.EffectiveMaxZippers`
  (`3` base, `4` with `BrunoTalents.DeepPocket`, `6.0` s restore, `0.25` s inter-cast CD), raised `RicardoF`
  cooldown `15.0 → 18.0` s, and updated `0.6.6`.
- **Added Bruno Bucciarati personal relic & full shared-HP AoE audit** (`Items.cs`, `BrunoCombo.cs`, `hero_relics.kv.txt`,
  `ItemVisuals.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `PatchNotesPanel.Archive.cs`, `item_bruno_relic.png`,
  `SimulationCombat.cs`, `Simulation.cs`, `Dash.cs`, `BrunoStandBarrier.cs`, `Vespa*.cs`, `LiShuwenE.cs`, `LeiHeng*.cs`,
  `MetalBatD.Props.cs`, `Billy*.cs`, `RicardoR.cs`, `Hei*.cs`, `BrunoW.cs`, `BrunoTalentModifiers.cs`, `Bruno*Tests.cs`):
  wired `ItemId.BrunoRelic` with «извините» pig icon (`0.6.6`, archived `0.6.5`), unified `Simulation.ApplyDamage` + `BrunoStandBarrier`
  same-tick 50/50 split & friendly-fire `ItemId.FatePig`, consolidated shared-HP Burn/Tremor/Bleed/ZipperMark pools via
  `Simulation.TryClaimSharedPairDebuff`, skipped self-partner knockback collisions & staggered double wall/prop slams, and
  fixed multi-hit partner leaks across all 10 Servants.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. In-game visual/feel verification of **Bruno Bucciarati** kit, `ItemId.BrunoRelic`, & all 14 talents.
2. Playtest & 2-player MPPM feel/FoW check of **Bruno**, **Hei**, **Rin F**, **Shirou mega-items**, **team pings/transfers**, and Unified Server Timeline.
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
