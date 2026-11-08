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
  deflecting (`ParryKind.Deflect`), and a 0.1 s control lock (Lua POST_CAST_LOCK_DURATION).
- View: attack_2 at rate 1.25 from cast start, kept 0.1 s after completion; ikki_slash at
  completion with CP0 at Ikki facing his way, CP2 = (facing angle in degrees, 0, 0).
  attack_2 is 36 frames at 30 fps (1.2 s, 0.96 s at 1.25): the Lua override ends after
  0.46 s, mid-clip, then blends to stand/walk over attack_2's fade_out_time (0.2 s).
- Not ported: Combat Boost (F: cast 0.24 s, rate 1.5, LVL bonus), the combo time slow's
  cooldown reduction, the Ikki.YH-Q sound, Len's cast takeover (CustomCastVisual),
  TargetingPolicy filters, buffered orders during the lock.
