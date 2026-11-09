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
  2 × magnitude game units, a new one every frame, own player only (FollowCamera.Shake).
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
  rate 1.75 (Dota: E2 0.22, pauses 0.1, rates 2). F's effects are the user's own Unity
  particles; the view has empty hooks (`AbilityVisual.BoostEffect`, `AbilityVisual.BlinkEffect`).
  Attack-move is its own order kind (`OrderKind.AttackMove`, A + left click), a plain move
  while nothing consumes it. F-F is not ported (relic item only). Stats from buffs come from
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
  late still blocks. The position history (14 per unit) is in snapshots, so the client predicts
  its own hits exactly; about +112 bytes per unit per snapshot. (Client-side hit claims: open to
  cheating, two truths. No compensation: at 100 ms every dash at a moving target misses by ~0.5 m
  per 300 u/s. Rewinding dash clashes too: both dashers are in the present for each other.)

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
- 2026-11-09 — Local Host VFX inspection slows Unity time and FishNet's tick frequency
  together through the existing HUD. Simulation steps and per-unit clocks stay unchanged,
  so Ikki E keeps its original trajectory and particle parameters. Restricted to one
  connection because FishNet does not synchronize runtime tick-rate changes; normal speed
  is restored when another player joins, the host stops, or the HUD is disabled.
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
