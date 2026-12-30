# Decisions

Why things are the way they are. Record only non-obvious **systemic** architectural and design
choices (why X over Y), in the matching topic section (capped at `120 KB` by `DocsFreshnessTests`) —
per-hero/per-skill implementation logs, balance tweaks, and bugfix audits belong in git history and
`PatchNotesPanel.cs` (archived logs: `docs/archive/DECISIONS_2026_12_LOG.md`,
`docs/archive/DECISIONS_2026_12_HEROES_LOG.md`). Search by section heading or keyword rather than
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

- 2026-11-08 (updated 2026-12-26) — The agent makes design decisions and edits the roadmap
  itself, asking only when unsure or when a choice is hard to undo (for full-kit VFX style
  alignment, see `.agents/skills/hero-vfx/SKILL.md`).
- 2026-11-08 (updated 2026-12-26) — Knowledge for future agent sessions lives in
  the repo, one place per fact: code and EditMode tests (`Fbt.Core.Tests`,
  `Fbt.View.Tests`), `docs/STATUS.md` (read at coding task start; byte-capped at
  6500 B, never `@`-inlined in `AGENTS.md`), `.agents/rules` (`trigger: model_decision`
  layer rules, byte-capped at 8000 B each), `.agents/skills` (on-demand workflows incl.
  `codex-and-patchnotes`, `hero-vfx`, `wc3-port-audit`, `handoff`),
  `docs/ARCHITECTURE.md` (high-level subsystem map byte-capped at 36 KB),
  `docs/API_INDEX.md` (searched by layer section; regenerated via `ApiIndexGenerator`),
  `docs/VFX_RUNTIME.md`, and this file (systemic architectural/design decisions only,
  byte-capped at 120 KB; legacy ability notes and per-hero/session logs live under
  `docs/archive/`, skipped by `DocsFreshnessTests`). `/handoff` refreshes them;
  `DocsFreshnessTests` verifies backticked identifiers/paths, `docs/API_INDEX.md` freshness,
  byte budgets, emergency `.cs` line safety brake, shared-`Fbt.Core` hero isolation, and
  shared-View/HUD hero-reference ratchets
  (`DocsFreshnessTests.ViewSharedFiles_DoNotAddSpecificHeroReferences`).
  Doc sync scales with task size: small fixes/balance update `PatchNotesPanel.cs` and
  Codex/tooltips; architectural/feature work updates the full set.
  (Rejected: `@[docs/STATUS.md]` inside `AGENTS.md` — Antigravity's 24 KB per-rule cap
  truncated rules; line-count caps on Markdown rules/status — provoked 450–774 char
  single-line walls; logging per-hero/balance/bugfix changelogs in `docs/DECISIONS.md` —
  bloated it to 550 KB and again to 288 KB; maintaining a separate live `ABILITIES.md`
  duplicating KV + `AbilityVisual` — went stale on 6/16 heroes while breaking renames;
  duplicating `AGENTS.md` policies in every layer rule file; agent auto-memory or raw chat history.)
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
- 2026-12-18 — Valencina stage 1: shared combat hooks in Core (`CombatHooks.cs`, `SimulationHits.cs`, `SimulationClashes.cs`, `StatusEffects.cs`, `SimulationCombat.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `SimulationState.cs`, `CombatHooksTests.cs`, `StatusEffectsTests.cs`):
  - Burn and Tremor are shared: `BurnModifier` replaces Lei Heng's Burn (same `ModifierTypes` index), `TremorModifier` moves out of Vespa's files, both applied through `StatusEffects.ApplyBurn` / `StatusEffects.AddTremor`; `LeiHengD` / `VespaD` keep thin wrappers. A hero-named modifier in shared code would break hero isolation once a third hero uses it.
  - Split Tremor Burst (`TremorBurstPart`): part `i` of `n` removes `ceil(stacks / parts left)` stacks, the last part the rest; listeners scale per-burst payloads by `TremorBurstPart.Share` (Scorch damage) and add once-per-burst extras only on `TremorBurstPart.IsFinal` (+1 Burn), so a double/triple Burst never deals more Scorch than one whole Burst. Default = whole burst, so Vespa and Lei Heng are unchanged.
  - Cast identity `CastRef` (unit, ability slot, cast-start tick from `Unit.LastCastTick`): every dash, projectile and hit of one cast shares it, recasts included; stored on `DashState.Cast` / `Projectile.Cast` and snapshotted. Listeners dedupe by it ("one enemy cast, one outcome"); the engine does not dedupe for them.
  - `IClashOutcomeListener`: both sides get `ClashInfo` (Won/Tied/Lost, opponent, its ability and cast, `ClashInfo.ViaDefense`). Attack-vs-attack outcomes are queued and delivered after the whole clash pass in `SimulationClashes.cs` (a listener may start or end attacks); attack-vs-defense outcomes go out at once from `Simulation.ResolveDefense`, dash and projectile hits (block/parry = defender won, pierce = attacker won). The internal defense resolver now also names the pierced defense. Runs on the mirror too, so listeners must be deterministic.
  - `IUnbreakableAttack`: a lost or tied clash does not cancel the dash; a loss sets `DashState.ClashDamageScale` (ability applies it to its own hits; the engine never does, so other heroes' damage paths stay untouched). A block or parry neither stops nor reflects it, but that defender is not hit. Each opposing attack is resolved once per dash (clashed clock ids in snapshot), otherwise overlapping bodies would clash every tick.
  - `IIncomingHitInterceptor` (evasion/graze/counter): asked in `Simulation.ApplyDamage` after `Ability.TryInterceptDamage`, only for `DamageSourceKind.Ability` (never DoT, items, procs) and never for Masters; `IncomingHit` carries source, ability, LVL (the dash/projectile LVL for moving hits), cast and whether the hit is the unit-targeted cast. `shortcut:` "targeted" = latest cast's unit target and not a dash/projectile hit.
  - `IKillListener`: called once after the kill for enemy heroes, crediting the attacking hero (also for its summons), with the victim's last damage ability code. IDashTargetFilter (retired 2026-12-21 with Valencina's T): a dash skipped units the ability rejected. Rejected: a serialized "hit only unit id" in `DashParams` (Valencina's prey can change mid-dash; the mark is already modifier state).
- 2026-12-20 — Delayed skill hits carry their real ability, LVL and cast (review findings before Valencina's G; `SimulationHits.cs`, `HitAttributionTests.cs`):
  - A strike landing after its cast or dash (Li Shuwen R, Lei Heng E and R, Ikki T, the end strike of Ikki W...) had no ability behind it and reached `IIncomingHitInterceptor` as LVL 0, so Valencina evaded LVL 2-3 skills for 1 eye. Now `Simulation.Acting` names the ability around every hook that may strike later, even when the attacker has already started another skill.
  - `Ability.HitLevel` is the LVL of an ability's own strikes where it differs from the button's (Lei Heng E by slash, R in the leap, the counter slashes of his D). `Ability.LastCastTick` keeps the cast of a late strike for 10 s, on the authority only: nothing else reads it.
  - An unknown LVL is `IncomingHit.UnknownLevel`, and Valencina treats it as unreadable. Rejected: remembering the LVL of the last defense check, since some strikes (Ikki T, Zenitsu's finisher) never ask for defense.
  - A stun closes the open chains of Q, W and F with their rhythm (Q had no rule; it follows W and F). R keeps its exception: the series waits out the stun.
  - Only an evasion or graze (`IIncomingHitInterceptor`) stops a launch after the hit in `Simulation.CanDisplaceAfterHit`; other counters behave as before her branch. Zenitsu's R puts no mark on a hero who read it, and a counter stance that stuns him out of the R no longer throws an exception there (an old bug, seen first in these tests).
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
- 2026-12-30 — Effective-team possession & forked local illusion sandbox (`DelusionIllusionWorld.cs`, `Prediction.cs`, `Modifier.cs`, `Unit.cs`, `AbilityRoles.cs`, `SimulationOrders.cs`, `SimulationCombat.cs`, `SimulationDash.cs`, `SimulationProjectile.cs`, `GameNet.cs`):
  - Keep the possessed victim's `Unit.Team` unchanged and express combat-team redirection via hero-agnostic `Modifier.PossessorHeroId` / `Modifier.OutgoingHostileTeam` (`Unit.PossessedByHeroId`, `Unit.PossessedAttackTeam`, `Unit.EffectiveAttackTeam`, `Modifier.BlocksItemUse`): during possession the victim fights on the possessor's team for both outgoing and incoming combat (the possessor's allies cannot hit or target them; the victim's own teammates CAN fight back with attacks, skills, dashes, projectiles, and items while `Unit.Team` stays unchanged so round scoring and allied HP bar color stay intact, and the possessed victim never hits self, own stand/Master, or the possessor's allies). (Rejected: swapping `Unit.Team`, which would break round team scoring and flip their overhead bar red for teammates.)
  - Run the victim's seamless hallucination in a client-local forked authoritative `DelusionIllusionWorld` (`Simulation(isAuthority: true)` seeded via `Simulation.WriteState`/`Simulation.ReadState`, mirroring other living heroes' free movement from `ClientPrediction.AuthoritativeWorld` while sending `Order.None` heartbeats to the server) instead of View-only input spoofing. Because the fork runs the real `Fbt.Core` simulation at 60 Hz, every hero's abilities, dashes, projectiles, cooldowns, and damage feel 100% genuine with zero per-hero fake logic, and shattering simply drops the fork back onto `ClientPrediction.AuthoritativeWorld`.

## Heroes, masters & match systems

- 2026-11-08 — Hybrid hero rule: mechanics from Dota addon, staging from
  WC3 map (cast times, pauses, pose run-out, shake). Applied to `IkkiQ`
  (0.14 s pause) and `IkkiW` (0.12 s pause); stuns halved to `0.625 s`
  (`IkkiQ`) and `0.5 s` (`IkkiW`) from `1.25 s` / `1 s` (2026-11-30).
  (All Dota: cut poses; all WC3: loses preferred mechanics.)
- 2026-12-01 — Split `Modifier.DefenseLevelBonus` (`Unit.DefenseLevelBonus`,
  `Simulation.BoostDefenseLevel`) from `Modifier.CombatLevelBonus` so `MangModifier` raises
  attacking ability LVLs only (`DefenseLevelBonus => 0`) while `ShinModifier.ShieldLevelBonus`
  (`+1` on `VespaW`/`VespaEStinger`) and `IlyasvielBlessingModifier` boost shield/defense levels.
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
- 2026-12-25 — Event Briefing Skip Voting (`EventBriefingState`, `Simulation.VoteSkipEventBriefing`, `MatchActionKind.VoteSkipEventBriefing`, `EventBriefingPanel`):
  - **Briefing-only strict-majority (`> 50%`) vote converting in-place to a normal Fuyuki round**: confining skip voting to the authoritative start-of-event `EventBriefingState` pause (where `EventBriefingState.RequiredMask`, disconnect auto-unblock, and same-tick paused snapshot caching already exist) avoids messy mid-event rollbacks of Pig Merchant bets, deaths, or cooldowns. Each connected human player may switch freely between Ready (`EventBriefingState.AcknowledgedMask`) and Skip (`EventBriefingState.SkipVoteMask`) until either `EventBriefingState.HasSkipMajority` (immediate conversion to a normal Fuyuki round with base spawns, capture zone, Buy Phase, and Black Market without re-granting round gold) or `EventBriefingState.AllDecided` without skip majority (event starts).
  - **Immediate Satsujinki chance roll on skipped Round 10 Mansion + `20%` base chance without kill bonus**: removing the per-kill Mansion Satsujinki bonus (`TohnoShikiD.BaseMansionChancePercent` raised from `10%` to `20%`) ensures skipping Round 10 Mansion never penalizes a 3rd-route Tohno; on skip, `Simulation.RollTohnoMansionSatsujinkiOutcome` evaluates the same deterministic chance immediately and passes `immediateAwakening: true` to `IVoidTrialAbility.OnMansionEventEnded` so Satsujinki awakens on Fuyuki Round 10 instead of deferring to Round 11.
- 2026-12-25 — Hassan of the Cursed Arm (`Loadouts.Hassan`, `HassanD`, `HassanE`, `HassanF`, `HassanR`, `HassanPoisonModifier`):
  - **Hero-agnostic `Modifier.PoisonedHealthAmount` / `Modifier.AbsorbIncomingHeal` & `Unit.MaxHostileUnitTargetRange` over separate BPM resource or binary True-Sight immunity**: painting remaining live HP violet directly on `GradientBar` (`Unit.PoisonedHealth`, cleansed 1:1 by incoming heals before restoring missing HP and detonated 100% as internal Pure damage on `HassanR` / `HassanCombo` heart crush) gives both players instant visual clarity without duplicating `VespaBleedModifier` cast-punish triggers or proccing `ReactionCharmModifier` on poke. Capping hostile unit-targeted skill/item lock range via `Unit.MaxHostileUnitTargetRange` (`500` u while cloaked) prevents a single `100`-gold `ItemId.WardSentry` on a capture circle from deleting Hassan's passive without making him untargetable at close range.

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
- 2026-11-08 (updated 2026-12-26) — Port particle operator classes strictly on demand for the ability being
  ported, never by overall coverage count; align with the user upfront on style/palette/candidates before
  rebuilding a hero kit (`.agents/skills/hero-vfx/SKILL.md`), choosing freely between `VfxPlayer`,
  `SkillFxLayer` + `BladePathSet`, Unity ParticleSystem, and custom shaders (`primal_beast_2022_prestige_cone`
  uses the ghost stand-in).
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
- 2026-12-25 — Hero-agnostic model & victim-screen chromatic severing (`Modifier.TryGetChromaticDrain`, `Unit.TryGetScreenChromaticDrain`, `ChromaticSever.shader`, `FbtHeroLighting.hlsl`):
  - **Symmetric 10-band hue drain → monochrome gray → pitch-black void**:
    both the victim's model (`HeroLit.shader` / `HeroTranslucent.shader` via `MaterialPropertyBlock`) and the victim player's
    own camera (`HoverOutlineRenderFeature.SetChromaticSever` at `RenderPassEvent.AfterRenderingTransparents` + 4 via
    `ChromaticSever.shader`) share an O(1) 10-sector hue-band bitmask lookup paired with progressive `1/9` global
    desaturation — stripping colors symmetrically down to 100% monochrome gray at 9 cuts and pure pitch-black void
    (with optional post-death linger via `Modifier.SurvivesDeath` and smooth fade via `Modifier.ChromaticScreenWeight`) at 10.
    Preserved as reusable engine plumbing for future hero mechanics (Ryougi's prototype G combo was removed).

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
