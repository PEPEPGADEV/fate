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
| `Fbt.Tools` | Core (editor only) | Importers and converters |
| `Fbt.Core.Tests` | Core | EditMode tests |

Code is in `Assets/Fbt`, one folder and asmdef per assembly.

## Simulation (`Assets/Fbt/Core`)

- `Simulation` is the world. Fixed tick `Simulation.TickRate` (60 Hz). Entry points:
  `Simulation.Spawn`, `Simulation.Apply`, `Simulation.IssueMove`, `Simulation.IssueCast`,
  `Simulation.StartDash`, `Simulation.ApplyDamage`, `Simulation.ApplyModifier`,
  `Simulation.UnitsInRadius`, `Simulation.Step`.
- Units: distances in game units (100 = 1 m), durations and speeds in simulated seconds.
- Unit clock: each timer is a remaining value reduced by `Simulation.TickDt` ×
  `Unit.TimeScale`, so a scale change never makes a running timer jump. Scale is clamped
  to ≥ 0.0001; NaN or infinity throws. One clock per unit; per-channel scales (cast, dash,
  cooldown, as in the source) are added when a hero needs them.
- Input: an `Order` (move, or cast by ability index at a point) through
  `Simulation.Apply`, which rejects NaN/∞ and bad indexes. A dead, stunned, casting or
  dashing unit drops orders (the source buffers them; not built).
- Movement: straight line to `Unit.MoveTarget` at `Unit.MoveSpeed`. No pathing or
  collision yet.
- Cast: one at a time. Completion starts the full cooldown, then `Ability.Execute`.
  `Ability.CastTime` of 0 executes at once. Stun interrupts a cast: no effect, full
  cooldown (source rule).
- Dash (`DashState`): straight line to a point; ends on arrival, stun or death; calls
  `Ability.OnDashHit` once per enemy; hit test at the end of each step. `LinearDash` is the
  first dash ability (instant, capped at `LinearDash.Range`).
- Modifiers: `Modifier` with `Modifier.Remaining` on the parent's clock. Re-applying the
  same type from the same caster keeps the later deadline. `StunModifier` exists;
  `ModifierTypes` gives each class its network id.
- Damage: `Simulation.ApplyDamage` returns damage dealt. At 0 HP the unit dies: modifiers,
  cast, dash and move order are cleared; dead units are skipped by the step and targeting.
  No damage types, armor or invulnerability yet.
- `Loadouts`: abilities a unit spawns with, by key; the key travels in snapshots.
  Hardcoded until hero JSON.
- Mirror mode: `Simulation.IsAuthority` false never applies damage or modifiers.
- Snapshots: `Simulation.WriteState` and `Simulation.ReadState`, full world as bytes.

## Netcode math (`Assets/Fbt/Core`, client and server)

- `ServerInputQueue`, one per player: applies exactly one `InputFrame` per server tick
  before the step; a backlog over `ServerInputQueue.MaxQueued` is applied at once.
  `ServerInputQueue.LastApplied` is the ack sent with each snapshot.
- `ClientPrediction`: mirror world. `ClientPrediction.Tick` applies the own order and steps
  the whole world. `ClientPrediction.OnSnapshot` restores the server state, raises
  `ClientPrediction.Restored`, drops acked frames and replays the rest.
  `ClientPrediction.LastResimMs` measures the replay.
- Timeline offset: the client runs ahead of the server by the number of server ticks that
  had no input frame. It settles at one trip after connecting. Later input jitter shifts it
  by a tick at a time; that shows as a small smoothed correction of the own unit.
- `VisualSmoothing`: own unit drawing. Positions sampled per client tick and blended by
  tick fraction; a correction keeps the visual in place and fades out; large ones snap.
- `RemoteInterpolation`: drawing of other units from server snapshots, in the past by
  `RemoteInterpolation.DelayTicks`. The delay follows the measured spread of snapshot
  arrival (about one tick on a clean link), grows at once and shrinks slowly. No
  extrapolation.

## Network (`Assets/Fbt/Net`)

`GameNet` sits on the Network scene object next to FishNet's `NetworkManager` and sets
the tick rate from `Simulation.TickRate`.

| Broadcast | Direction | Content |
|---|---|---|
| `InputBroadcast` | client → server, every tick | seq, order kind, point, ability index |
| `SnapshotBroadcast` | server → each client, every tick | full state, ack, own unit id |

- Server tick: queues → `Simulation.Step` → snapshot to every authenticated connection
  (reliable channel). A connecting client gets a unit with the proto loadout, one team per
  player.
- Client tick: `ClientPrediction.Tick` with the queued order → send the frame →
  `GameNet.ClientTicked`. After a snapshot: `GameNet.SnapshotApplied`.
- The host runs both halves in one process; its own client takes the same path.

## View prototype (`Assets/Fbt/View`)

On the Game View scene object:

- `UnitViews`: one instance of its model per unit (Ikki for all, for now). Own unit
  through `VisualSmoothing`, others through `RemoteInterpolation`. Faces the direction
  of drawn motion; clip by state: death, dash (spell_one), run above a drawn speed,
  stand. A ground ring per unit: green own, red enemy, yellow stunned, gray dead.
  `UnitViews.Own` is the drawn own unit.
- `Bodygroups`: on each instance, receives clip events and shows or hides mesh nodes.
- `FollowCamera` (on Main Camera): keeps its scene offset and follows `UnitViews.Own`
  with a short smoothing.
- `PlayerInput`: hold right mouse to move, Q to dash toward the cursor.
- `ConnectionHud`: IMGUI Host / Join / Stop, pending inputs, resim time, others' delay.
- `WorldScale`: simulation ↔ Unity coordinates.

## Models (`Assets/Art`, `Assets/Fbt/Tools/Editor`)

One folder per hero under `Assets/Art/Heroes` (Ikki, Zenitsu, Nanaya, Cunzheng), each
with the FBX, .vmdl, .vmat and .png copied from the addon. `VmdlModelImporter` imports:

- An FBX with a same-named .vmdl: game units (1 cm) times `VmdlModel.Scale`, FBX cameras
  and lights skipped, legacy clips cut from the vmdl frame ranges at 30 fps, bodygroup
  events on the clips, nodes outside the default mesh hidden, URP Lit materials with the
  vmat's TextureColor. Clips the vmdl takes
  from other FBX in the folder are added to the model's Animation.
- An animation-only FBX (no own .vmdl): the vmdl in its folder that names it as a clip
  source; only those clips are cut. Clips with end_frame -1 are skipped.

Parsing is in Core: `Kv3` (KV3 text) and `VmdlModel`. Attachments and hitboxes in the
vmdl are not read yet.

## Data

Heroes and abilities: JSON (format to be designed with the first hero), imported from
the Dota KV.

## VFX

Draft idea only. Before roadmap step 5, agree the particle system design with the user.
Direction: own particle runtime with two front-ends, Dota .vpcf (operator graph) and WC3
MDX (ParticleEmitter2, RibbonEmitter, animated geosets), over a shared core of particle
buffers, sprite/trail/model renderers, blend modes and attachments.
