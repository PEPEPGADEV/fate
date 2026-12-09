# Status

Snapshot of the project; history is in git. Last update: 2026-12-09.

## Where we are

Steps 1–7 done: all 6 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat) with full `Q W E D F R T G`
kits & 14-node talent trees (`TalentCatalog`, fullscreen `TalentTreePanel`) plus Polygon-only prototype `Loadouts.Hei`
(`HeiQ`, `HeiW`, `HeiD`), batch-optimized Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`,
`MapNavGrid`, `MapPropViews`, `CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. Emiya
Shirou stages 1–6), Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics,
`Simulation.Rematch`, 12 Base Shop items incl. `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` & `ItemId.DoomShroom`,
ward stock pools, `BlackMarketState` incl. `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified
server-timeline 60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft +
3D stage & podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`,
`PatchNotesPanel`, `DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`,
`DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`, `ContractTargetPanel`), outline/decals/Sumi-E
(`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-09)

- **Polygon-only prototype hero Hei (`Loadouts.Hei`)** (`hei.fbtmodel.json`, `hei.kv.txt`, `hei_abilities.kv.txt`,
  `Loadouts.cs`, `Ability.cs`, `SimulationOrders.cs`, `Unit.cs`, `HeiD.cs`, `HeiQ.cs`, `HeiW.cs`, `GameNet.cs`,
  `GameNet.Lobby.cs`, `MapWorld.Obstacles.cs`, `PlayerInput.Grapple.cs`, `UnitViews.Hei.cs`, `AbilityVisuals.Hei.cs`,
  `HeroVisuals.cs`, `UnitBars.cs`, `DuelTopBar.cs`, `HeroPanel.cs`, `MatchMenu.cs`, `MatchMenu.Drawer.cs`, `HeiTests.cs`):
  added sandbox-only hero gating (`Loadouts.SandboxHeroes`, `Loadouts.IsSandboxOnly`), fixed `hei.fbx` height to 1.99 m
  (`scale: 1.98`), added electric dagger `HeiQ` baking `"Geoset_1"` (no hit damage yet), 1-button 3D Newtonian
  snap-pull grapple `HeiW` (`0.2` s `"spell_1"` throw + `0.055–0.082` s wire shot, 0 s momentum-preserving mid-air
  re-grapple, `960 → 2050` u/s winch pull + slingshot vault `HeiGrappleState.Gliding` with RMB air-steering &
  zone-bounds canal crossing → `"spell_4"` crouch-slide `HeiGrappleState.Sliding`, smooth `0.22` s takeoff morph,
  `580°/s` airborne turn rate, `0.48` s weighted mid-air re-grapple bank-twist & stateless `"Bip01"` pitch in
  `UnitViews.HeiPose.cs`, razor-thin matte steel wire with `0.14` s reel-back retraction, metallic latch glints & wind streaks in
  `UnitViews.HeiWire.cs`, latch audio, camera micro-punch/breath (`FollowCamera`) & dark silhouette afterimages,
  `MapWorld.TryRayObstacleWithSnap` `8×8` grid), and passive `HeiD` (`Unit.HidesHealthFromEnemies`).
- **Pure offline Polygon & verified lobby host bind** (`GameNet.cs`, `GameNet.Lobby.cs`, `GameHud.cs`, `MatchMenu.cs`,
  `MatchPodiumOverlay.cs`, `ScoreboardPanel.cs`, `LayerAuditFixTests.cs`): made `GameNet.StartQuickPlay` run fully
  offline (`GameNet.IsSoloSandbox`, zero FishNet sockets/ports), and verified `GameNet.StartLobbyRoom` bind.
- **Balance sweep, real top-bar team colors, spectator perspective & custom HP bar colors** (`Items.cs`,
  `BlackMarketState.cs`, `SimulationItems.cs`, `RoundState.cs`, `MasterIlyasviel.cs`, `Modifier.cs`, `Ikki.cs`,
  `ZenitsuCombo.cs`, `HudChrome.cs`, `GameSettings.cs`, `SettingsMenu.HealthBarColors.cs`, `DuelTopBar.cs`,
  `UnitBars.cs`, `GameHud.cs`, `PatchNotesPanel.cs`): tuned items/Grail/Ilyasviel/Ikki/Zenitsu, added per-role
  `HealthBarTeam` color customization, real `Unit.Team` top-bar colors, and `HudChrome.SpectatorTeam`.
- **Zenitsu & Metal Bat balance** (`zenitsu_abilities.kv.txt`, `ZenitsuTalents.cs`, `ZenitsuD.cs`, `ZenitsuT.cs`,
  `Simulation.cs`, `MetalBatModifiers.cs`, `MetalBatTalents.cs`, `MetalBatD.cs`, `MetalBatQ.cs`, `MetalBatW.cs`,
  `MetalBatR.cs`): tuned Zenitsu Q/W/E/R/T/D and Metal Bat Undying (`Simulation.ForceKill` `preventRevive: true`),
  Heavy Ball Q refresh, Pitch King shields, and direction-locked Q/R.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, `ProjectSettings/`, plus new Hei assets/scripts/tests (`Assets/Art/Heroes/hei/`, `Assets/Data/Resources/npc/heroes/hei/`, `Hei*.cs`, `MapWorld.Obstacles.cs`, `PlayerInput.Grapple.cs`).

## Open threads, in order

1. Play-mode feel check of **Hei** in Polygon (dagger throw animation/model, 3D rooftop/wall/lamp Spider-Man swing chaining, and `?` enemy HP bar on spawned enemy Hei vs normal bar on own/ally Hei).
2. MPPM / 2-PC feel check of Unified Server Timeline netcode (zero rollback teleports, click responsiveness at 40–100 ms RTT, honest ping, projectile smoothness).
3. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; expand Hei's remaining kit/effects when requested.
