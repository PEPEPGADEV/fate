# Decisions

Why things are the way they are. Record only non-obvious architectural and design choices
(why X over Y), in the matching topic section — per-session balance/bugfix logs belong in git
history and `PatchNotesPanel.cs` (historical Dec 2026 session log:
`docs/archive/DECISIONS_2026_12_LOG.md`). Search by section heading or keyword rather than
reading end-to-end. When a decision is replaced, edit its entry in place and keep the old choice
in its rejected list; never leave contradicting entries.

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
- 2026-11-08 (updated 2026-12-14) — Knowledge for future agent sessions lives in
  the repo, one place per fact: code and EditMode tests (`Fbt.Core.Tests`,
  `Fbt.View.Tests`), `docs/STATUS.md` (read explicitly at task start; byte-capped at
  6500 B, never `@`-inlined in `AGENTS.md`), `.agents/rules` (layer-specific traps,
  byte-capped at 8000 B each, read explicitly before planning/subagents),
  `docs/ARCHITECTURE.md` (high-level subsystem map byte-capped at 36 KB),
  `docs/API_INDEX.md` (searched by layer section; regenerated via `ApiIndexGenerator`),
  `docs/VFX_RUNTIME.md`, `docs/ABILITIES.md`, and this file (architectural/design
  decisions only; chronological logs archived under `docs/archive/`, skipped by
  `DocsFreshnessTests`). `/handoff` refreshes them; `DocsFreshnessTests` verifies
  backticked identifiers/paths, `docs/API_INDEX.md` freshness, byte budgets, emergency
  `.cs` line safety brake, shared-`Fbt.Core` hero isolation, and shared-View/HUD
  hero-reference ratchets (`DocsFreshnessTests.ViewSharedFiles_DoNotAddSpecificHeroReferences`).
  Doc sync scales with task size: small fixes/balance update `PatchNotesPanel.cs`,
  Codex/tooltips, and `docs/STATUS.md`; architectural/feature work updates the full set.
  (Rejected: `@[docs/STATUS.md]` inside `AGENTS.md` — Antigravity's 24 KB per-rule cap
  truncated rules; line-count caps on Markdown rules/status — provoked 450–774 char
  single-line walls; logging every balance tweak in `docs/DECISIONS.md` — bloated it to
  550 KB with 440 KB appended under `Map & navigation`; duplicating `AGENTS.md` policies
  in every layer rule file; agent auto-memory or raw chat history.)
- 2026-12-07 (updated 2026-12-14) — Rolling pre-release Patch Notes & Codex sync
  (`PatchNotesPanel.LatestPatchReleased`, `PatchNotesPanel.Archive.cs`,
  `Tools/Launcher/publish-release.ps1`): every balance or gameplay-mechanics change
  checks `PatchNotesPanel.LatestPatchReleased` — if `true` (auto-flipped by
  `publish-release.ps1` after a GitHub release), archive `PatchNotesPanel.BuildLatestVersion` into
  `PatchNotesPanel.Archive.cs`, start `+0.0.1`, and reset to `false`; if `false`, update
  `PatchNotesPanel.Versions` `[0]` in place (driving Codex `"НОВОЕ"` badges) and keep
  Codex/tooltip descriptions (`AbilityVisual`, `TalentVisual`, `ItemVisual`, `CodexCatalog`)
  synchronized. (Rejected: bumping versions per session; appending to already-shipped
  patch notes; leaving `PatchNotesPanel.cs` manual-only.)
- 2026-12-06 (updated 2026-12-14) — Relaxed `DocsFreshnessTests.DefaultMaxSourceLines`
  from `1200` (previously `800`) to `2400` as an emergency runaway-file safety brake,
  replacing line-count targets with responsibility-based decomposition: extract `AbilityRoles.cs`
  for narrow `I*` role interfaces, expose `UnitViews.IUnitLoadoutView`, `UnitViews.Entry`,
  and shared `UnitViews` helpers as `internal` so new hero views live in standalone
  non-`partial` classes under `Assets/Fbt/View/Heroes/<Hero>/` rather than adding to
  82-file `partial class UnitViews`. Why: even at `1200` lines, files clustered at
  1160–1195 lines, triggering artificial `partial` splits (`UnitViews.HeiShadowEnter.cs`,
  5-file `HeiW`) and multi-statement single-line cramming. (Rejected: hard 800/1200-line
  caps; removing the safety brake entirely.)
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
- 2026-12-21 — Pruned EditMode test bloat (~101 files / ~54k lines removed across `Fbt.Core.Tests`
  and `Fbt.View.Tests`) and enforced strict anti-bloat policy: at most one `<Hero>Tests.cs` per hero
  (backed by roster-wide `HeroSnapshotSyncTests.cs`), zero hardcoded KV/balance mirror tests, zero
  per-skill `.vpcf` or `*PresentationTests`, and `Fbt.View.Tests` reduced to `DocsFreshnessTests` +
  `LayerAuditFixTests` (with critical `GameNet`/`PredictedEventFilter` regressions preserved). Why:
  test volume reached 93k lines (65% of `Fbt.Core`), slowing compiles and turning balance patches
  into brittle test-number churn without catching real regressions. (Rejected: keeping append-only
  per-skill/per-rework/presentation suites; deleting all hero tests outright.)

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
  `Simulation.TweenProjectileDirection`, and compact 1-byte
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
- 2026-12-02 — MOBA chase-to-cast (`Ability.UnitCastRange`, `Unit.PendingCastAbilityIndex`,
  `Ability.CanCompleteCast`): separate target eligibility from cast distance so out-of-range
  unit-target orders chase via `Simulation.IssueMove` and cast automatically on arrival;
  breaking leash mid-cast cancels without cooldown and resumes chasing.
- 2026-12-02 — Ground dashes pass low props while stopping at buildings & cliffs
  (`MapNavGrid.TraceDashSegment`, `MapNavGrid.SettleDashPosition`, `DashTerrainMode`):
  dashes clear street clutter (`MapNavGrid.NavDashPassable`) instead of snagging on small
  lamps/benches, while solid walls and cliffs still halt dashes cleanly.
- 2026-12-14 — Extracted narrow `I*` role interfaces and `RoundRuleViewState` from
  `Ability.cs` into `AbilityRoles.cs` so base `Ability` contracts stay clean and rare
  1–2-hero mechanics never bloat `Ability.cs`.
- 2026-12-20 — Codebase deduplication & shared Core abstractions (`StandControllerAbility.cs`,
  `ChargePool.cs`, `SharedStatusModifiers.cs`, `SimulationCombat.cs`, `SimulationState.cs`,
  `MapNavGrid.cs`, `SimulationDash.cs`): consolidated shared companion Stand lifecycle
  (`BrunoStandController`/`RohanStandController`), multi-charge state machines (`ChargePool`),
  Project Moon status modifiers (`TremorModifier`/`MangModifier` moved out of `VespaModifiers.cs`),
  non-mutating shield checks (`Simulation.HasBlockingDefense`), damage-source scoping
  (`Simulation.DamageAttributionScope`), single `Simulation.InterpTrailerReader`, and unified
  nav/slide traces so diverging hero copy-paste bugs (LVL grab checks, Zelretch charge refunds,
  stunned-leash hang, CDR scaling) cannot recur. Retired 5 unused `Modifier` slots in-place via
  `ModifierTypes.RegisterRetired` to preserve network IDs.
- 2026-12-22 — On-demand pinned world-rewind checkpoint (`SimulationState.RewindBuffer.cs`,
  `IWorldRewindProvider` in `AbilityRoles.cs`, `Simulation.CaptureWorldRewindCheckpoint`,
  `Simulation.RequestWorldRewind`): replaced continuous 4 Hz ring-buffer serialization with a single
  pinned T0 snapshot captured when `KiraCombo` implants (zero idle CPU/memory cost during normal
  play, supports multi-second teamfight rewinds up to `10 s` including reviving slain teammates, and
  prevents panic-cast self-heal abuse since rewinding to T0 restores T0 health while clamping the
  post-rewind Fate Loop timer to at least `KiraCombo.MinFateLoopDuration`). Deferred execution at the end of
  `Simulation.Step` before round-end evaluation keeps `Simulation.Tick`, event/attack sequences,
  `RoundState.Remaining`, hero `Unit.TalentMask`, and `Simulation.Units` count strictly monotonic
  (temporary summons spawned after T0 remain as dead/inert compact entries, and every unit bumps
  `Unit.LastTeleportTick`) so `RemoteInterpolation` and `SnapshotBroadcast` replicate the rewind over
  standard 30 Hz snapshots without custom packets or backwards-tick jitter-buffer resets.

## Heroes, masters & match systems

- 2026-12-19 — Heaven's Door effects carry a seed and an independent modifier lifetime so a reconnect can reconstruct the victim's presentation. Friendly fire changes skill target eligibility without changing teams, preserving vision, ally support and kill attribution. The dormant power picker retains the three-slot network contract by binding power slots to conditions. A reaction charm pays its cost before observer penalties and opens its response window immediately afterward, so its own penalty cannot consume the charm and erase the command. A reversible slot permutation keeps server item orders and hotkeys aligned. Undo acts on current slot contents so cleansing cannot duplicate spent items.

- 2026-12-18 — `RohanQ` selects a form from visible, hittable enemies, so a hidden unit cannot
  give itself away by switching the player's Q icon. Each form owns its ordinary cooldown.
  `RohanMeleeQ` hands the victim to `RohanE.BeginRip` on landing so both skills share defensive
  checks, damage and page selection while keeping the original attack's attribution. The punch
  hold follows the punch and dash clocks so a slowed jump can finish and a clash releases the victim.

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
  (`UnitViews.VespaHarpoonPose.cs`, `UnitViews.VespaHarpoon.cs`):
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
- 2026-12-15 — Round 8 Duel Event (`DuelState`, `SimulationMatch.Duel.cs`, `FuyukiDuelZoneBuilder`,
  `DuelZoneView`, `DuelMerchantPanel`, `DuelIntroTheaterView`, `MapNavGrid.ZoneDuel`,
  `MapNavGrid.ZoneDuelLobby0`, `MapNavGrid.ZoneDuelLobby1`):
  uses three separate `MapNavGrid` zone IDs (expanded `79.4 × 53.8 m` sculpted subterranean cavern arena
  with far-end `±32.6 m` spawn shrines inside a `305 × 360` `fuyuki.nav.bytes` grid + two sealed cave
  waiting rooms with no corridors, baked normal-mapped basalt PBR textures, URP point lights, and a
  built-in `"cavern"` `MapSky` lighting preset) mapped to one visual `MapWorld.DuelZone` (`"duel"`) so `MapNavGrid.ClampBlink`
  and `Simulation.GetArenaBounds` mathematically prevent duelists from blinking into waiting rooms
  while benched allies pan freely onto the live Duel Arena without zone-switch flicker.
  Separates `Simulation.GetMasterTargetHero` from structural ownership `Simulation.GetHero` so
  benched allies' Masters, summons, and decoys redirect seamlessly onto the team's Duelist while
  the Duelist's own Master keeps F/R open (`Simulation.IsMasterAbilityLockedInDuel` locks only
  `MasterAbilityBase.IsCommonSeal` during Fighting, and all abilities/items during `DuelPhase.Selection`
  and the `5` s `DuelPhase.Intro` staging); stores per-duel 1-use seal tracking
  (`MasterCoreAbility.DuelSealUsedMask`) and the `1` s cross-ally lockout
  (`MasterCoreAbility.DuelLockoutRemaining`) separately from `Ability.CooldownRemaining` and
  `Unit.MasterMana` so pre-duel cooldowns/mana survive Round 8 intact. Pig Merchant offers
  (`DuelMerchantOffer`, `Simulation.BuyDuelOffer`, `ItemId.DuelTagIn`) run authority-side with
  non-refunded escalating Assassin buyouts (+25%, +3 s anti-snipe at `<= 5` s), one-shot
  `SimEventKind.DuelCue` intro theater (`DuelHorseMotivationModifier` +15 stats / `DuelKneeBrokenModifier`
  −100 MS), and `3` s `DuelIntrusionModifier` ally tag-in with `15` s allied-only team CD.
- 2026-12-15 — Event Briefing Pause & Events Encyclopedia (`EventBriefingState`, `RoundEventId`,
  `Simulation.IsEventBriefingPaused`, `Simulation.IsSimulationPaused`, `GameNet.RequestAcknowledgeEventBriefing`,
  `EventEncyclopediaCatalog`, `EventBriefingPanel`, `EventEncyclopediaPanel`):
  tracks event-start briefing pauses separately from manual `Simulation.Paused` so F9 pause never
  collides with or prematurely clears a briefing, and `GameNet` blocks combat/shop actions while
  permitting only `MatchActionKind.AcknowledgeEventBriefing`. Uses a connected-human bitmask
  (`Simulation.RequiredHumanHeroMask` synced via `Simulation.SyncEventBriefingRequiredMask`) rather
  than all spawned heroes so sandbox bots never stall briefings and player disconnects auto-unblock.
  `EventEncyclopediaCatalog` serves as the single illustrated data/UI source shared by both
  `EventBriefingPanel` and the top-left `EventEncyclopediaPanel`, while the F10 `"ИВЕНТЫ"` tab
  (`MatchMenu.Drawer.cs`) centralizes event testing (`Simulation.StartDuelEventRound`,
  `Simulation.SkipDuelEventTimer`).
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
  `TalentTreePanel`, `TalentVisual`, `TalentTests`):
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
  `GameHud.uss`):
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
  `LiShuwenE.cs`, `LiShuwenD.cs`, `AbilityVisuals.LiShuwen.cs`, `PatchNotesPanel.cs`):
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
  `TalentVisuals.Ikki.cs`, `PatchNotesPanel.cs`):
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
    `Unit.RoundRevivePending` clears), and `BurnModifier` (`breaksInvisibility: false` on burn DoT ticks).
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
  - **W per-pellet stun & E terrain stop**: replaced `BillyW` D-empowered dimensional-lock modifier (slot
    retired in `ModifierTypes` to preserve network IDs) with stacking `0.30` s `StunModifier` per hit pellet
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
  `PatchNotesPanel.cs`, `BillyTests.cs`):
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
  `UnitViews.BillyVfx.cs`, `PatchNotesPanel.cs`):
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
  - **Hei E, F, T, R, W & Dagger Network**: default `HeiE` dashes use `DashTerrainMode.PassThroughAndSettle`; `HeiTalents.ShadowDouble` adds a second `DashTerrainMode.Stop` recast via `HeiE.SecondDashRemaining` + `Ability.ApplyCompleteCooldown` and pass-by electrification of conductive map props (`MapPropDef.IsConductiveKind`); `HeiF` base root lowered to `1.25` s (`2.0` s and `1.25x` speed under `HeiTalents.DaggerNetwork`); `HeiT` rips `HeiWebTrapModifier` (`HeiT.CueWebRip`) for `+50%` detonation damage and `440` u knockback; `HeiDaggerWireSlowModifier.DashSpeedPercent` slows enemy dashes (`-72%`); `HeiR` normal storm `HeiR.StrikeInterval` (`0.20` s, `+30%` under Red 1, superseded by `HeiTalents.ContractorJudgment` below); `HeiW` under `HeiTalents.SkyReaper` grapples allied heroes only (keeping mid-flight enemy snatch) and uses user-requested meme titles (`Я вижу неотсосанные члены?!` / `ГРОЗА ЧЛЕНОВ`); Q/Q2/W icons and Hei portrait added to `Assets/Fbt/View/Resources/Hud/`; Dagger Network 560 u guide renders as a clipped dashed gold/emerald union perimeter mesh separated from the 110 u cyan shock zones, and Q→Q2 procedural poses are sub-tick interpolated with zero-snap handoffs.
- 2026-12-05 (updated 2026-12-13) — Match progression, dynamic capture zones & economy
  (`RoundState`, `TalentCatalog`, `ItemCatalog`, `BlackMarketState`, `MapPropDef`):
  - Dynamic `5 × 3` score-shifted capture zones (`RoundState.DefaultZoneActivationDelay`
    25 s, `RoundState.ZoneCaptureTime` 20 s) with KOTH overtime tiebreaker and smooth
    overtime shrink (`docs/archive/DECISIONS_2026_12_LOG.md`).
  - 14-node custom-emblem talent trees (`8` White / `4` Yellow / `2` Red) funded by lost
    rounds (`+1` White/loss up to `8`), first Holy Grail shard (`+1` Yellow), and hero Relic.
  - Own-base stash access (`Simulation.IsInOwnBase`), own/enemy base `1×` shop & half-price
    selling with `10` s grace refund (`RoundState.SellGraceDuration`), and `1.5×` remote
    consumable buys (`RoundState.RemoteShopPriceMultiplier`).
  - Interactive street props (`MapPropDef`, `MapPropViews`) for physics-driven combat skills.
- 2026-12-14 — Master Shirou mega-item synthesis (`Items.cs`, `SimulationMatch.cs`, `SimulationItems.cs`,
  `SimulationItems.Deployables.cs`, `Strashilka.cs`, `Squash.cs`, `GameNet.cs`, `ShiroProjectionPanel.cs`,
  `HeroPanel.Economy.cs`, `HeroPanel.ItemMenu.cs`, `ItemVisuals.cs`):
  - **Instant 0-seal synthesis over `MatchActionKind.CombineItems`**: players already pay full gold or
    Command Seals (including `+75%` BM projection tax) for both component items, so fusing them in
    inventory/workshop costs `0` seals and works during Buy Phase as well as combat (blocked only when
    dead/downed/CC'd or accessing stash outside own base). Three equivalent UI entry points (inventory
    drag-onto-partner, RMB context menu, and `ShiroProjectionPanel` R workshop) all dispatch the same
    reliable `MatchActionKind.CombineItems(slotA, slotB)`.
  - **Same-permanence recipe pairing**: every recipe pairs two 1-charge consumables (`FatePig + DoomShroom`,
    `Strashilka + Squash`, `BlinkDagger + DoomShroom`) or two permanent artifacts (`GuardCharm + VanishStep`)
    so synthesis never creates infinite consumable loops or destroys permanent items on a single cast;
    combining preserves the projected flag (`a.Projected || b.Projected`, preventing gold laundering) and adopts
    the longer cooldown.
  - **Zero-extra-byte deployable payload flags & procedural mega icons**: `StrashilkaMineAbility.HasSquashPayload`
    and `SquashAbility.LaunchedFromChest` pack into bit `0x80` of their existing stage bytes in snapshots,
    `ItemId.MegaBlinkShroom` marks its departure `ItemId.DoomShroom` projectile with `Variant = 1` for Death Recap
    attribution without duplicating shroom VFX/FoW code, and `ItemVisual` builds diagonal-split composite
    icons at runtime via `RenderTexture` blit so every HUD/Codex/DeathRecap surface automatically renders
    both ingredients.
- 2026-12-14 — Master Rin F rework (`RinBoundedField`, `RinFieldLockModifier`, `ISpatialBarrierAbility`,
  `RinBoundedFieldView`): replaced low-impact curving Gandr barrage (which overlapped Shirou F's
  projectile space and exposed Rin for `1.4` s) with an anti-mobility Crystal Bounded Field (`0.45` s cast,
  `425` u radius, `3.5 / 4.5` s) giving Rin a distinct duel/capture-zone niche synergistic with
  `ItemId.ZelretchSword`.
  - **Pre-hit spatial barrier hook**: `Simulation.Step` runs `ISpatialBarrierAbility` right after
    airborne-prop shields and before moving-attack hit checks, so blocked exterior LVL 1–2 projectiles
    and stopped `<= LVL 2/3` enemy dashes end cleanly at the rim before dealing hits across the wall.
  - **Modifier-backed containment without extra snapshot lists**: `RinFieldLockModifier` (already
    snapshot-serialized) marks enemies inside the cage, so `Ability.FollowAfterDashes` contains walking/knockback
    without an extra ID list while removing the modifier on `> LVL` dash break lets high-LVL dashes escape
    cleanly. View reuses `BaseZoneView`'s terrain-draped `Fbt/BaseZoneGround` and `Fbt/BaseZoneBarrier`
    meshes/shaders instead of duplicating cylinder geometry.
- 2026-12-14 — Playable Bruno Bucciarati, Sticky Fingers Stand, full Q–G kit & 14-node talent tree
  (`Loadouts.Bruno`, `Loadouts.BrunoStand`, `BrunoStand.cs`, `BrunoStandBarrier.cs`, `BrunoQ.cs`,
  `BrunoW.cs`, `BrunoE.cs`, `BrunoD.cs`, `BrunoR.cs`, `BrunoT.cs`, `BrunoTArrivederci.cs`,
  `BrunoCombo.cs`, `BrunoTalents.cs`, `BrunoTalentModifiers.cs`, `AbilityRoles.cs`,
  `UnitViews.Bruno.cs`, `BrunoZipperVfx.cs`, `BrunoBodyZipperVfx.cs`):
  - **Shared-HP Stand companion (`Unit.SharesOwnerHealth`, `IBasicAttackProxyAbility`)**: Sticky
    Fingers spawns as a targetable `UnitKind.Decoy` (`40%` MR vs Bruno's `0%` MR, `500` u leash,
    independent stuns, unified teleports) sharing Bruno's HP pool; dashes/projectiles hit only the
    first contacted member while same-tick simultaneous AoE splits `50% / 50%` across both (incl.
    `Simulation.TrySplitSharedPairBlockedHit`), and Sticky Fingers executes melee
    auto-attacks while active.
  - **Surface portals, vector Q/W, staggered E, frontal D barrier & Arrivederci**: `BrunoD` (slot F)
    anchors up to `3` (`4` with `BrunoTalents.DeepPocket`) ground portals via
    `IGroundZoneInteractAbility` / `IAllyGroundZoneInteractAbility` /
    `IHiddenItemCastOriginAbility`; `BrunoQ` supports portal-to-portal
    vector casts (`IVectorBounceAbility.VectorPreviewStartsAtHit`); `BrunoW` lays an interactive
    ground track with mid-ride Q kick / W reverse; `BrunoE` / `BrunoEUnzip` attach 3 staggered rifts
    (`0.10` s apart); `BrunoStandBarrier` (slot D) provides a `180`-degree LVL 1 frontal barrier
    (`25%` Max HP) whose barrier pool still absorbs frontal LVL 2+ hits before overflow via
    `Simulation.RecordBlockedBarrierDamage`; `BrunoT` punishes airborne enemies (`3` stacks →
    `BrunoTArrivederci` with non-lethal upward barrage + lethal zipper shatter); `BrunoZipperMarkModifier`
    uses `0.50` s `BrunoZipperMarkModifier.DetonateGraceRemaining` before distance detonation.
- 2026-12-14 — Metal Bat & Ricardo `>= 75` counter threshold, Metal Bat Red 1 tuning & post-death bat fix
  (`MetalBatT.cs`, `MetalBatTalents.cs`, `RicardoF.cs`, `metal_bat.fbtmodel.json`, `Bodygroups.cs`,
  `UnitViews.StatusFx.cs`): unified `>= 75` minimum damage for `MetalBatTUnbroken.CounterMinDamage`
  and `RicardoF.CounterMinDamage` (incl. `RicardoDFamily`), trimmed `MetalBatTalents.UnbrokenSpirit`
  (`15% → 10%` max MR, `2.5 → 2.0` STR per 10 Spirit), and added `Bodygroups.ResetToDefaults` plus
  frame-0 bat visibility in `metal_bat.fbtmodel.json` so `mesh_bat_dropped` never floats after respawn.
- 2026-12-15 — Master Len upgraded R (`LenSleepOrb`, `LenSnowstorm`, `LenSleepMarkModifier`,
  `LenSleepSightModifier`, `LenSnowstormDebuffModifier`, `MapNavGrid.ZoneSnow`, `LenSnowArenaView`): adapted WC3
  `jo_fbt` White Len Fantasy·Bubble (`'A048'`, `TX_paomo1.mdx`, `tx_paomo2213.mdx`, `SleepSpecialArt.mdx`,
  `SleepTarget.mdx`, `0.70` s windup synced to `spell8` hand-thrust frame `f=439`, wall/enemy-piercing orb) into Len's
  Master-Upgrade slot R (cat-only cast that exits cat form, `120` s CD, `0` seals) with a `3` s `-75%` per-target sight
  debuff against Len's Hero (`LenSleepSightModifier`), matching `3` s "Zzz" mark (`Ability.TargetMarkLabel` /
  `Ability.TargetMarkStyleClass`), and an R2 recast (`1000` u range centered on Len's Hero, `360` s separate CD)
  playing a `1.25` s mirror-shatter cinematic (`LenSnowstormStage.Intro`, `LenSnowstormIntroModifier` via
  `Modifier.GrantsComboProtection` + `LenSnowstormIntroModifier.RevealToTeam` so both duelists' `FollowCamera` push in onto Len, crisp
  `GameHud.TriggerGlassShatter` screen-space mirror fracture/shards + `LenSnowTransitionFx` fast 0.35 s world crystal
  snap instead of oversized `DeathAnimVE.mdx`/`SB.mdx`) before resetting Len's F cooldown (`LenDream`/`LenSwap`) and
  pulling Len's Hero and one marked enemy into a 20 s isolated snowy duel arena (`-35%` enemy move speed, `400` u
  isolated enemy vision).
  - **Off-map `MapNavGrid.ZoneSnow` pocket arena (`ZoneId = 4`)**: placed in Fuyuki's empty SW quadrant
    (`(-5888, -5120)`, walk radius `1536` u, flat height `256` u) and stamped automatically on nav load
    when absent in `fuyuki.nav.bytes` (as well as natively in `FuyukiNavBaker`), avoiding a forced full
    scene rebake while letting `MapWorld`, `FollowCamera`, `HudMinimap`, and `FogOfWarView` treat `"snow"`
    like `aotk`/`ubw`. `LenSnowArenaView` builds an expansive 78 m snow-covered winter ground (512×512
    albedo + normal map on `Fbt/Map/FuyukiBuilding` for native FoW, steep natural perimeter snowbank rim ringed
    continuously by snow-capped cliff boulders and 2-tier winter pines so players clearly see where the clearing ends
    without artificial barrier walls). The storm itself combines 2 soft billowing FoW-aware snow-mist
    meshes (`Assets/Fbt/View/Resources/LenBlizzardVeil.shader`, terrain-conforming ground spindrift +
    airborne whiteout mist with grazing-angle fade) with 3 camera-anchored depth layers of dense
    alpha-blended matte snowflakes & laminar sleet (`Assets/Fbt/View/Resources/LenBlizzardSnow.shader`,
    2×2 organic snow-clump atlas, camera-near fade, zero curl-noise on stretched quads, ground
    kill-plane + world-Y soft ground fade, FoW tinting) instead of vertical ground billboards or
    additive dots, eliminating streak jitter, glowing orbs over FoW, and floor-clipping seams. Inside
    `MapNavGrid.ZoneSnow`, `LenSnowArenaView` drives hero-agnostic `ViewClock.StepEnvironmentMuffle` so
    `UnitViews`, `VfxSoundPlayer`, `GameAudioManager`, and `BlackMarketPanel` heavily duck (`~7.5%` SFX,
    `~4%` music) and low-pass filter (`~380 Hz`) all combat, ability, and UI sounds while the stereo gale
    dominates; at most one `LenSnowstorm` duel occupies `MapNavGrid.ZoneSnow` at a time so mirror matches
    cannot collide inside the same pocket arena.
  - **General `Modifier.IsolatesOwnerVision` / `Modifier.TryGetPersonalTargetVisionMultiplier` hooks &
    unclashable reflector guard**: instead of Len-specific branches in `Simulation.IsVisionIsolated` or
    `Simulation.IsVisibleTo`, `Modifier.IsolatesOwnerVision` lets `LenSnowstormDebuffModifier` isolate only
    the trapped enemy's vision (`400` u), while `Modifier.TryGetPersonalTargetVisionMultiplier` lets
    `LenSleepSightModifier` cut personal sight of Len's Hero by 75% (ignoring shared ally/ward/base/zone
    sight for that Hero while leaving normal map vision untouched). Guarding `IProjectileReflector` in
    `SimulationProjectile.cs` on `(CollideWithAttacks || Level > 0)` ensures unclashable `Level = 0` utility
    orbs cannot be reflected by `MetalBatF`. `Simulation.SetMasterLoadout` cancels active master abilities so
    switching Master mid-storm cleanly returns duelists to Fuyuki.
- 2026-12-15 — Hei Red 1 (`HeiTalents.ContractorJudgment`), Yellow 3 (`HeiTalents.AirVolley`) & passive night vision
  (`Ability.cs`, `AbilityRoles.cs`, `SimulationOrders.cs`, `SimulationItems.Deployables.cs`, `HeiTalents.cs`,
  `HeiD.cs`, `HeiF.cs`, `HeiW.cs`, `HeiR.cs`, `HeiR.Judgment.cs`, `HeiModifiers.cs`, `UnitBars.ConditionBar.cs`):
  - **Pre-stealth-break Condition 3 capture**: `SimulationOrders.cs` strips `InvisibleModifier` before calling
    `Ability.PrepareCast`; setting `HeiR.BreaksInvisibilityOnCast => false` and removing `InvisibleModifier` inside
    `HeiR.PrepareCast` right after evaluating `HeiR.EvaluateLightningConditions` ensures invisibility counts toward
    "enemy did not see Hei" while still breaking stealth on cast start.
  - **Target-aware range & `Simulation.IsNight`**: extended `Ability.UnitCastRangeFor(Simulation, Unit, Unit)`
    (defaulting to `UnitCastRangeFor(Unit)`) so 4+ lightning conditions unlock global (`0` = unlimited) targeted R
    range while 0–3 scale `450 + 50/bolt` u; centralized `Simulation.IsNight` (`IsNightForced || ((RoundNumber - 1) % 4 == 1)`
    matching `MapSky.RoundOrder`) and `IPassiveStatsAbility.VisionRadiusBonus(Simulation, Unit)` so Hei's `+200` u
    night passive and Condition 4 share one deterministic Core check.
  - **Hero-agnostic caster-only overhead condition bar**: added `ITargetConditionBarAbility` /
    `TargetConditionBarState` in `AbilityRoles.cs` and `UnitBars.ConditionBar.cs` (procedurally rasterized lightning
    textures, zero per-frame Yoga dirties) evaluated strictly for `sim.GetUnit(own.Id)`, keeping `UnitBars` free of
    hero references while hiding the bolts from allies and enemies.
  - **Per-round Condition 5 & single-impact pure strikes**: `HeiR` tracks targeted-R victim IDs within the current round
    (cleared on `Ability.OnRoundReset` and `Ability.ResetSnapshotState`, serialized in snapshots); at 2+ bolts the 7 strikes
    accumulate as `DamageKind.Pure` and resolve together with the magical finisher in one impact; `HeiRMarkModifier`
    reuses `Modifier.TryGetPersonalTargetVisionMultiplier` (`-9%`/stack, returning `false` at `0` stacks so shared
    team sight stays intact at 0 bolts). Airborne W→R is target-only, while `HeiE` supports smooth airborne launches
    from W via `HeiE.LaunchHeight` + `HeiW.CancelActiveWithoutSettle`.
  - **4+ bolt shadow infiltration**: at 4–5 lightning stacks, `HeiR` reuses the `0.8` s cast window
    (`HeiR.IsShadowEntering`) for the ground sink / airborne W blue-shadow dissolve VFX, then enters `HeiR.ShadowActive`
    on the target (`HeiTalents.RedR4ShadowMaxDuration` = `5` s at 4 bolts, `HeiTalents.RedR5ShadowMaxDuration` = `10` s
    at 5 bolts) with cooldown deferred until recast R, timer expiry (auto-releasing the 4/5-bolt storm), host death, or
    dispel ejection (`HeiR.CueDispelBroken`).
  - **Team vision spots & night lights-out hooks**: added hero-agnostic `ITeamVisionSpotsAbility` / `AbilityVisionSpot`
    (polled zero-alloc in `Simulation.HasTeamSight` and cached in `FogOfWarView`) so Yellow 2 (`HeiTalents.FakeDeath`)
    lets daggers and F pierce buildings while daggers grant `380` u unobstructed sight, and added `Ability.DisablesNightLightsActive` →
    `Simulation.AreNightLightsDisabled` → `MapSky.SetNightLampScale(0f, 0.25f)` so Yellow 3's separate airborne W+T
    skill (`HeiTAirDrop`) extinguishes night streetlights/windows without forcing night during daytime rounds; on
    touchdown after a brief `0.14` s mid-air charged-palm windup (`HeiW.AirTDropWindupRemaining`), `HeiTAirDrop` drives
    a serialized expanding electric wave (`HeiTAirDrop.WaveActive`, `1850` u/s up to `2000` u) that progressively
    electrifies props and shocks swept enemies 3× (`HeiTAirDrop.CueWaveShock` / `HeiTAirDrop.CueWaveProp`).
- 2026-12-17 — Tohno Shiki stance-swap kit (`TohnoShikiD`, `TohnoShikiQ`/`TohnoShikiW`/`TohnoShikiE`/`TohnoShikiR`,
  `NanayaQ`/`NanayaW`/`NanayaE`, `TohnoShikiLoadoutView`, `AbilityVisuals.TohnoShiki.cs`):
  - **Active stance swap on existing slot pipeline**: `TohnoShikiD` (`Ability.IsInstantToggle`,
    `Ability.BypassesOrderBuffer`, `Ability.CanUseWhileStunned`) swaps Q/W/E via `Ability.OverrideSlotForm`
    (matching `Ability.CastFrom` on `NanayaQ`/`NanayaW`/`NanayaE`) and hides R via `Ability.HidesOtherSlots`
    (paired with `TohnoShikiR.CanCast` checking `!TohnoShikiD.IsNanayaStance(caster)`), so all 8 abilities stay in
    `Unit.Abilities` with independent cooldowns, automatic HUD alt-pip swap, and zero shared-HUD hero checks.
  - **`TohnoShikiR` (17·Split) & Nanaya dash pacing**: adapted WC3's `448`-MS scale (`4500–6700` u/s) down to
    `fbt_unity`'s `340`-MS arena pacing (`2150–3230` u/s dashes, `520–650` u ranges, `TohnoShikiR` `0.48` s leap over
    `750` u with `Ability.IsDirectOnlyActive` and custom LVL 2 dash-clash check inside the `1.35` s `−80%`
    `TohnoShikiRSlowModifier` window).
  - **`toono_shiki2` animation sync & stance presentation**: added a neutral `UnitViews.IUnitLoadoutView.StepHeroView`
    hook so `TohnoShikiLoadoutView` drives multi-phase dash/flurry/air animations, pooled afterimages, and live
    `NanayaW` flying knives without fighting `UnitViews`'s generic `AbilityVisual.DashClip`/`DashEnd` overwrites; replaced the broken
    non-uniform-scaled `3` clip with `walk` sprint + `spell_four` pivot cut on `TohnoShikiQ`, `spell_channel_one`
    launch + `spell_channel_four` mid-air somersault slam (`230` u launch height) on `TohnoShikiE`, `spell_four` +
    `spell_two` on Nanaya skills, authentic WC3 MDX/audio (e_basicstrike_blue, shikindg/shikindg2, re1/re2/re211,
    Mystic Eye iris, shiki knive, `Assets/Art/Audio/Resources/Audio/TohnoShiki/`), and glasses-off
    `stand_alternate`/`walk_alternate` for Nanaya stance instead of a tinted body aura.
- 2026-12-19 — Tohno Shiki isolated Mindscape QTE evolution trial (`OrderKind.QteInput`, `IQteTrialAbility`,
  `TohnoQteTrial`, `TohnoShikiD`, `TohnoQteArenaView`, `TohnoQteDirectorView`, `QteTrialOverlay`):
  - **Off-map Mindscape stage + hero-agnostic `IQteTrialAbility` pipeline**: instead of carving navmesh geometry or
    pausing the match for other players, `TohnoShikiD` isolates only Tohno via `Ability.IsHiddenFromMapActive`,
    `Ability.IsComboProtectedActive`, `Ability.IsComboAnchoredActive`, `Ability.BlocksActions`, `Ability.BlocksOrder`,
    and `ICaptureZoneExcludedAbility` while `TohnoQteTrial` steps deterministically at 60 Hz (`OrderKind.QteInput`
    flows over `InputPacket` alongside combat orders, and `QteTrialOverlay` / `PlayerInput` depend strictly on
    `IQteTrialAbility` with zero hero references). For the owning player only, `TohnoQteDirectorView` stages a
    dedicated 3D Mindscape (`TohnoQteArenaView` at off-map world coords with `UnitViews.QueueSideComboCamera`
    black backdrop and hidden HUD), keeping all Fuyuki combatants uninterrupted.
  - **Custom Mindscape URP shaders, full lighting isolation & WC3 legacy-rig animation blending**: Fuyuki's daytime
    directional light, `MapSky` preset transitions, and scene fog wash out standard `URP/Lit` floors and vary
    Mindscape brightness across rounds. `TohnoQteArenaView` therefore uses two custom URP shaders
    (`QteMindscapeFloor.shader` with `Transparent-20` feathered outer alpha + surgical obsidian glass `fwidth()`
    antialiased Death Lines so the outer rim never slices the Blood Moon corona, and `QteMindscapeMoon.shader` at
    `Transparent-40` anchored to the `-X` sky backdrop with 42% yaw parallax, `One/One` additive mist clouds, and
    strictly glow-gated cyan ring so dimmed portraits sit against pure void), sets `MapSky.SuppressMapSkyLighting`
    while disabling Fuyuki directional lights, and drives a deterministic 4-light anime rig (camera-relative lunar
    key + Blood-Moon crimson rim + per-fighter upper-torso cyan/violet rims positioned along the world-space duel axis
    with tight `4.1` m range and portrait intensity trim so `-X` reverse cuts never invert fighter rim colors or blow out
    close-up faces).
    (Rejected: static world-space Moon quad + camera-right-offset rim lights + 4-sided silhouette shards + low floor
    bounce point light + dimming Fuyuki's sun by `0.22×` — caused swapped cyan/violet lights on `-X` cuts, pitch-black
    silhouettes, blown-out ankles, chopped Moon coronas, and 4.5× brightness variance across Fuyuki presets.)
    In `TohnoQteActor`, rigs snapshot bone rest transforms on spawn, preserve glasses-in-hand prop (Geoset_5) during
    Act 9's unobstructed low-angle frontal morph → stand_alternate Mystic Eyes reveal, and provide deterministic
    `TohnoQteActor.SampleChoreoPose` paired with zero-allocation bone-pose crossfade (`TohnoQteActor.StepPoseBlend`,
    `TohnoQteActor.ResetPoseBlend`, smoothstep-interpolating cached live bone transforms across clip switches before
    compensating up to `2.81` m of WC3 horizontal chest-bone drift, eliminating 1-frame puppet snaps across all 12
    acts and producing a smooth `0.32` s rise in Act 12E into `TohnoQtePhase.OutroWin`).
  - **Unified choreography clock, 180°-rule camera sync, 3-tier VFX escalation & 12-act two-way QTE architecture**: auto-evolution at 100 stacks
    defers safely while Tohno is stunned, knocked back, combo-anchored, casting, dashing, or mid-skill (never escaping
    enemy CC or combos); `TohnoQteOpponent.EnemyNanaya` serves as the reference choreography with 12 alternating two-way
    acts across 4 chapters (`Q→Q→W→W→E→E→Q→E→W→Q→W→R`, ~20 s total, accelerating chapter tempo `0.72` s → `0.58` s windows,
    `SweetSpotCenter = 0.72` so late-Miss is honest & reachable, no static `Space` Clash via `TohnoQteTrial.UsesClashPhase`,
    stable high sentinel byte IDs for `TohnoQtePhase.Clash`/`TohnoQtePhase.OutroWin`/`TohnoQtePhase.OutroFail` so adding
    beats never shifts HUD checks) tagged by `QtePromptRole` (`QtePromptRole.Defense` / `QtePromptRole.Offense` /
    `QtePromptRole.Finisher`) with distinct `QteTrialOverlay` reticles, culminating in `TohnoQteG2Finisher` (Act 12: wide
    two-shot knife throw in bullet-time → anchored blade-slash mid-air intercept → full WC3 Tohno G2 multi-cut execution
    inside `TohnoQtePhase.Beat12`'s `3.55` s hit aftermath with full HitStop headroom — Slash 1 low leg-cut + freeze,
    dramatic non-interactive `-X` reverse cut via dual-hemisphere Blood Moon parallax in `TohnoQteArenaView` + Slash 2 +
    freeze, tight face & raised-knife close-up with razor cyan tip gleam, and wide execution plunge where Nanaya arches
    backward tall while Tohno rises upright before `TohnoQtePhase.OutroWin` so fighters never double-kneel, while capping
    missed Act 12 aftermath to `0.78` s). `TohnoQteOpponent.EnemyTohno` mirrors the same 12-act, 4-chapter, no-Clash
    standard from Nanaya's perspective (`TohnoQteTohnoChoreography` + `TohnoQteNanayaG4Finisher`: `Q→Q→W→E→Q→Q→W→E→E→W→Q→R`
    mapped to Nanaya's real skill slots, playing Nanaya on the left with predatory violet-crimson HUD/rim palette against
    Enemy Tohno on the right with icy-cyan rim — Act 3 live 3D `shiki knive.mdx` throw deflected into grounded vertical
    axe-kick `spell_slam_six`, Act 4 Kyokushi decoy + behind-the-back cross-through slash, Act 5 lateral duck-weave into
    rising `spell_slam_five`, Act 6 orbiting `shikindg2` reverse-grip flurry, Act 7 Enemy Tohno glasses-in-hand `morph`
    portrait with Geoset_5 prop, Act 8 authentic WC3 G4 backward shadow-ghost vanish opener, and 4 interactive G4 beats
    across Acts 9–12 — flank clones with clone-anchored floor pools & isolated center cyan light, twin orbit & high/low
    asymmetric scissor-leap X-slash + `!blood-special-2`/`biaoxue_2` crimson geyser launch, high-altitude aerial void
    barrage with `-38°` backward-pitched Tohno against the Blood Moon, and YZ-plane `86°` giant vertical sky-to-floor
    cleave + foreground 3/4 turn-away hero landing with suspended crimson blood burst + collapsed hands-and-knees ground
    slam into `TohnoQtePhase.OutroWin`). Only `TohnoQteOpponent.EnemyBoth` currently
    retains the interim 4-beat + `Space` Clash structure until promoted to a bespoke choreography; failing returns Tohno
    unevolved to `TohnoQteTrial.ReturnPosition` with a `qte_fail_stack_penalty` rollback (`25`).
    `TohnoQteDirectorView` mirrors `FollowCamera`'s exact exponential position/FOV smoothing (with fast FOV response for
    crisp crash-zoom punches) so `TohnoQteArenaView` Moon/lights and 3D-projected `QteTrialOverlay` reticles stay locked
    to the live gliding camera, clears lingering afterimages alongside `TohnoQteDirectorView.TrimActiveFx` on hard cuts
    (`TohnoQteDirectorView.ClearAfterimages`), and pre-warms freshly spawned impact MDX effects at `2.35×` across their
    initial `0.165` s MDX age window during HitStop so Death-Lines (`re1`/`re2`), vertical cleaves, and crimson bursts
    snap open to peak extension inside the frozen impact frame instead of stalling at `t = 0`. `TohnoQteNanayaChoreography`
    preserves the 180-degree rule across all interactive beats
    (keeping `+X` hemisphere angles + clean `+X` 3/4 flurry sweep so Tohno stays left and Nanaya right during prompts;
    reserving `-X` cuts for non-interactive G2 execution, paired with `TohnoQteDirectorView.TrimActiveFx`), samples exact
    bone-measured forward blade-extension peaks (spell_three 0.70 s, attack_1 0.35 s, spell_four 0.42 s, attack
    0.93 s, spell_one_alternate 1.84 s) with gap-clamped contact sparks, and drives QTE-owned `VfxPlayer` clocks
    (`1.0×` → `0.34×` via `TohnoQteDirectorView.BulletTimeAnimRate`, `0.04×` post-burst hit-stop). VFX follow a strict 3-tier
    escalation: glasses-ON acts use metallic glints, razor flash needles, sonic shock rings, rolled crescents,
    flurry ribbons, and shadow blinks with zero Death-Lines; glasses-OFF acts unlock scaled, offset cyan/crimson
    Death-Lines; climax acts add crimson blood sprays + crossed spatial beams + sonic burst. (Rejected: `UnitViews.SpawnTimed`,
    decoupled `AnimationState.speed`, freezing `0`-age MDX slashes at `0.02×` during HitStop, upright `stand_hit_2` in mid-air,
    symmetrical co-altitude clone leaps, horizontal-split slow-mo kicks, oversized cartoon starbursts, stacked Death-Line
    white cores, flat grey shatter triangles, and `-X` interactive flips — all broke spatial readability or hid blades.)
- 2026-12-20 — Nanaya F wall-kick parkour (`NanayaF`, `NanayaFRouteOrder`, `IBuildingTargetAbility`,
  `IWallChainPreviewAbility`, `NanayaFView`):
  - **Building-perch route planning + native per-segment `Simulation.StartDash`**: `NanayaF` reuses
    `MapNavGrid.Buildings` + `MapWorld.TryPickBuilding` / `MapWorld.TryGetBuildingBounds` via neutral
    `IBuildingTargetAbility` and `IWallChainPreviewAbility` role interfaces (carrying real 3D building height through
    `Order.CastLine` with Core clamping), keeping `PlayerInput` and `GameHud` hero-agnostic. Executing each rebound
    as a native LVL 2 `DashTerrainMode.PassThrough` dash (and `DashTerrainMode.PassThroughAndSettle` on the final
    ground dive) separated by a `0.06` s `NanayaFPhase.WallKickPause` guarantees full LVL clash/barrier/shield
    fidelity and lets repeated crossings slice enemies with diminishing repeat damage while escalating per bounce.
    (Rejected: custom `Ability.StepAbility` line sweep bypassing `Simulation.StartDash` — would duplicate clash/barrier logic;
    hardcoding building heights — mismatched tall vs low Fuyuki roofs.)
- 2026-12-20 — True Tohno form (`TohnoEvolution.TrueTohno`, `TohnoShikiD`, `TohnoDeferredDamageModifier`, `SatsujinkiF`,
  `TrueTohnoCombo`, `Ability.IsComboFor`, `Modifier.DeferredDamageAmount`, `Unit.DeferredDamage`, `TrueTohnoGComboView`,
  `TrueTohnoGComboCam`):
  - **Context-aware `Ability.IsComboFor(Unit)` for form-remapped D Eyes + F Death Fissure + G Fatal Strike**: in
    `TohnoEvolution.TrueTohno`, `TohnoShikiD.OverrideSlotForm` remaps D (`TohnoShikiD` itself, with
    `BypassesOrderBuffer => Evolution != TohnoEvolution.TrueTohno`) → `TohnoShikiCombo` and G (`TohnoShikiCombo`) →
    `TrueTohnoCombo`, while slot F exposes `SatsujinkiF` (removed from `TohnoEvolution.Satsujinki` so Death Fissure
    belongs exclusively to True Tohno) and `HeroPanel` keeps slot layout bound to base slot `Ability.IsCombo`. Overriding
    `Ability.IsComboFor(Unit)` on `TohnoShikiCombo` (returning `false` in `TohnoEvolution.TrueTohno`) keeps shared
    `SimulationOrders.cs`, `SimulationCombat.cs`, `SimulationItems.cs`, and `DuelTopBar` hero-agnostic so Mystic Eyes on D
    is usable during Duel, refreshable by non-combo resets, interruptible like a regular D skill, and never falsely
    combo-anchored, while `TrueTohnoCombo` holds full G-combo rules. (Rejected: duplicating `TohnoShikiCombo` into a
    second ability class — would split permanent vision cap state.)
  - **Pending-settle + gradual-drain `TohnoDeferredDamageModifier` + neutral grey HP-bar overlay**: True Tohno's Q/W/E/R/F
    deal normal damage and store 30% of dealt damage into `TohnoDeferredDamageModifier` (registered append-only in
    `ModifierTypes`, using `Remaining = 9999f` with `InfiniteDuration == false` so `Simulation` steps it every tick). When
    triggered by `TohnoShikiR` or any skill under Mystic Eyes, each hit consumes `max(dealt * 0.60, peak * 0.08)` from
    `TohnoDeferredDamageModifier.StoredDamage` via `Simulation.ApplyStoredDamage` (pre-mitigated, no double
    scaling/recursion) while freshly generated wounds wait `0.28` s in `TohnoDeferredDamageModifier.PendingDamage` before
    promoting to `TohnoDeferredDamageModifier.StoredDamage`. Exposing neutral `Modifier.DeferredDamageAmount` + `Unit.DeferredDamage` (mirroring
    `Modifier.BarrierAmount`/`Unit.Barrier`) lets shared `HudBars.cs` (`GradientBar`), `UnitBars`, and `HeroPanel` render a steel-grey
    deferred-damage segment inside the right edge of current HP with zero hero checks, alongside HUD debuff badge
    and `TrueTohnoCombo`'s `< 35%` effective-HP execute check (`Health - TotalDeferredDamage < 0.35 * MaxHealth`).
    (Rejected: dumping 100% deferred damage on a single R slash — felt like instant burst rather than Death-Line unraveling.)
  - **Smooth C1-continuous `SatsujinkiF` (YY_F2) flight & live drop-beside-Tohno**: replaced WC3's exponential `0.8^(t/0.02)`
    dive snap (which teleported 67% of remaining distance in the first `0.10` s) with a C1-matched parabolic climb
    (`AscentHorizontalFrac = 0.60f`, sine height) and smooth accelerating dive (`0.84*u + 0.16*u^2` horizontal, `u^1.55`
    vertical), adapted `TohnoShikiStage1View` to `toono_shiki2.fbx`'s single continuous `spell_slam` (`1.50` s, WC3 SEQ #21)
    with drift-clamped phase syncing, and moved `TohnoVoidBanishModifier` drop placement to live resolution on
    `StageBanished -> StageFalling` (`130` u ahead of `Modifier.Caster` `Unit.Position`, fanned for multi-victim banishes, clamped on nav)
    so banished enemies always drop right beside Tohno.
  - **Live-Fuyuki WC3 YY_GYC (`TrueTohnoCombo`, `TrueTohnoGComboView`, `TrueTohnoGComboCam`)**: omits WC3's `e01J` black
    dome (`BlackBackdrop = false`, `FarClipPlane = 0`) so True Tohno G blends naturally with other combos over the live
    Fuyuki map. Deterministic piecewise sampling of `sequence_39` → `spell_two_alternate` with exact `0.42`/`0.58`/`1.04` s
    freeze holds and bind-pose reset (`TohnoComboCloneRig` + `Bodygroups.Init`) prevents unkeyed neck/head bone drift;
    neutral `UnitViews.HideCinematicMeshFor` hides any victim mesh per frame without hero checks. Authentic
    `fbt.w3x`/`jo_fbt` MDX assets are used 1-to-1 (`orgia mode6.mdx`, `slash_ref2_e.mdx`, `slash_ref4_e.mdx`, `re1.mdx`,
    `starcyclenoneshockwave.mdx`, `27208` B `deathanimve.mdx` + `pieces.png`, `kuriyamaq.mdx`), `TrueTohnoCombo.RushDistWc3 = 198f`,
    and WC3 4:3 Hor+ vertical FoV frames all 5 cuts cleanly on 16:9 screens. (Only camera shortcut: Cut 3's singular
    `0° → 90°` WC3 hFoV starts at `44° → 72°`.)
  - **True Tohno T (`TrueTohnoT`, `TrueTohnoTView`, `TrueTohnoTVfx.shader`)**: appended at ability index `19` (`Loadouts.TohnoShikiSlots[6] = 19`, hidden outside `TohnoEvolution.TrueTohno` via `Ability.IsHiddenSlot`) so no existing Tohno/Nanaya ability indices shift. Entry uses native LVL 3 `Simulation.StartDash` (preserving built-in dash clashes, deflection, and wall clamping) and transitions on grabbable hit into 6 dispellable-stun crossing zig-zag passes (`Simulation.CanGrabEnemy` + per-strike `Simulation.ResolveDefense`, never setting `Ability.IsComboAnchoredActive` and aborting cleanly on caster stun/root or target dispel/escape/displacement). Hit #7 detonates `65%` (not `100%`) of accumulated `TohnoDeferredDamageModifier` so T pays off Death-Line stacking mid-fight while keeping `TrueTohnoCombo`'s `100%` burst and `< 30%` instant execute distinct. World-space `TrueTohnoTVfx.shader` uses camera-aligned axial beam billboarding (`TrueTohnoTView.ComputeAxialBeamRotation`) so the final cyan-white lunge streak never goes edge-on in N/S casts, plus needle-tapered `boxMask` clipping on giant X-slashes to prevent quad-corner artifacts. (Rejected: fixed Euler-pitched beam quad — vanished edge-on when cast North/South; camera-hijacking 5 s cutscene — conflicted with fast real-time 4v4 T-slot combat.)
- 2026-12-21 — Pure Nanaya counter G combo (`PureNanayaCombo`, `PureNanayaGComboView`, `PureNanayaGComboCam`, `TohnoComboCloneRig`):
  - **Live `MdxInstance` mesh for `e01N` opener without mutating `qiye1.fbx`**: WC3 QY_G2 spawns `e01N` (`nanaya shiki.mdx`,
    SEQ 0 spanning `15333..17000` ms) for the `0.00..0.52` s backstep-spin-overhead-knife opener, whereas `qiye1.fbx`'s
    `spell_five` was trimmed to `15880..17000` ms (mid-leap). `PureNanayaGComboView` renders `war3mapimported/nanaya shiki.mdx`
    directly through `MdxInstance` (`UnitScale = 0.74f`, exact `1.905` m match to `qiye1.fbx`) onto a live URP `MeshRenderer`
    sharing `qiye1.fbx`'s HeroLitTwoSided material and lazy `Fbt/ParticleModel` fade, preserving 1-to-1 opener staging
    without re-authoring `qiye1.fbx`. Shared `TohnoComboCloneRig` (Rule of Two) serves both `TrueTohnoGComboView` and
    `PureNanayaGComboView` for rest-pose-safe `Animation` sampling and smooth alpha fade.
  - **No black backdrop & fair duel counter rules**: per design, `PureNanayaGComboCam` omits WC3's `e01J` black dome
    (`BlackBackdrop = false`, `FarClipPlane = 0`) so all 4 WC3 cuts (preserving WC3's `0.52 → 1.00` timer jump = `2.72` s
    wall-clock) play over live Fuyuki. During the `1.00` s `PureNanayaComboStage.Stance`, Pure Nanaya moves/acts freely with
    zero false invulnerability or combo-anchoring; single non-DoT enemy hits `>= 75` trigger the LVL 4 counter (respecting
    LVL 4+ defenses and `Unit.IsComboProtected`/`Unit.IsComboAnchored`), finishing with `11.0 × AGI` magical damage or execution at
    `<= 40%` HP (adapted from WC3's `60%` for `2000`-HP duels) plus `2.00` s stun. (Rejected: `qiye1.fbx` `spell_five`
    fallback — loses the iconic backstep-spin knife raise; keeping WC3's `e01J` black dome — hides live Fuyuki.)
  - **Camera polish on Cut 0 / Cut 2 / Cut 3 (WC3 Cut 1 preserved 1-to-1)**: Cut 1 keeps exact WC3 `0.82–1.03` s timing,
    Clone 2 `spell_slam_three`, and `1.03` s throw slash (`PureNanayaCombo.OpenerTicks = 31`, `PureNanayaCombo.ThrowSetupTicks = 31`,
    `PureNanayaCombo.ThrowCutRelTicks = 18`). Camera polish applies to Cut 0 (backstep-tracked `148°` front-3/4 zoom with
    knife headroom), Cut 2 (`0.21` s low-lag RushSlide, `218→206` Z headroom for upside-down boots, subtle NeckSnap punch),
    Cut 3 (aerial-ghost headroom settling onto WC3's kneeling pose), monotonic sub-tick `visualElapsed`, and ledge-safe
    `WorldScale.GroundY` floor clamping.
- 2026-12-21 — Pure Nanaya awakening visual from jo_fbt QY_G (`TohnoShikiD`, `PureNanayaAwakeningView`):
  - **1-to-1 `13.50` s (`810`-tick) visual-only awakening with visible-on-map protection**: `TohnoShikiD.PureNanayaAwakeningTicks`
    drives the exact jo_fbt A0AV / Trig_QY_G timeline (`0.00` s sit + QY-T1 + `dream_filter_mask.png` + 5 s camera orbit,
    `1.00–11.50` s `orgia mode6.mdx` + 22 `qy_0.png`..`qy_13.png` fullscreen flashes & QY-T2 heartbeats, `11.50` s stand-up reveal as
    `qiye1.fbx` with `UnitViews.SideComboCamera.SnapOnExit` instant camera reset + QY-T3 + QY-T2 + YY-F3 + QY-T voice line + `2.50` s black fade + `11.60–12.20` s white sitting ghost,
    `12.50` s `orgia mode6.mdx` `VfxPlayer.Effect.Stop` Death fade, `13.50` s unlock) with zero post-awakening buffs, heals, night override, or
    49 s QY-CusBGM. Uses `Ability.IsComboProtectedActive` + `Ability.IsComboAnchoredActive` + `Ability.BlocksActions` + `Ability.BlocksOrder` +
    `ICaptureZoneExcludedAbility` while keeping `Ability.IsHiddenFromMapActive` false so enemies and allies watch the seated awakening
    (mirroring WC3 Locust A00B); shared HUD (`HeroPanel`, `DuelTopBar`, `HudModifiers`) distinguishes non-combo `Unit.ComboProtectedSourceAbility`
    from active G combos so awakening never falsely lights up Pure Nanaya's G slot. Auto-evolution defers while stunned, mid-cast/dash/own-skill, or inside an enemy combo so
    an automatic stack threshold never cancels active skills or breaks enemy CC/combos; `TohnoShikiD.CompleteEvolution` (`playAwakening: false`
    default) keeps unit-test fixtures instant while live transitions and F10 Preset 7 play the awakening. (Rejected: non-blocking overlay —
    impossible to fight blindfolded behind 22 opaque fullscreen CGs; keeping QY_G_Duang buff/night/heal — user requested visual only.)
- 2026-12-18 — Valencina (Limbus Company, Thumb Nursefather) model import (`Assets/Art/Heroes/valencina/valencina.fbx`, `Assets/Art/Heroes/valencina/valencina.fbtmodel.json`):
  - Source is the user's own VRChat avatar bundle (.vrca, Unity 2022.3). UnityPy dumps transforms, skinned meshes (weights, bindposes, blendshapes) and materials; a Blender 5.3 script rebuilds one armature from the saved pose and exports FBX for `VmdlModelImporter` (Legacy, `1 u = 1 cm`). Rig scripts and the .blend live outside git in the local inbox (valencina_limbus/_rig).
  - Rest pose = the avatar's saved T-pose with VRC constraints already solved: both scabbards hang on the hip sheath points (Sheath_1/Sheath_2 under SheathRoot), each blade sits in its scabbard slot (Sword_N under Sword_N_Slot, identity local). Drawing a blade = putting Sword_N onto the hand points Blade.L (rapier, Sword_1, drum bone Sword_1_Drum, blendshapes Open/Shoot) or Blade.R (saber, Sword_2); their held orientation is authored with the animations, because in VRChat it was an aim constraint toward the scabbard. Sword_N_Mang are blade attach points for the Mang ring.
  - Kept: Body (Hair/Body/Badge/Face materials, two-sided alpha-clip as the Poiyomi originals; hat, 15 VRC visemes, Fcl expressions, HatOff), eyepatch, two blades and scabbards. Cigar (rigid on Head, in the mouth), Zippo (with lid/wheel bones) and flask are `hiddenNodes` like their inactive VRChat objects, available as bodygroups. Dropped: VRChat FX, sounds, GogoLoco, PhysBone-only helper leaves, Mang ring meshes (Mang already has its own VFX).
  - `scale` 1.1 (Blender writes the FBX nodes at 100x, so not ~100 like Lei Heng): head bone 1.90 m like Lei Heng, hat top 2.23 m. Blendshape default weights exported as 0 (Fcl_ALL_Neutral, the avatar's only default, is identical to the base mesh). `shortcut:` URP Lit/two-sided main-texture materials only; weapon/eyepatch normal and metal maps and the toon look wait for the hero shader pass. No clips yet: animations come with the kit.
- 2026-12-18 — Valencina base clips `stand`/`walk`/`run` + `wield_idle` (`Assets/Art/Heroes/valencina/valencina.fbtmodel.json`, one 30 fps take in `Assets/Art/Heroes/valencina/valencina.fbx`):
  - The user's call: she moves without swords in hand (right hand in the coat pocket, left on the sheathed hilts) and draws them only in skill clips. `stand` (0–240, 8 s): right hand in the pocket, left resting on the sheathed hilts, contrapposto, cigar in the mouth, so the cigar left `hiddenNodes`. `walk` (260–284, 0.8 s, for 320 u/s = hero move speed) and `run` (300–318, 450 u/s sprint): pocket hand stays, left hand steadies the sheathed hilts at the hip.
  - `wield_idle` (340–580): both blades drawn and lowered, tips toward the ground, staged from the Limbus "Skill 0 Var.2" first frame; rapier with the revolver drum (Sword_1) in the left hand, saber (Sword_2) in the right, as the avatar's Blade.L/R. Ready for skill clips; the awards podium already prefers `wield_idle`, the lobby takes the first clip named `stand`. Removed 2026-12-20 (user: it does not look good): the clip is out of the manifest, `ValencinaLoadoutView.cs` always idles in `stand`, the podium falls back to `stand`. Basic attacks got `attack_1` (the saber drawn into a level cut) and `attack_2` (one rapier thrust), 0.85 s each in `valencina_skills.fbx`; the shared attack code in `UnitViews.cs` alternates them, the blow lands at 0.44 s of the clip to match `Simulation.HeroAttackPoint` at the 1.25 playback rate, and both end sheathed in the `stand` pose. Replaced the same day at the user's request (double, from the side, no thrust, easier to see): each clip is now two saber slashes, 0.95 s, hits at 0.28 and 0.48 s at rate 1.0, hold to 0.66 s, sheathed at 0.84 s, `stand` from 0.92 s. `attack_1` cuts left to right out of the scabbard and returns rising (Limbus Clash 1 and 4); `attack_2` cuts steeply from the upper right and returns from below (Clash 5, Skill 0 Var.1). The coat is thrown to the side away from each slash. The death clip `death` (2.0 s, 2026-12-20): Limbus has no defeat animation, only the injured standing sprite, so the standing beat is that sprite (right hand on the wound, hat low over the right eye, left hand at the hilts) and the end is on her knees with the head down, as Lei Heng and Li Shuwen die; knees hit at 0.95 s, the last frame is held by `UnitViews.SyncDeathAnimation`, no view code of her own.
  - Authored procedurally in Blender (local rig script valencina_anims.py next to the .blend): FK deltas + analytic 2-bone IK for legs (planted, no foot slide; pelvis height limited by leg reach) and arms; drawn swords are placed from the posed wrist (fist grip frame, blade along the sword mesh's grip-to-tip chord) and the forearm takes the hand's roll so the wrist does not twist; hair sways as lagged sines; the coat is simulated (see Coat below).
  - Move clips are retargeted from Vespa's `lancer2_walk` (a long-coat swordsman; the user rejected an upright walk as wooden, a short crouched stride as "a chicken", then Ikki's run). The reference's knee/ankle paths relative to the hip, hip-line yaw/roll and torso pitch are sampled in Unity into the rig folder's ref_vespa_walk.json (generic keys, so another hero can be swapped in) and applied to her legs scaled by leg length, her own hip width, the pelvis height set so the planted ankle lands on her floor; samples are smoothed, knees always bend forward (fixed pole) and never straighten past 95.5% of reach. `shortcut:` stride along travel is kept at 85% (run 90%), so the planted foot slides a little at 320/450 u/s; exact ground speed reads as short steps. Arms: right hand in the coat pocket, left hand steadies the sheathed hilts at the hip (the user's call; it rides with the pelvis plus a small settle after each footfall and a slight slide along the grip). A swinging runner arm with a fist was rejected (it did not suit her; the thumb also stuck up). Coat sim made dense: stiffer springs and damping, stronger air drag, each segment's bend capped vs its rest direction, particle speed capped vs the root, legs collide with 3.5 cm clearance at joints and segment middles; panels at the front opening are pushed mostly back (lateral share 0.2 of the push direction); this sim now runs only for `wield_idle` (`stand` hangs straight, see the skill clips below). Walk/run have no cloth sim: the coat is posed procedurally in a wind-lifted shape like Vespa's coat in `lancer2_walk` (hem ~65° from vertical at walk, 75° at run, curved like a sail; the A-line flare mostly gathered so the sides close in behind, only the front edges open around the thighs), with flap waves locked to the step cycle that travel down the coat and from the back center outward, a follow-through lag on the pelvis turn, and leg contacts pushed out along the leg normal, dilated and blurred over ±2 frames. Bone roll follows the lifted shape (a lifted back panel lies along its rest outward side, which flipped the roll and flashed the lining). The user rejected a hanging coat shoved by the legs (a rag), a sideways push (pulled left and right), a sim chasing a lifted target (still a rag) and an A-line cone (a puffy plate from above).
  - Default view plays walk/run at 1x; a speed-scaled `IUnitLoadoutView.ResolveWalkClip` comes with her loadout/view.
  - Skill clips are one-shot (baked frames 0..length, no seam; the coat cloth settles on the first frame, then runs once). A sword is drawn by moving the grip onto the sheathed hilt (from that frame the blade rides the hand, so it never pops) and pulling it along its own axis. Skill clips live in their own 60 fps `valencina_skills.fbx` (bones plus one tiny mesh that keeps the bone paths), so base clips are not re-exported and 3-5 frame snaps keep their arcs. Timing follows Limbus, which holds a drawing and swaps it in one frame: hold with a slight drift, snap in 3-5 frames, overshoot, settle; coat and hair are simulated with gusts. Q1 (skill_1_q1, 1.3 s) follows Limbus Skill 1: upright grip on the hilts, a snap into a deep lunge with the saber over the head and the rapier straight back (cut 1 near 0.23 s), a hold, both blades wheel over the top, through the front and low to behind (cut 2 near 0.48 s), then a wide side-on stance with the saber upright by the face and the rapier down and away from the target. A first version with a 360-degree body spin was rejected (not in the storyboard, even speed). `shortcut:` the clip is in place, the storyboard's ~2 m surge past the target is left to the skill's dash. Q2 (skill_1_q2, 1.85 s) follows Limbus Skill 2 and starts from the idle pose with sheathed blades, because the storyboard does (same upright drawing as Skill 1; the draw is shared with Q1): a lunge with the rapier straight at the target and the saber straight back (0.23 s), the blade stays in the target and the trigger is pulled (shot and recoil at 0.57 s), a hop with a leg swap into a low side-on stance with the saber brought over the top to the floor (about 0.77) and the coat thrown over toward the target, a one-leg coil with both blades back, then the second thrust (about 1.23) and a long glide. Hair of Q2 is pulled toward the drawn silhouette (a goal direction for near-critically damped springs), because wind alone tumbled it in 4-frame snaps. Q1's coat is drawn, not blown (user, 2026-12-20: compare the coat with the storyboard): each drawing is a set of panel directions around the waist (a bell up to the shoulders in the lunge; a curtain to the ankles with one flap thrown level toward the target in the stance), a small cloth pass keeps the sheet whole, and the skirt bones turn with the sheet's own normal, because wind on separate chains tore the coat into a strip and let the lining through. Q2 uses the same method with its own drawings (a wedge straight back with both scabbards lying on top of it in the thrusts; a flat sail thrown behind her toward the target that sinks during the low stance; a level band behind the waist in the coil), the scabbards are keyed along the coat instead of hanging from the hip, and in the low stance the head is levelled toward the target so the hat brim does not hide the face. The idle `stand` uses the same cloth with no drawing (it hangs to the ankles, two cycles simulated and the second kept, so the loop closes), and her left thigh head is tucked about 4 cm in under the coat, because the skin above the hip joint is bound to the pelvis and the turned-out thigh cut through it. (Rejected: pushing only the coat outward, which made a pad on the hip.) `shortcut:` the kit has one piercing pass for Q2 while the storyboard has two attacks; the clip keeps both and the hit timing is left to the mechanics stage. W (skill_2_w, 2.0 s) follows Limbus Skill 7: the shared draw, a full turn left with both blades (saber across the target near 0.23 s, rapier near 0.28 s; the storyboard cuts at 0.17 s) that ends in Q1's side-on stance, a short load (0.53-0.60 s, where the first cartridge fires), a second full turn low to the floor (cut near 0.68 s; storyboard 0.60 s) into a bowed wide stance with the coat thrown over her back toward the target, a hold to about 1.17 s (second cartridge), then Q2's piercing thrust (1.30 s). The turns are real body turns, because the storyboard's trails are closed rings around her, unlike Q1's. New in the rig script: coat drawings in her own frame that travel with the turn, cloth and hair carried by most of the turn, and the pelvis kept between the feet while the left foot orbits the right. `shortcut:` the ~1.2 m step and the long thrust surge are left to the skill's dash, and the thrust drawing holds 0.7 s instead of 1.4 s. D (skill_3_d, 2.7 s) follows Limbus Skill 4, which the kit draft had described wrongly: there is no hop back, she advances all the time and ends in a low lunge. Seven cuts: upright with both blades wheeled over the top (0.30 s), turned away from the target on one leg, a wide drawing with the saber across the chest (0.55 s), Q2's coil and a wheel (0.67 s) into the low lunge (0.78 s), a push and W's full turn (1.05-1.11 s), the push with fire and W's low turn (1.45-1.51 s), turned away and bowed (blades through the target at 1.85 s), the coil again and the heavy cut (1.98 s), then a hold. Drawings the storyboard reuses are sampled from the accepted Q2 and W keys instead of being posed again. It runs about 0.2 s behind the storyboard by the end, because its one-frame swaps between opposite facings are real left turns here. The coat of the upright part is drawn as an even bell, because the hanging cloth of the shared draw lets the rear calf through the hem (Q1, Q2 and W still start with it). `shortcut:` the ~9.5 m advance is left to the skill's dash and steps; the last drawing holds 0.67 s instead of 1.37 s; the second D press (Mang) has no pose of its own, because the storyboard has none. F (skill_4_f, 2.85 s) follows Limbus Skill 5, which has no drawing of its own: all six come from Skills 2 and 4, so the clip samples the accepted Q2 and D keys and adds only what differs. The shared draw, a thrust that stays in the target (0.23 s) and the shot along the blade (0.60 s), the low side-on stance (0.80 s), a second heavy thrust straight from it without a coil (about 1.12 s, second shot), the stance again with one extra ring of the saber (the trail the storyboard draws before the coil), the coil (1.78 s) and D's heavy cut into the low lunge (about 2.13 s), then a hold. The coat sail of the stance has its own drawing here with a sharper upper corner near the hat crown. She never turns back and never retreats in the storyboard, the third cut is a pass too; the kit's return pass and 350 u retreat are mechanics and stay open for the user. `shortcut:` the two engine hit stops (about 0.3 s each) are not in the clip, the ~16 m advance is left to the skill's dashes, and the last drawing holds 0.67 s instead of 0.93 s. R (skill_5_r, 3.85 s) follows Limbus Skill 6, which again has no drawing of its own, so the clip samples the accepted Q2, D and F keys. The exported frames join the skill's parts by number, but the game plays them as 2, 1, 3, 4 (its manifest and a recorded fight agree), so the upright drawing in the middle of the export is really the start; the clip is in game order. The shared draw, a flash of the thrust (0.23 s), the saber over the top to the floor in the low side-on stance (cut near 0.33 s), a heavy thrust straight from it (0.58 s), a push with fire that drives the blade deeper (0.80 s) and the shot (1.22 s), then D's chain about 1.2 s later than in D (cuts near 1.75, 1.98, 2.28, 2.63, 3.00 s) and the heavy cut into the low lunge (about 3.13 s), then a hold. The swap from the thrust to turned away is a real pivot to her right, which is our reading: the storyboard swaps in one frame. `shortcut:` the two engine hit stops (0.1 and 0.4 s) are not in the clip, the ~14 m advance is left to the skill's dashes, the upright start holds 0.17 s instead of 0.5 s, and the last drawing holds 0.7 s instead of 1.0 s. G (skill_6_g, 5.7 s) follows Limbus Skill 3 plus Skill 0 Var.1 and Var.2. The kit draft took the two variants for a kill and a no-kill ending, but the manifest and a recorded fight show five parts in the order Skill 3 (first half), Var.1, Var.2, Skill 3 (two more), so there is one clip in game order and no ending variants. The shared draw of the saber alone into a new drawing (turned away from the target, saber low behind her toward it, the rapier still sheathed; a flourish with no hit, held to 0.70 s), fire and the rapier comes out, then D's chain sampled from the accepted keys (cuts near 0.78, 0.92, 1.05, 1.17 s; 1.68, 1.91, 2.20 s; 2.78, 3.16 and the heavy 3.29 s), a second new drawing on one leg turned away (3.82 s), and the third one, a fencer's stance with the rapier straight into the target (hit near 4.18 s) that stays to the end with the blade in the target: one trigger pull (shot and recoil at 4.77 s), then a hold. The last two drawings are the mirrored side of the sprite (she has passed the target), so the rapier stays in her left hand; her eyes stay off the target there, as drawn. In the stance both coat flaps are led around the outside of the legs to the front, because a straight blend pulled the right flap through the thigh. `shortcut:` three engine hit stops are not in the clip, the first drawing holds 0.43 s instead of 0.9 s and the last ones are shorter too, the rapier does not stretch into links, and the ~4 m advance of the thrust is left to the skill's dash. She never stabs many times per second (user, 2026-12-20): the storyboard lines at several heights around the still drawing of Q2, F, R and G are the shot and the Tremor, not stabs, so each of them is one plunge, a hold and a trigger pull. The first versions had flurries of 5 to 11 stabs and were rejected. The strong camera shake of the shot comes from the Tremor and belongs to the effects stage, not to the clip. No separate sheathe clip yet (Limbus also sheathes in one cut).
  - Coat: the avatar skinned the coat below the waist to the leg bones (it wrapped each leg like trousers) through 18 knee-parented VRChat PhysBone coat bones. Those bones are removed; the coat (outer halves + lining) is reskinned below the belt onto 14 chains x 4 Skirt_NN_k bones hanging from Hips around the coat's arc (open at the front), blending into the original weights over the last 8 cm. The chains are baked from a small cloth sim per clip (shape springs to the rest coat, damping, air drag from the clip's forward speed, tapered trouser-radius leg capsules; simulated to a periodic state, seam closed). The user allowed deleting VRChat-only parts that get in the way.
- 2026-12-18 — Valencina stage 1: shared combat hooks in Core (`CombatHooks.cs`, `SimulationHits.cs`, `SimulationClashes.cs`, `StatusEffects.cs`, `SimulationCombat.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `SimulationState.cs`, `CombatHooksTests.cs`, `StatusEffectsTests.cs`):
  - Burn and Tremor are shared: `BurnModifier` replaces Lei Heng's Burn (same `ModifierTypes` index), `TremorModifier` moves out of Vespa's files, both applied through `StatusEffects.ApplyBurn` / `StatusEffects.AddTremor`; `LeiHengD` / `VespaD` keep thin wrappers. A hero-named modifier in shared code would break hero isolation once a third hero uses it.
  - Split Tremor Burst (`TremorBurstPart`): part `i` of `n` removes `ceil(stacks / parts left)` stacks, the last part the rest; listeners scale per-burst payloads by `TremorBurstPart.Share` (Scorch damage) and add once-per-burst extras only on `TremorBurstPart.IsFinal` (+1 Burn), so a double/triple Burst never deals more Scorch than one whole Burst. Default = whole burst, so Vespa and Lei Heng are unchanged.
  - Cast identity `CastRef` (unit, ability slot, cast-start tick from `Unit.LastCastTick`): every dash, projectile and hit of one cast shares it, recasts included; stored on `DashState.Cast` / `Projectile.Cast` and snapshotted. Listeners dedupe by it ("one enemy cast, one outcome"); the engine does not dedupe for them.
  - `IClashOutcomeListener`: both sides get `ClashInfo` (Won/Tied/Lost, opponent, its ability and cast, `ClashInfo.ViaDefense`). Attack-vs-attack outcomes are queued and delivered after the whole clash pass in `SimulationClashes.cs` (a listener may start or end attacks); attack-vs-defense outcomes go out at once from `Simulation.ResolveDefense`, dash and projectile hits (block/parry = defender won, pierce = attacker won). The internal defense resolver now also names the pierced defense. Runs on the mirror too, so listeners must be deterministic.
  - `IUnbreakableAttack`: a lost or tied clash does not cancel the dash; a loss sets `DashState.ClashDamageScale` (ability applies it to its own hits; the engine never does, so other heroes' damage paths stay untouched). A block or parry neither stops nor reflects it, but that defender is not hit. Each opposing attack is resolved once per dash (clashed clock ids in snapshot), otherwise overlapping bodies would clash every tick.
  - `IIncomingHitInterceptor` (evasion/graze/counter): asked in `Simulation.ApplyDamage` after `Ability.TryInterceptDamage`, only for `DamageSourceKind.Ability` (never DoT, items, procs) and never for Masters; `IncomingHit` carries source, ability, LVL (the dash/projectile LVL for moving hits), cast and whether the hit is the unit-targeted cast. `shortcut:` "targeted" = latest cast's unit target and not a dash/projectile hit.
  - `IKillListener`: called once after the kill for enemy heroes, crediting the attacking hero (also for its summons), with the victim's last damage ability code. IDashTargetFilter (retired 2026-12-21 with Valencina's T): a dash skipped units the ability rejected. Rejected: a serialized "hit only unit id" in `DashParams` (Valencina's prey can change mid-dash; the mark is already modifier state).
- 2026-12-20 — Valencina stage 2, first playable slice: D, Q, E (`ValencinaD`, `ValencinaQ`, `ValencinaQRecast`, `ValencinaE`, `ValencinaTests.cs`); W, F, R, T, G and talents wait for the user's verdict on the loop:
  - Evasion must also drop control: `IIncomingControlInterceptor` is asked in `Simulation.ApplyKnockback` and `Simulation.ApplyModifier`, because some skills push or stun before or without damage and `IIncomingHitInterceptor` never saw them. A grazed hit keeps half its damage and loses its control.
  - One enemy cast has one verdict, taken at its first contact (`CastRef`). Hits without a recorded cast share a verdict for one second. A combo without a LVL of its own counts as unreadable, not as LVL 0.
  - Eye and acceleration changes from hits and clashes run on the authority only; the drum, rhythm, Mang's price and Cervo stages are predicted.
  - An equal-LVL block is a tie for her, although the engine calls it a loss for the attacker. A cancelled strike keeps the Cervo chain alive.
  - `shortcut:` an enemy dash that loses to her counter-hit flies on, only its hits are negated.
  - The Cervo lunge passes through its target, so she turns back to it at the end (the hits themselves aim at the cursor since 2026-12-21). An eye burnt out during Cervo overheats after the series. The second half of the double Burst waits for the first stun to end.
  - The clips have more cuts than the kit has hits, and the kit's damage wins. Q1 hits on the first cut (0.23 s; the second, 0.48 s, is only follow-through), Q2 plays from 0.92 s and hits on the piercing thrust (1.23 s), Cervo hits on 0.79, 1.08 and 1.98 s and skips the cuts near 0.55 and 1.48 s.
  - Cervo is posed from its stage clock through the new StepPose hook of the loadout view, so a press at any moment of the window meets the right cut; `UnitViews.PlayActionClipAt` and `UnitViews.SampleClipAt` are Lei Heng's clip helpers made neutral.
  - HUD: one eye bar (`EyeResourceBar`) in the hero panel; since 2026-12-20 the overhead bar shows only the eye (`EyeStrip`), to everyone, while Acceleration and rounds are hidden from enemies (gated by viewer team in `HudModifiers.Valencina.cs`; the user's request); the rhythm scale is the owner's (first an arc at the hero, since 2026-12-20 `RhythmBar` in the hero panel), the glint at her hand is seen by everyone and is exactly the golden zone (grey with an empty drum). Callout texts moved to `CombatCallouts.cs`. Effects, sounds, icons and portrait are missing on purpose: effect design needs the user first.
- 2026-12-20 — Valencina W, Sezionatura di Coniglio (`ValencinaW`, `ValencinaWRecast`; the slice D, Q, E was accepted by the user):
  - Q2 and both W passes share one base, `ValencinaPass` (round, unbreakable flag, dash, hits, snapshot byte); F will use it too.
  - ~~The pass back runs against the first pass, the cursor steers it by at most 45°.~~ 2026-12-21, user playtest: W2 "went not where pressed", the clamp read as a hero that had no time to turn. Now W2 runs toward the cursor (`turn_deg` 180). Cost: W1+W2 can be a 900 u escape, paid for by the Tremor Burst it gives up.
  - 2026-12-21, user playtest: at round start she could burn her eye alone (rhythm misses and empty E reads, fastest with Candela's −5) and enter the fight after overheat with a full eye and G open. Her own mistakes (miss, empty read, Foresight) now cost eye only with a visible enemy hero within `1400` u (`ValencinaD.InFight`). A proximity check, not a combat timer: stateless, nothing to snapshot, and near an enemy an overheat is a real risk. Losses from enemies (hits, clashes, evasions) and the peak burn are unchanged.
  - It is open even when the first pass hit nobody or lost its clash; only a stun or death drops it. The kit gives no window and zone for W: 2.5 s as Q, zone 0.35–0.5 s, where the clip's second powder flash is.
  - The free pass after an E read is queued and started on the next step of W, on the authority only: starting a dash inside the enemy's own hit would change units under its loop. It needs a visible attacker within 700 u, runs 100 u past them, replaces an open W window and leaves an open Cervo series alive.
  - Clip `skill_2_w` has three strikes, the kit two: the first full turn (0.17–0.365 s) is the windup without damage, the low turn (0.68 s) is the pass, the thrust (1.30 s) is the pass back. The held pose between 0.365 and 0.53 s is skipped.
  - Every strike of hers, arcs included, now emits `SimEventKind.DashHit` from one place, so impact effects need no guesses. The accepted Q1 effects (`ValencinaFx`) are connected; the others wait for their own acceptance.
- 2026-12-20 — Valencina F, I'll Gladly Blast a Hole Through You (`ValencinaF`, its later strikes on `ValencinaSeriesStrike`):
  - The kit's return pass and 350 u hop back are gone (user, 2026-12-20): the storyboard and the clip only go forward. With passes that run through the target a second forward strike would miss it, so both shots stop at the first enemy (`DashParams.StopOnHit`, the rapier stays in) and the shot pushes it 150 u ahead; only the third strike passes through. Cost: the first 800 u thrust no longer clears several heroes.
  - The push belongs to the round: no push with an empty drum or after an unbreakable pass lost its clash. A shot spends one round, golden or not (`ValencinaD.BeginStrike`).
  - The series opens after a hit, a clash or a block; a thrust that ran its whole length ends F. After the second thrust the third strike is open even on a miss. A stun or death drops it.
  - The third strike is a 450 u dash instead of the kit's 120 u step and arc: in the clip it is a pass too, and a dash can clash.
  - Kit gaps filled: cast 0.25 / 0.15 / 0.2 s, dash 1900 / 1800 / 1800 u/s, 1.5 s per press as in Cervo, zones 0.35 and 0.45 s.
  - Clip `skill_4_f` is posed by the window itself between presses (shot, slide, held side-on stance), so no pose runs ahead of the player. The shot shakes the camera of the shooter and of the target (12, 0.3 s). The accepted Q2 and W effects are connected as well; D and F effects wait for acceptance.
- 2026-12-20 — Valencina R, Sezionatura di Elefante (`ValencinaR`):
  - F and R are the same thing, a series of passes on one key, so they share `ValencinaSeries` and `ValencinaSeriesStrike`; a strike is data (shot, stop on hit, push, bursts, unbreakable, stance), not a class.
  - Damage sits on four of the cuts in `skill_5_r` (0.33, 0.63, 1.98 and 3.13 s); the others are staging without damage (user, 2026-12-20).
  - The kit's "600 u of advance" is read as the reach of the opening lunge, the later ones have 450 u each as in F. The first three stop in the target and drive it 150 u ahead, for the reason given for F; the fourth passes through.
  - A miss does not end R (F ends): 18 s of cooldown, and the clip is a charge that never stops moving forward.
  - Unbreakable covers every lunge with any drum, and from the second one the windup too. The opening windup can be stunned, so there is an answer to R before it starts. A stun between lunges does not drop the series but she cannot press until it ends and the window keeps running.
  - An empty drum takes the push and nothing else: the kit has no weaker number for a dry R.
  - The low stance is `Unit.LockRemaining` (0.35 s) after the last lunge, hit or miss. Windups 0.25 / 0.15 / 0.2 / 0.35 s fill a gap in the kit: the last is the longest because the clip needs a second of cuts before the heavy one.
  - The accepted D effects are connected (`ValencinaLoadoutView`).
- 2026-12-20 — Valencina sounds and voice (`ValencinaAudio.cs`, clips in `Assets/Art/Audio/Resources/Audio/Valencina`):
  - Only Limbus sounds of her own or shared ones; the user does not want Lei Heng's files on her. Sounds hang on the kit's cues, not on clip seconds, since cast speed scales the clips.
  - A thrust and its round are two sounds (Limbus has one): the thrust on the pass cue, the shot on the first `SimEventKind.DashHit` of a shooting pass. An empty drum gives a dry click instead, and the grey glint clicks too. The parry sparks on her golden strike are muted (`VfxPlayer.Effect.Muted`): `parry_ember` carries a Dota sound, and the user heard it as a bell.
  - G: one of two phrases for the whole series, taking turns; a stun in the windup cuts it off. The later cuts of its clip stay silent: they would cover the glint of the rhythm scale.
  - The round of F, R and G is also heard at the end of a pass that met nobody, where its effect goes off.
  - (Replaced 2026-12-25: the theme belongs to G alone, see the hotfix entry.) Her theme ran from the moment G opens (the end of her first overheat of the round) until her death, at half volume; 2026-12-21, user playtest: not from the overheat itself, and not at all while G is locked (in a match without her relic, `ItemId.ValencinaRelic`). It does not start through the fog and goes silent under another hero's combo music.
  - Limbus clips are recorded at full scale: two at once clip and rasp, so a layered strike steps back under its layer.
  - Unity cannot read the Opus inside the ogg files of limbus-archive.com, so those clips are stored as wav.
- 2026-12-20 — Valencina T, Time to Hunt (ValencinaT; removed 2026-12-21, see the end of the rework below):
  - The Game Target is state of the ability, not a modifier on the prey as Lei Heng's `LeiHengPreyModifier`: only the owner's prediction knows ability state at once, and a thrust pressed right after T has to know whom to run through. One prey at a time comes for free; `Ability.HasTargetMark` already shows a mark to everyone. G will reuse ValencinaT.Mark after a kill.
  - "Her dashes pass through everyone and stop only on the prey" is read as: the prey is the only unit they hit (IDashTargetFilter), the others get neither damage nor a defense check. How a strike ends stays its own: F and the first R lunges stop in the prey, Q2, W, D and the finishers run through it, as their clips do. Rejected: hitting the others on the way, which would make the mark a free area bonus.
  - ~~Auto-aim of the series and of the D hits turns only to the prey too, else to the cursor.~~ 2026-12-21, user playtest ("all skills toward the cursor"): the later strikes of F, R, G and the D hits had turned at most 30° (G 45°) from her facing toward the nearest enemy in reach, and read as going not where pressed. Now every press aims at its cursor, no clamp, no auto-aim (`turn_deg` and `hit_turn_deg` removed). Cost: no free tracking of a dodging target; the skill is in the hands. The free Coniglio after a read does not start at another hero: it would run through them.
  - A distraction overloads like a clash at the red line (1 eye, no AF, the decay pause restarts). A lost one costs its own 3 eye instead, not both. Only heroes distract. A read of another hero's skill stays a plain read: a successful E never overloads.
  - Locked in overheat: the kit takes the mark away there. Filling a gap in the kit: an ordinary dispel removes the mark, as with Lei Heng's base Prey, and the reveal works through invisibility too (one shared hook, `Ability.RevealsTargetWithTrueSight`).
  - No clip: the cast is instant and does not stop her walk. The look of the mark waits for the effects stage; until then the prey carries the timer pill of `UnitBars` and the debuff icon.
- 2026-12-20 — The rhythm scale moved from the hero to the player's HUD (`RhythmBar`), at the user's request: an arc at the hero is awkward to watch in a fight.
  - A straight 340 px bar over the status effects, needle left to right, the golden zone twice the height of the track; bright with a white edge while open, grey with an empty drum.
  - It has its own absolute lane over one row of effects, with room for the stun / recovery bar that lifts the panel, so it never moves and pushes nothing. While it runs, the reject toast (`cast-toast`) shows above it.
  - It follows the player's own hero also while they inspect another unit or command the Master, for any ability with `IRhythmScale`. The small overhead eye bar stays.
- 2026-12-20 — Valencina: a beat between skills, and one skill drops the chains of the others (both at the user's request, after trying her in the game; `ValencinaD.Chains.cs`):
  - Mashing felt free because two presses waited in the order buffer and fired on the very tick a strike ended. Now `ValencinaD.SkillBeat` (`skill_beat`, 0.2) passes first, and a started skill clears the casts queued behind it.
  - The beat runs in scale seconds, so AF shortens it like the rhythm, and it always ends before the earliest golden zone (0.25): a mashed press is never golden. It holds skills only: she walks meanwhile.
  - `Ability.DelaysCast` is the general hook: the press goes to the buffer and the unit stays free. `Unit.LockRemaining` was rejected, as it also stops movement.
  - A chain drops when the other skill really starts, so a press of a skill on cooldown costs nothing. Items and the Master do not count. T counts.
  - E is outside both rules: it answers an enemy skill, must never wait, and its free Coniglio leaves the open chains alone.
- 2026-12-20 — Delayed skill hits carry their real ability, LVL and cast (review findings before Valencina's G; `SimulationHits.cs`, `HitAttributionTests.cs`):
  - A strike landing after its cast or dash (Li Shuwen R, Lei Heng E and R, Ikki T, the end strike of Ikki W...) had no ability behind it and reached `IIncomingHitInterceptor` as LVL 0, so Valencina evaded LVL 2-3 skills for 1 eye. Now `Simulation.Acting` names the ability around every hook that may strike later, even when the attacker has already started another skill.
  - `Ability.HitLevel` is the LVL of an ability's own strikes where it differs from the button's (Lei Heng E by slash, R in the leap, the counter slashes of his D). `Ability.LastCastTick` keeps the cast of a late strike for 10 s, on the authority only: nothing else reads it.
  - An unknown LVL is `IncomingHit.UnknownLevel`, and Valencina treats it as unreadable. Rejected: remembering the LVL of the last defense check, since some strikes (Ikki T, Zenitsu's finisher) never ask for defense.
  - A stun closes the open chains of Q, W and F with their rhythm (Q had no rule; it follows W and F). R keeps its exception: the series waits out the stun.
  - Only an evasion or graze (`IIncomingHitInterceptor`) stops a launch after the hit in `Simulation.CanDisplaceAfterHit`; other counters behave as before her branch. Zenitsu's R puts no mark on a hero who read it, and a counter stance that stuns him out of the R no longer throws an exception there (an old bug, seen first in these tests).
- 2026-12-20 — Valencina: D presses reach the simulation, the new rhythm scale, effects of R and of her states (all asked for or accepted by the user):
  - D is one ability with its cooldown running from the lunge, so the input refused Mang and the three hits as "on cooldown". `ValencinaD.CanBypassCooldown` lets presses through while the series runs. The tests called the simulation directly and never saw it.
  - `RhythmBar` draws the accepted art (`Hud/rhythm_*`, 660 px wide): a drum with the rounds left, the needle, the zone in four looks. The scale stops on the press, so `RhythmScaleState.StrikingOnBeat` tells the HUD to hold it for 0.28 s with the flash; the next scale cuts the flash, since its own zone matters more.
  - A clash that overloads the eye flashes it red. Her own counter-hits have a cue; for dash clashes of the engine the view reads it from the state: the eye fell by the overload price while the decay pause of AF restarted.
- 2026-12-20 — Valencina: after the free pass of E the player chooses between the chain she was in and the pass back (the user asked for the richer version):
  - One scale, one needle, two zones (`ValencinaD.RhythmSecond`). Both start when the pass ends, each press is judged by its own zone, and pressing one drops the other chain as any skill does. Built for D, and Q, F and R follow the same rule: a rule for D alone would be an exception to remember.
  - The window of the open chain does not run during the pass and starts anew after it, like after any strike of hers; otherwise there would be nothing left to choose. The needle is off during the pass.
  - The HUD splits the scale into two lanes with the key on each (`RhythmBar`). The glint at her hand and its sound stay one: they only say that some press counts now (`RhythmScaleState.AsOneZone`).
- 2026-12-20 — Valencina: a D press during the windup of a Cervo hit is dropped, not buffered: the series asks for the beat, not for mashing.
- 2026-12-20 — Valencina G, Disposal (`ValencinaG`):
  - The user's rules: no cutscene and no grab, five strikes like R; the window is the rhythm scale; a press under control counts but strikes like a lost clash; the early strikes must not push the target out of reach; the strike that plunges the blade stuns until the end of G5.
  - Strikes 1–3 push 90 u instead of the kit's 150: the next dash reaches 450 u, so the latest press of the scale still lands. The plunge is strike 4 (the clip leaves the blade in from 4.18 s to the trigger at 4.77 s), so it pins, and the pin goes with the series: last strike, lapsed window, her death, round end.
  - The pin is an ordinary stun, not a hold: a dispel frees the target. Rejected: an undispellable hold, since G has no grab by the user's decision.
  - A lost clash or a controlled press costs damage only. In R it also takes the push; here that would lose the target and punish twice.
  - Presses through control are a role interface (`ICastsThroughControl`), asked by the order intake, the order buffer and the input alike. The input is tested too: the D recast had once been refused there while the simulation accepted it.
  - In training without rounds every overheat opens G again.
- 2026-12-20 — Valencina: her skill clips end on the follow-through of the blow (the user saw her float in a pose, long ends and a hard switch to idle). They no longer play out to the last storyboard frame: a move order breaks any pose at once into the run, standing still blends into `stand` over 0.28 s. Walking means an order plus speed: right after a pass the model still glides without one. Locks and press windows are unchanged.
- 2026-12-20 — Valencina: the rhythm is harder at the user's request: the scale 0.8 → 0.65 s, the golden zone 0.15 → 0.12 s (0.08 s at ten AF), zones from 0.25 / 0.31 / 0.39 s. The earliest zone stays at 0.25 s, because the beat (0.2 s) must end before it: a mashed press is never golden. The press windows after the scale (2.5 s for Q and W, 1.5 s for D, F and R) are unchanged; the window of G is the scale and shrinks with it.
- 2026-12-20 — Valencina: full review of her code before the next mechanics (two independent readers, then fixes):
  - A clash carries the LVL of the defense (`ClashInfo.DefenseLevel`). She used to look for the defense on the target afterwards, but a parry may remove it (boosted Ikki's W), and a lost clash was paid as a tie.
  - An equal-LVL block no longer halves an unbreakable dash (`IUnbreakableAttack`); only a stronger defense does.
  - Every strike of G counts as a combo cast (`ValencinaSeriesStrike.IsCombo`), so a move order under Master Len cannot cancel a running G. F and R may still be cancelled: that is Len's perk.
  - A replayed order buffer lets a cast that does not wait (E) pass the ones held by the beat.
  - `Ability.IsOpen` = a condition of the fight keeps the ability closed (G before an overheat). The HUD shows it apart from the relic lock; overheat on E and T is a plain refusal with its own words.
  - `SimEventKind.CastCancel` is tracked by `PredictedEventFilter`: a pure client did not drop the effects of its own broken windup.
- 2026-12-20 — Valencina: the basic attack is two cuts with Tremor and Burn, and AF speeds up her walk and attacks (the user's request; the numbers are a proposal and live in KV):
  - A hero replaces the shared attack through `IBasicAttackOverride` (hit times, share of AGI, pace, effect) on one of its abilities; heroes without it keep one hit at 0.35 s. `Unit.AttackSwingRemaining` counts down to the last hit, so the hits passed follow from it and the snapshot did not grow.
  - The pause is counted from the first cut on, so breaking off after it never gives the next attack early.
  - The pace of AF is read from the ability (`IPassiveStatsAbility`), not from a modifier: AF is already snapshot state and the client predicts it.
  - Wards are still struck by the shared rule, one hit and no pace.
- 2026-12-20 — Valencina: after a read her next basic attack is a dash through the target with a Tremor Burst (the user's request, on top of the free Coniglio):
  - The state and the dash belong to `ValencinaE`, not to D: D's dash hooks are the Cervo lunge, and a dash of E is no strike for clashes, counter-hits and the red line.
  - The 3 s stand still during her dashes, so the free pass does not eat them; a click on the target inside the pass waits in the order buffer.
  - It is LVL 0 with the damage source of a basic attack: nothing evades, reads or parries it, the same as her ordinary cuts. It hits everyone in the way (user: «Да, всех на пути»; the first version hit only the target). During a hunt it hits the prey and the named target, the rest are passed by as with her other dashes.
  - The usual pause between attacks still applies: until it is over she walks up instead of dashing. Overheat takes the empowerment away together with E; a stun does not.
- 2026-12-20 — Valencina: Poise, Scorch in the base kit, AF held by any damage, heavier overheat. The user's: crit chance per stack, a crit takes half, stacks come from clashes and golden strikes; AF is prolonged by any damage dealt or taken; overheat costs 35%. A proposal in KV, not confirmed: every number of Poise, its melting, which skills scorch and the 20 damage / +1 Burn:
  - The crit is rolled by the authority alone (`Simulation.Roll`, a hash of tick, unit and salt: nothing to serialize) and the client learns it from the event and the snapshot. The gain of a golden strike is predicted like the drum; clash gains are the server's.
  - One roll per strike, made by its first hit and shared by all targets; a strike that hit nobody or was blocked keeps the stacks. Block estimates do not count the crit.
  - Damage restarts the delay through `Ability.OnOwnerDealtDamage` / `Ability.OnOwnerTookDamage`, so Burn ticks count: after her last Burn stack AF starts to fall about 9 s later instead of 4.
  - The flash of a clash at the red line was guessed in View from that delay; it became the cue `ValencinaCue.Overload` (since v9 only for distractions).
  - Scorch damage is shared (`StatusEffects.DealScorch`); the bonus Burn stays with the hero, because Lei Heng's has Choke on it. A split Burst with Scorch runs all its parts even when Tremor ends early, else a target with one Tremor stack would lose half of the damage.
  - The parts of G's last Burst detonate after the series: a kill by their Scorch is still a kill of G. Other damage of hers outside the series is not.
- 2026-12-20 — Valencina: a basic cut that dealt no damage draws no mark on the target (the user's request); the swing, the trail of the dash and the sound stay.
  - The mark is a cue of its own, not a flag on the cut: `PredictedEventFilter` compares the whole secondary id, so a wrong guess of the client would play the cut twice. Now it can only miss or add a mark.
- 2026-12-20 — Valencina: the streak of golden presses feeds the accepted effect tiers ×3, ×6, ×10 and a number at the scale (`ValencinaD.Streak`, `RhythmScaleState.Streak`). The user's: golden strikes in a row, a press outside the zone resets it, picture only. These rules were mine, the user kept them (2026-12-20):
  - It ends like Poise starts to melt: after 4 s without clashes and damage, and by death, overheat and a new round. Without a limit a ×10 would wait for the next fight.
  - "Outside the zone" is any press of a chain that is not golden: early, late, or after the scale has run out. The first press of a skill is not judged.
  - An empty drum neither grew nor ended it; since v9 gold needs no round, so it counts like any other (the user confirmed the change, 2026-12-20). The window closing without a press does not end it either.
  - It is in the snapshot and predicted with the press, so the tier of her own strike does not wait for the server.
- 2026-12-20 — Valencina: the passive anew, kit v9 (`ValencinaD`, `ValencinaG`; accepted by the user, the numbers in KV are a proposal). The user's: she must hit the golden zone and pays hard for a miss, but the missed strike still lands; hits and clashes build AF; at full AF the eye burns; overheat is much weaker but unbreakable; its end gives the full eye and G; G grows with both the eye and AF; the rhythm speeds up smoothly, not in gears.
  - The AF ceiling of eye / 3 is gone: it made her weaker the longer she fought. Now AF snowballs and the peak itself spends the eye.
  - The window of every chain press is the scale, as G had it: a late press without a price would let the player skip the rhythm. Not pressing is free, else a retreat would cost as much as a mistake.
  - The price comes when the missed strike is over, so it keeps the LVL of its AF and can win its clash. A strike broken by a stun or a silence in its windup costs nothing, broken by her own order (Master Len) it costs all: else a cancel would undo the mistake.
  - Presses queued before the scale appears are dropped: nobody can hit a zone that is not there. A press during the beat after it is a miss, because the scale is already seen.
  - AF from hits is predicted with the hit, not waited for: the next scale already runs at the new pace. One flag per strike (in the snapshot) keeps it to one gain.
  - Overheat: Burn and Scorch are off, or they would go round the lower damage, also for basic attacks. F and R fire without rounds, because their push and reach belong to the shot. The chains keep their old windows there, without a scale.
  - An eye that runs out while G is drawn waits for the end of G, as inside G: the first press has already fixed its damage.
  - G takes both shares at the first press: best on a fresh peak (30 eye, 10 AF), 40% right after the exit. Rejected: the share of the missing rounds, two scales are enough.
- 2026-12-20 — The rhythm scale and the streak number never leave the screen, at the user's request: at rest they are dim and grey. The drum on the scale keeps showing the rounds (grey), the needle and the zone come only with a chain.
  - A streak that is still alive stays gold between chains: those are the seconds in which it may go out. Only ×0 and ×1 are grey.
  - The grey is the `grayscale` filter of UI Toolkit on the picture alone, so the art needs no second copy; `RhythmScaleState.TryFind` gives the scale at rest. It is hidden only together with the rest of the panel (`Simulation.HidesHud`); a dead hero keeps the grey one.
- 2026-12-20 — Valencina: the golden zone 0.12 → 0.20 s, a miss takes half of AF (rounded down) and 3 eye instead of all AF and 5 eye, at the user's request after playing it. The speed of the scale and the zone starts stay.
  - Why 0.20: at ten AF the first D zone closed 0.25 s after the scale appears, the limit of human reaction. Estimated hits of a trained player (25 ms spread, 250 ms reaction) at 120 ms ping with jitter and ten AF: 22–25% → 87–90% there, 73–80% → 95–97% for the later zones. The human numbers are assumptions, not measurements.
  - The zone grows at its end only: the beat (0.2 s) must still end before the earliest zone.
  - A steady ping takes nothing from the zone, the press is judged on the client's own tick. Jitter and the AF of a clash learnt a round trip late do; a clash that ends her dash unpredicted may still cost a press.
  - The bar draws the zone in three slices, so the ends of the case are not stretched.
- 2026-12-20 — Valencina: E reads items, clip ends fit the golden zone, a reach circle, weaker unbreakable strikes (all the user's requests after playing her):
  - Item hits never reached `IIncomingHitInterceptor`, though her kit says that E is the answer to items. `IIncomingHitInterceptor.InterceptsItems` lets an ability ask for them; hers meets them with E alone: no evasion, no counter-hit, no eye. The LVL is that of the thrown item.
  - The end of a strike plays up to the pose she waits in by the moment the golden zone opens, faster if it is longer than that (`ValencinaLoadoutView.cs`); before, up to 0.77 s of clip had 0.31 s. Cues and blades follow the pose, colours keep real seconds. Q1 and W wait in their pose too instead of standing up. The approved clips and the zones are untouched. Rejected: ending by the middle of the zone, which still cuts an early golden press.
  - The circle is `Ability.EmpoweredAttackRange`, drawn by the owner's input overlay, so other heroes may use it. An aimed or inspected range replaces it.
  - Less damage for what is always unbreakable: R 1.6 / 1.6 / 1.6 / 3.0 → 1.3 / 1.3 / 1.3 / 2.4 (7.8 → 6.3), G 1.2 / 0.96 / 0.96 / 1.2 / 1.68 → 1.0 / 0.8 / 0.8 / 1.0 / 1.4 (6.0 → 5.0). My reading of the request. Kept: −50% after a lost clash, as in Limbus, and −65% in overheat. Rejected: a separate "unbreakable" multiplier, since the tooltip would no longer show the damage she deals.
- 2026-12-20 — Valencina: the free Coniglio after a read reaches 1400 u instead of 700 (a cast one is 450), at the user's request: "several times the usual". It takes 0.5 s at most (`ValencinaW.CounterSeconds`), so a far one flies faster: at the usual speed it would hang in the air for a second. The floor line of her passes is 16 m long now, or it would stop short of her.
- 2026-12-20 — Own heroes moved onto upstream `0.6.16` (branch `feat/heroes-v0.6.16`), Valencina first:
  - Upstream's code wins wherever it solved the same thing; our generic hooks (`IClashOutcomeListener`, `IIncomingHitInterceptor`, `IUnbreakableAttack`...)
    are laid over it. Lei Heng's Burn is the shared `BurnModifier`, with upstream's numbers and its shared-pair rules (`Simulation.TryClaimSharedPairDebuff`).
  - Upstream removed client prediction, so a press reaches the server up to a round trip and a jitter buffer late: a golden zone seen on the screen was over on the server.
    `InputFrame.ViewTick` is sent again (4 bytes a frame) and only fills `Unit.PressLag` (capped by `Simulation.MaxPressLag`, `0.4` s); hits and positions still never rewind.
    Valencina judges the rhythm and Foresight by the frame the player saw (`IPressTiming`), and her chain windows stay open on the server longer by that delay (`ValencinaD.RhythmGrace`).
    Chosen over drawing the scale ahead by the ping (the needle would start in the middle of the scale) and over wider zones (unfair at a low ping).
    Price: the golden strike itself still starts a round trip after the press, like every skill now.
  - A skill upstream left without LVL (Li Shuwen R, Q2) is neither evaded nor read by Valencina: there is no LVL to compare.
  - Her AF speed obeys the common cap `Unit.DefaultMoveSpeedCap` (`550`).
- 2026-12-20 — Valencina: LVL and damage after the `0.6.16` nerfs, and Mang replaced by Foresight (the user: not too strong next to the new Vespa and Lei Heng, and not a third clash king):
  - LVL: D, W and F 2 → 1, the last D hit and R 3 → 2, G stays 3; only a golden press raises it (+1, cap 4 → 3). AF gave +1 from 6 stacks before: she was above everyone just by being in motion. Now AF is speed alone.
  - Multipliers about −30%, cooldowns D / Q / W / F / R 14 / 6 / 10 / 11 / 18 → 17 / 8 / 12 / 14 / 23 s, crit +40% → +30%, Burn 20 stacks of 7 → 12 of 6, Scorch 20 → 12 per stack. Overheat −65% → −50%, or it would be a third of the new numbers.
    Measured on a still dummy, 8 s of everything: 3022 → 2126 with every press golden, 2092 → 1510 with 70%. Her G is untouched: one per round, like everybody's.
  - Foresight instead of Mang: the same press and 5 eye, but no LVL. Skills no stronger than her strike slip by, nobody is cancelled (`IClashEvader`), each slip pays eye and feeds the last hit. Removed 2026-12-21 (see the rework below).
    Vespa raises LVL and Lei Heng out-levels; she is the one who lets the other play on. Rejected: +1 LVL under another name; a dash of LVL 0, which would also pass through every defense.
    Look: golden images of herself instead of the ring Vespa wears.
  - New heroes went around evasion, fixed on their side: delayed strikes out of an ability without LVL now name theirs (`HeiW`, `BrunoD`, `NanayaE`, `LeiHengD`), Ricardo's W and R ask before they grab.
    Left: the hold of Ricardo's F counter and Hei's point-blank T are still not asked. Balance and bugs of upstream's own heroes are reported, not changed.
- 2026-12-20 — Valencina: the Incision (`ValencinaD.Incision.cs`), a mark torn by the last hit of D or R, at the user's request after I offered it:
  - Her style is one thrust with the blade left in, so the reward is one large hit and not more hits.
  - Opened by three golden hits on one hero. First it asked for 4 Tremor and 4 Burn; the user rejected that: the stacks are shared by a team, Vespa's and Lei Heng's Bursts would spend them.
    Counting only her own stacks was rejected too. Golden hits depend on nobody but her and reward what the kit is about.
  - Three, not two: one skill leaves at most two cuts (R, its last hit only tears), so no skill opens its own mark.  - Paid for by the same two hits: D3 1.8 → 1.5, R4 1.7 → 1.4. On a still dummy the totals stay (8 / 15 / 30 s, all golden: 2126 / 3243 / 6639 → 2069 / 3186 / 6640), the hit itself reads as a finisher.
  - Not renewed and visible to everyone, with a blink in the last 1.2 s: the enemy can dispel it, walk it out or win a clash. A modifier on the target, unlike T's mark: nothing of hers is predicted by it but the number.
  - Still dummy, mean of 12 runs, pressing everything → holding one of D and R for an open mark: all golden 3349 → 3565 in 15 s and 6817 → 6802 in 30 s; 70% golden 2822 → 2980 and 5723 → 6105.
    Cuts living 6, 8, 10 or 12 s give nearly the same there; 8 is for enemies who step away.  - Look: one slanting gold cut, so that it is never read as the upright scarlet cross of T; unfinished cuts are thin parallel strokes, one for each.
- 2026-12-20 — Valencina: the two red talents (`ValencinaTalents`, `ValencinaD.Talents.cs`; both ideas accepted by the user):
  - **Contrappunto**: E issues the next strike of the open chain through the usual cast, so the golden zone, the connection allowance and the dropped early presses are the same for both keys. The read window runs beside the strike (`ValencinaE.Chain`)
    and no longer holds her still. Rejected before: a third, red zone on the scale, because the windup of quick skills is shorter than a reaction.
  - Nothing read ends the series after the running strike (`ValencinaD.CutPending`), never in its middle: the strike itself was pressed well. Only the server knows it, as with an ordinary E.
  - A read inside a series gives no free Coniglio: she is striking already, and it would cut the series. Outside a series and in G the E is unchanged; G keeps it because its chain is once per round.
  - 2026-12-21, the user found it weak and changing little (+2–9% on the dummy). By the user's word: a read inside a series takes E off cooldown, so a player who keeps guessing reads on every scale;
    an empty read still ends the series. The press inside a series loads no rounds, only such a read does: the reload sound (`ValencinaCue.Reload`, now a cue instead of the cast) would come every scale otherwise.
  - A clash of two dashes is decided before either hits, so the read answers there too (`IClashEvader`). Nobody's skill is cancelled: she does not become a queen of clashes.
  - ~~The price is her passive evasion.~~ 2026-12-21, user playtest: "her slashes break the shots before they can trigger the read". By the user's word: the read lasts the whole strike, anything the strike clashes with is read (any LVL, never a Master or a G Combo), a won or tied clash of her chain just before is a read for the next E (`ValencinaTalents.ContrappuntoCreditSeconds`), and the passive evasion is back. A clash read gives no second AF or Poise: the clash has paid them.
  - **Candela**: AF is held full, not granted once, so nothing that takes AF has to know the talent. The eye waits for her first hit on a hero (`ValencinaD.Lit`), else it would burn out on the way to the fight; a basic attack counts, or poking with it would be free.
  - 2026-12-21, user playtest: with Candela the mark of T gave almost nothing (its +1 AF is lost on a full bar, and a distraction's "no AF" does not touch her). ~~The user chose "the candle is shaded on the prey" by clashes and golden hits.~~ The same day, still weak with the mark: the user chose "the hunt shades the candle", no burn at all while the mark is on a prey (ValencinaD.CandleShaded, gone with T), any distance, so T is her way to hold the peak longer. It pays in her own currency, time before overheat, and keeps the rule that the eye never rises. Rejected: overflow AF into a round or Poise, a harsher distraction.
  - Measured on a dummy against her without it: all golden 30 s 6836 → 6831, 60 s 10159 → 11628; 70% golden 30 s 5842 → 4749; 40% golden 30 s 5478 → 3913. It pays only a precise player. G right after an overheat has its full power instead of 40%; left so until it is played.
  - Her relic now gives the talent currency like the others.
- 2026-12-21 — Valencina: the talent tree is the Game Target sign (`TalentVisuals.ValencinaSwords.cs`; the idea, the flip and the colours are the user's):
  - Reds on the hilts, yellows at the points, and a sword carries the yellows that suit its red: rapier = Contrappunto with yellows 1 and 2, saber = Candela with yellows 3 and 4. A yellow that changes its build moves to the other sword. The whites go four to a blade, in order.
  - Pose and palette come from the Limbus icon (hilts up, rapier on top, cream and olive blades, red halo), the shapes from her model, thickened so that a cell can be clicked.
  - Taking a red dims the halo of the other sword and lights the blade edge up to its own yellows; the other yellows stay available, because the pairing is a hint, not a rule.
- 2026-12-21 — Valencina: six whites and two yellows (`ValencinaTalents`), all from the list the user accepted; whites 4 and 8 and yellows 2 and 3 stay disabled (`shortcut:` in `TalentCatalog.ValencinaTree`):
  - Contrattempo: a plain mirror would keep the learnt timing, so the picture is mirrored and the zone moves too, to `0.43` s for every chain. Later and not earlier, because an early zone would open inside the beat and reward mashing.
    Every fourth scale of a streak, not every one past three: "the next needle", as the user put it. Only the picture runs backwards (`RhythmScaleState.Reversed`), time and judging do not.
  - Its second hit lands in the same tick as bare damage: a delayed one would lose the kill of G and need an owner after her death. Only the sound of it is late.
  - La Spada heals by hits on heroes, once per strike: healing by presses could be farmed in the air.
  - Red Line asks for the peak that burns the eye, not for ten AF: Candela would otherwise get it for nothing.
  - No Bow looks at the last press only: any miss before it ends the series by itself.
  - Duelist turns the whole strike into a crit, as one strike has one roll for all its targets.
  - Measured on a dummy, 30 s, all golden (base 6830): Casing 7533, No Bow 7456, Spada 7415, Red Line 7220, Contrattempo 7019, all eight 9108. At 70% golden (base 5890) all eight give 6691. Spada heals 35% of max HP in 30 s of perfect play, 19% at 70%.
    Cool Head and Duelist do nothing on a still dummy, and In Step was not measured.
- 2026-12-21 — Valencina: the last four talents, accepted by the user as offered (`ValencinaTalents.BorrowedBeat`, `ValencinaTalents.DeepCut`, `ValencinaTalents.Fuoco`, `ValencinaTalents.Preda`); no node is disabled any more:
  - Fuoco counts golden hits on heroes, once per strike, like AF: presses into the air would make it free. A miss does not reset it, so it is a reward of volume, not of a streak (that is Contrattempo's).
  - Preda changes only how many cuts a mark needs, at the next cut; a hero who becomes prey with more cuts than that opens at once, never with more cuts than needed.
  - ~~Borrowed Beat pays for each slip~~: Foresight is gone (see below), it now gives AF for a read.
- 2026-12-21 — Valencina rework after the admin's review ("too many mechanics, poor design"), each point chosen by the user:
  - The drum is gone (`ValencinaD.BeginStrike`): a golden strike always has its +30% and Burn, shots always fire, G5 is always the full shot (`ValencinaPass.Finale`), E reloads nothing. The rhythm scale keeps its revolver as a picture.
  - Foresight is gone: one D press per hit, nothing more in the lunge. Two whites that lived on them were replaced by me: Casing became Incendiary (`ValencinaTalents.IncendiaryBurn` on a golden crit), Borrowed Beat gives AF for a read (`ValencinaTalents.BorrowedBeatFuture`). Both stay in her own currencies.
  - ~~T is vision plus G damage on the prey~~ (replaced below the same day): no dash filter, no prey AF, no distraction, one execute threshold. "Others must not punish you for the mark." Preda keeps only its bonus on the prey.
  - ~~G power from the eye alone~~ (AF back below): the user asked for ~400 at eye 30 and AF 0 and more than R (about 367).
  - F goes on after a first thrust that met nobody. Plain basic attack 4× weaker (`0.15 × AGI` per cut) and without Tremor or Burn; the read slash keeps its `1.2×`, Tremor, Burn and Burst (`ValencinaD.ReadSlashDamage`).
  - Rejected: keeping a drum only for F and R. Two meanings of one round was the overload.
  - Second pass, the user: "remove the mark, build its bonus into G", "more damage from AF", "ALL keys toward the mouse":
    - T is gone and its key stays empty (`Loadouts.Slots` has -1 there, as for Tohno). The prey bonus is folded into the base of G (`ValencinaG.EyeBasePct` 52, `ValencinaG.EyePct` 2.6: 130% at a full eye), and AF adds 4% each on top (`ValencinaG.FuturePct`, `ValencinaG.FutureAtStart`): ~564 at 0 AF, ~790 at 10. Kept separate from the eye so a full eye still matters more than speed.
    - The kill reset of G only reopens it. Preda Segnata needs 2 cuts on everyone (it had no other job). Candela burns again as first designed: the shade lived on the mark.
    - The free Coniglio after a read stays aimed by itself, all the way through the attacker (the user: "let it fly on its own to the end"), and no longer needs vision of them: the read itself is the sight. Range `1400` u kept. Everything she presses aims at the cursor.
    - Both passes of W (and the free one) go through walls (`DashTerrainMode.PassThroughAndSettle`, like Ikki's book dash): Coniglio is the hare that slips through. An end inside a building or in a walled-off pocket settles back to the nearest free point of the side she started on. Her other strikes still slide along walls (checked on the real Fuyuki grid: no crossing).
  - Measured on a dummy, 30 s, all golden (base 6830): Fuoco 7320, Preda on the prey 7073 (off the prey 6830 at full gold, slightly less below), Deep Cut 6893. All eight whites 8222; with Spada and Contrattempo 9157, with Spada and Fuoco 8859.
- 2026-12-21 (reworked 2026-12-25) — Round 12 Pepsiman Containment Breach & Big Pepsi Can (`PepsimanRaceState`,
  `SimulationMatch.Pepsiman.cs`, `PepsimanModifiers.cs`, `PepsimanColaMarkModifier`, `UnitKind.Objective`,
  `ItemId.BigPepsiCan`, `PepsimanUnitView`, `PepsimanVendingView`, `BigPepsiCanView`, `PepsimanRaceOverlayView`):
  - **Single-anomaly combat hazard layered over a normal capture-zone round (2026-12-25 rework)**: the original
    two-runner cross-map race with 8 scattered vending machines and `+200` hero MS was disabled because players farmed cans
    on separate halves of Fuyuki instead of fighting. Replaced with one invulnerable neutral `Loadouts.Pepsiman` anomaly
    (`Team = 2`, free-pathing via `Simulation.ClampFreePathToArena`, `Modifier.GrantsComboProtection`) emerging from a
    ground Pepsi emblem at the active capture-zone center after `30` s (Pepsiman Theme plays during `0–30` s, then switches
    permanently to Second Warning) while keeping normal elimination, capture-zone win rules, combos G, and base hero speed
    intact. Four vending machines (2 Pepsi + 2 Cola, `12` s CD — 2 inside the zone and 2 outside on symmetrical flanks) are live from `0` s;
    `ItemId.ColaCan` (`1000` u, `ItemTargetKind.UnitEnemy`) applies `PepsimanColaMarkModifier` (enraged pursuit, `440` vs `310` speed / `320`
    pure tackle), while `ItemId.PepsiCan` (`1000` u, `ItemTargetKind.PepsimanTarget`) pauses Pepsiman to drink for `1.8` s, clears the
    thrower's Cola mark, and makes Pepsiman completely ignore that thrower for `5` s. Normal round victory awards `ItemId.BigPepsiCan`
    to the winning team's damage + can-throw MVP. Tackle CC gates on `Simulation.HasBlockingDefense` + `Simulation.CanGrabEnemy`
    (`combatLevel: 0`) with `triggerReactions: false` so shields/combos/parries are never broken.
    (Rejected: keeping two separate runners — parallel routes encourage PvE avoidance over teamfighting.)
  - **Paired `UnitKind.Objective` vehicle + `BigPepsiCanDriverModifier` for Big Pepsi Can**: spawning a real targetable
    `1200` HP / `0%` MR / stun-immune (`Modifier.Anchors`) `Loadouts.BigPepsiCanVehicle` unit while hiding the riding hero via
    `Modifier.HidesFromMap` + order interception (`OrderKind.Move`/`OrderKind.Stop` steer & drift; primary Q/W/E slots detonate/shrink/grow) reuses standard combat,
    vision, HP bars, and AoE targeting without adding vehicle-mode special cases to `Unit` health or `SimulationCombat.cs`.
    (Rejected: hero-only shield/buff — cannot give the can independent `1200` HP / `0%` MR while keeping the driver untargetable.)
- 2026-12-23 — Okada Izo (`Loadouts.Okada`, `OkadaCombo`, `OkadaD`, `OkadaF`, `OkadaLoadoutView`, `OkadaCloneRig`):
  - **Hero-agnostic `Modifier.IgnoresTrueSight` and `IPassiveStatsAbility.ItemCooldownPercent`**: added two narrow mechanic hooks on `Modifier`/`Unit` (respected in `Simulation.HasTrueSight`, `Simulation.HasTrueSightFor`, `Simulation.IsVisibleToTeam`) and `IPassiveStatsAbility`/`SimulationItems.cs` (`Unit.ItemCooldownMultiplier`) instead of hero-checking `Loadouts.Okada` in shared stealth or item cooldown code.
  - **2026-12-25 — Hero-agnostic `IStandoffDuelProvider` over `OrderKind.QteInput` & `Unit.PressLag` for `OkadaCombo`**: interactive two-player reaction duels (caster bluffs + victim draw before/after the crimson flash) route both participants' presses through the existing `OrderKind.QteInput` packet (`OkadaCombo` on caster, `OkadaComboHoldModifier` on victim) instead of adding a new `OrderKind` or hero checks in `PlayerInput.cs`/`GameHud.cs`, and use `Unit.PressLag` + a `0.20` s single-sided lag grace so remote clients compete fairly against the host. (Rejected: intercepting raw `OrderKind.Cast`/`OrderKind.Move` while stunned — `PlayerInput.cs` blocks `OrderKind.Cast` during `Unit.IsStunned`, and walking right-clicks would cause accidental victim false starts.)
  - **Base-kit F + direct G relic slot + 4 mechanical Yellow talents (2026-12-25 rework)**: adapted Dota `fate/balance`'s W-autocast-toggle→F combo trigger and 4 separate SA stat sticks into `fbt_unity`'s fighting-game conventions — `OkadaF` (`Select Prey`) is immediately available in the base kit (no T slot, matching `Loadouts.Valencina`/`Loadouts.TohnoShiki`), `OkadaCombo` lives directly on slot G gated by `ItemId.OkadaRelic`, E stun was removed across all variations (root-only), and the four unrestricted Yellow nodes were reworked into distinct mechanical upgrades (`OkadaTalents.GeniusEye` passive R sight-copy via `ICastAndItemObserver` + D-parry mastery, `OkadaTalents.CompressedStep` Q mid-dash brake recast + instant F snap, `OkadaTalents.SheathPoise` faster iaido charge + `OkadaSheathChargeModifier` carry + projectile slicing, and `OkadaTalents.SkyOnThatDay` T early recast + Blood Thread + damage-sustained Manslayer with no CD resets or healing).
  - **Legacy `.vpcf` texture & trail-tint fallback in `Fbt.Vfx` (`SpriteCard.cs`, `RenderTrails.cs`)**: stock Dota 2 `phantom_assassin_crit_impact_*.vpcf` blood children predate `m_vecTexturesInput` and store top-level `m_hTexture`, `m_flFinalTextureScaleU/V`, `m_flFinalTextureOffsetU/V`, and `m_vEndTrailTintFactor`. Falling back to these fields when `m_vecTexturesInput` / `m_vecTailColorScale` are absent preserves authentic blood decals/sprays without hand-rewriting 12 upstream `.vpcf` files.
  - **2026-12-24 — Hero-agnostic `Ability.PreservesCursorPointOnSelfCast` & `IParryProjectileHook` for Okada Red Capstones (`OkadaTalents.PhantomIaido` / `OkadaTalents.SteelRhythm`)**: self-cast (`Alt+W`) normally overwrites `Order.Point` with `caster.Position`; exposing `Ability.PreservesCursorPointOnSelfCast` lets `Order.CastOn(index, caster.Id, cursorPoint)` carry both the self-cast intent and the live ground cursor for nearest-clone selection without adding hero checks to `PlayerInput.cs` or a new `OrderKind`. Likewise, `IParryProjectileHook` lets `SimulationProjectile.cs` notify a deflecting defense ability immediately after projectile reflection (boosting reflected projectile speed/LVL) without branching on `OkadaD`. (Rejected: hero-specific `Alt+W` branches in `PlayerInput.cs` or mutating `sim.Projectiles` retroactively from `OkadaD.StepAbility`.)
- 2026-12-25 — Round 16 Triad Duel ("Триумвират 3 в 1", `DuelMode.Triad`, `TriadRole`, `RoundEventId.Round16TriadDuel`,
  `TriadCursorView`, `TriadRolePanel`, `PlayerInput.Triad.cs`):
  - **UI Role Picker beside the existing Entry Seal rather than 3 physical floor pads**: a player volunteering their own hero
    on the cavern Entry Seal cannot simultaneously stand on a second role pad. Keeping one physical Entry Seal for Hero choice
    plus a 3-button role picker (`MatchActionKind.SelectTriadRole`, non-stealable, unclaimed roles auto-filled randomly with
    priority to the volunteered Duelist in 4v4+) lets every player freely choose both Hero and Role.
  - **Authoritative `Simulation.Apply` internal split + `OrderKind.Aim` hover target + `Order.NoCancel` Legs moves**: external inputs
    route through Triad order dispatch (Head → Duelist abilities rewritten to Hands' authoritative `DuelState.TriadCursor0` / `DuelState.TriadCursor1` with `220` u
    unit-target snap; Hands → `OrderKind.Aim` with optional 2-byte `Order.TargetUnitId`, Duelist items, and the Duelist's sole unlocked
    Master; Legs → Duelist `OrderKind.Move`/`OrderKind.AttackMove`/`OrderKind.Interact` forced `.WithNoCancel(true)` so walk spam never cancels Head's cast
    windup under Master Len; split Head/Legs `OrderKind.Stop` preserves the other pilot's state), while buffered order replay bypasses
    external role dispatch (refreshing buffered Head casts from the live team cursor) so cross-player buffered orders never
    trip the external role guard when the arena duelist is owned by a non-Head pilot.
  - **Top-down Triad override for First-Person mode**: suppressing `IFirstPersonModeAbility` camera/WASD during
    `DuelState.IsTriadArena` avoids splitting a first-person camera across 3 independent players while preserving Billy's full
    kit and ammo mechanics on the shared top-down reticle.
- 2026-12-25 — Dark Sakura R Grail Corruption (`DarkSakuraCorruption`, `CorruptedHeroModifier`, `IControllableCompanionAbility`, `PlayerControlSelector`, `DarkSakuraCorruptionView`):
  - **1-byte `InputPacket` escape prefix (`Order.ForCompanion`) + `IControllableCompanionAbility`**: instead of widening every normal Hero/Master input frame with a 2-byte unit id or overloading `Order.ForMaster`, `InputPacket` emits a single `0x1F` escape prefix only on companion orders (`0` extra bytes for Hero/Master, 25 B max frame still well under `1100` B MTU) while preserving all flags (`Order.NoCancel`, `Order.IsVector`, `OrderKind.DrawStroke`, `OrderKind.WeaponSwitch`, `OrderKind.Aim`). `SimulationOrders.cs` routes `Order.ForCompanion` through hero-agnostic `Simulation.GetControlledCompanion`.
  - **`UnitKind.Decoy` + `Modifier.HardCombatLevelCap` (instead of `UnitKind.Hero` or negative `Modifier.CombatLevelBonus`)**: spawning the Corrupted Hero as a targetable `UnitKind.Decoy` automatically excludes it from `Simulation.IsRoundHero` (no false round stall, scoreboard deaths, gold, or respawns) while letting every hero's prefab, animations, `UnitViews.IUnitLoadoutView`, Stands, and targetability work natively. Enforcing LVL 1 via `Simulation.ClampUnitLevelCap` (`Unit.HardCombatLevelCap` inherited through `Unit.OwnerUnitId` onto Stands) guarantees every LVL `>= 1` attack/dash/projectile/defense caps to `1` while leaving non-clashable LVL `0` completely untouched (negative `Modifier.CombatLevelBonus` would have forced `DashParams.ClashesAtZeroLevel`/`ProjectileParams.CollideWithAttacks` and degraded LVL 1 down to 0).
  - **Per-renderer `_Corruption` property in `FbtHeroLighting.hlsl` (`HeroLit.shader` / `HeroTranslucent.shader`)**: driving Heaven's Feel obsidian blackening + world-space ridged blood-crimson Grail veins + crimson rim via `MaterialPropertyBlock` early-outs at `0` for normal heroes with zero extra materials per hero and works automatically across every playable Servant and Stand.
  - **Default upgrade + own Grail shard devour (`MasterCore.IsUpgradedByDefault`, `MasterCore.DevoursOwnGrailShards`, `MasterCoreAbility.DevouredGrailShards`)**: storing `MasterCoreAbility.DevouredGrailShards` directly on `MasterCoreAbility` and adding it inside `MasterCore.MaxManaForRound` ensures Dark Sakura's `+1` max Seal per devoured shard survives round transitions and snapshots cleanly, while granting the Round 6 Yellow Talent inside `Simulation.AddHolyGrailShards` before devouring preserves the paired hero's talent progression and resetting `Unit.MasterUpgraded` inside `Simulation.SetMasterLoadout` when switching away from Dark Sakura avoids leaking her default upgrade to other Masters in sandbox.
  - **Queue-layered Heaven's Feel VFX & 2-pass `DarkSakuraCrownVfx.shader` (SRPDefaultUnlit `Cull Front` -> UniversalForward `Cull Back`)**: separating persistent aura discs (`Transparent+12`), burst portals/craters (`Transparent+14`), 2-pass ordered 3D crowns (`Transparent+17`), and aerial ribbons/wisps/needles (`Transparent+18`), retiring active cast pools on `DarkSakuraCorruption.CueCorruptSummon` with full-alpha handoff, and delaying underfoot aura puddle emerge past `0.55` s eliminates transparent sort-order flips, coplanar ground Z-fighting, and summon blinking.
- 2026-12-25 — Event Briefing Skip Voting (`EventBriefingState`, `Simulation.VoteSkipEventBriefing`, `MatchActionKind.VoteSkipEventBriefing`, `EventBriefingPanel`):
  - **Briefing-only strict-majority (`> 50%`) vote converting in-place to a normal Fuyuki round**: confining skip voting to the authoritative start-of-event `EventBriefingState` pause (where `EventBriefingState.RequiredMask`, disconnect auto-unblock, and same-tick paused snapshot caching already exist) avoids messy mid-event rollbacks of Pig Merchant bets, deaths, or cooldowns. Each connected human player may switch freely between Ready (`EventBriefingState.AcknowledgedMask`) and Skip (`EventBriefingState.SkipVoteMask`) until either `EventBriefingState.HasSkipMajority` (immediate conversion to a normal Fuyuki round with base spawns, capture zone, Buy Phase, and Black Market without re-granting round gold) or `EventBriefingState.AllDecided` without skip majority (event starts).
  - **Immediate Satsujinki chance roll on skipped Round 10 Mansion + `20%` base chance without kill bonus**: removing the per-kill Mansion Satsujinki bonus (`TohnoShikiD.BaseMansionChancePercent` raised from `10%` to `20%`) ensures skipping Round 10 Mansion never penalizes a 3rd-route Tohno; on skip, `Simulation.RollTohnoMansionSatsujinkiOutcome` evaluates the same deterministic chance immediately and passes `immediateAwakening: true` to `IVoidTrialAbility.OnMansionEventEnded` so Satsujinki awakens on Fuyuki Round 10 instead of deferring to Round 11.

## Networking

- 2026-11-08 — FishNet host mode pinned to git tag 4.7.3 (4.7.4 Yak Pro broken): friends
  host matches without dedicated servers.
- 2026-11-08 (updated 2026-12-08) — Unified Server Timeline netcode in Core over FishNet
  broadcasts (Dota 2 / LoL / Battlerite model), tested headless under simulated latency.
  Local host steps the authoritative 60 Hz world directly (`ClientPrediction.SyncLocalHost` +
  1-tick `VisualSmoothing`, `0` ms ping); remote clients draw all units (including own hero)
  and projectiles (`RemoteInterpolation.TryGetProjectilePosition`) from `RemoteInterpolation.World`
  via a trimmed P95−P5 jitter buffer (`1.5` s window, `RemoteInterpolation.MaxDelayTicks` = 10,
  immediate underflow guard) with zero position rollback and `Unit.ViewLag = 0` (no lag-comp
  rewind). `GameNet.PingMs` displays honest sub-ms ack RTT separately from `UnitViews.RemoteDelayMs`.
  (Rejected: client-side own-unit position prediction + 0.2 s `Simulation.SeenPosition` lag-comp
  rewind — split timelines caused dodge-then-teleport rollbacks on every close stun/knockback/clash;
  FishNet prediction attributes; Quantum/Entities ECS rewrite.)
- 2026-11-09 (updated 2026-12-08) — Unreliable 60 Hz LZ4 snapshots (`SnapshotChunks.TicksPerSnapshot`
  = 1, `SnapshotCompressor`, capped at `1100` B chunk MTU for Radmin/PPPoE VPNs, 6-tick
  `SnapshotAssembler`) + redundant `InputPacket` resends (`25` B/frame, `InputPacket.MaxFrames`
  = 24, 4 Hz idle RTT heartbeats, discrete-order priority bitmask). `ServerInputQueue` drains
  empty frames immediately and coalesces consecutive identical `OrderKind.Move`/`OrderKind.Aim`
  bursts while preserving FIFO discrete orders. (Rejected: 30 Hz snapshots — doubled remote
  interpolation baseline; reliable per-tick snapshots — head-of-line freezes; DeflateStream —
  per-tick GC allocations; stateful per-client delta baselines — unnecessary for 2–6 players.)
- 2026-12-08 — Low-latency input sampling & transport flush (`GameNet.BeforeNetworkTick`,
  `ClientOrderQueue`, `Assets/link.xml`): `PlayerInput` samples combat input in `TimeManager.OnUpdate`
  before each 60 Hz tick, remote clients flush fresh discrete orders immediately (deduped against
  same-frame ticks), `LateUpdate` drains late UI broadcasts via dirty-frame Tugboat wakeups,
  and LiteNetLib keeps its default 15 ms sleep so disconnect timers stay accurate.
  (Rejected: overriding LiteNetLib sleep to 1 ms — accelerated internal disconnect timers 1.5–2.5×.)
- 2026-12-09 — Pure offline Polygon sandbox (`GameNet.StartQuickPlay` / `GameNet.IsSoloSandbox`):
  runs local 60 Hz `Simulation` + `ClientPrediction` with zero FishNet sockets or UDP ports,
  and `GameNet.StartLobbyRoom` verifies port bind state so busy port `7770` fails cleanly instead
  of silently joining another local host. (Rejected: binding Polygon to a loopback UDP socket.)
- 2026-11-27 — Netcode hardening (Option A1 + 2026-12-01 audit): bitmask-gated
  unit/cooldown/polymorphic `Ability` state + `DashState.Waypoints` bool + omitted history
  (6 idle Zenitsus fit in 1 MTU), `InputPacket.MaxFrames` = 15 via `BinaryPrimitives`,
  60-tick `ClientPrediction.MaxPending` and `ServerInputQueue.MaxBuffer`, cast-preserving
  drain window, zero-reserialize `RemoteInterpolation.Record`, snapped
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
    `Simulation.ReadState`), clamp `BurnModifier.TickAccum` non-negative, guard failed `Simulation.StartDash` calls in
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

- 2026-12-14 — Team-only map pings (`MapPingBroadcast`, `MapPingKind`, `GameNet.Pings.cs`, `MapPingController.cs`):
  relayed via a dedicated reliable FishNet broadcast rather than `SimEvent`/snapshots so pings stay strictly
  scoped to teammates + spectators, work while dead or paused (when simulation ticks are frozen), add zero
  snapshot bloat, and validate enemy targets against server Fog of War (`GameNet.SanitizePingTarget`) behind a
  per-player token bucket (burst 4, refill 1/s, 0.15 s floor). (Rejected: adding ephemeral pings to authoritative
  `Simulation` state or `SimEvent`, which would leak across teams in snapshots and stall during pause.)
- 2026-12-16 — Wave 4 netcode & 4v4 snapshot architecture (`GameNet.cs`, `GameNet.Lobby.cs`, `Prediction.cs`,
  `RemoteInterpolation.cs`, `NetPackets.cs`, `SimulationState.cs`, `SimulationState.Units.cs`, `AttackClock.cs`):
  - Local host aliases `ClientPrediction.World` directly to the authoritative server `Simulation` via
    `ClientPrediction.SyncLocalHost` (zero host `Simulation.WriteState`/`Simulation.ReadState` in solo and zero
    local `Simulation.ReadState` when hosting), while multi-tick catch-up frames coalesce remote broadcasts to one
    serialize/LZ4/send per frame.
  - Remote clients eliminate double `Simulation.ReadState` (120/s -> 60/s) via an optional compact interpolation
    trailer in `Simulation.WriteState` (`RemoteInterpolation.RecordFromTrailer` + pooled `stateBufferBuckets`),
    zero-GC `SnapshotCompressor.TryDecompressInto` in `SnapshotAssembler.TryAdd`, and FishNet native
    ArraySegment byte slices on `SnapshotBroadcast.Chunk` and `InputBroadcast.Frames`.
  - Keep 60 Hz snapshots (`SnapshotChunks.TicksPerSnapshot = 1`) and shrink 4v4 payload size instead of adding
    16.7 ms latency: compact 2-3 B idle `AttackClock`, compact dead temporary non-hero/non-master unit encoding on
    live snapshots, and out-of-band reliable `DeathRecapBroadcast` gated on `Simulation.DeathRecapVersion`
    (keeping `includeDeathRecap = true` default on `Simulation.WriteState` for full round-trip tests).
    (Rejected: halving snapshot rate to 30 Hz; reusing `Unit` `modifierPool` on server authority without a full
    per-subclass modifier reset contract.)
- 2026-12-16 — **30 Hz snapshots on 60 Hz simulation (`SnapshotChunks.TicksPerSnapshot` = 2, `RemoteInterpolation`)**:
  supersedes the 60 Hz snapshot rate decision for 4v4 stability over Radmin VPN / residential host uplinks.
  In 4v4 (7 remote clients, 3–5 UDP chunks/tick), 60 Hz full LZ4 snapshots drove 1260–2100+ UDP PPS and amplified
  single-chunk packet loss (`1 - (1-p)^K`), starving `RemoteInterpolation` far worse than a steady +16.7 ms
  interpolation interval. Halving snapshot cadence to 30 Hz (`SnapshotChunks.TicksPerSnapshot = Simulation.TickRate / 30`, with
  `RemoteInterpolation` jitter window/shrink/shift-confirm scaled to `SnapshotChunks.TicksPerSnapshot`) cuts host upload, UDP PPS,
  and LZ4/`Simulation.ReadState` CPU in half while keeping 60 Hz server simulation, clashes, and client input streaming intact.
  (Reversible once true delta snapshots fit 4v4 into 1–2 UDP chunks.)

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
  `Assets/Fbt/View/Vfx/Wc3Mdx.shader`):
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
- 2026-12-01 (updated 2026-12-08) — Two-sided hero materials & FBX importer extensions
  (`Assets/Fbt/View/Resources/HeroLitTwoSided.shader`, `VmdlModel.TwoSidedMaterials`,
  `VmdlModel.KeepNodes`, `VmdlModel.AnimRootPrefix`, `VmdlModelImporter`): two-sided models
  flip backface world normals via VFACE (plus `_ALPHATEST_ON` alpha-clip support) instead of
  shading black under stock URP/Lit; `VmdlModelImporter` supports node allowlists and external
  single-root animation curve remapping.
- 2026-12-03 (updated 2026-12-07) — WC3 Classic SD `.mdx` parity & `_SoftFade`: align
  `MdxInstance` / `Wc3DrawCommand.CompareSortOrder` with `mdx-m3-viewer` + Warsmash, tighten
  `Wc3Mdx.shader` `_SoftFade` to `0.25 m`, and exclude `Wc3RibbonTrail` / `Modulate*` from soft
  depth fading (`docs/VFX_RUNTIME.md`).
- 2026-12-16 — Wave 3 VFX runtime architecture (`MdxInstance.cs`, `MdxDefinition.cs`, `VfxPlayer.Wc3.cs`,
  `VfxPlayer.Collect.cs`, `VfxRenderFeature.cs`, `ParticleSystem.cs`, `VfxModelDrawer.cs`, `Wc3Mdx.shader`,
  `ParticleSpritecard.shader`): keep Unity-synchronized `GraphicsBuffer.SetData` (never LockBufferForWrite on D3D12)
  and instead cut upload & draw overhead via static per-geoset index buffers (`MdxDefinition.BuildGeosetIndices`),
  trailing-only Phase 2 instanced batching for depth-tested `MdxFilterMode.Additive`/`MdxFilterMode.AddAlpha` geosets
  (preserving strict `Wc3DrawCommand.CompareSortOrder` across non-commutative modes), 5 distinct global streaming
  buffers bound once per camera pass in `VfxPlayer.BindGlobals`, copy-on-write parent-shared child control-point
  arrays in `ParticleSystem` (`ParticleSystem.EndParallelChildStep`), and single-pass opaque material swaps in
  `VfxModelDrawer` when alpha is opaque. (Rejected: LockBufferForWrite D3D12 async frame races; re-ordering
  non-commutative WC3 blend layers; shared interior `RopeVertex` strips, which break per-segment UV/alpha resets.)

- 2026-12-16 — Time-sliced Draft/Lobby/Buy-Phase precache & D3D12 active-RT GPU PSO warmup
  (`UnitViews.Precache.cs`, `VfxPlayer.Warmup.cs`, `VfxRenderFeature.cs`, `VfxModelDrawer.cs`,
  `BrunoZipperVfx.cs`, `BrunoBodyZipperVfx.cs`, `BrunoZipperArmVfx.cs`, `BrunoKatakanaVfx.cs`,
  `MeshBisector.cs`, `LenSnowArenaView.cs`, `LenSnowTransitionFx.cs`):
  drive time-sliced CPU precaching (`.vpcf`/`.mdx` effects, `VfxModelTable`, procedural hero/arena
  assets, summon prefabs, and sliced `AudioClip.LoadAudioData` batches) during Main Menu, Lobby,
  Draft (`GameNet.LobbySlots`), and Round 1 Buy Phase instead of blocking `UnitViews.Create` on
  frame 1; compile D3D12 PSOs for every precached procedural (`ParticleSpritecard.shader`,
  `Wc3Mdx.shader`, `ParticleProjected.shader`) and custom hero mesh material via tiny degenerate
  0-area draws inside `VfxRenderFeature`'s real URP `RenderGraph` pass (`activeColorTexture` +
  `activeDepthTexture`, exact HDR/MSAA/depth format) budgeted at 6/frame in Lobby/Draft/BuyPhase
  and 2/frame in combat. (Rejected: `Shader.WarmupAllShaders` multi-second startup stalls and
  offscreen dummy RTs whose format/MSAA mismatch still forces D3D12 PSO recompilation on first cast.)
- 2026-12-25 — Unified stylized MOBA / anime hero shading, Baked AO/Height, outer+inner Character Inking & Contact Shadow
  (`Assets/Fbt/View/Resources/FbtHeroLighting.hlsl`, `Assets/Fbt/View/Resources/HeroLit.shader`,
  `Assets/Fbt/View/Resources/HeroTranslucent.shader`, `Assets/Fbt/View/Resources/HeroContactShadow.shader`,
  `Assets/Fbt/View/HoverOutline.shader` Pass 10–11, `HoverOutlineRenderFeature.cs`, `HeroMeshAoBaker.cs`,
  `HeroModelPostprocessor.cs`, `VmdlModelImporter.cs`, `VmdlModel.cs`, `UnitViews.StatusFx.cs`, `MapSky.cs`,
  `Assets/Settings/PC_Renderer.asset`, `Assets/Settings/SampleSceneProfile.asset`):
  - **Unified matte-first `Fbt/HeroLit` + shared `FbtHeroLighting.hlsl` + Baked UV2 AO/Height over raw `URP/Lit`**:
    most imported hero/master models (FGO Arcade, JoJo ASBR, WC3/Dota) ship diffuse-only textures without normal
    or roughness maps, turning chalky and grey-faced under stock Lambert + `AmbientMode.Flat`. Routing character
    FBXs through `Fbt/HeroLit` (shared 1-to-1 with `Fbt/HeroTranslucent` for zero alpha `1 → 0.99` shift)
    provides strictly matte Cloth/Skin (zero greasy Blinn-Phong plastic on fabrics/skin), tight Metal/Leather
    highlights, sculpted anime shadow planes, true-night-gated (`_MapNightShare > 0.62`, zero blue haze on Sunset/Dawn)
    Fresnel rim, automatic surface profiles (incl. Japanese Billy materials and Metal Bat exclusion), optional
    `_MaskMap` + `_BumpMap`, crisp `Aniso 4 / Trilinear / mipBias -0.35 / CompressedHQ` hero textures, and
    import-time Bunnell surfel Baked Mesh AO + normalized feet-to-head Height in UV2 (`HeroMeshAoBaker`, zero
    runtime GPU cost, zero-default-safe encoding). `MapSky` uses `AmbientMode.Trilight`, SSAO direct lighting
    drops to `0.06`, `SampleSceneProfile.asset` raises Bloom threshold (`0.8 → 1.12`, intensity `0.8 → 0.36`)
    with gentle `ColorAdjustments`, and `UnitViews` adds a procedural terrain-sloped contact-shadow quad under
    each unit (`HeroContactShadow.shader`) so heroes stay grounded even inside building shadows.
  - **Two-pass outer+inner silhouette Character Inking (Pass 10–11, stencil bit 5 `0x20`) over inverted-hull extrusion**:
    14 of 17 hero rigs use two-sided thin coats/skirts/hair and split WC3 normals where backface hull extrusion
    bleeds black onto inner capes and cracks at hard seams. Tagging opaque `Fbt/HeroLit` pixels with unused
    stencil bit 5 (`Ref 32, WriteMask 32`, disjoint from GroundDecal bit 6 `64`) lets Pass 10 draw delicate
    inner depth-overlap creases (`Stencil == 32`) while the hero silhouette mask pass + Pass 11 draw a crisp 1.15 px outer
    multiplicative silhouette border (`Stencil != 32`) that frames both dark and light heroes without thinning
    limbs at 70–95 px MOBA height. (Rejected: inverted-hull pass — breaks two-sided cloth/hair cards; inner-only
    outline — invisible on dark outfits and thins limbs.)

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
- 2026-12-17 — Heaven's Door grants `Unit.CanInspectEnemies` to the viewer. Skill timers follow
  `Simulation.IsVisibleTo` even in solo preview. Inventory reads bypass the last-seen cache so
  suppressing the passive restores ordinary fog information without revealing unseen purchases,
  Grail boons, or the enemy's position. Existing snapshots already carry the item and ability state.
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
  `AbilityVisuals.Masters.cs`, `ShiroTraceFx.shader`, `ShiroWeaponMeshes.cs`, `UnitViews.Shiro.cs`):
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
- 2026-12-03 — 3D championship podium (`MatchPodiumStage`, `MatchPodiumOverlay`) & match
  awards (`Unit.Assists`, `Unit.TotalDamageDealt`, `Unit.ZoneContestSeconds`, `MatchAwards`)
  render tiered bridge pedestals with LMB orbit after match end.
- 2026-12-08 — Hold-to-charge release (`GameSettings.HoldChargeRelease`, `OrderKind.ReleaseCast`,
  `Ability.SupportsHoldChargeRelease`): optional key-up release for non-vector chargeable skills
  via a dedicated discrete order that never triggers recasts or duplicates buffered casts under RTT.
- 2026-12-08 — Real team colors in `DuelTopBar` (`DuelHeaderChrome.SetLeftTeam`), customizable
  `HealthBarTeam` RGB colors (`GameSettings.OwnHealthBarColorRgb`, `GameSettings.AllyHealthBarMatchesOwn`),
  and spectator perspective toggle (`HudChrome.SpectatorTeam`).

- 2026-12-14 — Ally gold & item transfer (`Simulation.TransferGold`, `Simulation.CanTransferItem`,
  `Simulation.TransferItem`, `ItemCatalog.IsShareable`, `SimEventKind.GoldTransferred`, `SimEventKind.ItemTransferred`):
  gold moves strictly 1:1 (never triggers earned-gold multipliers like Kiritsugu +25%); item shareability is
  parsed directly from KV ItemShareability (ITEM_FULLY_SHAREABLE, blocking relics, `ItemId.Contract`,
  `ItemId.ZelretchSword`, and `ItemId.BlackMarketGuard`), requires `ItemCatalog.ItemTransferRange` (600 u) OR
  both heroes in own base OR `RoundState.UniversalShop`, preserves `ItemSlot.Projected` and adopts
  `Math.Max(srcCd, sharedCd(recipient))`, clears full-refund grace on the received item, and clamps
  `ItemSlot.RefundCharges` <= `ItemSlot.Charges` on split stacks so snapshot invariants hold. Exposed via Scoreboard/TopBar RMB
  for gold and drag-to-portrait/drag-to-hero/RMB item menu for items.
- 2026-12-16 — Wave 3 View & UI Toolkit CPU optimization (`HudMesh2D.cs`, `HudBars.cs`, `HeroPanel.Slots.cs`,
  `GameHud.Overlays.cs`, `FirstPersonAimOverlay.cs`, `UnitViews.Bruno.cs`, `BrunoZipperVfx.Geometry.cs`,
  `UnitViews.BillyKnifeRigs.cs`): migrated all hot combat `Painter2D` overlays to batched `HudMeshBuilder`
  geometry (single `HudMeshBuilder.Flush` per widget, zero LibTess tessellation, animated FP bars via `style.scale`
  without `UsageHints.GroupTransform`); cached Bruno ground-conformed rings in world-space polar bins (rather than
  rotating tilted meshes) so rotating rings stay conformed to Fuyuki stairs/ramps with 0 per-frame terrain raycasts;
  kept Billy FPS CS2 rigs on transform-diff gated `SkinnedMeshRenderer.BakeMesh` rather than DrawRenderer because
  disabled/offscreen `SkinnedMeshRenderer`s skip Unity skinning jobs and multi-submesh arms need per-submesh
  `MaterialPropertyBlock`s in `HoverOutlineRenderFeature.NoirAim.cs`.
- 2026-12-20 — Shared View/HUD/Map infrastructure (`IHudModal`, `HudAssets.cs`, `ViewRuntimeUtils.cs`,
  `RasterEmblemCompositor.cs`, `MeshClusterUtils.cs`, `RohanSharedVfxAssets.cs`,
  `TohnoQteChoreographyShared.cs`, `PatchNotesPanel.ArchiveLegacy.cs`): replaced 14 copy-pasted
  modal lists in `GameHud` with a single `IHudModal` registry, centralized cached texture/font/string
  helpers in `HudAssets`/`HudFormat` (removing per-frame `Resources.Load`), unified Play/Edit disposal
  and quad/ring primitives in `ViewRuntimeUtils` with domain-reload cleanup, unified 5× `MapWorld`
  spatial-grid triangle raycasts behind one generic struct filter, and split `PatchNotesPanel.Archive.cs`
  to keep well below the `2400`-line file cap.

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
- 2026-12-05 — `FuyukiMapOptimizer` preserves manual scene overrides & chunk edits via
  `FuyukiOrigBindings.ChunkOverrides` instead of reverting `MapWorld` prefab instances.
- 2026-12-13 — Optional FNAV JUMP trailer (`FuyukiNavBaker`, `MapNavGrid.CanTraverseJump`)
  stores absolute obstacle heights and blocked cells so 3D jump/air movement sweeps unit
  footprints cleanly over low obstacles and roofs without getting stuck.
- 2026-12-14 — Lazy per-`Simulation` dynamic prop nav overlay (`MapNavGrid.DynamicProps.cs`,
  `Simulation.cs`, `SimulationProps.cs`, `MapWorld.Obstacles.cs`): displacing baked static map
  props (`MapPropKind.Car`, vending machines, benches, lamps/signs, trees) lazily clones only the
  mutable nav walkability/step/component arrays on first displacement and unblocks vacated
  dash-passable/`MapNavGrid.NavTree` cells (synced across snapshots in `Simulation.ReadDynamicProps`,
  restored on `Simulation.ResetMapProps`) without blocking landed prop spots.
- 2026-12-16 — Wave 2 Fuyuki tree shadow proxies, bark pruning, frustum-culled night lights &
  build-only backup stripping (`FuyukiMapOptimizer`, `FuyukiTreeBakeHelper.cs`, `FuyukiBuildStripper`,
  `MapSky`, `MapPropViews`):
  - Prune invisible fine canopy twigs/upper outskirts limbs only inside `FuyukiMapOptimizer` chunk
    baking (never mutating pristine source meshes so `FuyukiMapOptimizer.RevertAll` stays lossless).
  - Replace alpha-tested swaying `FuyukiLeaf.shader` shadow casting on Arena tree chunks with opaque
    recessed multi-lobe/cone shadow-proxy chunks (`FuyukiBuilding.shader`) paired with
    `MapPropViews` chunk unlock so uprooted trees never leave ghost shadows.
  - Mark only pure-GPU optimized chunk meshes (trees, shadow proxies, outskirts port instances)
    non-readable in `FuyukiOptimized_meshes.asset` while keeping buildings/roads/obstacles/trees
    source meshes readable for `MapWorld` raycasts, `MapPropViews`, and `FuyukiNavBaker`.
  - Strip inactive `MapWorld.OutskirtsPort` & replaced mega-mesh/static-batch backups only inside
    `FuyukiBuildStripper` (`BuildPipeline.isBuildingPlayer`), explicitly preserving `MapWorld.Trees`
    (`FuyukiTreeInstance` needed by `MapPropViews` chunk unlock), `MapWorld.ZonesExtra`, and
    `MapNightLight` subtrees.
  - Cull `MapSky` night lights against `HudChrome.MainCamera` frustum (range + 2.5 m) in Play Mode
    only (keeping Edit Mode / offscreen renders untouched) so Forward+ stays well below the 248-light cap.
- 2026-12-16 — Lossless hero FBX import optimization via `HeroModelPostprocessor` + `HeroMeshSimplifier`
  (postprocess order 100, strictly after `VmdlModelImporter`):
  - Chosen over Blender FBX re-export because `li_shuwen.fbx` embeds 18 Legacy `AnimationClip`s and
    in-place mutation during Unity import keeps source FBXs & git history clean and reversible.
  - Losslessly merges Li Shuwen's 84 body SMRs into 1 multi-submesh SMR (89 -> 6 SMRs, 89 -> 11 submeshes)
    while keeping the 5 glasses SMRs (`UnitViews.LiShuwenGlasses.cs`) untouched; enables
    `ModelImporterMeshCompression.Low` across `Assets/Art/Heroes/` (excluding
    `Assets/Art/Heroes/billy_kid/Resources/BillyFps`) while keeping meshes readable for VFX surface placement
    and bisection/decapitation. (Rejected: automatic QEM decimation on Ricardo/Lei Heng/Billy — collapsed flat
    multi-bone cloth panels across coat/pant bones causing leg clipping; high-poly topology edits stay manual in Blender.)
- 2026-12-16 — Wave 4 FoW shadowcasting, static prop CSR grid & LOH warmup (`MapNavGrid.Sight.cs`,
  `FogOfWarView.cs`, `MapNavGrid.cs`, `MapNavGrid.DynamicProps.cs`, `NavPathfinder.cs`, `SimulationProps.cs`,
  `HeiCombo.cs`):
  - Replace O(R^3) per-cell DDA in `MapNavGrid.StampSightMask` with iterative zero-GC O(R^2) 8-octant exact
    sub-cell shadowcasting (preserving `MapNavGrid.CliffSightHeight`, 3x3 start-in-tree exemption, front wall/tree
    faces, `MapNavGrid.ZoneId` isolation, dynamic tree unblocking, and circular feathering; ~6.3x faster with 99.99% parity on
    Fuyuki), keeping `MapNavGrid.HasLineOfSight` exact DDA and coarsening `FogOfWarView` cache quantization to 16 u.
  - Index static map props into an immutable flat CSR 512 u spatial grid (`MapNavGrid.QueryPropsInRadius` /
    `MapNavGrid.QueryPropsInBounds` with inline stack deduplication and exact index-order tie-breaking).
  - Prewarm & pool the mutable dynamic prop nav overlay on `MapNavGrid.BaseGrid` (`MapNavGrid.PrewarmDynamicOverlay`,
    `MapNavGrid.RentDynamicOverlay`, `MapNavGrid.ReturnDynamicOverlay`) rather than replacing raw nav arrays with a
    sparse dictionary, eliminating mid-combat LOH allocation hitches while keeping zero-branch raw array speed in
    shadowcasting and A*; shrink `NavPathfinder` buffers (~1.43 -> ~0.77 MB) and prewarm via
    `Simulation.WarmupNavigation` on match/sandbox start.
- 2026-12-16 — Parallel Master Len Snowstorm arenas via coordinate-shifted slots + single movable 3D arena
  (`MapNavGrid.cs`, `MapNavGrid.Dash.cs`, `MapNavGrid.Jump.cs`, `MapNavGrid.Sight.cs`, `NavPathfinder.cs`,
  `MasterLen.Snowstorm.cs`, `LenSnowArenaView.cs`, `MapWorld.cs`, `FogOfWarView.cs`, `HudMinimap.cs`):
  - Allocates up to `MapNavGrid.MaxSnowArenaSlots` (`6`) simultaneous snowstorm arenas at
    `MapNavGrid.SnowArenaCenterOf` spaced by `-8192 u` along `-X` (`MapNavGrid.SnowArenaSlotSpacing`, an exact
    multiple of `MapNavGrid.Cell` and `MapNavGrid.HeightCell` west of `MapNavGrid.OriginX`), mapping shifted
    slot queries analytically back onto baked slot `0` in `MapNavGrid`/`NavPathfinder`/`FogOfWarView` while
    repositioning the single `LenSnowArenaView` root to the viewer's active `MapWorld.ShownSnowSlot`.
  - Chosen over virtual realm-ID phasing on the same coordinates (which would require filtering across every
    AoE, projectile, summon, dagger net, portal, FoW, VFX, and 3D audio path) and over baking 6 static nav/3D
    arenas (which would bloat `fuyuki.nav.bytes`, FoW texture size, and memory with zero gameplay benefit).
- 2026-12-21 — Full-scale 2-story Tohno Mansion on a dedicated `MapNavGrid.MansionSubGrid` & View-driven swinging doors
  (`MapNavGrid.Mansion.cs`, `MapNavGrid.cs`, `NavPathfinder.cs`, `FogOfWarView.cs`, `HudMinimap.cs`, `MapWorld.cs`,
  `TohnoMansionDoorController.cs`, `FuyukiTohnoMansionBuilder.cs`):
  - Host the expanded 115.2×79.4 m (`180×124` nav, `360×248` height) Tohno Mansion (`MapNavGrid.ZoneMansion`) at
    `MapNavGrid.MansionCenter` (`(0, -24000)`) on an analytically generated `MapNavGrid.MansionSubGrid` delegated by
    `MapNavGrid`, `NavPathfinder`, `MapWorld`, `FogOfWarView`, and `HudMinimap`, keeping `fuyuki.nav.bytes` strictly
    at `305×360` with zero binary bloat or overlap with Fuyuki/Snow/UBW/AOTK/Duel/Void zones.
  - Keep all 24 `MapNavGrid.MansionDoors` openings unconditionally `MapNavGrid.NavWalkable` in `Fbt.Core` while
    `TohnoMansionDoorController` swings both hinged leaves smoothly away from approaching visible units in `Fbt.View`
    (respecting `FogOfWarView` for hidden enemies and zero-cost when `ZonesExtra/mansion` is inactive), avoiding
    door-blocking desyncs or dash snags in fast hero duels.
- 2026-12-21 — Valencina: two holes found by a review with random fights, closed without new rules:
  - A dash she has read flies on and met the free Coniglio that answers it: an equal LVL cancelled both, a higher one only hers (Lei Heng Q and W, Metal Bat E, D and W of another Valencina). One cast has one outcome, so a read dash no longer clashes with any of her dashes (`ValencinaD` as `IClashEvader`).
  - The slash after a read froze the window of an open chain but not its scale: a press after the scale struck without gold and without a price. The scale now waits through the slash like the window, W's window too, and the slash refills no beat while a scale waits.
- 2026-12-25 — Valencina hotfix and buff, the points are the user's after matches, the numbers mine:
  - E reads LVL 3 / 2 / 1 by the eye. The free pass that answers a read is combo-protected while it runs (`ValencinaW.Countering`, as Ricardo's counter dash) and faster; a cast W and the empowered basic attack are not protected.
  - G broke off mostly by her own E: it opened a standing read while the scale of G ran out. E is refused from the draw of G to its end. The draw also ignores stuns now; rejected: protection for F and R too, they are ordinary skills.
  - A kill reopens G after `ValencinaG.KillResetCooldown`, a plain cooldown: the button shows it by itself and AF only shortens it a little.
  - Candela overheated too often and was empty there. The golden zones stay in overheat as a pure bonus (the long windows of overheat are kept, a miss is free) and the eye burns twice as slowly. AF stays 0 in overheat and the damage penalty stays. Rejected: a pause of the burn out of combat (the price of the talent is that it does not stop) and a faster exit by golden hits (a shorter overheat reopens G sooner).
  - `ValencinaD.InFight` counts an enemy who hides in her sight, invisible or off the map, so the eye may be burnt before a fight; fog and walls still do not count.
  - Her theme plays with G only, as Hei's: spatial, from her, silent for who does not see her. This replaces the theme from the first overheat to her death.
- 2026-12-21 — Local-only hallucination pipeline (`AbilityRoles.cs` `ILocalIllusionAbility` / `LocalIllusionState`,
  `TohnoSchizophrenia.cs`, `MapPropViews.Chairs.cs`, `ViewClock.cs`, `LocalIllusionOverlay.cs`,
  `TohnoSchizophreniaView.cs`):
  - Keep hallucination timing, prop proximity checks, fake-gank positions, QTE judgment, and stack deltas
    authoritative and snapshot-serialized in `Fbt.Core`, while rendering chairs, phantom clones, hostile ally
    bars/minimap/rim, audio muffle, and field QTE exclusively on the owner's local client via hero-agnostic
    `ILocalIllusionAbility`.
  - Split `ViewClock.EnvironmentMuffle` into independent snowstorm (`ViewClock.StepEnvironmentMuffle`) and mental
    (`ViewClock.SetMentalMuffle`) channels combined by `Mathf.Max`, preventing `LenSnowArenaView` from clobbering
    sensory muffle; keep combat-capable `TohnoSchizoKind.PhantomNanaya` QTE bound cleanly without hijacking combat movement.
- 2026-12-22 — Tohno Void Trial routed inside live abandoned `MapNavGrid.ZoneMansion` with stencil-excluded `HoverOutlineRenderFeature.SetVoidMansionVeil` & running Nanaya phantoms
  (`TohnoVoidTrial.cs`, `TohnoVoidEventView.cs`, `TohnoVoidAbandonedAtmosphere.cs`, `TohnoVoidPhantomView.cs`,
  `MysticEyes.shader`, `HoverOutlineRenderFeature.MysticEyes.cs`, `HoverOutlineRenderFeature.cs`, `MapWorld.cs`,
  `MapSky.cs`, `TohnoMansionDoorController.cs`):
  - Reuse the live 2-story `ZonesExtra/mansion` geometry, 37 cutaway occluders, 24 swinging doors (half-ajar draft
    creak + owner/phantom-only swinging in Void), and `MapNavGrid.MansionSubGrid` A* routing (`6` curated room-to-room
    routes) instead of authoring a duplicate derelict mansion mesh; fall back to `MapNavGrid.ZoneVoid` only on minimal
    test grids lacking `MapNavGrid.MansionSubGrid`.
  - Composite the Void darkness & abandoned-mansion weathering (quenched dead lamp bulbs/hearth embers, damp wall
    drips, dark structural cracks, dusty faded hues, seamless world-space mist ribbons, foreground-only Laplacian
    contours + Bayer dither-dot suppression) in `MysticEyes.shader` Pass 1 (`AfterRenderingOpaques + 1`, skipping Hero
    stencil bit `0x40` before transparent cobwebs/dust/footprints/phantoms and Pass 0 Death Lines), avoiding blotchy
    ground-quad fog discs and keeping Tohno crisply lit in pitch-black Void.
  - Simulate up to `8` solitary running Nanaya phantoms (`TohnoVoidTrial.MaxPhantoms`, room-scoped patrol lanes with
    strict `>= 1150` u same-floor segment separation so clones never run together) authoritatively with snapshot
    serialization (`+3` Nanaya stacks each on same-floor collision), rendered via shared `TohnoComboCloneRig`
    (`qiye1.fbx` `walk`) plus trailing spectral ghosts.
  - Keep tight `500` u (`5.0 m`) dim glasses-ON visibility in Void (`TohnoShikiD.TryModifyVision` + `MysticEyes.shader`
    Pass 1 `_VoidVeilTexel.w`), mounting `5–7` opaque flush-wall Fake Doors (`TohnoVoidPropsView`) that inherit
    `HoverOutlineRenderFeature.SetVoidMansionVeil` shading identically to real doors in the dark and betray themselves
    with crimson Death-Line X-fractures strictly under Mystic Eyes, plus `10` random-room Memory Shards (`+2.5%` each)
    and a Mansion Key required to unlock the Exit.
- 2026-12-22 — Tohno 3rd (Schizophrenic) route & Round 10 `TohnoMansionEventState` stub
  (`TohnoShikiD.cs`, `TohnoShikiModifiers.cs`, `TohnoMansionEventState.cs`, `SimulationMatch.TohnoMansion.cs`,
  `RoundState.cs`, `RoundEvent.cs`, `EventEncyclopediaCatalog.cs`):
  - Reaching `>= 50` Tohno and `>= 50` Nanaya stacks before Round 6 (`TohnoShikiD.AutoEvolutionRound`) locks Tohno onto
    `TohnoShikiD.SchizoRouteActive`, enabling `TohnoSchizophreniaState.AutoTriggersEnabled`, suppressing Round 6 &
    `±30` diff auto-evolution so Nanaya stacks can climb to `80+`/`90+`, automatically entering Round 8 Void Trial, and
    computing the live Round 10 chance breakdown directly via `TohnoShikiD.ComputeTohnoMansionEventChanceBreakdown` inside
    the route-adaptive D tooltip (`AbilityVisual.DescribeWithWorld`) without a duplicate HUD buff modifier (missing `50/50` by Round 6 breaks
    ties to `TohnoEvolution.PureNanaya`).
  - Route Round 10 Mansion Event eligibility strictly through `IVoidTrialAbility.TryGetRound10MansionEventChance`
    (`0%` base unless `TohnoShikiD.SchizoRouteActive`; `+2.5%` per round deficit up to `6`, `+2.5%` per Void Memory
    Shard up to `10`, `+5%` at `80+` / `+10%` at `90+` Nanaya), keeping `SimulationMatch.TohnoMansion.cs` hero-agnostic.
- 2026-12-22 — Void Mansion unified directed door-sequence graph, prerequisite locks & F10 tactical map
  (`TohnoVoidMansionData.cs`, `TohnoVoidTrial.cs`, `AbilityRoles.cs`, `MapNavGrid.Mansion.cs`,
  `TohnoMansionDoorController.cs`, `TohnoVoidDressingsView.cs`, `VoidMansionMapPanel.cs`, `MatchMenu.Drawer.cs`):
  - Replaced isolated random warped-door pairs and standalone permanent barricades with a single
    authoritative generated transition sequence covering almost all mansion doors (`~20` of `24`, leaving `4`
    normal bypass doors) linked as a deterministic cycle `1 -> 2 -> ... -> N -> 1` with fixed
    `VoidSequenceDoorViewState.DestExitSign` / `VoidSequenceDoorViewState.DestRoomId` and `5–6` acyclic
    prerequisite-barricaded doors (incl. multi-step chains) physically boarded up with wooden planks/chairs until
    their trigger door is traversed.
  - Verified every generated layout and candidate lock via stack-only directed BFS (`TohnoVoidMansionData.VerifySequenceGraph`)
    proving Key/Exit remain reachable even with all locked doors sealed (non-mandatory labyrinth layer), zero dead-end room
    traps at any unlock stage, and full topological unlockability of every locked door; replaced long global warp cooldown
    with per-exit-door immunity (`TohnoVoidTrial.WarpedDoorExitImmunity` / `TohnoVoidTrial.WarpedDoorExitClearRadius`) +
    `TohnoVoidTrial.WarpedDoorGlobalCooldown` debounce so sprinting across rooms never skips the next sequence door.
  - Built `VoidMansionMapPanel` strictly against hero-agnostic `IVoidTrialAbility` (`VoidSequenceDoorViewState`) and
    `MapNavGrid` static mansion geometry, docked beside the F10 drawer while open in Void Mansion with floor/arrow filters,
    live player chevron, hover/pin door highlights, and an interactive ordered step list.
- 2026-12-22 — Round 10 Tohno Mansion Event architecture (`TohnoMansionEventState.cs`, `SimulationMatch.TohnoMansion.cs`,
  `MapNavGrid.Mansion.cs`, `MapNavGrid.Sight.cs`, `SimulationItems.Deployables.cs`, `SimulationState.cs`, `TohnoShikiCombo.cs`,
  `TohnoMansionEventView.cs`, `TohnoMansionIllusionView.cs`, `ViewClock.cs`, `FogOfWarView.cs`, `DuelTopBar.cs`):
  - **Immutable-base `uint blockedDoorMask` for closed-door LoS**: precompute `mansionDoorCells` once in
    `MapNavGrid.BuildMansionSubGrid` and resolve closed-door `MapNavGrid.NavSightBlocked` flags into a `22 KB` per-subgrid
    scratch copy via `MapNavGrid.ResolveSightFlags` (updating only changed door bits in `O(changed)`),
    threaded through `MapNavGrid.HasLineOfSight` and `MapNavGrid.StampSightMaskLocal` (`FogOfWarView` mixes `blockedDoorMask` into
    `dynamicSightStamp`). Avoids mutating shared `mansionSubGrid.flags` between host/client/tests and guarantees
    `0` overhead outside Round 10 (`blockedDoorMask == 0`).
  - **Hero-agnostic ally hiding & contagious hallucinations**: added `Simulation.HidesOutOfSightAllies` (gating
    `Simulation.IsVisibleTo` for teammates, `DuelTopBar` `?` shroud, and `GameHud` inspection), `Simulation.TryGetLocalIllusionState`
    (merging `ILocalIllusionAbility` with `TohnoMansionEventState.IllusionSlots` so `LocalIllusionOverlay`, `PlayerInput`,
    `UnitBars`, and `UnitViews` handle non-Tohno victims with zero hero checks), and `IVoidTrialAbility.OnMansionEventStarted`
    / `IVoidTrialAbility.OnMansionEventEnded` (locking `TohnoMysticEyesModifier.LockedOn` at `-6 u/s` from full Eyes vision while other heroes keep the `600 u` mist cap, and triggering
    `TohnoEvolution.Satsujinki` on Round 10 win).
  - **Per-source FoW audio muffling (`ViewClock.EvaluateMansionSourceMuffle`) & `SimEventKind.MansionCue`**: rather than
    reusing `LenSnowArenaView`'s global `ViewClock.EnvironmentMuffle`, Round 10 samples `FogOfWarView.TrySampleSimPointVisible`
    per `AudioSource` (`UnitViews.Entry`, `lightningPool`, `VfxSoundPlayer`, and `TohnoMansionEventView` 3D door/beacon voices)
    so seen sources stay crisp (`100%`) while unseen room sounds muffle (`28%`, `480 Hz` low-pass); `SimEventKind.MansionCue`
    uses `0xFFFF` unit-id sentinel in `SimulationState.cs` for world cues (doors, phantom slams, fire start) so remote snapshots
    round-trip cleanly.
  - **Abandoned atmosphere & unified fluid burning-mansion rendering without asset duplication** (`MysticEyes.shader`,
    `MansionCinemaFire.shader`, `MansionCinemaFireBatch.cs`, `HoverOutlineRenderFeature.MysticEyes.cs`, `TohnoVoidAbandonedAtmosphere.cs`, `TohnoVoidDressingsView.cs`,
    `TohnoMansionVisualAssets.cs`, `TohnoMansionFireView.cs`, `TohnoMansionMovieFireRig.cs`, `GameHud.cs`): rather than duplicating cobwebs, moonbeams, dust-sheeted furniture, or
    creating a second URP render feature, Round 10 routes `MapSky` into `"abandoned_mansion"` (preserving `"void_mansion"` for Round 8 FP Void Trial), uses opaque true Fog of War (`alpha = 1.00` in `FogOfWarView.cs`) with twin elevated `LenBlizzardVeil.shader` mist layers floating above all `9.18 m` walls (driven by a linear mist noise texture so clouds never sRGB-crush to zero, while 1F/2F floor mist sets zero shroud opacity so walls never outline behind FoW and evaporates smoothly once the inferno ignites), reuses `TohnoVoidAbandonedAtmosphere.StepMansionEvent`
    (hiding FP ceilings, FoW-gating cobwebs/shafts/dust via `FogOfWarView.SampleSmoothVisibility`, and shifting window shafts from moonlight to flickering fire glow) and `TohnoVoidDressingsView.StepMansionEvent` (clutter + cracked antique
    mirrors without Void barricades/jumpscares), clips `MysticEyes.shader` Pass 0 Death Lines strictly to `FogOfWarView` visibility without double-crushing nocturnal floors (keeping trigger Tohno on full eroding Mystic Eyes vision while other heroes have the `600 u` mist cap), adds Pass 2 ("MansionEventAtmosphere") to `MysticEyes.shader`
    (`AfterRenderingOpaques + 1`, skipping Hero stencil `0x40`) for world-space aged marble patina, baseboard cavity AO, damp/dust weathering, and FoW-gated gradual pre-fire (`0:40..1:00`) and Phase 2 soot scorching,
    localized floor ember pockets, and perimeter firelight bounce across both 1F and 2F without desaturating firelit rooms. Both Movie 1/2 (`TohnoMansionMovieFireRig`) and the Round 10 Event (`TohnoMansionFireView`) share `MansionCinemaFireBatch` + `MansionCinemaFire.shader` (Valve FumeFX/Maya fluid sprite sheets `fire_particle_2`, `fire_burning_character`, `smoke_loop`, `particle_glow_04`, `fleks_ember` batched into 6 dynamic meshes with optional per-vertex `_UseFow` FoW gating, 4 flickering firelights, glowing volcanic window/chandelier/plaster `MaterialPropertyBlock` overrides, and van der Corput pop-free perimeter density scaling around the shrinking SafeZone floor seam), replacing the earlier procedural quad-card/cylinder fire shader.
- 2026-12-22 — `TohnoEvolution.Satsujinki` unified upgraded form (`TohnoShikiD`, `TohnoShikiCombo`, `SatsujinkiF`, `TrueTohnoCombo`, `PureNanayaCombo`, `TohnoShikiTalents`, `TohnoMysticEyesOverlay`, `TalentVisuals.TohnoEmblem.cs`):
  - **Semantic power gates (`TohnoShikiD.HasTrueTohnoPowers` / `TohnoShikiD.HasPureNanayaPowers`)**: separated
    upgraded-form gameplay powers from single-form identity checks (`TohnoShikiD.IsTrueTohno` / `TohnoShikiD.IsPureNanaya` / `TohnoShikiD.IsSatsujinki`,
    kept strictly for model prefabs, `TohnoShikiD` stance lock, `NanayaW` qiye1 baked-height quirk, `NanayaF`
    exclusivity, and `Ability.AltSlotAbility`) so Satsujinki inherits every True Tohno and Pure Nanaya upgrade cleanly
    without duplicating logic.
  - **8-slot layout without `NanayaF` (Sensa) & stance-swapped F/G**: because Satsujinki keeps active D stance
    swapping and `TrueTohnoT` on T in both stances, slot F switches by stance (`SatsujinkiF` Death Fissure in
    Tohno stance ↔ upgraded `TohnoShikiCombo` Mystic Eyes in Nanaya stance, staying active across stance swaps
    with True Tohno's `5 s` CD, `+25%` MS, `-6/s` decay, unobstructed vision, and glare-free overlay, omitting
    `NanayaF`), while slot G switches between `TrueTohnoCombo` and `PureNanayaCombo` with independent
    `Ability.CooldownRemaining` and per-round `TrueTohnoCombo.UsedThisRound` / `PureNanayaCombo.UsedThisRound` limits
    so Satsujinki can cast both G combos in the same round.
  - **All-stance Death-Line deferred damage & 5/6 `TohnoShikiTalents.TreeVariantSatsujinki` emblem**: all damaging Nanaya skills
    (`NanayaQ`, `NanayaW`, `NanayaE`, `NanayaR`, `NanayaQ2`, `NanayaE2`) now route through `TohnoShikiD.OnTrueTohnoSkillDamage` (no-op outside
    `TohnoShikiD.HasTrueTohnoPowers`), so Satsujinki stacks and detonates deferred damage in both stances. Talent sync grants
    `TohnoShikiTalents.SatsujinkiMask` (5/6 nodes, leaving only `TohnoShikiTalents.NanayaSensa` excluded on the
    dual Glasses + Knife emblem under `TohnoShikiTalents.TreeVariantSatsujinki`).
- 2026-12-23 — Round 8 Void/Duel sync (`DuelPhase.VoidEscapeHold`), R8/R10 no-draw rules & all-client Round 10 Finale Movies
  (`TohnoVoidTrial.cs`, `DuelState.cs`, `SimulationMatch.cs`, `SimulationMatch.Duel.cs`, `SimulationMatch.TohnoMansion.cs`,
  `TohnoMansionEventState.cs`, `TohnoShikiD.cs`, `TohnoShikiLoadoutView.cs`, `TohnoQteDirectorView.cs`, `QteTrialOverlay.cs`, `LocalIllusionOverlay.cs`):
  - **Synced Round 8 Void lifetime & post-Duel `30 s` escape hold**: Round 8 Void Trial runs alongside the Duel for up
    to `TohnoVoidTrial.MaxRound8Duration` (`120 s`), rather than truncating mid-duel at `60 s` or being cleared by
    round reset in 2v2+. When a Round 8 Duel finishes while any hero is still in Void, `SimulationMatch.Duel.cs`
    freezes arena combat into `DuelPhase.VoidEscapeHold` (preserving `DuelState.PendingVoidHoldWinner` / `DuelState.PendingVoidHoldReason`),
    triggers a `30 s` `TohnoVoidTrial.EscapeCountdownActive` bar in `LocalIllusionOverlay`, and finalizes `Simulation.EndRound`
    (with bet payouts and Yellow talent) the instant Void ends.
  - **No draws on Round 8 Duel & Round 10 Mansion + shared `TohnoMansionEventState.FinaleActive` cinema**: natural
    timeout/mutual-wipe draws on Round 8 Duel and Round 10 Mansion resolve deterministically without returning `-1`
    (retaining `RoundEndReason.Forced` for sandbox/admin ends). Round 10 Mansion ends immediately in defeat for Tohno's
    team if the trigger Tohno dies or his Mystic Eyes reach `TohnoShikiCombo.MinVisionRadius` (pausing environmental fire/eye decay once
    all enemies are already defeated). Before transitioning to Round 11, `TohnoMansionEventState.FinaleActive` broadcasts
    the Grand Foyer movie (`TohnoQteOpponent.TohnoInterceptMovie` on win → `TohnoEvolution.Satsujinki`;
    `TohnoQteOpponent.TohnoLastArcMovie` on defeat → `TohnoEvolution.PureNanaya` with `playAwakening: false`) to all
    clients via `TohnoQteTrial.SyncFromMansionFinale` even when Tohno died, hiding world units and Mansion fire overlays
    so Round 11 starts cleanly with full Buy Phase.
- 2026-12-23 — Satsujinki `13.50 s` accelerating awakening transition (`TohnoSatsujinkiAwakening.cs`, `TohnoShikiD.cs`,
  `AbilityRoles.cs`, `SatsujinkiAwakeningView.cs`, `TohnoMysticEyesOverlay.cs`, `HoverOutlineRenderFeature.MysticEyes.cs`,
  `MysticEyes.shader`, `MapSky.cs`, `LocalIllusionOverlay.cs`, `FollowCamera.cs`):
  - **Shared pure-Core `SatsujinkiAwakeningSchedule` & `TohnoShikiD.PendingSatsujinkiAwakening` R10→R11 handoff**: Round 10 Mansion
    victory sets `TohnoEvolution.Satsujinki` immediately (preserving existing round-end evolution/talent invariants) and
    arms `TohnoShikiD.PendingSatsujinkiAwakening`, which survives round-return cleanup (while `RoundState.Active` is false) and fires inside
    Round 11 `Simulation.StartRound` → `Ability.OnRoundReset` (when `RoundState.Active` is true), plus F10 preset 6. Putting the 13-proc timeline (`0.55..11.84 s`,
    virtual `50→99` Nanaya stacks, `12.00 s` final snap, `13.50 s` unlock) in `SatsujinkiAwakeningSchedule` keeps Core
    `LocalIllusionState` (`LocalIllusionState.SnapAtmosphere`) and View (`SatsujinkiAwakeningView`) lockstep across host and remote snapshots.
  - **Combined Mystic Eyes + Schizophrenia world shader channel (`_MysticEyesTexel.z`) & zero camera override**: added
    `combinedSchizo` on `HoverOutlineRenderFeature.SetMysticEyes` (routed through unused `_MysticEyesTexel.z`, zero-impact
    when `0`) so each proc layers full 3D Lines of Death simultaneously over escalating `50→99` nocturnal Schizophrenia
    grading, swirling mist, shattered spectacles corners, and chromatic tears without compounding double S-curve black crush,
    while `LocalIllusionState.SnapAtmosphere` snaps `MapSky` / `LocalIllusionOverlay` cleanly back to normal world vision on
    every gap and keeps `FollowCamera` angle, roll, and FOV untouched while locking focus on the hero and hiding HUD chrome
    (keeping `LocalIllusionOverlay` active) via `UnitViews.IUnitLoadoutView`.
- 2026-12-23 — Round 10 Tohno Mansion enemy-visible ally heartbeat fog echoes (`TohnoMansionEventState.cs`,
  `SimulationMatch.TohnoMansion.cs`, `TohnoMansionHeartbeatView.cs`, `MansionHeartbeatEcho.shader`,
  `HoverOutlineRenderFeature.cs`, `HoverOutlineRenderFeature.MysticEyes.cs`, `TohnoMansionEventView.cs`):
  - **Frozen snapshot echo without revealing live units**: rather than exposing `Simulation.IsVisibleTo` or `FogOfWarView`
    sight masks, `TohnoMansionEventState.HeartbeatPingSlots` periodically snapshots each alive hero on Tohno's team (Tohno himself and his allies) with
    `MansionHeartbeatPingSlot.Position`, `MansionHeartbeatPingSlot.Facing`, and `MansionHeartbeatPingSlot.PoseHint`
    (`2.60 s` echo, emitting `SimEventKind.MansionCue` with `TohnoMansionEventState.CueAllyHeartbeatPing`)
    so opponents only learn where the ally *was* while the real hero stays untargetable and hidden in Fog of War.
  - **Self-occluded X-ray silhouette + wall-safe procedural Mystic Eyes wave (`MansionHeartbeatEchoPass`)**: instead of drawing
    translucent `ZTest Always` hero meshes directly (which creates overlapping internal X-ray limbs) or sampling scene depth for
    the expanding Death-Line wave (which would leak hidden room geometry behind opaque FoW), `HoverOutlineRenderFeature` runs a
    dedicated pass at `AfterRenderingTransparents + 3` (zero cost when idle) with a cleared transient depth attachment: Pass 2
    draws the twin lub-dub Mystic Eyes crimson wavefronts and Voronoi Death-Line wake on a world-XZ procedural plane, Pass 0 writes
    only the ghost hero's own silhouette depth (preserving `_ALPHATEST_ON` cutouts), and Pass 1 shades the frontmost crimson silhouette
    and 3D Death Lines once per pixel cleanly through mansion walls, 2F floors, and opaque FoW.
- 2026-12-24 — Round 10 Tohno Mansion Event FFA rework (`Unit.cs`, `AbilityRoles.cs`, `Simulation.cs`,
  `SimulationCombat.cs`, `SimulationProjectile.cs`, `SimulationItems.Deployables.cs`, `RoundState.cs`,
  `TohnoMansionEventState.cs`, `SimulationMatch.cs`, `SimulationMatch.TohnoMansion.cs`, `HudChrome.cs`,
  `TohnoMansionEventView.cs`, `TohnoMansionHeartbeatView.cs`):
  - **Derived zero-byte FFA hostility over immutable `Unit.Team`**: because `Unit.Team` is immutable per match and
    validated on every snapshot (`SimulationState.cs`), FFA derives `Unit.InFreeForAll` live from
    `Simulation.IsFreeForAll` (`TohnoMansionEventState.Active`) via `Unit.ownerSim` rather than mutating team IDs.
    `Perception.SharesOwner`, `Perception.IsHostile`, `Perception.IsAlly`, `Simulation.AreHostile`,
    `Simulation.AreAllies`, and `Simulation.IsProjectileHostileTo` treat every hero/stand/summon/ward with a distinct
    `Perception.OwnerHeroId` as hostile (including parried projectiles and per-caster `Simulation.HasModifierTrueSightRevealFor`
    for `DustRevealModifier`), while keeping a hero's own Stand/summons allied and preserving `Unit.Team` for post-round
    returns and match scoring.
  - **Scoreless last-hero-standing FFA & post-battle Satsujinki roll**: Round 10 Mansion always triggers on Schizo
    route, bypasses normal team defeat timers, and runs until at most 1 round hero survives (guarding solo F10
    sandboxes with no rival heroes until all heroes die; neither Tohno's death nor Mystic Eyes exhaustion ends the
    FFA battle early). Once the battle concludes, `SimulationMatch.TohnoMansion.cs` rolls Tohno's accumulated
    Satsujinki chance (base `10%` + `3.5%`/round + `5%`/Tohno kill + deficit/Void/madness/eyes bonuses)
    and transitions into the finale movie (`RoundEndReason.MansionSurvived` vs `RoundEndReason.MansionDefeat`).
    `Simulation.EndRound` passes `mansionOutcome` to `IVoidTrialAbility.OnMansionEventEnded`
    (`TohnoEvolution.Satsujinki` vs `TohnoEvolution.PureNanaya`) while forcing `winner = -1` so neither team
    receives round score or lost-round white talents. Hallucination slots (`MaxIllusionSlots = 12`) and heartbeat
    slots (`MaxHeartbeatPingSlots = 12`) target every non-Tohno hero (excluding trigger/full-vision Tohno), and
    lighting a beacon (`TohnoMansionBeacon.RevealedTargetId`) grants `1300` vision/`10 s`, gradual `35%` HP heal/`7 s`
    (`MansionBeaconHealModifier`, cancelled on damage), and reveals the nearest alive rival hero.
- 2026-12-25 — Lancelot, stage 1 (`Loadouts.Lancelot`, `LancelotD`, `LancelotW`, `LancelotR`):
  - **One signature move per hero, not per caught skill**: both players can learn it, and a hero without a move of his own falls back to
    `LancelotThrust`, so new heroes never break the kit. The move is bound by its source hero in `lancelot_abilities.kv.txt`; Lancelot's code
    never references another hero's classes.
  - **Weapon life is a rule, not a counter**: every button works once and the weapon lives `7` s, so nobody sits on one weapon.
  - **Weapon in hand is the view's word**: every clip carries the pole and the sword on their own bones, `LancelotHands` shows the one of `LancelotD.Weapon` after sampling. A club is the very prop taken (`LancelotProp` in the weapon and throw state, `LancelotHeld` draws it through `MapPropViews.TryGetPropShape`), held and thrown at its size on the map: by the shaft if a hand can close around it, by the edge if not. A long one is lifted to lie on the ground instead of sinking into it. A trophy is a dark copy of the owner's own weapon at its size on the owner, never rescaled to fit Lancelot (the user's call): `LancelotTrophies` cuts that mesh out of the model the owner is drawn with, by a table of model names. Heroes without a row keep his black sword. **An enemy with bare hands** (Li Shuwen, Ricardo, Bruno, Rohan, Kira) is stolen as a shape: `LancelotDouble` turns him into a dark copy of that hero for each skill, R throws the copy itself; between skills the veins on both hands and the owner's portrait overhead (`OverheadEmoji`) show it. Shortcuts: status tints are not drawn on the copy; an enemy who sees him leave the fog in the middle of a skill sees Lancelot. **Sound and blow follow the thing in hand** (the user's call: sounds of the original heroes): `LancelotStyles` lists swings, the strong blow and hits by the owner's model name or by `MapPropKind`, and one of four blows (cut, pierce, crush, fist); `LancelotFx` takes the width of the blow from it and from the length of the thing. Reach never changes with the look. Shortcut: wood, rubber and plastic use the nearest dull sounds of the project. Shortcut: the look follows the owner's unit, so it changes if the owner swaps hero in the sandbox.
  - **Signature moves of the bare-handed five** (`LancelotBareHands.cs`, approved table of KIT v2): the owner's picture in black and red, own marks (`LancelotRiftModifier`, `LancelotTornPageModifier`, `LancelotBombModifier`), never the owner's stacks or modifiers. A drag has no dash: `LancelotWeaponAbility.IsRunning` keeps the weapon until its last blow, its stun is renewed blow by blow so that a broken grab lets go at once. Setting the bomb off is the second half of the same press, so a live bomb keeps Q (`LancelotTouch.BombOf`) even after the weapon is gone. What happens at the enemy (rips, blast, torn page) is drawn by `LancelotMarks`, not by his own layer: it must be seen while he is in the fog.
  - **Signature moves of the armed five** (`LancelotBlades.cs`, same table): moves in two presses share `LancelotTwoPress` (`LancelotTouch` too): while one waits, Q belongs to it, the second press costs no button and skips the `0.4` s pause. `LancelotRecast` adds the window, which stands still during the second cast, so a press in the last moment still counts. `LancelotSeries` runs several blows after one press and stops with a stun or a displacement. The leap of `LancelotWeb` does no damage: the web is centred on the touched enemy. The shadow of `LancelotShadow` is drawn by `LancelotShade` as a dark copy of Lancelot himself and is visible by its own place, not by his. The gleam of `LancelotPass` is seen by everybody: the enemy may use it to defend.
  - **Signature moves of the shooters** (`LancelotShots.cs`, same table): "the pull to himself" of `LancelotWire` pulls the enemy to him, as Hei's own recast does; the leash is taut, not a root, so the enemy keeps acting and may walk in. The harpoon rides on the enemy it is in while they are visible and stays where a shield stopped it; a parry takes the second press away. `LancelotRicochet` hits an enemy it already pierced only when its point is `150` u or more away from them: one aimed click is not a double hit, a point behind the enemy is. A projectile sent back by a parry belongs to whoever sent it, `LancelotR` too. The weapon is out of his hand while it flies (`LancelotLine`).
  - **D, W and bare Q reworked** (the user's notes: swapping a fresh weapon by D is pointless, catching with a full hand is a loss, bare Q looks weak). With a weapon in hand D is `LancelotHurl`: the cables throw a prop, the weapon stays. W hangs the catch on the back cables (`LancelotD.HasReserve`), its timer starts only in the hand. Bare Q works by the cables, so his hands and the cables are one creature. The red talent that promised a second weapon on the back needs another reward.
  - **E and R by the kind of the weapon** (user: «Принимаю новые идеи. Делай всё по красоте»; `LancelotMoves.cs`, `LancelotThrow.cs`): seven kinds decide the mechanic, one feature per owner sits on top, both named in `lancelot_abilities.kv.txt`, so no code asks who the owner is. Total damage of R stays the same for everybody. The second press of an E (`LancelotTwoPressMove`) is part of the first: it ignores the cooldown and costs no button. Features never carry the owner's own stacks. Street props differ too (`LancelotPropStats`): long ones reach further and swing slower, light ones are quick and have no E.
  - **G is a form with its own buttons** (approved by the user: «Утверждаю кнопки Безумия вместе с усиленной W»; `LancelotMadness.cs`, `LancelotMadnessButtons.cs`). The earlier G copied Valencina's rhythm and was withdrawn. Here hits lengthen the form and misses shorten it, the stats come whole at once, nothing is stacked per hit. Gate: the relic and a long cooldown, no once-per-round. The clock of the form stands still during the wind-up of `LancelotOverload`, so the last second is worth pressing. The form eats his own health (the user's word), a part of the maximum, so hits that keep it alive also cost life and the last blow is a way out; it never kills, as with Ikki. It is taken in portions (twice a second): a point every tick buried all the other damage numbers. A shield charm is not a stance: `LancelotBreak` does not break it. `LancelotCleave` remembers a skill by its owner and its number in the kit; combos are never remembered, or one stance would close an enemy's G for good.
  - **Notes after the first play** (the user's): he roars only on the hurl, the throw (R), the home run and the thunder, growls in the stance of W and shouts when he has caught something, a cry of pain comes no more often than `3.5` s, the swing is heard `0.1` s before the blow. The vault strikes at the head of the prop, not at his feet. The Shackle pulls again and again when he walks away instead of stretching the cables. The shot range of the stolen gun was drawn around him always; now only with the gun in hand. Marks on the ground use `SkillFxLayer.Elem.Order`, or a black crack covers its own red core at random.
  - **Shared Core for it**: `IKnownAttackDefense` asks a defender about the attacking skill, `Simulation.BreakDefense` ends any stance, the snapshot masks of abilities hold 64 (his kit passed 32); up to 32 abilities the bytes on the wire are the same.
  - **Model from FGO Arcade, not WC3** (user's choice): `Assets/Art/Heroes/lancelot/lancelot.fbx` keeps its file name and GUID. Look 3 (back cables, long plume; the user's call), limbs and chest 12-15% thicker, because the bare original read thin beside coated heroes; the base height stays (5% more was tried and taken back by the user once the shoulders were fixed). Shoulder plates follow a lowered arm by a third (the original's full follow sank them into the chest), hip plates are pushed out of the thighs, cables and plume are shortened. Helper bones and the plume are baked,
    the forward motion of attacks is removed (the game moves the unit), a hit lands at the speed peak of the weapon tip. Shortcut: toon ramps and the pole's normal map
    are not ported, `_s` maps became URP metallic and smoothness.
  - **Kit follows the Arcade clips** (the user's call): the club Q steps `120` u and reaches `260` u instead of striking `320` u on the spot; the vault is
    the somersault over the planted pole; the bare E ends on all fours on the enemy; a throw after both other buttons starts with two turns that take
    their `0.3 × STR` each out of the same total, so the enemy sees a finished circle coming. Turns and the step are counted per weapon in `LancelotD`:
    a cast cancelled by an item cannot give them twice. During D the back cables (`LancelotCables`) fetch the very prop from the map.
  - **Model conversion**: `Wc3HeroModelConverter` (WC3 hero MDX into FBX plus `.fbtmodel.json`) made his first model and stays for the next WC3 heroes.
  - **Self buffs are stats**: his future talents give STR, AGI or INT; percent damage only where it depends on the enemy.
  - **D swaps a club** (the user's call, replaces "the weapon stays"): the old prop flies, the next one comes with fresh buttons. A stolen weapon is never swapped away.
  - **Bare E is a takedown**: it always runs its whole length towards the cursor and takes the first enemy on the way (the user's word), drags and slams; a miss skids. The cables run under him like paws, no roar.
  - **Whatever he takes from the street is painted** (`LancelotPaint`, `LancelotProp.shader`): black with red veins in the space of the mesh, at its own size;
    props on the map keep their look. The veins are added after the map lighting, because the map puts emission out in the fog of war.
  - **T gives guns, the gatling burns them** (approved by the user): the choice is to play the buttons or to burn all of them at once. The stream is steered by the cursor, only Q of the automatic finds the nearest seen enemy by itself (the user's word); it does not lead a runner, so a sidestep at long range still works. The simulation fires from his middle, the view bends the first metres of a bullet to the muzzle.
    R of the automatic does not turn (the user's word: a fan that follows the cursor works badly): the press fixes the line, `Ability.CanSteerCast` is off when `turn_speed` is 0. Nine of twelve bullets pay in full, so stepping off the line in time saves a part.
    The guns are own models (`LancelotGunHold` puts both hands on them by arm IK). Their sounds are cut from real recordings (his own gatling, the revolver of Billy); the first, synthesised ones were rejected by the user.
  - **F hides, but never fades him** (the user's word: no see-through look at all): the passive shows as thin smoke only, the body is solid. While he is invisible nothing in his hand is drawn;
    the parting smoke is shown only to him, so that the double does not give itself away. The enemy never hears F, not even the double falling apart (the user's word). The double carries a copy of what he holds.
  - **Effects that live away from him have their own layer** (`LancelotLoadoutView.OpenFx`, the layer of `LancelotMarks`): his layer hides together with him, so bullets, blasts and the double's smoke were lost when he shot from the fog. Whoever draws there checks first that the place itself is seen. Things that go back to his hand are dropped while he is hidden, and weapons stuck in a victim who went out of sight stay where they were seen last.
  - **Talent tree** (approved by the user as a whole): the reds are two ways to play, with stolen weapons («Рыцарь-вор») or with bare hands («Чёрный зверь»). Neither touches G, because a red that
    strengthens the combo always beats the other one (the user's word). Every landed blow goes through `LancelotTalents.OnLanded`; the turns before a full-circle R count for the circle, but not as the throw.
    A mashed button must not waste the second stolen Q, so presses in the pause are dropped (`LancelotD.BlocksOrder`) instead of queued.
    The remembered weapon uses the game's own self-cast setting, not a hard Alt. The slot of D shows the picture of the stolen move when D is going to take it (`AbilityVisual.PreviewLancelotD`).
    «Чёрный зверь» resets twice per empty hands and hangs a catch on the cables even when the hands are empty (both the user's word): the catch must not end the bare fight by itself. The waiting weapon comes by its own clock, but never in the middle of a bare Q or E.
    «Швырнуть добычу» is one press: the cables find the beaten enemy, the cursor only says where to. Mastery survives death and ends with the round.
  - **Balance is measured, not guessed** (user: about the average damage). A script played Lancelot and the fifteen upstream heroes for `24` s against a standing dummy without talents, over hundreds of button orders. He was a little below the average with bare hands and street props, and his Overload took a quarter of a health bar for one press right after the form opened. So the bare slams, the props and R got stronger, and Overload, the third blow, E and R of Madness weaker. His short exchange stays below the average on purpose: he pays for it with the steal.
  - **Talent emblem is the user's own picture** (`TalentVisuals.LancelotLake.cs`, `RasterEmblemCompositor`; the drawn helmet was rejected): the Berserker on a black lake, his reflection is the Saber he was. Seven talents lie on the armour of each;
    choosing one red puts out the other knight. The sword is lit always, it belongs to both. No outlines and no lines over the art: a learned part lights up by itself, shoulders turn to gold.
- 2026-12-25 — Winter Fuyuki seasonal variant (`FuyukiMapTheme`, `FuyukiWinterTheme`, `FuyukiWinterMinimapBaker`,
  `MapSky.SetWinterMode`, `FbtMapCommon.hlsl`, `GameNet.Lobby.cs`, `MatchMenu.cs`, `HudMinimap.cs`):
  - **Zero-duplication runtime shader/material winterization over scene cloning**: instead of duplicating
    `Assets/Scenes/Fuyuki.unity`, 8 layer prefabs, and 747 materials (which would desync with `FuyukiMapOptimizer`,
    `FuyukiNavBaker`, and district builders and require scene reloads), `FuyukiWinterTheme` drives global
    `_FbtWinterAmount` across all 13 `Fbt/Map/*` shaders (early-outing at 0 for bit-identical Classic Fuyuki) and
    lazily swaps active Arena `Universal Render Pipeline/Lit` renderers to cached `HideFlags.HideAndDontSave`
    `Fbt/Map/FuyukiBuilding` clones classified by `_WinterSnowScale` (deep snow on turf/lawns/flowers, patchy
    wind-swept snow preserving combat contrast on walkways/stairs/bridges, sculpted rooftop snow on architecture,
    and zero snow on emissive bulbs/signs, skipping transparent queues). Toggling Classic ↔ Winter resets
    `MapWorld.ResetOccluderMaterialCache` and restores every original `sharedMaterials` array cleanly.
  - **Lobby-synced pure-visual variant (`LobbyStateBroadcast.MapTheme`)**: because Winter Fuyuki shares the exact
    `fuyuki.nav.bytes` navgrid and combat geometry, `FuyukiMapTheme` syncs via `LobbyCommandKind.SetMapTheme` and
    `LobbyStateBroadcast.MapTheme` (which already covers joins, reconnects, and mid-match spectators) with zero
    `Simulation.WriteState` snapshot bloat. `FuyukiWinterTheme.Sync` gates active winter visuals and gentle
    FoW-aware snowfall (`LenBlizzardSnow.shader`) strictly to `MapWorld.ArenaZone` so Mansion, Duel, UBW, AOTK,
    Void, and Len's Snowstorm remain unaffected, while `FuyukiWinterMinimapBaker` renders an exact orthographic
    `Assets/Fbt/View/Resources/Hud/minimap_arena_winter.png` (with orthographic depth support in `FuyukiRiver.shader`,
    keeping `RenderSettings.fog = true` at `fogDensity = 0` so the bake reuses compiled exponential fog variants,
    and temporarily muting scene point lights during the full-arena orthographic capture).
  - **3-draw-call batched Christmas & Japanese New Year (*Oshogatsu*) props (`FuyukiWinterFestiveProps`, `FuyukiFestiveGlow.shader`)**:
    procedural runtime decorations (6 illuminated Christmas trees with tinsel & wrapped gifts on fountains, church porch,
    and promenade planters; tufted pine & round-bulb garlands; exact-profile crimson arch & icicle-curtain illumination;
    Keyakizaka-style illuminated trees; Ryuudou/Emiya Kadomatsu, Shimenawa & chochin lanterns; snowmen; eaves icicles;
    and festive konbini windows in `FuyukiShopfront.shader`) merge into 3 static `HideFlags.HideAndDontSave` batches
    (1 `_VERTEX_PALETTE` `FuyukiBuilding.shader` opaque mesh with `_WinterSnowScale = 0` to keep festive colors crisp +
    1 `FuyukiFestiveGlow.shader` bulbs/stars/lanterns mesh + 1 additive halo mesh) plus 7 FoW/night-scaled point lights.
    Every ground prop sits on a verified `MapNavGrid.IsBlocked` spot with zero navgrid or scene changes.
- 2026-12-25 — Hero-agnostic model & victim-screen chromatic severing (`Modifier.TryGetChromaticDrain`, `Unit.TryGetScreenChromaticDrain`, `ChromaticSever.shader`, `FbtHeroLighting.hlsl`):
  - **Symmetric 10-band hue drain → monochrome gray → pitch-black void**:
    both the victim's model (`HeroLit.shader` / `HeroTranslucent.shader` via `MaterialPropertyBlock`) and the victim player's
    own camera (`HoverOutlineRenderFeature.SetChromaticSever` at `RenderPassEvent.AfterRenderingTransparents` + 4 via
    `ChromaticSever.shader`) share an O(1) 10-sector hue-band bitmask lookup paired with progressive `1/9` global
    desaturation — stripping colors symmetrically down to 100% monochrome gray at 9 cuts and pure pitch-black void
    (with optional post-death linger via `Modifier.SurvivesDeath` and smooth fade via `Modifier.ChromaticScreenWeight`) at 10.
    Preserved as reusable engine plumbing for future hero mechanics (Ryougi's prototype G combo was removed).
