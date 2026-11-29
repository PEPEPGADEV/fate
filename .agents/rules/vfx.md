# VFX rules
Scope: `Assets/Fbt/Vfx`, `Assets/Fbt/View/Vfx`, `Assets/Fbt/Tools/Editor/VfxImporter.cs`, `Assets/Fbt/Tools/Editor/Wc3MdxImporter.cs`
- `Fbt.Vfx` is pure C# (noEngineReferences) and works in Source space: game units, Z up,
  X forward, angles stored in radians. Only `VfxPlayer` converts to Unity space.
- Before any of this, ask the user whether to port the ability's Dota effects at all or
  whether they will make its particles in Unity themselves.
- Classes are added by need: when porting an ability, list the classes its effects use
  (coverage.txt per effect) and port only the missing ones. Never pick classes by the
  overall coverage count.
- New class: read its whole file in <ValveResourceFormat>/ValveResourceFormat/Particles
  (renderers: <ValveResourceFormat>/Renderer/Particles and its shaders; path in `AGENTS.local.md`) plus its base
  classes, port every field, register it in `Functions`, add a test when it has logic beyond
  a formula, regenerate coverage.txt without overwriting custom assets. The class is done only when coverage.txt's
  "Fields set in the data but not read" lists nothing for it: each field is ported or
  `Kv.Ignore`d with the reason (`KvAudit` tracks reads). Then show the user.
- Decompiled .vpcf from compiled files spell out every input field, but a function's own
  fields only when they differ from the default: defaults come from Source2Viewer.
- Mark simplifications with `shortcut:` comments (see Functions.cs); the user compares
  effects with Dota by eye in the VfxPreview scene.
- Effects are view-only: never read or write Core state from Fbt.Vfx.
- Many effects read numbers, not positions, from control points (ikki_slash: CP2 =
  (facing angle, 0, start delay); CP59.y = time scale - 1). Before judging an effect, read
  the Lua that spawns it and set the same control points.
- UV: Fbt.Vfx and the spritecard shader use Source UV (v = 0 at the texture's top); the
  shader flips to Unity (v up) only where it samples a texture. Check every renderer for m_TextureControls (UV rotation,
  scale, offset), m_flRadiusScale and m_bDisableZBuffering: easy to miss, they change the look.
- Effects draw only through `VfxRenderFeature` on the URP renderer assets (Assets/Settings);
  a new renderer asset needs it too. Renderer records/`SpritecardUniforms` mirror VRF's .slang.
- Model renderers find models through `VfxModelTable`, filled by the importer from FBX
  under Assets/Art with their .vmdl: a model an effect needs gets imported as a hero model
  is, then rerun Import Particles. Afterimage effects draw the model bound to CP0
  (`Effect.SetControlPointModel`; VfxPreview's cp0Model field) and read the caster's live
  instance (its playing clip, scale; VfxPreview's cp0Instance, the "Ikki (CP0 caster)" child).
  They emit only while CP0 moves: drag the preview object.
- Some effects emit at CP0 and draw only once it moves (dash ropes like
  zen_sword_rays_big): drag the Vfx Preview object in Play Mode to see them.
- VRF sometimes does in its renderers what Source does in the step (attachment control
  points); children and pre-simulation must stay in the step.
- Check m_flOpStrength and the operator fade window on every operator: they often carry
  the timing (ikki_slash's spin dies out through a strength curve).
<!-- Created by ChatGPT/Codex. -->
- Canonical sources override stale compiled particles; audit active functions and legacy CP/local-space fields. Texture lookup: addon, Dota VPK, core VPK.
- Legacy distance/percentage CP aliases default to CP0→CP1; explicit transform inputs win. Compare compiled upgrades before choosing defaults.
- Model placement needs original hitboxes, readable meshes and live poses; sanitize FBX bone punctuation, reverse reflected mesh winding, keep hidden skeletons evaluating.
- Parallelism and pooling: `ParticleSystem.Step` and renderer Fill run on `VfxPlayer`'s persistent worker pool (`VfxPlayer.Workers.cs`) unless `ParticleSystemDefinition.NeedsMainThreadStep`. Keep scratch buffers ThreadStatic, never call UnityEngine APIs during Step/Fill, and reset any new per-instance state in `ParticleSystem.Reset` and `ParticleBuffer.Reset` (prefer `IReusableState` for array-owning states).
- Static/dynamic uniforms and RenderGraph: if you add a dynamic (non-literal) uniform to `SpriteCard` or a subclass, add a flag to `DynamicUniformFlags`, set `SpriteCard.DynamicUniforms` (which drives `SpriteCard.HasStaticUniforms`), update it in `SpriteCard.UpdateDynamicUniforms` and `VfxPlayer.Collect.cs`, and reset any optional `SpritecardUniforms` fields in `SpriteCard.Uniforms` (the object is reused). Static and pooled dynamic property blocks are shared/reused, so per-draw offsets stay in `VfxPlayer.DrawCall` (bound via SetGlobalFloat in `VfxRenderFeature`, which needs AllowGlobalStateModification(true)). Never bind a hero model to CP0 on world-origin timed effects (targetId == -1), or CreateOnModel spawns particles on the caster instead of CP0.
- VMDL bone attachments (`attach_breath`, `attach_sword*`, `attach_hitloc`, created by `VmdlModelImporter`) live in FBX bone space (`-X` forward, `+Y` left, `+Z` up), NOT Unity entity space (`+Z` forward, `+Y` up): pass `boneAttachment: true` / `VfxPlayer.ToBoneAttachmentControlPoint` (and `Effect.AttachmentIsBone = true`) whenever binding a bone attachment to CP0.
- WC3 classic `.mdx` (`Assets/Fbt/Vfx/Wc3`, `VfxPlayer.Wc3UnitScale` = 0.65): KGAC tracks are BGR while GEOA/PRE2/RIBB colors are RGB; TXAN rotates/scales around (0.5, 0.5); DontInherit flags strip only model-space parent bones (never instanceMatrix); compute frustum bounds from bone-transformed geosets + tail offset; WC3 UnitApplyTimedLife kills rather than removes, so origin effects play full `Effect.Stop` Death.
