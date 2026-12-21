using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Fbt.Vfx;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Num = System.Numerics;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.View
{
    /// <summary>
    /// Plays imported Source 2 effects: steps every playing <see cref="ParticleSystem"/> each frame and,
    /// per camera, turns their spritecard renderers into draws that <see cref="VfxRenderFeature"/> issues
    /// after the transparents. Effects simulate in Source space (game units, Z up); Unity (x, y, z) =
    /// Source (x, z, y) * <see cref="WorldScale.MetersPerUnit"/>, the same mapping as simulation XY → Unity XZ.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed partial class VfxPlayer : MonoBehaviour
    {
        /// <summary>A playing effect. Stop() starts its end cap; it is removed once finished.</summary>
        public sealed partial class Effect
        {
            /// <summary>The root system, for tools that inspect or toggle its children (null for WC3 .mdx effects).</summary>
            public readonly ParticleSystem System;
            /// <summary>The WC3 MDX model instance when playing an imported .mdx effect (null for Source 2 .vpcf effects).</summary>
            public readonly MdxInstance Mdx;
            internal bool Destroyed, Hidden, Stopped, Muted; // Muted: its RenderSound slots stay silent
            internal float EndCapElapsed;
            internal Num.Vector3 BoundsMin, BoundsMax;
            internal Num.Vector3 LastPosition;
            internal bool HasBounds;
            internal Effect(ParticleSystem system) { System = system; }
            internal Effect(MdxInstance mdx) { Mdx = mdx; }

            public bool IsAlive => !Destroyed;
            // Effects can follow a moving attack's timeline independently.
            public float TimeScale = 1f;
            internal bool HasBoundClock;
            internal int ClockUnitId = -1;
            internal float ClockMultiplier = 1f;
            // Sample animated attachments after Unity has evaluated the pose.
            public Transform Attachment;
            /// <summary>True when <see cref="Attachment"/> is an imported VMDL bone child (FBX bone space: -X forward, +Y left, +Z up).</summary>
            public bool AttachmentIsBone;
            internal bool AttachmentPositionOnly;
            internal float AttachmentHeightOffset;
            internal float AttachmentCameraOffset;
            internal bool HasCachedAttachmentPose;
            internal Vector3 CachedAttachmentPos;
            internal Quaternion CachedAttachmentRot;
            internal bool CachedAttachmentIsBone;
            internal bool CachedAttachmentPositionOnly;

            internal void BindClock(int unitId, float multiplier = 1f)
            {
                HasBoundClock = true;
                ClockUnitId = unitId;
                ClockMultiplier = multiplier;
                if (UnitClockResolver != null)
                    TimeScale = UnitClockResolver(unitId) * multiplier;
            }

            float effectScale = 1f;
            internal bool DisableDepthTest;
            public bool MuteSounds;

            /// <summary>
            /// Exact WC3 <c>SetUnitScale</c> equivalent for MDX effects (<c>Mdx.UnitScale = Wc3UnitScale</c>, <c>Mdx.Scale = value</c>):
            /// scales geosets, emitter spread/speeds, and PRE2 TAIL width while keeping PRE2 HEAD quads at authentic <c>War3.exe</c> size.
            /// Always use this (never <see cref="SetUniformScale"/>) for WC3 <c>SetUnitScale</c> ports.
            /// </summary>
            public float Scale
            {
                get => effectScale;
                set
                {
                    effectScale = value;
                    if (!Destroyed && Mdx != null) { Mdx.UnitScale = Wc3UnitScale; Mdx.Scale = value; }
                }
            }

            public void SetSequence(int index)
            {
                if (!Destroyed && Mdx != null) Mdx.SetSequence(index);
            }

            public void SetTint(Color color)
            {
                if (!Destroyed && Mdx != null)
                    Mdx.Tint = new Num.Vector4(color.r, color.g, color.b, color.a);
            }

            /// <summary>Moves a control point (Unity entity space: +Z forward, +Y up); the model bound to it stays.</summary>
            public void SetControlPoint(int index, Vector3 position, Quaternion rotation)
            {
                if (Destroyed) return;
                var cp = ToControlPoint(position, rotation);
                if (index == 0) { LastPosition = cp.Position; HasCachedAttachmentPose = false; }
                if (Mdx != null)
                {
                    if (index == 0) Mdx.SetTransform(in cp);
                    return;
                }
                var old = System.ControlPoint(index);
                cp.Model = old.Model;
                cp.ModelObject = old.ModelObject;
                System.SetControlPoint(index, cp);
            }

            /// <summary>Moves a control point from an imported VMDL bone attachment (FBX bone space); the model bound to it stays.</summary>
            public void SetBoneAttachmentControlPoint(int index, Vector3 position, Quaternion rotation)
            {
                if (Destroyed) return;
                var cp = ToBoneAttachmentControlPoint(position, rotation);
                if (index == 0) { LastPosition = cp.Position; HasCachedAttachmentPose = false; }
                if (Mdx != null)
                {
                    if (index == 0) Mdx.SetTransform(in cp);
                    return;
                }
                var old = System.ControlPoint(index);
                cp.Model = old.Model;
                cp.ModelObject = old.ModelObject;
                System.SetControlPoint(index, cp);
            }

            /// <summary>
            /// Binds a model prefab to a control point, as Dota binds the entity there (C_OP_RenderModels
            /// model input). <paramref name="liveInstance"/>, a scene instance of that prefab, also feeds its
            /// scale and playing clip (C_INIT_RadiusFromCPObject, C_INIT_InitialSequenceFromModel).
            /// </summary>
            public void SetControlPointModel(int index, GameObject modelPrefab, GameObject liveInstance = null)
            {
                if (Destroyed || System == null) return;
                var model = modelPrefab != null ? VfxLibrary.ModelOf(modelPrefab) : null;
                var modelObject = model != null && liveInstance != null ? new SceneModelObject(model, liveInstance) : null;
                System.SetControlPointModel(index, model, modelObject);
            }

            public void Stop()
            {
                if (Destroyed) return;
                Stopped = true;
                if (Mdx != null) Mdx.EndCap();
                else System.EndCap();
            }

            public void BreakRibbons()
            {
                if (!Destroyed && Mdx != null) Mdx.BreakRibbons();
            }

            public void Destroy() => Destroyed = true;
        }

        /// <summary>Per-camera globals uploaded once before the camera's draws.</summary>
        public struct CameraGlobals
        {
            public Vector4 CameraPosition;
            public Vector4 CameraForward;
            public float MetersPerUnit;
            public Texture2D SheetCache;
            public float SheetCacheHeight;
            public GraphicsBuffer QuadIndexBuffer;
            internal GraphicsBuffer CardBuffer;
            internal GraphicsBuffer TrailBuffer;
            internal GraphicsBuffer RopeBuffer;
            internal GraphicsBuffer Wc3Buffer;
            internal GraphicsBuffer DecalBuffer;
            internal bool HasDepthWrite;
        }

        /// <summary>One draw of one renderer, issued by the render feature in this order.</summary>
        public struct DrawCall
        {
            public Material Material;
            public MaterialPropertyBlock Properties;
            public int VertexCount;
            public int RecordBase;
            internal GraphicsBuffer IndexBuffer;
            internal int InstanceCount;
            internal int VertexStride;
            internal byte Variant;
            internal bool Static;
            internal bool Indexed;
        }

        struct FilledDraw
        {
            public ParticleSystem System;
            public SpriteCard Card;
            public int Variant;
            public int LocalStart;
            public int LocalCount;
            public int VertexCount;
            public byte Worker;
            public bool ScreenSpace;
        }

        struct FillNode
        {
            public int EffectIndex;
            public ParticleSystem System;
            public MdxInstance Mdx;
            public int MdxSlot;
            public float Alpha;
            public bool Heavy;
        }

        sealed class MdxFillSlot
        {
            public byte Worker;
            public readonly List<Wc3DrawCommand> Draws = new List<Wc3DrawCommand>(16);
        }

        /// <summary>Per-worker reusable fill workspace (at most MaxWorkerSlots instances instead of one per node).</summary>
        sealed class WorkerFill
        {
            public readonly RenderContext Context = new RenderContext { SheetOf = VfxLibrary.SheetFunc };
            public readonly FastList<CardInstance> Cards = new FastList<CardInstance>();
            public readonly FastList<TrailInstance> Trails = new FastList<TrailInstance>();
            public readonly FastList<RopeVertex> Ropes = new FastList<RopeVertex>();
            public readonly FastList<Wc3Vertex> Wc3Vertices = new FastList<Wc3Vertex>();

            public void Clear()
            {
                Cards.Clear();
                Trails.Clear();
                Ropes.Clear();
                Wc3Vertices.Clear();
            }
        }

        struct BatchSlice
        {
            public int NodeIndex;
            public byte Worker;
            public int LocalStart;
            public int LocalCount;
        }

        sealed class BatchGroup
        {
            public SpriteCard Card;
            public ParticleSystem SampleSystem;
            public int Variant;
            public int TotalVertices;
            public StaticBatchEntry ResolvedEntry;
            public int MaterialSortKey;
            public int TextureSortKey;
            public readonly List<BatchSlice> Slices = new List<BatchSlice>();
        }

        sealed class StaticBatchEntry
        {
            public Material Material;
            public MaterialPropertyBlock Block;
            public Texture2D BaseTexture;
            public Texture2D BoundSheet;
            public byte Variant;
            public bool Opaque;
            public float ScreenWidth, ScreenHeight;
        }

        sealed class DynamicBlockPool
        {
            public Texture2D BaseTexture;
            public int Used;
            public readonly List<StaticBatchEntry> Entries = new List<StaticBatchEntry>();
        }

        const int BufferRetireFrames = 4;

        /// <summary>Per-camera shared streaming buffers (Unity-synchronized GraphicsBuffer.SetData upload).</summary>
        sealed class CameraBatch
        {
            public GraphicsBuffer CardBuffer, TrailBuffer, RopeBuffer, Wc3Buffer, DecalBuffer;
            public readonly FastList<CardInstance> Cards = new FastList<CardInstance>();
            public readonly FastList<TrailInstance> Trails = new FastList<TrailInstance>();
            public readonly FastList<RopeVertex> Ropes = new FastList<RopeVertex>();
            public readonly FastList<Wc3Vertex> Wc3Vertices = new FastList<Wc3Vertex>();
            public readonly FastList<ProjectedDecalRecord> Decals = new FastList<ProjectedDecalRecord>();
            public Texture2D BoundSheet;
            public readonly Dictionary<SpriteCard, StaticBatchEntry> StaticBlocks = new Dictionary<SpriteCard, StaticBatchEntry>();
            public readonly Dictionary<SpriteCard, DynamicBlockPool> DynamicBlocks = new Dictionary<SpriteCard, DynamicBlockPool>();
            public readonly Dictionary<SpriteCard, StaticBatchEntry> ScreenStaticBlocks = new Dictionary<SpriteCard, StaticBatchEntry>();
            public readonly Dictionary<SpriteCard, DynamicBlockPool> ScreenDynamicBlocks = new Dictionary<SpriteCard, DynamicBlockPool>();
            public readonly Dictionary<(Texture2D, byte, ushort), MaterialPropertyBlock> Wc3Blocks = new Dictionary<(Texture2D, byte, ushort), MaterialPropertyBlock>();
            public readonly Dictionary<string, ProjectedBlockEntry> ProjectedBlocks = new Dictionary<string, ProjectedBlockEntry>();
            public readonly List<DrawCall> Draws = new List<DrawCall>();
            public readonly Plane[] FrustumPlanes = new Plane[6];
            public RenderView CachedCameraView;
            public Vector3 CachedCamPos;
            public Quaternion CachedCamRot;
            public int CachedPixelWidth, CachedPixelHeight;
            public int FrustumFrame = -1, FrustumVersion = -1;
            public int WantsSceneColorFrame = -1, WantsSceneColorVersion = -1;
            public bool WantsSceneColorResult;
            public bool HasDepthWrite;

            public void Release(List<(GraphicsBuffer buf, int releaseFrame)> retired = null)
            {
                ReleaseBuffer(ref CardBuffer, retired);
                ReleaseBuffer(ref TrailBuffer, retired);
                ReleaseBuffer(ref RopeBuffer, retired);
                ReleaseBuffer(ref Wc3Buffer, retired);
                ReleaseBuffer(ref DecalBuffer, retired);
                BoundSheet = null;
                StaticBlocks.Clear();
                DynamicBlocks.Clear();
                ScreenStaticBlocks.Clear();
                ScreenDynamicBlocks.Clear();
                Wc3Blocks.Clear();
                ProjectedBlocks.Clear();
            }

            static void ReleaseBuffer(ref GraphicsBuffer buf, List<(GraphicsBuffer buf, int releaseFrame)> retired)
            {
                if (buf == null) return;
                if (retired != null) retired.Add((buf, Time.frameCount + BufferRetireFrames));
                else buf.Release();
                buf = null;
            }
        }

        static readonly int[] LayerTextureIds =
        {
            Shader.PropertyToID("uTexture"), Shader.PropertyToID("uTextureLayer1"), Shader.PropertyToID("uTextureLayer2"),
            Shader.PropertyToID("uTextureLayer3"), Shader.PropertyToID("uTextureLayer4"),
        };
        static readonly int IdVfxCameraPosition = Shader.PropertyToID("_VfxCameraPosition");
        static readonly int IdVfxCameraForward = Shader.PropertyToID("_VfxCameraForward");
        static readonly int IdVfxMetersPerUnit = Shader.PropertyToID("_VfxMetersPerUnit");
        static readonly int IdVfxScreenSpace = Shader.PropertyToID("_VfxScreenSpace");
        static readonly int IdVfxScreenViewProj = Shader.PropertyToID("_VfxScreenViewProj");
        static readonly int IdSheetCache = Shader.PropertyToID("uSheetCache");
        static readonly int IdSheetCacheHeight = Shader.PropertyToID("uSheetCacheHeight");
        internal static readonly int IdRecords = Shader.PropertyToID("_Records");
        internal static readonly int IdCardRecords = Shader.PropertyToID("_CardRecords");
        internal static readonly int IdTrailRecords = Shader.PropertyToID("_TrailRecords");
        internal static readonly int IdRopeRecords = Shader.PropertyToID("_RopeRecords");
        internal static readonly int IdRecordBase = Shader.PropertyToID("_RecordBase");

        static readonly int IdGammaCorrectVertexColors = Shader.PropertyToID("uGammaCorrectVertexColors");
        static readonly int IdDepthBias = Shader.PropertyToID("uDepthBias");
        static readonly int IdSizeClampAndFade = Shader.PropertyToID("uSizeClampAndFade");
        static readonly int IdSizeBounds = Shader.PropertyToID("uSizeBounds");
        static readonly int IdViewAngleFade = Shader.PropertyToID("uViewAngleFade");
        static readonly int IdViewAngleFadeDots = Shader.PropertyToID("uViewAngleFadeDots");
        static readonly int IdCenterOffset = Shader.PropertyToID("uCenterOffset");
        static readonly int IdRopeVMapping = Shader.PropertyToID("uRopeVMapping");
        static readonly int IdClampV = Shader.PropertyToID("uClampV");
        static readonly int IdLayerUvScaleOffset = Shader.PropertyToID("uLayerUvScaleOffset");
        static readonly int IdLayerUvRotation = Shader.PropertyToID("uLayerUvRotation");
        static readonly int IdLayerModesA = Shader.PropertyToID("uLayerModesA");
        static readonly int IdLayerModesB = Shader.PropertyToID("uLayerModesB");
        static readonly int IdLayerLookup = Shader.PropertyToID("uLayerLookup");
        static readonly int IdAnyLayerHasSheet = Shader.PropertyToID("uAnyLayerHasSheet");
        static readonly int IdAlphaReferenceMode = Shader.PropertyToID("uAlphaReferenceMode");
        static readonly int IdAlphaRefWindowMode = Shader.PropertyToID("uAlphaRefWindowMode");
        static readonly int IdAlphaReference = Shader.PropertyToID("uAlphaReference");
        static readonly int IdLayerSheet = Shader.PropertyToID("uLayerSheet");
        static readonly int IdFrameZoom = Shader.PropertyToID("uFrameZoom");
        static readonly int IdAnimationRate = Shader.PropertyToID("uAnimationRate");
        static readonly int IdAnimateInFps = Shader.PropertyToID("uAnimateInFps");
        static readonly int IdCropFrames = Shader.PropertyToID("uCropFrames");
        static readonly int IdTrailHeadColorScale = Shader.PropertyToID("uTrailHeadColorScale");
        static readonly int IdTrailTailColorScale = Shader.PropertyToID("uTrailTailColorScale");
        static readonly int IdBlendMode = Shader.PropertyToID("uBlendMode");
        static readonly int IdOverbrightFactor = Shader.PropertyToID("uOverbrightFactor");
        static readonly int IdAddSelfAmount = Shader.PropertyToID("uAddSelfAmount");
        static readonly int IdDiffuseAmount = Shader.PropertyToID("uDiffuseAmount");
        static readonly int IdSelfIllumAmount = Shader.PropertyToID("uSelfIllumAmount");
        static readonly int IdDesaturation = Shader.PropertyToID("uDesaturation");
        static readonly int IdBlendFrames = Shader.PropertyToID("uBlendFrames");
        static readonly int IdMaxLuminanceFrameBlend = Shader.PropertyToID("uMaxLuminanceFrameBlend");
        static readonly int IdLightingMode = Shader.PropertyToID("uLightingMode");
        static readonly int IdHsvShift = Shader.PropertyToID("uHsvShift");
        static readonly int IdAlphaRemap = Shader.PropertyToID("uAlphaRemap");
        static readonly int IdEdgeSoftness = Shader.PropertyToID("uEdgeSoftness");
        static readonly int IdOutline = Shader.PropertyToID("uOutline");
        static readonly int IdOutlineColor = Shader.PropertyToID("uOutlineColor");
        static readonly int IdOutlineRanges = Shader.PropertyToID("uOutlineRanges");
        static readonly int IdFeathering = Shader.PropertyToID("uFeathering");
        static readonly int IdFeatheringRange = Shader.PropertyToID("uFeatheringRange");
        static readonly int IdFeatheringFilter = Shader.PropertyToID("uFeatheringFilter");
        static readonly int IdFogParticles = Shader.PropertyToID("uFogParticles");
        static readonly int IdSaturateColor = Shader.PropertyToID("uSaturateColor");
        static readonly int IdUnsignedBlendAlpha = Shader.PropertyToID("uUnsignedBlendAlpha");
        static readonly int IdClampLayers = Shader.PropertyToID("uClampLayers");
        static readonly int IdAlphaReferenceOpaque = Shader.PropertyToID("uAlphaReferenceOpaque");
        static readonly int IdAlphaReferenceSoftness = Shader.PropertyToID("uAlphaReferenceSoftness");
        static readonly int IdRefract = Shader.PropertyToID("uRefract");
        static readonly int IdRefractAmount = Shader.PropertyToID("uRefractAmount");
        static readonly int IdRefractBlurRadius = Shader.PropertyToID("uRefractBlurRadius");
        static readonly int IdRefractBlurBox = Shader.PropertyToID("uRefractBlurBox");
        static readonly int IdRefractSolid = Shader.PropertyToID("uRefractSolid");
        static readonly int IdLayerCount = Shader.PropertyToID("uLayerCount");
        static readonly int IdLayerChannels = Shader.PropertyToID("uLayerChannels");
        static readonly int IdLayerBlendMode = Shader.PropertyToID("uLayerBlendMode");
        static readonly int IdLayerEffectMode = Shader.PropertyToID("uLayerEffectMode");
        static readonly int IdLayerBlend = Shader.PropertyToID("uLayerBlend");
        static readonly int IdLayerDistortion = Shader.PropertyToID("uLayerDistortion");
        static readonly int IdLayerZoomScale = Shader.PropertyToID("uLayerZoomScale");
        static readonly int IdLayerRaw = Shader.PropertyToID("uLayerRaw");
        static readonly int IdLayerClamp = Shader.PropertyToID("uLayerClamp");

        static readonly int CardStride = Marshal.SizeOf<CardInstance>();
        static readonly int TrailStride = Marshal.SizeOf<TrailInstance>();
        static readonly int RopeStride = Marshal.SizeOf<RopeVertex>();

        [SerializeField] Shader spritecardShader;
        [SerializeField] Shader modelShader;
        [SerializeField] Shader wc3Shader;

        static VfxPlayer instance;
        VfxModelDrawer modelDrawer;
        VfxSoundPlayer soundPlayer;
        VfxLightPlayer lightPlayer;
        readonly RenderContext modelContext = new RenderContext();
        readonly List<Effect> effects = new List<Effect>();
        readonly List<Effect> parallelStep = new List<Effect>();
        readonly List<Effect> mainThreadStep = new List<Effect>();
        readonly List<SceneModelObject> snapshottedModels = new List<SceneModelObject>();
        readonly RenderContext context = new RenderContext();
        readonly Dictionary<Camera, CameraBatch> batches = new Dictionary<Camera, CameraBatch>();
        readonly List<Camera> deadCameras = new List<Camera>();
        readonly Dictionary<(int, int, int, int, int, int, bool), Material> materials = new Dictionary<(int, int, int, int, int, int, bool), Material>();
        readonly List<(float distance, Effect effect)> order = new List<(float, Effect)>();
        readonly List<(Effect effect, float alpha)> visibleEffects = new List<(Effect, float)>();
        readonly List<FillNode> fillNodes = new List<FillNode>();
        readonly List<WorkerFill> workerFills = new List<WorkerFill>();
        readonly List<List<FilledDraw>> nodeDraws = new List<List<FilledDraw>>();
        readonly List<MdxFillSlot> mdxFillSlots = new List<MdxFillSlot>();
        float currentStepDt;
        RenderView currentView, currentScreenView;
        MapWorld cachedGroundMap;
        Func<float, float, float> cachedGroundHeight;
        const int MaxPooledPerDef = 48;
        const float MaxEndCapDuration = 15f;

        readonly Dictionary<ParticleSystemDefinition, Stack<ParticleSystem>> systemPool = new Dictionary<ParticleSystemDefinition, Stack<ParticleSystem>>();
        readonly HashSet<ParticleSystemDefinition> precachedDefs = new HashSet<ParticleSystemDefinition>();
        readonly Dictionary<SpriteCard, BatchGroup> activeBatchMap = new Dictionary<SpriteCard, BatchGroup>();
        readonly Dictionary<(int, int), int> sharedRopeStarts = new Dictionary<(int, int), int>();
        readonly List<BatchGroup> activeBatches = new List<BatchGroup>();
        readonly List<BatchGroup> batchGroupPool = new List<BatchGroup>();
        readonly List<(int effectIndex, FilledDraw draw)> unbatchedDraws = new List<(int, FilledDraw)>();
        readonly SpritecardUniforms sharedUniforms = new SpritecardUniforms();
        readonly Vector4[] scratchVec4 = new Vector4[TextureLayer.MaxLayers];
        readonly float[] scratchFloat = new float[TextureLayer.MaxLayers];
        Texture2D sheetTexture;
        readonly List<(Texture2D tex, int releaseFrame)> retiredSheets = new List<(Texture2D, int)>();
        readonly List<(GraphicsBuffer buf, int releaseFrame)> retiredBuffers = new List<(GraphicsBuffer, int)>();
        int sheetVersion = -1;
        int seed = 1;
        int snapshotFrame;
        int stepVersion;

        const int DefaultMaxDynamicLights = 12;
        static int maxDynamicLights = DefaultMaxDynamicLights;
        static bool maxDynamicLightsInitialized;

        /// <summary>Runtime cap on simultaneously active pooled VFX point/spot lights (0..24), driven by graphics settings.</summary>
        public static int MaxDynamicLights
        {
            get => maxDynamicLights;
            set
            {
                maxDynamicLights = Mathf.Clamp(value, 0, VfxLightPlayer.MaxLights);
                maxDynamicLightsInitialized = true;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetLightBudgetStatics()
        {
            maxDynamicLights = DefaultMaxDynamicLights;
            maxDynamicLightsInitialized = false;
        }

        /// <summary>Preview controls: effect time runs at this rate; paused effects stand still but draw.</summary>
        public static float TimeScale = 1f;
        public static bool Paused;
        internal static Func<int, float> UnitClockResolver;
        static bool stepOnce;

        /// <summary>While paused, advances every effect by one 60 Hz frame.</summary>
        public static void StepFrame() => stepOnce = true;

        internal static void StopAllSounds() => instance?.soundPlayer?.StopAll();

        public static bool HasActiveEffects => instance != null && (instance.effects.Count > 0 || instance.HasActiveWc3Ribbons());

        /// <summary>Whether a live effect feathers against the scene depth or refracts the scene colour (the feature then asks URP for them).</summary>
        public static bool WantsSceneDepth { get; private set; }
        public static bool WantsSceneColor { get; private set; }

        void Awake() => EnsureInitialized();
        void OnEnable() => EnsureInitialized();

        internal void EnsureInitialized()
        {
            instance = this;
            if (spritecardShader == null) spritecardShader = Shader.Find("Fbt/ParticleSpritecard");
            if (modelShader == null) modelShader = Shader.Find("Fbt/ParticleModel");
            if (wc3Shader == null) wc3Shader = Shader.Find("Fbt/Wc3Mdx");
            EnsureProjectedInitialized();
            context.SheetOf = VfxLibrary.SheetFunc;
            if (modelDrawer == null) modelDrawer = new VfxModelDrawer(transform, modelShader);
            if (soundPlayer == null) soundPlayer = new VfxSoundPlayer(transform);
            if (!maxDynamicLightsInitialized) MaxDynamicLights = GameSettings.Current.MaxVfxLights;
            if (lightPlayer == null) lightPlayer = new VfxLightPlayer(transform, maxDynamicLights);
        }

        internal static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        void OnDestroy()
        {
            DisposeWorkers();
            workersDone?.Dispose();
            DisposeGpuWarmup();
            DisposeWc3();
            DisposeProjected();
            modelDrawer?.Dispose();
            soundPlayer?.Dispose();
            lightPlayer?.Dispose();
            quadIndexBuffer?.Release();
            quadIndexBuffer = null;
            for (int i = 0; i < retiredBuffers.Count; i++) retiredBuffers[i].buf?.Release();
            retiredBuffers.Clear();
            foreach (var batch in batches.Values) batch.Release();
            batches.Clear();
            foreach (var mat in materials.Values) DestroySafe(mat);
            materials.Clear();
            if (sheetTexture != null) { DestroySafe(sheetTexture); sheetTexture = null; }
            for (int i = 0; i < retiredSheets.Count; i++) DestroySafe(retiredSheets[i].tex);
            retiredSheets.Clear();
            systemPool.Clear();
            precachedDefs.Clear();
            cachedGroundMap = null;
            cachedGroundHeight = null;
            if (instance == this) instance = null;
        }

        /// <summary>Preloads an effect tree's definitions, textures, gradients, sprite sheets, materials and one pooled system.</summary>
        public static void Precache(string path) => Precache(path, 1);

        /// <summary>Preloads an effect tree and prewarms up to <paramref name="count"/> pooled system instances.</summary>
        public static void Precache(string path, int count)
        {
            if (instance == null || string.IsNullOrEmpty(path) || count <= 0) return;
            instance.PrecacheOne(path, count);
            instance.UploadSheetCache();
            instance.PrewarmMainCameraBatch(count >= 16);
        }

        /// <summary>Preloads a batch of effects (e.g. a hero's loadout) and uploads the sheet cache once at the end.</summary>
        public static void Precache(IEnumerable<string> paths)
        {
            if (instance == null || paths == null) return;
            bool any = false;
            foreach (var path in paths)
            {
                if (string.IsNullOrEmpty(path)) continue;
                instance.PrecacheOne(path, 2);
                any = true;
            }
            if (any)
            {
                instance.UploadSheetCache();
                instance.PrewarmMainCameraBatch(false);
            }
        }

        void PrewarmMainCameraBatch(bool heavyBurst)
        {
            EnsureWorkers();
            while (workerFills.Count < MaxWorkerSlots) workerFills.Add(new WorkerFill());
            int workerRopeCap = heavyBurst ? 8192 : 4096;
            for (int w = 0; w < workerFills.Count; w++)
            {
                workerFills[w].Cards.EnsureCapacity(1024);
                workerFills[w].Trails.EnsureCapacity(256);
                workerFills[w].Ropes.EnsureCapacity(workerRopeCap);
            }
            int targetNodes = heavyBurst ? 1024 : 384;
            while (nodeDraws.Count < targetNodes) nodeDraws.Add(new List<FilledDraw>(4));

            var cam = HudChrome.MainCamera;
            if (cam == null) return;
            if (!batches.TryGetValue(cam, out var batch)) batches[cam] = batch = new CameraBatch();
            int cardCap = heavyBurst ? 16384 : 8192;
            const int trailCap = 2048;
            int ropeCap = heavyBurst ? 65536 : 32768;
            batch.Cards.EnsureCapacity(cardCap);
            batch.Trails.EnsureCapacity(trailCap);
            batch.Ropes.EnsureCapacity(ropeCap);
            PrewarmBuffer(ref batch.CardBuffer, cardCap, CardStride);
            PrewarmBuffer(ref batch.TrailBuffer, trailCap, TrailStride);
            PrewarmBuffer(ref batch.RopeBuffer, ropeCap, RopeStride);
            EnsureQuadIndexBuffer(Mathf.Max(32768, Mathf.Max(cardCap, ropeCap / 2)));
            PrewarmWc3Batch(batch);
            PrewarmProjectedBatch(batch);
        }

        void PrewarmBuffer(ref GraphicsBuffer buffer, int capacity, int stride)
        {
            if (buffer != null && buffer.count >= capacity && buffer.stride == stride) return;
            if (buffer != null) retiredBuffers.Add((buffer, Time.frameCount + BufferRetireFrames));
            buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, capacity, stride);
        }

        void PrecacheOne(string path, int count)
        {
            if (MdxPath.IsMdx(path))
            {
                PrecacheWc3(path, count);
                return;
            }
            var def = VfxLibrary.Definition(path);
            if (def == null) return;
            if (precachedDefs.Add(def)) PrewarmDefinition(def);
            if (!systemPool.TryGetValue(def, out var pool)) systemPool[def] = pool = new Stack<ParticleSystem>();
            int target = Mathf.Min(count, MaxPooledPerDef);
            while (pool.Count < target)
            {
                var sys = new ParticleSystem(def, seed++);
                if (!def.NeedsMainThreadStep)
                {
                    sys.Step(1f / 60f);
                    if (target >= 4) sys.Step(0.15f);
                    sys.ClearControlPointModels();
                    sys.Reset(seed++);
                }
                pool.Push(sys);
            }
        }

        void PrewarmDefinition(ParticleSystemDefinition def, bool prewarmSamplers = false)
        {
            prewarmSamplers |= def.NeedsMainThreadStep;
            var renderers = def.Renderers;
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] is SpriteCard card)
                {
                    for (int l = 0; l < card.Layers.Length; l++)
                    {
                        var layer = card.Layers[l];
                        VfxLibrary.LayerTexture(layer);
                        var sheet = layer.Sheet(context);
                        if (sheet != null) context.Sheets.GetRows(sheet);
                    }
                    if (spritecardShader != null)
                    {
                        int variant = card is RenderSprites ? 1 : card is RenderTrails ? 2 : 0;
                        bool opaque = card is RenderRopes rope && rope.DrawAsOpaque;
                        MaterialFor(card.BlendMode, opaque, !card.DisableZBuffering, card.ReverseZBuffering, variant, card.IsSimpleFastPath);
                    }
                }
                else if (renderers[i] is RenderModels rm)
                {
                    modelDrawer?.Prewarm(rm);
                    if (prewarmSamplers)
                    {
                        var models = rm.ResolvedModels;
                        for (int m = 0; m < models.Count; m++)
                            if (models[m] is UnityParticleModel upm) upm.PrewarmSampler();
                    }
                }
                else if (renderers[i] is RenderSound rs)
                {
                    soundPlayer?.Prewarm(rs);
                    soundPlayer?.PrewarmVoices(6);
                }
                else if (renderers[i] is RenderDeferredLight)
                {
                    lightPlayer?.Prewarm(maxDynamicLights);
                }
                else if (renderers[i] is RenderProjected rp)
                {
                    PrewarmProjected(rp);
                }
            }
            for (int i = 0; i < def.Children.Count; i++)
            {
                var c = def.Children[i];
                if (!c.Disabled && c.Definition != null) PrewarmDefinition(c.Definition, prewarmSamplers);
            }
        }

        /// <summary>
        /// Starts an effect with CP0 at <paramref name="position"/>. Other control points stay at the
        /// world origin, as in Dota, until the caller sets them like the addon's Lua does.
        /// Set <paramref name="boneAttachment"/> when <paramref name="rotation"/> comes from a VMDL bone attachment.
        /// </summary>
        public static Effect Play(string path, Vector3 position, Quaternion rotation, bool boneAttachment = false)
        {
            if (instance == null) { Debug.LogWarning("VFX: no VfxPlayer in the scene"); return null; }
            if (string.IsNullOrEmpty(path)) return null;
            if (MdxPath.IsMdx(path)) return instance.PlayWc3(path, position, rotation, boneAttachment);
            var def = VfxLibrary.Definition(path);
            if (def == null) return null;
            int nextSeed = instance.seed++;
            ParticleSystem sys;
            if (instance.systemPool.TryGetValue(def, out var pool) && pool.Count > 0)
            {
                sys = pool.Pop();
                sys.Reset(nextSeed);
            }
            else
            {
                sys = new ParticleSystem(def, nextSeed);
            }
            var effect = new Effect(sys);
            var map = MapWorld.Current;
            if (map != null)
            {
                if (instance.cachedGroundMap != map)
                {
                    instance.cachedGroundMap = map;
                    instance.cachedGroundHeight = map.GroundHeightSim;
                }
                sys.SetGroundHeight(instance.cachedGroundHeight);
            }
            var cp = boneAttachment ? ToBoneAttachmentControlPoint(position, rotation) : ToControlPoint(position, rotation);
            effect.LastPosition = cp.Position;
            effect.System.SetControlPoint(0, cp);
            instance.effects.Add(effect);
            instance.stepVersion++;
            return effect;
        }

        void RecycleEffect(Effect effect)
        {
            effect.Hidden = false;
            effect.Stopped = false;
            effect.EndCapElapsed = 0f;
            effect.Attachment = null;
            effect.HasCachedAttachmentPose = false;
            if (effect.Mdx != null)
            {
                RecycleWc3(effect.Mdx);
                return;
            }
            var sys = effect.System;
            sys.SetGroundHeight(null);
            sys.ClearControlPointModels();
            if (!systemPool.TryGetValue(sys.Definition, out var pool))
                systemPool[sys.Definition] = pool = new Stack<ParticleSystem>();
            if (pool.Count < MaxPooledPerDef) pool.Push(sys);
        }

        /// <summary>A control point holding raw Source numbers (not a position), as Lua's SetParticleControl(i, Vector(a, b, c)).</summary>
        public static void SetControlPointValue(Effect effect, int index, Vector3 sourceValue)
        {
            if (effect == null || effect.Destroyed || effect.System == null) return;
            if (index == 0) effect.HasCachedAttachmentPose = false;
            effect.System.SetControlPoint(index, ControlPoint.At(new Num.Vector3(sourceValue.x, sourceValue.y, sourceValue.z)));
        }

        public static Num.Vector3 ToSource(Vector3 u) => new Num.Vector3(u.x, u.z, u.y) / WorldScale.MetersPerUnit;

        public static Vector3 ToUnity(Num.Vector3 s) => new Vector3(s.X, s.Z, s.Y) * WorldScale.MetersPerUnit;

        static Num.Vector3 Direction(Vector3 u) => new Num.Vector3(u.x, u.z, u.y);

        internal static ControlPoint ToControlPoint(Vector3 position, Quaternion rotation)
        {
            var forward = Direction(rotation * Vector3.forward);
            var up = Direction(rotation * Vector3.up);
            return new ControlPoint { Position = ToSource(position), Forward = forward, Up = up, Left = Num.Vector3.Cross(up, forward) };
        }

        /// <summary>
        /// Converts a VMDL bone attachment transform (imported by VmdlModelImporter.AddAttachments in FBX bone space:
        /// -X = Source Forward, +Y = Source Left, +Z = Source Up) into a Source ControlPoint.
        /// </summary>
        public static ControlPoint ToBoneAttachmentControlPoint(Vector3 position, Quaternion rotation)
        {
            var forward = Direction(rotation * Vector3.left);
            var left = Direction(rotation * Vector3.up);
            var up = Direction(rotation * Vector3.forward);
            return new ControlPoint { Position = ToSource(position), Forward = forward, Left = left, Up = up };
        }

        void LateUpdate()
        {
            int perfTok = Fbt.Core.PerfSpikeTracker.BeginScope(Fbt.Core.PerfScope.VfxStep);
            try
            {
                float dt = Paused ? (stepOnce ? 1f / 60f : 0f) : Mathf.Min(Time.deltaTime, 0.1f) * TimeScale;
                stepOnce = false;
                StepInternal(dt);
            }
            finally
            {
                Fbt.Core.PerfSpikeTracker.EndScope(Fbt.Core.PerfScope.VfxStep, perfTok);
            }
        }

        void StepInternal(float dt)
        {
            if (retiredSheets.Count > 0)
            {
                int nowFrame = Time.frameCount;
                for (int i = retiredSheets.Count - 1; i >= 0; i--)
                {
                    if (nowFrame >= retiredSheets[i].releaseFrame)
                    {
                        DestroySafe(retiredSheets[i].tex);
                        retiredSheets.RemoveAt(i);
                    }
                }
            }
            if (retiredBuffers.Count > 0)
            {
                int nowFrame = Time.frameCount;
                for (int i = retiredBuffers.Count - 1; i >= 0; i--)
                {
                    if (nowFrame >= retiredBuffers[i].releaseFrame)
                    {
                        retiredBuffers[i].buf?.Release();
                        retiredBuffers.RemoveAt(i);
                    }
                }
            }
            if (batches.Count > 0)
            {
                deadCameras.Clear();
                foreach (var kv in batches) if (kv.Key == null) deadCameras.Add(kv.Key);
                for (int i = 0; i < deadCameras.Count; i++) { batches[deadCameras[i]].Release(retiredBuffers); batches.Remove(deadCameras[i]); }
            }

            parallelStep.Clear();
            mainThreadStep.Clear();
            snapshottedModels.Clear();
            snapshotFrame++;

            Camera mainCam = null;
            bool fetchedMainCam = false;
            Vector3 mainCamPos = default;
            RenderView mainStepView = default;
            bool hasMainStepView = false;

            for (int e = effects.Count - 1; e >= 0; e--)
            {
                var effect = effects[e];
                if (effect.Destroyed) { RecycleEffect(effect); effects.RemoveAt(e); continue; }
                if (effect.HasBoundClock && UnitClockResolver != null)
                    effect.TimeScale = UnitClockResolver(effect.ClockUnitId) * effect.ClockMultiplier;
                // CP0 follows the current sword/hit-location pose before particles step.
                if (effect.Attachment != null)
                {
                    bool deferMdx = dt > 0f && effect.TimeScale > 0f && effect.Mdx != null && !effect.Mdx.IsFinished;
                    if (effect.AttachmentPositionOnly)
                    {
                        var worldPos = effect.Attachment.position;
                        if (effect.AttachmentHeightOffset != 0f)
                            worldPos.y += effect.AttachmentHeightOffset;
                        if (effect.AttachmentCameraOffset != 0f)
                        {
                            if (!fetchedMainCam)
                            {
                                mainCam = HudChrome.MainCamera;
                                fetchedMainCam = true;
                                if (mainCam != null) mainCamPos = mainCam.transform.position;
                            }
                            if (mainCam != null) worldPos += (mainCamPos - worldPos).normalized * effect.AttachmentCameraOffset;
                        }
                        if (!effect.HasCachedAttachmentPose || !effect.CachedAttachmentPositionOnly
                            || effect.CachedAttachmentPos.x != worldPos.x || effect.CachedAttachmentPos.y != worldPos.y || effect.CachedAttachmentPos.z != worldPos.z)
                        {
                            effect.CachedAttachmentPos = worldPos;
                            effect.CachedAttachmentPositionOnly = true;
                            effect.HasCachedAttachmentPose = true;
                            var pos = ToSource(worldPos);
                            effect.LastPosition = pos;
                            if (effect.Mdx != null)
                            {
                                if (deferMdx) effect.Mdx.SetPositionDeferred(pos);
                                else effect.Mdx.SetPosition(pos);
                            }
                            else effect.System.SetControlPointPosition(0, pos);
                        }
                    }
                    else
                    {
                        effect.Attachment.GetPositionAndRotation(out var worldPos, out var worldRot);
                        if (!effect.HasCachedAttachmentPose || effect.CachedAttachmentPositionOnly
                            || effect.CachedAttachmentIsBone != effect.AttachmentIsBone
                            || effect.CachedAttachmentPos.x != worldPos.x || effect.CachedAttachmentPos.y != worldPos.y || effect.CachedAttachmentPos.z != worldPos.z
                            || effect.CachedAttachmentRot.x != worldRot.x || effect.CachedAttachmentRot.y != worldRot.y
                            || effect.CachedAttachmentRot.z != worldRot.z || effect.CachedAttachmentRot.w != worldRot.w)
                        {
                            if (effect.Mdx != null)
                            {
                                var cp = effect.AttachmentIsBone
                                    ? ToBoneAttachmentControlPoint(worldPos, worldRot)
                                    : ToControlPoint(worldPos, worldRot);
                                effect.LastPosition = cp.Position;
                                if (deferMdx) effect.Mdx.SetTransformDeferred(in cp);
                                else effect.Mdx.SetTransform(in cp);
                            }
                            else if (effect.AttachmentIsBone) effect.SetBoneAttachmentControlPoint(0, worldPos, worldRot);
                            else effect.SetControlPoint(0, worldPos, worldRot);
                            effect.CachedAttachmentPos = worldPos;
                            effect.CachedAttachmentRot = worldRot;
                            effect.CachedAttachmentIsBone = effect.AttachmentIsBone;
                            effect.CachedAttachmentPositionOnly = false;
                            effect.HasCachedAttachmentPose = true;
                        }
                    }
                }
                if (dt > 0f)
                {
                    if (effect.Mdx != null)
                    {
                        if (effect.Mdx.Definition.HasBillboardedNodes && !effect.Mdx.IsFinished)
                        {
                            if (!fetchedMainCam)
                            {
#if UNITY_EDITOR
                                mainCam = EditorOverrideCamera != null ? EditorOverrideCamera : HudChrome.MainCamera;
#else
                                mainCam = HudChrome.MainCamera;
#endif
                                fetchedMainCam = true;
                                if (mainCam != null) mainCamPos = mainCam.transform.position;
                            }
                            if (mainCam != null)
                            {
                                if (!hasMainStepView)
                                {
                                    mainStepView = CameraView(mainCam);
                                    hasMainStepView = true;
                                }
                                effect.Mdx.SetCamera(in mainStepView);
                            }
                        }
                        parallelStep.Add(effect);
                    }
                    else
                    {
                        var def = effect.System.Definition;
                        if (def.NeedsMainThreadStep) mainThreadStep.Add(effect);
                        else { if (def.UsesControlPointModel) SnapshotBoundModels(effect.System); parallelStep.Add(effect); }
                    }
                }
            }

            if (dt > 0f)
            {
                StepWc3Ribbons(dt);
                RunParallelSteps(dt);

                for (int i = 0; i < snapshottedModels.Count; i++) snapshottedModels[i].EndFrame();
                for (int i = 0; i < mainThreadStep.Count; i++)
                {
                    var ef = mainThreadStep[i];
                    ef.System.Step(dt * ef.TimeScale);
                    if (!ef.System.IsFinished) UpdateBounds(ef);
                }
            }
            else
            {
                SweepDestroyedWc3Ribbons();
            }

            stepVersion++;
            bool depth = false, color = false;
            Plane[] mainPlanes = null;
            bool preparedMainCam = false;
            if (modelDrawer == null || soundPlayer == null || lightPlayer == null) EnsureInitialized();
            modelDrawer.BeginFrame();
            soundPlayer.BeginFrame();
            lightPlayer.BeginFrame();
            for (int e = effects.Count - 1; e >= 0; e--)
            {
                var effect = effects[e];
                if (dt > 0f && effect.Stopped)
                {
                    effect.EndCapElapsed += dt;
                    if (effect.EndCapElapsed >= MaxEndCapDuration) effect.Destroyed = true;
                }
                bool finished = effect.Mdx != null ? effect.Mdx.IsFinished : effect.System.IsFinished;
                if (dt > 0f && finished) effect.Destroyed = true;
                if (effect.Destroyed) { RecycleEffect(effect); effects.RemoveAt(e); continue; }
                if (dt == 0f && !effect.HasBounds) UpdateBounds(effect);
                if (effect.Hidden) continue;
                if (effect.Mdx != null)
                {
                    if (effect.Mdx.Definition.HasSoftFadeMaterial) depth = true;
                    continue;
                }
                var def = effect.System.Definition;
                if (def.TreeWantsSceneDepth || def.TreeWantsSceneColor) Wants(effect.System, ref depth, ref color);
                bool drawLights = def.HasLightRenderer && maxDynamicLights > 0;
                if (def.HasModelRenderer || drawLights)
                {
                    if (!preparedMainCam)
                    {
                        if (!fetchedMainCam)
                        {
#if UNITY_EDITOR
                            mainCam = EditorOverrideCamera != null ? EditorOverrideCamera : HudChrome.MainCamera;
#else
                            mainCam = HudChrome.MainCamera;
#endif
                            fetchedMainCam = true;
                        }
                        preparedMainCam = true;
                        if (mainCam != null)
                        {
                            mainPlanes = GetCameraFrameState(mainCam, out var mainView);
                            modelContext.Camera = mainView;
                        }
                    }
                    if (def.HasModelRenderer) DrawModels(effect, mainPlanes);
                    if (drawLights) DrawLights(effect, mainPlanes);
                }
                if (def.HasSoundRenderer && !effect.MuteSounds) soundPlayer.Update(effect, Paused);
            }
            modelDrawer.EndFrame();
            soundPlayer.EndFrame(Paused);
            lightPlayer.EndFrame(maxDynamicLights);
            WantsSceneDepth = depth;
            WantsSceneColor = color;
        }
    }
}
