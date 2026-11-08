# Architecture

Status: draft from the first planning chat. Not agreed in detail. Before building
any system described here, discuss its design with the user and confirm it.
Fill each section after it is agreed and built.

## Layers

| Assembly | References | Purpose |
|---|---|---|
| `Fbt.Core` | — (no UnityEngine) | Deterministic simulation |
| `Fbt.Net` | Core, FishNet | Server-authoritative sync, client prediction |
| `Fbt.View` | Core, Net, Unity | Rendering, animation, VFX, UI |
| `Fbt.Tools` | Core (Editor only) | Importers and converters |
| `Fbt.*.Tests` | the tested assembly | EditMode / PlayMode tests |

Built (step 1): folders `Assets/Fbt/{Core,Net,View,Tools/Editor,Tests/Core}`, one
asmdef each. `Fbt.Core` has `noEngineReferences: true`. `Fbt.Net` has no FishNet
reference until step 3. `Fbt.Core.Tests` is EditMode-only.

## Simulation

- Fixed tick: `Simulation.TickRate = 30` (dt = 1/30 s), same as the source server tick.
- All gameplay state lives in Core; View only reads it and plays effects.
- Same inputs → same result. Inputs are recorded for replays and bug repro (not built yet).

Built (step 2), `Assets/Fbt/Core`:

- `Simulation` — owns units; all changes go through it. `Spawn`, `IssueMove`,
  `IssueCast`, `ApplyModifier<T>`, `ApplyDamage`, `UnitsInRadius`, `Step`.
  `Step` updates live units in spawn order: modifiers → cooldowns → stun → cast → movement.
- Unit clock: every duration (cast, cooldown, modifier, movement) is a "remaining
  simulated seconds" value reduced by `TickDt × unit.TimeScale`. Changing the scale
  never makes a running duration jump. Scale is clamped to ≥ 0.0001, NaN/∞ throws.
  One clock per unit; per-channel scales (cast/dash/cooldown) come when a hero needs them.
- Movement: straight line to `MoveTarget` at `MoveSpeed` (distance per simulated second).
  No pathing or collision yet.
- Cast: one at a time. `IssueCast` fails if dead, stunned, already casting, on cooldown
  or the ability is not the unit's. It drops the move order. `CastTime <= 0` executes
  at once. Move orders during a cast are dropped (source buffers them; not built).
  On completion: full cooldown, then `Ability.Execute`. Stun interrupts: no effect,
  full cooldown (source rule).
- `Ability` — base class: `CastTime`, `Cooldown`, `CooldownRemaining`; a subclass
  overrides `Execute(sim, caster, target)`. `CastTarget.At(point)` / `On(unit)` / `None`.
- `Modifier` — `Parent`, `Caster`, `Remaining`, `Stuns`. Re-applying the same type
  from the same caster keeps the later deadline. `StunModifier` is the first one.
- Damage: `ApplyDamage` returns damage dealt; at 0 HP the unit dies: modifiers,
  cast and move order are cleared, it is skipped by `Step` and targeting. No damage
  types, armor or invulnerability yet.

## Systems

<!-- One subsection per system: purpose, public API, contracts with other systems. -->

## Data

- Heroes and abilities: JSON (format TBD), imported from the Dota KV.

## VFX

Draft idea only. Before step 5 of the roadmap, ask the user how the particle
system should work and agree on the design; do not start from this text alone.

- Own particle runtime with two front-ends: Dota `.vpcf` (operator graph) and
  WC3 MDX (ParticleEmitter2, RibbonEmitter, animated geosets). Shared core:
  particle buffers, sprite/trail/model renderers, blend modes, attachments.
