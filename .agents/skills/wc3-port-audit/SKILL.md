---
name: wc3-port-audit
description: >-
  Step-by-step protocol for 1-to-1 porting and full auditing of Dota/WC3-staged
  abilities, combos, animations, clones, cameras, backdrops, and MDX VFX from
  war3map.j/jo_fbt and the Dota addon into fbt_unity. Use ONLY when porting or
  auditing Dota/WC3 abilities, combos, or WC3 staging/VFX parity.
---

# WC3 1-to-1 Port & Audit Protocol

Use this workflow when porting a Dota/WC3 ability or combo, or auditing its animations,
staging, camera, backdrop, or MDX VFX parity against the WC3 original.

## Hybrid Source Rule (Dota Addon + WC3 Map)
- **Mechanics** (what a skill does, LVL, defenses, dashes) come from the Dota addon (`fate_balance_tendency`).
- **Staging** comes from the WC3 map: cast times, timings, pauses, animations and their rates, pose durations, facing during casts, camera shake (`docs/WC3_IKKI.md` for Ikki), etc.
- Engine workarounds in Dota (Stop() keeping a turn, override timers cutting poses, CustomModel tricks) are **not** mechanics — look at what WC3 does instead.
- Adapt numbers and conventions to `fbt_unity` (never copy Dota or WC3 values blindly). Analysis comes from source code and data, not reference videos. Compare every ported skill with WC3, take the better one, and record non-obvious design choices in `docs/DECISIONS.md`.

## 1. Raw Line-by-Line Spec Table (No Prose Summaries)
1. Read every JASS function, timer callback, and helper driving the skill from `0.00s` to final cleanup.
2. Build a chronological table with exact values for every action:
   - timestamp / tick (`0.00s`..end),
   - actor (caster, victim, dummy/clone/afterimage),
   - animation call (`SetUnitAnimationByIndex`, `SetUnitAnimation`, `SetUnitTimeScale`, pause/freeze),
   - movement, facing, fly height, teleports,
   - VFX spawn/transform/destroy (model path, anchor, scale, facing, pitch/roll, Z height),
   - camera, fade/black-void backdrop, sound, HUD hiding.
3. When delegating WC3 research to subagents, require this raw table — reject prose summaries.
4. **Zero invented staging**: never add animations (especially on victims), poses, or effects absent from the WC3 source unless explicitly requested.

## 2. MDX Sequence Index → FBX Clip Verification
1. Never pick FBX clips by name alone when WC3 calls `SetUnitAnimationByIndex(u, N)`.
2. Inspect the original `.mdx` `Sequences` order to map exact index `N` → sequence name, duration, and pose.
3. Verify the imported Unity FBX clip matches that exact pose at the target normalized time (including clones, afterimages, backsteps, and frozen frames).
4. Drive phase cutoffs, backstep triggers, and clone spawns from integer sim ticks rather than accumulated `float` seconds (prevents 1-tick IEEE-754 drift skipping edge transitions).

## 3. Exhaustive MDX VFX Parity Audit (Every Single Effect)
Check **every** effect in the table — never spot-check only 1–2:
1. Exact `.mdx` path and textures.
2. Anchor & origin (caster, victim, world point, bone vs ground, Z offset).
3. Orientation: WC3 (Z-up, yaw CCW from +X, pitch/roll) → Unity (Y-up, left-handed) — verify yaw sign, 90°/180° forward offset, and pitch/roll tilt direction.
4. Scale: ALWAYS use `VfxPlayer.Effect.Scale` (`MdxInstance.Scale`) for WC3 SetUnitScale / BlzSetSpecialEffectScale, NEVER `VfxPlayer.Effect.SetUniformScale` (which scales `MdxInstance.UnitScale` uniformly including PRE2 HEAD quads, breaking `War3.exe` parity where HEAD quads stay unscaled; `VfxPlayer.Effect.SetUniformScale` is strictly for custom non-WC3 uniform resizing).
5. Lifetime, speed (`TimeScale`), fade/death playback, ribbon breaks on teleports, and cleanup on interruption.
6. Visibility against black-void / custom backdrops (depth test, draw phase, hide runtime map props `"MapPropViews_Runtime"` alongside static arena geometry).

## 4. Leak-Free Visual Verification (Every Phase)
1. Render key frames covering **every** distinct phase (opener, multi-hit/clones, backstep, finisher, cleanup), not just the single reported frame.
2. Prefer `VisualAuditArena` (`.agents/rules/local-visual.md`) inside `using (var arena = VisualAuditArena.Create(...))` for clean, zero-mutation renders. If an `execute_code` capture script must create a custom `Camera`, `GameObject`, or `RenderTexture`, wrap it in `try / finally { ViewRuntimeUtils.DestroySafe(...); }` — never leave `HideFlags.HideAndDontSave` objects in editor memory (they survive Play Mode and hijack `Display 1`).

## 5. Exit Paths & UI/Camera Restoration
Before finishing, verify every exit path:
1. Natural end, early interruption, death, and round reset restore camera clear flags, background color (from entry snapshot, not `Awake`), map geometry + runtime props, and HUD.
2. Early-return camera branches (`IsStageCameraActive` / lobby, 1st-person mode) also restore backdrop state cleanly.
3. Full HUD hiding during WC3 cinematics uses `display: none` in UI Toolkit USS (never `visibility: hidden`, which child `visibility: visible` rules bleed through).
4. Repeat casts behave identically on 2nd+ execution.

## Completion Gate
Never stop after fixing 1–2 reported bugs or report "matches original" until Sections 1–5 are complete and every row in the Section 1 table is verified 1-to-1 (or explicitly listed as a `shortcut:`).
