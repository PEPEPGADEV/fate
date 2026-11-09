---
paths:
  - "Assets/Fbt/Core/**"
---

# Fbt.Core rules

- Pure C#: no UnityEngine (the asmdef has noEngineReferences). Math is float with
  System.Numerics.Vector2.
- Distances are game units (100 = 1 m). Durations and speeds are in simulated seconds.
  Gameplay code never counts ticks; per-tick amounts come from `Simulation.TickDt`.
- Every timer is a remaining value reduced each step by `Simulation.TickDt` times the
  unit's `Unit.TimeScale`. Never read a wall clock.
- All state changes go through `Simulation`. Player input enters only through
  `Simulation.Apply` with an `Order` (or an `InputFrame`, which also sets `Unit.ViewLag`).
- A hit test of an ability against other units reads their position through
  `Simulation.SeenPosition` (lag compensation), never `Unit.Position` directly. The caster's own
  position, defense state and facing stay current.
- Damage, modifiers, defenses and knockbacks are authority-only: `Simulation.ApplyDamage`,
  `Simulation.ApplyModifier`, `Simulation.ApplyDefense` and `Simulation.ApplyKnockback` do
  nothing when `Simulation.IsAuthority` is false (client mirror). Movement, casts, dashes,
  facing and the caster's own post-cast lock run on both sides.
- Snapshot state is plain data on `Unit`, `Ability`, `DashState` and `Modifier`: no
  delegates; other units are referenced by id.
- New state on a unit, ability, dash or modifier: write and read it in
  `Simulation.WriteState` and `Simulation.ReadState`, in the same order. The test
  Snapshot_RoundTripsFullState must stay green.
- New modifier class: register it in `ModifierTypes`. Registration order is the network
  id: append only.
- New ability: subclass `Ability`, override `Ability.Execute` (and `Ability.OnDashHit` for
  dashes). Starting abilities per unit come from `Loadouts`. Numbers come from the addon's
  npc KV through `HeroData` (copied to Assets/Data/Resources/npc as .kv.txt; tests load the
  same files from disk), set on the ability's properties by a FromData factory.
- Modifiers with their own state override `Modifier.Write` and `Modifier.Read`.
- `Simulation.ReadState` validates every count and index: the bytes come from the network.
- Step order: dash tick reset; per unit in spawn order: modifiers, cooldowns, lock,
  knockback, stun, turn, then dash move or cast or movement; then dash clashes; then dash
  hits and ends (SimulationDash.cs); then projectiles (SimulationProjectile.cs). Changing it changes gameplay: cover it with a test.
- Ability hooks run on the client mirror too: a hook that changes state other than through
  the authority-only calls is predicted, so it must be deterministic.
