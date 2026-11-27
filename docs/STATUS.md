# Status

Snapshot of the project; history is in git. Last update: 2026-11-27.

## Where we are

Step 6: Ikki Q/W/E/F, R book, D, T and F-F work. Zenitsu has Q/W/E/R/D/F/T and G combo.
The lobby selects the hero; `SettingsMenu` (Esc) configures controls, camera, HUD, audio
and video; F10 controls solo training (enemy spawn, hero restore, WTF, slow motion).
Ikki's base F/book particles are the user's. Other current skills use Dota assets/audio.

## Last session (2026-11-27)

- Compacted full-state snapshots with bitmasks and `SimEvent` ring buffer (6 idle heroes
  fit in 1 Tugboat MTU chunk) and hardened prediction/reconciliation queues.
- Optimized CPU particle runtime (`Fbt.Vfx`, `VfxPlayer`) with parallel stepping/filling,
  pooling, frustum culling, static property-block caching and commutative draw batching.
- Added `GameSettings` and the 4-tab MOBA `SettingsMenu` modal (Controls, Camera & Game,
  Audio, Video) with conflict-swapping keybinds and runtime URP camera/display controls.
- Overhauled the MOBA HUD (Phases 1–2): `ClientOrderQueue` sub-tick input buffering,
  `LateUpdate` world overlay projection, crisp non-mipmapped/NPOT HUD textures, polymorphic
  hero-agnostic `Ability` HUD contracts, `HeroPanel` bottom deck with 6-stat grid, circular
  buff/debuff bar, G combo banner, damage-trail HP/threshold resource bars, and LVL tooltips.
  All 467 EditMode tests pass.

## Not committed

Clean working tree.

## Open threads, in order

1. User checks the new MOBA HUD in Play Mode, then proceed to HUD Phases 3–4 (expanded world overhead bars, floating combat text, duel top bar).
2. User checks Zenitsu G/T/R/F/E and Ikki audio/F-F/T/D/book in Play Mode.
3. Two-player selection and moving targets with 100–150 ms latency and 5–10% loss.
4. Connect the user's F/book particles when ready; ask about Ikki combo effects.
5. First attacking projectile with hits, defenses, clashes and book W reflection.
6. Map/round-zone data, rounds, masters, relic gating/bonuses and general order buffering.
