---
paths:
  - "Assets/Fbt/Tests/**"
---

# Test rules

- EditMode tests in assembly `Fbt.Core.Tests`, run through the Unity MCP. Stop Play Mode
  first.
- Write time in seconds with `TestTime.Ticks` and `TestTime.PerTick`, never literal tick
  counts, so a tick-rate change does not break tests.
- A cast completes on the first tick at or past its cast time, but `TestTime.Ticks` rounds
  (0.24 s is 14.4 ticks: Ticks gives 14, the cast lands on 15). For a "just before / at"
  check, step to the ceiling of the cast time in ticks.
- Network behavior is tested headless: the Link helper in SyncTests runs a client and a
  server with a fixed delay. Use it for any prediction or snapshot change.
- `DocsFreshnessTests` checks backticked identifiers and paths in CLAUDE.md, docs/ and
  .claude/rules/. After a rename, fix the doc. If a backticked word is not code, remove
  the backticks or add it to the test's ignore list.
