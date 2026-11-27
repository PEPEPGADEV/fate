# Abilities

Per-ability behavior as ported, with what is left out. Numbers live in the addon's KV
(Assets/Data/Resources/npc); the spec is the addon's Lua and its docs/ABILITIES.md (whose
numbers are older than the KV: the KV wins).

## Ikki

<!-- Created by ChatGPT/Codex: cue timing from the Lua and ikki_sounds.vsndevts. -->
The imported Dota clips play from the hero's world position. The T second hit and F-F
also play YH-hit from each affected victim.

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

<!-- Created by ChatGPT/Codex: T mechanic, staging and effects from the current Dota sources. -->
### T — Heavy Slash (`IkkiT`, ikki_t.lua)

- Cast 1.2 seconds, also under F; cooldown 50 seconds from completion (KV, overriding
  stale addon documentation). The cast plays spell_channel_one at 0.75. Enemies in
  the forward 270-degree sector within 350 receive 80% movement and 98% turn slow
  for 1.5 seconds on their own clocks. Leaving the area keeps the slow. Interrupting
  before the first strike removes only this cast's slows. Absolute move-speed overrides
  retain their existing precedence; action and attack clocks are unaffected.
- Completion captures F's timing state: new_3 at 1.5 for 0.5 seconds (0.2 with F),
  then spell_channel_three at 1.5; hit after 0.16 seconds without restarting that clip.
  The same lock remains for 1.34 seconds after the hit (1.1 with F), followed by an
  unlocked 0.05-second animation tail. The newest two supported orders are buffered
  during the post-cast lock and replay after it. Stun/death cancel the sequence and queue.
- While preparing or winding up, a living enemy starting a custom ability within
  500 (inclusive, current positions) triggers the first strike immediately, skipping
  all remaining preparation and hit delay. Allies, R's native toggle, passives and
  starts after the swing begins do not trigger it. Reactions run before the new
  ability's start hook; ordinary instant abilities still execute afterward as in Dota.
- First hit: AGI times 6 and 1.2-second stun, with a 0.2-second frontal 270-degree
  deflecting defense on Ikki at base LVL1 (F raises it). No knockback. Both hits ignore
  defenses without breaking them; book W's area immunity is respected.
- Surviving first-hit targets receive current AGI times 5 and a 1.5-second stun one
  second later on Ikki's clock. No new range/sector test. The delayed hit survives
  recovery interruption, caster death and later casts, and ignores dead targets.
  Stages, event counters, per-cast slows, pending hits and buffered orders are serialized.
- Dota particles: sword flare follows attach_sword for 2 seconds, world-space blade
  slash gets CP2.x = facing degrees and a 1-second registry lifetime; both hits play
  the red impact at each victim's attach_hitloc for 1 second, including its child effect.
  All four particle definitions have supported functions and no unread fields.
- The sword's original light_glow_01 and basic_flare_rays textures are imported from
  the engine's core VPK at their source paths; no runtime texture substitutions remain.
  Not ported: charged-release notifications (no charged
  abilities), decoy takeover and invulnerability/untargetability filters (no such systems).

<!-- Created by ChatGPT/Codex: Dota passive and effects, requested 2026-11-10. -->
### D — First Level (`IkkiD`, ikki_d_passive.lua)

- Automatic, no cast order. First enemy dash or custom projectile within radius 750
  (inclusive) slows by 85% for 1 second of Ikki's ordinary clock; cooldown 15 seconds,
  beginning at capture. Numbers come from KV. D remains in the HUD while the book is open.
- Attacks born inside are caught immediately; others are checked in creation order
  after movement and before clashes. Utility dashes and the non-colliding E marker count.
  Allied attacks and explicitly immune projectiles do not trigger it. Stun does not disable D.
- Only the captured attack's movement, lifetime and attached animation/effects slow.
  The owner's other actions and cooldowns keep their clock; range is unchanged. One
  attack per Ikki at a time, no overlapping slows on an attack, no second capture of
  that attack by the same Ikki. An attack ending releases the capture immediately.
- Slow duration and cooldown continue after Ikki dies. Other attack-clock multipliers
  survive expiry; clocks, capture history and the separate proc event survive snapshots.
- Dota icon and both effects: permanent radius ring (also on death), CP1.x = radius;
  following proc burst removed after 2 seconds on Ikki's clock. Invisible enemies' rings
  are hidden. Imported textures, SetToCP and MovementPlaceOnGround are supported.
- Not ported: passive suppression/unlearning (no such
  mechanics yet), decoy-model ring handoff (no decoys). Ground traces use the flat arena.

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
  cooldown reduction, Len's cast takeover (CustomCastVisual),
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
- Not ported: Len's cast takeover, TargetingPolicy filters, the finish position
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
- Not ported: true sight, the ally view of an invisible Ikki (Dota: translucent; here drawn as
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
- Not ported: F's effects (the user makes them in Unity),
  the speed limit 750, the blink's settle out of hulls,
  once per round (rounds), the combo (ikki_g) applying the boost. WC3's end-of-buff pause
  and cripple and its speed 950 / blink 600 are mechanics: Dota's kept.

<!-- Created by ChatGPT/Codex: Dota F-F and its effects, requested 2026-11-10. -->
### F-F — boost dash (`IkkiFF`, ikki_f.lua)

- During Combat Boost, F's slot swaps to F-F, including with the book open. Independent
  5-second cooldown; no relic requirement in the prototype until items exist.
- Instant point cast captures the direction, falling back to facing for a zero-length
  aim. Preparation is a separate 1.2-second harmless dash, accelerating from 64 to 182
  (147.6 units). It ignores D and only direct unit-target effects can affect Ikki.
- Then an attacking dash travels 900 at 4200, with side/forward reach 120 plus hull,
  front only, base LVL1 without F's bonus. Each enemy is hit once, without stopping,
  for current AGI times 5 plus 100% of Ikki's current missing HP. No stun or knockback.
- Equal/higher defenses block normally; dash clashes and parries use the common system.
  Completion, blocking or a clash freeze the pose for 0.2 seconds. A miss immediately
  costs 35% of current HP (minimum 1) and stuns for 2 seconds; the pose holds for 0.2.
  Stun interrupts either moving stage without a miss penalty. Every strike-stage end
  spends F; an interrupted preparation preserves F. Death clears the sequence.
- The soft lock stores the newest two move/attack-move/cast orders, replaying them
  when control returns. Phases, direction, impact flag, events and queue are serialized.
- One spell_channel_two clip runs at 0.05 during preparation, 0.7 during the strike,
  then freezes. Clip and sword rays use the current dash clock. The sword follows
  attach_sword1; CP1 has the hero's facing. The one-shot rope spans the full route
  at height 128, with CP0 facing along the captured direction and CP3 at the end.
  Its particles and 1-second registry lifetime follow the strike clock, including D.
  Ending the dash releases D's factor from the remaining particles.
- Five active particle definitions (eight including disabled children) use supported
  functions with no unread fields. Added the two required VRF initializers. Five
  new native Dota textures; the existing missing-glow alias also serves F-F.
  Not ported: relic gating, ending the combo slow (combo is not implemented).

<!-- Created by ChatGPT/Codex: Dota-only book port, requested 2026-11-10. -->
### R — book (`IkkiR`, `IkkiBookDash`, ikki_r.lua and ikki_common.lua)

- Instant toggle, no cooldown. Q/W/E become book dashes; R and F stay available. Closing
  preserves movement, a cast or a dash. Opening waits for a cast, dash or recovery lock
  (up to two queued R toggles); stun rejects either toggle. A manual toggle breaks
  invisibility like any native Dota ability. Death closes the book and clears its queue.
- E's flying marker survives opening; its recast is inactive while the book is open.
  Closing restores the recast if the marker still flies; expiry does not replace book E.
- Each book dash is instant, does no damage or stun, and starts its own KV cooldown
  (10 s). Q/W use facing; E needs a living visible ally/enemy other than the caster.
  Q/E lock movement and other casts while travelling; R can still close the book.
- Book Q: 550 forward at 1250, LVL0, no unit hits or attack clashes. Another book Q
  during its dash bypasses its cooldown, ends the dash, closes the book, clears normal
  Q's cooldown and starts that Q's usual cast. At any dash end, an overlapping Ikki
  searches backwards toward the start in 8-unit steps; a free current position stays.
- Book W: 550 backward, retaining facing, linearly accelerating from 300 to 1000 over
  0.30 s of its own clock. The dash budget includes that interval. Any new move,
  attack-move or cast order ends W and executes; R toggles without cancelling W.
  LVL = KV CombatLevel (1), raised by Combat Boost. An enemy dash of higher LVL or
  already parried passes through; equal/lower LVL is deflected 90 degrees aside and
  spares Ikki. Equal LVL ends W at the end of the collision tick; lower LVL lets it
  continue. Dash collision radius is Dota DashManager's default 120. Throughout W,
  Q/W/E2 area strikes and dash hits skip Ikki; direct damage and stun can still land.
- Book E: range 800, at 1500 toward the target position seen at cast start, up to 800;
  stops 64 before the two hulls touch. Clears regular Q's cooldown and closes the
  book even if already at contact. A successful dash gives 1 s invisibility. No tracking.
  Target ids travel through input resend packets; invalid, self, dead, out-of-range
  and invisible enemy targets are rejected before spending cooldown.
- View: Dota icons; dash clips spell_one / spell_ready / walk at rate 1, stopped at
  dash end. The user makes book effects in Unity. No Warcraft reference was used.
- Not ported: projectile deflection (no attacking projectiles exist yet), terrain
  checks during Q backtracking (no terrain/pathing yet), the general buffered-order
  system for Q/E (as with the existing skills). R's toggle queue is implemented.

<!-- Created by ChatGPT/Codex. -->
## Zenitsu

### Q — Thunderclap Dash (`ZenitsuQ`)

- The first Q locks the aim and charges for up to 3 seconds on Zenitsu's clock.
  Press Q again to release early, or the dash launches automatically at full charge.
  Release and stun interruption start the 15-second cooldown. Stun cancels the charge.
- A straight dash up to 1200 units, with Dota's one-second dash budget, hits each enemy
  ahead once within 120 sideways. Charge scales speed from 700 to 5400, damage from
  1.5 to 3.5 × agility and stun from 0 to 2 seconds. At half charge it reaches LVL2.
  Partial charge deals magical damage, using the target hero's KV resistance.
- Full charge reaches LVL3 and deals pure damage. During that dash, only directly
  targeted effects can hit Zenitsu. A dash of LVL3 or higher can still clash.
- Plays the model's spell9 charge and spell15 dash. The existing Dota charge and
  lightning systems follow the corresponding clocks. The full dash shows the lightning
  and ground ring. Release plays either original Zenitsu.Q sample. Portrait and icon
  come from the addon.
- Q spends up to three units from D's reserve on start. Three units release the
  full dash immediately. A smaller reserve shortens the remaining cast time, and an
  interrupted cast returns its accumulated charge to the reserve.

<!-- Created by ChatGPT/Codex. -->
### W — Zig-Zag Thunder (`ZenitsuW`)

- Hold W to aim and release the key to lock the cursor point and start charging.
  The local route preview starts with the stored charge and grows as charge builds.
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

<!-- Created by ChatGPT/Codex. -->
### E — Thunderclap Lift (`ZenitsuE`)

- First E locks direction and charges for up to 3 seconds, consuming D's reserve.
  Second E releases early. The 1200-unit dash scales from 700 to 5400 units/s,
  LVL1 to LVL3, 1.5 to 3.5 × agility damage and 0.5 to 2.5 seconds of stun.
- A partial charge hits all enemies along the route with magical damage. At one
  unit of charge it also marks surviving victims for the ordinary D finisher.
- Full charge deals pure damage to the first enemy only and drags that living
  enemy to the dash end. It uses the same direct-only protection as full Q/W.
  A completed dash lifts both participants for `ZenitsuE.AirDuration`; the
  caster reaches 800 units and the target 600 after `ZenitsuE.RiseDuration`.
  The target descends slowly until the caster catches it during `ZenitsuE.FallDuration`.
  Flight height is derived from E's snapshot state and is view-only; hit tests stay planar.
- At normal landing the victim takes another 1.5 × current agility as pure damage,
  then D's mark bursts for its ordinary magical damage. Flight uses the caster's
  clock, blocks all orders and loses the dash's area protection.
- An external stun makes both participants fall from their current heights in
  0.2 seconds. Control stays locked to landing; landing damage and D's burst cancel.
  A newer dash, blink or knockback takes ownership of the displaced unit. A displaced
  victim receives no landing damage; a displaced caster releases control and cancels
  the mark while the victim finishes its flight. Death safely releases the pair.
- E's icon, hit/lift/drop sounds and particles are original Dota assets. The flight
  uses the imported clip named 1 at 0.7×, rise/fall beams with CP0/CP3, hidden falling
  lightning, landing dust and the supported parts of the aftershock. The ground ring
  and camera focus stay at ground level; health bars follow the airborne models.
- The landing shockwave's particles use radial normals relative to CP3.
  Its debris glows bind to parent particles and inherit their positions and fivefold size.
- shortcut: the stock aftershock's projected decals and deferred light remain
  unsupported. Its original flare textures load from core.
  Camera shake uses the existing view hook. These limits do not affect damage or timing.

<!-- Created by ChatGPT/Codex. -->
### R — Thunder Launch (`ZenitsuR`)

- Locks direction and charges for up to 6 seconds, spending up to 6 from D's reserve.
  Press R again to release. Cooldown is 30 seconds; interruption refunds gathered charge.
- Below 3 charge: the ordinary 1200-unit dash, speed 700–5400 interpolated over all 6
  charge, LVL1, 1.5–3.5 × current agility and up to 2 seconds of stun; surviving hits
  with at least one charge mark D. Damage is magical below full charge.
- From 3 charge: speed 3600–6000 and LVL2 (LVL3 at full). The first target takes the
  initial hit without a D mark; the dash stops 500 beyond its projection, extending
  past the original range when necessary. A lethal hit does not start the series.
- The victim rises under quadratic air drag to 1000 units at 0.82 seconds and lands
  after 2 seconds. Its lift/stun cover the series plus the remaining approach.
  Ordinary knockback is blocked while R owns the lift; a newer dash or blink releases
  that claim. A captured height blends out during flight. The lift outlives caster death.
- After a 0.3-second pause, one harmless routed dash circles eight chords of radius 500,
  each nominally 0.1 seconds. Back at the stop point, spell9 winds up for 0.6 seconds,
  facing the target every tick. The final dash crosses its current ground position
  and ends 500 beyond it. All enemies hit take the same agility damage, 1.5 seconds
  of stun and D marks; normal completion starts D's usual finisher.
- All three charged dashes hide the model and have direct-only protection and a clash
  floor at their current LVL. Only 6 charge changes both hits to pure damage.
  Stun/death interrupts the caster's sequence and releases its lock; movement and
  ability orders cannot interrupt the locked stages. Killing the primary during the
  final dash does not suppress collateral hits further along it.
- Original charge/hidden/simple lightning, hit impulse, spell9/spell15, icon and
  Zenitsu.R/Zenitsu.E.Drop audio are connected. Active trees and fields are audited.
  Particle lights remain unsupported; see docs/ZENITSU_R_VFX.md. Anchored combo units
  and strong dispels await their systems. Tests cover stages, interruption, damage,
  motion, snapshots, delayed network replay and actual skinned animation movement.

<!-- Created by ChatGPT/Codex. -->
### T — Thunder Dance (`ZenitsuT`)

- Unit-target charge up to 6 on the caster's clock, spending up to 6 from D's reserve.
  Press T again anywhere to release the captured target. The current KV limits the
  initial target to 3000; release uses its current seen position without another range check.
  Interruption refunds held plus spent charge and starts the 30-second cooldown.
- From charge 3, every 0.25 seconds enemies within 256 take 0.5 × agility magical
  damage and a 0.3-second stun. Area protection excludes them. Pulses stop on release,
  stun or death; the original seal starts with the first pulse.
- Within 400 on release: an area opening hit of 1.5 × agility, then 4–8 straight
  passes around the fixed target position, endpoints 500 away and rotated 15 degrees.
  Count is floor((4 + floor(8 × progress)) / 2) + 2; speed retains the source's
  old-route length divided by its 0.75–1.2-second duration and then by two.
  Each leg can hit each enemy once for 1.5 × agility and stun for one second.
  Opening and passes do not mark D. They ignore directly protected victims.
  Death of the primary or displacement by 300 from the center stops the series.
- From charge 3, a completed close series holds spell9 for 0.7 seconds, facing the
  target at windup start. Then a 1200-unit dash aims at its current position, moving
  at 3600–6000 with fixed 3 × agility damage, 1.5-second stun and D marks.
- Beyond 400, targets at most 1050 away get the final dash directly. Farther targets
  get a harmless fixed zigzag: ceil((distance - 250) / 400) jumps, capped at eight,
  alternating 420 to each side, plus the on-axis endpoint 250 short of the target.
  Each route point takes 0.2–0.1 seconds on average by charge. After a 0.5-second
  spell9 hold, the final dash aims again and travels 1200 at 1200–6000 speed.
  Hits deal 1.5–6 × agility, stun for 0–2 seconds and mark D when sufficiently charged.
  A target escaping the actual dash receives no guaranteed damage.
- All dashes use LVL1/2/3 for charge below 3 / from 3 / full 6. Protection and model
  hiding begin at 3; damage becomes pure only at 6. Final dashes hit protected primary
  targets directly; collateral remains area damage. Completed final dashes use D's
  ordinary finisher. Stun/death or newer forced movement cancels the sequence/lock.
  A reflected close series ignores primary loss, hits both teams and never starts a finisher.
- The charge stretches spell9 over six units; dash phases use spell15. Original T
  icon, voice, pass lightning/endcap and aftershock are connected. Final contacts play
  the original drop sound. See docs/ZENITSU_T_VFX.md for the audited particle limits.

<!-- Created by ChatGPT/Codex. -->
### F — Godspeed (`ZenitsuF`)

- Current Dota Lua/KV only, explicitly requested by the user; no Warcraft staging.
  F plans for 15 seconds, spending up to 10 of D's reserve as initial progress.
  Gathered charge caps at 10; the remaining time can be used to place points.
  Cooldown is 75 seconds on release, timeout or interruption.
- Q/W temporarily become route actions without restarting the cast. Q adds up to
  one segment per whole charge, at most ten. Each segment starts at the preceding
  virtual endpoint, clamps to 1000 units and rejects clicks closer than 16 units.
  Own route beams and precast effects are private; enemies see the original warning
  line and allies see neither. The owner's camera recentres on each new endpoint.
- W releases early; timeout releases at full charge. No recorded points means no
  blast or dash. Movement and other skill orders cancel planning, refund gathered
  charge to D and restore Q/W. Stun, including a sub-tick stun, also cancels planning.
- A recorded route releases an original blast, pushing enemies within 400 by 350
  over 0.25 seconds without damage or stun. Area-protected targets are ignored.
  Spell8 then plays for 1.5 seconds with all orders locked. This timer survives stun;
  death cancels it. Knockback/teleport does not shift the recorded world points.
- The LVL3 dash follows all recorded legs at 1000–10000 units/s. Each enemy is hit
  once for charge fraction × 10 × current agility and stunned for 0.1–3.5 seconds.
  Full charge deals pure damage; partial charge deals magical damage. F hides the
  model under the original lightning but has no area protection or clash floor.
  Surviving hits get D marks; only normal completion starts the ordinary finisher.
- Spell9 stretches over the remaining planning time after spending reserve. Release
  uses spell8; the hidden dash plays walk on its attack clock. Original charge, route,
  blast, strike and trail particles, icons and sounds are imported. The strike's stock
  Harpy sound event is played explicitly alongside Zenitsu.F.Strike.
- shortcut: support-unit charge bonuses/Len cancellation rules and map fog do not
  exist here. Particle deferred lighting and control-point lighting remain unsupported;
  see the F particle README. Model/hitbox placement and bone attachment use the live
  animated hero, including hidden meshes. All active textures
  exist, supported operators have no unread fields, and the 63-effect tree is tested.

<!-- Created by ChatGPT/Codex. -->
### G — Thunder combo (`ZenitsuCombo`, `ZenitsuComboDash`)

- Current Dota mechanics, staging, original effects, animations, icon and audio.
  G charges three seconds without spending D reserve. Cooldown 400 starts on press.
  The charge takes damage but resists stun and forced movement, with area pulses.
- Overcharge blasts/pushes enemies, grants enemy protection and starts arena lightning.
  Spell8, blink/pause and a camera transition lead into a 30-second hidden flight.
  Q replaces the ordinary panel; the wheel rotates its ground-cursor line by five degrees.
- Q spends three flight charge, prepares/blinks, then crosses the arena in 0.75 seconds:
  LVL3, magical damage 6 × agility, two-second stun and D marks. Equal/higher LVL
  attacks can clash. It returns above centre after retaining the endpoint for 0.1 seconds.
  With at most three charge it still runs once and ends the combo at its endpoint.
- Successful D bursts refill flight by their configured bonus, then reserve after the
  final dash. Base bonus is zero until relic upgrades exist. Expiry/death restores input,
  panel, music and camera. G is exposed directly in this prototype, without item gating.
- See docs/ZENITSU_COMBO.md for the complete numbers, prototype map bounds,
  original resource audit and explicit shared renderer limits.

<!-- Created by ChatGPT/Codex. -->
### D — Thunderclap Finisher (`ZenitsuD`)

- The active cast takes 0.4 seconds and adds 3 to the shared reserve, capped at 10.
  One successful use per hero per match until rounds exist. WTF allows repeat use.
  An interrupted cast leaves D available.
- The passive marks each living target hit by Q, W or E with at least one unit of charge.
  F and combo Q also mark their surviving dash hits; R and T mark their final dash hits.
  R also marks its ordinary uncharged dash.
  A completed dash starts a 0.6-second finisher lock on Zenitsu's ordinary clock;
  full E uses its flight duration and bursts after landing damage.
  It buffers the latest move, attack-move or cast order and replays it after resolving the marks.
  A failed dash or a stun/death during the lock cancels the bursts and clears the marks.
- Each remaining living target bursts for 3 × current agility as magical damage,
  with a one-second stun. Area protection can block the damage and stun. The base
  mark gives zero reserve back. Relic charge gains and strong dispel await their systems.
- The reserve meter includes the current Q, W, E, R, T or F charge. D's icon shows when spent and
  marks appear above affected health bars. The cast uses spell7, breath at attach_breath
  and Zenitsu.D. The finisher plays spell17 at 0.75× and either Zenitsu.D.Clear.
  Each burst uses the Dota particle at the victim and one Zenitsu.D.Mark sample.
