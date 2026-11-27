using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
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
    public sealed class VfxPlayer : MonoBehaviour
    {
        /// <summary>A playing effect. Stop() starts its end cap; it is removed once finished.</summary>
        public sealed class Effect
        {
            /// <summary>The root system, for tools that inspect or toggle its children.</summary>
            public readonly ParticleSystem System;
            internal bool Destroyed;
            internal Num.Vector3 BoundsMin, BoundsMax;
            internal bool HasBounds;
            internal Effect(ParticleSystem system) { System = system; }

            public bool IsAlive => !Destroyed;
            // Created by ChatGPT/Codex: effects can follow a moving attack's timeline independently.
            public float TimeScale = 1f;
            // Created by ChatGPT/Codex: sample animated attachments after Unity has evaluated the pose.
            public Transform Attachment;
            /// <summary>True when <see cref="Attachment"/> is an imported VMDL bone child (FBX bone space: -X forward, +Y left, +Z up).</summary>
            public bool AttachmentIsBone;

            /// <summary>Moves a control point (Unity entity space: +Z forward, +Y up); the model bound to it stays.</summary>
            public void SetControlPoint(int index, Vector3 position, Quaternion rotation)
            {
                if (Destroyed) return;
                var cp = ToControlPoint(position, rotation);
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
                if (Destroyed) return;
                var model = modelPrefab != null ? VfxLibrary.ModelOf(modelPrefab) : null;
                var modelObject = model != null && liveInstance != null ? new SceneModelObject(model, liveInstance) : null;
                System.SetControlPointModel(index, model, modelObject);
            }

            public void Stop() { if (!Destroyed) System.EndCap(); }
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
        }

        /// <summary>One draw of one renderer, issued by the render feature in this order.</summary>
        public struct DrawCall
        {
            public Material Material;
            public MaterialPropertyBlock Properties;
            public int VertexCount;
            public int RecordBase;
            internal byte Variant;
            internal bool Static;
        }

        struct FilledDraw
        {
            public ParticleSystem System;
            public SpriteCard Card;
            public int Variant;
            public int LocalStart;
            public int LocalCount;
            public int VertexCount;
            public bool ScreenSpace;
        }

        /// <summary>Array-backed growable list supporting zero-alloc Array.Copy slice merges and direct GraphicsBuffer.SetData.</summary>
        sealed class FastList<T>
        {
            public T[] Items = Array.Empty<T>();
            public int Count;

            public void Clear() => Count = 0;

            public void EnsureCapacity(int needed)
            {
                if (Items.Length >= needed) return;
                int cap = Items.Length == 0 ? 64 : Items.Length * 2;
                while (cap < needed) cap *= 2;
                Array.Resize(ref Items, cap);
            }

            public int AppendFrom(List<T> src)
            {
                int n = src.Count;
                int start = Count;
                EnsureCapacity(start + n);
                src.CopyTo(0, Items, start, n);
                Count = start + n;
                return start;
            }

            public int AppendSlice(FastList<T> src, int srcOffset, int n)
            {
                int start = Count;
                EnsureCapacity(start + n);
                Array.Copy(src.Items, srcOffset, Items, start, n);
                Count = start + n;
                return start;
            }
        }

        /// <summary>Per-effect reusable fill workspace so independent effects can fill in parallel without locking.</summary>
        sealed class EffectFill
        {
            public readonly RenderContext Context = new RenderContext { SheetOf = VfxLibrary.SheetFunc };
            public readonly FastList<CardInstance> Cards = new FastList<CardInstance>();
            public readonly FastList<TrailInstance> Trails = new FastList<TrailInstance>();
            public readonly FastList<RopeVertex> Ropes = new FastList<RopeVertex>();
            public readonly List<CardInstance> TempCards = new List<CardInstance>();
            public readonly List<TrailInstance> TempTrails = new List<TrailInstance>();
            public readonly List<RopeVertex> TempRopes = new List<RopeVertex>();
            public readonly List<FilledDraw> Draws = new List<FilledDraw>();
        }

        struct BatchSlice
        {
            public EffectFill Fill;
            public int LocalStart;
            public int LocalCount;
        }

        sealed class BatchGroup
        {
            public SpriteCard Card;
            public ParticleSystem SampleSystem;
            public int Variant;
            public int TotalVertices;
            public readonly List<BatchSlice> Slices = new List<BatchSlice>();
        }

        sealed class StaticBatchEntry
        {
            public Material Material;
            public MaterialPropertyBlock Block;
            public Texture2D BaseTexture;
            public GraphicsBuffer BoundBuffer;
            public byte Variant;
        }

        /// <summary>Per-camera shared streaming buffers (3 buffers total instead of one per renderer).</summary>
        sealed class CameraBatch
        {
            public GraphicsBuffer CardBuffer, TrailBuffer, RopeBuffer;
            public readonly FastList<CardInstance> Cards = new FastList<CardInstance>();
            public readonly FastList<TrailInstance> Trails = new FastList<TrailInstance>();
            public readonly FastList<RopeVertex> Ropes = new FastList<RopeVertex>();
            public readonly List<MaterialPropertyBlock> WorldBlocks = new List<MaterialPropertyBlock>();
            public readonly List<MaterialPropertyBlock> ScreenBlocks = new List<MaterialPropertyBlock>();
            public readonly Dictionary<SpriteCard, StaticBatchEntry> StaticBlocks = new Dictionary<SpriteCard, StaticBatchEntry>();
            public readonly List<DrawCall> Draws = new List<DrawCall>();

            public MaterialPropertyBlock WorldBlock(int index)
            {
                while (WorldBlocks.Count <= index) WorldBlocks.Add(new MaterialPropertyBlock());
                return WorldBlocks[index];
            }

            public MaterialPropertyBlock ScreenBlock(int index)
            {
                while (ScreenBlocks.Count <= index) ScreenBlocks.Add(new MaterialPropertyBlock());
                return ScreenBlocks[index];
            }

            public void Release()
            {
                CardBuffer?.Release(); CardBuffer = null;
                TrailBuffer?.Release(); TrailBuffer = null;
                RopeBuffer?.Release(); RopeBuffer = null;
                StaticBlocks.Clear();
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
        static readonly int IdRecords = Shader.PropertyToID("_Records");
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

        static VfxPlayer instance;
        VfxModelDrawer modelDrawer;
        readonly RenderContext modelContext = new RenderContext();
        readonly List<Effect> effects = new List<Effect>();
        readonly List<Effect> parallelStep = new List<Effect>();
        readonly List<Effect> mainThreadStep = new List<Effect>();
        readonly List<SceneModelObject> snapshottedModels = new List<SceneModelObject>();
        readonly RenderContext context = new RenderContext();
        readonly Dictionary<Camera, CameraBatch> batches = new Dictionary<Camera, CameraBatch>();
        readonly List<Camera> deadCameras = new List<Camera>();
        readonly Dictionary<(int, int, int, int, int, int), Material> materials = new Dictionary<(int, int, int, int, int, int), Material>();
        readonly List<(float distance, Effect effect)> order = new List<(float, Effect)>();
        readonly List<(Effect effect, float alpha)> visibleEffects = new List<(Effect, float)>();
        readonly List<EffectFill> fillPool = new List<EffectFill>();
        const int MaxPooledPerDef = 48;

        readonly Dictionary<ParticleSystemDefinition, Stack<ParticleSystem>> systemPool = new Dictionary<ParticleSystemDefinition, Stack<ParticleSystem>>();
        readonly HashSet<ParticleSystemDefinition> precachedDefs = new HashSet<ParticleSystemDefinition>();
        readonly Dictionary<SpriteCard, BatchGroup> activeBatchMap = new Dictionary<SpriteCard, BatchGroup>();
        readonly List<BatchGroup> activeBatches = new List<BatchGroup>();
        readonly List<BatchGroup> batchGroupPool = new List<BatchGroup>();
        readonly List<(int effectIndex, FilledDraw draw)> unbatchedDraws = new List<(int, FilledDraw)>();
        readonly Plane[] frustumPlanes = new Plane[6];
        readonly SpritecardUniforms sharedUniforms = new SpritecardUniforms();
        readonly Vector4[] scratchVec4 = new Vector4[TextureLayer.MaxLayers];
        readonly float[] scratchFloat = new float[TextureLayer.MaxLayers];
        Texture2D sheetTexture;
        readonly List<Texture2D> retiredSheets = new List<Texture2D>();
        int sheetVersion = -1;
        int seed = 1;
        int snapshotFrame;

        /// <summary>Preview controls: effect time runs at this rate; paused effects stand still but draw.</summary>
        public static float TimeScale = 1f;
        public static bool Paused;
        static bool stepOnce;

        /// <summary>While paused, advances every effect by one 60 Hz frame.</summary>
        public static void StepFrame() => stepOnce = true;

        /// <summary>Whether a live effect feathers against the scene depth or refracts the scene colour (the feature then asks URP for them).</summary>
        public static bool WantsSceneDepth { get; private set; }
        public static bool WantsSceneColor { get; private set; }

        void Awake()
        {
            instance = this;
            if (spritecardShader == null) spritecardShader = Shader.Find("Fbt/ParticleSpritecard");
            if (modelShader == null) modelShader = Shader.Find("Fbt/ParticleModel");
            context.SheetOf = VfxLibrary.SheetFunc;
            modelDrawer = new VfxModelDrawer(transform, modelShader);
        }

        void OnDestroy()
        {
            modelDrawer?.Dispose();
            foreach (var batch in batches.Values) batch.Release();
            batches.Clear();
            foreach (var mat in materials.Values) if (mat != null) Destroy(mat);
            materials.Clear();
            if (sheetTexture != null) { Destroy(sheetTexture); sheetTexture = null; }
            for (int i = 0; i < retiredSheets.Count; i++) if (retiredSheets[i] != null) Destroy(retiredSheets[i]);
            retiredSheets.Clear();
            systemPool.Clear();
            precachedDefs.Clear();
            if (instance == this) instance = null;
        }

        /// <summary>Preloads an effect tree's definitions, textures, gradients, sprite sheets, materials and one pooled system.</summary>
        public static void Precache(string path)
        {
            if (instance == null || string.IsNullOrEmpty(path)) return;
            instance.PrecacheOne(path);
            instance.UploadSheetCache();
        }

        /// <summary>Preloads a batch of effects (e.g. a hero's loadout) and uploads the sheet cache once at the end.</summary>
        public static void Precache(IEnumerable<string> paths)
        {
            if (instance == null || paths == null) return;
            bool any = false;
            foreach (var path in paths)
            {
                if (string.IsNullOrEmpty(path)) continue;
                instance.PrecacheOne(path);
                any = true;
            }
            if (any) instance.UploadSheetCache();
        }

        void PrecacheOne(string path)
        {
            var def = VfxLibrary.Definition(path);
            if (def == null || !precachedDefs.Add(def)) return;
            PrewarmDefinition(def);
            if (!systemPool.TryGetValue(def, out var pool)) systemPool[def] = pool = new Stack<ParticleSystem>();
            if (pool.Count == 0) pool.Push(new ParticleSystem(def, seed++));
        }

        void PrewarmDefinition(ParticleSystemDefinition def)
        {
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
                        MaterialFor(card.BlendMode, opaque, !card.DisableZBuffering, card.ReverseZBuffering, variant);
                    }
                }
                else if (renderers[i] is RenderModels rm)
                {
                    modelDrawer?.Prewarm(rm);
                }
            }
            for (int i = 0; i < def.Children.Count; i++)
            {
                var c = def.Children[i];
                if (!c.Disabled && c.Definition != null) PrewarmDefinition(c.Definition);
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
            if (MapWorld.Current != null)
                sys.SetGroundHeight(MapWorld.Current.GroundHeightSim);
            effect.System.SetControlPoint(0, boneAttachment ? ToBoneAttachmentControlPoint(position, rotation) : ToControlPoint(position, rotation));
            instance.effects.Add(effect);
            return effect;
        }

        void RecycleEffect(Effect effect)
        {
            var sys = effect.System;
            sys.SetGroundHeight(null);
            if (sys.Definition.NeedsMainThreadStep) modelDrawer.Release(sys);
            sys.ClearControlPointModels();
            if (!systemPool.TryGetValue(sys.Definition, out var pool))
                systemPool[sys.Definition] = pool = new Stack<ParticleSystem>();
            if (pool.Count < MaxPooledPerDef) pool.Push(sys);
        }

        /// <summary>A control point holding raw Source numbers (not a position), as Lua's SetParticleControl(i, Vector(a, b, c)).</summary>
        public static void SetControlPointValue(Effect effect, int index, Vector3 sourceValue)
        {
            if (effect == null || effect.Destroyed) return;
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
            if (retiredSheets.Count > 0)
            {
                for (int i = 0; i < retiredSheets.Count; i++) if (retiredSheets[i] != null) Destroy(retiredSheets[i]);
                retiredSheets.Clear();
            }
            if (batches.Count > 0)
            {
                deadCameras.Clear();
                foreach (var kv in batches) if (kv.Key == null) deadCameras.Add(kv.Key);
                for (int i = 0; i < deadCameras.Count; i++) { batches[deadCameras[i]].Release(); batches.Remove(deadCameras[i]); }
            }

            float dt = Paused ? (stepOnce ? 1f / 60f : 0f) : Mathf.Min(Time.deltaTime, 0.1f) * TimeScale;
            stepOnce = false;
            parallelStep.Clear();
            mainThreadStep.Clear();
            snapshottedModels.Clear();
            snapshotFrame++;

            for (int e = effects.Count - 1; e >= 0; e--)
            {
                var effect = effects[e];
                if (effect.Destroyed)
                {
                    RecycleEffect(effect);
                    effects.RemoveAt(e);
                    continue;
                }
                // Created by ChatGPT/Codex: CP0 follows the current sword/hit-location pose before particles step.
                if (effect.Attachment != null)
                {
                    if (effect.AttachmentIsBone) effect.SetBoneAttachmentControlPoint(0, effect.Attachment.position, effect.Attachment.rotation);
                    else effect.SetControlPoint(0, effect.Attachment.position, effect.Attachment.rotation);
                }
                if (dt > 0f)
                {
                    if (effect.System.Definition.NeedsMainThreadStep) mainThreadStep.Add(effect);
                    else
                    {
                        SnapshotBoundModels(effect.System);
                        parallelStep.Add(effect);
                    }
                }
            }

            if (dt > 0f)
            {
                if (parallelStep.Count >= 4)
                    Parallel.For(0, parallelStep.Count, i => { var ef = parallelStep[i]; ef.System.Step(dt * ef.TimeScale); });
                else
                    for (int i = 0; i < parallelStep.Count; i++) { var ef = parallelStep[i]; ef.System.Step(dt * ef.TimeScale); }

                for (int i = 0; i < snapshottedModels.Count; i++) snapshottedModels[i].EndFrame();
                for (int i = 0; i < mainThreadStep.Count; i++) { var ef = mainThreadStep[i]; ef.System.Step(dt * ef.TimeScale); }
            }

            bool depth = false, color = false;
            Camera mainCam = null;
            bool fetchedCam = false;
            for (int e = effects.Count - 1; e >= 0; e--)
            {
                var effect = effects[e];
                if (dt > 0f && effect.System.IsFinished) effect.Destroyed = true;
                if (effect.Destroyed)
                {
                    RecycleEffect(effect);
                    effects.RemoveAt(e);
                    continue;
                }
                UpdateBounds(effect);
                Wants(effect.System, ref depth, ref color);
                if (effect.System.Definition.NeedsMainThreadStep)
                {
                    if (!fetchedCam) { mainCam = Camera.main; fetchedCam = true; }
                    DrawModels(effect, mainCam);
                }
            }
            WantsSceneDepth = depth;
            WantsSceneColor = color;
        }

        void SnapshotBoundModels(ParticleSystem s)
        {
            int maxCp = s.HighestControlPoint;
            for (int c = 0; c <= maxCp; c++)
            {
                var cp = s.ControlPoint(c);
                if (cp.Model is UnityParticleModel upm) _ = upm.Geometry;
                if (cp.ModelObject is SceneModelObject smo)
                {
                    smo.BeginFrame(snapshotFrame);
                    snapshottedModels.Add(smo);
                }
            }
            for (int i = 0; i < s.Children.Count; i++) SnapshotBoundModels(s.Children[i]);
        }

        /// <summary>Model renderers draw through scene objects (VRF model scene nodes), placed once a frame.</summary>
        void DrawModels(Effect effect, Camera cam)
        {
            float alpha = 1f;
            bool within = true;
            if (cam != null)
            {
                modelContext.Camera = CameraView(cam);
                alpha = DrawAlpha(effect, modelContext.Camera, out within);
            }
            modelContext.EffectAlpha = alpha;
            modelDrawer.Draw(effect.System, modelContext, within);
        }

        static void Wants(ParticleSystem s, ref bool depth, ref bool color)
        {
            var renderers = s.Definition.Renderers;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] is SpriteCard card) { depth |= card.WantsSceneDepth; color |= card.WantsSceneColor; }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++) Wants(children[i], ref depth, ref color);
        }

        /// <summary>Whole-tree particle bounds (positions grown by scaled radii and trail length) for distance fade and frustum culling.</summary>
        static void UpdateBounds(Effect effect)
        {
            float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue, maxZ = float.MinValue;
            bool any = false;
            ExpandBounds(effect.System, ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ, ref any);
            if (!any) { effect.HasBounds = false; return; }
            effect.BoundsMin = new Num.Vector3(minX, minY, minZ);
            effect.BoundsMax = new Num.Vector3(maxX, maxY, maxZ);
            effect.HasBounds = true;
        }

        static void ExpandBounds(ParticleSystem s, ref float minX, ref float minY, ref float minZ, ref float maxX, ref float maxY, ref float maxZ, ref bool any)
        {
            if (s.Disabled) return;
            var b = s.Particles;
            int count = b.Count;
            if (count > 0)
            {
                any = true;
                float rScale = 1f, trailPad = 0f;
                var renderers = s.Definition.Renderers;
                for (int rIdx = 0; rIdx < renderers.Count; rIdx++)
                {
                    if (renderers[rIdx] is FunctionRenderer fr)
                    {
                        float rs = System.MathF.Abs(fr.RadiusScale.Eval(s));
                        if (rs > rScale) rScale = rs;
                        if (fr is RenderTrails tr && tr.MaxLength > trailPad) trailPad = tr.MaxLength;
                    }
                }
                var pos = b.TryVectors(Field.Position); var cPos = b.ConstantVectors[(int)Field.Position];
                var radius = b.TryFloats(Field.Radius); float cRadius = b.ConstantFloats[(int)Field.Radius];
                for (int i = 0; i < count; i++)
                {
                    var p = pos != null ? pos[i] : cPos;
                    float r = System.MathF.Abs(radius != null ? radius[i] : cRadius) * rScale + trailPad;
                    float x0 = p.X - r, y0 = p.Y - r, z0 = p.Z - r;
                    float x1 = p.X + r, y1 = p.Y + r, z1 = p.Z + r;
                    if (x0 < minX) minX = x0; if (y0 < minY) minY = y0; if (z0 < minZ) minZ = z0;
                    if (x1 > maxX) maxX = x1; if (y1 > maxY) maxY = y1; if (z1 > maxZ) maxZ = z1;
                }
            }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++)
                ExpandBounds(children[i], ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ, ref any);
        }

        /// <summary>Uploads per-camera globals once before issuing this camera's draw calls.</summary>
        public static void BindGlobals(RasterCommandBuffer cmd, in CameraGlobals g)
        {
            cmd.SetGlobalVector(IdVfxCameraPosition, g.CameraPosition);
            cmd.SetGlobalVector(IdVfxCameraForward, g.CameraForward);
            cmd.SetGlobalFloat(IdVfxMetersPerUnit, g.MetersPerUnit);
            cmd.SetGlobalFloat(IdVfxScreenSpace, 0f);
            cmd.SetGlobalFloat(IdSheetCacheHeight, g.SheetCacheHeight);
        }

        static void ApplyGlobalShaders(in CameraGlobals g)
        {
            Shader.SetGlobalVector(IdVfxCameraPosition, g.CameraPosition);
            Shader.SetGlobalVector(IdVfxCameraForward, g.CameraForward);
            Shader.SetGlobalFloat(IdVfxMetersPerUnit, g.MetersPerUnit);
            Shader.SetGlobalFloat(IdVfxScreenSpace, 0f);
            if (g.SheetCache != null) Shader.SetGlobalTexture(IdSheetCache, g.SheetCache);
            Shader.SetGlobalFloat(IdSheetCacheHeight, g.SheetCacheHeight);
        }

        /// <summary>
        /// Builds this frame's draws for <paramref name="camera"/>: effects farthest first by their sort
        /// distance (VRF ParticleSceneNode.GetCameraDistance), each system before its children, renderers
        /// in definition order; commutative ADD/LIGHTEN static-uniform renderers are merged across instances;
        /// screen-space effects draw last, over the scene.
        /// </summary>
        public static List<DrawCall> Collect(Camera camera)
        {
            if (instance == null) return null;
            var draws = instance.CollectFor(camera, out var globals);
            ApplyGlobalShaders(globals);
            return draws;
        }

        public static List<DrawCall> Collect(Camera camera, out CameraGlobals globals)
        {
            if (instance == null) { globals = default; return null; }
            return instance.CollectFor(camera, out globals);
        }

        List<DrawCall> CollectFor(Camera camera, out CameraGlobals globals)
        {
            globals = default;
            if (!batches.TryGetValue(camera, out var batch)) batches[camera] = batch = new CameraBatch();
            batch.Draws.Clear();
            if (spritecardShader == null || effects.Count == 0) return batch.Draws;

            var view = CameraView(camera);
            var screenView = RenderView.ScreenSpace(view.WindowSize);
            context.Camera = view;
            GeometryUtility.CalculateFrustumPlanes(camera, frustumPlanes);

            order.Clear();
            for (int i = 0; i < effects.Count; i++)
            {
                var effect = effects[i];
                if (effect.Destroyed || effect.System.Disabled) continue;
                var def = effect.System.Definition;
                if (!def.IsScreenSpaceEffect && !def.InfiniteBounds && effect.HasBounds)
                {
                    var minU = ToUnity(effect.BoundsMin);
                    var maxU = ToUnity(effect.BoundsMax);
                    var bounds = new Bounds((minU + maxU) * 0.5f, maxU - minU);
                    if (!GeometryUtility.TestPlanesAABB(frustumPlanes, bounds)) continue;
                }
                var center = (effect.BoundsMin + effect.BoundsMax) * 0.5f;
                var sortPosition = def.SortOverridePositionControlPoint >= 0
                    ? effect.System.ControlPoint(def.SortOverridePositionControlPoint).Position : center;
                float distance = Mathf.Max(0f, Num.Vector3.Distance(sortPosition, view.Location) + def.DepthSortBias);
                // Screen-space effects draw after the scene (VRF's screen-space layer).
                order.Add((def.IsScreenSpaceEffect ? float.NegativeInfinity : distance, effect));
            }
            order.Sort((a, b) => b.distance.CompareTo(a.distance));

            visibleEffects.Clear();
            for (int i = 0; i < order.Count; i++)
            {
                var effect = order[i].effect;
                float alpha = DrawAlpha(effect, view, out bool within);
                if (!within) continue;
                visibleEffects.Add((effect, alpha));
            }
            if (visibleEffects.Count == 0) return batch.Draws;

            while (fillPool.Count < visibleEffects.Count) fillPool.Add(new EffectFill());
            if (visibleEffects.Count >= 4)
                Parallel.For(0, visibleEffects.Count, e => FillEffect(e, view, screenView));
            else
                for (int e = 0; e < visibleEffects.Count; e++) FillEffect(e, view, screenView);

            batch.Cards.Clear();
            batch.Trails.Clear();
            batch.Ropes.Clear();
            activeBatchMap.Clear();
            for (int i = 0; i < activeBatches.Count; i++)
            {
                activeBatches[i].Slices.Clear();
                batchGroupPool.Add(activeBatches[i]);
            }
            activeBatches.Clear();
            unbatchedDraws.Clear();

            int totalCards = 0, totalTrails = 0, totalRopes = 0;
            for (int e = 0; e < visibleEffects.Count; e++)
            {
                var ef = fillPool[e];
                totalCards += ef.Cards.Count;
                totalTrails += ef.Trails.Count;
                totalRopes += ef.Ropes.Count;
            }
            batch.Cards.EnsureCapacity(totalCards);
            batch.Trails.EnsureCapacity(totalTrails);
            batch.Ropes.EnsureCapacity(totalRopes);

            // Phase 1: Pack non-commutative world-space draws in exact back-to-front order; collect commutative
            // ADD/LIGHTEN static-uniform draws across all effects into Phase 2 so identical bolts merge into 1 draw call.
            // shortcut: batched ADD/LIGHTEN draws render after ALPHA/MOD2X draws so 32+ interleaved lightning bolts batch instead of flushing per bolt.
            int worldDrawIdx = 0, screenDrawIdx = 0;
            bool hasScreenSpace = false;

            for (int e = 0; e < visibleEffects.Count; e++)
            {
                var ef = fillPool[e];
                for (int d = 0; d < ef.Draws.Count; d++)
                {
                    var fd = ef.Draws[d];
                    if (fd.ScreenSpace)
                    {
                        hasScreenSpace = true;
                        unbatchedDraws.Add((e, fd));
                        continue;
                    }
                    if (fd.Card.CanBatch)
                    {
                        if (!activeBatchMap.TryGetValue(fd.Card, out var group))
                        {
                            if (batchGroupPool.Count > 0)
                            {
                                int last = batchGroupPool.Count - 1;
                                group = batchGroupPool[last];
                                batchGroupPool.RemoveAt(last);
                            }
                            else group = new BatchGroup();
                            group.Card = fd.Card;
                            group.SampleSystem = fd.System;
                            group.Variant = fd.Variant;
                            group.TotalVertices = 0;
                            activeBatchMap[fd.Card] = group;
                            activeBatches.Add(group);
                        }
                        group.TotalVertices += fd.VertexCount;
                        group.Slices.Add(new BatchSlice { Fill = ef, LocalStart = fd.LocalStart, LocalCount = fd.LocalCount });
                        continue;
                    }
                    int globalStart = AppendSlice(batch, ef, fd.Variant, fd.LocalStart, fd.LocalCount);
                    if (fd.Card.HasStaticUniforms)
                    {
                        var entry = GetOrCreateStaticBlock(batch, fd.Card, fd.System, fd.Variant);
                        if (entry == null) continue;
                        batch.Draws.Add(new DrawCall { Material = entry.Material, Properties = entry.Block, VertexCount = fd.VertexCount, RecordBase = globalStart, Variant = (byte)fd.Variant, Static = true });
                        continue;
                    }
                    context.EffectAlpha = visibleEffects[e].alpha;
                    context.ScreenSpaceView = null;
                    var u = sharedUniforms;
                    fd.Card.Uniforms(fd.System, context, u);
                    var p = batch.WorldBlock(worldDrawIdx);
                    if (!BindLayers(p, fd.Card)) continue;
                    SetUniforms(p, u);
                    batch.Draws.Add(new DrawCall { Material = MaterialFor(u, fd.Variant), Properties = p, VertexCount = fd.VertexCount, RecordBase = globalStart, Variant = (byte)fd.Variant });
                    worldDrawIdx++;
                }
            }

            // Phase 2: Emit batched commutative ADD/LIGHTEN draws (1 DrawCall per SpriteCard, preserving first-seen order).
            for (int g = 0; g < activeBatches.Count; g++)
            {
                var group = activeBatches[g];
                int globalStart = GroupStart(batch, group.Variant);
                for (int s = 0; s < group.Slices.Count; s++)
                {
                    var sl = group.Slices[s];
                    AppendSlice(batch, sl.Fill, group.Variant, sl.LocalStart, sl.LocalCount);
                }
                var entry = GetOrCreateStaticBlock(batch, group.Card, group.SampleSystem, group.Variant);
                if (entry != null)
                    batch.Draws.Add(new DrawCall { Material = entry.Material, Properties = entry.Block, VertexCount = group.TotalVertices, RecordBase = globalStart, Variant = (byte)group.Variant, Static = true });
            }

            var screenCamPos = new Vector4(screenView.Location.X, screenView.Location.Y, screenView.Location.Z, 0f);
            var screenCamFwd = new Vector4(screenView.Forward.X, screenView.Forward.Y, screenView.Forward.Z, 0f);
            Matrix4x4 screenViewProj = default;
            bool screenProjReady = false;

            // Phase 3: Screen-space effects last, over the scene.
            if (hasScreenSpace)
            {
                for (int i = 0; i < unbatchedDraws.Count; i++)
                {
                    var (e, fd) = unbatchedDraws[i];
                    var ef = fillPool[e];
                    int globalStart = AppendSlice(batch, ef, fd.Variant, fd.LocalStart, fd.LocalCount);
                    context.EffectAlpha = visibleEffects[e].alpha;
                    context.ScreenSpaceView = screenView;
                    var u = sharedUniforms;
                    fd.Card.Uniforms(fd.System, context, u);
                    var p = batch.ScreenBlock(screenDrawIdx);
                    if (!BindLayers(p, fd.Card)) continue;
                    SetUniforms(p, u);
                    if (!screenProjReady)
                    {
                        var size = RenderView.ScreenSpaceSize(screenView.WindowSize);
                        var viewMatrix = new Matrix4x4(new Vector4(-1f, 0f, 0f, 0f), new Vector4(0f, -1f, 0f, 0f), new Vector4(0f, 0f, 1f, 0f), new Vector4(0f, 0f, 0f, 1f));
                        var projection = Matrix4x4.Ortho(-size.X / 2f, size.X / 2f, -size.Y / 2f, size.Y / 2f, -100f, 100f);
                        screenViewProj = GL.GetGPUProjectionMatrix(projection, false) * viewMatrix;
                        screenProjReady = true;
                    }
                    p.SetVector(IdVfxCameraPosition, screenCamPos);
                    p.SetVector(IdVfxCameraForward, screenCamFwd);
                    p.SetFloat(IdVfxScreenSpace, 1f);
                    p.SetMatrix(IdVfxScreenViewProj, screenViewProj);
                    batch.Draws.Add(new DrawCall { Material = MaterialFor(u, fd.Variant), Properties = p, VertexCount = fd.VertexCount, RecordBase = globalStart, Variant = (byte)fd.Variant });
                    screenDrawIdx++;
                }
            }

            bool cardChanged = Upload(ref batch.CardBuffer, batch.Cards, CardStride);
            bool trailChanged = Upload(ref batch.TrailBuffer, batch.Trails, TrailStride);
            bool ropeChanged = Upload(ref batch.RopeBuffer, batch.Ropes, RopeStride);
            bool sheetChanged = UploadSheetCache();

            // Rebind cached static blocks when a GraphicsBuffer or sheetTexture was created or grew; dynamic draws bind every frame.
            if (cardChanged || trailChanged || ropeChanged || sheetChanged)
            {
                foreach (var entry in batch.StaticBlocks.Values)
                {
                    var buf = entry.Variant == 1 ? batch.CardBuffer : entry.Variant == 2 ? batch.TrailBuffer : batch.RopeBuffer;
                    if (buf != null && !ReferenceEquals(entry.BoundBuffer, buf))
                    {
                        entry.Block.SetBuffer(IdRecords, buf);
                        entry.BoundBuffer = buf;
                    }
                    if (sheetTexture != null) entry.Block.SetTexture(IdSheetCache, sheetTexture);
                }
            }
            for (int i = 0; i < batch.Draws.Count; i++)
            {
                var d = batch.Draws[i];
                if (d.Static) continue;
                var buf = d.Variant == 1 ? batch.CardBuffer : d.Variant == 2 ? batch.TrailBuffer : batch.RopeBuffer;
                d.Properties.SetBuffer(IdRecords, buf);
                if (sheetTexture != null) d.Properties.SetTexture(IdSheetCache, sheetTexture);
            }

            globals = new CameraGlobals
            {
                CameraPosition = new Vector4(view.Location.X, view.Location.Y, view.Location.Z, 0f),
                CameraForward = new Vector4(view.Forward.X, view.Forward.Y, view.Forward.Z, 0f),
                MetersPerUnit = WorldScale.MetersPerUnit,
                SheetCache = sheetTexture,
                SheetCacheHeight = sheetTexture != null ? sheetTexture.height : 1f,
            };
            return batch.Draws;
        }

        static int GroupStart(CameraBatch batch, int variant) =>
            variant == 1 ? batch.Cards.Count : variant == 2 ? batch.Trails.Count : batch.Ropes.Count;

        static int AppendSlice(CameraBatch batch, EffectFill ef, int variant, int localStart, int localCount) =>
            variant == 1 ? batch.Cards.AppendSlice(ef.Cards, localStart, localCount)
            : variant == 2 ? batch.Trails.AppendSlice(ef.Trails, localStart, localCount)
            : batch.Ropes.AppendSlice(ef.Ropes, localStart, localCount);

        void FillEffect(int index, in RenderView view, in RenderView screenView)
        {
            var (effect, alpha) = visibleEffects[index];
            var ef = fillPool[index];
            ef.Cards.Clear();
            ef.Trails.Clear();
            ef.Ropes.Clear();
            ef.Draws.Clear();
            ef.Context.Camera = view;
            ef.Context.EffectAlpha = alpha;
            FillSystem(effect.System, ef, screenView);
        }

        static void FillSystem(ParticleSystem s, EffectFill ef, in RenderView screenView)
        {
            if (s.Disabled) return;
            bool screenSpace = s.Definition.IsScreenSpaceEffect;
            ef.Context.ScreenSpaceView = screenSpace ? screenView : (RenderView?)null;
            var renderers = s.Definition.Renderers;
            for (int i = 0; i < renderers.Count; i++)
            {
                if (!(renderers[i] is SpriteCard card) || !card.Draws(s)) continue;
                switch (card)
                {
                    case RenderSprites sprites:
                        sprites.Fill(s, ef.Context, ef.TempCards);
                        if (ef.TempCards.Count > 0)
                        {
                            int count = ef.TempCards.Count;
                            int start = ef.Cards.AppendFrom(ef.TempCards);
                            ef.Draws.Add(new FilledDraw { System = s, Card = card, Variant = 1, LocalStart = start, LocalCount = count, VertexCount = count * 6, ScreenSpace = screenSpace });
                        }
                        break;
                    case RenderTrails trails:
                        trails.Fill(s, ef.Context, ef.TempTrails);
                        if (ef.TempTrails.Count > 0)
                        {
                            int count = ef.TempTrails.Count;
                            int start = ef.Trails.AppendFrom(ef.TempTrails);
                            ef.Draws.Add(new FilledDraw { System = s, Card = card, Variant = 2, LocalStart = start, LocalCount = count, VertexCount = count * 6, ScreenSpace = screenSpace });
                        }
                        break;
                    case RenderRopes ropes:
                        ropes.Fill(s, ef.Context, ef.TempRopes);
                        if (ef.TempRopes.Count > 0)
                        {
                            int count = ef.TempRopes.Count;
                            int start = ef.Ropes.AppendFrom(ef.TempRopes);
                            ef.Draws.Add(new FilledDraw { System = s, Card = card, Variant = 0, LocalStart = start, LocalCount = count, VertexCount = count / 4 * 6, ScreenSpace = screenSpace });
                        }
                        break;
                }
            }
            var children = s.Children;
            for (int i = 0; i < children.Count; i++) FillSystem(children[i], ef, screenView);
        }

        /// <summary>VRF ParticleSceneNode.IsWithinDrawDistance and GetDistanceFade, by the root's settings and bounds.</summary>
        static float DrawAlpha(Effect effect, in RenderView view, out bool within)
        {
            var def = effect.System.Definition;
            within = true;
            if (def.IsScreenSpaceEffect || def.InfiniteBounds || !effect.HasBounds) return 1f;
            var nearest = Num.Vector3.Clamp(view.Location, effect.BoundsMin, effect.BoundsMax);
            float d2 = Num.Vector3.DistanceSquared(nearest, view.Location);
            if (def.MaxDrawDistanceSquared != float.MaxValue && d2 >= def.MaxDrawDistanceSquared) { within = false; return 0f; }
            if (def.StartFadeDistanceSquared == float.MaxValue || d2 <= def.StartFadeDistanceSquared) return 1f;
            return 1f - Mathf.Clamp01((d2 - def.StartFadeDistanceSquared) / (def.MaxDrawDistanceSquared - def.StartFadeDistanceSquared));
        }

        static RenderView CameraView(Camera camera) => new RenderView
        {
            Location = ToSource(camera.transform.position),
            Forward = Direction(camera.transform.forward),
            Right = Direction(camera.transform.right),
            Up = Direction(camera.transform.up),
            ProjectionM22 = camera.projectionMatrix.m11,
            WindowSize = new Num.Vector2(camera.pixelWidth, camera.pixelHeight),
        };

        StaticBatchEntry GetOrCreateStaticBlock(CameraBatch batch, SpriteCard card, ParticleSystem sampleSystem, int variant)
        {
            if (batch.StaticBlocks.TryGetValue(card, out var entry) && entry.BaseTexture != null)
                return entry;
            var baseTex = VfxLibrary.LayerTexture(card.Layers[0]);
            if (baseTex == null) return null;
            context.EffectAlpha = 1f;
            context.ScreenSpaceView = null;
            var u = sharedUniforms;
            card.Uniforms(sampleSystem, context, u);
            var p = entry?.Block ?? new MaterialPropertyBlock();
            if (!BindLayers(p, card)) return null;
            SetUniforms(p, u);
            if (entry == null) entry = new StaticBatchEntry { Block = p };
            entry.Material = MaterialFor(u, variant);
            entry.BaseTexture = baseTex;
            entry.Variant = (byte)variant;
            var existingBuf = variant == 1 ? batch.CardBuffer : variant == 2 ? batch.TrailBuffer : batch.RopeBuffer;
            if (existingBuf != null)
            {
                entry.Block.SetBuffer(IdRecords, existingBuf);
                entry.BoundBuffer = existingBuf;
            }
            else entry.BoundBuffer = null;
            if (sheetTexture != null) entry.Block.SetTexture(IdSheetCache, sheetTexture);
            batch.StaticBlocks[card] = entry;
            return entry;
        }

        static bool Upload<T>(ref GraphicsBuffer buffer, FastList<T> records, int stride) where T : struct
        {
            if (records.Count == 0) return false;
            bool reallocated = false;
            if (buffer == null || buffer.count < records.Count || buffer.stride != stride)
            {
                buffer?.Release();
                buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Mathf.NextPowerOfTwo(Mathf.Max(records.Count, 256)), stride);
                reallocated = true;
            }
            buffer.SetData(records.Items, 0, 0, records.Count);
            return reallocated;
        }

        /// <summary>Binds each layer's texture; false when the base texture is missing (nothing to draw).</summary>
        static bool BindLayers(MaterialPropertyBlock p, SpriteCard card)
        {
            var layers = card.Layers;
            for (int l = 0; l < TextureLayer.MaxLayers; l++)
            {
                Texture t = Texture2D.whiteTexture;
                if (l < layers.Length)
                {
                    var found = VfxLibrary.LayerTexture(layers[l]);
                    if (found == null && l == 0) return false;
                    if (found != null) t = found;
                }
                p.SetTexture(LayerTextureIds[l], t);
            }
            return true;
        }

        void SetUniforms(MaterialPropertyBlock p, SpritecardUniforms u)
        {
            static float B(bool b) => b ? 1f : 0f;
            static Vector4 V(Num.Vector2 v) => new Vector4(v.X, v.Y, 0f, 0f);
            static Vector4 V3(Num.Vector3 v) => new Vector4(v.X, v.Y, v.Z, 0f);
            static Vector4 V4(Num.Vector4 v) => new Vector4(v.X, v.Y, v.Z, v.W);
            var v4 = scratchVec4;
            var f = scratchFloat;
            p.SetFloat(IdGammaCorrectVertexColors, B(u.uGammaCorrectVertexColors));
            p.SetFloat(IdDepthBias, u.uDepthBias);
            p.SetFloat(IdSizeClampAndFade, B(u.uSizeClampAndFade));
            p.SetVector(IdSizeBounds, V4(u.uSizeBounds));
            p.SetFloat(IdViewAngleFade, B(u.uViewAngleFade));
            p.SetVector(IdViewAngleFadeDots, V(u.uViewAngleFadeDots));
            p.SetVector(IdCenterOffset, V(u.uCenterOffset));
            p.SetVector(IdRopeVMapping, V(u.uRopeVMapping));
            p.SetFloat(IdClampV, B(u.uClampV));
            for (int l = 0; l < v4.Length; l++) v4[l] = V4(u.uLayerUvScaleOffset[l]);
            p.SetVectorArray(IdLayerUvScaleOffset, v4);
            p.SetFloatArray(IdLayerUvRotation, u.uLayerUvRotation);
            for (int l = 0; l < v4.Length; l++) v4[l] = V4(u.uLayerModesA[l]);
            p.SetVectorArray(IdLayerModesA, v4);
            for (int l = 0; l < v4.Length; l++) v4[l] = V4(u.uLayerModesB[l]);
            p.SetVectorArray(IdLayerModesB, v4);
            for (int l = 0; l < f.Length; l++) f[l] = B(u.uLayerLookup[l]);
            p.SetFloatArray(IdLayerLookup, f);
            p.SetFloat(IdAnyLayerHasSheet, B(u.uAnyLayerHasSheet));
            p.SetFloat(IdAlphaReferenceMode, u.uAlphaReferenceMode);
            p.SetFloat(IdAlphaRefWindowMode, u.uAlphaRefWindowMode);
            p.SetFloat(IdAlphaReference, B(u.uAlphaReference));
            for (int l = 0; l < v4.Length; l++) v4[l] = V(u.uLayerSheet[l]);
            p.SetVectorArray(IdLayerSheet, v4);
            p.SetVector(IdFrameZoom, V(u.uFrameZoom));
            p.SetFloat(IdAnimationRate, u.uAnimationRate);
            p.SetFloat(IdAnimateInFps, B(u.uAnimateInFps));
            p.SetFloat(IdCropFrames, B(u.uCropFrames));
            p.SetVector(IdTrailHeadColorScale, V3(u.uTrailHeadColorScale));
            p.SetVector(IdTrailTailColorScale, V3(u.uTrailTailColorScale));

            p.SetFloat(IdBlendMode, (int)u.BlendMode);
            p.SetFloat(IdOverbrightFactor, u.uOverbrightFactor);
            p.SetFloat(IdAddSelfAmount, u.uAddSelfAmount);
            p.SetFloat(IdDiffuseAmount, u.uDiffuseAmount);
            p.SetFloat(IdSelfIllumAmount, u.uSelfIllumAmount);
            p.SetFloat(IdDesaturation, u.uDesaturation);
            p.SetFloat(IdBlendFrames, B(u.uBlendFrames));
            p.SetFloat(IdMaxLuminanceFrameBlend, B(u.uMaxLuminanceFrameBlend));
            p.SetFloat(IdLightingMode, u.uLightingMode);
            p.SetVector(IdHsvShift, V3(u.uHsvShift));
            p.SetVector(IdAlphaRemap, V(u.uAlphaRemap));
            p.SetVector(IdEdgeSoftness, V(u.uEdgeSoftness));
            p.SetFloat(IdOutline, B(u.uOutline));
            p.SetVector(IdOutlineColor, V4(u.uOutlineColor));
            p.SetVector(IdOutlineRanges, V4(u.uOutlineRanges));
            p.SetFloat(IdFeathering, B(u.uFeathering));
            p.SetVector(IdFeatheringRange, V(u.uFeatheringRange));
            p.SetFloat(IdFeatheringFilter, u.uFeatheringFilter);
            p.SetFloat(IdFogParticles, B(u.uFogParticles));
            p.SetFloat(IdSaturateColor, B(u.uSaturateColor));
            p.SetFloat(IdUnsignedBlendAlpha, B(u.uUnsignedBlendAlpha));
            p.SetFloat(IdClampLayers, B(u.uClampLayers));
            p.SetVector(IdAlphaReferenceOpaque, V(u.uAlphaReferenceOpaque));
            p.SetVector(IdAlphaReferenceSoftness, V(u.uAlphaReferenceSoftness));
            p.SetFloat(IdRefract, B(u.uRefract));
            p.SetFloat(IdRefractAmount, u.uRefractAmount);
            p.SetFloat(IdRefractBlurRadius, u.uRefractBlurRadius);
            p.SetFloat(IdRefractBlurBox, B(u.uRefractBlurBox));
            p.SetFloat(IdRefractSolid, B(u.uRefractSolid));
            p.SetFloat(IdLayerCount, u.uLayerCount);
            for (int l = 0; l < f.Length; l++) f[l] = u.uLayerChannels[l];
            p.SetFloatArray(IdLayerChannels, f);
            for (int l = 0; l < f.Length; l++) f[l] = u.uLayerBlendMode[l];
            p.SetFloatArray(IdLayerBlendMode, f);
            for (int l = 0; l < f.Length; l++) f[l] = u.uLayerEffectMode[l];
            p.SetFloatArray(IdLayerEffectMode, f);
            p.SetFloatArray(IdLayerBlend, u.uLayerBlend);
            p.SetFloatArray(IdLayerDistortion, u.uLayerDistortion);
            p.SetFloatArray(IdLayerZoomScale, u.uLayerZoomScale);
            for (int l = 0; l < f.Length; l++) f[l] = B(u.uLayerRaw[l]);
            p.SetFloatArray(IdLayerRaw, f);
            for (int l = 0; l < f.Length; l++) f[l] = B(u.uLayerClamp[l]);
            p.SetFloatArray(IdLayerClamp, f);
        }

        bool UploadSheetCache()
        {
            var cache = context.Sheets;
            int height = Mathf.Max(1, cache.Height);
            bool reallocated = false;
            if (sheetTexture == null || sheetTexture.height != height)
            {
                // Defer destruction until next LateUpdate so earlier cameras' RenderGraph passes keep reading their recorded sheet.
                if (sheetTexture != null) retiredSheets.Add(sheetTexture);
                sheetTexture = new Texture2D(SheetCache.Columns, height, GraphicsFormat.R16G16B16A16_UNorm, TextureCreationFlags.None)
                {
                    filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "VFX sheet cache",
                };
                Shader.SetGlobalTexture(IdSheetCache, sheetTexture);
                sheetVersion = -1;
                reallocated = true;
            }
            if (sheetVersion == cache.Version || cache.Height == 0) return reallocated;
            sheetTexture.SetPixelData(cache.Texels, 0);
            sheetTexture.Apply(false);
            sheetVersion = cache.Version;
            return reallocated;
        }

        /// <summary>VRF SpritecardStateScope: blend by output mode, depth by the z buffering settings, both faces.</summary>
        Material MaterialFor(SpritecardUniforms u, int variant) =>
            MaterialFor(u.BlendMode, u.Opaque, u.DepthTest, u.ReverseDepthTest, variant);

        Material MaterialFor(ParticleBlendMode blendMode, bool opaque, bool depthTest, bool reverseDepthTest, int variant)
        {
            UnityEngine.Rendering.BlendMode src, dst;
            var op = UnityEngine.Rendering.BlendOp.Add;
            if (opaque) { src = UnityEngine.Rendering.BlendMode.One; dst = UnityEngine.Rendering.BlendMode.Zero; }
            else if (blendMode == ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_MOD2X) { src = UnityEngine.Rendering.BlendMode.DstColor; dst = UnityEngine.Rendering.BlendMode.SrcColor; }
            else if (blendMode == ParticleBlendMode.PARTICLE_OUTPUT_BLEND_MODE_LIGHTEN) { src = dst = UnityEngine.Rendering.BlendMode.One; op = UnityEngine.Rendering.BlendOp.Max; }
            else { src = UnityEngine.Rendering.BlendMode.One; dst = UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha; }
            var ztest = !depthTest ? UnityEngine.Rendering.CompareFunction.Always
                : reverseDepthTest ? UnityEngine.Rendering.CompareFunction.Greater : UnityEngine.Rendering.CompareFunction.LessEqual;
            int zwrite = opaque ? 1 : 0;
            var key = ((int)src, (int)dst, (int)op, (int)ztest, zwrite, variant);
            if (materials.TryGetValue(key, out var m)) return m;
            m = new Material(spritecardShader) { name = "VFX spritecard" };
            m.SetFloat("_SrcBlend", (float)src);
            m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat("_BlendOp", (float)op);
            m.SetFloat("_ZTest", (float)ztest);
            m.SetFloat("_ZWrite", zwrite);
            if (variant == 1) m.EnableKeyword("INSTANCED_CARD");
            else if (variant == 2) m.EnableKeyword("INSTANCED_TRAIL");
            return materials[key] = m;
        }
    }
}
