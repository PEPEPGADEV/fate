---
trigger: manual
---
# VFX rules

- Ask the user before porting an ability's Dota effects or creating Unity particles.
- **Hero/master skill VFX authoring**: load `.agents/skills/hero-vfx/SKILL.md` first. Prefer authored assets
  (WC3 `.mdx` / Dota `.vpcf` via `VfxPlayer`, or `SkillFxLayer` + `BladePathSet` with studio textures)
  over new procedural slash engines or Python-generated slash PNGs; reserve custom procedural shaders for
  screen/depth post-processing (`MysticEyes.shader`), victim material shifts, and `MapNavGrid`-draped ground
  zones. Build and verify **1 vertical-slice skill** first on `VisualAuditArena.FrameFuyukiCam` (16.6 m,
  FOV 60°, HDR + Bloom) with an A/B benchmark and an independent critic subagent before scaling to a full kit.
- `Fbt.Vfx` is pure C# (`noEngineReferences`, view-only, never touches Core) in Source space (game units,
  Z up, X forward, radians, Source UV with v = 0 at top); only `VfxPlayer` and shaders convert to Unity.
- Port particle classes by ability need (`Assets/Art/Vfx/coverage.txt`), reading the full VRF file + base
  classes + shaders (`AGENTS.local.md`), registering in `Functions`, and getting zero unread fields in
  `KvAudit` (port or `Kv.Ignore` with reason; defaults from Source2Viewer; `shortcut:` comments for limits).
- Control points often carry numbers (e.g. facing, delay, CP59.y = time scale - 1): check spawning Lua.
  Check `m_TextureControls`, `m_flRadiusScale`, `m_bDisableZBuffering`, `m_flOpStrength`, and operator fade windows.
- Effects draw through `VfxRenderFeature` on URP renderer assets (`Assets/Settings`); `SpritecardUniforms`
  mirrors VRF `.slang`. Children and pre-simulation stay in step, not renderers.
- Model renderers resolve via `VfxModelTable` (`VfxPlayer.Effect.SetControlPointModel` for CP0 afterimages;
  drag `VfxPreview` in Play Mode for motion-emitting trails/afterimages). Canonical `.vpcf` overrides stale
  compiled copies; legacy distance/percentage CP aliases default to CP0→CP1 unless explicit transform inputs exist.
- Model placement requires original hitboxes, readable meshes, sanitized bone punctuation, reversed reflected
  winding, and live poses on hidden skeletons.
- Worker pool (`VfxPlayer.Workers.cs`): `SceneModelObject.BeginFrame` / `SceneModelObject.EndFrame`
  (`VfxPlayer.SnapshotBoundModels`) snapshots live model/bone poses on the main thread
  (`ParticleSystemDefinition.UsesControlPointModel` / `ParticleSystemDefinition.NeedsBonePose`) so
  `ParticleSystem.Step` and Fill run off-thread unless `ParticleSystemDefinition.NeedsMainThreadStep`.
  Use `[ThreadStatic]` scratch buffers, no UnityEngine calls, and reset state in `ParticleSystem.Reset` / `ParticleBuffer.Reset` (`IReusableState`).
- Dynamic uniforms: add flag to `DynamicUniformFlags`, set `SpriteCard.DynamicUniforms` (`SpriteCard.HasStaticUniforms`),
  update in `SpriteCard.UpdateDynamicUniforms` and `VfxPlayer.Collect.cs`, and reset optional `SpritecardUniforms` fields.
  Per-draw offsets live in `VfxPlayer.DrawCall`. Never bind a hero model to CP0 on world-origin timed effects (`targetId == -1`).
- VMDL bone attachments (`VmdlModelImporter`) use FBX bone space (`-X` forward, `+Y` left, `+Z` up): pass
  `boneAttachment: true` / `VfxPlayer.ToBoneAttachmentControlPoint` (`VfxPlayer.Effect.AttachmentIsBone = true`).
- WC3 classic `.mdx` (`Assets/Fbt/Vfx/Wc3`, full spec & upstream bug list in `docs/VFX_RUNTIME.md` — never invent rules;
  use `mdx-m3-viewer` as primary MDX/particle spec, cross-check Warsmash for `War3.exe` behavior, `war3map.j` for staging):
  - `VfxPlayer.Wc3UnitScale` (`MdxInstance.UnitScale`) scales PRE2 HEAD quads, never `MdxInstance.Scale`/KGSC: **ALWAYS use
    `VfxPlayer.Effect.Scale` (`MdxInstance.Scale`) for WC3 SetUnitScale ports** and **NEVER `VfxPlayer.Effect.SetUniformScale`**
    (reserve `VfxPlayer.Effect.SetUniformScale` strictly for custom non-WC3 particle resizing); origin timed effects play full `VfxPlayer.Effect.Stop` Death.
  - `Wc3RibbonStrip.cs` is the single shared ribbon core for `MdxInstance` and `Wc3RibbonTrail` (call
    `MdxInstance.BreakRibbons` / `VfxPlayer.Effect.BreakRibbons` on teleports); `Wc3BlpDecoder` raw BC7 + GetPixels32 preserves top-down order.
  - Keep `Wc3DrawCommand.CompareSortOrder` aligned with `mdx-m3-viewer` `setupgroups.ts` and preserve KGAC BGR vs GEOA/PRE2/RIBB RGB.
- 4-phase draw order (`VfxPlayer.Collect.cs`): Phase 0 `RenderProjected` decals (`VfxPlayer.Projected.cs`,
  `Assets/Fbt/View/Vfx/ParticleProjected.shader`, `.vmat` imported via `m_hMaterial`) -> Phase 1 non-commutative
  spritecards / `VfxPlayer.Effect.DisableDepthTest` / WC3 MDX -> Phase 2 `Wc3RibbonTrail` + batched ADD/LIGHTEN
  -> Phase 3 screen-space. Update `SpriteCard.IsSimpleFastPath` when adding `SpriteCard` shader features/uniforms.
- `VfxRenderFeature` requests depth on `VfxPlayer.WantsSceneDepth` (incl. `RenderProjected`) and scene color via
  per-camera `VfxPlayer.CameraWantsSceneColor`. Pooled lights (`RenderDeferredLight` / `VfxLightPlayer`, 24 URP
  lights) and sounds (`RenderSound` / `VfxSoundPlayer`, 24 3D voices, `ViewClock.ApplyBulletTimeAudio`).
- Keep `Fbt/ParticleModel` (`VfxModelDrawer` driving `Bodygroups.ApplyAt`) for C_OP_RenderModels only; live
  hero translucency belongs to `Assets/Fbt/View/Resources/HeroTranslucent.shader` (`.agents/rules/view.md`).
- Streaming GPU buffers (`VfxPlayer.Collect.cs`): always upload via `GraphicsBuffer.SetData` (never
  `GraphicsBuffer.UsageFlags.LockBufferForWrite` — project runs on Direct3D 12 with async queued frames) and defer old buffer release on resize/teardown.
- Pipeline verification: after changing VFX GPU upload, rendering, threading, or shaders (`VfxPlayer.Collect.cs`,
  `VfxPlayer.Workers.cs`, `VfxPlayer.Wc3.cs`, `VfxRenderFeature.cs`, `MdxInstance.Fill`, VFX shaders), run an async multi-frame `Camera.Render` check (no per-frame `Texture2D.ReadPixels` flushes; editor idle) on WC3 `.mdx` + Dota `.vpcf` (`EditMode` tests miss GPU sync/shader bugs).
- Effect selection catalog: check `docs/VFX_CATALOG.md` and inspect contact sheets in `docs/vfx_catalog` before choosing existing `.mdx`/`.vpcf` assets; regenerate via `Fbt/VFX/Generate VFX Catalog` (`VfxCatalogGenerator`) after importing new effects.
