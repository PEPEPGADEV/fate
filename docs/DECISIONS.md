# Decisions

Why things are the way they are. Search by section heading or keyword rather than reading
end-to-end. One entry per decision: date — decision. Why. (Rejected alternatives.) When a
decision is replaced, edit its entry in place and keep the old choice in the rejected list
with the reason; do not append a contradicting entry. Read the relevant section before
re-opening a settled question.

Sections: **Engine and tools** · **Agent workflow and knowledge** · **Core simulation & combat** ·
**Heroes, masters & match systems** · **Networking** · **Content pipeline & VFX** ·
**HUD, camera & controls** · **Map & navigation**.

## Engine and tools

- 2026-11-08 — Unity 6.3 LTS, URP. A long project needs a stable editor and plugin
  support. (6.6 update release: shorter support.)
- 2026-11-08 — MCP for Unity (CoplayDev) for editor control; Unity CLI for editor and
  module installs. (Official Unity AI MCP: needs a subscription, status unclear.)
- 2026-11-08 — Multiplayer Play Mode 2.0.2 for local multi-client tests: a second player
  without a build, editor-only, any netcode. (Builds: slow loop.)
- 2026-11-08 — Git + LFS for binaries.
- 2026-12-01 (updated 2026-12-08) — Windows Release Publisher & Binary Delta Launcher
  (`ReleasePublisherWindow`, `Tools/Launcher/publish-release.ps1`, standalone .NET Framework 4.8
  WinForms launcher in `Tools/Launcher/FbtLauncher.csproj` v1.1.0, streaming patcher
  `Tools/Launcher/BinaryPatch.cs`, .NET 10 diff generator `Tools/Launcher/DiffTool/FbtDiffTool.csproj`):
  publish a SHA-256 GitHub Release manifest plus bsdiff-style 3-stream GZip (FBTD1) binary patches
  for changed files ≥ 256 KB (keeping up to 5-hop patch chains across releases via local base-file
  cache and automatic fallback to full `.gz` files). Cuts typical code/KV updates from ~27 MB to ~1.1 MB
  and Fuyuki scene updates (`sharedassets0.assets`) from ~102 MB to ~1.4 MB while keeping zero external
  runtime dependencies. (Full-zip re-downloads: slow iteration; Unity Addressables: high rewrite cost
  across 43 `Resources.Load` sites and still leaves IL2CPP `GameAssembly.dll` monolithic; external
  native xdelta3/bsdiff binaries: extra install/shipping dependency.)

## Agent workflow and knowledge

- 2026-11-08 — The agent makes design decisions and edits the roadmap itself,
  asking only when unsure or when a choice is hard to undo. VFX design (step 5)
  needs agreement.
- 2026-11-08 (updated 2026-12-07) — Knowledge for future agent sessions lives in
  the repo, one place per fact: code and EditMode tests (`Fbt.Core.Tests`,
  `Fbt.View.Tests`), `docs/STATUS.md` (read explicitly at task start; byte-capped at
  6500 B / 65 lines with readable line wrapping — never `@`-inlined in `AGENTS.md`),
  `.agents/rules` (`*.md` files with `trigger: glob` frontmatter containing only
  layer-specific traps without duplicating `AGENTS.md`, also read explicitly before
  planning/subagents), `docs/ARCHITECTURE.md` (byte-capped at 26 KB), `docs/API_INDEX.md`
  (searched by layer section rather than read end-to-end; regenerated via
  `ApiIndexGenerator`), `docs/VFX_RUNTIME.md`, `docs/ABILITIES.md`, this file
  (section-indexed for keyword search rather than capped at an arbitrary line count),
  and explicit `git status --short` checks. `/handoff` refreshes them;
  `DocsFreshnessTests` verifies backticked identifiers/paths, `docs/API_INDEX.md`
  freshness, byte/line budgets, `.cs` line caps, shared-`Fbt.Core` hero isolation,
  and a shared-View/HUD hero-reference ratchet (`DocsFreshnessTests.ViewSharedFiles_DoNotAddSpecificHeroReferences`).
  (Rejected: `@[docs/STATUS.md]` inside `AGENTS.md` — Antigravity's 24 KB per-rule cap
  truncated all rules below line 9 once `STATUS.md` grew; strict 50-line prose caps that
  encouraged 800-char single-line walls; reading the full 69 KB `docs/API_INDEX.md` or
  293 KB `docs/DECISIONS.md` linearly; duplicating `AGENTS.md` policies in every layer
  rule file; agent auto-memory, vector RAG, or raw chat history.)
- 2026-12-07 — Rolling pre-release Patch Notes & Codex sync: every balance or gameplay-mechanics
  change updates the top entry in `PatchNotesPanel.cs` (`PatchNotesPanel.Versions` `[0]`, which
  also feeds Codex `"НОВОЕ"` badges) and keeps Codex/tooltip descriptions (`AbilityVisual`,
  `TalentVisual`, `ItemVisual`, `CodexCatalog`) synchronized; the patch version number is bumped
  only right before a release. (Rejected: bumping version numbers per session — fragments release
  changelogs; leaving `PatchNotesPanel.cs` manual-only — drifts out of sync with live balance.)
- 2026-12-06 — Raised `DocsFreshnessTests.DefaultMaxSourceLines` from `800` (with
  per-file legacy ratchet overrides) to `1200`, keeping `~700–800` lines as a soft
  guideline in `AGENTS.md` and `.agents/rules`. Why: a hard 800-line ceiling caused
  25+ production files to cluster at 780–800 lines, inducing single-line code-golfing
  and artificial partial splits for minor edits; `1200` remains a safety brake
  against runaway 2000+ line God-files while preserving clean formatting and cohesion.
  (Rejected: hard `800`-line test cap with legacy ratchet; removing the cap
  entirely — uncapped test files already grew past 2400 lines.)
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
    side-profile cinematic angle (`UnitViews.ActiveSideCamera` / `UnitViews.ComputeVespaSideCameraFrame`, picking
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
- 2026-11-28 (updated 2026-12-06) — Rounds, Economy, Holy Grail & Relics (`Assets/Fbt/Core/Match`,
  `RoundState`, `Ability.IsLocked` from `round_system.lua`, `holy_grail.lua`,
  `hero_relics`, `holy_grail_anti_stun`, `zelretch_sword` / `item_zelretch_sword`)
  serialize behind a 1-byte enabled flag, use 6+6 inventory/stash slots without
  a backpack, route items via 60 Hz `OrderKind.UseItem` and shop/Grail via
  reliable `MatchActionBroadcast`, sync `MapSky.PresetForRound`, port
  `CreateSpiralSphere` + `particles/items2_fx/refresher.vpcf`, restore all round
  heroes to full `Unit.MaxHealth` on round end/start (replacing the earlier 50%
  max-HP living-hero heal so every duel round opens at full health, while keeping
  Master HP persistence in `MasterCore`), and grant an undispellable
  `RoundStartHasteModifier` (`+300` `Modifier.MoveSpeedBonus` for `15` s,
  `RoundState.RoundStartMoveSpeedBonus` / `RoundState.RoundStartMoveSpeedDuration`,
  paused during `RoundState.InBuyPhase` so the full 15 s rollout runs after Buy
  Phase without a client-prediction speed jump; rejected: ticking down during Buy
  Phase or overriding `Modifier.MoveSpeedAbsolute` holds/stances).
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
- 2026-11-30 (updated 2026-12-06) — Item UX, stun interaction & Base-shop Relics (`SimulationItems.cs`,
  `SimulationItems.Deployables.cs`, `SimulationMatch.cs`, `Items.cs`, `VanishStepModifier`, `RoundState`):
  non-immediate targeted items (`!ItemCatalog.IsImmediate`) store `Unit.PendingItemSlot`
  and turn (`Simulation.ItemCastTurnToleranceCos` `0.98f`) before spending charges or
  breaking invisibility (cancelled by move/stop/cast/attack/stun); `VanishStepModifier`
  cancels cleanly if stunned during its `0.5 s` fade delay (stun immunity still
  blocks stun); `ItemId.PigBrick`, `ItemId.PigBrickPoint`, and `ItemId.FatePig`
  stack unbounded (`ItemCatalog.IsStackable` / `ItemCatalog.MaxStackCharges`) just
  like `ItemId.TeterivBeer` & wards, with pack-sized (`ItemCatalog.InitialCharges`)
  grace and 50% sell refunds in `Simulation.GetSellRefund`/`Simulation.SellItem`
  and `HeroPanel`; `Simulation.SwapItemSlots` and `Simulation.TransferStashToInventory` merge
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
- 2026-12-07 — Li Shuwen Q2, Harmony CDR & knockback cleanup (`li_shuwen_abilities.kv.txt`, `LiShuwen.cs`,
  `LiShuwenD.cs`, `LiShuwenTalents.cs`): set `LiShuwenQRecast` to no-LVL (`CombatLevel = 0`) and `1.0` multiplier
  (was `LVL 1`, `0.99`); fixed `LiShuwenD` Harmony CDR bitmask to key by `Ability.CastFrom ?? sourceAbility` and
  clear only on primary casts (`CastFrom == null`) so Q + Q2 cuts Q's cooldown once (up to `-50%` at 50 stacks)
  instead of twice (`-100%`); normalized `LiShuwenD.KnockbackBaseMultiplier` from `0.65` to `1.0` by baking the
  `0.65` baseline directly into Li Shuwen's KV knockback distances and tornado push speed (rescaling per-stack growth
  to `+4.5%` distance / `+5%` speed so 0-stack, Destruction, and 50-stack knockback stay unchanged while tooltips no
  longer explain a hidden `-35%` base penalty); aligned `LiShuwenD.DestructionLossPerSecondMeditation` to `12.5/s`
  (matching `+12.5/s` Harmony gain). (Rejected: keeping `-35%` hidden base knockback multiplier in tooltips.)
- 2026-12-07 — Strashilka armed-time ramp, Li Shuwen G/T/E fixes, Shirou BM surcharge & Zenitsu D (`Strashilka.cs`,
  `Items.cs`, `strashilka.kv.txt`, `LiShuwenD.cs`, `LiShuwenCombo.cs`, `LiShuwenT.cs`, `LiShuwenE.cs`, `MasterShiro.cs`,
  `shiro.kv.txt`, `zenitsu_abilities.kv.txt`):
  - **Strashilka (`StrashilkaMineAbility`)**: raised price `10000 -> 12500` and tracked serialized `StrashilkaMineAbility.ArmedElapsed`
    while `StrashilkaMineStage.Armed` so stun + revoke duration scales linearly from `0.5 s` (`ItemCatalog.StrashilkaMinStunDuration`)
    up to `4.5 s` (`ItemCatalog.StrashilkaStunDuration`) over `20 s` (`ItemCatalog.StrashilkaRampDuration`, crossing the hunter's
    `2.5 s` dash arrival at `10 s`), preventing instant point-blank drop cheese while preserving full trap reward.
  - **Li Shuwen**: enabled Harmony on-hit stack CDR (`LiShuwenD.TryApplyHarmonyCooldownReduction`) for `LiShuwenCombo` (G) on
    non-countered dash hit (deduplicated per cast via `harmonyCdrAppliedMask` so lethal G finishes still refund CD; meditation
    passive CDR still skips G); restricted `LiShuwenT` Destruction target-lock (`LiShuwenT.DestructionJabRange`, `TriggerRadius + 45 = 150`)
    to point-blank jab hits so distant enemies in the cone trigger the normal shockwave cone + jab stun instead of remote locked pokes;
    updated `LiShuwenE` TwinBarge (`LiShuwenTalents.TwinBarge`) to mirror clone spawn distance across the nearest visible enemy in the
    dash corridor (`min(baseReach, 2 * along)`, clearance `110`) so caster and clone collide simultaneously on close targets.
  - **Economy & Zenitsu**: raised `ShiroProjection.BlackMarketCostBonusPercent` from `+50%` to `+75%` (`black_market_cost_bonus_pct`),
    and lowered `ZenitsuD` base `finisher_damage_multiplier` from `2.0` to `1.75` (`2.25` with `ZenitsuTalents.ThunderclapFinisher`).
- 2026-12-07 — Zenitsu stun removal, basic-dispel marks & faster `ZenitsuD` finisher (`zenitsu_abilities.kv.txt`,
  `ZenitsuChargedDash.cs`, `ZenitsuD.cs`, `ZenitsuF.cs`, `ZenitsuR.cs`, `ZenitsuT.cs`, `ZenitsuTalents.cs`,
  `AbilityVisuals.Zenitsu.cs`, `TalentVisuals.Zenitsu.cs`, `PatchNotesPanel.cs`):
  - Removed all hit stuns across `ZenitsuQ`, `ZenitsuW`, `ZenitsuE` dash hits, `ZenitsuD` mark bursts, `ZenitsuR`
    approach/final hits, `ZenitsuF`, `ZenitsuTalents.ThunderclapFinisher` (`FinisherStunBonus = 0`), and
    `ZenitsuTalents.ThunderRetaliation` (`RetaliationStunDuration = 0`), keeping only airborne knockup disables on
    full-charge `ZenitsuE` (`ZenitsuE.AirDuration`) / charged `ZenitsuR` (knockup later removed 2026-12-08) and micro-stuns on
    `ZenitsuT` (`0.195 s` charge pulses, `0.15 s` close passes and close/distant final dashes).
  - Made `ZenitsuD` marks removable by basic debuff dispels (`ZenitsuD.OnEnemyDispelled` no longer requires `strong`),
    clearing `ZenitsuD.Finishing` when the last mark is dispelled.
  - Sped up `ZenitsuD` mark detonation by 25%: `ZenitsuD.FinisherDelay` `0.6 -> 0.45 s` with `ZenitsuD.FinisherRate`
    `0.75 -> 1.0` so `spell17` still reaches the exact `0.45 s` clip pose on burst.
  - Rebalanced Zenitsu base vs talent damage and `ZenitsuTalents.LightningForm` (`zenitsu.kv.txt`,
    `ZenitsuChargedDash.cs`, `ZenitsuTalents.cs`): raised base Agility `57 -> 64` (+12.3% base damage), lowered
    damage talent scaling (`ZenitsuTalents.LightningAgilityBonus` `12 -> 4`, `ZenitsuTalents.FinisherDamageBonus`
    `0.5 -> 0.25`, `ZenitsuTalents.ZigzagDamagePerJumpBonus` `0.10 -> 0.05`, `ZenitsuTalents.TempestFinalDamageBonus`
    `0.5625 -> 0.25`), kept Pure damage and wall pass-through on `ZenitsuTalents.LightningForm`, and removed AoE
    immunity (`Ability.IsDirectOnlyActive`) from `ZenitsuChargedDash`.
- 2026-12-07 — Li Shuwen E LVL 2 & round-persistent Harmony/Destruction (`li_shuwen_abilities.kv.txt`,
  `LiShuwenE.cs`, `LiShuwenD.cs`, `AbilityVisuals.LiShuwen.cs`, `PatchNotesPanel.cs`, `LiShuwenBalanceTests.cs`):
  - Raised `LiShuwenE` default combat level (`LiShuwenE.BaseCombatLevel`) from `1` to `2`
    (`LiShuwenTalents.LethalShadow` still caps non-zero skills to `1`).
  - Preserved `LiShuwenD.Harmony`, `LiShuwenD.Destruction`, and matching `LiShuwenD.HarmonyStealthActive` across
    `LiShuwenD.OnRoundReset` (keeping `LiShuwenD.ResetSnapshotState` zeroing them on fresh match / rematch) and paused
    `LiShuwenD` meditation while `sim.Rounds.Enabled && (!sim.Rounds.Active || sim.Rounds.InBuyPhase)` so standing
    idle during round intermission or Buy Phase never decays Destruction before combat starts.
  - Reverted `+20%` `LiShuwenTalents.RelentlessAdvance` E damage buff back to dash-only (`+100 u`); kept `LiShuwenE` at LVL 2.
- 2026-12-07 — Zenitsu base Agility `54` & Red 2 (`ZenitsuTalents.EndlessThunder`) rework (`zenitsu.kv.txt`,
  `Order.cs`, `NetPackets.cs`, `Ability.cs`, `SimulationOrders.cs`, `PlayerInput.cs`, `ZenitsuTalents.cs`,
  `ZenitsuD.cs`, `UnitViews.Zenitsu.cs`):
  - Lowered Zenitsu base Agility (`Unit.BaseAgility` in `zenitsu.kv.txt`) from `64` to `54` (`58` with White 1 `+4`).
  - Added hero-agnostic `OrderKind.Interact` + `IGroundZoneInteractAbility` (RMB move-click on active ground zone in
    `PlayerInput.cs`, zero hero coupling, zero extra `InputPacket` bytes).
  - Expanded `ZenitsuTalents.EndlessThunder`: D mark bursts strike targets with F-style lightning
    (`ZenitsuD.CueEndlessMarkLightning`, `zenitsu_strike.vpcf`), dealing `3%` enemy max HP pure damage, `0.1 s`
    micro-stun, `+1` charge, and `-5 s` to the beacon CD; every `20 s` spawns a Zenitsu-only (`ownHeroUnit`)
    clickable `300 u` circle within `300..1200 u` lasting `10 s` (RMB click teleports there with lightning cues,
    `+1` charge, and `-3 s` non-combo CDs; serialized in `ZenitsuD` snapshot state); restored `ZenitsuE` dash-hit
    stun (`0.325–1.625 s`).
- 2026-12-07 — Ikki per-ability RMB cursor-aim toggle & Eternal Shura cleanup (`Ability.cs`, `SimulationOrders.cs`,
  `GameNet.cs`, `HeroPanel.Slots.cs`, `Ikki.cs`, `IkkiBook.cs`, `IkkiT.cs`, `AbilityVisuals.Ikki.cs`,
  `TalentVisuals.Ikki.cs`, `PatchNotesPanel.cs`, `IkkiTalentTests.cs`):
  - Added hero-agnostic `IRightClickToggleAbility`, `Simulation.ToggleAbilityMode`, and reliable
    `MatchActionKind.ToggleAbilityMode` triggered by RMB on HUD ability slots (`HeroPanel.Slots.cs`).
  - Moved cursor-aiming (`IkkiQ.CursorAim` serialized in snapshots, shown via `.toggled` HUD highlight) from
    `IkkiTalents.EternalShura` onto independent RMB toggles for `IkkiQ`, `IkkiW`, `IkkiT`, and `IkkiBookDash` (Q);
    `IkkiTalents.EternalShura` («Вечная Шура») now solely grants passive permanent Shura.
- 2026-12-07 — `IkkiT` charged-release & item reactions, `StrashilkaMineAbility` stealth, and `DanteClockModifier` audit
  (`SimulationOrders.cs`, `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `SimulationMatch.cs`, `Strashilka.cs`,
  `FogOfWarView.cs`, `IkkiT.cs`, `ZenitsuChargedDash.cs`, `ZenitsuF.cs`, `LiShuwen.cs`, `LeiHengQ.cs`,
  `LeiHengModifiers.cs`):
  - `Simulation.CompleteCast` accepts `notifyReaction` so 2nd-press early releases of charged abilities
    (`ZenitsuChargedDash`, `ZenitsuF`, `LiShuwenQ`, `LeiHengQ`, `IkkiT`) trigger `IkkiT.React` without double-firing
    `ZenitsuW`.
  - Added `Simulation.NotifyItemUsed` (`SimulationItems.cs`) so `IkkiT` with `IkkiTalents.PhantomStrike` also reacts
    to enemy item activations (including pre-teleport hook for `ItemId.BlinkDagger` and `BatRecastModifier`).
  - Made armed `Loadouts.StrashilkaMine` hidden from enemies (`Simulation.IsVisibleToTeam` / `FogOfWarView` until
    `StrashilkaMineStage.Opening`) and persistently invisible (`IPassiveStatsAbility.GrantsPersistentInvisibility`) so
    allies render the chest in stealth (`UnitViews.Items.cs`).
  - Hardened `Simulation.FinishDanteClock` (reset lag history & call `Simulation.SyncTimeScales` on revive),
    `SimulationMatch.cs` round stepping (defensive defeat-timer arming when all team heroes are dead after
    `Unit.RoundRevivePending` clears), and `LeiHengBurnModifier` (`breaksInvisibility: false` on burn DoT ticks).
- 2026-12-08 — Zenitsu balance & `IVectorBounceAbility` pass-through input fix (`zenitsu_abilities.kv.txt`,
  `ZenitsuTalents.cs`, `ZenitsuD.cs`, `ZenitsuChargedDash.cs`, `Ability.cs`, `PlayerInput.Vector.cs`,
  `AbilityVisuals.Zenitsu.cs`, `TalentVisuals.Zenitsu.cs`, `PatchNotesPanel.cs`):
  - Removed `ZenitsuTalents.EndlessMarkLightningStun` (`0.1 -> 0 s`), raised `ZenitsuQ`/`ZenitsuW`/`ZenitsuE`
    base cooldown (`15 -> 20 s`), lowered `ZenitsuR`/`ZenitsuT` `Ability.BaseCombatLevel` (`3 -> 2`), and nerfed
    `ZenitsuD` base `finisher_damage_multiplier` by 25% (`1.75 -> 1.3125`).
  - Added `IVectorBounceAbility.PassesThroughTerrain` (`ZenitsuChargedDash.PassesThroughTerrain` returning
    `ZenitsuTalents.HasLightningForm`): when a plain cast already passes through walls, `PlayerInput.Vector.cs`
    no longer hijacks taps, `CastMode.QuickRelease` holds, or through-wall aiming into `Order.CastVector`, requiring an
    explicit drag away from the hit wall normal (`>= 44 px`) to trigger a 2-leg ricochet.
- 2026-12-09 — Billy G (`BillyCombo` + `BillyComboShot`, `IFirstPersonAimAbility`, `Ability.CanSteerActive`,
  `HoverOutlineRenderFeature.NoirAim.cs`, `Assets/Fbt/View/Resources/NoirAim.shader`, `UnitViews.BillyCombo.cs`,
  `FirstPersonAimOverlay`):
  - Original Unity-native first-person iron-sight combo: unstoppable backflip leap + full `BillyD` reload ->
    locked-mouse 1st-person aim (`FollowCamera`, pitch `±32°`) streaming live facing via existing `Order.Aim` and firing
    up to 6 global-range (`25000` u, `16000` speed) LVL 3 wall-piercing linear shots via `Order.CastLine` (carrying 2D
    aim point + pitch radians with zero network schema changes). Each in-flight projectile records its launch 3D ray
    (serialized in `BillyCombo.WriteState`/`BillyCombo.ReadState`); `Ability.CanProjectileHitTarget` and
    `BillyCombo.EvaluateShotZone` evaluate a tight two-cylinder 3D character volume anchored to `MapNavGrid.GroundHeight`
    + `Simulation.UnitHeight` + animated pose-aware `Loadouts.HeadOffset` (body `72` u width up to neck, narrower `26` u
    head cylinder shifted by forward lean above shoulders, Billy camera at `BillyCombo.FirstPersonEyeHeight` = `180` u),
    so shots above/below/beside the model miss cleanly while headshots deal `×1.30` damage and
    `0.50` s stun (stacking with the 6th shot `×1.5` to `×1.95`) and drive the exact same reticle lock
    (`BillyShotZone.Body` / `BillyShotZone.Head`) and `CombatCalloutKind.Headshot` feedback in View. Active stance
    ignores regular dispellable stuns and knockbacks (`Ability.IgnoresStunDuringActive`, `Ability.BlocksTargetKnockback`)
    and interrupts only on strong undispellable stuns (`Simulation.HasUndispellableStun`, matching `MetalBatCombo`);
    `FirstPersonAimOverlay` shows own HP/barrier docked beneath the top-left name ribbon. Shared View/HUD (`FollowCamera`, `PlayerInput`, `GameHud`,
    `FirstPersonAimOverlay`) read only `IFirstPersonAimAbility` and `UnitViews.ActiveFirstPersonCamera` so hero isolation
    stays at 0.
  - Stylized Persona-noir presentation runs in a single zero-idle-cost URP RenderGraph `NoirAimPass` inside
    `HoverOutlineRenderFeature`: (1) self-occluded enemy X-ray buffer comparing against `cameraDepthTexture` to separate
    exposed vs behind-wall targets, (2) high-contrast monochrome composite keeping exposed enemies in vivid saturated
    color + cyan rim and occluded enemies in crimson-orange X-ray through buildings, (3) baked 5-part 3D revolver
    (`Billy_model.fbx` gun/cylinder/opener/hammer/trigger) rendered in camera-local space with its own cleared depth
    buffer and CPU perspective projection (passed directly to URP RasterCommandBuffer view/projection setup so Unity handles platform
    Z/Y flip once without wall clipping or 1-frame camera lag). (Rejected: second Unity Overlay Camera — extra cull
    pass and scene/URP asset churn; world-space gun child — clips nearby buildings and lags `FollowCamera.LateUpdate`.)
- 2026-12-09 — Billy the Kid pure-AGI rebalance & Yellow 1–4 talents (`BillyTalents.cs`, `billy_abilities.kv.txt`,
  `BillyQ.cs`, `BillyW.cs`, `BillyE.cs`, `BillyF.cs`, `BillyR.cs`, `BillyT.cs`, `BillyCombo.cs`, `BillyD.cs`,
  `BillyModifiers.cs`, `Ability.cs`, `Modifier.cs`, `SimulationItems.Deployables.cs`, `SimulationCombat.cs`,
  `SimulationOrders.cs`, `GameNet.cs`, `DuelTopBar.cs`, `TalentVisuals.Billy.cs`, `PatchNotesPanel.cs`):
  - **Pure AGI scaling & cooldowns**: removed flat base damage across Q/W/E/R/T/G (`2.35/1.60`, `2.25/1.60`,
    `1.20`, `2.90`, `2.40`, `3.80 × AGI`, calibrated at Billy's `66` base AGI and `106` under E's `+40` AGI buff) to match
    every other Servant in `fbt_unity`; set cooldowns W = `10` s, E = `10` s, R = `30` s, T = `40` s.
  - **W per-pellet stun & E terrain stop**: replaced `BillyW` D-empowered `BillyDimensionalLockModifier` (kept
    registered in `ModifierTypes` to preserve network IDs) with stacking `0.30` s `StunModifier` per hit pellet
    (`0.30` / `0.60` / `0.90` s for 1–3 hits, additive on consecutive hits in the same burst so multi-pellet hits on
    the same tick actually scale per pellet). Changed base `BillyE` to `DashTerrainMode.Stop`, restoring
    `DashTerrainMode.PassThroughAndSettle` under Yellow 2 (`BillyTalents.EscapeArt`) alongside a hero-agnostic
    `Modifier.VisionRadiusCap` hook clamping `Simulation.GetUnitVision` (and `Ability.TryModifyVision` overrides) to
    `200` u for `1.5` s (`BillyEscapeBlindModifier`).
  - **Yellow 1–4 & hero-agnostic Wanted pipeline**: `BillyTalents.Stash` reduces remaining cooldowns on all other Billy
    abilities by `6` s on `BillyF.Execute`; `BillyTalents.Thunderer` gates `BillyT` behind `Ability.IsHiddenSlot` /
    `Ability.CanCast`, lowers stun to `0.5` s/bullet, and changes `BillyThundererMarkModifier.MagicResistanceBonus` to
    `-7.5% × Holes` (`-7.5%` / `-15%` / `-22.5%`); `BillyTalents.Wanted` hosts the full Dota `billy_wanted.lua`
    mechanic on `BillyD` behind hero-agnostic `IBountyHunterAbility` + `IHeroKillListener` + `Simulation.SelectBountyTarget`
    + `MatchActionKind.SelectBountyTarget` so `Simulation`, `GameNet`, and `DuelTopBar` keep zero concrete hero references.
    `BillyWantedRewardModifier` absorbs `500` all-damage barrier without cutting its `10` s `+30%` MS duration.
    Ported all 3 Dota Wanted sense-ping effects (`billy_wanted_mark.vpcf`, `billy_wanted_line.vpcf` +
    `billy_wanted_line_core.vpcf`, and `bounty_hunter_track_shield.vpcf` + children + `particle_ring_pulled_half.png`),
    implemented missing C_OP_OscillateVectorSimple (`OscillateVectorSimple` in `OperatorsRemap.cs` + `Functions.cs`),
    and wired Billy-only fog-visible rendering with live CP0/CP1 line tracking and smooth endcap fade in
    `UnitViews.Billy.cs`. `shortcut:` `fbt_unity` has no Presence Resonator seal.
- 2026-12-09 — Billy the Kid White 1–8 talents, E base AGI rebalance & Yellow 1 Stash haste (`BillyTalents.cs`,
  `Talents.cs`, `Ability.cs`, `Modifier.cs`, `Unit.cs`, `SimulationItems.Deployables.cs`, `billy_abilities.kv.txt`,
  `BillyQ.cs`, `BillyW.cs`, `BillyE.cs`, `BillyF.cs`, `BillyR.cs`, `BillyD.cs`, `BillyModifiers.cs`,
  `TalentVisuals.Billy.cs`, `AbilityVisuals.Billy.cs`, `HudModifiers.Billy.cs`, `CodexCatalog.cs`,
  `PatchNotesPanel.cs`, `BillyTests.cs`, `TalentPresentationTests.cs`):
  - **Hero-agnostic passive vision & modifier unslow hooks**: added `IPassiveStatsAbility.VisionRadiusBonus` summed into
    `visionFlat` inside `Simulation.GetUnitVision` (before percent modifiers and `Modifier.VisionRadiusCap` clamping),
    and `Modifier.IgnoresMoveSpeedSlows` checked in `Unit.CurrentMoveSpeed` alongside `Ability.IgnoresMoveSpeedSlowsActive`
    so `BillyStashHasteModifier` (`Modifier.MoveSpeedAbsolute` = `600`, `Modifier.IgnoresMoveSpeedSlows` = `true`, `2` s) grants true
    move-speed slow immunity without blocking higher haste (e.g. round-start sprint) or time slows.
  - **White 1–8 & E/Stash tuning**: lowered base `BillyE` `bonus_agi` from `40` to `10` (`billy_abilities.kv.txt`);
    completed all 8 Whites: `BillyTalents.LongBarrel` (`+100` Q/W range), `BillyTalents.HollowPoint` (`+0.35`/`+0.20 × AGI`
    Q primary/ricochet), `BillyTalents.QuickHands` (`+8` AGI), `BillyTalents.EagleEye` (`+300` vision),
    `BillyTalents.Deadeye` (`+0.40 × AGI` R & `+15%` D pure split `15% → 30%`), `BillyTalents.SlipGuard` (360° LVL 1
    `DefenseModifier` strictly during E backdash), `BillyTalents.LuckyCoin` (`+100` Max HP `1900 → 2000`, `+30` MS
    `330 → 360`), and `BillyTalents.SteadyAim` (`+1.5` s E buff `3.0 → 4.5` s, `+10` AGI `+10 → +20`). Added `600` MS
    unslow for `2` s (`BillyStashHasteModifier`) to Yellow 1 `BillyTalents.Stash` on `BillyF.Execute`.
- 2026-12-09 — Billy the Kid item, counter & stealth integration audit (`BillyD.cs`, `BillyQ.cs`, `BillyW.cs`,
  `BillyE.cs`, `BillyR.cs`, `BillyT.cs`, `BillyCombo.cs`, `ItemVisuals.cs`, `UnitViews.cs`, `UnitViews.Billy.cs`,
  `UnitViews.BillyVfx.cs`, `PatchNotesPanel.cs`, `CraftBeerTests.cs`, `BillyIntegrationTests.cs`):
  - **Item & resource hooks**: implemented `IUniqueResourceRefillAbility` on `BillyD` so Black Market `ItemId.CraftBeer`
    refills all `6` bullets with cylinder reload animation; fixed `BillyD.RefillCharges` to animate missing-bullet
    refills and return `0f` (preventing Upgraded Rin `ItemId.ZelretchSword` from adding `+1..+6` s on top of `BillyF`'s
    `10` s cooldown while leaving round resets un-animated); gated `BillyD` toggle on `!caster.IsHiddenByItem` (blocks
    toggling while banished by `ItemId.VanishStep`); updated `ItemVisuals.cs` copy for `ItemId.CraftBeer` and
    `ItemId.DanteClock`.
  - **Single-hit `BillyR + D` split & `Simulation.WasHitCountered` guards**: merged `BillyR + D` magical + pure split
    into one `Simulation.ApplyDamage` call passing full `raw` as `preResistanceAmount` (fixing Reaction Charm `> 200`
    raw threshold under-triggering on `201..285`-raw Deadeye shots, double `ContractModifier` mirror / damage callbacks,
    and pure-damage leaks past `Ability.TryInterceptDamage` counters); added `Simulation.WasHitCountered` guards across
    `BillyQ`, `BillyW` (also deferring pellet hit count increment until non-countered), `BillyE`, `BillyR`, `BillyT`,
    and `BillyCombo`.
  - **Len stealth & invisibility telegraph gating**: set `hideEnemyCone: true` on `BillyR` and `BillyT`
    `VisionProfile.Directional` overrides so `EnemyVisionConeView` does not double-draw over Billy's bespoke standoff
    cones; gated `UnitViews.Billy.cs` `BillyR`/`BillyT` cones and `BillyR` overhead crosshairs on Len stealth and
    unseen invisibility; gated `BillyT.CueTrigger` snap-line and `BillyD` Wanted global SFX against fog/Len stealth.
- 2026-12-13 — Hei kit polish: modifier-driven chameleon, E wall-pass/recast/electrify, F/T web-rip, dash slow & dashed link perimeter (`Modifier.cs`, `Unit.cs`, `SimulationCombat.cs`, `HeiD.cs`, `HeiE.cs`, `HeiF.cs`, `HeiT.cs`, `HeiR.cs`, `HeiW.Anchor.cs`, `HeiModifiers.cs`, `HeiTalents.cs`, `UnitViews.HeiDaggerNet.cs`, `UnitViews.HeiPose.cs`, `HeroVisuals.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`):
  - **Modifier chameleon hook**: added `Modifier.GrantsCamouflage` (polled in `Unit.IsCamouflaged`) and `Modifier.RemovedOnDealDamage` (stripped on `dealt > 0` in `SimulationCombat.cs`) so `HeiFakeDeathModifier` grants chameleon camouflage instead of `InvisibleModifier`, breaking on taking or dealing damage while surviving non-damaging skills/movement.
  - **Hei E, F, T, R, W & Dagger Network**: default `HeiE` dashes use `DashTerrainMode.PassThroughAndSettle`; `HeiTalents.ShadowDouble` adds a second `DashTerrainMode.Stop` recast via `HeiE.SecondDashRemaining` + `Ability.ApplyCompleteCooldown` and pass-by electrification of conductive map props (`MapPropDef.IsConductiveKind`); `HeiF` base root lowered to `1.25` s (`2.0` s and `1.25x` speed under `HeiTalents.DaggerNetwork`); `HeiT` rips `HeiWebTrapModifier` (`HeiT.CueWebRip`) for `+50%` detonation damage and `440` u knockback; `HeiDaggerWireSlowModifier.DashSpeedPercent` slows enemy dashes (`-72%`); `HeiR.ShadowBursting` matches normal `HeiR.StrikeInterval` (`0.20` s, `+30%` under `HeiTalents.PhantomStorm`); `HeiW` under `HeiTalents.SkyReaper` grapples allied heroes only (keeping mid-flight enemy snatch) and uses user-requested meme titles (`Я вижу неотсосанные члены?!` / `ГРОЗА ЧЛЕНОВ`); Q/Q2/W icons and Hei portrait added to `Assets/Fbt/View/Resources/Hud/`; Dagger Network 560 u guide renders as a clipped dashed gold/emerald union perimeter mesh separated from the 110 u cyan shock zones, and Q→Q2 procedural poses are sub-tick interpolated with zero-snap handoffs.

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
- 2026-12-06 — Host tick exception isolation & snapshot/stuck-unit fixes (`GameNet.cs`, `ZenitsuCombo.cs`,
  `ZenitsuR.cs`, `ZenitsuT.cs`, `ZenitsuF.cs`, `LeiHengModifiers.cs`, `MasterIlyasviel.cs`, `Modifier.cs`,
  `SimulationOrders.cs`, `IkkiCombo.cs`, `LiShuwenF.cs`, `PlayerInput.cs`):
  - Wrap `GameNet` tick execution and `ClientPrediction.SyncLocalHost` / `GameNet.ClientTicked` /
    `GameNet.SnapshotApplied` callbacks in `try/catch` so an unhandled exception can never escape into
    FishNet `TimeManager` (which skips its post-tick accumulator subtraction and outgoing data flush on throw,
    causing `Simulation.Step` to run at render FPS while freezing both host smoothing and remote snapshots).
  - Clear stale `ZenitsuCombo` lightning points in `Ability.OnRoundReset` (so shifted 5×3 capture zones never fail
    `Simulation.ReadState`), clamp `LeiHengBurnModifier.TickAccum` non-negative, guard failed `Simulation.StartDash` calls in
    `ZenitsuR`/`ZenitsuT`/`ZenitsuCombo` and zero-remaining `ZenitsuF` cast start, settle `HeraclesCharge`
    and `LenJuggleModifier` targets onto walkable cells on finish/dispel/displace (`Modifier.OnDisplaced`),
    prevent `IkkiCombo` from pinning temporary `< 1` `Unit.BaseTimeScale` freezes (`LiShuwenF` gated on stun),
    and reset `PlayerInput.ControllingMaster` on round transitions.
- 2026-12-06 — Full netcode, snapshot, combat, hero/master, and View audit hardening (`GameNet.cs`, `GameNet.Lobby.cs`,
  `GameNet.Training.cs`, `Prediction.cs`, `NetPackets.cs`, `RemoteInterpolation.cs`, `Simulation.cs`,
  `SimulationCombat.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `SimulationMasters.cs`,
  `SimulationMatch.cs`, `SimulationState.Units.cs`, `Items.cs`, `VfxPlayer.Workers.cs`, `UnitViews.cs`):
  - **Netcode & session lifecycle**: pass `"localhost"` explicitly when starting host client; guard host and stale
    `LobbyStateBroadcast.MatchEpoch` in `GameNet.Lobby.cs` lobby state handler; batch burst snapshot arrivals via
    `ClientPrediction.IngestSnapshot` + single `ClientPrediction.ReconcilePending` per tick/frame; add `accepted`
    flag to `SnapshotAssembler.Add`; clear server/client queues on authoritative pause (`ServerInputQueue.ClearPendingForPause`);
    hydrate `RemoteInterpolation.World` immediately on paused snapshots; configure 15 s FishNet timeout +
    client-token session takeover in active draft/match; cap `ServerInputQueue.ApplyTick` overflow burst so a
    lagged `OrderKind.Move` cannot cancel an earlier `OrderKind.Cast` in the same tick; use `Time.unscaledTimeAsDouble`
    and wrap broadcast/connection handlers in `try/catch`.
  - **Snapshots, economy & VFX**: clear `ZenitsuD` marks on `ZenitsuR` pause and raise `ZenitsuR` hit read cap;
    clamp `ZenitsuCombo` pulse timer, `LeiHengD.RoundsSpentThisRound`, and `MasterCoreAbility.TotalManaSpent`;
    scrub cross-unit `Unit.Knockback`/`Modifier.RemovedOnCasterLoadoutChange`/`AttackClock` refs in `Simulation.SetHeroLoadout`
    and `Simulation.SetMasterLoadout`; grant `BlackMarketGuardModifier` when Shirou projects `ItemId.BlackMarketGuard`;
    store `ItemSlot.RefundUnitCost` for Base Shop grace refunds; protect `VfxPlayer.Workers.cs` parallel drain
    with `try/finally` to eliminate main-thread deadlocks.
  - **Combat, NavGrid, heroes/masters & View**: absorb tracking projectiles (`ProjectileEnd.Blocked`) on contact
    with `ProtectionModifier`/`Unit.IsComboProtected` targets; auto-settle non-walkable cells in `Simulation.StepMove`,
    `Simulation.ApplyKnockback`, `Simulation.ResetTalents`; fix `Simulation.FinishDanteClock` revive order and
    2v2/3v3 spawn slot offsets; fix Stage 7 `ShiroSwordBarrage` combo-dash latching, `ShiroProjection` Stage 5
    mid-channel completion, `MasterCoreAbility` return during `LenCatDash`, `VespaCombo` overlapping hold,
    `LiShuwenCombo` lethal `ItemId.DanteClock` revival, and `LiShuwenF` dispel/leash; fix 4 View pointer-capture leaks,
    `PlayerInput` combat gating, spectator mode, and `ClientPrediction.RemoteWorld` Fog of War consistency.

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
- 2026-12-03 — Architectural UI redesign & 3 distinct procedural visual systems
  (`HudVisualStyle`, `GameSettings.UiStyle`, `LobbyStagePreview.cs`, `HudStyleEngine.cs`,
  `HudSurfaceTextures.cs`, `HudChrome.cs`, `HudBars.cs`, `GameHud.uxml`, `GameHud.uss`):
  - **Open-stage 3D Main Menu & sculptural non-rectangular Combat HUD**: replaced the enclosed
    rectangular Main Menu form box and 4-box HUD layout with (a) an open-stage Main Menu over Fuyuki
    featuring a borderless left editorial blade, live 3D Servant & Master preview models on the
    riverside promenade with LMB drag-to-rotate (`LobbyStagePreview`, `UnitViews.GetPreviewPrefab`),
    a floating Servant Contract Showcase with `Q W E D F R T G` kit preview, and a compact bottom
    roster + launch pod (hiding the IP input in Host mode); and (b) a sculptural Combat HUD with
    opposing sapphire/crimson Versus Wings + a protruding central Round Shield (`DuelHeaderChrome`),
    breakout Hero Portrait crest (`fillInterior: false` on `ChamferFrame`) & G Noble Phantasm
    medallion rising above `#deck`, compact 92px tactical stat pod, rim-straddling keycaps, real
    `cmd_seal_1` stigmata, and zero decorative clip-art icons on buttons.
  - **UI Toolkit 4-layer pipeline**: static SIL OFL TextCore SDF fonts (`Assets/Fbt/View/Resources/Hud/Fonts`:
    Philosopher, Russo One, Unbounded, Fira Sans, Noto Sans Symbols 2 fallback, `boldStyleWeight = 0`
    on pre-bold weights), style-polymorphic `MeshGenerationContext` / `Painter2D` polygon geometry
    (`ChamferFrame`, `GradientBar`, `SealPipsView`, `DuelHeaderChrome`, `OrnamentDivider`,
    `ArcaneCrestElement`) repainted live via `HudStyleEngine.RegisterPainted`, and procedural mip-less
    surface textures (`HudSurfaceTextures`). (Rejected skin-only font/corner swap or clip-art button
    icons: still looked like programmer boxes; rejected uGUI/WebView rewrite: loses USS flexbox/tokens
    and adds GC/input overhead.)
  - **Lobby/Draft-first Main Menu, full-screen 3D Draft stage & unified Hero + Master skill readers**:
    real matches launch via `СОЗДАТЬ ЛОББИ` (`#lobby-create-room`, primary CTA opening the open-stage 3D
    Pre-Match Team Room & Two-Stage Draft in `MatchMenu.Lobby.cs` + `MatchMenu.Draft.cs`), while Main Menu
    character selection lives in a compact `ВИТРИНА И ПОЛИГОН` strip paired with a secondary `ПОЛИГОН`
    (`#lobby-start`) sandbox button. Entering Pre-Match or Draft hides `#lobby-sidebar`, keeps
    `LobbyStagePreview` live on the Fuyuki promenade (updating the 3D Servant & Master models as cards are
    picked/inspected and framing them between opposing Blue/Red team wings, a central countdown shield,
    a floating right dossier, and a unified bottom Servant+Master bar; rejected opaque full-screen box
    hiding the 3D stage). Master skills, seals, and special items are surfaced alongside Hero skills in
    all 3 inspection contexts: (1) Main Menu Dual Contract Showcase (`#lobby-showcase` with `#ability-tooltip`
    hover popups), (2) `CodexPanel` unified `СЛУГИ + МАСТЕРА` top selector bar, and (3) Draft floating dossier
    (dual quick-hover strip + `СЛУГА | МАСТЕР` `KitInspectorView` + clickable Master/Servant cards in both
    `LobbyPhase.DraftHero` and `LobbyPhase.DraftMaster`).
  - **Three distinct UI architectures + 3 Blade colorways** (Main Menu sidebar pills + `SettingsMenu` Interface tab):
    `HudVisualStyle.Grimoire` («Святой Грааль» — concave gothic scalloped corners, double gilded
    filigree & diamond finials, pointed ceremonial lance HP bar, faceted diamond seals, Philosopher
    display), `Клинок Фуюки` (`HudStyleEngine.IsBlade`: slanted katana-cut polygons + hard solid
    offset drop-shadow, cascading staircase nav blades, `18°` parallelogram lifebar, razor-shard
    seals, Russo One display across 3 live colorways: `HudVisualStyle.Nocturne` «Лёд» cyan/crimson,
    `HudVisualStyle.NocturneCrimson` «Алое затмение» volcanic obsidian/crimson/molten gold, and
    `HudVisualStyle.NocturneSakura` «Ночная сакура» night amethyst/sakura/violet), and
    `HudVisualStyle.Chaldea` («Атлас Халдеи» — frameless smoked-glass planes with `+` corner
    registration reticles, luminous top telemetry strips, `01..04` numbered Swiss navigation, Unbounded display).
- 2026-12-07 — Unified structured descriptions (`DescriptionBlocks`) & fullscreen `TalentTreePanel`
  (`DescriptionBlocks.cs`, `HeroPanel.cs`, `HeroPanel.MasterAndTooltips.cs`, `KitInspectorView.cs`,
  `TalentTreePanel.cs`, `TalentTreePanel.Detail.cs`, `GameHud.uss`, `AbilityVisuals.LiShuwen.cs`,
  `TalentVisuals.LiShuwen.cs`): replaced monochrome single-`Label` walls of text with a reusable 3-part
  builder (`.AbilityIcon` chips -> `.Summary` -> recessed 2-column `.Stat` table with color-coded damage/control/guard
  values and non-breaking `DescriptionBlocks.Sec` units -> `.Note` -> blue `.Recast` card inside primary skills so players can read
  short-window recasts in combat -> tier-colored `.Talent` callout cards with optional skill icons). Made
  `TalentTreePanel` fullscreen (`100% × 100%`) with the inspector moved from a cramped 134px bottom bar into a
  full-height right column (`37%`, `380–560px`). Standardized strict Russian mechanic copy (no slang/anglicisms,
  exact area geometry, live KV rates) with Li Shuwen as the reference migration; legacy plain strings keep falling
  back to `Label` until the remaining heroes/masters/items are migrated. (Rejected: single Rich Text `Label` without
  visual cards; leaving recasts readable only in Codex; keeping a 134px bottom talent inspector.)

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
  - **Zenitsu**: fixed `ZenitsuTalents.ThunderRetaliation` not proccing when taking damage while already at max charge, removed its knockback blast, and added a strong debuff dispel + `ISameTickStunGuardAbility` on `ZenitsuD`; added `Ability.CancelsOnMoveOrOtherCastFor` so base `ZenitsuD` cannot be self-canceled without `ZenitsuTalents.ThunderBreathing`; enabled hold-to-aim W zigzag preview in `CastMode.Quick` as well as `CastMode.QuickRelease` (`PlayerInput.cs`, `PlayerInput.Overlays.cs`); replaced W obstacle bouncing in `ZenitsuTalents.RicochetFlash` with T-style half-charge lightning pulses (later removed on 2026-12-06).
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
- 2026-12-03 — Parried `VespaCombo` harpoon reflection/deflection & friendly-fire **Rend Space** (`VespaCombo`,
  `VespaD`, `UnitViews.VespaHarpoon.cs`, `VespaComboTests`):
  - Dropped the `Ability.OnProjectileParried` destroy override on `VespaCombo` so LVL ≥ 3 parries (`ParryKind.Deflect`,
    `ParryKind.Reflect`, `ParryKind.ReflectProjectiles`) reflect or deflect the harpoon via `Simulation.ParryProjectile`
    while Vespa stays in `VespaComboStage.HarpoonFlight` (breaking flying ribbon strips cleanly at the parry point in
    `UnitViews.VespaHarpoon.cs`).
  - If the reflected harpoon hits Vespa herself, it deals the throw hit (`2.5 × AGI` magical damage + `2` Tremor credited
    to `Simulation.EffectiveProjectileAttacker`) and ends the combo; if it hits any other targetable unit (including
    Vespa's allied Hero or active Master, or an enemy after a ping-pong parry), Vespa locks `VespaComboHoldModifier` and
    executes the full **Rend Space** combo on them (applying Tremor, Bleed, and Tremor Burst on friendly targets via
    `VespaD` while respecting `ProtectionModifier` and never farming Shin charge or `VespaF` cooldown off teammates).
- 2026-12-03 — Lei Heng playable hero prototype (`Loadouts.LeiHeng`, `LeiHengD`, `LeiHengQ`, `LeiHengW`, `LeiHengE`,
  `LeiHengR`, `LeiHengF`, `LeiHengCombo`, `LeiHengModifiers.cs`, `LeiHengTalents`,
  `Assets/Art/Heroes/lei_heng/lei_heng.fbtmodel.json`, `UnitViews.LeiHeng.cs`, `LeiHengTests`):
  - **Inner Strength, Shin, and single-Mang Combo**: adapted Limbus Canto VIII boss Lei Heng into `fbt_unity` with
    **Inner Strength** (`0..100` on `LeiHengD` using `ResourceBarStyle.Shin` / `ResourceBarStyle.ShinActive`) igniting
    `ShinModifier` at `100` (and upgrading `LeiHengD` reloads to **Savage Tigermark Rounds**), while restricting
    `MangModifier` (`1` ring on the blade) strictly to `LeiHengCombo` rather than copying Vespa's dual-Mang stance loop.
  - **Committed Reload & Unbreakable Coins**: `LeiHengD` uses a full committed `1.1` s reload cast (aborting without
    partial refill if stunned/cancelled, while `0`-ammo skills remain castable as unpowered steel slashes). Added
    hero-agnostic `Ability.OnAttackBlockedByDefense` in `SimulationCombat.cs` / `SimulationDash.cs` so powered hits
    against `LeiHengPreyModifier` (or under the prototype Overdrive / Unbreakable Tiantui buff) still
    stop/deflect honestly on equal/higher-LVL `DefenseModifier` while dealing `35%` (`50%` with capstone) explosive
    chip damage + `LeiHengBurnModifier` without stun and strictly respecting `ProtectionModifier`.
  - **Single-take `.fbtmodel.json` & cutout `alphaClip`**: added optional `alphaClip` (`VmdlModel.AlphaClipMaterials`)
    in `VmdlModelImporter` so `biaoq` eyebrow/eyelash cards render cleanly under URP Lit AlphaTest alongside two-sided
    coat/suit shaders (`Assets/Fbt/View/Resources/HeroLitTwoSided.shader`). `shortcut:` prototype reuses shared/WC3
    slash & burst VFX hooks (`UnitViews.LeiHeng.cs`) pending bespoke propellant particle authoring.
  - **Pure anatomical FK + full-body weight rebuild, dual walk/run & heavy G-combo cadence**: replaced world-space arm IK
    across all 15 clips (`Assets/Art/Heroes/lei_heng/lei_heng.fbx`) with pure anatomical Forward Kinematics driving full
    body mass (120–168° hip/torso whip, clavicle/shoulder arcs, active left-arm counter-torque, mid-flight Q1/Rush
    cleaves, Hijikata-Q2-style suspended guillotine leap & deep crater slam synced live to `LeiHengR` leap progress in
    `UnitViews.LeiHeng.cs`, confident swagger `stand`/`wield_idle` with properly scaled visible 11.2 cm cigar, separate
    zero-waddle boss `walk` vs boosted-MS predator `run` switched in `UnitViews.Vespa.cs`, and dedicated revolver yoke
    hinge bone swinging 115° open during `LeiHengD` reload). Reworked `LeiHengCombo` from hyper-fast Vespa-style zip-passes
    to 5 heavy weighted close-combat cleaves (`0.32` s + `0.26` s deliberate pause, `195` u step-through) + `0.72` s
    re-ignition crouch + `0.56` s high guillotine execution (`180`-frame `skill_3`). (Rejected: analytical world-space arm IK,
    buried 6.9 cm cigar, waddling run-as-walk, and rapid Vespa-tempo combo dashes.)
  - **Limbus sprite/GIF choreography, break-action reload, E sync & 1-to-1 Skill 5 G-combo (2026-12-04)**:
    upgraded `Assets/Art/Heroes/lei_heng/lei_heng.fbx` (`Assets/Art/Heroes/lei_heng/lei_heng.fbtmodel.json`) to match
    official Limbus Company sprites/GIFs and `Skill 5` video: rigid V-scissor finger-clamped cigar smoking in stand (zero
    mid-air jump and centered between index/middle fingers), real human mocap-driven organic walk lower body with damped
    lateral sway, steep reverse-carry combat sprint with arm-over-coat clearance (`36.6 mm` min mesh gap), 1-handed vertical
    planted-blade pillar guard, twitch-free grounded kneeling death (eliminated 180° left-leg IK flip & late curve kink),
    Limbus swagger hurt recoil, true **top-break action** revolver sword hinge breaking the cylinder + entire blade `-108°`
    open during `LeiHengD` reload and snapping shut in one sharp whip-slash (no extra overhead raise), Limbus slash basic
    attack (`attack_1`), and 1-to-1 Limbus Tanglecleaver (`LeiHengR`: skyward vertical crouch → flying knee-tuck lunge with
    shoulder-cocked blade → 180° earth-splitting crater slam with `0.50` s suspended crater hang and `0.30` s `Unit.LockRemaining`
    impact weight). Live-synced `LeiHengE` (`Hit1Interval = 0.24` s, `Hit3Coil = 0.34` s) in `UnitViews.LeiHeng.cs` across
    cast, `LeiHengEStage.AfterHit1`, `LeiHengEStage.Hit3Coil`, and Hit 3 playout so all 3 slashes finish completely. Rebuilt
    `LeiHengCombo` + `240`-frame `skill_3` 1-to-1 from the official Limbus Skill 5 video along the clean `LeiHengCombo.RushDirection` axis
    (Coin 1 overhead Mang raise + grounded chop → Coin 2 Left→Right pass-through `420` u → Coin 3 calm over-shoulder poise +
    colossal crescent → Coin 4 2H vertical crouch + Right→Left jet pass-through `420` u → Coin 5 stepping slash + horizontal
    blade-point + crescent blast → `1.05` s `LeiHengComboStage.ReIgnite` vertical crouch zoom → Coin 6 `520` u off-screen sky-launch + meteor
    guillotine dive landing `95` u directly in front of `LeiHengCombo.VictimAnchor` → `1.20` s heavy crater hang + Capo rise),
    paired with Vespa-style cinematic side camera (`UnitViews.QueueSideComboCamera`). (Rejected: mouth-lerp cigar flight,
    cigar resting on knuckles, extra overhead raise after reload snap-shut, side-swing-only cylinder when the sword is
    break-action, generic zig-zag combo passes, and `210` u overshoot landing behind the victim.)
  - **Bespoke Limbus Company VFX & Audio system (2026-12-04)**: replaced all placeholder Vespa MDX/SFX cues on
    `Loadouts.LeiHeng` with 39 official Limbus sprites/textures (`Assets/Fbt/View/Resources/Vfx/LeiHeng`), 28 Limbus
    SFX + 9 Korean voice clips (`Assets/Fbt/View/Resources/Audio/LeiHeng/Sfx`, `Assets/Fbt/View/Resources/Audio/LeiHeng/Voice`),
    and two unit-clock-driven URP HLSL shaders (`Assets/Fbt/View/Vfx/LeiHengSlash.shader` / `LeiHengSlashRef.mat` and
    `Assets/Fbt/View/Vfx/LeiHengVfx.shader` / `LeiHengVfxRef.mat` for build preservation), split cleanly across
    `UnitViews.LeiHengVfxEngine.cs`, `UnitViews.LeiHengVfxSpawners.cs`, `UnitViews.LeiHengFx.cs`,
    `UnitViews.LeiHengComboFx.cs`, and `UnitViews.LeiHengAudio.cs`.
    - Renders dual-layer dark-soot + HDR crescent slashes (white-gold razor -> flame orange -> crimson-magenta with
      subtle oracle-bone calligraphy), directional propellant bursts with perpendicular crimson sonic rings & pooled
      URP flash lights, luminance-keyed magenta-crimson magma ground craters with 3D skyward flame-petal crowns,
      ballistic ground-bouncing Tigermark shell casings, and `LateUpdate` bone rigs (cigar ember/smoke, gunblade
      ammo-tiered enchantment & `VfxPlayer.BladeRibbon`, eye-light trails, curved W Guard arc, plus enemy
      `LeiHengBurnModifier` scaling up to White Heat and `LeiHengPreyModifier` marks).
    - Emits `SimEventKind.DashHit` in `LeiHengQ.OnDashHit` and `LeiHengCombo.OnDashHit` (no snapshot format changes) and
      adds a generic `UnitViews.IUnitLoadoutView.OnSimEvent` hook for rollback-safe `DashEnd`/`SimEventKind.CastCancel`/block/parry/relic
      cues; drives a 6-step `Ability.CastFraction`-locked mechanical reload (`eomcapo_r_1..6`), bullet-time-pitched 3D voice +
      unmuffled 2D combo voice (`8SV-031`, `8SV-BR-C-003`) paused cleanly via `UnitViews.IUnitLoadoutView.OnPauseChanged`. (Rejected:
      placeholder Vespa WC3 MDX, opaque-alpha crack blending, and Unity `Mathf.SmoothStep` in place of HLSL range smoothstep.)
  - **Lei Heng 6-nozzle sword thrusters, slash alignment, R impact fissure & W2 strike polish (2026-12-04)**:
    - Replaced generic blade box-fire with a 6-nozzle supersonic jet rig (`UnitViews.LeiHengThrusters.cs`, Mode 4 in
      `Assets/Fbt/View/Vfx/LeiHengVfx.shader`) pinned via vertex normals to the exact 6 golden pipe bores on the Gunblade
      mesh along the Weapon_R local `+X` axis (`+4°` spine yaw), blasting vivid orange jets on Tigermark rounds and warm
      rose-pink jets on Savage rounds plus world-space stretched exhaust sparks. Gated both thruster jets and revolver
      chamber glow strictly to attacks, dash windups, active dashes, and `LeiHengCombo` (explicitly off while idle/moving,
      holding `LeiHengW` guard, reloading `LeiHengD`, or casting `LeiHengF`, with smooth flame quench on exit).
    - Fixed NaN tail vertex (`Mathf.Sin(PI)` < 0) and `rIn > rOut` mesh pinch in `UnitViews.LeiHengVfxEngine.cs`, zero-bodyMask
      edge leak in `Assets/Fbt/View/Vfx/LeiHengSlash.shader`, and aligned every slash arc (`LeiHengQ`, `LeiHengQRecast`,
      LeiHengWEvade, `LeiHengE`, `LeiHengR`, basic attacks, and `LeiHengCombo`) to exact FBX Weapon_R trajectories
      (including negative `rollDeg` for true top-to-bottom overhead cleaves on `LeiHengR`/`LeiHengE` Hit 3/`LeiHengCombo`).
    - Offset `LeiHengR` ground fissure, flame crown, sparks, and glyphs `+1.72` m forward along facing to the buried blade
      impact spot of `tanglecleaver` f27 instead of under Lei Heng's feet, and latched a dedicated waist-height spinning
      counter-slash (`skill_3` f61..f72 at `1.55×`) on LeiHengWEvade `DashEnd` in `UnitViews.LeiHeng.cs`. (Rejected:
      generic blade fire blobs, reusing `evade` recovery during the W2 counter-slash, and positive-roll upward cleaves.)
  - **Lei Heng G combo (`LeiHengCombo`) choreography, low-start pose, freeze holds & 3D vertical bisection (2026-12-04)**:
    - Re-authored `skill_3` in `Assets/Art/Heroes/lei_heng/lei_heng.fbx` with an ultra-low sprinter-block crouch
      (`hips z = -0.74 m`, vertical two-handed Podao with all 6 golden thruster pipes pointing straight backward) for Cast
      Windup, Coin 4 crouch, and `LeiHengComboStage.ReIgnite`, plus crisp frozen strike follow-through holds after every
      strike (`Coins 1–5` and `LeiHengComboStage.FinisherHold`) instead of returning to idle between hits.
    - Loaded full Savage Tigermark Rounds immediately in `LeiHengCombo.OnCastStart` (`LeiHengD.LoadFullCylinder`) and
      boosted the 6-nozzle blade thruster plumes (`UnitViews.LeiHengThrusters.cs`, `6.0 m` dash clear threshold) so
      blazing Tigermark exhaust stays active across the entire G sequence.
    - Upgraded `LeiHengCombo` passes to snappy smoothstep pass-through dashes (`±540` u, staying below
      `VisualSmoothing.SnapDistance`) on Coins 2–5, with a deep predatory crouch-coil on Coin 3, an explosive double-crescent
      cannon-blast pass-through on Coin 5 blasting Lei Heng `820` u away (choosing the clearer ray near map edges with
      zero Re-Ignite teleport), and a forward-pitched torpedo leap on Coin 6 `LeiHengComboStage.AerialBlitz` (`0.56` s,
      `235` u arc height across `625` u forward span, `~38°` takeoff) landing `195` u in front of
      `LeiHengCombo.VictimAnchor` rather than on top of the victim.
    - On Coin 6 impact (entering `LeiHengComboStage.FinisherHold` before resolving finisher damage so the combo's target
      knockback block releases cleanly): surviving victims take a heavy knockback (`520` u, `0.42` s, `145` u height via
      `Simulation.ApplyKnockback`), while lethal finishers trigger 3D vertical half-body bisection
      (`UnitViews.Bisection.cs` + `MeshBisector.cs`) that centers the cut on torso vertices, emits a reversed dark-crimson
      interior lining plus seared cross-section caps (preventing single-sided models like Ikki from turning transparent),
      keeps both falling halves strictly above `WorldScale.GroundY` via 26-direction extremal support points, and restores
      cleanly on respawn/revive/round reset like `UnitViews.Decapitation.cs`. (Rejected: reusing Vespa decapitation on
      Lei Heng G, straight-up vertical Coin 6 hover, landing at `95` u inside the victim's body, upright standing pauses,
      or constant ground lift that sinks rotated half-bodies beneath the road.)
- 2026-12-03 — End-of-match 3D championship podium ceremony & match award telemetry (`Unit.Assists`,
  `Unit.ZoneContestSeconds`, `Simulation.AssistWindowSeconds`, `MatchAwards`, `MatchPodiumMeshes`,
  `MatchPodiumStage`, `MatchPodiumOverlay`, `GameNet.PreviewPodium`):
  - Replaced the flat `match-victory` card with an open-stage 3D Olympic/Fate podium built procedurally on
    Fuyuki Great Bridge (flat `y = 0` fallback when `MapWorld.Current` is absent) with 3 tiered pedestals
    and world-anchored nomination plaques: **Cock diff** (Center, Gold — best KDA `(K + A) / max(1, D)` with
    deathless / kills / assists / damage / winning-team tie-breakers), **Hands diff** (Left, Crimson — highest
    `Unit.TotalDamageDealt`), and **aura diff** (Right, Cyan — longest `Unit.ZoneContestSeconds`).
  - `Unit.ZoneContestSeconds` counts all active, unhidden, non-combo-protected time a living round hero spends
    inside `RoundState.ZoneCenter` during fight time (both capturing and contesting) rather than only dual-team
    `RoundState.ZoneContested` ticks, so 1v1 duels never produce a permanent guaranteed tie while multi-hero team
    fights still reward point holders. `Unit.Assists` credits enemy heroes who dealt damage within
    `Simulation.AssistWindowSeconds` (`15` s) prior to a kill, cleared between rounds and on `Simulation.Rematch`.
  - Both new counters serialize in `SimulationState.Units.cs` alongside `Unit.Kills`/`Unit.Deaths`/`Unit.TotalDamageDealt`,
    appear in `ScoreboardPanel` (`У / С / П` and `Зона` columns, toggleable directly from the podium dock), and
    `GameNet.PreviewPodium` exposes a `Сцена пьедестала` toggle inside the left F10 test-lobby drawer (`МАТЧ` tab)
    with demo stats fallback only when previewing a fresh zero-stat sandbox. (Rejected: static 2D victory card,
    strict dual-team-only zone timer that always ties in 1v1, or hardcoded scene prefabs tied to one map.)
- 2026-12-04 — Lei Heng G dynamic AoE capture, sweeping Coin 5 (`skill_2`), authentic R `tanglecleaver` finisher & 3D-aligned slashes
  (`LeiHengCombo.cs`, `LeiHengCombo.State.cs`, `UnitViews.LeiHeng.cs`, `UnitViews.LeiHengComboFx.cs`,
  `AbilityVisuals.LeiHeng.cs`, `Assets/Data/Resources/npc/heroes/lei_heng/lei_heng_abilities.kv.txt`, `LeiHengTests.cs`):
  - Replaced the bespoke `skill_3` `204..238` finisher frames in `UnitViews.LeiHeng.cs` with the authentic `LeiHengR`
    `tanglecleaver` clip across `LeiHengComboStage.AerialBlitz` (`0.34` s sharp diagonal launch `f 11..20` up
    to `340` u / `80%` span at `p = 0.62`, then violent `2.35`-power steep downward plunge `f 20..27` in `0.13` s with
    dense `0.016` s plunge afterimages) and `LeiHengComboStage.FinisherHold` (`f 27..42` deep crater hang → `f 42..55`
    pull-out rise), while unifying `LeiHengComboStage.ReIgnite` (`1.20` s charge with 3-pulse build-up and close low side
    zoom) onto the same `skill_3` `f 0..17` ultra-low sprinter crouch used by Q/W/R/G windups, passing the active clip name
    into `UnitViews.SpawnAfterimage` so afterimages match every stage.
  - Replaced the 4-phase lunge-point Coin 5 (`PassIndex == 4`) with a single sweeping pass-through dash (`0.28` s deep
    back-swing windup `skill_2` `f 26..34` → `0.64` s pass using `skill_2` Hit 2 `f 34..41` `192°` cleave + `f 41..44`
    follow-through straight across `LeiHengCombo.VictimAnchor` to `820` u standoff).
  - Calibrated all 6 G-combo slash arcs in `UnitViews.LeiHengComboFx.cs` directly against `lei_heng.fbx` Weapon_R 3D
    trajectories (`2.35..2.85` m passes with deterministic per-coin `LeiHengCombo.RushDirection` facing and blade-centered origins so
    slashes never lag ahead of the blade or flip on boundary frames, and a clean vertical `2.75`/`2.95` m `tanglecleaver`
    guillotine on Coin 6 with the mismatched `360°` horizontal disc and crossed Coin 5 secondary slash removed).
  - Upgraded `LeiHengCombo` (keeping single-target Rush initiation) to dynamic AoE capture (initially circular `400` u around `LeiHengCombo.VictimAnchor`, later converted to a `150` u half-width pass corridor in 2026-12-05): any enemy Hero/Master caught is pulled into `LeiHengComboHoldModifier` + `LeiHengPreyModifier`, shares the 1-HP
    pass floor, Burn/Tremor suspension, side combo camera (`LeiHengCombo.HasComboHoldFrom`), and takes the Coin 6 finisher
    within `LeiHengCombo.FinisherAoeRadius` (`440` u) — knocking back every survivor and emitting `SimEventKind.AbilityCue`
    per slain Hero/Master so `UnitViews.TriggerVerticalBisection` bisects every AoE kill without snapshot format changes.
    Split `LeiHengCombo.State.cs` to stay well under the `800`-line source cap. (Rejected: authoring synthetic `skill_3`
    `204..238` jump frames instead of playing `tanglecleaver`, slow `0.56` s floaty symmetric parabola, oversized `4.3..6.4` m
    slashes and `360°` horizontal finisher disc, stalled horizontal-point Coin 5, single-target-only combo hits, or adding
    new serialized victim-array snapshot fields.)
- 2026-12-04 — Lei Heng locomotion (`walk`, `walk_calm`, steady-blade `run`), top-draped coat sleeves & unified charge crouch
  (`Assets/Art/Heroes/lei_heng/lei_heng.fbx`, `Assets/Art/Heroes/lei_heng/lei_heng.fbtmodel.json`,
  `UnitViews.LeiHeng.cs`, `AbilityVisuals.LeiHeng.cs`, `UnitViews.Vespa.cs`, `UnitViews.StatusFx.cs`):
  - Rebuilt both `36`-frame seamless looping walks (`walk` `412..447` armed and `walk_calm` `1305..1340` holstered,
    selected via `UnitViews.ResolveWalkClip` / `UnitViews.IsLeiHengInCombat`) with clean biomechanical stride,
    contralateral torso/arm counter-rotation, natural open-handed right-arm swing clear of the holstered Podao in
    `walk_calm`, and zero hip-wiggle or frozen upper-body stiffness.
  - Pitched `run` (`459..476`) `+22°` further forward across Hips/Spine/Chest (`~48–51°` total forward torso lean
    with head counter-tilted forward, ground-locked feet, smoothly counter-pitched horizontal red coat) and locked
    the right arm/wrist/Podao (Weapon_R) into a single steady swept-back pose (`0.000°` pitch/yaw wobble across the
    sprint cycle, clear of leg/coat/ground).
  - Re-draped the hanging red coat sleeve islands onto the outer-back surface of the coat mesh and ran a global
    sleeve-over-cape pass across all `0..1340` frames so sleeves stay visually on top of the coat in every animation.
  - Unified all heavy charge windups (`LeiHengQ`, `LeiHengW`, `LeiHengR`, `LeiHengCombo` start, and
    `LeiHengComboStage.ReIgnite`) onto the same `skill_3` `f 0..17` ultra-low sprinter crouch while keeping
    `tanglecleaver` for the `LeiHengR` / `LeiHengComboStage.AerialBlitz` leap and slam recovery. (Rejected: keeping
    shaky wrist/sword oscillation during `run`, stiff-torso hip-wiggling walks with clipping right arm, coat sleeves
    sinking underneath the cape, or mismatched `tanglecleaver` `f 0..11` charge poses on R and `LeiHengComboStage.ReIgnite`.)
- 2026-12-04 — Lei Heng kit rework (`Q W E D F R`), wiki HUD icons & shared clash/dash-cancel hooks (`LeiHengQ`,
  `LeiHengQRecast`, `LeiHengW`, `LeiHengWRecast`, `LeiHengSlashDashBase`, `LeiHengD`, `LeiHengF`, `LeiHengR`,
  `LeiHengInnerStrengthModifier`, `LeiHengPreyModifier`, `Modifier.CasterVsParentLevelBonus`, `Ability.CancelsDashOnCast`):
  - **Hero-agnostic `+1` LVL matchup hook (`Modifier.CasterVsParentLevelBonus`)**: wired `Simulation.BoostLevelAgainst`
    into `SimulationDash.cs` (`Simulation.ResolveAttackClashes`, `Simulation.DashDeflectClash`,
    `Simulation.DashDeflectProjectile`, `Simulation.ResolveDashHits`), `SimulationCombat.cs`
    (`Simulation.ResolveDefenseInternal`), and `SimulationProjectile.cs` (`Simulation.ResolveProjectileHits`) so
    `LeiHengPreyModifier` raises Lei Heng's combat & defense levels by `+1` (capped at 5) against his single active
    Prey without any hero checks in shared Core.
  - **Cast-cancel dashes (`Ability.CancelsDashOnCast`)**: separated cast-only dash cancellation from `Ability.CancelsDashOnOrder`
    and added `Simulation.CanActForCast` so pressing any ready skill (including `LeiHengQRecast` / `LeiHengWRecast`, even
    under `Order.NoCancel`) immediately stops a `LeiHengSlashDashBase` dash at the current position and casts that skill,
    while right-click Move orders never accidentally cancel the dash.
  - **Unified `LeiHengSlashDashBase` & `SimEventKind.AbilityCue` slashes**: shared Q/W charged piercing dash (`0.5..1.0` s,
    `skill_3` `f 0..17` crouch, speed-scaled damage, `+30%` dash speed with Tigermark Round) and close-range alt-cast melee
    flurry (`2` hits Q, `3` hits W) in one base class, driving melee/recast slash animations & VFX via `SimEventKind.AbilityCue`
    rather than adding new `Last*Tick` fields. Removed old Lei Heng talents (`TalentCatalog.DefaultTree` fallback pending new
    talent list) while keeping `LeiHengCombo` untouched for the parallel session. (Rejected: hero-type checks in
    `SimulationDash.cs`, duplicating Q/W dash & close-flurry code, or letting RMB Move cancel Q/W dashes.)
- 2026-12-04 — Lei Heng damage/Burn tuning, uniform `+1` Tremor per skill hit & `10` s out-of-combat Inner Strength reset
  (`lei_heng_abilities.kv.txt`, `SimulationCombat.cs`, `SimulationItems.cs`, `Strashilka.cs`, `LeiHengF.cs`,
  `LeiHengQ.cs`, `LeiHengW.cs`, `LeiHengE.cs`, `LeiHengR.cs`, `LeiHengCombo.cs`, `HudModifiers.LeiHeng.cs`, `LeiHengTests.cs`):
  - **Damage & Burn nerf**: halved `LeiHengBurnModifier` DPS (`12` → `6` DPS/stack, Scorch `18` → `12`) and lowered
    multipliers ~25–30% across `LeiHengQ`/`LeiHengQRecast`, `LeiHengW`/`LeiHengWRecast`, `LeiHengE`, `LeiHengR`, and
    `LeiHengCombo` so a single full rotation (~1130–1295 post-MR) or G combo (~1140 from 0 stacks, matching Vespa G)
    cannot 100-to-0 a 2000 HP hero with Burn finishing them off.
  - **Uniform `+1` Tremor per hit**: every Lei Heng skill hit (Q/W dash, close flurry, recasts, E hits 1–3, R inner slam
    & outer shockwave, G passes & finisher) applies `+1` `TremorModifier`; `LeiHengE` Hit 3 and `LeiHengR` inner slam
    keep their existing `LeiHengD.TriggerTremorBurst` detonation (changed R `tremor_stacks` from `3` to `1`).
  - **Inner Strength `10` s out-of-combat reset + `DamageSourceKind`**: added internal `DamageSourceKind` tagging on
    `Simulation` (`DamageSourceKind.Ability`, `DamageSourceKind.Item`, `DamageSourceKind.Master`,
    `DamageSourceKind.BasicAttack`, `DamageSourceKind.DamageOverTime`, replacing `ThreadStatic` Burn flag) so
    `LeiHengF` earned stacks gain and refresh only on own-skill hits/blocks or enemy damage taken, and reset to `0`
    after `10` s out of combat (leaving the live missing-HP floor intact); items (`ItemId.PigBrick`, `ItemId.FatePig`
    including self-damage, `ItemId.Strashilka`, `ItemId.GuardCharm`, etc.), Burn DoT, Master spells, and basic attacks
    never extend or stack it.
    (Rejected: resetting missing-HP floor out of combat, letting whiffed Q casts in empty air refresh combat, or using
    per-hero checks in `SimulationCombat.cs`.)
- 2026-12-04 — `LeiHengCombo` active Master capture & 3D bisection overhaul (`LeiHengCombo.cs`, `LeiHengCombo.State.cs`,
  `UnitViews.LeiHeng.cs`, `UnitViews.Bisection.cs`, `MeshBisector.cs`, `MeshBisector.Caps.cs`,
  `Assets/Fbt/View/Resources/BisectionCut.shader`, `LeiHengTests.cs`):
  - **Active Master primary capture & finisher lethality**: updated `LeiHengCombo.OnDashHit` to capture active
    `UnitKind.Master` targets (matching `VespaCombo` and `LeiHengCombo`'s own AoE capture), guarded combo liveness
    with `MasterState.Active` / `MasterState.LenLastStand`, matched `VespaCombo`'s `Health - 2f` / `MasterState.LenLastStand`
    non-lethal pass floor, and checked `MasterState.Downed` on authority finisher & View bisection fallback so downed
    Masters emit `SimEventKind.AbilityCue` and bisect cleanly instead of escaping the Rush and parking back to holding.
  - **3D vertical bisection overhaul**: replaced flat HDR neon-salmon caps and universal vertex-normal inner linings
    (which turned two-sided coats/hair/legs red and sliced weapons/legs off-center) with an anatomical spine-aligned
    plane through Head & Pelvis bones (tilt clamped to `12°`), whole-prop assignment for weapons/accessories, dark
    face-normal cavity backing limited strictly to cut single-sided meshes, pooled directed-edge cross-section caps
    with sorted seam/hem bridging (`<= 0.30` m) and floating-sliver pruning (`MeshBisector.Caps.cs`), subdivided rim
    distance fields driving URP PBR `Assets/Fbt/View/Resources/BisectionCut.shader` (molten orange-gold rim cooling
    over `2.1` s to dark mottled crimson/char), and staggered compact asymmetric collapse with cleave sparks & thud FX.
    (Rejected: universal red inner lining on `HeroLitTwoSided.shader` / inverted-normal tris, unshaded flat emissive caps, or
    sawing held weapons in half.)
- 2026-12-04 — Lei Heng 6-talent tree (`TalentCatalog.LeiHengTree`, `LeiHengTalents`, `LeiHengT`, `LeiHengShinModifier`,
  `LeiHengOverheatModifier`, `TalentVisuals.LeiHeng.cs`) & hero-agnostic Core extension hooks:
  - **Tree structure**: 8 White nodes, 4 unrestricted Yellow nodes (`ExclusiveGroup = NoExclusiveGroup`), and 2 mutually
    exclusive Red capstones (`LeiHengTalents.LeiHengRed` vs `LeiHengTalents.TiantuiStar`), plus base `LeiHengF` changed
    to once-per-round and dispellable so Yellow 4 (`LeiHengTalents.UnrelentingHunt`) cleanly restores repeatable `15` s CD
    casting alongside fog reveal, undispellable Prey, and `3` s Master escape lock.
  - **Amplitude Entanglement across all Tremor types (`TremorFlavor`, `ITremorBurstListener`, `Simulation.DetonateTremorBurst`)**:
    replaced per-hero Tremor burst paths with a `[Flags]` `TremorFlavor` (`TremorFlavor.Hemorrhage`, `TremorFlavor.Reverb`,
    `TremorFlavor.Scorch`) on `TremorModifier`
    and unified `Simulation.DetonateTremorBurst` dispatching to all allied `ITremorBurstListener` abilities without cross-hero
    references in `Assets/Fbt/Core/Heroes/` or double-proccing when both Vespa and Lei Heng detonate an entangled stack.
  - **Generic Core contracts for talent mechanics**: added `Modifier.OutgoingDamageFactor` (multiplicative `-20%` Red 1 scale
    separate from additive `Modifier.OutgoingDamagePercent`), `Ability.IgnoresStunDuringActive` (keeping Shin Q/W/E strikes
    unstoppable while Q/W charge windups stay interruptible), `DefenseModifier.ProjectilesOnly` + projectile damage tagging
    in `SimulationCombat.cs`/`SimulationProjectile.cs` (so Yellow 1 Capo IIII blocks LVL 2 projectiles during Reload and
    counters only melee skills with a stunning Double Slash), and `Modifier.PreventsMasterReturn` (`Unit.PreventsMasterReturn`,
    guarding active Master return timers, `MasterState.LenLastStand`, `LenCatDash`, and `LenSwap` without blocking round resets).
  - **Red 2 LVL bounds & last-bullet level capture**: captured `Ability.EffectiveCombatLevel` before consuming rounds in Q/W/E/R so
    last-bullet strikes and `LeiHengR` retain the loaded `+1` LVL bonus, and kept `Simulation.BoostCombatLevel` /
    `Simulation.BoostDefenseLevel` clamped to `[1, 5]` because `Level == 0` bypasses defenses in `SimulationCombat.cs`
    (so empty-ammo `-1` drops LVL 2/3 skills to 1/2 while LVL 1 stays at 1). Tracked Overheat's `15` s out-of-combat clear
    directly on `LeiHengOverheatModifier` so spending ammo on `LeiHengT` resets Overheat decay without artificially refreshing
    `LeiHengF` combat timers. (Rejected: hero checks in `SimulationCombat.cs`/`MasterCore.cs`, letting `-1` LVL create
    defense-bypassing LVL 0 attacks, or coupling `LeiHengD` directly to `VespaD`.)
- 2026-12-04 — Lei Heng 8 custom White talents (`LeiHengTalents.ReloadMastery` .. `LeiHengTalents.PowderChoke`) & ready G icon:
  - Added hero-agnostic Core contracts (`Modifier.OutgoingDamageFactorAgainst` / `Unit.OutgoingDamageMultiplierFor`,
    `Modifier.IncomingHealingReductionPercent` / `Unit.IncomingHealingMultiplier`, `Modifier.BaseShopDiscountPercent` /
    `Unit.BaseShopDiscountPercent`, `Simulation.GetBaseShopItemCost`, `Simulation.GetHeroRelicCost`, `IProjectileReflector`,
    `Simulation.ReflectProjectilesInArc`) so `SimulationCombat.cs`, `SimulationProjectile.cs`, `SimulationMatch.cs`, and
    `HeroPanel` stay completely free of hero checks.
  - **The Thumb anti-exploit refund**: `Simulation.GetSellRefund` uses `Simulation.GetBaseShopItemCost` so buying and selling
    discounted Base Shop items during the 10 s grace period refunds the discounted cost (`80%`) rather than base cost (`100%`).
  - **Blade Deflection without false `SimEventKind.DefensePierced`**: melee strikes sweep `Simulation.ReflectProjectilesInArc` (`maxLevel = 1`)
    and open a `0.12` s `IProjectileReflector` window on `LeiHengD` instead of spawning a temporary LVL 1 `DefenseModifier`,
    preventing spurious shield-shatter cues when LVL 2+ projectiles hit during a swing and leaving Q/W/T/R dashes non-deflecting.
  - **Ready G combo icon**: `AbilityVisual.ForSlot` switches unlocked, off-cooldown `LeiHengCombo` slots to `lei_heng_g_ready.png`
    while locked/cooling/Codex views keep `lei_heng_g.png`. (Rejected: putting `DefenseModifier` on melee swings, refunding
    undiscounted gold on grace sell, or hardcoding hero checks in `HeroPanel.Economy.cs`.)
- 2026-12-04 — Lei Heng supersonic dash jet-line trails (`UnitViews.LeiHengSwordTrail.cs`, `UnitViews.LeiHengThrusters.cs`,
  `UnitViews.LeiHengFx.cs`, `Assets/Fbt/View/Vfx/LeiHengVfx.shader` Mode 5):
  - Built a unit-clock, fog-gated, multi-strip camera-billboarded procedural jet-line mesh anchored to Lei Heng's clean
    dash centerline (unit world position + 0.96 m height) and rendered in 2 batched twin-pass draw calls (dark
    soot/saturated alpha backing + controlled HDR central Mach-wave core and twin parallel nozzle exhaust filaments,
    Mode 5 in `Assets/Fbt/View/Vfx/LeiHengVfx.shader` matching Mode 4 Gunblade plumes) across all Lei Heng dashes
    (`LeiHengQ`, `LeiHengW`, `LeiHengT`, `LeiHengR` parabolic leap, `LeiHengCombo` Rush / FlurryPass Coins 2–5 /
    AerialBlitz), paired with lingering dash wake embers on the thruster exhaust particle system (max 160 particles).
  - Kept straight dash segments strictly linear (smooth Hermite subdivision only on curved vertical leap arcs) with
    world-space arc-distance tiling and per-vertex ammo palette encoding (`LeiHengAmmoKind.Tigermark` rocket-orange,
    `LeiHengAmmoKind.Savage` rose-pink/magenta, `LeiHengAmmoKind.None` steel wake) so rapid chained dashes (`LeiHengT`
    zig-zags, `LeiHengCombo` passes, cast-cancelled Q/W chains) draw razor-straight independent lingering lines that
    burn out tail-to-head, while keeping `VfxPlayer.BladeRibbon` (raised 6 m jump threshold) for non-dash melee sweeps.
    (Rejected: Unity `TrailRenderer` which ignores `Unit.TimeScale`/pause and clears prior strips on breaks; anchoring
    dash trails to the animated Weapon_R bone or adding sideways noise-warp, which turned straight dashes into crooked
    wavy S-curves.)
- 2026-12-04 — Lei Heng E/W combat level shift (`lei_heng_abilities.kv.txt`, `LeiHengE.cs`, `LeiHengW.cs`,
  `AbilityVisuals.LeiHeng.cs`, `CodexCatalog.cs`, `LeiHengTests.cs`): lowered `LeiHengW` and `LeiHengWRecast` by `-1`
  (`LeiHengW.CombatLevel` / `LeiHengWRecast.CombatLevel` `2` → `1`) and raised all hits of `LeiHengE` by `+1`
  (`LeiHengE.CombatLevel` Hits 1–2 `1` → `2`, `LeiHengE.Hit3CombatLevel` `2` → `3`), wiring `LeiHengE.EffectiveHit3Level`
  into both the tooltip and Codex tag so Red 2 (`LeiHengTalents.TiantuiStar`) modifiers display dynamically.
  (Rejected: flattening all 3 hits of `LeiHengE` to LVL 2 and losing Hit 3's +1 coiled-finisher advantage.)
- 2026-12-04 — `LeiHengT` (Winged Tiger) jet-dash animation fix (`UnitViews.LeiHeng.cs`, `AbilityVisuals.LeiHeng.cs`):
  - Replaced `LeiHengT`'s `evade` clip (standing side-lean dodge whose `0.18` s `Animation.CrossFade` via `AbilityVisual.DashClip` swallowed the entire `0.14–0.17` s instant dash because `UnitViews.SampleLeiHengClipAt` skipped `Animation.Play` when `Animation.IsPlaying` was already true) with direct frame-locked `skill_3` `f21..28` forward propellant rush (`0.06` s end hold, no `AbilityVisual.DashClip` crossfade/playout), and updated `UnitViews.SampleLeiHengClipAt` to snap full weight whenever `weight < 0.999` and zero `UnitViews.Entry.ActionBaseRate`. (Rejected: keeping `evade` which starts/ends in `wield_idle` and looks like a stationary dodge instead of a rocket-propelled dash.)
- 2026-12-04 — Lei Heng sword-shaped interactive talent stage (`Talents.cs`, `TalentCatalog.LeiHengTree`, `TalentVisuals.cs`, `TalentVisuals.Vespa.cs`, `TalentVisuals.LeiHeng.cs`, `TalentVisuals.LeiHengSword.cs`, `TalentPresentationTests.cs`):
  - Replaced Lei Heng's default grid layout with a crisp vector `Painter2D` Tiantui Star's Blade canvas angled bottom-left to top-right (`24.5°`, aligning White hilt → Yellow mid-blade → Red tip with the left tier rail) and direct sword-local `(s, t)` hit-testing (`TalentVisual.HitTestCustomStage`, `TalentVisual.DrawCustomStage`). Mapped all 14 nodes cleanly onto the weapon's structural parts: `8` White nodes on the wrapped handle (`LeiHengTalents.TheThumb`), fluted revolver drum (`LeiHengTalents.BiggerWeapons`), and `6` Damascus crimson blade bays (`LeiHengTalents.ReloadMastery`, `LeiHengTalents.BeastlyInstinct`, `LeiHengTalents.LetsDance`, `LeiHengTalents.StaggeringStrength`, `LeiHengTalents.BladeDeflection`, `LeiHengTalents.PowderChoke`); `4` Yellow nodes on perforated exhaust tubes 1–4 (`LeiHengTalents.CapoIIII`, `LeiHengTalents.TiantuiStarsBlade`, `LeiHengTalents.WingedTiger`, `LeiHengTalents.UnrelentingHunt`); and `2` mutually exclusive Red capstones on tip exhaust tubes 5–6 (`LeiHengTalents.LeiHengRed`, `LeiHengTalents.TiantuiStar`), with incandescent ignited vent holes, dual-rail post-factum conduits, awakened crimson/gold-glint treatment for learned White parts (keeping the weapon's authentic crimson Damascus look instead of painting it flat white), and shared `TalentVisual.EmblemPartState` / `TalentVisual.DrawEmblemGemMarker` helpers extracted out of `TalentVisuals.Vespa.cs`. (Rejected: stretching a low-res 420×420 PNG across the 778×450 stage, filling learned White blade/handle parts solid white, or duplicating Vespa's marker/state helpers.)
- 2026-12-04 — Lei Heng G combo OST & combo-cast protection (`Assets/Fbt/View/Resources/Audio/LeiHeng/lei_heng_G_ost.mp3`, `UnitViews.LeiHengAudio.cs`, `UnitViews.cs`, `UnitViews.Ikki.cs`, `UnitViews.Zenitsu.cs`, `UnitViews.StatusFx.cs`, `SimulationItems.cs`, `LeiHengTests.cs`):
  - Imported Limbus Company Canto VIII Boss 2 Battle Theme trimmed from `3:12` (`t=192` s) to end (`22.16` s, 192 kbps stereo MP3, `+1.6` dB / `~20%` RMS boost via soft limiter to `-9.4` dB without clipping) and prewarmed on Lei Heng spawn & combo cast start.
  - Starts immediately on combo cast start (`Unit.Casting == gc`, restarting cleanly on a new cast in WTF/Zelretch) and keeps playing past the end of the combo until the clip naturally finishes (fading out over `0.45` s only on round change, match end, or death mid-cast), playing unmuffled 2D via `UnitViews.Entry.ComboMusic` at `GameSettings.MusicVolume` and suppressing match BGM across pauses via polymorphic `UnitViews.IUnitLoadoutView.IsComboMusicActive` (removing concrete Ikki/Zenitsu casts from `UnitViews.cs`).
  - Blocked `ItemId.VanishStep` during `Unit.IsComboAnchored` / `Ability.IsCombo` casts in `SimulationItems.cs` so combo casts stay uninterruptible across Len passive order-cancel (`Simulation.HasLenOrderCancel`), `LenSwap`, seals, stuns, and `ItemId.VanishStep`. (Rejected: stopping the 22 s climax track right after `LeiHengComboStage.FinisherHold`, multiplying `AudioSource.volume` above `1.0` where Unity clamps it, or letting `ItemId.VanishStep` cancel anchored combo casts.)
- 2026-12-04 — Lei Heng Q/W/E melee sword strike knockback chaining (`lei_heng_abilities.kv.txt`, `LeiHengQ.cs`, `LeiHengW.cs`, `LeiHengE.cs`, `LeiHengD.cs`, `LeiHengTests.cs`):
  - Added short forward `Simulation.ApplyKnockback` pushes along the slash direction on every non-final sword strike so enemies are driven back alongside Lei Heng's advancing `LeiHengSlashDashBase.StepForwardMelee` instead of standing static while he steps up (`LeiHengQ`/`LeiHengW` close flurries & `LeiHengD` Capo IIII counter: `100` u / `0.12` s non-final, `160` u / `0.16` s final; `LeiHengWRecast`: `110` u / `0.12` s Hit 1, `190` u / `0.18` s Hit 2; `LeiHengE`: `120` u / `0.13` s Hit 1, `130` u / `0.14` s Hit 2, `130` u / `0.38` s + `140` u height Hit 3), gated via `Simulation.CanDisplaceAfterHit` and tuned strictly below the next hit's forward step and inter-hit interval so follow-up slashes still chain reliably even near max `LeiHengSlashDashBase.CloseRange`. Removed the duplicate step-forward helper from `LeiHengE.cs`. (Rejected: radial knockback that pushes off-center enemies sideways out of follow-up arcs, or pushes exceeding the next step distance.)
- 2026-12-04 — Lei Heng Limbus Prey jaws mark VFX (`UnitViews.LeiHengPrey.cs`, `UnitViews.LeiHengFx.cs`, `UnitViews.LeiHengVfxEngine.cs`, `FX_T_Shape_Cp8_NH_Buff1.png`, `FX_T_Shape_Cp8_NH_Buff2.png`):
  - Replaced the placeholder spinning ground ring and orbiting calligraphy glyph on `LeiHengPreyModifier` targets with the official Limbus Company Canto VIII Prey mark sprites extracted from FX_Mon_Cp8_NH_DBuff1 (EffectList_a1c8p2) and FX_Mon_Cp8_NH_DBuff2 (battle-effect-bossraid): crisp white-pink faceted fangs (`FX_T_Shape_Cp8_NH_Buff1.png`) drawn over dual alpha+additive crimson glow halos (`FX_T_Shape_Cp8_NH_Buff2.png`, matching Limbus's URP bloom halo without enabling global scene bloom) and subtle dark-crimson fire wisps behind the torso (`Fx_T_Shape_Fire_01_2x2_0.png`), with a `0.22` s snap-on clamp (`1.42× -> 1.0×`), continuous `1.15` s unit-clock breathing pulse (`1.0 -> 0.935 -> 1.0`), and distance-clamped camera-forward pull to prevent torso/floor Z-clipping across MOBA and side-combo cameras. (Rejected: Boss Raid BloodFall1 dripping floor splatters, which clutter the silhouette and visually overlap with Vespa Bleed, or keeping the placeholder ground ring + `Fx_T_Shape_BlacHand_Mao_Text.png` glyph.)
- 2026-12-04 — Lei Heng full Core/View/HUD audit & refactoring (`LeiHengD.cs`, `LeiHengQ.cs`, `LeiHengW.cs`, `LeiHengE.cs`, `LeiHengR.cs`, `LeiHengF.cs`, `LeiHengT.cs`, `LeiHengCombo.cs`, `LeiHengCombo.State.cs`, `LeiHengModifiers.cs`, `SimulationCombat.cs`, `SimulationDash.cs`, `SimulationOrders.cs`, `SimulationProjectile.cs`, `MasterCore.cs`, `MasterLen.cs`, `MasterIlyasviel.cs`, `UnitViews.FxHelpers.cs`, `UnitViews.LeiHeng.cs`, `UnitViews.LeiHengAudio.cs`, `UnitViews.LeiHengFx.cs`, `UnitViews.LeiHengVfxEngine.cs`, `UnitViews.Bisection.cs`, `MeshBisector.cs`, `AbilityVisuals.LeiHeng.cs`, `HudModifiers.LeiHeng.cs`, `HudModifiers.Vespa.cs`, `TalentVisuals.LeiHeng.cs`, `LeiHengTests.cs`):
  - **Confirmed design rules**: `LeiHengTalents.CapoIIII` melee counter intercepts any melee attack LVL while counter-only `LeiHengD` (after `LeiHengTalents.LeiHengRed`'s 1×/round refill) does not trigger `LeiHengTalents.ReloadMastery`; `LeiHengTalents.TiantuiStar` (`+1`/`-1` LVL) modifies attack levels only (`Modifier.DefenseLevelBonus => 0`, keeping Capo IIII LVL 2 and Guard Charm LVL 1), shortens cooldowns on `Q/W/E/R/F` only (excluding D and G), and defers `LeiHengOverheatModifier` from `LeiHengCombo` bullets until after Coin 6 finishes; `LeiHengCombo` Prey grants `+1` LVL only (`0%` damage amp, single mark per Lei Heng) and Scorch is standardized to `20` raw damage per `LeiHengBurnModifier` stack everywhere; Break (`Unit.ArePassivesDisabled`) keeps its scope on Inner/Extreme Strength only (still resetting Overheat OOC timer in combat).
  - **Core & cross-hero fixes**: clamped `MasterCoreAbility.LastStandRemaining >= 0` (preventing snapshot corruption when Yellow 4 Prey traps Len in `MasterState.LenLastStand`), added `Modifier.RemovedOnMasterReturn` to clear undispellable Prey on `MasterCore.ReturnToHolding`, passed `attacker:` at all 15 non-LeiHeng melee `Simulation.ResolveDefense` sites, prevented double-clamping `[1, 5]` via `DashParams.LevelClampDelta` and `Simulation.BoostCombatLevel`, stopped `Simulation.ReflectProjectilesInArc` / `IProjectileReflector` from reflecting stationary `Speed == 0` Len traps and fixed `Simulation.ParryProjectile` reflection & lag-comp contact points, switched `VespaBleedModifier` to `DamageSourceKind.DamageOverTime` and Scorch to `DamageSourceKind.Proc`, added polymorphic `Simulation.WasHitCountered` / `Simulation.IsCounterBlocked` so countered melee hits block post-hit debuffs & Tremor Burst across all heroes, fixed `LeiHengCombo` non-lethal clamp for `LeiHengTalents.BeastlyInstinct` via `Unit.OutgoingDamageMultiplierFor`, added `Ability.PrepareCast` for CloseFlurry Shin protection and `Simulation.IsEffectivelyStunned` cast aiming, blocked orders/items during `LeiHengCombo` cast windup, stored `LeiHengR.LeapAttackLevel` for mirror parity, and migrated all 6 Lei Heng `Last*Tick` polling markers to `SimEventKind.AbilityCue` (fixing multi-target Tremor Burst drops).
  - **View, Bisection, Shaders & Asset cleanup**: expanded `UnitViews.IUnitLoadoutView` (`UnitViews.IUnitLoadoutView.OnPauseChanged`, `UnitViews.IUnitLoadoutView.OnLateUpdate`, `UnitViews.IUnitLoadoutView.ResolveIdleClip`, `UnitViews.IUnitLoadoutView.ResolveWalkClip`), moved shared `LateUpdate` and clip resolvers into `UnitViews.FxHelpers.cs`, renamed `UnitViews.ActiveSideCamera`, fixed stale `LeiHengCombo.LastFinisherVictimId` camera/audio hijack, tautological fog check & 1-frame pooled VFX flash in `UnitViews.LeiHengVfxEngine.cs`, reconnect/disconnect world-FX cleanup, deferred `LateUpdate` bisection baking / translucent material restore / negative-scale winding / baked mesh reads in `UnitViews.Bisection.cs` & `MeshBisector.cs`, Mode 2 polar derivative mipmap seam & additive alpha premultiply in `LeiHengVfx.shader` / `LeiHengSlash.shader`, SRP Batcher CBUFFERs in `BisectionCut.shader`, aligned all Russian tooltips/HUD/Codex texts, and pruned 21 unused Lei Heng audio/VFX files from `Resources/` plus 7 unused Vespa precaches from `HeroVisuals.cs`. (Rejected: keeping polled `Last*Tick` fields alongside `SimEventKind.AbilityCue`, leaving Red 2 shifting defense levels, or keeping dead prototype modifiers.)
- 2026-12-04 — Cross-hero balance pass (Ikki, Zenitsu, Vespa, Lei Heng) & weak Combat LVL 0 plumbing (`Ability.cs`, `Dash.cs`, `SimulationState.Units.cs`, `SimulationCombat.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `LeiHengTalents.cs`, `LeiHengD.cs`, `LeiHengQ.cs`, `LeiHengR.cs`, `Vespa.cs`, `VespaW.cs`, `VespaET.cs`, `VespaT.cs`, `VespaTDash.cs`, `VespaF.cs`, `VespaGuard.cs`, `VespaHwandoD.cs`, `VespaD.cs`, `VespaModifiers.cs`, `VespaCombo.cs`, `Ikki.cs`, `IkkiT.cs`, `IkkiCombo.cs`, `ZenitsuChargedDash.cs`, `ZenitsuD.cs`, `ZenitsuQ.cs`, `ZenitsuE.cs`, `ZenitsuCombo.cs`):
  - **Weak Combat LVL 0 without breaking LVL 0 utility immunity**: lowered Vespa's base kit so without Mang he runs as a LVL 0 underdog (`Q/Q2/W/E` = `0`, `E2/R/R2/D-dash/F/Hwando E/Guard` = `1`, `G/Hwando D` = `2`). Because utility LVL 0 attacks ignore defenses (`Simulation.ResolveDefense`), added opt-in `DashParams.ClashesAtZeroLevel` (serialized), `zeroLevelBlocked` on `Simulation.ResolveDefense`, `Simulation.BoostWeakCombatLevel` (clamping `[0, 5]`), and `Ability.HasCombatLevel` for `LVL 0` UI badges across `HeroPanel`, `CodexCatalog`, `KitInspectorView`, and `MatchMenu` (`GameHud.uss` `.lvl-0`). Weak LVL 0 skills lose clashes to LVL 1+, clash equally with LVL 0, are blocked/parried by LVL 1+ shields, and scale `0 → 1 → 2` with Mang. (Rejected: setting `CombatLevel = 0` without `DashParams.ClashesAtZeroLevel`/`zeroLevelBlocked`, which would make Vespa bypass all shields and skip clashes.)
  - **Vespa `VespaCombo` solo damage & full passive Break**: cut `VespaCombo` multipliers (`2.5/2.25/10.5` → `2.0/1.5/8.0` = `16× AGI`, ~`840–1092` net solo damage post-25% MR instead of one-shotting 2000 HP), and wired `Unit.ArePassivesDisabled` across `MangModifier`, `ShinModifier` (`ShinModifier.EffectiveShieldLevelBonus` + live `Simulation.SyncAbilityDefense` on active shields), and `VespaD` (pausing Hwando lifesteal, stun-guard, Shin charging, DualMang OOC, Bleed, and passive Tremor Burst flavors while broken, preserving stored barrier for clean restore).
  - **Lei Heng Red 1 nerf, Red 2 1-bullet R + deferred Overheat, normalized Q/W speed scaling**: cut Red 1 survivability (`LeiHengTalents.ExtremeStrengthMaxStacks` `25 → 20`, `LeiHengTalents.ExtremeStrengthMrPerStack` `1% → 0.5%`, `LeiHengTalents.ShinDamageReductionPct` `20% → 10%`, `LeiHengTalents.ShinSkillLifestealPct` `20% → 12%`, `LeiHengTalents.OutOfCombatRegenPctPerSec` `1% → 0.5%`, lowering max Magic EHP from `5500` to `3761`); made Red 2 `LeiHengR` spend `1` Savage bullet (`savage_bonus_multiplier` `0.55 → 1.50`, `savage_burn_stacks` `4 → 6`) and deferred `LeiHengOverheatModifier` via serialized `LeiHengR.DeferredOverheatRounds` until after landing slam on all `LeiHengR` casts; normalized `LeiHengSlashDashBase` dash speed-to-damage to `+10%` damage per `+10%` bonus dash speed (1:1, capped at `+100%` via `LeiHengSlashDashBase.DashSpeedDamageFactor` with serialized `LeiHengSlashDashBase.ActiveDashChargeT`/`LeiHengSlashDashBase.ActiveDashSpeedMult`) while lowering base Q/W dash multipliers (`1.20–2.25×` → `0.90–1.80×`, `1.25–2.35×` → `0.95–1.90×`). (Rejected: keeping the unclamped linear `(actualSpeed - 1900) / 1500` Q/W formula that yielded `4.72×` multipliers.)
  - **Cross-hero combat bugfixes**: excluded `DamageSourceKind.DamageOverTime` from popping Reaction Charms; passed `directTargetId` through `LeiHengSlashDashBase.StepForwardMelee` and `LeiHengSlashDashBase.ExecuteArcSlash` + `LeiHengD.ApplyBurn`/`LeiHengD.AddTremor` so Capo IIII counters `Unit.IsDirectOnly` dashes cleanly without walking past them; guarded `ZenitsuChargedDash.OnDashHit` and `IkkiT` with `Simulation.WasHitCountered` before stun/marks/Hit 2; fixed Red 1 + Capo IIII full-ammo reload wasting `LeiHengD.ReloadUsedThisRound`, `LeiHengD.OnAttackBlockedByDefense`, `IkkiCombo` mirror `Unit.BaseTimeScale`, `IkkiF` blink stripping `InvisibleModifier`, `ZenitsuD.OnRoundReset` clearing `ZenitsuD.StoredCharge`, `ZenitsuQ`/`ZenitsuE` explicit dash duration, `ZenitsuCombo` uniform disk lightning (sqrt radial sampling), and parried Vespa Q/Q2/E2/F dashes reducing `VespaF` CD.
- 2026-12-04 — Base Shop consumable `ItemId.TeterivBeer` («Пиво "Тетерiв"») & unlimited stackable charges (`Items.cs`, `Modifier.cs`, `SimulationCombat.cs`, `SimulationItems.cs`, `SimulationMatch.cs`, `SimulationState.Units.cs`, `GameNet.cs`, `ItemVisuals.cs`, `HudModifiers.cs`, `CodexCatalog.cs`, `HeroPanel.cs`, `HeroPanel.Economy.cs`, `ScoreboardPanel.cs`, `Assets/Data/Resources/npc/items/teteriv_beer.kv.txt`, `Assets/Fbt/View/Resources/Hud/item_teteriv_beer.png`):
  - Added immediate self-heal consumable `ItemId.TeterivBeer` to `ItemCatalog.BaseShopItems` (`500` gold, `20` s CD, `1` charge consumed per use, Base Shop only — excluded from `BlackMarketState` so low-cost consumables do not dilute auction slots), restoring `400` HP over `5` s (`80` HP/s via `TeterivBeerModifier`, clamping the final tick's `dt` to exact remaining duration so total heal hits `400` HP cleanly under `Simulation.TickDt` and `Unit.TimeScale`), dispellable as a buff and immediately cancelled by `Modifier.RemovedOnDamage` when `Simulation.ApplyDamage` deals `> 0` damage.
  - Widened `ItemSlot.Charges` and `ItemCatalog.MaxStackCharges` from `byte` (cap `99`) to `ushort` (`ushort.MaxValue` = `65535` for stackable items) and switched stack placement/checks to scan all inventory/stash slots so stackable consumables hold arbitrary counts in one slot cleanly across snapshots and HUD/Scoreboard. (Rejected: keeping the 99-charge `byte` cap or hardcoding `TeterivBeerModifier` removal in `SimulationCombat.cs` instead of a generic `Modifier.RemovedOnDamage` hook.)
  - Added bespoke Unity VFX & audio (`UnitViews.TeterivBeer.cs`, `HoverOutlineRenderFeature.cs`, `HoverOutline.shader`, `Assets/Fbt/View/Resources/Vfx/teteriv_ground_seal.png`, `Assets/Art/Audio/Resources/Audio/Items/teteriv_beer.mp3`): mixed cork-pop + glug + fizz + heal-chime SFX on `SimEventKind.ItemUse`, paired with a `Unit.TimeScale`/pause/FoW-aware world-space `Fbt/ShinParticle` particle rig (tight upward-rising translucent beer bubbles, emerald-gold `+` heal crosses, activation foam burst, early damage-cancel splash burst; no hero silhouette glow) and stencil-masked depth-reconstructed ground decals (`HoverOutline.shader` Pass 6 "GroundDecalHeroStencil" marking nearby opaque unit silhouettes on stencil bit `64` + Pass 7 "GroundDecalProject" projecting the camera-aligned «ТЕТЕРІВ» medallion and rotating golden fizz ring with min-difference depth derivatives for crisp curb/stair conformity while heroes stand cleanly on top). (Rejected: flat horizontal quads or `MapNavGrid` height-draped meshes, which still clip into raised sidewalk curbs ignored by nav baking.)
- 2026-12-04 — Lei Heng R dash-speed damage scaling & ammo tooltip deduplication (`LeiHengR.cs`, `lei_heng_abilities.kv.txt`, `AbilityVisuals.LeiHeng.cs`, `HudModifiers.LeiHeng.cs`, `TalentVisuals.LeiHeng.cs`, `LeiHengTests.cs`):
  - Applied `LeiHengSlashDashBase.DashSpeedDamageFactor` (`+10%` damage per `+10%` bonus dash speed, cap `+100%`) to `LeiHengR` inner slam and outer shockwave via serialized `LeiHengR.LeapSpeedMult` (`LeiHengR.SlamDamageMultiplier`), and normalized R's base multipliers (`2.30× / +0.35× / +1.50×` → `1.75× / +0.27× / +1.00×`) so 6-Tigermark R stays at `~4.38×` while Savage (`+50%` → `4.13×`) and Red 1 Extreme Strength (`+1%`/stack) scale R damage just like Q/W. Removed redundant ammo dash-speed clauses from Q/W/R skill descriptions, keeping the speed bonus stated once on D (`LeiHengD`) and the ammo HUD buff ("рывки и прыжок R"). (Rejected: keeping raw `2.30× + 0.35×/round` unnormalized under `LeiHengSlashDashBase.DashSpeedDamageFactor`, which would spike 6-Tigermark R to `5.72×`.)
- 2026-12-04 — Lei Heng Inner/Extreme Strength switched from `%` outgoing damage to flat Strength (`LeiHengModifiers.cs`, `LeiHengF.cs`, `lei_heng_abilities.kv.txt`, `AbilityVisuals.LeiHeng.cs`, `HudModifiers.LeiHeng.cs`, `LeiHengTests.cs`):
  - Replaced `LeiHengInnerStrengthModifier` outgoing damage `%` (`+5%`/stack) with `Modifier.StrengthBonus` (`+7` Strength per stack, `inner_strength_str_per_stack = 7`), still suppressed by `Unit.ArePassivesDisabled`. At base stats (`68` STR / `64` AGI, `LeiHengD.AttackPower` = `66`), `+5%` equals `+6.6` STR/stack; rounding to integer `+7` avoids HUD rounding jitter, matches skill+Burn damage within a few percent (since flat Burn/Scorch/items no longer scale with stacks and Red 2 Overheat now multiplies AP instead of adding linearly), holds up under Grail `+25` stats (`+58%` AP at 15 stacks / `+77%` at 20), and creates live tooltip & Heracles (`MasterIlyasviel.cs`) Strength synergy. (Rejected: `+6` STR/stack, which drops ~10% below baseline once Burn/Grail/Overheat are counted, or fractional `6.5`/`6.6` STR causing alternating HUD integers.)
- 2026-12-04 — Burn DoT exempt from Red 1 / Overheat outgoing penalties & slight Burn DPS bump (`Modifier.cs`, `Unit.cs`, `SimulationCombat.cs`, `LeiHengModifiers.cs`, `LeiHengD.cs`, `lei_heng_abilities.kv.txt`, `AbilityVisuals.LeiHeng.cs`, `TalentVisuals.LeiHeng.cs`, `HudModifiers.LeiHeng.cs`, `LeiHengTests.cs`):
  - Added polymorphic `Modifier.AffectsDamageOverTime` (default `true`; overridden `false` on `LeiHengPassiveStatsModifier` and `LeiHengOverheatModifier`) checked via `Unit.OutgoingDamageMultiplierFor` when `Simulation.ApplyDamage` runs under `DamageSourceKind.DamageOverTime`, so Burn DoT keeps full damage even under Red 1 `-20%` or high Red 2 Overheat stacks while positive DoT buffs (`IlyasvielBlessingModifier`) still apply. Raised `LeiHengD.BurnDpsPerStack` (`burn_dps_per_stack`) slightly from `6` to `7` raw magical DPS/stack (`5.25` post-25% MR). (Rejected: dividing Burn damage by `Unit.OutgoingDamageMultiplier` inside `LeiHengBurnModifier`, which breaks cleanly at `>= 34` Overheat stacks where the multiplier clamps to `0`.)
- 2026-12-04 — Red 1 dedicated `LeiHengR` base multiplier buff (`LeiHengTalents.cs`, `LeiHengR.cs`, `AbilityVisuals.LeiHeng.cs`, `TalentVisuals.LeiHeng.cs`, `LeiHengTests.cs`):
  - Added `LeiHengTalents.Red1TanglecleaverBaseBonus` (`+0.75×`, raising `LeiHengR.EffectiveBaseDamageMultiplier` from `1.75×` to `2.50×` under `LeiHengTalents.LeiHengRed`) because Red 1's 1×/round reload forces empty-drum R casts late in rounds where the normalized `1.75×` base + `-20%` Red 1 penalty dropped empty R below Q+Q2. Brings 20-stack empty Red 1 R to `245` net (from `171`), keeps 0-stack 6-Tigermark Red 1 R near base (`212` vs `217`), and rewards 20-stack full-cylinder commitment (`504` net slam). (Rejected: globally raising `LeiHengR.DamageMultiplier` for non-Red 1 / Red 2 builds.)
- 2026-12-05 — Preserve manual scene layout & chunk edits in `FuyukiMapOptimizer` (`FuyukiMapOptimizer.cs`, `FuyukiMapOptimizer.Meshes.cs`, `FuyukiOrigBindings.cs`, `FuyukiSouthRiverBuilder.cs`, `FuyukiNavBaker.cs`):
  - Removed the destructive `PrefabUtility.RevertPrefabInstance` + forced `EditorSceneManager.SaveScene` call from `FuyukiMapOptimizer`'s active-scene refresh helper, which previously wiped all manual `Assets/Scenes/Fuyuki.unity` PrefabInstance overrides (moved/rotated/deleted buildings and props) on every `FuyukiMapOptimizer.RevertAll` / `FuyukiMapOptimizer.OptimizeAll` run (as happened during the `dd50831` fountain rebake). The scene refresh now only wires `MapSky` sun when missing and refreshes `MapSky.CollectReferences`.
  - Added `FuyukiOrigBindings.ChunkOverride` / `FuyukiOrigBindings.ChunkOverrides` so manual transform/active/removal edits on ephemeral `*_OptChunks` children (e.g. `jp_cars_c-1_0__opt` lowered to `y = -0.68`) are captured from the active Fuyuki scene before `*_OptChunks` teardown and automatically reapplied onto rebuilt chunks across `FuyukiMapOptimizer.RevertAll` → `FuyukiMapOptimizer.OptimizeAll` cycles; synced `o_jp_zakkyo_31`/`o_jp_zakkyo_32` coordinates in `FuyukiSouthRiverBuilder.cs`, switched `FuyukiNavBaker` active checks to respect disabled parent hierarchy, applied the user's current layout edits into `CityDress.prefab` & `ArenaBase.prefab`, and rebaked `Assets/Data/Resources/Maps/fuyuki.nav.bytes`. (Rejected: keeping `PrefabUtility.RevertPrefabInstance` and requiring every manual scene edit to be manually applied before optimization.)
- 2026-12-05 — Match talent currency progression from lost rounds and Holy Grail (`Unit.cs`, `Talents.cs`, `SimulationMatch.cs`, `SimulationState.Units.cs`, `TalentVisuals.cs`, `TalentTests.cs`):
  - Awarded `+1` `TalentTier.White` currency to every losing-team round hero in `Simulation.EndRound` (skipped on draws and winners), capped per hero at `TalentCatalog.MaxLostRoundWhiteTalents` (`8`, tracked via serialized `Unit.LostRoundWhiteTalentsGranted`) so spending whites mid-match cannot raise total loss grants above `8`.
  - Routed `Simulation.OnHolyGrailRound` through `Simulation.AddHolyGrailShards` and granted `+1` `TalentTier.Yellow` currency on a hero's first Holy Grail shard acquisition only (guarded by serialized `Unit.GrailYellowTalentGranted`, bit `4` of `talentFlags`), so Kiritsugu's `2` round-6 shards, `Simulation.RestartRound`, and any extra Grail grants (such as zone rewards) never award a second Grail yellow — capping match yellow currency at `2` (`1` from Grail + `1` from personal relic) while keeping F10 sandbox `Simulation.AddTalentCurrency` unrestricted. Both flags reset in `Unit.ClearTalents` on `Simulation.Rematch` / `Simulation.ResetFirstRoundForMatchStart`. (Rejected: checking only unspent `Unit.WhiteTalentCurrency < 8`, or capping `TalentCatalog.CanUnlock` at 2 yellows and breaking F10 sandbox testing.)
- 2026-12-05 — Dynamic 15-position (`5 × 3`) capture zone layout & delayed activation (`RoundState.cs`, `SimulationMatch.cs`, `SimulationItems.cs`, `MapMetadata.cs`, `Assets/Art/Maps/Fuyuki/FuyukiMetadata.asset`, `MapWorld.cs`, `GameNet.cs`, `GameHud.cs`, `GameHud.Overlays.cs`, `HudMinimap.cs`, `FogOfWarView.cs`, `CaptureZoneTests.cs`):
  - Replaced the single fixed midpoint capture zone with a `5 × 3` (`RoundState.ZoneSlotCount = 15`) layout: each round selects one of `3` vertical lanes (Bot / Mid / Top) uniformly at random (`RoundState.ZoneRow`) from the score-difference column (`RoundState.ColumnForScoreDiff`: col `2` equidistant center when tied, shifted 1 step to col `1`/`3` when losing by `1..3` rounds, and 2 steps to col `0`/`4` when losing by `> 3` rounds), with deterministic fallback grid generation when a map provides no `MapMetadata.CaptureZonePositions` and explicit single-center override preserved via `MapMetadata.OverrideCaptureZone` / `captureZoneCenter`.
  - Kept `RoundState.DefaultZoneRadius` at `1200` u, raised `RoundState.ZoneCaptureTime` from `15` s to `20` s, and added a post-buy-phase `RoundState.DefaultZoneActivationDelay` of `25` s (`RoundState.ZoneActivationRemaining`, `RoundState.IsCaptureZoneActive`) so `25 + 20 = 45` s elapse before the earliest uncontested capture can complete. Hand-tuned Fuyuki's 15 `MapMetadata.CaptureZonePositions` onto open district landmarks covering `~51%` of walkable `MapNavGrid.ZoneArena` while keeping every spawn outside all zones, center col `2` symmetric (`≤ 1.3` s delta), and every zone reachable on foot by the slowest hero (Ikki `300` u/s) before capture finishes with `≥ 3` s margin (verified end-to-end against `Assets/Data/Resources/Maps/fuyuki.nav.bytes` in `CaptureZoneTests`).
  - Previewed the upcoming zone from round start as a muted dashed ring in `GameHud.Overlays.cs` and `HudMinimap` with a `"ЗОНА ЧЕРЕЗ X с"` countdown in `GameHud`, while gating capture progress, `Unit.ZoneContestSeconds`, and unobstructed capture-zone fog sight (`Simulation.HasTeamSight`, `FogOfWarView`) strictly on `RoundState.IsCaptureZoneActive`. (Rejected: `6 × 3` 18-zone layout with split tied columns; increasing `RoundState.DefaultZoneRadius`; placing outer columns behind spawns where `300` u/s heroes need `46–48` s; or hiding the zone position until activation.)
- 2026-12-05 — Lei Heng combo AoE tightening, high-contrast ground indicators, Vespa electric-gold indicators & frontal aim-cone fix (`lei_heng_abilities.kv.txt`, `Ability.cs`, `LeiHengCombo.cs`, `LeiHengQ.cs`, `LeiHengW.cs`, `LeiHengR.cs`, `VespaET.cs`, `VespaT.cs`, `HoverOutlineRenderFeature.cs`, `HoverOutline.shader`, `UnitViews.GroundDecals.cs`, `UnitViews.TeterivBeer.cs`, `UnitViews.LeiHeng.cs`, `UnitViews.LeiHengFx.cs`, `UnitViews.LeiHengComboFx.cs`, `UnitViews.Vespa.cs`, `UnitViews.VespaFx.cs`, `GameHud.cs`, `GameHud.Overlays.cs`, `GameHud.AimOverlays.cs`, `PlayerInput.Overlays.cs`, `LeiHengTests.cs`, `VespaTests.cs`):
  - Replaced `LeiHengCombo`'s circular Coins 1–5 capture (`400` u) with a capsule corridor along each actual pass dash (`LeiHengCombo.TryGetActivePassLine`, `LeiHengCombo.ComboLineHalfWidth` = `150` u, total width `300` u via `Simulation.DistanceToSegment`) so enemies standing off to the side are spared while enemies along the dash path are grabbed during `LeiHengComboStage.FlurryPass` and take a guaranteed Coin 6 finisher hit alongside enemies inside the tightened `280` u `LeiHengCombo.FinisherAoeRadius` crater (`440 → 280` u); tightened Coin 5/6 ground eruptions (`2.95 → 2.50` m and `3.80 / 5.20 → 2.95 / 3.10` m), and centered `LeiHengR` slam eruption directly on `slamPos` (fixing its `1.72` m forward offset mismatch).
  - Extracted the shared stencil-masked depth-projected ground decal pipeline (`HoverOutlineRenderFeature` Pass 6–7) out of `UnitViews.TeterivBeer.cs` into `UnitViews.GroundDecals.cs`, added rectangular corridor projection (`HoverOutlineRenderFeature.GroundDecalEntry.Length`), disabled mipmap blur (`mipChain: false`) so borders stay razor-sharp even under `LeiHengCombo`'s low side camera, and rebuilt textures with dark contrast framing, bold flat-topped rims, saturated alpha fills (avoiding Linear-space near-black collapse), and directional chevron corridors.
  - Kept a unified visual grammar with distinct per-hero palettes so overlapping duels never confuse: **Lei Heng** uses ember-orange (Tigermark) / blazing crimson-magenta + hot gold (Savage / G-Combo / Capo IIII) for R landing & countdown wave, G-Combo `240`/`280` u danger zone, ally-only Q/W live `LeiHengSlashCastMode.ChargeDash` growing corridor (`750 → 1150` u, flashing past `0.5` s `LeiHengSlashDashBase.MinChargeTime`), and both-teams `LeiHengTalents.CapoIIII` counter-stance ring during Reload; **Vespa** uses electric lemon-gold / white-gold for the anchored harpoon tether corridor (`VespaT.TryGetAnchorPosition`, shifting to warning amber-red near `1600..2000` u and dashed crimson past `2000` u `VespaT.ReturnMaxRange`) + shrinking planted harpoon timer ring, both-teams `VespaF` `175` u armed trigger ring at `>= 3` stacks, and ally-only `VespaQRecast` wall-clamped return-dash arrow.
  - Added generic `Ability.AreaHintFor`, `Ability.InnerRangeHintFor`, `Ability.ConeAngleHintFor`, `Ability.OuterAreaHintFor`, and `Ability.ClampAreaCenter` plus `GameHud.AimOverlays.cs`, fixing frontal-sector skills (`VespaE`, `LeiHengQRecast`, `LeiHengWRecast`) that previously drew bogus cursor-centered circles instead of caster-anchored frontal cones, adding `LeiHengSlashDashBase.CloseRange` (`280` u) dashed inner-range rings on Q/W hover/aim, and clamping R's aim ring to `[180..1400]` u with its dashed `420` u outer blast ring. (Rejected: flat ground quads that clip into curbs/ramps, mipmapped 1.8-texel rings that blur out on low cameras, leaking `LeiHengR` windup or Q/W charge/Q2 return paths to enemies, or adding low-value clutter indicators on `LeiHengE` coil / `VespaHwandoD` / `VespaCombo`.)
  - Added a Tremor-independent `0.30` s vertical knockup & stun (`LeiHengR.SlamStunDuration` / `LeiHengR.SlamKnockupDuration` = `0.30` s, `LeiHengR.SlamKnockupHeight` = `155` u) on `LeiHengR` inner slam and a Tremor-independent `0.30` s stun (`LeiHengCombo.FinisherStunDuration`) + higher vertical launch (`LeiHengCombo.FinisherKnockbackHeight` `145 → 200` u) on `LeiHengCombo` Coin 6 Finisher, skipping `MapNavGrid.TraceSegment` on zero-distance vertical knockups in `Simulation.cs` so wall-adjacent knockups never cancel early.
- 2026-12-05 — Half-price base selling, stack-safe grace accounting, and Dota-style RMB item context menu (`Items.cs`, `Simulation.cs`, `SimulationItems.cs`, `SimulationMatch.cs`, `SimulationState.Units.cs`, `GameNet.cs`, `HeroPanel.cs`, `HeroPanel.Economy.cs`, `HeroPanel.ItemMenu.cs`, `HeroPanel.MasterAndTooltips.cs`, `GameHud.uxml`, `GameHud.uss`, `CombatSystemsTests.cs`, `LeiHengTests.cs`):
  - Enabled `ItemSellable = 1` across all 10 Base Shop items and 4 inventory Black Market exclusives (`ItemId.FatePig`, `ItemId.DanteClock`, `ItemId.BlinkDagger`, `ItemId.Strashilka`), keeping soulbound relics, `ItemId.ZelretchSword`, and projected items non-sellable. Retained `RoundState.SellGraceDuration` (`10` s `100%` refund on unused Base Shop buys) while paying `50%` of effective cost (`Simulation.GetBaseShopItemCost` for Base Shop items so `LeiHengTalents.TheThumb` never exploits gold) after grace or use, strictly inside `Simulation.IsInBaseShop`.
  - Tracked per-slot `ItemSlot.RefundCharges` (serialized inside the existing `refundMask` block only while `ItemSlot.RefundRemaining > 0`) so stackable items (`ItemId.WardObserver`, `ItemId.WardSentry`, `ItemId.TeterivBeer`) refund `100%` only for newly bought grace charges and `50%` for older/Black-Market charges identically whether sold 1-by-1 (`wholeStack: false`) or all at once (`wholeStack: true`, via `MatchActionBroadcast.Arg1` in `GameNet.RequestSellItem`), with zero mixed-stack exploit. Scaled non-stackable multi-charge consumables (`ItemId.PigBrick`, `ItemId.PigBrickPoint`) proportionally to remaining charges (`cost * Charges / (2 * InitialCharges)`) so partial-stack merges preserve exact sell value.
  - Replaced the unstyled RMB two-click swap in `HeroPanel` (keeping LMB drag-and-drop swap/merge and Shift+RMB / drag-to-shop quick-sell) with an anchored Dota 2-style RMB context menu (`HeroPanel.ItemMenu.cs`: `"Продать"` / `"Продать 1 шт."` + `"Продать весь стак"` for stacks, live grace timer & base-only lock feedback, and `"Выбросить"`), protecting against accidental sells while walking near base with RMB. (Rejected: instant 1-click RMB sell without confirmation, flat `50%` refund on `1/6`-charge `ItemId.PigBrick`, or applying `100%` grace across an entire stack when mixing old/Black-Market items with a fresh buy.)
- 2026-12-05 — Raised Vespa & Lei Heng combo cooldowns (`vespa_abilities.kv.txt`, `VespaCombo.cs`, `lei_heng_abilities.kv.txt`, `LeiHengCombo.cs`, `VespaComboTests.cs`, `LeiHengTests.cs`, `docs/ABILITIES.md`): increased `VespaCombo` cooldown from `120` s to `240` s and `LeiHengCombo` cooldown from `110` s to `350` s (both KV data and `VespaCombo.FromData` / `LeiHengCombo.FromData` fallbacks).
- 2026-12-05 — Merged `origin/main` (Lei Heng, 3-style HUD, 3D podium, dynamic capture zones, base item selling) with Master Shirou, Ikki/Zenitsu/Li Shuwen talent trees, Li Shuwen rework & balance pass (`Items.cs`, `blink_dagger.kv.txt`, `HoverOutline.shader`, `HoverOutlineRenderFeature.SumiE.cs`):
  - Extended `ItemCatalog.GrantsTalentCurrencyOnAcquire` to all 5 hero relics (`ItemCatalog.IsRelic`), enabled `ItemSellable = 1` on `ItemId.BlinkDagger` (keeping `ItemSlot.Projected` items unsellable), kept `RoundState.GrailBoonCount = 3` (no anti-stun shard), numbered `HoverOutline.shader` Sumi-E passes as `8–9` after GroundDecals `6–7`, and combined `Unit.HealingMultiplier` × `Unit.IncomingHealingMultiplier` in `Simulation.Heal`.
- 2026-12-06 — Li Shuwen Q `1650` max range & Ikki Cursed Shura `-0.5` stats/s + `-0.2%/s` dash speed drain (`li_shuwen_abilities.kv.txt`, `LiShuwen.cs`, `Modifier.cs`, `Unit.cs`, `Simulation.cs`, `IkkiTalents.cs`, `UnitViews.Events.cs`, `UnitViews.Vespa.cs`, `UnitViews.Ikki.cs`, `HudModifiers.Ikki.cs`, `AbilityVisuals.Ikki.cs`, `TalentVisuals.Ikki.cs`, `IkkiTalentTests.cs`):
  - Raised `LiShuwenQ.MaxDashDistance` (`max_dash_distance`) from `1250` to `1650`.
  - Lowered `IkkiShuraDrainModifier` stat drain from `-1` to `-0.5` STR/AGI/INT per stack (`IkkiTalents.CursedShuraStatsDrainPerStack = 0.5f`) and added generic `Modifier.DashSpeedPercent` / `Unit.DashSpeedMultiplier` (clamped at `>= 0.05`, applied to `Simulation.MoveDash` `dt` and View dash animation/ribbon clocks) so `IkkiShuraDrainModifier` slows all of Ikki's dashes by `0.2%` per second (`IkkiTalents.CursedShuraDashSlowPctPerStack = 0.2f`) while preserving exact dash distances.
- 2026-12-06 — Zenitsu combo lightning/audio cleanup, Shirou Stage 4 seal threshold (`25 → 20`), and Li Shuwen R/T cooldown reductions (`zenitsu_abilities.kv.txt`, `ZenitsuCombo.cs`, `UnitViews.Zenitsu.cs`, `shiro.kv.txt`, `MasterShiro.cs`, `AbilityVisuals.Masters.cs`, `li_shuwen_abilities.kv.txt`, `LiShuwenT.cs`, `MasterShiroTests.cs`, `LiShuwenTTests.cs`, `LiShuwenWhiteTalentTests.cs`):
  - Cut `ZenitsuCombo` ambient lightning density from `3–4` bolts every `0.1` s to `1–2` bolts every `0.25` s (`zone_lightning_interval`, reducing simultaneous `zenitsu_lighting_strike.vpcf` precache from `42` to `14`), throttled combo lightning SFX to `>= 28` ticks (`~0.5` s) at `0.30×` volume, and lowered Zenitsu combo release (`0.50×`), 2D Q voice/SFX (`0.45×`), victim hit (`0.55×`), and combo music (`0.65×`) volumes in `UnitViews.Zenitsu.cs`.
  - Lowered `ShiroEvolution.Stage4SpentThreshold` (`stage4_spent_seals`) from `25` to `20`, interpolated `ShiroEvolution.Stage4SpentThreshold` in `AbilityVisuals.Masters.cs`, and reduced `ShiroSwordBarrage` (F) `custom_cast_time` from `1.0` s to `0.75` s (scaling `shirou_anim` cast rate proportionally in `UnitViews.Shiro.cs` and formatting `{b.CastTime:0.##}`).
  - Lowered `LiShuwenR` base cooldown from `35` s to `30` s and `LiShuwenT` base cooldown from `44` s to `38` s (`32` s with `LiShuwenTalents.OneInchPower`).
- 2026-12-06 — Zenitsu combo friendly-fire lightnings, Ikki F-F `25` s CD + low-HP wall pass-through, and Li Shuwen stun/speed pass (`ZenitsuCombo.cs`, `AbilityVisuals.Zenitsu.cs`, `ikki_abilities.kv.txt`, `IkkiFF.cs`, `AbilityVisuals.Ikki.cs`, `li_shuwen_abilities.kv.txt`, `AbilityVisuals.LiShuwen.cs`, `ZenitsuComboTests.cs`, `IkkiBoostDashTests.cs`):
  - Made `ZenitsuCombo` ambient arena lightnings damage and stun allies too (excluding Zenitsu himself, `Unit.IsProtected`, and `Unit.IsComboProtected`), keeping charge pulses and overcharge blast enemy-only.
  - Raised `IkkiFF` cooldown from `5` s to `25` s and added serialized `IkkiFF.PassThroughTerrain` (`IkkiFF.PassThroughHealthFraction = 0.5f`): casting F-F at `<= 50%` HP switches its Strike dash to `DashTerrainMode.PassThroughAndSettle`.
  - Trimmed Li Shuwen stuns across his kit (`li_shuwen_q` `0.25–0.90 → 0.20–0.75` s, `li_shuwen_q_recast` `0.65 → 0.50` s, wall slams `1.25 → 1.0` s, `li_shuwen_w` base `0.35 → 0.25` s / flurry `0.28 → 0.22` s / finisher `0.65 → 0.50` s, `li_shuwen_r` `0.28 → 0.23` s, `li_shuwen_f` tornado `0.35 → 0.25` s, `li_shuwen_t` `0.22/0.85 → 0.18/0.65` s, `li_shuwen_combo` `1.2 → 1.0` s), sped up talented `LiShuwenW` (`flurry_strike_windup` `0.10 → 0.085` s, `flurry_strike_interval` `0.175 → 0.14` s, `flurry_finisher_windup` `0.20 → 0.16` s), and sped up base `LiShuwenR` (`custom_cast_time` `0.5 → 0.42` s with `Rate = 1.90f`, `strike_windup` `0.10 → 0.085` s, `strike_interval` `0.175 → 0.145` s).
  - Imported Master Shirou's `"death"` animation (`Assets/Art/Masters/Shiro/emiya_death.fbx`, `1.0` s @ `30` fps, WrapMode.ClampForever) into `Assets/Art/Masters/Shiro/shirou.vmdl` so `MasterState.Downed` plays it automatically via `UnitViews.SyncDeathAnimation`.
  - Added gradual `ZenitsuCombo` lightning ramp during the `3` s `ThunderComboStage.Charging` cast (`ZenitsuCombo.ChargeLightningFirstDelay = 0.55` s, quadratic ease from `ZenitsuCombo.ChargeLightningStartInterval = 0.75` s single bolts down to `1–2` bolts every `0.1` s `zone_lightning_interval` in `Overcharge..Flight`, precaching `24` bolts); added `VfxPlayer.Effect.MuteSounds` to silence `zenitsu_strike.vpcf`'s embedded `RenderSound` on combo/retaliation lightning bolts (which previously bypassed `UnitViews` throttling with 24 full-volume `95` m voices), tightened `VfxSoundPlayer` rolloff to `8..42` m (`0.35×` for ChainLighting), and gated combo lightning SFX strictly within `22` m of the camera focus (`42`-tick throttle, `0.12–0.18×` volume, `6..34` m rolloff).
- 2026-12-06 — Vespa cooldown/damage nerf & Lei Heng Red 1 Shin buff (`vespa_abilities.kv.txt`, `VespaTalents.cs`, `Vespa.cs`, `VespaW.cs`, `VespaET.cs`, `VespaT.cs`, `VespaF.cs`, `VespaD.cs`, `VespaCombo.cs`, `VespaGuard.cs`, `TalentVisuals.Vespa.cs`, `LeiHengTalents.cs`, `LeiHengModifiers.cs`, `LeiHengR.cs`, `LeiHengT.cs`, `TalentVisuals.LeiHeng.cs`, `AbilityVisuals.LeiHeng.cs`, `HudModifiers.LeiHeng.cs`, `VespaTests.cs`, `VespaTalentTests.cs`, `VespaHwandoTests.cs`, `VespaRelicTests.cs`, `VespaComboTests.cs`, `LeiHengTests.cs`):
  - **Vespa Crabro** (missed the 2026-12-05 roster-wide `-35%` damage pass and ran ultra-low cooldowns): raised cooldowns (`VespaQ` `6 → 10` s, `VespaW` charge restore `4 → 7.5` s, `VespaE` `4 → 7` s & Hwando E `10 → 14` s, `VespaT` `20 → 26` s & Gungnir R `10 → 16` s / min `6 → 12` s, `VespaF` `20 → 32` s, `VespaGuard` `20 → 24` s) and cut AGI damage multipliers ~35% across the kit (`VespaQ`/`VespaQRecast` `2.5 → 1.65`, `VespaW` `2.0 → 1.3`, `VespaE` `2.2 → 1.35`, Hwando E wave `6.0 → 3.8`, `VespaEStinger` `4.5 → 3.0`, `VespaT` throw/return `3.0/3.5 → 2.0/2.3`, `VespaF` pass/finisher `1.5/2.5 → 0.95/1.75`, `VespaCombo` `2.0/1.5/8.0` (`16×`) → `1.5/1.1/6.1` (`12×`, `630` net at 70 AGI), `VespaD.DefaultBleedAgiMultiplier` `0.2 → 0.15`, `VespaTalents.RelicAgiPerTremor` `0.3 → 0.2`) while keeping Q/W/R → E reset loops and `VespaD` Shin pacing intact (`shin_max = 1000`). (Rejected: removing `VespaE.ResetCooldown` or lowering base AGI below 70, which would flatten Vespa's combo-reset rhythm and Shin scaling.)
  - **Lei Heng Red 1 (`LeiHengTalents.LeiHengRed` — Shin / Extreme Strength) & base kit damage/CD polish (`lei_heng_abilities.kv.txt`, `LeiHengQ.cs`, `LeiHengW.cs`, `LeiHengE.cs`, `LeiHengR.cs`, `LeiHengCombo.cs`, `LeiHengT.cs`, `LeiHengTalents.cs`, `LeiHengModifiers.cs`)**: the 2026-12-04 survivability halving left Red 1 underpowered against Red 2 (`LeiHengTalents.TiantuiStar`) because `-20%` damage pushed 20-stack effective AP below base 15-stack Lei Heng and `10`-round Shin woke up with only 2 bullets left in the round. Softened `LeiHengTalents.Red1DamageFactor` (`0.80 → 0.85`), lowered `LeiHengTalents.ShinRequiredRoundsSpent` (`10 → 6`, awakening Shin after 1 cylinder), buffed `LeiHengShinModifier` (`LeiHengTalents.ShinDamageReductionPct` `10% → 15%`, `LeiHengTalents.ShinSkillLifestealPct` `12% → 20%`, added ShinCombatLevelBonus = `+1` attack LVL (removed 2026-12-09) with `Modifier.DefenseLevelBonus => 0`, made `LeiHengR` mid-air leap unstoppable against normal stuns via `Ability.IgnoresStunDuringDash` while keeping its 1.0 s ground cast interruptible, and switched `LeiHengT` Winged Tiger under `LeiHengShinModifier` via `LeiHengT.UsesShinCooldownMode` to a bullet-free `8` s CD dash `LeiHengTalents.WingedTigerShinCooldown` so Yellow 3 stays active after Red 1's single reload runs dry), and raised `LeiHengTalents.ExtremeStrengthDashSpeedPctPerStack` (`1% → 1.5%`, max `+30%` matching Tigermark speed on empty drum) and `LeiHengTalents.OutOfCombatRegenPctPerSec` (`0.5% → 1.0%`). Separately tightened Lei Heng's base cooldowns (`Q 7→8.5`, `W 10→12`, `E 12.5→15`, `R 18→22` s) and shaved ~12–15% off Q/W/E/R/G damage multipliers (leaving all stack caps/counts untouched) so base Lei Heng aligns with the post-2026-12-05 roster and Red 1 vs Red 2 stay balanced. (Rejected: nerfing Red 2 mechanics, changing stack counts, or restoring the old 5500 Magic EHP Red 1 tankiness.)
- 2026-12-06 — Core bugfixes from balance audit (`SimulationMasters.cs`, `MasterShiro.cs`, `Ability.cs`, `SimulationItems.cs`, `VespaW.cs`, `ZenitsuD.cs`, `LiShuwenD.cs`, `MasterShiroTests.cs`, `MatchEconomyTests.cs`):
  - Fixed `Simulation.GrantProjectedItem` and `Simulation.CanReceiveItem` for `ItemId.BlackMarketGuard` so projecting it applies `BlackMarketGuardModifier` without bricking an inventory slot and `ShiroProjection.CanStartProjection` rejects duplicates.
  - Fixed upgraded `ItemId.ZelretchSword` cooldown accounting: `VespaW.RefillCharges` now returns total remaining recharge time across all missing charges (not just 1 active timer), and `Ability.ResetRoundUsageCooldown` bills hidden cooldowns reset by `Ability.ResetRoundUsage` (`ZenitsuD` retaliation CD and `LiShuwenD` shadow CD).
- 2026-12-06 — Main-screen Servant & Master pre-selection carried unlocked into Lobby & Draft (`MatchMenu.cs`, `MatchMenu.Lobby.cs`, `MatchMenu.Draft.cs`, `GameNet.Lobby.cs`, `GameHud.uxml`, `LayerAuditFixTests.cs`):
  - Synced `GameNet.SelectedHero` / `GameNet.SelectedMaster` immediately on main-screen picks, shared lobby-entry state preparation across both Host room creation and Client IP join, reset room/draft sync caches when leaving a room or entering a match, synced on first own-slot arrival in `LobbyPhase.PreMatch` / `LobbyPhase.DraftHero` / `LobbyPhase.DraftMaster`, allowed unlocked `LobbyCommandKind.PickMaster` (`GameNet.RequestPickMaster`) hover during `LobbyPhase.DraftHero` so master pre-selection carries cleanly into `LobbyPhase.DraftMaster`, updated unlocked dropped slots on draft reconnect, and aligned main-screen / `LobbyPhase.PreMatch` pre-selection hints while keeping both picks strictly unlocked until confirmed. (Rejected: auto-locking main-screen choices on lobby entry, which would bypass draft confirmation and unique-Servant negotiation.)
- 2026-12-06 — Shirou F self-orbit buff, Shirou audio deduplication, and Li Shuwen Q invisibility vision-cone fix (`shiro.kv.txt`, `MasterShiro.cs`, `MasterShiroBarrage.cs`, `AbilityVisuals.Masters.cs`, `UnitViews.ShiroFx.cs`, `UnitViews.Shiro.cs`, `EnemyVisionConeView.cs`, `MasterShiroTests.cs`):
  - Raised `ShiroSwordBarrage.OrbitDuration` (`orbit_duration`) from `15` s to `25` s and shortened `ShiroSwordBarrage.OrbitRegenInterval` (`orbit_regen_interval`) from `5` s to `3` s (`ShiroSwordOrbitModifier` + tooltip).
  - Deduplicated & mixed Shirou's weapon SFX (`UnitViews.ShiroFx.cs`, `UnitViews.Shiro.cs`): added per-category cooldown gates (`0.09` s for impact/clash, `0.16` s for trace/orbit/homing summon) so simultaneous 2–4 ground-cast F sword hits or clash latches play once instead of phase-stacking on the same frame, lowered volumes (`0.24×` sword/homing hit & clash, `0.28×` pipe hit, `0.30×` `rin_f_gem`), and tightened spatial rolloff to `7..42` m.
  - Fixed `EnemyVisionConeView` (`EnemyVisionConeView.ShouldShowConeFor`) leaking Li Shuwen's crimson directional Q charge vision cone to enemies while invisible (e.g. `LiShuwenD.HarmonyStealthActive` without True Sight) or camouflaged: `EnemyVisionConeView.Update` now skips enemy units that are invisible without `Simulation.HasTrueSight` or camouflaged (`Simulation.IsCamouflagedFrom`) on both sim and drawn units (charge particles in `UnitViews.LiShuwenCombo.cs` already respected `!hidden`).
- 2026-12-06 — Major balance & mechanic pass across Zenitsu, Ikki, Li Shuwen, and Emiya Shirou (`Ability.cs`, `SimulationOrders.cs`, `SimulationItems.Deployables.cs`, `Items.cs`, `Modifier.cs`, `PlayerInput.cs`, `UnitViews.cs`, `HudModifiers.cs`, `CodexCatalog.cs`, `zenitsu_abilities.kv.txt`, `Zenitsu*.cs`, `ikki_abilities.kv.txt`, `Ikki.cs`, `IkkiTalents.cs`, `li_shuwen.kv.txt`, `li_shuwen_abilities.kv.txt`, `LiShuwen*.cs`, `shiro.kv.txt`, `MasterShiro.cs`, `ShiroProjectionPanel.cs`):
  - **Shared hooks**: added `Ability.RequiresUnitTargetFor` (wired in `Ability.cs`, `SimulationOrders.cs`, `PlayerInput.cs`) so stances/talents can toggle unit-targeting cleanly; added `Ability.OnOwnerOtherCastExecute` in `SimulationOrders.cs` so cast-triggered passives fire on cast execution rather than cancelled starts; lowered `Simulation.GetUnitVision` floor from `220` u / `0.1×` to `0` so stacking personal-vision reductions can blind down to `0` u while `LiShuwenShadowBlindModifier` (`-75%`) remains `450` u; added `ItemCatalog.IsBlackMarketExclusive` and extended `IItemProjectionAbility` with `IItemProjectionAbility.FreeProjections`, `IItemProjectionAbility.MaxFreeProjections`, and `IItemProjectionAbility.EffectiveGoldCost`; guarded `UnitViews.DisorientCamera` on `|YawDegrees| > 0.01`.
  - **Zenitsu**: reduced all damage multipliers by `25%` (`×0.75`) and `ZenitsuW` additionally by `15%` (`×0.6375`); reduced non-combo stuns by `35%` (`×0.65`, decoupling `ZenitsuTalents.RetaliationStunDuration = 0.455` s from combo); removed all stuns from `ZenitsuCombo` / `ZenitsuComboDash` and combo-dash `ZenitsuD` bursts (via serialized `finishNoStun` so the delayed burst after the final dash stays stun-free); stretched `ZenitsuE` staging by `+30%` (`custom_cast_time 3.9` s, `ZenitsuE.AirDuration` `1.755` s, `ZenitsuE.RiseDuration` `0.325` s, `ZenitsuE.FallDuration` `0.26` s, `ZenitsuE.FallEffectLead` `0.0975` s, flight clip rate scaled) while preserving dash speeds (`700–5400`); removed half-charge lightning pulses from `ZenitsuTalents.RicochetFlash`; locked `ZenitsuR` knockup `targetPos` and `ZenitsuT` launch `center` so neither follows enemies who teleport or move quickly (e.g. W seal).
  - **Ikki**: halved all `IkkiTalents.CursedShura` numeric debuffs (`0.5%` current HP/s, `-0.25` all stats/s, `-2.5` MS/s, `-0.1%` dash speed/s, `+0.025` s cast penalty per `10` s), raised `IkkiTalents.CursedShuraAllStatsBonus` by `20%` (`17.5 → 21`), added `IkkiTalents.CursedShuraLevelBonus = 1` via `CombatBoostModifier.CombatLevelBonus` (boosting all combat & defense LVL including `IkkiFF` without double-counting `CombatBoostModifier.LevelBonus`), and raised `IkkiT.HitRadius` by `10%` (`350 → 385`, `rb7 orange.mdx` `8.50 → 9.35`).
  - **Li Shuwen**: raised base MS `320 → 350` and added `+2` MS/pt (`destruction_ms_per_point`) & `+0.3` stats/pt (`30` at `100`) on Destruction; switched `LiShuwenTalents.LethalShadow` blink from `25` Destruction cost to `1` armed charge per executed non-passive/non-combo skill (`LiShuwenD.RedBlinkReady`); switched Destruction `LiShuwenShredModifier` to gain stacks from `%` of target max HP dealt (serialized `LiShuwenShredModifier.StackRemainder`, cap `100`, `+1%` `Modifier.IncomingDamageAmpPercent` per stack); made `LiShuwenT` unit-targeted under Destruction (`LiShuwenT.ManualSnapRadius` `200` u) and stun-immune under Harmony (`ISameTickStunGuardAbility` + `Ability.IgnoresStunDuringActive`), added `0.3` s stun on T's first jab (`LiShuwenT.FirstHitStunDuration`), and sped up T by `25%` (`durations / 1.25`, anim rates `×1.25`); added Harmony skill-hit CDR (`1%` of max CD per existing enemy shred stack, gated once per cast via serialized `harmonyCdrAppliedMask`) and Harmony loss on taking damage (`2.5` per `100` dmg); nerfed `LiShuwenCombo` base `finisher_damage_multiplier` by `35%` (`11.0 → 7.15`); made `LiShuwenShadowF` pass through obstacles; removed `LiShuwenR` strike stun (`0` s), made R uninterruptible by ordinary stuns (`Ability.IgnoresStunDuringCast`/`Ability.IgnoresStunDuringActive`, checking `Simulation.HasUndispellableStun`), and replaced `LiShuwenTalents.PhantomAssault` camera flipping with stacking `LiShuwenRVisionModifier` (`-30%` personal vision/hit, `3.0` s, reaching `0` u after 4 hits).
  - **Emiya Shirou**: added `+5%` projection discount per stage (`ShiroEvolution.StageDiscountPercent`) stacking with Stage 5 `-25%` (up to `60%` at Stage 7); added `+1` free projection per round once Stage 3 unlocks (`ShiroProjection.FreeProjections`, cap `3`, spent before `Unit.MasterMana`, shown via `Ability.SlotCounter` and `ShiroProjectionPanel`, serialized in snapshots); added `+50%` gold cost surcharge on `ItemCatalog.IsBlackMarketExclusive` items during projection (`ShiroProjection.EffectiveGoldCost`).
- 2026-12-06 — Follow-up fixes, shop/master expansions, Li Shuwen/Ikki tuning, HUD polish & Patch Notes tab (`Unit.cs`, `Modifier.cs`, `MapNavGrid.Sight.cs`, `EnemyVisionConeView.cs`, `Items.cs`, `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `SimulationMatch.cs`, `RoundState.cs`, `MasterLen.cs`, `MasterCore.cs`, `SimulationMasters.cs`, `GameNet.cs`, `LiShuwen.cs`, `LiShuwenD.cs`, `IkkiFF.cs`, `IkkiTalents.cs`, `UnitViews.cs`, `UnitViews.Ikki.cs`, `UnitBars.cs`, `PlayerInput.cs`, `HeroPanel.cs`, `HeroPanel.Economy.cs`, `HeroPanel.MasterAndTooltips.cs`, `MatchMenu.cs`, `MatchMenu.Lobby.cs`, `PatchNotesPanel.cs`, `GameHud.uxml`, `GameHud.uss`):
  - **Wards, Base Shop & Masters**: routed ward basic attacks through normal `Simulation.HeroAttackPoint` (`0.35` s) swing windup so hero attack animation plays instead of cancelling on frame 0, and raised ward HP to `2` hits (`Loadouts.WardSentry`) / `3` hits (`Loadouts.WardObserver`); added `ItemCatalog.IsBuyableAnywhere` for `ItemId.WardObserver`, `ItemId.WardSentry`, and `ItemId.TeterivBeer`; added Base Shop master services (`RoundState.MasterSealShopCost` `3000` g for `+1` Command Seal via `Simulation.BuyMasterSeal` / `GameNet.RequestBuyMasterSeal`, `RoundState.MasterRefreshSealsCost` `5000` g for refreshing all `MasterAbilityBase` cooldowns via `Simulation.RefreshMasterSeals` / `GameNet.RequestRefreshMasterSeals`); added `+25%` gold gain passive for Master Kiritsugu (`Simulation.ComputeGoldGain`, excluding refunds); added `Unit.DefaultMoveSpeedCap` (`550`) + `Modifier.MoveSpeedCap` (`RoundStartHasteModifier` = `1000`) and `LenPassiveModifier` (`+50` MS, `+100` upgraded, `1000` MS cap); removed instant `ItemId.VanishStep` synergy with upgraded Ilyasviel.
  - **Li Shuwen**: gated `LiShuwenD` Meditation on `!LiShuwenD.IsVisibleToAnyEnemy` (respecting `MapNavGrid` FoW + navless enemy vision); hid enemy Q vision cone under `LiShuwenTalents.LethalShadow` via `VisionProfile.HideEnemyCone`; raised `destruction_gain_per_100_damage` `+25%` (`2.5 → 3.125`); capped Harmony Shadow-Walk duration at `5.0` s (`LiShuwenD.ShadowDurationRemaining`) and fixed `UnitBars` / `UnitViews` so camouflaged units show their HP bar whenever visible to own team or enemies with True Sight; added `0.25` s temporary Harmony invisibility break (`LiShuwenD.HarmonyStealthBreakRemaining`) on taking or dealing damage.
  - **Ikki**: lowered `IkkiT.SecondStunDuration` (`1.5 → 0.75` s) and `IkkiEE` stun `-35%` (`2.0 → 1.3` s); moved `IkkiCombo` `YH-G` cast audio to a dedicated `IkkiLoadoutView` `AudioSource` stopped immediately on death/abort/fog; stopped `IkkiFF` from stripping `IkkiComboTimeSlowModifier`; reverted `IkkiT` `rb7 orange.mdx` VFX scale (`9.35 → 8.50`); raised `IkkiTalents.CursedShura` numeric debuffs `+25%` (`0.625%` HP/s, `-0.3125` stats/s, `-3.125` MS/s, `-0.125%` dash/s, `+0.03125` s cast per `10` s).
  - **Input, Tooltips & Main Menu**: added `PlayerInput` read-only inspect auto-return on any issued command/arming (excluding continuous `OrderKind.Aim` and solo sandbox control); eliminated showcase & in-match tooltip jumping (`Mathf.Round` + `1.5` px deadzone, unscaled layout anchors, fixed `368` px fallback width, `#tooltip-cd` dedicated row, diff-guarded label updates); added Main Menu **Патчи** tab (`PatchNotesPanel`) across all 3 HUD visual styles.
- 2026-12-06 — Project-wide & Dota VFX / Zenitsu optimization pass (`ParticleSpritecard.shader`, `VfxPlayer*.cs`, `VfxRenderFeature.cs`, `VfxLibrary.cs`, `VfxModelDrawer.cs`, `VfxLightPlayer.cs`, `Assets/Fbt/Vfx/*.cs`, `Assets/Fbt/Vfx/Wc3/*.cs`, `HoverOutlineRenderFeature*.cs`, `HoverOutline.shader`, `FogOfWarView.cs`, `HudMinimap.cs`, `MapWorld.cs`, `EnemyVisionConeView.cs`, `UnitBars.cs`, `HeroPanel*.cs`, `ScoreboardPanel.cs`, `HudStyleEngine.cs`, `HudModifiers*.cs`, `UnitViews.*.cs`, `PlayerInput.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `SimulationCombat.cs`, `LiShuwenT.cs`, `MapNavGrid.Sight.cs`, `RemoteInterpolation.cs`, `NetPackets.cs`, `GameNet.cs`):
  - **VFX shaders & GPU pipeline**: changed the simple-card variant in `Assets/Fbt/View/Vfx/ParticleSpritecard.shader` from shader_feature_local to multi_compile_local so standalone builds stop stripping the fast shader variant (~80% of 634 spritecard renderers previously fell back to the 5-layer uber-shader in player builds); added a uniform single-layer fold fast path and perspective eye-depth ray distance in feathering; switched streaming `VfxPlayer` `GraphicsBuffer`s to `GraphicsBuffer.UsageFlags.LockBufferForWrite`; cached per-camera frustum planes & `VfxPlayer.CameraWantsSceneColor` once per frame; sorted Phase 2 batches by material/texture; gated WC3 depth requests via `MdxDefinition.HasSoftFadeMaterial` and `VfxRenderFeature` read-only depth attachments; cached negative `VfxLibrary.Wc3Texture` misses; skipped invisible `VfxModelDrawer` posing and dirty-checked `VfxLightPlayer` lights.
  - **Dota `.vpcf` & WC3 `.mdx` CPU runtime (targeting Zenitsu storms, `4261000_seal`, and dash ribbons without degrading authored visuals)**: replaced hot per-particle dictionary state lookups with dense integer slot arrays on `ParticleSystem`; hoisted `!IsPerParticle` inputs, pre-baked curl noise gradients (`Noise.cs`), and moved `ParticleSystem` `indexById` to `[ThreadStatic]` buffers; added `ParticleSystemDefinition.CanStepChildrenInParallel` (`ParticleSystem.BeginParallelChildStep` / `ParticleSystem.StepAsChild`) so heavy multi-child roots like 61-node `4261000_seal` fan out across all worker threads; added `RenderRopes.TryCopyScaledGeometry`, segment `t = 1` sample reuse, and renderer/particle-count adaptive `RenderContext.MaxRopeSubdivisions` so stacked Zenitsu dash/seal ropes skip duplicate Catmull-Rom tessellation and uncapped 128× subdivisions; tightened `RenderModels.UsesControlPointModel` and `ParticleSystem.NeedsBonePoseNow`; skipped dead-end continuous root emission on all-disabled-renderer parents (`zenitsu_charge`); fixed O(N²) particle sorting and per-vertex inverse-transpose matrix inversions in `MdxInstance`.
  - **Rendering, FoW, HUD, Core & Net hot paths**: switched `HoverOutline.shader` Pass 6 to hardware `ZTest LEqual`, eliminated 4× per-pixel inverse-VP matrix multiplies in Pass 7 ground decals, added decal union-AABB occluder culling and zero-copy `resources.cameraColor` ping-pong on RendSpace/Sumi-E; added O(1) 2D prefix-sum ray-rect blocker culling in `MapNavGrid.StampSightMask`, O(1) `FogOfWarView.TrySampleSimPointVisible` for visual FX/projectiles/swords/bolts (skipping allied Lei Heng FX), and throttled `FogOfWarView.MinimapVersion`; hoisted `MapWorld.UpdateView` probe rays and cached stationary `EnemyVisionConeView` geometry; moved `UnitBars` and `HeroPanel` status fills to transform-only translate/scale, gated closed `ScoreboardPanel` updates, and eliminated per-frame string/delegate/buffer GC churn across `HudModifiers`, `HeroPanel`, `SimulationDash.cs`/`SimulationProjectile.cs`/`SimulationCombat.cs`/`LiShuwenT.cs`, `RemoteInterpolation`, `NetPackets.cs`, and `GameNet`. (Kept authored Zenitsu `.vpcf.txt` particle trees visually unchanged; optional visual-density cuts remain user-selectable.)
- 2026-12-06 — Wave 2 deep optimization & standalone-build shader fixes (`Assets/Fbt/View/Map/Shaders/*.shader`, `FbtMapCommon.hlsl`, `HeroLitTwoSided.shader`, `HeroTranslucent.shader`, `BisectionCut.shader`, `ParticleModel.shader`, `Wc3Mdx.shader`, `ParticleProjected.shader`, `ShinAura.shader`, `LeiHengVfx.shader`, `LeiHengSlash.shader`, `Assets/Settings/PC_RPAsset.asset`, `VfxPlayer*.cs`, `VfxModelDrawer.cs`, `VfxLightPlayer.cs`, `VfxSoundPlayer.cs`, `UnityParticleModel.cs`, `SceneModelObject.cs`, `MdxDefinition.cs`, `MdxInstance*.cs`, `Wc3Ribbon*.cs`, `ParticleSystem.cs`, `Emitters.cs`, `EnemyVisionConeView.cs`, `UnitViews*.cs`, `GameHud*.cs`, `HeroPanel.cs`, `MatchMenu*.cs`, `BlackMarketPanel.cs`, `ShiroProjectionPanel.cs`, `Modifier.cs`, `Prediction.cs`, `RemoteInterpolation.cs`, `Simulation*.cs`, `NavPathfinder.cs`, `IkkiD.cs`, `IkkiT.cs`, `LiShuwenD.cs`, `LiShuwenCombo.cs`, `LeiHengF.cs`, `LeiHengCombo.State.cs`, `VespaCombo.cs`):
  - **Shaders & URP standalone safety**: promoted local feature keywords in `FuyukiBuilding.shader` to multi_compile_local so faded building copies keep their shader variants in standalone builds; replaced unreferenced URP particle/unlit `Shader.Find` lookups in `EnemyVisionConeView.cs`, `UnitViews.VespaFx.cs`, `UnitViews.VespaComboFx.cs`, `UnitViews.LiShuwenGComboFx.cs`, and `UnitViews.LeiHengVfxEngine.cs` with bundled Resources/Fbt shaders; added matching UnityPerMaterial cbuffers to Passes 1–3 of `HeroLitTwoSided.shader` for SRP Batcher compatibility; disabled unused punctual additional-light shadows in `Assets/Settings/PC_RPAsset.asset` and migrated URP cluster loop directives; added lightweight matte shading in `FbtMapCommon.hlsl` for `FuyukiGround.shader`, `FuyukiBark.shader`, `FuyukiRoad.shader`, and `TerrainBlend.shader` (plus interior texture-fetch skipping and polynomial sRGB conversion in `FuyukiGround.shader`); moved screen-space derivatives before `clip`/`discard` in `Wc3Mdx.shader` and `ParticleProjected.shader` (replacing 6× scalar pow with polynomial approximations); cut `ShinAura.shader` noise ALU (`2`-octave hash) and added a pure-enemy Chameleon fast path in `HeroTranslucent.shader`; specialized `LeiHengVfx.shader` and `LeiHengSlash.shader` modes via local multi-compile keywords.
  - **Zero-copy VFX & parallel/indexed WC3**: eliminated intermediate per-camera CPU vertex/record lists in `VfxPlayer.Collect.cs` (~15.4 MB RAM saved per camera) by locking `GraphicsBuffer.UsageFlags.LockBufferForWrite` once per frame and copying directly from worker fill slices; moved `MdxInstance.Fill` onto the worker pool and switched WC3 particle/ribbon quads to 4-vertex indexed draws (`Wc3DrawCommand.IsIndexedQuads`, −33.3% vertex work); parallelized per-child bounds updates on split multi-child roots; added a 15 s EndCap leak guard and suppressed post-stop emission (`ParticleSystem.cs`, `Emitters.cs`); prewarmed `VfxPlayer.CameraBatch.DecalBuffer`, `VfxLightPlayer`, `VfxSoundPlayer`, `UnityParticleModel.PrewarmSampler`, and deterministic `MdxDefinition.CollectMaterialKeys` material keys; pooled `VfxModelDrawer` instances cross-renderer by `UnityParticleModel` and capped cached WC3 hue-shifted property blocks.
  - **Hero Views, HUD/Lobby & Core hot paths**: routed `UnitViews.IsPointVisible` through `FogOfWarView.TrySampleSimPointVisible`; prewarmed procedural decals, `UnitViews.TeterivBeer.cs`, `UnitViews.VespaShin.cs`, `UnitViews.VespaComboFx.cs`, `UnitViews.LiShuwenGlasses.cs`, `UnitViews.LiShuwenGComboFx.cs`, `UnitViews.LeiHengVfxEngine.cs`, and `UnitViews.ShiroFx.cs` assets on hero spawn; cached `MasterLoadoutView.HandSearched` and translucent material sets, fixed sticky `UnitViews.LiShuwenE.cs` raycasts, and removed offscreen Shin body skinning; gated `DuelTopBar` updates in lobby/minimal HUD, cached allied Sentry Ward rings, eliminated per-frame style-thrash and allocations in `MatchMenu.Lobby.cs`/`MatchMenu.Draft.cs`/`MatchMenu.cs`, and dirty-checked `BlackMarketPanel` & `ShiroProjectionPanel`; added O(1) `Modifier.CachedTypeId`, zero-copy snapshot stream reads in `ClientPrediction` & `RemoteInterpolation`, O(N) backward history walk in `RemoteInterpolation`, deterministic snapshot-serialized A* waypoint caching in `SimulationOrders.cs` / `LiShuwenD.cs`, single-resolve `NavPathfinder.FindPathResolved`, and zero-alloc reverse loops across hot `Fbt.Core` paths. (Deferred asset/RAM recompression — BGM streaming, SDF kerning strip, WC3/HUD texture compression, and build-time Fuyuki mesh readability stripping — pending user approval.)
  - **Zenitsu `.vpcf.txt` trim (`shortcut:` preserve across `VfxImporter` runs)**: reduced `Assets/Art/Vfx/Resources/vfx/particles/main/heroes/zenitsu/zenitsu_shared/4261000_seal.vpcf.txt` from `10` to `4` staggered `4261000_seal_lightning` children (`61 → 25` systems, cross-alternating delays `0/0.5/0.25/0.75` s), disabled redundant `RenderDeferredLight` in `4261000_seal_lightning_e.vpcf.txt` and the 3-layer UV-distorted dynamic-uniform `RenderRopes` in `4261000_seal_lightning_d.vpcf.txt`; in `Assets/Art/Vfx/Resources/vfx/particles/main/heroes/zenitsu/zenitsu_f/zenitsu_strike.vpcf.txt`, disabled dead model-bound `zenitsu_strike_impact` (`targetUnitId: -1` everywhere, clearing `ParticleSystemDefinition.UsesControlPointModel`), 2 of 3 duplicate `zenitsu_strike_arc_a` copies, redundant `zenitsu_strike_light` (`16` point lights/bolt), and `zenitsu_strike_highlight`, and trimmed `zenitsu_strike_smoke.vpcf.txt` (`56 → 20` particles, emit rate `72 → 36`); in `zenitsu_lighting_strike_second.vpcf.txt` and `zenitsu_lighting_strike_glow.vpcf.txt`, disabled the 3-layer LIGHTEN uber-shader ropes and the duplicate second `kez_katana_impale_glow` child (`31 → 19` systems/bolt, `0` multi-layer uber ropes).
- 2026-12-06 — Contract, Dust of Appearance, Ward stock/pricing, `ItemId.BlackMarketGuard` rework, Master Len stealth, hero/Shirou tuning, and Dota-style Patch Notes + Codex NEW badges (`Items.cs`, `ItemModifiers.cs`, `Modifier.cs`, `Unit.cs`, `SimulationCombat.cs`, `BlackMarketState.cs`, `RoundState.cs`, `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `SimulationMatch.cs`, `MasterLen.cs`, `SimulationMasters.cs`, `MasterShiro.cs`, `MasterShiroBarrage.cs`, `LiShuwen.cs`, `LiShuwenW.cs`, `LiShuwenShadowF.cs`, `VespaF.cs`, `IkkiTalents.cs`, `ContractTargetPanel.cs`, `GameHud.cs`, `PlayerInput.cs`, `PatchNotesPanel.cs`, `CodexPanel.cs`, `CodexCatalog.cs`):
  - **Contract (`ItemId.Contract`, `"Контракт (НЕ СВО)"`)**: Purple-tier Black Market consumable (`6000` g, usable during Buy Phase via `ItemCatalog.UsableInBuyPhase` and `ItemTargetKind.EnemyHeroPicker` opening `ContractTargetPanel`). Queues `(caster, target)` in `RoundState` and activates paired `ContractModifier`s at the start of the next round: mutual fog-of-war visibility (`Modifier.RevealsParentThroughFogToTeam`), `2×` incoming damage from the partner's allies (`Modifier.IncomingDamageFactorFrom`), and `100%` lethal non-recursive mirror damage between the contracted pair in `Simulation.ApplyDamage`.
  - **Dust of Appearance (`ItemId.DustOfAppearance`) & Ward stock**: Base Shop consumable (`1000` g, stackable, buyable anywhere, `15` s CD, `1050` u AoE) applying `DustRevealModifier` (`10` s True Sight, `5` s vs upgraded Len). Raised ward prices to `2500` g (`ItemId.WardObserver`) and `1500` g (`ItemId.WardSentry`) with per-team match pools (`5` / `10` max, `+1` every `60` s, grace-sell restores stock, serialized on `RoundState`).
  - **Reworked `ItemId.BlackMarketGuard` & Shirou ban**: replaced the old trigger-delay stun guard with per-charm proc upgrades — `ItemId.TohsakaTokiomi` heals `25%` max HP + `+15%` MR for `10` s (`TohsakaGuardBuffModifier`), `ItemId.Kawarimi` grants `3.5` s uncancelable invisibility (`Modifier.GrantsUncancelableInvisibility`, `KawarimiStealthModifier`) + `+30%` MS & vision, and `ItemId.Bat` grants `5` s fog vision (`BatMarkModifier`), `0.35` s micro-stun, and a recast window after `1` s lockout (`BatRecastModifier`) bypassing cooldown. Excluded `ItemId.BlackMarketGuard` from `ShiroProjection` via `ItemCatalog.IsProjectionForbidden`.
  - **Master Len & Master Shirou**: lowered `LenPassiveModifier` MS cap (`1000 → 750`); upgraded Len (`Simulation.HasUpgradedLenStealth`) is hidden from Observer Wards and Capture Zone sight (`Simulation.HasTeamSight`), takes half Sentry Ward True Sight radius (`525` u), and half Dust duration (`5` s). Raised all `ShiroSwordBarrage` sword modes (`ShiroSwordOrbitModifier` + Stage 7 homing) to LVL `2`.
  - **Li Shuwen, Vespa & Ikki**: `LiShuwenShadowF` blind fixed at `2.5` s with `-100%` vision (`0` u); `LiShuwenQ` always LVL `2` (still LVL `1` under `LiShuwenTalents.LethalShadow`); `LiShuwenQ`/`LiShuwenR`/`LiShuwenT` base CDs `-15%` (`15.3`/`25.5`/`32.3` s); `LiShuwenW` flurry and `VespaF` flurry both abort cleanly on rapid target displacement (`Ability.OnUnitDisplaced`, teleport/blink tick change, fog loss, or leash); `IkkiTalents.CursedShura` debuffs `-5%` and all non-`IkkiFF` Ikki damage scales `+15%`.
  - **Dota-style Patch Notes & Codex `"НОВОЕ"` badges**: added `v0.6.3` and framed hero/master/ability/item icons across `PatchNotesPanel` (`66` verified textures), plus automatic `"НОВОЕ"` badges in `CodexPanel` driven from the latest patch version.
  - **Follow-up UX, audio & balance adjustments (`GameHud.cs`, `SettingsMenu.cs`, `HeroPanel.Economy.cs`, `HeroPanel.ItemMenu.cs`, `ZenitsuE.cs`, `ZenitsuR.cs`, `LiShuwenD.cs`, `Assets/Art/Audio/Resources/Audio/Ikki`)**: hid F10 sandbox drawer (`MatchMenu`) outside solo preview (`GameNet.CanPreview`) and moved Leave Match (`settings-leave-match`) into `SettingsMenu`; kept stash hidden when empty and revealed it on item drag in Base Shop alongside `"В тайник"` / `"В инвентарь"` RMB menu actions so items can be placed into an empty stash; replaced all 17 Ikki audio clips with the new `.mp3` assets (removing 5 superseded `.wav` files); accelerated `ZenitsuE` staging `+30%` from original (`2.31` s cast, `AirDuration = 1.35 / 1.3`, dash speed kept) and `ZenitsuR` staging `+25%` (`4.8` s cast, `2.4` s knockup threshold, `CircleDelay 0.24`, `CircleStep 0.08`, `WindupDuration 0.48`, `FlightDuration 1.6`, `RiseDuration 0.656`, `AirDuration 1.68`); tuned Li Shuwen Destruction (`LiShuwenD.Red1ShredMaxStacks` `100 → 50`, `-1%` MS & turn rate per stack, `LiShuwenD.DestructionLossPer100DamageTaken` `2.5 → 1.25`, `LiShuwenD.DestructionGainPer100Damage` `3.125 → 3.75`).
  - **Contract, Dust VFX, Ikki R-E point-blank, Ward attack speed & Audio filter fix (`Items.cs`, `SimulationItems.cs`, `SimulationCombat.cs`, `Unit.cs`, `Simulation.cs`, `SimulationState.Units.cs`, `IkkiBook.cs`, `ZenitsuT.cs`, `UnitViews.cs`, `UnitViews.StatusFx.cs`, `UnitViews.Events.cs`, `UnitViews.Ikki.cs`, `UnitViews.VespaVoice.cs`, `UnitViews.LeiHengAudio.cs`, `UnitViews.Items.cs`, `AbilityVisuals.Ikki.cs`, `FogOfWarView.cs`, `ContractTargetPanel.cs`)**: kept `ItemId.Contract` a 1-charge consumable that disappears on use while persisting its `180` s cooldown (`ItemCatalog.ContractCooldown`) on `Unit` across snapshots so re-acquired copies inherit remaining cooldown, raised mirror damage to `150%` (`ItemCatalog.ContractMirrorDamagePercent`), wired `Assets/Art/Audio/Resources/Audio/Items/contract.ogg`, and tightened `FogOfWarView` `modRevealed` visual circle (`360 → 140` u) so Contract only clears fog on the hero silhouette without illuminating surroundings; replaced `ItemId.DustOfAppearance`'s smoke placeholder with expanding `1050` u True Sight ground-decal waves + magic chime; set `Simulation.WardAttackInterval` equal to `Simulation.HeroAttackInterval` (`1.5` s); made point-blank `IkkiBookDash` E face the target, grant `IkkiTalents.BookMastery` invisibility, and moved `"YH-R-Q"` onto `AbilityVisual.ExecuteSound`; allowed close `ZenitsuT` to strike across thin terrain obstacles within range; eliminated Unity 6 `"Only custom filters can be played"` warnings by pre-creating a dedicated voice `AudioSource` on inactive `"Audio"` before attaching `AudioLowPassFilter` and guarding pause/unpause on `clip != null`.
  - **Balance & UX polish (Ikki Shura drain, Li Shuwen Destruction/Harmony/Q/R/T/F, Zenitsu W/D, Shirou Round 1 Projection, Ward `!` alert, unified `v0.6.1` patch notes)** (`IkkiTalents.cs`, `zenitsu_abilities.kv.txt`, `ZenitsuTalents.cs`, `li_shuwen_abilities.kv.txt`, `LiShuwenD.cs`, `LiShuwenTalents.cs`, `LiShuwenF.cs`, `LiShuwenShadowF.cs`, `LiShuwenR.cs`, `LiShuwenT.cs`, `MasterShiro.cs`, `SimulationItems.Deployables.cs`, `Modifier.cs`, `UnitViews.cs`, `UnitViews.Events.cs`, `UnitBars.cs`, `GameHud.uss`, `UnitViews.LiShuwen.cs`, `UnitViews.LiShuwenCombo.cs`, `PatchNotesPanel.cs`): restored `IkkiTalents.CursedShura` drain to baseline (`1%` HP/s, `-0.5` stats/s, `-0.2%` dash/s, `+0.05` s cast per `10` s) with `-3` MS/s; cut Zenitsu W `damage_per_jump` (`0.6375 → 0.35`, `ZenitsuTalents.ZigzagDamagePerJumpBonus` `0.255 → 0.15`) and D `finisher_damage_multiplier` (`2.25 → 1.5`, `ZenitsuTalents.FinisherDamageBonus` `0.6 → 0.5`); changed `LiShuwenD` Destruction dash to arm on skill hit (`LiShuwenShadowF` still arms on cast), sped up `LiShuwenShadowF` `+30%` (`1560 → 2028`) and range `+100` (`850 → 950`), added ally-only growing Q charge-range ground corridor in `UnitViews.LiShuwenCombo.cs`, disabled shred-stack knockback scaling under `LiShuwenTalents.LethalShadow`, lowered Destruction stats (`0.3 → 0.2`/pt, `20` at `100`), made `LiShuwenT` accept both unit targets and point casts (`Ability.AllowsPointTarget`), shortened `LiShuwenR.VisionReductionDuration` (`3 → 2` s), added `+50` Harmony restore on `LiShuwenF` counter proc (`LiShuwenF.ProcHarmonyRestore`), raised Harmony gain `+25%` (`10 → 12.5`/s), Meditation heal `+35%` (`50 → 67.5` HP/s), and added `+50` MS during Harmony stealth (`LiShuwenD.HarmonyStealthMoveSpeedBonus`); unlocked `ShiroProjection` and `+1` free projection/round from Stage `1` (Round `1`); added `CombatCalloutKind.WardDestroyed` (`!`) overhead alert on ward kill/expiry; consolidated iterative `v0.6.1–v0.6.3` notes into a single accurate `v0.6.1` entry in `PatchNotesPanel`.
- 2026-12-07 — Revert `VfxPlayer` streaming buffers from `GraphicsBuffer.UsageFlags.LockBufferForWrite` back to Unity-managed `GraphicsBuffer.SetData` & fix post-optimization audit issues (`VfxPlayer.cs`, `VfxPlayer.Collect.cs`, `VfxPlayer.Wc3.cs`, `VfxPlayer.Projected.cs`, `VfxPlayer.Workers.cs`, `VfxRenderFeature.cs`, `SimulationMasters.cs`, `FogOfWarView.cs`, `UnitViews.cs`, `UnitViews.Events.cs`, `UnitViews.Shiro.cs`, `UnitViews.LeiHengVfxEngine.cs`, `UnitViews.Zenitsu.cs`, `ParticleSystem.cs`, `ParticleSystemDefinition.cs`, `PreEmissionOperators.cs`, `RenderTrails.cs`):
  - **VFX streaming buffers (`GraphicsBuffer.SetData`)**: single-buffered `GraphicsBuffer.UsageFlags.LockBufferForWrite` caused a Direct3D 12 CPU-GPU overwrite race on Master W (`huifuhudun_shousun.mdx` `textures/white` reading next-frame `textures/flare` / `funengfuhuo.mdx` `textures/shockwave10` vertices as flashing solid blue squares). Restored Unity-managed `GraphicsBuffer.SetData` across all 5 streaming buffers (`VfxPlayer.CameraBatch.CardBuffer`, `VfxPlayer.CameraBatch.TrailBuffer`, `VfxPlayer.CameraBatch.RopeBuffer`, `VfxPlayer.CameraBatch.Wc3Buffer`, `VfxPlayer.CameraBatch.DecalBuffer`) for backend-independent GPU sync while keeping per-pass global buffer binding (`VfxPlayer.BindGlobals` / `VfxRenderFeature`), 4-frame deferred buffer retirement on resize/camera teardown, parallel `MdxInstance.Fill`, and 4-vertex indexed WC3 quads.
  - **Post-optimization regression fixes**: called `Simulation.RefreshCachedFlags` in `SimulationMasters.cs` (`Simulation.SetMasterLoadout`) so switching to `MasterRin.cs` updates height-ability caching on host/server; separated allied-only `teamSightMask` from enemy-reveal circles and gated `FogOfWarView.TrySampleSimPointVisible` on matching team & round so Contract/BatMark/self-reveal circles never expose enemy projectiles/VFX through fog; marked `StopAfterCPDuration` as lifecycle-writing, disqualified `ParticleSystemDefinition.SkipEmission` when enabled EndCap children exist, guarded `ParticleSystem.NeedsBonePoseNow` for auto-restart/auto-EndCap trees, and guarded `RenderTrails.Simulate` skip on literal head/tail colors.
- 2026-12-07 — Round timeout zone-lead tiebreaker, capture-zone overtime, smooth overtime shrink, ground-combo zone presence & defeat-confirm clock pause (`Ability.cs`, `ZenitsuCombo.cs`, `RoundState.cs`, `SimulationMatch.cs`, `SimulationCombat.cs`, `ScoreboardPanel.cs`, `GameHud.cs`, `GameHud.Overlays.cs`, `MatchEconomyTests.cs`): paused `RoundState.Remaining` while `RoundState.DefeatRemaining0 >= 0` or `RoundState.DefeatRemaining1 >= 0` so killing the last enemy in the final 7 seconds lets the defeat-confirmation window finish (`RoundEndReason.Elimination` or `RoundEndReason.MutualWipeDraw`) instead of prematurely ending as `RoundEndReason.TimeoutDraw`; replaced the blanket `!Unit.IsComboProtected` capture-zone exclusion with `(Unit.IsComboProtected && Simulation.UnitHeight > RoundState.ZoneMaxHeight)` (`500` u) plus the narrow `ICaptureZoneExcludedAbility` role interface (`ZenitsuCombo.Hidden`), so ground combos (`LiShuwenCombo`, `VespaCombo`, `LeiHengCombo`) and regular non-combo launches (`ZenitsuE` `600` u, `ZenitsuR` `1000` u) still hold/contest the zone while sky-flying combos (`ZenitsuCombo`) do not; when `RoundState.Remaining` reaches `0` while either contested or held by the non-leading team, entered serialized KOTH capture-zone overtime (`RoundState.OvertimeActive`, `RoundState.OvertimeElapsed`, `RoundState.OvertimeGraceRemaining` `1.5` s return-to-zone wick via `RoundState.OvertimeGraceDuration` refilling when contest/trailing hold resumes, `+5%` damage per full second via `RoundState.OvertimeDamageRampPerSecond` / `RoundState.OvertimeDamageMultiplier` applied in `Simulation.ApplyDamage` and `Simulation.EstimateHitDamage` excluding Contract mirror re-entry, continuous zone shrink after `RoundState.OvertimeShrinkDelay` (`10` s) at `RoundState.OvertimeShrinkRatePerSecond` (`5%`/s) down to `-75%` via `RoundState.OvertimeMaxShrinkFraction` / `RoundState.OvertimeZoneScale` / `RoundState.ZoneRadius` with frame-smoothed rendering in `GameHud.Overlays.cs`, shown in `GameHud` as `"ОВЕРТАЙМ"` + `+0:XX` clock + `"ОВЕРТАЙМ · [X.X с ·] УРОН +X%"`); once the wick expires (or on uncontested leader/empty timeout), award victory to the surviving team if the other was wiped, else to the team with strictly higher capture zone progress (`RoundState.ZoneProgress0` vs `RoundState.ZoneProgress1`, `RoundEndReason.TimeoutZone` = `6`, HUD banner `"ПРЕИМУЩЕСТВО В ЗОНЕ"`), and draw (`RoundEndReason.TimeoutDraw`) only on equal progress.
- 2026-12-07 — Draft & top-HUD 3v3+ visibility fix (`MatchMenu.Draft.cs`, `GameHud.uss`, `HudStyleEngine.cs`): moved Draft utility buttons (`СПРАВОЧНИК` / `НАСТРОЙКИ` / `ПОКИНУТЬ`) into a dedicated right-aligned `.draft-utility-row` above `.draft-versus-header` so Blue and Red draft wings share full width symmetrically (`~546` px per slot container instead of Red being squeezed to `~202` px), and switched `.draft-roster-card` from rigid `min-width: 152px` to flexible `flex: 1 1 0; min-width: 84px; max-width: 196px; overflow: hidden` so 3v3–5v5 rosters never clip off the 3rd+ player; added `flex-shrink: 0` on `.top-card` / `.team-info` / `.team-score` / `.clock-box` and aligned `DuelHeaderChrome` central shield to `clock-box` center for uneven teams.
- 2026-12-07 — Fix `ZenitsuCombo` (`G-Q`) & `ZenitsuE` getting trapped on disconnected NavGrid components (`ZenitsuCombo.cs`, `ZenitsuE.cs`, `ZenitsuComboTests.cs`, `MapNavigationTests.Fuyuki.cs`): `ZenitsuCombo` previously used raw `DashTerrainMode.PassThrough` (leaving `Simulation.EndDash` to snap out-of-bounds `ZenitsuCombo.RouteEnd` onto any nearby component via unconstrained `Simulation.SettleUnit`) and resolved `arenaCenter`/`ZenitsuCombo.End` via `MapNavGrid.NearestFree` without `requiredComponent`, trapping Zenitsu on isolated Fuyuki rooftops/courtyards inside `MapNavGrid.ZoneArena`. Switched `ZenitsuComboDash` to `DashTerrainMode.PassThroughAndSettle`, preserved `ZenitsuCombo.LaunchOrigin`'s `(zone, component)` via `MapNavGrid.ResolveZoneAndComponent` on `DashState.StartZone`/`DashState.StartComponent`, hover `arenaCenter`, `ZenitsuCombo.FinishDash`, and `ZenitsuCombo.End`, added lost-dash recovery in `ThunderComboStage.Dash`, cleared `Unit.Knockback` on `ZenitsuCombo.Execute`/blink, and passed `(dash.StartZone, dash.StartComponent)` when settling an interrupted `ZenitsuE` dragged target.
- 2026-12-07 — Li Shuwen E (`LiShuwenTalents.TwinBarge`) & T first-jab fixes (`LiShuwenE.cs`, `LiShuwenTalents.cs`, `LiShuwenT.cs`, `UnitViews.LiShuwenE.cs`, `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.LiShuwen.cs`, `PatchNotesPanel.cs`): extended `LiShuwenE` clone corridor detection to full hit-ellipse reach (`baseReach + entry`, matching `Simulation.ContactDistance`), uncapped clone mirror span (`2 * along`), allowed the shadow clone to spawn and dash straight through obstacles (no wall-clip wait behind enemies), added serialized `LiShuwenE.CloneDelay` / `LiShuwenE.CloneSpeed` arrival sync (with `Unit.DashSpeedMultiplier`) + `interpT`/MoveTowards smoothing in `UnitViews.LiShuwenE.cs` (eliminating impact snap), and forced backstab (`forceBackstab: true`) on simultaneous/sandwich `LiShuwenTalents.TwinBarge` collisions regardless of victim facing; restricted `LiShuwenT`'s first-jab `0.3` s stun to point-blank (`<= 150` u, matching `LiShuwenT.DestructionJabRange`) so distant cone enemies only take the burst shockwave. Kept `LiShuwenW.OnUnitDisplaced` aborting talented W on any external target displacement (including knockbacks).
- 2026-12-06 — New hero Metal Bat & v2 rework (`Loadouts.MetalBat`, `MetalBatD.cs`, `MetalBatQ.cs`, `MetalBatW.cs`, `MetalBatE.cs`, `MetalBatF.cs`, `MetalBatR.cs`, `MetalBatCombo.cs`, `MetalBatModifiers.cs`, `MetalBatTalents.cs`, `MapProp.cs`, `SimulationProps.cs`, `FuyukiNavBaker.Props.cs`, `MapPropViews.cs`, `MapPropViews.Meshes.cs`, `MapPropViews.Indicators.cs`, `UnitViews.MetalBat.cs`, `AbilityVisuals.MetalBat.cs`, `HudModifiers.MetalBat.cs`, `TalentVisuals.MetalBat.cs`, `MetalBatTests.cs`):
  - **Model & binary-edited silver-steel VFX**: converted WC3 `metal_bat.fbx` (`metal_bat.fbtmodel.json`, `Hero_Tex_Metal_Bat.png`) at `2.00` m facing `+Z` with `15` legacy clips, seamless `0.000` m loop seams on `stand`/`walk`/`spin`/`stand_channel`/`spell_channel`, live silver `VfxPlayer.BladeRibbon` (`Bone_bat root` → `Bone_bat e`), and binary-edited `10` WC3 `.mdx` effects in `Assets/Art/VfxWc3/Resources/wc3/war3mapimported/` (rescaled/reoriented/de-cluttered to exact gameplay radii: `290` u Q left/right arcs, `380` u F tornado with samurai figures stripped, `620` u R fissure + `330` u rock crater, cold silver-steel palette, `0` missing textures; audio deferred per user request).
  - **Kit v2 & knockback fix**: fixed `Simulation.StepKnockback` backward collision stall (added `Vector2.Dot(toTarget, moveDelta) > 0` check for units and props) + Q point-blank grace and `0.28` s hitstun; reworked `MetalBatD` to pure passive with frontal `0.12×` projectile slow (`Ability.ModifyProjectileSpeedScale`), `MetalBatW` to airborne `1.0` s LVL 1 shield props (`Simulation.SpawnAirborneProp` + airborne projectile/dash/melee shield interception in `SimulationProps.cs`), stripped E recast and deferred T (`-1` slot), widened `MetalBatF` to `380` u (projectiles only, no prop kicking), and expanded `MetalBatR` to `620` u popping `3` airborne shield objects.
  - **Persistent Fuyuki street props, non-blocking clutter & clean indicators**: replaced the 64-prop bitmask with `Simulation.DynamicProps` (`DynamicMapProp`, `MapNavGrid.MaxProps = 512`), baked `431` Fuyuki props (`13` cars, `15` vending machines, `97` lamps/lanterns/signs, `212` arena trees, `28` benches, plus `66` non-blocking trash bins, bottles, crates, hydrants, and cones extracted post-nav so they never block movement), fixed `MapPropViews` to preserve all `4` `Vector4` UV channels (eliminating `_VERTEX_PALETTE` car yellow glow), added lazy `ArenaTrees_c*__opt` chunk unlocking, kept landed props permanently on the street (`DynamicPropState.Resting`), and added proximity silver-chrome rim highlights (`HoverOutlineRenderFeature.StatusDrawEntry` with submesh-limited trunk highlights for trees) + ground target rings & launch chevrons driven generically via `Ability.InteractivePropReach`. (Rejected: mutating `CityDress.prefab` / `ArenaBase.prefab`, leaving broken props invisible, or adding yellow emissive highlights.)
- 2026-12-06 — Metal Bat v3 combat polish, road manholes, prop shatter/cap rules, semicircular Q slash & 14-node talent tree rework (`MapNavGrid.cs`, `FuyukiNavBaker.Grid.cs`, `MapProp.cs`, `SimulationProps.cs`, `Modifier.cs`, `SimulationCombat.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `Dash.cs`, `MetalBatD.cs`, `MetalBatQ.cs`, `MetalBatW.cs`, `MetalBatE.cs`, `MetalBatF.cs`, `MetalBatR.cs`, `MetalBatT.cs`, `MetalBatTalents.cs`, `MetalBatModifiers.cs`, `MapPropViews.Meshes.cs`, `MapPropViews.Indicators.cs`, `UnitViews.MetalBat.cs`, `AbilityVisuals.MetalBat.cs`, `TalentVisuals.MetalBat.cs`, `HudModifiers.MetalBat.cs`, `MetalBatTests.cs`):
  - **Wall-edge prop launch fix & strict aim-arc indicators**: static props anchored on fence plinths or wall corners (blocked nav cells) previously stopped on tick 1 when launched with `ProjectileParams.StopOnTerrain`; fixed via `MetalBatD` curb-exit origin nudging + `SimulationProjectile.cs` initial-cell curb-exit grace (`< 96` u), raised point-blank grace to `+52` u (`MetalBatD.PointBlankPropGraceExtra`), and restricted bright 3D chrome rims/chevrons in `MapPropViews.Indicators.cs` strictly to props inside Q's live aim arc.
  - **Prop launch caps, shatter-on-hit vs persistent cars, and Fuyuki road manholes**: enforced per-skill prop caps (`Q <= 1`, `E <= 2` across the full dash, `R <= 3`); kept `MapPropKind.Car` permanently `DynamicPropState.Resting` after every flight while shattering all smaller props on enemy hit (`Simulation.BreakMapProp` → removed if temporary, `DynamicPropState.Broken` until round reset if static) and keeping them on miss/wall; stamped `MapNavGrid.NavRoad` (`5222` asphalt/bridge cells in `fuyuki.nav.bytes`) so `MetalBatW` and `MetalBatR` pop procedural 3D cast-iron sewer covers (`MapPropKind.Manhole`) on roads.
  - **Horizontal Q swing, custom semicircular chrome VFX, F instant cutoff & targeted-skill pierce**: replaced vertical Q chop with horizontal `spell_swim_one` → `spell_swim_two` baseball swing and custom 3-geoset animated `195°` semicircular liquid-chrome MDX (`war3mapimported/metal_bat_q_swing.mdx`, `war3mapimported/metal_bat_q_swing_r.mdx` matching `290` u reach); slowed base cast cadence (`Q 0.28`, `W 0.20`, `E 0.24`, `F 0.26`, `R 0.46`, `G 0.72` s) scaled faster by Fighting Spirit (`+30%` anim/cast speed, `+95` MS, `+15%` damage, **zero bonus Combat Level**); added `DefenseModifier.BypassedByUnitTarget` + tracking-projectile skip so `MetalBatF` grants LVL 2 defense pierced by unit-targeted skills, stuns `0.65` s on its final tick, and cuts off tornado VFX instantaneously (`destroyOnEnd: true`).
  - **14-node talent tree rework (zero White CDR) & two Red active T ultimates**: redesigned all `8` White nodes as tactile brawler mechanics (`MetalBatTalents.HeavyAlloy`, `MetalBatTalents.TemperedBat`, `MetalBatTalents.CurbRicochet`, `MetalBatTalents.UrbanArsenal`, `MetalBatTalents.RecklessCharge`, `MetalBatTalents.StreetTough`, `MetalBatTalents.PitchKing`, `MetalBatTalents.SpiritGrip`), `4` Yellow nodes (`MetalBatTalents.Baseball` Q reset on W/R prop, `MetalBatTalents.HeavyBall` active unit-target D uppercut + sweeping bowling `KnockbackState.SweepEnemies`, `MetalBatTalents.HurricaneTornado`, `MetalBatTalents.ProAthlete` click-point launch aiming), and `2` mutually exclusive Red capstones (`MetalBatTalents.UnbrokenSpirit` Undying `20→40`/s drain + forced `10` s `Simulation.ForceKill` + `<50%→49%` round-capped heal + `MetalBatTUnbroken` «НЕ УПАЛ» behind-the-back slam with 4-way crimson arterial blood on kill; `MetalBatTalents.Technicality` `360°` D slow + extra batted LVL + `MetalBatTCatch` «ЛОВЛЮ!» object slam / 2-stage hero reverse-bat & slam). (Rejected: adding CDR to White talents, allowing Undying to survive past `10` s or `0` Spirit, or keeping 360° ring VFX on Q.)
- 2026-12-06 — Metal Bat Red 1 T true counter slam, 150 Spirit cap, live heal-reserve HUD & shattered-ground VFX (`MetalBatT.cs`, `MetalBatD.cs`, `MetalBatTalents.cs`, `metal_bat_abilities.kv.txt`, `HudModifiers.MetalBat.cs`, `TalentVisuals.MetalBat.cs`, `AbilityVisuals.MetalBat.cs`, `UnitViews.MetalBat.cs`, `HeroVisuals.cs`, `MetalBatTests.cs`, `metal_bat_ground_shatter.mdx.bytes`):
  - **Counter T «НЕ УПАЛ» (`MetalBatTUnbroken`, `MetalBatUnbrokenStage`)**: converted from unit-target blink into an instant no-target `1.0` s counter stance (gated to Undying or `<50%` HP); enemy damage during `MetalBatUnbrokenStage.Stance` is negated via `Ability.TryInterceptDamage`, grants `+15` clutch Spirit, teleports behind the attacker, and runs a slow `0.58` s charge (`MetalBatUnbrokenStage.Windup`) with 360° LVL 3 `DefenseModifier`, dispellable-stun immunity (`Ability.IgnoresStunDuringActive`), and knockback immunity (`Ability.BlocksTargetKnockback`) before landing a `310` u crater slam (`3.0×..7.5× STR`, `1.05` s stun, `320` u bowling knockback, LVL 3). Removed `AbilityVisual.MetalBatOverheadSlamMdx` from T so no giant floating vertical slash renders.
  - **150 Spirit cap & transparent round heal reserve**: `MetalBatTalents.UnbrokenSpirit` raises `MetalBatD.MaxSpirit` from `100` to `150` (`MetalBatTalents.UnbrokenSpiritMaxSpirit`); added a live `metal-bat-unbroken-heal` buff in `HudModifiers.MetalBat.cs` showing exact `MetalBatD.UnbrokenRoundHealRemaining` HP, `rem / cap` bar, and the exact round-cap formula (`25% MaxHP + 0.10% MaxHP` per 1 Spirit gained this round) across buff, D, and Red 1 talent tooltips.
  - **Bespoke shattered-ground MDX (`metal_bat_ground_shatter.mdx.bytes`)**: authored a grounded 4-geoset crater (`ground_shatter_cracks.png` Blend fissures + `ground_shatter_veins.png` AddAlpha kinetic silver veins + 12 3D uplifted fractured asphalt slabs + `ground_shatter_ring.png` shockwave ring, `2.4` s lifetime, zero vertical slash) wired onto `MetalBatTUnbroken` slam, `MetalBatR`, `MetalBatTCatch` slam, `MetalBatCombo` finisher, and `MetalBatD` wall-slams. (Rejected: keeping T as a unit-target spell or reusing brown earthy Heracles craters on Fuyuki asphalt.)
  - **Honest prop-projectile hitboxes & 1:1 ground wake (`MetalBatD.cs`, `MapProp.cs`, `MapPropViews.cs`, `MapPropViews.Meshes.cs`, `MapPropViews.Indicators.cs`)**: raised launched street-prop radii from cramped `56–108` u to physical-mass / roster-aligned `82–145` u (`Cone 82`, `Hydrant 86`, `TrashBin 88`, `Tire 88`, `Crate 90`, `Manhole 92`, `StreetLamp 94`, `VendingMachine 104`, `Bench 108`, `Tree 125`, `Car 145`; `>= 92` u for batted W/R airborne shots), bumped small procedural prop meshes by `1.20×–1.24×`, lowered flying prop altitude from `1.3–2.7` m down to chest-height line drives (`0.55–1.05` m) to kill isometric parallax error, and added a live 1:1 ground shadow + directional silver/red bow-shock ring (`Diameter = 2 × ProjectileParams.Radius`) directly beneath every flying prop.
  - **Frame-exact animation feel (`MetalBatD.HasObjectOrBallInArc`, `UnitViews.MetalBat.cs`, `AbilityVisuals.MetalBat.cs`)**: measured exact `Bone_bat e` 3D bat-tip trajectories and matched every Metal Bat cast windup & release snap with zero `AbilityVisual.Tail` clobbering — W & D Heavy Ball crouch into `spell_two` (`0.000→0.024` s) and snap through its `0.025→0.08` s skyward flick right on toss; Q inspects `MetalBatD.HasObjectOrBallInArc` to coil `spell_slam` (`0.08→0.370` s → `0.375` s home-run crack) when batting an object/projectile/Heavy Ball vs `spell_three` (`0.18→0.595` s → `0.600` s rib-smash) vs heroes; Red 1 T «НЕ УПАЛ» and R use `attack_slam` (`0.025→0.075` s braced delinquent counter stance, `0.075→0.148` s slow knee-lift overhead raise, `0.150` s ferocious `62` m/s down-slam into the `0.20..0.40` s crater impact hold).
  - **Context-placed urban clutter gated to prop-batting heroes (`MapProp.cs`, `SimulationProps.cs`, `FuyukiNavBaker.Props.cs`, `MapPropViews.cs`, `MapPropViews.Meshes.cs`)**: replaced oversized bottles with 3D watertight matte-rubber car tires (`MapPropKind.Tire`, `88` u projectile, rolling upright in flight / flat on ground), rewrote `FuyukiNavBaker.Props.cs` clutter placement with per-kind caps (`44` total contextual props on Fuyuki: `12` tires, `11` bins, `8` hydrants, `7` cones, `6` crates; `403` total baked props, `0` on roads) anchored strictly to real urban context (tires & cones beside parked cars/road curbs, trash bins beside benches/vending machines, hydrants on non-park curbs, crates tucked tightly against non-park building walls; zero mid-road or open-field clutter), and gated all procedural clutter (`MapPropDef.IsProceduralClutterKind`) behind `Simulation.HasInteractivePropBatter` so maps stay clean whenever no prop-batting hero is in the match.
  - **Red 1 T counter anti-bypass & visceral 3-variant ground shatter + 3D prop shard explosions (`MetalBatT.cs`, `ZenitsuF.cs`, `ZenitsuR.cs`, `ZenitsuT.cs`, `MapPropViews.Debris.cs`, `MapPropViews.cs`, `UnitViews.MetalBat.cs`, `AbilityVisuals.MetalBat.cs`, `HeroVisuals.cs`, `MetalBatTests.cs`)**:
    - `MetalBatTUnbroken.TryInterceptDamage` now immediately terminates the attacker's active dash (`Simulation.EndDash` with `DashEnd.Interrupted`), cancels ongoing casts, clears movement/buffered orders, and applies a `MetalBatTUnbroken.ChargeDuration + 0.08` s (`0.66` s) direct counter-stagger `StunModifier` (matching `LiShuwenF`) before teleporting behind the attacker's back; `MetalBatTUnbroken.StepPostTurn` tracks `MetalBatTUnbroken.StrikeDir` through `85%` of `MetalBatTUnbroken.ChargeDuration`, the slam hits `MetalBatTUnbroken.TargetId` as direct, and `ZenitsuF`/`ZenitsuR`/`ZenitsuT` now guard `Ability.OnDashHit` with `Simulation.WasHitCountered` so high-speed Zenitsu dashes can no longer zip past the counter or apply phantom marks/NREs (genuine high-commitment counterplay via strong dispel + Blink/invulnerability, LVL 3+ defense, or an ally's undispellable stun on Metal Bat remains intact).
    - Replaced the single flat crater with three bespoke MDX effects carrying PRE2 flying rock, soil/gravel, billowing dust, and razor TAIL kinetic spark emitters: upgraded `AbilityVisual.MetalBatGroundShatterMdx` (Catch/WallSlam), directional `620` u `AbilityVisual.MetalBatRFissureMdx` (linear trench + staggered flanking wedges + far Mach blast dome for R), and cataclysmic `AbilityVisual.MetalBatTCataclysmMdx` (crimson-veined abyss + 22 double-ring monoliths + One-Punch-Man Mach dome + crimson-white sparks for Red 1 T & G, paired with escalating windup camera rumble and imploding ground pressure rings).
    - Added pooled zero-GC URP Lit 3D bouncing debris (`MapPropViews.Debris.cs`, `128` pieces): real shadow-casting earth/asphalt/granite boulder eruptions on T/R/G/Catch/WallSlam plus per-`MapPropKind` 3D shattering shard explosions whenever launched street props hit an enemy and break (cedar planks for Crate/Bench, bent steel/chrome for TrashBin/VendingMachine, bouncy rubber chunks for Tire, crimson cast-iron + pressurized aqua water spray for Hydrant, orange wedges for Cone, cast-iron wedges for Manhole, pole + glass for StreetLamp, bark + cherry foliage for Tree, and crash trim debris for persistent Cars).
- 2026-12-06 — Metal Bat Japanese voice pack (dual Normal / Low-HP sets), combat SFX & G combo OST (`UnitViews.MetalBatAudio.cs`, `UnitViews.MetalBat.cs`, `UnitViews.FxHelpers.cs`, `UnitViews.LeiHeng.cs`, `UnitViews.StatusFx.cs`, `UnitViews.cs`, `MetalBatF.cs`, `MetalBatQ.cs`, `metal_bat_G_ost.mp3`):
  - Curated & loudness-mastered (`ffmpeg` `acompressor` + `alimiter` + low-punch/metal-presence EQ matching `YH-hit.wav` / `zenitsu_q.mp3`: voices to `-10..-12` dB mean / `-0.4` dB peak with leading silence trimmed, `32` combat SFX to `-8..-11.6` dB mean including resonant steel-bat pang/smash/subbass layers, `metal_bat_G_ost.mp3` `-9.0` dB mean with `0.55` s tail fade) `43` Japanese Wataru Hatano voice clips, `32` combat SFX, and the `23.2` s Fighting Spirit surge rock track under `Assets/Art/Audio/Resources/Audio/MetalBat/`.
  - Implemented `UnitViews.MetalBatAudio.cs` following `UnitViews.LeiHengAudio.cs` (priority-gated 3D `AudioSource` on child `"Audio"` for bullet-time `AudioLowPassFilter`, unmuffled 2D combo voice/SFX/music for participants with `GameAudioManager.SuppressMatchMusic` ducking and `0.45` s fade-out, instant-cutoff 3D `MetalBatF` tornado spin loop, and shared basic-attack hit detection hoisted into `UnitViews.FxHelpers.cs`); added explicit hit-confirmation cues (`MetalBatF.CueSpinTickHit`, `MetalBatF.CueSpinFinisherHit`, `MetalBatQ.CueSwingHit`) so Tornado spin ticks and Q swings play heavy layered steel-bat crunch + clang impacts on enemy contact vs air slashes on whiff.
  - Split all skill/attack/deflect/death pools into **Normal (`>=50%` HP)** vs **Low-HP / Undying (`<50%` HP or `MetalBatUndyingModifier`)** sets via `MetalBatTUnbroken.IsLowHpConditionMet`, adding cooldown-gated Spirit Pumped-Up surge & `<50%` HP threshold callouts plus dedicated `MetalBatTUnbroken` stance / counter-proc / arterial-kill audio cues. (Rejected: peak-only normalization leaving `-18` dB voices/SFX buried below Ikki/Zenitsu loudness, and duplicating basic-attack hit detection across heroes.)
- 2026-12-06 — Metal Bat progressive Fighting Spirit reddening & Red 1 Blood-Red Battle Demon aura (`Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `Assets/Fbt/View/Vfx/MetalBatDemonAura.shader`, `Assets/Fbt/View/Resources/Vfx/MetalBatDemonAuraRef.mat`, `UnitViews.MetalBatDemonAura.cs`, `UnitViews.MetalBat.cs`, `UnitViews.StatusFx.cs`, `MapPropViews.cs`, `AbilityVisuals.MetalBat.cs`, `TalentVisuals.MetalBat.cs`):
  - **Progressive Fighting Spirit tinting (base Metal Bat, zero Core changes)**: preserved HDR RGB multipliers (`> 1.0`) in `Assets/Fbt/View/Vfx/Wc3Mdx.shader` (`min(rgb, 1)` gamma-to-linear × `max(rgb, 1)`) so all silver-chrome Metal Bat MDX effects, live `VfxPlayer.BladeRibbon`, dash/spin/blink afterimages, timed AoE ring flashes, Batter's Eye ground arc, and flying/launched street-prop trails & bursts smoothly shift from cold steel (`0` Spirit) → fiery scarlet (`50–100`) → blazing HDR crimson (`100–150` / `MetalBatUndyingModifier`), while keeping `AbilityVisual.MetalBatBloodBurstMdx` / `AbilityVisual.VespaBleedMdx` untinted and preserving dark asphalt slabs on `AbilityVisual.MetalBatGroundShatterMdx`.
  - **Blood-Red Battle Demon aura gated on Red 1 (`MetalBatTalents.UnbrokenSpirit`)**: added dedicated URP shader `Assets/Fbt/View/Vfx/MetalBatDemonAura.shader` (with `Assets/Fbt/View/Resources/Vfx/MetalBatDemonAuraRef.mat` so builds keep the shader) and 5-layer `UnitViews.MetalBatDemonAura.cs` rig (cloned live skinned `mesh_body` & `mesh_bat` shells using seamless position-only radial extrusion to prevent FBX UV-seam tearing, dark obsidian-blood + expanding crimson ground pressure vortex, 6 spiraling rising tendrils, 4 local/custom-space particle layers using alpha-blended obsidian-blood & HDR crimson flames so daylight ACES never washes red to salmon-pink, `Head Ref`-anchored facing-faded anime demon eyes, and a subtle grounded red point light) ramping automatically at `<= 50%` HP with `>= 20` Spirit and surging into overdrive during `MetalBatUndyingModifier` or `MetalBatTUnbroken` charge (`MetalBatUnbrokenStage.Windup`). (Rejected: tying the demon aura to base Metal Bat without the Red 1 talent, snappy `LineRenderer` body/bat lightning bolts that looked jarring in motion, using pure additive red flames that desaturate into peach/salmon over sunny Fuyuki tiles, or duplicating all 11 MDX assets in red.)
- 2026-12-07 — Metal Bat cross-roster damage audit & `MetalBatTalents.ProAthlete` Q 2nd charge + E/R prop-cap shift (`metal_bat_abilities.kv.txt`, `MetalBatD.cs`, `MetalBatQ.cs`, `MetalBatE.cs`, `MetalBatF.cs`, `MetalBatR.cs`, `MetalBatT.cs`, `MetalBatTalents.cs`, `AbilityVisuals.MetalBat.cs`, `TalentVisuals.MetalBat.cs`, `CodexCatalog.cs`, `MetalBatTests.cs`):
  - **Damage audit vs post-2026-12-05 roster**: Metal Bat launched with `72` base STR (highest base AP in the roster), `+15%..+20%` Fighting Spirit damage scaling, `2300` HP, and pre-pass multipliers (`2.2×` Q, `3.4×` R, `2.2–3.4×` props / `2.9×` batted airborne W/R floor, `1.8×/2.0×/1.6×` bowling collisions, `3.0–7.5×` T counter). Trimmed multipliers ~20–35% across the kit to align with Ikki/Vespa/Li Shuwen/Lei Heng (`MetalBatQ` `2.2 → 1.6`, `MetalBatE` `1.8 → 1.45`, `MetalBatF` `0.55 → 0.40`/tick, `MetalBatR` `3.4 → 2.5`, `MetalBatDHeavyBall` `1.6 → 1.2` & `MetalBatTalents.HeavyBallQBonusDamageMult` `0.8 → 0.6`, wall/unit/prop bowling `1.8/2.0/1.6 → 1.15/1.30/1.05`, launched props `3.4..2.2 → 2.4..1.55` & batted airborne minimum `2.9 → 2.0`, `MetalBatTUnbroken` `3.0–7.5 → 2.2–5.2`, `MetalBatTCatch` `1.6/2.4 → 1.2/1.8`).
  - **Yellow 4 `MetalBatTalents.ProAthlete` expansion & base E/R prop-cap shift**: lowered base launch caps by 1 on `MetalBatE` (`MetalBatE.MaxPropsPerDash` `2 → 1`) and `MetalBatR` (`MetalBatR.MaxPropsLaunched` `3 → 2`), and expanded `MetalBatTalents.ProAthlete` to grant `+1` Q charge (`1 → 2` via `IChargeAbility` on `MetalBatQ` with snapshot serialization, `MetalBatTalents.Baseball` charge refund, and clean `Ability.CooldownRemaining` ↔ `MetalBatQ.ChargeRestoreRemaining` migration on talent unlock/reset) plus `+1` launched object on `MetalBatE.EffectiveMaxPropsPerDash` (`1 → 2`) and `MetalBatR.EffectiveMaxPropsLaunched` (`2 → 3`). (Rejected: showing a `1/1` charge badge on untalented Q or putting a brief internal cooldown on Q charges that would flicker `HeroPanel` cooldown overlays.)
  - **Hit-only Fighting Spirit gain (`MetalBatD.cs`, `MetalBatCombo.cs`, `MetalBatQ.cs`, `MetalBatT.cs`, `AbilityVisuals.MetalBat.cs`, `TalentVisuals.MetalBat.cs`, `CodexCatalog.cs`, `MetalBatTests.cs`)**: removed free Fighting Spirit gain from launching street/W/R props (`MetalBatD.LaunchPropById`), batting own/allied projectiles (`MetalBatD.BatOwnAllyAndPropsInArcWithCounts` / BatInArcCore / BatSingleProjectile), and casting/whiffing `MetalBatCombo` (`MetalBatCombo.OnCastStart` / `MetalBatCombo.Execute`). `MetalBatD.SpiritOnBat` (`+8`, or `+12` w/ `MetalBatTalents.SpiritGrip`) now triggers only on deflecting an enemy projectile or when a launched prop actually hits a non-ward enemy (`MetalBatD.OnProjectileHit`), `MetalBatCombo` fills Fighting Spirit only when a slam lands on a non-ward enemy, `MetalBatD.AddSpirit` / `MetalBatD.FillMaxSpirit` guard live non-broken casters, and all skill/bowling Spirit bonuses ignore wards and countered hits.
- 2026-12-07 — Metal Bat G rework («Жестокий Натиск» mobile `spell_channel` ground-pounding rampage, multi-victim cinematic camera, manga impact frames & radiator-pipe clang audio) (`metal_bat_abilities.kv.txt`, `MetalBatCombo.cs`, `MetalBatD.cs`, `MetalBatModifiers.cs`, `Simulation.cs`, `Assets/Fbt/View/HoverOutline.shader`, `UnitViews.LiShuwenGComboFx.cs`, `UnitViews.MetalBatComboFx.cs`, `UnitViews.MetalBat.cs`, `UnitViews.MetalBatAudio.cs`, `UnitViews.MetalBatDemonAura.cs`, `UnitViews.cs`, `AbilityVisuals.MetalBat.cs`, `HudModifiers.MetalBat.cs`, `CodexCatalog.cs`, `MetalBatTests.cs`):
  - **Mobile 6.0 s AoE ground-pounding rampage**: replaced the old single-target charge-and-thrash G with a no-target `1.0` s globally revealed windup into a `6.0` s `MetalBatComboStage.Slamming` rampage (`MetalBatCombo.SlamRadius` = `420` u, `MetalBatCombo.SlamInterval` = `0.25` s, `24` slams, `0.55 × STR` + `0.28` s stun per slam, filling Spirit on first non-ward enemy hit) ending in a `2.2 × STR` (`0.85` s stun, `550` u radial bowling knockback, up to `3` street props) Final Cataclysm Smash + `0.42` s `MetalBatComboStage.FinisherHold`. Grants 360° LVL 3 `DefenseModifier` (pierced by LVL 4+ skills), dispellable-stun immunity (`Ability.IgnoresStunDuringActive`), knockback immunity (`Ability.BlocksTargetKnockback`), and `-60%` slow walking (`MetalBatCombo.SlamMoveSpeedPct`, applied via `MetalBatSpiritAuraModifier`). Updated `Simulation.CanAct` to check `!Simulation.IsEffectivelyStunned` so `Order.Move` remains usable when hit by a dispellable stun during stun-ignoring mobile abilities (`MetalBatCombo`, `MetalBatF` Hurricane Tornado).
  - **Victim-only cinematic camera, frame-exact `spell_channel` sync & Pass 9 manga impact frames**: serialized `MetalBatCombo.HitVictims` (`MetalBatComboVictim` with `MetalBatCombo.CameraHoldAfterHit` = `1.15` s, checked via `MetalBatCombo.IsVictimCameraActive`) and encoded per-slam/per-victim `SimEventKind.AbilityCue` IDs (`MetalBatCombo.TryDecodeSlamCue`, `MetalBatCombo.TryDecodeVictimHitCue`) so `PredictedEventFilter` never drops rapid `0.25` s beats. `UnitViews.MetalBatComboFx.cs` maps `3 × 0.25` s slams onto the 3 measured `spell_channel` impact frames (`0.128` / `0.384` / `0.640` s), keeps Metal Bat on his normal MOBA camera (with moderate shake and clean opening/finale impact frames) so slow-walking remains comfortable while locking every hit victim into a sweeping low-3/4 crane `SideComboCamera` + recoil punch + heavy `FollowCamera.Shake` + crimson rage grade, layers `AbilityVisual.MetalBatGroundShatterMdx` / `AbilityVisual.MetalBatTCataclysmMdx` + `MapPropViews.SpawnEarthEruption` 3D boulders, and reuses `Assets/Fbt/View/HoverOutline.shader` Pass 9 (`_SumiEInk.w` invert channel + radial manga speed-lines via `UnitViews.LiShuwenGComboFx.cs`) for crisp 2-beat/3-beat black-and-white One-Punch-Man impact frames (zero effect on Li Shuwen's Sumi-E).
  - **Existing real metallic SFX & continuous Wataru Hatano voice chain**: wired real metallic tonk/klang/pang/crash/grand-slam samples from the project's Metal Bat pack (`mb_sfx_bat_tonk.wav` from `bat_ping_07_tf2_aluminum_tonk.mp3`, `mb_sfx_slam_crash.wav` from `slam_07_violent_metal_crash_boom.wav`, `mb_sfx_bat_ping_2.wav`, `mb_sfx_bat_pang.wav`, `mb_sfx_hit_thwack.wav`, `mb_sfx_slam_grand.wav`, `mb_sfx_grand_bell.wav`) through a 4-voice pitch-jittered ring alongside an unbroken chain of real Wataru Hatano shout lines (`mb_vo_low_ora_oraa.wav`, `mb_vo_undying_namennaaa.wav`, etc.) and `metal_bat_G_ost.mp3`. (Rejected: overriding Metal Bat's own camera during mobile G which made RMB walking awkward; synthetic modal pipe-clang audio which sounded artificial; keeping the old single-target charge-and-thrash G; giving full invulnerability instead of LVL 3 defense; or adding a separate post-process pass instead of reusing Pass 9.)
- 2026-12-07 — Merged Metal Bat with `origin/main` (`v0.6.1`) & adapted Metal Bat to new systems (`Items.cs`, `Modifier.cs`, `SimulationCombat.cs`, `MetalBatT.cs`, `MetalBatD.cs`, `MetalBatF.cs`, `MetalBatTalents.cs`, `UnitViews.MetalBatAudio.cs`, `UnitViews.MetalBatDemonAura.cs`, `UnitViews.StatusFx.cs`, `UnitViews.Events.cs`, `UnitViews.VespaShin.cs`, `MapPropViews.cs`, `MapPropViews.Meshes.cs`, `MapPropViews.Indicators.cs`, `HudModifiers.MetalBat.cs`, `PatchNotesPanel.cs`, `MetalBatDemonAura.shader`, `MetalBatTests.Spirit.cs`):
  - **Network IDs & Contract/stealth invariants**: appended `ItemId.MetalBatRelic = 25` after `ItemId.Contract` (`23`) and `ItemId.DustOfAppearance` (`24`), and appended all 7 `MetalBat*Modifier` registrations in `ModifierTypes` after `DustRevealModifier`; guarded `Ability.TryInterceptDamage` in `Simulation.ApplyDamage` with `!inContractMirrorDamage` so `ItemId.Contract` `150%` mirror damage cannot proc `MetalBatTUnbroken` or `LiShuwenF` counters; added `Simulation.IsVisibleToTeam` checks to `MetalBatTCatch.TryResolveLiveTarget` and `MetalBatTUnbroken.StepPostTurn` (respecting `KawarimiStealthModifier`, invisibility, and fog) and recorded `Unit.LastTeleportTick` on both `MetalBatTCatch.Execute` blinks so `VespaF`/`LiShuwenW` displacement aborts and view rotation snaps stay consistent.
  - **Unity 6 audio filter fix, standalone shader safety, O(1) FoW & `v0.6.1` Patch Notes**: reused `Entry.VoiceAudio` in `UnitViews.MetalBatAudio.cs` (without destroying it on cleanup) and moved tornado loop / 3D clang sources onto an inactive `"MetalBatAudio"` child host with synced `AudioLowPassFilter`; replaced `MapPropViews.Meshes.cs` URP particle `Shader.Find` with `UnitViews.ResolveShinParticleShader` + UVs/colors on the shield halo mesh; routed `MapPropViews` and `UnitViews.Events.cs` visibility checks through `FogOfWarView.TrySampleSimPointVisible`; adopted `ShinAura.shader` 2-octave noise and zero-GC Core/HUD patterns; added Metal Bat & `ItemId.MetalBatRelic` to `PatchNotesPanel` `v0.6.1` (enabling Codex `"НОВОЕ"` badges); updated 11 stale `v0.6.1` Zenitsu/Li Shuwen test assertions.
- 2026-12-07 — Metal Bat balance tuning, E multi-bat & Heavy Ball knockback fixes, and talent reworks (`metal_bat_abilities.kv.txt`, `Ability.cs`, `Unit.cs`, `SimulationProjectile.cs`, `SimulationState.cs`, `MetalBatD.cs`, `MetalBatQ.cs`, `MetalBatE.cs`, `MetalBatF.cs`, `MetalBatR.cs`, `MetalBatT.cs`, `MetalBatModifiers.cs`, `MetalBatTalents.cs`, `AbilityVisuals.MetalBat.cs`, `TalentVisuals.MetalBat.cs`, `HudModifiers.MetalBat.cs`, `CodexCatalog.cs`, `MetalBatTests.cs`, `MetalBatTests.Spirit.cs`):
  - **Base kit & bug fixes**: lowered `MetalBatQ` knockback `620 → 400` u & stun `0.28 → 0.20` s; removed airborne W/R batted damage/stun/knockback overrides so batted props preserve their base prop stats; stopped `MetalBatE.FollowAfterDashes` from re-batting projectiles/props already launched or batted during the same dash (fixing supersonic `×1.85` per-tick acceleration via snapshot-serialized dash tracking); excluded Metal Bat's own projectiles from `MetalBatD.ModifyProjectileSpeedScale`; unified wall/unit/prop bowling collisions to `1.0 × STR` + `0.50` s stun (`8` Spirit); replaced Fighting Spirit `%` outgoing damage with `+1.5` Strength per `10` Spirit via `MetalBatSpiritAuraModifier.StrengthAdd`; raised `MetalBatF` CD `16 → 20` s, `MetalBatR` CD `18 → 20` s, and lowered base `MetalBatR.PopPropCount` `3 → 2`; protected active `KnockbackState.SweepEnemies` / longer knockbacks from being overwritten by faster same-swing props in `MetalBatD.OnProjectileHit` (fixing short Heavy Ball launches alongside `+100` u `MetalBatTalents.TemperedBat` scaling and `0.55` s Heavy Ball stun).
  - **White & Yellow talent reworks**: trimmed `MetalBatTalents.HeavyAlloy` (`260 → 200` HP) and `MetalBatTalents.TemperedBat` (`+180 → +100` u KB, wall-slam `-50%` MS for `1.0` s with no heal reduction); reworked `MetalBatTalents.CurbRicochet` from clunky enemy wall-bounce into **1× wall ricochet for launched street props** with `+20%` bank-shot damage using a generic `Ability.OnProjectileTerrainHit` hook + `MapNavGrid.TraceDashSegmentWithNormal` (`Projectile.Ricocheted` serialized in `exFlags`); added diminishing damage (`-20%` per rapid shot within `1.0` s, cap `-60%`, `Projectile.DamageScale`) to `MetalBatTalents.Baseball` (with 2 Q charges, Baseball triggers only once `0` charges remain so own charges always deal `100%` without penalty); raised `MetalBatDHeavyBall.CastRange` `260 → 350` u; replaced `MetalBatTalents.HurricaneTornado` stun immunity with `+20%` extra spin MS (`+45%` total) and pure move-speed slow immunity (`Ability.IgnoresMoveSpeedSlowsActive` in `Unit.CurrentMoveSpeed`, leaving `Unit.TimeScale` / time slows intact); replaced `MetalBatTalents.ProAthlete` E/R prop caps with `+20%` faster Q cast speed (`MetalBatTalents.ProAthleteQCastSpeedScale`). (Rejected: keeping enemy wall bounce on `MetalBatTalents.CurbRicochet` or bypassing time slows on `MetalBatTalents.HurricaneTornado`.)
  - **Red capstones (`MetalBatTalents.UnbrokenSpirit` & `MetalBatTalents.Technicality`)**: replaced Unbroken Spirit DR with up to `+15%` Magic Resistance (`MetalBatSpiritAuraModifier.MagicResistAdd`), added `+1.0` extra STR per `10` Spirit (`+2.5` total), slowed passive `<50%` HP healing 2× (`0.9%–2.5%` MaxHP/s) with 2.5× slower Spirit cap growth (`+0.04%`/Spirit) and a hard `50%` MaxHP round ceiling, raised `MetalBatTUnbroken` CD `14 → 20` s, and made `MetalBatTUnbroken` consume all Fighting Spirit on slam for `+0.75%` damage per Spirit spent (pausing `MetalBatUndyingModifier` drain during windup instead of granting free Spirit); shifted `+1` E/R launched props to `MetalBatTalents.Technicality`, removed its extra `+1` batted projectile LVL, raised `MetalBatTCatch` CD `9 → 15` s, and added `-1.5` s Q CD (`4.5 → 3.0` s), `2.0 × STR` Q damage, and `3` popped airborne shields on R (`MetalBatR.EffectivePopPropCount`).
  - **Corner double/triple wall-slam bug fix, burst trim & `MetalBatD.Props.cs` split**: diagnosed why pinning an enemy in a corner (`<= 30` u from walls) felt drastically more lethal than `120–280` u away — a single `MetalBatQ`/`MetalBatR`/`MetalBatE`/`MetalBatCombo` cast applied knockback that immediately hit the wall on tick 1 (`Knockback = null`), and then `1–3` street props launched by that **same cast** hit `0–4` ticks later and applied a 2nd/3rd knockback on the same victim (`2` wall slams per `W + Q`, `3` per `WW + R`, up to `9` across `WW R QQQ`); split `MetalBatD` across `MetalBatD.cs` + `MetalBatD.Props.cs`, added snapshot-serialized per-cast knockback groups (`MetalBatD.BeginCastKnockbackGroup` / `MetalBatD.MarkCastKnockback`) so props launched by a cast still deal full damage/stun/Spirit but never apply a duplicate knockback to a target already knocked back by that same cast (while distinct casts always slam cleanly with zero collision cooldown), lowered `MetalBatR` damage (`2.5 → 2.0 × STR`), and trimmed street-prop base damage/stun/knockback (`MapPropKind.Car` `1.65×`/`0.70` s, `MapPropKind.Tree` `1.45×`/`0.55` s, `MapPropKind.Manhole`/`MapPropKind.VendingMachine` `1.00×`/`0.40–0.42` s, `MapPropKind.Bench`/`MapPropKind.Hydrant`/`MapPropKind.TrashBin`/`MapPropKind.Crate`/`MapPropKind.Tire` `0.90×`/`0.35` s, `MapPropKind.StreetLamp`/`MapPropKind.Cone` `0.80×`/`0.30` s). (Rejected: adding a per-target cooldown on bowling collisions, which breaks the core point of wall-pin combos.)
- 2026-12-07 — Lei Heng Yellow 1 `LeiHengTalents.CapoIIII` counter reliability & gap-close rework (`SimulationCombat.cs`, `LeiHengD.cs`, `LeiHengQ.cs`, `LeiHengTalents.cs`, `Vespa.cs`, `VespaW.cs`, `VespaET.cs`, `VespaF.cs`, `VespaT.cs`, `VespaTDash.cs`, `ZenitsuT.cs`, `ZenitsuD.cs`, `UnitViews.LeiHeng.cs`, `UnitViews.LeiHengThrusters.cs`, `AbilityVisuals.LeiHeng.cs`, `TalentVisuals.LeiHeng.cs`, `LeiHengTests.cs`):
  - **Root causes fixed**: (1) `LeiHengSlashDashBase.ExecuteArcSlash` / `LeiHengSlashDashBase.StepForwardMelee` queried lag-rewound `Simulation.SeenPosition`, so against `3000–10000` u/s dashes (Zenitsu/Vespa) even `1`–`6` ticks of `Unit.ViewLag` rewound the target `50–1680` u behind Lei Heng's `200°` cone; counter slashes now use live positions (`useLivePositions: true`) and re-aim at `counterTargetId` before Slash 2. (2) `LeiHengD.TryInterceptDamage` never stopped `attacker.Dash`, letting stun-immune dashes (`VespaEStinger`) and fast pass dashes (`VespaF`, `Zenitsu*`) fly straight through; Capo IIII now checks distance against the dashing attacker's tick segment(s), snaps them to a safe `64` u contact standoff, calls `Simulation.EndDash` (`DashEnd.Interrupted`), cancels ongoing casts, and blocks same-tick follow-up damage (Hwando `VespaE` wave, `ZenitsuD` Red 1 Retaliation) via `Simulation.IsCounterBlocked` in `Simulation.ApplyDamage` + `Simulation.WasHitCountered` guards across Vespa & Zenitsu skills.
  - **Mid-range gap-close dash & LVL 3 shield pierce**: when the countered attacker is `241..500` u away (`LeiHengTalents.CapoCounterInstantSlashRange` .. `LeiHengTalents.CapoCounterTriggerRange`, e.g., `VespaW` poke or `ZenitsuT` close opening), Lei Heng executes a `3800` u/s tracking `DashTerrainMode.Slide` lunge (`LeiHengTalents.CapoCounterGapDashSpeed`, `LeiHengD.IsCounterGapDashing`, `Level = 0`, reusing existing `CounterHitsRemaining = 2` + `DashState.TargetUnitId` with zero snapshot schema change) before Slash 1 → Slash 2, applying a pre-dash stagger stun unless the attacker holds a blocking LVL 3+ non-projectile shield. Raised counter slash base level to **LVL 3** (`LeiHengTalents.CapoCounterCombatLevel`, `LeiHengD.EffectiveCounterCombatLevel`), piercing LVL 1–2 shields and unaffected by Red 2's empty `-1` penalty while still stacking positive `+1` LVL bonuses (Shin/Prey/Red 2 loaded). Kept `Ability.TryInterceptDamage` damage-only so 0-damage stuns (`VespaHwandoD`) intentionally do not proc the counter. (Rejected: proccing Capo IIII on 0-damage stuns, or teleporting instead of dashing.)
- 2026-12-07 — Base Shop perimeter & pre-round Buy-Phase cage visuals (`BaseZoneView.cs`, `Assets/Fbt/View/Resources/BaseZoneGround.shader`, `Assets/Fbt/View/Resources/BaseZoneBarrier.shader`, `UnitViews.cs`, `HudMinimap.cs`):
  - **Terrain-draped Base Shop ground boundary**: `BaseZoneView` builds cached terrain-conforming annular meshes around both `RoundState.SpawnOf` centers at exact `RoundState.BaseShopRadius` (`900` u / `9.0` m, matching `Simulation.IsInBaseShop` and the `BaseShopRadius - 40` Buy-Phase move clamp) with `7` concentric radial rings lifted smoothly over discrete stair treads while slope-fading vertical retaining walls, rendered in `Queue = Transparent-14` (below `SelectionRing.shader` and `VisionCone.shader`) with dark contrast backing for sunlit stone readability, Royal Gold + Emerald-Teal inward wash that warms when inside own base, and `_FbtFowTex` fog masking for the enemy base; mirrored as base rings on `HudMinimap`.
  - **Dual-pass hexagonal Bounded Field Buy-Phase cage walls**: during `RoundState.InBuyPhase`, raises a `3.7` m terrain-hugging cylindrical force-field wall (`Queue = Transparent+10`) with a level top crown, analytical world-meter hexagonal lattice, `16` sleek vertical energy ribs, depth-buffer intersection contact seams, hero-proximity amber-gold impact ripples (`_HeroPosWS`), countdown urgency pulse, and a `0.55` s downward hex-shatter dissolve + ground shockwave on unlock — dropping walls completely to zero during combat so the distinction between locked Buy Phase and unlocked shop zone is unmistakable. Uses explicit URP `LightMode = "SRPDefaultUnlit"` (Pass 0 `Cull Front` far interior wall) + `LightMode = "UniversalForward"` (Pass 1 `Cull Back` softer near exterior wall) so URP renders both sides cleanly back-to-front without obscuring the hero. (Rejected: UI `Painter2D` rings which ignore building occlusion and terrain depth; flat single-plane quads which clip stairs/slopes; leaving a vertical lip during combat which could read as an impassable wall; or untagged multi-pass URP shaders where URP skips Pass 1.)
- 2026-12-07 — Remote consumable surcharge (`1.5×`), enemy-base 1× shop/sell, own-base-only stash & no-transfer rules (`Items.cs`, `RoundState.cs`, `SimulationMatch.cs`, `SimulationMasters.cs`, `HeroPanel.cs`, `HeroPanel.Economy.cs`, `HeroPanel.ItemMenu.cs`, `HeroPanel.MasterAndTooltips.cs`, `ItemVisuals.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `GameHud.uss`, `ShopAndBlackMarketTests.cs`, `ContractAndDustTests.cs`, `VespaRelicTests.cs`):
  - **Split own-base vs any-base shop checks**: introduced `Simulation.IsInOwnBase` and `Simulation.IsInEnemyBase` beneath `Simulation.IsInBaseShop` (`IsInOwnBase || IsInEnemyBase`). Standing in either base enables `1×` prices, base-only permanent items (`ItemId.GuardCharm`, `ItemId.VanishStep`, `ItemId.TohsakaTokiomi`, `ItemId.Bat`, `ItemId.Kawarimi`), Hero Relics (`Simulation.BuyHeroRelic`), Master services (`Simulation.BuyMasterSeal`, `Simulation.RefreshMasterSeals`), and main-inventory selling (`Simulation.SellItem` / `Simulation.GetSellRefund` on slots `0..5`). All stash interactions (`Simulation.TransferStashToInventory`, `Simulation.SwapItemSlots` touching stash, stash `Simulation.SellItem`/`Simulation.DiscardItem`, and buying overflow into stash) remain strictly gated on `Simulation.IsInOwnBase`.
  - **Remote consumable purchases at `1.5×` into main inventory only**: expanded `ItemCatalog.IsBuyableAnywhere` to cover all 6 Base Shop consumables (`ItemId.PigBrick`, `ItemId.PigBrickPoint`, `ItemId.WardObserver`, `ItemId.WardSentry`, `ItemId.DustOfAppearance`, `ItemId.TeterivBeer`), billed via `Simulation.GetBaseShopItemCost` at `RoundState.RemoteShopPriceMultiplier` (`1.5×`, stacking multiplicatively with `Unit.BaseShopDiscountPercent`) outside both bases while `Simulation.GetBaseShopBaseCost` keeps post-grace `50%` sell refunds anchored to `1×` cost (and `ItemSlot.RefundUnitCost` min-clamping keeps mixed grace stacks exploit-free). Added `allowStash` to `Simulation.CanReceiveItem` and `Simulation.TryAddItem` so purchases outside `Simulation.IsInOwnBase` (both midfield and enemy base) require an open main slot (`0..5`) or an existing non-full stack in main inventory and never touch or overflow into stash. Item transfer between players remains impossible (`Simulation.DiscardItem` destroys items without ground drops). (Rejected: allowing permanent items, relics, or Master seals to be bought remotely; allowing stash retrieval/overflow on the enemy base; or blocking stackable consumable top-ups when main inventory already holds a matching stack.)
- 2026-12-07 — Tighten WC3 MDX `_SoftFade` (`0.90 → 0.25 m`), exclude `Wc3RibbonTrail` & `MdxFilterMode.Modulate`/`MdxFilterMode.Modulate2x`, and preserve HDR peak in ShiftHueLinear (`MdxDefinition.cs`, `VfxPlayer.Wc3.cs`, `VfxPlayer.Collect.cs`, `VfxPlayer.cs`, `Assets/Fbt/View/Vfx/Wc3Mdx.shader`):
  - A/B captures on Heracles (`HeraclesCharge` dash dust & slam) showed `0.90 m` soft-fade washing out low-to-ground dust puffs (`cf.mdx`, `dustwindfaster3.mdx`) and dimming hero-adjacent weapon ribbons/slashes, while `0.0 m` left sharper curb/ground intersections on vertical rings (`white-qiquan.mdx`, `LiShuwenT`). Lowered soft-fade to `0.25 m`, restricted it to depth-tested `MdxFilterMode.Blend`/`MdxFilterMode.Additive`/`MdxFilterMode.AddAlpha` MDX layers (keeping `MdxFilterMode.Modulate`/`MdxFilterMode.Modulate2x` dark smoke and `Wc3RibbonTrail` blade ribbons crisp without triggering `VfxPlayer.WantsSceneDepth`), and normalized HDR peak inside `Assets/Fbt/View/Vfx/Wc3Mdx.shader` ShiftHueLinear so `MdxInstance.Tint > 1` + `MdxInstance.HueShift` stay accurate. (Rejected: keeping `0.90 m` everywhere, or removing soft-fade completely.)

- 2026-12-07 — Zenitsu follow-up tuning (AGI 70, default Q/E/R vector ricochet, W +25% speed, D `0.3` s burst + `80%` `1.0` s slow, Red 2 `0.25/s`), `ZenitsuCombo` flight timer fix & LVL clash audit (`zenitsu.kv.txt`, `zenitsu_abilities.kv.txt`, `Ability.cs`, `Unit.cs`, `Modifier.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `SimulationMatch.cs`, `ZenitsuChargedDash.cs`, `ZenitsuQ.cs`, `ZenitsuE.cs`, `ZenitsuR.cs`, `ZenitsuD.cs`, `ZenitsuTalents.cs`, `ZenitsuCombo.cs`, `HudModifiers.cs`, `AbilityVisuals.Zenitsu.cs`, `TalentVisuals.Zenitsu.cs`, `PatchNotesPanel.cs`, `CombatAuditFixTests.cs`, `ProjectileCombatTests.cs`, `ZenitsuTalentTests.cs`, `ZenitsuWhiteTalentTests.cs`):
  - **Zenitsu tuning**: raised base Agility `54 → 70` (`74` with `ZenitsuTalents.LightningAgility`), raised `ZenitsuTalents.PassiveChargePerSecond` `0.1 → 0.25/s`, moved Q/E/R vector obstacle ricochet (`IVectorBounceAbility`) from `ZenitsuTalents.RicochetFlash` to baseline (Yellow 4 now only unlocks `ZenitsuF`), increased `zenitsu_w` dash speed by `+25%` (`700–5400 → 875–6750`), sped up `ZenitsuD.FinisherDelay` `0.45 → 0.3` s (`ZenitsuD.FinisherRate` `1.5`), and applied a dispellable `ZenitsuMarkSlowModifier` (`-80%` move speed for `1.0` s) on `ZenitsuD` mark bursts.
  - **`ZenitsuCombo` flight no longer freezes round/defeat timers**: extracted `Ability.PausesDefeatTimer` / `Unit.PausesDefeatTimer` (defaulting to `Ability.IsComboProtectedActive`) for `SimulationMatch.cs`, overridden by `ZenitsuCombo` to `Protected && !InFlight` so the 30 s aerial flight no longer blocks `RoundState.DefeatRemaining0`/`RoundState.DefeatRemaining1` or freezes `RoundState.Remaining` after a team wipe.
  - **LVL clash & lag-comp fixes**: removed `Ability.IgnoresLowerLevelClash` from `ZenitsuChargedDash` (leaving it only on invulnerable `LiShuwenCombo` / `ZenitsuCombo` dashes) so full-charge Zenitsu LVL 2/3 dashes destroy lower-LVL projectiles (including LVL 1 `ItemId.PigBrick` / `ItemId.PigBrickPoint`) and cancel lower-LVL dashes instead of skipping clash and getting stunned by them; added clash-level enforcement in `SimulationProjectile.cs` and `SimulationDash.cs` hit loops before defense resolution so lag-compensated hits can never let a LVL 1 projectile or dash hit/stun an active LVL 2+ dasher. (Rejected: keeping `Ability.IgnoresLowerLevelClash` on non-invulnerable `ZenitsuChargedDash` after removing `ZenitsuTalents.LightningForm` AoE immunity.)
- 2026-12-07 — Rin Zelretch base CD `360 → 180` s, Li Shuwen G stays LVL 3 under Destruction + Chinese tooltip & R `1.5×` backstab (`zelretch_sword.kv.txt`, `Items.cs`, `LiShuwenCombo.cs`, `LiShuwenR.cs`, `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.LiShuwen.cs`, `GameHud.cs`, `PatchNotesPanel.cs`, `MatchEconomyTests.cs`, `LiShuwenBalanceTests.cs`):
  - Halved base `ItemCatalog.ZelretchCooldown` (`360 → 180` s; upgraded Rin sum-of-refreshed-cooldowns behavior unchanged).
  - Kept `LiShuwenCombo.EffectiveCombatLevel` at base LVL 3 (via `Simulation.BoostCombatLevel`) even with `LiShuwenTalents.LethalShadow`, raised `LiShuwenR.BackstabMultiplier` `1.25 → 1.5`, translated `LiShuwenCombo` title & tooltip to Chinese by default, and attached a runtime OS CJK fallback font (Microsoft YaHei / SimHei) on `GameHud` `PanelTextSettings` so CJK tooltips render cleanly without bundling a multi-megabyte font asset.
- 2026-12-08 — Li Shuwen Harmony shred cap `100`, `LiShuwenF` `+100` Harmony restore & `50` min damage proc threshold (`li_shuwen_abilities.kv.txt`, `LiShuwenD.cs`, `LiShuwenF.cs`, `SimulationCombat.cs`, `LiShuwenCombo.cs`, `AbilityVisuals.LiShuwen.cs`, `TalentVisuals.LiShuwen.cs`, `PatchNotesPanel.cs`, `LiShuwenFTests.cs`, `LiShuwenBalanceTests.cs`):
  - Added `LiShuwenD.Red2ShredMaxStacks` (`100` under `LiShuwenTalents.GrandmasterFlow`, while base and `LiShuwenTalents.LethalShadow` remain `50`), raised `LiShuwenF.ProcHarmonyRestore` `50 → 100`, and added `LiShuwenF.ProcMinDamage` (`50`) evaluated against post-mitigation final damage in `Simulation.ApplyDamage` so small DoT/bleed/multi-tick chips (`< 50`) no longer trigger F while `LiShuwenCombo` counter-stance probes pass real combo damage so G still procs enemy F cleanly. (Rejected: checking pre-MR raw damage or blocking sub-50 damage without letting it pass through.)
- 2026-12-08 — Unified Server Timeline netcode (Dota 2 / LoL / Battlerite model), trimmed-percentile jitter buffer, low-latency FishNet transport & honest RTT display (`Prediction.cs`, `RemoteInterpolation.cs`, `NetPackets.cs`, `SimulationRewind.cs`, `GameNet.cs`, `GameNet.Training.cs`, `UnitViews.cs`, `UnitViews.Events.cs`, `UnitViews.StatusFx.cs`, `UnitViews.Projectiles.cs`, `UnitViews.LeiHengComboFx.cs`, `MapPropViews.cs`, `PlayerInput.Overlays.cs`, `PlayerInput.Vector.cs`, `GameHud.cs`, `MatchMenu.Drawer.cs`, `SyncTests.cs`, `RemoteInterpolationTests.cs`, `MasterSyncTests.cs`, `IkkiTests.cs`, `MapNavigationTests.cs`, `ZenitsuTests.cs`):
  - **Eliminated client-side position prediction rollback & lag-comp rewind**: in a top-down fighting-MOBA where nearly every skill applies stun/knockback/grab/clash, split timelines (predicted own hero `+RTT/2` ahead vs interpolated enemy `-RTT/2 - Delay` behind) plus up to `200` ms `Simulation.SeenPosition` rewind caused players to visually walk/dash past an enemy skill and then snap-teleport (`VisualSmoothing.SnapDistance`) backward into knockback. Switched `ClientPrediction.World` to `ClientPrediction.IsLocalHost` direct mirror on host and `RemoteInterpolation.World` on remote clients with zero rollback replay (`ClientPrediction.HasPendingReconcile` always `false`, `ClientPrediction.LastResimMs` `0`), removed own-unit exclusion in `RemoteInterpolation`, hydrated `RemoteInterpolation.World` on the first snapshot, preserved live pause flags across `RemoteInterpolation.SetLivePaused`, and disabled `Unit.ViewLag` rewind in `Simulation.Apply` (`Unit.ViewLag = 0`). Local host keeps direct 60 Hz `ClientPrediction.SyncLocalHost` + 1-tick `VisualSmoothing`. (Rejected: keeping FPS-style prediction with reduced `Simulation.MaxRewindTicks` — still leaves an unavoidable `RTT + Delay` split-timeline rollback on every close dodge/knockback.)
  - **Low-latency input, jitter buffer & FishNet transport**: dropped 8-byte `InputFrame.ViewTick` from `InputPacket` (frame size `33 → 25` B, `InputPacket.MaxFrames` `15 → 24`), stopped padding `ClientPrediction.Pending` with `OrderKind.None` every tick (sending 4 Hz idle RTT heartbeats only when empty, evicting `OrderKind.Move`/`OrderKind.Aim` before discrete orders), made `ServerInputQueue.ApplyTick` drain `OrderKind.None` immediately and coalesce consecutive identical `OrderKind.Move`/`OrderKind.Aim` bursts while preserving FIFO discrete orders, replaced `RemoteInterpolation`'s 3 s `max - min` jitter window with P95−P5 over `1.5` s (`90` snapshots) + immediate underflow guard + monotonic stopwatch clock + `RemoteInterpolation.MaxDelayTicks` `10` (`167` ms) + faster recovery, enabled FishNet variable timing, and lowered Tugboat's LiteNetLib update sleep to 1 ms with per-frame wakeups to eliminate its hidden 15 ms send sleep.
  - **View smoothness & honest ping**: added `RemoteInterpolation.TryGetProjectilePosition` to eliminate 1-tick projectile phase lag and packet-drop stalls on remote clients, added 60 ms walk/idle speed hysteresis on `UnitViews` jitter starvation, fixed `MapPropViews` skipping enemy flying props when own and remote worlds match, anchored `PlayerInput` range/cone/vector reticles to `UnitViews.TryGetDrawnSimPosition`, and switched `GameHud` perf badge from `UnitViews.RemoteDelayMs` (which showed `17 ms` on host) to real sub-ms ack RTT via `GameNet.PingMs` (`0 ms` on host) while showing ping, buffer, and queue in `MatchMenu.Drawer.cs`.
  - **VPN-safe chunk MTU & zero-alloc LZ4 snapshots** (`SnapshotCompression.cs`, `NetPackets.cs`, `GameNet.cs`, `SyncTests.cs`): added pure-C# zero-allocation LZ4 block compression (`SnapshotCompressor`) keyed on the high bit of the `SnapshotChunks` count byte with strict `SnapshotCompressor.MaxUncompressedBytes` (`64` KB) and tick-match validation, plus capped remote chunk size at `1100` B in `GameNet` so 1v1–3v3 snapshots shrink into 1–2 packets below Radmin VPN / PPPoE fragmentation limits without touching local-host direct sync. (Rejected: DeflateStream due to per-tick GC allocations and slower CPU; stateful per-client delta compression as unnecessary complexity for 2–6 players.)

  - **Audit hardening (P0/P1 fixes across `Fbt.Core`, `Fbt.Net`, `Fbt.View`)** (`NetPackets.cs`, `Prediction.cs`, `RemoteInterpolation.cs`, `SimulationState.cs`, `SimulationState.Units.cs`, `SimulationRewind.cs`, `GameNet.cs`, `GameNet.Lobby.cs`, `GameNet.Training.cs`, `Assets/link.xml`, `PlayerInput.cs`, `PlayerInput.Overlays.cs`, `GameHud.cs`, `UnitViews.cs`, `UnitViews.Projectiles.cs`, `UnitViews.VespaHarpoon.cs`, `UnitViews.VespaCombo.cs`, `UnitViews.LiShuwenGlasses.cs`, `SyncTests.cs`, `RemoteInterpolationTests.cs`):
    - Removed LiteNetLib 1 ms sleep override and unconditional per-frame wakeups (which accelerated LiteNetLib's internal disconnect timer 1.5–2.5× at high FPS and caused 2000+ idle wakeups/s), replacing them with send-dirty cached Tugboat wakeups, `Assets/link.xml` IL2CPP field preservation, `ClientPrediction.ShouldSendInputPacket` 4 Hz idle gating, and 0 ms host `GameNet.PingMs` in lobby/draft.
    - Hardened discrete-order delivery and pause/jitter control: `InputPacket.WriteTo` prioritizes discrete orders via a zero-alloc bitmask when `ClientPrediction.Pending` exceeds `InputPacket.MaxFrames`; `ServerInputQueue` coalesces continuous moves and sheds expendables before discrete casts; `ClientPrediction.SetPaused` clears pending orders and invalidates RTT tracking across same-tick pauses; `RemoteInterpolation` collapses freeze/hitch wake-up bursts, re-anchors on sustained latency step-ups (6+ late ticks), uses phase error relative to the frame step to prevent hitch overshoots, includes measured jitter in underflow boosts, scales teleport distance by tick delta, interpolates final projectile ticks, and omits 5 wasted rewind bytes/unit on network snapshots (`SimulationState.cs`).
    - Hardened remote client feel: `PlayerInput` adds an RTT cast-grace window so held RMB streams `OrderKind.Aim` and never cancels casts in flight, and relaxes local stun/silence/cooldown rejection within remote lead + buffer window so `Unit.BufferedOrders` works under RTT; `GameHud` shows remote buffer delay (`UnitViews.RemoteDelayMs`) alongside ping on clients; `UnitViews` routes Vespa harpoon and Li Shuwen glasses through tracked projectile interpolation, fixes spawn-tick pushed false positives, suppresses blink run-clip glitches/turn lag, and preserves `SimEvent` and hit-flash state across Len/LenCat variant swaps.
- 2026-12-08 — Hold-to-charge, release-to-launch setting (`GameSettings.HoldChargeRelease`, `OrderKind.ReleaseCast`, `Ability.SupportsHoldChargeRelease`) (`Order.cs`, `NetPackets.cs`, `Ability.cs`, `SimulationOrders.cs`, `LiShuwen.cs`, `LeiHengQ.cs`, `IkkiT.cs`, `GameSettings.cs`, `GameSettings.Storage.cs`, `SettingsMenu.Tabs.cs`, `PlayerInput.cs`, `PlayerInput.Overlays.cs`, `SyncTests.cs`):
  - Added a dedicated "Зарядка по удержанию клавиши" toggle (`GameSettings.HoldChargeRelease`, default off) in Control settings that works in both `CastMode.Quick` and `CastMode.QuickRelease` for non-vector chargeable skills overriding `Ability.SupportsHoldChargeRelease` (`LiShuwenQ`, `LeiHengSlashDashBase` Q/W, and `IkkiT` with `IkkiTalents.HasPhantomStrike`). Key-down immediately starts charging; key-up sends a dedicated discrete `OrderKind.ReleaseCast` (`Order.ReleaseCast`) that only invokes `Ability.TryInterceptCast` on an actively matching cast and never triggers recasts (`LiShuwenQRecast` Q2 / `LeiHengWRecast` W2), never interferes with `LeiHengSlashCastMode.CloseFlurry`, and never buffers duplicate casts under RTT. (Rejected: sending a plain second `OrderKind.Cast` on key-up, which would auto-fire Q2/W2 or buffer into `Unit.BufferedOrders` if the charge already completed or switched to close flurry.)
- 2026-12-08 — `IkkiEE` strike defense bypass & `ZenitsuTalents.EndlessThunder` beacon tuning (`Ikki.cs`, `ZenitsuTalents.cs`, `PlayerInput.cs`, `AbilityVisuals.Ikki.cs`, `AbilityVisuals.Zenitsu.cs`, `TalentVisuals.Zenitsu.cs`, `PatchNotesPanel.cs`, `IkkiTests.cs`, `ZenitsuTalentTests.cs`):
  - Removed the enemy frontal-defense check (`Simulation.ResolveDefense`) from `IkkiEE.Execute` so `IkkiEE`'s AoE strike bypasses enemy defenses like `IkkiQ`, while keeping `IkkiEE`'s own frontal cast defense during windup.
  - Lowered `ZenitsuTalents.EndlessBeaconTeleportCdr` from `3` to `1.5` s (formatting tooltip seconds with `"0.#"` so `1.5` renders without rounding to `2`), added `IGroundZoneInteractAbility.UsesAttackMoveInteract` plus `IRightClickToggleAbility` on `ZenitsuD` (`ZenitsuD.BeaconRightClick`, serialized in snapshots, default Attack-Move, RMB on D icon toggles to RMB move click like Ikki's toggles).
  - Restored `ZenitsuR`'s original quadratic-drag vertical knockup lift (`ZenitsuR.AirDuration`, `ZenitsuR.FlightDuration`, `ZenitsuR.RiseDuration`, `ZenitsuR.OwnTarget`, `vfx_hit_impulse.vpcf`) over the experimental grounded-stun + windup-tracking variant.
  - Added Zenitsu's hero trait: interrupting cast windups (`ZenitsuChargedDash`, `ZenitsuF`, and `ZenitsuD` before Thunder Breathing heals) refunds charge and skips cooldown (`Ability.ApplyInterruptCooldown`), each full stored charge point on `ZenitsuD` grants `+5` Move Speed (`ZenitsuD.MoveSpeedPerCharge`), and `ZenitsuCombo` (`zenitsu_combo`) arena lightnings now stun for `0.1` s.
- 2026-12-08 — Kiritsugu Black Market Purple-tier Beer (`ItemId.CraftBeer`, `craft_beer.kv.txt`, `IUniqueResourceRefillAbility`, `Items.cs`, `BlackMarketState.cs`, `SimulationItems.cs`, `ItemVisuals.cs`, `UnitViews.Events.cs`, `PatchNotesPanel.cs`, `CraftBeerTests.cs`):
  - Added 1-charge consumable active item "Пиво" (`ItemId.CraftBeer`, `6000` g, `90` s shared hero CD, `BlackMarketTier.Purple`, immediate no-target; disappears on use while preserving its `90` s cooldown across additional copies) with role interface `IUniqueResourceRefillAbility` that refills hero-unique resources to maximum on `ZenitsuD` (10/12 charge), `VespaD` (active Shin 1000), `LiShuwenD` (active Harmony/Destruction 100), `LeiHengD` (full 6/8 `LeiHengAmmoKind.Tigermark` cylinder — never `LeiHengAmmoKind.Savage` — without spending Red 1 reload), and `MetalBatD` (100/150 Fighting Spirit); Ikki has no unique resource bar.
- 2026-12-08 — WC3 `jo_fbt` Doom Mushroom (`ItemId.DoomShroom`, `doom_shroom.kv.txt`, `Items.cs`, `BlackMarketState.cs`, `Simulation.cs`, `SimulationItems.cs`, `GameNet.cs`, `ItemVisuals.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `UnitViews.Events.cs`, `DoomShroomTests.cs`):
  - Ported WC3 `jo_fbt` I02U / A0DT / e056 (`Doomshroom.mdx` + `BTN-LZ9.blp`) as a 1-charge consumable passive Base Shop item (`5000` g, matching `ItemId.Bat` / I02V's identical `jo_fbt` tier) and Black Market Blue-tier lot (`0.75×` = `3750` g) that disappears from inventory when triggered on hero death.
  - Adapted damage from `jo_fbt`'s 10,000-HP scale (`2000`/`500`) to `fbt_unity`'s 2,000-HP scale: on hero death (main inventory only, `60` s shared cooldown), spawns a stationary `ProjectileParams.Marker` (`DieWithSource = false`, `Speed = 0`, `Duration = 3.0` s) that grows while reddening on `"Spell"` at `0.75×` with live dual ground telegraph rings (`500` u / `1100` u + expanding countdown ring), then detonates for `800` magical damage + `2.0` s stun inside `500` u and `250` magical damage + `1.0` s stun in `500..1100` u (enemies only, ignoring allies and wards) using `jo_fbt`'s exact `ItemVisual.DoomShroomBoomMdx` (`az_wsy_misslie.mdx` from `File00002475.mdx`), per-victim `fire-chen-hit1.mdx` (later removed on 2026-12-08), and PvZ `doom_shroom_boom.ogg`.
- 2026-12-08 — Low-latency input sampling, immediate discrete client sends & tightened `RemoteInterpolation` (`GameNet.cs`, `PlayerInput.cs`, `Order.cs`, `RemoteInterpolation.cs`, `Assets/link.xml`, `HudAndInputTests.cs`):
  - **Eliminated `PlayerInput` vs FishNet execution-order inversion**: wired `GameNet.BeforeNetworkTick` to `TimeManager.OnUpdate` (running before FishNet's tick step) so `PlayerInput` samples combat input before the current frame's 60 Hz tick (removing +8–17 ms tick misses on both host and client), while keeping hover/range/aim overlay updates in `PlayerInput` Update after `UnitViews` and `FollowCamera`.
  - **Immediate event-driven discrete sends & late-frame transport flush**: remote clients flush fresh discrete orders (`ClientOrderQueue.PendingDiscreteCount` > 0) straight into `ClientPrediction.Tick` + `InputBroadcast` at the end of `GameNet.BeforeNetworkTick` (deduped against same-frame client ticks while keeping 60 Hz continuous moves/aims and unacked UDP resends), and `GameNet` LateUpdate drains late-frame UI clicks (`MatchActionBroadcast`, `LobbyCommandBroadcast`, HUD/minimap orders) via cached `TransportManager.IterateOutgoing` + Tugboat `TriggerUpdate` (preserved in `Assets/link.xml`).
  - **Same-tick `ClientOrderQueue` coalescing & tighter `RemoteInterpolation` margin**: `ClientOrderQueue` replaces a same-tick discrete `OrderKind.Move` superseded by a newer `OrderKind.Move` or combat order (`OrderKind.Cast`/`OrderKind.Stop`/`OrderKind.AttackMove`/`OrderKind.UseItem`/`OrderKind.ReleaseCast`) for the same `Order.ForMaster`, while keeping Cast → Move FIFO; `RemoteInterpolation` lowered its safety margin `0.6 → 0.25` ticks (backed by immediate underflow boost), sped up jitter/underflow recovery (`0.05 → 0.08` shrink, `0.5 → 0.75` underflow decay), and lowered the client render-hitch burst collapse threshold `0.1 → 0.05` s. (Rejected: re-introducing speculative local position prediction on remote clients, which re-introduces split-timeline knockback/clash rollback teleports.)
- 2026-12-08 — Metal Bat Undying forced death cancels `DanteClockModifier` revival, `MetalBatTalents.HeavyAlloy` HP removal, W/R airborne prop shields gated on `MetalBatTalents.PitchKing`, `MetalBatDHeavyBall` Q reset & damage bump, and direction-locked `MetalBatQ`/`MetalBatR` (`Simulation.cs`, `metal_bat_abilities.kv.txt`, `MetalBatModifiers.cs`, `MetalBatTalents.cs`, `MetalBatD.cs`, `MetalBatQ.cs`, `MetalBatW.cs`, `MetalBatR.cs`, `MetalBatT.cs`, `TalentVisuals.MetalBat.cs`, `AbilityVisuals.MetalBat.cs`, `HudModifiers.MetalBat.cs`, `ItemVisuals.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `MetalBatTests.cs`, `MetalBatTests.Spirit.cs`):
  - Added `preventRevive` parameter to `Simulation.ForceKill` so `MetalBatUndyingModifier` strips any active `DanteClockModifier` and clears `Unit.RoundRevivePending` before killing the unit (immediately starting round defeat confirmation and preventing post-Undying resurrection while keeping normal Dante's Clock deaths and live-state rewinds intact). Removed `+200` Max HP from White 1 `MetalBatTalents.HeavyAlloy` (keeping `+10` Strength). Set base `MetalBatW.ShieldLevel` (`CombatLevel = 0`) and unified both `MetalBatW` and `MetalBatR` popped airborne props via `MetalBatW.ResolveAirborneShieldLevel` so airborne props have no shield (`0`) by default and gain LVL 1 defense (`MetalBatTalents.PitchKingShieldLevel`) only with `MetalBatTalents.PitchKing`. Made `MetalBatDHeavyBall.Execute` refresh `MetalBatQ` (`MetalBatQ.RefreshFromHeavyBall`: resets 1-charge CD or grants `+1` charge with 2-charge `MetalBatTalents.ProAthlete`, clearing `MetalBatQ.NextCastBaseballFunded`, only on cast completion so stun/Len cancel cannot farm free resets) and raised `MetalBatDHeavyBall.DamageMultiplier` `0.9 → 1.2`. Removed `Ability.CanSteerCast` / `Ability.OnCastAim` from `MetalBatQ` and `MetalBatR` so both lock their strike direction on cast start (keeping `MetalBatW` steerable); synced tooltips, Codex, HUD buffs, and `PatchNotesPanel` `v0.6.3`. (Rejected: blocking `ItemId.DanteClock` activation during Undying, leaving R popped objects with a separate LVL 1/2 shield tier from W, or resetting Q in `Ability.OnCastStart` where Len order-cancel could abuse free resets.)
- 2026-12-08 — Customizable Own / Ally / Enemy health bar colors & "Ally matches Own" toggle (`GameSettings.cs`, `GameSettings.Storage.cs`, `HudBars.cs`, `UnitBars.cs`, `DuelTopBar.cs`, `SettingsMenu.cs`, `SettingsMenu.Tabs.cs`, `SettingsMenu.HealthBarColors.cs`, `GameHud.uss`, `GameSettingsTests.cs`):
  - Added `HealthBarTeam` (`HealthBarTeam.Own`, `HealthBarTeam.Ally`, `HealthBarTeam.Enemy`), nullable-by-sentinel RGB settings (`GameSettings.OwnHealthBarColorRgb`, `GameSettings.AllyHealthBarColorRgb`, `GameSettings.EnemyHealthBarColorRgb`, default `GameSettings.ThemeDefaultColorRgb = -1` so untouched bars keep adapting to the active `HudVisualStyle`), and a dedicated `GameSettings.AllyHealthBarMatchesOwn` toggle in the `"selection"` tab (`SettingsMenu.HealthBarColors.cs`) with a 3-bar `GradientBar` live preview, 10 quick-pick swatches, `"Тема"` reset, and an expandable procedural 2D HSV + HEX picker.
  - Added literal-color support to `GradientBar.SetColor` so custom user colors matching semantic theme hexes are never remapped, and wired live `GameSettings.HealthBarPaletteVersion` updates into `UnitBars` (fill, lightened nameplate, and own track border) and `DuelTopBar` (top portrait HP strips including fogged desaturation), while keeping bottom `HeroPanel` vitality/low-HP red behavior untouched. (Rejected: storing fixed RGB defaults that break `HudVisualStyle` theme switching, or overwriting saved `GameSettings.AllyHealthBarColorRgb` when toggling `GameSettings.AllyHealthBarMatchesOwn` on.)
- 2026-12-08 — Real team colors in the top duel bar (`HudStyleEngine.cs`, `DuelTopBar.cs`, `GameHud.Overlays.cs`, `GameHud.uss`):
  - Updated `DuelHeaderChrome.SetLeftTeam`, `DuelTopBar` score labels and portrait card holders, and `GameHud` capture-zone side labels (`#zone-ally` / `#zone-enemy`) to color by the actual `Unit.Team` (`0` = Blue / Синие, `1` = Red / Красные) instead of hardcoding the local team's left side blue and enemy's right side red, while keeping the local team anchored on the left and portrait HP strips governed by `HealthBarTeam` color settings.
- 2026-12-08 — Balance sweep (items, Ilyasviel F, Grail, Ikki Red 2, Zenitsu speeds & G) & spectator color switcher (`dante_clock.kv.txt`, `doom_shroom.kv.txt`, `craft_beer.kv.txt`, `vanish_step.kv.txt`, `ilyasviel.kv.txt`, `zenitsu_abilities.kv.txt`, `Items.cs`, `SimulationItems.cs`, `RoundState.cs`, `MasterIlyasviel.cs`, `Modifier.cs`, `Ikki.cs`, `IkkiTalents.cs`, `ZenitsuCombo.cs`, `HudChrome.cs`, `DuelTopBar.cs`, `UnitBars.cs`, `GameHud.cs`, `GameHud.Overlays.cs`, `HudMinimap.cs`, `UnitViews.cs`, `UnitViews.Events.cs`, `BaseZoneView.cs`, `ItemVisuals.cs`, `AbilityVisuals.Masters.cs`, `AbilityVisuals.Ikki.cs`, `TalentVisuals.Ikki.cs`, `AbilityVisuals.Zenitsu.cs`, `HudModifiers.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`):
  - **Items & Grail**: raised `ItemId.DanteClock` CD `30 -> 120` s; prevented `ItemId.ZelretchSword` from refreshing any other `ItemId.ZelretchSword` slot or shared cooldown; doubled `ItemId.DoomShroom` damage (`800/250 -> 1600/500`) and removed per-victim `fire-chen-hit1.mdx` hit VFX; lowered `ItemId.CraftBeer` price `6000 -> 1500` g; slowed `ItemId.VanishStep` fade delay `0.5 -> 1.5` s; lowered `RoundState.GrailStatBonus` `25 -> 10`.
  - **Masters & Heroes**: reworked `IlyasvielBlessing` to `15` s base / `25` s upgraded (`IlyasvielBlessing.BaseBuffDuration` / `IlyasvielBlessing.UpgradedBuffDuration`), nerfed damage bonus `15%/25% -> 10%/20%`, and gated `+1` LVL on `IlyasvielBlessingModifier.LevelBonus` (serialized) only when Master is upgraded; removed `Modifier.DisablesHealing` from `CombatBoostModifier` under `IkkiTalents.CursedShura`; capped `ZenitsuQ`/`ZenitsuW`/`ZenitsuE`/`ZenitsuR`/`ZenitsuT` max dash speeds to `3800`; removed `ZenitsuCombo` enemy fog vision and suppressed sky vision while `ZenitsuCombo.Hidden` (`Ability.TryModifyVision`), and overrode `Ability.RevealsOwnerToEnemiesActive` on `ZenitsuCombo` during `ThunderComboStage.Dash` (G-Q) so enemies see the lightning dash on the map/minimap through fog while keeping Zenitsu's 3D model hidden (`ZenitsuCombo.Hidden`).
  - **Spectator color switcher**: added `HudChrome.SpectatorTeam` (`-1` Команды Blue/Red, `0` За Синих, `1` За Красных) with `HudChrome.ResolveTeamRelation` and a spectator top-bar toggle in `GameHud` so spectators see Blue vs Red by default and can switch ally/enemy perspective across world, minimap, top bar (`DuelHeaderChrome.SetLeftTeam`), and capture-zone bar while preserving real Синие / Красные team naming and top-bar team colors.
- 2026-12-09 — Pure offline Polygon (`GameNet.StartQuickPlay`) & verified FishNet lobby bind (`GameNet.cs`, `GameNet.Lobby.cs`, `GameHud.cs`, `MatchMenu.cs`, `MatchPodiumOverlay.cs`, `ScoreboardPanel.cs`, `LayerAuditFixTests.cs`):
  - **Root cause**: `GameNet.StartQuickPlay` previously started a real FishNet host on `0.0.0.0:7770` and accepted a remote peer via `isFirstQuickOpponent`; additionally, FishNet `Tugboat` `ServerSocket.StartConnection` returns `true` even when UDP port `7770` is already busy, causing a second local instance clicking Polygon to silently connect to the first instance's server on `localhost:7770`.
  - **Fix**: `GameNet.StartQuickPlay` now runs **completely offline** (`GameNet.IsSoloSandbox`) with zero FishNet server/client sockets and zero ports opened: `TimeManager` continues driving 60 Hz ticks and `GameNet.PreviewSpeed` while `GameNet` creates `Simulation` + `ClientPrediction` locally, executes shop/pause/rematch actions directly without broadcasts, exposes `GameNet.IsSessionActive` / `GameNet.IsHostAuthority` for HUD/menu, blocks `LobbyCommandKind.ReturnToDraft`, hides `"НОВЫЙ ДРАФТ"` on podium/victory overlays, and displays `"ПОЛИГОН"` in `GameHud`. Removed quick-join opponent hijack and legacy quick-start wire fields; `GameNet.StartLobbyRoom` drains server connection states right after `ServerManager.StartConnection` before connecting the local client so a busy port `7770` fails cleanly instead of joining another local lobby. (Rejected: binding Polygon to a loopback socket + ephemeral port — unnecessary OS socket/port plumbing for a purely offline mode.)
- 2026-12-09 — Distant `ZenitsuT` pre-windup re-aim & Zenitsu base passive charge regen (`ZenitsuT.cs`, `ZenitsuD.cs`, `ZenitsuTalents.cs`, `AbilityVisuals.Zenitsu.cs`, `TalentVisuals.Zenitsu.cs`, `PatchNotesPanel.cs`, `ZenitsuTTests.cs`, `ZenitsuTalentTests.cs`):
  - **Distant `ZenitsuT` targeting**: re-anchors `center` to `Simulation.SeenPosition` when entering `ThunderDanceStage.DistantWindup` if the target is visible to Zenitsu's team — fixing stale post-approach misses while preserving the `0.5` s dodge/blink window during `ThunderDanceStage.DistantWindup` (zigzag `ThunderDanceStage.Approach` keeps `ZenitsuTalents.DashTerrainModeFor` obstacle handling). (Rejected: tracking all the way into the final dash launch, which removes the `0.5` s blink dodge window; bypassing walls on `ThunderDanceStage.Approach` without `ZenitsuTalents.LightningForm`.)
  - **Zenitsu passive charge regen**: added baseline `ZenitsuD.BasePassiveChargePerSecond` (`0.1/s`, gated on alive, `!Unit.ArePassivesDisabled`, and active combat outside `RoundState.InBuyPhase`) via `ZenitsuD.EffectivePassiveChargePerSecond`, and changed `ZenitsuTalents.PassiveChargePerSecond` under `ZenitsuTalents.EndlessThunder` from `0.25/s` standalone to an additive `+0.1/s` bonus (`0.2/s` total).
- 2026-12-08 — Playable Servant #7 **Billy the Kid** (`Loadouts.Billy`, `billy.kv.txt`, `billy_abilities.kv.txt`, `BillyD.cs`, `BillyF.cs`, `BillyQ.cs`, `BillyW.cs`, `BillyE.cs`, `BillyR.cs`, `BillyT.cs`, `BillyModifiers.cs`, `UnitBars.AmmoDrum.cs`, `UnitViews.Billy.cs`, `UnitViews.BillyVfx.cs`, `AbilityVisuals.Billy.cs`, `HudModifiers.Billy.cs`, `RenderBlobs.cs`, `VmdlModelImporter.cs`, `BillyTests.cs`, `BillyModelTests.cs`):
  - **First-release kit & user design adaptations**: ported Billy from the Dota `fate` addon using max-level skill parameters adapted to `fbt_unity`'s ~`2000` HP / `25%` base MR combat scale (`1900` HP, `66` AGI, `330` MS), with **LVL 1** on all Q/W/E bullets and **LVL 2** on R (`BillyR`) and T (`BillyT`). Converted **Q (`BillyQ`)** 1st ricochet from auto-target to player-aimed `IVectorBounceAbility` vector-targeting (preserving D auto-chaining on ricochets 2–4); converted **W (`BillyW`)** from recast detonation to `IVectorBounceAbility` vector-targeting that shatters off **both ground anchors and solid walls/buildings/intact map props** (`ProjectileParams.StopOnProps` + `Simulation.TryFindPropSegmentHit`) into `6` visible pellets across a widened `65°` cone (`GameHud.AimOverlays.cs` 6-ray spread preview); moved Dota's combo onto slot **T (`BillyT`, `35` s CD)** and replaced its incoming damage amp with **`-30%` Magic Resistance shred** (`Modifier.MagicResistanceBonus`); left combo slot **G** empty (`-1`), added placeholder `ItemId.BillyRelic` (`28`), and omitted Billy-specific talents/attributes (`TalentCatalog.DefaultTree`).
  - **Hero-agnostic Core & HUD hooks**: added `IAmmoDrumAbility` (driving the 1:1 Panorama port of the rotating 6-chamber revolver cylinder drum beside the overhead HP bar in `UnitBars.AmmoDrum.cs` with zero hero coupling), `IRangedBasicAttackAbility` (ranged basic attacks + `ProjectileParams.CanHitWards` / `Simulation.DamageWardHit` so 1 D-empowered attack clears a 3-hit Observer Ward), `IEnemyCastReactionAbility` (used by `BillyT` and `IkkiT`), `Ability.IsInstantToggle`, `Ability.OnOwnerOrder`, `Modifier.DisablesTeleport` (`Unit.IsTeleportLocked`), and `Modifier.VisionRadiusBonus`.
  - **FBX animation root prefix & Source 2 VFX parity**: added `VmdlModel.KeepNodes` (keeping body + 5 revolver meshes while stripping ~150 MMD rigidbody meshes) and `VmdlModel.AnimRootPrefix` (`billy the kid_arm`) in `VmdlModelImporter` to remap external single-root animation FBX curves onto the armature node without distorting root scale/orientation, plus `_ALPHATEST_ON` alpha-clipping in `Assets/Fbt/View/Resources/HeroLitTwoSided.shader` for eye/eyelight/expression layers. Ported 14 missing Source 2 particle classes (`PreEmissionOperators.cs`, `InitializersRemap.cs`, `OperatorsTransformRemap.cs`, `ForceGenerators.cs`, `Constraints.cs`, `RenderBlobs.cs`) and extracted all 144 `.vpcf.txt` files + 19 textures + 2 stock models (WindrangerArcs, GenericSphere). `RenderBlobs` uses camera-facing tinted droplet cards sized by `m_renderRadius` instead of per-frame marching-cubes metaball tessellation. (Rejected: copying Dota attributes/talents; approximating Billy VFX with placeholder WC3 effects; or baking hero-specific checks into `UnitBars` or `SimulationOrders.cs`.)
- 2026-12-09 — Custom procedural URP bullet trails for Billy the Kid (`UnitViews.BillyBulletTrails.cs`, `Assets/Fbt/View/Vfx/BillyBulletTrail.shader`, `Assets/Fbt/View/Resources/Vfx/BillyBulletTrailRef.mat`, `UnitViews.BillyVfx.cs`, `UnitViews.Events.cs`, `UnitViews.StatusFx.cs`, `UnitViews.FxHelpers.cs`, `UnitViews.cs`, `HeroVisuals.cs`):
  - Replaced Billy's 5 imported Dota `RenderRopes` bullet trail `.vpcf`s (`billy_trail*.vpcf`, which washed out in sunlit Fuyuki daylight, lagged behind fast 60–90 m/s heads, formed polygonal zigzag spirals, and vanished instantly with zero lingering gunsmoke) with a dedicated zero-GC pooled URP ballistic trail renderer.
  - Combines 4 shader modes driven by a once-generated 128×128 seamless 4-channel procedural noise texture and global `_MapNightShare` day/night contrast: (1) alpha-blended billowing cordite gunsmoke with muzzle plumes, dual-frequency buoyancy/curl drift, and a tight dark-soot daytime contrast sheath (`_BILLY_SMOKE`); (2) constant-width additive incandescent spearhead tracers (`_BILLY_TRACER`) with per-pixel nose taper (preventing trapezoid quad UV kinks) and analytic 3D front/back-shaded corkscrew rifling air-vortices; (3) grazing-angle Fresnel-softened 16-sided 3D supersonic Mach vapor cones (`_BILLY_RING`) for empowered/heavy/Highnoon/Thunderer shots; and (4) velocity-swept slipstream gunpowder embers + muzzle spark bursts (`_BILLY_SPARK`). Distinct visual tiers cover Normal, Empowered (D), Pellet / PelletEmpowered (W 6-pellet spread), HeavySlug / HeavySlugEmpowered (W primary shell), Highnoon / HighnoonEmpowered (R/G standoff tracers), and Thunderer (T/G Noble Phantasm), with fog-of-war cutoffs, parry detachment/re-spawn, unit-clock/pause scaling, and `BillyBulletTrailRef.mat` in `Resources/Vfx` to prevent standalone shader stripping. (Rejected: hand-tweaking the Dota `.vpcf` ropes — Source 2 rope strips still lack daytime dark-sheath contrast, per-pixel analytic rifling spirals, 3D Fresnel-softened Mach cones, and smooth 90 m/s sub-frame subdivision.)
- 2026-12-09 — Lei Heng, Vespa & Metal Bat balance adjustments (`LeiHengTalents.cs`, `LeiHengModifiers.cs`, `LeiHengD.cs`, `LeiHengCombo.cs`, `VespaModifiers.cs`, `metal_bat.kv.txt`, `MetalBatTalents.cs`, `MetalBatD.cs`, `AbilityVisuals.LeiHeng.cs`, `TalentVisuals.LeiHeng.cs`, `HudModifiers.LeiHeng.cs`, `AbilityVisuals.Vespa.cs`, `HudModifiers.Vespa.cs`, `TalentVisuals.MetalBat.cs`, `PatchNotesPanel.cs`, `LeiHengTests.cs`, `VespaTests.cs`, `MetalBatTests.cs`):
  - Removed the `+1` `Modifier.CombatLevelBonus` override from `LeiHengShinModifier` (and deleted the dead constant on `LeiHengTalents`) so Shin grants only `-10.5%` incoming damage, `14%` skill lifesteal, stun-unstoppable Q/W/E strikes / Capo IIII counter / `LeiHengR` leap, and bullet-free `8` s CD `LeiHengT` while keeping attack/defense LVL scaling on Red 2 (`LeiHengTalents.TiantuiStar`), `LeiHengPreyModifier`, and external buffs.
  - Added `LeiHengTalents.TiantuiStarBurnMaxStacksBonus` (`+5`) and `LeiHengD.EffectiveBurnMaxStacks` (`20 → 25` under `LeiHengTalents.TiantuiStar`, also wired into `LeiHengD.ApplyBurn` and `LeiHengCombo` finisher Scorch lethality estimation).
  - Overrode `Modifier.CombatLevelAppliesToItems => false` on `MangModifier` so Vespa's Mang stacks boost only Vespa's abilities (not `ItemId.PigBrick`, `ItemId.PigBrickPoint`, or other items), aligning Mang with Ikki and Lei Heng hero-level modifiers.
  - Lowered Metal Bat's base HP (StatusHealth `2300 → 2000` in `metal_bat.kv.txt`) and added `MetalBatTalents.HeavyAlloyMaxHealthBonus` (`+150` Max HP via `IPassiveStatsAbility.MaxHealthBonus` on `MetalBatD`, yielding `2150` HP alongside `+10` STR on White 1 `MetalBatTalents.HeavyAlloy`). Synced tooltips, HUD buffs, `PatchNotesPanel` (`v0.6.3`), `docs/ABILITIES.md`, `LeiHengTests`, `VespaTests`, and `MetalBatTests`.
- 2026-12-09 — 3D bullet model & Metal Bat slow-zone visibility fixes for Billy the Kid (`SimulationProjectile.cs`, `UnitViews.BillyBullets.cs`, `Assets/Fbt/View/Vfx/BillyBullet.shader`, `Assets/Fbt/View/Resources/Vfx/BillyBulletRef.mat`, `UnitViews.BillyBulletTrails.cs`, `UnitViews.BillyVfx.cs`, `UnitViews.BillyCombo.cs`, `UnitViews.Events.cs`, `BillyTests.cs`, `BillyModelTests.cs`):
  - **Root causes when slowed in Metal Bat's `0.12×` zone**: (1) Billy's Dota `.vpcf`s rendered only a 3.6 cm black `models/props_generic/sphere.vmdl` dot (scaled `0.001×` from parent particle radius), leaving no readable bullet body once motion slowed; (2) Source 2's StopAfterCPDuration operator killed the projectile's `VfxPlayer.Effect` after unslowed flight time, causing `UnitViews.Events.cs` to skip all updates while the projectile crawled at `0.12×`; (3) sub-5 cm per-frame slowed steps collapsed `UnitViews.BillyBulletTrails.cs` ribbons to a single node; (4) short `BillyQ` shots used self-driven sweep trajectories that raced ahead of slowed Core projectiles; and (5) allied/repeat batting (`Projectile.BatBoostCount`) and Fog-of-War re-entry could desync or drop the bullet trail.
  - **Fix**: added a dedicated single-draw-call batched 14-segment lathe 3D revolver bullet renderer (`UnitViews.BillyBullets.cs`) with opaque URP metallic shader `Fbt/BillyBullet` (`Assets/Fbt/View/Vfx/BillyBullet.shader`, `Queue = Geometry+10`, `ZWrite On`, `BillyBulletRef.mat` in `Resources/Vfx`) supporting distinct per-style sleek proportions and finishes (Normal `.45 Colt` brass/copper, Empowered blued gunmetal + molten tip/cannelure, Pellet, HeavySlug, Highnoon, Thunderer silver-titanium + ionized cyan), physically spinning helical rifling, daytime dark silhouette contour, and night/slow-motion Fresnel rim. Exposed pure read-only `Simulation.ProjectileSpeedScale` so View syncs particle clocks, trail decay, rifling spin, and slow-motion rim glow to external slow zones; uncoupled Billy live bullet/trail rendering from `VfxPlayer.Effect` lifetime with extended live duration; anchored slow-step trail spacing to the previous committed node; unified short `BillyQ` trajectory tracking; synced bullet head position during trail advancement for self-driven `BillyR` tracers; and suppressed duplicate 3D bullets on cosmetic 1st-person `BillyCombo` muzzle tracers. (Rejected: enlarging the black Dota sphere `.vpcf` model — lacks metallic silhouette, nose directionality, rifling, and style distinction.)
- 2026-12-09 — Billy the Kid Q/W/T/E animation overhaul & removal of D-empowered basic attack (`BillyD.cs`, `billy_abilities.kv.txt`, `VmdlModel.cs`, `VmdlModelImporter.cs`, `Billy_model.fbtmodel.json`, `AbilityVisuals.cs`, `AbilityVisuals.Billy.cs`, `UnitViews.Events.cs`, `UnitViews.Billy.cs`, `UnitViews.BillyVfx.cs`, `PatchNotesPanel.cs`, `BillyTests.cs`, `BillyModelTests.cs`):
  - **Root causes of unreadable Billy Q/W animations**: (1) `trickshot` (`17` frames) was imported at `60` fps (`0.283` s) and played at `Rate = 1.6` (`0.177` s) for Q and `1.5` (`0.189` s) for W, finishing *before* `CastTime = 0.20` s fired; (2) Billy's locomotion/idle `fadeOut = 0.20` s caused crossfade blending to smear the entire `0.177` s clip out of existence before reaching full weight; (3) `BillyW` reused `trickshot` instead of its distinct extended-arm `triple_shot` (`Billy_ability_dust.fbx`) silhouette; and (4) single-frame recoil peaks (`f=11` lean-back in `trickshot`, `f=18` skyward kick in `triple_shot`) flashed by too fast to register from MOBA camera distance.
  - **Fix**: added general piecewise `VmdlModel.TimeKey` (`timeMap`) 60 fps quaternion-normalized curve retiming in `VmdlModelImporter` (batching curve writes with pure-C# monotone tangents) and optional `AbilityVisual.CastFadeIn` (`0.05` s on Billy casts). Raised `BillyQ` cast time (`0.20 → 0.28` s) and retimed `trickshot` (`1..17` → `0.72` s: snappy draw, readable gun-spin, hip-fan at `0.28` s fire, explosive snap + `95` ms dwell on the `f=11` lean-back recoil pose, wide-arm flourish & holster); raised `BillyW` cast time (`0.20 → 0.35` s) and bound `triple_shot` (`12..27` → `0.90` s: crouched brace, full `+0.96` m outstretched straight-arm duelist lunge + `100` ms aim hold to `0.35` s fire, violent upward cannon kick + `100` ms apex dwell, barrel drop & twirl); added `thunderer_fire` (`4..27` → `0.78` s) synced 1:1 to all `3` `BillyT` firing shots (`0.20`/`0.30`/`0.40` s); trimmed dead start frames on `attack` (`3..13`, synced `f=7` recoil to `0.30` s `BillyD.AttackPoint` at `1.25×`); and enabled `AbilityVisual.DashContinuesClip` + `skedaddle_shoot` landing PlayOut on `BillyE`.
  - **D basic attack removal**: removed D-armed extra shots and bullet spending from `BillyD.TryFireRangedBasicAttack` (basic attacks always fire `1` normal `1.0 × AGI` tracking bullet and `1` hit on wards; D empowers Q/W/E/R only). (Rejected: globally shortening `ClipFades` for all heroes — risks altering existing hero transitions; keeping `BillyW` on `trickshot` — leaves Q and W visually identical.)
- 2026-12-09 — Billy the Kid revolver-cylinder & 8-bullets talent display (`Talents.cs`, `TalentCatalog.BillyTree`, `TalentVisuals.cs`, `TalentVisuals.Billy.cs`, `TalentTests.cs`, `TalentPresentationTests.cs`):
  - Replaced Billy's default grid layout (`TalentCatalog.DefaultTree`) with a custom `1.62:1` vector `Painter2D` emblem stage (`TalentVisual.DrawCustomStage` / `TalentVisual.HitTestCustomStage`, keeping `TalentTreePanel.cs` hero-agnostic): on the left, a blued-steel 6-flute revolver cylinder with a 6-pointed extractor star, brass axle pin, and top firing alignment notch holding **2 mutually exclusive Red chambers** (`12` & `6` o'clock, `TalentCatalog.RedGroup`) and **4 unrestricted Yellow chambers** (`10`, `8`, `2`, `4` o'clock, `TalentCatalog.NoExclusiveGroup`, matching `UnitBars.AmmoDrum.cs` chamber orientation); on the right, **8 upright silver-white `.45` revolver cartridges** arranged in 2 rows × 4 columns on dark gunmetal bandolier rack bars (ogive tips, case-mouth crimp, extractor grooves, flared rims, and 3D cylindrical specular highlights).
  - Added isotropic circular chamber hit-testing, full cartridge silhouette hit-testing, spent dark-bore visuals for excluded Red chambers, and placeholder tier descriptions accurate for unrestricted Yellow selection (`shortcut:` actual Billy talent gameplay mechanics and titles will plug into `TalentCatalog.BillyTree` when designed). (Rejected: 1×8 thin horizontal bullet bars — cramped gem markers and poor cartridge readability; post-factum connecting conduits between chambers/bullets — visually cluttered the revolver cylinder and cartridges.)
- 2026-12-09 — Billy the Kid Red 1 «Глазами стрелка» permanent FPS mode, bhop, CS knives & dedicated FPS settings (`Ability.cs`, `IFirstPersonModeAbility`, `IPassiveStatsAbility`, `Order.cs`, `Unit.cs`, `Simulation.cs`, `SimulationOrders.cs`, `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `Talents.cs`, `BillyTalents.cs`, `BillyD.cs`, `BillyQ.cs`, `BillyW.cs`, `BillyE.cs`, `BillyF.cs`, `InputBind.cs`, `GameSettings.cs`, `GameSettings.Bindings.cs`, `GameSettings.Storage.cs`, `SettingsMenu.cs`, `SettingsMenu.Tabs.cs`, `GameHud.uxml`, `HoverOutlineRenderFeature.NoirAim.cs`, `Assets/Fbt/View/Resources/NoirAim.shader`, `UnitViews.BillyCombo.cs`, `UnitViews.BillyKnives.cs`, `UnitViews.BillyVfx.cs`, `UnitViews.BillyTrajectory.cs`, `FollowCamera.cs`, `PlayerInput.FirstPerson.cs`, `HeroPanel.MasterAndTooltips.cs`, `FirstPersonAimOverlay.cs`, `TalentVisuals.Billy.cs`, `AbilityVisuals.Billy.cs`, `PatchNotesPanel.cs`, `BillyFirstPersonTests.cs`):
  - **Hero-agnostic Core, network-visible jump & 600-MS bunny-hop**: added `IFirstPersonModeAbility` (`Simulation.HasFirstPersonMode`, `IFirstPersonModeAbility.RequestFirstPersonJump`), `IPassiveStatsAbility.MoveSpeedCap`, and `Order.MoveFacing` (reusing `Order.Angle` + `Order.AbilityIndex = 1` for move and `2` for move+jump with zero extra `InputPacket` wire bytes) so FPS WASD movement skips A* rerouting, slides smoothly along nav walls, and preserves camera-look facing without adding hero references to shared `Fbt.Core` or shared View/HUD files. Promoted Space jump from View-only cosmetic into Core (`BillyD.AffectsUnitHeight` / `BillyD.UnitHeight`, `BillyD.CueJump` playing `billy_jump.wav` for all visible players, 3rd-person aerial leap pose, snapshot-serialized) with Source/CS-style bunny-hopping: chaining moving jumps inside `BillyTalents.FirstPersonBhopWindow` (`0.15` s + `0.14` s pre-land buffer + air-strafe turn bonus) ramps `BillyD.BhopSpeedBonus` up to a hard `600` MS cap (`BillyTalents.FirstPersonBhopMaxMoveSpeed` via `IPassiveStatsAbility.MoveSpeedCap`) and decays on the ground when the chain breaks.
  - **Decoupled colored revolver/CS-knife viewmodels & seamless G transition**: split `HoverOutlineRenderFeature.NoirAim.cs` so Pass 0/1 (Noir monochrome + X-ray + fog suppression) runs only while `BillyCombo` G is active, while Pass 2 renders Billy's revolver or articulated procedural CS knives (`UnitViews.BillyKnives.cs`: `FirstPersonKnifeStyle.Butterfly`, `FirstPersonKnifeStyle.Karambit`, `FirstPersonKnifeStyle.M9Bayonet`, `FirstPersonKnifeStyle.Talon`, selectable in `"От 1-го лица"` Settings with `FirstPersonBinding.SwitchWeapon` default Q and `FirstPersonBinding.InspectWeapon` default F for continuous CS-style spins/flips and cowboy revolver spins; LMB/RMB perform cosmetic knife slashes/stabs when knife is out, while Q or casting Shift/R/E/T/G instantly swaps back to revolver with zero delay) onto `activeColorTexture` in natural lit color (`_NoirGunParams.z == 0`). When casting `BillyCombo` G from Red 1 FPS, `UnitViews.BillyCombo.cs` keeps `UnitViews.ActiveFirstPersonCamera` blend at `1` and smoothly lerps FOV (`74° ↔ 62°`), pitch limits (`-65°..75° ↔ -32°..32°`), and Noir intensity so the camera never snaps back to the saved top-down entry pose, and `PlayerInput.cs` ignores FPS-bound `ActionBinding.Stop` (S) during G.
  - **Dedicated FPS controls, out-of-range reticle & gameplay tuning**: added `BindMouseButton.Left`/`BindMouseButton.Right`, `FirstPersonBinding`, raw modifier-tolerant triggers (`InputBind.WasPressedRaw`/`InputBind.IsHeldRaw`), a terrain-hugging ground range circle in `UnitViews.BillyCombo.cs` showing Billy's shared Q/W range (`1000` / `1100` / `1600` / `1700`), `FirstPersonLockKind.OutOfRange` broken-cyan crosshair state + `"ВНЕ ДАЛЬНОСТИ"` prompt in `FirstPersonAimOverlay` when aiming at a visible enemy beyond Q range, FPS-anchored enemy overhead HP bars + compact active-effect icons (`UnitBars.Effects.cs` driven hero-agnostically by `HudModifiers.Collect` when `UnitViews.ActiveFirstPersonCamera` is active), and a dedicated `"От 1-го лица"` Settings tab isolated from MOBA conflicts. Tuned FPS Q to `0.45` s CD / `0` s instant cast point / move-preserving (`Ability.PreservesMoveOnCastFor`) / `1` bullet / no ricochet / `ProjectileParams.CanHitWards` / 3D pitched ray (`BillyCombo.EvaluateRayZone` with exact ray-cylinder chord Z overlap up to `±75°` so grounded & flying enemies can be hit cleanly and headshotted for `×1.35` via `BillyTalents.FirstPersonHeadshotMult`, converging visually from the FPS revolver muzzle onto the crosshair for Billy while staying unchanged for other players); FPS W to share `BillyQ.EffectiveRange`, cost `0` bullets, always be D-empowered, and shatter on enemy hit (`BillyW` serialized shatter-on-hit flag & `Ability.CanProjectileHitTarget` pass-through after `BillyW.MaxHits`); FPS E to directional WASD dash (`Order.CastVector`) firing its 3-bullet fan strictly opposite to the dash direction (`-dashDir`); Reload to `2` s CD with a `10` s serialized internal cooldown on `BillyTalents.Stash` (`BillyF.StashCooldownRemaining`); and `ItemId.PigBrick` to lock crosshair enemies or fall back to linear flight along look direction when no enemy is under the reticle. (Rejected: keeping Space jump View-only — other players could not see Billy jump or bunny-hop; overriding MOBA slot binds in-place — breaks all other heroes; leaving `BillyTalents.Stash` uncapped on 2 s Reload — would allow permanent 600 MS slow immunity and infinite CDR spam.)
- 2026-12-09 — Billy Red 1 real CS2 rigged knives/gloved hands, split FPS HUD, real melee knife combat & 850 MS knife bhop (`Order.cs`, `NetPackets.cs`, `Ability.cs`, `SimulationOrders.cs`, `BillyTalents.cs`, `BillyD.cs`, `BillyD.FirstPerson.cs`, `BillyFpsImporter.cs`, `HoverOutlineRenderFeature.NoirAim.cs`, `Assets/Fbt/View/Resources/NoirAim.shader`, `UnitViews.BillyKnives.cs`, `UnitViews.BillyCombo.cs`, `UnitViews.BillyVfx.cs`, `PlayerInput.FirstPerson.cs`, `GameSettings.cs`, `SettingsMenu.Tabs.cs`, `GameHud.cs`, `HeroPanel.cs`, `GameHud.uss`, `FirstPersonAimOverlay.cs`, `TalentVisuals.Billy.cs`, `PatchNotesPanel.cs`, `BillyFirstPersonTests.cs`, `GameSettingsTests.cs`):
  - **Core weapon switch, real melee knife & 850 MS bhop cap**: added discrete `OrderKind.WeaponSwitch` (`Order.WeaponSwitch`, zero extra `InputPacket` wire bytes, valid in Buy Phase and Combat) and `IFirstPersonModeAbility` secondary-weapon hooks (`Simulation.IsFirstPersonSecondaryWeapon`, `Simulation.FirstPersonSecondaryCooldown`). Promoted `BillyD.KnifeEquipped` and `BillyD.KnifeAttackCooldown` into Core snapshots (`BillyD.FirstPerson.cs`): equipping knife grants `+70` passive run speed (`BillyTalents.FirstPersonKnifeMoveSpeedBonus`) and raises the bunny-hop MS cap from `600` to `850` (`BillyTalents.FirstPersonKnifeBhopMaxMoveSpeed`, clamping back to `600` when holstering to revolver). `BillyD.OnOwnerOrder` intercepts LMB/RMB while holding knife for zero-cast-time move-preserving LVL 1 melee attacks (`1.50×` / `2.70×` AGI, `×1.50` / `×2.00` backstab from behind, `Simulation.ResolveDefense`, ward hits, 0 bullets, zero `BillyQ`/`BillyW` cooldown impact) and auto-holsters cleanly on usable E/F/R/T/G casts.
  - **Real CS2 rigged viewmodels, gloved hands & authentic CS2 sounds**: extracted CS2 leather driver gloves + 5 real knives (`FirstPersonKnifeStyle.Butterfly`, `FirstPersonKnifeStyle.Karambit`, `FirstPersonKnifeStyle.M9Bayonet`, `FirstPersonKnifeStyle.Talon`, `FirstPersonKnifeStyle.Skeleton`) + `cs2_revolver_hands.fbx` (mounting Billy's Fate Thunderer on the unit-scale `wpn` bone) with Valve draw/inspect/continuous-spin/slash/backstab clips via `BillyFpsImporter`, plus 34 authentic CS2 knife audio clips (`Assets/Art/Audio/Resources/Audio/Billy/Knives`). Upgraded `HoverOutlineRenderFeature.NoirAim.cs` + `Assets/Fbt/View/Resources/NoirAim.shader` Pass 2 with per-submesh `MaterialPropertyBlock` textures & PBR metallic/smoothness parameters, driving hidden `SkinnedMeshRenderer.BakeMesh` at `54°` vertical viewmodel FOV with raised framing so hands, revolver, and knife spins never clip walls or hide behind HUD.
  - **Dedicated vertical left-wall FPS HUD (updated 2026-12-09)**: toggled hero-agnostic `"fp-mode-hud"` USS class on `#hud-root` (`GameHud.cs`, `HeroPanel.cs`, `HeroPanel.MasterAndTooltips.cs`, `HeroPanel.Resources.cs`, `HudBars.cs`, `ScoreboardPanel.cs`, `GameHud.uss`, `GameHud.uxml`) moving minimap to compact top-left radar (`168×88` canvas, with sandbox `#menu-button` & `.perf-stats` tucked beside it), keeping `#dummy-dps-card` permanently anchored top-right via `ScoreboardPanel.SetFirstPersonHud` (fixing the per-frame overwrite onto the minimap), and collapsing both Master (`.master-body` wrapper) and Hero decks into a razor-slim `126` px vertical rail flush against the left wall: vertical `SealPipsView` + vertical upright Master skills + vertical `GradientBar` HP bar stacked above a compact portrait/stat cap, single vertical column of upright Hero skills + combo G, and a full-height vertical `GradientBar` HP blade (bottom-to-top fill, horizontal 250/1000-HP ticks, `-90°` centered HP label) across all three themes (Grimoire, Nocturne, Chaldea). `#buff-bar`, `#cast-toast`, and `#status-bar` float cleanly to the right of the rail base (`left: 136px`, left-anchored `.buff-badge` so labels never clip or push Master), left-rail hover tooltips open to the right of the rail, and bottom-right holds inventory/economy (+ leftward-opening stash) beneath the CS2 weapon/ammo/speedometer telemetry card in `FirstPersonAimOverlay`, keeping `~80%+` of the viewport clear. (Rejected: keeping procedural cube-extruded knives — lacked finger articulation and silhouette fidelity; keeping centered MOBA HUD bar in FPS — obscured ~80% of the revolver and knife viewmodel; Yoga `flex-direction: row; flex-wrap: wrap` on `.deck` — pushed `.center-column` below viewport; horizontal `286` px stacked Master/Hero cards on the left — protruded awkwardly into gameplay space and clipped `#buff-bar`.)
- 2026-12-09 — Billy Red 2 lock, revolver grip polish, CS2 FR-cancel / F-spam, jump sound toggle & CS2 knife/glove skins (`Talents.cs`, `TalentVisuals.cs`, `TalentVisuals.Billy.cs`, `TalentTreePanel.cs`, `TalentTreePanel.Detail.cs`, `GameSettings.cs`, `GameSettings.Storage.cs`, `SettingsMenu.FirstPerson.cs`, `UnitViews.BillyKnives.cs`, `UnitViews.BillyVfx.cs`, `PlayerInput.FirstPerson.cs`, `GameSettingsTests.cs`, `TalentTests.cs`):
  - **Disabled Red 2 placeholder**: added general `TalentNodeDef.Disabled` + `TalentCatalog.IsDisabled` (blocked inside `TalentCatalog.CanUnlock`, rendered as `EmblemPartState.Excluded` with disabled click feedback in `TalentTreePanel`) and locked Billy's Red 2 slot (`"Токены закончились"`) until designed.
  - **Revolver grip & CS2 inspect mechanics**: recalibrated Billy's Thunderer mounting inside `cs2_revolver_hands` (`scale = 0.78`, lowered into palm so index finger rests on trigger and fingers wrap grip) with lower albedo boost (`0.96`) against overexposure; implemented CS2-authentic R reload inspect-cancel (**FR-cancel** via `UnitViews.CancelFirstPersonInspectWithReload`) and multi-tap F spin-spam (Karambit forward↔reverse finger flip alternation, Butterfly flourish chaining, Talon/Skeleton spin-momentum boost, M9 toss alternation).
  - **Jump mute & CS2 skins**: added `GameSettings.FirstPersonJumpSound` (gating `BillyD.CueJump`), `FirstPersonKnifeSkin` (9 finishes: Vanilla, Doppler Ruby, Doppler Sapphire, Gamma Doppler, Crimson Web, Lore, Fade, Marble Fade, Tiger Tooth — 40 knife textures composited from Valve CS2 masks/paintkits), and `FirstPersonGloveSkin` (7 finishes: Crimson Weave, Black Tie, King Snake, Imperial Plaid, Vice, Emerald Web, Fade — 6 extra glove textures) with live `Painter2D` previews in `SettingsMenu.FirstPerson.cs` and instant zero-reinstantiate texture/PBR hot-swapping across all 5 knives and `cs2_revolver_hands` via `RigSlotKind` in `UnitViews.BillyKnives.cs`, plus chromatic-preserving metallic tint in `Assets/Fbt/View/Resources/NoirAim.shader` Pass 2 so vivid Ruby/Sapphire/Emerald/Fade blades never desaturate. (Rejected: baking skin textures into separate prefabs per finish — would explode `5 × 9` rig instances; hardcoding skin lookup in `SettingsMenu.Tabs.cs` — pushed the file over the `1200`-line cap, so extracted `SettingsMenu.FirstPerson.cs`.)
- 2026-12-09 — Billy Red 1 knife balance, bhop reset/buildup, 3rd-person knife visuals, FPS item lock/raycast & Valve-exact CS2 inspect loops (`BillyTalents.cs`, `BillyD.FirstPerson.cs`, `BillyFirstPersonTests.cs`, `MapWorld.cs`, `PlayerInput.FirstPerson.cs`, `FirstPersonAimOverlay.cs`, `FirstPersonAimOverlay.TargetLock.cs`, `GameHud.cs`, `UnitViews.Billy.cs`, `UnitViews.Billy3pKnife.cs`, `UnitViews.BillyVfx.cs`, `UnitViews.BillyKnives.cs`, `TalentVisuals.Billy.cs`, `PatchNotesPanel.cs`):
  - **Knife nerf, recovery lock & bhop tuning**: nerfed knife melee damage from AGI scaling to exact flat `40` (LMB `BillyTalents.FirstPersonKnifeLightDamage`) / `80` (RMB front `BillyTalents.FirstPersonKnifeHeavyDamage`) / `120` (RMB backstab `BillyTalents.FirstPersonKnifeHeavyBackstabDamage`), blocked swapping off knife (`IFirstPersonModeAbility.TrySwitchFirstPersonWeapon`) and casting skills (`Ability.OnOwnerOrder`) while `BillyD.KnifeAttackCooldown > 0`, cleared `BillyD.BhopSpeedBonus` & `BillyD.BhopGraceRemaining` to `0` on taking real damage (`Ability.OnOwnerTookDamage`), and slowed per-hop bhop gain (`+22/+12` Revolver, `+30/+18` Knife; caps remain `600` / `850`).
  - **3rd-person knife readability**: `UnitViews.Billy3pKnife.cs` hides Billy's 5 third-person revolver `SkinnedMeshRenderer`s (gun, cylinder, cylinder_opener, hammer, trigger) whenever `Simulation.IsFirstPersonSecondaryWeapon` is true, attaches a normalized CS2 knife mesh (matching active style/skin) to his right hand, layers procedural knife-ready and alternating slash/heavy-stab arm poses in LateUpdate, and emits crisp 3D blade-ribbon & slash-arc VFX so enemies unmistakably see Billy holding and swinging his knife.
  - **FPS item targeting & 3D ground/wall raycast**: added `MapWorld.RayGroundOrWall` testing active zone building occluders, nav blocked walls (with `24` u walkable backoff), and terrain height; `ItemTargetKind.Point` ground/blink/deployable items land on the raycast hit when looking at ground/walls within range or cast at exact max range along look direction; live crosshair lock (`PlayerInput.FirstPersonLockedTargetId`) drives `ItemTargetKind.UnitEnemy` targeting (e.g. `ItemId.PigBrick`) and renders a zero-lag projected target-lock ring on the aimed enemy in `FirstPersonAimOverlay.TargetLock.cs`.
  - **Authentic CS2 R-cancel & Talon/Skeleton loops**: replaced draw-playing R-cancel with smooth idle CrossFade (`0.11` s) inspect cancellation (zero redraw; idle R is no-op) + duplicated inspect `AnimationState` aliases setting `AnimationState.time` after CrossFade so F -> R -> F -> R Butterfly/Karambit spinning and Valve-exact Talon (`0.767..1.833` s) / Skeleton (`0.967..1.400` s) continuous finger spins blend without seams or catch-pose jumps. (Rejected: playing draw on R — broke authentic CS butterfly F-R spinning; looping Talon `1.60..2.14` s — crossed into Valve's `1.833` s catch outro.)
- 2026-12-09 — Polygon-only prototype hero Hei (`Loadouts.Hei`, `HeiQ`, `HeiW`, `HeiD`, `hei.kv.txt`, `hei_abilities.kv.txt`, `MapWorld.Obstacles.cs`, `PlayerInput.Grapple.cs`, `UnitViews.Hei.cs`, `AbilityVisuals.Hei.cs`, `UnitBars.cs`, `DuelTopBar.cs`, `HeroPanel.cs`, `HeiTests.cs`):
  - **Polygon-only gating**: kept `Loadouts.PlayableHeroes` at the 7 match Servants and added `Loadouts.SandboxHeroes` + `Loadouts.IsSandboxOnly` so Hei loads KV data (`GameNet`) and is pickable/spawnable on the Main Menu (Host mode, badged `"ПОЛИГОН"`) and F10 Polygon Drawer (`MatchMenu.Drawer.cs`), while multiplayer Lobby, Draft, Codex, and Podium reject sandbox-only loadouts.
  - **Electric dagger & wire pull / W-tow (`HeiQ`, `HeiQRecast`, `HeiW`, `HeiWireTetherModifier`)**: LVL 1 straight linear magical projectile (`StopOnTerrain = true`, `DestroyOnHit = true`) dealing `1.60 × AGI` on impact, attaching a dispellable `2.5` s steel-wire tether (`HeiWireTetherModifier`, breaks past `1450` u) that shocks the enemy `3` times over `0.70` s (`0.45 × AGI` + `0.10` s `StunModifier` per tick), and swapping slot Q to instant recast `HeiQRecast` (`0.10` s cast, `0.50 × AGI`, yanks the enemy up to `1100` u toward Hei via `Simulation.ApplyKnockback` stopping at `125` u). If Hei instead casts `HeiW` without pressing Q2, `HeiW` tows the tethered enemy through 3D air across both `HeiGrappleState.Pulling` and `HeiGrappleState.Gliding` (plus mid-air chains) until touchdown (`HeiW.TowTargetId`, `HeiW.UnitHeight`, `HeiWireTetherModifier.IsTowed` blocking enemy actions mid-tow), launching them along carry inertia on landing (`passThroughTerrain: true` + `MapNavGrid.SettleDashPosition` fallback) and consuming the Q tether. `UnitViews.Hei.cs` / `UnitViews.HeiWire.cs` / `UnitViews.HeiFx.cs` bake Hei's `"Geoset_1"` dagger (`1.38×` spinning projectile blade + bright cyan emission) with dual tight `VfxPlayer.CreateBladeRibbon` slipstream trails (`0.26` m cyan outer + `0.09` m white-cyan core), looping hue-shifted cyan `vespa_spear_lightning_yellow.mdx` (`0.24×`, `VfxPlayer.Effect.SetForceModelSpace` / `MdxInstance.ForceModelSpace` so particles never lag behind moving blades), and a thin gunmetal throwing wire (`0.016 → 0.012` m) from Hei's hand that transitions into a shared 3D 8-sided braided gunmetal steel tube tether (`0.017 → 0.013` m with natural sag, picking whichever of Hei's right/left hands is closer to the target—or left hand while W grapple uses the right—anchoring to a `1.05×` steel dagger embedded into the enemy's torso center, and gliding a smooth `0.18` s cyan current pulse along the wire on hit/shock/pull/tow with zero jagged `LineRenderer` zigzags), play visually verified WC3 MDX effects from `H:\jo_fbt` (`file00005412.mdx` seq 1 at `ground + 0.12` m / `0.92×` compensating for its internal WC3 `+Z` pivot offset so it centers on torso alongside `ground + 0.88` m hue-shifted cyan `file00000367.mdx` sparks on Q hit / shock ticks / Q2 pull / W tow), and `AbilityVisual` uses `CastFadeIn = 0.05` s / `Rate = 2.88` (with `Tail = 0.22` s, `TailRate = 1.80`) so `"spell_1"` completes its blend before `180°` and releases on `f=19`.
  - **Shadow dash & backstab ambush (`HeiE`, `HeiAmbushModifier`)**: quick `0.08` s castpoint dash (`520` u at `2100` u/s, LVL 0, `DashTerrainMode.Stop`) with WC3 `file00002634.mdx` blue-white blink departure + multi-afterimage dash trail that grants `HeiAmbushModifier` (`3.5` s, `450` u) on completion; `HeiE.AmbientRangeHintFor` renders a caster-only `450` u ground circle via `PlayerInput.Overlays.cs`, while Hei's actual skinned hand dagger lights up via a sibling cyan-emissive `SkinnedMeshRenderer` overlay (avoiding `UnitViews.StatusFx.cs` material mutation) wrapped in looping hue-shifted cyan `vespa_spear_lightning_yellow.mdx` (`0.23×`, `VfxPlayer.Effect.SetForceModelSpace`, aligned every frame to the measured `"Geoset_1"` blade axis in `"Bip01 R Hand"` space so the lightning stays rigidly locked to the blade in idle and sprint with zero world-space trailing). Implementing `IAttackUnitShadowAbility` (plus auto-trigger while chasing an attack-target into `450` u) makes right-click / attack on an enemy inside the circle blink Hei behind the enemy's facing (`135` u, Nav-verified with `95` / `68` u corner fallbacks, blocked by `Unit.IsTeleportLocked`), immediately start low assassin lunge-slash `"attack_2"` (`1.15×`, `HeiE.CueBackstabWindup`) with `file00002634.mdx` + thin blink trace + blink SFX, hold a serialized `0.14` s `HeiE.BackstabWindup` (cancellable by stun/death, reach-checked at `320` u), and fire `HeiE.CueBackstabHit` (hue-shifted cyan `file00005577.mdx` seq 1 crescent slash + slash SFX + camera shake) together with the LVL 1 `2.15 × AGI` magical backstab (`0.10` s follow-through lock, honest `Simulation.ResolveDefense`) right at the `20%` blade-sweep peak of `"attack_2"`.
  - **Direct 3D Newtonian grapple pull (`HeiW`, `IGrappleAnchorAbility`, `Ability.TryInterceptOrder`,
    `UnitViews.HeiWire.cs`, `UnitViews.HeiPose.cs`)**: `MapWorld.TryRayObstacleWithSnap` lazily builds
    per-mesh `8×8` local-XZ spatial grids for large active-zone obstacle meshes (buildings, rooftops, walls,
    tree trunks, streetlamps, skipping `Fbt/Map/FuyukiLeaf` foliage and non-obstacle relief) and sends exact
    3D anchors via `Order.CastVector` with zero netcode packet changes; `PlayerInput.Grapple.cs` gates 3D
    preview to W aim/hover or active flight at 30 Hz. Ground W uses a `0.2` s castpoint driving Hei's authored
    `"spell_1"` spin-throw clip (`f=0 → f=19` with a `0.04` s entry crossfade that completes before `180°`,
    post-CrossFade `st.time` setup, and smooth speed steering into `f=19` without ever teleporting `st.time` at
    `HeiGrappleState.Shooting` or latch — keeping the single clean spin without double-spin jerks or cast-end snaps —
    plus smoothed 3D elevation aim tilt on upper torso/head in `UnitViews.HeiPose.cs`, bypassed on mid-air re-grapples
    for 0.0 s instant chaining),
    holds `"spell_1"` at exact `f=19` across a 3-beat ground launch rhythm — wire zip-out (`0.095–0.145` s ground
    / `0.045–0.072` s instant mid-air chain, scaled by 3D distance) → `HeiW.GroundBiteDuration` (`0.055` s) wall
    bite (`HeiW.CueBite`, `HeiW.IsWireBiting`) with embedded dagger sparks, wire twang, thin cyan electric impulse
    racing down the steel cable, and a `+9.5°` forward tension lean → smooth takeoff (`540` u/s initial push-off +
    `7200` u/s² pull acceleration up to `2050` u/s so the first `0.15` s accelerates naturally out of the stance
    instead of teleporting, with ground takeoff dust ring/wisps and `FollowCamera.Shake`), driving a deterministic
    `0.30` s ease-in cubic weight-blended takeoff morph (`spell_1` at `f=19` → 1-frame `"spell_2"`, with matched
    `0.30` s takeoff pitch/leg ramp, smooth elevation tilt decay, and latch afterimages gated past `65%` morph so
    Legacy `Animation` blending never snaps on a `speed=0` source / `0.033` s target clip) into `"spell_2"`
    flight pose with dry metallic/wind audio and smooth (`8.5/s`) world-space `"Bip01 R UpperArm"` aim alignment so
    shoulder → hand → wire form one straight 3D line toward the anchor. `HeiGrappleState.Pulling` uses Darker-than-
    Black-OP2-inspired snap-pull Newtonian physics (`540` u/s ground push-off + pre-cast carry momentum, `7200` u/s²
    acceleration up to `2050` u/s, `980` u/s² pull gravity, non-elastic `2.15×` taut-cable arrest + tight lateral
    U-whip on 180° backward re-grapples so velocity never dead-stops at `(0,0)`, and smooth anchor-biased facing with
    `SnapsTurn = false` and hero-agnostic airborne `TurnDegreesPerSecondOverride = 580°/s` for weighted aerial turns),
    auto-detaching near the anchor (`175` u) with an upward slingshot vault into airy ballistic `HeiGrappleState.Gliding`
    (`1380` gravity, high-speed wind streaks, momentum-preserving RMB air-steering at `5.4` rad/s with aerodynamic
    body banking) → athletic `"spell_4"` crouch-slide landing (`0.15` s crossfade, `HeiGrappleState.Sliding`) with
    periodic asphalt dust puffs and friction sparks. Airborne flight clamps against `MapNavGrid.TryGetZoneWalkBounds`
    instead of `MapNavGrid.IsExterior` so Hei flies freely over Fuyuki's northern canal (whose border-connected water
    sets `MapNavGrid.IsExterior`) and retaining walls while `MapNavGrid.SettleDashPosition` guarantees safe walkable
    touchdown. Airborne diagonal pitch (`±34°`, with air-brake lean when arresting backward momentum), bank, living
    `"spell_2"` leg-scissor / descent landing-prep motion, procedural pelvis trenchcoat traveling-wave flutter &
    bank-inertia lag across the rear/side coat chains under `"Bip01 Pelvis"`, weighted `0.48` s Darker-than-Black
    mid-air re-grapple bank-twist (`54°` side-bank + torso twist + left-arm counterbalance sweep + leg scissor + pivot
    ghost, replacing hyper-fast `360°` drill spin), and slide lean rotate bones statelessly in `LateUpdate`
    (guarded on pause/animation enabled) rather than mutating root `Transform.rotation`. `UnitViews.HeiWire.cs`
    renders a clearly readable (`4.4–6.0` cm) braided gunmetal-steel 8-sided wire tube (`Mesh.MarkDynamic`) with `0.14` s
    physical reel-back retraction on release, dry steel impact ring + silver metallic glint sparks, an additive
    `0.24` s cyan-white electric impulse (`HeiW.CueBite` & mid-air chains), and baked `"Geoset_1"` dagger-hook (`1.15×`).
    High-speed flight adds hero-agnostic `UnitViews.FlightZoomBoost` / `UnitViews.FlightLookAhead` camera breath in
    `FollowCamera` plus 2–3 dark charcoal silhouette afterimages (`UnitViews.SpawnIkkiAfterimage`) on peak latch burst.
    (Rejected: scripted Akshan circular orbit; instant `960` u/s ground pop without wall-bite anticipation; chunky
    `6.4` cm cable with thick lightning on latch; ice-skating `"walk"` during landing slide; mutating root
    `Transform.rotation`.)
  - **Hei model scale (`hei.fbtmodel.json`)**: `hei.fbx` raw height is 100 WC3 units (vs ~200 on Dota heroes),
    so `hei.fbtmodel.json` sets `scale: 1.98` (`globalScale = 0.0198`, ~1.99 m standing height matching Ikki/Li Shuwen).
  - **Mystery `?` enemy HP bar (`HeiD` & `Unit.HidesHealthFromEnemies`)**: exposed `IPassiveStatsAbility.HidesHealthFromEnemies` / `Unit.HidesHealthFromEnemies` (disabled by passive break) so `UnitBars`, `DuelTopBar`, and read-only `HeroPanel` stay hero-agnostic while rendering Hei's enemy health bar as a full obsidian-black bar (`HudTheme.MysteryHealthFill`, no 250-HP notches/damage trail) with `?` in place of the HP number, keeping own/ally bars normal.
- 2026-12-09 — CS2 non-Driver FPS glove bindpose normalization (`UnitViews.BillyKnifeRigs.cs`):
  - **Root cause**: `"Gloves_sporty"`, `"Gloves_specialist"`, `"Gloves_motorcycle"`, and `"Gloves_handwrap"` in `cs2_gloves_pack.fbx` store vertices in `"Gloves_slick"`'s inch space (identical mesh bounds) with the exact same 52 bone names, but were exported with SMR transform `scale=(1,1,1), rot=(270,0,0)` instead of `"Gloves_slick"`'s `scale=(0.0254), rot=(0,270,180)`, baking ~`39.37×` rotated bindposes that inflated all 4 non-Driver glove models to ~40 m off-screen when mounted on the 0.0254-scaled knife/revolver SMRs.
  - **Fix**: `BillyFpRigCache.EnsureGlovesPack` detects unnormalized glove bindposes (`col0LenSq > 4f`), clones the mesh (`HideFlags.HideAndDontSave`, disposed in `BillyFpRigCache.Dispose`), and remaps bindposes by bone name from `"Gloves_slick"`, matching `"Gloves_slick"` bounds to sub-centimeter accuracy across all 7 knives and revolver. (Rejected: re-authoring `cs2_gloves_pack.fbx` in Blender — slower and adds a 2.8 MB LFS binary churn when runtime bindpose normalization fixes all 4 models cleanly.)
- 2026-12-09 — Match MSAA sample count on `NoirAimPass` viewmodel depth (`HoverOutlineRenderFeature.NoirAim.cs`):
  - **Root cause**: `_FbtNoirGunDepth` hardcoded `MSAASamples.None` while `gunTarget` (`activeColorTexture`) carries `2×/4×/8×` samples whenever MSAA is enabled in Video Settings, throwing a RenderGraph MSAA sample-count mismatch exception on `"Fbt Revolver Viewmodel"` that aborted the entire frame's RenderGraph execution (hiding the FPS revolver/knife and post/VFX passes).
  - **Fix**: derive `vmDepthDesc` from `renderGraph.GetTextureDesc(gunTarget)` with `msaaSamples = gunTargetDesc.msaaSamples` and `colorFormat = GraphicsFormat.None` (and set `colorFormat = GraphicsFormat.None` on `_FbtNoirXRayDepth`); verified 0 RenderGraph errors across MSAA 1×/2×/4×/8× for `HoverOutlineRenderFeature.SetFirstPersonGun`, `HoverOutlineRenderFeature.SetNoirAim`, `HoverOutlineRenderFeature.SetRendSpace`, and `HoverOutlineRenderFeature.SetSumiE`.
- 2026-12-09 — Halve Billy Red 1 FPS Q damage (`BillyTalents.FirstPersonQDamageMult`, `BillyQ.cs`, `AbilityVisuals.Billy.cs`, `TalentVisuals.Billy.cs`, `PatchNotesPanel.cs`, `BillyFirstPersonTests.cs`):
  - Added `BillyTalents.FirstPersonQDamageMult` (`0.5f`) applied inside `BillyQ.EffectiveAgiMult` (and preserved on parried FPS Q bullets) so Red 1 `0.45` s CD LMB shots deal half damage (`1.175 × AGI` base / `1.35 × AGI` with `BillyTalents.HollowPoint`, `×1.35` headshot) while MOBA `3` s CD `BillyQ` remains untouched (`2.35 × AGI`).
- 2026-12-12 — Hei R vanish storm & hero-agnostic map-hide hook (`HeiR.cs`, `Unit.cs`, `Ability.cs`, `Loadouts.cs`, `hei_abilities.kv.txt`, `UnitViews.HeiR.cs`, `AbilityVisuals.Hei.cs`, `HeiTests.cs`):
  - Added `Ability.IsHiddenFromMapActive` + `Unit.IsHiddenFromMap` (wrapping `Unit.IsHiddenByItem` plus active vanishing abilities) across targeting, collision, protection, capture-zone contesting, enemy vision (`Simulation.IsVisibleToTeam`), HUD/minimap/top-bar, and `UnitViews` mesh hiding while intentionally keeping `FogOfWarView` and `Simulation.HasTeamSight` on `Unit.IsHiddenByItem` so Hei's own team retains vision over his 350 u storm instead of blacking out the caster's screen.
  - Designed `HeiR` (`"hei_r"`, slot R index 5, Combat LVL 2, `1.0` s interruptible cast, `26.0` s CD): after `1.0` s Hei vanishes for `1.65` s (`HeiR.StormCenter` = caster position), unleashing 7 deterministic AoE `350` u magical strikes (`0.65 × AGI` every `0.20` s) plus a converging cross-cut finisher (`1.45 × AGI` + `0.35` s stun) before reappearing at `HeiR.StormCenter`. Every strike resolves directional `Simulation.ResolveDefense` from `HeiR.StormCenter` so enemies can counterplay by dodging out of `350` u or blocking/parrying.
  - Staged `UnitViews.HeiR.cs` in Hei's obsidian-shadow + electric-cyan palette: `1.0` s shadow-cloak & glowing-dagger gathering stance + expanding `350` u ground vortex & double wire-electric perimeter ring; vanish afterimage + `blackblink.mdx`; per-strike 3D-tilted `HeiShadowFx.shader` crescent slashes, `akiha claw c2_hei.mdx`, `zhanji-blue-shu.mdx`, `az_zeusking_impact-black.mdx`, `hit-blue-shandian.mdx`, blink chords, fleeting phantom Hei silhouettes (`UnitViews.SpawnIkkiAfterimage`), and victim shock cages; triple-arc X-cut finisher and shadow reappearance. (Rejected: putting `HeiR` checks directly in `Unit.cs`/`UnitViews.cs`; stripping caster vision during R; randomizing strike hitboxes inside `350` u so enemies visibly inside the ring could dodge by RNG.)
- 2026-12-12 — Hei yellow talents: Fake Death (`HeiTalents.FakeDeath`, D) & Phantom Storm (`HeiTalents.PhantomStorm`, R) (`HeiTalents.cs`, `HeiD.cs`, `HeiR.cs`, `HeiModifiers.cs`, `SimEvent.cs`, `SimulationState.cs`, `SimulationOrders.cs`, `Modifier.cs`, `Unit.cs`, `DuelTopBar.cs`, `ScoreboardPanel.cs`, `UnitViews.HeiR.cs`, `TalentVisuals.Hei.cs`, `AbilityVisuals.Hei.cs`, `HudModifiers.Hei.cs`, `HeiTests.cs`):
  - **Fake Death (Yellow 2, `HeiTalents.FakeDeath` = 9)**: switches `HeiD` from pure passive to active (`Ability.IsPassiveFor` = false) with `4.0` s arm / `20.0` s CD; intercepting enemy damage (`HeiD.TryInterceptDamage` + `HeiD.BlocksSameTickCounterHit`) dispels debuffs, emits `SimEventKind.FakeHeroKilled` (enemy-only kill feed row in `ScoreboardPanel`), applies `InvisibleModifier` + `HeiFakeDeathModifier` (`Modifier.FakesDeathToEnemies` -> `Unit.AppearsDeadToEnemies` greys out enemy `DuelTopBar` portrait until stealth breaks or True Sight reveals Hei, `+25%` MS for `3.5` s), spawns an authentic `"death"` corpse (`UnitViews.HeiR.cs`), and leaps Hei `360` u away from the attacker in invisibility.
  - **Phantom Storm (Yellow 3, `HeiTalents.PhantomStorm` = 10)**: `HeiR.OnOwnerTookDamage` and `HeiR.OnOwnerStunned` cleanse stuns and call `Simulation.ForceCompleteCast` so R vanishes immediately if attacked/stunned during its `1.0` s cast; enables optional unit targeting (`Ability.AllowsOptionalUnitTarget`, `650` u range) locking all 7 strikes + finisher onto the chosen target across movement (ending early if target dies); and applies `HeiRStormSlowModifier` (`-45%` MS for `1.20` s) on every hit.
- 2026-12-12 — Hei F skillshot dagger & 3D braided steel-wire web (`HeiF.cs`, `HeiWebTrapModifier` in `HeiModifiers.cs`, `Loadouts.cs`, `hei_abilities.kv.txt`, `UnitViews.HeiF.cs`, `UnitViews.HeiFx.cs`, `AbilityVisuals.Hei.cs`, `HudModifiers.Hei.cs`, `HeiFTests.cs`):
  - Wired `HeiF` («Стальная паутина») to slot F (ability index 6, Combat LVL 2, `0.20` s cast, `18` s CD): throws a linear skillshot dagger (`760` u range, `1950` u/s speed, `72` u radius, `ProjectileParams.StopOnTerrain`) rendered via shared `UnitViews.SyncHeiDaggerProjectiles`; hitting an enemy deals `0.35 × AGI` and triggers 5 rapid pentagram-order blinks (`0.085` s interval) around that victim without invulnerability (damage lands and stuns/kills/teleport-locks abort an unfinished weave and immediately release the unlocked `HeiWebTrapModifier`), anchoring each stake onto nearby buildings/walls (`380` u search, `175–265` u height), street props (`MapNavGrid.Props`), or open asphalt (`235` u) while keeping Hei's own blink spots on walkable nav.
  - Stored the 5 3D anchor points on `HeiWebTrapModifier` (debuff-dispellable `2.20` s root blocking movement, dashes, and teleports via `Modifier.MoveSpeedAbsolute` = 0 + `Modifier.DisablesTeleport` without setting `Modifier.Anchors`, so Hei can chain Q/W/R stuns over the trap). Upgraded `UnitViews.HeiF.cs` from flat glowing lines to a single combined 3D braided-steel tube mesh (`UnitViews.GetHeiSteelCableMaterial`, 20 tubes: 5 spokes from dagger hilts to staggered torso heights + 5 pentagram chords + 2 concentric inward-dipped spider-web rings with spring twang physics), 5 metallic 3D daggers (`UnitViews.GetHeiHookSteelMaterial`), 3 crisscrossed thin steel torso wraps, and staggered travelling electric pulses instead of noisy constant full-length zigzags.
- 2026-12-12 — Hei shadow cloak & fake-corpse polish (`HeiShadowFx.shader`, `UnitViews.HeiShadow.cs`, `HeroTranslucent.shader`, `UnitViews.HeiR.cs`):
  - Attached and initialized `Bodygroups` on fake-corpse clones (`UnitViews.SpawnHeiFakeCorpse`) before playing `"death"` so baked `"Bodygroup"` AnimationEvents never warn.
  - Blended lower pleated coat normals (`y < 1.15`) toward a cylindrical macro silhouette normal in `HeiShadowFx.shader` Mode 0, hid the ground shadow pool/wisps while stealth translucency is active (`UnitViews.HeiShadow.cs`), and tightened `HeroTranslucent.shader` stealth Fresnel so Hei's pleated trenchcoat matches his upper torso smoothly in motion.
  - Triggered Hei's `"spell_4"` SS landing pose early on near-ground descent after `HeiW` (`UnitViews.TryStepHeiNearGroundLanding`, `<= 165` u gliding / `<= 300` u diving, suppressing `"spell_2"` leg offsets during landing crouch) so touchdowns blend smoothly into the landing crouch instead of snapping at ground contact.
- 2026-12-12 — Hei T («Прикосновение Контрактора») close-range bare-palm execution finisher (`HeiT.cs`, `HeiW.cs`, `Loadouts.cs`, `hei_abilities.kv.txt`, `hei.kv.txt`, `AbilityVisuals.Hei.cs`, `AbilityVisuals.cs`, `UnitViews.HeiT.cs`, `UnitViews.HeiPose.cs`, `UnitViews.Hei.cs`, `HeiTTests.cs`):
  - Wired `HeiT` as a base T ability on `Loadouts.Hei` (ability index `7`, slot T, Combat LVL `2`, `0.08` s cast, `26.0` s CD) leaving Yellow 4 free: `420` u point-targeted lunge (`2200` u/s, `StopOnHit = true`) usable directly from mid-air `HeiW` flight via `HeiT.TryInterceptCast` (capturing `HeiT.LaunchHeight` for a diagonal plunge via `Ability.UnitHeight`).
  - On contact, spaces Hei cleanly at arm's length (`130` u `HeiT.ContactOffset`, nav-clamped, zero torso overlap) in bare-palm contact (`0.45 × AGI` contact shock + stun, respecting `Simulation.WasHitCountered`) and holds for `0.38` s (`0.26` s if target has `HeiWireTetherModifier` or `HeiWebTrapModifier`) while vulnerable to stuns/interrupts/break-range (`340` u). Detonation shatters all-damage barriers (`Unit.AbsorbBarrierDamage`), deals missing-HP execution damage (`2.35–5.35 × AGI` peaking at `<= 25%` HP, `+0.65 × AGI` when conductive), applies `0.45` s stun + `240` u knockback, upgrades to LVL `3` against conductive targets, and restores `+1` `HeiW` charge on conductive detonation or lethal kill (`HeiW.RestoreOneCharge`).
  - Staged `UnitViews.HeiT.cs` + `UnitViews.HeiPose.cs` with `spell_4` coil cast, `spell_2` low bare-palm lunge + `li_shuwen_q_dash.mdx`, continuous single-clip `spell_1` bare-hand windup & strike (`f=6 → 18.5` during hold synced to `HeiT.HoldProgress`, continuing seamlessly through `f=20` impact into `f=22..45` recovery to `stand` with dagger hidden throughout), `file00005412.mdx` palm orb + cyan `vespa_spear_lightning_yellow.mdx` hand crackle, directional cyan `li_shuwen_t_blast.mdx` / `li_shuwen_t_jab_rings.mdx` + `file00002634.mdx` / `hit-blue-shandian.mdx` detonation, and `huifuhudun_shousun.mdx` barrier shatter. (Rejected: locking `HeiT` behind Yellow 4 before Polygon playtesting; granting invulnerability during the palm hold; cutting from `spell_1` into a second `attack_2` slash after detonation; hand-to-target `LineRenderer` arcs that clipped through Hei's head during `spell_1` windup.)
- 2026-12-13 — Hei Q steel cable leash & F-web rip + Hei G combo «Ночь Чёрного Жнеца» (`HeiQ.cs`, `HeiF.cs`, `HeiW.cs`, `HeiW.Tow.cs`, `HeiModifiers.cs`, `HeiCombo.cs`, `Ability.cs`, `MapProp.cs`, `Items.cs`, `Modifier.cs`, `Loadouts.cs`, `SimulationOrders.cs`, `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `hei_abilities.kv.txt`, `hero_relics.kv.txt`, `FogOfWarView.cs`, `GameHud.cs`, `HeroPanel.Slots.cs`, `UnitViews.HeiQ.cs`, `UnitViews.HeiWire.cs`, `UnitViews.HeiFx.cs`, `UnitViews.HeiCombo.cs`, `UnitViews.Hei.cs`, `AbilityVisuals.Hei.cs`, `AbilityVisuals.cs`, `HudModifiers.Hei.cs`, `ItemVisuals.cs`, `CodexCatalog.cs`, `HeiComboTests.cs`):
  - **Hei Q steel cable instead of dagger + 3 s anti-retreat leash + F-web rip + unified cable VFX across Q/W/F/R**: extended `HeiQ.TetherDuration` (`2.5 → 3.0` s) and added a serialized anti-retreat cable leash on `HeiWireTetherModifier` (`Modifier.DisablesTeleport` = true, `HeiWireTetherModifier.LeashRadius` initialized to hit distance clamped by `HeiQ.MinLeashRadius` = `240` u, enforced in `HeiQ.FollowAfterDashes` on authority: clamps victim movement onto walkable nav perimeter, interrupts outward dashes/knockbacks, tightens slack down to `240` u as Hei closes in, and expands cleanly on Hei's own retreat so walking backward never becomes a free drag without Q2/`HeiW` tow). `HeiQRecast` and `HeiW.Tow.cs` strip `HeiWebTrapModifier` (aborting any unfinished `HeiF` weave via `HeiF.AbortWeaveIfTargeting` and emitting `HeiQ.CueWebRip`) before applying pull/tow so Hei cleanly pulls victims out of his own F web without rubberbanding back to `HeiWebTrapModifier.Center`. Visually removed the flying dagger & embedded chest dagger from Q (leaving Hei's hand dagger visible during Q shots; flying dagger stays on `HeiF` only), and unified every Hei cable & wire effect onto the same dark high-contrast gunmetal-chrome 3D braided steel cable (`UnitViews.HeiWire.cs`) + FoW-masked `HeiElectricArc.shader` (`zap2x4` / `az_lightning4x4` / `elecsparks_bw_2x2`) textured surges & impact snaps: `UnitViews.HeiQ.cs` (procedural 3D barbed steel snare dart, 2 crisscrossed 3D braided steel torso wrap tubes + 3D steel cinch clasp, cable surges, victim Fresnel rim flash, `AbilityVisual.HeiQShockJoltFx` & `AbilityVisual.HeiQDischargeRingFx`), `UnitViews.HeiWire.cs` + `UnitViews.Hei.cs` (W grapple cable dual `zap2x4` surges on launch/bite/re-chain/tow, `elecsparks_bw_2x2` + `az_lightning4x4` anchor bite spark, and tow yank snaps), `UnitViews.HeiFx.cs` (F flying dagger world-space 3D braided steel trailing wire + dual `zap2x4` ribbons + tip spark, removing flat `LineRenderer` wire and Vespa jellyfish), `UnitViews.HeiF.cs` (3 real 3D braided steel torso bind coils, spoke & outer-ring `zap2x4` surges, torso coronas, victim Fresnel rim, and electric snaps on stakes/lock/dissolve), and `UnitViews.HeiR.cs` (Yellow 3 target-lock tether upgraded to `zap2x4` ribbon). (Rejected for cable visuals: flat `LineRenderer` cyan snare hoops/rings/tethers, spinning flat tip coils, directional spear trails on flying wires, near-invisible petal dots, and untextured `LineRenderer` shock cages.)
  - **Hei G combo «Ночь Чёрного Жнеца» (`HeiCombo`, `ItemId.HeiRelic`, `HeiBlackoutModifier`)**: wired `HeiCombo` to slot G (ability index `8`, `0.35` s cast, `180` s CD, `Ability.UsableInBuyPhase` = true) unlocked by `ItemId.HeiRelic` in Rounds mode (activating immediately for `30` s when `!RoundState.Enabled` in bare sandbox). In Rounds mode, casting is restricted to Buy Phase (`RoundState.InBuyPhase`) and activates immediately for the entire **current** round (removing deferred next-round arming so Hei can trigger the blackout directly during Buy Phase without waiting a round): (1) forces Fuyuki night lighting via hero-agnostic `Ability.ForcesNightSkyActive` / `Simulation.IsNightForced` -> `GameHud` drives `MapSky` to `"night"` with dimmed `MapSky.SetNightLampScale` (`0.28×`) brownout streetlights; (2) electrifies conductive map props (`MapPropDef.IsConductiveKind`: `MapPropKind.StreetLamp`, `MapPropKind.VendingMachine`, `MapPropKind.Car`, plus `MapPropKind.TrashBin`/`MapPropKind.Hydrant`/`MapPropKind.Manhole` when active) via `Ability.ElectrifiesConductivePropsActive` / `Simulation.AreConductivePropsElectrified`, shocking nearby enemies outside Buy Phase (`+155` u beyond prop radius, `0.75 × AGI` magical + `0.22` s stun, `2.5` s per-prop & `1.4` s per-target ICDs, rendered in `UnitViews.HeiCombo.cs` + `UnitViews.HeiPropElectric.cs` using dedicated FoW-masked additive flipbook shader `Assets/Fbt/View/Resources/HeiElectricArc.shader` sampling imported WC3 anime lightning sheets `zap2x4`, `az_lightning4x4`, `elecsparks_bw_2x2` anchored to real 3D mesh bounds & pole/head anchors from `MapPropViews`, razor-thin cyan metallic Fresnel rim via `HoverOutlineRenderFeature.StatusDrawEntry`, depth-projected FoW-masked asphalt glow & thin dashed shock-radius decal via `HoverOutlineRenderFeature.GroundDecalEntry`, and dual forked `zap2x4` lightning ribbons + shockwave/jolt VFX on zap); (3) removes `HeiW` charge limits via `HeiW.HasUnlimitedCharges` (showing `∞` in `HeroPanel.Slots.cs` for `maxCount < 0`); and (4) strips shared ally vision from enemies and caps enemy personal vision to `500` u via hero-agnostic `Ability.IsolatesEnemyVisionActive`, `Simulation.IsVisionIsolated`, `Simulation.HasSightFor`, `Simulation.HasTrueSightFor`, `Simulation.IsVisibleTo`, `HeiBlackoutModifier` (undispellable HUD indicator), `FogOfWarView` personal-only stamping (skipping allies, wards, base spawn, and capture zone, with denser `0.90` blackout shroud), and migrated viewer-aware Core/View visibility checks. Extinguished unseen `MapNightLight` point lights (`FogOfWarView.SampleSmoothVisibility` in `MapSky`), emissive `URP/Lit` lamp glow clones (routed through `FuyukiBuilding.shader`), and shader point-light/emission bleed inside Fog of War (`FbtMapCommon.hlsl`, `FuyukiDecal.shader`) so streetlamps, windows, and fountains never glow through fog. (Rejected: untextured polygonal `LineRenderer` zigzags, floating `LineRenderer` hazard rings that bled over fog, and directional spear-trail VFX on stationary props — looked artificial and cluttered; hiding teammates' own blips in fog — user explicitly defined personal vision as not seeing what allies see; dragging tethered enemies on Hei's normal walk — would undercut Q2 pull and W tow; shocking during Buy Phase cages.)
- 2026-12-13 — Hei Q prop pulling & temporary electrification, base W = 1 charge, and Red 1 & Red 2 talents (`MapProp.cs`, `Ability.cs`, `SimEvent.cs`, `SimulationProps.cs`, `SimulationProps.Electrified.cs`, `SimulationProjectile.cs`, `SimulationOrders.cs`, `Talents.cs`, `Modifier.cs`, `HeiTalents.cs`, `HeiModifiers.cs`, `HeiQ.cs`, `HeiCombo.cs`, `HeiR.cs`, `HeiW.cs`, `HeiW.Anchor.cs`, `HeiW.AirCombo.cs`, `hei_abilities.kv.txt`, `ContractTargetPanel.cs`, `GameHud.cs`, `PlayerInput.cs`, `PlayerInput.Overlays.cs`, `PlayerInput.Grapple.cs`, `MapPropViews.cs`, `PredictedEventFilter.cs`, `UnitViews.cs`, `UnitViews.Events.cs`, `UnitViews.HeiQ.cs`, `UnitViews.HeiCombo.cs`, `UnitViews.HeiPropElectric.cs`, `UnitViews.HeiR.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiPose.cs`, `UnitViews.HeiAirCombo.cs`, `HudModifiers.cs`, `HudModifiers.Hei.cs`, `AbilityVisuals.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `PatchNotesPanel.cs`, `HeiTests.cs`, `HeiComboTests.cs`):
  - **Hei Q street-object latching, pulling & temporary electrification (`SimulationProps.Electrified.cs`, `HeiQ.cs`, `MapPropViews.cs`, `UnitViews.HeiPropElectric.cs`)**: doubled Q cable & pull speeds (`HeiQ.Speed` `4400`, `HeiQRecast.PullSpeed` `4800` with `0.08–0.22` s clamp, `HeiQRecast.PropPullSpeed` `3700`); added hero-agnostic `Ability.EnablesProceduralMapClutter` (enables street clutter without triggering Metal Bat's melee proximity rings), `Ability.OnProjectilePropHit`, `MapPropDef.IsPullableKind` (`MapPropKind.Car`, `MapPropKind.VendingMachine`, `MapPropKind.Bench`, `MapPropKind.TrashBin`, `MapPropKind.Tire`, `MapPropKind.Crate`, `MapPropKind.Hydrant`, `MapPropKind.Cone`), `SimEventKind.PropShocked`, and snapshotted `Simulation.ElectrifiedProps` / `Simulation.ElectrifyMapProp`. `HeiQ` stops on pullable/conductive props (skipping trees & flat manholes), electrifies the hit object for `6.0` s (`+155` u reach, `0.75 × AGI` magical + `0.22` s stun every `2.0` s / `1.4` s target ICD), and tethers pullable props for `3.0` s so `HeiQRecast` yanks them toward Hei (`3700` u/s skid-slide, heavy props `1.25 × AGI` + `0.55` s stun, light props `0.95 × AGI` + `0.35` s stun, refreshing `6.0` s electrification on landing and turning moved props into live `HeiW` anchors). Generalized `UnitViews.HeiCombo.cs` + `UnitViews.HeiPropElectric.cs` and `MapPropViews` flying visual lookup so moving and landed electrified props display the same `HeiElectricArc.shader` arcs, cyan Fresnel rim, and FoW-masked ground shock decals outside G combo.
  - **Hei talent tree (`TalentCatalog.HeiTree`) & Red 1 «Тень Контрактора» (`HeiTalents.ShadowInfiltration`, `HeiR.cs`, `HeiShadowExitHasteModifier`, `ContractTargetPanel.cs`)**: added `TalentCatalog.HeiTree` (4 non-exclusive Yellows + 2 mutually exclusive Reds) and hero-agnostic `IEnemyHeroPickerAbility` + `Ability.UsableInBuyPhaseFor`. During Buy Phase (or bare sandbox), pressing R with Red 1 opens the shared enemy-hero picker modal across Fog of War; selecting an enemy merges Hei into their optical shadow (`IPassiveStatsAbility.GrantsCamouflage` → Li Shuwen's `HeroTranslucent.shader` Chameleon cloak, unclickable/collisionless, True Sight counterplay slowing follow/turn and breaking shadow on enemy damage/stun). Outside Buy Phase, pressing R again (`AbilityVisual.HeiRShadowExit`) bursts out with a `320` u LVL `2` 360° circular slash (`2.45 × AGI` magical + `0.35` s stun) and applies `HeiShadowExitHasteModifier` (`700` MS ignoring slows for `1.5` s).
  - **Base `HeiW` = 1 charge & Red 2 «Воздушная расправа» (`HeiTalents.SkyReaper`, `HeiW.cs`, `HeiW.Anchor.cs`, `HeiW.AirCombo.cs`, `HeiAirComboModifier`, `UnitViews.HeiAirCombo.cs`)**: lowered base `HeiW` max charges from `3` to `1` (`4.0` s restore); Red 2 grants `+1` max charge (`2` total, immediate `+1` on unlock via `HeiTalents.OnTalentsChanged`), enables grappling onto living allied heroes and visible targetable enemies (`IGrappleAnchorAbility.CanGrappleUnits` / `IGrappleAnchorAbility.ResolveUnitAnchor` tracking moving targets via `HeiW.AnchorUnitId`, tightening enemy release radius to `95` u so direct enemy grapples feed cleanly into the grab), and during `HeiGrappleState.Pulling`/`HeiGrappleState.Gliding` grabs a collided enemy (`135` u radius, LVL `2` `Simulation.ResolveDefense`), launches them skyward (`480` u peak over `0.30` s), delivers `4` alternating mid-air blade slashes (`0.55 × AGI` each), holds a `0.18` s apex beat, and plunges down together over ~`0.40` s (`-850` u/s initial, `-1650` u/s² accel, `-1850` u/s cap) in the SS `"spell_4"` dive pose for a joint `260` u ground slam (`1.15 × AGI` to victim, `0.85 × AGI` AoE, `0.65` s stun).
- 2026-12-13 — Solo-mode G/R buy-phase bypass (`RoundState.HasNoBuyPhase`) & Hei T staging/VFX overhaul (`RoundState.cs`, `HeiCombo.cs`, `HeiR.cs`, `HeiT.cs`, `hei_abilities.kv.txt`, `UnitViews.HeiT.cs`, `UnitViews.Hei.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `HeroVisuals.cs`, `HeiComboTests.cs`):
  - **Solo/Polygon G & Red 1 R without Buy Phase (`RoundState.HasNoBuyPhase`)**: `GameNet.StartQuickPlay` starts a round-enabled match with `buyTime: 0f` and `RoundState.NoTimeLimit = true`, so checking `!RoundState.Enabled || RoundState.InBuyPhase` blocked `HeiCombo` and Red 1 `HeiR` in solo mode. Added `RoundState.HasNoBuyPhase` (`!Enabled || BuyTimeDuration <= 1e-4f || NoTimeLimit`): in solo/no-buy-phase modes `HeiCombo` casts anytime (running `30` s `HeiCombo.SandboxDuration` without marking `HeiCombo.UsedThisRound`) and Red 1 `HeiR.UsesEnemyHeroPicker` opens anytime while real multiplayer matches (`BuyTimeDuration > 0 && !NoTimeLimit`) stay strictly Buy-Phase gated.
  - **Hei T `HeiElectricArc.shader` VFX overhaul aligned to `spell_1` (`HeiT.cs`, `UnitViews.HeiT.cs`)**: kept the original `"spell_1"` bare-palm windup/strike staging (`f=6 → 18.5` hold at `130` u `HeiT.ContactOffset`, continuing through `f=20` solar-plexus impact into `f=22..45` low recovery) and rebuilt all VFX around that exact swing: removed legacy `LineRenderer` shock cages/bursts, Vespa jellyfish VFX, and borrowed Li Shuwen qi blast/dash MDX; during windup, split `HeiElectricArc.shader` arcs into two clean nodes (right upper-arm → bare palm surge + orb/corona on Hei with zero lines clipping through his head, and torso-wrapping arcs + grounding bolt + victim Fresnel overcharge rim via `HoverOutlineRenderFeature.StatusDrawEntry` + FoW-masked asphalt glow via `HoverOutlineRenderFeature.GroundDecalEntry` on the stunned victim at `f=20` impact height); on detonation, added a `spell_1`-aligned obsidian-cyan palm-whip slash arc, directional through-body exit lightning jets, and a razor-sharp skyward thunderbolt on Conductive LVL `3` / lethal execute. (Rejected: swapping the clip to `"spell_3"`; thick vertical lightning pillars that obscured the victim silhouette.)
- 2026-12-13 — Hei Red 1 directional shadow-exit dash, custom procedural Q2 cable-yank animation, and full Hei VFX/kit audit fixes (`HeiTalents.cs`, `HeiR.cs`, `HeiCombo.cs`, `HeiD.cs`, `HeiE.cs`, `HeiF.cs`, `HeiW.Anchor.cs`, `HeiW.AirCombo.cs`, `HeiQ.cs`, `HeiT.cs`, `Talents.cs`, `HeiShadowFx.shader`, `UnitViews.HeiPose.cs`, `UnitViews.HeiFx.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiR.cs`, `UnitViews.HeiQ.cs`, `UnitViews.HeiT.cs`, `UnitViews.HeiCombo.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `HeroVisuals.cs`, `HudModifiers.Hei.cs`, `PatchNotesPanel.cs`, `HeiComboTests.cs`):
  - **Red 1 R («Тень Контрактора») enter-shadow sink, ally-only Contractor mark & compact AoE-burst exit dash (`HeiTalents.cs`, `HeiR.cs`, `UnitViews.HeiShadow.cs`, `UnitViews.HeiR.cs`, `UnitViews.HeiPose.cs`, `HudModifiers.cs`, `HudModifiers.Hei.cs`, `HeroPanel.Slots.cs`, `HeroPanel.MasterAndTooltips.cs`, `UnitBars.Effects.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`)**: replaced optical-camouflage stalking behind the host with a `0.55` s enter-shadow crouch/sink animation (`HeiR.ShadowEntering`, `"spell_4"` + downward "Bip01" sink into ground shadow pool + upward coat billow + wisps at Hei's departure spot) before vanishing from the map (`Unit.IsHiddenFromMap` tracking `host.Position` 1:1) and placing the overhead procedural Contractor mask sigil + rotating cyan halo + ground shadow aura + HUD mark **strictly for Hei & Hei's allies** (viewer-team gated in both `UnitViews.HeiShadow.cs` and `HudModifiers.Collect`, with zero host-side VFX/audio for enemies). Recasting R outside Buy Phase bursts out with an immediate `230` u origin AoE slash (deduplicated via `dash.hitIds`) + compact `280` u pass-through dash toward the cursor (`1550` u/s so Hei stays in follow-up range, `185` u hit radius, `StopOnHit = false`, `DashTerrainMode.Stop`, LVL `2`, `2.45 × AGI` magical + `0.35` s stun + Yellow 3 slow + `700` MS for `1.5` s via `HeiShadowExitHasteModifier`), playing `"attack_2"` strike animation (including live pose on dash afterimages) and wide 360° AoE obsidian-cyan slash/shockwave VFX. Also silenced normal `HeiW.CueLand` / `HeiW.CueTowRelease` landing clack audio while keeping heavy slam SFX on SS (`HeiW.CueSlamLand`).
  - **Auto-tow of Q-tethered enemies & props in W, unified ground/air Q2 pull+spin-throw, low-anchor ground W pull & Hei D VFX cleanup (`MapProp.cs`, `SimulationProps.cs`, `HeiQ.cs`, `HeiW.cs`, `HeiW.Anchor.cs`, `HeiW.Tow.cs`, `HeiW.SpinThrow.cs`, `HeiW.AirCombo.cs`, `MapPropViews.cs`, `UnitViews.HeiPose.cs`, `UnitViews.HeiWire.cs`, `UnitViews.HeiQ.cs`, `UnitViews.HeiR.cs`, `UnitViews.Hei.cs`, `HeroVisuals.cs`, `AbilityVisuals.Hei.cs`)**:
    - **Low-anchor W pull without takeoff**: `HeiW.Anchor.cs` preserves real prop heights (`>= 45` u instead of inflating low props to `160` u); anchors below `210` u (`2.1` m — hydrants, cones, trash bins, benches, crates, tires, cars, vending machines, grounded units) set `HeiW.IsGroundPulling`, pulling Hei horizontally along the ground (`UnitHeight == 0`, crouch-glide `"spell_4"` + right arm aligned to wire, sliding out smoothly into `HeiGrappleState.Sliding` with zero vertical takeoff or vault), while anchors `>= 210` u (buildings, streetlamps, trees) keep full 3D aerial flight.
    - **Unified ground & mid-air Q2 pull + spin-throw (`HeiGrappleState.GroundSpin`, `HeiW.SpinThrow.cs`)**: `HeiQRecast` is always ground-point targeted (`HeiW.TowThrowMaxRange` = `1050` u, `HeiW.TowThrowImpactRadius` = `180` u, `Ability.ClampAreaCenter` → `HeiW.PreviewAirThrowPoint`). On the ground (or during `HeiW.IsGroundPulling`), Q2 reels distant tethered enemies (`0.25 × AGI` yank + `HeiQRecast.RipFromHeiWeb` + defense/counter check) or electrified props (damaging enemies along the pull lane) straight in with the two-handed tug-of-war pose (`HeiW.TowSpinReelActive`), then flows directly into the upright `0.54` s 1-revolution hammer-throw whirl (`240–460°` closest to `375°`) and flings them dead-center into `HeiW.TowSpinAimPoint` (`+0.50 × AGI` on release = `0.75 × AGI` total, wall-slam `+0.65 × AGI` + `0.55` s stun, bowling & `180` u landing AoE `0.85 × AGI` + `0.45` s stun; electrified `HeiQRecast.VariantAirThrow` prop arc with `DynamicMapProp.PeakHeight` serialized for `DynamicPropState.InFlight`, `0.0000` m release continuity, world-Z trajectory over canals/stairs, and electric meteor trail). In aerial W, `HeiW` still auto-tows Q-tethered enemies/props and Q2 whirls them mid-air with suspended `HeiGrappleState.Gliding` hang-time.
    - **Hei D Fake Death VFX cleanup**: removed `"particles/main/vfx/vfx_hit_red.vpcf"` from `HeiD.CueFakeDeath` in `UnitViews.HeiR.cs` and Hei's precache in `HeroVisuals.cs`.
  - **Snapshot `SimEventKind.PropShocked` fix, silent `HeiD`, and full Hei audit cleanup (`SimulationState.cs`, `UnitViews.HeiR.cs`, `HeiShadowFx.shader`, `UnitViews.HeiFx.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiT.cs`, `Talents.cs`, `HeroVisuals.cs`)**: fixed `"Bad event."` snapshot deserialization failure on `SimEventKind.PropShocked` in `SimulationState.cs` (serializing 32-bit `propId`, 16-bit `victimId`, and `Position`); removed all audio from `HeiD` Fake Death per user feedback; added `_FbtFowTex` Fog-of-War masking to `HeiShadowFx.shader`; removed all remaining legacy `LineRenderer` electric cages/bursts/blink bolts, deprecated flower-dot wrap VFX, and Vespa jellyfish blade charge (migrated `HeiE` ambush blade charge & blink trace to FoW-masked `HeiElectricArc.shader`); trimmed overstacked R finisher layers and duplicate Q prop-hit snaps; eliminated `Time.unscaledTime` pause jitter; added missing Q/W/E/F/G audio; fixed `HeiGrappleState.AirSlamDive` downward pitch, `HeroVisuals.cs` precache, broken `"Hud/Hei/*"` icon paths, disabled 9 placeholder nodes on `TalentCatalog.HeiTree`; fixed 7 Core bugs (Q+G prop double-shock & camouflaged-target shock in `HeiCombo`, `HeiD` Fake Death cancelling `HeiF`/`HeiT`/`HeiE`, `HeiF` validating live prop anchors & vanished weave victims, Yellow 3 `HeiR` cross-zone/vanished teleport guard, short-range Red 2 `HeiW` AirCombo grab & `MasterState.LenLastStand` grapple, `HeiE` cancelling `HeiW` slide / reach-gated hit cues / round reset, `HeiQRecast` defaults & `HeiW.RestoreOneCharge(caster)`).
- 2026-12-13 — Hei cooldown tuning, SkyReaper snatch-toss-slash & yaw-snap fix, R Yellow 3 + Red 1 combat split & pre-exit flurry, and Yellow 4 «Сеть клинков» (`Ability.cs`, `Modifier.cs`, `SimulationOrders.cs`, `SimulationItems.Deployables.cs`, `Loadouts.cs`, `Talents.cs`, `hei_abilities.kv.txt`, `HeiTalents.cs`, `HeiModifiers.cs`, `HeiR.cs`, `HeiW.AirCombo.cs`, `HeiDaggerNetwork.cs`, `HeiQ.cs`, `HeiW.cs`, `HeiE.cs`, `HeiF.cs`, `HeiT.cs`, `PlayerInput.cs`, `PlayerInput.Overlays.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiAirCombo.cs`, `UnitViews.HeiPose.cs`, `UnitViews.HeiR.cs`, `UnitViews.HeiDaggerNet.cs`, `HudModifiers.Hei.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `PatchNotesPanel.cs`, `HeiTests.cs`, `HeiComboTests.cs`, `HeiTalentsTests.cs`):
  - **Base cooldowns & default `HeiF`**: tuned cooldowns to Q = `12` s, W charge restore = `15` s, E = `15` s, R = `42` s, F = `25` s (kept unlocked in Hei's base skillset), T = `40` s.
  - **SkyReaper (Red 2) yaw-snap fix & snatch-toss-slash choreography (`HeiW.AirCombo.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiAirCombo.cs`, `UnitViews.HeiPose.cs`)**: fixed the video bug where Hei swung backwards during `HeiGrappleState.AirSlash` (airborne turn-rate override capped yaw to `580°/s` while `HeiGrappleState.AirSlash` blinked 180° every `0.13` s without bumping `Unit.LastTeleportTick`, and `HeiW.CurZ` sampled ground at the blink corner instead of `HeiW.AirComboTargetZ`): added `Unit.LastTeleportTick` on every blink-slash, enabled instant turn snapping & zeroed bank/pitch angles during `HeiGrappleState.AirSlash`, anchored world-Z to `HeiW.AirComboStartZ`/`HeiW.AirComboTargetZ`, and rebuilt air-carry (`0.44` s) into a snatch-climb (`0.00–0.28` s to `+380` u) followed by an upward open-air toss (`0.28–0.44` s, `HeiW.CueAirToss`, tossing victim to `+530` u while Hei brakes back & coils to pounce), `4` zigzag lightning-chord mid-air slashes (`0.145` s), and the joint ground slam.
  - **Reworked Yellow 3 (`HeiTalents.PhantomStorm`) & Red 1 (`HeiTalents.ShadowInfiltration`) (`HeiR.cs`, `Ability.cs`, `PlayerInput.cs`, `UnitViews.HeiR.cs`)**: replaced Yellow 3's old damage-pop & slow with `0.8` s `Ability.CastTimeFor`, `Ability.IgnoresStunDuringCast`, `450` u optional enemy target lock, and `1.30×` faster R storm strikes & duration (`HeiR.EffectiveStormSpeed`). Made Red 1 usable directly outside Buy Phase (keeping `IEnemyHeroPickerAbility` strictly for `RoundState.InBuyPhase`): added hero-agnostic `Ability.OptionalUnitTargetRangeFor` so R on self/ground always casts normal R, R on an enemy within `450` u with Yellow 3 casts targeted R storm, and R on a visible enemy beyond `450` u (or at any range without Yellow 3) enters `HeiR.ShadowEntering` -> `HeiR.ShadowActive`; recasting R now runs `HeiR.ShadowBursting` (`5` rapid R strikes at `0.32 × AGI` in a compact `230` u vortex around the host) before bursting out (`1.25 × AGI` AoE + `0.35` s stun + `280` u dash + `700` MS for `1.5` s).
  - **New Yellow 4 «Сеть клинков» (`HeiTalents.DaggerNetwork` = 11, `HeiDaggerNetwork.cs`, `HeiDaggerWireSlowModifier`, `UnitViews.HeiDaggerNet.cs`)**: added hero-agnostic `IAttackMoveGroundAbility` and `IRangedBasicAttackAbility.IsRangedBasicAttackActive` (keeping `SimulationOrders.cs`, `PlayerInput.cs`, and `PlayerInput.Overlays.cs` hero-isolated). Grants `5` rechargeable electric dagger charges (`7` s restore) thrown via ground Attack-Move (exact spot, up to `760` u) or direct enemy auto-attack (`1.0 × AGI` + plants at impact, falling back to melee at `0` charges); planted daggers (`16` s, cap `5` FIFO) electrify a `110` u node and automatically stretch braided-steel + `HeiElectricArc.shader` wires to every other planted dagger within `560` u (`HeiDaggerNetwork.CanLinkDaggers`), letting Hei sketch custom shapes with live ground `560` u link-boundary rings (subtle cyan idle, bright cyan/amber-red cursor wire previews when Attack-Move is armed) and HUD charge counter (`HudModifiers.Hei.cs`). Enemies crossing wires (`56` u half-width) or nodes (`UnitHeight < 95` u) suffer `-72%` slow (`0.55` s, **no micro-stun**) and `0.45 × AGI` magical shock every `0.40` s (also conductive for `HeiT.IsConductiveTarget`).
- 2026-12-13 — Port WC3 `jo_fbt` Kaleidoscope (`ItemId.Kaleidoscope`, `KaleidoscopeModifier`, `kaleidoscope.kv.txt`, `Items.cs`, `BlackMarketState.cs`, `ItemModifiers.cs`, `Modifier.cs`, `SimulationItems.cs`, `GameNet.cs`, `PredictedEventFilter.cs`, `ItemVisuals.cs`, `UnitViews.Items.cs`, `UnitViews.Events.cs`, `HudModifiers.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `KaleidoscopeTests.cs`):
  - **Source reference**: WC3 I02Z / A0CM («Калейдоскоп», Ceremonial Robe) in `jo_fbt` `war3map.j` (Kaleidoscope action/timer & +15% damage-taken triggers).
  - **Economy & shop**: placed alongside the other WC3 Ceremonial Robes (`ItemId.GuardCharm`, `ItemId.VanishStep`, `ItemId.TohsakaTokiomi`, `ItemId.Bat`, `ItemId.Kawarimi`) as a `5000` g permanent Base Shop item (`ItemCatalog.BaseShopItems`, not remote-buyable) and in `BlackMarketTier.Blue` (`0.75×` = `3750` g), immediate NoTarget, `70` s CD, no shared cooldown.
  - **Mechanics**: records caster `KaleidoscopeModifier.MarkedPosition`, applies non-dispellable `KaleidoscopeModifier` (`+15%` `Modifier.IncomingDamageAmpPercent` for `3` s, paused by `Unit.TimeScale`, cleared without revival on death); on expiry (skipped if `Unit.IsComboProtected` or `Unit.IsAnchored`), removes dispellable `Modifier.Stuns` and clears `Unit.Knockback`, teleports to `KaleidoscopeModifier.MarkedPosition` via `MasterCore.TryTeleportHero` (respecting `Unit.IsTeleportLocked` and `MapNavGrid.ClampBlink` across walls), and emits `SimEventKind.ItemEffect` (`SimEvent.SecondaryId` = 0 departure, 1 arrival; `PredictedEventFilter` now hashes `SimEvent.SecondaryId` on `SimEventKind.ItemEffect`).
  - **Presentation**: authentic WC3 icon (`item_kaleidoscope.png`), return sound (`kaleidoscope_return.wav`), and WC3 portal MDX (`file00005388.mdx` departure / `file00005387.mdx` arrival at `1.5×` scale / `1.5` s), plus a terrain-conforming countdown ground ring at `KaleidoscopeModifier.MarkedPosition` (`UnitViews.Items.cs`, fog-gated) and HUD buff badge (`HudModifiers.cs`).
- 2026-12-13 — Add PvZ Squash deployable item (`ItemId.Squash`, `Loadouts.Squash`, `SquashAbility`, `SquashStage`, `SquashFlattenedModifier`, `squash.kv.txt`, `Items.cs`, `BlackMarketState.cs`, `ItemModifiers.cs`, `Modifier.cs`, `Loadouts.cs`, `SimulationItems.cs`, `SimulationItems.Deployables.cs`, `HeiCombo.cs`, `GameNet.cs`, `ItemVisuals.cs`, `UnitViews.cs`, `UnitViews.Items.cs`, `UnitViews.Events.cs`, `UnitViews.StatusFx.cs`, `HudModifiers.cs`, `CodexCatalog.cs`, `PatchNotesPanel.cs`, `SquashTests.cs`):
  - **Economy & shop**: `3000` g stackable 1-charge Base Shop item (`20` s CD, `BlackMarketTier.Blue` `0.75×` = `2250` g, Combat LVL `2`, plant range `450` u, not remote-buyable), visible to enemies and granting `0` fog vision (`Simulation.GetUnitVision`).
  - **PvZ 5-stage sequence (`Squash.cs`, matching `H:\Plants vs. Zombies` `Squash.reanim` & `Plant::UpdateSquash`)**: `SquashStage.Armed` (`120` s lifetime, `0.05` s scan within `320` u for visible enemy heroes/decoys) -> `SquashStage.Looking` (`0.80` s "Hm?!" reaction pause without jumping, cocks head and glares) -> `SquashStage.PreLaunch` (`0.45` s deep coil crouch + spring release, tracks target up to `420` u) -> `SquashStage.Rising` (`0.50` s high arc over target) -> `SquashStage.Falling` (`0.28` s gravity drop) -> `SquashStage.Slammed` (`0.38` s quick squish-pop so the pancaked victim stays visible after Combat LVL `2` `Simulation.ResolveDefense` impact: direct hit `<= 125` u deals `1000` dmg + `1.8` s `SquashFlattenedModifier` pancake with clean zero-VFX impact `SimEvent.SecondaryId` = 3; outer splash `125–240` u deals `400` dmg + `0.8` s `StunModifier` with crater/ring VFX `SimEvent.SecondaryId` = 2).
  - **Presentation & victim pancake flatten**: imported Giga Squash 3D `.obj` + URP Lit material (`SquashMat.mat`) into `Assets/Fbt/View/Resources/Items/Squash.prefab`, composited authentic PvZ 2D Seed Packet icon `item_squash.png` and extracted PvZ audio (`plant`/`plant2`, `squash_hmm`/`squash_hmm2`, `gargantuar_thump`) from `main.pak`; `SquashFlattenedModifier` (plus `2.5` s corpse hold on lethal slam) squashes crushed enemies flat into a `(1.58, 0.08, 1.58)` pancake with spring-back recovery and a HUD debuff badge (`HudModifiers.cs`).
- 2026-12-13 — Hei 8 White Talents, balance pass, E stealth (preserved on W), W 3 s per-target SkyReaper CD, unseen Red 1 R, Q slow, electrified prop self-surge & F/T HUD icons (`Ability.cs`, `SimulationOrders.cs`, `SimulationItems.Deployables.cs`, `SimulationProps.Electrified.cs`, `Talents.cs`, `LiShuwenD.cs`, `HeiTalents.cs`, `HeiModifiers.cs`, `HeiQ.cs`, `HeiW.cs`, `HeiW.AirCombo.cs`, `HeiW.Anchor.cs`, `HeiW.SpinThrow.cs`, `HeiE.cs`, `HeiD.cs`, `HeiF.cs`, `HeiR.cs`, `HeiT.cs`, `HeiCombo.cs`, `hei.kv.txt`, `hei_abilities.kv.txt`, `AbilityVisuals.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.cs`, `TalentVisuals.Hei.cs`, `HudModifiers.Hei.cs`, `PlayerInput.cs`, `UnitViews.HeiPropElectric.cs`, `UnitViews.HeiCombo.cs`, `PatchNotesPanel.cs`, `HeiTests.cs`, `HeiTalentsTests.cs`, `HeiComboTests.cs`):
  - **8 White Talents (`TalentCatalog.HeiTree`, zero flat CDR, matching Billy/Vespa/Li Shuwen/Metal Bat design)**: `HeiTalents.ExtraWireCharge` (`+1` W max charge, immediately granted on unlock), `HeiTalents.ContractorAgility` (`+10` AGI), `HeiTalents.BulletproofCoat` (`+200` HP, `+25` MS), `HeiTalents.HighVoltageWire` (Q `+200` range & `+15%` shock slow; Q2 wall-slam `+0.35×` AGI), `HeiTalents.ShadowStep` (E `+130` dash, `+100` ambush radius, `+1.0` s window/invis), `HeiTalents.ConductiveOverload` (T `+0.50×` AGI conductive bonus; electrified prop surge `+0.5` s), `HeiTalents.SteelThreadMastery` (F `+0.65×` AGI lock damage + LVL `1` 360° `DefenseModifier` during weave), and `HeiTalents.NightEyes` (`+250` vision + `+15%` R damage across both normal and Red 1 exits). Passive stat whites live on `HeiD`'s `IPassiveStatsAbility` without `Unit.ArePassivesDisabled` gating.
  - **Balance pass**: raised base stats from `46 STR / 64 AGI` (sum `162`, lowest in roster) to `50 STR / 68 AGI` (sum `170`, matching Vespa/Li Shuwen/Metal Bat); bumped `HeiW.SlamDamageAgiMult` (`0.85 → 1.35×`), `HeiE.StrikeAgiMult` (`2.15 → 2.25×`), and Red 1 exit multipliers (`0.32/1.25 → 0.45/1.65×` to reward the new unseen stealth gate); toned down `HeiTalents.ShadowDoubleDamageRatio` (`0.65 → 0.45`) now that E also grants invisibility and double-ambush burst previously exceeded R.
  - **Stealth, unseen gate, Q slow, W 3 s CD & prop self-surge**: added `Ability.BreaksInvisibilityOnCast` (overridden to `false` on `HeiW` and `HeiE`) so `HeiE`'s `InvisibleModifier` survives W grapple casts; hoisted `Simulation.IsVisibleToAnyEnemy` (shared with `LiShuwenD`) and added `AbilityVisual.TargetRejectReason` so Red 1 `HeiR` blocks Shadow Infiltration while visible to enemies without falling through to normal R; added snapshot-serialized per-target `3.0` s cooldown on `HeiW` Red 2 (`HeiTalents.SkyReaperTargetCooldown`, serialized before the `HeiGrappleState.Idle` early return); replaced `HeiQ` shock micro-stuns with `35%` slow (`0.45` s refreshed per shock tick on `HeiWireTetherModifier`); added polymorphic `Ability.CanAbsorbElectrifiedPropShock`/`Ability.OnElectrifiedPropShock` hooks so electrified props (both `SimulationProps.Electrified.cs` and `HeiCombo`) zap Hei with zero damage/stun and grant `700` MS for `1.0` s (`1.5` s with White 6) via `HeiShadowExitHasteModifier.SourceElectricSurge` without consuming enemy shock ICD. Imported `hei_f.png` and `hei_t.png` (`256×256` uncompressed).
- 2026-12-13 — Hei close-range T castpoint clip + disable mid-air W→T, Q RMB prop-targeting toggle, empowered aerial W prop throws, and basekit 3-charge electric daggers + Yellow 4 W volley teleport-SS (`Ability.cs`, `HeiTalents.cs`, `HeiT.cs`, `HeiQ.cs`, `HeiDaggerNetwork.cs`, `HeiW.cs`, `HeiW.AirCombo.cs`, `HeiW.Anchor.cs`, `HeiW.SpinThrow.cs`, `hei_abilities.kv.txt`, `UnitViews.Events.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiT.cs`, `UnitViews.HeiWire.cs`, `UnitViews.HeiAirCombo.cs`, `UnitViews.HeiDaggerNet.cs`, `HudModifiers.Hei.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `PatchNotesPanel.cs`, `HeiTTests.cs`, `HeiTalentsTests.cs`):
  - **Close-range `HeiT` castpoint & ground-only restriction**: removed mid-air `HeiW` cancel from `HeiT` (`Ability.CanUseInCurrentState` / `Ability.TryInterceptCast` removed so T stays ground-only); added serialized `HeiT.CastIsCloseRange` + `Ability.SuppressesDefaultCastClip` so casting T next to an enemy skips the `spell_4` lunge crouch completely and starts `spell_1` bare-palm windup smoothly from frame 0 right into `HeiT.Holding`.
  - **`HeiQ` RMB prop toggle & empowered aerial `HeiW` prop throw**: implemented `IRightClickToggleAbility` on `HeiQ` and `HeiQRecast` (`HeiQ.TargetsProps` defaults true, RMB toggles hero-only mode with gold slot indicator `IsToggleOn => !TargetsProps`, snapshot-serialized and preserved across rounds); split `HeiQRecast.VariantGroundThrow` (`2`) vs `HeiQRecast.VariantAirThrow` (`1`) so props thrown from airborne `HeiW` deal `1.40×` damage and `+0.35` s longer stun (both direct path and landing splash).
  - **Basekit `HeiDaggerNetwork` (3 charges) + Yellow 4 upgrade (6 charges & mid-air `HeiW` volley teleport-SS)**: unlocked `HeiDaggerNetwork` by default on Hei (`3` charges, `7.0` s restore, `760` range, `0.45×` AGI wire shock); Yellow 4 `HeiTalents.DaggerNetwork` now upgrades it to `6` charges (`5.5` s restore, `880` range, `0.65×` AGI shock), keeps F upgrades, and lets airborne `HeiW` intercept Attack-Move (`OrderKind.AttackMove`, ground) to throw all remaining daggers in a ring via `HeiDaggerNetwork.LaunchAirVolley`, pause `0.16` s (`HeiW.DaggerDiveWaitRemaining`), teleport `+460` u directly above the center (`HeiW.CueDaggerBlink`), and dive into an empowered LVL `2` electric SS slam (`310` u radius, `+0.35×` AGI per dagger, `HeiW.CueElectricSlamLand` sky lightning + arcs to planted daggers).

- 2026-12-13 — Hei Yellow R auto-walk into 450 u range, non-interrupting dagger throws & network self-surge, and Q1→Q2→W hovering airborne dagger anchor (`Ability.cs`, `SimulationOrders.cs`, `HeiTalents.cs`, `HeiR.cs`, `HeiDaggerNetwork.cs`, `HeiQ.cs`, `HeiW.Anchor.cs`, `PlayerInput.Grapple.cs`, `UnitViews.HeiDaggerHover.cs`, `UnitViews.HeiDaggerNet.cs`, `UnitViews.HeiQ.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `HudModifiers.Hei.cs`, `PatchNotesPanel.cs`, `HeiDaggerHoverTests.cs`):
  - **Yellow 3 `HeiR` walk-in-range**: extended `SimulationOrders.cs` (cast start, pending-cast chase, and resume) so `Ability.AllowsOptionalUnitTarget` participates in `Unit.PendingCastAbilityIndex` walk-into-`Ability.UnitCastRangeFor` chases, returned `0` from `HeiR.OptionalUnitTargetRangeFor` so `PlayerInput` sends `Order.CastOn` beyond `450` u, and accepted any valid enemy in `HeiR.CanTarget` when holding Yellow 3 without Red 1 (keeping `> 450` u Red 1 `HeiR.ShouldRouteToShadowInfiltration` intact when holding both).
  - **Non-interrupting dagger throws & dagger-network self-surge**: kept `Unit.MoveTarget`, `Unit.PendingCastAbilityIndex`, and `Unit.PendingItemSlot` intact on `Simulation.IssueAttackMove` → `HeiDaggerNetwork.TryExecuteAttackMoveGround`, ignored `OrderKind.Move` in `HeiDaggerNetwork.OnOwnerOrder` so throws finish on the run, and triggered `HeiD.OnElectrifiedPropShock` (`700` MS for `1.0` s, `1.5` s with `HeiTalents.ConductiveOverload`, zero damage/stun, preserves invisibility, `HeiDaggerNetwork.CueDaggerSelfSurge`) when Hei walks across his own planted daggers or stretched wires.
  - **`Q1 → Q2 → W` hovering airborne dagger anchor**: extended `HeiDaggerNetwork.PlantedDagger` with ballistic launch, `380` u hover (`3.2` s `HeiTalents.DaggerAirHoverDuration`), and fall (`1350` u/s) state (serialized conditionally via `hasAir` flag); `HeiQ.FollowAfterDashes` snags planted daggers when `HeiQ.TargetsProps` is enabled (preserving enemy-hero hit priority) and `HeiQRecast` flings them (`HeiQ.CueDaggerAirLaunch`) from ground or mid-air `HeiW` into electromagnetic suspension (`HeiDaggerNetwork.CueDaggerAirHover`). Added hero-agnostic `IGrappleAnchorAbility.GetPriorityAirAnchors` implemented in `HeiW.Anchor.cs` and snapped via 3D screen ray + ground ring in `PlayerInput.Grapple.cs`, so `HeiW` launches into full 3D airborne flight off hovering daggers in open areas with zero buildings. Rendered in `UnitViews.HeiDaggerHover.cs` with lifted bobbing/spinning blade pose, dual counter-rotating cyan-white electromagnetic halos, vertical anchor beam + crackling `HeiElectricArc.shader` bolt, pulsing ground anchor reticle with clockwise hover countdown arc (replacing the grounded node ring while airborne to avoid clutter), and rising launch trail.

- 2026-12-13 — Hei centralized audio overhaul & staggered mid-air W dagger barrage with hang-time and throw animation (`HeiTalents.cs`, `HeiDaggerNetwork.cs`, `HeiW.AirCombo.cs`, `HeiW.Anchor.cs`, `UnitViews.HeiAudio.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiPose.cs`, `UnitViews.HeiAirCombo.cs`, `UnitViews.HeiDaggerNet.cs`, `UnitViews.HeiDaggerHover.cs`, `UnitViews.HeiWire.cs`, `UnitViews.HeiQ.cs`, `UnitViews.HeiF.cs`, `UnitViews.HeiR.cs`, `UnitViews.HeiT.cs`, `UnitViews.HeiCombo.cs`, `UnitViews.HeiPropElectric.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `PatchNotesPanel.cs`, `HeiTalentsTests.cs`):
  - **Centralized per-channel Hei audio bus (`UnitViews.HeiAudio.cs`)**: routed every Hei ability, dagger-network, and electrified-prop cue through a 10-channel per-unit + global rate-limited audio bus (throw, plant, wire-link, electric-shock, self-surge, blade-slash, cable-motion, blink, heavy-impact, web-cue), eliminating same-tick 6–11× sound stacking (air volley plants/links, multi-target shocks, rapid F/R/AirCombo strikes) and 3-layer clipping (`1.9–2.1×` gain spikes). Switched electric zaps/links/surges to alternating `"Zenitsu/harpystorm_transfer_01..04"`, knife throws to alternating `"Billy/Knives/push_slash1..2"`, cable/web pulls/rips to `"Vespa/vespa_r_recall"`/`"Vespa/vespa_r_rip"`, and removed the duplicate `AbilityVisual.CastSound` subbass on `HeiCombo`.
  - **Staggered mid-air `HeiW` dagger barrage + hang-time + throw pose**: replaced the single-tick 6-dagger dump in `HeiW.AirCombo.cs` with sequential `HeiDaggerNetwork.LaunchAirVolleyDagger` flicks spaced by `HeiTalents.DaggerVolleyThrowInterval` (`0.068` s, spending 1 charge per knife, snapshot-serialized via `HeiW.DaggerVolleyThrown` / `HeiW.DaggerVolleyNextIn` / `HeiW.DaggerVolleyBaseAngle`) while braking horizontal drift and slowing vertical fall (`0.14×` gravity, `-140` u/s cap, `160` u floor) before the `0.16` s beat, teleport above `HeiW.DaggerDiveCenter`, and Electric SS dive. Preserved `"attack_1"` / `"attack_2"` (`2.65×` alternating per knife with hand sparks & start/end silhouettes) during `HeiW.DaggerDiveActive` in `UnitViews.Hei.cs` and added procedural tucked-leg mid-air hover + downward-aimed torso/shoulder twist in `UnitViews.HeiAirCombo.cs` / `UnitViews.HeiPose.cs`.

- 2026-12-13 — Hei dagger-kit refinements: silent-stride moving throws, Q RMB heroes+daggers toggle, W range 1700 & free dagger-grapple, F/T dagger consumption, and mid-air A vs F split (`Ability.cs`, `Dash.cs`, `hei_abilities.kv.txt`, `HeiTalents.cs`, `HeiDaggerNetwork.cs`, `HeiQ.cs`, `HeiW.cs`, `HeiW.Anchor.cs`, `HeiW.AirCombo.cs`, `HeiF.cs`, `HeiT.cs`, `PlayerInput.Grapple.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiPose.cs`, `UnitViews.HeiDaggerNet.cs`, `UnitViews.HeiDaggerHover.cs`, `UnitViews.HeiFx.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `PatchNotesPanel.cs`, `HeiTalentsTests.cs`, `HeiDaggerHoverTests.cs`):
  - **Moving throw anim & Q RMB toggle**: suppressed grounded throw animation in `UnitViews.HeiDaggerNet.cs` whenever `Unit.MoveTarget` is set so walking throws keep a smooth stride; changed `HeiQ.FollowAfterDashes` so `HeiQ` always hooks Hei's own planted daggers regardless of `HeiQ.TargetsProps`, keeping RMB toggle strictly for street props («Герои и кинжалы» vs «Герои, кинжалы и объекты»).
  - **`HeiW` range `1700` & free hovering-dagger grapple**: raised `HeiW.MaxRange` from `1450` to `1700` u (`hei_abilities.kv.txt` + `HeiW.cs`), added hero-agnostic `IGrappleAnchorAbility.OnlyPriorityAirAnchors` (`PlayerInput.Grapple.cs` + `HeiW.Anchor.cs`), and prioritized airborne dagger anchor lookup ahead of generic `CastTarget.IsVector` so grappling a hovering airborne dagger spends `0` W charges and works even at `0` charges (while still rejecting walls/props/allies at `0` charges).
  - **`HeiF` / `HeiT` planted-dagger consumption**: added `HeiDaggerNetwork.TryConsumeDaggerOnSegment` + `HeiDaggerNetwork.CueDaggerConsume` (`7`); passing over Hei's lying dagger (`< 140` u height) eats it once per cast for `+25%` F range (`HeiTalents.DaggerConsumeFRangeMultiplier`, `HeiF.VariantDaggerBoosted`, supercharged flying dagger VFX in `UnitViews.HeiFx.cs`) or `+50%` T lunge range (`HeiTalents.DaggerConsumeTRangeMultiplier` via `DashState.ExtendLinear` in `Dash.cs`), plus `+25%` damage (`HeiTalents.DaggerConsumeDamageMultiplier`) across all hits/weaves/detonations (snapshot-serialized via `HeiF.WeaveDaggerBoosted` and `HeiT.DaggerBoosted`).
  - **Mid-air A + ЛКМ vs F split**: basekit airborne `HeiW` `OrderKind.AttackMove` now throws a single electric dagger (`HeiDaggerNetwork.LaunchSingleAirDagger`) without ending flight; Yellow 4's staggered full-dagger barrage + slow-fall hang-time + teleport Electric SS moved to casting `HeiF` while airborne in `HeiW`, bypassing `HeiF`'s 25 s web cooldown (`HeiF.CanBypassCooldown` / `HeiF.TryInterceptCast`) so players can cleanly combo ground F web → W → airborne F barrage without locking out F. (Rejected: requiring F's 25 s web cooldown to be off CD for airborne volley — would block the natural F-web → W → air-F combo.)

- 2026-12-13 — Hei E-running prop electrification, electric-surge E duration extension & Q 12 s cooldown (`hei_abilities.kv.txt`, `HeiTalents.cs`, `HeiE.cs`, `HeiD.cs`, `HeiQ.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `PatchNotesPanel.cs`, `HeiTalentsTests.cs`, `HeiDaggerHoverTests.cs`):
  - **Yellow 1 `HeiTalents.ShadowDouble` running electrification under E**: broadened `HeiE` prop electrification from E-dash-only to active `HeiAmbushModifier` **or** E dash so sprinting (or W-gliding) past streetlights, cars, vending machines, hydrants, trash bins, and manholes under E actively electrifies them along Hei's route while keeping normal out-of-E walking inert.
  - **Electric self-surge extends active E & invisibility (`+1.0` s)**: routed `HeiD.OnElectrifiedPropShock` (shared by electrified street props, `HeiCombo`, and `HeiDaggerNetwork`) into `HeiE` (`HeiTalents.ElectricPropSurgeExtendEDuration` = `1.0` s), extending active `HeiAmbushModifier`, active `InvisibleModifier`, and `HeiE.SecondDashRemaining` (or queuing via `HeiE.PendingAmbushExtend` if triggered mid-E-dash before `HeiAmbushModifier` attaches). Protected against infinite-stealth camping and multi-source same-tick double-procs via shared `HeiE.AmbushExtendCooldown` (`1.15` s `HeiTalents.ElectricPropSurgeExtendEIcd`) and per-E-cast `HeiE.AmbushExtendBudget` (`4.0` s `HeiTalents.ElectricPropSurgeExtendEMaxTotal`, serialized in snapshots and cleared once E ends so idle `HeiE.HasSnapshotState` stays false).
  - **Q cooldown & LVL**: raised `HeiQ` cooldown `10 → 12` s (`hei_abilities.kv.txt` + `HeiQ.cs`) and verified `HeiQ.CombatLevel` and `HeiQRecast.CombatLevel` = `1`.

- 2026-12-13 — Hei F dagger duration extension, instant Q1 dagger lift + extended Q airborne-dagger range, +20% airborne W dagger range & Layer-1 moving throw animation (`Ability.cs`, `SimulationProjectile.cs`, `HeiTalents.cs`, `HeiF.cs`, `HeiQ.cs`, `HeiDaggerNetwork.cs`, `PlayerInput.cs`, `PlayerInput.Grapple.cs`, `UnitViews.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiAirCombo.cs`, `UnitViews.HeiDaggerNet.cs`, `UnitViews.HeiDaggerHover.cs`, `AbilityVisuals.Hei.cs`, `PatchNotesPanel.cs`, `HeiDaggerHoverTests.cs`):
  - **`Ability.OnProjectileStep` & `HeiF` multi-dagger duration/distance extension**: added polymorphic `Ability.OnProjectileStep` invoked in `SimulationProjectile.cs` before projectile expiry, allowing `HeiF` to consume every lying Hei dagger along each flight step (even near F's base tip) and extend both `Projectile.Distance` (`+25%` of `HeiF.EffectiveRange`) and `Projectile.Duration` (`bonusDist / Speed + 0.12` s `HeiTalents.DaggerConsumeFDurationBonus`) per consumed dagger while keeping the damage multiplier capped at `1.25×` (`HeiF.VariantDaggerBoosted`).
  - **Instant Q1 dagger lift, Q2 air reposition & extended Q clicks on airborne daggers (`IPriorityAirPointAbility`)**: moved `HeiQ`'s dagger snag into `HeiQ.OnProjectileStep` and immediately called `HeiDaggerNetwork.LaunchDaggerToAirHover` in place on Q1 hit (lifting grounded daggers to `380` u hover for `3.2` s or refreshing already-hovering daggers without requiring a second Q press), while keeping `HeiQRecast` open to move the floating dagger up to `1400` u (`HeiTalents.DaggerAirMoveMaxRange`). Added hero-agnostic `IPriorityAirPointAbility` (3D screen-ray + ground reticle snap shared in `PlayerInput.Grapple.cs`) so clicking Q on airborne daggers works up to `1.45×` `HeiQ.EffectiveRange` (`HeiTalents.DaggerQAirTargetRangeMultiplier`, `HeiQ.VariantAirDaggerExtend`), disabling `ProjectileParams.HitUnits`, `ProjectileParams.CollideWithAttacks`, and `ProjectileParams.StopOnProps` past normal Q1 range so extended air-dagger shots never extend enemy-hit range.
  - **Airborne `HeiW` dagger auto-attack `+20%` range**: added `HeiDaggerNetwork.EffectiveAirRange` (`1.20×` `HeiTalents.DaggerAirThrowRangeMultiplier`: `912` u base, `1056` u with Yellow 4) used by both `HeiDaggerNetwork.LaunchSingleAirDagger` and `HeiDaggerNetwork.GroundAttackRange` (automatically updating the aim range ring and cursor preview in `HeiW` flight).
  - **Layer-1 upper-body moving dagger-throw animation**: added hero-agnostic basic-attack clip suppression on `UnitViews.cs` so moving throws never trigger a Layer-0 full-body attack clip that immediately cancels into walk; cloned Hei's attack clips onto Legacy Animation layer `1` with spine mixing (plus LateUpdate upper-torso aim yaw twist in `UnitViews.HeiAirCombo.cs`) and smooth `0.085` s fade-out, keeping Hei's legs running smoothly on layer `0` while his upper body completes the full throw uninterrupted.

- 2026-12-14 — Promote Hei to `Loadouts.PlayableHeroes`, spatial visible-only `HeiCombo` music & `HeiW` damage stun-fall (`Loadouts.cs`, `HeiTalents.cs`, `HeiW.cs`, `HeiW.Anchor.cs`, `UnitViews.cs`, `UnitViews.Hei.cs`, `UnitViews.HeiCombo.cs`, `HeroVisuals.cs`, `CodexCatalog.cs`, `AbilityVisuals.Hei.cs`, `PatchNotesPanel.cs`, `HeiDaggerHoverTests.cs`, `Assets/Art/Audio/Resources/Audio/Hei/hei_combo_ost.mp3`):
  - **Playable release unlock & Codex**: moved `Loadouts.Hei` into `Loadouts.PlayableHeroes`, changed `Loadouts.IsSandboxOnly` to return `false`, removed Polygon labels in `HeroVisuals.cs` and `PatchNotesPanel.cs`, and added full `CodexCatalog` ability tags for `HeiD`, `HeiQ`, `HeiW`, `HeiE`, `HeiF`, `HeiR`, and `HeiT` alongside `HeiCombo`.
  - **Spatial visible-only `HeiCombo` music**: imported `Assets/Art/Audio/Resources/Audio/Hei/hei_combo_ost.mp3` and attached it to Hei's 3D AudioSource (`spatialBlend = 1`, linear `14..52` m rolloff, looping across the active `HeiCombo` round); fades volume to `0` whenever Hei is hidden by Fog of War, invisibility, Red 1 shadow, or enemy-facing `HeiFakeDeathModifier` so the music never leaks Hei's position, and suppresses background match music only while audibly visible near the camera via a hero-agnostic loadout-view hook in `UnitViews.cs`.
  - **`HeiW` damage interruption with stun-fall (`HeiGrappleState.StunFall`)**: overrode `Ability.OnOwnerTookDamage` in `HeiW.Anchor.cs` so taking enemy damage (`> 0`, after `HeiD` Fake Death interception) during any active W state (`HeiGrappleState.Shooting`, `HeiGrappleState.Pulling`, `HeiGrappleState.Gliding`, `HeiGrappleState.Diving`, `HeiGrappleState.AirCarry`, `HeiGrappleState.AirSlash`, `HeiGrappleState.AirSlamDive`; excluding grounded `HeiGrappleState.GroundSpin` Q2 and post-landing `HeiGrappleState.Sliding`) immediately releases the wire/tow/air-combo victim and drops Hei into gravity `HeiGrappleState.StunFall` with `StunModifier` (`HeiTalents.WInterruptAirStunDuration` = `0.90` s airborne / `HeiTalents.WInterruptGroundStunDuration` = `0.65` s grounded, snapshot-serialized).

- 2026-12-14 — Hei porcelain-mask custom talent tree stage (`Talents.cs`, `TalentVisuals.cs`, `TalentVisuals.Hei.cs`, `TalentPresentationTests.cs`):
  - **14-zone mask anatomy (`TalentCatalog.HeiTree` + `TalentVisual`)**: replaced Hei's placeholder rectangular layout with an aspect-preserving `Painter2D` porcelain mask emblem (`TalentVisual.UsesCompactNodes`, `TalentVisual.UsesEmblemHitTest`, `TalentVisual.DrawCustomStage`, `TalentVisual.HitTestCustomStage`) faithful to Hei's *Darker than Black* mask proportions (glossy 3D-shaded white ceramic shell in an electric cobalt halo, raised cobalt-blue Z-lightning bolt + lower cheek fang, sleek crimson lacquer smile, and twin slanted obsidian almond eyes).
  - **Tier mapping & porcelain-preserving illumination**: mapped 8 White talents (`0..7`) onto exact mirrored outer porcelain plates (temples, cheekbones, jawlines, chin halves), 4 Yellow talents (`8..11`) onto mirrored inner facial plates (`HeiTalents.ShadowDouble` hosting the upper cobalt bolt, `HeiTalents.FakeDeath` hosting the lower cheek fang, mirrored on the right brow/cheek) with translucent champagne-gold glaze + imperial-gold contour bevel so the mask stays recognizably white porcelain with a charged cobalt bolt even at full build, and 2 mutually exclusive Red capstones (`HeiTalents.ShadowInfiltration`, `HeiTalents.SkyReaper`) onto the left and right slanted eyes (jet-black obsidian at rest, igniting crimson when unlocked while sealing the excluded eye). Added post-factum conduits routed around the eyes and above/below the uncut crimson smile. (Rejected: solid opaque yellow fill across the inner face or external dagger racks flanking the mask — opaque yellow turned the white porcelain mask blocky at full build, and external side clutter diluted the pure mask silhouette.)

- 2026-12-14 — Squash 5000 price & Hei balance tuning: −15% damage scales, G vision 650 + heavy prop slow, and basic-dispel cancel on targeted/bursting R (`squash.kv.txt`, `Items.cs`, `hei_abilities.kv.txt`, `HeiTalents.cs`, `HeiQ.cs`, `HeiW.cs`, `HeiW.Tow.cs`, `HeiW.SpinThrow.cs`, `HeiE.cs`, `HeiF.cs`, `HeiT.cs`, `HeiR.cs`, `HeiCombo.cs`, `HeiModifiers.cs`, `Modifier.cs`, `Ability.cs`, `SimulationCombat.cs`, `LiShuwen.cs`, `ZenitsuD.cs`, `AbilityVisuals.Hei.cs`, `TalentVisuals.Hei.cs`, `HudModifiers.Hei.cs`, `PatchNotesPanel.cs`, `SquashTests.cs`, `HeiComboTests.cs`, `HeiDaggerHoverTests.cs`):
  - **Squash price (`ItemId.Squash`)**: raised base shop price `3000 → 5000` (`3750` in Black Market Blue tier).
  - **Hei −15% AGI damage scales**: scaled all Hei AGI damage multipliers down by ~15% across Q/Q2/W/E/F/R/T/G, dagger network, and talent flat-AGI bonuses (keeping relative % multipliers like `HeiTalents.ShadowDoubleDamageRatio`, `HeiTalents.NightEyesRDamageMultiplier`, `HeiTalents.AirPropThrowDamageMultiplier`, `HeiT.WebRipDamageMultiplier`, `HeiTalents.DaggerConsumeDamageMultiplier` unchanged so they do not double-dip).
  - **Hei G (`HeiCombo`) vision & prop slow**: raised `HeiCombo.EnemyVisionCap` `500 → 650` u and replaced G's `0.22` s conductive-prop micro-stun (`HeiCombo.PropShockStun` = `0`) with a dispellable `80%` movement slow for `0.85` s via `HeiComboPropSlowModifier` (registered append-only in `ModifierTypes`, HUD icon in `HudModifiers.Hei.cs`).
  - **Hei R basic-dispel counterplay & airborne W dagger range**: passed `Simulation` into `Ability.OnEnemyDispelled` so basic dispels (`Simulation.Dispel(..., strong: false, debuffs: true)`) on the active target immediately cancel targeted Yellow 3 `HeiR` (`Vanished && LockedTargetId == target.Id`) and active Red 1 `HeiR` exit strikes (`ShadowBursting && ShadowHostId == target.Id`, cancelling remaining strikes and the AoE exit dash/haste), re-emerging Hei at clear space with `HeiR.CueShadowBroken`, while leaving non-targeted AoE ground R and pre-strike `HeiR.ShadowActive` unaffected; raised `HeiTalents.DaggerAirThrowRangeMultiplier` `1.20 → 1.55` (+~30% airborne W `HeiDaggerNetwork.LaunchSingleAirDagger` throw range: `912 → 1178` u base, `1056 → 1364` u Yellow 4) and aligned grounded `HeiDaggerNetwork.TryExecuteAttackMoveGround` pre-clamp with `HeiDaggerNetwork.EffectiveRange`.
