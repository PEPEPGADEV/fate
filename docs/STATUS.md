# Status

Snapshot of the project; history is in git. Last update: 2026-12-09.

## Where we are

Steps 1–7 done: all 6 Servants (Ikki, Zenitsu, Vespa, Li Shuwen, Lei Heng, Metal Bat) with full `Q W E D F R T G`
kits & 14-node talent trees (`TalentCatalog`, fullscreen `TalentTreePanel`), batch-optimized Fuyuki
(`Assets/Scenes/Fuyuki.unity`, `FuyukiMapOptimizer`, `FuyukiNavBaker`, `MapNavGrid`, `MapPropViews`,
`CaptureZoneEditorWindow`, `MapNightLight`), 5 Masters & Seals (`Loadouts`, incl. Emiya Shirou stages 1–6),
Rounds & Economy (`RoundState` 5×3 capture zones + KOTH overtime/shrink, Grail 3 boons, Relics,
`Simulation.Rematch`, 12 Base Shop items incl. `ItemId.DustOfAppearance`, `ItemId.TeterivBeer` &
`ItemId.DoomShroom`, ward stock pools,
`BlackMarketState` incl. `ItemId.BlinkDagger`, `ItemId.Contract` & `ItemId.CraftBeer`), unified server-timeline
60 Hz netcode (`GameNet`, `ClientPrediction`, `RemoteInterpolation`, `ServerInputQueue`), lobby/draft + 3D stage
& podium (`MatchMenu`, `LobbyStagePreview`, `MatchPodiumStage`), Codex & Patch Notes (`CodexPanel`,
`PatchNotesPanel`, `DescriptionBlocks`), fog of war (`FogOfWarView`), 3-style HUD (`HudStyleEngine`, `HeroPanel`,
`DuelTopBar`, `ScoreboardPanel`, `HudMinimap`, `UnitBars`, `PlayerInput`, `ContractTargetPanel`), outline/decals/Sumi-E
(`HoverOutlineRenderFeature`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `GameCursor`), F10 dummy
(`TrainingDummyState`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`), FBX/VFX/MDX pipelines
(`VmdlModelImporter`, `VfxPlayer`, `MdxInstance`, `UnitViews.Bisection.cs`), Windows delta launcher
(`ReleasePublisherWindow`), and EditMode suites (`Fbt.Core.Tests`, `Fbt.View.Tests`).

## Last session (2026-12-09)

- **Pure offline Polygon & verified lobby host bind** (`GameNet.cs`, `GameNet.Lobby.cs`, `GameHud.cs`, `MatchMenu.cs`,
  `MatchPodiumOverlay.cs`, `ScoreboardPanel.cs`, `LayerAuditFixTests.cs`): made `GameNet.StartQuickPlay` run fully
  offline (`GameNet.IsSoloSandbox`, zero FishNet sockets/ports, direct local match/lobby actions, `GameNet.IsSessionActive`
  & `GameNet.IsHostAuthority`, `"ПОЛИГОН"` HUD badge, hidden `"НОВЫЙ ДРАФТ"` button), removed quick-join opponent hijack,
  and verified `GameNet.StartLobbyRoom` server-socket bind before connecting the local client so a busy port `7770` fails
  cleanly instead of joining another local host.
- **Balance sweep, team-color fix & spectator perspective** (`dante_clock.kv.txt`, `doom_shroom.kv.txt`,
  `craft_beer.kv.txt`, `vanish_step.kv.txt`, `ilyasviel.kv.txt`, `zenitsu_abilities.kv.txt`, `Items.cs`,
  `SimulationItems.cs`, `RoundState.cs`, `MasterIlyasviel.cs`, `Modifier.cs`, `Ikki.cs`, `ZenitsuCombo.cs`,
  `HudChrome.cs`, `DuelTopBar.cs`, `UnitBars.cs`, `GameHud.cs`, `GameHud.Overlays.cs`, `HudMinimap.cs`,
  `UnitViews.cs`, `UnitViews.Events.cs`, `BaseZoneView.cs`, `PatchNotesPanel.cs`): raised `ItemId.DanteClock` CD
  to `120` s, stopped `ItemId.ZelretchSword` refreshing another `ItemId.ZelretchSword`, doubled `ItemId.DoomShroom`
  damage (`1600`/`500`) and removed `fire-chen-hit1.mdx` victim VFX, cut `ItemId.CraftBeer` cost to `1500` g, set
  `ItemId.VanishStep` fade delay to `1.5` s, cut `RoundState.GrailStatBonus` to `10`, reworked `IlyasvielBlessing`
  (`15`/`25` s, `+10%`/`+20%` dmg, `+1` LVL upgraded only), removed healing lock on `IkkiTalents.CursedShura`,
  capped Zenitsu Q/W/E/R/T max dash speeds to `3800`, removed `ZenitsuCombo` fog/sky vision while revealing G-Q on map/FoW,
  renamed teams to neutral "Команда 1 / Команда 2" with ally-left / enemy-right HUD, and added `HudChrome.SpectatorTeam` switcher.
- **Zenitsu balance, T distant re-aim & passive charge** (`zenitsu_abilities.kv.txt`, `ZenitsuTalents.cs`,
  `ZenitsuD.cs`, `ZenitsuT.cs`, `ZenitsuChargedDash.cs`, `Ability.cs`, `PlayerInput.Vector.cs`,
  `AbilityVisuals.Zenitsu.cs`, `TalentVisuals.Zenitsu.cs`, `PatchNotesPanel.cs`): removed
  `ZenitsuTalents.EndlessMarkLightningStun`, raised Q/W/E CD (`15 -> 20` s), set R/T to `LVL 2`, nerfed `ZenitsuD`
  base multiplier (`1.75 -> 1.3125`), added base `ZenitsuD.BasePassiveChargePerSecond` (`0.1/s`, Red 2 adds `+0.1/s`),
  made distant `ZenitsuT` re-aim at `ThunderDanceStage.DistantWindup` entry, and
  fixed `PlayerInput.Vector.cs` via `IVectorBounceAbility.PassesThroughTerrain`.
- **Fuyuki render-batch/shadow optimization & Unified Server Timeline netcode** (`FuyukiMapOptimizer.cs`,
  `FogOfWarView.cs`, `Prediction.cs`, `RemoteInterpolation.cs`, `SnapshotCompression.cs`, `GameNet.cs`,
  `PlayerInput.cs`, `GameSettings.cs`, `Ikki.cs`, `DoomShroomTests.cs`): static palette/chunk optimization (idle FPS
  `~165 -> 199`), 60 Hz server timeline, pre-tick `PlayerInput`, immediate discrete sends, LZ4 `SnapshotCompressor`,
  `GameSettings.HoldChargeRelease`, `IkkiEE` defense bypass, and `ItemId.DoomShroom`.

## Not committed

- Pre-existing local `Assets/Fbt/View/Resources/Hud/Fonts/*.asset`, `Assets/Settings/PC_RPAsset.asset`, `Packages/packages-lock.json`, and `ProjectSettings/` untouched.

## Open threads, in order

1. MPPM / 2-PC feel check of Unified Server Timeline netcode (zero rollback teleports on knockbacks/dashes, click responsiveness at 40–100 ms RTT, honest `0 ms` host / real RTT client ping in HUD, projectile smoothness, and 120–240 FPS reticle tracking).
2. Design Shirou Stage 7 **Unlimited Blade Works (UBW)** when requested; rework **Vespa F** (`VespaF`) placeholder WC3 VFX; port next hero when requested.
