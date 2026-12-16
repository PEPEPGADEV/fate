# Status

Snapshot of the project; history is in git. Last update: 2026-12-16.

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

- **Zenitsu Red 1 Deferred-Damage Lightning Strike** (`AbilityRoles.cs`, `SimulationCombat.cs`, `SimulationOrders.cs`,
  `Modifier.cs`, `ZenitsuTalents.cs`, `ZenitsuD.cs`, `UnitViews.Zenitsu.cs`, `HudModifiers.cs`, `PlayerInput.Overlays.cs`,
  `TalentVisuals.Zenitsu.cs`, `AbilityVisuals.Zenitsu.cs`, `PatchNotesPanel.cs`, `ZenitsuTalentTests.cs`):
  added `IOutgoingDamageDeferrer` + `ZenitsuStoredDamageModifier` to `ZenitsuTalents.ThunderRetaliation` (regular
  skills & D marks stack undispellable damage on enemy heroes, 3 s pause then −5%/s decay, active even on CD;
  G-combo & items deal immediate damage; attack order within 1400 u teleports with lightning strike & deals all
  stored damage on 20 s CD).
- **FPS-Spike 4-Part Optimization Pass** (`MeshBisector.cs`, `MeshBisector.PlaneSlice.cs`,
  `BrunoBodyZipperVfx.Geometry.cs`, `PerfSpikeTracker.cs`, `VfxPlayer.cs`, `GameSettings.cs`, `SettingsMenu.cs`,
  `UnitViews.Precache.cs`, `UnitViews.BrunoGangCombo.cs`, `LenSnowArenaView.cs`, `UnitViews.BrunoE.cs`):
  fixed `2^depth` cavity-backing explosion & `cachedSubMeshTris` leak in `BrunoBodyZipperVfx.SpawnArrivederciShatter`,
  indexed cavity backing + scratch buffers (Ricardo shatter `280→111 ms`), `>=500 ms` freeze ring,
  `VfxPlayer.MaxDynamicLights` (`0/6/12/24`) + Graphics Presets, and time-sliced combo/arena/audio precache.
- **HUD Layout, MatchAudio & SDF Bleed Fix** (`HeroPanel.ItemMenu.cs`, `HeroPanel.MasterAndTooltips.cs`,
  `GameAudioManager.cs`, `GameHud.uss`, `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`):
  fixed `1.2×` fractional-scale `item-context-menu` layout loop, moved MatchAudio `AudioSource` creation onto an
  inactive host (`GameAudioManager.CreateMatch2DSource`), and cleared/padded dynamic SDF font atlases (`9→14`) +
  tightened small-text `text-shadow` blur (`4→2 px`) to eliminate glyph bleed.
- **Bruno E Body-Zipper Optimization** (`MeshBisector.PlaneSlice.cs`, `BrunoBodyZipperVfx.cs`, `UnitViews.BrunoE.cs`):
  single-bake `MeshBisector.BakedBodySurface` + 2D strip-filtered projection (Ricardo `769→10 ms`), cached E self-split rig.
- **Metal Bat, Ikki, Billy, Hei & Kiritsugu (`0.6.12`)** (`MetalBatD.cs`, `Ikki.cs`, `IkkiTalents.cs`, `HeiTalents.cs`,
  `Unit.cs`, `MasterKiritsugu.cs`, `PatchNotesPanel.cs`):
  Metal Bat D MS `+56/+70` + `0.40` s prop stun; Ikki F `+15` AGI/`625` MS, `IkkiFF` `2.5×`, G `500` s + projectile
  repel, Red 1/Red 2 rework; Hei slow `72%→45%`, T CD `40→30` s; Billy `Unit.HullRadius` `24→40`; Kiritsugu `+3000` gold.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
