---
trigger: glob
globs: "**/Assets/Fbt/Core/**"
---
# Fbt.Core rules

- Pure C#: no UnityEngine (`noEngineReferences`). Math is float with `System.Numerics.Vector2`.
- Distances are game units (100 = 1 m); durations/speeds are simulated seconds via `Simulation.TickDt`.
  Timers store remaining seconds reduced by `Simulation.TickDt * Unit.TimeScale`; never read a wall clock.
- State changes go through `Simulation`. Player input enters only via `Simulation.Apply` with `Order`
  (or `InputFrame`, setting `Unit.ViewLag`).
- Hit tests against other units read `Simulation.SeenPosition` (lag compensation), never `Unit.Position`.
  Caster's own position, defense state, and facing stay current.
- Damage, modifiers, defenses, and enemy knockbacks are authority-only (`Simulation.ApplyDamage`,
  `Simulation.ApplyModifier`, `Simulation.ApplyDefense` no-op when `Simulation.IsAuthority` is false;
  `Simulation.ApplyKnockback` predicts only self-knockbacks where `target == caster`).
  Movement, casts, dashes, facing, and post-cast lock run on both sides.
- Snapshot state is plain data on `Unit`, `Ability`, `DashState`, and `Modifier` (no delegates; unit refs by id).
  Serialize new state in `Simulation.WriteState` and `Simulation.ReadState` in identical order
  (`SyncTests.Snapshot_RoundTripsFullState` must stay green), validating every count/index on read.
- New modifier: register append-only in `ModifierTypes` (index = network id); override `Modifier.Write`/`Modifier.Read`.
- New ability: subclass `Ability`, override `Ability.Execute` (`Ability.OnDashHit` for dashes), wire in `Loadouts`,
  and load KV numbers via `HeroData` (`Assets/Data/Resources/npc` `.kv.txt`).
- Step order: time scales, dash/projectile tick resets, passive & item cooldowns, `Ability.StepAlways`,
  dead-unit `Ability.StepWhileDead` + `Modifier.SurvivesDeath`; live units in spawn order (StepUnit:
  modifiers, cooldowns, lock, knockback, stun, turn, dash/cast/move/attack); projectiles, watched attacks,
  clashes, projectile/dash ends, `Ability.FollowAfterDashes`, round, training dummy, history. Changing order changes gameplay: add a test.
- Ability hooks run on the client mirror too: any state change outside authority-only helpers must be deterministic.
- Notify T of cast start after registering it but before start hook/effect; T's delayed second hits
  survive cancellation/death and tick outside StepUnit.
- F-F windup sets slow immunity at dash creation before D checks it; windup interruption preserves F,
  every strike-stage end spends F, and its miss hold ticks while stunned.
- Check `docs/API_INDEX.md` (`Simulation`, `Unit`, `Ability`, `MapNavGrid`, `ItemCatalog`, `RoundState`)
  before adding helpers. Split large classes into `partial` files (`SimulationOrders.cs`,
  `SimulationCombat.cs`, `SimulationMasters.cs`); keep `.cs` files ≤ 800 lines (target ≤ 700).
- Dash direct-only checks (`Unit.IsDirectOnly`) must clear on `DashEnd.Collide` (keeping `DashEnd.Parried`
  for deflecting dashes) so winning projectiles hit clashed dashers on the same tick.
- Never call `Simulation.Spawn` when `!Simulation.IsAuthority` (mirrors must wait for server snapshots or
  `Simulation.ReadState` fails with bad unit count); clear `Unit.BufferedOrders` on loadout/round resets.
  Zenitsu + Master Len charge-cancel-refund is an intentional synergy.
- Equal-LVL collisions emit `SimEventKind.AttackClash`; higher-LVL defeating lower-LVL emits
  `SimEventKind.DefensePierced` (never `SimEventKind.AttackClash`).
- Strong-dispelling the last `ZenitsuD` mark during `ZenitsuD.Finishing` must clear `ZenitsuD.Finishing` (or
  `Simulation.ReadState` rejects the snapshot); `Unit.ArePassivesDisabled` (Kiritsugu break) must gate
  passive procs/marks (`IkkiD`, `ZenitsuD`, `VespaD`).
