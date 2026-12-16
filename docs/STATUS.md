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

## Last session (2026-12-16)

- **4v4 Lag, 30 Hz Snapshots & Precache/Warmup Pass** (`NetPackets.cs`, `RemoteInterpolation.cs`,
  `SimulationOrders.cs`, `GameNet.cs`, `Prediction.cs`, `UnitViews.Precache.cs`, `VfxPlayer.Warmup.cs`,
  `VfxRenderFeature.cs`, `UnitBars.cs`, `GameHud.Overlays.cs`, `UnitViews.Bruno.cs`, `UnitViews.HeiShadow.cs`,
  `UnitViews.HeiFx.cs`, `UnitViews.VespaComboFx.cs`, `UnitViews.BillyKnifeRigs.cs`, `PrecacheWarmupTests.cs`):
  switched snapshots to 30 Hz (`SnapshotChunks.TicksPerSnapshot = 2`, 60 Hz sim/input kept), time-sliced
  Lobby/Draft/Buy precache + D3D12 PSO warmup (incl. Billy FP rigs, Bruno arm, afterimages), RMB A* repath
  throttling, remote-client nav overlay warmup/release + spatial prop queries, UI Toolkit `UsageHints` +
  static/dynamic `GameHud` overlay split, and Bruno/Hei/Vespa FX pooling.
- **Metal Bat, Duel, Zone Scaling & Strashilka (`0.6.11`)** (`MetalBat*.cs`, `RoundState.cs`, `SimulationMatch.cs`,
  `DuelState.cs`, `UnitBars.cs`, `UnitViews.cs`, `UnitViews.Items.cs`, `HeroPanel.*.cs`, `PatchNotesPanel.cs`, tests):
  nerfed Metal Bat D MS (`+95→+32/+40`), cast speed (`+30→+15%/20%`), F MS (`+25→+10%`, Hurricane `+20→+7.5%`), SpiritGrip (`+15→+7.5%`),
  Q/E/active-D/prop/splash stuns, T Unbroken stun-immunity, Unbroken heal (`÷2`), knockbacks (`-30–35%`), CDs (`Q 7 s`, rest `+25%`);
  Duel selection `30→45 s`, Big Bob `2×` slower, Squash Rain `3×` sparser; Base Shop Master refresh Q/W/E/D only;
  normal zone `1400` (`+15%`/player above 2v2); added Strashilka overhead & ground charge display.
- **Parallel Master Len Snowstorm Arenas & Heracles Wall-Pass** (`MapNavGrid.cs`, `MasterLen.Snowstorm.cs`,
  `LenSnowArenaView.cs`, `MapWorld.cs`, `FogOfWarView.cs`, `HudMinimap.cs`, `FollowCamera.cs`,
  `MasterIlyasviel.cs`, `MasterLenSnowstormTests.cs`, `MasterAbilitiesTests.cs`):
  up to `6` simultaneous `LenSnowstorm` (`R → R`) duels via coordinate-shifted arena slots
  (`MapNavGrid.SnowArenaCenterOf`, `LenSnowstorm.ArenaSlot`, blocking pulls on already-stormed heroes),
  slot-to-slot-0 nav/sight/FoW/minimap mapping, and a single movable 3D `LenSnowArenaView`; `HeraclesCharge`
  now passes through interior walls/buildings during Charge and GrabDrag while respecting outer arena borders.
- **Self-Cast Modifier Bind** (`InputBind.cs`, `GameSettings.cs`, `SettingsMenu.cs`, `PlayerInput.cs`,
  `GameSettingsTests.cs`):
  added bindable `ActionBinding.SelfCast` («Применение на себя», default LeftAlt) across MOBA & FP modes.
- **Ikki, Ricardo & Hei Rings** (`Ikki.cs`, `RicardoR.cs`, `RicardoTalents.cs`, `UnitViews.HeiDaggerNet.cs`,
  `UnitViews.HeiPropElectric.cs`, `UnitViews.HeiCombo.cs`, `PatchNotesPanel.cs`):
  Ikki Shura MS `650 → 600`, Q stun `0.625 → 0.725 s`, W/E2 stun `0 s`; Ricardo R CD `30 → 25 s` (no miss refund),
  `RicardoTalents.BrushItOff` regen `0.5% → 0.75%/s`; restored own-Hei dagger node & electrified prop rings.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`,
  `Packages/packages-lock.json`, `Assets/Art/Heroes/billy_kid/*.fbx.meta`, and `ProjectSettings/`.

## Open threads, in order

1. Playtest **Hei** (base AGI 63, −20% R, `800` u Cond 2, 5-bolt `750`/`1500` u shadow rings, Yellow 3 W+T) and **Master Len**
   (3 s sleep mark + vision debuff → Snowstorm 1v1).
2. Playtest **Round 8/16 Duel Event**, **Bruno Bucciarati**, **Ricardo `RicardoTalents.StrictRules`**, and **4v4 FPS-spike pass** (F8).
3. MPPM / 2-PC feel check of Unified Server Timeline netcode (click responsiveness at 40–100 ms RTT, honest ping, projectiles).
4. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) WC3 VFX.
