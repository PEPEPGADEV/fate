---
trigger: model_decision
description: Practical visual, animation, pose, and VFX PNG verification protocol. Apply whenever creating, modifying, or auditing hero animations, poses, models, VFX, shaders, or visual presentation in Unity.
---
# Visual, Animation & VFX Verification Protocol

Workspace rule for offscreen visual verification. Visually verify visual, animation, pose, and VFX changes via `read_file` on real rendered PNGs before handing off — running **only the checks that match what you changed** (do not build giant all-in-one harnesses or run clip/compass/slow-mo passes on routine VFX tweaks). For VFX tool choice, readability, HDR, and lifecycle rules, see `.agents/skills/hero-vfx/SKILL.md`.

## 1. Use `VisualAuditArena` (Clean, Zero-Mutation Pad)
- Use `Fbt.Tools.VisualAuditArena` (`Assets/Fbt/Tools/Editor/VisualAuditArena.cs`) inside `using (var arena = VisualAuditArena.Create(...))` so renders never clip into `Fuyuki.unity` buildings or mutate the scene.
- Surfaces: `VisualArenaSurface.SplitAsphaltAndTile` (dark asphalt + sunlit tile), `VisualArenaSurface.DarkAsphalt`, `VisualArenaSurface.LightConcrete`, plus `arena.AddTestBlock(...)` for wall/rooftop geometry.
  - On `VisualArenaSurface.SplitAsphaltAndTile`, avoid parking the hero directly on the bright vertical seam if it splits the silhouette.
- `nightShare: 1f` automatically dims scene directional lights and trilight ambient to real Fuyuki night levels (and restores them on `VisualAuditArena.Dispose`) — no custom lighting wrapper needed.
- Render on actual `Fuyuki.unity` geometry ONLY when checking map-specific placement (buildings, Mansion rooms, bridge, capture zones).

## 2. Scoped Capture Recipes (Pick Only What Applies)
- **Fast VFX iteration loop (cheap, fast feedback):**
  - Capture 1–2 **close-combat `2×2` strips** (`VisualAuditArena.FrameFuyukiCam` at `zoom: 0.45f..0.52f`, `640×420` per cell, **max 4 cells per PNG** — split 6–8 beat skills across two `2×2` strips; **never** pack 8–24 distant `zoom: 1f` cells into one PNG where actors shrink to 25 px) with the real animated hero + enemy dummy. Hero + VFX should fill ~45–60% of each cell so silhouette, weapon anchoring, alpha edges, and dark-halo/black-bar glitches are unmistakable.
  - **Optimize for live motion, not stuffed stills:** do NOT pile extra layers onto a frozen peak frame just to make a still look "rich" — verify palette cohesion across every beat, non-clashing consecutive hits, and clean fade-out (confirm `HasActiveVfx == false` after decay when using `VfxPlayer`, and zero orphaned ribbons/emitters).
- **Final VFX sign-off (once per finished skill before handoff):**
  - Add 1 night closeup strip (`nightShare: 1f`) and 1 standalone **gameplay-distance HD peak** (`VisualAuditArena.FrameFuyukiCam` at `zoom: 0.85f..1.0f`, `VisualAuditArena.DefaultRealHdWidth`×`VisualAuditArena.DefaultRealHdHeight`, `960×540`) to confirm real 14–16.6 m readability and Bloom. Build a `2×1` A/B comparison (`VisualAuditArena.CaptureComparisonPng`) only when explicitly comparing/porting against a reference or requested by the user. Inspect the PNGs via `read_file` and hand off to the user for Play Mode feel check.
- **Animation / pose work ONLY:**
  - Use `VisualAuditArena.CaptureAllClipsIndex` (6 frames per clip, fresh instance per frame, `includeSideView: true`) before choosing clips/timings, and verify finalist poses in horizontal side view (`VisualAuditArena.FrameSideView`).
- **Directional beams / slow-mo / multi-surface abilities ONLY:**
  - Check N/E/S/W compass angles (`yawDeg`) for directional beams/slashes, `0.25x` slow-mo (`Unit.TimeScale = 0.25f`) for time-scaled motion/afterimages, and separate ground/wall/roof branches when an ability has them.
- **EditMode VFX stepping sanity:**
  - `VfxPlayer` (`.mdx` / `.vpcf`): call `arena.EnsureVfxPlayer()` + `arena.StepVfxPlayer()` and confirm `arena.HasActiveVfx == true` visibly renders (`VisualAuditArena.HasActiveVfx` tracks `VfxPlayer` only).
  - Unity `ParticleSystem` / `SkillFxLayer`: in EditMode captures, Unity `ParticleSystem`s do not auto-tick — step explicitly with `ps.Simulate(dt, true, false)` (and `SkillFxLayer.Step`).
- **Audit-harness hygiene:**
  - Prefer short `execute_code` scripts or a compact reusable previewer for an active hero; remove temporary one-off audit helpers after the hero/rework is signed off instead of accumulating huge reflection harnesses in `Assets/Fbt/Tools/Editor` (never delete existing reusable tools unless asked).

## 3. Honest Reporting
- Match the source/reference cleanly without inventing unrelated clutter.
- Zero compile errors and passing EditMode tests prove C# logic only — never visual quality. State plainly anything unverified or imperfect before handing off.
