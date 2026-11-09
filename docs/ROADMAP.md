# Roadmap

Mark a step done with the date when it lands. Current step and open threads:
docs/STATUS.md.

1. [x] Skeleton: asmdef layers (`Fbt.Core`, `Fbt.Net`, `Fbt.View`, `Fbt.Tools`, tests),
   first EditMode test, MCP connection verified. Done 2026-11-08.
2. [x] Simulation without graphics: unit, movement, one ability with cast time,
   damage, one modifier. Tests only. Done 2026-11-08 (unit time scale included).
3. [x] Network: FishNet host + client, movement and dashes with client prediction.
   Riskiest part — prove it before investing in visuals. Done 2026-11-08 (60 Hz,
   checked by the user in Multiplayer Play Mode with simulated latency). 2026-11-09:
   others drawn wholly on the interpolated timeline, lag compensation, unreliable channel
   with resent inputs and chunked 30 Hz snapshots; the user has not checked these yet.
4. [ ] View: the addon's custom FBX hero models with clips from their .vmdl, animations.
   2026-11-08: four heroes imported, Ikki drawn for all units, team rings, follow
   camera. 2026-11-09: UI Toolkit MOBA HUD with live HP, Q/W/E cooldowns and training menu.
   Remains: model per hero; user checks the HUD in multiplayer.
5. [ ] VFX core + .vpcf loader. 2026-11-08: importer, CPU core with ~25 classes, sprite
   renderer; first hero effect draws. Simulation and the spritecard renderers (sprites,
   trails, ropes) then re-ported from VRF in full and checked by the user. Parent
   particles, model renderers and afterimages done (177/352 effects with Ikki E's classes). Further classes only
   by need: the ones the effects of the ability being ported use (DECISIONS.md).
6. [ ] First ported hero from the Dota addon (Ikki), then masters, rounds, shop.
   2026-11-08: hero data from the addon KV, Ikki Q. VFX classes are ported by need now.
   2026-11-09: Ikki W, E, F (Combat Boost, no F-F). Left for Ikki: D, R (book), T, combo.
7. [ ] WC3 MDX loader (classic SD models only; Reforged PopcornFX is out of scope).

## Reference numbers (Dota addon, measured 2026-11-08)

- Lua ~20k lines (abilities 9.6k, libraries 6.9k), KV 2.5k, Panorama 4.5k.
- 3 heroes (ikki, nanaya, zenitsu) + masters.
- 653 particles using 189 operator classes; ~60 classes cover most uses,
  the rest appear 1–20 times. Implement the common ones, hand-rebuild the tail.
- 140 custom models, 285 material/texture refs in particles.
