---
trigger: glob
globs: "**/Assets/Fbt/Vfx/**, **/Assets/Fbt/View/Vfx/**, **/Assets/Fbt/Tools/Editor/VfxImporter*, **/Assets/Fbt/Tools/Editor/Wc3*, **/Assets/Fbt/Tools/Editor/VfxPreviewEditor.cs"
---
# VFX rules

- Ask the user before porting an ability's Dota effects or creating Unity particles.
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
- WC3 classic `.mdx` (`Assets/Fbt/Vfx/Wc3`, `VfxPlayer.Wc3UnitScale`; never invent WC3 rules — use `mdx-m3-viewer`
  as primary MDX/particle spec, cross-check Warsmash for `War3.exe` game behavior, and mind known upstream bugs in
  `docs/VFX_RUNTIME.md`, plus `war3map.j` for staging):
  KGAC is BGR while GEOA/PRE2/RIBB are RGB;
  TXAN pivots at `(0.5, 0.5)`; DontInherit strips model-space parent bones only; PRE2 HEAD quad size scales only by
  `MdxInstance.UnitScale` (`VfxPlayer.Effect.SetUniformScale` for pure-particle resize), never `MdxInstance.Scale`/KGSC,
  PRE2 TAIL width uses spawn-time X-axis world scale (`nodeScale.X * MdxInstance.Scale * MdxInstance.UnitScale`) with
  unnormalized camera cross-product foreshortening, Both-mode PRE2 renders coupled head + tail quads from one particle,
  non-LineEmitter Latitude uses WC3 2D gimbal `Ry * Rx` cone sampling, model-space PRE2 integrates unscaled local
  gravity (transformed once via `emitterMat`), and `Wc3DrawCommand.CompareSortOrder` matches `mdx-m3-viewer`
  `setupgroups.ts` (opaque first, then `Wc3DrawCommand.PriorityPlane`, geosets by `Wc3DrawCommand.FilterMode` before
  emitters, emitters in authored order);
  origin timed effects play full `VfxPlayer.Effect.Stop` Death;
  `Wc3RibbonStrip.cs` is the single shared ribbon core for `MdxInstance` and `Wc3RibbonTrail` (constant WC3 vertex alpha,
  `MdxInstance.BreakRibbons` / `VfxPlayer.Effect.BreakRibbons` on teleports); `Wc3BlpDecoder` raw BC7 load + GetPixels32 already preserves DDS top-down row order.
- 4-phase draw order (`VfxPlayer.Collect.cs`): Phase 0 `RenderProjected` decals (`VfxPlayer.Projected.cs`,
  `Assets/Fbt/View/Vfx/ParticleProjected.shader`, `.vmat` imported via `m_hMaterial`) -> Phase 1 non-commutative
  spritecards / `VfxPlayer.Effect.DisableDepthTest` / WC3 MDX -> Phase 2 `Wc3RibbonTrail` + batched ADD/LIGHTEN
  -> Phase 3 screen-space. Update `SpriteCard.IsSimpleFastPath` when adding `SpriteCard` shader features/uniforms.
- `VfxRenderFeature` requests depth on `VfxPlayer.WantsSceneDepth` (incl. `RenderProjected`) and scene color via
  per-camera `VfxPlayer.CameraWantsSceneColor`. Pooled lights (`RenderDeferredLight` / `VfxLightPlayer`, 24 URP
  lights) and sounds (`RenderSound` / `VfxSoundPlayer`, 24 3D voices, `ViewClock.ApplyBulletTimeAudio`).
- Keep `Fbt/ParticleModel` (`VfxModelDrawer` driving `Bodygroups.ApplyAt`) for C_OP_RenderModels only; live
  hero translucency belongs to `Assets/Fbt/View/Resources/HeroTranslucent.shader` (`.agents/rules/view.md`).
