using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Fbt.Vfx;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;

namespace Fbt.View
{
    public sealed partial class VfxPlayer
    {
        /// <summary>WC3 map distance/model units to FBT simulation units (docs/WC3_PORTING.md: 1 WC3 u = 0.65 sim u).</summary>
        public const float Wc3UnitScale = 0.65f;
        const byte Wc3Variant = 3;
        const MdxShadingFlags RelevantWc3Shading =
            MdxShadingFlags.Unshaded | MdxShadingFlags.TwoSided | MdxShadingFlags.NoDepthTest | MdxShadingFlags.NoDepthSet;

        static readonly int Wc3Stride = Marshal.SizeOf<Wc3Vertex>();
        static readonly int IdWc3Vertices = Shader.PropertyToID("_Wc3Vertices");
        static readonly int IdWc3MainTex = Shader.PropertyToID("_MainTex");
        static readonly int IdWc3WrapMode = Shader.PropertyToID("_WrapMode");
        static readonly int IdWc3HueShift = Shader.PropertyToID("_HueShift");
        static readonly Comparison<(Wc3DrawCommand cmd, int index)> CompareWc3DrawOrder =
            (a, b) => Wc3DrawCommand.CompareSortOrder(in a.cmd, a.index, in b.cmd, b.index);

        sealed class Wc3BlockEntry
        {
            public MaterialPropertyBlock Block;
            public GraphicsBuffer BoundBuffer;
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
        readonly HashSet<MdxDefinition> precachedMdxDefs = new HashSet<MdxDefinition>();
        readonly Dictionary<(byte, uint), Material> wc3Materials = new Dictionary<(byte, uint), Material>();
        readonly FastList<Wc3Vertex> bladeRibbonVertices = new FastList<Wc3Vertex>();
        readonly List<Wc3DrawCommand> wc3RibbonDraws = new List<Wc3DrawCommand>(8);
        readonly List<(Wc3DrawCommand cmd, int index)> wc3SortedDraws = new List<(Wc3DrawCommand, int)>(16);
        readonly List<(MdxFilterMode FilterMode, MdxShadingFlags Shading)> wc3PrewarmKeys = new List<(MdxFilterMode, MdxShadingFlags)>(16);
        readonly List<(Texture2D, byte, ushort)> wc3PruneKeys = new List<(Texture2D, byte, ushort)>(64);
        readonly List<BladeRibbon> bladeRibbons = new List<BladeRibbon>(4);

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
            foreach (var mat in wc3Materials.Values) if (mat != null) Destroy(mat);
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
                instance.MaterialForWc3(MdxFilterMode.Additive, MdxShadingFlags.Unshaded | MdxShadingFlags.TwoSided | MdxShadingFlags.NoDepthSet);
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
            }
            if (!mdxPool.TryGetValue(def, out var pool)) mdxPool[def] = pool = new Stack<MdxInstance>();
            int target = Mathf.Min(count, MaxPooledPerDef);
            while (pool.Count < target)
                pool.Push(new MdxInstance(def, seed++) { UnitScale = Wc3UnitScale });
        }

        void PrewarmWc3Batch(CameraBatch batch)
        {
            if (precachedMdxDefs.Count == 0) return;
            const int wc3Cap = 4096;
            for (int w = 0; w < workerFills.Count; w++)
                workerFills[w].Wc3Vertices.EnsureCapacity(1024);
            bladeRibbonVertices.EnsureCapacity(512);
            if (batch.Wc3Buffer == null || batch.Wc3Buffer.count < wc3Cap)
            {
                batch.Wc3Buffer?.Release();
                batch.Wc3Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, GraphicsBuffer.UsageFlags.LockBufferForWrite, wc3Cap, Wc3Stride);
            }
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
            var mainCam = mdx.Definition.HasBillboardedNodes ? Camera.main : null;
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

        void EmitSortedWc3Draws(CameraBatch batch, ref MappedBatchBuffers mapped, Wc3Vertex[] srcVerts, List<Wc3DrawCommand> draws, float hueShift = 0f)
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
                for (int i = 0; i < cmdCount; i++) EmitWc3Command(batch, ref mapped, srcVerts, wc3SortedDraws[i].cmd, hueShift);
            }
            else
            {
                for (int i = 0; i < cmdCount; i++) EmitWc3Command(batch, ref mapped, srcVerts, draws[i], hueShift);
            }
        }

        void EmitWc3Command(CameraBatch batch, ref MappedBatchBuffers mapped, Wc3Vertex[] srcVerts, in Wc3DrawCommand cmd, float hueShift = 0f)
        {
            if (cmd.VertexCount <= 0) return;
            bool indexed = cmd.IsIndexedQuads;
            int drawCount = indexed ? (cmd.VertexCount / 4) * 6 : cmd.VertexCount;
            if (drawCount <= 0) return;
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
            int globalStart = mapped.WrittenWc3;
            NativeArray<Wc3Vertex>.Copy(srcVerts, cmd.VertexStart, mapped.Wc3, globalStart, cmd.VertexCount);
            mapped.WrittenWc3 = globalStart + cmd.VertexCount;

            byte wrapMode = (byte)(cmd.TextureFlags & (MdxTextureFlags.WrapWidth | MdxTextureFlags.WrapHeight));
            var mat = MaterialForWc3(cmd.FilterMode, cmd.Shading);
            if (Wc3WritesDepth(cmd.FilterMode, cmd.Shading)) batch.HasDepthWrite = true;
            var block = GetOrCreateWc3Block(batch, tex, wrapMode, hueShift);
            if (batch.Draws.Count > 0)
            {
                int last = batch.Draws.Count - 1;
                var prev = batch.Draws[last];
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
            batch.Draws.Add(new DrawCall
            {
                Material = mat,
                Properties = block,
                VertexCount = drawCount,
                RecordBase = globalStart,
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
            if (batch.Wc3Blocks.TryGetValue(key, out var entry)) return entry.Block;
            var block = new MaterialPropertyBlock();
            block.SetTexture(IdWc3MainTex, tex);
            block.SetFloat(IdWc3WrapMode, wrapMode);
            block.SetFloat(IdWc3HueShift, hueKey * 0.001f);
            entry = new Wc3BlockEntry { Block = block };
            if (batch.Wc3Buffer != null)
            {
                block.SetBuffer(IdWc3Vertices, batch.Wc3Buffer);
                entry.BoundBuffer = batch.Wc3Buffer;
            }
            batch.Wc3Blocks[key] = entry;
            return block;
        }

        static void RebindWc3Entries(CameraBatch batch)
        {
            if (batch.Wc3Buffer == null) return;
            foreach (var entry in batch.Wc3Blocks.Values)
            {
                if (!ReferenceEquals(entry.BoundBuffer, batch.Wc3Buffer))
                {
                    entry.Block.SetBuffer(IdWc3Vertices, batch.Wc3Buffer);
                    entry.BoundBuffer = batch.Wc3Buffer;
                }
            }
        }

        static bool Wc3WritesDepth(MdxFilterMode filterMode, MdxShadingFlags shading) =>
            (shading & MdxShadingFlags.NoDepthSet) == 0
            && (filterMode == MdxFilterMode.None || filterMode == MdxFilterMode.Transparent || filterMode == MdxFilterMode.AlphaKey);

        Material MaterialForWc3(MdxFilterMode filterMode, MdxShadingFlags shading)
        {
            var masked = shading & RelevantWc3Shading;
            var key = ((byte)filterMode, (uint)masked);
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

            float softFade = zWrite == 0 && zTest == CompareFunction.LessEqual
                && filterMode != MdxFilterMode.None
                && filterMode != MdxFilterMode.Transparent
                && filterMode != MdxFilterMode.AlphaKey
                ? 0.90f : 0f;

            m = new Material(wc3Shader) { name = $"VFX wc3 {filterMode} {(uint)masked}" };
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
            return wc3Materials[key] = m;
        }
    }
}
