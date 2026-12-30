# Architecture

Compact system map of what exists now. Rationale lives in `docs/DECISIONS.md`, public facade
signatures in `docs/API_INDEX.md`, VFX internals in `docs/VFX_RUNTIME.md`, and layer contracts/traps
in `.agents/rules/`. Keep this file a high-level subsystem map — do not list every partial file,
hero class, or field name here.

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

Code lives under `Assets/Fbt`, one folder and `.asmdef` per assembly.

## Simulation (`Assets/Fbt/Core`)

- **Core engine**: `Simulation` (partial files for orders, combat, dashes, projectiles, masters,
  items/deployables, match/rounds, rewind, and binary state), `Unit`, `Ability`, `AbilityRoles.cs`
  (narrow `I*` role interfaces for specialized mechanics), `Modifier` (`ModifierTypes`),
  `Loadouts` (`Loadouts.PlayableHeroes`, `Loadouts.PlayableMasters`), `HeroData`,
  `TrainingDummyState`, and `MapPropDef`.
- **World & clocks**: fixed `Simulation.TickRate` (60 Hz), game units (`100 = 1 m`), and
  server-authoritative `Simulation.Paused` (`Simulation.PauseTeam`). Timers decrement by
  `Simulation.TickDt` × `Unit.TimeScale` (`Unit.BaseTimeScale` × `Simulation.GlobalTimeScale`),
  with independent `TimeChannel` multipliers (`Unit.TimeScaleFor`). Dashes and projectiles step
  on independent `AttackClock` timelines.
- **Orders, sight & combat**: player input enters via `Simulation.Apply` (`Order`, 2-slot FIFO
  `Unit.BufferedOrders`, `Order.ForMaster` routing, `RoundState.InBuyPhase` gating, and Fog of War
  checks via `Simulation.IsVisibleToTeam` / `Simulation.HasTeamSight`). Casts follow
  `Ability.OnCastStart` → CD → `Ability.Execute` with MOBA chase-to-cast (`Ability.UnitCastRange`,
  `Ability.CanCompleteCast`). Dashes sweep `MapNavGrid.TraceDashSegment` (passing low props,
  stopping on buildings/cliffs, settling via `MapNavGrid.SettleDashPosition`); projectiles sweep
  terrain/props, clash by Combat LVL, and resolve `DefenseModifier` via `Simulation.ResolveDefense`
  emitting `SimEvent`s (`SimEventKind`). Hero-agnostic extension hooks live on `Ability`, `Modifier`,
  and role interfaces in `AbilityRoles.cs` (zero hero references in shared Core).
- **Combat hooks** (`CombatHooks.cs`, `SimulationHits.cs`, `SimulationClashes.cs`, `StatusEffects.cs`): `CastRef` names one
  cast (`DashState.Cast`, `Projectile.Cast`, `Simulation.CurrentCast`); `IClashOutcomeListener` hears both sides of every
  attack and defense clash (`ClashInfo`); `IUnbreakableAttack` keeps a dash through lost/tied clashes and blocks
  (`DashState.ClashDamageScale`); `IIncomingHitInterceptor` evades or grazes skill (and, if it asks, item) hits with their
  LVL and cast (`IncomingHit`), `IIncomingControlInterceptor` drops the stun or push of a skill (a grab that adds its hold by itself asks
  `Simulation.IsSkillControlIntercepted` first); `IClashEvader` lets a dash slip past an attack with neither cancelled; `MeleeStep` is the shared
  step of a close strike; `RhythmScaleState` (`IRhythmScale`) is the timing scale the HUD draws; `IKillListener` credits the
  killing hero; `IBasicAttackOverride`, `IPassiveStatsAbility`, `IDashStopFilter`, `ICastsThroughControl`
  (`Simulation.CanCastThroughControl`) and `IPressTiming` (a press judged by the frame its player saw) are opt-in roles;
  `TremorBurstPart` splits a Tremor Burst; `StatusEffects` owns the shared `BurnModifier` / `TremorModifier` and Scorch
  (`StatusEffects.DealScorch`); `Simulation.Roll` is an authority-only chance roll.
- **Masters, items & match (`Assets/Fbt/Core/Masters`, `Assets/Fbt/Core/Match`)**: each Servant
  pairs with a `UnitKind.Master` (`MasterCore`, shared Seal economy, `Simulation.GetMasterTargetHero`
  redirection during Round 8 Duel). `RoundState` drives rounds (`120` s, `12` wins, pre-round Buy
  Phase, round-start haste, dynamic `5 × 3` score-shifted capture zones + KOTH overtime/shrink,
  Holy Grail boons at Round 6, Round 8/16 `DuelState` event (incl. Round 16 3v3+ `DuelMode.Triad` split-control Head/Hands/Legs) and Round 12 `PepsimanRaceState`
  (`UnitKind.Objective`) with `EventBriefingState` start pause,
  waiting rooms & allied Master support, Relics, `Simulation.Rematch`).
  `ItemCatalog` / `Unit.Inventory` handle 6+6 slots, base-shop vs `1.5×` remote consumables,
  grace/half-price selling, and `BlackMarketState` auctions. `TalentCatalog` defines 14-node
  (8 White / 4 Yellow / 2 Red) custom-emblem trees unlocked via lost rounds, Grail shards, and Relics.
- **Per-player effects**: `Perception.Find` reads timed modifiers on the local viewer for HUD, model,
  pointer and audio changes. Skill eligibility and temporary item slot order are resolved in Core.
- **Replication**: `Simulation.IsAuthority` gates authority-only combat effects;
  `Simulation.WriteState` / `Simulation.ReadState` serialize full binary state with bitmasks.
  Details: `docs/API_INDEX.md`, `.agents/rules/core.md`.

## Netcode Math & Network (`Assets/Fbt/Core`, `Assets/Fbt/Net`)

- **Unified Server Timeline**: `ServerInputQueue` applies at most one non-empty `Order` per tick
  in FIFO order, draining heartbeats and coalescing identical `OrderKind.Move`/`OrderKind.Aim`
  bursts while preserving discrete orders. `ClientPrediction.World` aliases the authoritative server
  directly on host (`ClientPrediction.SyncLocalHost` + 1-tick `VisualSmoothing`, zero host
  `Simulation.WriteState`/`Simulation.ReadState` in solo) and uses `RemoteInterpolation.World` on
  remote clients (single `Simulation.ReadState` via compact interpolation trailer, trimmed P95−P5
  jitter buffer over `1.5` s, `RemoteInterpolation.TryGetProjectilePosition`, zero position rollback,
  `Unit.ViewLag = 0`; `InputFrame.ViewTick` only feeds `Unit.PressLag`), measuring real RTT via `ClientPrediction.SmoothedRttMs` (`GameNet.PingMs`).
  During mind-possession illusions (`Modifier.GrantsLocalDelusionIllusion`), `ClientPrediction` forks a
  local authoritative `DelusionIllusionWorld` sandbox (via `Simulation.WriteState`/`Simulation.ReadState`)
  so the victim's client keeps playing seamlessly at 60 Hz (`ClientPrediction.UsesLocalTimeline`) while
  sending heartbeat `Order.None` to the server, and snaps back to `ClientPrediction.AuthoritativeWorld` when possession ends.
- **FishNet glue (`GameNet`)**: drives the 60 Hz server tick (`GameNet.BeforeNetworkTick` samples
  input before each tick, remote clients flush fresh discrete orders immediately, catch-up server ticks
  coalesce remote snapshot broadcasts, `LateUpdate` flushes late UI broadcasts via dirty-frame Tugboat
  wakeups). Hosts pre-match lobby & two-stage `LobbyPhase` draft, reconnect via
  `ClientHelloBroadcast.ClientToken` with disconnect auto-pause, `SnapshotBroadcast.MatchEpoch`
  transitions, and pure-offline Polygon sandbox (`GameNet.StartQuickPlay` / `GameNet.IsSoloSandbox`,
  zero sockets).
- **Broadcasts**: reliable lobby/draft/shop, `ChatBroadcast`, `MapPingBroadcast` & `DeathRecapBroadcast` (`LobbyStateBroadcast`,
  `MatchActionBroadcast`); unreliable `InputBroadcast` (redundant resend window) and 30 Hz LZ4-compressed
  `SnapshotBroadcast` (ArraySegment chunks, `SnapshotCompressor.TryDecompressInto`,
  `SnapshotChunks`, `SnapshotAssembler`, `1100` B VPN-safe chunk MTU).
  Details: `docs/API_INDEX.md`, `.agents/rules/net.md`.

## View & HUD (`Assets/Fbt/View`, `Assets/Fbt/View/Resources/Hud`)

- **World presentation**: `UnitViews` (core lifecycle, `UnitViews.Events.cs`, `UnitViews.FxHelpers.cs`,
  `UnitViews.StatusFx.cs`, `UnitViews.IUnitLoadoutView` + per-hero views; new hero views go in
  standalone non-`partial` classes under `Assets/Fbt/View/Heroes/<Hero>/`), `PredictedEventFilter`,
  `FogOfWarView`, `BaseZoneView`, `DuelZoneView`, `DuelIntroTheaterView`, `TriadCursorView`, `PepsimanRaceOverlayView`,
  `MapPropViews`, `ViewClock`, and `WorldScale` render units,
  legacy animations, fog visibility, projectiles, 3D audio pitch/muffling, decals, bisection, and
  decapitation on the unified timeline.
- **URP custom passes (`HoverOutlineRenderFeature`)**: stencil-tagged outer+inner colored character inking
  (`HoverOutline.shader` Pass 10–11 + hero silhouette mask pass, stencil bit 5 `0x20`), ground decals (stencil depth-projected bit 6 `0x40`),
  Fog of War shroud (`HoverOutline.shader` Pass 3 + transparent water in `FbtMapCommon.hlsl`),
  unit status rim/hit-flash overlay, silhouette hover outlines, post-water hero translucency/stealth
  (`Assets/Fbt/View/Resources/HeroTranslucent.shader` sharing `FbtHeroLighting.hlsl` before `VfxRenderFeature`), screen shear
  ("RendSpace"), Sumi-E calligraphy/impact frames, and first-person Noir/viewmodel pass
  (`Assets/Fbt/View/Resources/NoirAim.shader`).
- **Camera, input & settings**: `FollowCamera` (free/edge-pan/lock, zoom, 60 Hz WC3 shake),
  `PlayerInput` (`CastMode`, vector bounce, 3D grapple/surface raycast, hover picking, `GameCursor`,
  Hero/Master switching), `GameSettings` / `SettingsMenu` (hotkeys, `HudVisualStyle`, custom
  `HealthBarTeam` colors, audio/graphics), and `Assets/Fbt/View/Audio` (`GameAudioManager`,
  `MusicLibrary`).
- **Visual descriptors & HUD**: `AbilityVisual`, `HeroVisual`, `ItemVisual`, `TalentVisual`,
  `DescriptionBlocks`, and `HudModifiers` store UI copy/descriptors outside Core. `GameHud` hosts
  `DuelTopBar`, `HudMinimap`, `MatchMenu` (`LobbyStagePreview`, `KitInspectorView`), `CodexPanel`
  (`CodexCatalog`), `PatchNotesPanel`, `StrictRulesPanel`, `DeathRecapPanel`, `MapPingController`,
  `GameChatPanel` (`HudChatAnnouncer`), `ScoreboardPanel`, `MatchPodiumStage` (3D end-of-match podium), `FirstPersonAimOverlay`, `QteTrialOverlay`,
  hero-agnostic `HeroPanel`, `BlackMarketPanel`, `DuelMerchantPanel`, `TriadRolePanel`, `EventBriefingPanel`,
  `EventEncyclopediaPanel` (sharing `EventEncyclopediaCatalog`), fullscreen `TalentTreePanel`,
  `UnitBars`, and procedural 3-style chrome (`HudStyleEngine`, `HudChrome`, `HudBars.cs`).
  Details: `.agents/rules/view.md`.

## Models, VFX & Importers (`Assets/Art`, `Assets/Data`, `Assets/Fbt/Vfx`, `Assets/Fbt/Tools/Editor`)

- **KV & models**: `Assets/Data/Resources/npc` holds `.kv.txt` data (`Kv1` → `HeroData`,
  `ItemCatalog`). `VmdlModelImporter` parses `.fbtmodel.json` or `.vmdl` (`Kv3`, `VmdlModel`) to
  slice legacy FBX clips, attachments, hitboxes, stylized `HeroLit.shader` character materials (with
  auto surface profiles & optional `_MaskMap`/`_BumpMap`), and `URP/Lit` / `HeroLitTwoSided.shader` prop materials.
- **VFX runtime (`Fbt.Vfx`, `Assets/Fbt/View/Vfx`)**: Source-space pure C# `.vpcf` runtime
  (`ParticleSystem`, `ParticleSystemDefinition`, `Functions`, `SpriteCard`, `RenderModels`,
  `RenderProjected`, `RenderDeferredLight`, `RenderSound`, `Ribbons.cs`) plus classic WC3 `.mdx`
  runtime (`MdxDefinition`, `MdxParser`, `MdxInstance`, `Wc3RibbonStrip.cs`, `Wc3RibbonTrail`).
  `VfxPlayer` pools, steps off-thread (`VfxPlayer.Workers.cs`), and uploads streaming buffers to
  `VfxRenderFeature` (`ParticleSpritecard.shader`, `ParticleProjected.shader`, `Wc3Mdx.shader`),
  alongside `VfxModelDrawer`, `VfxLightPlayer`, and `VfxSoundPlayer`.
- **VFX tools**: `VfxImporter` (Source 2 `.vpcf`), `Wc3MdxImporter` (`Wc3CascReader`,
  `Wc3BlpDecoder`), `VfxPreview`, and `VfxCatalogGenerator` (`docs/VFX_CATALOG.md`).
  Full details: `docs/VFX_RUNTIME.md`, `.agents/rules/vfx.md`.

## Map & Navigation (`Assets/Fbt/Core/Map`, `Assets/Fbt/View/Map`, `Assets/Fbt/Tools/Editor/Map`)

- **Nav grid (`Fbt.Core`)**: `MapNavGrid` (`MapNavGrid.DynamicProps.cs`) loads FNAV v1
  (`Assets/Data/Resources/Maps/fuyuki.nav.bytes`) plus the optional JUMP trailer
  (`MapNavGrid.CanTraverseJump`), providing 32 u ground height, 64 u walkability/sight/dash flags,
  static CSR 512 u prop spatial grid (`MapNavGrid.QueryPropsInRadius`), pooled/prewarmed per-`Simulation`
  dynamic prop nav unblocking (`Simulation.WarmupNavigation`), O(R^2) 8-octant shadowcasting sight/fog
  stamping (`MapNavGrid.StampSightMask`) + DDA `MapNavGrid.HasLineOfSight`, dash/projectile traces,
  zone ids (`arena`/`aotk`/`ubw`/`snow`/`duel`/`void`/`mansion`, with `MapNavGrid.MansionSubGrid`
  hosting the 115.2×79.4 m 2-story Tohno Mansion outside `fuyuki.nav.bytes`), and smoothed A* (`NavPathfinder`).
- **Scene & lighting (`Fbt.View`)**: `MapWorld` binds `GameNet.ActiveNav`, ground/obstacle queries,
  zone switching (incl. procedural `LenSnowArenaView` for `snow` and `ZonesExtra/mansion` + `TohnoMansionDoorController` for `mansion`), and occluder dither fades in `Assets/Scenes/Fuyuki.unity` (`Assets/Scenes/SampleScene.unity`
  stays flat fallback); `MapSky` drives round lighting presets alongside `MapNightLight` fixtures, and
  `FuyukiWinterTheme` toggles the seasonal Winter Fuyuki variant (`FuyukiMapTheme.Winter`, runtime shader/material snow & ice, 3-draw-call Christmas/Oshogatsu props via `FuyukiWinterFestiveProps` + `FuyukiFestiveGlow.shader`, winter `MapSky` presets, gentle snowfall, and `minimap_arena_winter.png` via `FuyukiWinterMinimapBaker`) with zero scene duplication.
- **Editor builders (`Fbt.Tools`)**: deterministic district/stairs/ground builders (`FuyukiImporter`,
  `FuyukiStairsBuilder`, `FuyukiGroundBaker`, `FuyukiDuelZoneBuilder`, `FuyukiTohnoMansionBuilder`, district builders using `FuyukiMeshGen` /
  `FuyukiDistrictUtils`), `FuyukiNavBaker`, `FuyukiMapOptimizer` (`FuyukiOrigBindings` preserving
  manual chunk overrides), and `CaptureZoneEditorWindow` (`Fbt/Map/Capture Zone Editor`).
  Editing contracts: `.agents/rules/map.md`.

## Release & External Tooling

- **Windows Build & Updater**: `ReleasePublisherWindow` (`Fbt/Release/Build & Publish Windows...`)
  drives Windows x64 builds and GitHub Releases via `Tools/Launcher/publish-release.ps1` and the
  standalone .NET WinForms binary-delta updater (`Tools/Launcher/FbtLauncher.csproj`).
- **Map Export**: `Tools/FuyukiExport/export_fuyuki_for_unity.gd` exports Fuyuki geometry from Godot.
