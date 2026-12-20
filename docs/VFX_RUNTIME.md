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
  (`Assets/Art/Vfx/Models`, via `VfxImporter.ImportStockModelsAndTable`, applying glTF node
  transforms and optional per-mesh splitting) populate `VfxModelTable`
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
  - Registry, shared math & pre-emission/emission: `Functions.cs` (`Functions` registry, including
    `HSVShiftToCP`, `RepeatedTriggerChildGroup`, `SetControlPointToVectorExpression`,
    `VelocityFromCP`, `InitialRepulsionVelocity`, `PercentageBetweenTransformLerpCPs`,
    `RemapCPVelocityToVector`, `SetCPOrientationToGroundNormal`, `ParentVortices`,
    `TurbulenceForce`, `ConstrainDistance`, and `RenderBlobs`), `PMath.cs`, `PreEmissionOperators.cs`, and `Emitters.cs` (`Function.ScaleControlPoint`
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
- **Renderers (`SpriteCard.cs`, `Renderers.cs`, `RenderTrails.cs`, `RenderBlobs.cs`, `Ribbons.cs`, `SpriteSheet.cs`, `RenderModels.cs`, `RenderProjected.cs`, `ParticleLights.cs`, `RenderSound.cs`)**:
  - `SpriteCard` holds shared settings and up to 5 `TextureLayer` entries (baked gradients);
    `RenderBlobs` (`RenderBlobs.cs`) draws camera-facing tinted droplet cards sized by `m_renderRadius`
    (a card stand-in rather than marching-cubes metaball tessellation);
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
  gated by `ParticleSystemDefinition.UsesControlPointModel` & `ParticleSystem.NeedsBonePoseNow`)
  so model/bone functions step on the zero-allocation persistent worker pool (`ParticleSystemDefinition.NeedsMainThreadStep`
  is now only for `SetControlPointsToModelParticles`, and heavy roots with `ParticleSystemDefinition.CanStepChildrenInParallel`
  fan out independent child subtrees across workers via `ParticleSystem.BeginParallelChildStep` / `ParticleSystem.StepAsChild`). Workers fill per-worker buffers, share
  identical or scaled sibling `RenderRopes` vertex slices (`RenderRopes.TryShareGeometry` / `RenderRopes.TryCopyScaledGeometry`), compute tree
  bounds for frustum culling (including parallel per-child bounds on split multi-child roots), cache per-camera frustum planes & `VfxPlayer.CameraWantsSceneColor` once per frame, and merge per-worker slices into per-camera staging lists uploaded via Unity-synchronized `GraphicsBuffer.SetData` into a shared quad index buffer plus 5
  streaming buffers (`VfxPlayer.CameraBatch.CardBuffer`, `VfxPlayer.CameraBatch.TrailBuffer`,
  `VfxPlayer.CameraBatch.RopeBuffer`, `VfxPlayer.CameraBatch.Wc3Buffer`,
  `VfxPlayer.CameraBatch.DecalBuffer`) in `VfxPlayer.Collect` (bound per-pass via `VfxPlayer.BindGlobals` / `VfxRenderFeature` global buffers with deferred old-buffer retirement on resize/camera teardown).
- **4-Phase Sorting & URP Pass**:
  - Phase 0: `RenderProjected` depth-projected decals (`VfxPlayer.CollectProjectedDecals`, 36-vertex
    cube-backface draws via `Assets/Fbt/View/Vfx/ParticleProjected.shader`, `.vmat` parsed through
    `VfxLibrary.Vmat` / `VfxLibrary.MaterialTexture`).
  - Phase 1: non-commutative world-space spritecards (plus `VfxPlayer.Effect.DisableDepthTest`) and
    WC3 MDX sorted back-to-front by distance + `m_flDepthSortBias` (parents before children);
    `SpriteCard.CanBatch` (ADD / LIGHTEN with static uniforms, excluding `VfxPlayer.Effect.DisableDepthTest`)
    defers to Phase 2, crossing ALPHA / MOD2X to merge interleaved effects.
  - Phase 2: WC3 blade ribbons (`Wc3RibbonTrail`, `VfxPlayer.FillWc3Ribbons`) + trailing depth-tested
    commutative WC3 `MdxFilterMode.Additive`/`MdxFilterMode.AddAlpha` batches (instanced geosets + merged
    quads) + batched SpriteCard ADD / LIGHTEN draws.
  - Phase 3: screen-space effects last.
  Renderers with `SpriteCard.HasStaticUniforms` share cached `MaterialPropertyBlock`s, while
  dynamic world-space renderers (`SpriteCard.DynamicUniforms`, `SpriteCard.UpdateDynamicUniforms`)
  cache static uniforms/textures per renderer and update only non-literal fields; per-draw offsets
  travel in `VfxPlayer.DrawCall`. `VfxRenderFeature` runs a RenderGraph pass binding per-camera
  globals once (`VfxPlayer.BindGlobals`) and per-draw offsets after transparents, requesting scene
  depth when `VfxPlayer.WantsSceneDepth` is active (including live `RenderProjected` decals) and
  scene color per camera via `VfxPlayer.CameraWantsSceneColor` (gated by `VfxPlayer.WantsSceneColor`).
  `Assets/Fbt/View/Vfx/ParticleSpritecard.shader` (`Fbt/ParticleSpritecard`) ports
  `particle_spritecard` (compiling the simple fast-path variant via multi_compile_local so standalone builds keep it,
  with a uniform single-layer fold fast path and perspective eye-depth feathering) using 4× anisotropic samplers with mip LOD clamped to ≤ 2 on sprite-sheet
  layers only (`Assets/Fbt/View/Vfx/Wc3Mdx.shader` also uses 4× aniso with mip LOD ≤ 2).
- **Lights & Sounds (`VfxLightPlayer`, `VfxSoundPlayer`)**: `VfxLightPlayer` collects
  `RenderDeferredLight` instances and drives a prewarmed pool of up to 24 shadowless URP Forward+ Point/Spot
  `Light`s sorted by range × intensity. `VfxSoundPlayer` collects `RenderSound` slots onto a prewarmed pool
  of up to 24 3D `AudioSource` + `AudioLowPassFilter` voices, mapping soundevents through
  `VfxSoundPlayer.SoundEventMap` to Resources/Audio clips and applying bullet-time pitch/muffling
  via `ViewClock.ApplyBulletTimeAudio`.
- **Control Points & Timing**: Unity `(x, y, z)` = Source `(x, z, y) × 0.01`. `VfxPlayer.Play`
  sets CP0 only and returns `VfxPlayer.Effect`; `VfxPlayer.SetControlPointValue` writes raw
  numeric CPs. Attached effects sample animated transforms in `LateUpdate` before stepping
  (`VfxPlayer.ToBoneAttachmentControlPoint`), while `Effect.BindClock` + `VfxPlayer.UnitClockResolver`
  keep one-shots, looping effects, and `Effect.Stop` endcaps (guarded by a 15 s EndCap leak cap and
  suppressed continuous/initial re-emission) / `.mdx` Death sequences synced to
  unit/global/dash/projectile clocks (`SceneModelObject.UnitTimeScale` strips `Unit.TimeScale` from
  `SceneModelObject.SequenceRate` so `RenderModels` never double-scales) and `UnitViews` routes parent
  `ParticleSystemDefinition.GroupId` children (`ParticleSystem.ChildrenInGroup`).
- **Model Renderer & Preview**: `VfxModelDrawer` pools scene model copies cross-renderer by `UnityParticleModel`
  (prewarming `UnityParticleModel.PrewarmSampler` on precache),
  converts Source space via `UnityParticleModel.ToSourceLocal`, poses legacy clips and applies
  `Bodygroups` (`Bodygroups.ApplyAt`) or stock per-renderer bodygroup choices
  (`ParticleModelSkins.RenderersAsBodyGroup` driven by `ModelInstance.MeshGroupMask`), binds CPs emitted by `SetControlPointsToModelParticles`
  (`IParticleModel.TryAttachment` via `SceneModelObject`), and renders with `Fbt/ParticleModel` (`ParticleModel.shader`, supporting self-illuminated tint and additive alpha-test dissolve) and
  `VfxLibrary` `.vmat` overrides or per-renderer stock `.vmat` defaults (`ParticleModelSkins.RendererMaterials`; `Fbt/ParticleModel` is used for C_OP_RenderModels only; live hero
  translucency & stealth use `Assets/Fbt/View/Resources/HeroTranslucent.shader` rendered by
  `HoverOutlineRenderFeature` after transparents and before `VfxRenderFeature`). `VfxPreview` + `VfxPreviewEditor` (`Fbt.Tools`) + `PreviewOrbitCamera` inspect single
  effects with scene CP handles and step/pause controls.

### Skill effects built in code (`SkillFxLayer`)

- `SkillFxLayer` (`Assets/Fbt/View/Vfx/SkillFxLayer.cs`) is the hero-neutral per-caster layer: pooled ribbons (`SkillRibbon.shader`), flame quads (`SkillFire.shader`), one sprite batch (`SkillSprite.shader`) and one flash light. All shaders are premultiplied, so a trail has a solid body on bright ground and still feeds the bloom.
- `BladePathSet` stores blade sweeps baked from a clip in hero space. The trail head is looked up by clip time, so it stays on the blade at any frame rate. Rebake after the clip changes.
- `ValencinaFx` is the first user: cues in clip seconds, one look per `ValencinaStrike`, impact crosses only from `ValencinaFx.Hit`. `ValencinaFxPreview` bakes the paths and plays a skill in the open scene without a match (hidden unsaved objects, the scene is never dirtied).
- Ribbon heads follow a blade sweep, run at a fixed speed (`SkillFxLayer.Elem.HeadStops` holds them at the end of the path) or run with the caster (`SkillFxLayer.Elem.HeadAtHero`: needle and floor line of a dash). `ValencinaFx.Pierce.cs` holds the thrust language: line, threads, ribs, furrow.
- Trails ride with the caster only while `SkillFxLayer.Riding` is set (a dash). Otherwise each one is left in the world as soon as the blade has drawn it, so a caster who walks off or turns after the blow does not drag it along.
- A skill that turns the caster round between two passes calls `SkillFxLayer.Detach` first: trails drawn on the caster stay in the world instead of swinging with the turn.
- A skill whose pose waits for the player (stages instead of one clip) sets `SkillFxLayer.PoseClock` to the clip time she is posed at and marks its trails `SkillFxLayer.Elem.Posed`: the head follows the blade, colours still live in real seconds. `SkillFxLayer.Elem.Hold` keeps the first colour longer on a heavy blow. Example: `ValencinaFx.Cervo.cs`. A skill split into pieces that each have their own clock rate starts every piece with its own cue list instead (`ValencinaFx.Blast.cs`, `ValencinaFx.Elefante.cs`, `ValencinaFx.Disposal.cs`).
- A mark that shows a state of the game (the rhythm glint, `ValencinaFx.Glint.cs`) is not a timed sprite: `SkillFxLayer.EmitOnce` draws it for one `SkillFxLayer.Step`, so the owner re-emits it every frame from the state and it can be neither early nor late. The same way `ValencinaFx.States.cs` draws what she is rather than what she does (blade glow, smoke, mark of the hunt). A mark on another unit needs a `SkillFxLayer` of its own, because one layer is shown or hidden as a whole.
- `SkillFxLayer.FadeOut` takes only what is already drawn: an effect started after it (the cross of a lost clash over a torn trail) stays at full strength.
- Wheels that turn edge-on to the top camera lean by a fixed angle in the vertex shader; the lean is released at the end of the path, so the trail ends on the real blade.

## Warcraft 3 Classic MDX (`Assets/Fbt/Vfx/Wc3`, `Assets/Fbt/Tools/Editor/Wc3MdxImporter.cs`)

- **Reference Sources (never invent WC3 MDX or shader rules — verify against source)**:
  1. **Unpacked WC3 map & CASC data** (`$env:FBT_WC3_MAP` and `$env:FBT_WC3_CASC` in `AGENTS.local.md`):
     `war3map.j` JASS triggers (exact `.mdx` paths, attachment points, dummy-unit scaling via
     set-unit-scale / animation / time-scale calls, height & forward offsets), `war3map.w3u` /
     `war3map.w3a` object data, custom map `.mdx`/`.blp` files under `war3mapImported`, and stock
     WC3 Classic SD assets inside `war3.w3mod`.
  2. **mdx-m3-viewer (GhostWolf's TypeScript MDX v800 parser & WebGL viewer — primary MDX/particle spec)** —
     https://github.com/flowtsohg/mdx-m3-viewer (`src/parsers/mdlx/` and `src/viewer/handlers/mdx/`):
     generally more accurate and up-to-date than Warsmash on MDX format chunks, nodes, and particles
     (Warsmash's MDX viewer is a Java port of an older 2019–2020 snapshot that missed later GhostWolf fixes):
     `skeletalnode.ts` / `node.ts` (pivot-origin hierarchy, dont-inherit flags, billboarded local rotation &
     axis-locked billboarding), `particle2.ts` (fractional speed `variation`: `speed * (1 +- variation)`),
     `particles.vert.ts` (`getCell` returns `start` when `start == end > 0`), `particles.frag.ts`
     (modulate `< 0.02` & alpha-key `< 0.75` discards), `filtermode.ts`, `setupgroups.ts` (commit `934be23`:
     opaque-first, then `Wc3DrawCommand.PriorityPlane`, with translucent geosets sorted by
     `Wc3DrawCommand.FilterMode` before emitters and emitters preserving authored order), `geosetanimation.ts`
     (static RGB vs KGAC BGR), and `textureanimation.ts` (`(0.5, 0.5)` UV pivot).
     **Known `mdx-m3-viewer` bugs to ignore**: `particleemitter2object.ts` swaps static `width`/`length`
     against KP2N/KP2W tracks; `particle2.ts` adds a `+pi/8` hack to XYQuad facing; `geometryemitterfuncs.ts`
     doubles emission rate (`2x`) without dividing alpha.
  3. **WarsmashModEngine (Retera's reverse-engineered `War3.exe` 1.22+/1.26 SD engine — cross-check for game behavior)** —
     https://github.com/Retera/WarsmashModEngine (`core/src/com/etheller/warsmash/viewer5/handlers/mdx/`):
     cross-check here whenever `War3.exe` runtime staging/rendering differs from `mdx-m3-viewer`, specifically
     `ParticleEmitter2Object.java` (correct KP2N/`length` → X and KP2W/`width` → Y pairing),
     `WarsmashConstants.java` (`1.5x` High particle detail factor with `1/1.5` alpha scaling; FBT keeps `1.0x` Medium),
     `SkeletalNode.java` (origin of the `MdxNodeFlags.BillboardedLockX` `scale.z *= -1` rule), `MdxShaders.java`
     (HEAD quad ignores `a_p2[0]` world scale; TAIL width uses unnormalized
     `cross(u_cameraZ, normalize(a_p1 - a_p0)) * scale * a_p2[0]` foreshortening; pure `texel * v_color` output),
     and `Particle2.java` (spawn-time `node.worldScale` capture and 2D gimbal `Rz(pi/2) * Ry(a) * Rx(b)` latitude cone).
     **Known Warsmash bugs to ignore**: `SetupGroups.java` (forked before `mdx-m3-viewer` `934be23`) omits
     filter-mode sorting among translucent geosets; `Particle2.java` adds `variation` additively (`speed +- variation`),
     `MdxShaders.java` `getCell` returns `0.0` when `start == end > 0` and flips XYQuad normal downward / mirrors U,
     `SkeletalNode.java` drops `localRotation` on billboarded nodes and omits dont-inherit translation/rotation,
     and `fsParticles` omits PRE2 modulate/alpha-key discards.
  4. **Bugs shared by BOTH `mdx-m3-viewer` and Warsmash (our runtime is closer to `War3.exe`)**:
     both spawn two independent random particles in PRE2 both-mode instead of one coupled head+tail particle;
     both apply ribbon gravity along Y (`g * dt^2`) instead of velocity-integrated Z; both compute flipbook
     `spriteCount = end - start` (skipping the inclusive `end` cell). Do not replace `Assets/Fbt/Vfx/Wc3`
     with a raw port of either upstream viewer.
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
  global sequences (including `GLBS = [0]` static keys past `0` ms), birth → stand → death
  transitions (`MdxInstance.EndCap`), pivot-origin node hierarchies (`DontInherit*` with `0x2`
  scaling vs `0x4` rotation, child-pivot orbit, and exact signed-scale + pure `SO(3)` rotation
  tracking), billboarded and axis-locked nodes (including WC3 X-locked `scale.Z *= -1` +
  `+Y → negCamForward`; `MdxInstance.SetCamera` seeds frame-0 camera basis for `MdxInstance.Step`
  emission), multi-bone geoset skinning with inverse-transpose normals and unconditional reflected
  `(i0, i2, i1)` triangle winding, geoset-anim alpha (static fallback) and RGB / KGAC BGR color,
  texture-anim UV transforms (`Translation → Rotation → Scale` around `(0.5, 0.5)`), 3-segment
  particle emitters (coupled head + tail quads on one particle for Both mode, WC3 2D gimbal `Ry * Rx`
  cone sampling without pole clumping, camera-billboarded tails using unnormalized camera-forward
  cross-product foreshortening and spawn-time X-axis world scale (`nodeScale.X * MdxInstance.Scale * MdxInstance.UnitScale`)
  with Z-axis world gravity scaling (unscaled local gravity under `MdxNodeFlags.ModelSpace` so `emitterMat` applies scale once),
  top-edge-aligned xy-quad and billboard heads
  scaled strictly by `MdxInstance.UnitScale` independent of `MdxInstance.Scale` / bone scale per
  `War3.exe`, model-space, squirt bursts, flipbooks), and unified `Wc3RibbonStrip.cs`
  age-mapped ribbon trails (shared by `MdxInstance` and `Wc3RibbonTrail`) with constant WC3 vertex
  alpha, animated ribbon-alpha emission gating, sliding tail cutoff, live-head commit,
  teleport/blink strip breaks (`MdxInstance.BreakRibbons`), stationary pause anchors, and stationary
  gravity emission.
- **View (`VfxLibrary.Mdx`, `VfxPlayer.Wc3.cs`, `Assets/Fbt/View/Vfx/Wc3Mdx.shader`)**:
  `VfxPlayer.Play` transparently plays `.mdx` paths via pooled `MdxInstance`s with
  `MdxInstance.UnitScale` set to `VfxPlayer.Wc3UnitScale` (`0.65f`; `VfxPlayer.Effect.SetUniformScale`
  when uniformly resizing pure-particle effects), seeds initial camera orientation via `MdxInstance.SetCamera`,
  steps and fills them in parallel on the worker pool (`MdxInstance.Fill`, emitting static-indexed geosets via
  `MdxDefinition.BuildGeosetIndices`, 4-vertex indexed quads via `Wc3DrawCommand.IsIndexedQuads` and the shared quad
  index buffer for emitters/ribbons, skipping normal skinning on unshaded geosets, and precaching materials
  deterministically via `MdxDefinition.CollectMaterialKeys`), merges `Wc3Vertex` slices into
  `VfxPlayer.CameraBatch.Wc3Buffer` via `GraphicsBuffer.SetData`,
  and issues procedural draws in `VfxRenderFeature` sorted by `Wc3DrawCommand.CompareSortOrder`
  (opaque `MdxFilterMode.None`/`MdxFilterMode.Transparent` 1-bit cutout with `ZWrite = 1` first, then
  `Wc3DrawCommand.PriorityPlane`, with translucent geoset layers sorted by `Wc3DrawCommand.FilterMode`
  before emitters and emitters preserving authored order per `mdx-m3-viewer` `setupgroups.ts`) using pure `tex.rgb * color.rgb` Linear blending
  (mip LOD clamped `<= 2.0` so flipbooks and sparse `A = 0` grain sheets never smear into solid fog at high mips,
  plus `< 0.02` texture alpha discard on `MdxFilterMode.Modulate`/`MdxFilterMode.Modulate2x`) and
  `0.70 + 0.30 * saturate(dot(N, L))` Lambert shading on `Unshaded = 0`. Depth-tested `MdxFilterMode.Blend` /
  `MdxFilterMode.Additive` / `MdxFilterMode.AddAlpha` MDX materials also request `VfxPlayer.WantsSceneDepth`
  (`MdxDefinition.HasSoftFadeMaterial`) and apply depth-based soft-fade (`0.25 m`, weighted off flat horizontal
  triangles) so vertical shockwave rings and billboards feather smoothly into the ground while ground-hugging
  decals, `MdxFilterMode.Modulate`/`MdxFilterMode.Modulate2x` smoke, and `Wc3RibbonTrail` weapon ribbons stay
  crisp without forcing CopyDepth. `Assets/Fbt/View/Vfx/Wc3Mdx.shader` preserves HDR vertex-color channels (`> 1.0`) across sRGB-to-linear conversion (and normalizes by HDR peak inside ShiftHueLinear) so `MdxInstance.Tint` / `VfxPlayer.Effect.SetTint` and `Wc3RibbonTrail` can push pure saturated red/crimson tints over bright daytime surfaces without clamping while keeping `[0..1]` effects bit-for-bit unchanged. Optional per-effect HSV hue rotation (`MdxInstance.HueShift` /
  `VfxPlayer.Effect.SetHueShift`, `_HueShift` in `Assets/Fbt/View/Vfx/Wc3Mdx.shader` and `uHsvShift` in
  `VfxPlayer.Collect.cs` for Source 2 spritecards/trails/ropes) recolors authored fire/lightning effects
  without duplicating assets. `Wc3RibbonTrail` and
  `VfxPlayer.CreateBladeRibbon` drive live model-attached WC3 weapon ribbons (such as Ikki's `htyh2222.mdx`
  RibbonBlur1 sword trail) in Phase 2 through the same pass.

## Known Limits

- Binary `.vsnap` point-cloud snapshot files (and per-vertex snapshot radius / snapshot-count
  emission; CP-bound skinned model sampling IS implemented in `SnapshotFunctions.cs`), screen-shake
  operators, motion-vector sprite sheets, general hero skin/bodygroup remaps (outside
  `ParticleModelSkins` stock skin/bodygroup/per-renderer `.vmat` maps), `RenderDeferredLight` cookie textures,
  `ControlpointLight` scene light probes, `RenderProjected` per-layer character/water filtering and
  animated sprite sheets, `RenderSound` Source 2 channel/dB attenuation overrides, and WC3 classic
  dynamic lights, replaceable team-color textures, model-spawning emitters, and Reforged PopcornFX
  are not implemented.
