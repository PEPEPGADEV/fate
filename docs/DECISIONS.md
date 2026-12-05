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
- 2026-12-01 — Windows Release Publisher & Delta Launcher (`ReleasePublisherWindow`,
  `Tools/Launcher/publish-release.ps1`, standalone .NET WinForms FbtLauncher in
  `Tools/Launcher/FbtLauncher.csproj`): publish a SHA-256 GitHub Release manifest so
  friends download only changed files on each update. (Full-zip re-downloads: slow
  iteration for friends-only playtesting.)

## Agent workflow and knowledge

- 2026-11-08 — The agent makes design decisions and edits the roadmap itself,
  asking only when unsure or when a choice is hard to undo. VFX design (step 5)
  needs agreement.
- 2026-11-08 (updated 2026-12-03) — Knowledge for future agent sessions lives in
  the repo, one place per fact: code and EditMode tests (`Fbt.Core.Tests`,
  `Fbt.View.Tests`), `docs/STATUS.md` (read explicitly at task start and kept ≤ 50
  lines — never `@`-inlined in `AGENTS.md`), `.agents/rules` (`*.md` files with
  `trigger: glob` frontmatter, also read explicitly before planning/subagents),
  `docs/ARCHITECTURE.md`, `docs/API_INDEX.md` (`ApiIndexGenerator` including
  `Ability`/`Modifier` extension hooks and `Simulation`/`HudChrome`/`PredictedEventFilter`
  facades), `docs/VFX_RUNTIME.md`, `docs/ABILITIES.md`, this file, and explicit
  `git status --short` checks. `/handoff` refreshes them; `DocsFreshnessTests`
  verifies backticked identifiers/paths, `docs/API_INDEX.md` freshness, expanded rule
  and `docs/STATUS.md` size caps, `.cs` line caps, and shared-`Fbt.Core` hero isolation.
  (Rejected: `@[docs/STATUS.md]` inside `AGENTS.md` — Antigravity's 24 KB per-rule cap
  truncated all rules below line 9 once `STATUS.md` grew, and inline changelogs primed
  agents to copy ad-hoc `*Seq`/partial workarounds; rejected: agent auto-memory, vector
  RAG, or raw chat history.)
- 2026-12-02 — Split EditMode tests into `Fbt.Core.Tests` (pure Core/Vfx/Nav/KV
  simulation) and `Fbt.View.Tests` (View/Tools/HUD/FBX/`DocsFreshnessTests`)
  using direct assembly references instead of `AppDomain` string reflection, and
  restrict new tests to **critical logic only**: netcode/snapshot round-trips,
  prediction/reconciliation, core combat/tick-order invariants, `MapNavGrid`/FoW
  geometry, and complex multi-phase Core mechanics prone to silent regressions.
  Run only affected fixtures + `DocsFreshnessTests` at completion/`/handoff`
  (full `Fbt.Core.Tests` only when shared Core/netcode plumbing changes); cache
  shared `.vpcf.txt`, FBX, and `fuyuki.nav` (`Assets/Data/Resources/Maps/fuyuki.nav.bytes`)
  assets in `[OneTimeSetUp]`. (Single monolithic test assembly: slow re-imports
  and repeated asset loads per test. Testing every mechanic/presentation detail +
  running all 864 tests on every task: high overhead for visuals/feel the user
  checks directly in Play Mode.)

## Core simulation & combat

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
- 2026-11-08 — Recasts are a second loadout ability cast through
  `Ability.ActiveForm`, keeping cooldowns per ability and orders as slot
  indexes. (Swapping slot instances: would require snapshot swap state.)
- 2026-11-08 — Invisible enemies (`InvisibleModifier`) are not drawn for
  opponents while allies see them via runtime translucency
  (`Assets/Fbt/View/Resources/HeroTranslucent.shader` + `HoverOutlineRenderFeature`
  Pass 4 depth pre-pass, 2026-12-01); `ItemId.WardSentry` adds 1050 u true
  sight (`Simulation.HasTrueSight`, `Simulation.IsVisibleToTeam`, 2026-11-28,
  replacing the initial no-true-sight scope).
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
- 2026-11-29 — Dash terrain interaction & zone-confined settling
  (`SimulationDash.cs`, `ZenitsuE`, `MasterLen.cs`, `DashState`):
  - `ZenitsuChargedDash`, `ZenitsuF`, `ZenitsuComboDash`, and `VespaF`
    use `DashTerrainMode.PassThroughAndSettle` to pass through obstacles
    during flight and settle via `MapNavGrid.NearestFree` at dash end (or
    `ZenitsuE` interrupt); `DashState` captures and serializes starting
    zone and component (2026-12-01) so settling stays inside
    `MapNavGrid.ZoneArena` and never leaks into `MapNavGrid.ZoneAotk`,
    `MapNavGrid.ZoneUbw`, or isolated pockets.
  - `LenCatDash` and `IkkiBookDash` (`IkkiBookDash.Q`, `IkkiBookDash.W`)
    slide along walls for their full duration by shifting
    `DashState.Destination` (and `LenCatDash.Trap2Position` /
    `LenCatDash.Trap3Position` + `LenJuggleModifier`) along the deflected path.
- 2026-11-29 — Hero melee auto-attack (`Unit.AttackSwingRemaining`,
  `Unit.LastAttackTick`, `Simulation.HeroAttackInterval` 1.5 s,
  `Simulation.HeroAttackPoint` 0.35 s, `200` u range, `Unit.Agility`
  damage, `PlayerInput`, `UnitViews`): extend `Order.AttackUnit` /
  `Unit.AttackWardId` to enemy heroes, active masters, and decoys
  alongside wards via RMB or `Order.AttackMove` (after
  `CombatBoostModifier` blink), breaking stealth on swing start and
  cancelling windup cleanly on move/cast, with no idle auto-acquire.
- 2026-11-30 — Core combat & economy contracts (`OrderKind.Stop`,
  `Unit.BufferedOrders`, `Simulation.FindClearSpace`, `Simulation.CanAffect`,
  `TimeChannel`, `Simulation.SellItem`, `Simulation.DiscardItem`, `CombatSystemsTests`):
  - **Stop order**: `OrderKind.Stop` (`Simulation.IssueStop`, `ActionBinding.Stop`
    bound to S) halts movement, cancels melee swing windups, clears buffered
    orders, and cancels cancel-mode / Len-cancelable casts and cancelable
    dashes without cancelling block-mode casts (matching Lua CustomCast.FilterOrder).
  - **Unified 2-slot order buffer**: replace ad-hoc per-skill buffers in
    `IkkiT`, `IkkiFF`, and `ZenitsuD` with `Unit.BufferedOrders` (FIFO max 2,
    serialized in snapshots, counted by `Simulation.QueuedCountForSlot`,
    cleared on Stop/stun/death/cast-cancel, bypassed by cast-intercepting
    abilities, `IkkiR` toggle, master busy-bypass abilities, and hard order blocks).
  - **Hull separation**: `Simulation.FindClearSpace` / `Simulation.HasUnitCollision`
    settle dash ends, knockback ends, blinks, and teleports out of solid
    `UnitKind.Hero` / `UnitKind.Master` hulls while validating
    `MapNavGrid.TraceSegment` (2026-12-01) so separation never climbs cliffs;
    walking resolves overlap smoothly without drifting idle spawns.
  - **TargetingPolicy & per-channel clocks**: unify `Simulation.CanAffect`
    across damage, modifier, and knockback authorities (low-level defaults
    `isDirect: true`; `Simulation.CanHitEnemy` / AoEs enforce `isDirect: false`),
    and add `TimeChannel` (`TimeChannel.Cast`, `TimeChannel.Dash`,
    `TimeChannel.Cooldown`, `TimeChannel.Projectile`, `TimeChannel.Animation`)
    multipliers on `Unit` with 1-byte snapshot masks and `UnitViews` scaling.
  - **Item refund & discard**: read KV ItemSellable (0) and ItemDroppable into
    `ItemCatalog` (`ItemCatalog.IsSellable`, `ItemCatalog.IsDroppable`); grant a
    `RoundState.SellGraceDuration` (`10 s`) 100% refund on unused Base Shop
    purchases (`Simulation.SellItem`, `MatchActionKind.SellItem`), and allow
    `Simulation.DiscardItem` (`MatchActionKind.DiscardItem`, Shift+RMB /
    drag-to-shop in `HeroPanel`) while protecting soulbound items.
- 2026-12-01 — Combat audit semantics (`SimulationDash.cs`, `SimEvent.cs`,
  `UnitViews.Events.cs`, `ZenitsuChargedDash.cs`):
  - **Zenitsu + Master Len charge-cancel-refund**: cancelling Zenitsu's
    charged cast via Len's Provision (`Simulation.HasLenOrderCancel`)
    deliberately refunds gathered charge into `ZenitsuD.StoredCharge` with no
    cooldown (user-confirmed synergy).
  - **Equal-LVL Clash vs Higher-LVL Pierce (`SimEventKind.AttackClash` /
    `SimEventKind.DefensePierced`)**: equal-LVL moving-attack clashes cancel
    both attacks and emit `SimEventKind.AttackClash` ("КЛЭШ!", merged by
    `UnitBars`), whereas unequal-LVL outcomes emit `SimEventKind.DefensePierced`
    ("ПРОБИТИЕ!") on the loser instead of calling every `DashEnd.Collide` a clash.
  - **Clash-cancelled `Unit.IsDirectOnly` drop**: `ZenitsuChargedDash`,
    `ZenitsuComboDash`, `IkkiBookDash`, and `IkkiFF` drop `Unit.IsDirectOnly`
    when marked `DashEnd.Collide` so winning higher-LVL projectiles (e.g.
    LVL 6 `KiritsuguShot`) hit on the same tick instead of phasing through.
- 2026-12-01 — `PredictedEventFilter`: deduplicate per-unit predicted combat
  callouts across client reconciliation tick shifts without suppressing
  genuine rapid repeats. (Exact-tick dedup: duplicated callouts on resim
  tick drift; coarse cooldown window: swallowed real rapid hits.)

## Heroes, masters & match systems

- 2026-11-08 — Hybrid hero rule: mechanics from Dota addon, staging from
  WC3 map (cast times, pauses, pose run-out, shake). Applied to `IkkiQ`
  (0.14 s pause) and `IkkiW` (0.12 s pause); stuns halved to `0.625 s`
  (`IkkiQ`) and `0.5 s` (`IkkiW`) from `1.25 s` / `1 s` (2026-11-30).
  (All Dota: cut poses; all WC3: loses preferred mechanics.)
- 2026-11-08 — `IkkiW` always ends in a strike when completed or hit
  (WC3), shaped like `IkkiQ`'s sector and frontal defense with W's damage
  and stun. (WC3 325 circle: user preferred Q's sector.)
- 2026-11-08 — `IkkiE` / `IkkiEE` pair WC3 staging (instant cursor turn,
  E2 strike 0.28 s and pause 0.12 s, shake 8.5 for 0.4 s, strike 85
  ahead) with Dota mechanics (r 240, damage, no push, land on marker
  facing flight).
- 2026-11-09 — `IkkiF` pairs Dota mechanics (+30 AGI, speed 650, +1 LVL
  on Q/W/E2 cap 5, `OrderKind.AttackMove` 500 blink every 8 s reset on Q
  hit, no end penalty, stats via `Modifier.AgilityBonus` /
  `Modifier.MoveSpeedAbsolute` and `Ability.CastTimeFor`) with WC3
  staging (1.5 s stance, shake 30 for 0.7 s, boosted Q/W/E2 rates/timings,
  native WC3 `.mdx` visuals detailed under Content pipeline; generic
  `AbilityVisual.BoostEffect` and `AbilityVisual.BlinkEffect` hooks
  remain). (Mutating ability fields during buffs: error-prone across buff
  exits and mirrors.)
- 2026-11-10 — `IkkiR` follows the Dota addon for mechanics and staging
  (no WC3): append R and its hidden dashes, expose Q/W/E/R/F via slot
  map, allow `Ability.CanUseWhileStunned` to open/close the book during
  stun while keeping book dashes blocked (2026-11-30), and reuse the dash
  runtime with no-hit/facing/linear speed-ramp integrated per tick so
  clock changes keep the curve. `IkkiBookDash` R-E validates range at
  `Simulation.SeenPosition`, closes the book and resets `IkkiQ` CD on
  cast, then tracks live target position (`DashState.TargetUnitId`,
  `DashState.TargetStopDistance` = `2 × Simulation.HullRadius + IkkiBookDash.StopMargin`
  = `64` u) up to `800` u, cancelling on death, `Unit.IsHiddenByItem`,
  `Unit.IsComboProtected`, distance limit, or parry/deflect (2026-11-30;
  rejected: fixed-point dash without live tracking).
- 2026-11-10 — `IkkiD` follows the Dota passive and its 2 particles. Each
  moving attack owns an `AttackClock` whose temporary D factor stays
  separate from other multipliers, leaving enemy casts, cooldowns, and
  movement untouched. Append D exposing Q/W/E/R/D/F, reject passive cast
  orders before book-W cancel, and add 2 missing VRF operators.
- 2026-11-10 — `IkkiT` uses current Dota Lua stage timings and KV numbers
  (addon prose is older). Keep preparation, post-cast sequence, and
  delayed second hits separate so only the first two cancel on
  stun/death; register casts before T's reaction; append T's index;
  import core VPK glow/ray textures. (Rejected: runtime texture aliases
  when originals exist in the core VPK.)
- 2026-11-11 — `IkkiFF` follows current Dota Lua/KV (5 s CD, forward
  reach 120; bare `IkkiF` unlocks in sandboxes while `RoundState.Enabled`
  enforces `ItemId.IkkiRelic` gating, 2026-11-28), raised to base LVL 3
  (`IkkiFF.CombatLevel`, omitting `CombatBoostModifier`'s `+1` LVL while
  retaining `Simulation.BoostCombatLevel` / `Unit.CombatLevelBonus`) and
  `10 × AGI + 35%` missing HP (2026-11-30, replacing prior LVL 1 /
  `5 × AGI + 100%` missing HP; rejected: applying F's `+1` LVL bonus to
  F-F). Append the hidden ability without shifting input indexes; split
  windup/strike dash clocks so only strike slows under `IkkiD` (releasing
  its factor from the rope at dash end); share direct-only targeting with
  book W; keep one clip across stages + miss freeze; prefer canonical
  vpcf66 text preserving GUIDs; port 2 active VRF initializers and import
  the core glow texture.
- 2026-11-11 — Play the Dota addon's original Ikki clips on drawn units
  from existing visual events, keeping `IkkiFF` contacts in snapshots so
  victim sounds play even if a render frame misses dash end. Normal speed
  preserves sample pitch/volume; slow-motion scales use
  `ViewClock.ApplyBulletTimeAudio` (`[0.82..1.0]` pitch floor +
  logarithmic `AudioLowPassFilter`, 2026-11-29). Adapt 3D attenuation to
  Unity scale and camera height; gate `IkkiD` proc audio on visibility.
- 2026-11-10 — Book particles are made by the user in Unity; import only
  Dota icons and existing clips. Unit-target quick-casts pick drawn
  transforms and send the target ID rather than running a server
  nearest-unit search under latency.
- 2026-11-27 — `IkkiCombo` (`IkkiComboTimeSlowModifier`, index 12 on
  `Loadouts.Ikki`) follows Dota `ikki_g.lua` instead of WC3's cutscene duel:
  shares `Unit.IsComboAnchored` with `ZenitsuCombo`, pins Ikki while scaling
  others via `Unit.BaseTimeScale` × `Simulation.GlobalTimeScale`, ports
  `StopAfterCPDuration` / `NormalAlignToCP` /
  `SetVectorAttributeToVectorExpression`, and starts `ikki_g_red_overlay`
  directly (`ikki_g_red_wave` now renders via `RenderProjected`, 2026-11-30).
- 2026-11-11 — `ZenitsuQ` locks aim on first press (as WC3 does at action start) while
  retaining Dota's up-to-3 s releaseable charge, original audio/particles, and reliable
  post-auth lobby pick instead of WC3's preset charge branches and swaps. `shortcut:`
  unported noise/remap/oscillation/endcap operators wait for visual review.
- 2026-11-11 — `ZenitsuD` ports Dota's 0.4 s reserve refill (`spell7`, `attach_breath`)
  and source-owned passive mark finisher instead of WC3's channelled mana drain, carrying
  spent Q reserve through existing cast remaining time for prediction.
- 2026-11-11 — `ZenitsuW` ports Dota's hold-to-aim continuous 6-leg zigzag from shared
  prediction/view route math and per-segment clash checks, keeping Dota's shared
  charge/dash poses instead of WC3's fixed mana-gated sequences (index 10 at 2×).
- 2026-11-11 — `ZenitsuE` ports Dota's partial multi-hit, full-charge first-target drag,
  paired lift (`1` clip at 0.7×, grounded ring/camera, 0.2 s stun fall, displacement
  release, derived height instead of general vertical physics), and Dota VFX/audio (+2
  operators; aftershock projected decals and deferred light now supported, 2026-11-30)
  instead of WC3's mana-gated multi-hit sequences.
- 2026-11-11 — `ZenitsuF` uses Dota-only Lua/KV/particles (no WC3): non-interrupting Q/W
  route planning reusing W's routed dash, stun-proof 1.5 s `spell8` release preserving
  world points, unprotected full-charge dash, owner/enemy route visibility, 23 ported VRF
  functions, and explicit Harpy cue. (Rejected: Q/W-style area protection, straight
  substitute path, stale compiled `.vpcf`s.)
- 2026-11-11 — `ZenitsuR` uses Dota-only launch, exact quadratic-drag lift surviving
  caster death, fixed-chord-speed 8-point circle, LVL2/3 half-charge protection, pure
  damage at 6 charge, vpcf45 upgrade rules, and authored textures. (Rejected: Q
  speed-based progress, generic parabola, full-only guard.)
- 2026-11-12 — `ZenitsuT` uses Dota-only Lua/KV over stale prose (1.5× AGI passes, 0.5×
  pulses, 3000 range, single per-leg hit history, lag-compensated branch choice at release,
  direct context on final hit only), 8 ported VRF functions + `ParticleSystem.Restart`,
  canonical pass/endcap `.vpcf`, and stock VPK Source sphere skin 12 (C_OP_RenderScreenShake
  remains unsupported; aftershock projected decals and deferred light added 2026-11-30).
  (Rejected: guaranteed distant hit, marks per pass.)
- 2026-11-12 — `ZenitsuCombo` uses Dota-only staged Core state (anchored charge, protected
  overcharge/flight, LVL3 `ZenitsuComboDash` clash floor, retained low-charge final dash,
  seeded lightning RNG, wheel angle in orders, FOV-fitted camera, explicit Harpy cue) and
  from `ThunderComboStage.Overcharge` through combo end reveals living visible/true-sight
  enemy units (excluding `UnitKind.Ward` and inactive masters) via
  `Ability.GrantsEnemyFogVisionActive` / `Unit.GrantsEnemyFogVision` /
  `Simulation.HasTeamEnemyFogVision` + unobstructed `320`-unit `MapNavGrid.StampCircleMask`
  circles, always drawing own arena lightning over fog (2026-11-30). (Rejected: WC3 staging,
  texture substitutes, unconditional pure Q damage, revealing wards/downed masters/unrevealed
  invisible enemies.)
- 2026-11-30 — Vespa Crabro hero port (`Loadouts.Vespa`, `Vespa.cs`, `VespaET.cs`,
  `VespaF.cs`, `LightningFastModifier`, `UnitViews.Vespa.cs`, `UnitViews.VespaHarpoon.cs`,
  `AbilityVisuals.Vespa.cs`, `VmdlModel.Parse`):
  - **Damage & Tremor**: scale all skills from AGI (`70`) as magical damage
    (`Simulation.ApplyMagicalDamage`), cap `TremorModifier` at `10` stacks (`9` s refresh),
    and consume them on `VespaD.TriggerTremorBurst` (`0.2` s stun/stack, max `2` s).
    (Rejected: flat damages, unconsumed infinite stacks.)
  - **Q/W/E/T kit**: `VespaQRecast` instantly dashes along `-VespaQ.SavedDirection` while
    Q1's `6` s CD ticks from Q1; `VespaW.Execute` / `VespaW.OnDashFinish` flush any
    in-flight `VespaW.PendingStrikeTargetId` so rapid casts never drop poke damage;
    `VespaE.ResetCooldown` triggers on `VespaQ`/`VespaQRecast`/`VespaW`/`VespaT` (not
    `VespaTReturn`); `VespaEStinger` uses a `0.5` s translucent LVL 2 prep shield
    (`immunity_sphere_buff_red.vpcf`, alpha `95`) and moves `VespaE.ConsumeStacks` to
    `VespaEStinger.Execute` so Len prep-cancel preserves 3 stacks; `VespaT` vanishes on
    miss, impales up to `5` s on hit, homes back harmlessly on expiry, and carries a
    golden WC3 trail (`vespa_spear_lightning_yellow.mdx`).
  - **`VespaF` (Lightning Fast, 2026-12-01)**: `1.0` s unprotected `lancer_combo_pose`
    cast, `20` s CD, `3` s non-dispellable `LightningFastModifier` (`MoveSpeedAbsolute = 1500`,
    slow-immune, free to cast other skills, afterimage clones instead of body aura), `+1`
    stack per `400` u (max `5`); proximity (`<= 100` u with `>= 3` stacks) consumes stacks
    and ends the sprint to chain 3–5 LVL 3 `DashTerrainMode.PassThroughAndSettle` clockwise
    orbital passes (`700` u at `8400`, `0.1` s turn pause between passes, `1.5 × AGI` + `+1`
    Tremor each) with a `2.5 × AGI` + `VespaD.TriggerTremorBurst` finisher on completing all 5.
  - **Secondary mesh fix**: `VmdlModel.Parse` keeps `exclude_by_default = false`
    RenderMeshFile entries (`lancer_no_gb`) out of `VmdlModel.HiddenNodes` so Mesh_harpoon
    strips cleanly.
- 2026-12-01 — Vespa **Shin (心)** & **Mang (望)** cycle, volumetric weapon rings & aura
  (`VespaD.cs`, `ShinModifier`, `MangModifier`, `UnitViews.VespaMang.cs`, `UnitViews.VespaShin.cs`,
  `MangRing.shader`, `ShinAura.shader`):
  - **Shin & Mang cycle (`VespaD`)**: `0..1000` resource bar (`ResourceBarStyle.Shin` /
    `ResourceBarStyle.ShinActive`) fills `1:1` from all damage dealt and taken via `Ability`
    damage hooks (`Simulation.ApplyDamage`). At `1000`, activates non-dispellable `ShinModifier`
    (`+10%` `Unit.IncomingDamageReduction`, `+50` `Modifier.MoveSpeedBonus`, optional `+1` shield LVL
    moved into `VespaTalents.Hwando` on 2026-12-03) plus `1` stack of
    `MangModifier` (`+1` `Modifier.CombatLevelBonus` per stack, scaling Q/W/E to LVL 2/3 and R/F to
    LVL 3/4; baseline Mang Agility moved into `VespaTalents.MangMastery` on 2026-12-02). While Shin is active the bar drains `-50` per hit dealt and `1:1`
    from damage received; hitting `0` swaps Shin for the 2nd Mang stack (`VespaShinPhase.DualMang`).
    After `8` s out of combat, Vespa drops the 2nd Mang stack (retaining the 1st Mang) and
    immediately restores a full `1000`-charge `VespaShinPhase.ShinActive` (`ShinModifier` active)
    without needing to recharge from `0`. Death and round reset clear all Shin/Mang state.
  - **Active-weapon volumetric rings & flowing Shin aura**: because `vespa.fbx` animates both katana
    and weapon (harpoon) bones without `Bodygroups` events, `UnitViews.IsVespaHarpoonActiveInHand`
    checks evaluated bone proximity to hand.R and scabbard in `LateUpdate` (respecting `VespaT.State`),
    mounting `1–2` multi-shell Fresnel-profiled 3D torus rings (`Fbt/MangRing`) + orbiting light
    motes directly onto the active blade during attacks/casts (hidden in idle/walk via
    `UnitViews.IsVespaMangVisibleForClip`). Active Shin envelops Vespa in a procedural dual-shell
    upward-flowing yellow-orange flame aura (`Fbt/ShinAura`) with ground halo and rising golden motes.
- 2026-12-01 — Moved Vespa's Harpoon Impalement (`VespaT` / `VespaTReturn`) from slot T (`6`) to
  slot R in `Loadouts.Slots` (now slot `5` under Dota `Q W E D F R T G` ordering), keeping `Unit.Abilities`
  indices (`6`/`7`) and `VespaT`/`VespaTReturn` type & KV names unchanged while updating HUD/Codex
  texts (`R → R`, `Q, W или R`) and `docs/ABILITIES.md`.
- 2026-12-01 — Vespa **Rend Space** combo (`VespaCombo`, `VespaComboHoldModifier`, `UnitViews.VespaCombo.cs`,
  `UnitViews.Decapitation.cs`, `HoverOutlineRenderFeature`, `HoverOutline.shader` Pass 5):
  - **Activation & telegraph**: wired at index `9` on `Loadouts.Vespa` (slot G), unlocked in rounds by
    `ItemId.VespaRelic` (free in non-round modes), auto-reclaiming `VespaT` on cast start. Adds
    `Ability.RevealsOwnerToEnemiesActive` / `Unit.RevealsOwnerToEnemies` (read by `Simulation.IsVisibleToTeam`
    and `FogOfWarView`) plus global 2D audio (`spatialBlend = 0`) so enemies hear the throw and see Vespa
    through fog across the map during the `0.65` s windup and throw.
  - **Counterplay & lock-in**: LVL 3 harpoon (`3000` range, `7500` speed) can be dodged or parried before
    hit; hitting locks the victim in unpurgable `VespaComboHoldModifier`, protects Vespa
    (`Unit.IsComboProtected`), overshoots the harpoon `480` behind the victim while Vespa sprints behind them
    to catch it, performs `4` wide non-lethal (`>= 1` HP floor, `520` overshoot, `0.15` s pause) back-and-forth
    slashes, holds a `0.68` s crouch windup, slices `580` past into a `0.55` s `VespaComboStage.RendSpaceFreeze`
    time-freeze while space splits, and then lands the lethal `10.5 × AGI` + `VespaD.TriggerTremorBurst` Rend
    Space detonation (`22.0 × AGI` total) on snapback (`VespaComboStage.RendSpaceHold`).
  - **Rend Space presentation, side-view camera & 3D decapitation**: drives `FollowCamera` into a low
    side-profile cinematic angle (`UnitViews.VespaSideCamera` / `UnitViews.ComputeVespaSideCameraFrame`, picking
    the clearest nav side without flipping mid-combo, zooming close for `VespaComboStage.FinisherWindup` and
    widening for `VespaComboStage.RendSpaceFreeze`/`VespaComboStage.RendSpaceHold`) strictly for Vespa and the
    hit victim while all other players keep the normal top-down view; adds zero-idle-cost `RendSpacePass` (AfterRenderingTransparents,
    Pass 5 of `HoverOutline.shader`) shearing the screen with heavy UV dislocation, pitch-black void chasm,
    chromatic edge split, twin golden cut lines, and dark vignette for Vespa and the victim (aligned strictly
    to the projected cut vector, omitting competing 3D lasers for participants), alongside 3D floating
    black-and-gold rift shards (`UnitViews.VespaComboFx.cs`), `LateUpdate` procedural skeleton poses on
    `vespa.fbx`, and universal skinned-mesh head-bone extraction (`UnitViews.ResolveHeadBone` /
    `UnitViews.ExtractSeveredHeadMeshes`) that severs and launches the victim's actual 3D head on lethal kills
    (staying headless across the full death animation until respawn) and Training Dummy hits.
- 2026-12-02 — Vespa R2 (`VespaTReturn`) smooth multi-keyframe procedural animation & in-hand VFX
  (`UnitViews.VespaHarpoonPose.cs`, `UnitViews.VespaHarpoon.cs`, `VespaPresentationTests`):
  - Replaced the 3-pose linear/stepped R2 recall/catch snaps with 7 Recall + 8 Catch/Recovery
    keyposes sampled via monotone cubic Hermite (PCHIP) splines across hips, spine, chest, neck,
    head, shoulders, left arm, fingers, and coat (keeping right-hand katana & legs grounded in
    `lancer2_idle_true`), adding elbow-lead lift, wide leftward `-X` arm sweep (preventing torso
    clipping), impact recoil peak, and a shaft-anchored behind-back stow + zero-pop unwind back into
    `lancer2_idle_true` / `lancer2_idle` via `Animation.CrossFade`.
  - Distance-adaptive normalized recall progress (`VespaT.ReturnSpeed`) paired with live pose
    capture (`UnitViews.BlendVespaHarpoonCatchEntry`) eliminates short/mid-range catch teleports.
  - Added a post-pose `LateUpdate` in-hand golden summoning/clench particle rig (4-point star
    glint, converging/expanding torus ring, 6 orbiting sparks) plus exact-position `hand.L` clench
    and catch flashes. (Rejected: fixed-time 3-pose ramps and pre-pose `Update()` fist VFX.)
  - Always plays harpoon recall & catch poses whenever Vespa is not busy with skills
    (`UnitViews.CanPlayVespaHarpoonPose` / `UnitViews.IsVespaSkillBusy`, including idle, running,
    `VespaF` sprint, auto-attacks, and `VespaHarpoonState.ReturningHarmless` catches): idle uses
    the full-body sideways stance (`lancer2_idle_true`), while moving/auto-attacking smoothly blends
    (`moveBlend`) into an upper-body & left-arm overlay on top of the live walk/sprint/attack clip
    with zero hip/leg twist, matched head counter-yaw, and forward-lean behind-back stow alignment.
- 2026-12-01 — Split `Modifier.DefenseLevelBonus` (`Unit.DefenseLevelBonus`,
  `Simulation.BoostDefenseLevel`) from `Modifier.CombatLevelBonus` so `MangModifier` raises
  attacking ability LVLs only (`DefenseLevelBonus => 0`) while `ShinModifier.ShieldLevelBonus`
  (`+1` on `VespaW`/`VespaEStinger`) and `IlyasvielBlessingModifier` boost shield/defense levels.
- 2026-12-01 — Vespa personal relic (`ItemId.VespaRelic`, `item_vespa_relic` — **Distortion detective**, `VespaBleedModifier`):
  - Uses standard `10000`-gold Base Shop soulbound relic rules (`ItemCatalog.RelicForHero`,
    `HeroPanel`, `CodexCatalog`) with Distortion Detective art cropped to `item_vespa_relic.png`,
    and swaps Tremor's HUD/overhead-bar icon and title to **Tremor - Hemorrhage** (`vespa_tremor_hemorrhage.png`).
  - **F free pathing (blinks disabled)**: replaced the Attack-Move blinks with unobstructed
    movement (`Unit.HasFreePathing`, `VespaF.HasFreePathing`) while `VespaF` is active with
    `ItemId.VespaRelic` — Vespa runs straight through interior walls, buildings, trees, and cliffs
    without leaving the zone's interior (`!MapNavGrid.IsExterior`) and settles onto nearest walkable
    ground when `VespaF` ends (keeping the blink VFX assets intact in the project; HUD shows `vespa-f-phase`).
  - **Bleed (`VespaBleedModifier`)**: applied alongside every `VespaD.ApplyTremor` (`5` s refreshed,
    max `10` stacks, dispellable) and on `VespaD.TriggerTremorBurst` (`floor(stacks * 0.5)` bonus
    stacks); procs on `SimulationOrders.cs` skill-cast start (ignoring non-cast intercepts like
    `IkkiR` book toggle or `ZenitsuChargedDash` early release) for `0.2 × Vespa AGI × stacks`
    magical damage (matching Vespa's magical kit and Vlad's `modifier_bleed.lua`) while reducing
    stacks by `2`. Displayed as both a HUD debuff (`HudModifiers`) and an overhead pill (`UnitBars`),
    with WC3 blood spray `vespa_bleed.mdx` (`AbilityVisual.VespaBleedMdx`) attached at chest height
    for the looping debuff and a `0.55` s amplified proc/apply burst.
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
- 2026-11-28 — Base Shop & Kiritsugu Black Market (`SimulationItems.cs`,
  `BlackMarketState`, `Strashilka.cs`, PvZ `BlackMarketPanel`) port 9 items
  (`ItemId.PigBrick`, `ItemId.PigBrickPoint`, `ItemId.GuardCharm`,
  `ItemId.VanishStep`, `ItemId.TohsakaTokiomi`, `ItemId.Bat`, `ItemId.Kawarimi`,
  `ItemId.WardObserver` 2 HP, `ItemId.WardSentry` 1 HP with 200 u
  `UnitKind.Ward` `Order.AttackUnit` melee kills), 30 s auction + 4 exclusives
  (`ItemId.FatePig`, `ItemId.DanteClock`, `ItemId.BlackMarketGuard`,
  `ItemId.Strashilka` + `bashenan_hei`), 10 Source 2 item particle operators
  (`Assets/Fbt/Vfx/SnapshotFunctions.cs`, `Assets/Fbt/Vfx/OperatorsControlPoint.cs`),
  and `Simulation.ApplyMagicalDamage` pre-resistance `ReactionCharmModifier` +
  `IkkiW`/`IkkiEE`/`IkkiT`/`IkkiFF` magical-damage sync (`IkkiQ` Pure).
- 2026-11-30 — Item UX, stun interaction & Base-shop Relics (`SimulationItems.cs`,
  `SimulationItems.Deployables.cs`, `SimulationMatch.cs`, `VanishStepModifier`, `RoundState`):
  non-immediate targeted items (`!ItemCatalog.IsImmediate`) store `Unit.PendingItemSlot`
  and turn (`Simulation.ItemCastTurnToleranceCos` `0.98f`) before spending charges or
  breaking invisibility (cancelled by move/stop/cast/attack/stun); `VanishStepModifier`
  cancels cleanly if stunned during its `0.5 s` fade delay (stun immunity still
  blocks stun); `Simulation.SwapItemSlots` and `Simulation.TransferStashToInventory` merge
  matching partial stacks up to `ItemCatalog.MaxStackCharges`; hero relics purchase at
  `Simulation.IsInBaseShop` after removing the separate Secret Shop zone (`MapMetadata`,
  `HudMinimap`, `GameHud`).
- 2026-11-29 — Match flow, draft, pause, dummy & IL2CPP (`GameNet.Lobby.cs`,
  `MatchMenu.Lobby.cs`): `GameNet.StartQuickPlay` beside `LobbyPhase.PreMatch`,
  30 s `LobbyPhase.DraftHero` (`hero_pick.lua`), and 45 s `LobbyPhase.DraftMaster`;
  `Guid` `ClientHelloBroadcast.ClientToken` reconnect, auto `Simulation.Paused`
  (`ActionBinding.PauseMatch` F9), `Simulation.Rematch` / `GameNet.RequestReturnToDraft`
  (`SnapshotBroadcast.MatchEpoch`); 5 s `RoundState.InBuyPhase` (`RoundState.DefaultBuyTime`,
  `RoundState.BaseShopRadius`, default `0` in `Simulation.StartMatch`, `RoundEndReason`,
  `SimEventKind.HeroKilled`) and fog-safe `ScoreboardPanel` (`ActionBinding.Scoreboard`,
  `Key.Backquote`); F10 `TrainingDummyState` (`Simulation.Dummy`,
  `DummyDefenseMode.Block`/`DummyDefenseMode.Parry`), `GameNet.ShowHitboxes`, and x64
  IL2CPP Release build (`ProjectSettings/EditorBuildSettings.asset`,
  `ProjectSettings/ProjectSettings.asset`, `Assets/link.xml` preserving
  `ScriptableRenderer.rendererFeatures`).
- 2026-12-01 — Talent Tree scaffold (`Assets/Fbt/Core/Match/Talents.cs`, `TalentTier`,
  `TalentNodeDef`, `TalentCatalog`, `Simulation.AddTalentCurrency`, `Simulation.UnlockTalent`,
  `Simulation.ResetTalents`, `MatchActionKind.UnlockTalent`, `GameNet.RequestUnlockTalent`,
  `TalentTreePanel`, `TalentVisual`, `TalentTests`, `TalentPresentationTests`):
  - **Topology & progression**: data-driven 14-node symmetric bottom-up binary skill tree
    (`8` White small bonuses -> `4` Yellow skill-mechanic upgrades -> `2` Red major capstone
    reworks) where each non-root node unlocks once at least one connected parent node is learned
    (`TalentCatalog.ArePrerequisitesMet`) and costs `1` unit of its matching tier currency
    (`Unit.WhiteTalentCurrency`, `Unit.YellowTalentCurrency`, `Unit.RedTalentCurrency`), with
    no mutual exclusion and no gameplay effects yet (`shortcut:` add hero-specific definitions and
    gameplay hooks when talent designs are finalized).
  - **Networking & UI**: serialized in `SimulationState.Units.cs` behind a 1-byte talent flags
    bitmask (`0` extra payload bytes when idle), unlocked via reliable `MatchActionBroadcast`,
    cleared on `Simulation.Rematch` / fresh match reset while persisting across rounds, and
    presented via a hero-agnostic `ChamferFrame` + `Painter2D` modal (`TalentTreePanel`) opened
    from `HeroPanel` (with F10 sandbox currency/reset buttons in `MatchMenu` kept clickable while
    the tree is open). (Rejected: hardcoding tree layout in View or adding unrequested hotkey/mutual
    exclusion before talent mechanics exist.)
- 2026-12-02 — Vespa Crabro emblem talent tree & Vespa talent mechanics (`Talents.cs`,
  `TalentCatalog.VespaTree`, `VespaTalents.cs`, `VespaModifiers.cs`, `TalentNodeDef.ExclusiveGroup`,
  `TalentCatalog.IsExcluded`, `TalentVisuals.cs`, `TalentVisuals.Vespa.cs`, `TalentTreePanel`,
  `GameHud.uss`, `VespaTalentTests`):
  - **Free tier unlocks & mutual exclusion**: removed parent prerequisite chains on both
    `TalentCatalog.DefaultTree` and `TalentCatalog.VespaTree` (tier currency alone gates tiers).
    `TalentCatalog.DefaultTree` keeps `TalentCatalog.LeftYellowGroup`, `TalentCatalog.RightYellowGroup`,
    and `TalentCatalog.RedGroup`; `TalentCatalog.VespaTree` allows unlocking both Yellow talents of the
    same wing simultaneously (`TalentCatalog.NoExclusiveGroup` on nodes `8..11`) while keeping
    `TalentCatalog.RedGroup` on the 2 Red capstones (`12..13`). `ItemId.VespaRelic` grants `+1` Yellow
    and `+1` Red talent currency on acquisition and unlocks `VespaCombo`, with no other passive bonuses
    (old Bleed and `VespaF` free-pathing moved to `VespaTalents.Beesting` and `VespaTalents.MaximizeSpeed`).
  - **Vespa talent tuning & edge-case contracts**:
    - `VespaTalents.Beesting` raises `VespaBleedModifier` duration to `9` s (matching Tremor);
      `VespaTalents.Waspsting` converts Tremor to **Tremor - Reverb** (`vespa_tremor_reverb.png`,
      `+2%` incoming damage per stack via `Unit.IncomingDamageMultiplier`) and spawns independent
      `9` s `TremorReverbDebuffModifier` instances (`-2` STR/AGI/INT per bursted stack, KV
      `waspsting_stat_debuff_duration`, stats clamped `>= 0`). Unlocking both `VespaTalents.Beesting`
      and `VespaTalents.Waspsting` renders Tremor as **Amplitude Entanglement** (`vespa_tremor_entangled.png`)
      in `HudModifiers` and `UnitBars`.
    - `VespaTalents.MangMastery` grants `+10` total AGI at 1 Mang and `+20` total AGI at 2 Mang
      (`mang_mastery_agility_1` / `mang_mastery_agility_2` in `vespa_abilities.kv.txt`, replacing
      the removed baseline Mang AGI; baseline `VespaW.MaxCharges` lowered `4 -> 3` with
      `VespaTalents.HigherSpeedMovement` raising `VespaW.EffectiveMaxCharges` to `4`).
    - `VespaTalents.ProtectionOfHeart` stores a `20%` `Unit.MaxHealth` all-damage barrier on
      `ShinModifier` (`Unit.Barrier`, absorbed before HP in `Simulation.ApplyDamage` while still
      draining Shin `1:1`), guarded by serialized `VespaD.ShinBarrierGranted` so resetting/re-unlocking
      mid-Shin cannot refill it until Shin drops completely and reactivates.
    - `VespaTalents.Instinct` dispels normal `Modifier.Stuns` modifiers on `VespaShinPhase.ShinActive`
      entry and blocks same-tick dispellable stuns (`VespaD.ShouldBlockSameTickStun`) when incoming
      damage+stun activates Shin, while leaving strong unpurgable holds (`VespaComboHoldModifier`) intact.
    - `VespaTalents.PerfectAttunement` hooks `Ability.RevealsTargetWithTrueSight` into
      `Simulation.HasTeamTargetReveal` (`Simulation.HasTrueSight`, `Simulation.IsVisibleToTeam`,
      `FogOfWarView`) so an impaled enemy is revealed across fog and invisibility.
  - **Emblem-shaped interactive canvas & post-factum conduits**: kept `TalentTreePanel.cs` hero-agnostic
    by moving `TalentVisual` into `TalentVisuals.cs` + `TalentVisuals.Vespa.cs` with aspect-preserving
    node mapping (`TalentVisual.MapNodePosition`), direct polygon hit-testing
    (`TalentVisual.HitTestCustomStage` / `TalentVisual.UsesEmblemHitTest`), tiny unobtrusive marker pins
    (`.emblem-pins`), and a custom `Painter2D` Vespa hornet crest (`TalentVisual.DrawCustomStage`) split
    into 14 directly hoverable/clickable logo parts (4 faceted wings, 6 frame segments, 2 hornet eyes,
    2 split stinger blades) plus post-factum conduit paths traced strictly along the crest geometry that
    ignite together once both connected talents are learned. (Rejected: prerequisite-gated DAG locks,
    wing-level yellow exclusion on Vespa, large opaque squares covering the logo, or importing a static raster JPG.)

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
- 2026-11-27 — Netcode hardening (Option A1 + 2026-12-01 audit): bitmask-gated
  unit/cooldown/polymorphic `Ability` state + `DashState.Waypoints` bool + omitted history
  (6 idle Zenitsus fit in 1 MTU), `InputPacket.MaxFrames` = 15 via `BinaryPrimitives`,
  60-tick `ClientPrediction.MaxPending` and `ServerInputQueue.MaxBuffer`, cast-preserving
  `ServerInputQueue.DrainWindow`, zero-reserialize `RemoteInterpolation.Record`, snapped
  remote blinks, solo-training isolation + fresh `Simulation` on QuickPlay opponent join,
  polymorphic `Simulation.UnitHeight` / `Unit.IsDirectOnly` / `Unit.IsComboProtected`,
  0.5 s `Simulation.Events` ring (`SimEvent`, monotonic `SimEvent.Id`),
  `LobbyStateBroadcast.MatchEpoch` / `MatchActionBroadcast.MatchEpoch`,
  `SnapshotBroadcast.Sequence` into `SnapshotAssembler.Add`, spectator skip
  (`ClientPrediction.OwnUnitId < 0`), and future `InputFrame.ViewTick` clamping in
  `ServerInputQueue` without wiping its monotonic watermark.
- 2026-12-02 — 60 Hz snapshots, zero-lag local host sync, and monotonic remote timelines
  (`SnapshotChunks.TicksPerSnapshot`, `ClientPrediction.SyncLocalHost`, `ClientPrediction.RemoteWorld`,
  `Simulation.ApplyKnockback`, `GameNet`, `UnitViews`):
  - **60 Hz snapshots** (`TicksPerSnapshot = 1`, `SnapshotAssembler.MaxPartial = 6`): cuts remote
    interpolation baseline from 2+ ticks (33–67 ms) to 1 tick (~17–25 ms) across all skills,
    knockbacks, HP bars, stuns, and rewind history hydration while keeping 1v1–3v3 traffic modest (~45–100 KB/s).
  - **Direct 60 Hz local-host sync** (`ClientPrediction.CreateLocalHostFrame` + `ClientPrediction.SyncLocalHost`,
    `ClientPrediction.IsLocalHost`, `ClientPrediction.RemoteWorld`): Host enqueues its local input on the
    same tick before `Simulation.Step` and mirrors `server` directly without UDP loopback or
    `RemoteInterpolation`, giving all units, projectiles, events, and HUD a single authoritative 60 Hz
    timeline with 1-tick `VisualSmoothing` (~16.7 ms) and zero rollback.
  - **Self-only mirror knockbacks & pose-only grab blend**: `Simulation.ApplyKnockback` predicts on
    client mirrors only when `target == caster` (e.g. Vespa E forward step); enemy knockbacks stay
    authority-only. On remote clients, `UnitViews` keeps all non-local unit state, events, and HUD
    strictly monotonic on `RemoteInterpolation.World` (`ClientPrediction.RemoteWorld`), using a
    smoothly decayed pose blend only for positional grabs (`ZenitsuE`, `HeraclesCharge`, `LiShuwenR`).
    (Rejected: predicting enemy knockbacks on client mirrors + flipping HUD/event timelines on
    `pairedWithOwn` — knocked back lethal-hit corpses, fired wall-slam VFX ahead of server stun/HP,
    duplicated/dropped `SimEvent`s and jumped HP bars backward when returning from predicted to remote.)

## Content pipeline & VFX

- 2026-11-08 — Own particle runtime (`Fbt.Vfx`) loading Dota `.vpcf` and WC3 `.mdx`
  instead of hand-rebuilding 494 effects across 174 operator classes (median 32 particles,
  p90 400). (Shuriken / VFX Graph: cannot express Source 2 operator semantics.)
- 2026-11-08 — Port particle operator classes strictly on demand for the ability being
  ported, never by overall coverage count; ask the user per ability before porting Dota
  effects vs authoring Unity effects (`primal_beast_2022_prestige_cone` uses the ghost
  stand-in).
- 2026-11-08 — Particles simulate on CPU in C# (one class per Source 2 operator, per-field
  arrays; Burst if profiling asks) and render on GPU. (GPU sim: wins only at 100k+
  particles; parent/child spawning, ordered trails, bone CPs, and per-effect stacks are hard.)
- 2026-11-08 — Operator behavior and defaults come from Source2Viewer (ValveResourceFormat,
  MIT) checked against Dota Workshop Tools; Ghidra on particles.dll only if a visible gap
  has no open source. Target is "visually close to Dota", not frame-exact; our RNG is ours,
  and effects stay view-only. Particle textures (227 of 232 are Dota's) extract at import
  via Source2Viewer CLI from the local Dota install: fine for private friends-only play;
  never publish with Valve assets. (Reversing the whole DLL: slow, no symbols.)
- 2026-11-08 — Spritecard & model particle rendering: `Fbt.Vfx` fills instance records and
  uniforms, `Fbt/ParticleSpritecard` ports VRF stages, and `VfxRenderFeature` draws after
  transparents in VRF order (never Unity distance sort); use VRF mapless light (ambient 1,
  no sun) so `m_flDiffuseAmount` / `m_flSelfIllumAmount` act as plain factors; honor
  `m_bShouldSort = false` unsorted order (48 effects); import textures `sRGB` once and
  re-encode modulate-2x/refraction to gamma in shader; missing stock model overrides draw
  as rim-lit ghost (`Fbt/ParticleModel` `_MODE_GHOST`) while addon `.vmat`s port per shader
  (`hero.vfx` dissolve, `global_lit_simple` translucent); un-overridden model renderers
  fade with a depth pre-pass (`ikki_shura_afterimage.vpcf`); `RenderModels` poses pooled
  copies via legacy clips with per-copy `MaterialPropertyBlock` `m_MaterialVars` (Len
  dissolve); separate `ControlPoint.Model` from live `ControlPoint.ModelObject`; stamp
  external CP moves at step start after age advance so `< 0.01` s change-age afterimages
  emit.
- 2026-11-09 — `VmdlModelImporter` bakes `.vmdl` attachments as empty child bone
  transforms (`attach_sword`, `attach_sword1`) so runtime effects skip per-frame vmdl math;
  C_OP_SetControlPointsToModelParticles places attachment points during
  `ParticleSystem.Step` on a hidden posed model copy rather than at draw time; projectile
  effects set CP0 only at spawn so `ikki_e_main` stays bound to its ghost's sword.
- 2026-11-12 — Port `CreateOnModel` and `LockToBone` in full: ModelDoc hitboxes + skin
  weights on `IParticleModel`, live hidden-renderer bone poses via `IParticleModelObject`,
  underscore punctuation sanitization, reversed reflected winding, and lossless `ulong`
  4×ushort bone indices. (Rejected: generic bounds, frozen bind poses, duplicate clip sampling.)
- 2026-11-12 — Collect texture dependencies from effective `SpriteCard` layers as well as
  resource strings so omitted renderer defaults (`base_sprite`, `base_trail`) import from
  the Dota VPK instead of passing regex-only checks or using generic substitutes.
- 2026-11-29 — Optimize our C# particle runtime in place rather than wrapping VRF's
  OpenGL/Silk.NET renderer: shared streaming buffers, persistent zero-alloc worker pool
  (`VfxPlayer.Workers.cs`), `ParticleSystem.Reset` pooling + `VfxPlayer.Precache` warmup,
  zero-radius ribbon culling + sibling `RenderRopes.TryShareGeometry`, frustum culling,
  `SpriteCard.DynamicUniforms` / `SpriteCard.UpdateDynamicUniforms`, conditional
  `VfxRenderFeature` depth/opaque requests, `SpriteCard.CanBatch` ADD/LIGHTEN batching
  after ALPHA/MOD2X preserving `m_flDepthSortBias`, and mip LOD <= 2 in
  `Fbt/ParticleSpritecard`. (Mono Parallel.For: Task allocs/stalls; per-node pools:
  ballooned on 35-strike Zenitsu G; cross-effect ALPHA batching: broke sort order.)
- 2026-11-30 — VFX sound, particle lights & projected decals: implement `RenderSound` +
  `VfxSoundPlayer`, `RenderDeferredLight` / `ControlpointLight` (`ParticleLights.cs`) +
  pooled URP `VfxLightPlayer`, and `RenderProjected` + `VfxPlayer.Projected.cs` +
  `Assets/Fbt/View/Vfx/ParticleProjected.shader`, leaving only C_OP_RenderScreenShake in
  `VfxClosureAuditHelper.DefaultAllowedUnsupported`.
- 2026-11-28 — Projectile visuals (`UnitViews`, `AbilityVisual`,
  `Fbt/ParticleSpritecard`) match sim speed, steer over Fuyuki slopes via
  5-point median `MapNavGrid.GroundHeight`, use 16× anisotropic samplers, and
  set 3D screen-aligned orientation on
  `Assets/Art/Vfx/Resources/vfx/particles/main/masters/rin/rin_f/rin_projectile_self.vpcf.txt`
  (`RenderSprites`) &
  `Assets/Art/Vfx/Resources/vfx/particles/main/masters/rin/rin_f/rin_projectile_glow.vpcf.txt`
  (`RenderTrails`; `shortcut:` preserve across `VfxImporter` runs).
- 2026-11-29 — Native WC3 classic SD `.mdx` runtime + importer (`Assets/Fbt/Vfx/Wc3`:
  `MdxDefinition`, `MdxInstance`, `MdxParser`, `MdxInstance.EndCap`, `Wc3Vertex`,
  `Wc3MdxTests`) and `Wc3MdxImporter` (`Wc3CascReader` on `war3.w3mod`,
  `Wc3BlpDecoder` → `Assets/Art/VfxWc3/Resources/wc3`, `Assets/Art/VfxWc3/wc3_coverage.txt`):
  - **Runtime**: sequence-scoped keyframes, billboarded pivots, birth/stand/death,
    and 3-segment particle/ribbon emitters in `VfxPlayer`'s `GraphicsBuffer` via
    `Assets/Fbt/View/Vfx/Wc3Mdx.shader` (`VfxPlayer.Wc3UnitScale` `0.65f`, zero
    `GameObject`/`Mesh` allocs; rejected offline Shuriken prefabs).
  - **Ikki F & blade ribbon**: `supershinythingy.mdx` (`bone_016`/`bone_010`), burst
    (`bbb.mdx`, `tx_white2.mdx`, `ldqs_tx.mdx` `Effect.Stop` at 0.4 s for 2.0 s Death
    flipbook), `CombatBoostModifier.RefreshDuration` palm `avengermissile.mdx`
    (`bone_025`/`bone_016`) + 0.20 s `"walk"` `UnitViews.SpawnIkkiAfterimage` clones
    (rejected smeared `ikki_shura_afterimage.vpcf`), blink `white-qiquan.mdx`, and
    `Wc3RibbonTrail` / `VfxPlayer.BladeRibbon` / `UnitViews.ShowIkkiSwordRibbon`
    (`htyh2222.mdx` `bone_weapon` RIBB, `MdxFilterMode.Additive`,
    `attach_sword`..`attach_sword1` on `spell_channel_two`/`spell_channel_three`/`new_3`,
    `0.25 s` lifespan).
- 2026-12-03 — Unified WC3 ribbon core & faithful WC3 Classic SD rendering (`Wc3RibbonStrip.cs`,
  `Wc3RibbonTrail`, `MdxDefinition`, `MdxParser`, `MdxInstance`, `MdxInstance.Emitters.cs`,
  `VfxPlayer.Wc3.cs`, `Wc3MdxImporter`, `UnitViews.Ikki.cs`, `UnitViews.Masters.cs`,
  `Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `Wc3MdxSpecTests`):
  - Merged `Wc3RibbonTrail` and `MdxInstance` ribbon simulation onto shared `Wc3RibbonStrip.cs`
    (constant WC3 vertex alpha across `u = 0..1`, sliding tail cutoff incl. sole-segment live head,
    live-head commit on stop, teleport + `MdxInstance.BreakRibbons` / `VfxPlayer.Effect.BreakRibbons`
    breaks incl. Ikki F palm ribbons, stationary pause anchors without UV compression, curved
    Hermite live-head stability, post-animation `VfxPlayer.BladeRibbon.BeforeStep` sword sampling;
    rejected keeping two diverging ribbon simulators, full-length `(1 - u)` double-fade, and
    `0.85..1.0` tail-edge fade once additive `sqrt()` noise amplification was removed).
  - Match authoritative `War3.exe` (Warsmash / `mdx-m3-viewer`) Classic SD rendering & MDX spec: direct
    `tex.rgb * color.rgb` Linear blending with mip LOD `<= 2.0` clamp (preventing flipbook bleed and sparse
    `A = 0` sand-grain smearing into opaque fog at high mips), `< 0.02` alpha discard on
    `MdxFilterMode.Modulate` / `MdxFilterMode.Modulate2x`, and `SrcAlpha, One` on `MdxFilterMode.Additive` /
    `MdxFilterMode.AddAlpha`, `0.70 + 0.30 * saturate(dot(N, L))` Lambert shading on `Unshaded = 0`,
    1-bit cutout (`Blend One Zero`, depth write on, `alphaClip = 0.75`) on `MdxFilterMode.Transparent`,
    `Wc3DrawCommand.CompareSortOrder` (`Wc3DrawCommand.IsOpaque` before translucent, then per
    `Wc3DrawCommand.PriorityPlane` all translucent geosets and emitters sorted together by
    `Wc3DrawCommand.FilterMode` so `MdxFilterMode.Additive` / `MdxFilterMode.AddAlpha` shockwaves draw over
    `MdxFilterMode.Blend` smoke), forced step (DontInterp) evaluation on KP2V/KRVS
    visibility tracks, `0x2` scaling vs `0x4` rotation on `DontInherit*`, WC3 X-locked billboarding
    (`scale.Z *= -1` + `+Y → negCamForward` with `SO(3)` rotation tracking),
    `MdxInstance.UnitScale`-only PRE2 head quad sizing (`VfxPlayer.Effect.SetUniformScale` when resizing
    pure-particle effects), PRE2 tail width from spawn X-axis world scale (`nodeScale.X * MdxInstance.Scale * MdxInstance.UnitScale`)
    with unnormalized camera cross-product foreshortening, coupled single-particle
    Both-mode head + tail rendering, WC3 2D gimbal `Ry * Rx` cone sampling (eliminating `+Z` pole clumping),
    upright `positionOnly: true` hero chest hits in `UnitViews.Ikki.cs` (`1.60×` hero scale) and
    `1.92×` Ikki F hand effects, and non-destructive `Wc3MdxImporter.RunImport` (`overwriteExisting: false`,
    `TextureImporterNPOTScale.None`). (Rejected `sqrt(tex.rgb) * 1.35` / `pow(baseRgb, 0.55)` / `MdxFilterMode.Blend`
    black-ink alpha boosts: amplified noise or turned soft ground cracks pitch black; rejected putting
    `Wc3DrawCommand.IsEmitter` before `Wc3DrawCommand.FilterMode`: buried `MdxFilterMode.AddAlpha` geoset rings under
    `MdxFilterMode.Blend` smoke; rejected stripping `MdxInstance.Scale` from PRE2 tail width: broke tail length-to-width
    aspect ratios into 1-px needles; rejected scaling PRE2 head quads by `MdxInstance.Scale` or normalizing the tail
    cross product: inflated dust/water plumes into opaque walls obscuring heroes.)
- 2026-11-29 — Unified presentation time scaling (`ViewClock`,
  `VfxPlayer.UnitClockResolver`, `Effect.BindClock`, `SceneModelObject.UnitTimeScale`,
  `UnitViews.PlayOut`, `ViewClock.ScaledCrossFade`, `ViewClock.ApplyBulletTimeAudio`,
  `ViewClock.GlobalTimeScale`): bind `.vpcf`/`.mdx` effects, `Entry.ActionRemaining` /
  `MasterLoadoutView.KiritsuguHideRemaining`, `AnimationState.speed` (dividing out
  `Unit.TimeScale` + `Unit.ResourceGainMultiplier`), 1500 Hz `"Audio"` low-pass, 60 Hz
  shake, `MapSky`, and `_FbtMapTime` to sim clocks while keeping `FollowCamera` viewer
  controls on `Time.unscaledDeltaTime`. (Rejected: raw `AudioSource.pitch = scale` growl.)
- 2026-12-01 — Hero FBX files live in `Assets/Art` beside either `.fbtmodel.json`
  (Unity-native manifest + `.png` from NeoDex `Export to Unity?`, preserving non-uniform
  bone scales without `.vmat` or Dota visibility bones) or legacy `.vmdl`/`.vmat`/`.png`;
  `VmdlModelImporter` reads clip ranges, `Bodygroups`, and textures at `1 u = 1 cm`
  (`WorldScale`), applies vmdl ModelModifier_ScaleAndMirror (heroes stand 2.2–2.4 m;
  raw FBX varied 1.9–3 m), and slices animation-only FBX using actual take metadata and
  first-frame offset in OnPreprocessAnimation (2026-11-11). (Source2Viewer → glTF:
  redundant; raw FBX `Renderer.m_Enabled`: blends across CrossFade and conflicts with
  mesh hiding.)
- 2026-11-08 — Legacy `Animation` component for hero clips: crossfade over outgoing
  `fade_out_time` (not fixed 0.15/0.05 s) and per-state speed with no controller assets
  since sim drives position without root motion. (Mecanim / Playables: extra asset or
  mixer upkeep until layer blending is needed.)
- 2026-12-01 — URP Lit opaque by default on hero models (accidental F_ALPHA_TEST flags in
  addon `.vmat`s ignored); when a unit fades (`alpha < 1`, e.g. stealth or
  `ItemId.VanishStep`), `UnitViews` swaps at runtime to cached
  `Assets/Fbt/View/Resources/HeroTranslucent.shader` (UniversalFragmentPBR, 1:1 URP Lit
  lighting) paired with a whole-unit depth pre-pass in `HoverOutlineRenderFeature`
  (`Assets/Fbt/View/HoverOutline.shader` Pass 4) and restores opaque materials and shadows
  at `alpha = 1`. (Duplicate `_trans` assets: unnecessary; `Fbt/ParticleModel`:
  `SampleSH * 0.4` dimmed/warmed heroes vs URP Lit and per-mesh pre-pass double-blended
  multi-geoset seams.)
- 2026-12-04 — `Assets/Fbt/View/Vfx/ParticleModel.shader` (`_MODE_DISSOLVE` and non-additive
  `_MODE_TEXTURED`) uses URP UniversalFragmentPBR (`metallic = 0`, `smoothness = 0`,
  `_MAIN_LIGHT_SHADOWS*`, `_ADDITIONAL_LIGHTS*`, `_FORWARD_PLUS`, MixFog) matching
  `Assets/Fbt/View/Resources/HeroLitTwoSided.shader` / `Assets/Fbt/View/Resources/HeroTranslucent.shader`
  1-to-1 so afterimages and model VFX receive shadows, night streetlights, and fog instead of
  glowing orange in sunset shadows; additive VFX (`BlendMode.One`, `_DstBlend == 1`) keep
  unshadowed neutral light without fog. (Separate afterimage shader: duplicates `_GlowColor`
  and per-mesh depth pre-pass and leaves `VfxModelDrawer` model effects unshadowed.)

## HUD, camera & controls

- 2026-12-02 — Dota ability-slot ordering (`Q W E D F R T G` = slots `0..7`): moved D to slot `3`,
  F to slot `4`, and R to slot `5` across `Loadouts.Slots`, `GameSettings.DefaultSlotKeys`,
  `GameSettings.DefaultSlotBinds`, `GameSettings.GetSlotLabel`, `CodexCatalog.BuildMasterKit`, and
  `GameHud.uxml`, with a one-time `PlayerPrefs` migration (`GameSettings.KeySlotOrderDotaV1`) that rotates
  saved binds and per-slot `CastMode` values for slots `3..5` once without clobbering custom binds.
  `Unit.Abilities` indices, `Ability.CastFrom`, `Ability.ActiveForm`, `Ability.OverrideSlotForm`,
  and snapshot/order ability indices stay unchanged. (Earlier `Q W E R D F T G`: put R in the 4th
  slot instead of the 6th Dota ultimate position.)
- 2026-11-28 — Free camera by default (`FollowCamera`, `GameSettings.CameraLock` off,
  one-time `GameSettings.KeyCameraMobaV1` `PlayerPrefs` migration), `CursorLockMode.Confined`
  in active unlocked play, 20 px `GameSettings.DefaultEdgePanWidth` across uncaptured HUD
  edges, and Space/Y (`ActionBinding.CameraCenter`, `ActionBinding.CameraToggle`) to
  center/lock. (2026-11-08 locked default: hid distant Fuyuki cliffs/shops/zones.)
- 2026-11-08 — Camera shake follows Blizzard.j CameraSetEQNoiseForPlayer:
  up to `2 × magnitude` game units, sampled at 60 Hz on `ViewClock.GlobalTimeScale`
  (updated 2026-11-29 from per-frame `Time.time`), own player only (`FollowCamera.Shake`).
- 2026-11-09 — Split UI Toolkit MOBA HUD (`GameHud.uxml`, `GameHud.uss`, `GameHud`,
  `MatchMenu`, `HeroPanel` built from `Loadouts.Slots` + `AbilityVisual` + `Ability.CastFrom`
  + `Simulation.ActiveForm`, `UnitBars`, and `GameNet.PreviewSpeed`), replacing connection
  IMGUI and keeping F10 sandbox controls out of combat panels; cast progress reuses the
  full-icon clockwise radial reveal tinted green without textures/shaders; directional UI
  navigation is confined to lobby and open menus so W in combat never focuses Q's tooltip
  (retaining Tab and pointer hover). (Monolithic Ikki-hardcoded HUD: duplicated Core logic.)
- 2026-11-09 — Local host `GameNet.PreviewSpeed` scales Unity time and FishNet tick rate
  together, resetting when a remote peer joins, the host stops, or the HUD disables. F10
  local testing spawns enemies and switches control on `GameNet` (or via solo-preview hero
  cards) while preserving real teams, cutting pending inputs by sequence, scaling
  interpolation time, and restoring the home hero when a remote player connects (2026-11-10).
- 2026-11-27 — Port `fate-standalone` 8-tab `SettingsMenu` (`GameSettings`,
  `MusicPanelView`, `MusicLibrary`, `GameAudioManager`, `NativeFilePicker`, `InputBind`,
  `BindMouseButton`, `CastMode`, `Ability.AreaHint`, `GameSettings.UiScale` via runtime
  `PanelSettings` clone), preserving legacy `PlayerPrefs` keys and snapshotting/restoring
  runtime URP (`renderScale`, `msaaSampleCount`, `shadowDistance`, SSAO) on Play exit so
  `PC_RPAsset.asset`, `PC_Renderer.asset`, and `Panel.asset` stay clean. Extended
  (2026-11-28) `InputBind` + per-slot `CastMode` (`CastMode.Normal`,
  `CastMode.Quick`, `CastMode.QuickRelease`) to items 1–6, `ActionBinding.AttackMove` (`GameSettings.AttackMoveCastMode`), `ZenitsuW`,
  `ZenitsuComboDash`, and `ActionBinding.SelectHero` (F1) / `ActionBinding.SelectMaster`
  (F2) / `ActionBinding.SwitchControl` (Tab), fixing `PlayerPrefs.HasKey`,
  `GameSettings.RightClickCancelsAim`, `Application.runInBackground`,
  `mainLightShadowmapResolution`, and `MusicLibrary.BaseVolume` (0.5). `shortcut:`
  unimplemented standalone toggles (quick-buy, box-select, mana, minimap side, chat,
  localization, voice) omitted.
- 2026-11-27 — MOBA HUD overhaul (Phases 1–4): polymorphic contracts
  (`ResourceBarState`, `Ability.EffectiveCombatLevel`, `Ability.DamageKind`,
  `Ability.CastDisplayValue`, `Ability.ActiveWindowFraction`, `Ability.AltSlotAbility`,
  `Simulation.QueuedCountForSlot`, `HudModifiers.Collect` in `AbilityVisuals.cs`),
  `ClientOrderQueue` sub-tick buffering, `GameHud.LateUpdate` projection,
  `Assets/Fbt/View/Resources/Hud/ikki_top.png` & `zenitsu_top.png` combo cards,
  `SimEventKind.AttackClash` (2026-12-01 equal-LVL clash vs unequal-LVL pierce split) +
  `SimEventKind.DefenseBlocked` / `SimEventKind.DefenseParried` /
  `SimEventKind.DefensePierced` callouts, mesh-bound `UnitViews.TryGetHudAnchor`,
  `Unit.Facing` & `DefenseModifier` arcs, `UnitBars` (`Ability.HasTargetMark`,
  `GameSettings.ShowCombatText`, `left`/`top` + USS `-50% -100%` centering instead of
  inline `translate`), `DuelTopBar`, and `HeroPanel` charge-restore ring (`Ability.ChargeCooldown`
  clockwise sky-blue perimeter ring inside `AbilityProgress` + `.slot-charge-cd` pill while
  recharging with charges remaining, 2026-12-01).
- 2026-11-29 — Port `fate-standalone` HUD chrome & MainMenu (`HudChrome.cs`
  `ChamferFrame` / `GradientBar` / `SealPipsView`, `HudMinimap`, `DuelTopBar`,
  `HeroPanel`, `MatchMenu`): procedural octagonal frames, glossy vitals + 250/1000-HP
  ticks, segmented seal pips, Arena/UBW/AOTK minimap switcher (LMB pan / RMB move),
  3-column dock (Master strip, Hero stats + 42×42 radial buff sweeps + Combo medallion,
  Grail/Market + 3×2 inventory + Shop flyouts), and Servant/Master pick cards keeping all
  `fbt_unity` systems. `shortcut:` 2D `HeroVisual.PortraitTexture` instead of 3D
  RenderTexture; chat omitted.
- 2026-11-30 — Codex & Kit Inspector (`CodexPanel`, `CodexCatalog`, `KitInspectorView`):
  host the Main Menu hero/master/item encyclopedia derived directly from live Core/View
  definitions (`Loadouts`, `HeroData`, `AbilityVisual`, `ItemCatalog`) so balance/kit
  changes update automatically. (Hand-maintained static docs/tables: drift from code.)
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
    `Assets/Fbt/View/GameHud.Overlays.cs`, `WorldScale.ToWorld`).
- 2026-11-29 — World LMB unit selection & read-only foreign unit inspection (`PlayerInput`,
  `HeroPanel`, `GameHud`, `UnitViews`, `DuelTopBar`): decouple world LMB picking from
  `GameNet.CanPreview` and `PlayerInput.ControllingMaster` (click own hero/master to
  switch via `PlayerInput.SetControllingMaster`, or any other unit for
  `PlayerInput.InspectedUnitId` without losing control); keep `HeroPanel` open across
  fog/invisibility/death freezing last-seen HP/stats/items while hiding live buffs,
  resources, and enemy cooldowns outside preview.
- 2026-12-05 — F10 drawer ergonomics & Talents-to-Heroes layout (`GameHud.uxml`, `GameHud.uss`,
  `MatchMenu.cs`, `MatchMenu.Drawer.cs`, `GameHud.cs`, `ScoreboardPanel.SetDrawerOpen`, `TalentTreePanel`):
  - Move per-hero talent controls from the Match tab into Heroes with tier-colored buttons, live
    unlocked/currency counters, and a direct Tree toggle; update `TalentTreePanel` for the
    commanded/inspected hero in solo preview so selecting an enemy hero opens and edits its tree.
  - Compact the pinned quickbar (Restore + WTF chip on one row, inline segmented time speed), group
    tab contents into dark cards (`308 px` drawer keeping right edge `332 px < 340 px` clear of the
    centered `920 px` `TalentTreePanel`), place 2-column hero switcher chips at the top of Heroes,
    replace Dummy defense/level/sector popups with 1-click segmented controls, separate
    `TrainingDummyState.EnemyCombatLevel` alongside Hitboxes (since it applies even with Smart Dummy
    off), and shift `ScoreboardPanel` dummy DPS card beside the open drawer (`342 px`) instead of
    hiding behind it. (Rejected: widening drawer past `312 px`, which would overlap `TalentTreePanel`.)
- 2026-12-05 — Shirou Projection ("Trace On") workshop modal redesign (`ShiroProjectionPanel.cs`, `GameHud.uss`):
  - Replace the plain scrolling vertical list and inline-styled cards with a bespoke Emiya Shirou
    two-column workshop (`920 px` `ChamferFrame` inserted before `#menu` like `TalentTreePanel` so
    F10 stays accessible beside it): steel-obsidian + Trace Cyan magic circuits + Unlimited Blade
    Works forge copper/amber palette, `Painter2D` interlocking UBW clockwork gears & circuit traces,
    Shirou portrait + stage/discount pills + live `SealPipsView`, zero-scroll symmetric item grid
    (`3×3` Base Shop, `2×2` Black Market, `3×1`/`2×1` Special + Relic), and a right-hand Structural
    Analysis blueprint inspector with dynamic radial progress reticle. (Rejected: keeping a 4-column
    scrolling grid with orphan rows and a narrow bottom text strip.)
- 2026-12-05 — Shirou F strict unit targeting & sword flight/carry/clash/homing VFX rework
  (`MasterShiroBarrage.cs`, `shiro.kv.txt`, `VespaT.cs`, `PlayerInput.cs`, `PlayerInput.Overlays.cs`,
  `AbilityVisuals.Masters.cs`, `ShiroTraceFx.shader`, `ShiroWeaponMeshes.cs`, `UnitViews.Shiro.cs`,
  `MasterShiroTests.cs`):
  - Make `ShiroSwordBarrage` Self-Orbit (Stage 5+) and Enemy-Homing (Stage 7, `<= 900` u) strictly
    unit-targeted: remove the `180` u self-proximity and `120` u enemy-proximity ground-click fallbacks,
    enable `Ability.AllowsOptionalUnitTarget` from Stage 5+, override `Ability.CanTarget` on
    `ShiroSwordBarrage` and `VespaT`, and drop the hardcoded enemy-only filter in `PlayerInput`
    optional unit targeting (plus allow own-team protected picks in `PlayerInput.Overlays.cs` and
    center range checks on the owner hero via `Ability.CenterRangeOnOwnerHero`). Ground clicks near
    own hero or an enemy always fire the directional `ShiroCastMode.Point` barrage.
  - Rework `ShiroTraceFx.shader` & `UnitViews.Shiro.cs` sword visuals: replace wide white speed-wake
    cones with a slender trailing comet-tail mesh (`0.14 m` half-width behind mid-blade/hilt, zero
    outline walls) so the faceted 3D steel sword stays crisp in flight; physically embed pinned carry
    swords (`AttackId < 0`, `0.56 m` into torso) and Stage 7 clash-slow swords (`AttackId >= 0`,
    `0.36 m` / `0.30 m` into dasher/projectile with lateral fan spacing, straining vibration, braking
    crescent, and wide outward-spraying grinding sparks in `ShiroWeaponMeshes.FxModeClashFlare`,
    removing speed-wakes from latched swords); and add `ShiroSwordBarrage.CueHomingSwordHit`,
    `ShiroWeaponMeshes.FxModeImpactBurst`, and `ShiroWeaponMeshes.FxModePierceSlash` for directional
    3D pierce + shatter bursts on linear, pipe, clash, and golden homing hits.
  - Strengthen Stage 7 clash-slow & orbit intercept reliability (`MasterShiroBarrage.cs`,
    `shiro.kv.txt`): raise `ShiroSwordBarrage.ClashSlowPerSwordPct` from `20%` to `30%` per latched sword (floor `5%`,
    i.e. `70% / 40% / 10% / 5%` speed across 1–4 swords), clamp latched push vectors so trailing
    angles never accelerate an enemy attack forward while capping multi-sword pushback, and raise
    orbit interceptor speed (`2800` → `3800` u/s) with `0.07 s` stagger and velocity lead-aiming so
    all 4 swords catch fast dashes head-on. (Rejected: keeping wide wake cones, floating `40 cm`
    surface gaps, or weak `-20%` slow that failed to halt fast dashes.)

## Map & navigation

- 2026-11-27 — Port Fuyuki (`Assets/Scenes/Fuyuki.unity`, `FuyukiMap.prefab`,
  `FuyukiTreeInstance` `MaterialPropertyBlock` tints, 13 `Fbt/Map/*` shaders,
  `WorldScale.MetersPerUnit` `0.01 / 0.0254` Z-reflected import,
  `SampleScene.unity` `MapWorld.Current` null fallback) as editable assets
  rather than Terrain, baking `Assets/Data/Resources/Maps/fuyuki.nav.bytes`
  via `FuyukiNavBaker`.
- 2026-11-30 — Editable procedural Fuyuki builders & clean heightmap
  (`FuyukiGroundBaker`, `FuyukiNWTerracesBuilder`, `FuyukiChurchRedesignBuilder`,
  `FuyukiSouthRiverBuilder`, `FuyukiSWParkBuilder`, `FuyukiRyuudouBuilder`,
  `FuyukiEmiyaBuilder`, `FuyukiCastleRoadBuilder`, `FuyukiNorthParkBuilder`,
  `FuyukiNortheastBuilder`, `FuyukiDistrictUtils.BuildBench`,
  `FuyukiStairsBuilder.Flights`, `FuyukiWorldPolishBuilder.RebuildAll`,
  `FuyukiNavBaker`, `MapNavigationTests`): rebuild districts, retaining walls,
  enclosed staircases, widened 13 m South Mion canal + pedestrian bridge/buoys,
  Emiya Residence, Castle Approach causeway, North Park/bridges, NE Shinto/port
  apron, and OutskirtsPort_m554 crane z-fight inset as deterministic editable
  meshes on normalized `2.56 / 3.84 / 5.12 / 7.68 m` plateaus while disabling
  legacy Dota clutter (`ArenaBase.prefab`); fix `FuyukiNavBaker` heightmap
  seams by dropping per-vertex overhang max stamping and adding a 1-cell trench
  bridge across 32 u seams.
- 2026-11-30 — Fuyuki URP Forward+ night lighting & ground decals
  (`FuyukiMap.prefab`, `MapSky`, `FuyukiDecal.shader`, `FuyukiImporter.Assets.cs`):
  enable `_EMISSION` + `MaterialGlobalIlluminationFlags.RealtimeEmissive` on
  lantern/lamp glow materials registered in `MapSky`, calibrate `MapNightLight`
  ranges against URP inverse-square falloff while pruning overlapping micro-lights
  to stay under Forward+'s 256-light cap (`<= 248` active), and replace URP Lit
  premultiplied specular on the 11 overlay ground materials with
  `Assets/Fbt/View/Map/Shaders/FuyukiDecal.shader` (preserved on re-import in
  `FuyukiImporter.Assets.cs`) so petals and puddles stop rendering milky quads
  in fog and respect `FogOfWarView`.
- 2026-11-29 — Fuyuki, URP & Core/View perf overhaul (`FuyukiMapOptimizer`,
  `Assets/Fbt/View/Map/Shaders/FbtMapCommon.hlsl`, `FuyukiBuilding.shader`,
  `Tinted.shader`, `FuyukiGround.shader`, `MapWorld`, `MapSky`,
  `Assets/Settings/PC_RPAsset.asset`, `Simulation.IssueMove`):
  - **URP & Map**: fix SV_POSITION screen UVs + SRP Batcher CBUFFERs across 12
    map shaders + Early-Z in `Tinted.shader`, half-res depth SSAO (dropping
    `m_RequireOpaqueTexture`), 2 shadow cascades; merge building submeshes into
    vertex palettes (`_MapNightShare`), chunk `poles_and_wires` & trees
    (`MeshRenderer` `4,757 -> 732`, draws `3,612 -> 1,338`), OBB + Bayer dither
    `MaterialPropertyBlock` occluders, and `MapNavGrid.ZoneArena` night light
    culling (keep readable `.asset` meshes and RGBA `tex_066.png`).
  - **Core/VFX**: O(1) `IkkiD.Of` / `IkkiT.Of` / `IkkiFF.Of` / `IkkiR.Of` /
    `AbilityVisual.BoostOf`, `Simulation.IssueMove` & `MapNavGrid.TraceSegment`
    fast-paths, scissored hover blit, `>= 96` `VfxPlayer` worker threshold, and
    pooled `ParticleBuffer` columns.
- 2026-11-30 — Map navigation, exact analytical DDA & movement recovery
  (`MapNavGrid`, `NavPathfinder`, `Simulation`, `SimulationOrders.cs`,
  `FuyukiNavBaker`, `MapNavigationTests`, `CombatSystemsTests`):
  - Immutable `MapNavGrid` (`GameNet.ActiveNav`, `Simulation.Nav` 3000 u
    fallback), `MapNavGrid.MaxStepHeight` (48 u), `MapNavGrid.WallMargin`,
    `MapNavGrid.ZoneArena` / `MapNavGrid.ComponentId` (`MapNavGrid.NearestFree`,
    `MapNavGrid.NearestFreeInComponent`), `MapNavGrid.ClampBlink`, narrow
    stair-only plateau crossings (`FuyukiStairsBuilder.Flights`, `jp_river_banks`,
    `o_jp_ryuudou_gate` `loPad` 24 u, `extra_stairs`), directional off-map ray
    goals via 4-connected border BFS (`MapNavGrid.IsExterior`,
    `MapNavGrid.ResolveMoveGoal`), and capped A* detours (`1.5×` + 4 cells).
  - Replace `16`-unit discrete step sampling in `MapNavGrid.TraceSegment` with
    exact 2D grid DDA + analytical slab/corner-circle clipping and buffered
    smoothing (ground dashes end as `DashEnd.Completed` vs `DashEnd.Collide`;
    `MapNavGrid.ClampPointInCell` stays strictly inside open cell borders);
    preserve start/goal cell centers during `NavPathfinder` smoothing, raise A*
    node cap to `65536` (`> 24352` Fuyuki cells), and replace mid-path waypoint
    skipping in `Simulation` with automatic repathing, corner sliding, and
    tangent sliding around stationary solid hulls (stopping cleanly on direct
    clicks onto an occupied hull). (Rejected: shrinking `MapNavGrid.WallMargin`
    or increasing discrete ray samples.)
- 2026-11-29 — Sight, Fog of War, status FX & snapshot perf (`MapNavGrid`,
  `FogOfWarView`, `HudMinimap`, `GameHud`, `UnitBars`, `HudModifiers.Collect`,
  `ClientPrediction`, `RemoteInterpolation`, `SnapshotChunks.Split`,
  `MdxInstance.SetTransformDeferred`, `Assets/Fbt/View/Resources/SelectionRing.shader`):
  - Tall-wall `MapNavGrid.NavSightBlocked` (`MapSurfaceRole.IsOccluder`), DDA
    `MapNavGrid.HasLineOfSight` (`MapNavGrid.CliffSightHeight` `118` u,
    `closeMelee`, `MapNavGrid.NavTree`, wards, `RoundState.ZoneCenter`),
    `TextureFormat.R8` `FogOfWarView` (`MapNavGrid.StampSightMask`,
    `MapNavGrid.StampCircleMask`, `Simulation.HasTeamSight`, `Effect.Hidden`) in
    `HoverOutline.shader` Pass 3 + `#if defined(_SURFACE_TYPE_TRANSPARENT)` water
    in `FbtMapCommon.hlsl`, and Pass 2 `UnitViews.StatusFx.cs` (`Unit.LastDamagedTick`).
  - Cache cell-center heights and skip unoccluded quadrant rays via AABB prepass
    in `MapNavGrid.StampSightMask`; gate `FogOfWarView` 30 Hz stamps on quantized
    vision signatures with shrinking dirty rects; gate `HudMinimap` fog uploads on
    `FogOfWarView.TextureVersion` (`FogOfWarView.SampleMinimapRect`), hash
    `HudMinimap`/`GameHud` `Painter2D` overlays before dirtying, skip unhovered
    tooltip builds in `HudModifiers.Collect`, reuse stream readers and in-place
    `Modifier` instances on snapshot reads, and keep `SelectionRing.shader`
    SRP-Batcher compatible via cached shared materials. (Rejected: DepthOnly
    passes on Fuyuki opaque map shaders while URP Depth Priming is off, which
    would double opaque draws vs hardware depth copy.)
- 2026-12-01 — Two-sided hero materials (`Assets/Fbt/View/Resources/HeroLitTwoSided.shader`,
  `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `Assets/Fbt/View/HoverOutline.shader`,
  `VmdlModel.TwoSidedMaterials`, `VmdlModelImporter`):
  - Single-sided models keep URP/Lit default back-face culling; materials marked
    two-sided in `.fbtmodel.json` (WC3 MDX TwoSided exported by NeoDex) or `.vmat`
    (F_RENDER_BACKFACES 1, e.g. Vespa) use `Assets/Fbt/View/Resources/HeroLitTwoSided.shader`
    so backfaces and mirrored WC3 geosets flip their world normal instead of shading
    pitch black under URP/Lit. `HeroTranslucent.shader` and `HoverOutline.shader`
    Pass 2 / Pass 4 match two-sided culling and backface normal flipping.
    (Rejected: setting `_Cull = 0` on stock URP/Lit alone, which omits VFACE normal
    flipping and leaves mirrored cape halves dark.)
- 2026-12-02 — MOBA chase-to-cast for unit-targeted spells and items
  (`Ability.UnitCastRange`, `Unit.PendingCastAbilityIndex`, `Unit.PendingCastTargetId`,
  `Unit.HasPendingCast`, `SimulationOrders.cs`, `SimulationItems.cs`,
  `SimulationItems.Deployables.cs`, `SimulationState.Units.cs`, `PlayerInput.cs`):
  - Separate unit-target eligibility (`Ability.CanTarget`) from cast distance
    (`Ability.UnitCastRange`) so out-of-range unit-target orders (`LiShuwenW`,
    `LiShuwenR`, `ZenitsuT`, `IkkiBookDash` Book E, and `ItemId.PigBrick`) chase the
    target via `Simulation.IssueMove` and automatically start the cast once within
    `Simulation.SeenPosition` range, instead of failing with a client-side out-of-range
    rejection. Chasing preserves invisibility and spends no cooldown/charges until cast
    start, cancels on `OrderKind.Move`/`OrderKind.Stop`/stun/silence/target loss/book
    close, and serializes `(Unit.PendingCastAbilityIndex, Unit.PendingCastTargetId)` alongside
    existing `Unit.PendingItemSlot` state in snapshots. (Rejected: client-side fake move polling
    that breaks prediction/buffering and drifts under latency.)
- 2026-12-02 — Li Shuwen F counter stance & stationary horizontal tornado (`LiShuwenF.cs`,
  `Ability.TryInterceptDamage`, `SimulationCombat.cs`, `UnitViews.LiShuwen.cs`):
  - Intercept enemy damage at the entry of `Simulation.ApplyDamage` (before HP mutation) via
    `Ability.TryInterceptDamage` so `LiShuwenF` counters any enemy damage source (auto-attacks,
    dashes, projectiles, or direct spells), negates the triggering damage, and blocks only same-tick
    stun/knockback follow-ups via `Ability.BlocksSameTickCounterHit` without granting invulnerability.
    The 0.30 s strike freezes the enemy via `Unit.BaseTimeScale` (`0.0001f`) + `StunModifier` while
    Li Shuwen's `cqq` continues to its look-down/coat-billow frame (`2.52 s` at `2.8x`), and the 1.0 s
    stationary horizontal tornado (`zk_ms_lj_h.mdx.bytes`, lightning emitters stripped) spawns at fist
    range and ticks independently in `Ability.StepAlways` so Li Shuwen can act immediately once it
    launches while any enemy in its corridor is pushed along `LiShuwenF.TornadoDir` respecting
    `MapNavGrid.TraceSegment`. (Rejected: invulnerability during `LiShuwenFStage.Windup`/`LiShuwenFStage.FrozenHold`,
    which showed a golden invuln badge; moving projectile tornado.)
- 2026-12-02 — Solo training lobby enemy selection, default infinite-HP dummy & F10 drawer
  (`TrainingDummyState.InfiniteHp`, `GameNet.SelectedTestUnitId`, `GameNet.QueueOrder`, `GameNet.Training.cs`,
  `PlayerInput.CanCommandInspected`, `HeroPanel`, `DuelTopBar`, `UnitBars`, `MatchMenu.Drawer.cs`):
  - Keep `ClientPrediction.OwnUnitId`, `FogOfWarView`, `DuelTopBar` sides, `UnitBars` team colors, and
    `TrainingDummyState.ControlledUnitId` anchored to the player's own hero while routing LMB-selected enemy
    hero/master orders through per-unit local `ClientOrderQueue` buffers inside `GameNet` server ticks gated
    strictly on solo host (`GameNet.CanPreview`), leaving `Order` and `InputPacket` wire formats untouched.
  - Enable `RoundState.NoTimeLimit` and spawn a default `TrainingDummyState.InfiniteHp` enemy hero `400` u
    in front of the player on solo lobby start; `TrainingDummyState.InfiniteHp` clamps damage at `1` HP in
    `Simulation.ApplyDamage` (never killing the dummy or ending the round) while recording full unclipped damage
    and yielding `TrainingDummyState.AutoFace` when the dummy has an active `Unit.MoveTarget`. (Rejected:
    switching `ClientPrediction.OwnUnitId` on LMB click, which flipped Fog of War, teams, and dummy ownership;
    spawning a separate non-hero dummy unit kind.)
- 2026-12-02 — Li Shuwen D Meditation passive & Q K-BW backdash-teleport recast (`LiShuwenD.cs`,
  `LiShuwen.cs`, `Loadouts.cs`, `AbilityVisuals.LiShuwen.cs`, `UnitViews.LiShuwen.cs`, `HudModifiers.cs`):
  - **Meditation (`LiShuwenD`)**: stored directly on the passive ability (`LiShuwenD.IsMeditating`,
    `LiShuwenD.StillTime`) instead of adding a new `ModifierTypes` entry so network modifier IDs stay
    unchanged and Meditation cannot be accidentally dispelled; activates after `0.5 s` stationary (`stand_delay`)
    and restores `50` HP/s via `Simulation.Heal`, clearing immediately on movement, forced displacement,
    cast, dash, knockback, stun, or `Unit.ArePassivesDisabled`.
  - **Q recast (`LiShuwenQRecast`)**: follows WC3 K-BW D (war3map.j Trig_K_UW_DActions / Trig_K_UW_D_DuangActions)
    using a `DashTerrainMode.Slide` + `DashParams.KeepFacing` 300 u backdash at 3000 u/s (`0.10 s`, `zj` clip,
    `LiShuwen/K-UW-DHB.wav`, natural-color translucent `UnitViews.SpawnIkkiAfterimage` trail matching K-BW's
    RGB 255/255/255 alpha-100 Ghost_Pak) so backing into a wall still completes cleanly, then teleports `100 u`
    in front of the struck enemy for a LVL 1 magical strike with `0.45 s` stun (`cc` clip, `qqqqq.mdx.bytes`
    chest VFX, `LiShuwen/K-UW-FHit.wav`, camera shake), while a stun mid-backdash cancels the teleport.
    (Rejected: instant blink without backdash, or cool-white R silhouettes on the K-BW backdash trail.)
- 2026-12-02 — Ground dashes pass through small obstacles while stopping at buildings & cliffs
  (`MapNavGrid`, `MapNavGrid.Dash.cs`, `MapNavGrid.NavDashPassable`, `MapNavGrid.TraceDashSegment`,
  `MapNavGrid.SettleDashPosition`, `SimulationDash.cs`, `FuyukiNavBaker`, `UnitViews.Vespa.cs`,
  `DashSmallObstacleTests`):
  - Keep normal walking and pathfinding (`MapNavGrid.TraceSegment`) unchanged so heroes still walk
    around street poles, vending machines, standalone trees, and low street props, while dashes
    (`DashTerrainMode.Stop` / `DashTerrainMode.Slide`, plus Vespa dash VFX clamping in
    `UnitViews.Vespa.cs`) sweep `MapNavGrid.TraceDashSegment` against a precomputed dash step mask.
  - `FuyukiNavBaker` separates small street props (`vending_machines`, `jp_cars`, `o_harincity_*`,
    central bridge flowerbeds, park/courtyard benches, lanterns, planters & low quay props,
    goals/monuments/kiosks/arch pillars) from solid structures and stamps
    `MapNavGrid.NavDashPassable` (bit 3 in FNAV v1 `flags`) only where removing small props alone
    yields flat connected `MapNavGrid.ZoneArena` ground, so even vending machines flush against
    house walls stay dash-passable without weakening the house wall behind them.
  - `MapNavGrid` also auto-classifies small isolated flat interior islands (`<= MapNavGrid.SmallObstacleMaxCells`
    and `<= MapNavGrid.SmallObstacleMaxSpan`, plus standalone `MapNavGrid.NavTree` trunks) while
    preserving `MapNavGrid.MaxStepHeight` cliff protection on every step, and `SimulationDash.cs`
    settles dashes that end inside a small obstacle via `MapNavGrid.SettleDashPosition` (verifying
    `MapNavGrid.TraceDashSegment` so settling never teleports across a building wall or cliff).
    (Rejected: deleting small props from walking nav, which would let units walk through vending
    machines and poles; rejected: pure post-hoc island sizing alone, which merged 6 of 9 Fuyuki
    vending machines into adjacent buildings.)
- 2026-12-02 — Vespa T (`VespaGuard`, `VespaGuardRecast`) projectile-only reflection, blocked-damage
  Shin feeding, and yellow-black hexagonal barrier (`ParryKind.ReflectProjectiles`,
  `Ability.EstimateDashHitDamage`, `Ability.EstimateProjectileHitDamage`, `UnitViews.VespaGuardPose.cs`,
  `war3mapimported/vespa_hex_shield.mdx`):
  - Added append-only `ParryKind.ReflectProjectiles` (`3`) so `VespaGuard` reflects frontal projectiles
    while stopping/blocking dashes and AoE/melee attacks without bouncing dashing enemies, and exposed
    side-effect-free damage estimation hooks (`Simulation.EstimateHitDamage`) queried only when a defense
    blocks/parries so `VespaD.AddShinChargeFromBlockedDamage` charges Shin without draining active Shin.
  - Rebuilt `ak_six1.mdx` into `war3mapimported/vespa_hex_shield.mdx` with `MdxFilterMode.Blend` on the
    main hex wall (`vespa_hex_wall.png`, obsidian-black translucent cells + golden edges) and
    `MdxFilterMode.Additive` on the pulsing accent hexes (`vespa_hex_glow.png`), because pure additive
    blending cannot render black panels. (Rejected: tinting additive `SIX.blp` yellow alone, which drops
    all black cells to transparent.)
- 2026-12-02 — Cancel unit-targeted casts without cooldown & resume chase on leash break (`Ability.CanCompleteCast`,
  `Simulation.cs`, `SimulationOrders.cs`, `LiShuwenW`, `LiShuwenR`):
  - Check `Ability.CanCompleteCast` each cast tick in `Simulation.StepUnit` and before spending cooldown in
    `Simulation.Complete`; when `LiShuwenW` or `LiShuwenR` loses target validity, visibility, or
    `LiShuwenW.LeashRange`/`LiShuwenR.LeashRange` during its castpoint (such as buffering `LiShuwenW` during
    `LiShuwenE` while knockback pushes the enemy past `350` u), abort via `Simulation.CancelCast`
    (`startCooldown: false`) so no cooldown or execute effects are spent while stun interruptions keep paying
    cooldown. If the target is still valid and visible outside `Ability.UnitCastRange` (leash break only),
    resume chase-to-cast (`Unit.PendingCastAbilityIndex` / `Unit.PendingCastTargetId`) to match Dota 2's
    motion-buffer behavior; if target/visibility is lost, drop the order cleanly. (Rejected: silently
    returning inside `Ability.Execute` after `Ability.ApplyCompleteCooldown`, or dropping the order when a
    visible enemy is merely knocked out of leash range.)
  - Allow order buffering (`Simulation.CanBufferOrder`, `SimulationOrders.cs`) during ability-driven action
    locks that do not set `Ability.BlocksOrder` (`LiShuwenR.Active`, `LiShuwenF.Active`) by splitting
    `Unit.HasModifierActionBlocker` from `Unit.HasActionBlocker` and keeping buffered orders across
    `LiShuwenR` teleports and `LiShuwenF` stance start (still blocking buffering on modifier locks such as
    `VespaComboHoldModifier`, and still clearing stale pre-proc orders on `LiShuwenF` counter teleport).
- 2026-12-03 — Vespa Red talent **Hwando** & full Vespa combat/presentation audit (`VespaTalents.Hwando`,
  `VespaHwandoD`, `VespaW.cs`, `UnitViews.VespaFx.cs`, `Ability.HasActiveForm`, `Ability.IgnoresStunDuringCast`,
  `Ability.IgnoresStunDuringDash`, `Modifier.Anchors`, `Simulation.IsEffectivelyStunned`, `Simulation.SyncAbilityDefense`,
  `VespaHwandoTests`):
  - Added `Ability.HasActiveForm` so passive slot D (`VespaD`) cleanly swaps to active `VespaHwandoD`
    (or `VespaTDash` under `VespaTalents.GungnirMastery`) without changing `Unit.Abilities` slot routing,
    and added generic `Ability.IgnoresStunDuringCast`/`Ability.IgnoresStunDuringDash` (used across both
    `SimulationOrders.cs` cast-start reaction checks and `Simulation.IsEffectivelyStunned`) so `VespaEStinger`
    casts and dashes cleanly through normal stuns. Removed the 1-HP death-save from `VespaTalents.Hwando` and
    dropped its unused lethal-damage hooks from `Ability`/`SimulationCombat.cs`.
  - Lowered baseline `VespaEStinger` and `VespaGuard` to LVL 2 and moved `ShinModifier.ShieldLevelBonus`
    (`+1`) and Shin stun-cleanse into `VespaTalents.Hwando`, while adding a LVL 1 cast shield
    (`VespaTalents.InstinctR1ShieldLevel`) on `VespaT` under `VespaTalents.Instinct`.
  - Audited and hardened Vespa edge cases: `Modifier.Anchors` on `VespaComboHoldModifier` (applied before
    hit damage so `ItemId.Kawarimi`, `SealShortTeleport`, and `ItemId.TohsakaTokiomi` cannot break or stun
    mid-combo), `Unit.IsTargetable` / `MasterState` guards on `VespaT`/`VespaQ`/`VespaEStinger` so downed or
    recalled Masters immediately return the harpoon to `VespaHarpoonState.InHand`, `Unit.LastBlinkTick` guard on
    `VespaF` movement stacks, `VespaW` defense `attackPosition`/hull settle, and split `VespaW.cs` +
    `UnitViews.VespaFx.cs` to remove `UnitViews.Vespa.cs`, `UnitViews.VespaHarpoon.cs`, and `UnitViews.StatusFx.cs`
    from `DocsFreshnessTests` legacy line-cap exceptions.
- 2026-12-03 — WC3 Classic SD `.mdx` spec audit & parity fixes (`MdxInstance`, `MdxInstance.Emitters.cs`,
  `MdxTrack.cs`, `MdxDefinition`, `VfxPlayer.Wc3.cs`, `Assets/Fbt/View/Vfx/Wc3Mdx.shader`):
  - Removed dynamic `det < 0` triangle-winding flip (`Source -> Unity` `(x, z, y)` reflection plus Unity
    `Cull Back` CW front-face already matches OpenGL/D3D8 CCW culling for both `det > 0` and `det < 0`),
    and tracked per-node signed scale + pure `SO(3)` rotation matrices instead of decomposing reflected
    `4×4` matrices so `DontInherit*` and `MdxNodeFlags.Billboarded` children under `MdxNodeFlags.BillboardedLockX` never mirror.
  - Aligned `MdxNodeFlags.XYQuad` particle top edge (`v = v0`) with `+velocity`, kept `HeadOrTail == Both`
    on a single particle with attached head + tail (`War3.exe` / Warsmash), separated `MdxInstance.UnitScale`
    (`VfxPlayer.Wc3UnitScale` `0.65f`, or `VfxPlayer.Effect.SetUniformScale` for pure-particle orbs like
    `li_shuwen_combo_gather.mdx`) from `MdxInstance.Scale` (WC3 unit scale) so particleEmitter2 head quads keep their
    WC3 world size (`pScale * unitScale`) instead of over-inflating smoke/debris density on scaled slam dummies
    (`HeraclesCharge`), supported `GLBS = [0]` static
    keys past `0` ms (`stampedemissiledeath.mdx`), gated animated ribbon alpha emission, seeded frame-0 camera
    basis via `MdxInstance.SetCamera`, kept `MdxNodeFlags.ModelSpace` PRE2 gravity unscaled in local space so
    `emitterMat` scales it once under bone KGSC, and matched `mdx-m3-viewer` `setupgroups.ts` (`934be23`) in
    `Wc3DrawCommand.CompareSortOrder` (opaque first, then `Wc3DrawCommand.PriorityPlane`, translucent geosets sorted
    by `Wc3DrawCommand.FilterMode` before emitters so `MdxFilterMode.Blend` panels/discs precede
    `MdxFilterMode.Additive`/`MdxFilterMode.AddAlpha` glows in `vespa_hex_shield.mdx`, `cf.mdx`, and
    `li_shuwen_yin_yang_aura.mdx`, while PRE2/RIBB emitters preserve authored file order as in
    `leidiandaoguang_huangbaise.mdx`).
  - Restored Ikki WC3 hand axes, body-matched hand scale & `IkkiFF` burst spawns (`UnitViews.Ikki.cs`,
    `UnitViews.StatusFx.cs`, `AbilityVisual.IkkiFFLaunchWaveEffect`): wrapped Ikki `bone_016`/`bone_025`
    with `+90°` local Z child attachments matching WC3 hand ref axes and body-matched
    `1.25 / VfxPlayer.Wc3UnitScale` (`1.923`) hand scale, removed premature `VfxPlayer.Effect.Stop` on
    `UnitViews.SpawnWc3ChestEffect` while keeping arena-tuned `1.60` chest scale as well as user-tuned `HeraclesCharge`
    slam (`2.23/1.55`, `2.30/1.65/1.65`) and `LiShuwenE` (`1.45` `nitu.mdx` at `80` WC3u offset, `0.80`
    wall `fuzzystomp.mdx`) scales, and added `IkkiFF` windup/launch `bbb.mdx` (`1.35`) + `chongfeng2.mdx`
    (`1.45`) bursts. (Rejected: non-existent `rb7 orange1.mdx`, flipping mirror-symmetric `zhanji-blue-shu.mdx`,
    or overriding arena-tuned Heracles/Li Shuwen ground scales with raw `war3map.j` numbers.)
  - Kept `Assets/Fbt/View/Vfx/Wc3Mdx.shader` on pure `tex.rgb * color.rgb` Linear blending with 4× anisotropic
    filtering and mip LOD clamped `<= 2.0` (preventing 4×4/8×8 flipbook and sparse-alpha grain smear).
    (Rejected: unconditional `pow(outAlpha, 0.72)` and ad-hoc near-black `MdxFilterMode.Blend` `smoothstep` boosts,
    which shifted gray/tan smoke or diverged from pure URP Linear blending.)
- 2026-12-03 — Li Shuwen T — One-Inch Punch (`LiShuwenT`, `LiShuwenTStanceModifier`, `SimEventKind.AbilityCue`,
  `Ability.PreservesMoveOnCast`, `Ability.OnOwnerOtherCastStart`, `UnitViews.LiShuwenT.cs`, `HudModifiers.LiShuwen.cs`, `LiShuwenTTests`):
  - Filled Li Shuwen's open T slot (ability index `8` in `Loadouts.LiShuwen`) with an original FGO Old Li Shuwen
    Extra Attack skill: instant `3.0` s unstoppable walk stance (`170` fixed speed and `Disarms => true` via
    `LiShuwenTStanceModifier`, preserving `Unit.MoveTarget` on activation via `Ability.PreservesMoveOnCast`,
    `35%` incoming DR, immune to normal dispellable stuns via `ISameTickStunGuardAbility` and knockbacks via
    `Ability.BlocksTargetKnockback`; disarmed enemy clicks walk smoothly toward the target without auto-attacking;
    cancels synchronously via `Ability.OnOwnerOtherCastStart` if another skill casts). Auto-triggers on enemy
    proximity (`105` u in `Ability.FollowAfterDashes`) or manual T recast (`Ability.TryInterceptCast`, kept lit in
    HUD via `Ability.CanUseInCurrentState`), smoothly closing to chest-contact distance (`86` u) during a `1.16` s
    charge (`0.56` s fist-plant & crimson charge holding `cqq` at `0.90` s while shrinking `tx_white1.mdx` arcs
    `0.56`→`0.04` into his knuckles, then `LiShuwenT.CuePunchJab` firing white `li_shuwen_t_jab_rings.mdx` shockwave
    rings on the tactile `+6 cm` jab at `1.03` s followed by a `0.60` s post-jab delay playing `cqq` `0.90`→`2.32` s
    as his arm lowers, gaze turns down, and coat settles to `0°`) followed by a 4-tick escalating (`15/20/25/40%`)
    LVL 2 piercing shockwave cone (`680` u) that shatters LVL ≤ 2 blocks, applies `4` `LiShuwenD` shred stacks, and
    blasts enemies back `580` u on tick 4 while `cqq` flares his coat open (`2.32`→`3.30` s) right on detonation before `UnitViews.PlayOut`.
  - Added generic `SimEventKind.AbilityCue` (tracked in `PredictedEventFilter` and routed through
    `IUnitLoadoutView`) instead of adding per-ability `*Seq` counters.
  - Authored a `LateUpdate` rigid-chain procedural slow upright walk (`UnitViews.LiShuwenT.cs`) over `stand`
    (resampling `Animation.Sample` every frame before applying the overlay to prevent paused/culled bone drift
    and `Invalid AABB`, expressive stride/arm/coat kinematics with `1.42` m stride length and procedural-pose
    afterimages via `UnitViews.SpawnIkkiAfterimage`), a 3-stage crimson energy-gather-into-sphere charge
    (`Assets/Art/Vfx/Resources/vfx/particles/custom/li_shuwen/li_shuwen_t_crimson_charge.vpcf.txt` inward trails →
    `li_shuwen_t_crimson_sphere.vpcf.txt` → `li_shuwen_t_crimson_core.vpcf.txt` + converging `tx_white1.mdx`
    arcs on right hand), and golden-white burst shockwave VFX (`li_shuwen_t_blast.mdx` forward-only variant of
    `vespa_thrust_impact_yellow.mdx` at fist + grounded `chongfeng2.mdx` + `cf2.mdx` + `dustwindfaster3.mdx` +
    `vespa_tremor_burst_yellow.mdx`). (Rejected: reusing hunched `walk` sprint clip, playing `cqq` `0.00`–`0.88` s
    overhead hand wave, mid-air floating `chongfeng2.mdx`, or reusing `LiShuwenD` Yin-Yang aura during Walk.)
- 2026-12-03 (updated 2026-12-04) — Master **Emiya Shirou** (`Loadouts.Shiro`, `ShiroSwordBarrage`, `ShiroProjection`,
  `ShiroEvolution`, `ShiroEvolutionModifier`, `ShiroSwordOrbitModifier`, `IItemProjectionAbility`,
  `ShiroProjectionPanel`, `HudModifiers.Masters.cs`, `UnitBars.Badges.cs`, `UnitViews.Shiro.cs`, `MasterShiroTests`):
  - **Model, assets & general Core hooks**: ported `Assets/Art/Masters/Shiro/shirou.fbx` (`shirou.vmdl`, `stand` +
    `shirou_anim`, hand `Bodygroups`, `attach_hand` on R_hand), HUD icons (`shiro_portrait.png`, `shiro_f.png`,
    `shiro_passive.png`), `shirou_f_main.vpcf` hand VFX, and added general Core/View extension points
    (`Modifier.AllStatsPercent`, `Modifier.CooldownPercent`, `Unit.CooldownMultiplier`, `Modifier.TryGetOverheadBadge`,
    `Ability.OnProjectileLostClash`) with zero hero/master coupling in shared `UnitBars` or `PlayerInput`.
  - **7-Stage Evolution passive (slot R, `MasterProvisionPassive` → `ShiroProjection`)**: raw max seals start at `3`
    (`MasterCore.RawMaxManaForRound`, `+0.2`/round up to raw cap `6`), with Stage 1 applying `-1` max seal (so effective
    start is `2`, scaling `2→3→4→5` across rounds and reaching `6` when Stage 7 lifts the penalty) plus Hero `-20%`
    stats, `-20%` MR, and `+20%` CD on Hero & Master (`MasterCoreAbility.TotalManaSpent` tracks cumulative spent seals).
    Stage 2 (`3` max seals) halves the three debuffs to `10%`; Stage 3 (`3` max seals) grants `+15%` Hero stats and
    unlocks clickable **Shiro's Projection** (`ShiroProjection`) on slot R via `MasterProvisionPassive.ActiveProjection`;
    Stage 4 (`25` spent seals) swaps F from LVL 1 pipe to LVL 2 swords and adds `+10%` Hero MR; Stage 5 (`4` max seals)
    grants `2` swords, self-cast orbit F, and `-25%` Projection discount; Stage 6 (`5` max seals) removes the three
    debuffs (keeping `-1` max seal), grants `3` swords and `-15%` CDR; Stage 7 (`RoundState.BoonMasterUpgrade`) removes
    the `-1` max seal penalty, grants `4` swords, clash-loss `-20%`/sword latched slow, and enemy-target `4` homing
    swords (UBW deferred for future work).
  - **F — Projected Weaponry (`ShiroSwordBarrage`, `Assets/Data/Resources/npc/masters/shiro.kv.txt`)**: `1.0 s` cast +
    `0.6 s` post-launch linger (`12 s` base CD). Fires a LVL 1 metal pipe (`2.5 × INT`, `0.4 s` stun) at Stages 1–3,
    switching to `1..4` LVL 2 swords (`2.0 × INT`, `0.25 s` micro-stun, `300 u / 0.28 s` directional carry knockback
    with the blade visually pinned via `ShiroLatchedSword` `AttackId = -1` while carrying) once `ShiroEvolution.UsesSwords` holds. Every
    linear-F and self-orbit weapon first hovers and materializes in place for `0.05 s` (`ShiroMaterializingSword`)
    tracking its threat direction before launching as a solid projectile. Stage 5+ self-cast applies a `15 s`
    `ShiroSwordOrbitModifier` (`+1` sword every `5 s`, shown as an overhead blue filled/empty sword strip via
    `UnitBars.Badges.cs` instead of circling 3D swords; swords materialize beside the hero on target detection within
    `880` u with `0.1 s` stagger — `1` sword vs `<=` LVL, wait-for-break vs higher LVL without Stage 7, or staggered
    multi-launch with Stage 7). Stage 7 swords losing a LVL clash keep the exact blade that flew in, silently latching
    onto the winning attack on their own pre-overshoot entry side (without grouping across sides), slowing it (`-20%`
    speed per sword via `AttackClock.Multiplier`, suppressing `SimEventKind.AttackClash` and
    `SimEventKind.DefensePierced` callouts) and physically pushing the enemy projectile (`260 u/s`) or dashing unit
    (`240 u/s` via `Simulation.SlideStep`, shifting dash destination laterally) along each sword's thrust direction,
    with blade tips anchored directly onto the target surface, straight speedlines, Mach shock rings, and V-cone sparks.
    Linear swords and pipes use slender elliptical hit shapes (`ProjectileParams.Radius` `16` u × `ProjectileParams.ForwardRadius` `26` u for swords, `28` × `36` u for pipe, strictly narrower than `ShiroSwordBarrage.SwordVolleySpacing` `44` u so off-axis swords fly past cleanly; separate `ProjectileParams.CollisionRadius` `28` u for linear/homing swords, `38` u for pipe, and `48` u for orbit interceptors keeping `CollisionRadius >= ForwardRadius` so clashes always resolve before unit hits; curved body-contact carry/clash tip offsets and chest-height `1.02 m` rendering in `UnitViews.Shiro.cs`; elliptical hitbox debug rendering in `GameHud.Overlays.cs`).
    Stage 7 enemy-target F (`900` u) orbits `4` swords around the target until launching them with a `0.2 s` stagger;
    solo training (`RoundState.UniversalShop`) unlocks all 7 stages automatically. Procedural 3D weapons use
    `Assets/Fbt/View/Resources/ShiroProjectWeapon.shader` (per-part dark grip / sculpted guard / brushed steel + fine
    hilt-to-tip Trace On materialization) and `Assets/Fbt/View/Resources/ShiroTraceFx.shader` (per-pixel SDF arcane
    rune seal, pinpoint crystal mana motes, perpendicular launch shockwave ring, animated speed wake, and clash
    friction flare) in `UnitViews.Shiro.cs` and `ShiroWeaponMeshes.cs`, with fog gating and positional impact/projection
    audio via `SimEventKind.AbilityCue`. (Rejected: vertex-colored polygon spoked rings and jagged blue zig-zag bars.)
  - **R — Shiro's Projection (`ShiroProjection`, `ShiroProjectionPanel`, `ItemSlot.Projected`)**: opens item picker via
    `IItemProjectionAbility` for Base Shop, Black Market, one-use base `ItemId.ZelretchSword`,
    and own hero relic (`1000 g = 1 seal`, priceless `= 20`, `-25%` at Stage 5+, `1 s / seal` incremental channel
    preserving progress across casts/interrupts/rounds, encoded in `Order.CastLine` without new net packets). Projected
    copies use bit `7` of item id in `SimulationState.Units.cs`, cannot be sold, never merge with bought wards, and
    projected `ItemId.ZelretchSword` survives `Simulation.SyncZelretchSword`. (Rejected: keeping Projection on F with a
    static `3→5` passive and no evolution stages — moved Projection to Stage 3 slot R and made F an active skill.)
- 2026-12-04 — Li Shuwen G→Q rework (max `2.0 s` charge), Old Li Shuwen FGO voices, & `Wc3Mdx.shader` soft-fade
  (`LiShuwen.cs`, `Loadouts.cs`, `AbilityVisuals.LiShuwen.cs`, `UnitViews.LiShuwenCombo.cs`, `UnitViews.LiShuwenT.cs`,
  `UnitViews.LiShuwenF.cs`, `Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `VfxPlayer.Wc3.cs`):
  - Commented out legacy crane-stance Q1 (`qj` `0.8 s` dash) while keeping `LiShuwenQRecast` (Q2), moved the former G
    Bajiquan thrust (`wuerda` + dragon aura/dash + thrust VFX) onto slot Q as a chargeable basic skill (`0..2.0 s` max
    charge, `9.0 s` CD, second Q press releases early via `Ability.TryInterceptCast`, scaling distance `550..1350`,
    speed `2400..4600`, damage `2.0..5.5 × AGI`, stun `0.25..0.90 s`, knockback `220..850`, and `LVL 1 → 2` at full
    charge, opening Q2 on hit, emitting `SimEventKind.AbilityCue` on hit instead of a new `*Seq` counter), kept
    unobstructed forward-cone charge vision and `LiShuwenTalents.GhostLunge` wall pass-through (for dash & knockback) +
    undispellable Q2 reveal, leaving slot G reserved for the new FGO NP combo (moving `LiShuwenT` to ability index `7`).
  - Added 5 Old Li Shuwen (Assassin, Atlas Academy servant `603600`) FGO voice lines (`li_shuwen_w_voice.mp3` Attack 3 on W,
    `li_shuwen_e_voice.mp3` Attack 5 on E, `li_shuwen_r_voice.mp3` Command Card 2 on R, `li_shuwen_f_voice.mp3` Victory 1
    on F proc, `li_shuwen_t_voice.mp3` Extra Attack 2 on T charge start), switched `LiShuwenT` burst VFX from gold to
    pure white compressed-air + native `nitu.mdx`/`warstompcaster.mdx` physical impact, tightened fist spawn offsets, and
    added depth-based `_SoftFade` (`0.90 m`) on translucent depth-tested `Wc3Mdx.shader` passes (preserving flat
    horizontal ground decals).
- 2026-12-04 — Li Shuwen G combo **Zesshou: Mouko Kouhaizan** (`LiShuwenCombo`, `LiShuwenComboHoldModifier`,
  `UnitViews.LiShuwenGCombo.cs`, `UnitViews.LiShuwenGComboFx.cs`, `HoverOutlineRenderFeature.SumiE.cs`,
  `HoverOutline.shader` Passes 6–7, `LiShuwenComboTests`):
  - **Core 6-stage state machine (`LiShuwenCombo.AbilitySlotIndex` = 8, slot G on `Loadouts.LiShuwen`)**: `LiShuwenComboStage.Stance` (`0.75 s`, `120 s` CD,
    anchored & globally revealed via `Ability.RevealsOwnerToEnemiesActive`, steerable until final `0.20 s`) →
    `LiShuwenComboStage.Dash` (LVL 3 `DashTerrainMode.PassThroughAndSettle`, `1250 u` @ `4200 u/s`, blockable by LVL 3 defense or
    counterable by opposing `LiShuwenF.TryInterceptDamage` before hold applies, zero opening chip damage) → locked/protected `LiShuwenComboStage.Chamber` (`1.65 s`: `255 → 180 u` cubic-ease-out shoulder slide + high-knee stomp hold + stomp slam,
    unpurgable `LiShuwenComboHoldModifier`) → `LiShuwenComboStage.StrikeImpact` (`1.30 s`: `180 → 115 u` lunge + slow-mo fist contact cue + **ONE SINGLE** lethal `20.0 × AGI` magical/pure blow via `LiShuwenTalents` right on Beat 3 detonation & `12 u` recoil, matching FGO's single-hit NP; round defeat timer in `SimulationMatch.cs` pauses while any unit is `Unit.IsComboProtected` so lethal strikes still finish the full climax) →
    `LiShuwenComboStage.CrimsonPierce` (`0.68 s`, turbulent forward crimson lance) → `LiShuwenComboStage.SumiEFreeze` (`2.55 s`, staggered calligraphy stamps + `1.54 s` ink-shatter flash, slow-motion `+135 u` victim recoil drift & subtle `Ability.UnitHeight` lift even on lethal kill; survivors seamlessly continue gliding back `560 u` in `1.2 s` stun after `LiShuwenCombo.End` with no phantom second impact).
    All 9 one-shot cues use `SimEventKind.AbilityCue` (zero `*Seq` counters).
  - **FGO NP staging, native `wuerda` strike sync, generalized side camera & Sumi-e RenderGraph pass**: generalized `UnitViews.SideCamera` in
    `FollowCamera` and `UnitViews.VespaComboFx.cs` (keeping `UnitViews.VespaSideCamera` alias, adding snap-on-enter and anime snap-cuts for crisp side-profile close-up/wide framing plus vertical stomp slam-drop impulse without overhead swoop or 180° flips) calibrated for `60°` vertical FOV and always locked right-to-left strictly for caster & victim; staged native `li_shuwen.fbx` clips with piecewise sakuga speed-ramping and strict right-arm continuity (`wuerda` Stance `0.00–1.24 s`, `tsk` shoulder-charge Dash → ease-out slow-mo `tsk` `0.62–0.86 s` arrival → brief upright square-up `attack_2` `0.14–0.28 s` → snappy `0.28–0.45 s` high-knee lift → true `0.25×` slow-mo `0.45–0.55 s` pre-stomp hold → whiplash `0.55–0.90 s` foot-stomp slam & fiery orange-red eruption → `wuerda` torso-coil windup `7.42–8.00 s` + tense slow-mo pre-strike pause `8.00–8.11 s` → explosive `wuerda` whip strike `8.11–8.20 s` landing full right-hand reach at `p = 0.075` (frame 556, synced frame-accurately with the pure-white vertical shockwave ring on `Bip001 R Hand`, hit SFX, flash & camera shake) → slow-mo `wuerda` `8.20–8.55 s` impact hold → continuous `wuerda` `8.55–8.75 s` through Beat 3 detonation, `8.75–8.92 s` through `LiShuwenComboStage.CrimsonPierce`, and `8.85 s` for `LiShuwenComboStage.SumiEFreeze` + exit tail with zero clip swap; hides yellow invulnerability status outlines (`UnitViews.FilterCinematicStatusOutlines`) and participant overhead HP bars (`UnitViews.IsOverheadBarHidden` in `UnitBars`) on both duelists while `LiShuwenCombo.Protected` is active), 4 Old Li Shuwen FGO NP voice
    lines (`li_shuwen_g_voice_0.mp3`..`li_shuwen_g_voice_3.mp3` on a dedicated non-overlapping voice `AudioSource`),
    flaming dash plumes + purple `tsk` afterimages (all WC3 `.mdx` tints normalized in `[0..1]` sRGB so `Wc3Mdx.shader` `saturate` never clips hues into lemon-yellow/peach), heavy ground stomp shockwave & fiery cracks (`AbilityVisual.LiShuwenGStompCracksEffect`, `AbilityVisual.LiShuwenGStompCraterMdx`, `AbilityVisual.LiShuwenGStompRockCrackMdx`, `AbilityVisual.LiShuwenGStompFlareEffect`, `AbilityVisual.LiShuwenGFireStreaksEffect`, `AbilityVisual.LiShuwenEHitStompEffect`, `AbilityVisual.LiShuwenEWallStompEffect`, `AbilityVisual.LiShuwenEHitNituEffect`, `AbilityVisual.LiShuwenEWallRingEffect`), UV-mapped procedural soft-glow 3D fiery impact pillar + slowed pure-white shockwave
    ring positioned directly off `Bip001 R Hand` at `wuerda@8.20 s` + white-core hollow-crimson-rimmed parabolic blast dome + golden-orange rear exhaust jet + ONE single continuous blast-born fiery white-gold/crimson-orange piercing lance starting at his right hand (`+2.5°` upward slope, dim dark-crimson back-wake, zero second beam spawn on `LiShuwenComboStage.CrimsonPierce`) that smoothly thins from `0.24 m` down into a whisper-thin glowing ember thread (`0.035 m`) right before the white cut, and zero-idle-cost `SumiEPass` (AfterRenderingTransparents,
    Pass 6 unoccluded fighter mask + Pass 7 continuous darkened/crimson arena backdrop (`96%` near-pitch-black burnt-crimson abyss on `LiShuwenComboStage.CrimsonPierce` with masked fighters kept warmly lit) & flying HDR embers across `LiShuwenComboStage.Chamber`–`LiShuwenComboStage.CrimsonPierce`, plus Linear-calibrated bright parchment vignette / staggered RGB calligraphy
    `Assets/Fbt/View/Resources/LiShuwenSumiEKanji.png` (`1280×720` R=`絶招` @ `0.10 s`, G=`猛虎` @ `0.30 s`, B=`硬爬山` @ `0.68 s`, bound via shader `Properties` + `Shader.SetGlobalTexture`) with per-column scale-slam, golden-white starburst/vertical fire flares, synced stamp SFX (`K-UW-FHit2` / `K-UW-FHit3` / `K-UW-HitDuang`), wet-ink blot bleed + black spikes (`1.42–1.54 s`) → blinding white shatter flash (`1.54 s`) → radial black ink droplets & smoke clouds (`1.54–1.98 s`) → stark silent hold → smooth gray→pale→white silhouette dissolve).
    (Rejected: `attack_3` punch — too high and stiff; custom procedural bone posing — felt robotic compared to `wuerda`'s native 30 fps tiger strike; also rejected `walk`/`qt` in Dash, giant `AbilityVisual.LiShuwenTCrimsonChargeEffect` red orb in Chamber, phantom second explosion on camera exit, 180° nav-flipped side camera, `86 u` overlapping silhouette spacing, or overlapping one-shot voice lines.)
- 2026-12-04 — Ikki Kurogane Talent Tree & Baseline Kit Rebalance (`IkkiTalents`, `IkkiShuraDrainModifier`,
  `TalentCatalog.IkkiTree`, `TalentVisuals.Ikki.cs`, `HudModifiers.Ikki.cs`, `Ability.IsPassiveFor`,
  `Ability.CastCountsUpFor`, `Ability.OnRoundStarted`, `IkkiTalentTests`):
  - **Tree layout**: added `TalentCatalog.IkkiTree` with unrestricted Yellow selection (`TalentCatalog.NoExclusiveGroup`,
    matching `TalentCatalog.VespaTree` and `TalentCatalog.LiShuwenTree`) and mutually exclusive Red capstones
    (`TalentCatalog.RedGroup`). Added generic `Ability.IsPassiveFor`, `Ability.CastCountsUpFor`, and
    `Ability.OnRoundStarted` hooks so hero talents can toggle slot passivity, charge-bar counting, and round-start
    triggers cleanly without hero coupling in `SimulationOrders.cs`, `HeroPanel`, or `PlayerInput`.
  - **Baseline kit changes**: `IkkiQ` defaults to `DamageKind.Magical` (Pure moved to Yellow 2), `IkkiW` (stance & end
    defense), `IkkiEE`, and `IkkiT` defenses default to `ParryKind.None` (block only; deflect parry moved to Yellow 2,
    keeping `IkkiQ`'s own parry by default), `IkkiD` baseline passive CD raised `15 → 20 s`, `IkkiBookDash` Book E
    default invisibility removed (moved to Yellow 4), `IkkiFF` unlocked by Yellow 3 instead of `ItemId.IkkiRelic`, and
    `ItemId.IkkiRelic` no longer buffs F duration/AGI (unlocks `IkkiCombo` G only).
  - **Yellow 1–4**: `IkkiTalents.PhantomStrike` (T early-releasable charge up to `500 u` search radius via
    `IkkiT.MaxTeleportSearchRadius` shown as a live expanding ring + 500 u max limit via `Ability.AmbientRangeHintFor`,
    immediately teleporting behind the nearest visible enemy at `IkkiT.TeleportBehindDistance` `275 u` and striking
    same-tick without `HeavySlashStage.Windup` or `IkkiT.HitDelay`; clickable D with independent `45 s` active CD granting a `3 s` no-CD overdrive window losing `0.5 s` per
    proc while lowering passive CD `20 → 15 s`), `IkkiTalents.BladeParry` (Pure Q, parry resets Q CD across Q/W/E2/T/Book W,
    and adds `ParryKind.Deflect` to W/E2/T), `IkkiTalents.ShuraMastery` (unlocks `IkkiFF` and resets Shura blink on W/E2/T
    hits in addition to Q), and `IkkiTalents.BookMastery` (1 s invisibility on Book Q and Book E, +1 base CombatLevel on
    Book W, and all Ikki parry defenses raised to max LVL 5).
  - **Red 1–2**: `IkkiTalents.EternalShura` ("podpivas mode") makes `IkkiF` passive and permanently active (never dispelled or consumed by
    `IkkiFF`/`IkkiCombo`; replaced `CombatBoostModifier` deadline tracking with explicit `CombatBoostModifier.BlinkCooldown`
    so blink cools down cleanly under permanent Shura) and turns Q, W, T, and Book Q into click-aimed abilities;
    `IkkiTalents.CursedShura` auto-casts an uncancelable `IkkiF` stance at every round start (deferred until buy phase ends
    when `RoundState.InBuyPhase`), persists until round end, grants `+35` to all stats from Shura (`+65` AGI), cuts all
    cast times by `0.1 s` (preserving hit-frame animation sync via `Ability.CastAnimationRateScale`), adds `+150` MS (`800`),
    sets `Unit.HealingDisabled`, drains `1%` current HP/s (non-lethal), and stacks a dispellable `IkkiShuraDrainModifier`
    (`-1` STR/AGI/INT per second).

- 2026-12-04 — Li Shuwen kit & talent tuning (`LiShuwenW`, `LiShuwenD`, `LiShuwenT`, `LiShuwenF`, `LiShuwenTalents`,
  `UnitViews.LiShuwenW.cs`, `UnitViews.LiShuwenE.cs`, `UnitViews.LiShuwenT.cs`, `UnitViews.LiShuwen.cs`, `li_shuwen_abilities.kv.txt`):
  - **Passive-stack knockback scaling (`-35%` base)**: `LiShuwenD` loads `knockback_base_multiplier` (`0.65`),
    `knockback_distance_per_stack` (`0.03`), and `knockback_speed_per_stack` (`0.035`); `LiShuwenTalents.ApplyScaledKnockback`
    scales both knockback distance (`0.65 + 0.03 * stacks`) and knockback velocity (`0.65 + 0.035 * stacks`, adjusting
    duration accordingly) across `LiShuwenQ`, `LiShuwenW`, `LiShuwenE`, `LiShuwenR`, `LiShuwenF` (both burst knockback and
    tornado carry speed, preserving exact burst→tornado handoff velocity with zero spike), `LiShuwenT`, and `LiShuwenCombo`.
  - **Yellow 1 (`LiShuwenTalents.FlurryOfStrikes`) independent W clone**: pressing W with Yellow 1 spawns a clone at
    `LiShuwenW.ClonePos` (serialized alongside `LiShuwenW.HitPos`) that advances in `Ability.StepAlways`, leaving Li Shuwen
    free (`Ability.BlocksActions` returns `false`, move/cast orders preserved, owner stun/death does not cancel the clone).
    View renders the clone via shared `UnitViews.LiShuwenE.cs` rig helpers (`UnitViews.LiShuwenW.cs`) without touching the
    real hero's `Animation`.
  - **Red 1 (`LiShuwenTalents.LethalShadow`) fast dash, slow passive & shadow-clone F** (`LiShuwenD`, `LiShuwenShadowF`,
    `LiShuwenShadowBlindModifier`, `LiShuwenDisorientModifier`, `Modifier.VisionRadiusPercent`, `UnitViews.LiShuwenShadowF.cs`):
    Attack-Move (`LiShuwenD.TryRedBlink`) costs `25` `LiShuwenD.Destruction` (`LiShuwenD.RedBlinkDestructionCost`,
    evaluated before spend so a `100%` Destruction dash still gets `×2` speed and wall pass-through, replacing the old 2-charge counter) and launches a non-clashing dash at `LiShuwenD.RedBlinkSpeed` (`1900` u/s base,
    scaling up to `×2` = `3800` u/s at `100%` `LiShuwenD.Destruction`; `DashTerrainMode.Stop` below `100%`, upgrading to
    `DashTerrainMode.PassThroughAndSettle` through buildings at `100%` Destruction), playing a live `2.6×` `walk` sprint with trailing afterimages in `UnitViews.LiShuwen.cs`.
    Red 1 replaces `LiShuwenShredModifier`'s stat/MR shred (`0`) with stacking move-speed (`-2.5%`/stack) and
    turn-rate (`-3.0%`/stack) slows capped at `25` stacks (`LiShuwenD.Red1ShredMaxStacks`), forces Li Shuwen's own
    `Unit.MagicResistance` to `0` (`IPassiveStatsAbility.ForcesZeroMagicResistance`), and locks him into the Path of
    Destruction (removing the Harmony bar).
    Slot F swaps via `LiShuwenF.ActiveForm` to `LiShuwenShadowF` (`18` s CD): immediately grants Li Shuwen `3` s
    `InvisibleModifier` while launching a natural-color shadow clone (pure ground-point skillshot, no unit-target lock;
    up to `850` u @ `1560` u/s base scaling up to `3120` u/s at `100%` Destruction, frozen `attack_3` `0.36` s lunge pose
    with distance-spaced (`1.25` m trailing) afterimages that seamlessly unfreezes (`0.36→0.46` s strike, `0.46→0.47` s fade — never reaching `0.50` s+ arm-drop/idle recovery) on contact without turning toward the target; narrow `65` u lateral /
    `115` u forward ellipse via `Simulation.TryStepEllipseEntry`, visible to enemies via `Simulation.HasTeamSight` even while Li Shuwen is stealthed) that strikes on contact without
    breaking Li Shuwen's invisibility (`breaksInvisibility: false` on `Simulation.ApplyDamage`), applying `3` s layout scramble
    via `LiShuwenDisorientModifier` (no camera spin) and, once the clone travels at least `25%` of `LiShuwenShadowF.CloneRange`,
    distance-scaled `LiShuwenShadowBlindModifier` (up to `-75%` vision radius via `Modifier.VisionRadiusPercent` for `3` s + up to `-90% → 0%` decaying slow over `1` s).
  - **Dual Harmony & Destruction bars (`LiShuwenD`, `IPassiveStatsAbility`, `ResourceBarStyle.Harmony`,
    `ResourceBarStyle.Destruction`, `Simulation.TryGetSecondaryResourceBar`, `HeroPanel.Resources.cs`)**:
    base Li Shuwen displays both `0..100` bars (`LiShuwenD.Harmony` from meditation `+10`/s, drained by dealing damage; each point
    grants `+0.1%` MR — up to `+10%` at `100` — `0` stats, and `+1%` `Unit.HealingMultiplier`; `LiShuwenD.Destruction` gained by dealing damage,
    drained by meditation & taking damage; each point grants `+0.3` all stats — up to `+30` — and `+1%` incoming damage taken via
    `IPassiveStatsAbility.IncomingDamageAmpPercent`). Red 1 removes Harmony; Red 2 removes Destruction and grants persistent
    `LiShuwenD.HarmonyStealthActive` invisibility (via `IPassiveStatsAbility.GrantsPersistentInvisibility`, unbroken by skill casts or hits)
    upon meditating to `100` Harmony until Harmony drops to `50`.
  - **Direct-cast `LiShuwenT`, longer `LiShuwenF` tornado, obstacle-safe `LiShuwenR`, natural clones, enemy `LiShuwenQ` vision cone & `LiShuwenCombo` stack bonus**:
    removed `LiShuwenTStage.Walk` (`Ability.AimOnHudClick => true`, immediate cooldown & `35%` DR during `LiShuwenTStage.Charge`/`LiShuwenTStage.Burst`),
    shortened `LiShuwenT.ConeLength` (`680` → `340`) and `LiShuwenT.ConeFarWidth` (`340` → `220`) with crimson-vermilion burst VFX matching the fist charge;
    extended `LiShuwenF.TornadoDuration` (`1.0` → `1.8` s); kept W/E/Shadow F clones in natural `li_shuwen.fbx` model colors (`Color.white`, `Color.clear` glow);
    fixed `LiShuwenR` teleport & strike windup follow-up (`MapNavGrid.TraceSegment` block → obstacle-aware teleport landing on victim's walkable side);
    added red security-sensor-style terrain-hugging enemy vision cone (`EnemyVisionConeView` + `Assets/Fbt/View/Resources/VisionCone.shader`, hooked from `FogOfWarView`) for any enemy unit with directional `VisionProfile` (masked by `_FbtFowTex` so only the portion inside the viewer's sight is shown, with alert boost when spotted);
    and added `+1%` bonus damage per `LiShuwenShredModifier` stack (`LiShuwenCombo.BonusDamagePercentPerStack`) on `LiShuwenCombo` finisher.
- 2026-12-05 — Ikki Kurogane rat-emblem talent tree & shared emblem primitives (`Talents.cs`,
  `TalentCatalog.IkkiTree`, `TalentVisuals.cs`, `TalentVisuals.Vespa.cs`, `TalentVisuals.Ikki.cs`,
  `TalentPresentationTests`):
  - **Shared emblem renderer plumbing**: extracted aspect-preserving `EmblemSpace`, `EmblemPartState`,
    `EmblemConduit`, isotropic polygon hit-testing, diamond gem markers, multi-stroke glow, and 2-pass
    post-factum conduit helpers into `TalentVisuals.cs` and refactored `TalentVisuals.Vespa.cs` onto them,
    keeping `TalentTreePanel.cs` hero-agnostic.
  - **14-part Kurogane rat crest**: mapped `TalentCatalog.IkkiTree` into a `1.66:1` landscape seamless
    heraldic rat silhouette (`TalentVisual.DrawCustomStage` / `TalentVisual.HitTestCustomStage`) in
    steel-slate + subtle Shura crimson aura (matching Vespa's seamless idle-body overlay architecture):
    8 White core zones (seamless tail mid/base, haunch, spine, belly, shoulder, clean whisker-free pointed
    snout/head, recessed dark eye), 4 Yellow agile extremities (curled tail whip tip, far front arm, paired
    coiled hind legs, near front arm — all 4 limbs visible with 3D depth shading), and 2 mutually exclusive
    Red capstones on the twin cupped rat ears (`IkkiTalents.EternalShura` back ear, `IkkiTalents.CursedShura`
    front ear), with anatomy-traced post-factum conduits and contrast-backed white constellation lines.
    (Rejected: chunky whisker spikes on the snout, 2-legged profile silhouette missing far limbs, dark
    turtle-shell body cracks in idle state, or duplicating Vespa's polygon/gem helpers per hero.)
- 2026-12-05 — Li Shuwen Q/Q2 rework, Harmony/Destruction Q VFX palette & WC3 HSV hue shift (`LiShuwenQ`, `LiShuwenQRecast`, `LiShuwenR.FindTeleportSpot`, `li_shuwen_abilities.kv.txt`, `MdxInstance.HueShift`, `VfxPlayer.Wc3.cs`, `Wc3Mdx.shader`, `UnitViews.LiShuwenCombo.cs`, `UnitViews.Events.cs`):
  - **Dynamic Harmony vs Destruction Blue/Red Q palette**: `UnitViews.IsLiShuwenHarmonyDominant` shifts only `LiShuwenQ`'s dragon (charge aura & dash), takeoff fan (`AbilityVisual.LiShuwenComboThrustEffect`), and dash afterimage glow to sapphire-azure whenever `LiShuwenD.Harmony > LiShuwenD.Destruction` (or Red #2 `LiShuwenTalents.GrandmasterFlow` removes Destruction) and keeps crimson-fire when `Destruction >= Harmony` (or Red #1 `LiShuwenTalents.LethalShadow`), latched per cast via `VfxPlayer.Effect.SetHueShift` (`MdxInstance.HueShift` / `_HueShift` in `Assets/Fbt/View/Vfx/Wc3Mdx.shader`). Q's ground gather ring, hit sparks/stomp, and all other Li Shuwen skills (W, E, D, F, R, T, Q2, G) keep their original palettes.
  - **Harmony Q AoE protection**: with `LiShuwenTalents.GrandmasterFlow`, `LiShuwenQ.IsDirectOnlyActive` protects Li Shuwen from non-targeted AoE/projectiles/dashes during both Q charge and Q dash (clearing on `DashEnd.Collide` so higher-LVL clashes still resolve normally).
  - **Destruction Q2 backstab teleport & instant Q/W/E knockback cancel**: with `LiShuwenTalents.LethalShadow`, `LiShuwenQRecast` teleports directly behind the target's facing (`-Simulation.SafeForward(victim)`) via shared obstacle-safe `LiShuwenR.FindTeleportSpot` (base/Harmony keeps `+qDir` far-side teleport); casting Q2 immediately cancels active `LiShuwenQ`/`LiShuwenW`/`LiShuwenE` knockback on the target (and again on arrival before teleport).
  - **Q stun gated behind `LiShuwenTalents.GhostLunge` & wall-slam knockback**: base Q knocks back without stunning (`LiShuwenTalents.GhostLunge` adds the charge-scaled `0.25–0.90` s on-hit stun while `LiShuwenQRecast` always stuns); Q knockback never passes through buildings and triggers `LiShuwenQ.OnKnockbackWallHit` (`2.0×` AGI + `1.25` s wall stun + `LiShuwenQ.EncodeWallHitCue` wall-slam VFX/shake, matching W/E).
- 2026-12-05 — Master Command Seal W & E WC3 VFX port from `jo_fbt` (`MasterSeals.cs`, `AbilityVisuals.Masters.cs`, `HeroVisuals.cs`, `UnitViews.MasterSeals.cs`, `UnitViews.Masters.cs`, `UnitViews.Shiro.cs`, `MdxInstance.cs`):
  - **W Seal (`SealShortTeleport`, WC3 A060 / Trig_F2_W)**: emits `SimEventKind.AbilityCue` with `SealShortTeleport.CueDepart` (pre-blink origin) and `SealShortTeleport.CueArrive` (post-blink destination) so `UnitViews.MasterSeals.cs` spawns 2× `AbilityVisual.SealWDepartEffect` (`VfxPlayer.Effect.SetUniformScale` `1.85`, `1.55` s) at departure and 3× `AbilityVisual.SealWArriveEffect` (`VfxPlayer.Effect.SetUniformScale` `2.35`, `1.65×` playback speed, `2.55` s, with the abrupt vertical sky-beam emitter ZX disabled in the local `.mdx.bytes` asset) at arrival, gated independently by fog of war; Q Seal (`SealDelayedTeleport`) retains `AbilityVisual.SealQWEffect`.
  - **E Seal (`SealRecoveryBurst`, WC3 A064 / Trig_F2_E)**: emits `SimEventKind.AbilityCue` with `SealRecoveryBurst.CueBurst` at caster origin and `enemy.Id` per hit target, spawning the 4 layered WC3 burst models (`AbilityVisual.SealEBurstRingEffect` @ `2.50`, `AbilityVisual.SealEBurstLevelUpEffect` @ `1.75`, `AbilityVisual.SealEBurstShockEffect` @ `1.80`, `AbilityVisual.SealEBurstPortalEffect` @ `2.75`) plus `AbilityVisual.SealEHitChestEffect` on each hit enemy's chest while keeping `Masters/e_seal` audio.
  - **MDX extent guard (`MdxInstance.cs`)**: rejects inverted/overflow sentinel extents (such as War3ModelEditor's `FLT_MAX .. -FLT_MAX` on geoset-free particle models like `AbilityVisual.SealEBurstRingEffect`) so frustum culling falls back to live emitter particle bounds instead of producing non-finite bounds.
- 2026-12-05 — Zenitsu Agatsuma Talent Tree, Relic Cleanup & Vector Obstacle Ricochet (`ZenitsuTalents`,
  `TalentCatalog.ZenitsuTree`, `TalentVisuals.Zenitsu.cs`, `MapNavGrid.TraceDashSegmentWithNormal`,
  `IVectorBounceAbility`, `Order.CastVector`, `PlayerInput.Vector.cs`, `ZenitsuD`, `ZenitsuChargedDash`,
  `ZenitsuQ`, `ZenitsuW`, `ZenitsuE`, `ZenitsuR`, `ZenitsuT`, `ZenitsuF`, `UnitViews.Zenitsu.cs`, `ZenitsuTalentTests`):
  - **Tree & Relic cleanup**: added `TalentCatalog.ZenitsuTree` with unrestricted Yellow selection
    (`TalentCatalog.NoExclusiveGroup`, enabling Yellow 2 + Yellow 4 synergy) and mutually exclusive Red capstones
    (`TalentCatalog.RedGroup`). Stripped `ItemId.ZenitsuRelic` down to unlocking `ZenitsuCombo` (G) only
    (removed `mark_charge_gain` from `Assets/Data/Resources/npc/items/hero_relics.kv.txt`, moved `+1.5` mark burst
    charge to Yellow 1 and `ZenitsuF` unlock to Yellow 4 with `Ability.IsHiddenSlot`).
  - **Baseline vs Yellow 2 (`ZenitsuTalents.LightningForm`)**: baseline Zenitsu dashes (Q/W/E/R approach & final/distant T/F)
    deal `DamageKind.Magical` (including full charge and `ZenitsuE` landing) and use `DashTerrainMode.Stop`
    (keeping R's harmless orbit `ThunderLaunchStage.Circle` and close T `ThunderDanceStage.Passes` + close `ThunderDanceStage.Final`
    on `DashTerrainMode.PassThroughAndSettle` by default); Yellow 2 restores the full lightning effect
    (`DamageKind.Adaptive` Pure on full charge + `DashTerrainMode.PassThroughAndSettle` across all dashes).
  - **Yellow 1 (`ZenitsuTalents.OverchargedMarks`)**: grants `+1.5` charge per `ZenitsuD` mark burst (into `ZenitsuCombo`
    flight or D reserve) and multiplies required max-effect charge on Q/W/E (`3 → 2.25` s), R/T (`6 → 4.5` s; T pulses
    at `2.25` s), and F (`10 → 7.5` charge, keeping all `10` segments and `5` s extra planning grace) by `0.75`.
  - **Yellow 3 (`ZenitsuTalents.ThunderBreathing`)**: replaces `ZenitsuD` once-per-round usage with a `30` s CD
    (`ZenitsuTalents.BreathCooldown`), scales active cast time to match missing HP at `100` HP/s (floor `0.4` s, capped at
    `1000` HP = `10` s), gradually heals `100` HP/s via `Simulation.Heal` and adds `1` charge/s during the cast (`100` HP =
    `1` charge, floor `ZenitsuD.ChargeGain` `3` on completion; D can be self-canceled via move/stop/other cast/re-press D,
    keeping partial heal/charge and starting the `30` s CD), serialized in `ZenitsuD` snapshots; `UnitViews.Zenitsu.cs` stretches
    `spell7` via `Ability.CastAnimationRateScale` (clearing `Entry.ActionRemaining` on early cancel), suppresses the initial 32-particle
    burst of `zen_breath.vpcf` via `ParticleSystem.SuppressInstantaneousEmitters`, and loops its continuous exhale via
    `ParticleSystem.RestartContinuousEmitters`.
  - **Yellow 4 (`ZenitsuTalents.RicochetFlash`)**: unlocks `ZenitsuF`; adds `MapNavGrid.TraceDashSegmentWithNormal`,
    `IVectorBounceAbility`, `Order.CastVector` (bit `0x20` in `InputPacket` / `Simulation.WriteBufferedOrder`, serialized in
    `CastTarget.IsVector`), and hero-agnostic `PlayerInput.Vector.cs` hold-to-vector targeting for `ZenitsuQ`/`ZenitsuE`/`ZenitsuR`
    (quick press stays single-leg; holding/dragging previews & executes a 2-leg bounce dash up to `2 × Distance` when leg 1 hits a
    building via `MapNavGrid.TraceDashSegmentWithNormal`, working alongside Yellow 2 so leg 1 still bounces off the wall while leg 2
    retains Yellow 2 pass-through; `ZenitsuR` approach overshoot tracks the active leg); `ZenitsuW.BuildRoute` originally reflected zigzag legs
    and basis off obstacles with `+1.5 × AGI` per bounce (later replaced with half-charge lightning pulses on 2026-12-05).
  - **Red 1 & Red 2 (`ZenitsuTalents.ThunderRetaliation`, `ZenitsuTalents.EndlessThunder`)**: Red 1 builds `+1` charge per
    `100` damage taken in `ZenitsuD.OnOwnerTookDamage`, crossing into `ZenitsuD.MaxCharge` (on a `30` s CD shown on D's
    `Ability.ChargeCooldown`) spawns `6` evenly spaced non-overlapping Combo-style lightning strikes (`360` u ring, `172` u radius,
    `5 × AGI` magical + `0.7` s stun once per enemy) via `SimEventKind.AbilityCue` (`ZenitsuD.CueRetaliationLightningBase`) and
    originally triggered an F-style knockback blast (replaced by a strong debuff dispel on 2026-12-05);
    Red 2 starts every round at `ZenitsuD.MaxCharge` (`10`) via `ZenitsuD.OnRoundStarted` and passively regenerates `0.1` charge/s.
- 2026-12-05 — Hero invisibility optical-cloak shader & post-water render pass (`Assets/Fbt/View/Resources/HeroTranslucent.shader`, `HoverOutlineRenderFeature.cs`, `VfxRenderFeature.cs`, `UnitViews.StatusFx.cs`, `UnitViews.Items.cs`, `UnitViews.cs`):
  - **Single-layer optical-cloak stealth**: removed `Unit.IsInvisible` from UnitStatusOverlay (which drew `ZTest Always` + `Cull Off` cyan across all 89 geosets and backfaces before hero depth existed, creating a chalky multi-layer X-ray smear) and moved stealth shading natively into `Assets/Fbt/View/Resources/HeroTranslucent.shader` via instanced `_Stealth` (`Blend SrcAlpha OneMinusSrcAlpha, Zero One` to preserve RT alpha, `_CLUSTER_LIGHT_LOOP` replacing deprecated `_FORWARD_PLUS`): preserves full URP UniversalFragmentPBR detail with transparent center (`0.38`), cool-silver tone, tight Fresnel silver-ice rim + opacity lift, and subtle upward world-Y shimmer; non-stealth fades (`VanishStepModifier`) keep `_Stealth = 0` for 1:1 `URP/Lit` parity.
  - **Post-water translucent hero pass**: split `HeroTranslucent.shader` into Pass 0 (FbtHeroDepthPrepass) and Pass 1 (FbtHeroTranslucent) drawn by `HoverOutlineRenderFeature` at AfterRenderingTransparents (after skybox, `FuyukiRiver.shader` / `FuyukiWater.shader`, and `SelectionRing.shader`, eliminating riverbed/skybox cutouts) and strictly before `VfxRenderFeature` (AfterRenderingTransparents + 1) and `RendSpacePass`/`SumiEPass` (AfterRenderingTransparents + 2).
- 2026-12-05 — Li Shuwen distance-spaced afterimage trails, G natural ghosts & Harmony stealth break (`LiShuwenCombo.cs`, `LiShuwenD.cs`, `HudModifiers.LiShuwen.cs`, `UnitViews.LiShuwenCombo.cs`, `UnitViews.LiShuwen.cs`, `UnitViews.LiShuwenE.cs`, `UnitViews.LiShuwenShadowF.cs`, `UnitViews.LiShuwenGCombo.cs`, `UnitViews.LiShuwenW.cs`, `LiShuwenComboTests.cs`):
  - **Harmony stealth break on G hit**: `LiShuwenCombo.OnDashHit` calls `LiShuwenD.BreakHarmonyStealth` deterministically on hit so landing G combo immediately drops `LiShuwenTalents.GrandmasterFlow` Harmony stealth (`LiShuwenD.HarmonyStealthActive = false`) even before finisher damage lands or while Harmony stays above `50`.
  - **Unified distance-spaced trails & finisher dedup**: replaced all time-based dash afterimage accumulators (E clone, Red #1 D, Q2 backdash, Q dragon dash, G combo Dash/Chamber, and `LiShuwenShadowF`) with one behind-actor distance-spaced helper (`UnitViews.LiShuwenCombo.cs`), fixing G combo's per-frame `LiShuwenComboStage.Chamber` reset bug, switching G dash ghosts to natural model color (`Color.white` / `Color.clear`), and skipping overlapping strike echoes on W clone finisher and final R strike when the actor remains in place.
- 2026-12-05 — Li Shuwen Red #2 Harmony Shadow-Walk & optical Chameleon camouflage (`Ability.cs`, `Unit.cs`, `SimulationOrders.cs`, `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `LiShuwenD.cs`, `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `HoverOutlineRenderFeature.cs`, `UnitViews.cs`, `UnitViews.StatusFx.cs`, `UnitViews.Items.cs`, `UnitViews.LiShuwenT.cs`, `LiShuwenSlowWalkPose.cs`, `GameHud.Overlays.cs`, `UnitBars.cs`, `HudMinimap.cs`, `HudModifiers.LiShuwen.cs`, `AbilityVisuals.LiShuwen.cs`, `LiShuwenTests.QRework.cs`):
  - **Baki-style blind-spot camouflage (450 u visible range + instant back-slip, visible, unclickable)**: with `LiShuwenTalents.GrandmasterFlow` (Red #2), clicking auto-attack (RMB or A-click via `Order.AttackUnit`) on a visible enemy hero within `LiShuwenD.ShadowStartRange` (`450` u, shown as a live jade ground ring while meditating via `Ability.AmbientRangeHintFor` and on D hover via `Ability.RangeHintFor`) while meditating (`LiShuwenD.IsMeditating`, or already `LiShuwenD.IsShadowWalking`) immediately snap-teleports (`Unit.LastTeleportTick`) Li Shuwen obstacle-safely `108` u behind the target's back facing their direction and enters `LiShuwenD.IsShadowWalking` instead of swinging: sets `Unit.IsCamouflaged` while deliberately turning off invisibility (`Unit.IsInvisible = false` even at `100` Harmony, resuming `LiShuwenD.HarmonyStealthActive` invisibility upon exit) so enemies physically see the camouflaged silhouette and cast shadow on screen, disables unit-to-unit collision (`Unit.HasUnitCollision`), blocks all enemy clicks/targeting (`Order.AttackUnit`, `Order.AttackMove`, `Order.CastOn`, `ItemId.PigBrick`, hover outlines, LMB inspect, overhead HP bar in `UnitBars.cs`, ground selection ring, facing chevron in `GameHud.Overlays.cs`, and enemy `HudMinimap.cs` marker) while keeping `Unit.IsTargetable` true so AoE and linear skillshots still hit normally; paces their exact walk speed/stop rhythm and forward facing, and keeps Meditation HP regen, Harmony gain, and CD reduction running. Raised `LiShuwenD.HarmonyLossPer100Damage` (`2` → `8`, so `625` dealt damage drains `50` Harmony and breaks Harmony stealth). Cancels cleanly on Move, Stop, any cast, stun, ward click, death, or target escaping past `750` u / leaving vision; serialized in `LiShuwenD` snapshots.
  - **Post-transparent Chameleon shader, ground shadow & authored hybrid upright stroll**: `HoverOutlineRenderFeature` copies active color via RenderGraph AddBlitPass with exact RTHandle UV scale (`_FbtChameleonBgScale`) right after RenderTransparents (only when a chameleon unit is present, zero idle cost) so `Assets/Fbt/View/Resources/HeroTranslucent.shader` refracts the real post-water scene without double-fogging or Game View UV drift; `_Stealth` acts as a friendly/owner readability hint alongside `_Chameleon = 1` so enemies see an ultra-subtle environmental blend (micro-refraction `1.5–3` px, zero additive edge glow in dark shadows) while owner/allies keep a soft trackable contour; Pass 2 (ShadowCaster) in `HeroTranslucent.shader` keeps real directional ground shadows enabled for `Unit.IsCamouflaged` while regular invisibility stays shadowless; `UnitViews.LiShuwenT.cs` drives zero-alloc `LiShuwenSlowWalkPose` hybrid stroll combining authored `"stand"` upright torso/hands-behind-back with length-preserving `"walk"` legs and overcoat/sleeve cloth chains scaled to actual walking distance. (Rejected: invisibility hiding the chameleon illusion from enemies, sampling pre-transparent opaque texture causing green riverbed cutouts over water, and pure procedural arm/leg angles twisting sleeves or clipping legs through the `"stand"` overcoat.)
- 2026-12-05 — `LiShuwenT` crimson VFX rebuild (`UnitViews.LiShuwenT.cs`, `AbilityVisuals.LiShuwen.cs`, `HeroVisuals.cs`, `Assets/Art/Vfx/Resources/vfx/particles/custom/li_shuwen/li_shuwen_t_jab_flash.vpcf.txt`, `Assets/Art/Vfx/Resources/vfx/particles/custom/li_shuwen/li_shuwen_t_jab_sparks.vpcf.txt`, `Assets/Art/Vfx/Resources/vfx/particles/custom/li_shuwen/li_shuwen_t_cone_burst.vpcf.txt`, `Assets/Art/Vfx/Resources/vfx/particles/custom/li_shuwen/li_shuwen_t_cone_flash.vpcf.txt`, `Assets/Art/Vfx/Resources/vfx/particles/custom/li_shuwen/li_shuwen_t_cone_embers.vpcf.txt`):
  - **Unified scarlet-crimson palette & 340 u cone fit**: replaced salmon-orange tints and visual clutter (`AbilityVisual.LiShuwenEHitEnemyEffect` on jab; `AbilityVisual.LiShuwenEDashBurstEffect`, `AbilityVisual.LiShuwenEDashDustEffect`, `AbilityVisual.LiShuwenEHitStompEffect`, and `AbilityVisual.LiShuwenEHitNituEffect` on burst) with pure scarlet-crimson matching the untouched fist charge (`AbilityVisual.LiShuwenTCrimsonChargeEffect` + `AbilityVisual.LiShuwenTCrimsonArcsEffect`).
  - **Escalating 3-stage martial silhouette**: Jab (`LiShuwenT.CuePunchJab` & victim chest hits) uses tight crimson `AbilityVisual.LiShuwenTJabRingsEffect` (`Scale = 0.40`) plus custom `AbilityVisual.LiShuwenTJabFlashEffect` (alpha-blended scarlet flash + 22 forward-only tapered `beam_hotwhite` needles, zero backward spikes); Burst ticks (`LiShuwenT.CueBurstTickBase` 0..2) launch crimson `AbilityVisual.LiShuwenTBlastWaveEffect` (`Scale = 0.60`), advancing crimson `AbilityVisual.LiShuwenTJabRingsEffect` rings (`0.54 → 0.74`), and custom forward-streaming `AbilityVisual.LiShuwenTConeBurstEffect` (36 alpha-blended tapered scarlet needles + crimson flash + glowing embers); Final (`LiShuwenT.CueBurstFinal`) peaks with crimson `AbilityVisual.LiShuwenTBlastWaveEffect` (`Scale = 0.86`, reaching the exact `340` u cone edge), compact fist vortex `AbilityVisual.LiShuwenTBlastConeEffect` (`Scale = 0.50`), and `AbilityVisual.LiShuwenTConeBurstEffect` with no ground-fountain/crack overlay. (Rejected: additive `spark_glow_02` trails which washed out on daylight stone, `star_glow` embers with 5-point silhouettes, pink `dustwindfaster3` smoke, `fbt-dilie2` grey dust-pillar cracks, and oversized `Scale = 1.45` `chongfeng2` spilling past `340` u.)
- 2026-12-05 — Li Shuwen Red #1 Destruction-cost dash, `LiShuwenF` tornado scale & `LiShuwenShadowF` strike pose cutoff (`LiShuwenD.cs`, `LiShuwenTalents.cs`, `li_shuwen_abilities.kv.txt`, `HudModifiers.LiShuwen.cs`, `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.LiShuwen.cs`, `UnitViews.LiShuwenF.cs`, `UnitViews.LiShuwenShadowF.cs`):
  - **25 Destruction Red #1 dash**: replaced `LiShuwenD`'s 2-charge blink system and per-skill charge restore with `LiShuwenD.RedBlinkDestructionCost` (`25` Destruction per Attack-Move dash, read from `red_blink_destruction_cost`); `LiShuwenD.TryRedBlink` evaluates Destruction speed scaling and `100%` wall pass-through before deducting `25`, removes `Ability.SlotCounter` override from D, and updates `HudModifiers.LiShuwen.cs` to show ready dash count / progress to `25`.
  - **`LiShuwenF` larger tornado funnel & `LiShuwenShadowF` non-idle strike cutoff**: raised `AbilityVisual.LiShuwenFTornadoEffect` (`zk_ms_lj_h.mdx`) `Scale` from `0.65` to `0.92` (`0.92 × 0.65 = 0.598`, aligning visual length `1009` u with `LiShuwenF.TornadoLength` `960` u and expanding both the starting mouth ring `1.14 → 1.62` m and far ring `4.16 → 5.88` m, raised to `y = +1.38` m with proportional mouth/draft scaling); tightened `UnitViews.LiShuwenShadowF.cs` `attack_3` strike window from `0.36 → 0.84 → 1.05` s to `0.36 → 0.46 → 0.47` s so the clone dissolves mid-follow-through instead of dropping its arm into idle.
  - **Red #1 first afterimage tint, `LiShuwenE` TwinBarge sandwich impact timing & `LiShuwenW` toward-hero finisher** (`LiShuwenW.cs`, `LiShuwenE.cs`, `UnitViews.LiShuwen.cs`, `UnitViews.LiShuwenE.cs`, `UnitViews.LiShuwenW.cs`): matched the departure afterimage in `UnitViews.LiShuwen.cs` to the Red #1 crimson trail tint/glow (was untinted `Color.white`); with `LiShuwenTalents.TwinBarge`, first E contact (hero or clone) spawns only `AbilityVisual.LiShuwenEHitNituEffect` aimed from the first hitter while delaying `AbilityVisual.LiShuwenEHitEnemyEffect`, `AbilityVisual.LiShuwenEHitStompEffect`, hit sound, and camera shake until sandwich/wall collision (`LiShuwenE.WallHitSeq`); with `LiShuwenTalents.FlurryOfStrikes`, `LiShuwenW` repositions the clone via `LiShuwenR.FindTeleportSpot` onto the enemy's far side opposite Li Shuwen on `LiShuwenW.IsFinisherStrike` and knocks the enemy toward Li Shuwen, snapping `UnitViews.LiShuwenW.cs` cleanly with a single departure ghost and removing the overlapping 14 cm per-poke strike afterimages.
- 2026-12-05 — Li Shuwen HUD portraits, dynamic passive/skill icons & personal relic (`Items.cs`, `hero_relics.kv.txt`, `LiShuwenCombo.cs`, `LiShuwenComboHoldModifier.cs`, `AbilityVisuals.cs`, `AbilityVisuals.LiShuwen.cs`, `ItemVisuals.cs`, `HudModifiers.LiShuwen.cs`, `CodexCatalog.cs`):
  - **Solid dark slate top/portrait backgrounds**: replaced the white background on `Assets/Fbt/View/Resources/Hud/li_shuwen_top.png` and transparent background on `Assets/Fbt/View/Resources/Hud/li_shuwen_portrait.png` with dark slate `rgb(27, 34, 51)` matching `Assets/Fbt/View/Resources/Hud/shiro_portrait.png`.
  - **Dynamic Yin-Yang passive & full skill/relic icons**: added `Assets/Fbt/View/Resources/Hud/li_shuwen_d.png`, `li_shuwen_d_harmony.png` (white Yang half only under `LiShuwenTalents.GrandmasterFlow`), and `li_shuwen_d_destruction.png` (black Yin half with subtle pale rim under `LiShuwenTalents.LethalShadow`) wired via `AbilityVisual.For` and `HudModifiers.LiShuwen.cs`; added `li_shuwen_e.png`, `li_shuwen_f_destruction.png` (`LiShuwenShadowF`), `li_shuwen_g.png` (`LiShuwenCombo`), replaced `li_shuwen_t.png`, and added `ItemId.LiShuwenRelic` (`ItemCatalog.LiShuwenRelicKey`, `item_li_shuwen_relic.png`) locking `LiShuwenCombo` in round mode just like Ikki/Zenitsu/Vespa.
- 2026-12-05 — Shirou F (`ShiroSwordBarrage`) orbit-sword anti-teleport & tip-contact rework (`Ability.OnProjectileLostClash`, `Simulation.DashPositionAt`, `MasterShiroBarrage.cs`, `MasterShiroBarrage.Clash.cs`, `Assets/Data/Resources/npc/masters/shiro.kv.txt`, `UnitViews.Projectiles.cs`, `UnitViews.Events.cs`, `UnitViews.Shiro.cs`, `UnitViews.ShiroFx.cs`, `Assets/Fbt/View/Resources/ShiroTraceFx.shader`, `MasterShiroTests.ClashAndCarry.cs`):
  - **Eliminated 6 teleport/snap sources on `ShiroCastMode.SelfOrbit` clash latching**: lowered `ShiroSwordBarrage.OrbitInterceptSpeed` (`3800 → 2400` u/s) and `ShiroSwordBarrage.OrbitInterceptCollisionRadius` (`48 → 32` u, still `>= ShiroSwordBarrage.SwordForwardRadius` `26`) so interceptors visibly fly in before clashing; spawned orbit blades outside the hero body and strictly on the hero's side of close fast dashes (preventing behind-target spawns and backstabbing); clamped steering via `ShiroSwordBarrage.OrbitInterceptTurnRate` (`8.0` rad/s) with an overshoot guard (`Dot >= 0.25`) plus 2-pass lead aiming with serialized per-sword `ShiroOrbitInterceptor.AimLane`/`ShiroMaterializingSword.AimLane` fan lanes (`0, +14, -14, +20` u); threaded exact sub-tick `contactT` through `Ability.OnProjectileLostClash` (sampling `Simulation.DashPositionAt` / `Vector2.Lerp`) and removed the artificial sideways offset jump so blades latch on the true front surface (`30` u for dashers, `0.80×` clamped `30..54` u for projectiles) with `ShiroSwordBarrage.CueSwordClashLatch` spawned at the tip contact; added `[T-1 .. T]` projectile pose interpolation in `UnitViews.Projectiles.cs` matching unit `VisualSmoothing` (fixing both the 1-tick latch phase jump and 30 Hz `From == Position` snapshot jitter on pushed projectiles); and blended newly latched blades smoothly from their exact last in-flight pose over `45` ms (`UnitViews.Shiro.cs`) while gating clash sparks/rings on contact completion.
  - **Tip-anchored impacts, continuous overdrive trail, real-time momentum burn & `ShiroCastMode.Point` carry feel**: reduced blade embed depth (`0.56 → 0.14` m carry, `0.36/0.30 → 0.10/0.14` m clash) and unified sword scale (`1.12`) across materialize/flight/carry/clash so targets ride strictly on the sword tip without protruding out the back; tuned ground-F carry to `ShiroSwordBarrage.SwordCarryDistance` `360` u / `ShiroSwordBarrage.SwordCarryDuration` `0.27` s (`ShiroSwordBarrage.SwordMicroStun` `0.27` s) with `ShiroSwordBarrage.CueSwordHit`/`ShiroSwordBarrage.CueHomingSwordHit` at tip contact; kept `ShiroWeaponMeshes.FxModeSpeedWake` continuously alive from flight into both clash and carry (preserving the flight projectile seed across `ShiroLatchVisual`, widening `shiroSpeedWakeMesh` to `0.19 × 2.47` m with overdrive thrust `_Progress > 1.0`, impact ram-punch surge, and kinetic tip-heat glow in `Assets/Fbt/View/Resources/ShiroProjectWeapon.shader`); added backward-shedding supersonic bow-shock crescents, dual Mach braking rings, and 14 tip-anchored friction sparks in `Assets/Fbt/View/Resources/ShiroTraceFx.shader` (scaled via stack fade for multi-sword readability) plus mana-shard shatter on detach (`UnitViews.ShiroFx.cs`); fixed 20× dash/projectile duration stretch on 4-sword clash slow (`AttackClock.Multiplier = 0.05`) by burning the slowed `dt` / blocked travel distance in real time (`MasterShiroBarrage.Clash.cs`), shifting full `DashState.Destination`/`DashState.Waypoints` with braking pushback, and capping each latched clash sword at `ShiroSwordBarrage.MaxClashLatchDuration` (`0.85` s, serialized via `ShiroLatchedSword.Elapsed`) while restoring `AttackClock.Multiplier` on expiry. (Rejected: dropping `ShiroWeaponMeshes.FxModeSpeedWake` on latch, artificial sideways spread on impact, forward `[T .. T+1]` extrapolation for projectiles, latching forever on frozen `AttackClock`, or deep `0.56` m hilt-impalement.)
- 2026-12-05 — Li Shuwen Yin-Yang (Taijitu) emblem talent tree (`Talents.cs`, `TalentCatalog.LiShuwenTree`, `TalentVisuals.cs`, `TalentVisuals.LiShuwen.cs`, `TalentPresentationTests`):
  - **14-part 180°-symmetric Taijitu crest**: mapped `TalentCatalog.LiShuwenTree` onto an exact analytic circular Yin-Yang emblem (`TalentVisual.DrawCustomStage` / `TalentVisual.HitTestCustomStage`, sharing `EmblemSpace`, `EmblemPartState`, `EmblemConduit`, and the gem/conduit helpers in `TalentVisuals.cs` with `TalentVisuals.Vespa.cs` and `TalentVisuals.Ikki.cs`, keeping `TalentTreePanel.cs` hero-agnostic): 8 White nodes flowing along the outer Yang (`0..3`: crown, upper back, lower flank, tail) and exact 180°-rotated Yin (`4..7`: tail, upper flank, lower back, crown) magatama bodies, 4 Yellow nodes (`LiShuwenTalents.FlurryOfStrikes`, `LiShuwenTalents.TwinBarge`, `LiShuwenTalents.PhantomAssault`, `LiShuwenTalents.GhostLunge`) forming the twin swirling S-curve waves hugging the right cheek of the top eye and left cheek of the bottom eye (all 4 learnable, keeping the iconic S-curve silhouette intact even when all 14 talents are unlocked), and 2 mutually exclusive Red capstones on the opposing eyes (`LiShuwenTalents.LethalShadow` top black eye, `LiShuwenTalents.GrandmasterFlow` bottom white eye).
  - **Seamless black-and-white visual duality & analytic hit-testing**: draws the unified obsidian Yin disc beneath the unified pearl-white Yang fish with a soft silver outer halo (zero idle cracks and zero S-curve anti-alias bleed); unlocked/hovered overlays keep Yang light and Yin dark (dual ink-bevel + ice-white rims on white Yang segments, antique imperial gold on S-wave lobes so bright conduits/gems pop crisply, and vermilion seals on active eyes) with contrast-backed post-factum conduits and exact analytic circle/angle hit-testing. (Rejected: closed 360° yellow rings around the eyes which formed a central figure-8 and obscured the Taijitu S-curve once unlocked, turning unlocked Yin segments white, adding unrequested outer trigrams outside the Taijitu circle, or drawing idle puzzle borders in Preview mode.)
- 2026-12-05 — Zenitsu Agatsuma twin-lightning-bolts emblem talent tree (`Talents.cs`, `TalentCatalog.ZenitsuTree`, `TalentVisuals.cs`, `TalentVisuals.Zenitsu.cs`, `TalentPresentationTests`):
  - **14-part mirrored pure twin lightning bolts**: mapped `TalentCatalog.ZenitsuTree` onto two mirrored pure classic 7-vertex lightning bolts (`1.48:1` landscape `EmblemSpace`, mirrored cleanly across `x = 0.5`, using `TalentVisual.DrawCustomStage` / `TalentVisual.HitTestCustomStage` while keeping `TalentTreePanel.cs` hero-agnostic): 8 White nodes forming the upper blades and lower necks (`0..3` left bolt, `4..7` right bolt), 4 Yellow nodes forming the wide outer/inner peaks across the iconic central Z-step (`ZenitsuTalents.OverchargedMarks` & `ZenitsuTalents.LightningForm` on left bolt, `ZenitsuTalents.ThunderBreathing` & `ZenitsuTalents.RicochetFlash` on right bolt, all 4 learnable), and 2 mutually exclusive Red capstones on the piercing bottom strike tips (`ZenitsuTalents.ThunderRetaliation` left tip, `ZenitsuTalents.EndlessThunder` right tip).
  - **Seamless storm-cyan silhouette & high-voltage progression**: renders each classic 7-vertex bolt as one seamless golden silhouette in idle/preview wrapped in an electric sky-cyan storm aura (zero extra side branches or idle seams); unlocked White facets ignite into white-hot cyan-rimmed plasma, Yellow Z-core wings blaze rich solar gold with a cross-gap lightning arc between `ZenitsuTalents.LightningForm` and `ZenitsuTalents.ThunderBreathing`, and the chosen Red tip erupts in crimson thunder while the opposing tip dims to charred obsidian. (Rejected: side-fork branches which broke the clean lightning silhouette into cluttered jagged shapes, parallel vertical bolts, or separate idle polygon fills causing hairline seams.)
- 2026-12-05 — Li Shuwen T knockback catch / Harmony slow / Destruction jab-lock & fast projectile R (`Ability.CastTimeFor`, `SimulationOrders.cs`, `ModifierTypes`, `LiShuwenT.cs`, `LiShuwenR.cs`, `LiShuwenTalents.cs`, `li_shuwen_abilities.kv.txt`, `UnitViews.LiShuwenT.cs`, `UnitViews.LiShuwen.cs`, `UnitViews.LiShuwenGlasses.cs`, `HudModifiers.cs`, `HudModifiers.LiShuwen.cs`, `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.LiShuwen.cs`, `LiShuwenTTests.cs`):
  - **T knockback stop on catch (`LiShuwenT`)**: catching a primary target on cast, latching a knocked-back enemy flying into Li Shuwen's front during `LiShuwenTStage.Charge`, locking a target on the first jab, or landing non-final `LiShuwenTStage.Burst` ticks clears `Unit.Knockback` and settles the victim via `Simulation.SettleUnit` so knocked-back enemies (e.g. from W clone finisher or Q/E) stop cleanly in front of T instead of flying out of range.
  - **T Harmony frontal time-slow field (`LiShuwenTSlowModifier`, `Modifier.UnitTimeScaleFactor`)**: with `LiShuwenTalents.GrandmasterFlow`, `LiShuwenTStage.Charge` continuously projects a live frontal cone field every tick (catching enemies walking or dashing into the cone mid-charge, not just at cast start) that scales each enemy's entire `Unit.TimeScale` (movement, dashes, casts, turns, animations) by `1 - min(95%, 25% + LiShuwenD.Harmony)/100` via `Modifier.UnitTimeScaleFactor` in `Simulation.SyncTimeScales`, stripping `LiShuwenTSlowModifier` and restoring `Unit.TimeScale` immediately when leaving the cone, entering `LiShuwenTStage.Burst`, or cancelling T.
  - **T Destruction jab-lock & qqqqq strikes (`LiShuwenT.LockedTargetId`)**: with `LiShuwenTalents.LethalShadow`, if the first jab (`LiShuwenT.CuePunchJab`) connects with an enemy inside the frontal cone, `LiShuwenT.LockedTargetId` (serialized in snapshots) directs all `4` delayed burst ticks straight onto that target regardless of distance and replaces frontal cone shockwave VFX with `AbilityVisual.LiShuwenEHitEnemyEffect` (`qqqqq.mdx`, matching `LiShuwenR`) via `LiShuwenT.CueLockedBurstTickBase` / `LiShuwenT.CueLockedBurstFinal` / `LiShuwenT.CueLockedVictimHitBase`; missing the first jab falls back to the normal cone burst.
  - **35% faster projectile R (`LiShuwenR.GlassesSpeedBonusPercent`, `LiShuwenR.IsProjectileCombo`)**: added target-aware `Ability.CastTimeFor` overload (`Unit`, `CastTarget`) so point-targeted glasses casts with `LiShuwenTalents.PhantomAssault` cast `1.35×` faster (`LiShuwenR.GlassesCastTime`, scaling `UnitViews.LiShuwenGlasses.cs` automatically) and projectile-triggered combos (`LiShuwenR.IsProjectileCombo`, serialized) run `LiShuwenR.EffectiveStrikeWindup`, `LiShuwenR.EffectiveStrikeInterval`, strike animation rates, and hitstop `1.35×` faster while unit-targeted R stays at base speed.
- 2026-12-05 — Li Shuwen kit tuning: no-LVL W & T, T armor/stun removal, doubled CDs (except R), stat-split scaling, Q2 1.0/1.5 s mark, default W/Q2 icons & Q `ktp` charge (`li_shuwen_abilities.kv.txt`, `LiShuwen.cs`, `LiShuwenW.cs`, `LiShuwenE.cs`, `LiShuwenT.cs`, `LiShuwenD.cs`, `LiShuwenTalents.cs`, `AbilityVisuals.cs`, `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.LiShuwen.cs`):
  - **No-LVL W & T, interruptible T**: set `LiShuwenW.CombatLevel` and `LiShuwenT.CombatLevel` to `0` (`LiShuwenTalents.EffectiveSkillLevel` preserves `baseLevel <= 0` as `0`, matching `Simulation.ResolveDefense` LVL 0 rules); removed `ISameTickStunGuardAbility` and `LiShuwenT.DamageReduction` (`0%`, skipping `LiShuwenTStanceModifier` when `0`) so T takes full damage and cancels on stun while still resisting knockback alone.
  - **Cooldowns & Q2 mark window**: doubled all Li Shuwen cooldowns except `LiShuwenR` (`35` s): `Q 18`, `W 10`, `E 14`, `F 40`, `ShadowF 36`, `T 44`, `G 240` s; shortened `LiShuwenQ.RecastWindow` to `1.0` s base and `LiShuwenQ.GhostRecastWindow` to `1.5` s with `LiShuwenTalents.GhostLunge`.
  - **Stat-split scaling**: Q/Q2/E/base W/W finisher + wall-slams scale with `Unit.Strength`, R and `LiShuwenTalents.FlurryOfStrikes` clone rapid hits scale with `Unit.Agility`, and T scales with `Unit.Agility + Unit.Strength` (`6.0 × (AGI + STR)`).
- 2026-12-05 — White talents for Li Shuwen, Ikki & Zenitsu + Ikki Cursed Shura `-5 MS/stack` (`Ability.cs`, `Unit.cs`, `SimulationState.cs`, `SimulationOrders.cs`, `Talents.cs`, `LiShuwenTalents.cs`, `IkkiTalents.cs`, `ZenitsuTalents.cs`, `TalentVisuals.LiShuwen.cs`, `TalentVisuals.Ikki.cs`, `TalentVisuals.Zenitsu.cs`, `HudModifiers.Ikki.cs`, `UnitViews.Ikki.cs`, `LiShuwenWhiteTalentTests.cs`, `IkkiWhiteTalentTests.cs`, `ZenitsuWhiteTalentTests.cs`):
  - **Shared Core stat & range hooks**: extended `IPassiveStatsAbility` with default-implemented `IPassiveStatsAbility.MaxHealthBonus`, `IPassiveStatsAbility.StrengthBonus`, `IPassiveStatsAbility.AgilityBonus`, `IPassiveStatsAbility.IntelligenceBonus`, and `IPassiveStatsAbility.MoveSpeedBonus` (wired into `Unit.MaxHealth`, `Unit.Strength`, `Unit.Agility`, `Unit.Intelligence`, `Unit.CurrentMoveSpeed`; `SimulationState.cs` serializes `Unit.BaseMaxHealth` to avoid double-counting passive HP on snapshot load, and `Simulation.UnlockTalent` / `Simulation.ResetTalents` adjust live `Unit.Health` by the max-HP delta); added `Ability.UnitCastRangeFor` for talent-extended unit-target ranges in `SimulationOrders.cs`. Hero white-talent stat nodes are permanent and ignore `Unit.ArePassivesDisabled`.
  - **24 White talents (no magic resistance)**: filled all 8 White nodes (`0..7`) on `TalentCatalog.LiShuwenTree` (`LiShuwenTalents.IronFist`..`LiShuwenTalents.YinYangFlow`, with `LiShuwenTalents.YinYangFlow` nerfed to `+2` s shred and `+15%` Harmony/Destruction gain with no heal boost), `TalentCatalog.IkkiTree` (`IkkiTalents.HonedTechnique`..`IkkiTalents.FirstLevelEye`, dynamically resizing `IkkiD` passive ring VFX via `UnitViews.Ikki.cs`), and `TalentCatalog.ZenitsuTree` (`ZenitsuTalents.LightningAgility`..`ZenitsuTalents.TempestWrath`, supporting `12` max stored charge across snapshots and Dante's Clock).
  - **Ikki Red #2 (`IkkiTalents.CursedShura`) speed drain**: added `IkkiTalents.CursedShuraMoveSpeedDrainPerStack` (`-5` move speed per stack) to `IkkiShuraDrainModifier` (`Modifier.MoveSpeedBonus`) and subtracted it inside `IkkiF.EffectiveMoveSpeed` (clamped `>= 0`) so `CombatBoostModifier.MoveSpeedAbsolute` genuinely loses `5` MS/s until dispelled.
  - **Meditation stun/disable guard, icons & Q `ktp` charge**: tightened `LiShuwenD` to block Meditation and Shadow-Walk under any stun, anchor, modifier action blocker, item hide, lock, or `LenJuggleModifier` while preserving Meditation regen/Harmony/CD ticks during `LiShuwenD.IsShadowWalking`; promoted `Hud/li_shuwen_w_flurry` to default W icon and `Hud/li_shuwen_q` to `LiShuwenQRecast`; switched `LiShuwenQ` charge clip to `ktp` (`Rate = 1.20` hitting coiled peak at `2.40` s) while keeping `wuerda` (`DashMinStartTime = 8.10`) for the dash.
- 2026-12-05 — Balance & bugfix pass across Ikki, Emiya Shirou, Li Shuwen, Zenitsu & Holy Grail (`Ability.cs`, `SimulationOrders.cs`, `RoundState.cs`, `SimulationMatch.cs`, `Items.cs`, `SimulationItems.cs`, `Modifier.cs`, `MasterShiroBarrage.cs`, `MasterShiroBarrage.Clash.cs`, `IkkiTalents.cs`, `IkkiBook.cs`, `LiShuwen.cs`, `li_shuwen_abilities.kv.txt`, `ZenitsuD.cs`, `ZenitsuW.cs`, `ZenitsuChargedDash.cs`, `ZenitsuF.cs`, `PlayerInput.cs`, `PlayerInput.Overlays.cs`, `UnitViews.cs`, `UnitViews.Ikki.cs`, `UnitViews.Shiro.cs`, `UnitViews.ShiroFx.cs`, `UnitViews.FxHelpers.cs`, `UnitViews.Zenitsu.cs`):
  - **Holy Grail & Shirou**: removed Shard of Anti-Magic (`RoundState.GrailBoonCount = 3`: `RoundState.BoonStats`, `RoundState.BoonEmpoweredSeals`, `RoundState.BoonMasterUpgrade`, removed from Grail HUD/Codex/Projection); set `ShiroCastMode.SelfOrbit` (`ShiroSwordOrbitModifier.SwordLevel`) and `ShiroCastMode.EnemyHoming` swords to LVL 1 while keeping ground `ShiroCastMode.Point` swords at LVL 2 (identifying sword vs pipe via `ShiroSwordBarrage.IsSwordProjectile` rather than `Level >= 2`); added optional `volumeScale` to `UnitViews.PlayPositionalSound` to quiet Shirou impact/clash sounds (`0.42–0.45×`).
  - **Ikki & Li Shuwen**: made `IkkiShuraDrainModifier` undispellable (`CanDispel => false`); removed Book W `+1` CombatLevel bonus from `IkkiTalents.BookMastery`; snapped hero rotation on `Unit.LastTeleportTick` in `UnitViews.cs` and spawned `IkkiT` strike VFX directly from `Unit.Position`/`Unit.Facing` in `UnitViews.Ikki.cs` so `IkkiTalents.PhantomStrike` teleports always slash forward from the destination even at `0.1×` slow-mo; lowered `LiShuwenQ` dash distance to `250–1250`.
  - **Zenitsu**: fixed `ZenitsuTalents.ThunderRetaliation` not proccing when taking damage while already at max charge, removed its knockback blast, and added a strong debuff dispel + `ISameTickStunGuardAbility` on `ZenitsuD`; added `Ability.CancelsOnMoveOrOtherCastFor` so base `ZenitsuD` cannot be self-canceled without `ZenitsuTalents.ThunderBreathing`; enabled hold-to-aim W zigzag preview in `CastMode.Quick` as well as `CastMode.QuickRelease` (`PlayerInput.cs`, `PlayerInput.Overlays.cs`); replaced W obstacle bouncing in `ZenitsuTalents.RicochetFlash` with T-style half-charge lightning pulses (`50%` charge of Q/W/E/R/F via `ZenitsuD.LastChargePulseTick` + `4261000_seal.vpcf`).
- 2026-12-05 — Masters (Rin toggle, Len stealth, Kiritsugu shot & Blink Dagger), Fate Pig, Li Shuwen G audio, Ikki G slow cap & Zenitsu Lightning AoE dodge (`MasterCore.cs`, `SimulationMasters.cs`, `GameNet.cs`, `HeroPanel.MasterAndTooltips.cs`, `HeroPanel.Slots.cs`, `MasterKiritsugu.cs`, `Items.cs`, `BlackMarketState.cs`, `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `SimulationCombat.cs`, `IkkiCombo.cs`, `ZenitsuChargedDash.cs`, `FogOfWarView.cs`, `EnemyVisionConeView.cs`, `UnitViews.cs`, `UnitViews.Ikki.cs`, `UnitViews.Zenitsu.cs`, `UnitViews.VespaCombo.cs`, `UnitViews.LiShuwenGCombo.cs`, `ItemVisuals.cs`):
  - **Upgraded Rin passive toggle (`MasterProvisionPassive.DisableZelretchComboRefresh`, `Simulation.ToggleMasterPassive`, `MatchActionKind.ToggleMasterPassive`)**: clickable on both the Master quick-bar and Rin's main skill bar when `Unit.MasterUpgraded` (synced via `MatchActionBroadcast` + `MasterProvisionPassive.WriteState`/`MasterProvisionPassive.ReadState` so it works during Buy Phase and while Rin is parked); when toggled off (`G✕` badge), `ItemId.ZelretchSword` skips `Ability.IsCombo` abilities so players can refresh basic skills without incurring a 120–400 s combo cooldown sum.
  - **Len stealth telegraph suppression (`Simulation.HasLenStealth`)**: suppresses `Unit.RevealsOwnerToEnemies` in `Simulation.IsVisibleToTeam`, `FogOfWarView`, and `UnitViews.VespaCombo.cs` (hiding `VespaCombo`/`LiShuwenCombo` FoW/minimap highlights), hides enemy-only warnings (`ZenitsuF` warning beams & strike shake, `EnemyVisionConeView` for `LiShuwenQ`, `IkkiD` radius ring), and converts global 2D enemy-audible hero sounds (`VespaCombo` windup/throw, `LiShuwenCombo` stance/extra audio, `IkkiCombo` OST) into 3D FoW-gated local audio.
  - **Kiritsugu bullet & Purple-tier `ItemId.BlinkDagger` (`Assets/Data/Resources/npc/items/blink_dagger.kv.txt`, `Assets/Fbt/View/Resources/Hud/item_blink_dagger.png`)**: buffed `KiritsuguShot.BulletSpeed` `+35%` (`1200 → 1620`) and `KiritsuguShot.BulletDistance` `+15%` (`1200 → 1380`); added fragile 1-charge `ItemId.BlinkDagger` (`3000` gold in `BlackMarketTier.Purple`, `15` s shared CD across duplicates, instant turn-free `800` u teleport + `1` s `InvisibleModifier`, disappears on use or any `> 0` damage taken in main inventory via `Simulation.BreakFragileItemsOnDamage`).
  - **Fate Pig, Li Shuwen G extra audio, Ikki G cap & Zenitsu AoE dodge**: locked `ItemId.FatePig` strictly to `ItemCatalog.CombatLevelOf` `3` (ignoring `Simulation.BoostCombatLevel`) and disabled parry-detonation inside `Simulation.ParryProjectile` so parrying reflects it cleanly without exploding; added `UnitViews.LiShuwenGExtraSound` (`Assets/Art/Audio/Resources/Audio/LiShuwen/li_shuwen_g_combo_extra.mp3`) layered over `LiShuwenCombo` voices with a `3.0` s cutoff if the dash misses (tightened to `2.7` s below); capped `IkkiComboTimeSlowModifier.SlowPercent` at `IkkiCombo.BaseSlowCap` (`50%`) or `IkkiCombo.CursedShuraSlowCap` (`65%` with `IkkiTalents.CursedShura`) on top of the 1:1 missing-HP curve; moved `ZenitsuChargedDash.IsDirectOnlyActive` AoE immunity behind `ZenitsuTalents.HasLightningForm`.
- 2026-12-05 — Shirou sequential stages / upgraded self+ally F / 20 s F CD / complete-stage icon, Li Shuwen & Ikki balance nerfs, Zenitsu D completion charge & unified Vespa-style talent descriptions (`MasterCore.cs`, `MasterShiro.cs`, `MasterShiroBarrage.cs`, `MasterShiroBarrage.Clash.cs`, `shiro.kv.txt`, `AbilityVisuals.cs`, `AbilityVisuals.Masters.cs`, `HudModifiers.Masters.cs`, `UnitViews.Shiro.cs`, `CodexCatalog.cs`, `li_shuwen_abilities.kv.txt`, `LiShuwenR.cs`, `UnitViews.LiShuwenGCombo.cs`, `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.LiShuwen.cs`, `ikki_abilities.kv.txt`, `IkkiTalents.cs`, `AbilityVisuals.Ikki.cs`, `TalentVisuals.Ikki.cs`, `ZenitsuD.cs`, `ZenitsuTalents.cs`, `AbilityVisuals.Zenitsu.cs`, `TalentVisuals.Zenitsu.cs`):
  - **Shirou strictly sequential 7 stages & upgraded self/ally F**: fixed stage-skip bugs in `ShiroEvolution.ComputeStagesMask` so Stage N cannot activate until Stages 1..N-1 are closed (early `Unit.MasterUpgraded` no longer grants swords, Stage 7 homing/slow, or early `-1` max-seal penalty lift in `MasterCore` / `ShiroEvolution.Sync` before Stages 1..6 complete); raised `ShiroSwordBarrage` cooldown to `20` s; gated `ShiroCastMode.SelfOrbit` on `Unit.MasterUpgraded` (at Stage 5+) and extended it to target alive ally heroes within `ShiroSwordBarrage.Range` (scanning all same-team `ShiroSwordOrbitModifier` holders with serialized `ShiroMaterializingSword.AnchorUnitId`); swapped Shirou passive & `ShiroEvolutionModifier` buff icons to `Assets/Fbt/View/Resources/Hud/shiro_passive_complete.png` when `ShiroEvolution.HasAllStages` (`0x7F`).
  - **Li Shuwen, Ikki, Zenitsu balance & Vespa-style talent copy**: set `LiShuwenShadowF` CD to `20` s and `LiShuwenF` CD to `30` s, set `LiShuwenR` strikes to LVL `0` while keeping the `LiShuwenTalents.PhantomAssault` glasses projectile at LVL `1` (`LiShuwenR.GlassesCombatLevel`), cut Li Shuwen stat scalings by `35%` across Q/Q2/W/E/R/F/ShadowF/G (`20 → 13`) and `50%` on `LiShuwenT` (`6.0 → 3.0`), and tightened `UnitViews.LiShuwenGCombo.cs` extra-audio miss cutoff to `2.7` s; halved `IkkiTalents.CursedShuraAllStatsBonus` (`35 → 17.5`) and `IkkiTalents.CursedShuraMoveSpeedBonus` (`150 → 75`, `725` MS / `765` with `IkkiTalents.ShuraStride`), and cut `IkkiW` (`3.5 → 2.975`) & `IkkiEE` (`5.0 → 4.25`) by `15%` and `IkkiT` (`6.0/5.0 → 3.9/3.25`) by `35%`; made `ZenitsuD` with `ZenitsuTalents.ThunderBreathing` stack its base completion charge (`3` / `4`) on top of HP-regen charge; rewrote `TalentVisuals.Ikki.cs`, `TalentVisuals.Zenitsu.cs`, and `TalentVisuals.LiShuwen.cs` descriptions to match `TalentVisuals.Vespa.cs` concise factual White/Yellow and `•`-bullet Red formatting.
- 2026-12-05 — Li Shuwen Shadow-Walk True Sight / AoE / speed / skill-only passive, R screen-flip roll & Shirou F vision cancel / immediate upgrade seal lift (`SimulationItems.cs`, `SimulationItems.Deployables.cs`, `SimulationCombat.cs`, `SimulationOrders.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `LiShuwenD.cs`, `LiShuwenTalents.cs`, `LiShuwenR.cs`, `FollowCamera.cs`, `UnitViews.cs`, `UnitViews.Items.cs`, `UnitBars.cs`, `HudMinimap.cs`, `GameHud.Overlays.cs`, `HudModifiers.cs`, `HudModifiers.LiShuwen.cs`, `MasterCore.cs`, `MasterShiro.cs`, `MasterShiroBarrage.cs`, `CodexCatalog.cs`):
  - **Shadow-Walk True Sight reveal, AoE protection, damage break & uncapped speed tracking**: added `Simulation.IsCamouflagedFrom` and `Simulation.IsDirectOnlyFrom` so `LiShuwenD.IsShadowWalking` blocks both enemy clicks and enemy AoE hits until exposed by True Sight (`Simulation.HasTrueSight`, e.g. `ItemId.WardSentry`, which also restores enemy hover/outline/HP bar/ring/chevron/minimap visibility and translucent silhouette contour), cancels immediately on any external `damage > 0` in `LiShuwenD.OnOwnerTookDamage`, and moves Shadow-Walk tracking into `Ability.FollowAfterDashes` without the `520` u/s cap so Li Shuwen matches fast sprint and dash speeds (still breaking on `> 750` u single-tick blinks).
  - **Skill-only Li Shuwen passive & R cardinal screen-flip**: moved `LiShuwenD` shred/Harmony/Destruction dealt-damage triggers out of `Ability.OnOwnerDealtDamage` into `LiShuwenTalents.DealSkillDamage` so auto-attacks, items, reflected attacks, and Master abilities never proc it; switched `LiShuwenR` `LiShuwenTalents.PhantomAssault` disorientation from horizontal Y-yaw orbit to cardinal optical-axis screen roll (`180°`, `-90°`, `+90°` in `FollowCamera` with screen-aligned XZ panning) flipping top/bottom/left/right perception cleanly without backface-culling glitches.
  - **Shirou F vision cancel & immediate `-1` max seal removal**: overrode `Ability.CanCompleteCast` on `ShiroSwordBarrage` (and guarded `ShiroCastMode.EnemyHoming` in `Ability.Execute`) so losing sight of the enemy cancels the 1.0 s cast without cooldown and parks Shirou; tracked `ShiroEvolutionModifier.MasterUpgraded` so `ShiroEvolutionModifier.HasMaxSealPenalty` and `MasterCore.MaxManaForRound` lift the `-1` max seal debuff immediately upon Master Upgrade while keeping Stages 1–7 strictly sequential.
- 2026-12-05 — Len cat True Sight & Last Dream copy, Li Shuwen R `0.7` s disorient & Shadow-Walk unseen cast / True Sight slow / `15` s CD (`Ability.cs`, `MasterLen.cs`, `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `SimulationCombat.cs`, `SimulationOrders.cs`, `LiShuwenD.cs`, `LiShuwenShredModifier.cs`, `LiShuwenR.cs`, `li_shuwen_abilities.kv.txt`, `AbilityVisuals.Masters.cs`, `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.LiShuwen.cs`, `HudModifiers.LiShuwen.cs`, `CodexCatalog.cs`):
  - **Len cat True Sight (`Ability.GrantsTrueSightInVision`, `LenDream`) & Last Dream clarity**: moved the vision/True Sight helpers from `SimulationItems.cs` to `SimulationItems.Deployables.cs` and added `Ability.GrantsTrueSightInVision` (overridden on `LenDream` while `MasterState.Active` and `Unit.MasterIsLenCat`), so Len's cat grants True Sight across her `Simulation.MasterVisionRange` (`1200` u, respecting line of sight) inside `Simulation.HasTrueSight` without hero hardcoding; rewrote `AbilityVisuals.Masters.cs` and `CodexCatalog` Last Dream copy for `LenDream` / `LenSwap` to explain triggers, `Unit.IsDirectOnly` AoE immunity, usable common seals, survival return vs direct-hit downing.
  - **Li Shuwen R `0.7` s disorient & Shadow-Walk upgrades**: lowered `LiShuwenR.DisorientDuration` (`2.5 → 0.7` s, leaving `LiShuwenShadowF` `3.0` s intact); extracted `LiShuwenShredModifier.cs` out of `LiShuwenD.cs`; allowed `LiShuwenD` Shadow-Walk (`LiShuwenTalents.GrandmasterFlow`) outside Meditation whenever `!Simulation.IsVisibleToTeam` for the target's team, gated new-target entry behind a serialized `15` s `LiShuwenD.ShadowCooldown` (`LiShuwenD.ShadowCooldownRemaining`, exposed via `Ability.ChargeCooldown`, reset by `IChargeAbility.RefillCharges`, round reset, and `Simulation.Wtf`), and slowed True-Sight-exposed Shadow-Walk follow speed (`LiShuwenD.ShadowTrueSightSpeedMultiplier = 0.55`) and facing copy (`LiShuwenD.ShadowTrueSightTurnMultiplier = 0.18` via `Simulation.StepFacingToward`, syncing `Unit.FacingGoal`).
- 2026-12-05 — Damage balance pass (Ikki `-35%` net, Li Shuwen default/Harmony scalings with `0.1` Destruction stats/pt, MR shred `0.25%`, T extra `-15%`, no backstab on G, Zenitsu T `-35%` & `-15` AGI) & Ikki Cursed Shura cast-time drain (`ikki_abilities.kv.txt`, `IkkiTalents.cs`, `Ikki.cs`, `IkkiCombo.cs`, `UnitViews.Ikki.cs`, `li_shuwen_abilities.kv.txt`, `LiShuwenTalents.cs`, `LiShuwenD.cs`, `LiShuwenShredModifier.cs`, `LiShuwenCombo.cs`, `zenitsu.kv.txt`, `zenitsu_abilities.kv.txt`, `AbilityVisuals.Ikki.cs`, `HudModifiers.Ikki.cs`, `TalentVisuals.Ikki.cs`, `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.LiShuwen.cs`, `AbilityVisuals.Zenitsu.cs`, `TalentVisuals.Zenitsu.cs`):
  - **Ikki `-35%` damage & Cursed Shura cast-time drain**: set all `ikki_abilities.kv.txt` damage multipliers to `0.65×` (`Q 1.625`, `W 1.93375`, `E2 2.7625`, `F-F 6.5 + 22.75%`, `T 2.535 + 2.1125`) and White talent damage bonuses (`IkkiTalents.KeenEdgeQDamageBonus 0.325`, `IkkiTalents.PiercingLungeWDamageBonus 0.325`, `IkkiTalents.ElusiveShadowE2DamageBonus 0.455`) while keeping base stats unchanged so Master scaling is unaffected; added `IkkiShuraDrainModifier.CastTimePenalty` (`+0.05` s per `10` stacks via `IkkiTalents.CursedShuraCastPenaltyStep` / `IkkiTalents.CursedShuraCastPenaltyIntervalStacks`) to non-combo abilities with non-zero base cast time (`IkkiQ`, `IkkiW`, `IkkiEE`, `IkkiF`, `IkkiT`), excluding instant abilities and `IkkiCombo` (G), while scaling `Ability.CastAnimationRateScale` inversely (`baseCastTime / actualCastTime`) plus `IkkiT` prep ghost rate/vortex duration so strike/release frames stay synced.
  - **Li Shuwen shared KV scalings, `0.1` Destruction stats/pt, `0.25%` MR shred, T `-15%` & G no-backstab**: kept Base, `LiShuwenTalents.GrandmasterFlow` (Harmony), and `LiShuwenTalents.LethalShadow` (Destruction) on the same default `li_shuwen_abilities.kv.txt` scalings (`Q 1.1–3.02`, `Q2 0.99`, `W 1.54`, `E 1.21`, `R 0.635`, `F 1.375/1.92/2.2`, `ShadowF 1.1`, `G 11.0`, `T 2.155` incl. extra `-15%`, White `WallCrusher 1.0`, `OneInchPower 0.72`, `CloseQuarters 0.21`) with no hidden path damage multiplier; balanced `LiShuwenTalents.LethalShadow` (Pure damage + `2×` backstabs) by cutting `LiShuwenD.DestructionStatsPerPoint` (`0.3 → 0.1`, max `+10` all stats at `100` Destruction instead of `+30`), halved MR shred per stack (`0.5% → 0.25%` base, `1.0% → 0.5%` Harmony), and passed `allowBackstab: false` on `LiShuwenCombo` (G) so `LiShuwenTalents.LethalShadow` never doubles combo damage from behind.
  - **Zenitsu T `-35%` & `-15` AGI**: lowered `zenitsu.kv.txt` base Agility (`72 → 57`) and cut all `ZenitsuT` damage multipliers in `zenitsu_abilities.kv.txt` by `35%` (`0.975`, `1.95`, `0.975–3.9`, charge pulses `0.325`, also reflected in `ZenitsuTalents.RicochetFlash` pulses).
- 2026-12-05 — Li Shuwen Shadow F `1.5` s scramble & Ilyasviel Blessing resource-gain copy/tests (`li_shuwen_abilities.kv.txt`, `LiShuwenShadowF.cs`, `TalentVisuals.LiShuwen.cs`, `AbilityVisuals.LiShuwen.cs`, `AbilityVisuals.Masters.cs`, `HudModifiers.cs`, `CodexCatalog.cs`, `LiShuwenFTests.cs`, `LiShuwenWhiteTalentTests.cs`):
  - Cut `LiShuwenShadowF.ScrambleDuration` (`scramble_duration`) from `3.0` s to `1.5` s while keeping `3.0` s vision blind and invisibility intact.
  - Verified `LiShuwenD` Harmony (Meditation/Shadow-Walk) and Destruction (skill damage dealt) gains already multiply by `Unit.ResourceGainMultiplier` (`IlyasvielBlessingModifier` `+25%` / `+35%`, without scaling Harmony/Destruction loss), updated `AbilityVisuals.Masters.cs` / `HudModifiers.cs` / `CodexCatalog` / `AbilityVisuals.LiShuwen.cs` tooltips to list resource gain (charge, Shin, Harmony, Destruction) and live boosted rates, and added `LiShuwenWhiteTalentTests` coverage.
