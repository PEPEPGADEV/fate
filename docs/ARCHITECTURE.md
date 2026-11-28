# Architecture

What exists now, per system. No history: reasons and rejected options are in
docs/DECISIONS.md, layer contracts and traps in .agents/rules/. Update the section you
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
  `Unit.TimeScale`, so a scale change never makes a running timer jump. `Unit.BaseTimeScale`
  is scaled by `Simulation.GlobalTimeScale` (product of active `IkkiComboTimeSlowModifier`
  factors), while a unit holding `IkkiComboTimeSlowModifier` stays pinned to its captured
  scale. Scale is clamped to ≥ 0.0001; NaN or infinity throws. One clock per unit;
  per-channel scales (cast, dash, cooldown, as in the source) are added when a hero needs them.
<!-- Created by ChatGPT/Codex: independent moving-attack timelines for Ikki D. -->
- `AttackClock` belongs to one dash/projectile. Its multiplier and D slow scale movement
  and lifetime together; slow expiry uses the capturing Ikki's clock even after death.
  Capture history prevents repeat capture by the same Ikki. Global creation ids preserve
  order across both kinds. New attacks check D at creation; watched attacks check after
  movement before clashes. D's cooldown also advances on dead units. All state is serialized.
- Input: an `Order` (move, attack-move, or cast by ability index at a point or unit id) through
  `Simulation.Apply`, which rejects NaN/∞ and bad indexes. A dead, stunned, casting,
  dashing or post-cast-locked (`Unit.LockRemaining`) unit drops ordinary orders (the source
  buffers them; not built globally). Ikki T buffers the newest two supported post-cast
  orders; its preparation drops orders. F-F buffers two orders across its soft lock.
  Ikki R queues up to two toggles when opening is locked;
  closing is immediate, book Q recasts into regular Q, and book W ends on other orders.
  An order for a slot casts its `Ability.ActiveForm`; an open `IkkiR` swaps Q/W/E first,
  otherwise E casts its recast while the marker flies and F swaps to F-F during its boost. `Ability.CanTarget` validates
  unit targets before a cast; `Ability.CanCast` adds
  conditions. `Simulation.IssueAttackMove` is a move unless Ikki's Combat Boost blinks
  (no auto-attacks yet).
<!-- Created by ChatGPT/Codex. -->
- `Order.Angle` and `CastTarget.Angle` retain a cursor line's independent world angle.
  `InputPacket`, snapshots and every hero order buffer preserve it; inputs reject non-finite angles.
- Movement: straight line to `Unit.MoveTarget` at `Unit.CurrentMoveSpeed` (the highest
  `Modifier.MoveSpeedAbsolute`, else `Unit.MoveSpeed`) when `Simulation.Nav` is null;
  otherwise `NavPathfinder` runs binary-heap A* with line-of-sight smoothing (`Unit.MoveWaypoints`
  serialized in snapshots), `MapNavGrid.ResolveMoveGoal` casts a directional ray to the zone
  boundary for exterior clicks (with detour-capped A* fallback to `MapNavGrid.TraceSegment`) and
  `MapNavGrid.NearestFree` clamps interior blocked clicks to the unit's current zone, and walking, ground dashes (`DashEnd.Completed` on terrain stop)
  and knockbacks sweep `MapNavGrid.TraceSegment` against obstacles and cliff jumps above
  `MapNavGrid.MaxStepHeight`. `Unit.Facing` turns toward `Unit.FacingGoal` (the move direction; a dash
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
  `Unit.LastBlinkTick` with `Unit.LastBlinkFrom`, plus a bounded `Simulation.Events` ring
  buffer (`SimEvent`, retained for `Simulation.EventRetentionTicks` = 0.5 s in snapshots)
  so remote clients on 30 Hz snapshots never drop adjacent instant casts, parries or blinks
  under packet loss.
- Cast: one at a time. `Ability.OnCastStart` at the start; completion starts the full
  cooldown, then `Ability.Execute`. Zenitsu's combo starts cooldown with the charge
  and preserves its elapsed time at completion. The cast lasts `Ability.CastTimeFor` the caster
  (`Ability.CastTime` unless a buff shortens it); 0 executes at once.
  `Simulation.CompleteCast` finishes one early. Stun interrupts a cast: no effect, full
  cooldown (source rule), `Ability.OnCastInterrupted`. `Simulation.Wtf` (test mode, in
  snapshots): no cooldown starts.
- Dash (`DashState`, SimulationDash.cs; Lua DashManager and CombatColliderManager):
  travel to a point or along W's waypoints on the dasher's clock, shaped by `DashParams` (duration, side
  and forward hit reach, front-only, collision radius, LVL, stop on hit, no-unit-hits,
  keep-facing and a linear acceleration ramp). Each tick, in
  order: every dash moves inside its unit's step; enemy dashes that touch this tick
  (`Simulation.ContactTime`) clash by LVL, the lower (both when equal) stopping at the
  contact (book W deflects equal/lower LVL and passes higher LVL); then each moved
  attacking dash tests the units along its segment, nearest first: a
  defense may block it or deflect it (the route mirrored aside, now hitting both teams but
  the defender), else `Ability.OnDashHit`, and `DashParams.StopOnHit` ends it at the
  contact. The end (`DashEnd`) calls `Ability.OnDashFinish`. Units have a hull of
  `Simulation.HullRadius`. `LinearDash` is the prototype's dash.
  <!-- Created by ChatGPT/Codex. -->
  Routed dashes retain one attack clock and a hit list. With DashParams.HitPerPathSegment,
  the hit list resets at each route leg; its last hit-segment index is serialized. They keep the waypoint index
  in snapshots and test each leg traversed within a tick. A parry reflects the remaining route.
- Projectile (`Projectile`, `ProjectileParams`, SimulationProjectile.cs; Lua ProjectileManagerEx):
  linear (`Simulation.LaunchProjectile`) or unit-tracking (`Simulation.LaunchTrackingProjectile`),
  moving on its `AttackClock` (optionally slower after `Projectile.SlowAfter`) until distance,
  duration, hit, block, clash or lost target ends it. Moved after dashes, checked by `IkkiD`,
  clashed against enemy dashes and projectiles in `Simulation` by LVL (with `IkkiBookDash` W
  deflecting equal/lower LVL projectiles 90° aside or re-homing tracking ones on their sender,
  ending W on equal LVL and passing higher LVL through), then unit hits resolve swept
  segments/ellipses with lag-compensated `Simulation.SeenPosition`, `Simulation.ResolveDefense`
  block/parry/pierce, `Ability.OnProjectileHit`, `Ability.OnProjectileParried` and
  `Ability.OnProjectileFinish`. `Simulation.ProjectileOf`, `Simulation.DestroyProjectile`.
- Modifiers: `Modifier` with `Modifier.Remaining` on the parent's clock. Re-applying the
  same type from the same caster keeps the later deadline. `StunModifier`,
  `InvisibleModifier` (ends when its unit starts a cast or deals damage),
  `CombatBoostModifier`, `HeavySlashSlowModifier`, `IkkiComboTimeSlowModifier`,
  `RecoveryStatsModifier`, `ProtectionModifier`, `KiritsuguBulletModifier`,
  `RevokeModifier`, `IlyasvielBlessingModifier` and `LenJuggleModifier` exist;
  `ModifierTypes` gives each class its network id. Stat bonuses and flags are modifier
  properties read live (`Unit.Strength`, `Unit.Agility`, `Unit.Intelligence`,
  `Unit.CurrentMoveSpeed`, `Unit.CurrentTurnRate`, `Unit.IsSilenced`,
  `Unit.ArePassivesDisabled`, `Unit.OutgoingDamageMultiplier`, `Unit.ResourceGainMultiplier`,
  `Unit.CombatLevelBonus`). `Simulation.Dispel` purges basic/strong buffs or debuffs, and
  `Simulation.Heal` restores HP unless `Unit.HealingDisabled`.
- Damage: `Simulation.ApplyDamage` returns damage dealt (respecting `Unit.IsComboProtected`
  and `Unit.IsProtected`, unless `bypassInvulnerability` pierces hero `ProtectionModifier`).
  Hero/Decoy units die at `0` HP; `UnitKind.Master` clamps at `1` HP and transitions through
  `MasterCoreAbility` (`MasterState.Downed` or `MasterState.LenLastStand`).
<!-- Created by ChatGPT/Codex. -->
- Masters and Command Seals (`Assets/Fbt/Core/Masters`): each hero spawns with a paired
  `UnitKind.Master` (`Simulation.SpawnMaster`, `Simulation.GetMaster`, `Simulation.GetHero`)
  at `MasterCore.HoldingOrigin` (`MasterState.Parked`, `MasterState.Active`,
  `MasterState.Downed`, `MasterState.LenLastStand`).
  `Order.ForMaster` (`InputPacket` wire bit `0x80`) routes commands to the player's Master
  inside `Simulation.Apply` on both server and `ClientPrediction`. Master ability cooldowns,
  `SealDelayedTeleport`, `ManaRestoreAbility` (exempt from `Simulation.Wtf`) and `LenSwap`
  decoy timers advance on the hero's clock; active Master movement, casts, `HeraclesCharge`
  (`Loadouts.HeraclesSummon`) and `LenCatDash` advance on the Master's clock.
  `Simulation.TweenProjectileDirection` curves `RinBarrage` projectiles, and
  `Simulation.OnRoundStart` resets downed/active Masters between rounds.
<!-- Created by ChatGPT/Codex. -->
- Rounds, Match Economy, Holy Grail, and Core Items (`Assets/Fbt/Core/Match`):
  `Simulation.Rounds` (`RoundState`, serialized behind 1 bool when disabled) tracks round
  number, 120 s timer (`RoundState.RoundDuration`, `RoundState.NoTimeLimit`), team scores to
  `RoundState.RoundWinTarget` (12), 7 s per-team defeat confirmation (`RoundState.DefeatConfirmDuration`,
  cancelled if any hero is alive or `Unit.RoundRevivePending`), midpoint capture zone
  (`RoundState.DefaultZoneRadius` 1200 u, `RoundState.ZoneCaptureTime` 15 s uncontested,
  no decay, `Unit.IsComboProtected` ignored), and shop zones (`Simulation.IsInBaseShop`
  at team spawn, `Simulation.IsInSecretShop` at `MapMetadata.SecretShop`, or anywhere when
  `RoundState.UniversalShop` is on in solo training). Each `Simulation.StartRound` awards
  `RoundState.RoundGold` (2500), revives dead heroes at team spawn, resets `once_per_round`
  abilities (`IkkiF`, `ZenitsuD`) and Masters, and grants Holy Grail shards at
  `RoundState.GrailGrantRound` (round 6: 2 for Kiritsugu, 1 for others). `Simulation.EndRound`
  force-ends active combos (`Ability.ForceEndCombo`), teleports living heroes to spawn and
  heals 50% max HP. Heroes hold 6 main + 6 stash `ItemSlot`s (`Unit.Inventory`, `ItemId`,
  `ItemCatalog` read from `Assets/Data/Resources/npc/items`), with `Simulation.BuyHeroRelic`,
  `Simulation.SyncZelretchSword`, `Simulation.TransferStashToInventory`, `Simulation.SwapItemSlots`,
  `Simulation.SpendHolyGrailShard` (4 boons: +25 stats, `ItemId.HolyGrailAntiStun` / `AntiStunModifier`,
  Empowered Seals, Master Upgrade), and 60 Hz `OrderKind.UseItem` (`Simulation.UseItem`).
  Relics gate `IkkiCombo`, `IkkiFF`, `ZenitsuF` and `ZenitsuCombo` (`Ability.IsLocked`) when
  `RoundState.Enabled` is true, override `IkkiF.EffectiveDuration`/`IkkiF.EffectiveBonusAgility`
  and `ZenitsuD.EffectiveMarkChargeGain`, and `ZenitsuCombo` targets living heroes inside the
  capture zone during round matches.
- `Loadouts`: abilities and attributes a unit spawns with, by key (`Loadouts.Ikki`,
  `Loadouts.Zenitsu`, `Loadouts.PlayableMasters`); the key travels in snapshots. Numbers
  come from `HeroData` (DOTAUnits and DOTAHeroes blocks).
- Heroes: under Core/Heroes. `IkkiQ`, `IkkiW`, `IkkiE`, `IkkiEE`, `IkkiF` (Ikki.cs),
  `IkkiR` and `IkkiBookDash` (IkkiBook.cs), `IkkiD` (IkkiD.cs), `IkkiT` (IkkiT.cs),
  `IkkiFF` (IkkiFF.cs), `IkkiCombo` and `IkkiComboTimeSlowModifier` (IkkiCombo.cs): see docs/ABILITIES.md.
<!-- Created by ChatGPT/Codex. -->
- `IkkiFF` keeps `BoostDashStage`, captured direction, hold timer, hit flag, sequence/strike
  events and a two-order queue. Preparation is a slow-immune harmless dash; its end creates
  the attacking dash, with its own clock. Only the latter spends F on any end. A miss costs
  current HP and stuns authoritatively, while its frozen pose briefly persists. `Unit.IsDirectOnly`
  exposes book W/F-F preparation area immunity to all existing area hits. ReadState validates
  that active F-F stages have the matching dash. Hold timers also tick while stunned.
<!-- Created by ChatGPT/Codex: heavy slash phases and reactions. -->
- `IkkiT` keeps a preparation/windup/swing/recovery/tail sequence and separate pending
  second hits. Cast-start notification precedes the new ability's start hook, letting
  T counter a cast before its effect. Pending hits also advance on dead casters.
  `HeavySlashSlowModifier` carries its cast id so interruptions remove only that cast's
  slows. Modifier percentages feed movement and `Unit.CurrentTurnRate`; absolute speed
  overrides retain precedence. Animation and impact event counters survive replay.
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
| `HeroSelectionBroadcast` | client → server, reliable once after authentication | chosen hero and Master loadouts |
| `MatchActionBroadcast` | client → server, reliable on UI action | `MatchActionKind` (Relic purchase, Holy Grail boon, stash transfer/swap) |
| `InputBroadcast` | client → server, every tick | `InputPacket`: the newest unacked frames (seq, order, view tick) |
| `SnapshotBroadcast` | server → each client, every `SnapshotChunks.TicksPerSnapshot` ticks (30 Hz) | one `SnapshotChunks` chunk of the full state, ack, own unit id |

Input and snapshot broadcasts use the unreliable channel (Core/NetPackets.cs). Up: each packet resends up to
`InputPacket.MaxFrames` unacked frames (`ClientPrediction.Pending`), the server queue skips
seqs it has; a loss burst shorter than that loses no input. Down: the state is cut into
chunks that fit the transport's unreliable MTU (FishNet sends a larger unreliable message on
the reliable channel), `SnapshotAssembler` rebuilds them (lost, doubled, reordered, up to
`SnapshotAssembler.MaxPartial` at once) and `ClientPrediction.OnSnapshot` ignores a tick not
newer than the last.

<!-- Created by ChatGPT/Codex. -->
- Server tick: queues → `Simulation.Step` → snapshot chunks to each authenticated
  player. The server spawns one selected hero per connection after validating the
  lobby pick. `GameNet` loads `HeroData` from Resources on Awake.
- Client tick: `ClientPrediction.Tick` with the next order from `ClientOrderQueue`
  (discrete casts/clicks buffered up to `ClientOrderQueue.MaxDiscrete` so held-RMB
  continuous movement never overwrites a sub-tick cast or two-key combo) → send the input
  packet → `GameNet.ClientTicked`. After a snapshot is applied: `GameNet.SnapshotApplied`.
- Size: compact full-state (`Simulation.WriteState` omits position history on network snapshots and skips idle ability/cooldown/event fields via bitmasks; 6 idle Zenitsus fit in 1 Tugboat MTU chunk of 1282 B).
- The host runs both halves in one process; its own client takes the same path.
<!-- Created by ChatGPT/Codex: local training control transfer. -->
- A lone local host can call `GameNet.SpawnTestEnemy`, `GameNet.SelectTestHero` and
  `GameNet.RestoreTestHeroes` (revives/heals all units and clears cooldowns, modifiers
  and active casts/dashes).
  The test enemy has its chosen loadout and an opposing team. Selection changes
  the local player's unit; `ClientPrediction.ResetControl` restores current authoritative
  state, clears old prediction orders, and keeps sequence numbers increasing.
  `ServerInputQueue.DiscardThrough` drops queued and resent orders for the previous hero.
  Casts and dashes already running on that hero continue. Another connection disables
  training and restores the local player's home hero. No remote training commands exist.

## View prototype (`Assets/Fbt/View`)

On the Game View scene object:

- `UnitViews`: one model instance per unit, selected by loadout. Own unit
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
  hooks (`AbilityVisual.BlinkEffect`, `AbilityVisual.BoostEffect`), empty until the user's particles exist. Predicted events re-simulate the same ticks, so each shows once. A ground ring per unit keeps team identity (green own, blue ally, red enemy, gray dead), and `UnitViews.TryGetHudAnchor` / `UnitViews.ConsumeCallouts` feed measured head anchors and `CombatCallout` cues (`SimEventKind.DefenseBlocked`, `SimEventKind.DefenseParried`, `SimEventKind.DefensePierced`, dash clashes) to the HUD.
  Projectiles draw their `AbilityVisual.ProjectileEffect` from the world their caster is drawn from; one that
  ran out ends its effect, one removed early drops it. Invisible enemies are not drawn.
  `UnitViews.Own` is the drawn own unit.
  <!-- Created by ChatGPT/Codex. -->
  Zenitsu's Q, W and E read the active cast and dash for their poses and lightning. At full
  charge the lightning hides the mesh and leaves the ground ring and unit targetable.
  W's local route preview uses the same waypoint calculation as the simulation, first
  with the cursor and reserve, then with the locked aim and active charge.
  <!-- Created by ChatGPT/Codex. -->
  `ZenitsuD` keeps its reserve, the active mark targets and finisher events in snapshots.
  The view uses the drawn caster's marks for the world health bars, and the controlled
  hero's reserve and current charge for the lower HUD.
  <!-- Created by ChatGPT/Codex. -->
  `ZenitsuE` owns its dragged target and paired flight. New dash, knockback and blink
  entry points release the displaced unit's E claim. Flight ticks before D's finisher,
  including during stun; drag follows the resolved dash after hits and clashes.
  Snapshots carry motion ownership, flight progress, initial heights and effect events.
  Height is derived from that state on the same own/remote timeline as horizontal
  position. Models and bars lift; rings and the camera focus stay on the ground.
  A full E sets `ZenitsuD.FinishDuration` to its flight duration and suppresses the
  ordinary D finisher pose and clear sound. E's own pose, sounds and particle CPs
  follow the flight events. A short stun keeps a separate hard lock through the fall.
  `RemapDirectionToCPToVector` sets landing shockwave normals radially from CP3,
  preserving the source's rotation, scale, previous-step rate and particle-strength blend.
  <!-- Created by ChatGPT/Codex. -->
  `ZenitsuF` keeps world-space route points during its charge, then its release timer.
  `ZenitsuRouteOrder` swaps Q/W through `Simulation.ActiveForm` and executes without
  replacing the ongoing cast. Ordinary orders cancel planning and refund charge.
  Release preparation is a hard lock and ticks through stun. Its completed timer
  creates one routed dash with one hit list/clock, using the same segment collision
  and snapshot code as W. F's route state, release/strike events and hit IDs serialize.
  `UnitViews.RouteCamera` follows the latest planning point; route particles follow
  the source's owner/enemy visibility. The view stretches spell9, plays spell8 before
  release and hides the routed dash under the original lightning.
  <!-- Created by ChatGPT/Codex. -->
  `ZenitsuR` reuses the charged-dash lifecycle and routed dash for approach, pause,
  circle, windup and final phases. Its progress is retained independently of dash
  speed, since the circle speed is geometric. The protected-dash hook starts at half
  charge for R and full charge for Q/W/E. R owns only its victim's vertical motion;
  ordinary knockback is blocked until release, while newer dash/blink claims win.
  Its caster-clock lift keeps ticking after caster death. Height is derived from
  the serialized launch state using the source's quadratic-drag arc. Snapshots carry
  stage timers, motion ownership, charge and every impact target; circle routes are
  validated with the fixed point bound. The view shares lightning/poses, replays
  retained impact sounds once and follows the lifted victim with its original impulse.
<!-- Created by ChatGPT/Codex. -->
  `ZenitsuT` appends a unit-target charged dance. Its serialized target, route center,
  progress, pulse schedule and stage timers drive close passes or a harmless distant
  approach, then a windup and final dash. Passes use per-leg contact history; only the
  final dash carries direct context to its primary target. T's pulses and opening are
  area effects, while its final hits can mark D. Stun, death and newer forced motion
  cancel its retained lock. The view stretches its charge pose, follows the actual pass
  trail, starts the seal with the first pulse and deduplicates final impact audio.
<!-- Created by ChatGPT/Codex. -->
- `ZenitsuCombo` owns its charge window, protected launch, flight, Q preparation and
  return phases through `ThunderComboStage`. Timers, route endpoints, random stream,
  latest lightning positions and blink/blast events travel in snapshots. The prototype
  bounds are `ZenitsuCombo.ArenaHalfSize`, matching Ground. `ZenitsuComboDash` retains
  the ordinary full-dash clash floor and D finisher. `Unit.IsComboProtected` rejects
  enemy damage, modifiers and targeting; charge additionally anchors E/R forced motion.
  `UnitViews.OwnCombo` drives the local camera transition without changing saved zoom.
  HUD and input expose only Q during flight; the wheel rotates its preview and order
  angle together. Original particles/audio follow the drawn timeline, music is owner-only,
  and positional Harpy cues stop on rebind. G's explicit limits are in docs/ZENITSU_COMBO.md.
<!-- Created by ChatGPT/Codex. -->
- `UnitViews` plays spatial ability one-shots on each drawn unit using the same cast,
  dash and proc events as the effects. `AbilityVisual` maps the ordinary cues to imported
  clips under Assets/Art/Audio/Resources/Audio/Ikki. T and F-F use their stage events and
  victim IDs. F-F retains `IkkiFF.HitTargetIds` through dash completion in snapshots and
  deduplicates impacts per victim and cast. Rebinding stops old sounds and marks existing
  events as seen. Slow motion affects cue timing through the simulation and leaves the
  recordings at their original playback rate.
- `GameSettings` holds persisted local preferences: cast mode (`CastMode`: normal, quick,
  quick-release, with per-slot overrides), right-click aim cancel, auto-repeat right-click,
  rich `InputBind` hotkeys (keyboard + `BindMouseButton` middle/side/wheel + Ctrl/Alt/Shift,
  including `ActionBinding.SwitchControl` default Tab), camera follow lock/edge-pan/free
  speed/distance/smoothing/shake/wheel zoom, selection/cursor overlays (hover highlight,
  hover/aim range circles, AoE cursor rings via `Ability.AreaHint`, selection rings, pick
  radius, bar HP numbers, `GameSettings.ShowCombatText`), runtime graphics (display mode,
  resolution, VSync, FPS limit, render scale, texture quality, FXAA/SMAA/MSAA, shadow quality,
  SSAO, post processing with automatic URP asset snapshot/restore on Play exit), audio
  (master/SFX/music/UI volumes, UI click feedback, background audio), music options, and
  `GameSettings.UiScale` via a runtime `PanelSettings` clone.
  `SettingsMenu` drives the standalone-style 2-column 8-tab modal (Control, Keys, Camera,
  Selection, Graphics, Sound, Music, Interface), opened via Esc, top-right button, lobby or
  F10 drawer, with per-tab reset, conflict clearing + notice banner, and embedded
  `MusicPanelView` backed by `MusicLibrary` (playlists, custom mp3/ogg/wav import via
  `NativeFilePicker`, ID3v2 tags, 0–200% per-track volume) and `GameAudioManager`.
<!-- Created by ChatGPT/Codex. -->
- F-F's single spell_channel_two clip changes rate without restarting, then freezes in
  its end hold, including during self-stun. Sword rays follow attach_sword1 with CP1
  oriented to the hero. A separate strike event spawns the full route rope at height 128;
  its registry lifetime and particles follow the strike clock. The tail releases D's slow
  when the dash ends. A control-selection rebind destroys attached sword effects.
- `Bodygroups`: on each instance, receives clip events and shows or hides mesh nodes.
<!-- Created by ChatGPT/Codex. -->
- `FollowCamera` (on Main Camera) follows `UnitViews.Own` when `GameSettings.CameraLock` is on
  or `ActionBinding.CameraCenter` is held, and supports free camera panning (arrow keys,
  `GameSettings.EdgePan`, middle-mouse drag, `ActionBinding.CameraToggle`) clamped by
  `MapWorld.SoftenFocus`. Smoothing uses `GameSettings.CameraSmoothTime`; mouse wheel (when
  `GameSettings.WheelCameraZoom` is on and not consumed by a wheel hotkey) scales distance;
  `FollowCamera.Shake` adds WC3-style noise when `GameSettings.CameraShake` is on.
- `PlayerInput`: hold (or click, per `GameSettings.AutoRepeatRightMouse`) right mouse to move
  (or cancel aim first when `GameSettings.RightClickCancelsAim` is on); `GameSettings.GetSlotBind`
  (default Q W E R D F T G; D is passive) casts or aims according to `CastMode`;
  `ActionBinding.AttackMove` then left click attack-moves. In a lone local host, an unarmed
  left click selects a test hero for control. `Ability.RequiresUnitTarget` selects the visible
  hero nearest the cursor within `GameSettings.PickRadius` using `UnitViews.Drawn`;
  `Order.TargetUnitId` is serialized by `InputPacket` and checked against the authoritative
  world (book E also checks range and visibility).
- The game scene (SampleScene) has a `VfxPlayer` for ability effects.
- HUD (UI Toolkit, layout and styles in `Assets/Fbt/View/Resources/Hud`). `GameHud`
  (`[DefaultExecutionOrder(10)]`) owns the document, clones `Panel.asset` at runtime for
  `GameSettings.UiScale`, ensures `GameAudioManager`, drives the top row, updates `MatchMenu`,
  `SettingsMenu` and `HeroPanel` in `Update`, and projects world-space overlays (`UnitBars`
  with optional `GameSettings.ShowBarNumbers` and `GameSettings.ShowCombatText`, ground
  `Unit.Facing` chevrons and `DefenseModifier` frontal arcs, dash routes, ground
  range/AoE/hover rings and aiming reticle) in `GameHud.LateUpdate` after `FollowCamera` has
  moved the camera:
  <!-- Created by ChatGPT/Codex. -->
  - `DuelTopBar`: MOBA duel top header flanking the central match clock (`RoundState.Remaining`
    or `∞` when `RoundState.NoTimeLimit`, round label, capture-zone progress bar, defeat-confirm
    banner, victory overlay, `MapSky.PresetForRound` sync) and round-score (or fallback alive)
    counters with ally/own and enemy hero cards (`HeroVisual.TopBannerTexture`), bottom HP
    strips, ally/own G combo readiness diamonds, competitive fog protection on invisible
    enemies (freezing last-seen HP and hiding stun changes), and click-to-control in solo
    training (`GameNet.CanPreview` → `GameNet.SelectTestHero`). `GameHud` also projects clipped
    world-space rings for `RoundState.ZoneCenter` and `RoundState.SecretShopPosition`.
  - `MatchMenu`: lobby (Host / Join, populated from `Loadouts.PlayableHeroes` and
    `Loadouts.PlayableMasters`) and a scrollable obsidian-gold drawer at the left edge
    (`ActionBinding.MatchMenu`, default F10). Contains WTF (`GameNet.Wtf`), solo-host
    preview speed (`GameNet.PreviewSpeed`), enemy creation, `GameNet.RestoreTestHeroes`,
    hero and Master selection (`GameNet.SetTestMaster`, `GameNet.SetTestMasterUpgraded`,
    `GameNet.SetTestSealsEmpowered`), round/economy controls (`GameNet.TestEndRound`,
    `GameNet.TestRestartRound`, `GameNet.TestAddRoundWin`, `GameNet.TestNoTimeLimit`,
    `GameNet.TestGiveGold`, `GameNet.TestGiveGrailShard`, `GameNet.TestGiveRelic`),
    diagnostics, leave and a shortcut to `SettingsMenu`.
  - `SettingsMenu`: centered 8-tab modal with sidebar navigation, schema-driven option cards,
    rich `InputBind` + per-slot `CastMode` editor (including `ActionBinding.SwitchControl`,
    default Tab), and `MusicPanelView`. Esc cancels an armed order or key capture first, else
    toggles the modal.
  - `HeroPanel` and Master Status Card (`GameHud`): `ActionBinding.SwitchControl` (or clicking
    the compact Master card beside the bottom deck) toggles control between the player's hero
    and paired Master, swapping `HeroPanel` to the Master's portrait, `1000`-HP bar,
    `ResourceBarStyle.Seals` bar and `Q / W / E / D / F` + passive slots while the side card
    shows the paired unit's portrait, Seal count + `ManaRestoreAbility` timer, HP and state.
    MOBA bottom deck has a square portrait and 6-stat grid (`Unit.Agility`,
    `Unit.Strength`, `Unit.Intelligence`, `Unit.CurrentMoveSpeed`,
    `Unit.MagicResistance`, `Unit.CurrentTurnRate`), circular buff/debuff row above the deck
    (`HudModifiers.Collect`), regular ability row (`Loadouts.Slots`), dedicated G combo
    banner (`HeroVisual.TopBanner` eye cut-in when `Ability.IsCombo` is present), full-width
    health bar (delayed damage trail + 250-HP ticks) and universal resource bar
    (`Simulation.TryGetResourceBar`, `ResourceBarState` threshold ticks). Slots are completely
    hero-agnostic, querying polymorphic `Ability` contracts (`Simulation.ActiveForm`,
    `Simulation.IsSlotVisible`, `Simulation.QueuedCountForSlot`, `Ability.CastFraction`,
    `Ability.CastDisplayValue`, `Ability.ActiveWindowFraction`, `Ability.SlotCounter`,
    `Ability.AltSlotAbility`, `Ability.EffectiveCombatLevel`, `Ability.DamageKind`,
    `Ability.RangeHint`). LMB clicks/arms slots (`PlayerInput.ClickHudSlot`,
    `Ability.AimOnHudClick`), rejected casts flash the slot and toast, and hover/focus opens a
    slot-anchored structured tooltip with live agility damage (`AbilityVisual.GetDescription`)
    and LVL badges. Beside the Master card sits the economy card (`Unit.Gold`, shop-zone tag,
    6 main `ItemSlot`s bound to keys 1–6 via `PlayerInput.ClickItemSlot` with RMB slot swap,
    collapsible 6-slot stash + transfer button, and Holy Grail / Secret Shop popovers backed
    by `ItemVisual` and `GameNet.RequestBuyRelic`/`GameNet.RequestSpendGrailBoon`).
  - `UnitBars`: expanded MOBA overhead bars at each visible hero's measured head anchor
    (`UnitViews.TryGetHudAnchor`), with 250/1000-HP tick marks, delayed damage trail,
    decreasing white stun bar, cast/own-resource micro-bar, defense/invulnerability/dodge
    pills and polymorphic `Ability.HasTargetMark` badges (`GameSettings.ShowHealthBars`), plus
    pooled floating damage numbers and block/parry/pierce/clash callouts
    (`GameSettings.ShowCombatText`).
  <!-- Created by ChatGPT/Codex. -->
  Directional UI navigation and `NavigationSubmitEvent` are suppressed during combat and
  enabled for the lobby, `SettingsMenu` or a focused drawer control. `GameHud.BlocksWorldInput`
  checks modal state, active pointer capture and panel hit testing (`FollowCamera` checks wheel
  delta before picking). HUD sprites disable mipmaps and NPOT rounding, with `Panel.asset`
  matching width/height (`0.5`) and a 512 px dynamic atlas threshold.
- `GameNet.PreviewSpeed`: Unity time and the FishNet tick rate slow together (simulation
  steps and effect motion keep their ratio); back to 1 when `GameNet.CanPreview` ends.
  The remote interpolation clock uses scaled Unity time too, so test enemies follow
  the same slow-motion timeline. Supported speeds are 0.1 through 1.
- `WorldScale`: simulation ↔ Unity coordinates.

## Models (`Assets/Art`, `Assets/Fbt/Tools/Editor`)

One folder per hero under `Assets/Art/Heroes` (Ikki, Zenitsu), each
with the FBX, .vmdl, .vmat and .png copied from the addon. `VmdlModelImporter` imports:

- An FBX with a same-named .vmdl: game units (1 cm) times `VmdlModel.Scale`, FBX cameras
  and lights skipped, legacy clips cut from the vmdl frame ranges at 30 fps, bodygroup
  events on the clips, nodes outside the default mesh hidden, URP Lit materials with the
  vmat's TextureColor, and `ClipFades` with each clip's fade_in_time and fade_out_time
  (`UnitViews` blends a clip switch over the outgoing clip's fade-out). Clips the vmdl takes
  from other FBX in the folder are added to the model's Animation.
- An animation-only FBX (no own .vmdl): the vmdl in its folder that names it as a clip
  source; only those clips are cut. Clips with end_frame -1 are skipped.
  <!-- Created by ChatGPT/Codex. -->
  Clip ranges are relative to the FBX take's first frame. `VmdlModelImporter` selects
  the file's actual take in OnPreprocessAnimation, when Unity exposes its metadata;
  animation-only sources can use Scene and start far from zero. Presentation tests
  sample the imported clips on the model's skinned bones to reject empty or unbound clips.

- Attachments (`VmdlModel.Attachments`): each becomes an empty child of its parent bone named
  as in the vmdl, so effects find it on any instance (handedness flip: x negated).
  <!-- Created by ChatGPT/Codex. -->
  When the exact parent name is absent, the importer tries the FBX spelling with spaces.

<!-- Created by ChatGPT/Codex. -->
Parsing is in Core: `Kv3` (KV3 text) and `VmdlModel`. Named hitbox sets retain their
original bone-local bounds in `VmdlModel.Hitboxes`. `VmdlModelImporter` attaches
`ParticleModelHitboxes` to the main FBX and enables readable mesh/skin data.

<!-- Created by ChatGPT/Codex. -->
The SampleScene Game View stores the Ikki, Zenitsu and six Master/Summon FBX references
(`Assets/Art/Masters`) on `UnitViews`. `VmdlModel` and `VmdlModelImporter` also parse
AnimAddOffset, custom per-clip `framerate`, `VmdlModel.PrimaryMeshSource` (when the `.vmdl` filename
differs from its main FBX, as on Rin/Kiritsugu/Ilyasviel) and AE_CL_CREATE_PARTICLE_EFFECT.
`MasterOperators.cs` implements the 16 Source 2 particle operators used by Master and Seal
effects, and `VfxImporter` extracts the stock VPK particles, override `.vmat` materials and
converted glTF meshes (`Assets/Art/Vfx/Models`) into
`VfxModelTable` without deleting or overwriting customized hero VFX assets.

## Data

Heroes and abilities: the addon's npc KV entries, copied to
Assets/Data/Resources/npc/heroes/(hero)/ as .kv.txt (TextAsset). `Kv1` parses them,
`HeroData` holds every ability and hero entry; abilities read their AbilityValues.

## VFX

Own CPU particle runtime for Dota .vpcf (WC3 MDX later on the same core). Design and its
reasons: docs/DECISIONS.md.

- Import (`VfxImporter`, menu Fbt/VFX/Import Particles): decompiles the addon's compiled
  particles with Source2Viewer CLI (all in format vpcf66), takes every effect the game
  scripts name plus children, and every texture they use (addon, then the Dota VPK,
  then the engine's core VPK). `VfxImporter.TextureDependencies` combines explicit
  resource references with effective SpriteCard layers, including omitted renderer
  defaults. Output: `Assets/Art/Vfx/Resources/vfx` by Source path (`.vpcf.txt`, `.png`,
  sprite sheets rebuilt as the vtex atlas plus `.sheet.txt` with the vtex sheet data read
  from the CLI's `--block DATA` dump). Writes `Assets/Art/Vfx/coverage.txt`: unsupported
  classes by number of effects, unsupported input types, fields set in the data but never
  read by the port, missing effects and textures. Canonical vpcf66 text sources override
  stale compiled addon particles before computing the closure. Rerun after any port change.
<!-- Created by ChatGPT/Codex. -->
- PathInitializers.cs ports `CreateSequentialPathV2`, its Bezier path parameters and
  `PositionWarp`: persistent path traversal with reversed/pair spans, loops, ping-pong,
  endpoint handling, offsets/bulge/jitter; CP-local position/previous-position/radius
  scaling with time/count ramps. Unwritten warp scale CPs default to identity.
<!-- Created by ChatGPT/Codex. -->
- ModelAttachmentFunctions.cs implements `CreateOnModel` and `LockToBone`: named
  hitboxes/bones, volume/Halton sampling, shell/bias, inherited bone velocity, skinned
  triangle placement, rigid/fading motion and normal/angle locking. `ModelHitboxCache`
  shares current/previous world boxes per system/control point. `ParticleBuffer.BoneIndices`
  stores four lossless 16-bit indices and moves/saves them with the particle.
  `IParticleModel.Geometry` exposes original hitboxes, bind poses and mesh skin data;
  `IParticleModelObject.GetBonePose` and its transform supply the live pose.
  UnityParticleModelGeometry.cs converts the imported skeleton/meshes to Source space,
  sanitizes FBX punctuation in bone names and reverses reflected triangle winding.
  `SceneModelObject` reads the drawn hero; the model drawer reads its posed instance.
  `UnitViews` shares one provider per hero, binds target effects to their target and
  keeps hidden heroes' animations evaluating. Tests compare the real Zenitsu skin
  with Unity BakeMesh and follow a hidden animated hitbox.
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
  <!-- Created by ChatGPT/Codex. -->
  GodspeedPaths.cs, GodspeedRemaps.cs and GodspeedVectors.cs add the legacy/V2 path,
  inheritance, remapping, noise and endcap functions used by Zenitsu F. Per-function
  state stays per particle system. LOS uses the flat arena floor; creation/emission
  noise substitutes collection age for a shared world clock. Original effect tests
  verify all active dependencies, read fields, textures and finite particle positions.
  <!-- Created by ChatGPT/Codex. -->
  `InheritParentOperatorV2` binds children by parent id/index and reuses the existing
  compaction rebinding. Missing parents can freeze, kill or rebind a child. Forward,
  reverse, fractional and random walks share the original scalar/vector blend rules;
  integer fields copy directly. Scale, increment and interpolation inputs evaluate
  before copying. Bone-index streams await skeletal particle rendering.
  <!-- Created by ChatGPT/Codex. -->
  ThunderDanceOperators.cs and PinParticleToCP.cs add maintained emission, child point
  assignment/restart, pinning, CP orientation and speed/scalar remapping. `ParticleSystem.Restart`
  preserves live particles and age, resets fade time and calls `Function.Restart` on each
  function. Finite emitters restart their windows; path/count/warp initializers reset
  their per-burst counters. Pin break bounds use particle positions; particle snapshots,
  projected decals, deferred lights and particle screen shake retain the documented limits.
  `ParticleModelSkins` registers converted stock prefabs and their Source material slots.
  `UnityParticleModel` exposes those slots to RenderModels; the view selects the matching
  material, retaining fallback materials across skin switches. The stock sphere's used
  skin supports translucent hero materials with original textures, UV rotation and
  backface/additive flags through the existing neutral-light shader.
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
- View (`Assets/Fbt/View/Vfx`): `VfxPlayer` (one per scene) pools `ParticleSystem`
  instances (`ParticleSystem.Reset`, `ParticleBuffer.Reset`), precaches each spawned hero's
  `HeroVisual.Effects` once via `VfxPlayer.Precache` (definitions, textures, gradients,
  sprite-sheet cache rows, materials, model geometry and one pooled system), steps independent effects and
  fills renderers in parallel (main thread only when `ParticleSystemDefinition.NeedsMainThreadStep`),
  computes whole-tree bounds with frustum culling, and per camera packs records into three
  shared streaming buffers (cards, trails, ropes) via `VfxPlayer.Collect`. Non-commutative
  world draws keep far-to-near order (sort distance plus m_flDepthSortBias, each system
  before its children), contiguous runs of commutative `SpriteCard.CanBatch` (ADD/LIGHTEN)
  renderers merge into one draw per renderer without reordering across alpha or MOD2X draws,
  and screen-space effects draw last.
  Renderers with `SpriteCard.HasStaticUniforms` share cached immutable property blocks
  across draws; per-draw record offsets travel in `VfxPlayer.DrawCall`.
  `VfxRenderFeature` (on the URP renderer assets) enables global state modification on its
  RenderGraph pass, binds per-camera globals once (`VfxPlayer.BindGlobals`) and per-draw
  record offsets before each DrawProcedural after the transparents, and asks URP for the
  depth and opaque textures when an effect feathers or refracts. The
  `Fbt/ParticleSpritecard` shader is a port of particle_spritecard.vert/.frag.slang: the vertex
  stage expands records and looks frames up in the sheet cache, the fragment stage composites
  the layers (sprite-sheet mip LOD clamped to 2, matching Source 2's 1–3 sheet mip levels). Particles take VRF's light without a map (ambient 1). `VfxPlayer.Play` sets CP0 only and returns a `VfxPlayer.Effect`; other
  control points stay at the origin until set, as in Dota. The effect's TimeScale
  follows each projectile's attack clock; dash clips use that dash's scale. D's persistent
  ring and proc burst follow the hero on its ordinary clock. T uses its sequence stages
  for clip changes and event counters for sword/slash/impact effects. Attached effects
  sample the animated transform in VfxPlayer's LateUpdate before stepping particles
  (VMDL bone attachments convert from FBX bone space via `VfxPlayer.ToBoneAttachmentControlPoint`);
  their registry lifetimes use the caster's clock. `VfxPlayer.SetControlPointValue`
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
- Not yet: lights, motion-vector sheets and general hero skin/body-group remaps; stock
  single-material skins use ParticleModelSkins. Ground defaults to z = 0 unless `VfxPlayer` binds `ParticleSystem.GroundHeight` from `MapWorld.GroundHeightSim`.

## Map (`Assets/Fbt/View/Map`, `Assets/Fbt/Core/Map`, `Assets/Fbt/Tools/Editor/Map`)

- `MapNavGrid` (`Fbt.Core`, pure C#): reads and writes FNAV v1 binary grids (`Assets/Data/Resources/Maps/fuyuki.nav.bytes`), exposing bilinear `MapNavGrid.GroundHeight` (32u height grid), walkability/tree flags (`MapNavGrid.IsTraversable`, `MapNavGrid.HasTree`, 64u grid), zone IDs (`arena`, `aotk`, `ubw`), zone walk bounds (`MapNavGrid.TryGetZoneWalkBounds`), precomputed connected components (`MapNavGrid.ComponentId`), per-zone exterior flood masks (`MapNavGrid.IsExterior`, `MapNavGrid.ResolveMoveGoal`), and cliff-aware (`MapNavGrid.MaxStepHeight`) / hull-margin (`MapNavGrid.WallMargin`) queries (`MapNavGrid.IsWalkablePoint`, `MapNavGrid.NearestFree`, `MapNavGrid.NearestFreeInComponent`, `MapNavGrid.TraceSegment`, `MapNavGrid.LineFree`, `MapNavGrid.ClampBlink`). `NavPathfinder` runs per-`Simulation` A* with collinear turn compression and LOS waypoint smoothing.
- `FuyukiImporter` and `Tools/FuyukiExport/export_fuyuki_for_unity.gd`: export the baked Fuyuki map from `fate-standalone` (`0.0254` m/u, `-Z` North, CW winding) into `fate-unity` (`WorldScale.MetersPerUnit = 0.01`, `+Z` North, CW winding) as editable native Unity assets under `Assets/Art/Maps/Fuyuki` (8 Layer Prefabs, 9 reusable arena Tree Prefabs with `FuyukiTreeInstance` GPU-instanced `MaterialPropertyBlock` tints, deduplicated URP Lit and custom `Fbt/Map/*` URP HLSL materials, `MapMetadata`, 4 `MapSkyPreset` assets, `FuyukiMap.prefab`, and `Assets/Scenes/Fuyuki.unity`).
- `FuyukiNavBaker`: native Unity Editor baker (`Fbt/Map/Bake Nav & Heights from Scene` and `MapWorld` Inspector button) that rasterizes walkable ground meshes, obstacle meshes, `FuyukiTreeInstance` positions, and `MapSurfaceRole` overrides from the edited Unity scene directly into `Assets/Data/Resources/Maps/fuyuki.nav.bytes` (blocking bare grass terrain slopes outside authored stairs, roads, and bridges so plateau transitions funnel through staircases) and syncs `MapMetadata` spawn points.
- `MapWorld`: loads `MapNavGrid` and publishes `GameNet.ActiveNav` for both the authoritative `Simulation` and `ClientPrediction`, provides `MapWorld.RayGround` (3D ray-march + bisection), `MapWorld.GroundHeightWorld`, `MapWorld.SoftenFocus` camera bounds clamping, zone switching (`MapWorld.ShowZone`), `GameNet.SpawnResolver` team spawn lookup, and camera-to-hero occluder fading for `o_*` buildings (`ShadowCastingMode.ShadowsOnly` shadow twins + alpha-fade material copies). `SampleScene.unity` retains flat `y = 0` and unbounded movement fallback when `MapWorld.Current` is null.
- `MapSky` (`Assets/Fbt/View/Map/MapSky.cs`): drives `Directional Light` rotation/color/intensity, flat ambient, exponential fog, camera background color, `MapNightLight` point lights, and night-aware material `_Glow` / emission across `day`, `sunset`, `night`, and `dawn` presets (`MapSky.Apply`, `MapSky.PresetForRound`).
- Runtime integration: `WorldScale.ToWorld` / `WorldScale.GroundY`, `PlayerInput` ground raycast, `FollowCamera` ground focus + `MapWorld.SoftenFocus` + `MapWorld.UpdateView` + zone-aware `ZenitsuCombo` framing, `UnitViews` horizontal move-delta & ground rings, `VfxPlayer` `ParticleSystem.SetGroundHeight`, `Simulation.Nav`, `IkkiEE` / `CombatBoostModifier.TryBlink` (`MapNavGrid.ClampBlink`), `IkkiBookDash` hull/terrain backtrack, and `ZenitsuCombo` active zone bounds all read `MapWorld.Current` / `Simulation.Nav` when present.
