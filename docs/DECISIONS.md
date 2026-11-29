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

<!-- Created by ChatGPT/Codex: persistent attribution preference. -->
- 2026-11-10 — The user requested a ChatGPT/Codex attribution comment at the start
  of new source files and new independent code blocks. Saved in the global Codex
  AGENTS.md as well; existing code is not relabelled as our creation.

- 2026-11-08 — The agent makes design decisions and edits the roadmap itself; it asks only
  when unsure or when a choice is hard to undo. The user's call, to keep work moving.
  VFX design (step 5) still needs agreement.
- 2026-11-08 — Knowledge for future agent sessions lives in the repo, one place per fact:
  code and tests (behavior), docs/STATUS.md imported by AGENTS.md (where we are),
  .agents/rules/ scoped by path (layer contracts and traps), docs/ARCHITECTURE.md (current
  systems), this file (why), git via a session-start hook (uncommitted work). /handoff
  refreshes them; `DocsFreshnessTests` fails when docs name code that no longer exists.
  Always-loaded text stays small. (Agent auto memory: outside the repo, unstructured.
  Vector DB / RAG memory: infrastructure and retrieval misses for a few dozen pages that
  grep handles. Chat transcripts: decisions mixed with discarded options.)

## Code structure

<!-- Created by ChatGPT/Codex. -->
- 2026-11-11 — Play the Dota addon's original Ikki clips from the drawn units. Reuse
  the existing visual events and keep F-F's successful contacts in its snapshot state
  to play the original victim sounds even if a render frame misses the end of the dash.
  Preserve the sample pitch and volume at normal speed (under slow-motion time scales,
  `ViewClock.ApplyBulletTimeAudio` applies a `[0.82..1.0]` bullet-time pitch floor and
  logarithmic `AudioLowPassFilter`; see 2026-11-29). Adapt Dota's 3D attenuation to the arena's Unity
  scale and camera height. D's proc audio follows the same visibility check as its burst.

<!-- Created by ChatGPT/Codex. -->
- 2026-11-11 — F-F follows current Dota Lua/KV, including its 5-second cooldown and
  forward reach 120 (the addon's prose is older). F alone unlocks it in bare sandboxes;
  match mode (`RoundState.Enabled`) enforces Hero Relic gating (`ItemId.IkkiRelic`, added
  2026-11-28). Append the hidden ability without changing
  input indexes. Separate windup/strike dash clocks: only the strike can be slowed by D,
  which releases its factor from the rope once the dash ends.
  Share direct-only targeting with book W and serialize F-F's own two-order soft buffer.
  Preserve the single animation across stages and the miss's short frozen pose during stun.
  Use current vpcf66 text where compiled addon particles are stale; keep their data intact
  and preserve imported GUIDs. Full imports also prefer canonical vpcf66 text. Port only
  the two active missing initializer classes; disabled functions do not need a port.
  Base F's effects remain the user's, while F-F's imported glow uses the original core texture.

<!-- Created by ChatGPT/Codex. -->
- 2026-11-10 — T uses the current Dota Lua's explicit stage timings and KV numbers;
  the addon's prose has older damage/cooldown values. Keep preparation, post-cast
  sequence and delayed second hits separate: only the first two cancel on stun/death.
  Register casts before notifying T, preserve ordinary instant-cast completion, and
  snapshot a local two-order queue for T's soft lock. Keep existing indexes; append T.
  Particle assets/operators already support T. Import its original glow/ray textures
  from the engine's core VPK. Rejected: runtime aliases to Dota glow/ray textures;
  the originals existed outside the Dota package, so aliases were unnecessary.

<!-- Created by ChatGPT/Codex. -->
- 2026-11-10 — D follows the Dota passive and, at the user's request, its two particles.
  Each moving attack owns a small clock; D's temporary factor stays separate from other
  multipliers, so expiry cannot overwrite them. Avoid scaling the whole enemy: its
  unrelated casts, cooldowns and movement must continue normally. Keep old ability indexes,
  append D and expose Q/W/E/R/D/F. Passive cast orders are rejected before book-W cancellation.
  Existing imported effects/textures are reused; add only their two missing VRF operators.

<!-- Created by ChatGPT/Codex: Ikki book scope and simulation choices. -->
- 2026-11-10 — Ikki R follows the Dota addon for both mechanics and staging, explicitly
  requested by the user; Warcraft was not consulted for this ability. Keep existing
  Q/W/E/F indexes, append R and its hidden dashes, expose Q/W/E/R/F through the slot map.
  Reuse the dash runtime with no-hit, facing and speed-ramp parameters. Integrate W's
  linear ramp over each tick so clock-scale changes do not change the acceleration curve.
- 2026-11-10 — Book particles will be made by the user in Unity, like F's particles.
  Imported only the Dota icons and connected existing animation clips. Unit-target
  quick-casts pick from drawn transforms and send the id, not a fresh server-side
  nearest-unit search, so book E keeps the player's selected target under latency.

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
  it, as the Lua does. (Aiming at the cursor: not how the addon plays.) A cast freezes the
  facing at its start, as WC3 does (SetUnitFacing to itself). (Dota: Stop() keeps an
  unfinished move turn going through the cast, an engine side effect the addon works around
  for book W; a Q pressed mid-turn struck where Ikki ended up.)

- 2026-11-08 — Dashes follow Lua's CombatColliderManager tick: all dashes move, then
  dash-dash clashes by LVL, then each dash's unit hits and end. Clashes and hits are decided
  on swept segments, so a 42-unit step at 2551 u/s never skips a contact. Every unit has the
  Dota hero hull (24); the line search counts the target's hull (assumed of Dota's
  FindUnitsInLine). (Testing each unit's end position as it steps: order-dependent, misses
  head-on dashes.)
- 2026-11-08 — A knockback does not end the target's dash, as in Lua (modifier_scaled_knockback
  leaves DashManager alone); W's hit ends the target's dash through its stun. (Knockback
  replacing the dash: an assumption from before the dash port.)

- 2026-11-08 — Heroes take mechanics from the Dota addon and staging from the WC3 map:
  cast times, pauses, animation rates and how long a pose runs, camera shake (the user's
  call: the Dota mechanics are better, the original's staging was lost to Dota's limits).
  First applied to Ikki: Q pause 0.14 s and W pause 0.12 s, action clips play on until the
  next order, camera shakes. (All Dota: poses cut early by CustomModel overrides. All WC3:
  loses the mechanics the user prefers.)
- 2026-11-08 — Ikki W always ends in a strike when the dash completed or hit, as in WC3, but
  shaped like our Q (sector, frontal defense) with W's damage and stun, as the user asked.
  (WC3's circle 325 around a point ahead: the user prefers the Q sector.)
- 2026-11-08 — Camera shake follows Blizzard.j CameraSetEQNoiseForPlayer: offset up to
  2 × magnitude game units, sampled at 60 Hz on `ViewClock.GlobalTimeScale` (originally every
  render frame on `Time.time`; updated 2026-11-29 so 240 FPS and `IkkiCombo` time-slow stay
  consistent), own player only (`FollowCamera.Shake`).
  Taken from memory of Blizzard.j, which the map file does not contain; the user checks the feel.
- 2026-11-08 — Projectiles are ported only as far as Ikki E's marker needs: straight flight,
  a slow after a distance, end by distance or lifetime, death with the source. Hits, defenses,
  parries and projectile/dash clashes come with the first projectile that hits (E's marker
  has target_type NONE and no collider). (Full ProjectileManagerEx now: untestable code
  nobody uses yet.)
- 2026-11-08 — A recast is a second ability in the loadout that the first one's slot casts
  through `Ability.ActiveForm` (Lua Spellbook swap of ikki_e for ikki_e_e). The state stays
  plain (cooldowns per ability) and orders stay slot indexes. (Swapping the ability object in
  the slot: snapshots would need to carry the swap.)
- 2026-11-08 — Ikki E staging from WC3: E turns Ikki to the cursor at once; E2 strikes at
  0.28 and pauses 0.12 (Dota: 0.32 and 0.2); its shake 8.5 for 0.4 s. The strike centre is
  WC3's 85 ahead, since Core has no sword attachment (Lua's centre); Dota's radius 240,
  damage and no push are kept as mechanics, as is the landing on the marker facing its
  flight (WC3 lands 175 behind the ghost keeping Ikki's facing). WC3's ghost clone and
  afterimages are VFX design, left for the user.
- 2026-11-09 — Ikki F (Combat Boost) mechanics from Dota: +30 agility, absolute speed 650
  (WC3: 950), LVL +1 on Q/W/E2 (capped at 5), attack-move blink 500 every 8 s (WC3: 600),
  reset by a Q hit (both), no end-of-buff penalty (WC3: a 0.5 s pause and a cripple when it
  ends). Staging from WC3: stance 1.5 s (Dota 2), camera noise 30 for 0.7 s, boosted Q strike
  0.24 / pause 0.12 / rate 1.5, W dash-end pause 0.06 / rate 2, E2 strike 0.18 / pause 0.12 /
  rate 1.75 (Dota: E2 0.22, pauses 0.1, rates 2). F's visuals now use the native WC3 `.mdx` port
  and pooled 0.20 s walk afterimages (see the 2026-11-29 WC3 `.mdx` decision below; generic
  `AbilityVisual.BoostEffect` and `AbilityVisual.BlinkEffect` hooks remain available for other boosts).
  Attack-move is its own order kind (`OrderKind.AttackMove`, A + left click), a plain move
  while nothing consumes it. F-F swaps into F while boosted (see its own decision). Stats from buffs come from
  modifiers (`Modifier.AgilityBonus`, `Modifier.MoveSpeedAbsolute`); a boosted cast time comes
  from `Ability.CastTimeFor`. (Changing the ability's numbers while the buff lasts: needs
  undoing on every way the buff ends, and the mirror would disagree.)
- 2026-11-09 — The HUD is split by job: `GameHud` (document, top row), `MatchMenu` (lobby and
  menu), `HeroPanel` (own hero, slots built from `Loadouts.Slots` and `AbilityVisual`),
  `UnitBars` (health over units, needed to read a duel). Preview speed moved to
  `GameNet.PreviewSpeed`, beside the tick rate it changes. A recast names the slot it is cast
  through (`Ability.CastFrom`) so `Simulation.ActiveForm` tells the HUD what a key casts now.
  (The first HUD: one class for all of it, Ikki hardcoded in code, uxml and uss, the recast
  condition copied from Core, numbers copied into tooltip text.)
- 2026-11-08 — Invisible enemies are simply not drawn; allies (and Ikki himself) see him as
  usual. No true sight. (Dota's translucent ally view: needs a fade on the model shader.)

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
  and redundant inputs. (Superseded 2026-11-09, below.)
- 2026-11-09 — Snapshots and inputs on the unreliable channel. A lost reliable packet held
  every later one until it was resent (a freeze of a round trip or more); with full-state
  snapshots nothing needs a resend, the next one replaces it. Inputs resend the newest unacked
  frames (up to 1/8 s) in every packet. Snapshots are cut into MTU-sized chunks, since FishNet
  sends any larger unreliable message reliably and a snapshot is ~310 bytes per hero (4 heroes
  are over Tugboat's 1282). The assembler keeps 4 unfinished ticks so reordering does not lose
  them. (Deltas against acked snapshots: smaller, but need per-client baselines; the size is
  fine for 2–6 heroes, ~0.6 MB/s host upload at 6. FishNet's own split: reliable, the freeze again.)
- 2026-11-09 — Snapshots at 30 Hz over the 60 Hz simulation (`SnapshotChunks.TicksPerSnapshot`),
  the user's call after weighing a 30 Hz simulation: half the traffic (~0.3 MB/s host upload at
  6 heroes) while inputs, timings, dash steps and lag compensation stay at 60 Hz. Cost: others
  are drawn one more tick back (min delay one snapshot interval, ~43 ms on a clean link) and
  acks come every other tick. (30 Hz simulation: coarser WC3 timings and parry windows, +8 ms
  input wait, twice the dash step.)
- 2026-11-08 — The client predicts the whole world in its mirror; the own unit is drawn
  from it with smoothed corrections, other units by adaptive interpolation of server
  snapshots (delay = measured arrival jitter + 1 tick). This matches another FishNet game
  the user liked (own predicted, others adaptively interpolated; seen from FishNet type
  names in its build, no code taken). (Fixed 100 ms interpolation: smooth but too late for
  a reaction game. Drawing others from the predicted mirror: exact until a remote order
  changes, then a dash at 200 ms ping jumps several meters. Lag compensation: unfair to
  the target for dashes; reconsider, capped at ~100 ms, if aiming at moving targets misses.)
- 2026-11-09 — Other units are drawn wholly from the server state at their interpolated tick
  (`RemoteInterpolation.World`), not only their position: events, clips, facing, invisibility
  and projectiles had come from the predicted mirror, a round trip plus the interpolation
  delay ahead, so a watcher saw W's end slash spawn mid-dash and E's marker ahead of Ikki.
  The predicted mirror still simulates them for the own unit's interactions. (Spawning effects
  at the event's simulated position: right place, still early against the drawn model.)
- 2026-11-09 — The server input queue drains a standing backlog: one extra frame per half
  second while it never ran below 2. One-in, one-out kept a lag burst's backlog (up to
  `ServerInputQueue.MaxQueued`, ~117 ms) as input delay for the rest of the match. Two frames
  in one server tick against two on the client cost at most a one-tick own correction.
- 2026-11-09 — Lag compensation, at the user's request (roadmap item: aimed hits missed moving
  targets). Each input frame carries the tick the client drew others at; the attacker's hit
  tests (strike sectors, E2 circle, dash hits) see targets there, up to 0.2 s back
  (`Simulation.MaxRewindTicks`; the earlier note said ~100 ms, but at a 100 ms round trip the
  view lag is already ~150 ms with interpolation). The cost lands on the target: it can be hit
  up to 0.2 s after stepping out on its own screen. Defenses are not rewound, so a stance raised
  late still blocks. Network snapshots omit the 112 B/unit position history (`includeHistory: false`);
  `ClientPrediction` hydrates the mirror's history from `RemoteInterpolation` so predicted hits stay
  matched without bloating packets. `ServerInputQueue` enforces monotonic `InputFrame.ViewTick` bounds so a
  client cannot oscillate `Unit.ViewLag` backward, and unaimed area ticks (Zenitsu G random lightning,
  T charge pulses, T break distance) use live positions.
- 2026-11-27 — Compact full-state snapshots and netcode hardening (Option A1): serialize unit
  events, cooldowns and polymorphic `Ability` state behind presence bitmasks, write an explicit
  `DashState.Waypoints` bool flag, omit `u.history` on network snapshots (bringing 6 idle Zenitsus
  from ~4 KB / 4 chunks down into 1 Tugboat MTU chunk), raise `InputPacket.MaxFrames` to 15
  (250 ms) with zero-stream `BinaryPrimitives` encoding, cap `ClientPrediction.MaxPending` and
  `ServerInputQueue.MaxBuffer` to 60 ticks, prevent `ServerInputQueue.DrainWindow` from collapsing casts with
  following moves, pass raw snapshot bytes into `RemoteInterpolation.Record` without re-serializing,
  snap remote teleports/blinks instead of gliding, isolate solo training permanently once a remote
  peer joins, and move hero-specific serialization/locks/height/displacement onto polymorphic
  `Ability` hooks (`Simulation.UnitHeight`, `Unit.IsDirectOnly`, `Unit.IsComboProtected`), and
  add a bounded `Simulation.Events` ring buffer (`SimEvent`, 0.5 s retention, monotonic `SimEvent.Id`)
  so 30 Hz snapshots and packet-loss bursts never drop adjacent instant casts, parries or blinks on
  remote clients (needed for rapid-cancel heroes like Nanaya).
  (Delta compression against per-client baselines: deferred until 8–10+ hero matches exceed 1 MTU.)

## Content pipeline

- 2026-11-08 — Own particle runtime that loads Dota .vpcf (and later WC3 MDX) instead of
  rebuilding effects by hand. Agreed with the user. Facts behind it: scripts use 494 of
  653 .vpcf, 174 operator classes, top 40 cover 87% of uses; median max particles 32,
  p90 400. (Shuriken / VFX Graph: cannot express ~170 operator semantics.)
- 2026-11-08 — Particle classes are ported by need: an ability's port brings the classes its
  own effects use, nothing else (the user's rule). (By the overall coverage count: work on
  effects no ported ability shows.)
- 2026-11-09 — Each ability's Dota effects are ported only when the user says so; they may
  make that ability's particles in Unity themselves (the user's rule). Ikki E's ghost keeps
  its stand-in material for the Dota smoke override (`primal_beast_2022_prestige_cone`).
  (Porting every effect by default: the user decides per ability.)
- 2026-11-09 — Model attachments are baked by the importer as empty child transforms of their
  bones (`VmdlModelImporter`), checked on Ikki: attach_sword1 lands 3 cm from the blade tip.
  Effects then read them from any posed instance. (Computing them at runtime from the vmdl:
  the view would need the vmdl and bone math per frame.)
- 2026-11-09 — C_OP_SetControlPointsToModelParticles places attachment points in the step, as
  Source does, not while drawing as VRF does. The model renderer's pose for the particle is
  sampled on a hidden copy of the model. (Placing them in the drawer: ikki_e_main's sword trail
  pre-simulated at the spawn point, so its rope ran from the ground through the blade tip;
  the user caught it against the particle editor.)
- 2026-11-09 — The projectile effect gets CP0 only at its spawn; afterwards ikki_e_main binds
  CP0 to its ghost's sword (C_OP_SetControlPointsToModelParticles) and Lua's per-tick CP0 is
  assumed to lose to that binding in Dota (the user checks the trail). (Setting CP0 every frame:
  the trail would draw at the marker instead of the sword.)
- 2026-11-08 — Particles simulate on the CPU in C#, one class per Source 2 operator, data
  in per-field arrays; Burst for hot operators if profiling asks. Rendering is on the GPU
  as usual. (GPU simulation: wins only at 100k+ particles; parent/child spawning, ordered
  trails, bone-bound control points and per-effect operator stacks are hard there.)
- 2026-11-29 — Keep our own C# particle runtime and optimize it in place (shared streaming
  buffers, persistent zero-alloc worker pool in `VfxPlayer.Workers.cs` with per-worker fill
  workspaces for `ParticleSystem.Step` and Fill, `ParticleSystem.Reset` pooling with
  multi-instance `VfxPlayer.Precache` warmup for burst effects like Zenitsu G lightning,
  invisible/zero-radius ribbon segment culling and sibling `RenderRopes.TryShareGeometry`
  deduplication, frustum culling, cached static property blocks plus partial dynamic updates via
  `SpriteCard.DynamicUniforms` / `SpriteCard.UpdateDynamicUniforms`, conditional RenderGraph
  depth/opaque texture bindings in `VfxRenderFeature`, and batching commutative
  `SpriteCard.CanBatch` (ADD/LIGHTEN) draws after non-commutative ALPHA/MOD2X draws so
  interleaved multi-instance effects like Zenitsu G lightning merge) rather
  than wrapping ValveResourceFormat's renderer DLL. (Rejected: .NET Parallel.For on Mono —
  allocated Task state and suffered 1–2 ms ThreadPool wakeup stalls; per-node EffectFill
  pool — ballooned across 745 shifting nodes during 35-strike Zenitsu G; cross-effect ALPHA
  batching or baking overbright into vertex color — breaks `m_flDepthSortBias` / back-to-front
  layering and gamma-2.2 shading.) VRF's renderer targets OpenGL/Silk.NET
  on its own scene graph and has the same single-threaded CPU simulation model, so bridging
  it into Unity URP would cost more and still need our parallel/pooling/batching work.
  Clamp sprite-sheet mip LOD to 2 in `Fbt/ParticleSpritecard` to match Source 2's 1–3 mip
  levels on sprite sheets and prevent high-mip bleed on tiled ropes.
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
- 2026-11-28 — Free camera is the default (`GameSettings.CameraLock` off by default,
  originally locked on 2026-11-08 when there was only a bare arena): Fuyuki has cliffs,
  chokepoints, and distant Secret Shop / Capture Zone angles that benefit from free panning
  with Space (`ActionBinding.CameraCenter`) or Y (`ActionBinding.CameraToggle`) to lock.
  Active unlocked gameplay confines the cursor (`CursorLockMode.Confined`, released on focus
  loss or blocking UI), widens the edge pan zone (`GameSettings.DefaultEdgePanWidth`, 20 px),
  allows edge panning across HUD edges when no widget has pointer capture, and runs a one-time
  `GameSettings.KeyCameraMobaV1` (Fbt.Camera.MobaDefaultsV1) migration off the old
  locked-camera `PlayerPrefs` default.
  (Locked camera default: hid Fuyuki exploration and broke free-camera expectations.)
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
- 2026-11-09 — Local Host VFX inspection slows Unity time and FishNet's tick frequency
  together through the existing HUD. Simulation steps and per-unit clocks stay unchanged,
  so Ikki E keeps its original trajectory and particle parameters. Restricted to one
  connection because FishNet does not synchronize runtime tick-rate changes; normal speed
  is restored when another player joins, the host stops, or the HUD is disabled.
<!-- Created by ChatGPT/Codex: expand the existing preview controls into the requested local test panel. -->
- 2026-11-10 — Local testing adds enemy hero creation and control selection in F10 or
  by left-clicking a visible hero. Reuse the existing player ownership, HUD, camera and
  ability keys. Keep simulation teams
  unchanged when selecting an enemy, so offensive/defensive interactions stay real.
  Clear pending inputs on both sides with an input-sequence cutoff when switching;
  already-running skills continue. Training is limited to the local host alone and
  restores its home hero when another connection joins. The interpolation clock now
  uses scaled Unity time, matching the slowed simulation and effects.
<!-- Created by ChatGPT/Codex. -->
- 2026-11-11 — Add Zenitsu with Q only. First Q captures aim, as WC3's Q does at the
  start of its staged action. Retain Dota's up-to-three-second releaseable charge and
  dash behavior in place of WC3's preset charge branches, swaps, and camera shake.
  Existing cast time, facing and dash speed carry the charge through snapshots.
  Use the original Dota samples and existing charge and lightning assets.
  shortcut: those assets use unsupported noise emission, speed remapping, vector
  oscillation, deferred lights and end-cap lerp. Port the operators if visual review needs them.
  Lobby hero selection is a reliable pick after authentication, shared by Host and Join.
  F10 picks an opposing hero independently.
<!-- Created by ChatGPT/Codex. -->
- 2026-11-11 — Add Zenitsu D using Dota's 0.4-second reserve refill and passive
  dash finisher. WC3's D instead channels a repeating mana drain with a breath pulse,
  so use the Dota spell7 and attach_breath staging to match the short refill.
  The current free-for-all gives one active use per spawned hero. Store marks on the
  source, where the dash and finisher own their lifetime. Q uses existing cast
  remaining time to carry the spent reserve through prediction. Use already imported
  breath and burst particles with the addon's original sound samples.
<!-- Created by ChatGPT/Codex. -->
- 2026-11-11 — Add Zenitsu W from the current Dota KV and Lua. WC3 uses separate
  mana-gated W sequences, including the first branch's animation index 10 at 2×.
  Keep Dota's shared charge and dash poses because the route scales continuously
  with the reserve and elapsed charge. Use Dota's hold-to-aim timing and its
  original target point for the route. Predict and draw from the same route calculation.
  Check clashes on the actual segments through a turn. The Unity view already draws
  the position, pose and particles on the same timeline, so end the emission on that
  timeline and let the trail die naturally.
<!-- Created by ChatGPT/Codex. -->
- 2026-11-11 — Add Zenitsu E using current Dota mechanics: partial-charge multi-hit,
  full-charge first-target drag, paired lift and pure landing damage before D bursts.
  Reuse the charged-dash lifecycle and append the ability to preserve Q/W/D indexes.
  WC3 E/E2 switches between fixed mana-gated sequences (indexes 10, 8 and 13) with
  repeated scripted strikes. Keep Dota's paired timing and the existing model's
  imported 1 clip at 0.7× because that staging fits continuous charge and a single
  landing hit; do not add WC3's extra hits or engine pause helpers. Keep the ground
  ring and camera focus grounded so both airborne models remain readable.
  E owns the target only until a newer motion displaces it. A stun starts a short
  hard-locked fall; a caster displacement releases control and cancels damage/burst.
  Derive height from serialized E state instead of adding a general vertical-motion system.
  The user explicitly chose the Dota particles. Import the current E closure and
  original hit/lift/drop audio, adding vector oscillation and normal locking only.
  shortcut: retain the stock aftershock's existing unsupported projected decals,
  and deferred light. Upgrade those
  when the landing needs full Source parity; original flare textures are imported from core.
<!-- Created by ChatGPT/Codex. -->
- 2026-11-11 — Resolve the missing E animation in the shared model importer. Its
  animation-only FBX uses take Scene at frame 1113; forcing Take 001 at frame zero
  produced an existing but empty clip. Select actual take metadata during
  OnPreprocessAnimation and offset relative vmdl ranges by the take's first frame.
  Check movement of the rendered mesh's bones, rather than clip existence alone.
  Import shared flare textures from core after addon/Dota lookups; preserve original
  resource paths and remove the substitute aliases. The four former missing texture
  dependencies now load directly, with regression tests for the E clip and textures.
<!-- Created by ChatGPT/Codex. -->
- 2026-11-11 — Zenitsu F follows only current Dota Lua/KV and particles, as the user
  explicitly requested; do not compare or import Warcraft staging for this skill.
  Append F and its route actions, preserve existing ability indexes, and reuse W's
  routed dash instead of adding a second movement system. Q/W are non-interrupting
  actions while F charges; other orders cancel and refund. Keep a separate 1.5-second
  release timer because the Dota timer survives stun and preserves absolute points.
  F stays unprotected even at full charge. Retain the source's owner-only route,
  enemy-only warnings, camera anchors, stretched charge pose and original audio.
  Import canonical particle sources and their actual textures without aliases;
  port the 23 missing path/remap/noise/inheritance functions needed by the active tree.
  Keep existing dynamic-light rendering limitations explicit in the
  particle README. Play its Harpy RenderSound cue explicitly; general particle sound
  rendering remains absent. Rejected: treating F as a protected Q/W charged dash;
  a straight substitute path; using compiled particles older than the addon's sources.

<!-- Created by ChatGPT/Codex. -->
- 2026-11-11 — Zenitsu R continues the current Dota-only port. Reuse charged-dash
  reserve/release and W/F's routed movement; retain charge separately because the
  circle uses a fixed chord speed. Protection begins at 3 charge, pure damage at 6.
  Keep the first charged hit separate from final dash marks and D's finisher. Use
  the exact quadratic-drag arc instead of a generic parabola. R's lift keeps running
  after interruption/death, as the source modifier does; newer forced motion releases
  only its ownership. Legacy vpcf45 sphere and offset fields are interpreted through
  the existing transform initializer using VRF's upgrade rules. Original textures
  are imported at their source paths. Deferred particle lights remain an explicit
  renderer limit; no replacement particles. Rejected: Q's speed-based progress for
  R's second hit/circle, full-charge-only protection, an approximate knock-up arc.

<!-- Created by ChatGPT/Codex. -->
- 2026-11-12 — Zenitsu T continues the user's Dota-only staging choice; Warcraft is
  excluded. Append index 8 and reuse charged-dash reserve/release, routed movement and
  D's finisher. Keep current Lua and KV authoritative where the addon's prose is stale:
  initial/pass damage is 1.5 × agility, pulses 0.5 × agility, initial target range 3000.
  Use one per-leg hit history rather than separate dashes, preserving travel left in
  each tick and the reflected route. Keep target identity through charging; release
  chooses the branch using current lag-compensated position. Only final attacks carry
  direct context; the opening and passes remain area effects. Read and port all eight
  missing particle functions from VRF, including restart lifecycle needed by the seal.
  Reuse exact imported textures; copy canonical pass/endcap sources. Retain the shared
  aftershock's projected/light/shake limits explicitly. Import the missing original
  sphere from the stock VPK, preserving topology, game scale and its used skin rather
  than substituting Unity geometry. Register stock prefabs alongside addon FBX models.
  Keep the existing neutral-light material approximation explicit. Rejected: guaranteed distant
  damage, damage on the approach, D marks on every pass, restarting the pose each leg.

<!-- Created by ChatGPT/Codex. -->
- 2026-11-12 — Collect texture dependencies from effective SpriteCard layers as well
  as authored resource strings. An omitted texture uses the renderer's stock default;
  regex-only checks falsely reported no missing textures. Import original base_sprite
  and base_trail from the Dota VPK, and test both dependency discovery and runtime load.
  Rejected: substituting a generic texture or adding default paths to individual effects.

<!-- Created by ChatGPT/Codex. -->
- 2026-11-12 — Zenitsu combo follows current Dota Lua/KV and original assets, as the
  user requested. Append G/hidden Q without shifting prior input indexes. Use staged
  Core state instead of view timers: the early charge resists stun/displacement but
  takes damage; launch/flight reject enemy effects. Preserve full Q's LVL clash floor
  even under combo protection, as Dota's collider policy does. Keep the last low-charge
  dash alive and finish where it stops. Serialize a per-combo random stream for arena
  lightning and carry the wheel angle in orders rather than a separate mutable network
  message. Use the actual 3000-unit Ground bounds until maps/round zones exist; fit the
  top-down camera to Unity FOV/aspect rather than blindly copying Dota's camera distance.
  Reuse existing particle implementations for legacy CP aliases and local noise flags,
  verified against compiled upgrades. Import original glyph textures and all music/cue
  samples; handle the shared Harpy RenderSound cue explicitly. Shared deferred lights
  and control-point light remain named renderer limits. Model placement and bone
  locking now read the original hitboxes and live skeleton (see the decision below).
  Rejected: Warcraft staging, a new map/pathing system, texture substitutes, moving the
  hero along the cursor line before spending flight charge, unconditional pure Q damage.

<!-- Created by ChatGPT/Codex. -->
- 2026-11-12 — Implement CreateOnModel/LockToBone at the user's request, including
  every parsed field. Keep geometry in the pure VFX model interface, import authored
  ModelDoc hitboxes and readable skin data, and read evaluated Unity bones through
  the existing model-object interface. Cache one live provider per drawn hero; target
  effects use the target's provider. Keep animations evaluating while renderers are hidden.
  Source sanitizes FBX punctuation as underscores; converting Unity mesh coordinates
  reflects an axis and requires reversed triangle winding. Packed bone indices use
  ulong storage, preserving all four ushorts across initial snapshots and compaction.
  Rejected: retaining skipped model/bone flecks, generic bounds in place of original
  hitboxes, frozen bind poses, sampling clips again instead of the drawn skeleton.

- 2026-11-09 — Replace the connection IMGUI with a UI Toolkit MOBA HUD, retaining the
  scene component and network reference. UXML/USS separate layout from live data. Reuse the
  addon's Q/W/E icons and render a portrait from Ikki's existing model; display only the
  implemented stats and abilities. Inventory, mana, scoring and a minimap wait for their
  gameplay systems. F10 keeps training and connection controls out of the combat panel.
- 2026-11-09 — Cast progress uses the same full-icon clockwise radial reveal as cooldown,
  tinted green instead of dark, with a seconds counter (the user clarified: no inset ring). Removed
  the separate cast bar and vertical cooldown wipe. UI Toolkit draws the geometry without
  textures or shaders for the progress indicators.
- 2026-11-09 — Directional UI navigation is confined to the lobby and open menus.
  UI Toolkit also maps W to navigation up, which focused Q and opened its tooltip while
  W cast normally. Ignore those focus moves during combat; retain Tab focus and hover.
- 2026-11-27 — Port the `fate-standalone` 8-tab settings modal (`SettingsMenu`, `GameSettings`,
  `MusicPanelView`, `MusicLibrary`, `GameAudioManager`, `NativeFilePicker`) into UI Toolkit:
  Control (Normal/Quick/QuickRelease `CastMode`, right-click aim cancel, hold-RMB move),
  Keys (rich `InputBind` with Ctrl/Alt/Shift + `BindMouseButton` middle/side/wheel, RMB unbind,
  conflict clearing with displaced action banner, and per-slot `CastMode`), Camera (follow lock,
  edge pan, edge width, free camera speed, wheel zoom, smoothing, shake), Selection & Cursor
  (hover highlight, hover/aim range circles, AoE cursor rings via `Ability.AreaHint`, selection
  rings, pick radius, bar HP numbers), Graphics (display mode, resolution, VSync, FPS cap,
  render scale, texture quality, FXAA/SMAA/MSAA, shadow quality, SSAO, post-processing), Sound
  (master/SFX/music/interface volumes, UI click feedback, background audio), Music (playlists,
  custom mp3/ogg/wav import via `NativeFilePicker`, ID3v2 tags, per-track 0–200% volume, live
  preview seek), and Interface (`GameSettings.UiScale` via runtime `PanelSettings` clone, controls hint,
  FPS/delay readout). Preserve legacy PlayerPrefs keys (Fbt.MasterVolumePercent,
  Fbt.CameraDistancePercent, Fbt.Bind.*) and snapshot/restore runtime URP asset fields
  (`renderScale`, `msaaSampleCount`, `shadowDistance`, SSAO feature) on Play Mode exit so
  `PC_RPAsset.asset`, `PC_Renderer.asset` and `Panel.asset` on disk are never mutated.
  - 2026-11-28 — Extend quickcast/quick-release and keybinds across all remaining gameplay
  actions: items 1–6 (rebindable `InputBind` + per-slot `CastMode` with `CastMode.QuickRelease` hold
  aiming), `ActionBinding.AttackMove` (`GameSettings.AttackMoveCastMode`, default `CastMode.Normal`
  so A + LMB remains unchanged unless switched to `CastMode.Quick`/`CastMode.QuickRelease` for
  Shura Blink / Len Cat Dash), `ZenitsuW` true keydown `CastMode.Quick` vs `CastMode.QuickRelease`,
  `ZenitsuComboDash` respecting `CastMode` during flight, and dedicated `ActionBinding.SelectHero` (F1) /
  `ActionBinding.SelectMaster` (F2) alongside toggle `ActionBinding.SwitchControl` (Tab),
  with second press centering free camera on the hero or active Master. Fix PlayerPrefs
  empty-string default load (PlayerPrefs.HasKey), `GameSettings.RightClickCancelsAim` with held RMB,
  `UnitBars` HP numbers layering, URP mainLightShadowmapResolution for Low shadows,
  Application.runInBackground, audio double-master scaling, and `MusicLibrary.BaseVolume`
  0.5 for linear 0–200% track gain.
  `shortcut:` standalone settings for unimplemented game systems (quick-buy/auto-transfer,
  summons box-select, mana bar, minimap side, chat, scoreboard, English/Chinese
  localization, voice volume bus, prematch BGM 0) remain omitted until those systems exist.
- 2026-11-27 — MOBA HUD overhaul (Phases 1–2): replace hero-specific `Zenitsu*`/`Ikki*`
  checks in `HeroPanel` and `MatchMenu` with polymorphic `Ability`/`Simulation` HUD contracts
  (`ResourceBarState`, `Ability.EffectiveCombatLevel`, `Ability.DamageKind`,
  `Ability.CastDisplayValue`, `Ability.ActiveWindowFraction`, `Ability.AltSlotAbility`,
  `Simulation.QueuedCountForSlot`) and `HudModifiers.Collect` in `AbilityVisuals.cs`.
  Buffer sub-tick client commands through `ClientOrderQueue` so held-RMB movement never
  overwrites discrete casts or multi-key combos between 60 Hz ticks, and move world-space
  overlay projection (`UnitBars`, dash routes, ground range circles) to `GameHud.LateUpdate`
  after `FollowCamera`. Separate the G combo into a right-hand banner card with the addon's
  `Assets/Fbt/View/Resources/Hud/ikki_top.png` and `Assets/Fbt/View/Resources/Hud/zenitsu_top.png`
  eye cut-ins, move full-width HP (with damage trail and 250-HP ticks) and charge/resource bars
  (with threshold ticks) under the icon-only skill row, add a circular buff/debuff bar above the
  deck, anchor structured LVL tooltips to hovered slots, and disable mipmaps/NPOT rounding on HUD
  textures. (Separate LMB enemy inspection card: skipped by user decision.)
- 2026-11-27 — Port the Fuyuki map from `fate-standalone` as editable native Unity assets
  (`Assets/Scenes/Fuyuki.unity`, `FuyukiMap.prefab`, 8 Layer Prefabs, 9 reusable arena Tree Prefabs
  using `FuyukiTreeInstance` `MaterialPropertyBlock` tints, URP Lit + 13 custom `Fbt/Map/*` URP HLSL
  shaders) rather than converting Relief to Unity Terrain, preserving exact stair/road/SDF-paving
  seams and `Fbt/Map/FuyukiGround` styling. Scale Godot exports (`0.0254` m/u, `-Z` North) by `0.01 / 0.0254`
  with Z reflection (`+Z` North) to match `WorldScale.MetersPerUnit` (`0.01`) while preserving Godot's
  CW triangle winding. Keep `SampleScene.unity` intact with `y = 0` fallback when `MapWorld.Current`
  is null. Bake `Assets/Data/Resources/Maps/fuyuki.nav.bytes` (FNAV v1) directly from the edited Unity
  scene via `FuyukiNavBaker` so `MapNavGrid` remains pure C# in `Fbt.Core` (`noEngineReferences`).
  Phase 1 integrates scene, ground heights (units, cursor, camera, VFX), spawns, sky/time-of-day,
  zone visibility, and occluder fading; `Fbt.Core` A* pathfinding and wall/tree collision are deferred
  to Phase 2.
- 2026-11-27 — Phase 2 map navigation and obstacle/cliff collision: keep `MapNavGrid`
  immutable so server `Simulation` and `ClientPrediction` share one instance via `GameNet.ActiveNav`
  without serializing the grid in snapshots, while per-`Simulation` `NavPathfinder` runs binary-heap
  A* with LOS smoothing and serializes remaining `Unit.MoveWaypoints` in snapshots so replay matches
  tick-for-tick. Enforce `MapNavGrid.MaxStepHeight` (48u) neighbor height deltas alongside raw
  walkability flags because staircases link differing Fuyuki plateaus inside the same `MapNavGrid.ZoneArena`
  island, inset non-steppable cell edges/corners by `MapNavGrid.WallMargin` (`Cell * 0.25f`), and
  restrict `MapNavGrid.NearestFree` / `MapNavGrid.NearestFreeInComponent` (using AABB-projected
  perimeter search and precomputed `MapNavGrid.ComponentId` connectivity) to the hero's connected
  component so clicks over sea, mountains, or enclosed courtyard pockets snap cleanly in O(R) without
  ever hitting A*'s node limit. Stop ground dashes and knockbacks via
  `MapNavGrid.TraceSegment` as `DashEnd.Completed` (preserving dash-end strikes and `ZenitsuD`
  finishers, unlike clash `DashEnd.Collide`), clamp blinks across cliffs onto valid ground via
  `MapNavGrid.ClampBlink`, and drive `ZenitsuCombo` bounds/camera from the active zone's walkable
  bounds while retaining the 3000-unit fallback when `Simulation.Nav` is null.
- 2026-11-27 — Narrow stair-only plateau passages in `FuyukiNavBaker`: reject bare grass terrain
  slopes (`H >= 120`, subcell span > 12u or off-level > 20u) outside authored stairs (`steps_*`,
  `extra_stairs`, AddedStairs_Steps plus `FuyukiStairsBuilder.Flights` carved landing aprons),
  roads/sidewalks, and bridges so plateau transitions funnel strictly through staircases rather than
  grass embankments. Suppress `jp_river_banks` steep-face blocking inside `FuyukiStairsBuilder.Flights`
  landing corridors (Stair_06_ParkBridgeWest, Stair_07_ParkNorth), raise `o_jp_ryuudou_gate`
  obstacle `loPad` to 24u so its threshold step stays walkable into Ryuudou Temple, and allow a 56u
  subcell span on authored stairs for Stair_10_SchoolBack's carved landing. (Widening every stair
  across the entire slope: user prefers narrow stair chokepoints matching the visual steps.)
- 2026-11-27 — Directional off-map move target resolution: precompute a per-zone exterior mask
  (`MapNavGrid.IsExterior`) via 4-connected BFS from the grid border so clicks outside the map
  or across bays/other zones resolve via `MapNavGrid.ResolveMoveGoal` along the click ray to the
  zone boundary instead of Euclidean `MapNavGrid.NearestFreeInComponent` (which snapped clicks on
  diagonal edges, concave bays, and coastal cliffs 700–1700u sideways). Cap A* detours for
  exterior goals (`1.5×` straight distance + 4 cells), falling back to `MapNavGrid.TraceSegment`
  in the click direction so small interior houses/trees are navigated around while cliff walls
  stop straight ahead. (Pure Euclidean clamping: caused backwards/sideways edge detours.)
- 2026-11-27 — MOBA HUD overhaul (Phases 3–4): emit `SimEventKind.DefenseBlocked`,
  `SimEventKind.DefenseParried` and `SimEventKind.DefensePierced` from `Simulation.ResolveDefense`
  and book parries so the view surfaces authoritative block/parry/pierce/clash callouts without
  inferring hits on the client. Measure per-hero overhead anchors from mesh bounds in
  `UnitViews.TryGetHudAnchor` (keeping grounded combo-protected heroes' bars visible with an
  invulnerability badge while hiding sky-flight and invisible enemies) and keep ground rings in
  pure team colors, projecting `Unit.Facing` chevrons and `DefenseModifier` frontal arcs onto
  `GameHud` world overlay by default. Expand `UnitBars` with 250-HP ticks, damage trails,
  decreasing stun bars, cast/own-resource micro-bars, polymorphic `Ability.HasTargetMark`
  badges and pooled floating combat text (`GameSettings.ShowCombatText`), and replace the static
  top boxes with `DuelTopBar` (team hero cards, alive counters, ally/own G combo diamonds,
  solo-training click-to-control, and competitive fog freezing invisible enemies' last-seen HP).
- 2026-11-27 — Ikki G combo (`IkkiCombo`, `IkkiComboTimeSlowModifier`) follows Dota ikki_g.lua
  for both mechanics and staging: WC3's Trig_YH_G was a 20-second single-target cutscene duel
  with cinematic camera hijacking, completely replaced by the Dota time-slow combo. Append G at
  ability index 12 (`Loadouts.Ikki`) to preserve existing input indexes; share `Unit.IsComboAnchored`
  with `ZenitsuCombo` for stun/displacement immunity during the 5 s cast; derive each unit's
  effective `Unit.TimeScale` from `Unit.BaseTimeScale` × `Simulation.GlobalTimeScale` (pinned
  for casters holding `IkkiComboTimeSlowModifier`) so movement, cooldowns, attacks, animations
  and VFX slow uniformly without duplicating clock logic. Port the 3 missing operators for
  ikki_g_rings2 / ikki_g_wind (`StopAfterCPDuration`, `NormalAlignToCP`,
  `SetVectorAttributeToVectorExpression`) and original audio/icon; start owner-only screen-space
  ikki_g_red_overlay directly because ikki_g_red_wave relies on unsupported C_OP_RenderProjected.
- 2026-11-27 — Attacking projectiles (`ProjectileParams`, `SimulationProjectile.cs`,
  `SimulationDash.cs`) unify moving-attack clash resolution (dash-dash, dash-projectile,
  projectile-projectile) in chronological contact-time order matching Dota combat_collision.lua,
  including `IkkiBookDash` W deflecting equal/lower LVL projectiles (and passing higher LVL
  through), `Simulation.ResolveDefense` blocking/parrying/piercing projectiles, tracking
  ping-pong re-homing on the previous sender, and compact conditional snapshot serialization so
  non-colliding markers (`IkkiE`) pay only one extra byte. `Simulation.TweenProjectileDirection`
  rotates linear projectiles smoothly for `RinBarrage`. (Moving fog vision: deferred.)
<!-- Created by ChatGPT/Codex. -->
- 2026-11-27 — Masters and Command Seals (`Assets/Fbt/Core/Masters`) follow the Dota addon
  (Masters did not exist in the WC3 map) and port all 4 Common Seals (`SealDelayedTeleport`,
  `SealShortTeleport`, `SealRecoveryBurst`, `SealProtection` + Empowered Seals) and all 4
  finished Masters (`Loadouts.Kiritsugu`, `Loadouts.Rin`, `Loadouts.Ilyasviel`, `Loadouts.Len`
  + Master Upgrades), deferring unfinished Shiro, `item_zelretch_sword`, Black Market auction
  and Holy Grail board until rounds/economy exist. Route Master orders via `Order.ForMaster`
  (`0x80` bit in `InputPacket`) so prediction, lag compensation and replay stay unified on one
  input sequence per player. Toggle Hero ↔ Master via rebindable `ActionBinding.SwitchControl`
  (Tab), swapping `HeroPanel` while keeping a clickable Master status card beside the deck.
  Separate `IlyasvielBlessingModifier` (`Unit.CombatLevelBonus` via `Simulation.BoostCombatLevel`,
  capped at 5 across hero offenses/defenses) from `CombatBoostModifier` so base `IkkiFF` stays
  LVL 1 under `IkkiF` alone, and keep `RevokeModifier.BlocksMasterAbilities` false on Origin
  Bullet so Common Seals are revoked while Master abilities stay castable. Port all 16 missing
  VRF operators (`MasterOperators.cs`), stock VPK teleport/shield/Ringmaster/Abaddon effects, override `.vmat`s
  and 4 stock glTF meshes in `VfxImporter` while preserving existing customized hero VFX files.
  Match ModelDoc mesh imports in `VmdlModelImporter` and `Bodygroups` (`VmdlModel.StripMeshSuffix`
  for Blender `_meshXXXX` hand bodygroups, `VmdlModel.BodygroupNodes` to strip unreferenced WC3
  shadow quads and FBX `Renderer` visibility curves, and immediate frame-0 bodygroup evaluation
  for paused clips and `VfxModelDrawer` afterimages).
<!-- Created by ChatGPT/Codex. -->
- 2026-11-28 — Rounds, Match Economy, Holy Grail, and Core Items (`Assets/Fbt/Core/Match`) follow
  Dota `round_system.lua`, `holy_grail.lua`, `hero_relics`, `holy_grail_anti_stun`, and
  `zelretch_sword` (regular shop items and Kiritsugu Black Market auction deferred to a separate
  pass, per user scope). Keep `RoundState` serialized behind a single enabled flag so bare sandbox
  simulations pay 1 byte and existing combat unit tests stay unaffected while matches enforce full
  Relic locking (`Ability.IsLocked`). Build inventory directly on 6 main + 6 stash slots without
  a backpack, route active item casts through 60 Hz `OrderKind.UseItem` (hotkeys 1–6) and UI
  economy actions through reliable `MatchActionBroadcast`, draw world-space Capture Zone and Secret
  Shop rings in `GameHud`, sync `MapSky.PresetForRound` on round changes, and port
  `CreateSpiralSphere` (C_INIT_CreateSpiralSphere in Initializers.cs) + `particles/items2_fx/refresher.vpcf` and item
  audio/icons from the Dota addon and VPK.
<!-- Created by ChatGPT/Codex. -->
- 2026-11-28 — Regular Shop Items and Kiritsugu Black Market (`Assets/Fbt/Core/Match/SimulationItems.cs`,
  `BlackMarketState.cs`, `Strashilka.cs`, `BlackMarketPanel.cs`) follow the Dota addon for all 9 Base Shop
  items (`ItemId.PigBrick`, `ItemId.PigBrickPoint`, `ItemId.GuardCharm`, `ItemId.VanishStep`,
  `ItemId.TohsakaTokiomi`, `ItemId.Bat`, `ItemId.Kawarimi`, `ItemId.WardObserver`, `ItemId.WardSentry`),
  the 30 s / 250g-step auction (`BlackMarketState`), all 4 Black Market exclusives (`ItemId.FatePig`,
  `ItemId.DanteClock`, `ItemId.BlackMarketGuard`, `ItemId.Strashilka`), original Dota `.vpcf` + 10 missing
  VRF operators (`Assets/Fbt/Vfx/ItemOperators.cs`), 7 stock VPK item models in `VfxImporter`, `bashenan_hei`
  model, and the original PvZ Crazy Dave trunk UI (`BlackMarketPanel`) with bitmap glyph fonts and sounds.
  Observer/Sentry wards spawn as visible `UnitKind.Ward` units killed by melee A-click/RMB strikes
  (`Order.AttackUnit`, 200 u range, 2 HP Observer / 1 HP Sentry); Sentry reveals invisible enemies within
  1050 u via `Simulation.HasTrueSight` and `Simulation.IsVisibleToTeam`. `Simulation.ApplyMagicalDamage`
  passes pre-resistance raw damage to `ReactionCharmModifier` thresholds (matching Dota) and brings
  `IkkiW`, `IkkiEE`, `IkkiT`, and `IkkiFF` in line with Dota magical damage (`IkkiQ` remains Pure).
- 2026-11-28 — Projectile visuals match simulation speed and steer smoothly over terrain (`UnitViews`,
  `AbilityVisual`, `Fbt/ParticleSpritecard`): remove visual speed overrides on projectile effects so
  visuals never desync from hitboxes (user decision); sample 5-point median `MapNavGrid.GroundHeight`
  with clamped lookahead and slope-scaled CP2 speed across all projectiles (both ground and elevated)
  so shots follow uphill stairs and cliffs cleanly without burying underground or amplifying 32u terrain
  cracks (~37x cliff/curb extrapolation). Switch `Fbt/ParticleSpritecard` to 16× anisotropic samplers so
  grazing stretched trails do not alias into sharp red trapezoids. Customize Rin projectile trail files
  (`Assets/Art/Vfx/Resources/vfx/particles/main/masters/rin/rin_f/rin_projectile_self.vpcf.txt` and
  `Assets/Art/Vfx/Resources/vfx/particles/main/masters/rin/rin_f/rin_projectile_glow.vpcf.txt`) so the
  64/s `RenderSprites` trail aligns in 3D via PARTICLE_ORIENTATION_SCREENALIGN_TO_PARTICLE_NORMAL
  (NormalAlignToCP from SetCPOrientationToPointAtCP) and the glow `RenderTrails` uses
  PARTICLE_ORIENTATION_SCREEN_ALIGNED instead of flat horizontal WORLD_Z_ALIGNED cards so Rin's
  trail tilts smoothly along stairs and slopes (`shortcut:` re-running full `VfxImporter` from the
  Dota addon would overwrite them unless preserved). (Rejected: visual-only speeds — hitbox mismatch;
  32u slope extrapolation — violent jerks over Fuyuki curbs/seams; far flat-speed CP1 for elevated shots —
  buried Rin/Kiritsugu projectiles into uphill stairs and cliffs; flat WORLD_Z_ALIGNED sprites — separated
  into horizontal dashes on stairs; single-particle RenderTrails replacing rin_projectile_self — lost
  the rich curved sprite-trail feel.)
- 2026-11-28 — Clean Fuyuki heightmap baking (`FuyukiNavBaker`): remove per-vertex max stamping from
  height rasterization so triangle edge vertices no longer overhang lower surfaces by 1 cell along sidewalks
  and bridges, and add a single-pass 1-cell trench bridge after gap-filling to smooth 32u seam ditches at
  stair/terrain joints while leaving monotonic slopes, cliffs, and rivers untouched. (Rejected: keeping vertex
  stamping — left 565 walkable sawtooth cells and 39 deep Arena dips; filtering only in `UnitViews` — still
  left unit feet, `FollowCamera`, and ground VFX dipping on walkable seams.)
- 2026-11-28 — Fuyuki stone bridge, NW Miyama hillside, and SE Church & Graveyard cleanup
  (`Assets/Art/Maps/Fuyuki/Meshes/River_meshes.asset`, `FuyukiNWTerracesBuilder`,
  `FuyukiChurchRedesignBuilder`, `FuyukiStairsBuilder`, `FuyukiGroundBaker`): strip the 7 river-bank
  boulders intersecting `jp_stone_bridge` while preserving the 17 boulders in the water; patch missing
  0.32 m grid cells in `Relief_meshes.asset`, strip broken NW `walls_0` / `kerbs_1` / `relief_45`
  segments and curb-clipping `steps_0` flight idempotently into
  `Assets/Art/Maps/Fuyuki/Meshes/FuyukiNWTerraces_meshes.asset`, replace the mid-terrace entrance with
  carved flight 11 (`FuyukiStairsBuilder.Flights`), rebuild mitered stone retaining walls and diagonal
  stair spandrels, level the 5.12 m NW overlook and SW diagonal-stair terrace behind solid retaining
  walls, and unify NW 3.84 m / 5.12 m paving in `FuyukiGroundBaker.StyleConcrete`. On the SE Church &
  Graveyard precinct, flatten the 3.84 m Church hill and 2.56 m Cemetery / street approaches behind
  full-depth stone retaining walls, stair cheek spandrels, and hill balustrades so no unretained
  embankments remain, pave the entire Cemetery and Church courtyard in seamless
  `FuyukiGroundBaker.StyleGothic` without blotchy pebble masks, frame burial plots in raised 3D
  stone kerbs with dark turf beds, and replace the non-tileable UV-atlas gravestone material with
  tileable speckled dark granite (`Assets/Art/Maps/Fuyuki/Materials/fuyuki_tomb_granite.mat`) and
  dressed stone plinths/plaques. On the Southern Mion River (`FuyukiSouthRiverBuilder`), widen the
  pinched 4 m ditch to a 13 m urban canal matching the North Canal (two-tier 1.28 m / 2.56 m stone
  walls, storm-drain outfalls, sloped wing-walls, handrails, and bronze-and-stone railings), relocate
  the 6 sunken riverside towers onto flat 2.56 m unified `FuyukiGroundBaker.StyleConcrete` promenades,
  depress the `Assets/Art/Maps/Fuyuki/Prefabs/Layers/OutskirtsPort.prefab` southern land-bridge so the river flows unobstructed to the horizon, and
  mark the `Z = -16 m` Arena boundary with a floating maritime buoy boom line.
- 2026-11-29 — Port `fate-standalone` HUD design and screen layout into UI Toolkit (`GameHud.uxml`,
  `GameHud.uss`, `HudChrome.cs`, `HudMinimap.cs`, `GameHud.cs`, `DuelTopBar.cs`, `HeroPanel*.cs`):
  100% procedural `ChamferFrame` octagonal navy-to-ink gradient frames with gold/crimson corner accents,
  `GradientBar` glossy vitals/resource bars (retaining delayed damage trail and 250/1000-HP / threshold
  ticks), `SealPipsView` crimson segmented seal pips, unified centered `DuelTopBar` with alive counts and
  ally gold/combo pips, bottom-left `HudMinimap` with Arena/UBW/AOTK buttons + baked Fuyuki top-down maps
  (procedural `MapNavGrid` fallback on other maps) + LMB pan / RMB move, 3-column bottom dock (left Master
  panel with crimson active border + quick-ability strip, center Hero panel with STR/AGI/INT pills + circular
  42×42 buff/debuff icons with radial sweeps kept from our prior HUD per user preference + circular Combo
  medallion, right Grail/Market top bar + 3×2 drag-and-drop inventory + gold Shop bar + chamfered flyouts),
  dynamic dock shift to avoid overlapping `HudMinimap`, borderless top-left FPS/ping, top-right
  session/controls hint, and `fate-standalone` MainMenu-style start screen (`MatchMenu`: left navigation
  sidebar, map preview card, Host/Join mode selector, dynamic Servant & Master portrait cards, summary
  footer, crimson Start button). Kept all `fbt_unity` gameplay systems
  (real Master unit switching, 6+6 inventory/stash, Holy Grail, Base/Secret shops, PvZ `BlackMarketPanel`,
  F10 sandbox drawer, 8-tab `SettingsMenu`, LVL tooltips). `shortcut:` kept 2D `HeroVisual.PortraitTexture`
  instead of a live 3D portrait camera/RenderTexture, and omitted chat/scoreboard/kill-feed overlays until
  multiplayer chat/KDA exist in Core.
- 2026-11-29 — MOBA cursor, hover unit silhouette highlight, and ground click indicators (`GameCursor`,
  `HoverOutlineRenderFeature`, `Assets/Fbt/View/HoverOutline.shader`, `GameHud.ShowGroundClick`,
  `PlayerInput`, `UnitViews`):
  - **Cursor**: 4×-supersampled procedural 32×32 RGBA32 hardware OS cursors (`CursorMode.Auto`) with
    6 context states (Fate ivory-gold default pointer, crimson enemy hover, emerald ally hover,
    crimson attack-move crosshair, cyan-gold cast reticle, crimson locked-on cast reticle) and zero
    frame lag; replaces the laggy UI Toolkit `aimReticle` circle. (Rejected: software UI cursor —
    adds 1–2 frames of pointer lag in a reaction dueler.)
  - **Hover highlight**: depth-tested screen-space R8 silhouette mask + dilation outline + subtle inner
    rim in `HoverOutlineRenderFeature` (registered on `Assets/Settings/PC_Renderer.asset` and
    `Assets/Settings/Mobile_Renderer.asset`, skipped with zero GPU cost when nothing is hovered),
    paired with a smoothed ground hover ring and unified 3D ray-vs-vertical-capsule unit picking
    (`UnitViews.TryGetPickCapsule` + `PlayerInput.RayIntersectsVerticalCapsule`, hero radius 0.58 m
    matching the ground ring, enemy priority over allies, closest camera hit first, covering wards
    and airborne units). Removed the old 60 px screen-space PickRadius setting, which highlighted
    units ~2 m away in empty space and does not belong in a MOBA.
    Uses HLSL SampleSceneDepth in the mask shader rather than attaching `activeDepthTexture`, so MSAA
    (2×/4×/8×) and `GameSettings.RenderScale` work without attachment mismatches. (Rejected: inverted-hull normal
    extrusion — splits on Source/WC3 hard edges and 100× Blender bone scales; `_BaseColor` tinting —
    conflicts with Vanish Step fade and ward tints.)
  - **Ground click indicators**: pooled 3D-projected converging inward arrows + terrain-hugging expanding
    ripple ring + center impact flash in `GameHud.Overlays.cs` (green for move / minimap RMB, red for
    attack-move / enemy ward attack, 0.18 s pulse throttle while holding auto-repeat RMB). Terrain height
    is sampled per ring vertex via `WorldScale.ToWorld` so clicks never clip into Fuyuki stairs or slopes.
- 2026-11-29 — Fuyuki map, URP, and Core/View performance overhaul (`FuyukiMapOptimizer`,
  `Assets/Fbt/View/Map/Shaders/FbtMapCommon.hlsl`, `Assets/Fbt/View/Map/Shaders/FuyukiBuilding.shader`,
  `MapWorld`, `MapSky`, `Assets/Settings/PC_RPAsset.asset`, `Assets/Settings/PC_Renderer.asset`,
  `HoverOutlineRenderFeature`, `Simulation.IssueMove`, `MapNavGrid.TraceSegment`):
  - **URP & Shaders**: fixed HLSL FbtLitPBR passing unprojected clip coords instead of SV_POSITION into
    GetNormalizedScreenSpaceUV (which broke Forward+ cluster tile indexing and SSAO sampling across all
    custom map shaders); unified UnityPerMaterial CBUFFERs across all 12 map shaders for 100% SRP
    Batcher compatibility + `#pragma shader_feature_local` alpha-clipping in `Assets/Fbt/View/Map/Shaders/Tinted.shader`
    for GPU Early-Z; switched `Assets/Settings/PC_Renderer.asset` SSAO to half-res AfterOpaque `Depth`
    (eliminating the full-scene DrawDepthNormalPrepass), disabled unconditional `m_RequireOpaqueTexture`
    copy, and cut main directional shadows from 4 cascades (50 m) to 2 cascades (42 m, 1 on Low in
    `GameSettings`).
  - **Map Geometry & Occluders**: `FuyukiMapOptimizer` losslessly merges ~28 untextured solid-color /
    night-window `URP/Lit` submeshes per building into 1 float32 vertex-palette submesh driven by global
    `_MapNightShare`, spatially chunks & welds map-wide mega-meshes (`poles_and_wires`, `m_road_*`,
    `jp_river_*`), and bakes 4,200+ MultiMesh tree/port instances into spatial chunks (`4,757 -> 732`
    active `MeshRenderer`s, `11,383 -> 1,869` submesh slots, `3,687 -> 0` `MaterialPropertyBlock`s,
    default camera `3,612 -> 1,338` draw calls, `-1.04M` vertices/frame). Replaced `MapWorld`'s C#
    per-triangle raycaster + shared-material alpha fade + shadow-twin clone with zero-alloc local OBB ray tests
    and 4×4 Bayer screen-space dither fade via per-renderer `MaterialPropertyBlock`; filtered `MapSky`
    night `Point Light`s to lamps whose radius reaches walkable `MapNavGrid.ZoneArena` (`4.39 -> 1.38` ms
    CPU render at CityEast).
  - **Core, Net, View & VFX**: O(1) slot lookups in `IkkiD.Of`, `IkkiT.Of`, `IkkiFF.Of`, `IkkiR.Of`, and
    `AbilityVisual.BoostOf`; fixed `Simulation.IssueMove` 1-segment waypoint fast-path + held-RMB move
    throttling + `MapNavGrid.TraceSegment` open-cell fast-path; scissored `HoverOutlineRenderFeature`
    composite blit to hovered unit screen bounds; cached static timer strings in `HeroPanel`, enum array
    in `FollowCamera`, particle-count threshold (`>= 96`) before waking `VfxPlayer` worker threads, and
    pooled `ParticleBuffer` custom columns. (Rejected: `isReadable = false` on source `.asset` map meshes —
    breaks Editor `FuyukiNavBaker`, `FuyukiStairsBuilder`, and `FuyukiGroundBaker`; R8 format on
    `tex_066.png` — swizzles `.g = 0` in `Assets/Fbt/View/Map/Shaders/FuyukiGround.shader`.)

- 2026-11-29 — Native Warcraft 3 classic SD `.mdx` VFX runtime + on-demand importer, starting with
  Ikki F (`MdxDefinition`, `MdxInstance`, `MdxParser`, `Wc3MdxImporter`, `Wc3CascReader`,
  `Wc3BlpDecoder`, `Assets/Fbt/View/Vfx/Wc3Mdx.shader`, `VfxPlayer`, `UnitViews`, `Wc3MdxTests`):
  - **Runtime & URP integration**: pure C# MDX binary parser and CPU simulator in `Assets/Fbt/Vfx/Wc3`
    (`Fbt.Vfx`, `noEngineReferences`) covering classic geosets, geoset-anim alpha/RGB color, UV
    texture animations, node hierarchies with topological parent-before-child ordering and
    billboarded/axis-locked pivots, sequence-scoped keyframe interpolation (step, linear, Hermite,
    Bezier, quaternion squad with strict per-sequence isolation so out-of-sequence keys fall back to
    defaults rather than clamping), birth/stand/death lifecycle (`MdxInstance.EndCap`), and classic
    particleemitter2 + ribbon emitters. Active geoset triangles, particle quads, and ribbon strips
    stream as `Wc3Vertex` records into `VfxPlayer`'s per-camera `GraphicsBuffer` and render through
    `Assets/Fbt/View/Vfx/Wc3Mdx.shader` inside `VfxRenderFeature` in exact back-to-front camera
    order alongside `.vpcf` effects, with zero per-effect `GameObject` or `Mesh` allocations.
    (Rejected: offline `.mdx` → Unity Shuriken/Prefab conversion — loses sequence-scoped
    birth/stand/death transitions, multi-bone animated geoset bursts, UV matrices, and 3-segment
    particle curves.)
  - **Importer (`Fbt/VFX/Import WC3 Effects`)**: `Wc3MdxImporter` discovers `.mdx` paths referenced
    by `AbilityVisual` and `UnitViews`, resolves models and `.blp`/`.dds`/`.tga` textures from the
    unpacked WC3 map (env FBT_WC3_MAP, honoring WC3 root/war3mapImported overrides) and local
    Reforged classic CASC (env FBT_WC3_CASC via `Wc3CascReader` mounting `war3.w3mod` TVFS + BLTE),
    decodes textures to `.png` (`alphaIsTransparency = false`, top-down UV parity) under
    `Assets/Art/VfxWc3/Resources/wc3`, and writes `Assets/Art/VfxWc3/wc3_coverage.txt`.
  - **Ikki F VFX (WC3 Trig_YH_F & Trig_YH_F_Duang)**: WC3 effects scale by `VfxPlayer.Wc3UnitScale`
    (`0.65f`, matching the WC3-to-FBT world ratio), and `Assets/Fbt/View/Vfx/Wc3Mdx.shader` lifts
    midtone texture energy and alpha fade curves on additive/blend modes to compensate WC3's
    Gamma-space authoring against URP Linear `sRGB` decode and tonemapping. Cast start attaches
    `supershinythingy.mdx` to Ikki's right palm (`bone_016`, fallback `bone_010`, scale `0.75`,
    immediate `Effect.Stop`, destroyed if interrupted or rolled back); completion spawns `bbb.mdx`
    (scale 1.35, `Effect.Stop` at 1.0 s), `tx_white2.mdx` (scale 2.25, `Effect.Stop` at 0.4 s), and
    `ldqs_tx.mdx` (scale 1.55, `Effect.Stop` at 0.4 s so its full 2.0 s 20-frame Death flipbook
    dissipates smoothly — WC3 UnitApplyTimedLife kills the dummy rather than removing it, and
    `ldqs_tx.mdx`'s base smoke geoset fades to alpha 0 by frame 5000 before its bone's late scale);
    active `CombatBoostModifier` (`CombatBoostModifier.RefreshDuration` preserving blink cooldown across
    `IkkiCombo` refreshes) attaches `avengermissile.mdx` (scale 1.0) to both palms (`bone_025`,
    `bone_016`, ending via `Effect.Stop` tracked in `UnitViews` timed effects for invisibility/rebind
    cleanup) plus pooled WC3 0.20 s moving `"walk"` afterimage clones (`UnitViews.SpawnIkkiAfterimage`,
    alpha `130/255`, 0.10 s walk step then frozen pose, `-10/255` per 0.08 s fade; rejected Dota's
    `ikki_shura_afterimage.vpcf` which emitted 36 clones/s frozen at frame 0 into a dense smear);
    each attack-move blink spawns `bbb.mdx` (scale 1.18) and `white-qiquan.mdx` (scale 1.02, `+5`
    WC3 u height) with `Effect.Stop` at 1.0 s at departure.
- 2026-11-29 — Ikki sword blade ribbon (`Wc3RibbonTrail`, `VfxPlayer.BladeRibbon`,
  `UnitViews.ShowIkkiSwordRibbon`): ports the RIBB emitter attached to `bone_weapon` in WC3
  `htyh2222.mdx` (`Textures\RibbonBlur1.blp`, white `MdxFilterMode.Additive`, `Alpha = 0.6`,
  `EmissionRate = 50`, keyed by KRVS on swing clips `attack_1/2`, `spell_one/two/three/four/ready`,
  `spell_channel_two` from `0.198`, `spell_channel_three`, `new_3`). Sampled directly from
  `attach_sword`..`attach_sword1` (`[0.08..1.0]` matching the MDX blade span) and rendered through
  `VfxPlayer`'s existing `Fbt/Wc3Mdx` pass with teleport/blink strip breaks and age-based UV fade.
  Because `htyh2222.mdx` stores `LifeSpan = 0.0` in its RIBB chunk (invisible literally), we use
  `0.25 s`, matching the `0.30 s` sword trails on other WC3 map sword heroes.
- 2026-11-29 — Unified presentation time scaling (`ViewClock`, `VfxPlayer.UnitClockResolver`,
  `Effect.BindClock`, `SceneModelObject.UnitTimeScale`, `Assets/Fbt/View/Map/Shaders/FbtMapCommon.hlsl`):
  matching Dota's ParticleRegistry + SimulationClock, every gameplay `.vpcf` and WC3 `.mdx`
  effect binds its clock owner id via `Effect.BindClock` so one-shots, looping effects, and
  lingering `Effect.Stop` endcaps / `.mdx` Death sequences all track dynamic `Unit.TimeScale`,
  `Simulation.GlobalTimeScale`, `AttackClock`, and `Unit.ResourceGainMultiplier` changes without GC
  allocations or stale `Unit` references across predicted/remote switches. `SceneModelObject`
  divides `AnimationState.speed` by `SceneModelObject.UnitTimeScale` to avoid `TimeScale²` double
  scaling in `RenderModels`. `UnitViews` replaces wall-clock `Time.time` deadlines with remaining
  unit-clock timers (`Entry.ActionRemaining`, `Entry.KiritsuguHideRemaining`), updates active action
  and `UnitViews.PlayOut` clip speeds, crossfades (`ViewClock.ScaledCrossFade`), unit-clock walk thresholds,
  and bullet-time 3D combat audio (`ViewClock.ApplyBulletTimeAudio`: gentle `[0.82..1.0]` pitch + logarithmic
  `AudioLowPassFilter` muffle down to `1500 Hz`, isolated on a child `"Audio"` object away from 2D combo music)
  every frame; `FollowCamera` uses `Time.unscaledDeltaTime` for viewer follow/occluder fade responsiveness
  while scaling 60 Hz camera shake, `MapSky` transitions, and monotonic `_FbtMapTime` map foliage/water shaders
  by `ViewClock.GlobalTimeScale`. (Rejected: raw `AudioSource.pitch = scale` — drops voices/slashes by 2+
  octaves into a demonic growl at `0.20x`.)
- 2026-11-29 — Overhead health bars & MOBA-fighting match systems:
  - **Overhead HP bars (`UnitBars`, `Assets/Fbt/View/Resources/Hud/GameHud.uss`)**: position bars via
    `left`/`top` instead of inline `translate` so USS `translate: -50% -100%` centers each plate above
    head height without colliding with stun/status badges; render hero/master/ward tiers on `GradientBar`.
  - **Lobby, Draft, Pause & Reconnect (`GameNet`, `Assets/Fbt/Net/GameNet.Lobby.cs`, `MatchMenu`,
    `Assets/Fbt/View/MatchMenu.Lobby.cs`)**: keep 1-click solo `GameNet.StartQuickPlay` alongside a
    connected pre-match room (`LobbyPhase.PreMatch`: Blue/Red/Spectator slots + Ready) and two-stage
    draft (`LobbyPhase.DraftHero` 30 s with unique Servant rule from `hero_pick.lua`, then
    `LobbyPhase.DraftMaster` 45 s allowing duplicate Masters, masking unconfirmed enemy picks on the
    wire). A session-persistent `ClientHelloBroadcast.ClientToken` (`Guid`) rebinds a dropped player
    to their surviving Hero/Master on reconnect; disconnects during an active match auto-set
    server-authoritative `Simulation.Paused` (`ActionBinding.PauseMatch`, default F9), while
    `Simulation.Rematch` and `GameNet.RequestReturnToDraft` advance `SnapshotBroadcast.MatchEpoch` so
    clients reset prediction cleanly without reconnecting.
  - **Buy-Time, Scoreboard & Kill Feed (`RoundState.InBuyPhase`, `RoundEndReason`,
    `SimEventKind.HeroKilled`, `ScoreboardPanel`)**: 5 s `RoundState.DefaultBuyTime` opens economy
    (Base Shop, Stash, Holy Grail, Black Market) and clamps base movement inside
    `RoundState.BaseShopRadius` while blocking casts, active items, Combat Boost blinks, and ward
    attacks until combat begins (default `buyTime = 0` in `Simulation.StartMatch` preserves existing
    unit tests). `ActionBinding.Scoreboard` defaults to backquote (`Key.Backquote`, since Tab cycles
    Hero/Master) with tap-to-toggle / hold-to-peek and caches enemy inventories only while
    `Simulation.IsVisibleToTeam` is true so fogged purchases never leak.
  - **Map Line of Sight, Visual Fog of War & Model Status FX (`MapNavGrid.NavSightBlocked`,
    `MapNavGrid.CliffSightHeight`, `MapNavGrid.HasLineOfSight`, `MapNavGrid.StampSightMask`,
    `Simulation.HasTeamSight`, `FogOfWarView`, `HoverOutlineRenderFeature`,
    `Assets/Fbt/View/HoverOutline.shader`, `Assets/Fbt/View/UnitViews.StatusFx.cs`)**: `FuyukiNavBaker`
    separates walkability (`16..96` u) from sight blockers, stamping `MapNavGrid.NavSightBlocked` only
    on tall opaque structures (`>= 2.2` m `o_*` / `MapSurfaceRole.IsOccluder` walls spanning `[g + 125,
    g + 175]`, excluding `River` railings/parapets, `Relief` retaining walls, cars, poles, gates, and
    roof eaves) so Mion River crossings and high-ground cliff lips stay open. Amanatides-Woo DDA enforces
    discrete `128` u cliffs via `MapNavGrid.CliffSightHeight` (`118` u, keeping gentle paved ramps and the
    arched stone bridge visible instead of `MaxStepHeight = 48` u), `closeMelee` (`<= 150` u) before
    endpoint `MapNavGrid.NavSightBlocked`, `2x2` `MapNavGrid.NavTree` trunk escape when standing inside a
    tree patch, `ItemId.WardObserver` (`1600` sight), `ItemId.WardSentry` (`0` sight + `1050` true sight
    requiring team vision), and unobstructed `RoundState.ZoneCenter` (`1200`) / allied base shop vision.
    `FogOfWarView` smoothly fades a bilinear `TextureFormat.R8` visibility map (`MapNavGrid.StampSightMask` /
    `MapNavGrid.StampCircleMask`, lighting front wall/tree faces) rendered onto opaques via Pass 3
    ("FogOfWarOverlay" depth reconstruction) in `Assets/Fbt/View/HoverOutline.shader`, onto transparent
    water via `#if defined(_SURFACE_TYPE_TRANSPARENT)` in `Assets/Fbt/View/Map/Shaders/FbtMapCommon.hlsl`,
    and onto `HudMinimap`, while enemy projectiles in fog set `Effect.Hidden`. Because imported hero
    `Universal Render Pipeline/Lit` materials are opaque with `_EMISSION` disabled, Hit-Flash (`0.12` s
    white on `Unit.LastDamagedTick`), Invulnerable/Anti-Stun gold aura, Stun/Silence rim, and Stealth rim
    render via Pass 2 ("UnitStatusOverlay" with MSAA-safe depth test) in `Assets/Fbt/View/HoverOutline.shader`.
  - **Smart Training Dummy & Hitboxes (`TrainingDummyState`, `Simulation.Dummy`, `GameNet.ShowHitboxes`,
    `Assets/Fbt/View/GameHud.Overlays.cs`)**: F10 training tools configure auto-facing, persistent
    `DummyDefenseMode` (`DummyDefenseMode.Block`/`DummyDefenseMode.Parry`, LVL 1–5, 180°/360°), 2.0 s
    unstunned auto-heal, combo/DPS telemetry, and live world projection of unit hurtboxes, dash sweeps,
    projectiles, and cast sectors/AoEs.
  - **Windows x64 IL2CPP build (`ProjectSettings/EditorBuildSettings.asset`,
    `ProjectSettings/ProjectSettings.asset`, `Assets/link.xml`)**: ship `Assets/Scenes/Fuyuki.unity`
    as scene `0` on IL2CPP (Release, OptimizeSpeed) for native C++ vectorization of `Fbt.Core`
    and `Fbt.Vfx` worker loops; `Assets/link.xml` preserves `ScriptableRenderer.rendererFeatures` so
    UnityLinker does not strip runtime SSAO toggling in `GameSettings`.
- 2026-11-29 — Terrain interaction for Zenitsu lightning dashes and Len cat dash (`Assets/Fbt/Core/SimulationDash.cs`,
  `Assets/Fbt/Core/Heroes/ZenitsuE.cs`, `Assets/Fbt/Core/Masters/MasterLen.cs`, `Assets/Fbt/Core/Modifier.cs`):
  - Let all Zenitsu lightning dashes (`ZenitsuChargedDash`, `ZenitsuF`, `ZenitsuComboDash`) pass through
    obstacles during flight, then settle onto the nearest walkable cell via `MapNavGrid.NearestFree` when
    the dash ends (plus settling a dragged `ZenitsuE` victim on interrupt) so neither hero can get stuck
    inside buildings or outside the arena.
  - Keep ordinary ground dashes stopping on `MapNavGrid.TraceSegment`, but let `LenCatDash` slide along
    walls/corners for its full dash duration (shifting `DashState.Destination` by the deflected offset so
    heading stays constant and prediction matches snapshots without schema changes), and advance follow-up
    clone positions (`LenCatDash.Trap2Position`/`LenCatDash.Trap3Position`) and `LenJuggleModifier` along the same wall-slide
    path so clones and juggled victims follow Len's dash instead of spawning inside buildings.
- 2026-11-29 — World LMB unit selection & read-only foreign unit inspection (`PlayerInput`,
  `HeroPanel`, `GameHud`, `UnitViews`):
  - Decouple world LMB unit picking from `GameNet.CanPreview` and `PlayerInput.ControllingMaster`: clicking own
    hero switches control back to hero (`PlayerInput.SetControllingMaster`), clicking own active
    master switches to master, clicking any other visible unit inspects it in `HeroPanel` without
    losing hero/master control (`PlayerInput.InspectedUnitId`), and clicking empty ground or pressing
    Escape / F1 / F2 / Tab exits inspection. Solo-preview hero switching remains on `DuelTopBar` and
    `MatchMenu` (F10).
  - Read-only inspection in `HeroPanel` stays open even if the inspected enemy enters fog of war,
    turns invisible, or dies so the player can keep reading enemy abilities (matching MOBA UX), while
    freezing last-seen HP/stats/items and hiding live buffs, resource bars, and enemy cooldowns
    (outside `GameNet.CanPreview`) to prevent fog leaks. Clicking enemy/ally cards on `DuelTopBar` in
    real matches (when `GameNet.CanPreview` is false) also opens inspection.
- 2026-11-29 — Hero melee auto-attack (`Unit.AttackSwingRemaining`, `Unit.LastAttackTick`,
  `Simulation.HeroAttackInterval`, `Simulation.HeroAttackPoint`, `PlayerInput`, `UnitViews`):
  - Extend the existing `Order.AttackUnit` / `Unit.AttackWardId` attack path to enemy heroes, active
    masters, and decoys alongside wards: `1.5` s fixed attack rate (matching Dota
    modifier_disable_hero_attacks), `0.35` s melee windup (attack_1/attack_2 alternating clips),
    `200` u melee range, `Unit.Agility` damage, invisibility break on swing start, and windup cancel
    without cooldown loss on move/cast. Triggered by RMB on an enemy or `Order.AttackMove` (after
    `CombatBoostModifier` blink priority), with no idle auto-acquire so invisibility and spacing stay
    under player control.
