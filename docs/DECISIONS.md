# Decisions

Why things are the way they are. One entry per decision: date — decision. Why.
(Rejected alternatives.) When a decision is replaced, edit its entry in place and keep
the old choice in the rejected list with the reason; do not append a contradicting
entry. Read before re-opening a settled question.

## Engine and tools

- 2026-11-08 — Unity 6.3 LTS, URP. A long project needs a stable editor and plugin
  support. (6.6 update release: shorter support.)
- 2026-11-08 — MCP for Unity (CoplayDev) for editor control; Unity CLI for editor and
  module installs. (Official Unity AI MCP: needs a subscription, status unclear.)
- 2026-11-08 — Multiplayer Play Mode 2.0.2 for local multi-client tests: a second player
  without a build. Editor-only, works with any netcode. (Builds: slow loop.)
- 2026-11-08 — Git + LFS for binaries.

## Agent workflow and knowledge

- 2026-11-08 — The agent makes design decisions and edits the roadmap itself; it asks only
  when unsure or when a choice is hard to undo. The user's call, to keep work moving.
  VFX design (step 5) still needs agreement.
- 2026-11-08 — Knowledge for future agent sessions lives in the repo, one place per fact:
  code and tests (behavior), docs/STATUS.md imported by CLAUDE.md (where we are),
  .claude/rules/ scoped by path (layer contracts and traps), docs/ARCHITECTURE.md (current
  systems), this file (why), git via a session-start hook (uncommitted work). /handoff
  refreshes them; `DocsFreshnessTests` fails when docs name code that no longer exists.
  Always-loaded text stays small. (Agent auto memory: outside the repo, unstructured.
  Vector DB / RAG memory: infrastructure and retrieval misses for a few dozen pages that
  grep handles. Chat transcripts: decisions mixed with discarded options.)

## Code structure

- 2026-11-08 — Simulation in pure C# (`Fbt.Core`) separate from Unity: cheap world
  resimulation for prediction, per-unit time scales, headless tests, deterministic
  replays. Cost: own collision and pathing, own netcode sync layer.
- 2026-11-08 — Code in `Assets/Fbt`, one folder per layer. `Fbt.Core` uses
  noEngineReferences so Unity itself rejects a UnityEngine reference. Namespaces match
  assembly names.
- 2026-11-08 — float and System.Numerics.Vector2 in Core, not fixed-point. The server is
  authoritative and clients do not run lockstep, so bit-exact math across machines is not
  needed; replays run on the same build. (Fixed-point: slow to write, awkward everywhere.)
- 2026-11-08 — Tick 60 Hz. Hero duels on skills with no creeps are closer to a fighting
  game than a MOBA: 60 Hz halves tick wait and interpolation delay, doubles timing
  resolution for parry and combo windows, halves the dash step. Cost: 2× snapshot traffic
  and CPU, still small for 2–6 heroes (resim ~0.04 ms). Durations stay in seconds, so
  source timings port unchanged; tests are written in seconds. (30 Hz like the source and
  LoL/Dota: fine for a MOBA, coarse for duels. If traffic grows: 30 Hz snapshots over a
  60 Hz sim.)
- 2026-11-08 — Durations are remaining values counted down by the unit's scaled dt, not
  absolute deadlines: the simplest form of the source's SimulationClock rule that a scale
  change must not make running timers jump.
- 2026-11-08 — Core distances in game units, 100 = 1 m: close to the source's scale, so
  ported numbers stay readable; View converts.
- 2026-11-08 — Ability numbers are plain properties for now; the JSON loader comes with
  the first ported hero (step 6), when the real data shape is known.

## Networking

- 2026-11-08 — FishNet in host mode: the game is for friends, no dedicated servers.
  Pinned to git tag 4.7.3 (4.7.4 does not compile from git: the Yak transport ships with
  Pro-only code cut halfway).
- 2026-11-08 — Own prediction and reconciliation in Core over FishNet broadcasts. State
  lives in Core, so prediction is pure C# and tested headless with simulated latency.
  (FishNet prediction attributes: keep state in NetworkBehaviours and transforms and
  replay per object, which breaks the Core boundary and coupled mechanics. Photon Quantum,
  Netcode for Entities: rewrite onto their ECS.)
- 2026-11-08 — Full world snapshot every tick on the reliable channel: ~100 bytes per unit,
  simplest correct option. Planned before internet play: unreliable latest-wins snapshots
  and redundant inputs.
- 2026-11-08 — The client predicts the whole world in its mirror; the own unit is drawn
  from it with smoothed corrections, other units by adaptive interpolation of server
  snapshots (delay = measured arrival jitter + 1 tick). This matches another FishNet game
  the user liked (own predicted, others adaptively interpolated; seen from FishNet type
  names in its build, no code taken). (Fixed 100 ms interpolation: smooth but too late for
  a reaction game. Drawing others from the predicted mirror: exact until a remote order
  changes, then a dash at 200 ms ping jumps several meters. Lag compensation: unfair to
  the target for dashes; reconsider, capped at ~100 ms, if aiming at moving targets misses.)

## Content pipeline

- 2026-11-08 — Own particle runtime that loads Dota .vpcf and WC3 MDX instead of
  rebuilding 653 effects by hand in Shuriken or VFX Graph. Direction only: the design is to
  be agreed with the user before step 5.
- 2026-11-08 — Hero models: the addon's own FBX are copied into `Assets/Art` next to their
  .vmdl, .vmat and .png; `VmdlModelImporter` reads the .vmdl at import (clip frame ranges,
  bodygroups, material → texture) through `VmdlModel` and `Kv3`. One source of truth for
  clips, no hand-entered ranges per hero. Scale 1 game unit = 1 cm, same as `WorldScale`.
  (Source2Viewer → glTF: the models are custom FBX, not Dota's; the .vmdl already holds
  everything needed.)
- 2026-11-08 — Legacy `Animation` component for hero clips: crossfade and per-state speed
  with no controller assets, sim drives position so no root motion is needed. (Mecanim
  controller per hero: assets to maintain for nothing yet. Playables: own mixer code.
  Switch if blending layers or retargeting are ever needed.)
- 2026-11-08 — The vmdl's ModelModifier_ScaleAndMirror is applied: heroes come out
  2.2–2.4 m, the size Dota showed them at, consistent with ranges and speeds in game
  units. (Raw FBX size: Ikki 1.9 m, Nanaya 3 m, mismatched with each other.)
- 2026-11-08 — Camera follows the own unit at the scene's fixed angle (`FollowCamera`).
  A duel never leaves the own hero, so free edge-pan adds nothing. (Dota free camera.)
- 2026-11-08 — URP Lit opaque with the vmat's base color texture for now; the "trans"
  material group (invisibility) and Dota's hero shader look come with VFX/status effects.
  F_ALPHA_TEST in the addon's vmats is ignored: the user set it by mistake, no model
  relies on a cutout.
