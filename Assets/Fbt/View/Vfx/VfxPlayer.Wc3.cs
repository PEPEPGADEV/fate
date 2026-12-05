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
        const byte Wc3Variant = 3;
        const MdxShadingFlags RelevantWc3Shading =
            MdxShadingFlags.Unshaded | MdxShadingFlags.TwoSided | MdxShadingFlags.NoDepthTest | MdxShadingFlags.NoDepthSet;

        static readonly int Wc3Stride = Marshal.SizeOf<Wc3Vertex>();
        static readonly int IdWc3Vertices = Shader.PropertyToID("_Wc3Vertices");
        static readonly int IdWc3MainTex = Shader.PropertyToID("_MainTex");
        static readonly int IdWc3WrapMode = Shader.PropertyToID("_WrapMode");
        static readonly int IdWc3HueShift = Shader.PropertyToID("_HueShift");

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
        readonly List<Wc3DrawCommand> wc3Draws = new List<Wc3DrawCommand>(16);
        readonly List<(Wc3DrawCommand cmd, int index)> wc3SortedDraws = new List<(Wc3DrawCommand, int)>(16);
        readonly List<BladeRibbon> bladeRibbons = new List<BladeRibbon>(4);
        Wc3Vertex[] wc3PrewarmVertices = Array.Empty<Wc3Vertex>();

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

        void CollectWc3Ribbons(CameraBatch batch, Plane[] planes)
        {
            if (bladeRibbons.Count == 0) return;
            EnsureWc3Shader();
            if (wc3Shader == null) return;
            wc3Draws.Clear();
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
                r.Trail.Fill(1f, ref batch.Wc3Vertices.Items, ref batch.Wc3Vertices.Count, wc3Draws);
            }
            EmitSortedWc3Draws(batch);
        }

        void PrecacheWc3(string path, int count)
        {
            var def = VfxLibrary.Mdx(path);
            if (def == null) return;
            EnsureWc3Shader();
            bool firstTime = precachedMdxDefs.Add(def);
            if (firstTime)
            {
                var textures = def.Textures;
                for (int i = 0; i < textures.Count; i++)
                {
                    if (!string.IsNullOrEmpty(textures[i].NormalizedStem))
                        VfxLibrary.Wc3Texture(textures[i].NormalizedStem);
                }
            }
            if (!mdxPool.TryGetValue(def, out var pool)) mdxPool[def] = pool = new Stack<MdxInstance>();
            int target = Mathf.Min(count, MaxPooledPerDef);
            bool prewarmedMaterials = !firstTime || wc3Shader == null;
            while (pool.Count < target)
            {
                var mdx = new MdxInstance(def, seed++) { UnitScale = Wc3UnitScale };
                mdx.Step(1f / 60f);
                if (!prewarmedMaterials)
                {
                    prewarmedMaterials = true;
                    var dummyView = new RenderView
                    {
                        Location = new Num.Vector3(-256f, 0f, 128f),
                        Forward = new Num.Vector3(1f, 0f, 0f),
                        Right = new Num.Vector3(0f, -1f, 0f),
                        Up = new Num.Vector3(0f, 0f, 1f),
                        ProjectionM22 = 1f,
                        WindowSize = new Num.Vector2(1920f, 1080f),
                    };
                    int vCount = 0;
                    wc3Draws.Clear();
                    mdx.Fill(in dummyView, 1f, ref wc3PrewarmVertices, ref vCount, wc3Draws);
                    for (int i = 0; i < wc3Draws.Count; i++)
                        MaterialForWc3(wc3Draws[i].FilterMode, wc3Draws[i].Shading);
                    wc3Draws.Clear();
                }
                mdx.Reset(seed++);
                mdx.UnitScale = Wc3UnitScale;
                mdx.Tint = Num.Vector4.One;
                mdx.HueShift = 0f;
                pool.Push(mdx);
            }
        }

        void PrewarmWc3Batch(CameraBatch batch)
        {
            if (precachedMdxDefs.Count == 0) return;
            const int wc3Cap = 4096;
            batch.Wc3Vertices.EnsureCapacity(wc3Cap);
            if (batch.Wc3Buffer == null || batch.Wc3Buffer.count < wc3Cap)
            {
                batch.Wc3Buffer?.Release();
                batch.Wc3Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, wc3Cap, Wc3Stride);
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
            return effect;
        }

        void RecycleWc3(MdxInstance mdx)
        {
            if (!mdxPool.TryGetValue(mdx.Definition, out var pool))
                mdxPool[mdx.Definition] = pool = new Stack<MdxInstance>();
            if (pool.Count < MaxPooledPerDef) pool.Push(mdx);
        }

        void CollectWc3Effect(CameraBatch batch, MdxInstance mdx, in RenderView view, float alpha)
        {
            EnsureWc3Shader();
            if (wc3Shader == null) return;
            wc3Draws.Clear();
            mdx.Fill(in view, alpha, ref batch.Wc3Vertices.Items, ref batch.Wc3Vertices.Count, wc3Draws);
            EmitSortedWc3Draws(batch, mdx.HueShift);
        }

        void EmitSortedWc3Draws(CameraBatch batch, float hueShift = 0f)
        {
            int cmdCount = wc3Draws.Count;
            if (cmdCount == 0) return;

            bool needsSort = false;
            for (int i = 1; i < cmdCount; i++)
            {
                if (Wc3DrawCommand.CompareSortOrder(wc3Draws[i - 1], i - 1, wc3Draws[i], i) > 0)
                {
                    needsSort = true;
                    break;
                }
            }
            if (needsSort)
            {
                wc3SortedDraws.Clear();
                for (int i = 0; i < cmdCount; i++) wc3SortedDraws.Add((wc3Draws[i], i));
                wc3SortedDraws.Sort((a, b) => Wc3DrawCommand.CompareSortOrder(in a.cmd, a.index, in b.cmd, b.index));
                for (int i = 0; i < cmdCount; i++) EmitWc3Command(batch, wc3SortedDraws[i].cmd, hueShift);
            }
            else
            {
                for (int i = 0; i < cmdCount; i++) EmitWc3Command(batch, wc3Draws[i], hueShift);
            }
        }

        void EmitWc3Command(CameraBatch batch, in Wc3DrawCommand cmd, float hueShift = 0f)
        {
            if (cmd.VertexCount <= 0) return;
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
            var mat = MaterialForWc3(cmd.FilterMode, cmd.Shading);
            var block = GetOrCreateWc3Block(batch, tex, wrapMode, hueShift);
            if (batch.Draws.Count > 0)
            {
                int last = batch.Draws.Count - 1;
                var prev = batch.Draws[last];
                if (ReferenceEquals(prev.Material, mat) && ReferenceEquals(prev.Properties, block)
                    && prev.RecordBase + prev.VertexCount == cmd.VertexStart)
                {
                    prev.VertexCount += cmd.VertexCount;
                    batch.Draws[last] = prev;
                    return;
                }
            }
            batch.Draws.Add(new DrawCall
            {
                Material = mat,
                Properties = block,
                VertexCount = cmd.VertexCount,
                RecordBase = cmd.VertexStart,
                Variant = Wc3Variant,
                Static = true,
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
