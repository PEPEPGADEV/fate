# Architecture

What exists now, per system. No history: reasons and rejected options are in
docs/DECISIONS.md, layer contracts and traps in .claude/rules/. Update the section you
change in the same task. Numbers that live in code constants are named here, not copied.

## Layers

| Assembly | References | Purpose |
|---|---|---|
| `Fbt.Core` | none (noEngineReferences) | Simulation, snapshots, prediction math |
| `Fbt.Net` | Core, FishNet | Transport glue: tick, connections, broadcasts |
| `Fbt.View` | Core, Net, FishNet, Input System | Presentation and input |
| `Fbt.Vfx` | Core (noEngineReferences) | Particle runtime for Source 2 effects |
| `Fbt.Tools` | Core, Vfx, View (editor only) | Importers, converters, inspectors |
| `Fbt.Core.Tests` | Core | EditMode tests |

Code is in `Assets/Fbt`, one folder and asmdef per assembly.

## Simulation (`Assets/Fbt/Core`)

- `Simulation` is the world. Fixed tick `Simulation.TickRate` (60 Hz). Entry points:
  `Simulation.Spawn`, `Simulation.Apply`, `Simulation.IssueMove`, `Simulation.IssueCast`,
  `Simulation.StartDash`, `Simulation.LaunchProjectile`, `Simulation.ApplyDamage`, `Simulation.ApplyModifier`,
  `Simulation.ApplyKnockback`, `Simulation.ApplyDefense`, `Simulation.ResolveDefense`,
  `Simulation.UnitsInRadius`, `Simulation.Step`.
- Units: distances in game units (100 = 1 m), durations and speeds in simulated seconds.
- Unit clock: each timer is a remaining value reduced by `Simulation.TickDt` ×
  `Unit.TimeScale`, so a scale change never makes a running timer jump. Scale is clamped
  to ≥ 0.0001; NaN or infinity throws. One clock per unit; per-channel scales (cast, dash,
  cooldown, as in the source) are added when a hero needs them.
- Input: an `Order` (move, attack-move, or cast by ability index at a point) through
  `Simulation.Apply`, which rejects NaN/∞ and bad indexes. A dead, stunned, casting,
  dashing or post-cast-locked (`Unit.LockRemaining`) unit drops orders (the source buffers
  them; not built). An order for a slot casts its `Ability.ActiveForm` (Lua spellbook
  swaps: Ikki's E slot casts the recast while the marker flies); `Ability.CanCast` adds
  conditions. `Simulation.IssueAttackMove` is a move unless Ikki's Combat Boost blinks
  (no auto-attacks yet).
- Movement: straight line to `Unit.MoveTarget` at `Unit.CurrentMoveSpeed` (the highest
  `Modifier.MoveSpeedAbsolute`, else `Unit.MoveSpeed`). No pathing or
  collision yet. `Unit.Facing` turns toward `Unit.FacingGoal` (the move direction; a dash
  faces at once) at `Unit.TurnRate`, Dota's radians per 0.03 s; not while stunned; a cast
  freezes it at its start (WC3). Units
  move while still turning (Dota waits).
- Knockback (`KnockbackState`): a linear push over a duration of its caster's clock, also
  while stunned; a running dash goes on. `Simulation.ApplyKnockback`.
- Defense (`DefenseModifier`, Lua CustomDefense regular slot): LVL, frontal arc, parry kind,
  the ability that gave it (`DefenseModifier.SourceAbility`). `Simulation.ResolveDefense`
  returns `DefenseResult`: outside the arc or LVL 0 no defense, attack LVL at most the
  defense's blocked (or parried with `Simulation.DeflectNormal`, then the source hears
  `Ability.OnDefenseParried`), stronger pierced and the defense ends.
  `Simulation.RemoveDefense` ends one given by an ability.
- Cast events: `Unit.LastCastTick` / `Unit.LastExecuteTick` with their ability indexes,
  `Unit.LastDashEndTick` with `Unit.LastDashEnd`, `Unit.LastParriedTick`,
  `Unit.LastBlinkTick` with `Unit.LastBlinkFrom`; in snapshots, for
  the view's clips and effects.
- Cast: one at a time. `Ability.OnCastStart` at the start; completion starts the full
  cooldown, then `Ability.Execute`. The cast lasts `Ability.CastTimeFor` the caster
  (`Ability.CastTime` unless a buff shortens it); 0 executes at once.
  `Simulation.CompleteCast` finishes one early. Stun interrupts a cast: no effect, full
  cooldown (source rule), `Ability.OnCastInterrupted`. `Simulation.Wtf` (test mode, in
  snapshots): no cooldown starts.
- Dash (`DashState`, SimulationDash.cs; Lua DashManager and CombatColliderManager): a
  straight line to a point on the dasher's clock, shaped by `DashParams` (duration, side
  and forward hit reach, front-only, collision radius, LVL, stop on hit). Each tick, in
  order: every dash moves inside its unit's step; enemy dashes that touch this tick
  (`Simulation.ContactTime`) clash by LVL, the lower (both when equal) stopping at the
  contact; then each moved dash tests the units along its segment, nearest first: a
  defense may block it or deflect it (the route mirrored aside, now hitting both teams but
  the defender), else `Ability.OnDashHit`, and `DashParams.StopOnHit` ends it at the
  contact. The end (`DashEnd`) calls `Ability.OnDashFinish`. Units have a hull of
  `Simulation.HullRadius`. `LinearDash` is the prototype's dash.
- Projectile (`Projectile`, SimulationProjectile.cs; Lua ProjectileManagerEx linear): flies
  straight on its source's clock, optionally slower after a distance
  (`Projectile.SlowAfter`), until its distance or lifetime runs out; moved after the
  dashes, in launch order; dies with its source. `Simulation.ProjectileOf`,
  `Simulation.DestroyProjectile`. No hits, defenses or clashes yet (only Ikki's marker uses it).
- Modifiers: `Modifier` with `Modifier.Remaining` on the parent's clock. Re-applying the
  same type from the same caster keeps the later deadline. `StunModifier`,
  `InvisibleModifier` (ends when its unit starts a cast or deals damage),
  `CombatBoostModifier` exist; `ModifierTypes` gives each class its network id. Stat
  bonuses are modifier properties read live: `Modifier.AgilityBonus` into `Unit.Agility`
  (over `Unit.BaseAgility`), `Modifier.MoveSpeedAbsolute`.
- Damage: `Simulation.ApplyDamage` returns damage dealt. At 0 HP the unit dies: modifiers,
  cast, dash and move order are cleared; dead units are skipped by the step and targeting.
  No damage types, armor or invulnerability yet.
- `Loadouts`: abilities and attributes a unit spawns with, by key (`Loadouts.Ikki`); the key
  travels in snapshots. Numbers come from `HeroData`.
- Heroes: one file per hero under Core/Heroes. `IkkiQ`, `IkkiW`, `IkkiE`, `IkkiEE`, `IkkiF` (Ikki.cs): see docs/ABILITIES.md.
- Mirror mode: `Simulation.IsAuthority` false never applies damage or modifiers.
- Snapshots: `Simulation.WriteState` and `Simulation.ReadState`, full world as bytes.

## Netcode math (`Assets/Fbt/Core`, client and server)

- `ServerInputQueue`, one per player: applies exactly one `InputFrame` per server tick
  before the step; a backlog over `ServerInputQueue.MaxQueued` is applied at once, and one
  that never ran below 2 frames for `ServerInputQueue.DrainWindow` ticks loses a frame (an
  extra one applied), so a lag burst does not stay as input delay.
  `ServerInputQueue.LastApplied` is the ack sent with each snapshot.
- `ClientPrediction`: mirror world. `ClientPrediction.Tick` applies the own order and steps
  the whole world. `ClientPrediction.OnSnapshot` restores the server state, records it in
  `ClientPrediction.Remote`, drops acked frames and replays the rest.
  `ClientPrediction.LastResimMs` measures the replay. Each `InputFrame` carries
  `InputFrame.ViewTick`, the remote render tick when it was made.
- Timeline offset: the client runs ahead of the server by the number of server ticks that
  had no input frame. It settles at one trip after connecting. Later input jitter shifts it
  by a tick at a time; that shows as a small smoothed correction of the own unit.
- `VisualSmoothing`: own unit drawing. Positions sampled per client tick and blended by
  tick fraction; a correction keeps the visual in place and fades out; large ones snap.
- `RemoteInterpolation`: drawing of other units from server snapshots, in the past by
  `RemoteInterpolation.DelayTicks`. The delay follows the measured spread of snapshot
  arrival plus one snapshot interval (`RemoteInterpolation.MinDelayTicks`, about 2.6 ticks
  on a clean link), grows at once and shrinks slowly. No
  extrapolation. `RemoteInterpolation.World` is the received server state at the render tick
  (only moves forward): the view takes everything else about other units from it, so their
  events, clips, facing and projectiles share the timeline of their drawn position.
  One per connection (`ClientPrediction.Remote`), advanced once per frame by `GameNet`.
- Lag compensation (SimulationRewind.cs): `Simulation.Apply` with an `InputFrame` sets
  `Unit.ViewLag` (step tick minus the view tick, clamped to `Simulation.MaxRewindTicks`,
  0.2 s). Hit tests of that unit's abilities (Q/W strike sector, E2 circle, dash hits and the
  defense's deflect side) use `Simulation.SeenPosition`: the target's position that many ticks
  ago, from a per-unit history kept in snapshots, so the mirror predicts the same hits. The
  attacker itself, defense state and facing, and dash-dash clashes stay in the present.

## Network (`Assets/Fbt/Net`)

`GameNet` sits on the Network scene object next to FishNet's `NetworkManager` and sets
the tick rate from `Simulation.TickRate`.

| Broadcast | Direction | Content |
|---|---|---|
| `InputBroadcast` | client → server, every tick | `InputPacket`: the newest unacked frames (seq, order, view tick) |
| `SnapshotBroadcast` | server → each client, every `SnapshotChunks.TicksPerSnapshot` ticks (30 Hz) | one `SnapshotChunks` chunk of the full state, ack, own unit id |

Both go on the unreliable channel (Core/NetPackets.cs). Up: each packet resends up to
`InputPacket.MaxFrames` unacked frames (`ClientPrediction.Pending`), the server queue skips
seqs it has; a loss burst shorter than that loses no input. Down: the state is cut into
chunks that fit the transport's unreliable MTU (FishNet sends a larger unreliable message on
the reliable channel), `SnapshotAssembler` rebuilds them (lost, doubled, reordered, up to
`SnapshotAssembler.MaxPartial` at once) and `ClientPrediction.OnSnapshot` ignores a tick not
newer than the last.

- Server tick: queues → `Simulation.Step` → snapshot chunks to every authenticated
  connection. A connecting client gets an Ikki (`Loadouts.Ikki`, StatusHealth from
  the KV), one team per player. `GameNet` loads `HeroData` from Resources on Awake.
- Client tick: `ClientPrediction.Tick` with the queued order → send the input packet →
  `GameNet.ClientTicked`. After a snapshot is applied: `GameNet.SnapshotApplied`.
- Size: ~310 bytes per hero (Tugboat MTU 1282: one chunk up to 3 heroes, two up to 7).
- The host runs both halves in one process; its own client takes the same path.

## View prototype (`Assets/Fbt/View`)

On the Game View scene object:

- `UnitViews`: one instance of its model per unit (Ikki for all, for now). Own unit
  through `VisualSmoothing` from the predicted mirror; others wholly from
  `RemoteInterpolation.World` (hidden until it has them). Faces `Unit.Facing`
  (only smoothed); clip by state: death, dash (spell_one), run above a drawn speed,
  stand. A new cast (`Unit.LastCastTick`) plays the ability's clip from frame 0 for its
  cast time plus tail, dropped when interrupted; a completion (`Unit.LastExecuteTick`)
  spawns its effect at the drawn unit and may start a dash clip, frozen after a set part
  of the dash; the dash end (`Unit.LastDashEndTick`) resumes it for the recovery or drops
  it, and spawns the hit and finish effects; `Unit.LastParriedTick` the parry burst.
  Effects can follow their unit (CP0 each frame). After its lock an action clip may play on
  until the unit gets an order (WC3 staging); completions can shake the own player's camera
  (`FollowCamera.Shake`). All from `AbilityVisual`, per ability
  type; under Ikki's Combat Boost its `AbilityVisual.Boosted` variant (faster rates, shorter
  pauses). Combat Boost blinks (`Unit.LastBlinkTick`) and the boost itself have effect
  hooks (`AbilityVisual.BlinkEffect`, `AbilityVisual.BoostEffect`), empty until the user's particles exist. Predicted events re-simulate the same ticks, so each shows once. A ground ring per unit: green own, red enemy, yellow stunned, gray dead.
  Projectiles draw their `AbilityVisual.ProjectileEffect` from the world their caster is drawn from; one that
  ran out ends its effect, one removed early drops it. Invisible enemies are not drawn.
  `UnitViews.Own` is the drawn own unit.
- `Bodygroups`: on each instance, receives clip events and shows or hides mesh nodes.
- `FollowCamera` (on Main Camera): keeps its scene offset and follows `UnitViews.Own`
  with a short smoothing; the mouse wheel scales that offset (closer or farther, same angle);
  `FollowCamera.Shake` jitters it (WC3 camera noise).
- `PlayerInput`: hold right mouse to move; `PlayerInput.SlotKeys` (Q W E F) cast the
  ability behind each slot of the own loadout (`Loadouts.Slots`) at the cursor point; A then
  left click attack-moves.
- The game scene (SampleScene) has a `VfxPlayer` for ability effects.
- HUD (UI Toolkit, layout and styles in `Assets/Fbt/View/Resources/Hud`). `GameHud` owns the
  document and the top row (connection, clock, preview badge) and runs three parts each frame:
  - `MatchMenu`: lobby (Host / Join) and the F10 menu: WTF (`GameNet.Wtf`), preview speed
    buttons for a local host alone (`GameNet.PreviewSpeed`), diagnostics, leave.
  - `HeroPanel`: the own hero's portrait and name (`HeroVisual`), state, health, attributes
    with buffs, and one slot per `Loadouts.Slots` entry, built when the loadout changes. A slot
    shows the ability its key casts now (`Simulation.ActiveForm`: E's slot shows the recast);
    icon, name and tooltip text come from its `AbilityVisual` (`AbilityVisual.Icon`,
    `AbilityVisual.Title`, `AbilityVisual.Describe` from the ability's own numbers). Radial
    cooldown mask and green cast reveal are vector-drawn. Labels change only when their value does.
  - `UnitBars`: a health bar over each live unit at its drawn head (`UnitViews.Drawn`),
    green own, red enemy, none for invisible enemies.
  Directional UI navigation is suppressed during combat to keep WASD from opening tooltips;
  Tab focus, pointer hover and menu navigation still work. `PlayerInput` and `FollowCamera`
  use `GameHud.BlocksWorldInput` to stop movement, casts and zoom through the HUD or a menu.
  Panel settings scale with screen width.
- `GameNet.PreviewSpeed`: Unity time and the FishNet tick rate slow together (simulation
  steps and effect motion keep their ratio); back to 1 when `GameNet.CanPreview` ends.
- `WorldScale`: simulation ↔ Unity coordinates.

## Models (`Assets/Art`, `Assets/Fbt/Tools/Editor`)

One folder per hero under `Assets/Art/Heroes` (Ikki, Zenitsu, Nanaya, Cunzheng), each
with the FBX, .vmdl, .vmat and .png copied from the addon. `VmdlModelImporter` imports:

- An FBX with a same-named .vmdl: game units (1 cm) times `VmdlModel.Scale`, FBX cameras
  and lights skipped, legacy clips cut from the vmdl frame ranges at 30 fps, bodygroup
  events on the clips, nodes outside the default mesh hidden, URP Lit materials with the
  vmat's TextureColor, and `ClipFades` with each clip's fade_in_time and fade_out_time
  (`UnitViews` blends a clip switch over the outgoing clip's fade-out). Clips the vmdl takes
  from other FBX in the folder are added to the model's Animation.
- An animation-only FBX (no own .vmdl): the vmdl in its folder that names it as a clip
  source; only those clips are cut. Clips with end_frame -1 are skipped.

- Attachments (`VmdlModel.Attachments`): each becomes an empty child of its parent bone named
  as in the vmdl, so effects find it on any instance (handedness flip: x negated).

Parsing is in Core: `Kv3` (KV3 text) and `VmdlModel`. Hitboxes in the vmdl are not read yet.

## Data

Heroes and abilities: the addon's npc KV files, copied unchanged to
Assets/Data/Resources/npc/heroes/(hero)/ as .kv.txt (TextAsset). `Kv1` parses them,
`HeroData` holds every ability and hero entry; abilities read their AbilityValues.

## VFX

Own CPU particle runtime for Dota .vpcf (WC3 MDX later on the same core). Design and its
reasons: docs/DECISIONS.md.

- Import (`VfxImporter`, menu Fbt/VFX/Import Particles): decompiles the addon's compiled
  particles with Source2Viewer CLI (all in format vpcf66), takes every effect the game
  scripts name plus children, and every texture they use (addon first, else the Dota
  install). Output: `Assets/Art/Vfx/Resources/vfx` by Source path (`.vpcf.txt`, `.png`,
  sprite sheets rebuilt as the vtex atlas plus `.sheet.txt` with the vtex sheet data read
  from the CLI's `--block DATA` dump). Writes `Assets/Art/Vfx/coverage.txt`: unsupported
  classes by number of effects, unsupported input types, fields set in the data but never
  read by the port, missing effects and textures. Rerun after any port change.
- Runtime (`Fbt.Vfx`, Source space: game units, Z up, X forward), a file-by-file port of
  Source2Viewer's particle code: `ParticleSystemDefinition` parses a .vpcf (system settings,
  constants, function lists incl. force generators and constraints, children; disabled and
  out-of-version functions dropped as VRF drops them). `ParticleSystem` is one playing
  instance and runs VRF's simulation loop (`ParticleSystem.Step`: root time scale,
  substeps, first frame, emitters adding particles at creation times inside the step,
  initializers under the behavior-version-below-6 first-writer rule via
  `Initializer.WrittenFields`, kills applied after each operator and sent to children whose
  emitters listen for them, end cap, children with start delays). Child particles bound to a
  parent particle (ParentParticleIndex/Id) are rebound by id after the parent prunes its
  kills, and unbound when that parent is gone. Control points keep their
  previous state; transforms are interpolated to a particle's creation time
  (`TransformInput.AtTime`). `ParticleRandom` addresses draws as VRF does (seed, operator
  offset, particle id). `ParticleBuffer` holds every attribute (all VRF fields) plus each
  particle's initial copy. Inputs: `FloatInput`, `VectorInput`, `AttributeMapping`,
  `TransformInput`; curves use `Curve`. Emitters and pre-emission operators are in
  Functions.cs (with the `Functions` registry), the rest in Initializers.cs, Operators.cs,
  ForceGenerators.cs, Constraints.cs; `Noise` and `NoiseTables` hold Source 2's noise.
  Constraints trace the ground z = 0, the only geometry. `KvAudit` records which fields the
  port reads, for the importer's report.
  Renderers (Renderers.cs, Ribbons.cs, SpriteSheet.cs) port VRF's ParticleFunctionRenderer,
  ParticleSpritecardRenderer and its three spritecard renderers field by field. `SpriteCard`
  holds the shared settings and `TextureLayer` chain (up to 5 layers, gradients baked as
  VRF does); `RenderSprites.Fill`, `RenderTrails.Fill` and `RenderRopes.Fill` write the same
  records VRF uploads (`CardInstance`, `TrailInstance`, `RopeVertex`, Source space, against a
  `RenderContext` camera) and `SpriteCard.Uniforms` fills `SpritecardUniforms`, every uniform
  the VRF shader reads. `SheetCache` resamples sprite sheets into VRF's sheet-cache rows;
  `SpriteSheet` reads the importer's .sheet.txt. Dota's game flags are fixed in code: not
  fogged by default, unsigned blend alpha, clamped layers. `FunctionRenderer` is VRF's
  ParticleFunctionRenderer (scales, colour blend, alpha 2, visibility, sort) under both
  `SpriteCard` and `RenderModels`. `RenderModels` (RenderModels.cs) picks each particle's
  model once at creation (`FunctionRenderer.InitializeParticles`, kept in a
  `ParticleBuffer.AddColumn` column): the model on the input control point
  (`ControlPoint.Model`), the manual selection or a weighted pick from m_ModelList. A
  control point can also carry the live object showing that model (`ControlPoint.ModelObject`,
  an `IParticleModelObject`: scale, playing sequence and rate), read by the model initializers
  (RadiusFromCPObject, InitialSequenceFromModel). A control point moved from outside between
  steps is stamped as changed at the start of the next step, after the age advances
  (`ParticleSystem.ControlPointChangeTime`), so CONTROL_POINT_CHANGE_AGE reads 0 while it
  follows a moving entity. Its
  `RenderModels.Fill` returns one `ModelInstance` per particle (transform, tint, alpha, skin,
  mesh groups, sequence and time, m_MaterialVars values). Models come in through
  `IParticleModel`; `ParticleSystemDefinition.ResolveModels` binds the list paths.
- View (`Assets/Fbt/View/Vfx`): `VfxPlayer` (one per scene) steps effects and, per camera,
  turns their renderers into draws (`VfxPlayer.Collect`): records into structured buffers,
  uniforms into property blocks, effects ordered far to near by sort distance plus
  m_flDepthSortBias, each system before its children, screen-space effects last.
  `VfxRenderFeature` (on the URP renderer assets) issues them after the transparents and asks
  URP for the depth and opaque textures when an effect feathers or refracts. The
  `Fbt/ParticleSpritecard` shader is a port of particle_spritecard.vert/.frag.slang: the vertex
  stage expands records and looks frames up in the sheet cache, the fragment stage composites
  the layers. Particles take VRF's light without a map (ambient 1). `VfxPlayer.Play` sets CP0 only and returns a `VfxPlayer.Effect`; other
  control points stay at the origin until set, as in Dota. `VfxPlayer.SetControlPointValue`
  sets raw numbers the way Lua's SetParticleControl does. Unity (x, y, z) = Source
  (x, z, y) × 0.01.
  Model renderers draw through scene objects, as VRF's model nodes: `VfxModelDrawer` keeps
  pooled copies of each model per system and renderer, places them once a frame (Source
  model space to Unity via `UnityParticleModel.ToSourceLocal`), poses them by sampling the
  legacy clip at the instance time and draws them with the `Fbt/ParticleModel` shader: the
  addon's own override .vmat when imported (hero.vfx alpha-test dissolve driven by a
  material variable, global_lit_simple translucent), else the ghost stand-in; without an
  override, the model's own base maps faded by the particle alpha. Models come
  from Assets/Art through `VfxModelTable` (Resources/vfx/models.asset, written by the
  importer, which also lists models and override materials it could not find).
  `Effect.SetControlPointModel` binds a model prefab to a control point, and optionally a
  scene instance of it as its live object (`SceneModelObject`: scale against the prefab,
  the legacy clip playing with the most weight). After placing a copy, the drawer binds the
  control points `SetControlPointsToModelParticles` gives its particle to the copy's model and
  object (VRF RenderModels.BindControlPoints). With an attachment named, the operator itself
  places those points during the step: it asks the system's `RenderModels` for the particle's
  pose and the model for the attachment there (`IParticleModel.TryAttachment`;
  `UnityParticleModel` samples a hidden copy). Children step after their parent, so their
  first frame and pre-simulation already start on the attachment.
  Child-group operators find children by `ParticleSystemDefinition.GroupId`
  (`ParticleSystem.ChildrenInGroup`).
  `VfxLibrary` loads effects, textures, models and override .vmat from Resources. `VfxPreview` in the VfxPreview
  scene replays one effect for looking at it: CP0 follows the object live, other control
  points are raw values or positions. CP0 and position control points are also markers in
  the Game view, dragged with the left mouse (Shift: height). `VfxPreviewEditor` (Fbt.Tools) adds Scene handles
  for position control points, playback (`VfxPlayer.Paused`, `VfxPlayer.StepFrame`,
  `VfxPlayer.TimeScale`, restart, end cap) and the child tree with live counts and
  on/off toggles (`ParticleSystem.Disabled`). `PreviewOrbitCamera` on the scene's camera:
  fly camera (hold right mouse to look, WASD/QE to move), wheel dollies, middle mouse
  pans, F frames the preview object.
- Not yet: lights, motion-vector sheets, model skins and body groups; ground is z = 0.
