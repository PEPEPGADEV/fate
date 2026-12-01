# Decisions

Why things are the way they are. One entry per decision: date — decision. Why.
(Rejected alternatives.) When a decision is replaced, edit its entry in place and keep
the old choice in the rejected list with the reason; do not append a contradicting
entry. Read before re-opening a settled question.

## Engine and tools

- 2026-11-08 — Unity 6.3 LTS, URP. A long project needs a stable editor and plugin
  support. (6.6 update release: shorter support.)
- 2026-11-08 — MCP for Unity (CoplayDev) for editor control; Unity CLI for editor and
  module installs. (Official Unity AI MCP: needs a subscription, status unclear.)
- 2026-11-08 — Multiplayer Play Mode 2.0.2 for local multi-client tests: a second player
  without a build, editor-only, any netcode. (Builds: slow loop.)
- 2026-11-08 — Git + LFS for binaries.

## Agent workflow and knowledge

- 2026-11-08 — The agent makes design decisions and edits the roadmap itself,
  asking only when unsure or when a choice is hard to undo. VFX design (step 5)
  needs agreement.
- 2026-11-08 — Knowledge for future agent sessions lives in the repo, one place
  per fact: code and EditMode tests (`Fbt.Core.Tests`, `Fbt.View.Tests`),
  `@`[docs/STATUS.md](docs/STATUS.md) imported in [AGENTS.md](../AGENTS.md), `.agents/rules`
  (`*.md` files with `trigger: glob` frontmatter), `docs/ARCHITECTURE.md`,
  `docs/API_INDEX.md`, `docs/VFX_RUNTIME.md`, `docs/ABILITIES.md`, this file, and
  explicit `git status --short` checks (replacing an earlier session-start git
  hook and single-assembly test assumption). `/handoff` refreshes them;
  `DocsFreshnessTests` fails when docs name missing code or paths. (Agent
  auto-memory: outside the repo. Vector DB / RAG: retrieval misses on grep-sized
  docs. Raw chats: decisions mixed with discarded options.)
- 2026-11-29 — Split EditMode tests into `Fbt.Core.Tests` (pure Core/Vfx/Nav/KV
  simulation) and `Fbt.View.Tests` (View/Tools/HUD/FBX/`DocsFreshnessTests`)
  using direct assembly references instead of `AppDomain` string reflection; run
  targeted fixtures (`group_names`) during iteration and the full suite +
  `DocsFreshnessTests` at task completion / `/handoff`; cache shared `.vpcf.txt`,
  FBX, and `fuyuki.nav` (`Assets/Data/Resources/Maps/fuyuki.nav.bytes`) assets in
  `[OneTimeSetUp]`. (Single monolithic test assembly: slow re-imports and
  repeated asset loads per test.)

## Code structure

- 2026-11-11 — Play the Dota addon's original Ikki clips on drawn units
  from existing visual events, keeping `IkkiFF` contacts in snapshots so
  victim sounds play even if a render frame misses dash end. Normal speed
  preserves sample pitch/volume; slow-motion scales use
  `ViewClock.ApplyBulletTimeAudio` (`[0.82..1.0]` pitch floor +
  logarithmic `AudioLowPassFilter`, 2026-11-29). Adapt 3D attenuation to
  Unity scale and camera height; gate `IkkiD` proc audio on visibility.

- 2026-11-11 — `IkkiFF` follows current Dota Lua/KV (5 s CD, forward
  reach 120; bare `IkkiF` unlocks in sandboxes while `RoundState.Enabled`
  enforces `ItemId.IkkiRelic` gating, 2026-11-28). Append the hidden
  ability without shifting input indexes; split windup/strike dash clocks
  so only strike slows under `IkkiD` (releasing its factor from the rope
  at dash end); share direct-only targeting with book W; serialize a
  2-order soft buffer; keep one clip across stages + miss freeze; prefer
  canonical vpcf66 text preserving GUIDs; port 2 active VRF initializers
  and import the core glow texture.

- 2026-11-10 — `IkkiT` uses current Dota Lua stage timings and KV numbers
  (addon prose is older). Keep preparation, post-cast sequence, and
  delayed second hits separate so only the first two cancel on
  stun/death; register casts before T's reaction; snapshot a 2-order
  soft-lock queue; append T's index; import core VPK glow/ray textures.
  (Rejected: runtime texture aliases when originals exist in the core VPK.)

- 2026-11-10 — `IkkiD` follows the Dota passive and its 2 particles. Each
  moving attack owns an `AttackClock` whose temporary D factor stays
  separate from other multipliers, leaving enemy casts, cooldowns, and
  movement untouched. Append D exposing Q/W/E/R/D/F, reject passive cast
  orders before book-W cancel, and add 2 missing VRF operators.

- 2026-11-10 — `IkkiR` follows the Dota addon for mechanics and staging
  (no WC3): append R and its hidden dashes, expose Q/W/E/R/F via slot
  map, and reuse the dash runtime with no-hit/facing/linear speed-ramp
  integrated per tick so clock changes keep the curve.
- 2026-11-10 — Book particles are made by the user in Unity; import only
  Dota icons and existing clips. Unit-target quick-casts pick drawn
  transforms and send the target ID rather than running a server
  nearest-unit search under latency.
- 2026-11-08 — Pure C# `Simulation` in `Fbt.Core` separate from Unity:
  cheap world resimulation for prediction, per-`Unit` time scales,
  headless tests, deterministic replays. Cost: own collision, pathing,
  and netcode sync layer.
- 2026-11-08 — Code in `Assets/Fbt`, one folder per layer; `Fbt.Core`
  enforces `noEngineReferences` and namespaces match assembly names.
- 2026-11-08 — `float` and `System.Numerics.Vector2` in Core, not
  fixed-point: server is authoritative without lockstep, replays run on
  the same build. (Fixed-point: awkward.)
- 2026-11-08 — Tick 60 Hz (`Simulation.TickRate`), durations in seconds:
  fighting-style hero duels benefit from halved tick/interpolation wait,
  finer parry/combo windows, and smaller dash steps (~0.04 ms resim for
  2–6 heroes). (30 Hz sim: coarse duel windows.)
- 2026-11-08 — Durations are remaining values decremented by unit-scaled
  `dt`, not absolute deadlines, so a clock-scale change never jumps
  running timers.
- 2026-11-08 — Core distances in game units (`100 = 1 m`), keeping ported
  numbers readable while `WorldScale` converts in View.
- 2026-11-08 — Hero and ability numbers come from unchanged addon KV
  files (`Assets/Data/Resources/npc`, parsed by `Kv1` into `HeroData`),
  replacing the initial plain-property / planned JSON placeholder so KV
  updates are a file copy. (Hand-written JSON: second source of truth.)
- 2026-11-08 — Cast effects and clips derive from state ticks
  (`Unit.LastCastTick`, `Unit.LastExecuteTick`) deduplicated within
  `Ability.MinRecastTicks`, so predicted own casts show once without
  network messages or resim repeats. Effects stay view-only.
- 2026-11-08 — Hero clip switches blend over the outgoing clip's vmdl
  `fade_out_time`, as Source sequence transitions do. (Fixed 0.15/0.05 s
  blends: ignored authored times.)
- 2026-11-08 — Units turn at Dota's `0.6` rad / `0.03` s toward movement
  and freeze facing at cast start per WC3, striking along facing.
  (Cursor-aimed Q: wrong feel; Dota Stop() mid-turn drift: engine side
  effect.)
- 2026-11-08 — Dashes follow Lua CombatColliderManager order: all dashes
  move, swept dash-dash clashes by LVL, then unit hits/end with hero hull
  24. (Per-unit endpoint checks: order-dependent, miss head-on dashes.)
- 2026-11-08 — Knockbacks leave a target's `DashState` running as in Lua;
  only stuns cancel dashes. (Knockback replacing dash: wrong early
  assumption.)
- 2026-11-08 — Hybrid hero rule: mechanics from Dota addon, staging from
  WC3 map (cast times, pauses, pose run-out, shake). Applied to `IkkiQ`
  (0.14 s pause) and `IkkiW` (0.12 s pause). (All Dota: cut poses; all
  WC3: loses preferred mechanics.)
- 2026-11-08 — `IkkiW` always ends in a strike when completed or hit
  (WC3), shaped like `IkkiQ`'s sector and frontal defense with W's damage
  and stun. (WC3 325 circle: user preferred Q's sector.)
- 2026-11-08 — Camera shake follows Blizzard.j CameraSetEQNoiseForPlayer:
  up to `2 × magnitude` game units, sampled at 60 Hz on
  `ViewClock.GlobalTimeScale` (updated 2026-11-29 from per-frame
  `Time.time`), own player only (`FollowCamera.Shake`).
- 2026-11-08 — Recasts are a second loadout ability cast through
  `Ability.ActiveForm`, keeping cooldowns per ability and orders as slot
  indexes. (Swapping slot instances: would require snapshot swap state.)
- 2026-11-08 — `IkkiE` / `IkkiEE` pair WC3 staging (instant cursor turn,
  E2 strike 0.28 s and pause 0.12 s, shake 8.5 for 0.4 s, strike 85
  ahead) with Dota mechanics (r 240, damage, no push, land on marker
  facing flight).
- 2026-11-09 — `IkkiF` pairs Dota mechanics (+30 AGI, speed 650, +1 LVL
  on Q/W/E2 cap 5, `OrderKind.AttackMove` 500 blink every 8 s reset on Q
  hit, no end penalty, stats via `Modifier.AgilityBonus` /
  `Modifier.MoveSpeedAbsolute` and `Ability.CastTimeFor`) with WC3
  staging (1.5 s stance, shake 30 for 0.7 s, boosted Q/W/E2 rates/timings,
  native WC3 `.mdx` + 0.20 s walk afterimages from 2026-11-29; generic
  `AbilityVisual.BoostEffect` and `AbilityVisual.BlinkEffect` hooks
  remain). (Mutating ability fields during buffs: error-prone across buff
  exits and mirrors.)
- 2026-11-09 — Split HUD by job: `GameHud`, `MatchMenu`, `HeroPanel`
  (built from `Loadouts.Slots` + `AbilityVisual`, `Ability.CastFrom` +
  `Simulation.ActiveForm`), `UnitBars`, and `GameNet.PreviewSpeed` beside
  tick rate. (Monolithic Ikki-hardcoded HUD: duplicated Core recast and
  tooltip logic.)
- 2026-11-08 — Invisible enemies (`InvisibleModifier`) are not drawn for
  opponents while allies see them normally; `ItemId.WardSentry` adds
  1050 u true sight (`Simulation.HasTrueSight`,
  `Simulation.IsVisibleToTeam`, 2026-11-28, replacing the initial
  no-true-sight scope). (Dota translucent ally shader: unnecessary early
  on.)
- 2026-11-27 — Attacking projectiles (`ProjectileParams`,
  `SimulationProjectile.cs`, `SimulationDash.cs`) unify moving-attack
  clash resolution (dash-dash, dash-projectile, projectile-projectile) in
  chronological contact-time order matching Dota `combat_collision.lua`,
  `IkkiBookDash` W LVL deflection, `Simulation.ResolveDefense`
  block/parry/pierce, tracking ping-pong re-homing,
  `Simulation.TweenProjectileDirection` (`RinBarrage`), and compact 1-byte
  conditional snapshot flags for non-colliding markers (`IkkiE`,
  originally introduced 2026-11-08 as a straight-flight-only marker until
  attacking projectiles were needed).

## Networking

- 2026-11-08 — FishNet host mode pinned to git tag 4.7.3 (4.7.4 Yak Pro broken): friends
  host matches without dedicated servers.
- 2026-11-08 — Own prediction and reconciliation in Core over FishNet broadcasts, tested
  headless under simulated latency. (FishNet prediction attributes: tie state to
  NetworkBehaviours/Transforms; Quantum/Entities: full ECS rewrite.)
- 2026-11-09 — Snapshots and inputs use the unreliable channel: MTU-sized `SnapshotChunks`
  (4-tick `SnapshotAssembler`) + 1/8 s redundant input resends replace the 2026-11-08
  reliable per-tick snapshot that froze on head-of-line packet loss. (Per-client delta
  baselines: unnecessary at 2–6 heroes; FishNet split: forces reliable delivery.)
- 2026-11-09 — Snapshots send at 30 Hz over the 60 Hz simulation
  (`SnapshotChunks.TicksPerSnapshot`), halving host upload (~0.3 MB/s at 6 heroes) while
  inputs, timings, dash steps, and lag compensation stay at 60 Hz. (30 Hz sim: coarse.)
- 2026-11-08 — Client predicts the whole world in its mirror (drawing own unit with
  smoothed corrections) while interpolating remote units from server snapshots by adaptive
  jitter + 1 tick. (Fixed 100 ms delay: sluggish; remote mirror: jumps meters on orders.)
- 2026-11-09 — Remote units draw wholly from server state at their interpolated tick
  (`RemoteInterpolation.World`): events, clips, facing, invisibility, and projectiles
  match the drawn model instead of running ahead on the predicted mirror.
- 2026-11-09 — `ServerInputQueue` drains standing lag-burst backlogs (up to
  `ServerInputQueue.MaxQueued`, ~117 ms) by stepping one extra frame per 0.5 s while the
  queue never drops below 2.
- 2026-11-09 — Lag compensation up to 0.2 s (`Simulation.MaxRewindTicks`): monotonic
  `InputFrame.ViewTick` sets `Unit.ViewLag` so aimed hits sample `Simulation.SeenPosition`
  while defenses stay unrewound and unaimed AoEs use live positions. Network snapshots
  omit 112 B/unit history (`u.history`); `ClientPrediction` hydrates history from
  `RemoteInterpolation`.
- 2026-11-27 — Netcode hardening (Option A1): bitmask-gated unit/cooldown/polymorphic
  `Ability` state + `DashState.Waypoints` bool + omitted history (6 idle Zenitsus fit in
  1 MTU), `InputPacket.MaxFrames` = 15 via `BinaryPrimitives`, 60-tick
  `ClientPrediction.MaxPending` and `ServerInputQueue.MaxBuffer`, cast-preserving
  `ServerInputQueue.DrainWindow`, zero-reserialize `RemoteInterpolation.Record`, snapped
  remote blinks, solo-training isolation on peer join, polymorphic `Simulation.UnitHeight` /
  `Unit.IsDirectOnly` / `Unit.IsComboProtected`, and a 0.5 s `Simulation.Events` ring
  (`SimEvent`, monotonic `SimEvent.Id`) so rapid cancels never drop between 30 Hz snapshots.

## Content pipeline

- 2026-11-08 — Own particle runtime (`Fbt.Vfx`) loading Dota `.vpcf` and WC3 `.mdx`
  instead of hand-rebuilding 494 effects across 174 operator classes (median 32 particles,
  p90 400). (Shuriken / VFX Graph: cannot express Source 2 operator semantics.)
- 2026-11-08 — Port particle operator classes strictly on demand for the ability being
  ported, never by overall coverage count.
- 2026-11-09 — Ask the user per ability before porting Dota effects vs authoring Unity
  effects (`primal_beast_2022_prestige_cone` uses the ghost stand-in).
- 2026-11-09 — `VmdlModelImporter` bakes `.vmdl` attachments as empty child bone
  transforms (`attach_sword`, `attach_sword1`) so runtime effects skip per-frame vmdl math.
- 2026-11-09 — C_OP_SetControlPointsToModelParticles places attachment points during
  `ParticleSystem.Step` on a hidden posed model copy, as Source does, rather than while
  drawing as VRF does (drawing-time placement pre-simulated `ikki_e_main` from the ground).
- 2026-11-09 — Projectile effects set CP0 only at spawn so `ikki_e_main` stays bound to
  its ghost's sword via C_OP_SetControlPointsToModelParticles instead of snapping to the
  marker every frame.
- 2026-11-08 — Particles simulate on CPU in C# (one class per Source 2 operator, per-field
  arrays; Burst if profiling asks) and render on GPU. (GPU sim: wins only at 100k+
  particles; parent/child spawning, ordered trails, bone CPs, and per-effect stacks are hard.)
- 2026-11-29 — Optimize our C# particle runtime in place rather than wrapping VRF's
  OpenGL/Silk.NET renderer: shared streaming buffers, persistent zero-alloc worker pool
  (`VfxPlayer.Workers.cs`), `ParticleSystem.Reset` pooling + `VfxPlayer.Precache` warmup,
  zero-radius ribbon culling + sibling `RenderRopes.TryShareGeometry`, frustum culling,
  `SpriteCard.DynamicUniforms` / `SpriteCard.UpdateDynamicUniforms`, conditional
  `VfxRenderFeature` depth/opaque requests, `SpriteCard.CanBatch` ADD/LIGHTEN batching
  after ALPHA/MOD2X preserving `m_flDepthSortBias`, and mip LOD <= 2 in
  `Fbt/ParticleSpritecard`. (Mono Parallel.For: Task allocs/stalls; per-node pools:
  ballooned on 35-strike Zenitsu G; cross-effect ALPHA batching: broke sort order.)
- 2026-11-08 — Operator behavior and defaults come from Source2Viewer (ValveResourceFormat,
  MIT) checked against Dota Workshop Tools; Ghidra on particles.dll only if a visible gap
  has no open source. (Reversing the whole DLL: slow, no symbols.)
- 2026-11-08 — Target is "visually close to Dota", not frame-exact; our RNG is ours, and
  effects stay view-only and never networked.
- 2026-11-08 — Particle textures (227 of 232 are Dota's) extract at import via
  Source2Viewer CLI from the local Dota install: fine for private friends-only play; never
  publish with Valve assets.
- 2026-12-01 — Hero FBX files live in `Assets/Art` beside either `.fbtmodel.json` (Unity-native
  manifest + `.png` from NeoDex `Export to Unity?`, preserving non-uniform bone scales without
  `.vmat` or Dota visibility bones) or legacy `.vmdl`/`.vmat`/`.png`; `VmdlModelImporter` reads
  clip ranges, `Bodygroups`, and textures at `1 u = 1 cm` (`WorldScale`). (Source2Viewer → glTF:
  redundant; raw FBX `Renderer.m_Enabled`: blends across CrossFade and conflicts with mesh hiding.)
- 2026-11-08 — Legacy `Animation` component for hero clips: crossfade and per-state speed
  with no controller assets since sim drives position without root motion. (Mecanim /
  Playables: extra asset or mixer upkeep until layer blending is needed.)
- 2026-11-08 — Apply vmdl ModelModifier_ScaleAndMirror so heroes stand 2.2–2.4 m as in
  Dota, matching game-unit ranges and speeds. (Raw FBX: Ikki 1.9 m vs Nanaya 3 m.)
- 2026-11-28 — Free camera by default (`FollowCamera`, `GameSettings.CameraLock` off,
  one-time `GameSettings.KeyCameraMobaV1` `PlayerPrefs` migration), `CursorLockMode.Confined`
  in active unlocked play, 20 px `GameSettings.DefaultEdgePanWidth` across uncaptured HUD
  edges, and Space/Y (`ActionBinding.CameraCenter`, `ActionBinding.CameraToggle`) to
  center/lock. (2026-11-08 locked default: hid distant Fuyuki cliffs/shops/zones.)
- 2026-12-01 — URP Lit opaque by default on hero models (accidental F_ALPHA_TEST flags in addon
  `.vmat`s ignored); when a unit fades (`alpha < 1`, e.g. stealth or `ItemId.VanishStep`),
  `UnitViews` swaps at runtime to cached `Assets/Fbt/View/Resources/HeroTranslucent.shader`
  (UniversalFragmentPBR, 1:1 URP Lit lighting) paired with a whole-unit depth pre-pass in
  `HoverOutlineRenderFeature` (`Assets/Fbt/View/HoverOutline.shader` Pass 4) and restores opaque
  materials and shadows at `alpha = 1`. (Duplicate `_trans` assets: unnecessary; `Fbt/ParticleModel`:
  `SampleSH * 0.4` dimmed/warmed heroes vs URP Lit and per-mesh pre-pass double-blended multi-geoset seams.)
- 2026-11-08 — Spritecard rendering ports VRF's full pipeline: `Fbt.Vfx` fills instance
  records and uniforms, `Fbt/ParticleSpritecard` ports vertex/fragment stages, and
  `VfxRenderFeature` draws after transparents in VRF's order so Unity distance sorting
  never reorders systems inside an effect.
- 2026-11-08 — Particles use VRF's mapless light (ambient 1, no sun) so `m_flDiffuseAmount`
  and `m_flSelfIllumAmount` act as plain factors without scene lights over-brightening them.
- 2026-11-08 — `m_bShouldSort = false` draws particles unsorted (newest first for sprites,
  buffer order for trails), matching Source 2 across 48 effects where VRF ignores the flag.
- 2026-11-08 — Import particle textures as `sRGB` once and re-encode modulate-2x /
  refraction layers to gamma in the shader instead of maintaining duplicate texture imports.
- 2026-11-08 — Missing stock model overrides draw as one rim-lit translucent ghost
  stand-in (`Fbt/ParticleModel` `_MODE_GHOST`), while addon override `.vmat`s port per
  shader (`hero.vfx` dissolve, `global_lit_simple` translucent).
- 2026-11-08 — Un-overridden model renderers fade the model's own textures by particle
  alpha with a depth pre-pass (`ikki_shura_afterimage.vpcf`), hiding internal faces.
- 2026-11-08 — `RenderModels` poses pooled scene copies via legacy clips and applies
  `m_MaterialVars` per copy's `MaterialPropertyBlock` (needed by Len clone dissolve).
- 2026-11-08 — Stamp external CP moves at step start after age advance, as Dota moves
  attached points at frame start, so `< 0.01` s change-age afterimages emit
  (`ikki_shura_afterimage.vpcf`; VRF's pre-step stamp makes change age 0.017 s at 60 fps).
- 2026-11-08 — Separate `ControlPoint.Model` from live `ControlPoint.ModelObject`, as in
  VRF: a prefab alone draws the model; only a scene instance supplies playing clip and scale.
- 2026-11-09 — Local host `GameNet.PreviewSpeed` scales Unity time and FishNet tick rate
  together, resetting when a remote peer joins, the host stops, or the HUD disables.

- 2026-11-10 — F10 local testing spawns enemies and switches control on `GameNet` (or via
  solo-preview hero cards) while preserving real teams, cutting pending inputs by sequence,
  scaling interpolation time, and restoring the home hero when a remote player connects.

- 2026-11-11 — `ZenitsuQ` locks aim on first press (as WC3 does at action start) while
  retaining Dota's up-to-3 s releaseable charge, original audio/particles, and reliable
  post-auth lobby pick instead of WC3's preset charge branches and swaps. `shortcut:`
  unported noise/remap/oscillation/light/endcap operators wait for visual review.

- 2026-11-11 — `ZenitsuD` ports Dota's 0.4 s reserve refill (`spell7`, `attach_breath`)
  and source-owned passive mark finisher instead of WC3's channelled mana drain, carrying
  spent Q reserve through existing cast remaining time for prediction.

- 2026-11-11 — `ZenitsuW` ports Dota's hold-to-aim continuous 6-leg zigzag from shared
  prediction/view route math and per-segment clash checks, keeping Dota's shared
  charge/dash poses instead of WC3's fixed mana-gated sequences (index 10 at 2×).

- 2026-11-11 — `ZenitsuE` ports Dota's partial multi-hit, full-charge first-target drag,
  paired lift (`1` clip at 0.7×, grounded ring/camera, 0.2 s stun fall, displacement
  release, derived height instead of general vertical physics), and Dota VFX/audio (+2
  operators) instead of WC3's mana-gated multi-hit sequences. `shortcut:` stock aftershock
  projected decals and deferred light remain unsupported.

- 2026-11-11 — Fix `VmdlModelImporter` animation-only FBX slicing (select actual take
  metadata rather than forcing Take 001 at frame 0, offset relative vmdl ranges by first
  frame in OnPreprocessAnimation, and test rendered bone motion) and import core VPK flare
  textures at authored paths without aliases.

- 2026-11-11 — `ZenitsuF` uses Dota-only Lua/KV/particles (no WC3): non-interrupting Q/W
  route planning reusing W's routed dash, stun-proof 1.5 s `spell8` release preserving
  world points, unprotected full-charge dash, owner/enemy route visibility, 23 ported VRF
  functions, and explicit Harpy cue (deferred/CP lights and general RenderSound remain
  unsupported). (Rejected: Q/W-style area protection, straight substitute path, stale
  compiled `.vpcf`s.)

- 2026-11-11 — `ZenitsuR` uses Dota-only launch, exact quadratic-drag lift surviving
  caster death, fixed-chord-speed 8-point circle, LVL2/3 half-charge protection, pure
  damage at 6 charge, vpcf45 upgrade rules, and authored textures (deferred lights
  unsupported). (Rejected: Q speed-based progress, generic parabola, full-only guard.)

- 2026-11-12 — `ZenitsuT` uses Dota-only Lua/KV over stale prose (1.5× AGI passes, 0.5×
  pulses, 3000 range, single per-leg hit history, lag-compensated branch choice at release,
  direct context on final hit only), 8 ported VRF functions + `ParticleSystem.Restart`,
  canonical pass/endcap `.vpcf`, and stock VPK Source sphere skin 12 (aftershock
  projected/light/shake unsupported). (Rejected: guaranteed distant hit, marks per pass.)

- 2026-11-12 — Collect texture dependencies from effective `SpriteCard` layers as well as
  resource strings so omitted renderer defaults (`base_sprite`, `base_trail`) import from
  the Dota VPK instead of passing regex-only checks or using generic substitutes.

- 2026-11-12 — `ZenitsuCombo` uses Dota-only staged Core state (anchored charge, protected
  overcharge/flight, LVL3 `ZenitsuComboDash` clash floor, retained low-charge final dash,
  seeded lightning RNG, wheel angle in orders, FOV-fitted camera, explicit Harpy cue;
  deferred/CP lights and general RenderSound unsupported). (Rejected: WC3 staging, texture
  substitutes, unconditional pure Q damage.)

- 2026-11-12 — Port `CreateOnModel` and `LockToBone` in full: ModelDoc hitboxes + skin
  weights on `IParticleModel`, live hidden-renderer bone poses via `IParticleModelObject`,
  underscore punctuation sanitization, reversed reflected winding, and lossless `ulong`
  4×ushort bone indices. (Rejected: generic bounds, frozen bind poses, duplicate clip sampling.)
- 2026-11-09 — Replace connection IMGUI with UI Toolkit MOBA HUD (`GameHud.uxml`,
  `GameHud.uss`, `GameHud.cs`), keeping F10 sandbox controls out of combat panels.
- 2026-11-09 — Cast progress uses the same full-icon clockwise radial reveal as cooldowns,
  tinted green instead of dark, drawn in UI Toolkit without textures or shaders.
- 2026-11-09 — Confine directional UI navigation to lobby and open menus so pressing W in
  combat never moves focus onto Q's tooltip; retain Tab and pointer hover.
- 2026-11-27 — Port `fate-standalone` 8-tab `SettingsMenu` (`GameSettings`,
  `MusicPanelView`, `MusicLibrary`, `GameAudioManager`, `NativeFilePicker`,
  `InputBind`, `BindMouseButton`, `CastMode`, `Ability.AreaHint`,
  `GameSettings.UiScale` via runtime `PanelSettings` clone), preserving legacy
  `PlayerPrefs` keys and snapshotting/restoring runtime URP (`renderScale`,
  `msaaSampleCount`, `shadowDistance`, SSAO) on Play exit so `PC_RPAsset.asset`,
  `PC_Renderer.asset`, and `Panel.asset` stay clean.
- 2026-11-28 — Extend `InputBind` + per-slot `CastMode` (`CastMode.Normal`,
  `CastMode.Quick`, `CastMode.QuickRelease`) to items 1–6,
  `ActionBinding.AttackMove` (`GameSettings.AttackMoveCastMode`), `ZenitsuW`,
  `ZenitsuComboDash`, and `ActionBinding.SelectHero` (F1) /
  `ActionBinding.SelectMaster` (F2) / `ActionBinding.SwitchControl` (Tab),
  fixing `PlayerPrefs.HasKey`, `GameSettings.RightClickCancelsAim`,
  `Application.runInBackground`, `mainLightShadowmapResolution`, and
  `MusicLibrary.BaseVolume` (0.5). `shortcut:` unimplemented standalone toggles
  (quick-buy, box-select, mana, minimap side, chat, localization, voice) omitted.
- 2026-11-27 — MOBA HUD overhaul (Phases 1–2): polymorphic contracts
  (`ResourceBarState`, `Ability.EffectiveCombatLevel`, `Ability.DamageKind`,
  `Ability.CastDisplayValue`, `Ability.ActiveWindowFraction`,
  `Ability.AltSlotAbility`, `Simulation.QueuedCountForSlot`,
  `HudModifiers.Collect` in `AbilityVisuals.cs`), `ClientOrderQueue` sub-tick
  buffering, `GameHud.LateUpdate` projection, and
  `Assets/Fbt/View/Resources/Hud/ikki_top.png` &
  `Assets/Fbt/View/Resources/Hud/zenitsu_top.png` combo cards.
- 2026-11-27 — Port Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMap.prefab`,
  `FuyukiTreeInstance` `MaterialPropertyBlock` tints, 13 `Fbt/Map/*` shaders,
  `WorldScale.MetersPerUnit` `0.01 / 0.0254` Z-reflected import,
  `SampleScene.unity` `MapWorld.Current` null fallback) as editable assets
  rather than Terrain, baking `Assets/Data/Resources/Maps/fuyuki.nav.bytes`
  via `FuyukiNavBaker`.
- 2026-11-27 — Map navigation & collision: immutable `MapNavGrid`
  (`GameNet.ActiveNav`, `Simulation.Nav` 3000u fallback) + per-sim
  `NavPathfinder` A* (`Unit.MoveWaypoints`), `MapNavGrid.MaxStepHeight` (48u),
  `MapNavGrid.WallMargin`, `MapNavGrid.ZoneArena` `MapNavGrid.ComponentId`
  (`MapNavGrid.NearestFree`, `MapNavGrid.NearestFreeInComponent`),
  `MapNavGrid.TraceSegment` ending ground dashes as `DashEnd.Completed` (vs
  `DashEnd.Collide`), and `MapNavGrid.ClampBlink`.
- 2026-11-27 — Narrow stair-only plateau crossings in `FuyukiNavBaker`
  (`FuyukiStairsBuilder` `FuyukiStairsBuilder.Flights` aprons, `jp_river_banks`,
  `o_jp_ryuudou_gate` `loPad` 24u, `extra_stairs`) instead of grass slopes.
- 2026-11-27 — Directional off-map ray goals via 4-connected border BFS
  (`MapNavGrid.IsExterior`, `MapNavGrid.ResolveMoveGoal`) and capped A* detours
  (`1.5×` + 4 cells) instead of sideways Euclidean snapping.
- 2026-11-27 — MOBA HUD overhaul (Phases 3–4): `SimEventKind.DefenseBlocked`,
  `SimEventKind.DefenseParried`, and `SimEventKind.DefensePierced` callouts,
  mesh-bound `UnitViews.TryGetHudAnchor`, `Unit.Facing` & `DefenseModifier`
  arcs, `UnitBars` (`Ability.HasTargetMark`, `GameSettings.ShowCombatText`),
  and `DuelTopBar`.
- 2026-11-27 — `IkkiCombo` (`IkkiComboTimeSlowModifier`, index 12 on
  `Loadouts.Ikki`) follows Dota `ikki_g.lua` instead of WC3's cutscene duel:
  shares `Unit.IsComboAnchored` with `ZenitsuCombo`, pins Ikki while scaling
  others via `Unit.BaseTimeScale` × `Simulation.GlobalTimeScale`, ports
  `StopAfterCPDuration` / `NormalAlignToCP` /
  `SetVectorAttributeToVectorExpression`, and starts `ikki_g_red_overlay`
  directly (projected `ikki_g_red_wave` unsupported).

- 2026-11-27 — Masters and Command Seals (`Assets/Fbt/Core/Masters`) port 4
  Common Seals (`SealDelayedTeleport`, `SealShortTeleport`, `SealRecoveryBurst`,
  `SealProtection` + Empowered) and 4 Masters (`Loadouts.Kiritsugu`,
  `Loadouts.Rin`, `Loadouts.Ilyasviel`, `Loadouts.Len` + upgrades; Shiro out),
  routing via `Order.ForMaster` (`0x80` in `InputPacket`), separating
  `IlyasvielBlessingModifier` (`Unit.CombatLevelBonus`,
  `Simulation.BoostCombatLevel`) from `CombatBoostModifier`, keeping
  `RevokeModifier.BlocksMasterAbilities` false on Origin Bullet, porting 16
  Source 2 particle operators + stock VPK models, and matching bodygroups
  (`Bodygroups`, `VmdlModel.StripMeshSuffix`, `VmdlModel.BodygroupNodes`
  stripping FBX `Renderer` curves, frame-0 poses for `VfxModelDrawer`).

- 2026-11-28 — Rounds, Economy, Holy Grail & Relics (`Assets/Fbt/Core/Match`,
  `RoundState`, `Ability.IsLocked` from `round_system.lua`, `holy_grail.lua`,
  `hero_relics`, `holy_grail_anti_stun`, `zelretch_sword` / `item_zelretch_sword`)
  serialize behind a 1-byte enabled flag, use 6+6 inventory/stash slots without
  a backpack, route items via 60 Hz `OrderKind.UseItem` and shop/Grail via
  reliable `MatchActionBroadcast`, sync `MapSky.PresetForRound`, and port
  `CreateSpiralSphere` + `particles/items2_fx/refresher.vpcf`.

- 2026-11-28 — Base Shop & Kiritsugu Black Market
  (`Assets/Fbt/Core/Match/SimulationItems.cs`, `BlackMarketState`,
  `BlackMarketState.cs`, `Strashilka.cs`, PvZ `BlackMarketPanel`,
  `BlackMarketPanel.cs`) port 9 items (`ItemId.PigBrick`,
  `ItemId.PigBrickPoint`, `ItemId.GuardCharm`, `ItemId.VanishStep`,
  `ItemId.TohsakaTokiomi`, `ItemId.Bat`, `ItemId.Kawarimi`,
  `ItemId.WardObserver` 2 HP, `ItemId.WardSentry` 1 HP with 200 u
  `UnitKind.Ward` `Order.AttackUnit` melee kills), 30 s auction + 4 exclusives
  (`ItemId.FatePig`, `ItemId.DanteClock`, `ItemId.BlackMarketGuard`,
  `ItemId.Strashilka` + `bashenan_hei`), 10 Source 2 item particle operators
  (`Assets/Fbt/Vfx/SnapshotFunctions.cs`, `Assets/Fbt/Vfx/OperatorsControlPoint.cs`), and `Simulation.ApplyMagicalDamage`
  pre-resistance `ReactionCharmModifier` + `IkkiW`/`IkkiEE`/`IkkiT`/`IkkiFF`
  magical-damage sync (`IkkiQ` Pure).
- 2026-11-28 — Projectile visuals (`UnitViews`, `AbilityVisual`,
  `Fbt/ParticleSpritecard`) match sim speed, steer over Fuyuki slopes via
  5-point median `MapNavGrid.GroundHeight`, use 16× anisotropic samplers, and
  set 3D screen-aligned orientation on
  `Assets/Art/Vfx/Resources/vfx/particles/main/masters/rin/rin_f/rin_projectile_self.vpcf.txt`
  (`RenderSprites`) &
  `Assets/Art/Vfx/Resources/vfx/particles/main/masters/rin/rin_f/rin_projectile_glow.vpcf.txt`
  (`RenderTrails`; `shortcut:` preserve across `VfxImporter` runs).
- 2026-11-28 — Clean Fuyuki heightmap (`FuyukiNavBaker`): drop per-vertex max
  height stamping on overhangs and add a 1-cell trench bridge across 32u seams.
- 2026-11-28 — Clean Fuyuki districts (`FuyukiGroundBaker`,
  `Assets/Art/Maps/Fuyuki/Meshes/River_meshes.asset`, `Relief_meshes.asset`,
  `Assets/Art/Maps/Fuyuki/Meshes/FuyukiNWTerraces_meshes.asset`,
  `FuyukiNWTerracesBuilder`, `FuyukiChurchRedesignBuilder`,
  `FuyukiSouthRiverBuilder`, `FuyukiGroundBaker.StyleConcrete`,
  `FuyukiGroundBaker.StyleGothic`,
  `Assets/Art/Maps/Fuyuki/Materials/fuyuki_tomb_granite.mat`,
  `Assets/Art/Maps/Fuyuki/Prefabs/Layers/OutskirtsPort.prefab`):
  - Clear `jp_stone_bridge` boulders, strip broken NW `walls_0` / `kerbs_1` /
    `relief_45` / `steps_0`, and retain NW/SE stone terraces and granite tombs.
  - Widen the South Mion canal from 4 m to 13 m with maritime boundary buoys.
- 2026-11-29 — Port `fate-standalone` HUD chrome & MainMenu (`HudChrome.cs`
  `ChamferFrame` / `GradientBar` / `SealPipsView`, `HudMinimap` /
  `HudMinimap.cs`, `DuelTopBar.cs`, `HeroPanel.cs`, `MatchMenu`):
  - Procedural octagonal frames, glossy vitals + 250/1000-HP ticks, segmented
    seal pips, and Arena/UBW/AOTK minimap switcher (LMB pan / RMB move).
  - 3-column dock (Master strip, Hero stats + 42×42 radial buff sweeps + Combo
    medallion, Grail/Market + 3×2 inventory + Shop flyouts) and Servant/Master
    pick cards keeping all `fbt_unity` systems. `shortcut:` 2D
    `HeroVisual.PortraitTexture` instead of 3D RenderTexture; chat omitted.
- 2026-11-29 — MOBA cursors, silhouette hover highlight & ground clicks:
  - **Cursor**: 32×32 hardware OS cursors (`GameCursor`, `CursorMode.Auto`)
    with 6 states and zero lag, replacing UI `aimReticle`.
  - **Hover**: MSAA/`GameSettings.RenderScale`-safe R8 outline in
    `HoverOutlineRenderFeature` (`Assets/Fbt/View/HoverOutline.shader` sampling
    depth instead of `activeDepthTexture`, on `Assets/Settings/PC_Renderer.asset`
    & `Assets/Settings/Mobile_Renderer.asset`) + 3D capsule picking
    (`UnitViews.TryGetPickCapsule`, `PlayerInput.RayIntersectsVerticalCapsule`,
    0.58 m radius) replacing 60 px PickRadius. (Rejected: inverted hull, `_BaseColor`.)
  - **Ground clicks**: terrain-projected arrows + ripple (`GameHud.ShowGroundClick`,
    `Assets/Fbt/View/GameHud.Overlays.cs` / `GameHud.Overlays.cs`, `WorldScale.ToWorld`).
- 2026-11-29 — Fuyuki, URP & Core/View perf overhaul (`FuyukiMapOptimizer`,
  `Assets/Fbt/View/Map/Shaders/FbtMapCommon.hlsl`,
  `Assets/Fbt/View/Map/Shaders/FuyukiBuilding.shader`,
  `Assets/Fbt/View/Map/Shaders/Tinted.shader`,
  `Assets/Fbt/View/Map/Shaders/FuyukiGround.shader`, `MapWorld`, `MapSky`,
  `Assets/Settings/PC_RPAsset.asset`, `Simulation.IssueMove`):
  - **URP**: fix SV_POSITION screen UVs + SRP Batcher CBUFFERs across 12 map
    shaders + Early-Z in `Assets/Fbt/View/Map/Shaders/Tinted.shader`, half-res
    depth SSAO (dropping `m_RequireOpaqueTexture`), and 2 shadow cascades.
  - **Map**: merge building submeshes into vertex palettes (`_MapNightShare`),
    chunk `poles_and_wires` & trees (`MeshRenderer` `4,757 -> 732`, draws
    `3,612 -> 1,338`), OBB + Bayer dither `MaterialPropertyBlock` occluders,
    and `MapNavGrid.ZoneArena` night light culling. (Keep readable `.asset`
    meshes and RGBA `tex_066.png`.)
  - **Core/VFX**: O(1) `IkkiD.Of` / `IkkiT.Of` / `IkkiFF.Of` / `IkkiR.Of` /
    `AbilityVisual.BoostOf`, `Simulation.IssueMove` & `MapNavGrid.TraceSegment`
    fast-paths, scissored hover blit, `>= 96` `VfxPlayer` worker threshold, and
    pooled `ParticleBuffer` columns.
- 2026-11-29 — Native WC3 classic SD `.mdx` runtime + importer (`Assets/Fbt/Vfx/Wc3`:
  `MdxDefinition`, `MdxInstance`, `MdxParser`, `MdxInstance.EndCap`, `Wc3Vertex`,
  `Wc3MdxTests`) and `Wc3MdxImporter` (`Wc3CascReader` on `war3.w3mod`,
  `Wc3BlpDecoder` → `Assets/Art/VfxWc3/Resources/wc3`, `Assets/Art/VfxWc3/wc3_coverage.txt`):
  - **Runtime**: sequence-scoped keyframes, billboarded pivots, birth/stand/death,
    and 3-segment particle/ribbon emitters in `VfxPlayer`'s `GraphicsBuffer` via
    `Assets/Fbt/View/Vfx/Wc3Mdx.shader` (`VfxPlayer.Wc3UnitScale` `0.65f`, zero
    `GameObject`/`Mesh` allocs; rejected offline Shuriken prefabs).
  - **Ikki F**: `supershinythingy.mdx` (`bone_016`/`bone_010`), burst (`bbb.mdx`,
    `tx_white2.mdx`, `ldqs_tx.mdx` `Effect.Stop` at 0.4 s for 2.0 s Death
    flipbook), `CombatBoostModifier.RefreshDuration` palm `avengermissile.mdx`
    (`bone_025`/`bone_016`) + 0.20 s `"walk"` `UnitViews.SpawnIkkiAfterimage`
    clones (rejected smeared `ikki_shura_afterimage.vpcf`), and blink
    `white-qiquan.mdx`.
- 2026-11-29 — Ikki blade ribbon (`Wc3RibbonTrail`, `VfxPlayer.BladeRibbon`,
  `UnitViews.ShowIkkiSwordRibbon`): `htyh2222.mdx` `bone_weapon` RIBB
  (`MdxFilterMode.Additive`, `attach_sword`..`attach_sword1` on swing clips
  `spell_channel_two`, `spell_channel_three`, `new_3`, `0.25 s` lifespan).
- 2026-11-29 — Unified presentation time scaling (`ViewClock`,
  `VfxPlayer.UnitClockResolver`, `Effect.BindClock`, `SceneModelObject` /
  `SceneModelObject.UnitTimeScale`, `UnitViews.PlayOut`,
  `ViewClock.ScaledCrossFade`, `ViewClock.ApplyBulletTimeAudio`,
  `ViewClock.GlobalTimeScale`):
  - Bind `.vpcf`/`.mdx` effects, `Entry.ActionRemaining` /
    `MasterLoadoutView.KiritsuguHideRemaining`, `AnimationState.speed` (dividing out
    `Unit.TimeScale` + `Unit.ResourceGainMultiplier`), 1500 Hz `"Audio"`
    low-pass, 60 Hz shake, `MapSky`, and `_FbtMapTime` to sim clocks.
  - Keep `FollowCamera` viewer controls on `Time.unscaledDeltaTime`. (Rejected:
    raw `AudioSource.pitch = scale` growl.)
- 2026-11-29 — Overhead health bars & MOBA-fighting match systems:
  - **HP bars (`UnitBars`, `Assets/Fbt/View/Resources/Hud/GameHud.uss`)**:
    `left`/`top` + USS `-50% -100%` centering instead of inline `translate`.
  - **Lobby, Draft, Pause & Reconnect (`Assets/Fbt/Net/GameNet.Lobby.cs`,
    `Assets/Fbt/View/MatchMenu.Lobby.cs`)**: `GameNet.StartQuickPlay` beside
    `LobbyPhase.PreMatch`, 30 s `LobbyPhase.DraftHero` (`hero_pick.lua`), and
    45 s `LobbyPhase.DraftMaster`; `Guid` `ClientHelloBroadcast.ClientToken`
    reconnect, auto `Simulation.Paused` (`ActionBinding.PauseMatch` F9), and
    `Simulation.Rematch` / `GameNet.RequestReturnToDraft` (`SnapshotBroadcast.MatchEpoch`).
  - **Buy-Time, Scoreboard & Kill Feed**: 5 s `RoundState.InBuyPhase`
    (`RoundState.DefaultBuyTime`, `RoundState.BaseShopRadius`, default `0` in
    `Simulation.StartMatch`, `RoundEndReason`, `SimEventKind.HeroKilled`) and
    fog-safe `ScoreboardPanel` (`ActionBinding.Scoreboard`, `Key.Backquote`).
  - **Sight, Fog & Status FX**: tall-wall `MapNavGrid.NavSightBlocked`
    (`MapSurfaceRole.IsOccluder`), DDA `MapNavGrid.HasLineOfSight`
    (`MapNavGrid.CliffSightHeight` `118`u, `closeMelee`, `MapNavGrid.NavTree`,
    wards, `RoundState.ZoneCenter`), `TextureFormat.R8` `FogOfWarView`
    (`MapNavGrid.StampSightMask`, `MapNavGrid.StampCircleMask`,
    `Simulation.HasTeamSight`, `Effect.Hidden`) in `Assets/Fbt/View/HoverOutline.shader`
    Pass 3 + `#if defined(_SURFACE_TYPE_TRANSPARENT)` water in
    `Assets/Fbt/View/Map/Shaders/FbtMapCommon.hlsl`, and Pass 2
    `Assets/Fbt/View/UnitViews.StatusFx.cs` (`Unit.LastDamagedTick`).
  - **Smart Dummy, Hitboxes & IL2CPP**: F10 `TrainingDummyState`
    (`Simulation.Dummy`, `DummyDefenseMode.Block`/`DummyDefenseMode.Parry`),
    `GameNet.ShowHitboxes`, and x64 IL2CPP Release build
    (`ProjectSettings/EditorBuildSettings.asset`,
    `ProjectSettings/ProjectSettings.asset`, `Assets/link.xml` preserving
    `ScriptableRenderer.rendererFeatures`).
- 2026-11-29 — Terrain interaction for Zenitsu lightning dashes and Len cat dash
  (`Assets/Fbt/Core/SimulationDash.cs`, `Assets/Fbt/Core/Heroes/ZenitsuE.cs`,
  `Assets/Fbt/Core/Masters/MasterLen.cs`, `Assets/Fbt/Core/Modifier.cs`):
  - `ZenitsuChargedDash`, `ZenitsuF`, and `ZenitsuComboDash` pass through obstacles during
    flight, then settle via `MapNavGrid.NearestFree` at dash end (or `ZenitsuE` interrupt).
  - `LenCatDash` and `IkkiBookDash` (`IkkiBookDash.Q`, `IkkiBookDash.W`) slide along walls for
    their full duration by shifting `DashState.Destination` (and `LenCatDash.Trap2Position` /
    `LenCatDash.Trap3Position` + `LenJuggleModifier` for Len) along the deflected path.
- 2026-11-29 — World LMB unit selection & read-only foreign unit inspection (`PlayerInput`,
  `HeroPanel`, `GameHud`, `UnitViews`, `DuelTopBar`):
  - Decouple world LMB picking from `GameNet.CanPreview` and
    `PlayerInput.ControllingMaster`: click own hero/master to switch control
    (`PlayerInput.SetControllingMaster`), or any other unit to inspect it
    (`PlayerInput.InspectedUnitId`) without losing hero/master control.
  - Keep `HeroPanel` inspection open across fog/invisibility/death while freezing last-seen
    HP/stats/items and hiding live buffs, resources, and enemy cooldowns outside preview.
- 2026-11-29 — Hero melee auto-attack (`Unit.AttackSwingRemaining`, `Unit.LastAttackTick`,
  `Simulation.HeroAttackInterval` 1.5 s, `Simulation.HeroAttackPoint` 0.35 s, `200` u
  range, `Unit.Agility` damage, `PlayerInput`, `UnitViews`):
  - Extend `Order.AttackUnit` / `Unit.AttackWardId` to enemy heroes, active masters, and
    decoys alongside wards via RMB or `Order.AttackMove` (after `CombatBoostModifier`
    blink), breaking stealth on swing start and cancelling windup cleanly on move/cast,
    with no idle auto-acquire.
- 2026-11-29 — Fog of war, HUD & snapshot performance pass (`MapNavGrid.StampSightMask`,
  `FogOfWarView`, `HudMinimap`, `GameHud`, `UnitBars`, `HudModifiers.Collect`,
  `ClientPrediction`, `RemoteInterpolation`, `SnapshotChunks.Split`,
  `MdxInstance.SetTransformDeferred`, `Assets/Fbt/View/Resources/SelectionRing.shader`):
  - Cache cell-center heights in `MapNavGrid` and skip unoccluded quadrant rays via AABB
    prepass in `MapNavGrid.StampSightMask`; gate `FogOfWarView` 30 Hz stamps on quantized
    vision-input signatures and bound clearing/smoothing to shrinking dirty rectangles.
  - Gate `HudMinimap` fog uploads on `FogOfWarView.TextureVersion` (`FogOfWarView.SampleMinimapRect`),
    hash `HudMinimap` and `GameHud` `Painter2D` overlays before marking dirty, skip unhovered
    tooltip string builds in `HudModifiers.Collect`, reuse stream readers and in-place
    `Modifier` instances during snapshot reads, and keep `Assets/Fbt/View/Resources/SelectionRing.shader`
    SRP-Batcher compatible via cached shared materials. (Rejected: adding DepthOnly passes
    to Fuyuki opaque map shaders while URP Depth Priming is disabled, which would double
    opaque draw calls instead of using hardware depth copy.)
- 2026-11-30 — Fuyuki Southern Mion River, SW Miyama / School Campus & Ryuudou Temple Precinct
  overhaul (`FuyukiSouthRiverBuilder`, `FuyukiSWParkBuilder`, `FuyukiRyuudouBuilder`,
  `FuyukiStairsBuilder.Flights`, `FuyukiGroundBaker`,
  `Assets/Art/Maps/Fuyuki/Meshes/FuyukiSouthRiver_meshes.asset`,
  `Assets/Art/Maps/Fuyuki/Meshes/FuyukiSWPark_meshes.asset`,
  `Assets/Art/Maps/Fuyuki/Meshes/FuyukiRyuudou_meshes.asset`,
  `Assets/Art/Maps/Fuyuki/Materials/fuyuki_school_court.mat`,
  `Assets/Art/Maps/Fuyuki/Prefabs/Layers/OutskirtsPort.prefab`, `MapNavigationTests`):
  - **Southern Mion River**: add a walkable triple-arch pedestrian stone footbridge across
    the canal, North-Canal wrought-iron railings and plinth streetlamps with `_EMISSION`
    globes, cedar benches, textured botanical planters, depth gauges, unified `2.56 m`
    tower promenades (`FuyukiGroundBaker.StyleConcrete`, `FuyukiGroundBaker.StyleBricks`),
    unobstructed south outflow, and a `Z = -16 m` maritime buoy boom line.
  - **SW Miyama & Homurahara School**: splice the jagged NW road corner into a smooth `135°`
    curb, straighten the south curb, raise the SW bench pocket park flush to `2.83 m`,
    connect missing overhead utility wires, wrap the School & Konbini/Zakkyo slopes in
    mitered retaining walls and wrought-iron fences with a continuous `3.84 m` rear
    promenade + carved staircase 13 (`FuyukiStairsBuilder.Flights`), straighten rear
    staircase 10, and build a walled `3.84 m` terracotta School Athletic Court.
  - **Ryuudou Temple Precinct**: patch `0.32 m` grid holes safely without discarding
    baselines, normalize hills into two-tier `2.56 / 5.12 / 7.68 m` stone bastions, replace
    broken walls/decals/cauldrons with enclosed East (`4.48 m`) and North (`3.52 m`)
    two-tier staircases (staircases 14a/14b & 15a/15b with flat monolithic `5.12 m` granite
    mid-landings), grounded Main Hall *kidan* plinth & granite steps, *ishidatami* *sando*
    paths on `FuyukiGroundBaker.StyleGothic`, *tsuijibei* plastered tiled walls, *kitamon*
    gate, *chozuya*, *shoro* bell tower, *saisenbako*, *ema* rack, 14 `_EMISSION` *ishi-doro*
    lanterns, and enclosed staircase 16 connecting the North Exit forecourt to Emiya
    Residence and the `5.12 m` NW Mansion terrace.
  - **Ryuudou South Exit, Forecourt & SW Sakura Castle Alleys**: add matching South Gate
    (*minamimon*), South *sando* flagstones, and enclosed two-tier South staircases
    17a/17b (`FuyukiStairsBuilder.Flights`, relocating *chozuya* and courtyard sakuras);
    pave the `2.56 m` South Forecourt Plaza and School-West connector to staircase 13 with
    rotated cedar benches, *ishi-doro* lanterns, and a sheltered sakura nook; thin the
    dense SW grove into 24 curated sakura/green trees framing 4 dirt-and-pebble woodland
    trails (`FuyukiGroundBaker`, `FuyukiRyuudouBuilder`) to the Einzbern Castle road
    threshold with granite bollards.
- 2026-11-30 — Map-wide clutter removal, Emiya Residence rebuild, Ryuudou West enclosure,
  Castle Approach road, and URP Forward+ night lighting overhaul (`FuyukiEmiyaBuilder`,
  `FuyukiCastleRoadBuilder`, `FuyukiWorldPolishBuilder`, `FuyukiRyuudouBuilder`,
  `FuyukiNWTerracesBuilder`, `FuyukiGroundBaker`, `MapNavigationTests`):
  - **Legacy Clutter Cleanup**: disable legacy Dota logs, rock clusters, camp debris, and
    wild foliage prefixes (`ArenaBase.prefab`) via `FuyukiWorldPolishBuilder.RebuildAll`,
    keeping roads, water, blossom petals (`m_petals_plumblossom_*`), and curated district greenery.
  - **Emiya Residence Rebuild (`Assets/Art/Maps/Fuyuki/Meshes/FuyukiEmiyaMeshes.asset`)**:
    disable tilted `o_jp_emiya` (`CityDress.prefab`), extend the `5.12 m` NW plateau and
    `FuyukiGroundBaker.StyleWhite` courtyard paving (`FuyukiNWTerracesBuilder`, `FuyukiGroundBaker`),
    and build an East-facing compound enclosed by *tsuijibei* walls with an East Nagayamon
    gatehouse, South Garden gate aligned to staircase 16, L-shaped *Omo-ya* with *engawa*
    and night-glowing *shoji*, North *Kura* storehouse, courtyard stones/*tsukubai*/lanterns,
    3 courtyard/gate night lights (`StreetLamps.prefab`), and curated framing trees (`Trees.prefab`).
  - **Ryuudou West Perimeter & Castle Approach Road**: extend Ryuudou `7.68 m` retaining walls,
    rear granite deck, and *tsuijibei* walls west to `X = -94.36 m` while disabling overlapping
    `OutskirtsPort.prefab` trees; trim rough `outskirts_roads` on the SW castle slope, conform
    `outskirts_ground` (`-0.22 m` clearance under `2.60 m` skirts), and build a `3.40 m`
    cambered `fuyuki_gothic_stone.mat` causeway (`Assets/Art/Maps/Fuyuki/Meshes/FuyukiCastleRoadMeshes.asset`)
    with 6 pairs of stone lanterns and 3 near-arena road night lights.
  - **Night Lighting Calibration (`FuyukiMap.prefab`)**: enable `_EMISSION` and
    `MaterialGlobalIlluminationFlags.RealtimeEmissive` on `fuyuki_lantern_glow.mat` and
    `lit_124.mat` and register both in `MapSky` night glow entries, add `o_light_pole_*`
    head glow (`Assets/Art/Maps/Fuyuki/Meshes/FuyukiStreetLampGlow.asset`) and the cloned SW
    utility-pole light, boost dim street/river/district `MapNightLight` ranges and intensities
    against URP inverse-square falloff, and prune overlapping micro-porch lights to keep
    active lights safely under URP Forward+'s `256`-light cap (`<= 248` active).
- 2026-11-30 — Ground decal shader, North Central Park & Bridges overhaul, and NE Shinto /
  Industrial Port Approach rebuild (`FuyukiDecal.shader`, `FuyukiImporter.Assets.cs`,
  `FuyukiWorldPolishBuilder`, `FuyukiNorthParkBuilder`, `FuyukiNortheastBuilder`,
  `FuyukiSouthRiverBuilder`, `FuyukiDistrictUtils.BuildBench`, `FuyukiStairsBuilder.Flights`,
  `FuyukiGroundBaker`, `MapNavigationTests`):
  - **Transparent Ground Decals (`Assets/Fbt/View/Map/Shaders/FuyukiDecal.shader`)**: replace
    URP Lit premultiplied specular blending across the 11 overlay ground materials and
    configure `lit_118.mat` without specular preservation so ground petals and puddles no
    longer render milky quads in scene fog or ignore `FogOfWarView`; update
    `Assets/Fbt/Tools/Editor/Map/FuyukiImporter.Assets.cs` to preserve the rule on re-import.
  - **North Central Park & River Mouth Bridges (`Assets/Art/Maps/Fuyuki/Meshes/FuyukiNorthPark_meshes.asset`,
    `Assets/Art/Maps/Fuyuki/Meshes/FuyukiNorthBridges_meshes.asset`)**: trim unused North Park
    & East bank `jp_river_banks` steps, disable standalone `o_jp_house_33`, strip all 4 legacy
    mini-benches from o_jp_fountain_0 across submeshes, level the `2.56 m` plateau with
    bayfront/east granite retaining walls and balustrades, add staircases 20 and 21,
    fountain flowerbeds, NW pergola, waterfront tea pavilion, rotated `1.48 m` cedar benches
    (`FuyukiDistrictUtils.BuildBench`), `FuyukiGroundBaker` formal alleys, and 18 park/bridge
    night lights; rebuild the broken pipe bridge with clipped railings and a solid arched
    deck/soffit, strip 4 legacy mini-bridge obstructions and 6 coplanar grey deck triangles
    from OutskirtsPort_m554 plus Red Bridge abutment backing slabs (`FuyukiSouthRiverBuilder`)
    so the coastal road bridge frames the continuous single-line asphalt road flush at
    `Y = 0.410 m`, and relocate bayfront trees cleanly onto lawn borders.
  - **NE Shinto Terraces, Industrial Port Corner & Crane Fix (`Assets/Art/Maps/Fuyuki/Meshes/FuyukiNortheast_meshes.asset`)**:
    duplicate and inset submesh 35 (`y <= 12.17 m`, `z >= 79.46 m`) on OutskirtsPort_m554 to
    eliminate Port Gantry Crane z-fighting; trim legacy corner/wall/kerb/loop stair stubs,
    enclose East Canal / Shinto / NE Fountain / chamfered houses terraces in masonry walls with
    staircases 4, 5, 18, 19, and 22 (`FuyukiStairsBuilder.Flights`), and build a walled `2.56 m`
    industrial port logistics apron (hazard curb, safety rail, 3 containers, dispatch kiosk,
    floodlight masts, and 4 night lights).
- 2026-11-30 — Core combat & economy systems (`OrderKind.Stop`, `Unit.BufferedOrders`,
  `Simulation.FindClearSpace`, `Simulation.CanAffect`, `TimeChannel`, `Simulation.SellItem`,
  `Simulation.DiscardItem`, `CombatSystemsTests`):
  - **Stop order**: `OrderKind.Stop` (`Simulation.IssueStop`, `ActionBinding.Stop` bound to S
    in `GameSettings` / `PlayerInput`) halts movement, cancels melee swing windups, clears
    buffered orders, and cancels cancel-mode / Len-cancelable casts and cancelable dashes
    without cancelling block-mode casts (matching Lua CustomCast.FilterOrder).
  - **Unified 2-slot order buffer**: replace ad-hoc buffers in `IkkiT`, `IkkiFF`, and `ZenitsuD`
    with `Unit.BufferedOrders` (FIFO max 2, serialized in snapshots, counted by
    `Simulation.QueuedCountForSlot`, cleared on Stop/stun/death/cast-cancel, bypassed by
    cast-intercepting abilities, `IkkiR` toggle, master busy-bypass abilities, and hard order
    blocks).
  - **Hull separation**: `Simulation.FindClearSpace` / `Simulation.HasUnitCollision` settle
    dash ends, knockback ends, blinks, and teleports out of solid `UnitKind.Hero` /
    `UnitKind.Master` hulls while leaving unoccupied spots untouched; walking resolves hull
    overlap smoothly during movement without drifting idle spawns.
  - **TargetingPolicy & per-channel clocks**: unify `Simulation.CanAffect` across
    `Simulation.ApplyDamage`, `Simulation.ApplyMagicalDamage`, `Simulation.ApplyModifier`, and
    `Simulation.ApplyKnockback` (defaulting low-level authority calls to `isDirect: true` while
    `Simulation.CanHitEnemy` / AoE checks enforce `isDirect: false`), and add `TimeChannel`
    (`TimeChannel.Cast`, `TimeChannel.Dash`, `TimeChannel.Cooldown`, `TimeChannel.Projectile`,
    `TimeChannel.Animation`) multipliers on `Unit` with 1-byte snapshot masks and `UnitViews`
    animation scaling.
  - **Item refund & discard**: read KV ItemSellable (0) and ItemDroppable into `ItemCatalog`
    (`ItemCatalog.IsSellable`, `ItemCatalog.IsDroppable`); grant a
    `RoundState.SellGraceDuration` (`10 s`) 100% refund window on unused Base Shop purchases
    (`Simulation.SellItem`, `MatchActionKind.SellItem`), and allow `Simulation.DiscardItem`
    (`MatchActionKind.DiscardItem`, Shift+RMB / drag-to-shop in `HeroPanel`) to free droppable
    slots while protecting soulbound items.
- 2026-11-30 — Item UX, stun interaction & shop consolidation (`SimulationItems.cs`,
  `SimulationItems.Deployables.cs`, `SimulationMatch.cs`, `VanishStepModifier`, `IkkiR`,
  `RoundState`):
  - **Pre-cast item turn**: non-immediate targeted items (`!ItemCatalog.IsImmediate`) store a
    snapshotted `Unit.PendingItemSlot` and turn toward the target (`Simulation.ItemCastTurnToleranceCos`,
    `0.98f` ≈ 11.5°) before spending charges, starting cooldowns, or breaking invisibility;
    move/stop/cast/attack/stun cancel the turn cleanly.
  - **VanishStep stun cancel**: `VanishStepModifier` ends immediately without blink or hide if
    stunned during its `0.5 s` fade delay (`AntiStunModifier` still prevents the stun).
  - **Partial stack merging**: `Simulation.SwapItemSlots` and
    `Simulation.TransferStashToInventory` combine matching partial consumable stacks up to
    `ItemCatalog.MaxStackCharges` while preserving full-stack swaps/refund grace and max
    cooldown.
  - **Spellbooks usable while stunned & Base-shop Relics**: `Ability.CanUseWhileStunned` lets
    `IkkiR` open/close during stun (book dashes stay blocked), and hero relics are purchased
    at `Simulation.IsInBaseShop` after removing the separate Secret Shop zone (`MapMetadata`,
    `HudMinimap`, `GameHud`).
- 2026-11-30 — Hero balance & visibility updates (`IkkiBookDash`, `IkkiFF`, `IkkiQ`, `IkkiW`,
  `ZenitsuCombo`, `FogOfWarView`, `UnitViews`):
  - **Ikki R-E target tracking (`DashState.TargetUnitId`, `DashState.TargetStopDistance`)**:
    validate target cast range at `Simulation.SeenPosition` and close the book / reset `IkkiQ`
    cooldown on cast, then home onto the target's live position during the `800`-unit dash,
    stopping `64` units before contact (`2` × `Simulation.HullRadius` + `IkkiBookDash.StopMargin`)
    and cancelling tracking on target death, `Unit.IsHiddenByItem`, `Unit.IsComboProtected`,
    distance limit, or parry/deflect. (Rejected: fixed-point dash toward cast-time
    `Simulation.SeenPosition` without live tracking.)
  - **Ikki F-F LVL 3 & damage rebalance (`IkkiFF`)**: raise base `IkkiFF.CombatLevel` to LVL 3
    (still omitting `CombatBoostModifier`'s `+1` LVL bonus while retaining
    `Simulation.BoostCombatLevel` / `Unit.CombatLevelBonus`) and rebalance strike damage to
    `10 × AGI + 35%` missing HP (from LVL 1, `5 × AGI + 100%` missing HP). (Rejected: applying
    F's `+1` LVL bonus to F-F.)
  - **Ikki Q/W stun durations (`IkkiQ`, `IkkiW`)**: halve stuns to `0.625 s` on `IkkiQ`
    (`stun_duration`, down from `1.25 s`) and `0.5 s` on `IkkiW` (`hit_stun_duration`, down from
    `1 s`).
  - **Zenitsu G enemy fog reveal (`Ability.GrantsEnemyFogVisionActive`,
    `Unit.GrantsEnemyFogVision`, `Simulation.HasTeamEnemyFogVision`)**: from
    `ThunderComboStage.Overcharge` through combo end, reveal living non-invisible (or
    `Simulation.HasTrueSight`-revealed) enemy units excluding `UnitKind.Ward` and inactive
    masters through `Simulation.IsVisibleToTeam`, stamp unobstructed `320`-unit circles in
    `FogOfWarView` (`MapNavGrid.StampCircleMask`), and always draw own combo arena lightning
    strikes in `UnitViews` even over fogged terrain. (Rejected: revealing wards, parked/downed
    masters, or unrevealed invisible enemies; hiding own lightning strikes in fog.)
- 2026-11-30 — Exact analytical DDA `MapNavGrid.TraceSegment`, guaranteed-walkable
  `NavPathfinder` smoothing & `Simulation` move/hull recovery (`MapNavGrid`,
  `NavPathfinder`, `Simulation`, `SimulationOrders.cs`, `MapNavigationTests`,
  `CombatSystemsTests`):
  - Replace `16`-unit discrete step sampling in `MapNavGrid.TraceSegment` (which tunneled
    past `MapNavGrid.WallMargin` convex corner circles and disagreed with per-tick
    movement) with exact 2D grid DDA + analytical slab/corner-circle clipping and a buffered
    path-smoothing query, keeping `MapNavGrid.ClampPointInCell` strictly inside open cell
    borders.
  - Preserve start and goal cell centers during `NavPathfinder` collinear collapsing and
    smoothing, raise the A* search node cap to `65536` (`> 24352` Fuyuki arena cells), and
    replace destructive mid-path waypoint skipping in `Simulation` with automatic repathing,
    best-axis plus angled corner sliding, and tangent sliding around stationary solid hulls
    while stopping cleanly when clicking directly onto an occupied hull. (Rejected: shrinking
    `MapNavGrid.WallMargin` or increasing discrete ray sample counts.)
- 2026-11-30 — Vespa Crabro hero port (`Loadouts.Vespa`, `Vespa.cs`, `VespaET.cs`,
  `UnitViews.Vespa.cs`, `AbilityVisuals.Vespa.cs`, `VmdlModel.cs`):
  - **Agility-scaled magical damage & Tremor lifecycle**: scale all Vespa skill damages from
    AGI (`70`) as magical damage (`Simulation.ApplyMagicalDamage`, mitigated by target
    `Unit.MagicResistance`), cap `TremorModifier` at `10` stacks with `9` s refreshed
    duration, and consume stacks on `VespaD.TriggerTremorBurst` (`0.2` s stun/stack, max `2` s).
    (Rejected: fixed flat damages, unconsumed infinite stacks.)
  - **Q2 opposite direction, E reset scope, E2 prep & T miss behavior**: `VespaQRecast` is
    instant and dashes along `-VespaQ.SavedDirection` ignoring cursor aim while Q1's `6` s
    cooldown ticks from Q1; `VespaE.ResetCooldown` triggers on `VespaQ`, `VespaQRecast`,
    `VespaW`, and `VespaT` (not `VespaTReturn`); `VespaEStinger` uses a `0.5` s prep with LVL 2
    `DefenseModifier` before its LVL 3 piercing `600`-unit dash; `VespaT` vanishes on miss,
    impales on hit up to `5` s, and homes back harmlessly on expiry.
  - **VmdlModel secondary mesh fix & Unity-authored VFX boundary**: update `VmdlModel.Parse`
    so secondary `exclude_by_default = false` RenderMeshFile entries (`lancer_no_gb`) do not
    populate `VmdlModel.HiddenNodes` and strip Mesh_harpoon; import only models/clips/audio
    without `.vpcf` files (user authors VFX in Unity) and leave all HUD/UI files untouched for
    parallel UI work.
- 2026-12-01 — `VespaF` (**Lightning Fast**, `VespaF.cs`, `LightningFastModifier`):
  - `1.0` s unprotected castpoint holding static `lancer_combo_pose`, `20` s cooldown, `3` s
    non-dispellable `LightningFastModifier` overriding `MoveSpeedAbsolute = 1500` (immune to
    slows), `+1` stack per `400` traveled (max `5`), and proximity trigger (`≤ 100` with `≥ 3`
    stacks) consuming all stacks and ending the speed buff to chain 3–5 LVL 3 piercing dashes
    (`700` at `8400`, `DashTerrainMode.PassThroughAndSettle`, `1.5 × AGI` + `+1` Tremor each, consistent clockwise orbital offset sweeping
    in a star/circle around the target without missing, with a `0.1` s stand-and-turn pause between
    consecutive passes). Completing all 5 passes uninterrupted triggers a `2.5 × AGI` magical
    finisher + `VespaD.TriggerTremorBurst` and golden lightning strike VFX. Free to cast other
    skills during the `3` s sprint (visualized with hero afterimage clones instead of attached body
    aura/trail); flurry passes are full LVL 3 dashes (interruptible by stun or LVL 3+ clash).
- 2026-12-01 — Vespa tuning pass (`Vespa.cs`, `VespaET.cs`, `VespaF.cs`, `UnitViews.Vespa.cs`,
  `UnitViews.VespaHarpoon.cs`):
  - **T / T2 throw & return tuning**: raised `VespaT.ProjectileRange` `1000 → 1500` (1.5×),
    `VespaT.ProjectileSpeed` `2800 → 4200` (1.5×), and `VespaT.ReturnSpeed` `3000 → 6000` (2×), plus added
    golden-yellow recolored WC3 lightning projectile trail (`vespa_spear_lightning_yellow.mdx`) on
    the flying harpoon.
  - **W reliable poke**: `VespaW.Execute` no longer clears an in-flight `VespaW.PendingStrikeTargetId`,
    and `VespaW.OnDashFinish` flushes any still-pending strike before scheduling a new one, so
    rapid W casts never drop poke damage unless Vespa is stunned or dead.
  - **E2 shield transparency & stack consumption**: lowered `immunity_sphere_buff_red.vpcf`
    `m_ConstantColor` alpha (`255 → 95`) and `m_flOverbrightFactor` (`2.0 → 1.15`) so Vespa stays
    clearly readable inside the LVL 2 prep shield; moved `VespaE.ConsumeStacks` from
    `VespaEStinger.OnCastStart` to `VespaEStinger.Execute` (dash launch) so cancelling prep with
    Len preserves all 3 Yellow Harpoon stacks.
  - **HUD charge-restore indicator (`HeroPanel`)**: charge-based ability slots (`Ability.ChargeCooldown`)
    now render a clockwise sky-blue perimeter recharge ring inside `AbilityProgress` plus a top-right
    `.slot-charge-cd` countdown pill while recharging with charges remaining (hiding at full charges
    or `0` charges where the main radial cooldown takes over).
- 2026-12-01 — Full combat, netcode, nav, and view audit decisions (`SimulationDash.cs`, `SimEvent.cs`,
  `UnitViews.Events.cs`, `ZenitsuChargedDash.cs`, `MapNavGrid.cs`, `GameNet.Lobby.cs`, `NetPackets.cs`):
  - **Zenitsu + Master Len charge-cancel-refund is intentional**: cancelling Zenitsu's charged cast via
    Len's Provision (`Simulation.HasLenOrderCancel`) deliberately refunds gathered charge into
    `ZenitsuD.StoredCharge` with no cooldown (user-confirmed synergy; kept intact).
  - **Equal-LVL Clash vs Higher-LVL Pierce callouts (`SimEventKind.AttackClash` / `SimEventKind.DefensePierced`)**:
    equal-LVL moving-attack clashes cancel both attacks and emit `SimEventKind.AttackClash` ("КЛЭШ!", merged by
    `UnitBars`), whereas unequal-LVL outcomes emit `SimEventKind.DefensePierced` ("ПРОБИТИЕ!") on the losing
    dash/projectile instead of calling every `DashEnd.Collide` a clash.
  - **Clash-cancelled `Unit.IsDirectOnly` drop**: `ZenitsuChargedDash`, `ZenitsuComboDash`, `IkkiBookDash`, and
    `IkkiFF` drop `Unit.IsDirectOnly` when their dash is marked `DashEnd.Collide` so winning higher-LVL projectiles
    (such as LVL 6 `KiritsuguShot`) hit immediately during projectile resolution on the same tick rather than
    phasing through until dash completion.
  - **Zone/component confinement & cliff-safe settling**: `DashState` captures and serializes starting zone
    and component so `DashTerrainMode.PassThroughAndSettle` settles via `MapNavGrid.NearestFree` within the
    starting zone/component (preventing escapes from `MapNavGrid.ZoneArena` into `MapNavGrid.ZoneAotk` /
    `MapNavGrid.ZoneUbw` or pockets), and `Simulation.FindClearSpace` validates `MapNavGrid.TraceSegment` so
    hull separation never climbs cliffs.
  - **Netcode epoch & sequence hardening**: carry `LobbyStateBroadcast.MatchEpoch` and
    `MatchActionBroadcast.MatchEpoch`, carry `SnapshotBroadcast.Sequence` into `SnapshotAssembler.Add`, skip
    `ClientPrediction.Tick` and disconnect auto-pause for spectators (`ClientPrediction.OwnUnitId < 0`), start a
    fresh `Simulation` when a QuickPlay opponent joins, and clamp spoofed future `InputFrame.ViewTick` values in
    `ServerInputQueue` without wiping its monotonic watermark.
