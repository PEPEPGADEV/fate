using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Fbt.Vfx;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    public sealed partial class VfxPlayer
    {
        /// <summary>WC3 map distance/model units to FBT simulation units (docs/WC3_PORTING.md: 1 WC3 u = 0.65 sim u).</summary>
        public const float Wc3UnitScale = 0.65f;
        const float Wc3SoftFadeMeters = 0.25f;
        internal const byte Wc3Variant = 3;
        const MdxShadingFlags RelevantWc3Shading =
            MdxShadingFlags.Unshaded | MdxShadingFlags.TwoSided | MdxShadingFlags.NoDepthTest | MdxShadingFlags.NoDepthSet;

        static readonly int Wc3Stride = Marshal.SizeOf<Wc3Vertex>();
        internal static readonly int IdWc3Vertices = Shader.PropertyToID("_Wc3Vertices");
        internal static readonly int IdWc3VertexStride = Shader.PropertyToID("_Wc3VertexStride");
        static readonly int IdWc3MainTex = Shader.PropertyToID("_MainTex");
        static readonly int IdWc3WrapMode = Shader.PropertyToID("_WrapMode");
        static readonly int IdWc3HueShift = Shader.PropertyToID("_HueShift");
        static readonly Comparison<(Wc3DrawCommand cmd, int index)> CompareWc3DrawOrder =
            (a, b) => Wc3DrawCommand.CompareSortOrder(in a.cmd, a.index, in b.cmd, b.index);

        struct Wc3BatchKey : IEquatable<Wc3BatchKey>
        {
            public Material Material;
            public MaterialPropertyBlock Block;
            public GraphicsBuffer IndexBuffer;
            public byte Kind; // 0 = non-indexed tris, 1 = indexed quads, 2 = indexed geoset

            public bool Equals(Wc3BatchKey other) =>
                ReferenceEquals(Material, other.Material)
                && ReferenceEquals(Block, other.Block)
                && ReferenceEquals(IndexBuffer, other.IndexBuffer)
                && Kind == other.Kind;

            public override bool Equals(object obj) => obj is Wc3BatchKey other && Equals(other);

            public override int GetHashCode()
            {
                int h = Material != null ? Material.GetHashCode() : 0;
                h = (h * 397) ^ (Block != null ? Block.GetHashCode() : 0);
                h = (h * 397) ^ (IndexBuffer != null ? IndexBuffer.GetHashCode() : 0);
                return (h * 397) ^ Kind;
            }
        }

        struct Wc3BatchSlice
        {
            public byte Worker;
            public int VertexStart;
            public int VertexCount;
        }

        sealed class Wc3BatchGroup
        {
            public Material Material;
            public MaterialPropertyBlock Block;
            public GraphicsBuffer IndexBuffer;
            public byte Kind;
            public int GeosetVertexCount;
            public int GeosetIndexCount;
            public int MaterialSortKey;
            public int TextureSortKey;
            public readonly List<Wc3BatchSlice> Slices = new List<Wc3BatchSlice>(8);
        }

        sealed class Wc3BatchGroupComparer : IComparer<Wc3BatchGroup>
        {
            public static readonly Wc3BatchGroupComparer Instance = new Wc3BatchGroupComparer();

            public int Compare(Wc3BatchGroup a, Wc3BatchGroup b)
            {
                int c = a.MaterialSortKey.CompareTo(b.MaterialSortKey);
                if (c != 0) return c;
                c = a.TextureSortKey.CompareTo(b.TextureSortKey);
                return c != 0 ? c : a.Kind.CompareTo(b.Kind);
            }
        }

        public sealed partial class Effect
        {
            /// <summary>Uniformly scales an MDX effect's coordinate space (including PRE2 HEAD quads) when resizing pure-particle effects.</summary>
            public void SetUniformScale(float value)
            {
                effectScale = value;
                if (!Destroyed && Mdx != null)
                {
                    Mdx.Scale = 1f;
                    Mdx.UnitScale = value * Wc3UnitScale;
                }
            }

            /// <summary>Rotates WC3 MDX fragment hue in [0..1] (0 = off; e.g. 0.59 shifts crimson fire/lightning to sapphire blue).</summary>
            public void SetHueShift(float hueShift)
            {
                if (!Destroyed && Mdx != null)
                    Mdx.HueShift = hueShift;
            }

            /// <summary>Forces PRE2 particles to simulate in local model space so moving blade/hand attachments never lag behind.</summary>
            public void SetForceModelSpace(bool value)
            {
                if (!Destroyed && Mdx != null)
                    Mdx.ForceModelSpace = value;
            }

            /// <summary>Suppresses PRE2 particle emission on an MDX effect while keeping its animated geosets and ribbons intact.</summary>
            public void SetSuppressParticles(bool value)
            {
                if (!Destroyed && Mdx != null)
                    Mdx.SuppressParticles = value;
            }
        }

        /// <summary>Live WC3 weapon ribbon trail bound to two animated transforms (blade hilt and tip).</summary>
        public sealed class BladeRibbon
        {
            internal readonly Wc3RibbonTrail Trail;
            internal Transform Base;
            internal Transform Tip;
            internal float BaseLerp;
            internal float TipLerp;
            internal bool Destroyed;

            public bool Emitting;
            public float TimeScale = 1f;
            public Action<BladeRibbon> BeforeStep;
            public bool IsAlive => !Destroyed;
            public Color Color { set => Trail.Color = new Num.Vector4(value.r, value.g, value.b, value.a); }

            internal BladeRibbon(Wc3RibbonTrail trail, Transform bladeBase, Transform bladeTip, float baseLerp, float tipLerp)
            {
                Trail = trail;
                Base = bladeBase;
                Tip = bladeTip;
                BaseLerp = baseLerp;
                TipLerp = tipLerp;
            }

            public void Clear() => Trail.Clear();
            public void BreakStrip() => Trail.BreakStrip();
            public void Destroy() { Destroyed = true; Trail.Clear(); }
        }

        readonly Dictionary<MdxDefinition, Stack<MdxInstance>> mdxPool = new Dictionary<MdxDefinition, Stack<MdxInstance>>();
        readonly Dictionary<MdxDefinition, GraphicsBuffer[]> wc3GeosetIndexBuffers = new Dictionary<MdxDefinition, GraphicsBuffer[]>();
        readonly HashSet<MdxDefinition> precachedMdxDefs = new HashSet<MdxDefinition>();
        readonly Dictionary<(byte, uint), Material> wc3Materials = new Dictionary<(byte, uint), Material>();
        readonly Dictionary<Wc3BatchKey, Wc3BatchGroup> activeWc3BatchMap = new Dictionary<Wc3BatchKey, Wc3BatchGroup>();
        readonly List<Wc3BatchGroup> activeWc3Batches = new List<Wc3BatchGroup>(32);
        readonly List<Wc3BatchGroup> wc3BatchGroupPool = new List<Wc3BatchGroup>(32);
        readonly FastList<Wc3Vertex> bladeRibbonVertices = new FastList<Wc3Vertex>();
        readonly List<Wc3DrawCommand> wc3RibbonDraws = new List<Wc3DrawCommand>(8);
        readonly List<(Wc3DrawCommand cmd, int index)> wc3SortedDraws = new List<(Wc3DrawCommand, int)>(16);
        readonly List<(MdxFilterMode FilterMode, MdxShadingFlags Shading)> wc3PrewarmKeys = new List<(MdxFilterMode, MdxShadingFlags)>(16);
        readonly List<(Texture2D, byte, ushort)> wc3PruneKeys = new List<(Texture2D, byte, ushort)>(64);
        readonly List<BladeRibbon> bladeRibbons = new List<BladeRibbon>(4);

        GraphicsBuffer GetOrCreateWc3GeosetIndexBuffer(MdxDefinition def, int geosetIndex)
        {
            if (def == null || (uint)geosetIndex >= (uint)def.GeosetCount) return null;
            if (!wc3GeosetIndexBuffers.TryGetValue(def, out var arr))
                wc3GeosetIndexBuffers[def] = arr = new GraphicsBuffer[def.GeosetCount];
            var buf = arr[geosetIndex];
            if (buf != null) return buf;
            var indices = def.BuildGeosetIndices(geosetIndex);
            if (indices == null || indices.Length == 0) return null;
            buf = new GraphicsBuffer(GraphicsBuffer.Target.Index, indices.Length, 4);
            buf.SetData(indices);
            return arr[geosetIndex] = buf;
        }

        void EnsureWc3Shader()
        {
            if (wc3Shader == null)
            {
                var shaderRef = Resources.Load<Material>("wc3/_shader_ref");
                wc3Shader = shaderRef != null && shaderRef.shader != null ? shaderRef.shader : Shader.Find("Fbt/Wc3Mdx");
            }
        }

        void DisposeWc3()
        {
            foreach (var arr in wc3GeosetIndexBuffers.Values)
            {
                if (arr == null) continue;
                for (int i = 0; i < arr.Length; i++) arr[i]?.Release();
            }
            wc3GeosetIndexBuffers.Clear();
            ClearWc3Batches();
            wc3BatchGroupPool.Clear();
            foreach (var mat in wc3Materials.Values) DestroySafe(mat);
            wc3Materials.Clear();
            mdxPool.Clear();
            precachedMdxDefs.Clear();
            for (int i = 0; i < bladeRibbons.Count; i++) bladeRibbons[i].Destroy();
            bladeRibbons.Clear();
        }

        /// <summary>Preloads a standalone WC3 texture (e.g. "textures/ribbonblur1") and warms the additive ribbon material.</summary>
        public static void PrecacheWc3Texture(string textureStem)
        {
            if (instance == null || string.IsNullOrEmpty(textureStem)) return;
            instance.EnsureWc3Shader();
            VfxLibrary.Wc3Texture(textureStem);
            if (instance.wc3Shader != null)
                instance.MaterialForWc3(MdxFilterMode.Additive, MdxShadingFlags.Unshaded | MdxShadingFlags.TwoSided | MdxShadingFlags.NoDepthSet, allowSoftFade: false);
        }

        /// <summary>Creates a WC3 ribbon trail sampled from two animated weapon transforms in LateUpdate.</summary>
        public static BladeRibbon CreateBladeRibbon(
            Transform bladeBase,
            Transform bladeTip,
            string texturePath = "textures/ribbonblur1",
            float lifeSpan = 0.25f,
            float emissionRate = 50f,
            float alpha = 0.6f,
            float baseLerp = 0.08f,
            float tipLerp = 1f)
        {
            if (instance == null || bladeBase == null || bladeTip == null) return null;
            var trail = new Wc3RibbonTrail(texturePath, lifeSpan, emissionRate, alpha);
            var ribbon = new BladeRibbon(trail, bladeBase, bladeTip, baseLerp, tipLerp);
            instance.bladeRibbons.Add(ribbon);
            return ribbon;
        }

        void SweepDestroyedWc3Ribbons()
        {
            for (int i = bladeRibbons.Count - 1; i >= 0; i--)
            {
                var r = bladeRibbons[i];
                if (r.Destroyed || r.Base == null || r.Tip == null)
                    bladeRibbons.RemoveAt(i);
            }
        }

        void StepWc3Ribbons(float dt)
        {
            for (int i = bladeRibbons.Count - 1; i >= 0; i--)
            {
                var r = bladeRibbons[i];
                if (r.Destroyed || r.Base == null || r.Tip == null)
                {
                    bladeRibbons.RemoveAt(i);
                    continue;
                }
                r.BeforeStep?.Invoke(r);
                Vector3 rawBase = r.Base.position;
                Vector3 rawTip = r.Tip.position;
                Vector3 span = rawTip - rawBase;
                var srcBase = ToSource(rawBase + span * r.BaseLerp);
                var srcTip = ToSource(rawBase + span * r.TipLerp);
                r.Trail.Step(dt * r.TimeScale, srcBase, srcTip, r.Emitting);
            }
        }

        bool HasActiveWc3Ribbons()
        {
            for (int i = 0; i < bladeRibbons.Count; i++)
            {
                var r = bladeRibbons[i];
                if (!r.Destroyed && r.Trail.LiveSegmentCount > 0) return true;
            }
            return false;
        }

        void FillWc3Ribbons(Plane[] planes)
        {
            bladeRibbonVertices.Clear();
            wc3RibbonDraws.Clear();
            if (bladeRibbons.Count == 0 || wc3Shader == null) return;
            for (int i = 0; i < bladeRibbons.Count; i++)
            {
                var r = bladeRibbons[i];
                if (r.Destroyed || r.Trail.LiveSegmentCount == 0) continue;
                if (r.Trail.HasBounds)
                {
                    var minU = ToUnity(r.Trail.BoundsMin);
                    var maxU = ToUnity(r.Trail.BoundsMax);
                    var bounds = new Bounds((minU + maxU) * 0.5f, Vector3.Max(maxU - minU, Vector3.zero));
                    if (!GeometryUtility.TestPlanesAABB(planes, bounds)) continue;
                }
                r.Trail.Fill(1f, ref bladeRibbonVertices.Items, ref bladeRibbonVertices.Count, wc3RibbonDraws, indexedQuads: true);
            }
        }

        void PrecacheWc3(string path, int count)
        {
            var def = VfxLibrary.Mdx(path);
            if (def == null) return;
            EnsureWc3Shader();
            if (precachedMdxDefs.Add(def))
            {
                var textures = def.Textures;
                for (int i = 0; i < textures.Count; i++)
                {
                    if (!string.IsNullOrEmpty(textures[i].NormalizedStem))
                        VfxLibrary.Wc3Texture(textures[i].NormalizedStem);
                }
                if (wc3Shader != null)
                {
                    wc3PrewarmKeys.Clear();
                    def.CollectMaterialKeys(wc3PrewarmKeys);
                    for (int i = 0; i < wc3PrewarmKeys.Count; i++)
                        MaterialForWc3(wc3PrewarmKeys[i].FilterMode, wc3PrewarmKeys[i].Shading);
                    wc3PrewarmKeys.Clear();
                }
                for (int g = 0; g < def.GeosetCount; g++)
                    GetOrCreateWc3GeosetIndexBuffer(def, g);
            }
            if (!mdxPool.TryGetValue(def, out var pool)) mdxPool[def] = pool = new Stack<MdxInstance>();
            int target = Mathf.Min(count, MaxPooledPerDef);
            while (pool.Count < target)
                pool.Push(new MdxInstance(def, seed++) { UnitScale = Wc3UnitScale });
        }

        void PrewarmWc3Batch(CameraBatch batch)
        {
            if (precachedMdxDefs.Count == 0) return;
            const int wc3Cap = 12288;
            for (int w = 0; w < workerFills.Count; w++)
                workerFills[w].Wc3Vertices.EnsureCapacity(2048);
            bladeRibbonVertices.EnsureCapacity(1024);
            batch.Wc3Vertices.EnsureCapacity(wc3Cap);
            PrewarmBuffer(ref batch.Wc3Buffer, wc3Cap, Wc3Stride);
        }

        Effect PlayWc3(string path, Vector3 position, Quaternion rotation, bool boneAttachment)
        {
            var def = VfxLibrary.Mdx(path);
            if (def == null) return null;
            int nextSeed = seed++;
            MdxInstance mdx;
            if (mdxPool.TryGetValue(def, out var pool) && pool.Count > 0)
            {
                mdx = pool.Pop();
                mdx.Reset(nextSeed);
            }
            else
            {
                mdx = new MdxInstance(def, nextSeed);
            }
            mdx.UnitScale = Wc3UnitScale;
            mdx.Tint = Num.Vector4.One;
            mdx.HueShift = 0f;
            var cp = boneAttachment ? ToBoneAttachmentControlPoint(position, rotation) : ToControlPoint(position, rotation);
            var mainCam = mdx.Definition.HasBillboardedNodes ? HudChrome.MainCamera : null;
            if (mainCam != null)
            {
                mdx.SetTransformDeferred(in cp);
                mdx.SetCamera(CameraView(mainCam));
            }
            else
            {
                mdx.SetTransform(in cp);
            }
            var effect = new Effect(mdx) { LastPosition = cp.Position };
            effects.Add(effect);
            stepVersion++;
            return effect;
        }

        void RecycleWc3(MdxInstance mdx)
        {
            if (!mdxPool.TryGetValue(mdx.Definition, out var pool))
                mdxPool[mdx.Definition] = pool = new Stack<MdxInstance>();
            if (pool.Count < MaxPooledPerDef) pool.Push(mdx);
        }

        void TrimWc3HueBlocks(CameraBatch batch)
        {
            if (batch.Wc3Blocks.Count <= 256) return;
            wc3PruneKeys.Clear();
            foreach (var key in batch.Wc3Blocks.Keys)
                if (key.Item3 != 0) wc3PruneKeys.Add(key);
            for (int i = 0; i < wc3PruneKeys.Count; i++)
                batch.Wc3Blocks.Remove(wc3PruneKeys[i]);
            wc3PruneKeys.Clear();
        }

        static bool IsWc3Phase2Batchable(in Wc3DrawCommand cmd) =>
            (cmd.FilterMode == MdxFilterMode.Additive || cmd.FilterMode == MdxFilterMode.AddAlpha)
            && (cmd.Shading & MdxShadingFlags.NoDepthTest) == 0;

        void ClearWc3Batches()
        {
            activeWc3BatchMap.Clear();
            for (int i = 0; i < activeWc3Batches.Count; i++)
            {
                var g = activeWc3Batches[i];
                g.Slices.Clear();
                g.Material = null;
                g.Block = null;
                g.IndexBuffer = null;
                wc3BatchGroupPool.Add(g);
            }
            activeWc3Batches.Clear();
        }

        void FlushWc3Batches(CameraBatch batch)
        {
            if (activeWc3Batches.Count == 0) return;
            if (activeWc3Batches.Count > 1) activeWc3Batches.Sort(Wc3BatchGroupComparer.Instance);
            for (int g = 0; g < activeWc3Batches.Count; g++)
            {
                var group = activeWc3Batches[g];
                int sliceCount = group.Slices.Count;
                if (sliceCount == 0) continue;
                int globalStart = batch.Wc3Vertices.Count;
                int totalVerts = 0;
                for (int s = 0; s < sliceCount; s++)
                {
                    var sl = group.Slices[s];
                    batch.Wc3Vertices.AppendSlice(workerFills[sl.Worker].Wc3Vertices.Items, sl.VertexStart, sl.VertexCount);
                    totalVerts += sl.VertexCount;
                }
                if (group.Kind == 2)
                {
                    batch.Draws.Add(new DrawCall
                    {
                        Material = group.Material,
                        Properties = group.Block,
                        VertexCount = group.GeosetIndexCount,
                        RecordBase = globalStart,
                        IndexBuffer = group.IndexBuffer,
                        InstanceCount = sliceCount,
                        VertexStride = group.GeosetVertexCount,
                        Variant = Wc3Variant,
                        Static = true,
                        Indexed = true,
                    });
                }
                else if (group.Kind == 1)
                {
                    int drawCount = (totalVerts / 4) * 6;
                    if (drawCount > 0)
                    {
                        batch.Draws.Add(new DrawCall
                        {
                            Material = group.Material,
                            Properties = group.Block,
                            VertexCount = drawCount,
                            RecordBase = globalStart,
                            Variant = Wc3Variant,
                            Static = true,
                            Indexed = true,
                        });
                    }
                }
                else if (totalVerts > 0)
                {
                    batch.Draws.Add(new DrawCall
                    {
                        Material = group.Material,
                        Properties = group.Block,
                        VertexCount = totalVerts,
                        RecordBase = globalStart,
                        Variant = Wc3Variant,
                        Static = true,
                        Indexed = false,
                    });
                }
            }
        }

        void DeferWc3Command(CameraBatch batch, MdxDefinition def, byte worker, in Wc3DrawCommand cmd, float hueShift, bool allowSoftFade)
        {
            if (cmd.VertexCount <= 0) return;
            GraphicsBuffer geosetIb = null;
            byte kind;
            if (cmd.IsIndexedGeoset)
            {
                geosetIb = GetOrCreateWc3GeosetIndexBuffer(def, cmd.GeosetIndex);
                if (geosetIb == null || cmd.IndexCount <= 0) return;
                kind = 2;
            }
            else if (cmd.IsIndexedQuads)
            {
                if ((cmd.VertexCount / 4) * 6 <= 0) return;
                kind = 1;
            }
            else
            {
                kind = 0;
            }

            Texture2D tex;
            if (string.IsNullOrEmpty(cmd.TexturePath))
            {
                tex = Texture2D.whiteTexture;
            }
            else
            {
                tex = VfxLibrary.Wc3Texture(cmd.TexturePath);
                if (tex == null) return;
            }

            byte wrapMode = (byte)(cmd.TextureFlags & (MdxTextureFlags.WrapWidth | MdxTextureFlags.WrapHeight));
            var mat = MaterialForWc3(cmd.FilterMode, cmd.Shading, allowSoftFade);
            var block = GetOrCreateWc3Block(batch, tex, wrapMode, hueShift);
            var key = new Wc3BatchKey { Material = mat, Block = block, IndexBuffer = geosetIb, Kind = kind };
            if (!activeWc3BatchMap.TryGetValue(key, out var group))
            {
                if (wc3BatchGroupPool.Count > 0)
                {
                    int last = wc3BatchGroupPool.Count - 1;
                    group = wc3BatchGroupPool[last];
                    wc3BatchGroupPool.RemoveAt(last);
                }
                else
                {
                    group = new Wc3BatchGroup();
                }
                group.Material = mat;
                group.Block = block;
                group.IndexBuffer = geosetIb;
                group.Kind = kind;
                group.GeosetVertexCount = cmd.VertexCount;
                group.GeosetIndexCount = cmd.IndexCount;
                group.MaterialSortKey = mat != null ? mat.GetInstanceID() : 0;
                group.TextureSortKey = tex != null ? tex.GetInstanceID() : 0;
                activeWc3BatchMap[key] = group;
                activeWc3Batches.Add(group);
            }
            group.Slices.Add(new Wc3BatchSlice { Worker = worker, VertexStart = cmd.VertexStart, VertexCount = cmd.VertexCount });
        }

        void EmitSortedWc3Draws(
            CameraBatch batch, MdxDefinition def, Wc3Vertex[] srcVerts, List<Wc3DrawCommand> draws,
            float hueShift = 0f, bool allowSoftFade = true, int deferWorker = -1)
        {
            int cmdCount = draws.Count;
            if (cmdCount == 0) return;

            bool needsSort = false;
            for (int i = 1; i < cmdCount; i++)
            {
                if (Wc3DrawCommand.CompareSortOrder(draws[i - 1], i - 1, draws[i], i) > 0)
                {
                    needsSort = true;
                    break;
                }
            }
            if (needsSort)
            {
                wc3SortedDraws.Clear();
                for (int i = 0; i < cmdCount; i++) wc3SortedDraws.Add((draws[i], i));
                wc3SortedDraws.Sort(CompareWc3DrawOrder);
                int lastPhase1 = cmdCount - 1;
                if (deferWorker >= 0)
                {
                    // Defer only trailing depth-tested Additive/AddAlpha draws so intra-model ordering before Modulate/AlphaKey/Blend is strictly preserved.
                    while (lastPhase1 >= 0 && IsWc3Phase2Batchable(wc3SortedDraws[lastPhase1].cmd)) lastPhase1--;
                }
                for (int i = 0; i <= lastPhase1; i++)
                    EmitWc3Command(batch, def, srcVerts, wc3SortedDraws[i].cmd, hueShift, allowSoftFade);
                for (int i = lastPhase1 + 1; i < cmdCount; i++)
                    DeferWc3Command(batch, def, (byte)deferWorker, wc3SortedDraws[i].cmd, hueShift, allowSoftFade);
            }
            else
            {
                int lastPhase1 = cmdCount - 1;
                if (deferWorker >= 0)
                {
                    while (lastPhase1 >= 0 && IsWc3Phase2Batchable(draws[lastPhase1])) lastPhase1--;
                }
                for (int i = 0; i <= lastPhase1; i++)
                    EmitWc3Command(batch, def, srcVerts, draws[i], hueShift, allowSoftFade);
                for (int i = lastPhase1 + 1; i < cmdCount; i++)
                    DeferWc3Command(batch, def, (byte)deferWorker, draws[i], hueShift, allowSoftFade);
            }
        }

        void EmitWc3Command(CameraBatch batch, MdxDefinition def, Wc3Vertex[] srcVerts, in Wc3DrawCommand cmd, float hueShift = 0f, bool allowSoftFade = true)
        {
            if (cmd.VertexCount <= 0) return;
            GraphicsBuffer geosetIb = null;
            bool indexed;
            int drawCount;
            if (cmd.IsIndexedGeoset)
            {
                geosetIb = GetOrCreateWc3GeosetIndexBuffer(def, cmd.GeosetIndex);
                if (geosetIb == null || cmd.IndexCount <= 0) return;
                indexed = true;
                drawCount = cmd.IndexCount;
            }
            else
            {
                indexed = cmd.IsIndexedQuads;
                drawCount = indexed ? (cmd.VertexCount / 4) * 6 : cmd.VertexCount;
                if (drawCount <= 0) return;
            }
            Texture2D tex;
            if (string.IsNullOrEmpty(cmd.TexturePath))
            {
                tex = Texture2D.whiteTexture;
            }
            else
            {
                tex = VfxLibrary.Wc3Texture(cmd.TexturePath);
                if (tex == null) return;
            }
            int globalStart = batch.Wc3Vertices.AppendSlice(srcVerts, cmd.VertexStart, cmd.VertexCount);

            byte wrapMode = (byte)(cmd.TextureFlags & (MdxTextureFlags.WrapWidth | MdxTextureFlags.WrapHeight));
            var mat = MaterialForWc3(cmd.FilterMode, cmd.Shading, allowSoftFade);
            if (Wc3WritesDepth(cmd.FilterMode, cmd.Shading)) batch.HasDepthWrite = true;
            var block = GetOrCreateWc3Block(batch, tex, wrapMode, hueShift);
            if (batch.Draws.Count > 0)
            {
                int last = batch.Draws.Count - 1;
                var prev = batch.Draws[last];
                if (geosetIb != null)
                {
                    if (prev.Variant == Wc3Variant && ReferenceEquals(prev.IndexBuffer, geosetIb)
                        && ReferenceEquals(prev.Material, mat) && ReferenceEquals(prev.Properties, block)
                        && prev.VertexStride == cmd.VertexCount)
                    {
                        int prevInst = prev.InstanceCount > 0 ? prev.InstanceCount : 1;
                        if (prev.RecordBase + prevInst * prev.VertexStride == globalStart)
                        {
                            prev.InstanceCount = prevInst + 1;
                            batch.Draws[last] = prev;
                            return;
                        }
                    }
                }
                else if (prev.IndexBuffer == null)
                {
                    int prevVerts = prev.Indexed ? (prev.VertexCount / 6) * 4 : prev.VertexCount;
                    if (prev.Variant == Wc3Variant && prev.Indexed == indexed
                        && ReferenceEquals(prev.Material, mat) && ReferenceEquals(prev.Properties, block)
                        && prev.RecordBase + prevVerts == globalStart)
                    {
                        prev.VertexCount += drawCount;
                        batch.Draws[last] = prev;
                        return;
                    }
                }
            }
            batch.Draws.Add(new DrawCall
            {
                Material = mat,
                Properties = block,
                VertexCount = drawCount,
                RecordBase = globalStart,
                IndexBuffer = geosetIb,
                InstanceCount = geosetIb != null ? 1 : 0,
                VertexStride = geosetIb != null ? cmd.VertexCount : 0,
                Variant = Wc3Variant,
                Static = true,
                Indexed = indexed,
            });
        }

        static MaterialPropertyBlock GetOrCreateWc3Block(CameraBatch batch, Texture2D tex, byte wrapMode, float hueShift)
        {
            float wrapped = Mathf.Abs(hueShift) > 1e-4f ? Mathf.Repeat(hueShift, 1f) : 0f;
            ushort hueKey = wrapped > 1e-4f ? (ushort)Mathf.Clamp(Mathf.RoundToInt(wrapped * 1000f), 1, 999) : (ushort)0;
            var key = (tex, wrapMode, hueKey);
            if (batch.Wc3Blocks.TryGetValue(key, out var block)) return block;
            block = new MaterialPropertyBlock();
            block.SetTexture(IdWc3MainTex, tex);
            block.SetFloat(IdWc3WrapMode, wrapMode);
            block.SetFloat(IdWc3HueShift, hueKey * 0.001f);
            batch.Wc3Blocks[key] = block;
            return block;
        }

        static bool Wc3WritesDepth(MdxFilterMode filterMode, MdxShadingFlags shading) =>
            (shading & MdxShadingFlags.NoDepthSet) == 0
            && (filterMode == MdxFilterMode.None || filterMode == MdxFilterMode.Transparent || filterMode == MdxFilterMode.AlphaKey);

        Material MaterialForWc3(MdxFilterMode filterMode, MdxShadingFlags shading, bool allowSoftFade = true)
        {
            var masked = shading & RelevantWc3Shading;
            bool useSoftFade = allowSoftFade
                && (masked & MdxShadingFlags.NoDepthTest) == 0
                && (filterMode == MdxFilterMode.Blend || filterMode == MdxFilterMode.Additive || filterMode == MdxFilterMode.AddAlpha);
            var key = ((byte)((byte)filterMode | (useSoftFade ? 0x80 : 0)), (uint)masked);
            if (wc3Materials.TryGetValue(key, out var m) && m != null) return m;

            BlendMode src, dst;
            int zWrite = 0;
            float alphaClip = 0f;
            float ignoreTexAlpha = 0f;
            switch (filterMode)
            {
                case MdxFilterMode.None:
                    src = BlendMode.One; dst = BlendMode.Zero; zWrite = 1;
                    break;
                case MdxFilterMode.Transparent:
                    src = BlendMode.One; dst = BlendMode.Zero; zWrite = 1; alphaClip = 0.75f;
                    break;
                case MdxFilterMode.Blend:
                    src = BlendMode.SrcAlpha; dst = BlendMode.OneMinusSrcAlpha;
                    break;
                case MdxFilterMode.Additive:
                case MdxFilterMode.AddAlpha:
                    src = BlendMode.SrcAlpha; dst = BlendMode.One;
                    break;
                case MdxFilterMode.Modulate:
                    src = BlendMode.Zero; dst = BlendMode.SrcColor; ignoreTexAlpha = 1f;
                    break;
                case MdxFilterMode.Modulate2x:
                    src = BlendMode.DstColor; dst = BlendMode.SrcColor; ignoreTexAlpha = 1f;
                    break;
                case MdxFilterMode.AlphaKey:
                    src = BlendMode.SrcAlpha; dst = BlendMode.OneMinusSrcAlpha; zWrite = 1; alphaClip = 0.75f;
                    break;
                default:
                    src = BlendMode.SrcAlpha; dst = BlendMode.OneMinusSrcAlpha;
                    break;
            }
            if ((masked & MdxShadingFlags.NoDepthSet) != 0) zWrite = 0;
            var zTest = (masked & MdxShadingFlags.NoDepthTest) != 0 ? CompareFunction.Always : CompareFunction.LessEqual;
            int cull = (masked & MdxShadingFlags.TwoSided) != 0 ? 0 : 2;
            float unshaded = (masked & MdxShadingFlags.Unshaded) != 0 ? 1f : 0f;

            float softFade = zWrite == 0 && useSoftFade ? Wc3SoftFadeMeters : 0f;

            m = new Material(wc3Shader) { name = $"VFX wc3 {filterMode} {(uint)masked}{(softFade > 0f ? " sf" : string.Empty)}" };
            m.SetFloat("_SrcBlend", (float)src);
            m.SetFloat("_DstBlend", (float)dst);
            m.SetFloat("_ZWrite", zWrite);
            m.SetFloat("_ZTest", (float)zTest);
            m.SetFloat("_Cull", cull);
            m.SetFloat("_AlphaClip", alphaClip);
            m.SetFloat("_IgnoreTexAlpha", ignoreTexAlpha);
            m.SetFloat("_Unshaded", unshaded);
            m.SetFloat("_FilterMode", (int)filterMode);
            m.SetFloat("_SoftFade", softFade);
            EnqueueProceduralWarmup(m, GpuWarmupKind.Wc3Mdx);
            return wc3Materials[key] = m;
        }
    }
}
