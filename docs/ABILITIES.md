# Abilities

Per-ability behavior as ported, with what is left out. Numbers live in the addon's KV
(Assets/Data/Resources/npc); the spec is the addon's Lua and its docs/ABILITIES.md (whose
numbers are older than the KV: the KV wins).

## Ikki

The imported Dota clips play from the hero's world position. The T second hit and F-F
also play YH-hit from each affected victim. Rebinding stops old sounds and marks existing
events as seen; simulation slow motion scales cue timing while keeping recordings at
their original playback rate.

| Ability | Cue and moment |
| --- | --- |
| Q | YH-Q at the strike |
| W | ikki_W when the dash begins, including a parry. YH-Q after completion or hit |
| E / E2 | YH-E at launch. YH-E2 at landing, then YH-Q at the strike |
| F | ikki_F when the buff starts. YY-EXG at each blink's destination |
| F-F | YH-F2 on preparation, YH-R-Q on the attacking dash, YH-hit on each victim |
| R book | YH-R-Q for Q/E dashes, YH-R-W for W. Opening and closing are silent |
| D | One of YH-D / YH-D2 at a visible proc |
| T | ikki_T on the first strike, YY-R2TR on the second, YH-hit on its victims |
| G | YH-G at cast start (stopped on abort), YH-G_ost / YH_G_ost2 during the time slow |

### G — Combo (`IkkiCombo`, `IkkiComboTimeSlowModifier`, ikki_g.lua)

- Requires active `CombatBoostModifier` (F) and, when `RoundState.Enabled`, `ItemId.IkkiRelic`;
  refreshes F's duration on cast start. Cooldown 500 s starts on cast start
  (`custom_cooldown_on_start`); cast 5 s on Ikki's clock.
- During the 5 s cast, `Unit.IsComboAnchored` resists stun and forced movement while still
  taking damage; every 0.1 s enemies within 500 are pushed outward by 60 over 0.15 s, and
  incoming non-combo enemy combat projectiles within 500 are pushed radially outward (breaking
  homing locks without flipping team ownership).
  Death aborts the cast, stops YH-G and drops the rings immediately.
- Execution applies `IkkiComboTimeSlowModifier` for 20 s: pins Ikki's own clock
  (`Unit.TimeScale`), slows `Simulation.GlobalTimeScale` for all other units 1:1 with
  Ikki's missing HP capped at `IkkiCombo.BaseSlowCap` (`50%`, or `IkkiCombo.CursedShuraSlowCap`
  `65%` with `IkkiTalents.CursedShura`, which also halves `IkkiShuraDrainModifier` stacks on activation),
  drains 1.5% max HP per second (non-lethal, clamped to 1 HP), and sets `Unit.HealingDisabled`
  (unless `IkkiTalents.EternalShura` is unlocked).
- While the time slow is active, a damaging `IkkiQ` hit reduces all of Ikki's other
  running cooldowns by 3 s once per Q cast. Expiry or `IkkiFF` completion removes both the
  time slow and `CombatBoostModifier`, restoring `Simulation.GlobalTimeScale`.
- View: spell_channel during cast combining the expanding concentric rings (`ikki_g_rings2.vpcf`,
  with its `ikki_g_wind.vpcf` child swirl disabled at runtime) with the multi-layered 3D WC3 vortex
  (`az_airfloww12.mdx` inner/outer counter-rotating layers + `sprint_cast_base.mdx` ground ring and
  release burst, tinted by active Shura); owner-only screen-space ikki_g_red_overlay (with smooth
  EndCap fade) and YH-G_ost / YH_G_ost2 music during the slow.
- shortcut: although `RenderProjected` is implemented, `UnitViews.Ikki.cs` still starts the
  owner-only screen-space ikki_g_red_overlay directly instead of ikki_g_red_wave.

### T — Heavy Slash (`IkkiT`, ikki_t.lua)

- Cast 1.2 seconds, also under F; cooldown 50 seconds from completion (KV, overriding
  stale addon documentation). The cast plays spell_channel_one at 0.75. Enemies in
  the forward 270-degree sector within 385 receive 80% movement and 98% turn slow
  (`HeavySlashSlowModifier`, tagged with cast id) for 1.5 seconds on their own clocks.
  Leaving the area keeps the slow. Interrupting before the first strike removes only this
  cast's slows. Slow percentages feed movement and `Unit.CurrentTurnRate`; absolute
  move-speed overrides retain their existing precedence; action and attack clocks are
  unaffected.
- Completion captures F's timing state: new_3 at 1.5 for 0.5 seconds (0.2 with F),
  then spell_channel_three at 1.5; hit after 0.16 seconds without restarting that clip.
  The same lock remains for 1.34 seconds after the hit (1.1 with F), followed by an
  unlocked 0.05-second animation tail. The newest two supported orders are buffered
  during the post-cast lock and replay after it. Stun/death cancel the sequence and queue.
- While preparing or winding up, a living enemy starting a custom ability (or releasing
  `ZenitsuW` / `ZenitsuCombo`) within 500 (inclusive, current positions) triggers the first
  strike immediately, skipping all remaining preparation and hit delay. Allies, R's native
  toggle, passives and starts after the swing begins do not trigger it. Reactions run before
  the new ability's start hook; ordinary instant abilities still execute afterward as in Dota.
  Reaction, slow and hit checks enforce `Simulation.CanHitEnemy`, `Unit.IsTargetable`,
  `Unit.IsProtected` and `Unit.IsComboProtected`.
- First hit: AGI times 2.535 and 1.2-second stun, with a 0.2-second frontal 270-degree
  defense on Ikki at base LVL1 (F raises it; `ParryKind.None` by default, `ParryKind.Deflect`
  with `IkkiTalents.BladeParry`). No knockback. Both hits ignore defenses without breaking
  them; book W's area immunity is respected. With `IkkiTalents.PhantomStrike`, T cannot be
  released early during preparation (fires on full preparation or enemy skill/item reaction),
  shows its expanding search radius (`500 × charge`, `IkkiT.MaxTeleportSearchRadius`, via
  `Ability.AmbientRangeHintFor`) with the 500 u outer limit ring while preparing, and on
  completion/reaction immediately teleports behind the nearest visible enemy at
  `IkkiT.TeleportBehindDistance` (275 u) facing them and strikes on the same tick (skipping
  `HeavySlashStage.Windup` and `IkkiT.HitDelay`). With `IkkiTalents.ShuraMastery`, T hits reset
  Shura's blink cooldown.
- Surviving first-hit targets receive current AGI times 2.1125 and a 1.5-second stun one
  second later on Ikki's clock. No new range/sector test. The delayed hit survives
  recovery interruption, caster death and later casts, and ignores dead targets.
  Stages, event counters, per-cast slows, pending hits and buffered orders are serialized,
  and `UnitViews` deduplicates impacts while preserving animation/impact counters across replay.
- Dota particles: sword flare follows attach_sword for 2 seconds, world-space blade
  slash gets CP2.x = facing degrees and a 1-second registry lifetime; both hits play
  the red impact at each victim's attach_hitloc for 1 second, including its child effect.
  All four particle definitions have supported functions and no unread fields.
- The sword's original light_glow_01 and basic_flare_rays textures are imported from
  the engine's core VPK at their source paths; no runtime texture substitutions remain.
  Not ported: decoy takeover of Ikki T's cast visuals/state.

### D — First Level (`IkkiD`, ikki_d_passive.lua)

- Automatic, no cast order by default (`Ability.IsPassiveFor`). First enemy dash or custom
  projectile within radius 750 (inclusive) slows by 85% for 1 second of Ikki's ordinary
  clock; passive cooldown 20 seconds (15 seconds with `IkkiTalents.PhantomStrike`), beginning
  at capture. With `IkkiTalents.PhantomStrike`, D also becomes clickable on an independent
  45-second active cooldown: pressing D grants a 3-second no-CD overdrive window (slowing
  multiple attacks without triggering passive CD, `-0.5 s` remaining duration per proc).
  Numbers come from KV. D remains in the HUD while the book is open.
- Attacks born inside are caught immediately; others are checked in creation order
  after movement and before clashes. Each dash and projectile carries an `AttackClock`
  with global creation ids; its multiplier and D slow scale movement and lifetime together.
  Utility dashes and the non-colliding E marker count.
  Allied attacks and explicitly immune projectiles do not trigger it. Stun does not disable D.
- Only the captured attack's movement, lifetime and attached animation/effects slow.
  The owner's other actions and cooldowns keep their clock; range is unchanged. One
  attack per Ikki at a time, no overlapping slows on an attack, no second capture of
  that attack by the same Ikki. An attack ending releases the capture immediately.
- Slow duration and cooldown continue after Ikki dies. Other attack-clock multipliers
  survive expiry; clocks, capture history and the separate proc event survive snapshots.
- Dota icon and both effects: permanent radius ring (also on death), CP1.x = radius;
  following proc burst removed after 2 seconds on Ikki's clock. Invisible enemies' rings
  are hidden. Imported textures, SetToCP and MovementPlaceOnGround (sampling `MapNavGrid`
  height via `ParticleSystem.GroundHeight`) are supported; `Unit.ArePassivesDisabled`
  suppresses procs.
- Not ported: decoy-model ring handoff for `Loadouts.HeroDecoy`.

### Q — slash (`IkkiQ`, ikki_q.lua)

- No target. Cast `custom_cast_time` (0.36 s) on Ikki's clock; cooldown `custom_cooldown`
  (3.5 s) from completion; a stun during the cast cancels it and still starts the cooldown.
- On completion, along Ikki's facing at that moment (not the cursor): every live enemy whose
  origin is within `hit_radius` of his origin and inside `hit_angle` around the facing
  (boundary included) takes agility × `damage_multiplier` magical damage (Pure with
  `IkkiTalents.BladeParry`). Survivors get a `stun_duration`
  (0.625 s) stun on their own clock and a `knockback_distance` push along the facing over
  `knockback_duration` of Ikki's clock, no lift. The hit ignores defenses.
- Ikki gets a `duration` frontal defense, LVL = KV CombatLevel (1), arc `defense_angle`,
  deflecting (`ParryKind.Deflect`), and a 0.14 s control lock (WC3 staging: strike at 0.36,
  unpause at 0.50; the Dota copy had 0.1). With `IkkiTalents.BladeParry`, any successful
  parry resets Q's cooldown.
- View: attack_2 at rate 1.25 from cast start, held through the lock, then at rate 1 until
  Ikki gets an order or the clip ends (WC3: the pose runs until the next order; the Dota
  copy cut it at 0.46 s). ikki_slash at completion with CP0 at Ikki facing his way,
  CP2 = (facing angle in degrees, 0, 0). Camera shake for Ikki's player: WC3 magnitude 10.5
  for 0.3 s.
- Not ported: Len's cast takeover (CustomCastVisual).

### W — guarded dash (`IkkiW`, ikki_w.lua)

- No target. The cast is a 0.40 s stance (`IkkiW.StanceTime`, WC3; the KV's
  `custom_cast_time` 0.35 is the Dota copy's): Ikki gets a frontal defense for the
  cast, LVL = KV CombatLevel (1), arc `defense_angle` (180), `ParryKind.None` by default
  (`ParryKind.Deflect` with `IkkiTalents.BladeParry`); a stun cancels the cast and the
  defense, cooldown `custom_cooldown` (18 s) still starts.
- With `IkkiTalents.BladeParry`, a parry during the stance (an attack of its LVL or lower
  in the arc) turns Ikki back along the attack and completes the stance at once into the
  dash, one LVL higher (cap 5), while resetting Q's cooldown.
- The dash: along the facing, `dash_distance` 650 at `dash_speed` 2551.5 (0.25 s),
  hit reach `dash_hit_radius` 150 sideways and `dash_hit_forward_radius` 90 ahead (plus the
  target's hull), front only, `collision_radius` 120 against other dashes, LVL as above.
  It stops on the first enemy touched, at the contact: agility × `damage_multiplier` (1.93375),
  `hit_stun_duration` 0.5 s stun, `knockback_distance` 75 along the dash over
  `knockback_duration`. A defense of its LVL blocks it (stops at contact) or deflects it 90°
  aside. An enemy dash touching it clashes by LVL.
- Completed or hit (WC3: every dash ends in a strike): a Q-shaped strike at the stop point,
  Q's `hit_radius` 260 / `hit_angle` 230 with W's damage, stun and push, sparing the target
  already hit; Q's frontal defense (`duration` 0.2 s, `defense_angle` 230, LVL 1,
  `ParryKind.None` by default or `ParryKind.Deflect` with `IkkiTalents.BladeParry`);
  a 0.12 s control lock (WC3 Kurogane_Hold_1; the Dota copy had 0.16). W's own KV
  hit_radius 180 / hit_angle 230 are unused. Blocked, clashed or stunned: none of this.
- View: spell_ready at 1.5 during the stance (WC3); at the dash ikki_w_maybe following Ikki
  and spell_two at 2 (WC3), frozen after 0.2 s of the dash; completed or hit, it resumes at 1.5 and
  plays on until an order or its end (WC3), with ikki_slash (CP2.z = 0.1), a camera shake for
  Ikki's player (WC3 8.5 for 0.3 s) and on a hit ikki_w_hit. A deflected dash shows
  parry_ember at its dasher.
- Targeting uses `Simulation.CanHitEnemy`, dash end settles via `Simulation.FindClearSpace`,
  and post-cast locks support `Unit.BufferedOrders`. Not ported: Len's cast takeover
  (CustomCastVisual).

### E — marker and recast (`IkkiE`, `IkkiEE`, ikki_e.lua)

- E: point, instant, cooldown `custom_cooldown` 22 s. Ikki turns to the cursor at once (WC3
  SetUnitFacing; Dota does not turn) and becomes invisible for `invisibility_duration` 1 s
  (`InvisibleModifier`: enemies do not see him; any cast or damage he deals ends it). A
  marker flies from him toward the cursor: `projectile_distance` 600 at `projectile_speed`
  1200, then `slow_duration` 0.5 s at `slow_speed` 150 (675 in 1 s). It hits nothing and
  dies with Ikki.
- While the marker flies, the E key casts the recast (`IkkiEE`, slot 3, `IkkiE.Recast`).
  At its start the marker is spent; Ikki appears on it, facing its flight, with a frontal
  defense for the cast (LVL 1, `defense_angle` 180, `ParryKind.None` by default or
  `ParryKind.Deflect` with `IkkiTalents.BladeParry`). A stun drops the defense.
- Strike at 0.28 s (`IkkiEE.StrikeTime`, WC3; KV `custom_cast_time` 0.32 is the Dota
  copy's): enemies within `hit_radius` 240 of a point `IkkiEE.StrikeOffset` 85 ahead
  (WC3's strike point; Lua uses the sword attachment) take agility × `damage_multiplier` 2.7625
  and a `stun_duration` 1.3 s stun, ignoring enemy frontal defenses (like `IkkiQ`; `IkkiEE`
  keeps its own frontal cast defense).
  Then a 0.12 s lock (WC3 unpause at 0.40; the Dota copy had 0.2).
- View: the marker draws ikki_e_main (CP0 at the spawn, then bound to the ghost's sword by the
  effect; CP3 position, CP1 ahead by the speed, CP2 speed),
  ended by its endcap when it runs out, dropped when spent. The recast plays spell_four at
  1.5 from the landing and on until an order (WC3), ikki_e_hit at the strike point, a camera
  shake of 8.5 for 0.4 s for Ikki's player (WC3).
- Visibility respects `Simulation.HasTrueSight`, invisible allies/self render translucent
  (`HeroTranslucent.shader` + `HoverOutlineRenderFeature`), landing settles via
  `Simulation.FindClearSpace` + `Simulation.ClampBlink`, and strike targeting uses
  `Simulation.CanHitEnemy`.
- Not ported: WC3's ghost clone along the line and afterimage at the landing. WC3's push of
  120 and its strike numbers (r 325, AGI × 22) are mechanics: Dota's kept.

### F — Combat Boost (`IkkiF`, `CombatBoostModifier`, ikki_f.lua)

- F: no target, cooldown `custom_cooldown` 60 s (once per round via `IkkiF.Used` when
  `RoundState.Enabled`, reset each round). A 1.5 s stance (`IkkiF.StanceTime`, WC3; KV
  `custom_cast_time` 2 is the Dota copy's); a stun cancels it and the cooldown is paid.
  Then the boost for `duration` 30 s.
- Boost: `bonus_agility` +30 (`Unit.Agility`), walk speed `movespeed` 650
  (`Unit.CurrentMoveSpeed`), `level_bonus` +1 on Q, W and E2 LVL (defenses, the W dash and
  its counter; capped at 5). `ItemId.IkkiRelic` only unlocks `IkkiCombo` (G).
- Faster skills (WC3 staging): Q casts in `buffed_cast_time` 0.24 and pauses
  `IkkiQ.BoostedPostCastLock` 0.12; W's dash end pauses `IkkiW.BoostedPostCastLock` 0.06; E2
  strikes at `IkkiEE.BoostedStrikeTime` 0.18 and pauses 0.12.
- Blink: an attack-move order (A + left click) teleports Ikki toward the point, up to
  `teleport_range` 500, facing it (clamped and settled via `Simulation.ClampBlink` +
  `Simulation.FindClearSpace`); then `teleport_cooldown` 8 s, during which attack-move is a
  plain move. A Q that dealt damage makes the blink ready at once (with
  `IkkiTalents.ShuraMastery`, W, E2 and T hits also reset the blink).
- Red capstones (`IkkiTalents`): both require manual F cast and last permanently once activated
  (undispellable and not consumed by `IkkiFF`/`IkkiCombo`).
  `IkkiTalents.EternalShura` («Пылающая Шура») starts at `550` base Shura MS (`-75` via
  `IkkiTalents.BurningShuraMoveSpeedPenalty`), stacks HP burn every second
  (`CombatBoostModifier.BurnStacks`, `+0.1%` MaxHP/s per stack via
  `IkkiTalents.BurningShuraHpBurnPctPerStack`; when a burn tick would kill Ikki, leaves Ikki at
  `1` HP and ends `CombatBoostModifier` instead of killing him) while empowering Ikki every second
  of burning (`+0.25` all stats, `+3` MS, `+0.2%` dash speed/s, `-0.05` s cast time per 10 s on
  non-combo skills), adds `+5%` of Ikki's missing HP as bonus damage on all Ikki skills
  (`IkkiTalents.BonusLostHealthDamage`), and lets `IkkiCombo` (G) allow healing with no extra G HP
  drain (`IkkiComboTimeSlowModifier.DisablesHealing` = false, `IkkiComboTimeSlowModifier.DrainsHealth` = false).
  `IkkiTalents.CursedShura` («Итто Расэцу») adds +30 to all stats from Shura (+45 AGI total),
  raises speed by +75 (700) with move-speed slow immunity (`Modifier.MoveSpeedAbsolute`, whereas normal
  and Burning Shura now use slowable `Modifier.MoveSpeedBonus` + `Modifier.MoveSpeedCap`), reduces cast times by 0.1 s while active (scaling cast animation
  speed via `Ability.CastAnimationRateScale`), raises G time-slow cap to `65%` and halves
  `IkkiShuraDrainModifier` stacks on G activation (no extra +1 LVL,
  no HP drain), and stacks an undispellable `IkkiShuraDrainModifier` (-1 STR/AGI/INT, -3 move
  speed, and -0.2% dash speed per second via `Modifier.DashSpeedPercent` /
  `Unit.DashSpeedMultiplier`, applied inside `IkkiF.EffectiveMoveSpeed` as well as
  `Modifier.MoveSpeedBonus`, plus `+0.05` s `IkkiShuraDrainModifier.CastTimePenalty` every `10` s
  on non-combo abilities with non-zero base cast time, leaving `IkkiCombo` G and instant skills untouched).
- White talents (`IkkiTalents`): `IkkiTalents.HonedTechnique` (+12 AGI),
  `IkkiTalents.SwordsmanVigor` (+300 max HP), `IkkiTalents.ShuraStride` (+40 MS incl. Shura,
  +125 blink range, -2 s blink CD), `IkkiTalents.KeenEdge` (+0.325 × AGI Q, -0.5 s Q CD,
  +30 Q radius), `IkkiTalents.PiercingLunge` (-3 s W CD, +125 W dash, +0.325 × AGI W),
  `IkkiTalents.ElusiveShadow` (-3 s E CD, +0.5 s E invis, +0.455 × AGI E2),
  `IkkiTalents.MasterPages` (-2.5 s Book Q/W/E CD, +100 Book dash/cast range), and
  `IkkiTalents.FirstLevelEye` (+150 D radius incl. `ikki_ring_always.vpcf` ring, +0.25 s D slow,
  -8 s T CD). No magic resistance on White talents.
- View: spell_channel at 1 for the stance with `war3mapimported/supershinythingy.mdx` on right
  palm (`bone_016`, fallback `bone_010`), camera noise 30 for 0.7 s and triple WC3 burst (`bbb.mdx`
  1.0 s, `tx_white2.mdx` 0.4 s, `ldqs_tx.mdx` 0.4 s stand + 2.0 s death flipbook) at completion;
  persistent `avengermissile.mdx` palm trails (`bone_025`, `bone_016`) + WC3 0.20 s moving `"walk"`
  hero afterimage clones while boosted; `bbb.mdx` + `white-qiquan.mdx` at each blink's departure;
  Q at 1.5, W's dash end at 2, E2 at 1.75 while boosted. HUD slot F, state "ШУРА".
- Not ported: WC3 terrain vertex ripple (TerrainDeformationRippleBJ, static map mesh),
  the speed limit 750.
  WC3's end-of-buff pause and cripple and its speed 950 / blink 600 are mechanics: Dota's kept.

### F-F — boost dash (`IkkiFF`, ikki_f.lua)

- During Combat Boost, F's slot swaps to F-F, including with the book open, when
  `IkkiTalents.ShuraMastery` is unlocked. Independent `25`-second cooldown.
- Instant point cast captures the direction, falling back to facing for a zero-length
  aim, and sets `IkkiFF.PassThroughTerrain` when cast at `<= 50%` HP (`IkkiFF.PassThroughHealthFraction`).
  `IkkiFF` advances through `BoostDashStage`: preparation is a separate 1.2-second
  harmless dash, accelerating from 64 to 182 (147.6 units). It ignores D and sets
  `Unit.IsDirectOnly` so only direct unit-target effects can affect Ikki.
- Then an attacking dash travels 900 at 4200 (`DashTerrainMode.PassThroughAndSettle` when
  `IkkiFF.PassThroughTerrain` is set, otherwise `DashTerrainMode.Stop`), with side/forward reach 120 plus hull,
  front only, base LVL 3 without F's bonus (`Simulation.BoostCombatLevel` still applies
  `Unit.CombatLevelBonus`, e.g. `IlyasvielBlessingModifier`). Each enemy is hit once, without
  stopping, for current AGI times 6.5 plus 22.75% of Ikki's current missing HP (Pure damage)
  and stunned for `IkkiFF.StunDuration` (`1` s). No knockback.
- Equal/higher defenses block normally; dash clashes and parries use the common system.
  Completion, blocking or a clash freeze the pose for 0.2 seconds. A miss immediately
  costs 35% of current HP (minimum 1) and stuns for 2 seconds; the pose holds for 0.2.
  Stun interrupts either moving stage without a miss penalty. Every strike-stage end
  spends F and removes `IkkiComboTimeSlowModifier`; an interrupted preparation preserves F.
  Death clears the sequence.
- The soft lock stores the newest two move/attack-move/cast orders, replaying them
  when control returns. Phases, direction, impact flag, events, `IkkiFF.HitTargetIds`
  (deduplicating per-victim impacts through dash completion) and queue are serialized;
  `Simulation.ReadState` validates that active F-F stages have a matching dash.
- One spell_channel_two clip changes rate without restarting (0.05 during preparation,
  0.7 during the strike), then freezes. Clip and sword rays use the current dash clock.
  The sword follows attach_sword1; CP1 has the hero's facing, and a control-selection
  rebind destroys attached sword effects. The one-shot rope spans the full route
  at height 128, with CP0 facing along the captured direction and CP3 at the end.
  Its particles and 1-second registry lifetime follow the strike clock, including D.
  Ending the dash releases D's factor from the remaining particles.
- Five active particle definitions (eight including disabled children) use supported
  functions with no unread fields. Added the two required VRF initializers. Five
  new native Dota textures; the existing missing-glow alias also serves F-F.

### R — book (`IkkiR`, `IkkiBookDash`, ikki_r.lua and ikki_common.lua)

- Instant toggle, no cooldown. Q/W/E become book dashes; R and F stay available. Closing
  preserves movement, a cast or a dash. Opening waits for a cast, dash or recovery lock
  (up to two queued R toggles); stun still allows opening or closing the book immediately
  (`Ability.CanUseWhileStunned`, clearing any queued toggles). Toggling the book preserves
  invisibility. Death closes the book and clears its queue.
- E's flying marker survives opening; its recast is inactive while the book is open.
  Closing restores the recast if the marker still flies; expiry does not replace book E.
- Each book dash is instant, does no damage or stun, and starts its own KV cooldown
  (10 s). Q/W use facing; E needs a living visible ally/enemy other than the caster.
  Q/E lock movement and other casts while travelling; R can still close the book.
- Book Q: 550 forward at 1250, LVL0, no unit hits or attack clashes. Another book Q
  during its dash bypasses its cooldown, ends the dash, closes the book, clears normal
  Q's cooldown and starts that Q's usual cast. At any dash end, an overlapping Ikki
  searches backwards toward the start in 8-unit steps; a free current position stays.
  With `IkkiTalents.BookMastery`: grants `1.5` s invisibility and uses `DashTerrainMode.PassThroughAndSettle`
  (passing through walls and settling locally via `Simulation.FindClearSpace`).
- Book W: 550 backward, retaining facing, linearly accelerating from 300 to 1000 over
  0.30 s of its own clock. The dash budget includes that interval. Any new move,
  attack-move or cast order ends W and executes; R toggles without cancelling W.
  LVL = KV CombatLevel (1), raised by Combat Boost (and `+1` with `IkkiTalents.BookMastery`).
  An enemy dash of higher LVL or already parried passes through; equal/lower LVL is deflected
  90 degrees aside (or toward the attacker's nearest visible ally hero with `IkkiTalents.BladeParry`
  via `IParryRedirectAbility`) and spares Ikki. Equal LVL ends W at the end of the collision tick;
  lower LVL lets it continue. With `IkkiTalents.BookMastery`, deflecting an attack resets Book W's
  cooldown and grants `1` s invisibility. Dash collision radius is Dota DashManager's default 120.
  Throughout W, Q/W/E2 area strikes and dash hits skip Ikki; direct damage and stun can still land.
- Book E: cast range 600 validated at `Simulation.SeenPosition`, closing the book and
  clearing regular Q's cooldown on execution (even if already at contact). Tracks the
  target's live position during the `1500`-speed dash (`DashState.TargetUnitId`,
  `DashState.TargetStopDistance`, `DashState.MaxTrackDistance`, `DashState.TargetBehind`),
  stopping 64 before contact (`2` × `Simulation.HullRadius` + `IkkiBookDash.StopMargin`) and
  capping pursuit travel and tracking distance to `IkkiBookDash.MaxPursuitMultiplier` (`1.25×`:
  `750` u base / `875` u with `IkkiTalents.MasterPages`), cancelling tracking on target death,
  vanish (`Unit.IsHiddenByItem`), `Unit.IsComboProtected`, distance limit, or parry/deflect.
  With `IkkiTalents.BookMastery`: grants `1.5` s invisibility, lands behind the target facing
  their back, and applies `IkkiBookEmpowerModifier` (`+25%` damage on the next `IkkiQ` within `2` s).
  Target ids travel through input resend packets; invalid, self, dead, out-of-range
  and invisible enemy targets are rejected before spending cooldown.
- View: Dota icons; dash clips spell_one / spell_ready / walk at rate 1, stopped at
  dash end. The user makes book effects in Unity. No Warcraft reference was used.
- Q backtracking checks `MapNavGrid.IsTraversableInZone`, Q/E dashes support
  `Unit.BufferedOrders`, and R's toggle queue and book W projectile deflection are
  implemented.

## Zenitsu

### Q — Thunderclap Dash (`ZenitsuQ`)

- The first Q locks the aim and charges for up to 3 seconds on Zenitsu's clock.
  Press Q again to release early, or the dash launches automatically at full charge.
  Release and stun interruption start the 15-second cooldown. Stun cancels the charge.
- A straight dash up to 1200 units (explicit duration `Distance / speed + TickDt` so low-charge dashes cover full distance) hits each enemy
  ahead once within 120 sideways. Charge scales speed from 1000 to 3000, damage from
  1.5 to 3.5 × agility and stun from 0 to 2 seconds. At half charge it reaches LVL2.
  Partial charge deals magical damage, using the target hero's KV resistance.
- Full charge reaches LVL3 and deals pure damage. During that dash, only directly
  targeted effects can hit Zenitsu. A dash of LVL3 or higher can still clash.
- Plays the model's spell9 charge and spell15 dash. The existing Dota charge and
  lightning systems follow the corresponding clocks. At full charge the lightning hides
  the mesh and leaves the ground ring and unit targetable. Release plays either original
  Zenitsu.Q sample. Portrait and icon come from the addon.
- Q spends up to three units from D's reserve on start. Three units release the
  full dash immediately. A smaller reserve shortens the remaining cast time, and an
  interrupted cast returns its accumulated charge to the reserve.

### W — Zig-Zag Thunder (`ZenitsuW`)

- Hold W to aim and release the key to lock the cursor point and start charging.
  The local route preview uses the same waypoint calculation as the simulation, first with
  the cursor and reserve, then with the locked aim and active charge.
  Press W again to launch early. The full three-second charge launches automatically.
- W uses the same charge, reserve, cooldown, mark threshold, stun and defenses as Q.
  Its own cooldown starts on release or interruption. A release can trigger a nearby
  Ikki T reaction. An interrupted W refunds charge.
- Charge determines how many of the six legs the dash takes. The full route ends
  at the cursor, clamped to 300–2000 units. Fewer legs keep the forward step size
  and end closer. Intermediate waypoints alternate 320 units to each side.
- Each enemy is hit once along the route, with an extra 1 × agility per completed
  leg added to the charge-scaled damage. Each leg resolves hits and clashes along
  its actual path. At dash end Zenitsu faces the original final leg, then D can burst.
- W reuses the spell9/spell15 poses and existing Dota charge and lightning particles.
  The icon and Zenitsu.W release sound are original Dota assets.

### E — Thunderclap Lift (`ZenitsuE`)

- First E locks direction and charges for up to 3 seconds, consuming D's reserve.
  Second E releases early. The 1200-unit dash scales from 1000 to 3000 units/s,
  LVL1 to LVL3, 1.5 to 3.5 × agility damage and 0.5 to 2.5 seconds of stun.
- A partial charge hits all enemies along the route with magical damage. At one
  unit of charge it also marks surviving victims for the ordinary D finisher.
- Full charge deals pure damage to the first enemy only and drags that living
  enemy along the resolved dash after hits and clashes. It uses the same direct-only
  protection as full Q/W, and full E sets `ZenitsuD.FinishDuration` to its flight duration
  while suppressing the ordinary D finisher pose and clear sound.
  A completed dash lifts both participants for `ZenitsuE.AirDuration`; the
  caster reaches 800 units and the target 600 after `ZenitsuE.RiseDuration`.
  The target descends slowly until the caster catches it during `ZenitsuE.FallDuration`.
  Snapshots carry motion ownership, flight progress, initial heights and effect events;
  flight height is derived from that state on the same own/remote timeline as horizontal
  position (view-only; hit tests stay planar).
- At normal landing the victim takes another 1.5 × current agility as pure damage,
  then D's mark bursts for its ordinary magical damage. Flight ticks before D's finisher
  using the caster's clock (including during stun), blocks all orders and loses the dash's
  area protection.
- An external stun makes both participants fall from their current heights in
  0.2 seconds with a separate hard lock through the fall; landing damage and D's burst cancel.
  Every new dash, knockback and blink entry point releases a displaced unit's E claim.
  A displaced victim receives no landing damage; a displaced caster releases control and
  cancels the mark while the victim finishes its flight. Death safely releases the pair.
- E's icon, hit/lift/drop sounds and particles are original Dota assets. The flight
  uses the imported clip named 1 at 0.7×, rise/fall beams with CP0/CP3, hidden falling
  lightning, landing dust and the supported parts of the aftershock. The ground ring
  and camera focus stay at ground level; health bars follow the airborne models.
- `RemapDirectionToCPToVector` sets landing shockwave normals radially from CP3,
  preserving the source's rotation, scale, previous-step rate and particle-strength blend.
  Its debris glows bind to parent particles and inherit their positions and fivefold size.
- `RenderProjected` decals and `RenderDeferredLight` lights are supported on the stock
  aftershock (shortcut: decals project onto scene depth without per-layer filtering, and
  light cookies are ignored). Its original flare textures load from core, and camera shake
  uses the existing view hook (C_OP_RenderScreenShake is not ported).

### R — Thunder Launch (`ZenitsuR`)

- Locks direction and charges for up to 6 seconds, spending up to 6 from D's reserve.
  Press R again to release. Cooldown is 30 seconds; interruption refunds gathered charge.
- Below 3 charge: the ordinary 1200-unit dash, speed 1000–3000 interpolated over all 6
  charge, LVL1, 1.5–3.5 × current agility and up to 2 seconds of stun; surviving hits
  with at least one charge mark D. Damage is magical below full charge.
- From 3 charge: speed 2000–3000 and LVL2 (LVL3 at full). The first target takes the
  initial hit without a D mark; the dash stops 500 beyond its projection, extending
  past the original range when necessary. A lethal hit does not start the series.
- The victim rises from the serialized launch state under the source's quadratic-drag arc
  to 1000 units at 0.82 seconds and lands after 2 seconds. Its lift/stun cover the series
  plus the remaining approach. R owns only its victim's vertical motion;
  ordinary knockback is blocked while R owns the lift, while a newer dash or blink releases
  that claim. A captured height blends out during flight. The lift keeps ticking after caster death.
- After a 0.3-second pause, one harmless routed dash circles eight chords of radius 500,
  each nominally 0.1 seconds; circle speed is geometric so progress stays independent of
  dash speed, and circle routes are validated with the fixed point bound. Back at the stop
  point, spell9 winds up for 0.6 seconds, facing the target every tick. The final dash crosses
  its current ground position and ends 500 beyond it. All enemies hit take the same agility
  damage, 1.5 seconds of stun and D marks; normal completion starts D's usual finisher.
- All three charged dashes hide the model, set `Unit.IsDirectOnly` starting at half charge
  (unlike full charge on Q/W/E), and hold a clash floor at their current LVL. Only 6 charge
  changes both hits to pure damage. Stun/death interrupts the caster's sequence and releases
  its lock; movement and ability orders cannot interrupt the locked stages. Killing the primary
  during the final dash does not suppress collateral hits further along it. Snapshots carry
  stage timers, motion ownership, charge and every impact target.
- 4 roots / 22 active effects (charge, simple dash, hidden dash, and
  `particles/main/vfx/vfx_hit_impulse.vpcf`), `spell9`/`spell15`, icon and
  Zenitsu.R/Zenitsu.E.Drop audio are connected: the dash follows CP2 on the caster + dash clock,
  charge and the lifted victim's impulse follow CP0 on the caster clock, retained impact sounds
  replay once, legacy vpcf45 sphere/offset fields map through VRF upgrade rules to the transform
  initializer, and original shockwave/flare textures load at authored paths without aliases.
- `RenderDeferredLight` on the three light children illuminates the arena/models via
  `VfxLightPlayer` (shortcut: light cookie textures are ignored).

### T — Thunder Dance (`ZenitsuT`)

- Unit-target charge up to 6 on the caster's clock, spending up to 6 from D's reserve.
  Press T again anywhere to release the captured target. The current KV limits the
  initial target to 3000; release uses its current seen position without another range check.
  Interruption refunds held plus spent charge and starts the 30-second cooldown.
- From charge 3, every 0.25 seconds enemies within 256 take 0.325 × agility magical
  damage and a 0.3-second stun. Area protection excludes them. Pulses stop on release,
  stun or death; the original seal starts with the first pulse.
- Within 400 on release: an area opening hit of 0.975 × agility, then 4–8 straight
  passes around the fixed target position, endpoints 500 away and rotated 15 degrees.
  Count is floor((4 + floor(8 × progress)) / 2) + 2; speed retains the source's
  old-route length divided by its 0.75–1.2-second duration and then by two.
  Each leg can hit each enemy once for 0.975 × agility and stun for one second.
  Opening and passes do not mark D. They ignore directly protected victims.
  Death of the primary or displacement by 300 from the center stops the series.
- From charge 3, a completed close series holds spell9 for 0.7 seconds, facing the
  target at windup start. Then a 1200-unit dash aims at its current position, moving
  at 3600–6000 with fixed 1.95 × agility damage, 1.5-second stun and D marks.
- Beyond 400, targets at most 1050 away get the final dash directly. Farther targets
  get a harmless fixed zigzag: ceil((distance - 250) / 400) jumps, capped at eight,
  alternating 420 to each side, plus the on-axis endpoint 250 short of the target.
  Each route point takes 0.2–0.1 seconds on average by charge. After a 0.5-second
  spell9 hold, the final dash aims again and travels 1200 at 1200–6000 speed.
  Hits deal 0.975–3.9 × agility, stun for 0–2 seconds and mark D when sufficiently charged.
  A target escaping the actual dash receives no guaranteed damage.
- All dashes use LVL1/2/3 for charge below 3 / from 3 / full 6; passes use per-leg
  contact history. Protection and model hiding begin at 3; damage becomes pure only at 6.
  Only the final dash carries direct context to its primary target while collateral remains area damage.
  Completed final dashes use D's ordinary finisher. Stun/death or newer forced movement cancels
  the sequence/lock; snapshots retain target, route center, progress, pulse schedule and stage timers.
  A reflected close series ignores primary loss, hits both teams and never starts a finisher.
- The charge stretches spell9 over six units; dash phases use spell15. 48 active effects (charge,
  simple/protected lightning, canonical close-pass trail/endcap overriding stale compiled copies,
  opening aftershock, charge seal) plus implicit `SpriteCard` defaults `base_sprite` and
  `base_trail` from the Dota VPK, T icon, voice, and deduplicated final-contact drop audio are
  connected. Pass trail updates CP2 on the drawn dash clock (`Effect.Stop` runs its endcap); seal
  follows CP0 on the caster clock (`ParticleSystem.Restart` preserves live particles/age while
  restarting burst/finite emitters and path/warp/count state); opening aftershock renders the stock
  Source sphere (`Assets/Art/Vfx/Models/SourceSphere/README.md`: 354 verts / 648 tris,
  `ParticleModelSkins` skin 12 `sphere_shield` with additive blend, backfaces, color/translucency
  maps, and 90° UV rotation on neutral-light `Fbt/ParticleModel`).
- shortcut: C_OP_RenderScreenShake remains unsupported in the shared aftershock renderer
  (source data retained; `RenderProjected` decals and `RenderDeferredLight` lights are
  implemented, without per-layer decal filtering or light cookies); `MaintainEmitter`
  uses authored counts without particle snapshots (none bound here), and `PinParticleToCP`
  center-distance release uses live position bounds (seal uses no-break mode).

### F — Godspeed (`ZenitsuF`)

- Current Dota Lua/KV only, explicitly requested by the user; no Warcraft staging.
  F is hidden/unlocked by Yellow 4 (`ZenitsuTalents.RicochetFlash`, not `ItemId.ZenitsuRelic`),
  plans for 15 seconds (12.5 s with Yellow 1 `ZenitsuTalents.OverchargedMarks`),
  spending up to 10 (7.5 with Yellow 1) of D's reserve as initial progress.
  Gathered charge caps at 10 (7.5 with Yellow 1); the remaining 5 s can be used to place up to 10 points.
  Cooldown is 75 seconds on release, timeout or interruption.
- `ZenitsuRouteOrder` swaps Q/W through `Simulation.ActiveForm` into route actions without
  restarting the cast. Q adds up to one segment per whole charge, at most ten. Each segment
  starts at the preceding virtual endpoint, clamps to 1000 units and rejects clicks closer than
  16 units. Own route beams and precast effects are private; enemies see the original warning
  line and allies see neither (`UnitViews.RouteCamera` follows each new planning endpoint, and
  route particles follow owner/enemy visibility).
- W releases early; timeout releases at full charge. No recorded points means no
  blast or dash. Movement and other skill orders cancel planning, refund gathered
  charge to D and restore Q/W. Stun, including a sub-tick stun, also cancels planning.
- A recorded route releases an original blast, pushing enemies within 400 by 350
  over 0.25 seconds without damage or stun. Area-protected targets are ignored.
  Spell8 then plays for 1.5 seconds with all orders locked. This timer survives stun;
  death cancels it. Knockback/teleport does not shift the recorded world points.
- The LVL3 routed dash uses the same segment collision and snapshot code as W (retaining
  route state, release/strike events and hit IDs in snapshots) across all recorded legs at
  1000–10000 units/s. Each enemy is hit once for charge fraction × 10 × current agility and
  stunned for 0.1–3.5 seconds. Full charge deals pure damage; partial charge deals magical
  damage. F hides the model under the original lightning without area protection or a clash floor.
  Surviving hits get D marks; only normal completion starts the ordinary finisher.
- Spell9 stretches over the remaining planning time after spending reserve. Release
  uses spell8; the hidden dash plays walk on its attack clock. Original charge, route,
  blast, strike and trail particles, icons and sounds are imported. The strike's stock
  Harpy sound event is played explicitly alongside Zenitsu.F.Strike.
- Supports `IlyasvielBlessingModifier` charge bonuses, `Simulation.HasLenOrderCancel`,
  `FogOfWarView` / `Simulation.IsVisibleToTeam`, `RenderDeferredLight`, and
  `ControlpointLight` (shortcut: `ControlpointLight` dynamic lighting uses neutral ambient
  white without a scene light probe sampler, and `RenderDeferredLight` ignores light
  cookies). Model/hitbox placement and bone attachment use the live animated hero,
  including hidden meshes. All active textures exist, supported operators have no unread
  fields, and the 63-effect tree is tested.

### G — Thunder combo (`ZenitsuCombo`, `ZenitsuComboDash`)

- Current Dota mechanics, staging, original effects, animations, icon and audio (index 9, hidden
  Q index 10; gated by `ItemId.ZenitsuRelic` when `RoundState.Enabled`). G charges `3` s without
  spending or gaining D reserve; `500` s cooldown starts on press; ordinary orders cannot cancel.
  During charge, `Unit.IsComboAnchored` takes damage while rejecting stun, knockback, E drag and
  R lift, pulsing every `0.25` s within `256` (`0.5 × AGI` magical damage, `0.3` s stun; skips
  area-protected targets).
- Overcharge (`ThunderComboStage`) deals `0.25 × AGI` magical damage within `400` (`2` s stun,
  `350` push over `0.25` s), grants `Unit.IsComboProtected` (rejecting enemy damage, modifiers and
  targeting), plays `spell8` (`1.5` s), blinks to the arena centre + `0.3` s pause + `3` s top-down
  camera transition (`UnitViews.OwnCombo`, framing active walkable zone bounds or
  `±ZenitsuCombo.ArenaHalfSize` `1500` u fallback via Unity FOV/aspect without altering saved zoom)
  into a `30` s hidden flight (model and HP bar hidden; `Ability.HidesHud` / `Simulation.HidesHud`
  hides all HUD chrome in `GameHud`, `HeroPanel`, `MatchMenu`, and `ScoreboardPanel`, leaving only
  the centered hidden Q button with a radial remaining-charge ring via `ZenitsuComboDash.ActiveWindowFraction`;
  wheel rotates ground-cursor preview and `Order` angle by `5°`). Lightnings begin gradually during the
  `3` s charge (`ZenitsuCombo.ChargeLightningFirstDelay` `0.55` s, accelerating from single bolts every `0.75` s)
  and reach full cadence from overcharge through flight (`1–2` strikes every `0.1` s at `25–100%` of arena/circle
  radius, `r = 172`, `5 × AGI` magical damage, `0.7` s stun, hitting allies too while sparing Zenitsu and
  protected/combo-protected units; if `ZenitsuCombo.LightningPityInterval` `1.0` s elapses without hitting any hero,
  the next strike aims directly at a random eligible hero inside the lightning zone; seeded random stream and
  `ZenitsuCombo.LightningPositions` serialized).
- From `ThunderComboStage.Overcharge` through combo end, `Ability.GrantsEnemyFogVisionActive` /
  `Unit.GrantsEnemyFogVision` / `Simulation.HasTeamEnemyFogVision` reveals non-invisible (or
  true-sighted via `Simulation.HasTrueSight`) enemy units—excluding `UnitKind.Ward` and
  inactive masters—through fog of war (`Simulation.IsVisibleToTeam`), and `FogOfWarView`
  stamps unobstructed `320`-unit reveal circles around visible enemies while `UnitViews` always
  renders own combo lightning strikes even over fogged empty terrain.
- Hidden Q spends `3` s flight charge once, holds `spell8_reserve` `0.25` s at `1.2×`, blinks
  `0.3` s, then crosses the clipped arena line in `0.75` s via `ZenitsuComboDash` (`LVL 3` with
  full-dash clash floor, `r = 250`, `6 × AGI` magical damage, `2` s stun, D marks) and holds its
  endpoint `0.1` s before returning above centre. With `<= 3` charge remaining it still runs once
  with retained flight lifetime and ends the combo at its endpoint; natural expiry lowers the hidden
  hero over the final `1` s. Stage timers, route endpoints, random stream, latest lightning
  positions and blink/blast events travel in snapshots.
- Successful D bursts refill flight charge (capped at `30`), or D reserve after the final dash
  (`0` base, `ItemCatalog.ZenitsuRelicMarkChargeGain` with `ItemId.ZenitsuRelic`). Expiry/death
  restores input, panel, owner-only music (2 tracks), 3 Q 2D cues, positional Harpy strike cues
  (stopped on rebind) and camera.
- 6 roots / 63 active `.vpcf` effects (charge, seal, release, blink, arena lightning, enlarged dash
  trail) use `CreateOnModel` / `LockToBone` on original hitboxes and the live skeleton even while
  renderers are hidden, plus legacy CP distance/percentage (CP1 end default) and local
  velocity-noise (CP0 orientation) upgrades.
- `RenderDeferredLight`, `ControlpointLight`, and `RenderSound` (via `VfxSoundPlayer`) are
  implemented (shortcut: `ControlpointLight` dynamic lighting uses neutral ambient white
  without a light probe sampler, `RenderDeferredLight` ignores light cookies, and
  `RenderSound` uses Unity 3D rolloff/clip length instead of Source 2 channel/dB overrides).

### D — Thunderclap Finisher (`ZenitsuD`)

- The active cast takes 0.4 seconds and adds 3 to the shared reserve, capped at 10.
  One successful use per round (`ZenitsuD.Used`, reset on round start; WTF allows repeat
  use). An interrupted cast leaves D available.
- The passive marks each living target hit by Q, W or E with at least one unit of charge.
  F and combo Q also mark their surviving dash hits; R and T mark their final dash hits.
  R also marks its ordinary uncharged dash.
  A completed dash starts a 0.6-second finisher lock on Zenitsu's ordinary clock;
  full E uses its flight duration and bursts after landing damage.
  It buffers the latest move, attack-move or cast order and replays it after resolving the marks.
  A failed dash or a stun/death during the lock cancels the bursts and clears the marks.
- Each remaining living target bursts for 3 × current agility as magical damage,
  with a one-second stun. Area protection can block the damage and stun, and strong
  `Simulation.Dispel` clears active marks. The base mark gives zero reserve back;
  Yellow 1 (`ZenitsuTalents.OverchargedMarks`) grants `+1.5` charge per burst
  (into `ZenitsuCombo` flight charge or D reserve; `ItemId.ZenitsuRelic` unlocks `ZenitsuCombo` G only).
- **Zenitsu Talents (`TalentCatalog.ZenitsuTree`, `ZenitsuTalents`)**: Yellow 1 (`ZenitsuTalents.OverchargedMarks`)
  adds `+1.5` mark burst charge and cuts max-effect skill charge requirements by `25%` (`3 → 2.25` s, `6 → 4.5` s,
  `10 → 7.5` on F); Yellow 2 (`ZenitsuTalents.LightningForm`) enables the lightning effect (`DamageKind.Pure` at full
  charge + `DashTerrainMode.PassThroughAndSettle`, whereas baseline Zenitsu dashes deal `DamageKind.Magical` and stop
  at buildings, except R's harmless orbit and close T passes/finisher which pass through obstacles by default);
  Yellow 3 (`ZenitsuTalents.ThunderBreathing`) replaces `ZenitsuD` once-per-round usage with a `30` s CD, scales cast time
  with missing HP at `100` HP/s (floor `0.4` s, capped at `1000` HP = `10` s), gradually heals `100` HP/s and adds `1`
  charge/s (`100` HP = `1` charge), and on cast completion additionally grants D's base charge (`3`, or `4` with `ZenitsuTalents.ThunderCapacity`, capped at max charge; unlocks self-cancel on D, whereas base D cannot be self-canceled), with burst-free continuous
  `zen_breath.vpcf` via `ParticleSystem.SuppressInstantaneousEmitters` and `ParticleSystem.RestartContinuousEmitters`; Yellow 4 (`ZenitsuTalents.RicochetFlash`)
  unlocks `ZenitsuF` and adds hold-to-vector obstacle ricochet (`IVectorBounceAbility`, `Order.CastVector`) on Q/E/R (up to `2×`
  dash length off a building, working alongside Yellow 2);
  Red 1 (`ZenitsuTalents.ThunderRetaliation`) grants `+1` charge per `100` damage taken and on taking damage at/reaching max
  charge (`30` s CD) applies a strong debuff dispel on Zenitsu (blocking the triggering hit's dispellable stun via `ISameTickStunGuardAbility`)
  and spawns `6` non-overlapping Combo-style lightning strikes (`360` u ring, `SimEventKind.AbilityCue`, no knockback, `ZenitsuTalents.RetaliationStunDuration` `0.455` s stun); Red 2 (`ZenitsuTalents.EndlessThunder`) grants max charge (`10`, or `12` with `ZenitsuTalents.ThunderCapacity`) on every round start and
  passively restores `0.1` charge/s. White talents (`ZenitsuTalents`, no MR): `ZenitsuTalents.LightningAgility` (+12 AGI),
  `ZenitsuTalents.StormFortitude` (+300 max HP), `ZenitsuTalents.GaleStep` (+35 MS, +15% manual charge speed),
  `ZenitsuTalents.ThunderclapFinisher` (+0.6 × AGI D burst, +0.1625 s stun), `ZenitsuTalents.ThunderCapacity` (+2 max charge, +1 D gain),
  `ZenitsuTalents.FirstFormFlash` (-2.5 s Q/E CD, +200 Q/E range), `ZenitsuTalents.ZigzagSurge` (-2.5 s W CD, +250 W range, +0.255 × AGI/jump),
  and `ZenitsuTalents.TempestWrath` (-5 s R/T CD, -10 s F CD, +0.5625 × AGI final R/T dashes).
- `ZenitsuD` keeps reserve, active mark targets and finisher events in snapshots; the view uses
  the drawn caster's marks above health bars and the controlled hero's reserve + active charge
  for the lower HUD. D's icon shows when spent; the cast uses spell7, breath at attach_breath
  and Zenitsu.D. The finisher plays spell17 at 0.75× and either Zenitsu.D.Clear.
  Each burst uses the Dota particle at the victim and one Zenitsu.D.Mark sample.

## Vespa Crabro (`Loadouts.Vespa`, `Assets/Data/Resources/npc/heroes/vespa/vespa.kv.txt`, `vespa_abilities.kv.txt`)

- Base stats from KV: STR `50`, AGI `70`, INT `50`, max HP `2000`, move speed `320`,
  magical resistance `25%`. Ability damages scale with current AGI as magical damage
  (`Simulation.ApplyMagicalDamage`). Presentation imports `vespa.vmdl`, `vespa_harpoon.vmdl`,
  audio under `Assets/Art/Audio/Resources/Audio/Vespa`, and both `.vpcf` and WC3 `.mdx` effects
  (`AbilityVisuals.Vespa.cs`; `VespaF` currently uses placeholder recolored WC3 `.mdx` effects
  awaiting visual rework).
- **D — The Yellow Harpoon** (`VespaD`): passive. Hitting an enemy with any Vespa ability
  applies `TremorModifier` stacks (`1` on Q/Q2/W/E/R/F, `5` on E2) up to `10` stacks for
  `9` s (refreshed on stack gain, basic-dispellable). `VespaD.TriggerTremorBurst` consumes
  all active `TremorModifier` stacks on the target to stun for `0.2` s per stack (max `2.0` s).
  Also drives Vespa's **Shin (心)** & **Mang (望)** resource cycle (`ResourceBarStyle.Shin`,
  `0..1500` bar under HP): fills `1:1` from all damage dealt and received (scaled by
  `Unit.ResourceGainMultiplier`, e.g. `IlyasvielBlessingModifier`); at `1500` activates
  non-dispellable `ShinModifier` (`+10%` incoming damage reduction via `Unit.IncomingDamageReduction`,
  `+50` move speed via `Modifier.MoveSpeedBonus`, optional `+1` shield LVL with `VespaTalents.Hwando`,
  and `1` stack of `MangModifier`; enveloped in flowing yellow-orange `Fbt/ShinAura` via
  `UnitViews.VespaShin.cs`). While `VespaShinPhase.ShinActive`, the bar drains `-50` per hit landed
  and `1:1` from incoming damage (including damage absorbed by barrier); exhausting the bar removes `ShinModifier` and grants the 2nd
  `MangModifier` stack (`+1` `Modifier.CombatLevelBonus` per stack on Vespa's
  attacking skills only, with `0` baseline AGI bonus, `Modifier.DefenseLevelBonus` = `0`, and `Modifier.CombatLevelAppliesToItems` = `false` so shield LVL scales from Shin only and items stay unboosted;
  rendered as `1–2` volumetric glowing rings `Fbt/MangRing` via `UnitViews.VespaMang.cs` on the
  active weapon during attacks/casts). Staying out of combat for `8` s drops the 2nd Mang stack
  back to `1`, immediately refills the Shin bar to `1500`, and re-activates `ShinModifier`. Passive Break (`Unit.ArePassivesDisabled`) disables `MangModifier`/`ShinModifier` stats, barrier, shield LVL bonus, Hwando lifesteal & stun-guard, Shin charging, Bleed application, and passive Tremor Burst flavor procs.
- **Q — Chaincleave / Double Chaincleave** (`VespaQ`, `VespaQRecast`): `0.1` s cast, `10` s
  cooldown starting on Q1, weak LVL 0 `800`-unit `DashTerrainMode.Stop` dash (`3200` speed, `DashParams.ClashesAtZeroLevel`, scaling `0 → 1 → 2` via `Simulation.BoostWeakCombatLevel`) damaging all enemies
  in line (`1.50 × AGI`) and applying `+1` Tremor; opens a `3` s recast window. Q2 is instant
  and dashes `800` in the exact opposite direction (`-VespaQ.SavedDirection`) regardless of cursor (projected to allies as an electric-gold wall-clamped return arrow via `UnitViews.GroundDecals.cs`).
- **W — High Speed Movement** (`VespaW`): instant (`0` s cast), `0.5` s cooldown, `3` base charges
  (`4` with `VespaTalents.HigherSpeedMovement`; `7.5` s recharge per charge, also ticks while dead). Dashes up to `375` over `0.3` s under a
  `360°` LVL 1 `DefenseModifier` (`ParryKind.None`, removed when the dash finishes), then
  `0.1` s later thrusts the closest enemy within `450` (weak LVL 0, blocked by LVL 1+ shields, `1.15 × AGI` + `1` Tremor;
  no root or control lock; rapid W recasts preserve/flush the pending poke so unstunned W always
  delivers its strike, while stun or death cancels it).
- **E — Flashburst Blade / Yellow Apic Stinger** (`VespaE`, `VespaEStinger`): `0.1` s castpoint,
  `7` s cooldown (reset via `VespaE.ResetCooldown` whenever `VespaQ`, `VespaQRecast`,
  `VespaW`, or `VespaT` executes). Strikes a `220°` wide frontal arc (`360` radius, aimed as a caster-anchored frontal cone via `Ability.ConeAngleHintFor`, weak LVL 0, blocked by LVL 1+ shields,
  `1.20 × AGI` + `1` Tremor), nudges Vespa `90` forward, and grants `1` `YellowHarpoonModifier` stack (`3` s, refreshed).
  At `3` stacks, `VespaE` swaps to `VespaEStinger` (`0.5` s prep granting a `360°` LVL 1 shield,
  then consuming stacks on dash launch into a `600`-unit LVL 1 piercing dash dealing `2.7 × AGI`,
  applying `5` Tremor, and immediately calling `VespaD.TriggerTremorBurst`).
- **R — Harpoon Impalement / Return** (`VespaT`, `VespaTReturn`): `0.3` s cast, `26` s
  cooldown, LVL 1 projectile up to `1500` at `4200` speed (`1.8 × AGI` + `1` Tremor + immediate
  `VespaD.TriggerTremorBurst`). Missing vanishes back to `VespaHarpoonState.InHand`; hitting
  impales the target for `5` s (`VespaT.HasTargetMark`, swapping to `VespaTReturn`). Recasting
  within `2000` rips the harpoon out (dealing `2.05 × AGI`, `+1` Tremor, and `VespaD.TriggerTremorBurst` on
  the impaled victim) and homes back to Vespa at `6000` speed damaging all enemies along the return line
  (`2.05 × AGI` + `1` Tremor). Expiring after `5` s returns harmlessly with no damage or burst. Anchored harpoons project an electric-gold tether corridor (`UnitViews.VespaFx.cs`, shifting to warning red near `1600..2000` u and dashed crimson past `2000` u) plus a shrinking countdown ring around a planted harpoon; armed `VespaF` (`>= 3` stacks) projects a `175` u electric-gold trigger ring around Vespa.
- **F — Lightning Fast** (`VespaF`, `LightningFastModifier`): `1.0` s castpoint (static
  `lancer_combo_pose` pose), `32` s cooldown. Grants a `3` s non-dispellable speed surge locked at
  `1500` move speed (`Modifier.MoveSpeedAbsolute`, slow-immune), emitting a yellow start-dash burst
  on initial movement and again after standing still `≥ 0.5` s, with Ikki-style hero afterimage clones
  while running. Every `400` units traveled grants `+1` stack (max `5`). Coming within `175` of an enemy
  with `≥ 3` stacks (after walking or immediately upon finishing any skill/dash via `Ability.FollowAfterDashes`)
  consumes all stacks, ends the speed buff, and performs one ultra-fast LVL 1 piercing
  slash dash (`700` at `8400`, `DashTerrainMode.PassThroughAndSettle`, `115` hit radius, consistent clockwise orbital offset sweeping around the
  target) per stack (`0.85 × AGI` + `1` Tremor to all enemies on line), pausing `0.1` s between consecutive
  dashes to stand and turn toward the next pass. Completing all `5` passes uninterrupted deals an extra
  `1.60 × AGI` magical finisher + `VespaD.TriggerTremorBurst` with a golden lightning strike (if the
  target died mid-flurry, remaining passes still orbit and the finisher lightning strikes their last
  known position).
- **Personal Relic (`ItemId.VespaRelic`, `item_vespa_relic` — Distortion detective)**: purchased at the Base Shop for
  `10000` gold (soulbound, non-sellable/non-droppable, same economy rules as `ItemId.IkkiRelic` and
  `ItemId.ZenitsuRelic`). Unlocks `VespaCombo` in rounds and grants `+1` Yellow (`Unit.YellowTalentCurrency`)
  and `+1` Red (`Unit.RedTalentCurrency`) talent currency upon acquisition; provides no other passive bonuses
  (Bleed and `VespaF` free pathing live in Vespa's Yellow talents).
- **Talents (`VespaTalents`, `TalentCatalog.VespaTree`)**: both Yellow talents on the same wing may be learned
  simultaneously (`TalentCatalog.NoExclusiveGroup` on nodes `8..11`); only Red capstones (`12..13`) remain mutually exclusive.
  - **Yellow (Left Wing) — Beesting** (`VespaTalents.Beesting`): converts Tremor to **Tremor - Hemorrhage**
    (`vespa_tremor_hemorrhage.png`); every Tremor application also applies `VespaBleedModifier` (`9` s refreshed,
    max `20` stacks, dispellable; enemy skill casts deal `0.081 × Vespa AGI × stacks` magical damage, emit
    `SimEventKind.ItemEffect` with `vespa_bleed.mdx`, and decay stacks by `2`); `VespaD.TriggerTremorBurst` adds
    `floor(stacks * 0.75)` bonus Bleed.
  - **Yellow (Left Wing) — Waspsting** (`VespaTalents.Waspsting`): converts Tremor to **Tremor - Reverb**
    (`vespa_tremor_reverb.png`); increases incoming damage taken by `+2%` per stack (`Unit.IncomingDamageMultiplier`);
    `VespaD.TriggerTremorBurst` applies a single `9` s `TremorReverbDebuffModifier` reducing STR/AGI/INT by `2`
    per detonated stack (non-stacking; refreshes duration and keeps the highest reduction). Taking both **Beesting** and **Waspsting** merges
    Tremor visually and by title into **Amplitude Entanglement** (`vespa_tremor_entangled.png`).
  - **Yellow (Right Wing) — Maximize speed** (`VespaTalents.MaximizeSpeed`): grants unobstructed free pathing
    (`Unit.HasFreePathing`, `VespaF.HasFreePathing`) during `VespaF` and reduces `VespaF` cooldown by `1` s once per
    damaging skill cast/use (`VespaF.OnSkillDamageDealt`, ignoring multi-target repeats, blocked/0-damage hits, and
    status procs like Bleed).
  - **Yellow (Right Wing) — Cautious movement** (`VespaTalents.CautiousMovement`): unlocks **T — Cautious Movement**
    (`VespaGuard`, `VespaGuardRecast`; slot hidden via `Ability.IsHiddenSlot` until unlocked): `0` s castpoint, `24` s
    cooldown; snaps facing toward cursor and enters an up-to-`3` s defensive stance with a `180°` frontal LVL 1 shield
    (`ParryKind.ReflectProjectiles`: reflects projectiles back while blocking attacks/dashes; upgrades dynamically to
    LVL 2 whenever `ShinModifier` is active with `VespaTalents.Hwando`). Blocked/reflected damage feeds `VespaD` Shin charging without draining
    active Shin. Recasting T cancels the stance and leaps backward `600` units over terrain (`DashParams.KeepFacing`,
    `DashTerrainMode.PassThroughAndSettle`, parabolic jump arc `140` u);
    pierce (`Ability.OnDefensePierced`), stun, dispel, or `3` s expiry ends the stance without a backstep. Rendered with
    a Limbus-style vertical-katana guard pose (`UnitViews.VespaGuardPose.cs`) and a yellow-black hexagonal shield wall
    (`war3mapimported/vespa_hex_shield.mdx`).
  - **Red (Split Stinger, pick 1) — Gungnir Mastery** (`VespaTalents.GungnirMastery`): lowers `VespaT` base cooldown
    to `20` s (`-1` s per hit down to `15` s), keeps R a linear piercing skillshot (no homing), consumes `VespaQ` recast, and swaps D to `VespaTDash` to dash directly
    to an impaled or planted harpoon (no mid-flight chase, `1.15 × AGI`, `+1` Tremor, no Tremor Burst, `VespaTalents.Relic`, or `VespaTalents.HarpoonOfReverberation`).
  - **Red (Split Stinger, pick 1) — Hwando** (`VespaTalents.Hwando`): unlocks active D `VespaHwandoD` (`0.15` s cast,
    `25` s CD, `0.28` s 360° LVL 2 reflect spin pushing back `420` u and stunning `0.5` s within `380` u), turns `VespaW`
    into a multi-charge tracking katana flurry, reworks `VespaE` into a `0.45` s / `14` s CD LVL 1 melee stun/knockback
    + `1050`-range piercing slash wave (`3.4 × AGI`, `+3` Tremor), grants `VespaEStinger` normal-stun immunity during
    cast and dash (`Ability.IgnoresStunDuringCast` / `Ability.IgnoresStunDuringDash`), restores `+1` `ShinModifier.ShieldLevelBonus`,
    adds `20%` Shin lifesteal, and makes Shin activation cleanse normal dispellable stuns and block same-tick normal stuns
    (never breaking strong unpurgable combo holds like `VespaComboHoldModifier`).
  - **White (Eyes & Sides)**: **Mang mastery** (`VespaTalents.MangMastery`, `+10` / `+20` AGI at 1st / 2nd Mang),
    **Shin mastery** (`VespaTalents.ShinMastery`, `+10%` DR and `+30` MS during Shin),
    **Higher speed movement** (`VespaTalents.HigherSpeedMovement`, `+1` `VespaW` charge from `3` to `4`),
    **Harpoon of reverberation** (`VespaTalents.HarpoonOfReverberation`, `+2` Tremor on R and R2 before burst),
    **Relic** (`VespaTalents.Relic`, `+0.18 × AGI` magical damage per detonated Tremor stack on R2),
    **Protection of heart** (`VespaTalents.ProtectionOfHeart`, `20%` MaxHealth all-damage barrier on `ShinModifier`
    at Shin activation, displayed in `UnitBars`/`HeroPanel`, never refilling until Shin drains fully and reactivates),
    **Perfect attunement** (`VespaTalents.PerfectAttunement`, impaled `VespaT` grants vision and true sight through fog
    and invisibility via `Simulation.HasTeamTargetReveal` and `FogOfWarView`),
    **Instinct** (`VespaTalents.Instinct`, adds a LVL 1 `360°` cast shield `VespaTalents.InstinctR1ShieldLevel` on `VespaT` windup).
- **G — Rend Space** (`VespaCombo`, `VespaComboHoldModifier`): combo ability (index `9` on `Loadouts.Vespa`,
  unlocked in rounds by `ItemId.VespaRelic`), `0.65` s anchored cast, `240` s cooldown starting on cast start.
  Automatically reclaims `VespaT` if flying/impaled, plays a global 2D audio warning across the map, and
  reveals Vespa through Fog of War to all enemies (`Unit.RevealsOwnerToEnemies`, `FogOfWarView`). Hurls a
  LVL 2 harpoon up to `3000` units at `7500` speed (`1.5 × AGI` + `2` Tremor; can be dodged, blocked, or
  parried by LVL ≥ 2 defense — a parried harpoon reflects/deflects along normal `Simulation.ParryProjectile`
  rules, dealing throw damage + Tremor if reflected back into Vespa herself and executing the full **Rend Space**
  combo onto Vespa's teammate or active Master if it hits another unit!). On hit, pins and anchors the target with unpurgable `VespaComboHoldModifier`
  (`Modifier.Anchors` / `Unit.IsAnchored`, blocking reaction teleports and external knockbacks until detonation), grants Vespa
  combo protection (`Unit.IsComboProtected`), overshoots the harpoon `480` behind the target while Vespa sprints
  at `7600` speed behind them to catch it (`VespaComboStage.Pursuit` → `VespaComboStage.CatchPause`), carves
  `4` wide back-and-forth piercing passes (`520` overshoot, `0.15` s pause between hits) through the target
  (`1.1 × AGI` + `2` Tremor each, non-lethal floor at `1` HP so the finisher lands cleanly), pauses `0.68` s
  in a deep crouch (`VespaComboStage.FinisherWindup`), cuts through `580` past the target into a `0.55` s
  spatial-cleave freeze (`VespaComboStage.RendSpaceFreeze`) holding the victim frozen while space shears apart,
  and then detonates **Rend Space** (`6.1 × AGI` lethal magical damage + `3` Tremor + `VespaD.TriggerTremorBurst`,
  `12.0 × AGI` total) on snapback (`VespaComboStage.RendSpaceHold`, `0.50` s). Switches `FollowCamera` for Vespa
  and the victim from harpoon hit (`VespaComboStage.Pursuit`) through `VespaComboStage.RendSpaceHold` to a low
  cinematic side-view camera (zooming close on Vespa's crouch in `VespaComboStage.FinisherWindup`, pulling wide
  for `VespaComboStage.RendSpaceFreeze`/`VespaComboStage.RendSpaceHold`, while non-participants keep the normal
  top-down camera). Renders a URP full-screen spatial
  shear/split pass (`HoverOutlineRenderFeature`, `HoverOutline.shader` Pass 5) for Vespa and the victim, 3D
  floating black-and-gold spatial rift shards (`UnitViews.VespaComboFx.cs`), custom procedural skeleton poses
  (`UnitViews.VespaCombo.cs`), and real 3D model decapitation (`UnitViews.Decapitation.cs`) strictly on lethal
  kills, persisting through the victim's entire death animation until respawn.

## Lei Heng (`Loadouts.LeiHeng`, `Assets/Data/Resources/npc/heroes/lei_heng`)

Hybrid STR/AGI melee gunblade duelist (`npc_dota_hero_lei_heng_template`: `68` STR, `64` AGI, `45` INT, `2000` HP,
`315` MS, `25%` MR; attack power `(STR + AGI) * 0.5`).

- **D — Reloading Tiantui Star's Blade** (`LeiHengD`, `BurnModifier`): starts with `6` **Tigermark Rounds**.
  While loaded (`Ammo > 0`), Lei Heng's dashes are `30%` faster and skills spend `1` round per strike (`LeiHengR` spends
  all remaining rounds) to inflict stacking `BurnModifier` periodic magical damage (`6.3` DPS/stack, `5` s, unaffected by Red 1/Overheat outgoing penalties via `Modifier.AffectsDamageOverTime`).
  Every skill hit also applies `+1` `TremorModifier` stack (`LeiHengE` Hit 3 and `LeiHengR` inner slam detonate
  `LeiHengD.TriggerTremorBurst`). Active Reload: committed `1.1` s cast (`20` s CD, `reload` clip + live Cylinder_1
  blendshape in `UnitViews.LeiHeng.cs`) refilling all `6` rounds; interrupting/cancelling aborts without partial refill.
- **Q — Double Slash - Blast [爆]** (`LeiHengQ`, `LeiHengQRecast`, `LeiHengSlashDashBase`): LVL 1, `8.5` s CD.
  Distant cast enters the `skill_3` (`f 0..17`) charge pose (`0.5` s min .. `1.0` s max, steerable): longer charge raises
  dash speed (`1900..3400` u/s) and base damage (`0.72×..1.44×`), while bonus dash speed (`+30%` Tigermark, `+50%` Savage, `+20%` Let's Dance, Extreme Strength) grants `+10%` dash damage per `+10%` speed bonus (1:1, capped at `+100%` via `LeiHengSlashDashBase.DashSpeedDamageFactor`); cuts through all
  enemies (`StopOnHit = false`, `+1` Tremor) and opens `2.5` s recast `LeiHengQRecast` (1 frontal slash, `+1` Tremor). Pressing any ready skill
  (including recast) stops the dash at the current point and immediately casts that skill (`Ability.CancelsDashOnCast`).
  Close-range alt cast (`<= 280` u, shown as a dashed inner threshold ring via `Ability.InnerRangeHintFor` on Q/W hover/aim; charging a dash projects an ally-only growing directional corridor `750..1150` u; `LeiHengQRecast`/`LeiHengWRecast` aim as caster-anchored frontal cones via `Ability.ConeAngleHintFor`): skips dash and performs a 2-hit melee slash series (1 round & `+1` Tremor per hit; pushes enemies `100` u on Hit 1 and `160` u on Hit 2 so Lei Heng steps forward with them).
- **W — Triple Slash - Blast [爆]** (`LeiHengW`, `LeiHengWRecast`, `LeiHengSlashDashBase`): LVL 1, `12` s CD.
  Same charged piercing dash (`0.5..1.0` s, `0.76×..1.48×` scaled by `LeiHengSlashDashBase.DashSpeedDamageFactor`, `+1` Tremor) and skill-cancel mechanic as Q, but `LeiHengWRecast` performs 2 consecutive
  slashes (1 round & `+1` Tremor each; `110` u / `190` u push) instead of 1; close-range alt cast (`<= 280` u) performs a 3-hit melee slash series (`100` / `100` / `160` u push) instead of dashing.
- **E — Blasting Shatterslash [爆碎斬]** (`LeiHengE`): steerable `0.42` s ignition crouch (`15` s CD) into 3 advancing slashes (`180` /
  `180` / `260` u, spending up to `3` rounds, `+1` Tremor per hit, pushing enemies `120` / `130` / `130` u); Hits 1–2 strike at LVL 2 (`0.76×` / `0.85×`), followed by a `0.34` s coil
  into an LVL 3 upward propellant cleave (`1.30×` + `140` u knockup + `LeiHengD.TriggerTremorBurst`).
- **R — Tanglecleaver [快刀亂麻]** (`LeiHengR`, `LeiHengSlowModifier`): `1.0` s cast, `22` s CD, LVL 2 parabolic leap
  (`180..1400` u, `2150` u/s base leap speed scaled by `LeiHengD.ComputeDashSpeedMultiplier`, `300` u arc height, `DashTerrainMode.PassThroughAndSettle` leaping over buildings and walls). Spends all
  remaining Tigermark Rounds on launch (or `1` round under `LeiHengTalents.TiantuiStar`, deferring `LeiHengOverheatModifier` via `LeiHengR.DeferredOverheatRounds` until after the landing slam completes), slamming `290` u (`1.40×` + `0.22×`/round Tigermark or `+0.80×` + `6` Burn Savage, scaled by `LeiHengSlashDashBase.DashSpeedDamageFactor` via `LeiHengR.LeapSpeedMult` — `+10%` damage per `+10%` bonus dash speed, cap `+100%`, keeping 6-Tigermark R at `~3.54×`, `0.30` s vertical knockup `155` u + `0.30` s stun independent of Tremor, `+1` Tremor, `35%` slow, `LeiHengD.TriggerTremorBurst`)
  plus a `290..420` u outer shockwave (`50%` damage, `+1` Tremor, no burst) when rounds were spent. Aiming clamps and nav-settles the cursor AoE ring (`Ability.ClampAreaCenter`, `Ability.OuterAreaHintFor`) to `[180..1400]` u with a dashed `420` u outer ring when loaded; casts preview the settled landing spot to allies and leaps project a terrain-conforming landing circle + expanding countdown wave (`UnitViews.GroundDecals.cs`) visible to both teams (subject to fog).
- **F — Chachihu [揷翅虎]** (`LeiHengF`, `LeiHengInnerStrengthModifier`, `LeiHengPreyModifier`):
  - **Passive (`LeiHengInnerStrengthModifier`)**: gains `+1` earned stack on every own-skill hit (excluding Burn DoT,
    items, Master spells, and basic attacks) plus `+1` extra stack per `10%` missing HP (capped at `15` stacks). Each
    stack grants `+7` bonus Strength (`Modifier.StrengthBonus`, raising `LeiHengD.AttackPower` by `+3.5` = `+5.3%` base AP)
    and `+10` flat move speed. Earned stacks reset after `10` s out of combat
    (refreshed only by own-skill combat hits/blocks or taking enemy damage; items do not extend it).
  - **Active (`LeiHengPreyModifier`)**: instant (`0` s) unit-targeted cast (`1600` u range, **1× per round** by default,
    dispellable by default) applying **Prey** for `10` s (max 1 active mark per Lei Heng). Raises Lei Heng's combat and
    defense levels by `+1` (`Modifier.CasterVsParentLevelBonus`, capped at 5) in all skill clashes against the marked target.
- **T — Winged Tiger** (`LeiHengT`): unlocked by Yellow 3 (`LeiHengTalents.WingedTiger`). Spends `1` round to perform a
  directional `520` u slide dash (`2400` base speed scaled by `LeiHengD.ComputeDashSpeedMultiplier`), `0` s CD, up to `3`
  uses before reloading (`LeiHengD` reload restores uses), cancels active Q/W dashes on cast (`Ability.CancelsDashOnCast`).
  While Red 1 **Shin** (`LeiHengShinModifier`) is active (`LeiHengT.UsesShinCooldownMode`), switches to a bullet-free dash
  on an `8` s cooldown (`LeiHengTalents.WingedTigerShinCooldown`) ignoring the pre-reload cap so it stays usable after Red 1's single reload runs dry.
- **Talents & Relic** (`TalentCatalog.LeiHengTree`, `LeiHengTalents`, `TalentVisuals.LeiHeng.cs`, `ItemId.LeiHengRelic`,
  `item_lei_heng_relic` — Tributary Cigars):
  8 custom White talents + 4 unrestricted Yellow talents + 2 mutually exclusive Red capstones (`ItemId.LeiHengRelic` unlocks
  `LeiHengCombo` and awards `+1` Yellow + `+1` Red talent currency):
  - **Whites 1–8**:
    - **1 — Reload Mastery** (`LeiHengTalents.ReloadMastery`): completing `LeiHengD` Reload reduces Q/W/E/R cooldowns by `1` s.
    - **2 — Beastly Instinct** (`LeiHengTalents.BeastlyInstinct`): `+10%` damage against targets with more current HP than Lei Heng (`Modifier.OutgoingDamageFactorAgainst`).
    - **3 — Let's Dance** (`LeiHengTalents.LetsDance`): full charge on Q/W adds `+20%` dash speed.
    - **4 — The Thumb** (`LeiHengTalents.TheThumb`): `20%` Base Shop discount including personal Relic (`10000` → `8000` gold; Black Market excluded; grace refund matches discounted price via `Simulation.GetBaseShopItemCost` / `Simulation.GetHeroRelicCost`).
    - **5 — Bigger Weapons** (`LeiHengTalents.BiggerWeapons`): raises cylinder capacity from `6` to `8` rounds (`LeiHengD.EffectiveMaxAmmo`).
    - **6 — Staggering Strength** (`LeiHengTalents.StaggeringStrength`): Q/W dashes stun hit enemies for `0.3` s.
    - **7 — Blade Deflection** (`LeiHengTalents.BladeDeflection`): melee blade strikes (Q/W close flurry, Q2/W2 recasts, E hits 1–3, Capo IIII counter, R slam; NOT dashes) reflect enemy LVL 1 projectiles via `Simulation.ReflectProjectilesInArc` and `IProjectileReflector`.
    - **8 — Powder Choke** (`LeiHengTalents.PowderChoke`): enemies afflicted by `BurnModifier` suffer `-10%` move speed and `-25%` healing received (`Modifier.IncomingHealingReductionPercent`).
  - **Yellow 1 — The Thumb's Officer, Capo IIII** (`LeiHengTalents.CapoIIII`): grants LVL 2 projectile-only defense
    (`DefenseModifier.ProjectilesOnly`) and projects a crimson-gold `240` u counter-stance ground ring visible to both teams during `LeiHengD` Reload; if struck by an enemy damaging melee skill of any LVL within `500` u (`LeiHengTalents.CapoCounterTriggerRange`; zero-damage stuns such as `VespaHwandoD` do not proc it), negates the hit (and same-tick follow-ups/debuffs/waves via `Simulation.IsCounterBlocked`), immediately halts any ongoing attacker dash/cast at contact, and launches a base **LVL 3** (`LeiHengTalents.CapoCounterCombatLevel`, piercing LVL 1–2 shields, immune to Red 2's empty `-1` penalty, still adding positive `+1` LVL bonuses via `LeiHengD.EffectiveCounterCombatLevel`) 2-hit Double Slash counter (performing a `3800` u/s tracking gap-close dash via `LeiHengD.IsCounterGapDashing` first if the attacker is `> 240` u away) using live positions before refilling ammo as usual (counter-only casts after `LeiHengTalents.LeiHengRed`'s 1×/round refill do not trigger `LeiHengTalents.ReloadMastery`).
  - **Yellow 2 — Tiantui Star's Blade [天退星刀]** (`LeiHengTalents.TiantuiStarsBlade`): paints `TremorModifier` into
    **Tremor - Scorch** (`TremorFlavor.Scorch`). On every Tremor Burst (`Simulation.DetonateTremorBurst` via
    `ITremorBurstListener`), deals bonus magical damage scaled by target Burn stacks (`18` raw/Burn, `DamageSourceKind.Proc`) and applies `+1` Burn;
    fully entangles (`TremorFlavor`) with Vespa's Hemorrhage and Reverb regardless of who triggers the burst.
  - **Yellow 3 — Winged Tiger** (`LeiHengTalents.WingedTiger`): unlocks `LeiHengT` (slot T).
  - **Yellow 4 — Chachihu's Hunt [揷翅虎]** (`LeiHengTalents.UnrelentingHunt`): removes F's once-per-round limit (`15` s CD),
    reveals marked Prey through fog of war (`Simulation.HasTeamTargetReveal`), makes `LeiHengPreyModifier` undispellable (cleared when a Master returns to holding via `Modifier.RemovedOnMasterReturn`),
    and allows targeting active enemy Masters to block their battle escape for `3` s even while unstunned (`Modifier.PreventsMasterReturn`).
  - **Red 1 — Lei Heng** (`LeiHengTalents.LeiHengRed`): upgrades `LeiHengInnerStrengthModifier` to **Extreme Strength [極力]**
    (monotonic/never decreases, cap `20`, `+0.35%` MR and `+1.05%` dash speed per stack), regenerates `0.7%` max HP/s after `5` s out
    of combat, restricts `LeiHengD` ammo refills to `1×` per round (with `LeiHengTalents.CapoIIII`, Reload can still cast as
    counter-only and full-ammo Reload casts do not consume the 1×/round refill) while adding `+1` Tremor to all skills and `+0.47×` to `LeiHengR` base multiplier (`LeiHengTalents.Red1TanglecleaverBaseBonus`, `1.40× → 1.87×`), reduces all outgoing damage except Burn DoT by `15%` (`Modifier.OutgoingDamageFactor`, `Modifier.AffectsDamageOverTime`),
    and after spending `6` rounds grants `LeiHengShinModifier` (**Shin (心) - Tiantui Star [天退星]**: `-10.5%` incoming damage,
    `14%` skill lifesteal, no combat or defense LVL bonus, and stun-unstoppable Q/W/E strikes, Capo IIII counter, and `LeiHengR` mid-air leap via `Ability.IgnoresStunDuringActive` / `Ability.IgnoresStunDuringDash`; Q/W charge windups and R ground preparation stay stun-interruptible).
  - **Red 2 — Tiantui Star [天退星]** (`LeiHengTalents.TiantuiStar`): `LeiHengD` reloads **Savage Tigermark Rounds**
    (`+50%` dash speed, `2×` Burn stacks = `4`) and raises max `BurnModifier` stacks by `+5` (`20 → 25` via `LeiHengTalents.TiantuiStarBurnMaxStacksBonus` / `LeiHengD.EffectiveBurnMaxStacks`); each spent bullet grants `+1` `LeiHengOverheatModifier` (`-3%` outgoing /
    `+3%` incoming damage per stack, clears after `15` s out of combat; `LeiHengR` spends `1` round and defers Overheat until after landing slam, and bullets spent during `LeiHengCombo` defer Overheat until after Coin 6 Finisher) and reduces Q/W/E/R/F cooldowns by `2` s (excluding D and G); while loaded
    all attack combat levels gain `+1`, while empty all attack levels suffer `-1` (Q/Q2/W/W2 drop to LVL 0 via `LeiHengPassiveStatsModifier.CanLowerLevelToZero`; defense levels and items unaffected).
- **G — Savage Tigerslayer's Perfected Flurry of Blades** (`LeiHengCombo`, `LeiHengComboHoldModifier`): once-per-round relic combo
  (`0.72` s uninterruptible order/item-locked sprinter crouch windup loading full Savage Tigermark Rounds via `LeiHengD.LoadFullCylinder` and igniting `1` `MangModifier` ring on the blade, `350` s CD) -> `1400` u LVL 3 rush -> marks the primary enemy Hero or active Master with `LeiHengPreyModifier` (`+1` LVL, `6.5` s, `0%` damage amp) and dynamically pulls any enemy Heroes/Masters touched along each pass dash corridor (`LeiHengCombo.TryGetActivePassLine`, half-width `LeiHengCombo.ComboLineHalfWidth` = `150` u, total width `300` u) into `LeiHengComboHoldModifier` through `5` non-lethal (`>= 1` HP / `>= 2` HP on Masters) linear Savage passes (`1` round spent & `+1` Tremor per pass, `0.95×`, `±540` u pass-through dashes, culminating in a wide-sweeping `Coin 5` `skill_2` cleave straight to `820` u away) -> `1.20` s deep `tanglecleaver` re-ignition charge crouch ->
  6th-coin `tanglecleaver` diagonal-launch / steep-plunge guillotine blitz (`0.34` s, `340` u peak at `p = 0.62`, landing `195` u in front of `LeiHengCombo.VictimAnchor`, spending all remaining Savage rounds and cleaving every pinned victim from Coins 1–5 as a guaranteed hit plus any enemy inside `LeiHengCombo.FinisherAoeRadius` `280` u for `4.05×` + `+1` Tremor + **Tremor - Scorch** (`18` raw/Burn); non-lethal knocks survivors upward & back `520` u / `200` u height with a `0.30` s stun independent of Tremor, lethal kills or `MasterState.Downed` emit `SimEventKind.AbilityCue` per slain Hero/Master for 3D vertical half-body bisection in `UnitViews.Bisection.cs` / `MeshBisector.cs` / `MeshBisector.Caps.cs` / `Assets/Fbt/View/Resources/BisectionCut.shader`) -> `1.15` s `tanglecleaver` crater hang & pull-out rise. Projects a crimson-magenta pass corridor on the ground during Coins 1–5 (`UnitViews.GroundDecals.cs`), a dashed `280` u crater preview during ReIgnite, and a blazing `280` u crater + expanding countdown wave during AerialBlitz. Plays unmuffled 2D boss combo music (`Assets/Fbt/View/Resources/Audio/LeiHeng/lei_heng_G_ost.mp3`, `UnitViews.LeiHengAudio.cs`, suppressing match BGM via `GameAudioManager.SuppressMatchMusic`) starting on combo cast start and continuing to the clip's natural end (`22.2` s) after the combo finishes (fading out over `0.45` s only on round change, match end, podium, or death mid-cast).

## Valencina (`Loadouts.Valencina`, `Assets/Data/Resources/npc/heroes/valencina`)

The whole kit and all 14 talents are playable. Damage is magical, `multiplier × AGI`; every damaging skill hit adds 1 Tremor. 2026-12-21 rework (the admin: too many mechanics): no drum, no Foresight, no T, a weak basic attack. Her T key is empty.

- **Her round**: AF grows to 10, at the peak the eye burns, an empty eye overheats her for 15 s, and the exit gives a full eye and an open G for the second lap.
- **Eye of Precognition** (`ValencinaD.Eye`, 30, only falls; full at round start and after overheat). Sets the active E read tier (LVL 3 at 20+, LVL 2 at 10+, LVL 1 below 10) and AF gain (+2 at 20+, +1 below); no passive auto-dodge/graze. A hit taken costs 1, a lost clash 3, a missed press 3.
  At 10 AF (`ValencinaD.AtPeak`) it burns by 1 a second besides.
- **Accelerating Future** (`ValencinaD.Future`, up to 10): +1 for the first strike of a skill that hits a hero, +2 for a golden strike that hits one, a won or tied
  clash and a read (+1 below 20 eye), nothing for a lost clash or a basic attack. A strike counts once, however many it hits. Per stack: 3% faster cooldowns and casts,
  5% faster rhythm, +25 walk speed and +5% basic attack pace (at ten: 310 → 560 u/s, an attack a second). Speed only, no LVL. Decays by 1 a second after 4 s
  without a clash and without any damage dealt or taken (basic attacks and Burn ticks count).
- **Poise** (`ValencinaD.Poise.cs`, up to 20): +2 for a golden strike (before its roll), +2 for a won or tied clash or a read. Each stack is 5% crit chance
  for her skill strikes: one roll per strike for all its targets, +30% damage, a crit takes half of the stacks (rounded up). Basic attacks, the dash after a read,
  Burn and Scorch never crit. Melts by 1 a second after 4 s without clashes and damage.
- **Streak** (`ValencinaD.Streak`): golden presses in a row, counted by presses, not by enemies hit. Only Contrattempo reads it, for the rest it is a picture: the number at the scale (grey below ×2, gold from it), richer effects from
  3, 6 and 10. Ends by a press outside the zone, overheat, death, or 4 s without clashes and damage.
- **Scorch**: the Bursts of W's pass back, of the last D hit and of the fifth G strike deal 12 magical damage per Burn stack (hers stacks to 12, 6 a second each) on the target in total, split between the
  parts, and the last part adds 1 Burn. The Bursts of F, R and the dash after a read are ordinary.
- **Incision** (`ValencinaD.Incision.cs`, `ValencinaIncisionModifier`): each golden skill hit on an enemy hero leaves a cut for 8 s (a new one renews them), the third opens a mark for 6 s. An open mark is not renewed,
  a dispel closes it. The third D hit or the fourth lunge of R tears it: +`1.4×` to the multiplier of that strike, so gold and crit count for it too. A strike weakened by a lost clash and overheat
  do not tear it; those two last hits leave no cuts. Tremor and Burn play no part in it. Cues `ValencinaCue.Incision`, `ValencinaCue.Tear`.
- **Counter-hit**: an enemy skill that reaches her within 0.12 s before or 0.15 s after her own strike, inside its reach, is
  compared by LVL: higher goes through, equal cancels both, lower cancels hers. A block of an equal LVL is a tie for her, also in price.
- **Basic attack** (`ValencinaD.Basic.cs`): two cuts of `0.15 × AGI` (physical) at `0.28` and `0.48` s of a `1.5` s cycle, no Tremor, no Burn (2026-12-21: was `0.6` each
  with Tremor and Burn). Leaving after the first loses the second. No clash, no AF, no golden hit. Cues `ValencinaCue.Slash1`, `ValencinaCue.Slash2`;
  the mark on the target has its own (`ValencinaCue.SlashMark1`, `ValencinaCue.SlashMark2`, `ValencinaCue.ReadSlashMark`) and comes only if damage did.
- **Rhythm** (`ValencinaRhythmChain`): a chain press in the 0.20 s zone of the 0.65 s scale is
  golden: +30% damage, +150% against barriers, +1 LVL (up to 3, her only source of it), 1 Burn. No drum since 2026-12-21: a golden strike always fires.
  - The scale is the window of the press (`ValencinaD.ChainSeconds`): a chain not pressed closes with it, for free.
  - A press outside the zone (`ValencinaD.PayMiss`) still strikes, as an ordinary one; then the series is cut, AF falls by half (rounded down), −3 eye and a `0.4` s open stance.
    It costs nothing if control breaks the strike's windup. A press before the scale is there is dropped.
  - Her own mistakes (a missed press, an empty E read) cost eye only with an enemy hero within `1400` u, seen or hiding there by a skill or an item (invisible, off the map), not behind fog or a wall
    (`ValencinaD.FightRange`, `ValencinaD.LoseEyeInFight`): alone she cannot burn herself into overheat before a fight.
- **Overheat** at 0 eye, at any AF (after the end of a running D or G): no rhythm, E or G, no Burn or Scorch, −50% damage; her strikes are unbreakable
  (`IUnbreakableAttack`) and a lost clash does not weaken them, shots still fire, stuns still stop her. The chains have plain windows without a price: `2.5` s for Q
  and W, `1.5` s for D, F and R. The exit counter runs to 30 (2 a second, +3 per clash), the AF bar shows it as heat going out (`ValencinaD.Heat`).
- **Beat and chains** (`ValencinaD.SkillBeat`): for `0.2` scale-seconds after each strike no skill but E starts (she may walk; a press waits in the order buffer,
  one per strike; the next press of the same chain inside it is a miss). A started skill, E excepted, drops every open chain it does not continue.
  A stun drops the open chains of Q, W, D and F; R waits it out. A skill of unknown LVL cannot be read.
  The free pass of E drops nothing: the open chain waits for it and then shares the scale with the pass back (`ValencinaD.RhythmSecond`), each with its own zone.
  The slash after a read stops the scale and the window of an open chain until it ends. A dash read by E never clashes with her own dashes.
- **D — Sezionatura di Cervo** (`ValencinaCervoStage`): LVL 1, `17` s CD. A `400` u lunge through enemies (`1.0×`), then up to three D presses toward the cursor,
  each on its scale: `1.0×`, `1.0×`, `1.5×` (LVL 2, double Tremor Burst, `0.35` s stance). A defense stops the lunge.
  Foresight (a second D in the lunge for −5 eye, slipping past skills) is gone since 2026-12-21.
- **Q — Colpi di Taglio** (`ValencinaQ`): LVL 1, `8` s CD, `0.23` s windup, `120` u step, `260` u spin, `1.1×`. Opens the scale of
  **Colpo di Punta** (`ValencinaQRecast`): `0.15` s cast, `350` u pass through enemies, `1.5×`.
- **W — Sezionatura di Coniglio** (`ValencinaW`): LVL 1, `12` s CD, `0.2` s windup, a `450` u pass through enemies (`1.2×`). Both passes and the free one go through walls and settle on free ground (`DashTerrainMode.PassThroughAndSettle`, 2026-12-21); her other strikes slide along them. Opens the scale of
  the pass back (`ValencinaWRecast`, golden zone `0.31`–`0.51` s): `0.15` s cast, a pass toward the cursor (`turn_deg` 180; 2026-12-21, was 45° off the way back),
  `450` u, `1.7×` and a Tremor Burst on every enemy hit.
- **F — I'll Gladly Blast a Hole Through You** (`ValencinaF`): LVL 1, `14` s CD, always forward. `0.25` s windup, an `800` u thrust that stops
  at the first enemy; the shot fires on any press, `1.0×` and a `150` u push. Met nobody, the series still goes on (2026-12-21). Then two presses, each toward its cursor (2026-12-21; was up to 30° toward the nearest enemy):
  the second thrust (zone `0.31`–`0.51` s, `0.15` s cast, `450` u, the same shot) and the finish (zone `0.39`–`0.59` s, `0.2` s cast, a `450` u
  saber pass through enemies, `1.4×` and a Tremor Burst, no shot of its own), both `ValencinaSeriesStrike`.
- **R — Sezionatura di Elefante** (`ValencinaR`, a `ValencinaSeries` like F): LVL 2, `23` s CD, four lunges, each fires.
  `0.25` s windup and `600` u, then three presses, each toward its cursor as in F: `0.15` / `0.2` / `0.35` s windups, `450` u, zones from `0.31` / `0.31` / `0.39` s.
  The first three stop at the first enemy, `0.95×` and a `150` u push; the fourth passes through, `1.4×` and a double Tremor Burst, then
  a `0.35` s low stance. A lunge that meets nobody does not end the series. Stuns break neither a lunge nor the later windups, a lost clash only halves the damage and takes the control.
- **E — Precognition** (`ValencinaE`): `9` s CD, for `0.4` s reads one skill (targeted ones too) or one thrown item: LVL 3 and below with a
  clear eye (20+), LVL 2 with a dim one (10+), LVL 1 below. Not during G. A miss costs 3 eye. Pig Brick is LVL 1; Fate Pig, basic attacks and damage over time are not read. A read starts the first
  Coniglio pass at once and for free (W's cooldown untouched), aimed by itself through the attacker within `1400` u, seen or not (2026-12-21); it stretches to reach them, takes `0.3` s at most and nothing can touch her until it ends (`ValencinaW.Countering`).
  The read also empowers her next basic attack (`ValencinaE.SlashRemaining`, `3` s, standing still during her dashes; its reach is a circle only her player sees, `Ability.EmpoweredAttackRange`): from `600` u she dashes through the target
  and deals everyone in the way both cuts in one (`1.2 × AGI`), +1 Tremor, +1 Burn, then a Tremor Burst (`ValencinaD.ReadSlashDamage`). LVL 0: no clash, no defense; wards, stuns and other skills do not use it up, overheat does.
- **G — Disposal** (`ValencinaG`, a `ValencinaSeries`; needs `ItemId.ValencinaRelic` in rounds): LVL 3, once per round, open from the end of her first overheat.
  `0.4` s windup (no stun breaks it), a `900` u pass at `2800` u/s that stops at the first enemy hero and flies through Masters, then four presses: `450` u each, toward
  the cursor of each press, windups `0.15` / `0.25` / `0.25` / `0.15` s, zones from `0.31` s. A missed press ends the series, and with it G for the round.
  - Damage `1.0` / `0.8` / `0.8` / `1.0` / `1.4`×, all × (52% + 2.6% per point of eye) × (1 + 4% per stack of AF), both as they were at the first press
    (`ValencinaG.PowerShare`, `ValencinaG.FutureAtStart`), +50% on a target at 50% HP or less. At 70 AGI with a full eye and G2–G5 golden: about 564 at 0 AF, 790 at 10 (R about 367).
  - Closed during an overheat, but an unused G waits through it.
  - Strikes 1–3 push `90` u and stagger for `0.3` s; the fourth leaves the blade in and stuns until the end of the fifth (or of the window); the fifth fires point-blank (`ValencinaPass.Finale`), throws the target `400` u
    and gives a triple Tremor Burst, 1 s of stun at most.
  - Nothing breaks a started series: a lost clash or a press under a stun or silence halves that strike (`ICastsThroughControl`), once; a press inside a strike is dropped, under control too. Enemy combo holds still stop her. Eye 0 overheats after G.
  - No hero met = G is lost for the round. A kill (not by her Burn) opens G once more per round, after `1.5` s (`ValencinaG.KillResetCooldown`).
- **White talents** (`ValencinaTalents`, state in `ValencinaD.Talents.cs`):
  - **Incendiary** (was Casing): a crit of a golden strike adds 2 Burn, once per strike. **Cool Head**: a lost clash gives 4 Poise. **Red Line**: +12% damage of skill strikes at `ValencinaD.AtPeak` (with Candela only once the eye burns).
  - **Borrowed Beat**: every read of E gives 2 more AF. **Deep Cut**: a torn Incision leaves 2 Burn, before the Bursts of the same hit.
  - **In Step**: a golden strike, hit or not, gives +60 walk speed for `1.5` s. **No Bow**: D or R finished on a golden strike leaves no low stance.
    **Duelist**: after a won clash the first golden hit on that hero within `3` s is a crit (`ValencinaD.DuelTargetId`); it takes its half of Poise as usual.
- **Yellow talents** (any of them):
  - **Fuoco a Volonta**: every fourth golden strike that hits a hero (`ValencinaD.FuocoHits`, a miss does not reset it) empowers her next basic attack like a read of E (`ValencinaE.SlashRemaining`).
  - **Preda Segnata**: the Incision opens with 2 cuts instead of 3 on every enemy hero (2026-12-21, was only on the prey of T), so a golden D or R opens and tears it by itself.
  - **Contrattempo**: after three golden presses in a row the next needle runs right to left (`ValencinaD.RhythmReversed`) and its zone opens at `0.43` s on every chain. A golden strike from it hits twice: the second hit is 50% of the first,
    bare damage without statuses, cuts or AF (`ValencinaCue.Again`). Then three more golden ones are needed. The streak goes over from skill to skill.
  - **La Spada di Palermo**: a golden strike that hits a hero heals 1.5% of max HP, once per strike. Each Tremor Burst of her skills (a double one counts twice, the one of the read slash does not) gives +8% skill damage for `4` s, up to three times.
- **Red talents** (pick one):
  - **Contrappunto**: E in the golden zone of an open Q, W, D, F or R chain makes its next strike, golden, and reads for `0.4` s or until that strike ends, whichever is later (`ValencinaE.Chain`, `ValencinaD.IsMakingStrike`). Anything the strike clashes with in that time is read, whatever its LVL. A won or tied clash of her chain strike just before (a shot her lunge broke) is kept `2` s (`ValencinaD.ReadCredit`) and the next E of a series reads it at once. A read passes the skill by, gives its usual AF and Poise but no free
    Coniglio, takes E off cooldown so the next scale of the same series may read again, and the series goes on; nothing read costs the 3 eye of E and the series ends with that strike (`ValencinaD.CutPending`). Outside the zone it is a missed press. E pressed inside a strike is dropped like any early press.
  - **Candela**: AF is 10 whenever she is not overheated. A missed press leaves it alone but costs 5 eye. From her first hit on an enemy hero, basic attacks included, the eye burns by 1 every 2 s until overheat, in or out of combat (`ValencinaD.Lit`, `ValencinaTalents.CandelaEyeInterval`). The scale and its golden zones stay in overheat: a golden press is golden, one outside the zone or after the scale is a plain strike without a price (`ValencinaD.NoRhythm`).


## Masters and Command Seals

Each hero spawns with a paired Master support unit (`UnitKind.Master`, `MasterCore`,
`MasterCoreAbility`) in `MasterState.Parked` at `MasterCore.HoldingOrigin` (`1000` HP,
non-lethal floor at `1` HP). Switching control (`ActionBinding.SwitchControl`, default Tab,
or clicking the HUD Master card) swaps `HeroPanel` to the Master (`Q / W / E / D / F` +
passive `MasterProvisionPassive` and `ManaRestoreAbility`) and sends orders with
`Order.ForMaster` (`InputPacket` bit `0x80`). `ManaRestoreAbility` restores `+1` Seal on
the hero's clock every `90` s (`45` s on `Loadouts.Ilyasviel`) and ignores `Simulation.Wtf`.
Active Masters taking damage to `<= 1` HP enter `MasterState.Downed` (blocking Seals and
Master abilities) until `Simulation.OnRoundStart` parks them and restores `+50%` max HP
and `+1` Seal. Empowered Seals (`Unit.MasterEmpowered`) reduce Q/W/E/D Seal costs by `1`
(min `0`) and upgrade each Common Seal below.

### Common Command Seals (`Assets/Fbt/Core/Masters/MasterSeals.cs`)

- **Q — Delayed Return** (`SealDelayedTeleport`): `1` Seal (`0` empowered), `60` s cooldown
  (`30` s on `Loadouts.Ilyasviel`), `3` s delay on the hero's clock, clamped to `3000`
  from the hero (global when empowered). Cancelled if the hero dies or is stunned before
  arrival. Spawns `q_seal_fadein` at destination and `q_w_seal` on arrival (CommandSeal.Q).
- **W — Short Return** (`SealShortTeleport`): `1` Seal (`0` empowered), `30` s cooldown,
  instant basic debuff dispel (`Simulation.Dispel`; strong dispel clearing `ZenitsuD` marks
  when empowered), interrupts ordinary hero casts/dashes/sequences, and blinks up to `1100`
  (`2200` empowered). Rejected while `Unit.IsAnchored` or `Unit.IsComboProtected`.
- **E — Recovery Burst** (`SealRecoveryBurst`): `2` Seals (`1` empowered), `45` s cooldown,
  basic debuff dispel (strong when empowered), heals `25%` (`50%` empowered) of the hero's
  missing HP (`Simulation.Heal`), grants `RecoveryStatsModifier` (`+15` / `+30` STR, AGI,
  INT for `10` s, unpurgable), and stuns (`0.5` s) + knocks back (`300` over `0.3` s)
  enemies within `400`. Spawns `e_seal_release` (CommandSeal.E).
- **D — Protection** (`SealProtection`): `2` Seals (`1` empowered), `45` s cooldown, grants
  `ProtectionModifier` (`Unit.IsProtected`) for `0.5` s (`1.0` s empowered), blocking enemy
  damage, modifiers, knockbacks, dashes and projectiles (`obsidian_destroyer_loadout`,
  CommandSeal.D).

### Kiritsugu (`Loadouts.Kiritsugu`, `KiritsuguShot`)

- `5` max Seals (`90` s restore). **F — Kiritsugu's Shot** (`0.4` s cast, `30` s cooldown,
  LVL 6, requires hero unstunned): manifests `200` behind the hero, fires a `1620`-speed /
  `1380`-range Origin Bullet (`kiritsugu_bullet`). Strong-dispels enemy buffs before damage
  (`CombatBoostModifier`, `ProtectionModifier`, `IlyasvielBlessingModifier`, `DefenseModifier`,
  `InvisibleModifier`), deals `3 × INT` magical damage, stuns `2.0` s, and applies `1.5` s
  unpurgable `KiritsuguBulletModifier` (`-99%` move/turn speed, `Unit.IsSilenced`,
  `Unit.ArePassivesDisabled`) plus `RevokeModifier` (blocks Common Seals Q/W/E/D while
  leaving Master abilities available).
- **Upgraded** (`Unit.MasterUpgraded`): pierces hero `ProtectionModifier`, adds `25%` max HP
  pure damage, extends `KiritsuguBulletModifier` and `RevokeModifier` to `3.0` s without
  stun, and triggers **Ambush** when aimed within `600` of a visible active enemy Master
  within `1200` of the hero (`0.9` s cast `135` behind that Master, slowing its clock to
  `0.1×` and dealing `100%` max HP pure damage to down it).

### Rin (`Loadouts.Rin`, `RinBoundedField`, `RinFieldLockModifier`)

- `7` max Seals (`90` s restore). **Upgraded passive toggle**: clicking Rin's
  `MasterProvisionPassive` (`Simulation.ToggleMasterPassive`) toggles
  `MasterProvisionPassive.DisableZelretchComboRefresh` so upgraded `ItemId.ZelretchSword`
  can skip combo (G) refreshes (and their long cooldown sum) on demand.
- **F — Tohsaka's Bounded Field / «Поле Тосаки»** (`RinBoundedField`, `ISpatialBarrierAbility`,
  `0.45` s cast + `0.4` s linger, `28` s cooldown, `900` cast range, `425` radius, requires
  hero unstunned): manifests Rin `180` behind hero and deploys a crystal anti-mobility cage
  for `3.5` s (`4.5` s upgraded). Enemies inside receive `RinFieldLockModifier`
  (`Modifier.DisablesTeleport`, `-15%` / `-20%` move speed) and cannot walk out; enemy dashes crossing
  the perimeter outward or inward up to LVL 2 (LVL 3 upgraded) are stopped at the wall with
  a gem detonation (`2.5` / `3.5 × INT` magical damage, `0.7` s stun, `150` knockback over
  `0.18` s), while higher-LVL dashes shatter through. Allies pass freely.
- **Master Upgrade**: raises duration to `4.5` s, boundary to LVL 3, slow to `-20%`, detonation
  to `3.5 × INT`, reveals invisible/fogged enemies inside with True Sight
  (`Modifier.RevealsParentWithTrueSightToTeam` / `Modifier.RevealsParentThroughFogToTeam`), and
  destroys incoming exterior enemy projectiles up to LVL 2 at the barrier wall.
- View: `RinBoundedFieldView` reuses `BaseZoneView`'s terrain-draped `Fbt/BaseZoneGround` and
  `Fbt/BaseZoneBarrier` shaders in a ruby-gold jewel palette (cast telegraph, rise-in, impact
  ripples via `RinBoundedFieldView.NotifyImpact`, urgency pulse, hex-shatter dissolve) plus
  `SimEventKind.AbilityCue` gem bursts/audio and `HudModifiers.Masters.cs` debuff readout.

### Ilyasviel (`Loadouts.Ilyasviel`, `IlyasvielBlessing`, `HeraclesCharge`)

- `10` max Seals (`45` s restore) and `-50%` cooldown on Common Seals Q/W/E/D.
- **F — Ilyasviel's Blessing** (`1.0` s cast, `40` s cooldown, usable while the hero is stunned)
  grants `IlyasvielBlessingModifier` for `15` / `25` s with `+15%` / `+35%` hero outgoing damage
  (not items) and `+25%` / `+50%` resource gain via `Unit.ResourceGainMultiplier`. This affects Zenitsu
  charge and reserve, `VespaD` Shin, `LiShuwenD` Harmony and Destruction, and both damage pools on `RicardoD`.
  The upgrade also strong-dispels debuffs and adds `+1` Combat/Defense LVL capped at `LVL 2`
  (`IlyasvielBlessingModifier.UpgradedLevelCap`, leaving `LVL 2+` skills and all items untouched) via
  `Simulation.BoostCombatLevel` / `Simulation.BoostDefenseLevel`.
- **Upgraded R — Heracles' Charge** (`HeraclesCharge`, unlocked on R while keeping the Q Seal, `1` Seal not discounted by Empowered,
  `30` s cooldown not halved, LVL 3, requires hero unstunned): manifests Ilyasviel (`1.95` s
  lock) and spawns invulnerable `Loadouts.HeraclesSummon` (`HeraclesStage`: `0.75` s
  `heracles_fire_appereance` → `1.0` s `heracles_roar` with `10` pulses of `0.5 × STR`
  magical damage + `25` push / `0.1` s stun in `400` → `2000`-speed / `2000`-max LVL 3 dash
  carrying the first enemy `120` ahead → `500` AoE `heracles_hit` slam after `0.75 / 0.9` s
  if carried for `(3 + 2) × STR` magical + `2.0` s stun, or `0.43 / 0.9` s if empty for
  `3 × STR` magical without stun → `1.0` s linger).

### Len (`Loadouts.Len`, `LenDream`, `LenCatDash`, `LenSwap`)

- `5` max Seals (`90` s restore). **Provision**: Move, AttackMove and Cast orders cancel
  ordinary non-combo hero casts without starting cooldown (`Simulation.HasLenOrderCancel`,
  refunding `ZenitsuChargedDash` / `ZenitsuF` charge to `ZenitsuD`); `Simulation.HasLenStealth`
  suppresses `Unit.RevealsOwnerToEnemies` FoW/map reveals (`VespaCombo`, `LiShuwenCombo`)
  and localizes global hero audio (`VespaCombo`, `LiShuwenCombo`, `IkkiCombo` OST) into 3D
  FoW-gated audio (does not hide enemy skill telegraphs); lethal damage on an
  active Len triggers `1.5` s **Last Dream** (`MasterState.LenLastStand`: `spell14` at
  `0.6×`, `Unit.IsDirectOnly`, stun/displacement immune, Common Seals usable; returns to
  `MasterState.Parked` unless hit by direct unit-target damage).
- **F — Len's Dream** (`LenDream`, `30` s cooldown, requires hero unstunned): summons
  controllable invisible cat (`Unit.MasterIsLenCat`) `200` ahead for `15` s (`25` s
  upgraded) with True Sight across its `Simulation.MasterVisionRange` (`1200` u, via
  `Ability.GrantsTrueSightInVision`, exposing invisibility, wards, and camouflage within
  line of sight). Issuing `OrderKind.AttackMove` on the cat triggers `LenCatDash`: LVL 1 `500`
  pounce at `1995` speed stopping on first hit (`1 × AGI` magical + `1.0` s stun) → `0.5` s
  human `spell1` pause → when upgraded and pounce hit, chains LVL 2 `650` carry dash at
  `640` speed leaving up to `3` stationary `1.5` s `len_clone` traps (`r = 128`,
  `1.5 × AGI` magical + `1.5` s stun) that launch and re-lift victims along `LenJuggleModifier`
  (`speed = 1000 / 2.17`, `0.9` s parabolic arc, `+130` height).
- **Upgraded F while active — Len's Swap** (`LenSwap`, `5` s cooldown, `2000` max range from hero): blocked while hero
  is stunned, locked or in a combo/sequence; spawns a `3.0` s targetable `Loadouts.HeroDecoy`
  at the hero (continuing an interrupted cast pose with cooldown or walking `2000` ahead),
  teleports the hero to the cat with `1.5` s `InvisibleModifier`, parks the cat, and if the
  decoy expires alive, manifests Len there in `MasterState.LenLastStand` keeping her HP.
- `ItemId.ZelretchSword`, `BlackMarketPanel`, `RoundState` (Holy Grail / relics), and
  two-stage draft / Master selection (plus upgrade/empowered toggles) in `MatchMenu` are
  implemented. Deferred out of scope: Shiro.

### Dark Sakura (`Loadouts.DarkSakura`, `dark_sakura.kv.txt`)

- `5` base max Seals (`90` s restore), standard Common Command Seals Q / W / E / D (`Loadouts.Slots`),
  **upgraded by default** (`MasterCore.IsUpgradedByDefault`).
- **Passive — Black Grail Devour** (`MasterCore.DevoursOwnGrailShards`, `MasterCoreAbility.DevouredGrailShards`):
  automatically devours every Holy Grail shard granted to her player (standard Grail boons are
  unavailable; the paired hero still receives their Round 6 Yellow Talent via `Simulation.AddHolyGrailShards`),
  permanently raising `Unit.MasterMaxMana` by `+1` and granting `+1` Seal per devoured shard (persists
  across rounds, snapshot-synced).
- **F — Shadow Giant** (`DarkSakuraShadowGiant`, `0` Seals, `45` s CD, `0.45` s cast + `0.4` s manifest linger, `850` u range around owner hero, **LVL 3**):
  manifests behind her hero for a `0.45` s interruptible cast, then summons a towering volumetric
  3D Shadow Giant (`Assets/Art/Masters/DarkSakura/shadow_giant.fbx`, rendered via `DarkSakuraShadowGiantView`,
  `DarkSakuraCorruptionVfx.shader`, and 2-pass `DarkSakuraCrownVfx.shader` over a curb/wall-safe opaque
  Grail swamp with a built-in segmented crimson countdown ring) at the aimed ground center. After a
  clearly telegraphed `1.25` s overhead windup, the Giant smashes its fist dead-center across a `340` u
  radius, resolving LVL 3 defenses via `Simulation.ResolveDefense` (`canParry: false`), dealing
  `3.5 × max(STR, AGI, INT)` magical Master damage, applying `1.1` s `StunModifier`, and radially knocking
  back victims `320` u over `0.3` s (strictly respecting `ReactionCharmModifier.IsStunGuarded`,
  `Simulation.IgnoresActiveStun`, `Unit.IsComboProtected`, `Unit.IsAnchored`, and
  `Simulation.IsKnockbackBlocked`), before sinking back into the swamp over `0.85` s.
- **R — Grail Corruption** (`DarkSakuraCorruption`, `0` Seals, `15` s CD enemy / `150` s CD ally raise, `1.2` s cast + `0.45` s manifest linger, `750` u range around owner hero):
  whenever Dark Sakura's player kills an enemy `UnitKind.Hero` (`IKillListener`), the Shadow captures that Servant's soul (unused soul charge persists across rounds so it works in 1v1 as well as team fights). Casting R manifests Dark Sakura and tears open a Heaven's Feel Grail Mud portal (`DarkSakuraCorruptionView`, `DarkSakuraCorruptionVfx.shader`, 2-pass `DarkSakuraCrownVfx.shader`), summoning a fully player-controllable blackened `UnitKind.Decoy` copy of that hero (`CorruptedHeroModifier`, shader `_Corruption` blackened obsidian + creeping blood-crimson Grail veins). Aiming R onto a fallen allied `UnitKind.Hero`'s body (within `180` u snap and `750` u range, even without an enemy soul; does not consume a held enemy soul) raises that ally's blackened body instead (`150` s CD, hiding their fallen corpse while active) and assigns full control directly to that allied player via `CorruptedHeroModifier.ControllerHeroId` / `Unit.CompanionControllerHeroId` (suppressing `DeathRecapPanel` while active). Both enemy and ally corrupted bodies can use all abilities and basic attacks **except G** (`Unit.BlocksComboAbilities`), all combat/defense levels `>= 1` (and their Stands) are hard-capped to **LVL 1** via `Unit.HardCombatLevelCap` / `Simulation.ClampUnitLevelCap` while **LVL 0 non-clashable** stays LVL 0 non-clashable, and HP drains unmitigated at `7.5%/s` (upgraded by default; `10%/s` unupgraded) until collapse. Control auto-switches to the Corrupted Hero on summon (switch back via Hero/Master/Tab keys or clicking units via `PlayerControlSelector` and `Order.ForCompanion`).

## Metal Bat (`Loadouts.MetalBat`, `metal_bat.kv.txt`, `metal_bat_abilities.kv.txt`)

STR-scaling melee brawler (`72` STR / `58` AGI / `40` INT / `2000` HP / `315` MS, `ItemId.MetalBatRelic`,
`TalentCatalog.MetalBatTree`, `ResourceBarStyle.FightingSpirit`). All swings and slams use `Simulation.BatProjectilesInArc`
to redirect & boost **own, allied, and enemy projectiles**, drive knocked-back enemies into walls, other enemies,
and street props (`Ability.CollidesKnockbackWithUnits`), and bat Fuyuki street objects (`MapPropDef`,
`DynamicMapProp`, `Simulation.DynamicProps`, `MapPropViews`) — cars (`MapPropKind.Car`) ALWAYS stay permanently where
they land (`DynamicPropState.Resting`), while all smaller props (W/R debris, trash bins, tires, crates, hydrants,
cones, manholes, vending machines, lamps, benches, trees) **shatter on enemy impact** (`Simulation.BreakMapProp`,
`DynamicPropState.Broken` until round reset) and stay permanently if they miss. Base cast times are deliberately weighty
and scale faster with Fighting Spirit (`+30%` cast/animation speed at `100` Spirit).

- **D — Fighting Spirit & Batter's Eye** (`MetalBatD`, pure passive; swaps to `MetalBatDHeavyBall` w/ `MetalBatTalents.HeavyBall`): builds `0..100` Spirit (`0..150` w/ `MetalBatTalents.UnbrokenSpirit`) strictly from damage taken, skill hits on non-ward enemies, deflecting enemy projectiles, launched-prop hits on enemies, and bowling collisions (never from whiffed casts, empty prop launches, or own/allied bats), scaling flat Strength (`+1.5` per `10` Spirit; `+2.0` w/ `MetalBatTalents.UnbrokenSpirit`), Move Speed (`+56` at `100` / `+70` at `150`), and cast/animation speed (`+15%` / `+20%`) via `MetalBatSpiritAuraModifier` (**never grants bonus Combat Level or % outgoing damage**). Passively slows non-own un-batted combat projectiles inside a tight frontal arc (`360` u, `160°`; `360°` all around w/ `MetalBatTalents.Technicality`) to `0.12×` speed (`Ability.ModifyProjectileSpeedScale`), never slowing Metal Bat's own projectiles and releasing batted ones immediately at full speed. Wall, unit, and prop bowling collisions all uniformly deal `0.86 × STR` + `0.50` s stun (no collision cooldown); launched street props scale by mass (`0.69×–0.86× STR` for clutter & manholes, `1.25×` Tree, `1.43×` Car; `0.40` s direct-hit stun w/ `MetalBatTalents.Technicality`).
  - **Active D — Heavy Ball** (`MetalBatDHeavyBall`, unlocked by `MetalBatTalents.HeavyBall`, `0.26` s unit-target cast, `350` u range, `15` s CD, LVL 2): immediately refreshes `MetalBatQ` (`+1` charge with 2-charge `MetalBatTalents.ProAthlete`, clearing `MetalBatQ.NextCastBaseballFunded`) and uppercuts an enemy `200` u high (`1.2 × STR`, `1.15` s `MetalBatLaunchedModifier` root without stun) so Q bats them like a street object (`+1` LVL, `+0.52 × STR`, `0.55` s stun, `680` u `+TemperedBat` `KnockbackState.SweepEnemies` carrying every collided enemy forward together; mid-flight prop hits never overwrite a sweeping/longer knockback).
- **Q — Home Run Swing** (`MetalBatQ`, direction-locked `0.28` s cast / `+20%` faster w/ `MetalBatTalents.ProAthlete`, `6.0` s CD / `4.5` s w/ `MetalBatTalents.Technicality` / `2` charges w/ `MetalBatTalents.ProAthlete`, LVL 1; `+1` LVL on `MetalBatLaunchedModifier` targets): horizontal `195°` `290` u sweep (plus point-blank grace) dealing `1.38 × STR` (`1.73 × STR` w/ `MetalBatTalents.Technicality`) and `280` u bowling knockback (`+70` u w/ `MetalBatTalents.TemperedBat`, no direct hitstun), batting all projectiles (`+1` LVL, cap 5) and strictly at most **1** street/airborne object (prioritizing airborne W/R debris; `MetalBatTalents.Baseball` resets Q CD when at `0` charges and applies `-20%` per rapid Baseball throw within `1.0` s up to `-60%`; `MetalBatTalents.ProAthlete` aims throws/knockback directly toward the clicked point, adds a `2`nd Q charge, and speeds Q cast by `+20%`).
- **W — Environment Toss** (`MetalBatW`, `0.20` s steerable cast, `2` charges / `3` w/ `MetalBatTalents.PitchKing`, `6.0` s recharge, no shield base / LVL 1 shield w/ `MetalBatTalents.PitchKing`): pops a varied urban object (`MapPropKind.TrashBin`, `MapPropKind.Tire`, `MapPropKind.Crate`, `MapPropKind.Hydrant`, `MapPropKind.Cone`, `MapPropKind.VendingMachine`, or cast-iron `MapPropKind.Manhole` when cast on Fuyuki roads via `MapNavGrid.IsRoadPoint`) up `135` u ahead for `1.0` s (`Simulation.SpawnAirborneProp`). By default it has no shield (`ShieldLevel = 0`); with `MetalBatTalents.PitchKing` airborne objects gain a LVL 1 shield blocking incoming projectiles, dashes, and skills (`LVL > shield` pierces). Batting it turns it into a fast LVL 1 projectile while keeping the object's own base damage, stun, and knockback.
- **E — Alley-Oop Charge** (`MetalBatE`, `0.24` s cast, `9.0` s CD, LVL 2): `900` u rush (`+200` u & `10%` MaxHP `MetalBatBarrierModifier` on hero hit/prop launch w/ `MetalBatTalents.RecklessCharge`, `2200` u/s) ramming own/allied projectiles (at most once per projectile per dash) and up to **1** object total across the dash (**2** w/ `MetalBatTalents.Technicality`), applying `0.25` s hitstun + `1.45 × STR` + `480` u forward bowling knockback.
- **F — Savage Tornado** (`MetalBatF`, `0.26` s move-preserving cast, `20` s CD, LVL 2): `2.4` s mobile whirlwind spin (`+0.8` s, LVL 3 defense/deflect, `+20%` extra MS to `+45%`, & move-speed slow immunity via `Ability.IgnoresMoveSpeedSlowsActive` — never ignoring time slows — w/ `MetalBatTalents.HurricaneTornado`, `+25%` base MS, `0.30` s ticks at `0.40 × STR`, `380` u radius, **projectiles only** — never kicks map props), granting **LVL 2 defense bypassed by unit-targeted skills** (`DefenseModifier.BypassedByUnitTarget`, skipping tracking projectiles) and delivering a `0.65` s stun + `450` u outward bowling blast on the final tick (instant VFX cutoff on end/cancel).
- **R — Dragon Thrashing** (`MetalBatR`, direction-locked `0.46` s cast, `20` s CD, LVL 2): long-range ground smash (`620 × 220` u shockwave line + `330` u crater `330` u ahead, `1.5 × STR`, `0.65` s stun, `460` u launch) batting projectiles at `2×` speed, hurling up to **2** nearby objects within `460` u (**3** w/ `MetalBatTalents.Technicality`), and popping up **2** airborne objects (**3** w/ `MetalBatTalents.Technicality`; `MapPropKind.Manhole` on roads; LVL 1 shields only w/ `MetalBatTalents.PitchKing`) ahead ready for Q.
- **T — Red Capstone Slot** (`MetalBatTUnbroken` carrier, hidden until Red 1 or Red 2 is learned):
  - **Red 1 — Unbroken Spirit / T «НЕ УПАЛ»** (`MetalBatTalents.UnbrokenSpirit`, `MetalBatTUnbroken`, instant no-target counter stance `1.0` s, `20` s CD, LVL 3): raises Fighting Spirit cap to `150` (`MetalBatTalents.UnbrokenSpiritMaxSpirit`); lethal damage with `Spirit > 0` triggers `MetalBatUndyingModifier` at `1` HP (drains `20`/s for `0..5` s, `40`/s for `5..10` s, paused during T windup, guaranteed `Simulation.ForceKill` death at `0` Spirit or `10` s that strips `DanteClockModifier` and clears `Unit.RoundRevivePending` so Dante's Clock cannot resurrect him); `+45%` Spirit gain, `+0.5` extra STR per `10` Spirit (`+2.0` total, up to `+30` STR), up to `+10%` Magic Resistance, and slowed `<50%` HP passive heal up to `49%` (`0.9%–2.5%` MaxHP/s, capped per round at `min(50%, 25% + 0.04% × RoundSpiritGained)` MaxHP, live remaining HP shown via `MetalBatD.UnbrokenRoundHealRemaining`). T is usable only while Undying or `<50%` HP: intercepts enemy damage `>= 75` in one hit (`MetalBatTUnbroken.CounterMinDamage`) or `>= 150` accumulated during the stance (`MetalBatTUnbroken.CounterAccumulatedDamage`, `Ability.TryInterceptDamage`), teleports behind the attacker's back (halting/staggering interruptible attackers while respecting combos, stun-immune skills, Reaction Charm, and equal/higher-LVL defenses), and enters a slow `0.58` s unstoppable overhead charge (360° LVL 3 `DefenseModifier`, `Ability.IgnoresStunDuringActive`, `Ability.BlocksTargetKnockback`) before consuming **all** Fighting Spirit to shatter the ground in a `310` u crater (`1.65×..3.9× STR` missing-HP damage amplified by `+0.75%` per Spirit spent, `1.05` s stun, `320` u bowling knockback, `metal_bat_ground_shatter.mdx.bytes`, massive crimson arterial blood explosion on kill).
  - **Red 2 — Technicality / T «ЛОВЛЮ!»** (`MetalBatTalents.Technicality`, `MetalBatTCatch`, `0.14` s cast, `1650` u range, `18.75` s CD, LVL 2): reduces Q CD by `1.5` s (`6.0 → 4.5` s), raises Q damage to `1.73 × STR`, adds `+1` launched object on E (`1 → 2`) and R (`2 → 3`), pops `3` airborne objects on R (instead of `2`), adds `0.40` s stun on direct launched-object hits, and expands D projectile slow to `360°`. Tracks the last launched projectile/object or knocked-back hero during flight + `0.75` s grace: on projectile/object zips & ground-slams (`280` u, `1.35 × STR`, `0.65` s stun); on hero 1st press intercepts & reverse-bats (`0.9 × STR`, `420` u, `0` CD) opening a `2.2` s Stage 1 recast to zip & ground-slam.
- **G — Brutal Dragon Pounding** (`MetalBatCombo`, Relic-locked `1×`/round, `240` s CD, LVL 3): globally revealed `1.0` s windup into a `6.0` s mobile `spell_channel` ground-pounding rampage (`-60%` MS, 360° LVL 3 `DefenseModifier` pierced by LVL 4+, dispellable-stun & knockback immunity) hammering `420` u AoE every `0.25` s (`24` slams, `0.55 × STR`, `0.28` s stun; hitting a non-ward enemy fills Fighting Spirit to max) and ending with a `2.2 × STR` (`0.85` s stun, `550` u radial bowling knockback, launching up to `3` props) cataclysm finisher + `0.42` s `MetalBatComboStage.FinisherHold`. Tracks every recently struck victim in `MetalBatCombo.HitVictims` (`MetalBatCombo.CameraHoldAfterHit` = `1.15` s) so all caught enemies get the dynamic side camera, heavy shake, and anime manga impact frames (`UnitViews.MetalBatComboFx.cs`), while Metal Bat keeps his normal MOBA camera for comfortable movement.
- **White Talents (0..7, zero cooldown reductions)**: `MetalBatTalents.HeavyAlloy` (`+150` Max HP, `+10` STR), `MetalBatTalents.TemperedBat` (`+100` u Q/E/HeavyBall KB + wall-slam `-50%` MS `1.0` s `MetalBatCrippledModifier`), `MetalBatTalents.CurbRicochet` (launched street objects ricochet once off solid walls via `Ability.OnProjectileTerrainHit` & `MapNavGrid.TraceDashSegmentWithNormal` and deal `+20%` bonus damage after bouncing), `MetalBatTalents.UrbanArsenal` (`+25%` prop speed + `240` u shrapnel splash to other nearby enemies only), `MetalBatTalents.RecklessCharge` (`+200` u E dash + `10%` MaxHP `MetalBatBarrierModifier`), `MetalBatTalents.StreetTough` (`+25%` Spirit taken, `+3.5` s decay delay), `MetalBatTalents.PitchKing` (`+1` W charge, unlocks LVL 1 airborne shields on W/R), `MetalBatTalents.SpiritGrip` (`+30%` batted enemy proj dmg, `+12` Spirit on enemy-projectile deflect or launched-object hit & `MetalBatHasteModifier` on bat).

## Billy the Kid (`Loadouts.Billy`, `billy.kv.txt`, `billy_abilities.kv.txt`, `BillyTalents`)

Pure AGI-scaling ranged revolver gunslinger (`48` STR / `66` AGI / `52` INT / `1900` HP / `330` MS / `25%` base MR, `ItemId.BillyRelic` unlocking `BillyCombo`, `TalentCatalog.BillyTree`). All Q/W/E bullets are **LVL 1**, R (`BillyR`) and T (`BillyT`) are **LVL 2**, and G (`BillyCombo`) is **LVL 3**. All skill damage scales purely from Agility (zero flat base damage), adapted to `fbt_unity`.

- **D — Bullets to Spare** (`BillyD`, `IPassiveStatsAbility`, `IAmmoDrumAbility`, `IRangedBasicAttackAbility`, `IRewindableResourceAbility`, `IUniqueResourceRefillAbility`, `IChargeAbility`, `IBountyHunterAbility`, `IHeroKillListener`, instant zero-interrupt toggle via `Ability.IsInstantToggle`): 6-chamber revolver cylinder displayed as a rotating overhead drum beside Billy's HP bar (`UnitBars.AmmoDrum.cs`, Armed/Off/Empty states, 60° shot spin, 4-phase reload animation synced to `billy_reload.mp3`). Toggling D never breaks movement, casts, invisibility, R channel, or T ambush (blocked only when dead, stunned, silenced, or banished via `Unit.IsHiddenByItem`). Basic attacks are `700` u ranged tracking shots (`3500` speed, `2.0` s rate, `0.3` s point, `1.0 × AGI`, hitting wards for `1` hit via `ProjectileParams.CanHitWards` & `Simulation.DamageWardHit`); basic attacks never spend D bullets or fire extra shots — D empowers Q, W, E, and R only. Refills at round start, on F, partially on `ItemId.CraftBeer` (+25% / +2 bullets, animating the drum), and on `ItemId.ZelretchSword` (animating the drum when missing bullets without adding cooldown seconds to Upgraded Rin); `ItemId.DanteClock` snapshots and rewinds remaining bullets alongside health. Also hosts permanent White talent passive stat hooks (`BillyTalents.QuickHands` AGI, `BillyTalents.EagleEye` vision, and `BillyTalents.LuckyCoin` Max HP / Move Speed).
- **F — Reload!** (`BillyF`, `0` s cast, `10` s CD, `Ability.PreservesMoveOnCast`): instantly refills all `6` bullets without interrupting movement. With Yellow 1 (`BillyTalents.Stash`), also reduces remaining cooldown of all other Billy abilities by `6.0` s and applies `BillyStashHasteModifier` (`600` move speed + `Modifier.IgnoresMoveSpeedSlows` for `2.0` s).
- **Q — Trickshot** (`BillyQ`, `IVectorBounceAbility`, `0.28` s cast, `3.0` s CD, LVL 1 Magical): vector-targeted piercing bullet (`1000` u base range, `+600` u under E buff, `7000` speed, `2.35 × AGI`) to anchor P, followed by a player-aimed linear 1st ricochet (`450` u, `6000` speed, `1.60 × AGI`) along the vector direction. Grants `BillyQuickTurnModifier` (`+300%` turn rate for `1.5` s). Under D: spends `1` bullet so hitting with the 1st ricochet auto-chains up to `+3` extra tracking ricochets to nearby visible enemies within `400` u.
- **W — Shatter Shot** (`BillyW`, `IVectorBounceAbility`, `0.35` s cast, `10.0` s CD, LVL 1 Magical): vector-targeted heavy shell (`1000` u base range, `+600` u under E buff, `2000` speed, `1.85 × AGI`) that shatters at the ground anchor OR early on solid walls, buildings, and intact map props (`ProjectileParams.StopOnTerrain` + `ProjectileParams.StopOnProps` via `Simulation.TryFindPropSegmentHit`) into `6` visible LVL 1 pellets across a widened `65°` cone (`600` u, `2800` speed, `1.30 × AGI`, `6`-ray vector fan preview in `GameHud.AimOverlays.cs`). Capped at `3` pellet hits per target per cast; applies stacking `BillyTripleShotSlowModifier` (`-8%` MS per stack, max `6`, `2.0` s) and `BillyQuickTurnModifier`. Under D: spends `1` bullet to add `+2.5%` target MaxHP magical damage and a stacking `0.30` s `StunModifier` per hit pellet (up to `0.90` s for 3 hits; replaces the retired Billy dimensional-lock modifier).
- **E — Skedaddle** (`BillyE`, `0.1` s cast, `10.0` s CD, LVL 0 dash / LVL 1 bullets): `600` u backdash away from cursor (`2000` speed, `DashTerrainMode.Stop` by default; `DashTerrainMode.PassThroughAndSettle` with Yellow 2 `BillyTalents.EscapeArt`) granting `3.0` s `BillySkedaddleBuffModifier` (`+600` Q/W range, `+600` vision via `Modifier.VisionRadiusBonus`, `+10` AGI; `+20` AGI and `4.5` s with White 8 `BillyTalents.SteadyAim`). Under D: spends `1` bullet to fire `3` LVL 1 linear bullets in a `15°` fan (`900` u, `7000` speed, `1.20 × AGI` each) toward the cursor; with Yellow 2 (`BillyTalents.EscapeArt`), hits apply `BillyEscapeBlindModifier` (`Modifier.VisionRadiusCap` = `200` u for `1.5` s).
- **R — Highnoon** (`BillyR`, `0.3` s cast, `30.0` s CD, LVL 2 Magical): `2.0` s channeling standoff (`HighnoonStage`) projecting a red narrowing cone (`150° → 30°`, `2000` u directional vision) and marking visible enemies every `0.1` s (overhead crosshairs). Own orders after `0.3` s grace release the volley early; stun/silence/death cancels with zero shots. Fires left-to-right (`0.25` s fire delay, `0.03` s interval, up to `3000` u) scaling `1× → 3×` (`2.40 × AGI` base) through LVL 2 defense. Under D: spends `1` bullet per shot to convert `15%` to Pure damage (`30%` with `BillyTalents.Deadeye`, delivered in one combined `Simulation.ApplyDamage` call so Reaction Charm thresholds, damage counters, and `ContractModifier` mirror damage see the whole shot) and apply `BillyHighnoonSlowModifier` (`-30%` MS for `3.0` s).
- **T — Thunderer** (`BillyT`, `IEnemyCastReactionAbility`, unlocked by Yellow 3 `BillyTalents.Thunderer`, `0.3` s cast, `40.0` s CD, LVL 2 Magical; ported from Dota combo): hidden & uncastable by default (`Ability.IsHiddenSlot`). `6.0` s ambush stance (`ThundererStage`) immune to stun (`Ability.IgnoresStunDuringActive`) with a blue `30°` cone growing `0 → 2500` u over `1.0` s (directional vision); own orders after `0.3` s grace cancel ambush. When any enemy hero inside the cone starts any non-item ability (even invisible or invulnerable), snaps to them and fires `3` tracking LVL 2 shots bypassing invulnerability (`0.2` s delay, `0.1` s interval, `8000` speed, `2.40 × AGI` each), applying `0.5` s stun per bullet, `3.0` s `BillyThundererMarkModifier` (`-7.5%` Magic Resistance per hit stack via `Modifier.MagicResistanceBonus`, up to `-22.5%` at 3 bullet holes, fog + True Sight reveal via `Modifier.RevealsParentThroughFogToTeam` / `Modifier.RevealsParentWithTrueSightToTeam`), and `BillyThundererSlowModifier` (`-100%` MS).
- **G — Six Shots** (`BillyCombo` + `BillyComboShot`, `IFirstPersonAimAbility`, `0.25` s cast, `240` s CD, LVL 3 Magical, `ItemId.BillyRelic` once per round): leaps backward `420` u (`1200` speed, `110` u arc, unstoppable during `BillyComboStage.Leap`), reloads `BillyD` to `6/6`, grants global through-fog enemy vision (`Ability.GrantsEnemyFogVisionActive`), and shifts the local player into a first-person revolver iron-sight view (`FollowCamera`, `UnitViews.BillyCombo.cs`, `HoverOutlineRenderFeature.NoirAim.cs`, `Assets/Fbt/View/Resources/NoirAim.shader`, `FirstPersonAimOverlay`) for up to `10.0` s. Monochrome noir world with exposed enemies in saturated color + electric cyan rim and occluded enemies rendered through walls in cel-shaded crimson-orange X-ray; Q or LMB fires up to `6` global-range (`25000` u, `24000` speed, `0.55` s chambering delay) wall- and enemy-piercing LVL 3 3D-pitched shots (`BillyCombo.EvaluateShotZone`, `Ability.CanProjectileHitTarget`). Hits strictly test the enemy's 3D ground + unit height silhouette (`72` u torso width, animated pose-aware `Loadouts.HeadOffset` per rig, narrower `26` u head cylinder — shots above the head, below feet, or into air beside the head miss) and scale damage with horizontal shot distance via `BillyCombo.DistanceDamageMultiplier` (`50%` at `<= 600` u linearly ramping to `100%` at `>= 1800` u; shown live above the crosshair in `FirstPersonAimOverlay`): full-range body deals `3.40 × AGI` with `0` s stun, headshots deal `×1.30` damage (`CombatCalloutKind.Headshot`) and apply `0.35` s stun only from sniper distance `>= 1000` u at most once every `1.5` s per target (snapshot-serialized lockout, making permastuns impossible at any range), and the 6th round stacks `×1.5` (`×1.95` on final headshot). Ignores regular dispellable stuns and knockbacks (`Ability.IgnoresStunDuringActive`, `Ability.BlocksTargetKnockback`), interrupting only on strong undispellable stuns (`Simulation.HasUndispellableStun`, e.g. enemy combos), death, or `Order.Stop` / RMB / G after `0.35` s grace; continuous aim streams via `Order.Aim` (`Ability.CanSteerActive`).
- **White Talents (1–8)** (`BillyTalents`, `TalentCatalog.BillyTree`, unrestricted):
  - **White 1 — Long Barrel / «Удлинённый ствол»** (`BillyTalents.LongBarrel`): `+100` range on `BillyQ` and `BillyW` (`1000 → 1100`, under E `1600 → 1700`).
  - **White 2 — Hollow Point / «Тяжёлая пуля»** (`BillyTalents.HollowPoint`): `+0.35 × AGI` on `BillyQ` primary (`2.35 → 2.70`) and `+0.20 × AGI` on ricochets (`1.60 → 1.80`).
  - **White 3 — Quick Hands / «Ловкие руки»** (`BillyTalents.QuickHands`): `+8` permanent Agility (`66 → 74` via `IPassiveStatsAbility.AgilityBonus` on `BillyD`).
  - **White 4 — Eagle Eye / «Орлиный глаз»** (`BillyTalents.EagleEye`): `+300` hero vision radius (`1800 → 2100`, under E `2400 → 2700`, via `IPassiveStatsAbility.VisionRadiusBonus` in `Simulation.GetUnitVision`).
  - **White 5 — Deadeye / «Роковой полдень»** (`BillyTalents.Deadeye`): `+0.40 × AGI` base `BillyR` damage (`2.40 → 2.80`, max 3× `7.20 → 8.40`) and `+15%` Pure conversion under D (`15% → 30%`).
  - **White 6 — Slip Guard / «Защитный отскок»** (`BillyTalents.SlipGuard`): applies a 360° **LVL 1** `DefenseModifier` (`ParryKind.None`) strictly for the duration of the `BillyE` backdash (removed on `Ability.OnDashFinish`).
  - **White 7 — Lucky Coin / «Счастливая монета»** (`BillyTalents.LuckyCoin`): `+100` Max Health (`1900 → 2000`) and `+30` Move Speed (`330 → 360` via `IPassiveStatsAbility` on `BillyD`).
  - **White 8 — Steady Aim / «Затяжной прицел»** (`BillyTalents.SteadyAim`): extends `BillyE` post-dash buff by `+1.5` s (`3.0 → 4.5` s) and adds `+10` bonus Agility (`+10 → +20` AGI).
- **Yellow Talents** (`BillyTalents`, `TalentCatalog.BillyTree`, unrestricted combination):
  - **Yellow 1 — Stash / «Заначка»** (`BillyTalents.Stash`): pressing Reload (`BillyF`) reduces remaining cooldown of all other Billy abilities by `6` s and applies `BillyStashHasteModifier` (`600` absolute move speed + `Modifier.IgnoresMoveSpeedSlows` for `2.0` s; does not block time slows).
  - **Yellow 2 — Art of Escape / «Искусство побега»** (`BillyTalents.EscapeArt`): `BillyE` passes through terrain (`DashTerrainMode.PassThroughAndSettle`), and D-empowered E fan bullets apply `BillyEscapeBlindModifier` capping victim vision to `200` u for `1.5` s.
  - **Yellow 3 — Thunderer / «Громовержец»** (`BillyTalents.Thunderer`): unlocks `BillyT` (`40` s CD, `0.5` s stun/bullet, `-7.5%` MR per hole stack up to `-22.5%`).
  - **Yellow 4 — Wanted / «Разыскивается»** (`BillyTalents.Wanted`, ported from Dota `billy_wanted.lua`): at each round start, opens a top-bar enemy portrait pick window (`DuelTopBar` + `MatchActionKind.SelectBountyTarget` → `Simulation.SelectBountyTarget`) lasting all of Buy Phase + `15` s of combat (unclaimed target persists across rounds until switched; acquiring mid-fight or outside round mode picks a random enemy). Everyone sees the Wanted poster (`wanted_poster.png`) and bullet holes once claimed (`wanted_holes.png`) over the target's top-bar portrait. Every `5` s, Billy senses an unseen Wanted target within `3000` u for `2` s (Billy-only world VFX through fog: converging golden ring `billy_wanted_mark.vpcf` at `+1.5` m, live ground guide line `billy_wanted_line.vpcf` + `billy_wanted_line_core.vpcf` from Billy to the sensed spot, and Bounty Hunter Track shield `bounty_hunter_track_shield.vpcf` overhead; stops with endcap fade immediately when seen or dead). Kill or assist on the Wanted target (`IHeroKillListener`) awards `+1500` gold to Billy, `+750` gold to each participating ally (`Simulation.ComputeGoldGain`), and applies `BillyWantedRewardModifier` (`500` all-damage barrier + `+30%` MS for `10` s; MS persists full duration if barrier breaks) to Billy and living allies within `1500` u, with global sounds (`billy_d_on` on pick, `billy_highnoon_fire` on claim). (`shortcut:` no Presence Resonator seal in `fbt_unity`.)
- **Red Talents** (`BillyTalents`, `TalentCatalog.BillyTree`, mutually exclusive `TalentCatalog.RedGroup`):
  - **Red 1 — Gunfighter's Eyes / «Глазами стрелка»** (`BillyTalents.FirstPerson`, `IFirstPersonModeAbility` on `BillyD`, `BillyD.FirstPerson.cs`, `Order.MoveFacing`, `Order.WeaponSwitch`, `PlayerInput.FirstPerson.cs`, `FirstPersonBinding`, `FirstPersonKnifeStyle`, `FirstPersonKnifeSkin`, `FirstPersonGloveSkin`): permanently shifts Billy into first-person mode (`FollowCamera`, `UnitViews.BillyCombo.cs`, `UnitViews.BillyKnives.cs`, `UnitViews.Billy3pKnife.cs`, `HoverOutlineRenderFeature.SetFirstPersonGun` with per-part PBR lit CS2 rigged gloved hands, Billy's Thunderer revolver, 5 real CS2 knives — Butterfly, Karambit, M9 Bayonet, Talon, Skeleton — with authentic CS2 draw/inspect/smooth crossfaded Valve WPN_INSPECT_LOOP spins (`0.767..1.833` s Talon, `0.967..1.400` s Skeleton)/R idle-cancel FR-spam/slash/backstab animations and sounds, 9 knife finishes `FirstPersonKnifeSkin.Vanilla`..`FirstPersonKnifeSkin.TigerTooth` and 7 glove finishes `FirstPersonGloveSkin.CrimsonWeave`..`FirstPersonGloveSkin.Fade` hot-swapped live via `SettingsMenu.FirstPerson.cs`, 3rd-person revolver-to-CS2-knife swap + procedural knife run/slash/stab animations & blade-arc VFX visible to all observers, a terrain-hugging 3D ground range circle for shared Q/W range, overhead enemy HP bars + compact active-effect icons via `UnitBars.Effects.cs`, out-of-range enemy reticle indicator `FirstPersonLockKind.OutOfRange` + melee proximity/backstab reticle + live weapon/speed telemetry (under-reticle segmented ammo arc + speed readout by default via `GameSettings.FirstPersonReticleTelemetry` in `FirstPersonAimOverlay.ReticleHud.cs`, toggleable back to the bottom-right card) + on-enemy target-lock circle in `FirstPersonAimOverlay` / `FirstPersonAimOverlay.TargetLock.cs`, a dedicated split FPS HUD layout in `GameHud.uss` keeping skills/HP/Master stacked cleanly along the left wall, inventory/economy bottom-right, and compact radar top-left so bottom-center is fully clear, and **no Noir monochrome/X-ray filter**; `BillyCombo` G smoothly layers its Noir filter on top without breaking camera blend and returns cleanly to color FPS). Space also lets Billy jump over low props, jump onto/stand/walk/shoot/jump off small street objects (cars, benches, vending machines, crates, plinths, low parapets up to `~115` u via `93.3` u apex + `22` u energy-conserving mantle `BillyTalents.FirstPersonJumpStepUp`), and drop smoothly off highground cliffs and low railings (`<= 100` u) while strictly enforcing the takeoff `MapNavGrid.ComponentId` (blocking isolated pockets, water, and tall `> 115` u walls/fences/buildings; sheer `128` u cliffs cannot be climbed straight up from below). Releasing WASD over a standable prop lands cleanly on it (`BillyD.IsAirborne` = `false`); releasing WASD over a bare cliff drop smoothly glides to lower playable ground, and forced displacements settle inside the takeoff component. Network-visible Space jump (`Order.MoveFacing` with `AbilityIndex = 2`, `BillyD.AffectsUnitHeight`, `BillyD.UnitHeight`, `BillyD.CueJump` playing `billy_jump.wav` for viewers with `GameSettings.FirstPersonJumpSound` enabled, 3rd-person aerial jump pose) supports gradual Source/CS-style bunny-hopping: chaining moving jumps within the `0.15` s landing window (`BillyTalents.FirstPersonBhopWindow`, with `0.14` s pre-land jump buffer and air-strafe turn bonus) ramps `BillyD.BhopSpeedBonus` up to `450` MS with Revolver (`BillyTalents.FirstPersonBhopMaxMoveSpeed`) or `650` MS with Knife equipped (`BillyTalents.FirstPersonKnifeBhopMaxMoveSpeed`, alongside `+70` passive run speed `BillyTalents.FirstPersonKnifeMoveSpeedBonus`, clamping back to `450` MS on returning to Revolver); taking any real damage (`BillyD.OnOwnerTookDamage`) resets `BillyD.BhopSpeedBonus` and `BillyD.BhopGraceRemaining` to `0`. Equipping Knife via `Order.WeaponSwitch` (Q, works in Buy Phase & Combat, auto-holsters cleanly on casting E/F/R/T/G when off knife cooldown) replaces LMB/RMB with zero-cast-time move-preserving real LVL 1 melee knife attacks (0 bullets, never triggers `BillyQ`/`BillyW` cooldowns, respects `Simulation.ResolveDefense` and hits wards): LMB Light Slash (`0.42` s CD, `235` u, flat `40` physical damage via `BillyTalents.FirstPersonKnifeLightDamage`) and RMB Heavy Stab (`0.85` s CD, `245` u, flat `80` front via `BillyTalents.FirstPersonKnifeHeavyDamage` / `120` backstab via `BillyTalents.FirstPersonKnifeHeavyBackstabDamage`); while `BillyD.KnifeAttackCooldown > 0`, switching back to Revolver (`Order.WeaponSwitch`) and casting E/F/R/T/G are blocked until attack recovery finishes. Separate keybinds and selectors in Settings (`"От 1-го лица"` tab, isolated from MOBA conflicts, defaults: W/S/A/D direct nav-sliding movement preserving camera facing, Space = jump/bhop, Q = `FirstPersonBinding.SwitchWeapon`, F = `FirstPersonBinding.InspectWeapon` continuous tap/hold spin, R smooth idle inspect-cancel, knife model/skin & glove skin selectors, jump sound toggle, LMB = `BillyQ` or knife slash, RMB = `BillyW` or knife heavy stab, LeftShift = `BillyE`, R = `BillyF`, E = `BillyR`, T = `BillyT`, G = `BillyCombo`, LeftAlt = free cursor). Removes `BillyD` toggle (`BillyD.IsPassiveFor` = `true`, permanently armed). `BillyQ` becomes an instant zero-cast-point, move-preserving straight 3D pitched non-ricochet hardcoded LVL 0 shot (`0` s cast, `0.45` s CD, `Ability.EffectiveCombatLevel` = `0` ignoring all level buffs, `ProjectileParams.LevelLocked` = `true` & `ProjectileParams.CollideWithAttacks` = `true` — cannot gain combat level from any source including Illya F, Rohan Protagonist, Mang, matchup bonuses, or Metal Bat batting; blocked/parried by LVL 1+ shields and loses clashes to LVL 1+ attacks, `0.42×` damage via `BillyTalents.FirstPersonQDamageMult`, spends `1` bullet, requires `>= 1` bullet, can damage wards via `ProjectileParams.CanHitWards`, exact 3D cylinder ray via `BillyCombo.EvaluateRayZone` up to `±75°` pitch for grounded & flying airborne enemies, base headshot multiplier `×1.35` via `BillyTalents.FirstPersonHeadshotMult` with golden head-lock reticle & headshot VFX/SFX, muzzle-to-crosshair visual flight for Billy); `BillyW` casts faster (`0.16` s via `BillyTalents.FirstPersonWCastTime`), deals `20%` less damage (`BillyTalents.FirstPersonWDamageMult`), shares `BillyQ.EffectiveRange`, costs `0` bullets, is always D-empowered, and shatters immediately on hitting an enemy, wall/prop, or aimed ground point; `BillyE` dashes in the held WASD vector direction (`Order.CastVector`, fallback backward) while firing its 3-bullet fan strictly opposite to the dash direction; `BillyF` cooldown drops to `2` s with a `10` s serialized internal cooldown (`BillyF.StashCooldownRemaining`) on `BillyTalents.Stash`; items work on normal `1..6` hotkeys — targeted `ItemTargetKind.UnitEnemy` items (`ItemId.PigBrick`) cast onto the live crosshair-locked enemy (`PlayerInput.FirstPersonLockedTargetId`, highlighted by the on-enemy target-lock ring; linear fallback only when no enemy is locked), and `ItemTargetKind.Point` ground/blink/deployable items use `MapWorld.RayGroundOrWall` hitting ground/building walls under the crosshair or casting at exact max range along the look direction. Two optional FPS toggles live in `"От 1-го лица"` Settings: `GameSettings.FirstPersonMaster` keeps first-person view when switching to Master (`PlayerInput.FirstPersonMaster.cs`, `UnitViews.BillyCombo.cs`: Q/W seals, `KiritsuguShot` with upgraded active enemy-Master snap via `Ability.SnapsToLockedEnemyMaster`, `HeraclesCharge`, `RinBoundedField`, and `ShiroSwordBarrage` use `MapWorld.RayGroundOrWall`; Alt + key self-casts optional-target Master skills like `ShiroSwordBarrage` onto Billy; `ShiroProjection` opens its modal picker; active Len cat switches the camera to `0.72` m cat eye height with WASD direct-facing movement via `Unit.MasterDirectFacingMove` and LMB `LenCatDash` pounce + F `LenSwap`) and `GameSettings.FirstPersonMinimapBottom` moves the FPS minimap to the bottom-left corner while lifting the vertical left Hero/Master rail cleanly upward (`GameHud.uss`). `HudChrome.AllowModifierClicks` enables Alt/Ctrl/Shift-held clicks on all UI Toolkit `Button`s so Talents, Grail, Shop, Stash, and HUD controls open cleanly while holding Alt.
  - **Red 2 — Quickdraw / «Быстрая рука»** (`BillyTalents.Quickdraw`, `TalentCatalog.BillyTree`): removes `BillyQ` (`0.28 → 0` s, `BillyTalents.QuickdrawQCastTime`, `0.85×` normal Q & ricochet damage via `BillyTalents.QuickdrawQDamageMult`) and `BillyW` (`0.35 → 0` s, `BillyTalents.QuickdrawWCastTime`, `+75%` primary bullet speed `2000 → 3500` via `BillyTalents.QuickdrawWSpeedMult`) cast points while keeping vector aiming outside stance; balances zero-cast-point `BillyW` with `0.70×` damage (`BillyTalents.QuickdrawWDamageMult`) and reduced D-pellet stun (`0.30 → 0.15` s per pellet via `BillyTalents.QuickdrawWDStunPerPellet`, max `0.45` s). Enables optional enemy unit-targeting on `BillyE` (`Ability.AllowsOptionalUnitTarget`, range `750` u via `BillyTalents.QuickdrawETargetRange`, rejecting wards; live `750` u ambient range circle via `Ability.AmbientRangeHintFor` + bright gold hover outline/ring in `PlayerInput.Overlays.cs` and `AbilityVisual.BillyCrosshairFx` target lock on hovered in-range enemies in `UnitViews.Billy.cs`; ground clicks stay normal backdash without stance) so backdashing away from a targeted enemy enters a Quickdraw Stance (`BillyE.InStance`, capped at `6` shots via `BillyTalents.QuickdrawStanceMaxShots` / `BillyE.StanceShotsRemaining` and `3.2` s via `BillyTalents.QuickdrawStanceMaxDuration`, snapshot-serialized with `BillyE.StancePending` and `BillyE.SavedNormalQCooldown`) where `BillyQ` immediately refreshes on stance entry, has `0.1` s CD (`BillyTalents.QuickdrawStanceQCooldown`), weak combat LVL 0 (`Simulation.BoostWeakCombatLevel` from `0`, `ProjectileParams.CollideWithAttacks` = `true`), disables vector drag (`IVectorBounceAbility.CanVectorCast`), fires straight non-ricochet `BillyQ.VariantStance` bullets (`BillyBulletTrajMode.FlatFromGun`), spends `0` D bullets, and deals `55%` of primary Q damage (`BillyTalents.QuickdrawStanceQDamageMult`, preserved on in-flight shots even after leaving stance); auto-exits after the `6`th shot or immediately on Move, AttackMove, Stop, stun, knockback/displacement, R/T/G/E cast, death, or timeout, applying normal Q cooldown if any stance shot was fired (or restoring pre-stance `BillyE.SavedNormalQCooldown` if 0 shots were fired) while D/F/W preserve stance. Makes `BillyR` ignore regular dispellable stuns during both cast windup (`Ability.IgnoresStunDuringCast`) and channel/firing (`Ability.IgnoresStunDuringActive`), blocking manual early release while stunned so the volley still auto-fires at full channel while silence, strong undispellable stuns (`Simulation.HasUndispellableStun`), knockback, and death retain full counterplay.

## Ricardo (`Loadouts.Ricardo`, `ricardo.kv.txt`, `ricardo_abilities.kv.txt`)

STR-scaling melee brawler (`72` STR / `42` AGI / `30` INT / `2100` HP / `320` MS / `25%` base MR, `ItemId.RicardoRelic` unlocking `RicardoCombo`, full 14-node talent tree `TalentCatalog.RicardoTree` / `RicardoTalents` / `TalentVisuals.Ricardo.cs`). All skills scale from `Unit.Strength` (`LVL 1` Q/W, `LVL 2` E/F/R, `LVL 3` T, `LVL 4` G) with shared `VespaBleedModifier` (`ScaleWithStrength = true`, `0.09 × STR × stacks` magical on enemy skill cast, `-2` stacks/proc, `9` s, max `20`), WC3 `.mdx` VFX + violet tattoo emission that grows with stacks and pulses at maximum stacks or during Overload (`UnitViews.Ricardo.cs`, `UnitViews.RicardoVfx.cs`), and mastered Limbus Company stereo SFX + Korean voice + looping full-stack OST (`UnitViews.RicardoAudio.cs`).

- **D — Book of Vengeance («Книга мести»)** (`RicardoD`, `IPassiveStatsAbility`, `IAllyDamageListener`, `IAllyDamageInterceptor`, `ICastAndItemObserver`, `IRoundRuleAbility`, `IAttackMoveBlinkAbility`): every `200` enemy hero damage taken by Ricardo or an allied hero within `600` u grants `+1` stack on Ricardo (`0..10`, `ResourceBarStyle.Vengeance`, `+2` STR per stack) and applies non-stacking `RicardoVendettaModifier` (`MaxStacks = 1`, `10` s) to the attacker. Reaching `10` stacks starts looping `Hero_Ricardo_Music1.mp3` (ducking cleanly under other heroes' combo OSTs) and empowers all skills as if targets were marked; taking no enemy damage for `10` s at `10` stacks resets stacks to `0`. Consuming an empowered effect below `10` stacks removes `1` enemy mark (non-removable Strict Rules marks stay for `10` s). Swaps to active `RicardoDFamily` («БРАТАААН!») under `RicardoTalents.TheFamily` or `RicardoDMiddle` («Tatoos Overload») under `RicardoTalents.TheMiddle`.
- **Q — Street Combo («Уличная серия»)** (`RicardoQ`, `0.06` s cast, `10.5` s CD, LVL 1): directional forward lunge-punch pushing hit enemies forward while advancing with them; timed recast window (`1.20` s) chains up to `2` hits baseline or `3` hits at `5+` stacks (`3 / 4 / 5` with `RicardoTalents.DontResist`). The final hit (heavy kick, `420` u knockback, `0` s open stun) applies `2` Bleed and stuns **only on wall slam** via `Ability.OnKnockbackWallHit` (`1.17 × STR` + `0.75` s stun).
- **W — Middle Breakthrough («Брутальный натиск»)** (`RicardoW`, `0.10` s cast, `14.0` s CD, LVL 1, `680` u steerable point dash via `Simulation.StartDash` + `Ability.CanSteerActive`): standard LVL 1 `DashState` dash (affected by dash slows, `AttackClock`, roots, barriers, and standard dash clashes/parries) grabbing the first interruptible non-combo enemy hero or active Master (`125` u catch; respects stun/combo/anchor guards) into a fast `0.88` s `3`-hit drive at `0.16 / 0.44 / 0.70` s (`0.85 / 0.85 / 1.17 × STR`, `+0.58 × STR` empowered, `0` s post-stun after hit 3), finishing with `290` u knockback, `-30%` `RicardoSlowModifier` (`2.0` s), and `2` Bleed.
- **E — Watch Your Back** (`RicardoE`, `0.10` s cast, `14.0` s CD, LVL 2, `620` u unit-target): rapid dash behind the target enemy (`95` u behind) into a heavy strike (`1.48 × STR`, no stun, `2` Bleed). Under Mark or `10` stacks strikes twice (`+1.48 × STR`, `0` s open stun, `+1` Bleed), knocking the target `430` u into walls (`1.26 × STR` + `0.85` s wall-slam bonus — stuns only into a wall). Normal E dash is interruptible by stuns (only counter delivery is protected). With `RicardoTalents.BrushItOff`, also accepts ground points (`Ability.AllowsPointTarget`) as a terrain-crossing dash (`560` u) with `8.0` s CD.
- **F — Iron Stance («Стойка Среднего»)** (`RicardoF`, `0.05` s cast, `30.0` s CD, LVL 2): `1.0` s guard. Intercepts direct enemy hero damage `>= 75` in one hit (`RicardoF.CounterMinDamage`) or `>= 150` accumulated during the guard (`RicardoF.CounterAccumulatedDamage`) within `950` u (or a high-speed dash passing through Ricardo) **always puts F on cooldown** (no CD reset), grants an `18%` missing-HP `RicardoBarrierModifier` (`min 140`, `3.0` s) on proc, self-dispels debuffs, halts interruptible non-combo dashes right at contact (`95` u), locks interruptible attackers (never overriding combos, stun-immune casts/actives, Reaction Charm, or equal/higher-LVL defenses) with `RicardoGrabHoldModifier` (`AllowSupportTeleport = true`, still permitting Master W `SealShortTeleport` escape), and scales by stacks: `0..4` stacks delivers a weak counter (`0.78 × STR`, `0.25` s stun, `1` Bleed), `5..9` stacks fires a free `RicardoE` at `75%` damage (`RicardoF.CounterEDamageScale`, `RicardoF.CounterEBaseStun` = `0.40` s stun unmarked, `2` Bleed, or empowered 2-hit + wall slam when marked) without triggering E cooldown, and `10` stacks fires a free **in-place** `RicardoT` ground slam without teleporting Ricardo or triggering T cooldown (halting non-combo dashers at contact; never locking distant ranged attackers outside `460` u). If the attacker had a Mark (within reach), the mark activates and extends stun by `+0.55` s.
- **R — Sky Reprisal («Небесное взыскание»)** (`RicardoR`, `0.20` s cast, `25.0` s CD, LVL 2, `ICaptureZoneExcludedAbility`): steerable `720` u dash-grab (interruptible while dashing, respects dash clashes, never grabs or force-ends hero combos/stun-immune skills) lifting caster and victim (hero or active Master) to `360` u (`0.65` s steerable Sky-Carry) into a `0.28` s Meteor Dive (`3.00 × STR` primary / `1.75 × STR` `260` u splash, `0.45 / 0.40` s stun, `3 / 1` Bleed; empowered adds `+0.75 / +0.45 × STR` and `+0.15` s stun). Neither Ricardo nor the carried victim is invulnerable: during Sky-Carry and Dive Ricardo holds a breakable `360°` **LVL 2** `DefenseModifier` (`DefenseModifier.BypassedByUnitTarget = true`) shattered by LVL `3+` attacks (`Ability.OnDefensePierced`) and bypassed by unit-targeted abilities (any stun, knockback, displacement, shield pierce/dispel, or death cancels R and settles both units on walkable nav), while allies can hit the carried victim mid-air. Unlike G, the victim may escape during carry/dive with Master W (`SealShortTeleport`), in which case Ricardo finishes diving alone and still deals the ground AoE splash at landing.
- **T — My Hair Coupons** (`RicardoT`, `0.75` s cast, `30.0` s CD, LVL 3): standalone ground-slam (`spell_three`) holding a `360°` **LVL 1** shield (**LVL 2** at `10` Vengeance stacks; no stun immunity during cast — interrupted by any stun that lands or by shield pierce) during windup before slamming `460` u AoE (`2.12 × STR`, `0.30` s stun, `180` u push, `3` Bleed). Enemies under Mark (or at `10` stacks) take `+0.72 × STR` extra damage (`2.84 × STR` total) and `1.00` s stun.
- **G — COMPLETE AND TOTAL EXTERMINATION** (`RicardoCombo`, `0.20` s cast, Relic-locked `1×`/round, `240` s CD, LVL 4, `ICaptureZoneExcludedAbility`): first cast immediately grants `10` Vengeance stacks (activating Ricardo's OST + empowered state and pausing max-stack decay during the combo) and launches an `820` u steerable dash-grab lifting and locking the victim in unbreakable `2.0` s `RicardoGrabHoldModifier` (`RicardoComboStage.Holding`, outstretched-hand `spell_slam_three` hold). Recasting G within `2.0` s (or auto-throwing forward on expiry) hurls the victim (`1350` u, `spell_two` throw), stunning (`1.60` s) and damaging (`2.40 × STR`) the first enemy struck (or wall-slamming for `1.40 × STR` + `0.85` s stun) while pinning the thrown victim until impact. After the throw (`0.35` s), Ricardo drops into a `0.95` s ground energy charge (`RicardoComboStage.Charging`, `spell_one` crouch charge + purple lightning/aura) before leaping high (`560` u, `spell_four_two`) and cratering onto the landing spot (`360` u AoE: `5.20 × STR` primary / `3.40 × STR` splash, `+1.20 × STR` empowered, `1.75 / 1.10` s stun, Bleed), shifting the thrown victim into a slow upward 1st-person POV camera (`UnitViews.Ricardo.cs`).
  From grab to impact, Ricardo is protected from stun. The victim cannot move, act or use Master W (`SealShortTeleport`).
  The throw runs on Ricardo's clock, resists external knockback and keeps its lock through ground charge, leap and dive.
  Impact replaces the grab with a normal dispellable stun. A fallen Master leaves the grab, including Len entering her last stand.
- **White talents (0..7)** grant no cooldown cuts or magic resistance.
  `RicardoTalents.ThickSkin` grants `+200` HP, `RicardoTalents.HeavyKnuckles` grants `+10` STR and `RicardoTalents.StreetStride` grants `+30` MS.
  `RicardoTalents.JaggedStrikes` adds `1` Bleed stack. `RicardoTalents.IronGuard` raises the F barrier to `26%` of missing health with a `220` minimum.
  `RicardoTalents.RelentlessBrawler` adds `0.15 × STR` to each Q and W hit. `RicardoTalents.LongGrudge` extends Marks by `8` s and maximum-stack decay by `3` s.
  `RicardoTalents.CrushingImpact` adds `35%` wall damage and `0.25` s wall stun on Q, E and G.
- **Yellow Talents (8..11)** (`RicardoTalents`, unrestricted): `RicardoTalents.Vengeance` (enemy stun/cast-interrupt grants `+2` stacks + Mark on `6` s ICD/target; `+15%` skill damage (`+5% → +20%`) & `2×` Bleed stacks vs marked targets), `RicardoTalents.DontResist` (Q chains up to `5` hits: `3` base / `4` at `5+` stacks / `5` at `10` stacks), `RicardoTalents.BrushItOff` (`0.5%` max HP/s constant regen at any HP + point-cast wall-crossing E with `8.0` s CD), `RicardoTalents.StrictRules` (round-start rule + activation time picker via `StrictRulesPanel` / `MatchActionKind.SelectRoundRule`, open during buy phase and the first `15` s of round combat (`RicardoTalents.StrictRulePickWindow`), with a minimum `10` s activation delay (`RicardoTalents.StrictRuleMinActivationSeconds`) from both round start and mid-round selection time; while dead in an active round match, Ricardo can queue/change next round's rule via `RoundRuleViewState.PickingForNextRound`; unrestricted pick window in sandbox; 5 rules: No Master, No Combo, No Beer, No Standing Still `> 3` s excluding forced inactivity, casts and displacement, No Pigs; active `15` s measured from round combat start, once/round cap, stays enforced even if Ricardo dies mid-round; enemy violator gets `10` s unremovable Mark + fog reveal + `-15` all stats / `-15%` MR via `RicardoStrictRulePenaltyModifier` plus a one-time `OrderKind.AttackMove` (A) blink to the violator up to `700` u (`RicardoTalents.StrictRuleBlinkRange`), ally gets same without Mark/blink, Ricardo loses all stacks + `3` s stun + debuff).
- **Red Talents (12..13, mutually exclusive)**: `RicardoTalents.TheFamily` (blocked if Ricardo has no allied hero via `TalentCatalog.TryGetUnavailableReason`; unlocks ally-targeted D `RicardoDFamily` «БРАТАААН!» guarding an ally for `1` s, teleporting to them on hit, pushing them `520` u toward Ricardo's old spot, taking the damage, and firing counter F at `10` stacks when non-DoT received damage is `>= 75`; `2×` ally stack gain; `10%` passive ally damage transfer in radius without altering stacks; `+20` STR while all living allies are in radius), `RicardoTalents.TheMiddle` (unlocks active D `RicardoDMiddle` «Tatoos Overload», `50` s CD, granting `10` stacks, `+15` percentage points of magic resistance and `2×` CD tick speed via `RicardoTattooOverloadModifier` for `8` s followed by `25` s `RicardoTattooCrashModifier` `-20` all stats / `-30%` MR / `-50` MS; marks stack to `3`; previous round's top damage dealer to Ricardo starts next round with `3` permanent marks until consumed).

## Rohan (`Loadouts.Rohan`, `rohan_abilities.kv.txt`)

- **D active** drafts three conditions and three effects without replacement. The last rule uses the leftover words. Each enemy hero holds one rule per author, shown beside their healthbar as two distinct high-contrast icons (condition + effect); rules clear when Rohan dies. Base top-bar D targeting works via hero portraits (`RohanStandController.CanCastViaTopBarOn`): in the first `15` s of round combat (`RohanStandController.TopBarGlobalWindowSeconds`) Rohan can inscribe any enemy hero globally through fog; after `15` s top-bar targeting requires visibility and `RohanStandController.EffectiveCastRange`, and with `RohanTalents.BeneficialArt` allied heroes (and self) can be targeted via the top bar at any time within `RohanStandController.EffectiveCastRange`. World targeting has a `150` u forgiving cursor snap (`RohanStandController.ForgivingTargetRadius`) before falling back to opening the book. After 1.5 s it starts checking the condition (pausing facing/ally checks during stun/knockback/throw), but round-start rules inscribed through fog cannot trigger until the target enemy has appeared in Rohan's vision at least once during that round (`RohanWrittenRuleModifier.SeenByCaster`). A violation consumes the rule, tears a page for 10% max HP magical damage (does not proc enemy counters or reaction charms) and applies an undispellable 10 s effect (15 s with `RohanTalents.HarmfulArt`). Different effects have independent timers, repeating one refreshes it. No grab or ability removal.
  - Conditions are showing one's back to a visible opposing hero within 600 for over 1 s, moving beyond 800 from Rohan after entering within 700, using any pig item, using any defensive/counter skill or defensive/reaction item, getting within 500 of an allied hero, or watching Rohan or his active Stand within 600 for over 1.5 s. The two facing checks use uninterrupted 120° sectors. Ally proximity, friendly fire and colored circles enter the draft only against multiple opposing heroes.
  - Only the victim sees the cursor jump with three decoys (independent hover and order markers), false HP bars (with the minimap hidden), animated doubles, false cooldowns, or colored circles replacing heroes, Masters and Stands (targeted skills remain clickable on the circles). Only the victim hears phantom enemy G/T/R and black market sounds (with priority for visible enemies and combo cues) while random real combat sounds are suppressed. Fake HP and cooldowns pick one shifted starting value per unit/skill and then track damage, healing, casts and countdowns normally; fake item counts refresh once per simulation second.
  - Friendly fire extends offensive skills including G to allies, excluding the caster, their shared HP companion, own Master, own wards, basic attacks and items. Team membership and vision stay unchanged.
  - Inventory confusion shuffles the six active slots, hides their icons and fakes quantities for the victim while locking main-slot swaps. Restoring slot order preserves spent charges and cooldowns. The stash is untouched.
- **D passive** lets Rohan inspect enemy skill cooldowns while he has vision. Enemy inventories stay current through fog.
- **Q** uses a single untargeted input. A visible, fully marked enemy within 600 units overrides both ordinary forms. Otherwise Rohan strikes the nearest eligible enemy within 250 units or throws a sheet toward the cursor. The sheet passes through walls and map props and deals 1.0 × INT magical damage on first enemy contact (2 s cooldown). Each hit refreshes a dispellable 6 s mark specific to the caster and victim.
- **Pen and grab**: pen slashes have a 5 s cooldown (three strokes dealing 0.65 × INT each; the last pushes 170 units). The empowered grab has no cooldown and does not spend pen cooldown: it selects the nearest eligible enemy with three marks, rechecks range and marks at contact, then consumes the marks on success, deals a 1.35 × INT punch and starts a leap into the E page rip. Cleansing the hold or interrupting Rohan stops the sequence. E keeps its own cooldown.
- **Page rip on Q and E** deals 10% of target maximum health as magical damage, split between contact (4%) and completion (6%). Completion pushes the victim and disables a random eligible Q/W/E/R slot for 5 s (7 s with `RohanTalents.RippedPageDuration`). Ground E places a paper stack (`RohanPaperStack`); with `RohanTalents.ManuscriptDetonation` (+1 max stack, −4 s CD, +10 s duration) own Q sheets pierce and detonate stacks in a 320 u explosion (2.2 × INT, +2 Q marks, 180 u knockback, 0.14 s chain detonation; knockback into a stack also triggers the AoE explosion).

## Okada Izo (`Loadouts.Okada`, `okada.kv.txt`, `okada_abilities.kv.txt`)

Adapted to `fbt_unity` scale (`1950` HP, `72` base AGI, `25%` MR, `365` MS, Q/W/E/D/F/R/T/G with personal relic `ItemId.OkadaRelic`). Color palette: white-silver-slate-blue (Steel) normally, crimson (Blood) under `OkadaManslayerModifier`.

- **Q — Shimatsuken: Reduced Earth (`OkadaQ`, LVL 1, 9.5 s CD, 0.10 s cast)**: non-targeted point blink `460` u behind the clicked point (cast range `700` u) followed by a `2750` u/s reverse piercing dash (`DashTerrainMode.PassThroughAndSettle`) returning all the way back to cast origin on whiff; if an enemy is hit, Okada slices through them and travels `360` u past them (extending dash if needed). Under `OkadaManslayerModifier`, 2 flanking clones at `±240` u pierce simultaneously. With `OkadaTalents.CompressedStep`, recasting Q mid-dash stops Okada in place with a `250` u circle slash (`1.0 × AGI`), Q hits apply `0.60` s `RootModifier`, and dashing through charging F Pincers snaps F immediately. With `OkadaTalents.PhantomIaido`, plants a W-style iaido decoy at the start origin.
- **W — Moon Feint & Iaido Decoy (`OkadaW`, LVL 1, 12.5 s CD, 0.08 s cast / 0 s recast)**: sweeps a `340` u crescent slash (`2.60 × AGI` magical) while backstepping `460` u away (cancelable on cast) and leaving a stationary iaido decoy at origin for `2.60` s (visually identical to E's `280` u iaido stance). Holding the decoy charges its damage linearly up to `+75%` (`2.00 × AGI` → `3.50 × AGI`) for both manual recast swap lunge and `280` u proximity root trap (`0.65` s `RootModifier`). With `OkadaTalents.SheathPoise`, decoys charge `50%` faster and counter-slashes slice enemy projectiles (`LVL ≤ 1` at `≥ 50%`, `LVL ≤ 2` at `100%`). With `OkadaTalents.PhantomIaido`, W gains 2 charges (`ChargePool`), holds up to 3 persistent `6.0` s decoys, swaps directly via W when hovering a clone (`≤ 175` u) or when at 0 charges (`1.5` s CD, leaves a clone behind; Alt+W also works), and chains nearby decoys (`750` u, `0.18` s delay) with `45%` anti-oneshot repeat scaling within `0.5` s.
- **E — Iaido Stance (`OkadaE`, LVL 2, 11 s CD, 0.06 s cast / 0 s recast)**: enters the same crouched iaido stance and `280` u ring as the W decoy (`OkadaIaidoStanceModifier`, `−35%` incoming dmg, up to `2.40` s; moving/stopping/casting another skill cancels at 50% CD, or 75% with `OkadaTalents.ColdSheath`). Holding the stance charges lunge damage linearly up to `+75%` (`3.20 × AGI` → `5.60 × AGI` magical); reaching full stance duration (`2.40` s) without stun or root automatically unleashes the full-charge lunge forward along stance facing. An enemy entering `280` u triggers an automatic `2850` u/s piercing lunge (`620` u / `740` u under D) with `0.85` s `RootModifier` (never stuns in any variation); manual recast lunges toward cursor with `0.70` s `RootModifier`. With `OkadaTalents.SheathPoise`, charges `50%` faster, cancelling E stores `OkadaSheathChargeModifier` (`1.5` s, up to `+40%` damage on next Q/W/F/R), and charged lunges slice enemy projectiles (`LVL ≤ 1` at `≥ 50%`, `LVL ≤ 2` + Pure damage at `100%`). With `OkadaTalents.PhantomIaido`, entering stance sidesteps Okada `160` u leaving a decoy behind, and lunging triggers all active decoys to lunge simultaneously.
- **D — Manslayer · Blade Parry (`OkadaD`, 10 s CD whiff / 3 s CD parry, instant)**: holds Okada stationary in a `0.60` s LVL 2 parry stance (`DefenseModifier`) and grants `OkadaManslayerModifier` (`4.5` s active, `10.0` s passive on enemy hero kill or death within `350` u via `IHeroKillListener`). Successful parry steals the parried skill into `OkadaShimatsuken` (R), resets R cooldown, sets D cooldown to `3.0` s, unlocks movement, and extends Manslayer. With `OkadaTalents.SkyOnThatDay`, dealing hero damage extends active `OkadaManslayerModifier` (`+0.65` s every `0.45` s, capped at `6.0` s), and passive kill procs (`+300` u radius) grant `+25%` haste (`4` s) and `2000` u reveal (`5` s, no CD reset / no healing). Hosts `IPassiveStatsAbility` bonuses for `OkadaTalents.HitokiriBlood` and `IParryProjectileHook` + `0.10` s Perfect Parry (LVL 3 deflect + `OkadaCues.DParryPerfect` / gold "PERFECT" callout) for Red 13 (`OkadaTalents.SteelRhythm`).
- **F — Hitokiri Pincers (`OkadaF`, LVL 2, 14 s CD, 0.14 s cast)**: point-targeted AoE (`650` u range, `320` u radius) summoning 2 opposing spectral phantoms (3 in a triangle under D). After a `0.36` s telegraph (`0.30` s with `OkadaTalents.ThroatNoose`) with tension threads, the phantoms slice simultaneously through the center (`0.16` s dash), pulling enemies `180` u inward, dealing `3.80 × AGI` magical damage and stunning for `0.50` s. With `OkadaTalents.CompressedStep`, slicing through charging Pincers with Q or E snaps F immediately with `+60` u pull and grants `2.5` s `OkadaManslayerModifier`.
- **R — Shimatsuken: Mimicry (`OkadaShimatsuken`, 1 s CD)**: steal-only slot (uncastable when empty, except for Red 13 Deathblow) storing a parried enemy ability for `25` s and mapping it via explicit `AbilityMimicKind` overrides across all 15 heroes into 6 `OkadaShimatsukenForm` archetypes (DashSlash, WindBlade, ShadowAmbush, CrossCleaver, FlurryCounter, DelayedCut) with live source icon & badge on slot R. With `OkadaTalents.GeniusEye` (`ICastAndItemObserver`), passively sight-copies nearby enemy hero casts (`600` u / `320` u from W decoys) at LVL 1 (`8` s internal CD) into a separate reserve slot — parrying with D shifts any observed copy to reserve and drops it back into R as soon as the D-parried move is spent, while D-parry steals are always Manslayer-empowered with `+20%` damage. Under `OkadaTalents.SteelRhythm`, enemies with broken `OkadaPostureModifier` within `680` u turn R into a LVL-3 Pure Deathblow (`4.2 × AGI + 12%` missing HP, resets Q/W CDs, zero healing).
- **T — Domain of Silence (`OkadaR`, LVL 2, 28 s CD, 0.22 s cast)**: compact non-targeted 3D slash dome (`380` u radius, `1.80` s / `1.50` s under D): darkened sumi-e veil, dual boundary rings, 8 perimeter tear ribs, continuous 3D spatial slashes (`0.55 × AGI` Pure) while Okada hides in stealth (`OkadaUltProtectModifier`: `Modifier.GrantsUncancelableInvisibility`, `+70` MS, `−45%` incoming dmg). Staying inside without being stunned emerges behind the nearest enemy with a Strong Dispel, detonating all slashes for `3.60 × AGI` Pure AoE damage + `0.65` s stun. External stun, stepping outside the domain radius, or casting G (`OkadaCombo`) breaks T immediately with no finisher or cleanse. With `OkadaTalents.SkyOnThatDay`, recasting T after `0.45` s triggers early emerge (`65–100%` finisher damage) and Blood Thread extends reach by `+250` u for `0.6` s on enemies hit `≥ 2` times. With `OkadaTalents.PhantomIaido`, decoys inside the domain pause expiry, lunge on emerge, and Okada leaves a fresh decoy behind.
- **G — Shimatsuken: Hitokiri Verdict (`OkadaCombo`, LVL 3, 240 s CD, 0.16 s cast, relic + once/round)**: LVL 3 dash (`750` u at `2500` u/s, `OkadaComboStage.Dashing`) capturing the first enemy hero or active Master (respects LVL 3+ defenses, `Simulation.ForceEndHeroCombos`), seating Okada on the ground opposite the victim (`OkadaComboStage.StandoffWait`, `2.20–4.20` s hidden delay, `−50%` third-party dmg for both, up to 3 cold-white bluffs via `OrderKind.QteInput` / `IStandoffDuelProvider`, `0.55` s anti-misclick grace, victim reacts via dedicated Space only so stray clicks/skills cannot false-start; wrong button on flash punishes victim immediately as `StandoffDuelOutcome.CasterWon`, while Okada's 1st wrong press burns bluffs with `+0.22` s penalty and 2nd blows the draw into `StandoffDuelOutcome.VictimWon`). Victim flinching early triggers `StandoffDuelOutcome.VictimFalseStart` (`+15%` Pure dmg); otherwise `OkadaComboStage.StandoffFlash` opens a `0.65` s ping-compensated (`Unit.PressLag`) reaction race. `OkadaComboHoldModifier` blocks Master escape seals (`SealDelayedTeleport`, `SealShortTeleport`, `SealRecoveryBurst`), while `SealProtection` (Master D seal) dodges incoming combo damage without breaking hold. Outcomes: `StandoffDuelOutcome.CasterWon` / `StandoffDuelOutcome.VictimFalseStart` springs sharply from seated pose into the full `5.55` s FGO Arcade NP (`16.0 × AGI` Pure split across 1 blitz pass `20%`, heavy back-impale `22.5%`, 4 slow blade-grind ticks `26%`, and violent vertical rip-out `31.5%`, plus `OkadaManslayerModifier`, FGO Arcade crimson-silhouette ink-arc cut shader (`OkadaImpaleVfx`), and arms-wide maniacal laugh); `StandoffDuelOutcome.Clash` (`≤ 65` ms) sparks into a `65%` dirty flurry (`0.50` s stun); `StandoffDuelOutcome.VictimWon` immediately releases `OkadaComboHoldModifier`, deals a `38%` Pure graze, and auto-steals an active enemy skill into `OkadaShimatsuken` (R). Dramatic Dutch-tilted `SideComboCamera` and `StandoffDuelOverlay` frame both participants.
- **Talents (`OkadaTalents`, `TalentCatalog.OkadaTree`)**: 8 White nodes (`OkadaTalents.HitokiriBlood`, `OkadaTalents.CompressedStride`, `OkadaTalents.PhantomGlint`, `OkadaTalents.ThroatNoose`, `OkadaTalents.ColdSheath`, `OkadaTalents.DuelistNerves`, `OkadaTalents.BladeMirror`, `OkadaTalents.SilenceBorder`), 4 unrestricted mechanical Yellow nodes (`OkadaTalents.GeniusEye`, `OkadaTalents.CompressedStep`, `OkadaTalents.SheathPoise`, `OkadaTalents.SkyOnThatDay`), and 2 mutually exclusive Red capstones (`OkadaTalents.PhantomIaido` vs `OkadaTalents.SteelRhythm`); zero talents buff G.
- **VFX & shortcuts**: bespoke two-pass Sumi-E URP shaders (`OkadaSlash.shader`, `OkadaDashVfx.shader`), procedural 3D `OkadaVfxEngine` + `OkadaTalentVfx`, dedicated multi-channel `OkadaCloneRig`, plus imported Dota `.vpcf.txt` loops/decals in `Assets/Art/Vfx/Resources/vfx/`. (`shortcut:` Source 2's screenshake renderer is not ported as a particle renderer — Okada camera shakes are driven via `FollowCamera` from `OkadaLoadoutView`.)

## Lancelot (`Loadouts.Lancelot`, `lancelot.kv.txt`, `lancelot_abilities.kv.txt`)

Berserker of Fate/Zero, sandbox-only, stage 1 of the kit. He owns no weapon: he takes one, spends it and takes the next.
Everything scales with STR and deals magical damage. A weapon lives `7` s (`2` s of warning) and each of its Q, E, R works once.
Buttons of one weapon are at least `0.4` s apart, the next E comes no sooner than `6` s after the last one.

- **D — Knight of Owner (`LancelotD`, `12` s CD, `0.25` s cast on the move)**: the street prop nearest to the cursor within
  `450` u (no cars) becomes `LancelotWeapon.Club`; the back cables haul it into his hand (`LancelotCables`, view only). Light props give no E. A weapon spent to the last button refunds `4` s.
- **W — Intercept (`LancelotW`, LVL 2, `12` s CD, `6` s after a catch)**: `0.35` s stance, `180`° to the cursor. An enemy skill
  that meets it is stopped and gives `LancelotWeapon.Trophy`: the weapon of that hero with his one signature move on Q.
  Basic attacks and items are stopped without a trophy. An enemy within `300` u is staggered for `0.35` s. A miss leaves him exposed for `0.45` s.
- **D with a weapon in hand (`LancelotHurl`, LVL 1, `8` s CD, `0.35` s cast on the move)**: with a club he throws it at the cursor and the cables bring
  the nearest prop within `450` u into his hand with fresh buttons, taking by D then waits at least the same `8` s; with a trophy the cables tear out that prop and
  hurl it at the cursor (`0.9`, `120` u knockback; speed, distance and piercing are those of the prop) while the trophy stays with all its buttons.
- **W with a weapon in hand**: the caught weapon hangs on the back cables, its `7` s do not run. When the hand is empty it drops into it by itself
  (`0.4` s before the first button). One more catch replaces it.
- **R — Give it back (`LancelotR`, LVL 2, `0.20` s cast)**: `1.3 × STR` and `+0.4` for every button already used. A club flies and hits as its prop does
  (`0.7` s stun against a wall); the trophy is LVL 3 and returns to its visible owner within `1200` u.
  The next R waits until the thrown weapon has landed.
  After both Q and E of the weapon the cast is `0.55` s: two turns (`240` u around, for a club by its prop, `0.3 × STR` each, LVL 2), then the throw with the rest of the same total.
- **Bare hands**: Q `LancelotQ` (LVL 1, `6` s CD, `0.20` s cast): the cables grab the first enemy within `420` u (`0.5`), bring them in and slam them down
  (`0.85` to everybody within `200` u, `120` u knockback); E `LancelotE` (LVL 1, `9` s CD) runs its whole `600` u towards the cursor,
  knocks the first hero down (`0.4`), drags them `150` u and slams them (`0.9`, `0.3` s stun). Whoever cannot be dragged takes all `1.3` at the touch. E over the flying cables takes the enemy from Q, and Q slams nobody.
- **Club** (`LancelotPropStats`, one KV block `lancelot_prop_*` per prop): Q `LancelotClubSweep` (a `120` u step that stops short of enemies, then the sweep);
  E `LancelotClubVault` (`600` u over walls, slam `1.4`, no E for light props). He lands short of the cursor by the length of the prop (`slam_reach`), so its head and the blow come down on the cursor:

| Prop | Sweep: reach, angle, STR, knockback, swing | E slam | R turns | Throw: speed, distance, knockback |
|---|---|---|---|---|
| Street lamp | `340` u, `180`°, `1.4`, `200` u, `0.36` s | `220` u, `200` u ahead | `320` u | `1600`, `900` u, `220` u |
| Tree | `320` u, `170`°, `1.5`, `260` u, `0.38` s | `260` u, `320` u ahead | `300` u | `1400`, `850` u, `260` u |
| Bench | `290` u, `160`°, `1.5`, `240` u, `0.32` s | `240` u, `200` u ahead | `260` u | `1700`, `900` u, `220` u |
| Vending machine | `230` u, `130`°, `1.7`, `320` u, `0.42` s | `280` u, `140` u ahead | `220` u | `1300`, `800` u, `320` u |
| Hydrant | `220` u, `130`°, `1.6`, `260` u, `0.30` s | `240` u, `120` u ahead | `220` u | `1900`, `900` u, `260` u |
| Trash bin (light) | `230` u, `160`°, `1.4`, `180` u, `0.24` s | none | `220` u | `1800`, `900` u, `200` u |
| Tire (light) | `220` u, `160`°, `1.3`, `280` u, `0.24` s | none | `220` u | `1900`, `1000` u, `300` u |
| Crate (light) | `230` u, `150`°, `1.4`, `180` u, `0.26` s | none | `220` u | `1600`, `850` u, `160` u, breaks for `180` u around |
| Cone (light) | `210` u, `140`°, `1.3`, `140` u, `0.18` s | none | `210` u | `2400`, `1000` u, `120` u |
| Manhole (light) | `230` u, `180`°, `1.4`, `160` u, `0.24` s | none | `230` u | `2300`, `1100` u, `140` u, goes through everybody |

- **Trophy E and R by the kind of the weapon** (`LancelotTrophyKind`, WeaponKind in KV), with one feature of its owner on top (`LancelotPerk`, Perk in KV):

| Kind, owners | E | R | Features |
|---|---|---|---|
| Sword: Ikki, Zenitsu, Okada, everybody without a row | `LancelotTrophyCut`: `550` u through everybody, `1.3`, LVL 2 | goes through its owner and `500` u further | Ikki E: a second E within `1.5` s returns to the start. Zenitsu R: flies at `3800`. Okada E: not seen until the end of the dash |
| Knife: Tohno Shiki | `LancelotKnifeStep`: `300` u, `0.65`, LVL 1, a second one within `1` s | `0.10` s cast, flies at `2600` | R in the back: `+0.3` |
| Heavy: Valencina, Lei Heng | `LancelotHeavySlam`: `350` u step, `240` u circle, `1.5`, LVL 2 | flies at `1400`, `200` u splash | Valencina E: a second press in a `0.2` s gleam, `+0.3`. Lei Heng E: launches for `0.5` s |
| Line: Vespa, Hei | `LancelotReel`: flies `700` u to the point through everybody, `1.2`, LVL 1 | `30`% slow for `1.5` s | Vespa R: a second R within `1.5` s flies him to the harpoon (`LancelotReelIn`). Hei R: yanks the enemy `250` u to him |
| Crush: Metal Bat | `LancelotRam`: `550` u run that pushes everybody ahead, `1.2`, LVL 2, `0.5` s stun at a wall | `300` u knockback | R bounces into a second enemy within `450` u, `0.6` |
| Gun: Billy | `LancelotSlideShot`: slides `450` u any way and shoots the nearest seen enemy within `800` u, `1.2`, LVL 1 | `250` u blast | E hit: D is ready `3` s sooner |
| Double: Li Shuwen, Ricardo, Bruno, Rohan, Kira | `LancelotDoubleRush`: `450` u to the first enemy, `0.8`, the double hits again `0.4` s later, `0.6`, LVL 1 | the double itself flies | E: Li Shuwen `200` u knockback, Ricardo holds between the blows, Bruno goes through walls, Rohan `30`% slow for `1.5` s. Kira R: `250` u blast |
- **Trophy Q, the stolen move**: Zenitsu gives `LancelotThunder` (charge up to
  `0.6` s, `500`–`900` u, `1.5`–`2.0`), Metal Bat gives `LancelotHomeRun` (`290` u, `195`°, `1.7`, bats projectiles).
  Li Shuwen gives `LancelotPalm` (LVL 2, `400` u to the first enemy, `1.7`, `300` u knockback, a wall adds `0.4` and `0.5` s stun). Ricardo gives
  `LancelotDrag` (`220` u grab, `450` u drag, `0.4 + 0.4 + 0.9`). Bruno gives `LancelotRift` (LVL 2, `550` u through walls and enemies, `0.6`, after `1` s three
  rips of `0.4`, dispellable). Rohan gives `LancelotPage` (`250` u, `1.2`, one random skill of QWER off for `3` s, dispellable). Kira gives `LancelotTouch`
  (`300` u, `0.4`; within `4` s a second Q blows the bomb at any distance: `250` u, `1.4`; it costs no button and works without the weapon). Ikki gives `LancelotShadow` (LVL 2, a harmless shadow runs `700` u; within `1.5` s a second Q
  brings him out of it with a `260` u circle, `1.8`). Okada gives `LancelotAmbush` (LVL 2, up to `600` u, comes out `200` u behind the point and cuts `420` u back, `1.8`).
  Tohno Shiki gives `LancelotWeb` (LVL 2, `450` u leap to the first enemy, `17 × 0.11` in `200` u over `0.5` s, a stun breaks it). Valencina gives `LancelotPass`
  (LVL 2, `450` u through everybody, `0.8`; within `0.65` s a second Q goes back, `1.0`, `+0.3` inside the `0.2` s gleam of the blade). Lei Heng gives
  `LancelotTriple` (LVL 2, `260` u, `140`°, `0.5 + 0.5 + 0.9` with `100` u steps, the last one launches). Vespa gives `LancelotHarpoon` (LVL 2, `1000` u, `0.9`, sticks in an enemy, a wall or the ground;
  within `1.5` s a second Q flies him to it through everybody, `1.0`). Hei gives `LancelotWire` (LVL 1, `900` u, `0.8`, a `2` s leash: the enemy may come closer but not go
  further; a second Q yanks them to him, `0.8`). Billy gives `LancelotRicochet` (LVL 1, a bullet through everybody to the point at `200`–`1000` u, `1.1`, then into
  the nearest enemy within `450` u of it, `0.8`). Everybody else gives
  `LancelotThrust` (`380 × 90` u, `1.8`).
- **T — Knight's guns (`LancelotArmory`, `16` s CD, `0.25` s cast on the move)**: draws the automatic, next time the rifle, and so on; a gun lives and spends its buttons like any weapon in hand.
  - Automatic: basic attacks shoot `600` u (`0.6 × AGI` every `0.6` s). Q `LancelotBurst` eight bullets on the move, `800` u, `0.2` each, aimed by itself at the nearest enemy he sees in that range (nobody there: at the cursor); E `LancelotSlideFire` a `500` u slide with five bullets of `0.2`;
    R `LancelotMagazine` twelve bullets in `0.4` s straight ahead, `700` u, the line is fixed by the press; `1.3` and `+0.4` for every used button in all, nine hits give the whole of it.
  - Rifle: Q `LancelotPierceShot` (LVL 2, `0.5` s aim with a line, `1300` u through everybody, `1.9`); E `LancelotRecoil` (LVL 2, a `300` u cone of `70`°, `1.2`, throws him `450` u back);
    R throws the rifle `700` u, it blows up within `280` u.
  - T with a gun in hand is `LancelotGatling` (LVL 2, `0.45` s cast, standing): burns every whole button, `0.8` s of fire for each, eight bullets of `0.12`, `1100` u, turns `45`° a second.
- **F — For Someone's Glory (`LancelotFog`, `24` s CD)**: passive: enemies never see his exact health unless they stand within `220` u; until the first damage by him or to him they do not see
  the bar at all and cannot aim a unit-target skill at him. Active: he is invisible for `1.5` s while a double with the same weapon in hand walks `1000` u to the cursor for `2.5` s.
  Those who still see him see a solid body in thick smoke, not the usual ghost (`IUnitLoadoutView.StaysSolidWhenInvisible`, the user's word: no see-through look on him).
- **G — Madness (`LancelotMadness`, the combo, `240` s CD, `1` s cast that cannot be interrupted or moved)**: needs `ItemId.LancelotRelic` while rounds are on. Arondight for `5` s:
  a blow on a hero or a Master gives `+0.8` s, a miss takes `1` s, never more than `12` s left. `+40` STR, `+30` AGI, `+90` speed, `+25`% magic resistance at once. He burns: `3`% of his maximum health a second, never to death, not during the swing of `LancelotOverload`. Weapons are dropped, F and T are shut,
  every other button is replaced (`LancelotMadnessButton`):
  - Q `LancelotOnslaught` (LVL 2): `260` u, `150`°, a `130` u step, `1.0 / 1.0 / 1.7`; the next blow opens for `0.9` s and only after a hit, the third knocks back `260` u.
  - W `LancelotCleave` (LVL 3, `4` s CD, `1.5` s after a success): `0.45` s stance, `160`°. The skill it meets is cut, he runs up to `1400` u to its owner (`1.2`, `0.35` s stun),
    and that very skill never passes from the front again until the form ends (`IKnownAttackDefense`). A combo can be stopped but is not remembered.
  - E `LancelotPursuit` (LVL 2, `3` s CD): `480` u through everybody, `0.75`; a hit opens one more, up to three.
  - R `LancelotBreak` (LVL 3, `5` s CD): `700` u, breaks a stance of any LVL (`Simulation.BreakDefense`, `+0.8`), drives the enemy ahead, `1.2`; a wall adds `0.8` and `0.9` s stun.
  - D `LancelotShackle` (LVL 2, `7` s CD): the cables fly `950` u, `0.6`, then for `2.5` s the enemy cannot walk further than `300` u from him; when Lancelot himself walks away and the distance reaches `480` u, the enemy is jerked to `140` u from him (`3000` u/s), every time; dispellable.
  - G again `LancelotOverload` (LVL 4, `0.6` s cast): `420` u, `200`°, `1.2` and `0.3` for every second left, `380` u knockback, `0.7` s stun; the form ends.
- **Talents (`TalentCatalog.LancelotTree`, `LancelotTalents`, emblem `TalentVisuals.LancelotLake.cs`)**: numbers are constants of `LancelotTalents`. No red touches G.
  - Whites: `+10` STR; `+150` health and `+25` speed; D `600` u and bare Q `520` u; weapons live `8.5` s; W stance `0.45` s and stagger `0.5` s; bare Q `4.5` s CD and bare E `0.5` s stun;
    F `20` s CD and `2` s invisible; T `13` s CD, ten bullets in Q of the automatic, `2.2` in Q of the rifle.
  - Yellow «Долг вора»: a trophy thrown into its owner readies W (never within `3` s of the catch) and gives `+15` STR for `6` s (`LancelotDebtModifier`).
  - Yellow «Вечное мастерство»: Q, E and R of one weapon all land on a hero: `+6` STR and `+6` AGI until the end of the round (three times), G `−12` s (three times per cooldown), T `−4` s.
  - Yellow «Сорвался с цепи»: a landed R readies bare E once per throw, and for `3` s it reaches `900` u; a new weapon in hand ends the bonus.
  - Yellow «Швырнуть добычу»: for `1.5` s after bare E slammed an enemy, bare Q takes that enemy without aiming and throws them up to `450` u to the cursor (`0.5` at the grab, `0.7` in `200` u at the landing);
    a wall adds `0.8` and `0.7` s stun. Out of reach, behind a wall, unseen or not to be grabbed: the usual Q.
  - Red «Рыцарь-вор»: the last weapon caught by W is remembered until death or the end of the round. With empty hands D takes the prop or, when he himself is closer to the cursor, that weapon; self-cast always takes it.
    The Q of a weapon caught by W works twice, `0.6` s apart; presses in between are dropped.
  - Red «Чёрный зверь»: with empty hands `+15` STR and `+40` speed; a bare Q or E that lands on a hero readies the other one, up to `2` times until he takes a weapon. A weapon caught by W with empty hands goes onto the cables too; there it waits up to `4` s, D takes it at once and for free.
- **Relic (`ItemId.LancelotRelic`)**: opens G; the picture is the author's joke. Pressed, it shows a picture over his head for `4` s, `2` min CD, no effect on the fight.
- **VFX & shortcuts**: `LancelotFx` on `SkillFxLayer`, FGO Arcade clips timed in `LancelotLoadoutView`, the club in hand and in flight is the taken prop itself (`LancelotHeld`), the trophy is a dark copy of the owner's weapon (`LancelotTrophies`), a bare-handed owner is stolen as a shape (`LancelotDouble`), everybody else gives his own sword (`LancelotHands`). Sounds and the kind of blow come from the thing in hand (`LancelotStyles`), never with a voice of its owner. Madness has effects and sounds of its own (`LancelotFx.Madness.cs`, `LancelotStyles.Arondight`); its music is `Lancelot/madness_ost`, started in the wind-up so that the strike of the orchestra (`19.44` s of the track) meets the burst.
  (`shortcut:` balance numbers are first values, not tuned in play.)
