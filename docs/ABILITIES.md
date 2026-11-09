# Abilities

Per-ability behavior as ported, with what is left out. Numbers live in the addon's KV
(Assets/Data/Resources/npc); the spec is the addon's Lua and its docs/ABILITIES.md (whose
numbers are older than the KV: the KV wins).

## Ikki

### Q — slash (`IkkiQ`, ikki_q.lua)

- No target. Cast `custom_cast_time` (0.36 s) on Ikki's clock; cooldown `custom_cooldown`
  (3.5 s) from completion; a stun during the cast cancels it and still starts the cooldown.
- On completion, along Ikki's facing at that moment (not the cursor): every live enemy whose
  origin is within `hit_radius` of his origin and inside `hit_angle` around the facing
  (boundary included) takes agility × `damage_multiplier`. Survivors get a `stun_duration`
  stun on their own clock and a `knockback_distance` push along the facing over
  `knockback_duration` of Ikki's clock, no lift. The hit ignores defenses.
- Ikki gets a `duration` frontal defense, LVL = KV CombatLevel (1), arc `defense_angle`,
  deflecting (`ParryKind.Deflect`), and a 0.14 s control lock (WC3 staging: strike at 0.36,
  unpause at 0.50; the Dota copy had 0.1).
- View: attack_2 at rate 1.25 from cast start, held through the lock, then at rate 1 until
  Ikki gets an order or the clip ends (WC3: the pose runs until the next order; the Dota
  copy cut it at 0.46 s). ikki_slash at completion with CP0 at Ikki facing his way,
  CP2 = (facing angle in degrees, 0, 0). Camera shake for Ikki's player: WC3 magnitude 10.5
  for 0.3 s.
- Not ported: Combat Boost (F: cast 0.24 s, rate 1.5, LVL bonus), the combo time slow's
  cooldown reduction, the Ikki.YH-Q sound, Len's cast takeover (CustomCastVisual),
  TargetingPolicy filters, buffered orders during the lock.

### W — guarded dash (`IkkiW`, ikki_w.lua)

- No target. The cast is a 0.40 s stance (`IkkiW.StanceTime`, WC3; the KV's
  `custom_cast_time` 0.35 is the Dota copy's): Ikki gets a frontal defense for the
  cast, LVL = KV CombatLevel (1), arc `defense_angle` (180), deflecting; a stun cancels the
  cast and the defense, cooldown `custom_cooldown` (18 s) still starts.
- A parry during the stance (an attack of its LVL or lower in the arc) turns Ikki back along
  the attack and completes the stance at once into the dash, one LVL higher (cap 5).
- The dash: along the facing, `dash_distance` 650 at `dash_speed` 2551.5 (0.25 s),
  hit reach `dash_hit_radius` 150 sideways and `dash_hit_forward_radius` 90 ahead (plus the
  target's hull), front only, `collision_radius` 120 against other dashes, LVL as above.
  It stops on the first enemy touched, at the contact: agility × `damage_multiplier` (3.5),
  `hit_stun_duration` 1 s stun, `knockback_distance` 75 along the dash over
  `knockback_duration`. A defense of its LVL blocks it (stops at contact) or deflects it 90°
  aside. An enemy dash touching it clashes by LVL.
- Completed or hit (WC3: every dash ends in a strike): a Q-shaped strike at the stop point,
  Q's `hit_radius` 260 / `hit_angle` 230 with W's damage, stun and push, sparing the target
  already hit; Q's frontal defense (`duration` 0.2 s, `defense_angle` 230, LVL 1, deflect);
  a 0.12 s control lock (WC3 Kurogane_Hold_1; the Dota copy had 0.16). W's own KV
  hit_radius 180 / hit_angle 230 are unused. Blocked, clashed or stunned: none of this.
- View: spell_ready at 1.5 during the stance (WC3); at the dash ikki_w_maybe following Ikki
  and spell_two at 2 (WC3), frozen after 0.2 s of the dash; completed or hit, it resumes at 1.5 and
  plays on until an order or its end (WC3), with ikki_slash (CP2.z = 0.1), a camera shake for
  Ikki's player (WC3 8.5 for 0.3 s) and on a hit ikki_w_hit. A deflected dash shows
  parry_ember at its dasher.
- Not ported: the Ikki.ikki_W and
  Ikki.YH-Q sounds, Len's cast takeover, TargetingPolicy filters, the finish position
  settle out of other units (FindClearSpaceForUnit), buffered orders during the locks.

### E — marker and recast (`IkkiE`, `IkkiEE`, ikki_e.lua)

- E: point, instant, cooldown `custom_cooldown` 22 s. Ikki turns to the cursor at once (WC3
  SetUnitFacing; Dota does not turn) and becomes invisible for `invisibility_duration` 1 s
  (`InvisibleModifier`: enemies do not see him; any cast or damage he deals ends it). A
  marker flies from him toward the cursor: `projectile_distance` 600 at `projectile_speed`
  1200, then `slow_duration` 0.5 s at `slow_speed` 150 (675 in 1 s). It hits nothing and
  dies with Ikki.
- While the marker flies, the E key casts the recast (`IkkiEE`, slot 3, `IkkiE.Recast`).
  At its start the marker is spent; Ikki appears on it, facing its flight, with a frontal
  defense for the cast (LVL 1, `defense_angle` 180, no parry). A stun drops the defense.
- Strike at 0.28 s (`IkkiEE.StrikeTime`, WC3; KV `custom_cast_time` 0.32 is the Dota
  copy's): enemies within `hit_radius` 240 of a point `IkkiEE.StrikeOffset` 85 ahead
  (WC3's strike point; Lua uses the sword attachment) take agility × `damage_multiplier` 5
  and a `stun_duration` 2 s stun, unless a defense of LVL ≥ 1 facing the point blocks it.
  Then a 0.12 s lock (WC3 unpause at 0.40; the Dota copy had 0.2).
- View: the marker draws ikki_e_main (CP0 at the spawn, then bound to the ghost's sword by the
  effect; CP3 position, CP1 ahead by the speed, CP2 speed),
  ended by its endcap when it runs out, dropped when spent. The recast plays spell_four at
  1.5 from the landing and on until an order (WC3), ikki_e_hit at the strike point, a camera
  shake of 8.5 for 0.4 s for Ikki's player (WC3).
- Not ported: sounds (Ikki.YH-E, YH-E2,
  YH-Q), true sight, the ally view of an invisible Ikki (Dota: translucent; here drawn as
  usual), WC3's ghost clone along the line and afterimage at the landing, the landing
  settle (FindClearSpaceForUnit), TargetingPolicy filters. WC3's push of 120 and its strike
  numbers (r 325, AGI × 22) are mechanics: Dota's kept.

### F — Combat Boost (`IkkiF`, `CombatBoostModifier`, ikki_f.lua)

- F: no target, cooldown `custom_cooldown` 60 s (stands in for once per round). A 1.5 s
  stance (`IkkiF.StanceTime`, WC3; KV `custom_cast_time` 2 is the Dota copy's); a stun
  cancels it and the cooldown is paid. Then the boost for `duration` 30 s.
- Boost: `bonus_agility` +30 (`Unit.Agility`), walk speed `movespeed` 650
  (`Unit.CurrentMoveSpeed`), `level_bonus` +1 on Q, W and E2 LVL (defenses, the W dash and
  its counter, the E2 strike; capped at 5).
- Faster skills (WC3 staging): Q casts in `buffed_cast_time` 0.24 and pauses
  `IkkiQ.BoostedPostCastLock` 0.12; W's dash end pauses `IkkiW.BoostedPostCastLock` 0.06; E2
  strikes at `IkkiEE.BoostedStrikeTime` 0.18 and pauses 0.12.
- Blink: an attack-move order (A + left click) teleports Ikki toward the point, up to
  `teleport_range` 500, facing it; then `teleport_cooldown` 8 s, during which attack-move is a
  plain move. A Q that dealt damage makes the blink ready at once.
- View: spell_channel at 1 for the stance, camera noise 30 for 0.7 s at its end (WC3); Q at
  1.5, W's dash end at 2, E2 at 1.75 while boosted. HUD slot F, state "ШУРА".
- Not ported: F's effects (the user makes them in Unity), F-F (ikki_f_f, relic item only),
  sounds (Ikki.ikki_F, YY-EXG), the speed limit 750, the blink's settle out of hulls,
  once per round (rounds), the combo (ikki_g) applying the boost. WC3's end-of-buff pause
  and cripple and its speed 950 / blink 600 are mechanics: Dota's kept.
