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

- **Ricardo balance & `RicardoTalents.StrictRules` rework + Bruno `0.6.7` polish** (`ricardo_abilities.kv.txt`,
  `RicardoTalents.cs`, `RicardoD.cs`, `RicardoDForms.cs`, `Ability.cs`, `StrictRulesPanel.cs`, `BrunoD.Talents.cs`,
  `BrunoE.cs`, `BrunoTalents.cs`, `UnitViews.BrunoTalents.cs`, `BrunoZipperVfx.cs`, `PatchNotesPanel.cs`,
  `Ricardo*Tests.cs`, `BrunoTalentTests.cs`): Ricardo −10% skill multipliers, base `+10%` skill dmg vs marked
  (`+30%` w/ Vengeance), `RicardoTalents.TheMiddle` crash 5→25 s / −30→−20 stats, multi-violators (−2 s each),
  1000-u A-blink, 0.5 s enemy stun (no ally stun), new `RicardoTalents.RuleDontTouchDad` (>500 dmg) &
  `RicardoTalents.RuleEndure` (`Ability.IsCounterAbility`); Bruno `BrunoTalents.OldOpezdalMemories` hidden F
  0.46 s enemy-visible forming zipper + `BrunoE` Unzip facing/anim polish.
- **Fuyuki vending machines 3D model, scale & 2K PBR upgrade** (`Tools/FuyukiVending/`,
  `FuyukiVendingMachine.fbx`, `FuyukiVendingMachinesBuilder.cs`, `FuyukiNavBaker.Props.cs`,
  `MapPropViews.SceneBinding.cs`, `CityDress.prefab`, `FuyukiMap.prefab`, `fuyuki.nav.bytes`):
  replaced legacy boxes with 5 color-themed 3D Japanese jihanki (2K PBR, 2 draw calls), wired day/night
  `MapSky` emission, and split `vending_machines` into 18 single-machine interactive props.
- **Fuyuki road streetlamp lights & diffuser emission** (`FuyukiWorldPolishBuilder.cs`, `FuyukiMapOptimizer.cs`,
  `MapPropViews.SceneBinding.cs`, `StreetLamps.prefab`, `FuyukiMap.prefab`, `light_pole_000.mat`):
  aligned all 28 road lamp point lights under each `o_light_pole_*` lens and wired diffuser `_EmissionMap` into `MapSky`.
- **4v4 FPS-spike optimization pass** (`MapNavGrid.Sight.cs`, `FogOfWarView.cs`, `MapNightLight.cs`,
  `RemoteInterpolation.cs`, `SnapshotCompression.cs`, `VfxPlayer.cs`, `HudBars.cs`, `PerfSpikeOverlay.cs`,
  `SyncTests.cs`, `RemoteInterpolationTests.cs`): cached FoW stamps, 20 Hz `MapNightLight`, zero-alloc snapshots,
  651 reimported AudioClips (-132 MB PCM) + audio prewarm, F8/Shift+F8 >20 ms spike overlay.
- **Bruno `0.6.7` balance & `BrunoTalents.OldOpezdalMemories` rework + `RicardoW` standard dash**
  (`BrunoStand.cs`, `BrunoW.cs`, `BrunoE.cs`, `BrunoR.cs`, `BrunoTArrivederci.cs`, `BrunoD*.cs`, `RicardoW.cs`,
  `PatchNotesPanel*.cs`, `Bruno*Tests.cs`, `RicardoTests.cs`): Bruno T CD 7→3 s, MR 0→10%/30%, LVL 1 shield on
  `BrunoR`/`BrunoTArrivederci`, `BrunoW` 0.20 s kick stun, `BrunoE` 600-u dash, hidden portal rework, `RicardoW` standard dash.

## Not committed

- Local Rohan WIP assets, VFX shaders, and showcase scripts (excluded from push).
- Pre-existing local `Hud/Fonts/*.asset`, `PC_RPAsset.asset`, `billy_kid/*.fbx.meta`, `ProjectSettings/`.

## Open threads, in order

1. In-game visual/feel verification of **Bruno Bucciarati** kit, `ItemId.BrunoRelic`, & all 14 talents.
2. Playtest & 2-player MPPM feel/FoW check of **Bruno**, **Hei**, **Rin F**, **Shirou mega-items**, **team pings/transfers**, and Unified Server Timeline.
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
