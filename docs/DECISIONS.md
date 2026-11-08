# Decisions

Newest at the bottom. Format: date — decision. Why. (Alternatives rejected.)

- 2026-11-08 — Unity 6.3 LTS, URP. Long project needs a stable editor and plugin
  support. (6.6 update release: shorter support.)
- 2026-11-08 — FishNet in host mode. Game is for friends; no dedicated servers.
- 2026-11-08 — Simulation in pure C# (`Fbt.Core`) separate from Unity, so logic
  is testable headless and replays are deterministic.
- 2026-11-08 — Own particle runtime that loads Dota `.vpcf` and WC3 MDX instead
  of rebuilding 653 effects by hand in Shuriken/VFX Graph. Direction only:
  the design is to be agreed with the user before step 5.
- 2026-11-08 — MCP for Unity (CoplayDev) for editor control; Unity CLI for
  editor/module installs. (Official Unity AI MCP: needs subscription, status unclear.)
- 2026-11-08 — Git + LFS for binaries; project knowledge in `docs/`, not agent memory.
- 2026-11-08 — The agent makes design decisions and edits the roadmap without asking;
  it asks only when unsure or when a choice is hard to undo. The user's call, to keep
  work moving. VFX design (step 5) is the exception that still needs agreement.
- 2026-11-08 — Code lives in `Assets/Fbt/<Layer>`. `Fbt.Core` uses `noEngineReferences`
  so Unity itself rejects a `UnityEngine` reference. Namespaces match assembly names.
- 2026-11-08 — Tick 30 Hz, matching the source server tick (`1/30`), so ported
  timings map one to one. (60 Hz: twice the cost, no source data needs it.)
- 2026-11-08 — `float` and `System.Numerics.Vector2` in Core, not fixed-point. The
  server is authoritative and clients do not run lockstep, so bit-exact math across
  machines is not needed; replays run on the same build. (Fixed-point: slow to write,
  awkward for every formula.)
- 2026-11-08 — Durations are "remaining" values counted down by the unit's scaled dt,
  not absolute deadlines. It is the simplest form of the source's SimulationClock
  rule that a scale change must not make running timers jump.
- 2026-11-08 — Ability numbers are plain properties for now; the JSON loader comes
  with the first ported hero (step 6), when the real data shape is known.
- 2026-11-08 — FishNet is installed in step 3, not now. Until then `Fbt.Net` references
  only Core. (Installing it now: unused dependency, longer compiles.)
