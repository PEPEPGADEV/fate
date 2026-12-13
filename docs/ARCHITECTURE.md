# Architecture

System map of what exists now. Design rationale and rejected alternatives live in
docs/DECISIONS.md; per-ability mechanics and staging live in docs/ABILITIES.md; public facade
signatures live in docs/API_INDEX.md; VFX internals live in docs/VFX_RUNTIME.md; layer
contracts and traps live in .agents/rules/. Keep the matching section updated on changes.

## Layers

| Assembly | References | Purpose |
|---|---|---|
| `Fbt.Core` | none (`noEngineReferences`) | Pure C# simulation, heroes, masters, items, rounds, `MapNavGrid` |
| `Fbt.Vfx` | `Fbt.Core` (`noEngineReferences`) | Pure C# Source 2 `.vpcf` & WC3 `.mdx` particle runtime |
| `Fbt.Net` | `Fbt.Core`, FishNet.Runtime | Host/client glue, lobby/draft, chunked snapshots |
| `Fbt.View` | `Fbt.Core`, `Fbt.Vfx`, `Fbt.Net`, FishNet.Runtime, Unity.InputSystem, URP | Presentation, HUD, fog, audio, `VfxPlayer` |
| `Fbt.Tools` | `Fbt.Core`, `Fbt.Vfx`, `Fbt.View` (Editor-only) | Model/VFX/MDX importers, Fuyuki map builders/bakers, `ApiIndexGenerator`, `ReleasePublisherWindow` |
| `Fbt.Core.Tests` | `Fbt.Core`, `Fbt.Vfx` (Editor EditMode) | Pure Core, VFX, nav, and KV simulation EditMode tests |
| `Fbt.View.Tests` | `Fbt.Core`, `Fbt.Vfx`, `Fbt.Net`, `Fbt.View`, `Fbt.Tools` (Editor EditMode) | View, Tools, HUD, FBX, and `DocsFreshnessTests` EditMode tests |

Code is in `Assets/Fbt`, one folder and asmdef per assembly.

## Simulation (`Assets/Fbt/Core`)

- **Core files**: `Simulation` (`Simulation.cs`, SimulationOrders.cs, SimulationCombat.cs,
  SimulationMasters.cs, SimulationDash.cs, SimulationProjectile.cs, SimulationRewind.cs,
  SimulationState.cs, SimulationState.Units.cs, SimulationItems.cs,
  SimulationItems.Deployables.cs, `SimulationMatch.cs`), `Strashilka.cs` (`StrashilkaMineAbility`,
  `StrashilkaHunterAbility`), `Unit`, `Ability`, `Modifier`, `Loadouts` (`Loadouts.Ikki`,
  `Loadouts.Zenitsu`, `Loadouts.Vespa`, `Loadouts.LiShuwen`, `Loadouts.LeiHeng`, `Loadouts.MetalBat`, `Loadouts.Billy`, `Loadouts.Ricardo`, plus Polygon-only `Loadouts.Hei` in `Loadouts.SandboxHeroes`), `HeroData`, `TrainingDummyState`, `MapPropDef`.
- **World & Clocks**: fixed `Simulation.TickRate` (60 Hz), game units (`100 = 1 m`), and
  server-authoritative `Simulation.Paused` (`Simulation.PauseTeam`). Every timer
  decrements by `Simulation.TickDt` × `Unit.TimeScale` (`Unit.BaseTimeScale` ×
  `Simulation.GlobalTimeScale`, clamped `>= 0.0001`), with independent `TimeChannel`
  multipliers (`Unit.TimeScaleFor` for `TimeChannel.Cast`, `TimeChannel.Dash`,
  `TimeChannel.Cooldown`, `TimeChannel.Projectile`, `TimeChannel.Animation`).
  Dashes and projectiles step on independent `AttackClock` timelines (global creation ids,
  slow expiry on caster clock).
- **Orders, Sight & Combat**: `Order` enters through `Simulation.Apply` (validating NaN/∞, indexes,
  `RoundState.InBuyPhase`, fog-of-war unit targeting via `Simulation.IsVisibleToTeam` /
  `Simulation.HasTeamSight`, `OrderKind.Stop` via `Simulation.IssueStop`, unified 2-slot FIFO
  `Unit.BufferedOrders` across casts/dashes/soft locks, and routing `Order.ForMaster` bits);
  `Ability.ActiveForm` resolves swapped Q/W/E/F forms, while basic melee swings and ranged basic attacks
  (`IRangedBasicAttackAbility`) run through `Order.AttackUnit`, `Unit.AttackSwingRemaining`, and `Unit.IsDisarmed`.
  `IAmmoDrumAbility`, `IEnemyCastReactionAbility`, `IFirstPersonAimAbility`, `IFirstPersonModeAbility`, `IBountyHunterAbility`, `IHeroKillListener`, `IAllyDamageListener`, `IAllyDamageInterceptor`, `ICastAndItemObserver`, `IRoundRuleAbility`, `Ability.IsInstantToggle`, `Ability.CanSteerActive`, `Ability.PrefersAllyTarget`, `Ability.OnOwnerOrder`, `OrderKind.WeaponSwitch`,
  `Modifier.CooldownTickRateMultiplier`, `Modifier.DisablesTeleport` (`Unit.IsTeleportLocked`), `Modifier.VisionRadiusBonus`, `Modifier.VisionRadiusCap`, `Modifier.IgnoresMoveSpeedSlows`, `IPassiveStatsAbility.VisionRadiusBonus`, `ProjectileParams.CanHitWards`,
  `ProjectileParams.StopOnProps`, and `Simulation.TryFindPropSegmentHit` provide hero-agnostic hooks. Casts precede completion hooks
  (`Ability.OnCastStart` → cooldown → `Ability.Execute`); walking, dashes (`DashState` with
  `DashTerrainMode`: Stop/Slide/PassThrough/PassThroughAndSettle), knockbacks, and teleports
  settle hulls via `Simulation.FindClearSpace`; dashes sweep terrain via `MapNavGrid.TraceDashSegment`
  (passing through small obstacles like poles, vending machines, standalone trees, and low street props
  while stopping at houses, cliffs, and borders, settling via `MapNavGrid.SettleDashPosition` on end),
  projectiles (`Projectile`) sweep terrain (`MapNavGrid.TraceSegment`), clash by LVL, and resolve `DefenseModifier`
  (`Simulation.ResolveDefense` emitting `SimEventKind.DefenseBlocked`, `SimEventKind.DefenseParried`,
  equal-LVL `SimEventKind.AttackClash`, or higher-LVL `SimEventKind.DefensePierced`), unified
  `Simulation.CanAffect` targeting filters (`Simulation.ApplyDamage`, `Simulation.ApplyModifier`,
  `Simulation.ApplyKnockback`, `Simulation.Dispel`, `Simulation.Heal`), kill/damage telemetry
  (`SimEventKind.HeroKilled`, `Unit.Kills`, `Unit.Deaths`, `Unit.Assists`, `Unit.RoundDamageDealt`,
  `Unit.TotalDamageDealt`, `Unit.ZoneContestSeconds`, `Unit.LastDamagedTick`, `MatchAwards`), and `Simulation.Dummy` (`TrainingDummyState`:
  auto-face, configurable `DummyDefenseMode` block/parry, `TrainingLevelMode` enemy combat/defense LVL override/bonus,
  2.0 s unstunned auto-heal, and combo DPS tracking).
- **Masters & Match (`Assets/Fbt/Core/Masters`, `Assets/Fbt/Core/Match`)**: each hero pairs with
  a `UnitKind.Master` (`MasterCore`, `MasterState.Parked`, `MasterState.Active`, `MasterState.Downed`, `MasterState.LenLastStand`)
  sharing Seal economy (`Loadouts.PlayableMasters`). `RoundState` tracks rounds (`120` s, target
  `12` wins, `RoundState.DefaultBuyTime` 5 s pre-round buy phase with base-radius movement clamp,
  round-start full hero health & `RoundStartHasteModifier` `+300` move speed for `15` s paused during
  Buy Phase via `RoundState.RoundStartMoveSpeedBonus` / `RoundState.RoundStartMoveSpeedDuration`,
  `RoundState.SellGraceDuration` 10 s full-refund window, `RoundEndReason`, `Simulation.Rematch`,
  dynamic `5 × 3` score-shifted capture zones with `RoundState.DefaultZoneActivationDelay` (25 s)
  and `RoundState.ZoneCaptureTime` (20 s), base shop, Grail shards, relic locks via `Ability.IsLocked`),
  `ItemCatalog` (`ItemCatalog.IsSellable`, `ItemCatalog.IsDroppable`, `ItemCatalog.IsBuyableAnywhere`, `ItemCatalog.MaxStackCharges`) / `Unit.Inventory` handle
  6+6 item slots (no player-to-player transfer), pre-cast turn alignment (`Unit.PendingItemSlot`), stack merging,
  `Simulation.IsInOwnBase` (stash access/overflow) vs `Simulation.IsInBaseShop` (own or enemy base `1×` shop & main-slot sales; `RoundState.RemoteShopPriceMultiplier` `1.5×` remote consumables into main slots only),
  `Simulation.SellItem`/`Simulation.DiscardItem`, and `OrderKind.UseItem`,
  `BlackMarketState` runs Kiritsugu's auction/exclusives, and `TalentCatalog` (`Talents.cs`,
  `TalentTier`, `TalentNodeDef`, `TalentCatalog.VespaTree`..`TalentCatalog.RicardoTree`, `TalentCatalog.TryGetUnavailableReason`, `Unit.TalentMask`,
  `Unit.LostRoundWhiteTalentsGranted`, `Unit.GrailYellowTalentGranted`,
  `Simulation.AddTalentCurrency`, `Simulation.UnlockTalent`, `Simulation.ResetTalents`) defines
  14-node (8 White / 4 Yellow / 2 Red) trees (`TalentNodeDef.ExclusiveGroup`, +1 White/lost round up to `8`, +1 Yellow on first Grail shard
  via `Simulation.AddHolyGrailShards`, total `2` Yellow with relic). `Unit.Barrier`, `Unit.IncomingDamageMultiplier`,
  `Unit.OutgoingDamageMultiplier`, `Unit.PreventsMasterReturn`, `ITremorBurstListener`,
  and `Simulation.HasTeamTargetReveal` provide shield, damage-amp, Master-lock, Tremor, and reveal hooks.
- **Replication**: `Simulation.IsAuthority` gates damage/modifiers in mirrors;
  `Simulation.WriteState` and `Simulation.ReadState` serialize full binary state with bitmasks.
  Details: docs/API_INDEX.md, docs/ABILITIES.md.

## Netcode Math (`Assets/Fbt/Core`)

- **Unified Server Timeline & Input Queue**: `ServerInputQueue` applies at most one non-empty
  `Order` per server tick in strict FIFO order, immediately draining empty heartbeat frames and
  coalescing consecutive identical `OrderKind.Move`/`OrderKind.Aim` bursts while preserving all discrete orders.
  `ClientPrediction` runs on a single authoritative timeline (`ClientPrediction.World` returns the
  direct local mirror on host and `RemoteInterpolation.World` on remote clients, with zero local
  position rollback or resimulation), keeps unacked orders in `ClientPrediction.Pending` for
  unreliable-UDP resend, and measures sub-ms ack RTT (`ClientPrediction.SmoothedRttMs`).
- **View Timelines**: `VisualSmoothing` provides 1-tick blending on local host. `RemoteInterpolation`
  renders all units (including own hero) and projectiles (`RemoteInterpolation.TryGetProjectilePosition`)
  smoothly in the past via a trimmed-percentile jitter buffer (P95−P5 over 1.5 s + underflow guard,
  no extrapolation, live pause preservation) advanced once per render frame.
- **Hit Detection**: `Simulation.Apply` keeps `Unit.ViewLag` at `0` under the unified server timeline
  so `Simulation.SeenPosition` evaluates live authoritative target positions for all players.

## Network (`Assets/Fbt/Net`)

- **`GameNet`** (`GameNet.cs`, `GameNet.Lobby.cs`, `GameNet.Training.cs`): FishNet `NetworkBehaviour` driving server tick,
  `HeroData` loading, connected pre-match lobby & two-stage `LobbyPhase` draft (`LobbySlotInfo`:
  Blue/Red/Spectator teams, unique Servant lock, Master pick), `GameNet.StartQuickPlay` pure-offline
  solo sandbox (`GameNet.IsSoloSandbox`, zero FishNet sockets/ports; `GameNet.IsSessionActive` / `GameNet.IsHostAuthority`),
  session-persistent `ClientHelloBroadcast.ClientToken` reconnect into dropped Hero/Master
  slots with auto-pause on disconnect, `GameNet.RequestTogglePause`, `GameNet.RequestRematch` /
  `GameNet.RequestReturnToDraft` (`SnapshotBroadcast.MatchEpoch` snapshot reset), direct 60 Hz local-host
  sync (`ClientPrediction.SyncLocalHost`, `ClientPrediction.IsLocalHost`, `ClientPrediction.RemoteWorld`),
  low-latency FishNet variable timing + pre-tick `GameNet.BeforeNetworkTick` input sampling + immediate
  event-driven discrete `InputBroadcast` + `LateUpdate` UI flush + Tugboat socket wakeups, `GameNet.PingMs`, and local training
  (`GameNet.SpawnTestEnemy`, `GameNet.SelectTestHero`, `GameNet.RestoreTestHeroes`,
  `GameNet.SetTestDummyEnabled`, `GameNet.ShowHitboxes`, `GameNet.PreviewPodium`). `ClientOrderQueue` buffers discrete clicks/casts
  alongside continuous RMB movement and coalesces same-tick `OrderKind.Move` superseded by a newer move or combat order.
- **Broadcasts**: `ClientHelloBroadcast`, `LobbyCommandBroadcast`, and `LobbyStateBroadcast` (reliable
  room/draft/pause/rematch/dummy sync, masking unconfirmed enemy picks during draft),
  `MatchActionBroadcast` (reliable shop/Grail, gated by `LobbyPhase.InMatch` and `!Simulation.Paused`),
  `InputBroadcast` (unreliable `InputPacket` resend window tagged with `InputBroadcast.MatchEpoch`),
  and `SnapshotBroadcast` (unreliable 60 Hz LZ4-compressed `SnapshotChunks` via `SnapshotCompressor`, capped at
  1100 B VPN-safe chunk MTU, reassembled by `SnapshotAssembler` for remote clients).
  Snapshot writer omits rewind history and skips idle slot/event fields. Details: docs/API_INDEX.md.

## View & HUD (`Assets/Fbt/View`, `Assets/Fbt/View/Resources/Hud`)

- **World View**: `UnitViews` (UnitViews.cs, UnitViews.Events.cs, `UnitViews.FxHelpers.cs`, UnitViews.StatusFx.cs,
  UnitViews.Ikki.cs, UnitViews.IkkiAfterimages.cs, UnitViews.Zenitsu.cs, `UnitViews.Vespa.cs`,
  `UnitViews.VespaFx.cs`, `UnitViews.VespaHarpoon.cs`, `UnitViews.VespaHarpoonPose.cs`,
  `UnitViews.VespaGuardPose.cs`, `UnitViews.VespaHwando.cs`, `UnitViews.VespaHwandoPose.cs`,
  `UnitViews.VespaHwandoSpinPose.cs`, `UnitViews.LiShuwen.cs`, `UnitViews.LiShuwenW.cs`,
  `UnitViews.LiShuwenE.cs`, `UnitViews.LiShuwenF.cs`, `UnitViews.LiShuwenCombo.cs`,
  `UnitViews.LiShuwenGCombo.cs`, `UnitViews.LiShuwenGComboFx.cs`, `UnitViews.LiShuwenGlasses.cs`,
  `UnitViews.LeiHeng.cs`, `UnitViews.MetalBat.cs`, `Assets/Fbt/View/Vfx/MetalBatDemonAura.shader`, `UnitViews.Hei.cs`, `UnitViews.Billy.cs`, `Assets/Fbt/View/Vfx/BillyBulletTrail.shader`, `Assets/Fbt/View/Vfx/BillyBullet.shader`, `UnitViews.Ricardo.cs`, `UnitViews.RicardoVfx.cs`, `UnitViews.RicardoAudio.cs`, `MapPropViews.cs`,
  `UnitViews.Decapitation.cs`, `UnitViews.Bisection.cs`, `MeshBisector.cs`, `MeshBisector.Caps.cs`,
  `Assets/Fbt/View/Resources/BisectionCut.shader`, UnitViews.Masters.cs, UnitViews.Items.cs), `PredictedEventFilter`
  (per-unit predicted `SimEvent` deduplication across rollback tick shifts), `FogOfWarView`
  (`Assets/Fbt/View/FogOfWarView.cs`), `BaseZoneView` (`Assets/Fbt/View/BaseZoneView.cs`,
  `Assets/Fbt/View/Resources/BaseZoneGround.shader`, `Assets/Fbt/View/Resources/BaseZoneBarrier.shader`:
  terrain-hugging `RoundState.BaseShopRadius` ground borders + dual-pass hexagonal `RoundState.InBuyPhase`
  cage walls with hero-proximity ripples and hex-shatter unlock dissolve), and `ViewClock` (`Assets/Fbt/View/ViewClock.cs`) manage model instances, fog-of-war unit/projectile visibility
  (`Simulation.IsVisibleToTeam`, `Simulation.HasTeamSight`, `Effect.Hidden`), ground rings,
  WC3-staged legacy animation fades, unit-clock action timers, `Bodygroups`, projectiles,
  time-scaled 3D audio pitch, and monotonic `_FbtMapTime` shader time on the unified timeline
  (`ClientPrediction.World` / `RemoteInterpolation.World`). `HoverOutlineRenderFeature`
  (`HoverOutlineRenderFeature.cs`, `HoverOutlineRenderFeature.SumiE.cs`, `HoverOutlineRenderFeature.NoirAim.cs`, `Assets/Fbt/View/HoverOutline.shader`) renders Passes 6–7 (stencil-masked depth-projected ground
  decals that conform over curbs/stairs while keeping opaque units on top), Pass 3 ("FogOfWarOverlay" depth-reconstructed
  world shroud from `FogOfWarView`, paired with `#if defined(_SURFACE_TYPE_TRANSPARENT)` water
  shading in `Assets/Fbt/View/Map/Shaders/FbtMapCommon.hlsl`), Pass 2 ("UnitStatusOverlay": white
  hit-flash, golden invulnerable/anti-stun aura, silence rim), silhouette hover outlines, a
  dedicated AfterRenderingTransparents translucent-hero pass (after skybox/water/rings and before
  `VfxRenderFeature`) running the 2-pass `Assets/Fbt/View/Resources/HeroTranslucent.shader`
  (whole-unit depth pre-pass + UniversalFragmentPBR with optical-cloak stealth Fresnel), Pass 5 ("RendSpace") screen shear, Passes 8–9 ("SumiEPass") silhouette mask + sumi-e ink calligraphy / inverted manga impact-frame composite, and `Assets/Fbt/View/Resources/NoirAim.shader` (`NoirAimPass`: monochrome noir world, exposed color-pop & through-wall X-ray enemies, and camera-local first-person revolver viewmodel); stunned units instead show the overhead `AbilityVisual.StunEffect` particle. `WorldScale` converts between
  simulation and Unity coordinates. `FollowCamera` tracks free pan/edge-pan/lock, wheel zoom, and
  60 Hz WC3 shake; `PlayerInput` (PlayerInput.cs, PlayerInput.Overlays.cs, `PlayerInput.Vector.cs`, `PlayerInput.Grapple.cs`) handles `CastMode`
  casting, `IVectorBounceAbility` hold-to-vector ricochet preview/casting, `IGrappleAnchorAbility` 3D obstacle/rooftop raycasting (`MapWorld.TryRayObstacleWithSnap`), hover target picking, hardware MOBA cursors (`GameCursor`), range/AoE reticles, and
  Hero/Master switching.
- **Visual Definitions & Settings**: `AbilityVisual` (`AbilityVisuals.cs` and hero/master partials),
  `HeroVisual`, `ItemVisual`, `DescriptionBlocks` (`DescriptionBlocks.cs`: reusable structured tooltip/Codex/talent
  cards with ability-icon chips, 2-column stat grids, blue recast blocks, and tier-colored talent callouts), and
  `HudModifiers` store view/HUD descriptors outside Core.
  `GameSettings` (InputBind.cs, GameSettings.cs, GameSettings.Storage.cs, GameSettings.Bindings.cs,
  GameSettings.Runtime.cs) persists `InputBind` hotkeys (including `ActionBinding.Scoreboard` and
  `ActionBinding.PauseMatch`), `HudVisualStyle` (`GameSettings.UiStyle`), custom `HealthBarTeam` healthbar colors
  (`GameSettings.AllyHealthBarMatchesOwn`), camera, audio, UI scale, and URP runtime graphics with Play-exit
  restore; `SettingsMenu` (SettingsMenu.cs, SettingsMenu.Tabs.cs, `SettingsMenu.HealthBarColors.cs`) hosts the 8-tab modal and
  `MusicPanelView`. Audio/music playback in `Assets/Fbt/View/Audio` (`GameAudioManager`,
  `MusicLibrary`, `NativeFilePicker`) manages master/BGM/SFX mixes and user playlist import.
- **HUD**: `GameHud` (GameHud.cs, GameHud.Overlays.cs) runs on `DefaultExecutionOrder`, hosts
  `DuelTopBar` (buy/pause clock and DC badges), `HudMinimap` (bottom-left Fuyuki zone switcher,
  live `FogOfWarView` shroud + base/capture zone rings + fog-filtered markers, LMB pan / RMB move), `MatchMenu` (`MatchMenu.cs`, `MatchMenu.Lobby.cs`,
  `LobbyStagePreview.cs`: open-stage 3D Servant & Master riverside diorama with LMB drag-to-rotate, Contract Showcase,
  live 3-style switcher, pre-match room & draft with live `KitInspectorView` skill reader, F10 smart dummy & hitbox toggles),
  `CodexPanel` (`CodexPanel.cs`, `CodexPanel.Items.cs`,
  `CodexCatalog`: Main Menu encyclopedia for Servant/Master skill & recast trees, Base Shop, Black Market, and Relics/Grail),
  `PatchNotesPanel` (`PatchNotesPanel.cs`, `PatchNotesPanel.Archive.cs`: Main Menu balance changelog tab), `StrictRulesPanel`,
  `ScoreboardPanel` (buy/fight/round-end
  banners, deduplicated kill feed, pause overlay, fog-safe scoreboard modal with K/D/A & zone time, dummy DPS card),
  3D end-of-match championship podium (`MatchPodiumStage`, `MatchPodiumMeshes`, `MatchPodiumOverlay`: Fuyuki bridge
  tiered pedestals for Cock diff / Hands diff / aura diff, LMB camera orbit, scoreboard & rematch dock), `FirstPersonAimOverlay`, hero-agnostic `HeroPanel` (HeroPanel.cs, HeroPanel.Slots.cs,
  HeroPanel.Economy.cs, `HeroPanel.ItemMenu.cs`, HeroPanel.MasterAndTooltips.cs), style-polymorphic procedural chrome & themes
  (`HudStyleEngine.cs`: `HudStyleEngine`, `DuelHeaderChrome`, `OrnamentDivider`, `ArcaneCrestElement`, `StashTabChrome`; `HudSurfaceTextures.cs`:
  `HudSurfaceTextures`; `HudChrome.cs`: `ChamferFrame`; `HudBars.cs`: `GradientBar`, `SealPipsView`;
  SDF fonts in `Assets/Fbt/View/Resources/Hud/Fonts` and fallback crests in `Assets/Fbt/View/Resources/Hud/Icons`),
  `BlackMarketPanel`, fullscreen `TalentTreePanel` (right-column inspector;
  `TalentTreePanel.cs`, `TalentTreePanel.Detail.cs`, `TalentVisual`, `TalentVisuals.cs`, `TalentVisuals.Vespa.cs`, `TalentVisuals.LiShuwen.cs`, `TalentVisuals.Ikki.cs`, `TalentVisuals.Zenitsu.cs`, `TalentVisuals.LeiHeng.cs`, `TalentVisuals.LeiHengSword.cs`, `TalentVisuals.MetalBat.cs`, `TalentVisuals.Billy.cs`, `TalentVisuals.Ricardo.cs`), and `UnitBars` (`UnitBars.AmmoDrum.cs` via `IAmmoDrumAbility`, `UnitBars.RoundRule.cs` via `IRoundRuleAbility`), projects
  ground/overhead overlays, `GameNet.ShowHitboxes` combat hitboxes, and animated ground click
  indicators (`GameHud.ShowGroundClick`) in `GameHud.LateUpdate`, and exposes `GameNet.PreviewSpeed`
  (0.1–1.0 slow motion).
  Details: docs/API_INDEX.md, docs/ABILITIES.md.

## Models & Data (`Assets/Art`, `Assets/Data`, `Assets/Fbt/Tools/Editor`)

- **KV Data**: `Assets/Data/Resources/npc` stores Dota `.kv.txt` definitions (`Kv1` parser) for
  `HeroData` (`Loadouts`) and `ItemCatalog`.
- **VMDL Models**: `Kv3` and `VmdlModel` parse Source `.vmdl` metadata, attachments, animations
  (AnimAddOffset, custom framerates), and named hitboxes (`ParticleModelHitboxes`).
- **Importers**: `VmdlModelImporter` slices legacy Animation clips from FBX takes in
  OnPreprocessAnimation from `.fbtmodel.json` (Unity-native direct `.png` manifest supporting
  `VmdlModel.KeepNodes`, `VmdlModel.AnimRootPrefix`, piecewise `VmdlModel.TimeKey` curve retiming, two-sided & alpha-clipped materials) or `.vmdl`,
  flips attachment X axis, hides non-default meshes, and maps URP Lit / `HeroLitTwoSided.shader` materials. Hero models live
  under `Assets/Art/Heroes`, Masters under `Assets/Art/Masters`.
  Alpha-clipped decals support emission in a UV rectangle (`UnitViews.Ricardo.cs`).

## VFX (`Assets/Fbt/Vfx`, `Assets/Fbt/View/Vfx`)

- **Core Runtime (`Fbt.Vfx`)**: Source-space (Z up) CPU port of Source2Viewer `.vpcf` logic
  (`ParticleSystemDefinition`, `ParticleSystem.Step`, `Functions`, initializers, operators, model
  attachments, force generators, `SpriteCard`, `RenderModels`, `RenderProjected`,
  `RenderDeferredLight`, `RenderSound`, and Ribbons.cs) plus classic WC3 `.mdx` runtime in
  `Assets/Fbt/Vfx/Wc3` (`MdxDefinition`, `MdxParser`, `MdxInstance`, `MdxPath`, `Wc3RibbonStrip.cs`, `Wc3RibbonTrail`).
- **Unity Scene & Importers**: `VfxPlayer` (`VfxPlayer.cs`, `VfxPlayer.Collect.cs`,
  `VfxPlayer.Workers.cs`, `VfxPlayer.Projected.cs`, `VfxPlayer.Wc3.cs`) pools, steps in parallel,
  culls, and uploads Source 2 and WC3 buffers to `VfxRenderFeature`
  (`Assets/Fbt/View/Vfx/ParticleSpritecard.shader`, `Assets/Fbt/View/Vfx/ParticleProjected.shader`,
  `Assets/Fbt/View/Vfx/Wc3Mdx.shader`), while `VfxModelDrawer` renders pooled model copies
  (`VfxModelTable`), `VfxLightPlayer` pools URP Forward+ particle lights, and `VfxSoundPlayer`
  pools 3D particle sound voices. `VfxImporter` (`Assets/Fbt/Tools/Editor/VfxImporter.cs`,
  `Assets/Fbt/Tools/Editor/VfxImporter.Assets.cs`) decompiles `.vpcf` + textures into
  `Assets/Art/Vfx/Resources/vfx`; `Wc3MdxImporter` (`Assets/Fbt/Tools/Editor/Wc3MdxImporter.cs`,
  `Wc3CascReader`, `Wc3BlpDecoder`) imports WC3 `.mdx` + `.blp`/`.dds`/`.tga` textures from the map
  and local CASC into `Assets/Art/VfxWc3/Resources/wc3`. `VfxPreview` inspects both `.vpcf` and
  `.mdx` effects. Full details: docs/VFX_RUNTIME.md.

## Map (`Assets/Fbt/Core/Map`, `Assets/Fbt/View/Map`, `Assets/Fbt/Tools/Editor/Map`)

- **Nav Grid (`Fbt.Core`)**: `MapNavGrid` (MapNavGrid.cs, MapNavGrid.Dash.cs, MapNavGrid.Sight.cs,
  MapNavGrid.Serialization.cs) loads FNAV v1 (`Assets/Data/Resources/Maps/fuyuki.nav.bytes`). The optional JUMP
  trailer stores absolute obstacle tops and blocked cells for `MapNavGrid.CanTraverseJump`. Air movement
  sweeps the unit footprint at its simulated foot height. Billy validates the arc to walkable ground in the same connected component before entering a gap. Snapshots carry his exit point and crossing speed. The grid also exposes
  `MapNavGrid.GroundHeight` (32u), walkability/trees/`MapNavGrid.NavSightBlocked`/`MapNavGrid.NavDashPassable` (64u),
  `MapNavGrid.CliffSightHeight` (`118`u), `MapNavGrid.HasLineOfSight`, `MapNavGrid.StampSightMask`,
  `MapNavGrid.StampCircleMask`, zone ids (`arena`, `aotk`, `ubw`), exterior resolution
  (`MapNavGrid.ResolveMoveGoal`), `MapNavGrid.TraceSegment`, `MapNavGrid.TraceDashSegment`,
  `MapNavGrid.TraceDashSegmentWithNormal`, `MapNavGrid.SettleDashPosition`, and `NavPathfinder` smoothed A*.
- **World & Lighting (`Fbt.View`)**: `MapWorld` binds `GameNet.ActiveNav`, ground queries, zone
  switching, and camera occluder fades in `Assets/Scenes/Fuyuki.unity` (`Assets/Scenes/SampleScene.unity`
  retains flat `y = 0` fallback when `MapWorld` is absent); `MapSky` drives `MapSky.PresetForRound`
  lighting (`day`/`sunset`/`night`/`dawn`) alongside `MapNightLight` fixtures, with decals and
  shopfronts shaded by `Assets/Fbt/View/Map/Shaders/FuyukiDecal.shader` and
  `Assets/Fbt/View/Map/Shaders/FuyukiShopfront.shader`.
- **Editor Baking (`Fbt.Tools`)**: `FuyukiImporter` (FuyukiImporter.cs, FuyukiImporter.Assets.cs)
  generates scene prefabs/materials from `0.0254` to `WorldScale.MetersPerUnit`; district & polish builders
  (`FuyukiStairsBuilder`, `FuyukiGroundBaker`, `FuyukiChurchRedesignBuilder`, `FuyukiSWParkBuilder`,
  `FuyukiNWTerracesBuilder`, `FuyukiSouthRiverBuilder`, `FuyukiRyuudouBuilder`, `FuyukiMatouBuilder`,
  `FuyukiPlaygroundBuilder`, `FuyukiFountainCleanupBuilder`,
  `FuyukiCastleRoadBuilder`, `FuyukiEmiyaBuilder`, `FuyukiNortheastBuilder`
  (`FuyukiNortheastBuilder.PortCorner.cs`), `FuyukiNorthParkBuilder`
  (`FuyukiNorthParkBuilder.Bridges.cs`), `FuyukiWorldPolishBuilder`
  (`FuyukiWorldPolishBuilder.Decals.cs`), shared `FuyukiMeshGen`/`FuyukiDistrictUtils`) rebuild
  stairs, retaining walls, canals, overlooks, road/park/district props, decals, and SDF ground maps; `FuyukiNavBaker` (FuyukiNavBaker.cs, FuyukiNavBaker.Grid.cs) bakes
  scene geometry/trees back into `fuyuki.nav.bytes`; `FuyukiMapOptimizer` (FuyukiMapOptimizer.cs,
  FuyukiMapOptimizer.Meshes.cs, `FuyukiOrigBindings`) deterministically merges untextured building submeshes into
  `Assets/Fbt/View/Map/Shaders/FuyukiBuilding.shader` vertex palettes and chunks trees/mega-meshes;
  `CaptureZoneEditorWindow` (`CaptureZoneEditorWindow.cs`, `CaptureZoneEditorWindow.Map2D.cs`,
  `CaptureZoneEditorWindow.SceneGui.cs`, `CaptureZoneEditorWindow.Metrics.cs`, plus `MapInspectors.cs`
  shortcuts on `MapWorld` / `MapMetadata`) provides an interactive 2D tactical minimap, terrain-draped
  3D Scene View drag handles, and live A* / 60 Hz walk-time & coverage validation for the `5 × 3`
  `MapMetadata.CaptureZonePositions` layout (`Fbt/Map/Capture Zone Editor`).
  Editing workflow & contracts: `.agents/rules/map.md`.

## Release & External Tooling

- **Windows Build & Updater**: `ReleasePublisherWindow` (`Assets/Fbt/Tools/Editor/ReleasePublisherWindow.cs`,
  menu `Fbt/Release/Build & Publish Windows...`) drives Windows x64 builds and GitHub Releases publishing
  with `Tools/Launcher/publish-release.ps1` and the standalone .NET WinForms updater in `Tools/Launcher/`
  (`Tools/Launcher/FbtLauncher.csproj`, FbtLauncher — SHA-256 delta updates).
- **Map Export**: `Tools/FuyukiExport/export_fuyuki_for_unity.gd` exports Fuyuki geometry from Godot for `FuyukiImporter`.
