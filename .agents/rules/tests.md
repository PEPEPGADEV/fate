---
trigger: glob
globs: "**/Assets/Fbt/Tests/**"
---
# Test rules

- Scope — critical logic only:
  - Write new tests only for critical invariants: snapshot serialization/round-trips (`Simulation.WriteState`/`Simulation.ReadState`),
    client prediction/reconciliation (`SyncTests`), core combat/tick-order/clash/status/knockback rules,
    `MapNavGrid`/FoW geometry, and complex multi-phase `Fbt.Core` state machines prone to silent regressions.
  - Do NOT write new View/HUD/VFX/animation/audio presentation tests or tests for trivial parameter tweaks unless asked.
- Two EditMode assemblies, run via Unity MCP (stop Play Mode first):
  - `Fbt.Core.Tests` (`Assets/Fbt/Tests/Core`): pure `Fbt.Core`, `Fbt.Vfx`, `.kv.txt`/`.vpcf.txt` data, and `fuyuki.nav`.
  - `Fbt.View.Tests` (`Assets/Fbt/Tests/View`): `Fbt.View`, `Fbt.Tools`, HUD, FBX/shaders, and `DocsFreshnessTests`.
  Never use `AppDomain` string reflection to reach `Fbt.View` or `Fbt.Tools` from `Fbt.Core.Tests`; place
  any cross-layer tests in `Fbt.View.Tests` with direct compile-checked type references.
- Targeted test execution:
  - During iterative edits: batch C# edits before `refresh_unity`, then run only directly affected fixtures via
    `run_tests` (`group_names=["<Fixture>"]`) + `get_test_job` (`wait_timeout=30`, `include_failed_tests=true`).
    Skip test runs when touching only View/VFX/HUD presentation with no affected tests.
  - At task completion / `/handoff`: run affected critical fixtures and `DocsFreshnessTests`. Run full
    `Fbt.Core.Tests` only when shared `Fbt.Core`/snapshot/netcode plumbing changed; do not run full `Fbt.View.Tests` unless asked.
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
- `DocsFreshnessTests` checks backticked identifiers, filenames, and paths in `AGENTS.md`, `README.md`,
  `docs/`, and `.agents/`, `docs/API_INDEX.md` freshness, expanded rule/`docs/STATUS.md` size caps, `.cs` line caps,
  and shared-`Fbt.Core` hero isolation. Bare `*.cs` filenames resolve only under `Assets/` (never backtick bare
  filenames from `Tools/Launcher/` or shader keywords). Fix stale docs/code or run `Fbt/Docs/Regenerate API Index`, never weaken the test.
- Snapshot directions are normalized on read; angled circle facing may change by an
  ULP. Compare motion with tolerance and hero-specific serialized state exactly.
- Legacy BakeMesh includes skeleton scale even with useScale=false; compare its output
  through renderer position/rotation without multiplying that scale a second time.
