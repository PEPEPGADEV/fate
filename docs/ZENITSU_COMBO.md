<!-- Created by ChatGPT/Codex. -->
# Zenitsu combo — current Dota port

Sources: zenitsu_g.lua, zenitsu_g_q.lua, zenitsu_dash_common.lua, zenitsu_d.lua and
zenitsu_abilities.kv in H:/mcp/fate_balance_tendency. The user chose Dota effects and
excluded Warcraft staging. No replacement particle art or texture aliases.

## Mechanics and controls

G is appended at ability index 9; its hidden Q is index 10. Existing indexes stay
unchanged. The prototype exposes G directly until relic/item unlocks exist.

- Charge: three seconds, cooldown starts immediately at 400 seconds. D reserve is
  neither spent nor gained by charging G. Ordinary orders cannot release/cancel it.
  The charge window takes damage but rejects stun, knockback, E drag and R lift.
- Pulses start with the charge, every 0.25 seconds within 256: magical damage
  0.5 × agility and 0.3-second stun. Area-protected targets are skipped.
- Overcharge: magical damage 0.25 × agility within 400, stun 2 seconds, push 350
  over 0.25 seconds. Full enemy protection starts here. Spell8 lasts 1.5 seconds;
  a blink hides/transfers Zenitsu to the map centre, followed by a 0.3-second pause
  and a three-second camera transition.
- Flight: 30 seconds above the arena, hidden model and health bar, only Q exposed.
  The camera stays above the map and frames its bounds using Unity's FOV/aspect.
  Q chooses a line through the ground cursor; the wheel rotates it by five degrees.
  The angle travels in the input packet and survives buffers, snapshots and replay.
- Q spends three seconds once, holds spell8_reserve for 0.25 seconds at 1.2×,
  blinks for 0.3 seconds, then crosses the clipped line in 0.75 seconds. LVL3,
  radius 250, magical damage 6 × agility, stun 2 seconds, D marks. Equal/higher
  LVL dashes may clash; lower LVL cannot stop it. Blocks/parries use shared dash rules.
  A completed dash retains its endpoint for 0.1 seconds before returning above centre.
- At three charge or less Q still runs once, with enough retained flight lifetime
  to finish. It ends the combo at the dash endpoint instead of returning above centre.
  Natural expiry lowers the hidden hero during the last second and restores G/Q,
  camera and ordinary input. Death clears every stage and pending dash.
- From overcharge through flight, every 0.1 seconds three or four lightning strikes
  land around the arena centre, at 25–100% of its radius: radius 172, magical damage
  5 × agility, stun 0.7 seconds. Their random stream and latest positions are serialized.
- D's successful burst adds its configured charge bonus to flight, capped at 30;
  after the final dash it falls back to reserve. Base D's bonus is zero. Relic/support
  upgrades, Len substitution and round-end systems do not exist in this prototype.

## Assets and explicit limits

The six roots (charge, seal, release, blink, arena lightning, enlarged dash trail)
have 63 active effects. All supported function fields are read; all active texture
paths resolve, including implicit renderer defaults. Original stock glyph textures
are also imported for disabled blink variants. Original music has both samples;
Q's 2D cue has all three. Music is local and stops on combo end/control transfer.
Each arena strike plays the original Harpy particle cue at its world position.

Legacy distance/percentage CP operators reuse their transform implementations with
CP1 as the end default, as in compiled Dota data. PositionLock keeps its authored
CP; legacy local velocity noise uses CP0 orientation. Explicit transforms take precedence.
The current velocity-noise schema confirms the new transform input replaced the old
local-space field: https://s2v.app/SchemaExplorer/dota2/particles/C_INIT_InitialVelocityNoise.

shortcut: arena clipping/strikes use the prototype Ground's measured 3000-unit square
and its inscribed circle. Replace this constant with map/round-zone data when those
systems exist. Fog is absent; ordinary invisibility remains unchanged.

shortcut: shared deferred particle lights and control-point lighting remain
unsupported. Their original data is retained. General
particle RenderSound remains unsupported; this combo plays its needed cue explicitly.
The Harpy cue keeps its original samples without the source event's small pitch jitter.

<!-- Created by ChatGPT/Codex. -->
Model/hitbox placement and bone locking now use original imported hitboxes and the
hero's evaluated skeleton, including while its renderers are hidden. Mesh placement
uses original skin weights; all 24 active model-placement/locking functions have no
unread fields. Real-model tests cover deformation, normals and animated attachment.
The complete suite passes 437 EditMode tests after this addition.

## Verification

413 EditMode tests passed, including staged snapshots, lossy/delayed input, rotated
routes, death in every stage, low-charge termination and E/R anchor interactions.
Original ability clips move the visible skinned bones. A separate stopped-editor
check verified Q-only flight, restoration of all eight slots and full arena camera
framing. Blink, lightning and the enlarged trail end cleanly after Stop.
No Play/Host run was attempted in this task; visual/audio feel remains for
the user to check. Scene and Shader Graph were not saved.
