# Fbt.Core rules
Scope: `Assets/Fbt/Core`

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
<!-- Created by ChatGPT/Codex: D observes movement before collision resolution. -->
- Step order: dash tick reset, passive cooldowns (also on dead units); per unit in spawn
  order: modifiers, cooldowns, lock, knockback, stun, turn, dash move or cast or movement;
  projectile movement, D's watched attacks, dash clashes/hits/ends, projectile ends.
  Changing it changes gameplay: cover it with a test.
- Ability hooks run on the client mirror too: a hook that changes state other than through
  the authority-only calls is predicted, so it must be deterministic.
<!-- Created by ChatGPT/Codex. -->
- Notify T of a cast start after registering it but before its start hook/effect. A reaction
  can interrupt preparation; ordinary zero-time casts still execute after listeners.
  T's delayed second hits survive sequence cancellation/death and tick outside StepUnit.
<!-- Created by ChatGPT/Codex. -->
- F-F windup must set slow immunity at dash creation, before D checks it. Windup interruption
  preserves F; every strike-stage end spends F. Its miss hold ticks while stunned.
- Before adding Core helpers, check `docs/API_INDEX.md` (`Simulation`, `Unit`, `Ability`,
  `MapNavGrid`, `ItemCatalog`, `RoundState`). `Simulation` splits into partial files
  (SimulationOrders.cs, SimulationCombat.cs, SimulationMasters.cs); keep files ≤ 700 lines.
