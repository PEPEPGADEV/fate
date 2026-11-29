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
  `SpriteCard` layers, including omitted renderer defaults.
- Stock VPK particles, override `.vmat` materials, and converted glTF meshes
  (`Assets/Art/Vfx/Models`) populate `VfxModelTable` (`Assets/Art/Vfx/Resources/vfx/models.asset`)
  without deleting or overwriting customized hero VFX assets.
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
- **Function Files**:
  - Emitters and pre-emission operators: `Functions.cs` (`Functions` registry).
  - Core initializers/operators: Initializers.cs, InitializersSequence.cs, Operators.cs,
    OperatorsRemap.cs, ForceGenerators.cs, Constraints.cs.
  - Sequential paths & warps (PathInitializers.cs): `CreateSequentialPathV2` (Bezier path
    parameters) and `PositionWarp` (persistent path traversal, reversed/pair spans, loops,
    ping-pong, endpoints, offsets/bulge/jitter, CP-local pos/prev-pos/radius scaling with
    time/count ramps; unwritten warp scale CPs default to identity).
  - Model attachments (ModelAttachmentFunctions.cs): `CreateOnModel` and `LockToBone` (named
    hitboxes/bones, volume/Halton sampling, shell/bias, inherited bone velocity, skinned
    triangle placement, rigid/fading motion, normal/angle locking). `ModelHitboxCache` shares
    current/previous world boxes per system/control point. `ParticleBuffer.BoneIndices` stores
    four lossless 16-bit indices across compaction. `IParticleModel.Geometry` supplies original
    hitboxes, bind poses, and mesh skin data; `IParticleModelObject.GetBonePose` supplies live
    poses (UnityParticleModelGeometry.cs converts skeletons/meshes to Source space, sanitizes
    FBX punctuation in bone names, and reverses reflected triangle winding).
  - Godspeed functions (GodspeedPaths.cs, GodspeedRemaps.cs, GodspeedVectors.cs): legacy/V2
    path, `InheritParentOperatorV2` (parent rebinding/freeze/kill, scalar/vector blend rules,
    direct integer copies, evaluated scale/increment/interpolation), remapping, noise, and
    endcap operators used by `ZenitsuF`.
  - Thunder Dance & Pinning (ThunderDanceOperators.cs, PinParticleToCP.cs): maintained
    emission, child CP assignment/restart (`ParticleSystem.Restart` preserves live particles
    and age, resets fade time, and calls `Function.Restart`), pinning, CP orientation, and
    speed/scalar remapping.
  - Master/Seal operators (MasterOperators.cs): 16 Source 2 operators used by Command Seals
    and Master effects.
  - Item/Black Market operators (ItemOperators.cs): 10 Source 2 operators used by Base Shop
    and Black Market item effects.
- **Renderers (`SpriteCard.cs`, `Renderers.cs`, `Ribbons.cs`, `SpriteSheet.cs`, `RenderModels.cs`)**:
  - `SpriteCard` holds shared settings and up to 5 `TextureLayer` entries (baked gradients);
    `SpriteCard.Uniforms` fills `SpritecardUniforms` matching VRF's shader uniforms. `SheetCache`
    resamples sprite sheets parsed by `SpriteSheet`; Dota defaults (not fogged, unsigned blend
    alpha, clamped layers) are fixed in code.
  - `FunctionRenderer` (`Renderers.cs`) provides shared scale, color blend, alpha2, visibility,
    and sorting under both `SpriteCard` and `RenderModels`. `RenderSprites.Fill`,
    `RenderTrails.Fill`, and `RenderRopes.Fill` emit `CardInstance`, `TrailInstance`, and
    `RopeVertex` records in Source space against `RenderContext`.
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

## View (`Assets/Fbt/View/Vfx`)

- **`VfxPlayer` (`VfxPlayer.cs`, `VfxPlayer.Collect.cs`, `VfxPlayer.Workers.cs`)**: scene singleton pooling
  `ParticleSystem` instances (`ParticleSystem.Reset`, `ParticleBuffer.Reset`), precaching each
  spawned hero's `HeroVisual.Effects` once via `VfxPlayer.Precache` (with multi-instance prewarm for
  burst effects), stepping independent trees and filling renderers on a zero-allocation persistent
  worker pool with per-worker buffers (main thread only when
  `ParticleSystemDefinition.NeedsMainThreadStep`), sharing identical sibling `RenderRopes` vertex
  slices (`RenderRopes.TryShareGeometry`), computing tree bounds for frustum culling,
  and packing per-camera records into shared streaming buffers (`VfxPlayer.Collect`).
- **Sorting & URP Pass**: non-commutative draws keep far-to-near sort distance +
  `m_flDepthSortBias` (parents before children); contiguous commutative `SpriteCard.CanBatch`
  (ADD / LIGHTEN) renderers batch without crossing alpha or MOD2X; screen-space effects
  draw last. Renderers with `SpriteCard.HasStaticUniforms` share cached `MaterialPropertyBlock`s,
  while dynamic world-space renderers (`SpriteCard.DynamicUniforms`, `SpriteCard.UpdateDynamicUniforms`)
  cache static uniforms/textures per renderer and update only non-literal fields;
  per-draw offsets travel in `VfxPlayer.DrawCall`. `VfxRenderFeature` runs a RenderGraph pass
  binding per-camera globals once (`VfxPlayer.BindGlobals`) and per-draw offsets after
  transparents, requesting depth/opaque textures via conditional RenderGraph texture dependencies
  only when `VfxPlayer.WantsSceneDepth` or `VfxPlayer.WantsSceneColor` is active.
  Shader `Fbt/ParticleSpritecard` ports `particle_spritecard` using 16× anisotropic samplers with
  mip LOD clamped to 2.
- **Control Points & Timing**: Unity `(x, y, z)` = Source `(x, z, y) × 0.01`. `VfxPlayer.Play`
  sets CP0 only and returns `VfxPlayer.Effect`; `VfxPlayer.SetControlPointValue` writes raw
  numeric CPs. Attached effects sample animated transforms in `LateUpdate` before stepping
  (`VfxPlayer.ToBoneAttachmentControlPoint`), while `Effect.BindClock` + `VfxPlayer.UnitClockResolver`
  keep one-shots, looping effects, and `Effect.Stop` endcaps / `.mdx` Death sequences synced to
  unit/global/dash/projectile clocks (`SceneModelObject.UnitTimeScale` strips `Unit.TimeScale` from
  `SceneModelObject.SequenceRate` so `RenderModels` never double-scales) and `UnitViews` routes parent
  `ParticleSystemDefinition.GroupId` children (`ParticleSystem.ChildrenInGroup`).
- **Model Renderer & Preview**: `VfxModelDrawer` pools scene model copies per system/renderer,
  converts Source space via `UnityParticleModel.ToSourceLocal`, poses legacy clips, binds CPs
  emitted by `SetControlPointsToModelParticles` (`IParticleModel.TryAttachment` via
  `SceneModelObject`), and renders with `Fbt/ParticleModel` and `VfxLibrary` `.vmat` overrides.
  `VfxPreview` + `VfxPreviewEditor` (`Fbt.Tools`) + `PreviewOrbitCamera` inspect single effects
  with scene CP handles and step/pause controls.

## Warcraft 3 Classic MDX (`Assets/Fbt/Vfx/Wc3`, `Assets/Fbt/Tools/Editor/Wc3MdxImporter.cs`)

- **Import (`Fbt/VFX/Import WC3 Effects`)**: `Wc3MdxImporter` discovers `.mdx` paths declared on
  `AbilityVisual` and `UnitViews` (plus seeded paths), resolves models and textures from
  FBT_WC3_MAP (exact relative path, then map root / `war3mapImported` overrides) and local
  Reforged classic CASC (FBT_WC3_CASC via `Wc3CascReader` mounting `war3.w3mod` TVFS + BLTE),
  decodes `.blp`/`.dds`/`.tga` via `Wc3BlpDecoder` to `.png` (`alphaIsTransparency = false`) under
  `Assets/Art/VfxWc3/Resources/wc3`, writes `.mdx.bytes` plus `_shader_ref.mat`, and audits chunk
  and texture closure in `Assets/Art/VfxWc3/wc3_coverage.txt`.
- **Runtime (`MdxDefinition`, `MdxParser`, `MdxInstance`, `MdxPath`)**: pure C# in Source/WC3
  space (`100 u = 1 m`, Z up, X forward). Evaluates sequence-scoped keyframes with strict
  `[StartFrame, EndFrame]` isolation, global sequences, birth → stand → death transitions
  (`MdxInstance.EndCap`), pivot-origin node hierarchies, billboarded and axis-locked nodes,
  multi-bone geoset skinning with reversed triangle winding `(i0, i2, i1)`, geoset-anim alpha and
  RGB color, texture-anim UV transforms, 3-segment particle emitters (head/tail/both, xy-quad,
  model-space, squirt bursts, flipbooks), and ribbon emitter trails.
- **View (`VfxLibrary.Mdx`, `VfxPlayer.Wc3.cs`, `Assets/Fbt/View/Vfx/Wc3Mdx.shader`)**:
  `VfxPlayer.Play` transparently plays `.mdx` paths via pooled `MdxInstance`s scaled by
  `VfxPlayer.Wc3UnitScale` (`0.65f`), steps them on the worker pool, streams `Wc3Vertex` triangles
  into `GraphicsBuffer`, and issues procedural draws in `VfxRenderFeature` sorted by camera distance
  and `Wc3DrawCommand.PriorityPlane` with Gamma-to-Linear/tonemapping compensation on additive and
  alpha-blended modes. `Wc3RibbonTrail` and `VfxPlayer.CreateBladeRibbon` drive live model-attached
  WC3 weapon ribbons (such as Ikki's `htyh2222.mdx` RibbonBlur1 sword trail) through the same pass.

## Known Limits

- Projected decals (C_OP_RenderProjected), deferred/control-point particle lights,
  screen-shake operators, particle snapshots, skeletal bone-index particle streams, motion-vector
  sprite sheets, general hero skin/bodygroup remaps (outside `ParticleModelSkins` stock
  single-material skins), and WC3 classic model-spawning emitters / Reforged PopcornFX are not
  implemented.
