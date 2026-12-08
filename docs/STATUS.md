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
`BlackMarketState` incl. `ItemId.BlinkDagger` & `ItemId.Contract`), unified server-timeline 60 Hz netcode (`GameNet`,
`ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage & podium (`MatchMenu`,
`LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`, `PatchNotesPanel`,
`DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`, `DuelTopBar`,
`ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`, `ContractTargetPanel`), outline/decals/Sumi-E
(`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-08)

- **Zenitsu traits/D-toggle, R knockup & Black Market Beer** (`PlayerInput*.cs`, `Ability.cs`, `Zenitsu*.cs`,
  `VespaD.cs`, `LiShuwenD.cs`, `LeiHengD.cs`, `MetalBatD.cs`, `Items.cs`, `BlackMarketState.cs`, `SimulationItems.cs`,
  `ItemVisuals.cs`, `UnitViews.Events.cs`, `PatchNotesPanel.cs`, `CraftBeerTests.cs`): fixed `IVectorBounceAbility` /
  `ZenitsuW` input drops, added RMB toggle on `ZenitsuD` (`ZenitsuD.BeaconRightClick`), restored `ZenitsuR` knockup,
  added no-CD-on-interrupt trait, `+5` MS/charge on `ZenitsuD`, `0.1` s `ZenitsuCombo` lightning stun, and Purple-tier
  `ItemId.CraftBeer` (`6000` g, `90` s CD, `IUniqueResourceRefillAbility`).
- **Fuyuki render-batch/shadow optimization & HUD/FoW/Core CPU+GC pass** (`FuyukiMapOptimizer.cs`,
  `FuyukiMapOptimizer.Meshes.cs`, `HudChrome.cs`, `FogOfWarView.cs`, `UnitViews.cs`, `UnitViews.LiShuwen.cs`,
  `MapPropViews.cs`, `PlayerInput.Overlays.cs`, `BaseZoneView.cs`, `VfxPlayer.cs`, `UnitBars.cs`,
  `GameHud.cs`, `GameHud.Overlays.cs`, `HeroPanel.Slots.cs`, `HeroPanel.Economy.cs`, `DuelTopBar.cs`,
  `HudMinimap.cs`, `MatchMenu.cs`, `VisualSmoothing.cs`, `MapNavGrid.Sight.cs`, `LiShuwenD.cs`):
  added two-sided vertex-palette merging (`fuyuki_building_palette_twosided.mat`), 32 m spatial shadow-proxy
  consolidation for opaque multi-submesh buildings/chunks (excluding `MapPropViews` dynamic props), and
  `jp_yard_*`/`m_petals_plumb*` static spatial chunking (idle Draw Calls `1452 → 974`, Shadow Casters
  `995 → 564`, idle FPS `~165 → 199` / P1% `90 → 139`); throttled `FogOfWarView` GPU uploads to 30 Hz,
  added `HudChrome.MainCamera` / `HudChrome.SetDisplay` / `HudChrome.SetVisibility` / `HudChrome.SetClass`,
  fixed `O(U²×A)` `UnitBars` mark scan & `O(slots×dynamicProps)` `MapPropViews.Sync`, gated `UnitViews`
  hero `Show*` by loadout, cached HUD dock/stash layout & `BaseZoneView` MPB writes, added
  `MapNavGrid.StampSightMask` inner-circle fast path, cached `LiShuwenD` per-tick visibility, and removed
  boxed `foreach` enumerators over `Simulation.Units`.
- **Unified Server Timeline netcode, low-latency input/send pipeline, LZ4 VPN snapshots & balance** (`Prediction.cs`,
  `RemoteInterpolation.cs`, `NetPackets.cs`, `SnapshotCompression.cs`, `GameNet.cs`, `PlayerInput.cs`, `Order.cs`, `Assets/link.xml`, `GameSettings.cs`, `LiShuwen*.cs`, `LeiHeng*.cs`, `MetalBat*.cs`, `PatchNotesPanel.cs`, `SyncTests.cs`, `RemoteInterpolationTests.cs`, `HudAndInputTests.cs`):
  unified 60 Hz server timeline (`ClientPrediction.SyncLocalHost` + `VisualSmoothing` on host, `RemoteInterpolation.World` on clients, real `GameNet.PingMs`), pre-tick `PlayerInput` via `GameNet.BeforeNetworkTick`, immediate discrete `InputBroadcast` + LateUpdate UI flush, `ClientOrderQueue` `OrderKind.Move` coalescing, tighter `RemoteInterpolation` margin, LZ4 `SnapshotCompressor` + `1100` B chunk cap, `GameSettings.HoldChargeRelease` (`OrderKind.ReleaseCast`), and hero balance.
- **Ikki E–E, Zenitsu Red 2 & Doom Mushroom** (`Ikki.cs`, `ZenitsuTalents.cs`, `AbilityVisuals.Ikki.cs`,
  `AbilityVisuals.Zenitsu.cs`, `TalentVisuals.Zenitsu.cs`, `PatchNotesPanel.cs`, `IkkiTests.cs`, `ZenitsuTalentTests.cs`):
  removed enemy defense check from `IkkiEE` strike (matches `IkkiQ`, keeps own cast defense), lowered
  `ZenitsuTalents.EndlessBeaconTeleportCdr` `3 → 1.5` s, and added WC3 `jo_fbt` 1-charge consumable `ItemId.DoomShroom`
  (`doom_shroom.kv.txt`, `DoomShroomTests.cs`, `ItemVisual.DoomShroomMdx`) to Base Shop (`5000` g) &
  Black Market Blue tier (consumed on death, `3` s fuse, `800`/`250` mag dmg, `2`/`1` s stun).

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, and `ProjectSettings/` untouched.

## Open threads, in order

1. MPPM / 2-PC feel check of Unified Server Timeline netcode (zero rollback teleports on knockbacks/dashes, click responsiveness at 40–100 ms RTT, honest `0 ms` host / real RTT client ping in HUD, projectile smoothness, and 120–240 FPS reticle tracking).
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; port next hero when requested.
