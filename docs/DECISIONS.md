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
- 2026-12-20 — True Tohno form (`TohnoEvolution.TrueTohno`, `TohnoShikiD`, `TohnoDeferredDamageModifier`, `TrueTohnoCombo`,
  `Ability.IsComboFor`, `TrueTohnoGComboView`, `TrueTohnoGComboCam`):
  - **Context-aware `Ability.IsComboFor(Unit)` for form-remapped G → F Mystic Eyes**: in `TohnoEvolution.TrueTohno`,
    `TohnoShikiD.OverrideSlotForm` remaps F (`SatsujinkiF`) → `TohnoShikiCombo` and G (`TohnoShikiCombo`) → `TrueTohnoCombo`
    while keeping `HeroPanel` slot layout bound to base slot `Ability.IsCombo`. Overriding `Ability.IsComboFor(Unit)` on
    `TohnoShikiCombo` (returning `false` in `TohnoEvolution.TrueTohno`) keeps shared `SimulationOrders.cs`,
    `SimulationCombat.cs`, `SimulationItems.cs`, and `DuelTopBar` hero-agnostic so Mystic Eyes on F is usable during Duel,
    refreshable by non-combo resets, interruptible like a regular F skill, and never falsely combo-anchored, while
    `TrueTohnoCombo` holds full G-combo rules. (Rejected: duplicating `TohnoShikiCombo` into a second ability class — would
    split permanent vision cap state.)
  - **Pending-settle + gradual-drain `TohnoDeferredDamageModifier`**: True Tohno's Q/W/E/R deal normal damage and store
    30% of dealt damage into `TohnoDeferredDamageModifier` (registered append-only in `ModifierTypes`, using `Remaining = 9999f`
    with `InfiniteDuration == false` so `Simulation` steps it every tick). When triggered by `TohnoShikiR` or any skill under
    Mystic Eyes, each hit consumes `max(dealt * 0.60, peak * 0.08)` from `TohnoDeferredDamageModifier.StoredDamage` via
    `Simulation.ApplyStoredDamage` (pre-mitigated, no double scaling/recursion) while freshly generated wounds from the
    triggering hit wait `0.28` s in `TohnoDeferredDamageModifier.PendingDamage` before promoting to
    `TohnoDeferredDamageModifier.StoredDamage`, preventing multi-hit flurries (`TohnoShikiW`/`TohnoShikiR`) from
    self-bouncing `0 → +x → 0` on the same cast; `TohnoDeferredDamageModifier.TotalDeferredDamage` feeds both overhead
    badges (`ЛИНИИ`/`КАЗНЬ`) and `TrueTohnoCombo`'s `< 35%` effective-HP execute check (`Health - TotalDeferredDamage < 0.35 * MaxHealth`).
    (Rejected: dumping 100% deferred damage on a single R slash — felt like instant burst rather than Death-Line unraveling.)
  - **1-to-1 WC3 YY_GYC (`TrueTohnoCombo`, `TrueTohnoGComboView`, `TrueTohnoGComboCam`)**: deterministic piecewise
    sampling of `sequence_39` → `spell_two_alternate` with exact `0.42`/`0.58`/`1.04` s freeze holds and bind-pose reset
    (`TohnoComboCloneRig` + `Bodygroups.Init`) on clip switches prevents unkeyed neck/head bone drift; neutral
    `UnitViews.HideCinematicMeshFor` hides any victim hero/master mesh per frame without hero checks or stuck-invisible
    leaks. Authentic `fbt.w3x`/`jo_fbt` MDX assets are used 1-to-1: `orgia mode6.mdx`, `slash_ref2_e.mdx` (`1.05`,
    `BASE_ANG + 90°`), `slash_ref4_e.mdx` (`1.05`, `BASE_ANG + 90°`), `re1.mdx` (`1.25`), `starcyclenoneshockwave.mdx`
    (`0.35`), authentic `27208` B `deathanimve.mdx` (`2.75` + immediate `VfxPlayer.Effect.Stop()` for Death shatter sequence + `pieces.png`),
    and `kuriyamaq.mdx` (`1.75`). `TrueTohnoCombo.RushDistWc3 = 198f` over `0.12` s matches WC3
    `YDWETimerPatternRushSlide(150, 0.10, 0.03)` (`90 + 63 + 36 + 9`), and `TrueTohnoGComboCam` uses WC3 4:3 Hor+
    vertical FoV so Shiki, the knocked-down victim (Stand frame 0 pitched `-82°`), and overhead knife glint stay
    cleanly framed on 16:9 screens. (Only camera shortcut: Cut 3's singular `0° → 90°` WC3 hFoV starts at `44° → 72°`.)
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
  `MeshBisector.cs`, `LenSnowArenaView.cs`, `LenSnowTransitionFx.cs`, `PrecacheWarmupTests.cs`):
  drive time-sliced CPU precaching (`.vpcf`/`.mdx` effects, `VfxModelTable`, procedural hero/arena
  assets, summon prefabs, and sliced `AudioClip.LoadAudioData` batches) during Main Menu, Lobby,
  Draft (`GameNet.LobbySlots`), and Round 1 Buy Phase instead of blocking `UnitViews.Create` on
  frame 1; compile D3D12 PSOs for every precached procedural (`ParticleSpritecard.shader`,
  `Wc3Mdx.shader`, `ParticleProjected.shader`) and custom hero mesh material via tiny degenerate
  0-area draws inside `VfxRenderFeature`'s real URP `RenderGraph` pass (`activeColorTexture` +
  `activeDepthTexture`, exact HDR/MSAA/depth format) budgeted at 6/frame in Lobby/Draft/BuyPhase
  and 2/frame in combat. (Rejected: `Shader.WarmupAllShaders` multi-second startup stalls and
  offscreen dummy RTs whose format/MSAA mismatch still forces D3D12 PSO recompilation on first cast.)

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
