# Roadmap

Mark a step done with the date when it lands.

The user allowed (2026-11-08) the agent to make design decisions and edit this
roadmap without asking first. Ask only when genuinely unsure, or when a choice is
hard to undo. Step 5 (VFX design) still needs the user's agreement first.
Record every non-obvious choice in `DECISIONS.md`.

1. [x] Skeleton: asmdef layers (`Fbt.Core`, `Fbt.Net`, `Fbt.View`, `Fbt.Tools`, tests),
   first EditMode test, MCP connection verified. Done 2026-11-08.
2. [x] Simulation without graphics: unit, movement, one ability with cast time,
   damage, one modifier. Tests only. Done 2026-11-08 (unit time scale included).
3. [ ] Network: FishNet host + client, movement and dashes with client prediction.
   Riskiest part — prove it before investing in visuals.
4. [ ] View: Dota models via Source2Viewer → glTF, animations.
5. [ ] VFX core + `.vpcf` loader.
6. [ ] First ported hero from the Dota addon (e.g. Zenitsu), then masters, rounds, shop.
7. [ ] WC3 MDX loader (classic SD models only; Reforged PopcornFX is out of scope).

## Reference numbers (Dota addon, measured 2026-11-08)

- Lua ~20k lines (abilities 9.6k, libraries 6.9k), KV 2.5k, Panorama 4.5k.
- 3 heroes (ikki, nanaya, zenitsu) + masters.
- 653 particles using 189 operator classes; ~60 classes cover most uses,
  the rest appear 1–20 times. Implement the common ones, hand-rebuild the tail.
- 140 custom models, 285 material/texture refs in particles.
