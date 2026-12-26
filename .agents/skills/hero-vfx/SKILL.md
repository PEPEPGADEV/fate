---
name: hero-vfx
description: >-
  Workflow for designing, creating, or reworking hero and master skill VFX in
  fbt_unity. Covers choosing authored VFX pipelines (VfxPlayer .mdx/.vpcf,
  SkillFxLayer + BladePathSet, Unity particles/prefabs, or custom shaders and
  textured 3D meshes — never procedural melee slash engines), build/perf/lifecycle
  rules, vertical-slice sign-off on 1 skill first, and visual verification.
---

# Hero & Master Skill VFX Workflow

Use this skill when creating, rebuilding, or upgrading combat VFX for a hero or master (strict 1-to-1 WC3 ports also follow `.agents/skills/wc3-port-audit/SKILL.md`). Before writing code, also read `.agents/rules/view.md` (`ViewClock`, FoW gating, `HideFlags.HideAndDontSave` disposal, `UnitViews.IUnitLoadoutView`), `.agents/rules/vfx.md` (`VfxPlayer`, URP pass order, warmup), and `.agents/rules/local-visual.md` (`VisualAuditArena` capture recipes).

## 1. Choose the Right Tool (Equal Authored Options)
Pick whichever authored VFX pipeline gives the cleanest, most authentic result for the hero (and combine cleanly when needed — never forcing one tool onto every hero):

1. **Authored 3D / Particle Assets (`VfxPlayer` — WC3 `.mdx` / Dota `.vpcf`):**
   - Equal first-class choice for WC3/Dota ports, or when an asset from `docs/VFX_CATALOG.md` / `docs/vfx_catalog` or local packs (`$env:FBT_WC3_PACKS`, `$env:FBT_WC3_MAP`, `$env:FBT_DOTA_ADDON` in `AGENTS.local.md`) matches the hero's shape and motion cleanly.
   - Preview local `.mdx` candidates visually first with `wc3_preview.py` (see `AGENTS.local.md`), import only chosen candidates via `Wc3MdxImporter.RunImport` (never bulk-import), and stay within a cohesive style/pack.
   - Adapt palette/timing without duplicating `.mdx` files via `VfxPlayer.Effect.SetHueShift` (preserves HDR core), `VfxPlayer.Effect.SetTint` (supports HDR `> 1.0`), and `VfxPlayer.Effect.SetSequence`. For scale: use `VfxPlayer.Effect.Scale` for WC3 SetUnitScale parity, and `VfxPlayer.Effect.SetUniformScale` only when uniformly resizing custom non-WC3 `.mdx` effects (scales meshes and PRE2 HEAD quads together).
   - If an imported trial `.mdx` is rejected, delete its unused `.mdx.bytes` — and remove textures only after confirming via `Assets/Art/VfxWc3/wc3_coverage.txt` / re-audit that no other `.mdx` references them.
2. **Shared `SkillFxLayer` + `BladePathSet` (Painted Brushwork Slashes, Trails & Impacts):**
   - Equal first-class choice for custom melee slashes, thrusts, dashes, and stylized brushwork impacts: reuse `SkillFxLayer` (`SkillRibbon.shader`, `SkillSprite.shader`, `SkillFire.shader`, as in `ValencinaFx` and `RyougiShikiFx`) with weapon sweeps baked from `.fbx` clips via `BladePathSet` and studio painted brushwork/noise/sprite textures already in `Assets/Fbt/View/Resources/Vfx` (`Assets/Fbt/View/Resources/Vfx/Valencina`, `Assets/Fbt/View/Resources/Vfx/LeiHeng`, `Assets/Fbt/View/Resources/Vfx/Kira`). Already obeys `Unit.TimeScale` and allocates 0 GC at runtime.
3. **Unity Particle Systems / Prefabs (`ParticleSystem`, URP VFX materials/meshes):**
   - Equal first-class choice for native emitter, shape, trail, flipbook, zone, or ambient control. Always use authored project textures/flipbooks (never default soft-circle blobs), set `playOnAwake = false` with bounded `maxParticles`, pool instances instead of per-hit instantiate/destroy, and avoid expensive physics collisions.
4. **Custom Shaders & Textured 3D Mesh VFX:**
   - Use for camera/depth post-processing (`MysticEyes.shader`), victim material/sever shifts (`ChromaticSever.shader`), `MapNavGrid`-draped ground zones (`BaseZoneGround.shader` with `Offset -2, -2`), and bespoke textured 3D mesh/ribbon geometry where `SkillFxLayer`/`.mdx`/`ParticleSystem` don't fit (e.g. tendrils in `DarkSakuraDevourView`, monumental sky rifts/cleaves in `RyougiBoundarySlashFx`, zippers, lightning — always textured with authored brushwork/noise maps, never bare math gradients).

**Hard ban & file hygiene:** NEVER build a new procedural C# slash/ribbon engine for standard melee swings, slashes, or thrusts (reuse `SkillFxLayer` + `BladePathSet`, `.mdx`/`.vpcf`, or `ParticleSystem`), NEVER emit flat untextured `atan2`/`smoothstep` rings, cones, or donuts, and NEVER synthesize painterly slash/dust PNGs in Python. Split multi-skill hero VFX into small cohesive files by skill/role (like `ValencinaFx`) rather than 2000-line monoliths.

## 2. Readability, HDR & Combat Grounding
- **Keep each beat clean & cohesive:** 1 bold primary silhouette + focused impact flash + light micro-detail. Keep ONE unified palette across all beats of a skill; avoid stacking mismatched effects, bloom soup, or unmotivated lingering haze (fast strikes/slashes clear by `~+0.45 s`; persistent zones, buffs/auras, telegraphs, and heavy finishers with authored decay end cleanly after their duration with zero orphaned trails/emitters).
- **Day vs night contrast & HDR:** pure additive washes out on sunlit Fuyuki tile — give daytime strikes a premultiplied/dark-ink body or contrast backing (like `SkillFxLayer` premultiplied `_Cover`), and keep HDR peaks calibrated so URP Bloom + ACES tonemapping don't blow night hits into white/yellow mush.
- **Match weapon reach & motion:** anchor short knife thrusts to the hand/blade (not wide greatsword arcs behind the target), conform ground decals to `MapNavGrid`, and immediately reject any `.mdx`/`.vpcf` with black vertical bars, broken alpha cutouts, or dark blotches day or night.

## 3. Build Safety, Performance & Combat Lifecycle (All Pipelines)
- **Standalone shaders & PSO warmup**: place custom VFX shaders under `Assets/Fbt/View/Resources/Vfx` (or `Assets/Fbt/View/Resources`) loaded via `ViewRuntimeUtils.ResolveShader`, register `.mdx`/`.vpcf` paths in `HeroVisual.Effects`, and warm shared/cached materials in `UnitViews.Precache.cs` (`SkillFxLayer.PrewarmMaterials` / `VfxPlayer.EnqueueMaterialWarmup`; details in `.agents/rules/vfx.md`).
- **4v4 performance budget**: 0 runtime GC allocations in combat (pool meshes, `MaterialPropertyBlock`s, and `ParticleSystem` rigs; never allocate per hit). Keep dynamic URP `Light`s shadowless, pooled, and sparse (never per-particle; `VfxLightPlayer` caps total lights at 24).
- **Combat lifecycle checklist**:
  - *Clock / slow-mo / pause:* `VfxPlayer.Effect.BindClock`, unit `dt` (`SkillFxLayer`), or unit-clock `simulationSpeed` / `ps.Simulate` (`ParticleSystem`).
  - *Fog of War:* gate enemy loops, auras, zones, ribbons, `ParticleSystem` renderers/emission, and `Light`s strictly on FoW visibility.
  - *Teleports & sudden turns:* call `VfxPlayer.Effect.BreakRibbons` / `SkillFxLayer.Detach` so trails never streak across the map.
  - *Death / interrupt / round reset / reload:* stop channels/loops immediately, clear pooled rigs cleanly on round reset, and wire `HideFlags.HideAndDontSave` disposal per `.agents/rules/view.md`.

## 4. Vertical-Slice Workflow (1 Skill First, Single Persistent Context)
1. **Scope & align:** align with the user on style/palette and candidate previews **before creating or rebuilding a full hero/master kit from scratch** (or when aesthetic direction is genuinely open); for targeted single-skill VFX or clear canon, jump straight into the 1-skill vertical slice.
2. **Build & iterate 1 signature skill first:** iterate rapidly inside one focused context (small tweak → compile → render → inspect via `.agents/rules/local-visual.md`). **Stagnation breaker:** if 2–3 tuning passes on the same asset or shader still look muddy, flat, or noisy, stop tweaking constants and switch asset or pipeline (or check with the user) instead of burning context.
3. **Self-check & handoff:** inspect closeup day + night strips and gameplay-distance HD peak on `VisualAuditArena` (`.agents/rules/local-visual.md`), confirm clean fade-out and lifecycle hygiene, then hand off that 1 skill to the user for Play Mode feel check before scaling to the remaining skills.
