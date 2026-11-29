---
trigger: glob
globs: "**/Assets/Fbt/Vfx/**, **/Assets/Fbt/View/Vfx/**, **/Assets/Fbt/Tools/Editor/VfxImporter*, **/Assets/Fbt/Tools/Editor/Wc3MdxImporter*"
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
- Worker pool (`VfxPlayer.Workers.cs`): `ParticleSystem.Step` and Fill run off-thread unless
  `ParticleSystemDefinition.NeedsMainThreadStep`. Use `[ThreadStatic]` scratch buffers, no UnityEngine calls,
  and reset state in `ParticleSystem.Reset` / `ParticleBuffer.Reset` (`IReusableState`).
- Dynamic uniforms: add flag to `DynamicUniformFlags`, set `SpriteCard.DynamicUniforms` (`SpriteCard.HasStaticUniforms`),
  update in `SpriteCard.UpdateDynamicUniforms` and `VfxPlayer.Collect.cs`, and reset optional `SpritecardUniforms` fields.
  Per-draw offsets live in `VfxPlayer.DrawCall`. Never bind a hero model to CP0 on world-origin timed effects (`targetId == -1`).
- VMDL bone attachments (`VmdlModelImporter`) use FBX bone space (`-X` forward, `+Y` left, `+Z` up): pass
  `boneAttachment: true` / `VfxPlayer.ToBoneAttachmentControlPoint` (`VfxPlayer.Effect.AttachmentIsBone = true`).
- WC3 classic `.mdx` (`Assets/Fbt/Vfx/Wc3`, `VfxPlayer.Wc3UnitScale`): KGAC is BGR while GEOA/PRE2/RIBB are RGB;
  TXAN pivots at `(0.5, 0.5)`; DontInherit strips model-space parent bones only; origin timed effects play full `VfxPlayer.Effect.Stop` Death.
