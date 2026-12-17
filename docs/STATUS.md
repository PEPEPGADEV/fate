# Status

Snapshot of the project; history is in git. Last update: 2026-12-17.

## Where we are

Steps 1–7 done: all 10 playable Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat, Billy the Kid
`Loadouts.Billy`, **Ricardo** `Loadouts.Ricardo` (`ItemId.RicardoRelic`, `StrictRulesPanel`, `TalentCatalog.RicardoTree`),
**Hei** `Loadouts.Hei` (full `Q W E D F R T G`, `HeiDaggerNetwork`, `ItemId.HeiRelic`, `TalentCatalog.HeiTree`), and
**Bruno Bucciarati** `Loadouts.Bruno` with Sticky Fingers `Loadouts.BrunoStand`, `ItemId.BrunoRelic`,
`TalentCatalog.BrunoTree`; all 10 have 14-node custom emblem trees via `TalentCatalog`/`TalentTreePanel`/`TalentVisual`),
batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`,
`MapNavGrid.DynamicProps.cs`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`,
Rin `RinBoundedField`, Illya `HeraclesCharge`, Len `LenSleepOrb`/`LenSnowstorm`, Shirou stages 1–7 + 4 mega-items),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Round 8/16 `DuelState` event,
Relics, `Simulation.Rematch`, 13 Base Shop items incl. `ItemId.Kaleidoscope`, `ItemId.DustOfAppearance`,
`ItemId.TeterivBeer` & `ItemId.DoomShroom`, `BlackMarketState` incl. `ItemId.Squash`, `ItemId.BlinkDagger`,
`ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`,
`RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium (`MatchMenu`, `LobbyStagePreview`,
`MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`, `PatchNotesPanel.Archive.cs`,
`DescriptionBlocks`), FoW (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`, `ScoreboardPanel`,
`DeathRecapPanel`, `MapPingController`, `HudMinimap`, `UnitBars`, `UnitBars.AmmoDrum.cs`, `UnitBars.ChargeBar.cs`,
`UnitBars.RoundRule.cs`, `UnitBars.ConditionBar.cs`, `FirstPersonAimOverlay`, `PlayerInput`, `ContractTargetPanel`,
`StrictRulesPanel`), outline/decals/Sumi-E/NoirAim (`HoverOutlineRenderFeature`, `HoverOutlineRenderFeature.NoirAim.cs`,
`GameCursor`), F10 dummy (`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `BillyFpsImporter`, `VfxPlayer`, `MdxInstance`, `VfxCatalogGenerator`, `UnitViews.Bisection.cs`),
Windows delta launcher (`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-17)

- **Master Len Passive, R & Snowstorm Props (`0.6.13`)** (`len.kv.txt`, `MasterLen.cs`, `MasterLen.Snowstorm.cs`,
  `MapProp.cs`, `SimulationProps.cs`, `HeiW.Anchor.cs`, `MapPropViews.cs`, `MapPropViews.Meshes.cs`,
  `PlayerInput.Grapple.cs`, `AbilityVisuals.Masters.cs`, `CodexCatalog.cs`, `HeroVisuals.cs`, `PatchNotesPanel.cs`,
  `MasterLenSnowstormTests.cs`): `LenPassiveModifier` MS `+50→+25` (`+100→+50` upgraded) and cap `750→700`;
  `LenSleepOrb` CD `120→70` s and castable without cat form (manifests beside
  hero from `MasterState.Parked`); `LenSnowstorm` spawns 14 upright snow-themed props (4 conductive lamp
  pillars, 4 snow pines, 2 benches, 2 crates, 2 hydrants) when Len's hero uses interactive map props (Metal Bat /
  Hei), with 3D dynamic-prop W-grapple snap, shifted snow-slot W bounds fix, and per-slot teardown.
- **Tohno Shiki Stance Kit, Authentic `jo_fbt` VFX/Audio & Polish** (`Loadouts.cs`, `tohno_shiki_abilities.kv.txt`,
  `TohnoShikiD.cs`, `TohnoShikiQ.cs`, `TohnoShikiW.cs`, `TohnoShikiE.cs`, `TohnoShikiR.cs`, `NanayaQ.cs`,
  `NanayaW.cs`, `NanayaE.cs`, `MdxInstance.cs`, `VfxPlayer.Wc3.cs`, `TohnoShikiLoadoutView.cs`):
  `TohnoShikiD` swaps Q/W/E/R (`stand_alternate`/`walk_alternate`); all 7 skills match `jo_fbt` (`YY_Q/W/D/T/F`,
  `QY_Q/W/D`), with `MdxInstance.SuppressParticles` / `VfxPlayer.Effect.SetSuppressParticles` removing cyan
  PRE2 speckles on `TohnoShikiQ`/`NanayaE`, fixed `TohnoShikiE` launch/slam direction, tight `TohnoShikiR`
  lines + spaced `YY-F1` SFX, readable `NanayaW` + `attack_alternate` windup, and crouched `NanayaQ` pass-through.
- **Bruno Rework & Fixes + Ikki Red 1 (`0.6.13`)** (`bruno_abilities.kv.txt`, `BrunoQ.cs`, `BrunoW.cs`,
  `BrunoTArrivederci.cs`, `BrunoStandBarrier.cs`, `BrunoD.cs`, `BrunoD.Talents.cs`, `BrunoTalents.cs`,
  `UnitViews.BrunoTalents.cs`, `PatchNotesPanel.cs`): ground-only portals; `BrunoQ` passes walls; `BrunoW`
  uses `DashTerrainMode.Stop` (small props passable, walls block); `BrunoTArrivederci` combo-only stun
  immunity; `BrunoStandBarrier` drops LVL for frontal non-combo stun immunity; faster portal entry
  (`0.52→0.36` s) & `+75` Exit W/E radii (`260`/`250`); talent swaps (Red 1 1.5%/s portal heal, Yellow 2
  2nd enter charge, Red 2 ally teleport + hidden items, Yellow 4 10 s per-portal mine CD + arc indicator).
- **Zenitsu Red 1 Deferred-Damage Lightning Strike** (`AbilityRoles.cs`, `ZenitsuTalents.cs`, `ZenitsuD.cs`,
  `UnitViews.Zenitsu.cs`, `ZenitsuTalentTests.cs`): `IOutgoingDamageDeferrer` + `ZenitsuStoredDamageModifier`
  on `ZenitsuTalents.ThunderRetaliation` (3 s pause, −5%/s decay, attack within 1400 u teleports & detonates on 20 s CD).
- **FPS-Spike Optimization & HUD/Audio/Font Fix** (`MeshBisector.cs`, `BrunoBodyZipperVfx.Geometry.cs`,
  `PerfSpikeTracker.cs`, `VfxPlayer.cs`, `HeroPanel.ItemMenu.cs`, `GameAudioManager.cs`, `GameHud.uss`):
  fixed cavity-backing explosion, `VfxPlayer.MaxDynamicLights` presets, time-sliced precache, `1.2×` menu layout
  loop, inactive MatchAudio host, and SDF font padding (`9→14`).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
