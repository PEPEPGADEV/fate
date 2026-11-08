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

- 2026-11-08 — Hero and ability numbers are the addon's npc KV files copied unchanged
  (Resources/npc, parsed by `Kv1` into `HeroData`): a KV change in the addon is a file
  copy here. (Hand-written JSON: a second source of truth to keep in sync.)
- 2026-11-08 — Ability effects and cast clips come from cast events in the state
  (`Unit.LastCastTick`, `Unit.LastExecuteTick`), not from network messages: the view shows
  each tick once, so predicted casts of the own unit show at once and re-simulation does
  not repeat them. An event of the same ability that moves by less than its cast plus cooldown
  (`Ability.MinRecastTicks`) is the same cast on a shifted client timeline (connection start,
  jitter) and is not shown again. A cast the server rejects still shows (rare: needs a stun landing inside
  the prediction window). Effects stay view-only.
- 2026-11-08 — Hero clip switches blend over the outgoing clip's vmdl fade_out_time, as
  Source sequence transitions do (assumed from Source 1's transitioner; not measured in
  Dota). (Fixed 0.15 s / 0.05 s blends: ignored the per-clip times the vmdl sets.)
- 2026-11-08 — Units have a facing that turns at Dota's turn rate (0.6 rad per 0.03 s, taken as
  Juggernaut's default: ikki.kv sets none; not checked against Dota's npc_heroes) toward the move direction; no-target abilities strike along
  it, as the Lua does. (Aiming at the cursor: not how the addon plays.)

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

- 2026-11-08 — Own particle runtime that loads Dota .vpcf (and later WC3 MDX) instead of
  rebuilding effects by hand. Agreed with the user. Facts behind it: scripts use 494 of
  653 .vpcf, 174 operator classes, top 40 cover 87% of uses; median max particles 32,
  p90 400. (Shuriken / VFX Graph: cannot express ~170 operator semantics.)
- 2026-11-08 — Particles simulate on the CPU in C#, one class per Source 2 operator, data
  in per-field arrays; Burst for hot operators if profiling asks. Rendering is on the GPU
  as usual. (GPU simulation: wins only at 100k+ particles; parent/child spawning, ordered
  trails, bone-bound control points and per-effect operator stacks are hard there.)
- 2026-11-08 — Operator behaviour and defaults come from Source2Viewer's open-source
  particle code (ValveResourceFormat, MIT), then by-eye comparison with Dota Workshop
  Tools. Ghidra on particles.dll only for one operator that visibly differs with no open
  source. (Reversing the whole DLL: slow, no symbols, legally greyer.)
- 2026-11-08 — Target is "visually close to Dota", not frame-exact; our randomness is ours.
- 2026-11-08 — Particle textures (227 of 232 are Dota's own) are extracted at import from
  the user's Dota install with Source2Viewer CLI. Valve assets: fine for a private game
  with friends, the project must not be published with them. (Hand-made replacements:
  far slower.) The 40 Dota stock effects the scripts use (teleport, range finders) are
  replaced by simple ones when their mechanics are ported.
- 2026-11-08 — Effects are view-only and never networked; how gameplay events spawn them
  under prediction is decided with the first hero (step 6).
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
- 2026-11-08 — Spritecard rendering is VRF's pipeline, not a reduction: Fbt.Vfx fills VRF's
  instance records and uniforms, the `Fbt/ParticleSpritecard` shader ports its vertex and
  fragment stages, and `VfxRenderFeature` draws after the transparents in VRF's order (Unity
  sorting each draw by distance would reorder systems inside an effect). (Unity particle
  system or meshes built on the CPU: every port detail would be redone by hand.)
- 2026-11-08 — Particles are lit by VRF's light without a map (ambient 1, no sun), so
  m_flDiffuseAmount and m_flSelfIllumAmount act as plain factors. Unity's scene lights would
  brighten them past what Dota shows (1 + sun). Revisit if effects must darken in shade.
- 2026-11-08 — m_bShouldSort = false draws a system's particles unsorted (newest first for
  sprites, buffer order for trails). VRF ignores the field; Source 2 does not, and 48
  effects set it.
- 2026-11-08 — Textures are imported sRGB once; layers VRF reads as stored (the modulate-2x
  base, refraction maps) are re-encoded to gamma in the shader instead of a second import.
  Filtering then happens in linear space: a slight difference at texel edges only.
- 2026-11-08 — Override materials of model renderers that the addon does not have (Dota
  stock: ancientapparition_armor, ember_spirit_remnant_2...) draw as one ghost stand-in:
  a rim-lit translucent silhouette in the particle colour (Fbt/ParticleModel,
  _MODE_GHOST). Chosen by the user. The addon's own override .vmat are ported per shader
  (hero.vfx alpha-test dissolve, global_lit_simple translucent). (The model's own
  materials tinted and faded: reads as a see-through hero, not an effect.)
- 2026-11-08 — A model renderer without an override material draws the model's own textures
  faded by the particle alpha (Fbt/ParticleModel textured mode, depth pre-pass so a faded
  model hides its own inside). Chosen by the user: Dota's hero shader fades afterimages
  (ikki_shura_afterimage). (VRF: the own opaque materials ignore the particle alpha.)
- 2026-11-08 — Model renderers draw pooled scene objects posed by sampling legacy clips,
  as VRF draws model scene nodes; m_MaterialVars go to each copy's property block (VRF
  skips them: its materials are shared). The Len clone's dissolve needs them. (Instanced
  mesh draws: skinning by hand for a few dozen models at most.)
- 2026-11-08 — A control point moved from outside between steps counts as changed at the
  start of the next step, after the age advances, as Dota moves attached points at frame
  start. Afterimages (ikki_shura_afterimage, 7 effects) emit only while change age < 0.01 s.
  (VRF stamps the age before the step: change age is one frame, 0.017 s at 60 fps, and these
  effects never emit.)
- 2026-11-08 — The model bound to a control point and its live object are separate
  (`ControlPoint.Model`, `ControlPoint.ModelObject`), as in VRF: a prefab alone draws the
  model; only a scene instance gives the caster's playing clip and scale.
