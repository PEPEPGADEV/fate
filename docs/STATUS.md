# Status

Snapshot of where the project stands. Rewritten in full by /handoff at the end of every
session; history is in git. Last update: 2026-11-08.

## Where we are

Step 6 started: Ikki Q is the first ported ability (docs/ABILITIES.md). Every player spawns
as Ikki. Step 5 (VFX) runs in the background by need: 166 of 352 effects fully supported;
the user accepted the afterimage look. The user has not yet played Ikki Q.

## Last session (2026-11-08)

- Committed the VFX work (1bf7a17): model renderers, afterimages, faded own materials.
- Ikki Q in Core (`IkkiQ`, tested): numbers from the addon KV (`HeroData`, `Kv1`), facing
  with Dota turn rate, knockback on the caster's clock, `DefenseModifier` with
  `Simulation.ResolveDefense` (nothing attacks into it yet), post-cast lock, cast events.
- View: `AbilityVisual` plays attack_2 and spawns ikki_slash from the cast events; the game
  scene got a `VfxPlayer`. Play Mode check on the host: a dummy in front took 162.5, was
  pushed 75, the clip and the slash showed. 80/80 tests pass.
- Decided: port by need from the first hero, not by coverage count (user agreed).
- Committed Ikki Q (2f26fdc). Headless two-player tests over a 5-tick delay: own strike's
  cast event shows once, hit/stun/push arrive from the server; a remote Q stuns and pushes
  the own unit. A cast in a connection's first round trip moved its tick per snapshot and
  replayed the clip: the view now treats a move inside `Ability.MinRecastTicks` as the same cast.

## Not committed

Two network tests for Ikki Q, cast event dedupe in UnitViews, `Ability.MinRecastTicks`.

## Open threads, in order

1. User plays Ikki Q with two players (Multiplayer Play Mode): facing, sector, stun,
   knockback, clip timing and the slash effect. Hold right mouse to move, Q to strike.
2. Next Ikki ability by the user's choice (W dash, E projectile...). The first attack with a
   LVL wires `Simulation.ResolveDefense` and the deflect.
3. Ikki's move speed is the prototype's 300 and the turn rate an assumed 0.6: check against
   Dota's Juggernaut values.
4. Order buffer during casts and locks (Lua AbilityOrderBuffer), when quick combos need it.
5. Sounds: no audio yet (Ikki.YH-Q and the rest).
6. VFX by need: Len and Strashilka models, classes the next abilities' effects use.
7. Before playing over the internet: snapshots on the unreliable channel, inputs sent with
   the last 3–4 frames; a 1–2 frame input buffer on the server if corrections show up.
8. If dashes aimed at moving targets miss: capped server-side lag compensation (~100 ms).
