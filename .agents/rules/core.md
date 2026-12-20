---
trigger: glob
globs: "**/Assets/Fbt/Core/**"
---
# Fbt.Core rules

- Pure C#: no UnityEngine (`noEngineReferences`). Math is float with `System.Numerics.Vector2`.
- Distances are game units (100 = 1 m); durations/speeds are simulated seconds via `Simulation.TickDt`.
  Timers store remaining seconds reduced by `Simulation.TickDt * Unit.TimeScale`; never read a wall clock.
- State changes go through `Simulation`. Player input enters only via `Simulation.Apply` with `Order`
  (or `InputFrame`; under the unified server timeline `Unit.ViewLag` stays 0, so `Simulation.SeenPosition`
  resolves directly to live `Unit.Position`).
- Damage, modifiers, defenses, and enemy knockbacks are authority-only (`Simulation.ApplyDamage`,
  `Simulation.ApplyModifier`, `Simulation.ApplyDefense` no-op when `Simulation.IsAuthority` is false;
  `Simulation.ApplyKnockback` predicts only self-knockbacks where `target == caster`).
- Snapshot state is plain data on `Unit`, `Ability`, `DashState`, and `Modifier` (no delegates; unit refs by id).
  Serialize new state in `Simulation.WriteState` and `Simulation.ReadState` in identical order
  (`SyncTests.Snapshot_RoundTripsFullState` must stay green), validating every count/index on read.
- New modifier: register append-only in `ModifierTypes` (index = network id); override `Modifier.Write`/`Modifier.Read`.
- New ability: subclass `Ability`, override `Ability.Execute` (`Ability.OnDashHit` for dashes), wire in `Loadouts`,
  and load KV numbers via `HeroData` (`Assets/Data/Resources/npc` `.kv.txt`).
- **Core extension hygiene** (see `AGENTS.md` for global anti-duplication, `SimEvent`, and decomposition rules):
  - Search the `Fbt.Core` section of `docs/API_INDEX.md` (`Simulation`, `Unit`, `Ability`, `StandControllerAbility`, `ChargePool`, `Modifier`, `MapNavGrid`, `SimEventKind`, `AbilityRoles.cs`) before adding helpers.
  - Reuse shared Core primitives instead of hero-local copies: `Ability.EmitCue`, `Unit.FindAbility`/`Unit.FindModifier`/`Unit.SnapPosition`, `Simulation.CanGrabEnemy`, `Simulation.HasBlockingDefense`, `Simulation.BeginItemDamageScope`/`Simulation.BeginMasterDamageScope`/`Simulation.BeginDamageSourceScope`, `ChargePool`, `StandControllerAbility`, `SharedStatusModifiers.cs` (`TremorModifier`/`MangModifier`), and `StatusEffects.cs` (`BurnModifier`, `StatusEffects.ApplyBurn`, `StatusEffects.AddTremor`).
  - Put rare 1–2-hero role interfaces (`I*`) in `AbilityRoles.cs` rather than adding one-off virtual flags to `Ability.cs`, and delete any interface once its last implementation is removed (`DocsFreshnessTests.AbilityRolesInterfaces_AllHaveImplementations`).
  - Shared `Fbt.Core` files outside registries (`Loadouts`, `TalentCatalog`, `ItemCatalog`, `ModifierTypes`) must have zero references to concrete hero classes (`Loadouts.PlayableHeroes` + `Loadouts.SandboxHeroes`), and hero files must never cross-couple (`DocsFreshnessTests` enforced).
  - A Core hook in which an ability may strike later than its cast or dash runs inside `Simulation.Acting`, so the hit names its ability, LVL and cast.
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
  - Dispelling (basic or strong) the last `ZenitsuD` mark during `ZenitsuD.Finishing` must clear `ZenitsuD.Finishing`; `Unit.ArePassivesDisabled` gates passive procs/marks (`IkkiD`, `ZenitsuD`, `VespaD`). Zenitsu + Len charge-cancel-refund is intentional.
- **Interrupt, clash & grab safety checklist (mandatory on every new/edited skill, counter, grab, or custom dash)**:
  - **Never call `Simulation.ForceEndHeroCombos` from non-combo skills**: only G combos may force-end enemy combos; calling it from a regular skill/counter breaks active combos and extinguishes timed/round combo buffs (`HeiCombo` Blackout, `IkkiCombo`).
  - **Never bypass CC/shield/combo guards with raw `Simulation.CancelCast`, `Simulation.EndDash`, or undispellable locks**: prefer `Simulation.ApplyModifier` (`StunModifier`) and `Simulation.ResolveDefense`. Any custom grab, hold, counter lock, or dash halt on a non-combo skill must explicitly respect active combos (`Ability.IsCombo`, `Unit.IsComboProtected`, `Unit.IsComboAnchored`), stun-immune casts/dashes/actives (`Simulation.IgnoresActiveStun`, `Ability.IgnoresStunDuringCast`, `Ability.IgnoresStunDuringDash`, `Ability.IgnoresStunDuringActive`), `Unit.IsAnchored`, `ReactionCharmModifier.IsStunGuarded`, `Simulation.IsKnockbackBlocked`, and equal/higher-LVL `DefenseModifier`, and must never lock distant targets outside follow-up reach.
  - **Custom `Ability.StepAbility` dashes must resolve LVL clashes against `Unit.Dash`**: because `Ability.StepAbility` runs before dash clash resolution, any custom dash-grab must check enemy `DashState.Params` LVL, `Ability.DeflectsClashingAttacks`, and combo/unstoppable dashes before grabbing or cancelling them.
  - **Never grant false self-invulnerability**: restrict `Ability.IsComboAnchoredActive` to combos or genuinely protected carry/delivery stages (never normal dashes/recoveries), and gate shielded-cast `Ability.IgnoresStunDuringCast` on the breakable `DefenseModifier` still being intact so piercing the shield + stunning interrupts the cast.
