using System.Collections.Generic;
using Fbt.Vfx;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class VfxPlayer
    {
        internal enum GpuWarmupKind : byte
        {
            Mesh = 0,
            Spritecard = 1,
            Wc3Mdx = 2,
            Projected = 3,
        }

        internal struct GpuWarmupItem
        {
            public Material Material;
            public GpuWarmupKind Kind;
            public bool WantsSceneColor;
        }

        internal struct GpuWarmupResources
        {
            public Mesh DegenerateMesh;
            public Texture2D SheetFallback;
            public GraphicsBuffer CardBuffer;
            public GraphicsBuffer TrailBuffer;
            public GraphicsBuffer RopeBuffer;
            public GraphicsBuffer Wc3Buffer;
            public GraphicsBuffer DecalBuffer;
            public bool WantsSceneColor;
        }

        static bool warmupTagsInitialized;
        static ShaderTagId tagLightMode;
        static ShaderTagId tagShadowCaster;
        static ShaderTagId tagDepthOnly;
        static ShaderTagId tagDepthNormals;
        static ShaderTagId tagDepthNormalsOnly;
        static ShaderTagId tagMeta;
        static ShaderTagId tagMotionVectors;
        static ShaderTagId tagSceneSelection;
        static ShaderTagId tagScenePicking;
        static ShaderTagId tagGBuffer;
        static ShaderTagId tagUniversal2D;

        static void EnsureWarmupTagIds()
        {
            if (warmupTagsInitialized) return;
            warmupTagsInitialized = true;
            tagLightMode = new ShaderTagId("LightMode");
            tagShadowCaster = new ShaderTagId("ShadowCaster");
            tagDepthOnly = new ShaderTagId("DepthOnly");
            tagDepthNormals = new ShaderTagId("DepthNormals");
            tagDepthNormalsOnly = new ShaderTagId("DepthNormalsOnly");
            tagMeta = new ShaderTagId("Meta");
            tagMotionVectors = new ShaderTagId("MotionVectors");
            tagSceneSelection = new ShaderTagId("SceneSelectionPass");
            tagScenePicking = new ShaderTagId("ScenePickingPass");
            tagGBuffer = new ShaderTagId("UniversalGBuffer");
            tagUniversal2D = new ShaderTagId("Universal2D");
        }

        static readonly HashSet<Material> gpuWarmedMaterials = new HashSet<Material>();
        static readonly Queue<GpuWarmupItem> pendingGpuWarmups = new Queue<GpuWarmupItem>(64);
        static int pendingWarmupColorCount;

        static int gpuWarmupBudgetPerFrame = 4;

        /// <summary>Maximum materials compiled per frame in the URP GPU warmup pass (higher during Lobby/Draft/BuyPhase, lower during combat).</summary>
        internal static int GpuWarmupBudgetPerFrame
        {
            get => gpuWarmupBudgetPerFrame;
            set => gpuWarmupBudgetPerFrame = Mathf.Clamp(value, 1, 16);
        }

        internal static bool IsReady => instance != null;
        public static bool HasPendingGpuWarmup => instance != null && pendingGpuWarmups.Count > 0;
        internal static bool PendingWarmupWantsSceneColor => pendingWarmupColorCount > 0;
        internal static int PendingGpuWarmupCount => pendingGpuWarmups.Count;

        internal static bool NextWarmupBatchWantsSceneColor
        {
            get
            {
                if (pendingWarmupColorCount <= 0 || pendingGpuWarmups.Count == 0) return false;
                int counted = 0;
                int budget = gpuWarmupBudgetPerFrame;
                foreach (var item in pendingGpuWarmups)
                {
                    if (item.Material == null || item.Material.shader == null || !item.Material.shader.isSupported)
                        continue;
                    if (item.WantsSceneColor) return true;
                    if (++counted >= budget) break;
                }
                return false;
            }
        }

        Mesh warmupDegenerateMesh;
        GraphicsBuffer warmupCardBuffer;
        GraphicsBuffer warmupTrailBuffer;
        GraphicsBuffer warmupRopeBuffer;
        GraphicsBuffer warmupWc3Buffer;
        GraphicsBuffer warmupDecalBuffer;
        readonly List<GpuWarmupItem> activeWarmupBatch = new List<GpuWarmupItem>(16);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetGpuWarmupStatics()
        {
            warmupTagsInitialized = false;
            gpuWarmedMaterials.Clear();
            pendingGpuWarmups.Clear();
            pendingWarmupColorCount = 0;
            gpuWarmupBudgetPerFrame = 4;
        }

        /// <summary>Queues a standard Mesh material for incremental DX12 PSO warmup on the active URP render target.</summary>
        public static void EnqueueMaterialWarmup(Material material)
        {
            EnqueueGpuWarmupInternal(material, GpuWarmupKind.Mesh);
        }

        internal static void EnqueueProceduralWarmup(Material material, GpuWarmupKind kind)
        {
            EnqueueGpuWarmupInternal(material, kind);
        }

        static void EnqueueGpuWarmupInternal(Material material, GpuWarmupKind kind)
        {
            if (material == null) return;
            if (!gpuWarmedMaterials.Add(material)) return;
            bool wantsColor = kind == GpuWarmupKind.Spritecard && !material.IsKeywordEnabled("SIMPLE_CARD");
            if (wantsColor)
                pendingWarmupColorCount++;
            pendingGpuWarmups.Enqueue(new GpuWarmupItem { Material = material, Kind = kind, WantsSceneColor = wantsColor });
        }

        internal static void ClearGpuWarmupForTests()
        {
            gpuWarmedMaterials.Clear();
            pendingGpuWarmups.Clear();
            pendingWarmupColorCount = 0;
        }

        /// <summary>
        /// Preloads a single effect without forcing a sheet cache upload or camera batch resize on every call.
        /// Call <see cref="FlushPrecacheBatch"/> once at the end of an incremental precache frame.
        /// </summary>
        internal static bool PrecacheOneIncremental(string path, int count = 2)
        {
            if (instance == null || string.IsNullOrEmpty(path) || count <= 0) return false;
            instance.PrecacheOne(path, count);
            return true;
        }

        internal static void FlushPrecacheBatch(bool heavyBurst = false)
        {
            if (instance == null) return;
            instance.UploadSheetCache();
            instance.PrewarmMainCameraBatch(heavyBurst);
        }

        void EnsureGpuWarmupResources()
        {
            if (warmupDegenerateMesh == null)
            {
                var m = new Mesh { name = "VfxGpuWarmupDegenerate", hideFlags = HideFlags.HideAndDontSave };
                m.vertices = new[] { Vector3.zero, Vector3.zero, Vector3.zero };
                m.normals = new[] { Vector3.up, Vector3.up, Vector3.up };
                m.tangents = new[] { new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f) };
                m.uv = new[] { Vector2.zero, Vector2.zero, Vector2.zero };
                m.uv2 = new[] { Vector2.zero, Vector2.zero, Vector2.zero };
                m.colors = new[] { Color.white, Color.white, Color.white };
                m.triangles = new[] { 0, 1, 2 };
                m.bounds = new Bounds(Vector3.zero, Vector3.one);
                warmupDegenerateMesh = m;
            }
            if (sheetTexture == null)
                Shader.SetGlobalTexture(IdSheetCache, Texture2D.blackTexture);
            if (warmupCardBuffer == null)
            {
                warmupCardBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 4, CardStride);
                warmupCardBuffer.SetData(new CardInstance[4]);
            }
            if (warmupTrailBuffer == null)
            {
                warmupTrailBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 4, TrailStride);
                warmupTrailBuffer.SetData(new TrailInstance[4]);
            }
            if (warmupRopeBuffer == null)
            {
                warmupRopeBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 4, RopeStride);
                warmupRopeBuffer.SetData(new RopeVertex[4]);
            }
            if (warmupWc3Buffer == null)
            {
                warmupWc3Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 4, Wc3Stride);
                warmupWc3Buffer.SetData(new Wc3Vertex[4]);
            }
            if (warmupDecalBuffer == null)
            {
                warmupDecalBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 4, ProjectedStride);
                warmupDecalBuffer.SetData(new ProjectedDecalRecord[4]);
            }
        }

        void DisposeGpuWarmup()
        {
            if (warmupDegenerateMesh != null) { DestroySafe(warmupDegenerateMesh); warmupDegenerateMesh = null; }
            warmupCardBuffer?.Release(); warmupCardBuffer = null;
            warmupTrailBuffer?.Release(); warmupTrailBuffer = null;
            warmupRopeBuffer?.Release(); warmupRopeBuffer = null;
            warmupWc3Buffer?.Release(); warmupWc3Buffer = null;
            warmupDecalBuffer?.Release(); warmupDecalBuffer = null;
            activeWarmupBatch.Clear();

            // Prune destroyed Unity Materials so a reloaded scene can warm fresh ones cleanly.
            gpuWarmedMaterials.RemoveWhere(m => m == null);
            int remaining = pendingGpuWarmups.Count;
            pendingWarmupColorCount = 0;
            for (int i = 0; i < remaining; i++)
            {
                var item = pendingGpuWarmups.Dequeue();
                if (item.Material == null) continue;
                if (item.WantsSceneColor)
                    pendingWarmupColorCount++;
                pendingGpuWarmups.Enqueue(item);
            }
        }

        internal static List<GpuWarmupItem> TakeGpuWarmupBatch(out GpuWarmupResources resources)
        {
            resources = default;
            if (instance == null || pendingGpuWarmups.Count == 0) return null;

            instance.activeWarmupBatch.Clear();
            int budget = gpuWarmupBudgetPerFrame;
            bool batchWantsColor = false;
            while (instance.activeWarmupBatch.Count < budget && pendingGpuWarmups.Count > 0)
            {
                var item = pendingGpuWarmups.Dequeue();
                if (item.WantsSceneColor)
                    pendingWarmupColorCount = Mathf.Max(0, pendingWarmupColorCount - 1);
                if (item.Material == null || item.Material.shader == null || !item.Material.shader.isSupported)
                    continue;
                if (item.WantsSceneColor) batchWantsColor = true;
                instance.activeWarmupBatch.Add(item);
            }

            if (instance.activeWarmupBatch.Count == 0) return null;
            instance.EnsureGpuWarmupResources();
            resources = new GpuWarmupResources
            {
                DegenerateMesh = instance.warmupDegenerateMesh,
                SheetFallback = instance.sheetTexture != null ? instance.sheetTexture : Texture2D.blackTexture,
                CardBuffer = instance.warmupCardBuffer,
                TrailBuffer = instance.warmupTrailBuffer,
                RopeBuffer = instance.warmupRopeBuffer,
                Wc3Buffer = instance.warmupWc3Buffer,
                DecalBuffer = instance.warmupDecalBuffer,
                WantsSceneColor = batchWantsColor,
            };
            return instance.activeWarmupBatch;
        }

        internal static void IssueGpuWarmupDraws(RasterCommandBuffer cmd, List<GpuWarmupItem> batch, in GpuWarmupResources res)
        {
            if (batch == null || batch.Count == 0) return;

            bool boundProcedural = false;
            for (int i = 0; i < batch.Count; i++)
            {
                var item = batch[i];
                var mat = item.Material;
                if (mat == null || mat.shader == null || !mat.shader.isSupported) continue;

                if (item.Kind == GpuWarmupKind.Mesh)
                {
                    if (res.DegenerateMesh == null) continue;
                    var shader = mat.shader;
                    int passCount = mat.passCount;
                    for (int p = 0; p < passCount; p++)
                    {
                        if (!IsForwardWarmupPass(shader, mat, p)) continue;
                        cmd.DrawMesh(res.DegenerateMesh, Matrix4x4.identity, mat, 0, p);
                    }
                    continue;
                }

                if (!boundProcedural)
                {
                    boundProcedural = true;
                    cmd.SetGlobalFloat(IdRecordBase, 0f);
                    cmd.SetGlobalFloat(IdWc3VertexStride, 0f);
                    cmd.SetGlobalFloat(IdVfxMetersPerUnit, WorldScale.MetersPerUnit);
                    cmd.SetGlobalFloat(IdVfxScreenSpace, 0f);
                    cmd.SetGlobalFloat(IdSheetCacheHeight, res.SheetFallback != null ? res.SheetFallback.height : 1f);
                    if (res.CardBuffer != null) cmd.SetGlobalBuffer(IdCardRecords, res.CardBuffer);
                    if (res.TrailBuffer != null) cmd.SetGlobalBuffer(IdTrailRecords, res.TrailBuffer);
                    if (res.RopeBuffer != null) cmd.SetGlobalBuffer(IdRopeRecords, res.RopeBuffer);
                    if (res.Wc3Buffer != null) cmd.SetGlobalBuffer(IdWc3Vertices, res.Wc3Buffer);
                    if (res.DecalBuffer != null) cmd.SetGlobalBuffer(IdRecords, res.DecalBuffer);
                }

                cmd.DrawProcedural(Matrix4x4.identity, mat, 0, MeshTopology.Triangles, 3, 1);
            }
        }

        static bool IsForwardWarmupPass(Shader shader, Material mat, int passIndex)
        {
            EnsureWarmupTagIds();
            string passName = mat.GetPassName(passIndex);
            if (!string.IsNullOrEmpty(passName) && !mat.GetShaderPassEnabled(passName))
                return false;
            var mode = shader.FindPassTagValue(passIndex, tagLightMode);
            if (mode == tagShadowCaster || mode == tagDepthOnly || mode == tagDepthNormals
                || mode == tagDepthNormalsOnly || mode == tagMeta || mode == tagMotionVectors
                || mode == tagSceneSelection || mode == tagScenePicking || mode == tagGBuffer
                || mode == tagUniversal2D)
                return false;
            return true;
        }
    }
}
