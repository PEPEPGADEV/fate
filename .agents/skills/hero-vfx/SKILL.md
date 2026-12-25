---
name: hero-vfx
description: >-
  Mandatory workflow for designing, creating, or reworking hero and master
  skill VFX in fbt_unity. Enforces the asset-first pipeline hierarchy
  (WC3 .mdx / Dota .vpcf / SkillFxLayer + BladePathSet over procedural slash
  shaders), vertical-slice sign-off on 1 skill first, real Fuyuki camera
  (16.6 m, FOV 60, HDR + Bloom) verification, A/B comparison against a
  reference hero, and an independent critic subagent pass.
---

# Hero & Master Skill VFX Workflow

Use this skill whenever creating, rebuilding, or upgrading combat VFX for a hero or master (except strict 1-to-1 WC3 ports, which also follow `.agents/skills/wc3-port-audit/SKILL.md`).

## 1. Hard Pipeline Hierarchy (Asset-First, Never Procedural Slashes From Scratch)
Choose the highest tier that fits the effect — never jump straight into hand-coding procedural shapes:

1. **Tier 1 — Authored 3D / Particle Assets (`VfxPlayer`):**
   - Existing WC3 `.mdx` or Dota `.vpcf` assets from `docs/VFX_CATALOG.md`, `docs/vfx_catalog`, and local source archives (`$env:FBT_WC3_MAP`, `$env:FBT_DOTA_ADDON`).
   - Always inspect real contact sheets / rendered candidates before writing any C# code.
2. **Tier 2 — Custom Combat Strikes & Blade Trails (`SkillFxLayer` + `BladePathSet`):**
   - For original/custom melee slashes, thrusts, dashes, and impacts, reuse `SkillFxLayer` (`SkillRibbon.shader`, `SkillSprite.shader`, `SkillFire.shader`, as in `ValencinaFx`) with weapon sweeps baked from the hero's real `.fbx` clips via `BladePathSet` and studio-painted brushwork/noise/sprite textures (such as `Assets/Fbt/View/Resources/Vfx/Valencina`), tinted via calibrated 5-stop linear `SkillFxLayer.Ramp`.
   - **NEVER** create a new 1000+ line procedural slash engine or multi-mode `atan2`/`smoothstep` slash shader for midair arcs, cones, rings, or bursts, and **NEVER** synthesize painterly slash/dust PNGs in Python.
3. **Tier 3 — Procedural Shaders ONLY Where Math Shines:**
   - Full-screen / camera post-processing & perceptual shifts (like `MysticEyes.shader` — depth-projected triplanar lines, peripheral warp, vignette, chromatic flash, audio distortion), victim material/lighting shifts, and `MapNavGrid`-draped ground zones (`BaseZoneGround.shader` with `Offset -2, -2` so curbs/sidewalks never tear).
   - Combine Tier 1/2 combat silhouettes with Tier 3 world/camera/victim punctuation for signature hero atmosphere.

## 2. Layer Budget & Combat Grounding
- **Max 3 roles per attack beat:** (1) one bold primary silhouette readable from 16.6 m, (2) one focused impact/accent flash, (3) sparse micro-detail (sparks/embers/dust). Never stack duplicate rings, double crowns, or 10+ lingering plumes in one spot.
- **Match actual animation motion & weapon reach:** a short knife thrust gets a forward pierce/flash aligned to the hand, never a wide 170° sickle behind the target; ground decals must conform to `MapNavGrid` heights and curbs.
- **Avoid placeholder geometry as a style reference:** simple mechanic telegraphs or temporary line markers are not visual benchmarks for combat polish.

## 3. Vertical-Slice Protocol (1 Skill First — Never Rewrite a Whole Kit Blind)
1. **Step 0 — Pre-code gate:** show the user candidate asset previews (`.mdx`/`.vpcf` contact sheet or `SkillFxLayer` texture set), state the chosen Tier (1 / 2 / 3), and name the in-game visual benchmark (e.g. `ValencinaFx` Q1, WC3 `VfxPlayer` heroes, or `MysticEyes.shader` atmosphere). Ask before starting if creating or rebuilding a hero's kit.
2. **Step 1 — Build ONLY 1 signature skill first** (e.g. R or one melee/dash combo).
3. **Step 2 — Verify on real game framing + independent critic** (Sections 4–5).
4. **Step 3 — Hand off that 1 skill for Play Mode feel check.** Scale the approved visual language to the remaining skills only after the user confirms it looks and feels right.

## 4. Real-Game Camera, Motion Strip & A/B Benchmark (`VisualAuditArena`)
- Frame every VFX audit with `VisualAuditArena.FrameFuyukiCam` (exact `Fuyuki.unity` / `FollowCamera` view: 16.64 m offset `(0, 14, -9)`, FOV 60°, pitch 55°, HDR + URP PostProcessing / Bloom enabled by default). Never sign off on zoomed-in studio shots without the hero model.
- Capture a **multi-beat motion strip** (`VisualAuditArena.CaptureStripPng`: startup `0.00 s`, peak `+0.06..0.10 s`, follow-through `+0.25 s`, tail `+0.45..0.60 s`) **with the real animated hero model and an enemy dummy** on `VisualArenaSurface.SplitAsphaltAndTile` (plus `nightShare: 1f` or real `Fuyuki.unity` curbs for ground effects).
- Capture a side-by-side **A/B benchmark** (`VisualAuditArena.CaptureComparisonPng`) placing the new skill next to an accepted in-game benchmark effect at the exact same `VisualAuditArena.FrameFuyukiCam` distance so scale, brightness, and brushwork richness are checked against reality, not a vacuum.

## 5. Independent Critic Subagent (Anti-Self-Bias Gate)
The session that wrote the VFX code is biased toward its own effort. Before reporting a new or reworked skill VFX to the user:
1. Launch a fresh read-only `research` subagent (zero authoring context) and pass **only** the `VisualAuditArena.FrameFuyukiCam` HD frames / motion strip and A/B benchmark PNG paths.
2. Instruct it to act as a ruthless art director and answer plainly:
   - Clearly readable at 16.6 m / FOV 60° on both dark asphalt and light tile (neither invisible thin lines nor blown-out bloom soup)?
   - Any programmer-art telltales (rigid sticks, flat floor stickers, geometric cones/donuts, noisy mesh clutter)?
   - Anchored to the real weapon/hand motion and clean by `+0.45 s` (no lingering bush/artifacts)?
   - Does it genuinely hold up next to the A/B reference effect?
3. Fix concrete defects flagged by the critic. Cap tuning at **2 iterations** — if the visual still reads as programmer-art, stop tweaking shader constants and switch to a stronger asset tier (or ask the user for a VFX pack / manual Unity particle prefab).

## 6. Autonomous Multi-Iteration Workflow (`run_workflow`)
When the user requests a long autonomous multi-iteration VFX pass (1–3 hours, high token budget), run the reusable workflow script `.agents/skills/hero-vfx/scripts/vfx_iterate.py` via `run_workflow` instead of stretching a single chat past 40–60 turns:
- **Model balance:** parallel read-only `research` scouts run on `flash` (`scout_model`), while art direction, Unity builds/renders, and fresh independent PNG critics run on `inherit` (`author_model` / `critic_model`).
- **Single-writer Unity safety:** all C# edits, `refresh_unity`, and `VisualAuditArena` captures execute strictly sequentially; only read-only scouts and PNG critics fan out in parallel.
- **Zero self-bias & safe rollback:** every build iteration and critic spawns with a clean context; hero-scoped file snapshots under `Logs/VfxWorkflow/` preserve baseline and best-scoring iterations without running destructive git resets or committing.
- **Required inputs:** `hero`, `skills` (use a 1-skill list for vertical slice first unless the user asks for full kit), `style_brief`; optional `anchor_skill`, `benchmark`, `tournament_concepts` (`1..3`), `max_iterations_per_skill`, `pass_score`, `critics_per_round` (`1..2`), `max_seconds`, `dry_run`.
