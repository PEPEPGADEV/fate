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
- **Extension & anti-duplication**:
  - Check `docs/API_INDEX.md` (`Simulation`, `Unit`, `Ability`, `Modifier`, `MapNavGrid`, `SimEventKind`) first.
  - Shared `Fbt.Core` files outside registries (`Loadouts`, `TalentCatalog`, `ItemCatalog`, `ModifierTypes`) must NEVER
    reference concrete hero classes (`Ikki*`, `Zenitsu*`, `Vespa*`, `LiShuwen*`) or cross-couple heroes (`DocsFreshnessTests` enforced).
    Put reusable combat contracts on `Ability`/`Modifier` (named by mechanic, never per-skill) and use narrow role interfaces (`I*`) for rare 1–2-skill mechanics instead of bloating `Ability.cs` with one-off virtual flags.
  - For one-shot View cues, emit `SimEvent` (`Simulation.EmitEvent`) instead of adding serialized `*Seq` or `Last*Tick` counters.
  - Split large classes via `partial` or dedicated types; aim for ~700–800 lines per `.cs` file (hard cap 1200 in `DocsFreshnessTests`; avoid line-cramming or artificial splits).
- Step order: time scales, dash/projectile tick resets, passive & item cooldowns, `Ability.StepAlways`,
  dead-unit `Ability.StepWhileDead` + `Modifier.SurvivesDeath`; live units in spawn order (StepUnit:
  modifiers, cooldowns, lock, knockback, stun, turn, dash/cast/move/attack); projectiles, watched attacks,
  clashes, projectile/dash ends, `Ability.FollowAfterDashes`, round, training dummy, history. Changing order changes gameplay: add a test.
- Ability hooks run on the client mirror too: any state change outside authority-only helpers must be deterministic.
  Never call `Simulation.Spawn` when `!Simulation.IsAuthority`; clear `Unit.BufferedOrders` on loadout/round resets.
- Combat & status invariants:
  - Notify `IkkiT` of cast start before start hook/effect (delayed second hits tick outside StepUnit); `IkkiFF` windup sets slow immunity before `IkkiD` checks it, preserves F on windup interrupt, and ticks miss hold while stunned.
  - Clear `Unit.IsDirectOnly` on `DashEnd.Collide` (keeping `DashEnd.Parried` for deflecting dashes) so winning projectiles hit clashed dashers same-tick.
  - Equal-LVL collisions emit `SimEventKind.AttackClash`; higher-LVL defeating lower-LVL emits `SimEventKind.DefensePierced`.
  - Strong-dispelling the last `ZenitsuD` mark during `ZenitsuD.Finishing` must clear `ZenitsuD.Finishing`; `Unit.ArePassivesDisabled` gates passive procs/marks (`IkkiD`, `ZenitsuD`, `VespaD`). Zenitsu + Len charge-cancel-refund is intentional.
