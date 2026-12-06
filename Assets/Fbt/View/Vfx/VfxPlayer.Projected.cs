using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Fbt.Vfx;
using UnityEngine;
using UnityEngine.Rendering;
using Num = System.Numerics;
using ParticleSystem = Fbt.Vfx.ParticleSystem;

namespace Fbt.View
{
    public sealed partial class VfxPlayer
    {
        [StructLayout(LayoutKind.Sequential)]
        struct ProjectedDecalRecord
        {
            public Num.Vector3 Center;
            public float FlipU;
            public Num.Vector3 AxisX;
            public float Pad0;
            public Num.Vector3 AxisY;
            public float Pad1;
            public Num.Vector3 AxisZ;
            public float Pad2;
            public Num.Vector3 InvAxisX;
            public float Pad3;
            public Num.Vector3 InvAxisY;
            public float Pad4;
            public Num.Vector3 InvAxisZ;
            public float Pad5;
            public Num.Vector4 Color;
        }

        sealed class ProjectedMaterialAsset
        {
            public Material Material;
            public Texture2D ColorTexture;
            public Texture2D MaskTexture;
            public bool Valid;
        }

        sealed class ProjectedBlockEntry
        {
            public Material Material;
            public MaterialPropertyBlock Block;
            public GraphicsBuffer BoundBuffer;
        }

        static readonly int ProjectedStride = Marshal.SizeOf<ProjectedDecalRecord>();
        static readonly int IdBaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int IdMaskMap = Shader.PropertyToID("_MaskMap");
        static readonly int IdHasMask = Shader.PropertyToID("_HasMask");
        static readonly int IdProjectedBlendMode = Shader.PropertyToID("_BlendMode");
        static readonly int IdProjectedOverbright = Shader.PropertyToID("_OverbrightFactor");
        static readonly int IdProjectedFalloff = Shader.PropertyToID("_Falloff");
        static readonly int IdProjectedSloped = Shader.PropertyToID("_Sloped");

        [SerializeField] Shader projectedShader;
        readonly Dictionary<string, ProjectedMaterialAsset> projectedMaterials = new Dictionary<string, ProjectedMaterialAsset>();
        readonly List<ProjectedDecalInstance> projectedScratch = new List<ProjectedDecalInstance>(32);

        void EnsureProjectedInitialized()
        {
            if (projectedShader == null) projectedShader = Shader.Find("Fbt/ParticleProjected");
        }

        void DisposeProjected()
        {
            foreach (var entry in projectedMaterials.Values)
                if (entry.Material != null) Destroy(entry.Material);
            projectedMaterials.Clear();
        }

        void PrewarmProjected(RenderProjected renderer)
        {
            EnsureProjectedInitialized();
            for (int i = 0; i < renderer.Materials.Length; i++)
                if (!string.IsNullOrEmpty(renderer.Materials[i]))
                    GetOrCreateProjectedMaterial(renderer.Materials[i]);
        }

        void PrewarmProjectedBatch(CameraBatch batch)
        {
            const int decalCap = 64;
            batch.Decals.EnsureCapacity(decalCap);
            if (batch.DecalBuffer == null || batch.DecalBuffer.count < decalCap)
            {
                batch.DecalBuffer?.Release();
                batch.DecalBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, GraphicsBuffer.UsageFlags.LockBufferForWrite, decalCap, ProjectedStride);
            }
            foreach (var kv in projectedMaterials)
                if (kv.Value.Valid) GetOrCreateProjectedBlock(batch, kv.Key);
        }

        ProjectedMaterialAsset GetOrCreateProjectedMaterial(string vmatPath)
        {
            if (projectedMaterials.TryGetValue(vmatPath, out var hit)) return hit;
            var asset = new ProjectedMaterialAsset();
            projectedMaterials[vmatPath] = asset;
            if (projectedShader == null) return asset;

            string text = VfxLibrary.Vmat(vmatPath);
            if (text == null) return asset;

            var keys = new Dictionary<string, string>();
            foreach (Match k in Regex.Matches(text, "^\\s*\"?(\\w+)\"?\\s+(?:\"([^\"]*)\"|(\\S+))", RegexOptions.Multiline))
                keys[k.Groups[1].Value] = k.Groups[2].Success ? k.Groups[2].Value : k.Groups[3].Value;

            Texture2D colorTex = keys.TryGetValue("TextureColor", out var cp) ? VfxLibrary.MaterialTexture(cp) : null;
            if (colorTex == null) return asset;
            Texture2D maskTex = keys.TryGetValue("TextureTranslucency", out var mp) ? VfxLibrary.MaterialTexture(mp) : null;

            bool additive = keys.TryGetValue("F_ADDITIVE_BLENDING", out var addVal) && addVal == "1";
            bool mod2x = keys.TryGetValue("F_MOD_2X", out var modVal) && modVal == "1";
            bool falloff = keys.TryGetValue("F_FALLOFF", out var fVal) && fVal != "0";
            bool sloped = !keys.TryGetValue("F_SLOPED", out var sVal) || sVal != "0";
            float overbright = keys.TryGetValue("g_flOverbrightFactor", out var obVal)
                && float.TryParse(obVal, NumberStyles.Float, CultureInfo.InvariantCulture, out var ob) ? ob : 1f;

            UnityEngine.Rendering.BlendMode src, dst;
            float blendMode;
            if (mod2x)
            {
                src = UnityEngine.Rendering.BlendMode.DstColor;
                dst = UnityEngine.Rendering.BlendMode.SrcColor;
                blendMode = 2f;
            }
            else if (additive)
            {
                src = UnityEngine.Rendering.BlendMode.One;
                dst = UnityEngine.Rendering.BlendMode.One;
                blendMode = 1f;
            }
            else
            {
                src = UnityEngine.Rendering.BlendMode.One;
                dst = UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha;
                blendMode = 0f;
            }

            var mat = new Material(projectedShader) { name = "VFX projected " + vmatPath };
            mat.SetFloat("_SrcBlend", (float)src);
            mat.SetFloat("_DstBlend", (float)dst);
            mat.SetFloat(IdProjectedBlendMode, blendMode);
            mat.SetFloat(IdProjectedOverbright, overbright);
            mat.SetFloat(IdHasMask, maskTex != null ? 1f : 0f);
            mat.SetFloat(IdProjectedFalloff, falloff ? 1f : 0f);
            mat.SetFloat(IdProjectedSloped, sloped ? 1f : 0f);

            asset.Material = mat;
            asset.ColorTexture = colorTex;
            asset.MaskTexture = maskTex != null ? maskTex : Texture2D.whiteTexture;
            asset.Valid = true;
            return asset;
        }

        ProjectedBlockEntry GetOrCreateProjectedBlock(CameraBatch batch, string vmatPath)
        {
            if (batch.ProjectedBlocks.TryGetValue(vmatPath, out var existing)) return existing;
            var asset = GetOrCreateProjectedMaterial(vmatPath);
            if (!asset.Valid) return null;
            var block = new MaterialPropertyBlock();
            block.SetTexture(IdBaseMap, asset.ColorTexture);
            block.SetTexture(IdMaskMap, asset.MaskTexture);
            if (batch.DecalBuffer != null) block.SetBuffer(IdRecords, batch.DecalBuffer);
            var entry = new ProjectedBlockEntry
            {
                Material = asset.Material,
                Block = block,
                BoundBuffer = batch.DecalBuffer,
            };
            batch.ProjectedBlocks[vmatPath] = entry;
            return entry;
        }

        void CollectProjectedDecals(CameraBatch batch)
        {
            if (projectedShader == null) return;
            for (int e = 0; e < visibleEffects.Count; e++)
            {
                var (effect, alpha) = visibleEffects[e];
                if (effect.System == null || !effect.System.Definition.HasProjectedRenderer) continue;
                context.EffectAlpha = alpha;
                context.ScreenSpaceView = null;
                CollectProjectedTree(batch, effect.System);
            }
        }

        void CollectProjectedTree(CameraBatch batch, ParticleSystem s)
        {
            if (s.Disabled) return;
            var renderers = s.Definition.Renderers;
            for (int r = 0; r < renderers.Count; r++)
            {
                if (!(renderers[r] is RenderProjected rp) || !rp.Draws(s)) continue;
                projectedScratch.Clear();
                rp.Fill(s, context, projectedScratch);
                for (int i = 0; i < projectedScratch.Count; i++)
                {
                    var inst = projectedScratch[i];
                    var matPath = rp.Materials[inst.MaterialIndex];
                    if (string.IsNullOrEmpty(matPath)) continue;
                    var entry = GetOrCreateProjectedBlock(batch, matPath);
                    if (entry == null) continue;

                    int recordIdx = batch.Decals.Count;
                    batch.Decals.EnsureCapacity(recordIdx + 1);
                    batch.Decals.Items[recordIdx] = new ProjectedDecalRecord
                    {
                        Center = inst.Center,
                        FlipU = inst.FlipHorizontal ? 1f : 0f,
                        AxisX = inst.AxisX,
                        AxisY = inst.AxisY,
                        AxisZ = inst.AxisZ,
                        InvAxisX = SafeInvAxis(inst.AxisX),
                        InvAxisY = SafeInvAxis(inst.AxisY),
                        InvAxisZ = SafeInvAxis(inst.AxisZ),
                        Color = inst.Color,
                    };
                    batch.Decals.Count = recordIdx + 1;

                    if (batch.Draws.Count > 0)
                    {
                        int last = batch.Draws.Count - 1;
                        var prev = batch.Draws[last];
                        if (prev.Variant == 4 && ReferenceEquals(prev.Material, entry.Material)
                            && ReferenceEquals(prev.Properties, entry.Block)
                            && prev.RecordBase + prev.VertexCount / 36 == recordIdx)
                        {
                            prev.VertexCount += 36;
                            batch.Draws[last] = prev;
                            continue;
                        }
                    }
                    batch.Draws.Add(new DrawCall
                    {
                        Material = entry.Material,
                        Properties = entry.Block,
                        VertexCount = 36,
                        RecordBase = recordIdx,
                        Variant = 4,
                        Static = true,
                        Indexed = false,
                    });
                }
            }
            var children = s.Children;
            for (int c = 0; c < children.Count; c++)
                CollectProjectedTree(batch, children[c]);
        }

        static void RebindProjectedEntries(CameraBatch batch)
        {
            if (batch.DecalBuffer == null) return;
            foreach (var entry in batch.ProjectedBlocks.Values)
            {
                if (!ReferenceEquals(entry.BoundBuffer, batch.DecalBuffer))
                {
                    entry.Block.SetBuffer(IdRecords, batch.DecalBuffer);
                    entry.BoundBuffer = batch.DecalBuffer;
                }
            }
        }

        static Num.Vector3 SafeInvAxis(Num.Vector3 axis)
        {
            float lenSq = axis.LengthSquared();
            return lenSq > 1e-8f ? axis / lenSq : Num.Vector3.Zero;
        }
    }
}
