# Ikki in the WC3 map vs this port

The WC3 map (H:\jo_fbt\war3map.j) is the original; the Dota addon is a copy shaped by Dota's
limits. Read from the full code (jass_full.ps1 copies, every line), not from descriptions.
Unit E02J (skins E030, E03F-E03H), model htyh2222 (same as ours), AGI 88, move speed 445.
All WC3 skill timers tick every 0.02 s; shared systems run from Time_Sys_0_02.

## Shared WC3 systems (what the parameters really do)

- Combat LVL is the unit's user data (0 = none). Flags: A000 projectile, A001 dashing,
  A002 physics, A00U defense zone, A009 immune to non-directed effects.
- Charge system (gg_trg_III setup 31537, Charge_System 31726): step per tick = Charge_V ×
  move speed (Charge_HK 0); Charge_Pg 1 = fixed angle; ends when the distance covered is at
  least Charge_Dis (checked before the step, so it overshoots by up to a step), when
  Charge_Time runs out, or (Charge_VJ 1) on stun, pause, death or hiding: a plain end
  (Charge_End 32056) without the skill's end trigger. Charge_Pgtwo 1 runs the end trigger
  at full distance.
- Dash hits (chargecharge 32288, Charge_Id 2): every tick after the step, all live enemy
  heroes within Charge_Jc of the dasher, any direction, whose LVL (user data + A00U + A00V)
  is below the dasher's; the first one ends the dash where it stands and runs the hit trigger.
- Dash clashes (same function): enemy combat objects within Charge_Jc + 75 with LVL > 0.
  Higher LVL ends the lower; equal ends both, except that an A00U defense zone wins ties.
- Defense zone (Testing_Pak 32716, Testing_System 32734, Detection_range 32787): a dummy
  with LVL and A00U; every tick for Testing_Time, enemy dashes and projectiles within
  Testing_Jc + 75 of it: LVL at most the zone's are destroyed (their plain end), higher
  destroy the zone.
- Stun (gg_trg_IIl, Contro_Pak 32947): keeps the longer duration; does not count down
  while the unit is paused.

## Q (A06I, Trig_YH_Q 91991-92213)

| Time | WC3 | This port |
|---|---|---|
| 0 | Paused, facing frozen at cast (SetUnitFacing to itself), attack 2 (index 4) at 1.25 | Cast 0.36 s, attack_2 at 1.25; the unit keeps turning toward its last move goal during the cast |
| 0.36 | Strike: circle r 325 around a point 95 ahead; heroes with LVL ≤ 2; AGI × 10 magic; stun 1.5 s; push 8 × 15 = 120 over 0.16 s along the facing; a target's dash ends | Sector 230° r 260 around Ikki; AGI × 2.5; stun 1.25 s; push 75 over 0.16 s; ignores LVL |
| 0.36 | Slash dummy 95 ahead = defense zone LVL 2 for 0.4 s, r 400: destroys enemy dashes and projectiles of LVL ≤ 2 | Frontal 230° LVL 1 deflect defense on Ikki for 0.2 s: turns attacks 90° aside on contact |
| 0.36 | Camera shake for the caster (10.5 for 0.3 s); sound YH-Q | Not ported |
| 0.50 | Unpaused, rate 1: attack 2 plays on until an order (pause 0.14 s after the strike) | Lock 0.1 s; clip cut at 0.46 s, blends to stand/walk |
| any | Stun, pause, death or hiding: unpause, no strike | Same (stun cancels, cooldown runs) |

Combat Boost (buff B00A): strike 0.24, unpause 0.36, rate 1.5.

## W (A06J, Trig_YH_W 92214-92531, Trig_YH_W_Duang 92533-92715)

| Time | WC3 | This port |
|---|---|---|
| 0 | Paused, pathing off; spell ready (index 6) at 1.5; stance effect kaizokusfx for 1.5 s | Cast 0.35 s, spell_ready at 1; frontal 180° LVL 1 deflect defense on Ikki |
| 0.02-0.40 | Catch: any enemy dashing unit or projectile with LVL ≤ 2 within 400 of a point 100 ahead (no arc, reaches 300 behind). A dasher is stunned 1 s and pushed 8 × 20 = 160 away; a projectile turns 30-60° aside (random, one way) and flies on. An afterimage (spell three, rate 3, frozen after 0.1 s, fades from 0.3 s) faces the attacker. The dash starts next tick | Parry only when the attack reaches Ikki inside the arc; the attacking dash turns 90° aside; Ikki turns back along it and dashes at LVL + 1 |
| 0.40 | Dash LVL 2 along Ikki's facing (not turned to the attacker): 0.2 × 445 = 89 per tick, until ≥ 1000 covered (about 1068 in 0.24 s); spell two (index 8) at 2, frozen after 0.2 s; dash effect and hand trails | 650 at 2551.5 (0.25 s), spell_two at 1.5, frozen after 0.2 s |
| dash | Hit: first enemy within 200 of Ikki, any side, LVL below 2; stops where Ikki is. Clash range 275 | Side 150 / ahead 90 (+ hull), front only, stops at the contact point; clash radius 145 |
| end (hit or full distance) | Strike: circle r 325 around a point 125 ahead, heroes LVL ≤ 2, AGI × 18 magic, stun 1.5 s, push 120 over 0.16 s; slash dummy = defense zone LVL 2 for 0.4 s, r 400; camera shake; rate 1.5; unpaused after 0.12 s | Hit: AGI × 3.5, stun 1 s, push 75 on the first target, then sector 230° r 180 for the rest. Full distance without a hit: no strike, only the slash effect. No defense after. Lock 0.16 s |
| any | Stun, pause, death, hiding: plain end, no strike, unpause | Same |

The exclusive item I001 (group lIIIlI) moves the catch to Ikki's own position and raises the
catch limit and the dash to LVL 3. The "Got you" line is a voice option (flag 399A).

## E (A06K, Trig_YH_E 92798-92937; E2 A06L, Trig_YH_E2 93001-93352)

| Time | WC3 | This port |
|---|---|---|
| E, 0 | Instant. Ikki turns to the target point; invisibility (Binv) through a dummy; a ghost copy of Ikki (alpha 135, animation 5) runs the line as a charge (1400 in 0.8 s, LVL 0) with a trail; E is swapped for E2 | Instant, turns at once (from WC3); invisible 1 s; a marker 600 at 1200, then 0.5 s at 150; E's slot casts E2 while it flies |
| E, end | E2 stays 0.5 s after the ghost stops, then E returns; the ghost fades | E2 only while the marker flies |
| E2, 0 | Ikki keeps his facing, lands 175 behind the ghost; paused; invisibility off; spell index 9 at 1.5; afterimage (rate 3, frozen at 0.1, fades from 0.3); defense zone LVL for 0.40 s r 250 | Lands on the marker facing its flight (Dota); spell_four at 1.5; frontal 180° LVL 1 defense for the cast |
| E2, 0.28 | Strike: r 325 around 85 ahead, AGI × 22, stun 2 s, push 120 over 0.12 s; camera noise 8.5 for 0.4 s; slash GarenSlash04 | Strike at 0.28 (from WC3; Dota 0.32): r 240 around 85 ahead (WC3 point, Dota radius), AGI × 5, stun 2 s, no push; shake 8.5 for 0.4 s |
| E2, 0.40 | Unpaused; animation rate stays 1.5 | Lock 0.12 s (from WC3; Dota 0.2); clip plays on at 1.5 |

Combat Boost: E2 rate 1.75, strike 0.18, unpause 0.30.

## F (A06R, Trig_YH_F 94930-95259; blink Trig_YH_F_Duang 95260-95330)

| Time | WC3 | This port |
|---|---|---|
| 0 | Paused, facing frozen; animation index 11 at 1; buff B00A from a dummy (A06U bloodlust) | Stance 1.5 s, spell_channel at 1 |
| 1.5 | Unpaused; effects at Ikki; camera noise 30 for 0.7 s; terrain ripple; hand trails; move speed 950 | Boost 30 s (Dota): AGI +30, speed 650, LVL +1; camera noise 30 for 0.7 s |
| buff | Every 0.2 s while moving: an afterimage (alpha 130, frozen after 0.1 s, fades out) | Not drawn (the user's particles) |
| buff | Attack order: blink 600 toward the point (shorter: onto it), facing it; 8 s cooldown; Q resets it | Attack-move blink 500 (Dota), 8 s, a Q hit resets it |
| buff | W dash end: rate 2, pause 0.06 (Kurogane_Hold_1) | Same |
| end | Paused 0.5 s, animation index 2, cripple (A06Z) | No penalty (Dota) |

## Open questions

- Q's equality check (time == 0.36 after 18 float additions of 0.02): assumed to fire, as
  the map works.
- The projectile deflect (keys EC15, 4A94 = 2, 078F) is read from W's side only; the
  projectile system's handling of it was not read.
- The attack's own end after a catch (W catch stuns and pushes a dasher; does its dash end?)
  depends on the stun ending the charge (Charge_VJ of that skill).
