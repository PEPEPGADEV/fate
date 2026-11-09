# Status

Snapshot of the project; history is in git. Last update: 2026-11-09.

## Where we are

Step 6: Ikki Q/W/E and E's recast work; every player spawns as Ikki. The scene has a
UI Toolkit MOBA HUD. E's projectile effect matches the Dota particle editor in pose and
sword trail. Its ghost keeps a glassy stand-in for Dota's smoke material, by the user's call.
Visual acceptance of Q/W/E in a two-player game is still pending.

## Last session (2026-11-09)

- C_OP_SetControlPointsToModelParticles now places attachment points in the step, as Source
  does. E's sword trail no longer pre-simulates at the spawn point, which had made it drop
  to the ground and jump back. A test covers it.
- `UnityParticleModel.TryAttachment` poses a hidden copy, drawn with `forceRenderingOff`
  because `Bodygroups` re-enables renderers.
- The rope width was checked against the data and the editor video and was found correct.
  Dota's wide smoke streaks are the ghost's legs drawn with its override material.
- Two editor crashes: the FishNet host was started from execute_code while the editor was
  paused, and the next Play Mode entry crashed natively. The trap is in CLAUDE.md.
- New user rule: ask before porting an ability's Dota effects (they may make them in Unity).

## Not committed

Everything since 1795bd8: W, dash, E, projectiles, invisibility, VFX classes, attachments,
HUD, docs. No commit was requested.

## Open threads, in order

1. User checks E in game, at slow speed: the trail starts on the sword; nothing at the spawn point.
2. Two-player check: HUD belongs to the local hero, W clash/recovery, E invisibility.
3. Ikki F, then R/D/T. Ask about each ability's VFX (port or the user makes it in Unity).
   The first hitting projectile brings hits, defenses and clashes.
4. Confirm base movement speed and turn rate against the source; add order buffering if needed.
5. Sounds, hero-specific models, rounds, masters and shop; no mana/inventory/minimap yet.
6. Importer: honour vtex NumMipLevels (star_flare_symmetric has none in Dota), when
   effects are ported again.
7. Before internet play: unreliable snapshots, redundant inputs and possibly an input buffer.
8. Add bounded server-side lag compensation if aimed dashes miss moving targets.
