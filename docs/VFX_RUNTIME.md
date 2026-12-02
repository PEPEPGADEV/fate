# VFX Runtime & Importer

Detailed internal documentation for the custom Source 2 (`.vpcf`) and Warcraft 3 classic SD
(`.mdx`) particle runtimes, importers, and scene presentation. Overview and cross-system contracts
live in docs/ARCHITECTURE.md; design rationale lives in docs/DECISIONS.md; public facade methods
are indexed in docs/API_INDEX.md.

## Import (`Assets/Fbt/Tools/Editor`)

- `VfxImporter` (`VfxImporter.cs`, `VfxImporter.Assets.cs`; menu `Fbt/VFX/Import Particles`):
  decompiles the addon's compiled particles with Source2Viewer CLI (format vpcf66), taking
  every effect named by the game scripts plus children and every texture they use (addon, then
  the Dota VPK, then the engine's core VPK).
- `VfxImporter.TextureDependencies` combines explicit resource references with effective
  `SpriteCard` layers (including omitted renderer defaults) and `m_hMaterial` entries from
  `RenderProjected`, while `VmdlModel.ParticleEvents` feeds model-embedded particle dependencies.
- Stock VPK particles, override `.vmat` materials, and converted glTF meshes
  (`Assets/Art/Vfx/Models`, via `VfxImporter.ImportStockModelsAndTable`) populate `VfxModelTable`
  (`Assets/Art/Vfx/Resources/vfx/models.asset`) without deleting or overwriting customized hero VFX
  assets.
- Output goes under `Assets/Art/Vfx/Resources/vfx` by Source path (`.vpcf.txt`, `.png`,
  sprite sheets rebuilt as vtex atlases plus `.sheet.txt` parsed from `--block DATA`).
- Writes `Assets/Art/Vfx/coverage.txt` listing unsupported classes by effect count, unsupported
  input types, fields present in data but never read by the port, missing effects, and missing
  textures. Canonical vpcf66 text sources override stale compiled addon particles before
  computing closure; rerun after any port change.

## Runtime (`Assets/Fbt/Vfx`, `Fbt.Vfx`)

Source space uses game units (100 = 1 m), Z up, X forward.

- **Definitions & Simulation Loop**: `ParticleSystemDefinition` parses a `.vpcf` (system
  settings, constants, emitters, initializers, operators, force generators, constraints, and
  children; disabled and out-of-version functions dropped as VRF drops them).
  `ParticleSystem` runs one playing instance via `ParticleSystem.Step`: root time scale,
  substeps, first frame, emitters adding particles at creation times inside the step,
  initializers obeying VRF's behavior-version-below-6 first-writer rule via
  `Initializer.WrittenFields`, kills applied after each operator and forwarded to children whose
  emitters listen for them, end cap, and children with start delays.
- **Hierarchy & State**: child particles bound to a parent particle (ParentParticleIndex /
  id) rebind by id after parent kill compaction and unbind when the parent disappears.
  Control points retain previous state; transforms interpolate to creation time
  (`TransformInput.AtTime`). `ParticleRandom` matches VRF's draw addressing (seed, operator
  offset, particle id). `ParticleBuffer` stores all VRF particle attributes plus each particle's
  initial copy. Inputs (`FloatInput`, `VectorInput`, `AttributeMapping`, `TransformInput`,
  `Curve`) evaluate parameters; `Noise` and `NoiseTables` implement Source 2 noise. Constraints
  trace the flat arena floor (`z = 0`, unless `ParticleSystem.SetGroundHeight` binds terrain
  elevation). `KvAudit` records which KV fields the port reads for the importer's coverage report.
- **Function Files (organized by Source 2 role in `Assets/Fbt/Vfx`)**:
  - Registry, shared math & pre-emission/emission: `Functions.cs` (`Functions` registry),
    `PMath.cs`, `PreEmissionOperators.cs`, and `Emitters.cs` (`Function.ScaleControlPoint`
    initializes scale CPs to `(1, 1, 1)` automatically).
  - Initializers: `Initializers.cs`, `InitializersSequence.cs`, `InitializersRemap.cs`,
    `SnapshotFunctions.cs` (`InitSkinnedPositionFromCPSnapshot`,
    `MovementSkinnedPositionFromCPSnapshot`, `SnapshotRigidSkinToBones` — samples skinned vertices
    from the CP-bound model rather than binary `.vsnap` files), and `PathInitializers.cs`
    (`CreateSequentialPathV2` & `PositionWarp`).
  - Operators, forces & constraints: `Operators.cs`, `OperatorsControlPoint.cs` (`PinParticleToCP`,
    `InheritParentOperatorV2`), `OperatorsChildControlPoint.cs` (child CP assignment/restart via
    `ParticleSystem.Restart`), `OperatorsRemap.cs`, `OperatorsTransformRemap.cs`,
    `ParticleLights.cs` (`ControlpointLight` with `LightFalloff`), `ForceGenerators.cs`, and
    `Constraints.cs`.
  - Model attachments (`ModelAttachmentFunctions.cs`, `ParticleModelGeometry.cs`,
    `ParticleModelHitboxes.cs`): `CreateOnModel` and `LockToBone` (named
    hitboxes/bones, volume/Halton sampling, shell/bias, inherited bone velocity, skinned
    triangle placement, rigid/fading motion, normal/angle locking). `ModelHitboxCache` shares
    current/previous world boxes per system/control point. `ParticleBuffer.BoneIndices`
    (`Field.BoneIndices`, populated by `CreateOnModel`) stores four lossless 16-bit indices across
    compaction. `IParticleModel.Geometry` supplies original hitboxes, bind poses, and mesh skin
    data; `IParticleModelObject.GetBonePose` supplies live poses (`UnityParticleModelGeometry.cs`
    converts skeletons/meshes to Source space, sanitizes FBX punctuation in bone names, and
    reverses reflected triangle winding).
- **Renderers (`SpriteCard.cs`, `Renderers.cs`, `RenderTrails.cs`, `Ribbons.cs`, `SpriteSheet.cs`, `RenderModels.cs`, `RenderProjected.cs`, `ParticleLights.cs`, `RenderSound.cs`)**:
  - `SpriteCard` holds shared settings and up to 5 `TextureLayer` entries (baked gradients);
    `SpriteCard.Uniforms` fills `SpritecardUniforms` matching VRF's shader uniforms, and
    `SpriteCard.IsSimpleFastPath` flags single-layer unrefracted/unfeathered/unfogged cards for the
    fast shader variant. `SheetCache` resamples sprite sheets parsed by `SpriteSheet`; Dota
    defaults (not fogged, unsigned blend alpha, clamped layers) are fixed in code.
  - `FunctionRenderer` (`Renderers.cs`) provides shared scale, color blend, alpha2, visibility,
    and sorting under `SpriteCard`, `RenderModels`, `RenderProjected`, and `RenderDeferredLight`.
    `RenderSprites.Fill` / zero-alloc `RenderSprites.FillRaw`, `RenderTrails.Fill` /
    `RenderTrails.FillRaw`, and `RenderRopes.Fill` / `RenderRopes.FillSamplesRaw` (with adaptive
    `RenderContext.MaxRopeSubdivisions`) emit `CardInstance`, `TrailInstance`, and `RopeVertex`
    records in Source space against `RenderContext`.
  - `RenderModels` picks each particle's model once at creation
    (`FunctionRenderer.InitializeParticles` in a `ParticleBuffer.AddColumn` column) from
    `ControlPoint.Model`, manual selection, or `m_ModelList`. `ControlPoint.ModelObject`
    (`IParticleModelObject`) supplies scale, clip, and rate for `RadiusFromCPObject` and
    `InitialSequenceFromModel`. `ParticleSystem.ControlPointChangeTime` stamps external CP
    moves at step start after age advance so CONTROL_POINT_CHANGE_AGE reads 0 while tracking
    moving units. `RenderModels.Fill` emits `ModelInstance` records;
    `ParticleSystemDefinition.ResolveModels` binds `IParticleModel` paths, and
    `ParticleModelSkins` + `UnityParticleModel` select matching prefab material slots with
    fallback preservation.
  - **Lights, Projected Decals & Sounds**: `RenderDeferredLight` (`ParticleLights.cs`) tracks up to
    `RenderDeferredLight.MaxLights` particles by id, emitting point/spot `LightInstance` records.
    `RenderProjected` (`RenderProjected.cs`) emits Source-space `ProjectedDecalInstance` boxes via
    `RenderProjected.Fill` when `RenderProjected.Draws` is active. `RenderSound` (`RenderSound.cs`)
    tracks up to `RenderSound.MaxSounds` particles by id, emitting `SoundInstance` records with
    volume/pitch fields.

## View (`Assets/Fbt/View/Vfx`)

- **`VfxPlayer` (`VfxPlayer.cs`, `VfxPlayer.Collect.cs`, `VfxPlayer.Workers.cs`, `VfxPlayer.Projected.cs`, `VfxPlayer.Wc3.cs`)**: scene singleton pooling
  `ParticleSystem` instances (`ParticleSystem.Reset`, `ParticleBuffer.Reset`), precaching each
  spawned hero's `HeroVisual.Effects` once via `VfxPlayer.Precache` (with multi-instance prewarm for
  burst effects), and snapshotting CP-bound model poses on the main thread via
  `VfxPlayer.SnapshotBoundModels` (`SceneModelObject.BeginFrame` / `SceneModelObject.EndFrame`,
  gated by `ParticleSystemDefinition.UsesControlPointModel` & `ParticleSystemDefinition.NeedsBonePose`)
  so model/bone functions step on the zero-allocation persistent worker pool (`ParticleSystemDefinition.NeedsMainThreadStep`
  is now only for `SetControlPointsToModelParticles`). Workers fill per-worker buffers, share
  identical sibling `RenderRopes` vertex slices (`RenderRopes.TryShareGeometry`), compute tree
  bounds for frustum culling, and pack per-camera records into a shared quad index buffer plus 5
  streaming buffers (`VfxPlayer.CameraBatch.CardBuffer`, `VfxPlayer.CameraBatch.TrailBuffer`,
  `VfxPlayer.CameraBatch.RopeBuffer`, `VfxPlayer.CameraBatch.Wc3Buffer`,
  `VfxPlayer.CameraBatch.DecalBuffer`) in `VfxPlayer.Collect`.
- **4-Phase Sorting & URP Pass**:
  - Phase 0: `RenderProjected` depth-projected decals (`VfxPlayer.CollectProjectedDecals`, 36-vertex
    cube-backface draws via `Assets/Fbt/View/Vfx/ParticleProjected.shader`, `.vmat` parsed through
    `VfxLibrary.Vmat` / `VfxLibrary.MaterialTexture`).
  - Phase 1: non-commutative world-space spritecards (plus `VfxPlayer.Effect.DisableDepthTest`) and
    WC3 MDX sorted back-to-front by distance + `m_flDepthSortBias` (parents before children);
    `SpriteCard.CanBatch` (ADD / LIGHTEN with static uniforms, excluding `VfxPlayer.Effect.DisableDepthTest`)
    defers to Phase 2, crossing ALPHA / MOD2X to merge interleaved effects.
  - Phase 2: WC3 blade ribbons (`Wc3RibbonTrail`, `VfxPlayer.CollectWc3Ribbons`) + batched
    ADD / LIGHTEN draws.
  - Phase 3: screen-space effects last.
  Renderers with `SpriteCard.HasStaticUniforms` share cached `MaterialPropertyBlock`s, while
  dynamic world-space renderers (`SpriteCard.DynamicUniforms`, `SpriteCard.UpdateDynamicUniforms`)
  cache static uniforms/textures per renderer and update only non-literal fields; per-draw offsets
  travel in `VfxPlayer.DrawCall`. `VfxRenderFeature` runs a RenderGraph pass binding per-camera
  globals once (`VfxPlayer.BindGlobals`) and per-draw offsets after transparents, requesting scene
  depth when `VfxPlayer.WantsSceneDepth` is active (including live `RenderProjected` decals) and
  scene color per camera via `VfxPlayer.CameraWantsSceneColor` (gated by `VfxPlayer.WantsSceneColor`).
  `Assets/Fbt/View/Vfx/ParticleSpritecard.shader` (`Fbt/ParticleSpritecard`) ports
  `particle_spritecard` using 4× anisotropic samplers with mip LOD clamped to ≤ 2 on sprite-sheet
  layers only (`Assets/Fbt/View/Vfx/Wc3Mdx.shader` uses 16× aniso).
- **Lights & Sounds (`VfxLightPlayer`, `VfxSoundPlayer`)**: `VfxLightPlayer` collects
  `RenderDeferredLight` instances and drives a pool of up to 24 shadowless URP Forward+ Point/Spot
  `Light`s sorted by range × intensity. `VfxSoundPlayer` collects `RenderSound` slots onto a pool
  of up to 24 3D `AudioSource` + `AudioLowPassFilter` voices, mapping soundevents through
  `VfxSoundPlayer.SoundEventMap` to Resources/Audio clips and applying bullet-time pitch/muffling
  via `ViewClock.ApplyBulletTimeAudio`.
- **Control Points & Timing**: Unity `(x, y, z)` = Source `(x, z, y) × 0.01`. `VfxPlayer.Play`
  sets CP0 only and returns `VfxPlayer.Effect`; `VfxPlayer.SetControlPointValue` writes raw
  numeric CPs. Attached effects sample animated transforms in `LateUpdate` before stepping
  (`VfxPlayer.ToBoneAttachmentControlPoint`), while `Effect.BindClock` + `VfxPlayer.UnitClockResolver`
  keep one-shots, looping effects, and `Effect.Stop` endcaps / `.mdx` Death sequences synced to
  unit/global/dash/projectile clocks (`SceneModelObject.UnitTimeScale` strips `Unit.TimeScale` from
  `SceneModelObject.SequenceRate` so `RenderModels` never double-scales) and `UnitViews` routes parent
  `ParticleSystemDefinition.GroupId` children (`ParticleSystem.ChildrenInGroup`).
- **Model Renderer & Preview**: `VfxModelDrawer` pools scene model copies per system/renderer,
  converts Source space via `UnityParticleModel.ToSourceLocal`, poses legacy clips and applies
  `Bodygroups` (`Bodygroups.ApplyAt`), binds CPs emitted by `SetControlPointsToModelParticles`
  (`IParticleModel.TryAttachment` via `SceneModelObject`), and renders with `Fbt/ParticleModel` and
  `VfxLibrary` `.vmat` overrides (`Fbt/ParticleModel` is used for C_OP_RenderModels only; live hero
  translucency uses `Assets/Fbt/View/Resources/HeroTranslucent.shader` + `HoverOutlineRenderFeature`
  Pass 4). `VfxPreview` + `VfxPreviewEditor` (`Fbt.Tools`) + `PreviewOrbitCamera` inspect single
  effects with scene CP handles and step/pause controls.

## Warcraft 3 Classic MDX (`Assets/Fbt/Vfx/Wc3`, `Assets/Fbt/Tools/Editor/Wc3MdxImporter.cs`)

- **Import (`Fbt/VFX/Import WC3 Effects` & `Fbt/VFX/Reimport WC3 Effects (Overwrite All)`)**:
  `Wc3MdxImporter` (`Wc3MdxImporter.RunImport`) discovers `.mdx` paths declared on `AbilityVisual`
  and `UnitViews` (plus seeded paths and standalone `Wc3MdxImporter.SeedTextures`), preserves
  in-repo customized `.mdx.bytes`/`.png` assets by default (`overwriteExisting: false`) while
  resolving missing models and textures from FBT_WC3_MAP (exact relative path, then map root /
  `war3mapImported` overrides) and local Reforged classic CASC (FBT_WC3_CASC via `Wc3CascReader`
  mounting `war3.w3mod` TVFS + BLTE), decodes `.blp`/`.dds`/`.tga` via `Wc3BlpDecoder` to `.png`
  (imported by `Wc3VfxTexturePostprocessor` with `alphaIsTransparency = false`) under
  `Assets/Art/VfxWc3/Resources/wc3`, writes `.mdx.bytes` plus `_shader_ref.mat`, and audits chunk
  and texture closure in `Assets/Art/VfxWc3/wc3_coverage.txt`.
- **Runtime (`MdxDefinition`, `MdxParser`, `MdxTrack.cs`, `MdxInstance`, `MdxInstance.Emitters.cs`, `MdxPath`, `Wc3RibbonStrip.cs`, `Wc3RibbonTrail.cs`)**: pure C# in Source/WC3
  space (`100 u = 1 m`, Z up, X forward). Evaluates sequence-scoped keyframes with strict
  `[StartFrame, EndFrame]` isolation, forced step (DontInterp) evaluation on emitter visibility
  tracks (KP2V, KRVS), stable duplicate-frame ordering, hemisphere-aligned SQUAD quaternions,
  global sequences, birth → stand → death transitions (`MdxInstance.EndCap`), pivot-origin node
  hierarchies (`DontInherit*` with `0x2` scaling vs `0x4` rotation, child-pivot orbit, and
  negative-scale decomposition), billboarded and axis-locked nodes (including WC3 X-locked
  `scale.Z *= -1` + `+Y → negCamForward`; cached camera basis feeds `MdxInstance.Step` emission),
  multi-bone geoset skinning with inverse-transpose normals and handedness-aware triangle winding,
  geoset-anim alpha (static fallback) and RGB / KGAC BGR color, texture-anim UV transforms
  (`Translation → Rotation → Scale` around `(0.5, 0.5)`), 3-segment particle emitters
  (head/tail/both, camera-billboarded tails, spawn-locked xy-quad heads, model-space, squirt bursts,
  flipbooks), and unified `Wc3RibbonStrip.cs` age-mapped ribbon trails (shared by `MdxInstance` and
  `Wc3RibbonTrail`) with constant WC3 vertex alpha, sliding tail cutoff, live-head commit,
  teleport/blink strip breaks (`MdxInstance.BreakRibbons`), stationary pause anchors, and stationary
  gravity emission.
- **View (`VfxLibrary.Mdx`, `VfxPlayer.Wc3.cs`, `Assets/Fbt/View/Vfx/Wc3Mdx.shader`)**:
  `VfxPlayer.Play` transparently plays `.mdx` paths via pooled `MdxInstance`s scaled by
  `VfxPlayer.Wc3UnitScale` (`0.65f`), steps them on the worker pool, streams `Wc3Vertex` triangles
  into `VfxPlayer.CameraBatch.Wc3Buffer`, and issues procedural draws in `VfxRenderFeature` sorted
  by `Wc3DrawCommand.CompareSortOrder` (opaque `MdxFilterMode.None`/`MdxFilterMode.Transparent` 1-bit
  cutout with `ZWrite = 1` first, then translucent geoset layers ordered by `(PriorityPlane,
  FilterMode)` before `Wc3DrawCommand.IsEmitter` draws) using faithful `tex.rgb * color.rgb` Linear
  blending and `0.70 + 0.30 * saturate(dot(N, L))` Lambert shading on `Unshaded = 0`. `Wc3RibbonTrail`
  and `VfxPlayer.CreateBladeRibbon` drive live model-attached WC3 weapon ribbons (such as Ikki's
  `htyh2222.mdx` RibbonBlur1 sword trail) in Phase 2 through the same pass.

## Known Limits

- Binary `.vsnap` point-cloud snapshot files (and per-vertex snapshot radius / snapshot-count
  emission; CP-bound skinned model sampling IS implemented in `SnapshotFunctions.cs`), screen-shake
  operators, motion-vector sprite sheets, general hero skin/bodygroup remaps (outside
  `ParticleModelSkins` stock single-material skins), `RenderDeferredLight` cookie textures,
  `ControlpointLight` scene light probes, `RenderProjected` per-layer character/water filtering and
  animated sprite sheets, `RenderSound` Source 2 channel/dB attenuation overrides, and WC3 classic
  dynamic lights, replaceable team-color textures, model-spawning emitters, and Reforged PopcornFX
  are not implemented.
