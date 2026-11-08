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
  `Simulation.Apply` with an `Order`.
- Damage and modifiers are authority-only: `Simulation.ApplyDamage` and
  `Simulation.ApplyModifier` do nothing when `Simulation.IsAuthority` is false (client
  mirror). Movement, casts and dashes run on both sides.
- Snapshot state is plain data on `Unit`, `Ability`, `DashState` and `Modifier`: no
  delegates; other units are referenced by id.
- New state on a unit, ability, dash or modifier: write and read it in
  `Simulation.WriteState` and `Simulation.ReadState`, in the same order. The test
  Snapshot_RoundTripsFullState must stay green.
- New modifier class: register it in `ModifierTypes`. Registration order is the network
  id: append only.
- New ability: subclass `Ability`, override `Ability.Execute` (and `Ability.OnDashHit` for
  dashes). Starting abilities per unit come from `Loadouts`. Numbers are properties until
  hero JSON (roadmap step 6).
- `Simulation.ReadState` validates every count and index: the bytes come from the network.
- Per-unit step order: modifiers → cooldowns → stun → dash → cast → movement; units in
  spawn order. Changing it changes gameplay: cover the change with a test.
