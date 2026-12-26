---
trigger: model_decision
description: EditMode test rules — invariant-only scope, hard bans on KV/presentation/sprawl tests, SimTest and TestTime helpers, DocsFreshnessTests, and batchmode execution. Apply when creating, editing, or running tests.
---
# Test rules

- Scope & anti-bloat policy (strict): write new tests ONLY for critical invariants (snapshot round-trips,
  prediction/reconciliation, core combat/clash/tick-order/status/knockback rules, `MapNavGrid`/FoW geometry,
  and complex Core state machines that could deadlock or desync), reusing `SimTest` (`SimTest.Snapshot`,
  `SimTest.Restore`, `SimTest.RoundTrip`, `SimTest.StepSeconds`, `SimTest.AbilityIndex`) instead of copy-pasting helpers.
  - **Hard bans**:
    - Never assert hardcoded balance numbers from `.kv.txt` (read thresholds from KV/ability fields or assert relative invariants like "buff increases stat / debuff reduces stat") — balance patches must never break tests.
    - Never create per-hero sprawl files (`*TalentTests`, `*WhiteTalentTests`, `*BalanceTests`, `*ReworkTests`, `*ComboTests`, `*Q/W/E/R/T/FTests`), one-off `*AuditFixTests`, per-item micro-test files, or per-skill `.vpcf` particle tests. Keep at most **one** `<Hero>Tests.cs` per hero; roster-wide spawn/cast/snapshot/reset parity belongs in `HeroSnapshotSyncTests`.
    - Never add View/HUD/FBX/VFX/animation `*PresentationTests` — the user verifies visuals and feel in Play Mode. Keep `Fbt.View.Tests` strictly to `DocsFreshnessTests` and `LayerAuditFixTests` (net/FoW/event-filter regressions).
    - When reworking a mechanic, delete obsolete tests instead of stacking new `*ReworkTests` beside them.
  - Run affected fixtures via `run_tests` (`group_names=["<Fixture>"]`) + `DocsFreshnessTests`; run full `Fbt.Core.Tests`
    on shared Core/netcode plumbing changes AND before publishing a release.
- Two EditMode assemblies, run via Unity MCP (stop Play Mode first):
  - `Fbt.Core.Tests` (`Assets/Fbt/Tests/Core`): pure `Fbt.Core`, `Fbt.Vfx` runtime, `.kv.txt` data, and `fuyuki.nav`.
  - `Fbt.View.Tests` (`Assets/Fbt/Tests/View`): `DocsFreshnessTests` and `LayerAuditFixTests` (`GameNet`/FoW/`PredictedEventFilter`).
  Never use `AppDomain` string reflection to reach `Fbt.View` or `Fbt.Tools` from `Fbt.Core.Tests`; place
  any cross-layer tests in `Fbt.View.Tests` with direct compile-checked type references.
- Batchmode tests (when Unity Editor is closed; paths from `AGENTS.local.md`):
  `& '<Unity.exe>' -batchmode -projectPath <repo> -runTests -testPlatform EditMode -testResults TestResults\editmode.xml -logFile Logs\tests.log`
- Cache shared disk/editor assets (`.vpcf.txt` trees, `.kv.txt`, `fuyuki.nav`, FBX prefabs, `VfxModelTable`)
  in `[OneTimeSetUp]` rather than re-reading or instantiating inside every `[TestCase]`.
- Particle emitters floor floating accumulation; an integer duration/rate product can
  emit one fewer particle. Bound that count and verify the emission window.
- Write time in seconds with `TestTime.Ticks` and `TestTime.PerTick`, never literal tick
  counts, so a tick-rate change does not break tests.
- A cast completes on the first tick at or past its cast time, but `TestTime.Ticks` rounds
  (0.24 s is 14.4 ticks: Ticks gives 14, the cast lands on 15). For a "just before / at"
  check, step to the ceiling of the cast time in ticks.
- Network behavior is tested headless: the Link helper in `SyncTests` runs a client and a
  server with a fixed delay. Use it for any prediction or snapshot change.
- `DocsFreshnessTests` checks backticked identifiers, filenames, and paths in live docs (`AGENTS.md`, `README.md`,
  `docs/` excluding `docs/archive/`, and `.agents/`), `docs/API_INDEX.md` freshness, expanded rule/`docs/STATUS.md`/
  `docs/ARCHITECTURE.md` byte caps, the `2400`-line emergency `.cs` safety brake, and shared-`Fbt.Core`/shared-View
  hero isolation. Bare `*.cs` filenames resolve only under `Assets/` (never backtick bare filenames from
  `Tools/Launcher/` or shader keywords). Fix stale docs/code or run `Fbt/Docs/Regenerate API Index`, never weaken the test.
- Snapshot directions are normalized on read; angled circle facing may change by an
  ULP. Compare motion with tolerance and hero-specific serialized state exactly.
- Legacy BakeMesh includes skeleton scale even with useScale=false; compare its output
  through renderer position/rotation without multiplying that scale a second time.
