# Test rules
Scope: `Assets/Fbt/Tests`

<!-- Created by ChatGPT/Codex. -->
- Particle emitters floor floating accumulation; an integer duration/rate product can
  emit one fewer particle. Bound that count and verify the emission window.

- EditMode tests in assembly `Fbt.Core.Tests`, run through the Unity MCP. Stop Play Mode
  first.
- Write time in seconds with `TestTime.Ticks` and `TestTime.PerTick`, never literal tick
  counts, so a tick-rate change does not break tests.
- A cast completes on the first tick at or past its cast time, but `TestTime.Ticks` rounds
  (0.24 s is 14.4 ticks: Ticks gives 14, the cast lands on 15). For a "just before / at"
  check, step to the ceiling of the cast time in ticks.
- Network behavior is tested headless: the Link helper in SyncTests runs a client and a
  server with a fixed delay. Use it for any prediction or snapshot change.
- `DocsFreshnessTests` checks backticked identifiers and paths in AGENTS.md, docs/ and
  .agents/rules/. After a rename, fix the doc. If a backticked word is not code, remove
  the backticks or add it to the test's ignore list.

<!-- Created by ChatGPT/Codex. -->
- Snapshot directions are normalized on read; angled circle facing may change by an
  ULP. Compare motion with tolerance and hero-specific serialized state exactly.
<!-- Created by ChatGPT/Codex. -->
- Legacy BakeMesh includes skeleton scale even with useScale=false; compare its output
  through renderer position/rotation without multiplying that scale a second time.
