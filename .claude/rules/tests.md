---
paths:
  - "Assets/Fbt/Tests/**"
---

# Test rules

- EditMode tests in assembly `Fbt.Core.Tests`, run through the Unity MCP. Stop Play Mode
  first.
- Write time in seconds with `TestTime.Ticks` and `TestTime.PerTick`, never literal tick
  counts, so a tick-rate change does not break tests.
- Network behavior is tested headless: the Link helper in SyncTests runs a client and a
  server with a fixed delay. Use it for any prediction or snapshot change.
- `DocsFreshnessTests` checks backticked identifiers and paths in CLAUDE.md, docs/ and
  .claude/rules/. After a rename, fix the doc. If a backticked word is not code, remove
  the backticks or add it to the test's ignore list.
